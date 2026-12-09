using System.Threading.Tasks;
using UnityEngine;
using N = Homebound.Runtime.Locations.BeachNoise;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 海邊的貼圖（全部用程式產生，可以無縫重複）：木棧道的床板、沙、石砌的護岸、木紋、黑松的樹皮和針葉、林床、海面的細波紋、貝殼。
    /// 大張的貼圖一排一排平行算（<see cref="BeachNoise"/> 的函式都可以在背景執行緒用）。
    /// 顏色的貼圖是 sRGB、法線貼圖是線性（RGB = 法線 × 0.5 + 0.5）。每張的實際大小（公尺）寫在註解裡，材質的 tiling 照它設。
    /// </summary>
    public static class BeachTextures
    {
        // ---- 木棧道的床板 ----

        /// <summary>床板一張的實際大小：1.25 公尺見方（10 片 12 公分的板 + 5 公釐的縫；根太每 41.7 公分一支）。</summary>
        public const float DeckTileMeters = 1.25f;
        const int DeckBoards = 10;
        const int DeckJoists = 3;

        /// <summary>
        /// 床板的顏色和高度（同一份配置）：橫向是一片一片的板（u = 世界 x），每片的顏色、風化的程度不一樣（灰褐到帶紅的褐色），
        /// 沿著板長的木紋、板和板之間 5 公釐的暗縫、一半的板子中間有接縫、根太上每片兩顆不鏽鋼螺絲（周圍一圈淡淡的鏽水痕）。
        /// </summary>
        public static void Deck(int seed, int size, out Color32[] albedo, out float[] height)
        {
            var a = new Color32[size * size];
            var h = new float[size * size];
            float pxPerMeter = size / DeckTileMeters;
            float pitch = size / (float)DeckBoards;
            float gap = BeachSpec.DeckBoardGap * pxPerMeter;
            float boardW = pitch - gap;
            float screwR = 0.0035f * pxPerMeter;
            float screwInset = 0.024f * pxPerMeter;
            Parallel.For(0, size, y =>
            {
                float v = y;
                for (int x = 0; x < size; x++)
                {
                    int board = (int)(x / pitch);
                    float inBoard = x - board * pitch;
                    float tone = N.Hash(board, 0, seed);
                    float red = N.Hash(board, 1, seed);
                    float gray = N.Hash(board, 2, seed);
                    bool hasJoint = N.Hash(board, 3, seed) > 0.5f;
                    float jointY = N.Hash(board, 4, seed) * size;
                    float dj = hasJoint ? Mathf.Abs(Mathf.Repeat(v - jointY + size / 2f, size) - size / 2f) : 999f;
                    int segment = hasJoint && Mathf.Repeat(v - jointY, size) < size / 2f ? 1 : 0;
                    float segTone = N.Hash(board, 10 + segment, seed);

                    // 木紋：沿著板長（v）的細長條紋，偶爾彎一下（x 方向不用重複：每片板子是自己的亂數）
                    float fu = inBoard / boardW;
                    float wobble = N.Value(fu * 3f, v / size * 6f, 64, 6, seed + board * 13) * 4f;
                    float grain = N.Value((inBoard + wobble) * 0.9f, v / size * 9f, 4096, 9, seed + 101 + board);
                    float fine = N.Value((inBoard + wobble) * 3.2f, v / size * 40f, 4096, 40, seed + 202 + board);
                    float mottle = N.Fbm(x / (float)size, v / size, 4, 3, seed + 303);

                    // 板子的底色：灰褐（風化）到帶紅的褐色（比較新）
                    float baseR = 0.60f + 0.10f * red - 0.08f * gray;
                    float baseG = 0.50f + 0.04f * red - 0.02f * gray;
                    float baseB = 0.40f - 0.02f * red + 0.03f * gray;
                    float k = 0.80f + 0.22f * tone + 0.08f * segTone + (grain - 0.5f) * 0.20f + (fine - 0.5f) * 0.10f + (mottle - 0.5f) * 0.10f;
                    float r = baseR * k, g = baseG * k, b = baseB * k;
                    float hh = (grain - 0.5f) * 0.05f + (fine - 0.5f) * 0.03f;

                    if (inBoard >= boardW)
                    {
                        // 縫：暗的深溝
                        r = 0.07f; g = 0.06f; b = 0.05f;
                        hh = -1f;
                    }
                    else
                    {
                        // 板的邊緣（圓角）稍暗、稍低；板面中間微微拱起
                        float edge = Mathf.Min(inBoard, boardW - inBoard);
                        float round = N.Smooth(0f, 4f, edge);
                        float shade = 0.78f + 0.22f * round;
                        r *= shade; g *= shade; b *= shade;
                        hh += 0.04f * (1f - 4f * (fu - 0.5f) * (fu - 0.5f)) - (1f - round) * 0.25f;
                        // 接縫（3 公釐）
                        if (dj < 2.5f)
                        {
                            float jk = N.Smooth(0.5f, 2.5f, dj);
                            float js = 0.25f + 0.75f * jk;
                            r *= js; g *= js; b *= js;
                            hh = Mathf.Lerp(-0.8f, hh, jk);
                        }
                        // 螺絲：根太的位置，每片板兩顆
                        for (int j = 0; j < DeckJoists; j++)
                        {
                            float jy = (j + 0.5f) * size / DeckJoists;
                            float dy = Mathf.Abs(Mathf.Repeat(v - jy + size / 2f, size) - size / 2f);
                            if (dy > screwR * 4f) continue;
                            for (int side = 0; side < 2; side++)
                            {
                                float dx = inBoard - (side == 0 ? screwInset : boardW - screwInset);
                                float d = Mathf.Sqrt(dx * dx + dy * dy);
                                if (d < screwR * 3.2f)
                                {
                                    float stain = 1f - N.Smooth(screwR, screwR * 3.2f, d);
                                    r *= 1f - 0.25f * stain; g *= 1f - 0.30f * stain; b *= 1f - 0.32f * stain;
                                }
                                if (d < screwR)
                                {
                                    float metal = 0.42f + 0.1f * N.Hash(board, j, seed + 77);
                                    r = metal; g = metal * 0.98f; b = metal * 0.95f;
                                    hh = -0.25f;
                                }
                            }
                        }
                    }
                    a[y * size + x] = N.Rgb(r, g, b);
                    h[y * size + x] = hh;
                }
            });
            albedo = a;
            height = h;
        }

        // ---- 沙 ----

        /// <summary>沙一張的實際大小：2 公尺見方。</summary>
        public const float SandTileMeters = 2f;

        /// <summary>
        /// 乾的沙：米灰色的細沙，一粒一粒的顏色不同（石英的淡色、帶粉的長石、深色的礦物、零星的白色貝殼碎片），大塊的明暗斑駁；
        /// 風吹出來的波紋（風紋，波長約 9 公分、斜的、有點彎）：波峰稍亮、波谷聚著深色的細砂（真的海灘也是這樣）。
        /// 高度：風紋（前面陡、後面緩）＋沙粒的凹凸。
        /// </summary>
        public static void Sand(int seed, int size, out Color32[] albedo, out float[] height)
        {
            var a = new Color32[size * size];
            var h = new float[size * size];
            // 風紋的方向：每張 (20, 7) 個波，可以無縫重複；波長 2 / √(20² + 7²) ≈ 9.4 公分
            const float kx = 20f, ky = 7f;
            Parallel.For(0, size, y =>
            {
                float v = y / (float)size;
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float bend = (N.Fbm(u, v, 3, 3, seed + 5) - 0.5f) * 2.4f;
                    float phase = (u * kx + v * ky + bend) * Mathf.PI * 2f;
                    float ripple = Mathf.Sin(phase) + 0.35f * Mathf.Sin(2f * phase + 0.9f);
                    // 有的地方風紋清楚、有的地方被踩平、被吹散（一片一片的）
                    ripple *= 0.15f + 0.85f * N.Smooth(0.35f, 0.75f, N.Fbm(u, v, 2, 3, seed + 9));

                    float grain = N.Hash(x, y, seed);
                    float grain2 = N.Hash(x * 3 + 1, y * 7 + 2, seed + 1);
                    float mottle = N.Fbm(u, v, 4, 4, seed + 11);
                    float r, g, b;
                    if (grain < 0.08f) { r = 0.47f; g = 0.45f; b = 0.43f; }        // 深色的礦物
                    else if (grain < 0.16f) { r = 0.86f; g = 0.70f; b = 0.60f; }   // 帶粉的長石
                    else if (grain > 0.992f) { r = 0.97f; g = 0.95f; b = 0.91f; }  // 白色的貝殼碎片
                    else { r = 0.80f + 0.08f * grain2; g = 0.73f + 0.07f * grain2; b = 0.60f + 0.06f * grain2; }
                    float shade = 0.90f + (mottle - 0.5f) * 0.16f;
                    float trough = N.Clamp01(-ripple * 0.8f);
                    shade *= 1f - 0.08f * trough * trough;
                    shade *= 1f + 0.03f * N.Clamp01(ripple);
                    a[y * size + x] = N.Rgb(r * shade, g * shade, b * shade);
                    float bump = N.Value(x * 0.5f, y * 0.5f, size / 2, size / 2, seed + 21);
                    h[y * size + x] = ripple * 0.30f + (grain2 - 0.5f) * 0.35f + (bump - 0.5f) * 0.3f;
                }
            });
            albedo = a;
            height = h;
        }

        // ---- 石砌的護岸 ----

        /// <summary>石砌一張的實際大小：橫 2 公尺、高 1.4 公尺（石頭 25–45 公分的安山岩，石縫是凹進去的灰泥；下面三成被浪打濕、偏暗偏綠）。</summary>
        public const float StoneTileWidth = 2f;
        public const float StoneTileHeight = 1.4f;

        public static void Stone(int seed, int size, out Color32[] albedo, out float[] height)
        {
            var a = new Color32[size * size];
            var h = new float[size * size];
            const int cellsX = 6, cellsY = 5;
            Parallel.For(0, size, y =>
            {
                float v01 = y / (float)size;
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size * cellsX, v = v01 * cellsY;
                    float d1 = N.Cells(u, v, cellsX, cellsY, seed, out float edge, out float id);
                    float rough = N.Fbm(x / (float)size, v01, 16, 3, seed + 3);
                    float tone = 0.62f + 0.22f * id + (rough - 0.5f) * 0.18f;
                    float warm = N.Hash((int)(id * 1000f), 1, seed + 5);
                    float r = tone * (0.98f + 0.06f * warm), g = tone * (0.93f + 0.03f * warm), b = tone * (0.86f - 0.02f * warm);
                    float mortar = 1f - N.Smooth(0.03f, 0.10f, edge);
                    if (mortar > 0f)
                    {
                        float m = 0.50f + 0.06f * rough;
                        r = Mathf.Lerp(r, m, mortar); g = Mathf.Lerp(g, m * 0.98f, mortar); b = Mathf.Lerp(b, m * 0.95f, mortar);
                    }
                    float wet = 1f - N.Smooth(0.0f, 0.32f, v01);
                    r *= 1f - 0.34f * wet; g *= 1f - 0.24f * wet; b *= 1f - 0.32f * wet;
                    a[y * size + x] = N.Rgb(r, g, b);
                    h[y * size + x] = N.Smooth(0.02f, 0.2f, edge) * 0.9f + (rough - 0.5f) * 0.25f - (1f - Mathf.Min(d1, 1f)) * 0.05f;
                }
            });
            albedo = a;
            height = h;
        }

        // ---- 木紋 ----

        /// <summary>
        /// 木紋（一張 = 1 公尺）：沿著 u（vertical = false：扶手、封邊板、長椅的木條）或 v（vertical = true：柱子）的細長條紋。
        /// 灰階，由材質的顏色上色。
        /// </summary>
        public static Color32[] WoodGrain(int seed, int size, bool vertical)
        {
            var p = new Color32[size * size];
            Parallel.For(0, size, y =>
            {
                for (int x = 0; x < size; x++)
                {
                    int along = vertical ? y : x, across = vertical ? x : y;
                    float wave = N.Value(along / (float)size * 4f, across / (float)size * 24f, 4, 24, seed) * 5f;
                    float grain = 0.84f + 0.10f * Mathf.Sin(across * Mathf.PI * 2f * 36f / size + wave) + (N.Hash(x, y, seed + 1) - 0.5f) * 0.06f;
                    grain += (N.Value(along / (float)size * 2f, across / (float)size * 90f, 2, 90, seed + 3) - 0.5f) * 0.08f;
                    p[y * size + x] = N.Rgb(grain, grain, grain);
                }
            });
            return p;
        }

        // ---- 黑松 ----

        /// <summary>黑松的樹皮（一張 = 1 公尺）：灰黑、厚、縱向裂開的龜甲狀樹皮 [K1]：一塊一塊直長的樹皮片，裂縫深、帶一點紅褐。</summary>
        public static void Bark(int seed, int size, out Color32[] albedo, out float[] height)
        {
            var a = new Color32[size * size];
            var h = new float[size * size];
            const int cellsX = 16, cellsY = 3;
            Parallel.For(0, size, y =>
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size * cellsX, v = y / (float)size * cellsY;
                    N.Cells(u, v, cellsX, cellsY, seed, out float edge, out float id);
                    float rough = N.Fbm(x / (float)size, y / (float)size, 8, 3, seed + 2);
                    float flake = N.Fbm(x / (float)size, y / (float)size, 32, 2, seed + 4);
                    float plate = N.Smooth(0.008f, 0.06f, edge);
                    float tone = (0.25f + 0.07f * id + (rough - 0.5f) * 0.10f + (flake - 0.5f) * 0.08f) * (0.55f + 0.45f * plate);
                    float r = tone * 1.04f + (1f - plate) * 0.03f, g = tone * 0.96f, b = tone * 0.92f;
                    a[y * size + x] = N.Rgb(r, g, b);
                    h[y * size + x] = plate * 0.8f + (rough - 0.5f) * 0.25f + (flake - 0.5f) * 0.15f;
                }
            });
            albedo = a;
            height = h;
        }

        /// <summary>黑松的針葉叢（一張 = 0.6 公尺）：很多細長的針葉（6–18 公分 [K1]），深綠帶一點黃綠的尖端，空隙暗。灰綠，由材質上色。</summary>
        public static Color32[] Needles(int seed, int size)
        {
            var p = new Color32[size * size];
            var lum = new float[size * size];
            for (int i = 0; i < lum.Length; i++) lum[i] = 0.25f;
            var random = new System.Random(seed);
            int strokes = size * 22;
            for (int s = 0; s < strokes; s++)
            {
                float x0 = (float)random.NextDouble() * size, y0 = (float)random.NextDouble() * size;
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float length = size * (0.06f + 0.10f * (float)random.NextDouble());
                float bright = 0.55f + 0.45f * (float)random.NextDouble();
                float dx = Mathf.Cos(angle), dy = Mathf.Sin(angle);
                for (float t = 0f; t < length; t += 0.7f)
                {
                    int px = (((int)(x0 + dx * t)) % size + size) % size;
                    int py = (((int)(y0 + dy * t)) % size + size) % size;
                    float tip = t / length;
                    lum[py * size + px] = Mathf.Max(lum[py * size + px], bright * (0.75f + 0.25f * tip));
                }
            }
            Parallel.For(0, size, y =>
            {
                for (int x = 0; x < size; x++)
                {
                    float l = lum[y * size + x];
                    float clump = N.Fbm(x / (float)size, y / (float)size, 4, 3, seed + 1);
                    l *= 0.7f + 0.5f * clump;
                    p[y * size + x] = N.Rgb(l * 0.86f, l, l * 0.78f);
                }
            });
            return p;
        }

        /// <summary>林床（一張 = 2 公尺）：沙上鋪著枯的松針（細的褐色短線）、陰暗的斑駁。由材質上色（材質的顏色接近白）。</summary>
        public static Color32[] ForestFloor(int seed, int size)
        {
            var p = new Color32[size * size];
            var needle = new float[size * size];
            var random = new System.Random(seed);
            for (int s = 0; s < size * 30; s++)
            {
                float x0 = (float)random.NextDouble() * size, y0 = (float)random.NextDouble() * size;
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float length = size * (0.02f + 0.03f * (float)random.NextDouble());
                float dx = Mathf.Cos(angle), dy = Mathf.Sin(angle);
                float tone = 0.5f + 0.5f * (float)random.NextDouble();
                for (float t = 0f; t < length; t += 0.7f)
                {
                    int px = (((int)(x0 + dx * t)) % size + size) % size;
                    int py = (((int)(y0 + dy * t)) % size + size) % size;
                    needle[py * size + px] = Mathf.Max(needle[py * size + px], tone);
                }
            }
            Parallel.For(0, size, y =>
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size;
                    float mottle = N.Fbm(u, v, 5, 4, seed + 3);
                    float grain = N.Hash(x, y, seed + 4);
                    float n = needle[y * size + x];
                    float r = 0.74f + (grain - 0.5f) * 0.12f, g = 0.66f + (grain - 0.5f) * 0.1f, b = 0.52f + (grain - 0.5f) * 0.08f;
                    float cover = N.Smooth(0.35f, 0.7f, mottle);
                    if (n > 0f)
                    {
                        float k = Mathf.Max(cover, 0.4f);
                        r = Mathf.Lerp(r, 0.52f * n + 0.18f, k);
                        g = Mathf.Lerp(g, 0.36f * n + 0.12f, k);
                        b = Mathf.Lerp(b, 0.22f * n + 0.08f, k);
                    }
                    float shade = 0.75f + 0.35f * mottle;
                    p[y * size + x] = N.Rgb(r * shade, g * shade, b * shade);
                }
            });
            return p;
        }

        // ---- 海面的細波紋 ----

        /// <summary>
        /// 海面的細波紋（法線，可以無縫重複）：幾組不同方向、不同長短的小波（風浪）加上雜訊。片段著色器用兩種大小、往兩個方向慢慢漂。
        /// </summary>
        public static Color32[] RippleNormals(int seed, int size)
        {
            var h = new float[size * size];
            Parallel.For(0, size, y =>
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size * Mathf.PI * 2f, v = y / (float)size * Mathf.PI * 2f;
                    // 主要是不規則的雜訊（風浪），加一點點斜的長波（同一個方向吹來的風），不要整齊的格子
                    float warp = (N.Fbm(x / (float)size, y / (float)size, 3, 3, seed + 5) - 0.5f) * 3f;
                    float hh = 0.10f * Mathf.Sin(u * 2f + v * 5f + warp) + 0.06f * Mathf.Sin(u * -3f + v * 7f + 1.9f + warp * 0.7f);
                    hh += (N.Fbm(x / (float)size, y / (float)size, 5, 5, seed) - 0.5f) * 1.6f;
                    hh += (N.Fbm(x / (float)size, y / (float)size, 16, 3, seed + 9) - 0.5f) * 0.5f;
                    h[y * size + x] = hh;
                }
            });
            return N.NormalsFromHeight(h, size, size / 64f);
        }

        // ---- 貝殼 ----

        /// <summary>
        /// 貝殼的貼圖集（256 × 256，4 × 4 格，每格 64 像素；用到前五格）：
        /// 0 櫻花貝（桃色，靠殼頂深、邊緣淡，有細的生長線 [S1]）、1 文蛤（米褐色、褐色的鋸齒花紋）、2 扇貝（橘紅褐色的放射肋）、
        /// 3 玉螺（灰褐色、有螺旋的帶）、4 錐螺（深褐色和淡色的帶）。u 是從殼頂往邊緣（0–1）、v 是繞一圈（0–1）。
        /// </summary>
        public static Color32[] ShellAtlas(int seed)
        {
            const int size = 256, cell = 64;
            var p = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int kind = (y / cell) * 4 + x / cell;
                    float u = (x % cell + 0.5f) / cell, v = (y % cell + 0.5f) / cell;
                    float grain = N.Hash(x, y, seed);
                    float r, g, b;
                    switch (kind)
                    {
                        case 0:
                        {
                            float growth = 0.5f + 0.5f * Mathf.Sin(u * 60f);
                            r = Mathf.Lerp(0.93f, 0.98f, u); g = Mathf.Lerp(0.52f, 0.80f, u); b = Mathf.Lerp(0.62f, 0.84f, u);
                            float k = 0.94f + 0.06f * growth + (grain - 0.5f) * 0.03f;
                            r *= k; g *= k; b *= k;
                            break;
                        }
                        case 1:
                        {
                            float zig = Mathf.Abs(Mathf.Repeat(v * 9f + u * 3f, 1f) - 0.5f) * 2f;
                            bool mark = zig < 0.22f && u > 0.25f && N.Hash((int)(v * 9f), 3, seed) > 0.35f;
                            float growth = 0.5f + 0.5f * Mathf.Sin(u * 45f);
                            r = 0.82f; g = 0.74f; b = 0.62f;
                            if (mark) { r = 0.48f; g = 0.34f; b = 0.24f; }
                            float k = 0.92f + 0.08f * growth + (grain - 0.5f) * 0.04f;
                            r *= k; g *= k; b *= k;
                            break;
                        }
                        case 2:
                        {
                            float rib = 0.5f + 0.5f * Mathf.Cos(v * Mathf.PI * 2f * 18f);
                            r = 0.80f; g = 0.42f; b = 0.28f;
                            float band = Mathf.Repeat(u * 4f, 1f) < 0.18f ? 0.82f : 1f;
                            float k = (0.78f + 0.22f * rib) * band * (0.9f + 0.1f * u) + (grain - 0.5f) * 0.04f;
                            r *= k; g *= k; b *= k;
                            break;
                        }
                        case 3:
                        {
                            float spiral = 0.5f + 0.5f * Mathf.Sin(u * 22f + v * 6.283f);
                            r = 0.64f; g = 0.56f; b = 0.48f;
                            float k = 0.85f + 0.15f * spiral + (grain - 0.5f) * 0.05f;
                            r *= k; g *= k; b *= k;
                            break;
                        }
                        case 4:
                        {
                            float band = Mathf.Repeat(u * 9f, 1f) < 0.35f ? 1f : 0f;
                            r = Mathf.Lerp(0.34f, 0.72f, band); g = Mathf.Lerp(0.24f, 0.62f, band); b = Mathf.Lerp(0.18f, 0.52f, band);
                            float k = 0.92f + (grain - 0.5f) * 0.06f;
                            r *= k; g *= k; b *= k;
                            break;
                        }
                        default:
                            r = g = b = 0.8f;
                            break;
                    }
                    p[y * size + x] = N.Rgb(r, g, b);
                }
            }
            return p;
        }

        /// <summary>貝殼貼圖集裡第 kind 格的 uv 範圍（往內縮一點，mipmap 不會混到旁邊那一格）。</summary>
        public static Rect ShellCell(int kind)
        {
            const float cell = 0.25f;
            int cx = kind % 4, cy = kind / 4;
            const float inset = 3f / 256f;
            return new Rect(cx * cell + inset, cy * cell + inset, cell - 2f * inset, cell - 2f * inset);
        }
    }
}
