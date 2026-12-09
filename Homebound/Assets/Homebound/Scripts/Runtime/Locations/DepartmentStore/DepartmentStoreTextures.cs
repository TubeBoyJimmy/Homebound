using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 百貨的禮品樓層專用的貼圖，全部在執行時用程式畫：商品的調色盤、書背的圖集（不同顏色的條紋）、書的封面（色塊和簡單的圖形）、
    /// 三種包裝紙的花樣、西牆裝飾牆的抽象圖、扶手椅上方的抽象畫。全部是色塊、線條和簡單的圖形：沒有任何文字、數字、標誌、人像。
    /// 建出來的貼圖登記到 <see cref="ApartmentOwnedAssets"/>，地點刪掉時一起釋放。
    /// </summary>
    public static class DepartmentStoreTextures
    {
        static Texture2D NewTexture(ApartmentOwnedAssets owned, string name, int width, int height, TextureWrapMode wrap, bool mipmaps = true)
        {
            return owned.Add(new Texture2D(width, height, TextureFormat.RGBA32, mipmaps)
            {
                name = name,
                wrapMode = wrap,
                filterMode = mipmaps ? FilterMode.Trilinear : FilterMode.Point,
                anisoLevel = mipmaps ? 8 : 1,
            });
        }

        static Texture2D Finish(Texture2D tex, Color32[] pixels, bool mipmaps = true)
        {
            tex.SetPixels32(pixels);
            tex.Apply(mipmaps, true);
            return tex;
        }

        static void FillRect(Color32[] pixels, int width, int height, int x0, int y0, int x1, int y1, Color32 color)
        {
            for (int y = Mathf.Max(0, y0); y < Mathf.Min(height, y1); y++)
                for (int x = Mathf.Max(0, x0); x < Mathf.Min(width, x1); x++)
                    pixels[y * width + x] = color;
        }

        static Color32 Shade(Color c, float k) => new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), 1f);

        // ---- 商品的調色盤（8 × 8 格；整個零件用同一格的 UV） ----

        public const int PaletteCells = 8;

        /// <summary>調色盤的顏色（索引 = 在貼圖上的位置；常數在 <see cref="DepartmentStoreGoods"/>）。</summary>
        public static readonly Color[] PaletteColors =
        {
            new Color(0.95f, 0.94f, 0.92f), // 0 白
            new Color(0.93f, 0.88f, 0.76f), // 1 奶油色
            new Color(0.90f, 0.87f, 0.80f), // 2 紙（書頁）
            new Color(0.70f, 0.55f, 0.38f), // 3 牛皮紙
            new Color(0.88f, 0.64f, 0.66f), // 4 灰粉紅
            new Color(0.92f, 0.50f, 0.42f), // 5 珊瑚
            new Color(0.66f, 0.16f, 0.22f), // 6 莓果紅
            new Color(0.42f, 0.10f, 0.14f), // 7 深紅
            new Color(0.86f, 0.68f, 0.28f), // 8 芥末黃
            new Color(0.97f, 0.88f, 0.52f), // 9 奶油黃
            new Color(0.62f, 0.82f, 0.72f), // 10 薄荷
            new Color(0.55f, 0.64f, 0.50f), // 11 灰綠
            new Color(0.20f, 0.36f, 0.26f), // 12 深綠
            new Color(0.16f, 0.44f, 0.46f), // 13 藍綠
            new Color(0.58f, 0.74f, 0.88f), // 14 天藍
            new Color(0.13f, 0.18f, 0.32f), // 15 深藍
            new Color(0.70f, 0.64f, 0.84f), // 16 薰衣草
            new Color(0.40f, 0.24f, 0.40f), // 17 梅紫
            new Color(0.30f, 0.17f, 0.10f), // 18 巧克力
            new Color(0.48f, 0.30f, 0.18f), // 19 牛奶巧克力
            new Color(0.76f, 0.48f, 0.20f), // 20 焦糖
            new Color(0.86f, 0.68f, 0.44f), // 21 餅乾
            new Color(0.90f, 0.22f, 0.28f), // 22 草莓
            new Color(0.56f, 0.68f, 0.30f), // 23 抹茶
            new Color(0.98f, 0.84f, 0.46f), // 24 卡士達
            new Color(0.98f, 0.97f, 0.93f), // 25 鮮奶油
            new Color(0.18f, 0.18f, 0.20f), // 26 炭灰
            new Color(0.52f, 0.52f, 0.54f), // 27 灰
            new Color(0.78f, 0.78f, 0.78f), // 28 淺灰
            new Color(0.83f, 0.66f, 0.32f), // 29 金色
            new Color(0.75f, 0.76f, 0.78f), // 30 銀色
            new Color(0.72f, 0.40f, 0.28f), // 31 赤陶
            new Color(0.28f, 0.52f, 0.24f), // 32 葉綠
            new Color(0.24f, 0.22f, 0.48f), // 33 藍莓
            new Color(0.98f, 0.74f, 0.58f), // 34 蜜桃
            new Color(0.94f, 0.52f, 0.18f), // 35 橘
            new Color(0.82f, 0.74f, 0.62f), // 36 米色
            new Color(0.78f, 0.62f, 0.42f), // 37 淺木色
            new Color(0.62f, 0.40f, 0.24f), // 38 皮革
            new Color(0.06f, 0.06f, 0.07f), // 39 黑
        };

        /// <summary>調色盤上第 index 個顏色的 UV（格子正中間）。</summary>
        public static Vector2 PaletteUv(int index)
        {
            int i = Mathf.Clamp(index, 0, PaletteCells * PaletteCells - 1);
            return new Vector2((i % PaletteCells + 0.5f) / PaletteCells, (i / PaletteCells + 0.5f) / PaletteCells);
        }

        public static Texture2D Palette(ApartmentOwnedAssets owned)
        {
            const int cell = 4;
            const int size = PaletteCells * cell;
            Texture2D tex = NewTexture(owned, "DeptPalette", size, size, TextureWrapMode.Clamp, mipmaps: false);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int index = (y / cell) * PaletteCells + x / cell;
                    pixels[y * size + x] = index < PaletteColors.Length ? PaletteColors[index] : Color.magenta;
                }
            }
            return Finish(tex, pixels, mipmaps: false);
        }

        // ---- 書背的圖集（16 × 4 = 64 種；沒有文字，只有色帶、空白的小框、細線） ----

        public const int SpineColumns = 16;
        public const int SpineRows = 4;
        public static int SpineCount => SpineColumns * SpineRows;

        /// <summary>書背的底色（調色盤的索引）：第 i 種書背的底色是 SpineBase[i % 長度]，書本身的方塊用同一個顏色。</summary>
        public static readonly int[] SpineBase = { 15, 7, 12, 36, 2, 13, 17, 26, 1, 31, 11, 18, 14, 6, 8, 33, 0, 4, 19, 10, 3, 27, 16, 38 };

        public static Rect SpineUv(int index)
        {
            int i = ((index % SpineCount) + SpineCount) % SpineCount;
            float w = 1f / SpineColumns, h = 1f / SpineRows;
            // 往內縮半個像素，mipmap 時不會混到隔壁的書背
            return new Rect((i % SpineColumns) * w + w * 0.04f, (i / SpineColumns) * h + h * 0.01f, w * 0.92f, h * 0.98f);
        }

        public static int SpineBaseColor(int index) => SpineBase[((index % SpineCount) + SpineCount) % SpineCount % SpineBase.Length];

        public static Texture2D Spines(ApartmentOwnedAssets owned, System.Random random)
        {
            const int cellW = 32, cellH = 128;
            const int width = cellW * SpineColumns, height = cellH * SpineRows;
            Texture2D tex = NewTexture(owned, "DeptBookSpines", width, height, TextureWrapMode.Clamp);
            var pixels = new Color32[width * height];
            int[] accents = { 29, 0, 9, 25, 30, 4, 10, 24, 35, 22 };
            for (int i = 0; i < SpineCount; i++)
            {
                int cx = (i % SpineColumns) * cellW, cy = (i / SpineColumns) * cellH;
                Color baseColor = PaletteColors[SpineBaseColor(i)];
                Color accent = PaletteColors[accents[random.Next(accents.Length)]];
                if (Mathf.Abs(accent.grayscale - baseColor.grayscale) < 0.18f) accent = baseColor.grayscale > 0.5f ? PaletteColors[26] : PaletteColors[25];
                // 底色加一點上下的明暗（布面、紙面的感覺）
                for (int y = 0; y < cellH; y++)
                {
                    float k = 0.94f + 0.08f * Mathf.Sin(y * 0.11f + i) * 0.5f + 0.03f * (float)random.NextDouble();
                    Color32 row = Shade(baseColor, k);
                    for (int x = 0; x < cellW; x++) pixels[(cy + y) * width + cx + x] = row;
                }
                int style = random.Next(5);
                Color32 a = accent;
                switch (style)
                {
                    case 0: // 上下各兩條細色帶
                        FillRect(pixels, width, height, cx, cy + 10, cx + cellW, cy + 13, a);
                        FillRect(pixels, width, height, cx, cy + 16, cx + cellW, cy + 18, a);
                        FillRect(pixels, width, height, cx, cy + cellH - 18, cx + cellW, cy + cellH - 16, a);
                        FillRect(pixels, width, height, cx, cy + cellH - 13, cx + cellW, cy + cellH - 10, a);
                        break;
                    case 1: // 上半部一個空白的小框（書名的位置，留白）
                        FillRect(pixels, width, height, cx + 5, cy + cellH - 62, cx + cellW - 5, cy + cellH - 22, a);
                        FillRect(pixels, width, height, cx + 7, cy + cellH - 60, cx + cellW - 7, cy + cellH - 24, Shade(accent, 1.12f));
                        break;
                    case 2: // 下面四分之一換顏色（書腰）
                        FillRect(pixels, width, height, cx, cy, cx + cellW, cy + cellH / 4, a);
                        FillRect(pixels, width, height, cx, cy + cellH / 4, cx + cellW, cy + cellH / 4 + 2, Shade(accent, 0.7f));
                        break;
                    case 3: // 中間一塊色塊、上面一個小圓點
                        FillRect(pixels, width, height, cx + 4, cy + 40, cx + cellW - 4, cy + 76, a);
                        for (int y = 0; y < 10; y++)
                            for (int x = 0; x < 10; x++)
                                if ((x - 4.5f) * (x - 4.5f) + (y - 4.5f) * (y - 4.5f) < 20f)
                                    pixels[(cy + cellH - 30 + y) * width + cx + cellW / 2 - 5 + x] = a;
                        break;
                    default: // 一條粗色帶、兩條細線
                        FillRect(pixels, width, height, cx, cy + 86, cx + cellW, cy + 98, a);
                        FillRect(pixels, width, height, cx, cy + 22, cx + cellW, cy + 24, a);
                        FillRect(pixels, width, height, cx, cy + 28, cx + cellW, cy + 30, a);
                        break;
                }
                // 書背兩側的折線（暗一點）
                for (int y = 0; y < cellH; y++)
                {
                    pixels[(cy + y) * width + cx] = Shade(baseColor, 0.72f);
                    pixels[(cy + y) * width + cx + cellW - 1] = Shade(baseColor, 0.72f);
                }
            }
            return Finish(tex, pixels);
        }

        // ---- 書的封面（4 × 4 = 16 種：大圓、色帶、方塊、山的剪影、波浪……沒有文字） ----

        public const int CoverColumns = 4;
        public static int CoverCount => CoverColumns * CoverColumns;

        public static Rect CoverUv(int index)
        {
            int i = ((index % CoverCount) + CoverCount) % CoverCount;
            float s = 1f / CoverColumns;
            return new Rect((i % CoverColumns) * s + s * 0.02f, (i / CoverColumns) * s + s * 0.02f, s * 0.96f, s * 0.96f);
        }

        public static Texture2D Covers(ApartmentOwnedAssets owned, System.Random random)
        {
            const int cell = 96;
            const int size = cell * CoverColumns;
            Texture2D tex = NewTexture(owned, "DeptBookCovers", size, size, TextureWrapMode.Clamp);
            var pixels = new Color32[size * size];
            int[][] schemes =
            {
                new[] { 1, 13, 35 }, new[] { 15, 9, 0 }, new[] { 0, 6, 26 }, new[] { 10, 12, 25 },
                new[] { 36, 31, 15 }, new[] { 4, 17, 0 }, new[] { 9, 18, 5 }, new[] { 14, 15, 0 },
                new[] { 26, 29, 0 }, new[] { 2, 11, 7 }, new[] { 16, 33, 25 }, new[] { 34, 35, 12 },
                // 第 12 種是「白底大圓」的設計：圓不用紅色（白底紅圓看起來像國旗）
                new[] { 14, 0, 15 }, new[] { 3, 26, 1 }, new[] { 12, 24, 0 }, new[] { 7, 4, 1 },
            };
            for (int i = 0; i < CoverCount; i++)
            {
                int ox = (i % CoverColumns) * cell, oy = (i / CoverColumns) * cell;
                Color bg = PaletteColors[schemes[i][0]], c1 = PaletteColors[schemes[i][1]], c2 = PaletteColors[schemes[i][2]];
                int design = i % 6;
                for (int y = 0; y < cell; y++)
                {
                    for (int x = 0; x < cell; x++)
                    {
                        float u = (x + 0.5f) / cell, v = (y + 0.5f) / cell;
                        Color c = bg;
                        switch (design)
                        {
                            case 0: // 大圓和一條水平線
                                if ((u - 0.5f) * (u - 0.5f) + (v - 0.56f) * (v - 0.56f) < 0.09f) c = c1;
                                if (Mathf.Abs(v - 0.22f) < 0.015f && u > 0.15f && u < 0.85f) c = c2;
                                break;
                            case 1: // 斜的色帶
                                if (Mathf.Repeat(u + v * 0.6f, 0.34f) < 0.12f) c = c1;
                                if (v < 0.18f) c = c2;
                                break;
                            case 2: // 重疊的方塊
                                if (u > 0.18f && u < 0.62f && v > 0.30f && v < 0.74f) c = c1;
                                if (u > 0.42f && u < 0.82f && v > 0.18f && v < 0.52f) c = c2;
                                break;
                            case 3: // 山的剪影和太陽
                                if (v < 0.35f + 0.22f * Mathf.Max(0f, 1f - Mathf.Abs(u - 0.4f) * 3f) + 0.12f * Mathf.Max(0f, 1f - Mathf.Abs(u - 0.75f) * 4f)) c = c1;
                                if ((u - 0.72f) * (u - 0.72f) + (v - 0.76f) * (v - 0.76f) < 0.008f) c = c2;
                                break;
                            case 4: // 波浪
                                if (v < 0.42f + 0.05f * Mathf.Sin(u * 18f)) c = c1;
                                if (v < 0.26f + 0.04f * Mathf.Sin(u * 14f + 1f)) c = c2;
                                break;
                            default: // 細格子和一個色塊
                                if (Mathf.Repeat(u * 8f, 1f) < 0.08f || Mathf.Repeat(v * 8f, 1f) < 0.08f) c = Color.Lerp(bg, c1, 0.5f);
                                if (u > 0.30f && u < 0.70f && v > 0.40f && v < 0.80f) c = c2;
                                break;
                        }
                        pixels[(oy + y) * size + ox + x] = c;
                    }
                }
            }
            return Finish(tex, pixels);
        }

        // ---- 包裝紙（可以重複的小花樣；顏色由材質的底色決定，花樣是白色） ----

        /// <summary>細直條紋（一張 = 8 公分）。</summary>
        public static Texture2D WrapStripe(ApartmentOwnedAssets owned)
        {
            const int size = 64;
            Texture2D tex = NewTexture(owned, "DeptWrapStripe", size, size, TextureWrapMode.Repeat);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int m = x % 16;
                    float g = m < 3 ? 1f : (m < 5 ? 0.9f : 0.78f);
                    pixels[y * size + x] = new Color(g, g, g, 1f);
                }
            return Finish(tex, pixels);
        }

        /// <summary>小圓點（一張 = 8 公分，4 × 4 個點，錯開排列）。</summary>
        public static Texture2D WrapDot(ApartmentOwnedAssets owned)
        {
            const int size = 64;
            Texture2D tex = NewTexture(owned, "DeptWrapDot", size, size, TextureWrapMode.Repeat);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int row = y / 16;
                    float cx = (x + (row % 2) * 8) % 16 - 7.5f, cy = y % 16 - 7.5f;
                    float g = cx * cx + cy * cy < 9f ? 1f : 0.76f;
                    pixels[y * size + x] = new Color(g, g, g, 1f);
                }
            return Finish(tex, pixels);
        }

        /// <summary>格子（一張 = 8 公分）。</summary>
        public static Texture2D WrapCheck(ApartmentOwnedAssets owned)
        {
            const int size = 64;
            Texture2D tex = NewTexture(owned, "DeptWrapCheck", size, size, TextureWrapMode.Repeat);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    bool a = (x / 8) % 2 == 0, b = (y / 8) % 2 == 0;
                    float g = a && b ? 1f : (a || b ? 0.88f : 0.74f);
                    pixels[y * size + x] = new Color(g, g, g, 1f);
                }
            return Finish(tex, pixels);
        }

        // ---- 西牆的裝飾牆（發光）、扶手椅上方的抽象畫 ----

        /// <summary>裝飾牆：柔和的大色塊（季節感的暖色、幾個圓和弧），沒有文字。寬 1：高 2。</summary>
        public static Texture2D GraphicWall(ApartmentOwnedAssets owned)
        {
            const int width = 128, height = 256;
            Texture2D tex = NewTexture(owned, "DeptGraphicWall", width, height, TextureWrapMode.Clamp);
            var pixels = new Color32[width * height];
            Color bg = new Color(0.96f, 0.91f, 0.84f);
            Color a = new Color(0.93f, 0.66f, 0.58f), b = new Color(0.86f, 0.75f, 0.52f), c = new Color(0.62f, 0.74f, 0.66f);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float u = (x + 0.5f) / width, v = (y + 0.5f) / height * 2f;
                    Color col = Color.Lerp(bg, Color.white, v * 0.08f);
                    if ((u - 0.38f) * (u - 0.38f) + (v - 1.38f) * (v - 1.38f) < 0.11f) col = a;
                    if ((u - 0.70f) * (u - 0.70f) + (v - 0.92f) * (v - 0.92f) < 0.05f) col = b;
                    float arc = Mathf.Abs(Mathf.Sqrt((u - 0.2f) * (u - 0.2f) + (v - 0.35f) * (v - 0.35f)) - 0.42f);
                    if (arc < 0.025f) col = c;
                    pixels[y * width + x] = col;
                }
            }
            return Finish(tex, pixels);
        }

        /// <summary>抽象畫（寬 3：高 2）：米白底、一大一小兩個重疊的圓、一條地平線。</summary>
        public static Texture2D Picture(ApartmentOwnedAssets owned)
        {
            const int width = 192, height = 128;
            Texture2D tex = NewTexture(owned, "DeptPicture", width, height, TextureWrapMode.Clamp);
            var pixels = new Color32[width * height];
            Color paper = new Color(0.92f, 0.89f, 0.82f), sun = new Color(0.86f, 0.54f, 0.32f), moon = new Color(0.55f, 0.62f, 0.56f), ink = new Color(0.26f, 0.24f, 0.22f);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float u = (x + 0.5f) / width * 1.5f, v = (y + 0.5f) / height;
                    Color col = paper;
                    if ((u - 0.58f) * (u - 0.58f) + (v - 0.55f) * (v - 0.55f) < 0.07f) col = sun;
                    if ((u - 0.92f) * (u - 0.92f) + (v - 0.48f) * (v - 0.48f) < 0.035f) col = Color.Lerp(col, moon, 0.85f);
                    if (Mathf.Abs(v - 0.28f) < 0.006f && u > 0.15f && u < 1.35f) col = ink;
                    if (v < 0.28f && v > 0.12f && u > 0.15f && u < 1.35f) col = Color.Lerp(col, moon, 0.35f);
                    pixels[y * width + x] = col;
                }
            }
            return Finish(tex, pixels);
        }
    }
}
