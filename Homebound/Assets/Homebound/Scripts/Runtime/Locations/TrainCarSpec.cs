using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 通勤電車車廂的尺寸與配置（DESIGN.md §5 M2.5）。
    /// 參考 JR 東日本 E235／E233 系這類 20 公尺級、單側 4 門、長椅座位的通勤電車；只取尺寸，
    /// 不使用真實業者的標誌、路線名或配色名稱。每個數字都註明來源，「推估」代表沒有找到可靠來源。
    /// 座標：車廂中心在原點，地板 y = 0，X 是車寬方向，Z 是車長方向。
    /// </summary>
    public static class TrainCarSpec
    {
        // ---- 車體 ----

        /// <summary>車內寬。車體外寬 2.95 公尺（E235，Wikipedia），扣掉兩側壁厚的推估值。</summary>
        public const float InteriorWidth = 2.80f;
        public const float HalfWidth = InteriorWidth / 2f;
        /// <summary>車內長（20 公尺級車輛，推估）。</summary>
        public const float InteriorLength = 19.5f;
        public const float HalfLength = InteriorLength / 2f;
        /// <summary>天花板高度（推估）。</summary>
        public const float CeilingHeight = 2.25f;
        public const float WallThickness = 0.06f;

        // ---- 座位（長椅） ----

        /// <summary>每人座位寬 460 公釐（E235，Wikipedia、新聞）。</summary>
        public const float SeatWidth = 0.46f;
        /// <summary>
        /// 座面高度。參考值是 420 公釐（E233，慶應大學論文）；遊戲裡用 460 公釐，
        /// 因為女主角坐下時髖關節在 0.57 公尺，座面 0.42 會讓她懸空約 15 公分。
        /// </summary>
        public const float SeatSurfaceHeight = 0.46f;
        /// <summary>座面深度 430 公釐（E233，慶應大學論文）。</summary>
        public const float SeatDepth = 0.43f;
        public const float SeatCushionThickness = 0.10f;
        /// <summary>背靠頂端離地的高度（論文寫「背ずり高 785mm」，量法沒有確認，推估）。</summary>
        public const float BackrestTop = 0.80f;
        public const float BackrestThickness = 0.10f;
        /// <summary>座位前緣到車壁的距離。</summary>
        public const float SeatFrontFromWall = BackrestThickness + SeatDepth;
        /// <summary>座位前緣的 |x|。</summary>
        public const float SeatFrontX = HalfWidth - SeatFrontFromWall;
        /// <summary>坐姿時髖關節離背靠的距離（推估）：座位的「臀部位置」比座墊中心往後這麼多。</summary>
        public const float HipsFromBackrest = 0.13f;
        /// <summary>玩家從座位站起來時，往走道方向離開的距離：要落在走道可以走的範圍內。</summary>
        public const float SeatStandOffset = 0.50f;
        /// <summary>座墊中心的 |x|。</summary>
        public const float SeatCushionCenterX = HalfWidth - BackrestThickness - SeatDepth / 2f;
        /// <summary>坐姿的臀部位置比座墊中心往背靠方向移多少。</summary>
        public const float SeatHipsBackOffset = SeatDepth / 2f - HipsFromBackrest;
        public const int LongSeatCount = 7;
        public const int EndSeatCount = 3;

        // ---- 擋板（座位端、靠門的那一側） ----

        public const float PartitionThickness = 0.05f;
        /// <summary>擋板從車壁往內的深度：比座位前緣多 5 公分。</summary>
        public const float PartitionDepth = SeatFrontFromWall + 0.05f;
        /// <summary>擋板高度（推估：接近行李架）。</summary>
        public const float PartitionHeight = 1.65f;
        /// <summary>擋板上半部是半透明的，從這個高度開始（推估）。</summary>
        public const float PartitionGlassFrom = 0.95f;

        // ---- 車門 ----

        public const int DoorsPerSide = 4;
        /// <summary>車門開口寬 1.3 公尺（JR 通勤電車常見值，未查證）。</summary>
        public const float DoorWidth = 1.30f;
        /// <summary>車門高度（推估）。</summary>
        public const float DoorHeight = 1.85f;
        /// <summary>擋板到門框之間的門柱寬（推估）。</summary>
        public const float DoorSideGap = 0.10f;

        // ---- 行李架、吊環、扶桿 ----

        /// <summary>行李架高度 1678 公釐（JR 東日本 2017 年新聞稿，E235 山手線）。</summary>
        public const float LuggageRackHeight = 1.678f;
        /// <summary>優先席上方的行李架高度 1628 公釐（同上）。</summary>
        public const float PriorityRackHeight = 1.628f;
        public const float LuggageRackDepth = 0.30f;
        /// <summary>吊環握把下緣約 1630 公釐（網路問答，未查證）。</summary>
        public const float StrapHandleBottom = 1.63f;
        public const float StrapRailHeight = 1.92f;
        /// <summary>吊環橫桿的 |x|：大約在座位前緣上方（推估）。</summary>
        public const float StrapRailX = 0.80f;
        public const float StrapSpacing = 0.25f;
        public const float StrapRingRadius = 0.07f;
        /// <summary>扶桿的 |x|：長椅前緣（推估）。</summary>
        public const float PoleX = SeatFrontX - 0.03f;
        public const float PoleTop = 1.90f;

        // ---- 窗戶 ----

        /// <summary>側窗下緣（推估：背靠上方）。</summary>
        public const float WindowBottom = 0.86f;
        /// <summary>側窗上緣（推估）。</summary>
        public const float WindowTop = 1.75f;

        // ---- 玩家可以走的範圍 ----

        /// <summary>玩家中心和座位、擋板前緣保持的距離。</summary>
        public const float SeatEdgeMargin = 0.20f;
        /// <summary>玩家中心和車門、側壁保持的距離。</summary>
        public const float WallMargin = 0.25f;
        /// <summary>玩家中心和車廂兩端保持的距離。</summary>
        public const float EndMargin = 0.40f;
        /// <summary>門區比門的開口窄這麼多，避免玩家卡進門邊的角落。</summary>
        public const float DoorZoneInset = 0.05f;

        /// <summary>座位區走道的半寬：擋板前緣再往內 <see cref="SeatEdgeMargin"/>。</summary>
        public const float AisleHalfWidth = HalfWidth - PartitionDepth - SeatEdgeMargin;
        /// <summary>門區可以走到的半寬：靠近車門。</summary>
        public const float DoorZoneHalfWidth = HalfWidth - WallMargin;

        // ---- 配置（由上面的數字排出來；測試會檢查互不重疊） ----

        public const float LongBenchLength = LongSeatCount * SeatWidth;
        public const float EndBenchLength = EndSeatCount * SeatWidth;
        /// <summary>相鄰兩張長椅中心的距離：長椅＋兩片擋板＋兩根門柱＋一道門。</summary>
        public const float BenchPitch = LongBenchLength + 2f * (PartitionThickness + DoorSideGap) + DoorWidth;
        const float FirstDoorCenter = LongBenchLength / 2f + PartitionThickness + DoorSideGap + DoorWidth / 2f;
        const float EndBenchStart = FirstDoorCenter + BenchPitch + DoorWidth / 2f + DoorSideGap + PartitionThickness;

        /// <summary>單側 4 道門的中心 z（兩側相同）。</summary>
        public static readonly float[] DoorCenters =
        {
            -(FirstDoorCenter + BenchPitch), -FirstDoorCenter, FirstDoorCenter, FirstDoorCenter + BenchPitch,
        };

        /// <summary>座位區：中間 3 張 7 人長椅，兩端各 1 張 3 人的優先席。</summary>
        public static readonly BenchLayout[] Benches =
        {
            new BenchLayout(-(EndBenchStart + EndBenchLength / 2f), EndSeatCount, priority: true),
            new BenchLayout(-BenchPitch, LongSeatCount, priority: false),
            new BenchLayout(0f, LongSeatCount, priority: false),
            new BenchLayout(BenchPitch, LongSeatCount, priority: false),
            new BenchLayout(EndBenchStart + EndBenchLength / 2f, EndSeatCount, priority: true),
        };

        /// <summary>一張長椅：中心 z、人數、是不是優先席。</summary>
        public readonly struct BenchLayout
        {
            public readonly float CenterZ;
            public readonly int Seats;
            public readonly bool Priority;

            public BenchLayout(float centerZ, int seats, bool priority)
            {
                CenterZ = centerZ;
                Seats = seats;
                Priority = priority;
            }

            public float Length => Seats * SeatWidth;
            public float StartZ => CenterZ - Length / 2f;
            public float EndZ => CenterZ + Length / 2f;

            /// <summary>第 i 個座位中心的 z。</summary>
            public float SeatZ(int i) => StartZ + SeatWidth * (i + 0.5f);

            /// <summary>
            /// 擋板的中心 z。7 人長椅兩端都靠門，各有一片；兩端的優先席只有靠車廂中央（靠門）那一端有，
            /// 另一端是車廂的端牆。
            /// </summary>
            public IEnumerable<float> PartitionZs()
            {
                bool longBench = Seats >= LongSeatCount;
                if (longBench || CenterZ > 0f) yield return StartZ - PartitionThickness / 2f;
                if (longBench || CenterZ < 0f) yield return EndZ + PartitionThickness / 2f;
            }
        }

        // ---- 玩家可以走的範圍 ----

        /// <summary>z 是否在某道門前的門區（可以走到門邊）。</summary>
        public static bool InDoorZone(float z)
        {
            return DoorZoneAt(z, out _);
        }

        static bool DoorZoneAt(float z, out float doorCenter)
        {
            float half = DoorWidth / 2f - DoorZoneInset;
            foreach (float d in DoorCenters)
            {
                if (Mathf.Abs(z - d) <= half)
                {
                    doorCenter = d;
                    return true;
                }
            }
            doorCenter = 0f;
            return false;
        }

        /// <summary>這個 z 上玩家可以走到的 |x|。</summary>
        public static float WalkableHalfWidthAt(float z)
        {
            return InDoorZone(z) ? DoorZoneHalfWidth : AisleHalfWidth;
        }

        /// <summary>把一個位置夾到玩家可以走的範圍內（y 設成 0）。</summary>
        public static Vector3 ClampToWalkable(Vector3 position)
        {
            position.y = 0f;
            position.z = Mathf.Clamp(position.z, -HalfLength + EndMargin, HalfLength - EndMargin);
            float limit = WalkableHalfWidthAt(position.z);
            position.x = Mathf.Clamp(position.x, -limit, limit);
            return position;
        }

        /// <summary>
        /// 從 from 走向 to 時能走到哪裡。門區比走道寬：在門邊沿著車壁往座位那一側走時，
        /// 停在門區的邊緣，而不是瞬間被推回走道中間。
        /// </summary>
        public static Vector3 ClampToWalkable(Vector3 from, Vector3 to)
        {
            to.y = 0f;
            to.z = Mathf.Clamp(to.z, -HalfLength + EndMargin, HalfLength - EndMargin);
            if (!InDoorZone(to.z) && Mathf.Abs(to.x) > AisleHalfWidth
                && DoorZoneAt(from.z, out float door) && Mathf.Abs(from.x) > AisleHalfWidth)
            {
                float half = DoorWidth / 2f - DoorZoneInset;
                to.z = Mathf.Clamp(to.z, door - half, door + half);
            }
            float limit = WalkableHalfWidthAt(to.z);
            to.x = Mathf.Clamp(to.x, -limit, limit);
            return to;
        }

        /// <summary>這個位置是否在玩家可以走的範圍內。</summary>
        public static bool IsWalkable(Vector3 position, float tolerance = 1e-4f)
        {
            Vector3 clamped = ClampToWalkable(position);
            return Mathf.Abs(clamped.x - position.x) <= tolerance && Mathf.Abs(clamped.z - position.z) <= tolerance;
        }
    }
}
