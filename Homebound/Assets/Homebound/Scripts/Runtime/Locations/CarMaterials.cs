using UnityEngine;
using UnityEngine.Rendering;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 車廂用的材質。每種材質整個車廂共用一份（上千個零件也只有二十幾個材質）。
    /// 配色是乾淨的動漫風通勤電車，不模仿任何真實業者。貼圖全部用程式產生：
    /// 座椅布紋、地板顆粒、窗外夜景、門上螢幕，不需要下載素材，也沒有授權問題。
    /// 材質從管線的預設材質（URP Lit）複製。
    /// 注意：材質在執行時才建立，打包時透明和發光的 shader 變體可能被剔除；
    /// M7 打包前要改成材質資產或加上 shader variant collection（DESIGN.md §6 U14）。
    /// </summary>
    public sealed class CarMaterials
    {
        public Material Wall;
        public Material WallLower;
        public Material Ceiling;
        public Material Floor;
        public Material FloorDoor;
        public Material Yellow;
        public Material Seat;
        public Material PrioritySeat;
        public Material SeatBase;
        public Material Stainless;
        public Material DoorSteel;
        public Material Rubber;
        public Material StrapBand;
        public Material StrapRing;
        public Material PriorityStrapRing;
        public Material Partition;
        public Material PartitionGlass;
        public Material Glass;
        public Material Rack;
        public Material Led;
        public Material Screen;
        public Material ScreenHousing;
        public Material Backdrop;
        public Material Dark;
        public Material Vent;
        public Material ButtonOpen;
        public Material ButtonClose;

        /// <summary>座椅布的顏色（之後想換配色改這裡）。</summary>
        public static readonly Color SeatColor = new Color(0.20f, 0.38f, 0.52f);
        /// <summary>優先席的顏色。</summary>
        public static readonly Color PrioritySeatColor = new Color(0.72f, 0.27f, 0.29f);

        public static CarMaterials Create(int seed)
        {
            var random = new System.Random(seed);
            Texture2D weave = WeaveTexture(random);
            Texture2D speckle = SpeckleTexture(random);
            Texture2D city = NightCityTexture(random);
            Texture2D screen = ScreenTexture();

            var m = new CarMaterials
            {
                Wall = Lit(new Color(0.90f, 0.90f, 0.87f), 0.35f),
                WallLower = Lit(new Color(0.82f, 0.83f, 0.81f), 0.4f),
                Ceiling = Lit(new Color(0.95f, 0.95f, 0.94f), 0.2f),
                Floor = Lit(new Color(0.63f, 0.61f, 0.57f), 0.3f, 0f, speckle, new Vector2(TrainCarSpec.InteriorWidth / 0.6f, TrainCarSpec.InteriorLength / 0.6f)),
                FloorDoor = Lit(new Color(0.47f, 0.46f, 0.44f), 0.3f, 0f, speckle, new Vector2(2f, 3f)),
                Yellow = Lit(new Color(0.95f, 0.78f, 0.15f), 0.3f),
                Seat = Lit(SeatColor, 0.12f, 0f, weave, new Vector2(2f, 2f)),
                PrioritySeat = Lit(PrioritySeatColor, 0.12f, 0f, weave, new Vector2(2f, 2f)),
                SeatBase = Lit(new Color(0.30f, 0.31f, 0.33f), 0.5f, 0.5f),
                Stainless = Lit(new Color(0.80f, 0.81f, 0.83f), 0.78f, 1f),
                DoorSteel = Lit(new Color(0.74f, 0.75f, 0.77f), 0.6f, 0.9f),
                Rubber = Lit(new Color(0.08f, 0.08f, 0.09f), 0.3f),
                StrapBand = Lit(new Color(0.88f, 0.88f, 0.86f), 0.4f),
                StrapRing = Lit(new Color(0.96f, 0.96f, 0.95f), 0.65f),
                PriorityStrapRing = Lit(new Color(0.98f, 0.80f, 0.12f), 0.6f),
                Partition = Lit(new Color(0.88f, 0.88f, 0.86f), 0.45f),
                PartitionGlass = Transparent(new Color(0.86f, 0.90f, 0.94f, 0.38f), 0.85f),
                Glass = Transparent(new Color(0.70f, 0.82f, 0.90f, 0.16f), 0.95f),
                Rack = Lit(new Color(0.32f, 0.33f, 0.35f), 0.5f, 0.6f),
                Led = Emissive(new Color(1f, 0.98f, 0.94f), 2.6f, null),
                Screen = Emissive(Color.white, 1.1f, screen),
                ScreenHousing = Lit(new Color(0.12f, 0.12f, 0.13f), 0.5f),
                Backdrop = Emissive(Color.white, 1.0f, city, new Vector2(10f, 1f)),
                Vent = Lit(new Color(0.62f, 0.63f, 0.64f), 0.3f),
                Dark = Lit(new Color(0.02f, 0.02f, 0.03f), 0.1f),
                ButtonOpen = Lit(new Color(0.30f, 0.72f, 0.40f), 0.5f),
                ButtonClose = Lit(new Color(0.85f, 0.32f, 0.30f), 0.5f),
            };
            return m;
        }

        // ---- 材質 ----

        static Material Lit(Color color, float smoothness, float metallic = 0f, Texture2D texture = null, Vector2? tiling = null)
        {
            var m = new Material(CarMeshes.DefaultMaterial);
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

        static Material Emissive(Color color, float intensity, Texture2D texture, Vector2? tiling = null)
        {
            Material m = Lit(texture != null ? Color.black : color, 0.2f);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.SetColor("_EmissionColor", color * intensity);
            if (texture != null)
            {
                m.SetTexture("_EmissionMap", texture);
                // URP Lit 的發光貼圖和底色貼圖共用同一組 tiling
                m.SetTexture("_BaseMap", texture);
                m.SetTextureScale("_BaseMap", tiling ?? Vector2.one);
            }
            return m;
        }

        static Material Transparent(Color color, float smoothness)
        {
            Material m = Lit(color, smoothness);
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

        // ---- 程式產生的貼圖 ----

        static Texture2D NewTexture(string name, int width, int height)
        {
            return new Texture2D(width, height, TextureFormat.RGBA32, true)
            {
                name = name,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
            };
        }

        /// <summary>座椅布紋（灰階，由材質顏色上色）：斜紋加一點雜訊。</summary>
        static Texture2D WeaveTexture(System.Random random)
        {
            const int size = 128;
            Texture2D tex = NewTexture("SeatWeave", size, size);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float twill = ((x + y) % 6) < 3 ? 1f : 0.9f;
                    float cross = (x % 4 == 0 || y % 4 == 0) ? 0.96f : 1f;
                    float v = twill * cross - (float)random.NextDouble() * 0.07f;
                    pixels[y * size + x] = new Color(v, v, v, 1f);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(true);
            return tex;
        }

        /// <summary>地板顆粒（灰階）：大部分是細雜訊，少數深色和淺色顆粒。</summary>
        static Texture2D SpeckleTexture(System.Random random)
        {
            const int size = 256;
            Texture2D tex = NewTexture("FloorSpeckle", size, size);
            var pixels = new Color[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                double r = random.NextDouble();
                float v = 0.92f + (float)random.NextDouble() * 0.08f;
                if (r < 0.02) v = 0.62f;
                else if (r < 0.035) v = 1f;
                pixels[i] = new Color(v, v, v, 1f);
            }
            tex.SetPixels(pixels);
            tex.Apply(true);
            return tex;
        }

        /// <summary>窗外夜景：深藍漸層的天空、大樓剪影和亮著的窗戶、街燈。當發光貼圖用。</summary>
        static Texture2D NightCityTexture(System.Random random)
        {
            const int width = 1024;
            const int height = 256;
            Texture2D tex = NewTexture("NightCity", width, height);
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float t = (float)y / (height - 1);
                Color sky = Color.Lerp(new Color(0.09f, 0.07f, 0.13f), new Color(0.015f, 0.02f, 0.05f), t);
                for (int x = 0; x < width; x++) pixels[y * width + x] = sky;
            }

            // 兩層大樓：遠的比較暗、比較矮
            for (int layer = 0; layer < 2; layer++)
            {
                int x = 0;
                while (x < width)
                {
                    int w = random.Next(18, 70);
                    int h = layer == 0 ? random.Next(40, 130) : random.Next(70, 210);
                    Color body = layer == 0 ? new Color(0.035f, 0.04f, 0.06f) : new Color(0.02f, 0.022f, 0.032f);
                    float lit = layer == 0 ? 0.25f : 0.38f;
                    for (int px = x; px < Mathf.Min(x + w, width); px++)
                        for (int py = 0; py < h; py++)
                            pixels[py * width + px] = body;
                    for (int wy = 6; wy < h - 6; wy += 8)
                    {
                        for (int wx = x + 3; wx < Mathf.Min(x + w - 3, width - 3); wx += 7)
                        {
                            if (random.NextDouble() > lit) continue;
                            bool warm = random.NextDouble() < 0.7;
                            float b = 0.5f + (float)random.NextDouble() * 0.5f;
                            Color c = (warm ? new Color(1f, 0.82f, 0.52f) : new Color(0.72f, 0.84f, 1f)) * b * (layer == 0 ? 0.7f : 1f);
                            for (int dy = 0; dy < 4; dy++)
                                for (int dx = 0; dx < 3; dx++)
                                    pixels[(wy + dy) * width + wx + dx] = c;
                        }
                    }
                    x += w + random.Next(0, 6);
                }
            }

            // 街燈：靠下方的小亮點
            for (int i = 0; i < 60; i++)
            {
                int sx = random.Next(2, width - 2);
                int sy = random.Next(4, 26);
                var c = new Color(1f, 0.7f, 0.35f);
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                        pixels[(sy + dy) * width + sx + dx] = c * (dx == 0 && dy == 0 ? 1f : 0.45f);
            }

            tex.SetPixels(pixels);
            tex.Apply(true);
            return tex;
        }

        /// <summary>門上方的車內螢幕：藍色標題列、白底的資訊欄和幾塊代表文字的灰色方塊（不寫真實站名）。</summary>
        static Texture2D ScreenTexture()
        {
            const int width = 128;
            const int height = 72;
            Texture2D tex = NewTexture("CarScreen", width, height);
            tex.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Color c;
                    if (y >= 56) c = new Color(0.10f, 0.32f, 0.78f);
                    else if (y >= 8) c = new Color(0.93f, 0.95f, 0.97f);
                    else c = new Color(0.12f, 0.55f, 0.30f);
                    bool textRow = (y >= 36 && y < 48) || (y >= 18 && y < 26);
                    bool textBlock = textRow && x >= 10 && x < 104 && (x / 9) % 3 != 2;
                    if (textBlock) c = new Color(0.25f, 0.27f, 0.32f);
                    if (y >= 60 && y < 68 && x >= 8 && x < 60) c = Color.white;
                    if (y >= 14 && y < 42 && x >= 108 && x < 120 && (x - 108) < (y - 14) / 2) c = new Color(0.95f, 0.55f, 0.12f);
                    pixels[y * width + x] = c;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(true);
            return tex;
        }
    }
}
