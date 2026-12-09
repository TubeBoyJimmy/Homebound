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

        // ---- 義式咖啡機共用（兩台的滴水盤、沖煮頭一樣高：杯子、把手、水柱共用同一套） ----
        // 第二輪（2026-12-09）照使用者給的照片量過：兩台的滴水盤都是從機身正面的下緣往前伸出去、懸空的，頂面比第一輪高。

        /// <summary>滴水盤上放杯子的頂面（沖煮頭正下方的小平台）。</summary>
        public const float TrayY = 0.145f;
        /// <summary>把手裝上去時，濾杯杯口的高度（沖煮頭的底面）。</summary>
        public const float GroupSeatY = 0.285f;
        /// <summary>出水口（把手底下）的高度。</summary>
        public const float SpoutY = 0.225f;
        /// <summary>每個沖煮頭的秒數、克數顯示是上下兩行（克數在下、秒數在上）：兩行之間空多少。</summary>
        public const float GroupDisplayLineGap = 0.010f;

        // ---- Strada X（2 沖煮頭，寬 0.83 × 深 0.69 × 高 0.50；La Marzocco 的公開規格） ----
        // 第二輪照四張照片推回鏡頭量過：兩片「水滴形」的側框把機身架高（底下看得到空隙）、懸空的滴水盤是整台最前面，
        // 兩個沖煮頭靠得比較近（中心距是整台寬的 0.30），蓋子懸在滴水盤的上方。

        public const float StradaFromX = 0.00f;
        /// <summary>整台的寬：左右兩片翼形蒸氣撥片的尖端（側框的外側是 <see cref="StradaFrameWidth"/>）。</summary>
        public const float StradaWidth = 0.83f;
        /// <summary>整台最高的地方：蒸氣管往上拱的頂。</summary>
        public const float StradaHeight = 0.50f;
        /// <summary>整台最後面（側框後面鼓起來的地方）。</summary>
        public const float StradaBackZ = 0.70f;
        public const float StradaCenterX = StradaFromX + StradaWidth / 2f;
        /// <summary>兩片側框外側面之間的寬。</summary>
        public const float StradaFrameWidth = 0.79f;
        /// <summary>滴水盤的前緣（整台最前面，從這裡到 <see cref="StradaBackZ"/> 是公開的深度 0.69）。</summary>
        public const float StradaTrayFrontZ = StradaBackZ - 0.69f;
        /// <summary>機身的正面（平板，沖煮頭從這裡往操作者伸出來；滴水盤從它的下緣往前伸 21 公分）。</summary>
        public const float StradaBodyFrontZ = StradaTrayFrontZ + 0.21f;
        /// <summary>沖煮頭的中心（滴水盤前緣往後 9 公分；照片量的是 10 公分，往前 1 公分讓 VR 的手拿著把手從沖煮頭 1 移到敲渣桶時不會被沖煮頭 2 吸住）。</summary>
        public const float StradaGroupZ = StradaTrayFrontZ + 0.09f;
        /// <summary>機身的底離檯面多高（側框的腳把機身架高，底下是空的）。</summary>
        public const float StradaBodyBottomY = 0.095f;
        /// <summary>機器頂上溫杯區的格柵頂面（杯子放在這裡）。</summary>
        public const float StradaCupWarmerY = 0.43f;
        public static readonly float[] StradaGroupX = { StradaCenterX - 0.124f, StradaCenterX + 0.124f };
        /// <summary>撥桿的軸心（沖煮頭蓋子頂面的中心）和握點（角度 0 時是貼著蓋子右前方垂下來的鍍鉻翼片的中心；往操作者的右手邊、稍微朝前）。</summary>
        public const float PaddlePivotY = 0.447f;
        public static readonly Vector3 PaddleHandleAtZero = new Vector3(0.0629f, -0.0785f, -0.0210f);
        /// <summary>每個沖煮頭的秒數、克數顯示：在沖煮頭左邊的小螢幕上（克數那一行的底在 GroupDisplayY，秒數在它上面一行）。</summary>
        public const float GroupDisplayY = 0.355f;
        public const float GroupDisplayOffsetX = 0.105f;
        /// <summary>機器頂上的溫杯區：放杯子的位置。</summary>
        public const int CupCount = 4;
        public static Vector3 CupHome(int index) => new Vector3(StradaFromX + 0.17f + 0.16f * index, StradaCupWarmerY, StradaTrayFrontZ + 0.445f);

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
        // 第二輪（2026-12-09）照使用者給的照片量過比例：機身是直立的圓筒、正面切平（上半段有顯示器；下半段往裡凹，出粉口、把手架裝在那裡），
        // 頂上一圈亮面的銀色環，豆倉立在圓筒的軸上；最下面一個往前凸出的圓形托盤（整台的深度從托盤的前緣算到圓筒的後緣）。

        public const float GrinderCenterX = 1.37f;
        public const float GrinderWidth = 0.24f;
        /// <summary>整台的深度：托盤的前緣到機身（圓筒）的後緣。</summary>
        public const float GrinderDepth = 0.34f;
        public const float GrinderHeight = 0.63f;
        /// <summary>機身切平的正面（上半段，顯示器在這一面上；顯示器以下的正面往裡凹 4 公分，出粉口和把手架裝在凹進去的地方）。</summary>
        public const float GrinderFrontZ = 0.26f;
        /// <summary>機身（圓筒）的後緣：整台從這裡往前 <see cref="GrinderDepth"/>（托盤的前緣）。</summary>
        public const float GrinderBackZ = GrinderFrontZ + 0.209f;
        /// <summary>機身的頂面（銀色環的上緣）；豆倉立在上面。</summary>
        public const float GrinderBodyTopY = 0.352f;
        /// <summary>把手架：把手放上去時濾杯杯口的位置（出粉口的正下方，機身正面前 1.2 公分、凹進去的那一面前 5.2 公分）。</summary>
        public static readonly Vector3 GrinderFork = new Vector3(GrinderCenterX, 0.16f, GrinderFrontZ - 0.012f);
        /// <summary>克數顯示：顯示器的螢幕上（螢幕是一塊暗的面板，上面只有這個數字）。</summary>
        public static readonly Vector3 GrinderDisplay = new Vector3(GrinderCenterX + 0.004f, 0.270f, GrinderFrontZ - 0.0125f);

        // ---- Leva（2 沖煮頭，寬 0.80 × 深 0.645 × 高 0.775） ----

        public const float LevaFromX = 1.85f;
        /// <summary>整台的寬（左右兩片黑色側框的外側）。</summary>
        public const float LevaWidth = 0.80f;
        /// <summary>整台最高的地方：休息時拉霸握把的頂。</summary>
        public const float LevaHeight = 0.775f;
        /// <summary>整台最後面（側框的後腳）。</summary>
        public const float LevaBackZ = 0.685f;
        public const float LevaCenterX = LevaFromX + LevaWidth / 2f;
        /// <summary>滴水盤的前緣（整台最前面，從這裡到 <see cref="LevaBackZ"/> 是公開的深度 0.645）。</summary>
        public const float LevaTrayFrontZ = LevaBackZ - 0.645f;
        /// <summary>機身的正面（鏡面不鏽鋼的平板，沖煮頭從這裡往操作者伸出來；滴水盤從它的下緣往前伸 20 公分）。</summary>
        public const float LevaBodyFrontZ = LevaTrayFrontZ + 0.20f;
        /// <summary>沖煮頭的中心（滴水盤前緣往後 9 公分）。</summary>
        public const float LevaGroupZ = LevaTrayFrontZ + 0.09f;
        /// <summary>每個沖煮頭左邊那塊方形的小螢幕（秒數、克數）離沖煮頭的中心多遠。</summary>
        public const float LevaDisplayOffsetX = 0.122f;
        /// <summary>機身（鏡面的筒）的頂面；溫杯區在上面，拉霸的機構立在沖煮頭上，整台最高到 <see cref="LevaHeight"/>。</summary>
        public const float LevaBodyTopY = 0.41f;
        public static readonly float[] LevaGroupX = { LevaCenterX - 0.12f, LevaCenterX + 0.12f };
        /// <summary>
        /// 拉霸的軸心（沖煮頭上方那個側立的鍍鉻圓鼓的中心）和握點（角度 0 時往上、往後仰 13 度）。
        /// 照片的拉霸休息時往後仰得更多（推回鏡頭量約 40 度），但拉霸只能拉 <see cref="BaristaFeel.leverDownDegrees"/> 度，
        /// 仰太多的話拉到底時握把會停在軸心上面很高的地方（VR 的測試要求拉到底時握把不高過軸心 5 公分）。
        /// </summary>
        public const float LeverPivotY = 0.488f;
        public const float LeverPivotZ = LevaTrayFrontZ + 0.080f;
        public static readonly Vector3 LeverHandleAtZero = new Vector3(0f, 0.2685f, 0.0620f);
        /// <summary>克數那一行的底的高度（秒數在它上面一行），在沖煮頭左邊的小螢幕上。</summary>
        public const float LevaDisplayY = 0.280f;

        // ---- EK43（寬 0.23 × 深 0.41 × 高 0.828；手沖用） ----
        // 第二輪（2026-12-09）照使用者給的照片量過比例：從前面往後依序是刻度盤的握把（整台最前面）、刻度盤、出粉口
        // （底座前方圓形的凹槽在它正下方，接粉杯放在凹槽裡的托盤上）、豆倉的軸、立柱，最後面是橫躺的馬達的後蓋。

        public const float Ek43CenterX = 1.665f;
        /// <summary>整台最寬的地方：豆倉的杯口、底座。</summary>
        public const float Ek43Width = 0.23f;
        public const float Ek43Depth = 0.41f;
        public const float Ek43Height = 0.828f;
        /// <summary>整台最前面（刻度盤握把的正面）；整台從這裡往後 <see cref="Ek43Depth"/>。</summary>
        public const float Ek43FrontZ = 0.19f;
        /// <summary>立柱的正面（底部；接粉杯在它前面）。</summary>
        public const float Ek43ColumnFrontZ = Ek43FrontZ + 0.15f;
        /// <summary>橫躺的馬達（軸前後方向，和刻度盤同軸）的半徑。</summary>
        public const float Ek43MotorRadius = 0.081f;
        /// <summary>豆倉的底（接到頸部的地方）。</summary>
        public const float Ek43HopperBottomY = 0.60f;
        /// <summary>豆倉的開口（往下倒豆子的目標）：中心和半徑。開口朝上、沒有蓋子（蓋子拿掉了，只留蓋環）。</summary>
        public static readonly Vector3 Ek43HopperMouth = new Vector3(Ek43CenterX, 0.80f, Ek43FrontZ + 0.13f);
        public const float Ek43HopperRadius = 0.085f;
        /// <summary>正面的刻度盤：中心（刻度環的盤面）、握把（會轉的那一塊）指標尖端的半徑；軸朝向操作的人（−Z）。從最細到最粗轉 <see cref="Ek43DialDegrees"/> 度。</summary>
        public static readonly Vector3 Ek43Dial = new Vector3(Ek43CenterX, 0.458f, Ek43FrontZ + 0.036f);
        public const float Ek43DialRadius = 0.039f;
        public const float Ek43DialDegrees = 270f;
        /// <summary>刻度的數字顯示（實機沒有：放在立柱正面的中段，操作者看得到、不擋正面的輪廓）。</summary>
        public static readonly Vector3 Ek43Display = new Vector3(Ek43CenterX, 0.17f, Ek43FrontZ + 0.1527f);
        /// <summary>開關：立柱右側（+X）面上的兩顆圓形按鈕，原點在兩顆按鈕中間、按鈕的面上。</summary>
        public static readonly Vector3 Ek43Switch = new Vector3(Ek43CenterX + 0.0769f, 0.2375f, Ek43FrontZ + 0.271f);
        /// <summary>出粉口（刻度盤下方的不鏽鋼滑槽的下端），和接粉杯的位置（正下方：底座凹槽裡的托盤上）。</summary>
        public static readonly Vector3 Ek43Spout = new Vector3(Ek43CenterX, 0.30f, Ek43FrontZ + 0.082f);
        public static readonly Vector3 CatchCupSpot = new Vector3(Ek43CenterX, 0.004f, Ek43FrontZ + 0.082f);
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
