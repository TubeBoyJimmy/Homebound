using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using S = Homebound.Runtime.Locations.AquariumSpec;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 水族館第三版（2026-12-10，交辦 W1-A「更大、分區、座位合理」）的驗收：只看 <see cref="AquariumSpec"/> 的數字。
    /// <list type="bullet">
    /// <item>至少三個區、每一區的最小尺寸、參觀路線照順序經過每一區；大水槽的窗、大水槽廳的下限。</item>
    /// <item>公共空間的地板面積至少是改編前的三倍；從 start 走到約會座位的路程在 15–35 公尺。</item>
    /// <item>固定的座位不超過 12 個；長凳不在參觀路線上，長凳之間、到窗之間留得出雙向通道。</item>
    /// <item>從 start 走得到每一區、約會座位、她的位置、出入口（可走範圍是連通的）。</item>
    /// <item>「走進去才看到」：入口通道看不到大水槽；水母廳裡只有走到開口前才看得到整面窗。</item>
    /// <item>站著看的人：不穿牆、不穿缸、不站進長凳、彼此不重疊、不站在路中間、面向自己在看的東西；「有空位」時站著的比坐著的多。</item>
    /// </list>
    /// 這裡的小工具（走路、連通、最短路程）AquariumSpecTests 也用。
    /// </summary>
    public class AquariumLayoutTests
    {
        // ---- 區 ----

        [Test]
        public void Zones_AreAtLeastThree_EachBigEnough_AndTheTankHallMeetsTheBrief()
        {
            var zones = S.Rooms.Select(r => r.Zone).Distinct().ToList();
            Assert.GreaterOrEqual(zones.Count, 3, "至少三個區");
            CollectionAssert.AreEquivalent(new[] { AquariumZone.Corridor, AquariumZone.JellyHall, AquariumZone.TankHall, AquariumZone.Finale }, zones);

            Assert.GreaterOrEqual(S.Corridor.Width, 2.4f, "入口通道寬（雙向通道 1525 mm 再留一個人站著看）");
            Assert.GreaterOrEqual(S.Corridor.Length, 8f, "入口通道夠長（走進去才看到）");
            Assert.GreaterOrEqual(Mathf.Min(S.JellyHall.Width, S.JellyHall.Length), 7f, "水母廳每一邊至少 7 m");
            Assert.GreaterOrEqual(S.ZoneArea(AquariumZone.JellyHall), 60f, "水母廳至少 60 平方公尺");
            Assert.Less(S.JellyHall.Ceiling, S.TankHall.Ceiling, "水母廳比大水槽廳矮（先壓縮再放開）");
            Assert.GreaterOrEqual(S.TankHall.Width, 20f, "大水槽廳至少 20 m 寬（交辦）");
            Assert.GreaterOrEqual(S.TankHall.Length, 12f, "大水槽廳至少 12 m 深（交辦）");
            Assert.GreaterOrEqual(S.WindowWidth, 14f, "觀景窗至少 14 m 寬（交辦）");
            Assert.GreaterOrEqual(S.WindowHeight, 4.5f, "觀景窗至少 4.5 m 高（交辦）");
            foreach (S.Room r in S.RoomsOf(AquariumZone.Finale))
                Assert.GreaterOrEqual(Mathf.Min(r.Width, r.Length), 2.39f, $"{r.Name} 寬 2.4 m 左右（一邊站著看缸、一邊走得過去）");
            // 站在大水槽廳最後面看得到整扇窗：窗的上緣、兩端都在 60° 的垂直視野、91° 的水平視野（16:9）裡
            var back = new Vector3(0f, 1.6f, S.TankHall.ZMin + 0.6f);
            float depth = S.AcrylicFaceZ - back.z;
            float horizontal = 2f * Mathf.Atan2(S.HalfWindowWidth, depth) * Mathf.Rad2Deg;
            float up = Mathf.Atan2(S.WindowTop - back.y, depth) * Mathf.Rad2Deg;
            Assert.Less(horizontal, 88f, $"站在最後面，窗的寬佔 {horizontal:F0}°（整扇看得到）");
            Assert.Less(up, 28f, $"站在最後面，窗的上緣仰角 {up:F0}°");
            // 房間互不重疊、兩區之間的牆厚 0.3 m
            for (int i = 0; i < S.Rooms.Length; i++)
                for (int j = i + 1; j < S.Rooms.Length; j++)
                {
                    Rect a = S.Rooms[i].Rect, b = S.Rooms[j].Rect;
                    bool overlap = a.xMin < b.xMax - 1e-3f && b.xMin < a.xMax - 1e-3f && a.yMin < b.yMax - 1e-3f && b.yMin < a.yMax - 1e-3f;
                    Assert.IsFalse(overlap, $"{S.Rooms[i].Name} 和 {S.Rooms[j].Name} 重疊");
                }
            Debug.Log("水族館的區：" + string.Join("、", S.Rooms.Select(r => $"{r.Name} {r.Width:F1}×{r.Length:F1} m（高 {r.Ceiling:F1}）")));
        }

        [Test]
        public void PublicFloor_IsAtLeastThreeTimesTheOldHall()
        {
            float area = S.PublicFloorArea;
            Debug.Log($"水族館：公共空間的地板 {area:F0} 平方公尺（改編前 {S.PreviousHallArea:F0}，{area / S.PreviousHallArea:F1} 倍）；" +
                string.Join("、", System.Enum.GetValues(typeof(AquariumZone)).Cast<AquariumZone>().Select(z => $"{AquariumZoneParts.GroupName(z)} {S.ZoneArea(z):F0}")));
            Assert.GreaterOrEqual(area, 3f * S.PreviousHallArea, $"公共空間 {area:F0} 平方公尺，至少是改編前的三倍");
        }

        // ---- 座位 ----

        [Test]
        public void Seats_AreTwelveOrFewer_AndNoneIsOnTheVisitRoute()
        {
            Assert.LessOrEqual(S.Seats.Length, 12, "整個水族館固定的座位不超過 12 個（交辦）");
            Assert.AreEqual(S.Seats.Length, S.Benches.Sum(b => b.Cells));
            foreach (S.Bench b in S.Benches)
            {
                float d = S.DistanceToRoute(b.Footprint);
                Assert.GreaterOrEqual(d, S.RouteHalfWidth + 0.3f, $"{b.Name} 離參觀路線的中線 {d:F2} m（走路的範圍是兩側各 {S.RouteHalfWidth:F2} m）");
                Assert.GreaterOrEqual(S.AcrylicFaceZ - b.FrontZ, S.TwoWayAisle, $"{b.Name} 到窗之間留得出雙向通道");
            }
            for (int i = 0; i < S.Benches.Length; i++)
                for (int j = i + 1; j < S.Benches.Length; j++)
                {
                    S.Footprint a = S.Benches[i].Footprint, b = S.Benches[j].Footprint;
                    float gap = Mathf.Max(Mathf.Max(a.XMin - b.XMax, b.XMin - a.XMax), Mathf.Max(a.ZMin - b.ZMax, b.ZMin - a.ZMax));
                    Assert.GreaterOrEqual(gap, S.TwoWayAisle, $"{S.Benches[i].Name} 和 {S.Benches[j].Name} 之間 {gap:F2} m");
                }
            // 參觀路線本身走得通（每一段的中線都在可走範圍裡）
            RectWalkableArea area = S.CreateWalkable();
            for (int i = 0; i + 1 < S.VisitRoute.Length; i++)
                for (int k = 0; k <= 20; k++)
                {
                    Vector3 p = Vector3.Lerp(S.VisitRoute[i], S.VisitRoute[i + 1], k / 20f);
                    Assert.IsTrue(area.Contains(p), $"參觀路線的第 {i} 段經過 {p}，不在可走範圍內");
                }
        }

        /// <summary>參觀路線照順序經過入口通道 → 水母廳 → 大水槽廳 → 小魚缸的走廊 → 回到入口通道。</summary>
        [Test]
        public void VisitRoute_GoesThroughTheZonesInOrder()
        {
            var order = new List<AquariumZone>();
            for (int i = 0; i + 1 < S.VisitRoute.Length; i++)
            {
                for (int k = 0; k <= 10; k++)
                {
                    Vector3 p = Vector3.Lerp(S.VisitRoute[i], S.VisitRoute[i + 1], k / 10f);
                    S.Room[] rooms = S.Rooms.Where(r => r.Contains(p)).ToArray();
                    if (rooms.Length == 0) continue;
                    if (order.Count == 0 || order[order.Count - 1] != rooms[0].Zone) order.Add(rooms[0].Zone);
                }
            }
            CollectionAssert.AreEqual(new[] { AquariumZone.Corridor, AquariumZone.JellyHall, AquariumZone.TankHall, AquariumZone.Finale, AquariumZone.Corridor }, order,
                "參觀的順序：" + string.Join(" → ", order));
            Assert.AreEqual(S.VisitRoute[0], S.VisitRoute[S.VisitRoute.Length - 1], "繞一圈回到入口");
        }

        // ---- 連通、路程 ----

        [Test]
        public void EveryZone_TheDateSeats_AndTheExit_AreReachableFromStart_AndTheWalkIsFifteenToThirtyFiveMeters()
        {
            RectWalkableArea area = S.CreateWalkable();
            HashSet<(int, int)> reachable = Flood(area, S.StartSpot);
            foreach (S.Room r in S.Rooms)
            {
                Rect w = S.WalkableRect(r);
                var probe = new Vector3(w.center.x, 0f, w.center.y);
                if (!area.Contains(probe)) probe = area.Clamp(probe);
                Assert.IsTrue(Reaches(area, reachable, probe), $"從 start 走不到 {r.Name}");
            }
            Vector3 seat = S.PlayerDateSeat.StandPosition;
            Assert.IsTrue(Reaches(area, reachable, seat), "從 start 走得到玩家的約會座位前面");
            Assert.IsTrue(Reaches(area, reachable, S.HeroineBenchSpot), "從 start 走得到 heroine_bench");
            Assert.IsTrue(Reaches(area, reachable, new Vector3(S.EntranceCenterX, 0f, S.EntranceWallMargin + 0.05f)), "走得到出入口前");

            float shortest = ShortestWalk(area, S.StartSpot, seat);
            float route = PathLength(S.PathToPlayerSeat);
            Debug.Log($"水族館：從 start 走到 date_seat_player 前面，最短 {shortest:F1} m（照參觀路線經過水母廳 {route:F1} m）");
            Assert.That(shortest, Is.InRange(15f, 35f), $"最短的路程 {shortest:F1} m");
            Assert.That(route, Is.InRange(15f, 35f), $"照參觀路線走 {route:F1} m");
            Assert.GreaterOrEqual(route, shortest - 0.5f, "參觀路線不會比最短的路短（量法一致）");
        }

        /// <summary>
        /// 「走進去才看到」：入口通道裡看不到大水槽（窗的任何一點）；水母廳裡，只有走到通往大水槽廳的開口前 2 m 以內，才看得到整面窗的兩端
        /// （平面圖上的視線，牆擋住就看不到；開口的上緣 3 m，比站著的眼睛高）。
        /// </summary>
        [Test]
        public void TheBigWindow_IsHiddenUntilYouReachTheOpening()
        {
            RectWalkableArea area = S.CreateWalkable();
            var windowLeft = new Vector2(-S.HalfWindowWidth + 0.05f, S.AcrylicFaceZ);
            var windowRight = new Vector2(S.HalfWindowWidth - 0.05f, S.AcrylicFaceZ);
            var windowMid = new Vector2(0f, S.AcrylicFaceZ);
            Vector2 opening = new Vector2(S.JellyToTank.Center, S.TankHall.ZMin);
            int corridorSamples = 0, jellySamples = 0, fullView = 0;
            foreach (S.Room room in new[] { S.Corridor, S.JellyHall })
            {
                Rect w = S.WalkableRect(room);
                for (float x = w.xMin; x <= w.xMax; x += 0.25f)
                {
                    for (float z = w.yMin; z <= w.yMax; z += 0.25f)
                    {
                        var p = new Vector2(x, z);
                        if (!area.Contains(new Vector3(x, 0f, z))) continue;
                        bool left = PlanVisible(p, windowLeft), right = PlanVisible(p, windowRight), mid = PlanVisible(p, windowMid);
                        if (room.Zone == AquariumZone.Corridor)
                        {
                            corridorSamples++;
                            Assert.IsFalse(left || right || mid, $"入口通道的 {p} 看得到大水槽");
                            continue;
                        }
                        jellySamples++;
                        if (left && right)
                        {
                            fullView++;
                            Assert.Less(Vector2.Distance(p, opening), 2.0f + S.JellyToTank.Width / 2f, $"水母廳的 {p} 離開口很遠就看得到整面大水槽");
                        }
                    }
                }
            }
            Assert.Greater(corridorSamples, 100);
            Assert.Greater(jellySamples, 500);
            Debug.Log($"水族館：入口通道取樣 {corridorSamples} 點都看不到大水槽；水母廳取樣 {jellySamples} 點，看得到整面窗的 {fullView} 點（都在開口前）");
            // 進了大水槽廳（開口內側 1 m），整面窗都看得到
            var inside = new Vector2(S.JellyToTank.Center, S.TankHall.ZMin + 1.0f);
            Assert.IsTrue(PlanVisible(inside, windowLeft) && PlanVisible(inside, windowRight), "從水母廳一走進大水槽廳，整面大水槽一次展開");
        }

        /// <summary>平面圖上的視線：從 a 到 b 不穿過任何一面牆的實心部分（開口的地方可以穿；只算開口的下緣在眼睛以下、上緣在 1.6 m 以上的）。</summary>
        public static bool PlanVisible(Vector2 a, Vector2 b)
        {
            foreach (S.Wall w in S.Walls)
            {
                // 牆的平面：沿著牆的範圍、厚度那一段
                Vector3 p0 = w.Point(w.From, 0f, 0f), p1 = w.Point(w.To, -w.Thickness, 0f);
                Rect box = Rect.MinMaxRect(Mathf.Min(p0.x, p1.x), Mathf.Min(p0.z, p1.z), Mathf.Max(p0.x, p1.x), Mathf.Max(p0.z, p1.z));
                // 牆的厚度往裡縮一點：端點正好在牆面上（窗）不算擋住
                Vector2 hit;
                if (!SegmentHitsRect(a, b, box, out hit)) continue;
                float along = Vector3.Dot(new Vector3(hit.x, 0f, hit.y) - w.Origin, w.Along);
                bool open = w.Openings.Any(o => o.Kind != S.OpeningKind.Tank && along > o.From + 0.02f && along < o.To - 0.02f && o.Bottom <= 1.0f && o.Top >= 1.6f);
                if (!open) return false;
            }
            return true;
        }

        /// <summary>線段 a–b 有沒有穿過長方形（不含端點正好在長方形邊上的那一下）；有的話 hit 是穿過的中點。</summary>
        static bool SegmentHitsRect(Vector2 a, Vector2 b, Rect r, out Vector2 hit)
        {
            hit = default;
            float t0 = 0.002f, t1 = 0.998f;
            Vector2 d = b - a;
            for (int axis = 0; axis < 2; axis++)
            {
                float p = axis == 0 ? a.x : a.y, dv = axis == 0 ? d.x : d.y;
                float min = axis == 0 ? r.xMin : r.yMin, max = axis == 0 ? r.xMax : r.yMax;
                if (Mathf.Abs(dv) < 1e-6f)
                {
                    if (p <= min || p >= max) return false;
                    continue;
                }
                float ta = (min - p) / dv, tb = (max - p) / dv;
                if (ta > tb) (ta, tb) = (tb, ta);
                t0 = Mathf.Max(t0, ta);
                t1 = Mathf.Min(t1, tb);
                if (t0 >= t1) return false;
            }
            hit = a + d * ((t0 + t1) / 2f);
            return true;
        }

        // ---- 站著看的人 ----

        [Test]
        public void StandingSpots_DoNotTouchWallsTanksOrBenches_DoNotOverlap_AndStayOffTheRoute()
        {
            S.StandingSpot[] spots = S.StandingSpots;
            float r = S.StandingBodyRadius;
            foreach (S.StandingSpot s in spots)
            {
                Vector3 p = s.Position;
                S.Room[] rooms = S.Rooms.Where(room => room.Contains(p)).ToArray();
                Assert.AreEqual(1, rooms.Length, $"站著的位置 {p} 在某一個房間裡");
                Assert.IsTrue(rooms[0].Contains(p, r + 0.2f), $"站著的位置 {p}（{s.Looking}）的身體離 {rooms[0].Name} 的牆不到 0.2 m");
                foreach (S.JellyTank t in S.Columns)
                {
                    float d = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(t.Center.x, t.Center.z)) - t.BaseRadius;
                    Assert.GreaterOrEqual(d, r + 0.2f, $"站著的位置 {p} 的身體離 {t.Name} 不到 0.2 m");
                }
                foreach (S.Footprint f in S.Furniture)
                    Assert.GreaterOrEqual(f.DistanceTo(p), r + 0.2f, $"站著的位置 {p} 的身體離 {f.Name} 不到 0.2 m");
                float route = S.DistanceToRoute(p);
                Assert.GreaterOrEqual(route, S.RouteHalfWidth + r - 1e-3f, $"站著的位置 {p}（{s.Looking}）站在參觀路線上（離中線 {route:F2} m）");
                // 面向自己在看的東西（水平方向）
                Vector3 facing = Quaternion.Euler(0f, s.Yaw, 0f) * Vector3.forward;
                Vector3 to = s.LookAt - p;
                to.y = 0f;
                Assert.Less(Vector3.Angle(facing, to), 1f, $"站著的位置 {p} 面向 {s.Looking}");
                Assert.Less(to.magnitude, 12f, $"站著的位置 {p} 離它在看的 {s.Looking} 不遠（遠遠看大水槽的最多 12 m）");
            }
            float closest = float.MaxValue;
            for (int i = 0; i < spots.Length; i++)
                for (int j = i + 1; j < spots.Length; j++)
                {
                    float d = Vector3.Distance(spots[i].Position, spots[j].Position);
                    closest = Mathf.Min(closest, d);
                    Assert.GreaterOrEqual(d, 1.0f, $"站著的位置 {spots[i].Position} 和 {spots[j].Position} 太近（{d:F2} m）");
                }
            Debug.Log($"水族館：站著看的位置 {spots.Length} 個，彼此最近 {closest:F2} m");
            // 大部分看水槽或大窗（解說牌只有幾個）
            int tanks = spots.Count(s => s.Looking != "解說牌");
            Assert.Greater(tanks, spots.Length * 0.8f, "大部分面向水槽或大窗");
        }

        /// <summary>
        /// 「大部分站著看缸，少數坐著」：乘客系統在「有空位」（水族館的人數，DateSpots）時，座位坐六成、站著的位置站一成五；
        /// 約會的兩格一定空著（heroine_bench 旁邊）。站著的人要比坐著的多。
        /// </summary>
        [Test]
        public void AtTheAquariumsDensity_MorePeopleStandThanSit()
        {
            int seats = S.Seats.Count(s => Vector3.Distance(s.SitPosition, S.HeroineBenchSpot) >= PassengerCrowd.HeroineClearance);
            int spots = S.StandingSpots.Count(s => Vector3.Distance(s.Position, S.HeroineBenchSpot) >= PassengerCrowd.HeroineClearance
                && Vector3.Distance(s.Position, S.StartSpot) >= PassengerCrowd.PlayerStartClearance);
            int seated = Mathf.RoundToInt(seats * PassengerCrowd.SeatFraction(PassengerDensity.Some));
            int standing = Mathf.RoundToInt(spots * PassengerCrowd.StandFraction(PassengerDensity.Some));
            Debug.Log($"水族館（有空位）：坐著 {seated} 人（{seats} 個座位）、站著 {standing} 人（{spots} 個位置）");
            Assert.Greater(standing, seated, "站著看的人比坐著的多");
            Assert.That(standing + seated, Is.InRange(6, 12), "整個水族館 6–12 個人（晚上、有空位）");
        }

        // ---- 小工具（AquariumSpecTests 也用） ----

        const float GridStep = 0.05f;

        static (int, int) Cell(Vector3 p) => (Mathf.RoundToInt(p.x / GridStep), Mathf.RoundToInt(p.z / GridStep));
        static Vector3 Point((int x, int z) c) => new Vector3(c.x * GridStep, 0f, c.z * GridStep);

        public static HashSet<(int, int)> Flood(IWalkableArea area, Vector3 start)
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

        public static bool Reaches(IWalkableArea area, HashSet<(int, int)> reachable, Vector3 target)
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

        public static Vector3 Walk(IWalkableArea area, IReadOnlyList<Vector3> waypoints)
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

        public static float PathLength(IReadOnlyList<Vector3> points)
        {
            float length = 0f;
            for (int i = 0; i + 1 < points.Count; i++) length += Vector3.Distance(points[i], points[i + 1]);
            return length;
        }

        /// <summary>
        /// 可走範圍裡從 a 走到 b 的最短路程（公尺）：0.1 m 的格子、16 個方向（含「日」字形的斜步），和真正的最短路差不到 3%。
        /// 斜步的中間點也要在可走範圍裡（不會切過長凳、水槽的角）。
        /// </summary>
        public static float ShortestWalk(IWalkableArea area, Vector3 a, Vector3 b)
        {
            const float step = 0.1f;
            var start = (Mathf.RoundToInt(a.x / step), Mathf.RoundToInt(a.z / step));
            var goal = (Mathf.RoundToInt(b.x / step), Mathf.RoundToInt(b.z / step));
            var moves = new List<(int dx, int dz, float cost)>();
            for (int dx = -2; dx <= 2; dx++)
                for (int dz = -2; dz <= 2; dz++)
                {
                    if (dx == 0 && dz == 0) continue;
                    if (Mathf.Abs(dx) == 2 && Mathf.Abs(dz) != 1 || Mathf.Abs(dz) == 2 && Mathf.Abs(dx) != 1) continue;
                    moves.Add((dx, dz, step * Mathf.Sqrt(dx * dx + dz * dz)));
                }
            var dist = new Dictionary<(int, int), float> { [start] = 0f };
            var open = new SortedSet<(float d, int x, int z)> { (0f, start.Item1, start.Item2) };
            var done = new HashSet<(int, int)>();
            System.Func<(int, int), Vector3> P = c => new Vector3(c.Item1 * step, 0f, c.Item2 * step);
            while (open.Count > 0)
            {
                (float d, int x, int z) = open.Min;
                open.Remove(open.Min);
                if (!done.Add((x, z))) continue;
                if ((x, z) == goal) return d + Vector3.Distance(P(goal), b) + Vector3.Distance(a, P(start));
                foreach ((int dx, int dz, float cost) in moves)
                {
                    var next = (x + dx, z + dz);
                    if (done.Contains(next)) continue;
                    Vector3 q = P(next);
                    if (!area.Contains(q) || !area.Contains((P((x, z)) + q) / 2f)) continue;
                    float nd = d + cost;
                    if (dist.TryGetValue(next, out float old) && old <= nd) continue;
                    dist[next] = nd;
                    open.Add((nd, next.Item1, next.Item2));
                }
            }
            Assert.Fail($"從 {a} 走不到 {b}");
            return float.PositiveInfinity;
        }
    }
}
