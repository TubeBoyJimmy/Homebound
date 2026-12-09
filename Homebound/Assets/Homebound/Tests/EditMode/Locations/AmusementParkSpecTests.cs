using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using S = Homebound.Runtime.Locations.AmusementParkSpec;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 遊樂園（地點 amusement_park）的規格：只測 <see cref="AmusementParkSpec"/> 的數字——合約的名稱（活動點的 id 照 STORY-DATA 第 9 節）、
    /// 座位的尺寸（座面高、座墊深、膝蓋）、她的出生點和座位的距離（背景人物不坐約好的座位）、車廂裡兩個人站的位置互不侵入、
    /// 活動點兩個人的距離、可走範圍（走得到每個活動點、路程 60 公尺內、和「離開」保持距離）、觀覽車的尺寸和速度。
    /// 實際建出來之後的檢查在 PlayMode 的 AmusementParkPlayTests。
    /// </summary>
    public class AmusementParkSpecTests
    {
        // ---- 合約 ----

        [Test]
        public void Contract_NamesAreExactlyAsAgreed()
        {
            Assert.AreEqual("amusement_park", S.LocationId);
            Assert.AreEqual("遊樂園", S.DisplayName);
            // STORY-DATA.md 第 9 節：amusement_park 的活動 id（一個字都不能改）
            Assert.AreEqual("ferris_wheel", S.FerrisWheelActivityId);
            Assert.AreEqual("shooting_stall", S.ShootingActivityId);
            Assert.AreEqual("crepe_stand", S.CrepeActivityId);
            Assert.AreEqual("摩天輪", S.FerrisWheelActivityName);
            Assert.AreEqual("射擊攤位", S.ShootingActivityName);
            Assert.AreEqual("可麗餅攤", S.CrepeActivityName);
            Assert.AreEqual("heroine_start", S.HeroineStartSpawnId);
            Assert.AreEqual("gondola_inside", S.GondolaInsideSpawnId);
            StringAssert.StartsWith("heroine_", S.HeroineGondolaSpawnId);
            StringAssert.StartsWith("heroine_", S.HeroineCrepeSpawnId);
            Assert.AreEqual("gondola_seat_heroine", S.GondolaSeatHeroineName);
            Assert.AreEqual("gondola_seat_player", S.GondolaSeatPlayerName);
            Assert.AreEqual("crepe_seat_heroine", S.CrepeSeatHeroineName);
            Assert.AreEqual("crepe_seat_player", S.CrepeSeatPlayerName);
            CollectionAssert.AreEqual(new[] { "cork_gun_1", "cork_gun_2" }, S.CorkGunNames);
            Assert.AreEqual("prize_1_1", S.PrizeName(1, 1));
            Assert.AreEqual(1, S.PlazaSeats.Count(s => s.Name == S.CrepeSeatHeroineName));
            Assert.AreEqual(1, S.PlazaSeats.Count(s => s.Name == S.CrepeSeatPlayerName));
            Assert.IsTrue(S.PlazaSeats.Where(s => !s.Name.StartsWith("crepe_")).All(s => s.Name == "座位"), "其他座位的物件名稱是「座位」");
        }

        // ---- 座位 ----

        static IEnumerable<S.Seat> AllSeats() => S.PlazaSeats.Concat(new[] { S.GondolaSeatPlayer, S.GondolaSeatHeroine });

        [Test]
        public void EverySeat_IsTrainBenchHeight_ContractDepth_AndTheKneesClearTheFrontEdge()
        {
            Assert.AreEqual(TrainCarSpec.SeatSurfaceHeight, S.SeatSurfaceHeight, 0f, "座面高要等於電車長椅");
            foreach (S.Seat seat in AllSeats())
            {
                string label = $"{seat.Name}（{seat.Owner}）";
                Assert.That(seat.Depth, Is.InRange(0.40f, 0.46f), label + " 的座墊深");
                Assert.AreEqual(seat.Depth / 2f - 0.13f, seat.HipsBackOffset, 1e-5f, label + "：hipsBackOffset = 座墊深 ÷ 2 − 0.13");
                Assert.LessOrEqual(seat.HipsBackOffset, 0.332f - seat.Depth / 2f + 1e-5f, label + "：hipsBackOffset ≤ 0.332 − 座墊深 ÷ 2");
                Assert.GreaterOrEqual(-seat.HipsBackOffset + 0.362f, seat.Depth / 2f + 0.03f - 1e-5f, label + "：膝蓋在前緣前面至少 3 公分");
                Assert.AreEqual(S.SeatSurfaceHeight, seat.CushionCenter.y + seat.Thickness / 2f, 1e-5f, label + " 的座面");
            }
            Assert.That(S.PlazaSeats.Count(s => s.Name == "座位"), Is.InRange(12, 20), "背景人物會坐的座位 12–20 個（有空位時約十個人）");
        }

        [Test]
        public void GondolaSeats_FaceEachOther_Diagonally_InsideTheCabin()
        {
            S.Seat player = S.GondolaSeatPlayer, heroine = S.GondolaSeatHeroine;
            Assert.Less(Vector3.Dot(player.Facing, heroine.Facing), -0.999f, "兩張長椅面對面");
            Vector3 across = heroine.Center - player.Center;
            Assert.Greater(Vector3.Dot(across, player.Facing), 0.9f, "她在玩家的正前方那一側（對面的長椅）");
            Assert.Greater(Mathf.Abs(Vector3.Dot(across, player.Right)), 0.6f, "斜對角坐（腳不會碰在一起）");
            // 兩張長椅的座墊前緣之間 0.64 公尺
            float gap = Mathf.Abs(across.z) - player.Depth;
            Assert.That(gap, Is.InRange(0.55f, 0.75f), $"兩張長椅之間 {gap:F2} 公尺");
            foreach (S.Seat s in new[] { player, heroine })
            {
                Vector3 local = s.Center - S.GondolaSetOrigin;
                Assert.LessOrEqual(Mathf.Abs(local.x) + s.Width / 2f, S.GondolaInnerHalfWidth + 1e-4f, s.Name + " 在車廂的牆裡面");
                Assert.LessOrEqual(Mathf.Abs(local.z) + s.Depth / 2f + S.GondolaBackCushion, S.GondolaInnerHalfDepth + 1e-4f, s.Name + " 和靠墊在車廂裡面");
            }
            Assert.That(S.GondolaInnerHalfWidth * 2f, Is.InRange(1.3f, 1.7f), "車廂裡面寬");
            Assert.That(S.GondolaInnerHalfDepth * 2f, Is.InRange(1.4f, 1.9f), "車廂裡面深");
            Assert.That(S.GondolaCeiling, Is.InRange(1.75f, 2.0f), "車廂裡面高");
        }

        // ---- 她的出生點 ----

        [Test]
        public void HeroineStart_IsBesideStart_FacingTheSameWay()
        {
            float apart = Vector3.Distance(S.StartSpot, S.HeroineStartSpot);
            Assert.That(apart, Is.InRange(0.7f, 0.9f), $"heroine_start 和 start 相距 {apart:F2} 公尺（0.7–0.9）");
            Assert.AreEqual(S.StartYaw, S.HeroineStartYaw, 1e-3f, "面向同一邊");
            Vector3 right = Quaternion.Euler(0f, S.StartYaw, 0f) * Vector3.right;
            Assert.Less(Mathf.Abs(Vector3.Dot(S.HeroineStartSpot - S.StartSpot, Quaternion.Euler(0f, S.StartYaw, 0f) * Vector3.forward)), 0.05f, "並肩（不是一前一後）");
            Assert.Less(Vector3.Dot(S.HeroineStartSpot - S.StartSpot, right), 0f, "她在左手邊");
            // 「離開」的按壓目標（start 正後方 1.0、寬 1.4）不會蓋到她
            Assert.Greater(Mathf.Abs(S.HeroineStartSpot.x - S.ExitCenter.x), S.ExitSize.x / 2f, "她不在「離開」的正前方");
        }

        [Test]
        public void ReservedSeats_AreWithinTheHeroineSpawns_SoBackgroundPeopleNeverSitThere_AndOthersAreFree()
        {
            Vector3[] heroineSpots = { S.HeroineStartSpot, S.HeroineCrepeSpot, S.HeroineGondolaSpot };
            foreach (S.Seat seat in new[] { S.CrepeSeatHeroine, S.CrepeSeatPlayer })
                Assert.LessOrEqual(Vector3.Distance(seat.Center, S.HeroineCrepeSpot), 1.0f, seat.Name + " 離 heroine_crepe 1.0 公尺內");
            foreach (S.Seat seat in new[] { S.GondolaSeatHeroine, S.GondolaSeatPlayer })
                Assert.LessOrEqual(Vector3.Distance(seat.Center, S.HeroineGondolaSpot), 1.0f, seat.Name + " 離 heroine_gondola 1.0 公尺內");
            foreach (S.Seat seat in S.PlazaSeats.Where(s => s.Name == "座位"))
                foreach (Vector3 h in heroineSpots)
                    Assert.GreaterOrEqual(Vector3.Distance(seat.Center, h), PassengerCrowd.HeroineClearance, $"一般的座位 {seat.Center} 不在她的出生點旁邊（背景人物可以坐）");
        }

        [Test]
        public void InTheCabin_HerStandingSpot_LeavesRoomForThePlayer_ToStandSitAndGetUp()
        {
            float radius = CharacterPresence.DefaultKeepOutRadius;
            Vector3 her = S.HeroineGondolaSpot;
            foreach ((string what, Vector3 p) in new[]
                     {
                         ("gondola_inside", S.GondolaInsideSpot), ("玩家座位站起來的位置", S.GondolaSeatPlayer.StandPosition), ("玩家的座位", S.GondolaSeatPlayer.SitPosition),
                     })
                Assert.Greater(Vector3.Distance(Flat(p), Flat(her)), radius + 0.02f, $"{what} 離 heroine_gondola {Vector3.Distance(Flat(p), Flat(her)):F2} 公尺（她站著的範圍 {radius}）");
            // 她坐下之後（臀部到膝蓋往外 0.35）：玩家站的位置都在外面
            S.Seat seat = S.GondolaSeatHeroine;
            Vector3 hips = Flat(seat.HipsPoint), knees = hips + seat.Facing * S.ThighLength;
            foreach (Vector3 p in new[] { S.GondolaInsideSpot, S.GondolaSeatPlayer.StandPosition })
                Assert.Greater(DistanceToSegment(Flat(p), hips, knees), KeepOutZone.SeatedWalkRadius + 0.02f, "她坐著時，玩家站的位置不在她的腿的範圍裡");
            // 可麗餅的長椅：玩家站起來的位置離 heroine_crepe 超過她的範圍
            Assert.Greater(Vector3.Distance(Flat(S.CrepeSeatPlayer.StandPosition), Flat(S.HeroineCrepeSpot)), radius + 0.02f, "可麗餅長椅：玩家站起來的位置離她夠遠");
            Assert.Greater(Vector3.Distance(Flat(S.CrepeSeatPlayer.SitPosition), Flat(S.HeroineCrepeSpot)), radius + 0.02f, "可麗餅長椅：玩家的座位離她夠遠");
        }

        // ---- 活動點 ----

        static IEnumerable<(string id, Vector3 player, Vector3 heroine, float yaw, Vector3 look, Vector3 photo)> Activities()
        {
            yield return (S.FerrisWheelActivityId, S.WheelQueuePlayer, S.WheelQueueHeroine, S.WheelQueueYaw, S.WheelLookTarget, S.WheelPhotoCamera);
            yield return (S.ShootingActivityId, S.ShootingPlayer, S.ShootingHeroine, S.ShootingYaw, S.ShootingLookTarget, S.ShootingPhotoCamera);
            yield return (S.CrepeActivityId, S.CrepePlayer, S.CrepeHeroine, S.CrepeYaw, S.CrepeLookTarget, S.CrepePhotoCamera);
        }

        [Test]
        public void Activities_PairsStandSideBySide_FacingWhatTheyLookAt_SheIsOnTheLeft_AndThePhotoCameraIsHighEnough()
        {
            foreach ((string id, Vector3 player, Vector3 heroine, float yaw, Vector3 look, Vector3 photo) in Activities())
            {
                float apart = Vector3.Distance(player, heroine);
                Assert.That(apart, Is.InRange(0.5f, 1.2f), $"{id}：兩個人相距 {apart:F2}");
                Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
                Assert.Less(Mathf.Abs(Vector3.Dot(heroine - player, forward)), 0.05f, id + "：並肩");
                Assert.Less(Vector3.Dot(heroine - player, right), 0f, id + "：她在左手邊");
                Vector3 mid = (player + heroine) / 2f;
                Assert.Greater(Vector3.Dot(Flat(look - mid).normalized, forward), 0.7f, id + "：看的東西在兩個人的前面");
                Assert.GreaterOrEqual(photo.y, ActivitySpot.MinPhotoCameraHeight, id + "：拍照的鏡頭至少 1.2 公尺高");
                Vector3 aim = new Vector3(heroine.x, 1.25f, heroine.z) - photo;
                Assert.LessOrEqual(Mathf.Asin(aim.normalized.y) * Mathf.Rad2Deg, 10f, id + "：拍照的鏡頭不往上仰");
                Assert.That(Vector3.Distance(Flat(photo), Flat(heroine)), Is.InRange(1.2f, 4.5f), id + "：拍照的鏡頭離她 1.2–4.5 公尺");
            }
        }

        // ---- 可走範圍 ----

        [Test]
        public void Walkable_ContainsEveryStandAndSpawn_KeepsClearOfTheExit_AndEveryActivityIsWithinSixtyMetersOfStart()
        {
            RectWalkableArea area = S.CreateWalkable();
            foreach ((string id, Vector3 player, Vector3 heroine, _, _, _) in Activities())
            {
                Assert.IsTrue(area.Contains(player), id + " 的玩家位置在可走範圍內");
                Assert.IsTrue(area.Contains(heroine), id + " 的她的位置在可走範圍內");
            }
            foreach (Vector3 p in new[] { S.StartSpot, S.HeroineStartSpot, S.HeroineCrepeSpot, S.GondolaInsideSpot, S.HeroineGondolaSpot })
                Assert.IsTrue(area.Contains(p), $"出生點 {p} 在可走範圍內");
            foreach (S.Seat seat in AllSeats())
                Assert.IsTrue(area.Contains(seat.StandPosition), $"{seat.Name} {seat.Center} 站起來的位置在可走範圍內");
            // 「離開」的按壓目標（從地界往廣場伸 0.2 公尺）：可走範圍不會讓鏡頭進到它裡面
            float exitFront = S.ExitCenter.z + S.ExitSize.z / 2f;
            foreach (Rect r in area.Areas)
                if (r.xMin < S.ExitCenter.x + S.ExitSize.x / 2f && r.xMax > S.ExitCenter.x - S.ExitSize.x / 2f && r.yMin < 5f)
                    Assert.GreaterOrEqual(r.yMin, exitFront + 0.12f, "可走範圍離「離開」至少 0.12（頭的半徑）");
            // 從 start 走到每一個活動點（格子找路，算實際的路程）
            Dictionary<(int, int), float> distance = Dijkstra(area, S.StartSpot);
            foreach ((string id, Vector3 player, Vector3 heroine, _, _, _) in Activities())
            {
                Assert.IsTrue(distance.TryGetValue(Cell(player), out float d), id + "：從 start 走得到");
                Assert.LessOrEqual(d, S.MaxWalkToActivity, $"{id}：從 start 走 {d:F1} 公尺");
                Assert.IsTrue(distance.ContainsKey(Cell(heroine)), id + "：她的位置也走得到");
            }
            foreach (S.Seat seat in S.PlazaSeats)
                Assert.IsTrue(distance.ContainsKey(Cell(seat.StandPosition)), $"{seat.Name} {seat.Center} 站起來之後走得回 start");
            // 車廂裡：從 gondola_inside 走得到兩個座位站起來的位置
            Dictionary<(int, int), float> cabin = Dijkstra(area, S.GondolaInsideSpot);
            foreach (S.Seat seat in new[] { S.GondolaSeatPlayer, S.GondolaSeatHeroine })
                Assert.IsTrue(cabin.ContainsKey(Cell(seat.StandPosition)), seat.Name + "：從 gondola_inside 走得到");
            Assert.IsFalse(cabin.ContainsKey(Cell(S.StartSpot)), "車廂和廣場不相連（流程用換位置進出）");
        }

        [Test]
        public void Walkable_MainAreaIsWide_AndBackgroundPeopleStandAwayFromHerStartAndTheActivities()
        {
            Rect plaza = S.PlazaWalk;
            Assert.Greater(plaza.width, 25f);
            Assert.Greater(plaza.height, 22f);
            // 排隊的欄杆之間的走道 ≥ 0.9 公尺（扣掉頭的半徑）
            float lane = 2f * (S.QueueRailX - S.QueueRailRadius - S.FurnitureClearance);
            Assert.GreaterOrEqual(lane, 0.9f + 0.24f - 1e-4f, $"排隊的走道（可走範圍的寬 {lane:F2}）");
            RectWalkableArea area = S.CreateWalkable();
            Vector3[] heroineSpots = { S.HeroineStartSpot, S.HeroineCrepeSpot, S.HeroineGondolaSpot };
            Vector3[] stands = Activities().SelectMany(a => new[] { a.player, a.heroine }).ToArray();
            foreach ((Vector3 position, float _, string what) in S.PassengerSpots)
            {
                Assert.IsTrue(area.Contains(position), what + " 在可走範圍裡（站在廣場上）");
                foreach (Vector3 h in heroineSpots)
                    Assert.GreaterOrEqual(Vector3.Distance(position, h), PassengerCrowd.HeroineClearance, what + " 離她的出生點 1.2 公尺以上");
                Assert.GreaterOrEqual(Vector3.Distance(position, S.StartSpot), PassengerCrowd.PlayerStartClearance, what + " 離 start 0.9 公尺以上");
                foreach (Vector3 s in stands)
                    Assert.GreaterOrEqual(Vector3.Distance(position, s), 0.9f, what + " 不擋活動點");
            }
            Assert.That(S.PassengerSpots.Length, Is.InRange(14, 22), "站著的人的位置（擁擠時大部分站滿）");
        }

        // ---- 觀覽車 ----

        [Test]
        public void FerrisWheel_IsAbout40Meters_TurnsSlowly_AndTheLowestGondolaMeetsThePlatform()
        {
            Assert.AreEqual(S.PlatformHeight, S.GondolaFloorAt(180f).y, 0.01f, "最低點的車廂地板就是月台");
            float top = S.PivotAt(0f).y + 0.3f;
            Assert.That(top, Is.InRange(38f, 45f), $"最高點 {top:F1} 公尺（あらかわ遊園 40 m）");
            Assert.That(S.PivotRadius * 2f, Is.InRange(34f, 42f), "直徑");
            Assert.GreaterOrEqual(S.RevolutionSeconds, 240f, "一圈至少 4 分鐘（交辦）");
            float speed = 2f * Mathf.PI * S.PivotRadius / S.RevolutionSeconds;
            Assert.Less(speed, 0.3f, $"車廂的速度 {speed:F2} m/s（坐在裡面看外面的景，越慢越不會暈）");
            float spacing = 2f * Mathf.PI * S.PivotRadius / S.GondolaCount;
            Assert.Greater(spacing, 2f * S.GondolaOuterHalfWidth + 2f, $"相鄰的車廂之間 {spacing:F1} 公尺");
            // 側面的車廂上下相鄰時不會碰在一起
            Assert.Greater(spacing, S.PivotToFloor + 0.3f, "最左、最右的車廂上下也不會碰到");
            // 坐上車廂：90 秒到最高點
            Assert.AreEqual(90f, S.RideSecondsToTop, 0.5f);
            Assert.Less(S.RideStartAngle, 0f, "上車時還在上升");
            // 搭乘處：月台 1.0、6 階
            Assert.AreEqual(S.PlatformHeight / S.StairRisers, 0.1667f, 0.005f, "每階 16.7 公分");
            Assert.Greater(S.GondolaSetOrigin.magnitude, 2f * 1500f + 100f, "車廂的佈景和廣場互相看不到（遠裁切面 1.5 公里）");
        }

        [Test]
        public void LightsTurnOnOneByOne_SlowlyAndOnlyMoreOverTime()
        {
            Assert.Less(S.LightsOnAtStart, S.LightsOnAfterWhile);
            Assert.Less(S.LightsOnAfterWhile, S.LightsOnAtTop);
            Assert.LessOrEqual(S.LightsOnAtTop, 1f);
            // 每一盞燈從暗到亮至少 1.5 秒：坐觀覽車時開燈的比例在 60 度（90 秒）裡用 smoothstep 增加，最快的時候是平均的 1.5 倍
            float fastest = (S.LightsOnAtTop - S.LightsOnAtStart) / (60f / S.RideDegreesPerSecond) * 1.5f;
            Assert.GreaterOrEqual(S.LightFadeWidth / fastest, 1.5f, $"一盞燈從暗到亮的時間 {S.LightFadeWidth / fastest:F1} 秒");
        }

        // ---- 小工具 ----

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-8f));
            return Vector3.Distance(p, a + ab * t);
        }

        const float Step = 0.1f;
        static (int, int) Cell(Vector3 p) => (Mathf.RoundToInt(p.x / Step), Mathf.RoundToInt(p.z / Step));

        /// <summary>在每 10 公分的格點上（八個方向）找最短路程。</summary>
        static Dictionary<(int, int), float> Dijkstra(RectWalkableArea area, Vector3 start)
        {
            var dist = new Dictionary<(int, int), float>();
            var open = new SortedSet<(float d, int x, int z)>();
            (int sx, int sz) = Cell(start);
            dist[(sx, sz)] = 0f;
            open.Add((0f, sx, sz));
            var moves = new[] { (1, 0, 1f), (-1, 0, 1f), (0, 1, 1f), (0, -1, 1f), (1, 1, 1.4142f), (1, -1, 1.4142f), (-1, 1, 1.4142f), (-1, -1, 1.4142f) };
            while (open.Count > 0)
            {
                (float d, int x, int z) = open.Min;
                open.Remove(open.Min);
                if (d > dist[(x, z)] + 1e-4f) continue;
                foreach ((int dx, int dz, float cost) in moves)
                {
                    var next = (x + dx, z + dz);
                    if (!area.Contains(new Vector3(next.Item1 * Step, 0f, next.Item2 * Step))) continue;
                    float nd = d + cost * Step;
                    if (dist.TryGetValue(next, out float old) && old <= nd) continue;
                    dist[next] = nd;
                    open.Add((nd, next.Item1, next.Item2));
                }
            }
            return dist;
        }
    }
}
