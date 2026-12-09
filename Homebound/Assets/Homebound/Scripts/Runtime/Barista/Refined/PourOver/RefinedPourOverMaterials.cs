using UnityEngine;
using UnityEngine.Rendering;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 手沖這一半精修外觀的材質（DESIGN.md §5 M5 第五批），整個吧台共用一份、總共 10 個：
    /// 霧面黑（EK43、秤、壺座）、亮面黑（顯示器後面的面板、秤的斜面）、不鏽鋼（細髮絲紋）、白瓷（濾杯、馬克杯）、玻璃（下壺）、
    /// EK43 的透明豆倉和亮面的鍍鉻（第二輪新增）、咖啡（液面）、水（水柱），和一張程式畫的「拼貼」貼圖（木紋、豆子、粉、濾紙、刻度線的顏色都在上面，用 UV 選）。
    /// 材質從管線的預設材質（URP Lit）複製，用 <see cref="BarStation.Own"/> 登記；貼圖用 <see cref="BarStation.OwnAsset"/> 登記。
    /// 貼圖沒有任何文字、標誌：只有木紋、豆子、粉的顆粒和純色的格子。
    /// </summary>
    public sealed class RefinedPourOverMaterials
    {
        /// <summary>拼貼貼圖右下角的純色格子。</summary>
        public enum Cell { Paper, Marking, Red, BeanDark, Grounds, WoodDark, White, Rubber, Bean }

        public Material Black;
        public Material Gloss;
        public Material Steel;
        public Material Ceramic;
        public Material Glass;
        public Material Coffee;
        public Material Atlas;
        public Material Water;
        /// <summary>EK43 的透明豆倉（第二輪新增）：比下壺的玻璃灰一點、不那麼透，白色的背景前也看得出豆倉的形狀；霧面那一圈是同一個材質疊好幾層。</summary>
        public Material Hopper;
        /// <summary>亮面的鍍鉻（第二輪新增）：EK43 的出粉滑槽、刻度盤中間的圓頂、螺絲、按鈕、腳。不畫燈光的亮點、靠反射。</summary>
        public Material Chrome;

        const int Size = 256;
        const int Block = Size / 2;

        /// <summary>拼貼貼圖上的區塊：左上木紋、右上豆子（從上面看的一層豆子）、左下粉、右下 4 × 4 個純色格子。</summary>
        public static readonly Rect WoodUv = Region(0, 1);
        public static readonly Rect BeansUv = Region(1, 1);
        public static readonly Rect GroundsUv = Region(0, 0);

        static readonly Color[] CellColors =
        {
            new Color(0.95f, 0.93f, 0.89f), // 濾紙
            new Color(0.86f, 0.85f, 0.81f), // 刻度線、指標
            new Color(0.72f, 0.12f, 0.10f), // 開關上的紅線
            new Color(0.24f, 0.15f, 0.09f), // 豆子（側面）
            new Color(0.47f, 0.32f, 0.21f), // 粉（側面）
            new Color(0.43f, 0.29f, 0.18f), // 深色的木頭
            new Color(0.97f, 0.97f, 0.96f), // 白
            new Color(0.10f, 0.10f, 0.10f), // 橡膠
            new Color(0.40f, 0.24f, 0.14f), // 豆子（凸起來的那幾顆）
        };

        public static RefinedPourOverMaterials Create(BarStation station)
        {
            Texture2D atlas = station.OwnAsset(BuildAtlas());
            Texture2D hairline = station.OwnAsset(BuildHairline());
            var materials = new RefinedPourOverMaterials
            {
                // 粉體烤漆的霧面黑：太黑會在暖色的燈下變成一塊剪影，留一點灰
                Black = Lit(station, "PourOverBlack", new Color(0.055f, 0.055f, 0.06f), 0.34f, 0f),
                Gloss = Lit(station, "PourOverGloss", new Color(0.018f, 0.018f, 0.02f), 0.86f, 0f),
                // 不鏽鋼：同咖啡廳的不鏽鋼，不畫燈光的亮點（近距離的點光源在金屬上會變成一大塊白），加一層繞著圈的細髮絲紋
                Steel = NoLightHighlights(Lit(station, "PourOverSteel", new Color(0.76f, 0.76f, 0.77f), 0.62f, 1f, hairline)),
                Ceramic = Lit(station, "PourOverCeramic", new Color(0.93f, 0.92f, 0.89f), 0.78f, 0f),
                Glass = MakeGlass(station, "PourOverGlass", new Color(0.86f, 0.92f, 0.94f, 0.13f), 0.94f),
                Coffee = Lit(station, "PourOverCoffee", new Color(0.27f, 0.125f, 0.05f), 0.88f, 0f),
                Atlas = Lit(station, "PourOverAtlas", Color.white, 0.28f, 0f, atlas),
                Water = Lit(station, "PourOverWater", new Color(0.82f, 0.89f, 0.95f), 0.95f, 0f),
                Hopper = MakeGlass(station, "PourOverHopper", new Color(0.72f, 0.75f, 0.78f, 0.24f), 0.9f),
                Chrome = NoLightHighlights(Lit(station, "PourOverChrome", new Color(0.83f, 0.83f, 0.84f), 0.86f, 1f)),
            };
            materials.Steel.SetTextureScale("_BaseMap", new Vector2(1f, 30f));
            return materials;
        }

        /// <summary>整張貼圖（不鏽鋼的髮絲紋用：u 繞著圈、v 沿著輪廓線，材質的 tiling 讓紋路變細）。</summary>
        public static readonly Rect FullUv = new Rect(0f, 0f, 1f, 1f);

        /// <summary>純色格子在貼圖上的範圍（只取格子正中間的一小塊，mipmap 不會混到旁邊）。</summary>
        public static Rect CellUv(Cell cell)
        {
            int index = (int)cell;
            int column = index % 4, row = index / 4;
            const float cellSize = 0.125f;
            return new Rect(0.5f + (column + 0.35f) * cellSize, (row + 0.35f) * cellSize, cellSize * 0.3f, cellSize * 0.3f);
        }

        static Rect Region(int column, int row)
        {
            // 每一塊四邊各縮 3 像素（mipmap 不會混到旁邊的區塊）
            const float pad = 3f / Size;
            return new Rect(column * 0.5f + pad, row * 0.5f + pad, 0.5f - 2f * pad, 0.5f - 2f * pad);
        }

        static Material Lit(BarStation station, string name, Color color, float smoothness, float metallic, Texture2D texture = null)
        {
            var m = new Material(CarMeshes.DefaultMaterial) { name = name };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            if (texture != null) m.SetTexture("_BaseMap", texture);
            return station.Own(m);
        }

        /// <summary>不畫燈光的亮點，只留環境的反射（同 ApartmentMaterials.NoLightHighlights）。</summary>
        static Material NoLightHighlights(Material m)
        {
            m.SetFloat("_SpecularHighlights", 0f);
            m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            return m;
        }

        /// <summary>透明的玻璃（同 ApartmentMaterials.Glass 的設定：底色依透明度淡掉，燈光的亮點保留）。不做即時的反射、折射。</summary>
        static Material MakeGlass(BarStation station, string name, Color color, float smoothness)
        {
            Material m = Lit(station, name, color, smoothness, 0f);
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
            return m;
        }

        // ---- 拼貼貼圖（每次都一樣：固定的亂數種子） ----

        static Texture2D BuildAtlas()
        {
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true)
            {
                name = "PourOverAtlas",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4,
            };
            var pixels = new Color32[Size * Size];
            var random = new System.Random(4317);
            Wood(pixels, 0, Block, random);
            Beans(pixels, Block, Block, random);
            Grounds(pixels, 0, 0, random);
            Cells(pixels, Block, 0);
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        /// <summary>
        /// 不鏽鋼的髮絲紋（灰階，紋路是一條一條橫的：沿著 u 不變、沿著 v 變），像車床上拉絲的不鏽鋼。可以重複（wrap = Repeat）。
        /// </summary>
        static Texture2D BuildHairline()
        {
            const int width = 16, height = 128;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, true)
            {
                name = "PourOverHairline",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4,
            };
            var pixels = new Color32[width * height];
            var random = new System.Random(9127);
            for (int y = 0; y < height; y++)
            {
                float row = 0.93f + 0.02f * Mathf.Sin(y * 0.9f) + 0.035f * (Next(random) - 0.5f);
                for (int x = 0; x < width; x++)
                {
                    byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(255f * (row + 0.008f * (Next(random) - 0.5f))), 0, 255);
                    pixels[y * width + x] = new Color32(g, g, g, 255);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        static float Next(System.Random random)
        {
            return (float)random.NextDouble();
        }

        static void Set(Color32[] pixels, int x, int y, Color color)
        {
            pixels[y * Size + x] = color;
        }

        /// <summary>淺色的木頭（手沖架、壺的握把）：直紋沿著 v，緩慢彎曲，加幾條深色的年輪線。</summary>
        static void Wood(Color32[] pixels, int x0, int y0, System.Random random)
        {
            var light = new Color(0.80f, 0.62f, 0.43f);
            var dark = new Color(0.60f, 0.43f, 0.28f);
            var column = new float[Block];
            float phase = Next(random) * 6f;
            for (int x = 0; x < Block; x++)
                column[x] = 0.55f + 0.18f * Mathf.Sin(x * 0.23f + phase) + 0.12f * Mathf.Sin(x * 0.71f + 2.3f * phase) + 0.14f * (Next(random) - 0.5f);
            for (int y = 0; y < Block; y++)
            {
                for (int x = 0; x < Block; x++)
                {
                    float warp = 2.5f * Mathf.Sin(y * 0.045f + x * 0.03f) + 1.2f * Mathf.Sin(y * 0.13f);
                    int sx = Mathf.Clamp(Mathf.RoundToInt(x + warp), 0, Block - 1);
                    float t = column[sx] + 0.05f * (Next(random) - 0.5f);
                    float ring = Mathf.Abs(Mathf.Sin((x + warp) * 0.105f + phase));
                    if (ring < 0.05f) t -= 0.35f;
                    Set(pixels, x0 + x, y0 + y, Color.Lerp(dark, light, Mathf.Clamp01(t)));
                }
            }
        }

        /// <summary>從上面看的一層咖啡豆（中焙）：橢圓的豆子、中間一條彎的溝、一邊亮一邊暗；豆子之間是暗的縫。</summary>
        static void Beans(Color32[] pixels, int x0, int y0, System.Random random)
        {
            var gap = new Color(0.10f, 0.06f, 0.04f);
            var crease = new Color(0.09f, 0.05f, 0.03f);
            for (int y = 0; y < Block; y++)
                for (int x = 0; x < Block; x++)
                    Set(pixels, x0 + x, y0 + y, gap);
            // 一顆豆子約 1 公分長（貼在豆杯的頂面上，1 像素約 0.5 公釐）；疊得密密的，縫只剩一點點
            for (int k = 0; k < 170; k++)
            {
                float cx = Next(random) * Block, cy = Next(random) * Block;
                float angle = Next(random) * Mathf.PI;
                float a = 8.5f + 1.8f * Next(random), b = a * (0.64f + 0.08f * Next(random));
                var tint = new Color(0.42f + 0.07f * Next(random), 0.25f + 0.04f * Next(random), 0.14f + 0.03f * Next(random));
                float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
                int reach = Mathf.CeilToInt(a) + 1;
                for (int py = Mathf.Max(0, (int)cy - reach); py <= Mathf.Min(Block - 1, (int)cy + reach); py++)
                {
                    for (int px = Mathf.Max(0, (int)cx - reach); px <= Mathf.Min(Block - 1, (int)cx + reach); px++)
                    {
                        float dx = px + 0.5f - cx, dy = py + 0.5f - cy;
                        float u = dx * cos + dy * sin, v = -dx * sin + dy * cos;
                        float e = (u / a) * (u / a) + (v / b) * (v / b);
                        if (e > 1f) continue;
                        float shade = 0.72f + 0.38f * (1f - e) + 0.16f * (v / b);
                        Color c = tint * shade;
                        if (Mathf.Abs(v - 0.18f * b * Mathf.Sin(u / a * Mathf.PI)) < 0.75f && Mathf.Abs(u) < a * 0.85f) c = crease;
                        c.a = 1f;
                        Set(pixels, x0 + px, y0 + py, c);
                    }
                }
            }
        }

        /// <summary>磨好的粉（中細研磨）：淺棕色的底，加深色、淺色的小顆粒。</summary>
        static void Grounds(Color32[] pixels, int x0, int y0, System.Random random)
        {
            var baseColor = new Color(0.50f, 0.34f, 0.22f);
            var darkSpeck = new Color(0.30f, 0.19f, 0.12f);
            var lightSpeck = new Color(0.66f, 0.49f, 0.33f);
            for (int y = 0; y < Block; y++)
            {
                for (int x = 0; x < Block; x++)
                {
                    float r = Next(random);
                    Color c = r < 0.07f ? darkSpeck : (r > 0.95f ? lightSpeck : baseColor * (0.86f + 0.24f * Next(random)));
                    c.a = 1f;
                    Set(pixels, x0 + x, y0 + y, c);
                }
            }
        }

        static void Cells(Color32[] pixels, int x0, int y0)
        {
            const int cell = Block / 4;
            for (int y = 0; y < Block; y++)
            {
                for (int x = 0; x < Block; x++)
                {
                    int index = (y / cell) * 4 + x / cell;
                    Color c = index < CellColors.Length ? CellColors[index] : Color.gray;
                    Set(pixels, x0 + x, y0 + y, c);
                }
            }
        }
    }
}
