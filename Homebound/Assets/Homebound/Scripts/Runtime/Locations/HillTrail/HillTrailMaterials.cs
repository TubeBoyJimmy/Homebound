using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 山上的步道用的材質。每種材質整個地點共用一份；貼圖全部用程式產生（落葉的地面、步道的土、樹葉、光斑、鱗雲、遠景的森林、城市的地圖、
    /// 房子的窗、木板、圓木、樹皮、屋頂、方位盤的盤面、路標的圖案）。沒有任何文字、數字、標誌、品牌。
    /// <list type="bullet">
    /// <item>人造物（平台、涼亭、長椅、桌子、路標、方位盤、便當）：URP Lit（從 <see cref="CarMeshes.DefaultMaterial"/> 複製）。</item>
    /// <item>自然物和遠景：自己的著色器 Homebound/Hill Nature（風、逆光的樹葉、地上的光斑），天空：Homebound/Hill Sky。
    /// prefab 上的 <see cref="HillTrailLocation"/> 引用兩個範本材質（Content/Locations/HillTrail/），建置出來的遊戲一定帶著這兩個著色器；
    /// 這裡用範本複製一份來改（只登記複本，範本是資產，不能刪）。沒有範本時（測試直接建地點）用 Shader.Find。</item>
    /// </list>
    /// 建出來的貼圖、材質都加進 generated，地點刪掉時一起刪掉。
    /// 注意：和其他地點一樣，材質在執行時才建立，M7 打包前要改成材質資產或加上 shader variant collection（DESIGN.md §6 U14）。
    /// </summary>
    public sealed class HillTrailMaterials
    {
        public const string NatureShaderName = "Homebound/Hill Nature";
        public const string SkyShaderName = "Homebound/Hill Sky";

        /// <summary>風往哪裡吹（xz）：晚秋的西北風（從右後方往左前方吹，觀景台下的芒草往城市那一邊彎；推估）。</summary>
        public static readonly Vector4 WindDirection = new Vector4(-0.6f, 0f, 0.8f, 0f);

        // 人造物（URP Lit）
        public Material DeckBoards, Timber, TableWood, BenchSeat, LogBark, LogTop, Roof, Concrete, Granite, DiscFace, Stone, SignBoard, SignPicture, Rope;
        /// <summary>小東西的顏色（便當的菜、筷子、樹根的切口……）：調色盤，不同顏色合併成同一個網格。</summary>
        public HomeStreetPalette Props;
        // 自然物和遠景（Hill Nature）
        public Material Foliage, FoliageCards, Grass, Ground, FarLand, CityGround, Buildings, FarPlain, Mountains;
        // 天空（Hill Sky）
        public Material Sky;

        /// <summary>不投影的材質：發光的、貼在地上的、很細的、遠景。</summary>
        public readonly HashSet<Material> NoShadow = new HashSet<Material>();

        /// <summary>小東西在調色盤上的顏色（第 i 個對應 <see cref="HillTrailColor"/> 的第 i 種）。</summary>
        public static readonly Color[] PropColors =
        {
            new Color(0.93f, 0.92f, 0.88f), // 白飯
            new Color(0.07f, 0.06f, 0.06f), // 黑芝麻、海苔
            new Color(0.70f, 0.13f, 0.14f), // 梅干、小番茄
            new Color(0.96f, 0.80f, 0.32f), // 玉子燒
            new Color(0.62f, 0.38f, 0.17f), // 炸雞塊
            new Color(0.24f, 0.46f, 0.16f), // 花椰菜、生菜
            new Color(0.72f, 0.54f, 0.34f), // 曲げわっぱ（便當盒的木頭）
            new Color(0.05f, 0.045f, 0.045f), // 黑色的便當盒（漆）
            new Color(0.48f, 0.10f, 0.08f), // 便當盒的內側（朱漆）
            new Color(0.80f, 0.70f, 0.52f), // 筷子
            new Color(0.86f, 0.42f, 0.20f), // 胡蘿蔔
            new Color(0.62f, 0.50f, 0.36f), // 圓木的切口
            new Color(0.95f, 0.62f, 0.62f), // 魚板的粉紅
        };

        readonly List<Object> _generated;

        HillTrailMaterials(List<Object> generated)
        {
            _generated = generated;
        }

        public bool CastsShadows(Material m) => !NoShadow.Contains(m);

        /// <summary>葉叢的貼圖：a 低於這個不畫。</summary>
        public const float LeafCutoff = 0.5f;

        public static Vector2 Uv(HillTrailColor color) => HomeStreetPalette.Uv((int)color);

        /// <summary>兩個著色器的範本材質（prefab 上的引用；沒有時是 null）。</summary>
        public struct Templates
        {
            public Material Nature;
            public Material Sky;
        }

        public static HillTrailMaterials Create(int seed, List<Object> generated, Templates templates)
        {
            var m = new HillTrailMaterials(generated);

            // ---- 貼圖 ----
            Texture2D leaves = m.Track(LeafTexture(seed));
            Texture2D litter = m.Track(LitterTexture(seed + 1));
            Texture2D earth = m.Track(EarthTexture(seed + 2));
            Texture2D dapples = m.Track(DappleTexture(seed + 3));
            Texture2D clouds = m.Track(CloudTexture(seed + 4));
            Texture2D cluster = m.Track(LeafClusterTexture(seed + 15));
            Texture2D canopy = m.Track(CanopyTexture(seed + 5));
            Texture2D city = m.Track(HillTrailPanorama.CityTexture(seed + 6));
            Texture2D windows = m.Track(WindowTexture());
            Texture2D planks = m.Track(PlankTexture(seed + 7, "HillDeckPlanks", 8, 0.012f));
            Texture2D seatPlanks = m.Track(PlankTexture(seed + 8, "HillSeatPlanks", 4, 0.035f));
            Texture2D grain = m.Track(GrainTexture(seed + 9));
            Texture2D bark = m.Track(BarkTexture(seed + 10));
            Texture2D logTop = m.Track(LogTopTexture(seed + 11));
            Texture2D roof = m.Track(RoofTexture());
            Texture2D concrete = m.Track(ConcreteTexture(seed + 12));
            Texture2D granite = m.Track(GraniteTexture(seed + 13));
            Texture2D stone = m.Track(StoneTexture(seed + 14));
            Texture2D disc = m.Track(DiscTexture());
            Texture2D signs = m.Track(SignTexture());
            Texture2D white = m.Track(SolidTexture("HillWhite", Color.white));

            // ---- 人造物 ----
            // 觀景台的地板：風化的杉木（灰褐色），一片 12 公分寬，沿 X 鋪（一張貼圖 = 1 公尺）
            m.DeckBoards = m.Lit("HillDeckBoards", new Color(0.60f, 0.50f, 0.40f), 0.08f, 0f, planks, 1f);
            // 柱子、樑、欄杆：塗了防腐漆的深褐色木頭
            m.Timber = m.Lit("HillTimber", new Color(0.36f, 0.25f, 0.17f), 0.22f, 0f, grain, 1f);
            // 桌子、長椅（木頭的本色）
            m.TableWood = m.Lit("HillTableWood", new Color(0.66f, 0.50f, 0.34f), 0.25f, 0f, grain, 1f);
            m.BenchSeat = m.Lit("HillBenchSeat", new Color(0.66f, 0.50f, 0.34f), 0.25f, 0f, seatPlanks, 0.5f);
            m.LogBark = m.Lit("HillLogBark", new Color(0.40f, 0.33f, 0.26f), 0.08f, 0f, bark, 1f);
            m.LogTop = m.Lit("HillLogTop", new Color(0.74f, 0.60f, 0.44f), 0.2f, 0f, logTop, 1f);
            // 涼亭的屋頂：深褐色的金屬板（立平葺き的縫）
            m.Roof = m.Lit("HillRoof", new Color(0.24f, 0.20f, 0.17f), 0.35f, 0.25f, roof, 1f);
            m.Concrete = m.Lit("HillConcrete", new Color(0.64f, 0.62f, 0.58f), 0.15f, 0f, concrete, 2f);
            m.Granite = m.Lit("HillGranite", new Color(0.60f, 0.59f, 0.57f), 0.35f, 0f, granite, 1f);
            // 方位盤：青銅的盤面（刻線和圖形，沒有字）
            m.DiscFace = m.Lit("HillDirectionDisc", Color.white, 0.55f, 0.65f, disc, 1f);
            m.Stone = m.Lit("HillStone", new Color(0.50f, 0.49f, 0.46f), 0.15f, 0f, stone, 1.2f);
            m.SignBoard = m.Lit("HillSignBoard", new Color(0.46f, 0.33f, 0.22f), 0.2f, 0f, grain, 1f);
            // 路標上的圖案（山頂、涼亭、往下的階梯；一張貼圖三格，沒有字）
            m.SignPicture = m.Lit("HillSignPicture", Color.white, 0.2f, 0f, signs, 1f);
            m.Rope = m.Lit("HillRope", new Color(0.72f, 0.64f, 0.48f), 0.1f, 0f);
            m.Props = m.Palette("HillProps", PropColors, 0.35f, 0f);

            // ---- 自然物（Hill Nature） ----
            // 樹葉：頂點色是每一團的顏色（綠、黃綠、黃、橘、紅混在一起），紋理是灰階的葉子明暗
            m.Foliage = m.Nature(templates.Nature, "HillFoliage", 0, leaves, 1.4f);
            m.Foliage.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Back);
            m.Foliage.SetFloat("_WindStrength", 0.06f);
            m.Foliage.SetFloat("_WindSpeed", 1.15f);
            m.Foliage.SetFloat("_Flutter", 0.008f);
            m.Foliage.SetFloat("_Translucency", 0.55f);
            m.Foliage.SetFloat("_Wrap", 0.45f);
            // 樹冠外圍的葉叢：一片一片的小方片，貼圖的透明處剪掉（兩面都畫）；法線是樹冠的球面的法線，明暗和樹冠一致
            m.FoliageCards = m.Nature(templates.Nature, "HillFoliageCards", 0, cluster, 1f);
            m.FoliageCards.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            m.FoliageCards.SetFloat("_AlphaClip", LeafCutoff);
            m.FoliageCards.SetFloat("_WindStrength", 0.06f);
            m.FoliageCards.SetFloat("_WindSpeed", 1.15f);
            m.FoliageCards.SetFloat("_Flutter", 0.012f);
            m.FoliageCards.SetFloat("_Translucency", 0.65f);
            m.FoliageCards.SetFloat("_Wrap", 0.45f);
            // 草（芒草、笹、路邊的雜草）：兩面都畫，穗逆光時發亮
            m.Grass = m.Nature(templates.Nature, "HillGrass", 1, white, 1f);
            m.Grass.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            m.Grass.SetFloat("_WindStrength", 0.11f);
            m.Grass.SetFloat("_WindSpeed", 1.35f);
            m.Grass.SetFloat("_Flutter", 0f);
            m.Grass.SetFloat("_Translucency", 0.75f);
            m.Grass.SetFloat("_Wrap", 0.6f);
            // 地面：落葉的地面（一張 = 4 公尺）和步道的土（一張 = 3 公尺），樹蔭裡有光斑
            m.Ground = m.Nature(templates.Nature, "HillGround", 2, litter, 0.25f);
            m.Ground.SetTexture("_DetailMap", earth);
            m.Ground.SetFloat("_DetailScale", 1f / 3f);
            m.Ground.SetTexture("_DappleTex", dapples);
            m.Ground.SetFloat("_DappleScale", 0.32f);
            m.Ground.SetFloat("_DappleStrength", 0.95f);
            m.Ground.SetFloat("_DappleSway", 0.05f);
            // 遠景：山坡的樹冠（一張 = 40 公尺）、城市的地圖（一張就是整片）、房子的窗（一格一個窗）、遠山
            m.FarLand = m.Nature(templates.Nature, "HillFarLand", 3, canopy, 1f / 40f);
            // 從遠處看的森林很暗（樹冠互相遮住、太陽又低）：太亮的話，平平的一片加上偏藍的天光，看起來像湖（2026-12-10 截圖）
            m.FarLand.SetColor("_BaseColor", new Color(0.62f, 0.60f, 0.52f));
            m.CityGround = m.Nature(templates.Nature, "HillCityGround", 3, city, 1f);
            m.Buildings = m.Nature(templates.Nature, "HillBuildings", 3, windows, 1f);
            // 遠景的屋頂、高架橋、電車：只有頂點色（白色的紋理；不用窗的紋理，遠的時候 mipmap 不會把窗的顏色混進來）
            m.FarPlain = m.Nature(templates.Nature, "HillFarPlain", 3, white, 1f);
            m.Mountains = m.Nature(templates.Nature, "HillMountains", 3, canopy, 1f / 60f);
            m.Mountains.SetFloat("_AmbientBoost", 1.1f);
            // 遠山自己帶著空氣透視的顏色（一層比一層淡、偏藍）：霧只加一部分，三層才分得出來
            m.Mountains.SetFloat("_FogAmount", 0.7f);

            // ---- 天空 ----
            m.Sky = m.FromTemplate(templates.Sky, SkyShaderName, "HillSky");
            m.Sky.SetTexture("_CloudTex", clouds);

            foreach (Material noShadow in new[] { m.Ground, m.Grass, m.FarLand, m.CityGround, m.Buildings, m.FarPlain, m.Mountains, m.Sky, m.Concrete, m.DiscFace, m.SignPicture, m.Props.Material, m.Rope })
                m.NoShadow.Add(noShadow);
            return m;
        }

        // ---- 材質 ----

        T Track<T>(T asset) where T : Object
        {
            _generated?.Add(asset);
            return asset;
        }

        /// <summary>URP Lit。texture 的一張代表 tileMeters 公尺（UV 以公尺計算時）。</summary>
        Material Lit(string name, Color color, float smoothness, float metallic = 0f, Texture2D texture = null, float tileMeters = 1f)
        {
            var m = new Material(CarMeshes.DefaultMaterial) { name = name };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            if (texture != null)
            {
                m.SetTexture("_BaseMap", texture);
                m.SetTextureScale("_BaseMap", Vector2.one / tileMeters);
            }
            return Track(m);
        }

        /// <summary>調色盤材質（見 <see cref="HomeStreetPalette"/>）：底色是白的，顏色全部來自貼圖。</summary>
        HomeStreetPalette Palette(string name, Color[] colors, float smoothness, float metallic)
        {
            Texture2D texture = Track(HomeStreetPalette.CreateTexture(name, colors));
            return new HomeStreetPalette(Lit(name, Color.white, smoothness, metallic, texture, 1f), texture);
        }

        /// <summary>範本複製一份（沒有範本時用 Shader.Find 找同一個著色器），登記起來。</summary>
        Material FromTemplate(Material template, string shaderName, string name)
        {
            Material m;
            if (template != null)
            {
                m = new Material(template);
            }
            else
            {
                Shader shader = Shader.Find(shaderName);
                if (shader == null)
                {
                    Debug.LogError($"山上的步道：找不到著色器 {shaderName}，改用預設材質（樹和天空會畫錯）");
                    m = new Material(CarMeshes.DefaultMaterial);
                }
                else
                {
                    m = new Material(shader);
                }
            }
            m.name = name;
            m.enableInstancing = true;
            return Track(m);
        }

        /// <summary>Hill Nature 的材質：mode（0 樹葉、1 草、2 地面、3 遠景）、紋理、紋理的密度（每公尺幾張）。</summary>
        Material Nature(Material template, string name, int mode, Texture2D texture, float scale)
        {
            Material m = FromTemplate(template, NatureShaderName, name);
            m.SetFloat("_Mode", mode);
            m.SetTexture("_BaseMap", texture);
            m.SetFloat("_MapScale", scale);
            m.SetVector("_WindDirection", WindDirection);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_AmbientBoost", 1f);
            m.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Back);
            m.SetFloat("_DappleStrength", 0f);
            return m;
        }

        // ---- 程式產生的貼圖 ----

        static float Hash(int x, int y, int seed) => HomeStreetMaterials.Hash01(x, y, seed);
        static float Fbm(float u, float v, int period, int octaves, int seed) => HomeStreetMaterials.Fbm(u, v, period, octaves, seed);
        static float Noise(float x, float y, int period, int seed) => HomeStreetMaterials.ValueNoise(x, y, period, seed);
        static Texture2D NewTexture(string name, int width, int height, bool clamp = false) => HomeStreetMaterials.NewTexture(name, width, height, clamp);
        static Texture2D Finish(Texture2D tex, Color[] pixels) => HomeStreetMaterials.Finish(tex, pixels);
        static Color Gray(float v) => new Color(v, v, v, 1f);

        static Texture2D SolidTexture(string name, Color color)
        {
            Texture2D tex = NewTexture(name, 4, 4);
            var p = new Color[16];
            for (int i = 0; i < p.Length; i++) p[i] = color;
            return Finish(tex, p);
        }

        /// <summary>
        /// 在可以無縫重複的貼圖上蓋一片橢圓（落葉、光斑、鱗雲的一小團）：中心 (cx, cy)、半徑 (rx, ry)、轉角；
        /// blend(舊的顏色, 這一點在橢圓裡的深度 0–1) 回傳新的顏色。超出邊界的部分從另一邊繞回來。
        /// </summary>
        static void Stamp(Color[] p, int size, float cx, float cy, float rx, float ry, float angle, System.Func<Color, float, Color> blend)
        {
            float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
            int r = Mathf.CeilToInt(Mathf.Max(rx, ry)) + 1;
            for (int dy = -r; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    float u = (dx * c + dy * s) / rx, v = (-dx * s + dy * c) / ry;
                    float d = u * u + v * v;
                    if (d >= 1f) continue;
                    int x = HomeStreetMaterials.Mod(Mathf.RoundToInt(cx) + dx, size);
                    int y = HomeStreetMaterials.Mod(Mathf.RoundToInt(cy) + dy, size);
                    p[y * size + x] = blend(p[y * size + x], 1f - d);
                }
            }
        }

        /// <summary>樹葉（一張 = 1/1.4 公尺）：很多小葉片的明暗、透光的亮點、葉縫的暗處（灰階偏暖，乘上頂點色）。</summary>
        static Texture2D LeafTexture(int seed)
        {
            const int size = 256;
            Texture2D tex = NewTexture("HillLeaves", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float clump = Fbm(u, v, 8, 3, seed);
                    float leaf = Noise(u * 48f, v * 48f, 48, seed + 7);
                    float g = Mathf.Clamp01(0.62f + clump * 0.42f + (leaf - 0.5f) * 0.55f);
                    if (leaf < 0.18f) g *= 0.6f; // 葉縫
                    float warm = (Fbm(u, v, 4, 2, seed + 3) - 0.5f) * 0.12f;
                    p[y * size + x] = new Color(g * (1f + warm), g, g * (1f - warm), 1f);
                }
            }
            return Finish(tex, p);
        }

        /// <summary>
        /// 落葉的地面（一張 = 4 公尺，128 像素／公尺）：深褐色的腐葉土上鋪滿落葉——大部分是枯葉的咖啡色和淺褐色，
        /// 夾雜黃、橘、紅的新落葉，零星的綠色苔蘚。
        /// </summary>
        static Texture2D LitterTexture(int seed)
        {
            const int size = 512;
            Texture2D tex = NewTexture("HillLeafLitter", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float mottle = Fbm(u, v, 6, 4, seed);
                    float moss = Fbm(u, v, 5, 3, seed + 9);
                    var soil = new Color(0.30f, 0.23f, 0.16f) * (0.8f + mottle * 0.4f);
                    if (moss > 0.66f) soil = Color.Lerp(soil, new Color(0.26f, 0.32f, 0.14f), Mathf.Clamp01((moss - 0.66f) * 5f));
                    soil.a = 1f;
                    p[y * size + x] = soil;
                }
            }
            var random = new System.Random(seed + 17);
            Color[] leafColors =
            {
                new Color(0.46f, 0.32f, 0.18f), new Color(0.52f, 0.38f, 0.22f), new Color(0.62f, 0.52f, 0.36f), new Color(0.40f, 0.28f, 0.17f),
                new Color(0.74f, 0.58f, 0.22f), new Color(0.72f, 0.40f, 0.14f), new Color(0.58f, 0.18f, 0.10f), new Color(0.50f, 0.42f, 0.24f),
            };
            float[] weights = { 0.22f, 0.18f, 0.14f, 0.14f, 0.10f, 0.09f, 0.06f, 0.07f };
            for (int i = 0; i < 4200; i++)
            {
                Color c = Pick(random, leafColors, weights) * (0.85f + 0.3f * (float)random.NextDouble());
                float len = 4f + (float)random.NextDouble() * 6f;
                float angle = (float)random.NextDouble() * Mathf.PI;
                float cx = (float)random.NextDouble() * size, cy = (float)random.NextDouble() * size;
                Stamp(p, size, cx, cy, len, len * (0.45f + 0.2f * (float)random.NextDouble()), angle,
                    (old, depth) => Color.Lerp(old, c * (0.85f + 0.25f * depth), Mathf.Clamp01(depth * 3f)));
            }
            return Finish(tex, p);
        }

        /// <summary>步道的土（一張 = 3 公尺，約 170 像素／公尺）：踏實的淺褐灰色土、細碎的小石頭、零星的落葉。</summary>
        static Texture2D EarthTexture(int seed)
        {
            const int size = 512;
            Texture2D tex = NewTexture("HillTrailEarth", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float mottle = Fbm(u, v, 5, 4, seed);
                    float fine = Hash(x, y, seed + 3);
                    var c = new Color(0.56f, 0.47f, 0.37f) * (0.82f + mottle * 0.32f + (fine - 0.5f) * 0.08f);
                    // 被踩實的部分比較亮、比較平
                    float worn = Fbm(u, v, 3, 2, seed + 5);
                    c = Color.Lerp(c, new Color(0.62f, 0.55f, 0.45f), Mathf.Clamp01((worn - 0.55f) * 2.5f) * 0.5f);
                    if (fine > 0.992f) c *= 0.55f; // 小坑
                    c.a = 1f;
                    p[y * size + x] = c;
                }
            }
            var random = new System.Random(seed + 11);
            for (int i = 0; i < 1800; i++)
            {
                float g = 0.45f + 0.3f * (float)random.NextDouble();
                var stone = new Color(g, g * 0.97f, g * 0.92f);
                float r = 1.2f + (float)random.NextDouble() * 2.6f;
                Stamp(p, size, (float)random.NextDouble() * size, (float)random.NextDouble() * size, r, r * 0.8f, (float)random.NextDouble() * 3f,
                    (old, depth) => Color.Lerp(old, stone * (0.8f + 0.3f * depth), Mathf.Clamp01(depth * 4f)));
            }
            Color[] leafColors = { new Color(0.48f, 0.34f, 0.20f), new Color(0.72f, 0.56f, 0.22f), new Color(0.70f, 0.38f, 0.14f), new Color(0.56f, 0.20f, 0.10f) };
            float[] weights = { 0.45f, 0.25f, 0.2f, 0.1f };
            for (int i = 0; i < 260; i++)
            {
                Color c = Pick(random, leafColors, weights);
                float len = 4f + (float)random.NextDouble() * 5f;
                Stamp(p, size, (float)random.NextDouble() * size, (float)random.NextDouble() * size, len, len * 0.5f, (float)random.NextDouble() * Mathf.PI,
                    (old, depth) => Color.Lerp(old, c, Mathf.Clamp01(depth * 3f)));
            }
            return Finish(tex, p);
        }

        /// <summary>
        /// 地上的光斑（灰階，一張約 3 公尺）：大小不一、邊緣柔和的圓點（樹葉間的縫透下來的太陽的像），疏疏落落的。
        /// 著色器會順著太陽的方向把它拉長，跟著風慢慢晃。
        /// </summary>
        static Texture2D DappleTexture(int seed)
        {
            const int size = 256;
            Texture2D tex = NewTexture("HillDapples", size, size);
            var p = new Color[size * size];
            for (int i = 0; i < p.Length; i++) p[i] = Color.black;
            var random = new System.Random(seed);
            for (int i = 0; i < 150; i++)
            {
                float r = 2.5f + (float)random.NextDouble() * (random.NextDouble() < 0.2 ? 9f : 4.5f);
                float strength = 0.55f + 0.45f * (float)random.NextDouble();
                Stamp(p, size, (float)random.NextDouble() * size, (float)random.NextDouble() * size, r, r, 0f,
                    (old, depth) =>
                    {
                        float v = Mathf.Max(old.r, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(depth * 1.6f)) * strength);
                        return new Color(v, v, v, 1f);
                    });
            }
            return Finish(tex, p);
        }

        /// <summary>
        /// 秋天的高空的雲（a 是濃淡）：一大片一大片淡淡的層雲，邊緣碎成細細的鱗片（鱗雲），中間有比較濃的雲團；大小不一、不規則，可以無縫重複。
        /// 第一版是規則排列的小圓點（像點點的布），不自然（2026-12-10 截圖），改成雜訊做的。
        /// </summary>
        static Texture2D CloudTexture(int seed)
        {
            const int size = 512;
            Texture2D tex = NewTexture("HillAutumnClouds", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    // 大範圍：一片一片的雲（往一個方向拉長一點）
                    float patch = Fbm(u + Fbm(u, v, 3, 2, seed + 1) * 0.15f, v, 3, 4, seed);
                    float body = Mathf.Clamp01((patch - 0.5f) * 3.2f);
                    // 細的鱗片：幾層不同大小的雜訊，邊緣的地方才看得到一塊一塊
                    float cells = Fbm(u * 2f, v * 2f, 12, 3, seed + 7);
                    float scales = Mathf.Clamp01((cells - 0.42f) * 3f);
                    float edge = Mathf.Clamp01(1f - Mathf.Abs(body - 0.45f) * 2.2f);
                    float a = Mathf.Clamp01(body * Mathf.Lerp(1f, scales, 0.65f) + edge * scales * 0.35f);
                    a = Mathf.SmoothStep(0f, 1f, a) * 0.85f;
                    p[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            return Finish(tex, p);
        }

        /// <summary>
        /// 葉叢（樹冠外圍的小方片的貼圖，一張 = 一片方片）：七十片左右的小葉子（方片 1.0–1.6 公尺時每片約 5–12 公分，長橢圓、尖端）聚成一團，葉子之間是透明的；
        /// 每片的深淺略有不同、中間的葉脈暗一點。透明處的顏色填成葉子的平均色（mipmap 的邊不會變黑），
        /// 每一層 mipmap 的透明度重新調過（遠的時候葉叢不會越來越稀，同「剪裁的覆蓋率保持」的做法）。
        /// </summary>
        static Texture2D LeafClusterTexture(int seed)
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "HillLeafCluster",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4,
            };
            var p = new Color[size * size];
            for (int i = 0; i < p.Length; i++) p[i] = new Color(0.82f, 0.82f, 0.82f, 0f);
            var random = new System.Random(seed);
            for (int i = 0; i < 72; i++)
            {
                // 葉子都在中間的圓裡（越外面越少），尖端朝外
                float r = Mathf.Sqrt((float)random.NextDouble()) * size * 0.4f;
                float a = (float)random.NextDouble() * Mathf.PI * 2f;
                float cx = size / 2f + Mathf.Cos(a) * r, cy = size / 2f + Mathf.Sin(a) * r;
                float length = size * (0.055f + 0.035f * (float)random.NextDouble());
                float width = length * (0.42f + 0.12f * (float)random.NextDouble());
                float angle = a + ((float)random.NextDouble() - 0.5f) * 1.4f;
                float shade = 0.72f + 0.28f * (float)random.NextDouble();
                float c = Mathf.Cos(angle), sn = Mathf.Sin(angle);
                int reach = Mathf.CeilToInt(length) + 1;
                for (int dy = -reach; dy <= reach; dy++)
                {
                    for (int dx = -reach; dx <= reach; dx++)
                    {
                        int x = Mathf.RoundToInt(cx) + dx, y = Mathf.RoundToInt(cy) + dy;
                        if (x < 0 || y < 0 || x >= size || y >= size) continue;
                        float along = (dx * c + dy * sn) / length, across = (-dx * sn + dy * c) / width;
                        // 尖端的長橢圓：往尖端那一側越來越窄
                        float taper = 1f - Mathf.Clamp01(along) * 0.55f;
                        float d = along * along + (across / taper) * (across / taper);
                        if (d >= 1f) continue;
                        float vein = Mathf.Abs(across) < 0.08f ? 0.82f : 1f;
                        float value = shade * vein * (0.9f + 0.1f * (1f - d));
                        p[y * size + x] = new Color(value, value, value, 1f);
                    }
                }
            }
            tex.SetPixels(p);
            tex.Apply(true, false);
            PreserveCoverage(tex, LeafCutoff);
            return tex;
        }

        /// <summary>
        /// 剪裁的覆蓋率保持：每一層 mipmap 的透明度乘上一個倍數，讓「透明度 ≥ cutoff」的比例和第 0 層一樣
        /// （不調的話，遠的地方平均後的透明度變低，葉叢會越來越稀、樹冠變透明）。
        /// </summary>
        static void PreserveCoverage(Texture2D tex, float cutoff)
        {
            Color[] level0 = tex.GetPixels(0);
            float target = Coverage(level0, cutoff, 1f);
            for (int mip = 1; mip < tex.mipmapCount; mip++)
            {
                Color[] pixels = tex.GetPixels(mip);
                float lo = 1f, hi = 8f;
                for (int k = 0; k < 14; k++)
                {
                    float mid = (lo + hi) / 2f;
                    if (Coverage(pixels, cutoff, mid) < target) lo = mid;
                    else hi = mid;
                }
                for (int i = 0; i < pixels.Length; i++) pixels[i].a = Mathf.Clamp01(pixels[i].a * hi);
                tex.SetPixels(pixels, mip);
            }
            tex.Apply(false, false);
        }

        static float Coverage(Color[] pixels, float cutoff, float scale)
        {
            int count = 0;
            foreach (Color c in pixels) if (c.a * scale >= cutoff) count++;
            return (float)count / pixels.Length;
        }

        /// <summary>
        /// 遠景的森林（從上面看的樹冠，一張 = 40 公尺；乘上頂點色）：很多棵大小不一的圓樹冠擠在一起、互相疊著，
        /// 每一棵先在背光的一側（太陽的反方向）落一塊影子、再畫朝太陽那一側亮的樹冠——從上面看有高低、有陰影。
        /// 綠、黃綠、黃、橘、一點紅、常綠的深綠混在一起（不要整片大紅），顏色一大片一大片（同樣的樹長在一起）。
        /// 第一版的圓點像布料、第二版的 Voronoi 像石板路（2026-12-10 截圖），改成這個。
        /// </summary>
        static Texture2D CanopyTexture(int seed)
        {
            const int size = 256;
            Texture2D tex = NewTexture("HillCanopy", size, size);
            var p = new Color[size * size];
            // 樹冠和樹冠之間（第三版：縫比較少、比較不暗，斜斜地看過去才不會像一池浮著荷葉的水：2026-12-10 截圖）
            for (int i = 0; i < p.Length; i++) p[i] = new Color(0.15f, 0.16f, 0.10f, 1f);
            var random = new System.Random(seed);
            Color[] colors =
            {
                new Color(0.30f, 0.38f, 0.17f), new Color(0.42f, 0.44f, 0.20f), new Color(0.62f, 0.53f, 0.22f), new Color(0.64f, 0.40f, 0.16f),
                new Color(0.54f, 0.22f, 0.12f), new Color(0.16f, 0.25f, 0.13f), new Color(0.48f, 0.36f, 0.20f),
            };
            float[] weights = { 0.24f, 0.17f, 0.14f, 0.12f, 0.04f, 0.2f, 0.09f };
            // 太陽在貼圖的 +u +v 方向（世界的 +X +Z）：影子落在反方向
            var sun = new Vector2(0.87f, 0.5f);
            for (int i = 0; i < 380; i++)
            {
                float cx = (float)random.NextDouble() * size, cy = (float)random.NextDouble() * size;
                float r = 7f + (float)random.NextDouble() * 9f;
                float patch = Fbm(cx / size, cy / size, 2, 2, seed + 9);
                Color tint = Color.Lerp(Pick(random, colors, weights), Color.Lerp(colors[0], colors[2], patch), 0.35f) * (0.85f + 0.25f * (float)random.NextDouble());
                // 影子：往太陽的反方向偏，乘暗
                Stamp(p, size, cx - sun.x * r * 0.55f, cy - sun.y * r * 0.55f, r * 1.05f, r, 0f, (old, depth) => old * Mathf.Lerp(1f, 0.68f, Mathf.Clamp01(depth * 3f)));
                // 樹冠：朝太陽的一側亮
                float ccx = cx, ccy = cy, rr = r;
                Stamp(p, size, cx, cy, r, r * 0.95f, 0f, (old, depth) => old);
                for (int dy = -(int)r - 1; dy <= (int)r + 1; dy++)
                {
                    for (int dx = -(int)r - 1; dx <= (int)r + 1; dx++)
                    {
                        float d = Mathf.Sqrt(dx * dx + dy * dy) / rr;
                        if (d >= 1f) continue;
                        int x = HomeStreetMaterials.Mod(Mathf.RoundToInt(ccx) + dx, size), y = HomeStreetMaterials.Mod(Mathf.RoundToInt(ccy) + dy, size);
                        var dir = new Vector2(dx, dy) / Mathf.Max(1e-3f, Mathf.Sqrt(dx * dx + dy * dy));
                        float lit = 0.5f + 0.5f * Vector2.Dot(dir, sun) * d;
                        float dome = Mathf.Sqrt(1f - d * d);
                        float detail = Hash(x, y, seed + 5);
                        Color c = tint * (0.66f + 0.24f * dome + 0.28f * lit) * (0.88f + 0.24f * detail);
                        p[y * size + x] = Color.Lerp(p[y * size + x], c, Mathf.Clamp01((1f - d) * 6f));
                    }
                }
            }
            for (int i = 0; i < p.Length; i++) p[i].a = 1f;
            return Finish(tex, p);
        }

        /// <summary>
        /// 遠景的房子的窗（一格 = 一個窗：寬 0.9、高 0.75 公尺，縮小後的大小）：白的牆、深藍灰的玻璃（白天，映著一點天空），
        /// 左下角是一小塊純白（屋頂、電車用那一點：乘上頂點色就是那個顏色）。
        /// </summary>
        static Texture2D WindowTexture()
        {
            const int size = 32;
            Texture2D tex = NewTexture("HillWindows", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool glass = x >= 7 && x < 27 && y >= 9 && y < 26;
                    Color c = new Color(0.92f, 0.91f, 0.89f);
                    if (glass)
                    {
                        float t = (y - 9f) / 17f;
                        c = Color.Lerp(new Color(0.22f, 0.27f, 0.33f), new Color(0.48f, 0.56f, 0.64f), t * 0.7f);
                    }
                    if (x < 3 && y < 3) c = Color.white;
                    p[y * size + x] = c;
                }
            }
            Texture2D t2 = Finish(tex, p);
            t2.filterMode = FilterMode.Bilinear;
            return t2;
        }

        /// <summary>木板（灰階，一張 = 1 公尺）：沿 X 的木紋、每 1/count 公尺一條暗的縫，每片的深淺略有不同。</summary>
        static Texture2D PlankTexture(int seed, string name, int count, float gap)
        {
            const int size = 256;
            Texture2D tex = NewTexture(name, size, size);
            var p = new Color[size * size];
            float plank = (float)size / count;
            for (int y = 0; y < size; y++)
            {
                int index = (int)(y / plank);
                float inPlank = y - index * plank;
                float tone = 0.9f + Hash(index, 3, seed) * 0.12f;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float grain = Noise(u * 4f + index * 0.37f, v * 64f, 64, seed + index);
                    float val = tone * (0.86f + grain * 0.22f) + (Fbm(u, v, 8, 2, seed + 5) - 0.5f) * 0.08f;
                    if (inPlank < gap * size) val *= 0.55f;
                    else if (inPlank > plank - 1.2f) val *= 0.8f;
                    p[y * size + x] = Gray(val);
                }
            }
            return Finish(tex, p);
        }

        /// <summary>木紋（灰階，一張 = 1 公尺）：長長的紋路沿 V。</summary>
        static Texture2D GrainTexture(int seed)
        {
            const int size = 256;
            Texture2D tex = NewTexture("HillWoodGrain", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float grain = Noise(u * 48f, v * 3f + Fbm(u, v, 4, 2, seed) * 2f, 48, seed + 3);
                    float val = 0.82f + grain * 0.22f + (Hash(x, y, seed + 1) - 0.5f) * 0.05f;
                    p[y * size + x] = Gray(val);
                }
            return Finish(tex, p);
        }

        /// <summary>樹皮（灰階，一張 = 1 公尺）：直的裂紋、斑駁。</summary>
        static Texture2D BarkTexture(int seed)
        {
            const int size = 128;
            Texture2D tex = NewTexture("HillBark", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float ridge = Noise(u * 20f, v * 4f, 4, seed);
                    float val = 0.62f + ridge * 0.48f + (Hash(x, y, seed + 2) - 0.5f) * 0.12f;
                    if (ridge < 0.25f) val *= 0.65f;
                    float lichen = Fbm(u, v, 4, 2, seed + 4);
                    p[y * size + x] = lichen > 0.7f ? new Color(val * 0.95f, val * 1.02f, val * 0.9f, 1f) : Gray(val);
                }
            return Finish(tex, p);
        }

        /// <summary>半剖的圓木的平面（灰階，一張 = 1 公尺）：沿 U 的木紋、幾條乾裂的縫。</summary>
        static Texture2D LogTopTexture(int seed)
        {
            const int size = 256;
            Texture2D tex = NewTexture("HillLogTop", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float grain = Noise(u * 3f + Fbm(u, v, 3, 2, seed) * 1.5f, v * 40f, 40, seed + 1);
                    float val = 0.8f + grain * 0.25f;
                    float crack = Mathf.Abs(Noise(u * 2f, v * 6f, 6, seed + 7) - 0.5f);
                    if (crack < 0.012f) val *= 0.45f;
                    p[y * size + x] = Gray(val);
                }
            return Finish(tex, p);
        }

        /// <summary>屋頂的金屬板（灰階，一張 = 1 公尺）：每 45 公分一條立起來的縫（立平葺き）。</summary>
        static Texture2D RoofTexture()
        {
            const int size = 64;
            Texture2D tex = NewTexture("HillRoofSeams", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float seam = Mathf.Repeat(x / (float)size, 0.45f) / 0.45f;
                    float val = seam < 0.06f ? 1.25f : seam < 0.1f ? 0.7f : 1f;
                    p[y * size + x] = Gray(Mathf.Clamp01(val * 0.8f));
                }
            return Finish(tex, p);
        }

        /// <summary>水泥（灰階，一張 = 2 公尺）。</summary>
        static Texture2D ConcreteTexture(int seed)
        {
            const int size = 256;
            Texture2D tex = NewTexture("HillConcrete", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float mottle = Fbm((float)x / size, (float)y / size, 4, 4, seed);
                    float grain = Hash(x, y, seed + 9);
                    float val = 0.82f + mottle * 0.22f + (grain - 0.5f) * 0.1f;
                    if (grain > 0.985f) val *= 0.6f;
                    p[y * size + x] = Gray(val);
                }
            return Finish(tex, p);
        }

        /// <summary>花崗岩（灰階，一張 = 1 公尺）：黑、白的斑點。</summary>
        static Texture2D GraniteTexture(int seed)
        {
            const int size = 128;
            Texture2D tex = NewTexture("HillGranite", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float grain = Hash(x, y, seed);
                    float val = 0.84f + (Fbm((float)x / size, (float)y / size, 6, 3, seed + 3) - 0.5f) * 0.16f;
                    if (grain < 0.16f) val *= 0.55f;
                    else if (grain > 0.9f) val *= 1.12f;
                    p[y * size + x] = Gray(val);
                }
            return Finish(tex, p);
        }

        /// <summary>岩石（灰階，一張 = 1.2 公尺）：大塊的明暗、深色的裂紋、一點地衣。</summary>
        static Texture2D StoneTexture(int seed)
        {
            const int size = 128;
            Texture2D tex = NewTexture("HillStone", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float mass = Fbm(u, v, 4, 4, seed);
                    float vein = Mathf.Abs(Fbm(u, v, 8, 2, seed + 5) - 0.5f);
                    float val = 0.7f + mass * 0.4f + (Hash(x, y, seed + 1) - 0.5f) * 0.1f;
                    if (vein < 0.02f) val *= 0.6f;
                    float lichen = Fbm(u, v, 6, 2, seed + 8);
                    p[y * size + x] = lichen > 0.68f ? new Color(val * 0.92f, val * 0.98f, val * 0.82f, 1f) : Gray(val);
                }
            return Finish(tex, p);
        }

        /// <summary>
        /// 方位盤的盤面（彩色，一張 = 整個盤）：青銅色的圓盤，同心圓、十六條放射的刻線、八個角的星形（指北的那一角比較長），
        /// 外圈幾個小三角形（山）和兩條平行線（電車線）的記號。沒有任何字、數字。
        /// </summary>
        static Texture2D DiscTexture()
        {
            const int size = 256;
            Texture2D tex = NewTexture("HillDiscFace", size, size, clamp: true);
            var p = new Color[size * size];
            var bronze = new Color(0.46f, 0.36f, 0.22f);
            var engraved = new Color(0.78f, 0.66f, 0.44f);
            var dark = new Color(0.22f, 0.17f, 0.11f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.Atan2(v, u);
                    Color c = r > 1f ? dark : bronze * (0.9f + 0.15f * Mathf.Sin(r * 40f));
                    if (r <= 1f)
                    {
                        if (Mathf.Abs(r - 0.92f) < 0.012f || Mathf.Abs(r - 0.66f) < 0.008f || Mathf.Abs(r - 0.3f) < 0.008f) c = engraved;
                        float sector = Mathf.Repeat(a / (Mathf.PI * 2f) * 16f + 0.5f, 1f) - 0.5f;
                        if (r > 0.3f && r < 0.92f && Mathf.Abs(sector) * r * 0.4f < 0.004f) c = engraved;
                        // 八個角的星形：每 45 度一個尖角，北（+V）那一角最長
                        float star = Mathf.Repeat(a / (Mathf.PI * 2f) * 8f, 1f);
                        float spike = 1f - Mathf.Abs(star - 0.5f) * 2f;
                        float length = Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 90f)) < 22.5f ? 0.62f : 0.45f;
                        if (r < length * Mathf.Pow(1f - spike, 2.2f) + 0.04f && r < length) c = Mathf.Repeat(star * 2f, 1f) < 0.5f ? engraved : bronze * 0.7f;
                    }
                    p[y * size + x] = c;
                }
            }
            // 外圈的記號：山（小三角形）和電車線（兩條平行線）
            void Triangle(float angleDeg, float radius)
            {
                float ar = angleDeg * Mathf.Deg2Rad;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                        // 轉到記號自己的座標（往外是 +y）
                        float lx = u * Mathf.Sin(ar) - v * Mathf.Cos(ar), ly = u * Mathf.Cos(ar) + v * Mathf.Sin(ar) - radius;
                        if (ly > -0.05f && ly < 0.05f && Mathf.Abs(lx) < (0.05f - ly) * 0.8f) p[y * size + x] = engraved;
                    }
            }
            foreach (float angle in new[] { 30f, 75f, 140f, 205f, 250f }) Triangle(angle, 0.8f);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                    float ar = -95f * Mathf.Deg2Rad;
                    float lx = u * Mathf.Sin(ar) - v * Mathf.Cos(ar), ly = u * Mathf.Cos(ar) + v * Mathf.Sin(ar) - 0.79f;
                    if (Mathf.Abs(ly) < 0.06f && (Mathf.Abs(lx - 0.025f) < 0.006f || Mathf.Abs(lx + 0.025f) < 0.006f)) p[y * size + x] = engraved;
                }
            return Finish(tex, p);
        }

        /// <summary>
        /// 路標上的圖案（彩色，一張三格、橫排）：深褐色的底、米白色的圖形——山頂（大三角形和小三角形）、涼亭（屋頂和兩根柱子）、
        /// 往下的階梯。沒有任何字。
        /// </summary>
        static Texture2D SignTexture()
        {
            const int w = 192, h = 64;
            Texture2D tex = NewTexture("HillSignPictures", w, h, clamp: true);
            var p = new Color[w * h];
            var board = new Color(0.30f, 0.20f, 0.13f);
            var paint = new Color(0.90f, 0.86f, 0.74f);
            for (int i = 0; i < p.Length; i++) p[i] = board;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int cell = x / 64;
                    float u = (x % 64 + 0.5f) / 64f, v = (y + 0.5f) / 64f;
                    bool on = false;
                    if (cell == 0)
                    {
                        // 山頂：兩座山
                        on |= v > 0.22f && v < 0.78f && Mathf.Abs(u - 0.58f) < (0.78f - v) * 0.72f;
                        on |= v > 0.22f && v < 0.58f && Mathf.Abs(u - 0.3f) < (0.58f - v) * 0.8f;
                    }
                    else if (cell == 1)
                    {
                        // 涼亭：寄棟的屋頂和兩根柱子
                        on |= v > 0.56f && v < 0.8f && Mathf.Abs(u - 0.5f) < 0.36f - (v - 0.56f) * 1.1f;
                        on |= v > 0.2f && v < 0.56f && (Mathf.Abs(u - 0.27f) < 0.035f || Mathf.Abs(u - 0.73f) < 0.035f);
                        on |= v > 0.2f && v < 0.26f && Mathf.Abs(u - 0.5f) < 0.3f;
                    }
                    else
                    {
                        // 往下的階梯
                        for (int s = 0; s < 4; s++)
                        {
                            float sx = 0.18f + s * 0.16f, sy = 0.74f - s * 0.15f;
                            on |= u > sx && u < sx + 0.18f && v > sy - 0.05f && v < sy;
                            on |= u > sx + 0.14f && u < sx + 0.18f && v > sy - 0.2f && v < sy;
                        }
                    }
                    if (on) p[y * w + x] = paint;
                }
            }
            return Finish(tex, p);
        }

        static Color Pick(System.Random random, Color[] colors, float[] weights)
        {
            float total = 0f;
            foreach (float w in weights) total += w;
            float r = (float)random.NextDouble() * total;
            for (int i = 0; i < colors.Length; i++)
            {
                r -= weights[i];
                if (r <= 0f) return colors[i];
            }
            return colors[colors.Length - 1];
        }
    }

    /// <summary>調色盤上的顏色（順序同 <see cref="HillTrailMaterials.PropColors"/>）。</summary>
    public enum HillTrailColor
    {
        Rice,
        Black,
        Umeboshi,
        Tamagoyaki,
        Karaage,
        Broccoli,
        Magewappa,
        Lacquer,
        LacquerRed,
        Chopsticks,
        Carrot,
        LogCut,
        Kamaboko,
    }
}
