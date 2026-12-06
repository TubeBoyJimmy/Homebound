using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Homebound.Core;

namespace Homebound.Runtime.Passengers
{
    /// <summary>
    /// 背景乘客的外觀（M5 第一版）：用 Quaternius 動畫檔裡的人偶（CC0），依身體部位分成四塊上色——
    /// 皮膚（頭、脖子、手）、上衣（軀幹、手臂）、褲子（骨盆、腿）、鞋子，再加一頂頭髮。
    /// 臉不畫五官，像動畫裡的背景路人。顏色只用上班族的深色系；身高 1.6–1.8 公尺，全部是成年人（R1–R3）。
    /// 之後要換成正式的乘客模型（例如你用 VRoid 做的），只要換掉這個類別，乘客系統的其他部分不用改。
    /// </summary>
    public static class PassengerLook
    {
        public enum Region { Skin = 0, Top = 1, Bottom = 2, Shoes = 3 }

        public const int RegionCount = 4;

        /// <summary>頭和衣領的分界：後腦這一側在頭的骨頭往上多少（公尺）；往臉的方向每 1 公尺降低 <see cref="CollarSlope"/>（像襯衫領口前低後高）。</summary>
        const float NeckCut = -0.01f;
        const float CollarSlope = 0.6f;

        /// <summary>人偶原本的身高（公尺，T-pose 量的）。</summary>
        public const float ModelHeight = 1.83f;
        public const float MinHeight = 1.60f;
        public const float MaxHeight = 1.80f;

        static readonly Color[] JacketColors =
        {
            Hex(0x2b2d31), Hex(0x1f2a44), Hex(0x18191c), Hex(0x4a4d52), Hex(0x8a7a62), Hex(0x3b2f2a), Hex(0x3c4030), Hex(0x5b5f66), Hex(0x2f3a4f),
        };
        static readonly Color[] TrouserColors = { Hex(0x26282c), Hex(0x18191c), Hex(0x1f2a44), Hex(0x45484d), Hex(0x6b6455), Hex(0x33302d) };
        static readonly Color[] SkinTones = { Hex(0xe9c6aa), Hex(0xdcb293), Hex(0xcc9f80), Hex(0xf0d2bc), Hex(0xd8ad8c) };
        static readonly Color[] HairColors = { Hex(0x141210), Hex(0x221a15), Hex(0x2e231b), Hex(0x3d2f25), Hex(0x55504b), Hex(0x1a1716) };
        static readonly Color[] ShoeColors = { Hex(0x111111), Hex(0x2a1d16), Hex(0x1b1b1d) };
        static readonly Color[] ShirtColors = { Hex(0xf2f2ee), Hex(0xdfe7f0), Hex(0xe8e6df), Hex(0xcfd6de) };

        /// <summary>分好區的網格，以及頭的範圍（網格座標）、頭的骨頭在 bones 裡的位置、領口的中心和半徑。同一個來源網格只算一次。</summary>
        static readonly Dictionary<Mesh, Split> SplitCache = new Dictionary<Mesh, Split>();

        sealed class Split
        {
            public Mesh Mesh;
            public Bounds Head;
            public int HeadBone;
            public int NeckBone;
            public Vector3 CollarCenter;
            public float CollarRadius;
        }
        static Material[] _materials;
        static Material _hairMaterial;
        static Material _collarMaterial;
        static Mesh _collarMesh;
        static Mesh _shortHair;
        static Mesh _longHair;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        /// <summary>一位乘客的外觀：顏色、身高、髮型。由乘客系統用固定種子挑，同一份存檔每次都一樣。</summary>
        public struct Variant
        {
            public Color Jacket;
            public Color Trousers;
            public Color Skin;
            public Color Hair;
            public Color Shoes;
            public Color Shirt;
            public float Height;
            public bool LongHair;

            public static Variant Pick(DeterministicRandom rng)
            {
                return new Variant
                {
                    Jacket = Jitter(JacketColors[rng.NextInt(0, JacketColors.Length)], rng),
                    Trousers = Jitter(TrouserColors[rng.NextInt(0, TrouserColors.Length)], rng),
                    Skin = SkinTones[rng.NextInt(0, SkinTones.Length)],
                    Hair = HairColors[rng.NextInt(0, HairColors.Length)],
                    Shoes = ShoeColors[rng.NextInt(0, ShoeColors.Length)],
                    Shirt = ShirtColors[rng.NextInt(0, ShirtColors.Length)],
                    Height = Mathf.Lerp(MinHeight, MaxHeight, (float)rng.NextDouble()),
                    LongHair = rng.Chance(0.4),
                };
            }

            static Color Jitter(Color c, DeterministicRandom rng)
            {
                float k = 0.9f + 0.2f * (float)rng.NextDouble();
                return new Color(c.r * k, c.g * k, c.b * k, 1f);
            }
        }

        /// <summary>
        /// 把人偶換上分區的網格和材質、加上頭髮、依身高縮放。model 是剛複製出來的人偶（根物件有 Animator）。
        /// 回傳 false 表示模型不是預期的人偶（找不到蒙皮網格或頭的骨頭），這時保持原樣。
        /// </summary>
        public static bool Apply(GameObject model, Animator animator, Variant variant)
        {
            var renderer = model.GetComponentInChildren<SkinnedMeshRenderer>();
            if (renderer == null || renderer.sharedMesh == null || animator == null || !animator.isHuman) return false;
            Split split = GetSplit(renderer, animator);
            if (split == null) return false;

            renderer.sharedMesh = split.Mesh;
            renderer.sharedMaterials = Materials();
            renderer.shadowCastingMode = ShadowCastingMode.On;
            var block = new MaterialPropertyBlock();
            SetColor(renderer, block, Region.Skin, variant.Skin);
            SetColor(renderer, block, Region.Top, variant.Jacket);
            SetColor(renderer, block, Region.Bottom, variant.Trousers);
            SetColor(renderer, block, Region.Shoes, variant.Shoes);

            AddHair(model.transform, renderer, split.HeadBone, split.Head, variant);
            AddCollar(model.transform, renderer, split, variant);

            float scale = variant.Height / ModelHeight;
            model.transform.localScale = new Vector3(scale, scale, scale);
            return true;
        }

        static void SetColor(SkinnedMeshRenderer renderer, MaterialPropertyBlock block, Region region, Color color)
        {
            block.Clear();
            block.SetColor(BaseColorId, color);
            renderer.SetPropertyBlock(block, (int)region);
        }

        static Material[] Materials()
        {
            if (_materials != null && System.Array.TrueForAll(_materials, m => m != null)) return _materials;
            _materials = new Material[RegionCount];
            _materials[(int)Region.Skin] = Lit("PassengerSkin", 0.35f);
            _materials[(int)Region.Top] = Lit("PassengerTop", 0.18f);
            _materials[(int)Region.Bottom] = Lit("PassengerBottom", 0.15f);
            _materials[(int)Region.Shoes] = Lit("PassengerShoes", 0.55f);
            return _materials;
        }

        static Material Lit(string name, float smoothness)
        {
            var m = new Material(Locations.CarMeshes.DefaultMaterial) { name = name, hideFlags = HideFlags.DontUnloadUnusedAsset };
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            return m;
        }

        /// <summary>
        /// 依每個頂點受哪根骨頭影響最大，把網格的三角形分成四塊（同一個來源網格只算一次）。
        /// 也順便量出頭的大小（在頭骨頭的座標裡），用來做頭髮。
        /// </summary>
        static Split GetSplit(SkinnedMeshRenderer renderer, Animator animator)
        {
            Mesh source = renderer.sharedMesh;
            // 快取的網格是執行時產生的；專案關掉了「進 Play Mode 時重新載入程式」，離開 Play Mode 時 Unity 會把它銷毀，
            // 所以用之前先確認它還在（Unity 物件被銷毀後 == null 會成立）
            if (SplitCache.TryGetValue(source, out Split cached) && cached.Mesh != null) return cached;
            Split built = BuildSplit(renderer, animator);
            if (built != null) SplitCache[source] = built;
            return built;
        }

        static Split BuildSplit(SkinnedMeshRenderer renderer, Animator animator)
        {
            Mesh source = renderer.sharedMesh;
            Bounds headBounds = default;
            int headBoneIndex = -1;
            int neckBoneIndex = -1;

            Transform[] bones = renderer.bones;
            var regionOfBone = new Region[bones.Length];
            Transform headBone = animator.GetBoneTransform(HumanBodyBones.Head);
            var human = new Dictionary<Transform, HumanBodyBones>();
            for (int b = 0; b < (int)HumanBodyBones.LastBone; b++)
            {
                Transform t = animator.GetBoneTransform((HumanBodyBones)b);
                if (t != null && !human.ContainsKey(t)) human.Add(t, (HumanBodyBones)b);
            }
            Transform neckBoneTransform = animator.GetBoneTransform(HumanBodyBones.Neck);
            for (int i = 0; i < bones.Length; i++)
            {
                regionOfBone[i] = RegionOf(bones[i], human);
                if (bones[i] == headBone) headBoneIndex = i;
                if (bones[i] == neckBoneTransform) neckBoneIndex = i;
            }
            if (headBoneIndex < 0 || neckBoneIndex < 0) return null;

            BoneWeight[] weights = source.boneWeights;
            Vector3[] vertices = source.vertices;
            if (weights.Length != vertices.Length) return null;

            // 頭和脖子的分界用一條水平線：頭的骨頭（在脖子頂端）往下 3 公分以上是皮膚（臉、頭），以下是衣領。
            // 只看骨頭權重的話，頭和脖子交界的權重是漸變的，分界會變成鋸齒狀，像撕破的布。
            Transform modelRoot = animator.transform;
            Vector3 meshUp = renderer.transform.InverseTransformDirection(modelRoot.up).normalized;
            Vector3 meshForward = renderer.transform.InverseTransformDirection(modelRoot.forward).normalized;
            Vector3 headInMesh = source.bindposes[headBoneIndex].inverse.MultiplyPoint3x4(Vector3.zero);
            var vertexRegion = new Region[vertices.Length];
            // 領口：分界線上下 2 公分內、跟著脖子或頭動的頂點，離脖子中心線的平均距離
            float collarSum = 0f;
            int collarCount = 0;
            bool headFound = false;
            for (int v = 0; v < vertices.Length; v++)
            {
                int bone = Dominant(weights[v]);
                vertexRegion[v] = regionOfBone[bone];
                if (bone == headBoneIndex || bone == neckBoneIndex)
                {
                    float height = Vector3.Dot(vertices[v] - headInMesh, meshUp);
                    float forwardness = Vector3.Dot(vertices[v] - headInMesh, meshForward);
                    float cut = -NeckCut - CollarSlope * Mathf.Max(0f, forwardness);
                    vertexRegion[v] = height >= cut ? Region.Skin : Region.Top;
                    if (Mathf.Abs(height + NeckCut) < 0.02f)
                    {
                        Vector3 offset = vertices[v] - headInMesh - meshUp * height;
                        collarSum += offset.magnitude;
                        collarCount++;
                    }
                }
                if (bone == headBoneIndex)
                {
                    if (!headFound)
                    {
                        headBounds = new Bounds(vertices[v], Vector3.zero);
                        headFound = true;
                    }
                    else headBounds.Encapsulate(vertices[v]);
                }
            }
            if (!headFound || collarCount == 0) return null;

            var lists = new List<int>[RegionCount];
            for (int r = 0; r < RegionCount; r++) lists[r] = new List<int>();
            for (int s = 0; s < source.subMeshCount; s++)
            {
                int[] tris = source.GetTriangles(s);
                for (int t = 0; t < tris.Length; t += 3)
                {
                    // 三角形跟著三個頂點裡的多數；三個都不同時用第一個
                    Region a = vertexRegion[tris[t]], b = vertexRegion[tris[t + 1]], c = vertexRegion[tris[t + 2]];
                    Region region = a == b || a == c ? a : b == c ? b : a;
                    lists[(int)region].Add(tris[t]);
                    lists[(int)region].Add(tris[t + 1]);
                    lists[(int)region].Add(tris[t + 2]);
                }
            }

            Mesh split = Object.Instantiate(source);
            split.name = source.name + "_Passenger";
            split.hideFlags = HideFlags.DontUnloadUnusedAsset;
            split.subMeshCount = RegionCount;
            for (int r = 0; r < RegionCount; r++) split.SetTriangles(lists[r], r, false);
            split.RecalculateBounds();
            return new Split
            {
                Mesh = split,
                Head = headBounds,
                HeadBone = headBoneIndex,
                NeckBone = neckBoneIndex,
                CollarCenter = headInMesh - meshUp * NeckCut,
                CollarRadius = collarSum / collarCount,
            };
        }

        /// <summary>
        /// 襯衫領子：一圈淺色的短套筒，蓋住臉和衣服的分界線（三角形比較大，只靠分區上色的話分界會是鋸齒狀）。
        /// 掛在脖子的骨頭底下，跟著脖子動。
        /// </summary>
        static void AddCollar(Transform modelRoot, SkinnedMeshRenderer renderer, Split split, Variant variant)
        {
            if (_collarMaterial == null) _collarMaterial = Lit("PassengerCollar", 0.25f);
            if (_collarMesh == null) _collarMesh = CollarMesh();
            Matrix4x4 bindpose = renderer.sharedMesh.bindposes[split.NeckBone];
            Vector3 up = renderer.transform.InverseTransformDirection(modelRoot.up).normalized;
            Vector3 forward = renderer.transform.InverseTransformDirection(modelRoot.forward).normalized;
            float toBone = bindpose.MultiplyVector(up).magnitude;

            var go = new GameObject("Collar");
            go.transform.SetParent(renderer.bones[split.NeckBone], false);
            go.transform.localPosition = bindpose.MultiplyPoint3x4(split.CollarCenter);
            go.transform.localRotation = Quaternion.LookRotation(bindpose.MultiplyVector(forward), bindpose.MultiplyVector(up));
            go.transform.localScale = Vector3.one * (split.CollarRadius * toBone);
            go.AddComponent<MeshFilter>().sharedMesh = _collarMesh;
            var collarRenderer = go.AddComponent<MeshRenderer>();
            collarRenderer.sharedMaterial = _collarMaterial;
            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColorId, variant.Shirt);
            collarRenderer.SetPropertyBlock(block);
        }

        /// <summary>單位半徑的領子：上緣半徑 1.3、下緣 1.6（往肩膀張開），高度 0.9（以脖子半徑為單位），前面低一點像襯衫的 V 領。</summary>
        static Mesh CollarMesh()
        {
            const int segments = 28;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            for (int s = 0; s <= segments; s++)
            {
                float a = (float)s / segments * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                float front = Mathf.Max(0f, Mathf.Cos(a)); // 正前方（+Z）的上緣低一點
                float top = 0.45f - 0.55f * front * front;
                float bottom = -0.45f;
                vertices.Add(dir * 1.3f + Vector3.up * top);
                vertices.Add(dir * 1.6f + Vector3.up * bottom);
                normals.Add(dir);
                normals.Add(dir);
            }
            for (int s = 0; s < segments; s++)
            {
                int a = s * 2;
                // 外側朝外（從外面看是順時針）
                triangles.Add(a); triangles.Add(a + 2); triangles.Add(a + 1);
                triangles.Add(a + 1); triangles.Add(a + 2); triangles.Add(a + 3);
            }
            var mesh = new Mesh { name = "PassengerCollar", hideFlags = HideFlags.DontUnloadUnusedAsset };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static int Dominant(BoneWeight w)
        {
            int bone = w.boneIndex0;
            float best = w.weight0;
            if (w.weight1 > best) { best = w.weight1; bone = w.boneIndex1; }
            if (w.weight2 > best) { best = w.weight2; bone = w.boneIndex2; }
            if (w.weight3 > best) bone = w.boneIndex3;
            return bone;
        }

        /// <summary>骨頭屬於哪一塊：往上找到第一根人形骨頭再決定（手指、扭轉用的輔助骨頭都跟著它的上層）。</summary>
        static Region RegionOf(Transform bone, Dictionary<Transform, HumanBodyBones> human)
        {
            for (Transform t = bone; t != null; t = t.parent)
            {
                if (!human.TryGetValue(t, out HumanBodyBones b)) continue;
                switch (b)
                {
                    // 脖子先算上衣（像襯衫領子）：人偶的胸口有一部分跟著脖子動，算皮膚的話看起來像沒穿上衣。
                    // 脖子上半段和頭的分界，另外用水平線切（見 BuildSplit）
                    case HumanBodyBones.Neck:
                        return Region.Top;
                    case HumanBodyBones.Head:
                    case HumanBodyBones.LeftEye:
                    case HumanBodyBones.RightEye:
                    case HumanBodyBones.Jaw:
                        return Region.Skin;
                    case HumanBodyBones.LeftHand:
                    case HumanBodyBones.RightHand:
                        return Region.Skin;
                    case HumanBodyBones.LeftFoot:
                    case HumanBodyBones.RightFoot:
                    case HumanBodyBones.LeftToes:
                    case HumanBodyBones.RightToes:
                        return Region.Shoes;
                    case HumanBodyBones.Hips:
                    case HumanBodyBones.LeftUpperLeg:
                    case HumanBodyBones.RightUpperLeg:
                    case HumanBodyBones.LeftLowerLeg:
                    case HumanBodyBones.RightLowerLeg:
                        return Region.Bottom;
                    default:
                        if (b >= HumanBodyBones.LeftThumbProximal && b <= HumanBodyBones.RightLittleDistal) return Region.Skin;
                        return Region.Top;
                }
            }
            return Region.Top;
        }

        /// <summary>
        /// 頭髮：貼著頭頂和後腦的一片殼（短髮到耳朵上方，長髮蓋到脖子）。掛在頭的骨頭底下，跟著頭動。
        /// 頭的範圍是在網格座標量的；用綁定姿勢（bindpose）換算到頭的骨頭座標，方向以人偶的「上」和「前」為準。
        /// </summary>
        static void AddHair(Transform modelRoot, SkinnedMeshRenderer renderer, int headBoneIndex, Bounds headMesh, Variant variant)
        {
            if (_hairMaterial == null) _hairMaterial = Lit("PassengerHair", 0.45f);
            if (_longHair == null) _longHair = HairMesh(@long: true);
            if (_shortHair == null) _shortHair = HairMesh(@long: false);
            Mesh mesh = variant.LongHair ? _longHair : _shortHair;
            Matrix4x4 bindpose = renderer.sharedMesh.bindposes[headBoneIndex];
            Vector3 up = renderer.transform.InverseTransformDirection(modelRoot.up).normalized;
            Vector3 forward = renderer.transform.InverseTransformDirection(modelRoot.forward).normalized;
            Vector3 right = Vector3.Cross(up, forward);
            float ex = Support(right, headMesh.extents), ey = Support(up, headMesh.extents), ez = Support(forward, headMesh.extents);
            float toBone = bindpose.MultiplyVector(right).magnitude;

            var go = new GameObject("Hair");
            go.transform.SetParent(renderer.bones[headBoneIndex], false);
            // 殼是單位球的一部分：放到頭的中心，依頭的大小拉長，再大一點點才不會被頭蓋住
            go.transform.localPosition = bindpose.MultiplyPoint3x4(headMesh.center + up * (ey * 0.06f));
            go.transform.localRotation = Quaternion.LookRotation(bindpose.MultiplyVector(forward), bindpose.MultiplyVector(up));
            go.transform.localScale = new Vector3(ex * 1.15f, ey * 1.12f, ez * 1.17f) * toBone;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var hairRenderer = go.AddComponent<MeshRenderer>();
            hairRenderer.sharedMaterial = _hairMaterial;
            var block = new MaterialPropertyBlock();
            block.SetColor(BaseColorId, variant.Hair);
            hairRenderer.SetPropertyBlock(block);
        }

        /// <summary>
        /// 單位球上「頭頂到某個高度」的殼，臉的那一側（+Z，人偶面向 +Z）留得比較高，露出整張臉。
        /// 長髮在後腦和兩側往下延伸到脖子。
        /// </summary>
        static Mesh HairMesh(bool @long)
        {
            const int rings = 14, segments = 24;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            for (int r = 0; r <= rings; r++)
            {
                float t = (float)r / rings;
                for (int s = 0; s <= segments; s++)
                {
                    float azimuth = (float)s / segments * Mathf.PI * 2f;
                    // 這個方向的「下緣」：臉的正面（cos = 1）在眉毛上方，後腦往下；長髮的後腦和兩側更低
                    float facing = Mathf.Cos(azimuth);
                    float front = 0.35f;
                    float back = @long ? -0.95f : -0.45f;
                    float lowest = Mathf.Lerp(back, front, (facing + 1f) / 2f);
                    // 從頭頂（高度 1）到這個方向的下緣（高度 lowest），在單位球上取點
                    float polar = Mathf.Acos(Mathf.Clamp(Mathf.Lerp(1f, lowest, t), -1f, 1f));
                    var dir = new Vector3(Mathf.Sin(polar) * Mathf.Sin(azimuth), Mathf.Cos(polar), Mathf.Sin(polar) * Mathf.Cos(azimuth));
                    vertices.Add(dir);
                    normals.Add(dir);
                }
            }
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int a = r * (segments + 1) + s;
                    int b = a + segments + 1;
                    // 從外面看是順時針（Unity 的正面），所以從外面看得到
                    triangles.Add(a); triangles.Add(b); triangles.Add(a + 1);
                    triangles.Add(a + 1); triangles.Add(b); triangles.Add(b + 1);
                }
            }
            var mesh = new Mesh { name = @long ? "PassengerHairLong" : "PassengerHairShort", hideFlags = HideFlags.DontUnloadUnusedAsset };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>軸對齊方塊（半徑 extents）在方向 axis 上的半寬。</summary>
        static float Support(Vector3 axis, Vector3 extents)
        {
            return Mathf.Abs(axis.x) * extents.x + Mathf.Abs(axis.y) * extents.y + Mathf.Abs(axis.z) * extents.z;
        }

        static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 0xff) / 255f, ((rgb >> 8) & 0xff) / 255f, (rgb & 0xff) / 255f, 1f);
        }
    }
}
