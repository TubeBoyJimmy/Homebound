using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// Mahlkönig E80S GbW（定量磨豆機；24 × 34 × 63 公分）的精修外觀（第二輪，2026-12-09：照使用者給的照片量過比例；
    /// 量法和比例表見 tools-bar2 的 ratios-e80s.md）。座標是吧台座標（見 <see cref="BaristaLayout"/>）。
    /// <list type="bullet">
    /// <item>機身：直立的圓筒（半徑 11.5 公分）、正面切平，霧面黑；頂上 2.6 公分是一圈亮面的銀色環（正面有一片小小的銀色扣片），頂面是黑的。</item>
    /// <item>正面由上到下：凸出來的顯示器（黑框、暗的螢幕——上面只有功能零件畫的克數；左邊兩顆小圓鈕、右邊一顆凸出的旋鈕），
    /// 一道分隔線，往前下方斜的黑色短出粉管（出口在把手架的正上方），亮面銀色的把手架（背板、兩側的擋板、托住把手耳朵的臂、
    /// 頂上一圈黑色的漏斗環、下面往前斜的托板、兩側往外伸的小托片），最下面一個往前凸出的圓形黑色托盤。</item>
    /// <item>頂上：銀色的底環、黑色的頸、透明的大豆倉（碗形往下收到頸部，裡面有豆子）、黑色的蓋子（前面一片小垂片）。</item>
    /// </list>
    /// 把手架周圍半徑 5 公分、從杯口往下 6 公分到往上 3 公分是空的（把手放得進去）。沒有任何文字、數字、商標。
    /// </summary>
    internal static class RefinedEspressoGrinder
    {
        const float Cx = BaristaLayout.GrinderCenterX;
        /// <summary>機身切平的正面、圓筒的半徑和軸（豆倉也在這條軸上）。</summary>
        const float FrontZ = BaristaLayout.GrinderFrontZ;
        const float Radius = 0.115f;
        const float AxisZ = BaristaLayout.GrinderBackZ - Radius;
        const float TopY = BaristaLayout.GrinderBodyTopY;
        const float BandBottom = TopY - 0.026f;
        /// <summary>顯示器（凸出正面 1.2 公分）的中心和半寬、半高。</summary>
        const float PanelY = 0.283f;
        const float PanelHalfWidth = 0.058f;
        const float PanelHalfHeight = 0.0375f;
        const float PanelFace = FrontZ - 0.012f;
        /// <summary>顯示器那一片面板的下緣：以下的正面往裡凹（出粉口、把手架裝在凹進去的地方）。</summary>
        const float NicheTop = 0.243f;
        const float NicheDepth = 0.040f;
        /// <summary>托盤：中心（在上半段正面的正下方；後半段伸進機身底下）、半徑、高。</summary>
        const float TrayZ = FrontZ - 0.015f;
        const float TrayRadius = 0.0975f;
        const float TrayTop = 0.040f;

        static Vector2 V(float u, float v) => new Vector2(u, v);

        public static void Body(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            Tower(b, m);
            DisplayModule(b, m);
            SpoutAndFork(b, m);
            Tray(b, m);
            Hopper(b, m);
        }

        /// <summary>機身的平面（x, z）：圓（半徑 radius）被正面的直線（z = front）切掉，從上面看逆時針。</summary>
        static List<Vector2> Footprint(float radius, float front)
        {
            var points = new List<Vector2>();
            float s = Mathf.Clamp((front - AxisZ) / radius, -0.99f, 0.99f);
            float a0 = Mathf.Asin(s), a1 = Mathf.PI - a0;
            const int steps = 44;
            for (int i = 0; i <= steps; i++)
            {
                float a = Mathf.Lerp(a0, a1, (float)i / steps);
                points.Add(V(Cx + radius * Mathf.Cos(a), AxisZ + radius * Mathf.Sin(a)));
            }
            return points;
        }

        /// <summary>
        /// 機身：霧面黑的圓筒（底下內縮一點的陰影線）；顯示器以下的正面往裡凹 4 公分（上半段的底面看得到）；頂上一圈銀色環、黑色的頂面、
        /// 環的正面一片小小的銀色扣片。
        /// </summary>
        static void Tower(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            b.Use(m.Black);
            b.Prism(Footprint(Radius - 0.003f, FrontZ + NicheDepth + 0.003f), Vector3.right, Vector3.forward, Vector3.up, 0f, 0.006f, capStart: false, capEnd: false);
            b.Prism(Footprint(Radius, FrontZ + NicheDepth), Vector3.right, Vector3.forward, Vector3.up, 0.006f, NicheTop, capStart: false, capEnd: false);
            b.Prism(Footprint(Radius, FrontZ), Vector3.right, Vector3.forward, Vector3.up, NicheTop, BandBottom, capStart: false, capEnd: false);
            // 凹進去的地方的頂（上半段的底面：兩條切線之間的那一塊，朝下）
            float aFront = Mathf.Asin((FrontZ - AxisZ) / Radius), aNiche = Mathf.Asin((FrontZ + NicheDepth - AxisZ) / Radius);
            var ceiling = new List<Vector2>();
            for (int i = 0; i <= 6; i++)
            {
                float a = Mathf.Lerp(aFront, aNiche, i / 6f);
                ceiling.Add(V(Cx + Radius * Mathf.Cos(a), AxisZ + Radius * Mathf.Sin(a)));
            }
            for (int i = 0; i <= 6; i++)
            {
                float a = Mathf.PI - Mathf.Lerp(aNiche, aFront, i / 6f);
                ceiling.Add(V(Cx + Radius * Mathf.Cos(a), AxisZ + Radius * Mathf.Sin(a)));
            }
            b.Prism(ceiling, Vector3.right, Vector3.forward, Vector3.up, NicheTop, NicheTop + 0.0005f, capStart: true, capEnd: false, walls: false);
            b.Use(m.Chrome);
            b.Prism(Footprint(Radius + 0.0006f, FrontZ - 0.0006f), Vector3.right, Vector3.forward, Vector3.up, BandBottom, TopY - 0.0015f, capStart: false, capEnd: false);
            b.Prism(Footprint(Radius - 0.0010f, FrontZ + 0.0010f), Vector3.right, Vector3.forward, Vector3.up, TopY - 0.0015f, TopY, capStart: false, capEnd: false);
            b.Box(new Vector3(Cx - 0.025f, (BandBottom + TopY) / 2f, FrontZ - 0.0016f), new Vector3(0.005f, TopY - BandBottom - 0.002f, 0.003f));
            b.Use(m.Black);
            b.Prism(Footprint(Radius - 0.0010f, FrontZ + 0.0010f), Vector3.right, Vector3.forward, Vector3.up, TopY - 0.0005f, TopY, capStart: false, capEnd: true, walls: false);
        }

        /// <summary>凸出來的顯示器：黑框、暗的螢幕（克數是功能零件畫的）、左邊上下兩顆小圓鈕、右邊一顆往前凸的旋鈕（黑色的紋路、銀色的端蓋）。</summary>
        static void DisplayModule(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            b.Use(m.Black);
            b.Prism(RefinedEspressoMesh.RoundedRect(V(Cx, PanelY), V(PanelHalfWidth, PanelHalfHeight), 0.005f, 4), Vector3.right, Vector3.up, Vector3.forward,
                PanelFace, FrontZ + 0.001f, capStart: true, capEnd: false);
            // 螢幕：顯示器（GrinderDisplay）後面 0.3 公釐
            b.Use(m.Screen);
            float screen = BaristaLayout.GrinderDisplay.z + 0.0003f;
            b.Quad(new Vector3(Cx - 0.041f, PanelY - 0.031f, screen), new Vector3(Cx + 0.049f, PanelY - 0.031f, screen),
                new Vector3(Cx + 0.049f, PanelY + 0.031f, screen), new Vector3(Cx - 0.041f, PanelY + 0.031f, screen), Vector3.back);
            // 左邊兩顆小圓鈕（在框上）
            b.Use(m.Chrome);
            foreach (float dy in new[] { 0.019f, -0.019f })
            {
                b.Push(new Vector3(Cx - 0.0495f, PanelY + dy, PanelFace), Quaternion.FromToRotation(Vector3.up, Vector3.back));
                b.Lathe(new[] { V(0.0070f, -0.001f), V(0.0070f, 0.0016f), V(0.0055f, 0.0030f), V(0f, 0.0034f) }, 16);
                b.Pop();
            }
            // 右邊的旋鈕：從機身正面往前伸 3.2 公分，後段黑色有紋路、前端銀色
            b.Use(m.Black);
            var knob = new List<Vector2>();
            for (int i = 0; i < 28; i++)
            {
                float a = 2f * Mathf.PI * i / 28;
                float r = i % 2 == 0 ? 0.0115f : 0.0105f;
                knob.Add(V(Cx + 0.0615f + r * Mathf.Cos(a), PanelY - 0.002f + r * Mathf.Sin(a)));
            }
            b.Prism(knob, Vector3.right, Vector3.up, Vector3.forward, FrontZ - 0.012f, FrontZ + 0.001f, capStart: false, capEnd: false, hardAngle: 60f);
            b.Use(m.Chrome);
            b.Push(new Vector3(Cx + 0.0615f, PanelY - 0.002f, FrontZ - 0.012f), Quaternion.FromToRotation(Vector3.up, Vector3.back));
            b.Lathe(new[] { V(0.0110f, 0f), V(0.0120f, 0.0012f), V(0.0120f, 0.0175f), V(0.0104f, 0.0200f), V(0f, 0.0208f) }, 24);
            b.Pop();
        }

        /// <summary>
        /// 出粉管（黑色、往前下方斜，出口在把手架的正上方）和把手架（亮面銀色）：背板、兩側的擋板、托住把手耳朵的臂（頂比杯口低 3 公釐）、
        /// 頂上一圈黑色的漏斗環、下面往前斜的托板、兩側往外伸的小托片。把手架周圍半徑 5 公分、杯口往下 6 公分到往上 3 公分沒有東西。
        /// </summary>
        static void SpoutAndFork(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            Vector3 fork = BaristaLayout.GrinderFork;
            // 出粉管：從凹進去的地方的頂（小黑座）伸出來，往前下方斜，出口看起來是一個暗的洞
            b.Use(m.Black);
            b.Box(new Vector3(Cx, NicheTop - 0.010f, FrontZ + NicheDepth - 0.009f), new Vector3(0.036f, 0.020f, 0.018f),
                RefinedEspressoMesh.Faces.All & ~RefinedEspressoMesh.Faces.PosZ & ~RefinedEspressoMesh.Faces.PosY);
            var root = new Vector3(Cx, NicheTop - 0.009f, FrontZ + NicheDepth - 0.018f);
            var outlet = new Vector3(Cx, fork.y + 0.046f, fork.z + 0.003f);
            Vector3 bend = Vector3.Lerp(root, outlet, 0.45f) + new Vector3(0f, 0.004f, 0f);
            b.Tube(RefinedEspressoMesh.Rounded(new[] { root, bend, outlet }, 0.02f, 5), 0.0145f, 16, false, true);
            Vector3 dir = (outlet - bend).normalized;
            b.Use(m.Screen);
            b.Disc(outlet + dir * 0.0004f, dir, 0.0115f, 16);

            b.Use(m.Chrome);
            float back = fork.z + 0.054f;
            // 背板（貼在凹進去的那一面）
            b.Box(new Vector3(Cx, fork.y - 0.020f, back + 0.003f), new Vector3(0.116f, 0.064f, 0.006f));
            // 中間一圈弧形的鏡面（像半個圓筒，在把手的濾杯後面；半徑 5.1 公分，把手照樣放得進去）
            const int arc = 14;
            const float shell = 0.051f;
            for (int k = 0; k < arc; k++)
            {
                float a0 = Mathf.Lerp(18f, 162f, (float)k / arc) * Mathf.Deg2Rad, a1 = Mathf.Lerp(18f, 162f, (float)(k + 1) / arc) * Mathf.Deg2Rad;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector3 c = new Vector3(Cx, 0f, fork.z);
                float y0 = fork.y - 0.050f, y1 = fork.y + 0.004f;
                b.Quad(c + d0 * shell + Vector3.up * y0, c + d1 * shell + Vector3.up * y0, c + d1 * shell + Vector3.up * y1, c + d0 * shell + Vector3.up * y1,
                    -(d0 + d1).normalized);
            }
            foreach (float side in new[] { -1f, 1f })
            {
                // 上面一圈 U 形的框（托住漏斗環）、兩側的擋板
                b.Box(new Vector3(Cx + side * 0.0575f, fork.y + 0.004f, fork.z + 0.008f), new Vector3(0.012f, 0.008f, 0.092f));
                b.Box(new Vector3(Cx + side * 0.0605f, fork.y - 0.016f, fork.z + 0.020f), new Vector3(0.003f, 0.040f, 0.068f));
                // 托住把手耳朵的臂：擋板內側的水平板，頂比杯口低 3 公釐
                b.Box(new Vector3(Cx + side * 0.0545f, fork.y - 0.0045f, fork.z + 0.004f), new Vector3(0.0085f, 0.003f, 0.056f));
                // 往前伸的兩支平托片（比杯口低 1.4 公分；左邊的長一點、往外斜）
                float length = side < 0f ? 0.048f : 0.040f;
                Quaternion turn = Quaternion.Euler(0f, -side * 16f, 0f);
                b.Box(new Vector3(Cx + side * 0.066f, fork.y - 0.014f, fork.z + 0.012f) + turn * new Vector3(0f, 0f, -length / 2f),
                    new Vector3(0.016f, 0.003f, length), turn);
            }
            b.Box(new Vector3(Cx, fork.y + 0.004f, back + 0.002f), new Vector3(0.127f, 0.008f, 0.010f));
            // 下面往前斜的寬托板（全部在杯口往下 6 公分以下），下面一根黑色的短柱接到托盤
            float lowTop = fork.y - 0.062f;
            var plateTop = new Vector3(Cx, lowTop, back);
            var plateBottom = new Vector3(Cx, 0.062f, fork.z - 0.036f);
            Vector3 mid = (plateTop + plateBottom) * 0.5f;
            Vector3 along = (plateTop - plateBottom).normalized;
            b.Box(mid, new Vector3(0.106f, (plateTop - plateBottom).magnitude, 0.003f), Quaternion.LookRotation(Vector3.Cross(Vector3.right, along), along));
            b.Box(new Vector3(Cx, (lowTop + fork.y - 0.052f) / 2f, back + 0.003f), new Vector3(0.06f, fork.y - 0.052f - lowTop, 0.006f));
            b.Use(m.Black);
            b.Box(new Vector3(Cx, (TrayTop + 0.066f) / 2f, fork.z - 0.018f), new Vector3(0.026f, 0.066f - TrayTop, 0.012f));
            // 頂上的漏斗環（黑色的橡膠，往上張開；內緣在半徑 5 公分外面）
            b.Push(new Vector3(Cx, 0f, fork.z));
            b.Lathe(new[]
            {
                V(0.0505f, fork.y + 0.008f), V(0.0565f, fork.y + 0.008f), V(0.0640f, fork.y + 0.024f), V(0.0610f, fork.y + 0.026f),
                V(0.0505f, fork.y + 0.012f), V(0.0505f, fork.y + 0.008f),
            }, 40);
            b.Pop();
        }

        /// <summary>最下面往前凸出的圓形托盤（黑色）：外緣、一圈凸起的邊、凹下去的盤面；後半段伸進機身底下。</summary>
        static void Tray(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            b.Use(m.Black);
            b.Push(new Vector3(Cx, 0f, TrayZ));
            b.Lathe(new[]
            {
                V(TrayRadius - 0.003f, 0f), V(TrayRadius, 0.003f), V(TrayRadius, TrayTop - 0.004f), V(TrayRadius - 0.0015f, TrayTop - 0.0005f),
                V(TrayRadius - 0.004f, TrayTop), V(TrayRadius - 0.0075f, TrayTop - 0.0010f), V(TrayRadius - 0.0090f, TrayTop - 0.0055f), V(0f, TrayTop - 0.0055f),
            }, 56);
            b.Pop();
        }

        /// <summary>豆倉：銀色的底環、黑色的頸、透明的倉（外壁＋內壁）、裡面的豆子、黑色的蓋子和前面的小垂片。</summary>
        static void Hopper(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            b.Push(new Vector3(Cx, 0f, AxisZ));
            b.Use(m.Chrome);
            b.Lathe(new[] { V(0.040f, TopY), V(0.052f, TopY), V(0.053f, TopY + 0.003f), V(0.053f, TopY + 0.008f), V(0.048f, TopY + 0.011f) }, 36);
            b.Use(m.Black);
            b.Lathe(new[] { V(0.046f, TopY + 0.010f), V(0.046f, 0.384f), V(0.0505f, 0.396f), V(0.0505f, 0.400f), V(0.045f, 0.401f) }, 36);
            // 透明的倉：外壁由下往上、杯口、內壁由上往下（厚 3 公釐）
            Vector2[] wall =
            {
                V(0.0500f, 0.400f), V(0.0600f, 0.420f), V(0.0725f, 0.448f), V(0.0810f, 0.468f), V(0.0870f, 0.488f), V(0.0935f, 0.512f),
                V(0.0975f, 0.530f), V(0.1010f, 0.550f), V(0.1038f, 0.570f), V(0.1052f, 0.588f), V(0.1058f, 0.604f),
            };
            var glass = new List<Vector2>(wall);
            for (int i = wall.Length - 1; i >= 0; i--) glass.Add(V(wall[i].x - 0.003f, wall[i].y + (i == 0 ? 0.002f : 0f)));
            b.Use(m.Hopper);
            b.Lathe(glass, 40);
            // 豆子：倉的下半，頂面微微隆起
            b.Use(m.Coffee);
            b.Lathe(new[] { V(0.0465f, 0.403f), V(0.0555f, 0.420f), V(0.0680f, 0.448f), V(0.0765f, 0.468f), V(0.0700f, 0.474f), V(0.040f, 0.479f), V(0f, 0.481f) }, 32);
            // 蓋子
            b.Use(m.Black);
            b.Lathe(new[]
            {
                V(0.1052f, 0.6015f), V(0.1085f, 0.6045f), V(0.1085f, 0.6240f), V(0.1065f, 0.6290f), V(0.0900f, 0.6300f), V(0f, 0.6300f),
            }, 48);
            b.Pop();
            // 蓋子正前方的小垂片（沒有任何標誌）
            Vector3 tab = new Vector3(Cx, 0.600f, AxisZ - 0.1095f);
            b.Box(tab, new Vector3(0.018f, 0.034f, 0.004f));
        }
    }
}
