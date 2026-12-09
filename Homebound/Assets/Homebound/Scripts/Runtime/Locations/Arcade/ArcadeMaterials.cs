using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 電玩場所的材質，集中在這裡管理。材質用公寓地點的工具產生（<see cref="ApartmentMaterials"/>），
    /// 電玩場所專用的貼圖在這個檔案裡用程式畫：地毯、招牌、玻璃櫃的背板、音樂遊戲的螢幕、拍貼機的外觀和布簾、海報、空氣曲棍球台——
    /// 全部是色塊、圓、條紋這類抽象的圖案，**沒有任何文字、數字、標誌、人像、真實的遊戲或角色**。
    /// 建出來的材質、貼圖都登記到 <see cref="ApartmentOwnedAssets"/>，地點刪掉時一起釋放。
    /// 會慢慢變化的材質（霓虹燈條、螢幕）由 <see cref="ArcadeMotion"/> 改它們的發光顏色和貼圖位移（共用的材質，一次改全部）。
    /// </summary>
    public sealed class ArcadeMaterials
    {
        // 外殼
        public Material Carpet, Wall, Ceiling, Duct, Baseboard, Frame, Glass, WindowFilm, BackDoor, ColumnPanel;
        // 發光的燈條、天花板的燈、海報
        public Material NeonPink, NeonCyan, NeonViolet, NeonAmber, LedWhite, Downlight, Poster;
        // 夾娃娃機
        public Material MachineBody, MachineTrim, CraneGlass, CraneBed, CraneBackdrop, SignArt, PanelBlack, ClawGold, Prize, Acrylic, ChuteDark;
        // 音樂遊戲
        public Material RhythmBody, RhythmScreen, ButtonGlow, ButtonRim, SpeakerGrille;
        // 拍貼機
        public Material BoothPanelA, BoothPanelB, CurtainA, CurtainB, BoothInterior, BoothBackdrop, BoothLightPanel, BoothScreen, Lens, BoothFloor;
        // 其他
        public Material CounterTop, CounterBody, ShelfWood, Exchanger, ExchangerScreen, StoolCushion, StoolBase, Basket, ShowcaseGlass,
            VendingBody, VendingGlow, HockeyTop, HockeyRail, HockeyGlow, Palette;
        // 窗外
        public Material Sidewalk, Asphalt, Curb, RoadLine, Facade, StreetLamp, Pole, StoreGlow;

        /// <summary>霓虹燈條的顏色（線性的發光顏色之前）：ArcadeMotion 用它們當基準，慢慢起伏。</summary>
        public static readonly Color PinkColor = new Color(1.00f, 0.36f, 0.72f);
        public static readonly Color CyanColor = new Color(0.30f, 0.86f, 1.00f);
        public static readonly Color VioletColor = new Color(0.64f, 0.46f, 1.00f);
        public static readonly Color AmberColor = new Color(1.00f, 0.70f, 0.36f);
        /// <summary>霓虹燈條的發光強度：太亮會整條變成白色（看不出顏色），1.3 左右顏色和泛光都在。</summary>
        public const float NeonIntensity = 1.3f;
        /// <summary>
        /// 獎品和獎品台自己發一點光：真的夾娃娃機玻璃櫃裡有很亮的 LED，獎品看起來又亮又飽和；這裡不能每台加一盞即時燈，
        /// 所以讓獎品（調色盤的顏色）和白色的台子自己亮一點。
        /// </summary>
        public const float PrizeGlow = 0.32f;
        public const float BedGlow = 0.28f;

        // ---- 調色盤（夾娃娃機的機身、獎品、按鈕、景品盒：一個材質、很多顏色） ----

        public const int PaletteCells = 8;

        public enum Hue
        {
            Pink, BabyBlue, Mint, Lavender, Butter, Peach, White, Coral,
            Cyan, Lilac, Cream, SoftGreen, Navy, Charcoal, Silver, Gold,
            Red, Blue, Green, Yellow, Orange, Purple, Teal, Brown, Black,
        }

        static readonly Color[] PaletteColors =
        {
            new Color(0.96f, 0.62f, 0.74f), new Color(0.55f, 0.76f, 0.96f), new Color(0.56f, 0.88f, 0.74f), new Color(0.74f, 0.64f, 0.94f),
            new Color(0.98f, 0.88f, 0.52f), new Color(0.98f, 0.72f, 0.56f), new Color(0.94f, 0.94f, 0.95f), new Color(0.95f, 0.47f, 0.47f),
            new Color(0.45f, 0.85f, 0.92f), new Color(0.90f, 0.58f, 0.90f), new Color(0.97f, 0.93f, 0.82f), new Color(0.66f, 0.84f, 0.50f),
            new Color(0.10f, 0.12f, 0.22f), new Color(0.16f, 0.16f, 0.18f), new Color(0.75f, 0.76f, 0.78f), new Color(0.86f, 0.70f, 0.36f),
            new Color(0.86f, 0.20f, 0.24f), new Color(0.20f, 0.42f, 0.86f), new Color(0.20f, 0.70f, 0.42f), new Color(0.98f, 0.80f, 0.18f),
            new Color(0.98f, 0.55f, 0.18f), new Color(0.56f, 0.30f, 0.82f), new Color(0.10f, 0.62f, 0.64f), new Color(0.45f, 0.30f, 0.20f),
            new Color(0.04f, 0.04f, 0.05f),
        };

        /// <summary>調色盤上某個顏色的 UV（格子正中間）。</summary>
        public static Vector2 Uv(Hue hue)
        {
            int i = (int)hue;
            return new Vector2((i % PaletteCells + 0.5f) / PaletteCells, (i / PaletteCells + 0.5f) / PaletteCells);
        }

        public static ArcadeMaterials Create(ApartmentOwnedAssets owned, System.Random random)
        {
            Texture2D palette = PaletteTexture(owned);
            Texture2D fabric = ApartmentMaterials.Fabric(owned, random);
            Texture2D hairline = ApartmentMaterials.Hairline(owned, random);
            Texture2D speckle = ApartmentMaterials.Speckle(owned, random);
            Texture2D signs = SignAtlas(owned, random);
            Texture2D backdrops = CraneBackdropAtlas(owned);
            Texture2D lanes = ScreenLanes(owned, random);
            Texture2D boothArt = BoothArt(owned);
            Texture2D dots = CurtainDots(owned);
            Texture2D posters = PosterAtlas(owned);
            Texture2D gradient = BackdropGradient(owned);
            Texture2D preview = PreviewPattern(owned);
            Texture2D holes = HockeyHoles(owned);
            Texture2D grille = Grille(owned);
            (Texture2D facadeAlbedo, Texture2D facadeLights) = ApartmentMaterials.Facade(owned, random, FacadeCells);

            var m = new ArcadeMaterials
            {
                Carpet = ApartmentMaterials.Lit(owned, "ArcadeCarpet", Color.white, 0.04f, 0f, CarpetTexture(owned, random), new Vector2(1f / CarpetTileMeters, 1f / CarpetTileMeters)),
                Wall = ApartmentMaterials.Lit(owned, "ArcadeWall", new Color(0.075f, 0.075f, 0.10f), 0.25f, 0f, speckle, new Vector2(1.2f, 1.2f)),
                Ceiling = ApartmentMaterials.Lit(owned, "ArcadeCeiling", new Color(0.030f, 0.030f, 0.036f), 0.10f),
                Duct = ApartmentMaterials.Lit(owned, "ArcadeDuct", new Color(0.10f, 0.10f, 0.11f), 0.35f, 0.4f, hairline, new Vector2(1f / 0.3f, 1f / 0.3f)),
                Baseboard = ApartmentMaterials.Lit(owned, "ArcadeBaseboard", new Color(0.03f, 0.03f, 0.035f), 0.4f),
                Frame = ApartmentMaterials.Lit(owned, "ArcadeFrame", new Color(0.12f, 0.12f, 0.13f), 0.55f, 0.7f),
                Glass = ApartmentMaterials.Glass(owned, "ArcadeDoorGlass", new Color(0.04f, 0.05f, 0.06f, 0.10f), 0.95f, reflectEnvironment: false, lightHighlights: false),
                WindowFilm = ApartmentMaterials.Translucent(owned, "ArcadeWindowFilm", new Color(0.86f, 0.84f, 0.92f, 0.78f), 0.3f),
                BackDoor = ApartmentMaterials.Lit(owned, "ArcadeBackDoor", new Color(0.16f, 0.16f, 0.19f), 0.4f, 0.2f),
                ColumnPanel = ApartmentMaterials.Lit(owned, "ArcadeColumn", new Color(0.09f, 0.09f, 0.12f), 0.55f, 0.2f),

                NeonPink = ApartmentMaterials.Emissive(owned, "ArcadeNeonPink", PinkColor, NeonIntensity),
                NeonCyan = ApartmentMaterials.Emissive(owned, "ArcadeNeonCyan", CyanColor, NeonIntensity),
                NeonViolet = ApartmentMaterials.Emissive(owned, "ArcadeNeonViolet", VioletColor, NeonIntensity),
                NeonAmber = ApartmentMaterials.Emissive(owned, "ArcadeNeonAmber", AmberColor, NeonIntensity * 0.8f),
                LedWhite = ApartmentMaterials.Emissive(owned, "ArcadeLedWhite", new Color(0.92f, 0.96f, 1.00f), 1.7f),
                Downlight = ApartmentMaterials.Emissive(owned, "ArcadeDownlight", new Color(1.00f, 0.90f, 0.78f), 1.8f),
                Poster = Glowing(ApartmentMaterials.Lit(owned, "ArcadePoster", Color.white, 0.35f, 0f, posters), posters, 0.35f),

                MachineBody = ApartmentMaterials.Lit(owned, "ArcadeMachineBody", Color.white, 0.62f, 0f, palette),
                MachineTrim = ApartmentMaterials.NoLightHighlights(ApartmentMaterials.Lit(owned, "ArcadeMachineTrim", new Color(0.80f, 0.81f, 0.84f), 0.78f, 1f)),
                CraneGlass = ApartmentMaterials.Glass(owned, "ArcadeCraneGlass", new Color(0.05f, 0.06f, 0.07f, 0.06f), 0.96f, reflectEnvironment: false, lightHighlights: false),
                CraneBed = Glowing(ApartmentMaterials.Lit(owned, "ArcadeCraneBed", new Color(0.92f, 0.92f, 0.95f), 0.35f), null, BedGlow),
                CraneBackdrop = ApartmentMaterials.Emissive(owned, "ArcadeCraneBackdrop", Color.white, 0.55f, backdrops),
                SignArt = ApartmentMaterials.Emissive(owned, "ArcadeSignArt", Color.white, 1.25f, signs),
                PanelBlack = ApartmentMaterials.Lit(owned, "ArcadePanelBlack", new Color(0.03f, 0.03f, 0.035f), 0.75f),
                ClawGold = ApartmentMaterials.NoLightHighlights(ApartmentMaterials.Lit(owned, "ArcadeClawMetal", new Color(0.88f, 0.76f, 0.46f), 0.75f, 1f)),
                Prize = Glowing(ApartmentMaterials.Lit(owned, "ArcadePrize", Color.white, 0.12f, 0f, palette), palette, PrizeGlow),
                Acrylic = ApartmentMaterials.Glass(owned, "ArcadeAcrylic", new Color(0.55f, 0.75f, 0.85f, 0.16f), 0.9f, reflectEnvironment: false, lightHighlights: false),
                ChuteDark = ApartmentMaterials.Lit(owned, "ArcadeChute", new Color(0.05f, 0.05f, 0.06f), 0.3f),

                RhythmBody = ApartmentMaterials.Lit(owned, "ArcadeRhythmBody", new Color(0.075f, 0.075f, 0.105f), 0.72f, 0.1f),
                RhythmScreen = ApartmentMaterials.Emissive(owned, "ArcadeRhythmScreen", Color.white, 1.35f, lanes, new Vector2(1f, 1f), Color.black),
                ButtonGlow = ApartmentMaterials.Emissive(owned, "ArcadeButtonGlow", Color.white, 0.9f, palette),
                ButtonRim = ApartmentMaterials.Lit(owned, "ArcadeButtonRim", new Color(0.12f, 0.12f, 0.14f), 0.6f, 0.3f),
                SpeakerGrille = ApartmentMaterials.Lit(owned, "ArcadeSpeakerGrille", new Color(0.10f, 0.10f, 0.11f), 0.3f, 0f, grille, new Vector2(1f / 0.06f, 1f / 0.06f)),

                // 拍貼機的外觀是有背光的面板（真的機台外面是一大片亮的燈箱）：底色和發光都是同一個粉彩色
                BoothPanelA = Tinted(ApartmentMaterials.Lit(owned, "ArcadeBoothPanelA", new Color(1.00f, 0.86f, 0.93f), 0.45f, 0f, boothArt, new Vector2(1f / 1.2f, 1f / 1.2f)), boothArt, new Color(1.00f, 0.72f, 0.86f), BoothPanelGlow),
                BoothPanelB = Tinted(ApartmentMaterials.Lit(owned, "ArcadeBoothPanelB", new Color(0.84f, 0.93f, 1.00f), 0.45f, 0f, boothArt, new Vector2(1f / 1.2f, 1f / 1.2f)), boothArt, new Color(0.66f, 0.84f, 1.00f), BoothPanelGlow),
                CurtainA = ApartmentMaterials.DoubleSided(ApartmentMaterials.Lit(owned, "ArcadeCurtainA", new Color(0.98f, 0.66f, 0.82f), 0.08f, 0f, dots, new Vector2(1f / 0.4f, 1f / 0.4f))),
                CurtainB = ApartmentMaterials.DoubleSided(ApartmentMaterials.Lit(owned, "ArcadeCurtainB", new Color(0.62f, 0.80f, 0.98f), 0.08f, 0f, dots, new Vector2(1f / 0.4f, 1f / 0.4f))),
                BoothInterior = ApartmentMaterials.Lit(owned, "ArcadeBoothInterior", new Color(0.93f, 0.93f, 0.95f), 0.35f),
                BoothBackdrop = ApartmentMaterials.Emissive(owned, "ArcadeBoothBackdrop", new Color(1.00f, 0.86f, 0.92f), 0.62f, gradient),
                BoothLightPanel = ApartmentMaterials.Emissive(owned, "ArcadeBoothLightPanel", new Color(1.00f, 0.98f, 0.96f), 1.45f),
                BoothScreen = ApartmentMaterials.Emissive(owned, "ArcadeBoothScreen", Color.white, 1.0f, preview),
                Lens = ApartmentMaterials.Lit(owned, "ArcadeLens", new Color(0.02f, 0.02f, 0.03f), 0.95f, 0.2f),
                BoothFloor = ApartmentMaterials.Lit(owned, "ArcadeBoothFloor", new Color(0.88f, 0.88f, 0.90f), 0.55f),

                CounterTop = ApartmentMaterials.Lit(owned, "ArcadeCounterTop", new Color(0.86f, 0.86f, 0.88f), 0.55f, 0f, speckle, new Vector2(2f, 2f)),
                CounterBody = ApartmentMaterials.Lit(owned, "ArcadeCounterBody", new Color(0.12f, 0.12f, 0.16f), 0.5f),
                ShelfWood = ApartmentMaterials.Lit(owned, "ArcadeShelf", new Color(0.70f, 0.70f, 0.72f), 0.4f),
                Exchanger = ApartmentMaterials.NoLightHighlights(ApartmentMaterials.Lit(owned, "ArcadeExchanger", new Color(0.62f, 0.64f, 0.68f), 0.55f, 0.8f, hairline, new Vector2(1f / 0.3f, 1f / 0.3f))),
                ExchangerScreen = ApartmentMaterials.Emissive(owned, "ArcadeExchangerScreen", new Color(0.55f, 0.85f, 1.00f), 1.1f),
                StoolCushion = ApartmentMaterials.Lit(owned, "ArcadeStoolCushion", new Color(0.55f, 0.18f, 0.32f), 0.25f, 0f, fabric, new Vector2(1f / 0.10f, 1f / 0.10f)),
                StoolBase = ApartmentMaterials.Lit(owned, "ArcadeStoolBase", new Color(0.06f, 0.06f, 0.07f), 0.45f),
                Basket = ApartmentMaterials.Lit(owned, "ArcadeBasket", new Color(0.16f, 0.30f, 0.62f), 0.45f),
                ShowcaseGlass = ApartmentMaterials.Glass(owned, "ArcadeShowcaseGlass", new Color(0.05f, 0.06f, 0.07f, 0.06f), 0.95f, reflectEnvironment: false, lightHighlights: false),
                VendingBody = ApartmentMaterials.Lit(owned, "ArcadeVendingBody", new Color(0.82f, 0.83f, 0.85f), 0.45f),
                VendingGlow = ApartmentMaterials.Emissive(owned, "ArcadeVendingGlow", new Color(0.92f, 0.96f, 1f), 1.3f, CafeMaterials.VendingTexture(owned, random)),
                HockeyTop = ApartmentMaterials.Lit(owned, "ArcadeHockeyTop", new Color(0.90f, 0.93f, 0.97f), 0.75f, 0f, holes, new Vector2(1f / 0.24f, 1f / 0.24f)),
                HockeyRail = ApartmentMaterials.Lit(owned, "ArcadeHockeyRail", new Color(0.18f, 0.30f, 0.70f), 0.6f, 0.2f),
                HockeyGlow = ApartmentMaterials.Emissive(owned, "ArcadeHockeyGlow", new Color(0.70f, 0.85f, 1.00f), 1.4f),
                Palette = ApartmentMaterials.Lit(owned, "ArcadePalette", Color.white, 0.3f, 0f, palette),

                Sidewalk = ApartmentMaterials.Lit(owned, "ArcadeSidewalk", new Color(0.20f, 0.20f, 0.21f), 0.2f, 0f, speckle, new Vector2(1.5f, 1.5f)),
                Asphalt = ApartmentMaterials.Lit(owned, "ArcadeAsphalt", new Color(0.075f, 0.075f, 0.08f), 0.35f, 0f, speckle, new Vector2(1.2f, 1.2f)),
                Curb = ApartmentMaterials.Lit(owned, "ArcadeCurb", new Color(0.26f, 0.26f, 0.26f), 0.15f),
                RoadLine = ApartmentMaterials.Lit(owned, "ArcadeRoadLine", new Color(0.50f, 0.50f, 0.48f), 0.2f),
                StreetLamp = ApartmentMaterials.Emissive(owned, "ArcadeStreetLamp", new Color(0.86f, 0.93f, 1f), 3.0f, null, null, Color.black),
                Pole = ApartmentMaterials.Lit(owned, "ArcadePole", new Color(0.10f, 0.10f, 0.10f), 0.2f),
                StoreGlow = ApartmentMaterials.Emissive(owned, "ArcadeStoreGlow", new Color(1f, 0.86f, 0.66f), 0.9f, null, null, Color.black),
            };
            m.Facade = ApartmentMaterials.Lit(owned, "ArcadeFacade", new Color(0.06f, 0.06f, 0.066f), 0.25f, 0f, facadeAlbedo, Vector2.one);
            m.Facade.EnableKeyword("_EMISSION");
            m.Facade.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.Facade.SetTexture("_EmissionMap", facadeLights);
            m.Facade.SetColor("_EmissionColor", Color.white * 0.9f);
            return m;
        }

        /// <summary>在一般的材質上加一點自己發光（海報：店裡很暗，海報框裡有背光）。</summary>
        static Material Glowing(Material m, Texture2D map, float intensity)
        {
            return Tinted(m, map, Color.white, intensity);
        }

        /// <summary>同 <see cref="Glowing"/>，發光的顏色是 tint（灰階的貼圖由它上色）。</summary>
        static Material Tinted(Material m, Texture2D map, Color tint, float intensity)
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.SetTexture("_EmissionMap", map);
            m.SetColor("_EmissionColor", tint * intensity);
            return m;
        }

        /// <summary>拍貼機外面的面板自己發光的強度（背光的燈箱，不能比裡面的燈板亮）。</summary>
        public const float BoothPanelGlow = 0.30f;

        /// <summary>窗外大樓立面的貼圖一邊有幾格（同咖啡廳）。</summary>
        public const int FacadeCells = 8;
        public const float FacadeCellSize = 3f;
        /// <summary>地毯的一張貼圖是幾公尺見方。</summary>
        public const float CarpetTileMeters = 2.0f;

        // ---- 招牌的圖集（夾娃娃機、音樂遊戲、拍貼機的招牌共用）：2 欄 × 5 列，每格 512 × 102 ----

        public const int SignColumns = 2;
        public const int SignRows = 5;
        public static int SignCount => SignColumns * SignRows;

        /// <summary>第 index 個招牌在圖集上的範圍（往內縮半個像素）。</summary>
        public static Rect SignUv(int index)
        {
            int i = ((index % SignCount) + SignCount) % SignCount;
            int col = i % SignColumns, row = i / SignColumns;
            const float insetU = 0.5f / 1024f, insetV = 0.5f / 512f;
            return new Rect((float)col / SignColumns + insetU, (float)row / SignRows + insetV, 1f / SignColumns - 2f * insetU, 1f / SignRows - 2f * insetV);
        }

        // ---- 貼圖（全部是抽象的圖案） ----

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

        static Color32 C(Color c) => new Color32((byte)(Mathf.Clamp01(c.r) * 255f), (byte)(Mathf.Clamp01(c.g) * 255f), (byte)(Mathf.Clamp01(c.b) * 255f), 255);

        static float Smooth(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        /// <summary>調色盤（8 × 8 格，每格 4 像素；不做 mipmap、不內插：每一格就是一個顏色）。</summary>
        static Texture2D PaletteTexture(ApartmentOwnedAssets owned)
        {
            const int cell = 4;
            const int size = PaletteCells * cell;
            Texture2D tex = owned.Add(new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "ArcadePalette", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp });
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int index = (y / cell) * PaletteCells + x / cell;
                    pixels[y * size + x] = C(index < PaletteColors.Length ? PaletteColors[index] : Color.gray);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>
        /// 地毯（一張 = 2 公尺見方，可以無縫重複）：深藍灰的底、很淡的大塊明暗，上面散著小小的彩色圓點和細的弧線（電子遊樂場常見的那種地毯，但很低調）。
        /// </summary>
        static Texture2D CarpetTexture(ApartmentOwnedAssets owned, System.Random random)
        {
            const int size = 512;
            Texture2D tex = NewTexture(owned, "ArcadeCarpet", size, size, TextureWrapMode.Repeat);
            var pixels = new Color32[size * size];
            var broad = new ApartmentMaterials.TileNoise(6, 6, random);
            var fine = new ApartmentMaterials.TileNoise(128, 128, random);
            var baseColor = new Color(0.085f, 0.085f, 0.125f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float n = 0.86f + 0.20f * broad.Sample(u, v) + 0.12f * (fine.Sample(u, v) - 0.5f) + 0.06f * ((x + y) % 4 < 2 ? 1f : 0f);
                    pixels[y * size + x] = C(baseColor * n);
                }
            }
            Color[] accents =
            {
                new Color(0.62f, 0.30f, 0.52f), new Color(0.24f, 0.52f, 0.62f), new Color(0.62f, 0.50f, 0.26f), new Color(0.42f, 0.34f, 0.66f),
            };
            // 小圓點（每張約 90 個，半徑 4–9 像素 = 1.5–3.5 公分）
            for (int k = 0; k < 90; k++)
            {
                int cx = random.Next(size), cy = random.Next(size);
                float r = 4f + (float)random.NextDouble() * 5f;
                Color c = accents[random.Next(accents.Length)];
                Stamp(pixels, size, cx, cy, r, (dx, dy, d) => d < r ? 1f - Smooth(r - 1.5f, r, d) : 0f, c, 0.85f);
            }
            // 細的弧線（圓的四分之一，像散落的彩色紙片）
            for (int k = 0; k < 26; k++)
            {
                int cx = random.Next(size), cy = random.Next(size);
                float r = 14f + (float)random.NextDouble() * 18f;
                float start = (float)random.NextDouble() * Mathf.PI * 2f;
                Color c = accents[random.Next(accents.Length)];
                Stamp(pixels, size, cx, cy, r + 3f, (dx, dy, d) =>
                {
                    float a = Mathf.Repeat(Mathf.Atan2(dy, dx) - start, Mathf.PI * 2f);
                    if (a > Mathf.PI / 2f) return 0f;
                    return 1f - Smooth(1.2f, 2.4f, Mathf.Abs(d - r));
                }, c, 0.7f);
            }
            return Finish(tex, pixels);
        }

        /// <summary>在 (cx, cy) 周圍 extent 像素內，照 shape 的權重（0–1）混入顏色（會繞到另一邊：貼圖要能無縫重複）。</summary>
        static void Stamp(Color32[] pixels, int size, int cx, int cy, float extent, System.Func<float, float, float, float> shape, Color color, float strength)
        {
            int e = Mathf.CeilToInt(extent);
            for (int dy = -e; dy <= e; dy++)
            {
                for (int dx = -e; dx <= e; dx++)
                {
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float w = shape(dx, dy, d) * strength;
                    if (w <= 0f) continue;
                    int x = ((cx + dx) % size + size) % size, y = ((cy + dy) % size + size) % size;
                    Color32 p = pixels[y * size + x];
                    var old = new Color(p.r / 255f, p.g / 255f, p.b / 255f);
                    pixels[y * size + x] = C(Color.Lerp(old, color, Mathf.Clamp01(w)));
                }
            }
        }

        /// <summary>
        /// 招牌的圖集（1024 × 512；2 欄 × 5 列）：每一格是一種抽象的招牌——漸層的底，加上圓點、波浪、星形的亮點、條紋、同心圓…。沒有任何文字。
        /// </summary>
        static Texture2D SignAtlas(ApartmentOwnedAssets owned, System.Random random)
        {
            const int width = 1024, height = 512;
            Texture2D tex = NewTexture(owned, "ArcadeSigns", width, height, TextureWrapMode.Clamp);
            var pixels = new Color32[width * height];
            (Color a, Color b, Color accent)[] schemes =
            {
                (new Color(1.00f, 0.55f, 0.75f), new Color(0.70f, 0.50f, 1.00f), new Color(1f, 1f, 0.85f)),
                (new Color(0.35f, 0.85f, 1.00f), new Color(0.45f, 0.55f, 1.00f), new Color(1f, 0.95f, 0.60f)),
                (new Color(1.00f, 0.78f, 0.40f), new Color(1.00f, 0.50f, 0.55f), new Color(1f, 1f, 1f)),
                (new Color(0.50f, 0.95f, 0.75f), new Color(0.30f, 0.70f, 0.95f), new Color(1f, 0.85f, 0.95f)),
                (new Color(0.80f, 0.60f, 1.00f), new Color(1.00f, 0.60f, 0.85f), new Color(0.80f, 1f, 1f)),
                (new Color(1.00f, 0.90f, 0.50f), new Color(0.60f, 0.95f, 0.60f), new Color(1f, 0.6f, 0.8f)),
                (new Color(0.40f, 0.60f, 1.00f), new Color(0.75f, 0.45f, 1.00f), new Color(0.6f, 1f, 1f)),
                (new Color(1.00f, 0.62f, 0.50f), new Color(1.00f, 0.82f, 0.55f), new Color(1f, 1f, 0.9f)),
                (new Color(0.55f, 0.90f, 0.95f), new Color(0.95f, 0.70f, 0.95f), new Color(1f, 1f, 0.8f)),
                (new Color(0.95f, 0.50f, 0.65f), new Color(0.55f, 0.40f, 0.90f), new Color(1f, 0.9f, 0.6f)),
            };
            int cellW = width / SignColumns, cellH = height / SignRows;
            for (int index = 0; index < SignCount; index++)
            {
                int col = index % SignColumns, row = index / SignColumns;
                (Color a, Color b, Color accent) = schemes[index % schemes.Length];
                int style = index % 5;
                float phase = (float)random.NextDouble() * 6.28f;
                for (int y = 0; y < cellH; y++)
                {
                    for (int x = 0; x < cellW; x++)
                    {
                        float u = (x + 0.5f) / cellW, v = (y + 0.5f) / cellH;
                        float aspect = (float)cellW / cellH;
                        Color c = Color.Lerp(a, b, u);
                        // 上下邊緣暗一點（招牌的框）
                        float edge = Mathf.Min(v, 1f - v) * cellH;
                        if (edge < 5f) c *= 0.35f + 0.13f * edge;
                        float px = u * aspect, py = v;
                        switch (style)
                        {
                            case 0: // 一排圓點，大小起伏
                            {
                                float cellX = Mathf.Repeat(px * 2.2f, 1f) - 0.5f;
                                float r = 0.18f + 0.10f * Mathf.Sin(Mathf.Floor(px * 2.2f) * 1.7f + phase);
                                float d = Mathf.Sqrt(cellX * cellX + (py - 0.5f) * (py - 0.5f) * 4f);
                                if (d < r * 1.6f) c = Color.Lerp(c, accent, 1f - Smooth(r * 1.2f, r * 1.6f, d));
                                break;
                            }
                            case 1: // 兩條波浪
                            {
                                float w1 = 0.5f + 0.22f * Mathf.Sin(px * 3.2f + phase);
                                float w2 = 0.5f + 0.22f * Mathf.Sin(px * 3.2f + phase + 2.2f);
                                float d = Mathf.Min(Mathf.Abs(py - w1), Mathf.Abs(py - w2));
                                c = Color.Lerp(c, accent, 1f - Smooth(0.05f, 0.09f, d));
                                break;
                            }
                            case 2: // 四角星形的亮點
                            {
                                float cellX = Mathf.Repeat(px * 1.6f + 0.25f, 1f) - 0.5f;
                                float dy = (py - 0.5f) * 1.3f;
                                float star = Mathf.Abs(cellX) * Mathf.Abs(dy) * 60f + Mathf.Sqrt(cellX * cellX + dy * dy) * 2.2f;
                                c = Color.Lerp(c, accent, 1f - Smooth(0.35f, 0.6f, star));
                                break;
                            }
                            case 3: // 斜的條紋
                            {
                                float s = Mathf.Repeat(px * 4f + py * 1.2f, 1f);
                                if (s < 0.32f) c = Color.Lerp(c, accent, 0.55f);
                                break;
                            }
                            default: // 同心圓（從中間往外）
                            {
                                float d = Mathf.Sqrt((px - aspect / 2f) * (px - aspect / 2f) + (py - 0.5f) * (py - 0.5f));
                                float ring = Mathf.Repeat(d * 5f + phase * 0.1f, 1f);
                                if (ring < 0.22f) c = Color.Lerp(c, accent, 0.65f);
                                break;
                            }
                        }
                        pixels[(row * cellH + y) * width + col * cellW + x] = C(c);
                    }
                }
            }
            return Finish(tex, pixels);
        }

        /// <summary>夾娃娃機玻璃櫃的背板（512 × 512：2 × 2 種）：淡淡的漸層，加上大圓點或條紋（很亮的粉彩色）。</summary>
        static Texture2D CraneBackdropAtlas(ApartmentOwnedAssets owned)
        {
            const int size = 512, cell = 256;
            Texture2D tex = NewTexture(owned, "ArcadeCraneBackdrops", size, size, TextureWrapMode.Clamp);
            var pixels = new Color32[size * size];
            (Color top, Color bottom, Color dot)[] schemes =
            {
                (new Color(1.00f, 0.86f, 0.93f), new Color(0.90f, 0.74f, 0.98f), new Color(1f, 1f, 1f)),
                (new Color(0.82f, 0.95f, 1.00f), new Color(0.70f, 0.82f, 1.00f), new Color(1f, 1f, 0.92f)),
                (new Color(1.00f, 0.95f, 0.78f), new Color(1.00f, 0.80f, 0.74f), new Color(1f, 1f, 1f)),
                (new Color(0.84f, 1.00f, 0.90f), new Color(0.74f, 0.92f, 0.96f), new Color(1f, 0.95f, 1f)),
            };
            for (int index = 0; index < 4; index++)
            {
                int col = index % 2, row = index / 2;
                (Color top, Color bottom, Color dot) = schemes[index];
                for (int y = 0; y < cell; y++)
                {
                    for (int x = 0; x < cell; x++)
                    {
                        float u = (x + 0.5f) / cell, v = (y + 0.5f) / cell;
                        Color c = Color.Lerp(bottom, top, v);
                        if (index % 2 == 0)
                        {
                            float gx = Mathf.Repeat(u * 5f + (Mathf.Floor(v * 5f) % 2f) * 0.5f, 1f) - 0.5f;
                            float gy = Mathf.Repeat(v * 5f, 1f) - 0.5f;
                            float d = Mathf.Sqrt(gx * gx + gy * gy);
                            c = Color.Lerp(c, dot, 1f - Smooth(0.16f, 0.22f, d));
                        }
                        else
                        {
                            float s = Mathf.Repeat(u * 6f, 1f);
                            if (s < 0.4f) c = Color.Lerp(c, dot, 0.45f);
                        }
                        pixels[(row * cell + y) * size + col * cell + x] = C(c);
                    }
                }
            }
            return Finish(tex, pixels);
        }

        /// <summary>第 index 種背板在圖集上的範圍。</summary>
        public static Rect BackdropUv(int index)
        {
            int i = ((index % 4) + 4) % 4;
            return new Rect((i % 2) * 0.5f + 0.002f, (i / 2) * 0.5f + 0.002f, 0.496f, 0.496f);
        }

        /// <summary>
        /// 音樂遊戲的螢幕（512 × 1024，上下可以無縫重複）：左右兩組、各 5 條直的軌道（給兩個人），
        /// 軌道裡有柔和的彩色光條（音符的抽象版，往下流：<see cref="ArcadeMotion"/> 慢慢移動貼圖的 v），背景是深藍紫色、往下流的小光點。
        /// 判定線（不動的那一條橫線）是螢幕前面另外一條發光的細條，不在貼圖裡。沒有任何文字、數字、角色。
        /// </summary>
        static Texture2D ScreenLanes(ApartmentOwnedAssets owned, System.Random random)
        {
            const int width = 512, height = 1024;
            Texture2D tex = NewTexture(owned, "ArcadeScreenLanes", width, height, TextureWrapMode.Repeat);
            var pixels = new Color32[width * height];
            Color[] laneColors =
            {
                new Color(1.00f, 0.45f, 0.70f), new Color(1.00f, 0.85f, 0.40f), new Color(0.45f, 0.95f, 0.70f),
                new Color(0.40f, 0.75f, 1.00f), new Color(0.75f, 0.55f, 1.00f),
            };
            var back = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float u = (x + 0.5f) / width;
                    float half = u < 0.5f ? u * 2f : (u - 0.5f) * 2f;   // 每一組裡的位置 0–1
                    // 軌道區在每一組的 0.08–0.92
                    Color c = new Color(0.035f, 0.035f, 0.085f);
                    if (half > 0.08f && half < 0.92f)
                    {
                        float lane = (half - 0.08f) / 0.84f * 5f;
                        float inLane = lane - Mathf.Floor(lane);
                        c = new Color(0.06f, 0.06f, 0.13f);
                        if (inLane < 0.04f || inLane > 0.96f) c = new Color(0.20f, 0.22f, 0.40f);
                    }
                    // 中間的分隔線
                    if (Mathf.Abs(u - 0.5f) < 0.006f) c = new Color(0.35f, 0.30f, 0.55f);
                    back[y * width + x] = c;
                }
            }
            // 光條（音符）：每一組每條軌道約 6 個，位置隨機；邊緣是柔的
            for (int group = 0; group < 2; group++)
            {
                for (int lane = 0; lane < 5; lane++)
                {
                    float laneCenter = group * 0.5f + (0.08f + (lane + 0.5f) / 5f * 0.84f) * 0.5f;
                    int count = 5 + random.Next(3);
                    for (int k = 0; k < count; k++)
                    {
                        float v = (float)random.NextDouble();
                        float length = 0.010f + (random.NextDouble() < 0.2 ? 0.05f : 0f);
                        Color col = laneColors[lane];
                        int cx = Mathf.RoundToInt(laneCenter * width);
                        // 一條軌道寬 0.84 ÷ 5 × 0.5 = 0.084（貼圖寬的比例）；光條佔軌道的八成
                        int halfW = Mathf.RoundToInt(0.084f * 0.5f * width * 0.80f);
                        int y0 = Mathf.RoundToInt((v - length / 2f) * height), y1 = Mathf.RoundToInt((v + length / 2f) * height);
                        for (int y = y0 - 6; y <= y1 + 6; y++)
                        {
                            int yy = ((y % height) + height) % height;
                            float dyEdge = y < y0 ? y0 - y : (y > y1 ? y - y1 : 0);
                            for (int x = cx - halfW - 4; x <= cx + halfW + 4; x++)
                            {
                                if (x < 0 || x >= width) continue;
                                float dxEdge = Mathf.Max(0f, Mathf.Abs(x - cx) - halfW);
                                float d = Mathf.Sqrt(dxEdge * dxEdge + dyEdge * dyEdge);
                                float w = 1f - Smooth(0f, 6f, d);
                                if (w <= 0f) continue;
                                Color core = d < 0.5f ? Color.Lerp(col, Color.white, 0.35f) : col;
                                back[yy * width + x] = Color.Lerp(back[yy * width + x], core, w);
                            }
                        }
                    }
                }
            }
            // 往下流的小光點
            for (int k = 0; k < 120; k++)
            {
                int cx = random.Next(width), cy = random.Next(height);
                for (int dy = -2; dy <= 2; dy++)
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        int x = cx + dx, y = ((cy + dy) % height + height) % height;
                        if (x < 0 || x >= width) continue;
                        float w = 1f - Smooth(0.5f, 2.5f, Mathf.Sqrt(dx * dx + dy * dy));
                        back[y * width + x] = Color.Lerp(back[y * width + x], new Color(0.55f, 0.55f, 0.85f), w * 0.6f);
                    }
            }
            for (int i = 0; i < pixels.Length; i++) pixels[i] = C(back[i]);
            return Finish(tex, pixels);
        }

        /// <summary>拍貼機外面的圖案（512 × 512，可以重複，灰階偏亮、由材質的底色上色）：大大小小的花形（五個圓疊成的花瓣）和圓點。</summary>
        static Texture2D BoothArt(ApartmentOwnedAssets owned)
        {
            const int size = 512;
            Texture2D tex = NewTexture(owned, "ArcadeBoothArt", size, size, TextureWrapMode.Repeat);
            var value = new float[size * size];
            for (int i = 0; i < value.Length; i++) value[i] = 0.78f;
            var flowers = new (float x, float y, float r)[]
            {
                (0.20f, 0.22f, 0.12f), (0.66f, 0.18f, 0.08f), (0.48f, 0.55f, 0.15f), (0.86f, 0.62f, 0.10f), (0.14f, 0.78f, 0.09f), (0.62f, 0.90f, 0.07f),
            };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                    float best = 0.78f;
                    foreach ((float fx, float fy, float r) in flowers)
                    {
                        // 會繞回來的距離（無縫重複）
                        float dx = Mathf.Repeat(u - fx + 0.5f, 1f) - 0.5f, dy = Mathf.Repeat(v - fy + 0.5f, 1f) - 0.5f;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float angle = Mathf.Atan2(dy, dx);
                        float petal = r * (0.72f + 0.28f * Mathf.Abs(Mathf.Cos(angle * 2.5f)));
                        if (d < petal) best = Mathf.Max(best, d < r * 0.28f ? 0.98f : 1.0f - 0.08f * d / petal);
                        else if (d < petal + 0.004f) best = Mathf.Min(best, 0.62f);
                    }
                    // 小圓點
                    float gx = Mathf.Repeat(u * 16f, 1f) - 0.5f, gy = Mathf.Repeat(v * 16f + (Mathf.Floor(u * 16f) % 2f) * 0.5f, 1f) - 0.5f;
                    if (best <= 0.78f && gx * gx + gy * gy < 0.04f) best = 0.92f;
                    value[y * size + x] = best;
                }
            }
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = C(new Color(value[i], value[i], value[i]));
            return Finish(tex, pixels);
        }

        /// <summary>布簾的圓點布（256 × 256，可以重複，灰階、由材質的底色上色）。</summary>
        static Texture2D CurtainDots(ApartmentOwnedAssets owned)
        {
            const int size = 256;
            Texture2D tex = NewTexture(owned, "ArcadeCurtainDots", size, size, TextureWrapMode.Repeat);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 4f, v = (y + 0.5f) / size * 4f;
                    float gx = Mathf.Repeat(u + (Mathf.Floor(v) % 2f) * 0.5f, 1f) - 0.5f, gy = Mathf.Repeat(v, 1f) - 0.5f;
                    float d = Mathf.Sqrt(gx * gx + gy * gy);
                    float value = 0.86f + (d < 0.16f ? 0.14f * (1f - Smooth(0.13f, 0.16f, d)) : 0f) - (((x + y) % 3 == 0) ? 0.02f : 0f);
                    pixels[y * size + x] = C(new Color(value, value, value));
                }
            }
            return Finish(tex, pixels);
        }

        /// <summary>海報（512 × 512：左右兩張直的，各 256 × 512）：大塊的色面、圓和條帶，沒有文字、沒有人物。</summary>
        static Texture2D PosterAtlas(ApartmentOwnedAssets owned)
        {
            const int width = 512, height = 512, half = 256;
            Texture2D tex = NewTexture(owned, "ArcadePosters", width, height, TextureWrapMode.Clamp);
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool left = x < half;
                    float u = ((left ? x : x - half) + 0.5f) / half, v = (y + 0.5f) / height;
                    Color c;
                    if (left)
                    {
                        // 深藍的底、從下往上的光暈、一個大的粉紅圓和三條細的彩帶
                        c = Color.Lerp(new Color(0.10f, 0.10f, 0.30f), new Color(0.32f, 0.16f, 0.48f), v);
                        float dx = u - 0.5f, dy = (v - 0.62f) * 2f;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        c = Color.Lerp(c, new Color(1f, 0.52f, 0.78f), 1f - Smooth(0.28f, 0.30f, d));
                        for (int k = 0; k < 3; k++)
                            if (Mathf.Abs(v - (0.22f + k * 0.06f) - 0.1f * Mathf.Sin(u * 6f + k)) < 0.012f) c = new Color(0.45f, 0.90f, 1f);
                    }
                    else
                    {
                        // 暖色的漸層、斜的色帶、一個黃色的星形
                        c = Color.Lerp(new Color(1f, 0.62f, 0.40f), new Color(1f, 0.40f, 0.55f), v);
                        float s = Mathf.Repeat(u * 2.5f - v * 1.5f, 1f);
                        if (s < 0.25f) c = Color.Lerp(c, new Color(1f, 0.85f, 0.70f), 0.6f);
                        float dx = (u - 0.5f), dy = (v - 0.70f) * 2f;
                        float star = Mathf.Abs(dx) * Mathf.Abs(dy) * 40f + Mathf.Sqrt(dx * dx + dy * dy) * 2.4f;
                        c = Color.Lerp(c, new Color(1f, 0.95f, 0.45f), 1f - Smooth(0.30f, 0.38f, star));
                    }
                    // 白色的邊
                    float border = Mathf.Min(Mathf.Min(u, 1f - u) * half, Mathf.Min(v, 1f - v) * height);
                    if (border < 6f) c = new Color(0.92f, 0.92f, 0.94f);
                    pixels[y * width + x] = C(c);
                }
            }
            return Finish(tex, pixels);
        }

        public static Rect PosterUv(int index) => (index % 2) == 0 ? new Rect(0.002f, 0f, 0.496f, 1f) : new Rect(0.502f, 0f, 0.496f, 1f);

        /// <summary>拍貼機的背景板（256 × 256）：中間亮、往外淡淡變粉紫的柔光（不是鏡子，沒有任何影像）。</summary>
        static Texture2D BackdropGradient(ApartmentOwnedAssets owned)
        {
            const int size = 256;
            Texture2D tex = NewTexture(owned, "ArcadeBoothBackdrop", size, size, TextureWrapMode.Clamp);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                    float dx = (u - 0.5f) * 1.2f, dy = (v - 0.62f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    Color c = Color.Lerp(new Color(1f, 0.98f, 0.98f), new Color(0.86f, 0.74f, 0.96f), Smooth(0.15f, 0.75f, d));
                    // 很淡的大圓點（布紋的感覺）
                    float gx = Mathf.Repeat(u * 7f, 1f) - 0.5f, gy = Mathf.Repeat(v * 7f, 1f) - 0.5f;
                    if (gx * gx + gy * gy < 0.03f) c *= 0.96f;
                    pixels[y * size + x] = C(c);
                }
            }
            return Finish(tex, pixels);
        }

        /// <summary>拍貼機的小螢幕（256 × 160）：抽象的預覽畫面——柔和的同心圓和閃亮的點（不是鏡像，不顯示人）。</summary>
        static Texture2D PreviewPattern(ApartmentOwnedAssets owned)
        {
            const int width = 256, height = 160;
            Texture2D tex = NewTexture(owned, "ArcadeBoothPreview", width, height, TextureWrapMode.Clamp);
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float u = (x + 0.5f) / width, v = (y + 0.5f) / height;
                    float dx = (u - 0.5f) * 1.6f, dy = v - 0.5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    Color c = Color.Lerp(new Color(1f, 0.80f, 0.90f), new Color(0.70f, 0.65f, 1f), Smooth(0f, 0.7f, d));
                    if (Mathf.Repeat(d * 6f, 1f) < 0.1f) c = Color.Lerp(c, Color.white, 0.5f);
                    if (Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v)) * height < 5f) c = new Color(0.95f, 0.95f, 1f);
                    pixels[y * width + x] = C(c);
                }
            }
            return Finish(tex, pixels);
        }

        /// <summary>空氣曲棍球台面的小孔（128 × 128，一張 = 24 公分見方，可以重複）。</summary>
        static Texture2D HockeyHoles(ApartmentOwnedAssets owned)
        {
            const int size = 128;
            Texture2D tex = NewTexture(owned, "ArcadeHockeyHoles", size, size, TextureWrapMode.Repeat);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float gx = Mathf.Repeat((x + 0.5f) / size * 8f, 1f) - 0.5f, gy = Mathf.Repeat((y + 0.5f) / size * 8f, 1f) - 0.5f;
                    float value = gx * gx + gy * gy < 0.012f ? 0.55f : 1f;
                    pixels[y * size + x] = C(new Color(value, value, value));
                }
            }
            return Finish(tex, pixels);
        }

        /// <summary>喇叭的網（64 × 64，一張 = 6 公分見方）。</summary>
        static Texture2D Grille(ApartmentOwnedAssets owned)
        {
            const int size = 64;
            Texture2D tex = NewTexture(owned, "ArcadeGrille", size, size, TextureWrapMode.Repeat);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float gx = Mathf.Repeat((x + 0.5f) / size * 6f, 1f) - 0.5f, gy = Mathf.Repeat((y + 0.5f) / size * 6f + (Mathf.Floor((x + 0.5f) / size * 6f) % 2f) * 0.5f, 1f) - 0.5f;
                    float value = gx * gx + gy * gy < 0.06f ? 0.25f : 1f;
                    pixels[y * size + x] = C(new Color(value, value, value));
                }
            }
            return Finish(tex, pixels);
        }
    }
}
