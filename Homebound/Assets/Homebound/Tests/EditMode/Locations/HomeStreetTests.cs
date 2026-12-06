using System.Collections.Generic;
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
                if (lot.Kind != HomeStreetSpec.LotKind.Store) solids.Add((lot.Footprint, "地塊 " + lot.Name));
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
