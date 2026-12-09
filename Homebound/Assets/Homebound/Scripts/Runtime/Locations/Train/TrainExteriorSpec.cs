using System.Collections.Generic;
using UnityEngine;
using Homebound.Runtime.Commute;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 列車的外觀（從月台看到的通勤電車）、進站和離站、開關門的尺寸與時間，全部集中在這裡，之後要調整改這裡。
    /// 一般的 20 公尺級、單側 4 門的不鏽鋼通勤電車：只取尺寸，不模仿任何業者或車型的塗裝、標誌，也沒有任何文字、數字。
    /// 每個數字都註明來源，「推估」代表沒有找到可靠來源，是依常見做法和遊戲需要取的值。
    /// <para>
    /// 車廂座標和車內（<see cref="TrainCarSpec"/>）一樣：車廂中心在原點、車內地板 y = 0、+Z 是列車前進的方向（車內窗外的街景往 -Z 跑）。
    /// 月台上，列車停在 2 號線（月台的 +X 側），照日本靠左行駛往 -Z 開（和月台的出發號誌一致，見 <see cref="PlatformTrackside"/>），
    /// 所以整列車繞 Y 轉了 180 度，車廂座標的 +X 正對月台。車內也照這個約定：<see cref="PlatformSide"/> 那一側的門會開。
    /// </para>
    /// </summary>
    public static class TrainExteriorSpec
    {
        // ---- 哪一側是月台 ----

        /// <summary>
        /// 車門會開的那一側：車廂座標的 +X（= 1）。整條路線固定同一側：月台上的列車、車廂裡會動的門、「下車」的出入口（CommuteLoop）都用這個值。
        /// 月台上列車停在 +X 那條軌道、往 -Z 開，車廂座標的 +X 就是朝月台的那一側。
        /// </summary>
        public const int PlatformSide = 1;

        // ---- 車體 ----

        /// <summary>車體外寬的一半：2.95 公尺（E235，Wikipedia；和月台、車內用同一個值，<see cref="StationPlatformSpec.CarBodyWidth"/>）。</summary>
        public const float BodyHalfWidth = StationPlatformSpec.CarBodyWidth / 2f;
        /// <summary>車體長 19.6 公尺（推估：20 公尺級車輛；連結面間 20 公尺，兩節之間留 0.4 公尺給連結幌）。</summary>
        public const float BodyHalfLength = 9.8f;
        /// <summary>車頭（駕駛室那一端）的前端：比一般車端多 0.3 公尺（推估：先頭車的車體比中間車長一點）。</summary>
        public const float CabFrontZ = 10.1f;
        /// <summary>
        /// 車內地板比軌面高 1.15 公尺：沿用遊戲裡已經用的值（車內窗外的街景 <see cref="WindowScenery.GroundY"/>、月台和車廂的 5 公分高低差）。
        /// E233、E235 的諸元是 1,130 mm（Wikipedia）。
        /// </summary>
        public const float FloorAboveRail = 1.15f;
        /// <summary>軌面（車廂座標）。</summary>
        public const float RailY = -FloorAboveRail;
        /// <summary>車廂地板在月台座標的高度：軌面再往上 <see cref="FloorAboveRail"/>（比月台面高 5 公分）。</summary>
        public const float FloorYOnPlatform = StationPlatformSpec.RailTopY + FloorAboveRail;
        /// <summary>車頂最高的地方：軌面上 3,620 mm（E233、E235 的全高，Wikipedia 的諸元表）。</summary>
        public const float RoofTopY = 3.62f - FloorAboveRail;
        /// <summary>側牆的上緣（雨水槽）：推估。</summary>
        public const float EaveY = 2.15f;
        /// <summary>車體側面的下緣：推估。</summary>
        public const float SillY = -0.18f;
        /// <summary>色帶：窗下 8 公分、寬 16 公分（推估）。一條、一種顏色。</summary>
        public const float BandBottom = 0.62f;
        public const float BandTop = 0.78f;
        /// <summary>色帶的顏色：沿用車內座椅布的顏色（<see cref="CarMaterials.SeatColor"/>），不用任何業者的代表色。</summary>
        public static Color BandColor => CarMaterials.SeatColor;
        /// <summary>冷氣機的頂端：軌面上 4,016.5 mm（E233 的諸元，Wikipedia 日文版的鏡像站）。</summary>
        public const float AirConditionerTopY = 4.0165f - FloorAboveRail;
        /// <summary>集電弓折疊時的高度：軌面上 3,945 mm（E233，同上）。升起時碰到接觸線（<see cref="ContactWireY"/>）。</summary>
        public const float PantographFoldedY = 3.945f - FloorAboveRail;
        /// <summary>接觸線：軌面上 5.0 公尺（和月台的電車線同一條，<see cref="StationPlatformSpec.ContactWireY"/>），換成車廂座標。</summary>
        public const float ContactWireY = StationPlatformSpec.ContactWireY - FloorYOnPlatform;
        /// <summary>台車中心間距 13.8 公尺的一半（推估：20 公尺級通勤電車常見的值，沒有查到可靠來源）。</summary>
        public const float BogieHalfSpacing = 6.9f;
        /// <summary>軸距 2.1 公尺、車輪直徑 0.86 公尺（國鐵 DT21 型台車的值，推估沿用：窄軌的通勤電車常見）。</summary>
        public const float WheelBase = 2.1f;
        public const float WheelRadius = 0.43f;

        // ---- 門窗（和車內一致） ----

        /// <summary>側窗兩端到座位端的距離、兩扇窗中間的窗柱：和車內（TrainCarBuilder）同一組數字，從月台看到的窗和車內看到的窗才對得上。</summary>
        public const float WindowMargin = 0.12f;
        public const float WindowMullion = 0.12f;

        /// <summary>
        /// 單側的側窗（z 的範圍，由 -Z 到 +Z），高度是 <see cref="TrainCarSpec.WindowBottom"/>–<see cref="TrainCarSpec.WindowTop"/>：
        /// 7 人座的長椅上方兩扇、優先席上方一扇（和車內 TrainCarBuilder 的窗一樣算法）。
        /// </summary>
        public static List<(float a, float b)> WindowRanges()
        {
            var list = new List<(float a, float b)>();
            foreach (TrainCarSpec.BenchLayout bench in TrainCarSpec.Benches)
            {
                if (bench.Seats >= TrainCarSpec.LongSeatCount)
                {
                    list.Add((bench.StartZ + WindowMargin, bench.CenterZ - WindowMullion / 2f));
                    list.Add((bench.CenterZ + WindowMullion / 2f, bench.EndZ - WindowMargin));
                }
                else list.Add((bench.StartZ + WindowMargin, bench.EndZ - WindowMargin));
            }
            list.Sort((x, y) => x.a.CompareTo(y.a));
            return list;
        }

        /// <summary>門板滑開的距離：門寬的一半（兩片門板各往一邊滑進門袋）。</summary>
        public const float DoorOpenDistance = TrainCarSpec.DoorWidth / 2f;

        /// <summary>門板實際滑出去的距離（0 = 關、1 = 開；起步和停下來慢一點）。</summary>
        public static float DoorDisplacement(float openness) => DoorOpenDistance * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(openness));

        // ---- 編成、停車位置 ----

        /// <summary>
        /// 8 節：比月台（建了 ±<see cref="StationPlatformSpec.BuiltHalfLength"/>）長，兩端在月台外，從月台任何地方看都不會看到車子斷掉。
        /// 第 0 節是車頭（-Z 端，往 -Z 開），第 7 節是車尾。
        /// </summary>
        public const int CarCount = 8;
        /// <summary>停在可走區段的 4 節（會開門的車廂）從第幾節開始。</summary>
        public const int FirstOpenCar = 2;

        /// <summary>停好時第 car 節中心的 z（月台座標）：第 2–5 節剛好對上月台地上的乘車位置（<see cref="StationPlatformSpec.CarCenterZ"/>）。</summary>
        public static float StopCarCenterZ(int car) => StationPlatformSpec.CarCenterZ(0) + (car - FirstOpenCar) * StationPlatformSpec.CarPitch;

        /// <summary>
        /// 這一節停站時開不開門：只有停在可走區段的 4 節。兩端的車廂停在封閉的月台區段和月台外，不開門（像減車後只開部分車門的做法，推估）。
        /// </summary>
        public static bool CarOpensDoors(int car) => car >= FirstOpenCar && car < FirstOpenCar + StationPlatformSpec.OpenCarCount;

        /// <summary>有集電弓的車廂（推估：一列車兩組，一組在可走區段看得到的地方）。</summary>
        public static bool CarHasPantograph(int car) => car == 3 || car == 6;

        /// <summary>停好時車頭前端的 z（月台座標）。</summary>
        public static float StopHeadFrontZ => StopCarCenterZ(0) - CabFrontZ;
        /// <summary>停好時車尾後端的 z（月台座標）。</summary>
        public static float StopTailEndZ => StopCarCenterZ(CarCount - 1) + CabFrontZ;

        /// <summary>列車停在月台座標的哪一條線上：2 號線（+X 側）的軌道中心。</summary>
        public const float TrackX = StationPlatformSpec.TrackCenterX;

        /// <summary>停好時，會開門的車廂每一道門的中心 z（月台座標，由 -Z 到 +Z）：要對上地上的乘車位置。</summary>
        public static List<float> StopDoorZs()
        {
            var zs = new List<float>();
            for (int car = 0; car < CarCount; car++)
            {
                if (!CarOpensDoors(car)) continue;
                // 車廂繞 Y 轉了 180 度：車廂座標的 z 在月台上是反過來的（門的位置左右對稱，所以集合一樣）
                foreach (float door in TrainCarSpec.DoorCenters) zs.Add(StopCarCenterZ(car) - door);
            }
            zs.Sort();
            return zs;
        }

        // ---- 進站（出發的月台） ----

        /// <summary>
        /// 整段進站的時間：從你到月台的那一刻到列車停好，就是到月台時離到站的時間
        /// （<see cref="CommuteLoop.PlatformLeadMinutes"/> × <see cref="CommuteLoop.RealSecondsPerGameMinute"/>，現在是 3 × 4 = 12 秒）。
        /// 你一到月台（換地點的畫面淡入的時候），列車就已經沿著月台減速進站，不是從看不見的地方冒出來。
        /// </summary>
        public const float ApproachSeconds = CommuteLoop.PlatformLeadMinutes * CommuteLoop.RealSecondsPerGameMinute;
        /// <summary>
        /// 你到月台那一刻（離到站 <see cref="ApproachSeconds"/> 秒）列車的速度：15.5 m/s（約 56 km/h），之後等減速、到站那一刻剛好停住。
        /// 範圍是交辦的人 2026-12-09 定的：初速 14–17 m/s、減速度 ≤ 1.5 m/s²（原本 36 m/s 衝進來、3.6 m/s² 急煞，站在月台邊、戴著頭盔會嚇到）。
        /// 取中間：減速度約 1.29 m/s²（4.65 km/h/s），在 E233 系諸元表列的減速度 4.2–5.0 km/h/s 之間（Wikipedia 日文版，各子型號不同）。
        /// </summary>
        public const float ApproachStartSpeed = 15.5f;
        /// <summary>進站的減速度（公尺／秒²）：<see cref="ApproachSeconds"/> 秒內從 <see cref="ApproachStartSpeed"/> 等減速到 0。</summary>
        public const float ApproachDeceleration = ApproachStartSpeed / ApproachSeconds;
        /// <summary>
        /// 你到月台那一刻車頭離停車位置多遠：初速 × 時間 ÷ 2 = 93 公尺。這時車頭在樓梯井後方、車站大廳底下（z ≈ 13），
        /// 整列車沿著月台的 +Z 那一半一直排到月台外。從樓梯口（start，面向 -Z）看不到，約 2 秒後車頭才從左邊進到正前方的視野
        /// （約 13 m/s）；要一到就看到，得讓車頭更近（離停車位置不到約 65 公尺才進得了正前方的視野）或改 start 的位置、面向。
        /// </summary>
        public const float ApproachDistance = ApproachStartSpeed * ApproachSeconds / 2f;
        /// <summary>
        /// 換地點的淡入（<see cref="LocationSwitcher.FadeSeconds"/>）時通勤的時間停住（換地點算在通勤流程的「忙碌」裡），列車照走：
        /// 剛出現時多算這一段（車頭再遠約 5.5 公尺、快 0.45 m/s），淡入結束時剛好接上通勤的時間，到站那一刻剛好停住（最多早不到一幀）。
        /// </summary>
        public const float TransitionLeadSeconds = LocationSwitcher.FadeSeconds;
        /// <summary>
        /// 列車出現的那一刻玩家看得到時（不在換地點的淡入淡出裡，例如時間被往回設），從全黑淡入的時間。
        /// 換地點的時候畫面本身在淡入，列車直接是原本的亮度。
        /// </summary>
        public const float AppearFadeSeconds = 0.5f;

        /// <summary>到站前 secondsLeft 秒時，車頭還要走多遠才停下（等減速：½ × 減速度 × 剩下的時間²）。</summary>
        public static float ApproachRemaining(float secondsLeft)
        {
            float t = Mathf.Max(0f, secondsLeft);
            return 0.5f * ApproachDeceleration * t * t;
        }

        /// <summary>到站前 secondsLeft 秒時的速度（公尺／秒）。</summary>
        public static float ApproachSpeed(float secondsLeft) => ApproachDeceleration * Mathf.Max(0f, secondsLeft);

        // ---- 離站（住家站的月台） ----

        /// <summary>你下車之後，車門開著停幾秒再關：和每一站停車的秒數一樣（<see cref="CommuteLoop.StationStopSeconds"/>）。</summary>
        public const float HomeDoorsOpenSeconds = CommuteLoop.StationStopSeconds;
        /// <summary>門關好之後等多久才起步（推估）。</summary>
        public const float DepartPauseSeconds = 0.8f;
        /// <summary>起步加速度 1.0 m/s²（約 3.6 km/h/s，推估：通勤電車常見 3.0–3.5 km/h/s，遊戲裡稍微快一點）。</summary>
        public const float DepartAcceleration = 1.0f;
        /// <summary>加速到 25 m/s（90 km/h）之後等速（推估）。</summary>
        public const float DepartMaxSpeed = 25f;
        /// <summary>車尾離開到這個 z 之後開始淡出（遠方的霧裡），淡出 <see cref="DepartFadeLength"/> 公尺之後整列車拿掉。</summary>
        public const float DepartFadeFromTailZ = -220f;
        public const float DepartFadeLength = 80f;

        /// <summary>起步之後 t 秒走了多遠（等加速，到最高速度之後等速）。</summary>
        public static float DepartDistance(float t)
        {
            if (t <= 0f) return 0f;
            float tMax = DepartMaxSpeed / DepartAcceleration;
            if (t <= tMax) return 0.5f * DepartAcceleration * t * t;
            return 0.5f * DepartAcceleration * tMax * tMax + DepartMaxSpeed * (t - tMax);
        }

        /// <summary>起步之後 t 秒的速度。</summary>
        public static float DepartSpeed(float t) => t <= 0f ? 0f : Mathf.Min(DepartMaxSpeed, DepartAcceleration * t);

        // ---- 開關門（月台上的外側門、車廂裡的內側門都用這一組） ----

        /// <summary>開門要幾秒（推估：「停好之後約 1 秒打開」）。</summary>
        public const float DoorOpenSeconds = 1.0f;
        /// <summary>關門要幾秒（推估）。</summary>
        public const float DoorCloseSeconds = 1.2f;
        /// <summary>車廂裡：門關好之後過多久開車（推估）。</summary>
        public const float DepartAfterDoorsClosedSeconds = 0.3f;
        /// <summary>車廂裡：這一站剩下幾秒時開始關門（關門的時間＋關好之後的那一下）。</summary>
        public const float DoorCloseLead = DoorCloseSeconds + DepartAfterDoorsClosedSeconds;

        /// <summary>門的開合程度往目標走一步（0 = 關、1 = 開；開和關的速度分開設）。</summary>
        public static float MoveDoor(float openness, bool open, float deltaSeconds)
        {
            return open
                ? Mathf.MoveTowards(openness, 1f, deltaSeconds / DoorOpenSeconds)
                : Mathf.MoveTowards(openness, 0f, deltaSeconds / DoorCloseSeconds);
        }

        // ---- 車廂裡：停站時門外的月台佈景 ----

        /// <summary>
        /// 到站時月台佈景從前方滑進來、停下的時間（秒）。起始速度和窗外街景當時的速度一樣，減速度也從街景一開始的減速度開始
        /// （街景照 CommuteLoop 的平滑停下：時間常數 1.2 秒；2.4 秒 = 兩倍時間常數），之後減速度慢慢變小、平順地停住。
        /// 停好之後才開門。
        /// </summary>
        public const float SetPieceArriveSeconds = 2.4f;
        /// <summary>到站那一刻街景比這個速度慢（例如剛上車、時間跳過去），月台佈景直接擺好、車門直接開著。</summary>
        public const float SetPieceSnapSpeed = 1f;
        /// <summary>月台佈景沿車長方向的一半長度（前後各 40 公尺，從車窗斜斜看出去也看不到盡頭）。</summary>
        public const float SetPieceHalfLength = 40f;

        /// <summary>到站後 elapsed 秒，月台佈景離停好的位置還有多遠（往 +Z；三次方的減速，停下時不頓）。</summary>
        public static float SetPieceArriveOffset(float startSpeed, float elapsed)
        {
            float distance = Mathf.Max(0f, startSpeed) * SetPieceArriveSeconds / 3f;
            float u = 1f - Mathf.Clamp01(elapsed / SetPieceArriveSeconds);
            return distance * u * u * u;
        }
    }
}
