using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using S = Homebound.Runtime.Locations.CafeSpec;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 咖啡廳（地點 cafe）的規格：只測 <see cref="CafeSpec"/> 的數字——尺寸在查到的範圍內、家具互不重疊、
    /// 可走範圍和家具保持距離、每個座位站起來的位置走得到、約會那一桌和 heroine_table 的距離符合介面的要求。
    /// 實際建出來之後的檢查在 PlayMode 的 CafePlayTests。
    /// </summary>
    public class CafeSpecTests
    {
        // ---- 房間、尺寸 ----

        [Test]
        public void Room_WidthIsTheWidestCrossSection_AndTheSeatCountFitsTheFloorArea()
        {
            float westSide = S.ChairBackFromWall;
            float counterSide = S.CounterDepth + S.StaffAisleWidth + S.BackCounterDepth;
            Assert.AreEqual(S.Width, westSide + S.CounterAisleWidth + counterSide, 1e-3f, "室內寬 = 西側桌椅 + 吧台前的走道 + 吧台");
            Assert.AreEqual(S.HalfWidth - counterSide, S.CounterFrontX, 1e-3f, "吧台正面的位置就是 檯面 + 工作走道 + 後櫃");
            Assert.GreaterOrEqual(S.CeilingHeight, 2.1f, "天花板不低於法定下限 2.1 m");
            Assert.That(S.CeilingHeight, Is.InRange(2.4f, 2.8f), "一般店舖的天花板高度");

            Assert.AreEqual(16, S.Seats.Length, "16 席");
            Assert.That(S.Seats.Length, Is.InRange(14, 20), "交接要求 14–20 席");
            float perTsubo = S.Seats.Length / (S.FloorArea / S.SquareMetersPerTsubo);
            Assert.That(perTsubo, Is.InRange(1.0f, 1.5f), $"每坪 {perTsubo:F2} 席（建議 1.2–1.5；吧台佔了四分之一，所以寬鬆一點）");
        }

        /// <summary>
        /// 吧台（交辦 2026-12-09 指定）：檯面總長至少 3.0 m、深至少 0.70 m、高 0.90 m 左右；吧台後面留淨寬至少 0.9 m 的工作走道，
        /// 這一版不在可走範圍內，但已經留好位置（之後加進可走範圍不用搬家具）。
        /// </summary>
        [Test]
        public void Counter_TopAndWorkAisle_FollowTheRequestedSizes()
        {
            Assert.GreaterOrEqual(S.CounterTopLength, 3.0f, $"吧台檯面總長 {S.CounterTopLength:F2} m");
            Assert.GreaterOrEqual(S.CounterWest.SizeZ, 3.0f, $"面向主走道的西段單獨就有 {S.CounterWest.SizeZ:F2} m");
            Assert.GreaterOrEqual(S.CounterDepth, 0.70f, "檯面深");
            Assert.AreEqual(S.CounterDepth, S.CounterWest.SizeX, 1e-4f);
            Assert.AreEqual(S.CounterDepth, S.CounterSouth.SizeZ, 1e-4f);
            Assert.That(S.CounterHeight, Is.InRange(0.85f, 0.95f), "檯面高 0.90 左右");
            Assert.AreEqual(S.CounterHeight, S.CounterWest.Height, 1e-4f);
            Assert.AreEqual(S.CounterHeight, S.CounterSouth.Height, 1e-4f);

            Rect work = S.CounterWorkArea;
            Assert.GreaterOrEqual(work.width, 0.90f - 1e-4f, $"吧台後面的工作走道淨寬 {work.width:F2} m");
            Assert.AreEqual(S.StaffAisleWidth, work.width, 1e-4f);
            Assert.GreaterOrEqual(work.height, S.CounterWest.SizeZ, "工作走道和吧台西段一樣長（或更長）");
            Assert.AreEqual(S.CounterWest.XMax, work.xMin, 1e-4f, "工作走道緊貼吧台的內側");
            Assert.AreEqual(S.BackCounter.XMin, work.xMax, 1e-4f, "另一側是後櫃");
            foreach (S.Footprint f in S.Furniture)
            {
                Assert.IsFalse(f.Overlaps(work), $"{f.Name} 擋在吧台後面的工作走道上");
                if (f.Name != S.StaffGate.Name) Assert.IsFalse(f.Overlaps(S.CounterEntry), $"{f.Name} 擋在進吧台的通道上");
            }
            Assert.GreaterOrEqual(S.CounterEntry.height, 0.80f, "進吧台的通道寬");
            Assert.IsTrue(S.StaffGate.Overlaps(S.CounterEntry), "通道現在由矮門擋住");

            // 這一版客人不進吧台：工作走道和通道都不在可走範圍內
            RectWalkableArea area = S.CreateWalkable();
            for (float x = work.xMin; x <= work.xMax; x += 0.1f)
                for (float z = work.yMin; z <= work.yMax; z += 0.1f)
                    Assert.IsFalse(area.Contains(new Vector3(x, 0f, z)), $"吧台裡面的 ({x:F2}, {z:F2}) 這一版不能走");
            Assert.IsFalse(area.Contains(new Vector3(S.CounterEntry.center.x, 0f, S.CounterEntry.center.y)));
        }

        [Test]
        public void CounterEquipment_PlaceholdersFitOnTheCounter_SideBySide()
        {
            S.Equipment[] equipment = S.CounterEquipment;
            Assert.AreEqual(2, equipment.Count(e => !e.IsGrinder), "兩台義式咖啡機");
            Assert.AreEqual(2, equipment.Count(e => e.IsGrinder), "兩台磨豆機");
            float cursor = S.RegisterToZ;
            foreach (S.Equipment e in equipment)
            {
                Assert.GreaterOrEqual(e.FromZ, cursor - 1e-4f, $"{e.Name}（z = {e.CenterZ}）和前一台重疊");
                Assert.LessOrEqual(e.Depth, S.CounterDepth, $"{e.Name} 比檯面深");
                if (e.IsGrinder)
                {
                    Assert.That(e.Width, Is.InRange(0.22f, 0.26f), "磨豆機寬約 24 公分");
                    Assert.That(e.Depth, Is.InRange(0.34f, 0.41f), "磨豆機深 34–41 公分");
                    Assert.That(e.Height, Is.InRange(0.63f, 0.83f), "磨豆機高 63–83 公分");
                }
                else
                {
                    Assert.That(e.Width, Is.InRange(0.80f, 0.83f), "義式咖啡機寬 80–83 公分");
                    Assert.That(e.Depth, Is.InRange(0.65f, 0.69f), "義式咖啡機深 65–69 公分");
                    Assert.That(e.Height, Is.InRange(0.50f, 0.78f), "義式咖啡機高 50–78 公分");
                }
                cursor = e.ToZ;
            }
            Assert.LessOrEqual(cursor, S.PourOverFromZ + 1e-4f, "最後一台器材和手沖區重疊");
            Assert.GreaterOrEqual(S.RegisterFromZ, S.CounterWest.ZMin - 1e-4f);
            Assert.LessOrEqual(S.PourOverToZ, S.CounterWest.ZMax + 1e-4f);
            Assert.GreaterOrEqual(S.PourOverToZ - S.PourOverFromZ, 0.5f, "手沖區至少 0.5 m 長");
        }

        [Test]
        public void Furniture_DimensionsAreInsideTheSourcedRanges()
        {
            Assert.That(S.TableHeight, Is.InRange(0.70f, 0.73f), "桌面高 TH700–730");
            Assert.That(S.TableHeight - S.ChairSeatHeight, Is.InRange(0.25f, 0.30f), "椅子的差尺 250–300 mm");
            Assert.That(S.TableHeight - S.BanquetteSeatHeight, Is.InRange(0.25f, 0.30f), "卡座的差尺 250–300 mm");
            Assert.That(S.TableWidth, Is.EqualTo(0.60f).Within(1e-4f), "兩人桌 W600");
            Assert.That(S.TableDepth, Is.EqualTo(0.60f).Within(1e-4f), "兩人桌 D600");
            Assert.That(S.TableGap, Is.InRange(0.40f, 0.6001f), "桌與桌的間隔 400–600 mm");

            Assert.That(S.ChairSeatHeight, Is.InRange(0.43f, 0.46f), "椅子的座面高（SH430–450；交接 0.43–0.45，合併後為了 R16 改成和電車長椅一樣的 0.46）");
            Assert.That(S.ChairWidth, Is.InRange(0.43f, 0.49f), "椅子外形寬 W430–490");
            Assert.That(S.ChairDepth, Is.InRange(0.47f, 0.535f), "椅子外形深 D470–535");
            Assert.That(S.ChairBackTop, Is.InRange(0.72f, 0.84f), "椅子外形高 H720–840");
            Assert.That(S.ChairBackFromWall - S.TableFarFromWall, Is.InRange(0.45f, 0.50f), "坐著時桌緣到椅背 45–50 cm");

            Assert.That(S.BanquetteSeatHeight, Is.InRange(0.42f, 0.46f), "卡座的座面高（SH420–450；交接 0.42–0.44，合併後為了 R16 改成和電車長椅一樣的 0.46）");
            // R16：穿裙子的乘客坐在比電車長椅低的座位上，低角度檢查沒過（2026-12-09 量的）。要改低，先重跑完整格點
            Assert.AreEqual(Homebound.Runtime.Locations.TrainCarSpec.SeatSurfaceHeight, S.BanquetteSeatHeight, 1e-4f, "卡座的座面要和電車長椅一樣高（R16 檢查過的高度）");
            Assert.AreEqual(Homebound.Runtime.Locations.TrainCarSpec.SeatSurfaceHeight, S.ChairSeatHeight, 1e-4f, "椅子的座面要和電車長椅一樣高（R16 檢查過的高度）");
            Assert.That(S.BanquetteDepth, Is.InRange(0.55f, 0.65f), "卡座的深度 550–650 mm");
            Assert.That(S.BanquetteCellWidth, Is.InRange(0.50f, 0.60f), "卡座每人寬 500–600 mm");
            Assert.That(S.BanquetteBackTop, Is.InRange(0.80f, 1.00f), "卡座靠背頂端 H800–1000");
            Assert.Less(S.BanquetteBackTop, S.SideWindowSill, "西牆的窗台在卡座靠背上方");

            Assert.That(S.StaffAisleWidth, Is.InRange(0.80f, 1.00f), "吧台內側的走道 80–100 cm");
            Assert.That(S.BackCounterHeight, Is.InRange(0.80f, 0.85f), "作業台 80–85 cm");
            Assert.That(S.BackCounterDepth, Is.InRange(0.45f, 0.60f), "後櫃深（檯下冷藏櫃 450–600 mm）");
            Assert.AreEqual(1.20f, S.ShowcaseLength, 1e-4f, "糕點櫃 W1200");
            Assert.AreEqual(0.50f, S.ShowcaseDepth, 1e-4f, "糕點櫃 D500");
            Assert.AreEqual(1.15f, S.ShowcaseHeight, 1e-4f, "糕點櫃 H1150");
            Assert.That(S.PendantAboveTable, Is.InRange(0.60f, 0.80f), "吊燈下緣離桌面 60–80 cm");
            Assert.GreaterOrEqual(S.DoorWidth, 0.80f, "出入口寬 800 mm 以上");
            Assert.Less(S.DoorHeight, S.CeilingHeight - 0.3f);
        }

        [Test]
        public void Seats_AreAllOrdinaryHeight_HalfBanquetteHalfChair()
        {
            Assert.AreEqual(8, S.Tables.Length, "8 組桌椅");
            Assert.AreEqual(8, S.Seats.Count(s => s.Kind == S.SeatKind.Banquette), "卡座 8 格");
            Assert.AreEqual(8, S.Seats.Count(s => s.Kind == S.SeatKind.Chair), "椅子 8 張");
            foreach (S.Seat seat in S.Seats)
            {
                Assert.That(seat.SurfaceHeight, Is.InRange(0.42f, 0.46f), $"{seat.Name} {seat.Center} 的座面高：不能有高腳椅、吧台椅");
                Assert.AreEqual(1f, seat.Facing.magnitude, 1e-4f);
                Assert.AreEqual(0f, seat.Facing.y, 1e-6f);
                Assert.Greater(seat.HipsBackOffset, 0f, "有靠背：臀部位置比座墊中心往後");
            }
        }

        // ---- 約會那一桌 ----

        [Test]
        public void DateSeats_FaceEachOtherAcrossTheTable_ByTheWindow()
        {
            Assert.AreEqual(1, S.Seats.Count(s => s.Name == S.HeroineDateSeatName), "date_seat_heroine 只有一個");
            Assert.AreEqual(1, S.Seats.Count(s => s.Name == S.PlayerDateSeatName), "date_seat_player 只有一個");
            S.Seat her = S.HeroineDateSeat;
            S.Seat player = S.PlayerDateSeat;
            Assert.AreEqual(S.SeatKind.Banquette, her.Kind, "她坐靠牆的卡座（前面封住）");
            Assert.AreEqual(S.SeatKind.Chair, player.Kind, "玩家坐走道側的椅子");
            Assert.Less(Vector3.Dot(her.Facing, player.Facing), -0.999f, "兩個座位面對面");
            Assert.Greater(Vector3.Dot(her.Facing, (player.Center - her.Center).normalized), 0.999f, "她正對著玩家的座位");

            S.Footprint table = S.DateTable.TableFootprint;
            Vector3 middle = (her.Center + player.Center) / 2f;
            Assert.IsTrue(table.Area.Contains(new Vector2(middle.x, middle.z)), "兩個座位中間是桌子");
            Assert.Less(table.XMin - (-S.HalfWidth), 0.05f, "桌子貼著西牆的窗");
            (float from, float to) = S.SideWindowBays[S.SideWindowBays.Length - 1];
            Assert.That(table.ZMin, Is.GreaterThan(from), "約會桌在西牆最北邊那一格窗的範圍內");
            Assert.That(table.ZMax, Is.LessThan(to));
            Assert.Less(S.SideWindowSill, FirstPersonSeatedEye, "坐著的視線比窗台高，看得到窗外");
        }

        const float FirstPersonSeatedEye = 1.15f;

        [Test]
        public void HeroineTable_IsWithinOneMeterOfBothDateSeats_ButDoesNotBlockThePlayersSeat()
        {
            Vector3 spot = S.HeroineTableSpot;
            S.Seat her = S.HeroineDateSeat;
            S.Seat player = S.PlayerDateSeat;
            float toHer = Vector3.Distance(spot, her.SitPosition);
            float toPlayer = Vector3.Distance(spot, player.SitPosition);
            Assert.LessOrEqual(toHer, 0.95f, $"date_seat_heroine 離 heroine_table {toHer:F3} m（合約 1.0 m 以內，留 5 公分）");
            Assert.LessOrEqual(toPlayer, 0.95f, $"date_seat_player 離 heroine_table {toPlayer:F3} m（合約 1.0 m 以內，留 5 公分）");
            Assert.Less(Mathf.Max(toHer, toPlayer), PassengerCrowd.HeroineClearance, "兩個約會座位都在乘客系統留空的範圍內");

            // 她站在 heroine_table 時（走路範圍半徑 0.6 m），玩家的座位和站起來的位置都要在範圍外：SeatSpot.CanSit、CanLeave 才會通過
            float keepOut = CharacterPresence.DefaultKeepOutRadius;
            Assert.Greater(toPlayer, keepOut + 0.1f, "她站在桌邊時，玩家的座位在她的走路範圍外");
            float standToHer = Vector3.Distance(spot, player.StandPosition);
            Assert.GreaterOrEqual(standToHer, 0.75f, $"玩家站起來的位置離 heroine_table {standToHer:F3} m（要大於 {keepOut} m，留一點餘裕）");

            // 面向桌子，站在桌子東邊的走道上
            Vector3 facing = Quaternion.Euler(0f, S.HeroineTableYaw, 0f) * Vector3.forward;
            Vector3 toTable = S.DateTable.TableCenter - spot;
            toTable.y = 0f;
            Assert.Greater(Vector3.Dot(facing, toTable.normalized), 0.95f, "heroine_table 面向約會桌");
            Assert.GreaterOrEqual(S.DateTable.TableFootprint.DistanceTo(spot), 0.25f + 0.1f, "她（身體半徑約 0.25 m）不會站進桌子裡");
            Assert.GreaterOrEqual(S.DateBanquette.DistanceTo(spot), 0.25f + 0.03f, "她不會站進卡座裡");
            Assert.IsTrue(S.CreateWalkable().Contains(spot), "heroine_table 在可走範圍內");
        }

        [Test]
        public void PlayersDateSeat_StandsUpSidewaysIntoTheAisle()
        {
            S.Seat player = S.PlayerDateSeat;
            Assert.AreNotEqual(0f, player.StandSideOffset, "前面是桌子：standSideOffset 要往走道那一邊");
            Vector3 stand = player.StandPosition;
            Assert.Greater(stand.x, player.SitPosition.x + 0.5f, "走道在約會桌的東邊");
            Assert.Greater(Vector3.Dot(player.Right, Vector3.right), 0.999f, "玩家面向北，右手邊是東");
            Assert.Greater(player.StandSideOffset, 0f, "往右手邊（東邊的走道）站起來");
            Assert.LessOrEqual(Vector3.Dot(stand - player.SitPosition, player.Facing), 0f, "不會往前站進桌子裡");
            Assert.GreaterOrEqual(S.DateTable.TableFootprint.DistanceTo(stand), S.FurnitureClearance);
            Assert.GreaterOrEqual(S.DateTable.ChairFootprint.DistanceTo(stand), S.FurnitureClearance);

            // 她坐著時（走路範圍是臀部到膝蓋往外 0.35 m），玩家站起來的位置也不在裡面
            S.Seat her = S.HeroineDateSeat;
            Vector3 hips = her.Center - her.Facing * her.HipsBackOffset;
            Vector3 knees = hips + her.Facing * 0.45f;
            Assert.Greater(DistanceToSegment(stand, hips, knees), KeepOutZone.SeatedWalkRadius + 0.1f, "她坐著時，玩家站起來的位置不在她的範圍內");
            Assert.Greater(DistanceToSegment(player.SitPosition, hips, knees), KeepOutZone.SeatedWalkRadius + 0.1f, "她坐著時，玩家的座位不在她的範圍內");
        }

        [Test]
        public void OnlyTheTwoDateSeats_AreInsideTheHeroineClearance()
        {
            List<S.Seat> reserved = S.Seats.Where(s => Vector3.Distance(s.SitPosition, S.HeroineTableSpot) < PassengerCrowd.HeroineClearance).ToList();
            CollectionAssert.AreEquivalent(new[] { S.HeroineDateSeatName, S.PlayerDateSeatName }, reserved.Select(s => s.Name),
                "乘客系統留空的只有約會那兩個位子，其他 14 個都可以坐客人");
        }

        // ---- 家具的配置 ----

        [Test]
        public void Furniture_IsInsideTheRoom_AndDoesNotOverlap()
        {
            S.Footprint[] furniture = S.Furniture;
            Assert.AreEqual(9 + 2 * S.Tables.Length, furniture.Length);
            Assert.AreEqual(furniture.Length, furniture.Select(f => f.Name).Distinct().Count(), "每件家具的名字都不一樣（碰撞體用這個名字）");
            foreach (S.Footprint f in furniture)
            {
                Assert.GreaterOrEqual(f.XMin, -S.HalfWidth - 1e-4f, f.Name);
                Assert.LessOrEqual(f.XMax, S.HalfWidth + 1e-4f, f.Name);
                Assert.GreaterOrEqual(f.ZMin, 0f, f.Name);
                Assert.LessOrEqual(f.ZMax, S.Depth + 1e-4f, f.Name);
                Assert.Greater(f.Height, 0.2f, $"{f.Name} 高過 0.2 m（共通檢查才會把它當成實心的東西）");
                Assert.LessOrEqual(f.Height, S.CeilingHeight, f.Name);
            }
            var tucked = new HashSet<(string, string)>();
            foreach (S.TableSet t in S.Tables) tucked.Add((t.TableFootprint.Name, t.ChairFootprint.Name));
            for (int i = 0; i < furniture.Length; i++)
            {
                for (int j = i + 1; j < furniture.Length; j++)
                {
                    S.Footprint a = furniture[i], b = furniture[j];
                    if (!a.Overlaps(b)) continue;
                    // 只有「椅子的座面前緣伸進自己那張桌子底下」算正常
                    Assert.IsTrue(tucked.Contains((a.Name, b.Name)) || tucked.Contains((b.Name, a.Name)), $"{a.Name} 和 {b.Name} 重疊");
                }
            }
        }

        [Test]
        public void TableSets_LineUpFromTheWall_AndTheBanquettesCoverTheirSeats()
        {
            foreach (S.TableSet t in S.Tables)
            {
                S.Footprint table = t.TableFootprint;
                S.Footprint chair = t.ChairFootprint;
                Assert.AreEqual(S.TableWidth * S.TableDepth, table.SizeX * table.SizeZ, 1e-3f, t.Name);
                Assert.AreEqual(S.ChairWidth * S.ChairDepth, chair.SizeX * chair.SizeZ, 1e-3f, t.Name);
                Vector3 seat = t.BanquetteSeatCenter;
                Vector3 chairSeat = t.ChairSeatCenter;
                Assert.IsTrue(chair.Area.Contains(new Vector2(chairSeat.x, chairSeat.z)), $"{t.Name}：椅子的座面在椅子的佔地裡");
                S.Footprint banquette = new[] { S.WestBanquette, S.EastBanquette, S.DateBanquette }
                    .FirstOrDefault(b => b.Area.Contains(new Vector2(seat.x, seat.z)));
                Assert.IsNotNull(banquette.Name, $"{t.Name}：卡座的座位不在任何一段卡座上");
                // 這一格整個都在卡座上
                Vector3 half = Vector3.Cross(Vector3.up, t.BanquetteFacing) * (S.BanquetteCellWidth / 2f);
                foreach (Vector3 corner in new[] { seat + half, seat - half })
                    Assert.LessOrEqual(banquette.DistanceTo(corner), 1e-4f, $"{t.Name}：卡座的那一格超出卡座");
            }
        }

        // ---- 可走範圍 ----

        [Test]
        public void Walkable_KeepsItsDistanceFromEveryFootprint_TheWalls_AndTheExit()
        {
            RectWalkableArea area = S.CreateWalkable();
            Bounds exit = new Bounds(S.ExitCenter, S.ExitSize);
            int inside = 0;
            for (float x = -S.HalfWidth; x <= S.HalfWidth + 1e-4f; x += 0.05f)
            {
                for (float z = 0f; z <= S.Depth + 1e-4f; z += 0.05f)
                {
                    var p = new Vector3(x, 0f, z);
                    if (!area.Contains(p)) continue;
                    inside++;
                    foreach (S.Footprint f in S.Furniture)
                        Assert.GreaterOrEqual(f.DistanceTo(p), S.FurnitureClearance - 2e-3f, $"可走範圍的 {p} 離 {f.Name} 太近");
                    foreach (Vector3 plant in S.WindowPlants)
                        Assert.GreaterOrEqual(Vector3.Distance(p, plant), S.WindowPlantRadius + S.FurnitureClearance - 2e-3f, $"可走範圍的 {p} 離盆栽太近");
                    Assert.GreaterOrEqual(S.HalfWidth - Mathf.Abs(x), S.WallMargin - 1e-3f, $"{p} 離側牆太近");
                    Assert.GreaterOrEqual(S.Depth - z, S.WallMargin - 1e-3f, $"{p} 離北牆太近");
                    Assert.GreaterOrEqual(z, S.DoorWallMargin - 1e-3f, $"{p} 離店門那面牆太近");
                    Assert.GreaterOrEqual(z - exit.max.z, 0.12f, $"{p} 會讓鏡頭進到「離開」的按壓目標裡");
                    Assert.IsFalse(x > S.CounterFrontX && z > S.CounterSouthZ, $"{p} 在吧台裡面");
                }
            }
            Assert.Greater(inside, 2500, "取樣點（每 5 公分一點）要有夠多在可走範圍內");
        }

        [Test]
        public void Aisles_AreAtLeastNinetyCentimetersWide()
        {
            Assert.GreaterOrEqual(S.MainAisleWidth, 0.9f, $"主走道（兩排椅背之間）{S.MainAisleWidth:F2} m");
            Assert.GreaterOrEqual(S.CounterAisleWidth, 0.9f, $"吧台前的走道 {S.CounterAisleWidth:F2} m");
            Assert.That(S.CounterAisleWidth, Is.InRange(1.2f, 1.6f), "客人和店員會交會的走道約 1.2 m 以上");
            Assert.GreaterOrEqual(S.DateAisleWidth, 0.9f, $"約會桌旁的走道 {S.DateAisleWidth:F2} m");
            // 約會桌的椅背到花台之間：拉開椅子、站起來的空間
            float behindDateChair = S.DateTable.ChairFootprint.ZMin - S.Planter.ZMax;
            Assert.GreaterOrEqual(behindDateChair, 0.45f, $"約會桌椅背後面留 {behindDateChair:F2} m");
            // 店門正對主走道：門的範圍、「離開」的範圍都在兩排椅背之間
            float aisleWest = -S.HalfWidth + S.ChairBackFromWall, aisleEast = S.HalfWidth - S.ChairBackFromWall;
            Assert.GreaterOrEqual(S.DoorLeftX, aisleWest);
            Assert.LessOrEqual(S.DoorRightX, aisleEast);
            Assert.GreaterOrEqual(S.ExitCenter.x - S.ExitSize.x / 2f, aisleWest - 1e-3f, "「離開」的按壓目標不伸進西排的座位");
            Assert.LessOrEqual(S.ExitCenter.x + S.ExitSize.x / 2f, aisleEast + 1e-3f, "「離開」的按壓目標不伸進東排的座位");
        }

        [Test]
        public void ExitBehindStart_IsTheDoor_AndNothingStandsInIt()
        {
            Vector3 exit = S.ExitCenter;
            Assert.AreEqual(0f, exit.z, 1e-4f, "start 正後方 1.0 m 就是店門那面牆");
            Assert.AreEqual(S.DoorCenterX, exit.x, 1e-4f, "門在 start 的正後方");
            Assert.AreEqual(S.ExitHeight, exit.y, 1e-4f);
            Assert.AreEqual(1.0f, S.StartSpot.z, 1e-4f, "start 在店門內側 1.0 m");
            Assert.AreEqual(0f, S.StartYaw, 1e-4f, "start 面向店內（+Z）");
            Assert.IsTrue(S.CreateWalkable().Contains(S.StartSpot));

            var box = new S.Footprint("離開", exit.x - S.ExitSize.x / 2f, exit.x + S.ExitSize.x / 2f, 0f, S.ExitSize.z / 2f, 2.4f);
            foreach (S.Footprint f in S.Furniture) Assert.IsFalse(box.Overlaps(f), $"{f.Name} 伸進「離開」的按壓目標");
            foreach (Vector3 plant in S.WindowPlants) Assert.Greater(box.DistanceTo(plant), S.WindowPlantRadius, "盆栽伸進「離開」的按壓目標");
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
                Assert.IsFalse(area.Contains(seat.SitPosition), $"{seat.Name}：座位本身在家具上，不在可走範圍裡");
                foreach (S.Footprint f in S.Furniture)
                    Assert.GreaterOrEqual(f.DistanceTo(stand), S.FurnitureClearance - 1e-3f, $"{seat.Name} 站起來的位置離 {f.Name} 太近");
                Assert.AreNotEqual(0f, seat.StandSideOffset, $"{seat.Name}：前面有桌子，一律往旁邊站");
                Assert.Less(Mathf.Abs(Vector3.Dot(stand - seat.SitPosition, seat.Right)), 0.7f);
            }
            // 兩個人同時從相鄰的座位站起來，站的位置不會是同一個點
            for (int i = 0; i < S.Seats.Length; i++)
                for (int j = i + 1; j < S.Seats.Length; j++)
                    Assert.Greater(Vector3.Distance(S.Seats[i].StandPosition, S.Seats[j].StandPosition), 0.3f,
                        $"{S.Seats[i].Name} {S.Seats[i].Center} 和 {S.Seats[j].Name} {S.Seats[j].Center} 站起來的位置幾乎重疊");
        }

        [Test]
        public void SeatedNeighbours_DoNotBlockStandingUp()
        {
            // 隔壁桌坐著人（走路範圍 = 臀部到膝蓋往外 0.35 m）時，自己站起來的位置不在他的範圍內
            foreach (S.Seat seat in S.Seats)
            {
                foreach (S.Seat other in S.Seats)
                {
                    if (other.Center == seat.Center) continue;
                    Vector3 hips = other.Center - other.Facing * other.HipsBackOffset;
                    Vector3 knees = hips + other.Facing * 0.45f;
                    Assert.Greater(DistanceToSegment(seat.StandPosition, hips, knees), KeepOutZone.SeatedWalkRadius,
                        $"{seat.Name} {seat.Center} 站起來的位置在 {other.Name} {other.Center} 坐著的人的範圍內");
                }
            }
        }

        [Test]
        public void WaitingCustomersAndTheHeroine_DoNotBlockTheWay()
        {
            Assert.That(S.WaitingSpots.Length, Is.InRange(1, 2), "站著等餐的客人 1–2 個");
            RectWalkableArea area = S.CreateWalkable();
            foreach (Vector3 spot in S.WaitingSpots)
            {
                Assert.GreaterOrEqual(Vector3.Distance(spot, S.HeroineTableSpot), PassengerCrowd.HeroineClearance, "等餐的位置不在她身邊留空的範圍內");
                Assert.GreaterOrEqual(Vector3.Distance(spot, S.StartSpot), PassengerCrowd.PlayerStartClearance, "等餐的位置不在玩家起點留空的範圍內");
                Assert.That(S.CounterFrontX - spot.x, Is.InRange(0.3f, 0.45f), "站在吧台前面");
                Assert.That(spot.z, Is.InRange(S.Showcase.ZMin, S.RegisterToZ), "在糕點櫃或收銀前面");
                area.BlockCircle(spot, PassengerPresence.DefaultStandingRadius);
            }
            area.BlockCircle(S.HeroineTableSpot, CharacterPresence.DefaultKeepOutRadius);

            Assert.IsTrue(area.Contains(S.StartSpot));
            HashSet<(int, int)> reachable = Flood(area, S.StartSpot);
            foreach (S.Seat seat in S.Seats)
            {
                // 她自己的座位站起來就是她現在站的地方（heroine_table 旁邊），不算
                if (seat.Name == S.HeroineDateSeatName) continue;
                Assert.IsTrue(Reaches(area, reachable, seat.StandPosition),
                    $"客人站在吧台前、她站在桌邊時，走不到 {seat.Name} {seat.Center} 站起來的位置 {seat.StandPosition}");
            }
            Assert.IsTrue(Reaches(area, reachable, new Vector3(S.DoorCenterX, 0f, S.DoorWallMargin + 0.05f)), "走得回店門");

            // 從約會桌站起來的位置看店門：等餐的客人不在視線上
            Vector3 from = S.PlayerDateSeat.StandPosition;
            Vector3 to = new Vector3(S.ExitCenter.x, 0f, S.ExitCenter.z);
            foreach (Vector3 spot in S.WaitingSpots)
                Assert.Greater(DistanceToSegment(spot, from, to), 0.2f + 0.3f, "等餐的客人（身體半徑 0.2 m）擋住從約會桌看店門的視線");
        }

        [Test]
        public void PathFromStartToTheHeroineTable_IsWalkable()
        {
            Assert.AreEqual(S.StartSpot, S.PathToHeroineTable[0]);
            Assert.AreEqual(S.HeroineTableSpot, S.PathToHeroineTable[S.PathToHeroineTable.Length - 1]);
            Vector3 end = Walk(S.CreateWalkable(), S.PathToHeroineTable);
            Assert.Less(Vector3.Distance(end, S.HeroineTableSpot), 0.02f);
        }

        [Test]
        public void Lights_AreInsideTheRoom_AndPendantsHangAboveSeatedEyes()
        {
            Bounds room = S.InteriorBounds;
            Assert.IsTrue(room.Contains(S.MainLightPosition));
            Assert.IsTrue(room.Contains(S.CounterLightPosition));
            Assert.Greater(S.PendantBottom, FirstPersonSeatedEye + 0.25f, "吊燈的燈罩比坐著的視線高，不擋住對面的人");
            Assert.Less(S.PendantBottom, 1.7f);
        }

        // ---- 小工具 ----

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
                for (int guard = 0; guard < 2000 && (target - p).sqrMagnitude > 1e-6f; guard++)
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
