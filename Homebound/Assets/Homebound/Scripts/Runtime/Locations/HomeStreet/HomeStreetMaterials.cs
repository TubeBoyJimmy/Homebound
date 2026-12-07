using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 街道用的材質。每種材質整個地點共用一份；貼圖全部用程式產生（柏油、水泥磚、外牆板、屋瓦、窗戶、
    /// 自動販賣機的樣品、店內的商品），不需要下載素材，也沒有授權問題。
    /// 貼圖的 tiling 設成「一張貼圖的實際大小（公尺）」的倒數，配合 <see cref="HomeStreetMeshBuilder"/> 以公尺計算的 UV；
    /// 窗戶、招牌這類一張貼圖對一個面的材質 tiling 是 1。
    /// 配色是虛構的：便利商店、自動販賣機、車子都不模仿真實的品牌（沒有店名、沒有標誌，招牌只有抽象圖示）。
    /// 注意：和車廂一樣，材質在執行時才建立，M7 打包前要改成材質資產或加上 shader variant collection（DESIGN.md §6 U14）。
    /// </summary>
    public sealed class HomeStreetMaterials
    {
        // 路面
        public Material Asphalt;
        public Material AsphaltPatch;
        public Material LotAsphalt;
        public Material Paint;
        public Material HydrantPaint;
        public Material Concrete;
        public Material DitchLid;
        public Material DitchShadow;
        public Material Grate;
        public Material Manhole;
        public Material Gravel;

        // 圍牆、圍籬、植物
        public Material BlockGray;
        public Material BlockTan;
        public Material WallCap;
        public Material Hedge;
        public Material Foliage;
        public Material Trunk;
        public Material AluminumDark;
        public Material AluminumSilver;

        // 住宅
        public Material[] Sidings;
        public Material[] Stuccos;
        public Material[] Roofs;
        public Material Foundation;
        public Material TrimDark;
        public Material TrimLight;
        public Material DoorWood;
        public Material DoorGray;
        public Material Windows;
        public Material PorchLight;
        public Material Shutter;
        public Material Awning;
        public Material AcUnit;
        public Material Dark;

        // 公寓大樓
        /// <summary>外牆的磁磚（二丁掛：一塊約 24 × 12 公分，上下錯開半塊）。</summary>
        public Material ApartmentTile;
        /// <summary>1 樓外牆、門廳地板的深色石材（一塊 60 × 30 公分）。</summary>
        public Material ApartmentBase;
        /// <summary>樓板邊緣、陽台、走廊的扶手牆、女兒牆、遮雨棚（塗裝的混凝土）。</summary>
        public Material ApartmentPaint;
        /// <summary>1 樓門廳的牆和天花板：亮著燈的室內，用發光材質表現（不加即時燈）。</summary>
        public Material LobbyWall;
        public Material SteelDark;
        public Material ApartmentDoor;
        public Material CorridorLight;
        public Material ShelterRoof;

        // 便利商店
        public Material StoreWall;
        public Material StoreTrim;
        public Material StoreGlass;
        public Material StoreFloor;
        public Material StoreInterior;
        public Material StoreCeilingLight;
        public Material Shelf;
        public Material Products;
        public Material FridgeGlow;
        public Material SignBand;
        public Material SignIcon;
        public Material Stainless;
        public Material Mat;

        // 自動販賣機
        public Material[] VendingBodies;
        public Material VendingDisplay;
        public Material VendingHeader;
        public Material VendingPanel;
        public Material VendingButtons;

        // 電線桿、路燈、反射鏡
        public Material PoleConcrete;
        public Material MetalDark;
        public Material Insulator;
        public Material Transformer;
        public Material Wire;
        public Material LampHousing;
        public Material LampEmitter;
        public Material MirrorOrange;
        public Material Mirror;
        public Material NoParkingSign;
        public Material CageGreen;

        // 自行車、車子（車漆、燈殼、車牌用調色盤：不同顏色的車合併成同一個網格）
        public Material[] BikeFrames;
        public Material Rubber;
        public Material Chrome;
        public HomeStreetPalette CarSolid;
        public HomeStreetPalette CarMetallic;
        public HomeStreetPalette CarLens;
        public Material CarGlass;
        public Material CarTrim;
        public Material ContactShadow;

        // 街道小物（錶、信箱、名牌、車牌、標誌……用調色盤）、路側帶的綠色鋪面、大谷石的牆、庭園燈
        public HomeStreetPalette Props;
        public Material GreenPaint;
        public Material OyaStone;
        public Material GardenLight;

        // 遠景
        public Material FarFacade;

        /// <summary>不投影的材質（發光的窗戶、招牌、路面標線、電線這類薄的或會發光的東西）。</summary>
        public readonly HashSet<Material> NoShadow = new HashSet<Material>();

        /// <summary>這次建出來的貼圖和材質（地點刪掉時一起刪，見 <see cref="HomeStreetLocation"/>）。</summary>
        readonly List<Object> _generated;

        HomeStreetMaterials(List<Object> generated)
        {
            _generated = generated;
        }

        public bool CastsShadows(Material m) => !NoShadow.Contains(m);

        public static HomeStreetMaterials Create(int seed, List<Object> generated)
        {
            var random = new System.Random(seed);
            var m = new HomeStreetMaterials(generated);

            Texture2D asphalt = m.Track(AsphaltTexture(seed));
            Texture2D concrete = m.Track(ConcreteTexture(seed + 1));
            Texture2D block = m.Track(BlockTexture(seed + 2));
            Texture2D siding = m.Track(SidingTexture(seed + 3));
            Texture2D stucco = m.Track(StuccoTexture(seed + 4));
            Texture2D roof = m.Track(RoofTexture(seed + 5));
            Texture2D hedge = m.Track(LeafTexture(seed + 6));
            Texture2D gravel = m.Track(GravelTexture(seed + 7));
            Texture2D paint = m.Track(PaintTexture(seed + 8));
            Texture2D panel = m.Track(PanelTexture());
            Texture2D tiles = m.Track(FloorTileTexture());
            Texture2D shutter = m.Track(ShutterTexture());
            Texture2D grate = m.Track(GrateTexture());
            Texture2D manhole = m.Track(ManholeTexture());
            Texture2D products = m.Track(ProductTexture(seed + 9));
            Texture2D icon = m.Track(SignIconTexture());
            Texture2D noParking = m.Track(NoParkingTexture());
            HomeStreetAtlas.CreateWindows(seed + 10, out Texture2D windowAlbedo, out Texture2D windowLight);
            m.Track(windowAlbedo);
            m.Track(windowLight);
            HomeStreetAtlas.CreateVendingDisplay(seed + 11, out Texture2D displayAlbedo, out Texture2D displayLight);
            m.Track(displayAlbedo);
            m.Track(displayLight);
            HomeStreetAtlas.CreateFarFacade(seed + 12, out Texture2D farAlbedo, out Texture2D farLight);
            m.Track(farAlbedo);
            m.Track(farLight);

            // ---- 路面 ----
            m.Asphalt = m.Lit("Asphalt", new Color(0.215f, 0.215f, 0.225f), 0.3f, 0f, asphalt, 4f);
            m.AsphaltPatch = m.Lit("AsphaltPatch", new Color(0.15f, 0.15f, 0.16f), 0.28f, 0f, asphalt, 4f);
            m.LotAsphalt = m.Lit("LotAsphalt", new Color(0.17f, 0.17f, 0.18f), 0.24f, 0f, asphalt, 3.5f);
            m.Paint = m.Lit("Paint", new Color(0.78f, 0.78f, 0.76f), 0.35f, 0f, paint, 1f);
            m.HydrantPaint = m.Lit("HydrantPaint", new Color(0.82f, 0.66f, 0.12f), 0.35f, 0f, paint, 1f);
            m.Concrete = m.Lit("Concrete", new Color(0.50f, 0.50f, 0.48f), 0.2f, 0f, concrete, 2f);
            m.DitchLid = m.Lit("DitchLid", new Color(0.42f, 0.42f, 0.40f), 0.2f, 0f, concrete, 2f);
            m.DitchShadow = m.Lit("DitchShadow", new Color(0.02f, 0.02f, 0.02f), 0.1f);
            m.Grate = m.Lit("Grate", new Color(0.30f, 0.30f, 0.31f), 0.45f, 0.6f, grate, 0.3f);
            m.Manhole = m.Lit("Manhole", new Color(0.28f, 0.27f, 0.26f), 0.4f, 0.5f, manhole, 1f);
            m.Gravel = m.Lit("Gravel", new Color(0.42f, 0.41f, 0.39f), 0.1f, 0f, gravel, 1f);

            // ---- 圍牆、植物 ----
            m.BlockGray = m.Lit("BlockGray", new Color(0.58f, 0.58f, 0.56f), 0.12f, 0f, block, 1.6f);
            m.BlockTan = m.Lit("BlockTan", new Color(0.66f, 0.60f, 0.50f), 0.12f, 0f, block, 1.6f);
            m.WallCap = m.Lit("WallCap", new Color(0.55f, 0.55f, 0.53f), 0.25f, 0f, concrete, 2f);
            m.Hedge = m.Lit("Hedge", new Color(0.20f, 0.31f, 0.16f), 0.12f, 0f, hedge, 1f);
            m.Foliage = m.Lit("Foliage", new Color(0.19f, 0.30f, 0.15f), 0.12f, 0f, hedge, 1.0f);
            m.Trunk = m.Lit("Trunk", new Color(0.22f, 0.17f, 0.12f), 0.1f);
            m.AluminumDark = m.Lit("AluminumDark", new Color(0.16f, 0.13f, 0.11f), 0.55f, 0.6f);
            m.AluminumSilver = m.Lit("AluminumSilver", new Color(0.70f, 0.71f, 0.72f), 0.6f, 0.8f);

            // ---- 住宅：外牆板（窯業系サイディング）、塗牆、屋頂 ----
            Color[] sidingColors =
            {
                new Color(0.84f, 0.80f, 0.70f), // 米色
                new Color(0.74f, 0.75f, 0.76f), // 淺灰
                new Color(0.88f, 0.86f, 0.82f), // 白
                new Color(0.60f, 0.50f, 0.40f), // 淺棕
                new Color(0.38f, 0.40f, 0.43f), // 深灰
                new Color(0.70f, 0.72f, 0.64f), // 灰綠
            };
            m.Sidings = new Material[sidingColors.Length];
            for (int i = 0; i < sidingColors.Length; i++) m.Sidings[i] = m.Lit("Siding" + i, sidingColors[i], 0.18f, 0f, siding, 1.82f);
            Color[] stuccoColors = { new Color(0.86f, 0.83f, 0.76f), new Color(0.78f, 0.72f, 0.62f), new Color(0.90f, 0.90f, 0.88f) };
            m.Stuccos = new Material[stuccoColors.Length];
            for (int i = 0; i < stuccoColors.Length; i++) m.Stuccos[i] = m.Lit("Stucco" + i, stuccoColors[i], 0.08f, 0f, stucco, 2f);
            Color[] roofColors =
            {
                new Color(0.17f, 0.17f, 0.18f), // 黑灰（日式瓦、金屬屋頂）
                new Color(0.20f, 0.22f, 0.26f), // 藍灰（彩色石板瓦）
                new Color(0.27f, 0.20f, 0.15f), // 棕
                new Color(0.32f, 0.32f, 0.31f), // 灰
            };
            m.Roofs = new Material[roofColors.Length];
            for (int i = 0; i < roofColors.Length; i++) m.Roofs[i] = m.Lit("Roof" + i, roofColors[i], 0.3f, 0.1f, roof, 1.2f);
            m.Foundation = m.Lit("Foundation", new Color(0.46f, 0.46f, 0.45f), 0.15f, 0f, concrete, 2f);
            m.TrimDark = m.Lit("TrimDark", new Color(0.13f, 0.12f, 0.11f), 0.4f, 0.2f);
            m.TrimLight = m.Lit("TrimLight", new Color(0.80f, 0.80f, 0.78f), 0.35f);
            m.DoorWood = m.Lit("DoorWood", new Color(0.30f, 0.21f, 0.14f), 0.35f);
            m.DoorGray = m.Lit("DoorGray", new Color(0.32f, 0.33f, 0.34f), 0.45f, 0.4f);
            m.Windows = m.EmissiveMap("Windows", windowAlbedo, windowLight, 1.25f, 0.85f);
            m.PorchLight = m.Emissive("PorchLight", new Color(1f, 0.80f, 0.55f), 1.4f);
            m.Shutter = m.Lit("Shutter", new Color(0.62f, 0.63f, 0.64f), 0.45f, 0.5f, shutter, 0.5f);
            m.Awning = m.Lit("Awning", new Color(0.24f, 0.28f, 0.33f), 0.15f);
            m.AcUnit = m.Lit("AcUnit", new Color(0.80f, 0.80f, 0.77f), 0.3f);
            m.Dark = m.Lit("Dark", new Color(0.025f, 0.025f, 0.028f), 0.2f);

            // ---- 公寓大樓 ----
            // 磁磚借用水泥磚牆的貼圖：一張 4 塊 × 8 層，縮到 0.96 公尺見方，一塊就是 24 × 12 公分（二丁掛的大小，含灰縫；推估）
            // 顏色接近他家陽台看到的外牆（HisRoomLocation 的 ExteriorWall）
            m.ApartmentTile = m.Lit("ApartmentTile", new Color(0.66f, 0.61f, 0.54f), 0.28f, 0f, block, 0.96f);
            m.ApartmentBase = m.Lit("ApartmentBase", new Color(0.27f, 0.27f, 0.28f), 0.55f, 0f, block, 2.4f);
            m.ApartmentPaint = m.Lit("ApartmentPaint", new Color(0.78f, 0.76f, 0.72f), 0.2f, 0f, concrete, 2f);
            m.LobbyWall = m.EmissiveMap("LobbyWall", stucco, stucco, 0.5f, 0.1f, 2f, new Color(0.92f, 0.88f, 0.80f));
            m.LobbyWall.SetColor("_EmissionColor", new Color(1f, 0.88f, 0.72f) * 0.5f);
            m.SteelDark = m.Lit("SteelDark", new Color(0.18f, 0.16f, 0.15f), 0.4f, 0.5f);
            m.ApartmentDoor = m.Lit("ApartmentDoor", new Color(0.33f, 0.37f, 0.42f), 0.45f, 0.4f);
            m.CorridorLight = m.Emissive("CorridorLight", new Color(1f, 0.86f, 0.66f), 2.4f);
            m.ShelterRoof = m.Transparent("ShelterRoof", new Color(0.75f, 0.80f, 0.82f, 0.45f), 0.7f);

            // ---- 便利商店 ----
            m.StoreWall = m.Lit("StoreWall", new Color(0.72f, 0.71f, 0.68f), 0.2f, 0f, panel, 1.2f);
            m.StoreTrim = m.Lit("StoreTrim", new Color(0.12f, 0.12f, 0.13f), 0.45f, 0.4f);
            m.StoreGlass = m.Transparent("StoreGlass", new Color(0.60f, 0.70f, 0.72f, 0.10f), 0.95f);
            m.StoreFloor = m.Lit("StoreFloor", new Color(0.80f, 0.80f, 0.78f), 0.55f, 0f, tiles, 0.6f);
            m.StoreInterior = m.Lit("StoreInterior", new Color(0.86f, 0.86f, 0.85f), 0.3f);
            m.StoreCeilingLight = m.Emissive("StoreCeilingLight", new Color(0.97f, 0.99f, 1f), 3.2f);
            m.Shelf = m.Lit("Shelf", new Color(0.74f, 0.75f, 0.76f), 0.4f, 0.3f);
            m.Products = m.Lit("Products", Color.white, 0.35f, 0f, products, 1f);
            m.FridgeGlow = m.EmissiveMap("FridgeGlow", products, products, 0.9f, 0.6f, 1f);
            // 招牌帶：偏暖的白色燈箱（避開真實連鎖店的條紋與配色），左端一個抽象圖示
            m.SignBand = m.Emissive("SignBand", new Color(1f, 0.96f, 0.88f), 1.02f);
            m.SignIcon = m.EmissiveMap("SignIcon", icon, icon, 1.0f, 0.3f);
            m.Stainless = m.Lit("Stainless", new Color(0.72f, 0.73f, 0.74f), 0.65f, 0.9f);
            m.Mat = m.Lit("Mat", new Color(0.10f, 0.10f, 0.11f), 0.05f);

            // ---- 自動販賣機：白、銀、炭灰（不用任何飲料品牌的代表色） ----
            m.VendingBodies = new[]
            {
                m.Lit("VendingWhite", new Color(0.86f, 0.86f, 0.85f), 0.5f, 0.1f),
                m.Lit("VendingSilver", new Color(0.62f, 0.63f, 0.65f), 0.55f, 0.6f),
                m.Lit("VendingCharcoal", new Color(0.13f, 0.13f, 0.14f), 0.5f, 0.2f),
            };
            m.VendingDisplay = m.EmissiveMap("VendingDisplay", displayAlbedo, displayLight, 1.0f, 0.8f);
            m.VendingHeader = m.Emissive("VendingHeader", new Color(0.92f, 0.95f, 1f), 1.1f);
            m.VendingPanel = m.Lit("VendingPanel", new Color(0.07f, 0.07f, 0.08f), 0.5f);
            m.VendingButtons = m.Lit("VendingButtons", new Color(0.82f, 0.84f, 0.86f), 0.5f);

            // ---- 電線桿、路燈、反射鏡 ----
            m.PoleConcrete = m.Lit("PoleConcrete", new Color(0.52f, 0.52f, 0.50f), 0.2f, 0f, concrete, 2f);
            m.MetalDark = m.Lit("MetalDark", new Color(0.22f, 0.23f, 0.24f), 0.45f, 0.5f);
            m.Insulator = m.Lit("Insulator", new Color(0.82f, 0.80f, 0.76f), 0.7f);
            m.Transformer = m.Lit("Transformer", new Color(0.50f, 0.52f, 0.54f), 0.4f, 0.3f);
            m.Wire = m.Lit("Wire", new Color(0.03f, 0.03f, 0.03f), 0.35f);
            m.LampHousing = m.Lit("LampHousing", new Color(0.66f, 0.67f, 0.68f), 0.4f, 0.3f);
            m.LampEmitter = m.Emissive("LampEmitter", new Color(0.92f, 0.96f, 1f), 7f);
            // 道路反射鏡的柱子、鏡框是橘色（日本道路反射鏡的慣例色，不是品牌色）
            m.MirrorOrange = m.Lit("MirrorOrange", new Color(0.88f, 0.40f, 0.10f), 0.45f);
            m.Mirror = m.Lit("Mirror", new Color(0.85f, 0.86f, 0.88f), 0.96f, 1f);
            m.NoParkingSign = m.Lit("NoParkingSign", Color.white, 0.5f, 0f, noParking, 1f);
            m.CageGreen = m.Lit("CageGreen", new Color(0.10f, 0.22f, 0.14f), 0.4f, 0.3f);

            // ---- 自行車、車子 ----
            m.BikeFrames = new[]
            {
                m.Lit("BikeSilver", new Color(0.66f, 0.67f, 0.69f), 0.55f, 0.7f),
                m.Lit("BikeBlack", new Color(0.05f, 0.05f, 0.06f), 0.5f, 0.3f),
                m.Lit("BikeCream", new Color(0.82f, 0.79f, 0.70f), 0.5f, 0.2f),
                m.Lit("BikeWine", new Color(0.32f, 0.08f, 0.10f), 0.5f, 0.3f),
            };
            m.Rubber = m.Lit("Rubber", new Color(0.035f, 0.035f, 0.037f), 0.3f);
            m.Chrome = m.Lit("Chrome", new Color(0.78f, 0.79f, 0.80f), 0.8f, 1f);
            // 車漆：素色、金屬漆兩個調色盤（常見的顏色，不模仿任何車款）；燈殼（熄著，只有反光）
            m.CarSolid = m.Palette("CarPaintSolid", HomeStreetPalette.CarPaintColors, 0.86f, 0.05f);
            m.CarMetallic = m.Palette("CarPaintMetallic", HomeStreetPalette.CarPaintColors, 0.8f, 0.6f);
            m.CarLens = m.Palette("CarLens", HomeStreetPalette.LensColors, 0.95f, 0.2f);
            m.CarGlass = m.Lit("CarGlass", new Color(0.016f, 0.02f, 0.024f), 0.96f);
            m.CarTrim = m.Lit("CarTrim", new Color(0.035f, 0.035f, 0.04f), 0.4f);
            m.ContactShadow = m.ShadowBlob("ContactShadow", m.Track(ShadowBlobTexture()));

            // ---- 街道小物 ----
            m.Props = m.Palette("Props", HomeStreetPalette.PropColors, 0.32f, 0f);
            // 路側帶的綠色鋪面（通學路常見；只有顏色，沒有文字）
            m.GreenPaint = m.Lit("GreenPaint", new Color(0.17f, 0.36f, 0.22f), 0.32f, 0f, paint, 1f);
            // 大谷石的圍牆（偏黃的灰色石材，一塊比水泥磚大）
            m.OyaStone = m.Lit("OyaStone", new Color(0.62f, 0.60f, 0.50f), 0.06f, 0f, block, 3.2f);
            // 太陽能庭園燈（白色 LED，很小，不是燈光）
            m.GardenLight = m.Emissive("GardenLight", new Color(0.86f, 0.93f, 1f), 2.2f);

            // ---- 遠景的中高層住宅：外牆很暗，窗戶的燈是發光貼圖 ----
            m.FarFacade = m.EmissiveMap("FarFacade", farAlbedo, farLight, 1.0f, 0.2f, 1f / 24f, new Color(0.10f, 0.10f, 0.11f));

            foreach (Material noShadow in new[]
                     {
                         m.Paint, m.HydrantPaint, m.DitchShadow, m.Manhole, m.Grate, m.AsphaltPatch, m.Windows, m.PorchLight, m.LobbyWall,
                         m.CorridorLight, m.StoreCeilingLight, m.SignBand, m.SignIcon, m.VendingDisplay, m.VendingHeader,
                         m.LampEmitter, m.Wire, m.StoreGlass, m.ShelterRoof, m.Mat, m.FridgeGlow, m.Gravel,
                         m.ContactShadow, m.GreenPaint, m.GardenLight,
                         // 車燈、黑色飾條、輪胎、街道小物：很小，影子和車身、牆的影子疊在一起看不出來，不投影可以省下每盞投影燈重畫一次的三角形
                         m.CarLens.Material, m.CarTrim, m.Rubber, m.Props.Material,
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

        /// <summary>單色發光（燈具的發光面、招牌）：底色很暗，發光色 × 強度。</summary>
        Material Emissive(string name, Color color, float intensity)
        {
            Material m = Lit(name, color * 0.2f, 0.3f);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.SetColor("_EmissionColor", color * intensity);
            return m;
        }

        /// <summary>
        /// 有發光貼圖的材質（窗戶、販賣機的樣品、遠景的大樓）。URP Lit 的發光貼圖和底色貼圖共用 tiling；
        /// tileMeters = 1 表示 UV 直接是貼圖座標。
        /// </summary>
        Material EmissiveMap(string name, Texture2D albedo, Texture2D emission, float intensity, float smoothness, float tileMeters = 1f, Color? baseColor = null)
        {
            Material m = Lit(name, baseColor ?? Color.white, smoothness, 0f, albedo, tileMeters);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.SetTexture("_EmissionMap", emission);
            m.SetColor("_EmissionColor", Color.white * intensity);
            return m;
        }

        /// <summary>透明（玻璃、採光罩）：底色依透明度淡掉，反射保留（同 CarMaterials 的做法）。</summary>
        Material Transparent(string name, Color color, float smoothness)
        {
            Material m = Lit(name, color, smoothness);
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

        /// <summary>調色盤材質（見 <see cref="HomeStreetPalette"/>）：底色是白的，顏色全部來自貼圖。</summary>
        HomeStreetPalette Palette(string name, Color[] colors, float smoothness, float metallic)
        {
            Texture2D texture = Track(HomeStreetPalette.CreateTexture(name, colors));
            return new HomeStreetPalette(Lit(name, Color.white, smoothness, metallic, texture, 1f), texture);
        }

        /// <summary>車底下的接觸陰影：透明的黑色，透明度來自貼圖（中間濃、邊緣漸淡），不反光。</summary>
        Material ShadowBlob(string name, Texture2D texture)
        {
            Material m = Transparent(name, new Color(0f, 0f, 0f, 0.55f), 0f);
            m.SetFloat("_BlendModePreserveSpecular", 0f);
            m.SetFloat("_Blend", 0f);
            m.SetTexture("_BaseMap", texture);
            m.SetTextureScale("_BaseMap", Vector2.one);
            m.SetFloat("_ReceiveShadows", 0f);
            m.EnableKeyword("_RECEIVE_SHADOWS_OFF");
            return m;
        }

        // ---- 雜訊（貼圖用；都可以無縫重複） ----

        internal static float Hash01(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        /// <summary>可以無縫重複的值雜訊：period 格一個循環。</summary>
        internal static float ValueNoise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x);
            int y0 = Mathf.FloorToInt(y);
            float fx = x - x0;
            float fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int xa = Mod(x0, period), xb = Mod(x0 + 1, period);
            int ya = Mod(y0, period), yb = Mod(y0 + 1, period);
            float a = Hash01(xa, ya, seed), b = Hash01(xb, ya, seed);
            float c = Hash01(xa, yb, seed), d = Hash01(xb, yb, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        /// <summary>多層的值雜訊（0–1）：u、v 是貼圖座標（0–1），basePeriod 是最低頻那層的格數。</summary>
        internal static float Fbm(float u, float v, int basePeriod, int octaves, int seed)
        {
            float sum = 0f, amplitude = 0.5f, total = 0f;
            int period = basePeriod;
            for (int o = 0; o < octaves; o++)
            {
                sum += ValueNoise(u * period, v * period, period, seed + o * 31) * amplitude;
                total += amplitude;
                amplitude *= 0.5f;
                period *= 2;
            }
            return sum / total;
        }

        internal static int Mod(int a, int n) => ((a % n) + n) % n;

        internal static Texture2D NewTexture(string name, int width, int height, bool clamp = false)
        {
            return new Texture2D(width, height, TextureFormat.RGBA32, true)
            {
                name = name,
                wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
            };
        }

        internal static Texture2D Finish(Texture2D tex, Color[] pixels)
        {
            tex.SetPixels(pixels);
            tex.Apply(true, false);
            return tex;
        }

        static Color Gray(float v) => new Color(v, v, v, 1f);

        // ---- 程式產生的貼圖（灰階的由材質顏色上色） ----

        /// <summary>柏油（一張 = 4 公尺）：中頻的斑駁、細顆粒，以及零星的淺色、深色碎石。</summary>
        static Texture2D AsphaltTexture(int seed)
        {
            const int size = 512;
            Texture2D tex = NewTexture("Asphalt", size, size);
            var p = new Color[size * size];
            var random = new System.Random(seed);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float mottle = Fbm(u, v, 6, 4, seed);
                    float grain = Hash01(x, y, seed + 3);
                    float val = 0.74f + mottle * 0.32f + (grain - 0.5f) * 0.16f;
                    p[y * size + x] = Gray(val);
                }
            }
            // 碎石：2–3 像素的淺色、深色斑點（約 1–2 公分）
            for (int i = 0; i < 9000; i++)
            {
                int cx = random.Next(size), cy = random.Next(size);
                bool light = random.NextDouble() < 0.55;
                float val = light ? 1.0f + (float)random.NextDouble() * 0.25f : 0.45f + (float)random.NextDouble() * 0.15f;
                int r = random.NextDouble() < 0.3 ? 2 : 1;
                for (int dy = 0; dy < r; dy++)
                    for (int dx = 0; dx < r; dx++)
                        p[Mod(cy + dy, size) * size + Mod(cx + dx, size)] = Gray(val);
            }
            return Finish(tex, p);
        }

        /// <summary>接觸陰影（貼圖的 0–1 對到車底那一塊）：白色、透明度中間 1、四邊往外漸淡到 0（圓角長方形）。</summary>
        static Texture2D ShadowBlobTexture()
        {
            const int size = 64;
            Texture2D tex = NewTexture("ContactShadow", size, size, clamp: true);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                    float du = Mathf.Max(Mathf.Abs(u) - 0.4f, 0f) / 0.6f, dv = Mathf.Max(Mathf.Abs(v) - 0.55f, 0f) / 0.45f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(du * du + dv * dv));
                    a = a * a * (3f - 2f * a);
                    p[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            return Finish(tex, p);
        }

        /// <summary>水泥（一張 = 2 公尺）：細顆粒、少數氣孔、淡淡的斑駁。</summary>
        static Texture2D ConcreteTexture(int seed)
        {
            const int size = 256;
            Texture2D tex = NewTexture("Concrete", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float mottle = Fbm((float)x / size, (float)y / size, 4, 4, seed);
                    float grain = Hash01(x, y, seed + 9);
                    float val = 0.82f + mottle * 0.22f + (grain - 0.5f) * 0.1f;
                    if (grain > 0.985f) val *= 0.6f;
                    p[y * size + x] = Gray(val);
                }
            }
            return Finish(tex, p);
        }

        /// <summary>
        /// 水泥磚牆（一張 = 1.6 × 1.6 公尺：橫 4 塊、高 8 層）。日本 JIS A 5406 的基本磚 390 × 190 公釐（未查證）、灰縫 10 公釐，
        /// 一塊佔 400 × 200 公釐；上下層錯開半塊。每塊顏色略有不同，表面有細孔。
        /// </summary>
        static Texture2D BlockTexture(int seed)
        {
            const int size = 512;
            const float blockW = size / 4f, blockH = size / 8f, joint = 3.2f;
            Texture2D tex = NewTexture("BlockWall", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int row = (int)(y / blockH);
                float inRowY = y - row * blockH;
                float offset = (row % 2) * blockW / 2f;
                for (int x = 0; x < size; x++)
                {
                    float bx = Mathf.Repeat(x + offset, size);
                    int col = (int)(bx / blockW);
                    float inColX = bx - col * blockW;
                    bool mortar = inRowY < joint || inColX < joint;
                    float tone = 0.9f + Hash01(col, row, seed) * 0.16f;
                    float grain = Hash01(x, y, seed + 5);
                    float val;
                    if (mortar) val = 0.72f + (grain - 0.5f) * 0.08f;
                    else
                    {
                        val = tone + (grain - 0.5f) * 0.14f;
                        if (grain > 0.97f) val *= 0.7f;              // 細孔
                        if (inRowY < joint + 2f) val *= 0.86f;        // 磚的上緣被灰縫遮住一點陰影
                        if (inRowY > blockH - 2f) val *= 1.05f;       // 下緣受光
                    }
                    p[y * size + x] = Gray(val);
                }
            }
            return Finish(tex, p);
        }

        /// <summary>外牆板（一張 = 1.82 公尺：4 片 455 公釐高的橫向板，板的下緣有陰影線），表面有淡淡的壓紋。</summary>
        static Texture2D SidingTexture(int seed)
        {
            const int size = 256;
            const int board = size / 4;
            Texture2D tex = NewTexture("Siding", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int inBoard = y % board;
                for (int x = 0; x < size; x++)
                {
                    float emboss = Fbm((float)x / size, (float)y / size, 16, 2, seed) * 0.08f;
                    float val = 0.93f + emboss;
                    if (inBoard < 2) val = 0.55f;
                    else if (inBoard < 4) val = 0.78f;
                    else if (inBoard > board - 3) val = 1.02f;
                    if (x < 1) val *= 0.85f; // 板的縱向接縫
                    p[y * size + x] = Gray(val);
                }
            }
            return Finish(tex, p);
        }

        /// <summary>塗牆（一張 = 2 公尺）：細小的不均勻。</summary>
        static Texture2D StuccoTexture(int seed)
        {
            const int size = 256;
            Texture2D tex = NewTexture("Stucco", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float val = 0.88f + Fbm((float)x / size, (float)y / size, 8, 4, seed) * 0.14f + (Hash01(x, y, seed) - 0.5f) * 0.05f;
                    p[y * size + x] = Gray(val);
                }
            return Finish(tex, p);
        }

        /// <summary>屋頂（一張 = 1.2 公尺）：6 排瓦（每排 0.2 公尺），每排下緣有陰影，縱向接縫每 0.4 公尺、上下排錯開。</summary>
        static Texture2D RoofTexture(int seed)
        {
            const int size = 256;
            const float course = size / 6f;
            const float tile = size / 3f;
            Texture2D tex = NewTexture("Roof", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int row = (int)(y / course);
                float inRow = y - row * course;
                for (int x = 0; x < size; x++)
                {
                    float bx = Mathf.Repeat(x + (row % 2) * tile / 2f, size);
                    int col = (int)(bx / tile);
                    float inCol = bx - col * tile;
                    float val = 0.85f + Hash01(col, row, seed) * 0.2f + (Hash01(x, y, seed + 1) - 0.5f) * 0.06f;
                    if (inRow < 3f) val *= 0.45f;          // 上一排瓦的下緣陰影
                    else if (inRow < 6f) val *= 0.8f;
                    if (inCol < 1.5f) val *= 0.7f;          // 縱向接縫
                    p[y * size + x] = Gray(val);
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
                    float leaf = ValueNoise(u * 64f, v * 64f, 64, seed + 7);
                    float val = 0.45f + clump * 0.55f + (leaf - 0.5f) * 0.6f;
                    float g = Mathf.Clamp01(val);
                    p[y * size + x] = new Color(g * 0.9f, g, g * 0.75f, 1f);
                }
            return Finish(tex, p);
        }

        /// <summary>碎石（一張 = 1 公尺）。</summary>
        static Texture2D GravelTexture(int seed)
        {
            const int size = 128;
            Texture2D tex = NewTexture("Gravel", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float stone = ValueNoise(x / 3f, y / 3f, size / 3 + 1, seed);
                    float val = 0.55f + stone * 0.5f + (Hash01(x, y, seed) - 0.5f) * 0.15f;
                    p[y * size + x] = Gray(val);
                }
            return Finish(tex, p);
        }

        /// <summary>路面標線的漆（一張 = 1 公尺）：大致是白的，有磨損的斑點。</summary>
        static Texture2D PaintTexture(int seed)
        {
            const int size = 128;
            Texture2D tex = NewTexture("Paint", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float wear = Fbm((float)x / size, (float)y / size, 8, 3, seed);
                    float val = 0.88f + (Hash01(x, y, seed) - 0.5f) * 0.1f;
                    if (wear < 0.33f) val *= 0.8f;
                    p[y * size + x] = Gray(val);
                }
            return Finish(tex, p);
        }

        /// <summary>店面的外牆板（ALC 板，一張 = 1.2 公尺：兩片 0.6 公尺寬的板，縱向接縫）。</summary>
        static Texture2D PanelTexture()
        {
            const int size = 128;
            Texture2D tex = NewTexture("StorePanel", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int inPanel = x % (size / 2);
                    float val = inPanel < 1 ? 0.62f : (inPanel < 2 ? 0.8f : 0.95f + (Hash01(x, y, 3) - 0.5f) * 0.04f);
                    p[y * size + x] = Gray(val);
                }
            return Finish(tex, p);
        }

        /// <summary>店內地磚（一張 = 0.6 公尺：2 × 2 塊 30 公分的磚，灰縫很細）。</summary>
        static Texture2D FloorTileTexture()
        {
            const int size = 128;
            Texture2D tex = NewTexture("StoreTiles", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    bool grout = x % (size / 2) < 1 || y % (size / 2) < 1;
                    float val = grout ? 0.7f : 0.95f + (Hash01(x / 4, y / 4, 8) - 0.5f) * 0.05f;
                    p[y * size + x] = Gray(val);
                }
            return Finish(tex, p);
        }

        /// <summary>鐵捲門（一張 = 0.5 公尺：5 片 10 公分高的板條，每片有亮面和陰影）。</summary>
        static Texture2D ShutterTexture()
        {
            const int size = 128;
            const int slat = size / 5;
            Texture2D tex = NewTexture("Shutter", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int inSlat = y % slat;
                float val = inSlat < 2 ? 0.45f : (inSlat < slat / 2 ? 0.95f : 0.8f);
                for (int x = 0; x < size; x++) p[y * size + x] = Gray(val + (Hash01(x, y, 2) - 0.5f) * 0.03f);
            }
            return Finish(tex, p);
        }

        /// <summary>側溝的鋼製格柵（一張 = 0.3 公尺：扁鋼每 3 公分一根）。</summary>
        static Texture2D GrateTexture()
        {
            const int size = 64;
            Texture2D tex = NewTexture("Grate", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    bool bar = (x % 6) < 2;
                    bool cross = (y % 32) < 2;
                    p[y * size + x] = Gray(bar || cross ? 1f : 0.06f);
                }
            return Finish(tex, p);
        }

        /// <summary>人孔蓋（圓形，貼圖的 0–1 正方形對到整個圓）：外圈的框、同心圓和格子的防滑紋（虛構的圖案）。</summary>
        static Texture2D ManholeTexture()
        {
            const int size = 128;
            Texture2D tex = NewTexture("Manhole", size, size, clamp: true);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float val;
                    if (r > 0.9f) val = 0.75f;                                       // 外框
                    else if (r > 0.86f) val = 0.35f;                                 // 框和蓋子的縫
                    else if (Mathf.Abs(Mathf.Repeat(r * 9f, 1f) - 0.5f) < 0.1f) val = 1.05f; // 同心圓
                    else
                    {
                        bool grid = (x / 6 + y / 6) % 2 == 0;
                        val = grid ? 0.9f : 0.7f;
                    }
                    if (r < 0.12f) val = 0.6f;                                       // 中央
                    p[y * size + x] = Gray(val);
                }
            return Finish(tex, p);
        }

        /// <summary>
        /// 店內貨架上的商品（一張 = 1 公尺寬、1 公尺高，3 層）：各種顏色、寬度、高度的包裝，層板的前緣有價格標籤條。
        /// 沒有任何文字或標誌。
        /// </summary>
        static Texture2D ProductTexture(int seed)
        {
            const int size = 256;
            const int level = size / 3;
            Texture2D tex = NewTexture("Products", size, size);
            var p = new Color[size * size];
            for (int i = 0; i < p.Length; i++) p[i] = Gray(0.18f);
            var random = new System.Random(seed);
            Color[] palette =
            {
                new Color(0.85f, 0.25f, 0.2f), new Color(0.95f, 0.75f, 0.2f), new Color(0.3f, 0.6f, 0.85f), new Color(0.35f, 0.7f, 0.35f),
                new Color(0.95f, 0.95f, 0.92f), new Color(0.6f, 0.35f, 0.65f), new Color(0.95f, 0.55f, 0.25f), new Color(0.25f, 0.3f, 0.55f),
                new Color(0.75f, 0.6f, 0.45f), new Color(0.9f, 0.5f, 0.6f),
            };
            for (int l = 0; l < 3; l++)
            {
                int floor = l * level + 8;
                int x = 0;
                while (x < size)
                {
                    int w = 8 + random.Next(14);
                    int h = 24 + random.Next(level - 36);
                    Color c = palette[random.Next(palette.Length)];
                    Color label = Color.Lerp(c, Color.white, 0.6f);
                    for (int yy = floor; yy < floor + h && yy < size; yy++)
                        for (int xx = x + 1; xx < x + w - 1 && xx < size; xx++)
                        {
                            bool band = yy > floor + h / 3 && yy < floor + h / 2;
                            float shade = 0.85f + 0.15f * Mathf.Sin((xx - x) / (float)w * Mathf.PI);
                            p[yy * size + xx] = (band ? label : c) * shade;
                        }
                    x += w;
                }
                // 層板前緣（價格標籤條）
                for (int yy = l * level; yy < l * level + 8; yy++)
                    for (int xx = 0; xx < size; xx++)
                        p[yy * size + xx] = (xx / 10) % 4 == 0 && yy > l * level + 2 ? Gray(0.95f) : Gray(0.62f);
            }
            for (int i = 0; i < p.Length; i++) p[i].a = 1f;
            return Finish(tex, p);
        }

        /// <summary>
        /// 禁止停車的標誌（日本的「駐車禁止」：藍底、紅色外圈、一條紅色斜線；只有圖形，沒有文字）。貼圖的 0–1 對到整個圓。
        /// </summary>
        static Texture2D NoParkingTexture()
        {
            const int size = 128;
            Texture2D tex = NewTexture("NoParking", size, size, clamp: true);
            var p = new Color[size * size];
            var blue = new Color(0.10f, 0.26f, 0.62f);
            var red = new Color(0.78f, 0.10f, 0.10f);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    Color c = blue;
                    if (r > 0.97f) c = Gray(0.85f);                       // 白邊
                    else if (r > 0.8f) c = red;                           // 紅色外圈
                    else if (Mathf.Abs(u + v) / 1.414f < 0.09f) c = red;  // 左上到右下的斜線
                    p[y * size + x] = c;
                }
            return Finish(tex, p);
        }

        /// <summary>
        /// 招牌的抽象圖示（虛構，沒有文字）：深灰色圓角方塊裡，一個白色的房子輪廓和一扇暖黃色的小窗。
        /// </summary>
        static Texture2D SignIconTexture()
        {
            const int size = 128;
            Texture2D tex = NewTexture("SignIcon", size, size, clamp: true);
            var p = new Color[size * size];
            var background = new Color(1f, 0.97f, 0.90f);
            var charcoal = new Color(0.16f, 0.17f, 0.19f);
            var white = new Color(0.98f, 0.98f, 0.97f);
            var amber = new Color(1f, 0.72f, 0.30f);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                    Color c = background;
                    // 圓角方塊（0.1–0.9）
                    float qx = Mathf.Max(Mathf.Abs(u - 0.5f) - 0.28f, 0f), qy = Mathf.Max(Mathf.Abs(v - 0.5f) - 0.28f, 0f);
                    if (Mathf.Sqrt(qx * qx + qy * qy) < 0.12f) c = charcoal;
                    // 房子：牆 0.32–0.68 × 0.26–0.52，屋頂三角形到 0.74
                    bool wall = u > 0.32f && u < 0.68f && v > 0.26f && v < 0.52f;
                    bool roof = v >= 0.5f && v < 0.74f && Mathf.Abs(u - 0.5f) < (0.74f - v) * 1.0f + 0.02f;
                    if (wall || roof) c = white;
                    if (u > 0.44f && u < 0.56f && v > 0.33f && v < 0.45f) c = amber;
                    p[y * size + x] = c;
                }
            return Finish(tex, p);
        }
    }
}
