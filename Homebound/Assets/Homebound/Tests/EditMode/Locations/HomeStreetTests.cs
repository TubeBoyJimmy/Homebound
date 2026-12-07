using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Locations;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 住家附近的街道（M5 地點 home_street）：定義檔、prefab，以及 <see cref="HomeStreetSpec"/> 的數字互相對得上——
    /// 道路寬、可走範圍和牆保持距離、出生點都走得到、路人和女主角不會擋住唯一的路、地塊不重疊。
    /// 這些只用規格算，不建出場景；建出來之後的檢查在 PlayMode 的 HomeStreetPlayTests。
    /// </summary>
    public class HomeStreetTests
    {
        const string Folder = "Assets/Homebound/Content/Locations/HomeStreet/";
        const string DefinitionPath = Folder + "HomeStreet.asset";
        const string PrefabPath = Folder + "HomeStreet.prefab";

        static LocationDefinition LoadDefinition()
        {
            var definition = AssetDatabase.LoadAssetAtPath<LocationDefinition>(DefinitionPath);
            Assert.IsNotNull(definition, "找不到地點定義檔 " + DefinitionPath);
            return definition;
        }

        // ---- 定義檔與 prefab ----

        [Test]
        public void Definition_Validates()
        {
            CollectionAssert.IsEmpty(LoadDefinition().Validate());
        }

        [Test]
        public void Definition_IsAPublicStreetWithPedestrians()
        {
            LocationDefinition definition = LoadDefinition();
            Assert.AreEqual("home_street", definition.id);
            Assert.AreEqual("住家附近的街道", definition.displayName);
            Assert.AreEqual(LocationPrivacy.Public, definition.privacy, "街上是公共地點（R16）");
            Assert.IsTrue(definition.hasPassengers, "街上有路人");
        }

        [Test]
        public void Prefab_RootHasLocationRootAndTheBuilder_AndIsNotPrebuilt()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, "找不到 prefab " + PrefabPath);
            Assert.AreSame(prefab, LoadDefinition().prefab, "定義檔指向這個 prefab");
            Assert.IsNotNull(prefab.GetComponent<LocationRoot>(), "根物件有 LocationRoot");
            Assert.IsNotNull(prefab.GetComponent<HomeStreetLocation>(), "根物件有建造器");
            Assert.AreEqual(0, prefab.transform.childCount, "prefab 不能存建好的內容（進入 Play Mode 時才建，否則會建兩次）");
            Assert.AreEqual(Vector3.zero, prefab.transform.position, "地點建在原點");
        }

        // ---- 尺寸 ----

        [Test]
        public void Road_IsANarrowResidentialRoad_WithEdgeLinesInsideTheDitches()
        {
            Assert.That(HomeStreetSpec.RoadWidth, Is.InRange(4.5f, 5.0f), "住宅區的生活道路寬 4.5–5 公尺");
            float lineOuter = HomeStreetSpec.EdgeLineX + HomeStreetSpec.EdgeLineWidth / 2f;
            Assert.Less(lineOuter, HomeStreetSpec.RoadHalfWidth - HomeStreetSpec.DitchWidth, "外側線畫在柏油上，不在側溝蓋上");
            Assert.Greater(HomeStreetSpec.EdgeLineX * 2f, 3.0f, "外側線之間要容得下一台車（約 3 公尺以上）");
            Assert.AreEqual(HomeStreetSpec.RoadHalfWidth - HomeStreetSpec.WallMargin, HomeStreetSpec.MainWalkHalfWidth, 1e-4f);
            Assert.Greater(HomeStreetSpec.BendInnerZ, HomeStreetSpec.WalkZMax, "可以走的範圍在轉彎前就結束");
            Assert.Greater(HomeStreetSpec.BendInnerZ, -HomeStreetSpec.WalkZMin);
        }

        [Test]
        public void Parking_StallsCarStopsAndTheParkedCar_FitTheLot()
        {
            Assert.AreEqual(2.5f, HomeStreetSpec.StallWidth, 1e-4f);
            Assert.AreEqual(5.0f, HomeStreetSpec.StallDepth, 1e-4f);
            Assert.LessOrEqual(HomeStreetSpec.StallOuterX, -HomeStreetSpec.RoadHalfWidth, "停車格在地界裡面");
            Assert.AreEqual(HomeStreetSpec.StoreFrontX + HomeStreetSpec.ApronDepth, HomeStreetSpec.StallInnerX, 1e-4f, "停車格從店前的水泥地外緣開始");
            float[] edges = HomeStreetSpec.StallEdgesZ;
            for (int i = 1; i < edges.Length; i++)
                Assert.AreEqual(HomeStreetSpec.StallWidth, edges[i] - edges[i - 1], 1e-4f, "每格寬 2.5 公尺");
            Assert.GreaterOrEqual(edges[0], HomeStreetSpec.LotZMin);
            Assert.LessOrEqual(edges[edges.Length - 1], HomeStreetSpec.BicycleParking.yMin, "停車格不會壓到自行車停放處");
            float doorEdge = HomeStreetSpec.StoreDoorZ + HomeStreetSpec.StoreDoorWidth / 2f;
            Assert.LessOrEqual(doorEdge, edges[0], "店門口前面不畫停車格（走到店門的路）");

            Rect car = HomeStreetSpec.ParkedCar;
            Assert.AreEqual(HomeStreetSpec.CarLength, car.width, 1e-4f);
            Assert.LessOrEqual(HomeStreetSpec.CarLength, 3.4f, "輕自動車長 3.4 公尺以下");
            Assert.LessOrEqual(HomeStreetSpec.CarWidth, 1.48f, "輕自動車寬 1.48 公尺以下");
            Assert.GreaterOrEqual(car.yMin, edges[HomeStreetSpec.ParkedCarStall], "停著的車在自己的格子裡");
            Assert.LessOrEqual(car.yMax, edges[HomeStreetSpec.ParkedCarStall + 1]);
            Assert.GreaterOrEqual(car.xMin, HomeStreetSpec.StallInnerX);
            Assert.LessOrEqual(car.xMax, HomeStreetSpec.StallOuterX);
        }

        [Test]
        public void VendingMachines_StandSideBySide_JustBehindTheRoadBoundary()
        {
            float[] z = HomeStreetSpec.VendingCentersZ;
            Assert.That(z.Length, Is.InRange(2, 3), "2–3 台自動販賣機");
            for (int i = 1; i < z.Length; i++)
                Assert.GreaterOrEqual(z[i] - z[i - 1], HomeStreetSpec.VendingWidth, "相鄰兩台不重疊");
            Assert.GreaterOrEqual(HomeStreetSpec.VendingFrontX, HomeStreetSpec.RoadHalfWidth, "販賣機不佔用道路");
            Assert.That(HomeStreetSpec.VendingHeight, Is.InRange(1.7f, 2.0f));
            Assert.That(HomeStreetSpec.VendingButtonHeight, Is.InRange(0.8f, 1.3f), "按鈕在手搆得到的高度");
            float binMin = HomeStreetSpec.RecycleBinZ - HomeStreetSpec.RecycleBinWidth / 2f;
            Assert.GreaterOrEqual(binMin, z[z.Length - 1] + HomeStreetSpec.VendingWidth / 2f, "回收箱在最後一台旁邊");
        }

        // ---- 可走範圍 ----

        [Test]
        public void EverySpawn_IsInsideTheWalkableArea()
        {
            RectWalkableArea area = HomeStreetSpec.CreateWalkable();
            foreach (Vector3 spot in Spawns())
                Assert.IsTrue(area.Contains(spot), $"出生點 {spot} 不在可走範圍內");
        }

        [Test]
        public void HeroineWalk_IsNearTheVendingMachines_ButAwayFromStartAndTheButton()
        {
            Vector3 heroine = HomeStreetSpec.HeroineWalkSpot;
            Assert.GreaterOrEqual(Vector3.Distance(heroine, HomeStreetSpec.StartSpot), 1.5f, "離 start 至少 1.5 公尺");
            float nearest = float.MaxValue;
            foreach (float z in HomeStreetSpec.VendingCentersZ)
                nearest = Mathf.Min(nearest, Vector3.Distance(heroine, new Vector3(HomeStreetSpec.VendingFrontX, 0f, z)));
            Assert.Less(nearest, 4f, "在自動販賣機附近");
            float buttonZ = HomeStreetSpec.VendingCentersZ[HomeStreetSpec.VendingButtonMachine];
            Assert.Greater(Mathf.Abs(heroine.z - buttonZ), HomeStreetSpec.VendingWidth / 2f + 0.6f, "不站在有按鈕那一台的正前方（她周圍 0.6 公尺玩家走不進去）");
        }

        [Test]
        public void WalkableArea_StaysAtLeast30cmAwayFromWallsBuildingsAndMachines()
        {
            RectWalkableArea area = HomeStreetSpec.CreateWalkable();
            var solids = new List<(Rect rect, string what)>();
            foreach (HomeStreetSpec.Lot lot in HomeStreetSpec.Lots)
            {
                if (lot.Kind == HomeStreetSpec.LotKind.Store) continue;
                if (lot.Kind == HomeStreetSpec.LotKind.Apartment)
                {
                    // 公寓大樓那塊地：門前的步道走得進去（和便利商店一樣另外算），步道兩側的前院和建築是實心的
                    Rect f = lot.Footprint;
                    solids.Add((Rect.MinMaxRect(f.xMin, f.yMin, f.xMax, HomeStreetSpec.ApartmentEntranceZMin), "公寓大樓步道南側的前院"));
                    solids.Add((Rect.MinMaxRect(f.xMin, HomeStreetSpec.ApartmentEntranceZMax, f.xMax, f.yMax), "公寓大樓步道北側的前院"));
                    solids.Add((Rect.MinMaxRect(HomeStreetSpec.ApartmentFrontX, f.yMin, f.xMax, f.yMax), "公寓大樓"));
                    continue;
                }
                solids.Add((lot.Footprint, "地塊 " + lot.Name));
            }
            solids.Add((Rect.MinMaxRect(HomeStreetSpec.StoreBackX, HomeStreetSpec.StoreZMin, HomeStreetSpec.StoreFrontX, HomeStreetSpec.StoreZMax), "店面"));
            solids.Add((Rect.MinMaxRect(-30f, HomeStreetSpec.LotZMin - 0.2f, -HomeStreetSpec.RoadHalfWidth, HomeStreetSpec.LotZMin), "停車場南邊的牆"));
            solids.Add((Rect.MinMaxRect(HomeStreetSpec.StoreBackX, HomeStreetSpec.LotZMax, -HomeStreetSpec.RoadHalfWidth - 0.2f, HomeStreetSpec.LotZMax + HomeStreetSpec.PlanterDepth), "北邊的樹籬花台"));
            foreach (float z in HomeStreetSpec.VendingCentersZ)
                solids.Add((Rect.MinMaxRect(HomeStreetSpec.VendingFrontX, z - HomeStreetSpec.VendingWidth / 2f,
                    HomeStreetSpec.VendingFrontX + HomeStreetSpec.VendingDepth, z + HomeStreetSpec.VendingWidth / 2f), "自動販賣機"));

            foreach (Rect walk in area.Areas)
                foreach ((Rect rect, string what) in solids)
                {
                    float gap = RectDistance(walk, rect);
                    if (gap >= HomeStreetSpec.WallMargin - 1e-4f) continue;
                    // 長方形太近時，再看實際可以走的點（扣掉擋路的東西之後）有沒有靠太近
                    foreach (Vector3 p in Grid(walk, 0.1f))
                        if (area.Contains(p) && PointRectDistance(p, rect) < HomeStreetSpec.WallMargin - 1e-3f)
                            Assert.Fail($"可走範圍的 {p} 離{what}只有 {PointRectDistance(p, rect):F3} 公尺");
                }
        }

        [Test]
        public void PathStartToStoreToApartment_IsWalkable()
        {
            RectWalkableArea area = HomeStreetSpec.CreateWalkable();
            WalkAlong(area, HomeStreetSpec.PathToStore);
            WalkAlong(area, HomeStreetSpec.PathToApartment);
        }

        [Test]
        public void PedestriansAndTheHeroine_DoNotBlockTheWay()
        {
            var spots = HomeStreetSpec.PassengerSpots;
            Assert.That(spots.Length, Is.InRange(2, 4), "2–4 個路人的位置");
            RectWalkableArea area = HomeStreetSpec.CreateWalkable();
            foreach ((Vector3 position, float _, string what) in spots)
            {
                area.BlockCircle(position, HomeStreetSpec.PassengerKeepOut);
                foreach (Vector3 spawn in Spawns())
                    Assert.Greater(Vector3.Distance(spawn, position), HomeStreetSpec.PassengerKeepOut + 0.1f, $"出生點 {spawn} 在路人（{what}）旁邊");
            }
            // 女主角周圍 0.6 公尺（CharacterPresence.DefaultKeepOutRadius）
            area.BlockCircle(HomeStreetSpec.HeroineWalkSpot, 0.6f);
            WalkAlong(area, HomeStreetSpec.PathToStore);
            WalkAlong(area, HomeStreetSpec.PathToApartment);
            Assert.IsTrue(area.Contains(new Vector3(HomeStreetSpec.VendingFrontX - HomeStreetSpec.WallMargin - 0.05f, 0f,
                HomeStreetSpec.VendingCentersZ[HomeStreetSpec.VendingButtonMachine])), "路人和女主角都在的時候，還站得到有按鈕那一台的前面");
        }

        [Test]
        public void Lots_DoNotOverlapEachOtherOrTheRoads()
        {
            HomeStreetSpec.Lot[] lots = HomeStreetSpec.Lots;
            for (int i = 0; i < lots.Length; i++)
            {
                Rect a = lots[i].Footprint;
                Assert.Greater(lots[i].Width, 4f, lots[i].Name);
                for (int j = i + 1; j < lots.Length; j++)
                    Assert.Less(OverlapArea(a, lots[j].Footprint), 1e-3f, $"地塊 {lots[i].Name} 和 {lots[j].Name} 重疊");
                foreach (Rect road in HomeStreetSpec.Roads)
                    Assert.Less(OverlapArea(a, road), 1e-3f, $"地塊 {lots[i].Name} 蓋到路上");
            }
        }

        // ---- 住處的公寓大樓 ----

        [Test]
        public void ApartmentTower_HasAsManyFloorsAsTheElevatorPanel_AndHisFloorIsWhereTheNightViewExpectsIt()
        {
            Assert.AreEqual(ApartmentElevatorSpec.FloorCount, HomeStreetSpec.ApartmentFloors, "大樓的樓層數＝電梯的樓層按鈕數");
            Assert.That(HomeStreetSpec.ApartmentStoryHeight, Is.InRange(2.9f, 3.0f), "每層 2.9–3.0 公尺");
            Assert.That(HisRoomSpec.HomeFloor, Is.InRange(2, HomeStreetSpec.ApartmentFloors), "他住的樓層在大樓裡");
            Assert.AreEqual(-ApartmentNightView.GroundY, HomeStreetSpec.ApartmentFloorY(HisRoomSpec.HomeFloor), 0.3f,
                "他家（5 樓）地板離地面的高度，和窗外夜景假設的一樣");
            Assert.AreEqual(HomeStreetSpec.ApartmentFloorY(HomeStreetSpec.ApartmentFloors + 1), HomeStreetSpec.ApartmentRoofY, 1e-4f);
            Assert.Greater(HomeStreetSpec.ApartmentRoofY, 2.5f * 8.5f, "屋頂比兩層樓的住宅（屋脊約 8.5 公尺）高兩倍以上，遠遠就看得到");
            Assert.AreEqual(HisRoomSpec.BalconyDepth, HomeStreetSpec.ApartmentBalconyDepth, 1e-4f, "陽台的深度和他家從屋裡看到的一樣");
            Assert.GreaterOrEqual(HomeStreetSpec.ApartmentUnitWidth + 1e-4f, HisRoomSpec.UnitWidth + HisRoomSpec.OuterWallThickness,
                "一戶的寬放得下他家（室內淨寬加一道牆）");
        }

        [Test]
        public void ApartmentTower_FitsItsLot_AndTheEntranceSpawnStandsOneMeterInFrontOfTheAutomaticDoor()
        {
            HomeStreetSpec.Lot lot = HomeStreetSpec.Lots.Single(l => l.Kind == HomeStreetSpec.LotKind.Apartment);
            Rect f = lot.Footprint;
            Assert.AreEqual(HomeStreetSpec.RoadHalfWidth, f.xMin, 1e-4f, "大樓那塊地臨主要道路（東側）");
            float canopyOut = HomeStreetSpec.ApartmentFrontX - HomeStreetSpec.ApartmentCanopyDepth;
            Assert.GreaterOrEqual(canopyOut, f.xMin + 0.5f, "遮雨棚沒有伸到路上");
            Assert.GreaterOrEqual(HomeStreetSpec.ApartmentZMin, f.yMin + 1f, "南邊離地界至少 1 公尺");
            Assert.LessOrEqual(HomeStreetSpec.ApartmentZMax, f.yMax - 1f, "北邊離地界至少 1 公尺");
            Assert.LessOrEqual(HomeStreetSpec.ApartmentBackX, f.xMax - 0.5f, "東邊（後面）離地界至少 0.5 公尺");
            Assert.Less(HomeStreetSpec.ApartmentFrontX, HomeStreetSpec.ApartmentCoreBackX);
            Assert.AreEqual(HomeStreetSpec.ApartmentBackX - HomeStreetSpec.ApartmentCoreBackX, 2f * HomeStreetSpec.ApartmentUnitWidth, 1e-3f, "東邊兩跨各一戶");

            // 玄關：自動門在玻璃面的範圍裡；「回家」的出入口（1.4 × 2.4 公尺）整個在玻璃面上
            const float exitWidth = 1.4f, exitHeight = 2.4f;
            float half = HomeStreetSpec.ApartmentDoorWidth / 2f;
            Assert.GreaterOrEqual(HomeStreetSpec.ApartmentDoorCenterZ - half, HomeStreetSpec.ApartmentEntranceZMin);
            Assert.LessOrEqual(HomeStreetSpec.ApartmentDoorCenterZ + half, HomeStreetSpec.ApartmentEntranceZMax);
            Assert.GreaterOrEqual(HomeStreetSpec.ApartmentDoorWidth, exitWidth, "出入口的寬在自動門的開口裡");
            Assert.GreaterOrEqual(HomeStreetSpec.ApartmentGlassTop, exitHeight, "出入口的高在玻璃面（門加欄間）裡");
            Assert.That(HomeStreetSpec.ApartmentLobbyZMin, Is.LessThan(HomeStreetSpec.ApartmentEntranceZMin), "門廳比玻璃面寬");
            Assert.That(HomeStreetSpec.ApartmentLobbyZMax, Is.GreaterThan(HomeStreetSpec.ApartmentEntranceZMax));

            // 通勤流程把「回家」放在出生點背後 1.0 公尺、高 1.2 公尺（CommuteLoop.OnEntered）：要剛好在自動門上
            Vector3 spot = HomeStreetSpec.ApartmentEntranceSpot;
            Vector3 forward = Quaternion.Euler(0f, HomeStreetSpec.ApartmentEntranceYaw, 0f) * Vector3.forward;
            Assert.Less(forward.x, -0.99f, "出生點面向路（從大樓出來時面向的方向）");
            Vector3 exit = spot - forward * 1.0f + Vector3.up * 1.2f;
            Assert.AreEqual(HomeStreetSpec.ApartmentFrontX, exit.x, 0.05f, "出入口在玻璃面上");
            Assert.AreEqual(HomeStreetSpec.ApartmentDoorCenterZ, exit.z, 0.01f, "出入口在自動門的正中間");
            Assert.IsTrue(HomeStreetSpec.CreateWalkable().Contains(spot), "出生點在門前的步道上（走得到）");
            Assert.IsTrue(HomeStreetSpec.ApartmentApproachWalk.Contains(new Vector2(spot.x, spot.z)));
            Assert.AreEqual(HomeStreetSpec.ApartmentFrontX - HomeStreetSpec.WallMargin, HomeStreetSpec.ApartmentApproachWalk.xMax, 1e-4f,
                "步道可以走到玻璃面前 0.3 公尺（伸手按得到）");
        }

        // ---- 車子 ----

        [Test]
        public void CarKinds_FitTheirJapaneseSizeClasses_WithPlausibleWheelsAndBlankPlates()
        {
            foreach (HomeStreetCarKind kind in System.Enum.GetValues(typeof(HomeStreetCarKind)))
            {
                HomeStreetCarShape s = HomeStreetCarShape.For(kind);
                string what = kind.ToString();
                Vector3 size = new Vector3(s.Width, s.Height, s.Length);
                if (kind == HomeStreetCarKind.KeiWagon)
                {
                    Assert.LessOrEqual(s.Length, HomeStreetCars.KeiLimit.z, what + "：輕自動車長 3.4 公尺以下");
                    Assert.LessOrEqual(s.Width, HomeStreetCars.KeiLimit.x, what + "：輕自動車寬 1.48 公尺以下");
                    Assert.LessOrEqual(s.Height, HomeStreetCars.KeiLimit.y);
                    Assert.IsTrue(s.KeiPlate, "輕自動車是黃色車牌");
                    Assert.LessOrEqual(s.Length, HomeStreetSpec.CarLength, "便利商店那台輕自動車放得進規格的範圍");
                    Assert.LessOrEqual(s.Width, HomeStreetSpec.CarWidth);
                }
                else
                {
                    Assert.IsFalse(s.KeiPlate, what + "：不是輕自動車，白色車牌");
                    Assert.That(s.Length, Is.InRange(3.6f, 4.9f), what);
                    if (kind != HomeStreetCarKind.Sedan)
                    {
                        Assert.LessOrEqual(s.Length, HomeStreetCars.SmallLimit.z, what + "：5 ナンバー的長度");
                        Assert.LessOrEqual(s.Width, HomeStreetCars.SmallLimit.x, what + "：5 ナンバー的寬度");
                    }
                    else Assert.LessOrEqual(s.Width, 1.85f, "轎車放得進 2.8 公尺寬的車位（含後照鏡）");
                }
                Assert.That(s.Height, Is.InRange(1.4f, 1.95f), what + " 的高度 " + size);
                Assert.That(s.WheelRadius, Is.InRange(0.27f, 0.36f), what + "：14–17 吋的輪胎");
                Assert.That(s.RimRadius, Is.InRange(0.16f, s.WheelRadius - 0.07f), what + "：輪圈比輪胎小、胎壁夠厚");
                Assert.That(s.Clearance, Is.InRange(0.12f, 0.2f), what + " 的離地高度");
                Assert.Less(s.WheelBase, s.Length - 0.6f, what + "：前後懸都要有");
                Assert.Greater(s.FrontOverhang, s.WheelRadius + 0.1f, what + "：前輪不能超出車頭");
                Assert.Greater(s.Length - s.FrontOverhang - s.WheelBase, s.WheelRadius + 0.1f, what + "：後輪不能超出車尾");
                Assert.Greater(s.GlassFrontZ, s.RoofFrontZ, what + "：擋風玻璃下緣在車頂前緣前面");
                Assert.Greater(s.RoofFrontZ, s.RoofRearZ);
                Assert.Greater(s.RoofRearZ, s.GlassRearZ);
                CollectionAssert.IsNotEmpty(s.Paints, what + " 有顏色可以挑");
                CollectionAssert.DoesNotContain(s.Paints, HomeStreetCarPaint.GlossBlack, "亮黑是飾板用的，不是車漆");
            }
        }

        [Test]
        public void ParkedCars_AllFourKindsHaveAFixedSpot_AlongTheWalkingRoute()
        {
            var kinds = new HashSet<HomeStreetCarKind> { HomeStreetCarKind.KeiWagon, HomeStreetSpec.SecondCarKind };
            foreach ((string lot, HomeStreetCarKind kind) in HomeStreetSpec.FeaturedCars)
            {
                kinds.Add(kind);
                HomeStreetSpec.Lot l = HomeStreetSpec.FindLot(lot);
                Assert.AreEqual(HomeStreetSpec.LotKind.House, l.Kind, lot + " 是獨棟住宅");
                Assert.GreaterOrEqual(l.Width, 9.4f, lot + " 夠寬，有車位");
                Assert.AreEqual(HomeStreetSpec.RoadHalfWidth, Mathf.Abs(l.FrontCenter.x), 1e-4f, lot + " 臨主要道路");
                Assert.That(l.FrontCenter.z, Is.InRange(HomeStreetSpec.WalkZMin, HomeStreetSpec.WalkZMax), lot + " 在走得到的那一段");
            }
            Assert.AreEqual(System.Enum.GetValues(typeof(HomeStreetCarKind)).Length, kinds.Count, "四種車都有固定的位置");
        }

        [Test]
        public void StoreLot_BothCarsTouchTheirCarStops_AndStayInTheirStalls()
        {
            float[] edges = HomeStreetSpec.StallEdgesZ;
            float stopFar = HomeStreetSpec.StallInnerX + HomeStreetSpec.CarStopFromEnd + 0.075f;
            foreach ((HomeStreetCarKind kind, Rect rect, int stall) in new[]
                     {
                         (HomeStreetCarKind.KeiWagon, HomeStreetSpec.ParkedCar, HomeStreetSpec.ParkedCarStall),
                         (HomeStreetSpec.SecondCarKind, HomeStreetSpec.SecondCar, HomeStreetSpec.SecondCarStall),
                     })
            {
                HomeStreetCarShape s = HomeStreetCarShape.For(kind);
                float front = HomeStreetSpec.FrontXAtCarStop(kind);
                float tireFront = front + s.FrontOverhang - s.WheelRadius;
                Assert.AreEqual(stopFar, tireFront, 0.02f, kind + "：前輪剛好碰到車輪擋");
                Assert.GreaterOrEqual(rect.xMin, HomeStreetSpec.StallInnerX, kind + " 在停車格裡");
                Assert.LessOrEqual(rect.xMax, HomeStreetSpec.StallOuterX, kind + " 的車尾沒有超出停車格");
                Assert.LessOrEqual(front + s.Length, rect.xMax + 1e-3f, kind + "：擋路的範圍蓋住整台車");
                Assert.GreaterOrEqual(rect.yMin, edges[stall], kind + " 在自己的格子裡");
                Assert.LessOrEqual(rect.yMax, edges[stall + 1]);
                CollectionAssert.Contains(HomeStreetSpec.Obstacles, rect, kind + " 從可走範圍扣掉了");
            }
            Assert.AreNotEqual(0, HomeStreetSpec.SecondCarStall, "第 1 格是從店門口走回路上的路線，要空著");
        }

        [Test]
        public void MonthlyParkingLot_FitsThreeStalls_AndItsCarsBackUpToTheWheelStops()
        {
            HomeStreetSpec.Lot lot = HomeStreetSpec.FindLot(HomeStreetSpec.ParkingLotName);
            Assert.AreEqual(HomeStreetSpec.LotKind.Parking, lot.Kind);
            Assert.AreEqual(HomeStreetSpec.RoadHalfWidth, Mathf.Abs(lot.FrontCenter.x), 1e-4f, "臨主要道路");
            Assert.GreaterOrEqual(lot.Width, 3f * HomeStreetSpec.ParkingStallWidth + 1f, "三格加兩邊的空間");
            Assert.Greater(lot.Depth, -HomeStreetSpec.ParkingBackZ + 0.2f, "後面的牆在地塊裡");
            var stalls = new HashSet<int>();
            foreach ((int stall, HomeStreetCarKind kind, HomeStreetCarPaint paint) in HomeStreetSpec.ParkingCars)
            {
                Assert.That(stall, Is.InRange(0, 2));
                Assert.IsTrue(stalls.Add(stall), "一格只停一台");
                HomeStreetCarShape s = HomeStreetCarShape.For(kind);
                CollectionAssert.Contains(s.Paints, paint, kind + " 常見的顏色");
                float front = HomeStreetSpec.ParkingCarFrontZ(kind);
                Assert.LessOrEqual(front, -0.6f, kind + "：車頭在地界後面（不會伸到路上）");
                Assert.GreaterOrEqual(front - s.Length, HomeStreetSpec.ParkingBackZ + 0.1f, kind + "：車尾沒有撞到後面的牆");
                float rearTire = front - s.FrontOverhang - s.WheelBase - s.WheelRadius;
                Assert.AreEqual(HomeStreetSpec.ParkingCarStopZ + 0.075f, rearTire, 0.02f, kind + "：後輪碰到車輪擋");
                Assert.LessOrEqual(s.Width + 2f * HomeStreetSpec.MirrorReach, HomeStreetSpec.ParkingStallWidth, kind + " 停得進一格（含後照鏡）");
            }
            Assert.Less(stalls.Count, 3, "留一格空著");
        }

        // ---- 路面標線 ----

        [Test]
        public void RoadMarkings_GreenStripsSitBetweenTheEdgeLineAndTheDitch_AndTheTrianglesAreOnTheSideStreet()
        {
            Assert.AreEqual(HomeStreetSpec.EdgeLineX + HomeStreetSpec.EdgeLineWidth / 2f, HomeStreetSpec.GreenStripInnerX, 1e-4f, "綠色鋪面從外側線的外緣開始");
            Assert.AreEqual(HomeStreetSpec.RoadHalfWidth - HomeStreetSpec.DitchWidth, HomeStreetSpec.GreenStripOuterX, 1e-4f, "到側溝為止");
            Assert.Less(HomeStreetSpec.GreenStripEndZ, HomeStreetSpec.BendInnerZ, "在轉彎前結束");
            foreach (float z in HomeStreetSpec.PriorityMarkCentersZ)
                Assert.That(z, Is.InRange(HomeStreetSpec.SideStreetZMin + 0.6f, HomeStreetSpec.SideStreetZMax - 0.6f), "倒三角形在岔路上");
            Assert.Less(HomeStreetSpec.PriorityMarkTipX, HomeStreetSpec.PriorityMarkBaseX, "尖端朝從岔路開過來的人（-X），寬的那一邊靠路口");
            Assert.Less(HomeStreetSpec.PriorityMarkBaseX, HomeStreetSpec.StopLineX, "在停止線前面");
        }

        // ---- 車子的網格（只建一台車，不建整條街） ----

        [Test]
        public void EveryCarKind_BuildsAMeshOfTheRightSize_WithOutwardNormals_WithinTheTriangleBudget()
        {
            var generated = new List<Object>();
            var root = new GameObject("【自動測試】車子");
            try
            {
                HomeStreetMaterials m = HomeStreetMaterials.Create(1, generated);
                foreach (HomeStreetCarKind kind in System.Enum.GetValues(typeof(HomeStreetCarKind)))
                {
                    var group = new GameObject(kind.ToString());
                    group.transform.SetParent(root.transform, false);
                    var c = new HomeStreetContext(group.transform, m, 1, generated);
                    HomeStreetCarShape s = HomeStreetCarShape.For(kind);
                    HomeStreetCars.Park(c, Matrix4x4.identity, Vector3.zero, 0f, kind, s.Paints[0], "Car_Test");
                    c.FlushMeshes();
                    CollectionAssert.IsNotEmpty(c.Items, "車子登記了");
                    Assert.IsTrue(c.Items[0].Solid, "停著的車是實心的");
                    Assert.IsNotNull(group.GetComponentInChildren<BoxCollider>(), "車子有碰撞體");

                    var body = new Bounds();
                    bool first = true;
                    int triangles = 0;
                    float tireBottom = float.MaxValue;
                    foreach (MeshFilter f in group.GetComponentsInChildren<MeshFilter>())
                    {
                        Mesh mesh = f.sharedMesh;
                        Material material = f.GetComponent<MeshRenderer>().sharedMaterial;
                        if (material == m.ContactShadow) continue; // 地上那一塊陰影比車大一點
                        triangles += mesh.triangles.Length / 3;
                        Vector3[] vertices = mesh.vertices;
                        Vector3[] normals = mesh.normals;
                        for (int i = 0; i < normals.Length; i++)
                        {
                            Assert.AreEqual(1f, normals[i].magnitude, 0.01f, $"{kind} 的 {mesh.name} 有不是單位長度的法線");
                            if (first)
                            {
                                body = new Bounds(vertices[i], Vector3.zero);
                                first = false;
                            }
                            else body.Encapsulate(vertices[i]);
                        }
                        if (material == m.Rubber)
                            foreach (Vector3 v in vertices) tireBottom = Mathf.Min(tireBottom, v.y);
                        if (material == m.CarSolid.Material || material == m.CarMetallic.Material)
                        {
                            // 車身的法線大多朝外（背向車子中心）；門把、後照鏡朝車身的那一面例外
                            int outward = 0;
                            var center = new Vector3(0f, s.Height * 0.45f, 0f);
                            for (int i = 0; i < vertices.Length; i++)
                                if (Vector3.Dot(normals[i], vertices[i] - center) > 0f) outward++;
                            Assert.Greater(outward, vertices.Length * 0.9f, $"{kind} 的車身有很多法線朝內（面翻了？）");
                        }
                    }
                    Assert.AreEqual(0f, tireBottom, 0.01f, kind + "：輪胎著地");
                    Assert.AreEqual(s.Height, body.max.y, 0.04f, kind + " 的高度（含天線）");
                    Assert.AreEqual(s.Length, body.size.z, 0.05f, kind + " 的長度（含車牌）");
                    Assert.That(body.size.x, Is.InRange(s.Width, s.Width + 0.34f), kind + " 的寬度（含後照鏡）");
                    Assert.AreEqual(0f, body.center.x, 0.01f, kind + " 左右對稱");
                    Assert.Less(triangles, 9000, kind + " 的三角形太多");
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
                foreach (Object o in generated)
                    if (o != null) Object.DestroyImmediate(o);
            }
        }

        // ---- 小工具 ----

        static IEnumerable<Vector3> Spawns()
        {
            yield return HomeStreetSpec.StartSpot;
            yield return HomeStreetSpec.StoreFrontSpot;
            yield return HomeStreetSpec.ApartmentEntranceSpot;
            yield return HomeStreetSpec.HeroineWalkSpot;
        }

        /// <summary>沿著路點走（每步 5 公分，碰到邊界時沿著邊界滑），每個路點都要走到（誤差 1 公分以內）。</summary>
        static void WalkAlong(IWalkableArea area, Vector3[] waypoints)
        {
            Vector3 p = waypoints[0];
            for (int i = 1; i < waypoints.Length; i++)
            {
                Vector3 target = waypoints[i];
                for (int guard = 0; guard < 20000 && (p - target).sqrMagnitude > 1e-6f; guard++)
                {
                    Vector3 moved = area.Clamp(p, Vector3.MoveTowards(p, target, 0.05f));
                    if ((moved - p).sqrMagnitude < 1e-10f) break;
                    p = moved;
                }
                Assert.Less(Vector3.Distance(p, target), 0.01f, $"走不到第 {i} 個路點 {target}，停在 {p}");
            }
        }

        static IEnumerable<Vector3> Grid(Rect r, float step)
        {
            for (float x = r.xMin; x <= r.xMax + 1e-4f; x += step)
                for (float z = r.yMin; z <= r.yMax + 1e-4f; z += step)
                    yield return new Vector3(x, 0f, z);
        }

        static float RectDistance(Rect a, Rect b)
        {
            float dx = Mathf.Max(0f, Mathf.Max(a.xMin - b.xMax, b.xMin - a.xMax));
            float dz = Mathf.Max(0f, Mathf.Max(a.yMin - b.yMax, b.yMin - a.yMax));
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        static float PointRectDistance(Vector3 p, Rect r)
        {
            float dx = Mathf.Max(0f, Mathf.Max(r.xMin - p.x, p.x - r.xMax));
            float dz = Mathf.Max(0f, Mathf.Max(r.yMin - p.z, p.z - r.yMax));
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        static float OverlapArea(Rect a, Rect b)
        {
            float w = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
            float h = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
            return w > 0f && h > 0f ? w * h : 0f;
        }
    }
}
