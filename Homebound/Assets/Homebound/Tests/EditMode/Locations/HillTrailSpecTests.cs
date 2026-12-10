using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using S = Homebound.Runtime.Locations.HillTrailSpec;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 山上的步道（地點 hill_trail）的規格：只測 <see cref="HillTrailSpec"/> 的數字——合約的名稱（地點、活動點、座位、便當的位置）、
    /// 座位的尺寸（座面高、座墊深、膝蓋、桌下的淨空和腳的地方）、heroine_start 和 start 並肩、三個活動點的位置（兩個人的距離、在可走範圍裡、
    /// 背景人物不會坐活動的座位）、可走範圍（走道夠寬、走得到每個活動點、路程不超過 60 公尺、不進「離開」）、查到的尺寸
    /// （步道、野外卓、長椅、欄杆、あずまや）、太陽、遠景的電車。實際建出來之後的檢查在 PlayMode 的 HillTrailPlayTests。
    /// </summary>
    public class HillTrailSpecTests
    {
        // ---- 合約 ----

        [Test]
        public void Contract_NamesAreExactlyAsAgreed()
        {
            Assert.AreEqual("hill_trail", S.LocationId);
            Assert.AreEqual("山上的步道", S.DisplayName);
            Assert.AreEqual("heroine_start", S.HeroineStartSpawnId);
            Assert.AreEqual("trail", S.TrailActivityId);
            Assert.AreEqual("lookout", S.LookoutActivityId);
            Assert.AreEqual("pavilion", S.PavilionActivityId);
            Assert.AreEqual("爬步道", S.TrailActivityName);
            Assert.AreEqual("觀景台", S.LookoutActivityName);
            Assert.AreEqual("涼亭吃便當", S.PavilionActivityName);
            Assert.AreEqual("trail_rest_seat", S.TrailRestSeatName);
            Assert.AreEqual("pavilion_seat_heroine", S.PavilionHeroineSeatName);
            Assert.AreEqual("pavilion_seat_player", S.PavilionPlayerSeatName);
            Assert.AreEqual("bento_spot_heroine", S.BentoSpotHeroineName);
            Assert.AreEqual("bento_spot_player", S.BentoSpotPlayerName);
            Assert.IsTrue(new[] { S.HeroineTrailSpawnId, S.HeroinePavilionSpawnId, S.HeroineLookoutSpawnId }.All(id => id.StartsWith("heroine_")),
                "活動點上她站的位置也是 heroine_* 出生點");
            foreach (string name in new[] { S.TrailRestSeatName, S.PavilionHeroineSeatName, S.PavilionPlayerSeatName })
                Assert.AreEqual(1, S.Seats.Count(s => s.Name == name), name + " 剛好一個");
            Assert.IsTrue(S.Seats.Where(s => s.Name != S.TrailRestSeatName && s.Name != S.PavilionHeroineSeatName && s.Name != S.PavilionPlayerSeatName)
                .All(s => s.Name == "座位"), "其他座位的物件名稱是「座位」");
        }

        // ---- 座位 ----

        [Test]
        public void Seats_AreTrainBenchHeight_WithContractDepth_AndKneesClearTheFrontEdge()
        {
            Assert.AreEqual(TrainCarSpec.SeatSurfaceHeight, S.SeatSurfaceHeight, 0f, "座面高要等於電車長椅（她的坐姿照這個調的）");
            Assert.That(S.SeatDepth, Is.InRange(0.40f, 0.46f), "座墊深 0.40–0.46");
            Assert.AreEqual(S.SeatDepth / 2f - 0.13f, S.HipsBackOffset, 1e-5f, "hipsBackOffset = 座墊深 ÷ 2 − 0.13");
            Assert.LessOrEqual(S.HipsBackOffset, 0.332f - S.SeatDepth / 2f + 1e-5f, "hipsBackOffset ≤ 0.332 − 座墊深 ÷ 2");
            Assert.GreaterOrEqual(-S.HipsBackOffset + S.ThighLength, S.SeatDepth / 2f + S.KneeClearance - 1e-5f, "膝蓋在座墊前緣前面至少 3 公分");
            Assert.AreEqual(0.362f, S.ThighLength, 1e-6f);
            Assert.Greater(S.FrontLegSetback, 0f, "腳比座墊前緣往後縮");
            Assert.GreaterOrEqual(S.SeatThickness, 0.03f, "座板厚 3 公分以上（環境省的指針）");
            Assert.That(S.Seats.Length, Is.InRange(6, 12));
            foreach (S.Seat seat in S.Seats)
            {
                Assert.AreEqual(0f, Mathf.Repeat(seat.Yaw, 90f), 1e-4f, $"{seat.Name} {seat.Center} 的面向是 90 度的倍數");
                Assert.Greater(seat.Width, 0.5f, $"{seat.Name} {seat.Center} 的座墊寬");
            }
        }

        /// <summary>
        /// 野外卓前的每個座位（LOCATION.md 第 2 節）：桌板的下緣比座面高至少 0.20；座位前方（座墊前緣往前 0.50、左右各 0.20）的地面沒有桌腳；
        /// 膝蓋（臀部往前 0.362）伸得到桌子底下；往旁邊（沿著長椅、往端頭外面）站起來，不往前站進桌子。
        /// </summary>
        [Test]
        public void TableSeats_LeaveRoomForThighsAndFeet_AndStandUpToTheSide()
        {
            Assert.AreEqual(0.70f, S.TableHeight, 1e-5f, "野外卓的標準高 70 cm（環境省的指針）");
            Assert.GreaterOrEqual(S.TableUnderside - S.SeatSurfaceHeight, S.ThighClearance - 1e-5f, $"桌板下緣比座面高 {S.TableUnderside - S.SeatSurfaceHeight:F3} m");
            Assert.AreEqual(0.20f, S.ThighClearance, 1e-6f);
            Assert.AreEqual(0.50f, S.FeetZoneLength, 1e-6f);
            Assert.AreEqual(0.20f, S.FeetZoneHalfWidth, 1e-6f);
            int count = 0;
            foreach (S.Seat seat in S.Seats.Where(s => s.Kind == S.SeatKind.Table))
            {
                count++;
                S.Table table = S.FindTable(seat.TableName);
                string label = $"{seat.Name} {seat.Center}（{table.Name}）";
                Rect zone = FeetZone(seat);
                foreach (Vector3 leg in table.LegCenters)
                {
                    var legRect = Rect.MinMaxRect(leg.x - S.TableLegSize / 2f, leg.z - S.TableLegSize / 2f, leg.x + S.TableLegSize / 2f, leg.z + S.TableLegSize / 2f);
                    Assert.IsFalse(legRect.Overlaps(zone), $"{label}：桌腳 {leg} 在腳放的地方");
                }
                Vector3 knee = seat.HipsPoint + seat.Facing * S.ThighLength;
                Assert.IsTrue(table.TopRect.Contains(new Vector2(knee.x, knee.z)), $"{label}：膝蓋 {knee} 要在桌子底下");
                Assert.IsFalse(table.TopRect.Contains(new Vector2(seat.FrontEdge.x, seat.FrontEdge.z)), $"{label}：座墊前緣不能在桌子底下（長椅要拉得出來）");
                Vector3 side = seat.StandPosition - seat.SitPosition;
                Assert.LessOrEqual(Vector3.Dot(side, seat.Facing), 1e-4f, $"{label} 不往前站進桌子");
                Assert.GreaterOrEqual(Mathf.Abs(Vector3.Dot(side, seat.Right)), 0.7f, $"{label} 往旁邊站起來");
                Assert.IsFalse(S.Grow(table.SetRect, S.FurnitureClearance).Contains(new Vector2(seat.StandPosition.x, seat.StandPosition.z)),
                    $"{label} 站起來的位置在桌子和長椅外面");
            }
            Assert.AreEqual(6, count, "兩人桌 2 個＋四人桌 4 個");
        }

        static Rect FeetZone(S.Seat seat)
        {
            Vector3 a = seat.FrontEdge - seat.Right * S.FeetZoneHalfWidth;
            Vector3 b = seat.FrontEdge + seat.Right * S.FeetZoneHalfWidth + seat.Facing * S.FeetZoneLength;
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z));
        }

        // ---- 出生點、活動點 ----

        [Test]
        public void HeroineStart_IsBesideStart_FacingTheSameWay_BothWalkable()
        {
            var area = S.CreateWalkable();
            float apart = Vector3.Distance(S.StartSpot, S.HeroineStartSpot);
            Assert.That(apart, Is.InRange(0.7f, 0.9f), $"heroine_start 和 start 相距 {apart:F2} m（並肩 0.7–0.9）");
            Assert.AreEqual(S.StartYaw, S.HeroineStartYaw, 1e-4f, "面向同一邊");
            Assert.Less(Mathf.Abs(Vector3.Dot(S.HeroineStartSpot - S.StartSpot, Quaternion.Euler(0f, S.StartYaw, 0f) * Vector3.forward)), 0.05f, "並肩（不是一前一後）");
            Assert.IsTrue(area.Contains(S.StartSpot), "start 在可走範圍內");
            Assert.IsTrue(area.Contains(S.HeroineStartSpot), "heroine_start 在可走範圍內");
            Assert.AreEqual(1.0f, S.ExitBehindStart, 1e-5f);
            Assert.Greater(S.StartSpot.z - S.ExitBehindStart + S.ExitSize.z / 2f, -1e-4f);
            Assert.Less(S.ExitCenter.z + S.ExitSize.z / 2f + 0.12f, S.ExitClearZ, "鏡頭不會進到「離開」的按壓目標裡");
        }

        [Test]
        public void ActivitySpots_HaveTwoPeopleHalfToOneAndAHalfMetersApart_OnWalkableGround()
        {
            var area = S.CreateWalkable();
            (string id, Vector3 player, Vector3 heroine)[] spots =
            {
                (S.TrailActivityId, S.TrailPlayerStand, S.TrailHeroineStand),
                (S.LookoutActivityId, S.LookoutPlayerStand, S.LookoutHeroineStand),
                (S.PavilionActivityId, S.PavilionPlayerStand, S.PavilionHeroineStand),
            };
            foreach ((string id, Vector3 player, Vector3 heroine) in spots)
            {
                float apart = Vector3.Distance(player, heroine);
                Assert.That(apart, Is.InRange(0.6f, 1.2f), $"{id}：兩個人相距 {apart:F2} m");
                Assert.IsTrue(area.Contains(player), $"{id}：玩家的位置 {player} 在可走範圍內");
                Assert.IsTrue(area.Contains(heroine), $"{id}：她的位置 {heroine} 在可走範圍內");
            }
            // 觀景台：兩個人都在欄杆邊（離欄杆 1 公尺內）、她在左邊
            Assert.Less(S.DeckZMax - S.LookoutPlayerStand.z, 1.0f, "觀景台：玩家在欄杆邊");
            Assert.Less(S.LookoutHeroineStand.x, S.LookoutPlayerStand.x, "觀景台：她在玩家的左邊（太陽在玩家背後時她的臉是亮的）");
            // 爬步道：並肩、面向步道前方；木椅在她旁邊（1.2 公尺內）
            Assert.AreEqual(S.TrailPlayerStand.z, S.TrailHeroineStand.z, 1e-4f, "爬步道：並肩");
            Assert.Less(Vector3.Distance(S.FindSeat(S.TrailRestSeatName).SitPosition, S.TrailHeroineStand), 1.2f, "trail_rest_seat 在她旁邊");
            // 涼亭：她站的位置離兩個座位都在 1.2 公尺內（背景人物不坐這張桌子），離玩家站起來的位置超過她站著的範圍（0.6）
            S.Seat her = S.FindSeat(S.PavilionHeroineSeatName), playerSeat = S.FindSeat(S.PavilionPlayerSeatName);
            Assert.Less(Vector3.Distance(her.SitPosition, S.PavilionHeroineStand), PassengerCrowd.HeroineClearance - 0.05f);
            Assert.Less(Vector3.Distance(playerSeat.SitPosition, S.PavilionHeroineStand), PassengerCrowd.HeroineClearance - 0.05f);
            Assert.Greater(Vector3.Distance(playerSeat.StandPosition, S.PavilionHeroineStand), CharacterPresence.DefaultKeepOutRadius + 0.05f);
            Assert.Less(Vector3.Distance(S.PavilionPlayerStand, playerSeat.StandPosition), 1e-4f, "涼亭：玩家站的位置就是玩家的座位站起來的地方");
            Assert.Less(Vector3.Dot(her.Facing, playerSeat.Facing), -0.999f, "涼亭：兩個座位隔著桌子面對面");
        }

        /// <summary>
        /// 背景人物：只有活動的三個座位（trail_rest_seat、涼亭的兩個）在 heroine_* 出生點的 1.2 公尺內（一定空著），其他座位都可以坐；
        /// 站著的人離 heroine_* 1.2 公尺以上、離 start 0.9 以上，三到五個（山上的人少）。
        /// </summary>
        [Test]
        public void BackgroundPeople_LeaveTheActivitySeatsFree_AndAreFew()
        {
            var heroineSpots = new[] { S.HeroineStartSpot, S.TrailHeroineStand, S.PavilionHeroineStand, S.LookoutHeroineStand };
            var reserved = S.Seats.Where(s => heroineSpots.Any(h => Vector3.Distance(s.SitPosition, h) < PassengerCrowd.HeroineClearance)).Select(s => s.Name).ToList();
            CollectionAssert.AreEquivalent(new[] { S.TrailRestSeatName, S.PavilionHeroineSeatName, S.PavilionPlayerSeatName }, reserved);
            int free = S.Seats.Length - reserved.Count;
            Assert.That(free, Is.InRange(4, 8), "背景人物可以坐的座位（四人桌、觀景台的長椅）");
            Assert.That(S.PassengerSpots.Length, Is.InRange(3, 6), "站著的位置三到六個");
            foreach ((Vector3 position, float _, string what) in S.PassengerSpots)
            {
                foreach (Vector3 h in heroineSpots)
                    Assert.GreaterOrEqual(Vector3.Distance(position, h), PassengerCrowd.HeroineClearance, $"{what} 離 heroine_* 太近");
                Assert.GreaterOrEqual(Vector3.Distance(position, S.StartSpot), PassengerCrowd.PlayerStartClearance, $"{what} 離 start 太近");
            }
            // 「有空位」的人數（乘客系統的比例）：坐著的 60%、站著的 15%，加起來三到五個
            int expected = Mathf.RoundToInt(free * PassengerCrowd.SeatFraction(PassengerDensity.Some)) + Mathf.RoundToInt(S.PassengerSpots.Length * PassengerCrowd.StandFraction(PassengerDensity.Some));
            Assert.That(expected, Is.InRange(3, 5), $"平常的人數 {expected}");
        }

        // ---- 可走範圍 ----

        [Test]
        public void Walkable_ReachesEveryActivity_WithinSixtyMeters_AndTheAislesAreWideEnough()
        {
            var area = S.CreateWalkable();
            foreach ((string what, Vector3[] path) in new[] { ("trail", S.PathToTrail), ("pavilion", S.PathToPavilion), ("lookout", S.PathToLookout) })
            {
                for (int i = 1; i < path.Length; i++)
                    for (int k = 0; k <= 40; k++)
                    {
                        Vector3 p = Vector3.Lerp(path[i - 1], path[i], k / 40f);
                        Assert.IsTrue(area.Contains(p), $"往 {what} 的路線上 {p} 不在可走範圍內");
                    }
                float length = S.RouteLength(path);
                Assert.LessOrEqual(length, S.MaxRouteLength, $"從 start 到 {what} 的路程 {length:F1} m");
            }
            // 走道的淨寬：步道的每一段，垂直於步道量可走的寬度至少 0.9
            for (float z = 1f; z <= 43f; z += 0.5f)
            {
                if (z > S.Clearing.yMin - 0.6f && z < S.Clearing.yMax + 0.6f) continue;
                float best = 0f;
                for (float x0 = -3f; x0 <= 4f; x0 += 0.02f)
                {
                    if (!area.Contains(new Vector3(x0, 0f, z))) continue;
                    float x1 = x0;
                    while (x1 < 5f && area.Contains(new Vector3(x1 + 0.02f, 0f, z))) x1 += 0.02f;
                    best = Mathf.Max(best, x1 - x0);
                    x0 = x1;
                }
                Assert.GreaterOrEqual(best, 0.9f, $"z = {z:F1} 的步道可以走的寬度只有 {best:F2} m");
            }
            Assert.GreaterOrEqual(2f * (S.TrailHalfWidth - S.PathEdgeMargin), 0.9f);
        }

        [Test]
        public void Walkable_IsFlat_OnTheRidge_AndTheSlopesFallAway()
        {
            foreach (Rect r in S.WalkRects)
            {
                // 觀景台是架在斜坡上的木造平台（地板 y = 0，前面一段的地面比較低），不算
                if (r.yMax > S.DeckZMin + 1f) continue;
                foreach (Vector2 corner in new[] { new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMax), r.center })
                    Assert.AreEqual(0f, S.GroundHeight(corner.x, corner.y), 0.05f, $"可走的地方 {corner} 是平的（y = 0）");
            }
            Assert.Less(S.GroundHeight(-30f, 25f), -5f, "東側的斜坡往下");
            Assert.Less(S.GroundHeight(25f, 25f), -3f, "西側的斜坡往下");
            Assert.Less(S.GroundHeight(0f, 80f), -10f, "觀景台前面往下");
            Assert.AreEqual(-S.SlopeDepth, S.GroundHeight(0f, 600f), 0.5f, "很遠的地方是山腳的平地（比城市的地面再低一點）");
            Assert.Less(-S.SlopeDepth, S.PlainY, "地形比城市的地面低，城市的地面蓋在上面");
        }

        // ---- 查到的尺寸 ----

        [Test]
        public void Dimensions_FollowTheGuidelines()
        {
            Assert.AreEqual(1.1f, S.RailingHeight, 1e-5f, "轉落防止柵 H = 1.1 m（環境省的指針 第 8 章）");
            float pavilionArea = (S.PavilionXMax - S.PavilionXMin) * (S.PavilionZMax - S.PavilionZMin);
            Assert.LessOrEqual(pavilionArea, 20f, $"あずまや 20 m² 以下（{pavilionArea:F1} m²）");
            Assert.GreaterOrEqual(S.PavilionEaveHeight + 0.18f - S.PavilionOverhang * S.PavilionRoofPitch - 0.08f, 2.1f, "簷口的板的下緣 2.1 公尺以上");
            Assert.That(2f * S.TrailHalfWidth, Is.InRange(1.2f, 2.2f), "步道的寬（登山道 0.5–1.5 m、走的人多的郊山取寬一點）");
            Assert.That(S.SeatDepth, Is.InRange(0.40f, 0.45f), "長椅的座面寬 40–45 cm（環境省的指針）");
            Assert.That(S.BalusterSpacing - S.BalusterSize, Is.LessThanOrEqualTo(0.11f), "欄杆的格柵的縫 11 公分以下");
        }

        [Test]
        public void Sun_IsALowAutumnAfternoonSun_FromTheFrontRightOfTheLookout()
        {
            Vector3 sun = S.SunDirection;
            Assert.AreEqual(1f, sun.magnitude, 1e-4f);
            Assert.AreEqual(S.SunElevation, Mathf.Asin(sun.y) * Mathf.Rad2Deg, 0.01f);
            Assert.That(S.SunElevation, Is.InRange(12f, 24f), "十月中旬到十一月初的下午三、四點：高度 12–24 度");
            Assert.Greater(sun.x, 0f, "在右邊（+X）");
            Assert.Greater(sun.z, 0f, "在前方（+Z）");
            float yaw = Mathf.Atan2(sun.x, sun.z) * Mathf.Rad2Deg;
            Assert.AreEqual(S.SunYaw, yaw, 0.01f);
            Assert.That(yaw, Is.InRange(40f, 80f), "太陽在觀景台的右前方：看城市時在視野的右邊外面，看她時在玩家的背後");
        }

        [Test]
        public void DistantTrain_IsSlow_AndTheRailwayIsNearEnoughToRecognize()
        {
            Vector3 eye = S.PanoramaEye;
            float nearest = float.PositiveInfinity;
            for (float t = 0f; t <= 1f; t += 0.01f) nearest = Mathf.Min(nearest, Vector3.Distance(eye, S.RailwayPoint(t)));
            Assert.That(nearest, Is.InRange(200f, 320f), $"從觀景台到電車線最近 {nearest:F0} m");
            Vector3 station = S.RailwayPoint(S.StationAlong);
            float bearing = Mathf.Atan2(station.x - eye.x, station.z - eye.z) * Mathf.Rad2Deg;
            Assert.That(bearing, Is.InRange(-35f, 15f), $"車站在觀景台的正前方附近（{bearing:F0} 度）");
            float degreesPerSecond = S.TrainSpeed / nearest * Mathf.Rad2Deg;
            Assert.Less(degreesPerSecond, 2f, $"電車從觀景台看每秒移動 {degreesPerSecond:F2} 度（要慢）");
            Assert.That(S.TrainSpeed * S.PanoramaScale * 3.6f, Is.InRange(40f, 90f), "換算成真實的速度（公里／小時）");
            Assert.Less(HillTrailTrain.RunSeconds, 600f);
        }
    }
}
