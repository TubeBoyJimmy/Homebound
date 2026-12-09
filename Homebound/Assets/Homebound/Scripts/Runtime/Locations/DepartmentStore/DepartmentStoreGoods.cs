using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 百貨的禮品樓層的商品形狀（真實的尺寸，推估）：同一套函式同時用在「合併的陳列品」（很多個，合併成一個網格）和「通用的商品模型」
    /// （<c>item_model_*</c>，每個是獨立的物件，之後的流程會複製它們放到 <c>item_slot_*</c> 上）。
    /// 每個函式的 p 是商品底部的中心（放在檯面、棚板上的那一點），yaw 是商品正面朝的方向（度，0 = +Z）。
    /// 顏色用調色盤（<see cref="DepartmentStoreTextures.PaletteColors"/>）：一個材質就畫得出很多顏色。
    /// 沒有任何文字、品牌、價格的數字；價格牌是空白的小卡。禮盒裡沒有酒；沒有香菸、藥品、化妝品的廣告。
    /// </summary>
    public static class DepartmentStoreGoods
    {
        // 調色盤的索引（見 DepartmentStoreTextures.PaletteColors）
        public const int White = 0, Cream = 1, PaperColor = 2, Kraft = 3, DustyPink = 4, Coral = 5, Berry = 6, Burgundy = 7, Mustard = 8, Butter = 9,
            Mint = 10, Sage = 11, Forest = 12, Teal = 13, Sky = 14, Navy = 15, Lavender = 16, Plum = 17, Chocolate = 18, MilkChocolate = 19,
            Caramel = 20, Biscuit = 21, Strawberry = 22, Matcha = 23, Custard = 24, WhippedCream = 25, Charcoal = 26, Gray = 27, LightGray = 28,
            Gold = 29, Silver = 30, Terracotta = 31, LeafGreen = 32, Blueberry = 33, Peach = 34, Orange = 35, Beige = 36, WoodLight = 37, Leather = 38, Black = 39;

        static Vector2 Uv(int color) => DepartmentStoreTextures.PaletteUv(color);
        static Quaternion Yaw(float degrees) => Quaternion.Euler(0f, degrees, 0f);

        /// <summary>一個調色盤顏色的方塊（中心、大小、旋轉）。</summary>
        public static void Box(ApartmentParts parts, Material palette, Vector3 center, Vector3 size, int color, Quaternion rotation)
        {
            parts.PaletteBox(palette, center, size, Uv(color), rotation);
        }

        /// <summary>一個調色盤顏色的圓柱（從 a 到 b）。</summary>
        public static void Cylinder(ApartmentParts parts, Material palette, Vector3 a, Vector3 b, float radius, int color, int segments = 14)
        {
            parts.For(palette).AddCylinder(a, b, radius, segments, true, 1f, Uv(color));
        }

        // ---- 禮品區的商品 ----

        /// <summary>馬克杯（直徑 8.2、高 9.5 公分，推估）：有光澤的陶瓷、側面的把手、杯口內側。</summary>
        public static void Mug(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, Vector3 p, float yaw, int color)
        {
            lathe.Add(m.PaletteGloss, p, new[] { new Vector2(0.038f, 0f), new Vector2(0.041f, 0.006f), new Vector2(0.041f, 0.095f) }, 10, inside: true, capBottom: true, flatUv: Uv(color));
            parts.Disc(m.PaletteGloss, p + Vector3.up * 0.012f, Vector3.up, 0.037f, 0.004f, 16);
            Quaternion r = Yaw(yaw + 90f);
            Vector3 side = r * Vector3.forward;
            parts.PaletteBox(m.PaletteGloss, p + side * 0.052f + Vector3.up * 0.050f, new Vector3(0.012f, 0.050f, 0.012f), Uv(color), r);
            parts.PaletteBox(m.PaletteGloss, p + side * 0.046f + Vector3.up * 0.078f, new Vector3(0.012f, 0.010f, 0.018f), Uv(color), r);
            parts.PaletteBox(m.PaletteGloss, p + side * 0.046f + Vector3.up * 0.022f, new Vector3(0.012f, 0.010f, 0.018f), Uv(color), r);
        }

        /// <summary>罐裝的可可粉、茶葉罐（直徑 7.5、高 11 公分，推估）：罐身一個顏色、上面一圈不同顏色的蓋子、中間一條色帶。</summary>
        public static void Tin(ApartmentParts parts, DepartmentStoreMaterials m, Vector3 p, int body, int lid, int band)
        {
            Cylinder(parts, m.PaletteGloss, p, p + Vector3.up * 0.090f, 0.0375f, body, 8);
            Cylinder(parts, m.PaletteGloss, p + Vector3.up * 0.045f, p + Vector3.up * 0.060f, 0.0380f, band, 8);
            Cylinder(parts, m.PaletteGloss, p + Vector3.up * 0.088f, p + Vector3.up * 0.110f, 0.0385f, lid, 8);
        }

        /// <summary>圍巾（摺好的，寬 0.20 × 深 0.28 × 厚 0.035，推估）：摺的那一邊有一條深一點的線、一端有流蘇。</summary>
        public static void Scarf(ApartmentParts parts, DepartmentStoreMaterials m, Vector3 p, float yaw, int color, int accent)
        {
            Quaternion r = Yaw(yaw);
            Box(parts, m.Palette, p + Vector3.up * 0.0175f, new Vector3(0.20f, 0.035f, 0.28f), color, r);
            Box(parts, m.Palette, p + r * new Vector3(0f, 0.0355f, -0.06f), new Vector3(0.20f, 0.001f, 0.012f), accent, r);
            // 流蘇：一條薄的、比身體窄一點的帶子
            Box(parts, m.Palette, p + r * new Vector3(0f, 0.012f, 0.152f), new Vector3(0.18f, 0.004f, 0.025f), color, r);
        }

        /// <summary>手帕（摺成方形，12 × 12 × 0.6 公分，推估）：外面套著透明的薄袋（不另外畫），上面一條斜的花邊。</summary>
        public static void Handkerchief(ApartmentParts parts, DepartmentStoreMaterials m, Vector3 p, float yaw, int color, int accent)
        {
            Quaternion r = Yaw(yaw);
            Box(parts, m.Palette, p + Vector3.up * 0.003f, new Vector3(0.12f, 0.006f, 0.12f), color, r);
            Box(parts, m.Palette, p + r * new Vector3(0f, 0.0062f, 0f), new Vector3(0.11f, 0.0004f, 0.012f), accent, r * Quaternion.Euler(0f, 45f, 0f));
        }

        /// <summary>小盆栽（盆直徑 9、高 8；葉子到 20 公分，推估）。</summary>
        public static void SmallPlant(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, Vector3 p, int potColor, System.Random random)
        {
            lathe.Add(m.PaletteGloss, p, new[] { new Vector2(0.034f, 0f), new Vector2(0.045f, 0.075f), new Vector2(0.047f, 0.08f) }, 10, inside: true, capBottom: true, flatUv: Uv(potColor));
            parts.Disc(m.Soil, p + Vector3.up * 0.068f, Vector3.up, 0.042f, 0.004f, 12);
            for (int i = 0; i < 7; i++)
            {
                float angle = i * 360f / 7f + (float)random.NextDouble() * 20f;
                float tilt = 12f + (float)random.NextDouble() * 22f;
                float h = 0.07f + (float)random.NextDouble() * 0.06f;
                Quaternion rot = Quaternion.Euler(0f, angle, 0f) * Quaternion.Euler(tilt, 0f, 0f);
                parts.Box(m.Leaf, p + Vector3.up * 0.07f + rot * new Vector3(0f, h * 0.5f, 0f), new Vector3(0.026f, h, 0.003f), rot);
            }
        }

        /// <summary>香氛蠟燭（玻璃杯，直徑 8、高 9 公分，推估）：裡面是蠟、上面一個木蓋。</summary>
        public static void Candle(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, Vector3 p, int wax)
        {
            Cylinder(parts, m.Palette, p + Vector3.up * 0.004f, p + Vector3.up * 0.062f, 0.034f, wax, 8);
            lathe.Add(m.GoodsGlass, p, new[] { new Vector2(0.040f, 0f), new Vector2(0.040f, 0.082f) }, 8, inside: false, capBottom: true);
            Cylinder(parts, m.Palette, p + Vector3.up * 0.082f, p + Vector3.up * 0.094f, 0.041f, WoodLight, 8);
        }

        /// <summary>筆記本（A5：14.8 × 21 公分、厚 1.2，推估）：封面一個顏色、側面的書頁、一條直的鬆緊帶。平放。</summary>
        public static void Notebook(ApartmentParts parts, DepartmentStoreMaterials m, Vector3 p, float yaw, int color)
        {
            Quaternion r = Yaw(yaw);
            Box(parts, m.Palette, p + Vector3.up * 0.006f, new Vector3(0.148f, 0.012f, 0.210f), color, r);
            Box(parts, m.Palette, p + r * new Vector3(0.050f, 0.006f, 0f), new Vector3(0.006f, 0.0125f, 0.212f), Charcoal, r);
        }

        /// <summary>鋼筆的盒子（18 × 6 × 3.5 公分，推估）：深色的盒子、蓋子的接縫、一條細金線。平放。</summary>
        public static void PenBox(ApartmentParts parts, DepartmentStoreMaterials m, Vector3 p, float yaw, int color)
        {
            Quaternion r = Yaw(yaw);
            Box(parts, m.PaletteGloss, p + Vector3.up * 0.0175f, new Vector3(0.18f, 0.035f, 0.06f), color, r);
            Box(parts, m.PaletteGloss, p + r * new Vector3(0f, 0.022f, 0f), new Vector3(0.181f, 0.002f, 0.061f), Black, r);
            Box(parts, m.PaletteGloss, p + r * new Vector3(0.06f, 0.0352f, 0f), new Vector3(0.004f, 0.0006f, 0.05f), Gold, r);
        }

        /// <summary>
        /// 一本平放的書：書本的方塊（封面的顏色）、上面貼封面（<see cref="DepartmentStoreTextures.CoverUv"/>）、側面的書頁（米白）。
        /// 寬 × 長 × 厚（四六判 12.7 × 18.8、文庫 10.5 × 14.8，推估）。
        /// </summary>
        public static void BookFlat(ApartmentParts parts, DepartmentStoreMaterials m, Vector3 p, float yaw, float width, float length, float thickness, int cover)
        {
            Quaternion r = Yaw(yaw);
            Box(parts, m.Palette, p + r * new Vector3(0.002f, thickness / 2f, 0f), new Vector3(width - 0.004f, thickness - 0.004f, length - 0.004f), PaperColor, r);
            Box(parts, m.Palette, p + r * new Vector3(-width / 2f + 0.002f, thickness / 2f, 0f), new Vector3(0.004f, thickness, length), DepartmentStoreTextures.SpineBaseColor(cover), r);
            Box(parts, m.Palette, p + r * new Vector3(0f, 0.001f, 0f), new Vector3(width, 0.002f, length), DepartmentStoreTextures.SpineBaseColor(cover), r);
            parts.Quad(m.BookCovers, p + Vector3.up * (thickness + 0.0004f), Vector3.up, new Vector2(width, length), DepartmentStoreTextures.CoverUv(cover), r * Vector3.forward);
        }

        /// <summary>
        /// 一本立著的書（書背朝外）：書本的方塊（書背的底色）和書背（<see cref="DepartmentStoreTextures.SpineUv"/>）。
        /// p 是書底部、書背那一面的中心；outward 是書背朝的方向；thickness 沿著棚板，depth 往棚板裡面。
        /// </summary>
        public static void BookSpine(ApartmentParts parts, DepartmentStoreMaterials m, Vector3 p, Vector3 outward, float thickness, float height, float depth, int spine, float lean = 0f)
        {
            Quaternion r = Quaternion.LookRotation(-outward, Vector3.up) * Quaternion.Euler(0f, 0f, lean);
            Vector3 center = p + r * new Vector3(0f, height / 2f, depth / 2f);
            parts.PaletteBox(m.Palette, center, new Vector3(thickness, height, depth), Uv(DepartmentStoreTextures.SpineBaseColor(spine)), r);
            parts.Quad(m.BookSpines, p + r * new Vector3(0f, height / 2f, -0.0006f), r * Vector3.back, new Vector2(thickness, height), DepartmentStoreTextures.SpineUv(spine), r * Vector3.up);
        }

        /// <summary>
        /// 一本封面朝外立著的書（面陳）：往後靠 12 度，底下一個透明的小書架（不另外畫）。p 是書的底邊中心，outward 是封面朝的方向。
        /// </summary>
        public static void BookFaceOut(ApartmentParts parts, DepartmentStoreMaterials m, Vector3 p, Vector3 outward, float width, float height, float thickness, int cover)
        {
            Quaternion r = Quaternion.LookRotation(-outward, Vector3.up) * Quaternion.Euler(-12f, 0f, 0f);
            Vector3 center = p + r * new Vector3(0f, height / 2f, thickness / 2f);
            parts.PaletteBox(m.Palette, center, new Vector3(width, height, thickness), Uv(PaperColor), r);
            parts.Quad(m.BookCovers, p + r * new Vector3(0f, height / 2f, -0.0006f), r * Vector3.back, new Vector2(width, height), DepartmentStoreTextures.CoverUv(cover), r * Vector3.up);
        }

        /// <summary>一本攤開的書（放在平台上的小書架上，往後靠 20 度；yaw 是書頁朝的方向的反方向：0 = 給站在南邊的人看）：左右兩頁（白）、中間的書溝。</summary>
        public static void BookOpen(ApartmentParts parts, DepartmentStoreMaterials m, Vector3 p, float yaw, int cover)
        {
            Quaternion r = Yaw(yaw) * Quaternion.Euler(20f, 0f, 0f);
            foreach (float s in new[] { -1f, 1f })
            {
                Quaternion page = r * Quaternion.Euler(0f, s * 8f, 0f);
                parts.PaletteBox(m.Palette, p + Vector3.up * 0.075f + Yaw(yaw) * new Vector3(s * 0.064f, 0f, 0.02f), new Vector3(0.124f, 0.180f, 0.008f), Uv(PaperColor), page);
            }
            Box(parts, m.Palette, p + Vector3.up * 0.075f + Yaw(yaw) * new Vector3(0f, 0f, 0.026f), new Vector3(0.012f, 0.180f, 0.010f), DepartmentStoreTextures.SpineBaseColor(cover), r);
            // 透明壓克力的小書架（一條細的底座）
            Box(parts, m.Palette, p + Vector3.up * 0.004f + Yaw(yaw) * new Vector3(0f, 0f, -0.04f), new Vector3(0.20f, 0.008f, 0.03f), LightGray, Yaw(yaw));
        }

        /// <summary>巧克力禮盒（20 × 14 × 3.5 公分，推估）：深咖啡的盒子、斜的一條緞帶和小蝴蝶結。</summary>
        public static void ChocolateBox(ApartmentParts parts, DepartmentStoreMaterials m, Vector3 p, float yaw, int color, int ribbon)
        {
            Quaternion r = Yaw(yaw);
            Box(parts, m.PaletteGloss, p + Vector3.up * 0.0175f, new Vector3(0.20f, 0.035f, 0.14f), color, r);
            Box(parts, m.PaletteGloss, p + r * new Vector3(0f, 0.0355f, 0f), new Vector3(0.205f, 0.0016f, 0.018f), ribbon, r * Quaternion.Euler(0f, 28f, 0f));
            Bow(parts, m, p + r * new Vector3(0.045f, 0.036f, 0.025f), yaw, ribbon, 0.6f);
        }

        /// <summary>餅乾的鐵盒（圓形，直徑 18、高 7 公分，推估）：盒身、蓋子的邊、蓋子上一圈圖案（色塊）。</summary>
        public static void CookieTin(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, Vector3 p, int body, int lid, int pattern)
        {
            Cylinder(parts, m.PaletteGloss, p, p + Vector3.up * 0.058f, 0.088f, body, 10);
            Cylinder(parts, m.PaletteGloss, p + Vector3.up * 0.050f, p + Vector3.up * 0.070f, 0.091f, lid, 10);
            Cylinder(parts, m.PaletteGloss, p + Vector3.up * 0.070f, p + Vector3.up * 0.0712f, 0.060f, pattern, 8);
            Cylinder(parts, m.PaletteGloss, p + Vector3.up * 0.0712f, p + Vector3.up * 0.0718f, 0.030f, lid, 8);
        }

        /// <summary>玻璃的小擺飾（圓的玻璃球放在小木座上，高 9 公分，推估）。</summary>
        public static void GlassOrnament(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, Vector3 p, int baseColor)
        {
            Cylinder(parts, m.Palette, p, p + Vector3.up * 0.014f, 0.032f, baseColor, 8);
            lathe.Add(m.GoodsGlass, p + Vector3.up * 0.014f, new[]
            {
                new Vector2(0.004f, 0f), new Vector2(0.024f, 0.006f), new Vector2(0.034f, 0.024f), new Vector2(0.036f, 0.042f),
                new Vector2(0.030f, 0.062f), new Vector2(0.016f, 0.074f), new Vector2(0.003f, 0.078f),
            }, 8, capTop: true, capBottom: true);
        }

        /// <summary>傘（長傘收起來，長 0.85，推估）：收起來的傘面（細長的錐）、尖端、木頭的彎把。origin 是傘的尖端（著地的那一點），往 axis 方向延伸。</summary>
        public static void Umbrella(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, Vector3 tip, Vector3 axis, int canopy)
        {
            Vector3 a = axis.normalized;
            Cylinder(parts, m.PaletteGloss, tip, tip + a * 0.05f, 0.004f, Silver, 8);
            // 收起來的傘面：從尖端往上漸漸變粗再收細，用幾段圓柱拼
            float[] radii = { 0.010f, 0.022f, 0.028f, 0.026f, 0.018f };
            float[] stations = { 0.05f, 0.17f, 0.40f, 0.56f, 0.64f };
            for (int i = 0; i + 1 < stations.Length; i++)
                parts.For(m.Palette).AddCylinder(tip + a * stations[i], tip + a * stations[i + 1], (radii[i] + radii[i + 1]) / 2f, 10, true, 1f, Uv(canopy));
            // 綁帶
            Cylinder(parts, m.Palette, tip + a * 0.44f, tip + a * 0.46f, 0.029f, canopy == Navy ? Gray : Navy, 10);
            // 中棒和彎把
            Cylinder(parts, m.PaletteGloss, tip + a * 0.64f, tip + a * 0.74f, 0.006f, Silver, 8);
            Vector3 h0 = tip + a * 0.74f;
            // 彎把往旁邊彎（直立時往 +X；橫放時往水平的側邊，不會彎進地板）
            Vector3 side = Mathf.Abs(Vector3.Dot(a, Vector3.up)) > 0.9f ? Vector3.right : Vector3.Cross(a, Vector3.up).normalized;
            Cylinder(parts, m.Palette, h0, h0 + a * 0.08f, 0.012f, Leather, 10);
            Vector3 h1 = h0 + a * 0.08f;
            Cylinder(parts, m.Palette, h1, h1 + a * 0.025f + side * 0.035f, 0.012f, Leather, 10);
            Cylinder(parts, m.Palette, h1 + a * 0.025f + side * 0.035f, h1 + side * 0.07f - a * 0.01f, 0.012f, Leather, 10);
        }

        /// <summary>包裝好的禮物盒：包裝紙（花樣的材質，或調色盤的單色）、十字的緞帶、蝴蝶結。size 是盒子的大小。</summary>
        public static void GiftBox(ApartmentParts parts, DepartmentStoreMaterials m, Vector3 p, float yaw, Vector3 size, Material wrap, int plainColor, int ribbon)
        {
            Quaternion r = Yaw(yaw);
            Vector3 c = p + Vector3.up * (size.y / 2f);
            if (wrap != null) parts.Box(wrap, c, size, r);
            else Box(parts, m.Palette, c, size, plainColor, r);
            Box(parts, m.Palette, c, new Vector3(0.012f, size.y + 0.002f, size.z + 0.002f), ribbon, r);
            Box(parts, m.Palette, c, new Vector3(size.x + 0.002f, size.y + 0.002f, 0.012f), ribbon, r);
            Bow(parts, m, p + Vector3.up * (size.y + 0.001f), yaw, ribbon, Mathf.Clamp(size.x / 0.14f, 0.6f, 1.2f));
        }

        /// <summary>蝴蝶結（兩個斜的圈、中間的結；尾巴省略）。</summary>
        public static void Bow(ApartmentParts parts, DepartmentStoreMaterials m, Vector3 p, float yaw, int color, float scale = 1f)
        {
            Quaternion r = Yaw(yaw);
            foreach (float s in new[] { -1f, 1f })
            {
                Quaternion loop = r * Quaternion.Euler(0f, 0f, s * 28f);
                Box(parts, m.Palette, p + r * new Vector3(s * 0.016f * scale, 0.008f * scale, 0f), new Vector3(0.030f * scale, 0.014f * scale, 0.012f * scale), color, loop);
            }
            Box(parts, m.Palette, p + Vector3.up * (0.008f * scale), new Vector3(0.010f * scale, 0.014f * scale, 0.013f * scale), color, r);
        }

        /// <summary>空白的價格牌（白色的小卡，斜立著，寬 5 公分，沒有任何數字或文字）。</summary>
        public static void PriceCard(ApartmentParts parts, DepartmentStoreMaterials m, Vector3 p, float yaw)
        {
            Quaternion r = Yaw(yaw) * Quaternion.Euler(-18f, 0f, 0f);
            Box(parts, m.Palette, p + r * new Vector3(0f, 0.016f, 0f), new Vector3(0.05f, 0.034f, 0.002f), White, r);
        }

        /// <summary>折好的毛巾、手巾一疊（寬 × 深，一條厚 2 公分）。</summary>
        public static void TowelStack(ApartmentParts parts, DepartmentStoreMaterials m, Vector3 p, float yaw, float width, float depth, int count, int[] colors)
        {
            Quaternion r = Yaw(yaw);
            for (int i = 0; i < count; i++)
                Box(parts, m.Palette, p + Vector3.up * (0.01f + i * 0.021f), new Vector3(width - 0.004f * (i % 2), 0.020f, depth), colors[i % colors.Length], r);
        }

        // ---- 甜點（冷藏展示櫃裡、烘焙點心的架上） ----

        /// <summary>整個的圓蛋糕（直徑 15、高 8 公分，五號）：鮮奶油的側面和上面、上面一圈草莓（或其他水果）、底下的紙托。</summary>
        public static void WholeCake(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, Vector3 p, int body, int top, int fruit)
        {
            const float r = 0.075f, h = 0.075f;
            Cylinder(parts, m.Palette, p, p + Vector3.up * 0.003f, r + 0.012f, Silver, 16);
            Cylinder(parts, m.PaletteGloss, p + Vector3.up * 0.003f, p + Vector3.up * h, r, body, 16);
            Cylinder(parts, m.PaletteGloss, p + Vector3.up * (h - 0.002f), p + Vector3.up * (h + 0.004f), r - 0.003f, top, 16);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                Vector3 q = p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (r - 0.018f) + Vector3.up * (h + 0.004f);
                lathe.Add(m.PaletteGloss, q, new[] { new Vector2(0.009f, 0f), new Vector2(0.010f, 0.008f), new Vector2(0.006f, 0.016f), new Vector2(0.001f, 0.019f) }, 5, capBottom: true, flatUv: Uv(fruit));
                // 草莓之間的鮮奶油小擠花
                Vector3 c = p + new Vector3(Mathf.Cos(a + Mathf.PI / 6f), 0f, Mathf.Sin(a + Mathf.PI / 6f)) * (r - 0.016f) + Vector3.up * (h + 0.004f);
                lathe.Add(m.PaletteGloss, c, new[] { new Vector2(0.008f, 0f), new Vector2(0.006f, 0.008f), new Vector2(0.001f, 0.014f) }, 5, capBottom: true, flatUv: Uv(WhippedCream));
            }
        }

        /// <summary>一塊切片蛋糕（6 × 10 × 7 公分）：海綿和奶油的層、上面一顆水果；放在透明的底托上（不另外畫）。</summary>
        public static void CakeSlice(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, Vector3 p, float yaw, int sponge, int cream, int top, int fruit)
        {
            Quaternion r = Yaw(yaw);
            Box(parts, m.PaletteGloss, p + Vector3.up * 0.016f, new Vector3(0.06f, 0.032f, 0.10f), sponge, r);
            Box(parts, m.PaletteGloss, p + Vector3.up * 0.036f, new Vector3(0.061f, 0.008f, 0.101f), cream, r);
            Box(parts, m.PaletteGloss, p + Vector3.up * 0.055f, new Vector3(0.06f, 0.030f, 0.10f), sponge, r);
            Box(parts, m.PaletteGloss, p + Vector3.up * 0.073f, new Vector3(0.062f, 0.006f, 0.102f), top, r);
            lathe.Add(m.PaletteGloss, p + Vector3.up * 0.076f + r * new Vector3(0f, 0f, 0.02f), new[] { new Vector2(0.010f, 0f), new Vector2(0.011f, 0.009f), new Vector2(0.006f, 0.018f), new Vector2(0.001f, 0.021f) }, 6, capBottom: true, flatUv: Uv(fruit));
        }

        /// <summary>泡芙（直徑 7、高 5 公分）：烤成金黃色的圓頂、上面撒的糖粉。</summary>
        public static void CreamPuff(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, Vector3 p)
        {
            lathe.Add(m.PaletteGloss, p, new[]
            {
                new Vector2(0.030f, 0f), new Vector2(0.036f, 0.012f), new Vector2(0.034f, 0.028f), new Vector2(0.024f, 0.042f), new Vector2(0.010f, 0.050f), new Vector2(0.001f, 0.052f),
            }, 14, capBottom: true, flatUv: Uv(Caramel));
            lathe.Add(m.Palette, p + Vector3.up * 0.036f, new[] { new Vector2(0.022f, 0f), new Vector2(0.012f, 0.012f), new Vector2(0.001f, 0.0165f) }, 8, flatUv: Uv(WhippedCream));
        }

        /// <summary>布丁（直徑 6、高 6 公分，裝在矮的玻璃杯裡）：卡士達的身體、上面的焦糖、杯子。</summary>
        public static void Pudding(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, Vector3 p)
        {
            Cylinder(parts, m.PaletteGloss, p + Vector3.up * 0.004f, p + Vector3.up * 0.046f, 0.028f, Custard, 8);
            Cylinder(parts, m.PaletteGloss, p + Vector3.up * 0.046f, p + Vector3.up * 0.052f, 0.027f, Caramel, 8);
            lathe.Add(m.GoodsGlass, p, new[] { new Vector2(0.028f, 0f), new Vector2(0.033f, 0.060f) }, 8, inside: true, capBottom: true);
        }

        /// <summary>水果塔（直徑 8 公分）：塔皮、上面的水果。</summary>
        public static void Tart(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, Vector3 p, int filling, int fruit)
        {
            Cylinder(parts, m.PaletteGloss, p, p + Vector3.up * 0.022f, 0.040f, Biscuit, 10);
            Cylinder(parts, m.PaletteGloss, p + Vector3.up * 0.022f, p + Vector3.up * 0.026f, 0.034f, filling, 10);
            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.PI * 2f / 5f;
                lathe.Add(m.PaletteGloss, p + Vector3.up * 0.026f + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.017f, new[] { new Vector2(0.008f, 0f), new Vector2(0.007f, 0.007f), new Vector2(0.001f, 0.011f) }, 6, capBottom: true, flatUv: Uv(fruit));
            }
        }

        /// <summary>瑞士捲（長 18、直徑 8 公分，橫放）：外面的海綿、切面的奶油螺旋（兩圈）。</summary>
        public static void RollCake(ApartmentParts parts, DepartmentStoreMaterials m, Vector3 p, Vector3 along, int sponge)
        {
            Vector3 a = along.normalized * 0.09f;
            Vector3 c = p + Vector3.up * 0.040f;
            parts.For(m.PaletteGloss).AddCylinder(c - a, c + a, 0.040f, 12, true, 1f, Uv(sponge));
            parts.For(m.PaletteGloss).AddCylinder(c + a, c + a * 1.006f, 0.026f, 10, true, 1f, Uv(WhippedCream));
            parts.For(m.PaletteGloss).AddCylinder(c - a * 1.006f, c - a, 0.026f, 10, true, 1f, Uv(WhippedCream));
        }

        /// <summary>馬卡龍（三個疊起來，直徑 4.5 公分）。</summary>
        public static void Macarons(ApartmentParts parts, DepartmentStoreMaterials m, Vector3 p, int[] colors)
        {
            for (int i = 0; i < 3; i++)
            {
                Vector3 b = p + Vector3.up * (i * 0.020f);
                int c = colors[i % colors.Length];
                Cylinder(parts, m.PaletteGloss, b, b + Vector3.up * 0.008f, 0.022f, c, 8);
                Cylinder(parts, m.PaletteGloss, b + Vector3.up * 0.008f, b + Vector3.up * 0.012f, 0.019f, Cream, 6);
                Cylinder(parts, m.PaletteGloss, b + Vector3.up * 0.012f, b + Vector3.up * 0.020f, 0.022f, c, 8);
            }
        }

        /// <summary>巧克力的盒子（打開，看得到一顆一顆的巧克力）：淺盒、隔間、圓的和方的巧克力。</summary>
        public static void OpenChocolates(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, Vector3 p, float yaw, int box)
        {
            Quaternion r = Yaw(yaw);
            Box(parts, m.PaletteGloss, p + Vector3.up * 0.006f, new Vector3(0.16f, 0.012f, 0.11f), box, r);
            int[] colors = { Chocolate, MilkChocolate, Chocolate, WhippedCream, MilkChocolate, Berry };
            for (int i = 0; i < 6; i++)
            {
                Vector3 q = p + r * new Vector3(-0.05f + (i % 3) * 0.05f, 0.012f, -0.025f + (i / 3) * 0.05f);
                if (i % 2 == 0) lathe.Add(m.PaletteGloss, q, new[] { new Vector2(0.014f, 0f), new Vector2(0.014f, 0.008f), new Vector2(0.008f, 0.016f), new Vector2(0.001f, 0.018f) }, 8, capBottom: true, flatUv: Uv(colors[i]));
                else Box(parts, m.PaletteGloss, q + Vector3.up * 0.007f, new Vector3(0.024f, 0.014f, 0.024f), colors[i], r);
            }
        }

        /// <summary>透明的長方形禮盒（烘焙點心的架上）：裡面一排餅乾、外面一條緞帶（盒子本身用半透明的玻璃材質）。</summary>
        public static void CookieBox(ApartmentParts parts, DepartmentStoreMaterials m, Vector3 p, float yaw, int cookie, int ribbon)
        {
            Quaternion r = Yaw(yaw);
            parts.Box(m.GoodsGlass, p + Vector3.up * 0.025f, new Vector3(0.16f, 0.05f, 0.08f), r);
            for (int i = 0; i < 5; i++)
                Cylinder(parts, m.Palette, p + r * new Vector3(-0.06f + i * 0.03f, 0.004f, -0.02f), p + r * new Vector3(-0.06f + i * 0.03f, 0.004f, 0.02f), 0.018f, cookie, 8);
            Box(parts, m.Palette, p + Vector3.up * 0.025f, new Vector3(0.012f, 0.052f, 0.082f), ribbon, r);
        }
    }
}
