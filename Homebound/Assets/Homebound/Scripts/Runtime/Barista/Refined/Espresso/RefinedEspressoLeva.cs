using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// La Marzocco Leva X（拉霸機，2 沖煮頭；80 × 64.5 × 77.5 公分，鏡面不鏽鋼＋亮面黑色側框）的精修外觀。第二輪照使用者給的三張照片
    /// （斜前方、正面、斜後方）推回鏡頭、量過比例重做（比例表：tools-bar3/ratios-leva-x.md）：
    /// <list type="bullet">
    /// <item>機身是鏡面不鏽鋼的橫躺筒形：正面是一片平板（每個沖煮頭左邊一塊方形的小螢幕和一顆小旋鈕、左下一個方形底板上的黑色旋轉開關），
    /// 頂上是打孔的溫杯格柵，後面和兩側一圈黑色的欄杆，背後一大片圓弧往下彎。</item>
    /// <item>左右兩端是亮面黑色的側框：一個大圓環（中間嵌一片圓形的深色玻璃）、從圓環的頂往後下方掃下去的一道弧形的框接到後腳、
    /// 往前下方伸的前腳、貼著檯面的底槓，把機身架高；框和圓環之間的開口看得到機身的側面。</item>
    /// <item>每個沖煮頭：鍍鉻的卡榫環、黑色的把手座（兩側有耳朵）、鍍鉻的環，上面是透明＋黑色的機構外殼（看得到裡面的金屬桿），
    /// 外殼頂上一個側立的鍍鉻圓鼓（兩面是透明的圓盤），拉霸的軸心就在圓鼓的中心。拉霸本身（V 形張開的鍍鉻扁桿、黑色的圓柱握把）是另一個零件。</item>
    /// <item>頂面左右兩端各一支黑色橫向圓柱握把的蒸氣撥桿（鍍鉻的支架），兩側各一支不鏽鋼蒸氣管，右邊一支短的熱水出水管（圓頭）。</item>
    /// <item>滴水盤是三角形孔的打孔板，從機身正面往前伸出去，前緣一條不鏽鋼飾條，底下一片不鏽鋼的裙板。</item>
    /// </list>
    /// 沒有任何文字、商標、徽章（滴水盤前緣的牌子、背面的字、開關上的數字、圓窗後面的紅色圖案都不做）。安裝點全部照 <see cref="BaristaLayout"/>。
    /// 下面的尺寸寫在「機器自己的座標」：x 從兩片側框的正中間算、z 從滴水盤的前緣往後算（吧台座標 = 這個 + <see cref="Xc"/>、<see cref="Z0"/>）。
    /// </summary>
    internal static class RefinedEspressoLeva
    {
        const float Xc = BaristaLayout.LevaCenterX;
        const float Z0 = BaristaLayout.LevaTrayFrontZ;
        /// <summary>側框外側面、內側面離中線多遠（框厚 3.6 公分）。</summary>
        const float FrameOut = BaristaLayout.LevaWidth / 2f;
        const float FrameIn = FrameOut - 0.036f;
        const float PanelZ = BaristaLayout.LevaBodyFrontZ - Z0;
        const float TopY = BaristaLayout.LevaBodyTopY;
        const float BottomY = 0.085f;
        const float PanelBottomY = 0.150f;
        const float TrayHalf = 0.392f;
        const float TrayRim = BaristaLayout.TrayY + 0.005f;
        const float TrayBottom = 0.125f;
        /// <summary>側框圓環的中心（z, y）和內外半徑。</summary>
        static readonly Vector2 RingCentre = new Vector2(0.335f, 0.285f);
        const float RingOuter = 0.145f;
        const float RingInner = 0.108f;
        /// <summary>拉霸機構上面那個黑色外殼的正面（圓鼓在它前面）。</summary>
        const float HousingFront = 0.140f;

        static Vector2 V(float u, float v) => new Vector2(u, v);
        static Vector3 L(float x, float y, float z) => new Vector3(Xc + x, y, Z0 + z);

        public static void Body(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            SideFrames(b, m);
            Shell(b, m);
            CupWarmer(b, m);
            DripTray(b, m);
            foreach (float groupX in BaristaLayout.LevaGroupX)
            {
                float gx = groupX - Xc;
                Group(b, m, gx);
                Mechanism(b, m, gx);
                PanelControls(b, m, gx);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                // 蒸氣撥桿會動（吧台第二輪 B 段）：拿出來自己一個零件（RefinedMilkParts.LevaLever），不併在機身裡
                SteamWand(b, m, side);
            }
            HotWater(b, m);
            RotarySwitch(b, m);
        }

        // ---- 側框 ----

        static List<Vector2> Circle(Vector2 centre, float radius, int count)
        {
            var list = new List<Vector2>(count);
            for (int i = 0; i < count; i++)
            {
                float a = (float)i / count * Mathf.PI * 2f;
                list.Add(centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
            }
            return list;
        }

        static List<Vector2> ToBar(IList<Vector2> profile)
        {
            var list = new List<Vector2>(profile.Count);
            foreach (Vector2 p in profile) list.Add(new Vector2(Z0 + p.x, p.y));
            return list;
        }

        /// <summary>從圓環的頂往後下方掃到後腳的弧形框（外緣、內緣）。</summary>
        static readonly Vector2[] Sweep =
        {
            V(0.300f, 0.428f), V(0.400f, 0.436f), V(0.462f, 0.428f), V(0.500f, 0.400f), V(0.645f, 0.142f), V(0.645f, 0.000f),
            V(0.588f, 0.000f), V(0.590f, 0.120f), V(0.462f, 0.352f), V(0.430f, 0.376f), V(0.395f, 0.382f),
        };

        /// <summary>前腳：從圓環的前下方往前下方伸到前腳的底。</summary>
        static readonly Vector2[] FrontLeg =
        {
            V(0.205f, 0.228f), V(0.262f, 0.160f), V(0.168f, 0.030f), V(0.160f, 0.000f), V(0.100f, 0.000f), V(0.104f, 0.030f),
        };

        /// <summary>貼著檯面的底槓（前腳到後腳）。</summary>
        static readonly Vector2[] BottomBar = { V(0.100f, 0.000f), V(0.645f, 0.000f), V(0.645f, 0.032f), V(0.104f, 0.032f) };

        /// <summary>兩側亮面黑色的框：圓環（中間是深色的玻璃）、弧形的框、前腳、底槓。</summary>
        static void SideFrames(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            List<Vector2> ringOuter = ToBar(Circle(RingCentre, RingOuter, 40)), ringInner = ToBar(Circle(RingCentre, RingInner, 40));
            List<Vector2> sweep = ToBar(Sweep), leg = ToBar(FrontLeg), bar = ToBar(BottomBar);
            foreach (float side in new[] { -1f, 1f })
            {
                float xo = Xc + side * FrameOut, xi = Xc + side * FrameIn;
                float w0 = Mathf.Min(xo, xi), w1 = Mathf.Max(xo, xi);
                b.Use(m.Black);
                b.Frame(ringOuter, ringInner, Vector3.forward, Vector3.up, Vector3.right, w0, w1);
                b.Prism(sweep, Vector3.forward, Vector3.up, Vector3.right, w0, w1);
                b.Prism(leg, Vector3.forward, Vector3.up, Vector3.right, w0, w1);
                b.Prism(bar, Vector3.forward, Vector3.up, Vector3.right, w0, w1);
                // 圓窗裡的深色玻璃（比框的外側面凹進去 1 公分）
                b.Use(m.Screen);
                float xg = xo - side * 0.010f;
                b.Face(ringInner, Vector3.forward, Vector3.up, Vector3.right, xg, side * Vector3.right);
            }
        }

        // ---- 機身 ----

        /// <summary>鏡面不鏽鋼的外殼：正面的平板、頂面、往後斜下去的背面（上下各一道倒角）、底板；兩端是白色的側板（從側框的開口看得到）。</summary>
        static void Shell(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            float x0 = Xc - FrameIn, x1 = Xc + FrameIn;
            Vector2[] profile =
            {
                V(Z0 + PanelZ, TopY - 0.012f), V(Z0 + PanelZ + 0.004f, TopY - 0.004f), V(Z0 + PanelZ + 0.014f, TopY), V(Z0 + 0.440f, TopY), V(Z0 + 0.478f, 0.388f),
                V(Z0 + 0.612f, 0.150f), V(Z0 + 0.600f, BottomY), V(Z0 + PanelZ, BottomY),
            };
            b.Use(m.Chrome);
            b.SheetLeft(profile, Vector3.forward, Vector3.up, Vector3.right, x0, x1);
            // 正面的平板（下緣以下退後一點，滴水盤接在那裡）
            b.Box(new Vector3(Xc, (PanelBottomY + TopY - 0.012f) / 2f, Z0 + PanelZ + 0.005f), new Vector3(x1 - x0, TopY - 0.012f - PanelBottomY, 0.010f), RefinedEspressoMesh.Faces.NegZ);
            b.Box(new Vector3(Xc, (BottomY + PanelBottomY) / 2f, Z0 + PanelZ + 0.020f), new Vector3(x1 - x0, PanelBottomY - BottomY, 0.010f), RefinedEspressoMesh.Faces.NegZ);
            // 兩端的側板（白色；從側框的開口看得到）
            b.Use(m.Ceramic);
            var closed = new List<Vector2>(profile) { V(Z0 + PanelZ, PanelBottomY) };
            foreach (float side in new[] { -1f, 1f })
                b.Face(closed, Vector3.forward, Vector3.up, Vector3.right, Xc + side * FrameIn, side * Vector3.right);
        }

        /// <summary>溫杯區：打孔的格柵（圓孔），後面和兩側一圈黑色的欄杆（後面是一片黑色的扁板）。</summary>
        static void CupWarmer(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            const float half = 0.335f, z0 = 0.214f, z1 = 0.428f, y = TopY + 0.008f;
            b.Use(m.Grate);
            b.Tiled(L(-half, y, z0), Vector3.right, Vector3.forward, Vector3.up, 2f * half, z1 - z0, 0.082f, RefinedEspressoMaterials.RoundCell);
            b.Use(m.Steel);
            b.Box(L(0f, TopY + 0.004f, z0 - 0.004f), new Vector3(2f * half + 0.008f, 0.008f, 0.008f), RefinedEspressoMesh.Faces.All & ~RefinedEspressoMesh.Faces.NegY & ~RefinedEspressoMesh.Faces.PosZ);
            foreach (float side in new[] { -1f, 1f })
                b.Box(L(side * (half + 0.004f), TopY + 0.004f, (z0 + z1) / 2f), new Vector3(0.008f, 0.008f, z1 - z0), RefinedEspressoMesh.Faces.PosY | (side > 0f ? RefinedEspressoMesh.Faces.PosX : RefinedEspressoMesh.Faces.NegX));
            // 黑色的欄杆：後面一片扁板、兩側的方管（前端往下接到頂面）
            b.Use(m.Black);
            const float rail = 0.012f, railY = TopY + 0.040f, xr = half + 0.008f, zb = z1 + 0.006f;
            b.Box(L(0f, (TopY + railY + rail / 2f) / 2f, zb), new Vector3(2f * xr + rail, railY + rail / 2f - TopY, 0.008f));
            foreach (float side in new[] { -1f, 1f })
            {
                b.Box(L(side * xr, railY, (z0 + 0.020f + zb) / 2f), new Vector3(rail, rail, zb - z0 - 0.020f));
                b.Box(L(side * xr, (TopY + railY) / 2f, z0 + 0.020f), new Vector3(rail, railY - TopY, rail), RefinedEspressoMesh.Faces.All & ~RefinedEspressoMesh.Faces.NegY);
            }
        }

        // ---- 滴水盤 ----

        /// <summary>三角形孔的打孔板（頂面剛好在 <see cref="BaristaLayout.TrayY"/>）、前緣的不鏽鋼飾條、兩側、底下的裙板。</summary>
        static void DripTray(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            const float top = BaristaLayout.TrayY, wall = 0.008f;
            float back = PanelZ;
            b.Use(m.Grate);
            b.Tiled(L(-TrayHalf + wall, top, wall), Vector3.right, Vector3.forward, Vector3.up, 2f * (TrayHalf - wall), back - wall, 0.098f, RefinedEspressoMaterials.TriangleCell);
            b.Use(m.Steel);
            b.Box(L(0f, (TrayBottom + TrayRim) / 2f, wall / 2f), new Vector3(2f * TrayHalf, TrayRim - TrayBottom, wall), RefinedEspressoMesh.Faces.All & ~RefinedEspressoMesh.Faces.PosZ);
            foreach (float side in new[] { -1f, 1f })
                b.Box(L(side * (TrayHalf - wall / 2f), (TrayBottom + TrayRim) / 2f, (wall + back) / 2f), new Vector3(wall, TrayRim - TrayBottom, back - wall),
                    RefinedEspressoMesh.Faces.PosX | RefinedEspressoMesh.Faces.NegX | RefinedEspressoMesh.Faces.PosY | RefinedEspressoMesh.Faces.NegY);
            // 飾條下面的裙板（往後退一點）
            b.Box(L(0f, (0.062f + TrayBottom) / 2f, 0.100f), new Vector3(2f * TrayHalf - 0.050f, TrayBottom - 0.062f, 0.160f), RefinedEspressoMesh.Faces.All & ~RefinedEspressoMesh.Faces.PosY);
        }

        // ---- 沖煮頭和拉霸的機構 ----

        /// <summary>沖煮頭：鍍鉻的卡榫環（底面剛好在 GroupSeatY，下面到滴水盤之間是空的）、黑色的把手座（兩側的耳朵）、鍍鉻的環。</summary>
        static void Group(RefinedEspressoMesh b, RefinedEspressoMaterials m, float gx)
        {
            const float seat = BaristaLayout.GroupSeatY;
            float gz = BaristaLayout.LevaGroupZ - Z0;
            b.Push(L(gx, 0f, gz));
            b.Use(m.Chrome);
            b.Lathe(new[] { V(0f, seat + 0.0055f), V(0.030f, seat + 0.0055f), V(0.030f, seat) }, 28);
            b.Lathe(new[] { V(0.030f, seat), V(0.047f, seat), V(0.0505f, seat + 0.004f), V(0.0505f, seat + 0.014f), V(0.046f, seat + 0.016f) }, 32);
            b.Use(m.Black);
            b.Lathe(new[] { V(0.046f, seat + 0.016f), V(0.0565f, seat + 0.018f), V(0.0575f, seat + 0.026f), V(0.0575f, seat + 0.056f), V(0.0545f, seat + 0.062f), V(0.046f, seat + 0.062f) }, 32);
            foreach (float side in new[] { -1f, 1f })
            {
                Vector2[] ear = { V(side * 0.054f, seat + 0.020f), V(side * 0.072f, seat + 0.030f), V(side * 0.074f, seat + 0.060f), V(side * 0.054f, seat + 0.062f) };
                b.Prism(ear, Vector3.right, Vector3.up, Vector3.forward, -0.022f, 0.022f);
            }
            b.Use(m.Chrome);
            b.Lathe(new[] { V(0.046f, seat + 0.062f), V(0.0535f, seat + 0.063f), V(0.0535f, seat + 0.071f), V(0.046f, seat + 0.073f) }, 32);
            b.Pop();
        }

        /// <summary>
        /// 拉霸的機構（不含拉霸）：沖煮頭上面一個透明＋黑色的方形外殼（看得到裡面的鍍鉻活塞桿）、往後接到正面的黑色外殼，
        /// 頂上一個側立的鍍鉻圓鼓（兩面是透明的圓盤），中心就是拉霸的軸心。
        /// </summary>
        static void Mechanism(RefinedEspressoMesh b, RefinedEspressoMaterials m, float gx)
        {
            const float seat = BaristaLayout.GroupSeatY;
            float gz = BaristaLayout.LevaGroupZ - Z0;
            float py = BaristaLayout.LeverPivotY, pz = BaristaLayout.LeverPivotZ - Z0;
            const float lowTop = 0.428f, upTop = 0.490f;
            // 下面的透明外殼：四根黑色的角柱、透明的三面，裡面一根鍍鉻的活塞桿
            b.Use(m.Black);
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    b.Box(L(gx + sx * 0.039f, (seat + 0.073f + lowTop) / 2f, gz + 0.005f + sz * 0.036f), new Vector3(0.008f, lowTop - seat - 0.073f, 0.008f));
            b.Use(m.Hopper);
            b.Box(L(gx, (seat + 0.073f + lowTop) / 2f, gz + 0.005f), new Vector3(0.078f, lowTop - seat - 0.073f, 0.072f),
                RefinedEspressoMesh.Faces.NegZ | RefinedEspressoMesh.Faces.PosX | RefinedEspressoMesh.Faces.NegX);
            b.Use(m.Black);
            b.Box(L(gx, (seat + 0.073f + lowTop) / 2f, gz + 0.041f), new Vector3(0.078f, lowTop - seat - 0.073f, 0.002f), RefinedEspressoMesh.Faces.NegZ);
            b.Use(m.Chrome);
            b.Push(L(gx, seat + 0.073f, gz + 0.005f));
            b.Lathe(new[] { V(0.012f, 0f), V(0.012f, lowTop - seat - 0.073f) }, 14);
            b.Lathe(new[] { V(0.024f, 0.012f), V(0.024f, 0.020f), V(0.012f, 0.022f) }, 16);
            b.Pop();
            // 上面的黑色外殼：從沖煮頭的上方往後接到機身正面，前面一片透明的窗
            b.Use(m.Black);
            // 正面看是上寬下窄的梯形（像一個黑框的小電視），前面一片透明的窗
            float cx = Xc + gx;
            Vector2[] housing = { V(cx - 0.040f, lowTop - 0.010f), V(cx + 0.040f, lowTop - 0.010f), V(cx + 0.060f, upTop - 0.006f), V(cx + 0.054f, upTop), V(cx - 0.054f, upTop), V(cx - 0.060f, upTop - 0.006f) };
            b.Prism(housing, Vector3.right, Vector3.up, Vector3.forward, Z0 + HousingFront, Z0 + PanelZ);
            b.Use(m.Hopper);
            Vector2[] window = { V(cx - 0.032f, lowTop - 0.002f), V(cx + 0.032f, lowTop - 0.002f), V(cx + 0.049f, upTop - 0.010f), V(cx - 0.049f, upTop - 0.010f) };
            b.Face(window, Vector3.right, Vector3.up, Vector3.forward, Z0 + HousingFront - 0.0015f, Vector3.back);
            // 側立的鍍鉻圓鼓（軸沿 X）：外圈鍍鉻、兩面透明的圓盤，中心是拉霸的軸心
            b.Use(m.Chrome);
            b.Push(L(gx, py, pz), Quaternion.FromToRotation(Vector3.up, Vector3.right));
            b.Lathe(new[]
            {
                V(0.045f, -0.028f), V(0.054f, -0.028f), V(0.058f, -0.022f), V(0.059f, -0.010f), V(0.059f, 0.010f), V(0.058f, 0.022f), V(0.054f, 0.028f), V(0.045f, 0.028f),
            }, 36);
            b.Use(m.Hopper);
            b.Lathe(new[] { V(0f, 0.026f), V(0.0455f, 0.026f) }, 36);
            b.Lathe(new[] { V(0.0455f, -0.026f), V(0f, -0.026f) }, 36);
            b.Use(m.Chrome);
            b.Lathe(new[] { V(0.016f, -0.024f), V(0.016f, 0.024f) }, 16);
            // 圓鼓裡面的一個小輪轂（隔著透明的圓盤看得到）
            b.Lathe(new[] { V(0.024f, -0.010f), V(0.024f, 0.010f), V(0.016f, 0.012f) }, 20);
            b.Lathe(new[] { V(0.016f, -0.012f), V(0.024f, -0.010f) }, 20);
            b.Pop();
            // 外殼後面一支橫躺的鋁色圓筒（彈簧筒），尾端一個暗的圓孔
            b.Use(m.Steel);
            b.Push(L(gx, 0.442f, PanelZ - 0.010f), Quaternion.FromToRotation(Vector3.up, Vector3.forward));
            b.Lathe(new[] { V(0.038f, 0f), V(0.038f, 0.112f), V(0.035f, 0.119f), V(0.018f, 0.121f) }, 28);
            b.Use(m.Screen);
            b.Lathe(new[] { V(0.018f, 0.121f), V(0f, 0.121f) }, 16);
            b.Pop();
        }

        /// <summary>正面每個沖煮頭左邊的方形小螢幕（數字是功能零件畫的）和一顆鍍鉻的小旋鈕。</summary>
        static void PanelControls(RefinedEspressoMesh b, RefinedEspressoMaterials m, float gx)
        {
            float cx = Xc + gx - BaristaLayout.LevaDisplayOffsetX;
            float cy = BaristaLayout.LevaDisplayY + RefinedEspressoParts.GroupDigitHeight + BaristaLayout.GroupDisplayLineGap / 2f;
            RefinedEspressoParts.Screen(b, m, V(cx, cy), V(0.060f, 0.058f), BaristaLayout.LevaBodyFrontZ - 0.0019f, BaristaLayout.LevaBodyFrontZ + 0.001f);
            b.Use(m.Chrome);
            b.Push(L(gx - 0.078f, cy, PanelZ), Quaternion.FromToRotation(Vector3.up, Vector3.back));
            b.Lathe(new[] { V(0.011f, 0f), V(0.011f, 0.004f), V(0.008f, 0.006f), V(0.008f, 0.016f), V(0.006f, 0.019f), V(0f, 0.019f) }, 16);
            b.Pop();
        }

        // ---- 蒸氣、熱水、開關 ----

        /// <summary>頂面兩端的蒸氣撥桿：黑色的橫向圓柱握把，用一支鍍鉻的支架立在頂面上（只是外觀）。</summary>
        static void SteamLever(RefinedEspressoMesh b, RefinedEspressoMaterials m, float side)
        {
            const float y = 0.452f, z = 0.236f;
            float inner = side * 0.292f, outer = side * 0.385f;
            b.Use(m.Black);
            b.Push(L((inner + outer) / 2f, y, z), Quaternion.FromToRotation(Vector3.up, Vector3.right));
            float half = Mathf.Abs(outer - inner) / 2f;
            b.Lathe(new[] { V(0f, -half), V(0.0135f, -half), V(0.0160f, -half + 0.004f), V(0.0160f, half - 0.004f), V(0.0135f, half), V(0f, half) }, 18);
            b.Pop();
            b.Use(m.Chrome);
            float bx = inner - side * 0.004f;
            b.Tube(new[] { L(bx, TopY, z + 0.012f), L(bx, y - 0.010f, z + 0.004f), L(inner + side * 0.008f, y, z) }, 0.0045f, 10, false, false);
        }

        /// <summary>蒸氣管：從正面兩側的球形接頭往前伸、往下彎，管口在滴水盤上方。</summary>
        static void SteamWand(RefinedEspressoMesh b, RefinedEspressoMaterials m, float side)
        {
            float x = side * 0.345f;
            b.Use(m.Chrome);
            b.Sphere(L(x, 0.305f, PanelZ - 0.006f), 0.013f, 16, 8);
            // 吧台第二輪 B 段：管口抬高到和 Strada 一樣（BaristaLayout.SteamTipY；照片量的管口離滴水盤只有 1 公分多，奶缸放不進去）
            Vector3[] corners = { L(x, 0.305f, PanelZ - 0.004f), L(side * 0.360f, 0.305f, 0.145f), L(side * BaristaLayout.LevaWandOffsetX, BaristaLayout.SteamTipY + 0.028f, BaristaLayout.LevaWandTipZ - Z0) };
            b.Tube(RefinedEspressoMesh.Rounded(corners, 0.030f, 7), 0.0058f, 12, false, false);
            Vector3 tip = corners[2];
            b.Push(tip, Quaternion.FromToRotation(Vector3.up, Vector3.down));
            b.Lathe(new[] { V(0.0058f, -0.002f), V(0.0070f, 0.004f), V(0.0070f, 0.022f), V(0.0058f, 0.027f), V(0f, 0.028f) }, 12);
            b.Pop();
        }

        /// <summary>右邊一支短的熱水出水管（尾端是圓頭）和它旁邊的閥門旋鈕。</summary>
        static void HotWater(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            const float x = 0.278f;
            b.Use(m.Chrome);
            b.Tube(RefinedEspressoMesh.Rounded(new[] { L(x, 0.318f, PanelZ + 0.004f), L(x, 0.318f, PanelZ - 0.035f), L(x, 0.270f, PanelZ - 0.040f) }, 0.016f, 6), 0.0045f, 10, false, false);
            b.Push(L(x, 0.270f, PanelZ - 0.040f), Quaternion.FromToRotation(Vector3.up, Vector3.down));
            b.Lathe(new[] { V(0.0045f, -0.002f), V(0.0105f, 0.004f), V(0.0110f, 0.008f), V(0.0110f, 0.020f), V(0.0095f, 0.026f), V(0.0050f, 0.029f), V(0f, 0.030f) }, 16);
            b.Pop();
            b.Push(L(0.218f, 0.305f, PanelZ), Quaternion.FromToRotation(Vector3.up, Vector3.back));
            b.Lathe(new[] { V(0.014f, 0f), V(0.014f, 0.004f), V(0.010f, 0.008f), V(0.010f, 0.020f), V(0.007f, 0.024f), V(0f, 0.024f) }, 16);
            b.Pop();
        }

        /// <summary>正面左下：方形的不鏽鋼底板上一個黑色的旋轉開關（上面的數字不做）。</summary>
        static void RotarySwitch(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            Vector3 at = L(-0.316f, 0.212f, PanelZ);
            b.Use(m.Steel);
            b.Box(at + new Vector3(0f, 0f, -0.002f), new Vector3(0.056f, 0.056f, 0.004f), RefinedEspressoMesh.Faces.All & ~RefinedEspressoMesh.Faces.PosZ);
            b.Use(m.Black);
            b.Push(at + new Vector3(0f, 0f, -0.004f), Quaternion.FromToRotation(Vector3.up, Vector3.back));
            b.Lathe(new[] { V(0.017f, 0f), V(0.017f, 0.006f), V(0.012f, 0.009f), V(0f, 0.009f) }, 20);
            b.Box(new Vector3(0f, 0.016f, 0f), new Vector3(0.008f, 0.014f, 0.030f));
            b.Pop();
        }

        // ---- 拉霸 ----

        /// <summary>扁平的鍍鉻條：從 from 到 to，寬 1.2 公分（在拉霸面上）、厚 6 公釐（沿 depth）。</summary>
        static void Bar(RefinedEspressoMesh b, Vector3 from, Vector3 to, Vector3 depth)
        {
            Vector3 along = to - from;
            b.Box((from + to) / 2f, new Vector3(0.012f, 0.006f, along.magnitude), Quaternion.LookRotation(along, depth));
        }

        /// <summary>
        /// 拉霸（會動的零件）：原點在軸心（圓鼓的中心），角度 0 時握把在 <see cref="BaristaLayout.LeverHandleAtZero"/>（往上、往後仰）。
        /// 圓鼓頂上的鍍鉻叉座、兩支 V 形張開的鍍鉻扁桿（中間兩根橫撐）、頂端一支黑色的橫向圓柱握把（幾道凹槽；自成一個 Renderer：
        /// <see cref="RefinedEspressoVisuals.GripName"/>，中心剛好在握點）。
        /// </summary>
        public static void Lever(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            Vector3 handle = BaristaLayout.LeverHandleAtZero;
            Vector3 up = handle.normalized;
            float length = handle.magnitude;
            Quaternion alongX = Quaternion.FromToRotation(Vector3.up, Vector3.right);
            Vector3 depth = Vector3.Cross(Vector3.right, up).normalized;
            b.Use(m.Chrome);
            // 軸（藏在圓鼓裡）和圓鼓頂上的叉座
            b.Push(Vector3.zero, alongX);
            b.Lathe(new[] { V(0f, -0.024f), V(0.0135f, -0.024f), V(0.0135f, 0.024f), V(0f, 0.024f) }, 16);
            b.Pop();
            b.Box(up * 0.070f, new Vector3(0.044f, 0.030f, 0.024f), Quaternion.LookRotation(depth, up));
            foreach (float side in new[] { -1f, 1f })
            {
                // V 形張開的扁桿：從叉座往上張開到握把的兩端
                Vector3 start = new Vector3(side * 0.016f, 0f, 0f) + up * 0.080f;
                Vector3 end = new Vector3(side * 0.054f, 0f, 0f) + up * (length - 0.006f);
                Bar(b, start, end, depth);
                // 握把兩端的鍍鉻端蓋
                b.Push(handle + new Vector3(side * 0.063f, 0f, 0f), alongX);
                b.Lathe(new[] { V(0f, -0.005f), V(0.0175f, -0.005f), V(0.0190f, -0.002f), V(0.0190f, 0.002f), V(0.0175f, 0.005f), V(0f, 0.005f) }, 18);
                b.Pop();
            }
            // 兩根橫撐
            foreach (float at in new[] { 0.12f, 0.20f })
            {
                float spread = 0.016f + (0.054f - 0.016f) * (at - 0.080f) / (length - 0.086f);
                b.Tube(new[] { new Vector3(-spread, 0f, 0f) + up * at, new Vector3(spread, 0f, 0f) + up * at }, 0.0035f, 8, false, false);
            }
            // 黑色的圓柱握把（幾道凹槽）
            b.Use(m.Black, RefinedEspressoVisuals.GripName);
            b.Push(handle, alongX);
            const float r = 0.0185f, g = 0.0160f;
            b.Lathe(new[]
            {
                V(0f, -0.058f), V(r - 0.002f, -0.058f), V(r, -0.056f), V(r, -0.026f), V(g, -0.024f), V(g, -0.020f), V(r, -0.018f), V(r, -0.004f), V(g, -0.002f),
                V(g, 0.002f), V(r, 0.004f), V(r, 0.018f), V(g, 0.020f), V(g, 0.024f), V(r, 0.026f), V(r, 0.056f), V(r - 0.002f, 0.058f), V(0f, 0.058f),
            }, 20, 50f);
            b.Pop();
        }
    }
}
