using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using S = Homebound.Runtime.Locations.ParkSpec;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 公園（地點 park）的規格：只測 <see cref="ParkSpec"/> 的數字——合約的名稱、座位的尺寸（座面高、座墊深、膝蓋的規則）、
    /// 約會的長椅和 heroine_bench 的距離、可走範圍（和家具、水池、「離開」保持距離，走道夠寬，走得到每個座位）、
    /// 查到的尺寸（長椅、園路、公園燈、護欄、販賣機、飲水台）。實際建出來之後的檢查在 PlayMode 的 ParkPlayTests。
    /// </summary>
    public class ParkSpecTests
    {
        // ---- 合約 ----

        [Test]
        public void Contract_NamesAreExactlyAsAgreed()
        {
            Assert.AreEqual("park", S.LocationId);
            Assert.AreEqual("公園", S.DisplayName);
            Assert.AreEqual("date_seat_heroine", S.HeroineDateSeatName);
            Assert.AreEqual("date_seat_player", S.PlayerDateSeatName);
            Assert.AreEqual("heroine_bench", S.HeroineBenchSpawnId);
            CollectionAssert.AreEqual(new[] { "vending_button_1", "vending_button_2", "vending_button_3" }, S.VendingButtonNames);
            CollectionAssert.AreEqual(new[] { "罐裝咖啡", "綠茶", "熱可可" }, S.VendingButtonLabels);
            Assert.AreEqual("vending_slot", S.VendingSlotName);
            Assert.AreEqual(1, S.Seats.Count(s => s.Name == S.HeroineDateSeatName));
            Assert.AreEqual(1, S.Seats.Count(s => s.Name == S.PlayerDateSeatName));
            Assert.IsTrue(S.Seats.Where(s => !s.IsDate).All(s => s.Name == "座位"), "其他座位的物件名稱是「座位」");
        }

        // ---- 座位 ----

        [Test]
        public void Seats_AreTrainBenchHeight_WithAParkBenchDepth_AndKneesClearTheFrontEdge()
        {
            Assert.AreEqual(TrainCarSpec.SeatSurfaceHeight, S.SeatSurfaceHeight, 0f, "座面高要等於電車長椅（她的坐姿照這個調的）");
            Assert.That(S.SeatDepth, Is.InRange(0.40f, 0.46f), "座墊深 0.40–0.46（公園長椅）");
            Assert.AreEqual(S.SeatDepth / 2f - 0.13f, S.HipsBackOffset, 1e-5f, "hipsBackOffset = 座墊深 ÷ 2 − 0.13");
            Assert.LessOrEqual(S.HipsBackOffset, 0.332f - S.SeatDepth / 2f + 1e-5f, "hipsBackOffset ≤ 0.332 − 座墊深 ÷ 2");
            // 膝蓋在前緣前面至少 3 公分：髖關節往前 0.362 公尺（大腿長）要超過座墊前緣 3 公分
            Assert.GreaterOrEqual(-S.HipsBackOffset + S.ThighLength, S.SeatDepth / 2f + S.KneeClearance - 1e-5f);
            Assert.AreEqual(0.362f, S.ThighLength, 1e-5f);
            Assert.Greater(S.FrontLegSetback, 0f, "前腳、橫桿比座墊前緣往後縮");

            Assert.That(S.Seats.Length, Is.InRange(8, 12), "總共 8–12 個座位");
            Assert.AreEqual(4, S.Benches.Length, "約會的長椅＋另外 3 張");
            Assert.AreEqual(1, S.Benches.Count(b => b.IsDate));
            Assert.IsTrue(S.Benches[0].IsDate, "第一張是約會的長椅");
            foreach (S.Bench bench in S.Benches)
            {
                Assert.That(bench.Seats, Is.InRange(2, 3), $"{bench.Name} 每張 2–3 格");
                Assert.AreEqual(0f, Mathf.Repeat(bench.Yaw, 90f), 1e-4f, $"{bench.Name} 的面向是 90 度的倍數");
            }
            foreach (S.Seat seat in S.Seats)
            {
                Assert.AreEqual(1f, seat.Facing.magnitude, 1e-4f);
                Assert.AreEqual(0f, seat.Facing.y, 1e-6f);
                Assert.AreEqual(S.SeatSurfaceHeight - S.SeatThickness / 2f, seat.CushionCenter.y, 1e-5f, "座墊方塊的頂面就是座面");
            }
        }

        [Test]
        public void Benches_FollowTheSourcedSizes()
        {
            S.Bench three = S.Benches.First(b => b.Seats == 3);
            S.Bench two = S.Benches.First(b => b.Seats == 2);
            Assert.AreEqual(1.80f, three.Length, 0.03f, "3 人座 W1800");
            Assert.AreEqual(1.22f, two.Length, 0.03f, "2 人座 W1220");
            float depth = S.SeatDepth / 2f + S.BenchBackReach;
            Assert.That(depth, Is.InRange(0.50f, 0.58f), "長椅整體深 D520–570");
            Assert.That(S.BackrestTop, Is.InRange(0.74f, 0.87f), "椅背頂端（總高 H840–870 扣掉框）");
            Assert.That(S.ArmrestTop - S.SeatSurfaceHeight, Is.InRange(0.15f, 0.25f), "扶手在座面上 15–25 公分");
            Assert.That(S.SeatPitch, Is.InRange(0.55f, 0.65f), "每人寬（約會的兩格中心相距 0.55–0.65）");
            Assert.That(S.BackrestTilt, Is.InRange(5f, 20f));
        }

        // ---- 約會的長椅、heroine_bench ----

        [Test]
        public void DateSeats_AreAdjacentOnOneBench_FacingThePond_WithRoomInFrontUpToTheRailing()
        {
            S.Seat her = S.HeroineDateSeat, player = S.PlayerDateSeat;
            Assert.AreEqual(her.BenchName, player.BenchName, "同一張長椅");
            Assert.Greater(Vector3.Dot(her.Facing, player.Facing), 0.999f, "面向同一邊");
            float gap = Vector3.Distance(her.SitPosition, player.SitPosition);
            Assert.That(gap, Is.InRange(0.55f, 0.65f), $"兩格中心相距 {gap:F3} m");
            Assert.AreEqual(2, S.DateBench.Seats, "約會的長椅是 2 人座：同一張長椅上不會坐陌生人");

            // 面向水池：正前方幾公尺內就是水，坐著的眼睛高度看得到
            Vector3 middle = (her.SitPosition + player.SitPosition) / 2f;
            Vector3 toPond = S.PondCenter - middle;
            toPond.y = 0f;
            Assert.Greater(Vector3.Dot(her.Facing, toPond.normalized), 0.9f, "面向水池");
            bool water = false;
            for (float d = 0.5f; d <= 5f && !water; d += 0.1f) water = S.InPond(middle + her.Facing * d);
            Assert.IsTrue(water, "長椅正前方 5 公尺內就是水");

            // 長椅前緣到護欄：至少 0.9 公尺的可走地面
            RectWalkableArea area = S.CreateWalkable();
            foreach (S.Seat seat in new[] { her, player })
            {
                float front = Vector3.Dot(seat.SitPosition, seat.Facing) + S.SeatDepth / 2f;
                Assert.Greater(S.RailingZ - S.RailingPostRadius - front, 0.9f + S.FurnitureClearance + S.WallMargin, "長椅前緣到護欄");
                float walk = 0f;
                for (float d = S.SeatDepth / 2f; d < 4f; d += 0.01f)
                    if (area.Contains(seat.SitPosition + seat.Facing * d)) walk += 0.01f;
                Assert.GreaterOrEqual(walk, 0.9f, $"{seat.Name} 前面到護欄之間可以走的地面只有 {walk:F2} m");
            }
            Debug.Log($"公園：約會的長椅前緣到護欄 {S.RailingZ - (Vector3.Dot(her.SitPosition, her.Facing) + S.SeatDepth / 2f):F2} m");
        }

        [Test]
        public void HeroineBench_IsWithinOneMeterOfBothDateSeats_ButDoesNotBlockThePlayer()
        {
            Vector3 spot = S.HeroineBenchSpot;
            S.Seat her = S.HeroineDateSeat, player = S.PlayerDateSeat;
            float toHer = Vector3.Distance(spot, her.SitPosition);
            float toPlayer = Vector3.Distance(spot, player.SitPosition);
            Assert.LessOrEqual(toHer, 0.95f, $"date_seat_heroine 離 heroine_bench {toHer:F3} m（合約 1.0 m 以內，留 5 公分）");
            Assert.LessOrEqual(toPlayer, 0.95f, $"date_seat_player 離 heroine_bench {toPlayer:F3} m（合約 1.0 m 以內，留 5 公分）");
            Assert.Less(Mathf.Max(toHer, toPlayer), PassengerCrowd.HeroineClearance);

            // 她站在 heroine_bench 時（走路範圍半徑 0.6 m），玩家的座位、站起來的位置都在範圍外：SeatSpot.CanSit、CanLeave 才會通過
            float keepOut = CharacterPresence.DefaultKeepOutRadius;
            Assert.Greater(toPlayer, keepOut + 0.1f, "她站著時，玩家的座位在她的走路範圍外");
            float standToHer = Vector3.Distance(spot, player.StandPosition);
            Assert.GreaterOrEqual(standToHer, 0.75f, $"玩家站起來的位置離 heroine_bench {standToHer:F3} m");

            // 她坐著時（臀部到膝蓋往外 0.35 m），玩家的座位、站起來的位置也不在裡面
            Vector3 hips = her.HipsPoint, knees = hips + her.Facing * 0.45f;
            Assert.Greater(DistanceToSegment(player.SitPosition, hips, knees), KeepOutZone.SeatedWalkRadius + 0.1f);
            Assert.Greater(DistanceToSegment(player.StandPosition, hips, knees), KeepOutZone.SeatedWalkRadius + 0.1f);
            Assert.Greater(DistanceToSegment(spot, hips, knees), KeepOutZone.SeatedWalkRadius + 0.05f, "她坐下之後，heroine_bench 空出來");

            // 面向長椅（正對她自己那一格）、站在長椅前面的園路上、不會站進長椅裡（她的身體半徑約 0.25 m）
            Vector3 facing = Quaternion.Euler(0f, S.HeroineBenchYaw, 0f) * Vector3.forward;
            Vector3 toSeat = her.SitPosition - spot;
            toSeat.y = 0f;
            Assert.Greater(Vector3.Dot(facing, toSeat.normalized), 0.99f, "heroine_bench 正對她的座位");
            Vector3 toBench = S.DateBench.Center - spot;
            toBench.y = 0f;
            Assert.Greater(Vector3.Dot(facing, toBench.normalized), 0.85f, "heroine_bench 面向約會的長椅");
            Assert.GreaterOrEqual(DistanceToRect(spot, S.DateBench.Footprint), 0.25f + 0.1f, "她不會站進長椅裡");
            Assert.IsTrue(S.CreateWalkable().Contains(spot), "heroine_bench 在可走範圍內");
            Assert.IsTrue(S.Promenade.Contains(new Vector2(spot.x, spot.z)), "heroine_bench 在池邊的園路上");

            // 玩家從主園路（東邊）走過來，不用經過她：玩家的座位在她的東邊、比她靠近主園路
            Assert.Greater(player.SitPosition.x, her.SitPosition.x);
            Assert.Greater(player.StandPosition.x - spot.x, 0.6f);
        }

        [Test]
        public void OnlyTheTwoDateSeats_AreInsideTheHeroineClearance()
        {
            List<S.Seat> reserved = S.Seats.Where(s => Vector3.Distance(s.SitPosition, S.HeroineBenchSpot) < PassengerCrowd.HeroineClearance).ToList();
            CollectionAssert.AreEquivalent(new[] { S.HeroineDateSeatName, S.PlayerDateSeatName }, reserved.Select(s => s.Name),
                "背景人物不會坐的只有約會那兩格，其他座位都可以坐人");
        }

        // ---- 可走範圍 ----

        [Test]
        public void Walkable_StaysOnThePaths_ClearOfFurnitureLampsThePondAndTheExit()
        {
            RectWalkableArea area = S.CreateWalkable();
            var exit = new Bounds(S.ExitCenter, S.ExitSize);
            var paths = S.Paths.ToList();
            int inside = 0;
            for (float x = S.ParkXMin; x <= S.ParkXMax + 1e-4f; x += 0.1f)
            {
                for (float z = -1f; z <= S.ParkZMax + 1e-4f; z += 0.1f)
                {
                    var p = new Vector3(x, 0f, z);
                    if (!area.Contains(p)) continue;
                    inside++;
                    Assert.IsTrue(paths.Any(r => r.Contains(new Vector2(x, z))), $"{p} 不在園路、廣場的鋪面上（草地、植栽走不到）");
                    Assert.IsFalse(S.InPond(p, 0.5f), $"{p} 在水池裡或離池邊不到 0.5 m");
                    Assert.GreaterOrEqual(z - exit.max.z, 0.12f - 1e-3f, $"{p} 會讓鏡頭進到「離開」的按壓目標裡");
                    var railA = new Vector3(S.RailingFromX, 0f, S.RailingZ);
                    var railB = new Vector3(S.RailingToX, 0f, S.RailingZ);
                    Assert.GreaterOrEqual(DistanceToSegment(p, railA, railB), S.WallMargin - 2e-3f, $"{p} 離護欄太近");
                    foreach (S.Bench b in S.Benches)
                        Assert.GreaterOrEqual(DistanceToRect(p, b.Footprint), S.FurnitureClearance - 2e-3f, $"{p} 離 {b.Name} 太近");
                    foreach (Rect r in new[] { S.VendingFootprint, S.RecycleFootprint, S.FountainFootprint, S.BoardFootprint })
                        Assert.GreaterOrEqual(DistanceToRect(p, r), S.FurnitureClearance - 2e-3f, $"{p} 離 {r} 太近");
                    foreach (S.Lamp lamp in S.Lamps)
                        Assert.GreaterOrEqual(Vector3.Distance(p, lamp.Position), S.LampPoleRadius + S.WallMargin - 2e-3f, $"{p} 離 {lamp.Name} 太近");
                    foreach (Vector3 b in S.Bollards)
                        Assert.GreaterOrEqual(Vector3.Distance(p, b), S.BollardRadius + S.WallMargin - 2e-3f, $"{p} 離車止め太近");
                    foreach (var tree in ParkPlanting.Trees)
                        Assert.GreaterOrEqual(Vector3.Distance(p, tree.at), 0.5f, $"{p} 離樹幹太近");
                }
            }
            Assert.Greater(inside, 8000, "取樣點（每 10 公分一點）要有夠多在可走範圍內");
        }

        [Test]
        public void Walkways_AreAtLeast90cmWide_AndThePathsFollowTheGuidelines()
        {
            foreach (Rect r in S.WalkRects)
                Assert.GreaterOrEqual(Mathf.Min(r.width, r.height), 0.9f, $"可走的長方形 {r} 太窄");
            Assert.GreaterOrEqual(S.MainPath.width, 1.8f, "主園路的有效幅 180 cm 以上");
            Assert.GreaterOrEqual(S.Promenade.height, 1.8f, "池邊園路");
            Assert.GreaterOrEqual(S.WestPath.width, 1.8f, "西側園路");
            Assert.GreaterOrEqual(S.EastPath.width, 1.8f, "東側園路");
            Assert.GreaterOrEqual(S.NorthPath.height, 1.8f, "對岸園路");
            // 每張長椅前面：從長椅前緣往前，可以走的地面至少 0.9 公尺
            RectWalkableArea area = S.CreateWalkable();
            foreach (S.Seat seat in S.Seats)
            {
                float walk = 0f;
                for (float d = S.SeatDepth / 2f; d < S.SeatDepth / 2f + 2.5f; d += 0.01f)
                    if (area.Contains(seat.SitPosition + seat.Facing * d)) walk += 0.01f;
                Assert.GreaterOrEqual(walk, 0.9f, $"{seat.BenchName} {seat.SitPosition:F2} 前面可以走的地面只有 {walk:F2} m");
            }
        }

        [Test]
        public void EverySeat_StandsUpIntoTheWalkableArea_AndCanWalkBackToStart()
        {
            RectWalkableArea area = S.CreateWalkable();
            HashSet<(int, int)> reachable = Flood(area, S.StartSpot);
            foreach (S.Seat seat in S.Seats)
            {
                Vector3 stand = seat.StandPosition;
                Assert.IsTrue(area.Contains(stand), $"{seat.Name} {seat.SitPosition} 站起來的位置 {stand} 不在可走範圍內");
                Assert.IsTrue(Reaches(area, reachable, stand), $"{seat.Name} {seat.SitPosition} 站起來的位置 {stand} 和 start 不連通");
                Assert.IsFalse(area.Contains(seat.SitPosition), $"{seat.Name}：座位本身在長椅上，不在可走範圍裡");
            }
            for (int i = 0; i < S.Seats.Length; i++)
                for (int j = i + 1; j < S.Seats.Length; j++)
                    Assert.Greater(Vector3.Distance(S.Seats[i].StandPosition, S.Seats[j].StandPosition), 0.3f, "兩個人站起來的位置幾乎重疊");
            Assert.IsTrue(Reaches(area, reachable, S.HeroineBenchSpot), "從 start 走得到 heroine_bench");
            foreach (Rect r in S.WalkRects)
                Assert.IsTrue(Reaches(area, reachable, new Vector3(r.center.x, 0f, r.center.y)) || !area.Contains(new Vector3(r.center.x, 0f, r.center.y)),
                    $"可走的長方形 {r} 和 start 不連通");
        }

        [Test]
        public void SeatedNeighbours_DoNotBlockStandingUp()
        {
            foreach (S.Seat seat in S.Seats)
            {
                foreach (S.Seat other in S.Seats)
                {
                    if (other.Center == seat.Center) continue;
                    Vector3 hips = other.HipsPoint, knees = hips + other.Facing * 0.45f;
                    Assert.Greater(DistanceToSegment(seat.StandPosition, hips, knees), KeepOutZone.SeatedWalkRadius,
                        $"{seat.Name} {seat.Center} 站起來的位置在 {other.Name} {other.Center} 坐著的人的範圍內");
                }
            }
        }

        [Test]
        public void PathFromStartToTheHeroineBench_IsWalkable()
        {
            Vector3[] path = S.PathToHeroineBench;
            Assert.AreEqual(S.StartSpot, path[0]);
            Assert.AreEqual(S.HeroineBenchSpot, path[path.Length - 1]);
            Vector3 end = Walk(S.CreateWalkable(), path);
            Assert.Less(Vector3.Distance(end, S.HeroineBenchSpot), 0.02f);
        }

        // ---- 入口、「離開」 ----

        [Test]
        public void ExitBehindStart_IsTheEntrance_AndNothingStandsInIt()
        {
            Vector3 exit = S.ExitCenter;
            Assert.AreEqual(0f, exit.z, 1e-4f, "start 正後方 1.0 m 就是入口（地界）");
            Assert.AreEqual(0f, exit.x, 1e-4f);
            Assert.AreEqual(S.ExitHeight, exit.y, 1e-4f);
            Assert.AreEqual(1.0f, S.StartSpot.z, 1e-4f, "start 在入口內側 1.0 m");
            Assert.AreEqual(0f, S.StartYaw, 1e-4f, "start 面向園內（+Z）");
            Assert.IsTrue(S.CreateWalkable().Contains(S.StartSpot));
            // 「離開」整個在入口的開口裡（兩側的門柱之間），門柱、車止め都不在它裡面（往外多留 0.1 m）
            float halfWidth = S.ExitSize.x / 2f + 0.1f;
            Assert.LessOrEqual(halfWidth, S.EntranceHalfWidth, "「離開」比入口的開口窄");
            var box = Rect.MinMaxRect(exit.x - halfWidth, exit.z - S.ExitSize.z / 2f - 0.1f, exit.x + halfWidth, exit.z + S.ExitSize.z / 2f + 0.1f);
            foreach (Vector3 b in S.Bollards) Assert.Greater(DistanceToRect(b, box), S.BollardRadius, "車止め在「離開」的範圍裡");
            foreach (int side in new[] { -1, 1 }) Assert.IsFalse(box.Overlaps(S.PillarRect(side)), "門柱在「離開」的範圍裡");
            foreach (S.Bench b in S.Benches) Assert.IsFalse(box.Overlaps(b.Footprint));
        }

        /// <summary>
        /// 「離開」的位置從 start 和從 date_seat_player 站起來的位置看過去（往中心、左右 0.45 m 各一條），中間沒有比視線高的實心東西：
        /// 燈柱、樹幹、販賣機、回收箱、飲水台、告示牌、門柱、車止め、長椅、站著的背景人物（身體半徑 0.2 再留 0.3）。
        /// </summary>
        [Test]
        public void ExitSightLines_FromStartAndFromTheDateSeat_AreClear()
        {
            var blockers = new List<(string name, Rect area, float top)>();
            foreach (S.Lamp l in S.Lamps) blockers.Add((l.Name, Square(l.Position, S.LampPoleRadius + 0.02f), S.LampHeight));
            foreach (var tree in ParkPlanting.Trees) blockers.Add(("樹幹", Square(tree.at, 0.35f), tree.height));
            blockers.Add(("松樹", Square(ParkPlanting.Pine, 0.3f), 5f));
            blockers.Add(("自動販賣機", S.VendingFootprint, S.VendingHeight));
            blockers.Add(("回收箱", S.RecycleFootprint, S.RecycleHeight));
            blockers.Add(("飲水台", S.FountainFootprint, S.FountainHeight));
            blockers.Add(("告示牌", S.BoardFootprint, S.BoardBottom + S.BoardHeight + 0.1f));
            foreach (int side in new[] { -1, 1 }) blockers.Add(("門柱", S.PillarRect(side), S.PillarHeight));
            foreach (Vector3 b in S.Bollards) blockers.Add(("車止め", Square(b, S.BollardRadius), S.BollardHeight));
            foreach (S.Bench b in S.Benches) blockers.Add((b.Name, b.Footprint, S.BackrestTop));
            foreach (var spot in S.PassengerSpots) blockers.Add((spot.what, Square(spot.position, 0.2f + 0.3f), 1.8f));

            Vector3 exit = S.ExitCenter;
            foreach (Vector3 from in new[] { S.StartSpot, S.PlayerDateSeat.StandPosition })
            {
                Vector3 eye = from + Vector3.up * LocationAuditEyeHeight;
                foreach (float offset in new[] { 0f, -0.45f, 0.45f })
                {
                    Vector3 target = exit + Vector3.right * offset;
                    for (int i = 0; i <= 400; i++)
                    {
                        Vector3 p = Vector3.Lerp(eye, target, i / 400f);
                        if (p.z < exit.z + S.ExitSize.z / 2f) break; // 已經到「離開」的方塊了
                        foreach ((string name, Rect area, float top) in blockers)
                            Assert.IsFalse(area.Contains(new Vector2(p.x, p.z)) && p.y < top, $"從 {from} 看「離開」（偏 {offset} m）的視線在 {p:F2} 被 {name} 擋住");
                    }
                }
            }
        }

        const float LocationAuditEyeHeight = 1.5f;

        // ---- 背景人物 ----

        [Test]
        public void PassengerSpots_AreAwayFromHer_TheStartAndTheDateView_AndDoNotBlockTheWay()
        {
            Assert.That(S.PassengerSpots.Length, Is.InRange(2, 4), "站著的人 2–4 個");
            RectWalkableArea area = S.CreateWalkable();
            S.Bench date = S.DateBench;
            Rect front = Rect.MinMaxRect(date.Footprint.xMin - 0.3f, date.Footprint.yMax, date.Footprint.xMax + 0.3f, S.RailingZ + 0.5f);
            foreach ((Vector3 position, float yaw, string what) in S.PassengerSpots)
            {
                Assert.GreaterOrEqual(Vector3.Distance(position, S.HeroineBenchSpot), PassengerCrowd.HeroineClearance, $"{what} 在她身邊留空的範圍內");
                Assert.GreaterOrEqual(Vector3.Distance(position, S.StartSpot), PassengerCrowd.PlayerStartClearance, $"{what} 在玩家起點留空的範圍內");
                Assert.IsFalse(front.Contains(new Vector2(position.x, position.z)), $"{what} 擋在約會的長椅和水池之間");
                Assert.IsTrue(area.Contains(position), $"{what} 站在走得到的地方（園路上）");
                area.BlockCircle(position, PassengerPresence.DefaultStandingRadius);
            }
            area.BlockCircle(S.HeroineBenchSpot, CharacterPresence.DefaultKeepOutRadius);
            HashSet<(int, int)> reachable = Flood(area, S.StartSpot);
            foreach (S.Seat seat in S.Seats)
            {
                if (seat.Name == S.HeroineDateSeatName) continue; // 她自己的座位站起來就是她現在站的地方
                Assert.IsTrue(Reaches(area, reachable, seat.StandPosition), $"人站在那幾個位置、她站在 heroine_bench 時，走不到 {seat.BenchName} {seat.SitPosition}");
            }
            for (int k = 0; k < S.VendingButtonNames.Length; k++)
            {
                float x = ParkVending.ButtonLocalX(k);
                Vector3 inFront = S.VendingFrame.MultiplyPoint3x4(new Vector3(x, 0f, S.VendingDepth / 2f + S.FurnitureClearance + 0.35f));
                Assert.IsTrue(Reaches(area, reachable, inFront), "人站在販賣機旁時，走不到按鈕的前面");
            }
        }

        // ---- 查到的尺寸 ----

        [Test]
        public void Park_SizeAndPaths_FollowTheSources()
        {
            Assert.LessOrEqual(S.ParkArea, S.StandardParkArea, "不比街區公園的標準 0.25 ha 大");
            Assert.GreaterOrEqual(S.ParkArea, 1000f);
            foreach (Rect r in S.Paths)
            {
                if (r == S.EntranceApron) continue; // 入口的門檻（深 1 公尺），寬度另外檢查
                Assert.GreaterOrEqual(Mathf.Min(r.width, r.height), 1.2f, $"{r}：園路的有效幅最少 120 cm");
            }
            Assert.GreaterOrEqual(2f * S.EntranceHalfWidth, 0.9f, "出入口的有效幅 90 cm 以上");
            Assert.GreaterOrEqual(2f * (S.Bollards[1].x - S.BollardRadius), 0.9f, "車止め之間的有效幅 90 cm 以上");
        }

        [Test]
        public void Lamps_AreTallEnough_CloseEnough_TwoCastShadows_AndOneIsByTheDateBench()
        {
            Assert.That(S.LampHeight, Is.InRange(4f, 10f), "公園的 pole 燈 4–10 m");
            Assert.AreEqual(2, S.Lamps.Count(l => l.Shadows), "會投影子的公園燈只有兩盞");
            Assert.LessOrEqual(S.Lamps.Count(l => l.Shadows), S.MaxShadowedLights);
            S.Lamp bench = S.Lamps.Single(l => l.Name == S.BenchLampName);
            Assert.IsTrue(bench.Shadows, "約會的長椅旁那一盞投影子");
            Assert.LessOrEqual(DistanceToRect(bench.Position, S.DateBench.Footprint), 0.6f, "約會的長椅旁邊有一盞公園燈");
            Assert.Greater(S.LampColor.r, S.LampColor.b, "暖白色");
            // 池邊園路上的燈、對岸的燈：相鄰兩盞不超過取付高度的 4 倍
            foreach (IEnumerable<S.Lamp> row in new[] { S.Lamps.Where(l => l.Position.z > 16f && l.Position.z < 20f), S.Lamps.Where(l => l.Position.z > 30f) })
            {
                float[] xs = row.Select(l => l.Position.x).OrderBy(x => x).ToArray();
                Assert.GreaterOrEqual(xs.Length, 2);
                for (int i = 0; i + 1 < xs.Length; i++)
                    Assert.LessOrEqual(xs[i + 1] - xs[i], S.LampSpacingFactor * S.LampHeight, "公園燈的間隔");
            }
            Assert.IsTrue(S.Lamps.Any(l => l.Position.z > S.PondCenter.z + S.PondHalfDepth), "對岸有燈（坐在約會的長椅上看得到）");
        }

        [Test]
        public void Pond_IsSmall_InsideItsZone_WithTheSourcedRailing()
        {
            Vector3[] outline = S.PondOutline;
            float area = 0f;
            for (int i = 0; i < outline.Length; i++)
            {
                Vector3 a = outline[i], b = outline[(i + 1) % outline.Length];
                area += a.x * b.z - b.x * a.z;
            }
            area /= 2f;
            Assert.Greater(area, 0f, "輪廓從上面看是逆時針");
            Assert.That(area, Is.InRange(60f, 200f), $"小小的池子（{area:F0} m²）");
            Rect zone = S.PondZone;
            foreach (Vector3 p in outline)
            {
                Assert.Greater(p.x - zone.xMin, S.CopingWidth + 0.5f);
                Assert.Greater(zone.xMax - p.x, S.CopingWidth + 0.5f);
                Assert.GreaterOrEqual(p.z - zone.yMin, S.CopingWidth - 1e-3f, "池緣石不伸進池邊的園路");
                Assert.Greater(zone.yMax - p.z, S.CopingWidth + 0.5f);
            }
            // 從中心看是星形（角度一路增加）：水面從中心拉三角形不會重疊
            float previous = -1f;
            int wraps = 0;
            foreach (Vector3 p in outline)
            {
                float angle = Mathf.Repeat(Mathf.Atan2(p.z - S.PondCenter.z, p.x - S.PondCenter.x), Mathf.PI * 2f);
                if (angle < previous) wraps++;
                previous = angle;
            }
            Assert.LessOrEqual(wraps, 1, "輪廓繞中心一圈");
            Assert.Less(-S.WaterLevel, 0.30f, "水面的高低差不到 30 cm（不需要 1.1 m 的轉落防止柵）");
            Assert.That(S.RailingHeight, Is.InRange(0.70f, 0.80f), "防止橫越的柵高 70–80 cm");
            Assert.Less(S.RailingHeight, 1.15f - 0.2f, "比坐著的眼睛低很多，坐著看得到水池");
        }

        [Test]
        public void VendingMachine_FountainAndBoard_FollowTheSources()
        {
            Assert.AreEqual(1.83f, S.VendingHeight, 1e-4f, "販賣機高 1830 mm");
            Assert.That(S.VendingWidth, Is.InRange(1.027f, 1.335f), "寬 1027–1335 mm");
            Assert.That(S.VendingDepth, Is.InRange(0.66f, 0.868f), "深 660–868 mm");
            Assert.That(S.VendingButtonHeight, Is.InRange(0.9f, 1.2f), "按鈕在站著好按的高度");
            Assert.Less(S.VendingSlotHeight, 0.5f, "取物口在下面");
            Assert.That(S.FountainHeight, Is.InRange(0.70f, 0.80f), "飲み口 70–80 cm");
            Assert.GreaterOrEqual(S.FountainBasinBottom, 0.65f, "水盤下面留 65 cm 給輪椅的膝蓋");
            Assert.Less(S.FountainBasinBottom, S.FountainHeight);
            // 每個按鈕的正前方有走得到的地方
            RectWalkableArea area = S.CreateWalkable();
            HashSet<(int, int)> reachable = Flood(area, S.StartSpot);
            for (int k = 0; k < S.VendingButtonNames.Length; k++)
            {
                Vector3 inFront = S.VendingFrame.MultiplyPoint3x4(new Vector3(ParkVending.ButtonLocalX(k), 0f, S.VendingDepth / 2f + S.FurnitureClearance + 0.35f));
                Assert.IsTrue(Reaches(area, reachable, inFront), $"{S.VendingButtonNames[k]} 前面走不到");
            }
            // 家具互不重疊
            var footprints = new List<(string, Rect)> { ("販賣機", S.VendingFootprint), ("回收箱", S.RecycleFootprint), ("飲水台", S.FountainFootprint), ("告示牌", S.BoardFootprint) };
            foreach (S.Bench b in S.Benches) footprints.Add((b.Name, b.Footprint));
            for (int i = 0; i < footprints.Count; i++)
                for (int j = i + 1; j < footprints.Count; j++)
                    Assert.IsFalse(footprints[i].Item2.Overlaps(footprints[j].Item2), $"{footprints[i].Item1} 和 {footprints[j].Item1} 重疊");
            foreach (S.Bench b in S.Benches)
                Assert.IsTrue(S.Paths.Any(r => r.Contains(b.Footprint.min) && r.Contains(b.Footprint.max)), $"{b.Name} 放在鋪面上");
        }

        // ---- 小工具 ----

        static Rect Square(Vector3 center, float half) => Rect.MinMaxRect(center.x - half, center.z - half, center.x + half, center.z + half);

        static float DistanceToRect(Vector3 p, Rect r)
        {
            float dx = Mathf.Max(Mathf.Max(r.xMin - p.x, 0f), p.x - r.xMax);
            float dz = Mathf.Max(Mathf.Max(r.yMin - p.z, 0f), p.z - r.yMax);
            return Mathf.Sqrt(dx * dx + dz * dz);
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

        /// <summary>從 start 開始，在每 5 公分一格的格點上往四個方向擴散，回傳走得到的格點。</summary>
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

        /// <summary>target 旁邊（一格以內）有沒有走得到的格點，而且從那個格點直線走得到 target。</summary>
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

        /// <summary>沿著路線一小步一小步走（每步 5 公分，和玩家移動一樣經過 Clamp），每個轉角都要走到。</summary>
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
