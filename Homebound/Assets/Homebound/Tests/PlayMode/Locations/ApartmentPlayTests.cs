using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 公寓的地點（M5）：實際建出公寓電梯（一般、受困）和他的住處，跑共通檢查，再檢查各自的重點：
    /// 電梯的每個按鈕都對得到準心、受困時主燈熄滅、沒有乘客位置；住處的家具不在可走範圍裡、座位都能用、東西都在房間裡。
    /// </summary>
    public class ApartmentPlayTests
    {
        const string Folder = "Assets/Homebound/Content/Locations/Apartment/";

        [SetUp]
        public void SetUp()
        {
            LocationTestUtil.ClearScene(); // 前一個測試留下的 Boot 場景（玩家、女主角）不能干擾檢查
        }

        [TearDown]
        public void TearDown()
        {
            LocationTestUtil.DestroyAllLocations();
        }

        static LocationRoot BuildElevator(bool stuck)
        {
            var def = LocationTestUtil.LoadAsset<LocationDefinition>(Folder + (stuck ? "ApartmentElevatorStuck" : "ApartmentElevator") + ".asset");
            Assert.IsNotNull(def, "找不到電梯的定義檔");
            return LocationTestUtil.BuildStandalone<ApartmentElevatorLocation>(b => b.Configure(stuck), def);
        }

        static LocationRoot BuildRoom()
        {
            var def = LocationTestUtil.LoadAsset<LocationDefinition>(Folder + "HisRoom.asset");
            Assert.IsNotNull(def, "找不到他的住處的定義檔");
            return LocationTestUtil.BuildStandalone<HisRoomLocation>(null, def);
        }

        static string Lines(IEnumerable<string> items) => string.Join("\n", items);

        // ---- 公寓電梯 ----

        [UnityTest]
        public IEnumerator Elevator_PassesTheAudit()
        {
            LocationRoot root = BuildElevator(stuck: false);
            yield return null;
            Assert.AreEqual("apartment_elevator", root.Id);
            CollectionAssert.IsEmpty(LocationAudit.Check(root));
            CollectionAssert.IsEmpty(LocationAudit.FindWalkableInsideSolids(root));
        }

        [UnityTest]
        public IEnumerator ElevatorStuck_PassesTheAudit()
        {
            LocationRoot root = BuildElevator(stuck: true);
            yield return null;
            Assert.AreEqual("apartment_elevator_stuck", root.Id);
            Assert.AreEqual(LocationPrivacy.Private, root.Definition.privacy);
            CollectionAssert.IsEmpty(LocationAudit.Check(root));
            CollectionAssert.IsEmpty(LocationAudit.FindWalkableInsideSolids(root));
        }

        [UnityTest]
        public IEnumerator Elevator_EveryButtonCanBeAimedAtFromTheWalkableArea([Values(false, true)] bool stuck)
        {
            LocationRoot root = BuildElevator(stuck);
            yield return null;
            Physics.SyncTransforms();
            PressButton[] buttons = root.GetComponentsInChildren<PressButton>();
            var expected = new List<string>();
            for (int floor = 1; floor <= ApartmentElevatorSpec.FloorCount; floor++) expected.Add($"{floor} 樓按鈕");
            expected.Add("開門鈕");
            expected.Add("關門鈕");
            expected.Add("對講機");
            CollectionAssert.AreEquivalent(expected, buttons.Select(b => b.InteractableName), "操作盤上的按鈕：1–8 樓、開、關、對講機");
            foreach (PressButton button in buttons)
            {
                Assert.IsNotNull(button.GetComponent<Collider>(), $"{button.InteractableName} 要有碰撞體");
                Assert.IsTrue(LocationAudit.CanAimAt(root.Walkable, button), $"{button.InteractableName} 從可走範圍對不到準心");
            }
        }

        [UnityTest]
        public IEnumerator ElevatorStuck_HasNoPassengerSpots_AndItsMainLightIsOff()
        {
            LocationRoot normal = BuildElevator(stuck: false);
            yield return null;
            float normalIntensity = EnabledLightIntensity(normal);
            Light normalMain = FindLight(normal, ApartmentElevatorLocation.MainLightName);
            Light normalEmergency = FindLight(normal, ApartmentElevatorLocation.EmergencyLightName);
            Assert.IsTrue(normalMain.isActiveAndEnabled, "一般搭乘：主燈亮著");
            Assert.IsFalse(normalEmergency.isActiveAndEnabled, "一般搭乘：停電燈不亮");
            Object.DestroyImmediate(normal.gameObject);
            yield return null;

            LocationRoot stuck = BuildElevator(stuck: true);
            yield return null;
            Assert.AreEqual(0, stuck.PassengerSpots.Count, "受困電梯是 Private 地點，不能有乘客位置（R18）");
            Assert.IsFalse(stuck.Definition.hasPassengers);
            Assert.IsFalse(FindLight(stuck, ApartmentElevatorLocation.MainLightName).isActiveAndEnabled, "受困：主燈熄滅");
            Assert.IsTrue(FindLight(stuck, ApartmentElevatorLocation.EmergencyLightName).isActiveAndEnabled, "受困：停電燈亮著");
            float stuckIntensity = EnabledLightIntensity(stuck);
            Assert.Less(stuckIntensity, normalIntensity, $"受困時的即時光源總強度 {stuckIntensity:F2} 要低於一般搭乘的 {normalIntensity:F2}");
            Assert.Greater(stuckIntensity, 0f, "受困時不是全黑：停電燈亮著");
        }

        [UnityTest]
        public IEnumerator Elevator_GeometryIsTheSameInBothVariants()
        {
            LocationRoot normal = BuildElevator(stuck: false);
            yield return null;
            Physics.SyncTransforms();
            List<string> normalColliders = ColliderSignatures(normal);
            int normalInteractables = normal.GetComponentsInChildren<MonoBehaviour>().Count(b => b is Homebound.Interaction.IInteractable);
            Object.DestroyImmediate(normal.gameObject);
            yield return null;

            LocationRoot stuck = BuildElevator(stuck: true);
            yield return null;
            Physics.SyncTransforms();
            CollectionAssert.AreEqual(normalColliders, ColliderSignatures(stuck), "兩個變體的碰撞體（牆、按鈕、扶手）完全一樣");
            Assert.AreEqual(normalInteractables, stuck.GetComponentsInChildren<MonoBehaviour>().Count(b => b is Homebound.Interaction.IInteractable));
        }

        [UnityTest]
        public IEnumerator Elevator_StartToHeroineRide_IsWalkable_AndTheDistanceIsReported()
        {
            LocationRoot root = BuildElevator(stuck: false);
            yield return null;
            LocationSpawnPoint start = root.FindSpawn(LocationRoot.DefaultSpawnId);
            LocationSpawnPoint heroine = root.FindSpawn(ApartmentElevatorLocation.HeroineRideSpawnId);
            Assert.IsNotNull(start);
            Assert.IsNotNull(heroine);
            Vector3 end = Walk(root.Walkable, new[] { start.Position, heroine.Position });
            Assert.Less(Vector3.Distance(end, heroine.Position), 0.02f);
            float distance = Vector3.Distance(start.Position, heroine.Position);
            Debug.Log($"公寓電梯：start 到 heroine_ride 的距離 {distance:F2} m");
            Assert.GreaterOrEqual(distance, 1.25f, $"start 到 heroine_ride 的距離是 {distance:F2} m（車廂允許的最遠約 1.30 m）");
            Assert.Greater(Vector3.Dot(start.Facing * Vector3.forward, Vector3.forward), 0.99f, "start 面向車廂裡面（+Z）");
            Assert.Greater(Vector3.Dot(heroine.Facing * Vector3.forward, Vector3.back), 0.99f, "她面向門（−Z）");
        }

        [UnityTest]
        public IEnumerator Elevator_HasHandrailsOnBothSideWalls()
        {
            LocationRoot root = BuildElevator(stuck: false);
            yield return null;
            GrabHandle[] rails = root.GetComponentsInChildren<GrabHandle>();
            Assert.AreEqual(2, rails.Length, "左右側壁各一支扶手");
            Assert.IsTrue(rails.Any(r => r.transform.position.x < 0f) && rails.Any(r => r.transform.position.x > 0f));
            foreach (GrabHandle rail in rails) Assert.IsTrue(LocationAudit.CanAimAt(root.Walkable, rail), $"{rail.name} 對得到準心");
        }

        // ---- 他的住處 ----

        [UnityTest]
        public IEnumerator Room_PassesTheAudit_AndNoFurnitureIsInTheWalkableArea()
        {
            LocationRoot root = BuildRoom();
            yield return null;
            Assert.AreEqual("his_room", root.Id);
            CollectionAssert.IsEmpty(LocationAudit.Check(root));
            CollectionAssert.IsEmpty(LocationAudit.FindWalkableInsideSolids(root));
            Assert.AreEqual(0, root.PassengerSpots.Count);
        }

        [UnityTest]
        public IEnumerator Room_FurnitureHasSolidCollidersMatchingTheFootprints()
        {
            LocationRoot root = BuildRoom();
            yield return null;
            Physics.SyncTransforms();
            Collider[] colliders = root.GetComponentsInChildren<Collider>();
            foreach (HisRoomSpec.Footprint f in HisRoomSpec.Furniture)
            {
                Collider c = colliders.FirstOrDefault(x => x.name == f.Name);
                Assert.IsNotNull(c, $"{f.Name} 要有碰撞體（不然「家具不在可走範圍裡」的檢查就沒有意義）");
                Bounds b = c.bounds;
                Assert.AreEqual(f.XMin, b.min.x, 0.01f, f.Name);
                Assert.AreEqual(f.XMax, b.max.x, 0.01f, f.Name);
                Assert.AreEqual(f.ZMin, b.min.z, 0.01f, f.Name);
                Assert.AreEqual(f.ZMax, b.max.z, 0.01f, f.Name);
                Assert.Greater(b.max.y, 0.2f, $"{f.Name} 高過 0.2 m（共通檢查才會把它當成實心的東西）");
            }
        }

        [UnityTest]
        public IEnumerator Room_PathFromStartToHeroineVisitIsWalkable()
        {
            LocationRoot root = BuildRoom();
            yield return null;
            LocationSpawnPoint start = root.FindSpawn(LocationRoot.DefaultSpawnId);
            LocationSpawnPoint heroine = root.FindSpawn(HisRoomLocation.HeroineVisitSpawnId);
            Assert.IsNotNull(start);
            Assert.IsNotNull(heroine);
            Assert.GreaterOrEqual(Vector3.Distance(start.Position, heroine.Position), 1.5f);
            var path = new List<Vector3>(HisRoomSpec.PathToHeroine);
            Assert.AreEqual(start.Position, path[0]);
            Assert.AreEqual(heroine.Position, path[path.Count - 1]);
            Vector3 end = Walk(root.Walkable, path);
            Assert.Less(Vector3.Distance(end, heroine.Position), 0.02f);
            // 窗前也走得到（看夜景、拉窗簾的地方）
            Vector3 window = Walk(root.Walkable, HisRoomSpec.PathToWindow);
            Assert.Greater(window.z, 7.4f);
        }

        [UnityTest]
        public IEnumerator Room_SeatsAreUsable_TwoOnTheSofaAndTheDeskChair_NoneOnTheBed()
        {
            LocationRoot root = BuildRoom();
            yield return null;
            SeatSpot[] seats = root.GetComponentsInChildren<SeatSpot>();
            Assert.AreEqual(3, seats.Length, "沙發兩個座位＋書桌椅");
            Rect bed = Rect.MinMaxRect(HisRoomSpec.Bed.XMin, HisRoomSpec.Bed.ZMin, HisRoomSpec.Bed.XMax, HisRoomSpec.Bed.ZMax);
            Rect sofa = Rect.MinMaxRect(HisRoomSpec.Sofa.XMin, HisRoomSpec.Sofa.ZMin, HisRoomSpec.Sofa.XMax, HisRoomSpec.Sofa.ZMax);
            int onSofa = 0;
            foreach (SeatSpot seat in seats)
            {
                var flat = new Vector2(seat.SitPosition.x, seat.SitPosition.z);
                Assert.IsFalse(bed.Contains(flat), "床上沒有座位");
                Assert.IsTrue(root.Walkable.Contains(seat.StandPosition), $"座位 {seat.SitPosition} 站起來的位置 {seat.StandPosition} 要能走");
                Assert.IsTrue(LocationAudit.CanAimAt(root.Walkable, seat), $"座位 {seat.SitPosition} 對得到準心");
                Assert.That(seat.SurfaceHeight, Is.InRange(0.38f, 0.47f), "座面高度");
                if (sofa.Contains(flat))
                {
                    onSofa++;
                    Assert.Greater(Vector3.Dot(seat.FacingDirection, Vector3.right), 0.99f, "沙發面向電視（+X）");
                    // 她來你家時坐這裡（E13）：她的坐姿是照電車長椅的高度調的，座面比較低她會懸空（0.40 m 時 7.6 公分）
                    Assert.AreEqual(TrainCarSpec.SeatSurfaceHeight, seat.SurfaceHeight, 1e-3f, "沙發的座面和電車長椅一樣高");
                }
            }
            Assert.AreEqual(2, onSofa, "沙發上兩個座位");
        }

        [UnityTest]
        public IEnumerator Room_EverythingIsInsideTheRoom()
        {
            LocationRoot root = BuildRoom();
            yield return null;
            Physics.SyncTransforms();
            Bounds interior = HisRoomSpec.InteriorBounds;
            Bounds envelope = interior;
            envelope.Expand(new Vector3(2f * HisRoomSpec.OuterWallThickness, 0.25f, 2f * HisRoomSpec.OuterWallThickness) + Vector3.one * 0.02f);
            interior.Expand(0.02f);

            foreach (Collider c in root.GetComponentsInChildren<Collider>())
                Assert.IsTrue(Inside(envelope, c.bounds), $"{c.name} 的碰撞體 {c.bounds} 超出住戶（含牆）");
            foreach (HisRoomSpec.Footprint f in HisRoomSpec.Furniture)
                Assert.IsTrue(Inside(interior, new Bounds(f.Center, f.Size)), $"{f.Name} 在房間裡");
            foreach (MonoBehaviour b in root.GetComponentsInChildren<MonoBehaviour>())
                if (b is Homebound.Interaction.IInteractable)
                    Assert.IsTrue(interior.Contains(b.transform.position), $"{b.name} 在房間裡");
            foreach (Light light in root.GetComponentsInChildren<Light>())
                Assert.IsTrue(interior.Contains(light.transform.position), $"燈 {light.name} 在房間裡");
            foreach (LocationSpawnPoint spawn in root.Spawns)
                Assert.IsTrue(interior.Contains(spawn.Position + Vector3.up * 0.01f), $"出生點 {spawn.Id} 在房間裡");
            Transform inside = root.transform.Find(HisRoomLocation.InteriorGroupName);
            Assert.IsNotNull(inside, "室內的東西放在同一個群組（窗外的陽台和夜景另外一組）");
            foreach (Renderer r in inside.GetComponentsInChildren<Renderer>())
                Assert.IsTrue(Inside(envelope, r.bounds), $"{r.name} 的範圍 {r.bounds} 超出住戶（含牆）");
        }

        [UnityTest]
        public IEnumerator Room_LightSwitchTogglesTheRoomLight()
        {
            LocationRoot root = BuildRoom();
            yield return null;
            RoomLightSwitch lightSwitch = root.GetComponentInChildren<RoomLightSwitch>();
            Assert.IsNotNull(lightSwitch, "有電燈開關");
            PressButton button = lightSwitch.GetComponent<PressButton>();
            Assert.AreEqual("電燈開關", button.InteractableName);
            Light roomLight = FindLight(root, HisRoomLocation.RoomLightName);
            Assert.IsTrue(roomLight.enabled && lightSwitch.IsOn, "一開始燈是開的");
            button.OnPressed();
            Assert.IsFalse(roomLight.enabled, "按一下關燈");
            Assert.IsFalse(lightSwitch.IsOn);
            button.OnPressed();
            Assert.IsTrue(roomLight.enabled, "再按一下開燈");
            Assert.IsTrue(lightSwitch.IsOn);
        }

        // ---- 小工具 ----

        static float EnabledLightIntensity(LocationRoot root)
        {
            return root.GetComponentsInChildren<Light>(true).Where(l => l.isActiveAndEnabled).Sum(l => l.intensity);
        }

        static Light FindLight(LocationRoot root, string name)
        {
            Light light = root.GetComponentsInChildren<Light>(true).FirstOrDefault(l => l.name == name);
            Assert.IsNotNull(light, "找不到燈 " + name);
            return light;
        }

        static List<string> ColliderSignatures(LocationRoot root)
        {
            return root.GetComponentsInChildren<Collider>(true)
                .Select(c => $"{c.name} {c.bounds.center:F3} {c.bounds.size:F3}")
                .OrderBy(s => s, System.StringComparer.Ordinal)
                .ToList();
        }

        static bool Inside(Bounds outer, Bounds inner)
        {
            return outer.Contains(inner.min) && outer.Contains(inner.max);
        }

        /// <summary>沿著路線一小步一小步走（每步 5 公分，經過可走範圍的 Clamp，和玩家移動一樣），每個轉角都要走到。</summary>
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
