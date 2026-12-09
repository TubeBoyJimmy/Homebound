using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using S = Homebound.Runtime.Locations.ArcadeSpec;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 電玩場所（地點 arcade）的規格：只測 <see cref="ArcadeSpec"/> 的數字——名稱照合約、尺寸在查到的範圍內、機台和家具互不重疊、
    /// 凳子照座位的規定、走道淨寬至少 1.2 公尺（兩個人並肩走得過去）、活動點和出生點的距離、背景人物不擋活動點。
    /// 實際建出來之後的檢查在 PlayMode 的 ArcadePlayTests。
    /// </summary>
    public class ArcadeSpecTests
    {
        [Test]
        public void Names_FollowTheContract()
        {
            Assert.AreEqual("arcade", S.LocationId);
            Assert.AreEqual("電玩場所", S.DisplayName);
            Assert.AreEqual("heroine_start", S.HeroineStartSpawnId);
            StringAssert.StartsWith("heroine_", S.HeroineStartSpawnId);
            CollectionAssert.AreEqual(new[] { "crane_game", "rhythm_game", "photo_booth" }, S.Activities.Select(a => a.Id), "活動點的 id（STORY-DATA.md 第 9 節，一個字都不能改）");
            CollectionAssert.AreEqual(new[] { "夾娃娃機", "音樂遊戲", "拍貼機" }, S.Activities.Select(a => a.Name));
            Assert.AreEqual("crane_claw", S.CraneClawName);
            Assert.AreEqual("crane_rail_x", S.CraneRailXName);
            Assert.AreEqual("crane_rail_z", S.CraneRailZName);
            Assert.AreEqual("crane_prizes", S.CranePrizesName);
        }

        [Test]
        public void Room_IsAbout14By18_WithAnOrdinaryCeiling()
        {
            Assert.That(S.Width, Is.InRange(13f, 15f), "店面寬約 14 公尺（交辦）");
            Assert.That(S.Depth, Is.InRange(17f, 19f), "店面深約 18 公尺（交辦）");
            Assert.That(S.CeilingHeight, Is.InRange(2.6f, 3.6f));
            Assert.GreaterOrEqual(S.DoorWidth, 1.4f, "店門要放得下「離開」的按壓目標（寬 1.4）");
            Assert.LessOrEqual(S.BackWallZ, S.Depth - 3f, "後場留在北邊");
        }

        // ---- 機台的尺寸 ----

        [Test]
        public void CraneMachines_TenInTwoRows_SizedLikeRealOnes()
        {
            Assert.AreEqual(10, S.Cranes.Length, "兩排、共十台");
            Assert.AreEqual(5, S.Cranes.Count(c => c.Row == 0));
            Assert.AreEqual(5, S.Cranes.Count(c => c.Row == 1));
            Assert.AreEqual(1, S.Cranes.Count(c => c.IsActivity), "活動點只有一台");
            // 一人台的範圍：CLENA3 Jack W850×D920×H1,450 到 クレナグラン W1,305×D1,346×H2,185 [C1][C2]
            Assert.That(S.CraneWidth, Is.InRange(0.85f, 1.31f));
            Assert.That(S.CraneDepth, Is.InRange(0.92f, 1.35f));
            Assert.That(S.CraneHeight, Is.InRange(1.45f, 2.19f));
            Assert.Less(S.CraneBaseTop, S.CraneBedHeight);
            Assert.Less(S.CraneBedHeight + 0.30f, S.CraneClawRestY, "爪子平常吊在獎品上方");
            Assert.Less(S.CraneClawRestY, S.CraneGantryY);
            Assert.Greater(S.CraneClawLowestY, S.CraneBedHeight, "爪子放到最低也碰不到獎品台");
            Assert.GreaterOrEqual(S.CranePitch, S.CraneWidth, "相鄰兩台不重疊");
            // 爪子的範圍在玻璃櫃裡面；平常停在洞的正上方
            Assert.Greater(S.CraneTravelXMin, -S.CraneWidth / 2f + 0.05f);
            Assert.Less(S.CraneTravelXMax, S.CraneWidth / 2f - 0.05f);
            Assert.Greater(S.CraneTravelZMin, 0.05f);
            Assert.Less(S.CraneTravelZMax, S.CraneDepth - 0.10f);
            Assert.IsTrue(S.CraneHole.Contains(S.CraneClawHome), "爪子平常停在洞的正上方");
            Assert.That(S.CraneClawHome.x, Is.InRange(S.CraneTravelXMin, S.CraneTravelXMax));
            Assert.That(S.CraneClawHome.y, Is.InRange(S.CraneTravelZMin, S.CraneTravelZMax));
            // 活動點那一台的獎品都不壓到洞
            foreach ((string kind, Vector3 p, Vector3 radii, float _, float _, ArcadeMaterials.Hue _) in ArcadeCranes.ActivityPrizes)
                Assert.IsTrue(ArcadeCranes.ClearOfHole(new Vector2(p.x, p.z), Mathf.Max(radii.x, radii.z)), $"{kind} {p} 壓到洞");
        }

        [Test]
        public void RhythmMachines_ThreeTwoPlayerCabinets_With100mmButtons()
        {
            Assert.AreEqual(3, S.RhythmCenterX.Length);
            // 太鼓的雙人機台 H1,960×W1,270×D960 [T1]
            Assert.AreEqual(1.27f, S.RhythmWidth, 0.05f);
            Assert.AreEqual(0.96f, S.RhythmDepth, 0.01f);
            Assert.AreEqual(1.96f, S.RhythmHeight, 0.01f);
            Assert.AreEqual(0.100f, S.RhythmButtonDiameter, 1e-4f, "直徑 100 mm 的圓頂按鈕 [P1]");
            Assert.AreEqual(5, S.RhythmButtonsPerPlayer);
            Assert.AreEqual(15f, S.RhythmScreenTilt, 1e-3f, "螢幕往後仰 15 度 [P1]");
            float setWidth = (S.RhythmButtonsPerPlayer - 1) * S.RhythmButtonPitch + S.RhythmButtonDiameter;
            Assert.Less(setWidth, 2f * S.RhythmPlayerOffsetX, "兩組按鈕不重疊");
            Assert.LessOrEqual(S.RhythmPlayerOffsetX + setWidth / 2f, S.RhythmWidth / 2f, "按鈕在面板裡");
            for (int i = 1; i < S.RhythmCenterX.Length; i++)
                Assert.GreaterOrEqual(S.RhythmCenterX[i] - S.RhythmCenterX[i - 1], S.RhythmWidth, "相鄰的機台不重疊");
        }

        [Test]
        public void PhotoBooths_TwoMachines_SizedLikeARealPurikura()
        {
            Assert.AreEqual(2, S.Booths.Length);
            Assert.AreEqual(1, S.Booths.Count(b => b.IsActivity));
            // MAT-757Ls W1,800×D3,000×H2,300 [S1]
            Assert.AreEqual(1.80f, S.PhotoBoothWidth, 1e-3f);
            Assert.AreEqual(3.00f, S.PhotoBoothDepth, 1e-3f);
            Assert.AreEqual(2.30f, S.PhotoBoothHeight, 1e-3f);
            Assert.AreEqual(S.PhotoBoothDepth, S.PhotoBackdropThickness + S.PhotoShootDepth + S.PhotoCameraUnitDepth + S.PhotoEditDepth, 1e-4f, "四段加起來就是機台的深度");
            Assert.Greater(S.PhotoEditDepth, 0.5f);
            Assert.GreaterOrEqual(S.PhotoEntranceTo - S.PhotoEntranceFrom, 0.9f, "入口寬");
            Assert.GreaterOrEqual(S.PhotoLensHeight, ActivitySpot.MinPhotoCameraHeight, "鏡頭至少 1.2 公尺高");
            Assert.That(S.PhotoStandFromBackdrop, Is.InRange(0.4f, S.PhotoShootDepth - 0.5f), "兩個人站在背景板和鏡頭之間");
            Assert.AreEqual(1.40f, S.AlleyXMax - S.AlleyXMin, 1e-3f, "兩台中間的小走道 1.4 公尺");
        }

        // ---- 凳子（座位） ----

        [Test]
        public void Stools_FollowTheSeatRules()
        {
            Assert.AreEqual(TrainCarSpec.SeatSurfaceHeight, S.StoolSeatHeight, 1e-6f, "座面高 = 電車長椅（她的坐姿照這個調）");
            Assert.That(S.StoolSeatSize, Is.InRange(0.40f, 0.46f), "座墊深 0.40–0.46");
            float half = S.StoolSeatSize / 2f;
            Assert.AreEqual(half - 0.13f, S.StoolHipsBackOffset, 1e-5f, "hipsBackOffset = 座墊深 ÷ 2 − 0.13");
            Assert.LessOrEqual(S.StoolHipsBackOffset, 0.332f - half + 1e-5f, "膝蓋在座墊前緣前面至少 3 公分");
            Assert.GreaterOrEqual(-S.StoolHipsBackOffset + 0.362f, half + 0.03f - 1e-5f, "膝蓋的規則（大腿 0.362）");
            Assert.Greater(S.StoolBaseInset, 0f, "底座往內縮（前緣下面沒有更突出的東西）");
            Assert.Greater(S.StoolStandForward, half + S.FurnitureClearance, "站起來的位置在凳子的範圍外");
            Assert.That(S.Stools.Length, Is.InRange(4, 8), "休息用的幾張凳子");
        }

        // ---- 佔地、可走範圍 ----

        [Test]
        public void Obstacles_DoNotOverlap_AndStayInsideTheRoom()
        {
            S.Footprint[] all = S.Obstacles;
            var room = Rect.MinMaxRect(-S.HalfWidth - 1e-3f, -1e-3f, S.HalfWidth + 1e-3f, S.Depth + 1e-3f);
            foreach (S.Footprint f in all)
            {
                Assert.IsTrue(room.Contains(new Vector2(f.XMin, f.ZMin)) && room.Contains(new Vector2(f.XMax, f.ZMax)), $"{f.Name} 超出店面");
                Assert.Greater(f.Height, 0.2f, f.Name);
            }
            for (int i = 0; i < all.Length; i++)
                for (int j = i + 1; j < all.Length; j++)
                {
                    // 櫃檯（整塊）包住了靠牆的景品架，這一組本來就重疊
                    if ((all[i].Name == "櫃檯" && all[j].Name == "景品架") || (all[i].Name == "景品架" && all[j].Name == "櫃檯")) continue;
                    Assert.IsFalse(all[i].Overlaps(all[j]), $"{all[i].Name} 和 {all[j].Name} 重疊");
                }
            foreach (S.BoothSlot b in S.Booths)
                foreach (S.Footprint f in all)
                    Assert.IsFalse(f.Overlaps(new S.Footprint("拍貼機", b.XMin, b.XMax, b.ZMin, b.ZMax, 2.3f)), $"{f.Name} 和拍貼機重疊");
            Assert.LessOrEqual(S.Booths.Max(b => b.ZMax), S.Depth, "拍貼機在北牆裡面");
            Assert.GreaterOrEqual(S.Booths.Min(b => b.XMin), S.BackWallEastX - 1e-3f, "拍貼機不壓到後場的隔牆");
        }

        /// <summary>
        /// 交辦：走道淨寬至少 1.2 公尺（讓兩個人並肩走）。可走範圍已經從實心的東西往內縮了 0.15，所以「淨寬 1.2」＝可走範圍裡寬 0.9 的帶子：
        /// 從 start 出發、只走「周圍 0.45 公尺都走得到」的點，要到得了夾娃娃機和音樂遊戲的活動點，以及拍貼機的入口前面（入口本身是一扇門，寬 1.0）。
        /// 另外直接量幾條主要走道的淨寬。
        /// </summary>
        [Test]
        public void Aisles_AreAtLeast1Point2MetersClear_FromStartToEveryActivity()
        {
            float craneAisle = 2f * (S.CraneRowFrontX - S.CranePanelProtrusion);
            float westAisle = (-S.CraneRowFrontX - S.CraneDepth) - S.CounterFrontX;
            float eastAisle = S.AirHockeyArea.xMin - (S.CraneRowFrontX + S.CraneDepth);
            float hockeyToWall = S.HalfWidth - S.AirHockeyArea.xMax;
            float alley = S.AlleyXMax - S.AlleyXMin;
            Debug.Log($"電玩場所的走道淨寬：夾娃娃機中間 {craneAisle:F2}、西側 {westAisle:F2}、東側 {eastAisle:F2}、空氣曲棍球台到東牆 {hockeyToWall:F2}、拍貼機的小走道 {alley:F2} m");
            foreach ((string name, float width) in new[] { ("夾娃娃機中間", craneAisle), ("西側", westAisle), ("東側", eastAisle), ("曲棍球台到東牆", hockeyToWall), ("拍貼機的小走道", alley) })
                Assert.GreaterOrEqual(width, 1.2f - 1e-4f, $"{name}的走道淨寬 {width:F2} m");

            RectWalkableArea area = S.CreateWalkable();
            const float step = 0.1f, clearance = 0.45f;
            System.Func<Vector3, bool> wide = p =>
            {
                if (!area.Contains(p)) return false;
                for (int k = 0; k < 12; k++)
                {
                    float a = k * Mathf.PI / 6f;
                    if (!area.Contains(p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * clearance)) return false;
                }
                return true;
            };
            HashSet<(int, int)> reached = Flood(wide, S.StartSpot + Vector3.forward * 0.5f, step);
            // 每個活動點：淨寬 1.2 的走道走得到它旁邊 0.8 公尺以內（站的位置本身貼著機台，周圍當然沒有 0.45 的空間）
            Vector3[] targets = { S.CraneActivity.Player, S.RhythmActivity.Player, new Vector3((S.AlleyXMin + S.AlleyXMax) / 2f, 0f, S.ActivityBooth.Origin.z + 0.8f) };
            foreach (Vector3 t in targets)
                Assert.IsTrue(reached.Any(c => Vector3.Distance(new Vector3(c.Item1 * step, 0f, c.Item2 * step), t) <= 0.8f), $"從 start 走淨寬 1.2 公尺的走道到不了 {t} 旁邊");
        }

        [Test]
        public void SpawnsActivitiesAndPassengers_AreWhereTheContractSays()
        {
            RectWalkableArea area = S.CreateWalkable();
            Assert.IsTrue(area.Contains(S.StartSpot));
            Assert.IsTrue(area.Contains(S.HeroineStartSpot));
            float apart = Vector3.Distance(S.StartSpot, S.HeroineStartSpot);
            Assert.That(apart, Is.InRange(0.7f, 0.9f), "她的出生點在 start 旁邊 0.7–0.9 公尺（並肩）");
            Assert.AreEqual(S.StartYaw, S.HeroineStartYaw, 1e-3f, "面向同一邊");
            Assert.AreEqual(0f, Vector3.Dot(S.HeroineStartSpot - S.StartSpot, Quaternion.Euler(0f, S.StartYaw, 0f) * Vector3.forward), 1e-3f, "並肩（不是一前一後）");
            // 「離開」的按壓目標（start 正後方 1.0、高 1.2）在店門的位置，可走範圍進不去
            Vector3 exit = S.ExitCenter;
            Assert.AreEqual(0f, exit.z, 1e-3f, "start 正後方 1.0 公尺就是門面");
            Assert.That(exit.x, Is.InRange(S.DoorLeftX, S.DoorRightX));
            for (float x = exit.x - S.ExitSize.x / 2f; x <= exit.x + S.ExitSize.x / 2f; x += 0.1f)
                Assert.IsFalse(area.Contains(new Vector3(x, 0f, exit.z + S.ExitSize.z / 2f + 0.10f)), "鏡頭不能進到「離開」的範圍裡");

            foreach (S.ActivityLayout a in S.Activities)
            {
                Assert.IsTrue(area.Contains(a.Player), $"{a.Id}：玩家的位置在可走範圍內");
                Assert.IsTrue(area.Contains(a.Heroine), $"{a.Id}：她的位置在可走範圍內");
                float d = Vector3.Distance(a.Player, a.Heroine);
                Assert.That(d, Is.InRange(CharacterPresence.DefaultKeepOutRadius + 0.10f, 1.2f), $"{a.Id}：兩個人相距 {d:F2}（她走路的範圍 0.6 之外、並肩）");
                Assert.GreaterOrEqual(a.PhotoCamera.y, ActivitySpot.MinPhotoCameraHeight);
                Vector3 toLook = a.LookTarget - a.Player;
                toLook.y = 0f;
                Assert.Greater(Vector3.Dot(Quaternion.Euler(0f, a.PlayerYaw, 0f) * Vector3.forward, toLook.normalized), 0.5f, $"{a.Id}：玩家面向要看的東西");
                float length = PathLength(a.Id == S.CraneActivityId ? S.PathToCrane : a.Id == S.RhythmActivityId ? S.PathToRhythm : S.PathToPhoto);
                Debug.Log($"電玩場所：start 到 {a.Id} 的路線約 {length:F1} 公尺");
                Assert.LessOrEqual(length, 60f, $"{a.Id}：從 start 走過去不超過 60 公尺");
            }

            Assert.That(S.StandingSpots.Length, Is.InRange(8, 16), "站著的背景人物位置");
            foreach ((Vector3 p, float _, string what) in S.StandingSpots)
            {
                Assert.IsTrue(area.Contains(p), $"{what} {p} 在可走範圍裡（站在機台前面）");
                Assert.GreaterOrEqual(Vector3.Distance(p, S.HeroineStartSpot), PassengerCrowd.HeroineClearance, $"{what} 離她的出生點太近");
                Assert.GreaterOrEqual(Vector3.Distance(p, S.StartSpot), PassengerCrowd.PlayerStartClearance, $"{what} 離 start 太近");
                foreach (S.ActivityLayout a in S.Activities)
                {
                    Assert.GreaterOrEqual(Vector3.Distance(p, a.Player), 1.0f, $"{what} 擋到 {a.Id} 玩家的位置");
                    Assert.GreaterOrEqual(Vector3.Distance(p, a.Heroine), 1.0f, $"{what} 擋到 {a.Id} 她的位置");
                    Assert.GreaterOrEqual(Vector3.Distance(p, new Vector3(a.PhotoCamera.x, 0f, a.PhotoCamera.z)), 0.5f, $"{what} 站在 {a.Id} 拍照的鏡頭上");
                }
            }
            for (int i = 0; i < S.Stools.Length; i++)
            {
                Vector3 c = S.Stools[i].center;
                Vector3 stand = c + Quaternion.Euler(0f, S.Stools[i].yaw, 0f) * Vector3.forward * S.StoolStandForward;
                Assert.IsTrue(area.Contains(stand), $"凳子 {c} 站起來的位置在可走範圍裡");
                Assert.GreaterOrEqual(Vector3.Distance(c, S.HeroineStartSpot), PassengerCrowd.HeroineClearance);
            }
        }

        [Test]
        public void Budget_Constants()
        {
            Assert.AreEqual(12, S.MaxRealtimeLights);
            Assert.AreEqual(2, S.MaxShadowLights);
        }

        // ---- 小工具 ----

        static float PathLength(IReadOnlyList<Vector3> path)
        {
            float total = 0f;
            for (int i = 1; i < path.Count; i++) total += Vector3.Distance(path[i - 1], path[i]);
            return total;
        }

        static (int, int) Cell(Vector3 p, float step) => (Mathf.RoundToInt(p.x / step), Mathf.RoundToInt(p.z / step));

        static HashSet<(int, int)> Flood(System.Func<Vector3, bool> ok, Vector3 start, float step)
        {
            var visited = new HashSet<(int, int)>();
            var queue = new Queue<(int, int)>();
            (int, int) first = Cell(start, step);
            Assert.IsTrue(ok(new Vector3(first.Item1 * step, 0f, first.Item2 * step)), $"起點 {start} 的周圍不夠寬");
            visited.Add(first);
            queue.Enqueue(first);
            while (queue.Count > 0)
            {
                (int x, int z) = queue.Dequeue();
                foreach ((int dx, int dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    (int, int) next = (x + dx, z + dz);
                    if (visited.Contains(next) || !ok(new Vector3(next.Item1 * step, 0f, next.Item2 * step))) continue;
                    visited.Add(next);
                    queue.Enqueue(next);
                }
            }
            return visited;
        }
    }
}
