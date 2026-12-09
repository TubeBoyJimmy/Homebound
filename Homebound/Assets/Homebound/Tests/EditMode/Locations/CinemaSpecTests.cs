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
    /// 電影院（地點 cinema）的規格：只測 <see cref="CinemaSpec"/> 的數字（2026-12-10 第八批：銀幕的大小和比例、階梯式的座位）——
    /// 介面的名稱、廳和銀幕的尺寸（銀幕寬 ÷ 廳寬 ≥ 0.85、1.85:1）、約會座位的水平視角 ≥ 40°、第一排的仰角、每一排的視線越過前一排、
    /// 座位的高度和深度（她的坐姿）、排的間距、走道寬、約會的座位和 heroine_* 出生點、出入口和「離開」、可走範圍、每一個座位走得到。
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

        // ---- 廳、銀幕（交辦第 1–3 點） ----

        [Test]
        public void Screen_FillsTheFrontWall_AtOnePointEightFiveToOne_AndTheHallIsASmallTheatre()
        {
            Assert.That(S.Width, Is.InRange(10.0f, 12.0f), "廳寬 10–12 m（交辦）");
            Assert.That(S.SeatCount, Is.InRange(60, 90), "60–90 席（交辦）");
            float ratio = S.ScreenWidth / S.Width;
            Debug.Log($"電影院：廳 {S.Width:F2} × {S.Depth:F2} m（最前排的地板到天花板 {S.CeilingHeight - S.LowestFloor:F2} m）；銀幕 {S.ScreenWidth:F2} × {S.ScreenHeight:F3} m（{S.ScreenAspect}:1）；銀幕寬 ÷ 廳寬 {ratio:F3}");
            Assert.GreaterOrEqual(ratio, S.MinScreenToHallWidth, $"銀幕寬 ÷ 廳寬 {ratio:F3}（交辦：至少 0.85）");
            Assert.AreEqual(1.85f, S.ScreenAspect, 1e-6f, "選的比例是 1.85:1");
            Assert.AreEqual(S.ScreenAspect, S.ScreenWidth / S.ScreenHeight, 1e-4f, "銀幕的寬高比");
            // 銀幕兩側的遮幕、布幔要有地方放（UNIC：0.3 + 0.05 × 銀幕寬）
            Assert.GreaterOrEqual((S.Width - S.ScreenWidth) / 2f, S.MinSideMaskingSpace - 1e-4f, "銀幕兩側留給遮幕和布幔的空間");
            Assert.Less(S.ScreenWidth / 2f + S.MaskingWidth, S.CurtainInnerX, "兩側的布幔不蓋到銀幕和遮幕");
            Assert.Less(S.CurtainInnerX, S.SideWallInner);
            // 銀幕頂上還有布幔的空間（交辦）
            Assert.Less(S.ScreenTop + S.MaskingWidth, S.ValanceBottom, "上方的橫幕不蓋到銀幕");
            Assert.GreaterOrEqual(S.CeilingHeight - S.ValanceBottom, 0.4f, "銀幕上面有橫幕");
            Assert.Greater(S.ScreenZ, S.StageFrontZ, "銀幕在矮台上方");
            Assert.Less(S.ScreenZ, S.Depth);
            Assert.GreaterOrEqual(S.Depth - S.ScreenZ, 1.0f - 1e-4f, "銀幕後面留給喇叭的空間（UNIC：至少 1.0 m）");
            Assert.Greater(S.ScreenBottom, S.StageTop + S.MaskingWidth, "銀幕在矮台上面");
        }

        [Test]
        public void DateSeats_SeeTheScreen_AtFortyDegreesOrMore()
        {
            foreach (S.Seat seat in new[] { S.PlayerDateSeat, S.HeroineDateSeat })
            {
                float angle = S.HorizontalViewingAngle(seat.PlayerEye);
                Debug.Log($"電影院：{seat.Name} 看銀幕的水平視角 {angle:F2}°（離銀幕 {S.ScreenZ - seat.Center.z:F2} m）");
                Assert.GreaterOrEqual(angle, S.MinDateSeatViewingAngle, $"{seat.Name} 看銀幕的水平視角 {angle:F2}°（交辦：至少 40°）");
            }
            // 最前排看兩邊：UNIC 6.1 小於 80°（太近會看不完整個畫面）
            float front = S.HorizontalViewingAngle(S.SeatAt(S.FrontRow, S.SeatsPerBlock).Eye);
            Assert.Less(front, 80f, $"最前排看銀幕兩邊 {front:F1}°");
            // 每一個座位：看銀幕中心偏不超過 35°（UNIC 6.2 的「好」）、座位都在銀幕的寬度之內（UNIC 6.4）
            foreach (S.Seat seat in S.Seats)
            {
                float off = Mathf.Atan(Mathf.Abs(seat.Center.x) / (S.ScreenZ - seat.Center.z)) * Mathf.Rad2Deg;
                Assert.LessOrEqual(off, 35f, $"第 {seat.Row} 排第 {seat.Index} 個看銀幕中心偏 {off:F1}°");
                Assert.Less(Mathf.Abs(seat.Center.x), S.ScreenWidth / 2f, $"第 {seat.Row} 排第 {seat.Index} 個在銀幕的寬度之內");
            }
        }

        [Test]
        public void FrontRow_LooksUpNoMoreThanTheResearchedLimits()
        {
            float top = S.FrontRowTopElevation, center = S.FrontRowCenterElevation;
            float playerTop = Mathf.Atan((S.ScreenTop - (S.LowestFloor + S.PlayerSeatedEyeHeight)) / S.FrontRowDistance) * Mathf.Rad2Deg;
            Debug.Log($"電影院：最前排看銀幕上緣 {top:F2}°（玩家的眼睛 1.15 m：{playerTop:F2}°）、看中心 {center:F2}°");
            Assert.LessOrEqual(top, S.MaxFrontRowTopElevation, $"最前排看銀幕上緣 {top:F2}°（SMPTE：35°）");
            Assert.LessOrEqual(playerTop, S.MaxFrontRowTopElevation, "玩家的眼睛（1.15 m）也不超過");
            Assert.Less(center, S.MaxFrontRowCenterElevation, $"最前排看銀幕中心 {center:F2}°（UNIC：25°）");
            Assert.GreaterOrEqual(S.FrontRowDistance, 0.6f * S.ScreenWidth, "UNIC 6.1：第一排離銀幕至少 0.6 × 銀幕寬");
        }

        // ---- 階梯、視線（交辦第 4 點） ----

        [Test]
        public void Rows_StepUpTowardsTheBack_AndTheLowestFloorStaysWithinTheAudit()
        {
            Assert.AreEqual(0f, S.RowFloor(S.BackRow), 1e-6f, "最後一排（約會的座位、入口）在 y = 0 那一層：流程照 y = 0 放人");
            Assert.AreEqual(S.RowCount - 1, S.RiserHeights.Length);
            for (int row = 1; row < S.RowCount; row++)
            {
                float riser = S.RowFloor(row) - S.RowFloor(row - 1);
                Assert.AreEqual(S.RiserHeights[row - 1], riser, 1e-5f);
                Assert.That(riser, Is.InRange(0.10f, 0.20f + 1e-5f), $"第 {row - 1} 排到第 {row} 排升高 {riser:F2} m（UNIC：一階通常不超過約 200 mm）");
                if (row >= 2) Assert.GreaterOrEqual(riser, S.RiserHeights[row - 2] - 1e-5f, "後面的一階不比前面的低（固定的視線淨空：越後面升得越多）");
            }
            Assert.GreaterOrEqual(S.LowestFloor, S.LowestSeatFloorLimit, $"最前排的地板 {S.LowestFloor:F2}：共通檢查從 y = 0 還對得到最前排的座位");
            // 共通檢查的算法：站在座位前 0.45 m、眼睛 1.5 m，到座墊中心不超過準心的 2 m（留 5 公分）
            S.Seat front = S.SeatAt(S.FrontRow, 0);
            float reach = Vector3.Distance(new Vector3(0f, LocationAudit.EyeHeight, 0f), new Vector3(0.45f, front.CushionCenter.y, 0f));
            Assert.Less(reach, Homebound.Runtime.Player.DesktopAim.Reach - 0.05f, $"最前排的座墊離準心的起點 {reach:F3} m");
            // 每一層的範圍：一層接一層、整個深度都有地板
            float z = 0f;
            for (int row = S.BackRow; row >= S.FrontRow; row--)
            {
                (float z0, float z1) = S.PlatformRange(row);
                Assert.AreEqual(z, z0, 1e-5f, $"第 {row} 排那一層接著上一層");
                Assert.Greater(z1, z0);
                Assert.Less(S.RowZ(row) + S.CushionDepth / 2f, z1, $"第 {row} 排的座位在自己那一層上");
                Assert.Greater(S.RowZ(row) - S.RearOverhang, z0, $"第 {row} 排的椅背在自己那一層上");
                z = z1;
            }
            Assert.AreEqual(S.Depth, z, 1e-4f);
        }

        /// <summary>
        /// UNIC 6.7 的視線淨空 c（眼睛 1.20 m）：每一排都 ≥ 0.15 m（可接受）。再用實際的頭頂（乘客實測最高 1.30 m）和玩家的眼睛（1.15 m）算一次：
        /// 每一排正前方坐著人時，看銀幕下緣（左、中、右）的視線都從前一排的頭頂上面過去。
        /// </summary>
        [Test]
        public void EveryRow_SeesTheScreenBottom_OverTheHeadsOfTheRowInFront()
        {
            var table = new List<string>();
            for (int row = 1; row < S.RowCount; row++)
            {
                float c = S.SightlineClearance(row);
                table.Add($"第 {row} 排 c = {c * 1000f:F0} mm");
                Assert.GreaterOrEqual(c, S.AcceptableSightlineClearance, $"第 {row} 排的視線淨空 {c * 1000f:F0} mm（UNIC：可接受 ≥ 150 mm）");
            }
            Debug.Log("電影院的視線淨空：" + string.Join("、", table));
            float worst = float.MaxValue;
            string where = "";
            foreach (S.Seat seat in S.Seats.Where(s => s.Row > S.FrontRow))
            {
                S.Seat front = S.SeatAt(seat.Row - 1, seat.Index);
                foreach (float x in new[] { -S.ScreenWidth / 2f, 0f, S.ScreenWidth / 2f, seat.Center.x })
                {
                    var target = new Vector3(x, S.ScreenBottom, S.ScreenZ);
                    foreach (Vector3 eye in new[] { seat.Eye, seat.PlayerEye })
                    {
                        float clear = S.ClearanceOverHead(eye, front, target);
                        if (clear < worst)
                        {
                            worst = clear;
                            where = $"第 {seat.Row} 排第 {seat.Index} 個（眼睛 {eye.y - seat.Floor:F2} m）看 x = {x:F2}";
                        }
                        Assert.Greater(clear, 0f, $"第 {seat.Row} 排第 {seat.Index} 個（眼睛 {eye.y - seat.Floor:F2} m）看銀幕下緣 x = {x:F2}：被前一排的頭擋住 {-clear * 100f:F1} 公分");
                    }
                }
                // 前一排的椅背更低，不會擋
                Assert.Less(front.Floor + S.BackrestTop, front.Floor + S.SeatedHeadTop);
            }
            Debug.Log($"電影院：越過前一排頭頂最少 {worst * 100f:F1} 公分（{where}）");
        }

        // ---- 座位 ----

        [Test]
        public void Seats_FiveRowsOfFourteen_AtTheTrainBenchHeightAboveTheirOwnFloor_AndHerKneesClearTheFrontEdge()
        {
            Assert.AreEqual(5, S.RowCount);
            Assert.AreEqual(14, S.SeatsPerRow);
            Assert.AreEqual(S.RowCount * S.SeatsPerRow, S.Seats.Length);
            Assert.AreEqual(TrainCarSpec.SeatSurfaceHeight, S.SeatHeight, 1e-6f, "座面高 = 電車長椅的座面高");
            Assert.AreEqual(0.46f, S.SeatHeight, 1e-6f);
            Assert.That(S.CushionDepth, Is.InRange(0.40f, 0.46f), "座墊深 0.40–0.46");
            Assert.That(S.SeatSpacing, Is.InRange(0.55f, 0.60f), "每個座位寬約 0.55–0.60");
            Assert.AreEqual(S.CushionDepth / 2f - 0.13f, S.HipsBackOffset, 1e-5f);
            Assert.LessOrEqual(S.HipsBackOffset, 0.332f - S.CushionDepth / 2f + 1e-5f, "hipsBackOffset ≤ 0.332 − 座墊深 ÷ 2");
            Assert.GreaterOrEqual(S.KneeAheadOfFrontEdge, 0.03f - 1e-5f, $"膝蓋在座墊前緣前面 {S.KneeAheadOfFrontEdge * 100f:F1} 公分");
            Assert.Less(S.BackrestTop, S.ReferenceEyeHeight - 0.2f, "椅背比坐著的眼睛低很多（不擋後面的人）");
            Assert.Less(S.ArmrestSetback, S.CushionDepth / 2f);
            Assert.Greater(S.ArmrestSetback, 0f);
            foreach (S.Seat seat in S.Seats)
            {
                Assert.AreEqual(S.RowFloor(seat.Row), seat.Floor, 1e-6f);
                Assert.AreEqual(seat.Floor + S.SeatHeight, seat.CushionCenter.y + S.CushionThickness / 2f, 1e-5f, $"{seat.Name} {seat.Center} 的座面離自己那一排的地板 0.46 m");
                Assert.AreEqual(0f, seat.SitPosition.y, 1e-6f, "SitPosition 和 SeatSpot 一樣是 y = 0");
                Assert.Greater(Vector3.Dot(seat.Facing, Vector3.forward), 0.999f, $"{seat.Name} 面向銀幕（+Z）");
                float knee = Vector3.Dot(seat.HipsPoint - seat.CushionCenter, seat.Facing) + S.ThighLength;
                Assert.GreaterOrEqual(knee, S.CushionDepth / 2f + 0.03f - 1e-5f, $"{seat.Name}：膝蓋要在座墊前緣前面至少 3 公分");
            }
            // 同一塊、相鄰兩個座位的中心距離；中間走道兩邊各 7 個
            foreach (S.Seat seat in S.Seats.Where(s => s.Index > 0 && s.Index != S.SeatsPerBlock))
            {
                S.Seat left = S.SeatAt(seat.Row, seat.Index - 1);
                Assert.AreEqual(S.SeatSpacing, seat.Center.x - left.Center.x, 1e-4f);
            }
            Assert.AreEqual(S.SeatX(S.SeatsPerBlock), -S.SeatX(S.SeatsPerBlock - 1), 1e-5f, "兩塊對稱");
            Assert.AreEqual(S.CenterAisleWidth + S.ArmrestWidth + S.SeatSpacing, S.SeatX(S.SeatsPerBlock) - S.SeatX(S.SeatsPerBlock - 1), 1e-4f, "中間走道兩邊的座位");
        }

        [Test]
        public void Rows_PitchAndLegRoom_AndTheFireCodeMinimums()
        {
            Assert.GreaterOrEqual(S.RowPitch, 1.20f, "排距 1.2 m 以上（UNIC 7.1）");
            Assert.GreaterOrEqual(S.LegRoomWidth, 0.65f, $"排間的通道淨寬 {S.LegRoomWidth:F3} m（至少 0.65）");
            for (int row = 1; row < S.RowCount; row++)
                Assert.AreEqual(S.RowPitch, S.RowZ(row - 1) - S.RowZ(row), 1e-4f, "排的間距一樣");
            // 條例的最低限度（いす背の間隔 80 cm、いす席の間隔 35 cm、座位寬 40–42 cm）
            Assert.GreaterOrEqual(S.RowPitch, 0.80f);
            Assert.GreaterOrEqual(S.LegRoomWidth, 0.35f);
            Assert.GreaterOrEqual(S.CushionWidth, 0.42f);
            // 一塊 7 席：兩側都有走道（中間走道和側走道），條例的基準席數（間隔 47 cm 以上 20 席；只有一側時減半）以內，UNIC 建議一塊不超過 10 席
            Assert.LessOrEqual(S.SeatsPerBlock, 10);
            float tilt = S.BackrestTiltDegrees * Mathf.Deg2Rad;
            Assert.AreEqual(S.CushionDepth / 2f + S.BackrestLength * Mathf.Sin(tilt) + S.BackrestThickness * Mathf.Cos(tilt), S.RearOverhang, 1e-5f);
            Assert.That(S.BackrestTiltDegrees, Is.InRange(3f, 15f));
            for (int row = 0; row < S.RowCount; row++)
            {
                (float zMin, float zMax) = S.RowAisle(row);
                float stand = S.RowZ(row) + S.StandForward;
                Assert.Greater(zMax - zMin, 0.30f, $"第 {row} 排前面可走的那一條至少 0.30 m 寬");
                Assert.That(stand, Is.InRange(zMin, zMax), $"第 {row} 排站起來的位置在可走的那一條裡");
                Assert.AreEqual(S.RowFloor(row), S.FloorAt(stand), 1e-6f, $"第 {row} 排站起來的地方在自己那一層");
            }
        }

        [Test]
        public void Aisles_CenterSideAndCrossAisles_AreWideEnough()
        {
            Assert.GreaterOrEqual(S.CenterAisleWidth, 0.9f, $"中間走道 {S.CenterAisleWidth:F2} m（走道淨寬至少 0.9；條例兩側是座位 80 cm 以上）");
            Assert.GreaterOrEqual(S.SideAisleWidth, 0.9f, $"兩側走道的淨寬 {S.SideAisleWidth:F2} m（至少 0.9）");
            Assert.GreaterOrEqual(S.SideAisleWidth - (Homebound.Runtime.Locations.CinemaHall.HandrailOffset + Homebound.Runtime.Locations.CinemaHall.HandrailRadius), 0.9f, "扶手到座椅的側板也至少 0.9");
            Assert.GreaterOrEqual(S.RearAisleWidth, 1.2f, $"最後一排後面的橫走道 {S.RearAisleWidth:F2} m（至少 1.2）");
            float front = S.StageFrontZ - (S.RowZ(S.FrontRow) + S.CushionDepth / 2f);
            Assert.GreaterOrEqual(front, 0.9f, $"最前排前面的橫走道 {front:F2} m");
            Assert.AreEqual(S.SeatsPerBlock * S.SeatSpacing + S.ArmrestWidth, S.BlockWidth, 1e-5f);
            Assert.AreEqual(S.BackRowZ - S.RearOverhang, S.RearAisleWidth, 1e-5f, "後面的橫走道：從後牆到最後一排椅背的最後面");
        }

        // ---- 約會的座位、heroine_* ----

        [Test]
        public void DateSeats_AreSideBySide_InTheBackRow_ByTheCenterAisle_AndHeroineRowIsRightBehindThem()
        {
            Assert.AreEqual(1, S.Seats.Count(s => s.Name == S.HeroineDateSeatName));
            Assert.AreEqual(1, S.Seats.Count(s => s.Name == S.PlayerDateSeatName));
            S.Seat her = S.HeroineDateSeat, player = S.PlayerDateSeat;
            Assert.AreEqual(S.BackRow, her.Row, "最後一排");
            Assert.AreEqual(S.BackRow, player.Row, "最後一排");
            Assert.AreEqual(S.SeatsPerBlock, player.Index, "date_seat_player 是中間走道東邊、靠走道的那一個");
            Assert.AreEqual(player.Index + 1, her.Index, "date_seat_heroine 在它旁邊（往裡面）");
            Assert.Less(player.Center.x, her.Center.x, "她在裡面、玩家靠走道");
            Assert.That(player.Center.x, Is.InRange(0.5f, 1.5f), "靠近中間偏一側（交辦）");
            float spacing = Vector3.Distance(her.SitPosition, player.SitPosition);
            Assert.That(spacing, Is.InRange(0.55f, 0.62f), $"兩個座位中心相距 {spacing:F3} m");
            Assert.Greater(Vector3.Dot(her.Facing, player.Facing), 0.98f, "朝向相同");
            Assert.AreEqual(S.BackRowZ, S.Seats.Min(s => s.Center.z), 1e-5f, "後面沒有別的座位");
            Assert.AreEqual(0f, player.Floor, 1e-6f, "約會的座位在 y = 0 那一層");

            Vector3 row = S.HeroineRowSpot;
            Assert.Less(row.z, her.SitPosition.z - S.RearOverhang, "heroine_row 在椅背的後面");
            Assert.That(row.x, Is.InRange(player.SitPosition.x, her.SitPosition.x), "heroine_row 在兩個座位的正後方");
            Assert.That(row.z, Is.InRange(S.RearWallMargin, S.RearAisleWidth - S.FurnitureClearance), "heroine_row 在後面的橫走道上");
            Assert.AreEqual(0f, S.FloorAt(row.z), 1e-6f);
            Assert.AreEqual(0f, S.HeroineRowYaw, 1e-4f, "heroine_row 面向銀幕");
            float toHer = Vector3.Distance(her.SitPosition, row), toPlayer = Vector3.Distance(player.SitPosition, row);
            Assert.LessOrEqual(toHer, 1.0f, $"date_seat_heroine 離 heroine_row {toHer:F3} m");
            Assert.LessOrEqual(toPlayer, 1.0f, $"date_seat_player 離 heroine_row {toPlayer:F3} m");
            // heroine_row 1.2 m 內的座位：約會的兩個和她旁邊（東邊）的那一個
            string[] reserved = S.Seats.Where(s => Vector3.Distance(s.SitPosition, row) < PassengerCrowd.HeroineClearance).Select(s => $"{s.Row}-{s.Index}").ToArray();
            CollectionAssert.AreEquivalent(new[] { $"{S.BackRow}-{S.PlayerDateSeatIndex}", $"{S.BackRow}-{S.HeroineDateSeatIndex}", $"{S.BackRow}-{S.HeroineDateSeatIndex + 1}" }, reserved);
            // 她站在那裡（走路範圍半徑 0.6 m）時，玩家的座位和站起來的位置都在範圍外
            Assert.Greater(Vector3.Distance(player.SitPosition, row), 0.6f + 0.05f);
            Assert.Greater(Vector3.Distance(player.StandPosition, row), 0.6f + 0.05f);
        }

        /// <summary>
        /// 所有 heroine_* 出生點 1.2 m 內的座位（背景觀眾不坐）：約會的兩個、她東邊的一個、走道對面的兩個——約會座位兩邊都空著，不會被觀眾圍住。
        /// heroine_aisle 在可走範圍、最上面那一層，不擋從 start 到約會座位的路。
        /// </summary>
        [Test]
        public void HeroineAisle_KeepsTheTwoSeatsAcrossTheAisleFree()
        {
            Vector3 aisle = S.HeroineAisleSpot;
            RectWalkableArea area = S.CreateWalkable();
            Assert.IsTrue(area.Contains(aisle), "heroine_aisle 在可走範圍內");
            Assert.AreEqual(0f, S.FloorAt(aisle.z), 1e-6f, "heroine_aisle 在 y = 0 那一層");
            Assert.Less(aisle.x, -S.BlockInnerX, "在中間走道的對面（西邊）");
            var spawns = new[] { S.HeroineRowSpot, aisle };
            var reserved = S.Seats.Where(seat => spawns.Any(p => Vector3.Distance(seat.SitPosition, p) < PassengerCrowd.HeroineClearance)).ToList();
            Assert.AreEqual(5, reserved.Count, string.Join("、", reserved.Select(r => $"第 {r.Row} 排第 {r.Index} 個")));
            Assert.IsTrue(reserved.All(r => r.Row == S.BackRow), "都在最後一排");
            foreach (int index in new[] { S.SeatsPerBlock - 2, S.SeatsPerBlock - 1, S.PlayerDateSeatIndex, S.HeroineDateSeatIndex, S.HeroineDateSeatIndex + 1 })
                Assert.IsTrue(reserved.Any(r => r.Index == index), $"最後一排第 {index} 個空著");
            foreach (S.Seat seat in S.Seats)
            {
                foreach (Vector3 p in spawns)
                {
                    float d = Vector3.Distance(seat.SitPosition, p);
                    Assert.IsTrue(d < 1.15f || d > 1.25f, $"第 {seat.Row} 排第 {seat.Index} 個離 heroine_* 出生點 {d:F3} m，太接近 1.2 m 的邊界");
                }
            }
            Vector3[] path = S.PathToPlayerSeat;
            for (int i = 1; i < path.Length; i++)
                for (int k = 0; k <= 20; k++)
                    Assert.Greater(Vector3.Distance(Vector3.Lerp(path[i - 1], path[i], k / 20f), aisle), 0.6f, "heroine_aisle 擋在 start 到約會座位的路上");
        }

        // ---- 出入口、出生點 ----

        [Test]
        public void Entrance_IsInTheMiddleOfTheRearWall_AndStartIsOneMeterInside_FacingTheScreen()
        {
            Assert.GreaterOrEqual(S.EntranceWidth, S.ExitSize.x, "「離開」的按壓目標整個在開口裡（寬）");
            Assert.GreaterOrEqual(S.EntranceHeight, S.ExitHeight + S.ExitSize.y / 2f, "「離開」的按壓目標整個在開口裡（高）");
            Assert.AreEqual(0f, S.FloorAt(0f), 1e-6f, "出入口在最上面那一層");
            Assert.AreEqual(S.EntranceCenterX, S.StartSpot.x, 1e-4f, "start 正對著出入口");
            Assert.AreEqual(1.0f, S.StartSpot.z, 1e-4f, "start 在出入口內側 1.0 m");
            Assert.AreEqual(0f, S.StartYaw, 1e-4f, "start 面向廳裡（銀幕，背對出入口）");
            Vector3 exit = S.ExitCenter;
            Assert.AreEqual(0f, exit.z, 1e-4f, "start 正後方 1.0 m 就是後牆（出入口）");
            Assert.AreEqual(S.ExitHeight, exit.y, 1e-4f);
            Assert.GreaterOrEqual(exit.x - S.ExitSize.x / 2f, S.EntranceMinX - 1e-4f);
            Assert.LessOrEqual(exit.x + S.ExitSize.x / 2f, S.EntranceMaxX + 1e-4f);
            Assert.Less(S.EntranceHeight, S.PortCenter.y - S.PortHeight / 2f - 1.0f, "放映窗在出入口上面很高的地方");
            // 鏡頭（頭的半徑 0.12）不會進到「離開」的按壓目標裡（它從牆面往廳裡伸出 0.2 m）
            RectWalkableArea area = S.CreateWalkable();
            for (float x = exit.x - S.ExitSize.x / 2f - 0.11f; x <= exit.x + S.ExitSize.x / 2f + 0.11f; x += 0.02f)
                for (float z = 0f; z <= S.ExitSize.z / 2f + 0.11f; z += 0.02f)
                    Assert.IsFalse(area.Contains(new Vector3(x, 0f, z)), $"可走範圍的 ({x:F2}, {z:F2}) 伸進「離開」的按壓目標");
            // 一進門：銀幕在正前方，玩家的約會座位在右前方的視野裡，她（heroine_row）就在旁邊
            Vector3 facing = Quaternion.Euler(0f, S.StartYaw, 0f) * Vector3.forward;
            float toScreen = Vector3.Angle(facing, new Vector3(0f, 0f, S.ScreenZ) - S.StartSpot);
            Assert.Less(toScreen, 5f, $"銀幕在 start 的正前方（偏 {toScreen:F1}°）");
            float toSeat = Vector3.Angle(facing, S.PlayerDateSeat.SitPosition - S.StartSpot);
            Assert.Less(toSeat, 45f, $"date_seat_player 在 start 的視野裡（偏 {toSeat:F1}°）");
            float toRow = Vector3.Distance(S.StartSpot, S.HeroineRowSpot);
            Assert.That(toRow, Is.InRange(0.6f + 0.3f, 1.6f), $"heroine_row 就在 start 旁邊（{toRow:F2} m），start 不在她站著的範圍裡");
            Assert.Greater(Vector3.Dot(S.HeroineRowSpot - S.StartSpot, Vector3.right), 0f, "她在右邊（約會的座位那一邊）");
            // 出口的指示燈在出入口上方（不在「離開」的範圍裡），B 級的大小
            Assert.Greater(S.ExitSignCenter.y - S.ExitSignSize.y / 2f, S.EntranceHeight);
            Assert.That(S.ExitSignSize.y, Is.InRange(0.2f, 0.4f), "B 級的大小（[E1]）");
        }

        [Test]
        public void StandingSpot_IsOutOfTheWay()
        {
            Vector3 spot = S.StandingSpot;
            RectWalkableArea area = S.CreateWalkable();
            Assert.IsTrue(area.Contains(spot), "站著的人在地板上（可走範圍內）");
            Assert.AreEqual(0f, S.FloorAt(spot.z), 1e-6f, "站著的人在 y = 0 那一層（乘客系統照 y = 0 放人）");
            Assert.GreaterOrEqual(Vector3.Distance(spot, S.StartSpot), PassengerCrowd.PlayerStartClearance, "離 start 夠遠（不然乘客系統不會放人）");
            Assert.GreaterOrEqual(Vector3.Distance(spot, S.HeroineRowSpot), PassengerCrowd.HeroineClearance, "離 heroine_row 夠遠");
            Assert.GreaterOrEqual(Vector3.Distance(spot, S.HeroineAisleSpot), PassengerCrowd.HeroineClearance, "離 heroine_aisle 夠遠");
            // 不在「離開」的範圍裡、不擋從 start 到她、到約會座位的路線（站著的人的範圍 0.38 m）
            Vector3 exit = S.ExitCenter;
            float dx = Mathf.Max(0f, Mathf.Abs(spot.x - exit.x) - S.ExitSize.x / 2f);
            float dz = Mathf.Max(0f, spot.z - S.ExitSize.z / 2f);
            Assert.Greater(Mathf.Sqrt(dx * dx + dz * dz), 0.38f + 0.1f, "站著的人離「離開」的按壓目標太近");
            foreach (Vector3[] path in new[] { S.PathToPlayerSeat, S.PathToHeroineRow })
            {
                for (int i = 1; i < path.Length; i++)
                {
                    Vector3 a = path[i - 1], b = path[i];
                    float t = Mathf.Clamp01(Vector3.Dot(spot - a, b - a) / (b - a).sqrMagnitude);
                    Assert.Greater(Vector3.Distance(a + (b - a) * t, spot), 0.38f + 0.12f, $"站著的人擋到第 {i} 段路線");
                }
            }
            Assert.Less(spot.z, S.BackRowZ - S.RearOverhang, "站在最後一排的後面：不在任何座位看銀幕的視線裡");
        }

        // ---- 可走範圍、走得到每一個座位 ----

        /// <summary>一排座位的一塊（座墊、扶手、側板、椅背）在地板上佔的長方形（世界的 x、z）。</summary>
        static IEnumerable<Rect> RowFootprints(int row)
        {
            float z = S.RowZ(row);
            yield return Rect.MinMaxRect(-S.BlockOuterX, z - S.RearOverhang, -S.BlockInnerX, z + S.CushionDepth / 2f);
            yield return Rect.MinMaxRect(S.BlockInnerX, z - S.RearOverhang, S.BlockOuterX, z + S.CushionDepth / 2f);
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
                    foreach (Rect seats in RowFootprints(row))
                    {
                        Rect grown = Rect.MinMaxRect(seats.xMin - head, seats.yMin - head, seats.xMax + head, seats.yMax + head);
                        Assert.IsFalse(r.Overlaps(grown), $"可走範圍 {r} 離第 {row} 排座位 {seats} 不到 {head} m");
                    }
                }
                Assert.LessOrEqual(r.yMax, S.StageFrontZ - head, "可走範圍伸到矮台");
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
            // 排間的通道從西側走道一路接到東側走道（經過中間走道）
            for (int row = 1; row < S.RowCount; row++)
            {
                (float zMin, float zMax) = S.RowAisle(row);
                float z = (zMin + zMax) / 2f;
                for (float x = -S.SideWallInner + S.WallMargin + 0.01f; x < S.SideWallInner - S.WallMargin; x += 0.05f)
                    Assert.IsTrue(area.Contains(new Vector3(x, 0f, z)), $"第 {row} 排前面的通道在 x = {x:F2} 斷掉了");
            }
        }

        /// <summary>
        /// 每一個座位都走得到（交辦第 4 點：座位都在可走範圍接得到的地方）：從 start 沿著可走範圍（每 5 公分一格）走得到每一個座位站起來的位置；
        /// 一路上地板的高度只在每一階的前緣變，一次最多 0.20 m（一階）；站起來的地方就是那一排自己那一層。
        /// </summary>
        [Test]
        public void EverySeat_CanBeReachedOnFoot_FromStart_DownTheAisleSteps()
        {
            RectWalkableArea area = S.CreateWalkable();
            const float grid = 0.05f;
            (int, int) Cell(Vector3 p) => (Mathf.RoundToInt(p.x / grid), Mathf.RoundToInt(p.z / grid));
            Vector3 Point((int x, int z) c) => new Vector3(c.x * grid, 0f, c.z * grid);
            var visited = new HashSet<(int, int)> { Cell(S.StartSpot) };
            var queue = new Queue<(int, int)>(visited);
            float maxStep = 0f;
            while (queue.Count > 0)
            {
                (int x, int z) = queue.Dequeue();
                Vector3 from = Point((x, z));
                foreach ((int dx, int dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    (int, int) next = (x + dx, z + dz);
                    if (visited.Contains(next) || !area.Contains(Point(next))) continue;
                    maxStep = Mathf.Max(maxStep, Mathf.Abs(S.FloorAt(Point(next).z) - S.FloorAt(from.z)));
                    visited.Add(next);
                    queue.Enqueue(next);
                }
            }
            Assert.LessOrEqual(maxStep, 0.20f + 1e-4f, $"走一格地板最多變 {maxStep:F3} m（一階）");
            foreach (S.Seat seat in S.Seats)
            {
                Vector3 stand = seat.StandPosition;
                (int cx, int cz) = Cell(stand);
                bool reached = false;
                for (int dx = -1; dx <= 1 && !reached; dx++)
                    for (int dz = -1; dz <= 1 && !reached; dz++)
                        reached = visited.Contains((cx + dx, cz + dz));
                Assert.IsTrue(reached, $"第 {seat.Row} 排第 {seat.Index} 個站起來的位置 {stand} 從 start 走不到");
                Assert.AreEqual(seat.Floor, S.FloorAt(stand.z), 1e-6f, $"第 {seat.Row} 排第 {seat.Index} 個站起來的地方不在自己那一層");
            }
        }

        [Test]
        public void WalkHeight_FollowsTheSteps_Smoothly_AndTheDateFlowStaysAtZero()
        {
            float last = S.WalkHeightAt(0f);
            for (float z = 0.01f; z <= S.Depth; z += 0.01f)
            {
                float y = S.WalkHeightAt(z);
                Assert.LessOrEqual(Mathf.Abs(y - last), 0.03f, $"z = {z:F2} 的鏡頭高度一下變了 {Mathf.Abs(y - last):F3} m");
                Assert.That(y, Is.InRange(S.LowestFloor - 1e-5f, 1e-5f));
                last = y;
            }
            for (int row = 0; row < S.RowCount; row++)
            {
                S.Seat seat = S.SeatAt(row, 0);
                Assert.AreEqual(seat.Floor, S.WalkHeightAt(seat.StandPosition.z), 1e-5f, $"第 {row} 排站起來的位置：鏡頭在那一層");
                Assert.AreEqual(seat.Floor, S.WalkHeightAt(seat.Center.z), 1e-5f, $"第 {row} 排坐著：鏡頭在那一層");
            }
            foreach (Vector3 p in new[] { S.StartSpot, S.HeroineRowSpot, S.HeroineAisleSpot, S.StandingSpot, S.PlayerDateSeat.SitPosition, S.PlayerDateSeat.StandPosition })
                Assert.AreEqual(0f, S.WalkHeightAt(p.z), 1e-6f, $"{p}：約會的流程（入口、她、約會的座位）都在 y = 0");
            foreach (Vector3[] path in new[] { S.PathToHeroineRow, S.PathToPlayerSeat })
                for (int i = 1; i < path.Length; i++)
                    for (int k = 0; k <= 20; k++)
                        Assert.AreEqual(0f, S.WalkHeightAt(Vector3.Lerp(path[i - 1], path[i], k / 20f).z), 1e-6f, "從 start 到她、到約會座位，一路都在 y = 0");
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

        // ---- 銀幕上的畫面（交辦第 3 點：照新的比例畫，不能被拉扁） ----

        [Test]
        public void Picture_UsesTheScreenAspect_AndSquareAveragingCells()
        {
            var picture = new CinemaPicture(S.ScreenAspect);
            Assert.AreEqual(S.ScreenWidth / S.ScreenHeight, picture.Aspect, 1e-4f, "畫面的寬高比 = 銀幕的寬高比");
            // 每一段在整個循環裡都畫得出東西，形狀的中心都在畫面的寬度附近（照新的比例重新排過，沒有整個跑到畫面外）
            for (int segment = 0; segment < CinemaReel.Segments.Length; segment++)
            {
                for (float t = 0f; t < CinemaReel.Segments[segment].Duration; t += 2f)
                {
                    picture.Clear();
                    CinemaReel.Compose(picture, segment, t, 1f);
                    Assert.Greater(picture.ShapeCount, 0);
                    for (int i = 0; i < picture.ShapeCount; i++)
                        Assert.That(picture.ShapeA[i].x, Is.InRange(-1.0f, S.ScreenAspect + 1.0f), $"第 {segment} 段第 {t} 秒的第 {i} 個形狀");
                    Color average = picture.Average();
                    Assert.Greater(average.maxColorComponent, 0f);
                }
            }
            // 算平均的格子是正方形（形狀都比兩格寬，平均值不會跟著格子跳）
            int rows = 20, columns = Mathf.RoundToInt(rows * S.ScreenAspect);
            Assert.AreEqual(1f / rows, S.ScreenAspect / columns, 0.002f, "格子的寬 ≈ 高");
        }
    }
}
