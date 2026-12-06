using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Homebound.Interaction;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Player;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 住家附近的街道（M5 地點 home_street）建出來之後：通過共通檢查、可走範圍沒有穿過實心的東西也和它們保持 0.3 公尺、
    /// 從 start 走得到每個出生點、start → 便利商店 → 公寓的路走得通、自動販賣機的按鈕對得到準心、路人的位置、燈光的預算。
    /// </summary>
    public class HomeStreetPlayTests
    {
        const string DefinitionPath = "Assets/Homebound/Content/Locations/HomeStreet/HomeStreet.asset";

        LocationRoot _root;

        [UnitySetUp]
        public IEnumerator BuildStreet()
        {
            var definition = LocationTestUtil.LoadAsset<LocationDefinition>(DefinitionPath);
            Assert.IsNotNull(definition, "找不到地點定義檔");
            LocationTestUtil.ClearScene(); // 前一個測試留下的 Boot 場景（玩家、女主角）不能干擾檢查
            _root = LocationTestUtil.BuildStandalone<HomeStreetLocation>(definition: definition);
            yield return null;
            // 等一次物理更新，讓剛產生的碰撞體可以被射線打到
            yield return new WaitForFixedUpdate();
        }

        [TearDown]
        public void TearDown()
        {
            LocationTestUtil.DestroyAllLocations();
        }

        [UnityTest]
        public IEnumerator Street_PassesTheCommonAudit_AndNothingSolidBlocksTheRoad()
        {
            yield return null;
            Assert.IsTrue(_root.IsBuilt);
            Assert.AreSame(_root, LocationRoot.Current);
            Assert.AreEqual("home_street", _root.Id);
            CollectionAssert.IsEmpty(LocationAudit.Check(_root));
            CollectionAssert.IsEmpty(LocationAudit.FindWalkableInsideSolids(_root));
        }

        [UnityTest]
        public IEnumerator Spawns_AllExist_AndEveryOneIsReachableFromStart()
        {
            yield return null;
            IWalkableArea walkable = _root.Walkable;
            LocationSpawnPoint start = _root.FindSpawn(LocationRoot.DefaultSpawnId);
            Assert.IsNotNull(start);
            Assert.Greater((start.Facing * Vector3.forward).z, 0.9f, "start 面向住處（沿著街道，+Z）");
            var expected = new[] { HomeStreetSpec.StoreFrontSpawnId, HomeStreetSpec.ApartmentEntranceSpawnId, HomeStreetSpec.HeroineWalkSpawnId };
            foreach (string id in expected) Assert.IsNotNull(_root.FindSpawn(id), $"沒有 {id} 出生點");

            // 每個出生點都從 start 走過去（沿著路中央，再轉進去）
            foreach (LocationSpawnPoint spawn in _root.Spawns)
            {
                if (spawn.Id == LocationRoot.DefaultSpawnId) continue;
                Vector3 target = spawn.Position;
                var waypoints = new List<Vector3> { start.Position, new Vector3(0f, 0f, start.Position.z + 1f) };
                if (target.x < -HomeStreetSpec.RoadHalfWidth) waypoints.Add(new Vector3(-1.5f, 0f, target.z)); // 停車場裡的點：先走到路邊
                else waypoints.Add(new Vector3(0f, 0f, target.z));
                waypoints.Add(target);
                Walk(walkable, waypoints, spawn.Id);
            }
        }

        [UnityTest]
        public IEnumerator Path_StartToStoreFront_ThenToTheApartmentEntrance_IsWalkable()
        {
            yield return null;
            Assert.AreEqual(HomeStreetSpec.StartSpot, _root.FindSpawn(LocationRoot.DefaultSpawnId).Position);
            Assert.AreEqual(HomeStreetSpec.StoreFrontSpot, _root.FindSpawn(HomeStreetSpec.StoreFrontSpawnId).Position);
            Assert.AreEqual(HomeStreetSpec.ApartmentEntranceSpot, _root.FindSpawn(HomeStreetSpec.ApartmentEntranceSpawnId).Position);
            Walk(_root.Walkable, HomeStreetSpec.PathToStore, "start → store_front");
            Walk(_root.Walkable, HomeStreetSpec.PathToApartment, "store_front → apartment_entrance");
        }

        [UnityTest]
        public IEnumerator VendingMachineButton_CanBeAimedAtFromTheRoad()
        {
            yield return null;
            PressButton[] buttons = _root.GetComponentsInChildren<PressButton>();
            PressButton button = buttons.Single(b => b.InteractableName == "自動販賣機");
            Assert.IsNotNull(button.GetComponent<Collider>(), "按鈕要有碰撞體");
            Assert.IsNotNull(button.GetComponent<Renderer>(), "按鈕有自己的 renderer（按下時閃黃色）");
            Assert.AreSame(button, _root.GetComponent<HomeStreetLocation>().VendingButton);
            Assert.IsTrue(LocationAudit.CanAimAt(_root.Walkable, button), "從走得到的位置對得到準心");

            // 站在那一台正前方的路邊，看著按鈕
            Vector3 center = button.GetComponent<Collider>().bounds.center;
            var stand = new Vector3(HomeStreetSpec.MainWalkHalfWidth - 0.4f, 0f, center.z);
            Assert.IsTrue(_root.Walkable.Contains(stand));
            Vector3 eye = stand + Vector3.up * LocationAudit.EyeHeight;
            IInteractable aimed = DesktopAim.FindTarget(new Ray(eye, (center - eye).normalized));
            Assert.AreSame(button, aimed, $"從 {stand} 看按鈕，準心對到的是 {aimed?.InteractableName}");
            Assert.That(center.y, Is.InRange(0.8f, 1.3f), "按鈕在手搆得到的高度");

            int before = button.PressCount;
            button.OnPressed();
            Assert.AreEqual(before + 1, button.PressCount);
        }

        [UnityTest]
        public IEnumerator Walkable_KeepsAtLeast30cmFromEverySolidThing()
        {
            yield return null;
            var area = (RectWalkableArea)_root.Walkable;
            Physics.SyncTransforms();
            var hits = new Collider[16];
            const float radius = HomeStreetSpec.WallMargin - 0.01f;
            int checkedPoints = 0;
            foreach (Rect rect in area.Areas)
            {
                for (float x = rect.xMin; x <= rect.xMax + 1e-4f; x += 0.2f)
                {
                    for (float z = rect.yMin; z <= rect.yMax + 1e-4f; z += 0.2f)
                    {
                        var p = new Vector3(x, 0f, z);
                        if (!area.Contains(p)) continue;
                        checkedPoints++;
                        int count = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * 0.3f, p + Vector3.up * 1.8f, radius, hits,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                        for (int i = 0; i < count; i++)
                        {
                            if (hits[i].bounds.max.y < 0.2f) continue; // 地面
                            Assert.Fail($"可走範圍的 ({x:F2}, {z:F2}) 離 {hits[i].name} 不到 {HomeStreetSpec.WallMargin} 公尺");
                        }
                    }
                }
            }
            Assert.Greater(checkedPoints, 3000, "檢查的點太少，範圍可能是空的");
        }

        [UnityTest]
        public IEnumerator Road_IsClearFromEndToEnd()
        {
            yield return null;
            IWalkableArea walkable = _root.Walkable;
            foreach (float x in new[] { -1.5f, 0f, 1.2f })
                for (float z = HomeStreetSpec.WalkZMin; z <= HomeStreetSpec.WalkZMax; z += 0.1f)
                    Assert.IsTrue(walkable.Contains(new Vector3(x, 0f, z)), $"路上的 ({x}, {z:F1}) 被擋住了");
            Walk(walkable, new[] { new Vector3(0f, 0f, HomeStreetSpec.WalkZMin), new Vector3(0f, 0f, HomeStreetSpec.WalkZMax) }, "整條路");
            Vector3 beyond = walkable.Clamp(new Vector3(0f, 0f, HomeStreetSpec.WalkZMax + 5f));
            Assert.AreEqual(HomeStreetSpec.WalkZMax, beyond.z, 1e-3f, "可以走的範圍在轉彎前結束");
        }

        [UnityTest]
        public IEnumerator Pedestrians_StandAtTheVendingMachineTheStoreAndTheBicycles()
        {
            yield return null;
            IReadOnlyList<PassengerSpot> spots = _root.PassengerSpots;
            Assert.That(spots.Count, Is.InRange(2, 4), "2–4 個路人的位置");
            foreach (PassengerSpot spot in spots)
            {
                Assert.AreEqual(PassengerPose.Stand, spot.Pose);
                Assert.AreEqual(0f, spot.transform.position.y, 1e-4f);
                foreach (LocationSpawnPoint spawn in _root.Spawns)
                    Assert.Greater(Vector3.Distance(spot.Position, spawn.Position), HomeStreetSpec.PassengerKeepOut, $"路人的位置 {spot.Position} 壓到出生點 {spawn.Id}");
            }
            // 路人各自佔 0.35 公尺時，start → 店 → 公寓的路照樣走得通
            RectWalkableArea withPedestrians = HomeStreetSpec.CreateWalkable();
            foreach (PassengerSpot spot in spots) withPedestrians.BlockCircle(spot.Position, HomeStreetSpec.PassengerKeepOut);
            Walk(withPedestrians, HomeStreetSpec.PathToStore, "有路人時 start → store_front");
            Walk(withPedestrians, HomeStreetSpec.PathToApartment, "有路人時 store_front → apartment_entrance");
        }

        [UnityTest]
        public IEnumerator Lighting_StaysWithinTheBudget_AndSetsTheNightSky()
        {
            yield return null;
            Light[] lights = _root.GetComponentsInChildren<Light>();
            Assert.LessOrEqual(lights.Length, HomeStreetSpec.MaxRealtimeLights, "即時燈光太多：" + string.Join(", ", lights.Select(l => l.name)));
            Assert.GreaterOrEqual(lights.Count(l => l.name == "StreetLamp"), 4, "路燈的光池");
            Assert.AreEqual(HomeStreetLighting.NightSky, _root.CameraBackground);
            Assert.IsTrue(RenderSettings.fog, "夜霧");
            Assert.IsNotNull(_root.GetComponentInChildren<ReflectionProbe>());
            // 後製的 Volume（測試組件沒有參照算繪管線，用型別名稱找）
            Assert.IsTrue(_root.GetComponentsInChildren<Behaviour>().Any(b => b.GetType().Name == "Volume"), "地點自己的後製 Volume");
        }

        /// <summary>
        /// 直接看建出來的幾何（不靠規格或登記表）：合併網格的每個三角形取頂點、邊的中點、重心，
        /// 高度在 0.2–1.9 公尺（膝蓋到頭，和 <see cref="LocationAudit.FindWalkableInsideSolids"/> 一樣不算 0.2 公尺以下可以跨過的東西）的點，
        /// 都不能落在可走範圍裡——不管有沒有碰撞體，玩家都不會穿過任何東西。
        /// </summary>
        [UnityTest]
        public IEnumerator StaticGeometry_NeverPokesIntoTheWalkableArea_BetweenKneeAndHeadHeight()
        {
            yield return null;
            IWalkableArea walkable = _root.Walkable;
            Transform statics = _root.transform.Find("HomeStreet/Static");
            Assert.IsNotNull(statics, "合併網格放在 HomeStreet/Static 底下");
            var problems = new List<string>();
            int checkedPoints = 0;
            var samples = new Vector3[7];
            foreach (MeshFilter filter in statics.GetComponentsInChildren<MeshFilter>())
            {
                Mesh mesh = filter.sharedMesh;
                Matrix4x4 toWorld = filter.transform.localToWorldMatrix;
                Vector3[] vertices = mesh.vertices;
                int[] triangles = mesh.triangles;
                for (int t = 0; t < triangles.Length && problems.Count < 10; t += 3)
                {
                    Vector3 a = toWorld.MultiplyPoint3x4(vertices[triangles[t]]);
                    Vector3 b = toWorld.MultiplyPoint3x4(vertices[triangles[t + 1]]);
                    Vector3 c = toWorld.MultiplyPoint3x4(vertices[triangles[t + 2]]);
                    samples[0] = a;
                    samples[1] = b;
                    samples[2] = c;
                    samples[3] = (a + b) / 2f;
                    samples[4] = (b + c) / 2f;
                    samples[5] = (c + a) / 2f;
                    samples[6] = (a + b + c) / 3f;
                    foreach (Vector3 p in samples)
                    {
                        if (p.y < 0.2f || p.y > 1.9f) continue;
                        checkedPoints++;
                        if (!walkable.Contains(p)) continue;
                        problems.Add($"{mesh.name} 的 ({p.x:F2}, {p.y:F2}, {p.z:F2})");
                        break;
                    }
                }
            }
            CollectionAssert.IsEmpty(problems, "這些網格伸進可以走的範圍（膝蓋到頭的高度）");
            Assert.Greater(checkedPoints, 20000, "檢查的點太少");
        }

        /// <summary>
        /// 停著的車：每台都有碰撞體（實心）、整台車（含後照鏡）離可走範圍至少 0.3 公尺；四種車（輕自動車、小型車、廂型車、轎車）
        /// 都有至少一台從路上（站著、眼睛的高度）直接看得到，中間沒有被牆或大門擋住。
        /// </summary>
        [UnityTest]
        public IEnumerator ParkedCars_AreSolid_StayOffTheWalkableArea_AndAllFourKindsCanBeSeenFromTheRoad()
        {
            yield return null;
            var street = _root.GetComponent<HomeStreetLocation>();
            var area = (RectWalkableArea)_root.Walkable;
            List<HomeStreetItem> cars = street.Items.Where(i => i.Name.StartsWith("Car_")).ToList();
            Assert.GreaterOrEqual(cars.Count, 4, "至少四台車");
            Physics.SyncTransforms();
            Collider[] colliders = _root.GetComponentsInChildren<Collider>();
            var seen = new HashSet<string>();
            foreach (HomeStreetItem car in cars)
            {
                string[] parts = car.Name.Split(':');
                Assert.AreEqual(2, parts.Length, car.Name + " 的登記名稱是「碰撞體名稱:種類」");
                Collider collider = colliders.FirstOrDefault(c => c.name == parts[0]);
                Assert.IsNotNull(collider, car.Name + " 沒有碰撞體");
                Assert.IsTrue(collider.bounds.Intersects(car.Bounds), car.Name + " 的碰撞體不在車子的位置");
                Vector3? near = WalkablePointsNear(area, car.Bounds, HomeStreetSpec.WallMargin - 0.01f).Cast<Vector3?>().FirstOrDefault();
                Assert.IsNull(near, $"{car} 離可走範圍的 {near} 不到 {HomeStreetSpec.WallMargin} 公尺");
                if (CanBeSeenFromTheRoad(area, collider)) seen.Add(parts[1]);
            }
            CollectionAssert.AreEquivalent(System.Enum.GetNames(typeof(HomeStreetCarKind)), seen, "四種車都要從路上看得到");
        }

        /// <summary>
        /// 新加的街道小物（名牌、信箱、錶、冷氣、盆栽、腳踏車、電線桿上的牌子……）：每一類都真的有放，
        /// 而且在膝蓋到頭的高度上和可走範圍至少保持 <see cref="HomeStreetSpec.ItemClearance"/>（沒有碰撞體也不會擋路或穿過玩家）。
        /// </summary>
        [UnityTest]
        public IEnumerator StreetDetails_ArePlaced_AndStayOutOfTheWay()
        {
            yield return null;
            var street = _root.GetComponent<HomeStreetLocation>();
            var area = (RectWalkableArea)_root.Walkable;
            List<HomeStreetItem> details = street.Items.Where(i => !i.Name.StartsWith("Car_")).ToList();
            int Count(params string[] prefixes) => details.Count(i => prefixes.Any(p => i.Name.StartsWith(p)));
            Assert.GreaterOrEqual(Count("Nameplate_"), 10, "門柱上的名牌");
            Assert.GreaterOrEqual(Count("MailSlot_", "Mailbox_"), 10, "信箱");
            Assert.GreaterOrEqual(Count("ElectricMeter_", "GasMeter_", "Propane_"), 10, "電錶、瓦斯錶、桶裝瓦斯");
            Assert.GreaterOrEqual(Count("AcPipe_", "WallAc_"), 5, "冷氣的配管蓋、二樓的室外機");
            Assert.GreaterOrEqual(Count("WallPot_", "GatePot_", "Planter_"), 10, "盆栽、花台");
            Assert.GreaterOrEqual(Count("Bicycle_"), 3, "院子、車位裡的腳踏車");
            Assert.GreaterOrEqual(Count("PoleNumberPlate", "PoleWrapAd", "PoleAddressPlate"), 6, "電線桿上的牌子");
            Assert.AreEqual(1, Count("TJunctionSign"), "T 字路口的警告標誌");
            foreach (HomeStreetItem item in details)
            {
                Assert.IsFalse(item.Solid, item.Name + "：小物都沒有碰撞體");
                if (item.Bounds.max.y < 0.05f || item.Bounds.min.y > 2.1f) continue; // 貼在地上的、比人高的
                Vector3? near = WalkablePointsNear(area, item.Bounds, HomeStreetSpec.ItemClearance).Cast<Vector3?>().FirstOrDefault();
                Assert.IsNull(near, $"{item} 離可走範圍的 {near} 不到 {HomeStreetSpec.ItemClearance} 公尺");
            }
        }

        /// <summary>
        /// 合併網格的數量（大約就是繪製次數）和三角形在預算內；用調色盤材質的車漆、小物不會因為顏色多就多出網格
        /// （每種材質在每個 64 公尺的區塊裡只有一個）。
        /// </summary>
        [UnityTest]
        public IEnumerator MergedMeshes_StayWithinTheDrawCallAndTriangleBudget()
        {
            yield return null;
            Transform statics = _root.transform.Find("HomeStreet/Static");
            MeshRenderer[] renderers = statics.GetComponentsInChildren<MeshRenderer>();
            int triangles = renderers.Sum(r => r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3);
            Assert.LessOrEqual(renderers.Length, HomeStreetSpec.MaxStaticRenderers, "合併網格太多（繪製次數）");
            Assert.LessOrEqual(triangles, HomeStreetSpec.MaxStaticTriangles, "三角形太多");
            // 車子和小物都在街道附近的 2 × 2 個區塊裡：每種材質最多 4 個網格
            var merged = new[] { "CarPaintSolid", "CarPaintMetallic", "CarLens", "CarGlass", "CarTrim", "ContactShadow", "Rubber", "Props" };
            foreach (string name in merged)
            {
                int count = renderers.Count(r => r.sharedMaterial.name == name);
                Assert.That(count, Is.InRange(1, 4), $"材質 {name} 有 {count} 個網格：同材質的東西沒有合併");
            }
        }

        /// <summary>
        /// 街道來回建、刪兩次（像換地點那樣），材質、貼圖、網格的數量不會增加：建的時候產生的東西，地點刪掉時都一起刪掉。
        /// 第一次建（SetUp）已經把只建一次的共用東西建好了。
        /// </summary>
        [UnityTest]
        public IEnumerator RebuildingTheStreetTwice_LeavesNoMaterialsTexturesOrMeshesBehind()
        {
            var definition = LocationTestUtil.LoadAsset<LocationDefinition>(DefinitionPath);
            Object.Destroy(_root.gameObject);
            yield return null;
            yield return null;
            int before = CountAssets();
            for (int i = 0; i < 2; i++)
            {
                LocationRoot root = LocationTestUtil.BuildStandalone<HomeStreetLocation>(definition: definition);
                yield return null;
                Assert.IsTrue(root.IsBuilt);
                Assert.Greater(CountAssets(), before, "建好的街道有自己的材質、貼圖、網格");
                Object.Destroy(root.gameObject);
                yield return null;
                yield return null;
            }
            int after = CountAssets();
            Assert.LessOrEqual(after, before, $"來回兩次之後，材質＋貼圖＋網格從 {before} 個變成 {after} 個：街道的東西沒有刪乾淨");
        }

        static int CountAssets()
        {
            return Resources.FindObjectsOfTypeAll<Material>().Length + Resources.FindObjectsOfTypeAll<Texture2D>().Length
                + Resources.FindObjectsOfTypeAll<Mesh>().Length;
        }

        /// <summary>可走範圍裡（每 0.1 公尺取一點）落在 bounds 往外 margin 公尺之內的點（只看水平方向）。</summary>
        static IEnumerable<Vector3> WalkablePointsNear(RectWalkableArea area, Bounds bounds, float margin)
        {
            float x0 = bounds.min.x - margin, x1 = bounds.max.x + margin, z0 = bounds.min.z - margin, z1 = bounds.max.z + margin;
            foreach (Rect rect in area.Areas)
            {
                float ax = Mathf.Max(rect.xMin, x0), bx = Mathf.Min(rect.xMax, x1), az = Mathf.Max(rect.yMin, z0), bz = Mathf.Min(rect.yMax, z1);
                if (ax > bx || az > bz) continue;
                for (float x = ax; x <= bx + 1e-4f; x += 0.1f)
                    for (float z = az; z <= bz + 1e-4f; z += 0.1f)
                    {
                        var p = new Vector3(x, 0f, z);
                        if (area.Contains(p)) yield return p;
                    }
            }
        }

        /// <summary>從路上（可走範圍裡、15 公尺內、眼睛的高度）看這台車的車窗那一帶，有沒有哪一點第一個看到的就是它。</summary>
        static bool CanBeSeenFromTheRoad(RectWalkableArea area, Collider car)
        {
            Bounds b = car.bounds;
            var target = new Vector3(b.center.x, b.min.y + b.size.y * 0.8f, b.center.z);
            foreach (Rect rect in area.Areas)
                for (float x = rect.xMin; x <= rect.xMax + 1e-4f; x += 0.6f)
                    for (float z = rect.yMin; z <= rect.yMax + 1e-4f; z += 0.6f)
                    {
                        var stand = new Vector3(x, 0f, z);
                        if (!area.Contains(stand) || (stand - new Vector3(target.x, 0f, target.z)).magnitude > 15f) continue;
                        Vector3 eye = stand + Vector3.up * LocationAudit.EyeHeight;
                        Vector3 toCar = target - eye;
                        if (Physics.Raycast(eye, toCar.normalized, out RaycastHit hit, toCar.magnitude + 0.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                            && hit.collider == car) return true;
                    }
            return false;
        }

        /// <summary>沿著路點走（每步 5 公分，用地點的 Clamp，碰到邊界時沿著邊界滑），每個路點都要走到。</summary>
        static void Walk(IWalkableArea area, IReadOnlyList<Vector3> waypoints, string what)
        {
            Vector3 p = waypoints[0];
            Assert.IsTrue(area.Contains(p), $"{what}：起點 {p} 不在可走範圍內");
            for (int i = 1; i < waypoints.Count; i++)
            {
                Vector3 target = waypoints[i];
                for (int guard = 0; guard < 20000 && (p - target).sqrMagnitude > 1e-6f; guard++)
                {
                    Vector3 moved = area.Clamp(p, Vector3.MoveTowards(p, target, 0.05f));
                    if ((moved - p).sqrMagnitude < 1e-10f) break;
                    p = moved;
                }
                Assert.Less(Vector3.Distance(p, target), 0.01f, $"{what}：走不到第 {i} 個路點 {target}，停在 {p}");
            }
        }
    }
}
