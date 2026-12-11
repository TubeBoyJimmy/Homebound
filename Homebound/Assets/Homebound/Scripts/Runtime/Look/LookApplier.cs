using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Homebound.Runtime.Look
{
    /// <summary>一次套用的結果（時間、多用的記憶體）。</summary>
    public struct LookApplyReport
    {
        /// <summary>這次重新烘的部位。</summary>
        public List<LookPart> Changed;
        /// <summary>這次花的時間（毫秒，CPU 這邊；第一次換某個部位時含量顏色的讀回）。</summary>
        public double Milliseconds;
        /// <summary>這個模型現在換色的貼圖一共多用多少記憶體（位元組，顯示卡）。</summary>
        public long BakedBytes;
        public int BakedTextures;

        public override string ToString() =>
            $"換了 {(Changed != null ? Changed.Count : 0)} 個部位、{Milliseconds:F1} 毫秒；換色的貼圖 {BakedTextures} 張、{BakedBytes / (1024f * 1024f):F1} MB";
    }

    /// <summary>
    /// 掛在一個模型（她、或展示台上的模型）上，負責換色、還原、釋放。
    /// <list type="bullet">
    /// <item>換色只換材質的貼圖和顏色參數（亮部的貼圖和 _Color、陰影的貼圖或 _ShadeColor、描邊色、邊緣光、matcap、發光的顏色），
    /// 不換材質的種類、不改網格、不換材質本身（虛化 CharacterFade 換過著色器的同一個材質，虛化時看到的就是換色後的）。</item>
    /// <item>每個材質第一次被換時記下原本的值；「原本的顏色」或 <see cref="RestoreAll"/> 時全部設回去、烘的貼圖釋放。</item>
    /// <item>只有選擇變了的部位才重新烘；換了髮色時眉毛、睫毛一起重新烘。</item>
    /// <item>模型刪掉時（換地點不會刪、換模型和換場景會）自己把烘的貼圖釋放掉（<see cref="OnDestroy"/>）。</item>
    /// <item>每一幀不做任何事（沒有 Update）：烘一次之後和原本的模型一樣快。</item>
    /// </list>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LookApplier : MonoBehaviour
    {
        static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        static readonly int ShadeTexId = Shader.PropertyToID("_ShadeTex");
        static readonly int ColorId = Shader.PropertyToID("_Color");
        static readonly int ShadeColorId = Shader.PropertyToID("_ShadeColor");
        static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");
        static readonly int RimColorId = Shader.PropertyToID("_RimColor");
        static readonly int MatcapColorId = Shader.PropertyToID("_MatcapColor");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        /// <summary>
        /// 材質原本的值（還原用）。顏色是材質 API 的值：Unity 的材質顏色在 API 上是 sRGB（GetColor／SetColor；UniVRM 也叫它們 …Srgb），
        /// 專案是線性色彩空間時畫的時候才轉成線性。換色的計算一律在線性裡做（<see cref="Lin"/>），設回去時轉回 sRGB（<see cref="SetLin"/>）。
        /// </summary>
        sealed class Original
        {
            public Texture Main, Shade;
            public Color Color, ShadeColor, Outline, Rim, Matcap, Emission;
        }

        /// <summary>材質 API 的顏色（sRGB）換成線性（alpha 照舊）。</summary>
        static Color Lin(Color srgb) => srgb.linear;

        /// <summary>線性的顏色設給材質（轉回 API 用的 sRGB）。</summary>
        static void SetLin(Material m, int id, Color linear) => m.SetColor(id, linear.gamma);

        sealed class Baked
        {
            public Texture Texture;
            public long Bytes;
        }

        public LookModelInfo Info { get; private set; }
        /// <summary>現在套用中的選擇。</summary>
        public LookSelection Current { get; private set; } = new LookSelection();
        public LookApplyReport LastReport { get; private set; }

        /// <summary>
        /// 這個模型可以換色的部位（照套用的順序）：她是 <see cref="LookParts.Choosable"/>（皮膚鎖著）；男主角（<see cref="ForPlayer"/>）是 <see cref="LookParts.PlayerChoosable"/>（多了膚色）。
        /// </summary>
        public LookPart[] Parts { get; private set; } = LookParts.Choosable;
        /// <summary>這是男主角（你的造型）：皮膚可以換、頭髮和皮膚的對比照換過的膚色算，而且可以是「頭髮比較亮」（見 <see cref="LookSelection.KeepAwayFromSkin"/>）。</summary>
        public bool ForPlayer { get; private set; }

        /// <summary>頭髮的對比要對的膚色：換了膚色時是換過的顏色，否則是模型原本的膚色。</summary>
        Lab SkinForHair => _transforms.TryGetValue(LookPart.Skin, out LookTransform skin) ? skin.Target : Info.Skin;

        readonly Dictionary<Material, Original> _originals = new Dictionary<Material, Original>();
        readonly Dictionary<LookPart, List<Baked>> _baked = new Dictionary<LookPart, List<Baked>>();
        /// <summary>每個部位現在換成的目標（還沒換的不在裡面）。</summary>
        readonly Dictionary<LookPart, LookTransform> _transforms = new Dictionary<LookPart, LookTransform>();

        /// <summary>這個模型現在換色的貼圖多用的記憶體（位元組）、張數。</summary>
        public long BakedBytes
        {
            get
            {
                long sum = 0;
                foreach (List<Baked> list in _baked.Values)
                    foreach (Baked b in list) sum += b.Bytes;
                return sum;
            }
        }

        public int BakedCount
        {
            get
            {
                int n = 0;
                foreach (List<Baked> list in _baked.Values) n += list.Count;
                return n;
            }
        }

        /// <summary>這個部位現在用的換色（沒有換時回傳 false）。</summary>
        public bool TryGetTransform(LookPart part, out LookTransform transform) => _transforms.TryGetValue(part, out transform);

        /// <summary>掛上（已經有就直接用）並分析模型。fileName、sha256 給分部位的覆寫用。</summary>
        public static LookApplier Attach(GameObject model, string fileName, string sha256) => Attach(model, fileName, sha256, false);

        /// <summary>
        /// 掛上並分析模型。forPlayer：男主角（你的造型）——皮膚的材質分到 <see cref="LookPart.Skin"/>（可以換），可以換的部位是 <see cref="LookParts.PlayerChoosable"/>。
        /// 她的造型一律走上面那一個（forPlayer 是 false），行為和以前一樣。
        /// </summary>
        public static LookApplier Attach(GameObject model, string fileName, string sha256, bool forPlayer)
        {
            LookApplier applier = model.GetComponent<LookApplier>();
            if (applier == null) applier = model.AddComponent<LookApplier>();
            if (applier.Info == null)
            {
                applier.Info = LookModelInfo.Analyze(model, fileName, sha256, skinChoosable: forPlayer);
                applier.ForPlayer = forPlayer;
                applier.Parts = forPlayer ? LookParts.PlayerChoosable : LookParts.Choosable;
            }
            return applier;
        }

        /// <summary>
        /// 套用一組選擇（沒有寫到的部位是原本的樣子）。只重新烘變了的部位。
        /// </summary>
        public LookApplyReport Apply(LookSelection selection)
        {
            var watch = Stopwatch.StartNew();
            var changed = new List<LookPart>();
            selection = selection ?? new LookSelection();
            bool hairChanged = false;
            bool skinChanged = false;
            foreach (LookPart part in Parts)
            {
                LookChoice want = selection.Get(part);
                // 男主角換了膚色：頭髮的對比要照新的膚色重新算（頭髮有選顏色時）
                bool hairFollowsSkin = part == LookPart.Hair && skinChanged && !want.IsOriginal;
                if (!hairFollowsSkin && want.SameAs(Current.Get(part)) && (want.IsOriginal || _transforms.ContainsKey(part) || !Info.Has(part))) continue;
                if (part == LookPart.Skin) skinChanged = true;
                if (Info.Has(part))
                {
                    RebakePart(part, want);
                    changed.Add(part);
                }
                if (part == LookPart.Hair) hairChanged = true;
            }
            if (hairChanged)
            {
                foreach (LookPart follower in new[] { LookPart.Brows, LookPart.Lashes })
                    if (Info.Has(follower))
                    {
                        RebakeFollower(follower, selection.Get(LookPart.Hair));
                        changed.Add(follower);
                    }
            }
            Current = selection.Clone();
            watch.Stop();
            LastReport = new LookApplyReport { Changed = changed, Milliseconds = watch.Elapsed.TotalMilliseconds, BakedBytes = BakedBytes, BakedTextures = BakedCount };
            return LastReport;
        }

        /// <summary>全部還原：材質指回原本的貼圖和顏色、烘的貼圖全部釋放。</summary>
        public void RestoreAll()
        {
            foreach (KeyValuePair<Material, Original> kv in _originals) Restore(kv.Key, kv.Value);
            _originals.Clear();
            foreach (List<Baked> list in _baked.Values) ReleaseAll(list);
            _baked.Clear();
            _transforms.Clear();
            Current = new LookSelection();
        }

        void OnDestroy()
        {
            // 模型本身還在（只刪了這個元件）時先還原；模型整個刪掉時材質也跟著刪，還原也沒關係
            foreach (KeyValuePair<Material, Original> kv in _originals)
                if (kv.Key != null) Restore(kv.Key, kv.Value);
            _originals.Clear();
            foreach (List<Baked> list in _baked.Values) ReleaseAll(list);
            _baked.Clear();
        }

        static void ReleaseAll(List<Baked> list)
        {
            foreach (Baked b in list) LookBaker.Release(b.Texture, b.Bytes);
            list.Clear();
        }

        // ================================================================ 換一個部位

        void RebakePart(LookPart part, LookChoice choice)
        {
            List<Baked> old = TakeBaked(part);
            RestorePart(part);
            _transforms.Remove(part);
            LookMaterialInfo reference = Info.ReferenceOf(part);
            LookStats stats = Info.StatsOf(part);
            Lab? target = stats.Valid ? LookSelection.TargetOf(choice, stats.Dominant, part == LookPart.Hair ? SkinForHair : default, ForPlayer) : null;
            if (target.HasValue)
            {
                LookTransform main = LookTransform.Build(stats.Dominant, target.Value);
                LookTransform design = LookTransform.BuildDesign(stats.Dominant, target.Value);
                _transforms[part] = main;
                // 面積最大的材質換成目標；其他材質（翻領、縫線、髮帽）照「設計的換色」算出自己的目標：原本差多少，換色後還是差多少
                BakeMaterials(part, mi =>
                {
                    if (mi == reference) return main;
                    LookStats own = Info.StatsOfMaterial(mi);
                    if (!own.Valid) return main;
                    return LookTransform.Build(own.Dominant, design.Apply(own.Dominant));
                });
            }
            ReleaseAll(old);
        }

        /// <summary>眉毛、睫毛：用頭髮的換色，只做一部分，而且不會比頭髮亮。</summary>
        void RebakeFollower(LookPart follower, LookChoice hairChoice)
        {
            List<Baked> old = TakeBaked(follower);
            RestorePart(follower);
            _transforms.Remove(follower);
            if (_transforms.TryGetValue(LookPart.Hair, out LookTransform hair) && !hairChoice.IsOriginal)
            {
                bool brow = follower == LookPart.Brows;
                float strength = brow ? LookSpec.BrowStrength : LookSpec.LashStrength;
                float darker = brow ? LookSpec.BrowDarkerThanHair : LookSpec.LashDarkerThanHair;
                float cap = Mathf.Max(LookSpec.MinLightness, hair.Target.L - darker);
                LookTransform design = LookTransform.BuildDesign(hair.Ref, hair.Target);
                LookTransform fallback = LookTransform.Build(hair.Ref, hair.Target, strength, cap);
                _transforms[follower] = fallback;
                BakeMaterials(follower, mi =>
                {
                    LookStats own = Info.StatsOfMaterial(mi);
                    if (!own.Valid) return fallback;
                    return LookTransform.Build(own.Dominant, design.Apply(own.Dominant), strength, cap);
                });
            }
            ReleaseAll(old);
        }

        List<Baked> TakeBaked(LookPart part)
        {
            if (!_baked.TryGetValue(part, out List<Baked> list)) return new List<Baked>();
            _baked.Remove(part);
            return list;
        }

        void RestorePart(LookPart part)
        {
            foreach (LookMaterialInfo mi in Info.InPart(part))
                if (_originals.TryGetValue(mi.Material, out Original o)) Restore(mi.Material, o);
        }

        static void Restore(Material m, Original o)
        {
            if (m == null) return;
            if (m.HasProperty(MainTexId)) m.SetTexture(MainTexId, o.Main);
            if (m.HasProperty(ShadeTexId)) m.SetTexture(ShadeTexId, o.Shade);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, o.Color);
            if (m.HasProperty(ShadeColorId)) m.SetColor(ShadeColorId, o.ShadeColor);
            if (m.HasProperty(OutlineColorId)) m.SetColor(OutlineColorId, o.Outline);
            if (m.HasProperty(RimColorId)) m.SetColor(RimColorId, o.Rim);
            if (m.HasProperty(MatcapColorId)) m.SetColor(MatcapColorId, o.Matcap);
            if (m.HasProperty(EmissionColorId)) m.SetColor(EmissionColorId, o.Emission);
        }

        Original Remember(Material m)
        {
            if (_originals.TryGetValue(m, out Original o)) return o;
            o = new Original
            {
                Main = m.HasProperty(MainTexId) ? m.GetTexture(MainTexId) : null,
                Shade = m.HasProperty(ShadeTexId) ? m.GetTexture(ShadeTexId) : null,
                Color = m.HasProperty(ColorId) ? m.GetColor(ColorId) : Color.white,
                ShadeColor = m.HasProperty(ShadeColorId) ? m.GetColor(ShadeColorId) : Color.white,
                Outline = m.HasProperty(OutlineColorId) ? m.GetColor(OutlineColorId) : Color.black,
                Rim = m.HasProperty(RimColorId) ? m.GetColor(RimColorId) : Color.black,
                Matcap = m.HasProperty(MatcapColorId) ? m.GetColor(MatcapColorId) : Color.black,
                Emission = m.HasProperty(EmissionColorId) ? m.GetColor(EmissionColorId) : Color.black,
            };
            _originals[m] = o;
            return o;
        }

        /// <summary>這個部位每個材質照它自己的換色換：同一張貼圖（乘同樣的顏色、同樣的換色）在這個部位只烘一次。</summary>
        void BakeMaterials(LookPart part, System.Func<LookMaterialInfo, LookTransform> transformFor)
        {
            var list = new List<Baked>();
            _baked[part] = list;
            var cache = new List<(Texture source, Color factor, Color divide, LookTransform t, Texture baked)>();

            Texture BakeOnce(Texture source, Color factor, Color divide, LookTransform t)
            {
                if (source == null) return null;
                foreach (var c in cache)
                    if (c.source == source && c.factor == factor && c.divide == divide && c.t.SameAs(t)) return c.baked;
                Texture baked = LookBaker.Bake(source, t, factor, divide, out long bytes);
                if (baked != null) list.Add(new Baked { Texture = baked, Bytes = bytes });
                cache.Add((source, factor, divide, t, baked));
                return baked;
            }

            foreach (LookMaterialInfo mi in Info.InPart(part))
            {
                Material m = mi.Material;
                if (m == null) continue;
                LookTransform t = transformFor(mi);
                Original o = Remember(m);
                bool colorBound = mi.BoundProperties.Contains("_Color");
                Color white = new Color(1f, 1f, 1f, 1f);

                // 亮部：貼圖 × _Color 一起烘進新的貼圖，_Color 改成白色（表情綁著 _Color 時，烘完除回去、_Color 不動）
                if (o.Main != null)
                {
                    Texture main = BakeOnce(o.Main, Lin(o.Color), colorBound ? Lin(o.Color) : white, t);
                    if (main != null)
                    {
                        m.SetTexture(MainTexId, main);
                        if (!colorBound && m.HasProperty(ColorId)) m.SetColor(ColorId, new Color(1f, 1f, 1f, o.Color.a));
                    }
                }
                else if (!colorBound && m.HasProperty(ColorId))
                {
                    SetLin(m, ColorId, t.ApplyLinear(Lin(o.Color)));
                }

                // 陰影：有陰影貼圖時（通常和亮部是同一張）照同樣的換色烘，_ShadeColor 是乘上去的顏色（只轉色相）；
                // 沒有陰影貼圖時 _ShadeColor 就是陰影本身的顏色，整個換
                if (m.HasProperty(ShadeTexId) || m.HasProperty(ShadeColorId))
                {
                    bool shadeBound = mi.BoundProperties.Contains("_ShadeColor");
                    if (o.Shade != null)
                    {
                        Texture shade = BakeOnce(o.Shade, white, white, t);
                        if (shade != null) m.SetTexture(ShadeTexId, shade);
                        if (!shadeBound) SetLin(m, ShadeColorId, t.TintLinear(Lin(o.ShadeColor)));
                    }
                    else if (!shadeBound)
                    {
                        SetLin(m, ShadeColorId, t.ApplyLinear(Lin(o.ShadeColor)));
                    }
                }

                // 描邊是固定的顏色（不是乘上去的）：整個換，不然換了顏色的衣服會留著一圈舊顏色的線
                if (m.HasProperty(OutlineColorId) && !mi.BoundProperties.Contains("_OutlineColor")) SetLin(m, OutlineColorId, t.OutlineLinear(Lin(o.Outline)));
                // 邊緣光、matcap、發光是加上去的光：只轉色相（灰白的不動）
                if (m.HasProperty(RimColorId) && !mi.BoundProperties.Contains("_RimColor")) SetLin(m, RimColorId, t.TintLinear(Lin(o.Rim)));
                if (m.HasProperty(MatcapColorId) && !mi.BoundProperties.Contains("_MatcapColor")) SetLin(m, MatcapColorId, t.TintLinear(Lin(o.Matcap)));
                if (m.HasProperty(EmissionColorId) && !mi.BoundProperties.Contains("_EmissionColor")) SetLin(m, EmissionColorId, t.TintLinear(Lin(o.Emission)));
            }
        }

        /// <summary>這個材質原本的亮部貼圖（測試用：還原之後要指回它）；沒有換過時回傳 null。</summary>
        public Texture OriginalMainOf(Material m) => _originals.TryGetValue(m, out Original o) ? o.Main : null;

        /// <summary>有沒有換過這個材質。</summary>
        public bool Touched(Material m) => _originals.ContainsKey(m);
    }
}
