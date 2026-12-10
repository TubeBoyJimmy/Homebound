using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 山上的步道（地點 hill_trail）的尺寸與配置：城市邊緣的一座小山（搭電車再走一段就到的郊山），接近山頂的那一段。
    /// 秋天（樹葉開始變色、芒草、落葉）、星期六下午三點多、晴天。兩個人一起慢慢走：
    /// 步道（樹蔭下，旁邊有一張讓她喘口氣的木椅）→ 中間的空地和涼亭（桌子、長椅，吃便當）→ 盡頭的觀景台（木造平台、欄杆、方位盤），
    /// 從觀景台看得到整個城市和他們每天搭的那條高架的電車線。
    /// <para>
    /// 數字後面註明來源（2026-12-10 查的；網址在下面，查到的原文另外整理在 tools-hill/results/reference.md）。
    /// 「查過」是讀過原文的；「推估」是沒有查到可靠來源的經驗值。
    /// [E1] 環境省「自然公園等施設技術指針」第 3 部第 1 章 歩道（令和 8 年 8 月改定）：登山道的幅員 0.5～1.5 m 程度（歩道 30）。查過
    ///      https://www.env.go.jp/content/000426024.pdf
    /// [E2] 同 第 2 章 園地：あずまや（四阿）每處 20 m² 以下（園地 9）；展望塔的轉落防止柵 110 cm 以上（園地 29）；
    ///      野外卓 高 70 cm、テーブルとベンチのあき 35 cm、テーブルの幅は片側 70 cm 程度（園地 39、表 22）；
    ///      ベンチ 高 34～43 cm、幅（座面的深）40～45 cm、長 180～200 cm，座板厚 3 cm 以上、縫 2 cm 以下（園地 39）；
    ///      輪椅也能坐的野外卓，膝下要留高 65 cm 以上、深 45 cm 以上（園地 54）。查過 https://www.env.go.jp/content/000426027.pdf
    /// [E3] 同 第 8 章 柵：轉落防止柵 H = 1.1 m 為標準（不擋視線的高度）；立入防止柵 0.7～0.8 m（柵 3–4）。查過
    ///      https://www.env.go.jp/content/000426028.pdf
    /// [S1] 太陽的位置：用 Meeus《Astronomical Algorithms》的近似算式（NOAA 的試算表用的同一套）自己算的東京（北緯 35.68 度）：
    ///      10 月 15 日 15:00 高度 23.2 度、方位 239.6 度；15:30 高度 17.8 度、方位 245.0 度；11 月 1 日 15:00 高度 18.6 度、方位 235.5 度。
    ///      推估（算式沒有對照原文；腳本在 tools-hill/sunpos.py）
    /// </para>
    /// 座標：步道的起點（往下的階梯的最上面）是原點，地面 y = 0；+Z 是往山頂（觀景台）走的方向，+X 是面向山頂時的右手邊。
    /// 對應真實的方位：+Z 朝南（觀景台朝南看城市），+X 是西；太陽在右前方（西南偏西），見 <see cref="SunYaw"/>。
    /// 家具的佔地同時決定碰撞體和可走範圍要扣掉的長方形，兩者不會對不上。
    /// </summary>
    public static class HillTrailSpec
    {
        // ---- 介面：這些名稱是合約，流程的程式照這些名稱來找（一個字都不能改） ----

        public const string LocationId = "hill_trail";
        public const string DisplayName = "山上的步道";

        /// <summary>她的出生點：start 旁邊（並肩），兩個人是一起到的（VENUE8 第 1 節第 3 點）。</summary>
        public const string HeroineStartSpawnId = "heroine_start";
        /// <summary>
        /// 三個活動點上她站的位置也各放一個 heroine_* 出生點（流程要讓她直接站在活動點時用；第一個一定是 <see cref="HeroineStartSpawnId"/>）。
        /// 背景人物的系統不會把人放在任何 heroine_* 出生點 1.2 公尺內的座位和站位，所以 trail_rest_seat、涼亭的兩個座位一定空著。
        /// </summary>
        public const string HeroineTrailSpawnId = "heroine_trail";
        public const string HeroinePavilionSpawnId = "heroine_pavilion";
        public const string HeroineLookoutSpawnId = "heroine_lookout";

        public const string TrailActivityId = "trail";
        public const string TrailActivityName = "爬步道";
        public const string LookoutActivityId = "lookout";
        public const string LookoutActivityName = "觀景台";
        public const string PavilionActivityId = "pavilion";
        public const string PavilionActivityName = "涼亭吃便當";

        /// <summary>步道旁讓她坐下來喘口氣的木椅（半剖的圓木長椅，一個座位）。</summary>
        public const string TrailRestSeatName = "trail_rest_seat";
        public const string PavilionHeroineSeatName = "pavilion_seat_heroine";
        public const string PavilionPlayerSeatName = "pavilion_seat_player";
        /// <summary>其他座位的物件名稱（和其他地點一樣）。</summary>
        public const string SeatObjectName = "座位";
        /// <summary>涼亭的桌上放便當的位置（空的 Transform，forward 朝向吃的人）。</summary>
        public const string BentoSpotHeroineName = "bento_spot_heroine";
        public const string BentoSpotPlayerName = "bento_spot_player";
        /// <summary>兩個打開的便當盒（一開始關著的群組 <see cref="BentoGroupName"/>，已經擺在 bento_spot 上；流程打開群組就出現）。</summary>
        public const string BentoGroupName = "Bentos";
        public const string BentoBoxHeroineName = "bento_box_heroine";
        public const string BentoBoxPlayerName = "bento_box_player";

        // ---- 座位的合約（LOCATION.md 第 2 節） ----

        /// <summary>
        /// 座面高 0.46 公尺（合約，和電車長椅一樣：<see cref="TrainCarSpec.SeatSurfaceHeight"/>）。自然公園的長椅一般是 34–43 cm [E2]；
        /// 這裡高一點，是因為她和乘客的坐姿照 0.46 調好（同公園、咖啡廳）。
        /// </summary>
        public const float SeatSurfaceHeight = TrainCarSpec.SeatSurfaceHeight;
        /// <summary>座墊深 0.42 公尺（合約 0.40–0.46；長椅的座面寬 40–45 cm [E2]）。</summary>
        public const float SeatDepth = 0.42f;
        /// <summary>座板厚 4 公分（3 cm 以上 [E2]）。</summary>
        public const float SeatThickness = 0.04f;
        /// <summary>每人的寬 0.58 公尺（推估；同公園）。</summary>
        public const float SeatPitch = 0.58f;
        /// <summary>坐姿的髖關節離椅背約 0.13 公尺（合約：座墊深 ÷ 2 − 0.13）。</summary>
        public const float HipsBackOffset = SeatDepth / 2f - TrainCarSpec.HipsFromBackrest;
        /// <summary>她的大腿（髖到膝）長 0.362 公尺；膝蓋要在座墊前緣前面至少 3 公分。</summary>
        public const float ThighLength = 0.362f;
        public const float KneeClearance = 0.03f;
        /// <summary>前腳比座墊前緣往後縮的距離（合約：座墊前緣的下面不能有更突出的東西）。</summary>
        public const float FrontLegSetback = 0.07f;
        /// <summary>沒有桌子的座位站起來時往前離開座位的距離。</summary>
        public const float StandOffset = 0.55f;
        /// <summary>可走範圍和家具之間留的距離：頭的半徑 0.12 公尺再加 3 公分（同公園、咖啡廳）。</summary>
        public const float FurnitureClearance = 0.15f;

        // ---- 步道 ----

        /// <summary>
        /// 步道（踏實的土路）的寬 1.8 公尺：登山道一般是 0.5–1.5 m [E1]；這段是山頂附近、走的人多的郊山步道，
        /// 兩個人並肩走、對面有人來時還錯得開，取寬一點（推估）。
        /// </summary>
        public const float TrailHalfWidth = 0.9f;
        /// <summary>玩家中心和步道邊緣（落葉、樹根、土留め的圓木）保持的距離。</summary>
        public const float PathEdgeMargin = 0.25f;
        /// <summary>步道的中心線（轉角的點）：起點的平台 → 直直往前（樹蔭下的那一段）→ 往右彎 → 沿著空地的西側 → 往左彎 → 觀景台。</summary>
        public static readonly Vector3[] TrailLine =
        {
            new Vector3(0f, 0f, -0.3f), new Vector3(0f, 0f, 14.5f), new Vector3(1.4f, 0f, 19.5f), new Vector3(1.6f, 0f, 30.5f),
            new Vector3(0.6f, 0f, 37.5f), new Vector3(0f, 0f, 43.6f),
        };

        /// <summary>起點的平台（階梯的最上面）：x、y 是世界的 x、z。寬一點，兩個人並肩站得下。</summary>
        public static readonly Rect Landing = Rect.MinMaxRect(-1.35f, -0.3f, 1.35f, 3.2f);
        /// <summary>步道旁讓她坐的小凹處（左側加寬，木椅在裡面）。</summary>
        public static readonly Rect RestNiche = Rect.MinMaxRect(-2.0f, 10.1f, -0.5f, 12.7f);

        // ---- 起點、離開 ----

        /// <summary>
        /// 往下的階梯（爬上來的那條路；流程用一句話帶過）：圓木的階梯，從起點的平台往 −Z 一階一階往下（只是景，走不到）。
        /// 一階踏面 30 cm、高 16 cm（推估：登山道的丸太階段的常見尺寸）。
        /// </summary>
        public const float StairTread = 0.30f;
        public const float StairRise = 0.16f;
        public const int StairSteps = 12;
        public const float StairHalfWidth = 0.8f;

        /// <summary>start：起點的平台上（階梯的最上面往前 1.0 公尺），面向步道（+Z，背對往下的階梯）。</summary>
        public static readonly Vector3 StartSpot = new Vector3(0f, 0f, 1.0f);
        public const float StartYaw = 0f;
        /// <summary>heroine_start：start 的左手邊 0.8 公尺（並肩，面向同一邊）。</summary>
        public static readonly Vector3 HeroineStartSpot = new Vector3(-0.8f, 0f, 1.0f);
        public const float HeroineStartYaw = 0f;
        /// <summary>「離開」的按壓目標（由流程放，這裡只記數字給測試用）：start 正後方多遠、多高、多大（寬 × 高 × 深）。</summary>
        public const float ExitBehindStart = 1.0f;
        public const float ExitHeight = 1.2f;
        public static readonly Vector3 ExitSize = new Vector3(1.4f, 2.4f, 0.4f);
        public static Vector3 ExitCenter => StartSpot - Quaternion.Euler(0f, StartYaw, 0f) * Vector3.forward * ExitBehindStart + Vector3.up * ExitHeight;
        /// <summary>玩家中心不能進到「離開」的按壓目標裡（它從 z = −0.2 到 0.2）：可走範圍從 z = 0.35 開始（同公園的 ExitClearZ）。</summary>
        public const float ExitClearZ = 0.35f;

        // ---- 活動點：爬步道（trail） ----

        /// <summary>
        /// 樹蔭下並肩站著、面向步道前方（+Z）的位置：她在左（靠木椅那一側）、玩家在右，相距 0.82 公尺。
        /// 右前方（太陽那一側）的樹和灌木擋住了低角度的陽光，兩個人的臉都在穩定的樹蔭裡（地上有光斑，臉上沒有）。
        /// </summary>
        public static readonly Vector3 TrailHeroineStand = new Vector3(-0.40f, 0f, 11.0f);
        public static readonly Vector3 TrailPlayerStand = new Vector3(0.42f, 0f, 11.0f);
        public const float TrailYaw = 0f;
        /// <summary>兩個人一起看的：步道的前方（往右彎、樹間透出光的地方，眼睛的高度）。</summary>
        public static readonly Vector3 TrailLookTarget = new Vector3(0.9f, 1.4f, 19.5f);
        /// <summary>拍照的鏡頭：站在步道上她的右前方 2.4 公尺左右，回頭拍她和身後的步道、樹。</summary>
        public static readonly Vector3 TrailPhotoCamera = new Vector3(0.45f, 1.45f, 13.4f);
        /// <summary>
        /// trail_rest_seat：步道左側的小凹處裡、半剖的圓木做的長椅（一個座位，長 0.9 公尺；推估），面向步道（+X）。
        /// 離 heroine_trail 約 1.03 公尺（1.2 公尺內：背景人物不會坐）。
        /// </summary>
        public static readonly Vector3 TrailRestSeatCenter = new Vector3(-1.35f, 0f, 11.4f);
        public const float TrailRestSeatYaw = 90f;
        public const float TrailRestSeatLength = 0.9f;

        // ---- 中間的空地和涼亭 ----

        /// <summary>空地（平的草地，涼亭在東側、步道從西側經過）：x、y 是世界的 x、z。</summary>
        public static readonly Rect Clearing = Rect.MinMaxRect(-6.6f, 21.2f, 3.3f, 30.4f);
        /// <summary>
        /// 涼亭（寄棟屋頂的あずまや）：柱子的中心線圍成東西 5.0 × 南北 3.6 公尺 = 18 m²（あずまや 20 m² 以下 [E2]）。
        /// 六根柱子（四個角和南北兩邊的中間），柱子 12 公分見方；屋簷往外伸 0.6 公尺、簷高 2.4 公尺、屋頂 4 寸勾配（約 22 度）（推估）。
        /// </summary>
        public const float PavilionXMin = -5.6f;
        public const float PavilionXMax = -0.6f;
        public const float PavilionZMin = 23.6f;
        public const float PavilionZMax = 27.2f;
        public const float PavilionPostSize = 0.12f;
        public const float PavilionEaveHeight = 2.4f;
        public const float PavilionOverhang = 0.6f;
        public const float PavilionRoofPitch = 0.4f;
        public static Vector3 PavilionCenter => new Vector3((PavilionXMin + PavilionXMax) / 2f, 0f, (PavilionZMin + PavilionZMax) / 2f);
        public static IEnumerable<Vector3> PavilionPosts
        {
            get
            {
                float midX = (PavilionXMin + PavilionXMax) / 2f;
                foreach (float z in new[] { PavilionZMin, PavilionZMax })
                    foreach (float x in new[] { PavilionXMin, midX, PavilionXMax })
                        yield return new Vector3(x, 0f, z);
            }
        }

        /// <summary>
        /// 野外卓：桌面高 0.70 公尺 [E2]、桌板厚 3.5 公分，桌板的下緣 0.665（比座面高 0.205：合約至少 0.20）、寬 0.75 公尺
        /// （「片側 70 cm 程度」[E2]：坐著伸手到得了中間；推估）。兩端各一組桌腳（門形），桌子底下沒有橫桿（座位前面的地面空著）。
        /// </summary>
        public const float TableHeight = 0.70f;
        public const float TableTopThickness = 0.035f;
        public const float TableUnderside = TableHeight - TableTopThickness;
        public const float TableWidth = 0.75f;
        /// <summary>桌腳離桌子的兩端往內縮的距離、桌腳的粗細（推估）。</summary>
        public const float TableLegInset = 0.08f;
        public const float TableLegSize = 0.08f;
        /// <summary>座位中心到桌子中心線的距離：座墊前緣比桌緣再往外 4 公分，坐下來膝蓋剛好伸到桌子底下（推估）。</summary>
        public const float SeatFromTableCenter = 0.625f;
        /// <summary>合約：桌面下緣比座面至少高 0.20；座位前方 0.50 公尺、左右各 0.20 公尺的地面空著。</summary>
        public const float ThighClearance = 0.20f;
        public const float FeetZoneLength = 0.50f;
        public const float FeetZoneHalfWidth = 0.20f;

        /// <summary>一張野外卓：中心、長（沿 Z）、每邊幾個座位、是不是約會那一張。長椅和桌子一樣長。</summary>
        public readonly struct Table
        {
            public readonly string Name;
            public readonly Vector3 Center;
            public readonly float Length;
            public readonly int SeatsPerSide;
            public readonly bool IsDate;

            public Table(string name, Vector3 center, float length, int seatsPerSide, bool isDate)
            {
                Name = name;
                Center = new Vector3(center.x, 0f, center.z);
                Length = length;
                SeatsPerSide = seatsPerSide;
                IsDate = isDate;
            }

            public Rect TopRect => Rect.MinMaxRect(Center.x - TableWidth / 2f, Center.z - Length / 2f, Center.x + TableWidth / 2f, Center.z + Length / 2f);
            /// <summary>兩端的桌腳（門形桌腳的四支腳）的中心（地面）。</summary>
            public IEnumerable<Vector3> LegCenters
            {
                get
                {
                    float dz = Length / 2f - TableLegInset - TableLegSize / 2f;
                    float dx = TableWidth / 2f - 0.10f;
                    foreach (float sz in new[] { -1f, 1f })
                        foreach (float sx in new[] { -1f, 1f })
                            yield return new Vector3(Center.x + sx * dx, 0f, Center.z + sz * dz);
                }
            }
            /// <summary>這張桌子兩側的長椅：side −1 是東側（座位面向 +X）、+1 是西側（面向 −X）。長椅佔的地。</summary>
            public Rect BenchRect(int side)
            {
                float x = Center.x + side * SeatFromTableCenter;
                return Rect.MinMaxRect(x - SeatDepth / 2f, Center.z - Length / 2f, x + SeatDepth / 2f, Center.z + Length / 2f);
            }
            /// <summary>桌子和兩側長椅一起佔的地。</summary>
            public Rect SetRect => Rect.MinMaxRect(Center.x - SeatFromTableCenter - SeatDepth / 2f, Center.z - Length / 2f,
                Center.x + SeatFromTableCenter + SeatDepth / 2f, Center.z + Length / 2f);
        }

        /// <summary>
        /// 涼亭裡的兩張野外卓（桌子的長邊沿 Z）：
        /// <list type="bullet">
        /// <item>東側（靠景的那一側）是兩個人用的小桌（長 1.0 公尺，每邊一個座位）：約會、吃便當的那一張。她坐東邊（面向西，背後是看得到山下的景），玩家坐西邊。</item>
        /// <item>西側是四人桌（長 1.6 公尺，每邊兩個座位）：其他來爬山、在涼亭休息的人坐的。</item>
        /// </list>
        /// 兩組之間的走道 0.95 公尺；第一張一定是約會那一張。
        /// </summary>
        public static readonly Table[] Tables =
        {
            new Table("兩人用的野外卓", new Vector3(-4.365f, 0f, 25.4f), 1.0f, 1, true),
            new Table("四人用的野外卓", new Vector3(-1.745f, 0f, 25.4f), 1.6f, 2, false),
        };
        public static Table DateTable => Tables[0];

        /// <summary>桌子前的座位站起來時往旁邊（沿著長椅、往長椅的端頭外面）移的距離：兩人桌 0.8、四人桌 0.75 公尺。</summary>
        public const float DateTableStandAside = 0.80f;
        public const float GroupTableStandAside = 0.75f;

        // ---- 觀景台 ----

        /// <summary>
        /// 觀景台：木造的平台（從稜線的盡頭往斜坡外伸出去的露台型，[E2] 的「水平構造型」），東西 8.0 × 南北 5.5 公尺，
        /// 地板和步道一樣高（y = 0；推估）。前面和兩側有欄杆，後面接步道。
        /// </summary>
        public const float DeckHalfWidth = 4.0f;
        public const float DeckZMin = 43.5f;
        public const float DeckZMax = 49.0f;
        /// <summary>欄杆高 1.1 公尺（轉落防止柵 H = 1.1 m 標準 [E3]、展望塔的柵 110 cm 以上 [E2]）。站著的眼睛 1.6 公尺，視線越過欄杆看得到山下。</summary>
        public const float RailingHeight = 1.1f;
        /// <summary>欄杆的柱子 12 公分見方、間隔不超過 1.65 公尺；直的格柵 4 公分、間隔 12 公分（縫 8 公分）（推估）。</summary>
        public const float RailingPostSize = 0.12f;
        public const float RailingMaxSpan = 1.65f;
        public const float BalusterSize = 0.04f;
        public const float BalusterSpacing = 0.12f;
        /// <summary>玩家中心和欄杆、柱子保持的距離。</summary>
        public const float WallMargin = 0.3f;

        /// <summary>
        /// 欄杆邊並肩站著看城市：她在左（東）、玩家在右，相距 0.85 公尺，離欄杆 0.7 公尺。
        /// 太陽在右前方（西南偏西）：玩家轉頭看她時，太陽在玩家背後，她的臉是亮的。
        /// </summary>
        public static readonly Vector3 LookoutHeroineStand = new Vector3(-1.6f, 0f, 48.3f);
        public static readonly Vector3 LookoutPlayerStand = new Vector3(-0.75f, 0f, 48.3f);
        public const float LookoutYaw = 0f;
        /// <summary>拍照的鏡頭：在平台上她的右後方 2.4 公尺左右，拍她（背後是欄杆和左半邊的城市、山）；太陽在鏡頭的右後方，她的臉朝光。</summary>
        public static readonly Vector3 LookoutPhotoCamera = new Vector3(0.05f, 1.45f, 46.45f);
        /// <summary>方位盤（只有方向的刻線和圖形，沒有任何字）：花崗岩的台座頂高 0.95、盤的直徑 0.6 公尺（推估），在平台的中間偏後。</summary>
        public static readonly Vector3 DirectionDiscCenter = new Vector3(0f, 0f, 45.6f);
        public const float DirectionDiscRadius = 0.3f;
        public const float DirectionDiscHeight = 0.95f;
        /// <summary>觀景台的長椅（兩人座、有靠背，面向景；給背景人物坐）：平台的右後方。</summary>
        public static readonly Vector3 LookoutBenchCenter = new Vector3(2.54f, 0f, 44.75f);
        public const int LookoutBenchSeats = 2;
        /// <summary>有靠背的長椅：座墊中心往後到椅背、後腳的距離（同公園）；靠背頂 0.80、往後仰 12 度。</summary>
        public const float BenchBackReach = 0.35f;
        public const float BackrestTop = 0.80f;
        public const float BackrestTilt = 12f;

        // ---- 涼亭吃便當（pavilion） ----

        /// <summary>她的座位（兩人桌的東側，面向 +X）和玩家的座位（西側，面向 −X）：中心正下方的地面。</summary>
        public static Vector3 PavilionHeroineSeatCenter => new Vector3(DateTable.Center.x - SeatFromTableCenter, 0f, DateTable.Center.z);
        public static Vector3 PavilionPlayerSeatCenter => new Vector3(DateTable.Center.x + SeatFromTableCenter, 0f, DateTable.Center.z);
        /// <summary>
        /// 她站的位置（heroine_pavilion）：兩人桌的北端、偏她那一側。離她的座位 0.92、離玩家的座位 1.03 公尺（都在 1.2 內：背景人物不會坐這張桌子），
        /// 離玩家站起來的位置 0.71 公尺（她站在這裡時，玩家照樣坐得下、站得起來）。
        /// </summary>
        public static readonly Vector3 PavilionHeroineStand = new Vector3(-4.45f, 0f, 24.65f);
        public const float PavilionHeroineStandYaw = 0f;
        /// <summary>玩家站的位置：玩家的座位站起來的地方（北側的走道）。</summary>
        public static Vector3 PavilionPlayerStand => PavilionPlayerSeatCenter + Vector3.back * DateTableStandAside;
        public const float PavilionPlayerStandYaw = 0f;
        /// <summary>兩個人一起看的：桌上兩個便當的中間。</summary>
        public static Vector3 PavilionLookTarget => new Vector3(DateTable.Center.x, TableHeight + 0.05f, DateTable.Center.z);
        /// <summary>拍照的鏡頭：站在桌子的南端外面、玩家那一側，拍坐著的她（背後是涼亭的柱子和山下的景）。</summary>
        public static readonly Vector3 PavilionPhotoCamera = new Vector3(-3.55f, 1.45f, 27.0f);
        /// <summary>便當的位置：桌上、各自的面前（離桌緣 0.17 公尺），forward 朝向吃的人。</summary>
        public const float BentoFromTableEdge = 0.17f;
        public static Vector3 BentoSpotHeroine => new Vector3(DateTable.Center.x - TableWidth / 2f + BentoFromTableEdge, TableHeight, DateTable.Center.z);
        public static Vector3 BentoSpotPlayer => new Vector3(DateTable.Center.x + TableWidth / 2f - BentoFromTableEdge, TableHeight, DateTable.Center.z);

        // ---- 座位 ----

        public enum SeatKind
        {
            /// <summary>半剖的圓木長椅（沒有靠背）：trail_rest_seat。</summary>
            Log,
            /// <summary>野外卓兩側的長椅（沒有靠背，前面是桌子：往旁邊站起來）。</summary>
            Table,
            /// <summary>有靠背的長椅（觀景台）。</summary>
            Backrest,
        }

        /// <summary>一個座位（SeatSpot.Configure 的三個參數，加上位置、面向、座墊的寬）。</summary>
        public readonly struct Seat
        {
            public readonly string Name;
            public readonly SeatKind Kind;
            /// <summary>座墊中心正下方的地面（y = 0）：就是 SeatSpot.SitPosition。</summary>
            public readonly Vector3 Center;
            public readonly float Yaw;
            public readonly float Width;
            public readonly float StandForward;
            public readonly float StandSide;
            /// <summary>桌子前的座位：哪一張桌子（其他是空字串）。</summary>
            public readonly string TableName;

            public Seat(string name, SeatKind kind, Vector3 center, float yaw, float width, float standForward, float standSide, string tableName = "")
            {
                Name = name;
                Kind = kind;
                Center = new Vector3(center.x, 0f, center.z);
                Yaw = yaw;
                Width = width;
                StandForward = standForward;
                StandSide = standSide;
                TableName = tableName;
            }

            public Quaternion Rotation => Quaternion.Euler(0f, Yaw, 0f);
            public Vector3 Facing => Rotation * Vector3.forward;
            /// <summary>座位的右手邊（同 SeatSpot.RightDirection）。</summary>
            public Vector3 Right => Vector3.Cross(Vector3.up, Facing);
            public Vector3 SitPosition => Center;
            /// <summary>站起來之後站的位置（同 SeatSpot.StandPosition）。</summary>
            public Vector3 StandPosition => Center + Facing * StandForward + Right * StandSide;
            /// <summary>座墊（方塊）的中心：頂面就是座面。</summary>
            public Vector3 CushionCenter => new Vector3(Center.x, SeatSurfaceHeight - SeatThickness / 2f, Center.z);
            /// <summary>坐姿的臀部位置（水平，同 SeatSpot.HipsPoint 的 x、z）。</summary>
            public Vector3 HipsPoint => Center - Facing * HipsBackOffset;
            /// <summary>座墊前緣的中點（地面）。</summary>
            public Vector3 FrontEdge => Center + Facing * (SeatDepth / 2f);
            /// <summary>座墊佔的地（x、y 是世界的 x、z）。</summary>
            public Rect CushionRect => RotatedFootprint(Center, Yaw, Width, SeatDepth);
        }

        /// <summary>全部的座位：trail_rest_seat、涼亭的兩個約會座位、四人桌的四個、觀景台長椅的兩個。</summary>
        public static readonly Seat[] Seats = BuildSeats();

        static Seat[] BuildSeats()
        {
            var list = new List<Seat>
            {
                new Seat(TrailRestSeatName, SeatKind.Log, TrailRestSeatCenter, TrailRestSeatYaw, TrailRestSeatLength, StandOffset, 0f),
            };
            foreach (Table table in Tables)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = table.Center.x + side * SeatFromTableCenter;
                    float yaw = side < 0 ? 90f : 270f;
                    for (int k = 0; k < table.SeatsPerSide; k++)
                    {
                        float offset = table.SeatsPerSide == 1 ? 0f : (k == 0 ? -0.3f : 0.3f);
                        var center = new Vector3(x, 0f, table.Center.z + offset);
                        // 往北（−Z）或往南（+Z）站起來：東側的座位右手邊是 −Z，西側的是 +Z
                        bool north = offset <= 0f;
                        float aside = table.IsDate ? DateTableStandAside : GroupTableStandAside;
                        float sideOffset = (north ? 1f : -1f) * (side < 0 ? 1f : -1f) * aside;
                        string name = SeatObjectName;
                        if (table.IsDate) name = side < 0 ? PavilionHeroineSeatName : PavilionPlayerSeatName;
                        // 座墊方塊把長椅分成一人一段（兩人桌的長椅只有一段，整張長椅就是那一個座位）
                        float width = table.Length / table.SeatsPerSide - 0.004f;
                        list.Add(new Seat(name, SeatKind.Table, center, yaw, width, 0f, sideOffset, table.Name));
                    }
                }
            }
            for (int k = 0; k < LookoutBenchSeats; k++)
            {
                float offset = (k - (LookoutBenchSeats - 1) / 2f) * SeatPitch;
                list.Add(new Seat(SeatObjectName, SeatKind.Backrest, LookoutBenchCenter + Vector3.right * offset, 0f, SeatPitch - 0.004f, StandOffset, 0f));
            }
            // 座墊方塊的寬：兩人桌的長椅是整張（1.0 公尺）、四人桌一人 0.8、圓木長椅 0.9、觀景台的長椅一人 0.576
            return list.ToArray();
        }

        public static Seat FindSeat(string name)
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

        /// <summary>觀景台的長椅佔的地：左右到兩端的側框，前到座墊前緣，後到椅背和後腳。</summary>
        public static Rect LookoutBenchFootprint
        {
            get
            {
                float half = LookoutBenchSeats * SeatPitch / 2f + 0.035f;
                return Rect.MinMaxRect(LookoutBenchCenter.x - half, LookoutBenchCenter.z - BenchBackReach, LookoutBenchCenter.x + half, LookoutBenchCenter.z + SeatDepth / 2f);
            }
        }

        // ---- 背景人物（乘客系統）站的位置 ----

        /// <summary>
        /// 站著的人（很少：VENUE8 第 1 節第 6 點）：觀景台的欄杆邊兩個（右半邊，看城市）、平台右側一個（看右邊的山）、
        /// 空地上的一個（靠著步道邊的樹休息）、步道的路標旁一個。都離 heroine_* 出生點 1.2 公尺以上，不在活動點和動線上。
        /// </summary>
        public static readonly (Vector3 position, float yaw, string what)[] PassengerSpots =
        {
            (new Vector3(1.55f, 0f, 48.25f), 0f, "觀景台的欄杆邊"),
            (new Vector3(2.8f, 0f, 48.05f), 12f, "觀景台的欄杆邊（右）"),
            (new Vector3(3.25f, 0f, 46.4f), 75f, "觀景台的右側"),
            (new Vector3(2.75f, 0f, 22.6f), 230f, "空地的路邊"),
            (new Vector3(2.05f, 0f, 18.9f), 120f, "路標旁"),
        };

        // ---- 道標（路標：箭頭形的木牌、只有圖案，沒有字） ----

        /// <summary>兩支路標：起點的平台旁（指往山頂）、步道往右彎的地方的外側（指往山頂和往下的岔路）。</summary>
        public static readonly Vector3 SignpostAtStart = new Vector3(1.55f, 0f, 2.3f);
        public static readonly Vector3 SignpostAtBend = new Vector3(2.3f, 0f, 17.4f);
        public const float SignpostHeight = 1.85f;
        public const float SignpostPostSize = 0.11f;

        // ---- 可走範圍 ----

        /// <summary>相鄰的長方形重疊這麼多，接縫不會卡住。</summary>
        const float Overlap = 0.1f;

        /// <summary>可以走的長方形（還沒扣掉家具）：起點的平台、步道各段、木椅的小凹處、空地、觀景台。</summary>
        public static IEnumerable<Rect> WalkRects
        {
            get
            {
                float w = TrailHalfWidth - PathEdgeMargin;
                yield return Rect.MinMaxRect(Landing.xMin + PathEdgeMargin, ExitClearZ, Landing.xMax - PathEdgeMargin, Landing.yMax - PathEdgeMargin);
                yield return Rect.MinMaxRect(-w, Landing.yMax - PathEdgeMargin - Overlap, w, 15.4f);
                yield return Rect.MinMaxRect(RestNiche.xMin + PathEdgeMargin, RestNiche.yMin + PathEdgeMargin, -w + Overlap, RestNiche.yMax - PathEdgeMargin);
                // 往右彎（從 x = 0 到 x = 1.4）：三塊錯開的長方形（彎的外側離路標的木牌 0.4 公尺以上）
                yield return Rect.MinMaxRect(-0.45f, 14.6f, 0.95f, 17.4f);
                yield return Rect.MinMaxRect(0.35f, 16.8f, 1.75f, 19.6f);
                yield return Rect.MinMaxRect(0.75f, 19.0f, 2.15f, 21.6f);
                yield return Rect.MinMaxRect(Clearing.xMin + PathEdgeMargin + 0.3f, Clearing.yMin + PathEdgeMargin, Clearing.xMax - PathEdgeMargin, Clearing.yMax - PathEdgeMargin);
                // 往左彎（從 x = 1.6 到 x = 0）
                yield return Rect.MinMaxRect(0.75f, Clearing.yMax - PathEdgeMargin - Overlap, 2.45f, 34.3f);
                yield return Rect.MinMaxRect(-0.25f, 33.7f, 1.55f, 38.2f);
                yield return Rect.MinMaxRect(-w, 37.6f, w, DeckZMin + Overlap + 0.1f);
                yield return Rect.MinMaxRect(-DeckHalfWidth + WallMargin, DeckZMin, DeckHalfWidth - WallMargin, DeckZMax - WallMargin);
            }
        }

        /// <summary>可走範圍要扣掉的長方形：野外卓和長椅、圓木長椅、觀景台的長椅（加上 <see cref="FurnitureClearance"/>）。</summary>
        public static IEnumerable<(string name, Rect blocked)> BlockedRects
        {
            get
            {
                foreach (Table t in Tables) yield return (t.Name, Grow(t.SetRect, FurnitureClearance));
                yield return ("圓木長椅", Grow(FindSeat(TrailRestSeatName).CushionRect, FurnitureClearance));
                yield return ("觀景台的長椅", Grow(LookoutBenchFootprint, FurnitureClearance));
            }
        }

        /// <summary>可走範圍要扣掉的圓：涼亭的柱子、方位盤、路標（加上 <see cref="WallMargin"/>）。</summary>
        public static IEnumerable<(string name, Vector3 center, float radius)> BlockedCircles
        {
            get
            {
                foreach (Vector3 post in PavilionPosts) yield return ("涼亭的柱子", post, PavilionPostSize * 0.71f + WallMargin);
                yield return ("方位盤", DirectionDiscCenter, DirectionDiscRadius + WallMargin);
                yield return ("路標", SignpostAtStart, SignpostPostSize * 0.71f + WallMargin);
                yield return ("路標", SignpostAtBend, SignpostPostSize * 0.71f + WallMargin);
            }
        }

        public static Rect Grow(Rect r, float margin) => Rect.MinMaxRect(r.xMin - margin, r.yMin - margin, r.xMax + margin, r.yMax + margin);

        /// <summary>面向 yaw（90 的倍數）、寬 width（左右）、深 depth（前後）的東西佔的地（x、y 是世界的 x、z）。</summary>
        public static Rect RotatedFootprint(Vector3 center, float yaw, float width, float depth)
        {
            bool turned = Mathf.Abs(Mathf.Repeat(yaw, 180f) - 90f) < 1f;
            float sx = turned ? depth : width, sz = turned ? width : depth;
            return Rect.MinMaxRect(center.x - sx / 2f, center.z - sz / 2f, center.x + sx / 2f, center.z + sz / 2f);
        }

        /// <summary>可走範圍：起點的平台、步道、木椅的小凹處、空地（含涼亭裡面）、觀景台；扣掉家具、柱子、方位盤、路標。地面是平的（y = 0）。</summary>
        public static RectWalkableArea CreateWalkable()
        {
            var area = new RectWalkableArea();
            foreach (Rect r in WalkRects) area.AddArea(r.xMin, r.xMax, r.yMin, r.yMax);
            foreach ((string _, Rect b) in BlockedRects) area.Block(b.xMin, b.xMax, b.yMin, b.yMax);
            foreach ((string _, Vector3 center, float radius) in BlockedCircles) area.BlockCircle(center, radius);
            return area;
        }

        /// <summary>從 start 走到三個活動點的路線（轉角的點），測試照這些點一步一步走。</summary>
        public static Vector3[] PathToTrail => new[] { StartSpot, new Vector3(0.42f, 0f, 4f), TrailPlayerStand };
        public static Vector3[] PathToPavilion => new[]
        {
            StartSpot, new Vector3(0.2f, 0f, 15.0f), new Vector3(1.3f, 0f, 19.0f), new Vector3(1.3f, 0f, 23.0f), new Vector3(-4.2f, 0f, 23.0f),
            PavilionPlayerStand,
        };
        public static Vector3[] PathToLookout => new[]
        {
            StartSpot, new Vector3(0.2f, 0f, 15.0f), new Vector3(1.3f, 0f, 19.0f), new Vector3(1.5f, 0f, 30.5f), new Vector3(1.2f, 0f, 34.0f),
            new Vector3(0.4f, 0f, 37.8f), new Vector3(0f, 0f, 43.4f), new Vector3(-0.9f, 0f, 44.6f), new Vector3(-0.9f, 0f, 46.5f), LookoutPlayerStand,
        };
        /// <summary>從 start 到最遠的活動點，路程最多 60 公尺（VENUE8 第 1 節第 5 點）。</summary>
        public const float MaxRouteLength = 60f;

        public static float RouteLength(IReadOnlyList<Vector3> points)
        {
            float sum = 0f;
            for (int i = 1; i < points.Count; i++) sum += Vector3.Distance(points[i - 1], points[i]);
            return sum;
        }

        // ---- 地形（看得到的景；可走的範圍本身是平的） ----

        /// <summary>
        /// 稜線上的平地（步道、起點的平台、空地、觀景台的後方）以外，地面往兩側和前方慢慢變低：
        /// 越往外越陡，大約 200 公尺外降到山腳的平地（<see cref="PlainY"/>）。東側（左，往城市的那一側）比較陡、西側比較緩，觀景台前面最陡。
        /// 起點後面（−Z）是爬上來的那條稜線，往北慢慢下降（推估）。
        /// </summary>
        public const float PlainY = -46f;
        /// <summary>地形往外降到這麼深（比城市的地面再低 0.6 公尺：城市的地面蓋在地形上面，兩個不會在同一個高度閃爍）。</summary>
        public const float SlopeDepth = 46.6f;

        /// <summary>點 (x, z) 到稜線上的平地的距離（公尺；在平地裡是 0）。</summary>
        public static float DistanceToFlat(float x, float z)
        {
            var p = new Vector2(x, z);
            float best = float.PositiveInfinity;
            for (int i = 1; i < TrailLine.Length; i++)
            {
                var a = new Vector2(TrailLine[i - 1].x, TrailLine[i - 1].z);
                var b = new Vector2(TrailLine[i].x, TrailLine[i].z);
                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t) - (TrailHalfWidth + 0.35f));
            }
            // 觀景台下面的地面：後面三分之二和步道一樣高，前面 1.5 公尺開始往下（平台從稜線的盡頭往斜坡外伸出去）
            foreach (Rect r in new[] { Landing, RestNiche, Clearing, Rect.MinMaxRect(-DeckHalfWidth - 0.5f, DeckZMin - 0.5f, DeckHalfWidth + 0.5f, DeckZMax - 1.5f) })
            {
                float dx = Mathf.Max(r.xMin - x, 0f, x - r.xMax);
                float dz = Mathf.Max(r.yMin - z, 0f, z - r.yMax);
                best = Mathf.Min(best, Mathf.Sqrt(dx * dx + dz * dz));
            }
            return Mathf.Max(0f, best);
        }

        /// <summary>地面的高度（看得到的景用；可走範圍一律 y = 0）。</summary>
        public static float GroundHeight(float x, float z)
        {
            float d = DistanceToFlat(x, z);
            // 往哪一側下去：東側（−X）陡、西側（+X）緩、觀景台前面（+Z）最陡
            float east = Mathf.Clamp01(-x / 30f), west = Mathf.Clamp01(x / 30f), south = Mathf.Clamp01((z - DeckZMax) / 25f);
            float lambda = 62f - 18f * east + 12f * west - 22f * south;
            float drop = SlopeDepth * (1f - Mathf.Exp(-Mathf.Pow(d / Mathf.Max(lambda, 20f), 1.25f)));
            // 稜線往北（起點後面）慢慢下降：階梯的坡度在最前面，之後變緩
            float north = z < 0f ? -(0.5f * Mathf.Min(-z, 4f) + 0.22f * Mathf.Max(-z - 4f, 0f)) : 0f;
            float h = -drop + north;
            return Mathf.Max(h, -SlopeDepth);
        }

        // ---- 遠景 ----

        /// <summary>
        /// 遠景的城市、電車線都是「縮小、拉近」的模型（鏡頭的遠裁切面只有 1500 公尺）：真實的距離和大小除以 <see cref="PanoramaScale"/>，
        /// 從觀景台看過去的角度大小和真的一樣（例如 0.7 公里外的高架橋，放在 245 公尺、大小 1/2.9）。
        /// 第一版用 1/4、電車線放在 400 公尺：高架橋和電車從觀景台看只有一兩個像素高，認不出來（2026-12-10 截圖），所以拉近、放大。
        /// </summary>
        public const float PanoramaScale = 2.9f;
        /// <summary>觀景台的眼睛（遠景的方向、距離都從這裡量）。</summary>
        public static Vector3 PanoramaEye => new Vector3(0f, 1.6f, DeckZMax - 0.7f);
        /// <summary>城市的地面（山腳的平地）：y = <see cref="PlainY"/>（比觀景台低 46 公尺：真實約 130 公尺的郊山，推估）。</summary>
        public const float CityNear = 240f;
        public const float CityFar = 1250f;
        /// <summary>城市在觀景台的哪些方向（度；0 = 正前方 +Z，負的是左邊）。</summary>
        public const float CityLeftAngle = -115f;
        public const float CityRightAngle = 52f;
        /// <summary>
        /// 高架的電車線：從左後方斜斜地橫過山腳的城市（兩點之間的直線），從觀景台看最近的地方約 245 公尺。
        /// 高架橋的軌道面比地面高 3.5 公尺（真實約 10 公尺）、橋面寬 3.8（真實約 11 公尺的複線），兩側有隔音牆（推估）。
        /// 車站在 <see cref="StationAlong"/>（沿線的比例），從觀景台看在正前方稍微偏左。
        /// </summary>
        public static readonly Vector3 RailwayFrom = new Vector3(-1200f, PlainY, 150f);
        public static readonly Vector3 RailwayTo = new Vector3(1150f, PlainY, 420f);
        public const float ViaductHeight = 3.5f;
        public const float ViaductWidth = 3.8f;
        public const float StationAlong = 0.47f;
        public const float StationLength = 75f;
        /// <summary>
        /// 遠景的電車（10 節，縮小 1/2.9：一節 7 公尺、寬 1.02、軌道面到車頂 1.25 公尺）：四列、兩個方向來回、在車站停 20 秒。
        /// 開 6.2 公尺／秒（真實約 65 公里／小時），從觀景台看每秒移動不到 1.5 度：很慢地橫過畫面。
        /// </summary>
        public const int TrainCars = 10;
        public const float TrainCarLength = 7.0f;
        public const float TrainCarWidth = 1.02f;
        public const float TrainCarHeight = 1.25f;
        public const float TrainSpeed = 6.2f;
        public const float TrainAcceleration = 0.35f;
        public const float TrainDwell = 20f;
        public const string TrainName = "遠景的電車";

        /// <summary>沿線的比例 t（0–1）的位置（高架橋的軌道面）。</summary>
        public static Vector3 RailwayPoint(float t) => Vector3.Lerp(RailwayFrom, RailwayTo, t) + Vector3.up * ViaductHeight;
        public static float RailwayLength => Vector3.Distance(RailwayFrom, RailwayTo);
        public static Vector3 RailwayDirection => (RailwayTo - RailwayFrom).normalized;

        /// <summary>最遠的山（一層一層變淡）：1100–1400 公尺。</summary>
        public const float MountainNear = 1080f;
        public const float MountainFar = 1400f;

        // ---- 光 ----

        /// <summary>
        /// 太陽：十月中旬下午三點多（高度約 20 度 [S1]）。從觀景台看，太陽在右前方 60 度（真實的方位約 242 度：西南偏西；
        /// 觀景台朝南）。步道上太陽在右前方，右側的樹擋住低角度的光，地上有樹影和光斑。
        /// </summary>
        public const float SunElevation = 20f;
        public const float SunYaw = 60f;
        public static Vector3 SunDirection => Quaternion.Euler(-SunElevation, SunYaw, 0f) * Vector3.forward;
        public static readonly Color SunColor = new Color(1.00f, 0.90f, 0.76f);
        public const float SunIntensity = 1.55f;

        /// <summary>即時燈的上限（太陽 1、涼亭裡的補光 1、兩個活動點臉上的補光 2）。</summary>
        public const int MaxRealtimeLights = 12;
        /// <summary>會投影子的即時燈的上限（交辦：2 盞以內；這裡只有太陽）。</summary>
        public const int MaxShadowedLights = 2;
        /// <summary>效能的上限（VENUE8 第 1 節第 5 點：範圍比店面大的去處）。</summary>
        public const int MaxRenderers = 220;
        public const int MaxTriangles = 250000;
    }
}
