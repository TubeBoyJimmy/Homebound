using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 百貨的禮品樓層的材質，集中在這裡管理。材質和大部分貼圖用公寓地點的工具產生（<see cref="ApartmentMaterials"/>：木紋、木地板、布紋、髮絲紋、地磚、壁紙），
    /// 這個地點專用的貼圖在 <see cref="DepartmentStoreTextures"/>（商品的調色盤、書背、封面、包裝紙、裝飾牆、抽象畫）。
    /// 建出來的材質、貼圖都登記到 <see cref="ApartmentOwnedAssets"/>，地點刪掉時一起釋放。
    /// 配色：全遊戲最亮的室內——暖白的牆和天花板、米色的大地磚（禮品區）、淺灰的石材（主走道）、橡木地板（書店角）、奶油色的小磁磚（甜點櫃）；
    /// 禮品區的架子是淺色的橡木和白色，書架是深一點的胡桃木，甜點櫃是白色和淺粉。材質的名字都以 Dept 開頭，沒有任何和酒、兒童有關的字。
    /// </summary>
    public sealed class DepartmentStoreMaterials
    {
        // 外殼
        public Material GiftFloor, AisleFloor, BookFloor, SweetsFloor, FloorStrip, Wall, Ceiling, CeilingDark, Baseboard, WoodSlat, Bulkhead, SweetsTile, GraphicWall, Column;
        // 家具
        public Material LightWood, WhiteTop, ShelfBack, DarkWood, Stainless, Black, Brass, CounterFront, CounterTop, Upholstery, BenchSeat, ReadingSeat, Rug, Picture, PictureFrame;
        // 甜點櫃
        public Material ShowcaseGlass, GlassStreak, ShowcaseInside, ShowcaseLed, PastelPanel;
        // 商品
        public Material Palette, PaletteGloss, BookSpines, BookCovers, WrapStripe, WrapDot, WrapCheck, GoodsGlass;
        // 植物
        public Material Leaf, Soil, Pot;
        // 燈
        public Material Downlight, LightLine, Cove, ShelfGlow, HeaderGlow, PendantShade, PendantGlow, LampShade, SignPanel;
        // 電扶梯、井、隔壁店
        public Material EscStep, EscYellow, EscPlate, EscHandrail, EscGlass, EscSkirt, ShaftWall, LowerFloor, LowerGlow, DoorGlass, NextShopDark, NextShopGlow;

        /// <summary>樓層的暖白光（約 3,500 K 的感覺）：天花板的崁燈和主要的即時燈。</summary>
        public static readonly Color WarmWhite = new Color(1f, 0.92f, 0.80f);
        /// <summary>書店角的暖光（約 2,800 K）：書架的燈條、落地燈。</summary>
        public static readonly Color WarmBook = new Color(1f, 0.80f, 0.56f);
        /// <summary>甜點櫃的光：比樓層再白一點的暖白（讓奶油、草莓的顏色正確）。</summary>
        public static readonly Color ShowcaseWhite = new Color(1f, 0.95f, 0.86f);

        public static DepartmentStoreMaterials Create(ApartmentOwnedAssets owned, System.Random random)
        {
            Texture2D planks = ApartmentMaterials.FloorPlanks(owned, random);
            Texture2D plaster = ApartmentMaterials.Wallpaper(owned, random);
            Texture2D oak = ApartmentMaterials.WoodGrain(owned, "DeptOak", random, 256, 256, 7, 0.45f);
            Texture2D walnut = ApartmentMaterials.WoodGrain(owned, "DeptWalnut", random, 256, 512, 9, 0.55f, 0.02f);
            Texture2D fabric = ApartmentMaterials.Fabric(owned, random);
            Texture2D hairline = ApartmentMaterials.Hairline(owned, random);
            Texture2D speckle = ApartmentMaterials.Speckle(owned, random);
            Texture2D tiles = ApartmentMaterials.Tiles(owned, random);
            Texture2D palette = DepartmentStoreTextures.Palette(owned);
            var woodTiling = new Vector2(2f, 2f);
            var panelTiling = new Vector2(1f / 0.4f, 1f / 0.9f);
            var fabricTiling = new Vector2(1f / 0.10f, 1f / 0.10f);
            var hairlineTiling = new Vector2(1f / 0.3f, 1f / 0.3f);
            var wrapTiling = new Vector2(1f / 0.08f, 1f / 0.08f);

            var m = new DepartmentStoreMaterials
            {
                // 地磚貼圖一張是 2 × 2 塊：禮品區 60 公分的大磚（一張 1.2 公尺）、甜點櫃 30 公分的小磚
                GiftFloor = ApartmentMaterials.Lit(owned, "DeptGiftFloor", new Color(0.94f, 0.89f, 0.80f), 0.55f, 0f, tiles, new Vector2(1f / 1.2f, 1f / 1.2f)),
                AisleFloor = ApartmentMaterials.Lit(owned, "DeptAisleFloor", new Color(0.84f, 0.83f, 0.81f), 0.62f, 0f, speckle, new Vector2(1.5f, 1.5f)),
                BookFloor = ApartmentMaterials.Lit(owned, "DeptBookFloor", new Color(0.66f, 0.50f, 0.35f), 0.42f, 0f, planks, new Vector2(1f / 0.6f, 1f / 1.8f)),
                SweetsFloor = ApartmentMaterials.Lit(owned, "DeptSweetsFloor", new Color(0.94f, 0.92f, 0.88f), 0.60f, 0f, tiles, new Vector2(1f / 0.6f, 1f / 0.6f)),
                FloorStrip = ApartmentMaterials.NoLightHighlights(ApartmentMaterials.Lit(owned, "DeptFloorStrip", new Color(0.72f, 0.62f, 0.44f), 0.6f, 0.8f)),
                Wall = ApartmentMaterials.Lit(owned, "DeptWall", new Color(0.91f, 0.89f, 0.85f), 0.10f, 0f, plaster, new Vector2(2f, 2f)),
                Ceiling = ApartmentMaterials.Lit(owned, "DeptCeiling", new Color(0.94f, 0.93f, 0.91f), 0.05f, 0f, plaster, new Vector2(2f, 2f)),
                CeilingDark = ApartmentMaterials.Lit(owned, "DeptCeilingDark", new Color(0.17f, 0.14f, 0.12f), 0.10f),
                Baseboard = ApartmentMaterials.Lit(owned, "DeptBaseboard", new Color(0.34f, 0.31f, 0.28f), 0.35f),
                WoodSlat = ApartmentMaterials.Lit(owned, "DeptWoodSlat", new Color(0.66f, 0.48f, 0.32f), 0.40f, 0f, oak, woodTiling),
                Bulkhead = ApartmentMaterials.Lit(owned, "DeptBulkhead", new Color(0.95f, 0.86f, 0.84f), 0.10f, 0f, plaster, new Vector2(2f, 2f)),
                SweetsTile = ApartmentMaterials.Lit(owned, "DeptSweetsTile", new Color(0.84f, 0.92f, 0.88f), 0.65f, 0f, tiles, new Vector2(1f / 0.3f, 1f / 0.3f)),
                Column = ApartmentMaterials.Lit(owned, "DeptColumn", new Color(0.88f, 0.86f, 0.82f), 0.25f),

                LightWood = ApartmentMaterials.Lit(owned, "DeptLightWood", new Color(0.82f, 0.68f, 0.50f), 0.40f, 0f, oak, woodTiling),
                WhiteTop = ApartmentMaterials.Lit(owned, "DeptWhiteTop", new Color(0.93f, 0.92f, 0.90f), 0.45f),
                ShelfBack = ApartmentMaterials.Lit(owned, "DeptShelfBack", new Color(0.87f, 0.85f, 0.81f), 0.20f),
                DarkWood = ApartmentMaterials.Lit(owned, "DeptDarkWood", new Color(0.44f, 0.30f, 0.20f), 0.42f, 0f, walnut, panelTiling),
                Stainless = ApartmentMaterials.Lit(owned, "DeptStainless", new Color(0.72f, 0.72f, 0.73f), 0.55f, 0.40f, hairline, hairlineTiling),
                Black = ApartmentMaterials.Lit(owned, "DeptBlack", new Color(0.05f, 0.05f, 0.055f), 0.45f),
                Brass = ApartmentMaterials.NoLightHighlights(ApartmentMaterials.Lit(owned, "DeptBrass", new Color(0.78f, 0.60f, 0.33f), 0.60f, 1f)),
                CounterFront = ApartmentMaterials.Lit(owned, "DeptCounterFront", new Color(0.76f, 0.62f, 0.45f), 0.40f, 0f, walnut, panelTiling),
                CounterTop = ApartmentMaterials.Lit(owned, "DeptCounterTop", new Color(0.95f, 0.94f, 0.92f), 0.60f),
                Upholstery = ApartmentMaterials.Lit(owned, "DeptArmchairFabric", new Color(0.70f, 0.52f, 0.30f), 0.18f, 0f, fabric, fabricTiling),
                BenchSeat = ApartmentMaterials.Lit(owned, "DeptBenchSeat", new Color(0.42f, 0.30f, 0.22f), 0.30f, 0f, fabric, fabricTiling),
                ReadingSeat = ApartmentMaterials.Lit(owned, "DeptReadingSeat", new Color(0.40f, 0.48f, 0.40f), 0.20f, 0f, fabric, fabricTiling),
                Rug = ApartmentMaterials.Lit(owned, "DeptRug", new Color(0.66f, 0.55f, 0.44f), 0.05f, 0f, fabric, new Vector2(1f / 0.2f, 1f / 0.2f)),
                Picture = ApartmentMaterials.Lit(owned, "DeptPicture", Color.white, 0.15f, 0f, DepartmentStoreTextures.Picture(owned)),
                PictureFrame = ApartmentMaterials.Lit(owned, "DeptPictureFrame", new Color(0.30f, 0.21f, 0.14f), 0.40f),

                // 展示櫃的玻璃不反射環境、也不畫燈的亮點（晚上的玻璃會擋住裡面的蛋糕）；固定的高光另外用幾條淡淡的白色斜帶（GlassStreak）
                ShowcaseGlass = ApartmentMaterials.Glass(owned, "DeptShowcaseGlass", new Color(0.05f, 0.06f, 0.06f, 0.08f), 0.95f, reflectEnvironment: false, lightHighlights: false),
                GlassStreak = ApartmentMaterials.Translucent(owned, "DeptGlassStreak", new Color(1f, 1f, 1f, 0.10f), 0.9f),
                ShowcaseInside = ApartmentMaterials.Lit(owned, "DeptShowcaseInside", new Color(0.95f, 0.95f, 0.94f), 0.50f),
                ShowcaseLed = ApartmentMaterials.Emissive(owned, "DeptShowcaseLed", ShowcaseWhite, 1.4f),
                PastelPanel = ApartmentMaterials.Lit(owned, "DeptPastelPanel", new Color(0.95f, 0.84f, 0.84f), 0.35f),

                Palette = ApartmentMaterials.Lit(owned, "DeptGoods", Color.white, 0.30f, 0f, palette),
                PaletteGloss = ApartmentMaterials.Lit(owned, "DeptGoodsGloss", Color.white, 0.66f, 0f, palette),
                BookSpines = ApartmentMaterials.Lit(owned, "DeptBookSpines", Color.white, 0.30f, 0f, DepartmentStoreTextures.Spines(owned, random)),
                BookCovers = ApartmentMaterials.Lit(owned, "DeptBookCovers", Color.white, 0.35f, 0f, DepartmentStoreTextures.Covers(owned, random)),
                WrapStripe = ApartmentMaterials.Lit(owned, "DeptWrapStripe", new Color(0.62f, 0.78f, 0.86f), 0.35f, 0f, DepartmentStoreTextures.WrapStripe(owned), wrapTiling),
                WrapDot = ApartmentMaterials.Lit(owned, "DeptWrapDot", new Color(0.94f, 0.64f, 0.66f), 0.35f, 0f, DepartmentStoreTextures.WrapDot(owned), wrapTiling),
                WrapCheck = ApartmentMaterials.Lit(owned, "DeptWrapCheck", new Color(0.70f, 0.80f, 0.60f), 0.35f, 0f, DepartmentStoreTextures.WrapCheck(owned), wrapTiling),
                GoodsGlass = ApartmentMaterials.Translucent(owned, "DeptGoodsGlass", new Color(0.84f, 0.92f, 0.96f, 0.42f), 0.92f),

                Leaf = ApartmentMaterials.DoubleSided(ApartmentMaterials.Lit(owned, "DeptLeaf", new Color(0.16f, 0.34f, 0.16f), 0.40f)),
                Soil = ApartmentMaterials.Lit(owned, "DeptSoil", new Color(0.12f, 0.09f, 0.07f), 0.10f),
                Pot = ApartmentMaterials.Lit(owned, "DeptPot", new Color(0.86f, 0.84f, 0.80f), 0.35f),

                // 發光的燈面：抬頭就看得到，亮度不能高到過曝成一塊白
                Downlight = ApartmentMaterials.Emissive(owned, "DeptDownlight", WarmWhite, 1.6f),
                // 主走道的光帶：第一版 1.6 過曝成兩條白線，降到看得出是暖白的燈面
                LightLine = ApartmentMaterials.Emissive(owned, "DeptLightLine", WarmWhite, 0.85f),
                Cove = ApartmentMaterials.Emissive(owned, "DeptCove", new Color(1f, 0.90f, 0.76f), 1.15f),
                // 書架的燈條：第一版 1.7 看起來是白色的，降下來才看得出是暖色
                ShelfGlow = ApartmentMaterials.Emissive(owned, "DeptShelfGlow", WarmBook, 0.95f),
                HeaderGlow = ApartmentMaterials.Emissive(owned, "DeptHeaderGlow", new Color(1f, 0.95f, 0.88f), 0.85f),
                PendantShade = ApartmentMaterials.Lit(owned, "DeptPendantShade", new Color(0.95f, 0.88f, 0.84f), 0.55f),
                PendantGlow = ApartmentMaterials.Emissive(owned, "DeptPendantGlow", new Color(1f, 0.88f, 0.70f), 1.6f),
                LampShade = ApartmentMaterials.Emissive(owned, "DeptLampShade", new Color(1f, 0.80f, 0.56f), 1.1f),
                SignPanel = ApartmentMaterials.Emissive(owned, "DeptSignPanel", new Color(1f, 0.97f, 0.92f), 0.9f),

                EscStep = ApartmentMaterials.Lit(owned, "DeptEscStep", new Color(0.40f, 0.41f, 0.43f), 0.45f, 0.30f, hairline, new Vector2(1f / 0.1f, 1f / 0.4f)),
                EscYellow = ApartmentMaterials.Lit(owned, "DeptEscYellow", new Color(0.92f, 0.72f, 0.12f), 0.40f),
                EscPlate = ApartmentMaterials.Lit(owned, "DeptEscPlate", new Color(0.70f, 0.70f, 0.71f), 0.50f, 0.45f, hairline, hairlineTiling),
                EscHandrail = ApartmentMaterials.Lit(owned, "DeptEscHandrail", new Color(0.05f, 0.05f, 0.055f), 0.60f),
                EscGlass = ApartmentMaterials.Glass(owned, "DeptEscGlass", new Color(0.06f, 0.07f, 0.07f, 0.12f), 0.95f, reflectEnvironment: false, lightHighlights: false),
                EscSkirt = ApartmentMaterials.Lit(owned, "DeptEscSkirt", new Color(0.30f, 0.31f, 0.33f), 0.50f, 0.3f),
                // 電扶梯井的牆：淺灰的石材板（60 × 60 的大板，和樓層的白牆分開）
                ShaftWall = ApartmentMaterials.Lit(owned, "DeptShaftWall", new Color(0.86f, 0.84f, 0.80f), 0.35f, 0f, tiles, new Vector2(1f / 1.2f, 1f / 1.2f)),
                LowerFloor = ApartmentMaterials.Lit(owned, "DeptLowerFloor", new Color(0.78f, 0.75f, 0.70f), 0.55f, 0f, tiles, new Vector2(1f / 1.2f, 1f / 1.2f)),
                LowerGlow = ApartmentMaterials.Emissive(owned, "DeptLowerGlow", WarmWhite, 1.3f),
                DoorGlass = ApartmentMaterials.Glass(owned, "DeptDoorGlass", new Color(0.05f, 0.06f, 0.06f, 0.14f), 0.95f, reflectEnvironment: false, lightHighlights: false),
                NextShopDark = ApartmentMaterials.Lit(owned, "DeptNextShopDark", new Color(0.22f, 0.20f, 0.19f), 0.20f),
                NextShopGlow = ApartmentMaterials.Emissive(owned, "DeptNextShopGlow", new Color(1f, 0.90f, 0.78f), 0.45f),
            };
            m.GraphicWall = ApartmentMaterials.Emissive(owned, "DeptGraphicWall", Color.white, 0.55f, DepartmentStoreTextures.GraphicWall(owned), null, Color.white);
            return m;
        }

        /// <summary>不投影子的材質：發光的燈面、玻璃、半透明的東西、吊燈的燈罩（燈在天花板附近，燈罩的影子會變成一大塊黑）。</summary>
        public Material[] NoShadowMaterials => new[]
        {
            Downlight, LightLine, Cove, ShelfGlow, HeaderGlow, PendantShade, PendantGlow, LampShade, SignPanel, ShowcaseGlass, GlassStreak, ShowcaseLed,
            GoodsGlass, EscGlass, DoorGlass, LowerGlow, NextShopGlow, GraphicWall,
        };
    }
}
