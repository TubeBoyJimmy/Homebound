using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 遊樂園（地點 amusement_park）的尺寸與配置：一座不大、有點年代的遊樂園，星期六的黃昏到剛入夜。
    /// 兩個人在入口廣場（30 × 25 公尺）逛：西邊是可麗餅攤、熱飲攤和一間關著的攤位，東邊是射擊攤、紀念品攤和一間關著的攤位，
    /// 北邊是觀覽車的搭乘處，後面是高約 42 公尺的觀覽車（24 台車廂、一圈 9 分鐘）。廣場中間的花台立著一根燈柱，燈串往四周的燈柱拉開。
    /// 遠處看得到雲霄飛車的軌道、慢慢轉的鞦韆塔、城市的燈和剛暗下來的天空。
    /// <para>
    /// 觀覽車的車廂裡面另外做在 <see cref="GondolaSetOrigin"/>（離廣場 4 公里，鏡頭的遠裁切面是 1.5 公里，兩邊互相看不到）：
    /// 流程用換位置的方式（出生點 <see cref="GondolaInsideSpawnId"/>）把兩個人帶進去；鏡頭在車廂裡時，整個園區（World 群組）
    /// 移到車廂外面對的位置，而且照觀覽車真的速度慢慢動（見 <see cref="AmusementParkRide"/>）。車廂本身不動，外面的景在動。
    /// </para>
    /// <para>
    /// 數字後面註明來源（2026-12-10 查的，網址和狀態在幫手的 results\reference.md）：「查過」是讀過原文，「未查證」是只看到搜尋結果的摘要，
    /// 「推估」是沒有查到可靠來源的經驗值。
    /// [W1] 日文維基「観覧車」：道頓堀大観覧車 1 周約 15 分、4 人座的車廂 32 台（查過）。
    /// [T1] 東京的觀覽車介紹：あらかわ遊園 直徑 38 m、高 40 m、一周 9 分；よみうりランド 直徑 57 m、高 59 m、一周 14 分（未查證）。
    /// [E1] 射的的租借套組：銃置きテーブル深 450 mm；景品的ひな壇三層，每層深 250 mm；本格射的ガン長 1,000 mm（查過）。
    /// [E2] 射的的 FAQ：景品的距離 2～3 m 程度（查過）。[E3] 另一家的射的銃長 660 mm（未查證）。
    /// [C1] 業務用電氣クレープ焼き器的燒面 φ360、φ410 mm（未查證）。
    /// [L1] 室外燈串 10 m 15 個燈泡（間隔約 0.67 m，查過）；[L2] 16 m 的燈串間隔約 0.5 m（未查證）。
    /// [P1] 長椅：沿用公園（<see cref="ParkSpec"/>）查過的 [B1][B2][K1][Y1]。
    /// </para>
    /// 座標：廣場的入口（南邊）的中點是原點，地面 y = 0；+Z 往廣場裡面（北，觀覽車那一邊），+X 是面向廣場時的右手邊（東）。
    /// 夕陽在背後（南偏西）：從廣場看觀覽車，背景是深藍的天空；回頭看入口，是還帶著橘色的地平線。
    /// </summary>
    public static class AmusementParkSpec
    {
        // ---- 介面：這些名稱是合約，流程的程式照這些名稱來找 ----

        public const string LocationId = "amusement_park";
        public const string DisplayName = "遊樂園";

        /// <summary>活動點的 id 和名稱（STORY-DATA.md 第 9 節的表，一個字都不能改）。</summary>
        public const string FerrisWheelActivityId = "ferris_wheel";
        public const string FerrisWheelActivityName = "摩天輪";
        public const string ShootingActivityId = "shooting_stall";
        public const string ShootingActivityName = "射擊攤位";
        public const string CrepeActivityId = "crepe_stand";
        public const string CrepeActivityName = "可麗餅攤";

        /// <summary>她的出生點（一定要第一個加：沒指定出生點時她站在這裡）：start 的左手邊，並肩、面向同一邊（VENUE8 第 1 節第 3 點）。</summary>
        public const string HeroineStartSpawnId = "heroine_start";
        /// <summary>
        /// 觀覽車車廂裡她站的位置（她的座位前面）。流程把她帶進車廂時一般直接讓她坐下；這個出生點也讓背景人物不會坐進車廂的座位
        /// （背景人物不坐任何 heroine_* 出生點 1.2 公尺內的座位）。
        /// </summary>
        public const string HeroineGondolaSpawnId = "heroine_gondola";
        /// <summary>可麗餅攤旁邊那張長椅前面、她的座位前方的站立位置（也讓背景人物不坐這張長椅）。</summary>
        public const string HeroineCrepeSpawnId = "heroine_crepe";
        /// <summary>觀覽車車廂裡、玩家座位旁邊的站立位置（交辦指定的名稱）。</summary>
        public const string GondolaInsideSpawnId = "gondola_inside";

        public const string GondolaSeatHeroineName = "gondola_seat_heroine";
        public const string GondolaSeatPlayerName = "gondola_seat_player";
        public const string CrepeSeatHeroineName = "crepe_seat_heroine";
        public const string CrepeSeatPlayerName = "crepe_seat_player";
        /// <summary>其他座位的物件名稱（和其他地點一樣）。</summary>
        public const string SeatObjectName = "座位";

        /// <summary>射擊攤檯面上的兩把軟木塞槍（獨立的物件；之後的任務會讓玩家拿起來）。第一把在玩家的位置前面，第二把在她的前面。</summary>
        public static readonly string[] CorkGunNames = { "cork_gun_1", "cork_gun_2" };
        /// <summary>每把槍的槍口（空的 Transform，forward 是射出去的方向）：槍的子物件，名稱是槍的名稱加這個。</summary>
        public const string MuzzleSuffix = "_muzzle";
        /// <summary>射擊攤架子上的獎品都放在這個群組底下（每個獎品是獨立的物件，名稱見 <see cref="PrizeName"/>）。</summary>
        public const string PrizeGroupName = "shooting_prizes";
        /// <summary>獎品的名稱：第 row 層（1 = 最下面）、從左（南）數過來第 index 個（都從 1 開始）。</summary>
        public static string PrizeName(int row, int index) => $"prize_{row}_{index}";
        /// <summary>拿在手上的可麗餅（獨立的物件，建好時是關著的；之後的流程打開、交到兩個人手上）。原點是手握的位置，+Y 是可麗餅的上方。</summary>
        public static readonly string[] HandCrepeNames = { "crepe_hand_1", "crepe_hand_2" };
        /// <summary>車廂裡拍照的建議鏡頭（活動點的 PhotoCamera 在廣場的排隊處；這一個是車廂裡的，給之後的拍照功能用）。</summary>
        public const string GondolaPhotoCameraName = "gondola_photo_camera";

        // ---- 廣場 ----

        /// <summary>廣場（鋪面）：東西 30 公尺、南北 25 公尺（交辦：約 30 × 25 公尺）。</summary>
        public const float PlazaXMin = -15f;
        public const float PlazaXMax = 15f;
        public const float PlazaZMax = 25f;
        /// <summary>南邊（入口那一側）的花圃：入口兩側各一長條，深 1.4 公尺（推估）。入口的開口寬 4.0 公尺。</summary>
        public const float EntranceHalfWidth = 2.0f;
        public const float SouthBedDepth = 1.4f;
        /// <summary>北邊（搭乘處兩側）的花圃：z 25.0–26.4，搭乘處的左右各一段。</summary>
        public const float NorthBedZMin = 25.0f;
        public const float NorthBedZMax = 26.4f;
        public const float NorthBedInnerX = 6.8f;
        /// <summary>花圃的緣石：高 0.15 公尺（推估）；花圃裡的土比緣石低一點。</summary>
        public const float BedCurbHeight = 0.15f;

        /// <summary>入口的拱門：兩根柱子（離中線 2.45 公尺、在花圃的端點）、高 4.2 公尺，上面是半圓的拱和燈泡（推估）。</summary>
        public const float ArchPostX = 2.45f;
        public const float ArchPostZ = -0.55f;
        public const float ArchPostHeight = 4.2f;
        public const float ArchPostSize = 0.32f;

        // ---- 攤位（西排、東排；正面都朝廣場） ----

        /// <summary>西排攤位的正面（櫃檯前緣）、東排攤位的正面（射擊攤的槍台前緣）。</summary>
        public const float StallFrontWestX = -13.5f;
        public const float StallFrontEastX = 13.45f;

        /// <summary>一間攤位的佔地：正面的 x（櫃檯前緣）、背面的 x、南北的範圍；攤位的屋簷高、櫃檯高。</summary>
        public readonly struct Stall
        {
            public readonly string Name;
            public readonly float FrontX;
            public readonly float BackX;
            public readonly float ZMin;
            public readonly float ZMax;
            public readonly float CounterHeight;
            public readonly float CounterDepth;

            public Stall(string name, float frontX, float backX, float zMin, float zMax, float counterHeight, float counterDepth)
            {
                Name = name;
                FrontX = frontX;
                BackX = backX;
                ZMin = zMin;
                ZMax = zMax;
                CounterHeight = counterHeight;
                CounterDepth = counterDepth;
            }

            /// <summary>正面朝哪邊（+X 或 −X：西排朝東、東排朝西）。</summary>
            public float FacingSign => BackX < FrontX ? 1f : -1f;
            public Vector3 Facing => new Vector3(FacingSign, 0f, 0f);
            public float Width => ZMax - ZMin;
            public float Depth => Mathf.Abs(BackX - FrontX);
            public float CenterZ => (ZMin + ZMax) / 2f;
            /// <summary>櫃檯後緣（攤位裡面那一側）的 x。</summary>
            public float CounterBackX => FrontX - FacingSign * CounterDepth;
            public Rect Footprint => Rect.MinMaxRect(Mathf.Min(FrontX, BackX), ZMin, Mathf.Max(FrontX, BackX), ZMax);
        }

        /// <summary>
        /// 射擊攤（東排中間）：寬 5.4 公尺；槍台（檯面）深 0.45（銃置きテーブル D450 [E1]）、高 0.92（推估：[E1] 是活動用的 0.70 矮桌，
        /// 攤位給大人站著靠是 0.9 左右）；檯面前緣到獎品台前緣 2.4 公尺（2～3 m [E2]）；獎品台三層到 3.15，後面掛著布幕，後牆在 3.55（x = 17.0）。
        /// </summary>
        public static readonly Stall ShootingStall = new Stall("射擊攤", StallFrontEastX, 17.0f, 9.8f, 15.2f, 0.92f, 0.45f);
        /// <summary>可麗餅攤（西排北段）：寬 3.6 公尺；櫃檯高 1.00、深 0.55（推估）。</summary>
        public static readonly Stall CrepeStand = new Stall("可麗餅攤", StallFrontWestX, -16.4f, 13.4f, 17.0f, 1.00f, 0.55f);
        /// <summary>熱飲攤（西排南段，咖啡、茶、可可）：只有外觀，櫃檯後面亮著燈。</summary>
        public static readonly Stall DrinkKiosk = new Stall("熱飲攤", StallFrontWestX, -16.0f, 3.6f, 6.4f, 1.00f, 0.45f);
        /// <summary>紀念品攤（東排南段）：只有外觀，架子上是抽象的小東西（杯子、抱枕、盆栽），沒有玩偶、沒有字。</summary>
        public static readonly Stall GoodsKiosk = new Stall("紀念品攤", StallFrontEastX, 16.0f, 3.6f, 6.4f, 0.95f, 0.40f);
        /// <summary>兩間關著的攤位（鐵捲門拉下來）。</summary>
        public static readonly Stall ClosedStallWest = new Stall("關著的攤位（西）", StallFrontWestX, -16.4f, 8.2f, 11.4f, 1.0f, 0.4f);
        public static readonly Stall ClosedStallEast = new Stall("關著的攤位（東）", StallFrontEastX, 16.4f, 17.0f, 20.2f, 1.0f, 0.4f);

        public static IEnumerable<Stall> Stalls
        {
            get
            {
                yield return ShootingStall;
                yield return CrepeStand;
                yield return DrinkKiosk;
                yield return GoodsKiosk;
                yield return ClosedStallWest;
                yield return ClosedStallEast;
            }
        }

        /// <summary>攤位的屋簷（帆布的遮雨棚）下緣離地 2.35、往前伸出 0.9 公尺（推估）。</summary>
        public const float AwningBottom = 2.35f;
        public const float AwningReach = 0.9f;
        /// <summary>攤位的屋頂高（推估）。</summary>
        public const float StallRoofHeight = 2.9f;

        // ---- 射擊攤裡面 ----

        /// <summary>獎品台（三層的ひな壇，前緣在槍台前緣後面 2.4 公尺）：每層深 0.25（[E1]），三層的頂面高 0.95、1.25、1.55（推估，往後一層比一層高）。</summary>
        public const float PrizeShelfFrontX = 15.85f;
        public const float PrizeStepDepth = 0.25f;
        public static readonly float[] PrizeStepTops = { 0.95f, 1.25f, 1.55f };
        /// <summary>每層 8 個（真的射的攤擺得很滿；推估）。</summary>
        public const int PrizesPerRow = 8;
        /// <summary>獎品放大 1.3 倍（物件的縮放：原本的尺寸是小東西的大小，從槍台 2.4 公尺外看太小）。</summary>
        public const float PrizeScale = 1.3f;
        /// <summary>獎品排在南北 10.6–14.4 之間（每排 6 個）。</summary>
        public const float PrizeRowZMin = 10.75f;
        public const float PrizeRowZMax = 14.25f;
        /// <summary>軟木塞槍：長 0.70 公尺（介於 660 mm [E3] 和 1,000 mm [E1] 之間；推估）、槍托朝客人、槍口朝獎品，平放在檯面上。</summary>
        public const float CorkGunLength = 0.70f;

        // ---- 可麗餅攤裡面 ----

        /// <summary>兩面圓形的鐵板（φ0.40 公尺；業務用 φ360、φ410 [C1]），放在櫃檯後面的工作台上（高 0.85）。</summary>
        public const float GriddleDiameter = 0.40f;
        public const float WorkCounterHeight = 0.85f;
        public static readonly Vector3[] Griddles = { new Vector3(-14.50f, 0f, 14.70f), new Vector3(-14.50f, 0f, 15.55f) };
        /// <summary>櫃檯上一排做好的樣品（6 個，捲成錐狀、上面有鮮奶油和水果的顏色）：櫃檯北段。</summary>
        public const int CrepeSampleCount = 6;

        // ---- 長椅、座位 ----

        /// <summary>座面高 0.46（合約，和電車的長椅一樣：<see cref="TrainCarSpec.SeatSurfaceHeight"/>）；公園長椅的座面一般 40–45 cm [P1]。</summary>
        public const float SeatSurfaceHeight = TrainCarSpec.SeatSurfaceHeight;
        /// <summary>長椅的座墊深 0.42、厚 0.04、每人寬 0.58（同公園 [P1]）。</summary>
        public const float SeatDepth = 0.42f;
        public const float SeatThickness = 0.04f;
        public const float SeatPitch = 0.58f;
        public const float SeatWidth = SeatPitch - 0.004f;
        public const float BenchEndFrame = 0.035f;
        public const float BackrestTop = 0.80f;
        public const float BackrestTilt = 12f;
        public const float BackrestThickness = 0.035f;
        public const float ArmrestTop = 0.66f;
        public const float BenchBackReach = 0.35f;
        public const float FrontLegSetback = 0.06f;
        /// <summary>坐姿的髖關節離椅背約 0.13 公尺（<see cref="TrainCarSpec.HipsFromBackrest"/>）。</summary>
        public const float HipsBackOffset = SeatDepth / 2f - TrainCarSpec.HipsFromBackrest;
        /// <summary>她的大腿（髖到膝）0.362 公尺、膝蓋要在座墊前緣前面至少 3 公分（合約）。</summary>
        public const float ThighLength = 0.362f;
        public const float KneeClearance = 0.03f;
        public const float StandOffset = 0.55f;
        /// <summary>可麗餅長椅上玩家那一格站起來時另外往右手邊（離她遠的那一邊）移的距離（同公園的約會長椅）。</summary>
        public const float CrepePlayerStandSide = 0.25f;
        /// <summary>可走範圍和家具之間留的距離：頭的半徑 0.12 再加 3 公分（同 CafeSpec、ParkSpec）。</summary>
        public const float FurnitureClearance = 0.15f;

        public enum BenchKind
        {
            /// <summary>一般的長椅（背景人物會坐）。</summary>
            Regular,
            /// <summary>可麗餅攤旁邊的那一張（兩個人坐著吃；背景人物不坐）。</summary>
            Crepe,
        }

        /// <summary>一張長椅：座位那一排的中心（地面）、面向（yaw，90 的倍數）、幾格。</summary>
        public readonly struct Bench
        {
            public readonly string Name;
            public readonly Vector3 Center;
            public readonly float Yaw;
            public readonly int Seats;
            public readonly BenchKind Kind;

            public Bench(string name, Vector3 center, float yaw, int seats, BenchKind kind)
            {
                Name = name;
                Center = new Vector3(center.x, 0f, center.z);
                Yaw = yaw;
                Seats = seats;
                Kind = kind;
            }

            public Quaternion Rotation => Quaternion.Euler(0f, Yaw, 0f);
            public Vector3 Facing => Rotation * Vector3.forward;
            public Vector3 Right => Vector3.Cross(Vector3.up, Facing);
            public float Length => Seats * SeatPitch + 2f * BenchEndFrame;
            /// <summary>第 i 格座墊中心正下方的地面（i = 0 在左手邊）。</summary>
            public Vector3 SeatCenter(int i) => Center + Right * ((i - (Seats - 1) / 2f) * SeatPitch);
            public Matrix4x4 Frame => Matrix4x4.TRS(Center, Rotation, Vector3.one);

            public Rect Footprint
            {
                get
                {
                    Matrix4x4 f = Frame;
                    Vector3 a = f.MultiplyPoint3x4(new Vector3(-Length / 2f, 0f, -BenchBackReach));
                    Vector3 b = f.MultiplyPoint3x4(new Vector3(Length / 2f, 0f, SeatDepth / 2f));
                    return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z));
                }
            }

            public Rect Blocked => Grow(Footprint, FurnitureClearance);
        }

        /// <summary>
        /// 七張長椅：南邊花圃前兩張（3 人座，面向觀覽車）、北邊花圃前兩張（3 人座，面向入口和夕陽）、中間花台的東西兩側各一張（2 人座，背靠花台）、
        /// 可麗餅攤北邊那一張（2 人座，面向廣場）。可麗餅的那一張一定是最後一張。
        /// </summary>
        public static readonly Bench[] Benches =
        {
            new Bench("南西的長椅", new Vector3(-8.2f, 0f, 0.78f), 0f, 3, BenchKind.Regular),
            new Bench("南東的長椅", new Vector3(8.2f, 0f, 0.78f), 0f, 3, BenchKind.Regular),
            new Bench("北西的長椅", new Vector3(-10.2f, 0f, 24.22f), 180f, 3, BenchKind.Regular),
            new Bench("北東的長椅", new Vector3(10.2f, 0f, 24.22f), 180f, 3, BenchKind.Regular),
            new Bench("花台西側的長椅", new Vector3(MastPlanterCenter.x - MastPlanterRadius - BenchBackReach - 0.04f, 0f, MastPlanterCenter.z), 270f, 2, BenchKind.Regular),
            new Bench("花台東側的長椅", new Vector3(MastPlanterCenter.x + MastPlanterRadius + BenchBackReach + 0.04f, 0f, MastPlanterCenter.z), 90f, 2, BenchKind.Regular),
            new Bench("可麗餅攤旁的長椅", new Vector3(-13.55f, 0f, 19.2f), 90f, 2, BenchKind.Crepe),
        };

        public static Bench CrepeBench => Benches[Benches.Length - 1];

        /// <summary>一個座位（<c>SeatSpot.Configure</c> 的三個參數，加上位置、面向、尺寸）。</summary>
        public readonly struct Seat
        {
            public readonly string Name;
            public readonly string Owner;
            /// <summary>座墊中心正下方的地面（y = 0）：就是 SeatSpot.SitPosition。</summary>
            public readonly Vector3 Center;
            public readonly Vector3 Facing;
            public readonly float Width;
            public readonly float Depth;
            public readonly float Thickness;
            public readonly float StandOffset;
            public readonly float StandSideOffset;

            public Seat(string name, string owner, Vector3 center, Vector3 facing, float width, float depth, float thickness, float standOffset, float standSideOffset)
            {
                Name = name;
                Owner = owner;
                Center = new Vector3(center.x, 0f, center.z);
                Facing = facing.normalized;
                Width = width;
                Depth = depth;
                Thickness = thickness;
                StandOffset = standOffset;
                StandSideOffset = standSideOffset;
            }

            public Vector3 Right => Vector3.Cross(Vector3.up, Facing);
            public Vector3 SitPosition => Center;
            public Vector3 StandPosition => Center + Facing * StandOffset + Right * StandSideOffset;
            public Vector3 CushionCenter => new Vector3(Center.x, SeatSurfaceHeight - Thickness / 2f, Center.z);
            /// <summary>hipsBackOffset（合約：座墊深 ÷ 2 − 0.13，而且 ≤ 0.332 − 座墊深 ÷ 2）。</summary>
            public float HipsBackOffset => Depth / 2f - TrainCarSpec.HipsFromBackrest;
            public Vector3 HipsPoint => CushionCenter - Facing * HipsBackOffset;
            public Vector3 Size => new Vector3(Width, Thickness, Depth);
            public Quaternion Rotation => Quaternion.LookRotation(Facing, Vector3.up);
        }

        /// <summary>廣場上的全部座位（每張長椅從左手邊數過來）。可麗餅攤旁的長椅：左邊（北）是她、右邊（南，靠攤位）是玩家。</summary>
        public static readonly Seat[] PlazaSeats = BuildPlazaSeats();

        static Seat[] BuildPlazaSeats()
        {
            var list = new List<Seat>();
            foreach (Bench bench in Benches)
            {
                for (int i = 0; i < bench.Seats; i++)
                {
                    string name = SeatObjectName;
                    float side = 0f;
                    if (bench.Kind == BenchKind.Crepe)
                    {
                        name = i == 0 ? CrepeSeatHeroineName : CrepeSeatPlayerName;
                        if (i == 1) side = CrepePlayerStandSide;
                    }
                    list.Add(new Seat(name, bench.Name, bench.SeatCenter(i), bench.Facing, SeatWidth, SeatDepth, SeatThickness, StandOffset, side));
                }
            }
            return list.ToArray();
        }

        public static Seat CrepeSeatHeroine => FindSeat(PlazaSeats, CrepeSeatHeroineName);
        public static Seat CrepeSeatPlayer => FindSeat(PlazaSeats, CrepeSeatPlayerName);

        static Seat FindSeat(Seat[] seats, string name)
        {
            foreach (Seat s in seats)
                if (s.Name == name) return s;
            throw new KeyNotFoundException(name);
        }

        // ---- 中間的花台、燈柱、燈串 ----

        /// <summary>
        /// 中間的圓形花台（半徑 2.0、緣石高 0.45，推估），中央立著燈串的主柱。往東偏 3 公尺：入口、排隊處、離開的那條視線（x = 0）不會被主柱擋住。
        /// </summary>
        /// <remarks>寫成屬性：<see cref="Benches"/> 的初始值在它前面就用到它（靜態欄位照檔案的順序初始化）。</remarks>
        public static Vector3 MastPlanterCenter => new Vector3(3.0f, 0f, 12.0f);
        public const float MastPlanterRadius = 2.0f;
        public const float MastPlanterHeight = 0.45f;
        /// <summary>主柱：高 7.2 公尺（燈串從頂端往四周拉開，推估），柱子半徑 0.10。</summary>
        public const float MastHeight = 7.2f;
        public const float MastRadius = 0.10f;
        /// <summary>周圍的燈柱：高 4.6 公尺（燈串的另一端），柱子半徑 0.065（推估，同公園燈的柱子）。</summary>
        public const float PoleHeight = 4.6f;
        public const float PoleRadius = 0.065f;
        /// <summary>燈串的燈泡間隔 0.60 公尺（10 m 15 個 [L1]、約 0.5 m [L2]），電球色；中間往下垂跨距的 3%（推估）。</summary>
        public const float BulbSpacing = 0.60f;
        public const float StringSagRatio = 0.03f;
        public static readonly Color BulbColor = new Color(1f, 0.78f, 0.52f);

        /// <summary>周圍的燈柱（燈串的另一端）。</summary>
        public static readonly Vector3[] Poles =
        {
            new Vector3(-13.9f, 0f, 1.7f), new Vector3(-13.95f, 0f, 12.3f), new Vector3(-12.3f, 0f, 24.5f), new Vector3(-4.2f, 0f, 24.4f),
            new Vector3(4.2f, 0f, 24.4f), new Vector3(12.3f, 0f, 24.5f), new Vector3(13.95f, 0f, 16.1f), new Vector3(13.95f, 0f, 8.55f),
            new Vector3(13.9f, 0f, 1.7f), new Vector3(3.3f, 0f, 0.75f), new Vector3(-3.3f, 0f, 0.75f),
        };

        /// <summary>可麗餅長椅旁邊的路燈（照兩個人的臉；高 3.8 公尺，推估）。</summary>
        public static readonly Vector3 CrepeBenchLamp = new Vector3(-13.95f, 0f, 20.35f);
        public const float CrepeBenchLampHeight = 3.8f;

        /// <summary>垃圾桶（半徑 0.25、高 0.85，推估）：南邊兩張長椅的外側。</summary>
        public static readonly Vector3[] Bins = { new Vector3(-9.85f, 0f, 0.62f), new Vector3(9.85f, 0f, 0.62f) };
        public const float BinRadius = 0.25f;
        public const float BinHeight = 0.85f;

        // ---- 觀覽車 ----

        /// <summary>
        /// 觀覽車：吊點（車廂吊在輪子上的點）的半徑 19.0 公尺（直徑 38 m）、軸心高 22.43 公尺，最高點約 41.7 公尺
        /// （あらかわ遊園 直徑 38 m、高 40 m [T1]）。車廂吊在輪子的南側（廣場那一側），輪子後面（北）是 A 字形的支架。
        /// </summary>
        public static readonly Vector3 WheelHub = new Vector3(0f, 22.43f, 31.0f);
        public const float PivotRadius = 19.0f;
        /// <summary>24 台車廂（弧長約 5 公尺一台；推估。道頓堀的是 32 台 [W1]，那一座比較大）。</summary>
        public const int GondolaCount = 24;
        /// <summary>一圈 540 秒（9 分鐘：あらかわ遊園一周 9 分 [T1]；大型的 14–17 分）。車廂的速度約 0.22 m/s。</summary>
        public const float RevolutionSeconds = 540f;
        /// <summary>輪子的前後兩圈環（前 30.5、後 31.5）、中間的軸筒（半徑 1.0，30.0–32.0）、後面的軸承（34.5）。</summary>
        public const float RimFrontZ = 30.5f;
        public const float RimBackZ = 31.5f;
        public const float HubRadius = 1.0f;
        public const float BearingZ = 34.5f;
        /// <summary>車廂的中心（前後方向）：前環往南 1.75 公尺（吊臂從前環伸出來，吊點在車廂頂的正中央）。</summary>
        public const float GondolaCenterZ = 28.75f;
        /// <summary>吊點到車廂地板 2.43 公尺：最低點的車廂地板就是搭乘處的月台（1.0 公尺）。</summary>
        public const float PivotToFloor = 2.43f;

        /// <summary>第 k 台車廂在輪子轉了 wheelAngle 度時的角度（0 = 最高點，往東為正）。</summary>
        public static float GondolaAngle(int k, float wheelAngle) => wheelAngle + k * 360f / GondolaCount;
        /// <summary>角度 θ（度，0 = 最高點、往東為正）的吊點。</summary>
        public static Vector3 PivotAt(float thetaDegrees)
        {
            float t = thetaDegrees * Mathf.Deg2Rad;
            return new Vector3(WheelHub.x + PivotRadius * Mathf.Sin(t), WheelHub.y + PivotRadius * Mathf.Cos(t), GondolaCenterZ);
        }
        /// <summary>角度 θ 的車廂地板的中心。</summary>
        public static Vector3 GondolaFloorAt(float thetaDegrees) => PivotAt(thetaDegrees) + Vector3.down * PivotToFloor;

        // ---- 車廂（推估：4 人座的舊式車廂，[W1] 只有「4 人座」沒有尺寸） ----

        /// <summary>
        /// 車廂外面：左右（X）1.55、前後（Z）1.70、地板到屋頂 2.18 公尺；裡面 1.45 × 1.60、高 1.95 公尺
        /// （小型車廂的裡面大約 1.8–2.0 公尺；站起來時頭不會碰到天花板和燈：推估）。
        /// </summary>
        public const float GondolaOuterHalfWidth = 0.775f;
        public const float GondolaOuterHalfDepth = 0.85f;
        public const float GondolaRoofTop = 2.18f;
        public const float GondolaInnerHalfWidth = 0.725f;
        public const float GondolaInnerHalfDepth = 0.80f;
        public const float GondolaCeiling = 1.95f;
        /// <summary>
        /// 兩張面對面的長椅（貼著南牆、北牆，各坐兩人）：座墊深 0.40（合約 0.40–0.46）、厚 0.06、寬 0.56，靠墊厚 0.08、靠背頂 0.90。
        /// 兩個人斜對角坐：玩家在北邊那張的東半（面向南，背後是輪子），她在南邊那張的西半（面向北，背後是窗外的夕陽和城市）。
        /// </summary>
        public const float GondolaSeatDepth = 0.40f;
        public const float GondolaSeatThickness = 0.06f;
        public const float GondolaSeatWidth = 0.56f;
        public const float GondolaBackCushion = 0.08f;
        public const float GondolaBackrestTop = 0.90f;
        public const float GondolaSeatX = 0.36f;
        public static float GondolaSeatZ => GondolaInnerHalfDepth - GondolaBackCushion - GondolaSeatDepth / 2f;
        /// <summary>座墊前緣（南北兩張）離中線多遠：兩張之間 0.64 公尺。</summary>
        public static float GondolaSeatFrontZ => GondolaInnerHalfDepth - GondolaBackCushion - GondolaSeatDepth;
        public const float GondolaStandOffset = 0.45f;
        /// <summary>窗：南北兩面從 0.90 到 1.72 公尺（靠背上面）、東面從 0.62 到 1.72，西面是門（上半是窗）。</summary>
        public const float GondolaEndWindowSill = 0.90f;
        public const float GondolaSideWindowSill = 0.62f;
        public const float GondolaWindowHead = 1.72f;

        /// <summary>車廂裡面這一組佈景的位置（車廂地板的中心）：離廣場 4 公里（鏡頭的遠裁切面 1.5 公里，兩邊互相看不到）。</summary>
        public static readonly Vector3 GondolaSetOrigin = new Vector3(4000f, 0f, 0f);
        /// <summary>鏡頭離 <see cref="GondolaSetOrigin"/> 這麼近時，整個園區移到車廂外面（見 <see cref="AmusementParkRide"/>）。</summary>
        public const float GondolaViewRadius = 60f;
        /// <summary>佈景裡的車廂在輪子上是第幾台（它在園區那一份會被藏起來）。</summary>
        public const int RideGondolaIndex = 0;

        /// <summary>車廂裡的座位（座標是車廂地板中心的相對位置；加上 <see cref="GondolaSetOrigin"/> 就是世界座標）。</summary>
        public static Seat GondolaSeatPlayerLocal => new Seat(GondolaSeatPlayerName, "車廂", new Vector3(GondolaSeatX, 0f, GondolaSeatZ), Vector3.back,
            GondolaSeatWidth, GondolaSeatDepth, GondolaSeatThickness, GondolaStandOffset, 0f);
        public static Seat GondolaSeatHeroineLocal => new Seat(GondolaSeatHeroineName, "車廂", new Vector3(-GondolaSeatX, 0f, -GondolaSeatZ), Vector3.forward,
            GondolaSeatWidth, GondolaSeatDepth, GondolaSeatThickness, GondolaStandOffset, 0f);

        public static Seat Offset(Seat s, Vector3 origin) =>
            new Seat(s.Name, s.Owner, s.Center + origin, s.Facing, s.Width, s.Depth, s.Thickness, s.StandOffset, s.StandSideOffset);

        public static Seat GondolaSeatPlayer => Offset(GondolaSeatPlayerLocal, GondolaSetOrigin);
        public static Seat GondolaSeatHeroine => Offset(GondolaSeatHeroineLocal, GondolaSetOrigin);

        /// <summary>gondola_inside：玩家座位的前面偏中間一點（車廂中線上），面向南（她和窗外的夕陽）。</summary>
        public static Vector3 GondolaInsideSpot => GondolaSetOrigin + new Vector3(GondolaSeatX, 0f, 0f);
        public const float GondolaInsideYaw = 180f;
        /// <summary>heroine_gondola：她的座位前面，面向北。離玩家站起來的位置 0.73 公尺（她站著的範圍是 0.6）。</summary>
        public static Vector3 HeroineGondolaSpot => GondolaSetOrigin + new Vector3(-GondolaSeatX, 0f, -0.02f);
        public const float HeroineGondolaYaw = 0f;
        /// <summary>車廂裡的燈（天花板中央的圓形燈）：很柔的暖光，照得到兩個人的臉。</summary>
        public static Vector3 GondolaLampLocal => new Vector3(0f, GondolaCeiling - 0.09f, 0f);
        /// <summary>車廂裡拍照的建議鏡頭：玩家坐著的眼睛（1.2 公尺），看她的臉（背後是南窗外的夕陽）。</summary>
        public static Vector3 GondolaPhotoCameraLocal => new Vector3(GondolaSeatX - 0.06f, 1.2f, GondolaSeatZ + 0.02f);

        // ---- 搭乘處 ----

        /// <summary>月台高 1.0 公尺（推估）；樓梯 6 階（每階 0.167）、5 段踏板（每段 0.32），寬 3.2 公尺，從 z 24.8 上到 26.4。</summary>
        public const float PlatformHeight = 1.0f;
        public const float StairsHalfWidth = 1.6f;
        public const float StairsZMin = 24.8f;
        public const float StairsZMax = 26.4f;
        public const int StairRisers = 6;
        /// <summary>月台（南側）：x −6.5–6.5、z 26.4–27.85；車廂通過的槽 27.85–29.65；北側的窄月台 29.65–30.15。</summary>
        public const float PlatformHalfWidth = 6.5f;
        public const float PlatformSouthZMax = 27.85f;
        public const float PlatformSlotZMax = 29.65f;
        public const float PlatformNorthZMax = 30.15f;
        /// <summary>排隊的欄杆（兩條，x = ±1.05，從 z 21.9 到樓梯；扶手高 0.95，柱子每 0.9 公尺一支，推估）。</summary>
        public const float QueueRailX = 1.05f;
        public const float QueueRailZMin = 21.9f;
        public const float QueueRailHeight = 0.95f;
        public const float QueueRailRadius = 0.03f;
        /// <summary>操作員的小亭子（月台的東邊）。</summary>
        public static readonly Rect BoothRect = Rect.MinMaxRect(3.4f, 26.5f, 4.9f, 27.75f);

        // ---- 出生點、離開 ----

        /// <summary>start：入口內側 1.0 公尺、開口的正中間，面向廣場（+Z，背對入口）。</summary>
        public static readonly Vector3 StartSpot = new Vector3(0f, 0f, 1.0f);
        public const float StartYaw = 0f;
        /// <summary>heroine_start：start 的左手邊 0.8 公尺（並肩，0.7–0.9），面向同一邊。</summary>
        public static readonly Vector3 HeroineStartSpot = new Vector3(-0.8f, 0f, 1.0f);
        public const float HeroineStartYaw = 0f;
        public const float ExitBehindStart = 1.0f;
        public const float ExitHeight = 1.2f;
        public static readonly Vector3 ExitSize = new Vector3(1.4f, 2.4f, 0.4f);
        public static Vector3 ExitCenter => StartSpot - Quaternion.Euler(0f, StartYaw, 0f) * Vector3.forward * ExitBehindStart + Vector3.up * ExitHeight;

        /// <summary>heroine_crepe：可麗餅長椅她那一格（北）的前方 0.78 公尺，面向長椅（同公園的 heroine_bench）。</summary>
        public static Vector3 HeroineCrepeSpot => CrepeSeatHeroine.Center + CrepeBench.Facing * 0.78f + CrepeBench.Right * 0.06f;
        public const float HeroineCrepeYaw = 270f;

        // ---- 活動點（兩個人的位置相距 0.75 公尺、並肩；她一律在左手邊） ----

        public const float ActivityPairSpacing = 0.75f;

        /// <summary>摩天輪：排隊的欄杆裡，樓梯前面，面向觀覽車（+Z）。看的東西是輪子的軸心。</summary>
        public static readonly Vector3 WheelQueuePlayer = new Vector3(0.375f, 0f, 23.55f);
        public static readonly Vector3 WheelQueueHeroine = new Vector3(-0.375f, 0f, 23.55f);
        public const float WheelQueueYaw = 0f;
        public static Vector3 WheelLookTarget => WheelHub;
        /// <summary>
        /// 拍照：她的前方 3.7 公尺、稍微偏西（排隊的欄杆外），背後是搭乘處、最下面的幾台車廂和亮著燈的輪子的下半圈
        /// （鏡頭不能往上仰超過 10 度，整個輪子拍不進去；要拍整個輪子得站很遠，她就太小了）。
        /// </summary>
        public static readonly Vector3 WheelPhotoCamera = new Vector3(-0.9f, 1.5f, 19.9f);

        /// <summary>射擊攤：槍台前面 0.55 公尺，面向獎品（+X）。她在左手邊（北）。</summary>
        public static readonly Vector3 ShootingPlayer = new Vector3(12.90f, 0f, 12.15f);
        public static readonly Vector3 ShootingHeroine = new Vector3(12.90f, 0f, 12.90f);
        public const float ShootingYaw = 90f;
        public static Vector3 ShootingLookTarget => new Vector3(PrizeShelfFrontX + PrizeStepDepth * 1.5f, 1.45f, (PrizeRowZMin + PrizeRowZMax) / 2f);
        /// <summary>拍照：她的左前方（廣場那一側），斜斜看她，背後是射擊攤裡面的獎品和燈。</summary>
        public static readonly Vector3 ShootingPhotoCamera = new Vector3(11.5f, 1.5f, 14.6f);

        /// <summary>可麗餅攤：櫃檯前面 0.55 公尺，面向攤位（−X）。她在左手邊（南）。</summary>
        public static readonly Vector3 CrepePlayer = new Vector3(-12.95f, 0f, 15.80f);
        public static readonly Vector3 CrepeHeroine = new Vector3(-12.95f, 0f, 15.05f);
        public const float CrepeYaw = 270f;
        public static Vector3 CrepeLookTarget => new Vector3(Griddles[0].x, WorkCounterHeight + 0.05f, (Griddles[0].z + Griddles[1].z) / 2f);
        /// <summary>拍照：她的右前方（廣場那一側、南邊），背後是可麗餅攤的櫃檯和招牌。</summary>
        public static readonly Vector3 CrepePhotoCamera = new Vector3(-11.1f, 1.5f, 13.5f);

        // ---- 背景人物（站著的位置）：兩兩成對、三三兩兩，在攤位前排隊；不擋活動點和動線 ----

        public static readonly (Vector3 position, float yaw, string what)[] PassengerSpots =
        {
            (new Vector3(-12.75f, 0f, 13.55f), 270f, "可麗餅攤前等著拿"),
            (new Vector3(-12.05f, 0f, 13.15f), 300f, "可麗餅攤前等著拿（同伴）"),
            (new Vector3(12.90f, 0f, 10.55f), 90f, "射擊攤的南端"),
            (new Vector3(12.20f, 0f, 10.05f), 60f, "射擊攤的南端（看朋友打）"),
            (new Vector3(-12.90f, 0f, 5.45f), 270f, "熱飲攤前"),
            (new Vector3(-12.25f, 0f, 6.20f), 250f, "熱飲攤前（同伴）"),
            (new Vector3(12.90f, 0f, 5.25f), 90f, "紀念品攤前"),
            (new Vector3(7.05f, 0f, 9.10f), 230f, "花台旁邊聊天（三個人）"),
            (new Vector3(7.75f, 0f, 9.75f), 250f, "花台旁邊聊天（三個人）"),
            (new Vector3(7.10f, 0f, 10.45f), 200f, "花台旁邊聊天（三個人）"),
            (new Vector3(4.30f, 0f, 21.20f), 10f, "抬頭看觀覽車"),
            (new Vector3(5.00f, 0f, 21.45f), 350f, "抬頭看觀覽車（同伴）"),
            (new Vector3(-6.60f, 0f, 9.00f), 120f, "廣場西邊站著聊天"),
            (new Vector3(-6.05f, 0f, 9.60f), 210f, "廣場西邊站著聊天（同伴）"),
            (new Vector3(-4.30f, 0f, 17.20f), 40f, "面對面聊天"),
            (new Vector3(-3.70f, 0f, 17.75f), 220f, "面對面聊天"),
            (new Vector3(10.95f, 0f, 20.40f), 300f, "北東的長椅旁"),
            (new Vector3(-8.40f, 0f, 21.30f), 160f, "北西的長椅前看廣場"),
        };

        // ---- 可走範圍 ----

        /// <summary>玩家中心和地界保持的距離：「離開」的按壓目標從地界往廣場伸 0.2 公尺，鏡頭不能進到它裡面（同 ParkSpec.ExitClearZ）。</summary>
        public const float ExitClearZ = 0.35f;
        /// <summary>玩家中心和燈柱、欄杆、柱子保持的距離。</summary>
        public const float WallMargin = 0.3f;
        /// <summary>廣場可以走的長方形：兩排攤位的正面之間、入口到樓梯前。</summary>
        public static Rect PlazaWalk => Rect.MinMaxRect(StallFrontWestX + FurnitureClearance, ExitClearZ, StallFrontEastX - FurnitureClearance, StairsZMin - FurnitureClearance);
        /// <summary>車廂裡可以走的長方形（兩張長椅的座墊前緣之間、離牆 0.2 公尺）。</summary>
        public static Rect GondolaWalk => Rect.MinMaxRect(GondolaSetOrigin.x - GondolaInnerHalfWidth + 0.2f, GondolaSetOrigin.z - GondolaSeatFrontZ + FurnitureClearance,
            GondolaSetOrigin.x + GondolaInnerHalfWidth - 0.2f, GondolaSetOrigin.z + GondolaSeatFrontZ - FurnitureClearance);

        public static IEnumerable<(string name, Rect blocked)> BlockedRects
        {
            get
            {
                foreach (Bench b in Benches) yield return (b.Name, b.Blocked);
                // 排隊的兩條欄杆（細長的長方形）
                foreach (float side in new[] { -1f, 1f })
                {
                    float x = side * QueueRailX;
                    float m = QueueRailRadius + FurnitureClearance;
                    yield return ("排隊的欄杆", Rect.MinMaxRect(x - m, QueueRailZMin - m, x + m, StairsZMin));
                }
            }
        }

        public static IEnumerable<(string name, Vector3 center, float radius)> BlockedCircles
        {
            get
            {
                yield return ("中間的花台", MastPlanterCenter, MastPlanterRadius + FurnitureClearance);
                foreach (Vector3 p in Poles) yield return ("燈柱", p, PoleRadius + WallMargin);
                yield return ("長椅旁的路燈", CrepeBenchLamp, PoleRadius + WallMargin);
                foreach (Vector3 b in Bins) yield return ("垃圾桶", b, BinRadius + FurnitureClearance);
            }
        }

        public static Rect Grow(Rect r, float margin) => Rect.MinMaxRect(r.xMin - margin, r.yMin - margin, r.xMax + margin, r.yMax + margin);

        /// <summary>可走範圍：廣場（扣掉長椅、花台、燈柱、欄杆、垃圾桶），加上觀覽車車廂裡面那一小塊（和廣場不相連：流程用換位置的方式進出）。</summary>
        public static RectWalkableArea CreateWalkable()
        {
            var area = new RectWalkableArea();
            Rect plaza = PlazaWalk;
            area.AddArea(plaza.xMin, plaza.xMax, plaza.yMin, plaza.yMax);
            Rect gondola = GondolaWalk;
            area.AddArea(gondola.xMin, gondola.xMax, gondola.yMin, gondola.yMax);
            foreach ((string _, Rect b) in BlockedRects) area.Block(b.xMin, b.xMax, b.yMin, b.yMax);
            foreach ((string _, Vector3 center, float radius) in BlockedCircles) area.BlockCircle(center, radius);
            return area;
        }

        // ---- 天空、光 ----

        /// <summary>太陽（已經在地平線下）的方向：南偏西（從廣場看是入口的方向，偏右手邊的反方向），在地平線下 4 度（blue hour：地平線下 4–8 度）。</summary>
        public static readonly Vector3 SunDirection = new Vector3(-0.32f, -0.07f, -0.945f).normalized;
        /// <summary>夕陽餘暉的方向光：從同一個方位、地平線上 6 度照過來（太陽已經下山，光其實來自地平線那一片亮的天空），很弱的暖色，不投影。</summary>
        public const float GlowElevation = 6f;

        /// <summary>城市的燈：建好時亮了 45%；在廣場上 15 分鐘慢慢到 75%；坐觀覽車到最高點時到 97%（一盞一盞亮起來）。</summary>
        public const float LightsOnAtStart = 0.45f;
        public const float LightsOnAfterWhile = 0.75f;
        public const float LightsOnDriftSeconds = 900f;
        public const float LightsOnAtTop = 0.97f;
        /// <summary>每一盞燈從暗到亮：開燈的比例跨過它自己的門檻之後，再增加這麼多才全亮（坐觀覽車時最快也要 2 秒多，慢慢亮起來，不會一閃）。</summary>
        public const float LightFadeWidth = 0.02f;

        /// <summary>坐上車廂時從哪個角度開始：最高點前 60 度（上升中；搭乘的那一段由流程的淡出淡入帶過）。</summary>
        public const float RideStartAngle = -60f;
        /// <summary>到最低點（180 度）就停下來：回到月台了。</summary>
        public const float RideEndAngle = 180f;
        public static float RideDegreesPerSecond => 360f / RevolutionSeconds;
        /// <summary>從上車到最高點的秒數（9 分鐘一圈：90 秒）。</summary>
        public static float RideSecondsToTop => -RideStartAngle / RideDegreesPerSecond;

        /// <summary>遠處的鞦韆塔慢慢轉：一圈 40 秒（真的鞦韆塔快很多；這裡只是遠景，慢一點比較柔）。</summary>
        public const float SwingTowerRevolutionSeconds = 40f;
        public static readonly Vector3 SwingTowerCenter = new Vector3(-58f, 0f, 34f);

        // ---- 路程、預算 ----

        /// <summary>從 start 到最遠的活動點，路程不超過 60 公尺（VENUE8 第 1 節第 5 點）。</summary>
        public const float MaxWalkToActivity = 60f;
        /// <summary>即時燈的上限（夕陽的方向光 1、攤位 4、廣場和搭乘處 4、長椅旁 1、車廂 1）。</summary>
        public const int MaxRealtimeLights = 12;
        public const int MaxShadowedLights = 2;
        public const int MaxRenderers = 220;
        public const int MaxTriangles = 250000;
    }
}
