using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 餐廳的材質，集中在這裡管理。材質和大部分貼圖用公寓地點的工具產生（<see cref="ApartmentMaterials"/>：木紋、木地板、布紋、髮絲紋、地磚、調色盤、大樓立面），
    /// 餐廳專用的貼圖在 <see cref="RestaurantTextures"/>。建出來的材質、貼圖都登記到 <see cref="ApartmentOwnedAssets"/>，地點刪掉時一起釋放。
    /// 配色：暖色的木頭、象牙白的灰泥牆、酒紅色（深紅）的椅墊和長椅、深綠的琺瑯吊燈，有點年代感的洋食屋。
    /// 材質的名字都以 Restaurant 開頭，沒有任何和酒有關的字。
    /// </summary>
    public sealed class RestaurantMaterials
    {
        // 外殼
        public Material Floor, KitchenFloor, Plaster, Wainscot, Ceiling, Beam, Baseboard, DoorWood, DoorMat, KitchenTile;
        // 門窗
        public Material Sash, Glass, Brass, Curtain, Awning;
        // 桌椅、長椅
        public Material TableTop, TableWood, ChairWood, ChairSeat, Leather, BenchWood;
        // 桌上的東西
        public Material Placemat, Napkin, Ceramic, Cutlery, GlassWare, Water, Palette, Food;
        // 廚房
        public Material Stainless, Black, Copper, HoodGlow, HeatLamp, KitchenTube, CuttingBoard;
        // 裝飾
        public Material Dark, Iron, Leaf, Soil, Pot, Picture, PictureFrame, DecoPlate, MenuBoard, Signboard, Flower;
        // 燈
        public Material LampShade, LampGlow, Downlight, CeilingLamp, Sconce, TableLamp;
        // 窗外
        public Material Asphalt, Sidewalk, Curb, RoadLine, HouseWall, HouseRoof, WindowWarm, WindowCool, Facade, StreetLamp, Pole, VendingBody, VendingGlow;

        /// <summary>暖色的電球色（約 2800 K）：吊燈、壁燈的發光材質和即時光源都用這個顏色。</summary>
        public static readonly Color WarmLight = new Color(1f, 0.79f, 0.55f);
        /// <summary>天花板吸頂燈（會投影子的兩盞）的顏色：比吊燈白一點的暖白。</summary>
        public static readonly Color WarmWhite = new Color(1f, 0.87f, 0.71f);
        /// <summary>廚房的燈：偏白的暖白（工作的地方比客席亮、白一點）。</summary>
        public static readonly Color KitchenWhite = new Color(1f, 0.93f, 0.82f);

        /// <summary>窗外大樓立面的貼圖一邊有幾格（一格 = 3 公尺寬、一層樓高，同 ApartmentNightView）。</summary>
        public const int FacadeCells = 8;
        public const float FacadeCellSize = 3f;

        public static RestaurantMaterials Create(ApartmentOwnedAssets owned, System.Random random)
        {
            Texture2D planks = ApartmentMaterials.FloorPlanks(owned, random);
            Texture2D plaster = ApartmentMaterials.Wallpaper(owned, random);
            Texture2D walnut = ApartmentMaterials.WoodGrain(owned, "RestaurantWalnut", random, 256, 256, 6, 0.65f);
            Texture2D panel = ApartmentMaterials.WoodGrain(owned, "RestaurantPanel", random, 256, 512, 9, 0.5f, 0.02f);
            Texture2D fabric = ApartmentMaterials.Fabric(owned, random);
            Texture2D hairline = ApartmentMaterials.Hairline(owned, random);
            Texture2D speckle = ApartmentMaterials.Speckle(owned, random);
            Texture2D tiles = ApartmentMaterials.Tiles(owned, random);
            Texture2D palette = ApartmentMaterials.PaletteTexture(owned);
            Texture2D gingham = RestaurantTextures.Gingham(owned, random);
            Texture2D subway = RestaurantTextures.SubwayTiles(owned, random);
            (Texture2D facadeAlbedo, Texture2D facadeLights) = ApartmentMaterials.Facade(owned, random, FacadeCells);
            // UV 以公尺計算：tiling = 每公尺幾張貼圖
            var woodTiling = new Vector2(2f, 2f);
            var panelTiling = new Vector2(1f / 0.4f, 1f / 0.9f);
            var fabricTiling = new Vector2(1f / 0.10f, 1f / 0.10f);
            var hairlineTiling = new Vector2(1f / 0.3f, 1f / 0.3f);

            var m = new RestaurantMaterials
            {
                Floor = ApartmentMaterials.Lit(owned, "RestaurantFloor", new Color(0.46f, 0.30f, 0.19f), 0.42f, 0f, planks, new Vector2(1f / 0.6f, 1f / 1.8f)),
                KitchenFloor = ApartmentMaterials.Lit(owned, "RestaurantKitchenFloor", new Color(0.52f, 0.50f, 0.47f), 0.35f, 0f, tiles, new Vector2(1f / 0.6f, 1f / 0.6f)),
                Plaster = ApartmentMaterials.Lit(owned, "RestaurantPlaster", new Color(0.88f, 0.82f, 0.70f), 0.10f, 0f, plaster, new Vector2(2f, 2f)),
                Wainscot = ApartmentMaterials.Lit(owned, "RestaurantWainscot", new Color(0.36f, 0.22f, 0.14f), 0.40f, 0f, panel, panelTiling),
                Ceiling = ApartmentMaterials.Lit(owned, "RestaurantCeiling", new Color(0.82f, 0.76f, 0.66f), 0.06f, 0f, plaster, new Vector2(2f, 2f)),
                Beam = ApartmentMaterials.Lit(owned, "RestaurantBeam", new Color(0.24f, 0.15f, 0.10f), 0.35f, 0f, walnut, woodTiling),
                Baseboard = ApartmentMaterials.Lit(owned, "RestaurantBaseboard", new Color(0.20f, 0.13f, 0.09f), 0.4f),
                DoorWood = ApartmentMaterials.Lit(owned, "RestaurantDoorWood", new Color(0.38f, 0.23f, 0.14f), 0.42f, 0f, panel, panelTiling),
                DoorMat = ApartmentMaterials.Lit(owned, "RestaurantDoorMat", new Color(0.30f, 0.12f, 0.10f), 0.05f, 0f, fabric, fabricTiling),
                KitchenTile = ApartmentMaterials.Lit(owned, "RestaurantKitchenTile", new Color(0.93f, 0.92f, 0.89f), 0.70f, 0f, subway, new Vector2(1f / 0.3f, 1f / 0.3f)),

                Sash = ApartmentMaterials.Lit(owned, "RestaurantSash", new Color(0.20f, 0.12f, 0.08f), 0.45f, 0f),
                // 窗玻璃不反射環境、也不反射燈的亮點：晚上室內的燈在玻璃上的亮點會擋住窗外（同咖啡廳）
                Glass = ApartmentMaterials.Glass(owned, "RestaurantWindowGlass", new Color(0.04f, 0.05f, 0.06f, 0.10f), 0.95f, reflectEnvironment: false, lightHighlights: false),
                Brass = ApartmentMaterials.NoLightHighlights(ApartmentMaterials.Lit(owned, "RestaurantBrass", new Color(0.78f, 0.58f, 0.30f), 0.62f, 1f)),
                Curtain = ApartmentMaterials.DoubleSided(ApartmentMaterials.Lit(owned, "RestaurantCurtain", new Color(0.86f, 0.80f, 0.68f), 0.08f, 0f, fabric, fabricTiling)),
                Awning = ApartmentMaterials.DoubleSided(ApartmentMaterials.Lit(owned, "RestaurantAwning", new Color(0.34f, 0.07f, 0.06f), 0.15f, 0f, fabric, fabricTiling)),

                TableTop = ApartmentMaterials.Lit(owned, "RestaurantTableTop", new Color(0.46f, 0.30f, 0.19f), 0.50f, 0f, walnut, woodTiling),
                TableWood = ApartmentMaterials.Lit(owned, "RestaurantTableWood", new Color(0.30f, 0.19f, 0.12f), 0.45f, 0f, walnut, woodTiling),
                ChairWood = ApartmentMaterials.Lit(owned, "RestaurantChairWood", new Color(0.34f, 0.21f, 0.13f), 0.45f, 0f, walnut, woodTiling),
                ChairSeat = ApartmentMaterials.Lit(owned, "RestaurantChairSeat", new Color(0.40f, 0.10f, 0.09f), 0.34f, 0f, fabric, fabricTiling),
                Leather = ApartmentMaterials.Lit(owned, "RestaurantLeather", new Color(0.38f, 0.09f, 0.08f), 0.40f, 0f, fabric, fabricTiling),
                BenchWood = ApartmentMaterials.Lit(owned, "RestaurantBenchWood", new Color(0.32f, 0.20f, 0.12f), 0.40f, 0f, panel, panelTiling),

                Placemat = ApartmentMaterials.Lit(owned, "RestaurantPlacemat", Color.white, 0.10f, 0f, gingham, new Vector2(1f / 0.10f, 1f / 0.10f)),
                Napkin = ApartmentMaterials.Lit(owned, "RestaurantNapkin", new Color(0.93f, 0.91f, 0.86f), 0.10f, 0f, fabric, fabricTiling),
                Ceramic = ApartmentMaterials.Lit(owned, "RestaurantCeramic", new Color(0.93f, 0.92f, 0.89f), 0.72f),
                // 刀叉：全金屬又關掉亮點的話，在暗暗的店裡只會反射出深色的環境（看起來是黑的），所以半金屬、留著吊燈的亮點
                Cutlery = ApartmentMaterials.Lit(owned, "RestaurantCutlery", new Color(0.80f, 0.80f, 0.82f), 0.72f, 0.45f),
                // 水杯（直筒的玻璃杯，不是高腳杯）和杯子裡的水：半透明
                GlassWare = ApartmentMaterials.Translucent(owned, "RestaurantTumbler", new Color(0.82f, 0.88f, 0.90f, 0.30f), 0.92f),
                Water = ApartmentMaterials.Translucent(owned, "RestaurantWater", new Color(0.70f, 0.82f, 0.88f, 0.38f), 0.95f),
                Palette = ApartmentMaterials.Lit(owned, "RestaurantPalette", Color.white, 0.35f, 0f, palette),
                Food = ApartmentMaterials.Lit(owned, "RestaurantFood", Color.white, 0.48f, 0f, RestaurantTextures.FoodPalette(owned)),

                // 廚房的不鏽鋼：髮絲紋、半金屬（全金屬的話只反射暗暗的環境，看起來像深色的木頭）
                Stainless = ApartmentMaterials.Lit(owned, "RestaurantStainless", new Color(0.70f, 0.71f, 0.72f), 0.52f, 0.35f, hairline, hairlineTiling),
                Black = ApartmentMaterials.Lit(owned, "RestaurantBlack", new Color(0.05f, 0.05f, 0.055f), 0.45f),
                Copper = ApartmentMaterials.NoLightHighlights(ApartmentMaterials.Lit(owned, "RestaurantCopper", new Color(0.72f, 0.42f, 0.28f), 0.6f, 1f)),
                HoodGlow = ApartmentMaterials.Emissive(owned, "RestaurantHoodGlow", new Color(1f, 0.90f, 0.74f), 1.6f),
                HeatLamp = ApartmentMaterials.Emissive(owned, "RestaurantHeatLamp", new Color(1f, 0.62f, 0.32f), 1.5f),
                KitchenTube = ApartmentMaterials.Emissive(owned, "RestaurantKitchenTube", new Color(1f, 0.95f, 0.86f), 1.7f),
                CuttingBoard = ApartmentMaterials.Lit(owned, "RestaurantCuttingBoard", new Color(0.78f, 0.66f, 0.48f), 0.25f, 0f, walnut, woodTiling),

                Dark = ApartmentMaterials.Lit(owned, "RestaurantDark", new Color(0.06f, 0.05f, 0.045f), 0.25f),
                Iron = ApartmentMaterials.Lit(owned, "RestaurantIron", new Color(0.08f, 0.08f, 0.085f), 0.40f, 0.6f),
                Leaf = ApartmentMaterials.DoubleSided(ApartmentMaterials.Lit(owned, "RestaurantLeaf", new Color(0.14f, 0.30f, 0.13f), 0.40f)),
                Soil = ApartmentMaterials.Lit(owned, "RestaurantSoil", new Color(0.12f, 0.09f, 0.07f), 0.1f),
                Pot = ApartmentMaterials.Lit(owned, "RestaurantPot", new Color(0.60f, 0.36f, 0.25f), 0.25f),
                Picture = ApartmentMaterials.Lit(owned, "RestaurantPicture", Color.white, 0.15f, 0f, RestaurantTextures.Pictures(owned)),
                PictureFrame = ApartmentMaterials.Lit(owned, "RestaurantPictureFrame", new Color(0.18f, 0.12f, 0.08f), 0.40f),
                DecoPlate = ApartmentMaterials.Cutout(owned, "RestaurantDecoPlate", RestaurantTextures.DecoPlates(owned), Color.white),
                MenuBoard = ApartmentMaterials.Lit(owned, "RestaurantMenuBoard", Color.white, 0.12f, 0f, RestaurantTextures.MenuBoard(owned, random)),
                Signboard = ApartmentMaterials.Lit(owned, "RestaurantSignboard", Color.white, 0.35f, 0f, RestaurantTextures.Signboard(owned, random)),
                Flower = ApartmentMaterials.DoubleSided(ApartmentMaterials.Lit(owned, "RestaurantFlower", new Color(0.86f, 0.36f, 0.42f), 0.30f)),

                // 吊燈的燈罩：深綠色的琺瑯（外面），裡面另外是發光的燈面
                LampShade = ApartmentMaterials.Lit(owned, "RestaurantLampShade", new Color(0.09f, 0.20f, 0.14f), 0.62f, 0.2f),
                // 燈罩裡的燈面：坐著抬頭就看得到，亮度不能高到過曝成一塊白
                LampGlow = ApartmentMaterials.Emissive(owned, "RestaurantLampGlow", new Color(1f, 0.78f, 0.50f), 1.5f),
                Downlight = ApartmentMaterials.Emissive(owned, "RestaurantDownlight", new Color(1f, 0.86f, 0.66f), 1.8f),
                // 兩盞吸頂燈的燈面很大：亮度低一點，不然整片過曝
                CeilingLamp = ApartmentMaterials.Emissive(owned, "RestaurantCeilingLamp", new Color(1f, 0.82f, 0.58f), 0.85f),
                // 壁燈的燈罩是乳白玻璃：亮度低一點，才看得出暖色
                Sconce = ApartmentMaterials.Emissive(owned, "RestaurantSconce", new Color(1f, 0.74f, 0.46f), 0.95f),
                // 約會桌上的小桌燈（玻璃燈罩裡的暖光，沒有即時光源）
                TableLamp = ApartmentMaterials.Emissive(owned, "RestaurantTableLamp", new Color(1f, 0.70f, 0.40f), 1.3f),

                // 窗外：底色都很暗（室內的環境光是全域的，也會照到這裡）
                Asphalt = ApartmentMaterials.Lit(owned, "RestaurantAsphalt", new Color(0.085f, 0.085f, 0.09f), 0.3f, 0f, speckle, new Vector2(1.5f, 1.5f)),
                Sidewalk = ApartmentMaterials.Lit(owned, "RestaurantSidewalk", new Color(0.22f, 0.215f, 0.205f), 0.15f, 0f, tiles, new Vector2(1f / 0.6f, 1f / 0.6f)),
                Curb = ApartmentMaterials.Lit(owned, "RestaurantCurb", new Color(0.27f, 0.27f, 0.26f), 0.15f),
                RoadLine = ApartmentMaterials.Lit(owned, "RestaurantRoadLine", new Color(0.50f, 0.50f, 0.48f), 0.2f),
                HouseWall = ApartmentMaterials.Lit(owned, "RestaurantHouseWall", new Color(0.20f, 0.19f, 0.18f), 0.1f, 0f, plaster, new Vector2(1f, 1f)),
                HouseRoof = ApartmentMaterials.Lit(owned, "RestaurantHouseRoof", new Color(0.035f, 0.035f, 0.04f), 0.2f),
                WindowWarm = ApartmentMaterials.Emissive(owned, "RestaurantStreetWindowWarm", new Color(1f, 0.72f, 0.44f), 0.70f, baseColor: Color.black),
                WindowCool = ApartmentMaterials.Emissive(owned, "RestaurantStreetWindowCool", new Color(0.66f, 0.78f, 1f), 0.36f, baseColor: Color.black),
                StreetLamp = ApartmentMaterials.Emissive(owned, "RestaurantStreetLamp", new Color(0.86f, 0.93f, 1f), 3.0f, baseColor: Color.black),
                Pole = ApartmentMaterials.Lit(owned, "RestaurantPole", new Color(0.10f, 0.10f, 0.10f), 0.2f),
                VendingBody = ApartmentMaterials.Lit(owned, "RestaurantVendingBody", new Color(0.30f, 0.31f, 0.32f), 0.4f),
            };
            m.Facade = ApartmentMaterials.Lit(owned, "RestaurantFacade", new Color(0.06f, 0.06f, 0.066f), 0.25f, 0f, facadeAlbedo, Vector2.one);
            m.Facade.EnableKeyword("_EMISSION");
            m.Facade.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.Facade.SetTexture("_EmissionMap", facadeLights);
            m.Facade.SetColor("_EmissionColor", Color.white * 1.0f);
            m.VendingGlow = ApartmentMaterials.Emissive(owned, "RestaurantVendingGlow", new Color(0.92f, 0.96f, 1f), 1.5f, RestaurantTextures.Vending(owned, random));
            return m;
        }

        /// <summary>發光的、透明的、吊在半空的燈罩：都不投影子（主燈在天花板附近，燈罩的影子會變成桌上的一大塊黑）。</summary>
        public Material[] NoShadowMaterials => new[]
        {
            LampGlow, LampShade, Downlight, CeilingLamp, Sconce, TableLamp, Glass, GlassWare, Water, HoodGlow, HeatLamp, KitchenTube, Flower,
        };
    }
}
