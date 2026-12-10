using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 樹用的兩張貼圖，全部用程式畫（沒有外部的素材）：
    /// <list type="bullet">
    /// <item>葉叢的圖集（<see cref="AtlasSize"/>²，4 × 4 格）：每一格是一小枝葉子（底邊的中間是接在枝上的那一點，往上長）。
    /// 線性的資料貼圖：R 是葉子的明暗（中肋、葉脈、邊緣暗一點），G 是每一片葉子自己的亂數（著色器用它決定這片是綠的還是已經轉色），
    /// A 是葉子的形狀（剪掉透明的地方）。每一層 mipmap 的透明度另外調過，遠的地方葉子不會越來越稀（覆蓋率保持）。</item>
    /// <item>樹皮（<see cref="BarkSize"/>²，上下左右都可以無縫重複）：四個通道是四種紋路——R 縱裂（櫸的老樹、銀杏、樟、松）、
    /// G 平滑和橫的皮目（櫻）、B 斑駁的剝落（櫸、楓）、A 密的葉子（樹籬、灌木的芯）。顏色由頂點色給。</item>
    /// </list>
    /// 格子（從左下數）：0–1 櫸、2–3 櫻、4–5 銀杏、6–7 樟、8–9 楓、10–11 松、12 灌木（杜鵑）、13 樹籬、14–15 落葉。
    /// 每個地點用同一組（<see cref="SharedLeafAtlas"/>、<see cref="SharedBark"/>）：畫一次圖集要一、兩百毫秒，第一次用時畫，之後不再畫。
    /// </summary>
    public static class TreeTextures
    {
        public const int AtlasSize = 1024;
        public const int CellsPerSide = 4;
        public const int CellSize = AtlasSize / CellsPerSide;
        public const int BarkSize = 256;
        /// <summary>每格四周留的透明邊（像素）：遠的 mipmap 不會混到隔壁格。</summary>
        public const int CellPadding = 4;

        public const int ShrubCell = 12;
        public const int HedgeCell = 13;
        public const int LitterCell = 14;
        public const int LitterCellCount = 2;

        /// <summary>第 index 格在圖集裡的範圍（uv，扣掉透明邊）。</summary>
        public static Rect Cell(int index)
        {
            int cx = index % CellsPerSide, cy = index / CellsPerSide;
            float pad = (float)CellPadding / AtlasSize;
            float size = 1f / CellsPerSide;
            return new Rect(cx * size + pad, cy * size + pad, size - 2f * pad, size - 2f * pad);
        }

        public static Rect[] Cells(int first, int count)
        {
            var cells = new Rect[Mathf.Max(1, count)];
            for (int i = 0; i < cells.Length; i++) cells[i] = Cell(first + i);
            return cells;
        }

        /// <summary>共用的那一組貼圖的種子。</summary>
        public const int SharedSeed = 7;

        static Texture2D s_sharedAtlas;
        static Texture2D s_sharedBark;
        static Task<Color32[][]> s_atlasJob;
        static Task<Color32[]> s_barkJob;

        /// <summary>
        /// 遊戲一開始就在背景把共用的圖集、樹皮畫好（只算像素，不碰 Unity 的物件）：第一次進有樹的地點時只剩建貼圖、上傳，不會卡一下。
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void PaintSharedInBackground()
        {
            if (s_sharedAtlas == null && s_atlasJob == null) s_atlasJob = Task.Run(() => ToColor32(PaintAtlasMips(SharedSeed)));
            if (s_sharedBark == null && s_barkJob == null) s_barkJob = Task.Run(() => ToColor32(new[] { PaintBark(SharedSeed + 1) })[0]);
        }

        /// <summary>
        /// 每個地點共用的葉叢圖集：背景畫好的就直接用，沒有就現在畫；之後都用同一張。不加進地點的 generated（地點刪掉時不刪）；
        /// 被刪掉了（例如測試收拾時）就再畫一張。
        /// </summary>
        public static Texture2D SharedLeafAtlas()
        {
            if (s_sharedAtlas == null)
            {
                Color32[][] mips = Take(ref s_atlasJob) ?? ToColor32(PaintAtlasMips(SharedSeed));
                s_sharedAtlas = AtlasTexture(mips);
            }
            return s_sharedAtlas;
        }

        /// <summary>每個地點共用的樹皮（同 <see cref="SharedLeafAtlas"/>）。</summary>
        public static Texture2D SharedBark()
        {
            if (s_sharedBark == null)
            {
                Color32[] pixels = Take(ref s_barkJob) ?? ToColor32(new[] { PaintBark(SharedSeed + 1) })[0];
                s_sharedBark = BarkTexture(pixels);
            }
            return s_sharedBark;
        }

        /// <summary>背景的工作的結果（還沒做完就等它；失敗了回傳 null，改成現在畫）。</summary>
        static T Take<T>(ref Task<T> job) where T : class
        {
            Task<T> task = job;
            job = null;
            if (task == null) return null;
            try
            {
                return task.Result;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("樹：背景畫貼圖失敗，改成現在畫：" + e.GetBaseException().Message);
                return null;
            }
        }

        static Color32[][] ToColor32(Color[][] levels)
        {
            var result = new Color32[levels.Length][];
            for (int m = 0; m < levels.Length; m++)
            {
                Color[] src = levels[m];
                var dst = new Color32[src.Length];
                for (int i = 0; i < src.Length; i++) dst[i] = src[i];
                result[m] = dst;
            }
            return result;
        }

        // ---------------------------------------------------------------------------------------------
        // 葉叢的圖集

        enum Shape
        {
            Ovate,
            Fan,
            Palmate,
            Needle,
        }

        /// <summary>畫一格的畫筆（每一格一支、各自的亂數；只寫自己那一格，所以各格可以同時畫）。</summary>
        sealed class Painter
        {
            public readonly Color[] Pixels;
            public readonly int X0, Y0;
            public readonly System.Random R;

            public float Range(float a, float b) => a + (float)R.NextDouble() * (b - a);

            public Painter(Color[] pixels, int cell, int seed)
            {
                Pixels = pixels;
                X0 = (cell % CellsPerSide) * CellSize;
                Y0 = (cell / CellsPerSide) * CellSize;
                R = new System.Random(seed * 31 + cell * 977);
            }

            void Blend(int x, int y, float coverage, float lum, float random)
            {
                if (coverage <= 0f) return;
                int lo = CellPadding + 2, hi = CellSize - CellPadding - 2;
                if (x < lo || y < lo || x >= hi || y >= hi) return;
                int i = (Y0 + y) * AtlasSize + X0 + x;
                Color c = Pixels[i];
                float k = Mathf.Clamp01(coverage);
                // 底下已經有葉子：疊上去的這片在邊上壓暗一點（葉子的影子）
                float under = c.a * (1f - k) * 0.12f;
                c.r = Mathf.Lerp(c.a > 0f ? c.r : lum, lum, k) * (1f - under);
                c.g = c.a > 0f ? Mathf.Lerp(c.g, random, k) : random;
                c.a = Mathf.Max(c.a, k);
                Pixels[i] = c;
            }

            /// <summary>一片葉子：base 是葉柄接上葉身的點（格子裡的像素座標），angle 是葉尖的方向。</summary>
            public void Leaf(Shape shape, Vector2 at, float angle, float length, float width, float lum, float random, float serration = 0f, int lobes = 7)
            {
                float ca = Mathf.Cos(angle), sa = Mathf.Sin(angle);
                // 外框：卵形、針葉是從葉柄到葉尖的線段加上寬度；扇形、掌狀是以葉柄為中心的圓
                int x0, x1, y0, y1;
                if (shape == Shape.Fan || shape == Shape.Palmate)
                {
                    float r = length + 2f;
                    x0 = Mathf.FloorToInt(at.x - r);
                    x1 = Mathf.CeilToInt(at.x + r);
                    y0 = Mathf.FloorToInt(at.y - r);
                    y1 = Mathf.CeilToInt(at.y + r);
                }
                else
                {
                    var tip = new Vector2(at.x + ca * length, at.y + sa * length);
                    float pad = width * 0.6f + 2f;
                    x0 = Mathf.FloorToInt(Mathf.Min(at.x, tip.x) - pad);
                    x1 = Mathf.CeilToInt(Mathf.Max(at.x, tip.x) + pad);
                    y0 = Mathf.FloorToInt(Mathf.Min(at.y, tip.y) - pad);
                    y1 = Mathf.CeilToInt(Mathf.Max(at.y, tip.y) + pad);
                }
                // 會被格子的邊切掉的葉子不畫（卡片上不會有直直的切口）
                int lo = CellPadding + 2, hi = CellSize - CellPadding - 2;
                if (x0 < lo || y0 < lo || x1 >= hi || y1 >= hi) return;
                for (int y = y0; y <= y1; y++)
                {
                    for (int x = x0; x <= x1; x++)
                    {
                        float dx = x + 0.5f - at.x, dy = y + 0.5f - at.y;
                        float along = dx * ca + dy * sa;
                        float across = -dx * sa + dy * ca;
                        float edge;
                        float shade = 1f;
                        switch (shape)
                        {
                            case Shape.Fan:
                                edge = FanEdge(along, across, length, out shade);
                                break;
                            case Shape.Palmate:
                                edge = PalmateEdge(along, across, length, width, lobes, out shade);
                                break;
                            case Shape.Needle:
                                edge = NeedleEdge(along, across, length, width);
                                shade = 0.9f + 0.1f * Mathf.Clamp01(along / Mathf.Max(1f, length));
                                break;
                            default:
                                edge = OvateEdge(along, across, length, width, serration, out shade);
                                break;
                        }
                        if (edge <= -0.5f) continue;
                        Blend(x, y, edge + 0.5f, lum * shade, random);
                    }
                }
            }

            /// <summary>細的莖（葉柄、小枝）：從 a 到 b、寬 width 像素。亂數放 1（永遠是綠的那個顏色、暗一點）。</summary>
            public void Stem(Vector2 a, Vector2 b, float width, float lum)
            {
                Vector2 ab = b - a;
                float len2 = Mathf.Max(1e-4f, ab.sqrMagnitude);
                int x0 = Mathf.FloorToInt(Mathf.Min(a.x, b.x) - width - 1), x1 = Mathf.CeilToInt(Mathf.Max(a.x, b.x) + width + 1);
                int y0 = Mathf.FloorToInt(Mathf.Min(a.y, b.y) - width - 1), y1 = Mathf.CeilToInt(Mathf.Max(a.y, b.y) + width + 1);
                for (int y = y0; y <= y1; y++)
                {
                    for (int x = x0; x <= x1; x++)
                    {
                        var p = new Vector2(x + 0.5f, y + 0.5f);
                        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                        float d = Vector2.Distance(p, a + ab * t);
                        float half = width * 0.5f * (1f - 0.4f * t);
                        Blend(x, y, half - d + 0.5f, lum, 1f);
                    }
                }
            }
        }

        static float OvateEdge(float along, float across, float length, float width, float serration, out float shade)
        {
            shade = 1f;
            float x = along / Mathf.Max(1f, length);
            if (x <= 0f || x >= 1f) return -1f;
            // 卵形：最寬的地方在根部往上三分之一，葉尖漸尖
            float half = width * 0.5f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(x, 0.68f)), 0.85f);
            if (serration > 0f) half *= 1f - serration * (0.5f + 0.5f * Mathf.Sin(x * 22f * Mathf.PI)) * Mathf.Clamp01((x - 0.12f) * 6f);
            float e = half - Mathf.Abs(across);
            float rel = Mathf.Abs(across) / Mathf.Max(0.5f, half);
            // 中肋暗、邊緣暗一點、側脈很淡
            shade = (Mathf.Abs(across) < 0.7f ? 0.8f : 1f) * (0.9f + 0.1f * (1f - rel)) * (0.96f + 0.04f * Mathf.Sin((x * 9f + rel * 2.2f) * Mathf.PI));
            return e;
        }

        static float FanEdge(float along, float across, float length, out float shade)
        {
            shade = 1f;
            float r = Mathf.Sqrt(along * along + across * across);
            if (along <= 0f) return -1f;
            float theta = Mathf.Atan2(across, along);
            const float halfAngle = 0.98f;
            // 扇形：葉柄那一端很窄，外緣中間有一個淺的缺口
            float outer = length * (1f - 0.16f * Mathf.Exp(-(theta / 0.14f) * (theta / 0.14f))) * (0.92f + 0.08f * Mathf.Cos(theta * 3f));
            float eAngle = (halfAngle - Mathf.Abs(theta)) * r;
            float eOuter = outer - r;
            float eInner = r - length * 0.08f;
            shade = 0.92f + 0.08f * Mathf.Cos(theta * 38f) * Mathf.Clamp01(r / length);
            return Mathf.Min(eAngle, Mathf.Min(eOuter, eInner));
        }

        static float PalmateEdge(float along, float across, float length, float width, int lobes, out float shade)
        {
            // 掌狀：從葉柄接點往外 lobes 個裂片（往後的兩片短），中間是掌
            shade = 1f;
            float best = (length * 0.3f) - Mathf.Sqrt(along * along + across * across);
            float spread = 2.5f;
            for (int k = 0; k < lobes; k++)
            {
                float rel = lobes == 1 ? 0f : (float)k / (lobes - 1) * 2f - 1f;
                float a = rel * spread * 0.5f;
                float lobeLength = length * (1f - 0.5f * Mathf.Pow(Mathf.Abs(rel), 2.2f));
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                float l = along * ca + across * sa;
                float c = -along * sa + across * ca;
                float x = l / lobeLength;
                if (x <= 0f || x >= 1f) continue;
                float half = width * 0.5f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(x, 0.62f)), 1.1f);
                half *= 1f - 0.18f * (0.5f + 0.5f * Mathf.Sin(x * 16f * Mathf.PI)) * Mathf.Clamp01((x - 0.3f) * 4f);
                float e = half - Mathf.Abs(c);
                if (e > best)
                {
                    best = e;
                    shade = (Mathf.Abs(c) < 0.6f ? 0.84f : 1f) * (0.92f + 0.08f * (1f - Mathf.Abs(c) / Mathf.Max(0.5f, half)));
                }
            }
            return best;
        }

        static float NeedleEdge(float along, float across, float length, float width)
        {
            if (along < 0f || along > length) return -1f;
            float half = width * 0.5f * (1f - 0.7f * along / Mathf.Max(1f, length));
            return half - Mathf.Abs(across);
        }

        /// <summary>葉叢的圖集（線性的資料貼圖，見類別的說明）。一般用共用的那一張（<see cref="SharedLeafAtlas"/>）。</summary>
        public static Texture2D CreateLeafAtlas(int seed)
        {
            return AtlasTexture(ToColor32(PaintAtlasMips(seed)));
        }

        static Texture2D AtlasTexture(Color32[][] mips)
        {
            var tex = new Texture2D(AtlasSize, AtlasSize, TextureFormat.RGBA32, true, true)
            {
                name = "TreeLeafAtlas",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4,
            };
            for (int m = 0; m < mips.Length && m < tex.mipmapCount; m++) tex.SetPixelData(mips[m], m);
            tex.Apply(false, false);
            return tex;
        }

        /// <summary>
        /// 圖集每一層 mipmap 的像素：第 0 層是畫的，往下每一層是上一層 2 × 2 的平均，再各自調透明度保持覆蓋率（<see cref="PreserveCoverage"/>）。
        /// 只算陣列，不碰 Unity 的物件（可以在背景執行緒做）。
        /// </summary>
        static Color[][] PaintAtlasMips(int seed)
        {
            int levels = 1;
            for (int size = AtlasSize; size > 1; size >>= 1) levels++;
            var mips = new Color[levels][];
            mips[0] = PaintAtlas(seed);
            for (int m = 1; m < levels; m++) mips[m] = Downsample(mips[m - 1], AtlasSize >> (m - 1));
            PreserveCoverage(mips, 0.45f);
            return mips;
        }

        /// <summary>邊長 size 的一層縮成一半（2 × 2 平均）。</summary>
        static Color[] Downsample(Color[] src, int size)
        {
            int half = Mathf.Max(1, size / 2);
            var dst = new Color[half * half];
            if (size == 1)
            {
                dst[0] = src[0];
                return dst;
            }
            for (int y = 0; y < half; y++)
            {
                for (int x = 0; x < half; x++)
                {
                    int i = 2 * y * size + 2 * x;
                    dst[y * half + x] = (src[i] + src[i + 1] + src[i + size] + src[i + size + 1]) * 0.25f;
                }
            }
            return dst;
        }

        /// <summary>圖集第 0 層的像素（不建貼圖；測試、離線看圖用）。十六格分開同時畫（結果和一格一格畫一樣）。</summary>
        public static Color[] PaintAtlas(int seed)
        {
            var pixels = new Color[AtlasSize * AtlasSize];
            // 透明的地方：明暗、亂數放平均值（mipmap 平均時葉子的邊不會變黑、亂數不會偏）
            var empty = new Color(0.8f, 0.5f, 0f, 0f);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = empty;
            Parallel.For(0, CellsPerSide * CellsPerSide, cell => PaintCell(new Painter(pixels, cell, seed), cell));
            return pixels;
        }

        static void PaintCell(Painter painter, int cell)
        {
            switch (cell)
            {
                case 0:
                case 1: Keyaki(painter); break;
                case 2:
                case 3: Sakura(painter); break;
                case 4:
                case 5: Ichou(painter); break;
                case 6:
                case 7: Kusunoki(painter); break;
                case 8:
                case 9: Momiji(painter); break;
                case 10:
                case 11: Matsu(painter); break;
                case ShrubCell: Shrub(painter, 0.9f); break;
                case HedgeCell: Shrub(painter, 1.25f); break;
                default: Litter(painter); break;
            }
        }

        // ---- 各樹種的一小枝（格子的像素座標：左下 (0,0)，底邊中間 (128, 8) 接在枝上） ----

        static readonly Vector2 Root = new Vector2(CellSize * 0.5f, CellPadding + 3f);

        /// <summary>小枝的外形：格子裡的一個橢圓（小枝長到外面就停，整枝的外緣是圓的、不是方的）。</summary>
        static bool InEnvelope(Vector2 at)
        {
            float x = (at.x - CellSize * 0.5f) / (CellSize * 0.46f);
            float y = (at.y - CellSize * 0.51f) / (CellSize * 0.485f);
            return x * x + y * y <= 1f;
        }

        /// <summary>一根小枝：從 a 往 angle 方向、長 length，稍微彎；回傳沿線的點（給葉子掛）。</summary>
        static List<Vector2> Shoot(Painter p, Vector2 a, float angle, float length, float bend, float width, int points = 8)
        {
            var list = new List<Vector2> { a };
            Vector2 at = a;
            float step = length / points;
            for (int i = 0; i < points; i++)
            {
                angle += bend / points + p.Range(-0.08f, 0.08f);
                Vector2 next = at + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * step;
                if (!InEnvelope(next)) break;
                p.Stem(at, next, width * (1f - 0.6f * i / points), 0.45f);
                at = next;
                list.Add(at);
            }
            return list;
        }

        static float AngleOf(Vector2 a, Vector2 b) => Mathf.Atan2(b.y - a.y, b.x - a.x);

        /// <summary>
        /// 一根小枝和它的側枝：沿著小枝每一節叫一次 leafAt(位置, 方向, 第幾節)；depth &gt; 0 時每三節長一根往旁邊斜的側枝（左右交替），側枝再一樣長葉子。
        /// </summary>
        static void Branchlet(Painter p, Vector2 start, float angle, float length, int nodes, float width, int depth, System.Action<Vector2, float, int> leafAt)
        {
            List<Vector2> line = Shoot(p, start, angle, length, p.Range(-0.3f, 0.3f), width, nodes);
            for (int i = 1; i < line.Count; i++)
            {
                float dir = AngleOf(line[i - 1], line[i]);
                leafAt(line[i], dir, i);
                if (depth > 0 && i % 3 == 1 && i < line.Count - 2)
                {
                    float side = (i / 3) % 2 == 0 ? 1f : -1f;
                    Branchlet(p, line[i], dir + side * p.Range(0.5f, 0.85f), length * p.Range(0.32f, 0.46f), Mathf.Max(3, nodes / 2), width * 0.6f, depth - 1, leafAt);
                }
            }
        }

        /// <summary>從底邊的中間往上散開的幾根小枝（扇形，左右各一些）。</summary>
        static void Fan(Painter p, int shoots, float spread, float minLength, float maxLength, int nodes, float width, int depth, System.Action<Vector2, float, int> leafAt)
        {
            for (int k = 0; k < shoots; k++)
            {
                float rel = shoots == 1 ? 0f : (float)k / (shoots - 1) * 2f - 1f;
                float angle = Mathf.PI * 0.5f + rel * spread + p.Range(-0.1f, 0.1f);
                // 外側的短一點（整枝的外形是圓的）
                float length = Mathf.Lerp(maxLength, minLength, Mathf.Abs(rel)) * p.Range(0.9f, 1.05f);
                Vector2 start = Root + new Vector2(rel * 4f, Mathf.Abs(rel) * p.Range(8f, 28f));
                Branchlet(p, start, angle, length, nodes, width, depth, leafAt);
            }
        }

        /// <summary>櫸：細的小枝之字形往上，葉子左右互生（同一個平面）、斜斜地往前；葉小（3–7 公分）、有鋸齒。</summary>
        static void Keyaki(Painter p)
        {
            Fan(p, 5, 0.62f, 140f, 228f, 12, 3f, 1, (at, dir, i) =>
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    if (p.R.NextDouble() < 0.1) continue;
                    float a = dir + side * p.Range(0.55f, 0.95f);
                    float len = p.Range(20f, 30f);
                    Vector2 leafAt = at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 2f;
                    p.Leaf(Shape.Ovate, leafAt, a, len, len * 0.42f, p.Range(0.76f, 1f), p.Range(0.04f, 0.96f), 0.12f);
                }
            });
        }

        /// <summary>櫻：葉大（8–12 公分）、卵形、重鋸齒，短枝的末端三、四片一叢，葉柄長、往下垂一點。</summary>
        static void Sakura(Painter p)
        {
            Fan(p, 5, 0.7f, 120f, 200f, 7, 3.2f, 1, (at, dir, i) =>
            {
                if (i % 2 == 1) return;
                int leaves = 3 + p.R.Next(2);
                float baseAngle = dir + p.Range(-0.5f, 0.5f);
                for (int k = 0; k < leaves; k++)
                {
                    float a = baseAngle + (k - (leaves - 1) / 2f) * p.Range(0.6f, 0.85f) - 0.2f;
                    Vector2 petiole = at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * p.Range(6f, 10f);
                    p.Stem(at, petiole, 1.5f, 0.5f);
                    float len = p.Range(34f, 46f);
                    p.Leaf(Shape.Ovate, petiole, a, len, len * 0.5f, p.Range(0.74f, 1f), p.Range(0.04f, 0.96f), 0.08f);
                }
            });
        }

        /// <summary>銀杏：短枝上三到五片扇形的葉子一叢一叢（葉柄長；葉寬 5–8 公分）。</summary>
        static void Ichou(Painter p)
        {
            Fan(p, 4, 0.55f, 130f, 210f, 9, 3.4f, 1, (at, dir, i) =>
            {
                if (i % 2 == 0) return;
                int leaves = 3 + p.R.Next(2);
                float baseAngle = p.Range(0f, 6.283f);
                for (int k = 0; k < leaves; k++)
                {
                    float a = baseAngle + k * 6.283f / leaves + p.Range(-0.3f, 0.3f);
                    Vector2 end = at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * p.Range(9f, 14f);
                    p.Stem(at, end, 1.2f, 0.55f);
                    float len = p.Range(17f, 24f);
                    p.Leaf(Shape.Fan, end, a, len, len, p.Range(0.8f, 1f), p.Range(0.04f, 0.96f));
                }
            });
        }

        /// <summary>樟：橢圓形、全緣、有光澤（亮度的差大一點），互生、密，梢頭幾片簇生。</summary>
        static void Kusunoki(Painter p)
        {
            Fan(p, 5, 0.6f, 130f, 210f, 10, 3f, 1, (at, dir, i) =>
            {
                float side = i % 2 == 0 ? -1f : 1f;
                float a = dir + side * p.Range(0.45f, 0.85f);
                float len = p.Range(28f, 40f);
                p.Leaf(Shape.Ovate, at, a, len, len * 0.46f, p.Range(0.7f, 1.05f), p.Range(0.04f, 0.96f));
                if (p.R.NextDouble() < 0.35)
                {
                    float b = dir - side * p.Range(0.3f, 0.6f);
                    p.Leaf(Shape.Ovate, at, b, len * 0.9f, len * 0.42f, p.Range(0.7f, 1.05f), p.Range(0.04f, 0.96f));
                }
            });
        }

        /// <summary>楓：掌狀、深裂（七裂），對生，一層一層平平地展開（葉寬 4–7 公分）。</summary>
        static void Momiji(Painter p)
        {
            Fan(p, 6, 0.72f, 120f, 200f, 9, 2.4f, 1, (at, dir, i) =>
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float a = dir + side * p.Range(0.6f, 1.2f);
                    Vector2 end = at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * p.Range(8f, 13f);
                    p.Stem(at, end, 1.1f, 0.5f);
                    // 卡片 0.6 公尺 ≈ 410 像素／公尺：裂片長 12–17 像素
                    float len = p.Range(13f, 18f);
                    p.Leaf(Shape.Palmate, end, a, len, len * 0.4f, p.Range(0.78f, 1f), p.Range(0.04f, 0.96f));
                }
            });
        }

        /// <summary>松：幾根新梢，針葉兩根一束、很密，像刷子；越往梢頭越短（針葉 7–12 公分）。</summary>
        static void Matsu(Painter p)
        {
            Fan(p, 5, 0.65f, 105f, 150f, 8, 4f, 0, (at, dir, i) =>
            {
                for (int k = 0; k < 11; k++)
                {
                    float spread = p.Range(0.3f, 1.2f) * (p.R.NextDouble() < 0.5 ? -1f : 1f);
                    float a = dir + spread;
                    float len = p.Range(36f, 54f) * (1f - 0.03f * i);
                    float random = p.Range(0.04f, 0.96f);
                    float lum = p.Range(0.7f, 1f);
                    p.Leaf(Shape.Needle, at, a - 0.06f, len, 2.1f, lum, random);
                    p.Leaf(Shape.Needle, at, a + 0.06f, len * 0.95f, 2.1f, lum * 0.95f, random);
                }
            });
        }

        /// <summary>
        /// 灌木（杜鵑）、樹籬（カナメモチ、イヌツゲ之類）：小的橢圓葉很密地擠在一起。
        /// density 越大越密、外形越接近方的（樹籬是修剪過的一面牆；灌木是圓的一團）。
        /// </summary>
        static void Shrub(Painter p, float density)
        {
            int count = Mathf.RoundToInt(330 * density);
            // 外形：超橢圓，指數 2（圓）到 4（圓角的方）
            float power = Mathf.Lerp(2f, 4f, Mathf.Clamp01((density - 0.9f) / 0.35f));
            int placed = 0;
            for (int tries = 0; placed < count && tries < count * 4; tries++)
            {
                var at = new Vector2(p.Range(14f, CellSize - 14f), p.Range(12f, CellSize - 14f));
                float ex = Mathf.Abs(at.x - CellSize * 0.5f) / (CellSize * 0.45f);
                float ey = Mathf.Abs(at.y - CellSize * 0.5f) / (CellSize * 0.45f);
                if (Mathf.Pow(ex, power) + Mathf.Pow(ey, power) > 1f) continue;
                placed++;
                float toCenter = AngleOf(Root, at);
                float a = toCenter + p.Range(-0.9f, 0.9f);
                float len = p.Range(16f, 24f);
                p.Leaf(Shape.Ovate, at - new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * len * 0.3f, a, len, len * 0.52f, p.Range(0.7f, 1f), p.Range(0.04f, 0.96f));
            }
        }

        /// <summary>落葉：櫸、櫻、銀杏、楓的葉子散在地上（每片隨便轉）。</summary>
        static void Litter(Painter p)
        {
            for (int i = 0; i < 52; i++)
            {
                var at = new Vector2(p.Range(30f, CellSize - 30f), p.Range(30f, CellSize - 30f));
                float a = p.Range(0f, 6.283f);
                float lum = p.Range(0.7f, 1f);
                float random = p.Range(0.04f, 0.96f);
                switch (p.R.Next(4))
                {
                    case 0: p.Leaf(Shape.Ovate, at, a, p.Range(22f, 30f), 11f, lum, random, 0.12f); break;
                    case 1: p.Leaf(Shape.Ovate, at, a, p.Range(30f, 40f), 16f, lum, random, 0.08f); break;
                    case 2: p.Leaf(Shape.Fan, at, a, p.Range(20f, 26f), 0f, lum, random); break;
                    default: p.Leaf(Shape.Palmate, at, a, p.Range(14f, 18f), 6f, lum, random); break;
                }
            }
        }

        /// <summary>
        /// 剪裁的覆蓋率保持（每一格分開算）：每一層 mipmap 的透明度乘上一個倍數，讓「透明度 ≥ cutoff」的比例和第 0 層一樣
        /// （不調的話，遠的地方平均後的透明度變低，葉叢越來越稀、樹冠變透明；同山上的步道的做法）。
        /// </summary>
        static void PreserveCoverage(Color[][] mips, float cutoff)
        {
            Color[] level0 = mips[0];
            var targets = new float[CellsPerSide * CellsPerSide];
            for (int c = 0; c < targets.Length; c++) targets[c] = CellCoverage(level0, AtlasSize, c, cutoff, 1f);
            for (int mip = 1; mip < mips.Length; mip++)
            {
                int size = Mathf.Max(1, AtlasSize >> mip);
                if (size < CellsPerSide * 4) break;
                Color[] pixels = mips[mip];
                Parallel.For(0, targets.Length, c =>
                {
                    if (targets[c] <= 0f) return;
                    float lo = 1f, hi = 8f;
                    for (int k = 0; k < 12; k++)
                    {
                        float mid = (lo + hi) / 2f;
                        if (CellCoverage(pixels, size, c, cutoff, mid) < targets[c]) lo = mid;
                        else hi = mid;
                    }
                    ScaleCell(pixels, size, c, hi);
                });
            }
        }

        static float CellCoverage(Color[] pixels, int size, int cell, float cutoff, float scale)
        {
            int cellSize = size / CellsPerSide;
            int x0 = (cell % CellsPerSide) * cellSize, y0 = (cell / CellsPerSide) * cellSize;
            int count = 0;
            for (int y = 0; y < cellSize; y++)
                for (int x = 0; x < cellSize; x++)
                    if (pixels[(y0 + y) * size + x0 + x].a * scale >= cutoff) count++;
            return (float)count / (cellSize * cellSize);
        }

        static void ScaleCell(Color[] pixels, int size, int cell, float scale)
        {
            int cellSize = size / CellsPerSide;
            int x0 = (cell % CellsPerSide) * cellSize, y0 = (cell / CellsPerSide) * cellSize;
            for (int y = 0; y < cellSize; y++)
            {
                for (int x = 0; x < cellSize; x++)
                {
                    int i = (y0 + y) * size + x0 + x;
                    Color c = pixels[i];
                    c.a = Mathf.Clamp01(c.a * scale);
                    pixels[i] = c;
                }
            }
        }

        /// <summary>第 0 層裡某一格不透明的比例（測試、量測用）。</summary>
        public static float Coverage(Texture2D atlas, int cell, float cutoff)
        {
            return CellCoverage(atlas.GetPixels(0), atlas.width, cell, cutoff, 1f);
        }

        // ---------------------------------------------------------------------------------------------
        // 樹皮

        /// <summary>樹皮（四種紋路在四個通道，見類別的說明；線性的資料貼圖，上下左右都能無縫重複）。</summary>
        public static Texture2D CreateBark(int seed)
        {
            return BarkTexture(ToColor32(new[] { PaintBark(seed) })[0]);
        }

        static Texture2D BarkTexture(Color32[] pixels)
        {
            var tex = new Texture2D(BarkSize, BarkSize, TextureFormat.RGBA32, true, true)
            {
                name = "TreeBark",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4,
            };
            tex.SetPixels32(pixels);
            tex.Apply(true, false);
            return tex;
        }

        /// <summary>樹皮的像素（只算陣列，可以在背景執行緒做）。</summary>
        static Color[] PaintBark(int seed)
        {
            const int size = BarkSize;
            var pixels = new Color[size * size];
            var random = new System.Random(seed);
            // 橫的皮目（櫻）：一段一段的短橫線
            var lenticels = new float[size * size];
            for (int i = 0; i < 90; i++)
            {
                int cx = random.Next(size), cy = random.Next(size);
                int half = 4 + random.Next(12);
                int thick = 1 + random.Next(2);
                for (int dy = 0; dy < thick; dy++)
                    for (int dx = -half; dx <= half; dx++)
                    {
                        int x = Mod(cx + dx, size), y = Mod(cy + dy, size);
                        float fade = 1f - Mathf.Abs(dx) / (float)(half + 1);
                        lenticels[y * size + x] = Mathf.Max(lenticels[y * size + x], fade);
                    }
            }
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    // R：縱裂（橫向的頻率高、縱向的低：長長的裂縫），裂縫暗、脊亮，脊上有細的橫紋
                    float fissure = Noise(u * 9f, v * 2f, 9, 2, seed) * 0.65f + Noise(u * 18f, v * 4f, 18, 4, seed + 1) * 0.35f;
                    float ridge = Mathf.SmoothStep(0.34f, 0.62f, fissure);
                    float grain = Noise(u * 64f, v * 32f, 64, 32, seed + 2);
                    float r = Mathf.Lerp(0.32f, 0.92f, ridge) * (0.9f + 0.12f * grain);
                    // G：平滑（櫻），帶一點斑和橫的皮目
                    float mottle = Noise(u * 4f, v * 4f, 4, 4, seed + 3) * 0.6f + Noise(u * 16f, v * 16f, 16, 16, seed + 4) * 0.4f;
                    float g = (0.72f + 0.22f * mottle) * (1f - 0.55f * lenticels[y * size + x]);
                    // B：斑駁（櫸、楓的樹皮剝落成一塊一塊）
                    float patch = Noise(u * 5f, v * 3f, 5, 3, seed + 5);
                    float patches = Mathf.SmoothStep(0.45f, 0.55f, patch);
                    float b = Mathf.Lerp(0.66f, 0.95f, patches) * (0.92f + 0.08f * Noise(u * 32f, v * 32f, 32, 32, seed + 6));
                    // A：密的葉子（樹籬、灌木的芯）：一小團一小團的亮暗
                    float leafy = Noise(u * 24f, v * 24f, 24, 24, seed + 7) * 0.6f + Noise(u * 48f, v * 48f, 48, 48, seed + 8) * 0.4f;
                    float a = Mathf.Lerp(0.45f, 1f, Mathf.SmoothStep(0.3f, 0.7f, leafy));
                    pixels[y * size + x] = new Color(r, g, b, a);
                }
            }
            return pixels;
        }

        static int Mod(int a, int n) => ((a % n) + n) % n;

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        /// <summary>可以無縫重複的值雜訊：x 每 px 格、y 每 py 格一個循環。</summary>
        static float Noise(float x, float y, int px, int py, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int xa = Mod(x0, px), xb = Mod(x0 + 1, px);
            int ya = Mod(y0, py), yb = Mod(y0 + 1, py);
            float a = Hash(xa, ya, seed), b = Hash(xb, ya, seed);
            float c = Hash(xa, yb, seed), d = Hash(xb, yb, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }
    }
}
