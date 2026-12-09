using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Player;
using S = Homebound.Runtime.Locations.ParkSpec;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 公園（地點 park）實際建出來之後：通過地點的共通檢查、可走範圍沒有穿過實心的東西也沒有進水池；定義檔和 prefab 照合約；
    /// start、heroine_bench 走得到；約會那兩個座位（date_seat_heroine、date_seat_player）在同一張長椅上相鄰、面向水池、離 heroine_bench 都在 1.0 公尺內；
    /// 每個座位都對得到準心、站得起來、座面 0.46、膝蓋在前緣前面；「離開」的位置從 start 和約會的長椅都看得到；
    /// 販賣機的三個按鈕和 vending_slot；沒有跟兒童遊樂設施、酒有關的東西；來回建、刪不會留下材質、貼圖、網格。
    /// </summary>
    public class ParkPlayTests
    {
        const string Folder = "Assets/Homebound/Content/Locations/Park/";

        LocationRoot _root;
        LocationDefinition _definition;
        /// <summary>測試自己建的假人（坐著、站著的人和她）：TearDown 只刪這些。</summary>
        readonly List<GameObject> _people = new List<GameObject>();

        [UnitySetUp]
        public IEnumerator BuildPark()
        {
            _definition = LocationTestUtil.LoadAsset<LocationDefinition>(Folder + "Park.asset");
            Assert.IsNotNull(_definition, "找不到公園的定義檔 " + Folder + "Park.asset");
            LocationTestUtil.ClearScene(); // 前一個測試留下的 Boot 場景（玩家、女主角）不能干擾檢查
            _root = LocationTestUtil.BuildStandalone<ParkLocation>(definition: _definition);
            yield return null;
            // 等一次物理更新，讓剛產生的碰撞體可以被射線打到
            yield return new WaitForFixedUpdate();
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject person in _people)
                if (person != null) Object.DestroyImmediate(person);
            _people.Clear();
            LocationTestUtil.DestroyAllLocations();
        }

        static string Lines(IEnumerable<string> items) => string.Join("\n", items);

        SeatSpot[] Seats() => _root.GetComponentsInChildren<SeatSpot>();

        SeatSpot DateSeat(string name)
        {
            SeatSpot[] found = Seats().Where(s => s.name == name).ToArray();
            Assert.AreEqual(1, found.Length, $"名稱是 {name} 的 SeatSpot 要剛好一個");
            return found[0];
        }

        // ---- 1. 共通檢查、可走範圍 ----

        [UnityTest]
        public IEnumerator PassesTheLocationAudit_AndTheWalkableAreaStaysOutOfSolidsAndThePond()
        {
            yield return null;
            Assert.AreEqual(S.LocationId, _root.Id);
            Assert.AreSame(_root, LocationRoot.Current);
            List<string> problems = LocationAudit.Check(_root);
            Assert.IsEmpty(problems, Lines(problems));
            List<string> inside = LocationAudit.FindWalkableInsideSolids(_root, 0.25f, 40);
            Assert.IsEmpty(inside, Lines(inside));
            List<string> fine = LocationAudit.FindWalkableInsideSolids(_root, 0.1f, 40);
            Assert.IsEmpty(fine, Lines(fine));

            // 沒有進水池：可走範圍的每一點都不在水面的範圍裡（水面的網格、規格的輪廓都檢查）
            var area = (RectWalkableArea)_root.Walkable;
            Renderer water = _root.GetComponentsInChildren<Renderer>().Single(r => r.sharedMaterial != null && r.sharedMaterial.name == "PondWater");
            Bounds waterBounds = water.bounds;
            Assert.AreEqual(S.WaterLevel, waterBounds.center.y, 0.01f, "水面比園路低");
            int count = 0;
            foreach (Rect rect in area.Areas)
            {
                for (float x = rect.xMin; x <= rect.xMax + 1e-4f; x += 0.1f)
                {
                    for (float z = rect.yMin; z <= rect.yMax + 1e-4f; z += 0.1f)
                    {
                        var p = new Vector3(x, 0f, z);
                        if (!area.Contains(p)) continue;
                        count++;
                        Assert.IsFalse(S.InPond(p, 0.3f), $"可走範圍的 {p} 在水池裡（或離池邊不到 0.3 m）");
                        bool overWater = p.x > waterBounds.min.x && p.x < waterBounds.max.x && p.z > waterBounds.min.z && p.z < waterBounds.max.z;
                        if (overWater) Assert.IsFalse(S.InPond(p), $"可走範圍的 {p} 在水面上");
                    }
                }
            }
            Assert.Greater(count, 5000);

            // 看得到水面：水池範圍裡，從 1.5 公尺高往下到水面之間，除了水面本身，沒有任何網格蓋住
            // （合併網格沒有碰撞體，暫時加上 MeshCollider 來打線；樹葉、松樹的枝葉都在 1.5 公尺以上）
            Transform statics = _root.transform.Find(ParkLocation.ParkGroupName + "/" + ParkContext.StaticGroupName);
            var added = new List<MeshCollider>();
            foreach (MeshFilter filter in statics.GetComponentsInChildren<MeshFilter>())
            {
                string material = filter.GetComponent<MeshRenderer>().sharedMaterial.name;
                if (material == "PondWater") continue;
                MeshCollider collider = filter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = filter.sharedMesh;
                added.Add(collider);
            }
            Physics.SyncTransforms();
            try
            {
                int rays = 0;
                for (float x = -S.PondHalfWidth; x <= S.PondHalfWidth; x += 0.5f)
                {
                    for (float z = S.PondCenter.z - S.PondHalfDepth; z <= S.PondCenter.z + S.PondHalfDepth; z += 0.5f)
                    {
                        var p = new Vector3(x, 1.5f, z);
                        if (!S.InPond(p) || S.DistanceToPondEdge(p) < 0.3f) continue;
                        rays++;
                        bool covered = Physics.Raycast(p, Vector3.down, out RaycastHit hit, 1.5f - S.WaterLevel - 0.01f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                        Assert.IsFalse(covered, $"水面 ({x:F1}, {z:F1}) 的上方被 {(covered ? hit.collider.name : "")} 蓋住（y = {(covered ? hit.point.y : 0f):F2}）");
                    }
                }
                Assert.Greater(rays, 200);
            }
            finally
            {
                foreach (MeshCollider collider in added) Object.DestroyImmediate(collider);
            }
        }

        // ---- 2. 定義檔、prefab ----

        [UnityTest]
        public IEnumerator Definition_IsThePublicParkWithPassengers_AndThePrefabOnlyHasTheRoot()
        {
            yield return null;
            Assert.AreEqual("park", _definition.id);
            Assert.AreEqual("公園", _definition.displayName);
            Assert.AreEqual(LocationPrivacy.Public, _definition.privacy);
            Assert.IsTrue(_definition.hasPassengers, "公園有背景人物");
            CollectionAssert.IsEmpty(_definition.Validate());

            GameObject prefab = _definition.prefab;
            Assert.IsNotNull(prefab, "定義檔要指定 prefab");
            var prefabRoot = prefab.GetComponent<LocationRoot>();
            Assert.IsNotNull(prefabRoot, "prefab 的根物件要有 LocationRoot");
            Assert.AreSame(_definition, prefabRoot.Definition, "prefab 記得自己的定義檔");
            Assert.IsNotNull(prefab.GetComponent<ParkLocation>(), "prefab 的根物件要有公園的建造器");
            Assert.AreEqual(1, prefab.GetComponents<LocationBuilder>().Length, "只有一個建造器");
            Assert.AreEqual(0, prefab.transform.childCount, "prefab 只有根物件，幾何在進入 Play Mode 時才建");

            // 從 prefab 建出來（和遊戲裡換地點一樣）也是同一個公園
            LocationTestUtil.DestroyAllLocations();
            yield return null;
            LocationRoot fromPrefab = Homebound.Runtime.GameRoot.CreateLocation(_definition);
            yield return null;
            Assert.IsTrue(fromPrefab.IsBuilt);
            Assert.AreEqual("park", fromPrefab.Id);
            Assert.AreEqual(S.Seats.Length, fromPrefab.GetComponentsInChildren<SeatSpot>().Length);
            Assert.IsNotNull(fromPrefab.FindSpawn(S.HeroineBenchSpawnId));
        }

        // ---- 3. 出生點 ----

        [UnityTest]
        public IEnumerator StartAndHeroineBench_Exist_AreWalkable_AndStartCanWalkToTheHeroineBench()
        {
            yield return null;
            LocationSpawnPoint start = _root.FindSpawn(LocationRoot.DefaultSpawnId);
            LocationSpawnPoint heroine = _root.FindSpawn(S.HeroineBenchSpawnId);
            Assert.IsNotNull(start, "要有 start 出生點");
            Assert.IsNotNull(heroine, "要有 heroine_bench 出生點");
            Assert.AreEqual(2, _root.Spawns.Count, "只有 start 和 heroine_bench 兩個出生點");
            Assert.AreSame(heroine, LocationSwitcher.HeroineSpotFor(_root), "換地點時她站在 heroine_bench");
            Assert.IsTrue(_root.Walkable.Contains(start.Position), "start 在可走範圍內");
            Assert.IsTrue(_root.Walkable.Contains(heroine.Position), "heroine_bench 在可走範圍內");

            Assert.Greater(Vector3.Dot(start.Facing * Vector3.forward, Vector3.forward), 0.999f, "start 面向園內（+Z，背對入口）");
            Assert.AreEqual(1.0f, start.Position.z, 1e-3f, "start 在入口內側 1.0 m");
            // start 的正後方是入口：兩根門柱的中間
            Collider[] pillars = _root.GetComponentsInChildren<Collider>().Where(c => c.name == ParkFurniture.PillarName).ToArray();
            Assert.AreEqual(2, pillars.Length, "入口兩側各一根門柱");
            Vector3 behind = start.Position - start.Facing * Vector3.forward * S.ExitBehindStart;
            Assert.Less(pillars.Min(p => p.bounds.max.x), behind.x, "門柱一根在 start 正後方的左邊");
            Assert.Greater(pillars.Max(p => p.bounds.min.x), behind.x, "一根在右邊");
            Assert.That(behind.z, Is.InRange(pillars[0].bounds.min.z - 0.01f, pillars[0].bounds.max.z + 0.01f), "start 正後方 1.0 m 就是入口那一條線");

            // heroine_bench 面向約會的長椅（正對她自己那一格）
            SeatSpot her = DateSeat(S.HeroineDateSeatName), player = DateSeat(S.PlayerDateSeatName);
            Vector3 toSeat = Flat(her.SitPosition - heroine.Position);
            Assert.Greater(Vector3.Dot(heroine.Facing * Vector3.forward, toSeat.normalized), 0.99f, "heroine_bench 正對她的座位");
            Vector3 toBench = Flat((her.SitPosition + player.SitPosition) / 2f - heroine.Position);
            Assert.Greater(Vector3.Dot(heroine.Facing * Vector3.forward, toBench.normalized), 0.85f, "heroine_bench 面向約會的長椅");

            // 照規格的路線一步一步走，也用格子找路再走一次
            Vector3 end = Walk(_root.Walkable, S.PathToHeroineBench);
            Assert.Less(Vector3.Distance(end, heroine.Position), 0.02f);
            HashSet<(int, int)> reachable = Flood(p => _root.Walkable.Contains(p), start.Position);
            Assert.IsTrue(Reaches(p => _root.Walkable.Contains(p), reachable, heroine.Position), "從 start 走得到 heroine_bench");
            Debug.Log($"公園：start 到 heroine_bench 的直線距離 {Vector3.Distance(start.Position, heroine.Position):F2} m");
        }

        // ---- 4. 約會的座位 ----

        [UnityTest]
        public IEnumerator DateSeats_AreAdjacentOnOneBench_FacingThePond_WithinOneMeterOfTheHeroineBench()
        {
            yield return null;
            SeatSpot her = DateSeat(S.HeroineDateSeatName);
            SeatSpot player = DateSeat(S.PlayerDateSeatName);
            Assert.AreEqual("date_seat_heroine", her.name);
            Assert.AreEqual("date_seat_player", player.name);

            Assert.Greater(Vector3.Dot(her.FacingDirection, player.FacingDirection), 0.999f, "兩個座位朝向相同");
            float gap = Vector3.Distance(her.SeatCenter, player.SeatCenter);
            Assert.That(gap, Is.InRange(0.55f, 0.65f), $"兩格中心相距 {gap:F3} m");
            Assert.Less(Mathf.Abs(Vector3.Dot(player.SitPosition - her.SitPosition, her.FacingDirection)), 0.01f, "並排（不是一前一後）");

            LocationSpawnPoint heroineBench = _root.FindSpawn(S.HeroineBenchSpawnId);
            float toHer = Vector3.Distance(her.SitPosition, heroineBench.Position);
            float toPlayer = Vector3.Distance(player.SitPosition, heroineBench.Position);
            Debug.Log($"公園：heroine_bench 到 date_seat_heroine {toHer:F3} m、到 date_seat_player {toPlayer:F3} m");
            Assert.LessOrEqual(toHer, 1.0f, $"date_seat_heroine 離 heroine_bench {toHer:F3} m");
            Assert.LessOrEqual(toPlayer, 1.0f, $"date_seat_player 離 heroine_bench {toPlayer:F3} m");

            // 面向水池：從座位前緣往前（膝蓋的高度）打一條線，打到的是池邊的護欄，距離留得下 0.9 m 的可走地面
            foreach (SeatSpot seat in new[] { her, player })
            {
                Vector3 front = seat.SeatCenter + seat.FacingDirection * (seat.transform.lossyScale.z / 2f + 0.01f);
                front.y = 0.5f;
                Assert.IsTrue(Physics.Raycast(front, seat.FacingDirection, out RaycastHit hit, 5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                    $"{seat.name} 前面什麼都沒有");
                Assert.AreEqual(ParkPond.RailingName, hit.collider.name, $"{seat.name} 前面先打到 {hit.collider.name}，不是池邊的護欄");
                Assert.GreaterOrEqual(hit.distance, 0.9f + S.FurnitureClearance + S.WallMargin - 0.05f, $"{seat.name} 前緣到護欄 {hit.distance:F2} m");
                float walk = 0f;
                for (float d = 0f; d < hit.distance; d += 0.01f)
                    if (_root.Walkable.Contains(front + seat.FacingDirection * d)) walk += 0.01f;
                Assert.GreaterOrEqual(walk, 0.9f, $"{seat.name} 前面可以走的地面只有 {walk:F2} m");
                Assert.IsTrue(S.InPond(seat.SitPosition + seat.FacingDirection * (hit.distance + 1.5f)), "護欄過去就是水池");
            }

            // 坐下來看得到對岸的燈：從玩家坐著的眼睛到對岸兩盞公園燈的燈具，中間沒有實心的東西
            Vector3 eye = player.SitPosition + Vector3.up * FirstPersonController.SeatedEyeHeight;
            Light[] farLamps = _root.GetComponentsInChildren<Light>().Where(l => l.type == LightType.Spot && l.transform.position.z > S.PondCenter.z + S.PondHalfDepth).ToArray();
            Assert.GreaterOrEqual(farLamps.Length, 2, "對岸有公園燈");
            foreach (Light lamp in farLamps)
            {
                Vector3 head = lamp.transform.position + Vector3.up * 0.15f;
                bool blocked = Physics.Linecast(eye, head, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                Assert.IsTrue(!blocked || hit.collider.name == "公園燈", $"坐著看 {lamp.name} 被 {(blocked ? hit.collider.name : "")} 擋住");
                Assert.Less(Vector3.Angle(player.FacingDirection, Flat(head - eye)), 50f, $"{lamp.name} 在坐著的正前方");
            }
        }

        /// <summary>背景人物系統把人放進來時，約會那兩個位子一定留空（在 heroine_bench 的 1.2 公尺內），其他座位都可以坐。</summary>
        [UnityTest]
        public IEnumerator OnlyTheDateSeats_AreKeptFreeOfBackgroundPeople()
        {
            yield return null;
            Vector3 heroineBench = _root.FindSpawn(S.HeroineBenchSpawnId).Position;
            SeatSpot[] reserved = Seats().Where(s => Vector3.Distance(s.SitPosition, heroineBench) < PassengerCrowd.HeroineClearance).ToArray();
            CollectionAssert.AreEquivalent(new[] { S.HeroineDateSeatName, S.PlayerDateSeatName }, reserved.Select(s => s.name));
            Assert.That(_root.PassengerSpots.Count, Is.InRange(2, 4), "站著的人 2–4 個");
            Vector3 start = _root.FindSpawn(LocationRoot.DefaultSpawnId).Position;
            foreach (PassengerSpot spot in _root.PassengerSpots)
            {
                Assert.AreEqual(PassengerPose.Stand, spot.Pose);
                Assert.GreaterOrEqual(Vector3.Distance(spot.Position, heroineBench), PassengerCrowd.HeroineClearance);
                Assert.GreaterOrEqual(Vector3.Distance(spot.Position, start), PassengerCrowd.PlayerStartClearance);
            }
        }

        // ---- 5. 每個座位 ----

        [UnityTest]
        public IEnumerator EverySeat_CanBeAimedAt_StandsUp_AndHasTheContractHeightAndDepth()
        {
            yield return null;
            SeatSpot[] seats = Seats();
            Assert.That(seats.Length, Is.InRange(8, 12), "8–12 個座位");
            Assert.AreEqual(S.Seats.Length, seats.Length);
            HashSet<(int, int)> reachable = Flood(p => _root.Walkable.Contains(p), _root.FindSpawn(LocationRoot.DefaultSpawnId).Position);
            foreach (SeatSpot seat in seats)
            {
                string label = $"{seat.name} {seat.SitPosition:F2}";
                Assert.IsNotNull(seat.GetComponent<Collider>(), label + " 要有碰撞體");
                Assert.IsTrue(_root.Walkable.Contains(seat.StandPosition), label + $" 站起來的位置 {seat.StandPosition:F2} 不在可走範圍內");
                Assert.IsTrue(Reaches(p => _root.Walkable.Contains(p), reachable, seat.StandPosition), label + " 站起來之後走不回 start");
                Assert.IsTrue(LocationAudit.CanAimAt(_root.Walkable, seat), label + " 從可走範圍對不到準心");
                Assert.IsTrue(AimableFrom(seat, reachable, p => true), label + " 從 start 走得到的位置都對不到準心");
                Assert.IsTrue(seat.CanSit(out string reason), label + " 不能坐：" + reason);

                // 合約的尺寸：座面高 = 電車長椅、座墊深 0.40–0.46、膝蓋在前緣前面至少 3 公分
                Assert.AreEqual(TrainCarSpec.SeatSurfaceHeight, seat.SurfaceHeight, 1e-4f, label + " 的座面高");
                float depth = seat.transform.lossyScale.z;
                Assert.That(depth, Is.InRange(0.40f, 0.46f), label + " 的座墊深");
                float knees = Vector3.Dot(seat.HipsPoint - seat.SeatCenter, seat.FacingDirection) + 0.362f;
                Assert.GreaterOrEqual(knees, depth / 2f + 0.03f - 1e-4f, label + $"：膝蓋只在前緣前面 {knees - depth / 2f:F3} m");
                // 座墊前緣的下面沒有比前緣更突出的東西：從前緣前面 2 公分往下打線，打不到長椅
                Vector3 edge = seat.SeatCenter + seat.FacingDirection * (depth / 2f + 0.02f);
                foreach (float sideways in new[] { -0.2f, 0f, 0.2f })
                {
                    Vector3 from = edge + seat.RightDirection * sideways;
                    from.y = seat.SurfaceHeight - 0.005f;
                    bool hit = Physics.Raycast(from, Vector3.down, out RaycastHit below, seat.SurfaceHeight, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    Assert.IsFalse(hit, $"{label}：座墊前緣的下面有東西 {(hit ? below.collider.name : "")}");
                }
            }
            // 座位和規格一一對應
            foreach (S.Seat spec in S.Seats)
            {
                SeatSpot seat = seats.Single(s => Vector3.Distance(s.SitPosition, spec.SitPosition) < 0.01f);
                Assert.AreEqual(spec.Name, seat.name);
                Assert.Greater(Vector3.Dot(seat.FacingDirection, spec.Facing), 0.999f, spec.Name + " 的面向");
                Assert.Less(Vector3.Distance(seat.StandPosition, spec.StandPosition), 0.005f, spec.Name + " 站起來的位置和規格一樣");
                Assert.Less(Vector3.Distance(seat.HipsPoint, spec.CushionCenter - spec.Facing * S.HipsBackOffset), 0.005f, spec.Name + " 的臀部位置");
            }
        }

        // ---- 6. 「離開」 ----

        /// <summary>
        /// 流程會在 start 正後方 1.0 公尺、高 1.2 公尺放「離開」的按壓目標（1.4 × 2.4 × 0.4）。這裡照同樣的數字放一個：
        /// 從 start 準心對得到（2 公尺內）；從 date_seat_player 站起來的位置看過去沒有東西擋住（約會的長椅離入口約 17 公尺，
        /// 桌面準心的距離只有 2 公尺，所以這裡檢查的是「視線沒有被擋住」，走近就按得到；同 CafePlayTests 的做法）。
        /// </summary>
        [UnityTest]
        public IEnumerator Exit_BehindStart_CanBeAimedAtFromStart_AndIsInPlainSightFromTheDateBench()
        {
            yield return null;
            LocationSpawnPoint start = _root.FindSpawn(LocationRoot.DefaultSpawnId);
            Vector3 forward = start.Facing * Vector3.forward;
            Vector3 center = start.Position - forward * 1.0f + Vector3.up * 1.2f;
            Assert.Less(Vector3.Distance(center, S.ExitCenter), 1e-3f);
            LocationExit exit = LocationExit.Create(_root.transform, "離開", center, new Vector3(1.4f, 2.4f, 0.4f));
            exit.transform.rotation = start.Facing;
            Physics.SyncTransforms();
            Collider box = exit.GetComponent<Collider>();

            // 從 start
            Assert.IsTrue(LocationAudit.CanAimAt(_root.Walkable, exit), "從走得到的地方對得到「離開」");
            Vector3 eye = start.Position + Vector3.up * LocationAudit.EyeHeight;
            IInteractable aimed = DesktopAim.FindTarget(new Ray(eye, (box.bounds.center - eye).normalized));
            Assert.AreSame(exit, aimed, $"站在 start 看「離開」，準心被別的東西擋住：{aimed?.InteractableName}");

            // 從 date_seat_player 站起來的位置：往「離開」的中心、左右兩側各打一條線，第一個打到的都是它
            SeatSpot player = DateSeat(S.PlayerDateSeatName);
            Vector3 dateEye = player.StandPosition + Vector3.up * LocationAudit.EyeHeight;
            foreach (float offset in new[] { 0f, -0.45f, 0.45f })
            {
                Vector3 target = box.bounds.center + Vector3.right * offset;
                Vector3 direction = (target - dateEye).normalized;
                Assert.IsTrue(Physics.Raycast(dateEye, direction, out RaycastHit hit, 40f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                    "從約會的長椅往入口看，什麼都沒打到");
                Assert.AreSame(box, hit.collider, $"從約會的長椅站起來的位置看「離開」（偏 {offset} m），被 {hit.collider.name} 擋住");
                if (offset == 0f) Debug.Log($"公園：date_seat_player 站起來的位置到「離開」 {hit.distance:F2} m（準心 2 m，要走近才按得到）");
            }
            // 走到入口前就按得到：主園路、廣場上一路都看得到它
            foreach (float z in new[] { 1.6f, 4.0f, 10.0f })
            {
                var near = new Vector3(start.Position.x, 0f, z);
                Assert.IsTrue(_root.Walkable.Contains(near));
                Vector3 nearEye = near + Vector3.up * LocationAudit.EyeHeight;
                Assert.IsTrue(Physics.Raycast(nearEye, (box.bounds.center - nearEye).normalized, out RaycastHit hit, 40f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
                Assert.AreSame(box, hit.collider, $"從主園路 z = {z} 看「離開」被 {hit.collider.name} 擋住");
                if (Vector3.Distance(nearEye, box.bounds.center) < DesktopAim.Reach - 0.05f)
                    Assert.AreSame(exit, DesktopAim.FindTarget(new Ray(nearEye, (box.bounds.center - nearEye).normalized)));
            }

            // 可走範圍不會讓鏡頭進到「離開」裡面；它也沒有蓋到任何座位、站著的人的位置、按鈕
            List<string> inside = LocationAudit.FindWalkableInsideSolids(_root, 0.05f, 10);
            Assert.IsEmpty(inside, Lines(inside));
            Bounds grown = box.bounds;
            grown.Expand(0.1f);
            foreach (SeatSpot seat in Seats())
                Assert.IsFalse(grown.Intersects(seat.GetComponent<Collider>().bounds), $"座位 {seat.SitPosition} 伸進「離開」的範圍");
            foreach (PassengerSpot spot in _root.PassengerSpots)
                Assert.IsFalse(grown.Contains(spot.Position + Vector3.up), "站著的人的位置在「離開」的範圍裡");
            foreach (Collider c in _root.GetComponentsInChildren<Collider>())
                if (c != box) Assert.IsFalse(grown.Intersects(c.bounds), $"{c.name} 伸進「離開」的範圍");
            Object.Destroy(exit.gameObject);
        }

        // ---- 7. 自動販賣機 ----

        [UnityTest]
        public IEnumerator VendingButtons_ArePressButtons_WithTheAgreedNames_AndCanBeAimedAt_AndTheSlotIsAtTheOutlet()
        {
            yield return null;
            HashSet<(int, int)> reachable = Flood(p => _root.Walkable.Contains(p), _root.FindSpawn(LocationRoot.DefaultSpawnId).Position);
            PressButton[] all = _root.GetComponentsInChildren<PressButton>();
            Assert.AreEqual(3, all.Length, "公園裡的按鈕只有販賣機的三個");
            for (int k = 0; k < S.VendingButtonNames.Length; k++)
            {
                PressButton button = all.SingleOrDefault(b => b.name == S.VendingButtonNames[k]);
                Assert.IsNotNull(button, $"找不到 {S.VendingButtonNames[k]}");
                Assert.AreEqual(S.VendingButtonLabels[k], button.InteractableName, $"{button.name} 的顯示名稱");
                Assert.IsNotNull(button.GetComponent<Collider>(), $"{button.name} 要有碰撞體");
                Assert.IsTrue(LocationAudit.CanAimAt(_root.Walkable, button), $"{button.name} 從可走範圍對不到準心");
                Assert.IsTrue(AimableFrom(button, reachable, p => true), $"{button.name} 從 start 走得到的位置都對不到準心");
                int before = button.PressCount;
                button.OnPressed();
                Assert.AreEqual(before + 1, button.PressCount);
            }
            // 由左到右（從正面看）是咖啡、綠茶、可可，高度一樣
            Vector3 right = Vector3.Cross(Vector3.up, -S.VendingFacing);
            float[] along = S.VendingButtonNames.Select(n => Vector3.Dot(all.Single(b => b.name == n).transform.position, right)).ToArray();
            Assert.Less(along[0], along[1]);
            Assert.Less(along[1], along[2]);

            Transform[] slots = _root.GetComponentsInChildren<Transform>().Where(t => t.name == S.VendingSlotName).ToArray();
            Assert.AreEqual(1, slots.Length, "取物口的 vending_slot 只有一個");
            Transform slot = slots[0];
            Assert.AreEqual(0, slot.GetComponents<Component>().Length - 1, "vending_slot 是空的 Transform");
            Assert.Greater(Vector3.Dot(slot.forward, S.VendingFacing), 0.999f, "vending_slot 朝外");
            Collider machine = _root.GetComponentsInChildren<Collider>().Single(c => c.name == ParkVending.MachineName);
            Assert.That(slot.position.y, Is.InRange(0.15f, 0.45f), "取物口在下面");
            Vector3 local = Quaternion.Inverse(Quaternion.LookRotation(S.VendingFacing)) * (slot.position - S.VendingCenter);
            Assert.That(local.z, Is.InRange(S.VendingDepth / 2f - 0.1f, S.VendingDepth / 2f), "vending_slot 在取物口的開口（機器的正面）");
            Assert.IsTrue(machine.bounds.Contains(slot.position + slot.forward * -0.01f), "vending_slot 在機器的正面裡面一點");
        }

        // ---- 8. 內容規則：名稱 ----

        static readonly string[] AlcoholWords =
        {
            "酒", "啤", "wine", "beer", "sake", "whisk", "alcohol", "liquor", "cocktail", "vodka", "brandy", "champagne", "bottle", "瓶", "高腳",
        };
        static readonly string[] PlaygroundWords =
        {
            "溜滑梯", "滑梯", "滑り台", "鞦韆", "ブランコ", "沙坑", "砂場", "蹺蹺板", "翹翹板", "シーソー", "攀爬", "攀登", "ジャングル", "搖椅", "搖搖馬",
            "遊具", "遊樂", "兒童", "子ども", "子供", "幼兒", "playground", "swing", "slide", "sandbox", "sandpit", "seesaw", "teeter", "jungle", "climb",
            "springrider", "spring rider", "rocking", "kid", "child",
        };
        static readonly Regex BarWord = new Regex(@"(^|[^a-z])(bar|pub|izakaya)([^a-z]|$)", RegexOptions.IgnoreCase);

        [UnityTest]
        public IEnumerator Nothing_IsNamedAfterPlaygroundsOrAlcohol_AndThereAreNoCamerasOrText()
        {
            yield return null;
            var names = new List<string>();
            foreach (Transform t in _root.GetComponentsInChildren<Transform>(true)) names.Add(t.name);
            foreach (Renderer r in _root.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material material in r.sharedMaterials)
                {
                    if (material == null) continue;
                    names.Add(material.name);
                    foreach (string property in material.GetTexturePropertyNames())
                    {
                        Texture texture = material.GetTexture(property);
                        if (texture != null) names.Add(texture.name);
                    }
                }
            }
            foreach (MeshFilter f in _root.GetComponentsInChildren<MeshFilter>(true))
                if (f.sharedMesh != null) names.Add(f.sharedMesh.name);
            Assert.Greater(names.Count, 100);
            foreach (string name in names)
            {
                string lower = name.ToLowerInvariant();
                foreach (string word in AlcoholWords)
                    Assert.IsFalse(lower.Contains(word), $"「{name}」的名字跟酒有關（{word}）：公園的販賣機只賣咖啡、茶、可可");
                foreach (string word in PlaygroundWords)
                    Assert.IsFalse(lower.Contains(word), $"「{name}」的名字跟兒童遊樂設施有關（{word}）");
                Assert.IsFalse(BarWord.IsMatch(name), $"「{name}」的名字像酒吧");
            }
            // 沒有監視器、鏡子（鏡頭），也沒有任何文字元件
            Assert.IsEmpty(_root.GetComponentsInChildren<Camera>(true), "地點裡不能有鏡頭（監視器、鏡子）");
            foreach (Component c in _root.GetComponentsInChildren<Component>(true))
            {
                if (c == null) continue;
                string type = c.GetType().Name;
                Assert.IsFalse(type.Contains("Text") || type.Contains("TMP"), $"{c.name} 上有文字元件 {type}：公園裡不能有任何文字");
            }
        }

        // ---- 9. 釋放 ----

        /// <summary>
        /// 公園來回建、刪兩次（像換地點那樣），材質、貼圖、網格的數量不會增加：建的時候產生的東西，地點刪掉時都一起刪掉。
        /// 第一次建（SetUp）已經把只建一次的共用東西建好了。
        /// </summary>
        [UnityTest]
        public IEnumerator RebuildingTheParkTwice_LeavesNoMaterialsTexturesOrMeshesBehind()
        {
            var park = _root.GetComponent<ParkLocation>();
            List<Object> generated = park.GeneratedAssets.ToList();
            Assert.Greater(generated.Count, 50, "公園產生的材質、貼圖、網格要登記起來");
            var mine = new List<Object>();
            foreach (Renderer r in _root.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material material in r.sharedMaterials)
                    if (material != null && !CarMeshes.IsShared(material)) mine.Add(material);
                var filter = r.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null && !CarMeshes.IsShared(filter.sharedMesh)) mine.Add(filter.sharedMesh);
            }
            foreach (Object o in mine) Assert.IsTrue(generated.Contains(o), $"{o.name} 不是公園登記的東西（刪地點時不會一起刪）");
            List<string> names = generated.Select(o => o.name).ToList();
            Assert.Greater(mine.Count, 40);

            Object.Destroy(_root.gameObject);
            yield return null;
            yield return null;
            for (int i = 0; i < generated.Count; i++)
                Assert.IsTrue(generated[i] == null, $"{names[i]} 沒有跟著地點刪掉");

            int before = CountAssets();
            for (int i = 0; i < 2; i++)
            {
                LocationRoot root = LocationTestUtil.BuildStandalone<ParkLocation>(definition: _definition);
                yield return null;
                Assert.IsTrue(root.IsBuilt);
                Assert.Greater(CountAssets(), before, "建好的公園有自己的材質、貼圖、網格");
                Object.Destroy(root.gameObject);
                yield return null;
                yield return null;
            }
            int after = CountAssets();
            Assert.LessOrEqual(after, before, $"來回兩次之後，材質＋貼圖＋網格從 {before} 個變成 {after} 個：公園的東西沒有刪乾淨");
        }

        static int CountAssets()
        {
            return Resources.FindObjectsOfTypeAll<Material>().Length + Resources.FindObjectsOfTypeAll<Texture2D>().Length
                + Resources.FindObjectsOfTypeAll<Mesh>().Length;
        }

        // ---- 其他：她和背景人物在場時、預算、幾何不伸進可走範圍、碰撞體 ----

        /// <summary>
        /// 她站在 heroine_bench（走路範圍半徑 0.6 m）、其他座位都坐了人、站的位置都站了人的時候：
        /// 從 start 還走得到一個對得到 date_seat_player 準心的位置，坐得下、也站得起來；她坐到自己的位子之後也一樣，
        /// 而且從玩家坐著的眼睛看得到她（中間沒有東西）。用的是真的 SeatSpot.CanSit／CanLeave 和 PlayerSpace。
        /// </summary>
        [UnityTest]
        public IEnumerator WithTheHeroineAtTheBench_AndEveryOtherSeatTaken_ThePlayerCanStillReachSitAndLeaveHisSeat()
        {
            yield return null;
            SeatSpot her = DateSeat(S.HeroineDateSeatName);
            SeatSpot player = DateSeat(S.PlayerDateSeatName);
            LocationSpawnPoint start = _root.FindSpawn(LocationRoot.DefaultSpawnId);
            LocationSpawnPoint heroineBench = _root.FindSpawn(S.HeroineBenchSpawnId);

            foreach (SeatSpot seat in Seats())
            {
                if (seat == her || seat == player) continue;
                SeatedPerson<PassengerPresence>("【自動測試】坐著的人", seat);
            }
            foreach (PassengerSpot spot in _root.PassengerSpots) StandingPerson<PassengerPresence>("【自動測試】站著的人", spot.Position);
            CharacterPresence heroine = StandingPerson<CharacterPresence>("【自動測試】她", heroineBench.Position);
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();

            System.Func<Vector3, bool> canStand = p => _root.Walkable.Contains(p) && PlayerSpace.IsFree(p);
            Assert.IsTrue(canStand(start.Position), "start 沒有被人擋住");
            HashSet<(int, int)> reachable = Flood(canStand, start.Position);
            Assert.IsTrue(AimableFrom(player, reachable, canStand), "她站在長椅旁、其他座位坐滿時，從 start 走得到的地方都對不到 date_seat_player 的準心");
            Assert.IsTrue(player.CanSit(out string whyNot), "她站在 heroine_bench 時不能坐 date_seat_player：" + whyNot);
            Assert.IsTrue(player.CanLeave(out whyNot), "她站在 heroine_bench 時從 date_seat_player 站不起來：" + whyNot);
            Assert.IsTrue(Reaches(canStand, reachable, player.StandPosition), "站起來之後走得回 start");
            Assert.IsTrue(Reaches(canStand, reachable, new Vector3(0f, 0f, S.ExitClearZ + 0.05f)), "走得到入口");
            foreach (PressButton button in _root.GetComponentsInChildren<PressButton>())
                Assert.IsTrue(AimableFrom(button, reachable, canStand), $"人都在的時候對不到 {button.name}");

            // 她坐到自己的位子上（走路範圍變成臀部到膝蓋的膠囊）
            Object.DestroyImmediate(heroine.gameObject);
            SeatedPerson<CharacterPresence>("【自動測試】她", her);
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();
            reachable = Flood(canStand, start.Position);
            Assert.IsTrue(canStand(heroineBench.Position), "她坐下之後，heroine_bench 那個位置空出來了");
            Assert.IsTrue(AimableFrom(player, reachable, canStand), "她坐著時對不到 date_seat_player 的準心");
            Assert.IsTrue(player.CanSit(out whyNot), "她坐著時不能坐 date_seat_player：" + whyNot);
            Assert.IsTrue(player.CanLeave(out whyNot), "她坐著時從 date_seat_player 站不起來：" + whyNot);
            // 坐著的眼睛高度看旁邊的她：中間沒有東西擋住（長椅中間沒有扶手）
            Vector3 seatedEye = player.SitPosition + Vector3.up * FirstPersonController.SeatedEyeHeight;
            Vector3 herFace = her.HipsPoint;
            herFace.y = 1.0f;
            Assert.IsTrue(Physics.Linecast(seatedEye, herFace, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), "旁邊沒有人");
            Assert.IsNotNull(hit.collider.GetComponentInParent<CharacterPresence>(), $"從 date_seat_player 坐著看旁邊，被 {hit.collider.name} 擋住");
        }

        [UnityTest]
        public IEnumerator Budget_TwoShadowLights_FewRealtimeLights_AndHomeStreetLevelRenderersAndTriangles()
        {
            yield return null;
            Light[] lights = _root.GetComponentsInChildren<Light>(true);
            Light[] shadowed = lights.Where(l => l.shadows != LightShadows.None).ToArray();
            CollectionAssert.AreEquivalent(new[] { S.PlazaLampName, S.BenchLampName }, shadowed.Select(l => l.name), "會投影子的即時燈只有兩盞");
            Assert.LessOrEqual(lights.Length, S.MaxRealtimeLights, "即時燈太多：" + string.Join(", ", lights.Select(l => l.name)));
            Light benchLamp = shadowed.Single(l => l.name == S.BenchLampName);
            Assert.Greater(benchLamp.color.r, benchLamp.color.b, "約會的長椅旁是暖白色的燈");
            SeatSpot player = DateSeat(S.PlayerDateSeatName);
            Assert.Less(Flat(benchLamp.transform.position - player.SitPosition).magnitude, 1.6f, "燈就在約會的長椅旁邊");
            Assert.AreEqual(HomeStreetLighting.NightSky, _root.CameraBackground);
            Assert.IsTrue(RenderSettings.fog, "夜霧");
            Assert.AreEqual(1, _root.GetComponentsInChildren<ReflectionProbe>().Length, "一個反射探針（水面的倒影）");
            Assert.IsTrue(_root.GetComponentsInChildren<Behaviour>().Any(b => b.GetType().Name == "Volume"), "地點自己的後製 Volume");

            MeshRenderer[] renderers = _root.GetComponentsInChildren<MeshRenderer>();
            int triangles = renderers.Sum(r => r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3);
            int casters = renderers.Count(r => r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off);
            float ms = _root.GetComponent<ParkLocation>().LastBuildMilliseconds;
            Debug.Log($"公園：MeshRenderer {renderers.Length} 個（投影子的 {casters} 個）、三角形 {triangles}、即時燈 {lights.Length} 盞（投影子 {shadowed.Length} 盞）、" +
                      $"碰撞體 {_root.GetComponentsInChildren<Collider>().Length} 個、建造 {ms:F0} ms");
            Assert.LessOrEqual(renderers.Length, S.MaxRenderers, "繪製的物件太多");
            Assert.LessOrEqual(triangles, S.MaxTriangles, "三角形太多");
        }

        /// <summary>
        /// 直接看建出來的幾何（不靠規格）：合併網格的每個三角形取頂點、邊的中點、重心，高度在 0.2–1.9 公尺（膝蓋到頭）的點，
        /// 都不能落在可走範圍裡——不管有沒有碰撞體，玩家都不會穿過任何東西（同 HomeStreetPlayTests）。
        /// </summary>
        [UnityTest]
        public IEnumerator StaticGeometry_NeverPokesIntoTheWalkableArea_BetweenKneeAndHeadHeight()
        {
            yield return null;
            IWalkableArea walkable = _root.Walkable;
            Transform statics = _root.transform.Find(ParkLocation.ParkGroupName + "/" + ParkContext.StaticGroupName);
            Assert.IsNotNull(statics, "合併網格放在 Park/Static 底下");
            var problems = new List<string>();
            int checkedPoints = 0;
            var samples = new Vector3[7];
            foreach (MeshFilter filter in statics.GetComponentsInChildren<MeshFilter>())
            {
                Mesh mesh = filter.sharedMesh;
                Matrix4x4 toWorld = filter.transform.localToWorldMatrix;
                Vector3[] vertices = mesh.vertices;
                int[] tris = mesh.triangles;
                for (int t = 0; t < tris.Length && problems.Count < 10; t += 3)
                {
                    Vector3 a = toWorld.MultiplyPoint3x4(vertices[tris[t]]);
                    Vector3 b = toWorld.MultiplyPoint3x4(vertices[tris[t + 1]]);
                    Vector3 c = toWorld.MultiplyPoint3x4(vertices[tris[t + 2]]);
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
            Assert.Greater(checkedPoints, 5000, "檢查的點太少");
        }

        /// <summary>碰撞體只有兩種：可以互動的東西（座位、按鈕），或 Solids 底下的實心物件（裝飾品沒有碰撞體，才不會擋住準心）。</summary>
        [UnityTest]
        public IEnumerator Colliders_AreOnlyOnSolidsOrInteractables_AndEveryBenchHasItsBackrestAndArmrests()
        {
            yield return null;
            foreach (Collider c in _root.GetComponentsInChildren<Collider>())
            {
                bool interactable = c.GetComponentInParent<IInteractable>() != null;
                bool solid = c.transform.parent != null && c.transform.parent.name == ParkContext.SolidsGroupName;
                Assert.IsTrue(interactable || solid, $"{c.name} 的碰撞體不是互動物件也不是實心物件");
            }
            Collider[] colliders = _root.GetComponentsInChildren<Collider>();
            foreach (S.Bench bench in S.Benches)
            {
                Collider back = colliders.Single(c => c.name == ParkFurniture.BackrestName(bench));
                Assert.AreEqual(S.BackrestTop, back.bounds.max.y, 0.01f, bench.Name + " 的椅背");
                Assert.AreEqual(2, colliders.Count(c => c.name == ParkFurniture.ArmrestName(bench)), bench.Name + " 兩端的扶手");
                Rect footprint = bench.Footprint;
                foreach (Collider c in colliders.Where(c => c.name.StartsWith(bench.Name)))
                {
                    Assert.GreaterOrEqual(c.bounds.min.x, footprint.xMin - 0.01f, $"{c.name} 超出長椅的佔地");
                    Assert.LessOrEqual(c.bounds.max.x, footprint.xMax + 0.01f, $"{c.name} 超出長椅的佔地");
                    Assert.GreaterOrEqual(c.bounds.min.z, footprint.yMin - 0.01f, $"{c.name} 超出長椅的佔地");
                    Assert.LessOrEqual(c.bounds.max.z, footprint.yMax + 0.01f, $"{c.name} 超出長椅的佔地");
                }
            }
            Assert.AreEqual(1, colliders.Count(c => c.name == ParkPond.RailingName), "池邊的護欄");
            Assert.AreEqual(1, colliders.Count(c => c.name == ParkVending.MachineName), "販賣機");
            Assert.AreEqual(S.Lamps.Length, colliders.Count(c => c.name == "公園燈"), "每盞公園燈的燈柱");
        }

        // ---- 小工具 ----

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>坐在座位上的人（背景人物或她）：走路範圍是臀部到膝蓋的膠囊，另外有一個擋準心的膠囊碰撞體（同 PassengerCrowd）。</summary>
        T SeatedPerson<T>(string name, SeatSpot seat) where T : KeepOutZone
        {
            var go = new GameObject(name);
            _people.Add(go);
            Vector3 hips = seat.HipsPoint;
            go.transform.SetPositionAndRotation(new Vector3(hips.x, 0f, hips.z), Quaternion.LookRotation(seat.FacingDirection, Vector3.up));
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, 0.575f, 0.1f);
            capsule.height = 1.15f;
            capsule.radius = 0.2f;
            T zone = go.AddComponent<T>();
            zone.SetSeatedShape(Vector3.zero, new Vector3(0f, 0f, 0.45f));
            return zone;
        }

        /// <summary>站著的人：走路範圍是以他為中心的圓，另外有一個擋準心的膠囊碰撞體。</summary>
        T StandingPerson<T>(string name, Vector3 position) where T : KeepOutZone
        {
            var go = new GameObject(name);
            _people.Add(go);
            go.transform.position = position;
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, 0.85f, 0f);
            capsule.height = 1.7f;
            capsule.radius = 0.2f;
            return go.AddComponent<T>();
        }

        const float GridStep = 0.05f;

        static (int, int) Cell(Vector3 p) => (Mathf.RoundToInt(p.x / GridStep), Mathf.RoundToInt(p.z / GridStep));
        static Vector3 Point((int x, int z) c) => new Vector3(c.x * GridStep, 0f, c.z * GridStep);

        /// <summary>從 start 開始，在每 5 公分一格的格點上往四個方向擴散，回傳走得到的格點。</summary>
        static HashSet<(int, int)> Flood(System.Func<Vector3, bool> canStand, Vector3 start)
        {
            var visited = new HashSet<(int, int)>();
            var queue = new Queue<(int, int)>();
            (int, int) first = Cell(start);
            Assert.IsTrue(canStand(Point(first)), $"起點 {start} 附近的格點不能站");
            visited.Add(first);
            queue.Enqueue(first);
            while (queue.Count > 0)
            {
                (int x, int z) = queue.Dequeue();
                foreach ((int dx, int dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    (int, int) next = (x + dx, z + dz);
                    if (visited.Contains(next) || !canStand(Point(next))) continue;
                    visited.Add(next);
                    queue.Enqueue(next);
                }
            }
            return visited;
        }

        /// <summary>target 旁邊（一格以內）有沒有走得到的格點，而且從那個格點直線走得到 target。</summary>
        static bool Reaches(System.Func<Vector3, bool> canStand, HashSet<(int, int)> reachable, Vector3 target)
        {
            if (!canStand(target)) return false;
            (int cx, int cz) = Cell(target);
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    (int, int) c = (cx + dx, cz + dz);
                    if (!reachable.Contains(c)) continue;
                    Vector3 from = Point(c);
                    bool clear = true;
                    for (int k = 0; k <= 4 && clear; k++) clear = canStand(Vector3.Lerp(from, target, k / 4f));
                    if (clear) return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 從走得到的格點裡（目標周圍 1.5 公尺內、每 10 公分一點），有沒有一個位置站著看過去準心對得到這個東西
        /// （判斷方式和桌面準心一樣，最遠 2 公尺）。
        /// </summary>
        static bool AimableFrom(Component target, HashSet<(int, int)> reachable, System.Func<Vector3, bool> canStand)
        {
            Vector3 point = target.GetComponent<Collider>().bounds.center;
            (int cx, int cz) = Cell(point);
            int span = Mathf.RoundToInt(1.5f / GridStep);
            for (int dx = -span; dx <= span; dx += 2)
            {
                for (int dz = -span; dz <= span; dz += 2)
                {
                    (int, int) c = (cx + dx, cz + dz);
                    if (!reachable.Contains(c)) continue;
                    Vector3 stand = Point(c);
                    if (!canStand(stand)) continue;
                    Vector3 eye = stand + Vector3.up * LocationAudit.EyeHeight;
                    Vector3 toTarget = point - eye;
                    if (toTarget.magnitude > DesktopAim.Reach - 0.05f) continue;
                    IInteractable aimed = DesktopAim.FindTarget(new Ray(eye, toTarget.normalized));
                    if (aimed != null && ReferenceEquals(aimed, target)) return true;
                }
            }
            return false;
        }

        /// <summary>沿著路線一小步一小步走（每步 5 公分，經過可走範圍的 Clamp，和玩家移動一樣），每個轉角都要走到。</summary>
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
