using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 他的住處（地點 his_room）的尺寸與配置：日本常見的 1K 公寓（玄關、走廊兼廚房、浴室和廁所分開、約 8 帖的主房間、陽台），
    /// 30 歲上班族一個人住，整齊、簡單。數字後面註明來源；「推估」是沒有找到可靠來源，「未查證」是常見的數字但這次沒查到出處。
    /// 座標：玄關門那一面牆的室內面是 z = 0，往陽台是 +Z；住戶的中線是 x = 0；地板 y = 0（玄關只換材質，不做高低差）。
    /// 家具的佔地（<see cref="Footprint"/>）同時決定碰撞體和可走範圍要扣掉的長方形，兩者不會對不上。
    /// </summary>
    public static class HisRoomSpec
    {
        /// <summary>他住幾樓（窗外夜景的高度、電梯的樓層用；推估的情境）。</summary>
        public const int HomeFloor = 5;

        // ---- 住戶 ----

        /// <summary>
        /// 住戶的室內淨寬 3.05 公尺（推估：1K 常見 2.7–3.3 m）。由主房間最窄的橫切面算出來：
        /// 沙發 0.78 + 坐下站起的空間 0.52 + 矮桌 0.45 + 走道 0.90 + 電視櫃 0.40 = 3.05（見 <see cref="SofaRowWidth"/>）。
        /// </summary>
        public const float UnitWidth = 3.05f;
        public const float HalfWidth = UnitWidth / 2f;
        /// <summary>天花板高度 2.40 公尺（推估：公寓常見 2,400–2,500 mm）。</summary>
        public const float CeilingHeight = 2.40f;
        /// <summary>外牆、戶與戶之間的牆（推估）。</summary>
        public const float OuterWallThickness = 0.15f;
        /// <summary>室內隔間牆（推估）。</summary>
        public const float InnerWallThickness = 0.10f;

        // ---- z 方向：玄關 → 走廊兼廚房 → 主房間 → 陽台 ----

        public const float FrontWallZ = 0f;
        /// <summary>玄關（磁磚）的深度（推估）。</summary>
        public const float GenkanDepth = 0.90f;
        /// <summary>玄關和地板交界的木條（框，和地板齊平）。</summary>
        public const float StepEdgeDepth = 0.05f;
        public const float FlooringStartZ = GenkanDepth + StepEdgeDepth;
        /// <summary>走廊和主房間之間的隔間牆（走廊那一面）。</summary>
        public const float PartitionZ = 3.30f;
        public const float RoomNearZ = PartitionZ + InnerWallThickness;
        /// <summary>陽台那一面牆的室內面。</summary>
        public const float RoomFarZ = 7.85f;
        public const float RoomDepth = RoomFarZ - RoomNearZ;

        // ---- x 方向 ----

        /// <summary>浴室、廁所那一側（−X）的隔間牆，面向走廊的那一面。浴室、廁所在牆的另一邊（門關著，裡面不做）。</summary>
        public const float CorridorWallX = -0.075f;

        // ---- 門窗 ----

        public const float DoorHeight = 2.00f;
        /// <summary>玄關門（鋼製、往外開）：寬 0.80 公尺（推估）。</summary>
        public const float FrontDoorLeftX = 0.10f;
        public const float FrontDoorRightX = 0.90f;
        /// <summary>走廊到主房間的門洞（寬 0.75 m，推估）：左邊和走廊的牆對齊。拉門開著，門板收在房間那一側的牆前面。</summary>
        public const float RoomDoorLeftX = CorridorWallX;
        public const float RoomDoorRightX = CorridorWallX + 0.75f;
        /// <summary>廁所門、浴室（洗臉更衣室）門的範圍（走廊左側的牆上，推估）。</summary>
        public const float ToiletDoorFromZ = 1.10f;
        public const float ToiletDoorToZ = 1.80f;
        public const float BathDoorFromZ = 2.35f;
        public const float BathDoorToZ = 3.10f;
        /// <summary>
        /// 陽台的落地窗（掃き出し窓，2 片橫拉）：寬 1.65、高 2.00 公尺（推估：常見規格約 W 1,690 × H 2,030）。
        /// 往 +X 偏一點，讓出左邊的床頭。
        /// </summary>
        public const float WindowLeftX = -0.425f;
        public const float WindowRightX = 1.225f;
        public const float WindowHeight = 2.00f;

        // ---- 陽台 ----

        public const float BalconyNearZ = RoomFarZ + OuterWallThickness;
        /// <summary>陽台深度（推估：常見 1.0–1.5 m）。</summary>
        public const float BalconyDepth = 1.20f;
        /// <summary>陽台地板比室內低（防水的高低差，推估）。</summary>
        public const float BalconyFloorY = -0.20f;
        /// <summary>扶手高度 1.10 公尺（建築基準法施行令第 126 條：2 樓以上的陽台扶手 1.1 m 以上；條文這次沒有查到，未查證）。</summary>
        public const float RailingHeight = 1.10f;
        /// <summary>上一層陽台底面的高度（推估：樓高約 2.9 m）。</summary>
        public const float BalconyCeilingY = 2.55f;

        // ---- 家具（佔地：x、z 範圍，高度，和可走範圍之間要留的距離） ----

        /// <summary>可走範圍和家具之間一般留的距離（使用者指定 0.15–0.2 m）。</summary>
        public const float DefaultClearance = 0.18f;
        /// <summary>沙發和矮桌之間（坐下、站起的地方）留得少一點，兩個座位站起來的位置才放得進去。</summary>
        public const float SeatingClearance = 0.15f;
        /// <summary>玩家中心和牆保持的距離（窗簾那一面多留一點，避免鏡頭插進窗簾）。</summary>
        public const float WallMargin = 0.20f;
        public const float CurtainWallMargin = 0.25f;
        /// <summary>門洞兩側的門框留的距離（頭的半徑 0.12 m 再加 3 公分）。</summary>
        public const float DoorwayMargin = 0.15f;

        /// <summary>家具在地板上佔的長方形（x、z 範圍）、高度、和可走範圍之間要留的距離。</summary>
        public readonly struct Footprint
        {
            public readonly string Name;
            public readonly float XMin;
            public readonly float XMax;
            public readonly float ZMin;
            public readonly float ZMax;
            public readonly float Height;
            public readonly float Clearance;

            public Footprint(string name, float xMin, float xMax, float zMin, float zMax, float height, float clearance = DefaultClearance)
            {
                Name = name;
                XMin = xMin;
                XMax = xMax;
                ZMin = zMin;
                ZMax = zMax;
                Height = height;
                Clearance = clearance;
            }

            public float Width => XMax - XMin;
            public float Depth => ZMax - ZMin;
            public Vector3 Center => new Vector3((XMin + XMax) / 2f, Height / 2f, (ZMin + ZMax) / 2f);
            public Vector3 Size => new Vector3(Width, Height, Depth);

            /// <summary>可走範圍要扣掉的長方形（往外加上 <see cref="Clearance"/>）。</summary>
            public Rect Blocked => Rect.MinMaxRect(XMin - Clearance, ZMin - Clearance, XMax + Clearance, ZMax + Clearance);
        }

        /// <summary>鞋櫃（玄關右側，推估：寬 0.85、深 0.35、高 0.95）。</summary>
        public static readonly Footprint ShoeCabinet = new Footprint("鞋櫃", 1.175f, HalfWidth, 0.05f, 0.90f, 0.95f);
        /// <summary>流理台：水槽＋2 口 IH，長 1.60、深 0.60、高 0.85（高度 850 mm 是常見規格，未查證；其他推估）。</summary>
        public static readonly Footprint KitchenCounter = new Footprint("流理台", 0.925f, HalfWidth, 1.05f, 2.65f, 0.85f);
        /// <summary>單身用的小冰箱（約 140 公升：寬 0.52、深 0.58、高 1.20，推估），上面放微波爐（高 0.26）。</summary>
        public static readonly Footprint Fridge = new Footprint("冰箱", 0.945f, HalfWidth, 2.70f, 3.22f, 1.46f);
        /// <summary>主房間右前方的衣櫥（嵌在牆裡，摺疊門，推估：寬 0.70、深 0.60）。</summary>
        public static readonly Footprint Closet = new Footprint("衣櫥", 0.825f, HalfWidth, RoomNearZ, 4.00f, CeilingHeight);
        /// <summary>書櫃（寬 0.70、深 0.30、高 1.80，推估）。</summary>
        public static readonly Footprint Bookshelf = new Footprint("書櫃", -HalfWidth, -1.225f, 3.60f, 4.30f, 1.80f);
        /// <summary>
        /// 兩人座沙發（寬 1.30、深 0.78，推估；座面高 <see cref="SofaSeatHeight"/>、靠背高 <see cref="SofaBackHeight"/>），靠左牆、面向電視（+X）。
        /// </summary>
        public static readonly Footprint Sofa = new Footprint("沙發", -HalfWidth, -0.745f, 4.50f, 5.80f, SofaBackHeight, SeatingClearance);
        /// <summary>矮桌（0.80 × 0.45、高 0.36，推估），在沙發和電視之間。</summary>
        public static readonly Footprint LowTable = new Footprint("矮桌", -0.225f, 0.225f, 4.75f, 5.55f, 0.36f, SeatingClearance);
        /// <summary>電視櫃（寬 1.20、深 0.40、高 0.40，推估）和 40 吋電視（頂端 1.02 m）。</summary>
        public static readonly Footprint TvBoard = new Footprint("電視櫃", 1.125f, HalfWidth, 4.55f, 5.75f, 1.02f);
        /// <summary>單人床（床墊 0.97 × 1.95 m，日本的單人床規格，未查證；床頭板高 0.75），床頭靠窗那一面牆。</summary>
        public static readonly Footprint Bed = new Footprint("床", -1.505f, -0.535f, 5.85f, RoomFarZ - 0.02f, 0.75f);
        /// <summary>書桌（寬 1.00、深 0.55、高 0.72，推估），靠右牆、窗邊。</summary>
        public static readonly Footprint Desk = new Footprint("書桌", 0.975f, HalfWidth, 6.55f, 7.55f, 0.72f);

        /// <summary>所有長方形的家具（可走範圍扣掉它們；PlayMode 測試確認碰撞體和這張表一致）。</summary>
        public static readonly Footprint[] Furniture = { ShoeCabinet, KitchenCounter, Fridge, Closet, Bookshelf, Sofa, LowTable, TvBoard, Bed, Desk };

        /// <summary>
        /// 玄關的傘架（半徑 0.055 m，插著一把長傘，高約 0.9 m）：在玄關門和鞋櫃之間。
        /// 它就在玄關可走範圍的邊上，所以和盆栽一樣扣掉一個圓（不然鏡頭會插進傘裡）。
        /// </summary>
        public static readonly Vector3 UmbrellaStandCenter = new Vector3(1.07f, 0f, 0.15f);
        public const float UmbrellaStandRadius = 0.055f;

        /// <summary>盆栽（虎尾蘭，盆子半徑 0.14 m，葉子張開約 0.16 m）：電視櫃和書桌之間。</summary>
        public static readonly Vector3 PlantCenter = new Vector3(1.30f, 0f, 6.15f);
        public const float PlantRadius = 0.16f;

        // ---- 座位 ----

        /// <summary>沙發的座墊：深 0.56、寬 0.54、厚 0.12（推估）；兩個座位的中心 z。</summary>
        public const float SofaSeatDepth = 0.56f;
        public const float SofaSeatWidth = 0.54f;
        public const float SofaSeatThickness = 0.12f;
        /// <summary>
        /// 座面高度和電車長椅一樣（<see cref="TrainCarSpec.SeatSurfaceHeight"/>，0.46 公尺）。原本是 0.40（推估的一般沙發高度）；
        /// 2026-12-09 她第一次能坐在這裡（E13 來你家）時量到：她的坐姿是照 0.46 調的、根節點留在地板上，
        /// 座面 0.40 時臀部比座面高 7.6 公分，看起來懸空。改法是同一張沙發換長一點的椅腳（8 → 14 公分），
        /// 座墊、扶手、靠背整個往上 6 公分。R16 的低角度檢查兩個高度都做過（都通過）；之後改高度要重跑
        /// （AgentScripts/LowAngleModestyProbe.RunAllFadeForVisit）。
        /// </summary>
        public const float SofaSeatHeight = TrainCarSpec.SeatSurfaceHeight;
        /// <summary>椅腳的高度（原本 0.08；座面從 0.40 改成 0.46 時加長）。</summary>
        public const float SofaLegHeight = 0.14f;
        /// <summary>扶手頂端比座面高 0.18、靠背的骨架頂端比座面高 0.30、靠背（含靠墊）最高處比座面高 0.38（推估）。</summary>
        public const float SofaArmTop = SofaSeatHeight + 0.18f;
        public const float SofaBackFrameTop = SofaSeatHeight + 0.30f;
        public const float SofaBackHeight = SofaSeatHeight + 0.38f;
        public const float SofaArmWidth = 0.10f;
        /// <summary>沙發靠背（含靠墊）的深度：座墊從這裡開始。</summary>
        public const float SofaBackDepth = 0.20f;
        public const float SofaSeatCenterX = -HalfWidth + SofaBackDepth + SofaSeatDepth / 2f;
        public static readonly float[] SofaSeatZ = { 4.875f, 5.425f };
        /// <summary>站起來往前（+X）走多遠：落在沙發和矮桌之間的那一條可走範圍中間。</summary>
        public const float SofaStandOffset = 0.56f;
        /// <summary>
        /// 角色坐下時髖關節在座墊中心（不往後靠）。原本照電車長椅的算法靠著椅背坐（髖關節離靠背 0.13 m，座墊中心往後 0.15）；
        /// 但沙發的座墊深 0.56 公尺，比長椅（約 0.43–0.46）深很多：2026-12-09 她第一次坐這裡時量到，
        /// 她的大腿（髖到膝）只有 0.36 公尺，靠著椅背坐的話膝蓋還在座墊前緣後面 6.7 公分，小腿整個穿進沙發。
        /// 坐在座墊中間：膝蓋在沙發前緣前面約 6 公分、腳踝約 5 公分，背後留約 18 公分（那裡正好是抱枕）。
        /// 個子小的人坐深的沙發本來就不會靠到椅背。玩家坐下的位置不受影響（玩家看的是座墊中心）。
        /// </summary>
        public const float SofaHipsBackOffset = 0f;

        /// <summary>
        /// 書桌椅（旋轉辦公椅）：從書桌拉出來、轉向房間。座位面向的方向（forward）一定要朝著空地：
        /// 玩家和女主角都是「往前站起來」（SeatSpot.StandPosition、CharacterBody），面向書桌的話會站進書桌裡。
        /// </summary>
        public static readonly Vector3 ChairCenter = new Vector3(0.62f, 0f, 7.00f);
        /// <summary>椅子面向的方向（yaw，度）：朝房間中間偏入口（約西南）。</summary>
        public const float ChairYaw = 238f;
        public const float ChairSeatSize = 0.46f;
        public const float ChairSeatThickness = 0.07f;
        /// <summary>座面高 0.45 公尺（辦公椅可調，推估）。</summary>
        public const float ChairSeatHeight = 0.45f;
        public const float ChairStandOffset = 0.62f;
        public const float ChairHipsBackOffset = ChairSeatSize / 2f - 0.13f;
        /// <summary>椅子在可走範圍裡扣掉的圓：座面對角的一半 0.33 m，加上頭的半徑 0.12 m 和一點餘裕。</summary>
        public const float ChairBlockRadius = 0.47f;

        // ---- 互動、燈 ----

        /// <summary>電燈開關：主房間門洞右邊（衣櫥之前）的牆上，高 1.2 m（日本住宅開關的常見高度，未查證）。</summary>
        public static readonly Vector3 LightSwitchPosition = new Vector3(0.775f, 1.20f, RoomNearZ);
        /// <summary>主房間的吸頂燈（房間正中央）。</summary>
        public static readonly Vector3 RoomLightPosition = new Vector3(0f, CeilingHeight, (RoomNearZ + RoomFarZ) / 2f);
        /// <summary>走廊的崁燈（兩盞：玄關上方、廚房前）；即時光源只有一個，放在兩盞中間偏廚房。</summary>
        public static readonly Vector3 GenkanDownlight = new Vector3(0.50f, CeilingHeight, 0.50f);
        public static readonly Vector3 CorridorDownlight = new Vector3(0.30f, CeilingHeight, 2.20f);
        public static readonly Vector3 CorridorLightPosition = new Vector3(0.35f, CeilingHeight - 0.12f, 1.80f);

        // ---- 出生點 ----

        /// <summary>start：玄關裡（門內 0.45 m），面向房間（+Z）。</summary>
        public static readonly Vector3 StartSpot = new Vector3(0.50f, 0f, 0.45f);
        public const float StartYaw = 0f;
        /// <summary>
        /// heroine_visit：主房間入口進來左手邊、沙發和矮桌旁邊，轉向門洞（迎接走進來的玩家）。
        /// 選這裡的理由：她在這裡時（走路範圍半徑 0.35 m），從門洞經過電視前的走道仍然走得到窗邊和書桌；
        /// 沙發的座位離她 0.6 m 以上（還能坐）、站起來的位置離她 0.35 m 以上（還能站起來）。
        /// </summary>
        public static readonly Vector3 HeroineVisitSpot = new Vector3(-0.20f, 0f, 4.25f);
        public const float HeroineVisitYaw = 150f;

        // ---- 可走範圍 ----

        /// <summary>主房間的橫切面（沙發那一排）：沙發 + 站起來的空間 + 矮桌 + 走道 + 電視櫃，應該剛好等於住戶寬。</summary>
        public static float SofaRowWidth => Sofa.Width + (LowTable.XMin - Sofa.XMax) + LowTable.Width + (TvBoard.XMin - LowTable.XMax) + TvBoard.Width;

        /// <summary>
        /// 可走範圍：玄關＋走廊、門洞、主房間三塊長方形（牆內縮 <see cref="WallMargin"/>），扣掉每件家具（往外加上留的距離）、
        /// 盆栽、傘架和書桌椅（圓）。沙發和矮桌之間那一條（約 0.22 m 寬）只用來坐下、站起：北邊被床尾封住，主要的路是電視前的走道。
        /// </summary>
        public static RectWalkableArea CreateWalkable()
        {
            var area = new RectWalkableArea()
                .AddArea(CorridorWallX + WallMargin, HalfWidth - WallMargin, FrontWallZ + WallMargin, PartitionZ - WallMargin)
                .AddArea(RoomDoorLeftX + DoorwayMargin, RoomDoorRightX - DoorwayMargin, PartitionZ - 0.30f, RoomNearZ + 0.30f)
                .AddArea(-HalfWidth + WallMargin, HalfWidth - WallMargin, RoomNearZ + WallMargin, RoomFarZ - CurtainWallMargin);
            foreach (Footprint f in Furniture)
            {
                Rect b = f.Blocked;
                area.Block(b.xMin, b.xMax, b.yMin, b.yMax);
            }
            area.BlockCircle(PlantCenter, PlantRadius + DefaultClearance);
            area.BlockCircle(UmbrellaStandCenter, UmbrellaStandRadius + DefaultClearance);
            area.BlockCircle(ChairCenter, ChairBlockRadius);
            return area;
        }

        /// <summary>從 start 走到 heroine_visit 的路線（轉角的點）：玄關 → 走廊 → 門洞 → 主房間。</summary>
        public static readonly Vector3[] PathToHeroine =
        {
            StartSpot, new Vector3(0.45f, 0f, 1.00f), new Vector3(0.40f, 0f, 2.90f), new Vector3(0.30f, 0f, 3.35f),
            new Vector3(0.25f, 0f, 3.90f), HeroineVisitSpot,
        };

        /// <summary>從 start 走到窗前的路線：經過電視和矮桌之間的走道（她在 heroine_visit 時也走得通）。</summary>
        public static readonly Vector3[] PathToWindow =
        {
            StartSpot, new Vector3(0.45f, 0f, 1.00f), new Vector3(0.40f, 0f, 2.90f), new Vector3(0.30f, 0f, 3.35f),
            new Vector3(0.35f, 0f, 3.90f), new Vector3(0.62f, 0f, 4.40f), new Vector3(0.65f, 0f, 5.30f), new Vector3(0.45f, 0f, 6.00f),
            new Vector3(-0.10f, 0f, 6.45f), new Vector3(-0.10f, 0f, 7.40f), new Vector3(0.40f, 0f, 7.55f),
        };

        /// <summary>住戶室內的範圍（牆的內面；高度到天花板）。窗外的陽台和夜景不算在裡面。</summary>
        public static Bounds InteriorBounds => new Bounds(
            new Vector3(0f, CeilingHeight / 2f, (FrontWallZ + RoomFarZ) / 2f),
            new Vector3(UnitWidth, CeilingHeight, RoomFarZ - FrontWallZ));

        /// <summary>
        /// 主房間的面積（平方公尺，扣掉衣櫥）。1 帖 = 1.62 m²：日本的「不動產表示公平競爭規約施行規則」規定，
        /// 廣告上的帖數是「每帖至少 1.62 m²（壁心面積）」（不動產用語集引用的條文）。
        /// </summary>
        public static float MainRoomArea => UnitWidth * RoomDepth - Closet.Width * Closet.Depth;
        public const float SquareMetersPerJo = 1.62f;

        /// <summary>所有家具的名稱（碰撞體的名字，測試用）。</summary>
        public static IEnumerable<string> FurnitureNames()
        {
            foreach (Footprint f in Furniture) yield return f.Name;
        }
    }
}
