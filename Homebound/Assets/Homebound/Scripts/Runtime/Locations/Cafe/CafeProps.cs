using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 咖啡廳的小東西（杯子、罐子、手沖壺、糕點、盆栽的葉子）：全部合併進網格，沒有碰撞體。
    /// 顏色用調色盤（<see cref="ApartmentMaterials.PaletteColors"/>）上的格子，一個材質就能畫出很多顏色。
    /// 這裡沒有任何酒類的器具：沒有酒瓶、高腳杯；杯子都是有把手的咖啡杯或直筒的水杯。
    /// </summary>
    public static class CafeProps
    {
        /// <summary>調色盤的顏色（索引見 ApartmentMaterials.PaletteColors）。</summary>
        public const int Navy = 0, DarkRed = 1, Cream = 2, DarkGreen = 3, Mustard = 4, Gray = 5, Ink = 6, LightGray = 7, Orange = 8,
            GrayBlue = 9, White = 10, Coffee = 11, Berry = 12, Olive = 13, Khaki = 15, DarkCoffee = 16, Yellow = 17, Teal = 18, PaperColor = 19;

        static Vector2 Uv(int color) => ApartmentMaterials.PaletteUv(color);

        /// <summary>有把手的咖啡杯（白瓷）和杯碟，杯子裡是咖啡。p 是桌面上的點；handleYaw 是把手朝的方向（度）。</summary>
        public static void CupAndSaucer(ApartmentParts parts, CafeMaterials m, Vector3 p, float handleYaw, bool filled = true)
        {
            parts.Disc(m.Ceramic, p + Vector3.up * 0.005f, Vector3.up, 0.068f, 0.010f, 20);
            Cup(parts, m, p + Vector3.up * 0.010f, handleYaw, filled);
        }

        /// <summary>有把手的咖啡杯（白瓷，半徑 3.8 公分、高 6 公分）。</summary>
        public static void Cup(ApartmentParts parts, CafeMaterials m, Vector3 p, float handleYaw, bool filled = false)
        {
            const float r = 0.038f, h = 0.060f;
            parts.For(m.Ceramic).AddCylinder(p, p + Vector3.up * h, r, 16);
            Quaternion yaw = Quaternion.Euler(0f, handleYaw, 0f);
            parts.Box(m.Ceramic, p + yaw * new Vector3(r + 0.012f, h * 0.55f, 0f), new Vector3(0.024f, 0.034f, 0.010f), yaw);
            parts.Disc(filled ? m.Dark : m.Ceramic, p + Vector3.up * (h + 0.0006f), Vector3.up, r - 0.005f, 0.001f, 16);
        }

        /// <summary>直筒的水杯（淺灰色的不透明材質；不是高腳杯）。</summary>
        public static void Tumbler(ApartmentParts parts, CafeMaterials m, Vector3 p)
        {
            parts.For(m.Palette).AddCylinder(p, p + Vector3.up * 0.095f, 0.032f, 14, true, 1f, Uv(LightGray));
        }

        /// <summary>倒扣疊起來的一疊咖啡杯（count 個）。</summary>
        public static void CupStack(ApartmentParts parts, CafeMaterials m, Vector3 p, int count)
        {
            for (int i = 0; i < count; i++)
                parts.For(m.Ceramic).AddCylinder(p + Vector3.up * (i * 0.045f), p + Vector3.up * (i * 0.045f + 0.058f), 0.038f - 0.001f * i, 14);
        }

        /// <summary>一疊盤子。</summary>
        public static void PlateStack(ApartmentParts parts, CafeMaterials m, Vector3 p, int count, float radius = 0.085f)
        {
            for (int i = 0; i < count; i++)
                parts.Disc(m.Ceramic, p + Vector3.up * (0.004f + i * 0.009f), Vector3.up, radius, 0.007f, 20);
        }

        /// <summary>咖啡豆的罐子（矮胖的圓筒，金屬蓋）。</summary>
        public static void Canister(ApartmentParts parts, CafeMaterials m, Vector3 p, float radius, float height, int color)
        {
            parts.For(m.Palette).AddCylinder(p, p + Vector3.up * height, radius, 18, true, 1f, Uv(color));
            parts.Disc(m.Chrome, p + Vector3.up * (height + 0.008f), Vector3.up, radius + 0.003f, 0.016f, 18);
            parts.Disc(m.Chrome, p + Vector3.up * (height + 0.022f), Vector3.up, 0.012f, 0.012f, 10);
        }

        /// <summary>手沖壺（銅色，細長的壺嘴、黑色的把手和蓋鈕）。spoutYaw 是壺嘴朝的方向（度）。</summary>
        public static void Kettle(ApartmentParts parts, CafeLathe lathe, CafeMaterials m, Vector3 p, float spoutYaw)
        {
            lathe.Add(m.Copper, p, new[]
            {
                new Vector2(0.070f, 0f), new Vector2(0.074f, 0.03f), new Vector2(0.066f, 0.10f), new Vector2(0.050f, 0.135f), new Vector2(0.044f, 0.14f),
            }, 20, capBottom: true, capTop: true);
            parts.Disc(m.Black, p + Vector3.up * 0.150f, Vector3.up, 0.014f, 0.02f, 10);
            Quaternion yaw = Quaternion.Euler(0f, spoutYaw, 0f);
            Vector3 a = p + yaw * new Vector3(0.062f, 0.03f, 0f);
            Vector3 b = p + yaw * new Vector3(0.130f, 0.09f, 0f);
            Vector3 c = p + yaw * new Vector3(0.165f, 0.150f, 0f);
            parts.Rod(m.Copper, a, b, 0.008f, 8);
            parts.Rod(m.Copper, b, c, 0.006f, 8);
            Vector3 h0 = p + yaw * new Vector3(-0.060f, 0.125f, 0f);
            Vector3 h1 = p + yaw * new Vector3(-0.118f, 0.105f, 0f);
            Vector3 h2 = p + yaw * new Vector3(-0.112f, 0.03f, 0f);
            parts.Rod(m.Black, h0, h1, 0.008f, 8);
            parts.Rod(m.Black, h1, h2, 0.008f, 8);
        }

        /// <summary>手沖架：木頭的架子上兩個白瓷濾杯，下面各一個玻璃壺（用半透明的咖啡色）。along 是架子的長邊方向。</summary>
        public static void PourOverStand(ApartmentParts parts, CafeLathe lathe, CafeMaterials m, Vector3 p, Vector3 along)
        {
            Vector3 a = along.normalized;
            Quaternion rot = Quaternion.LookRotation(a, Vector3.up);
            parts.Box(m.TableTop, p + Vector3.up * 0.009f, new Vector3(0.16f, 0.018f, 0.38f), rot);
            parts.Box(m.TableTop, p + Vector3.up * 0.215f, new Vector3(0.13f, 0.014f, 0.38f), rot);
            foreach (float s in new[] { -1f, 1f })
                parts.Box(m.TableTop, p + a * (s * 0.18f) + Vector3.up * 0.112f, new Vector3(0.13f, 0.19f, 0.014f), rot);
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 c = p + a * (s * 0.09f);
                lathe.Add(m.Ceramic, c + Vector3.up * 0.222f, new[] { new Vector2(0.022f, 0f), new Vector2(0.058f, 0.075f) }, 16, inside: true);
                lathe.Add(m.HopperGlass, c + Vector3.up * 0.018f, new[]
                {
                    new Vector2(0.050f, 0f), new Vector2(0.056f, 0.04f), new Vector2(0.040f, 0.10f), new Vector2(0.034f, 0.13f),
                }, 16, capBottom: true);
            }
        }

        // ---- 糕點 ----

        /// <summary>整個的圓蛋糕（放在白色的蛋糕座上）：body、top 是調色盤的顏色，上面一圈小裝飾。</summary>
        public static void WholeCake(ApartmentParts parts, CafeMaterials m, Vector3 p, int body, int top, int garnish)
        {
            const float r = 0.085f, h = 0.065f;
            parts.Disc(m.Ceramic, p + Vector3.up * 0.004f, Vector3.up, r + 0.02f, 0.008f, 24);
            parts.For(m.Palette).AddCylinder(p + Vector3.up * 0.008f, p + Vector3.up * (0.008f + h), r, 24, true, 1f, Uv(body));
            parts.For(m.Palette).AddCylinder(p + Vector3.up * (0.008f + h), p + Vector3.up * (0.008f + h + 0.006f), r - 0.004f, 24, true, 1f, Uv(top));
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI / 4f;
                Vector3 q = p + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (r - 0.022f) + Vector3.up * (0.008f + h + 0.006f);
                parts.For(m.Palette).AddCylinder(q, q + Vector3.up * 0.012f, 0.009f, 8, true, 1f, Uv(garnish));
            }
        }

        /// <summary>一片切片蛋糕（長方形，兩層顏色），放在小盤子上。</summary>
        public static void CakeSlice(ApartmentParts parts, CafeMaterials m, Vector3 p, float yawDegrees, int body, int top)
        {
            Quaternion yaw = Quaternion.Euler(0f, yawDegrees, 0f);
            parts.Disc(m.Ceramic, p + Vector3.up * 0.003f, Vector3.up, 0.058f, 0.006f, 16);
            parts.PaletteBox(m.Palette, p + Vector3.up * 0.031f, new Vector3(0.045f, 0.05f, 0.085f), Uv(body), yaw);
            parts.PaletteBox(m.Palette, p + Vector3.up * 0.060f, new Vector3(0.046f, 0.008f, 0.086f), Uv(top), yaw);
        }

        /// <summary>小塔（圓形，塔皮和上面的餡）。</summary>
        public static void Tart(ApartmentParts parts, CafeMaterials m, Vector3 p, int filling)
        {
            parts.For(m.Palette).AddCylinder(p, p + Vector3.up * 0.022f, 0.036f, 14, true, 1f, Uv(Khaki));
            parts.For(m.Palette).AddCylinder(p + Vector3.up * 0.022f, p + Vector3.up * 0.027f, 0.030f, 14, true, 1f, Uv(filling));
        }

        /// <summary>瑞士捲（橫放的圓柱）。axis 是長邊的方向。</summary>
        public static void RollCake(ApartmentParts parts, CafeMaterials m, Vector3 p, Vector3 axis, int color)
        {
            Vector3 a = axis.normalized * 0.09f;
            Vector3 c = p + Vector3.up * 0.04f;
            parts.For(m.Palette).AddCylinder(c - a, c + a, 0.038f, 16, true, 1f, Uv(color));
            parts.For(m.Palette).AddCylinder(c + a, c + a * 1.01f, 0.026f, 12, true, 1f, Uv(Cream));
        }

        // ---- 植物 ----

        /// <summary>一叢往上長的葉子（像虎尾蘭、觀葉植物）：count 片，高度 minHeight–maxHeight，往外張開 spread 度。</summary>
        public static void Leaves(ApartmentParts parts, CafeMaterials m, System.Random random, Vector3 basePoint, int count, float minHeight, float maxHeight,
            float spread, float width = 0.05f)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = i * 360f / count + (float)random.NextDouble() * 25f;
                float tilt = 4f + (float)random.NextDouble() * spread;
                float height = Mathf.Lerp(minHeight, maxHeight, (float)random.NextDouble());
                Quaternion rot = Quaternion.Euler(0f, angle, 0f) * Quaternion.Euler(tilt, 0f, 0f);
                Vector3 at = basePoint + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * 0.02f;
                parts.Box(m.Leaf, at + rot * new Vector3(0f, height * 0.3f, 0f), new Vector3(width, height * 0.6f, 0.008f), rot);
                parts.Box(m.Leaf, at + rot * new Vector3(0f, height * 0.78f, 0f), new Vector3(width * 0.62f, height * 0.36f, 0.007f), rot);
            }
        }

        /// <summary>陶盆（上寬下窄）和盆裡的土。radius 是盆口的半徑。</summary>
        public static void Pot(ApartmentParts parts, CafeLathe lathe, CafeMaterials m, Vector3 p, float radius, float height, Material material = null)
        {
            lathe.Add(material != null ? material : m.Pot, p, new[]
            {
                new Vector2(radius * 0.72f, 0f), new Vector2(radius * 0.98f, height * 0.92f), new Vector2(radius * 1.06f, height * 0.93f), new Vector2(radius * 1.06f, height),
            }, 20, inside: true, capBottom: true);
            parts.Disc(m.Soil, p + Vector3.up * (height - 0.025f), Vector3.up, radius * 0.95f, 0.01f, 16);
        }
    }
}
