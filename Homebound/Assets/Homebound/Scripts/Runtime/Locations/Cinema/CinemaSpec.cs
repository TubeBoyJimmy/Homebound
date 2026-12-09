using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 電影院（地點 cinema）的尺寸與配置：住家站附近一間迷你戲院的單廳放映廳（35 席），晚上的場次。
    /// 兩個主角下班後來看電影，並肩坐在最後一排靠走道的兩個位子。
    /// 地板是平的（玩家只會水平移動，y = 0），所以不是階梯式：銀幕掛得高（下緣 1.80 公尺），前排坐著的人不會擋到後排看銀幕下緣。
    /// <para>
    /// 數字後面註明來源（2026-12-09 查的公開資料）。「查過」是讀過原文的；「摘要」是只在搜尋結果的摘要裡看到、原頁（PDF）打不開或讀不出文字的；
    /// 「推估」是沒有查到可靠來源；「交辦」是交辦的人指定的範圍。
    /// [F1] 札幌市的火災預防條例第 57 條（劇場等的室內客席）：椅背的間隔 80 cm 以上、椅席的間隔（前排椅子最後面到後排椅子最前面的水平距離）35 cm 以上、
    ///      座位寬 40 cm 以上（摘要） https://www.city.sapporo.jp/shobo/yobo/jorei/documents/086-57jyo.pdf
    ///      廣島市（第 47 條）、大分市、福山市的火災預防條例是同樣的條文；橫濱市（第 60 條）的座位寬是 42 cm 以上（都是摘要）。
    /// [F2] 消防廳的通知（椅席的間隔和一排的基準席數：間隔 35–47 cm 是 8 + (間隔 − 35) 席，47 cm 以上 20 席；摘要）
    ///      https://www.fdma.go.jp/laws/tutatsu/assets/031216yo248.pdf
    /// [F3] 岐阜市的運用資料（座面會自己掀起來的椅子，照掀起來的樣子量水平距離；摘要）
    ///      https://www.city.gifu.lg.jp/_res/projects/default_project/_page_/001/031/495/234hinankanri.pdf
    /// [E1] Panasonic 的照明設計資料（誘導燈的分級）：標示面的高 A 級 0.4 m 以上、B 級 0.2 m 以上 0.4 m 未滿、C 級 0.1 m 以上 0.2 m 未滿（查過）
    ///      https://www2.panasonic.biz/jp/lighting/plam/manual/facilities/exit-sign/class/
    /// </para>
    /// 座標：後牆（放映窗那一面）的室內面是 z = 0，往銀幕是 +Z；中線是 x = 0（東是 +X）；地板 y = 0。
    /// 座位一排 7 個、5 排；第 0 排是最前排，第 4 排是最後一排。每排的座位從西（−X）往東數，第 0 個在最西邊。
    /// 出入口在後面：東牆最後面的那一段，直接通到最後一排後面的橫走道（從後方的橫走道進來）。
    /// 約會的兩個座位是最後一排東端（靠東側走道）的兩個，<c>heroine_row</c> 在它們正後方的橫走道上；
    /// 一進門（start 面向西、沿著橫走道）她就在正前方 1.4 公尺，約會的座位在右前方。
    /// </summary>
    public static class CinemaSpec
    {
        // ---- 介面：這些名稱是合約，流程的程式照這些名稱來找 ----

        public const string LocationId = "cinema";
        public const string DisplayName = "電影院";
        /// <summary>約會的座位裡她坐的那一個（最後一排、從走道數來第二個）：SeatSpot 的物件名稱。</summary>
        public const string HeroineDateSeatName = "date_seat_heroine";
        /// <summary>約會的座位裡玩家坐的那一個（最後一排、靠走道的那一個）：SeatSpot 的物件名稱。</summary>
        public const string PlayerDateSeatName = "date_seat_player";
        /// <summary>約會的兩個座位正後方、橫走道上的站立位置（出生點的 id）。她在這個地點的預設位置（第一個 heroine_* 出生點）。</summary>
        public const string HeroineRowSpawnId = "heroine_row";
        /// <summary>
        /// 東側走道上、約會座位前一排旁邊的站立位置（第二個 heroine_* 出生點；流程可以讓她在這裡等）。
        /// 它也讓約會座位正前方的兩個座位一定空著：背景觀眾不坐任何 heroine_* 出生點 1.2 公尺內的座位（乘客系統的規則），
        /// 所以從約會的座位看銀幕，不會被正前方坐著的人擋住（平面地板：真的人坐著頭頂約 1.35–1.4 m，比交辦假設的 1.25 m 高）。
        /// </summary>
        public const string HeroineAisleSpawnId = "heroine_aisle";
        /// <summary>其他座位的物件名稱（和其他地點一樣）。</summary>
        public const string SeatObjectName = "座位";

        // ---- 房間 ----

        /// <summary>室內寬 7.60 公尺（推估）：座位區 4.12 + 兩側走道各 1.70 + 牆板。交辦的參考是寬約 9 m；35 席的小廳用窄一點的比例，銀幕相對比較大。</summary>
        public const float Width = 7.60f;
        public const float HalfWidth = Width / 2f;
        /// <summary>後牆到前牆（銀幕後面那一面）11.25 公尺（推估；交辦的參考是深約 11 m）。</summary>
        public const float Depth = 11.25f;
        /// <summary>天花板高 4.60 公尺（推估；交辦的參考是高約 4.5 m）。</summary>
        public const float CeilingHeight = 4.60f;
        /// <summary>外牆的厚度（推估）。</summary>
        public const float WallThickness = 0.25f;
        /// <summary>兩側牆上吸音布板的厚度（推估）：走道的淨寬從布板表面量。</summary>
        public const float SidePanelDepth = 0.04f;
        /// <summary>側牆（布板表面）的 x：±這個值。</summary>
        public const float SideWallInner = HalfWidth - SidePanelDepth;
        /// <summary>牆下半的木板（踢腳到 0.95 m）的高度（推估）。</summary>
        public const float WainscotTop = 0.95f;
        /// <summary>側牆上緣的間接照明（燈槽）的高度（推估）：布板到這裡，上面是發光的燈槽。</summary>
        public const float CoveHeight = 3.90f;

        // ---- 銀幕、舞台 ----

        /// <summary>銀幕的寬高比 2.39：1（寬銀幕的比例，推估：迷你戲院常見的比例之一）。</summary>
        public const float ScreenAspect = 2.39f;
        /// <summary>銀幕寬 5.40 公尺（推估）：最後一排看過去約 33°、最前排約 65°。</summary>
        public const float ScreenWidth = 5.40f;
        public const float ScreenHeight = ScreenWidth / ScreenAspect;
        /// <summary>
        /// 銀幕下緣離地 1.80 公尺（交辦：至少 1.4 m）。平面地板：最後一排坐著的眼睛（座面上方 0.75 m）看銀幕下緣的視線，
        /// 經過前一排座位的上方時要高過坐著的人的頭頂（1.25 m）。至少要 1.58 m（見 <see cref="MinimumScreenBottom"/>），多留 0.22 m。
        /// </summary>
        public const float ScreenBottom = 1.80f;
        public const float ScreenTop = ScreenBottom + ScreenHeight;
        public const float ScreenCenterY = (ScreenBottom + ScreenTop) / 2f;
        /// <summary>銀幕的面（觀眾看到的那一面）的 z：裝在前牆前面 0.25 m 的框上。</summary>
        public const float ScreenZ = Depth - 0.25f;
        /// <summary>銀幕四周黑色遮幕的寬（推估）。</summary>
        public const float MaskingWidth = 0.16f;
        /// <summary>銀幕下面的矮舞台（推估）：深 1.0 m、高 0.40 m，整個寬度；前緣是 <see cref="StageFrontZ"/>。</summary>
        public const float StageDepth = 1.00f;
        public const float StageHeight = 0.40f;
        public const float StageFrontZ = Depth - StageDepth;
        /// <summary>銀幕兩側的布幔（深紅的絲絨）從銀幕的遮幕外緣到側牆。</summary>
        public const float CurtainInnerX = ScreenWidth / 2f + MaskingWidth + 0.04f;
        /// <summary>銀幕上方的橫幕的下緣（推估）。</summary>
        public const float ValanceBottom = 4.24f;

        // ---- 座位（劇場的固定椅） ----

        /// <summary>座面高 = 電車長椅的座面高（0.46；她的坐姿是照這個高度調的）。</summary>
        public const float SeatHeight = TrainCarSpec.SeatSurfaceHeight;
        /// <summary>座墊厚（推估）。</summary>
        public const float CushionThickness = 0.10f;
        /// <summary>座墊深 0.42（交辦：0.40–0.46）。</summary>
        public const float CushionDepth = 0.42f;
        /// <summary>相鄰兩個座位中心的距離 0.58（交辦：每個座位寬約 0.55–0.60；條例的座位寬 40–42 cm 以上 [F1]）。</summary>
        public const float SeatSpacing = 0.58f;
        /// <summary>座位之間的扶手寬（推估）。</summary>
        public const float ArmrestWidth = 0.06f;
        /// <summary>座墊寬：兩個扶手之間，左右各留 5 公釐的縫。</summary>
        public const float CushionWidth = SeatSpacing - ArmrestWidth - 0.01f;
        /// <summary>扶手上緣的高度（推估）。</summary>
        public const float ArmrestTop = 0.64f;
        /// <summary>扶手的前端比座墊前緣往後縮多少（座墊前緣的下面不能有比前緣更突出的東西）。</summary>
        public const float ArmrestSetback = 0.015f;
        /// <summary>椅背的下緣（轉軸）在座墊的後緣、座墊底面的高度；椅背往後仰 <see cref="BackrestTiltDegrees"/> 度。</summary>
        public const float BackrestPivotY = SeatHeight - CushionThickness;
        /// <summary>椅背頂端的高度 0.90（推估）：交辦要椅背不要太高（不擋後面的人看銀幕下緣）；一般劇場椅大約 1.0 m 上下。</summary>
        public const float BackrestTop = 0.90f;
        /// <summary>椅背的厚度（布面的墊子＋後面的殼，推估）。</summary>
        public const float BackrestThickness = 0.085f;
        /// <summary>椅背往後仰的角度（推估）。</summary>
        public const float BackrestTiltDegrees = 6f;
        /// <summary>椅背（斜的方塊）沿著它自己的方向量的長度。</summary>
        public static float BackrestLength => (BackrestTop - BackrestPivotY) / Mathf.Cos(BackrestTiltDegrees * Mathf.Deg2Rad);
        /// <summary>座位中心到椅背最後面（頂端的後緣）的水平距離。</summary>
        public static float RearOverhang
        {
            get
            {
                float tilt = BackrestTiltDegrees * Mathf.Deg2Rad;
                return CushionDepth / 2f + BackrestLength * Mathf.Sin(tilt) + BackrestThickness * Mathf.Cos(tilt);
            }
        }
        /// <summary>坐姿的髖關節離椅背約 0.13 公尺（同 TrainCarSpec.HipsFromBackrest）：臀部位置比座墊中心往後這麼多。</summary>
        public const float HipsBackOffset = CushionDepth / 2f - TrainCarSpec.HipsFromBackrest;
        /// <summary>她的大腿長（髖關節到膝蓋，公尺）。</summary>
        public const float ThighLength = 0.362f;
        /// <summary>坐著時膝蓋在座墊前緣前面多遠（要 ≥ 0.03）。</summary>
        public static float KneeAheadOfFrontEdge => -HipsBackOffset + ThighLength - CushionDepth / 2f;

        /// <summary>
        /// 前後兩排的間距 1.22 公尺（交辦：1.15–1.25）。條例的椅背間隔是 80 cm 以上 [F1]。
        /// </summary>
        public const float RowPitch = 1.22f;
        /// <summary>
        /// 排間的通道（座墊前緣到前一排椅背的最後面）的淨寬 = 0.66 公尺（交辦：至少 0.65，這一條算可走範圍）。
        /// 條例的椅席間隔是 35 cm 以上 [F1]；這裡的座位不會掀起來，所以照座墊放下來的樣子量（會自己掀起來的椅子才照掀起來的樣子量 [F3]）。
        /// 間隔 47 cm 以上時，兩側都有走道的一排最多 20 席 [F2]；這裡一排 7 席。
        /// </summary>
        public static float LegRoomWidth => RowPitch - CushionDepth / 2f - RearOverhang;
        public const int RowCount = 5;
        public const int SeatsPerRow = 7;
        public static int SeatCount => RowCount * SeatsPerRow;
        /// <summary>座位區（一排的外側扶手外緣）的 x：±這個值。</summary>
        public const float BlockHalfWidth = SeatsPerRow * SeatSpacing / 2f + ArmrestWidth / 2f;
        /// <summary>最後一排的後面（橫走道）的寬 1.60 公尺（交辦：至少 1.2）：後牆到最後一排椅背的最後面。</summary>
        public const float RearAisleWidth = 1.60f;
        /// <summary>最後一排的座位中心的 z。</summary>
        public static float BackRowZ => RearAisleWidth + RearOverhang;
        /// <summary>第 row 排（0 = 最前排）的座位中心的 z。</summary>
        public static float RowZ(int row) => BackRowZ + (RowCount - 1 - row) * RowPitch;
        /// <summary>一排裡第 index 個（0 = 最西邊）座位中心的 x。</summary>
        public static float SeatX(int index) => (index - (SeatsPerRow - 1) / 2f) * SeatSpacing;
        public const int BackRow = RowCount - 1;
        public const int FrontRow = 0;
        /// <summary>
        /// 站起來的時候往前（往銀幕）多少：排間通道的正中間（座墊前緣和前一排椅背中間）。
        /// 最前排沒有前一排，前面是很寬的橫走道，用同一個距離。
        /// </summary>
        public static float StandForward => (CushionDepth / 2f + (RowPitch - RearOverhang)) / 2f;

        /// <summary>兩側走道（座位區的外緣到側牆的布板）的淨寬。</summary>
        public static float SideAisleWidth => SideWallInner - BlockHalfWidth;
        /// <summary>最前排的前面到舞台的橫走道的淨寬。</summary>
        public static float FrontAisleWidth => StageFrontZ - (RowZ(FrontRow) + CushionDepth / 2f);

        /// <summary>
        /// 平面地板的視線：最後一排坐著的眼睛（座面上方 0.75 m）看銀幕下緣，經過前一排的座墊（後緣）時要高過 1.25 m（坐著的人的頭頂），
        /// 銀幕下緣至少要多高。所有排的「眼睛到前一排」的距離都一樣，最後一排離銀幕最遠，所以它最嚴。
        /// </summary>
        public static float MinimumScreenBottom
        {
            get
            {
                float eye = SeatHeight + SeatedEyeAboveSeat;
                float nearest = RowPitch - CushionDepth / 2f;
                float toScreen = ScreenZ - BackRowZ;
                return eye + (SeatedHeadTop - eye) * toScreen / nearest;
            }
        }
        /// <summary>坐著的眼睛在座面上方多高（交辦的檢查用 0.75 m）。</summary>
        public const float SeatedEyeAboveSeat = 0.75f;
        /// <summary>坐著的人頭頂的高度（交辦：約 1.25 m）。</summary>
        public const float SeatedHeadTop = 1.25f;

        /// <summary>一個座位：中心（地板上）、第幾排、第幾個、名稱、是不是約會的座位。全部面向銀幕（+Z）。</summary>
        public readonly struct Seat
        {
            public readonly string Name;
            public readonly int Row;
            public readonly int Index;
            /// <summary>座墊中心正下方的地板（y = 0）：就是 <c>SeatSpot.SitPosition</c>。</summary>
            public readonly Vector3 Center;
            public readonly bool IsDate;

            public Seat(string name, int row, int index, Vector3 center, bool isDate)
            {
                Name = name;
                Row = row;
                Index = index;
                Center = new Vector3(center.x, 0f, center.z);
                IsDate = isDate;
            }

            public Vector3 Facing => Vector3.forward;
            public Vector3 SitPosition => Center;
            /// <summary>座墊（方塊）的中心。</summary>
            public Vector3 CushionCenter => new Vector3(Center.x, SeatHeight - CushionThickness / 2f, Center.z);
            /// <summary>坐下時臀部（髖關節）的位置（水平方向；同 <c>SeatSpot.HipsPoint</c>）。</summary>
            public Vector3 HipsPoint => CushionCenter - Facing * HipsBackOffset;
            /// <summary>站起來之後站的位置（同 <c>SeatSpot.StandPosition</c>）：往前到排間通道的正中間。</summary>
            public Vector3 StandPosition => Center + Facing * StandForward;
            /// <summary>坐著的眼睛（座面上方 0.75 m；水平位置用座墊中心，比真的眼睛靠前一點，視線的檢查比較嚴）。</summary>
            public Vector3 Eye => new Vector3(Center.x, SeatHeight + SeatedEyeAboveSeat, Center.z);
        }

        /// <summary>約會的座位：最後一排、靠東側走道的兩個（玩家在走道那一端，她在旁邊往裡面）。</summary>
        public const int PlayerDateSeatIndex = SeatsPerRow - 1;
        public const int HeroineDateSeatIndex = SeatsPerRow - 2;

        /// <summary>全部 35 個座位（從最前排到最後一排、每排從西往東）。</summary>
        public static readonly Seat[] Seats = BuildSeats();

        static Seat[] BuildSeats()
        {
            var list = new List<Seat>();
            for (int row = 0; row < RowCount; row++)
            {
                for (int i = 0; i < SeatsPerRow; i++)
                {
                    string name = SeatObjectName;
                    bool date = false;
                    if (row == BackRow && i == PlayerDateSeatIndex) { name = PlayerDateSeatName; date = true; }
                    else if (row == BackRow && i == HeroineDateSeatIndex) { name = HeroineDateSeatName; date = true; }
                    list.Add(new Seat(name, row, i, new Vector3(SeatX(i), 0f, RowZ(row)), date));
                }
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

        // ---- 出入口、放映窗、出口的指示燈 ----

        /// <summary>
        /// 出入口：東牆最後面的那一段（正對後面的橫走道），寬 1.60、高 2.50 公尺（推估），沒有門。
        /// 外面是一小段往東、再往北轉的前室（遮光：從廳裡看不到外面），開口兩側掛著拉開的遮光門簾。「離開」的按壓目標（寬 1.4、高 2.4）整個在開口裡。
        /// 放在東牆而不是後牆：一進門面向橫走道，她（heroine_row）就在正前方、約會的座位在右前方（放在後牆的話，她在進門的人的正左邊、看不到）。
        /// </summary>
        public const float EntranceCenterZ = 0.95f;
        public const float EntranceWidth = 1.60f;
        public const float EntranceHeight = 2.50f;
        public const float EntranceMinZ = EntranceCenterZ - EntranceWidth / 2f;
        public const float EntranceMaxZ = EntranceCenterZ + EntranceWidth / 2f;
        /// <summary>前室（出入口外面的一小段走廊）的長度和天花板高（推估）。</summary>
        public const float VestibuleLength = 1.90f;
        public const float VestibuleHeight = 2.70f;

        /// <summary>後牆上方的放映窗（推估）：中心在中線上、高 3.55 m，寬 0.50、高 0.34 m。放映機的鏡頭在窗後 0.70 m。</summary>
        public static readonly Vector3 PortCenter = new Vector3(0f, 3.55f, 0f);
        public const float PortWidth = 0.50f;
        public const float PortHeight = 0.34f;
        public static Vector3 LensPoint => PortCenter + Vector3.back * 0.70f;

        /// <summary>
        /// 出口的指示燈：出入口上方、發綠光的方塊（寬 0.40、高 0.20、厚 0.08）。只是一個綠色的方塊，沒有字、沒有人形的圖案。
        /// 高 0.20 m 是避難口誘導燈 B 級的下限（標示面的高 0.2 m 以上 [E1]）。
        /// </summary>
        public static readonly Vector3 ExitSignSize = new Vector3(0.08f, 0.20f, 0.40f);
        public static Vector3 ExitSignCenter => new Vector3(HalfWidth - ExitSignSize.x / 2f, EntranceHeight + 0.26f, EntranceCenterZ);

        // ---- 出生點 ----

        /// <summary>start：出入口內側 1.0 公尺，面向廳裡（西，背對出入口；沿著後面的橫走道）。流程會在它正後方 1.0 公尺、高 1.2 公尺放「離開」的按壓目標。</summary>
        public static readonly Vector3 StartSpot = new Vector3(HalfWidth - 1.00f, 0f, EntranceCenterZ);
        public const float StartYaw = 270f;
        /// <summary>「離開」的按壓目標（由流程放，這裡只記數字給測試用）：start 正後方多遠、多高、多大（寬 × 高 × 深）。</summary>
        public const float ExitBehindStart = 1.0f;
        public const float ExitHeight = 1.2f;
        public static readonly Vector3 ExitSize = new Vector3(1.4f, 2.4f, 0.4f);
        public static Vector3 ExitCenter => StartSpot - Quaternion.Euler(0f, StartYaw, 0f) * Vector3.forward * ExitBehindStart + Vector3.up * ExitHeight;

        /// <summary>
        /// heroine_row 在約會的兩個座位正後方多遠：兩個座位離它都是 0.95 公尺（要 ≤ 1.0），
        /// 再往裡面的第三個座位離它 1.25 公尺（> 1.2：背景觀眾可以坐）。
        /// </summary>
        public const float HeroineRowBehind = 0.90f;
        /// <summary>heroine_row：約會的兩個座位正後方、橫走道上（兩個座位的中間），面向銀幕。</summary>
        public static Vector3 HeroineRowSpot => new Vector3((SeatX(HeroineDateSeatIndex) + SeatX(PlayerDateSeatIndex)) / 2f, 0f, BackRowZ - HeroineRowBehind);
        public const float HeroineRowYaw = 0f;
        /// <summary>
        /// heroine_aisle：東側走道上、約會座位前一排（第 3 排）的東端旁邊，面向銀幕。
        /// 第 3 排東端的兩個座位（約會座位的正前方）離它不到 1.2 m，再往裡面、往前的座位都超過 1.2 m。
        /// </summary>
        public static Vector3 HeroineAisleSpot => new Vector3(BlockHalfWidth + 0.24f, 0f, RowZ(BackRow - 1) - 0.07f);
        public const float HeroineAisleYaw = 0f;

        /// <summary>
        /// 站著的人（PassengerSpot，1 個）：出入口旁邊、東側走道靠牆的地方，面向銀幕（像剛進來、站著等眼睛習慣黑暗的人）。
        /// 不在「離開」的範圍、不擋從 start 到約會座位的路、不在約會座位看銀幕的視線裡；離 start 超過 0.9 m、離兩個 heroine_* 出生點都超過 1.2 m。
        /// </summary>
        public static readonly Vector3 StandingSpot = new Vector3(3.30f, 0f, 2.05f);
        public const float StandingYaw = 0f;

        // ---- 可走範圍 ----

        /// <summary>可走範圍和家具（座位、舞台）之間留的距離：頭的半徑 0.12 公尺再加 3 公分（地點的共通檢查用半徑 0.12 的膠囊）。</summary>
        public const float FurnitureClearance = 0.15f;
        /// <summary>玩家中心和牆（布板）保持的距離。</summary>
        public const float WallMargin = 0.20f;
        /// <summary>玩家中心和後牆保持的距離（後牆有木條的擴散板、牆腳的腳燈）。</summary>
        public const float RearWallMargin = 0.35f;
        /// <summary>玩家中心和出入口那一段東牆保持的距離：「離開」的按壓目標從牆面往廳裡伸出 0.2 公尺，鏡頭不能進到它裡面。</summary>
        public const float EntranceWallMargin = 0.35f;

        /// <summary>
        /// 可走範圍：後面的橫走道、兩側的走道、最前排前面的橫走道，加上每一排前面的排間通道（這個地點的例外：0.66 m 寬的腳前空間也算可走範圍，
        /// 座位站起來的位置就在這裡）。每一塊都離座位、舞台、牆保持上面的距離，所以不會穿過任何實心的東西。
        /// </summary>
        public static RectWalkableArea CreateWalkable()
        {
            float wall = SideWallInner - WallMargin;
            float aisleInner = BlockHalfWidth + FurnitureClearance;
            float front = StageFrontZ - FurnitureClearance;
            var area = new RectWalkableArea()
                .AddArea(-wall, wall, RearWallMargin, RearAisleWidth - FurnitureClearance)
                .AddArea(-wall, -aisleInner, RearWallMargin, front)
                .AddArea(aisleInner, wall, RearWallMargin, front)
                .AddArea(-wall, wall, RowZ(FrontRow) + CushionDepth / 2f + FurnitureClearance, front);
            // 排間的通道：每一排（最前排以外）座墊前緣到前一排椅背之間，兩端和兩側走道重疊 5 公分
            for (int row = 1; row < RowCount; row++)
            {
                float z0 = RowZ(row) + CushionDepth / 2f + FurnitureClearance;
                float z1 = RowZ(row - 1) - RearOverhang - FurnitureClearance;
                area.AddArea(-aisleInner - 0.05f, aisleInner + 0.05f, z0, z1);
            }
            // 出入口前面：「離開」的按壓目標（寬 1.4）伸進來 0.2 公尺，再留頭的半徑
            area.Block(HalfWidth - EntranceWallMargin, HalfWidth, EntranceCenterZ - ExitSize.x / 2f - 0.12f, EntranceCenterZ + ExitSize.x / 2f + 0.12f);
            return area;
        }

        /// <summary>第 row 排前面的排間通道（可走的那一條）的 z 範圍；最前排是前面的橫走道。</summary>
        public static (float zMin, float zMax) RowAisle(int row)
        {
            float z0 = RowZ(row) + CushionDepth / 2f + FurnitureClearance;
            float z1 = row == FrontRow ? StageFrontZ - FurnitureClearance : RowZ(row - 1) - RearOverhang - FurnitureClearance;
            return (z0, z1);
        }

        /// <summary>從 start 走到 heroine_row 的路線：沿著後面的橫走道往西。</summary>
        public static Vector3[] PathToHeroineRow => new[] { StartSpot, HeroineRowSpot };

        /// <summary>從 start 走到 date_seat_player 站起來的位置：先沿東側走道往前，再往西進最後一排前面的通道。</summary>
        public static Vector3[] PathToPlayerSeat => new[]
        {
            StartSpot,
            new Vector3(BlockHalfWidth + 0.45f, 0f, PlayerDateSeat.StandPosition.z),
            PlayerDateSeat.StandPosition,
        };

        /// <summary>室內的範圍（牆的內面；高度到天花板）。</summary>
        public static Bounds InteriorBounds => new Bounds(new Vector3(0f, CeilingHeight / 2f, Depth / 2f), new Vector3(Width, CeilingHeight, Depth));

        // ---- 燈（位置；亮度和顏色在 CinemaLighting） ----

        /// <summary>跟著銀幕變的燈：在銀幕前 0.5 m、銀幕中心的高度，朝向觀眾席的中間（第 2 排附近、坐著的臉的高度）。</summary>
        public static Vector3 ScreenLightPosition => new Vector3(0f, ScreenCenterY, ScreenZ - 0.50f);
        public static Vector3 ScreenLightTarget => new Vector3(0f, 1.20f, RowZ(2));
    }
}
