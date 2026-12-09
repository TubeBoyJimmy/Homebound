using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 義式用的工具（精修外觀）：沖煮把手（58 mm、雙出水口）、填壓器、濃縮杯、沖煮頭的水柱，以及「粉」和「液面」的外觀。
    /// 每個工具都在自己的座標裡（原點、方向見 <see cref="IEspressoVisuals"/>）；「粉」和「液面」做成單位高度（y 0 到 1），功能零件只改支點的 localScale.y。
    /// </summary>
    internal static class RefinedEspressoTools
    {
        /// <summary>粉的半徑：比濾杯的內壁小一點點。</summary>
        public const float GroundsRadius = 0.0272f;
        /// <summary>濃縮杯杯底內側的高度（液面的支點在這裡）和液面的半徑（比杯子的內壁小）。</summary>
        public const float CupFloorY = 0.0072f;
        public const float LiquidRadius = 0.0258f;
        /// <summary>雙出水口的兩個出口離中心多遠（左右各一個）。</summary>
        public const float SpoutOffsetX = 0.011f;
        /// <summary>出水口的底面比濾杯杯口低多少：和填壓墊的 <see cref="BaristaLayout.PortafilterRestHeight"/> 一樣，把手放在墊子上剛好踩著墊子。</summary>
        public const float SpoutDrop = BaristaLayout.PortafilterRestHeight;

        static Vector2 V(float u, float v) => new Vector2(u, v);

        /// <summary>
        /// 沖煮把手（不含粉）：原點在濾杯杯口的中心，原點以上沒有東西。鍍鉻的杯身（濾杯在裡面，看得到內壁和杯底）、兩邊的耳、
        /// 底下的雙出水口（分流座＋兩個朝下的出口）、往 −Z 伸出去、往下斜 8 度的黑色握柄（末端離原點約 17 公分）。
        /// </summary>
        public static void Portafilter(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            float depth = BaristaLayout.BasketDepth;
            b.Use(m.Chrome);
            // 外壁由下往上 → 杯口 → 濾杯的內壁往下 → 杯底（深度剛好是 BasketDepth）
            b.Lathe(new[]
            {
                V(0f, -0.034f), V(0.019f, -0.034f), V(0.0275f, -0.0315f), V(0.0325f, -0.0255f), V(0.0355f, -0.0140f), V(0.0368f, -0.0050f),
                V(0.0368f, -0.0012f), V(0.0352f, 0f), V(0.0296f, 0f), V(0.0290f, -0.0015f), V(0.0287f, -0.0200f), V(0.0272f, -depth + 0.0007f),
                V(0.0240f, -depth), V(0f, -depth),
            }, 28);
            // 兩邊的耳（卡進沖煮頭的地方；放在磨豆機的把手架上時就是擱在兩支臂上的那一段）
            foreach (float side in new[] { -1f, 1f })
                b.Box(new Vector3(side * 0.0425f, -0.0042f, 0f), new Vector3(0.0135f, 0.0060f, 0.017f));
            // 雙出水口：杯底下一塊寬 3 公分的分流座，兩個朝下的出口直接掛在它底下（底面剛好在 −SpoutDrop）。
            // 沖煮頭的水柱（x = ±SpoutOffsetX）從杯底一路藏在分流座和出口裡，出口以下才看得到。
            b.Lathe(new[] { V(0f, -0.0430f), V(0.0110f, -0.0430f), V(0.0138f, -0.0410f), V(0.0148f, -0.0375f), V(0.0148f, -0.0330f) }, 20);
            foreach (float side in new[] { -1f, 1f })
            {
                b.Push(new Vector3(side * SpoutOffsetX, -SpoutDrop, 0f));
                b.Lathe(new[] { V(0f, 0f), V(0.0030f, 0f), V(0.0042f, 0.0010f), V(0.0045f, 0.0030f), V(0.0045f, 0.0085f) }, 12);
                b.Pop();
            }
            // 握柄的頸（鍍鉻）
            b.Tube(new[] { new Vector3(0f, -0.0110f, -0.0330f), new Vector3(0f, -0.0135f, -0.0520f) }, 0.0080f, 12, false, true);
            // 握柄（黑）：沿著往下斜 8 度的軸轉出來
            b.Use(m.Black);
            var dir = new Vector3(0f, -Mathf.Sin(8f * Mathf.Deg2Rad), -Mathf.Cos(8f * Mathf.Deg2Rad));
            b.Push(new Vector3(0f, -0.0135f, -0.0500f), Quaternion.FromToRotation(Vector3.up, dir));
            b.Lathe(new[]
            {
                V(0f, 0f), V(0.0088f, 0f), V(0.0098f, 0.004f), V(0.0102f, 0.020f), V(0.0116f, 0.060f), V(0.0134f, 0.098f), V(0.0134f, 0.110f),
                V(0.0118f, 0.1165f), V(0.0065f, 0.1195f), V(0f, 0.1200f),
            }, 18);
            b.Pop();
        }

        /// <summary>粉：單位高度的圓柱（y 0 到 1），頂面是看得到的粉面。</summary>
        public static void Grounds(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            b.Use(m.Coffee);
            b.Lathe(new[] { V(GroundsRadius, 0f), V(GroundsRadius, 1f), V(0f, 1f) }, 28);
        }

        /// <summary>填壓器：原點在壓粉那一面的中心，握柄往 +Y。不鏽鋼的底座（平底、圓邊、往上收成細頸）＋木頭的握柄（中段細、頂上圓）。</summary>
        public static void Tamper(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            float r = BaristaLayout.TamperRadius;
            b.Use(m.Steel);
            b.Lathe(new[]
            {
                V(0f, 0f), V(r - 0.0015f, 0f), V(r, 0.0015f), V(r, 0.0105f), V(r - 0.0008f, 0.0125f), V(r - 0.0040f, 0.0135f), V(0.0170f, 0.0145f),
                V(0.0128f, 0.0180f), V(0.0118f, 0.0300f), V(0f, 0.0300f),
            }, 32);
            b.Use(m.Wood);
            b.Lathe(new[]
            {
                V(0f, 0.0280f), V(0.0125f, 0.0280f), V(0.0142f, 0.0320f), V(0.0178f, 0.0450f), V(0.0196f, 0.0580f), V(0.0186f, 0.0680f),
                V(0.0160f, 0.0760f), V(0.0170f, 0.0840f), V(0.0205f, 0.0920f), V(0.0200f, 0.0990f), V(0.0150f, 0.1035f), V(0.0075f, 0.1050f),
                V(0f, 0.1055f),
            }, 24);
        }

        /// <summary>
        /// 濃縮杯：原點在杯底中心。白色的厚瓷（杯壁約 7 公釐、杯口圓邊、底下一圈小圈足），空心（看得到內壁和杯底），右邊（+X）一個小耳朵。
        /// </summary>
        public static void Cup(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            float r = BaristaLayout.CupRadius, h = BaristaLayout.CupHeight;
            b.Use(m.Ceramic);
            b.Lathe(new[]
            {
                V(0f, 0f), V(0.0205f, 0f), V(0.0218f, 0.0010f), V(0.0224f, 0.0030f), V(0.0240f, 0.0042f), V(0.0268f, 0.0060f), V(0.0292f, 0.0090f),
                V(0.0311f, 0.0130f), V(0.0325f, 0.0180f), V(0.0334f, 0.0240f), V(r - 0.0001f, 0.0320f), V(r, 0.0450f), V(r - 0.0002f, h - 0.0040f),
                V(r - 0.0007f, h - 0.0008f), V(r - 0.0018f, h), V(0.0288f, h),
                V(0.0278f, h - 0.0008f), V(0.0272f, h - 0.0040f), V(0.0270f, 0.0400f), V(0.0268f, 0.0200f), V(0.0262f, 0.0125f), V(0.0245f, 0.0090f),
                V(0.0200f, 0.0075f), V(0f, CupFloorY),
            }, 24);
            // 小耳朵：一個圓角的環，兩端埋在杯壁裡
            List<Vector3> ear = RefinedEspressoMesh.Rounded(new[]
            {
                new Vector3(r - 0.0018f, 0.0440f, 0f), new Vector3(r + 0.0138f, 0.0425f, 0f),
                new Vector3(r + 0.0138f, 0.0245f, 0f), new Vector3(r - 0.0044f, 0.0185f, 0f),
            }, 0.0065f, 5);
            b.Tube(ear, 0.0034f, 8, false, false);
        }

        /// <summary>液面：單位高度的圓柱（y 0 到 1），比杯子的內壁小。</summary>
        public static void Liquid(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            b.Use(m.Coffee);
            b.Lathe(new[] { V(LiquidRadius, 0f), V(LiquidRadius, 1f), V(0f, 1f) }, 24);
        }

        /// <summary>
        /// 沖煮頭的水柱：原點在出水口（<see cref="BaristaLayout.SpoutY"/>），兩道細細的咖啡（雙出水口）往下到滴水盤，越往下越細。
        /// 上端從沖煮頭的底面開始：裝著把手時藏在把手裡，沒裝把手（只是出水）時就是從沖煮頭流下來。
        /// </summary>
        public static void Stream(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            b.Use(m.Coffee);
            b.NoShadows(m.Coffee);
            const float top = BaristaLayout.GroupSeatY - BaristaLayout.SpoutY;
            const float bottom = -(BaristaLayout.SpoutY - BaristaLayout.TrayY);
            foreach (float side in new[] { -1f, 1f })
            {
                var path = new List<Vector3>();
                for (int i = 0; i <= 6; i++) path.Add(new Vector3(side * SpoutOffsetX, Mathf.Lerp(top, bottom, i / 6f), 0f));
                b.Tube(path, 0.0021f, 6, false, true, endRadius: 0.0014f);
            }
        }
    }
}
