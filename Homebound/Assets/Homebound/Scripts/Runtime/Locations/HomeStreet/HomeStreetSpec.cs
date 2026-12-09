using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 住家附近的街道（地點 <c>home_street</c>）的尺寸與配置。日本郊外常見的住宅區生活道路，虛構的地方：
    /// 寬 4.8 公尺、沒有人行道（兩側畫白色外側線，線外是行人走的路側帶），兩側是水泥磚牆和兩層樓的獨棟住宅；
    /// 車站那一端有一組自動販賣機，中段是一家沒有店名的便利商店和往西的岔路（T 字路口），另一端是住處的公寓大樓（8 層、有電梯，從車站那一端就看得到）。
    /// 直路的兩端都轉彎（L 形），所以從路上看不到盡頭；可以走的範圍在轉彎前就結束。
    /// 每個數字都註明來源；「推估」代表沒有查證的經驗值，「未查證」代表記得有規定但沒有核對原文。
    /// 座標：地點建在原點，路面 y = 0；X 是路寬方向（+X 是往住處走時的右手邊），Z 沿著街道（+Z 往住處，-Z 往車站）。
    /// </summary>
    public static class HomeStreetSpec
    {
        // ---- 道路 ----

        /// <summary>
        /// 道路寬（兩側地界之間，含側溝）。日本建築基準法第 42 條：建築物要臨接寬 4 公尺以上的道路（未查證）；
        /// 郊外住宅區的生活道路常見 4–6 公尺（推估），這裡取 4.8 公尺：兩台車會車時要放慢。
        /// </summary>
        public const float RoadWidth = 4.8f;
        public const float RoadHalfWidth = RoadWidth / 2f;
        /// <summary>側溝寬（U 形溝加水泥蓋，常見 300 型；推估）。側溝算在道路寬裡面，蓋子上可以走。</summary>
        public const float DitchWidth = 0.30f;
        /// <summary>側溝蓋一片的長度（推估 0.6 公尺）。</summary>
        public const float DitchLidLength = 0.60f;
        /// <summary>每隔幾片水泥蓋換成一片鋼製格柵（グレーチング，排水用；推估）。</summary>
        public const int DitchGrateEvery = 12;
        /// <summary>外側線寬 15 公分（日本關於道路標誌、劃線與路面標示的命令，未查證）。</summary>
        public const float EdgeLineWidth = 0.15f;
        /// <summary>外側線中心到地界的距離：線外是行人走的路側帶（推估 0.75 公尺）。</summary>
        public const float EdgeLineFromBoundary = 0.75f;
        /// <summary>外側線中心的 |x|。</summary>
        public const float EdgeLineX = RoadHalfWidth - EdgeLineFromBoundary;
        /// <summary>停止線寬（推估 0.3 公尺；岔路出口用，只有形狀、沒有「止まれ」字樣）。</summary>
        public const float StopLineWidth = 0.30f;
        /// <summary>
        /// 路側帶的綠色鋪面（通學路常見的「グリーンベルト」，推估）：外側線的外緣到側溝之間，兩側從 z = -43 到 43，
        /// 岔路口、消防栓和閥蓋的地方斷開。只有顏色，沒有文字。
        /// </summary>
        public const float GreenStripInnerX = EdgeLineX + EdgeLineWidth / 2f;
        public const float GreenStripOuterX = RoadHalfWidth - DitchWidth;
        public const float GreenStripEndZ = 43f;
        /// <summary>
        /// 岔路的「前方優先道路」標示：兩個細長的倒三角形（從岔路開過來的人看，寬的那一邊在前面、尖端朝自己；只有形狀，推估的大小）。
        /// x 是底邊（靠路口）和尖端的位置。
        /// </summary>
        public const float PriorityMarkBaseX = -9.9f;
        public const float PriorityMarkTipX = -13.5f;
        public static readonly float[] PriorityMarkCentersZ = { 17.2f, 18.8f };
        /// <summary>人孔蓋直徑 600 公釐（日本下水道常見的規格；未查證）。</summary>
        public const float ManholeDiameter = 0.60f;
        /// <summary>人孔蓋的位置（路中央，下水道主管在路中間；推估）。</summary>
        public static readonly float[] ManholeZ = { -40.5f, -19.0f, 3.0f, 24.5f, 41.0f };

        /// <summary>直路兩端轉彎的地方：車站那一端在 z = -44 往西轉，住處那一端在 z = +44 往東轉（L 形）。</summary>
        public const float BendInnerZ = 44f;
        /// <summary>轉彎後那條路的外緣（再往外就是正對著直路的住宅，擋住視線）。</summary>
        public const float BendOuterZ = BendInnerZ + RoadWidth;

        // ---- 岔路（T 字路口，往西） ----

        /// <summary>往西的岔路（寬 4 公尺，推估）：z 範圍。</summary>
        public const float SideStreetZMin = 16f;
        public const float SideStreetZMax = 20f;
        public const float SideStreetCenterZ = (SideStreetZMin + SideStreetZMax) / 2f;
        /// <summary>岔路出口停止線的 x（離主要道路的地界 0.6 公尺；推估）。</summary>
        public const float StopLineX = -RoadHalfWidth - 0.6f;

        // ---- 便利商店（虛構，沒有店名；只做外觀） ----

        /// <summary>
        /// 店面（建築）：寬 16 × 深 13 公尺、單層。郊外獨立店常見的大小（賣場約 40–60 坪；推估）。
        /// 正面朝東（+X）對著街道，前面是停車場。
        /// </summary>
        public const float StoreFrontX = -10.4f;
        public const float StoreBackX = -23.4f;
        public const float StoreZMin = -5.0f;
        public const float StoreZMax = 11.0f;
        /// <summary>店面的高度（女兒牆頂端；推估）。</summary>
        public const float StoreHeight = 4.9f;
        /// <summary>店內天花板高度（推估 2.8 公尺）。</summary>
        public const float StoreCeiling = 2.8f;
        /// <summary>正面玻璃的下緣、上緣（推估）。</summary>
        public const float StoreGlassBottom = 0.3f;
        public const float StoreGlassTop = 2.7f;
        /// <summary>招牌帶的下緣、上緣（推估）：整個正面一條會發光的帶子，只有抽象圖示、沒有店名。</summary>
        public const float StoreSignBottom = 3.15f;
        public const float StoreSignTop = 4.3f;
        /// <summary>自動門：雙扇橫拉，開口 2.0 × 2.2 公尺（推估）。關著。</summary>
        public const float StoreDoorZ = -2.2f;
        public const float StoreDoorWidth = 2.0f;
        public const float StoreDoorHeight = 2.2f;

        /// <summary>停車場（含店前的水泥地）：z 範圍。北邊是一排矮樹籬，隔開岔路。</summary>
        public const float LotZMin = -6.0f;
        public const float LotZMax = 15.5f;
        /// <summary>北邊樹籬花台的寬（z 方向；推估）。</summary>
        public const float PlanterDepth = 0.5f;
        /// <summary>店前的水泥地（店門口到停車格之間）深 2 公尺（推估）。</summary>
        public const float ApronDepth = 2.0f;
        public const float ApronOuterX = StoreFrontX + ApronDepth;
        /// <summary>
        /// 停車格：寬 2.5 × 深 5.0 公尺。日本駐車場法施行令第 11 條是寬 2.3、深 5.0 公尺以上（未查證），
        /// 實務上常畫 2.5 × 5.0。車頭朝店（車輪擋在店那一端）。
        /// </summary>
        public const float StallWidth = 2.5f;
        public const float StallDepth = 5.0f;
        public const float StallInnerX = ApronOuterX;
        public const float StallOuterX = StallInnerX + StallDepth;
        /// <summary>停車格的分隔線（z），4 格。</summary>
        public static readonly float[] StallEdgesZ = { 0.5f, 3.0f, 5.5f, 8.0f, 10.5f };
        /// <summary>車輪擋（車止め）離停車格內端的距離（推估 0.8 公尺）。高度只有 0.12 公尺，可以跨過去。</summary>
        public const float CarStopFromEnd = 0.8f;
        /// <summary>停著一台車的停車格（第 3 格）。</summary>
        public const int ParkedCarStall = 2;
        /// <summary>
        /// 第 3 格那台輕自動車佔的範圍：長 3.4 × 寬 1.48 公尺以下（日本輕自動車的規格，未查證），高 1.75 公尺（高頂款，推估）。
        /// 車子本身見 <see cref="HomeStreetCars"/>（<see cref="HomeStreetCarKind.KeiWagon"/>）；沒有任何廠牌的標誌，車牌是空白的。
        /// </summary>
        public const float CarLength = 3.40f;
        public const float CarWidth = 1.48f;
        public const float CarHeight = 1.75f;
        /// <summary>停著的車：車頭（-X 那一端）的 x，和車身中心的 z。前輪碰到車輪擋（車輪擋寬 0.15 公尺）。</summary>
        public static float ParkedCarFrontX => FrontXAtCarStop(HomeStreetCarKind.KeiWagon);

        /// <summary>車頭朝店停進停車格、前輪碰到車輪擋時，車頭的 x。</summary>
        public static float FrontXAtCarStop(HomeStreetCarKind kind)
        {
            HomeStreetCarShape shape = HomeStreetCarShape.For(kind);
            return StallInnerX + CarStopFromEnd + 0.075f + shape.WheelRadius + 0.01f - shape.FrontOverhang;
        }
        public static float ParkedCarCenterZ => (StallEdgesZ[ParkedCarStall] + StallEdgesZ[ParkedCarStall + 1]) / 2f;
        /// <summary>
        /// 第 4 格也停一台（小型車，車頭朝店）。第 1 格是從店門口走回路上的路線，一直空著。
        /// </summary>
        public const int SecondCarStall = 3;
        public const HomeStreetCarKind SecondCarKind = HomeStreetCarKind.Compact;
        public static float SecondCarCenterZ => (StallEdgesZ[SecondCarStall] + StallEdgesZ[SecondCarStall + 1]) / 2f;

        /// <summary>
        /// 主要道路兩旁一定看得到的車：這兩戶的車位一定停著車，種類固定（加上便利商店的輕自動車、小型車，四種都看得到）。
        /// 其他人家的車位有沒有車、停什麼車由種子決定。
        /// </summary>
        public static readonly (string lot, HomeStreetCarKind kind)[] FeaturedCars =
        {
            ("E4", HomeStreetCarKind.Minivan),
            ("W5", HomeStreetCarKind.Sedan),
        };

        /// <summary>資源回收箱（店門口左邊，靠著玻璃；推估 1.3 × 0.55 × 1.1 公尺）。</summary>
        public static readonly Rect TrashStation = Rect.MinMaxRect(StoreFrontX, -4.85f, StoreFrontX + 0.55f, -3.55f);
        /// <summary>自行車停放處（店的北側）：x、z 範圍（Rect 的 x、y 是世界的 x、z）。</summary>
        public static readonly Rect BicycleParking = Rect.MinMaxRect(-10.2f, 12.0f, -6.0f, 15.2f);
        /// <summary>路邊的立式招牌（ポールサイン）：柱子的位置與半徑。</summary>
        public static readonly Vector3 PoleSign = new Vector3(-3.1f, 0f, 14.9f);
        public const float PoleSignRadius = 0.15f;
        public const float PoleSignHeight = 6.2f;

        // ---- 自動販賣機（車站那一端，東側，關著的小店門前） ----

        /// <summary>
        /// 飲料自動販賣機：高 1.83 × 寬 1.0 × 深 0.75 公尺（日本常見的規格，未查證）。
        /// 三台排成一列，正面朝西（-X）對著道路，正面在地界後面 5 公分。
        /// </summary>
        public const float VendingHeight = 1.83f;
        public const float VendingWidth = 1.0f;
        public const float VendingDepth = 0.75f;
        public const float VendingFrontX = RoadHalfWidth + 0.05f;
        public static readonly float[] VendingCentersZ = { -28.0f, -26.9f, -25.8f };
        /// <summary>有按鈕（PressButton「自動販賣機」）的那一台：離車站最近的第 1 台。</summary>
        public const int VendingButtonMachine = 0;
        /// <summary>按鈕（選擇鈕那一排）的高度：樣品展示窗的正下方（推估）。</summary>
        public const float VendingButtonHeight = 0.89f;
        /// <summary>空罐回收箱（自動販賣機旁邊）。</summary>
        public const float RecycleBinZ = -24.9f;
        public const float RecycleBinWidth = 0.5f;

        // ---- 電線桿、路燈、反射鏡 ----

        /// <summary>
        /// 電線桿（混凝土桿）：全長 14 公尺、埋入地下 1/6，地上約 11.7 公尺；頂端直徑 19 公分、每公尺粗 1/75
        /// （日本配電用混凝土桿的常見規格，未查證）。立在東側路邊，緊貼著圍牆。
        /// </summary>
        public const float UtilityPoleHeight = 11.7f;
        public const float UtilityPoleTopRadius = 0.095f;
        public const float UtilityPoleBaseRadius = 0.175f;
        public const float UtilityPoleX = RoadHalfWidth - UtilityPoleBaseRadius - 0.045f;
        /// <summary>電線桿的 z（間距 25–28.5 公尺：住宅區配電線的跨距常見 30–40 公尺，這裡密一點，路燈才夠；推估）。</summary>
        public static readonly float[] UtilityPoleZ = { -40.0f, -14.5f, 14.0f, 42.5f };
        /// <summary>防犯燈（裝在電線桿上的 LED 路燈）的高度與伸向路中央的長度（推估 4.6 公尺、0.75 公尺）。</summary>
        public const float StreetLampHeight = 4.6f;
        public const float StreetLampReach = 0.75f;
        /// <summary>
        /// T 字路口的反射鏡（カーブミラー）：在岔路出口正對面的路邊，雙面圓鏡（直徑 0.8 公尺），鏡子中心高 3.0 公尺，
        /// 柱子直徑 76.3 公釐、橘色（日本道路反射鏡常見的規格與顏色；未查證）。
        /// </summary>
        public static readonly Vector3 CurveMirror = new Vector3(2.28f, 0f, SideStreetCenterZ);
        public const float CurveMirrorPoleRadius = 0.038f;
        public const float CurveMirrorDiameter = 0.8f;
        public const float CurveMirrorCenterHeight = 3.0f;

        // ---- 住處的公寓大樓（東側，住處那一端，E7 那塊地） ----

        /// <summary>
        /// 住處的公寓大樓：鋼筋混凝土、有電梯的中高層公寓（日本的「マンション」），8 層——和電梯的樓層按鈕一樣多
        /// （<see cref="ApartmentElevatorSpec.FloorCount"/>），他住 5 樓（<see cref="HisRoomSpec.HomeFloor"/>）。
        /// 2026-12-06 使用者戴頭盔試玩：出車站後不知道往哪走、下一個場景是電梯畫面裡卻沒有大樓——所以大樓本身就是地標：
        /// 從 <c>start</c> 往前看，它在路的盡頭右手邊、比兩層樓的住宅高很多，車站那一面（南面）的樓梯間每層都亮著燈。
        /// 配置（推估）：臨路的西邊那一跨是樓梯、電梯和 1 樓的門廳；東邊兩跨是住戶（每層 2 戶的 1K），陽台朝南、共用走廊在北面。
        /// </summary>
        public const int ApartmentFloors = ApartmentElevatorSpec.FloorCount;
        /// <summary>每層樓高 2.95 公尺（日本的中高層公寓常見 2.9–3.0 m，推估）。</summary>
        public const float ApartmentStoryHeight = 2.95f;
        /// <summary>
        /// 1 樓地板高出路面 0.1 公尺（推估；玄關做成平的、沒有台階）。他家 5 樓的地板因此在 11.9 公尺，
        /// 和窗外夜景假設的高度（<see cref="ApartmentNightView.GroundY"/> = −12 公尺）一致。
        /// </summary>
        public const float ApartmentFirstFloorY = 0.1f;
        /// <summary>第 floor 層（1 起算）的地板高度；floor = 層數 + 1 就是屋頂（最上層的天花板樓板上面）。</summary>
        public static float ApartmentFloorY(int floor) => ApartmentFirstFloorY + (floor - 1) * ApartmentStoryHeight;
        public static float ApartmentRoofY => ApartmentFloorY(ApartmentFloors + 1);
        /// <summary>屋頂女兒牆的高度、樓梯間和電梯機房（塔屋）高出屋頂多少（推估）。</summary>
        public const float ApartmentParapetHeight = 1.1f;
        public const float ApartmentPenthouseHeight = 2.9f;

        /// <summary>
        /// 建築的範圍（含南面的陽台和北面的共用走廊）。西面（臨路、玄關那一面）離地界 2.6 公尺（門前的步道、植栽和遮雨棚），
        /// 東面離後面的地界 0.6 公尺；南面是陽台的外緣，北面是共用走廊的扶手牆。
        /// </summary>
        public const float ApartmentFrontX = 5.0f;
        public const float ApartmentBackX = 15.8f;
        public const float ApartmentZMin = 24.4f;
        public const float ApartmentZMax = 35.3f;
        /// <summary>西邊那一跨（樓梯、電梯、1 樓門廳）和住戶那兩跨的分界。</summary>
        public const float ApartmentCoreBackX = 9.4f;
        /// <summary>一戶的寬（他家的室內淨寬 3.05 公尺加上牆，見 <see cref="HisRoomSpec.UnitWidth"/>）。</summary>
        public const float ApartmentUnitWidth = 3.2f;
        /// <summary>陽台的深度（推估，同 <see cref="HisRoomSpec.BalconyDepth"/>）和共用走廊的寬（推估）。</summary>
        public const float ApartmentBalconyDepth = 1.2f;
        public const float ApartmentCorridorWidth = 1.3f;
        /// <summary>住戶本體（不含陽台、走廊）的南牆、北牆。</summary>
        public const float ApartmentUnitsZMin = ApartmentZMin + ApartmentBalconyDepth;
        public const float ApartmentUnitsZMax = ApartmentZMax - ApartmentCorridorWidth;

        /// <summary>
        /// 玄關：西面 1 樓的玻璃自動門（雙扇橫拉，開口寬 1.6、高 2.2 公尺，推估），兩側是固定玻璃，上面是採光的欄間；
        /// 門前有遮雨棚（從牆面伸出 <see cref="ApartmentCanopyDepth"/>）。玻璃面和門前的步道一樣寬（z 範圍）。
        /// </summary>
        public const float ApartmentDoorCenterZ = 29.8f;
        public const float ApartmentDoorWidth = 1.6f;
        public const float ApartmentDoorHeight = 2.2f;
        public const float ApartmentEntranceZMin = 28.2f;
        public const float ApartmentEntranceZMax = 31.4f;
        /// <summary>玻璃面（含欄間）的上緣。</summary>
        public const float ApartmentGlassTop = 2.6f;
        /// <summary>遮雨棚：伸出 2.0 公尺、下緣高 2.85 公尺（推估）。</summary>
        public const float ApartmentCanopyDepth = 2.0f;
        public const float ApartmentCanopyBottom = 2.85f;
        /// <summary>1 樓門廳（玻璃後面亮著燈的那一間）：z 範圍和天花板高度；電梯門在門廳的北牆上。</summary>
        public const float ApartmentLobbyZMin = 27.4f;
        public const float ApartmentLobbyZMax = 32.2f;
        public const float ApartmentLobbyCeiling = 2.75f;

        // ---- 可以走的範圍 ----

        /// <summary>玩家中心和牆、建築、圍籬至少保持的距離。</summary>
        public const float WallMargin = 0.30f;
        /// <summary>可以走的範圍的兩端（z）。再過去路還在，只是不能走；路在 ±44 轉彎。</summary>
        public const float WalkZMin = -38.5f;
        public const float WalkZMax = 38.5f;
        /// <summary>主要道路上可以走的 |x|。</summary>
        public const float MainWalkHalfWidth = RoadHalfWidth - WallMargin;
        /// <summary>停車場可以走的範圍（店面前方 0.3 公尺、南邊的牆、北邊的花台各留 0.3 公尺）。</summary>
        public const float LotWalkXMin = StoreFrontX + WallMargin;
        public const float LotWalkZMin = LotZMin + WallMargin;
        public const float LotWalkZMax = LotZMax - WallMargin;
        /// <summary>岔路口可以走進去的深度：從主要道路的地界往西 3.1 公尺（停止線再過去一點）。</summary>
        public const float SideWalkXMin = -RoadHalfWidth - 3.1f;
        /// <summary>相鄰的長方形重疊這麼多，接縫不會卡住。</summary>
        const float Overlap = 0.1f;

        /// <summary>公寓大樓門前的步道（從路邊走到自動門前）可以走的範圍：離玻璃面、兩側的植栽各 <see cref="WallMargin"/>。</summary>
        public static Rect ApartmentApproachWalk => Rect.MinMaxRect(MainWalkHalfWidth - Overlap, ApartmentEntranceZMin + WallMargin,
            ApartmentFrontX - WallMargin, ApartmentEntranceZMax - WallMargin);

        /// <summary>
        /// 可以走的範圍：主要道路（可以走到兩端）、便利商店的停車場、岔路口、公寓大樓門前的步道，扣掉電線桿、反射鏡、立式招牌、
        /// 資源回收箱、自行車、停著的車。每樣東西都留 <see cref="WallMargin"/>。
        /// </summary>
        public static RectWalkableArea CreateWalkable()
        {
            Rect approach = ApartmentApproachWalk;
            var area = new RectWalkableArea()
                .AddArea(-MainWalkHalfWidth, MainWalkHalfWidth, WalkZMin, WalkZMax)
                .AddArea(LotWalkXMin, -MainWalkHalfWidth + Overlap, LotWalkZMin, LotWalkZMax)
                .AddArea(SideWalkXMin, -MainWalkHalfWidth + Overlap, SideStreetZMin + WallMargin, SideStreetZMax - WallMargin)
                .AddArea(approach.xMin, approach.xMax, approach.yMin, approach.yMax);

            foreach (Rect r in Obstacles)
                area.Block(r.xMin - WallMargin, r.xMax + WallMargin, r.yMin - WallMargin, r.yMax + WallMargin);
            foreach (float z in UtilityPoleZ)
                area.BlockCircle(new Vector3(UtilityPoleX, 0f, z), UtilityPoleBaseRadius + WallMargin);
            area.BlockCircle(CurveMirror, CurveMirrorPoleRadius + WallMargin);
            area.BlockCircle(PoleSign, PoleSignRadius + WallMargin);
            return area;
        }

        /// <summary>停車場裡擋路的東西（不含邊距；x、y 是世界的 x、z）。</summary>
        public static IEnumerable<Rect> Obstacles
        {
            get
            {
                yield return TrashStation;
                yield return BicycleParking;
                yield return ParkedCar;
                yield return SecondCar;
            }
        }

        /// <summary>後照鏡伸出車身側面的距離（<see cref="HomeStreetCars"/> 的車都是 0.16 公尺以內）。</summary>
        public const float MirrorReach = 0.16f;

        /// <summary>停著的車佔的範圍（含後照鏡；x、y 是世界的 x、z）。</summary>
        public static Rect ParkedCar => Rect.MinMaxRect(ParkedCarFrontX, ParkedCarCenterZ - CarWidth / 2f - MirrorReach,
            ParkedCarFrontX + CarLength, ParkedCarCenterZ + CarWidth / 2f + MirrorReach);

        /// <summary>第 4 格那台車佔的範圍（含後照鏡；x、y 是世界的 x、z）。</summary>
        public static Rect SecondCar
        {
            get
            {
                HomeStreetCarShape shape = HomeStreetCarShape.For(SecondCarKind);
                float halfWidth = shape.Width / 2f + MirrorReach;
                float front = FrontXAtCarStop(SecondCarKind);
                return Rect.MinMaxRect(front, SecondCarCenterZ - halfWidth, front + shape.Length, SecondCarCenterZ + halfWidth);
            }
        }

        // ---- 出生點 ----

        public const string StoreFrontSpawnId = "store_front";
        public const string ApartmentEntranceSpawnId = "apartment_entrance";
        public const string HeroineWalkSpawnId = "heroine_walk";

        /// <summary><c>start</c>：從車站走過來的那一端，靠右（日本的道路交通法：沒有人行道時行人走右側，未查證），面向住處（+Z）。</summary>
        public static readonly Vector3 StartSpot = new Vector3(1.0f, 0f, -37.0f);
        public const float StartYaw = 0f;
        /// <summary><c>store_front</c>：便利商店自動門前的水泥地，面向店門（-X）。</summary>
        public static readonly Vector3 StoreFrontSpot = new Vector3(-8.7f, 0f, StoreDoorZ);
        public const float StoreFrontYaw = -90f;
        /// <summary>
        /// <c>apartment_entrance</c>：公寓大樓的自動門前 1.0 公尺（遮雨棚下的步道上），面向路（從大樓出來時站的位置）。
        /// 通勤流程把「回家」的出入口放在出生點背後 1.0 公尺，剛好就是自動門（<see cref="ApartmentDoorCenterZ"/>）。
        /// </summary>
        public static readonly Vector3 ApartmentEntranceSpot = new Vector3(ApartmentFrontX - 1.0f, 0f, ApartmentDoorCenterZ);
        public const float ApartmentEntranceYaw = FaceWest;
        /// <summary>
        /// <c>heroine_walk</c>：女主角在自動販賣機旁邊的路上（避開有按鈕那一台的正前方），面向從車站走來的玩家。
        /// 她周圍 0.6 公尺玩家走不進去（R13），路上還留 2 公尺以上可以走。
        /// </summary>
        public static readonly Vector3 HeroineWalkSpot = new Vector3(0.9f, 0f, -23.2f);
        public const float HeroineWalkYaw = 180f;

        // 以下三個是 M5 第四批（路線骨幹）加的：她還不會走路，一起走的路段用淡出淡入帶過，所以「走到了」的位置各放一個出生點。
        public const string JunctionSpawnId = "junction";
        public const string HeroineJunctionSpawnId = "heroine_junction";
        public const string HeroineEntranceSpawnId = "heroine_entrance";
        /// <summary>
        /// <c>junction</c>：送她到 T 字路口時你站的位置（主要道路上，路口的南邊一點），面向站在巷口的她。
        /// 她從這裡轉進巷子（往西），你繼續往北走約 12 公尺就是公寓大樓。
        /// </summary>
        public static readonly Vector3 JunctionSpot = new Vector3(0.2f, 0f, SideStreetCenterZ - 1.0f);
        public const float JunctionYaw = -48f;
        /// <summary><c>heroine_junction</c>：她在巷口（主要道路靠巷子那一側），面向你。兩人相距約 1.5 公尺。</summary>
        public static readonly Vector3 HeroineJunctionSpot = new Vector3(-0.9f, 0f, SideStreetCenterZ);
        public const float HeroineJunctionYaw = 132f;
        /// <summary>
        /// <c>heroine_entrance</c>：一起回你家時，她在公寓大樓門前的步道上（你站在 <c>apartment_entrance</c>，她在你的左前方約 1.2 公尺），面向你。
        /// </summary>
        public static readonly Vector3 HeroineEntranceSpot = new Vector3(ApartmentFrontX - 1.9f, 0f, ApartmentDoorCenterZ + 0.8f);
        public const float HeroineEntranceYaw = 130f;

        // ---- 乘客（路人）會站的位置 ----

        /// <summary>路人周圍玩家走不進去的半徑（之後的乘客系統；約 0.35 公尺）。</summary>
        public const float PassengerKeepOut = 0.35f;

        /// <summary>路人站的位置（都是站姿）：自動販賣機前（第 3 台）、店門口的資源回收箱旁、自行車停放處。</summary>
        public static readonly (Vector3 position, float yaw, string what)[] PassengerSpots =
        {
            (new Vector3(1.65f, 0f, VendingCentersZ[2]), 90f, "自動販賣機前"),
            (new Vector3(-9.15f, 0f, -4.2f), 90f, "店門口"),
            (new Vector3(-7.2f, 0f, BicycleParking.yMin - 0.65f), 0f, "自行車停放處"),
        };

        // ---- 測試用的路線（每一段都是直線） ----

        /// <summary>start → store_front（從女主角和自動販賣機前的路人旁邊經過，在店前斜穿到店門口）。</summary>
        public static readonly Vector3[] PathToStore =
        {
            StartSpot, new Vector3(0.0f, 0f, -30f), new Vector3(-0.3f, 0f, -20f), new Vector3(0.6f, 0f, -8f), new Vector3(-3.5f, 0f, -2.2f), StoreFrontSpot,
        };

        /// <summary>store_front → apartment_entrance（從停車場回到路上，經過 T 字路口，從路邊轉進大樓門前的步道，走到自動門前）。</summary>
        public static readonly Vector3[] PathToApartment =
        {
            StoreFrontSpot, new Vector3(-3.0f, 0f, 2.0f), new Vector3(-0.3f, 0f, 12f), new Vector3(0.0f, 0f, 27f),
            new Vector3(1.5f, 0f, ApartmentDoorCenterZ), ApartmentEntranceSpot,
        };

        // ---- 預算 ----

        /// <summary>即時燈光的上限（效能預算；路燈的光池、店面的燈光用真的燈，窗戶、招牌用發光材質）。</summary>
        public const int MaxRealtimeLights = 16;
        /// <summary>
        /// 合併網格（HomeStreet/Static）的數量上限：同材質、同區塊的東西合併成一個，這個數字大約就是繪製次數（不含陰影）。
        /// 加車子和街道小物之前是 270 個左右；新的東西大多用調色盤材質，不同顏色也合併在一起。
        /// </summary>
        public const int MaxStaticRenderers = 300;
        /// <summary>合併網格的三角形上限（加車子和街道小物之前約 9.7 萬）。</summary>
        public const int MaxStaticTriangles = 200000;
        /// <summary>沒有碰撞體的街道小物（盆栽、錶、牌子……）和可走範圍至少保持的距離（玩家身體的半徑，推估）。</summary>
        public const float ItemClearance = 0.15f;

        // ---- 道路與地塊（建造器和測試共用） ----

        /// <summary>主要道路（含兩端轉彎處的方塊）：x、y 是世界的 x、z。</summary>
        public static readonly Rect MainRoad = Rect.MinMaxRect(-RoadHalfWidth, -BendOuterZ, RoadHalfWidth, BendOuterZ);
        /// <summary>車站那一端轉彎後往西的路、住處那一端轉彎後往東的路、往西的岔路（都畫到霧裡）。</summary>
        public static readonly Rect StationBendRoad = Rect.MinMaxRect(-90f, -BendOuterZ, RoadHalfWidth, -BendInnerZ);
        public static readonly Rect HomeBendRoad = Rect.MinMaxRect(-RoadHalfWidth, BendInnerZ, 90f, BendOuterZ);
        public static readonly Rect SideStreet = Rect.MinMaxRect(-90f, SideStreetZMin, -RoadHalfWidth, SideStreetZMax);

        public static IEnumerable<Rect> Roads
        {
            get
            {
                yield return MainRoad;
                yield return StationBendRoad;
                yield return HomeBendRoad;
                yield return SideStreet;
            }
        }

        public enum LotKind
        {
            /// <summary>兩層樓的獨棟住宅（臨路有水泥磚牆或樹籬，大門關著）。</summary>
            House,
            /// <summary>第二排的住宅：只看得到屋頂和二樓，簡化（沒有圍牆）。</summary>
            BackHouse,
            /// <summary>一樓是拉下鐵捲門的小店、二樓住人；店門前放自動販賣機。</summary>
            Shop,
            /// <summary>住處的公寓大樓（8 層、有電梯，見 <see cref="ApartmentFloors"/>）。</summary>
            Apartment,
            /// <summary>便利商店（地塊只用來檢查重疊，建築另外建）。</summary>
            Store,
            /// <summary>月租停車場（住宅區很常見的小停車場：一排車位，車子倒車停進去、車頭朝路）。</summary>
            Parking,
        }

        /// <summary>
        /// 月租停車場（W3 那塊地）：沿著路一排 3 格（每格寬 2.5、深 5.0 公尺，同停車格），後面是水泥磚牆。
        /// 車子倒車停進去，後輪碰到車輪擋（短的車停得比較裡面）；中間那一格空著。招牌沒有字。
        /// </summary>
        public const string ParkingLotName = "W3";
        public const float ParkingStallWidth = 2.5f;
        public const float ParkingStallDepth = 5.0f;
        /// <summary>月租停車場後面那道牆（地塊座標的 z，地界在 0、往裡面是負的）和車輪擋的位置。</summary>
        public const float ParkingBackZ = -ParkingStallDepth - 0.9f;
        public const float ParkingCarStopZ = ParkingBackZ + 0.75f;

        /// <summary>倒車停進月租停車場、後輪碰到車輪擋（寬 0.15 公尺）時，車頭的位置（地塊座標的 z）。</summary>
        public static float ParkingCarFrontZ(HomeStreetCarKind kind)
        {
            HomeStreetCarShape shape = HomeStreetCarShape.For(kind);
            return ParkingCarStopZ + 0.075f + 0.01f + shape.WheelRadius + shape.WheelBase + shape.FrontOverhang;
        }

        /// <summary>月租停車場的車（由住處那一端數過來第 1、3 格；第 2 格空著）。</summary>
        public static readonly (int stall, HomeStreetCarKind kind, HomeStreetCarPaint paint)[] ParkingCars =
        {
            (0, HomeStreetCarKind.Minivan, HomeStreetCarPaint.Black),
            (2, HomeStreetCarKind.KeiWagon, HomeStreetCarPaint.Cream),
        };

        /// <summary>
        /// 一塊地：臨路那一邊的中點、面向道路的方向、寬（沿著路）、深（往裡面）。
        /// 地塊自己的座標：+Z 朝道路，地界在 z = 0，地塊在 z = -Depth 到 0 之間；+X 是面向道路時的右手邊。
        /// </summary>
        public readonly struct Lot
        {
            public readonly string Name;
            public readonly LotKind Kind;
            public readonly Vector3 FrontCenter;
            public readonly float FacingYaw;
            public readonly float Width;
            public readonly float Depth;
            /// <summary>左、右兩側要不要自己蓋界牆（相鄰的地塊只蓋一次）。</summary>
            public readonly bool LeftWall;
            public readonly bool RightWall;

            public Lot(string name, LotKind kind, Vector3 frontCenter, float facingYaw, float width, float depth, bool leftWall = false, bool rightWall = true)
            {
                Name = name;
                Kind = kind;
                FrontCenter = frontCenter;
                FacingYaw = facingYaw;
                Width = width;
                Depth = depth;
                LeftWall = leftWall;
                RightWall = rightWall;
            }

            public Quaternion Rotation => Quaternion.Euler(0f, FacingYaw, 0f);
            public Matrix4x4 Frame => Matrix4x4.TRS(FrontCenter, Rotation, Vector3.one);

            /// <summary>地塊在世界座標的範圍（x、y 是世界的 x、z）。</summary>
            public Rect Footprint
            {
                get
                {
                    Matrix4x4 f = Frame;
                    Vector3 a = f.MultiplyPoint3x4(new Vector3(-Width / 2f, 0f, 0f));
                    Vector3 b = f.MultiplyPoint3x4(new Vector3(Width / 2f, 0f, -Depth));
                    return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z));
                }
            }
        }

        const float FaceEast = 90f;
        const float FaceWest = -90f;
        const float FaceNorth = 0f;
        const float FaceSouth = 180f;
        const float WestDepth = 12f;
        const float EastDepth = 12.5f;

        static Lot West(string name, float zMin, float zMax, LotKind kind = LotKind.House, bool leftWall = false, bool rightWall = true) =>
            new Lot(name, kind, new Vector3(-RoadHalfWidth, 0f, (zMin + zMax) / 2f), FaceEast, zMax - zMin, WestDepth, leftWall, rightWall);

        static Lot East(string name, float zMin, float zMax, LotKind kind = LotKind.House, float depth = EastDepth, bool leftWall = false, bool rightWall = true) =>
            new Lot(name, kind, new Vector3(RoadHalfWidth, 0f, (zMin + zMax) / 2f), FaceWest, zMax - zMin, depth, leftWall, rightWall);

        /// <summary>地塊面向 -Z（臨路的那一邊在 z = frontZ）。</summary>
        static Lot FacingSouth(string name, float frontZ, float xMin, float xMax, float depth, LotKind kind = LotKind.House, bool leftWall = false, bool rightWall = true) =>
            new Lot(name, kind, new Vector3((xMin + xMax) / 2f, 0f, frontZ), FaceSouth, xMax - xMin, depth, leftWall, rightWall);

        /// <summary>地塊面向 +Z（臨路的那一邊在 z = frontZ）。</summary>
        static Lot FacingNorth(string name, float frontZ, float xMin, float xMax, float depth, LotKind kind = LotKind.House, bool leftWall = false, bool rightWall = true) =>
            new Lot(name, kind, new Vector3((xMin + xMax) / 2f, 0f, frontZ), FaceNorth, xMax - xMin, depth, leftWall, rightWall);

        /// <summary>
        /// 所有地塊。西側（-X）由車站往住處：轉角的住宅、3 戶、便利商店、岔路、3 戶；
        /// 東側（+X）：2 戶、小店（自動販賣機）、4 戶、公寓。兩端轉彎後、岔路兩側、第二排也都有住宅，擋住後面的空地。
        /// 西側地塊面向 +X 時，地塊的「右手邊」是 -Z（車站那一側）；東側相反。
        /// </summary>
        public static readonly Lot[] Lots =
        {
            // 西側第一排（面向 +X）
            West("W0", -BendInnerZ, -35.0f),
            West("W2", -35.0f, -24.5f),
            West("W3", -24.5f, -15.0f, LotKind.Parking),
            West("W4", -15.0f, LotZMin, leftWall: true),
            new Lot("Store", LotKind.Store, new Vector3(-RoadHalfWidth, 0f, (LotZMin + SideStreetZMin) / 2f), FaceEast,
                SideStreetZMin - LotZMin, -StoreBackX - RoadHalfWidth + 0.2f, false, false),
            West("W5", SideStreetZMax, 30.5f, rightWall: true),
            West("W6", 30.5f, 40.0f),
            West("W7", 40.0f, BendOuterZ, leftWall: true),

            // 東側第一排（面向 -X）
            East("E1a", -BendOuterZ, -40.5f, leftWall: true),
            East("E1b", -40.5f, -32.0f),
            East("E2", -32.0f, -21.0f, LotKind.Shop),
            East("E3", -21.0f, -10.5f),
            East("E4", -10.5f, 0.0f),
            East("E5", 0.0f, 11.0f),
            East("E6", 11.0f, 22.5f),
            East("E7", 22.5f, BendInnerZ, LotKind.Apartment, depth: 14f),

            // 車站那一端：正對直路的住宅（面向 +Z），以及轉彎後那條路北側的住宅（面向 -Z）
            FacingNorth("S1", -BendOuterZ, -8.6f, RoadHalfWidth, 11f),
            FacingNorth("S2", -BendOuterZ, -19.6f, -8.6f, 11f),
            FacingNorth("S3", -BendOuterZ, -30.6f, -19.6f, 11f, leftWall: true),
            FacingSouth("NW1", -BendInnerZ, -25.0f, -14.4f, 9f, leftWall: true),
            FacingSouth("NW2", -BendInnerZ, -35.5f, -25.0f, 9f),

            // 住處那一端：正對直路的住宅（面向 -Z），以及轉彎後那條路南側的住宅（面向 +Z）
            FacingSouth("N1", BendOuterZ, -RoadHalfWidth, 8.4f, 11f),
            FacingSouth("N2", BendOuterZ, 8.4f, 19.4f, 11f),
            FacingSouth("N3", BendOuterZ, 19.4f, 30.4f, 11f, leftWall: true),
            FacingNorth("SE1", BendInnerZ, 16.4f, 27.4f, 10f, leftWall: true),

            // 岔路兩側
            FacingSouth("NS1", SideStreetZMax, -24.9f, -14.4f, 10.5f, leftWall: true),
            FacingSouth("NS2", SideStreetZMax, -35.4f, -24.9f, 10.5f),
            FacingSouth("NS3", SideStreetZMax, -46.0f, -35.4f, 10.5f),
            FacingNorth("SS1", SideStreetZMin, -34.0f, -23.6f, 10f),
            FacingNorth("SS2", SideStreetZMin, -44.5f, -34.0f, 10f, leftWall: true),

            // 第二排（只看得到屋頂和二樓）
            new Lot("W2b", LotKind.BackHouse, new Vector3(-14.4f, 0f, -29.75f), FaceEast, 10.5f, 11f),
            new Lot("W3b", LotKind.BackHouse, new Vector3(-14.4f, 0f, -19.75f), FaceEast, 9.5f, 11f),
            new Lot("W4b", LotKind.BackHouse, new Vector3(-14.4f, 0f, -10.5f), FaceEast, 9.0f, 11f),
            new Lot("W6b", LotKind.BackHouse, new Vector3(-14.4f, 0f, 35.25f), FaceEast, 9.5f, 11f),
            new Lot("E1bb", LotKind.BackHouse, new Vector3(14.9f, 0f, -36.25f), FaceWest, 8.5f, 11f),
            new Lot("E2b", LotKind.BackHouse, new Vector3(14.9f, 0f, -26.5f), FaceWest, 11f, 11f),
            new Lot("E3b", LotKind.BackHouse, new Vector3(14.9f, 0f, -15.75f), FaceWest, 10.5f, 11f),
            new Lot("E4b", LotKind.BackHouse, new Vector3(14.9f, 0f, -5.25f), FaceWest, 10.5f, 11f),
            new Lot("E5b", LotKind.BackHouse, new Vector3(14.9f, 0f, 5.5f), FaceWest, 11f, 11f),
            new Lot("E6b", LotKind.BackHouse, new Vector3(14.9f, 0f, 16.75f), FaceWest, 11.5f, 11f),
            new Lot("E7b", LotKind.BackHouse, new Vector3(16.4f, 0f, 29f), FaceWest, 9f, 10f),
        };

        public static Lot FindLot(string name)
        {
            foreach (Lot lot in Lots)
                if (lot.Name == name) return lot;
            throw new KeyNotFoundException(name);
        }
    }
}
