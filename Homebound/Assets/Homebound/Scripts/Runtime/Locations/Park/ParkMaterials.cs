using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 公園用的材質。每種材質整個地點共用一份；貼圖全部用程式產生（鋪面、草、樹葉、石材、木條、柏油、水泥磚、外牆、屋瓦、
    /// 自動販賣機的樣品、告示牌的平面圖、水面的漣漪），住宅的窗戶和遠景大樓的外牆借用住家街道的貼圖集（<see cref="HomeStreetAtlas"/>）。
    /// 貼圖的 tiling 設成「一張貼圖的實際大小（公尺）」的倒數，配合 <see cref="HomeStreetMeshBuilder"/> 以公尺計算的 UV。
    /// 沒有任何文字、標誌、品牌的配色（販賣機只有純色的罐子，告示牌只有色塊）。
    /// 建出來的貼圖、材質都加進 generated，地點刪掉時一起刪掉（<see cref="ParkLocation"/>）。
    /// 注意：和其他地點一樣，材質在執行時才建立，M7 打包前要改成材質資產或加上 shader variant collection（DESIGN.md §6 U14）。
    /// </summary>
    public sealed class ParkMaterials
    {
        // 地面
        public Material Paving;
        public Material PlazaPaving;
        public Material Curb;
        public Material Lawn;
        public Material Coping;
        public Material Rock;
        public Material Water;
        public Material Ground;

        // 外面的道路
        public Material Asphalt;
        public Material RoadLine;
        public Material DitchLid;
        public Material BlockWall;
        public Material WallCap;

        // 植物
        public Material Hedge;
        public Material Foliage;
        public Material FoliageDark;
        public Material Trunk;

        // 設施
        /// <summary>座墊方塊（SeatSpot 的那個方塊）：木條的線畫在貼圖上，座面沒有真的縫。</summary>
        public Material BenchSeat;
        public Material BenchWood;
        public Material BenchFrame;
        public Material Railing;
        public Material LampPole;
        public Material LampGlass;
        public Material Stainless;
        public Material Granite;
        public Material BoardFace;
        public Material BoardFrame;
        /// <summary>小東西的顏色（車止め的反光帶、回收箱、門柱的頂石……）：調色盤，不同顏色合併成同一個網格。</summary>
        public HomeStreetPalette Props;

        // 自動販賣機
        public Material VendingBody;
        public Material VendingDisplay;
        public Material VendingHeader;
        public Material VendingPanel;
        public Material VendingDark;
        /// <summary>三個按鈕（罐裝咖啡、綠茶、熱可可）：每個按鈕有自己的 Renderer，按下時閃黃色。</summary>
        public Material[] VendingButtons;

        // 周圍的住宅
        public Material[] HouseWalls;
        public Material[] Roofs;
        public Material Windows;
        /// <summary>中高層公寓的外牆（磁磚）、陽台的樓板和扶手牆（塗裝的混凝土）。</summary>
        public Material ApartmentWall;
        public Material ApartmentTrim;
        public Material FarFacade;
        public Material Dark;
        public Material DoorDark;
        public Material PoleConcrete;
        public Material Wire;
        public Material StreetLampHousing;
        public Material StreetLampEmitter;

        /// <summary>不投影的材質：發光的、貼在地上的、很細的（省下每盞投影燈重畫一次的三角形）。</summary>
        public readonly HashSet<Material> NoShadow = new HashSet<Material>();

        /// <summary>小東西在調色盤上的顏色（第 i 個對應 <see cref="ParkColor"/> 的第 i 種）。</summary>
        public static readonly Color[] PropColors =
        {
            new Color(0.92f, 0.74f, 0.10f), // 反光帶：黃
            new Color(0.10f, 0.10f, 0.11f), // 黑
            new Color(0.74f, 0.75f, 0.74f), // 回收箱：淺灰
            new Color(0.20f, 0.36f, 0.26f), // 回收箱的蓋子：綠
            new Color(0.62f, 0.62f, 0.60f), // 門柱的頂石
            new Color(0.80f, 0.79f, 0.75f), // 白色塑膠
            new Color(0.30f, 0.21f, 0.15f), // 深色木頭
            new Color(0.55f, 0.56f, 0.58f), // 金屬：灰
        };

        readonly List<Object> _generated;

        ParkMaterials(List<Object> generated)
        {
            _generated = generated;
        }

        public bool CastsShadows(Material m) => !NoShadow.Contains(m);

        public static Vector2 Uv(ParkColor color) => HomeStreetPalette.Uv((int)color);

        public static ParkMaterials Create(int seed, List<Object> generated)
        {
            var m = new ParkMaterials(generated);

            Texture2D paving = m.Track(PavingTexture(seed));
            Texture2D grass = m.Track(GrassTexture(seed + 1));
            Texture2D leaves = m.Track(LeafTexture(seed + 2));
            Texture2D concrete = m.Track(ConcreteTexture(seed + 3));
            Texture2D granite = m.Track(GraniteTexture(seed + 4));
            Texture2D stone = m.Track(StoneTexture(seed + 5));
            Texture2D bark = m.Track(BarkTexture(seed + 6));
            Texture2D slats = m.Track(SeatSlatTexture(seed + 7));
            Texture2D grain = m.Track(WoodGrainTexture(seed + 8));
            Texture2D asphalt = m.Track(AsphaltTexture(seed + 9));
            Texture2D block = m.Track(BlockTexture(seed + 10));
            Texture2D siding = m.Track(SidingTexture(seed + 11));
            Texture2D roof = m.Track(RoofTexture(seed + 12));
            Texture2D board = m.Track(BoardTexture());
            Texture2D ripples = m.Track(RippleNormalTexture(seed + 13));
            CreateVendingDisplay(seed + 14, out Texture2D displayAlbedo, out Texture2D displayLight);
            m.Track(displayAlbedo);
            m.Track(displayLight);
            HomeStreetAtlas.CreateWindows(seed + 15, out Texture2D windowAlbedo, out Texture2D windowLight);
            m.Track(windowAlbedo);
            m.Track(windowLight);
            HomeStreetAtlas.CreateFarFacade(seed + 16, out Texture2D farAlbedo, out Texture2D farLight);
            m.Track(farAlbedo);
            m.Track(farLight);

            // ---- 地面 ----
            // 園路：灰米色的インターロッキング（一塊 20 × 10 公分；推估），廣場和入口偏暖一點的磚紅米色
            m.Paving = m.Lit("ParkPaving", new Color(0.58f, 0.55f, 0.50f), 0.2f, 0f, paving, 1.6f);
            m.PlazaPaving = m.Lit("PlazaPaving", new Color(0.60f, 0.51f, 0.45f), 0.2f, 0f, paving, 1.6f);
            m.Curb = m.Lit("Curb", new Color(0.60f, 0.60f, 0.58f), 0.22f, 0f, concrete, 2f);
            m.Lawn = m.Lit("Lawn", new Color(0.20f, 0.29f, 0.13f), 0.08f, 0f, grass, 2f);
            m.Coping = m.Lit("Coping", new Color(0.62f, 0.62f, 0.61f), 0.35f, 0f, granite, 1f);
            m.Rock = m.Lit("Rock", new Color(0.42f, 0.40f, 0.37f), 0.18f, 0f, stone, 1.5f);
            // 水面：很暗、很光滑，加一點漣漪的法線。燈和窗戶的倒影來自反射探針（建好時拍一次，不做即時反射），
            // 從哪裡看都在對的位置、被漣漪拉長切開（不另外畫固定的亮紋：亮紋只能對準一個視點，從別處看像畫在水上的線）
            m.Water = m.Lit("PondWater", new Color(0.010f, 0.015f, 0.020f), 0.94f, 0f);
            // 法線貼圖和底色貼圖共用 tiling：水面沒有底色貼圖，tiling 只給漣漪用（一張 = 4 公尺）
            m.Water.SetTextureScale("_BaseMap", Vector2.one / 4f);
            m.Water.SetTexture("_BumpMap", ripples);
            m.Water.SetFloat("_BumpScale", 0.12f);
            m.Water.EnableKeyword("_NORMALMAP");
            m.Ground = m.Lit("OutsideGround", new Color(0.09f, 0.09f, 0.09f), 0.1f, 0f, concrete, 4f);

            // ---- 外面的道路 ----
            m.Asphalt = m.Lit("ParkStreetAsphalt", new Color(0.20f, 0.20f, 0.21f), 0.3f, 0f, asphalt, 4f);
            m.RoadLine = m.Lit("RoadLine", new Color(0.78f, 0.78f, 0.76f), 0.35f, 0f, concrete, 2f);
            m.DitchLid = m.Lit("DitchLid", new Color(0.42f, 0.42f, 0.40f), 0.2f, 0f, concrete, 2f);
            m.BlockWall = m.Lit("BlockWall", new Color(0.58f, 0.58f, 0.56f), 0.12f, 0f, block, 1.6f);
            m.WallCap = m.Lit("WallCap", new Color(0.55f, 0.55f, 0.53f), 0.25f, 0f, concrete, 2f);

            // ---- 植物 ----
            m.Hedge = m.Lit("Hedge", new Color(0.17f, 0.27f, 0.13f), 0.12f, 0f, leaves, 1f);
            m.Foliage = m.Lit("Foliage", new Color(0.18f, 0.28f, 0.14f), 0.12f, 0f, leaves, 1.2f);
            m.FoliageDark = m.Lit("FoliageDark", new Color(0.11f, 0.20f, 0.12f), 0.12f, 0f, leaves, 0.9f);
            m.Trunk = m.Lit("Trunk", new Color(0.24f, 0.19f, 0.15f), 0.1f, 0f, bark, 1f);

            // ---- 設施 ----
            m.BenchSeat = m.Lit("BenchSeat", new Color(0.62f, 0.45f, 0.30f), 0.3f, 0f, slats, 1f);
            m.BenchWood = m.Lit("BenchWood", new Color(0.60f, 0.43f, 0.29f), 0.3f, 0f, grain, 1f);
            m.BenchFrame = m.Lit("BenchFrame", new Color(0.12f, 0.12f, 0.12f), 0.45f, 0.5f);
            // 擬木柵：做成木頭樣子的混凝土（深咖啡色、樹皮的紋路）
            m.Railing = m.Lit("RailingPseudoWood", new Color(0.30f, 0.23f, 0.17f), 0.15f, 0f, bark, 0.6f);
            m.LampPole = m.Lit("LampPole", new Color(0.16f, 0.17f, 0.17f), 0.45f, 0.6f);
            m.LampGlass = m.Emissive("LampGlass", ParkSpec.LampColor, 6f);
            m.Stainless = m.Lit("Stainless", new Color(0.72f, 0.73f, 0.74f), 0.7f, 0.9f);
            m.Granite = m.Lit("Granite", new Color(0.55f, 0.55f, 0.54f), 0.4f, 0f, granite, 0.8f);
            m.BoardFace = m.Lit("BoardFace", Color.white, 0.25f, 0f, board, 1f);
            m.BoardFrame = m.Lit("BoardFrame", new Color(0.12f, 0.20f, 0.15f), 0.4f, 0.3f);
            m.Props = m.Palette("ParkProps", PropColors, 0.35f, 0f);

            // ---- 自動販賣機：白色的機身（不用任何飲料品牌的代表色） ----
            m.VendingBody = m.Lit("VendingBody", new Color(0.82f, 0.82f, 0.81f), 0.35f, 0.1f);
            m.VendingDisplay = m.EmissiveMap("VendingDisplay", displayAlbedo, displayLight, 1.1f, 0.45f);
            m.VendingHeader = m.Emissive("VendingHeader", new Color(0.92f, 0.95f, 1f), 1.1f);
            m.VendingPanel = m.Lit("VendingPanel", new Color(0.07f, 0.07f, 0.08f), 0.5f);
            m.VendingDark = m.Lit("VendingDark", new Color(0.025f, 0.025f, 0.028f), 0.3f);
            m.VendingButtons = new[]
            {
                m.Lit("VendingButtonCoffee", new Color(0.36f, 0.22f, 0.13f), 0.55f),
                m.Lit("VendingButtonTea", new Color(0.22f, 0.50f, 0.24f), 0.55f),
                m.Lit("VendingButtonCocoa", new Color(0.62f, 0.20f, 0.16f), 0.55f),
            };

            // ---- 周圍的住宅 ----
            Color[] wallColors = { new Color(0.84f, 0.80f, 0.70f), new Color(0.74f, 0.75f, 0.76f), new Color(0.60f, 0.50f, 0.40f), new Color(0.88f, 0.86f, 0.82f) };
            m.HouseWalls = new Material[wallColors.Length];
            for (int i = 0; i < wallColors.Length; i++) m.HouseWalls[i] = m.Lit("HouseWall" + i, wallColors[i], 0.18f, 0f, siding, 1.82f);
            Color[] roofColors = { new Color(0.17f, 0.17f, 0.18f), new Color(0.20f, 0.22f, 0.26f), new Color(0.27f, 0.20f, 0.15f) };
            m.Roofs = new Material[roofColors.Length];
            for (int i = 0; i < roofColors.Length; i++) m.Roofs[i] = m.Lit("Roof" + i, roofColors[i], 0.3f, 0.1f, roof, 1.2f);
            m.Windows = m.EmissiveMap("Windows", windowAlbedo, windowLight, 1.25f, 0.85f);
            // 公寓的外牆：二丁掛的磁磚（借用水泥磚牆的貼圖，縮到一張 0.96 公尺；同住家街道的公寓大樓）
            m.ApartmentWall = m.Lit("ApartmentWall", new Color(0.62f, 0.58f, 0.52f), 0.25f, 0f, block, 0.96f);
            m.ApartmentTrim = m.Lit("ApartmentTrim", new Color(0.74f, 0.72f, 0.68f), 0.2f, 0f, concrete, 2f);
            // 遠景大樓的外牆：一張貼圖 = 24 公尺（8 格 × 每格 3 公尺、一層樓）
            m.FarFacade = m.EmissiveMap("FarFacade", farAlbedo, farLight, 1.0f, 0.2f, 24f, new Color(0.10f, 0.10f, 0.11f));
            m.Dark = m.Lit("Dark", new Color(0.025f, 0.025f, 0.028f), 0.2f);
            m.DoorDark = m.Lit("DoorDark", new Color(0.20f, 0.15f, 0.11f), 0.35f);
            m.PoleConcrete = m.Lit("PoleConcrete", new Color(0.52f, 0.52f, 0.50f), 0.2f, 0f, concrete, 2f);
            m.Wire = m.Lit("Wire", new Color(0.03f, 0.03f, 0.03f), 0.35f);
            m.StreetLampHousing = m.Lit("StreetLampHousing", new Color(0.66f, 0.67f, 0.68f), 0.4f, 0.3f);
            m.StreetLampEmitter = m.Emissive("StreetLampEmitter", new Color(0.92f, 0.96f, 1f), 6f);

            foreach (Material noShadow in new[]
                     {
                         m.Paving, m.PlazaPaving, m.Lawn, m.Water, m.Ground, m.Asphalt, m.RoadLine, m.DitchLid, m.Curb,
                         m.LampGlass, m.VendingDisplay, m.VendingHeader, m.Windows, m.FarFacade, m.Wire, m.StreetLampEmitter,
                         m.Props.Material,
                     })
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

        /// <summary>單色發光（燈具的發光面）：底色很暗，發光色 × 強度。</summary>
        Material Emissive(string name, Color color, float intensity)
        {
            Material m = Lit(name, color * 0.2f, 0.3f);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.SetColor("_EmissionColor", color * intensity);
            return m;
        }

        /// <summary>有發光貼圖的材質（窗戶、販賣機的樣品、遠景的大樓）。URP Lit 的發光貼圖和底色貼圖共用 tiling。</summary>
        Material EmissiveMap(string name, Texture2D albedo, Texture2D emission, float intensity, float smoothness, float tileMeters = 1f, Color? baseColor = null)
        {
            Material m = Lit(name, baseColor ?? Color.white, smoothness, 0f, albedo, tileMeters);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.SetTexture("_EmissionMap", emission);
            m.SetColor("_EmissionColor", Color.white * intensity);
            return m;
        }

        /// <summary>調色盤材質（見 <see cref="HomeStreetPalette"/>）：底色是白的，顏色全部來自貼圖。</summary>
        HomeStreetPalette Palette(string name, Color[] colors, float smoothness, float metallic)
        {
            Texture2D texture = Track(HomeStreetPalette.CreateTexture(name, colors));
            return new HomeStreetPalette(Lit(name, Color.white, smoothness, metallic, texture, 1f), texture);
        }

        // ---- 程式產生的貼圖（灰階的由材質顏色上色） ----

        static Color Gray(float v) => new Color(v, v, v, 1f);
        static float Hash(int x, int y, int seed) => HomeStreetMaterials.Hash01(x, y, seed);
        static float Fbm(float u, float v, int period, int octaves, int seed) => HomeStreetMaterials.Fbm(u, v, period, octaves, seed);
        static float Noise(float x, float y, int period, int seed) => HomeStreetMaterials.ValueNoise(x, y, period, seed);
        static Texture2D NewTexture(string name, int width, int height, bool clamp = false) => HomeStreetMaterials.NewTexture(name, width, height, clamp);
        static Texture2D Finish(Texture2D tex, Color[] pixels) => HomeStreetMaterials.Finish(tex, pixels);

        /// <summary>
        /// 園路的インターロッキングブロック（一張 = 1.6 公尺：一塊 20 × 10 公分，8 塊 × 16 排，每排錯開半塊；推估）。
        /// 每塊的顏色略有不同，少數比較深（兩色混鋪），磚縫是暗的細線，表面有細顆粒。
        /// </summary>
        static Texture2D PavingTexture(int seed)
        {
            const int size = 512;
            const float blockW = size / 8f, blockH = size / 16f, joint = 2.2f;
            Texture2D tex = NewTexture("ParkPaving", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int row = (int)(y / blockH);
                float inRow = y - row * blockH;
                float offset = (row % 2) * blockW / 2f;
                for (int x = 0; x < size; x++)
                {
                    float bx = Mathf.Repeat(x + offset, size);
                    int col = (int)(bx / blockW);
                    float inCol = bx - col * blockW;
                    float grain = Hash(x, y, seed + 5);
                    float val;
                    if (inRow < joint || inCol < joint) val = 0.42f + (grain - 0.5f) * 0.06f;
                    else
                    {
                        float tone = Hash(col, row, seed);
                        val = 0.86f + tone * 0.14f;
                        if (tone > 0.86f) val *= 0.72f; // 深色的磚
                        val += (grain - 0.5f) * 0.10f + (Fbm(x / (float)size, y / (float)size, 8, 2, seed + 9) - 0.5f) * 0.06f;
                        if (grain > 0.985f) val *= 0.75f;
                        if (inRow < joint + 1.5f || inCol < joint + 1.5f) val *= 0.9f; // 磚的邊緣
                    }
                    p[y * size + x] = Gray(val);
                }
            }
            return Finish(tex, p);
        }

        /// <summary>草地（一張 = 2 公尺）：一叢一叢的明暗、細的草葉、偏黃的區塊。</summary>
        static Texture2D GrassTexture(int seed)
        {
            const int size = 256;
            Texture2D tex = NewTexture("Grass", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float clump = Fbm(u, v, 6, 3, seed);
                    float blade = Noise(u * 96f, v * 48f, 48, seed + 3);
                    float fine = Hash(x, y, seed + 7);
                    float yellow = Fbm(u, v, 3, 2, seed + 11);
                    float g = Mathf.Clamp01(0.55f + clump * 0.35f + (blade - 0.5f) * 0.35f + (fine - 0.5f) * 0.15f);
                    float warm = Mathf.Clamp01((yellow - 0.55f) * 3f);
                    p[y * size + x] = new Color(g * (0.85f + 0.35f * warm), g, g * (0.80f - 0.2f * warm), 1f);
                }
            }
            return Finish(tex, p);
        }

        /// <summary>樹葉（一張 = 1 公尺）：很多小葉片的明暗。</summary>
        static Texture2D LeafTexture(int seed)
        {
            const int size = 256;
            Texture2D tex = NewTexture("Leaves", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float clump = Fbm(u, v, 8, 3, seed);
                    float leaf = Noise(u * 64f, v * 64f, 64, seed + 7);
                    float g = Mathf.Clamp01(0.45f + clump * 0.55f + (leaf - 0.5f) * 0.6f);
                    p[y * size + x] = new Color(g * 0.9f, g, g * 0.75f, 1f);
                }
            return Finish(tex, p);
        }

        /// <summary>水泥（一張 = 2 公尺）：細顆粒、少數氣孔、淡淡的斑駁。</summary>
        static Texture2D ConcreteTexture(int seed)
        {
            const int size = 256;
            Texture2D tex = NewTexture("ParkConcrete", size, size);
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

        /// <summary>花崗岩（一張 = 1 公尺）：黑、白的斑點，石塊之間每 0.9 公尺一條接縫。</summary>
        static Texture2D GraniteTexture(int seed)
        {
            const int size = 256;
            Texture2D tex = NewTexture("Granite", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float grain = Hash(x, y, seed);
                    float val = 0.84f + (Fbm((float)x / size, (float)y / size, 6, 3, seed + 3) - 0.5f) * 0.16f;
                    if (grain < 0.16f) val *= 0.55f;
                    else if (grain > 0.9f) val *= 1.12f;
                    if (x % 230 < 2) val *= 0.55f; // 接縫
                    p[y * size + x] = Gray(val);
                }
            return Finish(tex, p);
        }

        /// <summary>景石（一張 = 1.5 公尺）：大塊的明暗、深色的裂紋。</summary>
        static Texture2D StoneTexture(int seed)
        {
            const int size = 128;
            Texture2D tex = NewTexture("Stone", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float mass = Fbm(u, v, 4, 4, seed);
                    float vein = Mathf.Abs(Fbm(u, v, 8, 2, seed + 5) - 0.5f);
                    float val = 0.7f + mass * 0.4f + (Hash(x, y, seed + 1) - 0.5f) * 0.1f;
                    if (vein < 0.02f) val *= 0.6f;
                    p[y * size + x] = Gray(val);
                }
            return Finish(tex, p);
        }

        /// <summary>樹皮（一張 = 1 公尺）：直的紋路。擬木柵也用這張。</summary>
        static Texture2D BarkTexture(int seed)
        {
            const int size = 128;
            Texture2D tex = NewTexture("Bark", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float ridge = Noise(u * 24f, v * 4f, 4, seed);
                    float val = 0.62f + ridge * 0.5f + (Hash(x, y, seed + 2) - 0.5f) * 0.12f;
                    if (ridge < 0.25f) val *= 0.7f;
                    p[y * size + x] = Gray(val);
                }
            return Finish(tex, p);
        }

        /// <summary>
        /// 座墊方塊的貼圖（整張貼滿一格座位的頂面：橫向是長椅的長度，縱向是座墊的深度）：4 條木條和中間暗的細線，
        /// 木紋沿著長椅的長度。只是畫上去的線，座面本身沒有縫。
        /// </summary>
        static Texture2D SeatSlatTexture(int seed)
        {
            const int size = 128;
            const int slats = 4;
            Texture2D tex = NewTexture("BenchSlats", size, size);
            var p = new Color[size * size];
            float slat = size / (float)slats;
            for (int y = 0; y < size; y++)
            {
                int k = (int)(y / slat);
                float inSlat = y - k * slat;
                for (int x = 0; x < size; x++)
                {
                    float grain = 0.86f + 0.08f * Mathf.Sin((y * 1.7f + Noise(x / 16f, y / 2f, 8, seed + k) * 6f)) + (Hash(x, y, seed) - 0.5f) * 0.06f;
                    float val = grain * (0.92f + Hash(k, 0, seed + 3) * 0.12f);
                    if (inSlat < 1.6f || inSlat > slat - 1.6f) val = 0.22f; // 木條之間暗的線
                    else if (inSlat < 3f || inSlat > slat - 3f) val *= 0.85f; // 木條的圓角
                    p[y * size + x] = Gray(val);
                }
            }
            return Finish(tex, p);
        }

        /// <summary>木紋（一張 = 1 公尺）：沿著 u 的長條紋（椅背的木條）。</summary>
        static Texture2D WoodGrainTexture(int seed)
        {
            const int size = 128;
            Texture2D tex = NewTexture("WoodGrain", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float wave = Noise(x / 32f, y / 3f, 4, seed) * 5f;
                    float val = 0.84f + 0.1f * Mathf.Sin(y * 0.9f + wave) + (Hash(x, y, seed + 1) - 0.5f) * 0.06f;
                    p[y * size + x] = Gray(val);
                }
            return Finish(tex, p);
        }

        /// <summary>柏油（一張 = 4 公尺）：中頻的斑駁、細顆粒。</summary>
        static Texture2D AsphaltTexture(int seed)
        {
            const int size = 256;
            Texture2D tex = NewTexture("ParkAsphalt", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float mottle = Fbm((float)x / size, (float)y / size, 6, 4, seed);
                    float grain = Hash(x, y, seed + 3);
                    float val = 0.74f + mottle * 0.32f + (grain - 0.5f) * 0.18f;
                    if (grain > 0.97f) val *= 1.2f;
                    p[y * size + x] = Gray(val);
                }
            return Finish(tex, p);
        }

        /// <summary>水泥磚牆（一張 = 1.6 公尺：橫 4 塊、高 8 層，上下層錯開半塊）。</summary>
        static Texture2D BlockTexture(int seed)
        {
            const int size = 256;
            const float blockW = size / 4f, blockH = size / 8f, joint = 1.8f;
            Texture2D tex = NewTexture("ParkBlockWall", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int row = (int)(y / blockH);
                float inRow = y - row * blockH;
                float offset = (row % 2) * blockW / 2f;
                for (int x = 0; x < size; x++)
                {
                    float bx = Mathf.Repeat(x + offset, size);
                    int col = (int)(bx / blockW);
                    float inCol = bx - col * blockW;
                    float grain = Hash(x, y, seed + 5);
                    float val = inRow < joint || inCol < joint ? 0.72f : 0.9f + Hash(col, row, seed) * 0.14f + (grain - 0.5f) * 0.12f;
                    p[y * size + x] = Gray(val);
                }
            }
            return Finish(tex, p);
        }

        /// <summary>外牆板（一張 = 1.82 公尺：4 片橫向的板，板的下緣有陰影線）。</summary>
        static Texture2D SidingTexture(int seed)
        {
            const int size = 128;
            const int board = size / 4;
            Texture2D tex = NewTexture("ParkSiding", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int inBoard = y % board;
                for (int x = 0; x < size; x++)
                {
                    float val = 0.93f + Fbm((float)x / size, (float)y / size, 16, 2, seed) * 0.08f;
                    if (inBoard < 1) val = 0.55f;
                    else if (inBoard < 2) val = 0.78f;
                    p[y * size + x] = Gray(val);
                }
            }
            return Finish(tex, p);
        }

        /// <summary>屋頂（一張 = 1.2 公尺）：6 排瓦，每排下緣有陰影。</summary>
        static Texture2D RoofTexture(int seed)
        {
            const int size = 128;
            const float course = size / 6f;
            Texture2D tex = NewTexture("ParkRoof", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int row = (int)(y / course);
                float inRow = y - row * course;
                for (int x = 0; x < size; x++)
                {
                    float val = 0.85f + Hash(x / 21, row, seed) * 0.2f;
                    if (inRow < 2f) val *= 0.5f;
                    p[y * size + x] = Gray(val);
                }
            }
            return Finish(tex, p);
        }

        /// <summary>
        /// 告示牌的板面（256 × 128，整張貼滿板面）：公園的平面圖，只有色塊——米白的底、綠色的草地、藍色的池、灰色的園路、
        /// 紅色的圓點（現在的位置）、深綠的外框。沒有任何字。
        /// </summary>
        static Texture2D BoardTexture()
        {
            const int w = 256, h = 128;
            Texture2D tex = NewTexture("ParkBoardMap", w, h, clamp: true);
            var p = new Color[w * h];
            var paper = new Color(0.88f, 0.86f, 0.78f);
            var green = new Color(0.45f, 0.62f, 0.38f);
            var blue = new Color(0.30f, 0.52f, 0.78f);
            var gray = new Color(0.70f, 0.68f, 0.64f);
            var red = new Color(0.82f, 0.18f, 0.14f);
            var frame = new Color(0.16f, 0.30f, 0.22f);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                    Color c = paper;
                    // 平面圖在左邊 60%：草地、園路、池
                    if (u > 0.06f && u < 0.60f && v > 0.10f && v < 0.90f)
                    {
                        c = green;
                        bool path = Mathf.Abs(u - 0.33f) < 0.025f && v < 0.55f
                                    || Mathf.Abs(v - 0.55f) < 0.04f && u > 0.12f && u < 0.54f
                                    || (Mathf.Abs(u - 0.12f) < 0.02f || Mathf.Abs(u - 0.54f) < 0.02f) && v > 0.55f && v < 0.84f
                                    || Mathf.Abs(v - 0.84f) < 0.03f && u > 0.12f && u < 0.54f;
                        if (path) c = gray;
                        float du = (u - 0.33f) / 0.17f, dv = (v - 0.70f) / 0.11f;
                        if (du * du + dv * dv < 1f) c = blue;
                        float ru = (u - 0.33f) / 0.012f, rv = (v - 0.16f) / 0.024f;
                        if (ru * ru + rv * rv < 1f) c = red;
                    }
                    // 右邊：幾條不同顏色的色塊（只是圖形，不是字）
                    if (u > 0.66f && u < 0.94f)
                    {
                        for (int k = 0; k < 4; k++)
                        {
                            float top = 0.82f - k * 0.2f;
                            if (v < top && v > top - 0.1f)
                            {
                                if (u < 0.72f) c = k % 2 == 0 ? green : blue;
                                else if (u < 0.72f + 0.2f * (0.6f + 0.4f * Mathf.Sin(k * 1.7f))) c = gray;
                            }
                        }
                    }
                    if (u < 0.02f || u > 0.98f || v < 0.04f || v > 0.96f) c = frame;
                    c.a = 1f;
                    p[y * w + x] = c;
                }
            }
            return Finish(tex, p);
        }

        /// <summary>
        /// 水面的漣漪（法線貼圖，128 × 128，一張 = 4 公尺）：很淡的兩組細波，主要是不規則的雜訊（風很小的夜晚，水面幾乎是平的）。
        /// 編碼成 RGB = 法線 × 0.5 + 0.5、A = 1（URP 的 UnpackNormal 對這種執行時建立的貼圖兩種格式都讀得到）。
        /// </summary>
        static Texture2D RippleNormalTexture(int seed)
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                name = "PondRipples",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4,
            };
            var height = new float[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size * Mathf.PI * 2f, v = (float)y / size * Mathf.PI * 2f;
                    float h = 0.15f * Mathf.Sin(u * 2f + v * 1f) + 0.1f * Mathf.Sin(u * -1f + v * 3f + 1.3f);
                    h += (Fbm((float)x / size, (float)y / size, 6, 4, seed) - 0.5f) * 1.6f;
                    height[y * size + x] = h;
                }
            var p = new Color[size * size];
            const float strength = 0.9f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = height[y * size + (x + 1) % size] - height[y * size + (x + size - 1) % size];
                    float dy = height[((y + 1) % size) * size + x] - height[((y + size - 1) % size) * size + x];
                    var n = new Vector3(-dx * strength, -dy * strength, 1f).normalized;
                    p[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            tex.SetPixels(p);
            tex.Apply(true, false);
            return tex;
        }

        /// <summary>
        /// 自動販賣機的樣品展示窗（256 × 256，整張貼滿展示窗）：背光的白底、3 排各 6 罐，每罐下面一條紅（熱的）或藍（冷的）的色條和一顆白色的小按鈕。
        /// 罐子只有顏色和形狀（咖啡的深咖啡、茶的綠、可可的紅褐，還有幾種別的顏色），沒有任何字、標誌。
        /// </summary>
        public static void CreateVendingDisplay(int seed, out Texture2D albedo, out Texture2D light)
        {
            const int size = 256;
            albedo = NewTexture("ParkVendingAlbedo", size, size, clamp: true);
            light = NewTexture("ParkVendingLight", size, size, clamp: true);
            var a = new Color[size * size];
            var l = new Color[size * size];
            Color[] cans =
            {
                new Color(0.30f, 0.18f, 0.10f), new Color(0.10f, 0.12f, 0.22f), new Color(0.22f, 0.48f, 0.22f), new Color(0.58f, 0.20f, 0.15f),
                new Color(0.62f, 0.50f, 0.40f), new Color(0.55f, 0.72f, 0.86f), new Color(0.88f, 0.60f, 0.18f), new Color(0.12f, 0.12f, 0.13f),
                new Color(0.42f, 0.62f, 0.30f), new Color(0.70f, 0.52f, 0.34f),
            };
            var random = new System.Random(seed);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float v = 0.93f + 0.07f * Mathf.Sin(y / (float)size * Mathf.PI);
                    Set(a, l, x, y, size, new Color(v, v, v * 1.02f));
                }
            const int rows = 3, perRow = 6, margin = 12;
            int rowHeight = size / rows;
            int slot = (size - margin * 2) / perRow;
            for (int r = 0; r < rows; r++)
            {
                int bottom = size - (r + 1) * rowHeight;
                // 每排下面：深色的層板
                for (int y = bottom + 2; y < bottom + 18; y++)
                    for (int x = margin - 6; x < size - margin + 6; x++)
                        Set(a, l, x, y, size, new Color(0.12f, 0.12f, 0.13f));
                for (int s = 0; s < perRow; s++)
                {
                    int cx = margin + s * slot + slot / 2;
                    bool hot = random.NextDouble() < 0.5;
                    Color strip = hot ? new Color(0.85f, 0.15f, 0.12f) : new Color(0.15f, 0.40f, 0.85f);
                    for (int y = bottom + 12; y < bottom + 16; y++)
                        for (int x = cx - 12; x < cx + 12; x++)
                            Set(a, l, x, y, size, strip);
                    for (int y = bottom + 5; y < bottom + 9; y++)
                        for (int x = cx - 5; x < cx + 5; x++)
                            Set(a, l, x, y, size, new Color(0.88f, 0.90f, 0.92f));
                    Color body = cans[random.Next(cans.Length)];
                    Color band = Color.Lerp(body, Color.white, 0.5f);
                    int baseY = bottom + 24, height = 40, half = 12;
                    for (int y = baseY; y < baseY + height; y++)
                        for (int x = cx - half; x < cx + half; x++)
                        {
                            bool label = y > baseY + height / 3 && y < baseY + height * 2 / 3;
                            float shade = 0.72f + 0.28f * Mathf.Cos((x - cx) / (float)half * 1.3f);
                            Set(a, l, x, y, size, (label ? band : body) * shade);
                        }
                    // 罐頂的鋁色
                    for (int y = baseY + height; y < baseY + height + 4; y++)
                        for (int x = cx - half + 2; x < cx + half - 2; x++)
                            Set(a, l, x, y, size, new Color(0.76f, 0.77f, 0.79f));
                }
            }
            Finish(albedo, a);
            Finish(light, l);
        }

        static void Set(Color[] albedo, Color[] light, int x, int y, int width, Color c)
        {
            if (x < 0 || x >= width || y < 0 || y >= albedo.Length / width) return;
            c.a = 1f;
            albedo[y * width + x] = c;
            light[y * width + x] = c;
        }
    }

    /// <summary>公園的小東西在調色盤上的顏色（<see cref="ParkMaterials.PropColors"/>）。</summary>
    public enum ParkColor
    {
        ReflectorYellow,
        Black,
        BinGray,
        BinLid,
        CapStone,
        PlasticWhite,
        WoodDark,
        MetalGray,
    }
}
