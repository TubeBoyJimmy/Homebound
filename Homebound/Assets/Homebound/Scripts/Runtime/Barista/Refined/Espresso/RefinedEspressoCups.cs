using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 第八批 bar1 加的義式這一半的外觀：卡布奇諾杯（連杯碟）、拿鐵杯、擦粉碗的乾毛巾，和吧台上的擺設
    /// （兩台溫杯區上的擺設杯、奶缸和橡膠墊、擦蒸氣管的濕毛巾）。都用 <see cref="RefinedEspressoMesh"/> 畫、共用 <see cref="RefinedEspressoMaterials"/>，
    /// 沒有文字和商標。杯子的尺寸照 <see cref="BaristaLayout"/>（設計 §2.2：卡布杯 170 ml、口徑約 9 公分、高 6.5 公分的鬱金香形；
    /// 拿鐵杯 280 ml、口徑約 10.5 公分、高 7.2 公分的寬口碗形）。
    /// </summary>
    internal static class RefinedEspressoCups
    {
        static Vector2 V(float u, float v) => new Vector2(u, v);

        /// <summary>卡布杯杯子內側的底（從杯碟底算起）和液面的半徑（杯子下半段的內徑；這一段只裝濃縮，在杯底附近）。</summary>
        public const float CappuccinoFloorY = BaristaLayout.CappuccinoSaucerHeight + 0.0075f;
        public const float CappuccinoLiquidRadius = 0.0235f;
        /// <summary>拿鐵杯杯子內側的底和液面的半徑。</summary>
        public const float LatteFloorY = 0.0080f;
        public const float LatteLiquidRadius = 0.0290f;

        /// <summary>卡布奇諾杯連杯碟：白色厚瓷，杯碟中間一圈凹下去，鬱金香形的杯子（下面收、杯口微微外翻），右邊一個耳朵。</summary>
        public static void Cappuccino(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            b.Use(m.Ceramic);
            float sr = BaristaLayout.CappuccinoSaucerRadius, sh = BaristaLayout.CappuccinoSaucerHeight;
            // 杯碟：圈足、往外斜上去的碟面、圓邊、中間放杯子的凹槽
            b.Lathe(new[]
            {
                V(0f, 0.0008f), V(0.040f, 0.0008f), V(0.042f, 0f), V(0.046f, 0f), V(0.047f, 0.0015f), V(sr - 0.004f, sh - 0.0015f), V(sr, sh - 0.0005f),
                V(sr - 0.0015f, sh), V(sr - 0.006f, sh - 0.0012f), V(0.033f, 0.0042f), V(0.0255f, 0.0038f), V(0f, 0.0038f),
            }, 32);
            // 杯子：坐在杯碟的凹槽上
            float y0 = 0.0038f, h = BaristaLayout.CappuccinoCupOnlyHeight, r = BaristaLayout.CappuccinoCupRadius;
            b.Lathe(new[]
            {
                V(0f, y0), V(0.0205f, y0), V(0.0225f, y0 + 0.0012f), V(0.0232f, y0 + 0.004f), V(0.0262f, y0 + 0.0062f), V(0.0320f, y0 + 0.0130f),
                V(0.0375f, y0 + 0.0240f), V(0.0418f, y0 + 0.0380f), V(0.0440f, y0 + 0.0520f), V(r, y0 + h - 0.003f), V(r - 0.0004f, y0 + h - 0.0005f),
                V(r - 0.0018f, y0 + h), V(r - 0.0042f, y0 + h - 0.0010f), V(0.0408f, y0 + 0.0520f), V(0.0385f, y0 + 0.0380f), V(0.0340f, y0 + 0.0240f),
                V(0.0280f, y0 + 0.0140f), V(0.0220f, CappuccinoFloorY + 0.0008f), V(0f, CappuccinoFloorY),
            }, 28);
            Ear(b, r, y0 + 0.020f, y0 + 0.048f, 0.017f);
        }

        public static void CappuccinoLiquid(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            b.Use(m.Coffee);
            b.Lathe(new[] { V(CappuccinoLiquidRadius, 0f), V(CappuccinoLiquidRadius, 1f), V(0f, 1f) }, 24);
        }

        /// <summary>拿鐵杯：寬口的碗形（杯底窄、往上張開、杯口最寬），白色厚瓷，右邊一個耳朵。</summary>
        public static void Latte(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            b.Use(m.Ceramic);
            float r = BaristaLayout.LatteCupRadius, h = BaristaLayout.LatteCupHeight;
            b.Lathe(new[]
            {
                V(0f, 0f), V(0.0255f, 0f), V(0.0272f, 0.0012f), V(0.0278f, 0.0040f), V(0.0305f, 0.0062f), V(0.0370f, 0.0140f), V(0.0435f, 0.0260f),
                V(0.0482f, 0.0400f), V(0.0510f, 0.0540f), V(r, h - 0.003f), V(r - 0.0004f, h - 0.0005f), V(r - 0.0018f, h), V(r - 0.0044f, h - 0.0010f),
                V(0.0478f, 0.0540f), V(0.0450f, 0.0400f), V(0.0405f, 0.0260f), V(0.0345f, 0.0150f), V(0.0280f, LatteFloorY + 0.0008f), V(0f, LatteFloorY),
            }, 30);
            Ear(b, r - 0.003f, 0.024f, 0.054f, 0.018f);
        }

        public static void LatteLiquid(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            b.Use(m.Coffee);
            b.Lathe(new[] { V(LatteLiquidRadius, 0f), V(LatteLiquidRadius, 1f), V(0f, 1f) }, 24);
        }

        /// <summary>杯子右邊（+X）的耳朵：圓角的環，兩端埋在杯壁裡。</summary>
        static void Ear(RefinedEspressoMesh b, float wallX, float low, float high, float reach)
        {
            List<Vector3> ear = RefinedEspressoMesh.Rounded(new[]
            {
                new Vector3(wallX - 0.002f, high, 0f), new Vector3(wallX + reach, high - 0.002f, 0f),
                new Vector3(wallX + reach, low + 0.004f, 0f), new Vector3(wallX - 0.004f, low, 0f),
            }, 0.007f, 5);
            b.Tube(ear, 0.0036f, 8, false, false);
        }

        /// <summary>
        /// 檯面上的擺設（吧台座標，併在敲渣桶的網格裡：黑、不鏽鋼、咖啡色）：擦粉碗的乾毛巾（咖啡色的布，摺成長方形；黑色的檯面上看得出來）、
        /// 奶缸（350 ml 的不鏽鋼尖嘴壺）倒扣在小橡膠墊上、擦蒸氣管的濕毛巾（摺小一點）。
        /// </summary>
        public static void CounterExtras(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            // ---- 乾毛巾：上面一層比下面短一點，看得出是摺的；摺的那一邊圓一點 ----
            Vector3 t0 = BaristaLayout.TowelHome, size = BaristaLayout.TowelSize;
            b.Use(m.Coffee);
            b.Box(t0 + new Vector3(0f, size.y * 0.25f, 0f), new Vector3(size.x, size.y * 0.5f, size.z));
            b.Box(t0 + new Vector3(-0.006f, size.y * 0.72f, 0.002f), new Vector3(size.x - 0.014f, size.y * 0.46f, size.z - 0.006f));
            b.Push(t0 + new Vector3(size.x / 2f - 0.006f, size.y * 0.5f, 0f), Quaternion.FromToRotation(Vector3.up, Vector3.forward));
            b.Lathe(new[] { V(size.y * 0.5f, -size.z / 2f), V(size.y * 0.5f, size.z / 2f) }, 10);
            b.Pop();

            // ---- 奶缸倒扣在小橡膠墊上 ----
            Vector3 p = BaristaLayout.PitcherHome;
            b.Use(m.Black);
            b.Box(new Vector3(p.x, p.y / 2f, p.z), new Vector3(0.11f, p.y, 0.11f));
            b.Use(m.Steel);
            float h = BaristaLayout.PitcherHeight, rb = BaristaLayout.PitcherRadius;
            b.Push(new Vector3(p.x, p.y + h, p.z), Quaternion.Euler(180f, 0f, 0f));
            b.Lathe(new[]
            {
                V(0f, 0f), V(rb - 0.004f, 0f), V(rb, 0.004f), V(rb - 0.002f, 0.045f), V(rb - 0.006f, h - 0.012f), V(rb - 0.004f, h - 0.002f),
                V(rb - 0.0055f, h), V(rb - 0.008f, h - 0.004f),
            }, 24);
            b.Pop();
            b.Tube(new[] { new Vector3(p.x, p.y + 0.004f, p.z - rb + 0.006f), new Vector3(p.x, p.y + 0.002f, p.z - rb - 0.012f) }, 0.006f, 8, true, true);
            b.Tube(RefinedEspressoMesh.Rounded(new[]
            {
                new Vector3(p.x + rb - 0.004f, p.y + h - 0.020f, p.z), new Vector3(p.x + rb + 0.026f, p.y + h - 0.024f, p.z),
                new Vector3(p.x + rb + 0.026f, p.y + 0.040f, p.z), new Vector3(p.x + rb - 0.006f, p.y + 0.030f, p.z),
            }, 0.008f, 4), 0.0045f, 8, false, false);

            // ---- 擦蒸氣管的濕毛巾 ----
            Vector3 w = BaristaLayout.SteamTowelHome;
            b.Use(m.Black);
            b.Box(new Vector3(w.x, 0.008f, w.z), new Vector3(0.075f, 0.016f, 0.115f));
            b.Box(new Vector3(w.x - 0.004f, 0.020f, w.z + 0.003f), new Vector3(0.066f, 0.010f, 0.105f));
        }

        /// <summary>
        /// Leva 溫杯格柵後排的擺設杯（吧台座標，併在 Leva 的網格裡：瓷）：格柵只有 21 公分深，前排是真的卡布杯和拿鐵杯，
        /// 後排只放得下濃縮杯大小的（疊一個、兩個）。真的杯子的位置（LevaCupHome、CappuccinoCupHome、LatteCupHome）上和它們前面不放東西。
        /// Strada 的溫杯區本來就有 4 個真的濃縮杯，不另外加（Strada 的網格沒有瓷的材質，加了就多畫一次）。
        /// </summary>
        public static void LevaWarmerExtras(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            float ly = BaristaLayout.LevaCupWarmerY, lz = 0.432f;
            EspressoStack(b, m, new Vector3(1.965f, ly, lz), 2);
            EspressoStack(b, m, new Vector3(2.045f, ly, lz), 1);
            EspressoStack(b, m, new Vector3(2.125f, ly, lz), 2);
            EspressoStack(b, m, new Vector3(2.205f, ly, lz), 1);
            EspressoStack(b, m, new Vector3(2.520f, ly, lz), 2);
        }

        static readonly Vector2[] EspressoOuter =
        {
            V(0f, 0f), V(0.0205f, 0f), V(0.0224f, 0.003f), V(0.0268f, 0.006f), V(0.0311f, 0.013f), V(0.0334f, 0.024f), V(0.034f, 0.045f),
            V(0.0338f, 0.054f), V(0.0322f, 0.058f), V(0.0278f, 0.0575f), V(0.0270f, 0.040f), V(0.0245f, 0.009f), V(0f, 0.0072f),
        };

        /// <summary>疊起來的濃縮杯（正放，上面那個坐進下面那個的杯口一點）。</summary>
        static void EspressoStack(RefinedEspressoMesh b, RefinedEspressoMaterials m, Vector3 at, int count)
        {
            b.Use(m.Ceramic);
            for (int i = 0; i < count; i++)
            {
                b.Push(at + Vector3.up * (0.046f * i));
                b.Lathe(EspressoOuter, 14);
                b.Pop();
            }
        }

        /// <summary>倒扣的卡布杯（杯口朝下放在格柵上）。</summary>
        static void InvertedCappuccino(RefinedEspressoMesh b, RefinedEspressoMaterials m, Vector3 at)
        {
            b.Use(m.Ceramic);
            float h = BaristaLayout.CappuccinoCupOnlyHeight, r = BaristaLayout.CappuccinoCupRadius;
            b.Push(at + Vector3.up * h, Quaternion.Euler(180f, 0f, 0f));
            b.Lathe(new[]
            {
                V(0f, 0f), V(0.0205f, 0f), V(0.0232f, 0.004f), V(0.0262f, 0.0062f), V(0.0320f, 0.013f), V(0.0375f, 0.024f), V(0.0418f, 0.038f),
                V(0.0440f, 0.052f), V(r, h - 0.003f), V(r - 0.0018f, h), V(r - 0.0042f, h - 0.001f), V(0.0408f, 0.052f), V(0.030f, 0.020f), V(0f, 0.008f),
            }, 24);
            b.Pop();
        }

        /// <summary>一疊杯碟。</summary>
        static void SaucerStack(RefinedEspressoMesh b, RefinedEspressoMaterials m, Vector3 at, int count)
        {
            b.Use(m.Ceramic);
            float sr = 0.062f;
            for (int i = 0; i < count; i++)
            {
                b.Push(at + Vector3.up * (0.006f * i));
                b.Lathe(new[] { V(0f, 0.0008f), V(0.036f, 0.0008f), V(0.040f, 0f), V(sr - 0.004f, 0.0045f), V(sr, 0.006f), V(sr - 0.006f, 0.0062f), V(0.03f, 0.004f), V(0f, 0.004f) }, 24);
                b.Pop();
            }
        }
    }
}
