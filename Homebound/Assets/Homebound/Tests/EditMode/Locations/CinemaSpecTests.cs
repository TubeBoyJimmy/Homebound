using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using S = Homebound.Runtime.Locations.CinemaSpec;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 電影院（地點 cinema）的規格：只測 <see cref="CinemaSpec"/> 的數字——介面的名稱、房間和銀幕的尺寸、座位的高度和深度（她的坐姿）、
    /// 排的間距和排間通道、走道寬、約會的座位和 heroine_row 的距離、平面地板的視線（坐著的人頭頂 1.25 m 不擋銀幕下緣）、
    /// 可走範圍和座位、舞台、牆保持距離、出入口和「離開」的按壓目標、站著的人的位置。
    /// 實際建出來之後的檢查（碰撞體、準心、亮度、銀幕的畫面）在 PlayMode 的 CinemaPlayTests。
    /// </summary>
    public class CinemaSpecTests
    {
        // ---- 介面（合約） ----

        [Test]
        public void Contract_NamesAndIds_AreExactlyAsAgreed()
        {
            Assert.AreEqual("cinema", S.LocationId);
            Assert.AreEqual("電影院", S.DisplayName);
            Assert.AreEqual("date_seat_heroine", S.HeroineDateSeatName);
            Assert.AreEqual("date_seat_player", S.PlayerDateSeatName);
            Assert.AreEqual("heroine_row", S.HeroineRowSpawnId);
            Assert.IsTrue(S.HeroineRowSpawnId.StartsWith("heroine_"));
            Assert.IsTrue(S.HeroineAisleSpawnId.StartsWith("heroine_"), "第二個出生點也是 heroine_ 開頭（乘客系統才會讓它周圍的座位空著）");
            Assert.AreNotEqual(S.HeroineRowSpawnId, S.HeroineAisleSpawnId);
            Assert.AreEqual("座位", S.SeatObjectName);
            Assert.AreEqual("start", LocationRoot.DefaultSpawnId);
        }

        // ---- 房間、銀幕 ----

        [Test]
        public void Room_AndScreen_AreSizedForASmallFlatFloorTheatre()
        {
            Assert.That(S.Width, Is.InRange(7.0f, 10.0f), "寬（交辦的參考約 9 m）");
            Assert.That(S.Depth, Is.InRange(10.0f, 12.5f), "深（交辦的參考約 11 m）");
            Assert.That(S.CeilingHeight, Is.InRange(4.0f, 5.0f), "高（交辦的參考約 4.5 m）");
            Assert.GreaterOrEqual(S.ScreenBottom, 1.4f, "銀幕下緣離地至少 1.4 m（交辦）");
            Assert.GreaterOrEqual(S.ScreenBottom, S.MinimumScreenBottom, $"平面地板：銀幕下緣至少 {S.MinimumScreenBottom:F3} m，最後一排才看得到下緣");
            Assert.AreEqual(S.ScreenAspect, S.ScreenWidth / S.ScreenHeight, 1e-4f);
            Assert.Less(S.ScreenTop, S.ValanceBottom, "上方的橫幕不蓋到銀幕");
            Assert.Less(S.ValanceBottom, S.CeilingHeight);
            Assert.Less(S.ScreenWidth / 2f + S.MaskingWidth, S.CurtainInnerX, "兩側的布幔不蓋到銀幕和遮幕");
            Assert.Less(S.CurtainInnerX, S.SideWallInner);
            Assert.Greater(S.ScreenZ, S.StageFrontZ, "銀幕在舞台上方");
            Assert.Less(S.ScreenZ, S.Depth);
            // 看銀幕的角度：最後一排約 30–40°、最前排不超過 70°
            float back = 2f * Mathf.Atan(S.ScreenWidth / 2f / (S.ScreenZ - S.BackRowZ)) * Mathf.Rad2Deg;
            float front = 2f * Mathf.Atan(S.ScreenWidth / 2f / (S.ScreenZ - S.RowZ(S.FrontRow))) * Mathf.Rad2Deg;
            Assert.That(back, Is.InRange(28f, 42f), $"最後一排看銀幕的水平角 {back:F1}°");
            Assert.Less(front, 70f, $"最前排看銀幕的水平角 {front:F1}°");
        }

        // ---- 座位 ----

        [Test]
        public void Seats_FiveRowsOfSeven_AllAtTheTrainBenchHeight_AndHerKneesClearTheFrontEdge()
        {
            Assert.That(S.RowCount, Is.InRange(4, 5), "4–5 排（交辦）");
            Assert.That(S.SeatsPerRow, Is.InRange(6, 8), "每排 6–8 個（交辦）");
            Assert.That(S.Seats.Length, Is.InRange(24, 36), "一共 24–36 個座位（交辦，含約會的兩個）");
            Assert.AreEqual(S.RowCount * S.SeatsPerRow, S.Seats.Length);
            Assert.AreEqual(TrainCarSpec.SeatSurfaceHeight, S.SeatHeight, 1e-6f, "座面高 = 電車長椅的座面高");
            Assert.AreEqual(0.46f, S.SeatHeight, 1e-6f);
            Assert.That(S.CushionDepth, Is.InRange(0.40f, 0.46f), "座墊深 0.40–0.46");
            Assert.That(S.SeatSpacing, Is.InRange(0.55f, 0.60f), "每個座位寬約 0.55–0.60（交辦）");
            // 有椅背：hipsBackOffset = 深 ÷ 2 − 0.13；而且 ≤ 0.332 − 深 ÷ 2（膝蓋在座墊前緣前面至少 3 公分）
            Assert.AreEqual(S.CushionDepth / 2f - 0.13f, S.HipsBackOffset, 1e-5f);
            Assert.LessOrEqual(S.HipsBackOffset, 0.332f - S.CushionDepth / 2f + 1e-5f, "hipsBackOffset ≤ 0.332 − 座墊深 ÷ 2");
            Assert.GreaterOrEqual(S.KneeAheadOfFrontEdge, 0.03f - 1e-5f, $"膝蓋在座墊前緣前面 {S.KneeAheadOfFrontEdge * 100f:F1} 公分");
            Assert.Less(S.BackrestTop, S.SeatHeight + S.SeatedEyeAboveSeat - 0.2f, "椅背比坐著的眼睛低很多（不擋後面的人）");
            Assert.Less(S.ArmrestSetback, S.CushionDepth / 2f, "扶手在座墊的範圍裡");
            Assert.Greater(S.ArmrestSetback, 0f, "扶手的前端比座墊前緣往後縮");
            foreach (S.Seat seat in S.Seats)
            {
                Assert.AreEqual(S.SeatHeight, seat.CushionCenter.y + S.CushionThickness / 2f, 1e-5f, $"{seat.Name} {seat.Center} 的座面高");
                Assert.Greater(Vector3.Dot(seat.Facing, Vector3.forward), 0.999f, $"{seat.Name} 面向銀幕（+Z）");
                float knee = Vector3.Dot(seat.HipsPoint - seat.CushionCenter, seat.Facing) + S.ThighLength;
                Assert.GreaterOrEqual(knee, S.CushionDepth / 2f + 0.03f - 1e-5f, $"{seat.Name}：膝蓋要在座墊前緣前面至少 3 公分");
            }
            // 同一排相鄰兩個座位的中心距離
            foreach (S.Seat seat in S.Seats.Where(s => s.Index > 0))
            {
                S.Seat left = S.Seats.Single(s => s.Row == seat.Row && s.Index == seat.Index - 1);
                Assert.AreEqual(S.SeatSpacing, seat.Center.x - left.Center.x, 1e-4f);
            }
        }

        [Test]
        public void Rows_PitchAndLegRoom_AndTheFireCodeMinimums()
        {
            Assert.That(S.RowPitch, Is.InRange(1.15f, 1.25f), "排的間距 1.15–1.25（交辦）");
            Assert.GreaterOrEqual(S.LegRoomWidth, 0.65f, $"排間的通道淨寬 {S.LegRoomWidth:F3} m（交辦：至少 0.65）");
            for (int row = 1; row < S.RowCount; row++)
                Assert.AreEqual(S.RowPitch, S.RowZ(row - 1) - S.RowZ(row), 1e-4f, "排的間距一樣");
            // 條例的最低限度（[F1]：椅背間隔 80 cm、椅席間隔 35 cm、座位寬 40–42 cm）
            Assert.GreaterOrEqual(S.RowPitch, 0.80f);
            Assert.GreaterOrEqual(S.LegRoomWidth, 0.35f);
            Assert.GreaterOrEqual(S.CushionWidth, 0.42f);
            // 椅背的最後面在座位中心後面多遠：照椅背的仰角、厚度算（和建出來的碰撞體一樣）
            float tilt = S.BackrestTiltDegrees * Mathf.Deg2Rad;
            Assert.AreEqual(S.CushionDepth / 2f + S.BackrestLength * Mathf.Sin(tilt) + S.BackrestThickness * Mathf.Cos(tilt), S.RearOverhang, 1e-5f);
            Assert.That(S.BackrestTiltDegrees, Is.InRange(3f, 15f));
            // 站起來的位置在排間通道的正中間（可走的那一條裡）
            for (int row = 0; row < S.RowCount; row++)
            {
                (float zMin, float zMax) = S.RowAisle(row);
                float stand = S.RowZ(row) + S.StandForward;
                Assert.Greater(zMax - zMin, 0.30f, $"第 {row} 排前面可走的那一條至少 0.30 m 寬");
                Assert.That(stand, Is.InRange(zMin, zMax), $"第 {row} 排站起來的位置在可走的那一條裡");
            }
        }

        [Test]
        public void Aisles_SideAislesAndCrossAisles_AreWideEnough()
        {
            Assert.GreaterOrEqual(S.SideAisleWidth, 0.9f, $"兩側走道的淨寬 {S.SideAisleWidth:F2} m（交辦：至少 0.9）");
            Assert.GreaterOrEqual(S.RearAisleWidth, 1.2f, $"最後一排後面的橫走道 {S.RearAisleWidth:F2} m（交辦：至少 1.2）");
            Assert.GreaterOrEqual(S.FrontAisleWidth, 0.9f, $"最前排前面的橫走道 {S.FrontAisleWidth:F2} m");
            Assert.AreEqual(S.SeatsPerRow * S.SeatSpacing / 2f + S.ArmrestWidth / 2f, S.BlockHalfWidth, 1e-5f);
            Assert.LessOrEqual(S.BlockHalfWidth + 0.9f, S.SideWallInner);
            // 後面的橫走道：從後牆到最後一排椅背的最後面
            Assert.AreEqual(S.RearAisleWidth, S.BackRowZ - S.RearOverhang, 1e-5f);
        }

        // ---- 約會的座位、heroine_row ----

        [Test]
        public void DateSeats_AreSideBySide_AtTheAisleEndOfTheBackRow_AndHeroineRowIsRightBehindThem()
        {
            Assert.AreEqual(1, S.Seats.Count(s => s.Name == S.HeroineDateSeatName));
            Assert.AreEqual(1, S.Seats.Count(s => s.Name == S.PlayerDateSeatName));
            S.Seat her = S.HeroineDateSeat, player = S.PlayerDateSeat;
            Assert.AreEqual(S.BackRow, her.Row, "最後一排");
            Assert.AreEqual(S.BackRow, player.Row, "最後一排");
            Assert.AreEqual(S.SeatsPerRow - 1, player.Index, "date_seat_player 是靠（東側）走道的那一個");
            Assert.AreEqual(player.Index - 1, her.Index, "date_seat_heroine 在它旁邊（往裡面）");
            float spacing = Vector3.Distance(her.SitPosition, player.SitPosition);
            Assert.That(spacing, Is.InRange(0.55f, 0.62f), $"兩個座位中心相距 {spacing:F3} m");
            Assert.Greater(Vector3.Dot(her.Facing, player.Facing), 0.98f, "朝向相同");
            Assert.AreEqual(S.BackRowZ, S.Seats.Min(s => s.Center.z), 1e-5f, "後面沒有別的座位");

            Vector3 row = S.HeroineRowSpot;
            Assert.Less(row.z, her.SitPosition.z - S.RearOverhang, "heroine_row 在椅背的後面");
            Assert.That(row.x, Is.InRange(her.SitPosition.x, player.SitPosition.x), "heroine_row 在兩個座位的正後方");
            Assert.That(row.z, Is.InRange(S.RearWallMargin, S.RearAisleWidth - S.FurnitureClearance), "heroine_row 在後面的橫走道上");
            Assert.AreEqual(0f, S.HeroineRowYaw, 1e-4f, "heroine_row 面向銀幕");
            float toHer = Vector3.Distance(her.SitPosition, row), toPlayer = Vector3.Distance(player.SitPosition, row);
            Assert.LessOrEqual(toHer, 1.0f, $"date_seat_heroine 離 heroine_row {toHer:F3} m");
            Assert.LessOrEqual(toPlayer, 1.0f, $"date_seat_player 離 heroine_row {toPlayer:F3} m");
            // 背景觀眾的系統不會把人放在 heroine_* 1.2 m 內的座位：剛好是約會的兩個
            string[] reserved = S.Seats.Where(s => Vector3.Distance(s.SitPosition, row) < PassengerCrowd.HeroineClearance).Select(s => s.Name).ToArray();
            CollectionAssert.AreEquivalent(new[] { S.HeroineDateSeatName, S.PlayerDateSeatName }, reserved);
            // 她站在那裡（走路範圍半徑 0.6 m）時，玩家的座位和站起來的位置都在範圍外
            Assert.Greater(Vector3.Distance(player.SitPosition, row), 0.6f);
            Assert.Greater(Vector3.Distance(player.StandPosition, row), 0.6f);
        }

        /// <summary>
        /// heroine_aisle（第二個 heroine_* 出生點）讓約會座位正前方的兩個座位空著：所有 heroine_* 出生點 1.2 m 內的座位，
        /// 剛好是約會的兩個和它們正前方（第 3 排東端）的兩個；heroine_aisle 在東側走道上，不擋從 start 到約會座位的路。
        /// </summary>
        [Test]
        public void HeroineAisle_KeepsTheTwoSeatsRightInFrontOfTheDateSeatsFree()
        {
            Vector3 aisle = S.HeroineAisleSpot;
            RectWalkableArea area = S.CreateWalkable();
            Assert.IsTrue(area.Contains(aisle), "heroine_aisle 在可走範圍內");
            Assert.Greater(aisle.x, S.BlockHalfWidth, "在東側走道上");
            var spawns = new[] { S.HeroineRowSpot, aisle };
            var reserved = S.Seats.Where(seat => spawns.Any(p => Vector3.Distance(seat.SitPosition, p) < PassengerCrowd.HeroineClearance)).ToList();
            Assert.AreEqual(4, reserved.Count, string.Join("、", reserved.Select(r => $"第 {r.Row} 排第 {r.Index} 個")));
            Assert.IsTrue(reserved.Any(r => r.Name == S.HeroineDateSeatName));
            Assert.IsTrue(reserved.Any(r => r.Name == S.PlayerDateSeatName));
            foreach (int index in new[] { S.HeroineDateSeatIndex, S.PlayerDateSeatIndex })
                Assert.IsTrue(reserved.Any(r => r.Row == S.BackRow - 1 && r.Index == index), $"約會座位正前方（第 {S.BackRow - 1} 排第 {index} 個）空著");
            // 離邊界有一點餘裕（乘客系統用 1.2 m 判斷）
            foreach (S.Seat seat in S.Seats)
            {
                float d = Vector3.Distance(seat.SitPosition, aisle);
                Assert.IsTrue(d < 1.15f || d > 1.25f, $"第 {seat.Row} 排第 {seat.Index} 個離 heroine_aisle {d:F3} m，太接近 1.2 m 的邊界");
            }
            // 不擋從 start 到 date_seat_player 的路線（她站著的範圍 0.6 m）
            Vector3[] path = S.PathToPlayerSeat;
            for (int i = 1; i < path.Length; i++)
                for (int k = 0; k <= 20; k++)
                    Assert.Greater(Vector3.Distance(Vector3.Lerp(path[i - 1], path[i], k / 20f), aisle), 0.6f, "heroine_aisle 擋在 start 到約會座位的路上");
        }

        /// <summary>
        /// 平面地板的視線：從兩個約會座位坐著的眼睛（座面上方 0.75 m）到銀幕下緣（左、中、右）和四個角，
        /// 經過前面每一個座位的座墊上方時都高過 1.25 m（坐著的人頭頂），也高過椅背。
        /// </summary>
        [Test]
        public void SeatedHeadsInFront_DoNotBlockTheScreenFromTheDateSeats()
        {
            var targets = new List<Vector3>();
            for (int k = 0; k <= 8; k++)
                targets.Add(new Vector3(Mathf.Lerp(-S.ScreenWidth / 2f, S.ScreenWidth / 2f, k / 8f), S.ScreenBottom, S.ScreenZ));
            targets.Add(new Vector3(-S.ScreenWidth / 2f, S.ScreenTop, S.ScreenZ));
            targets.Add(new Vector3(S.ScreenWidth / 2f, S.ScreenTop, S.ScreenZ));
            targets.Add(new Vector3(0f, S.ScreenCenterY, S.ScreenZ));
            foreach (S.Seat date in new[] { S.HeroineDateSeat, S.PlayerDateSeat })
            {
                Vector3 eye = date.Eye;
                foreach (Vector3 target in targets)
                {
                    foreach (S.Seat other in S.Seats)
                    {
                        if (other.Row >= date.Row) continue;
                        // 前面那個座位的座墊佔地往上延伸到 1.25 m：視線經過那一段時的最低高度
                        float z0 = other.Center.z - S.CushionDepth / 2f, z1 = other.Center.z + S.CushionDepth / 2f;
                        float t0 = (z0 - eye.z) / (target.z - eye.z), t1 = (z1 - eye.z) / (target.z - eye.z);
                        Vector3 p0 = Vector3.Lerp(eye, target, t0), p1 = Vector3.Lerp(eye, target, t1);
                        float xMin = Mathf.Min(p0.x, p1.x), xMax = Mathf.Max(p0.x, p1.x);
                        if (xMax < other.Center.x - S.CushionWidth / 2f || xMin > other.Center.x + S.CushionWidth / 2f) continue;
                        float lowest = Mathf.Min(p0.y, p1.y);
                        Assert.Greater(lowest, S.SeatedHeadTop, $"{date.Name} 看 {target}：經過第 {other.Row} 排第 {other.Index} 個座位時只有 {lowest:F3} m（坐著的人頭頂 1.25 m）");
                        Assert.Greater(lowest, S.BackrestTop);
                    }
                }
            }
            Debug.Log($"電影院：銀幕下緣 {S.ScreenBottom:F2} m（平面地板至少要 {S.MinimumScreenBottom:F3} m）");
        }

        // ---- 出入口、出生點 ----

        [Test]
        public void Entrance_IsAtTheBackOfTheEastWall_AndStartIsOneMeterInside_FacingAlongTheCrossAisle()
        {
            Assert.GreaterOrEqual(S.EntranceWidth, S.ExitSize.x, "「離開」的按壓目標整個在開口裡（寬）");
            Assert.GreaterOrEqual(S.EntranceHeight, S.ExitHeight + S.ExitSize.y / 2f, "「離開」的按壓目標整個在開口裡（高）");
            // 出入口在後面：東牆最後面的那一段，通到最後一排後面的橫走道
            Assert.GreaterOrEqual(S.EntranceMinZ, 0f);
            Assert.LessOrEqual(S.EntranceMaxZ, S.RearAisleWidth + 0.2f, "出入口通到最後一排後面的橫走道");
            Assert.AreEqual(S.HalfWidth - 1.0f, S.StartSpot.x, 1e-4f, "start 在出入口內側 1.0 m");
            Assert.AreEqual(S.EntranceCenterZ, S.StartSpot.z, 1e-4f, "start 正對著出入口");
            Assert.AreEqual(270f, S.StartYaw, 1e-4f, "start 面向廳裡（西，背對出入口）");
            Vector3 exit = S.ExitCenter;
            Assert.AreEqual(S.HalfWidth, exit.x, 1e-4f, "start 正後方 1.0 m 就是東牆（出入口）");
            Assert.AreEqual(S.ExitHeight, exit.y, 1e-4f);
            Assert.GreaterOrEqual(exit.z - S.ExitSize.x / 2f, S.EntranceMinZ - 1e-4f);
            Assert.LessOrEqual(exit.z + S.ExitSize.x / 2f, S.EntranceMaxZ + 1e-4f);
            // 鏡頭（頭的半徑 0.12）不會進到「離開」的按壓目標裡（它從牆面往廳裡伸出 0.2 m）
            RectWalkableArea area = S.CreateWalkable();
            for (float z = exit.z - S.ExitSize.x / 2f - 0.11f; z <= exit.z + S.ExitSize.x / 2f + 0.11f; z += 0.02f)
                for (float x = S.HalfWidth - S.ExitSize.z / 2f - 0.11f; x <= S.HalfWidth; x += 0.02f)
                    Assert.IsFalse(area.Contains(new Vector3(x, 0f, z)), $"可走範圍的 ({x:F2}, {z:F2}) 伸進「離開」的按壓目標");
            // 一進門：她（heroine_row）在正前方，約會的座位在右前方
            Vector3 facing = Quaternion.Euler(0f, S.StartYaw, 0f) * Vector3.forward;
            float toHer = Vector3.Angle(facing, S.HeroineRowSpot - S.StartSpot);
            Assert.Less(toHer, 15f, $"heroine_row 在 start 的正前方（偏 {toHer:F1}°）");
            foreach (S.Seat seat in new[] { S.HeroineDateSeat, S.PlayerDateSeat })
            {
                float angle = Vector3.Angle(facing, seat.SitPosition - S.StartSpot);
                Assert.Less(angle, 45f, $"{seat.Name} 在 start 的視野裡（偏 {angle:F1}°）");
            }
            Assert.Greater(Vector3.Distance(S.StartSpot, S.HeroineRowSpot), 0.6f + 0.3f, "start 不在她站著的範圍裡");
            // 出口的指示燈在出入口上方（不在「離開」的範圍裡）
            Assert.Greater(S.ExitSignCenter.y - S.ExitSignSize.y / 2f, S.EntranceHeight);
            Assert.That(S.ExitSignSize.y, Is.InRange(0.2f, 0.4f), "B 級的大小（[E1]）");
        }

        [Test]
        public void StandingSpot_IsOutOfTheWay()
        {
            Vector3 spot = S.StandingSpot;
            RectWalkableArea area = S.CreateWalkable();
            Assert.IsTrue(area.Contains(spot), "站著的人在地板上（可走範圍內）");
            Assert.GreaterOrEqual(Vector3.Distance(spot, S.StartSpot), PassengerCrowd.PlayerStartClearance, "離 start 夠遠（不然乘客系統不會放人）");
            Assert.GreaterOrEqual(Vector3.Distance(spot, S.HeroineRowSpot), PassengerCrowd.HeroineClearance, "離 heroine_row 夠遠");
            Assert.GreaterOrEqual(Vector3.Distance(spot, S.HeroineAisleSpot), PassengerCrowd.HeroineClearance, "離 heroine_aisle 夠遠");
            // 不在「離開」的範圍裡、不擋從 start 到 date_seat_player 的路線（站著的人的範圍 0.38 m）
            float dx = Mathf.Max(0f, (S.HalfWidth - S.ExitSize.z / 2f) - spot.x);
            float dz = Mathf.Max(0f, Mathf.Abs(spot.z - S.EntranceCenterZ) - S.ExitSize.x / 2f);
            Assert.Greater(Mathf.Sqrt(dx * dx + dz * dz), 0.38f + 0.1f, "站著的人離「離開」的按壓目標太近");
            Vector3[] path = S.PathToPlayerSeat;
            for (int i = 1; i < path.Length; i++)
            {
                Vector3 a = path[i - 1], b = path[i];
                Vector3 closest = a + Vector3.Project(spot - a, b - a);
                float t = Vector3.Dot(closest - a, b - a) / (b - a).sqrMagnitude;
                if (t < 0f) closest = a;
                else if (t > 1f) closest = b;
                Assert.Greater(Vector3.Distance(closest, spot), 0.38f + 0.12f, $"站著的人擋到第 {i} 段路線");
            }
            // 不在約會座位看銀幕的視線裡（站著的人到 1.7 m 高）
            foreach (S.Seat date in new[] { S.HeroineDateSeat, S.PlayerDateSeat })
            {
                foreach (float x in new[] { -S.ScreenWidth / 2f, S.ScreenWidth / 2f })
                {
                    Vector3 eye = date.Eye, target = new Vector3(x, S.ScreenBottom, S.ScreenZ);
                    float t = (spot.z - eye.z) / (target.z - eye.z);
                    if (t <= 0f || t >= 1f) continue;
                    Assert.Greater(Mathf.Abs(Mathf.Lerp(eye.x, target.x, t) - spot.x), 0.38f, $"站著的人擋到 {date.Name} 看銀幕");
                }
            }
        }

        // ---- 可走範圍 ----

        /// <summary>一排座位（座墊、扶手、側板、椅背）在地板上佔的長方形（世界的 x、z）。</summary>
        static Rect RowFootprint(int row)
        {
            float z = S.RowZ(row);
            return Rect.MinMaxRect(-S.BlockHalfWidth, z - S.RearOverhang, S.BlockHalfWidth, z + S.CushionDepth / 2f);
        }

        [Test]
        public void Walkable_KeepsClearOfSeatsStageAndWalls_AndContainsEverySpawnAndStandPosition()
        {
            RectWalkableArea area = S.CreateWalkable();
            const float head = 0.12f;
            foreach (Rect r in area.Areas)
            {
                for (int row = 0; row < S.RowCount; row++)
                {
                    Rect seats = RowFootprint(row);
                    Rect grown = Rect.MinMaxRect(seats.xMin - head, seats.yMin - head, seats.xMax + head, seats.yMax + head);
                    Assert.IsFalse(r.Overlaps(grown), $"可走範圍 {r} 離第 {row} 排座位 {seats} 不到 {head} m");
                }
                Assert.LessOrEqual(r.yMax, S.StageFrontZ - head, "可走範圍伸到舞台");
                Assert.GreaterOrEqual(r.yMin, S.RearWallMargin - 1e-4f, "可走範圍離後牆（擴散板、腳燈）太近");
                Assert.LessOrEqual(r.xMax, S.SideWallInner - head);
                Assert.GreaterOrEqual(r.xMin, -S.SideWallInner + head);
            }
            Assert.IsTrue(area.Contains(S.StartSpot), "start");
            Assert.IsTrue(area.Contains(S.HeroineRowSpot), "heroine_row");
            Assert.IsTrue(area.Contains(S.HeroineAisleSpot), "heroine_aisle");
            foreach (S.Seat seat in S.Seats)
            {
                Assert.IsTrue(area.Contains(seat.StandPosition), $"{seat.Name} 第 {seat.Row} 排第 {seat.Index} 個站起來的位置 {seat.StandPosition}");
                Assert.IsFalse(area.Contains(seat.SitPosition), $"{seat.Name} 的座位本身不在可走範圍內");
            }
            // 排間的通道兩端接到兩側的走道（從走道走得進去）
            for (int row = 1; row < S.RowCount; row++)
            {
                (float zMin, float zMax) = S.RowAisle(row);
                float z = (zMin + zMax) / 2f;
                for (float x = -S.SideWallInner + S.WallMargin + 0.01f; x < S.SideWallInner - S.WallMargin; x += 0.05f)
                    Assert.IsTrue(area.Contains(new Vector3(x, 0f, z)), $"第 {row} 排前面的通道在 x = {x:F2} 斷掉了");
            }
        }

        [Test]
        public void Paths_FromStart_StayInsideTheWalkableArea()
        {
            RectWalkableArea area = S.CreateWalkable();
            foreach (Vector3[] path in new[] { S.PathToHeroineRow, S.PathToPlayerSeat })
            {
                for (int i = 1; i < path.Length; i++)
                    for (int k = 0; k <= 40; k++)
                        Assert.IsTrue(area.Contains(Vector3.Lerp(path[i - 1], path[i], k / 40f)), $"路線第 {i} 段的 {k}/40 不在可走範圍內");
            }
            Assert.Less(Vector3.Distance(S.PathToPlayerSeat[S.PathToPlayerSeat.Length - 1], S.PlayerDateSeat.StandPosition), 1e-4f);
        }
    }
}
