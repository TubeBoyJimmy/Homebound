using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 公寓地點（電梯、他的住處）的材質工具與程式產生的貼圖，不需要下載素材，也沒有授權問題。
    /// 材質從管線的預設材質（URP Lit）複製；建出來的材質、貼圖都登記到 <see cref="ApartmentOwnedAssets"/>，地點刪掉時一起釋放。
    /// 貼圖大多是灰階的細節（木紋、髮絲紋、壁紙的凹凸），顏色由材質的底色決定，之後想換配色只改底色就好。
    /// 有週期的雜訊（<see cref="TileNoise"/>）讓貼圖可以無縫重複。
    /// 注意（和 CarMaterials 相同）：材質在執行時才建立，打包時透明、裁切、發光的 shader 變體可能被剔除；
    /// M7 打包前要改成材質資產或加上 shader variant collection（DESIGN.md §6 U14）。
    /// </summary>
    public static class ApartmentMaterials
    {
        // ---- 材質 ----

        public static Material Lit(ApartmentOwnedAssets owned, string name, Color color, float smoothness, float metallic = 0f,
            Texture2D texture = null, Vector2? tiling = null)
        {
            var m = owned.Add(new Material(CarMeshes.DefaultMaterial) { name = name });
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            if (texture != null)
            {
                m.SetTexture("_BaseMap", texture);
                m.SetTextureScale("_BaseMap", tiling ?? Vector2.one);
            }
            return m;
        }

        /// <summary>發光材質（燈罩、顯示器）。有發光貼圖時，底色貼圖用同一張（URP Lit 的兩者共用 tiling）。</summary>
        public static Material Emissive(ApartmentOwnedAssets owned, string name, Color color, float intensity,
            Texture2D emissionMap = null, Vector2? tiling = null, Color? baseColor = null)
        {
            Material m = Lit(owned, name, baseColor ?? color * 0.8f, 0.2f);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.SetColor("_EmissionColor", color * intensity);
            if (emissionMap != null)
            {
                m.SetTexture("_EmissionMap", emissionMap);
                m.SetTexture("_BaseMap", emissionMap);
                m.SetTextureScale("_BaseMap", tiling ?? Vector2.one);
            }
            return m;
        }

        /// <summary>
        /// 透明（玻璃）：底色依透明度淡掉，燈光的亮點反光保留（URP 的「Preserve Specular Lighting」）。
        /// reflectEnvironment = false 時不反射環境（反射探針）：晚上的窗戶才看得清楚窗外（同 CarMaterials 的車窗）。
        /// </summary>
        public static Material Glass(ApartmentOwnedAssets owned, string name, Color color, float smoothness, bool reflectEnvironment, bool lightHighlights = true)
        {
            Material m = Lit(owned, name, color, smoothness);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_BlendModePreserveSpecular", 1f);
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            if (!reflectEnvironment)
            {
                m.SetFloat("_EnvironmentReflections", 0f);
                m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            }
            if (!lightHighlights)
            {
                m.SetFloat("_SpecularHighlights", 0f);
                m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            }
            return m;
        }

        /// <summary>
        /// 半透明的布或毛玻璃（一般的 alpha 混合，反光也跟著淡掉）。
        /// </summary>
        public static Material Translucent(ApartmentOwnedAssets owned, string name, Color color, float smoothness, Texture2D texture = null, Vector2? tiling = null)
        {
            Material m = Lit(owned, name, color, smoothness, 0f, texture, tiling);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            return m;
        }

        /// <summary>
        /// 裁切（alpha clip）：貼圖的 alpha 低於 0.5 的地方不畫（按鈕上的數字、圖示、圓形的鐘面）。
        /// 貼圖的 RGB 就是顏色（tint 再乘上去）；emission 有值時整個圖案發光（樓層顯示）。
        /// </summary>
        public static Material Cutout(ApartmentOwnedAssets owned, string name, Texture2D texture, Color tint, Color? emission = null)
        {
            Material m = Lit(owned, name, tint, 0.35f, 0f, texture);
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = (int)RenderQueue.AlphaTest;
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                m.SetTexture("_EmissionMap", texture);
                m.SetColor("_EmissionColor", emission.Value);
            }
            return m;
        }

        /// <summary>
        /// 不畫燈光的亮點（只保留反射探針的反射）：近距離的點光源在金屬上的亮點會變成一大塊白，
        /// 真實的不鏽鋼映出來的是整片燈板（反射探針拍得到發光的燈板）。
        /// </summary>
        public static Material NoLightHighlights(Material m)
        {
            m.SetFloat("_SpecularHighlights", 0f);
            m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            return m;
        }

        /// <summary>兩面都畫（窗簾：褶子的背面也看得到）。</summary>
        public static Material DoubleSided(Material m)
        {
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.doubleSidedGI = true;
            return m;
        }

        // ---- 調色盤（一個材質畫出很多顏色的小東西：書背、文具） ----

        public const int PaletteCells = 8;

        /// <summary>調色盤的顏色（索引 = 在貼圖上的位置）。之後想加顏色，加在後面就好。</summary>
        public static readonly Color[] PaletteColors =
        {
            new Color(0.12f, 0.16f, 0.26f), // 0 深藍
            new Color(0.55f, 0.13f, 0.12f), // 1 暗紅
            new Color(0.86f, 0.84f, 0.78f), // 2 米白
            new Color(0.20f, 0.33f, 0.24f), // 3 深綠
            new Color(0.70f, 0.55f, 0.30f), // 4 芥末黃
            new Color(0.32f, 0.32f, 0.34f), // 5 深灰
            new Color(0.08f, 0.08f, 0.09f), // 6 黑
            new Color(0.62f, 0.64f, 0.66f), // 7 淺灰
            new Color(0.84f, 0.42f, 0.18f), // 8 橘
            new Color(0.30f, 0.46f, 0.62f), // 9 灰藍
            new Color(0.94f, 0.94f, 0.92f), // 10 白
            new Color(0.40f, 0.26f, 0.16f), // 11 咖啡
            new Color(0.62f, 0.20f, 0.30f), // 12 酒紅
            new Color(0.52f, 0.58f, 0.42f), // 13 橄欖綠
            new Color(0.26f, 0.20f, 0.30f), // 14 深紫
            new Color(0.76f, 0.70f, 0.58f), // 15 卡其
            new Color(0.18f, 0.12f, 0.08f), // 16 深咖啡（皮鞋）
            new Color(0.90f, 0.78f, 0.20f), // 17 黃
            new Color(0.15f, 0.42f, 0.38f), // 18 墨綠
            new Color(0.82f, 0.80f, 0.74f), // 19 紙
        };

        /// <summary>調色盤上第 index 個顏色的 UV（格子正中間）。</summary>
        public static Vector2 PaletteUv(int index)
        {
            int i = Mathf.Clamp(index, 0, PaletteCells * PaletteCells - 1);
            return new Vector2((i % PaletteCells + 0.5f) / PaletteCells, (i / PaletteCells + 0.5f) / PaletteCells);
        }

        public static Texture2D PaletteTexture(ApartmentOwnedAssets owned)
        {
            const int cell = 4;
            const int size = PaletteCells * cell;
            Texture2D tex = NewTexture(owned, "Palette", size, size, mipmaps: false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int index = (y / cell) * PaletteCells + x / cell;
                    Color c = index < PaletteColors.Length ? PaletteColors[index] : Color.magenta;
                    pixels[y * size + x] = c;
                }
            }
            return Finish(tex, pixels);
        }

        // ---- 程式產生的貼圖 ----

        /// <summary>
        /// 可以無縫重複的值雜訊：periodX × periodY 個格點的隨機值，用平滑的雙線性內插；超出一個週期就繞回來。
        /// 取樣的 u、v 以「一個週期 = 1」計算，所以疊加不同密度的雜訊時，整張貼圖仍然可以無縫重複。
        /// </summary>
        public sealed class TileNoise
        {
            readonly float[] _values;
            readonly int _px;
            readonly int _py;

            public TileNoise(int periodX, int periodY, System.Random random)
            {
                _px = Mathf.Max(1, periodX);
                _py = Mathf.Max(1, periodY);
                _values = new float[_px * _py];
                for (int i = 0; i < _values.Length; i++) _values[i] = (float)random.NextDouble();
            }

            /// <summary>u、v 是貼圖座標（0–1 為一個週期，可以超出）；回傳 0–1。</summary>
            public float Sample(float u, float v)
            {
                float x = u * _px;
                float y = v * _py;
                int x0 = Mathf.FloorToInt(x);
                int y0 = Mathf.FloorToInt(y);
                float fx = x - x0;
                float fy = y - y0;
                fx = fx * fx * (3f - 2f * fx);
                fy = fy * fy * (3f - 2f * fy);
                int ix0 = Mod(x0, _px), ix1 = Mod(x0 + 1, _px);
                int iy0 = Mod(y0, _py), iy1 = Mod(y0 + 1, _py);
                float a = _values[iy0 * _px + ix0];
                float b = _values[iy0 * _px + ix1];
                float c = _values[iy1 * _px + ix0];
                float d = _values[iy1 * _px + ix1];
                float top = a + (b - a) * fx;
                float bottom = c + (d - c) * fx;
                return top + (bottom - top) * fy;
            }

            static int Mod(int a, int m)
            {
                int r = a % m;
                return r < 0 ? r + m : r;
            }
        }

        static Texture2D NewTexture(ApartmentOwnedAssets owned, string name, int width, int height, bool mipmaps = true)
        {
            return owned.Add(new Texture2D(width, height, TextureFormat.RGBA32, mipmaps)
            {
                name = name,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
            });
        }

        /// <summary>寫入像素、產生 mipmap，並釋放 CPU 端的複本（之後不會再讀）。</summary>
        static Texture2D Finish(Texture2D tex, Color32[] pixels)
        {
            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            return tex;
        }

        static byte Gray(float v)
        {
            return (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);
        }

        static Color32 GrayPixel(float v)
        {
            byte g = Gray(v);
            return new Color32(g, g, g, 255);
        }

        /// <summary>
        /// 不鏽鋼的髮絲紋（灰階，紋路沿著 v 方向）：每一直行亮度不同，加上很淡的大塊明暗。
        /// 一張貼圖約等於 0.3 公尺見方（材質的 tiling 設 1 / 0.3）。
        /// </summary>
        public static Texture2D Hairline(ApartmentOwnedAssets owned, System.Random random)
        {
            const int size = 256;
            Texture2D tex = NewTexture(owned, "Hairline", size, size);
            var coarse = new TileNoise(16, 1, random);
            var fine = new TileNoise(128, 2, random);
            var blotch = new TileNoise(3, 3, random);
            var column = new float[size];
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size;
                column[x] = 0.45f * coarse.Sample(u, 0f) + 0.35f * fine.Sample(u, 0f) + 0.20f * (float)random.NextDouble();
            }
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float streak = column[x] + 0.10f * (fine.Sample(u, v) - 0.5f);
                    float value = 0.80f + 0.16f * streak + 0.04f * (blotch.Sample(u, v) - 0.5f);
                    pixels[y * size + x] = GrayPixel(value);
                }
            }
            return Finish(tex, pixels);
        }

        /// <summary>
        /// 木紋（灰階，紋路沿著 v 方向）：細的直紋、大塊的深淺，加上幾條深色的年輪線。
        /// width × height 像素對應材質 tiling 的一張；年輪線的數量是 rings；warpAmount 是紋路彎曲的程度（貼皮用很小的值，比較直）。
        /// </summary>
        public static Texture2D WoodGrain(ApartmentOwnedAssets owned, string name, System.Random random, int width, int height, int rings, float contrast, float warpAmount = 0.04f)
        {
            Texture2D tex = NewTexture(owned, name, width, height);
            var streaks = new TileNoise(48, 3, random);
            var broad = new TileNoise(6, 2, random);
            var warp = new TileNoise(4, 2, random);
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                float v = (float)y / height;
                for (int x = 0; x < width; x++)
                {
                    float u = (float)x / width;
                    float w = warp.Sample(u, v);
                    float s = streaks.Sample(u + warpAmount * w, v);
                    float b = broad.Sample(u, v);
                    // 年輪線：沿著 u 的週期函數，被 warp 扭曲一點；一個週期裡只有很窄的一段是深色
                    float ring = Mathf.Repeat((u + 2f * warpAmount * w) * rings, 1f);
                    float line = ring < 0.07f ? 1f - ring / 0.07f : 0f;
                    float value = 0.82f + contrast * (0.55f * (s - 0.5f) + 0.35f * (b - 0.5f) - 0.45f * line);
                    pixels[y * width + x] = GrayPixel(value);
                }
            }
            return Finish(tex, pixels);
        }

        /// <summary>
        /// 木地板（灰階）：一張 = 寬 0.6 m（6 條 10 cm 的板條，沿 v 方向）× 長 1.8 m；每條的深淺、接縫位置都不同。
        /// 材質的 tiling 設 (1 / 0.6, 1 / 1.8)。
        /// </summary>
        public static Texture2D FloorPlanks(ApartmentOwnedAssets owned, System.Random random)
        {
            const int width = 256;
            const int height = 768;
            const int strips = 6;
            Texture2D tex = NewTexture(owned, "FloorPlanks", width, height);
            var grain = new TileNoise(96, 4, random);
            var broad = new TileNoise(12, 3, random);
            var tone = new float[strips * 2];
            var joint = new float[strips];
            for (int i = 0; i < strips; i++)
            {
                tone[i * 2] = 0.84f + 0.22f * (float)random.NextDouble();
                tone[i * 2 + 1] = 0.84f + 0.22f * (float)random.NextDouble();
                joint[i] = (float)random.NextDouble() * 0.5f;
            }
            var pixels = new Color32[width * height];
            float stripWidth = (float)width / strips;
            for (int y = 0; y < height; y++)
            {
                float v = (float)y / height;
                for (int x = 0; x < width; x++)
                {
                    float u = (float)x / width;
                    int strip = Mathf.Min(strips - 1, (int)(x / stripWidth));
                    float inStrip = x - strip * stripWidth;
                    // 接縫：每條板的兩端（長 0.9 m，也就是半張），位置每條不同
                    float along = Mathf.Repeat(v - joint[strip], 0.5f);
                    int board = Mathf.FloorToInt(Mathf.Repeat(v - joint[strip], 1f) * 2f);
                    float value = tone[strip * 2 + board] * (0.88f + 0.16f * grain.Sample(u, v + strip * 0.37f) + 0.08f * (broad.Sample(u, v) - 0.5f));
                    if (inStrip < 1f) value *= 0.55f;
                    else if (inStrip < 2f) value *= 0.85f;
                    if (along * height < 1.2f) value *= 0.6f;
                    pixels[y * width + x] = GrayPixel(value * 0.85f);
                }
            }
            return Finish(tex, pixels);
        }

        /// <summary>壁紙（塑膠壁紙的細小凹凸，灰階，接近白色）。一張約 0.5 公尺見方。</summary>
        public static Texture2D Wallpaper(ApartmentOwnedAssets owned, System.Random random)
        {
            const int size = 256;
            Texture2D tex = NewTexture(owned, "Wallpaper", size, size);
            var fine = new TileNoise(96, 96, random);
            var mid = new TileNoise(24, 24, random);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float value = 0.95f + 0.05f * (fine.Sample(u, v) - 0.5f) + 0.03f * (mid.Sample(u, v) - 0.5f);
                    pixels[y * size + x] = GrayPixel(value);
                }
            }
            return Finish(tex, pixels);
        }

        /// <summary>地磚（灰階）：一張 = 2 × 2 塊 30 公分的磁磚，磁磚之間是比較淺的填縫。</summary>
        public static Texture2D Tiles(ApartmentOwnedAssets owned, System.Random random)
        {
            const int size = 256;
            const int tiles = 2;
            Texture2D tex = NewTexture(owned, "Tiles", size, size);
            var stone = new TileNoise(32, 32, random);
            var broad = new TileNoise(4, 4, random);
            var tone = new float[tiles * tiles];
            for (int i = 0; i < tone.Length; i++) tone[i] = 0.88f + 0.10f * (float)random.NextDouble();
            var pixels = new Color32[size * size];
            int tileSize = size / tiles;
            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    int tx = x % tileSize, ty = y % tileSize;
                    float value;
                    if (tx < 2 || ty < 2) value = 1.25f;
                    else value = tone[(y / tileSize) * tiles + x / tileSize] * (0.9f + 0.14f * stone.Sample(u, v) + 0.06f * broad.Sample(u, v));
                    pixels[y * size + x] = GrayPixel(value * 0.78f);
                }
            }
            return Finish(tex, pixels);
        }

        /// <summary>布紋（灰階）：斜紋加一點雜訊（沙發、床、窗簾、地毯共用，顏色由材質決定）。</summary>
        public static Texture2D Fabric(ApartmentOwnedAssets owned, System.Random random)
        {
            const int size = 128;
            Texture2D tex = NewTexture(owned, "Fabric", size, size);
            var slub = new TileNoise(8, 32, random);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float twill = ((x + y) % 6) < 3 ? 1f : 0.93f;
                    float cross = (x % 4 == 0 || y % 4 == 0) ? 0.97f : 1f;
                    float value = twill * cross * (0.94f + 0.08f * slub.Sample((float)x / size, (float)y / size)) - (float)random.NextDouble() * 0.05f;
                    pixels[y * size + x] = GrayPixel(value);
                }
            }
            return Finish(tex, pixels);
        }

        /// <summary>塑膠地板的顆粒（電梯地板，灰階）：細雜訊，加上少數深色和淺色的顆粒。</summary>
        public static Texture2D Speckle(ApartmentOwnedAssets owned, System.Random random)
        {
            const int size = 256;
            Texture2D tex = NewTexture(owned, "Speckle", size, size);
            var broad = new TileNoise(6, 6, random);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    double r = random.NextDouble();
                    float value = 0.86f + 0.08f * (float)random.NextDouble() + 0.06f * (broad.Sample((float)x / size, (float)y / size) - 0.5f);
                    if (r < 0.025) value = 0.55f;
                    else if (r < 0.045) value = 1.0f;
                    pixels[y * size + x] = GrayPixel(value);
                }
            }
            return Finish(tex, pixels);
        }

        // ---- 圖示貼圖（按鈕上的數字、樓層顯示、開關門的符號） ----

        /// <summary>圖示貼圖上的圖案（格子的索引）。數字 0–9 就是索引 0–9。</summary>
        public enum Glyph
        {
            Dash = 10,
            ArrowUp = 11,
            ArrowDown = 12,
            DoorOpen = 13,
            DoorClose = 14,
            Bell = 15,
            SpeakerHoles = 16,
        }

        const int GlyphColumns = 8;
        const int GlyphRows = 4;
        const int GlyphCell = 64;

        /// <summary>第 index 個圖案在貼圖上的 UV 範圍（往內縮半個像素，避免取到隔壁格）。</summary>
        public static Rect GlyphUv(int index)
        {
            int col = index % GlyphColumns;
            int row = index / GlyphColumns;
            float inset = 0.5f / GlyphCell;
            return new Rect((col + inset) / GlyphColumns, (row + inset) / GlyphRows, (1f - 2f * inset) / GlyphColumns, (1f - 2f * inset) / GlyphRows);
        }

        public static Rect GlyphUv(Glyph glyph) => GlyphUv((int)glyph);

        /// <summary>
        /// 圖示貼圖：七段顯示器風格的數字 0–9、橫槓、上下箭頭、開門（◀|▶）、關門（▶|◀）、鈴（對講機，黑色）、喇叭孔（黑色）。
        /// 不用文字（中文字型還沒設定），全部是幾何圖案；RGB 是圖案的顏色、alpha 是形狀（搭配 <see cref="Cutout"/>）。
        /// </summary>
        public static Texture2D GlyphAtlas(ApartmentOwnedAssets owned)
        {
            const int width = GlyphColumns * GlyphCell;
            const int height = GlyphRows * GlyphCell;
            Texture2D tex = NewTexture(owned, "Glyphs", width, height);
            tex.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[width * height];
            var white = new Color32(255, 255, 255, 255);
            var black = new Color32(14, 14, 16, 255);
            for (int d = 0; d <= 9; d++)
            {
                int digit = d;
                DrawGlyph(pixels, width, d, (u, v) => InsideDigit(digit, u, v), white);
            }
            DrawGlyph(pixels, width, (int)Glyph.Dash, (u, v) => InsideSegment(0.30f, 0.5f, 0.70f, 0.5f, 0.055f, u, v), white);
            DrawGlyph(pixels, width, (int)Glyph.ArrowUp, (u, v) => InsideTriangle(u, v, 0.5f, 0.82f, 0.20f, 0.30f, 0.80f, 0.30f), white);
            DrawGlyph(pixels, width, (int)Glyph.ArrowDown, (u, v) => InsideTriangle(u, v, 0.5f, 0.18f, 0.80f, 0.70f, 0.20f, 0.70f), white);
            DrawGlyph(pixels, width, (int)Glyph.DoorOpen, (u, v) =>
                InsideTriangle(u, v, 0.08f, 0.5f, 0.40f, 0.76f, 0.40f, 0.24f) || InsideTriangle(u, v, 0.92f, 0.5f, 0.60f, 0.24f, 0.60f, 0.76f)
                || (Mathf.Abs(u - 0.5f) < 0.035f && Mathf.Abs(v - 0.5f) < 0.30f), white);
            DrawGlyph(pixels, width, (int)Glyph.DoorClose, (u, v) =>
                InsideTriangle(u, v, 0.42f, 0.5f, 0.10f, 0.24f, 0.10f, 0.76f) || InsideTriangle(u, v, 0.58f, 0.5f, 0.90f, 0.76f, 0.90f, 0.24f)
                || (Mathf.Abs(u - 0.5f) < 0.035f && Mathf.Abs(v - 0.5f) < 0.30f), white);
            DrawGlyph(pixels, width, (int)Glyph.Bell, InsideBell, black);
            DrawGlyph(pixels, width, (int)Glyph.SpeakerHoles, InsideSpeakerHoles, black);
            return Finish(tex, pixels);
        }

        /// <summary>在第 index 格畫一個圖案：每個像素取 4 × 4 個樣本算覆蓋率，邊緣比較平滑。</summary>
        static void DrawGlyph(Color32[] pixels, int width, int index, Func<float, float, bool> inside, Color32 color)
        {
            int ox = (index % GlyphColumns) * GlyphCell;
            int oy = (index / GlyphColumns) * GlyphCell;
            for (int y = 0; y < GlyphCell; y++)
            {
                for (int x = 0; x < GlyphCell; x++)
                {
                    int hits = 0;
                    for (int sy = 0; sy < 4; sy++)
                        for (int sx = 0; sx < 4; sx++)
                            if (inside((x + (sx + 0.5f) / 4f) / GlyphCell, (y + (sy + 0.5f) / 4f) / GlyphCell)) hits++;
                    if (hits == 0) continue;
                    Color32 c = color;
                    c.a = (byte)(hits * 255 / 16);
                    pixels[(oy + y) * width + ox + x] = c;
                }
            }
        }

        /// <summary>七段顯示器的各段：a 上、b 右上、c 右下、d 下、e 左下、f 左上、g 中。</summary>
        static readonly string[] DigitSegments = { "abcdef", "bc", "abged", "abgcd", "fgbc", "afgcd", "afgedc", "abc", "abcdefg", "abcdfg" };

        static bool InsideDigit(int digit, float u, float v)
        {
            const float left = 0.30f, top = 0.84f, middle = 0.5f, bottom = 0.16f;
            // 「1」只有右邊兩段：放在格子中間，按鈕上才不會看起來偏一邊（像冒號）
            float right = digit == 1 ? 0.5f : 0.70f;
            const float half = 0.062f;
            const float gap = 0.018f;
            foreach (char s in DigitSegments[digit])
            {
                bool hit = s switch
                {
                    'a' => InsideSegment(left + gap, top, right - gap, top, half, u, v),
                    'g' => InsideSegment(left + gap, middle, right - gap, middle, half, u, v),
                    'd' => InsideSegment(left + gap, bottom, right - gap, bottom, half, u, v),
                    'f' => InsideSegment(left, middle + gap, left, top - gap, half, u, v),
                    'b' => InsideSegment(right, middle + gap, right, top - gap, half, u, v),
                    'e' => InsideSegment(left, bottom + gap, left, middle - gap, half, u, v),
                    'c' => InsideSegment(right, bottom + gap, right, middle - gap, half, u, v),
                    _ => false,
                };
                if (hit) return true;
            }
            return false;
        }

        /// <summary>水平或垂直的一段（兩端削尖，像七段顯示器）：從 (x0, y0) 到 (x1, y1)，半寬 half。</summary>
        static bool InsideSegment(float x0, float y0, float x1, float y1, float half, float u, float v)
        {
            if (Mathf.Abs(y0 - y1) < 1e-4f)
            {
                if (u < x0 || u > x1) return false;
                float taper = Mathf.Max(0f, Mathf.Max(x0 + half - u, u - (x1 - half)));
                return Mathf.Abs(v - y0) <= half - taper;
            }
            if (v < y0 || v > y1) return false;
            float t = Mathf.Max(0f, Mathf.Max(y0 + half - v, v - (y1 - half)));
            return Mathf.Abs(u - x0) <= half - t;
        }

        static bool InsideTriangle(float u, float v, float ax, float ay, float bx, float by, float cx, float cy)
        {
            float d1 = (u - bx) * (ay - by) - (ax - bx) * (v - by);
            float d2 = (u - cx) * (by - cy) - (bx - cx) * (v - cy);
            float d3 = (u - ax) * (cy - ay) - (cx - ax) * (v - ay);
            bool negative = d1 < 0f || d2 < 0f || d3 < 0f;
            bool positive = d1 > 0f || d2 > 0f || d3 > 0f;
            return !(negative && positive);
        }

        /// <summary>鈴的剪影：上面的小圓鈕、鐘形的本體、下緣的邊、鈴舌。</summary>
        static bool InsideBell(float u, float v)
        {
            float dx = u - 0.5f;
            if (dx * dx + (v - 0.83f) * (v - 0.83f) < 0.05f * 0.05f) return true;
            if (v >= 0.32f && v <= 0.80f)
            {
                float t = (0.80f - v) / 0.48f;
                float halfWidth = 0.11f + 0.19f * Mathf.Pow(t, 1.4f);
                if (Mathf.Abs(dx) <= halfWidth) return true;
            }
            if (v >= 0.26f && v < 0.32f && Mathf.Abs(dx) <= 0.34f) return true;
            return dx * dx + (v - 0.19f) * (v - 0.19f) < 0.06f * 0.06f;
        }

        /// <summary>對講機的喇叭孔：圓形範圍裡排成格子的小圓點。</summary>
        static bool InsideSpeakerHoles(float u, float v)
        {
            const float pitch = 0.13f;
            float dx = u - 0.5f, dy = v - 0.5f;
            if (dx * dx + dy * dy > 0.40f * 0.40f) return false;
            float gx = Mathf.Round(dx / pitch) * pitch;
            float gy = Mathf.Round(dy / pitch) * pitch;
            float ex = dx - gx, ey = dy - gy;
            return ex * ex + ey * ey < 0.035f * 0.035f;
        }

        // ---- 整張貼滿一面的圖（揭示板的紙、IH 爐面、海報、鐘面） ----

        /// <summary>
        /// 公告的紙（電梯的揭示板）：左右兩張，各有一條色帶、幾行代表文字的灰色橫條和一個小圖框，不寫任何真的字。
        /// </summary>
        public static Texture2D NoticeSheets(ApartmentOwnedAssets owned, System.Random random)
        {
            const int sheetWidth = 96;
            const int height = 136;
            const int width = sheetWidth * 2;
            Texture2D tex = NewTexture(owned, "NoticeSheets", width, height);
            tex.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[width * height];
            var paper = new Color32(242, 241, 236, 255);
            var text = new Color32(120, 122, 128, 255);
            Color32[] bands = { new Color32(96, 150, 196, 255), new Color32(120, 176, 120, 255) };
            for (int sheet = 0; sheet < 2; sheet++)
            {
                int ox = sheet * sheetWidth;
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < sheetWidth; x++)
                    {
                        Color32 c = paper;
                        int fromTop = height - 1 - y;
                        if (fromTop >= 8 && fromTop < 22 && x >= 8 && x < sheetWidth - 8) c = bands[sheet];
                        pixels[y * width + ox + x] = c;
                    }
                }
                // 代表文字的橫條：長度隨機，像一段一段的文章
                int line = 32;
                while (line < height - 14)
                {
                    int length = 30 + random.Next(0, sheetWidth - 46);
                    if (random.NextDouble() < 0.15) line += 5;
                    for (int y = 0; y < 3; y++)
                        for (int x = 10; x < 10 + length && x < sheetWidth - 10; x++)
                            pixels[(height - 1 - (line + y)) * width + ox + x] = text;
                    line += 8;
                }
                // 小圖框（像是示意圖）
                if (sheet == 1)
                {
                    for (int y = 92; y < 120; y++)
                        for (int x = 54; x < 84; x++)
                        {
                            bool border = y == 92 || y == 119 || x == 54 || x == 83;
                            if (border) pixels[(height - 1 - y) * width + ox + x] = text;
                        }
                }
            }
            return Finish(tex, pixels);
        }

        /// <summary>2 口 IH 爐的玻璃面（黑色）：兩個加熱圈的圓環記號，和前緣的一排操作記號。</summary>
        public static Texture2D InductionTop(ApartmentOwnedAssets owned)
        {
            const int size = 256;
            Texture2D tex = NewTexture(owned, "InductionTop", size, size);
            tex.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            var glass = new Color32(18, 18, 20, 255);
            var mark = new Color32(120, 120, 124, 255);
            (float x, float y, float r)[] zones = { (0.5f, 0.70f, 0.21f), (0.5f, 0.28f, 0.17f) };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                    Color32 c = glass;
                    foreach ((float zx, float zy, float r) in zones)
                    {
                        float d = Mathf.Sqrt((u - zx) * (u - zx) + (v - zy) * (v - zy));
                        if (Mathf.Abs(d - r) < 0.006f || Mathf.Abs(d - r * 0.55f) < 0.004f) c = mark;
                    }
                    // 前緣（u 接近 0 是靠走廊的一側）的一排操作記號
                    if (u > 0.04f && u < 0.09f && Mathf.Repeat(v * 9f, 1f) < 0.35f && v > 0.1f && v < 0.9f) c = mark;
                    pixels[y * size + x] = c;
                }
            }
            return Finish(tex, pixels);
        }

        /// <summary>抽象畫的海報：米白底，一個大圓、幾塊色塊和一條細線（沒有文字、沒有人物）。</summary>
        public static Texture2D AbstractPoster(ApartmentOwnedAssets owned)
        {
            const int width = 128;
            const int height = 176;
            Texture2D tex = NewTexture(owned, "Poster", width, height);
            tex.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[width * height];
            var paper = new Color32(232, 226, 214, 255);
            var sun = new Color32(214, 120, 64, 255);
            var navy = new Color32(40, 58, 92, 255);
            var sage = new Color32(140, 160, 132, 255);
            var ink = new Color32(46, 44, 42, 255);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float u = (x + 0.5f) / width, v = (y + 0.5f) / height;
                    Color32 c = paper;
                    if (v < 0.42f && v > 0.14f && u > 0.12f && u < 0.88f) c = navy;
                    if (v < 0.30f && v > 0.14f && u > 0.50f && u < 0.88f) c = sage;
                    float dx = u - 0.40f, dy = (v - 0.60f) * height / width;
                    if (dx * dx + dy * dy < 0.20f * 0.20f) c = sun;
                    if (Mathf.Abs(v - 0.48f) < 0.004f && u > 0.12f && u < 0.88f) c = ink;
                    pixels[y * width + x] = c;
                }
            }
            return Finish(tex, pixels);
        }

        /// <summary>鐘面（圓形，搭配 <see cref="Cutout"/>）：白底、12 個刻度（3、6、9、12 點比較粗），沒有數字。</summary>
        public static Texture2D ClockFace(ApartmentOwnedAssets owned)
        {
            const int size = 128;
            Texture2D tex = NewTexture(owned, "ClockFace", size, size);
            tex.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            var face = new Color32(246, 246, 242, 255);
            var tick = new Color32(40, 40, 42, 255);
            var rim = new Color32(30, 30, 32, 255);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size - 0.5f, dy = (y + 0.5f) / size - 0.5f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r > 0.5f) continue;
                    Color32 c = r > 0.46f ? rim : face;
                    float angle = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                    float toTick = Mathf.Abs(Mathf.DeltaAngle(angle, Mathf.Round(angle / 30f) * 30f));
                    bool major = Mathf.Abs(Mathf.DeltaAngle(angle, Mathf.Round(angle / 90f) * 90f)) < 2.5f;
                    if (r > 0.34f && r < 0.43f && toTick < (major ? 2.6f : 1.3f)) c = tick;
                    pixels[y * size + x] = c;
                }
            }
            return Finish(tex, pixels);
        }

        /// <summary>
        /// 夜景大樓的立面（窗外遠景用）：一格 = 3 公尺寬、一層樓高。albedo 是樓板線和窗框（灰階）；
        /// lights 是亮著的窗戶（約 35%：多半是暖色，也有白光、偏藍的電視光，部分拉著窗簾）。
        /// </summary>
        public static (Texture2D albedo, Texture2D lights) Facade(ApartmentOwnedAssets owned, System.Random random, int cellsPerSide)
        {
            const int cell = 32;
            int size = cell * cellsPerSide;
            Texture2D albedo = NewTexture(owned, "FacadeAlbedo", size, size);
            Texture2D lights = NewTexture(owned, "FacadeLights", size, size);
            var a = new Color32[size * size];
            var l = new Color32[size * size];
            for (int cy = 0; cy < cellsPerSide; cy++)
            {
                for (int cx = 0; cx < cellsPerSide; cx++)
                {
                    Color light = Color.black;
                    double r = random.NextDouble();
                    if (r < 0.22) light = new Color(1f, 0.78f, 0.52f);
                    else if (r < 0.31) light = new Color(0.92f, 0.95f, 1f);
                    else if (r < 0.35) light = new Color(0.55f, 0.66f, 1f);
                    light *= 0.45f + (float)random.NextDouble() * 0.5f;
                    bool curtain = random.NextDouble() < 0.35;
                    float wall = 0.75f + (float)random.NextDouble() * 0.25f;
                    for (int y = 0; y < cell; y++)
                    {
                        for (int x = 0; x < cell; x++)
                        {
                            int i = (cy * cell + y) * size + cx * cell + x;
                            bool slab = y < 2;
                            bool window = x >= 7 && x < 25 && y >= 9 && y < 23;
                            bool frame = window && (x == 7 || x == 24 || y == 9 || y == 22 || x == 15 || x == 16);
                            float v = slab ? 1.3f : wall;
                            if (window) v = frame ? 0.5f : 0.35f;
                            a[i] = GrayPixel(v * 0.75f);
                            Color glow = Color.black;
                            if (window && !frame)
                            {
                                glow = light;
                                if (curtain) glow *= 0.55f;
                            }
                            l[i] = glow;
                        }
                    }
                }
            }
            return (Finish(albedo, a), Finish(lights, l));
        }
    }
}
