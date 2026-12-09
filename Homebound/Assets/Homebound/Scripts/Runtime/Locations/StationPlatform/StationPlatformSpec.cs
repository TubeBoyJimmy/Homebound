using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 月台（地點 station_platform）的尺寸與配置：郊外車站的島式月台，兩側各一條軌道，晚上。
    /// 參考日本通勤路線的島式月台；只取尺寸，不使用真實業者的名稱、標誌或配色。
    /// 每個數字都註明來源，「推估」代表沒有找到可靠來源，是依常見做法和遊戲需要取的值。
    /// <para>
    /// 座標：月台中心線在 x = 0，月台面 y = 0；X 是月台寬方向（-X 側是 1 號線、+X 側是 2 號線），Z 是月台長方向。
    /// 樓梯在月台中央往 +Z 爬升到跨在軌道上方的車站大廳；玩家從樓梯下來，所以 <c>start</c> 在樓梯口、面向 -Z。
    /// </para>
    /// <para>
    /// 長度：月台建 120 公尺（6 節 20 公尺車廂），中間 80 公尺可以走（4 節車廂的門位），
    /// 兩端各 20 公尺用圍欄封閉（像減車後不再使用的月台區段），月台和軌道在圍欄外繼續延伸、融進夜霧。
    /// </para>
    /// </summary>
    public static class StationPlatformSpec
    {
        // ---- 列車（和車廂 TrainCarSpec 一致） ----

        /// <summary>車體外寬 2.95 公尺（E235，Wikipedia；TrainCarSpec 用同一個值推出車內寬）。</summary>
        public const float CarBodyWidth = 2.95f;
        /// <summary>相鄰兩節車廂中心的距離：20 公尺（20 公尺級車輛的連結面間距離，推估；車內長 19.5 公尺見 TrainCarSpec）。</summary>
        public const float CarPitch = 20f;
        /// <summary>可以走的區段停得下幾節車廂（推估：郊外支線常見 4 節）。</summary>
        public const int OpenCarCount = 4;

        // ---- 軌道 ----

        /// <summary>軌距 1067 公釐（日本 JR 在來線除了少數區段之外都是 1067 公釐的窄軌，新幹線才是 1435 公釐；trafficnews.jp 的說明）。</summary>
        public const float TrackGauge = 1.067f;
        /// <summary>
        /// 車體和月台邊緣之間的間隙 7.5 公分（推估）：國土交通省以「段差 3 cm、隙間 7 cm」作為輪椅可以自己上下車的目標
        /// （國土交通省關東運輸局「月台與車門段差、間隙檢討會」的資料），直線月台取 7.5 公分。
        /// </summary>
        public const float PlatformGap = 0.075f;
        /// <summary>月台邊緣到軌道中心線的距離 = 車體半寬 1.475 ＋ 間隙 0.075 = 1.55 公尺（推估，由上面兩個數字推出）。</summary>
        public const float EdgeToTrackCenter = CarBodyWidth / 2f + PlatformGap;
        /// <summary>軌面（鋼軌頂面）比月台面低 1.10 公尺（推估：電車專用月台常見 1,100 公釐；車廂地板比軌面高 1.15，見 WindowScenery.GroundY）。</summary>
        public const float RailTopBelowPlatform = 1.10f;
        public const float RailTopY = -RailTopBelowPlatform;
        /// <summary>50kgN 鋼軌：高 153 公釐、軌頭寬 65 公釐、軌底寬 127 公釐（常見的標稱值，未查證；50kgN 鋼軌依 JIS E 1101 製造，但沒查到尺寸表的原文）。</summary>
        public const float RailHeight = 0.153f;
        public const float RailHeadWidth = 0.065f;
        public const float RailBaseWidth = 0.127f;
        /// <summary>兩條鋼軌中心離軌道中心線的距離：軌距（軌頭內側之間）的一半再加半個軌頭。</summary>
        public const float RailCenterOffset = TrackGauge / 2f + RailHeadWidth / 2f;
        /// <summary>PC 枕木：長 2.0 公尺、寬 0.24 公尺、高 0.17 公尺、間距 0.6 公尺（推估：窄軌常見值）。</summary>
        public const float SleeperLength = 2.0f;
        public const float SleeperWidth = 0.24f;
        public const float SleeperHeight = 0.17f;
        public const float SleeperSpacing = 0.6f;
        /// <summary>枕木頂面：軌底下方再墊 1 公分的軌墊。</summary>
        public const float SleeperTopY = RailTopY - RailHeight - 0.01f;
        /// <summary>道碴肩寬（枕木兩端外側的道碴）0.4 公尺、道碴面和枕木頂面同高（推估）。</summary>
        public const float BallastShoulder = 0.40f;
        /// <summary>路盤面（道碴底）：枕木下的道碴約 25 公分厚（推估）。</summary>
        public const float FormationY = -1.70f;
        /// <summary>軌道一直延伸到 ±600 公尺（霧在約 520 公尺處完全遮住）；±100 公尺內逐根做出枕木，外面用貼圖。</summary>
        public const float TrackHalfLength = 600f;
        public const float SleeperModelHalfLength = 100f;

        // ---- 電車線 ----

        /// <summary>接觸線（集電弓摩擦的那條）在軌面上 5.0 公尺（推估：日本在來線的標準高度）。</summary>
        public const float ContactWireY = RailTopY + 5.0f;
        /// <summary>吊架線在接觸線上方 0.96 公尺（推估：簡單懸垂式的系統高度）。</summary>
        public const float MessengerWireY = ContactWireY + 0.96f;
        /// <summary>電車線柱離軌道中心 2.65 公尺（推估：在建築限界外，站在軌道和圍牆之間）。</summary>
        public const float MastOffsetFromTrack = 2.65f;
        /// <summary>門型架的橫樑：下緣 5.6 公尺、桁架深 0.5 公尺（推估：在吊架線上方，月台雨棚之上）。</summary>
        public const float PortalBeamBottomY = 5.6f;
        public const float PortalBeamDepth = 0.5f;

        // ---- 月台 ----

        /// <summary>月台寬 10 公尺（推估：郊外島式月台常見 8–12 公尺；中央的樓梯井（樓梯＋兩台電扶梯）兩側，通道各留 2.1 公尺）。</summary>
        public const float PlatformWidth = 10f;
        public const float PlatformHalfWidth = PlatformWidth / 2f;
        /// <summary>兩條軌道中心線的 |x|。</summary>
        public const float TrackCenterX = PlatformHalfWidth + EdgeToTrackCenter;
        /// <summary>月台建出來的範圍：±60 公尺（6 節車廂長）。</summary>
        public const float BuiltHalfLength = 60f;
        /// <summary>可以走的區段：±40 公尺（4 節車廂）。</summary>
        public const float OpenHalfLength = OpenCarCount * CarPitch / 2f;
        /// <summary>封閉區段的圍欄：可走範圍的盡頭再往外 0.5 公尺。</summary>
        public const float ClosedFenceZ = OpenHalfLength + 0.5f;
        /// <summary>月台邊緣的混凝土版厚 0.25 公尺，下方往內縮 0.6 公尺當退避空間（推估：日本月台常見的「ホーム下退避スペース」）。</summary>
        public const float EdgeSlabThickness = 0.25f;
        public const float UnderEdgeRecess = 0.60f;

        /// <summary>月台邊緣的白線：離邊緣 5–17 公分（推估）。</summary>
        public const float WhiteLineFromEdge = 0.05f;
        public const float WhiteLineWidth = 0.12f;
        /// <summary>
        /// 黃色警示磚（附內方線的點狀磚）：寬 30 公分一列，從離邊緣 80 公分的地方開始鋪
        /// （國土交通省：沒有月台門的月台，內方線付き 30 cm 點狀磚一列、離月台邊緣 80–100 cm）。
        /// </summary>
        public const float TactileFromEdge = 0.80f;
        public const float TactileWidth = 0.30f;
        /// <summary>內方線：點狀磚靠月台內側的一條凸線（JIS T 9251），寬 4 公分（推估），在磚的內側邊緣往外 2 公分。</summary>
        public const float InnerLineWidth = 0.04f;
        public const float InnerLineInset = 0.02f;
        /// <summary>
        /// 玩家可以走的範圍離月台邊緣至少 0.6 公尺：身體半徑約 0.25 公尺，再留 0.35 公尺。
        /// 站在警示磚上沒問題（要能走到車門前上下車），但頭永遠不會超出月台邊緣。
        /// </summary>
        public const float EdgeMargin = 0.60f;
        public const float WalkableHalfWidth = PlatformHalfWidth - EdgeMargin;

        // ---- 乘車位置 ----

        /// <summary>排隊線：門中心兩側各 0.55 公尺一列（「整列乘車」的兩列，中間留給下車的人）。</summary>
        public const float QueueLineOffset = 0.55f;
        /// <summary>排隊線從警示磚內側開始，長 1.6 公尺（推估）。</summary>
        public const float QueueLineLength = 1.6f;
        /// <summary>排第一個的人站的位置離月台邊緣 1.35 公尺（警示磚內側再往內 25 公分）。</summary>
        public const float QueueHeadFromEdge = TactileFromEdge + TactileWidth + 0.25f;
        /// <summary>排隊線（寬 5 公分）的起點：警示磚內側再往內 5 公分。</summary>
        public const float QueueLineStartFromEdge = TactileFromEdge + TactileWidth + 0.05f;

        /// <summary>樓梯口前面這麼遠以內也不畫長的排隊線：下行電扶梯、樓梯下來的人從這裡走出來（推估）。</summary>
        public const float QueueClearInFrontOfShaft = 1.0f;

        /// <summary>這一條排隊線（中心 z、寬 5 公分）是不是在樓梯井旁邊，或在樓梯口前 <see cref="QueueClearInFrontOfShaft"/> 以內。</summary>
        public static bool QueueLineNearShaft(float lineZ) => lineZ + 0.025f > StairFootZ - QueueClearInFrontOfShaft && lineZ - 0.025f < ShaftEndZ;

        /// <summary>
        /// z 那一條排隊線靠月台內側那一端的 |x|：一般是起點往內 <see cref="QueueLineLength"/>；
        /// 樓梯井旁邊和樓梯口前面的（2026-12-06 樓梯井加寬之後，原本的長度會畫進牆裡、擋在電扶梯的出口前）停在樓梯井外牆的延長線外 10 公分。
        /// </summary>
        public static float QueueLineInnerX(float lineZ)
        {
            float inner = PlatformHalfWidth - QueueLineStartFromEdge - QueueLineLength;
            return QueueLineNearShaft(lineZ) ? Mathf.Max(inner, ShaftHalfWidth + 0.1f) : inner;
        }

        /// <summary>第 k 節車廂（0 起算，從 -Z 端數）中心的 z：可走區段停 <see cref="OpenCarCount"/> 節，置中。</summary>
        public static float CarCenterZ(int car) => (car - (OpenCarCount - 1) / 2f) * CarPitch;

        /// <summary>第 k 節車廂第 d 道門（0–3，和 TrainCarSpec.DoorCenters 同順序）的中心 z。</summary>
        public static float DoorZ(int car, int door) => CarCenterZ(car) + TrainCarSpec.DoorCenters[door];

        /// <summary>可走區段裡所有的門位（由 -Z 到 +Z），兩側相同：地上的乘車位置標記就畫在這些位置。</summary>
        public static List<float> BoardingDoorZs()
        {
            var zs = new List<float>();
            for (int car = 0; car < OpenCarCount; car++)
                for (int door = 0; door < TrainCarSpec.DoorsPerSide; door++)
                    zs.Add(DoorZ(car, door));
            zs.Sort();
            return zs;
        }

        // ---- 雨棚 ----

        /// <summary>雨棚蓋住中間 ±38 公尺（推估：郊外車站的雨棚通常只蓋月台中段）。</summary>
        public const float CanopyHalfLength = 38f;
        /// <summary>雨棚寬到月台邊緣內 5 公分（雨棚低於車頂，不能伸進建築限界）。</summary>
        public const float CanopyHalfWidth = PlatformHalfWidth - 0.05f;
        /// <summary>門型框架（柱＋橫樑）每 8 公尺一組（推估）。</summary>
        public const float FramePitch = 8f;
        public const int FrameCount = 10;
        /// <summary>H 型鋼柱 250 × 250（推估），兩排（位置見 <see cref="ColumnX"/>）。</summary>
        public const float ColumnSize = 0.25f;
        public const float ColumnFlangeThickness = 0.014f;
        public const float ColumnWebThickness = 0.009f;
        /// <summary>橫樑下緣 3.35 公尺（推估：雨棚淨高）、樑深 0.4 公尺。</summary>
        public const float BeamBottomY = 3.35f;
        public const float BeamDepth = 0.40f;
        /// <summary>樑上的桁條（沿 Z）深 0.12 公尺；屋面板的下緣就在桁條上面。</summary>
        public const float PurlinDepth = 0.12f;
        public const float DeckUnderY = BeamBottomY + BeamDepth + PurlinDepth;
        public const float DeckThickness = 0.06f;
        public const float DeckTopY = DeckUnderY + DeckThickness;
        /// <summary>雨棚邊緣的封簷板。</summary>
        public const float FasciaBottomY = 3.45f;
        public const float FasciaTopY = 4.02f;
        /// <summary>燈具排：兩側在乘車區上方（|x| = 3.55），中央一排（樓梯那一段沒有）。</summary>
        public const float FixtureLineX = 3.55f;
        public const float FixtureLength = 1.25f;
        public const float FixturePitch = 1.6f;
        /// <summary>懸吊式標誌、發車資訊板、時鐘的下緣 2.4 公尺（推估：比一般人的頭高出很多）。</summary>
        public const float HangingBottomY = 2.40f;

        /// <summary>第 i 組框架的 z（-36、-28、…、36）。</summary>
        public static float FrameZ(int i) => (i - (FrameCount - 1) / 2f) * FramePitch;

        /// <summary>
        /// 柱子的 |x| = 2.425 公尺（柱子離月台邊緣 2.45 公尺；國交省的解釋基準要 1 公尺以上，見 <see cref="MinColumnToEdge"/>）。
        /// 原本是一台電扶梯時樓梯井外牆的延長線；2026-12-06 加了第二台電扶梯、樓梯井加寬之後，柱子留在原來的線上（推估：
        /// 雨棚的柱子不必跟著樓梯井走），所以樓梯井旁邊那兩組框架沒有柱子，橫樑直接架在樓梯井的牆上（見 <see cref="FrameHasColumns"/>）。
        /// </summary>
        public const float ColumnX = 2.425f;
        /// <summary>柱子在可走範圍裡擋掉的圓：H 型鋼截面的半對角線再加 0.25 公尺（玩家身體）。</summary>
        public static float ColumnBlockRadius => ColumnSize / 2f * Mathf.Sqrt(2f) + WallMargin;

        /// <summary>這一組框架在不在樓梯井旁邊（橫樑在樓梯井的兩側斷開，樓梯井上方沒有燈具、喇叭）。</summary>
        public static bool FrameInShaft(float z) => z > StairFootZ - 0.3f && z < ShaftEndZ + 0.3f;

        /// <summary>第 i 組框架有沒有柱子：柱子的位置會落在樓梯井裡的那幾組（樓梯井旁邊、而且樓梯井比柱子那條線寬）沒有，橫樑架在樓梯井的牆上。</summary>
        public static bool FrameHasColumns(int i) => !(FrameInShaft(FrameZ(i)) && ColumnX - ColumnSize / 2f < ShaftHalfWidth);

        /// <summary>所有柱子的中心（y = 0），由 -Z 到 +Z、每組先 -X 再 +X。雨棚、可走範圍和測試都用這一份。</summary>
        public static List<Vector3> ColumnPositions()
        {
            var columns = new List<Vector3>();
            for (int i = 0; i < FrameCount; i++)
            {
                if (!FrameHasColumns(i)) continue;
                columns.Add(new Vector3(-ColumnX, 0f, FrameZ(i)));
                columns.Add(new Vector3(ColumnX, 0f, FrameZ(i)));
            }
            return columns;
        }

        // ---- 樓梯、手扶梯、車站大廳 ----

        /// <summary>樓梯第一階（樓梯口）的 z；樓梯往 +Z 爬升。</summary>
        public const float StairFootZ = -8f;
        /// <summary>踏步：級高 16 公分、級深 30 公分（推估：車站樓梯常見值；2 × 級高 ＋ 級深 = 0.62，在舒適範圍 0.60–0.65 內）。</summary>
        public const float StairRiser = 0.16f;
        public const float StairTread = 0.30f;
        /// <summary>兩段、每段 20 級（3.2 公尺），中間一個 1.8 公尺深的平台（推估：每 3 公尺左右設平台）。</summary>
        public const int RisersPerFlight = 20;
        public const int FlightCount = 2;
        public const float LandingDepth = 1.8f;
        /// <summary>大廳地板比月台高 6.4 公尺（= 40 級；軌面上 7.5 公尺，在電車線上方）。</summary>
        public const float ConcourseFloorY = FlightCount * RisersPerFlight * StairRiser;
        /// <summary>一段樓梯的水平長度：20 級只有 19 個踏面（最後一級踏上平台）。</summary>
        public const float FlightRun = (RisersPerFlight - 1) * StairTread;
        public const float StairRun = FlightCount * FlightRun + (FlightCount - 1) * LandingDepth;

        /// <summary>
        /// 樓梯井（2026-12-06 起：樓梯夾在兩台電扶梯中間）：-X 起依序是 外牆 0.15、上行電扶梯 1.7、隔牆 0.15、樓梯 1.8、隔牆 0.15、下行電扶梯 1.7、外牆 0.15（2026-12-06 照「靠左」對調過），
        /// 外寬 5.8 公尺，兩側到月台邊緣各 2.1 公尺（下限見 <see cref="MinShaftToEdge"/>、<see cref="DesignShaftToEdge"/>）。
        /// 電扶梯 1.7 公尺（S1000 型，推估）。樓梯從原本的 2.45 公尺縮成 1.8 公尺，換出第二台電扶梯的位置：
        /// 國交省「バリアフリー整備ガイドライン 旅客施設編」（令和 7 年 9 月）對樓梯的寬度：有效寬度 120 cm 以上是標準的做法，150 cm 以上比較理想；
        /// 1.8 公尺也剛好放得下通勤流程在樓梯口放的「出站」（寬 1.8 公尺）。
        /// </summary>
        public const float StairWidth = 1.80f;
        public const float DividerWidth = 0.15f;
        public const float EscalatorWidth = 1.70f;
        public const float ShaftWallThickness = 0.15f;
        public const int EscalatorCount = 2;
        public const float ShaftInnerHalfWidth = StairWidth / 2f + DividerWidth + EscalatorWidth;
        public const float ShaftHalfWidth = ShaftInnerHalfWidth + ShaftWallThickness;
        /// <summary>樓梯在樓梯井的正中間（月台的中心線上）。</summary>
        public const float StairCenterX = 0f;
        /// <summary>樓梯兩側的隔牆（中心）的 |x|。</summary>
        public const float DividerX = StairWidth / 2f + DividerWidth / 2f;
        /// <summary>
        /// 下行在 +X 側、上行在 -X 側：你 2026-12-06 決定照「靠左走」——從大廳下來的人走在他的左手邊 = +X 側。
        /// （哪一側上、哪一側下沒有規定，看大廳那一端的動線；幫手原本放的是上行 +X、下行 -X。）
        /// 外牆、隔牆、緊急停止按鈕（靠樓梯那一側）、地上的進入標示都照每一台自己的位置和方向算，對調這兩個值就會跟著換。
        /// </summary>
        public const float DownEscalatorCenterX = ShaftInnerHalfWidth - EscalatorWidth / 2f;
        public const float UpEscalatorCenterX = -DownEscalatorCenterX;

        /// <summary>
        /// 樓梯井外牆到月台邊緣的下限 1.5 公尺（國交省的解釋基準：照它做就視為符合技術基準省令）：國土交通省「鉄道に関する技術上の基準を定める省令等の解釈基準」Ⅳ-2（第 36 條，月台）的 (3)②：
        /// 月台上的こ線橋口、地下道口、待合所等和月台邊緣的距離 1.5 m 以上（沒有月台門時）。同一條的 (2)①：島式月台的寬度中央部 3 m 以上。
        /// </summary>
        public const float MinShaftToEdge = 1.5f;
        /// <summary>遊戲自己訂的下限 2.0 公尺（推估：解釋基準的 1.5 公尺再留 0.5 公尺。警示磚的內緣離邊緣 1.1 公尺，牆和警示磚之間至少還有 0.9 公尺可以走）。</summary>
        public const float DesignShaftToEdge = 2.0f;
        /// <summary>同一份解釋基準的 (3)①：月台上的柱類和月台邊緣的距離 1.0 m 以上。</summary>
        public const float MinColumnToEdge = 1.0f;
        /// <summary>樓梯井外牆到月台邊緣的距離（通道寬）。</summary>
        public const float ShaftSidePassage = PlatformHalfWidth - ShaftHalfWidth;

        /// <summary>樓梯井裡的一台電扶梯：中心 x 和運轉方向。外側（離中心線遠的那一側）是樓梯井的外牆，內側是樓梯旁的隔牆。</summary>
        public readonly struct EscalatorLane
        {
            public readonly float CenterX;
            public readonly StationEscalator.Travel Direction;

            public EscalatorLane(float centerX, StationEscalator.Travel direction)
            {
                CenterX = centerX;
                Direction = direction;
            }

            /// <summary>外牆在哪一側（+1 = +X）。</summary>
            public int OuterSide => CenterX >= 0f ? 1 : -1;

            /// <summary>side（±1）那一側的牆面 x：外側是樓梯井外牆的內面，內側是隔牆靠電扶梯的那一面。</summary>
            public float WallFaceX(int side) => side == OuterSide ? OuterSide * ShaftInnerHalfWidth : CenterX - OuterSide * EscalatorWidth / 2f;

            public string Name => Direction == StationEscalator.Travel.Up ? "EscalatorUp" : "EscalatorDown";
        }

        /// <summary>兩台電扶梯：上行（-X）、下行（+X）。</summary>
        public static readonly EscalatorLane[] Escalators =
        {
            new EscalatorLane(UpEscalatorCenterX, StationEscalator.Travel.Up),
            new EscalatorLane(DownEscalatorCenterX, StationEscalator.Travel.Down),
        };

        /// <summary>樓梯井在月台上的長度（從樓梯口到後牆）：要放得下手扶梯上下兩端的平段。</summary>
        public const float ShaftLength = 15.5f;
        public const float ShaftEndZ = StairFootZ + ShaftLength;
        /// <summary>手扶梯傾斜 30 度（日本的一般規格），下端的踏板與水平段 2.0 公尺、上端 2.0 公尺（推估）。</summary>
        public const float EscalatorAngle = 30f;
        public const float EscalatorLowerFlat = 2.0f;
        public const float EscalatorUpperFlat = 2.0f;
        /// <summary>手扶梯傾斜段的水平長度。</summary>
        public static float EscalatorRun => ConcourseFloorY / Mathf.Tan(EscalatorAngle * Mathf.Deg2Rad);

        // ---- 手扶梯會動的部分（StationEscalator、PlatformEscalator） ----

        /// <summary>
        /// 速度：每秒 0.5 公尺 = 每分鐘 30 公尺。來源：東京都的電扶梯安全協議會資料
        /// （https://www.shouhiseikatu.metro.tokyo.lg.jp/anzen/kyougikai/r7/documents/r7kyogikai-1_handout-01-2.pdf），
        /// 定格速度以 30 m/分 為主流；同一份資料也列出黃色注意標識、黃色梳齒板等安全措施。只看過搜尋摘要，沒有讀原文。
        /// 踏板和扶手帶同速。
        /// </summary>
        public const float EscalatorSpeed = 0.5f;
        /// <summary>踏板寬 1.0 公尺（S1000 型）、深 0.40 公尺，沿路線的節距也是 0.40 公尺：水平段上一階接一階，沒有縫（推估：常見的 400 mm 級踏板）。</summary>
        public const float EscalatorStepWidth = 1.0f;
        public const float EscalatorStepDepth = 0.40f;
        public const float EscalatorStepPitch = 0.40f;
        /// <summary>踏板兩側和裙板之間的縫：每邊 2 公釐（推估）。</summary>
        public const float EscalatorStepSideGap = 0.002f;
        /// <summary>
        /// 豎板高 0.21 公尺：斜段上相鄰兩階的高低差是 節距 × sin 30° = 0.20 公尺，多 1 公分伸到下一階的踏面底下（不會露出縫）。
        /// 斜段上相鄰兩階的水平距離是 0.346 公尺，比踏面深度短：每階踏面後緣約 5 公分藏在上一階的豎板後面。
        /// </summary>
        public const float EscalatorRiserHeight = 0.21f;
        /// <summary>水平段的踏面比地面高 1.2 公分：月台地板是一整塊（沒有挖電扶梯的坑），踏板放在上面才不會和地板重疊閃爍。</summary>
        public const float EscalatorTreadLift = 0.012f;
        /// <summary>乘降板厚 1.8 公分（蓋在踏板上面）；梳齒板沿前進方向長 9 公分，從乘降板斜下到踏面（推估）。</summary>
        public const float EscalatorPlateThickness = 0.018f;
        public const float EscalatorCombLength = 0.09f;
        /// <summary>
        /// 梳齒板的齒尖（踏板從這裡鑽出來、鑽進去）：下端在樓梯口往內 0.75 公尺，上端在後牆前 0.55 公尺（推估）。
        /// 兩端的乘降板都比一階踏板深，繞回去的那一段整個藏在板子底下。
        /// </summary>
        public const float EscalatorLowerCombZ = StairFootZ + 0.75f;
        public const float EscalatorUpperCombZ = ShaftEndZ - 0.15f - 0.55f;
        /// <summary>
        /// 水平段和斜段之間的過渡圓弧：下端半徑 1.2 公尺、上端 1.8 公尺（推估：歐洲規範 EN 115 對 0.5 m/s 的電扶梯要求至少 1 公尺，未查原文）。
        /// 踏板在圓弧上慢慢從平的變成階梯。
        /// </summary>
        public const float EscalatorLowerTransitionRadius = 1.2f;
        public const float EscalatorUpperTransitionRadius = 1.8f;
        /// <summary>扶手帶中心線比踏板前緣線高 0.98 公尺（推估：常見 0.9–1.1 公尺）；兩端繞成半徑 0.42 公尺的半圓，回到欄板底部。</summary>
        public const float EscalatorHandrailHeight = 0.98f;
        public const float EscalatorNewelRadius = 0.42f;
        /// <summary>扶手兩端半圓的圓心：下端在樓梯口往內 0.45 公尺（比梳齒板多伸出 0.72 公尺），上端在後牆前 0.45 公尺（推估）。</summary>
        public const float EscalatorLowerNewelZ = StairFootZ + 0.45f;
        public const float EscalatorUpperNewelZ = ShaftEndZ - 0.15f - 0.45f;
        /// <summary>扶手帶貼圖沿帶子方向一格 2 公尺（淡淡的磨痕，看得出在動）。</summary>
        public const float EscalatorHandrailTextureLength = 2.0f;

        /// <summary>
        /// 踏板前緣走的路線：水平段的高度是地面再高 <see cref="EscalatorTreadLift"/>，轉折點和傾斜段沿用上面的手扶梯尺寸。
        /// s = 0 時那一階剛好整個藏在下端的乘降板底下（前緣在梳齒板齒尖往回一階深）。
        /// </summary>
        public static EscalatorPath CreateEscalatorPath()
        {
            return new EscalatorPath(EscalatorLowerCombZ - EscalatorStepDepth, EscalatorTreadLift, ConcourseFloorY + EscalatorTreadLift,
                StairFootZ + EscalatorLowerFlat, EscalatorAngle, EscalatorLowerTransitionRadius, EscalatorUpperTransitionRadius);
        }

        /// <summary>前緣走到這裡（上端梳齒板的齒尖）之後，整階都在上端的乘降板底下，可以藏起來。</summary>
        public static float EscalatorHiddenFrom(EscalatorPath path) => path.DistanceAt(EscalatorUpperCombZ);

        /// <summary>踏板數：繞一圈的長度（踏板數 × 節距）至少要到上端梳齒板，多出來的不到一階藏在上端的乘降板底下。</summary>
        public static int EscalatorStepCount(EscalatorPath path) => Mathf.CeilToInt(EscalatorHiddenFrom(path) / EscalatorStepPitch - 1e-4f);
        /// <summary>樓梯口的淨高 2.5 公尺；樓梯井的天花板（斜的）從這裡平行往上到大廳地板上方 2.5 公尺。</summary>
        public const float SoffitAtFoot = 2.5f;
        public const float SoffitSlope = ConcourseFloorY / StairRun;
        /// <summary>樓梯井天花板在 z 的高度。</summary>
        public static float SoffitY(float z) => SoffitAtFoot + (z - StairFootZ) * SoffitSlope;
        /// <summary>樓梯（踏面）在 z 的高度：樓梯口之前是 0，平台和大廳是平的。</summary>
        public static float StairSurfaceY(float z)
        {
            float d = z - StairFootZ;
            if (d < 0f) return 0f;
            float y = 0f;
            for (int flight = 0; flight < FlightCount; flight++)
            {
                if (d < FlightRun) return y + (Mathf.Floor(d / StairTread) + 1f) * StairRiser;
                y += RisersPerFlight * StairRiser;
                d -= FlightRun;
                if (flight == FlightCount - 1) return y;
                if (d < LandingDepth) return y;
                d -= LandingDepth;
            }
            return y;
        }

        /// <summary>
        /// 車站大廳（跨在兩條軌道上方的箱子）：從樓梯井的後牆（z = 7.5）往 +Z 16 公尺，|x| ≤ 16，樓板厚 0.5、室內高 4 公尺。
        /// 樓梯井在雨棚上方的那一段是獨立的斜屋頂箱子，頂端接到大廳的正面（樓梯頂端的亮光就是大廳的入口）。
        /// </summary>
        public const float ConcourseFrontZ = ShaftEndZ;
        public const float ConcourseDepth = 16f;
        public const float ConcourseHalfWidth = 16f;
        public const float ConcourseSlabThickness = 0.5f;
        public const float ConcourseHeight = 4.0f;
        public const float ConcourseBottomY = ConcourseFloorY - ConcourseSlabThickness;
        /// <summary>撐住大廳的柱子：站在軌道和圍牆之間（和電車線柱同一條線，|x| = 9.3），沿 Z 每 6 公尺一根。</summary>
        public const float ConcourseSupportX = TrackCenterX + MastOffsetFromTrack + 0.1f;
        public static readonly float[] ConcourseSupportZs = { ConcourseFrontZ + 2f, ConcourseFrontZ + 8f, ConcourseFrontZ + 14f };
        /// <summary>樓梯井的斜屋頂在這個 z 開始高出雨棚的屋面（之前被雨棚蓋住）。</summary>
        public const float ShaftRoofEmergesZ = StairFootZ + (DeckTopY - 0.3f - SoffitAtFoot) / SoffitSlope;

        // ---- 家具（在兩排柱子之間的中央帶，背靠月台中心線，面向軌道） ----

        /// <summary>
        /// 座面高度沿用車廂的 0.46 公尺（TrainCarSpec.SeatSurfaceHeight）：女主角坐下時髖關節在 0.57 公尺，
        /// 一般長椅的 0.42 公尺會讓她看起來懸空。
        /// </summary>
        public const float SeatSurfaceHeight = TrainCarSpec.SeatSurfaceHeight;
        /// <summary>塑膠座殼：寬 0.46、深 0.42、每個座位間距 0.5 公尺、一張長椅 4 個座位（推估）。</summary>
        public const float SeatShellWidth = 0.46f;
        public const float SeatDepth = 0.42f;
        public const float SeatPitch = 0.50f;
        public const int SeatsPerBench = 4;
        public const float SeatCushionThickness = 0.04f;
        public const float BackrestThickness = 0.08f;
        public const float BackrestTop = 0.86f;
        /// <summary>長椅、自動販賣機、垃圾桶的背面離中心線 6 公分（兩張背對背的長椅中間留一點縫）。</summary>
        public const float FurnitureBackX = 0.06f;
        public const float SeatCenterX = FurnitureBackX + BackrestThickness + SeatDepth / 2f;
        public const float BenchFrontX = FurnitureBackX + BackrestThickness + SeatDepth;
        /// <summary>坐姿的臀部位置比座墊中心往背靠方向移多少（和車廂一樣：髖關節離背靠 0.13 公尺）。</summary>
        public const float SeatHipsBackOffset = SeatDepth / 2f - TrainCarSpec.HipsFromBackrest;
        /// <summary>從長椅站起來時往前離開的距離：要落在可走範圍內（長椅前緣 ＋ 家具周圍留的距離之外）。</summary>
        public const float SeatStandOffset = 0.55f;
        /// <summary>玩家中心和家具、柱子、牆保持的距離。</summary>
        public const float FurnitureMargin = 0.20f;
        public const float WallMargin = 0.25f;

        /// <summary>三張長椅：z = -16 背對背兩張（面向 1 號線和 2 號線），z = 22 一張（面向 1 號線）。</summary>
        public static readonly BenchLayout[] Benches =
        {
            new BenchLayout(-16f, -1),
            new BenchLayout(-16f, 1),
            new BenchLayout(22f, -1),
        };

        /// <summary>自動販賣機：寬 1.0、深 0.7、高 1.83 公尺（推估：一般飲料自動販賣機），面向 2 號線。</summary>
        public static readonly FixtureLayout VendingMachine = new FixtureLayout(-24.5f, 1, 1.0f, 0.70f, 1.83f);
        /// <summary>自動販賣機旁的空瓶回收箱（兩個投入口）。</summary>
        public static readonly FixtureLayout RecyclingBin = new FixtureLayout(-23.2f, 1, 0.9f, 0.45f, 1.0f);
        /// <summary>分類垃圾桶（罐瓶、寶特瓶、其他三格），和自動販賣機背對背、面向 1 號線。</summary>
        public static readonly FixtureLayout TrashBins = new FixtureLayout(-24.5f, -1, 1.2f, 0.45f, 1.0f);

        public static IEnumerable<FixtureLayout> Fixtures()
        {
            yield return VendingMachine;
            yield return RecyclingBin;
            yield return TrashBins;
        }

        /// <summary>一張長椅：中心 z、面向哪一側（-1 面向 1 號線，+1 面向 2 號線）。椅背靠著月台中心線。</summary>
        public readonly struct BenchLayout
        {
            public readonly float CenterZ;
            public readonly int Facing;

            public BenchLayout(float centerZ, int facing)
            {
                CenterZ = centerZ;
                Facing = facing;
            }

            public float Length => SeatsPerBench * SeatPitch;

            /// <summary>第 i 個座位的座墊中心（世界座標）。</summary>
            public Vector3 SeatCenter(int i) =>
                new Vector3(Facing * SeatCenterX, SeatSurfaceHeight - SeatCushionThickness / 2f, CenterZ - Length / 2f + SeatPitch * (i + 0.5f));

            /// <summary>座位面向的方向。</summary>
            public Vector3 FacingDirection => new Vector3(Facing, 0f, 0f);

            /// <summary>長椅佔的地（x、z；含兩端的椅腳）。</summary>
            public Rect Footprint => XZRect(Facing * FurnitureBackX, Facing * BenchFrontX, CenterZ - Length / 2f - 0.05f, CenterZ + Length / 2f + 0.05f);
        }

        /// <summary>放在地上的箱形東西（自動販賣機、垃圾桶）：中心 z、面向哪一側、寬（沿 Z）、深（沿 X）、高。背面靠中心線。</summary>
        public readonly struct FixtureLayout
        {
            public readonly float CenterZ;
            public readonly int Facing;
            public readonly float Width;
            public readonly float Depth;
            public readonly float Height;

            public FixtureLayout(float centerZ, int facing, float width, float depth, float height)
            {
                CenterZ = centerZ;
                Facing = facing;
                Width = width;
                Depth = depth;
                Height = height;
            }

            public float BackX => Facing * FurnitureBackX;
            public float FrontX => Facing * (FurnitureBackX + Depth);
            public Vector3 Center(float y) => new Vector3((BackX + FrontX) / 2f, y, CenterZ);
            public Rect Footprint => XZRect(BackX, FrontX, CenterZ - Width / 2f, CenterZ + Width / 2f);
        }

        // ---- 出生點 ----

        public const string FromTrainSpawnId = "from_train";
        public const string HeroineWaitSpawnId = "heroine_wait";

        /// <summary>start：樓梯口前 0.6 公尺、樓梯的中線上，面向 -Z（剛從大廳走下來，面對月台）。</summary>
        public static Vector3 StartPosition => new Vector3(StairCenterX, 0f, StairFootZ - 0.6f);
        public const float StartYaw = 180f;

        /// <summary>
        /// from_train：2 號線、第 1 節車廂第 4 道門（z ≈ -22.77）前，離月台邊緣 1.0 公尺，背對軌道。
        /// 這道門前面沒有柱子（下車後先看到自動販賣機和長椅，2026-12-06 截圖：-12.41 那道門正前方 1.6 公尺就是柱子）。
        /// </summary>
        public static Vector3 FromTrainPosition => new Vector3(PlatformHalfWidth - 1.0f, 0f, DoorZ(0, 3));
        public const float FromTrainYaw = -90f;

        /// <summary>
        /// heroine_wait：她平常等車的地方。2 號線（列車停靠、她和你搭的那一側，見 <see cref="TrainExteriorSpec.TrackX"/>）
        /// 第 2 節車廂第 2 道門（z ≈ -12.41）的排隊線（+Z 那一列，靠樓梯口這一邊）：離月台邊緣 1.75 公尺（比排第一個的人往內 0.4 公尺），
        /// 柱子就在她背後約 0.8 公尺，面向 2 號線的軌道。列車停好時那道車門就在她正前方 1.8 公尺（她站在門寬的範圍內）。
        /// 2026-12-09 從 1 號線搬過來（原本列車進站時她背對著列車，站在月台的另一側）。
        /// 同一天再從 -Z 那一列換到 +Z 這一列：在 -Z 那一列時，從 start（樓梯口）看過去的視線離柱子只有 0.09 公尺，她整個人被柱子擋住；
        /// 這一列的視線離柱子 0.68 公尺，一到月台往右前方就看得到她（離 start 4.6 公尺）。
        /// </summary>
        public static Vector3 HeroineWaitPosition => new Vector3(PlatformHalfWidth - 1.75f, 0f, DoorZ(1, 1) + QueueLineOffset);
        public const float HeroineWaitYaw = 90f;

        /// <summary>
        /// heroine_alight（M5 第四批）：她答應一起走的那一天，在住家站和你一起下車之後站的位置：你（from_train）的左前方約 1.35 公尺，面向你。
        /// 她還不會走路，所以「一起下車」是換地點時直接站在這裡。
        /// </summary>
        public const string HeroineAlightSpawnId = "heroine_alight";
        public static Vector3 HeroineAlightPosition => new Vector3(PlatformHalfWidth - 2.0f, 0f, DoorZ(0, 3) + 0.9f);
        public const float HeroineAlightYaw = 132f;

        // ---- 乘客會站的位置 ----

        /// <summary>
        /// 有乘客排隊的門位：(側，車廂，第幾道門)。避開樓梯旁的窄通道、她的門位（2 號線 -12.41）和 from_train 的門位（2 號線 -22.77）。
        /// （2026-12-09 她從 1 號線搬到 2 號線：她的新門位本來就不在清單裡，門位不用換；離她最近的是 2 號線 -17.23 那一組，約 3.7 公尺。）
        /// </summary>
        public static readonly (int side, int car, int door)[] QueueDoors =
        {
            (-1, 0, 1), (-1, 0, 3), (-1, 3, 0),
            (1, 0, 2), (1, 1, 0), (1, 3, 1),
        };

        /// <summary>樓梯井兩側牆邊那兩個乘客離牆多遠：靠著牆站（身體約 0.2 公尺），旁邊的通道才留得下路給玩家走。</summary>
        public const float WallLeanerOffset = 0.35f;

        /// <summary>乘客站的位置與面向（yaw）：每個排隊門位兩人（兩列的第一個），加上樓梯井兩側牆邊各一人（靠著牆）。</summary>
        public static List<(Vector3 position, float yaw)> PassengerStandSpots()
        {
            var spots = new List<(Vector3, float)>();
            foreach ((int side, int car, int door) in QueueDoors)
            {
                float z = DoorZ(car, door);
                float x = side * (PlatformHalfWidth - QueueHeadFromEdge);
                float yaw = side < 0 ? -90f : 90f;
                spots.Add((new Vector3(x, 0f, z - QueueLineOffset), yaw));
                spots.Add((new Vector3(x, 0f, z + QueueLineOffset), yaw));
            }
            foreach (int side in new[] { -1, 1 })
                spots.Add((new Vector3(side * (ShaftHalfWidth + WallLeanerOffset), 0f, StairFootZ + 3f), side < 0 ? -90f : 90f));
            return spots;
        }

        // ---- 可以走的範圍 ----

        /// <summary>樓梯井在可走範圍裡擋掉的長方形（牆外再留 <see cref="WallMargin"/>；樓梯口前面也留同樣的距離）。</summary>
        public static Rect ShaftBlock => XZRect(-ShaftHalfWidth - WallMargin, ShaftHalfWidth + WallMargin, StairFootZ - WallMargin, ShaftEndZ + WallMargin);

        /// <summary>
        /// 月台的可走範圍：月台兩側各扣掉 <see cref="EdgeMargin"/>、兩端到封閉區段的圍欄為止，
        /// 再扣掉樓梯井、柱子（圓）、長椅、自動販賣機和垃圾桶。
        /// </summary>
        public static RectWalkableArea CreateWalkableArea()
        {
            var area = new RectWalkableArea().AddArea(-WalkableHalfWidth, WalkableHalfWidth, -OpenHalfLength, OpenHalfLength);
            Rect shaft = ShaftBlock;
            area.Block(shaft.xMin, shaft.xMax, shaft.yMin, shaft.yMax);
            foreach (Vector3 column in ColumnPositions()) area.BlockCircle(column, ColumnBlockRadius);
            foreach (BenchLayout bench in Benches) BlockWithMargin(area, bench.Footprint);
            foreach (FixtureLayout fixture in Fixtures()) BlockWithMargin(area, fixture.Footprint);
            return area;
        }

        static void BlockWithMargin(RectWalkableArea area, Rect r)
        {
            area.Block(r.xMin - FurnitureMargin, r.xMax + FurnitureMargin, r.yMin - FurnitureMargin, r.yMax + FurnitureMargin);
        }

        /// <summary>x、z 範圍的長方形（Rect 的 x、y 分別是世界座標的 x、z，和 RectWalkableArea 一樣）。</summary>
        public static Rect XZRect(float x0, float x1, float z0, float z1)
        {
            return Rect.MinMaxRect(Mathf.Min(x0, x1), Mathf.Min(z0, z1), Mathf.Max(x0, x1), Mathf.Max(z0, z1));
        }
    }
}
