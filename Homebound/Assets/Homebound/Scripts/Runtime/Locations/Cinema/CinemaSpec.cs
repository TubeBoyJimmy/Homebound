using System.Collections.Generic;
using UnityEngine;
using Homebound.Runtime.Player;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 電影院（地點 cinema）的尺寸與配置（2026-12-10 第八批重做）：住家站附近一間電影院的小廳（70 席），晚上的場次。
    /// 使用者坐在約會的座位上覺得「銀幕太小、比例不對」：照真實影廳的幾何重做——銀幕幾乎佔滿正面的牆（1.85:1）、階梯式的座位、從約會的座位看銀幕約 40.6°。
    /// <para>
    /// 數字後面註明來源（2026-12-10 查的；整理在 tools-cinema2/results/reference.md）。「查過」是讀過原文的；「摘要」是只在二手資料或搜尋摘要裡看到的；
    /// 「推估」是沒有查到可靠來源；「實測」是量這個專案的乘客模型；「交辦」是交辦的人指定的。
    /// [U] UNIC《Cinema Auditorium Design》v1.0（R. Gjestland，2019）：坐著的眼睛 1.2 m、視線淨空 c（好 ≥ 200 mm、可接受 150–200 mm）、
    ///     每一排的升高用固定 c 的公式算、第一排看銀幕中心 &lt; 25°、排距 ≥ 1.2 m、銀幕兩側要留 0.3 + 0.05 × 銀幕寬、走道沿牆要有扶手、
    ///     階梯的一階通常不超過約 200 mm、最後一排後面的橫走道（查過） https://unic-cinemas.org/fileadmin/CinemaAuditoriumDesign_v1.0.pdf
    /// [S] SMPTE EG-18-1994（2003 撤回）：最後一排的水平視角 ≥ 30°、第一排看銀幕上緣的仰角 ≤ 35°（摘要：原文是掃描圖，讀不到；數字取自引用它的網頁）
    /// [T] THX：最遠的座位的水平視角 36°（摘要：THX 的網頁擋自動讀取，取自引用它的網頁）
    /// [F1] 札幌市等的火災預防條例：いす背の間隔 80 cm 以上、いす席の間隔 35 cm 以上、座位寬 40 cm 以上（摘要）
    /// [F2] 消防廳的通知：基準席數 8 +（間隔 − 35）席、最多 20 席；只有一側有縱通路時減半；縱通路寬 80 cm 以上（只有一側是座位時 60 cm）（摘要）
    /// [E1] Panasonic 的照明設計資料（誘導燈的分級）：標示面的高 B 級 0.2 m 以上 0.4 m 未滿（查過）
    /// [M] 這個專案的 6 種乘客模型、19 位坐在 0.46 m 的座位上：眼睛離地 1.05–1.14 m、頭頂（含頭髮）1.21–1.30 m（實測，results/seated-heads.txt）
    /// </para>
    /// 座標：後牆的室內面是 z = 0，往銀幕是 +Z；中線是 x = 0（東是 +X）。
    /// <b>y = 0 是最上面那一層</b>：後面的橫走道、出入口、最後一排。往銀幕一排比一排低一階（<see cref="RiserHeights"/>），最前排和前面的橫走道在 y = −0.68。
    /// 玩家、她的出生點、約會的座位都在 y = 0 那一層（流程照 y = 0 放人）；走到下面幾排時，玩家的高度由 <see cref="CinemaTiers"/> 照 <see cref="WalkHeightAt"/> 放到階梯上。
    /// <para>
    /// 為什麼最前排只低 0.68 m（真實的階梯式影廳常常更陡）：地點的共通檢查（LocationAudit）從 y = 0、眼睛 1.5 m、準心 2 m 檢查每一個座位對不對得到，
    /// 座墊中心最低只能到 y ≈ −0.40（最前排的地板 ≥ −0.80）。所以只做 5 排，每一階照 UNIC 的公式算到剛好夠（視線淨空 c ≈ 0.17 m），
    /// 而且最前排離銀幕夠遠（8.2 m，看銀幕上緣 34.7°），銀幕下緣比最前排的眼睛高 0.40 m。
    /// </para>
    /// 座位一排 14 個（中間走道兩邊各 7 個）、5 排；第 0 排是最前排，第 4 排是最後一排。每排的座位從西（−X）往東數，0–6 在西邊、7–13 在東邊。
    /// 出入口在後牆的正中間（放映窗的下面），一進來就是最後一排後面的橫走道、中間走道的最上面。約會的兩個座位是最後一排、中間走道東邊的兩個（玩家靠走道）。
    /// </summary>
    public static class CinemaSpec
    {
        // ---- 介面：這些名稱是合約，流程的程式照這些名稱來找 ----

        public const string LocationId = "cinema";
        public const string DisplayName = "電影院";
        /// <summary>約會的座位裡她坐的那一個（最後一排、從中間走道數來第二個）：SeatSpot 的物件名稱。</summary>
        public const string HeroineDateSeatName = "date_seat_heroine";
        /// <summary>約會的座位裡玩家坐的那一個（最後一排、靠中間走道的那一個）：SeatSpot 的物件名稱。</summary>
        public const string PlayerDateSeatName = "date_seat_player";
        /// <summary>約會的兩個座位後面、橫走道上的站立位置（出生點的 id）。她在這個地點的預設位置（第一個 heroine_* 出生點）。</summary>
        public const string HeroineRowSpawnId = "heroine_row";
        /// <summary>
        /// 中間走道最上面那一段（最後一排那一層）的站立位置（第二個 heroine_* 出生點）。流程沒有用它放人；
        /// 它讓約會座位附近的幾個位子空著：背景觀眾不坐任何 heroine_* 出生點 1.2 公尺內的座位（乘客系統的規則），
        /// 所以約會座位的走道對面、玩家正前方的位子不會有人（交辦：不要圍著約會的座位）。
        /// </summary>
        public const string HeroineAisleSpawnId = "heroine_aisle";
        /// <summary>其他座位的物件名稱（和其他地點一樣）。</summary>
        public const string SeatObjectName = "座位";

        // ---- 查到的建議值（檢查、測試用） ----

        /// <summary>坐著的眼睛離地的參考高度 1.20 m（[U] 6.7：視線淨空、第一排的仰角都用它）。</summary>
        public const float ReferenceEyeHeight = 1.20f;
        /// <summary>玩家坐著時眼睛離座位地板多高（桌面玩家的設定；VR 用頭盔的實際高度）。</summary>
        public const float PlayerSeatedEyeHeight = FirstPersonController.SeatedEyeHeight;
        /// <summary>視線淨空 c：可接受 ≥ 0.15 m、好 ≥ 0.20 m（[U] 6.7）。</summary>
        public const float AcceptableSightlineClearance = 0.15f;
        public const float GoodSightlineClearance = 0.20f;
        /// <summary>第一排看銀幕上緣的仰角上限 35°（[S]）。</summary>
        public const float MaxFrontRowTopElevation = 35f;
        /// <summary>第一排（眼睛 1.2 m）看銀幕中心的仰角上限 25°（[U] 6.3）。</summary>
        public const float MaxFrontRowCenterElevation = 25f;
        /// <summary>約會的座位看銀幕的水平視角至少 40°（交辦；[T] 最遠的座位 36°、[S] 最後一排 ≥ 30°）。</summary>
        public const float MinDateSeatViewingAngle = 40f;
        /// <summary>銀幕寬 ÷ 廳寬至少 0.85（交辦）。</summary>
        public const float MinScreenToHallWidth = 0.85f;
        /// <summary>坐著的人頭頂（含頭髮）離座位地板 1.30 m（[M]：19 位裡最高 1.297 m）。</summary>
        public const float SeatedHeadTop = 1.30f;
        /// <summary>
        /// 共通檢查（LocationAudit.CanAimAt）對得到座位的最低地板：站在 y = 0、眼睛 1.5 m、準心 2 m（留 5 公分）、離座墊中心水平 0.45 m，
        /// 座墊中心（地板 + 0.41）要在眼睛下方 1.897 m 以內 → 地板 ≥ −0.80。設計再留 5 公分：最前排的地板不低於 −0.75。
        /// </summary>
        public const float LowestSeatFloorLimit = -0.75f;

        // ---- 房間 ----

        /// <summary>室內寬 11.40 公尺（交辦：10–12 m）：座位區兩塊各 4.12 + 中間走道 1.00 + 兩側走道各 1.04 + 牆的布板。</summary>
        public const float Width = 11.40f;
        public const float HalfWidth = Width / 2f;
        /// <summary>外牆的厚度（推估）。</summary>
        public const float WallThickness = 0.25f;
        /// <summary>兩側牆上吸音布板的厚度（推估）：走道的淨寬從布板表面量。</summary>
        public const float SidePanelDepth = 0.04f;
        /// <summary>側牆（布板表面）的 x：±這個值。</summary>
        public const float SideWallInner = HalfWidth - SidePanelDepth;
        /// <summary>天花板的高度（y，從最上面那一層量）7.00：銀幕上緣 6.21 + 遮幕 0.16 + 上方的橫幕（交辦：銀幕頂上還有布幔的空間）。最前排的地板到天花板 7.68 m。</summary>
        public const float CeilingHeight = 7.00f;
        /// <summary>牆下半的木板（踢腳到 0.95 m，從那一段的地板量）的高度（推估）。</summary>
        public const float WainscotTop = 0.95f;
        /// <summary>側牆上緣的間接照明（燈槽）的高度（y，推估）：布板到這裡，上面是發光的燈槽。</summary>
        public const float CoveHeight = 6.30f;

        // ---- 座位（劇場的固定椅；高度都從那一排的地板量） ----

        /// <summary>座面高 = 電車長椅的座面高（0.46，從那一排的地板量；她的坐姿是照這個高度調的）。</summary>
        public const float SeatHeight = TrainCarSpec.SeatSurfaceHeight;
        /// <summary>座墊厚（推估）。</summary>
        public const float CushionThickness = 0.10f;
        /// <summary>座墊深 0.42（交辦：0.40–0.46）。</summary>
        public const float CushionDepth = 0.42f;
        /// <summary>相鄰兩個座位中心的距離 0.58（[U] 7.2.2：共用扶手 500–750 mm；[F1] 座位寬 40 cm 以上）。</summary>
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
        /// <summary>椅背頂端的高度 0.90（推估）：比坐著的眼睛低很多，不擋後面的人。</summary>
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

        /// <summary>前後兩排的間距 1.22 公尺（[U] 7.1：一般的座位 1200 mm 以上；[F1] 椅背間隔 80 cm 以上）。</summary>
        public const float RowPitch = 1.22f;
        /// <summary>
        /// 排間的通道（座墊前緣到前一排椅背的最後面）的淨寬 = 0.66 公尺（這一條也是可走範圍；座位站起來的位置在這裡）。
        /// [F1] 椅席間隔 35 cm 以上；[F2] 間隔 47 cm 以上時，兩側有走道的一排最多 20 席：這裡一塊 7 席。
        /// </summary>
        public static float LegRoomWidth => RowPitch - CushionDepth / 2f - RearOverhang;
        public const int RowCount = 5;
        /// <summary>一塊（中間走道的一邊）7 席：[U] 7.6 一塊和牆之間不超過 10 席；[F2] 只有一側有縱通路時基準席數減半（20 → 10）。</summary>
        public const int SeatsPerBlock = 7;
        public const int SeatsPerRow = 2 * SeatsPerBlock;
        public static int SeatCount => RowCount * SeatsPerRow;
        public const int BackRow = RowCount - 1;
        public const int FrontRow = 0;

        /// <summary>中間走道的淨寬 1.00（兩塊座位的扶手外緣之間；[F2] 兩側是座位的縱通路 80 cm 以上）。</summary>
        public const float CenterAisleWidth = 1.00f;
        /// <summary>一塊座位（7 席，兩端的扶手外緣之間）的寬。</summary>
        public const float BlockWidth = SeatsPerBlock * SeatSpacing + ArmrestWidth;
        /// <summary>座位區靠中間走道那一邊的 x：±這個值。</summary>
        public const float BlockInnerX = CenterAisleWidth / 2f;
        /// <summary>座位區靠牆那一邊（一排的外側扶手外緣）的 x：±這個值。</summary>
        public const float BlockOuterX = BlockInnerX + BlockWidth;
        /// <summary>兩側走道（座位區的外緣到側牆的布板）的淨寬（[F2] 只有一側是座位的縱通路 60 cm 以上；交辦：至少 0.9）。</summary>
        public static float SideAisleWidth => SideWallInner - BlockOuterX;

        /// <summary>
        /// 每一階的升高（公尺）：RiserHeights[k] 是第 k 排到第 k + 1 排升高多少。照 [U] 6.7 的公式（每一排的視線淨空都一樣，c = 0.17 m）算出來、取到公分：
        /// 0.135、0.157、0.177、0.195 → 0.14、0.16、0.18、0.20（前面的低、後面的高；[U] 6.8：一階通常不超過約 200 mm，所以走道每一排一階）。
        /// </summary>
        public static readonly float[] RiserHeights = { 0.14f, 0.16f, 0.18f, 0.20f };

        /// <summary>第 row 排的地板（y）：最後一排是 0，往前每一排低一階。</summary>
        public static float RowFloor(int row)
        {
            float y = 0f;
            for (int k = row; k < RowCount - 1; k++) y -= RiserHeights[k];
            return y;
        }

        /// <summary>最低的地板（最前排、前面的橫走道、舞台前面）。</summary>
        public static float LowestFloor => RowFloor(FrontRow);

        /// <summary>最後一排的後面（橫走道）的寬 1.60 公尺（交辦：至少 1.2）：後牆到最後一排椅背的最後面。</summary>
        public const float RearAisleWidth = 1.60f;
        /// <summary>最後一排的座位中心的 z。</summary>
        public static float BackRowZ => RearAisleWidth + RearOverhang;
        /// <summary>第 row 排（0 = 最前排）的座位中心的 z。</summary>
        public static float RowZ(int row) => BackRowZ + (RowCount - 1 - row) * RowPitch;

        /// <summary>階梯的前緣離前一排椅背的最後面多遠（階梯的垂直面就在前一排的椅背後面）。</summary>
        public const float RiserGap = 0.03f;
        /// <summary>
        /// 第 row 排那一層的前緣（往下到第 row − 1 排那一層的那一階）的 z：就在第 row − 1 排椅背的後面。第 0 排那一層一路到前牆。
        /// 每一層從上一個前緣（第 row + 1 排那一層的前緣；最後一排是後牆）開始。
        /// </summary>
        public static float RiserZ(int row) => RowZ(row - 1) - RearOverhang - RiserGap;
        /// <summary>第 row 排那一層的 z 範圍（整個廳寬都是同一層：走道每一排一階）。</summary>
        public static (float zMin, float zMax) PlatformRange(int row)
        {
            float zMin = row == BackRow ? 0f : RiserZ(row + 1);
            float zMax = row == FrontRow ? Depth : RiserZ(row);
            return (zMin, zMax);
        }

        /// <summary>z 這個位置的地板高度（y）：照階梯一層一層（整個廳寬一樣；舞台以外）。</summary>
        public static float FloorAt(float z)
        {
            for (int row = BackRow; row > FrontRow; row--)
                if (z < RiserZ(row)) return RowFloor(row);
            return RowFloor(FrontRow);
        }

        /// <summary>走路時眼睛跟著的地板高度：和 <see cref="FloorAt"/> 一樣，只是在每一階前後 <see cref="StepBlend"/> 公尺內平滑地接過去（鏡頭不會一下跳 0.2 m）。</summary>
        public static float WalkHeightAt(float z)
        {
            for (int row = BackRow; row > FrontRow; row--)
            {
                float edge = RiserZ(row);
                if (z < edge - StepBlend) return RowFloor(row);
                if (z <= edge + StepBlend)
                {
                    float t = CinemaPicture.SmoothStep(edge - StepBlend, edge + StepBlend, z);
                    return Mathf.Lerp(RowFloor(row), RowFloor(row - 1), t);
                }
            }
            return RowFloor(FrontRow);
        }
        /// <summary>走過一階時鏡頭平滑過渡的半寬（公尺）。</summary>
        public const float StepBlend = 0.15f;

        /// <summary>座位在 x 方向的編號 index（0–13，西到東）的中心 x。</summary>
        public static float SeatX(int index)
        {
            const float first = BlockInnerX + ArmrestWidth / 2f + SeatSpacing / 2f;
            return index < SeatsPerBlock
                ? -(first + (SeatsPerBlock - 1 - index) * SeatSpacing)
                : first + (index - SeatsPerBlock) * SeatSpacing;
        }

        /// <summary>
        /// 站起來的時候往前（往銀幕）多少：排間通道的正中間（座墊前緣和前一排椅背中間）。
        /// 最前排沒有前一排，前面是很寬的橫走道，用同一個距離。
        /// </summary>
        public static float StandForward => (CushionDepth / 2f + (RowPitch - RearOverhang)) / 2f;

        /// <summary>一個座位：中心（y = 0，同 SeatSpot.SitPosition）、那一排的地板、第幾排、第幾個、名稱、是不是約會的座位。全部面向銀幕（+Z）。</summary>
        public readonly struct Seat
        {
            public readonly string Name;
            public readonly int Row;
            public readonly int Index;
            /// <summary>座墊中心正下方、y = 0（同 <c>SeatSpot.SitPosition</c>：流程一律用 y = 0 的位置）。</summary>
            public readonly Vector3 Center;
            /// <summary>這一排的地板高度（y）。</summary>
            public readonly float Floor;
            public readonly bool IsDate;

            public Seat(string name, int row, int index, Vector3 center, float floor, bool isDate)
            {
                Name = name;
                Row = row;
                Index = index;
                Center = new Vector3(center.x, 0f, center.z);
                Floor = floor;
                IsDate = isDate;
            }

            public Vector3 Facing => Vector3.forward;
            public Vector3 SitPosition => Center;
            /// <summary>座墊中心正下方的地板。</summary>
            public Vector3 FloorCenter => new Vector3(Center.x, Floor, Center.z);
            /// <summary>座墊（方塊）的中心。</summary>
            public Vector3 CushionCenter => new Vector3(Center.x, Floor + SeatHeight - CushionThickness / 2f, Center.z);
            /// <summary>座面的高度（y）。</summary>
            public float Surface => Floor + SeatHeight;
            /// <summary>坐下時臀部（髖關節）的位置（水平方向；同 <c>SeatSpot.HipsPoint</c>）。</summary>
            public Vector3 HipsPoint => CushionCenter - Facing * HipsBackOffset;
            /// <summary>站起來之後站的位置（同 <c>SeatSpot.StandPosition</c>，y = 0）：往前到排間通道的正中間。</summary>
            public Vector3 StandPosition => Center + Facing * StandForward;
            /// <summary>坐著的眼睛（參考高度 1.20 m；水平位置用座墊中心，和玩家的鏡頭一樣）。</summary>
            public Vector3 Eye => new Vector3(Center.x, Floor + ReferenceEyeHeight, Center.z);
            /// <summary>玩家坐在這裡時的眼睛（1.15 m）。</summary>
            public Vector3 PlayerEye => new Vector3(Center.x, Floor + PlayerSeatedEyeHeight, Center.z);
            /// <summary>坐著的人頭頂（含頭髮）的最高點。</summary>
            public Vector3 HeadTop => new Vector3(Center.x, Floor + SeatedHeadTop, Center.z);
        }

        /// <summary>約會的座位：最後一排、中間走道東邊的兩個（玩家靠走道，她在旁邊往裡面）。</summary>
        public const int PlayerDateSeatIndex = SeatsPerBlock;
        public const int HeroineDateSeatIndex = SeatsPerBlock + 1;

        /// <summary>全部 70 個座位（從最前排到最後一排、每排從西往東）。</summary>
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
                    list.Add(new Seat(name, row, i, new Vector3(SeatX(i), 0f, RowZ(row)), RowFloor(row), date));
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

        /// <summary>同一個位置（第 row 排、第 index 個）的座位。</summary>
        public static Seat SeatAt(int row, int index) => Seats[row * SeatsPerRow + index];

        // ---- 銀幕、舞台 ----

        /// <summary>銀幕的寬高比 1.85:1（交辦建議；日本叫「ビスタ」；[U] 3.1.1 Flat）。</summary>
        public const float ScreenAspect = 1.85f;
        /// <summary>銀幕寬 9.78 公尺：廳寬的 85.8%（交辦 ≥ 85%），兩側各留 0.81 m 給遮幕和布幔（[U] 至少 0.3 + 0.05 × 9.78 = 0.79 m）。</summary>
        public const float ScreenWidth = 9.78f;
        public const float ScreenHeight = ScreenWidth / ScreenAspect;
        /// <summary>銀幕下緣比最前排的眼睛（1.20 m）高多少：0.40 m。高一點後排的視線淨空比較好，低一點最前排的仰角比較小（[U] 3.2.2）。</summary>
        public const float BottomAboveFrontEye = 0.40f;
        /// <summary>銀幕下緣（y）：最前排的地板 −0.68 + 1.20 + 0.40 = 0.92（離最前排的地板 1.60 m）。</summary>
        public static float ScreenBottom => LowestFloor + ReferenceEyeHeight + BottomAboveFrontEye;
        public static float ScreenTop => ScreenBottom + ScreenHeight;
        public static float ScreenCenterY => (ScreenBottom + ScreenTop) / 2f;
        /// <summary>
        /// 最前排的眼睛（座墊中心）到銀幕 8.20 m：看銀幕上緣 34.7°（[S] ≤ 35°）、看中心 20.4°（[U] &lt; 25°）、看兩邊 61.6°（[U] 6.1 &lt; 80°）。
        /// 再近的話最前排要仰著頭看；這一段是前面的橫走道（真的影廳最前面也常空著一大塊）。
        /// </summary>
        public const float FrontRowDistance = 8.20f;
        /// <summary>銀幕的面（觀眾看到的那一面）的 z。</summary>
        public static float ScreenZ => RowZ(FrontRow) + FrontRowDistance;
        /// <summary>銀幕後面到前牆（喇叭、維修的空間）1.00 m（[U] 3.2.3：最後一排離銀幕 15 m 以內可以減到 1000 mm）。</summary>
        public const float BehindScreen = 1.00f;
        /// <summary>後牆到前牆（室內）的深。</summary>
        public static float Depth => ScreenZ + BehindScreen;
        /// <summary>銀幕四周黑色遮幕的寬（推估）。</summary>
        public const float MaskingWidth = 0.16f;
        /// <summary>銀幕前面的矮台（黑布包起來；[U] 3.2.2：讓銀幕下緣看起來低一點）：從銀幕往前 0.80 m、比最前排的地板高 0.45 m，整個寬度。</summary>
        public const float StageDepth = 0.80f;
        public const float StageHeight = 0.45f;
        public static float StageFrontZ => ScreenZ - StageDepth;
        public static float StageTop => LowestFloor + StageHeight;
        /// <summary>銀幕兩側的布幔（深紅的絲絨）從銀幕的遮幕外緣到側牆。</summary>
        public const float CurtainInnerX = ScreenWidth / 2f + MaskingWidth + 0.04f;
        /// <summary>銀幕上方的橫幕的下緣（y）。</summary>
        public static float ValanceBottom => ScreenTop + MaskingWidth + 0.10f;
        /// <summary>銀幕兩側要留的空間（[U] 4：0.3 + 0.05 × 銀幕寬）。</summary>
        public static float MinSideMaskingSpace => 0.3f + 0.05f * ScreenWidth;

        // ---- 出入口、放映窗、出口的指示燈 ----

        /// <summary>
        /// 出入口：後牆的正中間（放映窗的正下方），寬 1.60、高 2.50 公尺（推估），沒有門；在最上面那一層（y = 0），
        /// 一進來就是後面的橫走道、中間走道的最上面（[U] 7.6.1：和出入口同一層的橫走道），面向銀幕：第一眼就看到整個階梯和銀幕。
        /// 外面是一小段往後、再往東轉的前室（遮光：從廳裡看不到外面），開口兩側掛著拉開的遮光門簾。「離開」的按壓目標（寬 1.4、高 2.4）整個在開口裡。
        /// </summary>
        public const float EntranceCenterX = 0f;
        public const float EntranceWidth = 1.60f;
        public const float EntranceHeight = 2.50f;
        public const float EntranceMinX = EntranceCenterX - EntranceWidth / 2f;
        public const float EntranceMaxX = EntranceCenterX + EntranceWidth / 2f;
        /// <summary>前室（出入口外面的一小段走廊）的長度和天花板高（推估）。</summary>
        public const float VestibuleLength = 1.90f;
        public const float VestibuleHeight = 2.70f;

        /// <summary>後牆上方的放映窗：中心在中線上、高 4.40 m，寬 0.80、高 0.40 m（[U] 4.3.3：放映窗通常約高 400、寬 800 mm）。放映機的鏡頭在窗後 0.70 m。</summary>
        public static readonly Vector3 PortCenter = new Vector3(0f, 4.40f, 0f);
        public const float PortWidth = 0.80f;
        public const float PortHeight = 0.40f;
        public static Vector3 LensPoint => PortCenter + Vector3.back * 0.70f;

        /// <summary>
        /// 出口的指示燈：出入口上方、發綠光的方塊（寬 0.40、高 0.20、厚 0.08）。只是一個綠色的方塊，沒有字、沒有人形的圖案。
        /// 高 0.20 m 是避難口誘導燈 B 級的下限（標示面的高 0.2 m 以上 [E1]）。
        /// </summary>
        public static readonly Vector3 ExitSignSize = new Vector3(0.40f, 0.20f, 0.08f);
        public static Vector3 ExitSignCenter => new Vector3(EntranceCenterX, EntranceHeight + 0.26f, ExitSignSize.z / 2f);

        // ---- 出生點 ----

        /// <summary>
        /// start：出入口內側 1.0 公尺（中間走道的最上面），面向銀幕（背對出入口）。流程會在它正後方 1.0 公尺、高 1.2 公尺放「離開」的按壓目標。
        /// 約會的座位在右前方：玩家的座位偏 41°、她的座位偏 56°（她坐著時轉一點頭就看得到）。
        /// </summary>
        public static readonly Vector3 StartSpot = new Vector3(EntranceCenterX, 0f, 1.00f);
        public const float StartYaw = 0f;
        /// <summary>「離開」的按壓目標（由流程放，這裡只記數字給測試用）：start 正後方多遠、多高、多大（寬 × 高 × 深）。</summary>
        public const float ExitBehindStart = 1.0f;
        public const float ExitHeight = 1.2f;
        public static readonly Vector3 ExitSize = new Vector3(1.4f, 2.4f, 0.4f);
        public static Vector3 ExitCenter => StartSpot - Quaternion.Euler(0f, StartYaw, 0f) * Vector3.forward * ExitBehindStart + Vector3.up * ExitHeight;

        /// <summary>
        /// heroine_row：約會的兩個座位後面、橫走道上（兩個座位的中間），面向銀幕。兩個座位離它都是 0.71 公尺（要 ≤ 1.0），
        /// 她旁邊（東邊）的那一個離它 1.08 公尺（背景觀眾不坐：約會座位旁邊空一個位子），再過去的離它 1.59 公尺。離 start 1.15 公尺（右前方）。
        /// </summary>
        public static Vector3 HeroineRowSpot => new Vector3((SeatX(HeroineDateSeatIndex) + SeatX(PlayerDateSeatIndex)) / 2f, 0f, 1.30f);
        public const float HeroineRowYaw = 0f;
        /// <summary>
        /// heroine_aisle：中間走道對面（西邊）、橫走道上，在走道對面那兩個座位的後面。流程沒有用它放人；
        /// 1.2 公尺內的座位只有走道對面最後一排的兩個（0.65、0.87 公尺），背景觀眾不坐：約會座位的走道那一邊也空著（交辦：不要圍著約會的座位）。
        /// 第三個離它 1.33 公尺。不在 start 到約會座位的路上（離中間走道 0.82 公尺）。
        /// </summary>
        public static Vector3 HeroineAisleSpot => new Vector3(-(SeatX(HeroineDateSeatIndex) + SeatX(PlayerDateSeatIndex)) / 2f + 0.29f, 0f, 1.30f);
        public const float HeroineAisleYaw = 0f;

        /// <summary>
        /// 站著的人（PassengerSpot，1 個）：出入口西邊、後牆前面，面向銀幕（像剛進來、站著等眼睛習慣黑暗的人）。
        /// 不在「離開」的範圍、不擋從 start 到她、到約會座位的路；離 start 超過 0.9 m、離兩個 heroine_* 出生點都超過 1.2 m。
        /// </summary>
        public static readonly Vector3 StandingSpot = new Vector3(-2.20f, 0f, 0.45f);
        public const float StandingYaw = 0f;

        // ---- 可走範圍 ----

        /// <summary>可走範圍和家具（座位、舞台）之間留的距離：頭的半徑 0.12 公尺再加 3 公分（地點的共通檢查用半徑 0.12 的膠囊）。</summary>
        public const float FurnitureClearance = 0.15f;
        /// <summary>玩家中心和牆（布板、扶手）保持的距離。</summary>
        public const float WallMargin = 0.20f;
        /// <summary>玩家中心和後牆保持的距離（後牆有木條的擴散板、牆腳的腳燈）。</summary>
        public const float RearWallMargin = 0.35f;
        /// <summary>玩家中心和出入口那一段後牆保持的距離：「離開」的按壓目標從牆面往廳裡伸出 0.2 公尺，鏡頭（頭的半徑 0.12）不能進到它裡面。</summary>
        public const float EntranceWallMargin = 0.35f;

        /// <summary>
        /// 可走範圍（水平面；高度跟著階梯，見 <see cref="WalkHeightAt"/>）：後面的橫走道、中間和兩側的走道（一路到銀幕前面）、最前排前面的橫走道，
        /// 加上每一排前面的排間通道（0.66 m 寬的腳前空間，座位站起來的位置就在這裡）。每一塊都離座位、舞台、牆保持上面的距離。
        /// </summary>
        public static RectWalkableArea CreateWalkable()
        {
            float wall = SideWallInner - WallMargin;
            float outer = BlockOuterX + FurnitureClearance;
            float center = BlockInnerX - FurnitureClearance;
            float front = StageFrontZ - FurnitureClearance;
            var area = new RectWalkableArea()
                .AddArea(-wall, wall, RearWallMargin, RearAisleWidth - FurnitureClearance)
                .AddArea(-wall, -outer, RearWallMargin, front)
                .AddArea(outer, wall, RearWallMargin, front)
                .AddArea(-center, center, RearWallMargin, front)
                .AddArea(-wall, wall, RowZ(FrontRow) + CushionDepth / 2f + FurnitureClearance, front);
            // 排間的通道：每一排（最前排以外）座墊前緣到前一排椅背之間，兩端和兩側走道重疊 5 公分
            for (int row = 1; row < RowCount; row++)
            {
                (float z0, float z1) = RowAisle(row);
                area.AddArea(-outer - 0.05f, outer + 0.05f, z0, z1);
            }
            // 出入口前面：「離開」的按壓目標（寬 1.4）伸進來 0.2 公尺，再留頭的半徑（後牆本來就留 0.35 m，這一塊是保險）
            area.Block(EntranceCenterX - ExitSize.x / 2f - 0.12f, EntranceCenterX + ExitSize.x / 2f + 0.12f, 0f, EntranceWallMargin);
            return area;
        }

        /// <summary>第 row 排前面的排間通道（可走的那一條）的 z 範圍；最前排是前面的橫走道。</summary>
        public static (float zMin, float zMax) RowAisle(int row)
        {
            float z0 = RowZ(row) + CushionDepth / 2f + FurnitureClearance;
            float z1 = row == FrontRow ? StageFrontZ - FurnitureClearance : RowZ(row - 1) - RearOverhang - FurnitureClearance;
            return (z0, z1);
        }

        /// <summary>從 start 走到 heroine_row 的路線：沿著後面的橫走道往東。</summary>
        public static Vector3[] PathToHeroineRow => new[] { StartSpot, HeroineRowSpot };

        /// <summary>從 start 走到 date_seat_player 站起來的位置：沿著中間走道往前（還在最後一排那一層），再往東進最後一排前面的通道。全程在 y = 0 那一層。</summary>
        public static Vector3[] PathToPlayerSeat => new[]
        {
            StartSpot,
            new Vector3(EntranceCenterX, 0f, PlayerDateSeat.StandPosition.z),
            PlayerDateSeat.StandPosition,
        };

        /// <summary>室內的範圍（牆的內面；高度從最低的地板到天花板）。</summary>
        public static Bounds InteriorBounds
        {
            get
            {
                var b = new Bounds();
                b.SetMinMax(new Vector3(-HalfWidth, LowestFloor, 0f), new Vector3(HalfWidth, CeilingHeight, Depth));
                return b;
            }
        }

        // ---- 視線、角度（檢查、說明檔用） ----

        /// <summary>從 eye 看銀幕（左右兩邊）的水平視角（度）。</summary>
        public static float HorizontalViewingAngle(Vector3 eye)
        {
            float d = ScreenZ - eye.z;
            float half = ScreenWidth / 2f;
            return (Mathf.Atan((half - eye.x) / d) + Mathf.Atan((half + eye.x) / d)) * Mathf.Rad2Deg;
        }

        /// <summary>最前排（參考眼睛 1.20 m、中線）看銀幕上緣的仰角（度）。</summary>
        public static float FrontRowTopElevation => Mathf.Atan((ScreenTop - (LowestFloor + ReferenceEyeHeight)) / FrontRowDistance) * Mathf.Rad2Deg;
        /// <summary>最前排看銀幕中心的仰角（度）。</summary>
        public static float FrontRowCenterElevation => Mathf.Atan((ScreenCenterY - (LowestFloor + ReferenceEyeHeight)) / FrontRowDistance) * Mathf.Rad2Deg;

        /// <summary>
        /// 第 row 排的視線淨空 c（[U] 6.7）：第 row 排的眼睛看銀幕下緣的視線，經過第 row − 1 排的眼睛時比那裡的眼睛高多少（眼睛都是參考高度 1.20 m）。
        /// </summary>
        public static float SightlineClearance(int row)
        {
            float x1 = ScreenZ - RowZ(row), x0 = ScreenZ - RowZ(row - 1);
            float y1 = RowFloor(row) + ReferenceEyeHeight - ScreenBottom, y0 = RowFloor(row - 1) + ReferenceEyeHeight - ScreenBottom;
            return y1 * x0 / x1 - y0;
        }

        /// <summary>
        /// 坐在 viewer 的人（眼睛 eye）看銀幕下緣 target 的視線，經過正前方座位 front 的人頭頂（<see cref="SeatedHeadTop"/>）時高出多少（負的就是被擋住）。
        /// 頭的位置用座墊中心（比真的頭往前一點，檢查比較嚴）。
        /// </summary>
        public static float ClearanceOverHead(Vector3 eye, Seat front, Vector3 target)
        {
            float t = (front.Center.z - eye.z) / (target.z - eye.z);
            return Mathf.Lerp(eye.y, target.y, t) - front.HeadTop.y;
        }

        // ---- 燈（位置；亮度和顏色在 CinemaLighting） ----

        /// <summary>跟著銀幕變的燈：在銀幕前 0.5 m、銀幕中心的高度，朝向觀眾席的中間（第 2 排、坐著的臉的高度）。</summary>
        public static Vector3 ScreenLightPosition => new Vector3(0f, ScreenCenterY, ScreenZ - 0.50f);
        public static Vector3 ScreenLightTarget => new Vector3(0f, RowFloor(2) + SeatHeight + 0.70f, RowZ(2));
    }
}
