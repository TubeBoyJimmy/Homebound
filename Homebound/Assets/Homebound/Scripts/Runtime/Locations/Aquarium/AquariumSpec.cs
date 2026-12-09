using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 水族館（地點 aquarium）的尺寸與配置：夜間開館的水族館，大水槽的展示廳。兩個主角下班後並肩坐在大水槽前的長椅上看魚、聊天。
    /// 展示廳寬 12 公尺、入口到大水槽的壓克力面 9.5 公尺；北面一整面是寬 8.0 × 高 3.5 公尺的壓克力大水槽，水槽裡有沙丁魚群、魟魚、鯊魚、海龜；
    /// 前排三張有靠背的長椅（中間是約會用的兩人座）、後排兩側各一張，共 12 席；兩側是水母的圓柱水槽和牆面水槽。
    /// <para>
    /// 數字後面註明來源（2026-12-09 查的公開資料；只在搜尋摘要裡看到、沒有打開原頁的數字標「摘要」）；「推估」是沒有查到可靠來源。
    /// [W1] 政府廣報「Highlighting Japan」2011-11（沖繩美ら海水族館「黒潮の海」：窗高 8.2 m、寬 22.5 m、厚 60 cm，日プラ製；摘要）
    ///      https://www.gov-online.go.jp/eng/publicity/book/hlj/html/201111/201111_06j.html
    /// [W2] 菱光「水槽パネルの歴史」（1966 年上野動物園水族館的大水槽窗：寬 6 m、高 2.2 m、厚 70 mm；摘要）
    ///      https://www.kkryoko.co.jp/products/acrytec/acrytec04.html
    /// [W3] アクアワールド茨城県大洗水族館 2020 年改裝（クラゲ大水槽：寬約 4.3 m、高約 2 m、水量約 20 t；摘要）
    ///      https://travel.watch.impress.co.jp/docs/news/1278719.html
    /// [W4] 越前松島水族館 2025 年改裝（大水槽展示室「光の揺らぎを床面に投影する演出」；摘要） https://newscast.jp/news/6726993
    /// [B1] 山口縣福祉のまちづくり整備指針（ベンチの座面の高さは 40–45 cm 程度；摘要）
    ///      https://www.pref.yamaguchi.lg.jp/uploaded/attachment/112527.pdf
    /// [B2] 石川縣バリアフリー手引き（腰掛け板の高さ 一般用 40–45 cm；摘要） https://www.pref.ishikawa.lg.jp/kenju/bf-tebiki/documents/0503.pdf
    /// [A1] 厚生勞働省資料（廊下の幅 義務基準 120 cm 以上、誘導基準 180 cm 以上；摘要） https://www.mhlw.go.jp/content/12200000/001501838.pdf
    /// [A2] 鳥取縣バリアフリー手冊（車椅子使用者同士がすれ違える幅は 180 cm 以上；摘要） https://www.pref.tottori.lg.jp/secure/1297716/0921manual-19-23.pdf
    /// [F1] 三重縣水產研究所（マイワシ：熊野灘の成魚 20–22 cm；摘要） https://www.pref.mie.lg.jp/suigi/hp/84615017158.htm
    /// [F2] 北海道立總合研究機構（マイワシ：全長約 25 cm に達する；摘要） https://www.hro.or.jp/upload/36172/o7u1kr0000000dcv.pdf
    /// [F3] 愛知縣水產試驗場（アカエイ：體幅 雌約 70 cm、雄約 50 cm；摘要） https://www.pref.aichi.jp/uploaded/attachment/46068.pdf
    /// [F4] Honda 釣魚圖鑑（アカエイ：體盤長 90 cm に達する；摘要） https://www.honda.co.jp/fishing/picture-book/akaei/
    /// [F5] 環境イノベーション情報機構（アカウミガメ：體長は 1 m くらいになる；摘要） https://eic.or.jp/ecoterm/?act=view&amp;serial=28
    /// [F6] 加茂水族館クラゲ図鑑（ミズクラゲ：傘徑最大約 40 cm；摘要） https://kamo-kurage.jp/shonaizukan/mizukurage
    /// </para>
    /// 座標：入口那面牆（南牆）的室內面是 z = 0，往廳內是 +Z；大水槽的壓克力面（觀眾那一側）是 z = <see cref="Depth"/>；中線是 x = 0；地板 y = 0。
    /// 家具的佔地（<see cref="Footprint"/>）同時決定碰撞體和可走範圍要扣掉的長方形，兩者不會對不上。
    /// </summary>
    public static class AquariumSpec
    {
        // ---- 介面：這些名稱是合約，流程的程式照這些名稱來找 ----

        public const string LocationId = "aquarium";
        public const string DisplayName = "水族館";
        /// <summary>約會長椅上她坐的那一格（西邊那格）：SeatSpot 的物件名稱。</summary>
        public const string HeroineDateSeatName = "date_seat_heroine";
        /// <summary>約會長椅上玩家坐的那一格（東邊那格，緊鄰她）：SeatSpot 的物件名稱。</summary>
        public const string PlayerDateSeatName = "date_seat_player";
        /// <summary>約會長椅正後方、走道上的站立位置（出生點的 id）。</summary>
        public const string HeroineBenchSpawnId = "heroine_bench";
        /// <summary>其他座位的物件名稱（和其他地點一樣）。</summary>
        public const string SeatObjectName = "座位";

        // 魚種（FishMarker 的 SpeciesId／DisplayName）
        public const string SardinesId = "sardines";
        public const string RayId = "ray";
        public const string SharkId = "shark";
        public const string TurtleId = "turtle";
        public const string JellyfishId = "jellyfish";
        public const string SardinesName = "沙丁魚群";
        public const string RayName = "魟魚";
        public const string SharkName = "鯊魚";
        public const string TurtleName = "海龜";
        public const string JellyfishName = "水母";

        /// <summary>五種魚的 id 和顯示名稱（合約的表）。</summary>
        public static readonly (string Id, string Name)[] Species =
        {
            (SardinesId, SardinesName), (RayId, RayName), (SharkId, SharkName), (TurtleId, TurtleName), (JellyfishId, JellyfishName),
        };

        // ---- 展示廳 ----

        /// <summary>展示廳的寬 12 公尺（推估）：大水槽的窗寬 8 公尺，兩側各留 2 公尺給水母的水槽和解說牌。</summary>
        public const float Width = 12.0f;
        public const float HalfWidth = Width / 2f;
        /// <summary>
        /// 入口那面牆到大水槽壓克力面的距離 9.5 公尺（推估）：入口 → 後排長椅 → 前排長椅（離壓克力 3.9 公尺，交辦指定 3–5 公尺）→ 窗前 3.7 公尺的觀覽區。
        /// </summary>
        public const float Depth = 9.5f;
        /// <summary>
        /// 天花板高 4.8 公尺（推估：沒有查到水族館大水槽展示室的公開數字）。窗的上緣 3.95 公尺，上面留 0.85 公尺給水槽上方的梁和設備。
        /// 法定下限是 2.1 m（建築基準法施行令第 21 條）。
        /// </summary>
        public const float CeilingHeight = 4.8f;
        /// <summary>牆的厚度（推估）。</summary>
        public const float WallThickness = 0.30f;

        // ---- 大水槽 ----

        /// <summary>
        /// 壓克力窗（觀眾看到的那一面）寬 8.0、高 3.5 公尺：交辦指定「寬 8 m 左右、高 3–4 m」。
        /// 參考範圍：1966 年上野動物園水族館的大水槽窗寬 6 m、高 2.2 m [W2]；沖繩美ら海「黒潮の海」寬 22.5 m、高 8.2 m [W1]。
        /// </summary>
        public const float WindowWidth = 8.0f;
        public const float HalfWindowWidth = WindowWidth / 2f;
        /// <summary>窗的下緣離地 0.45 公尺（推估）：坐著的人（眼睛 1.15 m）也看得到沙地；窗下是一道矮牆。</summary>
        public const float WindowBottom = 0.45f;
        public const float WindowTop = WindowBottom + 3.5f;
        public const float WindowHeight = WindowTop - WindowBottom;
        /// <summary>
        /// 壓克力厚 0.25 公尺（推估）：厚度跟著水深走——水深約 10 m 的美ら海是 60 cm [W1]，上野的窗高 2.2 m 是 70 mm [W2]；這個水槽水深 4.3 m，取中間偏低。
        /// </summary>
        public const float AcrylicThickness = 0.25f;
        /// <summary>壓克力面（觀眾那一側）的 z。</summary>
        public const float AcrylicFaceZ = Depth;
        /// <summary>壓克力的水那一側（水從這裡開始）的 z。</summary>
        public const float WaterFrontZ = Depth + AcrylicThickness;
        /// <summary>水槽內部寬 10 公尺（推估）：比窗寬，斜著看時看不到側壁。</summary>
        public const float TankWidth = 10.0f;
        public const float HalfTankWidth = TankWidth / 2f;
        /// <summary>水槽前後的深度（壓克力到後壁）7 公尺（推估）。</summary>
        public const float TankLength = 7.0f;
        public const float TankBackZ = WaterFrontZ + TankLength;
        /// <summary>水槽的沙地 y = 0.30（比窗的下緣低 15 公分，窗的下緣看得到一條沙）、水面 y = 4.60（比窗的上緣高，從窗口往上看得到水面的反光）。推估。</summary>
        public const float TankFloorY = 0.30f;
        public const float WaterSurfaceY = 4.60f;
        /// <summary>水槽裡的水（魚只在這裡面游）。</summary>
        public static Bounds TankWater => new Bounds(new Vector3(0f, (TankFloorY + WaterSurfaceY) / 2f, (WaterFrontZ + TankBackZ) / 2f),
            new Vector3(TankWidth, WaterSurfaceY - TankFloorY, TankLength));
        /// <summary>水量（立方公尺 ≈ 公噸）：10 × 7 × 4.3 ≈ 300 t，和中型水族館的大水槽同一個等級（すみだ水族館的大水槽 350 t、京都水族館「京の海」500 t，摘要）。</summary>
        public static float TankVolume => TankWidth * TankLength * (WaterSurfaceY - TankFloorY);

        // ---- 出入口 ----

        /// <summary>
        /// 展示廳的出入口（沒有門的開口）寬 2.4、高 2.6 公尺（推估）：比輪椅可以錯身的 1.8 m [A1][A2] 寬，「離開」的按壓目標（寬 1.4 m）整個在開口裡。
        /// 外面是暗暗的走廊（不做內部，只看得到一點）。
        /// </summary>
        public const float EntranceCenterX = 0f;
        public const float EntranceWidth = 2.4f;
        public const float EntranceHeight = 2.6f;
        public const float EntranceLeftX = EntranceCenterX - EntranceWidth / 2f;
        public const float EntranceRightX = EntranceCenterX + EntranceWidth / 2f;
        /// <summary>入口外的走廊：長 4 公尺、天花板 2.8 公尺（推估）。</summary>
        public const float CorridorLength = 4.0f;
        public const float CorridorHeight = 2.8f;

        // ---- 長椅（有靠背的觀覽長椅，前面封到地板） ----

        /// <summary>座面高 = 電車長椅的座面高（她的坐姿照這個高度調的；公共設施的建議 40–45 cm [B1][B2]，遊戲裡一律用 0.46，見 CafeSpec.BanquetteSeatHeight）。</summary>
        public const float SeatHeight = TrainCarSpec.SeatSurfaceHeight;
        /// <summary>座墊深 0.44 公尺（交辦指定 0.40–0.46；她的大腿長 0.362 m，膝蓋要在座墊前緣前面至少 3 公分）。</summary>
        public const float CushionDepth = 0.44f;
        public const float CushionThickness = 0.10f;
        /// <summary>每人寬 0.60 公尺：相鄰兩格中心相距 0.60（合約 0.55–0.65）。</summary>
        public const float CellWidth = 0.60f;
        /// <summary>靠背（含背板）厚 0.10、頂端離地 0.78 公尺（推估；電車長椅的靠背頂端 0.80，坐著的眼睛 1.15 m 看得過去）。</summary>
        public const float BackrestThickness = 0.10f;
        public const float BackrestTop = 0.78f;
        /// <summary>長椅兩端的側板（兼扶手）厚 0.05、高 0.62 公尺（推估）。</summary>
        public const float EndPanel = 0.05f;
        public const float EndPanelTop = 0.62f;
        /// <summary>座墊之間的縫（看得出一格一格）。</summary>
        public const float CellSeam = 0.008f;
        /// <summary>長椅整體的深度（靠背＋座墊）。</summary>
        public const float BenchDepth = BackrestThickness + CushionDepth;
        /// <summary>有靠背：臀部位置比座墊中心往後 深 ÷ 2 − 0.13（TrainCarSpec.HipsFromBackrest）= 0.09 公尺。</summary>
        public const float HipsBackOffset = CushionDepth / 2f - TrainCarSpec.HipsFromBackrest;
        /// <summary>她的大腿（髖到膝）長 0.362 公尺（交辦）：膝蓋要在座墊前緣前面至少 3 公分。</summary>
        public const float ThighLength = 0.362f;
        public const float KneeClearance = 0.03f;
        /// <summary>膝蓋在座墊前緣前面多少（公尺）：−0.09 + 0.362 − 0.22 = 0.052。</summary>
        public static float KneeAheadOfFrontEdge => -HipsBackOffset + ThighLength - CushionDepth / 2f;
        /// <summary>站起來時往前（往水槽）離開座墊中心多遠：座墊前緣 0.22 + 留給家具的距離 0.15 之外。</summary>
        public const float StandForward = 0.50f;
        /// <summary>長椅的底座：踢腳往內縮 3 公分、高 5 公分；前板和座墊前緣切齊往後 1.2 公分。</summary>
        public const float ToeKickRecess = 0.03f;
        public const float ToeKickHeight = 0.05f;
        public const float FrontPanelSetback = 0.012f;

        /// <summary>前排長椅（約會長椅那一排）的座墊中心 z：離壓克力面 3.9 公尺（交辦指定 3–5 公尺）。</summary>
        public const float FrontRowZ = Depth - 3.90f;
        /// <summary>後排長椅的座墊中心 z：前排後面 2.0 公尺（兩排之間的走道淨寬 1.46 公尺）。</summary>
        public const float BackRowZ = FrontRowZ - 2.00f;
        /// <summary>兩側長椅的中心離中線多遠。</summary>
        public const float SideBenchX = 2.75f;

        /// <summary>一張長椅：中心 x、座墊中心 z、幾格、是不是約會長椅。全部面向大水槽（+Z）。</summary>
        public readonly struct Bench
        {
            public readonly string Name;
            public readonly float CenterX;
            public readonly float SeatZ;
            public readonly int Cells;
            public readonly bool IsDate;

            public Bench(string name, float centerX, float seatZ, int cells, bool isDate)
            {
                Name = name;
                CenterX = centerX;
                SeatZ = seatZ;
                Cells = cells;
                IsDate = isDate;
            }

            public float CellsLength => Cells * CellWidth;
            public float Length => CellsLength + 2f * EndPanel;
            public float XMin => CenterX - Length / 2f;
            public float XMax => CenterX + Length / 2f;
            /// <summary>座墊前緣的 z。</summary>
            public float FrontZ => SeatZ + CushionDepth / 2f;
            /// <summary>靠背後面的 z。</summary>
            public float BackZ => SeatZ - CushionDepth / 2f - BackrestThickness;
            /// <summary>第 i 格座墊中心的 x（由西往東）。</summary>
            public float CellX(int i) => CenterX - CellsLength / 2f + CellWidth * (i + 0.5f);
            public Footprint Footprint => new Footprint(Name, XMin, XMax, BackZ, FrontZ, BackrestTop);
            /// <summary>靠背碰撞體的名字。</summary>
            public string BackName => Name + "的靠背";
        }

        /// <summary>全部 5 張長椅：約會長椅（前排正中間）、前排兩側、後排兩側。</summary>
        public static readonly Bench[] Benches =
        {
            new Bench("約會長椅", 0f, FrontRowZ, 2, true),
            new Bench("前排西側長椅", -SideBenchX, FrontRowZ, 3, false),
            new Bench("前排東側長椅", SideBenchX, FrontRowZ, 3, false),
            new Bench("後排西側長椅", -SideBenchX, BackRowZ, 2, false),
            new Bench("後排東側長椅", SideBenchX, BackRowZ, 2, false),
        };

        public static Bench DateBench => Benches[0];

        /// <summary>一個座位：座墊中心正下方的地板（SitPosition）、面向、站起來的位置（<c>SeatSpot.Configure</c> 的參數）。</summary>
        public readonly struct Seat
        {
            public readonly string Name;
            public readonly int BenchIndex;
            /// <summary>座墊中心正下方的地板（y = 0）：就是 <c>SeatSpot.SitPosition</c>。</summary>
            public readonly Vector3 Center;
            public readonly bool IsDate;

            public Seat(string name, int benchIndex, Vector3 center, bool isDate)
            {
                Name = name;
                BenchIndex = benchIndex;
                Center = new Vector3(center.x, 0f, center.z);
                IsDate = isDate;
            }

            public Vector3 Facing => Vector3.forward;
            public Vector3 Right => Vector3.Cross(Vector3.up, Facing);
            public Vector3 SitPosition => Center;
            public float StandOffset => StandForward;
            public float StandSideOffset => 0f;
            /// <summary>站起來之後站的位置（同 <c>SeatSpot.StandPosition</c>）。</summary>
            public Vector3 StandPosition => Center + Facing * StandOffset + Right * StandSideOffset;
            /// <summary>座墊（方塊）的中心。</summary>
            public Vector3 CushionCenter => new Vector3(Center.x, SeatHeight - CushionThickness / 2f, Center.z);
            /// <summary>臀部（髖關節）的位置（同 <c>SeatSpot.HipsPoint</c>）。</summary>
            public Vector3 HipsPoint => CushionCenter - Facing * HipsBackOffset;
        }

        /// <summary>全部 12 個座位（每張長椅由西往東）。約會長椅西邊那格是她的，東邊那格是玩家的。</summary>
        public static readonly Seat[] Seats = BuildSeats();

        static Seat[] BuildSeats()
        {
            var list = new List<Seat>();
            for (int b = 0; b < Benches.Length; b++)
            {
                Bench bench = Benches[b];
                for (int i = 0; i < bench.Cells; i++)
                {
                    string name = !bench.IsDate ? SeatObjectName : i == 0 ? HeroineDateSeatName : PlayerDateSeatName;
                    list.Add(new Seat(name, b, new Vector3(bench.CellX(i), 0f, bench.SeatZ), bench.IsDate));
                }
            }
            return list.ToArray();
        }

        public static Seat HeroineDateSeat => FindSeat(HeroineDateSeatName);
        public static Seat PlayerDateSeat => FindSeat(PlayerDateSeatName);

        static Seat FindSeat(string name)
        {
            foreach (Seat s in Seats)
                if (s.Name == name) return s;
            throw new KeyNotFoundException(name);
        }

        // ---- 水母的水槽 ----

        /// <summary>
        /// 水母的圓柱水槽（兩座，展示廳前面兩個角落、離側牆 15 公分）：水柱直徑 1.0 公尺、底座直徑 1.2 公尺、底座高 0.55、水柱上緣 2.55、頂蓋到 2.75 公尺（推估）。
        /// 參考：大洗水族館的水母大水槽寬約 4.3 m、高約 2 m [W3]，這裡是小型的圓柱水槽。
        /// 靠牆放：可走範圍不會沿著牆從水槽後面擠過去。
        /// </summary>
        public static readonly Vector3[] JellyColumns = { new Vector3(-5.25f, 0f, 6.85f), new Vector3(5.25f, 0f, 6.85f) };
        public const float JellyColumnRadius = 0.50f;
        public const float JellyColumnBaseRadius = 0.60f;
        public const float JellyColumnBaseTop = 0.55f;
        public const float JellyColumnWaterTop = 2.55f;
        public const float JellyColumnCapTop = 2.75f;

        /// <summary>
        /// 側牆上的水母水槽（兩座，靠入口那一段的東西兩面牆）：窗寬 1.6、下緣 0.90、上緣 2.00 公尺，嵌進牆裡、水深（往牆裡）0.6 公尺（推估）。
        /// 窗面和牆面切齊（不凸出，可走範圍照一般的牆留距離）。
        /// </summary>
        public const float WallTankCenterZ = 3.00f;
        public const float WallTankWidth = 1.6f;
        public const float WallTankBottom = 0.90f;
        public const float WallTankTop = 2.00f;
        public const float WallTankDepth = 0.60f;

        /// <summary>每個水母水槽裡的水母數：圓柱 7 隻、牆面 6 隻。傘徑 0.16–0.26 公尺（ミズクラゲ傘徑最大約 40 cm [F6]，展示的多半比較小，推估）。</summary>
        public const int JelliesPerColumn = 7;
        public const int JelliesPerWallTank = 6;
        public const float JellyBellMinDiameter = 0.16f;
        public const float JellyBellMaxDiameter = 0.26f;
        /// <summary>一個水槽裡整群水母一起慢慢上下漂：振幅、週期（秒）。</summary>
        public const float JellyDriftAmplitude = 0.10f;
        public const float JellyDriftPeriod = 23f;

        /// <summary>一個水母水槽裡水母活動的範圍（中心、半徑或半寬、上下範圍）：圓柱是圓、牆面是長方形。</summary>
        public readonly struct JellyTank
        {
            public readonly string Name;
            public readonly Vector3 Center;
            public readonly bool IsColumn;
            /// <summary>水的範圍（水母要在這裡面）。</summary>
            public readonly Bounds Water;
            public readonly int Count;
            public readonly float DriftPhase;

            public JellyTank(string name, Vector3 center, bool isColumn, Bounds water, int count, float driftPhase)
            {
                Name = name;
                Center = center;
                IsColumn = isColumn;
                Water = water;
                Count = count;
                DriftPhase = driftPhase;
            }

            /// <summary>整群水母在時間 t 的上下漂（公尺）：FishMarker 和著色器用同一個式子。</summary>
            public float Drift(float t) => JellyDrift(t, DriftPhase);
        }

        public static float JellyDrift(float t, float phase) => JellyDriftAmplitude * Mathf.Sin(t * (2f * Mathf.PI / JellyDriftPeriod) + phase);

        /// <summary>四個水母水槽：西、東的圓柱，西、東的牆面水槽。</summary>
        public static readonly JellyTank[] JellyTanks = BuildJellyTanks();

        static JellyTank[] BuildJellyTanks()
        {
            float columnMid = (JellyColumnBaseTop + JellyColumnWaterTop) / 2f;
            float columnHeight = JellyColumnWaterTop - JellyColumnBaseTop;
            float wallMid = (WallTankBottom + WallTankTop) / 2f;
            float wallHeight = WallTankTop - WallTankBottom;
            var list = new List<JellyTank>();
            string[] side = { "西", "東" };
            for (int i = 0; i < JellyColumns.Length; i++)
            {
                Vector3 c = JellyColumns[i];
                list.Add(new JellyTank($"水母的圓柱水槽（{side[i]}）", new Vector3(c.x, columnMid, c.z), true,
                    new Bounds(new Vector3(c.x, columnMid, c.z), new Vector3(2f * JellyColumnRadius, columnHeight, 2f * JellyColumnRadius)), JelliesPerColumn, 0.7f + 2.1f * i));
            }
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f;
                float x = s * (HalfWidth + WallTankDepth / 2f);
                list.Add(new JellyTank($"水母的牆面水槽（{side[i]}）", new Vector3(x, wallMid, WallTankCenterZ), false,
                    new Bounds(new Vector3(x, wallMid, WallTankCenterZ), new Vector3(WallTankDepth, wallHeight, WallTankWidth)), JelliesPerWallTank, 3.9f + 1.3f * i));
            }
            return list.ToArray();
        }

        // ---- 家具的佔地 ----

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
        }

        /// <summary>所有實心的家具（碰撞體的名字就是 <see cref="Footprint.Name"/>）：5 張長椅。水母的圓柱水槽是圓的，另外用 <see cref="JellyColumns"/>。</summary>
        public static readonly Footprint[] Furniture = BuildFurniture();

        static Footprint[] BuildFurniture()
        {
            var list = new List<Footprint>();
            foreach (Bench b in Benches) list.Add(b.Footprint);
            return list.ToArray();
        }

        // ---- 出生點、站著的人 ----

        /// <summary>start：入口內側 1.0 公尺、面向廳內（+Z，背對入口）。流程會在它正後方 1.0 公尺、高 1.2 公尺放「離開」的按壓目標。</summary>
        public static readonly Vector3 StartSpot = new Vector3(EntranceCenterX, 0f, 1.00f);
        public const float StartYaw = 0f;
        /// <summary>「離開」的按壓目標（由流程放，這裡只記數字給測試用）：start 正後方多遠、多高、多大（寬 × 高 × 深）。</summary>
        public const float ExitBehindStart = 1.0f;
        public const float ExitHeight = 1.2f;
        public static readonly Vector3 ExitSize = new Vector3(1.4f, 2.4f, 0.4f);
        public static Vector3 ExitCenter => StartSpot - Quaternion.Euler(0f, StartYaw, 0f) * Vector3.forward * ExitBehindStart + Vector3.up * ExitHeight;

        /// <summary>heroine_bench 在約會長椅座墊中心正後方多遠（中線上，靠背後面的走道）。</summary>
        public const float HeroineBenchBehind = 0.80f;
        /// <summary>
        /// heroine_bench：約會長椅正後方的走道上、兩格座位的正中間，面向長椅和大水槽（+Z）。
        /// 兩個約會座位離它都是 0.85 公尺（合約 1.0 m 以內；乘客系統不會把人放在 heroine_* 出生點 1.2 公尺內的座位，所以這兩格一定是空的）；
        /// 玩家的座位離它超過 0.6 公尺（她站著時的走路範圍）、玩家往前（往水槽）站起來，她站在這裡時你照樣能從長椅東側繞過去坐下、站起。
        /// </summary>
        public static readonly Vector3 HeroineBenchSpot = new Vector3(DateBench.CenterX, 0f, FrontRowZ - HeroineBenchBehind);
        public const float HeroineBenchYaw = 0f;

        /// <summary>站著看魚的人（PassengerSpot）：位置和面向（度，0 = +Z）。都不在約會長椅和大水槽之間，也不在走道的正中間。</summary>
        public static readonly (Vector3 Position, float Yaw)[] StandingSpots =
        {
            // 兩座圓柱水槽的內側（面向水槽）
            (new Vector3(JellyColumns[0].x + 1.05f, 0f, JellyColumns[0].z), 270f),
            (new Vector3(JellyColumns[1].x - 1.05f, 0f, JellyColumns[1].z), 90f),
            // 大水槽的兩側、貼著壓克力看（在約會長椅看出去的範圍外面）
            (new Vector3(-4.20f, 0f, Depth - 0.65f), 10f),
            (new Vector3(4.20f, 0f, Depth - 0.65f), 350f),
            // 側牆的水母水槽前面（面向牆）
            (new Vector3(-HalfWidth + 0.95f, 0f, WallTankCenterZ), 270f),
            (new Vector3(HalfWidth - 0.95f, 0f, WallTankCenterZ), 90f),
        };

        // ---- 燈（兩種光的顏色、強度在這裡調） ----

        /// <summary>
        /// 水槽的藍光（會投影子的那一盞）：放在壓克力後面的水裡、窗的上半，往廳裡的長椅照（窗框的影子就是窗的形狀）。
        /// 顏色是淺青藍，強度照截圖調（人的臉從正面被照到、身後有長長的影子）。
        /// 第二版（2026-12-09）：加了會動的水波光影 cookie（AquariumLighting.CausticCookieFloor 等），cookie 平均只有六成左右的亮度，
        /// 所以強度從 9 提高到 14（平均亮度和以前差不多，水紋亮的地方比較亮）。臉上的燈、環境光等其他燈的數字在 AquariumLighting 最上面。
        /// </summary>
        public static readonly Color TankLightColor = new Color(0.42f, 0.72f, 1.00f);
        public const float TankLightIntensity = 14.0f;
        public static readonly Vector3 TankLightPosition = new Vector3(0f, 3.45f, Depth + 0.55f);
        public static readonly Vector3 TankLightTarget = new Vector3(0f, 0.30f, 4.6f);
        public const float TankLightRange = 16f;
        public const float TankLightAngle = 112f;
        /// <summary>水槽的散光（不投影子）：窗前、比較暗、範圍大，讓牆和天花板不至於全黑。</summary>
        public static readonly Color TankFillColor = new Color(0.30f, 0.55f, 0.95f);
        public const float TankFillIntensity = 3.2f;
        public static readonly Vector3 TankFillPosition = new Vector3(0f, 2.6f, Depth - 0.6f);
        public const float TankFillRange = 13f;
        /// <summary>
        /// 約會長椅的補光（不投影子、偏暖白、弱一點）：天花板上的小投射燈，從長椅的前上方照坐著的人的臉，不然只剩藍色的剪影。
        /// 色溫約 3500 K 的暖白。
        /// </summary>
        public static readonly Color DateFillColor = new Color(1.00f, 0.86f, 0.72f);
        public const float DateFillIntensity = 3.2f;
        public static readonly Vector3 DateFillPosition = new Vector3(0f, CeilingHeight - 0.12f, FrontRowZ + 1.70f);
        public static readonly Vector3 DateFillTarget = new Vector3(0f, 0.95f, FrontRowZ - 0.05f);
        public const float DateFillRange = 7.0f;
        public const float DateFillAngle = 48f;

        // ---- 可走範圍 ----

        /// <summary>可走範圍和家具之間留的距離：頭的半徑 0.12 公尺再加 3 公分（地點的共通檢查用半徑 0.12 的膠囊）。</summary>
        public const float FurnitureClearance = 0.15f;
        /// <summary>玩家中心和側牆保持的距離。</summary>
        public const float WallMargin = 0.20f;
        /// <summary>玩家中心和入口那面牆保持的距離：「離開」的按壓目標會從牆面往廳內伸出 0.2 公尺，鏡頭不能進到它裡面。</summary>
        public const float EntranceWallMargin = 0.35f;
        /// <summary>玩家中心和壓克力面保持的距離（可以走到窗前，但鏡頭不會貼到壓克力上）。</summary>
        public const float AcrylicMargin = 0.30f;

        /// <summary>
        /// 可走範圍：整個展示廳（離牆、離壓克力留距離）扣掉每張長椅（往外加 <see cref="FurnitureClearance"/>）和兩座圓柱水槽（圓）。
        /// 地面整片是平的（y = 0，沒有階梯）。入口外的走廊不在範圍內。
        /// </summary>
        public static RectWalkableArea CreateWalkable()
        {
            var area = new RectWalkableArea().AddArea(-HalfWidth + WallMargin, HalfWidth - WallMargin, EntranceWallMargin, Depth - AcrylicMargin);
            foreach (Footprint f in Furniture)
            {
                Rect b = f.Blocked;
                area.Block(b.xMin, b.xMax, b.yMin, b.yMax);
            }
            foreach (Vector3 c in JellyColumns) area.BlockCircle(c, JellyColumnBaseRadius + FurnitureClearance);
            return area;
        }

        /// <summary>從 start 走到 heroine_bench 的路線：中間的走道直直往前。</summary>
        public static readonly Vector3[] PathToHeroineBench = { StartSpot, HeroineBenchSpot };

        /// <summary>從 start 走到玩家座位站起來的位置：中間的走道 → 約會長椅和東側長椅之間的空隙 → 長椅前面。</summary>
        public static Vector3[] PathToPlayerSeat => new[]
        {
            StartSpot, new Vector3(GapEastCenterX, 0f, BackRowZ), new Vector3(GapEastCenterX, 0f, FrontRowZ + 0.55f), PlayerDateSeat.StandPosition,
        };

        /// <summary>約會長椅和東側長椅之間空隙的中線 x。</summary>
        public static float GapEastCenterX => (DateBench.XMax + Benches[2].XMin) / 2f;

        // 走道淨寬的來源：廊下の幅 義務基準 120 cm、誘導基準 180 cm [A1]；交辦要求走道淨寬至少 0.9 公尺。

        /// <summary>中間走道（後排兩張長椅之間）的淨寬。</summary>
        public static float CenterAisleWidth => Benches[4].XMin - Benches[3].XMax;
        /// <summary>約會長椅和兩側長椅之間的空隙（淨寬）。</summary>
        public static float DateBenchGapWidth => Mathf.Min(Benches[2].XMin - DateBench.XMax, DateBench.XMin - Benches[1].XMax);
        /// <summary>前後兩排之間的走道淨寬。</summary>
        public static float RowAisleWidth => FrontRowZ - CushionDepth / 2f - BackrestThickness - (BackRowZ + CushionDepth / 2f);
        /// <summary>長椅兩端到側牆的走道淨寬（最窄的那一張）。</summary>
        public static float SideAisleWidth => HalfWidth - Mathf.Max(-Benches[1].XMin, Benches[2].XMax);
        /// <summary>前排長椅的前緣到壓克力面（窗前的觀覽區）。</summary>
        public static float ViewingAreaDepth => Depth - (FrontRowZ + CushionDepth / 2f);

        /// <summary>室內的範圍（牆的內面；高度到天花板）。水槽、走廊不算在裡面。</summary>
        public static Bounds InteriorBounds => new Bounds(new Vector3(0f, CeilingHeight / 2f, Depth / 2f), new Vector3(Width, CeilingHeight, Depth));

        // ---- 魚 ----

        /// <summary>沙丁魚（マイワシ）的全長 0.22 公尺：成魚 20–22 cm [F1]、最大約 25 cm [F2]。</summary>
        public const float SardineLength = 0.22f;
        /// <summary>沙丁魚的數量（一整群，合成一個網格）。</summary>
        public const int SardineCount = 900;
        /// <summary>每條魚繞著魚群中心游的半徑範圍（公尺，推估）和上下的範圍（± 公尺）。</summary>
        public const float SchoolLaneMin = 0.40f;
        public const float SchoolLaneMax = 1.60f;
        public const float SchoolHalfHeight = 0.60f;
        /// <summary>每條魚的半徑會慢慢變大變小（著色器裡的「呼吸」）最多這麼多倍；上下另外還有 ± 這麼多公尺的波動。</summary>
        public const float SchoolBreathe = 1.10f;
        public const float SchoolWave = 0.12f;
        /// <summary>魚群的游速（公尺／秒，推估：約 2–3 倍體長）。</summary>
        public const float SchoolSwimSpeedMin = 0.45f;
        public const float SchoolSwimSpeedMax = 0.70f;
        /// <summary>魚群變形時東西向半徑最多放大到幾倍、南北向最多幾倍、上下最多拉長到幾倍、整群最多轉幾度（弧度）（<see cref="SchoolShapeAt"/>）。</summary>
        public const float SchoolMaxStretchX = 1.35f;
        public const float SchoolMaxStretchZ = 1.05f;
        public const float SchoolMaxHeightScale = 1.40f;
        public const float SchoolMaxTwist = 0.35f;
        /// <summary>魚群中心移動的範圍：東西 ± 1.55、上下 2.45 ± 0.45、南北 13.35 ± 0.45 公尺。</summary>
        public const float SchoolCenterY = 2.45f;
        public const float SchoolCenterZ = 13.35f;

        /// <summary>魚群中心在時間 t 的位置：在水槽中層慢慢移動（幾個不同週期的正弦疊起來，不會重複得很明顯）。</summary>
        public static Vector3 SchoolCenterAt(float t)
        {
            return new Vector3(
                1.25f * Mathf.Sin(t * 0.045f) + 0.30f * Mathf.Sin(t * 0.13f + 1.3f),
                SchoolCenterY + 0.45f * Mathf.Sin(t * 0.07f + 0.9f),
                SchoolCenterZ + 0.45f * Mathf.Sin(t * 0.038f + 2.1f));
        }

        /// <summary>
        /// 魚群在時間 t 的形狀：x = 東西向半徑的倍數、y = 南北向半徑的倍數、z = 上下的倍數、w = 魚群整體轉的角度（弧度）。
        /// 一下子是圓的一團、一下子拉成長條，一下子扁、一下子高（「會繞圈、變形」）。
        /// </summary>
        public static Vector4 SchoolShapeAt(float t)
        {
            float stretch = 0.5f + 0.5f * Mathf.Sin(t * 0.061f);
            float rx = Mathf.Lerp(0.95f, SchoolMaxStretchX, stretch);
            float rz = Mathf.Lerp(SchoolMaxStretchZ, 0.62f, stretch);
            float h = 1.0f + 0.40f * Mathf.Sin(t * 0.083f + 2.0f);
            return new Vector4(rx, rz, Mathf.Min(h, SchoolMaxHeightScale), SchoolMaxTwist * Mathf.Sin(t * 0.029f));
        }

        /// <summary>
        /// 魚群在時間 t 最外圍的範圍（保守的估計：每條魚都在最大的半徑、最大的呼吸、最高的上下）：測試用它確認整群不會游出水槽。
        /// </summary>
        public static Bounds SchoolExtentAt(float t)
        {
            Vector3 c = SchoolCenterAt(t);
            Vector4 s = SchoolShapeAt(t);
            float ex = SchoolLaneMax * SchoolBreathe * s.x;
            float ez = SchoolLaneMax * SchoolBreathe * s.y;
            float cos = Mathf.Abs(Mathf.Cos(s.w)), sin = Mathf.Abs(Mathf.Sin(s.w));
            float half = SardineLength * 0.6f;
            var size = new Vector3(2f * (cos * ex + sin * ez + half), 2f * (SchoolHalfHeight * s.z + SchoolWave + half), 2f * (sin * ex + cos * ez + half));
            return new Bounds(c, size);
        }

        /// <summary>鯊魚的全長 1.6 公尺（推估：中型水槽常見的ドチザメ、ツマグロ這一類）。</summary>
        public const float SharkLength = 1.6f;
        /// <summary>魟魚的體盤寬 1.0、體盤長 0.75、尾長 0.95 公尺：アカエイ的體幅雌約 70 cm [F3]、體盤長可達 90 cm [F4]，從長椅看得清楚、放大一點（推估）。</summary>
        public const float RayDiscWidth = 1.0f;
        public const float RayDiscLength = 0.75f;
        public const float RayTailLength = 0.95f;
        /// <summary>海龜的甲長 0.80、前鰭展開 1.25 公尺：アカウミガメ的體長約 1 m [F5]（推估）。</summary>
        public const float TurtleShellLength = 0.80f;
        public const float TurtleSpan = 1.25f;

        /// <summary>
        /// 大的動物：每一隻沿著一個封閉的橢圓慢慢游（<see cref="AquariumSwimLoop"/>）。半長、半寬、半高是身體（含鰭）的大小，
        /// 測試用它檢查身體不會穿出水槽。
        /// </summary>
        public readonly struct Animal
        {
            public readonly string Id;
            public readonly string Name;
            public readonly AquariumSwimLoop Loop;
            public readonly float HalfLength;
            public readonly float HalfWidth;
            public readonly float HalfHeight;
            /// <summary>FishMarker 的 GazeRadius（公尺）：這隻看起來大概多大。</summary>
            public readonly float GazeRadius;

            public Animal(string id, string name, AquariumSwimLoop loop, float halfLength, float halfWidth, float halfHeight, float gazeRadius)
            {
                Id = id;
                Name = name;
                Loop = loop;
                HalfLength = halfLength;
                HalfWidth = halfWidth;
                HalfHeight = halfHeight;
                GazeRadius = gazeRadius;
            }
        }

        /// <summary>
        /// 大水槽裡的大動物，由上往下分四層：鯊魚 2 隻（上層巡游）、魟魚 1 隻（坐著的眼睛上方滑過去，看得到白色的肚子和胸鰭的波動）、
        /// 海龜 1 隻（中層，會慢慢上下）、魟魚 1 隻（貼著沙地滑）。
        /// 都繞著水槽的中央往同一個方向游（逆時針，從上往下看）；同一層的兩隻半徑錯開、不同層的上下錯開，身體不會撞在一起，
        /// 也不會穿出水槽（AquariumSpecTests 逐秒檢查）。
        /// 轉彎時的傾斜：在眼睛上方的往圓心傾（繞到靠玻璃那一側時肚子朝觀眾）；貼著沙地的那隻魟魚在眼睛下方，反過來往外傾（背朝觀眾），
        /// 不然從長椅看過去只剩一條線。
        /// </summary>
        public static readonly Animal[] Animals =
        {
            new Animal(SharkId, SharkName, new AquariumSwimLoop(new Vector3(0.0f, 3.65f, 13.25f), 3.60f, 2.05f, 0.10f, 2f, 0.62f, 1f, 0.0f, 12f),
                SharkLength / 2f, 0.42f, 0.28f, 0.8f),
            new Animal(SharkId, SharkName, new AquariumSwimLoop(new Vector3(0.2f, 3.05f, 13.30f), 2.70f, 1.45f, 0.12f, 3f, 0.55f, 1f, 3.3f, 10f),
                SharkLength / 2f, 0.42f, 0.28f, 0.8f),
            new Animal(RayId, RayName, new AquariumSwimLoop(new Vector3(-0.2f, 2.30f, 13.20f), 3.20f, 1.75f, 0.06f, 2f, 0.38f, 1f, 1.2f, 12f),
                RayTailLength + RayDiscLength * 0.48f, RayDiscWidth / 2f, 0.20f, 0.6f),
            new Animal(TurtleId, TurtleName, new AquariumSwimLoop(new Vector3(0.1f, 1.55f, 13.20f), 2.00f, 1.00f, 0.15f, 1f, 0.30f, 1f, 2.4f, 8f),
                0.62f, TurtleSpan / 2f, 0.30f, 0.5f),
            new Animal(RayId, RayName, new AquariumSwimLoop(new Vector3(0.3f, 0.82f, 13.35f), 2.20f, 1.05f, 0.04f, 1f, 0.33f, 1f, 4.4f, -10f),
                RayTailLength + RayDiscLength * 0.48f, RayDiscWidth / 2f, 0.20f, 0.6f),
        };

        /// <summary>魚群的 FishMarker 的 GazeRadius（公尺）：整群大約這麼大。</summary>
        public const float SchoolGazeRadius = 1.8f;
        /// <summary>水母的 FishMarker 的 GazeRadius（公尺）：圓柱水槽的半徑左右。</summary>
        public const float JellyGazeRadius = 0.5f;
    }
}
