using UnityEngine;

namespace Homebound.Runtime.Look
{
    /// <summary>
    /// 一個材質的換色（OKLab 裡算；烘色的著色器 LookBake.shader 用同一套公式，數字由這裡算好傳過去）。
    /// <para><b>做法</b>：原本那個材質最多的顏色（<see cref="Ref"/>）換成目標（<see cref="Target"/>），其他的顏色「照它和主要顏色的關係」跟著換：</para>
    /// <list type="bullet">
    /// <item>明度：和主要顏色差多少，加到目標上。差得不多的部分（皺褶、髮絲這種陰影的筆觸，<see cref="LookSpec.ShadingRange"/> 以內）先乘上
    /// <see cref="LightScale"/>（目標和原本的明度比的 0.75 次方：白布上的皺褶比黑布上的明顯，像燈光一樣）；差得多的部分（白色的領子、黑色的扣子這種設計）照原樣加；
    /// 快碰到上下限時慢慢收（<see cref="LookSpec.KneeFraction"/>），不會一刀切成死白、死黑。所以筆觸、皺褶、髮絲的明暗都留著。</item>
    /// <item>色度（原本有顏色時）：每個像素的色度分成「沿著主要顏色的那一份」和「其餘的」：前者換成目標（同一塊布亮一點、暗一點的地方跟著變），
    /// 後者（筆觸本來的色偏、別的顏色的細節）轉同樣的色相角度、照彩度的比例縮放。沒有顏色的像素兩份都是 0：白的還是白的、黑的還是黑的。</item>
    /// <item>原本幾乎沒有顏色（黑髮、灰布）：色相沒有意義，直接用目標的顏色（照明度的比例），原本細微的色偏照原樣留著
    /// （<see cref="LookSpec.SourceChromaMin"/>–Max 之間兩種做法平滑地過渡）。</item>
    /// <item>最後收進「線性 0–<see cref="LookSpec.MaxAlbedoLinear"/>」：保持明度和色相、往內收彩度；不會比乘客模型最白的襯衫更亮（後製的泛光不會讓它發光）。</item>
    /// </list>
    /// 同一個部位有好幾個材質時（外衣＋翻領＋縫線）：面積最大的那個換成目標；其他材質的主要顏色先用「設計的換色」（<see cref="BuildDesign"/>，明度照原樣差多少就差多少）
    /// 算出它自己的目標，再照上面的做法換它的貼圖。眉毛、睫毛用頭髮的換色，但只做一部分（<see cref="Strength"/>）、而且不會比頭髮亮（<see cref="LightCap"/>）。
    /// </summary>
    public struct LookTransform
    {
        public Lab Ref;
        public Lab Target;
        public float Cos, Sin;
        /// <summary>色相轉的角度（弧度）。</summary>
        public float Angle;
        /// <summary>原本有沒有顏色（0 = 黑、灰、白、海軍藍這種幾乎沒有顏色的；1 = 明顯有顏色；中間平滑地過渡）：有顏色才轉色相。</summary>
        public float Chromatic;
        /// <summary>保護沒有顏色的細節的程度（0–1，見 <see cref="LookSpec.ProtectChromaMin"/>）。</summary>
        public float Protect;
        public float ChromaScale;
        public float LightScale;
        public float ShadeRange;
        public float MinL, MaxL;
        public float Knee;
        public float MaxLinear;
        public float Strength;
        public float LightCap;

        /// <summary>
        /// 從原本的主要顏色、目標顏色算出換色的參數（換一個材質的貼圖用）。strength：做多少（1 = 全部）；lightCap：明度最多到哪裡（OKLab L，1 = 不限）。
        /// </summary>
        public static LookTransform Build(Lab source, Lab target, float strength = 1f, float lightCap = 1f)
        {
            float ls = Mathf.Pow(Mathf.Max(target.L, 1e-3f) / Mathf.Max(source.L, 1e-3f), LookSpec.LightnessGamma);
            return Make(source, target, Mathf.Clamp(ls, LookSpec.LightnessScaleMin, LookSpec.LightnessScaleMax), strength, lightCap);
        }

        /// <summary>
        /// 「設計的換色」：明度的差別照原樣（不乘倍率）。同一個部位裡其他材質的主要顏色用它換，翻領原本比外衣淺多少，換色後還是淺多少。
        /// </summary>
        public static LookTransform BuildDesign(Lab source, Lab target) => Make(source, target, 1f, 1f, 1f);

        static LookTransform Make(Lab source, Lab target, float lightScale, float strength, float lightCap)
        {
            float maxLinear = LookSpec.MaxAlbedoLinear;
            float maxL = Mathf.Pow(maxLinear, 1f / 3f);
            target = LookColor.GamutMap(target, maxLinear);
            float cd = source.C, ct = target.C;
            float wc = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(LookSpec.SourceChromaMin, LookSpec.SourceChromaMax, cd));
            // 色相轉的角度：主要的顏色轉到目標的色相（原本沒有顏色時只用在「有顏色的那一半」，見 Apply）
            float angle = Mathf.DeltaAngle(source.H * Mathf.Rad2Deg, target.H * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            float k = ct / Mathf.Max(cd, 1e-3f);
            return new LookTransform
            {
                Ref = source,
                Target = target,
                Cos = Mathf.Cos(angle),
                Sin = Mathf.Sin(angle),
                Angle = angle,
                Chromatic = wc,
                Protect = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(LookSpec.ProtectChromaMin, LookSpec.ProtectChromaMax, cd)),
                ChromaScale = Mathf.Clamp(k, 0f, LookSpec.ChromaScaleMax),
                LightScale = lightScale,
                ShadeRange = LookSpec.ShadingRange,
                MinL = LookSpec.MinLightness,
                MaxL = maxL,
                Knee = LookSpec.KneeFraction,
                MaxLinear = maxLinear,
                Strength = Mathf.Clamp01(strength),
                LightCap = Mathf.Clamp(lightCap, 0f, 1f),
            };
        }

        static float SoftSide(float x, float room, float knee)
        {
            if (room <= 1e-4f) return 0f;
            float k = knee * room;
            if (x <= k) return x;
            float rest = room - k;
            return k + rest * (1f - Mathf.Exp(-(x - k) / rest));
        }

        /// <summary>明度的偏差：<see cref="ShadeRange"/> 以內乘上 <see cref="LightScale"/>，超過的部分照原樣。</summary>
        float Scaled(float u)
        {
            float a = Mathf.Abs(u);
            float s = a <= ShadeRange ? a * LightScale : ShadeRange * LightScale + (a - ShadeRange);
            return u < 0f ? -s : s;
        }

        /// <summary>一個顏色（OKLab）換色。和著色器的 HbLookApply 一樣。</summary>
        public Lab Apply(Lab c)
        {
            float u = Scaled(c.L - Ref.L);
            float l = Target.L + (u >= 0f ? SoftSide(u, MaxL - Target.L, Knee) : -SoftSide(-u, Target.L - MinL, Knee));
            float gIn = Mathf.Clamp01(c.L / Mathf.Max(Ref.L, 1e-3f));
            float gOut = Mathf.Clamp01(l / Mathf.Max(Target.L, 1e-3f));
            // 原本幾乎沒有顏色（黑髮、灰布、海軍藍）：直接給目標的顏色（照明度的比例），原本細微的色偏照原樣加上去；
            // 原本有一點顏色時，比「這個明度應該有的彩度」少很多的像素（白色的滾邊、黑色的扣子）少給一點，換完還是沒有顏色
            float expected = Ref.C * gIn;
            float keep = Mathf.Lerp(1f, Mathf.Clamp01(c.C / Mathf.Max(expected, 1e-4f)), Protect);
            float na = keep * (Target.a * gOut + (c.a - Ref.a * gIn));
            float nb = keep * (Target.b * gOut + (c.b - Ref.b * gIn));
            // 原本有顏色：沿著主要顏色的那一份換成目標（同一塊布的明暗），其餘的（色偏、別的顏色）轉同樣的角度；
            // 沒有顏色的像素（白色的滾邊、黑色的扣子）兩份都是 0，換完還是沒有顏色
            float cd2 = Mathf.Max(Ref.a * Ref.a + Ref.b * Ref.b, 1e-6f);
            float along = (c.a * Ref.a + c.b * Ref.b) / cd2;
            float qa = c.a - along * Ref.a, qb = c.b - along * Ref.b;
            along = Mathf.Clamp(along, -1f, 1.5f);
            float ca = Target.a * along + (Cos * qa - Sin * qb) * ChromaScale;
            float cb = Target.b * along + (Sin * qa + Cos * qb) * ChromaScale;
            var o = new Lab(l, Mathf.Lerp(na, ca, Chromatic), Mathf.Lerp(nb, cb, Chromatic));
            if (Strength < 1f) o = new Lab(Mathf.Lerp(c.L, o.L, Strength), Mathf.Lerp(c.a, o.a, Strength), Mathf.Lerp(c.b, o.b, Strength));
            o.L = Mathf.Min(o.L, LightCap);
            return LookColor.GamutMap(o, MaxLinear);
        }

        /// <summary>線性顏色換色（alpha 照舊）。描邊、沒有陰影貼圖時的陰影色用這個。</summary>
        public Color ApplyLinear(Color linear)
        {
            Color o = LookColor.ToLinearClamped(Apply(LookColor.ToLab(linear)), MaxLinear, linear.a);
            return o;
        }

        /// <summary>
        /// 描邊的顏色：一般的深色線（黑、深灰、帶一點點顏色的深色，<see cref="LookSpec.PlainOutlineMaxL"/>、<see cref="LookSpec.PlainOutlineMaxC"/> 以下）不動——
        /// 模型的每件衣服、皮膚常常用同一個描邊色，只換一件會不一致；有顏色的描邊（照布的顏色調的，例如棕髮配深棕的線）換成目標的色相，
        /// 明度照原本和主要顏色差多少、彩度照原本和主要顏色的比例。所以換了顏色的衣服不會留著一圈舊顏色的線。
        /// </summary>
        public Color OutlineLinear(Color linear)
        {
            Lab c = LookColor.ToLab(new Color(Mathf.Max(0f, linear.r), Mathf.Max(0f, linear.g), Mathf.Max(0f, linear.b)));
            if (c.L <= LookSpec.PlainOutlineMaxL && c.C <= LookSpec.PlainOutlineMaxC) return linear;
            float u = c.L - Ref.L;
            float l = Target.L + (u >= 0f ? SoftSide(u, MaxL - Target.L, Knee) : -SoftSide(-u, Target.L - MinL, Knee));
            float chroma = Target.C * Mathf.Clamp(c.C / Mathf.Max(Ref.C, 0.02f), 0f, 1.5f);
            float h = Target.C > 1e-4f ? Target.H : c.H;
            var o = new Lab(l, Mathf.Cos(h) * chroma, Mathf.Sin(h) * chroma);
            if (Strength < 1f) o = new Lab(Mathf.Lerp(c.L, o.L, Strength), Mathf.Lerp(c.a, o.a, Strength), Mathf.Lerp(c.b, o.b, Strength));
            o.L = Mathf.Min(o.L, LightCap);
            return LookColor.ToLinearClamped(o, MaxLinear, linear.a);
        }

        /// <summary>
        /// 「乘上去」或「加上去」的顏色（陰影的乘數、邊緣光、matcap、發光）：明度不動，只轉同樣的色相角度、照比例縮放彩度；
        /// 幾乎沒有顏色的（灰、白、黑）不動。
        /// </summary>
        public Color TintLinear(Color linear)
        {
            Lab c = LookColor.ToLab(new Color(Mathf.Max(0f, linear.r), Mathf.Max(0f, linear.g), Mathf.Max(0f, linear.b)));
            if (c.C < 0.02f) return linear;
            // 原本沒有顏色時色相沒有意義：照「有顏色的程度」少轉一點
            float angle = Angle * Chromatic;
            float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
            float s = Mathf.Lerp(1f, Mathf.Clamp(ChromaScale, 0.3f, 1.5f), Chromatic);
            var o = new Lab(c.L, (cos * c.a - sin * c.b) * s, (sin * c.a + cos * c.b) * s);
            o = new Lab(Mathf.Lerp(c.L, o.L, Strength), Mathf.Lerp(c.a, o.a, Strength), Mathf.Lerp(c.b, o.b, Strength));
            float max = Mathf.Max(1f, Mathf.Max(linear.r, Mathf.Max(linear.g, linear.b)));
            Color rgb = LookColor.ToLinear(LookColor.GamutMap(o, max));
            return new Color(Mathf.Max(0f, rgb.r), Mathf.Max(0f, rgb.g), Mathf.Max(0f, rgb.b), linear.a);
        }

        /// <summary>傳給烘色著色器的參數。</summary>
        public void SetOn(Material bake)
        {
            bake.SetVector(RefId, new Vector4(Ref.L, Ref.a, Ref.b, Protect));
            bake.SetVector(TargetId, new Vector4(Target.L, Target.a, Target.b, 0f));
            bake.SetVector(XformId, new Vector4(Cos, Sin, ChromaScale, LightScale));
            bake.SetVector(RangeId, new Vector4(MinL, MaxL, Knee, MaxLinear));
            bake.SetVector(MixId, new Vector4(Strength, LightCap, ShadeRange, Chromatic));
        }

        /// <summary>比較兩組參數是不是一樣（烘過的貼圖可以共用）。</summary>
        public bool SameAs(LookTransform o) =>
            Mathf.Approximately(Ref.L, o.Ref.L) && Mathf.Approximately(Ref.a, o.Ref.a) && Mathf.Approximately(Ref.b, o.Ref.b)
            && Mathf.Approximately(Target.L, o.Target.L) && Mathf.Approximately(Target.a, o.Target.a) && Mathf.Approximately(Target.b, o.Target.b)
            && Mathf.Approximately(Cos, o.Cos) && Mathf.Approximately(Sin, o.Sin) && Mathf.Approximately(ChromaScale, o.ChromaScale) && Mathf.Approximately(Chromatic, o.Chromatic) && Mathf.Approximately(Protect, o.Protect)
            && Mathf.Approximately(LightScale, o.LightScale) && Mathf.Approximately(Strength, o.Strength) && Mathf.Approximately(LightCap, o.LightCap);

        static readonly int RefId = Shader.PropertyToID("_HbRef");
        static readonly int TargetId = Shader.PropertyToID("_HbTarget");
        static readonly int XformId = Shader.PropertyToID("_HbXform");
        static readonly int RangeId = Shader.PropertyToID("_HbRange");
        static readonly int MixId = Shader.PropertyToID("_HbMix");

        public override string ToString() => $"{Ref} → {Target}（轉 {Mathf.Atan2(Sin, Cos) * Mathf.Rad2Deg:F0}°、彩度 ×{ChromaScale:F2}、明暗 ×{LightScale:F2}、程度 {Strength:F2}）";
    }
}
