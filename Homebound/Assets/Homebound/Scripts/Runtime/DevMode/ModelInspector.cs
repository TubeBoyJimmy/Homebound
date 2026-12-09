using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UniGLTF;
using UniVRM10;
using Homebound.Runtime.Characters;

namespace Homebound.Runtime.DevMode
{
    /// <summary>模型的基本數字（開發者模式的「模型的基本檢查」；和現在的女主角並排比）。</summary>
    public sealed class ModelStats
    {
        public bool Humanoid;
        public readonly List<string> MissingRequiredBones = new List<string>();
        public readonly List<string> MissingRecommendedBones = new List<string>();
        /// <summary>放鬆站姿的身高（公尺，含頭髮和鞋子）；量不到時是 0。</summary>
        public float HeightMeters;
        /// <summary>身高量的時候是不是站著（現在的女主角坐著時量不到站姿）。</summary>
        public bool HeightMeasured;
        public int RendererCount;
        public int MeshCount;
        public int MaterialCount;
        public int Opaque;
        public int Cutout;
        public int Transparent;
        /// <summary>不是 MToon10（也不是專案的 MToon10 Fade）的材質：虛化時只能「完全看不到」。</summary>
        public int OtherShader;
        public readonly List<string> OtherShaderNames = new List<string>();
        public long Triangles;
        public long Vertices;
        public int TextureCount;
        /// <summary>貼圖大約佔多少顯示記憶體（位元組，含 mipmap）。</summary>
        public long TextureBytes;
        public int LargestTexture;
        /// <summary>遊戲用到的表情（開心、驚訝、難過、生氣、放鬆、眨眼）裡有的。</summary>
        public readonly List<string> GameExpressions = new List<string>();
        public readonly List<string> MissingGameExpressions = new List<string>();
        /// <summary>VRM 的預設表情裡有內容的（preset 名稱）。</summary>
        public readonly List<string> PresetNames = new List<string>();
        public int CustomExpressions;
        public int SpringChains;
        public int SpringJoints;
        public int SpringColliders;
        /// <summary>
        /// 名稱含 Bottoms 或 Skirt 的下身衣物材質（遊戲的裙襬封口照這個規則找裙子；VRoid 的褲子也叫 Bottoms，所以也會配到）；沒有時是 null。
        /// </summary>
        public string SkirtMaterial;

        public float TextureMegabytes => TextureBytes / (1024f * 1024f);

        public OutfitModelSummary ToSummary()
        {
            var s = new OutfitModelSummary
            {
                humanoid = Humanoid,
                heightMeters = (float)Math.Round(HeightMeters, 3),
                meshCount = MeshCount,
                materialCount = MaterialCount,
                opaqueMaterials = Opaque,
                cutoutMaterials = Cutout,
                transparentMaterials = Transparent,
                otherShaderMaterials = OtherShader,
                triangles = Triangles,
                textureCount = TextureCount,
                textureMegabytes = (float)Math.Round(TextureMegabytes, 1),
                customExpressions = CustomExpressions,
                springChains = SpringChains,
                springJoints = SpringJoints,
                skirtMaterial = SkirtMaterial ?? "",
            };
            s.missingRequiredBones.AddRange(MissingRequiredBones);
            s.missingRecommendedBones.AddRange(MissingRecommendedBones);
            s.expressions.AddRange(PresetNames);
            return s;
        }
    }

    /// <summary>
    /// 量一個載入好的 VRM（展示台上的、或場景裡的女主角）：人形、骨頭、身高、網格、材質（不透明／剪下／半透明）、三角形、
    /// 貼圖的記憶體、表情、彈簧骨、裙子。只看模型本身的東西（<see cref="RuntimeGltfInstance"/> 的清單），
    /// 遊戲另外加上去的（裙襬封口、通勤包、深色布料）不算。
    /// </summary>
    public static class ModelInspector
    {
        /// <summary>Unity 人形一定要有的 15 根骨頭：缺了就不是有效的人形，動畫不能用。</summary>
        public static readonly HumanBodyBones[] RequiredBones =
        {
            HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Head,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot,
            HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
            HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
        };

        /// <summary>遊戲另外有用到的骨頭（沒有也能動，但那個部分的動作會少一點）。</summary>
        public static readonly HumanBodyBones[] RecommendedBones =
        {
            HumanBodyBones.Neck, HumanBodyBones.Chest, HumanBodyBones.UpperChest,
            HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder,
            HumanBodyBones.LeftEye, HumanBodyBones.RightEye,
            HumanBodyBones.LeftToes, HumanBodyBones.RightToes,
        };

        /// <summary>遊戲用到的表情（CharacterFace 的五種＋眨眼）。</summary>
        static readonly (ExpressionPreset preset, string name)[] GamePresets =
        {
            (ExpressionPreset.happy, "開心"), (ExpressionPreset.surprised, "驚訝"), (ExpressionPreset.sad, "難過"),
            (ExpressionPreset.angry, "生氣"), (ExpressionPreset.relaxed, "放鬆"), (ExpressionPreset.blink, "眨眼"),
        };

        static readonly int AlphaModeId = Shader.PropertyToID("_AlphaMode");

        /// <summary>量一個載入好的 VRM。measureHeight：照現在的姿勢量最高點（要是站姿才準）。</summary>
        public static ModelStats Inspect(Vrm10Instance vrm, bool measureHeight)
        {
            var stats = new ModelStats();
            if (vrm == null) return stats;
            GameObject root = vrm.gameObject;
            Animator animator = root.GetComponent<Animator>();
            stats.Humanoid = animator != null && animator.isHuman && animator.avatar != null && animator.avatar.isValid;
            foreach (HumanBodyBones bone in RequiredBones)
                if (!HasBone(vrm, animator, bone)) stats.MissingRequiredBones.Add(BoneName(bone));
            foreach (HumanBodyBones bone in RecommendedBones)
                if (!HasBone(vrm, animator, bone)) stats.MissingRecommendedBones.Add(BoneName(bone));

            var gltf = root.GetComponent<RuntimeGltfInstance>();
            var renderers = new List<Renderer>();
            if (gltf != null) renderers.AddRange(gltf.Renderers);
            else renderers.AddRange(root.GetComponentsInChildren<Renderer>(true));
            renderers.RemoveAll(r => r == null);
            stats.RendererCount = renderers.Count;

            var meshes = new HashSet<Mesh>();
            var materials = new HashSet<Material>();
            foreach (Renderer r in renderers)
            {
                Mesh mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r.TryGetComponent(out MeshFilter f) ? f.sharedMesh : null;
                if (mesh != null) meshes.Add(mesh);
                foreach (Material m in r.sharedMaterials)
                    if (m != null) materials.Add(m);
            }
            stats.MeshCount = meshes.Count;
            foreach (Mesh mesh in meshes)
            {
                stats.Vertices += mesh.vertexCount;
                for (int i = 0; i < mesh.subMeshCount; i++)
                    if (mesh.GetTopology(i) == MeshTopology.Triangles) stats.Triangles += mesh.GetIndexCount(i) / 3;
            }

            stats.MaterialCount = materials.Count;
            var textures = new HashSet<Texture>();
            if (gltf != null)
                foreach (Texture t in gltf.Textures)
                    if (t != null) textures.Add(t);
            foreach (Material m in materials)
            {
                switch (Classify(m))
                {
                    case 0: stats.Opaque++; break;
                    case 1: stats.Cutout++; break;
                    default: stats.Transparent++; break;
                }
                string shader = m.shader != null ? m.shader.name : "（沒有著色器）";
                if (shader != CharacterFade.FadeShaderName && shader != CharacterFade.StockShaderName)
                {
                    stats.OtherShader++;
                    if (!stats.OtherShaderNames.Contains(shader)) stats.OtherShaderNames.Add(shader);
                }
                foreach (int id in m.GetTexturePropertyNameIDs())
                {
                    Texture t = m.GetTexture(id);
                    if (t != null && !(t is RenderTexture)) textures.Add(t);
                }
                if (stats.SkirtMaterial == null && IsSkirtName(m.name))
                    foreach (Renderer r in renderers)
                        if (r is SkinnedMeshRenderer && Array.IndexOf(r.sharedMaterials, m) >= 0)
                        {
                            stats.SkirtMaterial = m.name;
                            break;
                        }
            }
            stats.TextureCount = textures.Count;
            foreach (Texture t in textures)
            {
                stats.TextureBytes += EstimateBytes(t);
                stats.LargestTexture = Mathf.Max(stats.LargestTexture, Mathf.Max(t.width, t.height));
            }

            ReadExpressions(vrm, stats);
            ReadSpringBones(vrm, stats);

            if (measureHeight && stats.Humanoid)
            {
                stats.HeightMeters = MeasureTop(renderers, root.transform);
                stats.HeightMeasured = stats.HeightMeters > 0.3f;
            }
            return stats;
        }

        /// <summary>遊戲的裙襬封口找裙子的規則（和 <see cref="SkirtHemCap"/> 一樣：材質名稱含 Bottoms 或 Skirt）。</summary>
        public static bool IsSkirtName(string materialName)
        {
            if (string.IsNullOrEmpty(materialName)) return false;
            return materialName.IndexOf("Bottoms", StringComparison.OrdinalIgnoreCase) >= 0
                || materialName.IndexOf("Skirt", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>材質的種類：0 不透明、1 剪下（cutout）、2 半透明。MToon10 看 _AlphaMode，其他看繪製順序。</summary>
        public static int Classify(Material m)
        {
            if (m.HasProperty(AlphaModeId))
            {
                int mode = Mathf.RoundToInt(m.GetFloat(AlphaModeId));
                if (mode >= 0 && mode <= 2) return mode;
            }
            int queue = m.renderQueue;
            if (queue < (int)UnityEngine.Rendering.RenderQueue.AlphaTest) return 0;
            if (queue <= (int)UnityEngine.Rendering.RenderQueue.GeometryLast) return 1;
            return 2;
        }

        /// <summary>貼圖大約佔多少顯示記憶體（位元組，含 mipmap）。</summary>
        public static long EstimateBytes(Texture t)
        {
            if (t == null) return 0;
            try
            {
                int mips = Mathf.Max(1, t.mipmapCount);
                long bytes = GraphicsFormatUtility.ComputeMipChainSize(t.width, t.height, t.graphicsFormat, mips);
                if (t is Cubemap) bytes *= 6;
                return bytes;
            }
            catch (ArgumentException)
            {
                return (long)t.width * t.height * 4;
            }
        }

        static bool HasBone(Vrm10Instance vrm, Animator animator, HumanBodyBones bone)
        {
            if (vrm.TryGetBoneTransform(bone, out Transform t) && t != null) return true;
            return animator != null && animator.isHuman && animator.GetBoneTransform(bone) != null;
        }

        static string BoneName(HumanBodyBones bone)
        {
            switch (bone)
            {
                case HumanBodyBones.Hips: return "骨盆";
                case HumanBodyBones.Spine: return "脊椎";
                case HumanBodyBones.Head: return "頭";
                case HumanBodyBones.LeftUpperLeg: return "左大腿";
                case HumanBodyBones.LeftLowerLeg: return "左小腿";
                case HumanBodyBones.LeftFoot: return "左腳";
                case HumanBodyBones.RightUpperLeg: return "右大腿";
                case HumanBodyBones.RightLowerLeg: return "右小腿";
                case HumanBodyBones.RightFoot: return "右腳";
                case HumanBodyBones.LeftUpperArm: return "左上臂";
                case HumanBodyBones.LeftLowerArm: return "左前臂";
                case HumanBodyBones.LeftHand: return "左手";
                case HumanBodyBones.RightUpperArm: return "右上臂";
                case HumanBodyBones.RightLowerArm: return "右前臂";
                case HumanBodyBones.RightHand: return "右手";
                case HumanBodyBones.Neck: return "脖子（視線轉頭）";
                case HumanBodyBones.Chest: return "胸";
                case HumanBodyBones.UpperChest: return "上胸";
                case HumanBodyBones.LeftShoulder: return "左肩";
                case HumanBodyBones.RightShoulder: return "右肩";
                case HumanBodyBones.LeftEye: return "左眼（眼睛跟著看）";
                case HumanBodyBones.RightEye: return "右眼（眼睛跟著看）";
                case HumanBodyBones.LeftToes: return "左腳趾";
                case HumanBodyBones.RightToes: return "右腳趾";
                default: return bone.ToString();
            }
        }

        static void ReadExpressions(Vrm10Instance vrm, ModelStats stats)
        {
            VRM10Object vrmObject = vrm.Vrm;
            if (vrmObject == null || vrmObject.Expression == null) return;
            var present = new HashSet<ExpressionPreset>();
            foreach ((ExpressionPreset preset, VRM10Expression clip) in vrmObject.Expression.Clips)
            {
                if (clip == null || IsEmpty(clip)) continue;
                if (preset == ExpressionPreset.custom) stats.CustomExpressions++;
                else if (present.Add(preset)) stats.PresetNames.Add(preset.ToString());
            }
            foreach ((ExpressionPreset preset, string name) in GamePresets)
            {
                if (present.Contains(preset)) stats.GameExpressions.Add(name);
                else stats.MissingGameExpressions.Add(name);
            }
        }

        static bool IsEmpty(VRM10Expression clip)
        {
            return (clip.MorphTargetBindings == null || clip.MorphTargetBindings.Length == 0)
                && (clip.MaterialColorBindings == null || clip.MaterialColorBindings.Length == 0)
                && (clip.MaterialUVBindings == null || clip.MaterialUVBindings.Length == 0);
        }

        static void ReadSpringBones(Vrm10Instance vrm, ModelStats stats)
        {
            Vrm10InstanceSpringBone spring = vrm.SpringBone;
            if (spring == null) return;
            if (spring.Springs != null)
                foreach (Vrm10InstanceSpringBone.Spring chain in spring.Springs)
                {
                    if (chain == null) continue;
                    stats.SpringChains++;
                    if (chain.Joints != null) stats.SpringJoints += chain.Joints.Count;
                }
            if (spring.ColliderGroups != null)
                foreach (VRM10SpringBoneColliderGroup group in spring.ColliderGroups)
                    if (group != null && group.Colliders != null) stats.SpringColliders += group.Colliders.Count;
        }

        /// <summary>照現在的姿勢，所有網格的最高點離根節點多高（公尺）。和乘客量身高的做法一樣（烘一次網格）。</summary>
        public static float MeasureTop(IReadOnlyList<Renderer> renderers, Transform root)
        {
            float top = float.NegativeInfinity;
            var baked = new Mesh();
            var vertices = new List<Vector3>();
            try
            {
                foreach (Renderer r in renderers)
                {
                    if (r == null) continue;
                    if (r is SkinnedMeshRenderer skinned)
                    {
                        if (skinned.sharedMesh == null) continue;
                        skinned.BakeMesh(baked, true);
                        baked.GetVertices(vertices);
                    }
                    else if (r.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null && filter.sharedMesh.isReadable)
                    {
                        filter.sharedMesh.GetVertices(vertices);
                    }
                    else continue;
                    Matrix4x4 toWorld = r.transform.localToWorldMatrix;
                    foreach (Vector3 v in vertices)
                    {
                        float y = toWorld.MultiplyPoint3x4(v).y;
                        if (y > top) top = y;
                    }
                }
            }
            finally
            {
                UnityEngine.Object.Destroy(baked);
            }
            return float.IsNegativeInfinity(top) ? 0f : top - root.position.y;
        }
    }
}
