using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// La Marzocco Strada X（2 沖煮頭、撥桿控制；83 × 69 × 50 公分，霧面深灰）的精修外觀。第二輪照使用者給的四張照片
    /// （正面、左右側面、背面）推回鏡頭、量過比例重做（比例表：tools-bar3/ratios-strada-x.md）：
    /// <list type="bullet">
    /// <item>兩側的側框：側面看是一片「水滴形」的霧面深灰框，裡面嵌一片淡藍灰的半透明玻璃（後面一片暗的底，不做內部零件），四個鍍鉻的小螺絲；
    /// 框的下緣分成「人」字形的兩支腳——前面一支短的、後面一支往後斜的長腳，中間拱起來，整台被架高。</item>
    /// <item>機身：正面是一片平板（中間一條細縫、下緣一條不鏽鋼），頂上是長條孔的溫杯格柵，往後是一大片圓弧（背面看是橫躺的筒形）。</item>
    /// <item>滴水盤從正面的下緣往前伸出去、懸空：長條孔的格柵、兩個沖煮頭正下方各一塊方形的小平台、前緣一條亮面的飾條、盤底下兩個不鏽鋼的小排水盒。</item>
    /// <item>兩個沖煮頭：大的圓形灰色蓋子（下寬上窄的兩層、頂面一塊圓形的暗色面板）、鍍鉻的環、黑色的把手座；撥桿是右側的鍍鉻翼片（另一個零件）。</item>
    /// <item>頂面左右兩角各一片鍍鉻的翼形蒸氣撥片和一支往上拱、再垂到滴水盤上方的蒸氣管；右邊一支短的熱水出水管（圓頭）；
    /// 正面左下一個小圓錶、左右兩側各一顆黑色的小旋鈕；溫杯區一圈架高的深灰色方管欄杆，後緣中間凹下去夾一塊黑色的小面板。</item>
    /// </list>
    /// 沒有任何文字、商標、徽章（滴水盤飾條上的字、背面的字、紅色的標誌都不做）。安裝點全部照 <see cref="BaristaLayout"/>。
    /// 下面的尺寸寫在「機器自己的座標」：x 從兩片側框的正中間算、z 從滴水盤的前緣往後算（吧台座標 = 這個 + <see cref="Xc"/>、<see cref="Z0"/>）。
    /// </summary>
    internal static class RefinedEspressoStrada
    {
        const float Xc = BaristaLayout.StradaCenterX;
        const float Z0 = BaristaLayout.StradaTrayFrontZ;
        /// <summary>側框外側面、內側面離中線多遠（框厚 3 公分）。</summary>
        const float FrameOut = BaristaLayout.StradaFrameWidth / 2f;
        const float FrameIn = FrameOut - 0.030f;
        /// <summary>玻璃比框的外側面凹進去多少。</summary>
        const float GlassRecess = 0.006f;
        const float PanelZ = BaristaLayout.StradaBodyFrontZ - Z0;
        const float BottomY = BaristaLayout.StradaBodyBottomY;
        const float TopY = BaristaLayout.StradaCupWarmerY - 0.005f;
        /// <summary>溫杯區的淺盤底下、機身的頂（照片：機身的頂比溫杯區低，溫杯區是架高的淺盤）。</summary>
        const float ShellTopY = 0.398f;
        const float TrayHalf = 0.376f;
        const float TrayBottom = 0.120f;
        /// <summary>滴水盤的盤底：前緣的飾條下面往後斜下去（側面的照片看是楔形）。</summary>
        const float PanBottomFront = 0.104f;
        const float PanBottomBack = 0.090f;
        const float TrayRim = BaristaLayout.TrayY + 0.005f;

        static Vector2 V(float u, float v) => new Vector2(u, v);
        static Vector3 L(float x, float y, float z) => new Vector3(Xc + x, y, Z0 + z);

        /// <summary>側框的外輪廓（z, y；照右側照片推回來的，從前上角順時針：上緣往後 → 後面的鼓起 → 後腳 → 底下的拱 → 前腳 → 前緣往上）。</summary>
        static readonly Vector2[] Outer =
        {
            V(0.278f, 0.430f), V(0.350f, 0.415f), V(0.452f, 0.390f), V(0.554f, 0.348f), V(0.623f, 0.310f), V(0.657f, 0.289f), V(0.676f, 0.268f),
            V(0.687f, 0.245f), V(0.691f, 0.221f), V(0.689f, 0.196f), V(0.680f, 0.172f), V(0.667f, 0.155f), V(0.650f, 0.140f), V(0.628f, 0.128f),
            V(0.624f, 0.112f), V(0.637f, 0.083f), V(0.652f, 0.054f), V(0.664f, 0.025f), V(0.668f, 0.008f), V(0.664f, 0.000f), V(0.606f, 0.000f),
            V(0.596f, 0.010f), V(0.567f, 0.033f), V(0.525f, 0.060f), V(0.483f, 0.081f), V(0.469f, 0.086f), V(0.455f, 0.081f), V(0.413f, 0.064f),
            V(0.371f, 0.045f), V(0.329f, 0.022f), V(0.300f, 0.006f), V(0.290f, 0.000f), V(0.229f, 0.000f), V(0.222f, 0.012f), V(0.212f, 0.047f),
            V(0.204f, 0.077f), V(0.196f, 0.121f), V(0.189f, 0.160f), V(0.179f, 0.195f), V(0.175f, 0.215f), V(0.177f, 0.236f), V(0.189f, 0.279f),
            V(0.207f, 0.318f), V(0.238f, 0.367f), V(0.262f, 0.405f),
        };

        /// <summary>玻璃（框裡的洞）的輪廓（z, y），同樣從前上角順時針。</summary>
        static readonly Vector2[] Glass =
        {
            V(0.300f, 0.383f), V(0.358f, 0.373f), V(0.412f, 0.359f), V(0.466f, 0.341f), V(0.521f, 0.318f), V(0.576f, 0.291f), V(0.613f, 0.270f),
            V(0.636f, 0.253f), V(0.650f, 0.235f), V(0.655f, 0.213f), V(0.649f, 0.192f), V(0.634f, 0.174f), V(0.612f, 0.163f), V(0.565f, 0.152f),
            V(0.510f, 0.138f), V(0.455f, 0.120f), V(0.399f, 0.106f), V(0.344f, 0.100f), V(0.288f, 0.103f), V(0.255f, 0.110f), V(0.236f, 0.126f),
            V(0.226f, 0.160f), V(0.222f, 0.215f), V(0.226f, 0.262f), V(0.236f, 0.292f), V(0.262f, 0.336f), V(0.285f, 0.371f),
        };

        public static void Body(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            SideFrames(b, m);
            Shell(b, m);
            CupWarmer(b, m);
            Rail(b, m);
            DripTray(b, m);
            for (int i = 0; i < BaristaLayout.StradaGroupX.Length; i++)
            {
                float gx = BaristaLayout.StradaGroupX[i] - Xc;
                Group(b, m, gx);
                DisplayScreen(b, m, BaristaLayout.StradaGroupX[i]);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                SteamWand(b, m, side);
                // 翼形的蒸氣撥片會轉（吧台第二輪 B 段）：拿出來自己一個零件（RefinedMilkParts.StradaWing），不併在機身裡
                Knob(b, m, side);
            }
            HotWater(b, m);
            RefinedEspressoParts.Gauge(b, m, L(-0.333f, 0.249f, PanelZ), 0.019f, darkFace: true);
        }

        // ---- 側框 ----

        static List<Vector2> ToBar(IList<Vector2> profile)
        {
            var list = new List<Vector2>(profile.Count);
            foreach (Vector2 p in profile) list.Add(new Vector2(Z0 + p.x, p.y));
            return list;
        }

        /// <summary>兩側的側框（霧面深灰）、框裡的半透明玻璃和後面的底、玻璃四角的螺絲。輪廓在（z, y）平面上，框沿 X 擠出厚度。</summary>
        static void SideFrames(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            List<Vector2> outer = ToBar(Outer), glass = ToBar(Glass);
            // 切成上下兩塊的水平線：穿過玻璃最前面的地方和後面的尖端（兩條輪廓都剛好被切到兩次）
            const float cut = 0.205f;
            foreach (float side in new[] { -1f, 1f })
            {
                float xo = Xc + side * FrameOut, xi = Xc + side * FrameIn, xg = Xc + side * (FrameOut - GlassRecess);
                Vector3 outward = side * Vector3.right;
                b.Use(m.Grey);
                b.RingFace(outer, glass, cut, Vector3.forward, Vector3.up, Vector3.right, xo, outward);
                b.RingFace(outer, glass, cut, Vector3.forward, Vector3.up, Vector3.right, xi, -outward);
                b.Walls(outer, Vector3.forward, Vector3.up, Vector3.right, Mathf.Min(xo, xi), Mathf.Max(xo, xi), true);
                // 玻璃的洞的內緣一路接到後面的底（斜著看玻璃的邊時才不會看穿）
                float xb = xi + side * 0.004f;
                b.Walls(glass, Vector3.forward, Vector3.up, Vector3.right, Mathf.Min(xo, xb), Mathf.Max(xo, xb), false);
                // 玻璃後面的底（不鏽鋼，看起來是機器的內部；隔著淡藍灰的玻璃看）
                b.Use(m.Steel);
                b.Face(glass, Vector3.forward, Vector3.up, Vector3.right, xb, outward);
                b.Use(m.Glass);
                b.Face(glass, Vector3.forward, Vector3.up, Vector3.right, xg, outward);
                // 玻璃四角的鍍鉻小螺絲
                b.Use(m.Chrome);
                foreach (Vector2 p in new[] { V(0.296f, 0.360f), V(0.252f, 0.141f), V(0.624f, 0.214f), V(0.520f, 0.152f) })
                {
                    b.Push(new Vector3(xg, p.y, Z0 + p.x), Quaternion.FromToRotation(Vector3.up, outward));
                    b.Lathe(new[] { V(0.0055f, 0f), V(0.0055f, 0.0035f), V(0.0040f, 0.0060f), V(0f, 0.0068f) }, 10);
                    b.Pop();
                }
            }
        }

        // ---- 機身 ----

        /// <summary>兩片側框之間的外殼：正面的平板（中間一條細縫、下緣一條不鏽鋼）、頂面、往後彎下去的一大片圓弧、底板。</summary>
        static void Shell(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            float x0 = Xc - FrameIn, x1 = Xc + FrameIn, w = x1 - x0;
            b.Use(m.Grey);
            // 正面的平板（下緣在機身底，滴水盤從 0.12–0.15 接在它前面）
            b.Box(new Vector3(Xc, (BottomY + TopY) / 2f, Z0 + PanelZ + 0.005f), new Vector3(w, TopY - BottomY, 0.010f), RefinedEspressoMesh.Faces.NegZ);
            // 頂面＋往後彎下去的圓弧（側面的輪廓；背面看是橫躺的筒形），最後接到底板；兩端補上側面（側框上緣以上看得到）
            Vector2[] back =
            {
                V(Z0 + PanelZ, TopY), V(Z0 + 0.292f, TopY), V(Z0 + 0.318f, ShellTopY), V(Z0 + 0.540f, ShellTopY), V(Z0 + 0.592f, 0.392f), V(Z0 + 0.632f, 0.373f),
                V(Z0 + 0.660f, 0.346f), V(Z0 + 0.679f, 0.310f), V(Z0 + 0.689f, 0.265f), V(Z0 + 0.691f, 0.220f), V(Z0 + 0.687f, 0.172f), V(Z0 + 0.676f, 0.132f),
                V(Z0 + 0.660f, 0.106f), V(Z0 + 0.640f, BottomY), V(Z0 + PanelZ, BottomY),
            };
            b.SheetLeft(back, Vector3.forward, Vector3.up, Vector3.right, x0, x1);
            foreach (float side in new[] { -1f, 1f })
                b.Face(back, Vector3.forward, Vector3.up, Vector3.right, Xc + side * FrameIn, side * Vector3.right);
            // 正面的細縫（一條黑線）和下緣的不鏽鋼
            b.Use(m.Black);
            b.Box(new Vector3(Xc, 0.287f, Z0 + PanelZ - 0.0005f), new Vector3(w, 0.0028f, 0.001f), RefinedEspressoMesh.Faces.NegZ);
            b.Use(m.Chrome);
            b.Box(new Vector3(Xc, (TrayRim + 0.183f) / 2f, Z0 + PanelZ - 0.002f), new Vector3(w, 0.183f - TrayRim, 0.004f),
                RefinedEspressoMesh.Faces.NegZ | RefinedEspressoMesh.Faces.PosY);
            b.Use(m.Steel);
            // 正面上緣的不鏽鋼邊（溫杯區的前緣）
            b.Box(new Vector3(Xc, TopY - 0.004f, Z0 + PanelZ - 0.002f), new Vector3(w, 0.010f, 0.004f), RefinedEspressoMesh.Faces.NegZ | RefinedEspressoMesh.Faces.NegY);
        }

        /// <summary>溫杯區：長條孔的格柵（頂面剛好在 <see cref="BaristaLayout.StradaCupWarmerY"/>，杯子放在這裡）和一圈不鏽鋼的邊。</summary>
        static void CupWarmer(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            const float half = 0.352f, z0 = 0.300f, z1 = 0.590f, y = BaristaLayout.StradaCupWarmerY;
            b.Use(m.Grate);
            b.Tiled(L(-half, y, z0), Vector3.right, Vector3.forward, Vector3.up, 2f * half, z1 - z0, 0.0880f, RefinedEspressoMaterials.SlotCell);
            b.Use(m.Steel);
            // 淺盤的四邊（頂和格柵齊平，往下到機身的頂）：側面、背面看是一圈亮的不鏽鋼邊
            const float rim = 0.008f, bottom = ShellTopY;
            b.Box(L(0f, (bottom + y) / 2f, z0 - rim / 2f), new Vector3(2f * half + 2f * rim, y - bottom, rim), RefinedEspressoMesh.Faces.All & ~RefinedEspressoMesh.Faces.NegY & ~RefinedEspressoMesh.Faces.PosZ);
            b.Box(L(0f, (bottom + y) / 2f, z1 + rim / 2f), new Vector3(2f * half + 2f * rim, y - bottom, rim), RefinedEspressoMesh.Faces.All & ~RefinedEspressoMesh.Faces.NegY & ~RefinedEspressoMesh.Faces.NegZ);
            foreach (float side in new[] { -1f, 1f })
                b.Box(L(side * (half + rim / 2f), (bottom + y) / 2f, (z0 + z1) / 2f), new Vector3(rim, y - bottom, z1 - z0),
                    side > 0f ? RefinedEspressoMesh.Faces.PosX | RefinedEspressoMesh.Faces.PosY : RefinedEspressoMesh.Faces.NegX | RefinedEspressoMesh.Faces.PosY);
        }

        /// <summary>
        /// 溫杯區的欄杆：深灰色的方管，兩側和後面一圈（前面開口），前端往下接到頂面；後面那一段中間凹下去，夾一塊黑色的小面板，
        /// 下面兩支斜的短柱撐到機身的圓弧上。
        /// </summary>
        static void Rail(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            const float t = 0.015f, y = 0.452f, xr = 0.378f, zf = 0.345f, zb = 0.635f;
            b.Use(m.Grey);
            foreach (float side in new[] { -1f, 1f })
            {
                // 側邊、前端往下的短柱
                b.Box(L(side * xr, y, (zf + zb) / 2f), new Vector3(t, t, zb - zf + t));
                b.Box(L(side * xr, (0.408f + y) / 2f, zf), new Vector3(t, y - 0.408f, t), RefinedEspressoMesh.Faces.All & ~RefinedEspressoMesh.Faces.PosY);
                // 後橫桿：外側一段、往中間斜下去的一段
                b.Box(L(side * (xr + 0.110f) / 2f, y, zb), new Vector3(xr - 0.110f, t, t));
                Bar(b, L(side * 0.110f, y, zb), L(side * 0.074f, 0.404f, zb), t);
                // 撐住後橫桿的斜柱
                Bar(b, L(side * 0.214f, y - t / 2f, zb - 0.002f), L(side * 0.236f, 0.402f, zb - 0.020f), 0.010f);
            }
            b.Box(L(0f, 0.404f, zb), new Vector3(0.148f, t, t));
            // 凹下去那一段夾的黑色小面板（梯形）
            b.Use(m.Black);
            Vector2[] panel = { V(Xc - 0.105f, y - 0.002f), V(Xc + 0.105f, y - 0.002f), V(Xc + 0.072f, 0.410f), V(Xc - 0.072f, 0.410f) };
            b.Prism(panel, Vector3.right, Vector3.up, Vector3.forward, Z0 + zb - 0.004f, Z0 + zb + 0.004f);
        }

        /// <summary>方管：從 from 到 to、斷面 size × size。</summary>
        static void Bar(RefinedEspressoMesh b, Vector3 from, Vector3 to, float size)
        {
            Vector3 along = to - from;
            b.Box((from + to) / 2f, new Vector3(size, size, along.magnitude + size), Quaternion.LookRotation(along, Vector3.right));
        }

        // ---- 滴水盤 ----

        /// <summary>
        /// 懸空的滴水盤：從正面的下緣往前伸到整台最前面；長條孔的格柵、兩個沖煮頭正下方各一塊方形的小平台（頂面剛好在 <see cref="BaristaLayout.TrayY"/>）、
        /// 前緣一條亮面的不鏽鋼飾條、盤底下兩個不鏽鋼的小排水盒。
        /// </summary>
        static void DripTray(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            const float top = BaristaLayout.TrayY, grille = top - 0.003f, front = 0f, wall = 0.008f;
            float back = PanelZ;
            b.Use(m.Grate);
            b.Tiled(L(-TrayHalf + wall, grille, front + wall), Vector3.right, Vector3.forward, Vector3.up, 2f * (TrayHalf - wall), back - front - wall, 0.125f,
                RefinedEspressoMaterials.SlotCell);
            // 兩塊放杯子的小平台（比格柵高 3 公釐，短的長條孔）
            foreach (float gx in BaristaLayout.StradaGroupX)
            {
                const float half = 0.056f;
                float cz = BaristaLayout.StradaGroupZ - Z0;
                b.Tiled(L(gx - Xc - half, top, cz - half), Vector3.right, Vector3.forward, Vector3.up, 2f * half, 2f * half, 0.056f, RefinedEspressoMaterials.ShortSlotCell);
                b.Use(m.Steel);
                b.Box(L(gx - Xc, top - 0.0015f, cz), new Vector3(2f * half, 0.003f, 2f * half),
                    RefinedEspressoMesh.Faces.PosX | RefinedEspressoMesh.Faces.NegX | RefinedEspressoMesh.Faces.PosZ | RefinedEspressoMesh.Faces.NegZ);
                b.Use(m.Grate);
            }
            b.Use(m.Chrome);
            // 前緣的飾條（亮面的不鏽鋼，整台最前面；上面的字不做）
            b.Box(L(0f, (TrayBottom + TrayRim) / 2f, front + wall / 2f), new Vector3(2f * TrayHalf, TrayRim - TrayBottom, wall), RefinedEspressoMesh.Faces.All & ~RefinedEspressoMesh.Faces.PosZ);
            // 盤身：側面看是楔形（前緣 3 公分高，盤底往後斜下去），左右兩面、盤底
            b.Use(m.Steel);
            Vector2[] pan = { V(Z0 + front + wall, TrayRim), V(Z0 + back, TrayRim), V(Z0 + back, PanBottomBack), V(Z0 + 0.065f, PanBottomFront), V(Z0 + front + wall, TrayBottom) };
            foreach (float side in new[] { -1f, 1f })
            {
                float xo = Xc + side * TrayHalf, xi = Xc + side * (TrayHalf - wall);
                b.Face(pan, Vector3.forward, Vector3.up, Vector3.right, xo, side * Vector3.right);
                b.Box(L(side * (TrayHalf - wall / 2f), TrayRim - 0.0015f, (front + wall + back) / 2f), new Vector3(wall, 0.003f, back - front - wall), RefinedEspressoMesh.Faces.PosY);
            }
            b.SheetLeft(new[] { V(Z0 + back, PanBottomBack), V(Z0 + 0.065f, PanBottomFront), V(Z0 + front + wall, TrayBottom) },
                Vector3.forward, Vector3.up, Vector3.right, Xc - TrayHalf, Xc + TrayHalf);
            // 盤底下的兩個排水盒
            foreach (float gx in BaristaLayout.StradaGroupX)
                b.Box(L(gx - Xc, (0.062f + PanBottomFront) / 2f, 0.100f), new Vector3(0.100f, PanBottomFront - 0.062f, 0.130f), RefinedEspressoMesh.Faces.All & ~RefinedEspressoMesh.Faces.PosY);
        }

        // ---- 沖煮頭 ----

        /// <summary>一個沖煮頭（不含撥桿）：黑色的把手座（底面剛好在 GroupSeatY，下面到滴水盤之間是空的）、鍍鉻的環、兩層的灰色蓋子、頂面的暗色面板、接到正面的頸。</summary>
        static void Group(RefinedEspressoMesh b, RefinedEspressoMaterials m, float gx)
        {
            const float seat = BaristaLayout.GroupSeatY;
            float gz = BaristaLayout.StradaGroupZ - Z0;
            b.Push(L(gx, 0f, gz));
            // 分水網（往上凹一點）和黑色的把手座
            b.Use(m.Chrome);
            b.Lathe(new[] { V(0f, seat + 0.0055f), V(0.030f, seat + 0.0055f), V(0.030f, seat) }, 28);
            b.Use(m.Chrome);
            b.Lathe(new[] { V(0.030f, seat), V(0.047f, seat), V(0.0485f, seat + 0.003f), V(0.0485f, seat + 0.010f), V(0.046f, seat + 0.012f) }, 28);
            b.Use(m.Black);
            // 卡榫環上面一圈黑的、兩側的黑色支架（上寬下窄）、後面的背板
            b.LatheArc(new[] { V(0.0525f, seat + 0.014f), V(0.0525f, seat + 0.058f), V(0.046f, seat + 0.058f), V(0.046f, seat + 0.014f) }, 16, 0f, 180f);
            foreach (float side in new[] { -1f, 1f })
            {
                Vector2[] bracket = { V(side * 0.050f, seat + 0.006f), V(side * 0.062f, seat + 0.012f), V(side * 0.068f, seat + 0.058f), V(side * 0.050f, seat + 0.058f) };
                b.Prism(bracket, Vector3.right, Vector3.up, Vector3.forward, -0.026f, 0.030f);
            }
            b.Box(new Vector3(0f, seat + 0.036f, 0.046f), new Vector3(0.080f, 0.044f, 0.020f), RefinedEspressoMesh.Faces.All & ~RefinedEspressoMesh.Faces.PosZ);
            // 鍍鉻的環
            b.Use(m.Chrome);
            b.Lathe(new[] { V(0.046f, seat + 0.058f), V(0.0565f, seat + 0.058f), V(0.0580f, seat + 0.064f), V(0.0580f, seat + 0.072f), V(0.0560f, seat + 0.075f), V(0.050f, seat + 0.075f) }, 32);
            // 灰色的蓋子：下面寬的一層（鐘形）、上面窄一點的一層，頂面一塊圓形的暗色面板
            b.Use(m.Grey);
            b.Lathe(new[]
            {
                V(0.050f, seat + 0.075f), V(0.0600f, seat + 0.076f), V(0.0598f, seat + 0.082f), V(0.0575f, seat + 0.100f), V(0.0540f, seat + 0.118f),
                V(0.0500f, seat + 0.128f), V(0.0450f, seat + 0.132f), V(0.0430f, seat + 0.136f), V(0.0428f, seat + 0.154f), V(0.0415f, seat + 0.1585f),
                V(0.0400f, seat + 0.1600f), V(0.0300f, seat + 0.1600f),
            }, 36);
            b.Use(m.Screen);
            b.Lathe(new[] { V(0.0300f, seat + 0.1600f), V(0.0285f, seat + 0.1605f), V(0f, seat + 0.1605f) }, 36);
            b.Pop();
            // 接到正面的頸：上面灰色的（蓋子後面）、下面鍍鉻的圓柱（側面看得到）
            b.Use(m.Grey);
            b.Box(L(gx, 0.392f, (gz + 0.040f + PanelZ) / 2f), new Vector3(0.060f, 0.050f, PanelZ - gz - 0.040f),
                RefinedEspressoMesh.Faces.PosX | RefinedEspressoMesh.Faces.NegX | RefinedEspressoMesh.Faces.PosY | RefinedEspressoMesh.Faces.NegY);
            b.Use(m.Chrome);
            b.Push(L(gx, 0.330f, gz + 0.030f), Quaternion.FromToRotation(Vector3.up, Vector3.forward));
            b.Lathe(new[] { V(0.034f, 0f), V(0.034f, PanelZ - gz - 0.030f) }, 20);
            b.Pop();
        }

        /// <summary>沖煮頭左邊的小螢幕（秒數在上、克數在下；數字是功能零件畫的）。</summary>
        static void DisplayScreen(RefinedEspressoMesh b, RefinedEspressoMaterials m, float groupX)
        {
            float cx = groupX - BaristaLayout.GroupDisplayOffsetX;
            float cy = BaristaLayout.GroupDisplayY + RefinedEspressoParts.GroupDigitHeight + BaristaLayout.GroupDisplayLineGap / 2f;
            RefinedEspressoParts.Screen(b, m, V(cx, cy), V(0.064f, 0.058f), BaristaLayout.StradaBodyFrontZ - 0.0019f, BaristaLayout.StradaBodyFrontZ + 0.001f);
        }

        // ---- 蒸氣管、翼片、旋鈕、熱水 ----

        /// <summary>蒸氣管：從頂面前角的閥座往上拱起，再往前、往下垂到滴水盤上方（管口比較粗、收圓）。</summary>
        static void SteamWand(RefinedEspressoMesh b, RefinedEspressoMaterials m, float side)
        {
            b.Use(m.Chrome);
            // 頂面上的閥座
            b.Push(L(side * 0.308f, TopY, 0.292f));
            b.Lathe(new[] { V(0.016f, 0f), V(0.016f, 0.012f), V(0.012f, 0.018f), V(0.008f, 0.022f), V(0f, 0.022f) }, 16);
            b.Pop();
            const float top = BaristaLayout.StradaHeight - 0.0055f;
            Vector3[] corners =
            {
                L(side * 0.308f, TopY + 0.015f, 0.292f), L(side * 0.308f, top, 0.292f), L(side * 0.309f, top, 0.168f),
                L(side * BaristaLayout.StradaWandOffsetX, BaristaLayout.SteamTipY + 0.036f, BaristaLayout.StradaWandTipZ - Z0),
            };
            List<Vector3> path = RefinedEspressoMesh.Rounded(corners, 0.034f, 7);
            b.Tube(path, 0.0055f, 12, false, false);
            // 管口：粗一點、尖端收圓
            Vector3 tip = corners[corners.Length - 1];
            b.Push(tip, Quaternion.FromToRotation(Vector3.up, Vector3.down));
            b.Lathe(new[] { V(0.0055f, -0.002f), V(0.0068f, 0.004f), V(0.0068f, 0.030f), V(0.0055f, 0.035f), V(0f, 0.036f) }, 12);
            b.Pop();
        }

        /// <summary>頂面左右兩角往外伸的鍍鉻翼形撥片（蒸氣的開關；只是外觀）。</summary>
        static void Wing(RefinedEspressoMesh b, RefinedEspressoMaterials m, float side)
        {
            b.Use(m.Chrome);
            Vector2[] plate = { V(0.318f, 0.298f), V(0.414f, 0.286f), V(0.414f, 0.262f), V(0.318f, 0.244f) };
            var outline = new List<Vector2>();
            foreach (Vector2 p in plate) outline.Add(new Vector2(Xc + side * p.x, Z0 + p.y));
            b.Prism(outline, Vector3.right, Vector3.forward, Vector3.up, 0.416f, 0.427f);
            // 根部的小軸座
            b.Push(L(side * 0.320f, TopY, 0.271f));
            b.Lathe(new[] { V(0.012f, 0f), V(0.012f, 0.004f), V(0.009f, 0.008f), V(0f, 0.008f) }, 14);
            b.Pop();
        }

        /// <summary>正面左右兩側的黑色小旋鈕（一支鍍鉻的短桿、黑色的圓角塊）。</summary>
        static void Knob(RefinedEspressoMesh b, RefinedEspressoMaterials m, float side)
        {
            float x = side * 0.350f;
            b.Use(m.Chrome);
            b.Tube(new[] { L(x, 0.404f, PanelZ + 0.002f), L(x, 0.404f, PanelZ - 0.016f), L(x, 0.398f, PanelZ - 0.020f) }, 0.0035f, 8, false, true);
            b.Use(m.Black);
            List<Vector2> knob = RefinedEspressoMesh.RoundedRect(V(Xc + x, 0.375f), V(0.010f, 0.022f), 0.007f, 3);
            b.Prism(knob, Vector3.right, Vector3.up, Vector3.forward, Z0 + PanelZ - 0.030f, Z0 + PanelZ - 0.008f);
        }

        /// <summary>右邊一支短的熱水出水管：從頂面前緣往前彎下來，尾端是圓頭。</summary>
        static void HotWater(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            const float x = 0.262f;
            b.Use(m.Chrome);
            b.Tube(RefinedEspressoMesh.Rounded(new[] { L(x, TopY - 0.004f, PanelZ + 0.010f), L(x, TopY + 0.006f, 0.176f), L(x, 0.300f, 0.172f) }, 0.018f, 6), 0.0045f, 10, false, false);
            b.Push(L(x, 0.300f, 0.172f), Quaternion.FromToRotation(Vector3.up, Vector3.down));
            b.Lathe(new[] { V(0.0045f, -0.002f), V(0.0115f, 0.004f), V(0.0120f, 0.008f), V(0.0120f, 0.022f), V(0.0100f, 0.028f), V(0.0055f, 0.031f), V(0f, 0.032f) }, 16);
            b.Pop();
        }

        // ---- 撥桿 ----

        /// <summary>
        /// 撥桿（會動的零件）：原點在軸心（沖煮頭蓋子頂面的中心），角度 0 時握的地方在 <see cref="BaristaLayout.PaddleHandleAtZero"/>（蓋子的右側）。
        /// 頂上一個鍍鉻的小輪轂、一條往右伸出去再往下彎的鍍鉻扁條，接到垂在蓋子右側的翼片（握的地方，自成一個 Renderer：
        /// <see cref="RefinedEspressoVisuals.GripName"/>，外框的中心剛好在握點）。
        /// </summary>
        public static void Paddle(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            b.Use(m.Chrome);
            b.Lathe(new[] { V(0f, -0.003f), V(0.019f, -0.003f), V(0.019f, 0.003f), V(0.016f, 0.0055f), V(0f, 0.0055f) }, 24);
            // 扁條：從輪轂往翼片的方向伸出去，再往下彎到翼片的上緣（寬 2.2 公分、厚 5 公釐）
            b.Push(Vector3.zero, Quaternion.Euler(0f, BladeMid, 0f));
            Vector2[] strip =
            {
                V(0.012f, -0.0025f), V(0.044f, -0.0025f), V(BladeInner + 0.001f, BladeTop + 0.004f), V(BladeOuter - 0.001f, BladeTop + 0.004f),
                V(0.050f, 0.0035f), V(0.012f, 0.0035f),
            };
            b.Prism(strip, Vector3.right, Vector3.up, Vector3.forward, -0.011f, 0.011f);
            b.Pop();
            // 翼片（握的地方）：貼著蓋子右前方的一段彎的鍍鉻板，外框的中心剛好在握點
            b.Use(m.Chrome, RefinedEspressoVisuals.GripName);
            b.LatheArc(new[] { V(BladeOuter, BladeBottom), V(BladeOuter, BladeTop), V(BladeInner, BladeTop), V(BladeInner, BladeBottom) }, 10, BladeFrom, BladeTo);
        }

        /// <summary>撥桿翼片：內外半徑、上下緣（相對於軸心）、從幾度到幾度（0 度是 +X，往 −Z（操作者那邊）是負的）。</summary>
        const float BladeInner = 0.0690f, BladeOuter = 0.0745f, BladeTop = -0.045f, BladeBottom = -0.112f, BladeFrom = -42f, BladeTo = 6f;
        /// <summary>翼片中間的方向（扁條往這個方向伸；Unity 繞 +Y 轉正的角度是從 +X 轉向 −Z）。</summary>
        const float BladeMid = -(BladeFrom + BladeTo) / 2f;

        /// <summary>翼片的外框中心（＝ <see cref="BaristaLayout.PaddleHandleAtZero"/>，測試會比）。</summary>
        internal static Vector3 BladeCentre()
        {
            float a0 = BladeFrom * Mathf.Deg2Rad, a1 = BladeTo * Mathf.Deg2Rad;
            float minX = BladeInner * Mathf.Min(Mathf.Cos(a0), Mathf.Cos(a1)), maxX = BladeOuter;
            float minZ = BladeOuter * Mathf.Sin(a0), maxZ = BladeOuter * Mathf.Sin(a1);
            return new Vector3((minX + maxX) / 2f, (BladeTop + BladeBottom) / 2f, (minZ + maxZ) / 2f);
        }
    }
}
