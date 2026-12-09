using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Player;
using S = Homebound.Runtime.Locations.DepartmentStoreSpec;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 百貨的禮品樓層（地點 department_store）實際建出來之後：通過地點的共通檢查、可走範圍沒有穿過實心的東西、靜態的網格沒有伸進可走範圍；
    /// 定義檔和 prefab 照合約；start、heroine_start（並肩）、heroine_books；三個活動點（ActivitySpot.Validate、站的位置、看的東西、路程）；
    /// 座位（座面 0.46、膝蓋的規則、對得到準心、站得起來、書店角的兩張扶手椅不會被背景人物坐走）；她站在 heroine_* 時玩家照樣坐得下、站得起來；
    /// 「離開」從 start 對得到、從每個活動點走得到；24 個商品位置（高度、對得到準心、前面沒有東西擋）；14 個商品模型；收銀的 checkout_spot；
    /// 每個活動點她的臉照得到光；沒有文字、酒、兒童、鏡子、香菸；效能的上限；離開時還原環境光；來回建、刪不會留下材質、貼圖、網格；電扶梯。
    /// </summary>
    public class DepartmentStorePlayTests
    {
        const string Folder = "Assets/Homebound/Content/Locations/DepartmentStore/";

        LocationRoot _root;
        LocationDefinition _definition;
        /// <summary>測試自己建的假人（坐著、站著的客人和她）：TearDown 只刪這些。</summary>
        readonly List<GameObject> _people = new List<GameObject>();

        [UnitySetUp]
        public IEnumerator BuildStore()
        {
            _definition = LocationTestUtil.LoadAsset<LocationDefinition>(Folder + "DepartmentStore.asset");
            Assert.IsNotNull(_definition, "找不到百貨的禮品樓層的定義檔 " + Folder + "DepartmentStore.asset");
            LocationTestUtil.ClearScene(); // 前一個測試留下的 Boot 場景（玩家、女主角）不能干擾檢查
            _root = LocationTestUtil.BuildStandalone<DepartmentStoreLocation>(definition: _definition);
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

        SeatSpot Seat(string name)
        {
            SeatSpot[] found = Seats().Where(s => s.name == name).ToArray();
            Assert.AreEqual(1, found.Length, $"名稱是 {name} 的 SeatSpot 要剛好一個");
            return found[0];
        }

        Transform Named(string name)
        {
            Transform[] found = _root.GetComponentsInChildren<Transform>(true).Where(t => t.name == name).ToArray();
            Assert.AreEqual(1, found.Length, $"名稱是 {name} 的物件要剛好一個");
            return found[0];
        }

        // ---- 1. 共通檢查、可走範圍 ----

        [UnityTest]
        public IEnumerator PassesTheLocationAudit_AndTheWalkableAreaStaysOutOfSolids()
        {
            yield return null;
            Assert.AreEqual(S.LocationId, _root.Id);
            Assert.AreSame(_root, LocationRoot.Current);
            List<string> problems = LocationAudit.Check(_root);
            Assert.IsEmpty(problems, Lines(problems));
            List<string> inside = LocationAudit.FindWalkableInsideSolids(_root, 0.25f, 40);
            Assert.IsEmpty(inside, Lines(inside));
            List<string> fine = LocationAudit.FindWalkableInsideSolids(_root, 0.05f, 40);
            Assert.IsEmpty(fine, Lines(fine));
        }

        /// <summary>
        /// 直接看建出來的幾何（不靠規格）：每個網格的每個三角形取頂點、邊的中點、重心，高度在 0.2–1.9 公尺（膝蓋到頭）的點，
        /// 都不能落在可走範圍裡（同餐廳、公園）。藏起來的商品模型不算。
        /// </summary>
        [UnityTest]
        public IEnumerator StaticGeometry_NeverPokesIntoTheWalkableArea_BetweenKneeAndHeadHeight()
        {
            yield return null;
            IWalkableArea walkable = _root.Walkable;
            var problems = new List<string>();
            int checkedPoints = 0;
            var samples = new Vector3[7];
            foreach (MeshFilter filter in _root.GetComponentsInChildren<MeshFilter>())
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
                        problems.Add($"{filter.name}（{mesh.name}）的 ({p.x:F2}, {p.y:F2}, {p.z:F2})");
                        break;
                    }
                }
            }
            CollectionAssert.IsEmpty(problems, "這些網格伸進可以走的範圍（膝蓋到頭的高度）");
            Assert.Greater(checkedPoints, 100000, "檢查的點太少");
        }

        // ---- 2. 定義檔、prefab ----

        [UnityTest]
        public IEnumerator Definition_IsThePublicStoreWithPassengers_AndThePrefabOnlyHasTheRoot()
        {
            yield return null;
            Assert.AreEqual("department_store", _definition.id);
            Assert.AreEqual("百貨的禮品樓層", _definition.displayName);
            Assert.AreEqual(LocationPrivacy.Public, _definition.privacy);
            Assert.IsTrue(_definition.hasPassengers, "百貨的禮品樓層有背景人物");
            CollectionAssert.IsEmpty(_definition.Validate());

            GameObject prefab = _definition.prefab;
            Assert.IsNotNull(prefab, "定義檔要指定 prefab");
            var prefabRoot = prefab.GetComponent<LocationRoot>();
            Assert.IsNotNull(prefabRoot, "prefab 的根物件要有 LocationRoot");
            Assert.AreSame(_definition, prefabRoot.Definition, "prefab 記得自己的定義檔");
            Assert.IsNotNull(prefab.GetComponent<DepartmentStoreLocation>(), "prefab 的根物件要有建造器");
            Assert.AreEqual(1, prefab.GetComponents<LocationBuilder>().Length, "只有一個建造器");
            Assert.AreEqual(0, prefab.transform.childCount, "prefab 只有根物件，幾何在進入 Play Mode 時才建");

            // 從 prefab 建出來（和遊戲裡換地點一樣）
            LocationTestUtil.DestroyAllLocations();
            yield return null;
            LocationRoot fromPrefab = GameRoot.CreateLocation(_definition);
            yield return null;
            Assert.IsTrue(fromPrefab.IsBuilt);
            Assert.AreEqual("department_store", fromPrefab.Id);
            Assert.AreEqual(S.Seats.Length, fromPrefab.GetComponentsInChildren<SeatSpot>().Length);
            Assert.AreEqual(3, ActivitySpot.All(fromPrefab.transform).Count);
            Assert.IsNotNull(fromPrefab.FindSpawn(S.HeroineStartSpawnId));
        }

        // ---- 3. 出生點 ----

        [UnityTest]
        public IEnumerator Spawns_StartAndHeroineStartSideBySide_HeroineStartFirst_AndHeroineBooksByTheChairs()
        {
            yield return null;
            LocationSpawnPoint start = _root.FindSpawn(LocationRoot.DefaultSpawnId);
            LocationSpawnPoint heroine = _root.FindSpawn(S.HeroineStartSpawnId);
            LocationSpawnPoint books = _root.FindSpawn(S.HeroineBooksSpawnId);
            Assert.IsNotNull(start);
            Assert.IsNotNull(heroine);
            Assert.IsNotNull(books);
            Assert.AreEqual(3, _root.Spawns.Count);
            Assert.AreEqual(S.HeroineStartSpawnId, _root.Spawns.First(s => s.Id.StartsWith("heroine_")).Id, "沒指定時她用的是第一個：start 旁邊");
            Assert.AreSame(heroine, LocationSwitcher.HeroineSpotFor(_root), "換地點時她站在 heroine_start");
            foreach (LocationSpawnPoint s in new[] { start, heroine, books })
                Assert.IsTrue(_root.Walkable.Contains(s.Position), $"{s.Id} 在可走範圍內");
            float apart = Vector3.Distance(start.Position, heroine.Position);
            Assert.That(apart, Is.InRange(0.7f, 0.9f), "並肩，相距 0.7–0.9");
            Assert.Greater(Vector3.Dot(start.Facing * Vector3.forward, heroine.Facing * Vector3.forward), 0.999f, "面向同一邊");
            Assert.Greater(Vector3.Dot(start.Facing * Vector3.forward, Vector3.forward), 0.999f, "start 面向樓層（+Z，背對電扶梯）");
            HashSet<(int, int)> reach = Flood(p => _root.Walkable.Contains(p), start.Position);
            Assert.IsTrue(Reaches(p => _root.Walkable.Contains(p), reach, heroine.Position));
            Assert.IsTrue(Reaches(p => _root.Walkable.Contains(p), reach, books.Position), "從 start 走得到 heroine_books");
        }

        // ---- 4. 活動點 ----

        [UnityTest]
        public IEnumerator ActivitySpots_AreTheThreeFromTheTable_Validate_AndStandOnTheFloorBesideWhatTheyLookAt()
        {
            yield return null;
            List<ActivitySpot> spots = ActivitySpot.All(_root.transform);
            CollectionAssert.AreEqual(new[] { "gift_corner", "book_corner", "sweets_counter" }, spots.Select(s => s.ActivityId).ToArray());
            HashSet<(int, int)> reach = Flood(p => _root.Walkable.Contains(p), _root.FindSpawn(LocationRoot.DefaultSpawnId).Position);
            Collider[] colliders = _root.GetComponentsInChildren<Collider>();
            foreach (ActivitySpot spot in spots)
            {
                List<string> problems = spot.Validate();
                Assert.IsEmpty(problems, Lines(problems));
                Assert.IsFalse(spot.IsSeated, $"{spot.ActivityId} 是站著的活動");
                Assert.IsFalse(string.IsNullOrEmpty(spot.DisplayName));
                foreach (Transform stand in new[] { spot.PlayerStand, spot.HeroineStand })
                {
                    Vector3 p = stand.position;
                    Assert.AreEqual(0f, p.y, 1e-4f, "站在地板上");
                    Assert.IsTrue(_root.Walkable.Contains(p), $"{spot.ActivityId} 的 {stand.name} {p} 不在可走範圍");
                    Assert.IsTrue(Reaches(p2 => _root.Walkable.Contains(p2), reach, p), $"從 start 走不到 {spot.ActivityId} 的 {stand.name}");
                    // 站的地方沒有任何東西（人的膠囊：半徑 0.2、離地 0.05 到 1.9；地板不算）
                    Collider[] hits = Physics.OverlapCapsule(p + Vector3.up * 0.25f, p + Vector3.up * 1.7f, 0.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    Assert.IsEmpty(hits.Where(h => h.transform.IsChildOf(_root.transform)).Select(h => h.name), $"{spot.ActivityId} 的 {stand.name} 和東西重疊");
                    Vector3 toLook = spot.LookTarget.position - p;
                    toLook.y = 0f;
                    Assert.Greater(Vector3.Dot(stand.forward, toLook.normalized), 0.7f, $"{spot.ActivityId} 的 {stand.name} 面向看的東西");
                }
                // 看的東西就是那件家具（看的方向上 1.2 公尺內有它的碰撞體）
                Vector3 eye = spot.HeroineStand.position + Vector3.up * 1.5f;
                Vector3 dir = (spot.LookTarget.position - eye).normalized;
                Assert.IsTrue(Physics.Raycast(eye, dir, out RaycastHit hit, 2.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), $"{spot.ActivityId}：看過去什麼都沒有");
                string expected = spot.ActivityId == S.GiftActivityId ? S.FeatureTable.Name : spot.ActivityId == S.BookActivityId ? S.BookWallNorth.Name : S.Showcase.Name;
                Assert.AreEqual(expected, hit.collider.name, $"{spot.ActivityId}：看的是 {expected}");
                Debug.Log($"百貨的禮品樓層：活動點 {spot.ActivityId}（{spot.DisplayName}）玩家 {spot.PlayerStand.position:F2}、她 {spot.HeroineStand.position:F2}、看 {spot.LookTarget.position:F2}（{hit.collider.name}）、拍照 {spot.PhotoCamera.position:F2}");
            }
        }

        // ---- 5. 座位 ----

        [UnityTest]
        public IEnumerator EverySeat_HasTheContractSize_CanBeAimedAt_StandsUp_AndNothingSticksOutUnderItsFrontEdge()
        {
            yield return null;
            SeatSpot[] seats = Seats();
            Assert.AreEqual(S.Seats.Length, seats.Length);
            HashSet<(int, int)> reach = Flood(p => _root.Walkable.Contains(p), _root.FindSpawn(LocationRoot.DefaultSpawnId).Position);
            Bounds[] meshBounds = MergedMeshVertices(out Vector3[] verts);
            foreach (SeatSpot seat in seats)
            {
                string label = $"{seat.name} {seat.SitPosition:F2}";
                Assert.IsNotNull(seat.GetComponent<Collider>(), label + " 要有碰撞體");
                Assert.AreEqual(TrainCarSpec.SeatSurfaceHeight, seat.SurfaceHeight, 1e-3f, label + " 的座面高");
                float depth = seat.transform.lossyScale.z;
                Assert.That(depth, Is.InRange(0.40f, 0.46f), label + " 的座墊深");
                float knee = Vector3.Dot(seat.HipsPoint - seat.SeatCenter, seat.FacingDirection) + 0.362f;
                Assert.GreaterOrEqual(knee, depth / 2f + 0.03f - 1e-4f, label + "：膝蓋要在座墊前緣前面至少 3 公分");
                Assert.IsTrue(_root.Walkable.Contains(seat.StandPosition), label + $" 站起來的位置 {seat.StandPosition:F2} 不在可走範圍內");
                Assert.IsTrue(Reaches(p => _root.Walkable.Contains(p), reach, seat.StandPosition), label + " 站起來之後走不回 start");
                Assert.IsTrue(LocationAudit.CanAimAt(_root.Walkable, seat), label + " 從可走範圍對不到準心");
                Assert.IsTrue(AimableFrom(seat, reach, p => true), label + " 從 start 走得到的位置都對不到準心");
                Assert.IsTrue(seat.CanSit(out string reason), label + " 不能坐：" + reason);
                // 座墊前緣的正下方（前緣往外 2 公分、往內 2 公分，0.02–0.34 公尺高）沒有任何網格的頂點：椅腳、底座都往後縮
                Vector3 f = seat.FacingDirection, r = seat.RightDirection;
                Vector3 front = seat.SitPosition + f * (depth / 2f);
                float halfWidth = seat.transform.lossyScale.x / 2f - 0.01f;
                int bad = 0;
                for (int i = 0; i < verts.Length; i++)
                {
                    Vector3 v = verts[i];
                    if (v.y < 0.02f || v.y > S.SeatHeight - S.SeatCushionThickness - 0.02f) continue;
                    Vector3 d = v - front;
                    float along = Vector3.Dot(d, f), side = Vector3.Dot(d, r);
                    if (along > -0.02f && along < 0.02f && Mathf.Abs(side) < halfWidth) bad++;
                }
                Assert.AreEqual(0, bad, label + $"：座墊前緣的下面有 {bad} 個頂點（椅腳或底座比前緣突出）");
            }
            // 書店角的兩張扶手椅：面向同一邊、並排；背景人物不會坐（離 heroine_books 1.2 公尺內）
            Vector3 books = _root.FindSpawn(S.HeroineBooksSpawnId).Position;
            SeatSpot[] reserved = seats.Where(s => Vector3.Distance(s.SitPosition, books) < PassengerCrowd.HeroineClearance
                                                   || Vector3.Distance(s.SitPosition, _root.FindSpawn(S.HeroineStartSpawnId).Position) < PassengerCrowd.HeroineClearance).ToArray();
            CollectionAssert.AreEquivalent(new[] { S.HeroineBookSeatName, S.PlayerBookSeatName }, reserved.Select(s => s.name));
            foreach (SeatSpot s in reserved) Assert.LessOrEqual(Vector3.Distance(s.SitPosition, books), 1.0f, s.name);
        }

        /// <summary>
        /// 她站在 heroine_books（或 heroine_start）、其他座位都坐了人、每個站的位置都站了人時：從 start 還走得到一個對得到 book_seat_player 準心的位置，
        /// 坐得下、也站得起來；她坐到 book_seat_heroine 之後也一樣。用的是真的 SeatSpot.CanSit／CanLeave 和 PlayerSpace。
        /// </summary>
        [UnityTest]
        public IEnumerator WithHerStandingNearby_AndEveryOtherSeatAndSpotTaken_ThePlayerCanStillReachSitAndLeaveHisBookSeat()
        {
            yield return null;
            SeatSpot her = Seat(S.HeroineBookSeatName);
            SeatSpot player = Seat(S.PlayerBookSeatName);
            LocationSpawnPoint start = _root.FindSpawn(LocationRoot.DefaultSpawnId);
            foreach (SeatSpot seat in Seats())
            {
                if (seat == her || seat == player) continue;
                SeatedPerson<PassengerPresence>("【自動測試】坐著的客人", seat);
            }
            foreach (PassengerSpot spot in _root.PassengerSpots) StandingPerson<PassengerPresence>("【自動測試】站著的客人", spot.Position);
            System.Func<Vector3, bool> canStand = p => _root.Walkable.Contains(p) && PlayerSpace.IsFree(p);
            foreach (string spawnId in new[] { S.HeroineBooksSpawnId, S.HeroineStartSpawnId })
            {
                CharacterPresence heroine = StandingPerson<CharacterPresence>("【自動測試】她", _root.FindSpawn(spawnId).Position);
                Physics.SyncTransforms();
                yield return new WaitForFixedUpdate();
                Assert.IsTrue(canStand(start.Position), "start 沒有被人擋住");
                HashSet<(int, int)> reachable = Flood(canStand, start.Position);
                Assert.IsTrue(AimableFrom(player, reachable, canStand), $"她站在 {spawnId}、人都滿了的時候，從 start 走得到的地方都對不到 book_seat_player 的準心");
                Assert.IsTrue(player.CanSit(out string whyNot), $"她站在 {spawnId} 時不能坐 book_seat_player：" + whyNot);
                Assert.IsTrue(player.CanLeave(out whyNot), $"她站在 {spawnId} 時站不起來：" + whyNot);
                Assert.IsTrue(Reaches(canStand, reachable, player.StandPosition), "站起來之後走得回 start");
                foreach (ActivitySpot spot in ActivitySpot.All(_root.transform))
                    Assert.IsTrue(Reaches(canStand, reachable, spot.PlayerStand.position), $"她站在 {spawnId}、人都滿了的時候，走不到 {spot.ActivityId}");
                _people.Remove(heroine.gameObject);
                Object.DestroyImmediate(heroine.gameObject);
            }
            // 她坐到自己的扶手椅上
            SeatedPerson<CharacterPresence>("【自動測試】她", her);
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();
            HashSet<(int, int)> again = Flood(canStand, start.Position);
            Assert.IsTrue(AimableFrom(player, again, canStand), "她坐著時對不到 book_seat_player 的準心");
            Assert.IsTrue(player.CanSit(out string why), "她坐著時不能坐 book_seat_player：" + why);
            Assert.IsTrue(player.CanLeave(out why), "她坐著時站不起來：" + why);
        }

        // ---- 6. 「離開」 ----

        /// <summary>
        /// 流程會在 start 正後方 1.0 公尺、高 1.2 公尺放「離開」的按壓目標（1.4 × 2.4 × 0.4，電扶梯口的乘降板上）。這裡照同樣的數字放一個：
        /// 從 start 準心對得到；從每個活動點都走得回 start 附近、在那裡對得到；它沒有蓋到任何座位或站的位置。
        /// </summary>
        [UnityTest]
        public IEnumerator Exit_BehindStart_CanBeAimedAtFromStart_AndEveryActivityCanWalkBackToIt()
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
            Assert.IsTrue(LocationAudit.CanAimAt(_root.Walkable, exit), "從走得到的地方對得到「離開」");
            Vector3 eye = start.Position + Vector3.up * LocationAudit.EyeHeight;
            IInteractable aimed = DesktopAim.FindTarget(new Ray(eye, (box.bounds.center - eye).normalized));
            Assert.AreSame(exit, aimed, $"站在 start 看「離開」，準心被別的東西擋住：{aimed?.InteractableName}");
            // 主走道上一路看得到電扶梯口（左右兩側各偏 0.45 也一樣）
            foreach (float z in new[] { 4f, 8f, 12f })
            {
                Vector3 from = new Vector3(0f, LocationAudit.EyeHeight, z);
                foreach (float offset in new[] { 0f, -0.45f, 0.45f })
                {
                    Vector3 target = box.bounds.center + Vector3.right * offset;
                    Assert.IsTrue(Physics.Raycast(from, (target - from).normalized, out RaycastHit hit, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
                    Assert.AreSame(box, hit.collider, $"從主走道 z = {z} 看「離開」（偏 {offset}），被 {hit.collider.name} 擋住");
                }
            }
            HashSet<(int, int)> reach = Flood(p => _root.Walkable.Contains(p), start.Position);
            foreach (ActivitySpot spot in ActivitySpot.All(_root.transform))
                Assert.IsTrue(Reaches(p => _root.Walkable.Contains(p), reach, spot.PlayerStand.position), $"{spot.ActivityId} 走不回電扶梯口");
            Bounds grown = box.bounds;
            grown.Expand(0.1f);
            foreach (SeatSpot seat in Seats()) Assert.IsFalse(grown.Intersects(seat.GetComponent<Collider>().bounds), $"座位 {seat.SitPosition} 伸進「離開」的範圍");
            foreach (PassengerSpot spot in _root.PassengerSpots) Assert.IsFalse(grown.Contains(spot.Position + Vector3.up), "站的位置在「離開」的範圍裡");
            List<string> inside = LocationAudit.FindWalkableInsideSolids(_root, 0.05f, 10);
            Assert.IsEmpty(inside, Lines(inside));
            Object.Destroy(exit.gameObject);
        }

        // ---- 7. 商品位置、商品模型、收銀 ----

        /// <summary>
        /// 24 個商品位置：名稱、群組、區（禮品區 12、書店角 5、甜點櫃 7）、高度 0.7–1.5；從前面走得到的地方站著看過去（2 公尺內），
        /// 準心的射線碰不到任何碰撞體，也碰不到任何外觀的網格（暫時幫合併的網格加上 MeshCollider 來檢查）：前面沒有東西擋。
        /// </summary>
        [UnityTest]
        public IEnumerator ItemSlots_TwentyFour_InTheirZones_AtReachableHeights_WithNothingInFront()
        {
            yield return null;
            Transform group = Named(S.ItemSlotsGroupName);
            Assert.AreEqual(24, group.childCount);
            // 暫時把每個合併的網格加上 MeshCollider（只在這個測試裡），看射線有沒有被外觀擋住
            var temp = new List<MeshCollider>();
            foreach (MeshFilter f in _root.GetComponentsInChildren<MeshFilter>())
            {
                if (f.GetComponent<Collider>() != null) continue;
                var mc = f.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = f.sharedMesh;
                temp.Add(mc);
            }
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();
            HashSet<(int, int)> reach = Flood(p => _root.Walkable.Contains(p), _root.FindSpawn(LocationRoot.DefaultSpawnId).Position);
            try
            {
                int index = 0;
                foreach (Transform slot in group)
                {
                    S.ItemSlot spec = S.ItemSlots[index++];
                    Assert.AreEqual(spec.Name, slot.name);
                    Assert.Less(Vector3.Distance(spec.Position, slot.position), 1e-4f, slot.name);
                    Assert.Greater(Vector3.Dot(slot.forward, spec.Forward), 0.999f, slot.name);
                    Assert.That(slot.position.y, Is.InRange(0.7f, 1.5f), slot.name + " 的高度");
                    Assert.AreEqual(0, slot.GetComponents<Component>().Length - 1, slot.name + " 是空的 Transform");
                    Vector3 target = slot.position + Vector3.up * 0.06f;
                    // 放東西的面：正下方 3 公分內有東西（棚板、檯面）
                    Assert.IsTrue(Physics.Raycast(target, Vector3.down, out RaycastHit below, 0.10f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), slot.name + " 底下是空的");
                    Assert.AreEqual(slot.position.y, below.point.y, 0.03f, slot.name + " 放在面上");
                    // 商品要放的地方（面上 1–15 公分、半徑 7 公分）是空的：沒有隔板、旁邊的商品、上一層棚板
                    Collider[] inTheWay = Physics.OverlapSphere(slot.position + Vector3.up * 0.08f, 0.07f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    Assert.IsEmpty(inTheWay.Select(h => h.name), slot.name + " 要放商品的地方有東西");
                    bool clear = false;
                    float best = 99f;
                    var blockers = new HashSet<string>();
                    foreach ((int, int) c in reach)
                    {
                        Vector3 stand = Point(c);
                        Vector3 toSlot = target - (stand + Vector3.up * LocationAudit.EyeHeight);
                        if (toSlot.magnitude > DesktopAim.Reach - 0.05f) continue;
                        Vector3 flat = new Vector3(toSlot.x, 0f, toSlot.z);
                        if (flat.magnitude > 0.95f || Vector3.Dot(flat.normalized, -slot.forward) < 0.5f) continue;
                        Vector3 eye = stand + Vector3.up * LocationAudit.EyeHeight;
                        bool blocked = Physics.Raycast(eye, toSlot.normalized, out RaycastHit hit, toSlot.magnitude - 0.01f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                        if (!blocked)
                        {
                            clear = true;
                            best = Mathf.Min(best, flat.magnitude);
                        }
                        else if (blockers.Count < 6) blockers.Add($"{hit.collider.name}@{hit.point:F2}");
                    }
                    Assert.IsTrue(clear, $"{slot.name} {slot.position:F2}：從前面走得到、伸手拿得到（水平 0.95 公尺內）的位置看過去都被擋住：{string.Join("、", blockers)}");
                    Debug.Log($"百貨的禮品樓層：{slot.name}（{spec.Zone}）{slot.position:F2}，最近站得到的位置離它 {best:F2} m");
                }
            }
            finally
            {
                foreach (MeshCollider mc in temp) Object.DestroyImmediate(mc);
            }
            Assert.AreEqual(12, S.ItemSlots.Count(s => s.Zone == S.Zone.Gift));
            Assert.AreEqual(5, S.ItemSlots.Count(s => s.Zone == S.Zone.Books));
            Assert.AreEqual(7, S.ItemSlots.Count(s => s.Zone == S.Zone.Sweets));
        }

        [UnityTest]
        public IEnumerator ItemModels_EveryKind_IsAHiddenStandaloneObject_WithARealSize()
        {
            yield return null;
            Transform group = Named(S.ItemModelsGroupName);
            Assert.IsFalse(group.gameObject.activeSelf, "商品模型的群組是藏起來的");
            Assert.AreEqual(S.ItemModelKinds.Length, group.childCount);
            var sizes = new Dictionary<string, (float min, float max)>
            {
                { "mug", (0.08f, 0.12f) }, { "tea_tin", (0.07f, 0.12f) }, { "scarf", (0.18f, 0.32f) }, { "handkerchief", (0.11f, 0.15f) },
                { "small_plant", (0.08f, 0.25f) }, { "candle", (0.07f, 0.11f) }, { "notebook", (0.14f, 0.23f) }, { "pen_box", (0.15f, 0.20f) },
                { "book_thin", (0.10f, 0.16f) }, { "book_thick", (0.12f, 0.20f) }, { "chocolate_box", (0.13f, 0.22f) }, { "cookie_tin", (0.15f, 0.20f) },
                { "glass_ornament", (0.06f, 0.10f) }, { "umbrella", (0.75f, 0.95f) },
            };
            foreach (string kind in S.ItemModelKinds)
            {
                Transform model = group.Find(S.ItemModelPrefix + kind);
                Assert.IsNotNull(model, $"找不到 {S.ItemModelPrefix + kind}");
                MeshRenderer[] renderers = model.GetComponentsInChildren<MeshRenderer>(true);
                Assert.That(renderers.Length, Is.InRange(1, 3), $"{model.name}：一到三個 Renderer（依材質）");
                Assert.IsEmpty(model.GetComponentsInChildren<Collider>(true), $"{model.name} 沒有碰撞體（流程複製時再加）");
                Bounds b = DepartmentStoreItemModels.LocalBounds(model);
                float largest = Mathf.Max(b.size.x, b.size.y, b.size.z);
                Assert.That(largest, Is.InRange(sizes[kind].min, sizes[kind].max), $"{model.name} 最長的一邊 {largest:F3} m");
                Assert.AreEqual(0f, b.min.y, 0.006f, $"{model.name} 的原點在底部（放到 item_slot 上就站好了）");
                Debug.Log($"百貨的禮品樓層：{model.name} {b.size.x:F3} × {b.size.y:F3} × {b.size.z:F3} m、Renderer {renderers.Length}、三角形 {renderers.Sum(r => r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3)}");
            }
        }

        [UnityTest]
        public IEnumerator Checkout_HasATrayWithAnEmptyCheckoutSpot_OnTheCounter_ReachableAndAimable()
        {
            yield return null;
            Transform spot = Named(S.CheckoutSpotName);
            Assert.AreEqual(1, spot.GetComponents<Component>().Length, "checkout_spot 是空的 Transform");
            Assert.Less(Vector3.Distance(S.CheckoutSpot, spot.position), 1e-4f);
            Assert.AreEqual(S.CounterHeight + S.CheckoutTrayThickness, spot.position.y, 1e-4f, "在檯面的托盤上");
            Assert.Greater(Vector3.Dot(spot.forward, Vector3.back), 0.999f, "forward 朝客人那一側（南）");
            Assert.IsTrue(Physics.Raycast(spot.position + Vector3.up * 0.05f, Vector3.down, out RaycastHit below, 0.2f), "托盤底下是收銀檯");
            Assert.AreEqual(S.ServiceCounter.Name, below.collider.name);
            HashSet<(int, int)> reach = Flood(p => _root.Walkable.Contains(p), _root.FindSpawn(LocationRoot.DefaultSpawnId).Position);
            Vector3 front = new Vector3(spot.position.x, 0f, S.ServiceCounter.ZMin - 0.30f);
            Assert.IsTrue(Reaches(p => _root.Walkable.Contains(p), reach, front), "收銀檯前站得到");
            Vector3 eye = front + Vector3.up * LocationAudit.EyeHeight;
            Vector3 to = spot.position + Vector3.up * 0.05f - eye;
            Assert.IsFalse(Physics.Raycast(eye, to.normalized, to.magnitude - 0.01f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), "從收銀檯前看托盤，中間沒有東西");
        }

        // ---- 8. 燈、臉 ----

        /// <summary>每個活動點她的臉（站著，臉高 1.50）在至少一盞暖色即時燈的範圍和光錐（內圈）裡；book_corner 是書架的那盞、sweets_counter 是展示櫃的那盞。</summary>
        [UnityTest]
        public IEnumerator Faces_AreLitAtEveryActivity_ByTheShelfAndTheShowcase()
        {
            yield return null;
            Light[] lights = _root.GetComponentsInChildren<Light>();
            foreach (ActivitySpot spot in ActivitySpot.All(_root.transform))
            {
                Vector3 face = spot.HeroineStand.position + Vector3.up * 1.50f;
                Light[] lit = lights.Where(l => Reaches(l, face)).ToArray();
                Assert.IsNotEmpty(lit, $"{spot.ActivityId}：她的臉沒有被任何即時燈照到");
                Debug.Log($"百貨的禮品樓層：{spot.ActivityId} 她的臉照得到 {string.Join("、", lit.Select(l => l.name))}");
            }
            Light shelf = lights.Single(l => l.name == DepartmentStoreLighting.BookFaceLightName);
            Light showcase = lights.Single(l => l.name == DepartmentStoreLighting.ShowcaseFaceLightName);
            Assert.IsTrue(Reaches(shelf, ActivitySpot.Find(_root.transform, S.BookActivityId).HeroineStand.position + Vector3.up * 1.5f), "書架的暖光照在她的臉上");
            Assert.IsTrue(Reaches(showcase, ActivitySpot.Find(_root.transform, S.SweetsActivityId).HeroineStand.position + Vector3.up * 1.5f), "展示櫃的光照在她的臉上");
            Assert.IsTrue(Reaches(showcase, ActivitySpot.Find(_root.transform, S.SweetsActivityId).PlayerStand.position + Vector3.up * 1.5f), "也照在玩家的臉上");
            Assert.Greater(shelf.color.r, shelf.color.b * 1.4f, "書架的光是暖色");
            foreach (Light l in lights)
            {
                Assert.Greater(l.color.r, l.color.b, $"{l.name}：室內是暖色的燈");
                Assert.AreEqual(LightType.Spot == l.type || LightType.Point == l.type, true, l.name);
            }
            Assert.IsEmpty(_root.GetComponentsInChildren<MonoBehaviour>().Where(b => b.GetType().Name.Contains("Flicker")), "沒有會閃的燈");
        }

        static bool Reaches(Light l, Vector3 p)
        {
            Vector3 to = p - l.transform.position;
            if (to.magnitude > l.range) return false;
            if (l.type == LightType.Spot && Vector3.Angle(l.transform.forward, to) > l.innerSpotAngle / 2f + (l.spotAngle - l.innerSpotAngle) / 4f) return false;
            return true;
        }

        // ---- 9. 內容規則 ----

        static readonly string[] AlcoholWords =
        {
            "酒", "啤", "wine", "beer", "sake", "whisk", "alcohol", "liquor", "cocktail", "vodka", "brandy", "champagne", "bottle", "瓶", "高腳",
        };
        static readonly string[] ChildWords =
        {
            "兒童", "幼兒", "嬰兒", "子供", "子ども", "kid", "child", "baby", "toddler", "infant", "highchair", "high chair", "booster", "toy", "玩具",
        };
        static readonly string[] OtherWords = { "電視", "television", "monitor", "監視", "mirror", "鏡", "mannequin", "人台", "cigarette", "tobacco", "菸", "藥", "drug" };
        static readonly Regex BarWord = new Regex(@"(^|[^a-z])(bar|pub|izakaya)([^a-z]|$)", RegexOptions.IgnoreCase);

        [UnityTest]
        public IEnumerator Nothing_IsNamedAfterAlcoholChildrenMirrorsOrTobacco_AndThereAreNoCamerasOrText()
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
            Assert.Greater(names.Count, 150);
            foreach (string name in names)
            {
                string lower = name.ToLowerInvariant();
                foreach (string word in AlcoholWords) Assert.IsFalse(lower.Contains(word), $"「{name}」的名字跟酒有關（{word}）");
                foreach (string word in ChildWords) Assert.IsFalse(lower.Contains(word), $"「{name}」的名字跟兒童有關（{word}）");
                foreach (string word in OtherWords) Assert.IsFalse(lower.Contains(word), $"「{name}」的名字是不能有的東西（{word}）");
                Assert.IsFalse(BarWord.IsMatch(name), $"「{name}」的名字像酒吧");
            }
            Assert.IsEmpty(_root.GetComponentsInChildren<Camera>(true), "地點裡不能有鏡頭（監視器、鏡子）");
            Assert.IsEmpty(_root.GetComponentsInChildren<ReflectionProbe>(true).Where(p => p.mode != ReflectionProbeMode.Realtime || p.refreshMode != ReflectionProbeRefreshMode.ViaScripting), "反射探針只拍一次（沒有即時反射）");
            foreach (Component c in _root.GetComponentsInChildren<Component>(true))
            {
                if (c == null) continue;
                string type = c.GetType().Name;
                Assert.IsFalse(type.Contains("Text") || type.Contains("TMP") || type.Contains("Font"), $"{c.name} 上有文字元件 {type}：這裡不能有任何文字");
            }
        }

        // ---- 10. 效能、碰撞體 ----

        [UnityTest]
        public IEnumerator Budget_TwoShadowLights_AtMostTwelveRealtimeLights_RenderersTriangles_AndCollidersOnlyOnSolidsOrInteractables()
        {
            yield return null;
            Light[] lights = _root.GetComponentsInChildren<Light>(true);
            Light[] shadowed = lights.Where(l => l.shadows != LightShadows.None).ToArray();
            CollectionAssert.AreEquivalent(new[] { DepartmentStoreLighting.GiftMainLightName, DepartmentStoreLighting.BookMainLightName }, shadowed.Select(l => l.name), "會投影子的即時燈只有兩盞");
            Assert.LessOrEqual(shadowed.Length, S.MaxShadowedLights);
            Assert.LessOrEqual(lights.Length, S.MaxRealtimeLights, "即時燈太多：" + string.Join(", ", lights.Select(l => l.name)));
            Assert.AreEqual(1, _root.GetComponentsInChildren<ReflectionProbe>().Length, "一個反射探針");
            Assert.IsTrue(_root.GetComponentsInChildren<Behaviour>().Any(b => b.GetType().Name == "Volume"), "地點自己的後製 Volume");

            MeshRenderer[] renderers = _root.GetComponentsInChildren<MeshRenderer>();
            long triangles = renderers.Sum(r => (long)r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3);
            int casters = renderers.Count(r => r.shadowCastingMode != ShadowCastingMode.Off);
            Debug.Log($"百貨的禮品樓層：MeshRenderer {renderers.Length} 個（投影子的 {casters} 個）、三角形 {triangles}、即時燈 {lights.Length} 盞（投影子 {shadowed.Length} 盞）、" +
                      $"碰撞體 {_root.GetComponentsInChildren<Collider>().Length} 個、材質 {renderers.SelectMany(r => r.sharedMaterials).Distinct().Count()} 種");
            Assert.LessOrEqual(renderers.Length, S.MaxRenderers, "繪製的物件太多（裝飾零件要依材質合併）");
            Assert.LessOrEqual(triangles, S.MaxTriangles, "三角形太多");

            foreach (Collider c in _root.GetComponentsInChildren<Collider>())
            {
                bool interactable = c.GetComponentInParent<IInteractable>() != null;
                bool solid = c.transform.parent != null && c.transform.parent.name == DepartmentStoreLocation.SolidsGroupName;
                Assert.IsTrue(interactable || solid, $"{c.name} 的碰撞體不是互動物件也不是實心物件");
            }
            // 每件家具都有碰撞體（「可走範圍沒有穿過實心的東西」的檢查才有意義）
            Collider[] colliders = _root.GetComponentsInChildren<Collider>();
            foreach (S.Footprint f in S.Furniture)
            {
                Bounds area = new Bounds(new Vector3(f.CenterX, 1f, f.CenterZ), new Vector3(f.SizeX + 0.02f, 4f, f.SizeZ + 0.02f));
                Assert.IsTrue(colliders.Any(c => area.Contains(c.bounds.center) && c.bounds.max.y > 0.2f), $"{f.Name} 沒有碰撞體");
            }
        }

        // ---- 11. 還原環境光、釋放 ----

        /// <summary>
        /// 離開時還原：先建咖啡廳（記下它的環境光、霧），刪掉、建這裡（環境光變成這裡的）、刪掉這裡——環境光、霧回到咖啡廳的；
        /// 再建一次咖啡廳，和第一次一樣（進別的地點之後環境光和進來之前一樣）。
        /// </summary>
        [UnityTest]
        public IEnumerator Leaving_RestoresTheAmbientAndFog_AndTheNextLocationLooksLikeItself()
        {
            LocationTestUtil.DestroyAllLocations();
            yield return null;
            LocationRoot cafe = LocationTestUtil.BuildStandalone<CafeLocation>();
            yield return null;
            var before = Snapshot();
            Object.DestroyImmediate(cafe.gameObject);
            yield return null;
            LocationRoot store = LocationTestUtil.BuildStandalone<DepartmentStoreLocation>(definition: _definition);
            yield return null;
            var mine = Snapshot();
            Assert.AreNotEqual(before.sky, mine.sky, "這裡有自己的環境光");
            Assert.AreEqual(DepartmentStoreLighting.AmbientSky, mine.sky);
            Assert.IsFalse(mine.fog, "室內沒有霧");
            Object.DestroyImmediate(store.gameObject);
            yield return null;
            var after = Snapshot();
            Assert.AreEqual(before, after, "離開之後環境光、霧回到進來之前（咖啡廳）的樣子");
            LocationRoot cafe2 = LocationTestUtil.BuildStandalone<CafeLocation>();
            yield return null;
            Assert.AreEqual(before, Snapshot(), "再進咖啡廳，環境光和第一次一樣");
            Object.DestroyImmediate(cafe2.gameObject);
        }

        static (Color sky, Color equator, Color ground, AmbientMode mode, bool fog, Color fogColor, float fogStart, float fogEnd, Material skybox) Snapshot()
        {
            return (RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor, RenderSettings.ambientMode,
                RenderSettings.fog, RenderSettings.fogColor, RenderSettings.fogStartDistance, RenderSettings.fogEndDistance, RenderSettings.skybox);
        }

        [UnityTest]
        public IEnumerator RebuildingTwice_LeavesNoMaterialsTexturesOrMeshesBehind()
        {
            var owned = _root.GetComponentInChildren<ApartmentOwnedAssets>();
            Assert.IsNotNull(owned, "產生的材質、貼圖、網格要登記給 ApartmentOwnedAssets");
            Assert.Greater(owned.Count, 60);
            var mine = new List<Object>();
            foreach (Renderer r in _root.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material material in r.sharedMaterials)
                    if (material != null && !CarMeshes.IsShared(material)) mine.Add(material);
                var filter = r.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null && !CarMeshes.IsShared(filter.sharedMesh)) mine.Add(filter.sharedMesh);
            }
            List<string> names = mine.Select(o => o.name).ToList();
            Assert.Greater(mine.Count, 60);
            Object.Destroy(_root.gameObject);
            yield return null;
            yield return null;
            for (int i = 0; i < mine.Count; i++) Assert.IsTrue(mine[i] == null, $"{names[i]} 沒有跟著地點刪掉");

            int before = CountAssets();
            for (int i = 0; i < 2; i++)
            {
                LocationRoot root = LocationTestUtil.BuildStandalone<DepartmentStoreLocation>(definition: _definition);
                yield return null;
                Assert.IsTrue(root.IsBuilt);
                Assert.Greater(CountAssets(), before);
                Object.Destroy(root.gameObject);
                yield return null;
                yield return null;
            }
            int after = CountAssets();
            Assert.LessOrEqual(after, before, $"來回兩次之後，材質＋貼圖＋網格從 {before} 個變成 {after} 個：沒有刪乾淨");
        }

        static int CountAssets()
        {
            return Resources.FindObjectsOfTypeAll<Material>().Length + Resources.FindObjectsOfTypeAll<Texture2D>().Length + Resources.FindObjectsOfTypeAll<Mesh>().Length;
        }

        // ---- 12. 電扶梯、範圍 ----

        [UnityTest]
        public IEnumerator Escalator_StepsClimbSlowly_HideUnderTheComb_AndHaveNoColliders()
        {
            yield return null;
            var location = _root.GetComponent<DepartmentStoreLocation>();
            StationEscalator escalator = location.Escalator;
            Assert.IsNotNull(escalator);
            Assert.AreEqual(StationEscalator.Travel.Up, escalator.Direction);
            Assert.AreEqual(S.EscalatorSpeed, escalator.Speed, 1e-4f, "每秒 0.5 公尺（30 m/min）");
            Assert.Greater(escalator.StepCount, 20);
            double travelled = escalator.Travelled;
            yield return new WaitForSeconds(0.3f);
            Assert.Greater(escalator.Travelled, travelled, "踏板在動");
            Assert.AreEqual(escalator.HiddenFrom, escalator.Path.DistanceAt(S.EscalatorUpperCombZ), 1e-3f, "過了上端的梳齒板就藏起來");
            for (int i = 0; i < escalator.StepCount; i++)
            {
                Transform step = escalator.Step(i);
                Assert.Less(step.position.z, S.EscalatorUpperCombZ + 1e-3f + (escalator.IsStepShown(i) ? 0f : 1f), "看得到的踏板都在梳齒板以下");
                Assert.IsNull(step.GetComponent<Collider>(), "踏板沒有碰撞體");
                Assert.AreEqual(2, step.GetComponent<MeshRenderer>().sharedMaterials.Length, "踏板和黃色的警示線");
            }
            Transform group = Named(DepartmentStoreEscalator.GroupName);
            Assert.IsEmpty(group.GetComponentsInChildren<Collider>(), "電扶梯和井沒有碰撞體（不在可走範圍裡）");
            foreach (Renderer r in group.GetComponentsInChildren<Renderer>())
                Assert.LessOrEqual(r.bounds.min.z, 0.01f, $"{r.name}：電扶梯在南牆外");
        }

        [UnityTest]
        public IEnumerator EverythingInside_IsInsideTheFloor_AndOnlyTheEscalatorAndTheNextShopAreOutside()
        {
            yield return null;
            Bounds interior = S.InteriorBounds;
            Bounds envelope = interior;
            envelope.Expand(new Vector3(2f * S.WallThickness, 0.25f, 2f * S.WallThickness) + Vector3.one * 0.02f);
            Bounds withNextShop = envelope;
            withNextShop.Encapsulate(new Vector3(0f, 0f, S.Depth + S.NextShopRecess + 0.01f));
            foreach (Collider c in _root.GetComponentsInChildren<Collider>())
                Assert.IsTrue(Inside(withNextShop, c.bounds), $"{c.name} 的碰撞體 {c.bounds} 超出樓層（含牆）");
            interior.Expand(0.02f);
            foreach (SeatSpot seat in Seats()) Assert.IsTrue(interior.Contains(seat.transform.position), $"{seat.name} 在樓層裡");
            foreach (LocationSpawnPoint spawn in _root.Spawns) Assert.IsTrue(interior.Contains(spawn.Position + Vector3.up * 0.01f), $"出生點 {spawn.Id} 在樓層裡");
            foreach (PassengerSpot spot in _root.PassengerSpots) Assert.IsTrue(interior.Contains(spot.Position + Vector3.up * 0.01f));
            Transform inside = _root.transform.Find(DepartmentStoreLocation.InteriorGroupName);
            foreach (Light light in inside.GetComponentsInChildren<Light>())
            {
                // 禮品區挑高的天花板（3.45）底下的燈也算在樓層裡
                var tall = new Bounds(new Vector3(0f, S.GiftCofferHeight / 2f, S.Depth / 2f), new Vector3(S.Width, S.GiftCofferHeight, S.Depth));
                bool inRoom = tall.Contains(light.transform.position);
                bool inShaft = light.name == DepartmentStoreLighting.EscalatorLightName && light.transform.position.z < 0f;
                bool inNextShop = light.name == DepartmentStoreLighting.NextShopLightName && light.transform.position.z > S.Depth;
                Assert.IsTrue(inRoom || inShaft || inNextShop, $"燈 {light.name} {light.transform.position}");
            }
        }

        // ---- 小工具 ----

        static bool Inside(Bounds outer, Bounds inner) => outer.Contains(inner.min) && outer.Contains(inner.max);

        /// <summary>所有合併網格（Merged、Turned 群組）的頂點（世界座標），座位前緣下面的檢查用。</summary>
        Bounds[] MergedMeshVertices(out Vector3[] vertices)
        {
            var list = new List<Vector3>();
            var bounds = new List<Bounds>();
            foreach (MeshFilter f in _root.GetComponentsInChildren<MeshFilter>())
            {
                if (f.GetComponent<SeatSpot>() != null) continue;
                Matrix4x4 m = f.transform.localToWorldMatrix;
                foreach (Vector3 v in f.sharedMesh.vertices) list.Add(m.MultiplyPoint3x4(v));
                bounds.Add(f.GetComponent<Renderer>().bounds);
            }
            vertices = list.ToArray();
            return bounds.ToArray();
        }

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

        static bool AimableFrom(SeatSpot seat, HashSet<(int, int)> reachable, System.Func<Vector3, bool> canStand)
        {
            Vector3 point = seat.GetComponent<Collider>().bounds.center;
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
                    if (aimed != null && ReferenceEquals(aimed, seat)) return true;
                }
            }
            return false;
        }
    }
}
