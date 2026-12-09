using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using S = Homebound.Runtime.Locations.BeachSpec;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 海邊（地點 beach）的規格：只測 <see cref="BeachSpec"/>、<see cref="BeachTimeOfDay"/> 的數字——合約的名稱、活動點的 id、座位的尺寸、
    /// 她的出生點、可走範圍（離欄杆、濱崖、「離開」夠遠，走道夠寬，走得到每個活動點、路程不超過 60 公尺）、地面的高度（步道和沙地是平的、海岸線是直的）、
    /// 查到的尺寸（欄杆、步道、路燈）、太陽和時刻的參數。實際建出來之後的檢查在 PlayMode 的 BeachPlayTests。
    /// </summary>
    public class BeachSpecTests
    {
        // ---- 合約 ----

        [Test]
        public void Contract_NamesAndActivityIdsAreExactlyAsAgreed()
        {
            Assert.AreEqual("beach", S.LocationId);
            Assert.AreEqual("海邊", S.DisplayName);
            Assert.AreEqual("heroine_start", S.HeroineStartSpawnId);
            Assert.AreEqual("座位", S.SeatObjectName);
            // STORY-DATA.md 第 9 節：beach 的活動 id 是 boardwalk、sunset、shells（一個字都不能改）
            Assert.AreEqual("boardwalk", S.BoardwalkActivityId);
            Assert.AreEqual("sunset", S.SunsetActivityId);
            Assert.AreEqual("shells", S.ShellsActivityId);
            Assert.AreEqual("步道散步", S.BoardwalkActivityName);
            Assert.AreEqual("看夕陽", S.SunsetActivityName);
            Assert.AreEqual("撿貝殼", S.ShellsActivityName);
            Assert.AreEqual("shells", S.ShellsGroupName);
            Assert.IsTrue(S.Seats.All(s => s.Name == "座位"), "這裡沒有約會的座位，座位都叫「座位」");
        }

        // ---- 座位 ----

        [Test]
        public void Seats_AreTrainBenchHeight_WithAParkBenchDepth_AndKneesClearTheFrontEdge()
        {
            Assert.AreEqual(TrainCarSpec.SeatSurfaceHeight, S.SeatSurfaceHeight, 0f, "座面高要等於電車長椅（她的坐姿照這個調的）");
            Assert.That(S.SeatDepth, Is.InRange(0.40f, 0.46f));
            Assert.AreEqual(S.SeatDepth / 2f - 0.13f, S.HipsBackOffset, 1e-5f, "hipsBackOffset = 座墊深 ÷ 2 − 0.13");
            Assert.LessOrEqual(S.HipsBackOffset, 0.332f - S.SeatDepth / 2f + 1e-5f, "hipsBackOffset ≤ 0.332 − 座墊深 ÷ 2");
            Assert.GreaterOrEqual(-S.HipsBackOffset + S.ThighLength, S.SeatDepth / 2f + S.KneeClearance - 1e-5f, "膝蓋在前緣前面至少 3 公分");
            Assert.Greater(S.FrontLegSetback, 0f, "前腳、橫桿比座墊前緣往後縮");
            Assert.AreEqual(6, S.Seats.Length, "三張兩人座的長椅");
            foreach (S.Seat seat in S.Seats)
                Assert.Greater(Vector3.Dot(seat.Facing, Vector3.forward), 0.999f, "長椅面向海（+Z）");
        }

        // ---- 出生點 ----

        [Test]
        public void HeroineStart_IsBesideStart_SideBySide_FacingTheSameWay()
        {
            float apart = Vector3.Distance(S.StartSpot, S.HeroineStartSpot);
            Assert.That(apart, Is.InRange(0.7f, 0.9f), $"並肩，相距 {apart:F2} 公尺");
            Assert.AreEqual(S.StartYaw, S.HeroineStartYaw, 1e-3f, "面向同一邊");
            Vector3 forward = Quaternion.Euler(0f, S.StartYaw, 0f) * Vector3.forward;
            Assert.Less(Mathf.Abs(Vector3.Dot(S.HeroineStartSpot - S.StartSpot, forward)), 0.05f, "並排（不是一前一後）");
            Assert.AreEqual(0f, S.StartYaw, 1e-3f, "start 面向海（+Z），背對入口的小路");
            RectWalkableArea walk = S.CreateWalkable();
            Assert.IsTrue(walk.Contains(S.StartSpot));
            Assert.IsTrue(walk.Contains(S.HeroineStartSpot));
            // 背景人物不會站在她旁邊、也不會站在 start 旁邊
            foreach ((Vector3 position, float _, string what) in S.PassengerSpots)
            {
                Assert.GreaterOrEqual(Vector3.Distance(position, S.HeroineStartSpot), PassengerCrowd.HeroineClearance, what);
                Assert.GreaterOrEqual(Vector3.Distance(position, S.StartSpot), PassengerCrowd.PlayerStartClearance, what);
            }
        }

        [Test]
        public void ExitBehindStart_IsThePathIntoTheWoods_AndTheWalkableAreaStaysOutOfIt()
        {
            Vector3 exit = S.ExitCenter;
            Assert.AreEqual(S.StartSpot.z - S.ExitBehindStart, exit.z, 1e-4f);
            Assert.AreEqual(S.ExitHeight, exit.y, 1e-4f);
            // 「離開」在入口的小路上（木棧道的範圍裡），小路往後還延伸到林子裡
            Assert.Less(Mathf.Abs(exit.x) + S.ExitSize.x / 2f, S.EntryHalfWidth, "「離開」整個在小路的寬度裡");
            Assert.Less(S.EntryFarZ, exit.z - 3f, "小路在「離開」後面還看得到一段");
            RectWalkableArea walk = S.CreateWalkable();
            float front = exit.z + S.ExitSize.z / 2f;
            for (float x = -S.EntryHalfWidth; x <= S.EntryHalfWidth; x += 0.05f)
                for (float z = front - 1f; z < front + 0.12f; z += 0.02f)
                    Assert.IsFalse(walk.Contains(new Vector3(x, 0f, z)), $"可走範圍的 ({x:F2}, {z:F2}) 離「離開」不到 0.12 公尺");
        }

        // ---- 可走範圍 ----

        [Test]
        public void Walkable_StaysClearOfTheRailingsTheScarpAndTheBenches_AndWalkwaysAreWideEnough()
        {
            RectWalkableArea walk = S.CreateWalkable();
            int count = 0;
            foreach (Rect rect in walk.Areas)
            {
                for (float x = rect.xMin; x <= rect.xMax + 1e-4f; x += 0.1f)
                {
                    for (float z = rect.yMin; z <= rect.yMax + 1e-4f; z += 0.1f)
                    {
                        var p = new Vector3(x, 0f, z);
                        if (!walk.Contains(p)) continue;
                        count++;
                        // 欄杆（靠海那一側、展望台、東端）：至少 0.3 公尺
                        bool onLookout = x > S.LookoutWestRailX && x < S.LookoutEastRailX;
                        if (x > S.RailingWestX - S.WallMargin && !onLookout)
                            Assert.LessOrEqual(z, S.RailingInnerZ - S.WallMargin + 1e-3f, $"({x:F1}, {z:F2}) 離欄杆太近");
                        if (onLookout)
                        {
                            Assert.LessOrEqual(z, S.LookoutRailInnerZ - S.WallMargin + 1e-3f, $"({x:F1}, {z:F2}) 離展望台的前欄杆太近");
                            if (z > S.RailingInnerZ)
                                Assert.That(x, Is.InRange(S.LookoutWestRailX + S.HandrailWidth / 2f + S.WallMargin - 1e-3f,
                                    S.LookoutEastRailX - S.HandrailWidth / 2f - S.WallMargin + 1e-3f), "展望台的兩側欄杆");
                        }
                        Assert.LessOrEqual(x, S.EndRailingX - S.HandrailWidth / 2f - S.WallMargin + 1e-3f, "東端的欄杆");
                        // 西端的沙地：離濱崖的頂至少 0.5 公尺；砂丘往東落下去的斜面不能走
                        Assert.LessOrEqual(z, S.ScarpZ - 0.5f, $"({x:F1}, {z:F2}) 離濱崖太近");
                        if (x < S.PromenadeWestX - 0.3f && z > S.RailingInnerZ) Assert.Less(x, S.PromenadeWestX - 0.35f, "砂丘的斜面");
                        // 地面是平的：每一點的地面高度都在 ±3 公分內
                        bool onDeck = x >= S.PromenadeWestX - 1e-3f;
                        if (!onDeck) Assert.AreEqual(0f, S.GroundHeight(x, z), 0.03f, $"沙地的 ({x:F1}, {z:F1}) 不是平的");
                    }
                }
            }
            Assert.Greater(count, 15000);
            foreach (S.Bench bench in S.Benches)
            {
                Rect blocked = bench.Blocked;
                Assert.IsFalse(walk.Contains(new Vector3(blocked.center.x, 0f, blocked.center.y)), bench.Name + " 的位置不能走");
            }
            // 走道的淨寬：步道 ≥ 2.5 公尺、入口的小路 ≥ 1.8 公尺、展望台 ≥ 2.5 公尺（都遠大於 0.9）
            Assert.GreaterOrEqual(S.RailingInnerZ - S.WallMargin - (S.PromenadeLandZ + S.EdgeMargin), 2.5f);
            Assert.GreaterOrEqual(2f * (S.EntryHalfWidth - S.WallMargin), 1.8f);
            Assert.GreaterOrEqual(S.LookoutEastRailX - S.LookoutWestRailX - S.HandrailWidth - 2f * S.WallMargin, 2.5f);
        }

        [Test]
        public void EveryActivity_IsReachableFromStart_WithinSixtyMeters()
        {
            RectWalkableArea walk = S.CreateWalkable();
            foreach ((string name, Vector3[] path) in new[] { ("boardwalk", S.PathToBoardwalk), ("sunset", S.PathToSunset), ("shells", S.PathToShells) })
            {
                Vector3 end = Walk(walk, path);
                Assert.Less(Vector3.Distance(end, path[path.Length - 1]), 0.02f, name);
                float length = S.PathLength(path);
                Assert.LessOrEqual(length, S.MaxPathToActivity, $"{name}：從 start 走 {length:F1} 公尺");
            }
            Assert.AreEqual(60f, S.MaxPathToActivity);
            // 兩個人的位置都在可走範圍裡；她的位置走得到（從玩家的位置走過去）
            foreach ((Vector3 player, Vector3 heroine) in new[] { (S.BoardwalkPlayer, S.BoardwalkHeroine), (S.SunsetPlayer, S.SunsetHeroine), (S.ShellsPlayer, S.ShellsHeroine) })
            {
                Assert.IsTrue(walk.Contains(player), $"玩家的位置 {player}");
                Assert.IsTrue(walk.Contains(heroine), $"她的位置 {heroine}");
                Assert.Less(Vector3.Distance(Walk(walk, new[] { player, heroine }), heroine), 0.02f);
            }
        }

        // ---- 活動點 ----

        [Test]
        public void Activities_PairsStandSideBySide_FacingWhatTheyLookAt_AndPhotoCamerasAreHighAndLevel()
        {
            BeachTimeOfDay time = BeachTimeOfDay.Sunset;
            var pairs = new[]
            {
                ("boardwalk", S.BoardwalkPlayer, S.BoardwalkHeroine, S.BoardwalkPhoto),
                ("sunset", S.SunsetPlayer, S.SunsetHeroine, S.SunsetPhoto),
                ("shells", S.ShellsPlayer, S.ShellsHeroine, S.ShellsPhoto),
            };
            foreach ((string id, Vector3 player, Vector3 heroine, Vector3 photo) in pairs)
            {
                float apart = Vector3.Distance(player, heroine);
                Assert.That(apart, Is.InRange(0.6f, 1.0f), $"{id}：兩個人相距 {apart:F2}");
                Assert.GreaterOrEqual(photo.y, 1.2f, $"{id}：拍照的鏡頭離地至少 1.2 公尺");
                Vector3 aim = new Vector3(heroine.x, 1.25f, heroine.z) - photo;
                float pitchUp = Mathf.Asin(aim.normalized.y) * Mathf.Rad2Deg;
                Assert.LessOrEqual(pitchUp, 10f, $"{id}：拍照的鏡頭不往上仰");
                float distance = new Vector2(aim.x, aim.z).magnitude;
                Assert.That(distance, Is.InRange(1.8f, 3.2f), $"{id}：鏡頭離她 {distance:F2} 公尺（拍得到上半身和背後的景）");
            }
            // 步道散步：面向西（步道延伸的方向），她在靠海那一側
            Assert.AreEqual(-90f, S.BoardwalkYaw, 1e-3f);
            Assert.Greater(S.BoardwalkHeroine.z, S.BoardwalkPlayer.z, "她在靠海那一側");
            Assert.Less(S.BoardwalkLookTarget.x, S.BoardwalkPlayer.x - 15f, "看的是步道往西延伸的那一頭");

            // 看夕陽：兩個人並肩、面向太陽，在展望台的前欄杆邊
            Vector3 sun = time.SunDirection;
            Vector3 mid = (S.SunsetPlayer + S.SunsetHeroine) / 2f;
            Vector3 toTarget = S.SunsetLookTarget(time) - (mid + Vector3.up * 1.45f);
            Assert.Less(Vector3.Angle(toTarget, sun), 0.5f, "看的東西就是太陽的方向");
            Vector3 across = S.SunsetHeroine - S.SunsetPlayer;
            Vector3 facing = new Vector3(sun.x, 0f, sun.z).normalized;
            Assert.Less(Mathf.Abs(Vector3.Dot(across.normalized, facing)), 0.05f, "並肩（兩個人的連線和看太陽的方向垂直）");
            foreach (Vector3 p in new[] { S.SunsetPlayer, S.SunsetHeroine })
            {
                float toRail = S.LookoutRailInnerZ - p.z;
                Assert.That(toRail, Is.InRange(S.WallMargin, 0.65f), $"離前欄杆 {toRail:F2} 公尺（手靠得到欄杆）");
                Assert.That(p.x, Is.InRange(S.LookoutXMin + 0.8f, S.LookoutXMax - 0.8f), "在展望台的中間");
            }
            // 撿貝殼：貝殼在兩個人前面 0.5–1.2 公尺，不在他們站的地方
            foreach (Vector3 p in new[] { S.ShellsPlayer, S.ShellsHeroine })
            {
                float d = Vector3.Distance(p, S.ShellsCenter);
                Assert.That(d, Is.InRange(0.5f, 1.2f), $"貝殼離站的位置 {d:F2}");
                foreach (S.Shell shell in S.Shells)
                    Assert.GreaterOrEqual(Vector3.Distance(p, shell.Position), 0.35f, $"{shell.Name} 在站的位置腳下");
            }
            Assert.AreEqual(9, S.Shells.Length);
            Assert.AreEqual(S.Shells.Length, S.Shells.Select(s => s.Name).Distinct().Count(), "貝殼的名稱不重複");
            Assert.IsTrue(S.Shells.All(s => s.Name.StartsWith("shell_")));
            Assert.AreEqual(3, S.Shells.Count(s => s.Kind == S.ShellKind.Sakura), "三個櫻花貝");
            foreach (S.Shell shell in S.Shells)
            {
                Assert.That(shell.Size, Is.InRange(0.015f, 0.07f), shell.Name + " 的大小");
                Assert.Less(shell.Position.z, S.PlateauWalkSeaZ, shell.Name + " 在走得到的沙上");
            }
        }

        [Test]
        public void PassengerSpots_AreFewAndAwayFromTheActivitiesAndTheWay()
        {
            Assert.That(S.PassengerSpots.Length, Is.InRange(6, 10));
            RectWalkableArea walk = S.CreateWalkable();
            var activityStands = new[] { S.BoardwalkPlayer, S.BoardwalkHeroine, S.SunsetPlayer, S.SunsetHeroine, S.ShellsPlayer, S.ShellsHeroine };
            foreach ((Vector3 position, float _, string what) in S.PassengerSpots)
            {
                foreach (Vector3 a in activityStands)
                    Assert.GreaterOrEqual(Vector3.Distance(position, a), 2.5f, $"{what} 離活動點太近");
                Assert.GreaterOrEqual(Vector3.Distance(position, S.ShellsCenter), 2.5f, what);
                // 不擋步道：站在步道上的人，旁邊還留著 1.8 公尺以上的走道
                if (position.x > S.PromenadeWestX && position.z > S.PromenadeLandZ)
                {
                    float free = Mathf.Max(position.z - 0.6f - (S.PromenadeLandZ + S.EdgeMargin), S.RailingInnerZ - S.WallMargin - (position.z + 0.6f));
                    Assert.GreaterOrEqual(free, 1.8f, $"{what} 擋住步道");
                }
                Assert.IsFalse(position.x > S.LookoutXMin && position.x < S.LookoutXMax && position.z > S.PromenadeSeaZ, $"{what} 在展望台上（那裡留給兩個人）");
            }
        }

        // ---- 地面、海岸線 ----

        [Test]
        public void Ground_ThePlateauIsFlat_TheScarpIsReal_AndTheShorelineIsStraight()
        {
            // 西端的沙地是平的（y = 0 ± 2 公分），前緣是 0.8 公尺的濱崖
            for (float x = S.PlateauWestX; x < S.PromenadeWestX; x += 0.5f)
            {
                for (float z = S.PlateauLandZ; z <= S.ScarpZ; z += 0.5f)
                    Assert.AreEqual(0f, S.GroundHeight(x, z), 0.02f, $"沙地 ({x}, {z})");
                if (x < S.PromenadeWestX - 1f)
                    Assert.Less(S.GroundHeight(x, S.ScarpFootZ), -S.ScarpHeight + 0.05f, $"x = {x} 的濱崖");
            }
            // 護岸前的沙灘比步道低、水邊在沙灘外面
            Assert.AreEqual(S.SeawallToeHeight, S.GroundHeight(0f, S.SeawallToeZ), 1e-3f);
            Assert.Less(S.GroundHeight(0f, 2f), S.DeckTop - 0.05f, "步道下面比床板低");
            // 海岸線大致是直的：相鄰 1 公尺的水邊位置差不到 0.6 公尺（浪才會平行地打上來）
            float previous = S.WaterlineZ(-60f);
            float min = previous, max = previous;
            for (float x = -59f; x <= 60f; x += 1f)
            {
                float w = S.WaterlineZ(x);
                Assert.Less(Mathf.Abs(w - previous), 0.6f, $"x = {x} 的水邊突然移了 {w - previous:F2} 公尺");
                previous = w;
                min = Mathf.Min(min, w);
                max = Mathf.Max(max, w);
            }
            Assert.Less(max - min, 3f, $"水邊從 {min:F1} 到 {max:F1}");
            Assert.That(min, Is.InRange(S.LookoutSeaZ + 8f, 30f), "水邊離展望台 8 公尺以上（看得到沙灘和浪）");
            Assert.Less(S.SeaLevel, S.SeawallToeHeight - 0.5f);
        }

        // ---- 查到的尺寸 ----

        [Test]
        public void Sizes_FollowTheSources()
        {
            Assert.AreEqual(1.10f, S.RailingHeight, 1e-4f, "防止跌落的柵高 1.1 m [R1][R2]");
            Assert.LessOrEqual(S.RailingHeight, 1.2f, "1.2 m 以下為宜 [R2]");
            Assert.That(S.PromenadeWidth, Is.InRange(3f, 4f), "步道寬 3–4 公尺（交辦）");
            Assert.That(S.PromenadeLength, Is.InRange(50f, 60f), "步道長 50–60 公尺（交辦）");
            Assert.AreEqual(0.12f, S.DeckBoardWidth, 1e-4f, "床板 20×120 [D1]");
            Assert.GreaterOrEqual(S.DeckBoardGap, 0.005f - 1e-5f, "板縫 5 mm 以上 [D2]");
            Assert.That(S.LampHeight, Is.InRange(4f, 10f), "燈柱 4–10 m [P1]");
            float[] xs = S.LampXs.OrderBy(x => x).ToArray();
            for (int i = 1; i < xs.Length; i++)
                Assert.LessOrEqual(xs[i] - xs[i - 1], S.LampHeight * 4f, "間隔不超過取付高度的 4 倍 [P1]");
            Assert.LessOrEqual(S.BalusterSpacing, 0.13f, "直欄的間隔");
            Assert.That(S.RealSunDiameter, Is.InRange(0.52f, 0.55f), "太陽的視直徑 [A1]");
            Assert.That(S.SunDiscDiameter, Is.InRange(S.RealSunDiameter, 2.2f * S.RealSunDiameter), "畫面上放大，不超過兩倍");
        }

        [Test]
        public void TimeOfDay_TheSunIsLowOverTheSea_AndTheParametersAreComplete()
        {
            BeachTimeOfDay t = BeachTimeOfDay.Sunset;
            Assert.That(t.SunElevation, Is.InRange(2f, 6f), "太陽在海平面上方不高的地方");
            Assert.GreaterOrEqual(t.LightElevation, t.SunElevation, "光的仰角不低於圓盤");
            Assert.LessOrEqual(t.LightElevation, 10f);
            Assert.That(Mathf.Abs(t.SunAzimuth), Is.LessThan(30f), "太陽在海的那一邊（從正對海的方向偏不到 30 度）");
            Vector3 sun = t.SunDirection;
            Assert.AreEqual(1f, sun.magnitude, 1e-4f);
            Assert.Greater(sun.z, 0.8f, "往海");
            Assert.Greater(t.SunLightColor.r, t.SunLightColor.b * 1.3f, "暖色的陽光");
            Assert.Greater(t.HorizonSun.r, t.HorizonSun.b * 1.5f, "太陽那一側的地平線是金橘色");
            Assert.Greater(t.Zenith.b, t.Zenith.r, "頭頂還是藍的");
            Assert.IsFalse(t.LampsOn, "太陽還沒下山，路燈還沒亮");
            Assert.Greater(t.FillIntensity, 0f, "逆光的臉要有補光");
        }

        // ---- 小工具 ----

        static Vector3 Walk(IWalkableArea area, IReadOnlyList<Vector3> waypoints)
        {
            Vector3 p = waypoints[0];
            Assert.IsTrue(area.Contains(p), $"起點 {p} 不在可走範圍內");
            for (int i = 1; i < waypoints.Count; i++)
            {
                Vector3 target = waypoints[i];
                for (int guard = 0; guard < 6000 && (target - p).sqrMagnitude > 1e-6f; guard++)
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
