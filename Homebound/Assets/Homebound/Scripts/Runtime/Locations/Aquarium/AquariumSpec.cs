using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>水族館的區（參觀的順序）：入口通道 → 水母廳 → 大水槽廳 → 小魚缸的走廊（收尾，走回入口）。</summary>
    public enum AquariumZone
    {
        Corridor,
        JellyHall,
        TankHall,
        Finale,
    }

    /// <summary>
    /// 水族館（地點 aquarium）的尺寸與配置（第三版，2026-12-10 重新編排：更大、分區、座位合理）。
    /// 夜間開館的中型水族館，一圈參觀路線：
    /// <list type="number">
    /// <item><b>入口通道</b>（寬 3 m、長 11.7 m、天花板 3.0 m）：暗，牆腳一排導引燈、牆和天花板上淡淡的水波光；走到底左轉。</item>
    /// <item><b>水母廳</b>（10.2 × 8.7 m、天花板 3.4 m，比大廳暗、偏紫粉）：大中小三座圓柱水槽、兩座牆面水槽，沒有椅子。</item>
    /// <item><b>大水槽廳</b>（24 × 14 m、天花板 6.6 m）：從水母廳西北角的開口進來才看到整面大水槽（寬 16 × 高 5 m）。
    /// 窗前是一大片站著看的空地；廳的中間三張分開擺的無背長凳（約會的兩人座在正中間、離窗 6.5 m），窗的兩側各一座嵌在牆裡的水母水槽。</item>
    /// <item><b>小魚缸的走廊</b>（收尾）：從大水槽廳東南角出去，沿著一面小魚缸牆往南、再往西走回入口；路上經過紀念品店關著的門（之後的任務接）。</item>
    /// </list>
    /// 從前面壓低的天花板（3.0–3.4 m）走進 6.6 m 高的大廳，是建築上「先壓縮再放開」的做法，讓看到大水槽的那一下更開闊。
    /// <para>
    /// 數字後面註明來源（只在搜尋摘要裡看到、沒有打開原頁的標「摘要」；「推估」是沒有查到可靠來源）。完整的出處和對照表在工具資料夾的 results/reference.md。
    /// [W1] 政府廣報「Highlighting Japan」2011-11（沖繩美ら海「黒潮の海」：窗高 8.2 m、寬 22.5 m、厚 60 cm；摘要）
    /// [W2] 菱光「水槽パネルの歴史」（1966 年上野動物園水族館的大水槽窗：寬 6 m、高 2.2 m、厚 70 mm；摘要）
    /// [W5] 仙台うみの杜水族館「いのちきらめく うみ」：寬 14 m、水深 7.5 m（GLTJP 的介紹頁，讀過原文）
    /// [W6] Georgia Aquarium「Ocean Voyager」：窗高 23 ft、寬 61 ft、厚 2 ft（約 7.0 × 18.6 m、0.61 m；官網，讀過原文）
    /// [W7] Monterey Bay Aquarium「Open Sea」：窗長 56 ft、高 17 ft（約 17 × 5.2 m；摘要）
    /// [V1] THX 的建議：最好的座位看出去畫面約 40°，最遠約 28°；視角越寬臨場感越強，約 80° 到頂（Wikipedia「Optimum HDTV viewing distance」，讀過原文）
    /// [J1] 加茂水族館「クラゲドリームシアター」：直徑 5 m 的圓形水槽、暗的房間（ナゾロジー的介紹，讀過原文）
    /// [J2] マクセル アクアパーク品川的水母區：寬 9 m、深約 35 m 的空間裡 7 座圓柱水槽（摘要）
    /// [S1] Smithsonian Guidelines for Accessible Exhibition Design（讀過原文）：座面高 430–510 mm；座位不能擋住通道；
    ///      單向通道至少 915 mm、雙向至少 1525 mm，建議單向也做 1525 mm（停下來看展示時不擋路）；暗的展示室要有腳邊的導引燈從入口外一路接到出口；
    ///      長凳的一端要留 760 × 1220 mm 給輪椅
    /// [B1] 山口縣福祉のまちづくり整備指針（ベンチの座面の高さは 40–45 cm 程度；摘要）
    /// [A1] 厚生勞働省資料（廊下の幅 義務基準 120 cm 以上、誘導基準 180 cm 以上；摘要）
    /// [A2] 鳥取縣バリアフリー手冊（車椅子使用者同士がすれ違える幅は 180 cm 以上；摘要）
    /// [F1]–[F6] 魚的大小（見下面魚的那一段）
    /// </para>
    /// 座標：入口那面牆（入口通道的南牆）的室內面是 z = 0，往裡面是 +Z；大水槽的壓克力面（觀眾那一側）是 z = <see cref="Depth"/>；
    /// 入口通道和大水槽的中線是 x = 0；地板 y = 0（整個水族館都是平的，沒有台階）。
    /// 家具的佔地（<see cref="Footprint"/>）同時決定碰撞體和可走範圍要扣掉的長方形，兩者不會對不上。
    /// </summary>
    public static class AquariumSpec
    {
        // ---- 介面：這些名稱是合約，流程的程式照這些名稱來找 ----

        public const string LocationId = "aquarium";
        public const string DisplayName = "水族館";
        /// <summary>約會長凳上她坐的那一格（西邊那格）：SeatSpot 的物件名稱。</summary>
        public const string HeroineDateSeatName = "date_seat_heroine";
        /// <summary>約會長凳上玩家坐的那一格（東邊那格，緊鄰她）：SeatSpot 的物件名稱。</summary>
        public const string PlayerDateSeatName = "date_seat_player";
        /// <summary>約會長凳正後方的站立位置（出生點的 id）。</summary>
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

        // ======== 區（房間） ========

        /// <summary>牆的厚度 0.30 公尺（推估）：兩個區之間的牆，兩邊各建一半（各自併進自己那一區的網格，照得到自己那一區的燈）。</summary>
        public const float WallThickness = 0.30f;
        public const float HalfWall = WallThickness / 2f;

        /// <summary>一個房間（一個長方形；牆的室內面圍起來的範圍）：屬於哪一區、名字、x、z 範圍、天花板高。</summary>
        public readonly struct Room
        {
            public readonly AquariumZone Zone;
            public readonly string Name;
            public readonly float XMin, XMax, ZMin, ZMax;
            public readonly float Ceiling;

            public Room(AquariumZone zone, string name, float xMin, float xMax, float zMin, float zMax, float ceiling)
            {
                Zone = zone;
                Name = name;
                XMin = xMin;
                XMax = xMax;
                ZMin = zMin;
                ZMax = zMax;
                Ceiling = ceiling;
            }

            public float Width => XMax - XMin;
            public float Length => ZMax - ZMin;
            public float Area => Width * Length;
            public Rect Rect => Rect.MinMaxRect(XMin, ZMin, XMax, ZMax);
            public Vector3 Center => new Vector3((XMin + XMax) / 2f, 0f, (ZMin + ZMax) / 2f);
            public Bounds Bounds => new Bounds(new Vector3((XMin + XMax) / 2f, Ceiling / 2f, (ZMin + ZMax) / 2f), new Vector3(Width, Ceiling, Length));
            public bool Contains(Vector3 p, float margin = 0f) => p.x >= XMin + margin && p.x <= XMax - margin && p.z >= ZMin + margin && p.z <= ZMax - margin;
        }

        /// <summary>
        /// 入口通道：寬 3.0、長 11.7、天花板 3.0 公尺。寬度照雙向通道 1525 mm [S1] 的兩倍左右（一群人進來、另一群人出去，中間還站得了一個人看牆上的光），
        /// 天花板壓低（推估），走到底左轉才進水母廳（「走進去才看到」）。
        /// </summary>
        public static readonly Room Corridor = new Room(AquariumZone.Corridor, "入口通道", -1.5f, 1.5f, 0f, 11.7f, 3.0f);
        /// <summary>水母廳：10.2 × 8.7 公尺（約 89 平方公尺）、天花板 3.4 公尺（推估；水母區參考 [J1][J2]：暗的房間裡幾座圓柱水槽）。</summary>
        public static readonly Room JellyHall = new Room(AquariumZone.JellyHall, "水母廳", -12.0f, -1.8f, 3.0f, 11.7f, 3.4f);
        /// <summary>
        /// 大水槽廳：寬 24 × 深 14 公尺（336 平方公尺）、天花板 6.6 公尺。交辦的下限是 20 × 12；窗寬 16 m 兩側各留 4 m 給水母的牆面水槽和解說牌，
        /// 深 14 m 讓站在最後面也看得到整扇窗（水平 62°、上緣仰角 16°），約會長凳離窗 6.5 m、前後都留得出站著看和走路的空間。
        /// 天花板：窗的上緣 5.55 m，上面留 1.05 m 給梁和設備（推估；中型水族館的大水槽多半是兩層樓高 [W5]）。
        /// </summary>
        public static readonly Room TankHall = new Room(AquariumZone.TankHall, "大水槽廳", -12.0f, 12.0f, 12.0f, 26.0f, 6.6f);
        /// <summary>小魚缸的走廊（往南那一段）：寬 3.2 m（一邊有人站著看魚缸，另一邊照樣留 1.6 m 給人走過去 [S1]）、天花板 3.0 m。</summary>
        public static readonly Room FinaleTanks = new Room(AquariumZone.Finale, "小魚缸的走廊", 8.8f, 12.0f, 0.6f, 11.7f, 3.0f);
        /// <summary>小魚缸的走廊（往西回到入口那一段）：寬 2.4 m，紀念品店關著的門在北牆上。</summary>
        public static readonly Room FinaleReturn = new Room(AquariumZone.Finale, "回到入口的走廊", 1.8f, 8.8f, 0.6f, 3.0f, 3.0f);

        /// <summary>所有房間（參觀的順序）。</summary>
        public static readonly Room[] Rooms = { Corridor, JellyHall, TankHall, FinaleTanks, FinaleReturn };

        /// <summary>每一區的房間（收尾那一區是 L 形，由兩個長方形組成）。</summary>
        public static IEnumerable<Room> RoomsOf(AquariumZone zone)
        {
            foreach (Room r in Rooms)
                if (r.Zone == zone) yield return r;
        }

        /// <summary>一區的地板面積（平方公尺；牆的室內面圍起來的範圍，不含家具）。</summary>
        public static float ZoneArea(AquariumZone zone)
        {
            float a = 0f;
            foreach (Room r in RoomsOf(zone)) a += r.Area;
            return a;
        }

        /// <summary>
        /// 一個房間的地板、天花板的範圍：房間加上四邊各半道牆的厚度（兩區之間的開口底下也有地板）。
        /// 小魚缸的走廊是 L 形：往西那一段只到往南那一段的西牆為止（兩片地板不能疊在同一個平面上）。
        /// </summary>
        public static Rect FloorRect(Room r)
        {
            float xMax = r.Name == FinaleReturn.Name ? FinaleTanks.XMin - HalfWall : r.XMax + HalfWall;
            return Rect.MinMaxRect(r.XMin - HalfWall, r.ZMin - HalfWall, xMax, r.ZMax + HalfWall);
        }

        /// <summary>整個水族館給參觀的人用的地板面積（四區加起來；改編前的展示廳是 12 × 9.5 = 114 平方公尺）。</summary>
        public static float PublicFloorArea
        {
            get
            {
                float a = 0f;
                foreach (Room r in Rooms) a += r.Area;
                return a;
            }
        }

        /// <summary>改編前（第二版）的展示廳面積，交辦要求至少三倍。</summary>
        public const float PreviousHallArea = 12.0f * 9.5f;

        // ======== 牆和開口 ========

        /// <summary>開口的種類。</summary>
        public enum OpeningKind
        {
            /// <summary>兩區之間走得過去的開口（沒有門）。</summary>
            Passage,
            /// <summary>出入口（外面是水族館的大廳，不做內部）。</summary>
            Entrance,
            /// <summary>大水槽的壓克力窗。</summary>
            Window,
            /// <summary>嵌在牆裡的水槽（水母、小魚）：玻璃和牆面切齊。</summary>
            Tank,
        }

        /// <summary>牆上的一個開口：沿著牆的範圍（From–To）、下緣、上緣。</summary>
        public readonly struct Opening
        {
            public readonly OpeningKind Kind;
            public readonly float From, To, Bottom, Top;

            public Opening(OpeningKind kind, float from, float to, float bottom, float top)
            {
                Kind = kind;
                From = Mathf.Min(from, to);
                To = Mathf.Max(from, to);
                Bottom = bottom;
                Top = top;
            }

            public float Width => To - From;
            public float Center => (From + To) / 2f;
        }

        /// <summary>
        /// 一面牆（一個房間的一邊）：室內面在 <see cref="Origin"/>，沿著 <see cref="Along"/>（+X 或 +Z）從 From 到 To，
        /// <see cref="Inward"/> 是往房間裡面的方向；牆的本體在室內面的後面（厚 <see cref="Thickness"/>），高到這個房間的天花板。
        /// </summary>
        public readonly struct Wall
        {
            public readonly AquariumZone Zone;
            public readonly string Name;
            public readonly Vector3 Origin;
            public readonly Vector3 Along;
            public readonly Vector3 Inward;
            public readonly float From, To, Height, Thickness;
            public readonly Opening[] Openings;

            public Wall(AquariumZone zone, string name, Vector3 origin, Vector3 along, Vector3 inward, float from, float to, float height, float thickness, params Opening[] openings)
            {
                Zone = zone;
                Name = name;
                Origin = origin;
                Along = along;
                Inward = inward;
                From = from;
                To = to;
                Height = height;
                Thickness = thickness;
                Openings = openings ?? new Opening[0];
            }

            /// <summary>牆面上的一點（沿著牆 a、離室內面往裡 o、高 y）。</summary>
            public Vector3 Point(float a, float o, float y) => Origin + Along * a + Inward * o + Vector3.up * y;
        }

        /// <summary>出入口（入口通道的南牆上，沒有門的開口）：寬 2.4、高 2.6 公尺（比輪椅錯身的 1.8 m [A1][A2] 寬；「離開」的按壓目標整個在開口裡）。</summary>
        public const float EntranceCenterX = 0f;
        public const float EntranceWidth = 2.4f;
        public const float EntranceHeight = 2.6f;
        public const float EntranceLeftX = EntranceCenterX - EntranceWidth / 2f;
        public const float EntranceRightX = EntranceCenterX + EntranceWidth / 2f;

        /// <summary>入口通道 → 水母廳的開口（通道的西牆，最北邊那一段）：寬 2.6、高 2.7 公尺。</summary>
        public static readonly Opening CorridorToJelly = new Opening(OpeningKind.Passage, 8.6f, 11.2f, 0f, 2.7f);
        /// <summary>水母廳 → 大水槽廳的開口（大水槽廳南牆的西端）：寬 3.0、高 3.0 公尺。從這裡進去，整面大水槽在右前方一次展開。</summary>
        public static readonly Opening JellyToTank = new Opening(OpeningKind.Passage, -11.6f, -8.6f, 0f, 3.0f);
        /// <summary>大水槽廳 → 小魚缸的走廊（大水槽廳南牆的東端）：寬 2.6、高 2.8 公尺。</summary>
        public static readonly Opening TankToFinale = new Opening(OpeningKind.Passage, 9.1f, 11.7f, 0f, 2.8f);
        /// <summary>回到入口的走廊 → 入口通道（通道的東牆，靠入口那一段）：整個走廊的寬（2.4 m）、高 2.7 公尺。</summary>
        public static readonly Opening FinaleToCorridor = new Opening(OpeningKind.Passage, 0.6f, 3.0f, 0f, 2.7f);

        /// <summary>所有的牆（每個房間各自的那一半）。宣告在水槽的表後面（靜態欄位照寫的順序初始化）。</summary>
        static Wall[] BuildWalls()
        {
            var list = new List<Wall>();
            float t = HalfWall;
            Room c = Corridor, j = JellyHall, b = TankHall, f1 = FinaleTanks, f2 = FinaleReturn;
            // 入口通道
            list.Add(new Wall(c.Zone, "入口通道的南牆", new Vector3(0f, 0f, c.ZMin), Vector3.right, Vector3.forward, c.XMin - t, c.XMax + t, c.Ceiling, t,
                new Opening(OpeningKind.Entrance, EntranceLeftX, EntranceRightX, 0f, EntranceHeight)));
            list.Add(new Wall(c.Zone, "入口通道的北牆", new Vector3(0f, 0f, c.ZMax), Vector3.right, Vector3.back, c.XMin - t, c.XMax + t, c.Ceiling, t));
            list.Add(new Wall(c.Zone, "入口通道的西牆", new Vector3(c.XMin, 0f, 0f), Vector3.forward, Vector3.right, c.ZMin, c.ZMax, c.Ceiling, t, CorridorToJelly));
            list.Add(new Wall(c.Zone, "入口通道的東牆", new Vector3(c.XMax, 0f, 0f), Vector3.forward, Vector3.left, c.ZMin, c.ZMax, c.Ceiling, t, FinaleToCorridor));
            // 水母廳
            list.Add(new Wall(j.Zone, "水母廳的南牆", new Vector3(0f, 0f, j.ZMin), Vector3.right, Vector3.forward, j.XMin - t, j.XMax + t, j.Ceiling, t, TankOpenings(j.Zone, WallSide.South)));
            list.Add(new Wall(j.Zone, "水母廳的北牆", new Vector3(0f, 0f, j.ZMax), Vector3.right, Vector3.back, j.XMin - t, j.XMax + t, j.Ceiling, t, JellyToTank));
            list.Add(new Wall(j.Zone, "水母廳的西牆", new Vector3(j.XMin, 0f, 0f), Vector3.forward, Vector3.right, j.ZMin, j.ZMax, j.Ceiling, t, TankOpenings(j.Zone, WallSide.West)));
            list.Add(new Wall(j.Zone, "水母廳的東牆", new Vector3(j.XMax, 0f, 0f), Vector3.forward, Vector3.left, j.ZMin, j.ZMax, j.Ceiling, t, CorridorToJelly));
            // 大水槽廳（北牆是大水槽：牆厚就是壓克力的厚度）
            var north = new List<Opening> { new Opening(OpeningKind.Window, -HalfWindowWidth, HalfWindowWidth, WindowBottom, WindowTop) };
            north.AddRange(TankOpenings(b.Zone, WallSide.North));
            list.Add(new Wall(b.Zone, "大水槽廳的南牆", new Vector3(0f, 0f, b.ZMin), Vector3.right, Vector3.forward, b.XMin - t, b.XMax + t, b.Ceiling, t, JellyToTank, TankToFinale));
            list.Add(new Wall(b.Zone, "大水槽廳的北牆", new Vector3(0f, 0f, b.ZMax), Vector3.right, Vector3.back, b.XMin - t, b.XMax + t, b.Ceiling, AcrylicThickness, north.ToArray()));
            list.Add(new Wall(b.Zone, "大水槽廳的西牆", new Vector3(b.XMin, 0f, 0f), Vector3.forward, Vector3.right, b.ZMin, b.ZMax, b.Ceiling, t));
            list.Add(new Wall(b.Zone, "大水槽廳的東牆", new Vector3(b.XMax, 0f, 0f), Vector3.forward, Vector3.left, b.ZMin, b.ZMax, b.Ceiling, t));
            // 小魚缸的走廊（L 形：往南的一段 + 往西的一段，轉角沒有牆）
            list.Add(new Wall(f1.Zone, "小魚缸走廊的北牆", new Vector3(0f, 0f, f1.ZMax), Vector3.right, Vector3.back, f1.XMin - t, f1.XMax + t, f1.Ceiling, t, TankToFinale));
            list.Add(new Wall(f1.Zone, "小魚缸走廊的東牆", new Vector3(f1.XMax, 0f, 0f), Vector3.forward, Vector3.left, f1.ZMin, f1.ZMax, f1.Ceiling, t, TankOpenings(f1.Zone, WallSide.East)));
            list.Add(new Wall(f1.Zone, "小魚缸走廊的西牆", new Vector3(f1.XMin, 0f, 0f), Vector3.forward, Vector3.right, f2.ZMax, f1.ZMax, f1.Ceiling, t));
            list.Add(new Wall(f1.Zone, "小魚缸走廊的南牆", new Vector3(0f, 0f, f1.ZMin), Vector3.right, Vector3.forward, f2.XMin - t, f1.XMax + t, f1.Ceiling, t));
            // 北牆停在往南那一段的西牆後面（不然兩面牆在轉角的牆面疊在同一個平面上，看起來會閃）
            list.Add(new Wall(f2.Zone, "回到入口的走廊的北牆", new Vector3(0f, 0f, f2.ZMax), Vector3.right, Vector3.back, f2.XMin - t, f1.XMin - t, f2.Ceiling, t));
            list.Add(new Wall(f2.Zone, "回到入口的走廊的西牆", new Vector3(f2.XMin, 0f, 0f), Vector3.forward, Vector3.right, f2.ZMin, f2.ZMax, f2.Ceiling, t, FinaleToCorridor));
            return list.ToArray();
        }

        /// <summary>房間的哪一邊。</summary>
        public enum WallSide
        {
            South,
            North,
            West,
            East,
        }

        /// <summary>某一區某一邊的牆上，嵌在牆裡的水槽（水母、小魚）的開口。</summary>
        static Opening[] TankOpenings(AquariumZone zone, WallSide side)
        {
            var list = new List<Opening>();
            foreach (JellyTank tank in JellyTanks)
                if (!tank.IsColumn && tank.Zone == zone && tank.Side == side) list.Add(new Opening(OpeningKind.Tank, tank.WallFrom, tank.WallTo, tank.Water.min.y, tank.Water.max.y));
            foreach (ReefTank tank in ReefTanks)
                if (zone == AquariumZone.Finale && side == WallSide.East) list.Add(new Opening(OpeningKind.Tank, tank.CenterZ - ReefTankWidth / 2f, tank.CenterZ + ReefTankWidth / 2f, ReefTankBottom, ReefTankTop));
            return list.ToArray();
        }

        // ======== 大水槽 ========

        /// <summary>入口那面牆到大水槽壓克力面的距離（= 大水槽廳的北牆，z）。</summary>
        public const float Depth = 26.0f;
        /// <summary>大水槽廳的寬（x 從 −12 到 12）。</summary>
        public const float Width = 24.0f;
        public const float HalfWidth = Width / 2f;
        /// <summary>大水槽廳的天花板高。</summary>
        public const float CeilingHeight = 6.6f;

        /// <summary>
        /// 壓克力窗（觀眾看到的那一面）寬 16.0、高 5.0 公尺：交辦的下限是 14 × 4.5。參考：仙台うみの杜的大水槽寬 14 m [W5]、
        /// Monterey「Open Sea」約 17 × 5.2 m [W7]、Georgia「Ocean Voyager」18.6 × 7.0 m [W6]、沖繩美ら海 22.5 × 8.2 m [W1]。中型水族館的上限附近。
        /// </summary>
        public const float WindowWidth = 16.0f;
        public const float HalfWindowWidth = WindowWidth / 2f;
        /// <summary>窗的下緣離地 0.55 公尺（推估）：坐著的人（眼睛約 1.15 m）也看得到沙地；窗下是一道矮牆。</summary>
        public const float WindowBottom = 0.55f;
        public const float WindowHeight = 5.0f;
        public const float WindowTop = WindowBottom + WindowHeight;
        /// <summary>
        /// 壓克力厚 0.40 公尺（推估）：厚度跟著窗的高度、水深走——Monterey 高約 5.2 m 的窗厚 13 吋（0.33 m，摘要）、Georgia 高 7 m 的窗厚 0.61 m [W6]、
        /// 美ら海水深約 10 m 的窗厚 0.60 m [W1]；這個水槽水深 5.7 m。
        /// </summary>
        public const float AcrylicThickness = 0.40f;
        /// <summary>壓克力面（觀眾那一側）的 z。</summary>
        public const float AcrylicFaceZ = Depth;
        /// <summary>壓克力的水那一側（水從這裡開始）的 z。</summary>
        public const float WaterFrontZ = Depth + AcrylicThickness;
        /// <summary>水槽內部寬 18 公尺（推估）：比窗寬，斜著看時看到的是岩壁、不是水槽的邊。</summary>
        public const float TankWidth = 18.0f;
        public const float HalfTankWidth = TankWidth / 2f;
        /// <summary>水槽前後的深度（壓克力到後壁）9 公尺（推估）。</summary>
        public const float TankLength = 9.0f;
        public const float TankBackZ = WaterFrontZ + TankLength;
        /// <summary>水槽的沙地 y = 0.35（比窗的下緣低 20 公分）、水面 y = 6.05（比窗的上緣高 0.5 m，從窗口往上看得到水面的反光）。推估。</summary>
        public const float TankFloorY = 0.35f;
        public const float WaterSurfaceY = 6.05f;
        /// <summary>水槽裡的水（魚只在這裡面游）。</summary>
        public static Bounds TankWater => new Bounds(new Vector3(0f, (TankFloorY + WaterSurfaceY) / 2f, (WaterFrontZ + TankBackZ) / 2f),
            new Vector3(TankWidth, WaterSurfaceY - TankFloorY, TankLength));
        /// <summary>水量（立方公尺 ≈ 公噸）：18 × 9 × 5.7 ≈ 920 t（新江ノ島的相模灣大水槽約 1,000 t、京都水族館「京の海」500 t、すみだ水族館 350 t，摘要）。</summary>
        public static float TankVolume => TankWidth * TankLength * (WaterSurfaceY - TankFloorY);

        // ======== 入口外面（看得到一點，不在可走範圍、沒有碰撞體） ========

        /// <summary>入口外面的大廳：從入口往外看得到 2.5 公尺、天花板 2.8 公尺（推估；不做內部，只有暗暗的牆和盡頭一片淡淡的光）。</summary>
        public const float OutsideLength = 2.5f;
        public const float OutsideHeight = 2.8f;
        /// <summary>舊的名稱（入口外的走廊長、高）：給還在用的程式。</summary>
        public const float CorridorLength = OutsideLength;
        public const float CorridorHeight = OutsideHeight;

        // ======== 長凳（無背的箱形長凳，前後都封到地板） ========

        /// <summary>座面高 = 電車長椅的座面高（她的坐姿照這個高度調的；公共設施的建議 40–45 cm [B1]、展示廳 430–510 mm [S1]，遊戲裡一律用 0.46）。</summary>
        public const float SeatHeight = TrainCarSpec.SeatSurfaceHeight;
        /// <summary>座墊深 0.44 公尺（合約 0.40–0.46；她的大腿長 0.362 m，膝蓋要在座墊前緣前面至少 3 公分）。</summary>
        public const float CushionDepth = 0.44f;
        public const float CushionThickness = 0.10f;
        /// <summary>每人寬 0.60 公尺：相鄰兩格中心相距 0.60（合約 0.55–0.65）。</summary>
        public const float CellWidth = 0.60f;
        /// <summary>長凳兩端的木頭端板厚 0.04、和座面一樣高（推估）。無背：座面以上什麼都沒有。</summary>
        public const float EndPanel = 0.04f;
        /// <summary>座墊之間的縫（看得出一格一格）。</summary>
        public const float CellSeam = 0.008f;
        /// <summary>長凳整體的深度（無背：就是座墊深）。</summary>
        public const float BenchDepth = CushionDepth;
        /// <summary>坐姿的髖關節離座墊後緣 0.13 公尺（同 TrainCarSpec.HipsFromBackrest，合約的式子）：臀部位置比座墊中心往後 深 ÷ 2 − 0.13 = 0.09 公尺。</summary>
        public const float HipsBackOffset = CushionDepth / 2f - TrainCarSpec.HipsFromBackrest;
        /// <summary>她的大腿（髖到膝）長 0.362 公尺：膝蓋要在座墊前緣前面至少 3 公分。</summary>
        public const float ThighLength = 0.362f;
        public const float KneeClearance = 0.03f;
        /// <summary>膝蓋在座墊前緣前面多少（公尺）：−0.09 + 0.362 − 0.22 = 0.052。</summary>
        public static float KneeAheadOfFrontEdge => -HipsBackOffset + ThighLength - CushionDepth / 2f;
        /// <summary>站起來時往前（往大水槽）離開座墊中心多遠。</summary>
        public const float StandForward = 0.50f;
        /// <summary>長凳的底座：踢腳往內縮 3 公分、高 5 公分；前板和座墊前緣切齊往後 1.2 公分（後面也一樣）。</summary>
        public const float ToeKickRecess = 0.03f;
        public const float ToeKickHeight = 0.05f;
        public const float FrontPanelSetback = 0.012f;

        /// <summary>約會長凳的座墊中心 z：離壓克力 6.5 公尺。坐著看出去，窗的寬佔左右各 51°（加起來 102°，比 THX 的 40° 寬很多、超過「臨場感到頂」的 80° [V1]：整個視野都是水槽）。</summary>
        public const float DateBenchZ = Depth - 6.5f;
        /// <summary>兩側長凳：離中線 5.6 公尺、比約會長凳往後 0.9 公尺（三張排成一道淺淺的弧，坐著都看得到窗）。</summary>
        public const float SideBenchX = 5.6f;
        public const float SideBenchZ = DateBenchZ - 0.9f;
        /// <summary>舊的名稱：約會長凳那一排（給還在用的程式）。</summary>
        public const float FrontRowZ = DateBenchZ;

        /// <summary>一張長凳：中心 x、座墊中心 z、幾格、是不是約會長凳。全部面向大水槽（+Z）。</summary>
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
            /// <summary>座墊後緣的 z（無背：長凳的後面）。</summary>
            public float BackZ => SeatZ - CushionDepth / 2f;
            /// <summary>第 i 格座墊中心的 x（由西往東）。</summary>
            public float CellX(int i) => CenterX - CellsLength / 2f + CellWidth * (i + 0.5f);
            public Footprint Footprint => new Footprint(Name, XMin, XMax, BackZ, FrontZ, SeatHeight);
        }

        /// <summary>
        /// 三張分開擺的無背長凳（共 8 格）：約會長凳（兩人座、正中間）、兩側各一張三人座。
        /// 長凳之間、長凳到窗之間至少 3 公尺（雙向通道 1525 mm [S1] 的兩倍）；都在參觀路線圍起來的中間，不在人走的路上。
        /// </summary>
        public static readonly Bench[] Benches =
        {
            new Bench("約會長凳", 0f, DateBenchZ, 2, true),
            new Bench("西側長凳", -SideBenchX, SideBenchZ, 3, false),
            new Bench("東側長凳", SideBenchX, SideBenchZ, 3, false),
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
            /// <summary>坐著的眼睛（座位上方 1.15 m）。</summary>
            public Vector3 SeatedEye => Center + Vector3.up * 1.15f;
        }

        /// <summary>全部 8 個座位（每張長凳由西往東）。約會長凳西邊那格是她的，東邊那格是玩家的。</summary>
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

        // ======== 水母的水槽 ========

        /// <summary>每個水母水槽裡整群水母一起慢慢上下漂：振幅、週期（秒）。</summary>
        public const float JellyDriftAmplitude = 0.10f;
        public const float JellyDriftPeriod = 23f;
        /// <summary>水母的傘徑 0.16–0.26 公尺（ミズクラゲ傘徑最大約 40 cm [F6]，展示的多半比較小，推估）。</summary>
        public const float JellyBellMinDiameter = 0.16f;
        public const float JellyBellMaxDiameter = 0.26f;
        /// <summary>嵌在牆裡的水槽往牆裡的深度（推估）。</summary>
        public const float WallTankDepth = 0.60f;

        /// <summary>
        /// 一個水母水槽：圓柱（站在地上，<see cref="IsColumn"/>）或嵌在牆裡（玻璃和牆面切齊）。<see cref="Water"/> 是水的範圍（水母要在這裡面）。
        /// 圓柱：<see cref="Radius"/> 是水柱的半徑、<see cref="BaseRadius"/> 是底座的半徑（碰撞體、可走範圍都用它）、底座上緣、水柱上緣、頂蓋上緣。
        /// 牆面：<see cref="Side"/> 是哪一面牆、<see cref="WallFrom"/>–<see cref="WallTo"/> 是沿著牆的範圍。
        /// </summary>
        public readonly struct JellyTank
        {
            public readonly string Name;
            public readonly AquariumZone Zone;
            public readonly Vector3 Center;
            public readonly bool IsColumn;
            public readonly Bounds Water;
            public readonly int Count;
            public readonly float DriftPhase;
            public readonly float Radius, BaseRadius, BaseTop, WaterTop, CapTop;
            public readonly WallSide Side;
            public readonly float WallFrom, WallTo;

            JellyTank(string name, AquariumZone zone, Vector3 center, bool isColumn, Bounds water, int count, float driftPhase,
                float radius, float baseRadius, float baseTop, float waterTop, float capTop, WallSide side, float wallFrom, float wallTo)
            {
                Name = name;
                Zone = zone;
                Center = center;
                IsColumn = isColumn;
                Water = water;
                Count = count;
                DriftPhase = driftPhase;
                Radius = radius;
                BaseRadius = baseRadius;
                BaseTop = baseTop;
                WaterTop = waterTop;
                CapTop = capTop;
                Side = side;
                WallFrom = wallFrom;
                WallTo = wallTo;
            }

            /// <summary>站在地上的圓柱水槽。floor 是地板上的中心。</summary>
            public static JellyTank Column(string name, AquariumZone zone, Vector3 floor, float radius, float baseRadius, float baseTop, float waterTop, float capTop, int count, float phase)
            {
                float mid = (baseTop + waterTop) / 2f;
                var center = new Vector3(floor.x, mid, floor.z);
                return new JellyTank(name, zone, center, true, new Bounds(center, new Vector3(2f * radius, waterTop - baseTop, 2f * radius)), count, phase,
                    radius, baseRadius, baseTop, waterTop, capTop, WallSide.South, 0f, 0f);
            }

            /// <summary>嵌在某個房間某一面牆裡的水槽：沿著牆 from–to、下緣 bottom、上緣 top，水往牆裡 <see cref="WallTankDepth"/>。</summary>
            public static JellyTank InWall(string name, Room room, WallSide side, float from, float to, float bottom, float top, int count, float phase)
            {
                float a = (from + to) / 2f, w = to - from, y = (bottom + top) / 2f, h = top - bottom, d = WallTankDepth;
                Vector3 center, size;
                switch (side)
                {
                    case WallSide.North: center = new Vector3(a, y, room.ZMax + d / 2f); size = new Vector3(w, h, d); break;
                    case WallSide.South: center = new Vector3(a, y, room.ZMin - d / 2f); size = new Vector3(w, h, d); break;
                    case WallSide.West: center = new Vector3(room.XMin - d / 2f, y, a); size = new Vector3(d, h, w); break;
                    default: center = new Vector3(room.XMax + d / 2f, y, a); size = new Vector3(d, h, w); break;
                }
                return new JellyTank(name, room.Zone, center, false, new Bounds(center, size), count, phase, 0f, 0f, 0f, 0f, 0f, side, from, to);
            }

            /// <summary>從這個水槽往房間裡面的方向（牆面水槽）；圓柱是 0。</summary>
            public Vector3 Inward => IsColumn ? Vector3.zero : SideInward(Side);
            /// <summary>玻璃（觀眾那一面）的中心：牆面水槽在牆面上；圓柱是水柱的中心。</summary>
            public Vector3 GlassCenter => IsColumn ? Center : Center + Inward * (WallTankDepth / 2f);
            /// <summary>地板上這個水槽佔的圓的半徑（圓柱的底座；牆面水槽是 0）。</summary>
            public float FloorRadius => IsColumn ? BaseRadius : 0f;

            /// <summary>整群水母在時間 t 的上下漂（公尺）：FishMarker 和著色器用同一個式子。</summary>
            public float Drift(float t) => JellyDrift(t, DriftPhase);
        }

        /// <summary>某一面牆往房間裡面的方向。</summary>
        public static Vector3 SideInward(WallSide side)
        {
            switch (side)
            {
                case WallSide.North: return Vector3.back;
                case WallSide.South: return Vector3.forward;
                case WallSide.West: return Vector3.right;
                default: return Vector3.left;
            }
        }

        public static float JellyDrift(float t, float phase) => JellyDriftAmplitude * Mathf.Sin(t * (2f * Mathf.PI / JellyDriftPeriod) + phase);

        /// <summary>
        /// 七個水母水槽（推估的尺寸；參考 [J1] 直徑 5 m 的大圓形水槽、[J2] 圓柱水槽成排的水母區，這裡是中型館的規模）：
        /// <list type="bullet">
        /// <item>大水槽廳：窗的兩側各一座嵌在北牆裡的小水槽（1.8 × 1.4 m）。坐在約會長凳上轉頭就看得到水母（E16 的「看魚」五種都要看得到）。</item>
        /// <item>水母廳：大圓柱（水柱直徑 1.7 m、高 2.4 m，這一廳的主角）、中圓柱（直徑 1.1 m）、小圓柱（直徑 0.8 m）；
        /// 西牆一座寬 3.0 × 高 1.6 m 的全景水槽、南牆一座 1.8 × 1.2 m。</item>
        /// </list>
        /// 圓柱水槽之間、到牆之間至少留 1.5 m（雙向通道 [S1]），站著看的人站在 0.6 m 外也不擋路。
        /// </summary>
        public static readonly JellyTank[] JellyTanks =
        {
            JellyTank.InWall("水母的牆面水槽（大水槽廳西）", TankHall, WallSide.North, -11.4f, -9.6f, 0.90f, 2.30f, 6, 3.9f),
            JellyTank.InWall("水母的牆面水槽（大水槽廳東）", TankHall, WallSide.North, 9.6f, 11.4f, 0.90f, 2.30f, 6, 5.2f),
            JellyTank.Column("水母的大圓柱水槽", AquariumZone.JellyHall, new Vector3(-7.2f, 0f, 6.6f), 0.85f, 0.95f, 0.45f, 2.85f, 3.05f, 14, 0.7f),
            JellyTank.Column("水母的中圓柱水槽", AquariumZone.JellyHall, new Vector3(-3.75f, 0f, 6.4f), 0.55f, 0.65f, 0.55f, 2.55f, 2.75f, 8, 2.8f),
            JellyTank.Column("水母的小圓柱水槽", AquariumZone.JellyHall, new Vector3(-10.2f, 0f, 9.0f), 0.40f, 0.50f, 0.70f, 2.30f, 2.50f, 5, 4.6f),
            JellyTank.InWall("水母的全景水槽（水母廳西牆）", JellyHall, WallSide.West, 4.2f, 7.2f, 0.70f, 2.30f, 12, 1.6f),
            JellyTank.InWall("水母的牆面水槽（水母廳南牆）", JellyHall, WallSide.South, -6.3f, -4.5f, 0.90f, 2.10f, 7, 5.9f),
        };

        // ======== 小魚缸（收尾的走廊，東牆上一排） ========

        /// <summary>小魚缸的窗寬 1.2、下緣 1.00、上緣 1.80 公尺（中心 1.4 m，站著的眼睛平視；推估），水往牆裡 0.6 公尺。</summary>
        public const float ReefTankWidth = 1.2f;
        public const float ReefTankBottom = 1.00f;
        public const float ReefTankTop = 1.80f;
        public const float ReefTankDepth = 0.60f;
        /// <summary>每個小魚缸裡的小魚數、小魚的全長（推估：熱帶的小型魚 6–8 cm）。</summary>
        public const int ReefFishPerTank = 14;
        public const float ReefFishLength = 0.07f;

        /// <summary>一個小魚缸：沿著東牆的 z、魚的顏色（乘在沙丁魚的範本顏色上）。</summary>
        public readonly struct ReefTank
        {
            public readonly string Name;
            public readonly float CenterZ;
            public readonly Color Tint;

            public ReefTank(string name, float centerZ, Color tint)
            {
                Name = name;
                CenterZ = centerZ;
                Tint = tint;
            }

            /// <summary>水的範圍。</summary>
            public Bounds Water => new Bounds(new Vector3(FinaleTanks.XMax + ReefTankDepth / 2f, (ReefTankBottom + ReefTankTop) / 2f, CenterZ),
                new Vector3(ReefTankDepth, ReefTankTop - ReefTankBottom, ReefTankWidth));
            /// <summary>玻璃（觀眾那一面）的中心。</summary>
            public Vector3 GlassCenter => new Vector3(FinaleTanks.XMax, (ReefTankBottom + ReefTankTop) / 2f, CenterZ);
        }

        /// <summary>四個小魚缸（中心相距 2.0 m）：黃、藍、橘白、粉紫的小魚。</summary>
        public static readonly ReefTank[] ReefTanks =
        {
            new ReefTank("小魚缸 1", 4.2f, new Color(1.00f, 0.86f, 0.30f)),
            new ReefTank("小魚缸 2", 6.2f, new Color(0.45f, 0.70f, 1.00f)),
            new ReefTank("小魚缸 3", 8.2f, new Color(1.00f, 0.62f, 0.40f)),
            new ReefTank("小魚缸 4", 10.2f, new Color(0.92f, 0.62f, 0.95f)),
        };

        /// <summary>所有的牆（每個房間各自的那一半；兩區之間的牆兩邊各建一半）。</summary>
        public static readonly Wall[] Walls = BuildWalls();

        // ======== 紀念品店（之後的任務接）：關著的門和門牌的位置 ========

        /// <summary>紀念品店的門：回到入口的走廊北牆上、中心 x = 5.3、寬 1.8、高 2.3 公尺（雙開門，關著；後面不做店的內部）。</summary>
        public static readonly Vector3 ShopDoorCenter = new Vector3(5.3f, 0f, FinaleReturn.ZMax);
        public const float ShopDoorWidth = 1.8f;
        public const float ShopDoorHeight = 2.3f;
        /// <summary>門牌（空白，之後的任務放店名的圖形）：門的上方，寬 1.0 × 高 0.28 公尺。</summary>
        public static readonly Vector3 ShopSignCenter = new Vector3(5.3f, 2.52f, FinaleReturn.ZMax);
        public static readonly Vector2 ShopSignSize = new Vector2(1.0f, 0.28f);

        // ======== 解說牌（背光的剪影，沒有任何文字）、天花板的小燈 ========

        /// <summary>解說牌的大小（寬 × 高，公尺）、中心的高度。</summary>
        public const float InfoPanelWidth = 0.60f;
        public const float InfoPanelHeight = 0.45f;
        public const float InfoPanelY = 1.45f;

        /// <summary>解說牌：在哪一區、牆面上的中心、朝房間裡的方向、剪影的格子（AquariumMaterials.Silhouette*）。</summary>
        public static readonly (AquariumZone Zone, Vector3 Point, Vector3 Normal, int Cell)[] InfoPanels =
        {
            (AquariumZone.TankHall, new Vector3(-HalfWidth, InfoPanelY, 21.4f), Vector3.right, 1),
            (AquariumZone.TankHall, new Vector3(HalfWidth, InfoPanelY, 21.4f), Vector3.left, 3),
            (AquariumZone.TankHall, new Vector3(-7.4f, InfoPanelY, TankHall.ZMin), Vector3.forward, 0),
            (AquariumZone.TankHall, new Vector3(7.9f, InfoPanelY, TankHall.ZMin), Vector3.forward, 2),
            (AquariumZone.JellyHall, new Vector3(JellyHall.XMin, InfoPanelY, 8.4f), Vector3.right, 4),
            (AquariumZone.JellyHall, new Vector3(-8.0f, InfoPanelY, JellyHall.ZMin), Vector3.forward, 4),
            (AquariumZone.Finale, new Vector3(FinaleTanks.XMin, InfoPanelY, 7.2f), Vector3.right, 5),
            (AquariumZone.Finale, new Vector3(2.8f, InfoPanelY, FinaleReturn.ZMax), Vector3.back, 5),
        };

        /// <summary>天花板上很暗的小光點（沒有光源，只是發光的小圓片）：哪一區、x、z。水母廳的是淡紫色的「星星」。</summary>
        public static readonly (AquariumZone Zone, float X, float Z)[] CeilingDots =
        {
            (AquariumZone.TankHall, -6.0f, 13.4f), (AquariumZone.TankHall, 0f, 13.4f), (AquariumZone.TankHall, 6.0f, 13.4f),
            (AquariumZone.TankHall, -10.4f, 15.6f), (AquariumZone.TankHall, 10.4f, 15.6f), (AquariumZone.TankHall, -10.4f, 20.6f), (AquariumZone.TankHall, 10.4f, 20.6f),
            (AquariumZone.JellyHall, -3.0f, 4.2f), (AquariumZone.JellyHall, -5.6f, 9.6f), (AquariumZone.JellyHall, -8.6f, 4.0f), (AquariumZone.JellyHall, -11.0f, 10.8f),
            (AquariumZone.JellyHall, -4.6f, 11.0f), (AquariumZone.JellyHall, -9.4f, 6.6f), (AquariumZone.JellyHall, -2.6f, 8.0f), (AquariumZone.JellyHall, -6.8f, 3.6f),
            (AquariumZone.Corridor, 0f, 5.0f), (AquariumZone.Corridor, 0f, 10.4f),
            (AquariumZone.Finale, 10.4f, 3.6f), (AquariumZone.Finale, 10.4f, 10.0f), (AquariumZone.Finale, 3.0f, 1.8f),
        };

        // ======== 家具的佔地 ========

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

        /// <summary>所有實心的家具（碰撞體的名字就是 <see cref="Footprint.Name"/>）：3 張長凳。圓柱水槽是圓的，另外用 <see cref="JellyTanks"/>。</summary>
        public static readonly Footprint[] Furniture = BuildFurniture();

        static Footprint[] BuildFurniture()
        {
            var list = new List<Footprint>();
            foreach (Bench b in Benches) list.Add(b.Footprint);
            return list.ToArray();
        }

        /// <summary>站在地上的圓柱水槽（水母廳的三座）。</summary>
        public static IEnumerable<JellyTank> Columns
        {
            get
            {
                foreach (JellyTank t in JellyTanks)
                    if (t.IsColumn) yield return t;
            }
        }

        // ======== 出生點、她的位置 ========

        /// <summary>start：入口內側 1.0 公尺、面向裡面（+Z，背對入口）。流程會在它正後方 1.0 公尺、高 1.2 公尺放「離開」的按壓目標。</summary>
        public static readonly Vector3 StartSpot = new Vector3(EntranceCenterX, 0f, 1.00f);
        public const float StartYaw = 0f;
        /// <summary>「離開」的按壓目標（由流程放，這裡只記數字給測試用）：start 正後方多遠、多高、多大（寬 × 高 × 深）。</summary>
        public const float ExitBehindStart = 1.0f;
        public const float ExitHeight = 1.2f;
        public static readonly Vector3 ExitSize = new Vector3(1.4f, 2.4f, 0.4f);
        public static Vector3 ExitCenter => StartSpot - Quaternion.Euler(0f, StartYaw, 0f) * Vector3.forward * ExitBehindStart + Vector3.up * ExitHeight;

        /// <summary>heroine_bench 在約會長凳座墊中心正後方多遠（中線上）。</summary>
        public const float HeroineBenchBehind = 0.80f;
        /// <summary>
        /// heroine_bench：約會長凳正後方、兩格座位的正中間，面向長凳和大水槽（+Z）。
        /// 兩個約會座位離它都是 0.85 公尺（合約 1.0 m 以內；乘客系統不會把人放在 heroine_* 出生點 1.2 公尺內的座位，所以這兩格一定是空的）；
        /// 玩家往前（往水槽）站起來，她站在這裡時照樣坐得下、站得起來。
        /// </summary>
        public static readonly Vector3 HeroineBenchSpot = new Vector3(DateBench.CenterX, 0f, DateBenchZ - HeroineBenchBehind);
        public const float HeroineBenchYaw = 0f;

        // ======== 參觀路線（人走的路） ========

        /// <summary>
        /// 參觀路線的中線（一圈）：入口 → 通道 → 水母廳 → 大水槽廳（沿西側上去、橫過窗前、沿東側下來）→ 小魚缸的走廊 → 回到入口。
        /// 「座位不在動線上」「站著的人不站在路中間」都拿這條線檢查（線的兩側各 <see cref="RouteHalfWidth"/> 是走路的範圍）。
        /// 窗前那一段離窗 3.5 m：站在窗前看的人在它和窗之間，約會長凳在它後面 2.8 m。
        /// </summary>
        public static readonly Vector3[] VisitRoute =
        {
            new Vector3(0f, 0f, 0.6f), new Vector3(0f, 0f, 9.9f), new Vector3(-2.6f, 0f, 9.9f),
            new Vector3(-6.0f, 0f, 10.3f), new Vector3(-10.1f, 0f, 11.0f), new Vector3(-10.1f, 0f, 12.8f),
            new Vector3(-9.6f, 0f, 20.0f), new Vector3(-6.0f, 0f, 22.5f), new Vector3(6.0f, 0f, 22.5f), new Vector3(9.6f, 0f, 20.0f),
            new Vector3(10.4f, 0f, 12.8f), new Vector3(9.9f, 0f, 11.0f), new Vector3(9.9f, 0f, 1.8f), new Vector3(1.0f, 0f, 1.8f), new Vector3(0f, 0f, 0.6f),
        };
        /// <summary>走路的範圍：路線中線兩側各 0.76 公尺（雙向通道 1525 mm 的一半 [S1]）。</summary>
        public const float RouteHalfWidth = 0.7625f;
        /// <summary>雙向通道的寬（[S1] 1525 mm）：長凳之間、長凳到窗、圓柱水槽之間都至少留這麼寬。</summary>
        public const float TwoWayAisle = 1.525f;

        /// <summary>一個點到參觀路線中線的水平距離。</summary>
        public static float DistanceToRoute(Vector3 p)
        {
            float best = float.MaxValue;
            for (int i = 0; i + 1 < VisitRoute.Length; i++) best = Mathf.Min(best, DistanceToSegment(p, VisitRoute[i], VisitRoute[i + 1]));
            return best;
        }

        /// <summary>水平方向上，點到線段的距離。</summary>
        public static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            p.y = a.y = b.y = 0f;
            Vector3 ab = b - a;
            float t = ab.sqrMagnitude < 1e-8f ? 0f : Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector3.Distance(p, a + ab * t);
        }

        /// <summary>水平方向上，長方形（家具的佔地）到線段的最短距離（取樣線段，夠精確）。</summary>
        public static float DistanceToRoute(Footprint f)
        {
            float best = float.MaxValue;
            for (int i = 0; i + 1 < VisitRoute.Length; i++)
            {
                Vector3 a = VisitRoute[i], b = VisitRoute[i + 1];
                int steps = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(a, b) / 0.05f));
                for (int k = 0; k <= steps; k++) best = Mathf.Min(best, f.DistanceTo(Vector3.Lerp(a, b, (float)k / steps)));
            }
            return best;
        }

        /// <summary>從 start 走到 heroine_bench 的路線：通道 → 水母廳 → 大水槽廳西南角的開口 → 長凳後面。</summary>
        public static readonly Vector3[] PathToHeroineBench =
        {
            StartSpot, new Vector3(0f, 0f, 9.9f), new Vector3(-2.6f, 0f, 9.9f), new Vector3(-9.1f, 0f, 11.3f), new Vector3(-9.1f, 0f, 12.6f),
            HeroineBenchSpot,
        };

        /// <summary>從 start 走到玩家座位站起來的位置：同一條路進大水槽廳，斜著走到約會長凳的東側，再繞到長凳前面（約 33 m）。</summary>
        public static Vector3[] PathToPlayerSeat => new[]
        {
            StartSpot, new Vector3(0f, 0f, 9.9f), new Vector3(-2.6f, 0f, 9.9f), new Vector3(-9.1f, 0f, 11.3f), new Vector3(-9.1f, 0f, 12.6f),
            new Vector3(1.2f, 0f, 18.5f), new Vector3(1.2f, 0f, PlayerDateSeat.StandPosition.z), PlayerDateSeat.StandPosition,
        };

        // ======== 站著看的人（PassengerSpot） ========

        /// <summary>站著的人的身體半徑（檢查穿牆、穿缸用；乘客的走路範圍是 0.38，這裡只算身體）。</summary>
        public const float StandingBodyRadius = 0.25f;

        /// <summary>一個站著看的位置：站哪裡、看著哪一點（面向由這兩點算）、在看什麼。</summary>
        public readonly struct StandingSpot
        {
            public readonly Vector3 Position;
            public readonly Vector3 LookAt;
            public readonly string Looking;

            public StandingSpot(Vector3 position, Vector3 lookAt, string looking)
            {
                Position = new Vector3(position.x, 0f, position.z);
                LookAt = lookAt;
                Looking = looking;
            }

            /// <summary>面向（度，0 = +Z）。</summary>
            public float Yaw
            {
                get
                {
                    Vector3 d = LookAt - Position;
                    d.y = 0f;
                    return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                }
            }
        }

        static StandingSpot Spot(float x, float z, Vector3 lookAt, string looking) => new StandingSpot(new Vector3(x, 0f, z), lookAt, looking);

        /// <summary>
        /// 站著看的位置（32 個，乘客系統依人數抽一部分：「有空位」時抽 15%，5 個人站著；座位抽 60%，4 個人坐著）：大部分面向最近的水槽或大窗。
        /// 都不在參觀路線的走路範圍裡、不擋約會長凳往前看的視線、不貼牆不貼缸（身體離牆和水槽至少 0.2 m）、彼此至少 1.0 m。
        /// </summary>
        public static readonly StandingSpot[] StandingSpots = BuildStandingSpots();

        static StandingSpot[] BuildStandingSpots()
        {
            var list = new List<StandingSpot>();
            float window = Depth - 1.0f;
            // 大水槽廳：窗前（約會長凳往前看的視錐外面）
            foreach (float x in new[] { -7.3f, -6.1f, -4.9f, 4.9f, 6.1f, 7.3f })
                list.Add(Spot(x, window, new Vector3(x * 0.92f, 1.6f, Depth), "大水槽"));
            // 窗前第二排（站在前面的人後面）
            foreach (float x in new[] { -6.7f, 6.7f })
                list.Add(Spot(x, window - 1.25f, new Vector3(x * 0.85f, 1.6f, Depth), "大水槽"));
            // 北牆的兩座水母水槽
            foreach (JellyTank t in JellyTanks)
            {
                if (t.Zone != AquariumZone.TankHall) continue;
                list.Add(Spot(t.GlassCenter.x, t.GlassCenter.z - 1.0f, t.GlassCenter, "水母"));
                list.Add(Spot(t.GlassCenter.x + Mathf.Sign(t.GlassCenter.x) * -1.15f, t.GlassCenter.z - 1.55f, t.GlassCenter, "水母"));
            }
            // 側牆的解說牌前、靠側牆遠遠看大水槽、長凳後面遠遠看大水槽
            foreach (float s in new[] { -1f, 1f })
            {
                list.Add(Spot(s * (HalfWidth - 0.95f), 21.4f, new Vector3(s * HalfWidth, 1.45f, 21.4f), "解說牌"));
                list.Add(Spot(s * (HalfWidth - 1.0f), 17.6f, new Vector3(s * 3.0f, 2.0f, Depth), "大水槽"));
                list.Add(Spot(s * SideBenchX, SideBenchZ - 2.1f, new Vector3(s * 2.0f, 2.0f, Depth), "大水槽"));
            }
            // 水母廳：大圓柱的三面、中圓柱的兩面、小圓柱、西牆的全景水槽、南牆的水槽
            JellyTank big = JellyTanks[2], mid = JellyTanks[3], small = JellyTanks[4], west = JellyTanks[5], south = JellyTanks[6];
            list.Add(Spot(big.Center.x, big.Center.z + 1.55f, big.Center, "水母"));
            list.Add(Spot(big.Center.x + 1.55f, big.Center.z - 0.2f, big.Center, "水母"));
            list.Add(Spot(big.Center.x - 1.55f, big.Center.z - 0.5f, big.Center, "水母"));
            list.Add(Spot(big.Center.x + 1.15f, big.Center.z + 1.15f, big.Center, "水母"));
            list.Add(Spot(mid.Center.x, mid.Center.z - 1.25f, mid.Center, "水母"));
            list.Add(Spot(mid.Center.x + 0.95f, mid.Center.z + 0.95f, mid.Center, "水母"));
            list.Add(Spot(small.Center.x + 1.1f, small.Center.z - 0.35f, small.Center, "水母"));
            list.Add(Spot(west.GlassCenter.x + 1.0f, west.GlassCenter.z - 0.75f, west.GlassCenter + Vector3.back * 0.5f, "水母"));
            list.Add(Spot(west.GlassCenter.x + 1.0f, west.GlassCenter.z + 0.75f, west.GlassCenter + Vector3.forward * 0.5f, "水母"));
            list.Add(Spot(south.GlassCenter.x, south.GlassCenter.z + 1.0f, south.GlassCenter, "水母"));
            // 小魚缸的走廊：每個小魚缸前一個（入口通道比較窄，不放站著的人）
            foreach (ReefTank t in ReefTanks)
                list.Add(Spot(FinaleTanks.XMax - 0.95f, t.CenterZ, t.GlassCenter, "小魚缸"));
            return list.ToArray();
        }

        /// <summary>給 <c>LocationRoot.AddPassengerSpot</c> 的（位置、面向）。</summary>
        public static IEnumerable<(Vector3 Position, float Yaw)> StandingSpotPoses
        {
            get
            {
                foreach (StandingSpot s in StandingSpots) yield return (s.Position, s.Yaw);
            }
        }

        // ======== 燈（兩種主要的光的顏色、強度在這裡調；其他燈在 AquariumLighting 最上面） ========

        /// <summary>
        /// 水槽的藍光（會投影子的那一盞）：放在壓克力後面的水裡、窗的上半，往廳裡照（窗框的影子就是窗的形狀）；cookie 是會動的水波光影。
        /// 第三版：廳變大（長凳離窗從 3.9 m 變 6.5 m），強度照距離的平方加大，照到長凳的亮度和以前差不多。
        /// </summary>
        public static readonly Color TankLightColor = new Color(0.42f, 0.72f, 1.00f);
        public const float TankLightIntensity = 30.0f;
        public static readonly Vector3 TankLightPosition = new Vector3(0f, 4.30f, Depth + 0.60f);
        public static readonly Vector3 TankLightTarget = new Vector3(0f, 0.30f, 17.0f);
        public const float TankLightRange = 21f;
        public const float TankLightAngle = 120f;
        /// <summary>水槽的散光（不投影子）：窗前、比較暗、範圍到廳的後牆為止（不投影子的燈會穿牆，範圍不能伸進後面的走廊）。</summary>
        public static readonly Color TankFillColor = new Color(0.30f, 0.55f, 0.95f);
        public const float TankFillIntensity = 4.0f;
        public static readonly Vector3 TankFillPosition = new Vector3(0f, 3.4f, Depth - 1.0f);
        public const float TankFillRange = 12.6f;
        /// <summary>
        /// 約會長凳的補光（不投影子、偏暖白）：天花板上的小投射燈（6.45 m 高），從長凳的前上方照坐著的人的臉，不然只剩藍色的剪影。
        /// 色溫約 3500 K 的暖白。燈離臉約 5.8 m（以前 3 m），強度跟著加大。
        /// </summary>
        public static readonly Color DateFillColor = new Color(1.00f, 0.86f, 0.72f);
        public const float DateFillIntensity = 9.0f;
        public static readonly Vector3 DateFillPosition = new Vector3(0f, CeilingHeight - 0.15f, DateBenchZ + 1.90f);
        public static readonly Vector3 DateFillTarget = new Vector3(0f, 0.95f, DateBenchZ - 0.05f);
        public const float DateFillRange = 9.0f;
        public const float DateFillAngle = 36f;

        // ======== 可走範圍 ========

        /// <summary>可走範圍和家具之間留的距離：頭的半徑 0.12 公尺再加 3 公分（地點的共通檢查用半徑 0.12 的膠囊）。</summary>
        public const float FurnitureClearance = 0.15f;
        /// <summary>玩家中心和牆保持的距離。</summary>
        public const float WallMargin = 0.20f;
        /// <summary>玩家中心和入口那面牆保持的距離：「離開」的按壓目標會從牆面往裡伸出 0.2 公尺，鏡頭不能進到它裡面。</summary>
        public const float EntranceWallMargin = 0.35f;
        /// <summary>玩家中心和壓克力面保持的距離（可以走到窗前，但鏡頭不會貼到壓克力上）。</summary>
        public const float AcrylicMargin = 0.30f;

        /// <summary>每個房間的可走範圍（離牆留距離；入口那面牆、大水槽的壓克力留得比較多）。</summary>
        public static Rect WalkableRect(Room r)
        {
            float zMin = r.ZMin + (r.Zone == AquariumZone.Corridor ? EntranceWallMargin : WallMargin);
            float zMax = r.ZMax - (r.Zone == AquariumZone.TankHall ? AcrylicMargin : WallMargin);
            return Rect.MinMaxRect(r.XMin + WallMargin, zMin, r.XMax - WallMargin, zMax);
        }

        /// <summary>兩區之間的開口走得過去的長方形（穿過牆的厚度，兩邊各伸進房間的可走範圍）。</summary>
        public static readonly Rect[] PassageRects =
        {
            // 通道 ↔ 水母廳（通道的西牆）
            Rect.MinMaxRect(JellyHall.XMax - WallMargin - 0.05f, CorridorToJelly.From + WallMargin, Corridor.XMin + WallMargin + 0.05f, CorridorToJelly.To - WallMargin),
            // 水母廳 ↔ 大水槽廳
            Rect.MinMaxRect(JellyToTank.From + WallMargin, JellyHall.ZMax - WallMargin - 0.05f, JellyToTank.To - WallMargin, TankHall.ZMin + WallMargin + 0.05f),
            // 大水槽廳 ↔ 小魚缸的走廊
            Rect.MinMaxRect(TankToFinale.From + WallMargin, FinaleTanks.ZMax - WallMargin - 0.05f, TankToFinale.To - WallMargin, TankHall.ZMin + WallMargin + 0.05f),
            // 回到入口的走廊 ↔ 通道
            Rect.MinMaxRect(Corridor.XMax - WallMargin - 0.05f, FinaleToCorridor.From + WallMargin, FinaleReturn.XMin + WallMargin + 0.05f, FinaleToCorridor.To - WallMargin),
            // 小魚缸走廊的轉角（往南那一段 ↔ 往西那一段，沒有牆）
            Rect.MinMaxRect(FinaleReturn.XMax - WallMargin - 0.05f, FinaleReturn.ZMin + WallMargin, FinaleTanks.XMin + WallMargin + 0.05f, FinaleReturn.ZMax - WallMargin),
        };

        /// <summary>
        /// 可走範圍：每個房間（離牆留距離）加上開口，扣掉每張長凳（往外加 <see cref="FurnitureClearance"/>）和圓柱水槽（底座的圓）。
        /// 地面整片是平的（y = 0，沒有台階）。入口外面不在範圍內。
        /// </summary>
        public static RectWalkableArea CreateWalkable()
        {
            var area = new RectWalkableArea();
            foreach (Room r in Rooms)
            {
                Rect w = WalkableRect(r);
                area.AddArea(w.xMin, w.xMax, w.yMin, w.yMax);
            }
            foreach (Rect p in PassageRects) area.AddArea(p.xMin, p.xMax, p.yMin, p.yMax);
            foreach (Footprint f in Furniture)
            {
                Rect b = f.Blocked;
                area.Block(b.xMin, b.xMax, b.yMin, b.yMax);
            }
            foreach (JellyTank t in Columns) area.BlockCircle(new Vector3(t.Center.x, 0f, t.Center.z), t.BaseRadius + FurnitureClearance);
            return area;
        }

        // ---- 走道的寬（給測試、說明用） ----

        /// <summary>約會長凳和兩側長凳之間的空隙（淨寬）。</summary>
        public static float BenchGapWidth => Mathf.Min(Benches[2].XMin - DateBench.XMax, DateBench.XMin - Benches[1].XMax);
        /// <summary>長凳的前緣到壓克力面（窗前站著看的空地，最淺的那一張）。</summary>
        public static float ViewingAreaDepth => Depth - DateBench.FrontZ;
        /// <summary>長凳的後緣到大水槽廳的後牆（最淺的那一張）。</summary>
        public static float BehindBenchesDepth => Mathf.Min(Benches[1].BackZ, DateBench.BackZ) - TankHall.ZMin;
        /// <summary>長凳兩端到側牆的走道淨寬（最窄的那一張）。</summary>
        public static float SideAisleWidth => HalfWidth - Mathf.Max(-Benches[1].XMin, Benches[2].XMax);

        /// <summary>整個水族館（四區）的範圍（牆的內面；高度到最高的天花板）。水槽、入口外面不算在裡面。</summary>
        public static Bounds InteriorBounds
        {
            get
            {
                var b = new Bounds(Rooms[0].Bounds.center, Rooms[0].Bounds.size);
                foreach (Room r in Rooms) b.Encapsulate(r.Bounds);
                return b;
            }
        }

        // ======== 魚 ========

        /// <summary>沙丁魚（マイワシ）的全長 0.22 公尺：成魚 20–22 cm [F1]、最大約 25 cm [F2]。</summary>
        public const float SardineLength = 0.22f;
        /// <summary>沙丁魚的數量（一整群，合成一個網格）：水槽從 300 t 變 920 t，魚群從 900 條加到 1,500 條（約 3.5 萬個三角形、一次繪製）。</summary>
        public const int SardineCount = 1500;
        /// <summary>每條魚繞著魚群中心游的半徑範圍（公尺，推估）和上下的範圍（± 公尺）。</summary>
        public const float SchoolLaneMin = 0.50f;
        public const float SchoolLaneMax = 2.10f;
        public const float SchoolHalfHeight = 0.85f;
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
        /// <summary>魚群中心移動的範圍：東西 ± 3.2、上下 3.0 ± 0.6、南北 30.9 ± 0.5 公尺（水槽的中央）。</summary>
        public const float SchoolCenterY = 3.0f;
        public const float SchoolCenterZ = (WaterFrontZ + TankBackZ) / 2f;

        /// <summary>魚群中心在時間 t 的位置：在水槽中層慢慢移動（幾個不同週期的正弦疊起來，不會重複得很明顯）。</summary>
        public static Vector3 SchoolCenterAt(float t)
        {
            return new Vector3(
                2.6f * Mathf.Sin(t * 0.040f) + 0.60f * Mathf.Sin(t * 0.13f + 1.3f),
                SchoolCenterY + 0.60f * Mathf.Sin(t * 0.07f + 0.9f),
                SchoolCenterZ + 0.50f * Mathf.Sin(t * 0.038f + 2.1f));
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
        /// <summary>魟魚的體盤寬 1.0、體盤長 0.75、尾長 0.95 公尺：アカエイ的體幅雌約 70 cm [F3]、體盤長可達 90 cm [F4]（推估）。</summary>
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
        /// 大水槽裡的大動物（6 隻）：鯊魚 2 隻（上層巡游、繞最大的圈）、魟魚 1 隻（中上層滑過去，看得到白色的肚子和胸鰭的波動）、
        /// 海龜 2 隻（中層，左右各繞一個小圈）、魟魚 1 隻（貼著沙地滑）。
        /// 都往同一個方向游（逆時針，從上往下看）；不同層的上下錯開、同一層的左右分開，身體不會撞在一起，也不會穿出水槽（AquariumSpecTests 逐 0.25 秒檢查 20 分鐘）。
        /// 轉彎時的傾斜：在眼睛上方的往圓心傾（繞到靠玻璃那一側時肚子朝觀眾）；貼著沙地的那隻魟魚反過來往外傾（背朝觀眾）。
        /// </summary>
        public static readonly Animal[] Animals =
        {
            new Animal(SharkId, SharkName, new AquariumSwimLoop(new Vector3(0.0f, 5.05f, SchoolCenterZ), 6.2f, 3.2f, 0.10f, 2f, 0.66f, 1f, 0.0f, 12f),
                SharkLength / 2f, 0.42f, 0.28f, 0.8f),
            new Animal(SharkId, SharkName, new AquariumSwimLoop(new Vector3(0.3f, 4.25f, SchoolCenterZ + 0.1f), 4.6f, 2.4f, 0.10f, 3f, 0.58f, 1f, 3.3f, 10f),
                SharkLength / 2f, 0.42f, 0.28f, 0.8f),
            new Animal(RayId, RayName, new AquariumSwimLoop(new Vector3(-0.2f, 3.45f, SchoolCenterZ - 0.1f), 5.4f, 2.7f, 0.06f, 2f, 0.40f, 1f, 1.2f, 12f),
                RayTailLength + RayDiscLength * 0.48f, RayDiscWidth / 2f, 0.20f, 0.6f),
            new Animal(TurtleId, TurtleName, new AquariumSwimLoop(new Vector3(-4.6f, 2.45f, SchoolCenterZ), 2.0f, 1.3f, 0.12f, 1f, 0.30f, 1f, 2.4f, 8f),
                0.62f, TurtleSpan / 2f, 0.30f, 0.5f),
            new Animal(TurtleId, TurtleName, new AquariumSwimLoop(new Vector3(4.6f, 2.45f, SchoolCenterZ - 0.2f), 2.0f, 1.3f, 0.12f, 1f, 0.28f, 1f, 5.5f, 8f),
                0.62f, TurtleSpan / 2f, 0.30f, 0.5f),
            new Animal(RayId, RayName, new AquariumSwimLoop(new Vector3(0.3f, 1.00f, SchoolCenterZ - 0.3f), 4.4f, 2.1f, 0.04f, 1f, 0.33f, 1f, 4.4f, -10f),
                RayTailLength + RayDiscLength * 0.48f, RayDiscWidth / 2f, 0.20f, 0.6f),
        };

        /// <summary>各種大動物的數量（材質一隻一個：擺動的相位不同）。</summary>
        public static int AnimalCount(string id)
        {
            int n = 0;
            foreach (Animal a in Animals)
                if (a.Id == id) n++;
            return n;
        }

        /// <summary>魚群的 FishMarker 的 GazeRadius（公尺）：整群大約這麼大。</summary>
        public const float SchoolGazeRadius = 2.2f;
        /// <summary>水母的 FishMarker 的 GazeRadius（公尺）：圓柱水槽的半徑左右。</summary>
        public const float JellyGazeRadius = 0.5f;
    }
}
