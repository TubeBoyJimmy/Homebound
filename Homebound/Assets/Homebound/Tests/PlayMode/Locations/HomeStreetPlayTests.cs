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
