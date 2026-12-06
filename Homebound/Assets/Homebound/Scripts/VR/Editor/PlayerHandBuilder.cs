using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Homebound.Interaction;

namespace Homebound.VR.Editor
{
    /// <summary>
    /// 建立玩家的手 v0（docs/passenger-characters-and-vr-hands.md §4 第 6 步）：
    /// <list type="number">
    /// <item>讀專案裡的 Quaternius UAL1 人偶（CC0，<see cref="SourceFbx"/>），先檢查手指是分開的幾何（相鄰手指之間沒有共用的邊）；
    /// 是連指手套就停下來報錯。</item>
    /// <item>裁出主要受手、手指骨頭影響的三角形，加上手腕往手肘 <see cref="ForearmKeep"/> 的一小段前臂（其餘藏在袖子裡，直接切掉）。
    /// 人偶的手指關節是 12×12 的圓球（每顆 264 個三角形），重做成 <see cref="SphereSegments"/>×<see cref="SphereRings"/> 的圓球
    /// （權重照最近的原始頂點），三角形數才進得了 2–4k。</item>
    /// <item>用「握扶桿」的手勢算出手指包住的管子，把手轉到 OpenXR 的握把座標（見 <see cref="VrHandModel"/>），
    /// 等比縮放到手長 <see cref="TargetHandLength"/>（腕關節到中指尖）。</item>
    /// <item>程式產生白色襯衫袖口、深色西裝袖子。</item>
    /// <item>產生七個手勢（<see cref="HandPose"/>）：角度表在 <see cref="PoseTable"/>，要改手勢就改表再重建。</item>
    /// <item>存成網格資產、材質、prefab、手勢、HB_PlayerHands（<see cref="VrHandAssets"/>），加一份來源紀錄。</item>
    /// </list>
    /// 可以重跑：同一個路徑的資產原地更新，GUID 不變（prefab、場景的參照不會斷）。
    /// 只讀數值，不算圖：人偶沒有穿衣服的樣子不輸出（docs §3.11）。
    /// </summary>
    public static class PlayerHandBuilder
    {
        public const string SourceFbx = "Assets/ThirdParty/Quaternius/UniversalAnimationLibrary/UAL1_Standard.fbx";
        public const string Folder = "Assets/Homebound/Content/VR/Hands";
        const string MeshFolder = Folder + "/Meshes";
        const string MaterialFolder = Folder + "/Materials";
        const string PoseFolder = Folder + "/Poses";
        const string ResourcesFolder = Folder + "/Resources";
        const string BuilderVersion = "1";

        /// <summary>目標手長：腕關節（hand 骨頭）到中指尖（公尺）。玩家是高挑的 30 歲男性：18.5–19.5 公分。</summary>
        public const float TargetHandLength = 0.19f;
        /// <summary>前臂從腕關節往手肘留多長（公尺，縮放後）；其餘藏在袖子裡，直接切掉。</summary>
        public const float ForearmKeep = 0.045f;
        /// <summary>重做的關節球：經線、緯線的段數（三角形數 = 2 × 經線 × (緯線 − 1)）。</summary>
        public const int SphereSegments = 10;
        public const int SphereRings = 6;

        // ---- 袖子（公尺；t 是從腕關節往手肘的距離）----
        /// <summary>白色襯衫袖口的前緣在腕關節往手肘多遠。</summary>
        public const float CuffStart = 0.006f;
        /// <summary>白色袖口露出西裝袖子多長（1–2 公分）。</summary>
        public const float CuffVisible = 0.015f;
        const float CuffEnd = 0.075f;
        const float CuffClearance = 0.003f;
        const float CuffThickness = 0.0025f;
        /// <summary>西裝袖子後端離腕關節多遠（袖子長度約 17 公分）。</summary>
        public const float SleeveEnd = 0.19f;
        const float SleeveClearance = 0.005f;
        const float SleeveFlare = 0.012f;
        const float SleeveThickness = 0.004f;
        const int TubeSegments = 24;

        /// <summary>
        /// 材質用專案裡已有的 MToon10（UniVRM，女主角也是；docs §3.1 乘客也規劃用它）：動漫風的兩色調，亮部＋陰影色。
        /// 不用 URP 的 Lit：手排在透明時段畫（VrHand.DrawQueue），URP 的 SSAO 關鍵字要到鏡頭畫完才關，
        /// Lit 會取樣到「手後面的背景」的環境光遮蔽，座椅的縫、扶桿的邊會印在手上（2026-12-06 截圖發現）；MToon10 不取樣 SSAO。
        /// </summary>
        public const string ShaderName = "VRM10/Universal Render Pipeline/MToon10";
        static readonly Color SkinColor = new Color(0.98f, 0.82f, 0.71f);
        static readonly Color SkinShade = new Color(0.86f, 0.62f, 0.55f);
        static readonly Color CuffColor = new Color(0.97f, 0.97f, 0.96f);
        static readonly Color CuffShade = new Color(0.74f, 0.76f, 0.82f);
        /// <summary>深藍偏炭灰的西裝。</summary>
        static readonly Color SleeveColor = new Color(0.17f, 0.19f, 0.26f);
        static readonly Color SleeveShade = new Color(0.08f, 0.09f, 0.13f);

        // ---- 手勢的角度表（右手；左手自動左右對稱）----

        /// <summary>手指一根：張開（往拇指那一側為正）、三個關節各彎幾度（往手心為正）。</summary>
        struct Finger
        {
            public float Spread, Mcp, Pip, Dip;
            public Finger(float spread, float mcp, float pip, float dip)
            {
                Spread = spread; Mcp = mcp; Pip = pip; Dip = dip;
            }
        }

        /// <summary>
        /// 拇指：三節（掌骨 thumb_01→02、近節 02→03、遠節 03→指尖）各自指向哪裡，用手的座標寫
        /// （x 往指尖、y 往手心外、z 往拇指那一側；不用先正規化）。
        /// 人偶的指節是圓柱、關節是球，繞自己轉不影響外觀，所以只指定方向（每節用最小旋轉轉過去）。
        /// </summary>
        struct Thumb
        {
            public Vector3 Metacarpal, Proximal, Distal;
            public Thumb(Vector3 metacarpal, Vector3 proximal, Vector3 distal)
            {
                Metacarpal = metacarpal; Proximal = proximal; Distal = distal;
            }
        }

        sealed class PoseSpec
        {
            public HandPoseId Id;
            public string Name;
            public Thumb Thumb;
            /// <summary>食指、中指、無名指、小指。</summary>
            public Finger[] Fingers;
        }

        static readonly Finger[] FistFingers =
        {
            new Finger(0f, 85f, 100f, 65f), new Finger(0f, 88f, 100f, 65f), new Finger(-2f, 90f, 100f, 62f), new Finger(-5f, 90f, 95f, 60f),
        };
        /// <summary>握拳：拇指壓在食指、中指的第二節前面。</summary>
        static readonly Thumb FistThumb = new Thumb(new Vector3(0.75f, 0.42f, 0.53f), new Vector3(0.55f, 0.30f, -0.78f), new Vector3(0.25f, 0.15f, -0.96f));

        /// <summary>七個手勢（右手）。改這裡再執行 Homebound/VR/重建玩家的手。</summary>
        static PoseSpec[] PoseTable() => new[]
        {
            new PoseSpec
            {
                Id = HandPoseId.Open, Name = "Open",
                Thumb = new Thumb(new Vector3(0.55f, 0.15f, 0.82f), new Vector3(0.45f, 0.05f, 0.89f), new Vector3(0.40f, 0f, 0.92f)),
                Fingers = new[] { new Finger(7f, 3f, 4f, 2f), new Finger(1f, 3f, 4f, 2f), new Finger(-5f, 4f, 5f, 3f), new Finger(-11f, 5f, 6f, 3f) },
            },
            new PoseSpec
            {
                Id = HandPoseId.Relaxed, Name = "Relaxed",
                Thumb = new Thumb(new Vector3(0.70f, 0.35f, 0.62f), new Vector3(0.85f, 0.30f, 0.43f), new Vector3(0.92f, 0.25f, 0.30f)),
                Fingers = new[] { new Finger(3f, 18f, 28f, 16f), new Finger(0f, 24f, 34f, 20f), new Finger(-3f, 30f, 38f, 22f), new Finger(-7f, 36f, 40f, 22f) },
            },
            new PoseSpec { Id = HandPoseId.Fist, Name = "Fist", Thumb = FistThumb, Fingers = FistFingers },
            new PoseSpec
            {
                Id = HandPoseId.Point, Name = "Point", Thumb = FistThumb,
                Fingers = new[] { new Finger(0f, 0f, 0f, 0f), FistFingers[1], FistFingers[2], FistFingers[3] },
            },
            new PoseSpec
            {
                Id = HandPoseId.ThumbUp, Name = "ThumbUp",
                Thumb = new Thumb(new Vector3(0.55f, 0.30f, 0.78f), new Vector3(0.25f, 0.12f, 0.96f), new Vector3(0.18f, 0.08f, 0.98f)),
                Fingers = FistFingers,
            },
            new PoseSpec
            {
                Id = HandPoseId.GripStrap, Name = "Grip_Strap",
                Thumb = new Thumb(new Vector3(0.74f, 0.42f, 0.52f), new Vector3(0.55f, 0.34f, -0.76f), new Vector3(0.28f, 0.20f, -0.94f)),
                Fingers = new[] { new Finger(0f, 60f, 88f, 55f), new Finger(0f, 64f, 88f, 55f), new Finger(-2f, 66f, 86f, 54f), new Finger(-5f, 70f, 84f, 52f) },
            },
            new PoseSpec
            {
                Id = HandPoseId.GripPole, Name = "Grip_Pole",
                Thumb = new Thumb(new Vector3(0.72f, 0.46f, 0.52f), new Vector3(0.55f, 0.42f, -0.72f), new Vector3(0.30f, 0.32f, -0.90f)),
                Fingers = new[] { new Finger(0f, 48f, 68f, 45f), new Finger(0f, 52f, 70f, 46f), new Finger(-2f, 56f, 70f, 45f), new Finger(-5f, 60f, 68f, 44f) },
            },
        };

        // ---- 人偶的資料 ----

        sealed class Source
        {
            public Vector3[] V;
            public Vector3[] N;
            public Vector2[] Uv;
            public BoneWeight[] W;
            public int[] Tri;
            public string[] Names;
            public Vector3[] Pw;
            public Quaternion[] Rw;
            public int[] Dominant;

            public int Bone(string name)
            {
                int i = Array.IndexOf(Names, name);
                if (i < 0) throw new InvalidOperationException("人偶沒有骨頭 " + name);
                return i;
            }
        }

        /// <summary>一隻手的資料（人偶座標）。</summary>
        sealed class Side
        {
            public HandSide Hand;
            public string S;
            public int Lower, Upper, HandBone;
            /// <summary>5 指 × [01, 02, 03, 04_leaf]。</summary>
            public readonly int[] Chain = new int[20];
            /// <summary>手的座標：F 往指尖、P 往手心外（T-pose 手心朝下）、T 往拇指那一側。</summary>
            public Vector3 F, P, T;
            /// <summary>手背的方向（往手背外）。</summary>
            public Vector3 Back => -P;
        }

        public static string Build()
        {
            var report = new StringBuilder();
            Source src = LoadSource(report);
            Side right = MakeSide(src, HandSide.Right);
            Side left = MakeSide(src, HandSide.Left);
            CheckSeparateFingers(src, right, report);
            CheckSeparateFingers(src, left, report);

            // 手勢：右手照角度表算，左手左右對稱
            PoseSpec[] specs = PoseTable();
            var rightPoses = new Quaternion[specs.Length][];
            var leftPoses = new Quaternion[specs.Length][];
            for (int i = 0; i < specs.Length; i++)
            {
                rightPoses[i] = PoseLocals(src, right, specs[i]);
                leftPoses[i] = MirrorLocals(src, right, left, rightPoses[i]);
            }

            EnsureFolder(Folder);
            EnsureFolder(MeshFolder);
            EnsureFolder(MaterialFolder);
            EnsureFolder(PoseFolder);
            EnsureFolder(ResourcesFolder);
            Material skin = SaveMaterial("HB_Mat_PlayerHand_Skin", SkinColor, SkinShade);
            Material cuff = SaveMaterial("HB_Mat_PlayerHand_Cuff", CuffColor, CuffShade);
            Material sleeve = SaveMaterial("HB_Mat_PlayerHand_Sleeve", SleeveColor, SleeveShade);

            // VrHandAssets 的手勢照 HandPoseId 的順序放
            var poseAssets = new HandPose[specs.Length];
            for (int i = 0; i < specs.Length; i++)
                poseAssets[(int)specs[i].Id] = SavePose(specs[i], leftPoses[i], rightPoses[i]);

            int relaxed = Array.FindIndex(specs, p => p.Id == HandPoseId.Relaxed);
            int pole = Array.FindIndex(specs, p => p.Id == HandPoseId.GripPole);
            int strap = Array.FindIndex(specs, p => p.Id == HandPoseId.GripStrap);
            int point = Array.FindIndex(specs, p => p.Id == HandPoseId.Point);
            VrHandModel rightModel = BuildHand(src, right, rightPoses[pole], rightPoses[point], rightPoses[relaxed], rightPoses[strap], skin, cuff, sleeve, report);
            VrHandModel leftModel = BuildHand(src, left, leftPoses[pole], leftPoses[point], leftPoses[relaxed], leftPoses[strap], skin, cuff, sleeve, report);

            string setPath = ResourcesFolder + "/" + VrHandAssets.ResourcePath + ".asset";
            var set = AssetDatabase.LoadAssetAtPath<VrHandAssets>(setPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<VrHandAssets>();
                AssetDatabase.CreateAsset(set, setPath);
            }
            set.Set(leftModel, rightModel, poseAssets);
            EditorUtility.SetDirty(set);
            WriteProvenance(report);
            AssetDatabase.SaveAssets();
            report.AppendLine("完成：" + setPath);
            return report.ToString();
        }

        [MenuItem("Homebound/VR/重建玩家的手")]
        static void BuildFromMenu()
        {
            Debug.Log("[玩家的手] " + Build());
        }

        // ---- 讀人偶 ----

        static Source LoadSource(StringBuilder report)
        {
            GameObject root = AssetDatabase.LoadAllAssetsAtPath(SourceFbx).OfType<GameObject>().FirstOrDefault(g => g.transform.parent == null);
            if (root == null) throw new InvalidOperationException("讀不到 " + SourceFbx);
            SkinnedMeshRenderer body = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).OrderByDescending(s => s.sharedMesh.vertexCount).First();
            Mesh mesh = body.sharedMesh;
            if (!mesh.isReadable) throw new InvalidOperationException(SourceFbx + " 的網格不能讀取（QuaterniusImportSettings 應該打開 Read/Write）");
            if (body.transform.localToWorldMatrix != Matrix4x4.identity && (body.transform.position.sqrMagnitude > 1e-8f || Quaternion.Angle(body.transform.rotation, Quaternion.identity) > 0.01f))
                throw new InvalidOperationException("人偶的網格不在原點，這個建立器假設網格座標就是人偶座標");
            var src = new Source
            {
                V = mesh.vertices,
                N = mesh.normals,
                Uv = mesh.uv,
                W = mesh.boneWeights,
                Tri = mesh.triangles,
                Names = body.bones.Select(b => b.name).ToArray(),
            };
            Matrix4x4[] bind = mesh.bindposes;
            src.Pw = new Vector3[bind.Length];
            src.Rw = new Quaternion[bind.Length];
            for (int i = 0; i < bind.Length; i++)
            {
                Matrix4x4 w = bind[i].inverse;
                src.Pw[i] = w.GetColumn(3);
                src.Rw[i] = Quaternion.LookRotation(w.GetColumn(2), w.GetColumn(1));
            }
            src.Dominant = new int[src.V.Length];
            for (int i = 0; i < src.V.Length; i++) src.Dominant[i] = Dominant(src.W[i]);
            if (src.Uv == null || src.Uv.Length != src.V.Length) src.Uv = new Vector2[src.V.Length];
            report.AppendLine($"人偶：{mesh.name}，{src.V.Length} 頂點、{src.Tri.Length / 3} 三角形、{src.Names.Length} 根骨頭（{SourceFbx}，CC0）");
            return src;
        }

        static int Dominant(BoneWeight b)
        {
            int best = b.boneIndex0;
            float w = b.weight0;
            if (b.weight1 > w) { best = b.boneIndex1; w = b.weight1; }
            if (b.weight2 > w) { best = b.boneIndex2; w = b.weight2; }
            if (b.weight3 > w) best = b.boneIndex3;
            return best;
        }

        static Side MakeSide(Source src, HandSide hand)
        {
            string s = HandBones.Suffix(hand);
            var side = new Side
            {
                Hand = hand,
                S = s,
                Lower = src.Bone("lowerarm_" + s),
                Upper = src.Bone("upperarm_" + s),
                HandBone = src.Bone("hand_" + s),
            };
            for (int f = 0; f < 5; f++)
            {
                for (int j = 0; j < 3; j++) side.Chain[f * 4 + j] = src.Bone($"{HandBones.Fingers[f]}_0{j + 1}_{s}");
                side.Chain[f * 4 + 3] = src.Bone($"{HandBones.Fingers[f]}_04_leaf_{s}");
            }
            // T-pose：手臂水平、手心朝下、拇指朝前（+Z）
            side.F = (src.Pw[side.Chain[2 * 4]] - src.Pw[side.HandBone]).normalized;
            side.P = Vector3.ProjectOnPlane(Vector3.down, side.F).normalized;
            side.T = Vector3.ProjectOnPlane(Vector3.ProjectOnPlane(Vector3.forward, side.F), side.P).normalized;
            return side;
        }

        static bool IsFingerBone(Side side, int bone, out int finger)
        {
            for (int f = 0; f < 5; f++)
                for (int j = 0; j < 4; j++)
                    if (side.Chain[f * 4 + j] == bone)
                    {
                        finger = f;
                        return true;
                    }
            finger = -1;
            return false;
        }

        /// <summary>手指是不是分開的幾何：兩端的主要骨頭屬於不同手指的邊有幾條（應該是 0）；是連指手套就停下來。</summary>
        static void CheckSeparateFingers(Source src, Side side, StringBuilder report)
        {
            int cross = 0;
            for (int t = 0; t < src.Tri.Length; t += 3)
                for (int e = 0; e < 3; e++)
                {
                    int a = src.Tri[t + e], b = src.Tri[t + (e + 1) % 3];
                    if (IsFingerBone(side, src.Dominant[a], out int fa) && IsFingerBone(side, src.Dominant[b], out int fb) && fa != fb) cross++;
                }
            report.AppendLine($"{side.S}：不同手指之間共用的邊 {cross} 條");
            if (cross > 0)
                throw new InvalidOperationException($"人偶的{(side.Hand == HandSide.Left ? "左" : "右")}手手指連在一起（{cross} 條邊），是連指手套：v0 不能用裁切的做法");
        }

        // ---- 手勢 ----

        static Quaternion BindLocal(Source src, int parent, int bone) => Quaternion.Inverse(src.Rw[parent]) * src.Rw[bone];

        static int Parent(Side side, int chainIndex) => chainIndex % 4 == 0 ? side.HandBone : side.Chain[chainIndex - 1];

        /// <summary>右手照角度表算出 15 根骨頭的區域旋轉。手指都繞自己的 X 軸彎、繞 Y 軸張開（人偶的骨頭軸向，左右對稱）。</summary>
        static Quaternion[] PoseLocals(Source src, Side side, PoseSpec spec)
        {
            var local = new Quaternion[HandBones.Count];
            // 拇指：三節依序用最小旋轉轉到指定的方向
            Vector3[] aims = { spec.Thumb.Metacarpal, spec.Thumb.Proximal, spec.Thumb.Distal };
            Quaternion parentWorld = src.Rw[side.HandBone];
            for (int j = 0; j < 3; j++)
            {
                int bone = side.Chain[j], child = side.Chain[j + 1];
                Quaternion world = parentWorld * BindLocal(src, Parent(side, j), bone);
                Vector3 along = world * (Quaternion.Inverse(src.Rw[bone]) * (src.Pw[child] - src.Pw[bone])).normalized;
                Vector3 target = (side.F * aims[j].x + side.P * aims[j].y + side.T * aims[j].z).normalized;
                world = Quaternion.FromToRotation(along, target) * world;
                local[j] = Quaternion.Inverse(parentWorld) * world;
                parentWorld = world;
            }
            for (int f = 1; f < 5; f++)
            {
                Finger a = spec.Fingers[f - 1];
                int c = f * 4;
                local[f * 3] = BindLocal(src, side.HandBone, side.Chain[c]) * Quaternion.AngleAxis(a.Spread, Vector3.up) * Quaternion.AngleAxis(a.Mcp, Vector3.right);
                local[f * 3 + 1] = BindLocal(src, side.Chain[c], side.Chain[c + 1]) * Quaternion.AngleAxis(a.Pip, Vector3.right);
                local[f * 3 + 2] = BindLocal(src, side.Chain[c + 1], side.Chain[c + 2]) * Quaternion.AngleAxis(a.Dip, Vector3.right);
            }
            return local;
        }

        /// <summary>左手：右手相對綁定姿勢的旋轉左右對稱（四元數 (x, −y, −z, w)，人偶的左右骨頭就是這樣對稱的）。</summary>
        static Quaternion[] MirrorLocals(Source src, Side right, Side left, Quaternion[] rightLocal)
        {
            var local = new Quaternion[HandBones.Count];
            for (int i = 0; i < HandBones.Count; i++)
            {
                int c = (i / 3) * 4 + i % 3;
                Quaternion delta = Quaternion.Inverse(BindLocal(src, Parent(right, c), right.Chain[c])) * rightLocal[i];
                var mirrored = new Quaternion(delta.x, -delta.y, -delta.z, delta.w);
                local[i] = BindLocal(src, Parent(left, c), left.Chain[c]) * mirrored;
            }
            return local;
        }

        /// <summary>照區域旋轉算出每根手指 4 個點（01、02、03、指尖的骨頭）的位置和旋轉（人偶座標，手腕不動）。</summary>
        static void Fk(Source src, Side side, Quaternion[] local, Vector3[] pos, Quaternion[] rot)
        {
            for (int f = 0; f < 5; f++)
            {
                Vector3 p = src.Pw[side.HandBone];
                Quaternion r = src.Rw[side.HandBone];
                for (int j = 0; j < 4; j++)
                {
                    int c = f * 4 + j;
                    int parent = Parent(side, c);
                    int bone = side.Chain[c];
                    Vector3 lp = Quaternion.Inverse(src.Rw[parent]) * (src.Pw[bone] - src.Pw[parent]);
                    Quaternion lr = j < 3 ? local[f * 3 + j] : BindLocal(src, parent, bone);
                    p += r * lp;
                    r *= lr;
                    pos[c] = p;
                    rot[c] = r;
                }
            }
        }

        // ---- 握把座標 ----

        /// <summary>
        /// 握把座標（人偶座標裡）：用「握扶桿」的手勢，每根手指（食指到小指）的 4 個點擬合一個圓，圓心連成手指包住的那根管子（+Z，小指→食指）。
        /// 原點：手掌中心（腕關節和四個指根的中間）投影到管子上。+X：右手是手背的方向、左手是手心的方向（OpenXR 的定義，兩手都朝右）。
        /// </summary>
        static void GripFrame(Source src, Side side, Quaternion[] gripPose, out Vector3 origin, out Quaternion rotation, StringBuilder report)
        {
            var pos = new Vector3[20];
            var rot = new Quaternion[20];
            Fk(src, side, gripPose, pos, rot);
            var centers = new Vector3[4];
            for (int f = 1; f < 5; f++)
            {
                Vector3 axis = rot[f * 4] * Vector3.right;
                centers[f - 1] = CircleCenter(new[] { pos[f * 4], pos[f * 4 + 1], pos[f * 4 + 2], pos[f * 4 + 3] }, axis);
            }
            Vector3 z = (centers[0] - centers[3]).normalized;
            Vector3 a = (centers[0] + centers[1] + centers[2] + centers[3]) / 4f;
            Vector3 knuckles = Vector3.zero;
            for (int f = 1; f < 5; f++) knuckles += src.Pw[side.Chain[f * 4]];
            Vector3 palm = (src.Pw[side.HandBone] + knuckles / 4f) / 2f;
            origin = a + Vector3.Dot(palm - a, z) * z;
            Vector3 xWanted = side.Hand == HandSide.Right ? side.Back : side.P;
            Vector3 x = Vector3.ProjectOnPlane(xWanted, z).normalized;
            Vector3 y = Vector3.Cross(z, x);
            rotation = Quaternion.LookRotation(z, y);
            float radius = 0f;
            for (int f = 1; f < 5; f++)
                for (int j = 0; j < 4; j++)
                    radius += Vector3.Distance(pos[f * 4 + j], a + Vector3.Dot(pos[f * 4 + j] - a, z) * z) / 16f;
            report.AppendLine($"{side.S}：握扶桿的管子 方向（人偶座標）{z:F3}、和手背法線的夾角 {Vector3.Angle(z, xWanted):F1}°、關節到管子平均 {radius * 100f:F1} 公分（人偶的尺寸）");
        }

        /// <summary>在法向量 normal 的平面上，用最小平方法擬合通過這些點的圓，回傳圓心。</summary>
        static Vector3 CircleCenter(Vector3[] points, Vector3 normal)
        {
            Vector3 o = points[0];
            Vector3 e1 = Vector3.ProjectOnPlane(points[points.Length - 1] - o, normal).normalized;
            Vector3 e2 = Vector3.Cross(normal, e1).normalized;
            double sxx = 0, sxy = 0, syy = 0, sx = 0, sy = 0, sxz = 0, syz = 0, sz = 0;
            int n = points.Length;
            foreach (Vector3 p in points)
            {
                double x = Vector3.Dot(p - o, e1), y = Vector3.Dot(p - o, e2), zz = x * x + y * y;
                sxx += x * x; sxy += x * y; syy += y * y; sx += x; sy += y; sxz += x * zz; syz += y * zz; sz += zz;
            }
            // [sxx sxy sx; sxy syy sy; sx sy n] [D E F]ᵀ = −[sxz syz sz]ᵀ，圓心 = (−D/2, −E/2)
            double[,] m = { { sxx, sxy, sx }, { sxy, syy, sy }, { sx, sy, n } };
            double[] b = { -sxz, -syz, -sz };
            double[] s = Solve3(m, b);
            return o + e1 * (float)(-s[0] / 2) + e2 * (float)(-s[1] / 2);
        }

        static double[] Solve3(double[,] m, double[] b)
        {
            double Det(double[,] a) =>
                a[0, 0] * (a[1, 1] * a[2, 2] - a[1, 2] * a[2, 1]) - a[0, 1] * (a[1, 0] * a[2, 2] - a[1, 2] * a[2, 0]) + a[0, 2] * (a[1, 0] * a[2, 1] - a[1, 1] * a[2, 0]);
            double d = Det(m);
            if (Math.Abs(d) < 1e-18) throw new InvalidOperationException("擬合圓的時候矩陣是奇異的（手指的點都在一直線上？）");
            var result = new double[3];
            for (int c = 0; c < 3; c++)
            {
                var k = (double[,])m.Clone();
                for (int r = 0; r < 3; r++) k[r, c] = b[r];
                result[c] = Det(k) / d;
            }
            return result;
        }

        // ---- 網格與 prefab ----

        sealed class Space
        {
            public Vector3 Origin;
            public Quaternion Inverse;
            public float Scale;
            public Vector3 Point(Vector3 p) => Inverse * (p - Origin) * Scale;
            public Vector3 Direction(Vector3 d) => Inverse * d;
            public Quaternion Rotation(Quaternion q) => Inverse * q;
        }

        static VrHandModel BuildHand(Source src, Side side, Quaternion[] gripPose, Quaternion[] pointPose, Quaternion[] prefabPose, Quaternion[] strapPose,
            Material skinMaterial, Material cuffMaterial, Material sleeveMaterial, StringBuilder report)
        {
            string tag = side.Hand == HandSide.Left ? "L" : "R";
            // 手長（人偶）：腕關節到中指尖（中指第 3 節的頂點沿手指方向最遠的一點）
            int middleTip = side.Chain[2 * 4 + 2];
            float length = 0f;
            for (int i = 0; i < src.V.Length; i++)
                if (src.Dominant[i] == middleTip) length = Mathf.Max(length, Vector3.Dot(src.V[i] - src.Pw[side.HandBone], side.F));
            GripFrame(src, side, gripPose, out Vector3 origin, out Quaternion frame, report);
            var space = new Space { Origin = origin, Inverse = Quaternion.Inverse(frame), Scale = TargetHandLength / length };
            ReportWrap(src, side, strapPose, space, "握吊環", report);
            ReportWrap(src, side, gripPose, space, "握扶桿", report);

            // 保留的骨頭（蒙皮用）：前臂、手、15 根手指骨頭
            var kept = new List<int> { side.Lower, side.HandBone };
            for (int f = 0; f < 5; f++)
                for (int j = 0; j < 3; j++) kept.Add(side.Chain[f * 4 + j]);
            var remap = new Dictionary<int, int>();
            for (int k = 0; k < kept.Count; k++) remap[kept[k]] = k;
            remap[side.Upper] = 0; // 上臂的權重併到前臂（只有手肘附近才有，反正切掉了）
            for (int f = 0; f < 5; f++) remap[side.Chain[f * 4 + 3]] = remap[side.Chain[f * 4 + 2]];

            // 選三角形：三個頂點都是手、手指，或手腕往手肘 ForearmKeep 以內的前臂
            float keep = ForearmKeep / space.Scale;
            bool InRegion(int v)
            {
                int d = src.Dominant[v];
                if (d == side.HandBone || IsFingerBone(side, d, out _)) return true;
                if (d != side.Lower && d != side.Upper) return false;
                return Vector3.Dot(src.Pw[side.HandBone] - src.V[v], side.F) <= keep;
            }
            var tris = new List<int>();
            for (int t = 0; t < src.Tri.Length; t += 3)
                if (InRegion(src.Tri[t]) && InRegion(src.Tri[t + 1]) && InRegion(src.Tri[t + 2]))
                    tris.AddRange(new[] { src.Tri[t], src.Tri[t + 1], src.Tri[t + 2] });
            int keptTriangles = tris.Count / 3;

            // 找關節的圓球（獨立的一塊、頂點到中心的距離差不多：圓球或稍扁的橢球），重做成比較少的面
            List<List<int>> islands = Islands(src, tris);
            var spheres = new List<(Vector3 center, Vector3 axis, List<int> verts, List<int> triangles)>();
            var sphereTris = new HashSet<int>();
            foreach (List<int> island in islands)
            {
                var verts = island.SelectMany(t => new[] { tris[t], tris[t + 1], tris[t + 2] }).Distinct().ToList();
                if (verts.Count < 60) continue;
                Vector3 ball = Vector3.zero;
                foreach (int v in verts) ball += src.V[v];
                ball /= verts.Count;
                float mean = verts.Average(v => Vector3.Distance(src.V[v], ball));
                float worst = verts.Max(v => Mathf.Abs(Vector3.Distance(src.V[v], ball) - mean));
                // 關節球是 12×12 的經緯球，第 3 節的拉長成橢球（偏差約 22–25%）；手掌那塊偏差 80% 以上
                if (worst > 0.4f * mean) continue;
                int bone = verts.GroupBy(v => src.Dominant[v]).OrderByDescending(g => g.Count()).First().Key;
                if (!IsFingerBone(side, bone, out int finger)) continue;
                Vector3 axis = (src.Pw[side.Chain[finger * 4 + 3]] - src.Pw[side.Chain[finger * 4]]).normalized;
                spheres.Add((ball, axis, verts, island.SelectMany(t => new[] { tris[t], tris[t + 1], tris[t + 2] }).ToList()));
                foreach (int t in island) sphereTris.Add(t);
            }

            // 組網格（人偶座標 → 握把座標）
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var weights = new List<BoneWeight>();
            var indices = new List<int>();
            var map = new Dictionary<int, int>();
            for (int t = 0; t < tris.Count; t += 3)
            {
                if (sphereTris.Contains(t)) continue;
                for (int e = 0; e < 3; e++)
                {
                    int v = tris[t + e];
                    if (!map.TryGetValue(v, out int nv))
                    {
                        nv = vertices.Count;
                        map[v] = nv;
                        vertices.Add(space.Point(src.V[v]));
                        normals.Add(space.Direction(src.N[v]).normalized);
                        uvs.Add(src.Uv[v]);
                        weights.Add(Remap(src.W[v], remap));
                    }
                    indices.Add(nv);
                }
            }
            foreach (var sphere in spheres)
                AddSphere(src, space, sphere.center, sphere.axis, sphere.verts, sphere.triangles, remap, vertices, normals, uvs, weights, indices);

            // 骨頭（握把座標）
            var bonePos = new Dictionary<int, Vector3>();
            var boneRot = new Dictionary<int, Quaternion>();
            foreach (int b in kept.Concat(Enumerable.Range(0, 5).Select(f => side.Chain[f * 4 + 3])))
            {
                bonePos[b] = space.Point(src.Pw[b]);
                boneRot[b] = space.Rotation(src.Rw[b]);
            }
            var bindposes = kept.Select(b => Matrix4x4.TRS(bonePos[b], boneRot[b], Vector3.one).inverse).ToArray();

            var mesh = new Mesh { name = $"HB_PlayerHand_{tag}_Skin" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.boneWeights = weights.ToArray();
            mesh.bindposes = bindposes;
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            mesh = SaveMesh(mesh, $"{MeshFolder}/HB_PlayerHand_{tag}_Skin.asset");

            // 袖子
            Vector3 wrist = bonePos[side.HandBone];
            Vector3 toElbow = (bonePos[side.Lower] - wrist).normalized;
            Vector3 back = Vector3.ProjectOnPlane(space.Direction(side.Back), toElbow).normalized;
            Vector3 across = Vector3.Cross(toElbow, back).normalized;
            ForearmSection(src, side, space, wrist, toElbow, back, across, out Vector2 section, out Vector2 half);
            var cuffMesh = SaveMesh(Tube($"HB_PlayerHand_{tag}_Cuff", wrist, toElbow, back, across, section, half,
                new[] { (CuffStart, CuffClearance), (CuffStart + 0.03f, CuffClearance), (CuffEnd, CuffClearance) }, CuffThickness, 0.012f, false),
                $"{MeshFolder}/HB_PlayerHand_{tag}_Cuff.asset");
            float sleeveStart = CuffStart + CuffVisible;
            float sleeveFront = CuffClearance + CuffThickness + SleeveClearance;
            var sleeveMesh = SaveMesh(Tube($"HB_PlayerHand_{tag}_Sleeve", wrist, toElbow, back, across, section, half,
                new[]
                {
                    (sleeveStart, sleeveFront), (sleeveStart + 0.03f, sleeveFront + SleeveFlare * 0.15f), (sleeveStart + 0.08f, sleeveFront + SleeveFlare * 0.45f),
                    (sleeveStart + 0.13f, sleeveFront + SleeveFlare * 0.75f), (SleeveEnd, sleeveFront + SleeveFlare),
                }, SleeveThickness, 0.015f, true),
                $"{MeshFolder}/HB_PlayerHand_{tag}_Sleeve.asset");

            // prefab
            var root = new GameObject($"HB_PlayerHand_{tag}");
            try
            {
                var transforms = new Dictionary<int, Transform>();
                Transform MakeBone(int b, Transform parent)
                {
                    var t = new GameObject(src.Names[b]).transform;
                    t.SetParent(parent, false);
                    Quaternion parentRot = parent == root.transform ? Quaternion.identity : boneRot[ParentOf(side, b)];
                    Vector3 parentPos = parent == root.transform ? Vector3.zero : bonePos[ParentOf(side, b)];
                    t.localPosition = Quaternion.Inverse(parentRot) * (bonePos[b] - parentPos);
                    t.localRotation = Quaternion.Inverse(parentRot) * boneRot[b];
                    transforms[b] = t;
                    return t;
                }
                Transform lower = MakeBone(side.Lower, root.transform);
                Transform hand = MakeBone(side.HandBone, lower);
                var fingerBones = new Transform[HandBones.Count];
                for (int f = 0; f < 5; f++)
                {
                    Transform parent = hand;
                    for (int j = 0; j < 4; j++)
                    {
                        parent = MakeBone(side.Chain[f * 4 + j], parent);
                        if (j < 3) fingerBones[f * 3 + j] = parent;
                    }
                }

                var skinGo = new GameObject("手");
                skinGo.transform.SetParent(root.transform, false);
                var smr = skinGo.AddComponent<SkinnedMeshRenderer>();
                smr.sharedMesh = mesh;
                smr.bones = kept.Select(b => transforms[b]).ToArray();
                smr.rootBone = hand;
                smr.sharedMaterial = skinMaterial;
                smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                smr.receiveShadows = false;
                smr.localBounds = BoundsIn(hand, root.transform, vertices, 0.03f);

                MeshRenderer cuffRenderer = StaticPart("襯衫袖口", root.transform, cuffMesh, cuffMaterial);
                MeshRenderer sleeveRenderer = StaticPart("西裝袖子", root.transform, sleeveMesh, sleeveMaterial);

                // 「指」的手勢時的食指尖（人偶裡食指第 3 節沿手指方向最遠的頂點）
                int indexTip = side.Chain[1 * 4 + 2];
                Vector3 tipBind = src.Pw[indexTip];
                float best = float.MinValue;
                for (int i = 0; i < src.V.Length; i++)
                    if (src.Dominant[i] == indexTip)
                    {
                        float d = Vector3.Dot(src.V[i] - src.Pw[side.HandBone], side.F);
                        if (d > best) { best = d; tipBind = src.V[i]; }
                    }
                Vector3 tipLocal = Quaternion.Inverse(src.Rw[indexTip]) * (tipBind - src.Pw[indexTip]);
                var pos = new Vector3[20];
                var rot = new Quaternion[20];
                Fk(src, side, pointPose, pos, rot);
                Vector3 pointTip = space.Point(pos[1 * 4 + 2] + rot[1 * 4 + 2] * tipLocal);
                Vector3 pointDir = (pointTip - space.Point(pos[1 * 4])).normalized;
                Vector3 pointUp = Vector3.ProjectOnPlane(Vector3.forward, pointDir).normalized;

                // 手背中心：手掌中心往手背最遠的頂點
                Vector3 knuckles = Vector3.zero;
                for (int f = 1; f < 5; f++) knuckles += src.Pw[side.Chain[f * 4]];
                Vector3 palm = (src.Pw[side.HandBone] + knuckles / 4f) / 2f;
                float backMost = 0f;
                for (int i = 0; i < src.V.Length; i++)
                    if (src.Dominant[i] == side.HandBone) backMost = Mathf.Max(backMost, Vector3.Dot(src.V[i] - palm, side.Back));
                Vector3 backOfHand = space.Point(palm + side.Back * backMost);

                // prefab 的手指先擺成 Relaxed（Editor 裡看起來自然；執行時 HandPoseDriver 會接手）
                for (int i = 0; i < HandBones.Count; i++) fingerBones[i].localRotation = prefabPose[i];

                var model = root.AddComponent<VrHandModel>();
                model.Configure(side.Hand, fingerBones, smr, cuffRenderer, sleeveRenderer, pointTip, pointDir, pointUp, backOfHand, length * space.Scale);

                string path = $"{Folder}/HB_PlayerHand_{tag}.prefab";
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
                int skinTris = mesh.triangles.Length / 3, cuffTris = cuffMesh.triangles.Length / 3, sleeveTris = sleeveMesh.triangles.Length / 3;
                report.AppendLine($"{tag}：縮放 {space.Scale:F4}（人偶手長 {length * 100f:F1} 公分 → {length * space.Scale * 100f:F1} 公分）；" +
                    $"三角形：手 {skinTris}（裁出 {keptTriangles}，其中 {spheres.Count} 顆關節球 {sphereTris.Count} 個三角形重做）＋袖口 {cuffTris}＋袖子 {sleeveTris} = {skinTris + cuffTris + sleeveTris}；" +
                    $"頂點 {mesh.vertexCount}；前臂截面（半軸）{half.x * 100f:F1}×{half.y * 100f:F1} 公分；指尖（指）{pointTip:F3}；手背 {backOfHand:F3}");
                return saved.GetComponent<VrHandModel>();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// 報告用：這個手勢的手指包住的管子（四根手指各擬合一個圓，圓心連線）在握把座標裡的位置：
        /// 在原點那一層離握把軸多遠、往哪裡偏，和方向差幾度。握扶桿的定義就是握把軸，所以是 0；握吊環的環比較細，中心會偏。
        /// </summary>
        static void ReportWrap(Source src, Side side, Quaternion[] pose, Space space, string what, StringBuilder report)
        {
            var pos = new Vector3[20];
            var rot = new Quaternion[20];
            Fk(src, side, pose, pos, rot);
            var centers = new Vector3[4];
            float radius = 0f;
            for (int f = 1; f < 5; f++)
            {
                Vector3 axis = rot[f * 4] * Vector3.right;
                centers[f - 1] = space.Point(CircleCenter(new[] { pos[f * 4], pos[f * 4 + 1], pos[f * 4 + 2], pos[f * 4 + 3] }, axis));
                for (int j = 0; j < 4; j++) radius += Vector3.Distance(space.Point(pos[f * 4 + j]), centers[f - 1]) / 16f;
            }
            Vector3 direction = (centers[0] - centers[3]).normalized;
            Vector3 middle = (centers[0] + centers[1] + centers[2] + centers[3]) / 4f;
            Vector3 atOrigin = middle - direction * (middle.z / Mathf.Max(1e-4f, direction.z));
            report.AppendLine($"{side.S}：{what}的手指包住的管子 在 z=0 的位置 ({atOrigin.x * 100f:F1}, {atOrigin.y * 100f:F1}) 公分、和握把軸差 {Vector3.Angle(direction, Vector3.forward):F1}°、關節到管子中心平均 {radius * 100f:F1} 公分");
        }

        static int ParentOf(Side side, int bone)
        {
            if (bone == side.HandBone) return side.Lower;
            int c = Array.IndexOf(side.Chain, bone);
            return Parent(side, c);
        }

        static BoneWeight Remap(BoneWeight w, Dictionary<int, int> remap)
        {
            var sum = new Dictionary<int, float>();
            void Add(int bone, float weight)
            {
                if (weight <= 0f) return;
                int k = remap.TryGetValue(bone, out int r) ? r : 1; // 其他骨頭（不應該有）併到手
                sum[k] = (sum.TryGetValue(k, out float s) ? s : 0f) + weight;
            }
            Add(w.boneIndex0, w.weight0);
            Add(w.boneIndex1, w.weight1);
            Add(w.boneIndex2, w.weight2);
            Add(w.boneIndex3, w.weight3);
            var top = sum.OrderByDescending(kv => kv.Value).Take(4).ToList();
            float total = top.Sum(kv => kv.Value);
            if (total <= 0f) return new BoneWeight { boneIndex0 = 1, weight0 = 1f };
            var result = new BoneWeight();
            for (int i = 0; i < top.Count; i++)
            {
                float weight = top[i].Value / total;
                switch (i)
                {
                    case 0: result.boneIndex0 = top[i].Key; result.weight0 = weight; break;
                    case 1: result.boneIndex1 = top[i].Key; result.weight1 = weight; break;
                    case 2: result.boneIndex2 = top[i].Key; result.weight2 = weight; break;
                    default: result.boneIndex3 = top[i].Key; result.weight3 = weight; break;
                }
            }
            return result;
        }

        /// <summary>保留的三角形分成一塊一塊（同位置的頂點當成同一點），回傳每塊的三角形起點。</summary>
        static List<List<int>> Islands(Source src, List<int> tris)
        {
            var weld = new Dictionary<Vector3Int, int>();
            var parent = new Dictionary<int, int>();
            int Key(int v)
            {
                Vector3 p = src.V[v] * 20000f;
                var k = new Vector3Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y), Mathf.RoundToInt(p.z));
                if (!weld.TryGetValue(k, out int id))
                {
                    id = weld.Count;
                    weld[k] = id;
                    parent[id] = id;
                }
                return id;
            }
            int Find(int x)
            {
                while (parent[x] != x)
                {
                    parent[x] = parent[parent[x]];
                    x = parent[x];
                }
                return x;
            }
            var triKey = new int[tris.Count / 3];
            for (int t = 0; t < tris.Count; t += 3)
            {
                int a = Find(Key(tris[t])), b = Find(Key(tris[t + 1])), c = Find(Key(tris[t + 2]));
                if (a != b) parent[a] = b;
                c = Find(c);
                b = Find(b);
                if (c != b) parent[c] = b;
            }
            var groups = new Dictionary<int, List<int>>();
            for (int t = 0; t < tris.Count; t += 3)
            {
                int r = Find(Key(tris[t]));
                if (!groups.TryGetValue(r, out var list)) groups[r] = list = new List<int>();
                list.Add(t);
            }
            return groups.Values.ToList();
        }

        /// <summary>
        /// 重做一顆關節球：經緯線的球，每個方向的半徑從球心往外射到原本的表面量出來（稍扁的橢球也照原形狀），
        /// 法向量照打到的三角形內插，權重照最近的原始頂點（關節兩邊骨頭的混合照舊）。
        /// </summary>
        static void AddSphere(Source src, Space space, Vector3 center, Vector3 axis, List<int> original, List<int> originalTris, Dictionary<int, int> remap,
            List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs, List<BoneWeight> weights, List<int> indices)
        {
            Vector3 e1 = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 e2 = Vector3.Cross(axis, e1);
            float fallback = original.Average(v => Vector3.Distance(src.V[v], center));
            int start = vertices.Count;
            void Add(Vector3 direction)
            {
                float distance = fallback;
                Vector3 normal = direction;
                float best = -1f;
                for (int t = 0; t < originalTris.Count; t += 3)
                {
                    int a = originalTris[t], b = originalTris[t + 1], c = originalTris[t + 2];
                    if (!RayTriangle(center, direction, src.V[a], src.V[b], src.V[c], out float hit, out float u, out float w) || hit <= best) continue;
                    best = hit;
                    distance = hit;
                    normal = (src.N[a] * (1f - u - w) + src.N[b] * u + src.N[c] * w).normalized;
                }
                Vector3 p = center + direction * distance;
                int nearest = original[0];
                float bestDistance = float.MaxValue;
                foreach (int v in original)
                {
                    float d = (src.V[v] - p).sqrMagnitude;
                    if (d < bestDistance) { bestDistance = d; nearest = v; }
                }
                vertices.Add(space.Point(p));
                normals.Add(space.Direction(normal).normalized);
                uvs.Add(src.Uv[nearest]);
                weights.Add(Remap(src.W[nearest], remap));
            }
            Add(axis);
            for (int ring = 1; ring < SphereRings; ring++)
            {
                float theta = Mathf.PI * ring / SphereRings;
                for (int s = 0; s < SphereSegments; s++)
                {
                    float phi = 2f * Mathf.PI * s / SphereSegments;
                    Add(axis * Mathf.Cos(theta) + (e1 * Mathf.Cos(phi) + e2 * Mathf.Sin(phi)) * Mathf.Sin(theta));
                }
            }
            Add(-axis);
            int north = start, south = vertices.Count - 1;
            int RingVertex(int ring, int s) => start + 1 + (ring - 1) * SphereSegments + (s % SphereSegments);
            for (int s = 0; s < SphereSegments; s++)
            {
                Triangle(vertices, indices, north, RingVertex(1, s), RingVertex(1, s + 1), center, space);
                for (int ring = 1; ring < SphereRings - 1; ring++)
                {
                    Triangle(vertices, indices, RingVertex(ring, s), RingVertex(ring + 1, s), RingVertex(ring + 1, s + 1), center, space);
                    Triangle(vertices, indices, RingVertex(ring, s), RingVertex(ring + 1, s + 1), RingVertex(ring, s + 1), center, space);
                }
                Triangle(vertices, indices, south, RingVertex(SphereRings - 1, s + 1), RingVertex(SphereRings - 1, s), center, space);
            }
        }

        /// <summary>射線和三角形的交點（Möller–Trumbore，兩面都算）：hit 是沿射線的距離，u、w 是 b、c 的重心座標。</summary>
        static bool RayTriangle(Vector3 origin, Vector3 direction, Vector3 a, Vector3 b, Vector3 c, out float hit, out float u, out float w)
        {
            hit = u = w = 0f;
            Vector3 ab = b - a, ac = c - a;
            Vector3 p = Vector3.Cross(direction, ac);
            float det = Vector3.Dot(ab, p);
            if (Mathf.Abs(det) < 1e-12f) return false;
            float inv = 1f / det;
            Vector3 s = origin - a;
            u = Vector3.Dot(s, p) * inv;
            if (u < -1e-4f || u > 1f + 1e-4f) return false;
            Vector3 q = Vector3.Cross(s, ab);
            w = Vector3.Dot(direction, q) * inv;
            if (w < -1e-4f || u + w > 1f + 1e-4f) return false;
            hit = Vector3.Dot(ac, q) * inv;
            return hit > 0f;
        }

        /// <summary>加一個朝外（離開 center）的三角形：照幾何法向量決定頂點順序（Unity 的正面是順時針）。</summary>
        static void Triangle(List<Vector3> vertices, List<int> indices, int a, int b, int c, Vector3 center, Space space)
        {
            Vector3 pa = vertices[a], pb = vertices[b], pc = vertices[c];
            Vector3 outward = (pa + pb + pc) / 3f - space.Point(center);
            if (Vector3.Dot(Vector3.Cross(pb - pa, pc - pa), outward) < 0f) (b, c) = (c, b);
            indices.Add(a);
            indices.Add(b);
            indices.Add(c);
        }

        /// <summary>
        /// 手腕附近（t 在 −0.3–5 公分）前臂和手掌根部的截面：在手背方向、橫的方向各量最大、最小，回傳中心和半軸（握把座標）。
        /// 用原始網格（還沒裁）的頂點，袖口才包得住。
        /// </summary>
        static void ForearmSection(Source src, Side side, Space space, Vector3 wrist, Vector3 toElbow, Vector3 back, Vector3 across, out Vector2 center, out Vector2 half)
        {
            float minA = float.MaxValue, maxA = float.MinValue, minB = float.MaxValue, maxB = float.MinValue;
            for (int i = 0; i < src.V.Length; i++)
            {
                int d = src.Dominant[i];
                if (d != side.Lower && d != side.HandBone && d != side.Upper && d != side.Chain[0]) continue;
                Vector3 p = space.Point(src.V[i]) - wrist;
                float t = Vector3.Dot(p, toElbow);
                if (t < -0.003f || t > 0.05f) continue;
                float a = Vector3.Dot(p, back), b = Vector3.Dot(p, across);
                minA = Mathf.Min(minA, a); maxA = Mathf.Max(maxA, a);
                minB = Mathf.Min(minB, b); maxB = Mathf.Max(maxB, b);
            }
            if (minA > maxA) throw new InvalidOperationException("量不到手腕附近的前臂");
            center = new Vector2((minA + maxA) / 2f, (minB + maxB) / 2f);
            half = new Vector2((maxA - minA) / 2f, (maxB - minB) / 2f);
        }

        /// <summary>
        /// 一段橢圓的管子（袖口、袖子）：外面照 rings（t, 往外加多少）一圈一圈接起來；前緣有厚度 thickness 的一圈，
        /// 往裡面再接 innerDepth 深的內面；closeEnd：後端封起來（從手肘那頭看不會看穿）。
        /// </summary>
        static Mesh Tube(string name, Vector3 wrist, Vector3 toElbow, Vector3 back, Vector3 across, Vector2 center, Vector2 half,
            (float t, float grow)[] rings, float thickness, float innerDepth, bool closeEnd)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var indices = new List<int>();
            Vector3 Axis(float t) => wrist + toElbow * t + back * center.x + across * center.y;
            int Ring(float t, float grow, float normalSign, bool axial)
            {
                int start = vertices.Count;
                for (int s = 0; s < TubeSegments; s++)
                {
                    float phi = 2f * Mathf.PI * s / TubeSegments;
                    float ca = Mathf.Cos(phi), sa = Mathf.Sin(phi);
                    float ra = half.x + grow, rb = half.y + grow;
                    vertices.Add(Axis(t) + back * (ra * ca) + across * (rb * sa));
                    Vector3 radial = (back * (ca / ra) + across * (sa / rb)).normalized;
                    normals.Add(axial ? -toElbow * normalSign : radial * normalSign);
                }
                return start;
            }
            void Band(int ringA, int ringB)
            {
                for (int s = 0; s < TubeSegments; s++)
                {
                    int a0 = ringA + s, a1 = ringA + (s + 1) % TubeSegments, b0 = ringB + s, b1 = ringB + (s + 1) % TubeSegments;
                    Quad(vertices, normals, indices, a0, a1, b1, b0);
                }
            }

            // 外面
            int previous = -1;
            foreach ((float t, float grow) in rings)
            {
                int ring = Ring(t, grow, 1f, false);
                if (previous >= 0) Band(previous, ring);
                previous = ring;
            }
            // 前緣（朝手的那一圈，有厚度）和往裡的內面
            (float t0, float g0) = rings[0];
            int lipOuter = Ring(t0, g0, 1f, true);
            int lipInner = Ring(t0, g0 - thickness, 1f, true);
            Band(lipOuter, lipInner);
            int innerFront = Ring(t0, g0 - thickness, -1f, false);
            int innerBack = Ring(t0 + innerDepth, g0 - thickness, -1f, false);
            Band(innerFront, innerBack);
            // 後端封起來
            if (closeEnd)
            {
                (float t1, float g1) = rings[rings.Length - 1];
                int capRing = Ring(t1, g1, -1f, true);
                int centerIndex = vertices.Count;
                vertices.Add(Axis(t1));
                normals.Add(toElbow);
                for (int s = 0; s < TubeSegments; s++)
                    OrientedTriangle(vertices, indices, centerIndex, capRing + s, capRing + (s + 1) % TubeSegments, toElbow);
                for (int s = 0; s < TubeSegments; s++) normals[capRing + s] = toElbow;
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>四邊形 a-b-c-d 拆兩個三角形，正面朝四個頂點的平均法向量。</summary>
        static void Quad(List<Vector3> vertices, List<Vector3> normals, List<int> indices, int a, int b, int c, int d)
        {
            Vector3 n = normals[a] + normals[b] + normals[c] + normals[d];
            OrientedTriangle(vertices, indices, a, b, c, n);
            OrientedTriangle(vertices, indices, a, c, d, n);
        }

        static void OrientedTriangle(List<Vector3> vertices, List<int> indices, int a, int b, int c, Vector3 front)
        {
            Vector3 pa = vertices[a], pb = vertices[b], pc = vertices[c];
            if (Vector3.Dot(Vector3.Cross(pb - pa, pc - pa), front) < 0f) (b, c) = (c, b);
            indices.Add(a);
            indices.Add(b);
            indices.Add(c);
        }

        /// <summary>蒙皮網格在根骨頭座標裡的範圍（加一點邊，手指彎起來也在裡面）。</summary>
        static Bounds BoundsIn(Transform rootBone, Transform modelRoot, List<Vector3> modelPoints, float margin)
        {
            Matrix4x4 toBone = rootBone.worldToLocalMatrix * modelRoot.localToWorldMatrix;
            var bounds = new Bounds(toBone.MultiplyPoint3x4(modelPoints[0]), Vector3.zero);
            foreach (Vector3 p in modelPoints) bounds.Encapsulate(toBone.MultiplyPoint3x4(p));
            bounds.Expand(margin * 2f);
            return bounds;
        }

        static MeshRenderer StaticPart(string name, Transform parent, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        // ---- 存檔（同路徑原地更新，GUID 不變）----

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        static Mesh SaveMesh(Mesh mesh, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            // 不用 EditorUtility.CopySerialized：它不會複製剛在記憶體裡建的網格的頂點資料（實測頂點數變 0）
            existing.Clear();
            existing.name = mesh.name;
            existing.indexFormat = mesh.indexFormat;
            existing.SetVertices(mesh.vertices);
            existing.SetNormals(mesh.normals);
            if (mesh.uv.Length == mesh.vertexCount) existing.SetUVs(0, mesh.uv);
            if (mesh.boneWeights.Length == mesh.vertexCount) existing.boneWeights = mesh.boneWeights;
            existing.bindposes = mesh.bindposes;
            existing.subMeshCount = mesh.subMeshCount;
            for (int s = 0; s < mesh.subMeshCount; s++) existing.SetTriangles(mesh.GetTriangles(s), s);
            existing.RecalculateBounds();
            UnityEngine.Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        static Material SaveMaterial(string name, Color color, Color shade)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find(ShaderName);
            if (shader == null) throw new InvalidOperationException("找不到 " + ShaderName + "（UniVRM 的套件）");
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.shaderKeywords = new string[0];
            // 不透明、單面、寫深度
            material.SetInt("_AlphaMode", 0);
            material.SetInt("_TransparentWithZWrite", 0);
            material.SetInt("_DoubleSided", 0);
            material.SetFloat("_M_CullMode", 2f);
            material.SetFloat("_M_SrcBlend", 1f);
            material.SetFloat("_M_DstBlend", 0f);
            material.SetFloat("_M_ZWrite", 1f);
            material.SetFloat("_M_AlphaToMask", 0f);
            // 兩色調：亮部、陰影色；陰影的邊不要太硬（人偶的指節很小）
            material.SetColor("_Color", color);
            material.SetColor("_ShadeColor", shade);
            material.SetFloat("_ShadingToonyFactor", 0.75f);
            material.SetFloat("_ShadingShiftFactor", -0.1f);
            material.SetFloat("_GiEqualization", 0.9f);
            material.SetColor("_EmissionColor", Color.black);
            material.SetColor("_RimColor", Color.black);
            material.SetColor("_MatcapColor", Color.black);
            material.SetFloat("_OutlineWidth", 0f);
            // 執行時 VrHand 會複製一份、再設一次；素材本身也先設好，在 Editor 裡看起來和遊戲裡一樣
            material.renderQueue = VrHand.DrawQueue;
            EditorUtility.SetDirty(material);
            return material;
        }

        static HandPose SavePose(PoseSpec spec, Quaternion[] left, Quaternion[] right)
        {
            string path = $"{PoseFolder}/HB_HandPose_{spec.Name}.asset";
            var pose = AssetDatabase.LoadAssetAtPath<HandPose>(path);
            if (pose == null)
            {
                pose = ScriptableObject.CreateInstance<HandPose>();
                AssetDatabase.CreateAsset(pose, path);
            }
            pose.Set(spec.Id, left, right);
            EditorUtility.SetDirty(pose);
            return pose;
        }

        static void WriteProvenance(StringBuilder report)
        {
            string path = Folder + "/HB_PlayerHand.provenance.json";
            string json =
                "{\n" +
                "  \"part\": \"HB_PlayerHand_L, HB_PlayerHand_R, HB_HandPose_*\",\n" +
                "  \"sources\": [\n" +
                "    {\n" +
                "      \"package\": \"Quaternius Universal Animation Library\",\n" +
                "      \"file\": \"" + SourceFbx + "\",\n" +
                "      \"license\": \"CC0 1.0 Universal\",\n" +
                "      \"licenseFile\": \"Assets/ThirdParty/Quaternius/UniversalAnimationLibrary/License.txt\",\n" +
                "      \"url\": \"https://quaternius.com\",\n" +
                "      \"used\": \"手、手指、手腕附近前臂的三角形與權重（關節球重做成較少的面）；骨頭名稱與綁定姿勢\"\n" +
                "    }\n" +
                "  ],\n" +
                "  \"generated\": \"襯衫袖口、西裝袖子、材質、七個手勢：程式產生（Agent 自製）\",\n" +
                "  \"generator\": \"Assets/Homebound/Scripts/VR/Editor/PlayerHandBuilder.cs（版本 " + BuilderVersion + "）\"\n" +
                "}\n";
            File.WriteAllText(path, json, new UTF8Encoding(false));
            AssetDatabase.ImportAsset(path);
            report.AppendLine("來源紀錄：" + path);
        }
    }
}
