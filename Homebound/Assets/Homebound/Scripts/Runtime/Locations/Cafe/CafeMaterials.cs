using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 咖啡廳的材質，集中在這裡管理。材質和大部分貼圖用公寓地點的工具產生（<see cref="ApartmentMaterials"/>：木紋、木地板、布紋、髮絲紋、調色盤），
    /// 咖啡廳專用的貼圖（菜單板、掛畫、自動販賣機的燈箱）在這個檔案裡用程式畫：全部是線條和色塊，沒有任何文字、標誌、人像。
    /// 建出來的材質、貼圖都登記到 <see cref="ApartmentOwnedAssets"/>，地點刪掉時一起釋放。
    /// 貼圖大多是灰階的細節，顏色由材質的底色決定，之後想換配色只改底色就好。
    /// </summary>
    public sealed class CafeMaterials
    {
        // 外殼
        public Material Floor, Plaster, Wainscot, Ceiling, Beam, Baseboard, DoorWood, DoorMat;
        // 門窗
        public Material Sash, Glass, Brass;
        // 桌椅、卡座
        public Material TableTop, Iron, ChairWood, ChairSeat, Leather, BoothWood;
        // 吧台
        public Material CounterWood, CounterTop, Stainless, Chrome, Black, Dark, Ceramic, Copper, ShowcaseGlass, ShowcaseGlow, HopperGlass, Tile;
        // 小東西
        public Material Palette, Leaf, Soil, Pot, MenuBoard, Picture, PictureFrame, Paper, Curtain;
        // 客人桌上的東西（第八批）：調色盤（飲料、甜點、書、手機；吧台上的點單也用）、冰飲的玻璃杯和冰塊、筆電亮著的螢幕
        public Material TablePalette, IcedGlass, TableScreen;
        // 燈
        public Material LampShade, LampGlow, Downlight, CeilingLamp, Sconce;
        // 窗外
        public Material Asphalt, Sidewalk, Curb, RoadLine, Facade, HouseWall, HouseRoof, WindowWarm, WindowCool, Shutter, StreetLamp, Pole, VendingBody, VendingGlow;

        /// <summary>暖色的電球色（約 2800 K）：吊燈、壁燈的發光材質和即時光源都用這個顏色。</summary>
        public static readonly Color WarmLight = new Color(1f, 0.80f, 0.56f);

        public static CafeMaterials Create(ApartmentOwnedAssets owned, System.Random random)
        {
            Texture2D planks = ApartmentMaterials.FloorPlanks(owned, random);
            Texture2D plaster = ApartmentMaterials.Wallpaper(owned, random);
            Texture2D walnut = ApartmentMaterials.WoodGrain(owned, "CafeWalnut", random, 256, 256, 6, 0.65f);
            Texture2D panel = ApartmentMaterials.WoodGrain(owned, "CafePanel", random, 256, 512, 9, 0.5f, 0.02f);
            Texture2D fabric = ApartmentMaterials.Fabric(owned, random);
            Texture2D hairline = ApartmentMaterials.Hairline(owned, random);
            Texture2D speckle = ApartmentMaterials.Speckle(owned, random);
            Texture2D tiles = ApartmentMaterials.Tiles(owned, random);
            Texture2D palette = ApartmentMaterials.PaletteTexture(owned);
            (Texture2D facadeAlbedo, Texture2D facadeLights) = ApartmentMaterials.Facade(owned, random, FacadeCells);
            // UV 以公尺計算：tiling = 每公尺幾張貼圖
            var woodTiling = new Vector2(2f, 2f);
            var panelTiling = new Vector2(1f / 0.4f, 1f / 0.9f);
            var leatherTiling = new Vector2(1f / 0.10f, 1f / 0.10f);
            var hairlineTiling = new Vector2(1f / 0.3f, 1f / 0.3f);

            var m = new CafeMaterials
            {
                Floor = ApartmentMaterials.Lit(owned, "CafeFloor", new Color(0.50f, 0.35f, 0.24f), 0.45f, 0f, planks, new Vector2(1f / 0.6f, 1f / 1.8f)),
                Plaster = ApartmentMaterials.Lit(owned, "CafePlaster", new Color(0.86f, 0.79f, 0.67f), 0.10f, 0f, plaster, new Vector2(2f, 2f)),
                Wainscot = ApartmentMaterials.Lit(owned, "CafeWainscot", new Color(0.46f, 0.31f, 0.21f), 0.38f, 0f, panel, panelTiling),
                Ceiling = ApartmentMaterials.Lit(owned, "CafeCeiling", new Color(0.84f, 0.79f, 0.70f), 0.06f, 0f, plaster, new Vector2(2f, 2f)),
                Beam = ApartmentMaterials.Lit(owned, "CafeBeam", new Color(0.26f, 0.17f, 0.11f), 0.35f, 0f, walnut, woodTiling),
                Baseboard = ApartmentMaterials.Lit(owned, "CafeBaseboard", new Color(0.24f, 0.16f, 0.11f), 0.4f),
                DoorWood = ApartmentMaterials.Lit(owned, "CafeDoorWood", new Color(0.40f, 0.26f, 0.17f), 0.42f, 0f, panel, panelTiling),
                DoorMat = ApartmentMaterials.Lit(owned, "CafeDoorMat", new Color(0.16f, 0.14f, 0.12f), 0.05f, 0f, fabric, leatherTiling),

                Sash = ApartmentMaterials.Lit(owned, "CafeSash", new Color(0.075f, 0.07f, 0.065f), 0.45f, 0.6f),
                // 窗玻璃不反射環境、也不反射燈的亮點：晚上室內的燈在玻璃上的亮點會擋住窗外（同公寓的落地窗）
                Glass = ApartmentMaterials.Glass(owned, "CafeWindowGlass", new Color(0.04f, 0.05f, 0.06f, 0.10f), 0.95f, reflectEnvironment: false, lightHighlights: false),
                Brass = ApartmentMaterials.NoLightHighlights(ApartmentMaterials.Lit(owned, "CafeBrass", new Color(0.78f, 0.58f, 0.30f), 0.62f, 1f)),

                TableTop = ApartmentMaterials.Lit(owned, "CafeTableTop", new Color(0.54f, 0.39f, 0.27f), 0.45f, 0f, walnut, woodTiling),
                Iron = ApartmentMaterials.Lit(owned, "CafeIron", new Color(0.07f, 0.07f, 0.075f), 0.4f, 0.6f),
                ChairWood = ApartmentMaterials.Lit(owned, "CafeChairWood", new Color(0.33f, 0.21f, 0.14f), 0.45f, 0f, walnut, woodTiling),
                ChairSeat = ApartmentMaterials.Lit(owned, "CafeChairSeat", new Color(0.30f, 0.19f, 0.13f), 0.32f, 0f, fabric, leatherTiling),
                Leather = ApartmentMaterials.Lit(owned, "CafeLeather", new Color(0.17f, 0.27f, 0.22f), 0.36f, 0f, fabric, leatherTiling),
                BoothWood = ApartmentMaterials.Lit(owned, "CafeBoothWood", new Color(0.36f, 0.24f, 0.16f), 0.4f, 0f, panel, panelTiling),

                CounterWood = ApartmentMaterials.Lit(owned, "CafeCounterWood", new Color(0.40f, 0.27f, 0.18f), 0.4f, 0f, panel, panelTiling),
                CounterTop = ApartmentMaterials.Lit(owned, "CafeCounterTop", new Color(0.20f, 0.19f, 0.18f), 0.62f, 0f, speckle, new Vector2(3f, 3f)),
                Stainless = ApartmentMaterials.NoLightHighlights(ApartmentMaterials.Lit(owned, "CafeStainless", new Color(0.74f, 0.74f, 0.74f), 0.58f, 1f, hairline, hairlineTiling)),
                Chrome = ApartmentMaterials.NoLightHighlights(ApartmentMaterials.Lit(owned, "CafeChrome", new Color(0.82f, 0.82f, 0.83f), 0.82f, 1f)),
                Black = ApartmentMaterials.Lit(owned, "CafeBlack", new Color(0.05f, 0.05f, 0.055f), 0.5f),
                Dark = ApartmentMaterials.Lit(owned, "CafeDark", new Color(0.06f, 0.055f, 0.05f), 0.25f),
                Ceramic = ApartmentMaterials.Lit(owned, "CafeCeramic", new Color(0.90f, 0.88f, 0.84f), 0.6f),
                Copper = ApartmentMaterials.NoLightHighlights(ApartmentMaterials.Lit(owned, "CafeCopper", new Color(0.72f, 0.42f, 0.28f), 0.6f, 1f)),
                ShowcaseGlass = ApartmentMaterials.Glass(owned, "CafeShowcaseGlass", new Color(0.05f, 0.06f, 0.06f, 0.08f), 0.95f, reflectEnvironment: false, lightHighlights: false),
                ShowcaseGlow = ApartmentMaterials.Emissive(owned, "CafeShowcaseGlow", new Color(1f, 0.93f, 0.80f), 1.7f),
                HopperGlass = ApartmentMaterials.Translucent(owned, "CafeHopper", new Color(0.30f, 0.20f, 0.13f, 0.72f), 0.8f),
                Tile = ApartmentMaterials.Lit(owned, "CafeTile", new Color(0.80f, 0.77f, 0.70f), 0.55f, 0f, tiles, new Vector2(1f / 0.2f, 1f / 0.2f)),

                Palette = ApartmentMaterials.Lit(owned, "CafePalette", Color.white, 0.3f, 0f, palette),
                Leaf = ApartmentMaterials.DoubleSided(ApartmentMaterials.Lit(owned, "CafeLeaf", new Color(0.15f, 0.30f, 0.14f), 0.4f)),
                Soil = ApartmentMaterials.Lit(owned, "CafeSoil", new Color(0.12f, 0.09f, 0.07f), 0.1f),
                Pot = ApartmentMaterials.Lit(owned, "CafePot", new Color(0.56f, 0.33f, 0.24f), 0.25f),
                MenuBoard = ApartmentMaterials.Lit(owned, "CafeMenuBoard", Color.white, 0.12f, 0f, MenuBoardTexture(owned, random)),
                Picture = ApartmentMaterials.Lit(owned, "CafePicture", Color.white, 0.15f, 0f, PictureTexture(owned)),
                PictureFrame = ApartmentMaterials.Lit(owned, "CafePictureFrame", new Color(0.16f, 0.11f, 0.08f), 0.4f),
                Paper = ApartmentMaterials.Lit(owned, "CafePaper", new Color(0.82f, 0.78f, 0.68f), 0.15f),
                Curtain = ApartmentMaterials.DoubleSided(ApartmentMaterials.Lit(owned, "CafeCurtain", new Color(0.78f, 0.71f, 0.58f), 0.08f, 0f, fabric, leatherTiling)),

                LampShade = ApartmentMaterials.Lit(owned, "CafeLampShade", new Color(0.10f, 0.11f, 0.10f), 0.5f, 0.4f),
                // 吊燈燈罩裡的燈面：坐在桌邊抬頭就看得到，亮度不能高到過曝成一塊白
                LampGlow = ApartmentMaterials.Emissive(owned, "CafeLampGlow", new Color(1f, 0.78f, 0.50f), 1.5f),
                Downlight = ApartmentMaterials.Emissive(owned, "CafeDownlight", new Color(1f, 0.86f, 0.66f), 2.0f),
                // 兩盞吸頂燈的燈面很大：亮度低一點，不然整片過曝
                CeilingLamp = ApartmentMaterials.Emissive(owned, "CafeCeilingLamp", new Color(1f, 0.80f, 0.56f), 1.15f),
                // 壁燈的燈罩是乳白玻璃：亮度低一點，才看得出暖色（太亮會過曝成一塊白）
                Sconce = ApartmentMaterials.Emissive(owned, "CafeSconce", new Color(1f, 0.74f, 0.46f), 0.95f),

                // 窗外：底色都很暗（室內的環境光是全域的，也會照到這裡）
                Asphalt = ApartmentMaterials.Lit(owned, "CafeAsphalt", new Color(0.085f, 0.085f, 0.09f), 0.3f, 0f, speckle, new Vector2(1.5f, 1.5f)),
                Sidewalk = ApartmentMaterials.Lit(owned, "CafeSidewalk", new Color(0.23f, 0.225f, 0.215f), 0.15f, 0f, tiles, new Vector2(1f / 0.6f, 1f / 0.6f)),
                Curb = ApartmentMaterials.Lit(owned, "CafeCurb", new Color(0.28f, 0.28f, 0.27f), 0.15f),
                RoadLine = ApartmentMaterials.Lit(owned, "CafeRoadLine", new Color(0.52f, 0.52f, 0.50f), 0.2f),
                HouseWall = ApartmentMaterials.Lit(owned, "CafeHouseWall", new Color(0.21f, 0.20f, 0.185f), 0.1f, 0f, plaster, new Vector2(1f, 1f)),
                HouseRoof = ApartmentMaterials.Lit(owned, "CafeHouseRoof", new Color(0.035f, 0.035f, 0.04f), 0.2f),
                WindowWarm = ApartmentMaterials.Emissive(owned, "CafeStreetWindowWarm", new Color(1f, 0.72f, 0.44f), 0.70f, baseColor: Color.black),
                WindowCool = ApartmentMaterials.Emissive(owned, "CafeStreetWindowCool", new Color(0.66f, 0.78f, 1f), 0.36f, baseColor: Color.black),
                Shutter = ApartmentMaterials.Lit(owned, "CafeShutter", new Color(0.17f, 0.17f, 0.17f), 0.3f, 0.3f, hairline, new Vector2(1f / 0.3f, 1f / 0.12f)),
                StreetLamp = ApartmentMaterials.Emissive(owned, "CafeStreetLamp", new Color(0.86f, 0.93f, 1f), 3.0f, baseColor: Color.black),
                Pole = ApartmentMaterials.Lit(owned, "CafePole", new Color(0.10f, 0.10f, 0.10f), 0.2f),
                VendingBody = ApartmentMaterials.Lit(owned, "CafeVendingBody", new Color(0.30f, 0.31f, 0.32f), 0.4f),
            };
            m.Facade = ApartmentMaterials.Lit(owned, "CafeFacade", new Color(0.06f, 0.06f, 0.066f), 0.25f, 0f, facadeAlbedo, Vector2.one);
            m.Facade.EnableKeyword("_EMISSION");
            m.Facade.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.Facade.SetTexture("_EmissionMap", facadeLights);
            m.Facade.SetColor("_EmissionColor", Color.white * 1.0f);
            m.VendingGlow = ApartmentMaterials.Emissive(owned, "CafeVendingGlow", new Color(0.92f, 0.96f, 1f), 1.5f, VendingTexture(owned, random));
            // 客人桌上的東西：調色盤稍微有一點光澤（液面、瓷器的反光由白瓷的材質負責）；玻璃杯半透明；筆電的螢幕是很淡的冷白光（沒有任何畫面）
            m.TablePalette = ApartmentMaterials.Lit(owned, "CafeTablePalette", Color.white, 0.42f, 0f, CafeTablePalette.Texture(owned));
            m.IcedGlass = ApartmentMaterials.Translucent(owned, "CafeIcedGlass", new Color(0.84f, 0.90f, 0.93f, 0.28f), 0.92f);
            m.TableScreen = ApartmentMaterials.Emissive(owned, "CafeTableScreen", new Color(0.78f, 0.86f, 1f), 0.55f);
            return m;
        }

        /// <summary>窗外大樓立面的貼圖一邊有幾格（一格 = 3 公尺寬、一層樓高，同 ApartmentNightView）。</summary>
        public const int FacadeCells = 8;
        public const float FacadeCellSize = 3f;

        // ---- 咖啡廳專用的貼圖（線條和色塊，沒有文字） ----

        static Texture2D NewTexture(ApartmentOwnedAssets owned, string name, int width, int height)
        {
            return owned.Add(new Texture2D(width, height, TextureFormat.RGBA32, true)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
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

        /// <summary>
        /// 菜單板（黑板，寬 2：高 1）：三欄，每欄上面一條比較粗的橫線當標題，下面幾列「小方塊＋一條橫線＋右邊一小段」。
        /// 橫線的長度隨機，像一行一行的品項，但不是任何文字或數字。
        /// </summary>
        public static Texture2D MenuBoardTexture(ApartmentOwnedAssets owned, System.Random random)
        {
            const int width = 512;
            const int height = 256;
            Texture2D tex = NewTexture(owned, "CafeMenuBoard", width, height);
            var pixels = new Color32[width * height];
            var noise = new ApartmentMaterials.TileNoise(24, 12, random);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float n = noise.Sample((float)x / width, (float)y / height);
                    byte g = (byte)(30 + n * 10f);
                    pixels[y * width + x] = new Color32(g, (byte)(g + 3), (byte)(g + 2), 255);
                }
            }
            var chalk = new Color32(226, 222, 208, 255);
            var ochre = new Color32(214, 170, 96, 255);
            var sage = new Color32(150, 178, 140, 255);
            Color32[] accents = { ochre, sage, chalk };
            const int columns = 3;
            int columnWidth = width / columns;
            for (int c = 0; c < columns; c++)
            {
                int left = c * columnWidth + 26;
                int right = (c + 1) * columnWidth - 26;
                // 標題：一條粗線和底下的細線
                int titleLength = 60 + random.Next(0, 40);
                FillRect(pixels, width, height, left, height - 44, left + titleLength, height - 36, accents[c]);
                FillRect(pixels, width, height, left, height - 52, right, height - 51, chalk);
                int row = height - 76;
                while (row > 34)
                {
                    FillRect(pixels, width, height, left, row, left + 7, row + 7, accents[(c + 1) % accents.Length]);
                    int length = 36 + random.Next(0, right - left - 90);
                    FillRect(pixels, width, height, left + 14, row + 2, left + 14 + length, row + 5, chalk);
                    FillRect(pixels, width, height, right - 20, row + 2, right, row + 5, chalk);
                    row -= 22 + (random.NextDouble() < 0.2 ? 10 : 0);
                }
            }
            // 外框的細線
            FillRect(pixels, width, height, 8, 8, width - 8, 10, chalk);
            FillRect(pixels, width, height, 8, height - 10, width - 8, height - 8, chalk);
            FillRect(pixels, width, height, 8, 8, 10, height - 8, chalk);
            FillRect(pixels, width, height, width - 10, 8, width - 8, height - 8, chalk);
            return Finish(tex, pixels);
        }

        /// <summary>
        /// 兩張抽象的掛畫（左右各半，各自是直的 2：3）：左邊是疊起來的圓和拱形，右邊是幾條橫帶和一個圓。沒有文字、沒有人物。
        /// </summary>
        public static Texture2D PictureTexture(ApartmentOwnedAssets owned)
        {
            const int half = 128;
            const int width = half * 2;
            const int height = 192;
            Texture2D tex = NewTexture(owned, "CafePicture", width, height);
            var pixels = new Color32[width * height];
            var paper = new Color32(232, 222, 202, 255);
            var rust = new Color32(186, 96, 58, 255);
            var ochre = new Color32(214, 164, 86, 255);
            var forest = new Color32(54, 86, 70, 255);
            var ink = new Color32(48, 42, 38, 255);
            var blush = new Color32(222, 178, 150, 255);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool leftHalf = x < half;
                    float u = ((leftHalf ? x : x - half) + 0.5f) / half;
                    float v = (y + 0.5f) / height;
                    float aspect = (float)height / half;
                    Color32 c = paper;
                    if (leftHalf)
                    {
                        // 拱形（下半是長方形、上半是半圓）、後面一個大圓、前面一個小圓
                        float dx = u - 0.60f, dy = (v - 0.62f) * aspect;
                        if (dx * dx + dy * dy < 0.26f * 0.26f) c = ochre;
                        float ax = u - 0.40f, ay = (v - 0.50f) * aspect;
                        bool arch = (Mathf.Abs(ax) < 0.20f && v > 0.14f && v <= 0.50f) || (ax * ax + ay * ay < 0.20f * 0.20f && v > 0.50f);
                        if (arch) c = rust;
                        float sx = u - 0.66f, sy = (v - 0.26f) * aspect;
                        if (sx * sx + sy * sy < 0.11f * 0.11f) c = forest;
                        if (Mathf.Abs(v - 0.14f) < 0.006f && u > 0.12f && u < 0.88f) c = ink;
                    }
                    else
                    {
                        if (v < 0.24f) c = forest;
                        else if (v < 0.36f) c = blush;
                        else if (v < 0.42f) c = rust;
                        float dx = u - 0.50f, dy = (v - 0.66f) * aspect;
                        if (dx * dx + dy * dy < 0.19f * 0.19f) c = ochre;
                        if (Mathf.Abs(v - 0.42f) < 0.005f) c = ink;
                    }
                    pixels[y * width + x] = c;
                }
            }
            return Finish(tex, pixels);
        }

        /// <summary>左邊那張掛畫、右邊那張掛畫在貼圖上的範圍。</summary>
        public static Rect PictureUv(int index)
        {
            return index == 0 ? new Rect(0.005f, 0f, 0.49f, 1f) : new Rect(0.505f, 0f, 0.49f, 1f);
        }

        /// <summary>
        /// 窗外自動販賣機的燈箱（發光）：白底上三排小色塊（代表樣品），沒有品牌、沒有文字（同月台和街道的販賣機）。
        /// </summary>
        public static Texture2D VendingTexture(ApartmentOwnedAssets owned, System.Random random)
        {
            const int width = 96;
            const int height = 128;
            Texture2D tex = NewTexture(owned, "CafeVending", width, height);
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
    }
}
