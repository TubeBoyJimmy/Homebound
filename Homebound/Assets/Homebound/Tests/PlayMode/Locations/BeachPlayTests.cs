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
using Homebound.Runtime.Characters;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Player;
using S = Homebound.Runtime.Locations.BeachSpec;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 海邊（地點 beach）實際建出來之後：共通檢查、可走範圍沒有穿過實心的東西、靜態的網格沒有伸進可走範圍；定義檔和 prefab；start、heroine_start；
    /// 三個活動點（boardwalk、sunset、shells：Validate、位置、走得到、路程不超過 60 公尺、看夕陽看得到太陽沉進海裡、貝殼是獨立的物件）；
    /// 每個座位；「離開」；她和背景人物都在時照樣走得到；名稱、文字、鏡頭；預算；建刪兩次不留東西；離開時還原環境光；
    /// 看夕陽的臉的亮度（膚色的測試球）；海浪慢慢動、不閃。
    /// 這個副本沒有她的模型：她站在欄杆邊時臉上的光、逆光的剪影好不好看，要在主專案用她的模型看。
    /// </summary>
    public class BeachPlayTests
    {
        const string Folder = "Assets/Homebound/Content/Locations/Beach/";

        LocationRoot _root;
        LocationDefinition _definition;
        readonly List<GameObject> _people = new List<GameObject>();
        readonly List<Material> _testMaterials = new List<Material>();
        Camera _measureCamera;

        [UnitySetUp]
        public IEnumerator BuildBeach()
        {
            _definition = LocationTestUtil.LoadAsset<LocationDefinition>(Folder + "Beach.asset");
            Assert.IsNotNull(_definition, "找不到海邊的定義檔 " + Folder + "Beach.asset");
            LocationTestUtil.ClearScene();
            _root = LocationTestUtil.BuildStandalone<BeachLocation>(definition: _definition);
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
            foreach (Material m in _testMaterials)
                if (m != null) Object.DestroyImmediate(m);
            _testMaterials.Clear();
            if (_measureCamera != null) Object.DestroyImmediate(_measureCamera.gameObject);
            LocationTestUtil.DestroyAllLocations();
        }

        static string Lines(IEnumerable<string> items) => string.Join("\n", items);

        BeachLocation Beach => _root.GetComponent<BeachLocation>();
        SeatSpot[] Seats() => _root.GetComponentsInChildren<SeatSpot>();
        ActivitySpot Activity(string id)
        {
            ActivitySpot spot = ActivitySpot.Find(_root.transform, id);
            Assert.IsNotNull(spot, "找不到活動點 " + id);
            return spot;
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
            List<string> fine = LocationAudit.FindWalkableInsideSolids(_root, 0.1f, 40);
            Assert.IsEmpty(fine, Lines(fine));
        }

        /// <summary>
        /// 直接看建出來的幾何（不靠規格）：合併網格的每個三角形取頂點、邊的中點、重心，高度在 0.2–1.9 公尺（膝蓋到頭）的點，
        /// 都不能落在可走範圍裡——芒草的葉子、欄杆、長椅、樹，都不會被玩家穿過去（同公園）。
        /// </summary>
        [UnityTest]
        public IEnumerator StaticGeometry_NeverPokesIntoTheWalkableArea_BetweenKneeAndHeadHeight()
        {
            yield return null;
            IWalkableArea walkable = _root.Walkable;
            Transform statics = _root.transform.Find(BeachLocation.BeachGroupName + "/" + BeachContext.StaticGroupName);
            Assert.IsNotNull(statics, "合併網格放在 Beach/Static 底下");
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
                    samples[0] = a; samples[1] = b; samples[2] = c;
                    samples[3] = (a + b) / 2f; samples[4] = (b + c) / 2f; samples[5] = (c + a) / 2f;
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

        // ---- 2. 定義檔、prefab ----

        [UnityTest]
        public IEnumerator Definition_IsThePublicBeachWithPassengers_AndThePrefabCarriesTheShaderTemplates()
        {
            yield return null;
            Assert.AreEqual("beach", _definition.id);
            Assert.AreEqual("海邊", _definition.displayName);
            Assert.AreEqual(LocationPrivacy.Public, _definition.privacy);
            Assert.IsTrue(_definition.hasPassengers, "海邊有背景人物");
            CollectionAssert.IsEmpty(_definition.Validate());

            GameObject prefab = _definition.prefab;
            Assert.IsNotNull(prefab, "定義檔要指定 prefab");
            var prefabRoot = prefab.GetComponent<LocationRoot>();
            Assert.IsNotNull(prefabRoot, "prefab 的根物件要有 LocationRoot");
            Assert.AreSame(_definition, prefabRoot.Definition, "prefab 記得自己的定義檔");
            var builder = prefab.GetComponent<BeachLocation>();
            Assert.IsNotNull(builder, "prefab 的根物件要有海邊的建造器");
            Assert.AreEqual(1, prefab.GetComponents<LocationBuilder>().Length);
            Assert.AreEqual(0, prefab.transform.childCount, "prefab 只有根物件，幾何在進入 Play Mode 時才建");
            // 建置出來的遊戲一定帶著兩個著色器：定義檔 → prefab → 範本材質 → 著色器
            Assert.IsNotNull(builder.SkyTemplate, "天空的範本材質");
            Assert.IsNotNull(builder.SeaTemplate, "海的範本材質");
            Assert.AreEqual(BeachMaterials.SkyShaderName, builder.SkyTemplate.shader.name);
            Assert.AreEqual(BeachMaterials.SeaShaderName, builder.SeaTemplate.shader.name);

            LocationTestUtil.DestroyAllLocations();
            yield return null;
            LocationRoot fromPrefab = Homebound.Runtime.GameRoot.CreateLocation(_definition);
            yield return null;
            Assert.IsTrue(fromPrefab.IsBuilt);
            Assert.AreEqual("beach", fromPrefab.Id);
            Assert.AreEqual(S.Seats.Length, fromPrefab.GetComponentsInChildren<SeatSpot>().Length);
            Assert.AreEqual(3, ActivitySpot.All(fromPrefab.transform).Count);
            Assert.IsNotNull(fromPrefab.FindSpawn(S.HeroineStartSpawnId));
        }

        // ---- 3. 出生點 ----

        [UnityTest]
        public IEnumerator StartAndHeroineStart_StandSideBySideOnTheEntryPath_FacingTheSea()
        {
            yield return null;
            LocationSpawnPoint start = _root.FindSpawn(LocationRoot.DefaultSpawnId);
            LocationSpawnPoint heroine = _root.FindSpawn(S.HeroineStartSpawnId);
            Assert.IsNotNull(start);
            Assert.IsNotNull(heroine);
            Assert.AreEqual(2, _root.Spawns.Count, "只有 start 和 heroine_start");
            Assert.AreSame(heroine, LocationSwitcher.HeroineSpotFor(_root), "換地點時她站在 heroine_start");
            Assert.IsTrue(_root.Walkable.Contains(start.Position));
            Assert.IsTrue(_root.Walkable.Contains(heroine.Position));
            float apart = Vector3.Distance(start.Position, heroine.Position);
            Assert.That(apart, Is.InRange(0.7f, 0.9f), $"並肩，相距 {apart:F2}");
            Assert.Greater(Vector3.Dot(start.Facing * Vector3.forward, heroine.Facing * Vector3.forward), 0.999f, "面向同一邊");
            Assert.Greater(Vector3.Dot(start.Facing * Vector3.forward, Vector3.forward), 0.999f, "面向海（+Z）");
            // 從 start 往前看：看得到海（眼睛往前 60 公尺的那一條線，前面沒有實心的東西擋住欄杆以上）
            Vector3 eye = start.Position + Vector3.up * LocationAudit.EyeHeight;
            Assert.IsFalse(Physics.Raycast(eye, Vector3.forward, 60f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), "從 start 往海看被擋住");
        }

        // ---- 4. 活動點 ----

        [UnityTest]
        public IEnumerator Activities_AreTheThreeAgreedIds_PassValidate_StandOnTheWalkableArea_AndAreWithinSixtyMeters()
        {
            yield return null;
            List<ActivitySpot> all = ActivitySpot.All(_root.transform);
            CollectionAssert.AreEqual(new[] { "boardwalk", "sunset", "shells" }, all.Select(a => a.ActivityId), "STORY-DATA.md 第 9 節的 id");
            CollectionAssert.AreEqual(new[] { "步道散步", "看夕陽", "撿貝殼" }, all.Select(a => a.DisplayName));
            CollectionAssert.AreEqual(all, Beach.Activities);
            Vector3 start = _root.FindSpawn(LocationRoot.DefaultSpawnId).Position;
            Dictionary<(int, int), float> distance = Distances(p => _root.Walkable.Contains(p), start);
            Transform shells = Beach.ShellsGroup;
            foreach (ActivitySpot spot in all)
            {
                List<string> problems = spot.Validate();
                Assert.IsEmpty(problems, Lines(problems));
                Assert.IsFalse(spot.IsSeated, spot.ActivityId + " 是站著的活動");
                foreach (Transform stand in new[] { spot.PlayerStand, spot.HeroineStand })
                {
                    string label = $"{spot.ActivityId} 的 {stand.name} {stand.position:F2}";
                    Assert.IsTrue(_root.Walkable.Contains(stand.position), label + " 不在可走範圍裡");
                    Assert.AreEqual(0f, stand.position.y, 1e-4f);
                    // 站的地方沒有實心的東西、也沒有貝殼
                    Collider[] hits = Physics.OverlapCapsule(stand.position + Vector3.up * 0.25f, stand.position + Vector3.up * 1.6f, 0.2f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    Assert.IsEmpty(hits.Where(h => h.transform.IsChildOf(_root.transform)).Select(h => h.name), label + " 和東西重疊");
                    foreach (Transform shell in shells)
                        Assert.GreaterOrEqual(Vector3.Distance(Flat(shell.position), stand.position), 0.3f, $"{label} 踩在 {shell.name} 上");
                    Assert.IsTrue(distance.TryGetValue(Cell(stand.position, 0.1f), out float meters), label + " 從 start 走不到");
                    Assert.LessOrEqual(meters, S.MaxPathToActivity, $"{label}：從 start 走 {meters:F1} 公尺");
                    if (stand == spot.PlayerStand) Debug.Log($"海邊：start 到 {spot.ActivityId} 走 {meters:F1} 公尺");
                }
                // 拍照的鏡頭看得到她（中間沒有實心的東西）
                Vector3 chest = new Vector3(spot.HeroineStand.position.x, 1.25f, spot.HeroineStand.position.z);
                Assert.IsFalse(Physics.Linecast(spot.PhotoCamera.position, chest, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                    $"{spot.ActivityId} 的拍照鏡頭看她被 {hit.collider?.name} 擋住");
                // 兩個人面向看的東西（水平方向差不到 35 度）
                foreach (Transform stand in new[] { spot.PlayerStand, spot.HeroineStand })
                {
                    Vector3 to = Flat(spot.LookTarget.position - stand.position);
                    Assert.Less(Vector3.Angle(stand.forward, to), 35f, $"{spot.ActivityId} 的 {stand.name} 沒有面向看的東西");
                }
            }
        }

        /// <summary>
        /// 看夕陽：兩個人在展望台的前欄杆邊、面向太陽；從兩個人的眼睛往太陽看沒有東西擋住；
        /// 算一張圖：太陽的圓盤是畫面最亮的地方，太陽正下方的海平線是亮的海（不是岬角、船、陸地的剪影）——太陽會沉進海裡。
        /// </summary>
        [UnityTest]
        public IEnumerator Sunset_FacesTheSunAtTheRailing_AndTheSunSinksIntoOpenSea()
        {
            yield return null;
            ActivitySpot spot = Activity(S.SunsetActivityId);
            BeachTimeOfDay time = Beach.TimeOfDay;
            Vector3 sun = time.SunDirection;
            Vector3 mid = (spot.PlayerStand.position + spot.HeroineStand.position) / 2f + Vector3.up * 1.45f;
            Assert.Less(Vector3.Angle(spot.LookTarget.position - mid, sun), 0.5f, "LookTarget 在太陽的方向");
            Collider[] rails = _root.GetComponentsInChildren<Collider>().Where(c => c.name == BeachPromenade.RailingName).ToArray();
            foreach (Transform stand in new[] { spot.PlayerStand, spot.HeroineStand })
            {
                Vector3 eye = stand.position + Vector3.up * LocationAudit.EyeHeight;
                Assert.IsFalse(Physics.Raycast(eye, sun, 500f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), "往太陽看被擋住");
                // 前面就是欄杆（手靠得到）
                Vector3 front = stand.position + Vector3.up * 0.9f;
                Assert.IsTrue(Physics.Raycast(front, Flat(sun).normalized, out RaycastHit hit, 0.8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                    "欄杆不在 0.8 公尺內");
                Assert.Contains(hit.collider, rails);
            }
            // 算一張圖：太陽、太陽下面的海平線
            Camera camera = MeasureCamera();
            Beach.Waves.Advance(12f);
            yield return WarmUp(camera);
            Vector3 eye0 = spot.PlayerStand.position + Vector3.up * LocationAudit.EyeHeight;
            Color32[] pixels = Render(camera, eye0, eye0 + sun * 100f);
            Vector3 sunPixel = camera.WorldToViewportPoint(eye0 + sun * 500f);
            float sunLuma = MaxLumaNear(pixels, sunPixel, 6);
            float brightest = pixels.Max(Luma);
            Vector3 below = BeachTimeOfDay.Direction(time.SunAzimuth, -0.3f);
            Vector3 horizonPixel = camera.WorldToViewportPoint(eye0 + below * 500f);
            float horizonLuma = MeanLumaNear(pixels, horizonPixel, 3);
            Debug.Log($"海邊：太陽 {sunLuma:F0}（整張最亮 {brightest:F0}）、太陽正下方的海平線 {horizonLuma:F0}");
            Assert.GreaterOrEqual(sunLuma, 250f, "太陽的圓盤是亮的");
            Assert.GreaterOrEqual(sunLuma, brightest - 3f, "太陽是畫面最亮的地方");
            Assert.GreaterOrEqual(horizonLuma, 150f, "太陽正下方的海平線是亮的海（沒有岬角、船擋住）");
        }

        [UnityTest]
        public IEnumerator Shells_AreNineSeparateNamedObjects_InOneGroup_OnTheSand()
        {
            yield return null;
            Transform group = Beach.ShellsGroup;
            Assert.IsNotNull(group);
            Assert.AreEqual(S.ShellsGroupName, group.name);
            Assert.AreEqual(S.Shells.Length, group.childCount, "每個貝殼一個物件");
            ActivitySpot spot = Activity(S.ShellsActivityId);
            foreach (S.Shell spec in S.Shells)
            {
                Transform shell = group.Find(spec.Name);
                Assert.IsNotNull(shell, "找不到 " + spec.Name);
                var info = shell.GetComponent<BeachShell>();
                Assert.IsNotNull(info, spec.Name + " 要有 BeachShell");
                Assert.AreEqual(spec.Kind, info.Kind);
                Assert.AreEqual(spec.DisplayName, info.DisplayName);
                Assert.IsNotNull(shell.GetComponent<MeshRenderer>(), spec.Name + " 要看得到");
                Assert.IsNull(shell.GetComponentInChildren<Collider>(), spec.Name + " 還不能撿：沒有碰撞體");
                float ground = S.GroundHeight(shell.position.x, shell.position.z);
                Assert.AreEqual(ground, shell.position.y, 0.02f, spec.Name + " 放在沙上");
                Bounds b = shell.GetComponent<MeshRenderer>().bounds;
                Assert.That(Mathf.Max(b.size.x, b.size.z), Is.InRange(spec.Size * 0.4f, spec.Size * 1.6f), spec.Name + " 的大小");
                Assert.Less(Vector3.Distance(Flat(shell.position), Flat(spot.LookTarget.position)), 0.6f, spec.Name + " 在兩個人看的地方");
            }
        }

        // ---- 5. 座位 ----

        [UnityTest]
        public IEnumerator EverySeat_CanBeAimedAt_StandsUp_AndHasTheContractHeightAndDepth()
        {
            yield return null;
            SeatSpot[] seats = Seats();
            Assert.AreEqual(S.Seats.Length, seats.Length);
            HashSet<(int, int)> reachable = Flood(p => _root.Walkable.Contains(p), _root.FindSpawn(LocationRoot.DefaultSpawnId).Position);
            foreach (SeatSpot seat in seats)
            {
                string label = $"{seat.name} {seat.SitPosition:F2}";
                Assert.AreEqual(S.SeatObjectName, seat.name);
                Assert.IsNotNull(seat.GetComponent<Collider>(), label + " 要有碰撞體");
                Assert.IsTrue(_root.Walkable.Contains(seat.StandPosition), label + " 站起來的位置不在可走範圍內");
                Assert.IsTrue(Reaches(p => _root.Walkable.Contains(p), reachable, seat.StandPosition), label + " 站起來之後走不回 start");
                Assert.IsTrue(LocationAudit.CanAimAt(_root.Walkable, seat), label + " 對不到準心");
                Assert.IsTrue(seat.CanSit(out string reason), label + " 不能坐：" + reason);
                Assert.AreEqual(TrainCarSpec.SeatSurfaceHeight, seat.SurfaceHeight, 1e-4f, label + " 的座面高");
                float depth = seat.transform.lossyScale.z;
                Assert.That(depth, Is.InRange(0.40f, 0.46f), label + " 的座墊深");
                float knees = Vector3.Dot(seat.HipsPoint - seat.SeatCenter, seat.FacingDirection) + 0.362f;
                Assert.GreaterOrEqual(knees, depth / 2f + 0.03f - 1e-4f, label + " 膝蓋的規則");
                Vector3 edge = seat.SeatCenter + seat.FacingDirection * (depth / 2f + 0.02f);
                foreach (float sideways in new[] { -0.2f, 0f, 0.2f })
                {
                    Vector3 from = edge + seat.RightDirection * sideways;
                    from.y = seat.SurfaceHeight - 0.005f;
                    Assert.IsFalse(Physics.Raycast(from, Vector3.down, seat.SurfaceHeight, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                        label + " 座墊前緣的下面有東西");
                }
                Assert.Greater(Vector3.Dot(seat.FacingDirection, Vector3.forward), 0.999f, label + " 面向海");
            }
        }

        // ---- 6. 「離開」 ----

        /// <summary>
        /// 流程會在 start 正後方 1.0 公尺、高 1.2 公尺放「離開」的按壓目標（1.4 × 2.4 × 0.4）：從 start 準心對得到、裡面沒有任何東西；
        /// 從小路接上步道的地方看過去沒有被擋住（走近就按得到）。
        /// </summary>
        [UnityTest]
        public IEnumerator Exit_BehindStart_CanBeAimedAtFromStart_AndIsInPlainSightFromTheBoardwalk()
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
            Assert.AreSame(exit, DesktopAim.FindTarget(new Ray(eye, (box.bounds.center - eye).normalized)));
            foreach (Vector3 from in new[] { new Vector3(-0.4f, 0f, -3f), new Vector3(0f, 0f, 0.6f), new Vector3(-3f, 0f, 1.5f), new Vector3(3f, 0f, 1.5f) })
            {
                Assert.IsTrue(_root.Walkable.Contains(from), from.ToString());
                Vector3 e = from + Vector3.up * LocationAudit.EyeHeight;
                Assert.IsTrue(Physics.Raycast(e, (box.bounds.center - e).normalized, out RaycastHit hit, 40f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
                Assert.AreSame(box, hit.collider, $"從 {from} 看「離開」被 {hit.collider.name} 擋住");
            }
            Bounds grown = box.bounds;
            grown.Expand(0.1f);
            foreach (Collider c in _root.GetComponentsInChildren<Collider>())
                if (c != box) Assert.IsFalse(grown.Intersects(c.bounds), $"{c.name} 伸進「離開」的範圍");
            foreach (PassengerSpot p in _root.PassengerSpots)
                Assert.IsFalse(grown.Contains(p.Position + Vector3.up), "站著的人在「離開」的範圍裡");
            Object.Destroy(exit.gameObject);
        }

        // ---- 7. 她和背景人物都在 ----

        /// <summary>
        /// 她站在 heroine_start、每個座位都坐了人、每個站的位置都站了人：從 start 照樣走得到三個活動點玩家的位置和「離開」，
        /// 每個活動點她的位置也空著（背景人物不會站在那裡）。用的是真的 PlayerSpace。
        /// </summary>
        [UnityTest]
        public IEnumerator WithHerAndEveryoneElseHere_ThePlayerCanStillReachEveryActivityAndTheExit()
        {
            yield return null;
            LocationSpawnPoint start = _root.FindSpawn(LocationRoot.DefaultSpawnId);
            foreach (SeatSpot seat in Seats()) SeatedPerson<PassengerPresence>("【自動測試】坐著的人", seat);
            foreach (PassengerSpot spot in _root.PassengerSpots) StandingPerson<PassengerPresence>("【自動測試】站著的人", spot.Position);
            StandingPerson<CharacterPresence>("【自動測試】她", _root.FindSpawn(S.HeroineStartSpawnId).Position);
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();
            System.Func<Vector3, bool> canStand = p => _root.Walkable.Contains(p) && PlayerSpace.IsFree(p);
            Assert.IsTrue(canStand(start.Position), "start 沒有被人擋住");
            HashSet<(int, int)> reachable = Flood(canStand, start.Position);
            foreach (ActivitySpot spot in ActivitySpot.All(_root.transform))
            {
                Assert.IsTrue(Reaches(canStand, reachable, spot.PlayerStand.position), spot.ActivityId + "：玩家的位置走不到");
                Assert.IsTrue(canStand(spot.HeroineStand.position), spot.ActivityId + "：她的位置被人佔了");
            }
            Assert.IsTrue(Reaches(canStand, reachable, new Vector3(start.Position.x, 0f, S.EntryWalkMinZ + 0.05f)), "走得到「離開」前面");
        }

        // ---- 8. 內容規則：名稱、文字、鏡頭 ----

        static readonly string[] AlcoholWords = { "酒", "啤", "wine", "beer", "sake", "whisk", "alcohol", "liquor", "cocktail", "vodka", "brandy", "champagne", "bottle", "瓶" };
        static readonly string[] ChildWords = { "兒童", "子ども", "子供", "幼兒", "kid", "child", "toy", "玩具", "playground", "swing", "slide", "sandbox", "泳裝", "swimsuit", "bikini", "parasol", "海灘傘", "躺椅" };
        static readonly Regex BarWord = new Regex(@"(^|[^a-z])(bar|pub|izakaya)([^a-z]|$)", RegexOptions.IgnoreCase);

        [UnityTest]
        public IEnumerator Nothing_IsNamedAfterAlcoholChildrenOrSummer_AndThereAreNoCamerasOrText()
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
                foreach (string word in AlcoholWords) Assert.IsFalse(lower.Contains(word), $"「{name}」的名字跟酒有關（{word}）");
                foreach (string word in ChildWords) Assert.IsFalse(lower.Contains(word), $"「{name}」的名字跟兒童、夏天的海灘有關（{word}）");
                Assert.IsFalse(BarWord.IsMatch(name), $"「{name}」的名字像酒吧");
            }
            Assert.IsEmpty(_root.GetComponentsInChildren<Camera>(true), "地點裡不能有鏡頭（監視器、鏡子）");
            foreach (Component c in _root.GetComponentsInChildren<Component>(true))
            {
                if (c == null) continue;
                string type = c.GetType().Name;
                Assert.IsFalse(type.Contains("Text") || type.Contains("TMP"), $"{c.name} 上有文字元件 {type}");
            }
        }

        // ---- 9. 預算、碰撞體 ----

        [UnityTest]
        public IEnumerator Budget_OneShadowLight_FewRealtimeLights_RenderersAndTriangles_AndCollidersOnlyOnSolids()
        {
            yield return null;
            Light[] lights = _root.GetComponentsInChildren<Light>(true);
            Light[] shadowed = lights.Where(l => l.shadows != LightShadows.None).ToArray();
            Assert.AreEqual(1, shadowed.Length, "會投影子的只有陽光");
            Assert.AreEqual(LightType.Directional, shadowed[0].type);
            Assert.LessOrEqual(shadowed.Length, S.MaxShadowedLights);
            Assert.LessOrEqual(lights.Length, S.MaxRealtimeLights, "即時燈太多：" + string.Join(", ", lights.Select(l => l.name)));
            Assert.Greater(shadowed[0].color.r, shadowed[0].color.b * 1.3f, "暖色的陽光");
            Assert.Less(Vector3.Angle(-shadowed[0].transform.forward, Beach.TimeOfDay.LightDirection), 0.1f, "陽光從太陽那一側照過來");
            Assert.AreSame(shadowed[0], RenderSettings.sun);

            MeshRenderer[] renderers = _root.GetComponentsInChildren<MeshRenderer>();
            long triangles = renderers.Sum(r => (long)r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3);
            int casters = renderers.Count(r => r.shadowCastingMode != ShadowCastingMode.Off);
            Debug.Log($"海邊：MeshRenderer {renderers.Length} 個（投影子的 {casters} 個）、三角形 {triangles}、即時燈 {lights.Length} 盞（投影子 {shadowed.Length} 盞）、" +
                      $"碰撞體 {_root.GetComponentsInChildren<Collider>().Length} 個、建造 {Beach.LastBuildMilliseconds:F0} ms");
            Assert.LessOrEqual(renderers.Length, S.MaxRenderers, "繪製的物件太多");
            Assert.LessOrEqual(triangles, S.MaxTriangles, "三角形太多");

            foreach (Collider c in _root.GetComponentsInChildren<Collider>())
            {
                bool interactable = c.GetComponentInParent<IInteractable>() != null;
                bool solid = c.transform.parent != null && c.transform.parent.name == BeachContext.SolidsGroupName;
                Assert.IsTrue(interactable || solid, $"{c.name} 的碰撞體不是互動物件也不是實心物件");
            }
            Collider[] colliders = _root.GetComponentsInChildren<Collider>();
            Assert.GreaterOrEqual(colliders.Count(c => c.name == BeachPromenade.RailingName), 6, "每一段欄杆");
            Assert.AreEqual(S.LampXs.Length, colliders.Count(c => c.name == BeachPromenade.LampName), "每盞路燈的燈柱");
            foreach (S.Bench bench in S.Benches)
            {
                Assert.AreEqual(1, colliders.Count(c => c.name == BeachPromenade.BackrestName(bench)), bench.Name + " 的椅背");
                Assert.AreEqual(2, colliders.Count(c => c.name == BeachPromenade.ArmrestName(bench)), bench.Name + " 的扶手");
            }
            // 海、天空用自己的著色器；海有移動向量的 pass（時間累積的抗鋸齒不會拖影）
            MeshRenderer sea = renderers.Single(r => r.name == BeachShore.SeaName);
            Assert.AreEqual(BeachMaterials.SeaShaderName, sea.sharedMaterial.shader.name);
            Assert.IsTrue(HasPass(sea.sharedMaterial.shader, "MotionVectors"), "海的著色器要有 MotionVectors pass");
            MeshRenderer sky = renderers.Single(r => r.name == BeachScenery.SkyName);
            Assert.AreEqual(BeachMaterials.SkyShaderName, sky.sharedMaterial.shader.name);
            Assert.AreEqual(ShadowCastingMode.Off, sea.shadowCastingMode);
            Assert.AreEqual(ShadowCastingMode.Off, sky.shadowCastingMode);
        }

        static bool HasPass(Shader shader, string lightMode)
        {
            // Unity 把內建的 LightMode（例如 MotionVectors）存成大寫：不分大小寫比
            return Enumerable.Range(0, shader.passCount).Any(i =>
                string.Equals(shader.FindPassTagValue(i, new ShaderTagId("LightMode")).name, lightMode, System.StringComparison.OrdinalIgnoreCase));
        }

        // ---- 10. 釋放、還原 ----

        [UnityTest]
        public IEnumerator RebuildingTwice_LeavesNoMaterialsTexturesOrMeshesBehind()
        {
            BeachLocation beach = Beach;
            List<Object> generated = beach.GeneratedAssets.ToList();
            Assert.Greater(generated.Count, 50, "海邊產生的材質、貼圖、網格要登記起來");
            var mine = new List<Object>();
            foreach (Renderer r in _root.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material material in r.sharedMaterials)
                    if (material != null && !CarMeshes.IsShared(material)) mine.Add(material);
                var filter = r.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null && !CarMeshes.IsShared(filter.sharedMesh)) mine.Add(filter.sharedMesh);
            }
            foreach (Object o in mine) Assert.IsTrue(generated.Contains(o), $"{o.name} 不是海邊登記的東西（刪地點時不會一起刪）");
            List<string> names = generated.Select(o => o.name).ToList();

            Object.Destroy(_root.gameObject);
            yield return null;
            yield return null;
            for (int i = 0; i < generated.Count; i++)
                Assert.IsTrue(generated[i] == null, $"{names[i]} 沒有跟著地點刪掉");

            int before = CountAssets();
            for (int i = 0; i < 2; i++)
            {
                LocationRoot root = LocationTestUtil.BuildStandalone<BeachLocation>(definition: _definition);
                yield return null;
                Assert.IsTrue(root.IsBuilt);
                Assert.Greater(CountAssets(), before);
                Object.Destroy(root.gameObject);
                yield return null;
                yield return null;
            }
            int after = CountAssets();
            Assert.LessOrEqual(after, before, $"來回兩次之後，材質＋貼圖＋網格從 {before} 個變成 {after} 個");
        }

        static int CountAssets()
        {
            return Resources.FindObjectsOfTypeAll<Material>().Length + Resources.FindObjectsOfTypeAll<Texture2D>().Length
                + Resources.FindObjectsOfTypeAll<Mesh>().Length;
        }

        /// <summary>
        /// 離開海邊時還原全域的設定：環境光（模式、三色、球諧）、霧、太陽、天空。
        /// 咖啡廳不自己設定環境光——先進咖啡廳記下來，換到海邊（環境光變成夕陽的），再回咖啡廳：環境光要和第一次一模一樣。
        /// </summary>
        [UnityTest]
        public IEnumerator LeavingTheBeach_RestoresTheAmbientLightFogAndSun_ForPlacesThatDoNotSetTheirOwn()
        {
            LocationTestUtil.DestroyAllLocations();
            yield return null;
            var cafeDefinition = LocationTestUtil.LoadAsset<LocationDefinition>("Assets/Homebound/Content/Locations/Cafe/Cafe.asset");
            Assert.IsNotNull(cafeDefinition);
            // 先設一組明顯的值（像剛從別的地點過來）
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.11f, 0.12f, 0.13f);
            RenderSettings.ambientEquatorColor = new Color(0.05f, 0.06f, 0.07f);
            RenderSettings.ambientGroundColor = new Color(0.02f, 0.02f, 0.03f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.01f, 0.02f, 0.03f);
            RenderSettings.fogStartDistance = 20f;
            RenderSettings.fogEndDistance = 200f;
            LocationRoot cafe = Homebound.Runtime.GameRoot.CreateLocation(cafeDefinition);
            yield return null;
            Snapshot inCafe = Snapshot.Take();
            Object.Destroy(cafe.gameObject);
            yield return null;
            yield return null;

            LocationRoot beach = Homebound.Runtime.GameRoot.CreateLocation(_definition);
            yield return null;
            Snapshot atBeach = Snapshot.Take();
            Assert.AreNotEqual(inCafe.Sky, atBeach.Sky, "海邊有自己的環境光（夕陽）");
            Assert.AreNotEqual(inCafe.FogColor, atBeach.FogColor);
            Object.Destroy(beach.gameObject);
            yield return null;
            yield return null;
            Snapshot afterBeach = Snapshot.Take();
            inCafe.AssertSame(afterBeach, "離開海邊之後");

            cafe = Homebound.Runtime.GameRoot.CreateLocation(cafeDefinition);
            yield return null;
            Snapshot backInCafe = Snapshot.Take();
            inCafe.AssertSame(backInCafe, "回到咖啡廳");
            Object.Destroy(cafe.gameObject);
            yield return null;
        }

        sealed class Snapshot
        {
            public AmbientMode Mode;
            public Color Sky, Equator, Ground, FogColor;
            public bool Fog;
            public float FogStart, FogEnd;
            public SphericalHarmonicsL2 Probe;
            public Light Sun;
            public Material Skybox;

            public static Snapshot Take() => new Snapshot
            {
                Mode = RenderSettings.ambientMode, Sky = RenderSettings.ambientSkyColor, Equator = RenderSettings.ambientEquatorColor,
                Ground = RenderSettings.ambientGroundColor, Fog = RenderSettings.fog, FogColor = RenderSettings.fogColor,
                FogStart = RenderSettings.fogStartDistance, FogEnd = RenderSettings.fogEndDistance, Probe = RenderSettings.ambientProbe,
                Sun = RenderSettings.sun, Skybox = RenderSettings.skybox,
            };

            public void AssertSame(Snapshot other, string when)
            {
                Assert.AreEqual(Mode, other.Mode, when + "：環境光的模式");
                Assert.AreEqual(Sky, other.Sky, when + "：朝上的環境光");
                Assert.AreEqual(Equator, other.Equator, when + "：水平的環境光");
                Assert.AreEqual(Ground, other.Ground, when + "：朝下的環境光");
                Assert.AreEqual(Fog, other.Fog, when + "：霧");
                Assert.AreEqual(FogColor, other.FogColor, when + "：霧的顏色");
                Assert.AreEqual(FogStart, other.FogStart, 1e-4f, when);
                Assert.AreEqual(FogEnd, other.FogEnd, 1e-4f, when);
                Assert.IsTrue(Probe == other.Probe, when + "：環境光的球諧");
                Assert.AreSame(Sun, other.Sun, when + "：太陽");
                Assert.AreSame(Skybox, other.Skybox, when + "：天空");
            }
        }

        // ---- 11. 看夕陽的臉的亮度、海浪 ----

        /// <summary>
        /// 交辦 BRIEF §3：逆光下人臉不能黑。膚色的測試球（半徑 0.1 m、sRGB (224, 172, 150)、標準 Lit）放在看夕陽時她的臉的位置（她站的位置上方 1.45 m）：
        /// 從玩家的眼睛（1.5 m）轉頭看她，亮的那一半平均亮度 ≥ 下限、紅 ÷ 藍 ≥ 1.1（暖的，不是灰的）；
        /// 從拍照的鏡頭看過去（逆光），整顆球的平均亮度 ≥ 下限（看得出臉，不是一個黑影）。亮度是 sRGB 的 Rec.709 加權（0–255），960 × 540、後製打開。
        /// </summary>
        [UnityTest]
        public IEnumerator SunsetFaces_AreLitWarmly_EvenAgainstTheLight()
        {
            yield return null;
            ActivitySpot spot = Activity(S.SunsetActivityId);
            Vector3 face = new Vector3(spot.HeroineStand.position.x, FaceHeight, spot.HeroineStand.position.z);
            SkinSphere(face);
            Camera camera = MeasureCamera();
            Beach.Waves.Advance(12f);
            yield return WarmUp(camera);
            Vector3 eye = spot.PlayerStand.position + Vector3.up * LocationAudit.EyeHeight;
            (float lit, float redOverBlue, float whole) = MeasureSphere(camera, eye, face);
            (float photoLit, float photoRedOverBlue, float photoWhole) = MeasureSphere(camera, spot.PhotoCamera.position, face);
            Debug.Log($"海邊的臉（測試球）：玩家轉頭看她 亮的一半 {lit:F1}、紅 ÷ 藍 {redOverBlue:F2}、整顆 {whole:F1}；" +
                      $"拍照的鏡頭 亮的一半 {photoLit:F1}、紅 ÷ 藍 {photoRedOverBlue:F2}、整顆 {photoWhole:F1}");
            Assert.GreaterOrEqual(lit, MinFaceLit, $"玩家看她的臉：亮的一半 {lit:F1}");
            Assert.LessOrEqual(lit, 245f, "不能過曝成一片白");
            Assert.GreaterOrEqual(redOverBlue, 1.1f, $"臉要是暖的：紅 ÷ 藍 = {redOverBlue:F2}");
            Assert.GreaterOrEqual(photoWhole, MinFaceBacklit, $"拍照（逆光）時臉的平均亮度 {photoWhole:F1}");
            Assert.GreaterOrEqual(photoRedOverBlue, 1.05f, $"逆光的臉也是暖的：紅 ÷ 藍 = {photoRedOverBlue:F2}");
        }

        /// <summary>她的臉的高度（膠囊 1.6 公尺的人，眼睛約 1.48、臉的中心約 1.45；推估）。</summary>
        const float FaceHeight = 1.45f;
        /// <summary>看夕陽時臉的亮度下限（量出來的值往下留一點空間；量的數字印在測試訊息裡）。</summary>
        const float MinFaceLit = 120f;
        const float MinFaceBacklit = 70f;

        /// <summary>
        /// 坐在長椅上的人看海上的夕陽（2026-12-10：背景人物坐著時是通勤的坐姿，頭微微低著；海邊的長椅上整排低頭很怪）。
        /// 地點指定一個「坐著的人會看的東西」：夕陽的方向；每一個座位面對的方向和它差不到 65 度，所以坐著的人都會看過去。
        /// </summary>
        [UnityTest]
        public IEnumerator SeatedPeople_LookAtTheSunset_NotDownAtTheirLaps()
        {
            yield return null;
            Assert.AreEqual(1, _root.GazeTargets.Count, "海邊有一個「坐著的人會看的東西」：夕陽");
            Vector3 target = _root.transform.TransformPoint(_root.GazeTargets[0].LocalPosition);
            Assert.Less(Vector3.Distance(target, _root.transform.TransformPoint(S.SunsetLookTarget(Beach.TimeOfDay))), 0.01f, "就是看夕陽那個活動點看的方向");
            SeatSpot[] seats = Seats();
            Assert.Greater(seats.Length, 0);
            foreach (SeatSpot seat in seats)
            {
                Vector3 to = target - seat.SeatCenter;
                Assert.Less(to.magnitude, _root.GazeTargets[0].MaxDistance, $"{seat.name}：在看得到的距離裡");
                float angle = Vector3.Angle(new Vector3(seat.FacingDirection.x, 0f, seat.FacingDirection.z), new Vector3(to.x, 0f, to.z));
                Assert.Less(angle, PassengerSeatedGaze.MaxYawDegrees, $"{seat.name}：夕陽在座位的前方（差 {angle:F0} 度）");
            }
        }

        /// <summary>
        /// 海浪慢慢動、不閃（之後要在 VR 頭盔裡看）：從看夕陽的地方看海，相鄰兩幀（1/90 秒）整張的平均亮度差 &lt; 1；
        /// 但海真的在動：3 秒之後畫面有改變。
        /// </summary>
        [UnityTest]
        public IEnumerator Waves_MoveSlowly_AndDoNotFlicker()
        {
            yield return null;
            ActivitySpot spot = Activity(S.SunsetActivityId);
            Camera camera = MeasureCamera();
            BeachWaves waves = Beach.Waves;
            waves.Advance(20f);
            yield return WarmUp(camera);
            Vector3 eye = spot.PlayerStand.position + Vector3.up * LocationAudit.EyeHeight;
            Vector3 target = eye + new Vector3(0.2f, -0.12f, 1f) * 30f;
            float worst = 0f;
            float changed = 0f;
            foreach (float t in new[] { 20f, 33.3f, 47.9f })
            {
                waves.Advance(t);
                Color32[] a = Render(camera, eye, target);
                waves.Advance(t + 1f / 90f);
                Color32[] b = Render(camera, eye, target);
                waves.Advance(t + 3f);
                Color32[] c = Render(camera, eye, target);
                worst = Mathf.Max(worst, Mathf.Abs(Mean(a) - Mean(b)));
                changed = Mathf.Max(changed, (float)a.Zip(c, (p, q) => (double)Mathf.Abs(Luma(p) - Luma(q))).Average());
            }
            Debug.Log($"海邊的浪：相鄰兩幀的平均亮度差最多 {worst:F2}；3 秒之後每個像素平均差 {changed:F2}");
            Assert.Less(worst, 1f, "相鄰兩幀的亮度差");
            Assert.Greater(changed, 0.3f, "海浪有在動");
        }

        // ---- 量亮度的小工具（同水族館） ----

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
            _testMaterials.Add(material);
        }

        Camera MeasureCamera()
        {
            if (_measureCamera != null) return _measureCamera;
            var go = new GameObject("【自動測試】量亮度的鏡頭");
            _measureCamera = go.AddComponent<Camera>();
            _measureCamera.enabled = false;
            _measureCamera.fieldOfView = 60f;
            _measureCamera.nearClipPlane = 0.05f;
            _measureCamera.farClipPlane = 1500f;
            _measureCamera.clearFlags = CameraClearFlags.SolidColor;
            _measureCamera.backgroundColor = _root != null ? _root.CameraBackground : Color.black;
            System.Type type = System.Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            Assert.IsNotNull(type, "找不到 URP 的 UniversalAdditionalCameraData");
            Component data = go.GetComponent(type) ?? go.AddComponent(type);
            type.GetProperty("renderPostProcessing").SetValue(data, true);
            return _measureCamera;
        }

        static IEnumerator WarmUp(Camera camera)
        {
            for (int i = 0; i < 300; i++)
            {
                Render(camera, new Vector3(0f, 1.5f, 1f), new Vector3(0f, 1.5f, 10f), 64, 36);
                Render(camera, new Vector3(-13.5f, 1.5f, 5.7f), new Vector3(-16f, 1.6f, 20f), 64, 36);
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
        static float Mean(Color32[] pixels) => (float)pixels.Average(p => (double)Luma(p));

        static float MaxLumaNear(Color32[] pixels, Vector3 viewport, int radius)
        {
            int cx = Mathf.RoundToInt(viewport.x * MeasureWidth), cy = Mathf.RoundToInt(viewport.y * MeasureHeight);
            float best = 0f;
            for (int y = cy - radius; y <= cy + radius; y++)
                for (int x = cx - radius; x <= cx + radius; x++)
                    if (x >= 0 && x < MeasureWidth && y >= 0 && y < MeasureHeight) best = Mathf.Max(best, Luma(pixels[y * MeasureWidth + x]));
            return best;
        }

        static float MeanLumaNear(Color32[] pixels, Vector3 viewport, int radius)
        {
            int cx = Mathf.RoundToInt(viewport.x * MeasureWidth), cy = Mathf.RoundToInt(viewport.y * MeasureHeight);
            double sum = 0;
            int n = 0;
            for (int y = cy - radius; y <= cy + radius; y++)
                for (int x = cx - radius; x <= cx + radius; x++)
                    if (x >= 0 && x < MeasureWidth && y >= 0 && y < MeasureHeight) { sum += Luma(pixels[y * MeasureWidth + x]); n++; }
            return n > 0 ? (float)(sum / n) : 0f;
        }

        /// <summary>從 eye 看 sphere（半徑 0.1 m）：球上的像素裡比較亮的那一半的平均亮度和紅 ÷ 藍，以及整顆球的平均亮度。</summary>
        static (float lit, float redOverBlue, float whole) MeasureSphere(Camera camera, Vector3 eye, Vector3 sphere)
        {
            Color32[] pixels = Render(camera, eye, sphere);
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
                    hits.Add(pixels[y * MeasureWidth + x]);
                }
            }
            Assert.Greater(hits.Count, 500, "畫面裡看得到測試球");
            List<Color32> lit = hits.OrderByDescending(Luma).Take(hits.Count / 2).ToList();
            float red = (float)lit.Average(p => (double)p.r), blue = (float)lit.Average(p => (double)p.b);
            return ((float)lit.Average(p => (double)Luma(p)), red / Mathf.Max(blue, 1e-3f), (float)hits.Average(p => (double)Luma(p)));
        }

        // ---- 小工具 ----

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
        static (int, int) Cell(Vector3 p, float step) => (Mathf.RoundToInt(p.x / step), Mathf.RoundToInt(p.z / step));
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

        /// <summary>每 10 公分一格、八個方向的最短路程（公尺）：從 start 走到每一格的距離（近似真的走路的路程）。</summary>
        static Dictionary<(int, int), float> Distances(System.Func<Vector3, bool> canStand, Vector3 start)
        {
            const float step = 0.1f;
            var best = new Dictionary<(int, int), float>();
            var open = new SortedSet<(float, int, int)>();
            (int sx, int sz) = Cell(start, step);
            best[(sx, sz)] = 0f;
            open.Add((0f, sx, sz));
            var moves = new[] { (1, 0, 1f), (-1, 0, 1f), (0, 1, 1f), (0, -1, 1f), (1, 1, 1.4142f), (1, -1, 1.4142f), (-1, 1, 1.4142f), (-1, -1, 1.4142f) };
            while (open.Count > 0)
            {
                (float d, int x, int z) = open.Min;
                open.Remove(open.Min);
                if (d > best[(x, z)] + 1e-4f) continue;
                foreach ((int dx, int dz, float cost) in moves)
                {
                    var next = (x + dx, z + dz);
                    if (!canStand(new Vector3(next.Item1 * step, 0f, next.Item2 * step))) continue;
                    float nd = d + cost * step;
                    if (best.TryGetValue(next, out float old) && old <= nd) continue;
                    if (best.TryGetValue(next, out old)) open.Remove((old, next.Item1, next.Item2));
                    best[next] = nd;
                    open.Add((nd, next.Item1, next.Item2));
                }
            }
            return best;
        }
    }
}
