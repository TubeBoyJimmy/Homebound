using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using S = Homebound.Runtime.Locations.AquariumSpec;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 水族館（地點 aquarium）的規格：只測 <see cref="AquariumSpec"/> 的數字——介面的名稱、尺寸在交辦和查到的範圍內、
    /// 座位的高度和深度（她的坐姿）、約會長椅和 heroine_bench 的距離、家具互不重疊、可走範圍和家具保持距離、走道寬、
    /// 站著的人不擋路也不擋在約會長椅和大水槽之間、魚和水母游動的範圍不會超出水槽。
    /// 實際建出來之後的檢查在 PlayMode 的 AquariumPlayTests。
    /// </summary>
    public class AquariumSpecTests
    {
        // ---- 介面（合約） ----

        [Test]
        public void Contract_NamesAndIds_AreExactlyAsAgreed()
        {
            Assert.AreEqual("aquarium", S.LocationId);
            Assert.AreEqual("水族館", S.DisplayName);
            Assert.AreEqual("date_seat_heroine", S.HeroineDateSeatName);
            Assert.AreEqual("date_seat_player", S.PlayerDateSeatName);
            Assert.AreEqual("heroine_bench", S.HeroineBenchSpawnId);
            Assert.AreEqual(LocationRoot.DefaultSpawnId, "start");
            var expected = new[]
            {
                ("sardines", "沙丁魚群"), ("ray", "魟魚"), ("shark", "鯊魚"), ("turtle", "海龜"), ("jellyfish", "水母"),
            };
            CollectionAssert.AreEqual(expected, S.Species, "五種魚的 SpeciesId／DisplayName 照合約的表");
            Assert.AreEqual(S.SardinesId, "sardines");
            Assert.AreEqual(S.RayId, "ray");
            Assert.AreEqual(S.SharkId, "shark");
            Assert.AreEqual(S.TurtleId, "turtle");
            Assert.AreEqual(S.JellyfishId, "jellyfish");
        }

        // ---- 房間、大水槽 ----

        [Test]
        public void Tank_WindowIsAboutEightByThreeAndAHalf_AndTheHallIsTallerThanIt()
        {
            Assert.That(S.WindowWidth, Is.InRange(7.5f, 8.5f), "壓克力面寬 8 m 左右（交辦）");
            Assert.That(S.WindowHeight, Is.InRange(3.0f, 4.0f), "壓克力面高 3–4 m（交辦）");
            Assert.Less(S.WindowTop, S.CeilingHeight - 0.5f, "窗的上緣離天花板還有一段（梁和設備）");
            Assert.GreaterOrEqual(S.CeilingHeight, 2.1f, "天花板不低於法定下限 2.1 m");
            Assert.LessOrEqual(S.WindowWidth, S.Width - 2f * 1.5f, "窗的兩側各留 1.5 m 以上的牆（水母水槽、解說牌）");
            Assert.Greater(S.TankWidth, S.WindowWidth, "水槽比窗寬，斜著看時看不到側壁的邊");
            Assert.Less(S.TankFloorY, S.WindowBottom, "沙地比窗的下緣低（窗的下緣看得到一條沙）");
            Assert.Greater(S.WaterSurfaceY, S.WindowTop, "水面比窗的上緣高");
            Assert.That(S.TankVolume, Is.InRange(150f, 600f), $"水量 {S.TankVolume:F0} t（中型水族館的大水槽）");
            Bounds water = S.TankWater;
            Assert.AreEqual(S.Depth + S.AcrylicThickness, water.min.z, 1e-4f, "水從壓克力的後面開始");
            Assert.That(S.AcrylicThickness, Is.InRange(0.07f, 0.60f), "壓克力的厚度在查到的範圍（70 mm–60 cm）裡");
        }

        [Test]
        public void Entrance_IsWideEnough_AndStartIsOneMeterInsideFacingTheHall()
        {
            Assert.GreaterOrEqual(S.EntranceWidth, 1.8f, "出入口比輪椅可以錯身的 1.8 m 寬");
            Assert.GreaterOrEqual(S.EntranceWidth, S.ExitSize.x, "「離開」的按壓目標整個在開口裡（寬）");
            Assert.GreaterOrEqual(S.EntranceHeight, S.ExitHeight + S.ExitSize.y / 2f, "「離開」的按壓目標整個在開口裡（高）");
            Assert.AreEqual(1.0f, S.StartSpot.z, 1e-4f, "start 在入口內側 1.0 m");
            Assert.AreEqual(S.EntranceCenterX, S.StartSpot.x, 1e-4f, "start 正對著出入口");
            Assert.AreEqual(0f, S.StartYaw, 1e-4f, "start 面向廳內（+Z，背對入口）");
            Vector3 exit = S.ExitCenter;
            Assert.AreEqual(0f, exit.z, 1e-4f, "start 正後方 1.0 m 就是出入口那面牆");
            Assert.AreEqual(S.EntranceCenterX, exit.x, 1e-4f);
            Assert.AreEqual(S.ExitHeight, exit.y, 1e-4f);
            Assert.IsTrue(S.CreateWalkable().Contains(S.StartSpot));
            var box = new S.Footprint("離開", exit.x - S.ExitSize.x / 2f, exit.x + S.ExitSize.x / 2f, 0f, S.ExitSize.z / 2f, 2.4f);
            foreach (S.Footprint f in S.Furniture) Assert.IsFalse(box.Overlaps(f), $"{f.Name} 伸進「離開」的按壓目標");
            foreach (Vector3 c in S.JellyColumns) Assert.Greater(box.DistanceTo(c), S.JellyColumnBaseRadius, "圓柱水槽伸進「離開」的按壓目標");
        }

        // ---- 座位 ----

        [Test]
        public void Seats_AreEightToTwelve_AllAtTheTrainBenchHeight_AndHerKneesClearTheFrontEdge()
        {
            Assert.That(S.Seats.Length, Is.InRange(8, 12), "8–12 個座位（含約會那兩個）");
            Assert.AreEqual(TrainCarSpec.SeatSurfaceHeight, S.SeatHeight, 1e-6f, "座面高 = 電車長椅的座面高（她的坐姿照這個調的）");
            Assert.AreEqual(0.46f, S.SeatHeight, 1e-6f);
            Assert.That(S.CushionDepth, Is.InRange(0.40f, 0.46f), "座墊深 0.40–0.46");
            Assert.That(S.CellWidth, Is.InRange(0.55f, 0.65f), "相鄰兩格中心相距 0.55–0.65");
            // 有靠背：hipsBackOffset = 深 ÷ 2 − 0.13；而且 ≤ 0.332 − 深 ÷ 2（膝蓋在座墊前緣前面至少 3 公分）
            Assert.AreEqual(S.CushionDepth / 2f - 0.13f, S.HipsBackOffset, 1e-5f, "有靠背的 hipsBackOffset");
            Assert.LessOrEqual(S.HipsBackOffset, 0.332f - S.CushionDepth / 2f + 1e-5f, "hipsBackOffset ≤ 0.332 − 座墊深 ÷ 2");
            Assert.GreaterOrEqual(S.KneeAheadOfFrontEdge, 0.03f - 1e-5f, $"膝蓋在座墊前緣前面 {S.KneeAheadOfFrontEdge * 100f:F1} 公分");
            Assert.Less(S.BackrestTop, 1.15f - 0.2f, "靠背比坐著的眼睛低很多，後排看得到水槽");
            foreach (S.Seat seat in S.Seats)
            {
                Assert.AreEqual(S.SeatHeight, seat.CushionCenter.y + S.CushionThickness / 2f, 1e-5f, $"{seat.Name} {seat.Center} 的座面高");
                Assert.Greater(Vector3.Dot(seat.Facing, Vector3.forward), 0.999f, $"{seat.Name} 面向大水槽（+Z）");
                // 和 PlayMode 的檢查同一個式子
                float knee = Vector3.Dot(seat.HipsPoint - seat.CushionCenter, seat.Facing) + S.ThighLength;
                Assert.GreaterOrEqual(knee, S.CushionDepth / 2f + 0.03f - 1e-5f, $"{seat.Name}：膝蓋要在座墊前緣前面至少 3 公分");
            }
            // 座墊前緣的下面沒有比它更突出的東西：底座的前板、踢腳都往後縮，側板和前緣切齊
            Assert.Greater(S.FrontPanelSetback, 0f);
            Assert.Greater(S.ToeKickRecess, S.FrontPanelSetback);
        }

        [Test]
        public void DateSeats_AreNeighboursOnTheFrontCenterBench_FacingTheTankFromThreeToFiveMeters()
        {
            Assert.AreEqual(1, S.Seats.Count(s => s.Name == S.HeroineDateSeatName), "date_seat_heroine 只有一個");
            Assert.AreEqual(1, S.Seats.Count(s => s.Name == S.PlayerDateSeatName), "date_seat_player 只有一個");
            S.Seat her = S.HeroineDateSeat;
            S.Seat player = S.PlayerDateSeat;
            Assert.AreEqual(her.BenchIndex, player.BenchIndex, "同一張長椅");
            Assert.IsTrue(S.Benches[her.BenchIndex].IsDate);
            float spacing = Vector3.Distance(her.SitPosition, player.SitPosition);
            Assert.That(spacing, Is.InRange(0.55f, 0.65f), $"兩格中心相距 {spacing:F3} m");
            Assert.Greater(Vector3.Dot(her.Facing, player.Facing), 0.999f, "面向同一邊");
            Assert.Greater(Vector3.Dot(her.Facing, Vector3.forward), 0.999f, "面向大水槽");
            Assert.Less(Mathf.Abs(Vector3.Dot(player.SitPosition - her.SitPosition, her.Facing)), 1e-4f, "並肩（不是一前一後）");
            float toAcrylic = S.AcrylicFaceZ - her.SitPosition.z;
            Assert.That(toAcrylic, Is.InRange(3.0f, 5.0f), $"離壓克力面 {toAcrylic:F2} m（交辦 3–5 m）");
            Assert.That(S.DateBench.CenterX, Is.EqualTo(0f).Within(1e-4f), "約會長椅在大水槽的正前方");
            // 坐下來整個視野幾乎都是水槽：從座位看窗的左右兩邊、上下兩邊的角度
            float halfWidthAngle = Mathf.Atan2(S.HalfWindowWidth, toAcrylic) * Mathf.Rad2Deg;
            Assert.Greater(halfWidthAngle, 40f, $"窗的寬佔左右各 {halfWidthAngle:F0} 度");
        }

        [Test]
        public void HeroineBench_IsWithinOneMeterOfBothDateSeats_AndDoesNotBlockThePlayersSeat()
        {
            Vector3 spot = S.HeroineBenchSpot;
            S.Seat her = S.HeroineDateSeat;
            S.Seat player = S.PlayerDateSeat;
            float toHer = Vector3.Distance(spot, her.SitPosition);
            float toPlayer = Vector3.Distance(spot, player.SitPosition);
            Assert.LessOrEqual(toHer, 0.95f, $"date_seat_heroine 離 heroine_bench {toHer:F3} m（合約 1.0 m 以內，留 5 公分）");
            Assert.LessOrEqual(toPlayer, 0.95f, $"date_seat_player 離 heroine_bench {toPlayer:F3} m（合約 1.0 m 以內，留 5 公分）");
            Assert.Less(Mathf.Max(toHer, toPlayer), PassengerCrowd.HeroineClearance, "兩個約會座位都在乘客系統留空的範圍內");
            float keepOut = CharacterPresence.DefaultKeepOutRadius;
            Assert.Greater(toPlayer, keepOut + 0.1f, "她站在這裡時，玩家的座位在她的走路範圍外");
            Assert.Greater(Vector3.Distance(spot, player.StandPosition), keepOut + 0.15f, "玩家站起來的位置也在她的範圍外");
            Assert.IsTrue(S.CreateWalkable().Contains(spot), "heroine_bench 在可走範圍內");
            Vector3 facing = Quaternion.Euler(0f, S.HeroineBenchYaw, 0f) * Vector3.forward;
            Vector3 toBench = new Vector3(S.DateBench.CenterX, 0f, S.FrontRowZ) - spot;
            Assert.Greater(Vector3.Dot(facing, toBench.normalized), 0.95f, "heroine_bench 面向長椅（也就是面向大水槽）");
            Assert.GreaterOrEqual(S.DateBench.Footprint.DistanceTo(spot), 0.25f + 0.05f, "她（身體半徑約 0.25 m）不會站進長椅裡");
            List<S.Seat> reserved = S.Seats.Where(s => Vector3.Distance(s.SitPosition, spot) < PassengerCrowd.HeroineClearance).ToList();
            CollectionAssert.AreEquivalent(new[] { S.HeroineDateSeatName, S.PlayerDateSeatName }, reserved.Select(s => s.Name),
                "乘客系統留空的只有約會那兩格，其他座位都可以坐人");
        }

        // ---- 家具、走道、可走範圍 ----

        [Test]
        public void Furniture_IsInsideTheHall_AndDoesNotOverlap()
        {
            S.Footprint[] furniture = S.Furniture;
            Assert.AreEqual(S.Benches.Length, furniture.Length);
            Assert.AreEqual(furniture.Length, furniture.Select(f => f.Name).Distinct().Count(), "每件家具的名字都不一樣（碰撞體用這個名字）");
            foreach (S.Footprint f in furniture)
            {
                Assert.GreaterOrEqual(f.XMin, -S.HalfWidth, f.Name);
                Assert.LessOrEqual(f.XMax, S.HalfWidth, f.Name);
                Assert.GreaterOrEqual(f.ZMin, 0f, f.Name);
                Assert.LessOrEqual(f.ZMax, S.Depth, f.Name);
                Assert.Greater(f.Height, 0.2f, $"{f.Name} 高過 0.2 m（共通檢查才會把它當成實心的東西）");
            }
            for (int i = 0; i < furniture.Length; i++)
                for (int j = i + 1; j < furniture.Length; j++)
                    Assert.IsFalse(furniture[i].Overlaps(furniture[j]), $"{furniture[i].Name} 和 {furniture[j].Name} 重疊");
            foreach (Vector3 c in S.JellyColumns)
            {
                foreach (S.Footprint f in furniture)
                    Assert.Greater(f.DistanceTo(c), S.JellyColumnBaseRadius + 0.9f, $"圓柱水槽和 {f.Name} 之間要留走道");
                Assert.LessOrEqual(Mathf.Abs(c.x) + S.JellyColumnBaseRadius, S.HalfWidth, "圓柱水槽在廳裡");
            }
            foreach (S.Seat seat in S.Seats)
                Assert.IsTrue(S.Benches[seat.BenchIndex].Footprint.Area.Contains(new Vector2(seat.Center.x, seat.Center.z)), $"{seat.Name} 在自己的長椅上");
        }

        [Test]
        public void Aisles_AreAtLeastNinetyCentimetersWide()
        {
            Assert.GreaterOrEqual(S.CenterAisleWidth, 1.2f, $"中間的走道 {S.CenterAisleWidth:F2} m（入口到約會長椅；廊下的義務基準 120 cm）");
            Assert.GreaterOrEqual(S.DateBenchGapWidth, 0.9f, $"約會長椅和兩側長椅之間 {S.DateBenchGapWidth:F2} m");
            Assert.GreaterOrEqual(S.RowAisleWidth, 0.9f, $"前後兩排之間 {S.RowAisleWidth:F2} m");
            Assert.GreaterOrEqual(S.SideAisleWidth, 0.9f, $"長椅兩端到側牆 {S.SideAisleWidth:F2} m");
            Assert.GreaterOrEqual(S.ViewingAreaDepth, 3.0f, $"前排長椅到壓克力的觀覽區 {S.ViewingAreaDepth:F2} m");
            // 圓柱水槽和最近的長椅、牆之間
            foreach (Vector3 c in S.JellyColumns)
                Assert.GreaterOrEqual(Mathf.Abs(c.x) - S.JellyColumnBaseRadius - Mathf.Max(-S.Benches[1].XMin, S.Benches[2].XMax), 0.9f, "圓柱水槽和前排長椅的兩端之間");
        }

        [Test]
        public void Walkable_IsFlat_AndKeepsItsDistanceFromFurnitureWallsAcrylicTanksAndTheExit()
        {
            RectWalkableArea area = S.CreateWalkable();
            Bounds exit = new Bounds(S.ExitCenter, S.ExitSize);
            int inside = 0;
            for (float x = -S.HalfWidth; x <= S.HalfWidth + 1e-4f; x += 0.05f)
            {
                for (float z = -1f; z <= S.Depth + 1f; z += 0.05f)
                {
                    var p = new Vector3(x, 0f, z);
                    if (!area.Contains(p)) continue;
                    inside++;
                    foreach (S.Footprint f in S.Furniture)
                        Assert.GreaterOrEqual(f.DistanceTo(p), S.FurnitureClearance - 2e-3f, $"可走範圍的 {p} 離 {f.Name} 太近");
                    foreach (Vector3 c in S.JellyColumns)
                        Assert.GreaterOrEqual(Vector3.Distance(p, c), S.JellyColumnBaseRadius + S.FurnitureClearance - 2e-3f, $"可走範圍的 {p} 離圓柱水槽太近");
                    Assert.GreaterOrEqual(S.HalfWidth - Mathf.Abs(x), S.WallMargin - 1e-3f, $"{p} 離側牆太近");
                    Assert.GreaterOrEqual(S.AcrylicFaceZ - z, S.AcrylicMargin - 1e-3f, $"{p} 離壓克力太近（也不能進水槽）");
                    Assert.GreaterOrEqual(z, S.EntranceWallMargin - 1e-3f, $"{p} 離出入口那面牆太近（或走出廳外）");
                    Assert.GreaterOrEqual(z - exit.max.z, 0.12f, $"{p} 會讓鏡頭進到「離開」的按壓目標裡");
                }
            }
            Assert.Greater(inside, 30000, "取樣點（每 5 公分一點）要有夠多在可走範圍內");
            // 地面是平的：可走範圍只是水平面上的形狀，地板一律 y = 0（沒有階梯式的看台）
            Assert.AreEqual(0f, area.Clamp(new Vector3(0f, 0.5f, 3f)).y, 1e-6f);
        }

        [Test]
        public void EverySeat_StandsUpIntoTheWalkableArea_AndCanWalkBackToStart()
        {
            RectWalkableArea area = S.CreateWalkable();
            HashSet<(int, int)> reachable = Flood(area, S.StartSpot);
            foreach (S.Seat seat in S.Seats)
            {
                Vector3 stand = seat.StandPosition;
                Assert.IsTrue(area.Contains(stand), $"{seat.Name} {seat.Center} 站起來的位置 {stand} 不在可走範圍內");
                Assert.IsTrue(Reaches(area, reachable, stand), $"{seat.Name} {seat.Center} 站起來的位置 {stand} 和 start 不連通");
                Assert.IsFalse(area.Contains(seat.SitPosition), $"{seat.Name}：座位本身在長椅上，不在可走範圍裡");
                foreach (S.Footprint f in S.Furniture)
                    Assert.GreaterOrEqual(f.DistanceTo(stand), S.FurnitureClearance - 1e-3f, $"{seat.Name} 站起來的位置離 {f.Name} 太近");
            }
            for (int i = 0; i < S.Seats.Length; i++)
                for (int j = i + 1; j < S.Seats.Length; j++)
                    Assert.Greater(Vector3.Distance(S.Seats[i].StandPosition, S.Seats[j].StandPosition), 0.3f, "兩個人同時站起來，站的位置不會是同一個點");
        }

        [Test]
        public void SeatedNeighbours_DoNotBlockStandingUp()
        {
            foreach (S.Seat seat in S.Seats)
            {
                foreach (S.Seat other in S.Seats)
                {
                    if (other.Center == seat.Center) continue;
                    Vector3 hips = other.Center - other.Facing * S.HipsBackOffset;
                    Vector3 knees = hips + other.Facing * 0.45f;
                    Assert.Greater(DistanceToSegment(seat.StandPosition, hips, knees), KeepOutZone.SeatedWalkRadius,
                        $"{seat.Name} {seat.Center} 站起來的位置在 {other.Name} {other.Center} 坐著的人的範圍內");
                    Assert.Greater(DistanceToSegment(seat.SitPosition, hips, knees), KeepOutZone.SeatedWalkRadius - 0.1f,
                        $"{seat.Name} {seat.Center} 坐下的位置貼著 {other.Name} 坐著的人");
                }
            }
        }

        // ---- 站著的人、她：不擋路、不擋在約會長椅和大水槽之間 ----

        /// <summary>約會長椅和大水槽之間的範圍（長椅前緣到壓克力、左右是長椅兩端到窗的兩邊）：一個梯形。</summary>
        static bool BetweenDateBenchAndTank(Vector3 p, float margin)
        {
            S.Bench bench = S.DateBench;
            if (p.z < bench.FrontZ - margin || p.z > S.AcrylicFaceZ + margin) return false;
            float t = Mathf.InverseLerp(bench.FrontZ, S.AcrylicFaceZ, p.z);
            float half = Mathf.Lerp(bench.Length / 2f, S.HalfWindowWidth, t);
            return Mathf.Abs(p.x - bench.CenterX) < half + margin;
        }

        [Test]
        public void StandingSpots_AreFourToSix_OutOfTheWay_AndNotBetweenTheDateBenchAndTheTank()
        {
            Assert.That(S.StandingSpots.Length, Is.InRange(4, 6), "站著的 PassengerSpot 4–6 個");
            RectWalkableArea plain = S.CreateWalkable();
            foreach ((Vector3 p, float yaw) in S.StandingSpots)
            {
                Assert.IsTrue(plain.Contains(p), $"站著的位置 {p} 在可走範圍內（地板上）");
                Assert.IsFalse(BetweenDateBenchAndTank(p, PassengerPresence.DefaultStandingRadius), $"站著的位置 {p} 擋在約會長椅和大水槽之間");
                Assert.GreaterOrEqual(Vector3.Distance(p, S.HeroineBenchSpot), PassengerCrowd.HeroineClearance, "不在她身邊留空的範圍內");
                Assert.GreaterOrEqual(Vector3.Distance(p, S.StartSpot), PassengerCrowd.PlayerStartClearance, "不在玩家起點留空的範圍內");
                // 從玩家的座位坐著往前看：視線（往大水槽）離站著的人至少一個身體的寬
                Vector3 eye = S.PlayerDateSeat.SitPosition;
                Assert.Greater(DistanceToSegment(p, eye, new Vector3(eye.x, 0f, S.AcrylicFaceZ)), PassengerPresence.DefaultStandingRadius + 0.3f);
                // 從玩家的座位站起來的位置看「離開」：不在視線上
                Assert.Greater(DistanceToSegment(p, S.PlayerDateSeat.StandPosition, new Vector3(S.ExitCenter.x, 0f, S.ExitCenter.z)), PassengerPresence.DefaultStandingRadius + 0.3f,
                    $"站著的位置 {p} 擋住從約會長椅看出入口的視線");
                Assert.Greater(DistanceToSegment(p, S.StartSpot, new Vector3(S.ExitCenter.x, 0f, S.ExitCenter.z)), PassengerPresence.DefaultStandingRadius + 0.3f);
                Vector3 facing = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                Assert.AreEqual(0f, facing.y, 1e-6f);
            }
            Assert.IsFalse(BetweenDateBenchAndTank(S.HeroineBenchSpot, 0f), "heroine_bench 在長椅後面，不在長椅和水槽之間");
        }

        [Test]
        public void WithPeopleStandingAndTheHeroineAtTheBench_EverySeatAndTheExitAreStillReachable()
        {
            RectWalkableArea area = S.CreateWalkable();
            foreach ((Vector3 p, float _) in S.StandingSpots) area.BlockCircle(p, PassengerPresence.DefaultStandingRadius);
            area.BlockCircle(S.HeroineBenchSpot, CharacterPresence.DefaultKeepOutRadius);
            Assert.IsTrue(area.Contains(S.StartSpot));
            HashSet<(int, int)> reachable = Flood(area, S.StartSpot);
            foreach (S.Seat seat in S.Seats)
            {
                // 她自己的座位：她坐下之前站在 heroine_bench，不用從這裡走過去
                if (seat.Name == S.HeroineDateSeatName) continue;
                Assert.IsTrue(Reaches(area, reachable, seat.StandPosition),
                    $"有人站著、她站在 heroine_bench 時，走不到 {seat.Name} {seat.Center} 站起來的位置 {seat.StandPosition}");
            }
            Assert.IsTrue(Reaches(area, reachable, new Vector3(S.EntranceCenterX, 0f, S.EntranceWallMargin + 0.05f)), "走得回出入口");
            Vector3 end = Walk(area, S.PathToPlayerSeat);
            Assert.Less(Vector3.Distance(end, S.PlayerDateSeat.StandPosition), 0.02f, "照路線走得到玩家的座位前面");
        }

        [Test]
        public void PathFromStartToTheHeroineBench_IsWalkable()
        {
            Assert.AreEqual(S.StartSpot, S.PathToHeroineBench[0]);
            Assert.AreEqual(S.HeroineBenchSpot, S.PathToHeroineBench[S.PathToHeroineBench.Length - 1]);
            Vector3 end = Walk(S.CreateWalkable(), S.PathToHeroineBench);
            Assert.Less(Vector3.Distance(end, S.HeroineBenchSpot), 0.02f);
        }

        // ---- 燈 ----

        [Test]
        public void Lights_TankIsBlue_FillIsWarmAndWeaker_AndBothAreWhereTheyShouldBe()
        {
            Assert.Greater(S.TankLightColor.b, S.TankLightColor.r + 0.3f, "水槽的光是藍的");
            Assert.Greater(S.DateFillColor.r, S.DateFillColor.b, "補光偏暖");
            Assert.Greater(S.DateFillColor.b, 0.6f, "補光是暖白（不是橘色）");
            Assert.Less(S.DateFillIntensity, S.TankLightIntensity, "補光比水槽的光弱");
            Assert.Greater(S.TankLightPosition.z, S.AcrylicFaceZ, "水槽的光在壓克力後面（水裡）");
            Assert.That(S.TankLightPosition.y, Is.InRange(S.WindowBottom, S.WindowTop), "從窗口照出來");
            Assert.IsTrue(S.InteriorBounds.Contains(S.DateFillPosition), "補光的燈在廳裡");
            // 補光照到坐著的臉：在範圍內、在光錐裡
            foreach (S.Seat seat in new[] { S.HeroineDateSeat, S.PlayerDateSeat })
            {
                Vector3 face = seat.HipsPoint + Vector3.up * 0.65f;
                Vector3 toFace = face - S.DateFillPosition;
                Assert.Less(toFace.magnitude, S.DateFillRange * 0.8f, $"{seat.Name} 的臉在補光的範圍內");
                Vector3 axis = (S.DateFillTarget - S.DateFillPosition).normalized;
                Assert.Less(Vector3.Angle(axis, toFace), S.DateFillAngle * 0.4f, $"{seat.Name} 的臉在補光的光錐中間");
                Assert.Greater(Vector3.Dot(toFace.normalized, Vector3.back), 0.25f, "補光從臉的前上方照（人面向水槽）");
            }
        }

        /// <summary>
        /// 第二版的光（2026-12-09）：臉上的燈（水槽的反光）從水槽那一側照兩張臉、不會藍到像生病、照不到後排；
        /// 會動的光很慢、幅度小；光點不貼在約會座位上的眼前；空氣裡的藍不會蓋過近的人。數字都在 AquariumLighting 最上面。
        /// </summary>
        [Test]
        public void DreamyLights_FaceLightComesFromTheTank_IsNotTooBlue_AndEverythingThatMovesIsSlow()
        {
            Color face = AquariumLighting.FaceLightColor;
            Assert.GreaterOrEqual(face.r / face.b, 0.75f, "臉上的燈：紅 ÷ 藍 ≥ 0.75（膚色不能藍到像生病）");
            Assert.Greater(face.b, face.r, "臉上的燈是水槽映過來的光：偏青白，不是暖色");
            Assert.That(AquariumLighting.FaceLightIntensity, Is.InRange(0.5f, S.TankLightIntensity), "臉上的燈比水槽的藍光弱");
            Vector3 light = AquariumLighting.FaceLightPosition;
            Vector3 axis = (AquariumLighting.FaceLightTarget - light).normalized;
            foreach (S.Seat seat in new[] { S.HeroineDateSeat, S.PlayerDateSeat })
            {
                var faceCenter = new Vector3(seat.Center.x, S.SeatHeight + 0.70f, seat.Center.z);
                Vector3 toFace = faceCenter - light;
                Assert.Greater(light.z, faceCenter.z + 1f, "從水槽那一側照");
                Assert.Less(light.z, S.AcrylicFaceZ, "燈在廳裡（壓克力的這一側）");
                Assert.Less(toFace.magnitude, AquariumLighting.FaceLightRange * 0.8f, $"{seat.Name} 的臉在範圍內");
                Assert.Less(Vector3.Angle(axis, toFace), AquariumLighting.FaceLightAngle * 0.25f, $"{seat.Name} 的臉在光錐的內圈");
            }
            foreach (S.Seat seat in S.Seats.Where(s => s.BenchIndex >= 3))
                Assert.Greater(Vector3.Distance(light, seat.Center + Vector3.up * 1.1f), AquariumLighting.FaceLightRange, "後排在臉上的燈的範圍外（這盞燈不投影子）");

            // 會動的光：週期很長、幅度小
            Assert.GreaterOrEqual(AquariumLighting.JellyBreathPeriod, 8f);
            Assert.LessOrEqual(AquariumLighting.JellyBreathAmplitude, 0.2f);
            Assert.That(AquariumLighting.CausticCookieFloor, Is.InRange(0.3f, 0.8f), "cookie 留一個底：水槽的光不會整片忽明忽暗");
            Assert.LessOrEqual(AquariumLighting.BloomIntensity, 1.5f, "泛光比其他地點強一點，但不是一片白");

            // 光點不貼在約會座位上的眼前（含飄動的範圍）
            foreach (S.Seat seat in new[] { S.HeroineDateSeat, S.PlayerDateSeat })
                Assert.IsFalse(AquariumDreamLights.HallMoteAllowed(seat.SitPosition + Vector3.up * 1.15f), "光點不會放在約會座位上的眼睛旁邊");
            Assert.GreaterOrEqual(AquariumDreamLights.MoteClearanceFromSeatedEyes, 0.5f);

            // 空氣裡的藍：坐在旁邊的人（0.6 m）幾乎不受影響，從座位到水槽的壓克力（3.9 m）不到兩成
            Assert.Less(0.6f / AquariumLighting.HazeEnd, 0.03f);
            Assert.Less((S.AcrylicFaceZ - S.FrontRowZ) / AquariumLighting.HazeEnd, 0.2f);
        }

        // ---- 魚 ----

        [Test]
        public void School_StaysInsideTheTankWater_ForTwentyMinutes()
        {
            Bounds water = S.TankWater;
            for (float t = 0f; t <= 1200f; t += 0.5f)
            {
                Bounds school = S.SchoolExtentAt(t);
                Assert.IsTrue(water.Contains(school.min) && water.Contains(school.max), $"t = {t}：魚群的範圍 {school} 超出水槽 {water}");
            }
        }

        [Test]
        public void Animals_StayInsideTheTankWater_AndDoNotRunIntoEachOther()
        {
            Assert.AreEqual(2, S.Animals.Count(a => a.Id == S.SharkId), "鯊魚 1–3 隻");
            Assert.That(S.Animals.Count(a => a.Id == S.RayId), Is.InRange(1, 3), "魟魚 1–3 隻");
            Assert.That(S.Animals.Count(a => a.Id == S.TurtleId), Is.InRange(1, 3), "海龜 1–3 隻");
            Bounds water = S.TankWater;
            water.Expand(-0.05f);
            float closest = float.MaxValue;
            for (float t = 0f; t <= 1200f; t += 0.25f)
            {
                var bodies = new List<List<(Vector3 p, float r)>>();
                foreach (S.Animal a in S.Animals)
                {
                    Vector3 c = a.Loop.PositionAt(t);
                    Quaternion r = a.Loop.RotationAt(t);
                    // 身體的外框（含鰭、尾巴，保守的長方體）整個在水裡
                    var half = new Vector3(a.HalfWidth, a.HalfHeight, a.HalfLength);
                    foreach (Vector3 corner in Corners(c, r, half))
                        Assert.IsTrue(water.Contains(corner), $"t = {t}：{a.Name} 的身體 {corner} 超出水槽");
                    bodies.Add(BodyPoints(a, c, r));
                }
                // 兩隻之間：身體中軸上的點（加上胸鰭、前鰭）不重疊
                for (int i = 0; i < bodies.Count; i++)
                {
                    for (int j = i + 1; j < bodies.Count; j++)
                    {
                        foreach ((Vector3 pa, float ra) in bodies[i])
                        {
                            foreach ((Vector3 pb, float rb) in bodies[j])
                            {
                                float gap = Vector3.Distance(pa, pb) - ra - rb;
                                closest = Mathf.Min(closest, gap);
                                Assert.Greater(gap, 0f, $"t = {t}：{S.Animals[i].Name} 和 {S.Animals[j].Name} 撞在一起");
                            }
                        }
                    }
                }
            }
            Debug.Log($"水族館：20 分鐘裡兩隻大動物身體之間最近 {closest:F2} m");
        }

        /// <summary>大動物的身體（點和半徑）：中軸上的幾個點（鯊魚 0.15、魟魚 0.10、海龜 0.25），加上胸鰭（魟魚是體盤的兩側）、前鰭。</summary>
        static List<(Vector3 p, float r)> BodyPoints(S.Animal a, Vector3 c, Quaternion r)
        {
            var list = new List<(Vector3, float)>();
            Vector3 forward = r * Vector3.forward, right = r * Vector3.right, up = r * Vector3.up;
            if (a.Id == S.RayId)
            {
                foreach (float s in new[] { 0.35f, 0.15f, -0.1f, -0.35f, -0.7f, -1.0f, -1.3f })
                    list.Add((c + forward * s, s < -0.4f ? 0.08f : 0.10f));
                foreach (float s in new[] { -0.4f, 0.4f }) list.Add((c + right * s, 0.12f));
                return list;
            }
            bool turtle = a.Id == S.TurtleId;
            float radius = turtle ? 0.25f : 0.15f;
            for (int k = 0; k < 5; k++) list.Add((c + forward * Mathf.Lerp(-a.HalfLength, a.HalfLength, k / 4f), radius));
            if (turtle)
                foreach (float s in new[] { -0.45f, 0.45f }) list.Add((c + right * s - up * 0.03f, 0.10f));
            else
                foreach (float s in new[] { -0.3f, 0.3f }) list.Add((c + right * s + forward * 0.1f - up * 0.1f, 0.05f));
            return list;
        }

        [Test]
        public void JellyTanks_KeepEveryJellyInsideTheWater_WhileTheyDriftUpAndDown()
        {
            Assert.AreEqual(4, S.JellyTanks.Length, "兩座圓柱、兩座牆面水槽");
            var random = new System.Random(7);
            foreach (S.JellyTank tank in S.JellyTanks)
            {
                for (int i = 0; i < 200; i++)
                {
                    float radius = Mathf.Lerp(S.JellyBellMinDiameter, S.JellyBellMaxDiameter, (float)random.NextDouble()) / 2f;
                    Vector3 p = AquariumFishMeshes.RandomJellyPosition(random, tank, radius);
                    // 傘的頂（0.62 R）、口腕的尖（往下 0.95 R）、整群上下漂、自己上下、左右擺
                    float up = radius * 0.62f + S.JellyDriftAmplitude + 0.06f;
                    float down = radius * 0.95f + S.JellyDriftAmplitude + 0.06f;
                    Assert.LessOrEqual(p.y + up, tank.Water.max.y + 1e-4f, $"{tank.Name}：水母的頂超出水面");
                    Assert.GreaterOrEqual(p.y - down, tank.Water.min.y - 1e-4f, $"{tank.Name}：水母的觸手碰到底");
                    float side = radius + 0.04f;
                    if (tank.IsColumn)
                        Assert.LessOrEqual(new Vector2(p.x - tank.Center.x, p.z - tank.Center.z).magnitude + side, S.JellyColumnRadius + 1e-4f, $"{tank.Name}：水母碰到圓柱");
                    else
                    {
                        Assert.LessOrEqual(Mathf.Abs(p.x - tank.Center.x) + side, tank.Water.extents.x + 1e-4f, $"{tank.Name}：水母碰到前後");
                        Assert.LessOrEqual(Mathf.Abs(p.z - tank.Center.z) + side, tank.Water.extents.z + 1e-4f, $"{tank.Name}：水母碰到兩端");
                    }
                }
                // 標記上下漂（和著色器同一個式子），一直在水裡
                for (float t = 0f; t < 60f; t += 0.5f)
                    Assert.IsTrue(tank.Water.Contains(tank.Center + Vector3.up * tank.Drift(t)), $"{tank.Name} 的標記在水裡");
            }
            // 牆面水槽嵌在牆裡、圓柱水槽在廳裡
            foreach (S.JellyTank tank in S.JellyTanks.Where(t => !t.IsColumn))
                Assert.GreaterOrEqual(Mathf.Abs(tank.Water.min.x) - 1e-4f, S.HalfWidth - 1e-4f, $"{tank.Name} 在牆裡（不凸出到廳裡）");
        }

        // ---- 小工具 ----

        static IEnumerable<Vector3> Corners(Vector3 c, Quaternion r, Vector3 half)
        {
            for (int i = 0; i < 8; i++)
            {
                var s = new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f);
                yield return c + r * Vector3.Scale(half, s);
            }
        }

        static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            p.y = a.y = b.y = 0f;
            Vector3 ab = b - a;
            float t = ab.sqrMagnitude < 1e-8f ? 0f : Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector3.Distance(p, a + ab * t);
        }

        const float GridStep = 0.05f;

        static (int, int) Cell(Vector3 p) => (Mathf.RoundToInt(p.x / GridStep), Mathf.RoundToInt(p.z / GridStep));
        static Vector3 Point((int x, int z) c) => new Vector3(c.x * GridStep, 0f, c.z * GridStep);

        static HashSet<(int, int)> Flood(IWalkableArea area, Vector3 start)
        {
            var visited = new HashSet<(int, int)>();
            var queue = new Queue<(int, int)>();
            (int, int) first = Cell(start);
            Assert.IsTrue(area.Contains(Point(first)), $"起點 {start} 附近的格點不在可走範圍內");
            visited.Add(first);
            queue.Enqueue(first);
            while (queue.Count > 0)
            {
                (int x, int z) = queue.Dequeue();
                foreach ((int dx, int dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    (int, int) next = (x + dx, z + dz);
                    if (visited.Contains(next) || !area.Contains(Point(next))) continue;
                    visited.Add(next);
                    queue.Enqueue(next);
                }
            }
            return visited;
        }

        static bool Reaches(IWalkableArea area, HashSet<(int, int)> reachable, Vector3 target)
        {
            if (!area.Contains(target)) return false;
            (int cx, int cz) = Cell(target);
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    (int, int) c = (cx + dx, cz + dz);
                    if (!reachable.Contains(c)) continue;
                    Vector3 from = Point(c);
                    bool clear = true;
                    for (int k = 0; k <= 4 && clear; k++) clear = area.Contains(Vector3.Lerp(from, target, k / 4f));
                    if (clear) return true;
                }
            }
            return false;
        }

        static Vector3 Walk(IWalkableArea area, IReadOnlyList<Vector3> waypoints)
        {
            Vector3 p = waypoints[0];
            Assert.IsTrue(area.Contains(p), $"起點 {p} 不在可走範圍內");
            for (int i = 1; i < waypoints.Count; i++)
            {
                Vector3 target = waypoints[i];
                for (int guard = 0; guard < 4000 && (target - p).sqrMagnitude > 1e-6f; guard++)
                {
                    Vector3 next = area.Clamp(p, Vector3.MoveTowards(p, target, 0.05f));
                    if ((next - p).sqrMagnitude < 1e-12f) break;
                    p = next;
                }
                Assert.Less(Vector3.Distance(p, target), 0.02f, $"走不到第 {i} 個點 {target}（停在 {p}）");
            }
            return p;
        }
    }
}
