using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UniGLTF;
using UniJSON;
using Homebound.Interaction;

namespace Homebound.VR.Editor
{
    /// <summary>
    /// 建立玩家的手 v1（docs/passenger-characters-and-vr-hands.md §4 第 6 步；設定在 <see cref="PlayerHandBuildSettings"/>）：
    /// <list type="number">
    /// <item>讀來源：任何人形模型。Unity 的人形模型（有 Humanoid Avatar 的 FBX、prefab）用 <c>Animator.GetBoneTransform(HumanBodyBones.*)</c>
    /// 找手、手指、前臂；StreamingAssets 底下的 VRM 檔照 VRM 裡的人形對應表找（只讀網格的數值，不解碼任何貼圖）。
    /// 不看來源的骨頭名稱（Quaternius、VRoid 的 J_Bip_…、MPFB 都一樣）。</item>
    /// <item>只依骨頭權重選出手、手指、手腕往手肘 <see cref="ForearmKeep"/> 的前臂（皮膚的子網格，見設定檔的 skinMaterialKeywords）。</item>
    /// <item>照設定檔的比例改形（例如女主角的手 → 成年男性）、可選細分一次，從關節的位置算出手的座標和每節的轉軸
    /// （不假設骨頭的軸向、不假設 T-pose），等比縮放到手長 <see cref="TargetHandLength"/>，轉到 OpenXR 的握把座標（<see cref="VrHandModel"/>）。</item>
    /// <item>七個手勢（<see cref="HandPose"/>）：角度表在 <see cref="PoseTable"/>，照指節定義；握扶桿、握吊環再自動調整彎曲的比例，
    /// 讓手指表面剛好在把手外面（<see cref="PoleRadius"/>、<see cref="StrapRadius"/>）。</item>
    /// <item>皮膚貼圖用程式畫（膚色、陰影色、指甲、指節），不用來源的貼圖；材質 MToon10，明暗、描邊照來源的皮膚材質（只讀數字）。</item>
    /// <item>程式產生白色襯衫袖口、深色西裝袖子；存成網格、貼圖、材質、prefab、手勢、HB_PlayerHands（<see cref="VrHandAssets"/>），加一份來源紀錄。</item>
    /// </list>
    /// 可以重跑：同一個路徑的資產原地更新，GUID 不變。只讀數值、不算圖（內容規則）：來源的身體不輸出、不畫。
    /// </summary>
    public static class PlayerHandBuilder
    {
        public const string Folder = "Assets/Homebound/Content/VR/Hands";
        const string BuilderVersion = "2";

        /// <summary>目標手長：腕關節（hand 骨頭）到中指尖（公尺）。玩家是高挑的 30 歲男性：18.5–19.5 公分。</summary>
        public const float TargetHandLength = 0.19f;
        /// <summary>前臂從腕關節往手肘留多長（公尺，縮放後）；其餘藏在袖子裡，直接切掉。</summary>
        public const float ForearmKeep = 0.045f;
        /// <summary>扶桿、吊環的半徑（公尺）：握的手勢自動調整到手指表面剛好在外面。</summary>
        public const float PoleRadius = 0.017f;
        public const float StrapRadius = 0.009f;
        const float GripMargin = 0.0008f;

        // ---- 袖子（公尺；t 是從腕關節往手肘的距離）----
        public const float CuffStart = 0.006f;
        public const float CuffVisible = 0.015f;
        const float CuffEnd = 0.075f;
        const float CuffClearance = 0.003f;
        const float CuffThickness = 0.0025f;
        public const float SleeveEnd = 0.19f;
        const float SleeveClearance = 0.005f;
        const float SleeveFlare = 0.012f;
        const float SleeveThickness = 0.004f;
        const int TubeSegments = 24;
        /// <summary>每隻手在皮膚貼圖上佔的正方形（像素）：兩隻手並排，貼圖是 2048×1024。</summary>
        const int HandTexture = 1024;
        /// <summary>UV 島之間留的空隙（像素），貼圖往外補色時不會混到別塊。</summary>
        const int IslandPadding = 6;

        /// <summary>
        /// 材質用 MToon10（UniVRM，女主角也是）：動漫風的兩色調。手排在透明時段畫（VrHand.DrawQueue），
        /// URP 的 Lit 會取樣到手後面的環境光遮蔽，MToon10 不會。描邊（MToonOutline）由 PC_Renderer 的 MToonOutlineRenderFeature 畫。
        /// </summary>
        public const string ShaderName = "VRM10/Universal Render Pipeline/MToon10";

        [MenuItem("Homebound/VR/重建玩家的手")]
        static void BuildFromMenu()
        {
            Debug.Log("[玩家的手] " + Build());
        }

        /// <summary>照設定檔（<see cref="PlayerHandBuildSettings.AssetPath"/>）重建遊戲用的手。</summary>
        public static string Build() => Build(PlayerHandBuildSettings.LoadOrCreate(), Folder, VrHandAssets.ResourcePath, true);

        // ---- 手勢的角度表（右手、左手各自照自己的關節算，不靠鏡像）----

        /// <summary>手指一根：張開（往拇指那一側為正，相對來源的綁定姿勢）、三個關節各彎幾度（往手心為正；0 = 和前一節成一直線，第一節是和「腕關節 → 中指根」）。</summary>
        struct Finger
        {
            public float Spread, Mcp, Pip, Dip;
            public Finger(float spread, float mcp, float pip, float dip) { Spread = spread; Mcp = mcp; Pip = pip; Dip = dip; }
            public Finger Curl(float k) => new Finger(Spread, Mcp * k, Pip * k, Dip * k);
        }

        /// <summary>拇指：三節各自指向哪裡，用手的座標寫（x 往指尖、y 往手心外、z 往拇指那一側；不用先正規化）。每節用最小旋轉轉過去。</summary>
        struct Thumb
        {
            public Vector3 Metacarpal, Proximal, Distal;
            public Thumb(Vector3 metacarpal, Vector3 proximal, Vector3 distal) { Metacarpal = metacarpal; Proximal = proximal; Distal = distal; }
        }

        sealed class PoseSpec
        {
            public HandPoseId Id;
            public string Name;
            public Thumb Thumb;
            /// <summary>食指、中指、無名指、小指。</summary>
            public Finger[] Fingers;
            /// <summary>握的手勢：自動調整彎曲比例，手指表面到「手指包住的管子」的軸剛好是這個半徑（0 = 不調整）。</summary>
            public float FitRadius;

            /// <summary>握的手勢：決定「把手的軸」用的手勢（自動調整的第一步；之後每根手指再多彎，軸不跟著動）。null = 自己。</summary>
            public PoseSpec TubeSpec;

            public PoseSpec Curl(float k) => new PoseSpec { Id = Id, Name = Name, Thumb = Thumb, Fingers = Fingers.Select(f => f.Curl(k)).ToArray(), FitRadius = FitRadius, TubeSpec = TubeSpec };
            public PoseSpec WithThumb(Thumb thumb) => new PoseSpec { Id = Id, Name = Name, Thumb = thumb, Fingers = Fingers, FitRadius = FitRadius, TubeSpec = TubeSpec };

            /// <summary>第 f 根手指（0 = 食指）的第二、三關節多彎 m 倍。</summary>
            public PoseSpec CurlTip(int f, float m)
            {
                Finger[] fingers = (Finger[])Fingers.Clone();
                fingers[f] = new Finger(fingers[f].Spread, fingers[f].Mcp, fingers[f].Pip * m, fingers[f].Dip * m);
                return new PoseSpec { Id = Id, Name = Name, Thumb = Thumb, Fingers = fingers, FitRadius = FitRadius, TubeSpec = TubeSpec };
            }
        }

        static readonly Finger[] FistFingers =
        {
            new Finger(0f, 85f, 100f, 65f), new Finger(0f, 88f, 100f, 65f), new Finger(-2f, 90f, 100f, 62f), new Finger(-5f, 90f, 95f, 60f),
        };
        /// <summary>握拳：拇指壓在食指、中指的第二節前面。</summary>
        static readonly Thumb FistThumb = new Thumb(new Vector3(0.75f, 0.42f, 0.53f), new Vector3(0.55f, 0.30f, -0.78f), new Vector3(0.25f, 0.15f, -0.96f));

        /// <summary>七個手勢（右手的角度；左手照同一張表）。改這裡再執行 Homebound/VR/重建玩家的手。</summary>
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
                // 放鬆：手指自然微彎（小指比食指彎），拇指靠在食指旁邊
                Id = HandPoseId.Relaxed, Name = "Relaxed",
                Thumb = new Thumb(new Vector3(0.70f, 0.38f, 0.60f), new Vector3(0.86f, 0.34f, 0.38f), new Vector3(0.92f, 0.30f, 0.24f)),
                Fingers = new[] { new Finger(3f, 24f, 36f, 18f), new Finger(0f, 30f, 42f, 22f), new Finger(-3f, 36f, 46f, 24f), new Finger(-7f, 42f, 48f, 24f) },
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
                Id = HandPoseId.GripStrap, Name = "Grip_Strap", FitRadius = StrapRadius,
                Thumb = new Thumb(new Vector3(0.74f, 0.42f, 0.52f), new Vector3(0.55f, 0.34f, -0.76f), new Vector3(0.28f, 0.20f, -0.94f)),
                Fingers = new[] { new Finger(0f, 60f, 88f, 55f), new Finger(0f, 64f, 88f, 55f), new Finger(-2f, 66f, 86f, 54f), new Finger(-5f, 70f, 84f, 52f) },
            },
            new PoseSpec
            {
                Id = HandPoseId.GripPole, Name = "Grip_Pole", FitRadius = PoleRadius,
                Thumb = new Thumb(new Vector3(0.72f, 0.46f, 0.52f), new Vector3(0.55f, 0.42f, -0.72f), new Vector3(0.30f, 0.32f, -0.90f)),
                Fingers = new[] { new Finger(0f, 48f, 68f, 45f), new Finger(0f, 52f, 70f, 46f), new Finger(-2f, 56f, 70f, 45f), new Finger(-5f, 60f, 68f, 44f) },
            },
        };

        // ---- 來源 ----

        /// <summary>來源皮膚材質的明暗數值（MToon10 的單位）。</summary>
        sealed class Shading
        {
            public float Toony, Shift, Gi, OutlineWidth, RimFresnel, RimLift;
            public Color OutlineColor, RimColor;
            public bool HasOutline, HasRim;
            public string From;
        }

        sealed class Source
        {
            public Vector3[] V, N;
            public Vector2[] Uv;
            public BoneWeight[] W;
            public int[] Tri;
            public string[] Names;
            public Vector3[] Pw;
            public Quaternion[] Rw;
            public int[] Dominant;
            public readonly Dictionary<HumanBodyBones, int> Human = new Dictionary<HumanBodyBones, int>();
            public string File, Kind, SkinParts;
            public Shading Shading;
            public readonly List<KeyValuePair<string, string>> Meta = new List<KeyValuePair<string, string>>();

            public int Bone(HumanBodyBones bone)
            {
                if (!Human.TryGetValue(bone, out int i) || i < 0)
                    throw new InvalidOperationException($"來源的人形對應沒有 {bone}，或這根骨頭不在皮膚網格的骨頭裡（手、前臂和 15 根手指都要對應）");
                return i;
            }

            public int BoneOrNone(HumanBodyBones bone) => Human.TryGetValue(bone, out int i) ? i : -1;

            /// <summary>只有用到的三角形的頂點才算（頂點緩衝可能是皮膚和衣服共用的）。</summary>
            public void ComputeDominant()
            {
                var used = new bool[V.Length];
                foreach (int v in Tri) used[v] = true;
                Dominant = new int[V.Length];
                for (int i = 0; i < V.Length; i++) Dominant[i] = used[i] ? DominantBone(W[i]) : -1;
            }
        }

        static int DominantBone(BoneWeight b)
        {
            int best = b.boneIndex0;
            float w = b.weight0;
            if (b.weight1 > w) { best = b.boneIndex1; w = b.weight1; }
            if (b.weight2 > w) { best = b.boneIndex2; w = b.weight2; }
            if (b.weight3 > w) best = b.boneIndex3;
            return best;
        }

        /// <summary>手（含手指、前臂、上臂）的人形骨頭。</summary>
        static IEnumerable<HumanBodyBones> ArmBones()
        {
            foreach (HandSide side in new[] { HandSide.Left, HandSide.Right })
            {
                yield return HandBones.HumanoidUpperArm(side);
                yield return HandBones.HumanoidLowerArm(side);
                yield return HandBones.HumanoidHand(side);
                for (int i = 0; i < HandBones.Count; i++) yield return HandBones.Humanoid(i, side);
            }
        }

        static string[] Keywords(PlayerHandBuildSettings settings) =>
            (settings.skinMaterialKeywords ?? "").Split(',').Select(k => k.Trim().ToLowerInvariant()).Where(k => k.Length > 0).ToArray();

        static bool IsSkin(string materialName, string[] keywords) =>
            keywords.Length == 0 || keywords.Any(k => (materialName ?? "").ToLowerInvariant().Contains(k));

        static Source Load(PlayerHandBuildSettings settings, StringBuilder report) =>
            settings.sourceModel != null ? LoadHumanoidModel(settings, report) : LoadVrm(settings, report);

        /// <summary>
        /// 來源一：Unity 的人形模型。骨頭用 Animator.GetBoneTransform(HumanBodyBones.*) 找，網格選「骨頭裡有手」而且皮膚子網格有手的頂點的 SkinnedMeshRenderer。
        /// 頂點、權重、綁定姿勢都用網格自己的座標（不管模型擺成什麼姿勢）。
        /// </summary>
        static Source LoadHumanoidModel(PlayerHandBuildSettings settings, StringBuilder report)
        {
            GameObject asset = settings.sourceModel;
            string assetPath = AssetDatabase.GetAssetPath(asset);
            var instance = UnityEngine.Object.Instantiate(asset);
            instance.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                Animator animator = instance.GetComponentInChildren<Animator>(true);
                if (animator == null || animator.avatar == null || !animator.avatar.isValid || !animator.avatar.isHuman)
                    throw new InvalidOperationException($"來源 {assetPath} 沒有 Humanoid 的 Avatar（FBX 的 Rig 要設成 Humanoid，手指也要對應）");
                var transforms = new Dictionary<HumanBodyBones, Transform>();
                foreach (HumanBodyBones b in ArmBones())
                {
                    Transform t = animator.GetBoneTransform(b);
                    if (t != null) transforms[b] = t;
                }
                string[] keywords = Keywords(settings);
                SkinnedMeshRenderer best = null;
                int bestCount = 0;
                var unreadable = new List<string>();
                foreach (SkinnedMeshRenderer smr in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    int count = CountHandVertices(smr, transforms, keywords, unreadable);
                    if (count > bestCount) { best = smr; bestCount = count; }
                }
                if (best == null && unreadable.Count > 0)
                    throw new InvalidOperationException($"來源 {assetPath} 的網格讀不到頂點和骨頭權重（{string.Join("、", unreadable)}）：請在模型的 Import Settings 把 Read/Write 打開再重建");
                if (best == null)
                    throw new InvalidOperationException($"來源 {assetPath} 找不到手的皮膚：沒有 SkinnedMeshRenderer 的骨頭裡有手，或皮膚子網格（材質名稱含「{settings.skinMaterialKeywords}」）沒有主要受手、手指影響的頂點");
                Mesh mesh = best.sharedMesh;
                var src = new Source { File = assetPath, Kind = "Unity 的人形模型" };
                try
                {
                    src.V = mesh.vertices;
                    src.N = mesh.normals;
                    src.Uv = mesh.uv;
                    src.W = mesh.boneWeights;
                }
                catch (Exception e)
                {
                    throw new InvalidOperationException($"來源 {assetPath} 的網格讀不到頂點（{e.Message}）：請把模型的 Read/Write 打開", e);
                }
                if (src.V.Length == 0 || src.W.Length != src.V.Length) throw new InvalidOperationException($"來源 {assetPath} 的網格讀不到頂點或骨頭權重：請把模型的 Read/Write 打開");
                if (src.Uv == null || src.Uv.Length != src.V.Length) throw new InvalidOperationException($"來源 {assetPath} 的網格沒有 UV");
                if (src.N == null || src.N.Length != src.V.Length) throw new InvalidOperationException($"來源 {assetPath} 的網格沒有法線");
                Material[] materials = best.sharedMaterials;
                var tri = new List<int>();
                var parts = new List<string>();
                Material skinMaterial = null;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    string name = s < materials.Length && materials[s] != null ? materials[s].name : "";
                    if (!IsSkin(name, keywords)) continue;
                    tri.AddRange(mesh.GetTriangles(s));
                    parts.Add(name);
                    if (skinMaterial == null && s < materials.Length) skinMaterial = materials[s];
                }
                src.Tri = tri.ToArray();
                src.SkinParts = string.Join("、", parts);
                Transform[] bones = best.bones;
                src.Names = bones.Select(b => b != null ? b.name : "").ToArray();
                foreach (var kv in transforms)
                {
                    int index = Array.IndexOf(bones, kv.Value);
                    if (index >= 0) src.Human[kv.Key] = index;
                }
                Matrix4x4[] bind = mesh.bindposes;
                src.Pw = new Vector3[bind.Length];
                src.Rw = new Quaternion[bind.Length];
                for (int i = 0; i < bind.Length; i++)
                {
                    Matrix4x4 w = bind[i].inverse;
                    src.Pw[i] = w.GetColumn(3);
                    src.Rw[i] = Quaternion.LookRotation(w.GetColumn(2), w.GetColumn(1));
                }
                src.Shading = ShadingFromMaterial(skinMaterial);
                src.ComputeDominant();
                src.Meta.Add(new KeyValuePair<string, string>("asset", assetPath));
                report.AppendLine($"來源：{assetPath}（Unity 的人形模型），網格 {mesh.name}（{best.name}）的子網格 {src.SkinParts}：{src.Tri.Length / 3} 個三角形；骨頭 {src.Names.Length} 根，人形對應到 {src.Human.Count} 根");
                return src;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        static int CountHandVertices(SkinnedMeshRenderer smr, Dictionary<HumanBodyBones, Transform> transforms, string[] keywords, List<string> unreadable)
        {
            Mesh mesh = smr.sharedMesh;
            if (mesh == null) return 0;
            var hand = new HashSet<int>();
            foreach (HandSide side in new[] { HandSide.Left, HandSide.Right })
            {
                if (transforms.TryGetValue(HandBones.HumanoidHand(side), out Transform h)) hand.Add(Array.IndexOf(smr.bones, h));
                for (int i = 0; i < HandBones.Count; i++)
                    if (transforms.TryGetValue(HandBones.Humanoid(i, side), out Transform t)) hand.Add(Array.IndexOf(smr.bones, t));
            }
            hand.Remove(-1);
            if (hand.Count == 0) return 0;
            BoneWeight[] weights;
            try { weights = mesh.boneWeights; }
            catch (Exception) { weights = new BoneWeight[0]; }
            if (weights.Length != mesh.vertexCount)
            {
                if (!mesh.isReadable) unreadable.Add(mesh.name);
                return 0;
            }
            Material[] materials = smr.sharedMaterials;
            int count = 0;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                string name = s < materials.Length && materials[s] != null ? materials[s].name : "";
                if (!IsSkin(name, keywords)) continue;
                foreach (int v in mesh.GetTriangles(s).Distinct())
                    if (hand.Contains(DominantBone(weights[v]))) count++;
            }
            return count;
        }

        /// <summary>
        /// 來源二：StreamingAssets 底下的 VRM 檔（0.x 或 1.0）。只讀網格的數值和 JSON（人形對應表、皮膚材質的明暗數值、授權欄位），
        /// 不解碼任何貼圖。glTF 是右手座標，換成 Unity 時 Z 變號、三角形的頂點順序反過來。
        /// </summary>
        static Source LoadVrm(PlayerHandBuildSettings settings, StringBuilder report)
        {
            string relative = (settings.sourceVrm ?? "").Replace('\\', '/').TrimStart('/');
            string assetPath = "Assets/StreamingAssets/" + relative;
            string path = Path.GetFullPath(assetPath);
            if (string.IsNullOrEmpty(relative) || !System.IO.File.Exists(path))
                throw new FileNotFoundException(
                    $"找不到來源的 VRM：{assetPath}。女主角的模型 Heroine.vrm 不進版本控制，要先把選定的模型（STATUS.md 第 1 節）複製成 Assets/StreamingAssets/Characters/Heroine.vrm 再重建；" +
                    $"或在 {PlayerHandBuildSettings.AssetPath} 改用別的人形模型（sourceModel）。", path);
            using (GltfData data = new GlbFileParser(path).Parse())
            {
                glTF g = data.GLTF;
                JsonNode root = data.Json.ParseAsJson();
                JsonNode extensions = root["extensions"];
                bool vrm1 = extensions.ContainsKey("VRMC_vrm");
                if (!vrm1 && !extensions.ContainsKey("VRM")) throw new InvalidOperationException(assetPath + " 不是 VRM（沒有 VRM 或 VRMC_vrm 擴充）");
                Dictionary<int, HumanBodyBones> human = vrm1 ? VrmHumanoid1(extensions["VRMC_vrm"]) : VrmHumanoid0(extensions["VRM"]);
                var src = new Source { File = assetPath, Kind = vrm1 ? "VRM 1.0" : "VRM 0.x" };
                ReadVrmMeta(extensions, vrm1, src);

                // 找皮膚的子網格：材質名稱符合、而且有主要受手、手指影響的頂點；只取同一個網格（同一套骨頭）
                string[] keywords = Keywords(settings);
                int bestMesh = -1, bestCount = 0;
                for (int m = 0; m < g.meshes.Count; m++)
                {
                    int node = g.nodes.FindIndex(n => n.mesh == m && n.skin >= 0);
                    if (node < 0) continue;
                    glTFSkin skin = g.skins[g.nodes[node].skin];
                    var handJoints = new HashSet<int>();
                    for (int k = 0; k < skin.joints.Length; k++)
                        if (human.TryGetValue(skin.joints[k], out HumanBodyBones hb) && IsHandOrFinger(hb)) handJoints.Add(k);
                    int count = 0;
                    foreach (glTFPrimitives p in g.meshes[m].primitives)
                    {
                        string mat = p.material.HasValue ? g.materials[p.material.Value].name : "";
                        if (!IsSkin(mat, keywords) || p.attributes.JOINTS_0 < 0) continue;
                        int[,] joints = ReadJoints(data, g, p);
                        Vector4[] weights = ReadWeights(data, g, p);
                        foreach (int v in data.GetIndicesFromAccessorIndex(p.indices).GetAsIntArray().ToArray().Distinct())
                            if (handJoints.Contains(joints[v, Dominant4(weights[v])])) count++;
                    }
                    if (count > bestCount) { bestCount = count; bestMesh = m; }
                }
                if (bestMesh < 0)
                    throw new InvalidOperationException($"{assetPath} 找不到手的皮膚：皮膚子網格（材質名稱含「{settings.skinMaterialKeywords}」）沒有主要受手、手指影響的頂點");
                int meshNode = g.nodes.FindIndex(n => n.mesh == bestMesh && n.skin >= 0);
                glTFSkin bodySkin = g.skins[g.nodes[meshNode].skin];

                var positions = new List<Vector3>();
                var normals = new List<Vector3>();
                var uvs = new List<Vector2>();
                var boneWeights = new List<BoneWeight>();
                var tris = new List<int>();
                var offsets = new Dictionary<int, int>(); // POSITION 的 accessor → 頂點的起點（子網格共用頂點緩衝時只讀一次）
                var parts = new List<string>();
                string skinMaterialName = null;
                foreach (glTFPrimitives p in g.meshes[bestMesh].primitives)
                {
                    string mat = p.material.HasValue ? g.materials[p.material.Value].name : "";
                    if (!IsSkin(mat, keywords)) continue;
                    if (p.attributes.NORMAL < 0 || p.attributes.TEXCOORD_0 < 0 || p.attributes.JOINTS_0 < 0)
                        throw new InvalidOperationException($"{assetPath} 的皮膚子網格 {mat} 缺少法線、UV 或骨頭權重");
                    if (!offsets.TryGetValue(p.attributes.POSITION, out int offset))
                    {
                        offset = positions.Count;
                        offsets[p.attributes.POSITION] = offset;
                        Vector3[] pos = data.GetArrayFromAccessor<Vector3>(p.attributes.POSITION).ToArray();
                        Vector3[] nrm = data.GetArrayFromAccessor<Vector3>(p.attributes.NORMAL).ToArray();
                        Vector2[] uv = data.GetArrayFromAccessor<Vector2>(p.attributes.TEXCOORD_0).ToArray();
                        int[,] joints = ReadJoints(data, g, p);
                        Vector4[] weights = ReadWeights(data, g, p);
                        for (int i = 0; i < pos.Length; i++)
                        {
                            positions.Add(new Vector3(pos[i].x, pos[i].y, -pos[i].z));
                            normals.Add(Unit(new Vector3(nrm[i].x, nrm[i].y, -nrm[i].z)));
                            uvs.Add(uv[i]);
                            boneWeights.Add(new BoneWeight
                            {
                                boneIndex0 = joints[i, 0], weight0 = weights[i].x,
                                boneIndex1 = joints[i, 1], weight1 = weights[i].y,
                                boneIndex2 = joints[i, 2], weight2 = weights[i].z,
                                boneIndex3 = joints[i, 3], weight3 = weights[i].w,
                            });
                        }
                    }
                    int[] idx = data.GetIndicesFromAccessorIndex(p.indices).GetAsIntArray().ToArray();
                    for (int t = 0; t < idx.Length; t += 3)
                    {
                        tris.Add(offset + idx[t]);
                        tris.Add(offset + idx[t + 2]);
                        tris.Add(offset + idx[t + 1]);
                    }
                    parts.Add(mat);
                    if (skinMaterialName == null) skinMaterialName = mat;
                }
                Matrix4x4[] ibm = data.GetArrayFromAccessor<Matrix4x4>(bodySkin.inverseBindMatrices).ToArray();
                src.V = positions.ToArray();
                src.N = normals.ToArray();
                src.Uv = uvs.ToArray();
                src.W = boneWeights.ToArray();
                src.Tri = tris.ToArray();
                src.SkinParts = string.Join("、", parts);
                src.Names = bodySkin.joints.Select(n => g.nodes[n].name).ToArray();
                src.Pw = new Vector3[ibm.Length];
                src.Rw = new Quaternion[ibm.Length];
                for (int k = 0; k < ibm.Length; k++)
                {
                    Matrix4x4 w = ibm[k].inverse;
                    Vector3 p = w.GetColumn(3);
                    Quaternion r = Quaternion.LookRotation(w.GetColumn(2), w.GetColumn(1));
                    src.Pw[k] = new Vector3(p.x, p.y, -p.z);
                    src.Rw[k] = new Quaternion(-r.x, -r.y, r.z, r.w);
                    if (human.TryGetValue(bodySkin.joints[k], out HumanBodyBones hb)) src.Human[hb] = k;
                }
                src.Shading = vrm1 ? VrmShading1(root, g, skinMaterialName) : VrmShading0(extensions["VRM"], skinMaterialName);
                src.ComputeDominant();
                report.AppendLine($"來源：{assetPath}（{src.Kind}），子網格 {src.SkinParts}：{src.Tri.Length / 3} 個三角形；骨頭 {src.Names.Length} 根，人形對應到 {src.Human.Count} 根（只讀網格的數值，沒有解碼任何貼圖）");
                return src;
            }
        }

        static bool IsHandOrFinger(HumanBodyBones b) =>
            b == HumanBodyBones.LeftHand || b == HumanBodyBones.RightHand || (b >= HumanBodyBones.LeftThumbProximal && b <= HumanBodyBones.RightLittleDistal);

        static int Dominant4(Vector4 w)
        {
            int best = 0;
            for (int k = 1; k < 4; k++) if (w[k] > w[best]) best = k;
            return best;
        }

        static int[,] ReadJoints(GltfData data, glTF g, glTFPrimitives p)
        {
            int count = g.accessors[p.attributes.POSITION].count;
            var joints = new int[count, 4];
            glComponentType type = g.accessors[p.attributes.JOINTS_0].componentType;
            if (type == glComponentType.UNSIGNED_SHORT)
            {
                UShort4[] arr = data.GetArrayFromAccessor<UShort4>(p.attributes.JOINTS_0).ToArray();
                for (int i = 0; i < count; i++) { joints[i, 0] = arr[i].x; joints[i, 1] = arr[i].y; joints[i, 2] = arr[i].z; joints[i, 3] = arr[i].w; }
            }
            else if (type == glComponentType.UNSIGNED_BYTE)
            {
                Byte4[] arr = data.GetArrayFromAccessor<Byte4>(p.attributes.JOINTS_0).ToArray();
                for (int i = 0; i < count; i++) { joints[i, 0] = arr[i].x; joints[i, 1] = arr[i].y; joints[i, 2] = arr[i].z; joints[i, 3] = arr[i].w; }
            }
            else throw new InvalidOperationException("VRM 的骨頭索引格式不支援：" + type);
            return joints;
        }

        static Vector4[] ReadWeights(GltfData data, glTF g, glTFPrimitives p)
        {
            glTFAccessor accessor = g.accessors[p.attributes.WEIGHTS_0];
            if (accessor.componentType != glComponentType.FLOAT) throw new InvalidOperationException("VRM 的骨頭權重不是 float（這個建立器只支援 float）");
            return data.GetArrayFromAccessor<Vector4>(p.attributes.WEIGHTS_0).ToArray();
        }

        /// <summary>VRM 0.x 的人形對應：骨頭名稱就是 HumanBodyBones 的名稱（第一個字小寫）。</summary>
        static Dictionary<int, HumanBodyBones> VrmHumanoid0(JsonNode vrm)
        {
            var map = new Dictionary<int, HumanBodyBones>();
            foreach (JsonNode b in vrm["humanoid"]["humanBones"].ArrayItems())
            {
                string name = b["bone"].GetString();
                if (string.IsNullOrEmpty(name)) continue;
                if (Enum.TryParse(char.ToUpperInvariant(name[0]) + name.Substring(1), out HumanBodyBones hb)) map[b["node"].GetInt32()] = hb;
            }
            return map;
        }

        /// <summary>VRM 1.0 的人形對應：拇指改名了（Metacarpal、Proximal、Distal → Unity 的 Proximal、Intermediate、Distal）。</summary>
        static Dictionary<int, HumanBodyBones> VrmHumanoid1(JsonNode vrmc)
        {
            var map = new Dictionary<int, HumanBodyBones>();
            foreach (var kv in vrmc["humanoid"]["humanBones"].ObjectItems())
            {
                string name = kv.Key.GetString();
                if (string.IsNullOrEmpty(name)) continue;
                name = name.Replace("ThumbProximal", "ThumbIntermediate").Replace("ThumbMetacarpal", "ThumbProximal");
                if (Enum.TryParse(char.ToUpperInvariant(name[0]) + name.Substring(1), out HumanBodyBones hb)) map[kv.Value["node"].GetInt32()] = hb;
            }
            return map;
        }

        /// <summary>授權欄位（文字），寫進來源紀錄。</summary>
        static void ReadVrmMeta(JsonNode extensions, bool vrm1, Source src)
        {
            try
            {
                JsonNode meta = vrm1 ? extensions["VRMC_vrm"]["meta"] : extensions["VRM"]["meta"];
                foreach (var kv in meta.ObjectItems())
                {
                    string key = kv.Key.GetString();
                    if (key == "texture" || key == "thumbnailImage") continue; // 縮圖不讀
                    string value = kv.Value.IsArray() ? string.Join(", ", kv.Value.ArrayItems().Select(x => x.IsString() ? x.GetString() : x.ToString()))
                        : kv.Value.IsString() ? kv.Value.GetString() : kv.Value.ToString();
                    src.Meta.Add(new KeyValuePair<string, string>(key, value));
                }
            }
            catch (Exception e)
            {
                src.Meta.Add(new KeyValuePair<string, string>("error", "讀不到 meta：" + e.Message));
            }
        }

        /// <summary>VRM 0.x 的 MToon 數值 → MToon10（照 UniVRM 的 MToon10Migrator 和 MigrationMToonMaterial 的換算）。</summary>
        static Shading VrmShading0(JsonNode vrm, string materialName)
        {
            if (materialName == null || !vrm.ContainsKey("materialProperties")) return null;
            foreach (JsonNode mp in vrm["materialProperties"].ArrayItems())
            {
                if (mp["name"].GetString() != materialName) continue;
                if (!mp["shader"].GetString().Contains("MToon")) return null;
                float F(string key, float fallback) => mp["floatProperties"].ContainsKey(key) ? mp["floatProperties"][key].GetSingle() : fallback;
                Color C(string key, Color fallback)
                {
                    if (!mp["vectorProperties"].ContainsKey(key)) return fallback;
                    float[] v = mp["vectorProperties"][key].ArrayItems().Select(x => x.GetSingle()).ToArray();
                    return new Color(v[0], v[1], v[2], 1f);
                }
                float toony0 = F("_ShadeToony", 0.9f), shift0 = F("_ShadeShift", 0f);
                float rangeMin = shift0, rangeMax = Mathf.Lerp(1f, shift0, toony0);
                var s = new Shading
                {
                    Toony = Mathf.Clamp01((2f - (rangeMax - rangeMin)) * 0.5f),
                    Shift = Mathf.Clamp((rangeMax + rangeMin) * 0.5f * -1f, -1f, 1f),
                    Gi = Mathf.Clamp01(1f - F("_IndirectLightIntensity", 0.1f)),
                    RimFresnel = F("_RimFresnelPower", 1f),
                    RimLift = F("_RimLift", 0f),
                    RimColor = C("_RimColor", Color.black),
                    HasRim = true,
                    From = $"{materialName}（VRM 0.x 的 MToon，照 UniVRM 的換算）",
                };
                if ((int)F("_OutlineWidthMode", 0f) == 1)
                {
                    s.HasOutline = true;
                    s.OutlineWidth = F("_OutlineWidth", 0f) * 0.01f; // 公分 → 公尺
                    s.OutlineColor = C("_OutlineColor", Color.black);
                }
                return s;
            }
            return null;
        }

        /// <summary>VRM 1.0 的 MToon（VRMC_materials_mtoon）：顏色是線性的，換回 sRGB 給 SetColor。</summary>
        static Shading VrmShading1(JsonNode root, glTF g, string materialName)
        {
            int index = g.materials.FindIndex(m => m.name == materialName);
            if (index < 0) return null;
            JsonNode material = root["materials"][index];
            if (!material.ContainsKey("extensions") || !material["extensions"].ContainsKey("VRMC_materials_mtoon")) return null;
            JsonNode mt = material["extensions"]["VRMC_materials_mtoon"];
            float F(string key, float fallback) => mt.ContainsKey(key) ? mt[key].GetSingle() : fallback;
            Color C(string key)
            {
                if (!mt.ContainsKey(key)) return Color.black;
                float[] v = mt[key].ArrayItems().Select(x => x.GetSingle()).ToArray();
                return new Color(Mathf.LinearToGammaSpace(v[0]), Mathf.LinearToGammaSpace(v[1]), Mathf.LinearToGammaSpace(v[2]), 1f);
            }
            var s = new Shading
            {
                Toony = F("shadingToonyFactor", 0.9f),
                Shift = F("shadingShiftFactor", 0f),
                Gi = F("giEqualizationFactor", 0.9f),
                RimFresnel = F("parametricRimFresnelPowerFactor", 5f),
                RimLift = F("parametricRimLiftFactor", 0f),
                RimColor = C("parametricRimColorFactor"),
                HasRim = true,
                From = $"{materialName}（VRM 1.0 的 MToon）",
            };
            if (mt.ContainsKey("outlineWidthMode") && mt["outlineWidthMode"].GetString() == "worldCoordinates")
            {
                s.HasOutline = true;
                s.OutlineWidth = F("outlineWidthFactor", 0f);
                s.OutlineColor = C("outlineColorFactor");
            }
            return s;
        }

        /// <summary>Unity 的材質：MToon10 直接讀數字；其他 shader 回傳 null（用設定檔的值）。</summary>
        static Shading ShadingFromMaterial(Material material)
        {
            if (material == null || material.shader == null || !material.shader.name.Contains("MToon10")) return null;
            var s = new Shading
            {
                Toony = material.GetFloat("_ShadingToonyFactor"),
                Shift = material.GetFloat("_ShadingShiftFactor"),
                Gi = material.GetFloat("_GiEqualization"),
                RimFresnel = material.GetFloat("_RimFresnelPower"),
                RimLift = material.GetFloat("_RimLift"),
                RimColor = material.GetColor("_RimColor"),
                HasRim = true,
                From = $"{material.name}（MToon10）",
            };
            if (material.GetInt("_OutlineWidthMode") == 1)
            {
                s.HasOutline = true;
                s.OutlineWidth = material.GetFloat("_OutlineWidth");
                s.OutlineColor = material.GetColor("_OutlineColor");
            }
            return s;
        }

        // ---- 一隻手 ----

        sealed class Side
        {
            public HandSide Hand;
            public string S;
            public int Lower, Upper, HandBone;
            /// <summary>15 根手指骨頭（順序同 HandBones；來源的骨頭索引）。</summary>
            public readonly int[] Chain = new int[HandBones.Count];
            /// <summary>每根手指的指尖（遠節的軸上，來源座標）。</summary>
            public readonly Vector3[] Tip = new Vector3[5];
            /// <summary>F 往指尖、P 往手心外（手心那一側）、T 往拇指那一側；Forearm 從手肘往腕關節。</summary>
            public Vector3 F, P, T, Forearm;
            public Vector3 Back => -P;
            /// <summary>每節彎向手心的轉軸、往拇指那一側張開的轉軸（綁定姿勢、來源座標），和綁定姿勢本來就有的彎曲（度）。</summary>
            public readonly Vector3[] Flex = new Vector3[HandBones.Count];
            public readonly Vector3[] SpreadAxis = new Vector3[HandBones.Count];
            public readonly float[] Beta0 = new float[HandBones.Count];
        }

        static Side MakeSide(Source src, HandSide hand)
        {
            var side = new Side
            {
                Hand = hand,
                S = HandBones.Suffix(hand),
                Lower = src.Bone(HandBones.HumanoidLowerArm(hand)),
                Upper = src.BoneOrNone(HandBones.HumanoidUpperArm(hand)),
                HandBone = src.Bone(HandBones.HumanoidHand(hand)),
            };
            for (int i = 0; i < HandBones.Count; i++) side.Chain[i] = src.Bone(HandBones.Humanoid(i, hand));
            Measure(src, side);
            return side;
        }

        /// <summary>從關節的位置算出手的座標、指尖、每節的轉軸（不假設骨頭的軸向、不假設 T-pose 的方向）。</summary>
        static void Measure(Source src, Side side)
        {
            Vector3 wrist = src.Pw[side.HandBone];
            side.F = (src.Pw[side.Chain[HandBones.Middle]] - wrist).normalized;
            side.T = Vector3.ProjectOnPlane(src.Pw[side.Chain[HandBones.Index]] - src.Pw[side.Chain[HandBones.Pinky]], side.F).normalized;
            Vector3 c = Vector3.Cross(side.F, side.T).normalized;
            // 手心是拇指掌骨那一側
            side.P = Vector3.Dot(src.Pw[side.Chain[HandBones.Thumb + 1]] - wrist, c) > 0f ? c : -c;
            side.Forearm = (wrist - src.Pw[side.Lower]).normalized;
            for (int f = 0; f < 5; f++) side.Tip[f] = MeasureTip(src, side, f);
            for (int f = 0; f < 5; f++)
            {
                Vector3 prev = side.F;
                for (int j = 0; j < 3; j++)
                {
                    int i = f * 3 + j;
                    Vector3 joint = src.Pw[side.Chain[i]];
                    Vector3 next = j < 2 ? src.Pw[side.Chain[i + 1]] : side.Tip[f];
                    Vector3 dir = (next - joint).normalized;
                    Vector3 palm = Vector3.ProjectOnPlane(side.P, dir).normalized;
                    Vector3 toward = Vector3.ProjectOnPlane(side.T, dir).normalized;
                    side.Flex[i] = Vector3.Cross(dir, palm).normalized;
                    side.SpreadAxis[i] = Vector3.Cross(dir, toward).normalized;
                    side.Beta0[i] = Vector3.SignedAngle(Vector3.ProjectOnPlane(prev, side.Flex[i]), Vector3.ProjectOnPlane(dir, side.Flex[i]), side.Flex[i]);
                    prev = dir;
                }
            }
        }

        /// <summary>指尖：遠節頂點的重心決定軸向，沿軸最遠的頂點投影到軸上。</summary>
        static Vector3 MeasureTip(Source src, Side side, int f)
        {
            int distal = side.Chain[f * 3 + 2];
            Vector3 joint = src.Pw[distal];
            Vector3 sum = Vector3.zero;
            int count = 0;
            for (int i = 0; i < src.V.Length; i++)
                if (src.Dominant[i] == distal) { sum += src.V[i]; count++; }
            if (count == 0) throw new InvalidOperationException($"{side.S}：{HandBones.Name(f * 3 + 2, side.Hand)}（{HandBones.Humanoid(f * 3 + 2, side.Hand)}）沒有頂點：手指的骨頭權重不對，或皮膚子網格選錯了");
            Vector3 axis = (sum / count - joint).normalized;
            float best = 0f;
            for (int i = 0; i < src.V.Length; i++)
                if (src.Dominant[i] == distal) best = Mathf.Max(best, Vector3.Dot(src.V[i] - joint, axis));
            return joint + axis * best;
        }

        /// <summary>手指是不是分開的：兩端頂點的主要骨頭屬於不同手指的第 2、3 節的邊有幾條（指尖黏在一起＝連指手套，停下來）。</summary>
        static void CheckSeparateFingers(Source src, Side side, StringBuilder report)
        {
            int Finger(int bone)
            {
                for (int f = 0; f < 5; f++)
                    if (side.Chain[f * 3 + 1] == bone || side.Chain[f * 3 + 2] == bone) return f;
                return -1;
            }
            int cross = 0;
            for (int t = 0; t < src.Tri.Length; t += 3)
                for (int e = 0; e < 3; e++)
                {
                    int a = Finger(src.Dominant[src.Tri[t + e]]), b = Finger(src.Dominant[src.Tri[t + (e + 1) % 3]]);
                    if (a >= 0 && b >= 0 && a != b) cross++;
                }
            report.AppendLine($"{side.S}：不同手指的第 2、3 節之間共用的邊 {cross} 條");
            if (cross > 0) throw new InvalidOperationException($"{side.S}：手指的第 2、3 節連在一起（{cross} 條邊），是連指手套的形狀，不能當玩家的手");
        }

        // ---- 改形（比例）----

        struct Affine
        {
            public Vector3 J, J2;
            public Matrix4x4 L, Ln;
            public Vector3 Point(Vector3 x) => J2 + L.MultiplyVector(x - J);
            public Vector3 Normal(Vector3 n) => Ln.MultiplyVector(n);
        }

        static Matrix4x4 Basis(Vector3 a0, Vector3 hint)
        {
            Vector3 a1 = Vector3.ProjectOnPlane(hint, a0).normalized;
            Vector3 a2 = Vector3.Cross(a0, a1).normalized;
            var m = Matrix4x4.identity;
            m.SetColumn(0, a0);
            m.SetColumn(1, a1);
            m.SetColumn(2, a2);
            return m;
        }

        static Affine MakeAffine(Vector3 j, Vector3 j2, Matrix4x4 basis, Vector3 scale) => new Affine
        {
            J = j,
            J2 = j2,
            L = basis * Matrix4x4.Scale(scale) * basis.transpose,
            Ln = basis * Matrix4x4.Scale(new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z)) * basis.transpose,
        };

        /// <summary>
        /// 改比例：每根骨頭在自己的軸向上縮放（前臂：截面；手掌：長、寬、厚；手指：長、粗），
        /// 關節位置跟著父骨頭的變形移動，頂點照權重混合（和蒙皮同一個方法），法線用反轉置。
        /// </summary>
        static void Reshape(Source src, Side side, HandProportions p)
        {
            var map = new Dictionary<int, Affine>();
            Vector3 elbow = src.Pw[side.Lower];
            map[side.Lower] = MakeAffine(elbow, elbow, Basis(side.Forearm, side.P), new Vector3(1f, p.wrist, p.wrist));
            Vector3 wrist = src.Pw[side.HandBone];
            map[side.HandBone] = MakeAffine(wrist, map[side.Lower].Point(wrist), Basis(side.F, side.T), new Vector3(p.palmLength, p.palmWidth, p.palmThickness));
            var newTips = new Vector3[5];
            for (int f = 0; f < 5; f++)
            {
                int parent = side.HandBone;
                Vector3 scale = f == 0 ? new Vector3(p.thumbLength, p.thumbThickness, p.thumbThickness) : new Vector3(p.fingerLength, p.fingerThickness, p.fingerThickness);
                for (int j = 0; j < 3; j++)
                {
                    int b = side.Chain[f * 3 + j];
                    Vector3 joint = src.Pw[b];
                    Vector3 next = j < 2 ? src.Pw[side.Chain[f * 3 + j + 1]] : side.Tip[f];
                    map[b] = MakeAffine(joint, map[parent].Point(joint), Basis((next - joint).normalized, side.P), scale);
                    parent = b;
                }
                newTips[f] = map[parent].Point(side.Tip[f]);
            }
            for (int i = 0; i < src.V.Length; i++)
            {
                BoneWeight w = src.W[i];
                if (!map.ContainsKey(w.boneIndex0) && !map.ContainsKey(w.boneIndex1) && !map.ContainsKey(w.boneIndex2) && !map.ContainsKey(w.boneIndex3)) continue;
                Vector3 v = src.V[i], n = src.N[i];
                Vector3 pv = Vector3.zero, pn = Vector3.zero;
                float total = 0f;
                void Add(int bone, float weight)
                {
                    if (weight <= 0f) return;
                    total += weight;
                    if (map.TryGetValue(bone, out Affine a)) { pv += a.Point(v) * weight; pn += a.Normal(n) * weight; }
                    else { pv += v * weight; pn += n * weight; }
                }
                Add(w.boneIndex0, w.weight0);
                Add(w.boneIndex1, w.weight1);
                Add(w.boneIndex2, w.weight2);
                Add(w.boneIndex3, w.weight3);
                src.V[i] = pv / Mathf.Max(1e-6f, total);
                src.N[i] = Unit(pn);
            }
            foreach (var kv in map) src.Pw[kv.Key] = kv.Value.J2;
            for (int f = 0; f < 5; f++) side.Tip[f] = newTips[f];
        }

        // ---- 裁出手 ----

        sealed class Region
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Vector2> Uv = new List<Vector2>();
            public readonly List<BoneWeight> W = new List<BoneWeight>();
            public readonly List<int> Tri = new List<int>();
            public int SourceTriangles;
            public int Dominant(int v) => DominantBone(W[v]);
        }

        /// <summary>三個頂點的主要骨頭都是手、手指，或是手腕往手肘 keep 以內的前臂（上臂）的三角形。</summary>
        static Region Extract(Source src, Side side, float keep)
        {
            bool InRegion(int v)
            {
                int d = src.Dominant[v];
                if (d < 0) return false;
                if (d == side.HandBone || Array.IndexOf(side.Chain, d) >= 0) return true;
                if (d != side.Lower && d != side.Upper) return false;
                return Vector3.Dot(src.Pw[side.HandBone] - src.V[v], side.Forearm) <= keep;
            }
            var region = new Region();
            var map = new Dictionary<int, int>();
            for (int t = 0; t < src.Tri.Length; t += 3)
            {
                if (!InRegion(src.Tri[t]) || !InRegion(src.Tri[t + 1]) || !InRegion(src.Tri[t + 2])) continue;
                region.SourceTriangles++;
                for (int e = 0; e < 3; e++)
                {
                    int v = src.Tri[t + e];
                    if (!map.TryGetValue(v, out int nv))
                    {
                        nv = region.V.Count;
                        map[v] = nv;
                        region.V.Add(src.V[v]);
                        region.N.Add(src.N[v]);
                        region.Uv.Add(src.Uv[v]);
                        region.W.Add(src.W[v]);
                    }
                    region.Tri.Add(nv);
                }
            }
            return region;
        }

        /// <summary>腕關節到中指尖：中指第 3 節為主的頂點，沿「腕關節 → 中指根」方向最遠的距離（和 VrHandTests 的量法相同）。</summary>
        static float HandLength(IList<Vector3> v, Func<int, int> dominant, int count, Vector3 wrist, Vector3 middleRoot, int middleTip)
        {
            Vector3 dir = (middleRoot - wrist).normalized;
            float length = 0f;
            for (int i = 0; i < count; i++)
                if (dominant(i) == middleTip) length = Mathf.Max(length, Vector3.Dot(v[i] - wrist, dir));
            return length;
        }

        // ---- 細分（Phong 式：原本的頂點不動，新的邊中點照兩端的法線往外鼓，不會縮小）----

        const float HardEdgeAngle = 60f;

        static Vector3Int Quantize(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 100000f), Mathf.RoundToInt(p.y * 100000f), Mathf.RoundToInt(p.z * 100000f));

        /// <summary>單位向量。不用 Vector3.normalized：長度小於 1e-5 時它回傳零向量（細分後指尖的小三角形，面積向量只有 1e-6 左右）。</summary>
        static Vector3 Unit(Vector3 v)
        {
            float m = v.magnitude;
            return m > 0f ? v / m : Vector3.zero;
        }

        /// <summary>
        /// 同一個位置的頂點分組：位置相同、法線相差不到 60 度的算同一組（UV 接縫）；相差更多的是硬邊（例如她的指甲邊緣），各自一組。
        /// 回傳每個頂點的組別；positionGroup 是只看位置的組別，hard 標出有硬邊的位置。
        /// </summary>
        static int[] NormalGroups(List<Vector3> v, List<Vector3> n, out int[] positionGroup, out bool[] hard)
        {
            var byPos = new Dictionary<Vector3Int, List<int>>();
            positionGroup = new int[v.Count];
            for (int i = 0; i < v.Count; i++)
            {
                Vector3Int k = Quantize(v[i]);
                if (!byPos.TryGetValue(k, out var list)) byPos[k] = list = new List<int>();
                list.Add(i);
            }
            var group = new int[v.Count];
            hard = new bool[byPos.Count];
            int groups = 0, p = 0;
            foreach (List<int> list in byPos.Values)
            {
                var reps = new List<int>();
                foreach (int i in list)
                {
                    positionGroup[i] = p;
                    int found = reps.FindIndex(r => Vector3.Angle(n[i], n[r]) < HardEdgeAngle);
                    if (found < 0)
                    {
                        reps.Add(i);
                        group[i] = groups++;
                    }
                    else group[i] = group[reps[found]];
                }
                hard[p] = reps.Count > 1;
                p++;
            }
            return group;
        }

        static void Subdivide(Region r, float alpha = 0.75f)
        {
            int[] grp = NormalGroups(r.V, r.N, out int[] pos, out bool[] hard);
            var normalSum = new Vector3[hard.Length];
            for (int i = 0; i < r.V.Count; i++) normalSum[pos[i]] += r.N[i];
            var made = new Dictionary<(int, int, int, int), int>();
            int Mid(int a, int b)
            {
                Vector2 uv = (r.Uv[a] + r.Uv[b]) * 0.5f;
                var key = (Mathf.Min(grp[a], grp[b]), Mathf.Max(grp[a], grp[b]), Mathf.RoundToInt(uv.x * 1000000f), Mathf.RoundToInt(uv.y * 1000000f));
                if (made.TryGetValue(key, out int index)) return index;
                int wa = pos[a], wb = pos[b];
                Vector3 pa = r.V[a], pb = r.V[b];
                Vector3 m = (pa + pb) * 0.5f;
                Vector3 p = m;
                if (!hard[wa] && !hard[wb])
                {
                    // 兩端都不是硬邊：照兩端的平滑法線往外鼓（同一條邊兩側算出來的位置一定相同，不會裂開）
                    Vector3 na = Unit(normalSum[wa]), nb = Unit(normalSum[wb]);
                    Vector3 qa = m - Vector3.Dot(m - pa, na) * na;
                    Vector3 qb = m - Vector3.Dot(m - pb, nb) * nb;
                    p = Vector3.Lerp(m, (qa + qb) * 0.5f, alpha);
                }
                index = r.V.Count;
                r.V.Add(p);
                r.N.Add(Unit(r.N[a] + r.N[b]));
                r.Uv.Add(uv);
                r.W.Add(BlendWeights(r.W[a], r.W[b]));
                made[key] = index;
                return index;
            }
            int[] old = r.Tri.ToArray();
            r.Tri.Clear();
            for (int t = 0; t < old.Length; t += 3)
            {
                int a = old[t], b = old[t + 1], c = old[t + 2];
                int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                r.Tri.AddRange(new[] { a, ab, ca, ab, b, bc, ca, bc, c, ab, bc, ca });
            }
            RecalculateNormals(r);
        }

        /// <summary>照幾何重算平滑法線：同一組（位置相同、原本的法線相近）的頂點一起算，UV 接縫不會有明暗的縫、硬邊照舊。</summary>
        static void RecalculateNormals(Region r)
        {
            int[] grp = NormalGroups(r.V, r.N, out _, out _);
            var sum = new Dictionary<int, Vector3>();
            for (int t = 0; t < r.Tri.Count; t += 3)
            {
                Vector3 a = r.V[r.Tri[t]], b = r.V[r.Tri[t + 1]], c = r.V[r.Tri[t + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a); // 面積加權
                for (int e = 0; e < 3; e++)
                {
                    int g = grp[r.Tri[t + e]];
                    sum[g] = (sum.TryGetValue(g, out Vector3 x) ? x : Vector3.zero) + n;
                }
            }
            for (int i = 0; i < r.V.Count; i++)
                if (sum.TryGetValue(grp[i], out Vector3 n) && n.sqrMagnitude > 1e-30f) r.N[i] = Unit(n);
        }

        static BoneWeight BlendWeights(BoneWeight a, BoneWeight b)
        {
            var sum = new Dictionary<int, float>();
            void Add(int bone, float w) { if (w > 0f) sum[bone] = (sum.TryGetValue(bone, out float s) ? s : 0f) + w * 0.5f; }
            Add(a.boneIndex0, a.weight0); Add(a.boneIndex1, a.weight1); Add(a.boneIndex2, a.weight2); Add(a.boneIndex3, a.weight3);
            Add(b.boneIndex0, b.weight0); Add(b.boneIndex1, b.weight1); Add(b.boneIndex2, b.weight2); Add(b.boneIndex3, b.weight3);
            return TopFour(sum);
        }

        static BoneWeight TopFour(Dictionary<int, float> sum)
        {
            var top = sum.OrderByDescending(kv => kv.Value).Take(4).ToList();
            float total = top.Sum(kv => kv.Value);
            var result = new BoneWeight();
            if (total <= 0f) return result;
            for (int i = 0; i < top.Count; i++)
            {
                float w = top[i].Value / total;
                switch (i)
                {
                    case 0: result.boneIndex0 = top[i].Key; result.weight0 = w; break;
                    case 1: result.boneIndex1 = top[i].Key; result.weight1 = w; break;
                    case 2: result.boneIndex2 = top[i].Key; result.weight2 = w; break;
                    default: result.boneIndex3 = top[i].Key; result.weight3 = w; break;
                }
            }
            return result;
        }

        // ---- 手勢 ----

        static Quaternion BindLocal(Source src, int parent, int bone) => Quaternion.Inverse(src.Rw[parent]) * src.Rw[bone];

        /// <summary>
        /// 15 根骨頭的區域旋轉。手指：先往拇指那一側張開（相對綁定姿勢），再彎向手心——彎曲是絕對角度：
        /// 0 度是和前一節成一直線，扣掉綁定姿勢本來就有的彎曲（例如 MPFB 的手本來就微彎）。
        /// 拇指：三節依序用最小旋轉轉到角度表的方向（手的座標）。左右手各自在自己的座標裡算，不靠鏡像。
        /// </summary>
        static Quaternion[] PoseLocals(Source src, Side side, PoseSpec spec)
        {
            var local = new Quaternion[HandBones.Count];
            Vector3[] aims = { spec.Thumb.Metacarpal, spec.Thumb.Proximal, spec.Thumb.Distal };
            Quaternion parentWorld = src.Rw[side.HandBone];
            int parent = side.HandBone;
            for (int j = 0; j < 3; j++)
            {
                int bone = side.Chain[j];
                Vector3 next = j < 2 ? src.Pw[side.Chain[j + 1]] : side.Tip[0];
                Quaternion world = parentWorld * BindLocal(src, parent, bone);
                Vector3 along = world * (Quaternion.Inverse(src.Rw[bone]) * (next - src.Pw[bone])).normalized;
                Vector3 target = (side.F * aims[j].x + side.P * aims[j].y + side.T * aims[j].z).normalized;
                world = Quaternion.FromToRotation(along, target) * world;
                local[j] = Quaternion.Inverse(parentWorld) * world;
                parentWorld = world;
                parent = bone;
            }
            for (int f = 1; f < 5; f++)
            {
                Finger a = spec.Fingers[f - 1];
                float[] angles = { a.Mcp, a.Pip, a.Dip };
                int prev = side.HandBone;
                for (int j = 0; j < 3; j++)
                {
                    int i = f * 3 + j, bone = side.Chain[i];
                    Quaternion inv = Quaternion.Inverse(src.Rw[bone]);
                    Quaternion q = BindLocal(src, prev, bone);
                    if (j == 0) q *= Quaternion.AngleAxis(a.Spread, inv * side.SpreadAxis[i]);
                    q *= Quaternion.AngleAxis(angles[j] - side.Beta0[i], inv * side.Flex[i]);
                    local[i] = q;
                    prev = bone;
                }
            }
            return local;
        }

        /// <summary>照區域旋轉算出每根手指 4 個點（01、02、03 的關節、指尖）的位置和所在骨頭的旋轉（來源座標，手腕不動）。</summary>
        static void Fk(Source src, Side side, Quaternion[] local, Vector3[] pos, Quaternion[] rot)
        {
            for (int f = 0; f < 5; f++)
            {
                Vector3 p = src.Pw[side.HandBone];
                Quaternion r = src.Rw[side.HandBone];
                int parent = side.HandBone;
                for (int j = 0; j < 4; j++)
                {
                    Vector3 target = j < 3 ? src.Pw[side.Chain[f * 3 + j]] : side.Tip[f];
                    p += r * (Quaternion.Inverse(src.Rw[parent]) * (target - src.Pw[parent]));
                    if (j < 3)
                    {
                        r *= local[f * 3 + j];
                        parent = side.Chain[f * 3 + j];
                    }
                    pos[f * 4 + j] = p;
                    rot[f * 4 + j] = r;
                }
            }
        }

        /// <summary>照手勢把頂點蒙皮（來源座標）：只動手指骨頭，其他骨頭不動。</summary>
        static Vector3[] SkinRegion(Source src, Side side, Region region, Quaternion[] local)
        {
            var world = new Dictionary<int, Matrix4x4>();
            for (int f = 0; f < 5; f++)
            {
                Vector3 p = src.Pw[side.HandBone];
                Quaternion r = src.Rw[side.HandBone];
                int parent = side.HandBone;
                for (int j = 0; j < 3; j++)
                {
                    int b = side.Chain[f * 3 + j];
                    p += r * (Quaternion.Inverse(src.Rw[parent]) * (src.Pw[b] - src.Pw[parent]));
                    r *= local[f * 3 + j];
                    world[b] = Matrix4x4.TRS(p, r, Vector3.one) * Matrix4x4.TRS(src.Pw[b], src.Rw[b], Vector3.one).inverse;
                    parent = b;
                }
            }
            var result = new Vector3[region.V.Count];
            for (int i = 0; i < region.V.Count; i++)
            {
                BoneWeight w = region.W[i];
                Vector3 v = region.V[i], sum = Vector3.zero;
                float total = 0f;
                void Add(int bone, float weight)
                {
                    if (weight <= 0f) return;
                    sum += (world.TryGetValue(bone, out Matrix4x4 m) ? m.MultiplyPoint3x4(v) : v) * weight;
                    total += weight;
                }
                Add(w.boneIndex0, w.weight0);
                Add(w.boneIndex1, w.weight1);
                Add(w.boneIndex2, w.weight2);
                Add(w.boneIndex3, w.weight3);
                result[i] = total > 0f ? sum / total : v;
            }
            return result;
        }

        /// <summary>這個手勢的手指（食指到小指）包住的管子：每根手指 4 個點擬合一個圓，圓心連線。回傳管子上的一點和方向（小指 → 食指）。</summary>
        static void WrapTube(Source src, Side side, Quaternion[] pose, out Vector3 point, out Vector3 direction)
        {
            var pos = new Vector3[20];
            var rot = new Quaternion[20];
            Fk(src, side, pose, pos, rot);
            var centers = new Vector3[4];
            for (int f = 1; f < 5; f++)
            {
                int b = side.Chain[f * 3];
                Vector3 axis = rot[f * 4] * (Quaternion.Inverse(src.Rw[b]) * side.Flex[f * 3]);
                centers[f - 1] = CircleCenter(new[] { pos[f * 4], pos[f * 4 + 1], pos[f * 4 + 2], pos[f * 4 + 3] }, axis);
            }
            direction = (centers[0] - centers[3]).normalized;
            point = (centers[0] + centers[1] + centers[2] + centers[3]) / 4f;
        }

        /// <summary>手指的表面到管子軸的最近距離：thumb = true 是拇指，否則是食指到小指（finger ≥ 0 時只看那一根，0 = 食指）。</summary>
        static float Clearance(Vector3[] posed, Region region, Side side, Vector3 point, Vector3 direction, bool thumb, int finger = -1)
        {
            var bones = new HashSet<int>(thumb ? side.Chain.Take(3) : finger >= 0 ? side.Chain.Skip(3 + finger * 3).Take(3) : side.Chain.Skip(3));
            float min = float.MaxValue;
            for (int i = 0; i < posed.Length; i++)
            {
                if (!bones.Contains(region.Dominant(i))) continue;
                min = Mathf.Min(min, Vector3.ProjectOnPlane(posed[i] - point, direction).magnitude);
            }
            return min;
        }

        /// <summary>
        /// 握的手勢自動配合手指的長度和粗細：四指的彎曲角度一起乘上 k（二分搜尋），讓手指表面到「手指包住的管子」的軸剛好是把手半徑＋一點點。
        /// 來源座標的半徑 = 公尺 ÷ 縮放。回傳調整後的手勢和 k。
        /// </summary>
        static PoseSpec FitGrip(Source src, Side side, Region region, PoseSpec spec, float scale, StringBuilder report)
        {
            float target = (spec.FitRadius + GripMargin) / scale;
            // 第一步：四指一起乘上 k，最靠近軸的地方剛好在把手外面；這時手指包住的管子就是把手的軸（之後固定）
            float lo = 0.3f, hi = 1.5f;
            for (int iteration = 0; iteration < 16; iteration++)
            {
                float k = (lo + hi) * 0.5f;
                Quaternion[] pose = PoseLocals(src, side, spec.Curl(k));
                WrapTube(src, side, pose, out Vector3 point, out Vector3 direction);
                float clearance = Clearance(SkinRegion(src, side, region, pose), region, side, point, direction, false);
                if (clearance > target) lo = k; else hi = k;
            }
            PoseSpec tube = spec.Curl(lo);
            PoseSpec fitted = tube;
            fitted.TubeSpec = tube;
            WrapTube(src, side, PoseLocals(src, side, tube), out Vector3 tubePoint, out Vector3 tubeDirection);

            // 第二步：每根手指的第二、三關節各自再多彎，直到那根手指也貼到把手（指尖不會浮在把手外面）
            var tips = new float[4];
            for (int f = 0; f < 4; f++)
            {
                float a = 1f, b = 2.2f;
                for (int iteration = 0; iteration < 14; iteration++)
                {
                    float m = (a + b) * 0.5f;
                    Quaternion[] pose = PoseLocals(src, side, fitted.CurlTip(f, m));
                    if (Clearance(SkinRegion(src, side, region, pose), region, side, tubePoint, tubeDirection, false, f) >= target) a = m; else b = m;
                }
                tips[f] = a;
                fitted = fitted.CurlTip(f, a);
            }

            // 第三步：拇指太靠近軸（插進把手）：拇指的第二、三節往手心外（P）推，繞在把手比較外圈，直到拇指表面也在把手外面。
            // 不往「張開」混合：那樣拇指會沿著扶桿往上伸直，像在比讚
            float push = 0f;
            if (Clearance(SkinRegion(src, side, region, PoseLocals(src, side, fitted)), region, side, tubePoint, tubeDirection, true) < target)
            {
                float a = 0f, b = 1f;
                for (int iteration = 0; iteration < 14; iteration++)
                {
                    float t = (a + b) * 0.5f;
                    Quaternion[] pose = PoseLocals(src, side, fitted.WithThumb(PushThumb(fitted.Thumb, t)));
                    if (Clearance(SkinRegion(src, side, region, pose), region, side, tubePoint, tubeDirection, true) >= target) b = t; else a = t;
                }
                push = b;
                fitted = fitted.WithThumb(PushThumb(fitted.Thumb, b));
            }
            Vector3[] posed = SkinRegion(src, side, region, PoseLocals(src, side, fitted));
            string Tip(int f) => (Clearance(posed, region, side, tubePoint, tubeDirection, false, f) * scale * 100f).ToString("F2");
            report.AppendLine($"{side.S}：{spec.Name} 自動調整：四指彎曲 ×{lo:F3}，第二、三關節再各彎 ×{string.Join("/", tips.Select(t => t.ToString("F2")))}，拇指往手心外推 {push:F2}；" +
                $"表面到把手的軸：食指 {Tip(0)}、中指 {Tip(1)}、無名指 {Tip(2)}、小指 {Tip(3)}、拇指 {Clearance(posed, region, side, tubePoint, tubeDirection, true) * scale * 100f:F2} 公分（把手半徑 {spec.FitRadius * 100f:F1}）");
            return fitted;
        }

        /// <summary>拇指的第二、三節往手心外（手的座標的 y）多指 t（0–1，1 ≈ 多 45 度）。</summary>
        static Thumb PushThumb(Thumb a, float t) =>
            new Thumb(a.Metacarpal, a.Proximal.normalized + new Vector3(0f, t, 0f), a.Distal.normalized + new Vector3(0f, t * 1.2f, 0f));

        // ---- 握把座標 ----

        /// <summary>
        /// 握把座標（來源座標裡）：用「握扶桿」的手勢，手指包住的管子（+Z，小指→食指）。
        /// 原點：手掌中心（腕關節和四個指根的中間）投影到管子上。+X：右手是手背的方向、左手是手心的方向（OpenXR 的定義，兩手都朝右）。
        /// </summary>
        static void GripFrame(Source src, Side side, Quaternion[] gripPose, out Vector3 origin, out Quaternion rotation)
        {
            WrapTube(src, side, gripPose, out Vector3 a, out Vector3 z);
            Vector3 knuckles = Vector3.zero;
            for (int f = 1; f < 5; f++) knuckles += src.Pw[side.Chain[f * 3]];
            Vector3 palm = (src.Pw[side.HandBone] + knuckles / 4f) / 2f;
            origin = a + Vector3.Dot(palm - a, z) * z;
            Vector3 xWanted = side.Hand == HandSide.Right ? side.Back : side.P;
            Vector3 x = Vector3.ProjectOnPlane(xWanted, z).normalized;
            Vector3 y = Vector3.Cross(z, x);
            rotation = Quaternion.LookRotation(z, y);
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
            if (Math.Abs(d) < 1e-24) throw new InvalidOperationException("擬合圓的時候矩陣是奇異的（手指的點都在一直線上？）");
            var result = new double[3];
            for (int c = 0; c < 3; c++)
            {
                var k = (double[,])m.Clone();
                for (int r = 0; r < 3; r++) k[r, c] = b[r];
                result[c] = Det(k) / d;
            }
            return result;
        }

        sealed class Space
        {
            public Vector3 Origin;
            public Quaternion Inverse;
            public float Scale;
            public Vector3 Point(Vector3 p) => Inverse * (p - Origin) * Scale;
            public Vector3 Direction(Vector3 d) => Inverse * d;
            public Quaternion Rotation(Quaternion q) => Inverse * q;
        }

        // ---- 建立 ----

        sealed class Built
        {
            public Side Side;
            public Space Space;
            public Region Region;
            /// <summary>模型座標（握把座標）的頂點、法線、UV、三角形。</summary>
            public List<Vector3> V;
            public List<Vector3> N;
            public List<Vector2> Uv;
            public List<int> Tri;
            public HandGeo Geo;
            /// <summary>照 PoseTable 的順序。</summary>
            public Quaternion[][] Poses;
        }

        /// <summary>
        /// 照設定建立手：輸出到 folder（Meshes、Materials、Poses、Resources/setName.asset、prefab）。
        /// 預覽或測試別的來源時可以給別的資料夾，遊戲用的是 <see cref="Build()"/>。
        /// </summary>
        public static string Build(PlayerHandBuildSettings settings, string folder, string setName, bool writeProvenance)
        {
            var report = new StringBuilder();
            Source src = Load(settings, report);
            Side right = MakeSide(src, HandSide.Right);
            Side left = MakeSide(src, HandSide.Left);
            CheckSeparateFingers(src, right, report);
            CheckSeparateFingers(src, left, report);
            foreach (Side side in new[] { right, left })
                report.AppendLine($"{side.S}：綁定姿勢本來的彎曲（度）指根 {Angles(side, 0)}；第二關節 {Angles(side, 1)}；第三關節 {Angles(side, 2)}");
            HandProportions shape = settings.proportions;
            if (!shape.IsIdentity)
            {
                Reshape(src, right, shape);
                Reshape(src, left, shape);
                Measure(src, right);
                Measure(src, left);
                report.AppendLine("比例：" + shape);
            }

            PoseSpec[] specs = PoseTable();
            var built = new List<Built>();
            foreach (Side side in new[] { right, left })
            {
                int middleTip = side.Chain[HandBones.Middle + 2];
                float roughLength = HandLength(src.V, i => src.Dominant[i], src.V.Length, src.Pw[side.HandBone], src.Pw[side.Chain[HandBones.Middle]], middleTip);
                if (roughLength <= 0f) throw new InvalidOperationException($"{side.S}：量不到手長（中指第 3 節沒有頂點）");
                Region region = Extract(src, side, ForearmKeep * roughLength / TargetHandLength);
                // 握的手勢：用右手、未細分的網格調整一次（差不到 0.1 公釐）；左手用同一張調好的角度表
                if (side == right) specs = specs.Select(s => s.FitRadius > 0f ? FitGrip(src, side, region, s, TargetHandLength / roughLength, report) : s).ToArray();
                var poses = specs.Select(s => PoseLocals(src, side, s)).ToArray();
                if (settings.subdivide) Subdivide(region);
                float length = HandLength(region.V, region.Dominant, region.V.Count, src.Pw[side.HandBone], src.Pw[side.Chain[HandBones.Middle]], middleTip);
                int pole = Array.FindIndex(specs, p => p.Id == HandPoseId.GripPole);
                // 握把的軸：握扶桿的手勢自動調整時定下來的「扶桿的軸」（手指後來再彎，軸不跟著動）
                GripFrame(src, side, PoseLocals(src, side, specs[pole].TubeSpec ?? specs[pole]), out Vector3 origin, out Quaternion frame);
                var space = new Space { Origin = origin, Inverse = Quaternion.Inverse(frame), Scale = TargetHandLength / length };
                var b = new Built
                {
                    Side = side, Space = space, Region = region, Poses = poses,
                    V = region.V.Select(space.Point).ToList(),
                    N = region.N.Select(n => Unit(space.Direction(n))).ToList(),
                    Uv = new List<Vector2>(region.Uv),
                    Tri = new List<int>(region.Tri),
                };
                b.Geo = MakeGeo(src, side, space, b);
                built.Add(b);
                report.AppendLine($"{side.S}：來源手長 {length * 100f:F2} → 縮放 ×{space.Scale:F3}；裁出 {region.SourceTriangles} 個三角形 → {region.Tri.Count / 3}（{(settings.subdivide ? "細分一次" : "未細分")}）");
                CheckHandedness(src, side, b, report);
                ReportSizes(b, report);
            }

            // 貼圖：右手在左半、左手在右半；UV 一塊一塊重新排（照 3D 面積等比放大，貼圖密度一致）
            for (int k = 0; k < built.Count; k++) PackUvs(built[k], k, report);
            int height = HandTexture;

            string meshFolder = folder + "/Meshes", materialFolder = folder + "/Materials", poseFolder = folder + "/Poses", resourcesFolder = folder + "/Resources";
            EnsureFolder(folder);
            EnsureFolder(meshFolder);
            EnsureFolder(materialFolder);
            EnsureFolder(poseFolder);
            EnsureFolder(resourcesFolder);
            PaintSkin(settings, built, HandTexture * 2, height, materialFolder, out Texture2D skinTex, out Texture2D shadeTex, report);
            Shading shading = settings.shadingFromSource && src.Shading != null ? src.Shading : null;
            report.AppendLine("明暗、描邊：" + (shading != null ? "照來源 " + shading.From : "照設定檔"));
            Material skin = SaveMaterial(materialFolder, "HB_Mat_PlayerHand_Skin", Color.white, Color.white, skinTex, shadeTex, settings, shading, settings.outlineColor, true);
            Material cuff = SaveMaterial(materialFolder, "HB_Mat_PlayerHand_Cuff", settings.cuffColor, settings.cuffShade, null, null, settings, shading, settings.cuffOutline, false);
            Material sleeve = SaveMaterial(materialFolder, "HB_Mat_PlayerHand_Sleeve", settings.sleeveColor, settings.sleeveShade, null, null, settings, shading, settings.sleeveOutline, false);

            // VrHandAssets 的手勢照 HandPoseId 的順序放
            var poseAssets = new HandPose[specs.Length];
            for (int i = 0; i < specs.Length; i++)
                poseAssets[(int)specs[i].Id] = SavePose(poseFolder, specs[i], built[1].Poses[i], built[0].Poses[i]);
            int relaxed = Array.FindIndex(specs, p => p.Id == HandPoseId.Relaxed);
            int point = Array.FindIndex(specs, p => p.Id == HandPoseId.Point);
            VrHandModel rightModel = BuildPrefab(folder, meshFolder, src, built[0], built[0].Poses[point], built[0].Poses[relaxed], skin, cuff, sleeve, report);
            VrHandModel leftModel = BuildPrefab(folder, meshFolder, src, built[1], built[1].Poses[point], built[1].Poses[relaxed], skin, cuff, sleeve, report);

            string setPath = $"{resourcesFolder}/{setName}.asset";
            var set = AssetDatabase.LoadAssetAtPath<VrHandAssets>(setPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<VrHandAssets>();
                AssetDatabase.CreateAsset(set, setPath);
            }
            set.Set(leftModel, rightModel, poseAssets);
            EditorUtility.SetDirty(set);
            if (writeProvenance) WriteProvenance(folder, settings, src, shading, report);
            AssetDatabase.SaveAssets();
            report.AppendLine("完成：" + setPath);
            return report.ToString();
        }

        static string Angles(Side side, int joint) => string.Join(" ", Enumerable.Range(1, 4).Select(f => side.Beta0[f * 3 + joint].ToString("F1")));

        /// <summary>數字關卡：左右手、手腕方向、拇指那一側；面的方向（面法線和頂點法線同向）。沒通過就停下來。</summary>
        static void CheckHandedness(Source src, Side side, Built b, StringBuilder report)
        {
            Vector3 wrist = b.Space.Point(src.Pw[side.HandBone]);
            Vector3 index = b.Space.Point(src.Pw[side.Chain[HandBones.Index]]);
            Vector3 pinky = b.Space.Point(src.Pw[side.Chain[HandBones.Pinky]]);
            Vector3 back = b.Space.Direction(side.Back);
            bool right = side.Hand == HandSide.Right;
            var problems = new List<string>();
            if (right ? back.x <= 0f : back.x >= 0f) problems.Add($"手背方向 {back:F2}");
            if (wrist.y <= 0f) problems.Add($"腕關節應該在 +Y：{wrist:F3}");
            if (index.z <= pinky.z) problems.Add($"食指應該在小指的 +Z 那一側：{index.z:F3} vs {pinky.z:F3}");
            int good = 0, total = 0;
            for (int t = 0; t < b.Tri.Count; t += 3)
            {
                Vector3 pa = b.V[b.Tri[t]], pb = b.V[b.Tri[t + 1]], pc = b.V[b.Tri[t + 2]];
                Vector3 fn = Vector3.Cross(pb - pa, pc - pa);
                if (fn.sqrMagnitude < 1e-20f) continue;
                total++;
                if (Vector3.Dot(fn, b.N[b.Tri[t]] + b.N[b.Tri[t + 1]] + b.N[b.Tri[t + 2]]) > 0f) good++;
            }
            float ratio = total > 0 ? (float)good / total : 0f;
            if (ratio < 0.97f) problems.Add($"面的方向和法線同向的只有 {ratio:P1}");
            report.AppendLine($"{side.S}：數字關卡 {(problems.Count == 0 ? "通過" : "沒通過：" + string.Join("；", problems))}（面的方向同向 {ratio:P1}）");
            if (problems.Count > 0) throw new InvalidOperationException($"{side.S}：" + string.Join("；", problems));
        }

        /// <summary>尺寸（模型座標，公分）：手掌寬（指根那一圈）、食指和中指第一節的寬和厚、手腕。</summary>
        static void ReportSizes(Built b, StringBuilder report)
        {
            HandGeo g = b.Geo;
            Side side = b.Side;
            int Dom(int i) => b.Region.Dominant(i);
            float Extent(Func<int, bool> pick, Vector3 axis)
            {
                float lo = float.MaxValue, hi = float.MinValue;
                for (int i = 0; i < b.V.Count; i++)
                    if (pick(i)) { float d = Vector3.Dot(b.V[i], axis); lo = Mathf.Min(lo, d); hi = Mathf.Max(hi, d); }
                return hi > lo ? hi - lo : 0f;
            }
            string FingerSize(int f)
            {
                Vector3 a = g.J[f, 0], c = g.J[f, 1];
                Vector3 dir = (c - a).normalized;
                float len = Vector3.Distance(a, c);
                bool Pick(int i) { float t = Vector3.Dot(b.V[i] - a, dir); return Dom(i) == side.Chain[f * 3] && t > 0.3f * len && t < 0.7f * len; }
                return $"{Extent(Pick, Vector3.ProjectOnPlane(g.T, dir).normalized) * 100f:F1}×{Extent(Pick, Vector3.ProjectOnPlane(g.P, dir).normalized) * 100f:F1}";
            }
            Vector3 knuckleLine = (g.J[1, 0] + g.J[4, 0]) * 0.5f;
            float palm = Extent(i => Dom(i) == side.HandBone && Mathf.Abs(Vector3.Dot(b.V[i] - knuckleLine, g.F)) < 0.008f, g.T);
            Vector3 fore = (g.Wrist - g.Elbow).normalized;
            bool Wrist(int i)
            {
                if (Dom(i) != side.Lower && Dom(i) != side.Upper) return false;
                float t = Vector3.Dot(g.Wrist - b.V[i], fore);
                return t > 0.005f && t < 0.02f;
            }
            report.AppendLine($"{side.S}：手掌寬（指根）{palm * 100f:F1}；第一節 寬×厚：食指 {FingerSize(1)}、中指 {FingerSize(2)}、小指 {FingerSize(4)}；" +
                $"手腕 寬×厚 {Extent(Wrist, Vector3.ProjectOnPlane(g.T, fore).normalized) * 100f:F1}×{Extent(Wrist, Vector3.ProjectOnPlane(g.P, fore).normalized) * 100f:F1} 公分");
        }

        // ---- UV 重新排 ----

        /// <summary>
        /// UV 重新排：來源的 UV 島（三角形相連的一塊）各自照「3D 面積 ÷ UV 面積」等比放大（每一塊的貼圖密度一樣），
        /// 用書架式排法塞進一個正方形，島和島之間留 <see cref="IslandPadding"/> 像素；第 k 隻手放在貼圖的第 k 個半邊。
        /// 只用來源的 UV 決定怎麼切塊（接縫照舊），貼圖本身是程式畫的。
        /// </summary>
        static void PackUvs(Built b, int k, StringBuilder report)
        {
            int n = b.Uv.Count;
            int[] parent = Enumerable.Range(0, n).ToArray();
            int Find(int x)
            {
                while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; }
                return x;
            }
            void Union(int x, int y)
            {
                x = Find(x);
                y = Find(y);
                if (x != y) parent[y] = x;
            }
            for (int t = 0; t < b.Tri.Count; t += 3)
            {
                Union(b.Tri[t], b.Tri[t + 1]);
                Union(b.Tri[t], b.Tri[t + 2]);
            }
            var islands = new Dictionary<int, (List<int> verts, double area3, double areaUv)>();
            for (int i = 0; i < n; i++)
            {
                int r = Find(i);
                if (!islands.TryGetValue(r, out var island)) islands[r] = island = (new List<int>(), 0.0, 0.0);
                island.verts.Add(i);
            }
            for (int t = 0; t < b.Tri.Count; t += 3)
            {
                int r = Find(b.Tri[t]);
                var island = islands[r];
                Vector3 a = b.V[b.Tri[t]], c = b.V[b.Tri[t + 1]], d = b.V[b.Tri[t + 2]];
                Vector2 ua = b.Uv[b.Tri[t]], uc = b.Uv[b.Tri[t + 1]], ud = b.Uv[b.Tri[t + 2]];
                island.area3 += Vector3.Cross(c - a, d - a).magnitude * 0.5;
                island.areaUv += Math.Abs((uc.x - ua.x) * (ud.y - ua.y) - (ud.x - ua.x) * (uc.y - ua.y)) * 0.5;
                islands[r] = island;
            }
            double totalScale = Math.Sqrt(islands.Values.Sum(i => i.area3) / Math.Max(1e-12, islands.Values.Sum(i => i.areaUv)));
            var boxes = islands.Values.Select(i =>
            {
                Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
                foreach (int v in i.verts) { min = Vector2.Min(min, b.Uv[v]); max = Vector2.Max(max, b.Uv[v]); }
                float s = (float)(i.areaUv > 1e-12 ? Math.Sqrt(i.area3 / i.areaUv) : totalScale);
                return (verts: i.verts, min, scale: s, size: (max - min) * s);
            }).OrderByDescending(x => x.size.y).ToList();

            // 正方形的邊長 L（公尺）：二分搜尋排得下的最小值
            float area = boxes.Sum(x => x.size.x * x.size.y);
            float lo = Mathf.Sqrt(area), hi = Mathf.Sqrt(area) * 4f + boxes.Max(x => Mathf.Max(x.size.x, x.size.y));
            var offsets = new Vector2[boxes.Count];
            bool Pack(float side, bool write)
            {
                float pad = IslandPadding / (float)HandTexture * side;
                float x = 0f, y = 0f, row = 0f;
                for (int i = 0; i < boxes.Count; i++)
                {
                    Vector2 s = boxes[i].size + new Vector2(pad, pad);
                    if (s.x > side) return false;
                    if (x + s.x > side) { x = 0f; y += row; row = 0f; }
                    if (write) offsets[i] = new Vector2(x + pad * 0.5f, y + pad * 0.5f);
                    x += s.x;
                    row = Mathf.Max(row, s.y);
                }
                return y + row <= side;
            }
            for (int iteration = 0; iteration < 24; iteration++)
            {
                float mid = (lo + hi) * 0.5f;
                if (Pack(mid, false)) hi = mid; else lo = mid;
            }
            float L = hi;
            Pack(L, true);
            for (int i = 0; i < boxes.Count; i++)
                foreach (int v in boxes[i].verts)
                {
                    Vector2 p = ((b.Uv[v] - boxes[i].min) * boxes[i].scale + offsets[i]) / L;
                    b.Uv[v] = new Vector2(k * 0.5f + p.x * 0.5f, p.y);
                }
            report.AppendLine($"{b.Side.S}：UV 島 {boxes.Count} 塊，重新排進 {HandTexture}² 像素（每公分 {HandTexture / L / 100f:F0} 像素）");
        }

        // ---- 皮膚貼圖（程式畫的）----

        sealed class HandGeo
        {
            public Vector3 Wrist, Elbow, F, T, P;
            public readonly Vector3[,] J = new Vector3[5, 4];
            public readonly float[] Radius = new float[5];
            public readonly Vector3[] Dorsal = new Vector3[5];
        }

        static HandGeo MakeGeo(Source src, Side side, Space space, Built b)
        {
            var g = new HandGeo
            {
                Wrist = space.Point(src.Pw[side.HandBone]),
                Elbow = space.Point(src.Pw[side.Lower]),
                F = space.Direction(side.F).normalized,
                T = space.Direction(side.T).normalized,
                P = space.Direction(side.P).normalized,
            };
            for (int f = 0; f < 5; f++)
            {
                for (int j = 0; j < 3; j++) g.J[f, j] = space.Point(src.Pw[side.Chain[f * 3 + j]]);
                g.J[f, 3] = space.Point(side.Tip[f]);
                // 手指的半徑：第 2、3 節為主的頂點到軸的平均距離
                float sum = 0f;
                int count = 0;
                for (int i = 0; i < b.V.Count; i++)
                {
                    int d = b.Region.Dominant(i);
                    for (int j = 1; j < 3; j++)
                        if (d == side.Chain[f * 3 + j])
                        {
                            Vector3 a = g.J[f, j], c = g.J[f, j + 1];
                            sum += Vector3.ProjectOnPlane(b.V[i] - a, (c - a).normalized).magnitude;
                            count++;
                        }
                }
                g.Radius[f] = count > 0 ? sum / count : 0.008f;
                Vector3 distal = (g.J[f, 3] - g.J[f, 2]).normalized;
                // 指甲朝哪裡：四指是手背那一側；拇指偏向外側（手背和拇指那一側的中間）
                Vector3 want = f == 0 ? (-g.P * 0.75f + g.T * 0.65f) : -g.P;
                g.Dorsal[f] = Vector3.ProjectOnPlane(want, distal).normalized;
            }
            return g;
        }

        static Color Srgb(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);

        static void PaintSkin(PlayerHandBuildSettings settings, List<Built> built, int width, int height, string materialFolder, out Texture2D lit, out Texture2D shade, StringBuilder report)
        {
            var litPx = new Color[width * height];
            var shadePx = new Color[width * height];
            var filled = new bool[width * height];
            var palette = new Palette(settings.skinLit, settings.skinShade);
            int painted = 0;
            foreach (Built b in built)
            {
                for (int t = 0; t < b.Tri.Count; t += 3)
                {
                    int ia = b.Tri[t], ib = b.Tri[t + 1], ic = b.Tri[t + 2];
                    Vector2 a = new Vector2(b.Uv[ia].x * width, b.Uv[ia].y * height);
                    Vector2 bb = new Vector2(b.Uv[ib].x * width, b.Uv[ib].y * height);
                    Vector2 c = new Vector2(b.Uv[ic].x * width, b.Uv[ic].y * height);
                    float area = (bb.x - a.x) * (c.y - a.y) - (c.x - a.x) * (bb.y - a.y);
                    if (Mathf.Abs(area) < 1e-9f) continue;
                    int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, bb.x, c.x)) - 1), x1 = Mathf.Min(width - 1, Mathf.CeilToInt(Mathf.Max(a.x, bb.x, c.x)) + 1);
                    int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, bb.y, c.y)) - 1), y1 = Mathf.Min(height - 1, Mathf.CeilToInt(Mathf.Max(a.y, bb.y, c.y)) + 1);
                    for (int y = y0; y <= y1; y++)
                        for (int x = x0; x <= x1; x++)
                        {
                            Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                            float w1 = ((p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y)) / area;
                            float w2 = ((bb.x - a.x) * (p.y - a.y) - (p.x - a.x) * (bb.y - a.y)) / area;
                            float w0 = 1f - w1 - w2;
                            const float eps = -0.02f;
                            if (w0 < eps || w1 < eps || w2 < eps) continue;
                            int k = y * width + x;
                            SkinAt(palette, b.Geo, b.V[ia] * w0 + b.V[ib] * w1 + b.V[ic] * w2, out litPx[k], out shadePx[k]);
                            if (!filled[k]) painted++;
                            filled[k] = true;
                        }
                }
            }
            Dilate(litPx, shadePx, filled, width, height, 12, palette);
            lit = SaveTexture(materialFolder + "/HB_Tex_PlayerHand_Skin.png", litPx, width, height);
            shade = SaveTexture(materialFolder + "/HB_Tex_PlayerHand_SkinShade.png", shadePx, width, height);
            report.AppendLine($"皮膚貼圖 {width}×{height}（畫了 {painted} 個像素；亮部和陰影各一張）");
        }

        /// <summary>膚色和從膚色推出來的指甲、邊線、指節、淡紅（換膚色時一起變）。</summary>
        sealed class Palette
        {
            public readonly Color Lit, Shade, Blush, BlushShade, Nail, NailShade, NailTip, NailTipShade, Line, LineShade, Crease, CreaseShade;

            public Palette(Color lit, Color shade)
            {
                Lit = lit;
                Shade = shade;
                Blush = Color.Lerp(lit, Srgb(226, 140, 132), 0.55f);
                BlushShade = Color.Lerp(shade, Srgb(200, 112, 112), 0.5f);
                Nail = Color.Lerp(lit, Srgb(255, 238, 234), 0.6f);
                NailShade = Color.Lerp(shade, Srgb(236, 196, 192), 0.5f);
                NailTip = Color.Lerp(lit, Srgb(255, 250, 246), 0.85f);
                NailTipShade = Color.Lerp(shade, Srgb(240, 212, 208), 0.7f);
                Line = new Color(shade.r * 0.82f, shade.g * 0.66f, shade.b * 0.66f);
                LineShade = new Color(shade.r * 0.68f, shade.g * 0.52f, shade.b * 0.54f);
                Crease = new Color(shade.r * 0.86f, shade.g * 0.70f, shade.b * 0.68f);
                CreaseShade = new Color(shade.r * 0.74f, shade.g * 0.56f, shade.b * 0.56f);
            }
        }

        /// <summary>
        /// 一個點（模型座標）的皮膚顏色：膚色、陰影色；指甲（遠節的手背那一側，圓角、細的邊線、指尖一點白）、
        /// 指節（第二、三關節手背那一側的短紋、指根關節的淡紅）、指尖手心那一側的淡紅。
        /// </summary>
        static void SkinAt(Palette c, HandGeo g, Vector3 q, out Color litOut, out Color shadeOut)
        {
            Color lit = c.Lit;
            Color shade = c.Shade;
            void Mix(Color l, Color s, float t)
            {
                t = Mathf.Clamp01(t);
                lit = Color.Lerp(lit, l, t);
                shade = Color.Lerp(shade, s, t);
            }

            // 最近的一節手指
            int bf = -1, bj = -1;
            float bestNorm = float.MaxValue, bestS = 0f;
            for (int f = 0; f < 5; f++)
                for (int j = 0; j < 3; j++)
                {
                    Vector3 a = g.J[f, j], e = g.J[f, j + 1];
                    Vector3 ae = e - a;
                    float s = Mathf.Clamp01(Vector3.Dot(q - a, ae) / ae.sqrMagnitude);
                    float d = Vector3.Distance(q, a + ae * s) / Mathf.Max(1e-4f, g.Radius[f]);
                    if (d < bestNorm) { bestNorm = d; bf = f; bj = j; bestS = s; }
                }

            if (bf >= 0 && bestNorm < 1.9f)
            {
                Vector3 a = g.J[bf, bj], e = g.J[bf, bj + 1];
                Vector3 dir = (e - a).normalized;
                float len = Vector3.Distance(a, e);
                Vector3 radial = Vector3.ProjectOnPlane(q - (a + dir * (bestS * len)), dir);
                float rho = radial.magnitude;
                Vector3 dorsal = Vector3.ProjectOnPlane(bj == 2 || bf == 0 ? g.Dorsal[bf] : -g.P, dir).normalized;
                float phi = rho > 1e-6f ? Vector3.Angle(dorsal, radial) : 0f; // 0 = 手背正中、180 = 手心

                // 指尖、指根的手心那一側：淡紅
                if (bj == 2 && phi > 95f) Mix(c.Blush, c.BlushShade, 0.30f * Mathf.InverseLerp(0.45f, 0.95f, bestS));
                if (bj == 0 && phi > 110f) Mix(c.Blush, c.BlushShade, 0.10f);

                // 指甲
                if (bj == 2)
                {
                    float phiMax = bf == 0 ? 50f : 46f;
                    float u = Mathf.Clamp(phi / phiMax, 0f, 2f);
                    float s0 = 0.40f + 0.10f * u * u;
                    const float s1 = 0.975f;
                    float inside = Mathf.Min((bestS - s0) * len, Mathf.Min((s1 - bestS) * len, (phiMax - phi) * Mathf.Deg2Rad * Mathf.Max(rho, 0.004f)));
                    const float edge = 0.00045f;
                    if (inside > -edge)
                    {
                        if (inside > 0f)
                        {
                            float tipWhite = Mathf.InverseLerp(0.86f, 0.95f, bestS);
                            Mix(Color.Lerp(c.Nail, c.NailTip, tipWhite), Color.Lerp(c.NailShade, c.NailTipShade, tipWhite), Mathf.InverseLerp(0f, edge, inside));
                        }
                        Mix(c.Line, c.LineShade, 0.85f * (1f - Mathf.Abs(inside) / edge));
                    }
                }
            }

            // 指節：第二、三關節手背那一側的短紋；指根關節的手背淡紅
            for (int f = 1; f < 5; f++)
                for (int k = 0; k < 3; k++)
                {
                    Vector3 joint = g.J[f, k];
                    Vector3 d0 = k == 0 ? g.F : (g.J[f, k] - g.J[f, k - 1]).normalized;
                    Vector3 axis = (d0 + (g.J[f, k + 1] - g.J[f, k]).normalized).normalized;
                    Vector3 rel = q - joint;
                    float along = Vector3.Dot(rel, axis);
                    Vector3 radial = Vector3.ProjectOnPlane(rel, axis);
                    float r = g.Radius[f];
                    if (radial.magnitude > r * 1.8f || Mathf.Abs(along) > r * 1.6f) continue;
                    float phi = Vector3.Angle(-g.P, radial);
                    if (k == 0)
                    {
                        Mix(c.Blush, c.BlushShade, 0.16f * Mathf.Clamp01(1f - phi / 45f) * Mathf.Clamp01(1f - Mathf.Abs(along) / (r * 1.2f)));
                        continue;
                    }
                    if (phi > 38f) continue;
                    float fade = 1f - phi / 38f;
                    float curve = -0.12f * r * (phi / 38f) * (phi / 38f);
                    float[] lines = k == 1 ? new[] { -0.30f * r, 0.12f * r } : new[] { -0.18f * r };
                    float strength = k == 1 ? 0.42f : 0.28f;
                    foreach (float c0 in lines)
                    {
                        float w = Mathf.Clamp01(1f - Mathf.Abs(along - (c0 + curve)) / 0.00032f);
                        if (w > 0f) Mix(c.Crease, c.CreaseShade, strength * w * fade);
                    }
                }
            litOut = lit;
            shadeOut = shade;
        }

        static void Dilate(Color[] lit, Color[] shade, bool[] filled, int width, int height, int passes, Palette palette)
        {
            var next = (bool[])filled.Clone();
            for (int pass = 0; pass < passes; pass++)
            {
                bool any = false;
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                    {
                        int k = y * width + x;
                        if (filled[k]) continue;
                        Color sl = Color.clear, ss = Color.clear;
                        int n = 0;
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int nx = x + dx, ny = y + dy;
                                if (nx < 0 || ny < 0 || nx >= width || ny >= height) continue;
                                int nk = ny * width + nx;
                                if (!filled[nk]) continue;
                                sl += lit[nk];
                                ss += shade[nk];
                                n++;
                            }
                        if (n == 0) continue;
                        lit[k] = sl / n;
                        shade[k] = ss / n;
                        next[k] = true;
                        any = true;
                    }
                Array.Copy(next, filled, filled.Length);
                if (!any) break;
            }
            for (int k = 0; k < filled.Length; k++)
                if (!filled[k]) { lit[k] = palette.Lit; shade[k] = palette.Shade; }
        }

        static Texture2D SaveTexture(string path, Color[] pixels, int width, int height)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            for (int i = 0; i < pixels.Length; i++) pixels[i].a = 1f;
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 4;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ---- 網格與 prefab ----

        static VrHandModel BuildPrefab(string folder, string meshFolder, Source src, Built b, Quaternion[] pointPose, Quaternion[] prefabPose,
            Material skinMaterial, Material cuffMaterial, Material sleeveMaterial, StringBuilder report)
        {
            Side side = b.Side;
            Space space = b.Space;
            string tag = side.Hand == HandSide.Left ? "L" : "R";
            // 保留的骨頭（蒙皮用）：前臂、手、15 根手指骨頭（順序固定，VrHandTests 和截圖工具靠前兩根）
            var kept = new List<int> { side.Lower, side.HandBone };
            kept.AddRange(side.Chain);
            var remap = new Dictionary<int, int>();
            for (int k = 0; k < kept.Count; k++) remap[kept[k]] = k;
            if (side.Upper >= 0) remap[side.Upper] = 0; // 上臂的權重併到前臂（只有手肘附近才有，反正切掉了）

            var bonePos = new Dictionary<int, Vector3>();
            var boneRot = new Dictionary<int, Quaternion>();
            foreach (int bone in kept)
            {
                bonePos[bone] = space.Point(src.Pw[bone]);
                boneRot[bone] = space.Rotation(src.Rw[bone]);
            }
            var mesh = new Mesh { name = $"HB_PlayerHand_{tag}_Skin" };
            mesh.SetVertices(b.V);
            mesh.SetNormals(b.N);
            mesh.SetUVs(0, b.Uv);
            mesh.boneWeights = b.Region.W.Select(w => Remap(w, remap)).ToArray();
            mesh.bindposes = kept.Select(k => Matrix4x4.TRS(bonePos[k], boneRot[k], Vector3.one).inverse).ToArray();
            mesh.SetTriangles(b.Tri, 0);
            mesh.RecalculateBounds();
            mesh = SaveMesh(mesh, $"{meshFolder}/HB_PlayerHand_{tag}_Skin.asset");

            // 袖子
            Vector3 wrist = bonePos[side.HandBone];
            Vector3 toElbow = (bonePos[side.Lower] - wrist).normalized;
            Vector3 back = Vector3.ProjectOnPlane(space.Direction(side.Back), toElbow).normalized;
            Vector3 across = Vector3.Cross(toElbow, back).normalized;
            ForearmSection(b, side, wrist, toElbow, back, across, out Vector2 section, out Vector2 half);
            Mesh cuffMesh = SaveMesh(Tube($"HB_PlayerHand_{tag}_Cuff", wrist, toElbow, back, across, section, half,
                new[] { (CuffStart, CuffClearance), (CuffStart + 0.03f, CuffClearance), (CuffEnd, CuffClearance) }, CuffThickness, 0.012f, false),
                $"{meshFolder}/HB_PlayerHand_{tag}_Cuff.asset");
            float sleeveStart = CuffStart + CuffVisible;
            float sleeveFront = CuffClearance + CuffThickness + SleeveClearance;
            Mesh sleeveMesh = SaveMesh(Tube($"HB_PlayerHand_{tag}_Sleeve", wrist, toElbow, back, across, section, half,
                new[]
                {
                    (sleeveStart, sleeveFront), (sleeveStart + 0.03f, sleeveFront + SleeveFlare * 0.15f), (sleeveStart + 0.08f, sleeveFront + SleeveFlare * 0.45f),
                    (sleeveStart + 0.13f, sleeveFront + SleeveFlare * 0.75f), (SleeveEnd, sleeveFront + SleeveFlare),
                }, SleeveThickness, 0.015f, true),
                $"{meshFolder}/HB_PlayerHand_{tag}_Sleeve.asset");

            var root = new GameObject($"HB_PlayerHand_{tag}");
            try
            {
                var transforms = new Dictionary<int, Transform>();
                // prefab 的骨頭一律取 HandBones 的名稱（lowerarm_r、hand_r、index_01_r…），不沿用來源的名稱
                Transform MakeBone(int bone, string name, int parentBone, Transform parent)
                {
                    var t = new GameObject(name).transform;
                    t.SetParent(parent, false);
                    Quaternion parentRot = parentBone < 0 ? Quaternion.identity : boneRot[parentBone];
                    Vector3 parentPos = parentBone < 0 ? Vector3.zero : bonePos[parentBone];
                    t.localPosition = Quaternion.Inverse(parentRot) * (bonePos[bone] - parentPos);
                    t.localRotation = Quaternion.Inverse(parentRot) * boneRot[bone];
                    transforms[bone] = t;
                    return t;
                }
                Transform lower = MakeBone(side.Lower, "lowerarm_" + side.S, -1, root.transform);
                Transform hand = MakeBone(side.HandBone, "hand_" + side.S, side.Lower, lower);
                var fingerBones = new Transform[HandBones.Count];
                for (int f = 0; f < 5; f++)
                {
                    Transform parent = hand;
                    int parentBone = side.HandBone;
                    for (int j = 0; j < 3; j++)
                    {
                        int i = f * 3 + j;
                        parent = MakeBone(side.Chain[i], HandBones.Name(i, side.Hand), parentBone, parent);
                        fingerBones[i] = parent;
                        parentBone = side.Chain[i];
                    }
                }

                var skinGo = new GameObject("手");
                skinGo.transform.SetParent(root.transform, false);
                var smr = skinGo.AddComponent<SkinnedMeshRenderer>();
                smr.sharedMesh = mesh;
                smr.bones = kept.Select(k => transforms[k]).ToArray();
                smr.rootBone = hand;
                smr.sharedMaterial = skinMaterial;
                smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                smr.receiveShadows = false;
                smr.localBounds = BoundsIn(hand, root.transform, b.V, 0.03f);

                MeshRenderer cuffRenderer = StaticPart("襯衫袖口", root.transform, cuffMesh, cuffMaterial);
                MeshRenderer sleeveRenderer = StaticPart("西裝袖子", root.transform, sleeveMesh, sleeveMaterial);

                // 「指」的手勢時的食指尖：食指第 3 節為主的頂點，沿遠節方向最遠的一個
                int indexTip = side.Chain[HandBones.Index + 2];
                Vector3 distalDir = (side.Tip[1] - src.Pw[indexTip]).normalized;
                Vector3 tipBind = side.Tip[1];
                float best = float.MinValue;
                for (int i = 0; i < b.Region.V.Count; i++)
                    if (b.Region.Dominant(i) == indexTip)
                    {
                        float d = Vector3.Dot(b.Region.V[i] - src.Pw[indexTip], distalDir);
                        if (d > best) { best = d; tipBind = b.Region.V[i]; }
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
                for (int f = 1; f < 5; f++) knuckles += src.Pw[side.Chain[f * 3]];
                Vector3 palm = (src.Pw[side.HandBone] + knuckles / 4f) / 2f;
                float backMost = 0f;
                for (int i = 0; i < b.Region.V.Count; i++)
                    if (b.Region.Dominant(i) == side.HandBone) backMost = Mathf.Max(backMost, Vector3.Dot(b.Region.V[i] - palm, side.Back));
                Vector3 backOfHand = space.Point(palm + side.Back * backMost);

                // prefab 的手指先擺成 Relaxed（Editor 裡看起來自然；執行時 HandPoseDriver 會接手）
                for (int i = 0; i < HandBones.Count; i++) fingerBones[i].localRotation = prefabPose[i];

                float handLength = HandLength(b.V, i => b.Region.Dominant(i), b.V.Count, bonePos[side.HandBone], bonePos[side.Chain[HandBones.Middle]], side.Chain[HandBones.Middle + 2]);
                var model = root.AddComponent<VrHandModel>();
                model.Configure(side.Hand, fingerBones, smr, cuffRenderer, sleeveRenderer, pointTip, pointDir, pointUp, backOfHand, handLength);

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, $"{folder}/HB_PlayerHand_{tag}.prefab");
                int skinTris = b.Tri.Count / 3, cuffTris = cuffMesh.triangles.Length / 3, sleeveTris = sleeveMesh.triangles.Length / 3;
                report.AppendLine($"{tag}：三角形 手 {skinTris}＋袖口 {cuffTris}＋袖子 {sleeveTris} = {skinTris + cuffTris + sleeveTris}；頂點 {mesh.vertexCount}；手長 {handLength * 100f:F2} 公分；" +
                    $"前臂截面（半軸）{half.x * 100f:F1}×{half.y * 100f:F1} 公分；指尖（指）{pointTip:F3}，離食指第 3 節的關節 {Vector3.Distance(pointTip, space.Point(pos[1 * 4 + 2])) * 100f:F2} 公分；手背 {backOfHand:F3}");
                return saved.GetComponent<VrHandModel>();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        static BoneWeight Remap(BoneWeight w, Dictionary<int, int> remap)
        {
            var sum = new Dictionary<int, float>();
            void Add(int bone, float weight)
            {
                if (weight <= 0f) return;
                int k = remap.TryGetValue(bone, out int r) ? r : 1; // 其他骨頭（例如前臂的扭轉骨）併到手
                sum[k] = (sum.TryGetValue(k, out float s) ? s : 0f) + weight;
            }
            Add(w.boneIndex0, w.weight0);
            Add(w.boneIndex1, w.weight1);
            Add(w.boneIndex2, w.weight2);
            Add(w.boneIndex3, w.weight3);
            BoneWeight result = TopFour(sum);
            return result.weight0 > 0f ? result : new BoneWeight { boneIndex0 = 1, weight0 = 1f };
        }

        /// <summary>手腕附近（t 在 −0.3–5 公分）前臂和手掌根部的截面：在手背方向、橫的方向各量最大、最小，回傳中心和半軸（握把座標）。</summary>
        static void ForearmSection(Built b, Side side, Vector3 wrist, Vector3 toElbow, Vector3 back, Vector3 across, out Vector2 center, out Vector2 half)
        {
            float minA = float.MaxValue, maxA = float.MinValue, minB = float.MaxValue, maxB = float.MinValue;
            for (int i = 0; i < b.V.Count; i++)
            {
                int d = b.Region.Dominant(i);
                if (d != side.Lower && d != side.HandBone && d != side.Upper && d != side.Chain[0]) continue;
                Vector3 p = b.V[i] - wrist;
                float t = Vector3.Dot(p, toElbow);
                if (t < -0.003f || t > 0.05f) continue;
                float a = Vector3.Dot(p, back), c = Vector3.Dot(p, across);
                minA = Mathf.Min(minA, a); maxA = Mathf.Max(maxA, a);
                minB = Mathf.Min(minB, c); maxB = Mathf.Max(maxB, c);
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

        /// <summary>
        /// MToon10：不透明、單面、寫深度；排在透明時段（VrHand.DrawQueue，執行時 VrHand 會複製一份再設一次）。
        /// 明暗、邊緣光、描邊照來源的皮膚材質（shading），沒有的話用設定檔；描邊是世界座標的細線（MToonOutline）。
        /// </summary>
        static Material SaveMaterial(string folder, string name, Color color, Color shade, Texture2D main, Texture2D shadeTex,
            PlayerHandBuildSettings settings, Shading shading, Color outline, bool skin)
        {
            string path = $"{folder}/{name}.mat";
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
            material.SetInt("_AlphaMode", 0);
            material.SetInt("_TransparentWithZWrite", 0);
            material.SetInt("_RenderQueueOffset", 0);
            material.SetInt("_DoubleSided", 0);
            material.SetFloat("_M_CullMode", 2f);
            material.SetFloat("_M_SrcBlend", 1f);
            material.SetFloat("_M_DstBlend", 0f);
            material.SetFloat("_M_ZWrite", 1f);
            material.SetFloat("_M_AlphaToMask", 0f);
            material.SetOverrideTag("RenderType", "Opaque");
            material.SetColor("_Color", color);
            material.SetTexture("_MainTex", main);
            material.SetColor("_ShadeColor", shade);
            material.SetTexture("_ShadeTex", shadeTex);
            material.SetFloat("_ShadingToonyFactor", shading != null ? shading.Toony : settings.shadingToony);
            material.SetFloat("_ShadingShiftFactor", shading != null ? shading.Shift : settings.shadingShift);
            material.SetFloat("_GiEqualization", shading != null ? shading.Gi : settings.giEqualization);
            material.SetColor("_EmissionColor", Color.black);
            material.SetColor("_MatcapColor", Color.black);
            material.SetTexture("_MatcapTex", null);
            bool rim = shading != null && shading.HasRim;
            material.SetColor("_RimColor", rim ? shading.RimColor : Color.black);
            material.SetFloat("_RimFresnelPower", rim ? shading.RimFresnel : 5f);
            material.SetFloat("_RimLift", rim ? shading.RimLift : 0f);
            material.SetFloat("_RimLightingMix", 1f);
            float width = shading != null && shading.HasOutline ? shading.OutlineWidth : settings.outlineWidth;
            material.SetInt("_OutlineWidthMode", width > 0f ? 1 : 0);
            material.SetFloat("_OutlineWidth", width);
            material.SetColor("_OutlineColor", skin && shading != null && shading.HasOutline ? shading.OutlineColor : outline);
            material.SetFloat("_OutlineLightingMix", 1f);
            if (width > 0f) material.EnableKeyword("_MTOON_OUTLINE_WORLD");
            material.renderQueue = VrHand.DrawQueue;
            EditorUtility.SetDirty(material);
            return material;
        }

        static HandPose SavePose(string folder, PoseSpec spec, Quaternion[] left, Quaternion[] right)
        {
            string path = $"{folder}/HB_HandPose_{spec.Name}.asset";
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

        static string Json(string s) => (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "");

        static void WriteProvenance(string folder, PlayerHandBuildSettings settings, Source src, Shading shading, StringBuilder report)
        {
            string path = folder + "/HB_PlayerHand.provenance.json";
            var meta = string.Join(",\n", src.Meta.Select(kv => $"        \"{Json(kv.Key)}\": \"{Json(kv.Value)}\""));
            bool heroine = settings.sourceModel == null && src.File.EndsWith("Characters/Heroine.vrm");
            string license = heroine
                ? "VRoid Hub「ユズキ」（作者 Tovie）：模型檔和 VRoid Hub 頁面都允許改造、再配布、性相關用途，不需標示作者（STATUS.md 第 1 節，2026-12-05 查證）；下面的 meta 是模型檔裡的原文欄位"
                : "照來源模型自己的授權（見它的來源紀錄）";
            string json =
                "{\n" +
                "  \"part\": \"HB_PlayerHand_L, HB_PlayerHand_R, HB_HandPose_*, HB_Tex_PlayerHand_*, HB_Mat_PlayerHand_*\",\n" +
                "  \"sources\": [\n" +
                "    {\n" +
                $"      \"file\": \"{Json(src.File)}\",\n" +
                $"      \"kind\": \"{Json(src.Kind)}\",\n" +
                $"      \"inVersionControl\": {(heroine ? "false" : "true")},\n" +
                $"      \"license\": \"{Json(license)}\",\n" +
                "      \"meta\": {\n" + meta + "\n      },\n" +
                $"      \"used\": \"皮膚子網格（{Json(src.SkinParts)}）裡，主要受手、手指、手腕附近前臂骨頭影響的三角形：位置、法線、UV 座標、骨頭權重；人形對應表；皮膚材質的明暗數值" +
                (shading != null ? "（" + Json(shading.From) + "）" : "（沒有用，照設定檔）") + "。沒有用、也沒有解碼來源的任何貼圖；身體其他部分不輸出\"\n" +
                "    }\n" +
                "  ],\n" +
                $"  \"modified\": \"比例：{Json(settings.proportions.ToString())}；{(settings.subdivide ? "細分一次（Phong 式）；" : "")}等比縮放到手長 {TargetHandLength * 100f:F0} 公分；轉到 OpenXR 的握把座標；骨頭改名成 HandBones 的名稱\",\n" +
                "  \"generated\": \"皮膚貼圖（程式畫：膚色、陰影色、指甲、指節）、襯衫袖口、西裝袖子、材質、七個手勢：程式產生（Agent 自製）\",\n" +
                $"  \"generator\": \"Assets/Homebound/Scripts/VR/Editor/PlayerHandBuilder.cs（版本 {BuilderVersion}）\",\n" +
                $"  \"settings\": \"{PlayerHandBuildSettings.AssetPath}\"\n" +
                "}\n";
            File.WriteAllText(path, json, new UTF8Encoding(false));
            AssetDatabase.ImportAsset(path);
            report.AppendLine("來源紀錄：" + path);
        }
    }
}
