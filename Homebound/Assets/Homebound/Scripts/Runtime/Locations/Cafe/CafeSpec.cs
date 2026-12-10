using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 咖啡廳（地點 cafe）的尺寸與配置：住家站附近、街角的小咖啡廳（喫茶店），開到深夜，兩個主角下班後來這裡坐著聊天。
    /// 室內 5.4 × 8.4 公尺、16 席：西牆（面向另一條街的窗）下的卡座 5 桌、東牆的卡座 2 桌、西北角靠窗的約會桌 1 桌；
    /// 東側是 L 形的吧台（下一批要做「站進吧台操作咖啡器材」，所以檯面和吧台後面的工作走道照交辦指定的尺寸留好）。
    /// <para>
    /// 數字後面註明來源（2026-12-09 查的日本業務用家具販售商、店舖設計公司的說明頁和法規）；「推估」是沒有查到可靠來源。
    /// 來源的網址：
    /// [H1] ハストネット https://hust.jp/articles/cafe-table-selection-layout/
    /// [H2] ハストネット（カフェ・喫茶店椅子的商品一覽）https://hust.jp/scenes/cafe-restaurant/6010100/
    /// [H3] ハストネット（ベンチソファ的商品頁）https://hust.jp/products/10050200000044/
    /// [P1] ピースワーク https://www.tenpokagu.com/topics/1219/
    /// [N1] 店舗家具NW https://www.networkwebshop.com/quon206na17wood.html
    /// [T1] 食べログ店家專欄 https://owner-blog.tabelog.com/keiei/post.html
    /// [R1] RAWMAN https://rawman.co.jp/media/restaurant-table-size/
    /// [A1] オールメイク https://allmake.co.jp/blog/cafe-kitchen-interior-design/
    /// [A2] オールメイク https://allmake.co.jp/blog/cafe-layout-planning-guide/
    /// [D1] 大昌工芸 https://tenpo.taishokougei.co.jp/knowhow/detail111/
    /// [Y1] YAMAGIWA https://shopping.yamagiwa.co.jp/blogs/column/20190620-2
    /// </para>
    /// 座標：店門那一面牆（南牆）的室內面是 z = 0，往店內是 +Z；店的中線是 x = 0；西牆（−X）是面向另一條街的窗，東牆（+X）、北牆是實牆；地板 y = 0。
    /// 家具的佔地（<see cref="Footprint"/>）同時決定碰撞體和可走範圍要扣掉的長方形，兩者不會對不上。
    /// </summary>
    public static class CafeSpec
    {
        // ---- 介面：這些名稱是合約，流程的程式照這些名稱來找 ----

        public const string LocationId = "cafe";
        public const string DisplayName = "咖啡廳";
        /// <summary>約會那一桌她坐的位子（靠北牆的卡座）：SeatSpot 的物件名稱。</summary>
        public const string HeroineDateSeatName = "date_seat_heroine";
        /// <summary>約會那一桌玩家坐的位子（同一張桌子對面、走道側的椅子）：SeatSpot 的物件名稱。</summary>
        public const string PlayerDateSeatName = "date_seat_player";
        /// <summary>約會那一桌旁邊、走道上的站立位置（出生點的 id）。</summary>
        public const string HeroineTableSpawnId = "heroine_table";
        /// <summary>其他座位的物件名稱（和其他地點一樣）。</summary>
        public const string SeatObjectName = "座位";

        // ---- 房間 ----

        /// <summary>
        /// 室內淨寬 5.40 公尺，由最寬的橫切面算出來：
        /// 西側（卡座 0.58 + 間隙 0.05 + 桌子 0.60 + 椅子 0.47）1.70 + 吧台前的走道 1.48 + 吧台（檯面 0.72 + 工作走道 0.95 + 後櫃 0.55）2.22 = 5.40。
        /// </summary>
        public const float Width = 5.40f;
        public const float HalfWidth = Width / 2f;
        /// <summary>
        /// 室內深度 8.40 公尺（推估）。面積 45.4 m²（約 13.7 坪，1 坪 ≈ 3.3 m²），16 席 = 每坪 1.16 席：
        /// 比「1 坪 1.2–1.5 席」[A2] 寬鬆一點，因為吧台（含工作走道）佔了四分之一的面積。
        /// </summary>
        public const float Depth = 8.40f;
        /// <summary>天花板高 2.60 公尺：一般店舖 2,600–2,800 mm [D1]。法定下限是 2.1 m（建築基準法施行令第 21 條）。</summary>
        public const float CeilingHeight = 2.60f;
        /// <summary>外牆的厚度（推估）。</summary>
        public const float OuterWallThickness = 0.18f;

        // ---- 門窗 ----

        /// <summary>店門（單開，木框鑲玻璃）：寬 0.84、高 2.05 公尺。施工實例 W830×H2000；無障礙經路的出入口寬 800 mm 以上（バリアフリー法施行令第 19 條）。</summary>
        public const float DoorCenterX = -0.20f;
        public const float DoorWidth = 0.84f;
        public const float DoorHeight = 2.05f;
        public const float DoorLeftX = DoorCenterX - DoorWidth / 2f;
        public const float DoorRightX = DoorCenterX + DoorWidth / 2f;
        /// <summary>店面的櫥窗（南牆、門的兩側，推估）：窗台 0.45、上緣 2.30 公尺。</summary>
        public const float FrontWindowSill = 0.45f;
        public const float FrontWindowHead = 2.30f;
        public const float FrontWindowWestFromX = -2.05f;
        public const float FrontWindowWestToX = -0.95f;
        public const float FrontWindowEastFromX = 0.55f;
        public const float FrontWindowEastToX = 2.05f;
        /// <summary>西牆的窗（推估）：窗台在卡座靠背上方（0.92）、上緣 2.25 公尺；四格，中間是柱子。最北邊那一格在約會桌旁邊。</summary>
        public const float SideWindowSill = 0.92f;
        public const float SideWindowHead = 2.25f;
        public static readonly (float from, float to)[] SideWindowBays = { (0.35f, 2.35f), (2.65f, 4.65f), (4.95f, 6.05f), (6.45f, 8.05f) };
        /// <summary>北牆上兩扇關著的門（裝飾，不能開）：客用的化妝室、吧台裡通往後場的門。高 2.00、寬 0.80（推估）。</summary>
        public const float BackDoorHeight = 2.00f;
        public const float RestroomDoorFromX = -0.85f;
        public const float RestroomDoorToX = -0.05f;
        public const float StaffDoorFromX = 1.27f;
        public const float StaffDoorToX = 2.07f;

        // ---- 桌子、椅子、卡座 ----

        /// <summary>兩人桌的桌面 600 × 600 mm（【2人用テーブル】W600×D750、W600×D600 [P1]）。寬是沿著卡座的方向。</summary>
        public const float TableWidth = 0.60f;
        public const float TableDepth = 0.60f;
        /// <summary>
        /// 桌面高 0.72 公尺：TH700–730 [H1]、700–720 [P1]。和座面的差（差尺）0.26：建議 250–300 mm [H1]（座面改成 0.46 之前是 0.28）。
        /// </summary>
        public const float TableHeight = 0.72f;
        public const float TableTopThickness = 0.03f;
        /// <summary>
        /// 相鄰兩張桌子中心的距離：桌寬 0.60 + 間隔 0.60（桌與桌的間隔 400–600 mm [P1]）。
        /// 間隔是坐卡座的人進出的空隙（可以走），不是走道；0.9 公尺的走道淨寬只套用在主走道和約會桌旁的走道。
        /// </summary>
        public const float TablePitch = 1.20f;
        public const float TableGap = TablePitch - TableWidth;

        /// <summary>
        /// 靠牆的長沙發（卡座，ベンチシート）：整體深 0.58（製品 D550–600 [H3]；深 550–650 mm [N1]）、
        /// 座面高 0.46（飲食用 SH 420–450 mm [N1]；原本照交接是 0.44，為了 R16 改成 0.46，見 <see cref="BanquetteSeatHeight"/>）、靠背頂端 0.90（製品 H800–1000 [H3]）、每人寬 0.58（500–600 mm [N1]）。
        /// 靠背的厚度、座墊的厚度是推估。前面是封住的（前板到地板），底下不是空的。
        /// </summary>
        public const float BanquetteDepth = 0.58f;
        public const float BanquetteBackThickness = 0.12f;
        public const float BanquetteCushionDepth = BanquetteDepth - BanquetteBackThickness;
        /// <summary>
        /// 卡座的座面高。原本是 0.44（交接指定 0.42–0.44），2026-12-09 合併進主專案後改成 0.46，和電車長椅
        /// （<see cref="TrainCarSpec.SeatSurfaceHeight"/>）一樣：乘客的坐姿是照 0.46 調的，座面低 2 公分膝蓋會抬高、裙子比較開，
        /// 穿裙子的乘客的 R16 低角度檢查在 0.44 沒過（桌面的高度 144／2,016 個角度數得到內層），改成 0.46 之後整個格點通過。
        /// 要再改這個數字，請重跑完整格點（PassengerSkirtR16Tests 的 SkirtOutfits_FullGrid_WritesTheReport）和她的低角度檢查。
        /// </summary>
        public const float BanquetteSeatHeight = 0.46f;
        public const float BanquetteCushionThickness = 0.12f;
        public const float BanquetteBackTop = 0.90f;
        public const float BanquetteCellWidth = 0.58f;
        /// <summary>卡座前緣到桌緣的間隙（推估）。</summary>
        public const float BanquetteToTable = 0.05f;

        /// <summary>
        /// 椅子（木頭的咖啡廳椅）：座面高 0.46（SH430–450 佔八成 [H1]；原本照交接是 0.44，為了 R16 改成和卡座一樣的 0.46，
        /// 理由見 <see cref="BanquetteSeatHeight"/>）、
        /// 外形寬 0.43、深 0.50、椅背頂端 0.80（商品的外形 W430–490 × D470–535 × H720–840 [H2]）。座面 0.42 見方、厚 0.05 是推估。
        /// </summary>
        public const float ChairSeatHeight = 0.46f;
        public const float ChairSeatWidth = 0.42f;
        public const float ChairSeatDepth = 0.42f;
        public const float ChairSeatThickness = 0.05f;
        public const float ChairWidth = 0.43f;
        public const float ChairDepth = 0.50f;
        public const float ChairBackTop = 0.80f;
        /// <summary>椅子的座面前緣伸進桌緣底下多少（推估）。</summary>
        public const float ChairTuck = 0.03f;

        // 一組桌椅從牆面往外排（公尺）：靠背 → 座墊 → 間隙 → 桌子 → 椅子
        public const float SeatCenterFromWall = BanquetteBackThickness + BanquetteCushionDepth / 2f;
        public const float TableNearFromWall = BanquetteDepth + BanquetteToTable;
        public const float TableCenterFromWall = TableNearFromWall + TableDepth / 2f;
        public const float TableFarFromWall = TableNearFromWall + TableDepth;
        public const float ChairFrontFromWall = TableFarFromWall - ChairTuck;
        public const float ChairCenterFromWall = ChairFrontFromWall + ChairSeatDepth / 2f;
        /// <summary>椅背外側離牆 1.70：桌緣到椅背 0.47（坐著時「テーブルの端から椅子の背までおよそ45〜50cm」[R1]）。</summary>
        public const float ChairBackFromWall = ChairFrontFromWall + ChairDepth;

        /// <summary>坐姿的髖關節離靠背約 0.13 公尺（同 TrainCarSpec.HipsFromBackrest），所以臀部位置比座墊中心往後這麼多。</summary>
        public const float BanquetteHipsBackOffset = BanquetteCushionDepth / 2f - TrainCarSpec.HipsFromBackrest;
        public const float ChairHipsBackOffset = ChairSeatDepth / 2f - TrainCarSpec.HipsFromBackrest;

        // ---- 站起來的位置：前面有桌子，所以一律往旁邊（桌子之間的空隙、約會桌旁的走道）站 ----

        /// <summary>卡座的座位站起來時，往前（離開靠背）多少：落在桌子之間的空隙裡、卡座前緣之外。</summary>
        public const float BanquetteStandForward = 0.50f;
        /// <summary>一般桌子的座位站起來時，往旁邊多少：剛好是相鄰兩張桌子的正中間。</summary>
        public const float RowStandSide = TablePitch / 2f;
        /// <summary>約會桌的座位站起來時，往走道（東邊）多少。</summary>
        public const float DateStandSide = 0.62f;
        /// <summary>約會桌玩家的椅子站起來時，另外往椅子後方退多少：離 heroine_table 遠一點，她站在桌邊時才不會擋住你坐下、站起。</summary>
        public const float DatePlayerStandBack = 0.30f;

        // ---- 配置 ----

        /// <summary>西牆、東牆兩排桌子的中心 z（兩排對齊；西牆 5 張、東牆 2 張，東牆後面是吧台）。</summary>
        static readonly float[] WestTableZ = { 0.80f, 2.00f, 3.20f, 4.40f, 5.60f };
        static readonly float[] EastTableZ = { 0.80f, 2.00f };
        /// <summary>約會桌貼著西牆的窗（離牆 3 公分），卡座靠北牆。</summary>
        public const float DateTableWallGap = 0.03f;
        public const float DateTableCenterX = -HalfWidth + DateTableWallGap + TableWidth / 2f;

        public enum SeatKind
        {
            /// <summary>靠牆的長沙發的一格（前面封住）。</summary>
            Banquette,
            /// <summary>走道側的椅子。</summary>
            Chair,
        }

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

            public Footprint(string name, float xMin, float xMax, float zMin, float zMax, float height, float clearance = FurnitureClearance)
            {
                Name = name;
                XMin = Mathf.Min(xMin, xMax);
                XMax = Mathf.Max(xMin, xMax);
                ZMin = Mathf.Min(zMin, zMax);
                ZMax = Mathf.Max(zMin, zMax);
                Height = height;
                Clearance = clearance;
            }

            public float SizeX => XMax - XMin;
            public float SizeZ => ZMax - ZMin;
            public Vector3 Center => new Vector3((XMin + XMax) / 2f, Height / 2f, (ZMin + ZMax) / 2f);
            public Vector3 Size => new Vector3(SizeX, Height, SizeZ);
            public Rect Area => Rect.MinMaxRect(XMin, ZMin, XMax, ZMax);

            /// <summary>可走範圍要扣掉的長方形（往外加上 <see cref="Clearance"/>）。</summary>
            public Rect Blocked => Rect.MinMaxRect(XMin - Clearance, ZMin - Clearance, XMax + Clearance, ZMax + Clearance);

            /// <summary>水平方向上，一個點到這塊佔地的距離（在裡面是 0）。</summary>
            public float DistanceTo(Vector3 p)
            {
                float dx = Mathf.Max(Mathf.Max(XMin - p.x, 0f), p.x - XMax);
                float dz = Mathf.Max(Mathf.Max(ZMin - p.z, 0f), p.z - ZMax);
                return Mathf.Sqrt(dx * dx + dz * dz);
            }

            public bool Overlaps(Footprint other)
            {
                return XMin < other.XMax - 1e-4f && other.XMin < XMax - 1e-4f && ZMin < other.ZMax - 1e-4f && other.ZMin < ZMax - 1e-4f;
            }

            public bool Overlaps(Rect rect)
            {
                return XMin < rect.xMax - 1e-4f && rect.xMin < XMax - 1e-4f && ZMin < rect.yMax - 1e-4f && rect.yMin < ZMax - 1e-4f;
            }
        }

        /// <summary>
        /// 一組兩人桌：卡座的一格、桌子、走道側的椅子，從牆面往外排成一直線。
        /// </summary>
        public readonly struct TableSet
        {
            public readonly string Name;
            /// <summary>卡座背後牆面上的點（y = 0），正對桌子的中線。</summary>
            public readonly Vector3 WallPoint;
            /// <summary>卡座的座位面向的方向（離開牆）。椅子面向相反的方向。</summary>
            public readonly Vector3 BanquetteFacing;
            /// <summary>座位站起來時往哪一邊（桌子旁邊的空隙，或約會桌旁的走道）。</summary>
            public readonly Vector3 GapDirection;
            public readonly bool IsDate;

            public TableSet(string name, Vector3 wallPoint, Vector3 banquetteFacing, Vector3 gapDirection, bool isDate)
            {
                Name = name;
                WallPoint = wallPoint;
                BanquetteFacing = banquetteFacing;
                GapDirection = gapDirection;
                IsDate = isDate;
            }

            public Vector3 BanquetteSeatCenter => WallPoint + BanquetteFacing * SeatCenterFromWall;
            public Vector3 TableCenter => WallPoint + BanquetteFacing * TableCenterFromWall;
            public Vector3 ChairSeatCenter => WallPoint + BanquetteFacing * ChairCenterFromWall;
            public Vector3 ChairFacing => -BanquetteFacing;

            public Footprint TableFootprint => Along(Name + "的桌子", TableNearFromWall, TableFarFromWall, TableWidth, TableHeight);
            public Footprint ChairFootprint => Along(Name + "的椅子", ChairFrontFromWall, ChairBackFromWall, ChairWidth, ChairBackTop);

            /// <summary>從牆面往外 near–far 公尺、左右寬 width 的長方形。</summary>
            Footprint Along(string name, float near, float far, float width, float height)
            {
                Vector3 a = WallPoint + BanquetteFacing * near;
                Vector3 b = WallPoint + BanquetteFacing * far;
                Vector3 side = Vector3.Cross(Vector3.up, BanquetteFacing) * (width / 2f);
                return new Footprint(name,
                    Mathf.Min(a.x, b.x) - Mathf.Abs(side.x), Mathf.Max(a.x, b.x) + Mathf.Abs(side.x),
                    Mathf.Min(a.z, b.z) - Mathf.Abs(side.z), Mathf.Max(a.z, b.z) + Mathf.Abs(side.z), height);
            }
        }

        /// <summary>一個座位：中心（地板上）、面向、站起來的位置（<c>SeatSpot.Configure</c> 的三個參數）。</summary>
        public readonly struct Seat
        {
            public readonly string Name;
            public readonly SeatKind Kind;
            /// <summary>座墊中心正下方的地板（y = 0）：就是 <c>SeatSpot.SitPosition</c>。</summary>
            public readonly Vector3 Center;
            public readonly Vector3 Facing;
            public readonly float StandOffset;
            public readonly float StandSideOffset;
            public readonly bool IsDate;

            public Seat(string name, SeatKind kind, Vector3 center, Vector3 facing, float standOffset, float standSideOffset, bool isDate)
            {
                Name = name;
                Kind = kind;
                Center = new Vector3(center.x, 0f, center.z);
                Facing = facing;
                StandOffset = standOffset;
                StandSideOffset = standSideOffset;
                IsDate = isDate;
            }

            public float SurfaceHeight => Kind == SeatKind.Banquette ? BanquetteSeatHeight : ChairSeatHeight;
            public float Thickness => Kind == SeatKind.Banquette ? BanquetteCushionThickness : ChairSeatThickness;
            public float SeatWidth => Kind == SeatKind.Banquette ? BanquetteCellWidth : ChairSeatWidth;
            public float SeatDepth => Kind == SeatKind.Banquette ? BanquetteCushionDepth : ChairSeatDepth;
            public float HipsBackOffset => Kind == SeatKind.Banquette ? BanquetteHipsBackOffset : ChairHipsBackOffset;
            /// <summary>座位的右手邊（同 <c>SeatSpot.RightDirection</c>）。</summary>
            public Vector3 Right => Vector3.Cross(Vector3.up, Facing);
            public Vector3 SitPosition => Center;
            /// <summary>站起來之後站的位置（同 <c>SeatSpot.StandPosition</c>）。</summary>
            public Vector3 StandPosition => Center + Facing * StandOffset + Right * StandSideOffset;
            /// <summary>座墊（方塊）的中心。</summary>
            public Vector3 CushionCenter => new Vector3(Center.x, SurfaceHeight - Thickness / 2f, Center.z);
        }

        /// <summary>全部 8 組桌椅：西牆 5 組、東牆 2 組、約會桌（最後一個）。</summary>
        public static readonly TableSet[] Tables = BuildTables();
        /// <summary>約會那一桌（西北角：卡座靠北牆、桌子貼西窗，東邊是走道）。</summary>
        public static TableSet DateTable => Tables[Tables.Length - 1];
        /// <summary>全部 16 個座位（每組桌椅先卡座、再椅子）。</summary>
        public static readonly Seat[] Seats = BuildSeats();

        static TableSet[] BuildTables()
        {
            var list = new List<TableSet>();
            for (int i = 0; i < WestTableZ.Length; i++)
                list.Add(new TableSet($"西{i + 1}桌", new Vector3(-HalfWidth, 0f, WestTableZ[i]), Vector3.right, Vector3.forward, false));
            for (int i = 0; i < EastTableZ.Length; i++)
                list.Add(new TableSet($"東{i + 1}桌", new Vector3(HalfWidth, 0f, EastTableZ[i]), Vector3.left, Vector3.forward, false));
            list.Add(new TableSet("約會桌", new Vector3(DateTableCenterX, 0f, Depth), Vector3.back, Vector3.right, true));
            return list.ToArray();
        }

        static Seat[] BuildSeats()
        {
            var list = new List<Seat>();
            foreach (TableSet t in Tables)
            {
                float side = t.IsDate ? DateStandSide : RowStandSide;
                Vector3 chairFacing = t.ChairFacing;
                list.Add(new Seat(t.IsDate ? HeroineDateSeatName : SeatObjectName, SeatKind.Banquette, t.BanquetteSeatCenter, t.BanquetteFacing,
                    BanquetteStandForward, SideSign(t.BanquetteFacing, t.GapDirection) * side, t.IsDate));
                list.Add(new Seat(t.IsDate ? PlayerDateSeatName : SeatObjectName, SeatKind.Chair, t.ChairSeatCenter, chairFacing,
                    t.IsDate ? -DatePlayerStandBack : 0f, SideSign(chairFacing, t.GapDirection) * side, t.IsDate));
            }
            return list.ToArray();
        }

        /// <summary>toward 在座位的右手邊是 +1、左手邊是 −1（<c>SeatSpot</c> 的 standSideOffset 以右手邊為正）。</summary>
        static float SideSign(Vector3 facing, Vector3 toward)
        {
            return Vector3.Dot(Vector3.Cross(Vector3.up, facing), toward) >= 0f ? 1f : -1f;
        }

        public static Seat HeroineDateSeat => FindSeat(HeroineDateSeatName);
        public static Seat PlayerDateSeat => FindSeat(PlayerDateSeatName);

        static Seat FindSeat(string name)
        {
            foreach (Seat s in Seats)
                if (s.Name == name) return s;
            throw new KeyNotFoundException(name);
        }

        // ---- 卡座（三段）、花台、盆栽 ----

        /// <summary>可走範圍和家具之間留的距離：頭的半徑 0.12 公尺再加 3 公分（地點的共通檢查用半徑 0.12 的膠囊）。</summary>
        public const float FurnitureClearance = 0.15f;
        /// <summary>卡座開放的那一端的側板厚度（推估）。</summary>
        public const float BanquetteEndPanel = 0.04f;

        /// <summary>西牆的卡座：從南牆邊到最後一張桌子再過去一點。</summary>
        public static readonly Footprint WestBanquette = new Footprint("西牆的卡座", -HalfWidth, -HalfWidth + BanquetteDepth,
            0.02f, WestTableZ[WestTableZ.Length - 1] + BanquetteCellWidth / 2f + 0.06f, BanquetteBackTop);
        /// <summary>東牆的卡座。</summary>
        public static readonly Footprint EastBanquette = new Footprint("東牆的卡座", HalfWidth - BanquetteDepth, HalfWidth,
            0.02f, EastTableZ[EastTableZ.Length - 1] + BanquetteCellWidth / 2f + 0.06f, BanquetteBackTop);
        /// <summary>
        /// 約會桌的卡座（靠北牆的長沙發，長 1.40 公尺，貼著西牆）：她坐靠窗的那一格（正對桌子），旁邊多出來的一段只是沙發，沒有座位。
        /// </summary>
        public const float DateBanquetteLength = 1.40f;
        public static readonly Footprint DateBanquette = new Footprint("約會桌的卡座", -HalfWidth, -HalfWidth + DateBanquetteLength,
            Depth - BanquetteDepth, Depth, BanquetteBackTop);
        /// <summary>
        /// 西牆卡座北端的木頭花台（寬 0.58、深 0.25、高 0.95，推估）：把一般座位和約會桌隔開，花台上的植物沒有碰撞體。
        /// 花台到約會桌椅背之間留 0.50 公尺（拉開椅子的空間）。
        /// </summary>
        public static readonly Footprint Planter = new Footprint("花台", -HalfWidth, -HalfWidth + BanquetteDepth,
            WestBanquette.ZMax, WestBanquette.ZMax + 0.25f, 0.95f);
        /// <summary>
        /// 店面櫥窗前的兩盆落地盆栽（盆子半徑 0.18 公尺，推估）：門的兩側各一盆，在「離開」的按壓目標（寬 1.4 公尺）的範圍之外。
        /// </summary>
        public static readonly Vector3[] WindowPlants = { new Vector3(-1.50f, 0f, 0.22f), new Vector3(1.50f, 0f, 0.22f) };
        public const float WindowPlantRadius = 0.18f;

        // ---- 吧台（東側，L 形）：下一批要「站進吧台操作咖啡器材」，檯面和工作走道照交辦（2026-12-09）指定的尺寸 ----

        /// <summary>
        /// 吧台的檯面高 0.90 公尺（交辦指定 0.90 左右：站在吧台裡操作器材的高度）。
        /// 參考：作業台 80–85 cm、站著取餐的櫃檯 100–110 cm [A1]；0.90 介於兩者之間。
        /// </summary>
        public const float CounterHeight = 0.90f;
        /// <summary>檯面深 0.72 公尺（交辦指定至少 0.70：之後要放深 65–69 公分的義式咖啡機）。</summary>
        public const float CounterDepth = 0.72f;
        /// <summary>吧台面向主走道的那一面（x）和面向東牆座位區的那一面（z）。</summary>
        public const float CounterFrontX = 0.48f;
        public const float CounterSouthZ = 2.90f;
        /// <summary>吧台西段的北端：再過去到北牆是員工進出的通道（現在有一扇關著的矮門）。</summary>
        public const float CounterNorthZ = 7.55f;
        /// <summary>吧台後面（店員站的那一側）的工作走道淨寬 0.95 公尺（交辦指定至少 0.90；廚房裡的走道最少 80 cm、可以的話 100 cm [A1]）。</summary>
        public const float StaffAisleWidth = 0.95f;
        /// <summary>後櫃（靠東牆）：深 0.55、高 0.85（作業台 80–85 cm [A1]；檯下冷藏櫃深 450–600 mm，ホシザキ的說明頁）。水槽、層架、菜單板在這裡。</summary>
        public const float BackCounterDepth = 0.55f;
        public const float BackCounterHeight = 0.85f;
        /// <summary>糕點展示櫃（對面式，落地）：寬 1.20、深 0.50、高 1.15（製品規格 W1200×D500×H1150，テンポスドットコム商品頁）。在吧台靠入口的轉角。</summary>
        public const float ShowcaseLength = 1.20f;
        public const float ShowcaseDepth = 0.50f;
        public const float ShowcaseHeight = 1.15f;

        public static readonly Footprint Showcase = new Footprint("糕點櫃", CounterFrontX, CounterFrontX + ShowcaseDepth,
            CounterSouthZ, CounterSouthZ + ShowcaseLength, ShowcaseHeight);
        /// <summary>吧台南段（面向東牆的座位區）：從糕點櫃後面到東牆，把吧台裡面和客席隔開。</summary>
        public static readonly Footprint CounterSouth = new Footprint("吧台南段", CounterFrontX + ShowcaseDepth, HalfWidth,
            CounterSouthZ, CounterSouthZ + CounterDepth, CounterHeight);
        /// <summary>吧台西段（面向主走道）：收銀、兩台義式咖啡機、兩台磨豆機、手沖區。長 3.45 公尺（交辦指定檯面總長至少 3.0）。</summary>
        public static readonly Footprint CounterWest = new Footprint("吧台西段", CounterFrontX, CounterFrontX + CounterDepth,
            CounterSouthZ + ShowcaseLength, CounterNorthZ, CounterHeight);
        /// <summary>後櫃（靠東牆）。</summary>
        public static readonly Footprint BackCounter = new Footprint("後櫃", HalfWidth - BackCounterDepth, HalfWidth,
            CounterSouthZ + CounterDepth, Depth, BackCounterHeight);
        /// <summary>員工進出的矮門（關著；高 0.95，推估）：吧台西段的北端到北牆。</summary>
        public static readonly Footprint StaffGate = new Footprint("吧台的矮門", CounterFrontX + 0.33f, CounterFrontX + 0.39f,
            CounterNorthZ, Depth, 0.95f);

        /// <summary>吧台檯面（高 0.90、深 0.72）的總長：西段 + 南段。</summary>
        public static float CounterTopLength => CounterWest.SizeZ + CounterSouth.SizeX;

        /// <summary>
        /// 吧台後面的工作走道（x、z 範圍）：地板是平的、沒有放任何東西。這一版不在可走範圍內（客人不進吧台）；
        /// 下一批要讓玩家站進吧台時，把這一塊和 <see cref="CounterEntry"/> 加進 <see cref="CreateWalkable"/> 就好，不用搬家具
        /// （檯面和後櫃是固定的，記得照 <see cref="FurnitureClearance"/> 內縮，並把矮門的碰撞體打開或拿掉）。
        /// </summary>
        public static readonly Rect CounterWorkArea = Rect.MinMaxRect(CounterFrontX + CounterDepth, CounterSouthZ + CounterDepth,
            HalfWidth - BackCounterDepth, Depth);
        /// <summary>從客席進吧台的通道（吧台西段的北端到北牆，寬 0.85 公尺）：現在被矮門擋住。</summary>
        public static readonly Rect CounterEntry = Rect.MinMaxRect(CounterFrontX, CounterNorthZ, CounterFrontX + CounterDepth, Depth);

        // ---- 咖啡吧台（第 2 版，M5 第五批）：器材和工具由 Barista.BarBench 照 BaristaLayout 建在吧台西段的檯面上 ----

        /// <summary>
        /// 「吧台座標」的原點在咖啡廳裡的位置：檯面上、吧台裡面那一側的邊緣、器材那一排的南端。
        /// 吧台座標的 +X（操作者的右手邊）是這裡的 +Z（往北），+Z（往客人）是這裡的 −X（往主走道）。
        /// 器材的正面朝吧台裡面（+X），客人看到的是器材的背面。
        /// </summary>
        public static readonly Vector3 BarOrigin = new Vector3(CounterFrontX + CounterDepth, CounterHeight, CounterSouthZ + ShowcaseLength + 0.05f);
        public const float BarYaw = 270f;
        public static Quaternion BarRotation => Quaternion.Euler(0f, BarYaw, 0f);
        /// <summary>吧台座標 → 咖啡廳的座標。</summary>
        public static Vector3 BarToWorld(Vector3 bar) => BarOrigin + BarRotation * bar;

        // ---- 後吧台的備料（第八批 bar1，使用者第 6 點的「擺設」）：牛奶、冰塊、可可、盤子、可頌、冰飲的杯子 ----
        // 這一段只是擺設（不能互動）；第二、三段會把它們做成拿得起來的：物件的名字和位置照這裡找（BackBarGroupName 底下）。
        // 後櫃：x 2.15（正面，朝工作走道）–2.70（東牆），檯面高 0.85；站在工作走道上轉身就拿得到。

        /// <summary>備料的物件放在這個群組底下（每一樣一個空物件，名字照下面的說明）。</summary>
        public const string BackBarGroupName = "後吧台的備料";
        /// <summary>
        /// 「牛奶冰箱」：後櫃的一格（z 5.12–5.62，兩台義式機中間正後方，從 Strada、Leva 轉身都差不多一步）改成檯下冷藏櫃：
        /// 不鏽鋼門、橫向把手（門現在不會開）。這是門面的中心。
        /// </summary>
        public static readonly Vector3 MilkFridgeDoor = new Vector3(HalfWidth - BackCounterDepth - 0.006f, 0.455f, CounterSouthZ + CounterDepth + 1.75f);
        public const float MilkFridgeDoorWidth = 0.48f;
        public const float MilkFridgeDoorHeight = 0.70f;
        /// <summary>冰箱裡（門後面）：牛奶 2 瓶（沒有字）在下層，布丁、包好的三明治在上層。名字：牛奶 1、牛奶 2、布丁、三明治。</summary>
        public static readonly Vector3[] MilkFridgeItems =
        {
            new Vector3(HalfWidth - BackCounterDepth + 0.14f, 0.12f, MilkFridgeDoor.z - 0.08f),
            new Vector3(HalfWidth - BackCounterDepth + 0.14f, 0.12f, MilkFridgeDoor.z + 0.04f),
            new Vector3(HalfWidth - BackCounterDepth + 0.16f, 0.47f, MilkFridgeDoor.z - 0.10f),
            new Vector3(HalfWidth - BackCounterDepth + 0.18f, 0.47f, MilkFridgeDoor.z + 0.08f),
        };
        public static readonly string[] MilkFridgeItemNames = { "牛奶 1", "牛奶 2", "布丁", "三明治" };
        /// <summary>「冰桶」（隔熱的冰桶，蓋子掀開一點）和「冰勺」：牛奶冰箱正上方的檯面（瀝水架和小烤箱之間）。檯面上的底的中心。</summary>
        public static readonly Vector3 IceBin = new Vector3(HalfWidth - BackCounterDepth + 0.15f, BackCounterHeight, CounterSouthZ + CounterDepth + 1.70f);
        public static readonly Vector3 IceScoop = new Vector3(HalfWidth - BackCounterDepth + 0.33f, BackCounterHeight, CounterSouthZ + CounterDepth + 1.70f);
        /// <summary>「可可粉罐」（深棕色、沒有字）、「量匙」「攪拌匙」（放在小盤上）：糖罐那一排的旁邊。</summary>
        public static readonly Vector3 CocoaCanister = new Vector3(HalfWidth - 0.14f, BackCounterHeight, CounterSouthZ + CounterDepth + 3.88f);
        public static readonly Vector3 CocoaSpoons = new Vector3(HalfWidth - BackCounterDepth + 0.16f, BackCounterHeight, CounterSouthZ + CounterDepth + 3.80f);
        /// <summary>「工作用的盤子」一疊、「蛋糕夾」：靠糕點櫃的那一端（水槽的南邊）。</summary>
        public static readonly Vector3 WorkPlates = new Vector3(HalfWidth - BackCounterDepth + 0.17f, BackCounterHeight, CounterSouthZ + CounterDepth + 0.20f);
        public static readonly Vector3 CakeTongs = new Vector3(HalfWidth - BackCounterDepth + 0.17f, BackCounterHeight, CounterSouthZ + CounterDepth + 0.38f);
        /// <summary>「可頌」的玻璃罩（木底座、玻璃罩、三個可頌）：小烤箱和托盤之間。</summary>
        public static readonly Vector3 CroissantDome = new Vector3(HalfWidth - BackCounterDepth + 0.16f, BackCounterHeight, CounterSouthZ + CounterDepth + 2.49f);
        /// <summary>「冰飲的玻璃杯」：倒扣在瀝水架前排（4 個）。</summary>
        public static readonly Vector3 IcedGlasses = new Vector3(HalfWidth - BackCounterDepth + 0.15f, BackCounterHeight + 0.02f, CounterSouthZ + CounterDepth + 1.18f);

        /// <summary>收銀的平板（第 2 版搬到吧台南段靠糕點櫃的那一頭；西段整段留給器材）。</summary>
        public static readonly Vector3 RegisterPosition = new Vector3(CounterFrontX + ShowcaseDepth + 0.20f, CounterHeight, CounterSouthZ + CounterDepth - 0.24f);

        // ---- 吧台椅（她的吧台座位：「一日店長」時她坐在這裡看你做） ----

        // 物件名稱不用 bar 這個字：咖啡廳的測試會擋「名字像酒吧」的東西（R8，這裡不賣酒）
        public const string HeroineBarSeatName = "counter_seat_heroine";
        public const string PlayerBarSeatName = "counter_seat_player";
        public const string HeroineBarSpawnId = "heroine_counter";
        /// <summary>
        /// 吧台椅的座面高 0.64 公尺（配 0.90 的檯面；吧台椅的座面通常比檯面低 25–30 公分，推估）。
        /// 她的坐姿是照 0.46 的座位調的：坐上來時根節點會抬高 <see cref="BarFootrestHeight"/>，腳踩在同樣高度的腳踏桿上。
        /// 2026-12-09 先用臨時的椅子試過：臀部貼著座面，低角度檢查（眼睛高度從真正的地板算起）通過。
        /// 這是全咖啡廳唯一不是 0.46 的座位；背景客人不會坐（見 <see cref="HeroineBarSpot"/>）。
        /// </summary>
        public const float BarStoolSeatHeight = 0.64f;
        public const float BarStoolSeatSize = 0.36f;
        public const float BarStoolSeatThickness = 0.05f;
        /// <summary>她坐著時髖關節離座面 0.09、坐姿的髖關節高 0.566（CharacterBody）：根節點抬高的量，也是腳踏桿頂面的高度。</summary>
        public const float BarFootrestHeight = BarStoolSeatHeight + 0.09f - 0.566f;
        /// <summary>椅子中心離吧台正面（客人那一面）多遠：她的膝蓋、腳尖剛好不碰到吧台（腳尖在椅子中心前面 0.46 公尺）。</summary>
        public const float BarStoolFromCounter = 0.50f;
        public const float BarStoolSpacing = 0.62f;
        /// <summary>從吧台椅站起來：往後（走道）退多遠。</summary>
        public const float BarStoolStandBack = 0.55f;
        public const float BarStoolBlockRadius = 0.22f;
        /// <summary>她的椅子：正對出杯的位置（手沖區的對面）。</summary>
        public static Vector3 HeroineBarStool => new Vector3(CounterFrontX - BarStoolFromCounter, 0f, BarToWorld(Barista.BaristaLayout.ServingSpot).z);
        /// <summary>她旁邊那一張（你也可以坐），在她的南邊。</summary>
        public static Vector3 PlayerBarStool => HeroineBarStool + Vector3.back * BarStoolSpacing;
        /// <summary>
        /// heroine_counter：兩張吧台椅後面的走道上，面向吧台（+X）。兩張椅子離它都在 1.0 公尺以內
        /// （背景客人不會坐 heroine_* 出生點 1.2 公尺內的座位，所以這兩張一定是空的）。
        /// </summary>
        public static Vector3 HeroineBarSpot => new Vector3(CounterFrontX - BarStoolFromCounter - 0.58f, 0f, (HeroineBarStool.z + PlayerBarStool.z) / 2f);
        public const float HeroineBarYaw = 90f;
        /// <summary>吧台正面的腳踏桿（沿著吧台椅那一段）：中心離吧台正面多遠；頂面的高度是 <see cref="BarFootrestHeight"/>。</summary>
        public const float BarFootrestFromCounter = 0.12f;
        public const float BarFootrestRadius = 0.014f;

        // ---- 每張桌子上本來就有的糖罐和紙巾架（CafeLocation 建；客人桌上的東西要避開它們） ----

        /// <summary>糖罐和紙巾架那一排離桌緣（走道相反的那一側）多遠。</summary>
        public const float CondimentInset = 0.09f;
        /// <summary>糖罐、紙巾架沿著卡座方向離桌子中線多遠（糖罐靠卡座那一側、紙巾架靠椅子那一側）。</summary>
        public const float JarOffset = 0.06f;
        public const float NapkinOffset = 0.07f;
        /// <summary>糖罐的半徑、高（蓋子多 1 公釐）；紙巾架的寬（離走道方向）、長（沿著卡座方向）。</summary>
        public const float JarRadius = 0.031f;
        public const float JarHeight = 0.075f;
        public static readonly Vector2 NapkinHolderSize = new Vector2(0.05f, 0.11f);

        /// <summary>這張桌子的糖罐、紙巾架的位置（桌面上的點），和「沿著卡座」的方向（紙巾架的長邊）。</summary>
        public static void Condiments(TableSet t, out Vector3 jar, out Vector3 napkin, out Vector3 along)
        {
            Vector3 edge = t.TableCenter - t.GapDirection * (TableWidth / 2f - CondimentInset) + Vector3.up * TableHeight;
            along = t.BanquetteFacing;
            jar = edge - along * JarOffset;
            napkin = edge + along * NapkinOffset;
        }

        /// <summary>
        /// 所有實心的家具（碰撞體的名字就是 <see cref="Footprint.Name"/>；可走範圍扣掉它們）：三段卡座、花台、吧台各段，再加上每組桌椅。
        /// </summary>
        public static readonly Footprint[] Furniture = BuildFurniture();

        static Footprint[] BuildFurniture()
        {
            var list = new List<Footprint> { WestBanquette, EastBanquette, DateBanquette, Planter, Showcase, CounterSouth, CounterWest, BackCounter, StaffGate };
            foreach (TableSet t in Tables)
            {
                list.Add(t.TableFootprint);
                list.Add(t.ChairFootprint);
            }
            return list.ToArray();
        }

        // ---- 出生點 ----

        /// <summary>start：店門內側 1.0 公尺，面向店內（+Z，背對門）。流程會在它正後方 1.0 公尺、高 1.2 公尺放「離開」的按壓目標。</summary>
        public static readonly Vector3 StartSpot = new Vector3(DoorCenterX, 0f, 1.00f);
        public const float StartYaw = 0f;
        /// <summary>「離開」的按壓目標（由流程放，這裡只記數字給測試用）：start 正後方多遠、多高、多大（寬 × 高 × 深）。</summary>
        public const float ExitBehindStart = 1.0f;
        public const float ExitHeight = 1.2f;
        public static readonly Vector3 ExitSize = new Vector3(1.4f, 2.4f, 0.4f);
        public static Vector3 ExitCenter => StartSpot - Quaternion.Euler(0f, StartYaw, 0f) * Vector3.forward * ExitBehindStart + Vector3.up * ExitHeight;

        /// <summary>heroine_table 離約會桌中線多遠（往東，走道上）。</summary>
        public const float HeroineTableSide = 0.70f;
        /// <summary>
        /// heroine_table：約會桌東邊的走道上、兩個座位的正中間，面向桌子（−X）。
        /// 兩個約會座位離它都在 1.0 公尺以內（乘客系統不會把客人放在 heroine_* 出生點 1.2 公尺內的座位，所以這兩個位子一定是空的）；
        /// 玩家的椅子和它站起來的位置離它都超過 0.6 公尺（她站著時的走路範圍），她站在這裡時你照樣能坐下、站起。
        /// </summary>
        public static readonly Vector3 HeroineTableSpot = new Vector3(DateTableCenterX + HeroineTableSide, 0f,
            Depth - (SeatCenterFromWall + ChairCenterFromWall) / 2f);
        public const float HeroineTableYaw = 270f;

        /// <summary>
        /// 站著的客人（PassengerSpot）：一個在糕點櫃前面看糕點，一個在收銀前面，都面向吧台（+X）。
        /// 站在走道靠吧台的一側，另一側還過得去。
        /// </summary>
        public static readonly Vector3[] WaitingSpots =
        {
            new Vector3(CounterFrontX - 0.36f, 0f, 3.50f),
            new Vector3(CounterFrontX - 0.36f, 0f, 4.36f),
        };
        public const float WaitingYaw = 90f;

        // ---- 燈 ----

        /// <summary>
        /// 每張桌子上方一盞吊燈：燈罩下緣離桌面 0.78 公尺（ダイニングテーブルから 60〜80cm [Y1]，住宅餐桌的指引；飲食店專用的沒有查到）。
        /// 色溫是暖色的電球色（JIS Z 9112:2012 的電球色 2600–3250 K；咖啡廳、餐廳常用 2800–3200 K，電材堂的專欄）。
        /// </summary>
        public const float PendantAboveTable = 0.78f;
        public const float PendantBottom = TableHeight + PendantAboveTable;
        /// <summary>會投影子的兩盞燈：客席中央、吧台上方。</summary>
        public static readonly Vector3 MainLightPosition = new Vector3(-0.35f, CeilingHeight - 0.30f, 3.30f);
        public static readonly Vector3 CounterLightPosition = new Vector3(1.60f, CeilingHeight - 0.35f, 5.80f);

        // ---- 可走範圍 ----

        /// <summary>玩家中心和牆保持的距離。</summary>
        public const float WallMargin = 0.20f;
        /// <summary>
        /// 玩家中心和店門那一面牆保持的距離：「離開」的按壓目標會從門面往店內伸出 0.2 公尺，鏡頭不能進到它裡面。
        /// </summary>
        public const float DoorWallMargin = 0.35f;

        // 走道淨寬的來源：客人能互相錯身的主走道寬 90–120 cm、其他走道 60–90 cm [T1]；交接要求走道淨寬至少 0.9 公尺。

        /// <summary>主走道（東西兩排椅背之間，入口到吧台前）的淨寬 2.00 公尺：比主走道的 90–120 cm [T1] 寬，進門的地方留得鬆一點。</summary>
        public static float MainAisleWidth => Width - 2f * ChairBackFromWall;
        /// <summary>
        /// 吧台前面（西排椅背到吧台）的走道淨寬 1.48 公尺：主走道 90–120 cm [T1] 再加上吧台前站著等餐的人
        /// （客人和店員會錯身的地方約 120 cm，RAWMAN 的專欄 [R1]）。
        /// </summary>
        public static float CounterAisleWidth => CounterFrontX - (-HalfWidth + ChairBackFromWall);
        /// <summary>約會桌旁的走道（桌子東緣到吧台，中間沒有東西）的淨寬 2.55 公尺。</summary>
        public static float DateAisleWidth => CounterFrontX - (DateTableCenterX + TableWidth / 2f);

        /// <summary>
        /// 可走範圍：客席（西牆到吧台前）和東牆座位區兩塊長方形，扣掉每件家具（往外加上留的距離）、櫥窗前的盆栽和兩張吧台椅。
        /// 桌子之間 0.30 公尺寬的空隙也在範圍內（坐卡座的人從這裡進出）。
        /// <para>
        /// barOpen = false（平常）：吧台裡面不能進去，矮門關著。
        /// barOpen = true（借吧台、「一日店長」）：矮門打開，多了進吧台的通道（<see cref="CounterEntry"/>）和吧台後面的工作走道
        /// （<see cref="CounterWorkArea"/>）。換可走範圍由 <c>CafeBar.SetOpen</c> 做。
        /// </para>
        /// </summary>
        public static RectWalkableArea CreateWalkable(bool barOpen = false)
        {
            var area = new RectWalkableArea()
                .AddArea(-HalfWidth + WallMargin, CounterFrontX - FurnitureClearance, DoorWallMargin, Depth - WallMargin)
                .AddArea(CounterFrontX - FurnitureClearance - 0.05f, HalfWidth - WallMargin, DoorWallMargin, CounterSouthZ - FurnitureClearance);
            if (barOpen)
            {
                // 通道：從主走道（吧台正面以西）往東，穿過吧台北端和北牆之間，接到工作走道
                area.AddArea(CounterFrontX - FurnitureClearance - 0.05f, CounterWorkArea.xMin + FurnitureClearance + 0.05f,
                    CounterNorthZ + FurnitureClearance, Depth - WallMargin);
                area.AddArea(CounterWorkArea.xMin + FurnitureClearance, CounterWorkArea.xMax - FurnitureClearance,
                    CounterWorkArea.yMin + FurnitureClearance, Depth - WallMargin);
            }
            foreach (Footprint f in Furniture)
            {
                if (barOpen && f.Name == StaffGate.Name) continue;
                Rect b = f.Blocked;
                area.Block(b.xMin, b.xMax, b.yMin, b.yMax);
            }
            foreach (Vector3 plant in WindowPlants) area.BlockCircle(plant, WindowPlantRadius + FurnitureClearance);
            area.BlockCircle(HeroineBarStool, BarStoolBlockRadius + FurnitureClearance);
            area.BlockCircle(PlayerBarStool, BarStoolBlockRadius + FurnitureClearance);
            return area;
        }

        /// <summary>從客席走進吧台、走到手沖區前面的路線（矮門打開時）。</summary>
        public static Vector3[] PathIntoBar => new[]
        {
            new Vector3(CounterFrontX - 0.45f, 0f, CounterNorthZ + 0.42f),
            new Vector3(CounterWorkArea.xMin + 0.40f, 0f, CounterNorthZ + 0.42f),
            new Vector3(CounterWorkArea.xMin + 0.40f, 0f, BarToWorld(Barista.BaristaLayout.ServingSpot).z),
            new Vector3(CounterWorkArea.xMin + 0.40f, 0f, BarOrigin.z + 0.5f),
        };

        /// <summary>從 start 走到 heroine_table 的路線（轉角的點）：主走道 → 吧台前 → 約會桌旁。</summary>
        public static readonly Vector3[] PathToHeroineTable =
        {
            StartSpot, new Vector3(-0.25f, 0f, 5.80f), new Vector3(-0.90f, 0f, 6.90f), HeroineTableSpot,
        };

        /// <summary>室內的範圍（牆的內面；高度到天花板）。窗外的街景不算在裡面。</summary>
        public static Bounds InteriorBounds => new Bounds(new Vector3(0f, CeilingHeight / 2f, Depth / 2f), new Vector3(Width, CeilingHeight, Depth));

        /// <summary>1 坪的面積（平方公尺）：約 3.3 m² [A2]。</summary>
        public const float SquareMetersPerTsubo = 3.3f;
        public static float FloorArea => Width * Depth;
    }
}
