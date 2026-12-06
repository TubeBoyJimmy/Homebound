using System;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 月台用的貼圖，全部用程式畫：地板、警示磚、道碴、標誌的圖示、發車資訊板、時鐘、自動販賣機、廣告、遠方大樓的窗戶。
    /// 不寫任何文字（中文字型還沒設定，站名也還沒定），只用圖示和抽象的色塊；不模仿任何真實的業者、店家或品牌。
    /// 圖示用「有號距離」畫（負的在形狀裡面），邊緣有一個像素寬的反鋸齒。
    /// </summary>
    public static class PlatformTextures
    {
        // ---- 畫布 ----

        /// <summary>小畫布：像素座標 (0,0) 在左下角，形狀用有號距離函式描述。</summary>
        public sealed class Painter
        {
            public readonly int Width;
            public readonly int Height;
            readonly Color[] _pixels;

            public Painter(int width, int height, Color background)
            {
                Width = width;
                Height = height;
                _pixels = new Color[width * height];
                for (int i = 0; i < _pixels.Length; i++) _pixels[i] = background;
            }

            public Color Get(int x, int y) => _pixels[y * Width + x];
            public void Set(int x, int y, Color c) => _pixels[y * Width + x] = c;

            /// <summary>對每個像素呼叫 f(x, y, 原本的顏色) 取得新顏色。</summary>
            public void Each(Func<int, int, Color, Color> f)
            {
                for (int y = 0; y < Height; y++)
                    for (int x = 0; x < Width; x++)
                        _pixels[y * Width + x] = f(x, y, _pixels[y * Width + x]);
            }

            /// <summary>在 [x0,x1)×[y0,y1) 的範圍裡，依有號距離（像素）塗上顏色（含透明度混合）。</summary>
            public void Shape(float x0, float y0, float x1, float y1, Func<Vector2, float> sdf, Color color)
            {
                int ix0 = Mathf.Max(0, Mathf.FloorToInt(x0) - 1);
                int iy0 = Mathf.Max(0, Mathf.FloorToInt(y0) - 1);
                int ix1 = Mathf.Min(Width, Mathf.CeilToInt(x1) + 1);
                int iy1 = Mathf.Min(Height, Mathf.CeilToInt(y1) + 1);
                for (int y = iy0; y < iy1; y++)
                {
                    for (int x = ix0; x < ix1; x++)
                    {
                        float d = sdf(new Vector2(x + 0.5f, y + 0.5f));
                        float coverage = Mathf.Clamp01(0.5f - d) * color.a;
                        if (coverage <= 0f) continue;
                        int i = y * Width + x;
                        Color under = _pixels[i];
                        Color mixed = Color.Lerp(under, color, coverage);
                        mixed.a = Mathf.Max(under.a, coverage);
                        _pixels[i] = mixed;
                    }
                }
            }

            public void Rect(float x0, float y0, float x1, float y1, Color color)
            {
                var c = new Vector2((x0 + x1) / 2f, (y0 + y1) / 2f);
                var h = new Vector2(Mathf.Abs(x1 - x0) / 2f, Mathf.Abs(y1 - y0) / 2f);
                Shape(c.x - h.x, c.y - h.y, c.x + h.x, c.y + h.y, p => SdBox(p - c, h), color);
            }

            public void RoundRect(float x0, float y0, float x1, float y1, float radius, Color color)
            {
                var c = new Vector2((x0 + x1) / 2f, (y0 + y1) / 2f);
                var h = new Vector2(Mathf.Abs(x1 - x0) / 2f, Mathf.Abs(y1 - y0) / 2f);
                float r = Mathf.Min(radius, Mathf.Min(h.x, h.y));
                Shape(c.x - h.x, c.y - h.y, c.x + h.x, c.y + h.y, p => SdBox(p - c, h - new Vector2(r, r)) - r, color);
            }

            /// <summary>長方形的框（線寬 thickness，往內畫）。</summary>
            public void RectOutline(float x0, float y0, float x1, float y1, float thickness, Color color)
            {
                var c = new Vector2((x0 + x1) / 2f, (y0 + y1) / 2f);
                var h = new Vector2(Mathf.Abs(x1 - x0) / 2f, Mathf.Abs(y1 - y0) / 2f);
                Shape(c.x - h.x, c.y - h.y, c.x + h.x, c.y + h.y, p => Mathf.Abs(SdBox(p - c, h - Vector2.one * thickness / 2f)) - thickness / 2f, color);
            }

            public void Circle(Vector2 center, float radius, Color color)
            {
                Shape(center.x - radius, center.y - radius, center.x + radius, center.y + radius, p => (p - center).magnitude - radius, color);
            }

            public void Ring(Vector2 center, float radius, float thickness, Color color)
            {
                float outer = radius + thickness / 2f;
                Shape(center.x - outer, center.y - outer, center.x + outer, center.y + outer,
                    p => Mathf.Abs((p - center).magnitude - radius) - thickness / 2f, color);
            }

            /// <summary>兩端圓頭的粗線段。</summary>
            public void Line(Vector2 a, Vector2 b, float width, Color color)
            {
                float r = width / 2f;
                Shape(Mathf.Min(a.x, b.x) - r, Mathf.Min(a.y, b.y) - r, Mathf.Max(a.x, b.x) + r, Mathf.Max(a.y, b.y) + r,
                    p => SdSegment(p, a, b) - r, color);
            }

            public void Triangle(Vector2 a, Vector2 b, Vector2 c, Color color)
            {
                Shape(Mathf.Min(a.x, Mathf.Min(b.x, c.x)), Mathf.Min(a.y, Mathf.Min(b.y, c.y)),
                    Mathf.Max(a.x, Mathf.Max(b.x, c.x)), Mathf.Max(a.y, Mathf.Max(b.y, c.y)), p => SdTriangle(p, a, b, c), color);
            }

            public Texture2D ToTexture(string name, TextureWrapMode wrap = TextureWrapMode.Clamp)
            {
                var tex = new Texture2D(Width, Height, TextureFormat.RGBA32, true)
                {
                    name = name,
                    wrapMode = wrap,
                    filterMode = FilterMode.Trilinear,
                    anisoLevel = 8,
                };
                tex.SetPixels(_pixels);
                tex.Apply(true);
                return tex;
            }
        }

        static float SdBox(Vector2 p, Vector2 half)
        {
            var d = new Vector2(Mathf.Abs(p.x) - half.x, Mathf.Abs(p.y) - half.y);
            var outside = new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f));
            return outside.magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f);
        }

        static float SdSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 pa = p - a;
            Vector2 ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(1e-6f, Vector2.Dot(ba, ba)));
            return (pa - ba * h).magnitude;
        }

        static float SdTriangle(Vector2 p, Vector2 p0, Vector2 p1, Vector2 p2)
        {
            Vector2 e0 = p1 - p0, e1 = p2 - p1, e2 = p0 - p2;
            Vector2 v0 = p - p0, v1 = p - p1, v2 = p - p2;
            Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Vector2.Dot(e0, e0));
            Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Vector2.Dot(e1, e1));
            Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Vector2.Dot(e2, e2));
            float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
            float dx = Mathf.Min(Mathf.Min(Vector2.Dot(pq0, pq0), Vector2.Dot(pq1, pq1)), Vector2.Dot(pq2, pq2));
            float dy = Mathf.Min(Mathf.Min(s * (v0.x * e0.y - v0.y * e0.x), s * (v1.x * e1.y - v1.y * e1.x)), s * (v2.x * e2.y - v2.y * e2.x));
            return -Mathf.Sqrt(dx) * Mathf.Sign(dy);
        }

        // ---- 雜訊 ----

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        /// <summary>可以無縫重複的值雜訊（period 格一個週期）。</summary>
        static float ValueNoise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Hash(Mod(x0, period), Mod(y0, period), seed);
            float b = Hash(Mod(x0 + 1, period), Mod(y0, period), seed);
            float c = Hash(Mod(x0, period), Mod(y0 + 1, period), seed);
            float d = Hash(Mod(x0 + 1, period), Mod(y0 + 1, period), seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static int Mod(int a, int m) => ((a % m) + m) % m;

        // ---- 地面、結構 ----

        /// <summary>水泥地（灰階，一張 = 2 × 2 公尺）：細顆粒、大片的深淺變化，邊緣一條伸縮縫。</summary>
        public static Texture2D Concrete(int seed, bool joints)
        {
            const int size = 256;
            var p = new Painter(size, size, Color.white);
            p.Each((x, y, _) =>
            {
                float blotch = ValueNoise(x / 32f, y / 32f, size / 32, seed) * 0.6f + ValueNoise(x / 8f, y / 8f, size / 8, seed + 1) * 0.4f;
                float grain = Hash(x, y, seed + 2);
                float v = 0.86f + blotch * 0.1f + (grain - 0.5f) * 0.08f;
                if (grain > 0.985f) v -= 0.18f;
                else if (grain < 0.012f) v += 0.08f;
                if (joints && (x == 0 || y == 0)) v *= 0.55f;
                if (joints && (x == 1 || y == 1)) v *= 0.85f;
                return new Color(v, v, v, 1f);
            });
            return p.ToTexture("Concrete" + (joints ? "Joints" : ""), TextureWrapMode.Repeat);
        }

        /// <summary>
        /// 附內方線的點狀警示磚（一張 = 一塊 30 × 30 公分）：5 × 5 個凸點（用深色的邊和亮點假裝凸起），
        /// u 小的那一側（月台內側）有一條凸起的內方線，四邊是磚縫。
        /// </summary>
        public static Texture2D Tactile()
        {
            const int size = 128;
            const float metersPerPixel = 0.30f / size;
            var p = new Painter(size, size, new Color(0.84f, 0.84f, 0.84f));
            float lineFrom = StationPlatformSpec.InnerLineInset / metersPerPixel;
            float lineTo = (StationPlatformSpec.InnerLineInset + StationPlatformSpec.InnerLineWidth) / metersPerPixel;
            // 內方線
            p.Rect(lineFrom - 1f, 0f, lineFrom + 1f, size, new Color(0.72f, 0.72f, 0.72f));
            p.Rect(lineFrom + 1f, 0f, lineTo, size, new Color(1f, 1f, 1f));
            p.Rect(lineTo, 0f, lineTo + 1.5f, size, new Color(0.7f, 0.7f, 0.7f));
            // 5 × 5 的凸點，分布在內方線之外
            float dotsFrom = lineTo + 6f;
            float step = (size - dotsFrom) / 5f;
            float radius = 0.011f / metersPerPixel;
            for (int i = 0; i < 5; i++)
            {
                for (int j = 0; j < 5; j++)
                {
                    var c = new Vector2(dotsFrom + step * (i + 0.5f), size / 5f * (j + 0.5f));
                    p.Circle(c + new Vector2(0.8f, -0.8f), radius + 1.2f, new Color(0.62f, 0.62f, 0.62f));
                    p.Circle(c, radius, new Color(0.94f, 0.94f, 0.94f));
                    p.Circle(c + new Vector2(-radius * 0.3f, radius * 0.3f), radius * 0.45f, new Color(1f, 1f, 1f));
                }
            }
            // 磚縫
            p.Rect(0f, 0f, size, 1.2f, new Color(0.5f, 0.5f, 0.5f));
            p.Rect(size - 1.2f, 0f, size, size, new Color(0.5f, 0.5f, 0.5f));
            p.Rect(0f, 0f, 1.2f, size, new Color(0.55f, 0.55f, 0.55f));
            return p.ToTexture("TactilePaving", TextureWrapMode.Repeat);
        }

        /// <summary>道碴（灰階，一張 = 1 × 1 公尺）：Voronoi 格子當作一顆顆碎石，石頭之間的縫比較暗。</summary>
        public static Texture2D Ballast(int seed)
        {
            const int size = 256;
            const int cells = 14;
            var points = new Vector2[cells, cells];
            var shades = new float[cells, cells];
            for (int i = 0; i < cells; i++)
                for (int j = 0; j < cells; j++)
                {
                    points[i, j] = new Vector2(i + 0.15f + Hash(i, j, seed) * 0.7f, j + 0.15f + Hash(i, j, seed + 9) * 0.7f);
                    shades[i, j] = 0.55f + Hash(i, j, seed + 17) * 0.45f;
                }
            var p = new Painter(size, size, Color.white);
            p.Each((x, y, _) =>
            {
                float gx = (x + 0.5f) / size * cells, gy = (y + 0.5f) / size * cells;
                int cx = Mathf.FloorToInt(gx), cy = Mathf.FloorToInt(gy);
                float best = 9f, second = 9f;
                float shade = 0.5f;
                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        int ix = cx + dx, iy = cy + dy;
                        Vector2 q = points[Mod(ix, cells), Mod(iy, cells)] + new Vector2(ix - Mod(ix, cells), iy - Mod(iy, cells));
                        float d = (q - new Vector2(gx, gy)).magnitude;
                        if (d < best)
                        {
                            second = best;
                            best = d;
                            shade = shades[Mod(ix, cells), Mod(iy, cells)];
                        }
                        else if (d < second) second = d;
                    }
                }
                float edge = Mathf.Clamp01((second - best) * 5f);
                float v = shade * (0.35f + 0.65f * edge) * (0.9f + Hash(x, y, seed + 5) * 0.2f);
                return new Color(v, v, v, 1f);
            });
            return p.ToTexture("Ballast", TextureWrapMode.Repeat);
        }

        /// <summary>遠處軌道的道碴面（一張 = 寬 2.8 × 長 0.6 公尺）：中間一根淺色的枕木，其餘是道碴。</summary>
        public static Texture2D FarTrackBed(int seed)
        {
            const int w = 64;
            const int h = 32;
            var p = new Painter(w, h, Color.white);
            float sleeperFrom = (2.8f - StationPlatformSpec.SleeperLength) / 2f / 2.8f * w;
            float sleeperTo = w - sleeperFrom;
            float sleeperH = StationPlatformSpec.SleeperWidth / StationPlatformSpec.SleeperSpacing * h;
            p.Each((x, y, _) =>
            {
                float v = 0.35f + Hash(x, y, seed) * 0.2f;
                if (x >= sleeperFrom && x < sleeperTo && y < sleeperH) v = 1.0f;
                return new Color(v, v, v, 1f);
            });
            return p.ToTexture("FarTrackBed", TextureWrapMode.Repeat);
        }

        /// <summary>菱形鐵絲網（鏤空，一張 = 0.3 × 0.3 公尺、3 × 3 個網目）：只有鐵絲的地方不透明。</summary>
        public static Texture2D ChainLink()
        {
            const int size = 64;
            var p = new Painter(size, size, new Color(0.6f, 0.62f, 0.63f, 0f));
            var wire = new Color(0.62f, 0.64f, 0.65f, 1f);
            const float cell = size / 3f;
            for (int i = -1; i <= 3; i++)
            {
                p.Line(new Vector2(i * cell, 0f), new Vector2((i + 3) * cell, size), 2.2f, wire);
                p.Line(new Vector2(i * cell, size), new Vector2((i + 3) * cell, 0f), 2.2f, wire);
            }
            return p.ToTexture("ChainLink", TextureWrapMode.Repeat);
        }

        /// <summary>浪板（雨棚屋面板的底面，一張 = 0.2 公尺一個波）：沿 v 方向的明暗條紋。</summary>
        public static Texture2D Corrugated()
        {
            const int size = 32;
            var p = new Painter(size, size, Color.white);
            p.Each((x, y, _) =>
            {
                float t = (y + 0.5f) / size;
                float v = t < 0.35f ? 1f : t < 0.5f ? 0.78f : t < 0.85f ? 0.9f : 0.7f;
                return new Color(v, v, v, 1f);
            });
            return p.ToTexture("Corrugated", TextureWrapMode.Repeat);
        }

        /// <summary>牆板（一張 = 1.2 × 1.2 公尺）：板與板之間有深色的縫。</summary>
        public static Texture2D Panels()
        {
            const int size = 128;
            var p = new Painter(size, size, Color.white);
            p.Each((x, y, _) =>
            {
                float v = 0.95f + ValueNoise(x / 16f, y / 16f, 8, 3) * 0.05f;
                if (x < 2 || y < 2) v = 0.55f;
                return new Color(v, v, v, 1f);
            });
            return p.ToTexture("Panels", TextureWrapMode.Repeat);
        }

        // ---- 手扶梯 ----

        /// <summary>手扶梯踏板、梳齒板的溝距：寬 256 像素（= 1 公尺）裡每 4 像素一條溝（約 1.6 公分；真的約 0.85 公分，太細畫不出來）。</summary>
        public const int EscalatorGroovePitch = 4;

        /// <summary>
        /// 手扶梯的踏板（一張 = 一階，上下兩半）：上半是踏面（u 沿寬度；v 從前緣 0.5 到後緣 1.0），下半是豎板（v 從下緣 0 到上緣 0.5）。
        /// 踏面有沿前進方向的溝，前緣和兩側塗黃色的警示線（日本的電扶梯踏板常見的黃色注意標識，見 StationPlatformSpec.EscalatorSpeed 的來源；溝裡還是暗的）；
        /// 豎板是直立的溝，不塗黃色。不寫字、沒有廠商標誌。
        /// </summary>
        public static Texture2D EscalatorStep()
        {
            const int size = 256;
            const int half = size / 2;
            const int sideLine = 10;   // 兩側的黃線約 4 公分
            const int noseLine = 14;   // 前緣的黃線約 4.4 公分（踏面 0.4 公尺 = 128 像素）
            var cleat = new Color(0.56f, 0.57f, 0.58f);
            var riser = new Color(0.56f, 0.57f, 0.58f);
            var yellow = new Color(0.98f, 0.76f, 0.08f);
            var p = new Painter(size, size, Color.black);
            p.Each((x, y, _) =>
            {
                float groove = Groove(x);
                float wear = 0.94f + Hash(x, y, 51) * 0.06f;
                if (y >= half)
                {
                    int v = y - half;
                    bool painted = x < sideLine || x >= size - sideLine || v < noseLine;
                    Color top = painted ? yellow : cleat;
                    Color c = Color.Lerp(top * wear, top * 0.28f, groove);
                    if (v < 2) c *= 0.8f; // 前緣的倒角
                    c.a = 1f;
                    return c;
                }
                Color r = Color.Lerp(riser * wear, riser * 0.3f, groove);
                if (y >= half - 3) r *= 0.75f; // 豎板上緣（踏面的陰影）
                r.a = 1f;
                return r;
            });
            return p.ToTexture("EscalatorStep");
        }

        /// <summary>溝的深淺（0 = 齒的頂面，1 = 溝底）：每 <see cref="EscalatorGroovePitch"/> 像素一條，溝寬約 1.5 像素，邊緣柔和（縮圖時不會閃）。</summary>
        static float Groove(int x)
        {
            float t = (x + 0.5f) % EscalatorGroovePitch - EscalatorGroovePitch / 2f;
            return Mathf.Clamp01(1.25f - Mathf.Abs(t) * 1.2f);
        }

        /// <summary>
        /// 梳齒板（一張 = 1 公尺寬的一片）：v 從根部 0 到齒尖 1。黃色（日本的電扶梯常見的黃色梳齒板，見 StationPlatformSpec.EscalatorSpeed 的來源），
        /// 齒和踏面的溝對齊（齒插在溝裡），齒和齒之間是暗的縫。
        /// </summary>
        public static Texture2D EscalatorComb()
        {
            const int w = 256;
            const int h = 32;
            var yellow = new Color(0.96f, 0.74f, 0.08f);
            var gap = new Color(0.05f, 0.05f, 0.05f);
            var p = new Painter(w, h, yellow);
            p.Each((x, y, _) =>
            {
                float v = (y + 0.5f) / h;
                if (y < 2) return yellow * 0.55f; // 和乘降板的接縫
                if (v < 0.4f) return yellow * (0.93f + Hash(x, y, 61) * 0.07f);
                // 齒：中心和踏面的溝中心同一個位置（Groove 的 t = 0），寬約 2 像素，齒尖是圓的
                float t = Mathf.Abs((x + 0.5f) % EscalatorGroovePitch - EscalatorGroovePitch / 2f);
                float across = Mathf.Clamp01(1.6f - t);
                float tipV = 0.97f - 0.04f * t * t;
                float along = Mathf.Clamp01((tipV - v) * h + 0.5f);
                Color c = Color.Lerp(gap, yellow * 0.95f, Mathf.Min(across, along));
                c.a = 1f;
                return c;
            });
            return p.ToTexture("EscalatorComb");
        }

        /// <summary>乘降板（不鏽鋼，一張 = 0.5 × 0.5 公尺）：沿前進方向的防滑凸條（亮的凸條、旁邊一條暗的影子）。</summary>
        public static Texture2D EscalatorFloorPlate()
        {
            const int size = 128;
            var p = new Painter(size, size, Color.white);
            p.Each((x, y, _) =>
            {
                int k = x % 6;
                float v = k == 0 || k == 1 ? 0.95f : k == 2 ? 0.55f : 0.76f;
                v *= 0.96f + ValueNoise(x / 16f, y / 16f, size / 16, 71) * 0.04f;
                return new Color(v, v, v, 1f);
            });
            return p.ToTexture("EscalatorFloorPlate", TextureWrapMode.Repeat);
        }

        /// <summary>
        /// 扶手帶（黑色橡膠）：u 沿帶子方向（一張 = <see cref="StationPlatformSpec.EscalatorHandrailTextureLength"/> 公尺），v 繞斷面一圈（0.5 是頂面）。
        /// 淡淡的磨痕和一條接頭的痕跡：遠看是一條黑色的扶手，近看看得出在動。不印字、不放廣告。
        /// </summary>
        public static Texture2D HandrailBelt()
        {
            const int w = 256;
            const int h = 32;
            var p = new Painter(w, h, Color.black);
            p.Each((x, y, _) =>
            {
                float v = 0.065f + (ValueNoise(x / 8f, y / 4f, w / 8, 81) - 0.5f) * 0.025f;
                return new Color(v, v, v * 1.05f, 1f);
            });
            // 磨痕：沿帶子方向的短線，大多在頂面附近
            for (int i = 0; i < 24; i++)
            {
                float x0 = Hash(i, 0, 82) * w;
                float length = 4f + Hash(i, 1, 82) * 18f;
                float y0 = h * (0.3f + Hash(i, 2, 82) * 0.4f);
                float shade = 0.11f + Hash(i, 3, 82) * 0.06f;
                var c = new Color(shade, shade, shade * 1.05f, 0.8f);
                float thickness = 0.6f + Hash(i, 4, 82) * 0.8f;
                p.Rect(x0, y0, x0 + length, y0 + thickness, c);
                if (x0 + length > w) p.Rect(x0 - w, y0, x0 + length - w, y0 + thickness, c); // 接回來（貼圖會重複）
            }
            // 接頭：橫過帶子的一條稍亮的線
            p.Rect(120f, 0f, 122.5f, h, new Color(0.2f, 0.2f, 0.205f));
            return p.ToTexture("HandrailBelt", TextureWrapMode.Repeat);
        }

        // ---- 地上的乘車位置標記 ----

        /// <summary>乘車位置標記（一張 = 0.45 × 0.45 公尺的圓角方牌，貼在警示磚內側）：深藍底、白色的車門圖示、左右兩個箭頭，角落一個綠點。</summary>
        public static Texture2D BoardingMarker()
        {
            const int size = 128;
            var p = new Painter(size, size, new Color(0f, 0f, 0f, 0f));
            p.RoundRect(4f, 4f, size - 4f, size - 4f, 14f, new Color(0.12f, 0.24f, 0.46f));
            var white = new Color(0.97f, 0.97f, 0.97f);
            // 雙開門：兩片門扇、中間一條縫，門扇上各一扇窗
            p.Rect(40f, 26f, 63f, 98f, white);
            p.Rect(65f, 26f, 88f, 98f, white);
            p.Rect(45f, 62f, 58f, 90f, new Color(0.12f, 0.24f, 0.46f));
            p.Rect(70f, 62f, 83f, 90f, new Color(0.12f, 0.24f, 0.46f));
            // 左右的箭頭：往門走
            p.Triangle(new Vector2(14f, 46f), new Vector2(14f, 78f), new Vector2(32f, 62f), white);
            p.Triangle(new Vector2(114f, 46f), new Vector2(114f, 78f), new Vector2(96f, 62f), white);
            p.Circle(new Vector2(108f, 108f), 8f, new Color(0.25f, 0.8f, 0.4f));
            return p.ToTexture("BoardingMarker");
        }

        /// <summary>
        /// 電扶梯的進入可否標示（貼在樓梯口前的地上；一張 = 兩格，各是一個直徑 0.6 公尺的圓）。
        /// 國交省「バリアフリー整備ガイドライン 旅客施設編」（令和 7 年 9 月）：上行或下行專用的電扶梯，要在上下兩端的地上或乘口的柱子上標示能不能進入，
        /// 配色要讓色覺異常的人也分得出來——所以除了顏色，形狀也不同：
        /// 左格「可以進入」是藍底、白色的往前箭頭（箭頭朝貼圖的上方，也就是朝電扶梯）；右格「不能進入」是紅底、白色的橫條（像禁止進入的路標）。
        /// 白色的外圈讓圓在灰色地板上清楚。不寫字（原本的標示常寫「のぼり」「進入禁止」，這裡只用圖形）。
        /// </summary>
        public static Texture2D EscalatorEntryMarks()
        {
            var p = new Painter(256, 128, new Color(0f, 0f, 0f, 0f));
            var white = new Color(0.97f, 0.97f, 0.97f);
            var blue = new Color(0.08f, 0.33f, 0.70f);
            var red = new Color(0.82f, 0.09f, 0.08f);

            var go = new Vector2(64f, 64f);
            p.Circle(go, 60f, white);
            p.Circle(go, 53f, blue);
            p.Line(new Vector2(64f, 26f), new Vector2(64f, 70f), 18f, white);
            p.Triangle(new Vector2(34f, 66f), new Vector2(94f, 66f), new Vector2(64f, 102f), white);

            var stop = new Vector2(192f, 64f);
            p.Circle(stop, 60f, white);
            p.Circle(stop, 53f, red);
            p.RoundRect(stop.x - 36f, stop.y - 10f, stop.x + 36f, stop.y + 10f, 3f, white);
            return p.ToTexture("EscalatorEntryMarks");
        }

        // ---- 標誌（圖示，不寫字） ----

        /// <summary>出口＋樓梯標誌（黃底黑圖示）：門框和往外的箭頭、樓梯、往前的箭頭。一張 = 1.6 × 0.4 公尺。</summary>
        public static Texture2D SignExitStairs()
        {
            var p = new Painter(256, 64, new Color(0.98f, 0.80f, 0.12f));
            var ink = new Color(0.06f, 0.06f, 0.06f);
            DrawExitIcon(p, new Vector2(40f, 32f), ink);
            DrawStairsIcon(p, new Vector2(112f, 32f), ink);
            p.Rect(150f, 10f, 152f, 54f, new Color(0.35f, 0.28f, 0.05f));
            DrawArrowUp(p, new Vector2(204f, 32f), ink);
            return p.ToTexture("SignExitStairs");
        }

        /// <summary>廁所標誌（深藍底白圖示）：男、女、往前的箭頭。</summary>
        public static Texture2D SignToilet()
        {
            var p = new Painter(256, 64, new Color(0.10f, 0.16f, 0.30f));
            var white = new Color(0.96f, 0.96f, 0.96f);
            DrawMan(p, new Vector2(52f, 32f), white);
            DrawWoman(p, new Vector2(100f, 32f), white);
            p.Rect(150f, 10f, 152f, 54f, new Color(0.4f, 0.45f, 0.55f));
            DrawArrowUp(p, new Vector2(204f, 32f), white);
            return p.ToTexture("SignToilet");
        }

        /// <summary>往月台兩側的列車（深灰底白圖示）：← 列車 列車 →（從樓梯下來的人看的那一面）。</summary>
        public static Texture2D SignTrains()
        {
            var p = new Painter(256, 64, new Color(0.13f, 0.14f, 0.15f));
            var white = new Color(0.96f, 0.96f, 0.96f);
            DrawArrowSide(p, new Vector2(34f, 32f), -1, white);
            DrawTrainIcon(p, new Vector2(98f, 32f), white);
            DrawTrainIcon(p, new Vector2(158f, 32f), white);
            DrawArrowSide(p, new Vector2(222f, 32f), 1, white);
            return p.ToTexture("SignTrains");
        }

        /// <summary>禁止進入的牌子（封閉區段的圍欄上）：白底、紅圈加斜線，裡面一個走路的人。</summary>
        public static Texture2D NoEntry()
        {
            const int size = 128;
            var p = new Painter(size, size, new Color(0.96f, 0.96f, 0.95f));
            var c = new Vector2(64f, 64f);
            var ink = new Color(0.08f, 0.08f, 0.08f);
            // 走路的人
            p.Circle(new Vector2(66f, 92f), 8f, ink);
            p.Line(new Vector2(64f, 80f), new Vector2(60f, 58f), 10f, ink);
            p.Line(new Vector2(60f, 58f), new Vector2(50f, 36f), 8f, ink);
            p.Line(new Vector2(60f, 58f), new Vector2(72f, 38f), 8f, ink);
            p.Line(new Vector2(63f, 76f), new Vector2(76f, 64f), 7f, ink);
            p.Line(new Vector2(63f, 76f), new Vector2(50f, 66f), 7f, ink);
            var red = new Color(0.85f, 0.12f, 0.12f);
            p.Ring(c, 48f, 12f, red);
            p.Line(c + new Vector2(-34f, 34f), c + new Vector2(34f, -34f), 12f, red);
            return p.ToTexture("NoEntry");
        }

        /// <summary>中性的站名牌（站名之後再定，所以不寫字）：白底、一條青色帶、兩端往鄰站的箭頭。</summary>
        public static Texture2D StationNameBoard()
        {
            var p = new Painter(256, 64, new Color(0.96f, 0.97f, 0.97f));
            var band = new Color(0.10f, 0.52f, 0.56f);
            p.Rect(0f, 14f, 256f, 22f, band);
            p.Triangle(new Vector2(4f, 18f), new Vector2(18f, 27f), new Vector2(18f, 9f), band);
            p.Triangle(new Vector2(252f, 18f), new Vector2(238f, 27f), new Vector2(238f, 9f), band);
            p.RoundRect(96f, 34f, 160f, 54f, 6f, new Color(0.85f, 0.88f, 0.89f));
            return p.ToTexture("StationNameBoard");
        }

        /// <summary>路線圖（抽象）：白底，一條彩色的線和 8 個站點，其中一個紅圈代表「這一站」。</summary>
        public static Texture2D RouteMap()
        {
            var p = new Painter(256, 128, new Color(0.95f, 0.96f, 0.96f));
            var line = new Color(0.12f, 0.50f, 0.62f);
            p.Line(new Vector2(20f, 64f), new Vector2(236f, 64f), 8f, line);
            p.Line(new Vector2(160f, 64f), new Vector2(200f, 104f), 6f, new Color(0.85f, 0.55f, 0.15f));
            for (int i = 0; i < 8; i++)
            {
                var c = new Vector2(20f + i * 30.8f, 64f);
                p.Circle(c, 7f, Color.white);
                p.Ring(c, 7f, 3f, new Color(0.15f, 0.15f, 0.15f));
            }
            p.Ring(new Vector2(20f + 5 * 30.8f, 64f), 11f, 4f, new Color(0.85f, 0.15f, 0.15f));
            p.RoundRect(16f, 14f, 120f, 30f, 4f, new Color(0.82f, 0.85f, 0.86f));
            return p.ToTexture("RouteMap");
        }

        static void DrawArrowUp(Painter p, Vector2 c, Color ink)
        {
            p.Rect(c.x - 6f, c.y - 22f, c.x + 6f, c.y + 6f, ink);
            p.Triangle(new Vector2(c.x - 20f, c.y + 2f), new Vector2(c.x + 20f, c.y + 2f), new Vector2(c.x, c.y + 24f), ink);
        }

        static void DrawArrowSide(Painter p, Vector2 c, int dir, Color ink)
        {
            p.Rect(c.x - dir * 22f, c.y - 6f, c.x + dir * 4f, c.y + 6f, ink);
            p.Triangle(new Vector2(c.x, c.y - 20f), new Vector2(c.x, c.y + 20f), new Vector2(c.x + dir * 22f, c.y), ink);
        }

        static void DrawExitIcon(Painter p, Vector2 c, Color ink)
        {
            // 門框（右半邊）和一個往左走出門的箭頭
            p.RectOutline(c.x - 2f, c.y - 24f, c.x + 26f, c.y + 24f, 5f, ink);
            p.Rect(c.x + 3f, c.y - 19f, c.x + 21f, c.y + 19f, new Color(ink.r, ink.g, ink.b, 0.25f));
            p.Rect(c.x - 26f, c.y - 5f, c.x + 12f, c.y + 5f, ink);
            p.Triangle(new Vector2(c.x - 14f, c.y - 16f), new Vector2(c.x - 14f, c.y + 16f), new Vector2(c.x - 32f, c.y), ink);
        }

        static void DrawStairsIcon(Painter p, Vector2 c, Color ink)
        {
            // 往右上爬的四級階梯
            for (int i = 0; i < 4; i++)
                p.Rect(c.x - 26f + i * 13f, c.y - 24f, c.x - 13f + i * 13f, c.y - 24f + (i + 1) * 12f, ink);
            // 爬樓梯的人
            p.Circle(new Vector2(c.x - 10f, c.y + 18f), 5f, ink);
            p.Line(new Vector2(c.x - 11f, c.y + 11f), new Vector2(c.x - 14f, c.y - 2f), 6f, ink);
            p.Line(new Vector2(c.x - 14f, c.y - 2f), new Vector2(c.x - 8f, c.y - 8f), 5f, ink);
        }

        static void DrawMan(Painter p, Vector2 c, Color ink)
        {
            p.Circle(new Vector2(c.x, c.y + 19f), 6f, ink);
            p.RoundRect(c.x - 9f, c.y - 4f, c.x + 9f, c.y + 11f, 3f, ink);
            p.Rect(c.x - 8f, c.y - 24f, c.x - 2f, c.y - 3f, ink);
            p.Rect(c.x + 2f, c.y - 24f, c.x + 8f, c.y - 3f, ink);
            p.Rect(c.x - 14f, c.y - 6f, c.x - 10f, c.y + 10f, ink);
            p.Rect(c.x + 10f, c.y - 6f, c.x + 14f, c.y + 10f, ink);
        }

        static void DrawWoman(Painter p, Vector2 c, Color ink)
        {
            p.Circle(new Vector2(c.x, c.y + 19f), 6f, ink);
            p.Triangle(new Vector2(c.x - 13f, c.y - 10f), new Vector2(c.x + 13f, c.y - 10f), new Vector2(c.x, c.y + 13f), ink);
            p.Rect(c.x - 6f, c.y - 24f, c.x - 2f, c.y - 9f, ink);
            p.Rect(c.x + 2f, c.y - 24f, c.x + 6f, c.y - 9f, ink);
            p.Rect(c.x - 14f, c.y - 4f, c.x - 10f, c.y + 10f, ink);
            p.Rect(c.x + 10f, c.y - 4f, c.x + 14f, c.y + 10f, ink);
        }

        static void DrawTrainIcon(Painter p, Vector2 c, Color ink)
        {
            // 列車正面：圓角車身、擋風玻璃、兩盞頭燈、底下的排障器
            p.RoundRect(c.x - 20f, c.y - 20f, c.x + 20f, c.y + 24f, 8f, ink);
            var hole = new Color(0.13f, 0.14f, 0.15f);
            p.RoundRect(c.x - 14f, c.y + 2f, c.x + 14f, c.y + 18f, 3f, hole);
            p.Circle(new Vector2(c.x - 11f, c.y - 9f), 3.5f, hole);
            p.Circle(new Vector2(c.x + 11f, c.y - 9f), 3.5f, hole);
            p.Rect(c.x - 16f, c.y - 27f, c.x + 16f, c.y - 23f, ink);
        }

        // ---- 發車資訊板、時鐘 ----

        /// <summary>
        /// 發車資訊板（抽象，一張 = 1.8 × 0.45 公尺）：黑底兩列，每列是代表「車種」的色塊、代表時刻的白色小方塊、
        /// 代表目的地的橘色方塊和代表節數的小方塊。不寫任何字。
        /// </summary>
        public static Texture2D DepartureBoard()
        {
            var p = new Painter(256, 64, new Color(0.02f, 0.02f, 0.025f));
            DrawBoardRow(p, 36f, new Color(0.2f, 0.85f, 0.35f), new Color(1f, 0.55f, 0.1f));
            DrawBoardRow(p, 8f, new Color(1f, 0.55f, 0.1f), new Color(1f, 0.55f, 0.1f));
            p.Rect(4f, 31f, 252f, 32f, new Color(0.12f, 0.12f, 0.13f));
            return p.ToTexture("DepartureBoard");
        }

        static void DrawBoardRow(Painter p, float y, Color type, Color destination)
        {
            var white = new Color(0.95f, 0.95f, 0.9f);
            p.RoundRect(8f, y, 42f, y + 18f, 3f, type);
            for (int i = 0; i < 4; i++) p.Rect(54f + i * 11f + (i >= 2 ? 5f : 0f), y + 2f, 62f + i * 11f + (i >= 2 ? 5f : 0f), y + 16f, white);
            p.Rect(76.5f, y + 5f, 78.5f, y + 7f, white);
            p.Rect(76.5f, y + 11f, 78.5f, y + 13f, white);
            for (int i = 0; i < 5; i++) p.Rect(112f + i * 18f, y + 2f, 126f + i * 18f, y + 16f, destination);
            for (int i = 0; i < 2; i++) p.Rect(218f + i * 12f, y + 4f, 226f + i * 12f, y + 14f, white);
        }

        /// <summary>時鐘的鐘面（透明背景，圓形）：白底、12 個粗刻度、48 個細刻度、深色外框。</summary>
        public static Texture2D ClockFace()
        {
            const int size = 128;
            var p = new Painter(size, size, new Color(1f, 1f, 1f, 0f));
            var c = new Vector2(64f, 64f);
            p.Circle(c, 62f, new Color(0.15f, 0.15f, 0.16f));
            p.Circle(c, 57f, new Color(0.97f, 0.97f, 0.96f));
            var ink = new Color(0.08f, 0.08f, 0.08f);
            for (int i = 0; i < 60; i++)
            {
                float a = i / 60f * Mathf.PI * 2f;
                var dir = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                bool hour = i % 5 == 0;
                p.Line(c + dir * (hour ? 42f : 49f), c + dir * 53f, hour ? 5f : 1.6f, ink);
            }
            return p.ToTexture("ClockFace");
        }

        // ---- 自動販賣機、垃圾桶 ----

        /// <summary>自動販賣機的展示窗（一張 = 0.82 × 0.95 公尺）：白色背光、3 排 × 6 瓶的飲料樣品、每瓶下面一顆藍色的按鈕。沒有商標。</summary>
        public static Texture2D VendingDisplay(int seed)
        {
            const int w = 256;
            const int h = 296;
            const float k = 2f;
            var p = new Painter(w, h, new Color(0.94f, 0.95f, 0.96f));
            Color[] labels =
            {
                new Color(0.85f, 0.25f, 0.2f), new Color(0.2f, 0.45f, 0.8f), new Color(0.95f, 0.75f, 0.2f),
                new Color(0.3f, 0.65f, 0.35f), new Color(0.55f, 0.35f, 0.2f), new Color(0.82f, 0.7f, 0.38f),
                new Color(0.95f, 0.5f, 0.6f), new Color(0.2f, 0.2f, 0.22f),
            };
            for (int row = 0; row < 3; row++)
            {
                float y0 = h - 10f * k - (row + 1) * 46f * k;
                p.Rect(0f, y0, w, y0 + 8f * k, new Color(0.25f, 0.27f, 0.3f));
                for (int i = 0; i < 6; i++)
                {
                    float x = (8f + i * 19.5f) * k;
                    Color label = labels[(int)(Hash(row, i, seed) * labels.Length) % labels.Length];
                    bool can = Hash(i, row, seed + 3) < 0.45f;
                    if (can)
                    {
                        p.RoundRect(x, y0 + 12f * k, x + 14f * k, y0 + 36f * k, 3f * k, new Color(0.75f, 0.76f, 0.78f));
                        p.Rect(x, y0 + 16f * k, x + 14f * k, y0 + 32f * k, label);
                    }
                    else
                    {
                        p.RoundRect(x + 1f * k, y0 + 12f * k, x + 13f * k, y0 + 32f * k, 3f * k, Color.Lerp(label, Color.white, 0.35f));
                        p.Rect(x + 4f * k, y0 + 32f * k, x + 10f * k, y0 + 38f * k, Color.Lerp(label, Color.white, 0.35f));
                        p.Rect(x + 4f * k, y0 + 38f * k, x + 10f * k, y0 + 41f * k, new Color(0.9f, 0.9f, 0.9f));
                        p.Rect(x + 1f * k, y0 + 18f * k, x + 13f * k, y0 + 26f * k, label);
                    }
                    p.Circle(new Vector2(x + 7f * k, y0 + 4f * k), 2.4f * k, new Color(0.3f, 0.6f, 1f));
                }
            }
            return p.ToTexture("VendingDisplay");
        }

        /// <summary>垃圾桶的分類標示（三格：罐瓶、寶特瓶、其他），只用顏色和圖示。</summary>
        public static Texture2D BinLabels()
        {
            var p = new Painter(192, 64, new Color(0.9f, 0.9f, 0.9f));
            var white = new Color(0.97f, 0.97f, 0.97f);
            p.Rect(0f, 0f, 64f, 64f, new Color(0.15f, 0.40f, 0.75f));
            p.RoundRect(22f, 12f, 42f, 50f, 5f, white);
            p.Rect(24f, 46f, 40f, 52f, new Color(0.15f, 0.40f, 0.75f));
            p.Rect(64f, 0f, 128f, 64f, new Color(0.20f, 0.58f, 0.32f));
            p.RoundRect(86f, 10f, 106f, 40f, 4f, white);
            p.Triangle(new Vector2(86f, 39f), new Vector2(106f, 39f), new Vector2(96f, 50f), white);
            p.Rect(92f, 48f, 100f, 56f, white);
            p.Rect(128f, 0f, 192f, 64f, new Color(0.42f, 0.42f, 0.44f));
            p.Rect(146f, 12f, 174f, 44f, white);
            p.Rect(142f, 44f, 178f, 48f, white);
            p.Rect(155f, 48f, 165f, 52f, white);
            return p.ToTexture("BinLabels");
        }

        // ---- 廣告（抽象圖案，沒有字、沒有商標） ----

        /// <summary>廣告看板的圖集：2 欄 × 3 列，每格 256 × 96（約 3.6 × 1.3 公尺的看板）。</summary>
        public const int AdColumns = 2;
        public const int AdRows = 3;

        public static Texture2D AdAtlas()
        {
            const int cw = 256;
            const int ch = 96;
            var p = new Painter(cw * AdColumns, ch * AdRows, Color.white);
            for (int i = 0; i < AdColumns * AdRows; i++)
            {
                int col = i % AdColumns;
                int row = i / AdColumns;
                DrawAd(p, i, col * cw, row * ch, cw, ch);
            }
            return p.ToTexture("AdAtlas");
        }

        static void DrawAd(Painter p, int design, float x0, float y0, float w, float h)
        {
            switch (design)
            {
                case 0: // 旅遊：藍天漸層、太陽、綠色的山
                    Gradient(p, x0, y0, w, h, new Color(0.35f, 0.65f, 0.95f), new Color(0.85f, 0.93f, 1f));
                    p.Circle(new Vector2(x0 + w * 0.72f, y0 + h * 0.62f), 16f, new Color(1f, 0.95f, 0.75f));
                    p.Triangle(new Vector2(x0, y0), new Vector2(x0 + w * 0.55f, y0), new Vector2(x0 + w * 0.25f, y0 + h * 0.6f), new Color(0.25f, 0.55f, 0.35f));
                    p.Triangle(new Vector2(x0 + w * 0.3f, y0), new Vector2(x0 + w, y0), new Vector2(x0 + w * 0.6f, y0 + h * 0.45f), new Color(0.2f, 0.45f, 0.3f));
                    break;
                case 1: // 咖啡：暖色漸層、杯子和熱氣
                    Gradient(p, x0, y0, w, h, new Color(0.95f, 0.75f, 0.6f), new Color(1f, 0.92f, 0.85f));
                    p.RoundRect(x0 + w * 0.42f, y0 + 18f, x0 + w * 0.58f, y0 + 58f, 6f, Color.white);
                    p.Ring(new Vector2(x0 + w * 0.6f, y0 + 40f), 9f, 4f, Color.white);
                    p.Line(new Vector2(x0 + w * 0.47f, y0 + 64f), new Vector2(x0 + w * 0.49f, y0 + 80f), 3f, new Color(1f, 1f, 1f, 0.8f));
                    p.Line(new Vector2(x0 + w * 0.53f, y0 + 64f), new Vector2(x0 + w * 0.51f, y0 + 82f), 3f, new Color(1f, 1f, 1f, 0.8f));
                    p.Rect(x0 + 14f, y0 + 14f, x0 + 70f, y0 + 22f, new Color(0.55f, 0.32f, 0.2f));
                    break;
                case 2: // 深藍底、金色的波浪
                    Gradient(p, x0, y0, w, h, new Color(0.05f, 0.1f, 0.25f), new Color(0.12f, 0.2f, 0.42f));
                    for (int k = 0; k < 3; k++)
                        for (float x = 0; x < w; x += 4f)
                        {
                            float yy = y0 + 22f + k * 14f + Mathf.Sin((x + k * 30f) / 22f) * 6f;
                            p.Circle(new Vector2(x0 + x, yy), 2.2f, new Color(0.95f, 0.78f, 0.35f));
                        }
                    break;
                case 3: // 薄荷綠、手機的外框
                    Gradient(p, x0, y0, w, h, new Color(0.55f, 0.88f, 0.8f), new Color(0.88f, 0.98f, 0.95f));
                    p.RoundRect(x0 + w * 0.62f, y0 + 10f, x0 + w * 0.62f + 34f, y0 + h - 10f, 6f, new Color(0.15f, 0.18f, 0.2f));
                    p.RoundRect(x0 + w * 0.62f + 4f, y0 + 18f, x0 + w * 0.62f + 30f, y0 + h - 18f, 3f, new Color(0.6f, 0.85f, 1f));
                    p.Rect(x0 + 16f, y0 + h - 30f, x0 + 120f, y0 + h - 20f, new Color(0.1f, 0.4f, 0.38f));
                    p.Rect(x0 + 16f, y0 + h - 44f, x0 + 90f, y0 + h - 38f, new Color(0.1f, 0.4f, 0.38f));
                    break;
                case 4: // 住宅：奶油色、房子的剪影
                    Gradient(p, x0, y0, w, h, new Color(0.98f, 0.94f, 0.82f), new Color(1f, 0.98f, 0.93f));
                    p.Rect(x0 + w * 0.15f, y0 + 14f, x0 + w * 0.15f + 60f, y0 + 50f, new Color(0.85f, 0.45f, 0.3f));
                    p.Triangle(new Vector2(x0 + w * 0.15f - 8f, y0 + 50f), new Vector2(x0 + w * 0.15f + 68f, y0 + 50f), new Vector2(x0 + w * 0.15f + 30f, y0 + 78f), new Color(0.35f, 0.3f, 0.3f));
                    p.Rect(x0 + w * 0.15f + 22f, y0 + 14f, x0 + w * 0.15f + 38f, y0 + 36f, new Color(1f, 0.95f, 0.8f));
                    p.Rect(x0 + w * 0.55f, y0 + 40f, x0 + w * 0.9f, y0 + 48f, new Color(0.35f, 0.3f, 0.3f));
                    p.Rect(x0 + w * 0.55f, y0 + 26f, x0 + w * 0.8f, y0 + 32f, new Color(0.6f, 0.55f, 0.5f));
                    break;
                default: // 淡紫、抽象的泡泡
                    Gradient(p, x0, y0, w, h, new Color(0.7f, 0.62f, 0.9f), new Color(0.92f, 0.88f, 1f));
                    for (int k = 0; k < 9; k++)
                    {
                        float bx = x0 + 20f + Hash(k, 1, 7) * (w - 40f);
                        float by = y0 + 16f + Hash(k, 2, 7) * (h - 32f);
                        p.Circle(new Vector2(bx, by), 5f + Hash(k, 3, 7) * 12f, new Color(1f, 1f, 1f, 0.55f));
                    }
                    break;
            }
            // 每張看板下緣一條深色的邊（看板的燈箱框）
            p.Rect(x0, y0, x0 + w, y0 + 3f, new Color(0.2f, 0.2f, 0.2f));
        }

        static void Gradient(Painter p, float x0, float y0, float w, float h, Color bottom, Color top)
        {
            for (int y = (int)y0; y < (int)(y0 + h); y++)
            {
                Color c = Color.Lerp(bottom, top, (y - y0) / h);
                for (int x = (int)x0; x < (int)(x0 + w); x++) p.Set(x, y, c);
            }
        }

        // ---- 遠方的街景 ----

        /// <summary>大樓窗戶的格數：一張貼圖 8 × 8 格，一格 = 3 公尺寬、一層樓高。</summary>
        public const int FacadeCells = 8;

        /// <summary>
        /// 大樓立面（和 WindowScenery 同樣的做法）：底色貼圖有樓板線和窗框（灰階），發光貼圖是亮著的窗戶
        /// （約 4 成：多半是暖色，也有白光和偏藍的電視光，部分拉著百葉窗）。
        /// </summary>
        public static void Facade(int seed, out Texture2D albedo, out Texture2D lights)
        {
            const int cell = 64;
            const int size = cell * FacadeCells;
            var a = new Painter(size, size, Color.white);
            var l = new Painter(size, size, Color.black);
            for (int cy = 0; cy < FacadeCells; cy++)
            {
                for (int cx = 0; cx < FacadeCells; cx++)
                {
                    Color light = Color.black;
                    float r = Hash(cx, cy, seed);
                    if (r < 0.30f) light = new Color(1f, 0.78f, 0.50f);
                    else if (r < 0.42f) light = new Color(0.92f, 0.95f, 1f);
                    else if (r < 0.46f) light = new Color(0.55f, 0.66f, 1f);
                    light *= 0.45f + Hash(cx, cy, seed + 1) * 0.45f;
                    bool blinds = Hash(cx, cy, seed + 2) < 0.3f;
                    bool mullion = Hash(cx, cy, seed + 3) < 0.5f;
                    float wall = 0.75f + Hash(cx, cy, seed + 4) * 0.25f;
                    for (int y = 0; y < cell; y++)
                    {
                        for (int x = 0; x < cell; x++)
                        {
                            bool slab = y < 4;
                            bool window = x >= 14 && x < 50 && y >= 18 && y < 46;
                            bool frame = window && (x < 16 || x >= 48 || y < 20 || y >= 44 || (mullion && (x == 31 || x == 32)));
                            float v = slab ? 1.3f : wall;
                            if (window) v = frame ? 0.5f : 0.35f;
                            a.Set(cx * cell + x, cy * cell + y, new Color(v, v, v, 1f));
                            Color glow = Color.black;
                            if (window && !frame)
                            {
                                glow = light;
                                if (blinds && (y / 2) % 2 == 0) glow *= 0.45f;
                            }
                            l.Set(cx * cell + x, cy * cell + y, glow);
                        }
                    }
                }
            }
            albedo = a.ToTexture("CityFacadeAlbedo", TextureWrapMode.Repeat);
            lights = l.ToTexture("CityWindowLights", TextureWrapMode.Repeat);
        }

        /// <summary>車站大廳的窗帶（一張 = 一個 3 公尺寬的窗格）：明亮的室內、窗框、天花板的燈。</summary>
        public static Texture2D ConcourseWindow()
        {
            const int w = 64;
            const int h = 64;
            var p = new Painter(w, h, new Color(0.95f, 0.88f, 0.74f));
            p.Each((x, y, c) => Color.Lerp(new Color(0.55f, 0.5f, 0.44f), c, Mathf.Clamp01(y / (float)h + 0.2f)));
            p.Rect(0f, h - 10f, w, h - 7f, new Color(1.3f, 1.3f, 1.25f));
            p.Rect(0f, 0f, 3f, h, new Color(0.08f, 0.08f, 0.09f));
            p.Rect(0f, 22f, w, 24f, new Color(0.08f, 0.08f, 0.09f));
            return p.ToTexture("ConcourseWindow", TextureWrapMode.Repeat);
        }

        /// <summary>店家招牌的顏色條（一張 4 格，用 UV 選顏色；只有色塊，沒有字）。</summary>
        public static Texture2D ShopSignColors()
        {
            Color[] colors =
            {
                new Color(1f, 0.95f, 0.85f), new Color(1f, 0.45f, 0.25f), new Color(0.3f, 0.85f, 0.8f), new Color(0.75f, 0.5f, 1f),
            };
            var p = new Painter(64, 8, Color.white);
            p.Each((x, y, _) =>
            {
                Color c = colors[x / 16];
                if (y < 2 || y > 5) c *= 0.7f;
                return c;
            });
            var tex = p.ToTexture("ShopSignColors");
            tex.filterMode = FilterMode.Point;
            return tex;
        }

        /// <summary>店家招牌的顏色數。</summary>
        public const int ShopSignColorCount = 4;
    }
}
