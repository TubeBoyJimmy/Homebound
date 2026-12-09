using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// La Marzocco Strada（2 沖煮頭、有撥桿的那一型；83 × 69 × 50 公分）的精修外觀，照官方型錄的照片抓輪廓：
    /// <list type="bullet">
    /// <item>兩側是黑色的鑄鋁框：側面看是一塊有稜角的盾形，下緣中間拱起來分成前後兩支腳（四支腳），框裡嵌一片不鏽鋼側板。</item>
    /// <item>正面上半是鏡面不鏽鋼、下半是髮絲紋；沖煮頭外露、懸在機身正面：鍍鉻的卡榫環、一圈直立的散熱鰭、黑色的頭蓋，頭蓋上方是撥桿（另一個零件）。</item>
    /// <item>每個沖煮頭上方一組儀表：中間一個圓形的壓力錶（MP 款），兩側是秒數、克數顯示器後面的深色面板。</item>
    /// <item>兩端各一支往下彎的蒸氣管和一顆黑色圓球的閥門，中間一支熱水出口；頂上是有矮欄杆的溫杯盤；下面是條狀格柵的滴水盤。</item>
    /// </list>
    /// 沒有任何文字、商標。安裝點全部照 <see cref="BaristaLayout"/>。
    /// </summary>
    internal static class RefinedEspressoStrada
    {
        const float X0 = BaristaLayout.StradaFromX;
        const float X1 = BaristaLayout.StradaFromX + BaristaLayout.StradaWidth;
        const float Top = BaristaLayout.StradaHeight;
        const float Front = BaristaLayout.BodyFrontZ;
        const float Back = BaristaLayout.StradaBackZ;
        const float FrameThickness = 0.032f;
        /// <summary>公開的深度 69 公分：滴水盤的前緣。</summary>
        const float TrayFront = BaristaLayout.StradaBackZ - 0.69f + 0.002f;

        static Vector2 V(float u, float v) => new Vector2(u, v);

        public static void Body(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            SideFrames(b, m);
            Shell(b, m);
            RefinedEspressoParts.DripTray(b, m, X0 + 0.012f, X1 - 0.012f, TrayFront, Front + 0.006f);
            foreach (float gx in BaristaLayout.StradaGroupX)
            {
                Group(b, m, gx);
                Instruments(b, m, gx);
            }
            RefinedEspressoParts.SteamWand(b, m, X0 + 0.074f, 0.450f, 0.205f, -1f);
            RefinedEspressoParts.SteamWand(b, m, X1 - 0.074f, 0.450f, 0.205f, 1f);
            RefinedEspressoParts.Knob(b, m, new Vector3(X0 + 0.048f, 0.481f, Front - 0.024f), 0.0165f);
            RefinedEspressoParts.Knob(b, m, new Vector3(X1 - 0.048f, 0.481f, Front - 0.024f), 0.0165f);
            RefinedEspressoParts.HotWater(b, m, (X0 + X1) / 2f, 0.405f, 0.322f);
            RefinedEspressoParts.MainSwitch(b, m, new Vector3(X0 + 0.085f, 0.190f, Front + 0.003f));
            Rails(b, m);
        }

        /// <summary>兩側的鑄鋁框（黑）和框裡的不鏽鋼側板。輪廓在（z, y）平面上，框沿著 X 擠出厚度。</summary>
        static void SideFrames(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            // 外圈：前腳 → 下緣的拱 → 後腳 → 後緣 → 頂 → 有稜角的前上角 → 前緣
            Vector2[] outer =
            {
                V(0.243f, 0.000f), V(0.300f, 0.000f), V(0.312f, 0.030f), V(0.340f, 0.062f), V(0.400f, 0.080f), V(0.540f, 0.080f),
                V(0.600f, 0.062f), V(0.628f, 0.030f), V(0.640f, 0.000f), V(0.700f, 0.000f), V(0.700f, 0.060f), V(0.700f, 0.420f),
                V(0.690f, 0.470f), V(0.665f, 0.500f), V(0.265f, 0.500f), V(0.240f, 0.470f), V(0.236f, 0.300f), V(0.238f, 0.120f),
            };
            // 內圈（側板的窗）：和外圈一一對應
            Vector2[] inner =
            {
                V(0.275f, 0.125f), V(0.300f, 0.120f), V(0.330f, 0.120f), V(0.360f, 0.120f), V(0.410f, 0.120f), V(0.530f, 0.120f),
                V(0.580f, 0.120f), V(0.610f, 0.120f), V(0.640f, 0.120f), V(0.665f, 0.125f), V(0.668f, 0.140f), V(0.668f, 0.410f),
                V(0.660f, 0.445f), V(0.640f, 0.468f), V(0.290f, 0.468f), V(0.272f, 0.445f), V(0.270f, 0.300f), V(0.272f, 0.140f),
            };
            foreach (bool left in new[] { true, false })
            {
                float xa = left ? X0 : X1 - FrameThickness;
                b.Use(m.Black);
                b.Frame(outer, inner, Vector3.forward, Vector3.up, Vector3.right, xa, xa + FrameThickness);
                // 側板：比框的外側面凹進去 6 公釐，只畫朝外的那一面
                b.Use(m.Steel);
                if (left) b.Prism(inner, Vector3.forward, Vector3.up, Vector3.right, X0 + 0.006f, X0 + 0.016f, capStart: true, capEnd: false, walls: false);
                else b.Prism(inner, Vector3.forward, Vector3.up, Vector3.right, X1 - 0.016f, X1 - 0.006f, capStart: false, capEnd: true, walls: false);
            }
        }

        /// <summary>兩個框之間的外殼：正面、溫杯盤、彎的背板、底板。</summary>
        static void Shell(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            float xi0 = X0 + FrameThickness, xi1 = X1 - FrameThickness, xm = (xi0 + xi1) / 2f, wi = xi1 - xi0;
            const RefinedEspressoMesh.Faces front = RefinedEspressoMesh.Faces.NegZ;
            // 正面：上半鏡面、下半髮絲紋（退後 3 公釐），中間一條黑線
            b.Use(m.Chrome);
            b.Box(new Vector3(xm, (0.305f + 0.488f) / 2f, Front + 0.010f), new Vector3(wi, 0.488f - 0.305f, 0.020f), front);
            b.Use(m.Black);
            b.Box(new Vector3(xm, 0.3005f, Front + 0.011f), new Vector3(wi, 0.009f, 0.018f), front);
            b.Use(m.Steel);
            b.Box(new Vector3(xm, (0.112f + 0.296f) / 2f, Front + 0.013f), new Vector3(wi, 0.296f - 0.112f, 0.020f), front);
            // 溫杯盤：頂面剛好在 StradaHeight（杯子放在這裡）；從前緣的黑邊後面開始，兩個頂面不重疊
            b.Box(new Vector3(xm, Top - 0.006f, (Front + 0.006f + 0.690f) / 2f), new Vector3(wi, 0.012f, 0.690f - Front - 0.006f), RefinedEspressoMesh.Faces.PosY);
            // 彎的背板
            b.Sheet(new[] { V(0.668f, 0.488f), V(0.684f, 0.455f), V(0.694f, 0.400f), V(0.697f, 0.300f), V(0.694f, 0.200f), V(0.684f, 0.140f), V(0.668f, 0.112f) },
                Vector3.forward, Vector3.up, Vector3.right, xi0, xi1, V(1f, 0f));
            b.Use(m.Black);
            // 溫杯盤的前緣：一條黑邊（頂和杯盤齊平）
            b.Box(new Vector3(xm, Top - 0.007f, Front + 0.001f), new Vector3(wi, 0.014f, 0.010f),
                RefinedEspressoMesh.Faces.PosY | RefinedEspressoMesh.Faces.NegZ | RefinedEspressoMesh.Faces.NegY);
            // 底板
            b.Box(new Vector3(xm, 0.1035f, (Front + 0.005f + 0.690f) / 2f), new Vector3(wi, 0.017f, 0.690f - Front - 0.005f),
                RefinedEspressoMesh.Faces.NegY | RefinedEspressoMesh.Faces.NegZ);
        }

        /// <summary>一個沖煮頭（不含撥桿）：卡榫環的底面剛好在 GroupSeatY，下面到滴水盤之間是空的。</summary>
        static void Group(RefinedEspressoMesh b, RefinedEspressoMaterials m, float gx)
        {
            b.Push(new Vector3(gx, 0f, BaristaLayout.GroupZ));
            b.Use(m.Chrome);
            // 分水網（往下）→ 卡榫環 → 散熱鰭裡面的圓柱
            b.Lathe(new[]
            {
                V(0f, 0.2905f), V(0.030f, 0.2905f), V(0.030f, BaristaLayout.GroupSeatY), V(0.047f, BaristaLayout.GroupSeatY), V(0.0485f, 0.287f),
                V(0.0485f, 0.300f), V(0.046f, 0.305f), V(0.040f, 0.307f), V(0.040f, 0.374f), V(0.030f, 0.3745f),
            }, 32);
            // 一圈直立的散熱鰭
            for (int k = 0; k < 12; k++)
            {
                float degrees = k * 30f + 15f;
                float a = degrees * Mathf.Deg2Rad;
                b.Box(new Vector3(Mathf.Cos(a) * 0.0445f, 0.340f, Mathf.Sin(a) * 0.0445f), new Vector3(0.009f, 0.062f, 0.0035f), Quaternion.Euler(0f, -degrees, 0f),
                    RefinedEspressoMesh.Faces.All & ~RefinedEspressoMesh.Faces.NegX);
            }
            // 頭蓋上的軸座（撥桿的軸心在它上面）
            b.Lathe(new[] { V(0.016f, 0.4165f), V(0.016f, 0.4200f), V(0.0145f, 0.4205f), V(0f, 0.4205f) }, 20);
            // 黑色的頭蓋
            b.Use(m.Black);
            b.Lathe(new[]
            {
                V(0.0395f, 0.372f), V(0.050f, 0.372f), V(0.052f, 0.3745f), V(0.0525f, 0.379f), V(0.0525f, 0.404f), V(0.051f, 0.410f),
                V(0.047f, 0.4145f), V(0.038f, 0.4170f), V(0.020f, 0.4180f), V(0f, 0.4180f),
            }, 32);
            b.Pop();
            // 接到機身正面的頸
            b.Use(m.Chrome);
            b.Box(new Vector3(gx, 0.352f, (0.168f + Front + 0.002f) / 2f), new Vector3(0.064f, 0.068f, Front + 0.002f - 0.168f),
                RefinedEspressoMesh.Faces.PosX | RefinedEspressoMesh.Faces.NegX | RefinedEspressoMesh.Faces.PosY | RefinedEspressoMesh.Faces.NegY);
        }

        /// <summary>沖煮頭上方的一組儀表：中間的壓力錶，兩側是顯示器後面的深色面板（數字是功能零件畫的）。</summary>
        static void Instruments(RefinedEspressoMesh b, RefinedEspressoMaterials m, float gx)
        {
            float y = BaristaLayout.GroupDisplayY + RefinedEspressoParts.GroupDigitHeight / 2f;
            foreach (float side in new[] { -1f, 1f })
                RefinedEspressoParts.Screen(b, m, V(gx + side * BaristaLayout.GroupDisplayOffsetX, y), V(0.064f, 0.032f), Front - 0.0019f, Front + 0.001f);
            RefinedEspressoParts.Gauge(b, m, new Vector3(gx, y, Front), 0.0275f);
        }

        /// <summary>溫杯盤的矮欄杆（高度受外框限制：管子的頂不超過 StradaHeight + 1.3 公分）和幾根短柱。</summary>
        static void Rails(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            b.Use(m.Chrome);
            const float y = Top + 0.0085f;
            Vector3[] corners =
            {
                new Vector3(X0 + 0.052f, y, 0.268f), new Vector3(X1 - 0.052f, y, 0.268f),
                new Vector3(X1 - 0.052f, y, 0.676f), new Vector3(X0 + 0.052f, y, 0.676f),
            };
            b.Tube(RefinedEspressoMesh.RoundedLoop(corners, 0.030f, 6), 0.0045f, 8, false, false, closed: true);
            var posts = new List<Vector3>(corners)
            {
                new Vector3((X0 + X1) / 2f, y, 0.268f), new Vector3((X0 + X1) / 2f, y, 0.676f),
            };
            foreach (Vector3 p in posts)
            {
                // 轉角的短柱往內縮一點，落在圓角上
                Vector3 at = p;
                if (Mathf.Abs(p.x - (X0 + X1) / 2f) > 0.1f) at += new Vector3(p.x < (X0 + X1) / 2f ? 0.010f : -0.010f, 0f, p.z < 0.5f ? 0.010f : -0.010f);
                b.Push(new Vector3(at.x, Top, at.z));
                b.Lathe(new[] { V(0.0035f, 0f), V(0.0035f, 0.0085f), V(0f, 0.0085f) }, 10);
                b.Pop();
            }
        }

        /// <summary>
        /// 撥桿（會動的零件）：原點在軸心，角度 0 時握把在 <see cref="BaristaLayout.PaddleHandleAtZero"/>（往右）。
        /// 黑色的輪轂、一支往握把微微上升的扁平桿子、木頭的圓握把（自成一個 Renderer：<see cref="RefinedEspressoVisuals.GripName"/>）。
        /// </summary>
        public static void Paddle(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            Vector3 handle = BaristaLayout.PaddleHandleAtZero;
            b.Use(m.Black);
            b.Lathe(new[] { V(0f, -0.0045f), V(0.017f, -0.0045f), V(0.017f, 0.0070f), V(0.0155f, 0.0085f), V(0f, 0.0085f) }, 24);
            // 扁平的桿子（側面看是一條往握把微微上升的板子），沿 Z 擠出寬度
            Vector2[] side =
            {
                V(0.010f, -0.0030f), V(handle.x - 0.012f, handle.y - 0.0085f), V(handle.x - 0.006f, handle.y - 0.0060f),
                V(handle.x - 0.006f, handle.y + 0.0020f), V(handle.x - 0.012f, handle.y + 0.0030f), V(0.010f, 0.0070f),
            };
            b.Prism(side, Vector3.right, Vector3.up, Vector3.forward, handle.z - 0.0105f, handle.z + 0.0105f);
            // 圓握把：上下對稱，中心剛好在 PaddleHandleAtZero
            b.Use(m.Wood, RefinedEspressoVisuals.GripName);
            b.Push(new Vector3(handle.x, handle.y, handle.z));
            b.Lathe(new[]
            {
                V(0f, -0.013f), V(0.0095f, -0.013f), V(0.0135f, -0.009f), V(0.0150f, -0.003f), V(0.0150f, 0.003f), V(0.0135f, 0.0085f),
                V(0.0095f, 0.0125f), V(0f, 0.013f),
            }, 24);
            b.Pop();
        }
    }
}
