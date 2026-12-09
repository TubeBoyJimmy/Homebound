using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// La Marzocco Leva X（拉霸機，2 沖煮頭；80 × 64.5 × 77.5 公分）的精修外觀，照官方型錄的照片抓輪廓：
    /// <list type="bullet">
    /// <item>矮的機身：鏡面的正面上緣收圓角接到溫杯盤；杯盤前緣一條黑色的扁桿、兩側和後面是黑色的矮欄杆；兩端各一支黑色的橫桿（蒸氣的操作桿）。</item>
    /// <item>兩側是黑色的框：框裡一個圓窗，四根斜撐從四個角接到圓窗（X 形），下面是往外張的前後腳和一條底槓。</item>
    /// <item>每個沖煮頭立著一組拉霸機構：鍍鉻的卡榫環、黑色的隔熱環、鍍鉻的活塞筒（彈簧筒）、頂上的座和兩片圓形的凸輪板（拉霸的軸心在中間），
    /// 背後一塊黑色的外殼接到機身正面。拉霸本身（兩支扁平的臂＋橫的握把）是另一個零件。</item>
    /// <item>顯示器的位置（<see cref="BaristaLayout.LevaDisplayY"/>）比機身頂還高：每個沖煮頭後面、杯盤的前緣立一塊黑色的顯示器座，兩塊螢幕在拉霸的左右兩側。</item>
    /// <item>兩端各一支蒸氣管，中間一支熱水出口，下面是條狀格柵的滴水盤。</item>
    /// </list>
    /// 沒有任何文字、商標。安裝點全部照 <see cref="BaristaLayout"/>。
    /// </summary>
    internal static class RefinedEspressoLeva
    {
        const float X0 = BaristaLayout.LevaFromX;
        const float X1 = BaristaLayout.LevaFromX + BaristaLayout.LevaWidth;
        const float BodyTop = BaristaLayout.LevaBodyTopY;
        const float Front = BaristaLayout.BodyFrontZ;
        const float Back = BaristaLayout.LevaBackZ;
        const float FrameThickness = 0.034f;
        /// <summary>公開的深度 64.5 公分：滴水盤的前緣。</summary>
        const float TrayFront = BaristaLayout.LevaBackZ - 0.645f + 0.002f;
        /// <summary>側框上圓窗的中心（z, y）和半徑。</summary>
        static readonly Vector2 PortholeCentre = new Vector2(0.4625f, 0.320f);
        const float PortholeOuter = 0.100f;
        const float PortholeInner = 0.080f;
        /// <summary>拉霸的兩支臂從軸心往上多遠才開始張開（公尺）：張開的地方比顯示器座的頂還高。</summary>
        const float ArmKink = 0.215f;

        static Vector2 V(float u, float v) => new Vector2(u, v);

        public static void Body(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            SideFrames(b, m);
            Shell(b, m);
            RefinedEspressoParts.DripTray(b, m, X0 + 0.014f, X1 - 0.014f, TrayFront, Front + 0.006f);
            foreach (float gx in BaristaLayout.LevaGroupX)
            {
                Group(b, m, gx);
                DisplayPod(b, m, gx);
            }
            RefinedEspressoParts.SteamWand(b, m, X0 + 0.060f, 0.468f, 0.215f, -1f);
            RefinedEspressoParts.SteamWand(b, m, X1 - 0.060f, 0.468f, 0.215f, 1f);
            RefinedEspressoParts.HotWater(b, m, (X0 + X1) / 2f, 0.420f, 0.335f);
            RefinedEspressoParts.MainSwitch(b, m, new Vector3(X0 + 0.085f, 0.200f, Front));
            SteamBars(b, m);
        }

        /// <summary>兩側的黑框：外框、圓窗、四根斜撐（X 形）、往外張的腳和底槓；框後面是凹進去的不鏽鋼側板，圓窗裡是深色的玻璃。</summary>
        static void SideFrames(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            Vector2[] outer = { V(0.240f, 0.100f), V(0.240f, 0.505f), V(0.262f, 0.540f), V(0.660f, 0.540f), V(0.685f, 0.512f), V(0.685f, 0.128f), V(0.662f, 0.100f) };
            Vector2[] inner = { V(0.270f, 0.130f), V(0.270f, 0.495f), V(0.280f, 0.510f), V(0.648f, 0.510f), V(0.655f, 0.502f), V(0.655f, 0.138f), V(0.645f, 0.130f) };
            var ringOuter = new List<Vector2>();
            var ringInner = new List<Vector2>();
            for (int i = 0; i < 32; i++)
            {
                float a = i / 32f * Mathf.PI * 2f;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                ringOuter.Add(PortholeCentre + dir * PortholeOuter);
                ringInner.Add(PortholeCentre + dir * PortholeInner);
            }
            Vector2[] struts = { inner[0], inner[1], inner[3], inner[5] };
            foreach (bool left in new[] { true, false })
            {
                float outside = left ? X0 : X1;
                float inward = left ? 1f : -1f;
                // 外框（整個厚度）
                b.Use(m.Black);
                b.Frame(outer, inner, Vector3.forward, Vector3.up, Vector3.right, Mathf.Min(outside, outside + inward * FrameThickness), Mathf.Max(outside, outside + inward * FrameThickness));
                // 圓窗和斜撐：比外框凹 3 公釐
                float r0 = outside + inward * 0.003f, r1 = outside + inward * FrameThickness;
                b.Frame(ringOuter, ringInner, Vector3.forward, Vector3.up, Vector3.right, Mathf.Min(r0, r1), Mathf.Max(r0, r1),
                    left ? RefinedEspressoMesh.FrameFaces.Start | RefinedEspressoMesh.FrameFaces.Outer | RefinedEspressoMesh.FrameFaces.Inner
                         : RefinedEspressoMesh.FrameFaces.End | RefinedEspressoMesh.FrameFaces.Outer | RefinedEspressoMesh.FrameFaces.Inner);
                foreach (Vector2 corner in struts)
                {
                    Vector2 toCentre = PortholeCentre - corner;
                    float length = toCentre.magnitude - PortholeOuter + 0.004f;
                    Vector2 dir = toCentre / toCentre.magnitude;
                    Vector2 mid = corner + dir * (length / 2f);
                    float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                    // 方塊的 Z 軸轉到斜撐的方向（在 z, y 平面上）
                    b.Box(new Vector3((r0 + r1) / 2f, mid.y, mid.x), new Vector3(Mathf.Abs(r1 - r0), 0.022f, length), Quaternion.Euler(-angle, 0f, 0f),
                        RefinedEspressoMesh.Faces.All & ~RefinedEspressoMesh.Faces.PosZ & ~RefinedEspressoMesh.Faces.NegZ);
                }
                // 前後腳（往外張）和底槓
                Vector2[] frontLeg = { V(0.246f, 0.102f), V(0.300f, 0.102f), V(0.276f, 0.012f), V(0.238f, 0.012f) };
                Vector2[] backLeg = { V(0.628f, 0.102f), V(0.683f, 0.102f), V(0.697f, 0.012f), V(0.660f, 0.012f) };
                float l0 = Mathf.Min(outside, outside + inward * FrameThickness), l1 = Mathf.Max(outside, outside + inward * FrameThickness);
                b.Prism(frontLeg, Vector3.forward, Vector3.up, Vector3.right, l0, l1);
                b.Prism(backLeg, Vector3.forward, Vector3.up, Vector3.right, l0, l1);
                b.Box(new Vector3((l0 + l1) / 2f, 0.006f, (0.236f + 0.699f) / 2f), new Vector3(l1 - l0, 0.012f, 0.699f - 0.236f));
                // 圓窗裡的深色玻璃、框後面的不鏽鋼側板（都只畫朝外的那一面）
                float glass = outside + inward * 0.010f, panel = outside + inward * 0.014f;
                b.Use(m.Screen);
                b.Prism(ringInner, Vector3.forward, Vector3.up, Vector3.right, Mathf.Min(glass, glass + inward * 0.002f), Mathf.Max(glass, glass + inward * 0.002f),
                    capStart: left, capEnd: !left, walls: false);
                b.Use(m.Steel);
                b.Prism(inner, Vector3.forward, Vector3.up, Vector3.right, Mathf.Min(panel, panel + inward * 0.004f), Mathf.Max(panel, panel + inward * 0.004f),
                    capStart: left, capEnd: !left, walls: false);
            }
        }

        /// <summary>兩個框之間的外殼：鏡面的正面（上緣收圓角）、溫杯盤、彎的背板、底板、杯盤前緣的黑扁桿和黑色矮欄杆。</summary>
        static void Shell(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            float xi0 = X0 + FrameThickness, xi1 = X1 - FrameThickness, xm = (xi0 + xi1) / 2f, wi = xi1 - xi0;
            b.Use(m.Chrome);
            b.Sheet(new[] { V(Front, 0.112f), V(Front, 0.500f), V(Front + 0.0025f, 0.517f), V(Front + 0.010f, 0.530f), V(Front + 0.022f, 0.538f) },
                Vector3.forward, Vector3.up, Vector3.right, xi0, xi1, V(-1f, 1f));
            b.Use(m.Steel);
            b.Box(new Vector3(xm, BodyTop - 0.006f, (0.272f + 0.668f) / 2f), new Vector3(wi, 0.012f, 0.668f - 0.272f), RefinedEspressoMesh.Faces.PosY);
            b.Sheet(new[] { V(0.668f, 0.538f), V(0.680f, 0.505f), V(0.686f, 0.420f), V(0.686f, 0.240f), V(0.680f, 0.140f), V(0.668f, 0.112f) },
                Vector3.forward, Vector3.up, Vector3.right, xi0, xi1, V(1f, 0f));
            b.Use(m.Black);
            b.Box(new Vector3(xm, 0.1035f, (Front + 0.005f + 0.672f) / 2f), new Vector3(wi, 0.017f, 0.672f - Front - 0.005f),
                RefinedEspressoMesh.Faces.NegY | RefinedEspressoMesh.Faces.NegZ);
            // 杯盤前緣的黑扁桿（實機的杯盤前面那一條黑色的欄杆）
            b.Box(new Vector3(xm, BodyTop + 0.007f, Front + 0.027f), new Vector3(wi, 0.018f, 0.010f),
                RefinedEspressoMesh.Faces.PosY | RefinedEspressoMesh.Faces.NegZ | RefinedEspressoMesh.Faces.PosZ | RefinedEspressoMesh.Faces.PosX | RefinedEspressoMesh.Faces.NegX);
            // 兩側和後面的黑色矮欄杆
            const float y = BodyTop + 0.012f;
            b.Tube(RefinedEspressoMesh.Rounded(new[]
            {
                new Vector3(xi0 + 0.012f, y, Front + 0.030f), new Vector3(xi0 + 0.012f, y, 0.655f),
                new Vector3(xi1 - 0.012f, y, 0.655f), new Vector3(xi1 - 0.012f, y, Front + 0.030f),
            }, 0.030f, 6), 0.0055f, 8, true, true);
            foreach (Vector3 p in new[] { new Vector3(xi0 + 0.020f, 0f, 0.645f), new Vector3(xi1 - 0.020f, 0f, 0.645f), new Vector3(xm, 0f, 0.655f) })
            {
                b.Push(new Vector3(p.x, BodyTop, p.z));
                b.Lathe(new[] { V(0.004f, 0f), V(0.004f, 0.012f), V(0f, 0.012f) }, 10);
                b.Pop();
            }
        }

        /// <summary>
        /// 一個沖煮頭的拉霸機構（不含拉霸）：卡榫環的底面剛好在 GroupSeatY；上面是黑色的隔熱環、鍍鉻的活塞筒、頂上的座和兩片凸輪板。
        /// 拉霸繞著軸心往操作的人這邊拉下來時（握把幾乎水平），會經過座的正上方：座的頂比軸心低，留了空間。
        /// </summary>
        static void Group(RefinedEspressoMesh b, RefinedEspressoMaterials m, float gx)
        {
            b.Push(new Vector3(gx, 0f, BaristaLayout.GroupZ));
            b.Use(m.Chrome);
            b.Lathe(new[]
            {
                V(0f, 0.2905f), V(0.030f, 0.2905f), V(0.030f, BaristaLayout.GroupSeatY), V(0.047f, BaristaLayout.GroupSeatY), V(0.0485f, 0.287f),
                V(0.0485f, 0.297f), V(0.045f, 0.3005f), V(0.038f, 0.3015f),
            }, 32);
            // 活塞筒（彈簧筒）
            b.Lathe(new[] { V(0.0355f, 0.336f), V(0.0365f, 0.338f), V(0.0365f, 0.430f), V(0.0335f, 0.4355f), V(0.020f, 0.437f) }, 28);
            b.Use(m.Black);
            b.Lathe(new[]
            {
                V(0.038f, 0.300f), V(0.0505f, 0.300f), V(0.0535f, 0.303f), V(0.0545f, 0.309f), V(0.0545f, 0.329f), V(0.0525f, 0.3345f),
                V(0.046f, 0.337f), V(0.0355f, 0.3375f),
            }, 32);
            foreach (float y in new[] { 0.356f, 0.406f })
                b.Lathe(new[] { V(0.0362f, y), V(0.0378f, y + 0.0008f), V(0.0378f, y + 0.0062f), V(0.0362f, y + 0.0070f) }, 28);
            b.Pop();

            const float py = BaristaLayout.LeverPivotY, pz = BaristaLayout.LeverPivotZ;
            b.Use(m.Chrome);
            // 活塞筒頂上的座：頂面比軸心低 1.4 公分（拉霸拉到底時從它上面掃過）
            b.Box(new Vector3(gx, 0.4445f, 0.158f), new Vector3(0.060f, 0.023f, 0.084f));
            // 兩片圓形的凸輪板（實機拉霸根部那兩片大的鍍鉻圓盤），拉霸的輪轂夾在中間
            foreach (float side in new[] { -1f, 1f })
            {
                b.Push(new Vector3(gx + side * 0.038f, py, pz), Quaternion.FromToRotation(Vector3.up, Vector3.right));
                b.Lathe(new[] { V(0f, -0.006f), V(0.040f, -0.006f), V(0.043f, -0.003f), V(0.043f, 0.003f), V(0.040f, 0.006f), V(0f, 0.006f) }, 32);
                b.Pop();
            }
            // 背後的黑色外殼（前面兩個角是圓的），接到機身正面
            b.Use(m.Black);
            List<Vector2> housing = RefinedEspressoMesh.RoundedRect(V(gx, (0.172f + Front + 0.002f) / 2f), V(0.042f, (Front + 0.002f - 0.172f) / 2f), 0.020f, 0.002f, 4);
            b.Prism(housing, Vector3.right, Vector3.forward, Vector3.up, 0.302f, 0.452f, capStart: false, capEnd: true);
        }

        /// <summary>顯示器座：杯盤前緣立一根黑柱，上面一塊圓角的黑板；兩塊螢幕在拉霸的左右兩側（數字是功能零件畫的）。</summary>
        static void DisplayPod(RefinedEspressoMesh b, RefinedEspressoMaterials m, float gx)
        {
            float cy = BaristaLayout.LevaDisplayY + RefinedEspressoParts.GroupDigitHeight / 2f;
            b.Use(m.Black);
            List<Vector2> outline = RefinedEspressoMesh.RoundedRect(V(gx, cy), V(0.112f, 0.033f), 0.012f, 4);
            b.Prism(outline, Vector3.right, Vector3.up, Vector3.forward, Front - 0.001f, 0.270f);
            b.Box(new Vector3(gx, (BodyTop + cy - 0.030f) / 2f, 0.2555f), new Vector3(0.044f, cy - 0.030f - BodyTop, 0.021f),
                RefinedEspressoMesh.Faces.NegZ | RefinedEspressoMesh.Faces.PosX | RefinedEspressoMesh.Faces.NegX | RefinedEspressoMesh.Faces.PosZ);
            foreach (float side in new[] { -1f, 1f })
                RefinedEspressoParts.Screen(b, m, V(gx + side * BaristaLayout.GroupDisplayOffsetX, cy), V(0.064f, 0.032f), Front - 0.0021f, Front - 0.0009f);
        }

        /// <summary>兩端的黑色橫桿（實機的蒸氣操作桿），用一根鍍鉻的短柱立在杯盤上。</summary>
        static void SteamBars(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                float xIn = side < 0f ? X0 + 0.100f : X1 - 0.100f;
                float xOut = side < 0f ? X0 + 0.006f : X1 - 0.006f;
                const float y = 0.570f, z = Front + 0.020f;
                float half = Mathf.Abs(xIn - xOut) / 2f;
                b.Use(m.Black);
                b.Push(new Vector3((xIn + xOut) / 2f, y, z), Quaternion.FromToRotation(Vector3.up, Vector3.right));
                b.Lathe(new[] { V(0f, -half), V(0.0090f, -half), V(0.0112f, -half + 0.003f), V(0.0112f, half - 0.003f), V(0.0090f, half), V(0f, half) }, 16);
                b.Pop();
                b.Use(m.Chrome);
                b.Push(new Vector3(xIn - side * 0.014f, BodyTop, z));
                b.Lathe(new[] { V(0.0050f, 0f), V(0.0050f, y - BodyTop), V(0f, y - BodyTop) }, 12);
                b.Pop();
            }
        }

        /// <summary>扁平的鍍鉻條：從 from 到 to，寬 1.1 公分（在拉霸面上）、厚 6 公釐（沿 depth）。</summary>
        static void Bar(RefinedEspressoMesh b, Vector3 from, Vector3 to, Vector3 depth)
        {
            Vector3 along = to - from;
            b.Box((from + to) / 2f, new Vector3(0.011f, 0.006f, along.magnitude), Quaternion.LookRotation(along, depth));
        }

        /// <summary>
        /// 拉霸（會動的零件）：原點在軸心，角度 0 時握把在 <see cref="BaristaLayout.LeverHandleAtZero"/>（往上、稍微往後）。
        /// 鍍鉻的輪轂、兩支扁平的臂（貼著中線往上，過了顯示器座才張開到握把的兩端）、兩根橫撐、握把兩端的鍍鉻套、橫的木頭握把
        /// （自成一個 Renderer：<see cref="RefinedEspressoVisuals.GripName"/>，中心剛好在握點）。
        /// </summary>
        public static void Lever(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            Vector3 handle = BaristaLayout.LeverHandleAtZero;
            Vector3 up = handle.normalized;
            float length = handle.magnitude;
            Quaternion alongX = Quaternion.FromToRotation(Vector3.up, Vector3.right);
            b.Use(m.Chrome);
            b.Push(Vector3.zero, alongX);
            b.Lathe(new[] { V(0f, -0.030f), V(0.0125f, -0.030f), V(0.0135f, -0.028f), V(0.0135f, 0.028f), V(0.0125f, 0.030f), V(0f, 0.030f) }, 20);
            b.Pop();
            // 拉霸面的法線（臂的厚度方向）：垂直於 X 和拉霸的方向
            Vector3 depth = Vector3.Cross(Vector3.right, up).normalized;
            foreach (float side in new[] { -1f, 1f })
            {
                // 扁平的鍍鉻臂（寬 1.1 公分、厚 6 公釐）：先貼著中線平行往上，過了顯示器座的高度才張開到握把的端套，
                // 從前面斜著看也不會擋到兩側的螢幕（實機是一路張開的 V 形）
                Vector3 start = new Vector3(side * 0.016f, 0f, 0f) + up * 0.004f;
                Vector3 kink = new Vector3(side * 0.016f, 0f, 0f) + up * ArmKink;
                Vector3 end = new Vector3(side * 0.050f, 0f, 0f) + up * length;
                Bar(b, start, kink + up * 0.004f, depth);
                Bar(b, kink - (end - kink).normalized * 0.004f, end, depth);
                b.Push(handle + new Vector3(side * 0.050f, 0f, 0f), alongX);
                b.Lathe(new[] { V(0f, -0.005f), V(0.0130f, -0.005f), V(0.0142f, -0.003f), V(0.0142f, 0.003f), V(0.0130f, 0.005f), V(0f, 0.005f) }, 20);
                b.Pop();
            }
            // 兩根橫撐：下面一根、張開的地方一根
            foreach (float at in new[] { 0.07f, ArmKink })
                b.Tube(new[] { new Vector3(-0.016f, 0f, 0f) + up * at, new Vector3(0.016f, 0f, 0f) + up * at }, 0.0036f, 8, false, false);
            b.Use(m.Wood, RefinedEspressoVisuals.GripName);
            b.Push(handle, alongX);
            b.Lathe(new[]
            {
                V(0f, -0.045f), V(0.0108f, -0.045f), V(0.0122f, -0.042f), V(0.0128f, -0.032f), V(0.0128f, 0.032f), V(0.0122f, 0.042f),
                V(0.0108f, 0.045f), V(0f, 0.045f),
            }, 20);
            b.Pop();
        }
    }
}
