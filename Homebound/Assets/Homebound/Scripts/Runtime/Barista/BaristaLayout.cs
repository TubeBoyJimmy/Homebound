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
        /// <summary>
        /// 刻度的數字顯示（實機沒有：放在立柱正面的下段，操作者看得到、不擋正面的輪廓）。
        /// 第八批 bar1：接粉杯改成夾在出粉口、懸空掛著，原本 0.17 的高度會被杯子擋住，往下移到 0.115（從站著的眼睛看過去在杯子下面）。
        /// </summary>
        public static readonly Vector3 Ek43Display = new Vector3(Ek43CenterX, 0.115f, Ek43FrontZ + 0.1495f);
        /// <summary>開關：立柱右側（+X）面上的兩顆圓形按鈕，原點在兩顆按鈕中間、按鈕的面上。</summary>
        public static readonly Vector3 Ek43Switch = new Vector3(Ek43CenterX + 0.0769f, 0.2375f, Ek43FrontZ + 0.271f);
        /// <summary>出粉口（刻度盤下方的不鏽鋼滑槽的下端）。</summary>
        public static readonly Vector3 Ek43Spout = new Vector3(Ek43CenterX, 0.30f, Ek43FrontZ + 0.082f);
        /// <summary>
        /// 接粉杯的位置（杯底的中心）：第八批 bar1 照使用者的話（2026-12-10 第 3 點）改成<b>夾在出粉口</b>——
        /// 出粉口左邊那片有彈簧的夾片（原本是夾咖啡袋的）把杯子夾在滑槽上，滑槽伸進杯口 <see cref="CatchCupSpoutInside"/>；
        /// 杯子懸空掛著，底座凹槽裡的托盤留著當外觀。（以前是 y = 0.004，放在托盤上。）
        /// </summary>
        public const float CatchCupSpoutInside = 0.012f;
        public static readonly Vector3 CatchCupSpot = new Vector3(Ek43CenterX, 0.30f + CatchCupSpoutInside - CatchCupHeight, Ek43FrontZ + 0.082f);
        /// <summary>底座凹槽裡托盤的盤面高度（以前接粉杯放在這裡，現在只是外觀）。</summary>
        public const float Ek43TrayY = 0.004f;
        /// <summary>夾片的轉軸（夾片頂端，橫板下面、滑槽左邊）：沒夾杯子時夾片貼著滑槽，夾著杯子時往外轉 <see cref="Ek43ClampOpenDegrees"/> 度壓住杯子的外壁。</summary>
        public static readonly Vector3 Ek43ClampPivot = new Vector3(Ek43CenterX - 0.040f, 0.392f, Ek43FrontZ + 0.070f);
        public const float Ek43ClampOpenDegrees = 15f;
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

        // ---- Leva 頂上的溫杯格柵（第八批 bar1，使用者第 4 點）：卡布杯、拿鐵杯、濃縮杯都是真的拿得起來的杯子 ----
        // 格柵的範圍（RefinedEspressoLeva.CupWarmer）：x 1.915–2.585、z 0.254–0.468、頂面 y = LevaBodyTopY + 0.008。
        // 前排（離操作的人近）放卡布杯和拿鐵杯，後排放 Leva 用的濃縮杯；其餘的空位是合併網格的擺設杯（倒扣、疊著），不擋這幾個位置。

        /// <summary>Leva 溫杯格柵的頂面（杯子放在這裡）。</summary>
        public const float LevaCupWarmerY = LevaBodyTopY + 0.008f;
        /// <summary>Leva 用的濃縮杯（和 Strada 頂上的同一種）。</summary>
        public const int LevaCupCount = 2;
        public static Vector3 LevaCupHome(int index) => new Vector3(2.33f + 0.09f * index, LevaCupWarmerY, 0.430f);
        /// <summary>
        /// 卡布奇諾杯（連杯碟）：170 ml、杯口直徑約 9 公分、杯高 6.5 公分（鬱金香形）＋杯碟 0.8 公分＝放到沖煮頭下面的高度 7.3 公分（設計 §2.2）。
        /// 杯碟直徑 14 公分。名稱 <c>CappuccinoCupHome(i)</c> 是設計和第二段約好的。
        /// </summary>
        public const int CappuccinoCupCount = 2;
        public static Vector3 CappuccinoCupHome(int index) => new Vector3(2.015f + 0.15f * index, LevaCupWarmerY, 0.330f);
        public const float CappuccinoCupRadius = 0.045f;
        public const float CappuccinoCupOnlyHeight = 0.065f;
        public const float CappuccinoSaucerRadius = 0.070f;
        public const float CappuccinoSaucerHeight = 0.008f;
        public const float CappuccinoCupHeight = CappuccinoCupOnlyHeight + CappuccinoSaucerHeight;
        public const float CappuccinoCupCapacityG = 170f;
        /// <summary>拿鐵杯：280 ml、寬口的碗形、口徑約 10.5 公分、高 7.2 公分（沖煮頭下面只放得下 7.5 公分；設計 §2.2）。</summary>
        public const int LatteCupCount = 2;
        public static Vector3 LatteCupHome(int index) => new Vector3(2.310f + 0.13f * index, LevaCupWarmerY, 0.330f);
        public const float LatteCupRadius = 0.0525f;
        public const float LatteCupHeight = 0.072f;
        public const float LatteCupCapacityG = 280f;

        // ---- 濾紙（第八批 bar1，使用者第 7 點）：一疊濾紙 → 折 → 放進濾杯 → 沖完連粉拿起來丟進濾紙桶 ----

        /// <summary>濾紙放在濾杯裡時，濾紙（物件的原點）的位置：濾杯杯口的中心。濾紙比杯口高出 <see cref="FilterAboveRim"/>（真的 V60 濾紙就是這樣）。</summary>
        public static readonly Vector3 DripperFilterSpot = new Vector3(PourOverCenterX, DripperRimY, 0.27f);
        public const float FilterAboveRim = 0.018f;
        /// <summary>一疊濾紙（手沖架的左邊、馬克杯的後面）：底座的中心、底座的高度；最上面那一張（拿得起來的那一張）的原點在底座上面。</summary>
        public static readonly Vector3 FilterStackBase = new Vector3(2.785f, 0f, 0.400f);
        public const float FilterStackHeight = 0.016f;
        public static Vector3 FilterStackTop => FilterStackBase + Vector3.up * FilterStackHeight;
        /// <summary>攤平的濾紙（扇形）的大小：寬（左右）、深（前後）。</summary>
        public const float FilterFlatWidth = 0.115f;
        public const float FilterFlatDepth = 0.090f;
        /// <summary>
        /// 濾紙桶（手沖區的左後方、Leva 的右邊、那一疊濾紙的後面）：底的中心、半徑、高。丟濾紙的放置點在桶口。
        /// 不放在手沖區的右後方：一日店長收工的鈴在那裡（E14BarShift.BellPosition），桶子會擋住準心。
        /// </summary>
        public static readonly Vector3 FilterBin = new Vector3(2.730f, 0f, 0.610f);
        public const float FilterBinRadius = 0.055f;
        public const float FilterBinHeight = 0.120f;

        // ---- 擦粉碗的乾毛巾（第八批 bar1，使用者第 8 點）：摺好放在填壓墊和敲渣桶之間（敲完轉身就擦得到） ----

        public static readonly Vector3 TowelHome = new Vector3(1.030f, 0f, 0.312f);
        public static readonly Vector3 TowelSize = new Vector3(0.150f, 0.022f, 0.090f);

        // ---- 第二段會用到、這一段先擺的（外觀）：奶缸和它的橡膠墊、擦蒸氣管的濕毛巾（Strada 的右邊蒸氣管旁、沖煮頭和磨豆機之間） ----

        public static readonly Vector3 PitcherHome = new Vector3(0.880f, 0.004f, 0.420f);
        public const float PitcherRadius = 0.040f;
        public const float PitcherHeight = 0.100f;
        /// <summary>奶缸內側的底比原點（壺底的外側）高多少。</summary>
        public const float PitcherFloorY = 0.003f;
        public static readonly Vector3 SteamTowelHome = new Vector3(0.880f, 0f, 0.565f);
        /// <summary>擦蒸氣管的濕毛巾（摺小一點）的大小。</summary>
        public static readonly Vector3 SteamTowelSize = new Vector3(0.070f, 0.022f, 0.105f);

        // ---- 吧台第二輪 B 段：蒸氣管、蒸氣閥、熱水出水管（位置照兩台的精修外觀，外觀也讀這裡的數字） ----

        /// <summary>兩台蒸氣管的管口（噴嘴的尖端）都在這個高度：離滴水盤 8.9 公分，奶缸放得進去。</summary>
        public const float SteamTipY = 0.234f;
        /// <summary>Strada 的蒸氣管：離機器中線多遠、管口在哪個 z。</summary>
        public const float StradaWandOffsetX = 0.312f;
        public const float StradaWandTipZ = StradaTrayFrontZ + 0.075f;
        /// <summary>
        /// Leva 的蒸氣管：離機器中線多遠、管口在哪個 z。第二段把管口抬高到和 Strada 一樣（照片量的管口離滴水盤只有 1 公分多，奶缸放不進去；
        /// 真的 Leva X 的蒸氣管可以往外撥，這裡先簡化成短一點）。
        /// </summary>
        public const float LevaWandOffsetX = 0.361f;
        public const float LevaWandTipZ = LevaTrayFrontZ + 0.140f;
        /// <summary>四支蒸氣管的管口：0 Strada 左、1 Strada 右、2 Leva 左、3 Leva 右。</summary>
        public static Vector3 SteamTip(int index)
        {
            switch (index)
            {
                case 0: return new Vector3(StradaCenterX - StradaWandOffsetX, SteamTipY, StradaWandTipZ);
                case 1: return new Vector3(StradaCenterX + StradaWandOffsetX, SteamTipY, StradaWandTipZ);
                case 2: return new Vector3(LevaCenterX - LevaWandOffsetX, SteamTipY, LevaWandTipZ);
                default: return new Vector3(LevaCenterX + LevaWandOffsetX, SteamTipY, LevaWandTipZ);
            }
        }
        public const int SteamWandCount = 4;

        /// <summary>Strada 頂上兩角的翼形蒸氣撥片：轉軸（撥片根部的小軸座）和握點（撥片的中心，相對於轉軸）。撥片在頂面上水平地轉。</summary>
        public static Vector3 StradaSteamWingPivot(float side) => new Vector3(StradaCenterX + side * 0.320f, 0.4215f, StradaTrayFrontZ + 0.271f);
        public static Vector3 StradaSteamWingHandle(float side) => new Vector3(side * 0.046f, 0f, 0f);
        /// <summary>Leva 頂面兩端的蒸氣撥桿：轉軸（鍍鉻支架的根部）和握點（黑色橫向圓柱握把的中心，相對於轉軸）。往操作的人那邊扳就是開。</summary>
        public static Vector3 LevaSteamLeverPivot(float side) => new Vector3(LevaCenterX + side * 0.288f, LevaBodyTopY, LevaTrayFrontZ + 0.248f);
        public static Vector3 LevaSteamLeverHandle(float side) => new Vector3(side * 0.0505f, 0.042f, -0.012f);

        /// <summary>熱水出水管的出水口（Strada 在右邊、Leva 在右邊）和放杯子的位置（出水口正下方的滴水盤）。</summary>
        public static readonly Vector3 StradaHotWaterOutlet = new Vector3(StradaCenterX + 0.262f, 0.268f, StradaTrayFrontZ + 0.172f);
        public static readonly Vector3 LevaHotWaterOutlet = new Vector3(LevaCenterX + 0.278f, 0.240f, LevaBodyFrontZ - 0.040f);
        /// <summary>熱水的旋鈕：Strada 正面右側的黑色小旋鈕、Leva 正面右邊沖煮頭和出水管之間的旋鈕（都朝著操作的人，繞 −Z 轉）。</summary>
        public static readonly Vector3 StradaHotWaterKnob = new Vector3(StradaCenterX + 0.350f, 0.386f, StradaBodyFrontZ - 0.019f);
        public static readonly Vector3 LevaHotWaterKnob = new Vector3(LevaCenterX + 0.218f, 0.305f, LevaBodyFrontZ - 0.012f);

        // ---- 吧台第二輪：杯碟（使用者 2026-12-10 18:55：「盤子也不放在咖啡機上」）——一疊放在出杯的位置旁邊，卡布杯放到出杯的位置時自動墊一個 ----

        public static readonly Vector3 SaucerStack = new Vector3(2.860f, 0f, 0.645f);
        public const int SaucerStackCount = 4;
        /// <summary>寬口杯子（拿鐵杯、卡布杯）的液面：杯子內側最低、最高處的半徑（液面跟著變寬）。</summary>
        public const float LatteSurfaceBottomRadius = 0.028f;
        public const float LatteSurfaceTopRadius = 0.047f;
        public const float CappuccinoSurfaceBottomRadius = 0.022f;
        public const float CappuccinoSurfaceTopRadius = 0.040f;

        // ---- 吧台第二輪：後櫃（咖啡廳的座標換算成吧台座標；在咖啡廳以外搭的吧台，這些也在同樣的相對位置） ----

        /// <summary>咖啡廳的座標 → 吧台座標（吧台在咖啡廳裡的原點和朝向，CafeSpec.BarOrigin、BarYaw）。</summary>
        public static Vector3 FromCafe(Vector3 cafe) => Quaternion.Inverse(Homebound.Runtime.Locations.CafeSpec.BarRotation) * (cafe - Homebound.Runtime.Locations.CafeSpec.BarOrigin);

        /// <summary>
        /// 牛奶冰箱的門：鉸鏈在右邊（往 Leva 那一側；打開時門的內側朝 Strada 那一邊、朝著工作走道），門從鉸鏈往左（−X）伸出去，往工作走道（+Z）開。
        /// 原點在鉸鏈上、門的高度中間。
        /// </summary>
        public static Vector3 FridgeHinge
        {
            get
            {
                Vector3 door = FromCafe(Homebound.Runtime.Locations.CafeSpec.MilkFridgeDoor);
                // 門板的中間（bar1 畫的門板比門面往外 0.7 公分）
                return door + new Vector3(Homebound.Runtime.Locations.CafeSpec.MilkFridgeDoorWidth / 2f, 0f, 0.007f);
            }
        }
        public static float FridgeDoorWidth => Homebound.Runtime.Locations.CafeSpec.MilkFridgeDoorWidth;
        public static float FridgeDoorHeight => Homebound.Runtime.Locations.CafeSpec.MilkFridgeDoorHeight;
        /// <summary>門板的厚度（不鏽鋼的門）；把手離門板多遠、在多高（離門的中間）。</summary>
        public const float FridgeDoorThickness = 0.026f;
        /// <summary>門內側的門架：兩瓶牛奶（門的座標：鉸鏈在原點、門往 −X、門內側往 −Z）。</summary>
        public static Vector3 FridgeBottleSpot(int index) => new Vector3(-0.15f - 0.14f * index, 0.02f, -FridgeDoorThickness / 2f - 0.055f);
        public const float MilkBottleRadius = 0.042f;
        public const float MilkBottleHeight = 0.22f;
        public const int MilkBottleCount = 2;

        /// <summary>可可粉罐（罐底的中心）和它的大小；量匙、攪拌匙放的位置（後櫃，糖罐旁邊的小盤上）。</summary>
        public static Vector3 CocoaCanister => FromCafe(Homebound.Runtime.Locations.CafeSpec.CocoaCanister);
        public const float CocoaCanisterRadius = 0.058f;
        public const float CocoaCanisterHeight = 0.176f;
        // 小盤（吧台座標 x ±0.08、z ±0.05）上：量匙的碗在右前、握柄往左（放置點轉 90 度）；攪拌匙在後面那一排、平放（兩支不重疊）
        public static Vector3 CocoaScoopHome => FromCafe(Homebound.Runtime.Locations.CafeSpec.CocoaSpoons) + new Vector3(0.045f, 0.012f, 0.025f);
        public static Vector3 StirSpoonHome => FromCafe(Homebound.Runtime.Locations.CafeSpec.CocoaSpoons) + new Vector3(-0.065f, 0.011f, -0.025f);

        // ---- 店長的筆記（順序指引的立牌，第八批 bar1）：兩個擺的位置，照這一杯是哪一台換 ----

        /// <summary>Strada 那一杯：E80S 的後面、敲渣桶的右後方（從 Strada、填壓區都看得到）。</summary>
        public static readonly Vector3 GuideStandStrada = new Vector3(1.200f, 0f, 0.625f);
        /// <summary>
        /// Leva 和手沖：吧台最右邊的後角（收工的鈴的後面，不擋它）。吧台第二輪：筆記本放大了（字在手臂的距離看得清楚），
        /// 往左、往前挪一點：右邊不超出檯面（3.30）、後面不超出檯面的邊（0.72）、前面不碰到鈴（鈴的後緣 0.625）。
        /// </summary>
        public static readonly Vector3 GuideStandRight = new Vector3(3.160f, 0f, 0.655f);
        /// <summary>立牌（攤開的筆記本）的寬、高（斜靠在架子上）和往後仰的角度。吧台第二輪：18 × 13 → 24 × 16 公分（字放大）。</summary>
        public const float GuideStandWidth = 0.240f;
        public const float GuideStandHeight = 0.160f;
        public const float GuideStandTilt = 28f;
        /// <summary>筆記本的頁面（左下角）在架子原點的哪裡：頁面從這裡往上、往後仰。</summary>
        public static readonly Vector3 GuidePageOrigin = new Vector3(0f, 0.012f, -0.012f);
        public const float BeanCupRadius = 0.035f;
        public const float BeanCupHeight = 0.06f;
        public const float CatchCupRadius = 0.04f;
        public const float CatchCupHeight = 0.07f;

        /// <summary>整個吧台沿著 X 的長度（到手沖區的尾端）。</summary>
        public const float Length = 3.30f;
    }
}
