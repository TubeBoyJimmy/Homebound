using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using S = Homebound.Runtime.Locations.RestaurantSpec;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 餐廳（地點 restaurant）的規格：只測 <see cref="RestaurantSpec"/> 的數字——合約的名稱、座位的尺寸（座面高、座墊深、膝蓋的規則、桌下的淨空）、
    /// 約會桌（面對面、桌子在中間、靠窗）、放餐點的位置、heroine_table 的距離、可走範圍（和家具、牆、「離開」保持距離，走道夠寬，走得到每個座位）、
    /// 查到的尺寸。實際建出來之後的檢查在 PlayMode 的 RestaurantPlayTests。
    /// </summary>
    public class RestaurantSpecTests
    {
        // ---- 合約 ----

        [Test]
        public void Contract_NamesAreExactlyAsAgreed()
        {
            Assert.AreEqual("restaurant", S.LocationId);
            Assert.AreEqual("餐廳", S.DisplayName);
            Assert.AreEqual("date_seat_heroine", S.HeroineDateSeatName);
            Assert.AreEqual("date_seat_player", S.PlayerDateSeatName);
            Assert.AreEqual("heroine_table", S.HeroineTableSpawnId);
            Assert.AreEqual("dish_spot_heroine", S.HeroineDishSpotName);
            Assert.AreEqual("dish_spot_player", S.PlayerDishSpotName);
            Assert.AreEqual(1, S.Seats.Count(s => s.Name == S.HeroineDateSeatName));
            Assert.AreEqual(1, S.Seats.Count(s => s.Name == S.PlayerDateSeatName));
            Assert.IsTrue(S.Seats.Where(s => !s.IsDate).All(s => s.Name == "座位"), "其他座位的物件名稱是「座位」");
            Assert.IsTrue(S.HeroineTableSpawnId.StartsWith("heroine_"));
            CollectionAssert.AreEquivalent(new[] { "Omurice", "HamburgSteak", "Pasta" }, System.Enum.GetNames(typeof(RestaurantDish)));
        }

        // ---- 座位 ----

        [Test]
        public void Seats_AreTrainBenchHeight_WithTheContractDepth_AndKneesClearTheFrontEdge()
        {
            Assert.AreEqual(0.362f, S.ThighLength, 1e-6f);
            Assert.AreEqual(0.03f, S.KneeClearance, 1e-6f);
            foreach (S.Seat seat in S.Seats)
            {
                string label = $"{seat.Name} {seat.Center}";
                Assert.AreEqual(TrainCarSpec.SeatSurfaceHeight, seat.SurfaceHeight, 0f, label + "：座面高要等於電車長椅（她的坐姿照這個調的）");
                Assert.That(seat.SeatDepth, Is.InRange(0.40f, 0.46f), label + " 的座墊深");
                Assert.AreEqual(seat.SeatDepth / 2f - 0.13f, seat.HipsBackOffset, 1e-5f, label + "：hipsBackOffset = 座墊深 ÷ 2 − 0.13");
                Assert.LessOrEqual(seat.HipsBackOffset, 0.332f - seat.SeatDepth / 2f + 1e-5f, label + "：hipsBackOffset ≤ 0.332 − 座墊深 ÷ 2");
                Assert.GreaterOrEqual(-seat.HipsBackOffset + 0.362f, seat.SeatDepth / 2f + 0.03f - 1e-5f, label + "：膝蓋要在座墊前緣前面至少 3 公分");
                Assert.AreEqual(seat.KneeAheadOfFrontEdge, -seat.HipsBackOffset + 0.362f - seat.SeatDepth / 2f, 1e-5f);
                Assert.AreEqual(1f, seat.Facing.magnitude, 1e-4f);
                Assert.AreEqual(0f, seat.Facing.y, 1e-6f);
                Assert.AreEqual(S.SeatHeight - seat.Thickness / 2f, seat.CushionCenter.y, 1e-5f, "座墊方塊的頂面就是座面");
            }
            Assert.Greater(S.ChairFrontLegSetback, 0f, "椅子的前腳、橫桿比座面前緣往後縮");
            Assert.Greater(S.BenchFrontPanelSetback, 0f, "長椅的前板比座墊前緣往後縮");
        }

        [Test]
        public void Seats_Are14To20_MixingTwoTopsFourTopsAndAWallSofa()
        {
            Assert.That(S.Seats.Length, Is.InRange(14, 20), "連約會的兩個在內 14–20 席");
            Assert.AreEqual(18, S.Seats.Length);
            Assert.AreEqual(7, S.Tables.Length);
            int twoTops = S.Tables.Count(t => S.Seats.Count(s => s.TableName == t.Name) == 2);
            int fourTops = S.Tables.Count(t => S.Seats.Count(s => s.TableName == t.Name) == 4);
            Assert.AreEqual(5, twoTops, "兩人桌：約會桌、西窗的兩人桌、沙發座前的三張");
            Assert.AreEqual(2, fourTops, "四人桌兩張");
            Assert.AreEqual(3, S.Seats.Count(s => s.Kind == S.SeatKind.Bench && s.Center.x > 0f), "東牆沙發座的三格");
            foreach (S.Seat seat in S.Seats)
                Assert.DoesNotThrow(() => S.FindTable(seat.TableName), $"{seat.Name} {seat.Center} 前面要有一張桌子");
            Assert.AreEqual(S.Tables.Length, S.Tables.Select(t => t.Name).Distinct().Count(), "每張桌子的名字都不一樣");
        }

        // ---- 約會桌 ----

        [Test]
        public void DateSeats_FaceEachOther_AcrossATableByTheWindow()
        {
            S.Seat her = S.HeroineDateSeat, player = S.PlayerDateSeat;
            Assert.LessOrEqual(Vector3.Dot(her.Facing, player.Facing), -0.9f, "兩個座位朝向相反");
            Assert.Greater(Vector3.Dot(her.Facing, (player.Center - her.Center).normalized), 0.999f, "面對面：她的正前方就是玩家的座位");
            float distance = Vector3.Distance(her.SitPosition, player.SitPosition);
            Assert.That(distance, Is.InRange(1.0f, 1.3f), $"兩個座位中心相距 {distance:F3} m");

            S.Table table = S.DateTable;
            Assert.IsTrue(table.IsDate);
            Assert.AreEqual(table.Name, her.TableName);
            Assert.AreEqual(table.Name, player.TableName);
            Vector3 middle = (her.Center + player.Center) / 2f;
            Assert.IsTrue(table.Footprint.Area.Contains(new Vector2(middle.x, middle.z)), "桌子在兩個座位的正中間");
            Assert.That(S.TableHeight, Is.InRange(0.70f, 0.75f), "桌面高 0.70–0.75");

            // 窗邊：桌子貼著西牆，旁邊是最北邊那一格窗；坐著的視線比窗台高
            Assert.Less(table.Footprint.XMin - (-S.HalfWidth), 0.05f, "桌子貼著西牆（窗）");
            (float from, float to) = S.SideWindowBays[S.SideWindowBays.Length - 1];
            Assert.That(table.Footprint.ZMin, Is.GreaterThan(from), "約會桌在西牆最北邊那一格窗的範圍內");
            Assert.That(table.Footprint.ZMax, Is.LessThan(to));
            Assert.Less(S.WindowSill, 1.15f, "坐著的視線（1.15）比窗台高，看得到窗外");
            Assert.Greater(S.WindowSill, S.TableHeight, "桌面在窗台下面");

            // 她坐靠牆（隔牆）的長椅、玩家坐走道側的椅子
            Assert.AreEqual(S.SeatKind.Bench, her.Kind);
            Assert.AreEqual(S.SeatKind.Chair, player.Kind);
            Assert.AreEqual(S.DiningDepth, S.DateBench.ZMax, 1e-4f, "她的長椅靠背貼著隔牆");
            Assert.IsTrue(S.DateBench.Area.Contains(new Vector2(her.Center.x, her.Center.z)), "她的座位在那張長椅上");
            Assert.Greater(player.StandPosition.x, table.Footprint.XMax + S.FurnitureClearance - 1e-3f, "玩家往東邊的走道站起來");
            Assert.LessOrEqual(Vector3.Dot(player.StandPosition - player.SitPosition, player.Facing), 0f, "不會往前站進桌子");
        }

        [Test]
        public void DishSpots_AreOnTheDateTable_RightInFrontOfEachSeat_FacingTheDiner()
        {
            Assert.AreEqual(0.20f, S.DishFromEdge, 1e-4f, "離桌緣約 0.20 公尺");
            S.Table table = S.DateTable;
            Rect top = table.Footprint.Area;
            var spots = new[] { (S.HeroineDateSeat, S.HeroineDishSpot), (S.PlayerDateSeat, S.PlayerDishSpot) };
            foreach ((S.Seat seat, (Vector3 position, Vector3 forward)) in spots)
            {
                Assert.AreEqual(S.TableHeight, position.y, 1e-5f, $"{seat.Name}：放餐點的位置在桌面上（y = 桌面高）");
                Assert.IsTrue(top.Contains(new Vector2(position.x, position.z)), $"{seat.Name}：放餐點的位置在桌面的範圍內");
                float ahead = Vector3.Dot(position - seat.Center, seat.Facing);
                Assert.That(ahead, Is.InRange(0.25f, 0.55f), $"{seat.Name}：在座位前方 {ahead:F3} m");
                Assert.Less(Mathf.Abs(Vector3.Dot(position - seat.Center, seat.Right)), 0.005f, $"{seat.Name}：在座位的正前方");
                Assert.Greater(Vector3.Dot(forward, -seat.Facing), 0.999f, $"{seat.Name}：forward 朝向坐在那裡的人");
                // 離自己那一側的桌緣約 0.20
                float edge = Vector3.Dot(table.Center - seat.Center, seat.Facing) - TableHalfAlong(table, seat.Facing);
                Assert.AreEqual(S.DishFromEdge, ahead - edge, 1e-3f, $"{seat.Name}：離桌緣 0.20");
                // 一份餐點的範圍（半徑 0.15）整個在桌面上
                Assert.GreaterOrEqual(DistanceToRectEdge(position, top), S.DishClearRadius - 0.02f, $"{seat.Name}：盤子會伸出桌面");
            }
            float between = Vector3.Distance(S.HeroineDishSpot.position, S.PlayerDishSpot.position);
            Assert.Greater(between, 2f * S.DishClearRadius - 0.001f, "兩份餐點不會疊在一起");
        }

        [Test]
        public void HeroineTable_IsWithinOneMeterOfBothDateSeats_ButDoesNotBlockThePlayersSeat()
        {
            Vector3 spot = S.HeroineTableSpot;
            S.Seat her = S.HeroineDateSeat, player = S.PlayerDateSeat;
            float toHer = Vector3.Distance(spot, her.SitPosition);
            float toPlayer = Vector3.Distance(spot, player.SitPosition);
            Assert.LessOrEqual(toHer, 0.95f, $"date_seat_heroine 離 heroine_table {toHer:F3} m（合約 1.0 m 以內，留 5 公分）");
            Assert.LessOrEqual(toPlayer, 0.95f, $"date_seat_player 離 heroine_table {toPlayer:F3} m（合約 1.0 m 以內，留 5 公分）");
            Assert.Less(Mathf.Max(toHer, toPlayer), PassengerCrowd.HeroineClearance, "兩個約會座位都在乘客系統留空的範圍內");

            float keepOut = CharacterPresence.DefaultKeepOutRadius;
            Assert.Greater(toPlayer, keepOut + 0.1f, "她站在桌邊時，玩家的座位在她的走路範圍外");
            float standToHer = Vector3.Distance(spot, player.StandPosition);
            Assert.GreaterOrEqual(standToHer, 0.75f, $"玩家站起來的位置離 heroine_table {standToHer:F3} m（要大於 {keepOut} m，留一點餘裕）");

            Vector3 facing = Quaternion.Euler(0f, S.HeroineTableYaw, 0f) * Vector3.forward;
            Vector3 toTable = S.DateTable.Center - spot;
            toTable.y = 0f;
            Assert.Greater(Vector3.Dot(facing, toTable.normalized), 0.95f, "heroine_table 面向約會桌");
            Assert.GreaterOrEqual(S.DateTable.Footprint.DistanceTo(spot), 0.25f + 0.1f, "她（身體半徑約 0.25 m）不會站進桌子裡");
            Assert.GreaterOrEqual(S.DateBench.DistanceTo(spot), 0.25f + 0.03f, "她不會站進長椅裡");
            Assert.IsTrue(S.CreateWalkable().Contains(spot), "heroine_table 在可走範圍內");

            // 她坐著時（臀部到膝蓋往外 0.35 m），玩家的座位、站起來的位置、heroine_table 都不在裡面
            Vector3 hips = her.HipsPoint, knees = hips + her.Facing * 0.45f;
            Assert.Greater(DistanceToSegment(player.SitPosition, hips, knees), KeepOutZone.SeatedWalkRadius + 0.1f);
            Assert.Greater(DistanceToSegment(player.StandPosition, hips, knees), KeepOutZone.SeatedWalkRadius + 0.1f);
            Assert.Greater(DistanceToSegment(spot, hips, knees), KeepOutZone.SeatedWalkRadius + 0.05f, "她坐下之後，heroine_table 空出來");
        }

        [Test]
        public void OnlyTheTwoDateSeats_AreInsideTheHeroineClearance()
        {
            List<S.Seat> reserved = S.Seats.Where(s => Vector3.Distance(s.SitPosition, S.HeroineTableSpot) < PassengerCrowd.HeroineClearance).ToList();
            CollectionAssert.AreEquivalent(new[] { S.HeroineDateSeatName, S.PlayerDateSeatName }, reserved.Select(s => s.Name),
                "乘客系統留空的只有約會那兩個位子，其他 16 個都可以坐客人");
        }

        // ---- 桌下的淨空 ----

        /// <summary>
        /// 桌子前的每個座位：座位前方（座墊前緣往前 0.50、左右各 0.20）上方，桌子最低的地方（桌板的下緣、桌框）比座面高至少 0.20；
        /// 地上沒有桌腳；桌框不在座位的前方。
        /// </summary>
        [Test]
        public void TablesLeaveRoomForThighsAndFeet_InFrontOfEverySeat()
        {
            Assert.GreaterOrEqual(S.TableUnderside - S.SeatHeight, S.ThighClearance - 1e-5f, $"桌板下緣 {S.TableUnderside:F3} 比座面高 {S.TableUnderside - S.SeatHeight:F3} m");
            Assert.AreEqual(0.20f, S.ThighClearance, 1e-6f);
            Assert.AreEqual(0.50f, S.FeetZoneLength, 1e-6f);
            Assert.AreEqual(0.20f, S.FeetZoneHalfWidth, 1e-6f);
            foreach (S.Seat seat in S.Seats)
            {
                S.Table table = S.FindTable(seat.TableName);
                string label = $"{seat.Name} {seat.Center}（{table.Name}）";
                Rect zone = FeetZone(seat);
                foreach (Vector3 leg in table.LegCenters)
                {
                    Rect legRect = Rect.MinMaxRect(leg.x - S.TableLegSize / 2f, leg.z - S.TableLegSize / 2f, leg.x + S.TableLegSize / 2f, leg.z + S.TableLegSize / 2f);
                    Assert.IsFalse(legRect.Overlaps(zone), $"{label}：桌腳 {leg} 在腳放的地方");
                }
                foreach (Rect apron in Aprons(table))
                    Assert.IsFalse(apron.Overlaps(zone), $"{label}：桌框在座位的前方（會壓到大腿）");
                // 座位的前方在桌子底下（坐下來膝蓋伸得進去）
                Vector3 knee = seat.FrontEdge + seat.Facing * 0.06f;
                Assert.IsTrue(table.Footprint.Area.Contains(new Vector2(knee.x, knee.z)), $"{label}：座位前緣前面就是桌子");
            }
        }

        // ---- 家具的配置 ----

        [Test]
        public void Furniture_IsInsideTheDiningRoom_AndDoesNotOverlap()
        {
            S.Footprint[] furniture = S.Furniture;
            foreach (S.Footprint f in furniture)
            {
                Assert.GreaterOrEqual(f.XMin, -S.HalfWidth - 1e-4f, f.Name);
                Assert.LessOrEqual(f.XMax, S.HalfWidth + 1e-4f, f.Name);
                Assert.GreaterOrEqual(f.ZMin, 0f, f.Name);
                Assert.LessOrEqual(f.ZMax, S.DiningDepth + 1e-4f, $"{f.Name} 在客席（隔牆以南）");
                Assert.Greater(f.Height, 0.2f, $"{f.Name} 高過 0.2 m（共通檢查才會把它當成實心的東西）");
                Assert.LessOrEqual(f.Height, S.CeilingHeight, f.Name);
            }
            // 只有「椅子的座面前緣伸進自己那張桌子底下」算正常
            var tucked = new HashSet<(Rect, Rect)>();
            foreach (S.Seat seat in S.Seats.Where(s => s.Kind == S.SeatKind.Chair))
                tucked.Add((S.ChairFootprint(seat).Area, S.FindTable(seat.TableName).Footprint.Area));
            for (int i = 0; i < furniture.Length; i++)
            {
                for (int j = i + 1; j < furniture.Length; j++)
                {
                    S.Footprint a = furniture[i], b = furniture[j];
                    if (!a.Overlaps(b)) continue;
                    bool ok = tucked.Contains((a.Area, b.Area)) || tucked.Contains((b.Area, a.Area));
                    Assert.IsTrue(ok, $"{a.Name} {a.Area} 和 {b.Name} {b.Area} 重疊");
                }
            }
            foreach (Vector3 p in S.FloorPlants.Concat(new[] { S.UmbrellaStand }))
                foreach (S.Footprint f in furniture)
                    Assert.Greater(f.DistanceTo(p), S.FloorPlantRadius - 0.05f, $"盆栽、傘架 {p} 和 {f.Name} 重疊");
        }

        // ---- 可走範圍 ----

        [Test]
        public void Walkable_KeepsItsDistanceFromFurnitureWallsAndTheExit_AndNeverEntersTheKitchen()
        {
            RectWalkableArea area = S.CreateWalkable();
            var exit = new Bounds(S.ExitCenter, S.ExitSize);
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
                    foreach (Vector3 plant in S.FloorPlants)
                        Assert.GreaterOrEqual(Vector3.Distance(p, plant), S.FloorPlantRadius + S.FurnitureClearance - 2e-3f, $"可走範圍的 {p} 離盆栽太近");
                    Assert.GreaterOrEqual(Vector3.Distance(p, S.UmbrellaStand), S.UmbrellaStandRadius + S.FurnitureClearance - 2e-3f, $"可走範圍的 {p} 離傘架太近");
                    Assert.GreaterOrEqual(S.HalfWidth - Mathf.Abs(x), S.WallMargin - 1e-3f, $"{p} 離側牆太近");
                    Assert.GreaterOrEqual(S.DiningDepth - z, S.WallMargin - 1e-3f, $"{p} 離隔牆太近（廚房走不進去）");
                    Assert.GreaterOrEqual(z, S.DoorWallMargin - 1e-3f, $"{p} 離店門那面牆太近");
                    Assert.GreaterOrEqual(z - exit.max.z, 0.12f, $"{p} 會讓鏡頭進到「離開」的按壓目標裡");
                }
            }
            Assert.Greater(inside, 6000, "取樣點（每 5 公分一點）要有夠多在可走範圍內");
        }

        [Test]
        public void Aisles_AreAtLeastNinetyCentimetersWide()
        {
            Assert.GreaterOrEqual(S.WestAisleWidth, 0.9f, $"西走道 {S.WestAisleWidth:F2} m");
            Assert.GreaterOrEqual(S.MainAisleWidth, 0.9f, $"主走道 {S.MainAisleWidth:F2} m");
            Assert.That(S.MainAisleWidth, Is.InRange(1.2f, 2.0f), "主走道（從店門直直通到出菜檯）寬一點");
            Assert.GreaterOrEqual(S.CrossAisleWidth, 0.9f, $"兩張四人桌之間的橫走道 {S.CrossAisleWidth:F2} m");
            Assert.GreaterOrEqual(S.EntryAisleWidth, 0.9f, $"入口那一段 {S.EntryAisleWidth:F2} m");
            Assert.GreaterOrEqual(S.PassAisleWidth, 0.9f, $"出菜檯前面 {S.PassAisleWidth:F2} m");
            // 店門正對主走道
            float mainWest = S.CenterTablesX + S.FourTopDepth / 2f - S.ChairTuck + S.ChairDepth;
            float mainEast = S.SofaTableEastX - S.SofaTableSize + S.ChairTuck - S.ChairDepth;
            Assert.GreaterOrEqual(S.DoorLeftX, mainWest, "店門在主走道的正前方");
            Assert.LessOrEqual(S.DoorRightX, mainEast);
            // 椅背之間（桌子之間）留得出起身的空間：隔壁客人的椅背之間最少 60 cm [R1]
            float windowChairs = (S.DatePlayerSeatZ - (S.ChairDepth - S.ChairSeatDepth / 2f)) - (S.WindowTableCenterZ + S.TwoTopDepth / 2f - S.ChairTuck + S.ChairDepth);
            Assert.GreaterOrEqual(windowChairs, 0.55f - 1e-4f, $"約會桌的椅背到西窗兩人桌的椅背 {windowChairs:F2} m");
        }

        [Test]
        public void ExitBehindStart_IsTheDoor_AndNothingStandsInIt()
        {
            Vector3 exit = S.ExitCenter;
            Assert.AreEqual(0f, exit.z, 1e-4f, "start 正後方 1.0 m 就是店門那面牆");
            Assert.AreEqual(S.DoorCenterX, exit.x, 1e-4f, "門在 start 的正後方");
            Assert.AreEqual(1.2f, exit.y, 1e-4f);
            Assert.AreEqual(1.0f, S.StartSpot.z, 1e-4f, "start 在店門內側 1.0 m");
            Assert.AreEqual(0f, S.StartYaw, 1e-4f, "start 面向店內（+Z）");
            Assert.IsTrue(S.CreateWalkable().Contains(S.StartSpot));
            Assert.AreEqual(new Vector3(1.4f, 2.4f, 0.4f), S.ExitSize);

            // 「離開」的按壓目標（往外多留 0.1 公尺）裡沒有家具、盆栽、傘架、站著的人
            var box = Rect.MinMaxRect(exit.x - S.ExitSize.x / 2f - 0.1f, exit.z - S.ExitSize.z / 2f - 0.1f, exit.x + S.ExitSize.x / 2f + 0.1f, exit.z + S.ExitSize.z / 2f + 0.1f);
            foreach (S.Footprint f in S.Furniture) Assert.IsFalse(f.Overlaps(box), $"{f.Name} 伸進「離開」的按壓目標");
            foreach (Vector3 plant in S.FloorPlants) Assert.Greater(DistanceToRect(plant, box), S.FloorPlantRadius, "盆栽伸進「離開」的按壓目標");
            Assert.Greater(DistanceToRect(S.UmbrellaStand, box), S.UmbrellaStandRadius, "傘架伸進「離開」的按壓目標");
            foreach ((Vector3 position, float _) in S.WaitingSpots)
                Assert.Greater(DistanceToRect(position, box), 0.2f, "站著等位的人在「離開」的按壓目標裡");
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
                Assert.LessOrEqual(Vector3.Dot(stand - seat.SitPosition, seat.Facing), S.SofaStandForward + 1e-4f, "站起來的位置不會跑到桌子另一邊");
            }
            for (int i = 0; i < S.Seats.Length; i++)
                for (int j = i + 1; j < S.Seats.Length; j++)
                    Assert.Greater(Vector3.Distance(S.Seats[i].StandPosition, S.Seats[j].StandPosition), 0.3f,
                        $"{S.Seats[i].Name} {S.Seats[i].Center} 和 {S.Seats[j].Name} {S.Seats[j].Center} 站起來的位置幾乎重疊");
            Assert.IsTrue(Reaches(area, reachable, S.HeroineTableSpot), "從 start 走得到 heroine_table");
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
        public void WaitingCustomersAndTheHeroine_DoNotBlockTheWay()
        {
            Assert.That(S.WaitingSpots.Length, Is.InRange(1, 2), "站著等位的客人 1–2 個");
            RectWalkableArea area = S.CreateWalkable();
            foreach ((Vector3 spot, float _) in S.WaitingSpots)
            {
                Assert.IsTrue(area.Contains(spot), "等位的人站在走得到的地方");
                Assert.GreaterOrEqual(Vector3.Distance(spot, S.HeroineTableSpot), PassengerCrowd.HeroineClearance, "等位的位置不在她身邊留空的範圍內");
                Assert.GreaterOrEqual(Vector3.Distance(spot, S.StartSpot), PassengerCrowd.PlayerStartClearance, "等位的位置不在玩家起點留空的範圍內");
                Assert.Less(spot.z, 1.5f, "等位的地方在門口");
                area.BlockCircle(spot, PassengerPresence.DefaultStandingRadius);
            }
            area.BlockCircle(S.HeroineTableSpot, CharacterPresence.DefaultKeepOutRadius);
            Assert.IsTrue(area.Contains(S.StartSpot));
            HashSet<(int, int)> reachable = Flood(area, S.StartSpot);
            foreach (S.Seat seat in S.Seats)
            {
                if (seat.Name == S.HeroineDateSeatName) continue; // 她自己的座位站起來就是她現在站的地方
                Assert.IsTrue(Reaches(area, reachable, seat.StandPosition), $"客人在門口等位、她站在桌邊時，走不到 {seat.Name} {seat.Center} 站起來的位置");
            }
            Assert.IsTrue(Reaches(area, reachable, new Vector3(S.DoorCenterX, 0f, S.DoorWallMargin + 0.05f)), "走得回店門");

            // 從約會桌站起來的位置看店門：等位的客人（身體半徑 0.2 m）不在視線上
            Vector3 from = S.PlayerDateSeat.StandPosition;
            foreach (float offset in new[] { -0.45f, 0f, 0.45f })
            {
                Vector3 to = new Vector3(S.ExitCenter.x + offset, 0f, S.ExitCenter.z);
                foreach ((Vector3 spot, float _) in S.WaitingSpots)
                    Assert.Greater(DistanceToSegment(spot, from, to), 0.2f + 0.3f, "等位的客人擋住從約會桌看店門的視線");
            }
        }

        [Test]
        public void PathFromStartToTheHeroineTable_IsWalkable()
        {
            Vector3[] path = S.PathToHeroineTable;
            Assert.AreEqual(S.StartSpot, path[0]);
            Assert.AreEqual(S.HeroineTableSpot, path[path.Length - 1]);
            Vector3 end = Walk(S.CreateWalkable(), path);
            Assert.Less(Vector3.Distance(end, S.HeroineTableSpot), 0.02f);
        }

        // ---- 查到的尺寸 ----

        [Test]
        public void Dimensions_FollowTheSources()
        {
            Assert.That(S.TableHeight, Is.InRange(0.70f, 0.73f), "桌面高 700–720 mm [P1]、70–73 cm [R1]");
            Assert.That(S.TableHeight - S.SeatHeight, Is.InRange(0.25f, 0.30f), "差尺 25–30 cm [R1]");
            Assert.AreEqual(0.60f, S.TwoTopWidth, 1e-4f, "2 人用 W600 [P1]");
            Assert.AreEqual(0.75f, S.TwoTopDepth, 1e-4f, "2 人用 D750 [P1]");
            Assert.AreEqual(0.60f, S.SofaTableSize, 1e-4f, "2 人用 W600×D600 [P1]");
            Assert.AreEqual(1.20f, S.FourTopLength, 1e-4f, "4 人用 W1200 [P1]");
            Assert.AreEqual(0.75f, S.FourTopDepth, 1e-4f, "4 人用 D750 [P1]");
            float edgeToBack = S.ChairDepth - S.ChairTuck;
            Assert.That(edgeToBack, Is.InRange(0.45f, 0.50f), "坐著時桌緣到椅背 45–50 cm [R1]");
            Assert.That(S.SofaTablePitch - S.SofaTableSize, Is.InRange(0.40f, 0.70f), "桌與桌的間隔 400–600 mm [P1]（沙發座這一排再寬一點）");
            Assert.That(S.PendantAboveTable, Is.InRange(0.60f, 0.80f), "吊燈下緣離桌面 60–80 cm [Y1]");
            Assert.Greater(S.PendantBottom, 1.15f + 0.25f, "吊燈的燈罩比坐著的視線高，不擋住對面的人");
            float perTsubo = S.Seats.Length / (S.DiningArea / S.SquareMetersPerTsubo);
            Assert.That(perTsubo, Is.InRange(1.2f, 1.3f), $"每坪 {perTsubo:F2} 席（情侶、家庭客為主的店 1.2–1.3 席 [T1]）");
            Assert.That(S.KitchenShare, Is.InRange(0.25f, 0.35f), $"廚房佔 {S.KitchenShare:P0}（廚房以店面積的 30% 為基準 [I1]）");
            Assert.GreaterOrEqual(S.DoorWidth, 0.80f, "出入口寬 800 mm 以上");
            Assert.GreaterOrEqual(S.CeilingHeight, 2.1f, "天花板不低於法定下限 2.1 m");
            Assert.That(S.CeilingHeight, Is.InRange(2.4f, 2.8f));
            Assert.That(S.Width, Is.InRange(7.0f, 9.0f), "交辦：室內大約 8 × 9 m");
            Assert.That(S.Depth, Is.InRange(8.0f, 10.0f));
            Assert.That(S.PassCounterHeight, Is.InRange(0.95f, 1.10f), "出菜檯的檯面（客人那一側比廚房的作業台高一截）");
            Assert.Less(S.PassCounterHeight, S.PassOpeningTop - 0.8f, "出菜口有 0.8 m 以上的高度，看得到後面的廚房");
        }

        [Test]
        public void Lights_StayInsideTheBudget_AndThePendantsHangAboveEveryTable()
        {
            Assert.AreEqual(12, S.MaxRealtimeLights, "即時燈最多 12 盞（合約）");
            Assert.AreEqual(2, S.MaxShadowedLights, "會投影子的最多 2 盞（合約）");
            Assert.AreEqual(160, S.MaxRenderers);
            Assert.AreEqual(150000, S.MaxTriangles);
            Assert.AreEqual(1200, S.MaxDishTriangles);
            Assert.AreEqual(2, S.MaxDishRenderers);
            // 7 盞吊燈 + 2 盞投影子的吸頂燈 + 廚房 1 盞 + 窗外 2 盞 = 12
            Assert.LessOrEqual(S.Tables.Length + 2 + 1 + 2, S.MaxRealtimeLights);
            Bounds room = S.InteriorBounds;
            foreach (Vector3 p in new[] { S.MainLightPosition, S.WestLightPosition, S.KitchenLightPosition })
                Assert.IsTrue(room.Contains(p), $"燈 {p} 在店裡");
            Assert.Greater(S.KitchenLightPosition.z, S.KitchenFrontZ, "廚房的燈在廚房裡");
            // 廚房的燈照不到隔牆另一邊她坐的地方（不投影子的燈會穿過牆）
            Vector3 herFace = S.HeroineDateSeat.HipsPoint + Vector3.up * 0.70f;
            Assert.Greater(Vector3.Distance(herFace, S.KitchenLightPosition), S.KitchenLightRange, "廚房的燈照不到她的臉");
            // 吊燈不會撞到天花板的木樑
            foreach (S.Table t in S.Tables)
                foreach (float beam in S.BeamZ)
                    Assert.Greater(Mathf.Abs(t.Center.z - beam), S.BeamWidth / 2f + 0.06f, $"{t.Name} 上方的吊燈撞到木樑");
            // 約會桌上方那一盞吊燈的光錐照得到兩個人的臉（坐著的臉大約在臀部上方 0.7 公尺）
            Vector3 lamp = new Vector3(S.DateTable.Center.x, S.PendantBottom, S.DateTable.Center.z);
            foreach (S.Seat seat in new[] { S.HeroineDateSeat, S.PlayerDateSeat })
            {
                Vector3 face = seat.HipsPoint + Vector3.up * 0.70f;
                float angle = Vector3.Angle(Vector3.down, face - lamp);
                Assert.Less(angle, S.PendantInnerAngle / 2f, $"{seat.Name} 的臉在吊燈光錐的內圈（{angle:F0} 度）");
            }
        }

        // ---- 小工具 ----

        /// <summary>座位前方腳放的地方：座墊前緣往前 0.50、左右各 0.20（x、z 範圍）。</summary>
        static Rect FeetZone(S.Seat seat)
        {
            Vector3 a = seat.FrontEdge + seat.Right * S.FeetZoneHalfWidth;
            Vector3 b = seat.FrontEdge - seat.Right * S.FeetZoneHalfWidth + seat.Facing * S.FeetZoneLength;
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z));
        }

        /// <summary>桌框的佔地（照 RestaurantFurniture 的做法：沒有座位的兩側）。</summary>
        static IEnumerable<Rect> Aprons(S.Table t)
        {
            float dx = t.SizeX / 2f - S.TableLegInset - S.TableLegSize / 2f;
            float dz = t.SizeZ / 2f - S.TableLegInset - S.TableLegSize / 2f;
            float h = S.TableApronThickness / 2f;
            foreach (float s in new[] { -1f, 1f })
            {
                if (t.SeatsAlongX)
                    yield return Rect.MinMaxRect(t.Center.x - dx, t.Center.z + s * dz - h, t.Center.x + dx, t.Center.z + s * dz + h);
                else
                    yield return Rect.MinMaxRect(t.Center.x + s * dx - h, t.Center.z - dz, t.Center.x + s * dx + h, t.Center.z + dz);
            }
        }

        static float TableHalfAlong(S.Table t, Vector3 direction)
        {
            return Mathf.Abs(direction.x) * t.SizeX / 2f + Mathf.Abs(direction.z) * t.SizeZ / 2f;
        }

        static float DistanceToRectEdge(Vector3 p, Rect r)
        {
            return Mathf.Min(Mathf.Min(p.x - r.xMin, r.xMax - p.x), Mathf.Min(p.z - r.yMin, r.yMax - p.z));
        }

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
