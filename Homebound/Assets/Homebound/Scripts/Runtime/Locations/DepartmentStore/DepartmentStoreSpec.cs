using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 百貨的禮品樓層（地點 department_store）的尺寸與配置：車站共構的百貨公司裡的一層，賣禮品、雜貨、書和甜點，室內、晚上（下班後）或星期六。
    /// 20 × 16 公尺的樓層：南邊中間是上來的電扶梯（只做外觀，不能搭），從電扶梯口往北是 2.5 公尺寬的主走道，走到底是隔壁店（關著）的入口；
    /// 主走道西邊是禮品區（中島展示台、靠牆的陳列架、主題展示桌）和西北角的收銀、包裝櫃檯；東南是甜點櫃（冷藏展示櫃、後面的工作台）；
    /// 東北是書店角（書架、平台、兩張單人扶手椅）。三個區用地板的材質和天花板的造型分開。
    /// <para>
    /// 數字後面註明來源（2026-12-10 查；詳細的出處和原文在工具資料夾的 results/reference.md）。「查過」是讀過原文，「推估」是沒有查到可靠來源。
    /// [F1] 廣島市火災預防條例 第 50 條（百貨店等的避難通路）解說：售場 300 m² 以上的主要避難通路寬 1.6 m 以上；店舖總面積 2 萬 m² 以上的指導基準 2.5 m 以上；
    ///      售場 600 m² 以上另外要有寬 1.2 m 以上的補助避難通路（查過）。
    /// [J1] J-Net21（中小機構）陳列的黃金區：女性 0.6–1.5 m，1.8 m 以上、0.3 m 以下不好拿；縱向陳列一組至少 0.9 m 寬（查過）。
    /// [G1] 店舖的貢多拉棚 W900／1200 × D560 × H1500（或 1800、2100），event21 DIS-261／262；單面款 W900 × D450 × H1500（DIS-266）（查過）。
    /// [G2] 木製貢多拉的棚板深 350 mm、25 mm 間隔可調（愛知ディスプレイ製作所）（查過）。
    /// [E1] 三菱電機的電扶梯型錄：S1000 形 踏板寬 1004 mm、30 度、電扶梯寬 1550、扶手中心間 1240、裙板寬 1008、乘降口的水平段 3 階、30 m/min（查過）。
    /// [S1] JCM 的對面冷藏展示櫃 RITS-126T（圓弧玻璃）：900 × 680 × 1215 mm、LED 照明（查過）。
    /// [R1] 收銀檯的商品（アール・エフ・ヤマカワ）：600 × 600 × 1000 mm（查過）。
    /// [L1] Panasonic 的店舖照明規劃：量販店書籍、文具 700 lx、婦人服 500 lx（床上 1 m）（查過）。
    /// </para>
    /// 座標：南牆（電扶梯口那一面）的室內面是 z = 0，往北是 +Z；樓層的中線（主走道的中心）是 x = 0，西是 −X；地板 y = 0。
    /// 家具的佔地（<see cref="Footprint"/>）同時決定碰撞體和可走範圍要扣掉的長方形，兩者不會對不上。
    /// </summary>
    public static class DepartmentStoreSpec
    {
        // ---- 介面：這些名稱是合約，流程的程式照這些名稱來找 ----

        public const string LocationId = "department_store";
        public const string DisplayName = "百貨的禮品樓層";
        /// <summary>她的出生點：start 旁邊並肩（兩個人是一起上來的）。一定排在其他 heroine_* 前面（沒指定時她用第一個）。</summary>
        public const string HeroineStartSpawnId = "heroine_start";
        /// <summary>書店角兩張扶手椅前面的站立位置：兩張椅子離它都在 1.0 公尺內，背景人物不會坐那兩張（見 <see cref="HeroineBooksSpot"/>）。</summary>
        public const string HeroineBooksSpawnId = "heroine_books";
        /// <summary>書店角的兩張單人扶手椅（SeatSpot 的物件名稱）。</summary>
        public const string HeroineBookSeatName = "book_seat_heroine";
        public const string PlayerBookSeatName = "book_seat_player";
        /// <summary>其他座位的物件名稱（和其他地點一樣）。</summary>
        public const string SeatObjectName = "座位";
        /// <summary>活動點的 id（STORY-DATA.md 第 9 節的表，一個字都不能改）和給人看的名稱。</summary>
        public const string GiftActivityId = "gift_corner";
        public const string BookActivityId = "book_corner";
        public const string SweetsActivityId = "sweets_counter";
        public const string GiftActivityName = "禮品區";
        public const string BookActivityName = "書店角";
        public const string SweetsActivityName = "甜點櫃";
        /// <summary>收銀檯面上放商品的位置（空的 Transform，在托盤上；forward 朝客人那一側）。</summary>
        public const string CheckoutSpotName = "checkout_spot";
        /// <summary>可以被拿起來的商品位置：空的 Transform，都在這個群組底下，名稱 item_slot_01 … item_slot_24。</summary>
        public const string ItemSlotsGroupName = "ItemSlots";
        /// <summary>通用的商品模型：藏起來的群組，名稱 item_model_&lt;種類&gt;。</summary>
        public const string ItemModelsGroupName = "ItemModels";
        public const string ItemModelPrefix = "item_model_";

        public static string ItemSlotName(int number) => $"item_slot_{number:00}";

        /// <summary>
        /// 商品模型的種類（交辦列的十三種；書有兩種厚度，所以一共 14 個模型）。名稱照 <c>item_model_&lt;種類&gt;</c>，之後內容的清單照這些名稱對應。
        /// </summary>
        public static readonly string[] ItemModelKinds =
        {
            "mug", "tea_tin", "scarf", "handkerchief", "small_plant", "candle", "notebook", "pen_box",
            "book_thin", "book_thick", "chocolate_box", "cookie_tin", "glass_ornament", "umbrella",
        };

        // ---- 樓層 ----

        /// <summary>樓層 20 × 16 公尺（交辦指定約 20 × 16）：320 m²。</summary>
        public const float Width = 20.0f;
        public const float HalfWidth = Width / 2f;
        public const float Depth = 16.0f;
        /// <summary>天花板高 3.2 公尺（推估：百貨售場常見 3 公尺上下，主走道和禮品區最高）。</summary>
        public const float CeilingHeight = 3.20f;
        /// <summary>禮品區中間挑高的天花板（凹進去的方格，四周是間接照明）：3.45 公尺（推估）。</summary>
        public const float GiftCofferHeight = 3.45f;
        /// <summary>書店角的木格柵天花板：2.95 公尺（推估），上面的天花板漆成深色，格柵之間是暖色的崁燈。</summary>
        public const float BookSlatCeilingHeight = 2.95f;
        /// <summary>甜點櫃上方降下來的天花板（下緣 2.75 公尺，推估），底下吊三盞小吊燈。</summary>
        public const float SweetsBulkheadHeight = 2.75f;
        /// <summary>外牆的厚度（推估）。</summary>
        public const float WallThickness = 0.20f;

        // ---- 主走道（交辦：淨寬至少 1.8 公尺） ----

        /// <summary>
        /// 主走道淨寬 2.5 公尺：[F1] 店舖總面積 2 萬 m² 以上的主要避難通路 2.5 m 以上（車站共構的百貨公司是這個規模）。
        /// 交辦要求至少 1.8；兩側最近的實心物件之間另外由 <see cref="MainAisleClearWidth"/> 量。
        /// </summary>
        public const float MainAisleWidth = 2.50f;
        public const float MainAisleHalfWidth = MainAisleWidth / 2f;
        /// <summary>其他走道的最小淨寬 1.2 公尺（[F1] 補助避難通路）；交辦的走道淨寬下限是 0.9。</summary>
        public const float SubAisleMinWidth = 1.20f;
        /// <summary>從甜點櫃、書店角往主走道的橫向走道（z 範圍）。</summary>
        public const float CrossAisleSouthZ = 6.25f;
        public const float CrossAisleNorthZ = 7.85f;

        // ---- 電扶梯（南牆中間，只做上來的那一段的外觀，不能搭） ----

        /// <summary>南牆上電扶梯口的開口：寬 2.6 公尺、高 2.6 公尺（上面是樑），開口裡面是電扶梯的井（推估）。</summary>
        public const float EscalatorOpeningHalfWidth = 1.30f;
        public const float EscalatorOpeningHeight = 2.60f;
        /// <summary>[E1] S1000 形：電扶梯寬 1.55、扶手中心間 1.24、裙板之間 1.008、踏板 1.0、傾斜 30 度。</summary>
        public const float EscalatorWidth = 1.55f;
        public const float EscalatorHandrailSpan = 1.24f;
        public const float EscalatorSkirtSpan = 1.008f;
        public const float EscalatorStepWidth = 1.00f;
        public const float EscalatorAngle = 30f;
        /// <summary>[E1] 30 m/min = 0.5 m/s。</summary>
        public const float EscalatorSpeed = 0.5f;
        /// <summary>踏板深、沿路線的節距 0.40 公尺（同月台的電扶梯，推估）。</summary>
        public const float EscalatorStepPitch = 0.40f;
        public const float EscalatorRiserHeight = 0.21f;
        public const float EscalatorTreadLift = 0.012f;
        /// <summary>樓層的高度差（階高）4.6 公尺（推估：百貨公司常見 4.5–5.5 公尺）：電扶梯下面那一層的地板在 y = −4.6。</summary>
        public const float FloorToFloor = 4.60f;
        /// <summary>上端梳齒板的齒尖（踏板鑽進去的地方）：牆面往井裡 0.55 公尺；從這裡到樓層的地板是不鏽鋼的乘降板。</summary>
        public const float EscalatorUpperCombZ = -0.55f;
        /// <summary>
        /// 梳齒板到斜段延長線的轉折點 1.9 公尺：扣掉上端過渡圓弧（半徑 1.8）的切線長，水平段約 1.4 公尺 ≈ 3.5 階（[E1] 乘降口的水平段 3 階）。下端同樣。
        /// </summary>
        public const float EscalatorFlatToCorner = 1.90f;
        public const float EscalatorUpperRadius = 1.8f;
        public const float EscalatorLowerRadius = 1.2f;
        /// <summary>扶手帶的中心線比踏板前緣線高 0.98 公尺（推估：常見 0.9–1.1，同月台）；兩端繞成半徑 0.42 公尺的半圓。</summary>
        public const float EscalatorHandrailHeight = 0.98f;
        public const float EscalatorNewelRadius = 0.42f;
        /// <summary>上端扶手半圓的圓心（在梳齒板前面 0.10 公尺）：半圓的最前端在 z = −0.03，不超出南牆的牆面。</summary>
        public const float EscalatorUpperNewelZ = EscalatorUpperCombZ + 0.10f;
        public static float EscalatorUpperCornerZ => EscalatorUpperCombZ - EscalatorFlatToCorner;
        public static float EscalatorLowerCornerZ => EscalatorUpperCornerZ - FloorToFloor / Mathf.Tan(EscalatorAngle * Mathf.Deg2Rad);
        public static float EscalatorLowerCombZ => EscalatorLowerCornerZ - EscalatorFlatToCorner;
        public static float EscalatorLowerNewelZ => EscalatorLowerCombZ - 0.10f;
        /// <summary>電扶梯井（南牆外）的盡頭：下端的乘降板再過去 1.2 公尺。</summary>
        public static float EscalatorShaftEndZ => EscalatorLowerCombZ - 1.2f;
        /// <summary>樓板的厚度（含天花板裡面的空間，推估）：井的開口在 <see cref="EscalatorWellEndZ"/> 結束，再過去是下一層的天花板。</summary>
        public const float SlabDepth = 0.60f;
        /// <summary>樓板開口的盡頭：踏板前緣線在樓板下面 2.3 公尺的地方（人站在踏板上頭不會撞到樓板）。</summary>
        public static float EscalatorWellEndZ => EscalatorUpperCornerZ - (SlabDepth + 2.3f) / Mathf.Tan(EscalatorAngle * Mathf.Deg2Rad);
        /// <summary>井裡在樓層高度的地板（電扶梯兩側和乘降板周圍）延伸到 z = −1.2，再過去是井，邊上有玻璃欄杆。</summary>
        public const float EscalatorLandingEndZ = -1.20f;

        /// <summary>電扶梯踏板前緣走的路線（給 <see cref="StationEscalator"/>；s = 0 那一階整個藏在下端的乘降板底下）。</summary>
        public static EscalatorPath CreateEscalatorPath()
        {
            return new EscalatorPath(EscalatorLowerCombZ - EscalatorStepPitch, -FloorToFloor + EscalatorTreadLift, EscalatorTreadLift,
                EscalatorLowerCornerZ, EscalatorAngle, EscalatorLowerRadius, EscalatorUpperRadius);
        }

        // ---- 出生點 ----

        /// <summary>start：電扶梯口（南牆的牆面）往裡 1.0 公尺、主走道的中線上，面向樓層（+Z，背對電扶梯）。</summary>
        public static readonly Vector3 StartSpot = new Vector3(0f, 0f, 1.00f);
        public const float StartYaw = 0f;
        /// <summary>「離開」的按壓目標（由流程放，這裡只記數字給測試用）：start 正後方 1.0 公尺、高 1.2 公尺，1.4 × 2.4 × 0.4。正好在電扶梯的乘降板上。</summary>
        public const float ExitBehindStart = 1.0f;
        public const float ExitHeight = 1.2f;
        public static readonly Vector3 ExitSize = new Vector3(1.4f, 2.4f, 0.4f);
        public static Vector3 ExitCenter => StartSpot - Quaternion.Euler(0f, StartYaw, 0f) * Vector3.forward * ExitBehindStart + Vector3.up * ExitHeight;
        /// <summary>heroine_start：start 的右手邊 0.8 公尺（VENUE8：並肩、相距 0.7–0.9、面向同一邊）。</summary>
        public const float HeroineStartSide = 0.80f;
        public static Vector3 HeroineStartSpot => StartSpot + Quaternion.Euler(0f, StartYaw, 0f) * Vector3.right * HeroineStartSide;
        public const float HeroineStartYaw = StartYaw;

        // ---- 可走範圍 ----

        /// <summary>可走範圍和家具之間留的距離：頭的半徑 0.12 公尺再加 3 公分（同咖啡廳）。</summary>
        public const float FurnitureClearance = 0.15f;
        /// <summary>玩家中心和牆保持的距離。</summary>
        public const float WallMargin = 0.20f;
        /// <summary>玩家中心和南牆（電扶梯口）保持的距離：「離開」的按壓目標從牆面往樓層伸出 0.2 公尺，鏡頭不能進到它裡面。</summary>
        public const float EntryWallMargin = 0.35f;

        /// <summary>家具在地板上佔的長方形（x、z 範圍）、高度、和可走範圍之間要留的距離。</summary>
        public readonly struct Footprint
        {
            public readonly string Name;
            public readonly float XMin;
            public readonly float XMax;
            public readonly float ZMin;
            public readonly float ZMax;
            public readonly float Height;
            public readonly float Clearance;

            public Footprint(string name, float xMin, float xMax, float zMin, float zMax, float height, float clearance = FurnitureClearance)
            {
                Name = name;
                XMin = Mathf.Min(xMin, xMax);
                XMax = Mathf.Max(xMin, xMax);
                ZMin = Mathf.Min(zMin, zMax);
                ZMax = Mathf.Max(zMin, zMax);
                Height = height;
                Clearance = clearance;
            }

            public float SizeX => XMax - XMin;
            public float SizeZ => ZMax - ZMin;
            public float CenterX => (XMin + XMax) / 2f;
            public float CenterZ => (ZMin + ZMax) / 2f;
            public Vector3 Center => new Vector3(CenterX, Height / 2f, CenterZ);
            public Vector3 Size => new Vector3(SizeX, Height, SizeZ);
            public Rect Area => Rect.MinMaxRect(XMin, ZMin, XMax, ZMax);
            /// <summary>可走範圍要扣掉的長方形（往外加上 <see cref="Clearance"/>）。</summary>
            public Rect Blocked => Rect.MinMaxRect(XMin - Clearance, ZMin - Clearance, XMax + Clearance, ZMax + Clearance);

            /// <summary>水平方向上，一個點到這塊佔地的距離（在裡面是 0）。</summary>
            public float DistanceTo(Vector3 p)
            {
                float dx = Mathf.Max(Mathf.Max(XMin - p.x, 0f), p.x - XMax);
                float dz = Mathf.Max(Mathf.Max(ZMin - p.z, 0f), p.z - ZMax);
                return Mathf.Sqrt(dx * dx + dz * dz);
            }

            public bool Overlaps(Footprint other)
            {
                return XMin < other.XMax - 1e-4f && other.XMin < XMax - 1e-4f && ZMin < other.ZMax - 1e-4f && other.ZMin < ZMax - 1e-4f;
            }
        }

        /// <summary>圓形的東西（主題展示桌、盆栽、邊桌、落地燈）：中心、半徑、高度。</summary>
        public readonly struct RoundFootprint
        {
            public readonly string Name;
            public readonly Vector3 Center;
            public readonly float Radius;
            public readonly float Height;

            public RoundFootprint(string name, Vector3 center, float radius, float height)
            {
                Name = name;
                Center = new Vector3(center.x, 0f, center.z);
                Radius = radius;
                Height = height;
            }

            public float BlockedRadius => Radius + FurnitureClearance;
            public float DistanceTo(Vector3 p) => Mathf.Max(0f, new Vector2(p.x - Center.x, p.z - Center.z).magnitude - Radius);
        }

        // ---- 禮品區（主走道的西邊） ----

        /// <summary>靠牆的陳列架：深 0.45、高 2.1（[G1] D450–560、H1800–2100），上面一條發光的頂板到 2.4；一格寬約 1.2（推估）。棚板在 0.45、0.78、1.10、1.42、1.74。</summary>
        public const float GiftShelfDepth = 0.45f;
        public const float GiftShelfHeight = 2.10f;
        public const float GiftShelfHeaderTop = 2.40f;
        public static readonly float[] GiftShelfBoards = { 0.12f, 0.45f, 0.78f, 1.10f, 1.42f, 1.74f };
        public static readonly Footprint GiftWallSouth = new Footprint("南牆的陳列架", -9.55f, -2.35f, 0f, GiftShelfDepth, GiftShelfHeight);
        /// <summary>西牆的陳列架分兩段，中間是一面發光的裝飾牆（抽象的色塊，沒有字）。</summary>
        public static readonly Footprint GiftWallWestA = new Footprint("西牆的陳列架（南段）", -HalfWidth, -HalfWidth + GiftShelfDepth, GiftShelfDepth, 6.85f, GiftShelfHeight);
        public static readonly Footprint GiftWallWestB = new Footprint("西牆的陳列架（北段）", -HalfWidth, -HalfWidth + GiftShelfDepth, 8.15f, 14.95f, GiftShelfHeight);
        public static readonly Footprint GiftWallNorth = new Footprint("北牆的陳列架", -8.95f, -6.90f, Depth - GiftShelfDepth, Depth, GiftShelfHeight);
        /// <summary>西牆中間的裝飾牆（發光的抽象色塊）：z 範圍；前面一座矮台，上面擺三件陶器的擺設。</summary>
        public const float GiftNicheZMin = 6.85f;
        public const float GiftNicheZMax = 8.15f;
        public static readonly Footprint GiftNichePlinth = new Footprint("裝飾牆前的矮台", -HalfWidth, -HalfWidth + GiftShelfDepth, GiftNicheZMin + 0.10f, GiftNicheZMax - 0.10f, 0.45f);

        /// <summary>
        /// 中島展示台（兩層）：2.4 × 1.2 公尺，下層 0.76（陳列桌常見的 30"），中間一塊 1.2 × 0.5 的上層 1.00（推估）；
        /// 兩層都在黃金區 0.6–1.5 m 裡 [J1]。四座排成兩排，台和台之間 1.2 公尺以上 [F1]。
        /// </summary>
        public const float IslandLength = 2.40f;
        public const float IslandWidth = 1.20f;
        public const float IslandLowTop = 0.76f;
        public const float IslandHighTop = 1.00f;
        public const float IslandRiserLength = 1.20f;
        public const float IslandRiserWidth = 0.50f;
        public static readonly Vector3[] IslandCenters =
        {
            new Vector3(-6.90f, 0f, 3.00f), new Vector3(-3.30f, 0f, 3.00f),
            new Vector3(-6.90f, 0f, 9.80f), new Vector3(-3.30f, 0f, 9.80f),
        };
        public static Footprint IslandFootprint(int i) => new Footprint("中島展示台", IslandCenters[i].x - IslandLength / 2f, IslandCenters[i].x + IslandLength / 2f,
            IslandCenters[i].z - IslandWidth / 2f, IslandCenters[i].z + IslandWidth / 2f, IslandHighTop);

        /// <summary>
        /// 主題展示桌（gift_corner 那一座）：圓形三層，直徑 1.8，桌面 0.72／0.90／1.08（推估），靠主走道、從電扶梯口一眼看得到。
        /// </summary>
        public static readonly RoundFootprint FeatureTable = new RoundFootprint("主題展示桌", new Vector3(-4.20f, 0f, 6.30f), 0.90f, 1.08f);
        public static readonly float[] FeatureTierRadii = { 0.90f, 0.60f, 0.30f };
        public static readonly float[] FeatureTierTops = { 0.72f, 0.90f, 1.08f };

        /// <summary>
        /// 低的雙面貢多拉：0.9 × 2.4 × 1.35（[G1] 的 H1500 再低一點，站著看得過去），南北向、在西牆和主題展示桌的正中間，兩側走道各 1.78 公尺。
        /// </summary>
        public static readonly Footprint LowGondola = new Footprint("雙面陳列架", -7.775f, -6.875f, 5.10f, 7.80f, 1.35f);
        /// <summary>雙面陳列架北端的端架（掛傘的橫桿，從 z 7.50 到 7.80）。</summary>
        public const float LowGondolaBodyZMax = 7.50f;
        public static readonly float[] LowGondolaBoards = { 0.10f, 0.45f, 0.80f, 1.12f };

        // ---- 收銀、包裝櫃檯（禮品區的西北角） ----

        /// <summary>
        /// 收銀、包裝的櫃檯：長 4.65、深 0.65、高 0.92（[R1] 收銀檯 H1000；這裡兼包裝台，取 0.92，推估）。東段（靠主走道）收銀，西段包裝；
        /// 後面 1.35 公尺的店員走道，再後面靠北牆是後櫃（深 0.6、高 0.85）和牆上的包裝紙捲、緞帶架。兩端是同高的側櫃，客人進不去。
        /// </summary>
        public const float CounterHeight = 0.92f;
        public const float BackCounterHeight = 0.85f;
        public static readonly Footprint ServiceCounter = new Footprint("收銀包裝櫃檯", -6.75f, -2.10f, 13.40f, 14.05f, CounterHeight);
        public static readonly Footprint ServiceSideWest = new Footprint("櫃檯的西側", -6.90f, -6.75f, 13.40f, Depth, CounterHeight);
        public static readonly Footprint ServiceSideEast = new Footprint("櫃檯的東側", -2.10f, -1.95f, 13.40f, Depth, CounterHeight);
        public static readonly Footprint ServiceBackCounter = new Footprint("後櫃", -6.75f, -2.10f, 15.40f, Depth, BackCounterHeight);
        /// <summary>收銀的那一段（東段）和包裝的那一段（西段）的分界。</summary>
        public const float CheckoutWestX = -4.20f;
        /// <summary>收銀檯面上放商品的托盤（0.36 × 0.26，推估）和 checkout_spot：托盤的中心，forward 朝南（客人那一側）。</summary>
        public static readonly Vector3 CheckoutTrayCenter = new Vector3(-2.85f, CounterHeight, 13.66f);
        public static readonly Vector2 CheckoutTraySize = new Vector2(0.36f, 0.26f);
        public const float CheckoutTrayThickness = 0.014f;
        public static Vector3 CheckoutSpot => CheckoutTrayCenter + Vector3.up * CheckoutTrayThickness;

        // ---- 隔壁店（北牆、主走道的盡頭） ----

        /// <summary>北牆上隔壁店的入口（關著，之後服飾店可以接）：寬 3.0、高 2.7，往牆裡凹 0.5，裡面是關著的玻璃門和暗暗的店（推估）。上面的招牌位置是空白的燈箱。</summary>
        public const float NextShopHalfWidth = 1.50f;
        public const float NextShopHeight = 2.70f;
        public const float NextShopRecess = 0.50f;
        public const float NextShopRoomDepth = 4.50f;
        public const float NextShopRoomHalfWidth = 3.00f;

        // ---- 甜點櫃（東南） ----

        /// <summary>
        /// 冷藏展示櫃（對面式、前面圓弧玻璃）：長 3.6（兩台 1.8 連在一起）、深 0.75、高 1.20（[S1] 680 × 1215，推估成兩台）。面向主走道（西），
        /// 客人站在櫃子前面；櫃子後面是 1.0 公尺的工作走道和工作台（深 0.65、高 0.85，推估）。兩端是收銀台和包裝台，客人進不去。
        /// </summary>
        public const float ShowcaseHeight = 1.20f;
        public const float ShowcaseFrontX = 2.70f;
        public const float ShowcaseDepth = 0.75f;
        public static readonly Footprint Showcase = new Footprint("冷藏展示櫃", ShowcaseFrontX, ShowcaseFrontX + ShowcaseDepth, 1.60f, 5.20f, ShowcaseHeight);
        public static readonly Footprint SweetsRegister = new Footprint("甜點櫃的收銀台", ShowcaseFrontX, 4.45f, 0f, 1.60f, 1.00f);
        public static readonly Footprint SweetsPacking = new Footprint("甜點櫃的包裝台", ShowcaseFrontX, 4.45f, 5.20f, 5.80f, 1.00f);
        public static readonly Footprint SweetsWorkTable = new Footprint("甜點櫃的工作台", 4.45f, 5.10f, 0f, 5.80f, 0.85f);
        /// <summary>工作台後面的隔牆（到天花板）和後場的牆：後場（x 5.25–10、z 0–5.65）不能進去，牆上有一扇關著的員工門。</summary>
        public static readonly Footprint SweetsPartition = new Footprint("後場的隔牆", 5.10f, 5.25f, 0f, 5.80f, CeilingHeight);
        public static readonly Footprint BackRoomWall = new Footprint("後場的牆", 5.25f, HalfWidth, 5.65f, 5.80f, CeilingHeight);
        /// <summary>面向橫向走道的兩座陳列架：烘焙點心（高 1.6）、禮盒（高 1.8），深 0.45（[G1]）。</summary>
        public static readonly Footprint SweetsShelfA = new Footprint("烘焙點心的陳列架", ShowcaseFrontX, 5.25f, 5.80f, CrossAisleSouthZ, 1.60f);
        public static readonly Footprint SweetsShelfB = new Footprint("禮盒的陳列架", 5.25f, 8.70f, 5.80f, CrossAisleSouthZ, 1.80f);
        public static readonly float[] SweetsShelfBoards = { 0.12f, 0.50f, 0.85f, 1.18f, 1.50f };
        /// <summary>員工門（關著、沒有字）：在後場的牆上、禮盒架的東邊。</summary>
        public const float StaffDoorXMin = 8.90f;
        public const float StaffDoorXMax = 9.80f;
        public const float StaffDoorHeight = 2.10f;
        /// <summary>甜點櫃整塊（展示櫃、工作走道、工作台、後場、兩座陳列架）：可走範圍一起扣掉。</summary>
        public static readonly Footprint SweetsBlock = new Footprint("甜點櫃", ShowcaseFrontX, HalfWidth, 0f, CrossAisleSouthZ, CeilingHeight);
        /// <summary>展示櫃後面的工作走道（客人進不去）。</summary>
        public static readonly Rect SweetsStaffAisle = Rect.MinMaxRect(ShowcaseFrontX + ShowcaseDepth, 1.60f, 4.45f, 5.20f);

        // ---- 書店角（東北） ----

        /// <summary>
        /// 靠牆的書架：深 0.35、高 2.1，一格寬約 0.9（推估：家用書架 D290、H1810，書店的牆面書架做高一點；間口 0.9 m [J1]），七層：
        /// 最下面一層和腰的高度（0.78）各有一條往外斜的面陳台（書的封面朝外），棚板之間 0.27–0.30（四六判 188 mm 的書放得下）。
        /// 每一層的下面有暖色的燈條（發光材質）。
        /// </summary>
        public const float BookShelfDepth = 0.35f;
        public const float BookShelfHeight = 2.10f;
        public static readonly float[] BookShelfBoards = { 0.10f, 0.40f, 0.70f, 0.98f, 1.26f, 1.54f, 1.82f };
        public static readonly Footprint BookWallNorth = new Footprint("北牆的書架", 2.30f, HalfWidth - BookShelfDepth, Depth - BookShelfDepth, Depth, BookShelfHeight);
        public static readonly Footprint BookWallEast = new Footprint("東牆的書架", HalfWidth - BookShelfDepth, HalfWidth, 11.15f, Depth, BookShelfHeight);
        /// <summary>兩座雙面的書架（島）：1.8 × 0.6 × 1.5（推估：站著看得過去），棚板 0.12、0.42、0.72、1.02、1.30。</summary>
        public const float BookIslandHeight = 1.50f;
        public static readonly float[] BookIslandBoards = { 0.12f, 0.42f, 0.72f, 1.02f, 1.30f };
        public static readonly Footprint BookIslandA = new Footprint("書架（島，西）", 3.40f, 5.20f, 13.00f, 13.60f, BookIslandHeight);
        public static readonly Footprint BookIslandB = new Footprint("書架（島，東）", 6.40f, 8.20f, 13.00f, 13.60f, BookIslandHeight);
        /// <summary>平台（攤開陳列的書）：1.8 × 0.9 × 0.72（推估：陳列桌 30"），書平放成一疊一疊，幾本攤開在小書架上。</summary>
        public static readonly Footprint FlatTable = new Footprint("平台", 3.40f, 5.20f, 9.10f, 10.00f, 0.72f);

        // ---- 座位（座面 0.46 = TrainCarSpec.SeatSurfaceHeight；座墊深 0.44） ----

        public const float SeatHeight = TrainCarSpec.SeatSurfaceHeight;
        /// <summary>座墊深 0.44（LOCATION.md：0.40–0.46）。</summary>
        public const float SeatDepth = 0.44f;
        /// <summary>坐姿的髖關節離靠背約 0.13（TrainCarSpec.HipsFromBackrest）：0.44 ÷ 2 − 0.13 = 0.09，符合 0.09 ≤ 0.332 − 0.22。</summary>
        public const float SeatHipsBackOffset = SeatDepth / 2f - TrainCarSpec.HipsFromBackrest;
        public const float SeatCushionThickness = 0.10f;

        /// <summary>
        /// 單人扶手椅（書店角，推估）：外形寬 0.66（沿著東牆）× 深 0.72，座墊 0.50 × 0.44 × 0.10，扶手高 0.60、椅背到 0.84。
        /// 四支細腳往內縮（座墊前緣底下沒有東西比前緣突出）。
        /// </summary>
        public const float ArmchairWidth = 0.66f;
        public const float ArmchairDepth = 0.72f;
        public const float ArmchairSeatWidth = 0.50f;
        public const float ArmchairArmTop = 0.60f;
        public const float ArmchairBackTop = 0.84f;
        /// <summary>兩張扶手椅背靠東牆、面向西（書店角裡面），中間一張小圓邊桌；椅子的後緣離牆 0.25。</summary>
        public const float ArmchairBackX = 9.75f;
        public const float ArmchairFrontX = ArmchairBackX - ArmchairDepth;
        public static float ArmchairSeatCenterX => ArmchairFrontX + 0.02f + SeatDepth / 2f;
        public const float PlayerArmchairZ = 8.70f;
        public const float HeroineArmchairZ = 9.90f;
        public static readonly RoundFootprint SideTable = new RoundFootprint("邊桌", new Vector3(9.30f, 0f, (PlayerArmchairZ + HeroineArmchairZ) / 2f), 0.21f, 0.50f);
        public static readonly RoundFootprint FloorLamp = new RoundFootprint("落地燈", new Vector3(9.55f, 0f, 10.62f), 0.17f, 1.55f);
        public static Footprint ArmchairFootprint(float z, string name) => new Footprint(name, ArmchairFrontX, ArmchairBackX, z - ArmchairWidth / 2f, z + ArmchairWidth / 2f, ArmchairBackTop);
        /// <summary>扶手椅站起來：往前 0.45，再往外側（玩家那張往南、她那張往北）0.55——兩張椅子中間的前面留給她站（heroine_books）。</summary>
        public const float ArmchairStandForward = 0.45f;
        public const float ArmchairStandSide = 0.55f;
        /// <summary>
        /// heroine_books：兩張扶手椅前面的正中間，面向東（椅子）。兩張椅子的座墊中心離它 0.94 公尺（合約 1.0 以內；背景人物不坐 1.2 公尺內的座位），
        /// 兩張椅子站起來的位置離它 1.1 公尺以上（她的走路範圍 0.6）。
        /// </summary>
        public static Vector3 HeroineBooksSpot => new Vector3(8.55f, 0f, (PlayerArmchairZ + HeroineArmchairZ) / 2f);
        public const float HeroineBooksYaw = 90f;

        /// <summary>書店角的長凳（沒有靠背，兩人座，背景人物坐著翻書）：1.2 × 0.45，面向北邊的書架（推估）。</summary>
        public static readonly Footprint ReadingBench = new Footprint("書店角的長凳", 5.60f, 6.80f, 10.90f, 10.90f + SeatDepth + 0.01f, SeatHeight);
        /// <summary>主走道旁的長椅（四人座、有靠背，面向主走道）：2.4 × 0.60（座墊深 0.44 + 靠背 0.16，推估）。</summary>
        public static readonly Footprint AisleBench = new Footprint("長椅", 1.55f, 2.15f, 8.30f, 10.70f, 0.82f);
        public const int AisleBenchSeats = 4;

        /// <summary>一個座位：座墊中心正下方的地板（SitPosition）、面向、站起來的位置、座墊的寬。</summary>
        public readonly struct Seat
        {
            public readonly string Name;
            public readonly Vector3 Center;
            public readonly Vector3 Facing;
            public readonly float StandOffset;
            public readonly float StandSideOffset;
            public readonly float Width;
            public readonly bool HasBack;

            public Seat(string name, Vector3 center, Vector3 facing, float standOffset, float standSideOffset, float width, bool hasBack)
            {
                Name = name;
                Center = new Vector3(center.x, 0f, center.z);
                Facing = facing.normalized;
                StandOffset = standOffset;
                StandSideOffset = standSideOffset;
                Width = width;
                HasBack = hasBack;
            }

            public Vector3 Right => Vector3.Cross(Vector3.up, Facing);
            public Vector3 SitPosition => Center;
            public Vector3 StandPosition => Center + Facing * StandOffset + Right * StandSideOffset;
            public Vector3 CushionCenter => new Vector3(Center.x, SeatHeight - SeatCushionThickness / 2f, Center.z);
            /// <summary>沒有靠背的長凳坐在座墊正中間；有靠背的座位臀部往後 <see cref="SeatHipsBackOffset"/>。</summary>
            public float HipsBackOffset => HasBack ? SeatHipsBackOffset : 0f;
        }

        public static readonly Seat[] Seats = BuildSeats();

        static Seat[] BuildSeats()
        {
            var list = new List<Seat>();
            // 扶手椅：面向西（−X），右手邊是 +Z（北）
            list.Add(new Seat(PlayerBookSeatName, new Vector3(ArmchairSeatCenterX, 0f, PlayerArmchairZ), Vector3.left, ArmchairStandForward, -ArmchairStandSide, ArmchairSeatWidth, true));
            list.Add(new Seat(HeroineBookSeatName, new Vector3(ArmchairSeatCenterX, 0f, HeroineArmchairZ), Vector3.left, ArmchairStandForward, ArmchairStandSide, ArmchairSeatWidth, true));
            // 書店角的長凳：面向北，兩格
            float benchZ = ReadingBench.ZMin + SeatDepth / 2f;
            for (int i = 0; i < 2; i++)
                list.Add(new Seat(SeatObjectName, new Vector3(ReadingBench.XMin + 0.30f + i * 0.60f, 0f, benchZ), Vector3.forward, 0.50f, 0f, 0.58f, false));
            // 主走道旁的長椅：面向西（主走道），四格
            float aisleX = AisleBench.XMin + SeatDepth / 2f;
            for (int i = 0; i < AisleBenchSeats; i++)
                list.Add(new Seat(SeatObjectName, new Vector3(aisleX, 0f, AisleBench.ZMin + 0.30f + i * 0.60f), Vector3.left, 0.48f, 0f, 0.58f, true));
            return list.ToArray();
        }

        public static Seat FindSeat(string name)
        {
            foreach (Seat s in Seats)
                if (s.Name == name) return s;
            throw new KeyNotFoundException(name);
        }

        // ---- 植物 ----

        /// <summary>落地盆栽（盆子半徑 0.25–0.30，推估）：電扶梯口兩側、西北角、隔壁店入口旁。葉子往外最多 0.38，不伸進可走範圍。</summary>
        public static readonly RoundFootprint[] Plants =
        {
            new RoundFootprint("盆栽", new Vector3(-1.95f, 0f, 0.55f), 0.25f, 1.6f),
            new RoundFootprint("盆栽", new Vector3(1.95f, 0f, 0.55f), 0.25f, 1.6f),
            new RoundFootprint("盆栽", new Vector3(-9.45f, 0f, 15.45f), 0.28f, 1.8f),
            new RoundFootprint("盆栽", new Vector3(1.90f, 0f, 15.48f), 0.24f, 1.5f),
        };

        // ---- 全部的家具（碰撞體的名字就是 Footprint.Name；可走範圍扣掉它們） ----

        public static readonly Footprint[] Furniture = BuildFurniture();

        static Footprint[] BuildFurniture()
        {
            var list = new List<Footprint>
            {
                GiftWallSouth, GiftWallWestA, GiftWallWestB, GiftWallNorth, GiftNichePlinth, LowGondola,
                ServiceCounter, ServiceSideWest, ServiceSideEast, ServiceBackCounter,
                Showcase, SweetsRegister, SweetsPacking, SweetsWorkTable, SweetsPartition, BackRoomWall, SweetsShelfA, SweetsShelfB,
                BookWallNorth, BookWallEast, BookIslandA, BookIslandB, FlatTable, ReadingBench, AisleBench,
                ArmchairFootprint(PlayerArmchairZ, "扶手椅"), ArmchairFootprint(HeroineArmchairZ, "扶手椅"),
            };
            for (int i = 0; i < IslandCenters.Length; i++) list.Add(IslandFootprint(i));
            return list.ToArray();
        }

        public static readonly RoundFootprint[] RoundFurniture = BuildRound();

        static RoundFootprint[] BuildRound()
        {
            var list = new List<RoundFootprint> { FeatureTable, SideTable, FloorLamp };
            list.AddRange(Plants);
            return list.ToArray();
        }

        /// <summary>
        /// 可走範圍：整層樓（離牆 0.2、離電扶梯口那一面牆 0.35）扣掉每件家具（往外加 0.15）、甜點櫃整塊（含後場）、圓形的東西。
        /// 收銀櫃檯、甜點櫃後面的店員走道都在扣掉的範圍裡（客人進不去）。
        /// </summary>
        public static RectWalkableArea CreateWalkable()
        {
            var area = new RectWalkableArea().AddArea(-HalfWidth + WallMargin, HalfWidth - WallMargin, EntryWallMargin, Depth - WallMargin);
            foreach (Footprint f in Furniture)
            {
                Rect b = f.Blocked;
                area.Block(b.xMin, b.xMax, b.yMin, b.yMax);
            }
            Rect sweets = SweetsBlock.Blocked;
            area.Block(sweets.xMin, sweets.xMax, sweets.yMin, sweets.yMax);
            // 收銀櫃檯的店員走道（三面是櫃檯、後面是後櫃）
            area.Block(ServiceSideWest.XMin - FurnitureClearance, ServiceSideEast.XMax + FurnitureClearance, ServiceCounter.ZMin - FurnitureClearance, Depth);
            foreach (RoundFootprint r in RoundFurniture) area.BlockCircle(r.Center, r.BlockedRadius);
            return area;
        }

        /// <summary>主走道兩側最近的實心物件之間的淨寬（量 x = 0 往兩側的家具、盆栽）。</summary>
        public static float MainAisleClearWidth
        {
            get
            {
                float west = -HalfWidth, east = HalfWidth;
                foreach (Footprint f in Furniture)
                {
                    if (f.XMax <= 0f) west = Mathf.Max(west, f.XMax);
                    if (f.XMin >= 0f) east = Mathf.Min(east, f.XMin);
                }
                foreach (RoundFootprint r in RoundFurniture)
                {
                    if (r.Center.x < 0f) west = Mathf.Max(west, r.Center.x + r.Radius);
                    else east = Mathf.Min(east, r.Center.x - r.Radius);
                }
                east = Mathf.Min(east, SweetsBlock.XMin);
                return east - west;
            }
        }

        // ---- 活動點（STORY-DATA.md 第 9 節：gift_corner、book_corner、sweets_counter） ----

        /// <summary>一個活動點：兩個人站的位置和面向（度，0 = +Z）、兩個人一起看的東西、拍照時建議的鏡頭位置。</summary>
        public readonly struct Activity
        {
            public readonly string Id;
            public readonly string Name;
            public readonly Vector3 Player;
            public readonly float PlayerYaw;
            public readonly Vector3 Heroine;
            public readonly float HeroineYaw;
            public readonly Vector3 LookTarget;
            public readonly Vector3 PhotoCamera;

            public Activity(string id, string name, Vector3 player, float playerYaw, Vector3 heroine, float heroineYaw, Vector3 lookTarget, Vector3 photoCamera)
            {
                Id = id;
                Name = name;
                Player = new Vector3(player.x, 0f, player.z);
                PlayerYaw = playerYaw;
                Heroine = new Vector3(heroine.x, 0f, heroine.z);
                HeroineYaw = heroineYaw;
                LookTarget = lookTarget;
                PhotoCamera = photoCamera;
            }
        }

        /// <summary>
        /// gift_corner：主題展示桌東邊、並肩面向西（桌子），她在你的右手邊（北）。拍照的鏡頭在桌子的西邊隔著桌子拍她，背後是主走道和甜點櫃的光。
        /// </summary>
        public static readonly Activity GiftActivity = new Activity(GiftActivityId, GiftActivityName,
            new Vector3(-2.65f, 0f, 5.95f), 270f, new Vector3(-2.65f, 0f, 6.75f), 270f,
            new Vector3(FeatureTable.Center.x, 0.95f, FeatureTable.Center.z), new Vector3(-5.55f, 1.45f, 6.95f));

        /// <summary>
        /// book_corner：北牆的書架前、並肩面向北（書架），她在你的右手邊（東），離書架 0.6 公尺。這個去處最重要的畫面：
        /// 書架的暖光（<see cref="BookFaceLightPosition"/>）打在她的臉上。拍照的鏡頭在她右前方、貼著書架，從斜前方拍她的側臉和身後的書店角。
        /// </summary>
        public static readonly Activity BookActivity = new Activity(BookActivityId, BookActivityName,
            new Vector3(4.65f, 0f, 15.05f), 0f, new Vector3(5.45f, 0f, 15.05f), 0f,
            new Vector3(5.05f, 1.35f, Depth - BookShelfDepth + 0.05f), new Vector3(6.35f, 1.45f, 15.48f));

        /// <summary>
        /// sweets_counter：冷藏展示櫃前、並肩面向東（櫃子裡的蛋糕），她在你的左手邊（北）。拍照的鏡頭貼著櫃子的前緣、在她的右前方往西北拍：
        /// 她的斜側臉、右下角發光的展示櫃，背後是明亮的禮品區（第一版鏡頭在北端，背景是電扶梯口；第二版在南端正北拍，
        /// 她的頭剛好疊在隔壁店深色的玻璃門和上面的燈箱前面，都換掉了）。
        /// </summary>
        public static readonly Activity SweetsActivity = new Activity(SweetsActivityId, SweetsActivityName,
            new Vector3(2.15f, 0f, 2.95f), 90f, new Vector3(2.15f, 0f, 3.75f), 90f,
            new Vector3(Showcase.CenterX, 0.85f, 3.35f), new Vector3(2.65f, 1.45f, 2.65f));

        public static readonly Activity[] Activities = { GiftActivity, BookActivity, SweetsActivity };

        // ---- 可以被拿起來的商品位置（24 個：禮品區 12、書店角 5、甜點櫃 7） ----

        public enum Zone
        {
            Gift,
            Books,
            Sweets,
        }

        /// <summary>一個商品位置：名稱、哪一區、位置（放東西的那個面上）、forward（商品的正面朝向客人那一側）。</summary>
        public readonly struct ItemSlot
        {
            public readonly string Name;
            public readonly Zone Zone;
            public readonly Vector3 Position;
            public readonly Vector3 Forward;

            public ItemSlot(int number, Zone zone, Vector3 position, Vector3 forward)
            {
                Name = ItemSlotName(number);
                Zone = zone;
                Position = position;
                Forward = forward.normalized;
            }
        }

        /// <summary>商品位置周圍這麼遠（公尺）不放合併的陳列品，前面也不放任何東西。</summary>
        public const float ItemSlotClearRadius = 0.16f;

        public static readonly ItemSlot[] ItemSlots = BuildItemSlots();

        static ItemSlot[] BuildItemSlots()
        {
            var list = new List<ItemSlot>();
            int n = 1;
            // 禮品區：四座中島各兩個（下層靠走道的一端、上層的中間），主題展示桌兩個（中層，朝東），西牆的陳列架兩個（1.10 的棚板，朝東）
            Vector3[] aisleSide = { Vector3.back, Vector3.back, Vector3.forward, Vector3.forward };
            for (int i = 0; i < IslandCenters.Length; i++)
            {
                Vector3 c = IslandCenters[i];
                Vector3 side = aisleSide[i];
                list.Add(new ItemSlot(n++, Zone.Gift, new Vector3(c.x + 0.85f, IslandLowTop, c.z + side.z * 0.36f), side));
                list.Add(new ItemSlot(n++, Zone.Gift, new Vector3(c.x - 0.25f, IslandHighTop, c.z + side.z * 0.17f), side));
            }
            Vector3 ft = FeatureTable.Center;
            list.Add(new ItemSlot(n++, Zone.Gift, new Vector3(ft.x + 0.46f, FeatureTierTops[1], ft.z - 0.17f), Vector3.right));
            list.Add(new ItemSlot(n++, Zone.Gift, new Vector3(ft.x + 0.46f, FeatureTierTops[1], ft.z + 0.17f), Vector3.right));
            float westFront = -HalfWidth + GiftShelfDepth - 0.12f;
            // 西牆的陳列架：都在某一格的正中間（格和格之間有側板）
            list.Add(new ItemSlot(n++, Zone.Gift, new Vector3(westFront, GiftShelfBoards[3], 3.65f), Vector3.right));
            list.Add(new ItemSlot(n++, Zone.Gift, new Vector3(westFront, GiftShelfBoards[3], 12.12f), Vector3.right));
            // 書店角：平台兩個（靠南邊）、北牆的書架一個、兩座島架的南面各一個（都在腰的高度那一層棚板的前緣，封面朝外放）
            list.Add(new ItemSlot(n++, Zone.Books, new Vector3(3.95f, FlatTable.Height, FlatTable.ZMin + 0.20f), Vector3.back));
            list.Add(new ItemSlot(n++, Zone.Books, new Vector3(4.65f, FlatTable.Height, FlatTable.ZMin + 0.20f), Vector3.back));
            list.Add(new ItemSlot(n++, Zone.Books, new Vector3(8.10f, BookShelfBoards[3], Depth - BookShelfDepth + 0.10f), Vector3.back));
            // 島架的中間有一片隔板：放在西半邊那一格的正中間
            list.Add(new ItemSlot(n++, Zone.Books, new Vector3(BookIslandA.CenterX - 0.45f, BookIslandBoards[3], BookIslandA.ZMin + 0.10f), Vector3.back));
            list.Add(new ItemSlot(n++, Zone.Books, new Vector3(BookIslandB.CenterX - 0.45f, BookIslandBoards[3], BookIslandB.ZMin + 0.10f), Vector3.back));
            // 甜點櫃：烘焙點心架三個、禮盒架四個（朝北，橫向走道那一側）
            float front = CrossAisleSouthZ - 0.12f;
            list.Add(new ItemSlot(n++, Zone.Sweets, new Vector3(3.25f, SweetsShelfBoards[2], front), Vector3.forward));
            list.Add(new ItemSlot(n++, Zone.Sweets, new Vector3(4.05f, SweetsShelfBoards[3], front), Vector3.forward));
            list.Add(new ItemSlot(n++, Zone.Sweets, new Vector3(4.80f, SweetsShelfBoards[2], front), Vector3.forward));
            list.Add(new ItemSlot(n++, Zone.Sweets, new Vector3(5.85f, SweetsShelfBoards[2], front), Vector3.forward));
            list.Add(new ItemSlot(n++, Zone.Sweets, new Vector3(6.65f, SweetsShelfBoards[3], front), Vector3.forward));
            list.Add(new ItemSlot(n++, Zone.Sweets, new Vector3(7.45f, SweetsShelfBoards[2], front), Vector3.forward));
            list.Add(new ItemSlot(n++, Zone.Sweets, new Vector3(8.20f, SweetsShelfBoards[3], front), Vector3.forward));
            return list.ToArray();
        }

        /// <summary>這個點（放東西的面上）離某個商品位置在 <see cref="ItemSlotClearRadius"/> 以內嗎（合併的陳列品要避開）。</summary>
        public static bool NearItemSlot(Vector3 p, float extra = 0f)
        {
            foreach (ItemSlot s in ItemSlots)
            {
                if (Mathf.Abs(p.y - s.Position.y) > 0.12f) continue;
                if (new Vector2(p.x - s.Position.x, p.z - s.Position.z).magnitude < ItemSlotClearRadius + extra) return true;
            }
            return false;
        }

        // ---- 背景人物（PassengerSpot：站在架子前看東西、在甜點櫃前排隊；坐的人用座位） ----

        /// <summary>
        /// 站著的背景人物（28 個位置，位置和面向）：都在可走範圍裡、架子前面 0.55 公尺左右，不在主走道的正中間，
        /// 離活動點的兩個人 0.8 公尺以上、離商品位置 0.75 公尺以上（甜點的兩座陳列架上商品位置很密，所以那裡不放人），
        /// 也不站在拍照的鏡頭看出去、她背後 3 公尺以內的那條視線旁邊（不然照片裡會有陌生人疊在她身後）。
        /// 乘客系統照人數設定抽一部分：「有空位」站 15%、坐 60%（28 × 0.15 ≈ 4 站 + 6 × 0.6 ≈ 4 坐 = 8 人）；「擁擠」站 75%、坐 95%（約 27 人）。
        /// </summary>
        public static readonly (Vector3 position, float yaw, string what)[] PassengerSpots =
        {
            // 禮品區：西牆的陳列架（面向西）
            (new Vector3(-9.00f, 0f, 2.20f), 270f, "西牆的陳列架"),
            (new Vector3(-9.00f, 0f, 4.90f), 270f, "西牆的陳列架"),
            (new Vector3(-9.00f, 0f, 9.40f), 270f, "西牆的陳列架"),
            (new Vector3(-9.00f, 0f, 13.00f), 270f, "西牆的陳列架"),
            // 南牆的陳列架（面向南）
            (new Vector3(-8.30f, 0f, 1.00f), 180f, "南牆的陳列架"),
            (new Vector3(-7.10f, 0f, 1.00f), 180f, "南牆的陳列架"),
            (new Vector3(-5.90f, 0f, 1.00f), 180f, "南牆的陳列架"),
            (new Vector3(-4.70f, 0f, 1.00f), 180f, "南牆的陳列架"),
            (new Vector3(-3.50f, 0f, 1.00f), 180f, "南牆的陳列架"),
            // 中島展示台（商品位置在另一側）
            (new Vector3(-6.90f, 0f, 4.15f), 180f, "中島展示台"),
            (new Vector3(-3.30f, 0f, 4.15f), 180f, "中島展示台"),
            (new Vector3(-6.90f, 0f, 8.65f), 0f, "中島展示台"),
            (new Vector3(-3.30f, 0f, 8.65f), 0f, "中島展示台"),
            // 雙面陳列架（南北向）的兩側
            (new Vector3(-8.40f, 0f, 6.30f), 90f, "雙面陳列架"),
            (new Vector3(-6.25f, 0f, 6.30f), 270f, "雙面陳列架"),
            // 北牆的陳列架、包裝櫃檯前等的人（收銀那一段留給玩家）
            (new Vector3(-7.90f, 0f, 15.00f), 0f, "北牆的陳列架"),
            (new Vector3(-5.80f, 0f, 12.80f), 0f, "包裝櫃檯"),
            (new Vector3(-4.70f, 0f, 12.80f), 0f, "包裝櫃檯"),
            // 甜點櫃：收銀台前結帳、櫃子南端看蛋糕（都在拍照鏡頭的後面；活動點北邊是她背後的景，不放人）
            (new Vector3(2.30f, 0f, 1.15f), 90f, "甜點櫃的收銀台"),
            (new Vector3(2.30f, 0f, 2.05f), 90f, "冷藏展示櫃"),
            // 書店角：北牆的書架（面向北）
            (new Vector3(2.90f, 0f, 15.10f), 0f, "北牆的書架"),
            (new Vector3(7.30f, 0f, 15.10f), 0f, "北牆的書架"),
            (new Vector3(8.80f, 0f, 15.10f), 0f, "北牆的書架"),
            // 東牆的書架（面向東）
            (new Vector3(9.10f, 0f, 12.10f), 90f, "東牆的書架"),
            (new Vector3(9.10f, 0f, 13.20f), 90f, "東牆的書架"),
            (new Vector3(9.10f, 0f, 14.30f), 90f, "東牆的書架"),
            // 東邊島架的北面（南面是商品位置；西邊島架的北面在 book_corner 拍照時她的正後方，不放人）、平台的北邊
            (new Vector3(7.30f, 0f, 14.15f), 180f, "書架（島，東）"),
            (new Vector3(4.30f, 0f, 10.55f), 180f, "平台"),
        };

        // ---- 燈（位置；顏色、強度在 DepartmentStoreLighting） ----

        /// <summary>會投影子的兩盞：禮品區中央、書店角中央的天花板（貼著天花板往下照的廣角聚光燈）。</summary>
        public static readonly Vector3 GiftMainLightPosition = new Vector3(-5.40f, CeilingHeight - 0.10f, 6.80f);
        public static readonly Vector3 BookMainLightPosition = new Vector3(6.00f, BookSlatCeilingHeight - 0.05f, 12.20f);
        /// <summary>書架的暖光打在她的臉上（book_corner）：書架正面、她臉的上前方，往她的臉照。</summary>
        public static Vector3 BookFaceLightPosition => new Vector3(BookActivity.Heroine.x, 1.95f, Depth - BookShelfDepth - 0.04f);
        /// <summary>冷藏展示櫃的光打在客人的臉上（sweets_counter）：櫃子上緣、往客人的臉照（代表櫃子裡的燈和白色的蛋糕反射出來的光）。</summary>
        public static Vector3 ShowcaseFaceLightPosition => new Vector3(ShowcaseFrontX + 0.05f, ShowcaseHeight - 0.02f, 3.35f);

        // ---- 效能的上限（VENUE8.md：Renderer ≤ 220、三角形 ≤ 25 萬；LOCATION.md：即時燈 ≤ 12、投影子 ≤ 2） ----

        public const int MaxRenderers = 220;
        public const int MaxTriangles = 250000;
        public const int MaxRealtimeLights = 12;
        public const int MaxShadowedLights = 2;
        /// <summary>從 start 到最遠的活動點，路程上限（VENUE8.md）。</summary>
        public const float MaxWalkToActivity = 60f;

        /// <summary>室內的範圍（牆的內面；高度到天花板）。電扶梯井、隔壁店在範圍外。</summary>
        public static Bounds InteriorBounds => new Bounds(new Vector3(0f, CeilingHeight / 2f, Depth / 2f), new Vector3(Width, CeilingHeight, Depth));
    }
}
