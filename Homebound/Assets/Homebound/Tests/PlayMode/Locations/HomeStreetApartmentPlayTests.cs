using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Homebound.Interaction;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Player;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 住處的公寓大樓（街道 home_street 的 E7 那塊地，<see cref="HomeStreetApartment"/>）建出來之後：
    /// 樓層數和電梯一樣、比住宅高很多；從 start 照它的朝向看出去（桌面眼睛 1.5 公尺、坐著玩 VR 1.2 公尺），
    /// 看得到大樓上半部亮著燈的窗（不只一種街道的種子）；「回家」的出入口剛好在自動門上、走得到、對得到準心。
    /// 2026-12-06 使用者戴頭盔試玩：出車站後不知道往哪走、畫面裡沒有大樓——這些測試就是在檢查這兩件事。
    /// </summary>
    public class HomeStreetApartmentPlayTests
    {
        const string DefinitionPath = "Assets/Homebound/Content/Locations/HomeStreet/HomeStreet.asset";
        /// <summary>看得見檢查用的圖層（專案沒有用到的圖層）：只放「看得到的網格」做的碰撞體，射線只打這一層。</summary>
        const int SightLayer = 31;
        /// <summary>坐著玩 VR 的眼睛高度（使用者指定的檢查高度）。</summary>
        const float SeatedVrEyeHeight = 1.2f;
        /// <summary>桌面攝影機的垂直視角（GameRoot 建的攝影機用預設的 60 度）和最窄的寬高比。</summary>
        const float DesktopVerticalFov = 60f;
        const float DesktopAspect = 16f / 9f;

        LocationDefinition _definition;
        LocationRoot _root;

        [UnitySetUp]
        public IEnumerator BuildStreet()
        {
            _definition = LocationTestUtil.LoadAsset<LocationDefinition>(DefinitionPath);
            Assert.IsNotNull(_definition, "找不到地點定義檔");
            LocationTestUtil.ClearScene();
            _root = LocationTestUtil.BuildStandalone<HomeStreetLocation>(definition: _definition);
            yield return null;
            yield return new WaitForFixedUpdate();
        }

        [TearDown]
        public void TearDown()
        {
            LocationTestUtil.DestroyAllLocations();
        }

        [UnityTest]
        public IEnumerator Tower_HasAsManyFloorsAsTheElevator_AndRisesFarAboveTheHouses()
        {
            yield return null;
            var street = _root.GetComponent<HomeStreetLocation>();
            IReadOnlyList<HomeStreetWindow> windows = street.ApartmentWindows;
            CollectionAssert.AreEquivalent(Enumerable.Range(1, ApartmentElevatorSpec.FloorCount), windows.Select(w => w.Floor).Distinct(),
                "每一層（1 樓到最上層）都有窗：樓層數＝電梯的樓層按鈕數");
            for (int floor = 1; floor <= ApartmentElevatorSpec.FloorCount; floor++)
            {
                float y = HomeStreetSpec.ApartmentFloorY(floor);
                foreach (HomeStreetWindow w in windows.Where(w => w.Floor == floor))
                    Assert.That(w.Center.y, Is.InRange(y, y + HomeStreetSpec.ApartmentStoryHeight), $"{w} 在自己那一層的高度");
            }

            // 實際建出來的高度：大樓的碰撞體到屋頂以上；住宅（House_）都比它矮很多
            Physics.SyncTransforms();
            Collider[] colliders = _root.GetComponentsInChildren<Collider>();
            float tower = colliders.Where(c => c.name.StartsWith("Apartment")).Max(c => c.bounds.max.y);
            Assert.GreaterOrEqual(tower, HomeStreetSpec.ApartmentRoofY, "大樓蓋到屋頂");
            float houses = colliders.Where(c => c.name.StartsWith("House_")).Max(c => c.bounds.max.y);
            Assert.Greater(tower, 3f * houses, $"大樓（{tower:F1} 公尺）比住宅的屋簷（{houses:F1} 公尺）高三倍以上");

            // 樓梯間的窗每一層都亮著（不看種子）：從車站那一端看過來是一條直的亮光
            var stairs = windows.Where(w => w.Outward == Vector3.back && w.Center.x < HomeStreetSpec.ApartmentCoreBackX).ToList();
            Assert.AreEqual(ApartmentElevatorSpec.FloorCount, stairs.Count, "南面樓梯間每層一扇窗");
            Assert.IsTrue(stairs.All(w => w.Lit), "樓梯間的燈都亮著");
            Assert.That(windows.Count(w => w.Lit), Is.InRange(windows.Count / 3, windows.Count - 4), "住戶的窗有的亮、有的暗");
        }

        /// <summary>
        /// 從 start 照它的朝向（StartYaw）看出去，桌面 1.5 公尺、坐著玩 VR 1.2 公尺的眼睛，都看得到大樓上半部（5 樓以上）亮著燈的窗：
        /// 窗在桌面攝影機的畫面裡（VR 的視野更寬）、窗面朝著眼睛、從眼睛到窗的射線沒有被擋住。
        /// 擋不擋得住看的是「畫出來的網格」（合併網格做成碰撞體；住宅的屋頂、樹、電線桿、電線都算，透明的玻璃不算），
        /// 不是地點原本的碰撞體（住宅的碰撞體只到屋簷）。路邊住宅的屋頂由種子決定，所以多換幾個種子。
        /// </summary>
        [UnityTest]
        public IEnumerator LitUpperWindows_CanBeSeenFromStart_AtDesktopAndSeatedVrEyeHeights()
        {
            yield return null;
            var report = new List<string>();
            foreach (int seed in new[] { 0, 7, 20240401 })
            {
                if (seed != 0)
                {
                    Object.DestroyImmediate(_root.gameObject);
                    _root = LocationTestUtil.BuildStandalone<HomeStreetLocation>(b => b.Configure(seed), _definition);
                    yield return null;
                }
                AddSightColliders(_root);
                yield return new WaitForFixedUpdate();
                Physics.SyncTransforms();
                var street = _root.GetComponent<HomeStreetLocation>();
                LocationSpawnPoint start = _root.FindSpawn(LocationRoot.DefaultSpawnId);
                Assert.AreEqual(HomeStreetSpec.StartYaw, start.Facing.eulerAngles.y, 0.5f, "start 的朝向");
                float half = HomeStreetSpec.ApartmentRoofY / 2f;
                List<HomeStreetWindow> upperLit = street.ApartmentWindows.Where(w => w.Lit && w.Center.y >= half).ToList();
                foreach (float eyeHeight in new[] { LocationAudit.EyeHeight, SeatedVrEyeHeight })
                {
                    Vector3 eye = start.Position + Vector3.up * eyeHeight;
                    List<HomeStreetWindow> seen = upperLit.Where(w => InDesktopView(eye, start.Facing, w.Center) && Visible(eye, w)).ToList();
                    int stairs = seen.Count(w => w.Outward == Vector3.back && w.Center.x < HomeStreetSpec.ApartmentCoreBackX);
                    report.Add($"種子 {(seed == 0 ? "預設" : seed.ToString())}、眼睛 {eyeHeight} 公尺：看得到 {seen.Count} 扇上半部的亮窗（樓梯間 {stairs} 扇）");
                    Assert.GreaterOrEqual(seen.Count, 4, $"從 start（眼睛 {eyeHeight} 公尺、種子 {seed}）看得到的上半部亮窗太少：{string.Join("、", seen)}");
                    Assert.GreaterOrEqual(stairs, 2, $"從 start（眼睛 {eyeHeight} 公尺、種子 {seed}）要看得到一直亮著的樓梯間窗");
                }
            }
            Debug.Log("從 start 看大樓：\n" + string.Join("\n", report));
        }

        [UnityTest]
        public IEnumerator HomeExit_IsOnTheAutomaticDoor_ReachableFromStart_AndCanBeAimedAt()
        {
            yield return null;
            LocationSpawnPoint spawn = _root.FindSpawn(HomeStreetSpec.ApartmentEntranceSpawnId);
            Assert.IsNotNull(spawn, "保留 apartment_entrance 出生點");
            // 和通勤流程一樣放「回家」（CommuteLoop.AddExit：出生點背後 1.0 公尺、高 1.2 公尺、1.4 × 2.4 × 0.4 公尺）
            Vector3 forward = spawn.Facing * Vector3.forward;
            LocationExit exit = LocationExit.Create(_root.transform, "【自動測試】回家", spawn.Position - forward * 1.0f + Vector3.up * 1.2f, new Vector3(1.4f, 2.4f, 0.4f));
            exit.transform.rotation = spawn.Facing;
            yield return new WaitForFixedUpdate();
            Physics.SyncTransforms();

            Bounds box = exit.GetComponent<Collider>().bounds;
            float half = HomeStreetSpec.ApartmentDoorWidth / 2f;
            Assert.AreEqual(HomeStreetSpec.ApartmentFrontX, box.center.x, 0.05f, "出入口在玻璃面上");
            Assert.GreaterOrEqual(box.min.z, HomeStreetSpec.ApartmentDoorCenterZ - half - 1e-3f, "出入口在自動門的開口裡");
            Assert.LessOrEqual(box.max.z, HomeStreetSpec.ApartmentDoorCenterZ + half + 1e-3f);
            Assert.LessOrEqual(box.max.y, HomeStreetSpec.ApartmentGlassTop + 1e-3f);

            // 從 start 走得到門前（沿著路走，再轉進步道）
            IWalkableArea walkable = _root.Walkable;
            Vector3 p = HomeStreetSpec.StartSpot;
            foreach (Vector3 target in new[] { new Vector3(0f, 0f, 20f), new Vector3(1.5f, 0f, HomeStreetSpec.ApartmentDoorCenterZ), spawn.Position,
                         new Vector3(HomeStreetSpec.ApartmentFrontX - HomeStreetSpec.WallMargin, 0f, HomeStreetSpec.ApartmentDoorCenterZ) })
            {
                for (int guard = 0; guard < 20000 && (p - target).sqrMagnitude > 1e-6f; guard++)
                {
                    Vector3 moved = walkable.Clamp(p, Vector3.MoveTowards(p, target, 0.05f));
                    if ((moved - p).sqrMagnitude < 1e-10f) break;
                    p = moved;
                }
                Assert.Less(Vector3.Distance(p, target), 0.01f, $"走不到 {target}，停在 {p}");
            }

            // 對得到準心：共通檢查的方法，以及站在出生點轉身看著門（桌面準心，最遠 2 公尺）
            Assert.IsTrue(LocationAudit.CanAimAt(walkable, exit), "從走得到的位置對得到「回家」");
            Vector3 eye = spawn.Position + Vector3.up * LocationAudit.EyeHeight;
            Vector3 doorCenter = new Vector3(HomeStreetSpec.ApartmentFrontX, 1.2f, HomeStreetSpec.ApartmentDoorCenterZ);
            IInteractable aimed = DesktopAim.FindTarget(new Ray(eye, (doorCenter - eye).normalized));
            Assert.AreSame(exit, aimed, $"站在門前看著自動門，準心對到的是 {aimed?.InteractableName}");
            eye = spawn.Position + Vector3.up * SeatedVrEyeHeight;
            aimed = DesktopAim.FindTarget(new Ray(eye, (doorCenter - eye).normalized));
            Assert.AreSame(exit, aimed, "坐著（眼睛 1.2 公尺）也對得到");
        }

        // ---- 小工具 ----

        /// <summary>把合併網格（不透明的）做成碰撞體，放在 <see cref="SightLayer"/>：射線只打這一層，就是「畫出來的東西」擋不擋得住。</summary>
        static void AddSightColliders(LocationRoot root)
        {
            Transform statics = root.transform.Find("HomeStreet/Static");
            Assert.IsNotNull(statics);
            foreach (MeshFilter filter in statics.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.GetComponent<MeshRenderer>().sharedMaterial.renderQueue >= 3000) continue; // 玻璃、半透明的屋頂看得穿
                // 貼著地面的平面（路面、遠處的碎石地）：比眼睛低很多，擋不住往上看大樓的視線；
                // 遠處的地面三角形超過 500 公尺，做成碰撞體物理引擎會警告（2026-12-07 主專案重跑時發現）
                if (filter.GetComponent<MeshRenderer>().bounds.max.y < 0.3f) continue;
                var go = new GameObject("【自動測試】Sight " + filter.name) { layer = SightLayer };
                go.transform.SetParent(filter.transform, false);
                go.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
            }
        }

        /// <summary>這一點在桌面攝影機（朝 facing、不抬頭）的畫面裡，四周留 5% 的邊。</summary>
        static bool InDesktopView(Vector3 eye, Quaternion facing, Vector3 point)
        {
            Vector3 local = Quaternion.Inverse(facing) * (point - eye);
            if (local.z <= 0.1f) return false;
            float tanV = Mathf.Tan(DesktopVerticalFov * 0.5f * Mathf.Deg2Rad) * 0.95f;
            float tanH = Mathf.Tan(DesktopVerticalFov * 0.5f * Mathf.Deg2Rad) * DesktopAspect * 0.95f;
            return Mathf.Abs(local.y / local.z) <= tanV && Mathf.Abs(local.x / local.z) <= tanH;
        }

        /// <summary>
        /// 從眼睛看得到這扇窗：窗面朝著眼睛（視線和窗面至少夾 15 度：幾乎貼著牆看過去的窗只剩一條線，不算），而且窗的中心和
        /// 四個角附近（往內 30%）五個點裡至少三個點，眼睛到那一點之間沒有東西擋住（陽台的直格扶手擋住一點點不算）。
        /// </summary>
        static bool Visible(Vector3 eye, HomeStreetWindow w)
        {
            if (Vector3.Dot(w.Outward, (eye - w.Center).normalized) < Mathf.Sin(15f * Mathf.Deg2Rad)) return false;
            Vector3 right = Vector3.Cross(Vector3.up, w.Outward).normalized * (w.Width * 0.3f);
            Vector3 up = Vector3.up * (w.Height * 0.3f);
            int clear = 0;
            foreach (Vector3 target in new[] { w.Center, w.Center + right + up, w.Center + right - up, w.Center - right + up, w.Center - right - up })
            {
                Vector3 d = target - eye;
                if (!Physics.Raycast(eye, d.normalized, d.magnitude - 0.03f, 1 << SightLayer, QueryTriggerInteraction.Ignore)) clear++;
            }
            return clear >= 3;
        }
    }
}
