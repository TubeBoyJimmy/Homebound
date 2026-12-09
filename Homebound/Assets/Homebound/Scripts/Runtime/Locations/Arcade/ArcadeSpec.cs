using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 電玩場所（地點 arcade，第八批 W2-F）的尺寸與配置：車站附近一家電子遊樂場（ゲームセンター）的一樓，室內、永遠是晚上。
    /// 兩個主角下班後或星期六來這裡一起玩：入口附近是兩排夾娃娃機，往裡是音樂遊戲，東北角是兩台拍貼機。
    /// <para>
    /// 數字後面註明來源（2026-12-10 查的；網址和原文在 E:\Dev\hb\tools-arcade\results\reference.md）。只有讀過原文的才寫「查過」，其餘是「推估」。
    /// [C1] 夾娃娃機 CLENA3 Jack／CLENA3 的發表新聞（gamebiz.jp/news/376652）：CLENA3 Jack W850×D920×H1,450、CLENA3（兩人台）W1,710×D1,050×H2,000 mm。查過。
    /// [C2] 夾娃娃機「クレナグラン」的發表新聞（gamebiz.jp/news/395979）：W1,305×D1,346×H2,185 mm、三爪和兩爪可以切換。查過。
    /// [C3] UFO CATCHER 9 Second 的經銷商頁（coinopexpress.com）：W1685 x D1050 x H2005 mm、機身／軌道／出口都有 LED。查過。
    /// [T1] 太鼓的機台（MAT-670Ls）的出租頁（event21.co.jp）：H1,960×W1,270×D960 mm、兩人同時玩、底座 W1,270×D930×H1,210。查過。
    /// [P1] 音樂遊戲 pop'n music 的按鈕（rhythm-cons.wiki）：主要的按鈕是直徑 100 mm 的圓頂按鈕、螢幕往後仰 15 度。查過。
    /// [S1] 拍貼機（MAT-757Ls）的出租頁（event21.co.jp）：W1,800×D3,000×H2,300 mm、700 kg。查過。
    /// [V] 飲料自動販賣機：沿用公園的規格（<see cref="ParkSpec.VendingWidth"/> 等，ParkSpec 的 [V1][V2]）。
    /// </para>
    /// 座標：店門那一面牆（南牆）的室內面是 z = 0，往店內是 +Z；店的中線是 x = 0；地板 y = 0（平的，玩家只會水平移動）。
    /// 家具和機台的佔地（<see cref="Footprint"/>）同時決定碰撞體和可走範圍要扣掉的長方形。
    /// </summary>
    public static class ArcadeSpec
    {
        // ---- 介面：這些名稱是合約，流程的程式照這些名稱來找（STORY-DATA.md 第 9 節） ----

        public const string LocationId = "arcade";
        public const string DisplayName = "電玩場所";
        /// <summary>她的出生點：start 的左手邊，並肩、面向同一邊（兩個人是一起到的）。</summary>
        public const string HeroineStartSpawnId = "heroine_start";
        /// <summary>座位（休息的凳子）的物件名稱（和其他地點一樣）。</summary>
        public const string SeatObjectName = "座位";

        public const string CraneActivityId = "crane_game";
        public const string CraneActivityName = "夾娃娃機";
        public const string RhythmActivityId = "rhythm_game";
        public const string RhythmActivityName = "音樂遊戲";
        public const string PhotoActivityId = "photo_booth";
        public const string PhotoActivityName = "拍貼機";

        // 活動點那一台夾娃娃機「之後可以玩」的結構（物件名稱；階層見 ArcadeCraneMachine）
        public const string CraneMachineName = "crane_machine";
        public const string CraneRailZName = "crane_rail_z";
        public const string CraneRailXName = "crane_rail_x";
        public const string CraneClawName = "crane_claw";
        public const string CraneClawArmPrefix = "crane_claw_arm_";
        public const string CraneCableName = "crane_cable";
        public const string CranePrizesName = "crane_prizes";
        public const string CranePrizePrefix = "crane_prize_";
        public const string CraneJoystickName = "crane_joystick";
        public const string CraneButtonName = "crane_button";
        public const string CraneExitName = "crane_exit";
        public const string CraneExitFlapName = "crane_exit_flap";
        public const string CraneHoleName = "crane_hole";

        // 活動點那一台音樂遊戲
        public const string RhythmMachineName = "rhythm_machine";
        public const string RhythmPlayerButtonsName = "rhythm_buttons_player";
        public const string RhythmHeroineButtonsName = "rhythm_buttons_heroine";
        public const string RhythmButtonPrefix = "rhythm_button_";
        public const string RhythmScreenName = "rhythm_screen";

        // 活動點那一台拍貼機
        public const string PhotoBoothName = "photo_booth_machine";
        public const string PhotoLensName = "photo_booth_lens";
        public const string PhotoBackdropName = "photo_booth_backdrop";
        public const string PhotoScreenName = "photo_booth_screen";
        /// <summary>入口拉上的布簾（平常關掉＝綁在兩邊；之後的流程拍照時可以打開這個物件，從鏡頭看就只有背景板，看不到外面）。</summary>
        public const string PhotoCurtainClosedName = "photo_booth_curtain_closed";

        // ---- 房間 ----

        /// <summary>店面寬 14 公尺（交辦指定約 14 × 18）。</summary>
        public const float Width = 14.0f;
        public const float HalfWidth = Width / 2f;
        /// <summary>店面深 18 公尺（含後場：北邊 3.4 公尺是員工區、廁所，用一道牆隔開，見 <see cref="BackWallZ"/>）。</summary>
        public const float Depth = 18.0f;
        /// <summary>天花板（塗黑、露出風管的「スケルトン天井」）高 3.20 公尺（推估：一般店舖 2.6–2.8 m，CafeSpec [D1]；這裡沒有吊頂，到樓板底）。</summary>
        public const float CeilingHeight = 3.20f;
        public const float OuterWallThickness = 0.20f;

        /// <summary>店門（雙開的自動門，玻璃，關著）：開口寬 1.80、高 2.30 公尺（推估）。</summary>
        public const float DoorCenterX = 0f;
        public const float DoorWidth = 1.80f;
        public const float DoorHeight = 2.30f;
        public const float DoorLeftX = DoorCenterX - DoorWidth / 2f;
        public const float DoorRightX = DoorCenterX + DoorWidth / 2f;
        /// <summary>店面的玻璃窗（門的兩側，推估）：窗台 0.45、上緣 2.60 公尺；下半貼了一段霧面的裝飾膜。</summary>
        public const float WindowSill = 0.45f;
        public const float WindowHead = 2.60f;
        public const float WindowFilmTop = 1.10f;
        public static readonly (float from, float to)[] FrontWindows = { (-6.50f, -1.40f), (1.40f, 6.50f) };

        /// <summary>後場的隔牆：z = 14.60（室內面），從西牆到拍貼機區的西邊；牆後面是員工區和廁所（兩扇關著的門，裝飾）。</summary>
        public const float BackWallZ = 14.60f;
        public const float BackWallThickness = 0.15f;
        public const float BackWallEastX = 1.85f;
        public static readonly (float from, float to)[] BackDoors = { (-6.70f, -5.85f), (-5.45f, -4.60f) };
        public const float BackDoorHeight = 2.10f;

        // ---- 夾娃娃機（兩排、各 5 台，面對中間的走道） ----

        /// <summary>
        /// 一台（一個人玩的玻璃櫃）寬 1.00、深 1.05、高 2.05 公尺（推估）：兩人台的 CLENA3 W1,710×D1,050×H2,000 [C1]、UFO CATCHER 9 Second W1685×D1050×H2005 [C3]
        /// 一半約 0.85 公尺寬；一人台的クレナグラン W1,305×D1,346×H2,185 [C2]、CLENA3 Jack W850×D920×H1,450 [C1]。取一人台的中間值。
        /// </summary>
        public const float CraneWidth = 1.00f;
        public const float CraneDepth = 1.05f;
        public const float CraneHeight = 2.05f;
        /// <summary>下面的機櫃到 0.82 公尺，上面是玻璃櫃（0.82–1.88），最上面是發光的招牌（1.88–2.05）。推估。</summary>
        public const float CraneBaseTop = 0.82f;
        public const float CraneCaseTop = 1.88f;
        /// <summary>獎品台（玻璃櫃的底）的高度。</summary>
        public const float CraneBedHeight = 0.86f;
        /// <summary>操作面板：從機櫃正面凸出 0.14、上緣 0.92 公尺、寬 0.50，偏右（推估；CLENA3 Jack 特別強調面板「比較低」[C1]）。</summary>
        public const float CranePanelTop = 0.92f;
        public const float CranePanelProtrusion = 0.14f;
        public const float CranePanelWidth = 0.50f;
        public const float CranePanelCenterX = 0.12f;
        /// <summary>搖桿和按鈕在面板上的位置（機台座標：x 往右、z 往機台裡面）。</summary>
        public static readonly Vector3 CraneJoystickLocal = new Vector3(0.00f, CranePanelTop, -0.07f);
        public static readonly Vector3 CraneButtonLocal = new Vector3(0.24f, CranePanelTop, -0.07f);
        /// <summary>取出口（機櫃正面左下）：中心 x −0.27、寬 0.30、高 0.20–0.48 公尺（推估）。</summary>
        public const float CraneExitCenterX = -0.27f;
        public const float CraneExitWidth = 0.30f;
        public const float CraneExitBottom = 0.20f;
        public const float CraneExitTop = 0.48f;
        /// <summary>獎品掉下去的洞（玻璃櫃裡的前左角，有透明的擋板圍著）：x −0.45 到 −0.15、z 0.06 到 0.36。</summary>
        public static readonly Rect CraneHole = Rect.MinMaxRect(-0.45f, 0.06f, -0.15f, 0.36f);
        /// <summary>透明擋板的高度（推估）。</summary>
        public const float CraneHoleGuardHeight = 0.12f;
        /// <summary>
        /// 爪子能到的範圍（機台座標）：左右 x −0.32 到 0.32、前後 z 0.18 到 0.84；平常停在洞的正上方（<see cref="CraneClawHome"/>）。
        /// 軌道（爪子的吊點）的高度 <see cref="CraneGantryY"/>、爪子平常吊在 <see cref="CraneClawRestY"/>、最低放到 <see cref="CraneClawLowestY"/>（碰到獎品台之前）。
        /// </summary>
        public const float CraneTravelXMin = -0.32f;
        public const float CraneTravelXMax = 0.32f;
        public const float CraneTravelZMin = 0.18f;
        public const float CraneTravelZMax = 0.84f;
        public static readonly Vector2 CraneClawHome = new Vector2(-0.30f, 0.21f);
        public const float CraneGantryY = 1.80f;
        public const float CraneClawRestY = 1.60f;
        public const float CraneClawLowestY = 1.00f;
        /// <summary>三爪：每一支爪子的長度（推估）、張開的角度。</summary>
        public const float CraneClawArmLength = 0.17f;
        public const float CraneClawOpenDegrees = 28f;

        /// <summary>兩排機台正面（不含操作面板）的 x：西排在 −1.40、東排在 +1.40。中間的走道（操作面板之間）淨寬 2.52 公尺。</summary>
        public const float CraneRowFrontX = 1.40f;
        public const float CranePitch = 1.04f;
        public const float CraneFirstZ = 4.02f;
        public const int CranesPerRow = 5;
        /// <summary>活動點那一台：東排第 3 台（中間那台，兩邊的機台在照片裡都亮著）。</summary>
        public const int ActivityCraneIndex = 2;

        /// <summary>一台夾娃娃機的位置：機櫃正面中心的地板、往機台裡面的方向（機台座標的 +Z）。</summary>
        public readonly struct CraneSlot
        {
            public readonly int Row;          // 0 = 西排、1 = 東排
            public readonly int Index;        // 0 = 靠入口
            public readonly Vector3 Front;    // 機櫃正面中心（地板）
            public readonly Vector3 Inward;   // 往機台裡面

            public CraneSlot(int row, int index, Vector3 front, Vector3 inward)
            {
                Row = row;
                Index = index;
                Front = front;
                Inward = inward;
            }

            public Quaternion Rotation => Quaternion.LookRotation(Inward, Vector3.up);
            /// <summary>機台座標 → 店裡的座標。</summary>
            public Vector3 ToWorld(Vector3 local) => Front + Rotation * local;
            public bool IsActivity => Row == 1 && Index == ActivityCraneIndex;
            public float CenterZ => Front.z;
        }

        public static readonly CraneSlot[] Cranes = BuildCranes();

        static CraneSlot[] BuildCranes()
        {
            var list = new List<CraneSlot>();
            for (int row = 0; row < 2; row++)
            {
                float sign = row == 0 ? -1f : 1f;
                for (int i = 0; i < CranesPerRow; i++)
                    list.Add(new CraneSlot(row, i, new Vector3(sign * CraneRowFrontX, 0f, CraneFirstZ + i * CranePitch), new Vector3(sign, 0f, 0f)));
            }
            return list.ToArray();
        }

        public static CraneSlot ActivityCrane
        {
            get
            {
                foreach (CraneSlot s in Cranes)
                    if (s.IsActivity) return s;
                throw new KeyNotFoundException("activity crane");
            }
        }

        public static float CraneRowZMin => CraneFirstZ - CraneWidth / 2f;
        public static float CraneRowZMax => CraneFirstZ + (CranesPerRow - 1) * CranePitch + CraneWidth / 2f;

        // ---- 音樂遊戲（三台雙人的機台，背靠後場的隔牆，面向入口） ----

        /// <summary>一台寬 1.30、深 0.96、高 1.96 公尺：照太鼓的雙人機台 H1,960×W1,270×D960 [T1]。前面一排大按鈕（每個人 5 顆）。</summary>
        public const float RhythmWidth = 1.30f;
        public const float RhythmDepth = 0.96f;
        public const float RhythmHeight = 1.96f;
        /// <summary>按鈕的面板高 0.84、深 0.60 公尺（推估：站著按的高度）。</summary>
        public const float RhythmConsoleTop = 0.84f;
        public const float RhythmConsoleDepth = 0.60f;
        /// <summary>按鈕是直徑 100 mm 的圓頂按鈕 [P1]；每個人一排 5 顆，中心距 0.112 公尺（推估）。</summary>
        public const float RhythmButtonDiameter = 0.100f;
        public const float RhythmButtonPitch = 0.112f;
        public const int RhythmButtonsPerPlayer = 5;
        /// <summary>兩個人的按鈕組中心離機台中線各 0.36 公尺：兩個人並肩相距 0.72（她走路的範圍半徑 0.6，玩家站得進去）。</summary>
        public const float RhythmPlayerOffsetX = 0.36f;
        /// <summary>按鈕組的中心離面板前緣多遠。</summary>
        public const float RhythmButtonsFromFront = 0.24f;
        /// <summary>螢幕 1.12 × 0.63 公尺（16:9，約 50 吋，推估）、中心高 1.36、往後仰 15 度 [P1]。</summary>
        public const float RhythmScreenWidth = 1.12f;
        public const float RhythmScreenHeight = 0.63f;
        public const float RhythmScreenCenterY = 1.36f;
        public const float RhythmScreenTilt = 15f;
        /// <summary>螢幕的中心離面板前緣多遠（往機台裡面）。</summary>
        public const float RhythmScreenFromFront = 0.70f;
        /// <summary>兩個人站在面板前緣前面 0.40 公尺。</summary>
        public const float RhythmStandFromFront = 0.40f;
        public static readonly float[] RhythmCenterX = { -2.95f, -1.50f, -0.05f };
        public const float RhythmBackZ = BackWallZ - 0.05f;
        public const float RhythmFrontZ = RhythmBackZ - RhythmDepth;
        /// <summary>活動點那一台：最東邊那台（x −0.05，從入口沿著走道看過去正好在盡頭）。</summary>
        public const int ActivityRhythmIndex = 2;
        public static Vector3 RhythmFront(int index) => new Vector3(RhythmCenterX[index], 0f, RhythmFrontZ);

        // ---- 拍貼機（兩台，東北角，中間夾著一條 1.4 公尺的小走道） ----

        /// <summary>一台寬 1.80、深 3.00、高 2.30 公尺 [S1]：背景板 → 拍照的空間 → 鏡頭和燈的那一面 → 後面的塗鴉區。</summary>
        public const float PhotoBoothWidth = 1.80f;
        public const float PhotoBoothDepth = 3.00f;
        public const float PhotoBoothHeight = 2.30f;
        public const float PhotoBackdropThickness = 0.06f;
        /// <summary>拍照的空間深 1.56（背景板到鏡頭那一面）、鏡頭和燈的機身深 0.58、塗鴉區深 0.80（推估，合計 3.00）。</summary>
        public const float PhotoShootDepth = 1.56f;
        public const float PhotoCameraUnitDepth = 0.58f;
        public const float PhotoEditDepth = PhotoBoothDepth - PhotoBackdropThickness - PhotoShootDepth - PhotoCameraUnitDepth;
        public const float PhotoSideWall = 0.04f;
        /// <summary>拍照空間側面的入口（布簾綁在兩邊）：從背景板往前 0.30 到 1.30、高 1.98（推估）。</summary>
        public const float PhotoEntranceFrom = 0.30f;
        public const float PhotoEntranceTo = 1.30f;
        public const float PhotoEntranceHeight = 1.98f;
        /// <summary>鏡頭的高度 1.55 公尺（推估：比站著的眼睛高一點、往下拍）。</summary>
        public const float PhotoLensHeight = 1.55f;
        /// <summary>兩個人站在背景板前面 0.62 公尺（離鏡頭約 0.95 公尺）、並肩相距 0.76。</summary>
        public const float PhotoStandFromBackdrop = 0.62f;
        public const float PhotoStandHalfApart = 0.38f;

        /// <summary>一台拍貼機：原點是背景板內面的中心（地板），+Z 是兩個人面向的方向（鏡頭）。entranceOnRight：入口在 +X（兩個人的右手邊）那一側。</summary>
        public readonly struct BoothSlot
        {
            public readonly Vector3 Origin;
            public readonly bool EntranceOnRight;
            public readonly bool IsActivity;

            public BoothSlot(Vector3 origin, bool entranceOnRight, bool isActivity)
            {
                Origin = origin;
                EntranceOnRight = entranceOnRight;
                IsActivity = isActivity;
            }

            public Vector3 ToWorld(Vector3 local) => Origin + local;
            public float XMin => Origin.x - PhotoBoothWidth / 2f;
            public float XMax => Origin.x + PhotoBoothWidth / 2f;
            public float ZMin => Origin.z - PhotoBackdropThickness;
            public float ZMax => ZMin + PhotoBoothDepth;
            /// <summary>鏡頭那一面（朝兩個人）的 z。</summary>
            public float CameraFaceZ => Origin.z + PhotoShootDepth;
            public float EntranceSideX => EntranceOnRight ? XMax : XMin;
        }

        /// <summary>背景板的外面（朝店內）在 z = 14.85，比後場的隔牆退後 0.25。</summary>
        public const float PhotoBackdropOuterZ = 14.85f;
        /// <summary>東邊那台（活動點，入口在西邊、朝小走道）和西邊那台（入口在東邊）。</summary>
        public static readonly BoothSlot[] Booths =
        {
            new BoothSlot(new Vector3(5.95f, 0f, PhotoBackdropOuterZ + PhotoBackdropThickness), entranceOnRight: false, isActivity: true),
            new BoothSlot(new Vector3(2.75f, 0f, PhotoBackdropOuterZ + PhotoBackdropThickness), entranceOnRight: true, isActivity: false),
        };
        public static BoothSlot ActivityBooth => Booths[0];
        /// <summary>兩台中間的小走道（x 範圍）：淨寬 1.40 公尺。</summary>
        public static float AlleyXMin => Booths[1].XMax;
        public static float AlleyXMax => Booths[0].XMin;

        // ---- 其他：兌幣機、櫃檯、休息的凳子、放包包的籃子、展示櫃、自動販賣機、柱子、空氣曲棍球台 ----

        /// <summary>兌幣機（千圓紙鈔換百圓硬幣）：寬 0.40、深 0.40、高 1.40 公尺（推估；自立式的兌幣機 H1,350×W340×D370 是搜尋結果的摘要，沒有讀到原文）。各靠在一排夾娃娃機靠入口的那一端。</summary>
        public const float ExchangerWidth = 0.40f;
        public const float ExchangerDepth = 0.40f;
        public const float ExchangerHeight = 1.40f;

        /// <summary>櫃檯（沒有店員）：高 1.00、深 0.60、長 3.00 公尺（推估），後面是 0.80 的工作空間和靠牆的景品架（深 0.40、高 2.00）。</summary>
        public const float CounterHeight = 1.00f;
        public const float CounterDepth = 0.60f;
        public const float CounterFrontX = -5.20f;
        public const float CounterZMin = 4.40f;
        public const float CounterZMax = 7.40f;
        public const float CounterShelfDepth = 0.40f;
        public const float CounterShelfHeight = 2.00f;

        /// <summary>休息的方凳（布面）：座面 0.42 見方、座面高 0.46（= 電車長椅，女主角的坐姿照這個調）、座墊厚 0.08、底座往內縮 2 公分。</summary>
        public const float StoolSeatSize = 0.42f;
        public const float StoolCushionThickness = 0.08f;
        public const float StoolBaseInset = 0.02f;
        public static float StoolSeatHeight => TrainCarSpec.SeatSurfaceHeight;
        /// <summary>坐姿的髖關節離座墊後緣約 0.13 公尺（同 TrainCarSpec.HipsFromBackrest）：臀部比座墊中心往後這麼多。</summary>
        public static float StoolHipsBackOffset => StoolSeatSize / 2f - TrainCarSpec.HipsFromBackrest;
        /// <summary>站起來時往前多遠。</summary>
        public const float StoolStandForward = 0.50f;
        /// <summary>六張凳子（兩張一組）：音樂遊戲旁邊（面向東）、拍貼機前面（面向西）、入口東側靠窗的休息角（面向西，看得到店門和走道）。</summary>
        public static readonly (Vector3 center, float yaw)[] Stools =
        {
            (new Vector3(-5.60f, 0f, 11.90f), 90f), (new Vector3(-5.60f, 0f, 12.60f), 90f),
            (new Vector3(6.30f, 0f, 11.60f), 270f), (new Vector3(6.30f, 0f, 12.30f), 270f),
            (new Vector3(6.35f, 0f, 1.45f), 270f), (new Vector3(6.35f, 0f, 2.15f), 270f),
        };

        /// <summary>放包包的籃子：音樂遊戲兩端各一個小架子（寬 0.50、深 0.45、高 0.62，兩層，推估）。</summary>
        public static readonly Vector3[] BasketStands = { new Vector3(-4.00f, 0f, 14.30f), new Vector3(1.00f, 0f, 14.30f) };
        public const float BasketStandWidth = 0.50f;
        public const float BasketStandDepth = 0.45f;
        public const float BasketStandHeight = 0.62f;

        /// <summary>入口兩側、靠著窗的獎品展示櫃（玻璃櫃，兩層，推估）。</summary>
        public static readonly Rect[] ShowcaseAreas = { Rect.MinMaxRect(-6.40f, 0.40f, -4.60f, 0.95f), Rect.MinMaxRect(2.70f, 0.40f, 4.50f, 0.95f) };
        public const float ShowcaseHeight = 1.60f;

        /// <summary>飲料自動販賣機（東牆，面向西）：尺寸同公園 [V]。</summary>
        public static Rect VendingArea => Rect.MinMaxRect(HalfWidth - ParkSpec.VendingDepth, 9.50f, HalfWidth, 9.50f + ParkSpec.VendingWidth);

        /// <summary>結構柱：0.60 見方（推估），在夾娃娃機區和後面之間。</summary>
        public static readonly Vector3[] Columns = { new Vector3(-4.20f, 0f, 10.20f), new Vector3(4.20f, 0f, 10.20f) };
        public const float ColumnSize = 0.60f;

        /// <summary>空氣曲棍球台（東側，長邊沿著 z）：2.20 × 1.20、高 0.80 公尺（推估；常見的 7–8 呎 × 4 呎）。</summary>
        public static readonly Rect AirHockeyArea = Rect.MinMaxRect(4.15f, 5.00f, 5.35f, 7.20f);
        public const float AirHockeyHeight = 0.80f;

        // ---- 佔地 ----

        /// <summary>可走範圍和家具之間留的距離：頭的半徑 0.12 公尺再加 3 公分（同咖啡廳）。</summary>
        public const float FurnitureClearance = 0.15f;

        public readonly struct Footprint
        {
            public readonly string Name;
            public readonly float XMin;
            public readonly float XMax;
            public readonly float ZMin;
            public readonly float ZMax;
            public readonly float Height;

            public Footprint(string name, float xMin, float xMax, float zMin, float zMax, float height)
            {
                Name = name;
                XMin = Mathf.Min(xMin, xMax);
                XMax = Mathf.Max(xMin, xMax);
                ZMin = Mathf.Min(zMin, zMax);
                ZMax = Mathf.Max(zMin, zMax);
                Height = height;
            }

            public float SizeX => XMax - XMin;
            public float SizeZ => ZMax - ZMin;
            public Vector3 Center => new Vector3((XMin + XMax) / 2f, Height / 2f, (ZMin + ZMax) / 2f);
            public Vector3 Size => new Vector3(SizeX, Height, SizeZ);
            public Rect Area => Rect.MinMaxRect(XMin, ZMin, XMax, ZMax);
            public Rect Blocked => Rect.MinMaxRect(XMin - FurnitureClearance, ZMin - FurnitureClearance, XMax + FurnitureClearance, ZMax + FurnitureClearance);

            public bool Overlaps(Footprint other)
            {
                return XMin < other.XMax - 1e-4f && other.XMin < XMax - 1e-4f && ZMin < other.ZMax - 1e-4f && other.ZMin < ZMax - 1e-4f;
            }
        }

        static Footprint Rect2(string name, Rect r, float height) => new Footprint(name, r.xMin, r.xMax, r.yMin, r.yMax, height);

        /// <summary>兩排夾娃娃機（含凸出的操作面板）。</summary>
        public static Footprint CraneRow(int row)
        {
            float sign = row == 0 ? -1f : 1f;
            float front = sign * (CraneRowFrontX - CranePanelProtrusion);
            float back = sign * (CraneRowFrontX + CraneDepth);
            return new Footprint(row == 0 ? "西排的夾娃娃機" : "東排的夾娃娃機", front, back, CraneRowZMin, CraneRowZMax, CraneHeight);
        }

        public static Footprint Exchanger(int row)
        {
            float sign = row == 0 ? -1f : 1f;
            float x = sign * (CraneRowFrontX + CraneDepth / 2f);
            return new Footprint("兌幣機", x - ExchangerWidth / 2f, x + ExchangerWidth / 2f, CraneRowZMin - 0.02f - ExchangerDepth, CraneRowZMin - 0.02f, ExchangerHeight);
        }

        /// <summary>櫃檯（含後面的工作空間和景品架：整塊不能走進去）。</summary>
        public static Footprint Counter => new Footprint("櫃檯", -HalfWidth, CounterFrontX, CounterZMin, CounterZMax, CounterHeight);
        public static Footprint CounterShelf => new Footprint("景品架", -HalfWidth, -HalfWidth + CounterShelfDepth, CounterZMin, CounterZMax, CounterShelfHeight);

        public static Footprint Rhythm(int index)
        {
            float x = RhythmCenterX[index];
            return new Footprint("音樂遊戲的機台", x - RhythmWidth / 2f, x + RhythmWidth / 2f, RhythmFrontZ, RhythmBackZ, RhythmHeight);
        }

        public static Footprint Stool(int index)
        {
            Vector3 c = Stools[index].center;
            return new Footprint("凳子", c.x - StoolSeatSize / 2f, c.x + StoolSeatSize / 2f, c.z - StoolSeatSize / 2f, c.z + StoolSeatSize / 2f, StoolSeatHeight);
        }

        public static Footprint BasketStand(int index)
        {
            Vector3 c = BasketStands[index];
            return new Footprint("放包包的籃子", c.x - BasketStandWidth / 2f, c.x + BasketStandWidth / 2f, c.z - BasketStandDepth / 2f, c.z + BasketStandDepth / 2f, BasketStandHeight);
        }

        public static Footprint Column(int index)
        {
            Vector3 c = Columns[index];
            return new Footprint("柱子", c.x - ColumnSize / 2f, c.x + ColumnSize / 2f, c.z - ColumnSize / 2f, c.z + ColumnSize / 2f, CeilingHeight);
        }

        public static Footprint Booth(int index)
        {
            BoothSlot b = Booths[index];
            return new Footprint("拍貼機", b.XMin, b.XMax, b.ZMin, b.ZMax, PhotoBoothHeight);
        }

        public static Footprint Showcase(int index) => Rect2("展示櫃", ShowcaseAreas[index], ShowcaseHeight);
        public static Footprint Vending => Rect2("自動販賣機", VendingArea, ParkSpec.VendingHeight);
        public static Footprint AirHockey => Rect2("空氣曲棍球台", AirHockeyArea, AirHockeyHeight);

        /// <summary>
        /// 擋路的東西（可走範圍扣掉它們、加上 <see cref="FurnitureClearance"/>）。拍貼機不在這裡：它們在主要範圍之外，
        /// 小走道和拍貼機裡面是另外加的長方形（<see cref="CreateWalkable"/>）。
        /// </summary>
        public static Footprint[] Obstacles => BuildObstacles();

        static Footprint[] BuildObstacles()
        {
            var list = new List<Footprint> { CraneRow(0), CraneRow(1), Exchanger(0), Exchanger(1), Counter, CounterShelf, Showcase(0), Showcase(1), Vending, AirHockey };
            for (int i = 0; i < RhythmCenterX.Length; i++) list.Add(Rhythm(i));
            for (int i = 0; i < Stools.Length; i++) list.Add(Stool(i));
            for (int i = 0; i < BasketStands.Length; i++) list.Add(BasketStand(i));
            for (int i = 0; i < Columns.Length; i++) list.Add(Column(i));
            return list.ToArray();
        }

        // ---- 出生點 ----

        /// <summary>start：店門內側 1.0 公尺，面向店內（+Z，背對門）。流程會在它正後方 1.0 公尺、高 1.2 公尺放「離開」的按壓目標。</summary>
        public static readonly Vector3 StartSpot = new Vector3(DoorCenterX, 0f, 1.00f);
        public const float StartYaw = 0f;
        public const float ExitBehindStart = 1.0f;
        public const float ExitHeight = 1.2f;
        public static readonly Vector3 ExitSize = new Vector3(1.4f, 2.4f, 0.4f);
        public static Vector3 ExitCenter => StartSpot - Quaternion.Euler(0f, StartYaw, 0f) * Vector3.forward * ExitBehindStart + Vector3.up * ExitHeight;
        /// <summary>heroine_start：start 的左手邊 0.80 公尺，面向同一邊。</summary>
        public static readonly Vector3 HeroineStartSpot = StartSpot + Vector3.left * 0.80f;
        public const float HeroineStartYaw = 0f;

        // ---- 活動點 ----

        /// <summary>一個活動點的位置（地點座標）：兩個人站的位置和面向、一起看的東西、拍照時建議的鏡頭位置。</summary>
        public readonly struct ActivityLayout
        {
            public readonly string Id;
            public readonly string Name;
            public readonly Vector3 Player;
            public readonly float PlayerYaw;
            public readonly Vector3 Heroine;
            public readonly float HeroineYaw;
            public readonly Vector3 LookTarget;
            public readonly Vector3 PhotoCamera;

            public ActivityLayout(string id, string name, Vector3 player, float playerYaw, Vector3 heroine, float heroineYaw, Vector3 lookTarget, Vector3 photoCamera)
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

        /// <summary>玩家站在操作面板正前方 0.36 公尺（手碰得到搖桿），她站在玩家左手邊 0.75 公尺（看得到洞和取出口那一側）。</summary>
        public const float CraneStandFromPanel = 0.36f;
        public const float CraneStandApart = 0.75f;

        public static ActivityLayout CraneActivity
        {
            get
            {
                CraneSlot s = ActivityCrane;
                Vector3 player = s.ToWorld(new Vector3(CranePanelCenterX, 0f, -CranePanelProtrusion - CraneStandFromPanel));
                Vector3 heroine = s.ToWorld(new Vector3(CranePanelCenterX - CraneStandApart, 0f, -CranePanelProtrusion - CraneStandFromPanel));
                Vector3 look = s.ToWorld(new Vector3(0f, 1.25f, CraneDepth / 2f));
                float yaw = Yaw(s.Inward);
                // 她轉一點點，看著玻璃櫃的中間
                float heroineYaw = Yaw(new Vector3(look.x - heroine.x, 0f, look.z - heroine.z));
                // 拍照：站在走道的另一邊，斜斜地拍她（背後是這台機台和隔壁那台）
                Vector3 camera = s.ToWorld(new Vector3(CranePanelCenterX - CraneStandApart - 0.55f, 1.45f, -CranePanelProtrusion - 1.95f));
                return new ActivityLayout(CraneActivityId, CraneActivityName, player, yaw, heroine, heroineYaw, look, camera);
            }
        }

        public static ActivityLayout RhythmActivity
        {
            get
            {
                Vector3 front = RhythmFront(ActivityRhythmIndex);
                float z = front.z - RhythmStandFromFront;
                // 玩家是左邊的 1P、她是右邊的 2P
                var player = new Vector3(front.x - RhythmPlayerOffsetX, 0f, z);
                var heroine = new Vector3(front.x + RhythmPlayerOffsetX, 0f, z);
                var look = new Vector3(front.x, RhythmScreenCenterY, front.z + RhythmScreenFromFront);
                // 拍照：她的右手邊、稍微前面一點（她轉過來時，螢幕的光從側面照在臉上），背後是一整排發光的機台
                var camera = new Vector3(front.x + 1.60f, 1.45f, z - 0.44f);
                return new ActivityLayout(RhythmActivityId, RhythmActivityName, player, 0f, heroine, 0f, look, camera);
            }
        }

        public static ActivityLayout PhotoActivity
        {
            get
            {
                BoothSlot b = ActivityBooth;
                // 入口在西邊（-X）：玩家站在靠入口那一側，她站在裡面
                float side = b.EntranceOnRight ? 1f : -1f;
                Vector3 player = b.ToWorld(new Vector3(side * PhotoStandHalfApart, 0f, PhotoStandFromBackdrop));
                Vector3 heroine = b.ToWorld(new Vector3(-side * PhotoStandHalfApart, 0f, PhotoStandFromBackdrop));
                Vector3 lens = PhotoLensWorld;
                return new ActivityLayout(PhotoActivityId, PhotoActivityName, player, 0f, heroine, 0f, lens, lens);
            }
        }

        /// <summary>拍貼機的鏡頭（活動點那一台）：鏡頭那一面往外 1 公分。</summary>
        public static Vector3 PhotoLensWorld => ActivityBooth.ToWorld(new Vector3(0f, PhotoLensHeight, PhotoShootDepth - 0.01f));

        public static ActivityLayout[] Activities => new[] { CraneActivity, RhythmActivity, PhotoActivity };

        static float Yaw(Vector3 direction)
        {
            return Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
        }

        // ---- 背景人物 ----

        /// <summary>
        /// 站著的人（PassengerSpot，15 個）：多半兩兩一組站在某一台前面一起看。都離 heroine_start 1.2 公尺以上、離 start 0.9 公尺以上、
        /// 離每個活動點的兩個人 1.0 公尺以上（不擋活動點）；走道照樣過得去。
        /// </summary>
        public static readonly (Vector3 position, float yaw, string what)[] StandingSpots =
        {
            (new Vector3(-0.95f, 0f, 3.75f), 270f, "西排第 1 台前面（兩人）"),
            (new Vector3(-0.95f, 0f, 4.35f), 270f, "西排第 1 台前面（兩人）"),
            (new Vector3(-0.95f, 0f, 7.85f), 270f, "西排第 4、5 台之間（兩人）"),
            (new Vector3(-0.95f, 0f, 8.45f), 270f, "西排第 5 台前面（兩人）"),
            (new Vector3(4.75f, 0f, 4.45f), 0f, "空氣曲棍球台南端"),
            (new Vector3(4.75f, 0f, 7.75f), 180f, "空氣曲棍球台北端"),
            (new Vector3(-3.30f, 0f, RhythmFrontZ - RhythmStandFromFront), 0f, "西邊那台音樂遊戲（兩人）"),
            (new Vector3(-2.60f, 0f, RhythmFrontZ - RhythmStandFromFront), 0f, "西邊那台音樂遊戲（兩人）"),
            (new Vector3(-2.25f, 0f, 12.25f), 0f, "在後面看別人玩"),
            (new Vector3(2.40f, 0f, 14.00f), 0f, "看拍貼機外面的圖案（兩人）"),
            (new Vector3(3.10f, 0f, 14.00f), 0f, "看拍貼機外面的圖案（兩人）"),
            (new Vector3(-4.85f, 0f, 5.90f), 270f, "櫃檯前面"),
            (new Vector3(-1.925f, 0f, 2.70f), 0f, "兌幣機前面"),
            (new Vector3(-5.50f, 0f, 1.55f), 180f, "看展示櫃"),
            (new Vector3(3.60f, 0f, 1.55f), 180f, "看展示櫃"),
        };

        // ---- 燈 ----

        /// <summary>即時燈的上限（交辦）：總數 12 盞、會投影子的 2 盞。</summary>
        public const int MaxRealtimeLights = 12;
        public const int MaxShadowLights = 2;

        // ---- 可走範圍 ----

        public const float WallMargin = 0.20f;
        /// <summary>玩家中心和店門那一面牆保持的距離：「離開」的按壓目標從門面往店內伸出 0.2 公尺，鏡頭不能進到它裡面。</summary>
        public const float DoorWallMargin = 0.35f;
        /// <summary>主要的範圍：整個店面（到後場的隔牆前面）。</summary>
        public static Rect MainArea => Rect.MinMaxRect(-HalfWidth + WallMargin, DoorWallMargin, HalfWidth - WallMargin, BackWallZ - FurnitureClearance);
        /// <summary>兩台拍貼機中間的小走道。</summary>
        public static Rect AlleyArea => Rect.MinMaxRect(AlleyXMin + FurnitureClearance, BackWallZ - 0.30f, AlleyXMax - FurnitureClearance, Depth - 0.30f);
        /// <summary>活動點那台拍貼機的入口（布簾綁起來的那一段）。</summary>
        public static Rect BoothDoorArea
        {
            get
            {
                BoothSlot b = ActivityBooth;
                float x = b.EntranceSideX;
                return Rect.MinMaxRect(x - 0.30f, b.Origin.z + PhotoEntranceFrom + FurnitureClearance, x + 0.35f, b.Origin.z + PhotoEntranceTo - FurnitureClearance);
            }
        }
        /// <summary>活動點那台拍貼機裡面（拍照的空間）。</summary>
        public static Rect BoothInsideArea
        {
            get
            {
                BoothSlot b = ActivityBooth;
                return Rect.MinMaxRect(b.XMin + PhotoSideWall + FurnitureClearance, b.Origin.z + FurnitureClearance,
                    b.XMax - PhotoSideWall - FurnitureClearance, b.CameraFaceZ - FurnitureClearance);
            }
        }

        public static RectWalkableArea CreateWalkable()
        {
            Rect main = MainArea, alley = AlleyArea, door = BoothDoorArea, inside = BoothInsideArea;
            var area = new RectWalkableArea()
                .AddArea(main.xMin, main.xMax, main.yMin, main.yMax)
                .AddArea(alley.xMin, alley.xMax, alley.yMin, alley.yMax)
                .AddArea(door.xMin, door.xMax, door.yMin, door.yMax)
                .AddArea(inside.xMin, inside.xMax, inside.yMin, inside.yMax);
            foreach (Footprint f in Obstacles)
            {
                Rect b = f.Blocked;
                area.Block(b.xMin, b.xMax, b.yMin, b.yMax);
            }
            return area;
        }

        /// <summary>室內的範圍（牆的內面；高度到天花板）。窗外的街景不算在裡面。</summary>
        public static Bounds InteriorBounds => new Bounds(new Vector3(0f, CeilingHeight / 2f, Depth / 2f), new Vector3(Width, CeilingHeight, Depth));

        /// <summary>從 start 走到每個活動點的轉角（測試沿著走一遍；路程都遠小於 60 公尺）。</summary>
        public static Vector3[] PathToCrane => new[] { StartSpot, new Vector3(0.30f, 0f, 3.20f), CraneActivity.Player };
        public static Vector3[] PathToRhythm => new[] { StartSpot, new Vector3(0.00f, 0f, 9.50f), new Vector3(-0.40f, 0f, 11.80f), RhythmActivity.Player };
        public static Vector3[] PathToPhoto => new[]
        {
            StartSpot, new Vector3(0.00f, 0f, 9.50f), new Vector3(3.20f, 0f, 11.60f), new Vector3(4.35f, 0f, 13.90f),
            new Vector3(4.35f, 0f, 15.65f), new Vector3(5.15f, 0f, 15.65f), PhotoActivity.Player,
        };
    }
}
