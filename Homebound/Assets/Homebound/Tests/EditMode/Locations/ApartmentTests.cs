using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Locations;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 公寓的地點（M5）：公寓電梯（一般、受困）和他的住處。
    /// 定義檔和 prefab 照規格設定；尺寸、配置自己對得上（不重疊、放得進去、可走範圍留了該留的距離）。
    /// </summary>
    public class ApartmentTests
    {
        const string Folder = "Assets/Homebound/Content/Locations/Apartment/";

        static LocationDefinition Load(string file)
        {
            var def = AssetDatabase.LoadAssetAtPath<LocationDefinition>(Folder + file + ".asset");
            Assert.IsNotNull(def, "找不到定義檔 " + file);
            return def;
        }

        // ---- 定義檔、prefab ----

        [TestCase("ApartmentElevator", "apartment_elevator", "公寓電梯", LocationPrivacy.Public)]
        [TestCase("ApartmentElevatorStuck", "apartment_elevator_stuck", "公寓電梯（受困）", LocationPrivacy.Private)]
        [TestCase("HisRoom", "his_room", "他的住處", LocationPrivacy.Private)]
        public void Definition_Validates_AndMatchesTheSpec(string file, string id, string displayName, LocationPrivacy privacy)
        {
            LocationDefinition def = Load(file);
            CollectionAssert.IsEmpty(def.Validate());
            Assert.AreEqual(id, def.id);
            Assert.AreEqual(displayName, def.displayName);
            Assert.AreEqual(privacy, def.privacy);
            Assert.IsFalse(def.hasPassengers, "公寓的地點都不掛乘客系統（受困電梯、住處是 R18 的獨立地點）");
        }

        [TestCase("ApartmentElevator", false)]
        [TestCase("ApartmentElevatorStuck", true)]
        public void ElevatorPrefab_HasLocationRoot_AndTheRightStuckFlag(string file, bool stuck)
        {
            LocationDefinition def = Load(file);
            var root = def.prefab.GetComponent<LocationRoot>();
            Assert.IsNotNull(root, "prefab 的根物件要有 LocationRoot");
            Assert.AreSame(def, root.Definition, "prefab 記得自己的定義檔");
            var builder = def.prefab.GetComponent<ApartmentElevatorLocation>();
            Assert.IsNotNull(builder, "prefab 的根物件要有電梯的建造器");
            Assert.AreEqual(stuck, builder.Stuck, "受困的變體只差這個設定");
            Assert.AreEqual(1, def.prefab.GetComponents<LocationBuilder>().Length, "只有一個建造器");
            Assert.AreEqual(0, def.prefab.transform.childCount, "prefab 只有根物件，幾何在進入 Play Mode 時才建");
        }

        [Test]
        public void RoomPrefab_HasLocationRoot_AndTheRoomBuilder()
        {
            LocationDefinition def = Load("HisRoom");
            var root = def.prefab.GetComponent<LocationRoot>();
            Assert.IsNotNull(root);
            Assert.AreSame(def, root.Definition);
            Assert.IsNotNull(def.prefab.GetComponent<HisRoomLocation>());
            Assert.AreEqual(1, def.prefab.GetComponents<LocationBuilder>().Length);
            Assert.AreEqual(0, def.prefab.transform.childCount);
        }

        // ---- 電梯的規格 ----

        [Test]
        public void ElevatorSpec_DoorAndJambsFillTheFrontWall_AndTheWideJambHidesALeaf()
        {
            Assert.AreEqual(ApartmentElevatorSpec.InteriorWidth,
                ApartmentElevatorSpec.NarrowJambWidth + ApartmentElevatorSpec.DoorWidth + ApartmentElevatorSpec.WideJambWidth, 1e-4f);
            Assert.GreaterOrEqual(ApartmentElevatorSpec.WideJambWidth, ApartmentElevatorSpec.DoorWidth / 2f,
                "2 片側開門：打開時兩片門板疊在寬袖壁後面，寬袖壁至少要有一片門板寬");
            Assert.AreEqual(1.40f, ApartmentElevatorSpec.InteriorWidth, 1e-4f, "間口約 1.4 m（使用者指定）");
            Assert.AreEqual(1.35f, ApartmentElevatorSpec.InteriorDepth, 1e-4f, "奧行約 1.35 m（使用者指定）");
            Assert.AreEqual(2.30f, ApartmentElevatorSpec.CeilingHeight, 1e-4f);
            Assert.Less(ApartmentElevatorSpec.DoorHeight, ApartmentElevatorSpec.CeilingHeight - 0.2f, "門上方放得下樓層顯示");
        }

        [Test]
        public void ElevatorSpec_FloorAreaToLoad_FollowsTheBuildingStandardTable()
        {
            float area = ApartmentElevatorSpec.InteriorWidth * ApartmentElevatorSpec.InteriorDepth;
            float load = ApartmentElevatorSpec.MinimumRatedLoadKg(area);
            Assert.That(load, Is.InRange(740f, 750f), $"1.40 × 1.35 m 的積載量下限約 746 kg（實際 {load:F0} kg）：是 750 kg、11 人乘的等級");
            Assert.LessOrEqual(ApartmentElevatorSpec.MinimumRatedLoadKg(1.40f * 1.10f), 600f, "9 人乘（600 kg）約 1.40 × 1.10 m");
        }

        [Test]
        public void ElevatorSpec_PanelFitsTheWideJamb_AndButtonsAreReachableAndApart()
        {
            float jambFrom = ApartmentElevatorSpec.DoorRightX;
            Assert.Greater(ApartmentElevatorSpec.PanelCenterX - ApartmentElevatorSpec.PanelWidth / 2f, jambFrom + 0.05f, "操作盤和門框之間留一點");
            Assert.Less(ApartmentElevatorSpec.PanelCenterX + ApartmentElevatorSpec.PanelWidth / 2f, ApartmentElevatorSpec.HalfWidth - 0.05f, "操作盤和側壁之間留一點");

            var buttons = new List<Vector3>();
            for (int floor = 1; floor <= ApartmentElevatorSpec.FloorCount; floor++) buttons.Add(ApartmentElevatorSpec.FloorButtonCenter(floor));
            buttons.Add(ApartmentElevatorSpec.OpenButtonCenter);
            buttons.Add(ApartmentElevatorSpec.CloseButtonCenter);
            buttons.Add(ApartmentElevatorSpec.IntercomButtonCenter);
            float half = ApartmentElevatorSpec.ButtonDiameter / 2f;
            foreach (Vector3 b in buttons)
            {
                Assert.That(b.y, Is.InRange(0.9f, 1.5f), $"按鈕 {b} 的高度要站著、坐輪椅都按得到");
                Assert.That(b.y - half, Is.GreaterThan(ApartmentElevatorSpec.PanelBottom), $"按鈕 {b} 在操作盤上");
                Assert.That(b.y + half, Is.LessThan(ApartmentElevatorSpec.PanelTop));
                Assert.That(Mathf.Abs(b.x - ApartmentElevatorSpec.PanelCenterX) + half, Is.LessThan(ApartmentElevatorSpec.PanelWidth / 2f));
            }
            for (int i = 0; i < buttons.Count; i++)
                for (int j = i + 1; j < buttons.Count; j++)
                    Assert.GreaterOrEqual(Vector3.Distance(buttons[i], buttons[j]), ApartmentElevatorSpec.ButtonDiameter + 0.02f, $"按鈕 {i}、{j} 太近");
            Assert.Less(ApartmentElevatorSpec.PanelDisplayY + 0.03f, ApartmentElevatorSpec.PanelTop);
            Assert.Greater(ApartmentElevatorSpec.PanelDisplayY - 0.03f, ApartmentElevatorSpec.FloorButtonCenter(8).y + half);
        }

        [Test]
        public void ElevatorSpec_WalkableKeepsTheMargin_AndClearsTheHandrails()
        {
            Assert.That(ApartmentElevatorSpec.WalkableMargin, Is.InRange(0.2f, 0.25f), "牆內縮 0.2–0.25 m（使用者指定）");
            float railInnerEdge = ApartmentElevatorSpec.HalfWidth - ApartmentElevatorSpec.HandrailOffset - ApartmentElevatorSpec.HandrailRadius;
            Assert.Less(ApartmentElevatorSpec.WalkableHalfWidth + 0.12f, railInnerEdge, "站在可走範圍邊緣時頭（半徑 0.12 m）不會碰到扶手");
            Assert.Less(ApartmentElevatorSpec.HandrailToZ, ApartmentElevatorSpec.HalfDepth - 0.05f);
            Assert.Greater(ApartmentElevatorSpec.HandrailFromZ, -ApartmentElevatorSpec.HalfDepth + 0.05f);
        }

        [Test]
        public void ElevatorSpec_SpawnsAreWalkable_StartIsInsideTheDoor_AndTheyAreFarApart()
        {
            RectWalkableArea area = ApartmentElevatorSpec.CreateWalkable();
            Vector3 start = ApartmentElevatorSpec.StartSpot;
            Vector3 heroine = ApartmentElevatorSpec.HeroineRideSpot;
            Assert.IsTrue(area.Contains(start));
            Assert.IsTrue(area.Contains(heroine), "她的位置也在可走範圍內（離牆 0.23 m）");
            Assert.That(start.x, Is.InRange(ApartmentElevatorSpec.DoorLeftX, ApartmentElevatorSpec.DoorRightX), "start 在出入口的寬度內（剛進門）");
            Assert.Less(start.z, -ApartmentElevatorSpec.HalfDepth + 0.3f, "start 在門邊");
            float distance = Vector3.Distance(start, heroine);
            float diagonal = 2f * new Vector2(ApartmentElevatorSpec.WalkableHalfWidth, ApartmentElevatorSpec.WalkableHalfDepth).magnitude;
            float insetLoss = 2f * Mathf.Sqrt(2f) * ApartmentElevatorSpec.SpawnInset;
            Assert.That(distance, Is.GreaterThan(diagonal - insetLoss - 0.005f),
                $"start 和 heroine_ride 相距 {distance:F2} m，可走範圍的對角線是 {diagonal:F2} m（只差出生點往內縮的 1 公分）");
        }

        // ---- 他的住處的規格 ----

        [Test]
        public void RoomSpec_MainRoomIsAboutEightJo_AndTheSofaRowFitsTheWidth()
        {
            float jo = HisRoomSpec.MainRoomArea / HisRoomSpec.SquareMetersPerJo;
            Assert.That(HisRoomSpec.MainRoomArea, Is.InRange(12.5f, 14f), $"主房間約 8 帖（{HisRoomSpec.MainRoomArea:F2} m²，{jo:F1} 帖）");
            Assert.AreEqual(HisRoomSpec.UnitWidth, HisRoomSpec.SofaRowWidth, 1e-3f, "住戶寬就是沙發那一排的橫切面");
            Assert.AreEqual(2.40f, HisRoomSpec.CeilingHeight, 1e-4f);
        }

        /// <summary>
        /// 沙發的座面要和電車長椅一樣高（2026-12-09）：她來你家時坐這裡（E13），她的坐姿是照 0.46 公尺調的、根節點留在地板上，
        /// 座面 0.40 時臀部比座面高 7.6 公分（懸空）。R16 的低角度檢查也是在這個高度做的；
        /// 之後有人改低，這個測試會擋下來，提醒重量、重跑（AgentScripts/LowAngleModestyProbe.RunAllFadeForVisit）。
        /// </summary>
        [Test]
        public void RoomSpec_SofaSeat_IsAsHighAsTheTrainBench_AndTheRestOfTheSofaFollows()
        {
            Assert.AreEqual(TrainCarSpec.SeatSurfaceHeight, HisRoomSpec.SofaSeatHeight, 1e-4f, "沙發的座面要和電車長椅一樣高");
            Assert.That(HisRoomSpec.SofaSeatHeight - HisRoomSpec.SofaSeatThickness - HisRoomSpec.SofaLegHeight, Is.InRange(0.15f, 0.25f), "底座的厚度（座墊底下到椅腳上緣）");
            Assert.That(HisRoomSpec.SofaArmTop - HisRoomSpec.SofaSeatHeight, Is.InRange(0.15f, 0.25f), "扶手比座面高 15–25 公分");
            Assert.That(HisRoomSpec.SofaBackHeight - HisRoomSpec.SofaSeatHeight, Is.InRange(0.30f, 0.45f), "靠背比座面高 30–45 公分");
            Assert.AreEqual(HisRoomSpec.SofaBackHeight, HisRoomSpec.Sofa.Height, 1e-4f, "家具表裡沙發的高度就是靠背的高度");
            Assert.That(HisRoomSpec.SofaSeatHeight, Is.GreaterThan(HisRoomSpec.LowTable.Height), "矮桌比座面低");
        }

        [Test]
        public void RoomSpec_FurnitureIsInsideTheUnit_AndDoesNotOverlap()
        {
            HisRoomSpec.Footprint[] furniture = HisRoomSpec.Furniture;
            foreach (HisRoomSpec.Footprint f in furniture)
            {
                Assert.GreaterOrEqual(f.XMin, -HisRoomSpec.HalfWidth - 1e-4f, f.Name);
                Assert.LessOrEqual(f.XMax, HisRoomSpec.HalfWidth + 1e-4f, f.Name);
                Assert.GreaterOrEqual(f.ZMin, HisRoomSpec.FrontWallZ, f.Name);
                Assert.LessOrEqual(f.ZMax, HisRoomSpec.RoomFarZ, f.Name);
                Assert.LessOrEqual(f.Height, HisRoomSpec.CeilingHeight + 1e-4f, f.Name);
                bool inFront = f.ZMax <= HisRoomSpec.PartitionZ + 1e-4f;
                bool inRoom = f.ZMin >= HisRoomSpec.RoomNearZ - 1e-4f;
                Assert.IsTrue(inFront || inRoom, $"{f.Name} 不能跨過隔間牆");
                if (inFront) Assert.GreaterOrEqual(f.XMin, HisRoomSpec.CorridorWallX, $"{f.Name} 在走廊那一側");
            }
            for (int i = 0; i < furniture.Length; i++)
            {
                for (int j = i + 1; j < furniture.Length; j++)
                {
                    HisRoomSpec.Footprint a = furniture[i], b = furniture[j];
                    bool overlap = a.XMin < b.XMax - 1e-4f && b.XMin < a.XMax - 1e-4f && a.ZMin < b.ZMax - 1e-4f && b.ZMin < a.ZMax - 1e-4f;
                    Assert.IsFalse(overlap, $"{a.Name} 和 {b.Name} 重疊");
                }
            }
            Assert.That(HisRoomSpec.Bed.XMax, Is.LessThan(HisRoomSpec.WindowLeftX - 0.1f), "床頭在落地窗旁邊，不擋窗");
        }

        [Test]
        public void RoomSpec_SpawnsAndSeatStandPositionsAreWalkable()
        {
            RectWalkableArea area = HisRoomSpec.CreateWalkable();
            Assert.IsTrue(area.Contains(HisRoomSpec.StartSpot), "start");
            Assert.That(HisRoomSpec.StartSpot.z, Is.LessThan(HisRoomSpec.GenkanDepth), "start 在玄關");
            Assert.IsTrue(area.Contains(HisRoomSpec.HeroineVisitSpot), "heroine_visit");
            Assert.GreaterOrEqual(Vector3.Distance(HisRoomSpec.StartSpot, HisRoomSpec.HeroineVisitSpot), 1.5f);
            foreach (float z in HisRoomSpec.SofaSeatZ)
            {
                var stand = new Vector3(HisRoomSpec.SofaSeatCenterX + HisRoomSpec.SofaStandOffset, 0f, z);
                Assert.IsTrue(area.Contains(stand), $"沙發站起來的位置 {stand}");
            }
            Vector3 chairStand = HisRoomSpec.ChairCenter + Quaternion.Euler(0f, HisRoomSpec.ChairYaw, 0f) * Vector3.forward * HisRoomSpec.ChairStandOffset;
            Assert.IsTrue(area.Contains(chairStand), $"書桌椅站起來的位置 {chairStand}");
        }

        [Test]
        public void RoomSpec_WithTheHeroineAtHerSpot_SeatsStayUsable_AndTheWindowSideIsReachable()
        {
            const float keepOut = 0.35f;
            const float personalSpace = 0.6f;
            Vector3 her = HisRoomSpec.HeroineVisitSpot;
            foreach (float z in HisRoomSpec.SofaSeatZ)
            {
                var sit = new Vector3(HisRoomSpec.SofaSeatCenterX, 0f, z);
                var stand = sit + Vector3.right * HisRoomSpec.SofaStandOffset;
                Assert.GreaterOrEqual(Vector3.Distance(sit, her), personalSpace, $"沙發座位 {sit} 在她的個人空間外（還能坐）");
                Assert.GreaterOrEqual(Vector3.Distance(stand, her), keepOut, $"沙發站起來的位置 {stand} 在她的走路範圍外");
            }
            RectWalkableArea area = HisRoomSpec.CreateWalkable().BlockCircle(her, keepOut);
            Vector3 end = Walk(area, HisRoomSpec.PathToWindow);
            Assert.Greater(end.z, 7.4f, $"她在 heroine_visit 時，仍然走得到窗前（停在 {end}）");
        }

        [Test]
        public void RoomSpec_PathFromStartToTheHeroineIsWalkable()
        {
            Vector3 end = Walk(HisRoomSpec.CreateWalkable(), HisRoomSpec.PathToHeroine);
            Assert.Less(Vector3.Distance(end, HisRoomSpec.HeroineVisitSpot), 0.02f);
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
