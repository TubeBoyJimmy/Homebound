using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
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
using S = Homebound.Runtime.Locations.HillTrailSpec;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 山上的步道（地點 hill_trail）實際建出來之後：通過地點的共通檢查、可走範圍沒有穿過實心的東西、靜態的網格（含樹、草）沒有伸進可走範圍；
    /// 定義檔和 prefab 照合約；start、heroine_start（並肩）和三個活動點上她站的出生點；三個活動點（trail、lookout、pavilion）照合約、走得到、
    /// 路程不超過 60 公尺；每個座位對得到準心、站得起來、座面 0.46、膝蓋、桌下的淨空；「離開」看得到；她在場、其他座位坐滿時玩家照樣坐得下、站得起來；
    /// 便當的位置和兩個便當盒；臉的亮度（穩定、柔和、不是花臉）；離開時還原天空和環境光；遠景的電車很慢、會停車站；觀景台看城市不被樹擋住；
    /// 沒有酒、兒童、文字、鏡頭；效能的上限；來回建、刪不會留下材質、貼圖、網格。
    /// </summary>
    public class HillTrailPlayTests
    {
        const string Folder = "Assets/Homebound/Content/Locations/HillTrail/";

        LocationRoot _root;
        LocationDefinition _definition;
        /// <summary>測試自己建的假人、測試球、鏡頭：TearDown 只刪這些。</summary>
        readonly List<GameObject> _people = new List<GameObject>();
        readonly List<Object> _owned = new List<Object>();

        [UnitySetUp]
        public IEnumerator BuildHill()
        {
            _definition = LocationTestUtil.LoadAsset<LocationDefinition>(Folder + "HillTrail.asset");
            Assert.IsNotNull(_definition, "找不到山上的步道的定義檔 " + Folder + "HillTrail.asset");
            LocationTestUtil.ClearScene(); // 前一個測試留下的 Boot 場景（玩家、女主角）不能干擾檢查
            _root = LocationTestUtil.BuildStandalone<HillTrailLocation>(definition: _definition);
            yield return null;
            yield return new WaitForFixedUpdate();
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject person in _people)
                if (person != null) Object.DestroyImmediate(person);
            _people.Clear();
            foreach (Object o in _owned)
                if (o != null) Object.DestroyImmediate(o);
            _owned.Clear();
            LocationTestUtil.DestroyAllLocations();
            PassengerCrowd.DensityOverride = null;
        }

        static string Lines(IEnumerable<string> items) => string.Join("\n", items);

        SeatSpot[] Seats() => _root.GetComponentsInChildren<SeatSpot>();

        SeatSpot Seat(string name)
        {
            SeatSpot[] found = Seats().Where(s => s.name == name).ToArray();
            Assert.AreEqual(1, found.Length, $"名稱是 {name} 的 SeatSpot 要剛好一個");
            return found[0];
        }

        HillTrailLocation Hill => _root.GetComponent<HillTrailLocation>();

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
            List<string> fine = LocationAudit.FindWalkableInsideSolids(_root, 0.1f, 40);
            Assert.IsEmpty(fine, Lines(fine));
        }

        /// <summary>
        /// 直接看建出來的幾何（不靠規格）：合併網格（人造物、樹、草、地面）的每個三角形取頂點、邊的中點、重心，
        /// 高度在 0.2–1.9 公尺（膝蓋到頭）的點都不能落在可走範圍裡——不管有沒有碰撞體，玩家都不會穿過任何東西（同 ParkPlayTests）。
        /// 樹冠伸到步道上方的葉叢都在 2 公尺以上；空地上的草都低於 0.2 公尺。
        /// </summary>
        [UnityTest]
        public IEnumerator StaticGeometry_NeverPokesIntoTheWalkableArea_BetweenKneeAndHeadHeight()
        {
            yield return null;
            IWalkableArea walkable = _root.Walkable;
            var groups = new[] { HillTrailContext.StaticGroupName, HillTrailContext.NatureGroupName }
                .Select(n => _root.transform.Find(HillTrailLocation.HillGroupName + "/" + n)).ToArray();
            Assert.IsTrue(groups.All(g => g != null), "合併網格放在 HillTrail/Static、HillTrail/Nature 底下");
            var problems = new List<string>();
            int checkedPoints = 0;
            var samples = new Vector3[7];
            foreach (Transform group in groups)
            {
                foreach (MeshFilter filter in group.GetComponentsInChildren<MeshFilter>())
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
                        samples[0] = a; samples[1] = b; samples[2] = c;
                        samples[3] = (a + b) / 2f; samples[4] = (b + c) / 2f; samples[5] = (c + a) / 2f; samples[6] = (a + b + c) / 3f;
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
            }
            CollectionAssert.IsEmpty(problems, "這些網格伸進可以走的範圍（膝蓋到頭的高度）");
            Assert.Greater(checkedPoints, 20000, "檢查的點太少");
        }

        // ---- 2. 定義檔、prefab ----

        [UnityTest]
        public IEnumerator Definition_IsThePublicHillTrailWithPassengers_AndThePrefabCarriesTheShaderTemplates()
        {
            yield return null;
            Assert.AreEqual("hill_trail", _definition.id);
            Assert.AreEqual("山上的步道", _definition.displayName);
            Assert.AreEqual(LocationPrivacy.Public, _definition.privacy);
            Assert.IsTrue(_definition.hasPassengers, "山上有背景人物（很少）");
            CollectionAssert.IsEmpty(_definition.Validate());

            GameObject prefab = _definition.prefab;
            Assert.IsNotNull(prefab, "定義檔要指定 prefab");
            var prefabRoot = prefab.GetComponent<LocationRoot>();
            Assert.IsNotNull(prefabRoot, "prefab 的根物件要有 LocationRoot");
            Assert.AreSame(_definition, prefabRoot.Definition, "prefab 記得自己的定義檔");
            var builder = prefab.GetComponent<HillTrailLocation>();
            Assert.IsNotNull(builder, "prefab 的根物件要有山上的步道的建造器");
            Assert.AreEqual(1, prefab.GetComponents<LocationBuilder>().Length, "只有一個建造器");
            Assert.AreEqual(0, prefab.transform.childCount, "prefab 只有根物件，幾何在進入 Play Mode 時才建");
            Assert.IsNotNull(builder.NatureTemplate, "prefab 引用自然物的著色器的範本材質（建置出來的遊戲才帶著著色器）");
            Assert.IsNotNull(builder.SkyTemplate, "prefab 引用天空的著色器的範本材質");
            Assert.AreEqual(HillTrailMaterials.NatureShaderName, builder.NatureTemplate.shader.name);
            Assert.AreEqual(HillTrailMaterials.SkyShaderName, builder.SkyTemplate.shader.name);

            LocationTestUtil.DestroyAllLocations();
            yield return null;
            LocationRoot fromPrefab = Homebound.Runtime.GameRoot.CreateLocation(_definition);
            yield return null;
            Assert.IsTrue(fromPrefab.IsBuilt);
            Assert.AreEqual("hill_trail", fromPrefab.Id);
            Assert.AreEqual(S.Seats.Length, fromPrefab.GetComponentsInChildren<SeatSpot>().Length);
            Assert.AreEqual(3, ActivitySpot.All(fromPrefab.transform).Count);
        }

        // ---- 3. 出生點 ----

        [UnityTest]
        public IEnumerator Spawns_StartAndHeroineStartSideBySide_PlusHerSpotAtEachActivity_AllWalkableAndReachable()
        {
            yield return null;
            LocationSpawnPoint start = _root.FindSpawn(LocationRoot.DefaultSpawnId);
            Assert.IsNotNull(start, "要有 start");
            CollectionAssert.AreEqual(new[] { "start", "heroine_start", "heroine_trail", "heroine_pavilion", "heroine_lookout" }, _root.Spawns.Select(s => s.Id));
            LocationSpawnPoint heroine = _root.FindSpawn(S.HeroineStartSpawnId);
            Assert.AreSame(heroine, LocationSwitcher.HeroineSpotFor(_root), "換地點時她站在 heroine_start（第一個 heroine_*）");
            float apart = Vector3.Distance(start.Position, heroine.Position);
            Assert.That(apart, Is.InRange(0.7f, 0.9f), $"heroine_start 和 start 並肩（{apart:F2} m）");
            Assert.Greater(Vector3.Dot(start.Facing * Vector3.forward, heroine.Facing * Vector3.forward), 0.999f, "面向同一邊");
            Assert.Greater(Vector3.Dot(start.Facing * Vector3.forward, Vector3.forward), 0.999f, "start 面向步道（+Z，背對往下的階梯）");

            HashSet<(int, int)> reachable = Flood(p => _root.Walkable.Contains(p), start.Position);
            foreach (LocationSpawnPoint spawn in _root.Spawns)
            {
                Assert.IsTrue(_root.Walkable.Contains(spawn.Position), $"{spawn.Id} 在可走範圍內");
                Assert.IsTrue(Reaches(p => _root.Walkable.Contains(p), reachable, spawn.Position), $"從 start 走得到 {spawn.Id}");
            }
            foreach ((string id, Vector3 at) in new[] { (S.HeroineTrailSpawnId, S.TrailHeroineStand), (S.HeroinePavilionSpawnId, S.PavilionHeroineStand), (S.HeroineLookoutSpawnId, S.LookoutHeroineStand) })
                Assert.Less(Vector3.Distance(_root.FindSpawn(id).Position, at), 1e-3f, $"{id} 就是那個活動點上她站的位置");
        }

        // ---- 4. 活動點 ----

        /// <summary>
        /// 三個活動點（id 照 STORY-DATA 第 9 節）：都通過 <see cref="ActivitySpot.Validate"/>；兩個人的位置在可走範圍裡、從 start 走得到、
        /// 站的地方沒有東西（和道具、柱子不重疊）；坐著的活動（涼亭）兩個座位找得到、站的位置在座位旁邊；看的東西在前方；
        /// 拍照的鏡頭看得到她（中間沒有東西擋住）。從 start 走到每個活動點的最短路程不超過 60 公尺。
        /// </summary>
        [UnityTest]
        public IEnumerator ActivitySpots_AreTheThreeAgreedOnes_Valid_Reachable_AndWithinSixtyMeters()
        {
            yield return null;
            List<ActivitySpot> spots = ActivitySpot.All(_root.transform);
            CollectionAssert.AreEquivalent(new[] { "trail", "lookout", "pavilion" }, spots.Select(s => s.ActivityId));
            LocationSpawnPoint start = _root.FindSpawn(LocationRoot.DefaultSpawnId);
            Dictionary<(int, int), float> distances = PathDistances(p => _root.Walkable.Contains(p), start.Position);
            foreach (ActivitySpot spot in spots)
            {
                string who = spot.ActivityId;
                List<string> problems = spot.Validate();
                Assert.IsEmpty(problems, Lines(problems));
                foreach (Transform stand in new[] { spot.PlayerStand, spot.HeroineStand })
                {
                    Vector3 p = stand.position;
                    Assert.AreEqual(0f, p.y, 1e-4f, $"{who}：站的位置在地面上");
                    Assert.IsTrue(_root.Walkable.Contains(p), $"{who}：{stand.name} {p} 在可走範圍內");
                    Collider blocking = Physics.OverlapCapsule(p + Vector3.up * 0.3f, p + Vector3.up * 1.5f, 0.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                        .FirstOrDefault(c => c.transform.IsChildOf(_root.transform));
                    Assert.IsNull(blocking, $"{who}：{stand.name} 站的地方有 {blocking?.name}");
                    Assert.IsTrue(distances.TryGetValue(Cell(p), out float route) || NearestRoute(distances, p, out route), $"{who}：從 start 走不到 {stand.name}");
                    Assert.LessOrEqual(route, S.MaxRouteLength, $"{who}：從 start 走到 {stand.name} 要 {route:F1} m");
                    if (stand == spot.PlayerStand) Debug.Log($"山上的步道：從 start 走到 {who} 的最短路程 {route:F1} m");
                }
                Vector3 facing = spot.PlayerStand.forward;
                Assert.Greater(Vector3.Dot((spot.LookTarget.position - spot.PlayerStand.position).normalized, facing), 0.2f, $"{who}：看的東西在玩家的前方");
                Assert.GreaterOrEqual(spot.PhotoCamera.position.y, ActivitySpot.MinPhotoCameraHeight - 1e-3f);
                Assert.IsTrue(_root.Walkable.Contains(spot.PhotoCamera.position), $"{who}：拍照的人站得到鏡頭的位置");
                // 拍照的鏡頭看得到她（站的位置或座位上，胸口的高度）
                Vector3 chest = spot.IsSeated ? Seat(spot.HeroineSeatName).SitPosition + Vector3.up * (S.SeatSurfaceHeight + 0.45f) : spot.HeroineStand.position + Vector3.up * 1.25f;
                Vector3 toChest = chest - spot.PhotoCamera.position;
                Assert.Greater(Vector3.Dot(toChest.normalized, spot.PhotoCamera.forward), 0.97f, $"{who}：拍照的鏡頭對著她");
                bool blocked = Physics.Raycast(spot.PhotoCamera.position, toChest.normalized, out RaycastHit hit, toChest.magnitude - 0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                Assert.IsFalse(blocked, $"{who}：拍照的鏡頭和她之間有 {(blocked ? hit.collider.name : "")}");
            }
            ActivitySpot pavilion = spots.Single(s => s.ActivityId == "pavilion");
            Assert.IsTrue(pavilion.IsSeated, "涼亭吃便當是坐著的活動");
            Assert.AreEqual(S.PavilionPlayerSeatName, pavilion.PlayerSeatName);
            Assert.AreEqual(S.PavilionHeroineSeatName, pavilion.HeroineSeatName);
            Assert.Less(Vector3.Distance(Seat(S.PavilionPlayerSeatName).StandPosition, pavilion.PlayerStand.position), 1e-3f, "玩家站的位置就是玩家的座位站起來的地方");
            Assert.Less(Vector3.Distance(Seat(S.PavilionHeroineSeatName).SitPosition, pavilion.HeroineStand.position), 1.2f, "她站的位置在她的座位旁邊");
            ActivitySpot trail = spots.Single(s => s.ActivityId == "trail");
            Assert.IsFalse(trail.IsSeated, "爬步道是站著的活動（旁邊另外有讓她喘口氣的木椅）");
            Assert.Less(Vector3.Distance(Seat(S.TrailRestSeatName).SitPosition, trail.HeroineStand.position), 1.2f, "trail_rest_seat 在她旁邊");
            Assert.IsFalse(spots.Single(s => s.ActivityId == "lookout").IsSeated);
        }

        // ---- 5. 座位 ----

        [UnityTest]
        public IEnumerator EverySeat_CanBeAimedAt_StandsUp_AndHasTheContractHeightDepthKneesAndTableClearance()
        {
            yield return null;
            SeatSpot[] seats = Seats();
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
                Assert.AreEqual(TrainCarSpec.SeatSurfaceHeight, seat.SurfaceHeight, 1e-4f, label + " 的座面高");
                float depth = seat.transform.lossyScale.z;
                Assert.That(depth, Is.InRange(0.40f, 0.46f), label + " 的座墊深");
                float knees = Vector3.Dot(seat.HipsPoint - seat.SeatCenter, seat.FacingDirection) + 0.362f;
                Assert.GreaterOrEqual(knees, depth / 2f + 0.03f - 1e-4f, label + $"：膝蓋只在前緣前面 {knees - depth / 2f:F3} m");
                // 座墊前緣的下面沒有比前緣更突出的東西
                Vector3 edge = seat.SeatCenter + seat.FacingDirection * (depth / 2f + 0.02f);
                foreach (float sideways in new[] { -0.2f, 0f, 0.2f })
                {
                    Vector3 from = edge + seat.RightDirection * sideways;
                    from.y = seat.SurfaceHeight - 0.005f;
                    bool hit = Physics.Raycast(from, Vector3.down, out RaycastHit below, seat.SurfaceHeight - 0.02f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    Assert.IsFalse(hit, $"{label}：座墊前緣的下面有東西 {(hit ? below.collider.name : "")}");
                }
            }
            // 野外卓前的座位：腳放的地方（座墊前緣往前 0.5、左右各 0.2）從地面往上到座面上方 0.2 公尺之間沒有任何東西；再往上是桌子
            foreach (S.Seat spec in S.Seats.Where(s => s.Kind == S.SeatKind.Table))
            {
                SeatSpot seat = seats.Single(s => Vector3.Distance(s.SitPosition, spec.SitPosition) < 0.01f);
                Assert.AreEqual(spec.Name, seat.name);
                Vector3 front = seat.SeatCenter + seat.FacingDirection * (seat.transform.lossyScale.z / 2f);
                for (float f = 0.05f; f <= 0.5f; f += 0.15f)
                {
                    foreach (float sideways in new[] { -0.2f, 0f, 0.2f })
                    {
                        Vector3 p = front + seat.FacingDirection * f + seat.RightDirection * sideways;
                        Vector3 low = new Vector3(p.x, 0.02f, p.z), high = new Vector3(p.x, S.SeatSurfaceHeight + S.ThighClearance, p.z);
                        bool hit = Physics.Linecast(low, high, out RaycastHit what, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                        Assert.IsFalse(hit, $"{spec.Name}：座位前方 {f:F2} m、旁邊 {sideways} m 的地方（大腿、腳）有 {(hit ? what.collider.name : "")}");
                    }
                }
                Vector3 kneeArea = front + seat.FacingDirection * 0.05f;
                Assert.IsTrue(Physics.Raycast(new Vector3(kneeArea.x, S.SeatSurfaceHeight + 0.05f, kneeArea.z), Vector3.up, out RaycastHit table, 0.4f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), $"{spec.Name}：膝蓋的上方是桌子");
                Assert.GreaterOrEqual(table.point.y, S.SeatSurfaceHeight + S.ThighClearance - 1e-3f, $"{spec.Name}：桌子的下緣比座面高至少 0.20");
                Assert.IsTrue(table.collider.name.EndsWith(HillTrailPavilion.TableColliderSuffix), $"{spec.Name}：膝蓋的上方是 {table.collider.name}，不是桌子");
            }
        }

        // ---- 6. 「離開」 ----

        /// <summary>
        /// 流程會在 start 正後方 1.0 公尺、高 1.2 公尺放「離開」的按壓目標（1.4 × 2.4 × 0.4）。從 start 準心對得到；
        /// 從爬步道的活動點（10 公尺外）看過去沒有東西擋住（走近就按得到）；它也沒有蓋到任何座位、站著的人的位置。
        /// </summary>
        [UnityTest]
        public IEnumerator Exit_BehindStart_CanBeAimedAtFromStart_AndIsInPlainSightFromTheTrailSpot()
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
            Vector3 trailEye = S.TrailPlayerStand + Vector3.up * LocationAudit.EyeHeight;
            foreach (float offset in new[] { 0f, -0.45f, 0.45f })
            {
                Vector3 target = box.bounds.center + Vector3.right * offset;
                Assert.IsTrue(Physics.Raycast(trailEye, (target - trailEye).normalized, out RaycastHit hit, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
                Assert.AreSame(box, hit.collider, $"從爬步道的活動點看「離開」（偏 {offset} m），被 {hit.collider.name} 擋住");
            }
            List<string> inside = LocationAudit.FindWalkableInsideSolids(_root, 0.05f, 10);
            Assert.IsEmpty(inside, Lines(inside));
            Bounds grown = box.bounds;
            grown.Expand(0.1f);
            foreach (SeatSpot seat in Seats()) Assert.IsFalse(grown.Intersects(seat.GetComponent<Collider>().bounds), $"座位 {seat.SitPosition} 伸進「離開」的範圍");
            foreach (PassengerSpot spot in _root.PassengerSpots) Assert.IsFalse(grown.Contains(spot.Position + Vector3.up), "站著的人的位置在「離開」的範圍裡");
            foreach (Collider c in _root.GetComponentsInChildren<Collider>())
                if (c != box) Assert.IsFalse(grown.Intersects(c.bounds), $"{c.name} 伸進「離開」的範圍");
            Object.Destroy(exit.gameObject);
        }

        // ---- 7. 她在場、其他座位坐滿 ----

        /// <summary>
        /// 背景人物系統把人放進來時，只有活動的三個座位（trail_rest_seat、涼亭的兩個）留空；其他座位都可以坐；站著的人很少。
        /// </summary>
        [UnityTest]
        public IEnumerator OnlyTheActivitySeats_AreKeptFreeOfBackgroundPeople()
        {
            yield return null;
            var heroineSpots = _root.Spawns.Where(s => s.Id.StartsWith("heroine_")).Select(s => s.Position).ToList();
            SeatSpot[] reserved = Seats().Where(s => heroineSpots.Any(h => Vector3.Distance(s.SitPosition, h) < PassengerCrowd.HeroineClearance)).ToArray();
            CollectionAssert.AreEquivalent(new[] { S.TrailRestSeatName, S.PavilionHeroineSeatName, S.PavilionPlayerSeatName }, reserved.Select(s => s.name));
            Assert.That(_root.PassengerSpots.Count, Is.InRange(3, 6), "站著的人三到六個位置");
            Vector3 start = _root.FindSpawn(LocationRoot.DefaultSpawnId).Position;
            foreach (PassengerSpot spot in _root.PassengerSpots)
            {
                Assert.AreEqual(PassengerPose.Stand, spot.Pose);
                Assert.IsTrue(heroineSpots.All(h => Vector3.Distance(spot.Position, h) >= PassengerCrowd.HeroineClearance));
                Assert.GreaterOrEqual(Vector3.Distance(spot.Position, start), PassengerCrowd.PlayerStartClearance);
            }
        }

        /// <summary>
        /// 她站在 heroine_start（或涼亭的 heroine_pavilion）、其他座位都坐了人、站的位置都站了人的時候：
        /// 從 start 還走得到一個對得到 pavilion_seat_player 準心的位置，坐得下、也站得起來；她坐到自己的位子之後也一樣，
        /// 而且從玩家坐著的眼睛看得到她（隔著桌子，中間沒有東西）。用的是真的 SeatSpot.CanSit／CanLeave 和 PlayerSpace。
        /// </summary>
        [UnityTest]
        public IEnumerator WithHerAround_AndEveryOtherSeatTaken_ThePlayerCanStillReachSitAndLeaveThePavilionSeat()
        {
            yield return null;
            SeatSpot her = Seat(S.PavilionHeroineSeatName);
            SeatSpot player = Seat(S.PavilionPlayerSeatName);
            LocationSpawnPoint start = _root.FindSpawn(LocationRoot.DefaultSpawnId);
            foreach (SeatSpot seat in Seats())
            {
                if (seat == her || seat == player || seat.name == S.TrailRestSeatName) continue;
                SeatedPerson<PassengerPresence>("【自動測試】坐著的人", seat);
            }
            foreach (PassengerSpot spot in _root.PassengerSpots) StandingPerson<PassengerPresence>("【自動測試】站著的人", spot.Position);
            System.Func<Vector3, bool> canStand = p => _root.Walkable.Contains(p) && PlayerSpace.IsFree(p);
            foreach (string spawnId in new[] { S.HeroineStartSpawnId, S.HeroinePavilionSpawnId })
            {
                CharacterPresence heroine = StandingPerson<CharacterPresence>("【自動測試】她", _root.FindSpawn(spawnId).Position);
                Physics.SyncTransforms();
                yield return new WaitForFixedUpdate();
                Assert.IsTrue(canStand(start.Position) || spawnId == S.HeroineStartSpawnId && canStand(start.Position + Vector3.right * 0.3f), "start 附近沒有被人擋住");
                Vector3 from = canStand(start.Position) ? start.Position : start.Position + Vector3.right * 0.3f;
                HashSet<(int, int)> reachable = Flood(canStand, from);
                Assert.IsTrue(AimableFrom(player, reachable, canStand), $"她站在 {spawnId}、其他座位坐滿時，從 start 走得到的地方都對不到 pavilion_seat_player 的準心");
                Assert.IsTrue(player.CanSit(out string whyNot), $"她站在 {spawnId} 時不能坐 pavilion_seat_player：" + whyNot);
                Assert.IsTrue(player.CanLeave(out whyNot), $"她站在 {spawnId} 時從 pavilion_seat_player 站不起來：" + whyNot);
                Assert.IsTrue(Reaches(canStand, reachable, player.StandPosition), "站起來之後走得回 start");
                _people.Remove(heroine.gameObject);
                Object.DestroyImmediate(heroine.gameObject);
            }
            // 她坐到自己的位子上
            SeatedPerson<CharacterPresence>("【自動測試】她", her);
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();
            HashSet<(int, int)> reach = Flood(canStand, start.Position);
            Assert.IsTrue(AimableFrom(player, reach, canStand), "她坐著時對不到 pavilion_seat_player 的準心");
            Assert.IsTrue(player.CanSit(out string why), "她坐著時不能坐 pavilion_seat_player：" + why);
            Assert.IsTrue(player.CanLeave(out why), "她坐著時從 pavilion_seat_player 站不起來：" + why);
            Vector3 seatedEye = player.SitPosition + Vector3.up * FirstPersonController.SeatedEyeHeight;
            Vector3 herFace = her.HipsPoint;
            herFace.y = 1.1f;
            Assert.IsTrue(Physics.Linecast(seatedEye, herFace, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
            Assert.IsNotNull(hit.collider.GetComponentInParent<CharacterPresence>(), $"從 pavilion_seat_player 坐著看她，被 {hit.collider.name} 擋住");
        }

        // ---- 8. 便當 ----

        [UnityTest]
        public IEnumerator Bentos_TwoEmptySpotsOnTheTable_InFrontOfEachSeat_AndTwoOpenBoxesInAHiddenGroup()
        {
            yield return null;
            SeatSpot her = Seat(S.PavilionHeroineSeatName), player = Seat(S.PavilionPlayerSeatName);
            Collider table = _root.GetComponentsInChildren<Collider>().Single(c => c.name == S.DateTable.Name + HillTrailPavilion.TableColliderSuffix);
            foreach ((string name, SeatSpot seat) in new[] { (S.BentoSpotHeroineName, her), (S.BentoSpotPlayerName, player) })
            {
                Transform[] found = _root.GetComponentsInChildren<Transform>(true).Where(t => t.name == name).ToArray();
                Assert.AreEqual(1, found.Length, name + " 剛好一個");
                Transform spot = found[0];
                Assert.AreEqual(1, spot.GetComponents<Component>().Length, name + " 是空的 Transform");
                Assert.AreEqual(S.TableHeight, spot.position.y, 0.01f, name + " 在桌面上");
                Assert.IsTrue(table.bounds.min.x < spot.position.x && spot.position.x < table.bounds.max.x && table.bounds.min.z < spot.position.z && spot.position.z < table.bounds.max.z, name + " 在桌子上");
                Assert.Greater(Vector3.Dot(spot.forward, Flat(seat.SitPosition - spot.position).normalized), 0.95f, name + " 的 forward 朝向吃的人");
                Assert.Less(Vector3.Distance(Flat(spot.position), Flat(seat.SitPosition)), 0.6f, name + " 在那個人的面前");
            }
            HillTrailLocation hill = Hill;
            Assert.IsNotNull(hill.Bentos);
            Assert.AreEqual(S.BentoGroupName, hill.Bentos.name);
            Assert.IsFalse(hill.Bentos.activeSelf, "便當一開始收起來（流程會打開）");
            foreach (string box in new[] { S.BentoBoxHeroineName, S.BentoBoxPlayerName })
            {
                Transform t = hill.Bentos.transform.Find(box);
                Assert.IsNotNull(t, box);
                Assert.IsNotNull(t.GetComponent<MeshRenderer>(), box + " 有模型");
                Assert.Greater(t.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3, 100, box + " 不是一個方塊（有盒子、飯和菜）");
            }
            Assert.Less(Vector3.Distance(hill.Bentos.transform.Find(S.BentoBoxHeroineName).position, hill.BentoSpotHeroine.position), 1e-3f, "她的便當已經擺在她的位置上");
            hill.ShowBentos(true);
            Assert.IsTrue(hill.Bentos.activeInHierarchy);
            hill.ShowBentos(false);
            Assert.IsFalse(hill.Bentos.activeInHierarchy);

            // 她在兩人桌坐下（「在涼亭吃便當」）：便當自己出現；站起來就收掉（2026-12-10 實機試玩：台詞說打開便當，桌上是空的）
            her.OnSeated();
            yield return null;
            yield return null;
            Assert.IsTrue(hill.Bentos.activeInHierarchy, "她坐下之後桌上有便當");
            her.OnLeft();
            yield return null;
            yield return null;
            Assert.IsFalse(hill.Bentos.activeInHierarchy, "她站起來之後便當收掉了");
            // 只有你坐下（她不在）：沒有便當
            player.OnSeated();
            yield return null;
            yield return null;
            Assert.IsFalse(hill.Bentos.activeInHierarchy, "只有你坐著的時候桌上沒有便當");
            player.OnLeft();
        }

        // ---- 9. 內容規則：名稱、文字、鏡頭 ----

        static readonly string[] AlcoholWords =
        {
            "酒", "啤", "wine", "beer", "sake", "whisk", "alcohol", "liquor", "cocktail", "vodka", "brandy", "champagne", "bottle", "瓶", "高腳",
        };
        static readonly string[] ChildWords =
        {
            "兒童", "子ども", "子供", "幼兒", "遊具", "溜滑梯", "鞦韆", "playground", "swing", "slide", "kid", "child", "toy", "玩具",
        };
        static readonly Regex BarWord = new Regex(@"(^|[^a-z])(bar|pub|izakaya)([^a-z]|$)", RegexOptions.IgnoreCase);

        [UnityTest]
        public IEnumerator Nothing_IsNamedAfterAlcoholOrChildren_AndThereAreNoCamerasOrText()
        {
            yield return null;
            Hill.ShowBentos(true);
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
                foreach (string word in AlcoholWords) Assert.IsFalse(lower.Contains(word), $"「{name}」的名字跟酒有關（{word}）");
                foreach (string word in ChildWords) Assert.IsFalse(lower.Contains(word), $"「{name}」的名字跟兒童有關（{word}）");
                Assert.IsFalse(BarWord.IsMatch(name), $"「{name}」的名字像酒吧");
            }
            Assert.IsEmpty(_root.GetComponentsInChildren<Camera>(true), "地點裡不能有鏡頭（監視器、鏡子）");
            foreach (Component c in _root.GetComponentsInChildren<Component>(true))
            {
                if (c == null) continue;
                string type = c.GetType().Name;
                Assert.IsFalse(type.Contains("Text") || type.Contains("TMP"), $"{c.name} 上有文字元件 {type}：山上的步道沒有任何文字");
            }
        }

        // ---- 10. 效能、碰撞體 ----

        [UnityTest]
        public IEnumerator Budget_OnlyTheSunCastsShadows_FewRealtimeLights_AndWithinTheVenueLimits()
        {
            yield return null;
            Light[] lights = _root.GetComponentsInChildren<Light>(true);
            Light[] shadowed = lights.Where(l => l.shadows != LightShadows.None).ToArray();
            Assert.LessOrEqual(shadowed.Length, S.MaxShadowedLights, "會投影子的即時燈最多兩盞");
            CollectionAssert.AreEqual(new[] { HillTrailLighting.SunName }, shadowed.Select(l => l.name), "會投影子的只有太陽");
            Assert.AreEqual(LightType.Directional, shadowed[0].type);
            Assert.LessOrEqual(lights.Length, S.MaxRealtimeLights, $"即時燈 {lights.Length} 盞（上限 {S.MaxRealtimeLights}）：" + string.Join(", ", lights.Select(l => l.name)));
            Assert.AreSame(shadowed[0], RenderSettings.sun, "太陽是主光源");
            Assert.IsTrue(RenderSettings.fog, "空氣透視的霧");
            Assert.AreEqual(1, _root.GetComponentsInChildren<ReflectionProbe>().Length, "一個反射探針");
            Assert.IsTrue(_root.GetComponentsInChildren<Behaviour>().Any(b => b.GetType().Name == "Volume"), "地點自己的後製 Volume");

            MeshRenderer[] renderers = _root.GetComponentsInChildren<MeshRenderer>(true);
            int triangles = renderers.Sum(r => r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3);
            int casters = renderers.Count(r => r.shadowCastingMode != ShadowCastingMode.Off);
            float ms = Hill.LastBuildMilliseconds;
            Debug.Log($"山上的步道：MeshRenderer {renderers.Length} 個（投影子的 {casters} 個）、三角形 {triangles}、即時燈 {lights.Length} 盞（投影子 {shadowed.Length} 盞）、" +
                      $"碰撞體 {_root.GetComponentsInChildren<Collider>().Length} 個、建造 {ms:F0} ms");
            Assert.LessOrEqual(renderers.Length, S.MaxRenderers, $"繪製的物件 {renderers.Length} 個（上限 {S.MaxRenderers}）");
            Assert.LessOrEqual(triangles, S.MaxTriangles, $"三角形 {triangles} 個（上限 {S.MaxTriangles}）");
        }

        /// <summary>碰撞體只有兩種：可以互動的東西（座位），或 Solids 底下的實心物件（裝飾品、樹葉、草都沒有碰撞體）。</summary>
        [UnityTest]
        public IEnumerator Colliders_AreOnlyOnSolidsOrInteractables_AndTheSolidThingsHaveThem()
        {
            yield return null;
            Collider[] colliders = _root.GetComponentsInChildren<Collider>(true);
            foreach (Collider c in colliders)
            {
                bool interactable = c.GetComponentInParent<IInteractable>() != null;
                bool solid = c.transform.parent != null && c.transform.parent.name == HillTrailContext.SolidsGroupName;
                Assert.IsTrue(interactable || solid, $"{c.name} 的碰撞體不是互動物件也不是實心物件");
            }
            Assert.AreEqual(6, colliders.Count(c => c.name == HillTrailPavilion.PostName), "涼亭的六根柱子");
            Assert.AreEqual(3, colliders.Count(c => c.name == HillTrailLookout.RailingName), "觀景台的欄杆（前、左、右）");
            Assert.AreEqual(1, colliders.Count(c => c.name == HillTrailLookout.DiscName), "方位盤");
            Assert.AreEqual(2, colliders.Count(c => c.name == HillTrailFurniture.SignpostName), "兩支路標");
            Assert.AreEqual(2, colliders.Count(c => c.name.EndsWith(HillTrailPavilion.TableColliderSuffix)), "兩張野外卓的桌板");
            Assert.AreEqual(8, colliders.Count(c => c.name.EndsWith(HillTrailPavilion.TableLegColliderSuffix)), "兩張野外卓的桌腳");
            Assert.AreEqual(4, colliders.Count(c => c.name.EndsWith(HillTrailPavilion.BenchColliderSuffix)), "野外卓兩側的長椅");
            Assert.GreaterOrEqual(colliders.Count(c => c.name == HillTrailPlanting.TrunkName), HillTrailPlanting.NearTrees.Length, "步道旁的樹的樹幹");
            Collider rail = colliders.Where(c => c.name == HillTrailLookout.RailingName).OrderByDescending(c => c.bounds.max.z).First();
            Assert.AreEqual(S.RailingHeight, rail.bounds.max.y, 0.02f, "欄杆高 1.1 公尺");
        }

        // ---- 11. 釋放、還原 ----

        [UnityTest]
        public IEnumerator RebuildingTwice_LeavesNoMaterialsTexturesOrMeshesBehind()
        {
            HillTrailLocation hill = Hill;
            List<Object> generated = hill.GeneratedAssets.ToList();
            Assert.Greater(generated.Count, 40, "產生的材質、貼圖、網格要登記起來");
            var mine = new List<Object>();
            foreach (Renderer r in _root.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material material in r.sharedMaterials)
                    if (material != null && !CarMeshes.IsShared(material)) mine.Add(material);
                var filter = r.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null && !CarMeshes.IsShared(filter.sharedMesh)) mine.Add(filter.sharedMesh);
            }
            foreach (Object o in mine) Assert.IsTrue(generated.Contains(o), $"{o.name} 不是地點登記的東西（刪地點時不會一起刪）");
            List<string> names = generated.Select(o => o.name).ToList();
            Object.Destroy(_root.gameObject);
            yield return null;
            yield return null;
            for (int i = 0; i < generated.Count; i++) Assert.IsTrue(generated[i] == null, $"{names[i]} 沒有跟著地點刪掉");

            int before = CountAssets();
            for (int i = 0; i < 2; i++)
            {
                LocationRoot root = LocationTestUtil.BuildStandalone<HillTrailLocation>(definition: _definition);
                yield return null;
                Assert.IsTrue(root.IsBuilt);
                Assert.Greater(CountAssets(), before, "建好的地點有自己的材質、貼圖、網格");
                Object.Destroy(root.gameObject);
                yield return null;
                yield return null;
            }
            int after = CountAssets();
            Assert.LessOrEqual(after, before, $"來回兩次之後，材質＋貼圖＋網格從 {before} 個變成 {after} 個：東西沒有刪乾淨");
        }

        static int CountAssets() => Resources.FindObjectsOfTypeAll<Material>().Length + Resources.FindObjectsOfTypeAll<Texture2D>().Length + Resources.FindObjectsOfTypeAll<Mesh>().Length;

        /// <summary>
        /// 離開時還原天空和環境光：進來之前（公園）的霧、環境光、太陽、天空盒，刪掉山上的步道之後完全一樣；進別的地點之後也和第一次進那個地點一樣。
        /// </summary>
        [UnityTest]
        public IEnumerator Leaving_RestoresTheSkyAmbientAndFog_ToWhatTheyWereBefore()
        {
            LocationTestUtil.DestroyAllLocations();
            yield return null;
            var park = LocationTestUtil.LoadAsset<LocationDefinition>("Assets/Homebound/Content/Locations/Park/Park.asset");
            Assert.IsNotNull(park);
            LocationRoot parkRoot = LocationTestUtil.BuildStandalone<ParkLocation>(definition: park);
            yield return null;
            string parkSettings = DescribeRenderSettings();
            Object.DestroyImmediate(parkRoot.gameObject);
            yield return null;
            string between = DescribeRenderSettings();
            LocationRoot hill = LocationTestUtil.BuildStandalone<HillTrailLocation>(definition: _definition);
            yield return null;
            Assert.AreNotEqual(between, DescribeRenderSettings(), "山上的步道有自己的天空、霧、環境光");
            Assert.AreEqual(AmbientMode.Trilight, RenderSettings.ambientMode);
            Object.DestroyImmediate(hill.gameObject);
            yield return null;
            Assert.AreEqual(between, DescribeRenderSettings(), "刪掉山上的步道之後，全域的設定和進來之前一模一樣");
            LocationRoot parkAgain = LocationTestUtil.BuildStandalone<ParkLocation>(definition: park);
            yield return null;
            Assert.AreEqual(parkSettings, DescribeRenderSettings(), "再進公園，環境光、霧和第一次一樣");
            Object.DestroyImmediate(parkAgain.gameObject);
        }

        static string DescribeRenderSettings() =>
            $"fog={RenderSettings.fog} {RenderSettings.fogMode} {RenderSettings.fogColor} d={RenderSettings.fogDensity} {RenderSettings.fogStartDistance}-{RenderSettings.fogEndDistance} " +
            $"ambient={RenderSettings.ambientMode} {RenderSettings.ambientSkyColor} {RenderSettings.ambientEquatorColor} {RenderSettings.ambientGroundColor} x{RenderSettings.ambientIntensity} " +
            $"skybox={(RenderSettings.skybox != null ? RenderSettings.skybox.name : "null")} sun={(RenderSettings.sun != null ? RenderSettings.sun.name : "null")} " +
            $"reflection={RenderSettings.defaultReflectionMode} {RenderSettings.reflectionIntensity}";

        // ---- 12. 遠景的電車、風 ----

        /// <summary>
        /// 遠景的電車：四列都在高架橋上（軌道面的高度、離中心線不到 1.5 公尺），從觀景台看每秒移動不到 2 度（很慢）；
        /// 會在車站停 <see cref="HillTrailSpec.TrainDwell"/> 秒；跑完一趟在端頭停一下（看不到）。風的擺動也很慢（主要的週期 4 秒以上）。
        /// </summary>
        [UnityTest]
        public IEnumerator DistantTrains_RunSlowlyOnTheViaduct_StopAtTheStation_AndTheWindIsSlow()
        {
            yield return null;
            HillTrailWind wind = Hill.Wind;
            Assert.IsNotNull(wind);
            Assert.IsNotNull(wind.Train);
            Assert.AreEqual(4, wind.Train.Trains.Count);
            Vector3 eye = S.PanoramaEye;
            float worst = 0f;
            int visible = 0;
            for (float t = 0f; t < HillTrailTrain.Period; t += 7.3f)
            {
                for (int k = 0; k < 4; k++)
                {
                    if (!HillTrailTrain.PoseAt(k, t, out Vector3 p0, out Quaternion r0)) continue;
                    visible++;
                    Assert.AreEqual(S.PlainY + S.ViaductHeight, p0.y, 1e-3f, "在軌道面上");
                    // 車頭和車尾都在高架橋上：離中心線不到 1.5 公尺（兩條軌道各偏 0.7）、沿線的位置在橋的兩端之間
                    Vector3 mid = (S.RailwayFrom + S.RailwayTo) / 2f;
                    foreach (Vector3 end in new[] { p0, p0 - (r0 * Vector3.forward) * HillTrailTrain.TrainLength })
                    {
                        Vector3 rel = Flat(end - mid);
                        float along = Vector3.Dot(rel, S.RailwayDirection);
                        float across = (rel - along * S.RailwayDirection).magnitude;
                        Assert.Less(across, 1.5f, "在高架橋上（中心線旁的軌道）");
                        Assert.LessOrEqual(Mathf.Abs(along), HillTrailPanorama.ViaductLength / 2f, $"第 {k} 列在 {t:F0} 秒跑出高架橋的端頭");
                    }
                    if (!HillTrailTrain.PoseAt(k, t + 1f, out Vector3 p1, out _)) continue;
                    worst = Mathf.Max(worst, Vector3.Angle(p0 - eye, p1 - eye));
                }
            }
            Debug.Log($"山上的步道：遠景的電車從觀景台看每秒最多移動 {worst:F2} 度");
            Assert.Less(worst, 2f, "電車從觀景台看每秒最多移動 2 度");
            Assert.Greater(visible, 40);
            // 第一列：往右的那一趟在車站停 20 秒（頭停在月台的正中間往前半列）
            float stopTime = HillTrailTrain.FirstStopTime;
            Assert.IsTrue(HillTrailTrain.PoseAt(0, stopTime, out Vector3 a, out _));
            Assert.IsTrue(HillTrailTrain.PoseAt(0, stopTime + S.TrainDwell - 3f, out Vector3 b, out _));
            Assert.Less(Vector3.Distance(a, b), 0.01f, "停在車站");
            Vector3 station = S.RailwayPoint(S.StationAlong);
            Assert.Less(Vector3.Distance(Flat(a - HillTrailTrain.TrainLength / 2f * S.RailwayDirection), Flat(station)), 2f, "停的位置：整列在月台的中間");
            wind.Advance(stopTime);
            Assert.IsTrue(wind.Train.Trains[0].gameObject.activeSelf);
            Assert.Less(Vector3.Distance(wind.Train.Trains[0].position, a), 0.01f, "電車的物件放在算出來的位置");
            // 端頭：看不到
            bool hiddenSomewhere = false;
            for (float t = 0f; t < HillTrailTrain.Period && !hiddenSomewhere; t += 1f) hiddenSomewhere = !HillTrailTrain.PoseAt(0, t, out _, out _);
            Assert.IsTrue(hiddenSomewhere, "跑完一趟在端頭停一下（看不到）");
            // 風：每種會動的材質，主要的擺動週期 4 秒以上、幅度不到 15 公分
            foreach (Renderer r in _root.GetComponentsInChildren<Renderer>())
            {
                Material m = r.sharedMaterial;
                if (m == null || m.shader == null || m.shader.name != HillTrailMaterials.NatureShaderName || m.GetFloat("_Mode") > 1.5f) continue;
                Assert.LessOrEqual(m.GetFloat("_WindSpeed"), 2f * Mathf.PI / 4f + 1e-3f, $"{m.name} 擺得太快");
                Assert.LessOrEqual(m.GetFloat("_WindStrength"), 0.15f, $"{m.name} 擺得太大");
                Assert.LessOrEqual(m.GetFloat("_Flutter"), 0.02f, $"{m.name} 細微的晃動太大");
            }
        }

        /// <summary>自然物的著色器有移動向量（風在頂點著色器裡，時間累積的抗鋸齒、放大要知道上一幀在哪裡）。</summary>
        [UnityTest]
        public IEnumerator NatureShader_HasMotionVectorsShadowCasterDepthAndDepthNormalsPasses()
        {
            yield return null;
            Shader shader = Shader.Find(HillTrailMaterials.NatureShaderName);
            Assert.IsNotNull(shader);
            Assert.IsTrue(shader.isSupported);
            foreach (string mode in new[] { "UniversalForward", "ShadowCaster", "DepthOnly", "DepthNormals", "MotionVectors" })
            {
                bool found = false;
                // Unity 會把一部分 LightMode 的值存成大寫（SHADOWCASTER、MOTIONVECTORS）
                for (int i = 0; i < shader.passCount; i++)
                    if (string.Equals(shader.FindPassTagValue(i, new ShaderTagId("LightMode")).name, mode, System.StringComparison.OrdinalIgnoreCase)) found = true;
                Assert.IsTrue(found, $"Homebound/Hill Nature 要有 {mode} pass");
            }
            foreach (MeshRenderer r in _root.GetComponentsInChildren<MeshRenderer>())
                if (r.sharedMaterial != null && r.sharedMaterial.shader == shader && r.sharedMaterial.GetFloat("_Mode") < 1.5f)
                    Assert.AreEqual(MotionVectorGenerationMode.Object, r.motionVectorGenerationMode, $"{r.name} 每幀都要畫移動向量（風在頂點著色器裡）");
        }

        // ---- 13. 觀景台的景 ----

        /// <summary>
        /// 這個去處最重要的畫面：從觀景台的兩個位置（眼睛 1.6 公尺）看城市——車站、電車線上的幾點、城市的十幾個點，中間沒有樹、灌木、人造物擋住
        /// （合併網格暫時加上 MeshCollider 來打線；芒草很細、本來就在前面，不算）。
        /// </summary>
        [UnityTest]
        public IEnumerator Lookout_ViewOfTheCityAndTheRailway_IsNotBlockedByTreesOrStructures()
        {
            yield return null;
            var added = new List<MeshCollider>();
            foreach (MeshFilter filter in _root.GetComponentsInChildren<MeshFilter>())
            {
                Material m = filter.GetComponent<MeshRenderer>().sharedMaterial;
                if (m == null || m.name.StartsWith("HillGrass") || m.name.StartsWith("HillGround") || filter.transform.parent.name == HillTrailContext.PanoramaGroupName) continue;
                if (filter.transform.parent.name != HillTrailContext.StaticGroupName && filter.transform.parent.name != HillTrailContext.NatureGroupName) continue;
                MeshCollider collider = filter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = filter.sharedMesh;
                added.Add(collider);
            }
            Physics.SyncTransforms();
            try
            {
                // 電車線：車站和從左前方 45 度到右前方 44 度的那一段（再往兩側是斜坡上的樹，當景框，本來就會擋住）；城市：左右 45 度內、三個距離
                var targets = new List<Vector3> { S.RailwayPoint(S.StationAlong) + Vector3.up };
                for (float t = 0.42f; t <= 0.621f; t += 0.04f) targets.Add(S.RailwayPoint(t) + Vector3.up);
                for (float angle = -45f; angle <= 40f; angle += 8.5f)
                    foreach (float distance in new[] { 420f, 700f, 1000f })
                        targets.Add(S.PanoramaEye + new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad), 0f, Mathf.Cos(angle * Mathf.Deg2Rad)) * distance - Vector3.up * (S.PanoramaEye.y - S.PlainY - 2f));
                int rays = 0;
                var blockedBy = new List<string>();
                foreach (Vector3 stand in new[] { S.LookoutPlayerStand, S.LookoutHeroineStand })
                {
                    Vector3 eye = stand + Vector3.up * 1.6f;
                    foreach (Vector3 target in targets)
                    {
                        rays++;
                        if (!Physics.Linecast(eye, target, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                        float angle = Mathf.Atan2(target.x - eye.x, target.z - eye.z) * Mathf.Rad2Deg;
                        blockedBy.Add($"從 {stand} 看 {target:F0}（{angle:F0} 度），被 {hit.collider.name} 擋住（{hit.point:F1}）");
                    }
                }
                Assert.Greater(rays, 50);
                CollectionAssert.IsEmpty(blockedBy, "從觀景台看城市、電車線被擋住");
            }
            finally
            {
                foreach (MeshCollider collider in added) Object.DestroyImmediate(collider);
            }
        }

        // ---- 14. 臉的亮度 ----

        /// <summary>
        /// 活動點上她的臉（膚色的測試球：半徑 0.1 m、sRGB (224, 172, 150)、標準 Lit）從玩家的眼睛看過去：
        /// 亮的一半平均亮度在 <see cref="FaceLitMin"/>–<see cref="FaceLitMax"/>（樹蔭下不太暗、太陽下不過曝），紅 ÷ 藍 ≥ 0.75（不會藍成一片）；
        /// 球面上相鄰像素的亮度差（花臉的程度）平均 &lt; <see cref="FaceBlotchMax"/>；風在動的時候，相鄰兩幀 &lt; 1、一秒內 &lt; 6（穩定，不閃）。
        /// 亮度是 sRGB 的 Rec.709 加權（0–255），960 × 540、後製打開（和遊戲的鏡頭一樣；同 AquariumPlayTests 的量法）。
        /// </summary>
        [UnityTest]
        public IEnumerator FacesAtTheActivities_AreLitSoftlyAndSteadily_NotTooDarkInTheShade_NorBlotchy()
        {
            yield return null;
            Camera camera = MeasureCamera();
            HillTrailWind wind = Hill.Wind;
            wind.Advance(40f);
            yield return WarmUp(camera);
            (string what, Vector3 eye, Vector3 face)[] cases =
            {
                ("爬步道", S.TrailPlayerStand + Vector3.up * 1.6f, S.TrailHeroineStand + Vector3.up * 1.47f),
                ("觀景台", S.LookoutPlayerStand + Vector3.up * 1.6f, S.LookoutHeroineStand + Vector3.up * 1.47f),
                ("涼亭", Seat(S.PavilionPlayerSeatName).SitPosition + Vector3.up * 1.2f,
                    Seat(S.PavilionHeroineSeatName).SitPosition + Vector3.up * (S.SeatSurfaceHeight + 0.70f)),
            };
            foreach ((string _, Vector3 _, Vector3 face) in cases) SkinSphere(face);
            var report = new List<string>();
            foreach ((string what, Vector3 eye, Vector3 face) in cases)
            {
                float worstFrame = 0f, worstSecond = 0f, minLit = float.MaxValue, maxLit = 0f, worstBlotch = 0f, minRedOverBlue = float.MaxValue;
                foreach (float t in new[] { 40f, 61.7f, 93.3f })
                {
                    wind.Advance(t);
                    (float lit0, float rb, float blotch) = MeasureSphere(camera, eye, face);
                    wind.Advance(t + 1f / 90f);
                    float lit1 = MeasureSphere(camera, eye, face).lit;
                    wind.Advance(t + 1f);
                    float lit2 = MeasureSphere(camera, eye, face).lit;
                    worstFrame = Mathf.Max(worstFrame, Mathf.Abs(lit1 - lit0));
                    worstSecond = Mathf.Max(worstSecond, Mathf.Abs(lit2 - lit0));
                    minLit = Mathf.Min(minLit, lit0);
                    maxLit = Mathf.Max(maxLit, lit0);
                    worstBlotch = Mathf.Max(worstBlotch, blotch);
                    minRedOverBlue = Mathf.Min(minRedOverBlue, rb);
                }
                report.Add($"{what}：亮的一半 {minLit:F1}–{maxLit:F1}、紅÷藍 {minRedOverBlue:F2}、花臉 {worstBlotch:F2}、一幀 {worstFrame:F2}、一秒 {worstSecond:F2}");
                Assert.That(minLit, Is.GreaterThanOrEqualTo(FaceLitMin), $"{what}：她的臉太暗（亮的一半 {minLit:F1}）");
                Assert.That(maxLit, Is.LessThanOrEqualTo(FaceLitMax), $"{what}：她的臉過曝（亮的一半 {maxLit:F1}）");
                Assert.GreaterOrEqual(minRedOverBlue, 0.75f, $"{what}：臉藍成一片（紅÷藍 {minRedOverBlue:F2}）");
                Assert.Less(worstBlotch, FaceBlotchMax, $"{what}：臉上的光斑太碎（花臉 {worstBlotch:F2}）");
                Assert.Less(worstFrame, 1f, $"{what}：相鄰兩幀的亮度差 {worstFrame:F2}");
                Assert.Less(worstSecond, 6f, $"{what}：一秒內的亮度差 {worstSecond:F2}");
            }
            Debug.Log("山上的步道的臉的亮度：" + string.Join("；", report));
        }

        /// <summary>
        /// 臉（測試球亮的一半）的亮度下限、上限；球面上相鄰像素平均的亮度差的上限（花臉）。
        /// 2026-12-10 量到的：爬步道（樹蔭）108.8、涼亭（屋簷下）117.1、觀景台（直射的陽光）201.5；花臉 0.22–0.40。
        /// 下限 100：比水族館約會座位的下限（110）低一點，樹蔭下的臉比太陽下暗是自然的，但不能再暗。
        /// </summary>
        const float FaceLitMin = 100f;
        const float FaceLitMax = 225f;
        const float FaceBlotchMax = 1.5f;

        // ---- 15. 需要她的模型（專案副本沒有：標成未執行，在主專案跑）----

        /// <summary>
        /// 她坐在 pavilion_seat_heroine（野外卓的長椅）和 trail_rest_seat（圓木長椅）上（真的模型、真的坐姿；同 RestaurantPlayTests）：
        /// 兩邊膝蓋在座墊前緣前面、腳放在地上；小腿、腳沒有插進桌腳、長椅；涼亭那一張，膝蓋和大腿在桌板的下緣下面。
        /// 涼亭：從 pavilion_seat_player 坐著的眼睛看得到她的頭、她的頭在涼亭的補光的範圍裡。
        /// </summary>
        [UnityTest]
        public IEnumerator HerSeatedPose_FitsThePicnicBenchAndTheLogBench_NeedsHerModel()
        {
            LocationTestUtil.DestroyAllLocations();
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.FindIncludingInactive(CharacterIds.Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            GameRoot game = Object.FindAnyObjectByType<GameRoot>();
            Assert.IsNotNull(game, "Boot 場景沒有 GameRoot");
            if (game.Commute != null) game.Commute.AutoEventsEnabled = false; // 只看她坐下來的樣子，不讓事件跳出來
            Assert.IsTrue(game.Locations.TryEnter(_definition, LocationRoot.DefaultSpawnId, out string why), "進不了山上的步道：" + why);
            deadline = Time.realtimeSinceStartup + 10f;
            yield return null;
            while (game.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            LocationRoot location = game.Locations.Current;
            Assert.AreEqual(S.LocationId, location.Id);
            CharacterActor heroine = CharacterActor.Find(CharacterIds.Heroine);
            Assert.IsNotNull(heroine, "她在山上的步道（heroine_start）");
            if (heroine.IsPlaceholder) Assert.Ignore("沒有女主角的模型（膠囊不會坐）：在有模型的主專案跑");

            var report = new List<string>();
            foreach (string seatName in new[] { S.PavilionHeroineSeatName, S.TrailRestSeatName })
            {
                SeatSpot seat = location.GetComponentsInChildren<SeatSpot>().Single(s => s.name == seatName);
                bool atTable = seatName == S.PavilionHeroineSeatName;
                heroine.Body.SitOn(seat, animate: false);
                for (int i = 0; i < 5; i++) yield return null;
                Physics.SyncTransforms();
                Animator animator = heroine.Body.Animator;
                float depth = seat.transform.lossyScale.z;
                foreach ((HumanBodyBones hip, HumanBodyBones knee, HumanBodyBones foot, HumanBodyBones toes) in new[]
                {
                    (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes),
                    (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, HumanBodyBones.RightToes),
                })
                {
                    Vector3 h = animator.GetBoneTransform(hip).position;
                    Vector3 k = animator.GetBoneTransform(knee).position;
                    Vector3 f = animator.GetBoneTransform(foot).position;
                    Transform toeBone = animator.GetBoneTransform(toes);
                    Vector3 t = toeBone != null ? toeBone.position : f + seat.FacingDirection * 0.1f;
                    float kneeAhead = Vector3.Dot(k - seat.SeatCenter, seat.FacingDirection) - depth / 2f;
                    report.Add($"{seatName} {knee}：膝蓋高 {k.y:F3}、在前緣前面 {kneeAhead:F3}；大腿中段高 {((h + k) / 2f).y:F3}；腳踝 {f:F3}、腳尖 {t:F3}");
                    if (atTable)
                    {
                        Assert.Less(k.y + 0.05f, S.TableUnderside, $"{knee} 的膝蓋（{k.y:F3}）頂到桌板的下緣（{S.TableUnderside:F3}）");
                        Assert.Less(((h + k) / 2f).y + 0.06f, S.TableUnderside, "大腿頂到桌板的下緣");
                    }
                    Assert.GreaterOrEqual(kneeAhead, 0.02f, $"{seatName}：{knee} 的膝蓋只在座墊前緣前面 {kneeAhead:F3} m（小腿會穿進長椅）");
                    Assert.That(f.y, Is.InRange(-0.03f, 0.20f), $"{seatName}：{foot} 的腳踝高 {f.y:F3}（腳要放在地上）");
                    // 小腿、腳沒有插進桌腳、長椅
                    foreach (Collider c in Physics.OverlapCapsule(k, f, 0.035f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                        .Concat(Physics.OverlapSphere(t, 0.03f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)))
                    {
                        if (!c.transform.IsChildOf(location.transform)) continue;
                        Assert.Fail($"{seatName}：{knee}／{foot}：小腿或腳插進 {c.name}");
                    }
                }
                if (atTable)
                {
                    SeatSpot mine = location.GetComponentsInChildren<SeatSpot>().Single(s => s.name == S.PavilionPlayerSeatName);
                    Vector3 head = animator.GetBoneTransform(HumanBodyBones.Head).position;
                    Vector3 eye = mine.SitPosition + Vector3.up * FirstPersonController.SeatedEyeHeight;
                    foreach (RaycastHit hit in Physics.RaycastAll(eye, (head - eye).normalized, Vector3.Distance(eye, head) - 0.15f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        Assert.IsFalse(hit.collider.transform.IsChildOf(location.transform), $"從 pavilion_seat_player 坐著看她的頭，被 {hit.collider.name} 擋住");
                    Light fill = location.GetComponentsInChildren<Light>().Single(l => l.name == HillTrailLighting.PavilionFillName);
                    float toFill = Vector3.Distance(fill.transform.position, head);
                    report.Add($"她的頭 {head:F3}：離涼亭的補光 {toFill:F2} m（範圍 {fill.range:F1}）");
                    Assert.Less(toFill, fill.range * 0.8f, "她的頭在涼亭的補光的範圍裡");
                }
                heroine.Body.StandUp(animate: false);
                for (int i = 0; i < 3; i++) yield return null;
            }
            Debug.Log("山上的步道・她坐下來：" + string.Join("；", report));
        }

        // ---- 量亮度的小工具（同 AquariumPlayTests） ----

        void SkinSphere(Vector3 center)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "【自動測試】膚色的測試球";
            _people.Add(go);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.position = center;
            go.transform.localScale = Vector3.one * 0.2f;
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "【自動測試】膚色" };
            material.SetColor("_BaseColor", new Color32(224, 172, 150, 255));
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            _owned.Add(material);
        }

        Camera MeasureCamera()
        {
            var go = new GameObject("【自動測試】量亮度的鏡頭");
            _people.Add(go);
            Camera camera = go.AddComponent<Camera>();
            camera.enabled = false;
            camera.fieldOfView = 60f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 1500f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = _root.CameraBackground;
            System.Type type = System.Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            Assert.IsNotNull(type, "找不到 URP 的 UniversalAdditionalCameraData");
            Component data = go.GetComponent(type) ?? go.AddComponent(type);
            type.GetProperty("renderPostProcessing").SetValue(data, true);
            return camera;
        }

        static IEnumerator WarmUp(Camera camera)
        {
            for (int i = 0; i < 300; i++)
            {
                Render(camera, new Vector3(0f, 1.6f, 1f), new Vector3(0f, 1.4f, 12f), 64, 36);
                Render(camera, new Vector3(-0.75f, 1.6f, 48.3f), new Vector3(-0.75f, 0.9f, 60f), 64, 36);
                yield return null;
                if (i >= 3 && !ShadersCompiling()) yield break;
            }
            Assume.That(!ShadersCompiling(), "著色器還在編譯（Library 是新的），這次不量");
        }

        static bool ShadersCompiling()
        {
#if UNITY_EDITOR
            return UnityEditor.ShaderUtil.anythingCompiling;
#else
            return false;
#endif
        }

        const int MeasureWidth = 960, MeasureHeight = 540;

        static Color32[] Render(Camera camera, Vector3 eye, Vector3 target, int width = MeasureWidth, int height = MeasureHeight)
        {
            camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye, Vector3.up));
            camera.aspect = (float)width / height;
            RenderTexture rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture previous = RenderTexture.active;
            try
            {
                var request = new RenderPipeline.StandardRequest { destination = rt };
                if (RenderPipeline.SupportsRenderRequest(camera, request)) RenderPipeline.SubmitRenderRequest(camera, request);
                else
                {
                    camera.targetTexture = rt;
                    camera.Render();
                    camera.targetTexture = null;
                }
                RenderTexture.active = rt;
                var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                texture.Apply();
                Color32[] pixels = texture.GetPixels32();
                Object.DestroyImmediate(texture);
                return pixels;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        static float Luma(Color32 p) => 0.2126f * p.r + 0.7152f * p.g + 0.0722f * p.b;

        /// <summary>
        /// 從 eye 看 sphere（半徑 0.1 m）：球上的像素裡比較亮的那一半的平均亮度、紅 ÷ 藍；
        /// 花臉的程度：球的裡面（離輪廓 3 像素以上）每個像素和上下左右四個的平均差多少，取平均。
        /// </summary>
        static (float lit, float redOverBlue, float blotch) MeasureSphere(Camera camera, Vector3 eye, Vector3 sphere)
        {
            Color32[] pixels = Render(camera, eye, sphere);
            var inside = new bool[MeasureWidth * MeasureHeight];
            var hits = new List<Color32>();
            for (int y = 0; y < MeasureHeight; y++)
            {
                for (int x = 0; x < MeasureWidth; x++)
                {
                    Ray ray = camera.ViewportPointToRay(new Vector3((x + 0.5f) / MeasureWidth, (y + 0.5f) / MeasureHeight, 0f));
                    Vector3 oc = ray.origin - sphere;
                    float b = Vector3.Dot(oc, ray.direction);
                    float disc = b * b - (oc.sqrMagnitude - 0.01f);
                    if (disc < 0f || -b - Mathf.Sqrt(disc) < 0f) continue;
                    inside[y * MeasureWidth + x] = true;
                    hits.Add(pixels[y * MeasureWidth + x]);
                }
            }
            Assert.Greater(hits.Count, 1000, "畫面裡看得到測試球");
            List<Color32> lit = hits.OrderByDescending(Luma).Take(hits.Count / 2).ToList();
            float red = (float)lit.Average(p => (double)p.r), blue = (float)lit.Average(p => (double)p.b);
            double sum = 0;
            int count = 0;
            for (int y = 3; y < MeasureHeight - 3; y++)
            {
                for (int x = 3; x < MeasureWidth - 3; x++)
                {
                    int i = y * MeasureWidth + x;
                    if (!inside[i] || !inside[i - 3] || !inside[i + 3] || !inside[i - 3 * MeasureWidth] || !inside[i + 3 * MeasureWidth]) continue;
                    float around = (Luma(pixels[i - 1]) + Luma(pixels[i + 1]) + Luma(pixels[i - MeasureWidth]) + Luma(pixels[i + MeasureWidth])) / 4f;
                    sum += Mathf.Abs(Luma(pixels[i]) - around);
                    count++;
                }
            }
            return ((float)lit.Average(p => (double)Luma(p)), red / Mathf.Max(blue, 1e-3f), count > 0 ? (float)(sum / count) : 0f);
        }

        // ---- 小工具（同 ParkPlayTests） ----

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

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

        /// <summary>從 start 到每個走得到的格點的最短路程（公尺）：八個方向的格子上的 Dijkstra（斜的一步 √2 格）。</summary>
        static Dictionary<(int, int), float> PathDistances(System.Func<Vector3, bool> canStand, Vector3 start)
        {
            var distance = new Dictionary<(int, int), float>();
            var open = new SortedSet<(float d, int x, int z)>();
            (int sx, int sz) = Cell(start);
            distance[(sx, sz)] = 0f;
            open.Add((0f, sx, sz));
            var steps = new[] { (1, 0, 1f), (-1, 0, 1f), (0, 1, 1f), (0, -1, 1f), (1, 1, 1.41421f), (1, -1, 1.41421f), (-1, 1, 1.41421f), (-1, -1, 1.41421f) };
            while (open.Count > 0)
            {
                (float d, int x, int z) = open.Min;
                open.Remove(open.Min);
                if (distance.TryGetValue((x, z), out float known) && d > known + 1e-5f) continue;
                foreach ((int dx, int dz, float cost) in steps)
                {
                    (int, int) next = (x + dx, z + dz);
                    if (!canStand(Point(next))) continue;
                    if (dx != 0 && dz != 0 && (!canStand(Point((x + dx, z))) || !canStand(Point((x, z + dz))))) continue;
                    float nd = d + cost * GridStep;
                    if (distance.TryGetValue(next, out float old) && old <= nd) continue;
                    distance[next] = nd;
                    open.Add((nd, next.Item1, next.Item2));
                }
            }
            return distance;
        }

        static bool NearestRoute(Dictionary<(int, int), float> distances, Vector3 p, out float route)
        {
            route = float.PositiveInfinity;
            (int cx, int cz) = Cell(p);
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                    if (distances.TryGetValue((cx + dx, cz + dz), out float d)) route = Mathf.Min(route, d);
            return !float.IsPositiveInfinity(route);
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
    }
}
