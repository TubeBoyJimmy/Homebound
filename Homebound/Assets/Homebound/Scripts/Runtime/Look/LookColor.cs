using UnityEngine;

namespace Homebound.Runtime.Look
{
    /// <summary>OKLab 的一個顏色（L 明度 0–1，a、b 色度的兩個軸）。</summary>
    public struct Lab
    {
        public float L, a, b;

        public Lab(float l, float a, float b)
        {
            L = l;
            this.a = a;
            this.b = b;
        }

        /// <summary>彩度（色度向量的長度）。</summary>
        public float C => Mathf.Sqrt(a * a + b * b);

        /// <summary>色相（弧度，-π..π）。</summary>
        public float H => Mathf.Atan2(b, a);

        public override string ToString() => $"L {L:F3} C {C:F3} h {H * Mathf.Rad2Deg:F0}°";
    }

    /// <summary>
    /// 造型的色彩數學：sRGB ⇄ 線性 ⇄ OKLab（Björn Ottosson 2020 的定義，數字照原文）。
    /// 換色在 OKLab 裡做：明度和人眼的感覺接近等距，換色相時明度不會跟著跑（HSV 換色相時黃色會變亮、藍色會變暗）。
    /// 烘色的著色器（Resources/HbLook/LookBake.shader）用同一套公式；這裡是 C# 的版本（算參數、換顏色參數、測試）。
    /// </summary>
    public static class LookColor
    {
        public static float ToLinear(float c) => c <= 0.04045f ? c / 12.92f : Mathf.Pow((c + 0.055f) / 1.055f, 2.4f);

        public static float ToSrgb(float c)
        {
            c = Mathf.Max(0f, c);
            return c <= 0.0031308f ? c * 12.92f : 1.055f * Mathf.Pow(c, 1f / 2.4f) - 0.055f;
        }

        /// <summary>0–255 的 sRGB 換成線性。</summary>
        public static Color FromSrgb255(int r, int g, int b) => new Color(ToLinear(r / 255f), ToLinear(g / 255f), ToLinear(b / 255f), 1f);

        public static Color LinearToSrgb(Color c) => new Color(ToSrgb(c.r), ToSrgb(c.g), ToSrgb(c.b), c.a);
        public static Color SrgbToLinear(Color c) => new Color(ToLinear(c.r), ToLinear(c.g), ToLinear(c.b), c.a);

        static float Cbrt(float x) => x < 0f ? -Mathf.Pow(-x, 1f / 3f) : Mathf.Pow(x, 1f / 3f);

        /// <summary>線性 sRGB → OKLab。</summary>
        public static Lab ToLab(Color linear)
        {
            float l = 0.4122214708f * linear.r + 0.5363325363f * linear.g + 0.0514459929f * linear.b;
            float m = 0.2119034982f * linear.r + 0.6806995451f * linear.g + 0.1073969566f * linear.b;
            float s = 0.0883024619f * linear.r + 0.2817188376f * linear.g + 0.6299787005f * linear.b;
            float l_ = Cbrt(l), m_ = Cbrt(m), s_ = Cbrt(s);
            return new Lab(
                0.2104542553f * l_ + 0.7936177850f * m_ - 0.0040720468f * s_,
                1.9779984951f * l_ - 2.4285922050f * m_ + 0.4505937099f * s_,
                0.0259040371f * l_ + 0.7827717662f * m_ - 0.8086757660f * s_);
        }

        /// <summary>OKLab → 線性 sRGB（沒有裁到 0–1）。</summary>
        public static Color ToLinear(Lab c)
        {
            float l_ = c.L + 0.3963377774f * c.a + 0.2158037573f * c.b;
            float m_ = c.L - 0.1055613458f * c.a - 0.0638541728f * c.b;
            float s_ = c.L - 0.0894841775f * c.a - 1.2914855480f * c.b;
            float l = l_ * l_ * l_, m = m_ * m_ * m_, s = s_ * s_ * s_;
            return new Color(
                4.0767416621f * l - 3.3077115913f * m + 0.2309699292f * s,
                -1.2684380046f * l + 2.6097574011f * m - 0.3413193965f * s,
                -0.0041960863f * l - 0.7034186147f * m + 1.7076147010f * s,
                1f);
        }

        public static Lab FromSrgb255ToLab(int r, int g, int b) => ToLab(FromSrgb255(r, g, b));

        /// <summary>兩個顏色在 OKLab 的距離（大約：0.02 看得出差別、0.1 明顯不同）。</summary>
        public static float Distance(Lab x, Lab y)
        {
            float dl = x.L - y.L, da = x.a - y.a, db = x.b - y.b;
            return Mathf.Sqrt(dl * dl + da * da + db * db);
        }

        static bool InBox(Color c, float max) => c.r >= -1e-4f && c.g >= -1e-4f && c.b >= -1e-4f && c.r <= max + 1e-4f && c.g <= max + 1e-4f && c.b <= max + 1e-4f;

        /// <summary>
        /// 收進「線性 0–max」的範圍：明度先限制在 max 的灰能到的範圍，再保持明度和色相、把彩度往內收（二分法 12 次）。
        /// 和烘色著色器的 GamutMap 一樣。
        /// </summary>
        public static Lab GamutMap(Lab c, float max = 1f)
        {
            float lMax = Cbrt(Mathf.Max(1e-6f, max));
            c.L = Mathf.Clamp(c.L, 0f, lMax);
            if (InBox(ToLinear(c), max)) return c;
            float lo = 0f, hi = 1f;
            for (int i = 0; i < 12; i++)
            {
                float mid = (lo + hi) * 0.5f;
                if (InBox(ToLinear(new Lab(c.L, c.a * mid, c.b * mid)), max)) lo = mid;
                else hi = mid;
            }
            return new Lab(c.L, c.a * lo, c.b * lo);
        }

        /// <summary>OKLab → 線性 sRGB，收進 0–max（顯示、存成顏色參數用）。</summary>
        public static Color ToLinearClamped(Lab c, float max = 1f, float alpha = 1f)
        {
            Color rgb = ToLinear(GamutMap(c, max));
            return new Color(Mathf.Clamp(rgb.r, 0f, max), Mathf.Clamp(rgb.g, 0f, max), Mathf.Clamp(rgb.b, 0f, max), alpha);
        }

        /// <summary>線性顏色的亮度（Rec. 709 係數）。</summary>
        public static float Luminance(Color linear) => 0.2126f * linear.r + 0.7152f * linear.g + 0.0722f * linear.b;

        /// <summary>sRGB 0–255 的 LUT（讀回 8 位元貼圖時用）。</summary>
        public static readonly float[] Srgb8ToLinear = BuildLut();

        static float[] BuildLut()
        {
            var lut = new float[256];
            for (int i = 0; i < 256; i++) lut[i] = ToLinear(i / 255f);
            return lut;
        }

        /// <summary>給人看的十六進位（#RRGGBB，sRGB）。</summary>
        public static string Hex(Color linear)
        {
            Color s = LinearToSrgb(linear);
            return "#" + ColorUtility.ToHtmlStringRGB(new Color(Mathf.Clamp01(s.r), Mathf.Clamp01(s.g), Mathf.Clamp01(s.b)));
        }
    }
}
