using UnityEngine;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 咖啡吧台上每樣東西的位置（DESIGN.md §5 M5 第五批的「安裝點」）。座標是「吧台座標」：
    /// 原點在檯面上、站在吧台裡的人這一側的邊緣；+X 是那個人的右手邊，+Z 是離開他的方向（往客人那邊），+Y 往上，y = 0 是檯面。
    /// 檯面深 0.72 公尺（z 從 0 到 0.72）。器材的正面朝 −Z（朝向操作的人）。
    /// 器材的外觀之後可以整台換掉；功能零件（插槽、撥桿、拉霸、顯示器）照這裡的位置掛。
    /// 尺寸的來源：四台器材的公開規格（寬 × 深 × 高，見 DESIGN.md）；零件的位置是照實機的比例推估的。
    /// </summary>
    public static class BaristaLayout
    {
        public const float CounterDepth = 0.72f;

        // ---- 義式咖啡機共用 ----

        /// <summary>沖煮頭的中心離操作者那一側的檯面邊緣多遠。</summary>
        public const float GroupZ = 0.13f;
        /// <summary>滴水盤的頂面（放杯子的高度）。</summary>
        public const float TrayY = 0.10f;
        /// <summary>把手裝上去時，濾杯杯口的高度（沖煮頭的底面）。</summary>
        public const float GroupSeatY = 0.285f;
        /// <summary>出水口（把手底下）的高度。</summary>
        public const float SpoutY = 0.225f;
        /// <summary>機身（鍋爐那一塊）的正面在 z 多少：沖煮頭從這裡往操作者伸出來。</summary>
        public const float BodyFrontZ = 0.24f;

        // ---- Strada（2 沖煮頭，寬 0.83 × 深 0.69 × 高 0.50） ----

        public const float StradaFromX = 0.00f;
        public const float StradaWidth = 0.83f;
        public const float StradaHeight = 0.50f;
        public const float StradaBackZ = 0.70f;
        public static readonly float[] StradaGroupX = { StradaFromX + 0.235f, StradaFromX + 0.595f };
        /// <summary>撥桿的軸心（在沖煮頭上方）和握點（角度 0 時朝操作者的右手邊）。</summary>
        public const float PaddlePivotY = 0.425f;
        public static readonly Vector3 PaddleHandleAtZero = new Vector3(0.10f, 0.012f, 0f);
        /// <summary>每個沖煮頭的秒數、克數顯示（機身正面、沖煮頭的上方兩側）。</summary>
        public const float GroupDisplayY = 0.455f;
        public const float GroupDisplayOffsetX = 0.075f;
        /// <summary>機器頂上的溫杯區：放杯子的位置。</summary>
        public const int CupCount = 4;
        public static Vector3 CupHome(int index) => new Vector3(StradaFromX + 0.17f + 0.16f * index, StradaHeight, 0.47f);

        // ---- 填壓和敲渣（Strada 和磨豆機之間） ----

        public static readonly Vector3 TampMat = new Vector3(1.03f, 0.006f, 0.17f);
        /// <summary>把手放在填壓墊上時，濾杯杯口比墊子高多少（濾杯的深度＋底下的出水口）。</summary>
        public const float PortafilterRestHeight = 0.05f;
        public static readonly Vector3 TamperHome = new Vector3(0.90f, 0.006f, 0.17f);
        public static readonly Vector3 KnockBox = new Vector3(1.03f, 0f, 0.48f);
        public static readonly Vector3 KnockBoxSize = new Vector3(0.17f, 0.12f, 0.17f);
        /// <summary>敲渣桶上面的橫桿（把濾杯往這裡敲）。</summary>
        public static readonly Vector3 KnockBar = new Vector3(KnockBox.x, KnockBoxSize.y + 0.012f, KnockBox.z);

        // ---- E80S GbW（寬 0.24 × 深 0.34 × 高 0.63） ----

        public const float GrinderCenterX = 1.37f;
        public const float GrinderWidth = 0.24f;
        public const float GrinderDepth = 0.34f;
        public const float GrinderHeight = 0.63f;
        public const float GrinderFrontZ = 0.30f;
        /// <summary>把手架：把手放上去時濾杯杯口的位置（出粉口的正下方）。</summary>
        public static readonly Vector3 GrinderFork = new Vector3(GrinderCenterX, 0.17f, 0.21f);
        public static readonly Vector3 GrinderDisplay = new Vector3(GrinderCenterX, 0.43f, GrinderFrontZ - 0.004f);

        // ---- Leva（2 沖煮頭，寬 0.80 × 深 0.645 × 高 0.775） ----

        public const float LevaFromX = 1.85f;
        public const float LevaWidth = 0.80f;
        public const float LevaHeight = 0.775f;
        public const float LevaBackZ = 0.685f;
        /// <summary>機身（鍋爐那一塊）的頂面；拉霸的彈簧筒立在上面，整台最高到 <see cref="LevaHeight"/>。</summary>
        public const float LevaBodyTopY = 0.54f;
        public static readonly float[] LevaGroupX = { LevaFromX + 0.22f, LevaFromX + 0.58f };
        /// <summary>拉霸的軸心（沖煮頭上方）和握點（角度 0 時往上、稍微往後）。</summary>
        public const float LeverPivotY = 0.47f;
        public const float LeverPivotZ = 0.17f;
        public static readonly Vector3 LeverHandleAtZero = new Vector3(0f, 0.30f, 0.04f);
        public const float LevaDisplayY = 0.62f;

        // ---- EK43（寬 0.23 × 深 0.41 × 高 0.828；手沖用） ----

        public const float Ek43CenterX = 1.665f;
        public const float Ek43Width = 0.23f;
        public const float Ek43Depth = 0.41f;
        public const float Ek43Height = 0.828f;
        public const float Ek43FrontZ = 0.27f;
        /// <summary>豆倉的開口（往下倒豆子的目標）：中心和半徑。</summary>
        public static readonly Vector3 Ek43HopperMouth = new Vector3(Ek43CenterX, 0.80f, Ek43FrontZ + 0.21f);
        public const float Ek43HopperRadius = 0.075f;
        /// <summary>正面的大刻度盤：中心、半徑；軸朝向操作的人（−Z）。從最細到最粗轉 <see cref="Ek43DialDegrees"/> 度。</summary>
        public static readonly Vector3 Ek43Dial = new Vector3(Ek43CenterX, 0.47f, Ek43FrontZ - 0.012f);
        public const float Ek43DialRadius = 0.075f;
        public const float Ek43DialDegrees = 270f;
        /// <summary>刻度的數字顯示（刻度盤上方）。</summary>
        public static readonly Vector3 Ek43Display = new Vector3(Ek43CenterX, 0.585f, Ek43FrontZ - 0.004f);
        /// <summary>開關（機身右側、靠前）。</summary>
        public static readonly Vector3 Ek43Switch = new Vector3(Ek43CenterX + Ek43Width / 2f + 0.012f, 0.30f, Ek43FrontZ + 0.06f);
        /// <summary>出粉口（刻度盤正下方），和接粉杯的位置（出粉口下面的檯面上）。</summary>
        public static readonly Vector3 Ek43Spout = new Vector3(Ek43CenterX, 0.24f, Ek43FrontZ - 0.05f);
        public static readonly Vector3 CatchCupSpot = new Vector3(Ek43CenterX, 0f, Ek43FrontZ - 0.09f);
        /// <summary>豆杯平常放的位置（EK43 左前方的檯面上）。</summary>
        public static readonly Vector3 BeanCupHome = new Vector3(Ek43CenterX - 0.15f, 0f, 0.10f);

        // ---- 手沖區（吧台的最右邊，她的座位正前方） ----

        public const float PourOverCenterX = 2.94f;
        /// <summary>電子秤：頂面的中心（下壺放在上面）和大小。</summary>
        public static readonly Vector3 ScaleTop = new Vector3(PourOverCenterX, 0.03f, 0.27f);
        public static readonly Vector3 ScaleSize = new Vector3(0.16f, 0.03f, 0.19f);
        /// <summary>秤的克數、碼表顯示（秤靠操作者那一側的斜面上）。</summary>
        public static readonly Vector3 ScaleGramsDisplay = new Vector3(PourOverCenterX - 0.035f, 0.032f, 0.20f);
        public static readonly Vector3 ScaleTimeDisplay = new Vector3(PourOverCenterX + 0.04f, 0.032f, 0.20f);
        /// <summary>濾杯（固定在手沖架上）：粉床的中心高度、粉床的半徑、濾杯杯口的高度和半徑。</summary>
        public const float DripperBedY = 0.205f;
        public const float DripperBedRadius = 0.045f;
        public const float DripperRimY = 0.265f;
        public const float DripperRimRadius = 0.062f;
        public static readonly Vector3 DripperCentre = new Vector3(PourOverCenterX, DripperBedY, 0.27f);
        /// <summary>下壺的高度（杯口要在濾杯底下）。</summary>
        public const float ServerHeight = 0.11f;
        public const float ServerRadius = 0.05f;
        public const float ServerCapacityG = 400f;
        /// <summary>細口壺平常放的位置（手沖架的右邊）。</summary>
        public static readonly Vector3 KettleHome = new Vector3(PourOverCenterX + 0.22f, 0f, 0.24f);
        /// <summary>壺嘴的出水口相對於壺的原點（壺底中心）：往前（壺自己的 +Z）、往上。</summary>
        public static readonly Vector3 KettleSpoutTip = new Vector3(0f, 0.13f, 0.17f);
        /// <summary>馬克杯（裝手沖）平常放的位置：Leva 和手沖架之間，前後排兩個。</summary>
        public const int MugCount = 2;
        public static Vector3 MugHome(int index) => new Vector3(PourOverCenterX - 0.195f, 0f, 0.11f + 0.13f * index);
        public const float MugRadius = 0.04f;
        public const float MugHeight = 0.085f;
        public const float MugCapacityG = 280f;

        // ---- 出杯 ----

        /// <summary>出杯的位置：檯面靠客人那一側，離邊緣 0.16 公尺（她坐在這一側的吧台椅上；見 R13 的檢查）。</summary>
        public static readonly Vector3 ServingSpot = new Vector3(2.98f, 0f, CounterDepth - 0.16f);

        // ---- 工具的尺寸 ----

        public const float BasketRadius = 0.029f;
        public const float BasketDepth = 0.024f;
        public const float HandleLength = 0.14f;
        public const float TamperRadius = 0.0285f;
        public const float CupRadius = 0.034f;
        public const float CupHeight = 0.058f;
        public const float CupCapacityG = 90f;
        /// <summary>沖煮頭下面放得下的杯子最高多高（濃縮杯放得下，馬克杯放不下）。</summary>
        public const float GroupCupClearance = 0.075f;
        public const float BeanCupRadius = 0.035f;
        public const float BeanCupHeight = 0.06f;
        public const float CatchCupRadius = 0.04f;
        public const float CatchCupHeight = 0.07f;

        /// <summary>整個吧台沿著 X 的長度（到手沖區的尾端）。</summary>
        public const float Length = 3.30f;
    }
}
