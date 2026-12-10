using System.Collections.Generic;
using UnityEngine;
using S = Homebound.Runtime.Locations.HisRoomSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 從落地窗照進他的住處的陽光的形狀（第八批 W4-F daytime）：給「窗光」那盞方向光用的光罩貼圖（light cookie），
    /// 不用即時陰影（交辦：不用即時陰影那種很貴的做法）。建地點、太陽換方向時在 CPU 上算一次：
    /// 對貼圖的每一格，沿著陽光的方向畫一條線，看它有沒有穿過窗洞、有沒有被窗框、兩片橫拉窗的框、收在兩邊的窗簾（蕾絲透一半的光）、
    /// 陽台外面的東西（上一層陽台的底板、扶手和直格、兩邊的隔板、冷氣室外機、晾衣竿）擋住。
    /// 地板上那一塊亮的、和照在書桌、牆上的光，形狀都是這張貼圖決定的（家具本身不擋光，這一點是簡化）。
    /// 窗、窗簾、陽台的尺寸照 <see cref="HisRoomLocation"/> 建它們的數字（那邊改了這裡要跟著改，測試會比對窗洞）。
    /// </summary>
    public static class HisRoomWindowCookie
    {
        /// <summary>貼圖一邊幾格（一格約 1.4 公分：扶手的直格 2.5 公分寬，看得出來）。</summary>
        public const int Resolution = 256;
        const int Supersample = 2;

        /// <summary>一個擋光的東西：世界座標的長方體、透光的比例（0 = 完全擋住）。</summary>
        readonly struct Blocker
        {
            public readonly Vector3 Min;
            public readonly Vector3 Max;
            public readonly float Transmit;

            public Blocker(Vector3 min, Vector3 max, float transmit)
            {
                Min = min;
                Max = max;
                Transmit = transmit;
            }
        }

        /// <summary>窗光那盞燈放的位置（窗洞的中心，在室內那一面）：光罩貼圖以它為中心。</summary>
        public static Vector3 LightPosition => new Vector3((S.WindowLeftX + S.WindowRightX) / 2f, S.WindowHeight / 2f, S.RoomFarZ - 0.01f);

        /// <summary>
        /// 算光罩：light 是窗光那盞方向光（已經轉向陽光前進的方向、放在 <see cref="LightPosition"/>）。回傳貼圖（R8、線性、邊緣是 0）和它涵蓋的大小（公尺，正方形的邊長）。
        /// </summary>
        public static Texture2D Build(Transform light, out float size)
        {
            Vector3 d = light.forward;
            Vector3 right = light.right, up = light.up;
            Vector3 origin = light.position;
            float l = S.WindowLeftX, r = S.WindowRightX, top = S.WindowHeight;
            // 窗洞的四個角投影到燈的平面上，取最大的範圍再留一點邊
            float half = 0f;
            foreach (Vector3 corner in new[]
            {
                new Vector3(l, 0f, S.RoomFarZ), new Vector3(r, 0f, S.RoomFarZ), new Vector3(l, top, S.RoomFarZ), new Vector3(r, top, S.RoomFarZ),
                new Vector3(l, 0f, S.RoomFarZ + S.OuterWallThickness), new Vector3(r, top, S.RoomFarZ + S.OuterWallThickness),
            })
            {
                Vector3 p = corner - origin;
                half = Mathf.Max(half, Mathf.Abs(Vector3.Dot(p, right)), Mathf.Abs(Vector3.Dot(p, up)));
            }
            size = half * 2f * 1.12f + 0.1f;

            List<Blocker> blockers = Blockers();
            const int n = Resolution;
            var values = new float[n * n];
            float inv = 1f / (Supersample * Supersample);
            for (int j = 0; j < n; j++)
            {
                for (int i = 0; i < n; i++)
                {
                    float sum = 0f;
                    for (int sj = 0; sj < Supersample; sj++)
                    {
                        for (int si = 0; si < Supersample; si++)
                        {
                            float u = (i + (si + 0.5f) / Supersample) / n - 0.5f;
                            float v = (j + (sj + 0.5f) / Supersample) / n - 0.5f;
                            sum += Trace(origin + right * (u * size) + up * (v * size), d, blockers);
                        }
                    }
                    values[j * n + i] = sum * inv;
                }
            }
            // 太陽不是一個點（約 0.5 度）：影子的邊緣軟一點（3 × 3 的平均），最外圈一定是 0（貼圖是 Clamp，外面才不會被照亮）
            var bytes = new byte[n * n];
            for (int j = 0; j < n; j++)
            {
                for (int i = 0; i < n; i++)
                {
                    float value = 0f;
                    if (i > 1 && j > 1 && i < n - 2 && j < n - 2)
                    {
                        for (int b = -1; b <= 1; b++)
                            for (int a = -1; a <= 1; a++)
                                value += values[(j + b) * n + i + a];
                        value /= 9f;
                    }
                    bytes[j * n + i] = (byte)Mathf.Clamp(Mathf.RoundToInt(value * 255f), 0, 255);
                }
            }
            var texture = new Texture2D(n, n, TextureFormat.R8, false, true)
            {
                name = "HisRoomWindowCookie",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            texture.SetPixelData(bytes, 0);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>沿著陽光的方向的一條線（往太陽那邊、往屋裡都延伸）：穿過窗洞時回傳透光的比例，被牆擋住是 0。</summary>
        static float Trace(Vector3 p, Vector3 d, List<Blocker> blockers)
        {
            if (Mathf.Abs(d.z) < 1e-4f) return 0f;
            // 牆的兩面（室內、室外）都要在窗洞裡：斜斜的光會被窗洞兩側的牆厚擋住
            foreach (float z in new[] { S.RoomFarZ, S.RoomFarZ + S.OuterWallThickness })
            {
                float t = (z - p.z) / d.z;
                Vector3 q = p + d * t;
                if (q.x < S.WindowLeftX || q.x > S.WindowRightX || q.y < 0f || q.y > S.WindowHeight) return 0f;
            }
            float transmit = GlassTransmission;
            foreach (Blocker b in blockers)
            {
                if (!Hits(p, d, b.Min, b.Max)) continue;
                transmit *= b.Transmit;
                if (transmit <= 0f) return 0f;
            }
            return transmit;
        }

        /// <summary>窗玻璃透過的光（一般的浮法玻璃約 9 成）。</summary>
        const float GlassTransmission = 0.9f;
        /// <summary>蕾絲窗簾透過的光（推估：一半左右）。</summary>
        const float LaceTransmission = 0.45f;

        /// <summary>直線（兩個方向都無限長）和長方體相交嗎（slab 法）。</summary>
        static bool Hits(Vector3 p, Vector3 d, Vector3 min, Vector3 max)
        {
            float t0 = float.NegativeInfinity, t1 = float.PositiveInfinity;
            for (int k = 0; k < 3; k++)
            {
                float o = p[k], dir = d[k];
                if (Mathf.Abs(dir) < 1e-6f)
                {
                    if (o < min[k] || o > max[k]) return false;
                    continue;
                }
                float a = (min[k] - o) / dir, b = (max[k] - o) / dir;
                if (a > b) (a, b) = (b, a);
                t0 = Mathf.Max(t0, a);
                t1 = Mathf.Min(t1, b);
                if (t0 > t1) return false;
            }
            return true;
        }

        /// <summary>擋光的東西（數字照 HisRoomLocation 的 BuildWindow、SlidingPanel、BuildBalcony）。</summary>
        static List<Blocker> Blockers()
        {
            var list = new List<Blocker>();
            float l = S.WindowLeftX, r = S.WindowRightX, top = S.WindowHeight, mid = (l + r) / 2f;
            float zi = S.RoomFarZ, zo = S.RoomFarZ + S.OuterWallThickness;
            const float frame = 0.04f;
            float zc = (zi + zo) / 2f, depth = zo - zi - 0.02f;
            void Box(float x0, float x1, float y0, float y1, float z0, float z1, float transmit = 0f) =>
                list.Add(new Blocker(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), transmit));

            // 外框
            Box(l, l + frame, 0f, top, zc - depth / 2f, zc + depth / 2f);
            Box(r - frame, r, 0f, top, zc - depth / 2f, zc + depth / 2f);
            Box(l, r, top - 0.045f, top, zc - depth / 2f, zc + depth / 2f);
            Box(l, r, 0f, 0.035f, zc - depth / 2f, zc + depth / 2f);
            // 兩片橫拉窗的框（室內側那片在左、室外側那片在右）
            Panel(list, l + frame, mid + 0.02f, zi + 0.045f, top);
            Panel(list, mid - 0.02f, r - frame, zi + 0.085f, top);
            // 收在兩邊的窗簾：布擋光、蕾絲透一半
            const float railY = 2.07f, railZ = 0.085f, drapeHeight = railY - 0.03f;
            float sheetTop = railY - 0.015f;
            Box(l + 0.005f - 0.105f, l + 0.005f + 0.105f, sheetTop - drapeHeight, sheetTop, zi - railZ - 0.05f, zi - railZ + 0.05f);
            Box(r + 0.04f - 0.12f, r + 0.04f + 0.12f, sheetTop - drapeHeight, sheetTop, zi - railZ - 0.05f, zi - railZ + 0.05f);
            Box(l + 0.10f - 0.085f, l + 0.10f + 0.085f, sheetTop - drapeHeight + 0.01f, sheetTop, zi - 0.075f, zi - 0.025f, LaceTransmission);
            Box(r - 0.04f - 0.085f, r - 0.04f + 0.085f, sheetTop - drapeHeight + 0.01f, sheetTop, zi - 0.075f, zi - 0.025f, LaceTransmission);

            // 陽台
            float hw = S.HalfWidth + 0.075f;
            float z0 = S.BalconyNearZ, z1 = S.BalconyNearZ + S.BalconyDepth, y0 = S.BalconyFloorY;
            float railTop = y0 + S.RailingHeight;
            Box(-hw, hw, S.BalconyCeilingY, S.BalconyCeilingY + 0.2f, z0, z1);           // 上一層陽台的底板
            Box(-hw, hw, S.BalconyCeilingY, S.BalconyCeilingY + 0.4f, z1 - 0.1f, z1);    // 樓板的邊
            Box(-hw, hw, railTop - 0.04f, railTop, z1 - 0.115f, z1 - 0.045f);             // 扶手
            for (float x = -hw + 0.06f; x < hw - 0.03f; x += 0.11f)                       // 直格
                Box(x - 0.0125f, x + 0.0125f, y0 + 0.17f, railTop - 0.04f, z1 - 0.086f, z1 - 0.074f);
            foreach (int s in new[] { -1, 1 })                                            // 兩邊的隔板和上緣
            {
                Box(s * hw - 0.01f, s * hw + 0.01f, y0, y0 + 1.85f, z0, z1 - 0.15f);
                Box(s * hw - 0.015f, s * hw + 0.015f, y0 + 1.845f, y0 + 1.875f, z0, z1 - 0.15f);
            }
            Box(1.06f - 0.36f, 1.06f + 0.36f, y0, y0 + 0.55f, z0 + 0.02f, z0 + 0.30f);    // 冷氣室外機
            Box(-1.3f, 1.3f, 2.15f - 0.016f, 2.15f + 0.016f, z0 + 0.55f - 0.016f, z0 + 0.55f + 0.016f); // 晾衣竿
            return list;
        }

        /// <summary>一片橫拉窗的框（同 HisRoomLocation.SlidingPanel）：兩邊的直框、上下的橫框。</summary>
        static void Panel(List<Blocker> list, float x0, float x1, float z, float height)
        {
            const float stile = 0.045f, thick = 0.03f;
            float y0 = 0.035f, y1 = height - 0.045f;
            list.Add(new Blocker(new Vector3(x0, y0, z - thick / 2f), new Vector3(x0 + stile, y1, z + thick / 2f), 0f));
            list.Add(new Blocker(new Vector3(x1 - stile, y0, z - thick / 2f), new Vector3(x1, y1, z + thick / 2f), 0f));
            list.Add(new Blocker(new Vector3(x0, y1 - 0.05f, z - thick / 2f), new Vector3(x1, y1, z + thick / 2f), 0f));
            list.Add(new Blocker(new Vector3(x0, y0, z - thick / 2f), new Vector3(x1, y0 + 0.06f, z + thick / 2f), 0f));
        }
    }
}
