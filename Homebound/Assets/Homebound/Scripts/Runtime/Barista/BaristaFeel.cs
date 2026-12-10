using System;
using System.Collections.Generic;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 咖啡吧台的手感（DESIGN.md §5 M5 第五批）：吸住的距離、角度、彈簧回彈的速度、滑鼠拖多少算多少。
    /// 每個數字都是這裡的一個欄位，內容清單（ContentLibrary.barista）可以改：戴頭盔調手感只改數字、不改程式。
    /// 咖啡本身的目標和模擬的係數在 <see cref="Homebound.Core.CoffeeSettings"/>。
    /// </summary>
    [Serializable]
    public sealed class BaristaFeel
    {
        // ---- 放置點、工具 ----

        /// <summary>VR：放開握把時，工具離放置點多近就吸上去（公尺）。</summary>
        public float socketCaptureRadius = 0.12f;
        /// <summary>工具放開、沒有放到放置點時，飛回原位花幾秒。</summary>
        public float itemReturnSeconds = 0.25f;
        /// <summary>VR：握著固定的機構（撥桿、拉霸、刻度盤）時，手離握點超過這個距離就自動放開（公尺）。</summary>
        public float mechanismReleaseDistance = 0.30f;

        // ---- 沖煮頭 ----

        /// <summary>VR：把手靠近沖煮頭多近就吸住（公尺）；吸住之後手離開超過 <see cref="groupUnseatDistance"/> 才會脫開。</summary>
        public float groupSeatRadius = 0.09f;
        public float groupUnseatDistance = 0.18f;
        /// <summary>把手從插進去的角度往右轉多少度算鎖緊；鬆開時轉回到這個比例以內才拿得下來。</summary>
        public float groupLockDegrees = 40f;
        public float groupUnlockFraction = 0.2f;
        /// <summary>桌面：對準沖煮頭按 E 之後，自動鎖上的動畫幾秒。</summary>
        public float groupAutoLockSeconds = 0.3f;

        // ---- Strada 的撥桿 ----

        /// <summary>撥桿從關到全開的角度；一開始的這幾度是空的（關）；到 <see cref="paddlePreinfusionDegrees"/> 之前是低壓（預浸）。</summary>
        public float paddleMaxDegrees = 80f;
        public float paddleDeadDegrees = 8f;
        public float paddlePreinfusionDegrees = 35f;
        /// <summary>撥桿在預浸那一段的壓力（bar）。</summary>
        public float paddlePreinfusionBar = 3f;
        /// <summary>桌面：滑鼠往左拖 1 度（和轉頭同一個比例），撥桿轉幾度。</summary>
        public float paddlePointerGain = 2.5f;

        // ---- Leva 的拉霸 ----

        /// <summary>拉霸從頂到底的角度；拉到這個比例以上算拉到底。</summary>
        public float leverDownDegrees = 95f;
        public float leverCockedFraction = 0.93f;
        /// <summary>拉到底之後，抬回到這個比例以下（或放手）就是放開：彈簧接手。</summary>
        public float leverLetGoFraction = 0.80f;
        /// <summary>沒拉到底就放手：彈回頂端的速度（度／秒）。</summary>
        public float leverSnapBackDegreesPerSecond = 240f;
        /// <summary>桌面：滑鼠往下拖 1 度，拉霸轉幾度。</summary>
        public float leverPointerGain = 3f;

        // ---- 磨豆機（義式，定量） ----

        /// <summary>每秒磨出幾公克。</summary>
        public float grinderGramsPerSecond = 4.5f;

        // ---- 填壓 ----

        /// <summary>VR：填壓器往下壓進濾杯這麼深算壓到底（公尺）。</summary>
        public float tampDepthMeters = 0.015f;
        /// <summary>VR：填壓器的底要在濾杯中心的這個水平距離內才壓得到（公尺）。</summary>
        public float tampAlignRadius = 0.035f;
        /// <summary>桌面：按住左鍵幾秒壓到底。</summary>
        public float tampSecondsToFull = 1.0f;
        /// <summary>桌面：按住時滑鼠每移動 1 度，壓歪幾度。</summary>
        public float tampWobbleGain = 1.2f;

        // ---- 敲渣 ----

        /// <summary>VR：把手往下敲到敲渣桶的橫桿，速度至少多快才算（公尺／秒）。</summary>
        public float knockSpeed = 0.35f;
        /// <summary>VR：把手的濾杯離橫桿多近算敲到（公尺）。</summary>
        public float knockRadius = 0.07f;

        // ---- EK43 ----

        /// <summary>一開始刻度盤停在哪個刻度（偏細：要自己轉到想要的粗細）。</summary>
        public float ek43StartGrind = 6f;
        /// <summary>桌面：滑鼠往右拖 1 度，刻度盤轉幾度。</summary>
        public float dialPointerGain = 4f;

        // ---- 細口壺 ----

        /// <summary>水量最大每秒幾公克；VR：壺嘴往下傾超過幾度開始出水、傾到幾度是最大。</summary>
        public float kettleMaxFlow = 9f;
        public float kettleStartTilt = 12f;
        public float kettleFullTilt = 55f;
        /// <summary>桌面：用滾輪調水量時的下限（每秒公克）。</summary>
        public float kettleMinDesktopFlow = 2f;

        // ---- 下壺、豆杯、接粉杯、EK43（手沖這一半；2026-12-09 從各個工具的程式裡搬過來，數字沒變） ----

        /// <summary>VR：下壺傾斜超過幾度開始倒、到幾度最快；最快每秒幾公克。</summary>
        public float serverStartTilt = 25f;
        public float serverFullTilt = 75f;
        public float serverMaxPourGPerSecond = 45f;
        /// <summary>VR：豆杯傾斜超過幾度就倒；每秒倒出幾公克。</summary>
        public float beanCupPourTilt = 60f;
        public float beanCupPourGPerSecond = 30f;
        /// <summary>VR：接粉杯傾斜超過幾度就倒；每秒倒出幾公克。</summary>
        public float catchCupPourTilt = 60f;
        public float catchCupPourGPerSecond = 25f;
        /// <summary>EK43：每秒磨幾公克；豆倉空了之後空轉幾秒自己關。</summary>
        public float ek43GramsPerSecond = 6f;
        public float ek43IdleOffSeconds = 0.6f;

        // ---- 第八批 bar1：擦粉碗、接粉杯的夾片、順序指引 ----

        /// <summary>VR：拿著沖煮把手，濾杯離毛巾多近（公尺）、而且在動（每秒幾公尺以上：抹的動作）就算擦了一下。</summary>
        public float towelWipeRadius = 0.09f;
        public float towelWipeSpeed = 0.12f;
        /// <summary>接粉杯夾上、拿下時，夾片彈過去花幾秒。</summary>
        public float clampSnapSeconds = 0.12f;
        /// <summary>順序指引：這一杯做完之後過幾秒，下一次拿起東西時從頭開始新的一杯。</summary>
        public float guideRestartSeconds = 3f;
        /// <summary>順序指引的小箭頭：在目標上方幾公尺、上下晃動的幅度（公尺）和速度（每秒幾次）。</summary>
        public float guideMarkerHeight = 0.10f;
        public float guideMarkerBob = 0.012f;
        public float guideMarkerBobPerSecond = 1.2f;

        // ---- 震動（VR） ----

        public float hapticClick = 0.35f;
        public float hapticLimit = 0.6f;
        public float hapticSeconds = 0.04f;

        public BaristaFeel Clone()
        {
            return (BaristaFeel)MemberwiseClone();
        }

        public List<string> Validate()
        {
            var problems = new List<string>();
            if (socketCaptureRadius <= 0f || groupSeatRadius <= 0f) problems.Add("吸住的距離必須大於 0");
            if (groupUnseatDistance <= groupSeatRadius) problems.Add("沖煮頭脫開的距離要比吸住的距離大（不然會一直吸住、脫開）");
            if (groupLockDegrees <= 0f || groupUnlockFraction < 0f || groupUnlockFraction >= 1f) problems.Add("鎖把手的角度不對");
            if (!(0f <= paddleDeadDegrees && paddleDeadDegrees < paddlePreinfusionDegrees && paddlePreinfusionDegrees < paddleMaxDegrees))
                problems.Add("撥桿的角度順序不對（空的 < 預浸 < 全開）");
            if (leverDownDegrees <= 0f || !(0f < leverLetGoFraction && leverLetGoFraction < leverCockedFraction && leverCockedFraction <= 1f))
                problems.Add("拉霸的角度不對（放開的比例 < 拉到底的比例 ≤ 1）");
            if (grinderGramsPerSecond <= 0f) problems.Add("磨豆的速度必須大於 0");
            if (tampDepthMeters <= 0f || tampSecondsToFull <= 0f || tampAlignRadius <= 0f) problems.Add("填壓的數字必須大於 0");
            if (itemReturnSeconds < 0f || mechanismReleaseDistance <= 0f) problems.Add("工具回原位的秒數、自動放開的距離不對");
            if (kettleMaxFlow <= 0f || kettleMinDesktopFlow <= 0f || kettleMinDesktopFlow > kettleMaxFlow || kettleStartTilt >= kettleFullTilt)
                problems.Add("水壺的水量或傾斜角度不對");
            if (serverStartTilt >= serverFullTilt || serverMaxPourGPerSecond <= 0f) problems.Add("下壺的傾斜角度或倒出的速度不對");
            if (beanCupPourGPerSecond <= 0f || catchCupPourGPerSecond <= 0f || ek43GramsPerSecond <= 0f || ek43IdleOffSeconds < 0f)
                problems.Add("豆杯、接粉杯、EK43 的速度必須大於 0");
            if (towelWipeRadius <= 0f || towelWipeSpeed < 0f || clampSnapSeconds < 0f) problems.Add("毛巾、夾片的數字不對");
            if (guideRestartSeconds < 0f || guideMarkerHeight < 0f || guideMarkerBob < 0f) problems.Add("順序指引的數字不能是負的");
            return problems;
        }
    }
}
