using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UniVRM10;
using Homebound.Runtime.Characters;

namespace Homebound.Runtime.Look
{
    /// <summary>模型的一個材質：分到哪個部位、為什麼、表面積多大、哪些網格用到它。</summary>
    public sealed class LookMaterialInfo
    {
        public Material Material;
        /// <summary>材質名稱（不含「 (Instance)」）。</summary>
        public string Name;
        public LookPart Part;
        public string Reason;
        /// <summary>用到它的三角形的總面積（模型座標，平方公尺）：同一個部位裡面積最大的那個當「主要的布料」。</summary>
        public float Area;
        public readonly List<string> Renderers = new List<string>();
        public readonly List<(Mesh mesh, int submesh)> Uses = new List<(Mesh, int)>();
        /// <summary>表情綁著的顏色屬性（UniVRM 每一幀會把它們設回載入時的值：這些不能直接改）。</summary>
        public readonly HashSet<string> BoundProperties = new HashSet<string>();
    }

    /// <summary>
    /// 一個模型的分析：每個材質分到哪個部位（<see cref="LookClassifier"/>、<see cref="LookPartOverrides"/>），每個部位的主要顏色（第一次用到時量，之後記著）、皮膚的顏色。
    /// 只看模型本身的 MToon 材質（裙襬封口、通勤包、深色布料這些遊戲加上去的東西不算）。
    /// </summary>
    public sealed class LookModelInfo
    {
        public string FileName = string.Empty;
        public string Sha256 = string.Empty;
        public readonly List<LookMaterialInfo> Materials = new List<LookMaterialInfo>();
        readonly Dictionary<LookPart, LookStats> _stats = new Dictionary<LookPart, LookStats>();
        Lab? _skin;

        public IEnumerable<LookMaterialInfo> InPart(LookPart part) => Materials.Where(m => m.Part == part);
        public bool Has(LookPart part) => Materials.Any(m => m.Part == part);

        /// <summary>這個部位面積最大的材質（主要的布料、頭髮、虹膜）；沒有時是 null。</summary>
        public LookMaterialInfo ReferenceOf(LookPart part)
        {
            LookMaterialInfo best = null;
            foreach (LookMaterialInfo m in Materials)
                if (m.Part == part && (best == null || m.Area > best.Area)) best = m;
            return best;
        }

        public static bool IsModelMaterial(Material m)
        {
            if (m == null || m.shader == null) return false;
            string s = m.shader.name;
            return s == CharacterFade.FadeShaderName || s == CharacterFade.StockShaderName || s.IndexOf("MToon", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// 分析這個模型（root：Vrm10Instance 所在的物件）。fileName、sha256 給覆寫的設定比對用（可以是空的）。
        /// skinChoosable：皮膚可以換（只有男主角，你的造型）——分到「不能改」的材質裡、名稱看得出是皮膚的（<see cref="IsSkinName"/>），改分到 <see cref="LookPart.Skin"/>；
        /// 嘴、眼白、眼睛的高光照舊不能改。她的造型不傳這個（預設 false），分類和以前一模一樣。
        /// </summary>
        public static LookModelInfo Analyze(GameObject root, string fileName, string sha256, bool skinChoosable = false)
        {
            var info = new LookModelInfo { FileName = fileName ?? string.Empty, Sha256 = sha256 ?? string.Empty };
            var byMaterial = new Dictionary<Material, LookMaterialInfo>();
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) continue;
                Mesh mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>() != null ? r.GetComponent<MeshFilter>().sharedMesh : null;
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i];
                    if (!IsModelMaterial(m)) continue;
                    if (!byMaterial.TryGetValue(m, out LookMaterialInfo mi))
                    {
                        mi = new LookMaterialInfo { Material = m, Name = LookClassifier.CleanName(m.name) };
                        byMaterial[m] = mi;
                        info.Materials.Add(mi);
                    }
                    mi.Renderers.Add(r.name);
                    if (mesh != null && i < mesh.subMeshCount)
                    {
                        mi.Uses.Add((mesh, i));
                        mi.Area += SubmeshArea(mesh, i);
                    }
                }
            }
            // 表情的顏色綁定（UniVRM 會每一幀設回去的屬性）
            Vrm10Instance vrm = root.GetComponent<Vrm10Instance>();
            if (vrm != null && vrm.Vrm != null && vrm.Vrm.Expression != null)
                foreach ((ExpressionPreset _, VRM10Expression clip) in vrm.Vrm.Expression.Clips)
                {
                    if (clip == null || clip.MaterialColorBindings == null) continue;
                    foreach (MaterialColorBinding b in clip.MaterialColorBindings)
                        foreach (LookMaterialInfo mi in info.Materials)
                            if (mi.Material.name == b.MaterialName || mi.Name == LookClassifier.CleanName(b.MaterialName))
                                mi.BoundProperties.Add(BindProperty(b.BindType));
                }
            info.Classify();
            if (skinChoosable)
                foreach (LookMaterialInfo mi in info.Materials)
                    if (mi.Part == LookPart.Locked && IsSkinName(mi.Name))
                    {
                        mi.Part = LookPart.Skin;
                        mi.Reason = "皮膚（男主角可以換膚色；臉和身體一起換，手跟著身體）";
                    }
            return info;
        }

        /// <summary>材質名稱看得出是皮膚（臉、身體、手、脖子的皮膚；不是嘴、眼白、高光）。</summary>
        public static bool IsSkinName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            List<string> words = LookClassifier.Words(name, out string _);
            return words.Contains("skin") || name.Contains("肌") || name.Contains("皮膚") || name.Contains("手部") || name.Contains("頸部");
        }

        static string BindProperty(UniGLTF.Extensions.VRMC_vrm.MaterialColorType type)
        {
            switch (type)
            {
                case UniGLTF.Extensions.VRMC_vrm.MaterialColorType.color: return "_Color";
                case UniGLTF.Extensions.VRMC_vrm.MaterialColorType.emissionColor: return "_EmissionColor";
                case UniGLTF.Extensions.VRMC_vrm.MaterialColorType.shadeColor: return "_ShadeColor";
                case UniGLTF.Extensions.VRMC_vrm.MaterialColorType.rimColor: return "_RimColor";
                case UniGLTF.Extensions.VRMC_vrm.MaterialColorType.outlineColor: return "_OutlineColor";
                case UniGLTF.Extensions.VRMC_vrm.MaterialColorType.matcapColor: return "_MatcapColor";
                default: return string.Empty;
            }
        }

        static float SubmeshArea(Mesh mesh, int submesh)
        {
            if (!mesh.isReadable) return 0f;
            Vector3[] v = mesh.vertices;
            int[] t = mesh.GetTriangles(submesh);
            float area = 0f;
            for (int i = 0; i + 2 < t.Length; i += 3)
                area += Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).magnitude * 0.5f;
            return area;
        }

        void Classify()
        {
            var kinds = new Dictionary<LookMaterialInfo, LookClassifier.Kind>();
            foreach (LookMaterialInfo mi in Materials)
            {
                if (LookPartOverrides.TryFind(FileName, Sha256, mi.Name, out LookPart forced))
                {
                    mi.Part = forced;
                    mi.Reason = "覆寫的設定";
                    kinds[mi] = LookClassifier.Kind.Part;
                    continue;
                }
                LookClassifier.Kind kind = LookClassifier.ByMaterialName(mi.Name, out LookPart part, out string reason);
                kinds[mi] = kind;
                mi.Part = kind == LookClassifier.Kind.Part ? part : LookPart.Other;
                mi.Reason = reason;
            }
            bool hasOuter = Materials.Any(m => m.Part == LookPart.Outer);
            foreach (LookMaterialInfo mi in Materials)
            {
                switch (kinds[mi])
                {
                    case LookClassifier.Kind.Piece:
                        mi.Part = hasOuter ? LookPart.Outer : LookPart.Tops;
                        mi.Reason += hasOuter ? "：這套有外套，歸外套" : "：這套沒有外套，歸上衣";
                        break;
                    case LookClassifier.Kind.Detail:
                    case LookClassifier.Kind.Unknown:
                        // 名稱看不出來的也看網格的名稱（例如材質叫 Material.003，網格叫「連續西褲」）
                        LookPart voted = LookClassifier.VoteDetail(mi.Renderers, hasOuter, out string why);
                        if (kinds[mi] == LookClassifier.Kind.Unknown && voted != LookPart.Other) why = "名稱看不出來，" + why;
                        mi.Part = voted;
                        mi.Reason = kinds[mi] == LookClassifier.Kind.Unknown && voted == LookPart.Other ? "名稱看不出來（不換）" : why;
                        break;
                }
            }
        }

        readonly Dictionary<LookMaterialInfo, LookStats> _materialStats = new Dictionary<LookMaterialInfo, LookStats>();

        /// <summary>這個部位主要的顏色（面積最大的材質；量一次之後記著）。部位沒有材質、或量不到時 Valid 是 false。</summary>
        public LookStats StatsOf(LookPart part)
        {
            if (_stats.TryGetValue(part, out LookStats cached)) return cached;
            LookMaterialInfo reference = ReferenceOf(part);
            LookStats stats = reference != null ? StatsOfMaterial(reference) : new LookStats();
            _stats[part] = stats;
            return stats;
        }

        /// <summary>一個材質的顏色統計（量一次之後記著）。</summary>
        public LookStats StatsOfMaterial(LookMaterialInfo mi)
        {
            if (mi == null) return new LookStats();
            if (_materialStats.TryGetValue(mi, out LookStats cached)) return cached;
            LookStats stats = Measure(mi);
            _materialStats[mi] = stats;
            return stats;
        }

        /// <summary>量一個材質的亮部（_MainTex × _Color）。沒有貼圖時就是 _Color 本身。</summary>
        public static LookStats Measure(LookMaterialInfo mi)
        {
            if (mi == null) return new LookStats();
            Material m = mi.Material;
            // 材質 API 的顏色是 sRGB：換成線性再乘（貼圖讀出來的是線性）
            Color factor = m.HasProperty("_Color") ? m.GetColor("_Color").linear : Color.white;
            Texture main = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
            if (main == null)
            {
                Lab lab = LookColor.ToLab(factor);
                return new LookStats { Valid = true, Dominant = lab, L05 = lab.L, L25 = lab.L, L50 = lab.L, L75 = lab.L, L95 = lab.L, Samples = 1, Coverage = 1f, MeanLinear = factor, MaxChannelP995 = Mathf.Max(factor.r, Mathf.Max(factor.g, factor.b)) };
            }
            Color32[] px = LookBaker.ReadSmall(main, out int w, out int h);
            if (px == null) return new LookStats();
            bool[] mask = LookBaker.UvMask(mi.Uses, w, h);
            return LookBaker.Measure(px, mask, factor);
        }

        /// <summary>皮膚的顏色（臉或身體的皮膚裡面積最大的那個；量不到時用 <see cref="LookSpec.DefaultSkinSrgb"/>）。</summary>
        public Lab Skin
        {
            get
            {
                if (_skin.HasValue) return _skin.Value;
                LookMaterialInfo best = null;
                foreach (LookMaterialInfo mi in Materials)
                {
                    if (mi.Part != LookPart.Locked && mi.Part != LookPart.Skin) continue;
                    List<string> words = LookClassifier.Words(mi.Name, out string _);
                    bool skin = words.Contains("skin") || mi.Name.Contains("肌") || mi.Name.Contains("皮膚") || mi.Name.Contains("顔") || mi.Name.Contains("顏") || mi.Name.Contains("臉");
                    if (skin && (best == null || mi.Area > best.Area)) best = mi;
                }
                LookStats s = Measure(best);
                Color32 d = LookSpec.DefaultSkinSrgb;
                _skin = s.Valid ? s.Dominant : LookColor.FromSrgb255ToLab(d.r, d.g, d.b);
                return _skin.Value;
            }
        }

        /// <summary>分類的結果印成表（測試、驗證腳本用）。</summary>
        public string Table()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"模型：{FileName}（{Materials.Count} 個 MToon 材質）");
            foreach (LookPart part in System.Enum.GetValues(typeof(LookPart)))
            {
                var list = Materials.Where(m => m.Part == part).OrderByDescending(m => m.Area).ToList();
                if (list.Count == 0) continue;
                sb.AppendLine($"  【{LookText.PartName(part)}】");
                foreach (LookMaterialInfo m in list)
                    sb.AppendLine($"    {m.Name}｜面積 {m.Area:F3} m²｜{m.Renderers.Count} 個網格｜{m.Reason}{(m.BoundProperties.Count > 0 ? "｜表情綁著：" + string.Join("、", m.BoundProperties) : "")}");
            }
            return sb.ToString();
        }
    }
}
