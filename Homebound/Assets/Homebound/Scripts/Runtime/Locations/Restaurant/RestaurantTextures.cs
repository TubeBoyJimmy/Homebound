using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 餐廳專用的貼圖，全部在執行時用程式畫：格子餐墊、廚房的白色磁磚、菜單板、抽象的掛畫、裝飾盤的花紋、招牌的圖案、
    /// 食物的調色盤、窗外自動販賣機的燈箱。全部是線條、色塊和簡單的圖形：沒有任何文字、數字、標誌、人像。
    /// 建出來的貼圖登記到 <see cref="ApartmentOwnedAssets"/>，地點刪掉時一起釋放。
    /// </summary>
    public static class RestaurantTextures
    {
        static Texture2D NewTexture(ApartmentOwnedAssets owned, string name, int width, int height, TextureWrapMode wrap)
        {
            return owned.Add(new Texture2D(width, height, TextureFormat.RGBA32, true)
            {
                name = name,
                wrapMode = wrap,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
            });
        }

        static Texture2D Finish(Texture2D tex, Color32[] pixels)
        {
            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            return tex;
        }

        static void FillRect(Color32[] pixels, int width, int height, int x0, int y0, int x1, int y1, Color32 color)
        {
            for (int y = Mathf.Max(0, y0); y < Mathf.Min(height, y1); y++)
                for (int x = Mathf.Max(0, x0); x < Mathf.Min(width, x1); x++)
                    pixels[y * width + x] = color;
        }

        static Color32 Lerp(Color32 a, Color32 b, float t) => Color32.Lerp(a, b, Mathf.Clamp01(t));

        // ---- 格子餐墊（紅白格子布）----

        /// <summary>
        /// 紅白格子布（ギンガムチェック）：一張 = 4 × 4 格（材質的 tiling 設每 0.10 公尺一張，每格 2.5 公分）。
        /// 直條、橫條都是半透明的紅，交叉的地方最深；再加一點布紋。可以無縫重複。
        /// </summary>
        public static Texture2D Gingham(ApartmentOwnedAssets owned, System.Random random)
        {
            const int size = 64;
            const int cells = 4;
            Texture2D tex = NewTexture(owned, "RestaurantGingham", size, size, TextureWrapMode.Repeat);
            var pixels = new Color32[size * size];
            var cream = new Color32(240, 232, 214, 255);
            var red = new Color32(176, 46, 44, 255);
            var noise = new ApartmentMaterials.TileNoise(16, 16, random);
            int cell = size / cells;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool column = (x / cell) % 2 == 0;
                    bool row = (y / cell) % 2 == 0;
                    float amount = column && row ? 1f : column || row ? 0.5f : 0f;
                    Color32 c = Lerp(cream, red, amount);
                    // 布紋：斜紋加一點雜訊
                    float weave = ((x + y) % 4 < 2 ? 1f : 0.95f) * (0.95f + 0.08f * noise.Sample((float)x / size, (float)y / size));
                    pixels[y * size + x] = new Color32((byte)(c.r * weave), (byte)(c.g * weave), (byte)(c.b * weave), 255);
                }
            }
            return Finish(tex, pixels);
        }

        // ---- 廚房的白色磁磚 ----

        /// <summary>
        /// 白色的長方形磁磚（15 × 7.5 公分，上下兩排錯開半塊）：一張 = 0.30 × 0.30 公尺（2 塊寬、4 排高），灰階，填縫比較暗。
        /// </summary>
        public static Texture2D SubwayTiles(ApartmentOwnedAssets owned, System.Random random)
        {
            const int size = 256;
            Texture2D tex = NewTexture(owned, "RestaurantSubwayTiles", size, size, TextureWrapMode.Repeat);
            var pixels = new Color32[size * size];
            var noise = new ApartmentMaterials.TileNoise(32, 32, random);
            const int rowHeight = size / 4;
            const int tileWidth = size / 2;
            var tone = new float[16];
            for (int i = 0; i < tone.Length; i++) tone[i] = 0.92f + 0.06f * (float)random.NextDouble();
            for (int y = 0; y < size; y++)
            {
                int row = y / rowHeight;
                int inRow = y % rowHeight;
                int shift = row % 2 == 0 ? 0 : tileWidth / 2;
                for (int x = 0; x < size; x++)
                {
                    int sx = (x + shift) % size;
                    int column = sx / tileWidth;
                    int inTile = sx % tileWidth;
                    float value;
                    if (inRow < 3 || inTile < 3) value = 0.62f; // 填縫
                    else
                    {
                        // 磁磚的邊緣稍微暗一點（倒角），中間有很淡的雜訊
                        float edge = Mathf.Min(Mathf.Min(inRow - 3, rowHeight - inRow), Mathf.Min(inTile - 3, tileWidth - inTile));
                        float bevel = edge < 4 ? 0.90f + 0.025f * edge : 1f;
                        value = tone[(row * 2 + column) % tone.Length] * bevel * (0.97f + 0.05f * noise.Sample((float)x / size, (float)y / size));
                    }
                    byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(value * 255f), 0, 255);
                    pixels[y * size + x] = new Color32(g, g, g, 255);
                }
            }
            return Finish(tex, pixels);
        }

        // ---- 菜單板（黑板）----

        /// <summary>
        /// 菜單板（黑板，寬 3：高 2）：三列，每一列左邊是一個盤子的輪廓（白色的圓）和一副刀叉的輪廓，
        /// 盤子裡是代表那道菜的色塊（黃的橢圓、褐色的圓、橘色的一團），右邊幾條粉筆的橫線（只是線條，不是字）。
        /// 外框的細線和四個角的小花樣。沒有任何文字、數字。
        /// </summary>
        public static Texture2D MenuBoard(ApartmentOwnedAssets owned, System.Random random)
        {
            const int width = 384;
            const int height = 256;
            Texture2D tex = NewTexture(owned, "RestaurantMenuBoard", width, height, TextureWrapMode.Clamp);
            var pixels = new Color32[width * height];
            var noise = new ApartmentMaterials.TileNoise(24, 16, random);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float n = noise.Sample((float)x / width, (float)y / height);
                    byte g = (byte)(34 + n * 12f);
                    pixels[y * width + x] = new Color32((byte)(g - 6), (byte)(g + 8), (byte)(g + 2), 255); // 深綠色的黑板
                }
            }
            var chalk = new Color32(228, 224, 210, 255);
            var egg = new Color32(240, 196, 70, 255);
            var ketchup = new Color32(200, 64, 52, 255);
            var brown = new Color32(132, 82, 52, 255);
            var orange = new Color32(226, 112, 52, 255);
            var green = new Color32(120, 170, 96, 255);
            // 外框
            FillRect(pixels, width, height, 8, 8, width - 8, 11, chalk);
            FillRect(pixels, width, height, 8, height - 11, width - 8, height - 8, chalk);
            FillRect(pixels, width, height, 8, 8, 11, height - 8, chalk);
            FillRect(pixels, width, height, width - 11, 8, width - 8, height - 8, chalk);
            foreach ((int cx, int cy) in new[] { (20, 20), (width - 21, 20), (20, height - 21), (width - 21, height - 21) })
                Disc(pixels, width, height, cx, cy, 4f, chalk);
            // 上面一條波浪的粉筆線（裝飾）
            for (int x = 40; x < width - 40; x++)
            {
                int y = height - 34 + Mathf.RoundToInt(3f * Mathf.Sin(x * 0.12f));
                FillRect(pixels, width, height, x, y, x + 1, y + 2, chalk);
            }
            // 三列：盤子＋刀叉＋代表那道菜的色塊＋橫線
            for (int row = 0; row < 3; row++)
            {
                int cy = height - 80 - row * 64;
                int cx = 60;
                Ring(pixels, width, height, cx, cy, 24f, 2.2f, chalk);
                if (row == 0)
                {
                    Ellipse(pixels, width, height, cx, cy, 15f, 9f, egg);
                    for (int k = -10; k <= 10; k++) FillRect(pixels, width, height, cx + k, cy + Mathf.RoundToInt(2.5f * Mathf.Sin(k * 0.8f)), cx + k + 1, cy + Mathf.RoundToInt(2.5f * Mathf.Sin(k * 0.8f)) + 2, ketchup);
                }
                else if (row == 1)
                {
                    Ellipse(pixels, width, height, cx - 3, cy + 2, 11f, 9f, brown);
                    Disc(pixels, width, height, cx + 10, cy - 8, 3.5f, orange);
                    Disc(pixels, width, height, cx + 13, cy + 3, 3.5f, green);
                }
                else
                {
                    Ellipse(pixels, width, height, cx, cy, 14f, 11f, orange);
                    Disc(pixels, width, height, cx - 5, cy + 3, 2.5f, green);
                    Disc(pixels, width, height, cx + 6, cy - 2, 2.5f, green);
                }
                // 刀叉的輪廓（在盤子的兩側）
                FillRect(pixels, width, height, cx - 36, cy - 20, cx - 33, cy + 10, chalk);
                for (int t = 0; t < 3; t++) FillRect(pixels, width, height, cx - 39 + t * 3, cy + 10, cx - 38 + t * 3, cy + 20, chalk);
                FillRect(pixels, width, height, cx + 33, cy - 20, cx + 36, cy + 20, chalk);
                FillRect(pixels, width, height, cx + 36, cy + 4, cx + 38, cy + 20, chalk);
                // 橫線（長度隨機，像一行一行的說明，但只是線條）
                int left = 120;
                int length = 110 + random.Next(0, 110);
                FillRect(pixels, width, height, left, cy + 8, left + length, cy + 12, chalk);
                FillRect(pixels, width, height, left, cy - 6, left + 60 + random.Next(0, 80), cy - 4, chalk);
                // 右邊一小塊色塊（代表價格的位置，但不是數字）
                Color32 accent = row == 0 ? egg : row == 1 ? brown : orange;
                FillRect(pixels, width, height, width - 64, cy - 4, width - 36, cy + 8, accent);
            }
            return Finish(tex, pixels);
        }

        // ---- 抽象的掛畫 ----

        /// <summary>
        /// 三張抽象的掛畫（左右並排，每張是直的 3：4）：第一張是桌上的幾個圓和弧（像碗盤的靜物，但只是幾何圖形）、
        /// 第二張是幾條橫帶和一個圓（夕陽）、第三張是重疊的長方形和一條細線。沒有文字、沒有人物。
        /// </summary>
        public static Texture2D Pictures(ApartmentOwnedAssets owned)
        {
            const int one = 96;
            const int count = 3;
            const int width = one * count;
            const int height = 128;
            Texture2D tex = NewTexture(owned, "RestaurantPictures", width, height, TextureWrapMode.Clamp);
            var pixels = new Color32[width * height];
            var paper = new Color32(236, 226, 204, 255);
            var rust = new Color32(176, 84, 52, 255);
            var ochre = new Color32(216, 162, 72, 255);
            var olive = new Color32(108, 120, 72, 255);
            var navy = new Color32(48, 62, 92, 255);
            var ink = new Color32(52, 44, 40, 255);
            var blush = new Color32(220, 170, 144, 255);
            const float aspect = (float)height / one;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int index = x / one;
                    float u = (x - index * one + 0.5f) / one;
                    float v = (y + 0.5f) / height;
                    Color32 c = paper;
                    if (index == 0)
                    {
                        if (v < 0.30f) c = olive; // 桌面
                        if (Mathf.Abs(v - 0.30f) < 0.006f) c = ink;
                        float bx = u - 0.36f, by = (v - 0.30f) * aspect;
                        if (by > 0f && bx * bx + by * by < 0.20f * 0.20f) c = rust; // 半圓（碗）
                        float ox = u - 0.70f, oy = (v - 0.44f) * aspect;
                        if (ox * ox + oy * oy < 0.12f * 0.12f) c = ochre; // 圓（果實）
                        float px = u - 0.50f, py = (v - 0.74f) * aspect;
                        if (px * px + py * py < 0.10f * 0.10f) c = blush;
                    }
                    else if (index == 1)
                    {
                        if (v < 0.22f) c = navy;
                        else if (v < 0.34f) c = olive;
                        else if (v < 0.40f) c = rust;
                        float sx = u - 0.52f, sy = (v - 0.62f) * aspect;
                        if (sx * sx + sy * sy < 0.18f * 0.18f) c = ochre;
                        if (Mathf.Abs(v - 0.40f) < 0.005f) c = ink;
                    }
                    else
                    {
                        if (u > 0.14f && u < 0.62f && v > 0.18f && v < 0.66f) c = navy;
                        if (u > 0.38f && u < 0.86f && v > 0.40f && v < 0.84f) c = rust;
                        if (u > 0.38f && u < 0.62f && v > 0.40f && v < 0.66f) c = blush;
                        if (Mathf.Abs(u - 0.26f) < 0.006f && v > 0.08f && v < 0.92f) c = ink;
                    }
                    pixels[y * width + x] = c;
                }
            }
            return Finish(tex, pixels);
        }

        /// <summary>第 index 張掛畫在貼圖上的範圍（0–2）。</summary>
        public static Rect PictureUv(int index)
        {
            const float w = 1f / 3f;
            return new Rect(index * w + 0.004f, 0f, w - 0.008f, 1f);
        }

        // ---- 裝飾盤的花紋 ----

        /// <summary>
        /// 掛在牆上的裝飾盤（飾り皿）的花紋：三種，左右並排，每種是一個圓（alpha 是圓形，搭配裁切的材質）：
        /// 藍色的同心圓和一圈小點、綠色的放射狀花瓣、紅褐色的格子和一圈邊。沒有文字、沒有人物。
        /// </summary>
        public static Texture2D DecoPlates(ApartmentOwnedAssets owned)
        {
            const int one = 128;
            const int count = 3;
            const int width = one * count;
            Texture2D tex = NewTexture(owned, "RestaurantDecoPlates", width, one, TextureWrapMode.Clamp);
            var pixels = new Color32[width * one];
            var porcelain = new Color32(244, 242, 236, 255);
            var cobalt = new Color32(46, 74, 140, 255);
            var sage = new Color32(92, 132, 96, 255);
            var terra = new Color32(170, 84, 56, 255);
            var gold = new Color32(196, 160, 84, 255);
            for (int y = 0; y < one; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int index = x / one;
                    float dx = (x - index * one + 0.5f) / one - 0.5f;
                    float dy = (y + 0.5f) / one - 0.5f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r > 0.5f)
                    {
                        pixels[y * width + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }
                    float angle = Mathf.Atan2(dy, dx);
                    Color32 c = porcelain;
                    if (index == 0)
                    {
                        if (Mathf.Abs(r - 0.46f) < 0.02f || Mathf.Abs(r - 0.30f) < 0.012f || r < 0.06f) c = cobalt;
                        float dots = Mathf.Repeat(angle / (Mathf.PI * 2f) * 18f, 1f);
                        if (Mathf.Abs(r - 0.38f) < 0.025f && Mathf.Abs(dots - 0.5f) < 0.18f) c = cobalt;
                    }
                    else if (index == 1)
                    {
                        float petal = Mathf.Abs(Mathf.Sin(angle * 4f));
                        if (r < 0.10f + 0.20f * petal && r > 0.06f) c = sage;
                        if (r < 0.05f) c = gold;
                        if (Mathf.Abs(r - 0.45f) < 0.025f) c = sage;
                    }
                    else
                    {
                        bool grid = Mathf.Repeat((dx + 0.5f) * 10f, 1f) < 0.18f || Mathf.Repeat((dy + 0.5f) * 10f, 1f) < 0.18f;
                        if (r < 0.32f && grid) c = terra;
                        if (Mathf.Abs(r - 0.40f) < 0.035f) c = terra;
                        if (Mathf.Abs(r - 0.47f) < 0.012f) c = gold;
                    }
                    pixels[y * width + x] = c;
                }
            }
            return Finish(tex, pixels);
        }

        /// <summary>第 index 個裝飾盤的花紋在貼圖上的範圍（0–2）。</summary>
        public static Rect DecoPlateUv(int index)
        {
            const float w = 1f / 3f;
            return new Rect(index * w, 0f, w, 1f);
        }

        // ---- 招牌的圖案 ----

        /// <summary>
        /// 招牌（橫的木板，寬 3：高 1）：深色的木底、金色的細框，中間一個盤子（圓）和交叉的刀叉，兩邊各一串葉子的弧線。沒有文字。
        /// </summary>
        public static Texture2D Signboard(ApartmentOwnedAssets owned, System.Random random)
        {
            const int width = 384;
            const int height = 128;
            Texture2D tex = NewTexture(owned, "RestaurantSignboard", width, height, TextureWrapMode.Clamp);
            var pixels = new Color32[width * height];
            var grain = new ApartmentMaterials.TileNoise(6, 24, random);
            var woodDark = new Color32(66, 40, 26, 255);
            var woodLight = new Color32(96, 60, 38, 255);
            var gold = new Color32(214, 176, 96, 255);
            var cream = new Color32(236, 222, 190, 255);
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = Lerp(woodDark, woodLight, grain.Sample((float)x / width, (float)y / height));
            // 金色的細框
            FillRect(pixels, width, height, 6, 6, width - 6, 9, gold);
            FillRect(pixels, width, height, 6, height - 9, width - 6, height - 6, gold);
            FillRect(pixels, width, height, 6, 6, 9, height - 6, gold);
            FillRect(pixels, width, height, width - 9, 6, width - 6, height - 6, gold);
            // 中間的盤子和交叉的刀叉
            int cx = width / 2, cy = height / 2;
            Disc(pixels, width, height, cx, cy, 34f, cream);
            Ring(pixels, width, height, cx, cy, 34f, 2.5f, gold);
            Ring(pixels, width, height, cx, cy, 24f, 1.5f, gold);
            Line(pixels, width, height, cx - 30, cy - 30, cx + 30, cy + 30, 2.6f, gold);
            Line(pixels, width, height, cx + 30, cy - 30, cx - 30, cy + 30, 2.6f, gold);
            Disc(pixels, width, height, cx - 30, cy + 30, 5f, gold); // 湯匙的頭
            for (int t = -1; t <= 1; t++) Line(pixels, width, height, cx + 26 + t * 3, cy + 26 - t * 3, cx + 36 + t * 3, cy + 36 - t * 3, 1.2f, gold); // 叉子的齒
            // 兩邊的葉子串（弧線上的小橢圓）
            foreach (int side in new[] { -1, 1 })
            {
                for (int k = 0; k < 7; k++)
                {
                    float t = k / 6f;
                    float lx = cx + side * (52f + 70f * t);
                    float ly = cy - 18f + 36f * Mathf.Sin(t * Mathf.PI * 0.5f) - 10f * t;
                    Ellipse(pixels, width, height, Mathf.RoundToInt(lx), Mathf.RoundToInt(ly), 7f, 3.2f, gold);
                }
            }
            return Finish(tex, pixels);
        }

        // ---- 食物的調色盤 ----

        /// <summary>食物調色盤的顏色（索引見 <see cref="RestaurantDishMeshes"/>）。</summary>
        public static readonly Color[] FoodColors =
        {
            new Color(0.97f, 0.76f, 0.24f), // 0 蛋皮的黃
            new Color(0.74f, 0.09f, 0.07f), // 1 番茄醬的紅
            new Color(0.20f, 0.46f, 0.13f), // 2 巴西里的綠
            new Color(0.48f, 0.72f, 0.28f), // 3 生菜的淺綠
            new Color(0.86f, 0.16f, 0.10f), // 4 番茄的紅
            new Color(0.40f, 0.22f, 0.11f), // 5 漢堡排的褐
            new Color(0.22f, 0.09f, 0.04f), // 6 多蜜醬汁的深褐
            new Color(0.94f, 0.46f, 0.12f), // 7 紅蘿蔔的橘
            new Color(0.16f, 0.38f, 0.12f), // 8 綠花椰的綠
            new Color(0.93f, 0.80f, 0.46f), // 9 薯條的淡黃
            new Color(0.98f, 0.84f, 0.28f), // 10 玉米的黃
            new Color(0.86f, 0.34f, 0.12f), // 11 拿坡里麵的橘紅
            new Color(0.22f, 0.56f, 0.16f), // 12 青椒的綠
            new Color(0.74f, 0.33f, 0.26f), // 13 香腸的紅褐
            new Color(0.93f, 0.89f, 0.78f), // 14 洋蔥的白
            new Color(0.98f, 0.92f, 0.66f), // 15 起司粉的淡黃
            // 第八批：客人桌上的其他餐點、配菜、飲料、甜點（RestaurantMealPieces）
            new Color(0.96f, 0.95f, 0.90f), // 16 白飯
            new Color(0.86f, 0.40f, 0.18f), // 17 番茄炒飯（蛋包飯切開的裡面）
            new Color(0.50f, 0.30f, 0.10f), // 18 咖哩
            new Color(0.36f, 0.19f, 0.06f), // 19 咖哩（深）
            new Color(0.95f, 0.82f, 0.48f), // 20 馬鈴薯
            new Color(0.40f, 0.21f, 0.12f), // 21 燉牛肉的肉塊
            new Color(0.74f, 0.14f, 0.18f), // 22 福神漬（紅色的醬菜）
            new Color(0.87f, 0.60f, 0.24f), // 23 炸的麵衣
            new Color(0.70f, 0.44f, 0.15f), // 24 炸的麵衣（深）
            new Color(0.90f, 0.30f, 0.16f), // 25 蝦尾
            new Color(0.84f, 0.92f, 0.64f), // 26 高麗菜絲
            new Color(0.98f, 0.88f, 0.30f), // 27 檸檬
            new Color(0.96f, 0.93f, 0.78f), // 28 塔塔醬
            new Color(0.93f, 0.72f, 0.33f), // 29 焗烤的起司
            new Color(0.60f, 0.36f, 0.13f), // 30 焗烤的焦色
            new Color(0.97f, 0.94f, 0.85f), // 31 白醬
            new Color(0.97f, 0.85f, 0.50f), // 32 玉米濃湯
            new Color(0.85f, 0.62f, 0.30f), // 33 麵包丁
            new Color(0.92f, 0.86f, 0.70f), // 34 沙拉醬
            new Color(0.38f, 0.60f, 0.24f), // 35 小黃瓜
            new Color(0.80f, 0.52f, 0.22f), // 36 小餐包
            new Color(0.13f, 0.07f, 0.04f), // 37 咖啡
            new Color(0.52f, 0.22f, 0.06f), // 38 紅茶
            new Color(0.96f, 0.56f, 0.10f), // 39 柳橙汁
            new Color(0.62f, 0.30f, 0.09f), // 40 冰紅茶
            new Color(0.98f, 0.84f, 0.44f), // 41 布丁
            new Color(0.40f, 0.15f, 0.04f), // 42 焦糖
            new Color(0.98f, 0.97f, 0.93f), // 43 鮮奶油
            new Color(0.97f, 0.94f, 0.83f), // 44 香草冰淇淋
            new Color(0.88f, 0.70f, 0.40f), // 45 威化餅
            new Color(0.78f, 0.06f, 0.10f), // 46 櫻桃
            new Color(0.34f, 0.15f, 0.07f), // 47 盤子上剩下的醬汁
            new Color(0.64f, 0.12f, 0.08f), // 48 盤子上剩下的番茄醬
            new Color(0.80f, 0.36f, 0.12f), // 49 盤子上剩下的拿坡里醬
            new Color(0.80f, 0.62f, 0.36f), // 50 碎屑
            new Color(0.36f, 0.22f, 0.12f), // 51 杯底的咖啡漬
            new Color(0.97f, 0.97f, 0.95f), // 52 湯匙上的白（奶精）
            new Color(0.96f, 0.80f, 0.40f), // 53 蛋糕體
            new Color(0.85f, 0.10f, 0.15f), // 54 草莓
            new Color(0.30f, 0.16f, 0.08f), // 55 巧克力
            new Color(0.95f, 0.92f, 0.74f), // 56 奶油
        };

        /// <summary>食物調色盤一邊有幾格（2026-12-10 從 4 格加到 8 格：多了第八批的餐點和飲料的顏色；原本的 16 個顏色索引不變）。</summary>
        public const int FoodCells = 8;

        /// <summary>食物調色盤上第 index 個顏色的 UV（格子正中間）。</summary>
        public static Vector2 FoodUv(int index)
        {
            int i = Mathf.Clamp(index, 0, FoodCells * FoodCells - 1);
            return new Vector2((i % FoodCells + 0.5f) / FoodCells, (i / FoodCells + 0.5f) / FoodCells);
        }

        public static Texture2D FoodPalette(ApartmentOwnedAssets owned)
        {
            const int cell = 8;
            const int size = FoodCells * cell;
            var tex = owned.Add(new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "RestaurantFoodPalette",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point,
            });
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int index = (y / cell) * FoodCells + x / cell;
                    pixels[y * size + x] = index < FoodColors.Length ? FoodColors[index] : Color.magenta;
                }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }

        // ---- 窗外自動販賣機的燈箱 ----

        /// <summary>自動販賣機的燈箱（發光）：白底上三排小色塊（代表樣品），沒有品牌、沒有文字。</summary>
        public static Texture2D Vending(ApartmentOwnedAssets owned, System.Random random)
        {
            const int width = 96;
            const int height = 128;
            Texture2D tex = NewTexture(owned, "RestaurantVending", width, height, TextureWrapMode.Clamp);
            var pixels = new Color32[width * height];
            var back = new Color32(236, 240, 244, 255);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = back;
            Color32[] colors =
            {
                new Color32(196, 70, 60, 255), new Color32(70, 120, 180, 255), new Color32(226, 186, 70, 255), new Color32(88, 150, 96, 255),
                new Color32(60, 60, 66, 255), new Color32(222, 130, 60, 255), new Color32(150, 110, 170, 255), new Color32(240, 240, 236, 255),
            };
            for (int row = 0; row < 3; row++)
            {
                int y0 = 14 + row * 38;
                FillRect(pixels, width, height, 6, y0 - 5, width - 6, y0 - 3, new Color32(150, 156, 164, 255));
                for (int col = 0; col < 6; col++)
                {
                    int x0 = 9 + col * 14;
                    FillRect(pixels, width, height, x0, y0, x0 + 9, y0 + 24, colors[random.Next(colors.Length)]);
                }
            }
            return Finish(tex, pixels);
        }

        // ---- 畫圖的小工具（每個像素取 4 個樣本，邊緣平滑一點）----

        static void Plot(Color32[] pixels, int width, int height, int x, int y, Color32 color, float coverage)
        {
            if (x < 0 || y < 0 || x >= width || y >= height || coverage <= 0f) return;
            int i = y * width + x;
            pixels[i] = Lerp(pixels[i], color, coverage);
        }

        static void Shape(Color32[] pixels, int width, int height, int x0, int y0, int x1, int y1, System.Func<float, float, bool> inside, Color32 color)
        {
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    int hits = 0;
                    for (int s = 0; s < 4; s++)
                        if (inside(x + 0.25f + 0.5f * (s % 2), y + 0.25f + 0.5f * (s / 2))) hits++;
                    Plot(pixels, width, height, x, y, color, hits / 4f);
                }
            }
        }

        static void Disc(Color32[] pixels, int width, int height, int cx, int cy, float r, Color32 color)
        {
            int e = Mathf.CeilToInt(r) + 1;
            Shape(pixels, width, height, cx - e, cy - e, cx + e, cy + e, (x, y) => (x - cx) * (x - cx) + (y - cy) * (y - cy) < r * r, color);
        }

        static void Ellipse(Color32[] pixels, int width, int height, int cx, int cy, float rx, float ry, Color32 color)
        {
            int ex = Mathf.CeilToInt(rx) + 1, ey = Mathf.CeilToInt(ry) + 1;
            Shape(pixels, width, height, cx - ex, cy - ey, cx + ex, cy + ey, (x, y) =>
            {
                float dx = (x - cx) / rx, dy = (y - cy) / ry;
                return dx * dx + dy * dy < 1f;
            }, color);
        }

        static void Ring(Color32[] pixels, int width, int height, int cx, int cy, float r, float half, Color32 color)
        {
            int e = Mathf.CeilToInt(r + half) + 1;
            Shape(pixels, width, height, cx - e, cy - e, cx + e, cy + e, (x, y) =>
            {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                return Mathf.Abs(d - r) < half;
            }, color);
        }

        static void Line(Color32[] pixels, int width, int height, int ax, int ay, int bx, int by, float half, Color32 color)
        {
            int x0 = Mathf.Min(ax, bx) - Mathf.CeilToInt(half) - 1, x1 = Mathf.Max(ax, bx) + Mathf.CeilToInt(half) + 1;
            int y0 = Mathf.Min(ay, by) - Mathf.CeilToInt(half) - 1, y1 = Mathf.Max(ay, by) + Mathf.CeilToInt(half) + 1;
            var a = new Vector2(ax, ay);
            var b = new Vector2(bx, by);
            Vector2 ab = b - a;
            float length2 = Mathf.Max(ab.sqrMagnitude, 1e-4f);
            Shape(pixels, width, height, x0, y0, x1, y1, (x, y) =>
            {
                var p = new Vector2(x, y);
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / length2);
                return (p - (a + ab * t)).sqrMagnitude < half * half;
            }, color);
        }
    }
}
