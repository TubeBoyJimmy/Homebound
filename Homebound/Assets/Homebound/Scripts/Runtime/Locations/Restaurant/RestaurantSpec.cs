using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 餐廳（地點 restaurant）的尺寸與配置：住家站附近、街角的一家小洋食屋（家庭經營的日式洋食餐館），晚餐時段。
    /// 兩個主角下班後來這裡吃晚餐：約會的那一桌是西牆窗邊的兩人桌，兩個人面對面坐（她坐靠牆的長椅，你坐走道側的椅子）。
    /// 室內 7.6 × 9.0 公尺：前面 6.4 公尺是客席（18 席），後面 2.6 公尺是廚房（從開放式的出菜檯看得進去，不能走進去）。
    /// <para>
    /// 數字後面註明來源。2026-12-09 打開原文讀過的標「查過」；只在搜尋摘要裡看到的標「摘要」；沒有查到可靠來源的標「推估」。
    /// [P1] ピースワーク（店鋪家具）的專欄 https://www.tenpokagu.com/topics/1219/ （查過）：
    ///      2 人用 W600×D750、W600×D600；4 人用 W1200×D750；餐廳的桌面高 700–720 mm；桌與桌的間隔 400–600 mm。
    /// [R1] RAWMAN 的專欄 https://rawman.co.jp/media/restaurant-table-size/ （查過）：一般的桌子 70–73 cm、座面 42–45 cm；
    ///      差尺 25–30 cm；坐著時桌緣到椅背 45–50 cm；2 人席 60 × 70–75 cm、4 人席 120 × 75 cm；1 人份的桌面 60 × 40 cm；
    ///      沙發席（以用餐為主）桌 65–70 cm、座面 40–45 cm；隔壁客人的椅背之間最少 60 cm；配膳的主要走道 90 cm 以上（擁擠處約 120 cm）。
    /// [T1] 食べログ店家專欄 https://owner-blog.tabelog.com/keiei/post.html （查過）：主走道 90–120 cm、其他走道 60–90 cm；
    ///      以情侶、家庭客為主的店每坪 1.2–1.3 席。
    /// [I1] 飲食店ドットコム https://www.inshokuten.com/bukken/media/431 （查過）：廚房的面積以店面積的 30% 為基準（一般的餐廳宜再寬一點），客席在其餘的 70%。
    /// [Y1] YAMAGIWA 的專欄 https://shopping.yamagiwa.co.jp/blogs/column/20190620-2 （查過）：吊燈吊在餐桌上方 60–80 cm。
    /// [S1] 業務用的橢圓盤（オーバル皿）常見 23–27 cm（摘要：業務用餐具網站的排行頁）。
    /// </para>
    /// 座標：店門那一面牆（南牆，臨大街）的室內面是 z = 0，往店內是 +Z；店的中線是 x = 0；西牆（−X）臨另一條小巷（街角），兩面都有窗；
    /// 北邊 z = <see cref="DiningDepth"/> 是客席和廚房之間的隔牆（中間是出菜檯），廚房的後牆在 z = <see cref="Depth"/>；地板 y = 0。
    /// 家具的佔地（<see cref="Footprint"/>）同時決定碰撞體和可走範圍要扣掉的長方形，兩者不會對不上。
    /// </summary>
    public static class RestaurantSpec
    {
        // ---- 介面：這些名稱是合約，流程的程式照這些名稱來找 ----

        public const string LocationId = "restaurant";
        public const string DisplayName = "餐廳";
        /// <summary>約會那一桌她坐的位子（靠隔牆的長椅）：SeatSpot 的物件名稱。</summary>
        public const string HeroineDateSeatName = "date_seat_heroine";
        /// <summary>約會那一桌玩家坐的位子（同一張桌子對面、走道側的椅子）：SeatSpot 的物件名稱。</summary>
        public const string PlayerDateSeatName = "date_seat_player";
        /// <summary>約會那一桌旁邊、走道上的站立位置（出生點的 id，和咖啡廳同名）。</summary>
        public const string HeroineTableSpawnId = "heroine_table";
        /// <summary>其他座位的物件名稱（和其他地點一樣）。</summary>
        public const string SeatObjectName = "座位";
        /// <summary>約會桌上放她那一份餐點的位置（空的 Transform）。</summary>
        public const string HeroineDishSpotName = "dish_spot_heroine";
        /// <summary>約會桌上放玩家那一份餐點的位置（空的 Transform）。</summary>
        public const string PlayerDishSpotName = "dish_spot_player";
        /// <summary>牆上的菜單板（只有色塊和盤子、刀叉的輪廓，沒有字）。</summary>
        public const string MenuBoardName = "菜單板";
        /// <summary>出菜檯上方的招牌（木板上一個盤子和刀叉的圖案，沒有字）。</summary>
        public const string SignboardName = "招牌";

        // ---- 房間 ----

        /// <summary>
        /// 室內淨寬 7.60 公尺，由最寬的橫切面算出來：西窗的兩人桌（離牆 0.03 + 桌寬 0.60 + 她的長椅多出的 0.07）0.70
        /// + 西走道 1.63 + 中間的四人桌（椅背到椅背）1.69 + 主走道 1.90 + 東牆的沙發座（沙發 0.56 + 間隙 0.05 + 桌子 0.60 + 椅子 0.47）1.68 = 7.60。
        /// </summary>
        public const float Width = 7.60f;
        public const float HalfWidth = Width / 2f;
        /// <summary>室內深度 9.00 公尺（推估）：客席 6.40 + 隔牆 0.20 + 廚房 2.40。</summary>
        public const float Depth = 9.00f;
        /// <summary>客席的深度：南牆到客席和廚房之間的隔牆（客席那一面）。</summary>
        public const float DiningDepth = 6.40f;
        /// <summary>隔牆的厚度（推估）。廚房的地板從 z = <see cref="KitchenFrontZ"/> 開始。</summary>
        public const float PassWallThickness = 0.20f;
        public const float KitchenFrontZ = DiningDepth + PassWallThickness;
        /// <summary>天花板高 2.70 公尺（推估；咖啡廳的規格引用的「一般店舖 2.6–2.8 m」，原文我沒有重讀；法定下限是 2.1 m，建築基準法施行令第 21 條）。</summary>
        public const float CeilingHeight = 2.70f;
        /// <summary>外牆的厚度（推估，同咖啡廳）。</summary>
        public const float OuterWallThickness = 0.18f;
        /// <summary>1 坪的面積（平方公尺）。</summary>
        public const float SquareMetersPerTsubo = 3.3f;
        /// <summary>客席的面積：7.60 × 6.40 = 48.6 m²（14.7 坪）；18 席 = 每坪 1.22 席（以情侶、家庭客為主的店 1.2–1.3 席 [T1]）。</summary>
        public static float DiningArea => Width * DiningDepth;
        /// <summary>廚房（含隔牆）佔整間店的比例：2.60 ÷ 9.00 = 29%（廚房以 30% 為基準 [I1]）。</summary>
        public static float KitchenShare => (Depth - DiningDepth) / Depth;

        // ---- 門窗 ----

        /// <summary>
        /// 店門（單開，木框，上半鑲玻璃）：寬 0.90、高 2.05 公尺（推估；無障礙的出入口要 0.80 m 以上）。
        /// 門在主走道的正前方：一進門就看得到走道盡頭的出菜檯。
        /// </summary>
        public const float DoorCenterX = 1.15f;
        public const float DoorWidth = 0.90f;
        public const float DoorHeight = 2.05f;
        public const float DoorLeftX = DoorCenterX - DoorWidth / 2f;
        public const float DoorRightX = DoorCenterX + DoorWidth / 2f;
        /// <summary>店面的窗（南牆，門的西邊）：窗台 0.85、上緣 2.25 公尺（推估）。下半掛咖啡廳窗簾。</summary>
        public const float FrontWindowFromX = -3.45f;
        public const float FrontWindowToX = -0.15f;
        /// <summary>西牆（臨小巷）的窗：窗台 0.85、上緣 2.25 公尺（推估）；桌面 0.72 在窗台下面，坐著的視線 1.15 看得到窗外。</summary>
        public const float WindowSill = 0.85f;
        public const float WindowHead = 2.25f;
        /// <summary>西牆的三格窗（z 範圍）：入口那一角、西窗的兩人桌、約會桌。窗和窗之間是柱子（掛壁燈）。</summary>
        public static readonly (float from, float to)[] SideWindowBays = { (0.45f, 2.15f), (2.45f, 3.95f), (4.25f, 6.10f) };
        /// <summary>出菜口（隔牆上的開口）：x 範圍、下緣（就是出菜檯的檯面）、上緣。</summary>
        public const float PassFromX = -1.90f;
        public const float PassToX = 1.60f;
        /// <summary>
        /// 出菜檯的檯面高 1.05 公尺（推估：沒有查到出菜檯的公開數字；客人那一側比廚房的作業台（約 0.85）高一截，
        /// 客人看不到檯面下的東西，也和 [R1] 高吧台 95–105 cm 的上限相同）。檯面往客席伸出 0.15、往廚房伸出 0.35。
        /// </summary>
        public const float PassCounterHeight = 1.05f;
        public const float PassOpeningTop = 2.05f;
        public const float PassCounterOverhang = 0.15f;
        public const float PassCounterKitchenDepth = 0.35f;
        /// <summary>隔牆上通往廚房的門（關著，裝飾；門上有一扇小方窗）：x 範圍、高（推估）。</summary>
        public const float StaffDoorFromX = 2.00f;
        public const float StaffDoorToX = 2.80f;
        public const float StaffDoorHeight = 2.00f;

        // ---- 桌子 ----

        /// <summary>兩人桌（窗邊）：橫向寬 0.60、兩個座位之間的深 0.75（2 人用 W600×D750 [P1]；2 人席 60 × 70–75 cm [R1]）。</summary>
        public const float TwoTopWidth = 0.60f;
        public const float TwoTopDepth = 0.75f;
        /// <summary>沙發座前的兩人桌：0.60 × 0.60（2 人用 W600×D600 [P1]）。</summary>
        public const float SofaTableSize = 0.60f;
        /// <summary>四人桌：長 1.20、深 0.75（4 人用 W1200×D750 [P1]；4 人席 120 × 75 cm [R1]）。一側兩張椅子，每人寬 0.60。</summary>
        public const float FourTopLength = 1.20f;
        public const float FourTopDepth = 0.75f;
        /// <summary>
        /// 桌面高 0.72 公尺：餐廳 700–720 mm [P1]、一般的桌子 70–73 cm [R1]（合約 0.70–0.75）。和座面的差（差尺）0.26：25–30 cm [R1]。
        /// </summary>
        public const float TableHeight = 0.72f;
        /// <summary>桌板厚 0.035（推估）：桌板的下緣 0.685，比座面高 0.225（合約：座面上方至少 0.20 的淨空）。</summary>
        public const float TableTopThickness = 0.035f;
        public const float TableUnderside = TableHeight - TableTopThickness;
        /// <summary>
        /// 桌腳 4.5 公分見方、離桌緣 3 公分（推估）。桌框（桌板下的橫木，高 0.07）只裝在沒有座位的兩側：
        /// 座位前方只有桌板，大腿上方淨空 0.225 公尺；桌腳在桌角，不在她腳放的地方（座位前緣往前 0.50、左右各 0.20 的範圍外）。
        /// </summary>
        public const float TableLegSize = 0.045f;
        public const float TableLegInset = 0.03f;
        public const float TableApronHeight = 0.07f;
        public const float TableApronThickness = 0.02f;
        /// <summary>合約：座面上方到桌子最低的地方至少 0.20 公尺；腳放的地方（座位前緣往前 0.50、左右各 0.20）沒有桌腳。</summary>
        public const float ThighClearance = 0.20f;
        public const float FeetZoneLength = 0.50f;
        public const float FeetZoneHalfWidth = 0.20f;

        // ---- 座位 ----

        /// <summary>座面高 = 電車長椅的座面高（她和乘客的坐姿照這個高度調的；一般的座面 42–45 cm [R1]，遊戲裡一律用 0.46）。</summary>
        public const float SeatHeight = TrainCarSpec.SeatSurfaceHeight;
        /// <summary>她的大腿（髖到膝）長 0.362 公尺：膝蓋要在座墊前緣前面至少 3 公分。</summary>
        public const float ThighLength = 0.362f;
        public const float KneeClearance = 0.03f;

        /// <summary>
        /// 木頭的餐椅：座面 0.42 見方、厚 0.05；外形寬 0.44、深 0.50、椅背頂端 0.84（推估；落在咖啡廳的規格引用的商品範圍 W430–490 × D470–535 × H720–840 裡，原文我沒有重讀）。
        /// 座面的前緣伸進桌緣底下 3 公分；坐著時桌緣到椅背 0.47（45–50 cm [R1]）。前腳、橫桿比座面前緣往後縮。
        /// </summary>
        public const float ChairSeatWidth = 0.42f;
        public const float ChairSeatDepth = 0.42f;
        public const float ChairSeatThickness = 0.05f;
        public const float ChairWidth = 0.44f;
        public const float ChairDepth = 0.50f;
        public const float ChairBackTop = 0.84f;
        public const float ChairTuck = 0.03f;
        /// <summary>前腳比座面前緣往後縮多少（推估）：座墊前緣的下面不能有比前緣更突出的東西。</summary>
        public const float ChairFrontLegSetback = 0.03f;

        /// <summary>
        /// 長椅、沙發座（前面封到地板）：座墊深 0.44（合約 0.40–0.46）、厚 0.10；靠背（含背板）厚 0.12；每人寬 0.58（推估）。
        /// 沙發座的靠背頂端 0.92、她那張長椅 1.00（推估）。前板比座墊前緣往後縮 1.2 公分、踢腳再往內縮 3 公分。
        /// </summary>
        public const float BenchCushionDepth = 0.44f;
        public const float BenchCushionThickness = 0.10f;
        public const float BenchBackThickness = 0.12f;
        public const float BenchDepth = BenchBackThickness + BenchCushionDepth;
        public const float BenchCellWidth = 0.58f;
        public const float SofaBackTop = 0.92f;
        public const float DateBenchBackTop = 1.00f;
        public const float BenchFrontPanelSetback = 0.012f;
        public const float BenchToeKickRecess = 0.03f;
        public const float BenchToeKickHeight = 0.05f;
        /// <summary>長椅前緣到桌緣的間隙（推估）。</summary>
        public const float BenchToTable = 0.05f;
        /// <summary>長椅開放那一端的側板厚度（推估）。</summary>
        public const float BenchEndPanel = 0.04f;

        /// <summary>坐姿的髖關節離靠背約 0.13 公尺（TrainCarSpec.HipsFromBackrest），臀部位置比座墊中心往後「深 ÷ 2 − 0.13」。</summary>
        public const float ChairHipsBackOffset = ChairSeatDepth / 2f - TrainCarSpec.HipsFromBackrest;
        public const float BenchHipsBackOffset = BenchCushionDepth / 2f - TrainCarSpec.HipsFromBackrest;

        // ---- 站起來的位置 ----

        /// <summary>窗邊的座位（前面是桌子、一側是窗）往走道那一側站起來，離座位中線多遠。</summary>
        public const float WindowStandSide = 0.62f;
        /// <summary>約會桌玩家的椅子站起來時，另外往椅子後方退多少：離 heroine_table 遠一點，她站在桌邊時不擋你坐下、站起。</summary>
        public const float DatePlayerStandBack = 0.30f;
        /// <summary>四人桌、沙發座對面的椅子：把椅子往後拉、站在椅子後面（座位中心往後 0.55，椅背後面再留 0.11）。</summary>
        public const float ChairStandBack = 0.55f;
        /// <summary>沙發座站起來時，往前（離開靠背）多少、往旁邊（桌子和桌子之間的空隙）多少。</summary>
        public const float SofaStandForward = 0.50f;
        public const float SofaStandSide = SofaTablePitch / 2f;

        // ---- 配置 ----

        /// <summary>窗邊的桌子離西牆 3 公分（推估）。窗邊兩人桌的中線 x。</summary>
        public const float TableWallGap = 0.03f;
        public const float WindowTableCenterX = -HalfWidth + TableWallGap + TwoTopWidth / 2f;
        /// <summary>她的長椅：從西牆往東 0.70（一格座墊 + 兩端的側板），靠背貼著隔牆。</summary>
        public const float DateBenchLength = 0.70f;
        /// <summary>約會桌：她的長椅靠隔牆，桌子在長椅前面，玩家的椅子在桌子南邊（z 的順序：椅背 → 椅子 → 桌子 → 長椅 → 隔牆）。</summary>
        public const float DateHeroineSeatZ = DiningDepth - BenchBackThickness - BenchCushionDepth / 2f;
        public const float DateTableNorthZ = DiningDepth - BenchDepth - BenchToTable;
        public const float DateTableCenterZ = DateTableNorthZ - TwoTopDepth / 2f;
        public const float DatePlayerSeatZ = DateTableNorthZ - TwoTopDepth + ChairTuck - ChairSeatDepth / 2f;
        /// <summary>約會桌玩家的椅背和西窗兩人桌北邊的椅背之間留 0.55 公尺（拉開椅子的空間）。</summary>
        public const float DateToWindowTableGap = 0.55f;
        /// <summary>西窗的兩人桌（約會桌南邊）：中心 z。</summary>
        public static float WindowTableCenterZ => DatePlayerSeatZ - (ChairDepth - ChairSeatDepth / 2f) - DateToWindowTableGap
            - ChairDepth + ChairTuck - TwoTopDepth / 2f;

        /// <summary>中間的兩張四人桌：中線 x、兩張桌子的中心 z（中間是 1.0 公尺寬的橫走道）。</summary>
        public const float CenterTablesX = -0.625f;
        public static readonly float[] CenterTablesZ = { 1.95f, 4.15f };

        /// <summary>東牆的沙發座：前面三張兩人桌的中心 z（間距 1.25，桌與桌之間 0.65：400–600 mm [P1] 再寬一點，坐沙發的人從這裡進出）。</summary>
        public const float SofaTablePitch = 1.25f;
        public static readonly float[] SofaTablesZ = { 1.95f, 1.95f + SofaTablePitch, 1.95f + 2f * SofaTablePitch };
        public const float SofaFrontX = HalfWidth - BenchDepth;
        public const float SofaTableEastX = SofaFrontX - BenchToTable;
        public const float SofaTableCenterX = SofaTableEastX - SofaTableSize / 2f;
        public const float SofaChairX = SofaTableEastX - SofaTableSize + ChairTuck - ChairSeatDepth / 2f;
        /// <summary>沙發座的範圍（z）：第一張桌子往前 0.50 到最後一張往後 0.50。</summary>
        public static float SofaFromZ => SofaTablesZ[0] - 0.50f;
        public static float SofaToZ => SofaTablesZ[SofaTablesZ.Length - 1] + 0.50f;

        public enum SeatKind
        {
            /// <summary>長椅、沙發座的一格（前面封住）。</summary>
            Bench,
            /// <summary>木頭的餐椅。</summary>
            Chair,
        }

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
            public Vector3 Center => new Vector3((XMin + XMax) / 2f, Height / 2f, (ZMin + ZMax) / 2f);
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

            public bool Overlaps(Rect rect)
            {
                return XMin < rect.xMax - 1e-4f && rect.xMin < XMax - 1e-4f && ZMin < rect.yMax - 1e-4f && rect.yMin < ZMax - 1e-4f;
            }
        }

        /// <summary>
        /// 一張桌子：名字（也是桌板碰撞體的名字）、中心（地板上）、x 和 z 方向的大小、座位在哪一個方向（seatsAlongX：座位在桌子的東西兩側）。
        /// 桌腳在四個角；桌框只裝在沒有座位的兩側。
        /// </summary>
        public readonly struct Table
        {
            public readonly string Name;
            public readonly Vector3 Center;
            public readonly float SizeX;
            public readonly float SizeZ;
            public readonly bool SeatsAlongX;
            public readonly bool IsDate;

            public Table(string name, Vector3 center, float sizeX, float sizeZ, bool seatsAlongX, bool isDate)
            {
                Name = name;
                Center = new Vector3(center.x, 0f, center.z);
                SizeX = sizeX;
                SizeZ = sizeZ;
                SeatsAlongX = seatsAlongX;
                IsDate = isDate;
            }

            public Footprint Footprint => new Footprint(Name, Center.x - SizeX / 2f, Center.x + SizeX / 2f, Center.z - SizeZ / 2f, Center.z + SizeZ / 2f, TableHeight);
            /// <summary>桌面的中心（y = 桌面高）。</summary>
            public Vector3 TopCenter => new Vector3(Center.x, TableHeight, Center.z);
            public string LegName => Name + "的桌腳";
            public string ApronName => Name + "的桌框";

            /// <summary>四支桌腳的中心（地板上）。</summary>
            public Vector3[] LegCenters
            {
                get
                {
                    float dx = SizeX / 2f - TableLegInset - TableLegSize / 2f;
                    float dz = SizeZ / 2f - TableLegInset - TableLegSize / 2f;
                    return new[]
                    {
                        Center + new Vector3(-dx, 0f, -dz), Center + new Vector3(dx, 0f, -dz),
                        Center + new Vector3(-dx, 0f, dz), Center + new Vector3(dx, 0f, dz),
                    };
                }
            }
        }

        /// <summary>一個座位：中心（地板上）、面向、站起來的位置（<c>SeatSpot.Configure</c> 的參數）、前面是哪一張桌子。</summary>
        public readonly struct Seat
        {
            public readonly string Name;
            public readonly SeatKind Kind;
            /// <summary>座墊中心正下方的地板（y = 0）：就是 <c>SeatSpot.SitPosition</c>。</summary>
            public readonly Vector3 Center;
            public readonly Vector3 Facing;
            public readonly float StandOffset;
            public readonly float StandSideOffset;
            public readonly bool IsDate;
            public readonly string TableName;

            public Seat(string name, SeatKind kind, Vector3 center, Vector3 facing, float standOffset, float standSideOffset, bool isDate, string tableName)
            {
                Name = name;
                Kind = kind;
                Center = new Vector3(center.x, 0f, center.z);
                Facing = facing;
                StandOffset = standOffset;
                StandSideOffset = standSideOffset;
                IsDate = isDate;
                TableName = tableName;
            }

            public float SurfaceHeight => SeatHeight;
            public float Thickness => Kind == SeatKind.Bench ? BenchCushionThickness : ChairSeatThickness;
            public float SeatWidth => Kind == SeatKind.Bench ? BenchCellWidth : ChairSeatWidth;
            public float SeatDepth => Kind == SeatKind.Bench ? BenchCushionDepth : ChairSeatDepth;
            public float HipsBackOffset => Kind == SeatKind.Bench ? BenchHipsBackOffset : ChairHipsBackOffset;
            /// <summary>座位的右手邊（同 <c>SeatSpot.RightDirection</c>）。</summary>
            public Vector3 Right => Vector3.Cross(Vector3.up, Facing);
            public Vector3 SitPosition => Center;
            /// <summary>站起來之後站的位置（同 <c>SeatSpot.StandPosition</c>）。</summary>
            public Vector3 StandPosition => Center + Facing * StandOffset + Right * StandSideOffset;
            /// <summary>座墊（方塊）的中心。</summary>
            public Vector3 CushionCenter => new Vector3(Center.x, SurfaceHeight - Thickness / 2f, Center.z);
            /// <summary>臀部（髖關節）的位置（同 <c>SeatSpot.HipsPoint</c>）。</summary>
            public Vector3 HipsPoint => CushionCenter - Facing * HipsBackOffset;
            /// <summary>座墊前緣的中點（地板上）。</summary>
            public Vector3 FrontEdge => Center + Facing * (SeatDepth / 2f);
            /// <summary>膝蓋在座墊前緣前面多少（公尺）：−hipsBackOffset + 大腿長 − 座墊深 ÷ 2。</summary>
            public float KneeAheadOfFrontEdge => -HipsBackOffset + ThighLength - SeatDepth / 2f;
        }

        /// <summary>約會桌（西北角：她的長椅靠隔牆、桌子貼西窗，東邊是走道）。</summary>
        public static readonly Table DateTable = new Table("約會桌", new Vector3(WindowTableCenterX, 0f, DateTableCenterZ), TwoTopWidth, TwoTopDepth, false, true);
        /// <summary>全部 7 張桌子：約會桌、西窗的兩人桌、中間的兩張四人桌、東牆沙發座前的三張兩人桌。</summary>
        public static readonly Table[] Tables = BuildTables();
        /// <summary>全部 18 個座位：約會桌 2、西窗的兩人桌 2、四人桌 8、沙發座 3 + 對面的椅子 3。</summary>
        public static readonly Seat[] Seats = BuildSeats();

        static Table[] BuildTables()
        {
            var list = new List<Table>
            {
                DateTable,
                new Table("西窗的兩人桌", new Vector3(WindowTableCenterX, 0f, WindowTableCenterZ), TwoTopWidth, TwoTopDepth, false, false),
            };
            for (int i = 0; i < CenterTablesZ.Length; i++)
                list.Add(new Table($"中間的四人桌{i + 1}", new Vector3(CenterTablesX, 0f, CenterTablesZ[i]), FourTopDepth, FourTopLength, true, false));
            for (int i = 0; i < SofaTablesZ.Length; i++)
                list.Add(new Table($"沙發座的桌子{i + 1}", new Vector3(SofaTableCenterX, 0f, SofaTablesZ[i]), SofaTableSize, SofaTableSize, true, false));
            return list.ToArray();
        }

        static Seat[] BuildSeats()
        {
            var list = new List<Seat>();
            // 約會桌：她坐長椅（面南，往左手邊的走道站起來），你坐椅子（面北，往右手邊的走道、往後退一點站起來）
            list.Add(new Seat(HeroineDateSeatName, SeatKind.Bench, new Vector3(WindowTableCenterX, 0f, DateHeroineSeatZ), Vector3.back,
                0f, -WindowStandSide, true, DateTable.Name));
            list.Add(new Seat(PlayerDateSeatName, SeatKind.Chair, new Vector3(WindowTableCenterX, 0f, DatePlayerSeatZ), Vector3.forward,
                -DatePlayerStandBack, WindowStandSide, true, DateTable.Name));

            // 西窗的兩人桌：南北各一張椅子，往東邊的走道站起來
            Table window = Tables[1];
            float chairOffset = TwoTopDepth / 2f - ChairTuck + ChairSeatDepth / 2f;
            list.Add(new Seat(SeatObjectName, SeatKind.Chair, window.Center + Vector3.forward * chairOffset, Vector3.back, 0f, -WindowStandSide, false, window.Name));
            list.Add(new Seat(SeatObjectName, SeatKind.Chair, window.Center + Vector3.back * chairOffset, Vector3.forward, 0f, WindowStandSide, false, window.Name));

            // 中間的四人桌：東西兩側各兩張椅子，往後拉開椅子站起來
            float fourOffset = FourTopDepth / 2f - ChairTuck + ChairSeatDepth / 2f;
            for (int i = 0; i < CenterTablesZ.Length; i++)
            {
                Table t = Tables[2 + i];
                foreach (float dz in new[] { -0.30f, 0.30f })
                {
                    list.Add(new Seat(SeatObjectName, SeatKind.Chair, t.Center + new Vector3(-fourOffset, 0f, dz), Vector3.right, -ChairStandBack, 0f, false, t.Name));
                    list.Add(new Seat(SeatObjectName, SeatKind.Chair, t.Center + new Vector3(fourOffset, 0f, dz), Vector3.left, -ChairStandBack, 0f, false, t.Name));
                }
            }

            // 東牆的沙發座：每張桌子一格沙發（面西）和一張椅子（面東）
            for (int i = 0; i < SofaTablesZ.Length; i++)
            {
                Table t = Tables[2 + CenterTablesZ.Length + i];
                float sofaSeatX = HalfWidth - BenchBackThickness - BenchCushionDepth / 2f;
                list.Add(new Seat(SeatObjectName, SeatKind.Bench, new Vector3(sofaSeatX, 0f, t.Center.z), Vector3.left, SofaStandForward, SofaStandSide, false, t.Name));
                list.Add(new Seat(SeatObjectName, SeatKind.Chair, new Vector3(SofaChairX, 0f, t.Center.z), Vector3.right, -ChairStandBack, 0f, false, t.Name));
            }
            return list.ToArray();
        }

        public static Seat HeroineDateSeat => FindSeat(HeroineDateSeatName);
        public static Seat PlayerDateSeat => FindSeat(PlayerDateSeatName);

        static Seat FindSeat(string name)
        {
            foreach (Seat s in Seats)
                if (s.Name == name) return s;
            throw new KeyNotFoundException(name);
        }

        public static Table FindTable(string name)
        {
            foreach (Table t in Tables)
                if (t.Name == name) return t;
            throw new KeyNotFoundException(name);
        }

        /// <summary>椅子的佔地：從座面前緣（伸進桌緣底下 3 公分）往後 <see cref="ChairDepth"/>、寬 <see cref="ChairWidth"/>。</summary>
        public static Footprint ChairFootprint(Seat seat)
        {
            Vector3 front = seat.FrontEdge;
            Vector3 back = front - seat.Facing * ChairDepth;
            Vector3 side = seat.Right * (ChairWidth / 2f);
            return new Footprint(ChairBackName, Mathf.Min(front.x, back.x) - Mathf.Abs(side.x), Mathf.Max(front.x, back.x) + Mathf.Abs(side.x),
                Mathf.Min(front.z, back.z) - Mathf.Abs(side.z), Mathf.Max(front.z, back.z) + Mathf.Abs(side.z), ChairBackTop);
        }

        /// <summary>椅背碰撞體的名字。</summary>
        public const string ChairBackName = "椅背";

        // ---- 長椅、沙發座、櫃檯、餐具櫃 ----

        /// <summary>可走範圍和家具之間留的距離：頭的半徑 0.12 公尺再加 3 公分（地點的共通檢查用半徑 0.12 的膠囊）。</summary>
        public const float FurnitureClearance = 0.15f;

        /// <summary>她的長椅（靠隔牆、西端貼著西牆）。</summary>
        public static readonly Footprint DateBench = new Footprint("約會桌的長椅", -HalfWidth, -HalfWidth + DateBenchLength,
            DiningDepth - BenchDepth, DiningDepth, DateBenchBackTop);
        /// <summary>東牆的沙發座。</summary>
        public static Footprint Sofa => new Footprint("東牆的沙發座", SofaFrontX, HalfWidth, SofaFromZ, SofaToZ, SofaBackTop);

        /// <summary>
        /// 門口的小櫃檯（結帳、帶位）：靠南牆、在門的東邊，寬 1.00、深 0.45、高 1.00（推估）。和「離開」的按壓目標之間留 0.20 公尺。
        /// </summary>
        public static readonly Footprint ReceptionCounter = new Footprint("門口的櫃檯", 2.05f, 3.05f, 0f, 0.45f, 1.00f);
        /// <summary>餐具櫃（水壺、茶壺、杯子；靠東牆、廚房門旁邊）：深 0.45、高 0.90（推估）。</summary>
        public static readonly Footprint Sideboard = new Footprint("餐具櫃", HalfWidth - 0.45f, HalfWidth, 5.40f, 6.30f, 0.90f);
        /// <summary>出菜檯伸進客席的那一段（檯面和下面的腰牆）。</summary>
        public static readonly Footprint PassCounter = new Footprint("出菜檯", PassFromX, PassToX, DiningDepth - PassCounterOverhang, DiningDepth, PassCounterHeight);

        /// <summary>門邊的傘架（圓筒，半徑 0.12、高 0.50，推估）、西南角和櫃檯旁的落地盆栽（盆子半徑 0.20，推估）。</summary>
        public static readonly Vector3 UmbrellaStand = new Vector3(0.20f, 0f, 0.25f);
        public const float UmbrellaStandRadius = 0.12f;
        public const float UmbrellaStandHeight = 0.50f;
        public static readonly Vector3[] FloorPlants = { new Vector3(-3.38f, 0f, 0.42f), new Vector3(3.42f, 0f, 0.82f) };
        public const float FloorPlantRadius = 0.20f;

        /// <summary>
        /// 所有實心的家具（碰撞體的名字就是 <see cref="Footprint.Name"/>；可走範圍扣掉它們）：她的長椅、沙發座、櫃檯、餐具櫃、出菜檯、每張桌子，
        /// 再加上每張椅子（椅子的佔地，名字是「椅背」）。
        /// </summary>
        public static readonly Footprint[] Furniture = BuildFurniture();

        static Footprint[] BuildFurniture()
        {
            var list = new List<Footprint> { DateBench, Sofa, ReceptionCounter, Sideboard, PassCounter };
            foreach (Table t in Tables) list.Add(t.Footprint);
            foreach (Seat s in Seats)
                if (s.Kind == SeatKind.Chair) list.Add(ChairFootprint(s));
            return list.ToArray();
        }

        // ---- 給流程用的東西：放餐點的位置 ----

        /// <summary>放餐點的位置離自己那一側的桌緣多遠（合約約 0.20 公尺）。</summary>
        public const float DishFromEdge = 0.20f;

        /// <summary>
        /// 放餐點的位置（桌面上，y = 桌面高）和朝向（forward 朝向坐在那裡的人）。座位在桌子的哪一側，就放在那一側的桌緣往內 <see cref="DishFromEdge"/>。
        /// </summary>
        public static (Vector3 position, Vector3 forward) DishSpot(Seat seat)
        {
            Table table = FindTable(seat.TableName);
            Vector3 toSeat = -seat.Facing;
            float half = Mathf.Abs(Vector3.Dot(new Vector3(table.SizeX / 2f, 0f, table.SizeZ / 2f), new Vector3(Mathf.Abs(toSeat.x), 0f, Mathf.Abs(toSeat.z))));
            Vector3 edge = table.Center + toSeat * half;
            Vector3 lateral = Vector3.Project(seat.Center - table.Center, Vector3.Cross(Vector3.up, toSeat));
            Vector3 p = edge - toSeat * DishFromEdge + lateral;
            return (new Vector3(p.x, TableHeight, p.z), toSeat);
        }

        public static (Vector3 position, Vector3 forward) HeroineDishSpot => DishSpot(HeroineDateSeat);
        public static (Vector3 position, Vector3 forward) PlayerDishSpot => DishSpot(PlayerDateSeat);
        /// <summary>
        /// 餐點佔的範圍：以放餐點的位置為中心、半徑 0.15 公尺（盤子最大的橢圓盤長軸半徑 0.145）。
        /// 桌上平常就有的東西（水杯、餐具、餐巾、花瓶、鹽和胡椒罐）都放在這個範圍外面。
        /// </summary>
        public const float DishClearRadius = 0.15f;

        // ---- 出生點、站著的人 ----

        /// <summary>start：店門內側 1.0 公尺，面向店內（+Z，背對門）。流程會在它正後方 1.0 公尺、高 1.2 公尺放「離開」的按壓目標。</summary>
        public static readonly Vector3 StartSpot = new Vector3(DoorCenterX, 0f, 1.00f);
        public const float StartYaw = 0f;
        /// <summary>「離開」的按壓目標（由流程放，這裡只記數字給測試用）：start 正後方多遠、多高、多大（寬 × 高 × 深）。</summary>
        public const float ExitBehindStart = 1.0f;
        public const float ExitHeight = 1.2f;
        public static readonly Vector3 ExitSize = new Vector3(1.4f, 2.4f, 0.4f);
        public static Vector3 ExitCenter => StartSpot - Quaternion.Euler(0f, StartYaw, 0f) * Vector3.forward * ExitBehindStart + Vector3.up * ExitHeight;

        /// <summary>heroine_table 離約會桌中線多遠（往東，走道上）：離桌緣 0.37 公尺（她的身體半徑約 0.25，不會站進桌子裡）。</summary>
        public const float HeroineTableSide = 0.67f;
        /// <summary>
        /// heroine_table：約會桌東邊的走道上、兩個座位的正中間，面向桌子（−X）。
        /// 兩個約會座位離它 0.90 公尺（合約 1.0 m 以內；乘客系統不會把客人放在 heroine_* 出生點 1.2 公尺內的座位，所以這兩個位子一定是空的）；
        /// 玩家的椅子和它站起來的位置離它都是 0.90 公尺（她站著時的走路範圍 0.6），她站在這裡時你照樣能從南邊走過來坐下、站起。
        /// </summary>
        public static readonly Vector3 HeroineTableSpot = new Vector3(WindowTableCenterX + HeroineTableSide, 0f, (DateHeroineSeatZ + DatePlayerSeatZ) / 2f);
        public const float HeroineTableYaw = 270f;

        /// <summary>
        /// 站著的客人（PassengerSpot，門口等位的地方）：櫃檯前一個、櫃檯和沙發座之間一個，都面向櫃檯。
        /// 在門的東邊：不擋「離開」、不擋從約會桌看門口的視線，也不在走到約會桌的路上（約會桌在西北）。
        /// </summary>
        public static readonly (Vector3 position, float yaw)[] WaitingSpots =
        {
            (new Vector3(2.40f, 0f, 0.85f), 180f),
            (new Vector3(2.95f, 0f, 1.20f), 205f),
        };

        // ---- 燈 ----

        /// <summary>
        /// 每張桌子上方一盞吊燈：燈罩下緣離桌面 0.76 公尺（餐桌上方 60–80 cm [Y1]）。光是往下照的聚光燈，角度很寬，
        /// 坐著的兩個人的臉（燈的斜下方 0.7 公尺）也在光錐裡（約會桌：照得到兩個人的臉）。
        /// 色溫是暖色的電球色（約 2800 K，推估）。
        /// </summary>
        public const float PendantAboveTable = 0.76f;
        public const float PendantBottom = TableHeight + PendantAboveTable;
        public const float PendantSpotAngle = 156f;
        public const float PendantInnerAngle = 136f;
        /// <summary>會投影子的兩盞燈（天花板的吸頂燈）：客席中間偏東（主走道上方）、西走道上方（約會桌和西窗的兩人桌那一帶）。</summary>
        public static readonly Vector3 MainLightPosition = new Vector3(0.75f, CeilingHeight - 0.04f, 3.25f);
        public static readonly Vector3 WestLightPosition = new Vector3(-2.35f, CeilingHeight - 0.04f, 4.55f);
        /// <summary>天花板的木樑（橫跨店寬）的 z：避開吊燈和吸頂燈。</summary>
        public static readonly float[] BeamZ = { 1.30f, 2.60f, 3.90f, 5.20f };
        public const float BeamDepth = 0.16f;
        public const float BeamWidth = 0.12f;
        /// <summary>
        /// 廚房的燈（往下照的聚光燈，不投影子）：在出菜檯和爐台之間的走道上方（離抽油煙機的正面 0.7 公尺，罩子上不會有一大塊過曝的亮斑）。
        /// 範圍 3.8 公尺，只到出菜口附近（從出菜口照出來是合理的），照不到隔牆另一邊她坐的地方（4.1 公尺）——不投影子的燈會穿過牆。
        /// </summary>
        public static readonly Vector3 KitchenLightPosition = new Vector3(0.20f, CeilingHeight - 0.20f, 7.35f);
        public const float KitchenLightRange = 3.8f;
        /// <summary>即時燈的上限（合約）：總數 12 盞、會投影子的 2 盞。</summary>
        public const int MaxRealtimeLights = 12;
        public const int MaxShadowedLights = 2;
        /// <summary>效能的上限（合約，和咖啡廳同一個等級）。</summary>
        public const int MaxRenderers = 160;
        public const int MaxTriangles = 150000;
        /// <summary>一份餐點的上限（合約）。</summary>
        public const int MaxDishTriangles = 1200;
        public const int MaxDishRenderers = 2;

        // ---- 可走範圍 ----

        /// <summary>玩家中心和牆保持的距離。</summary>
        public const float WallMargin = 0.20f;
        /// <summary>玩家中心和店門那一面牆保持的距離：「離開」的按壓目標會從門面往店內伸出 0.2 公尺，鏡頭不能進到它裡面。</summary>
        public const float DoorWallMargin = 0.35f;

        /// <summary>
        /// 可走範圍：整個客席（離牆、離門面留距離）扣掉每件家具（往外加上 <see cref="FurnitureClearance"/>）、傘架和盆栽。廚房走不進去。
        /// 地面整片是平的（y = 0）。沙發座前桌子之間 0.35 公尺寬的空隙也在範圍內（坐沙發的人從這裡進出）。
        /// </summary>
        public static RectWalkableArea CreateWalkable()
        {
            var area = new RectWalkableArea().AddArea(-HalfWidth + WallMargin, HalfWidth - WallMargin, DoorWallMargin, DiningDepth - WallMargin);
            foreach (Footprint f in Furniture)
            {
                Rect b = f.Blocked;
                area.Block(b.xMin, b.xMax, b.yMin, b.yMax);
            }
            area.BlockCircle(UmbrellaStand, UmbrellaStandRadius + FurnitureClearance);
            foreach (Vector3 plant in FloorPlants) area.BlockCircle(plant, FloorPlantRadius + FurnitureClearance);
            return area;
        }

        /// <summary>從 start 走到 heroine_table 的路線（轉角的點）：入口往西 → 西走道往北 → 約會桌旁。</summary>
        public static readonly Vector3[] PathToHeroineTable =
        {
            StartSpot, new Vector3(-2.20f, 0f, 1.00f), new Vector3(-2.20f, 0f, 4.90f), HeroineTableSpot,
        };

        // 走道淨寬的來源：主走道 90–120 cm、其他走道 60–90 cm [T1]；配膳的主要走道 90 cm 以上 [R1]；交辦要求走道淨寬至少 0.9 公尺。

        /// <summary>西走道（西窗那一排的東緣到中間四人桌西側的椅背）的淨寬。</summary>
        public static float WestAisleWidth => (CenterTablesX - FourTopDepth / 2f + ChairTuck - ChairDepth) - (-HalfWidth + DateBenchLength);
        /// <summary>主走道（中間四人桌東側的椅背到沙發座對面的椅背）的淨寬。</summary>
        public static float MainAisleWidth => (SofaTableEastX - SofaTableSize + ChairTuck - ChairDepth) - (CenterTablesX + FourTopDepth / 2f - ChairTuck + ChairDepth);
        /// <summary>兩張四人桌之間的橫走道的淨寬。</summary>
        public static float CrossAisleWidth => (CenterTablesZ[1] - FourTopLength / 2f) - (CenterTablesZ[0] + FourTopLength / 2f);
        /// <summary>入口那一段（南牆到第一張四人桌）的淨寬。</summary>
        public static float EntryAisleWidth => CenterTablesZ[0] - FourTopLength / 2f;
        /// <summary>出菜檯前面（第二張四人桌到出菜檯）的淨寬。</summary>
        public static float PassAisleWidth => PassCounter.ZMin - (CenterTablesZ[1] + FourTopLength / 2f);

        /// <summary>室內的範圍（牆的內面；高度到天花板；含廚房）。窗外的街景不算在裡面。</summary>
        public static Bounds InteriorBounds => new Bounds(new Vector3(0f, CeilingHeight / 2f, Depth / 2f), new Vector3(Width, CeilingHeight, Depth));
        /// <summary>客席的範圍（隔牆以南）。</summary>
        public static Bounds DiningBounds => new Bounds(new Vector3(0f, CeilingHeight / 2f, DiningDepth / 2f), new Vector3(Width, CeilingHeight, DiningDepth));
    }
}
