using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 公寓電梯的尺寸與配置（地點 apartment_elevator、apartment_elevator_stuck：兩個變體的幾何完全相同）。
    /// 參考日本中高層公寓常見的乘客用電梯：2 片側開門、操作盤在門邊的袖壁上、左右側壁有扶手。
    /// 只取尺寸，不使用真實製造商的名稱、標誌或配色。
    /// 每個數字都註明來源：「推估」是沒有找到可靠來源；「未查證」是常見的數字，但這次沒有查到出處。
    /// 座標：車廂（かご）內部的中心在原點，地板 y = 0；X 是寬（間口），Z 是深（奧行），門在 −Z 那一面。
    /// 注意左右：從車廂裡面向門看（面向 −Z）時，+X 在左手邊、−X 在右手邊。
    /// </summary>
    public static class ApartmentElevatorSpec
    {
        // ---- 車廂 ----

        /// <summary>車廂內寬（間口）1.40 公尺：使用者指定約 1.4 m；JIS 的 9 人乘、11 人乘都是這個間口（未查證）。</summary>
        public const float InteriorWidth = 1.40f;
        public const float HalfWidth = InteriorWidth / 2f;
        /// <summary>
        /// 車廂內深（奧行）1.35 公尺：使用者指定約 1.35 m。長野縣的福祉のまちづくり資料寫：車廂深 135 cm 是 JIS 11 人乘的深度，
        /// 所以這個大小其實是 11 人乘（750 kg）的等級（面積換算見 <see cref="MinimumRatedLoadKg"/>）；
        /// 真正的 9 人乘（600 kg）約 1.40 × 1.10（未查證）。遊戲裡不顯示定員；選 1.35 是因為女主角的走路範圍（半徑 0.35 m）
        /// 在深 1.10 的車廂裡幾乎沒有空間。要改成 9 人乘，只改這一行。
        /// </summary>
        public const float InteriorDepth = 1.35f;
        public const float HalfDepth = InteriorDepth / 2f;
        /// <summary>天花板高度 2.30 公尺：使用者指定（乘客用電梯常見 2,300 mm，未查證）。</summary>
        public const float CeilingHeight = 2.30f;
        /// <summary>車廂壁板的厚度（含裝修，推估）。</summary>
        public const float WallThickness = 0.04f;
        /// <summary>腳踢板（幅木）高度（推估）。</summary>
        public const float KickPlateHeight = 0.10f;

        // ---- 門（2 片側開：兩片門板一起往寬袖壁那一側收） ----

        /// <summary>出入口寬 0.80 公尺（9 人乘、11 人乘電梯的常見值，未查證）。</summary>
        public const float DoorWidth = 0.80f;
        /// <summary>出入口高 2.00 公尺（推估：常見 2,000–2,100 mm）。</summary>
        public const float DoorHeight = 2.00f;
        /// <summary>
        /// 門關起來那一側（−X）的窄袖壁（推估）。2 片側開門打開時，兩片門板疊在另一側寬袖壁的後面，
        /// 所以寬袖壁至少要有一片門板寬（約 0.42 m），剩下的才是窄袖壁。
        /// </summary>
        public const float NarrowJambWidth = 0.15f;
        /// <summary>放操作盤的寬袖壁（+X）：內寬扣掉出入口和窄袖壁。</summary>
        public const float WideJambWidth = InteriorWidth - DoorWidth - NarrowJambWidth;
        /// <summary>出入口中心的 x。</summary>
        public const float DoorCenterX = -HalfWidth + NarrowJambWidth + DoorWidth / 2f;
        public const float DoorLeftX = DoorCenterX - DoorWidth / 2f;
        public const float DoorRightX = DoorCenterX + DoorWidth / 2f;
        public const float DoorLeafThickness = 0.025f;
        /// <summary>車廂門檻（敷居）的深度（推估）。</summary>
        public const float SillDepth = 0.07f;

        // ---- 操作盤（寬袖壁上，直立式） ----

        /// <summary>操作盤中心的 x：寬袖壁的正中間。</summary>
        public const float PanelCenterX = HalfWidth - WideJambWidth / 2f;
        public const float PanelWidth = 0.17f;
        /// <summary>操作盤下緣、上緣（推估：按鈕集中在 1.0–1.45 m，站著、坐輪椅都按得到）。</summary>
        public const float PanelBottom = 0.88f;
        public const float PanelTop = 1.56f;
        public const float PanelThickness = 0.006f;
        public const float ButtonDiameter = 0.034f;
        public const float ButtonDepth = 0.010f;
        public const int FloorCount = 8;
        /// <summary>樓層按鈕：兩欄（左欄單數、右欄雙數，從下往上），最下面一排的高度與排距（推估）。</summary>
        public const float FloorButtonBottomRowY = 1.225f;
        public const float ButtonRowPitch = 0.06f;
        /// <summary>兩欄按鈕中心離操作盤中線的距離。</summary>
        public const float ButtonColumnOffset = 0.034f;
        /// <summary>開門鈕、關門鈕那一排的高度（左開、右關）。</summary>
        public const float OpenCloseRowY = 1.135f;
        /// <summary>對講機（非常呼叫）按鈕那一排的高度：按鈕在左欄、喇叭孔在右欄。</summary>
        public const float IntercomRowY = 1.01f;
        /// <summary>操作盤上方的小樓層顯示（和門上方的顯示同步）。</summary>
        public const float PanelDisplayY = 1.49f;

        // ---- 門上方的樓層顯示 ----

        public const float IndicatorY = 2.15f;
        /// <summary>
        /// 一般搭乘時顯示的樓層：往上，經過 3 樓（他住 5 樓，見 <see cref="HisRoomSpec.HomeFloor"/>）。
        /// 受困時顯示一條橫槓。
        /// </summary>
        public const int RidingFloor = 3;

        // ---- 扶手（左右側壁） ----

        /// <summary>扶手中心高度（推估：車廂扶手常見 800–850 mm）。</summary>
        public const float HandrailHeight = 0.80f;
        public const float HandrailRadius = 0.016f;
        /// <summary>扶手中心離側壁多遠（推估）。最突出的地方離牆 7.1 公分，可走範圍的邊界（0.22 m）再扣掉頭的半徑 0.12 m 還有 2.9 公分。</summary>
        public const float HandrailOffset = 0.055f;
        public const float HandrailFromZ = -0.36f;
        public const float HandrailToZ = 0.50f;

        // ---- 天花板 ----

        /// <summary>天花板中央的燈板（壓克力擴散板）大小（推估）。</summary>
        public const float LightPanelWidth = 0.84f;
        public const float LightPanelDepth = 0.70f;
        /// <summary>停電燈（緊急照明）：天花板前方、門的正上方附近。</summary>
        public static readonly Vector3 EmergencyLightPosition = new Vector3(DoorCenterX, CeilingHeight, -HalfDepth + 0.14f);

        // ---- 可走範圍、出生點 ----

        /// <summary>玩家中心和車廂壁保持的距離（使用者指定約 0.2–0.25 m）。</summary>
        public const float WalkableMargin = 0.22f;
        public const float WalkableHalfWidth = HalfWidth - WalkableMargin;
        public const float WalkableHalfDepth = HalfDepth - WalkableMargin;
        /// <summary>出生點離可走範圍的邊界多留一點，避免剛好壓在邊界上。</summary>
        public const float SpawnInset = 0.01f;

        /// <summary>start：門內、靠窄袖壁那一側的角落（仍在出入口的寬度內），面向車廂裡面（+Z）。</summary>
        public static readonly Vector3 StartSpot = new Vector3(-WalkableHalfWidth + SpawnInset, 0f, -WalkableHalfDepth + SpawnInset);
        public const float StartYaw = 0f;
        /// <summary>
        /// heroine_ride：對角（後方、操作盤那一側），面向門。和 start 拉到可走範圍允許的最遠
        /// （對角線約 1.30 m；她的中心離兩面牆各 0.23 m，肩膀剛好不碰牆）。
        /// </summary>
        public static readonly Vector3 HeroineRideSpot = new Vector3(WalkableHalfWidth - SpawnInset, 0f, WalkableHalfDepth - SpawnInset);
        public const float HeroineRideYaw = 180f;

        public static RectWalkableArea CreateWalkable()
        {
            return new RectWalkableArea().AddArea(-WalkableHalfWidth, WalkableHalfWidth, -WalkableHalfDepth, WalkableHalfDepth);
        }

        /// <summary>按鈕中心的 z（操作盤面再往外半個按鈕厚）。</summary>
        public const float ButtonCenterZ = -HalfDepth + PanelThickness + ButtonDepth / 2f;

        /// <summary>第 floor 樓（1–8）按鈕的中心。左欄（+X，從裡面看是左手邊）單數、右欄雙數，從下往上。</summary>
        public static Vector3 FloorButtonCenter(int floor)
        {
            int row = (floor - 1) / 2;
            bool odd = floor % 2 == 1;
            float x = PanelCenterX + (odd ? ButtonColumnOffset : -ButtonColumnOffset);
            return new Vector3(x, FloorButtonBottomRowY + row * ButtonRowPitch, ButtonCenterZ);
        }

        public static Vector3 OpenButtonCenter => new Vector3(PanelCenterX + ButtonColumnOffset, OpenCloseRowY, ButtonCenterZ);
        public static Vector3 CloseButtonCenter => new Vector3(PanelCenterX - ButtonColumnOffset, OpenCloseRowY, ButtonCenterZ);
        public static Vector3 IntercomButtonCenter => new Vector3(PanelCenterX + ButtonColumnOffset, IntercomRowY, ButtonCenterZ);

        /// <summary>
        /// 建築基準法施行令第 129 條之 5 的積載荷重下限（換成公斤，÷ 9.8；條文這次沒有查到，未查證）。床面積 A（m²）：
        /// A ≤ 1.5：每 m² 3,600 N；1.5 &lt; A ≤ 3：(A − 1.5) × 4,900 + 5,400 N；A &gt; 3：(A − 3) × 5,900 + 13,000 N。
        /// 定員 = 積載量 ÷ 65 kg（未查證）。1.40 × 1.35 = 1.89 m² → 至少約 746 kg → 750 kg、11 人乘，
        /// 和長野縣資料「深 135 cm 是 11 人乘」的結論一致（見 <see cref="InteriorDepth"/>）。
        /// </summary>
        public static float MinimumRatedLoadKg(float floorArea)
        {
            float newtons;
            if (floorArea <= 1.5f) newtons = floorArea * 3600f;
            else if (floorArea <= 3f) newtons = (floorArea - 1.5f) * 4900f + 5400f;
            else newtons = (floorArea - 3f) * 5900f + 13000f;
            return newtons / 9.8f;
        }
    }
}
