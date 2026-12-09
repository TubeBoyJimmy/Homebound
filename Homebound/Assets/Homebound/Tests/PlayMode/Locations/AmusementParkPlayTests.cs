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
using S = Homebound.Runtime.Locations.AmusementParkSpec;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 遊樂園（地點 amusement_park）實際建出來之後：通過地點的共通檢查、可走範圍沒有穿過實心的東西；定義檔和 prefab 照合約；
    /// 出生點（start、heroine_start、gondola_inside、heroine_gondola、heroine_crepe）；三個活動點（ferris_wheel、shooting_stall、crepe_stand）
    /// 通過 <see cref="ActivitySpot.Validate"/>、走得到（60 公尺內）、兩個人和道具不重疊；每個座位的合約尺寸；「離開」；
    /// 她站在旁邊、其他座位坐滿時玩家照樣坐得下、站得起來（可麗餅的長椅、車廂）；沒有文字、酒、兒童的東西；預算；來回建、刪不留資源；
    /// 離開時還原天空和環境光；坐觀覽車（車廂不動、外面的景照真的速度慢慢動、到最高點時城市的燈一盞一盞亮起來）；車廂裡臉的亮度；
    /// 射擊攤的槍和獎品、拿在手上的可麗餅是獨立的物件；會動的東西都很慢而且有移動向量。
    /// </summary>
    public class AmusementParkPlayTests
    {
        const string Folder = "Assets/Homebound/Content/Locations/AmusementPark/";

        LocationRoot _root;
        LocationDefinition _definition;
        AmusementParkLocation _park;
        /// <summary>測試自己建的假人、測試球：TearDown 只刪這些。</summary>
        readonly List<GameObject> _people = new List<GameObject>();
        readonly List<Material> _testMaterials = new List<Material>();
        Camera _measureCamera;

        [UnitySetUp]
        public IEnumerator BuildPark()
        {
            _definition = LocationTestUtil.LoadAsset<LocationDefinition>(Folder + "AmusementPark.asset");
            Assert.IsNotNull(_definition, "找不到遊樂園的定義檔 " + Folder + "AmusementPark.asset");
            LocationTestUtil.ClearScene();
            _root = LocationTestUtil.BuildStandalone<AmusementParkLocation>(definition: _definition);
            _park = _root.GetComponent<AmusementParkLocation>();
            // 時間由測試推進；先固定看廣場（整個園區在原位，碰撞體的檢查才對）
            _park.Ride.ManualTime = true;
            _park.Ride.ViewOverride = false;
            _park.Ride.ApplyView(false, force: true);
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

        SeatSpot[] Seats() => _root.GetComponentsInChildren<SeatSpot>();

        SeatSpot Seat(string name)
        {
            SeatSpot[] found = Seats().Where(s => s.name == name).ToArray();
            Assert.AreEqual(1, found.Length, $"名稱是 {name} 的 SeatSpot 要剛好一個");
            return found[0];
        }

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

        // ---- 2. 定義檔、prefab ----

        [UnityTest]
        public IEnumerator Definition_IsThePublicAmusementParkWithPassengers_AndThePrefabOnlyHasTheRootAndItsTemplates()
        {
            yield return null;
            Assert.AreEqual("amusement_park", _definition.id);
            Assert.AreEqual("遊樂園", _definition.displayName);
            Assert.AreEqual(LocationPrivacy.Public, _definition.privacy);
            Assert.IsTrue(_definition.hasPassengers, "遊樂園有背景人物");
            CollectionAssert.IsEmpty(_definition.Validate());

            GameObject prefab = _definition.prefab;
            Assert.IsNotNull(prefab);
            var prefabRoot = prefab.GetComponent<LocationRoot>();
            Assert.IsNotNull(prefabRoot);
            Assert.AreSame(_definition, prefabRoot.Definition, "prefab 記得自己的定義檔");
            var builder = prefab.GetComponent<AmusementParkLocation>();
            Assert.IsNotNull(builder, "prefab 的根物件要有遊樂園的建造器");
            Assert.AreEqual(1, prefab.GetComponents<LocationBuilder>().Length, "只有一個建造器");
            Assert.AreEqual(0, prefab.transform.childCount, "prefab 只有根物件，幾何在進入 Play Mode 時才建");
            // 兩個自己的著色器由範本材質帶進建置出來的遊戲
            Assert.IsNotNull(builder.SkyTemplate, "天空的範本材質");
            Assert.IsNotNull(builder.LightsTemplate, "燈點的範本材質");
            Assert.AreEqual(AmusementParkMaterials.SkyShaderName, builder.SkyTemplate.shader.name);
            Assert.AreEqual(AmusementParkMaterials.LightsShaderName, builder.LightsTemplate.shader.name);

            LocationTestUtil.DestroyAllLocations();
            yield return null;
            LocationRoot fromPrefab = Homebound.Runtime.GameRoot.CreateLocation(_definition);
            yield return null;
            Assert.IsTrue(fromPrefab.IsBuilt);
            Assert.AreEqual("amusement_park", fromPrefab.Id);
            Assert.AreEqual(3, ActivitySpot.All(fromPrefab.transform).Count);
        }

        // ---- 3. 出生點 ----

        [UnityTest]
        public IEnumerator Spawns_AreWhereAgreed_Walkable_AndHeroineStartIsHerDefault()
        {
            yield return null;
            LocationSpawnPoint start = _root.FindSpawn(LocationRoot.DefaultSpawnId);
            LocationSpawnPoint heroine = _root.FindSpawn(S.HeroineStartSpawnId);
            LocationSpawnPoint inside = _root.FindSpawn(S.GondolaInsideSpawnId);
            LocationSpawnPoint gondolaHer = _root.FindSpawn(S.HeroineGondolaSpawnId);
            LocationSpawnPoint crepeHer = _root.FindSpawn(S.HeroineCrepeSpawnId);
            foreach (LocationSpawnPoint s in new[] { start, heroine, inside, gondolaHer, crepeHer })
            {
                Assert.IsNotNull(s, "出生點都要在");
                Assert.IsTrue(_root.Walkable.Contains(s.Position), s.Id + " 在可走範圍內");
            }
            Assert.AreEqual(5, _root.Spawns.Count, "五個出生點");
            Assert.AreSame(heroine, LocationSwitcher.HeroineSpotFor(_root), "換地點時她站在 heroine_start（和你一起到）");
            Assert.Greater(Vector3.Dot(start.Facing * Vector3.forward, Vector3.forward), 0.999f, "start 面向廣場（+Z）");
            Assert.AreEqual(1.0f, start.Position.z, 1e-3f, "start 在入口內側 1.0 m");
            float apart = Vector3.Distance(start.Position, heroine.Position);
            Assert.That(apart, Is.InRange(0.7f, 0.9f), "heroine_start 在 start 旁邊（並肩）");
            Assert.Greater(Vector3.Dot(heroine.Facing * Vector3.forward, start.Facing * Vector3.forward), 0.999f, "面向同一邊");
            // start 的正後方是入口：拱門的兩根柱子中間
            Collider[] posts = _root.GetComponentsInChildren<Collider>().Where(c => c.name == AmusementParkPlaza.ArchPostName).ToArray();
            Assert.AreEqual(2, posts.Length, "入口兩側各一根拱門的柱子");
            Vector3 behind = start.Position - start.Facing * Vector3.forward * S.ExitBehindStart;
            Assert.Less(posts.Min(p => p.bounds.max.x), behind.x);
            Assert.Greater(posts.Max(p => p.bounds.min.x), behind.x);
            // 車廂裡：gondola_inside 和 heroine_gondola 都在車廂的牆裡面
            Bounds cabin = new Bounds(S.GondolaSetOrigin + Vector3.up, new Vector3(S.GondolaInnerHalfWidth * 2f, 2f, S.GondolaInnerHalfDepth * 2f));
            Assert.IsTrue(cabin.Contains(inside.Position + Vector3.up), "gondola_inside 在車廂裡");
            Assert.IsTrue(cabin.Contains(gondolaHer.Position + Vector3.up), "heroine_gondola 在車廂裡");
            Assert.Less(Vector3.Distance(inside.Position, Seat(S.GondolaSeatPlayerName).SitPosition), 0.8f, "gondola_inside 在玩家座位旁邊");
            // 從 start 走得到 heroine_start、heroine_crepe
            HashSet<(int, int)> reachable = Flood(p => _root.Walkable.Contains(p), start.Position);
            Assert.IsTrue(Reaches(p => _root.Walkable.Contains(p), reachable, heroine.Position));
            Assert.IsTrue(Reaches(p => _root.Walkable.Contains(p), reachable, crepeHer.Position));
            Assert.IsFalse(reachable.Contains(Cell(inside.Position)), "車廂和廣場不相連");
        }

        // ---- 4. 活動點 ----

        [UnityTest]
        public IEnumerator ActivitySpots_AreTheThreeAgreedIds_Validate_AreReachableWithinSixtyMeters_AndNothingOverlapsThem()
        {
            yield return null;
            List<ActivitySpot> spots = ActivitySpot.All(_root.transform);
            CollectionAssert.AreEquivalent(new[] { "ferris_wheel", "shooting_stall", "crepe_stand" }, spots.Select(s => s.ActivityId));
            Vector3 start = _root.FindSpawn(LocationRoot.DefaultSpawnId).Position;
            Dictionary<(int, int), float> distance = PathLengths(p => _root.Walkable.Contains(p), start);
            Physics.SyncTransforms();
            foreach (ActivitySpot spot in spots)
            {
                List<string> problems = spot.Validate();
                Assert.IsEmpty(problems, Lines(problems));
                Assert.IsFalse(spot.transform.IsChildOf(_park.World), spot.ActivityId + " 不在會移動的 World 底下（位置永遠不變）");
                foreach (Transform stand in new[] { spot.PlayerStand, spot.HeroineStand })
                {
                    Vector3 p = stand.position;
                    Assert.IsTrue(_root.Walkable.Contains(p), $"{spot.ActivityId} 的 {stand.name} {p} 在可走範圍內");
                    Assert.IsTrue(distance.TryGetValue(Cell(p), out float d), $"{spot.ActivityId} 的 {stand.name} 從 start 走得到");
                    Assert.LessOrEqual(d, S.MaxWalkToActivity, $"{spot.ActivityId}：從 start 走 {d:F1} 公尺");
                    // 站的地方沒有東西（站著的人的膠囊：半徑 0.2、0.1–1.7 公尺）
                    Collider[] hits = Physics.OverlapCapsule(p + Vector3.up * 0.1f, p + Vector3.up * 1.7f, 0.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    Assert.IsEmpty(hits.Where(h => h.transform.IsChildOf(_root.transform)).Select(h => h.name), $"{spot.ActivityId} 的 {stand.name} 和東西重疊");
                    Vector3 toLook = spot.LookTarget.position - p;
                    toLook.y = 0f;
                    Assert.Greater(Vector3.Dot(stand.forward, toLook.normalized), 0.7f, $"{spot.ActivityId} 的 {stand.name} 面向看的東西");
                }
                if (spot.ActivityId == S.ShootingActivityId) Debug.Log($"遊樂園：從 start 走到射擊攤 {distance[Cell(spot.PlayerStand.position)]:F1} 公尺");
                Assert.GreaterOrEqual(spot.PhotoCamera.position.y, ActivitySpot.MinPhotoCameraHeight);
            }
            // 坐著的活動：座位存在，座位站起來的位置走得到
            ActivitySpot crepe = Activity(S.CrepeActivityId), wheel = Activity(S.FerrisWheelActivityId), shooting = Activity(S.ShootingActivityId);
            Assert.AreEqual(S.CrepeSeatPlayerName, crepe.PlayerSeatName);
            Assert.AreEqual(S.CrepeSeatHeroineName, crepe.HeroineSeatName);
            Assert.AreEqual(S.GondolaSeatPlayerName, wheel.PlayerSeatName);
            Assert.AreEqual(S.GondolaSeatHeroineName, wheel.HeroineSeatName);
            Assert.IsFalse(shooting.IsSeated);
            foreach (string seat in new[] { S.CrepeSeatPlayerName, S.CrepeSeatHeroineName })
                Assert.IsTrue(distance.ContainsKey(Cell(Seat(seat).StandPosition)), seat + " 站起來的位置從 start 走得到");
            Dictionary<(int, int), float> cabin = PathLengths(p => _root.Walkable.Contains(p), _root.FindSpawn(S.GondolaInsideSpawnId).Position);
            foreach (string seat in new[] { S.GondolaSeatPlayerName, S.GondolaSeatHeroineName })
                Assert.IsTrue(cabin.ContainsKey(Cell(Seat(seat).StandPosition)), seat + " 站起來的位置從 gondola_inside 走得到");
            // 看的東西：輪子的軸心、獎品台、鐵板
            Assert.Less(Vector3.Distance(wheel.LookTarget.position, S.WheelHub), 0.01f);
            Assert.Less(Vector3.Distance(crepe.LookTarget.position, new Vector3(S.Griddles[0].x, crepe.LookTarget.position.y, crepe.LookTarget.position.z)), 0.05f, "看的是鐵板");
            Assert.That(shooting.LookTarget.position.x, Is.InRange(S.PrizeShelfFrontX, S.ShootingStall.BackX), "看的是獎品台");
        }

        // ---- 5. 每個座位 ----

        [UnityTest]
        public IEnumerator EverySeat_CanBeAimedAt_StandsUp_AndHasTheContractHeightAndDepth()
        {
            yield return null;
            SeatSpot[] seats = Seats();
            Assert.AreEqual(S.PlazaSeats.Length + 2, seats.Length, "廣場的座位＋車廂的兩個");
            HashSet<(int, int)> plaza = Flood(p => _root.Walkable.Contains(p), _root.FindSpawn(LocationRoot.DefaultSpawnId).Position);
            HashSet<(int, int)> cabin = Flood(p => _root.Walkable.Contains(p), _root.FindSpawn(S.GondolaInsideSpawnId).Position);
            foreach (SeatSpot seat in seats)
            {
                string label = $"{seat.name} {seat.SitPosition:F2}";
                bool inCabin = seat.name.StartsWith("gondola_");
                HashSet<(int, int)> reachable = inCabin ? cabin : plaza;
                Assert.IsNotNull(seat.GetComponent<Collider>(), label + " 要有碰撞體");
                Assert.IsTrue(_root.Walkable.Contains(seat.StandPosition), label + " 站起來的位置不在可走範圍內");
                Assert.IsTrue(Reaches(p => _root.Walkable.Contains(p), reachable, seat.StandPosition), label + " 站起來之後走不回去");
                Assert.IsTrue(LocationAudit.CanAimAt(_root.Walkable, seat), label + " 從可走範圍對不到準心");
                Assert.IsTrue(AimableFrom(seat, reachable, p => true), label + " 從走得到的位置都對不到準心");
                Assert.IsTrue(seat.CanSit(out string reason), label + " 不能坐：" + reason);
                Assert.AreEqual(TrainCarSpec.SeatSurfaceHeight, seat.SurfaceHeight, 1e-4f, label + " 的座面高");
                float depth = seat.transform.lossyScale.z;
                Assert.That(depth, Is.InRange(0.40f, 0.46f), label + " 的座墊深");
                float knees = Vector3.Dot(seat.HipsPoint - seat.SeatCenter, seat.FacingDirection) + 0.362f;
                Assert.GreaterOrEqual(knees, depth / 2f + 0.03f - 1e-4f, label + $"：膝蓋只在前緣前面 {knees - depth / 2f:F3} m");
                Vector3 edge = seat.SeatCenter + seat.FacingDirection * (depth / 2f + 0.02f);
                foreach (float sideways in new[] { -0.2f, 0f, 0.2f })
                {
                    Vector3 from = edge + seat.RightDirection * sideways;
                    from.y = seat.SurfaceHeight - 0.005f;
                    bool hit = Physics.Raycast(from, Vector3.down, out RaycastHit below, seat.SurfaceHeight, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    Assert.IsFalse(hit, $"{label}：座墊前緣的下面有東西 {(hit ? below.collider.name : "")}");
                }
            }
            // 車廂的兩個座位面對面、斜對角
            SeatSpot her = Seat(S.GondolaSeatHeroineName), player = Seat(S.GondolaSeatPlayerName);
            Assert.Less(Vector3.Dot(her.FacingDirection, player.FacingDirection), -0.999f, "車廂的兩個座位面對面");
            Assert.Greater(Mathf.Abs(Vector3.Dot(her.SitPosition - player.SitPosition, player.RightDirection)), 0.6f, "斜對角坐");
            // 可麗餅的長椅：兩個座位並肩
            SeatSpot crepeHer = Seat(S.CrepeSeatHeroineName), crepePlayer = Seat(S.CrepeSeatPlayerName);
            Assert.Greater(Vector3.Dot(crepeHer.FacingDirection, crepePlayer.FacingDirection), 0.999f);
            Assert.That(Vector3.Distance(crepeHer.SeatCenter, crepePlayer.SeatCenter), Is.InRange(0.55f, 0.65f));
        }

        // ---- 6. 「離開」 ----

        [UnityTest]
        public IEnumerator Exit_BehindStart_CanBeAimedAtFromStart_AndIsInPlainSightFromTheActivities()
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
            Assert.AreSame(exit, DesktopAim.FindTarget(new Ray(eye, (box.bounds.center - eye).normalized)), "站在 start 看「離開」");
            // 從每個活動點玩家的位置看過去（中間、左右各偏 0.45）：第一個打到的是它
            foreach (ActivitySpot spot in ActivitySpot.All(_root.transform))
            {
                Vector3 from = spot.PlayerStand.position + Vector3.up * LocationAudit.EyeHeight;
                foreach (float offset in new[] { 0f, -0.45f, 0.45f })
                {
                    Vector3 target = box.bounds.center + Vector3.right * offset;
                    Assert.IsTrue(Physics.Raycast(from, (target - from).normalized, out RaycastHit hit, 60f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
                    Assert.AreSame(box, hit.collider, $"從{spot.ActivityId}看「離開」（偏 {offset}）被 {hit.collider.name} 擋住");
                }
            }
            Bounds grown = box.bounds;
            grown.Expand(0.1f);
            foreach (Collider c in _root.GetComponentsInChildren<Collider>())
                if (c != box) Assert.IsFalse(grown.Intersects(c.bounds), $"{c.name} 伸進「離開」的範圍");
            foreach (PassengerSpot spot in _root.PassengerSpots)
                Assert.IsFalse(grown.Contains(spot.Position + Vector3.up), "站著的人的位置在「離開」的範圍裡");
            List<string> inside = LocationAudit.FindWalkableInsideSolids(_root, 0.05f, 10);
            Assert.IsEmpty(inside, Lines(inside));
            Object.Destroy(exit.gameObject);
        }

        // ---- 7. 她在旁邊、其他座位坐滿 ----

        [UnityTest]
        public IEnumerator WithHerBesideTheCrepeBench_AndEveryOtherSeatTaken_ThePlayerCanStillReachSitAndLeave()
        {
            yield return null;
            SeatSpot her = Seat(S.CrepeSeatHeroineName), player = Seat(S.CrepeSeatPlayerName);
            foreach (SeatSpot seat in Seats())
                if (seat != her && seat != player && !seat.name.StartsWith("gondola_")) SeatedPerson<PassengerPresence>("【自動測試】坐著的人", seat);
            foreach (PassengerSpot spot in _root.PassengerSpots) StandingPerson<PassengerPresence>("【自動測試】站著的人", spot.Position);
            CharacterPresence heroine = StandingPerson<CharacterPresence>("【自動測試】她", _root.FindSpawn(S.HeroineCrepeSpawnId).Position);
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();
            System.Func<Vector3, bool> canStand = p => _root.Walkable.Contains(p) && PlayerSpace.IsFree(p);
            Vector3 start = _root.FindSpawn(LocationRoot.DefaultSpawnId).Position;
            Assert.IsTrue(canStand(start), "start 沒有被人擋住");
            HashSet<(int, int)> reachable = Flood(canStand, start);
            Assert.IsTrue(AimableFrom(player, reachable, canStand), "她站在長椅前、其他座位坐滿時，對不到 crepe_seat_player 的準心");
            Assert.IsTrue(player.CanSit(out string whyNot), "不能坐：" + whyNot);
            Assert.IsTrue(player.CanLeave(out whyNot), "站不起來：" + whyNot);
            Assert.IsTrue(Reaches(canStand, reachable, player.StandPosition), "站起來之後走得回 start");
            foreach (ActivitySpot spot in ActivitySpot.All(_root.transform).Where(s => s.ActivityId != S.CrepeActivityId))
                Assert.IsTrue(Reaches(canStand, reachable, spot.PlayerStand.position), $"人都在的時候走得到 {spot.ActivityId}");
            // 她坐到自己的位子上
            Object.DestroyImmediate(heroine.gameObject);
            SeatedPerson<CharacterPresence>("【自動測試】她", her);
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();
            reachable = Flood(canStand, start);
            Assert.IsTrue(AimableFrom(player, reachable, canStand), "她坐著時對不到 crepe_seat_player 的準心");
            Assert.IsTrue(player.CanSit(out whyNot), "她坐著時不能坐：" + whyNot);
            Assert.IsTrue(player.CanLeave(out whyNot), "她坐著時站不起來：" + whyNot);
        }

        [UnityTest]
        public IEnumerator InTheGondola_WithHerStandingOrSitting_ThePlayerCanStillSitAndLeave()
        {
            yield return null;
            SeatSpot her = Seat(S.GondolaSeatHeroineName), player = Seat(S.GondolaSeatPlayerName);
            CharacterPresence heroine = StandingPerson<CharacterPresence>("【自動測試】她", _root.FindSpawn(S.HeroineGondolaSpawnId).Position);
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();
            System.Func<Vector3, bool> canStand = p => _root.Walkable.Contains(p) && PlayerSpace.IsFree(p);
            Vector3 inside = _root.FindSpawn(S.GondolaInsideSpawnId).Position;
            Assert.IsTrue(canStand(inside), "gondola_inside 沒有被她擋住");
            HashSet<(int, int)> reachable = Flood(canStand, inside);
            Assert.IsTrue(AimableFrom(player, reachable, canStand), "她站在車廂裡時，對不到 gondola_seat_player 的準心");
            Assert.IsTrue(player.CanSit(out string whyNot), "不能坐：" + whyNot);
            Assert.IsTrue(player.CanLeave(out whyNot), "站不起來：" + whyNot);
            Object.DestroyImmediate(heroine.gameObject);
            SeatedPerson<CharacterPresence>("【自動測試】她", her);
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();
            reachable = Flood(canStand, inside);
            Assert.IsTrue(AimableFrom(player, reachable, canStand), "她坐著時對不到 gondola_seat_player 的準心");
            Assert.IsTrue(player.CanSit(out whyNot), "她坐著時不能坐：" + whyNot);
            Assert.IsTrue(player.CanLeave(out whyNot), "她坐著時站不起來：" + whyNot);
            // 坐著的眼睛看對面的她：中間沒有東西（斜對角，看得到她的臉）
            Vector3 seatedEye = player.SitPosition + Vector3.up * FirstPersonController.SeatedEyeHeight;
            Vector3 herFace = her.HipsPoint;
            herFace.y = 1.0f;
            Assert.IsTrue(Physics.Linecast(seatedEye, herFace, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
            Assert.IsNotNull(hit.collider.GetComponentInParent<CharacterPresence>(), $"從 gondola_seat_player 看她，被 {hit.collider.name} 擋住");
        }

        // ---- 8. 內容規則 ----

        static readonly string[] AlcoholWords =
        {
            "酒", "啤", "wine", "beer", "sake", "whisk", "alcohol", "liquor", "cocktail", "vodka", "brandy", "champagne", "bottle", "瓶", "高腳",
        };
        static readonly string[] ChildWords =
        {
            "兒童", "子ども", "子供", "幼兒", "kid", "child", "toddler", "baby", "玩偶", "ぬいぐるみ", "plush", "doll", "teddy", "mascot", "吉祥物",
            "旋轉木馬", "merry", "carousel", "balloon", "氣球", "風船", "playground", "遊具", "溜滑梯", "鞦韆架", "sandbox",
        };
        static readonly Regex BarWord = new Regex(@"(^|[^a-z])(bar|pub|izakaya)([^a-z]|$)", RegexOptions.IgnoreCase);

        [UnityTest]
        public IEnumerator Nothing_IsNamedAfterChildrenOrAlcohol_AndThereAreNoCamerasOrText()
        {
            yield return null;
            var names = new List<string>();
            foreach (Transform t in _root.GetComponentsInChildren<Transform>(true)) names.Add(t.name);
            foreach (Renderer r in _root.GetComponentsInChildren<Renderer>(true))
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
            foreach (MeshFilter f in _root.GetComponentsInChildren<MeshFilter>(true))
                if (f.sharedMesh != null) names.Add(f.sharedMesh.name);
            Assert.Greater(names.Count, 100);
            foreach (string name in names)
            {
                string lower = name.ToLowerInvariant();
                foreach (string word in AlcoholWords)
                    Assert.IsFalse(lower.Contains(word), $"「{name}」的名字跟酒有關（{word}）");
                foreach (string word in ChildWords)
                    Assert.IsFalse(lower.Contains(word), $"「{name}」的名字跟兒童有關（{word}）");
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
        public IEnumerator Budget_LightsRenderersAndTriangles_AndCollidersOnlyOnSolidsOrInteractables()
        {
            yield return null;
            Light[] lights = _root.GetComponentsInChildren<Light>(true);
            Light[] shadowed = lights.Where(l => l.shadows != LightShadows.None).ToArray();
            Assert.LessOrEqual(shadowed.Length, S.MaxShadowedLights, "會投影子的即時燈：" + string.Join(", ", shadowed.Select(l => l.name)));
            CollectionAssert.AreEquivalent(new[] { AmusementParkStalls.ShootingFaceLightName, AmusementParkStalls.CrepeLightName }, shadowed.Select(l => l.name));
            Assert.LessOrEqual(lights.Length, S.MaxRealtimeLights, "即時燈太多：" + string.Join(", ", lights.Select(l => l.name)));
            Assert.AreEqual(1, lights.Count(l => l.type == LightType.Directional), "夕陽的方向光一盞");
            Assert.AreEqual(1, _root.GetComponentsInChildren<ReflectionProbe>().Length);
            Assert.IsTrue(_root.GetComponentsInChildren<Behaviour>().Any(b => b.GetType().Name == "Volume"), "地點自己的後製 Volume");

            MeshRenderer[] renderers = _root.GetComponentsInChildren<MeshRenderer>(true);
            long triangles = 0;
            foreach (MeshRenderer r in renderers)
            {
                Mesh mesh = r.GetComponent<MeshFilter>().sharedMesh;
                for (int s = 0; s < mesh.subMeshCount; s++) triangles += mesh.GetIndexCount(s) / 3;
            }
            int casters = renderers.Count(r => r.shadowCastingMode != ShadowCastingMode.Off);
            Debug.Log($"遊樂園：MeshRenderer {renderers.Length} 個（投影子的 {casters} 個）、三角形 {triangles}、即時燈 {lights.Length} 盞（投影子 {shadowed.Length} 盞）、" +
                      $"碰撞體 {_root.GetComponentsInChildren<Collider>().Length} 個、建造 {_park.LastBuildMilliseconds:F0} ms");
            Assert.LessOrEqual(renderers.Length, S.MaxRenderers, "繪製的物件太多");
            Assert.LessOrEqual(triangles, S.MaxTriangles, "三角形太多");

            foreach (Collider c in _root.GetComponentsInChildren<Collider>(true))
            {
                bool interactable = c.GetComponentInParent<IInteractable>() != null;
                bool solid = c.transform.parent != null && c.transform.parent.name == AmusementParkContext.SolidsGroupName;
                Assert.IsTrue(interactable || solid, $"{c.name} 的碰撞體不是互動物件也不是實心物件");
                Assert.IsFalse(c.transform.IsChildOf(_park.World) && !interactable, $"{c.name}：會移動的 World 底下不放實心物的碰撞體");
            }
        }

        /// <summary>直接看建出來的幾何：廣場、車廂的合併網格，高度 0.2–1.9 公尺的點都不能落在可走範圍裡（同 ParkPlayTests）。</summary>
        [UnityTest]
        public IEnumerator StaticGeometry_NeverPokesIntoTheWalkableArea_BetweenKneeAndHeadHeight()
        {
            yield return null;
            IWalkableArea walkable = _root.Walkable;
            var problems = new List<string>();
            int checkedPoints = 0;
            var samples = new Vector3[7];
            var filters = _root.transform.Find(AmusementParkContext.WorldGroupName + "/" + AmusementParkContext.StaticGroupName).GetComponentsInChildren<MeshFilter>()
                .Concat(_park.GondolaSet.GetComponentsInChildren<MeshFilter>().Where(f => f.GetComponent<SeatSpot>() == null));
            foreach (MeshFilter filter in filters)
            {
                if (filter.name == AmusementParkContext.LightPointsName) continue;
                Mesh mesh = filter.sharedMesh;
                Matrix4x4 toWorld = filter.transform.localToWorldMatrix;
                Vector3[] vertices = mesh.vertices;
                int[] tris = mesh.triangles;
                for (int t = 0; t < tris.Length && problems.Count < 10; t += 3)
                {
                    Vector3 a = toWorld.MultiplyPoint3x4(vertices[tris[t]]), b = toWorld.MultiplyPoint3x4(vertices[tris[t + 1]]), c = toWorld.MultiplyPoint3x4(vertices[tris[t + 2]]);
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
            CollectionAssert.IsEmpty(problems, "這些網格伸進可以走的範圍（膝蓋到頭的高度）");
            Assert.Greater(checkedPoints, 5000, "檢查的點太少");
        }

        // ---- 10. 釋放 ----

        [UnityTest]
        public IEnumerator RebuildingTwice_LeavesNoMaterialsTexturesOrMeshesBehind()
        {
            List<Object> generated = _park.GeneratedAssets.ToList();
            Assert.Greater(generated.Count, 50);
            foreach (Renderer r in _root.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material material in r.sharedMaterials)
                    if (material != null && !CarMeshes.IsShared(material)) Assert.IsTrue(generated.Contains(material), $"{material.name} 不是遊樂園登記的東西");
                var filter = r.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null && !CarMeshes.IsShared(filter.sharedMesh))
                    Assert.IsTrue(generated.Contains(filter.sharedMesh), $"{filter.sharedMesh.name} 不是遊樂園登記的東西");
            }
            List<string> names = generated.Select(o => o.name).ToList();
            Object.Destroy(_root.gameObject);
            yield return null;
            yield return null;
            for (int i = 0; i < generated.Count; i++) Assert.IsTrue(generated[i] == null, $"{names[i]} 沒有跟著地點刪掉");

            int before = CountAssets();
            for (int i = 0; i < 2; i++)
            {
                LocationRoot root = LocationTestUtil.BuildStandalone<AmusementParkLocation>(definition: _definition);
                yield return null;
                Assert.IsTrue(root.IsBuilt);
                Assert.Greater(CountAssets(), before);
                Object.Destroy(root.gameObject);
                yield return null;
                yield return null;
            }
            Assert.LessOrEqual(CountAssets(), before, "來回兩次之後，材質＋貼圖＋網格增加了：遊樂園的東西沒有刪乾淨");
        }

        static int CountAssets() => Resources.FindObjectsOfTypeAll<Material>().Length + Resources.FindObjectsOfTypeAll<Texture2D>().Length +
                                    Resources.FindObjectsOfTypeAll<Mesh>().Length;

        // ---- 11. 離開時還原天空和環境光 ----

        /// <summary>【自動測試】一個什麼都不設定的小房間（不碰天空、霧、環境光）。</summary>
        public sealed class PlainRoomLocation : LocationBuilder
        {
            public override void Build(LocationRoot root)
            {
                root.SetWalkable(new RectWalkableArea().AddArea(-1f, 1f, 0f, 2f));
                root.AddSpawn(LocationRoot.DefaultSpawnId, new Vector3(0f, 0f, 1f), 0f);
            }
        }

        [UnityTest]
        public IEnumerator LeavingThePark_RestoresTheSkyFogAndAmbient_SoTheNextPlaceLooksTheSameAsBefore()
        {
            LocationTestUtil.DestroyAllLocations();
            yield return null;
            yield return null;
            string before = RenderSettingsText();
            LocationRoot park = LocationTestUtil.BuildStandalone<AmusementParkLocation>(definition: _definition);
            yield return null;
            Assert.AreEqual(AmusementParkLighting.FogColor, RenderSettings.fogColor, "遊樂園裡是自己的霧");
            Assert.AreEqual(AmusementParkLighting.AmbientSky, RenderSettings.ambientSkyColor, "遊樂園裡是自己的環境光");
            Object.Destroy(park.gameObject);
            yield return null;
            yield return null;
            Assert.AreEqual(before, RenderSettingsText(), "離開遊樂園之後，天空、霧、環境光和進來之前一樣");
            // 進別的地點（自己不設定的小房間）：環境光和進遊樂園之前一樣
            LocationRoot room = LocationTestUtil.BuildStandalone<PlainRoomLocation>();
            yield return null;
            Assert.AreEqual(before, RenderSettingsText(), "進下一個地點之後，環境光和進遊樂園之前一樣");
            Object.Destroy(room.gameObject);
            yield return null;
        }

        static string RenderSettingsText() =>
            $"skybox={RenderSettings.skybox} fog={RenderSettings.fog} mode={RenderSettings.fogMode} color={RenderSettings.fogColor} start={RenderSettings.fogStartDistance} " +
            $"end={RenderSettings.fogEndDistance} density={RenderSettings.fogDensity} ambient={RenderSettings.ambientMode} sky={RenderSettings.ambientSkyColor} " +
            $"equator={RenderSettings.ambientEquatorColor} ground={RenderSettings.ambientGroundColor} intensity={RenderSettings.ambientIntensity}";

        // ---- 12. 坐觀覽車 ----

        [UnityTest]
        public IEnumerator Ride_TheParkMovesSoTheRideGondolaIsTheCabin_SlowlyAndSmoothly_ReachingTheTopInNinetySeconds()
        {
            yield return null;
            AmusementParkRide ride = _park.Ride;
            AmusementParkWheel wheel = _park.Wheel;
            int reachedTop = 0;
            ride.ReachedTop += () => reachedTop++;
            ride.ViewOverride = true;
            ride.ApplyView(true, force: true);
            Assert.IsTrue(ride.InGondolaView);
            Assert.IsTrue(ride.IsRiding, "鏡頭一進車廂就開始（流程沒有呼叫 Begin 時）");
            Assert.AreEqual(S.RideStartAngle, ride.RideAngle, 1e-3f, "從最高點前 60 度開始");
            // 第 0 台車廂在輪子上的位置剛好就是佈景：它的地板在佈景的原點；它自己藏起來，其他的都看得到
            Transform gondola = wheel.GondolaTransforms[S.RideGondolaIndex];
            Vector3 floor = gondola.position + Vector3.down * S.PivotToFloor;
            Assert.Less(Vector3.Distance(floor, S.GondolaSetOrigin), 0.002f, $"坐的那台車廂的地板 {floor} 和佈景 {S.GondolaSetOrigin} 對齊");
            Assert.IsFalse(wheel.GondolaRenderers[S.RideGondolaIndex].enabled, "坐的那台在園區的那一份藏起來");
            Assert.AreEqual(S.GondolaCount - 1, wheel.GondolaRenderers.Count(r => r.enabled));
            Assert.Greater(_park.World.position.y, -45f, "整個園區往下移（車廂在高處）");
            Assert.Less(_park.World.position.y, -20f);
            // 每一幀（1/90 秒）外面的景移動不到 0.5 公分；方向每秒只轉 1 度以內（沒有突然的加速）。
            // 方向用每秒取一次樣算：世界座標在 4 公里外，一幀 2.5 公釐的移動裡有約 0.2 公釐的浮點捨入，一幀一幀比的話量到的是捨入
            const float frame = 1f / 90f;
            Vector3 previous = _park.World.position, lastSample = previous, lastSampleStep = Vector3.zero;
            float worst = 0f, worstTurn = 0f;
            float elapsed = 0f;
            int frames = 0;
            while (ride.RideAngle < 0f && elapsed < 120f)
            {
                ride.Advance(frame);
                elapsed += frame;
                frames++;
                worst = Mathf.Max(worst, (_park.World.position - previous).magnitude);
                previous = _park.World.position;
                if (frames % 90 == 0)
                {
                    Vector3 step = _park.World.position - lastSample;
                    if (lastSampleStep.sqrMagnitude > 0f) worstTurn = Mathf.Max(worstTurn, Vector3.Angle(lastSampleStep, step));
                    lastSample = _park.World.position;
                    lastSampleStep = step;
                }
                Assert.Less(Vector3.Distance(gondola.position + Vector3.down * S.PivotToFloor, S.GondolaSetOrigin), 0.002f, "坐的那台車廂一直對齊佈景");
            }
            Debug.Log($"遊樂園：到最高點 {elapsed:F1} 秒；每幀最多移動 {worst * 100f:F2} 公分、方向每秒最多轉 {worstTurn:F2} 度");
            Assert.AreEqual(S.RideSecondsToTop, elapsed, 1f, "90 秒到最高點");
            Assert.AreEqual(1, reachedTop, "到最高點時發一次通知");
            Assert.Less(worst, 0.005f, "外面的景每幀移動不到 0.5 公分（每秒約 0.22 公尺）");
            Assert.Less(worstTurn, 1.0f, "方向每秒只轉 1 度以內");
            // 一直坐下去：到最低點（回到月台）停下來
            for (float t = 0f; t < 400f; t += 1f) ride.Advance(1f);
            Assert.AreEqual(S.RideEndAngle, ride.RideAngle, 1e-3f, "到最低點停下來");
            // 回到廣場：整個園區在原位，所有車廂都看得到，這一趟結束
            ride.ViewOverride = false;
            ride.ApplyView(false, force: false);
            Assert.AreEqual(Vector3.zero, _park.World.position);
            Assert.AreEqual(S.GondolaCount, wheel.GondolaRenderers.Count(r => r.enabled));
            Assert.IsFalse(ride.IsRiding, "離開車廂，這一趟結束（下次從頭開始）");
        }

        [UnityTest]
        public IEnumerator Ride_TheCameraInTheCabinSwitchesTheView_AndBackOnThePlazaItSwitchesBack()
        {
            yield return null;
            AmusementParkRide ride = _park.Ride;
            ride.ViewOverride = null;
            Camera camera = MeasureCamera();
            Render(camera, S.GondolaSetOrigin + new Vector3(0.3f, 1.2f, 0.5f), S.GondolaSetOrigin + new Vector3(-0.3f, 1.1f, -1f), 64, 36);
            Assert.IsTrue(ride.InGondolaView, "鏡頭在車廂裡：看到的是坐觀覽車的景");
            Assert.IsTrue(ride.IsRiding);
            Render(camera, new Vector3(0f, 1.5f, 1f), new Vector3(0f, 1.5f, 10f), 64, 36);
            Assert.IsFalse(ride.InGondolaView, "鏡頭回到廣場");
            Assert.AreEqual(Vector3.zero, _park.World.position);
        }

        [UnityTest]
        public IEnumerator Ride_CityLightsTurnOnOneByOne_OnTheWayToTheTop_AndNeverGoBackOff()
        {
            yield return null;
            AmusementParkRide ride = _park.Ride;
            float onThePlaza = ride.Coverage;
            Assert.AreEqual(S.LightsOnAtStart, onThePlaza, 1e-3f);
            ride.Advance(120f);
            Assert.Greater(ride.Coverage, onThePlaza, "在廣場上待著，城市的燈慢慢亮起來");
            float atBoarding = ride.Coverage;
            ride.ViewOverride = true;
            ride.ApplyView(true, force: true);
            float last = ride.Coverage, fastest = 0f;
            for (float t = 0f; t < S.RideSecondsToTop + 25f; t += 0.5f)
            {
                ride.Advance(0.5f);
                Assert.GreaterOrEqual(ride.Coverage, last, "燈只會一直亮起來，不會熄掉");
                fastest = Mathf.Max(fastest, (ride.Coverage - last) / 0.5f);
                last = ride.Coverage;
            }
            Debug.Log($"遊樂園：上車時亮了 {atBoarding:P0}，最高點後 {ride.Coverage:P0}；一盞燈從暗到亮最快 {S.LightFadeWidth / fastest:F1} 秒");
            Assert.GreaterOrEqual(ride.Coverage, S.LightsOnAtTop - 0.01f, "過了最高點，城市的燈幾乎都亮了");
            Assert.GreaterOrEqual(S.LightFadeWidth / fastest, 1.5f, "每一盞燈慢慢亮起來（至少 1.5 秒）");
            Material lights = _park.Materials.Lights;
            Assert.AreEqual(ride.Coverage, lights.GetFloat("_Coverage"), 1e-4f, "燈點的材質用同一個比例");
            Assert.GreaterOrEqual(lights.GetFloat("_WavePeriod"), 8f, "亮度起伏的週期至少 8 秒（很慢、不閃）");
        }

        // ---- 13. 車廂裡的臉 ----

        /// <summary>
        /// 車廂裡兩個人的臉要看得清楚（交辦第 3 節）：膚色的測試球（半徑 0.1、sRGB (224, 172, 150)、標準 Lit）放在她坐著的臉的位置，
        /// 從玩家坐著的眼睛（1.2 公尺）看過去，亮的那一半平均亮度 ≥ 下限、不過曝、偏暖（紅 ≥ 藍）。外面是在最高點附近的景。
        /// </summary>
        [UnityTest]
        public IEnumerator Gondola_TheFacesAreLitByASoftWarmLamp()
        {
            yield return null;
            AmusementParkRide ride = _park.Ride;
            ride.ViewOverride = true;
            ride.ApplyView(true, force: true);
            ride.Advance(S.RideSecondsToTop - 5f);
            SeatSpot her = Seat(S.GondolaSeatHeroineName), player = Seat(S.GondolaSeatPlayerName);
            Vector3 herFace = FaceOf(her), playerFace = FaceOf(player);
            SkinSphere(herFace);
            SkinSphere(playerFace);
            Camera camera = MeasureCamera();
            yield return WarmUp(camera, S.GondolaSetOrigin + new Vector3(0.2f, 1.2f, 0.3f));
            Vector3 eye = new Vector3(player.HipsPoint.x, 1.2f, player.HipsPoint.z) - player.FacingDirection * 0.02f;
            (float lit, float redOverBlue) = MeasureSphere(camera, eye, herFace);
            Vector3 herEye = new Vector3(her.HipsPoint.x, 1.2f, her.HipsPoint.z);
            (float litPlayer, float _) = MeasureSphere(camera, herEye, playerFace);
            Debug.Log($"遊樂園：車廂裡她的臉（測試球）亮的一半 {lit:F1}（紅 ÷ 藍 {redOverBlue:F2}）、玩家的臉 {litPlayer:F1}");
            Assert.GreaterOrEqual(lit, FaceBrightnessMin, $"她的臉 {lit:F1} 太暗");
            Assert.LessOrEqual(lit, FaceBrightnessMax, $"她的臉 {lit:F1} 太亮");
            Assert.GreaterOrEqual(litPlayer, FaceBrightnessMin, $"玩家的臉 {litPlayer:F1} 太暗");
            Assert.GreaterOrEqual(redOverBlue, 0.95f, "車廂裡是暖色的光");
            Light lamp = _park.GondolaLamp;
            Assert.AreEqual(LightShadows.None, lamp.shadows, "車廂的燈不投影子");
            Assert.Greater(lamp.color.r, lamp.color.b, "暖色");
            Transform photo = _park.GondolaPhotoCamera;
            Assert.IsNotNull(photo, "車廂裡拍照的建議鏡頭");
            Assert.GreaterOrEqual(photo.position.y, 1.2f - 1e-4f);
            Assert.LessOrEqual(Mathf.Asin(photo.forward.y) * Mathf.Rad2Deg, 10f, "拍照的鏡頭不往上仰");
        }

        /// <summary>臉（測試球）的下限、上限：0–255 的亮度（sRGB 的 Rec.709 加權）。量測值見測試的記錄。</summary>
        const float FaceBrightnessMin = 80f;
        const float FaceBrightnessMax = 200f;

        static Vector3 FaceOf(SeatSpot seat)
        {
            Vector3 hips = seat.HipsPoint;
            return new Vector3(hips.x, seat.SurfaceHeight + 0.70f, hips.z) + seat.FacingDirection * 0.04f;
        }

        // ---- 14. 道具 ----

        [UnityTest]
        public IEnumerator Props_CorkGunsPrizesAndHandCrepes_AreSeparateNamedObjects_ReadyForTheGameplay()
        {
            yield return null;
            // 軟木塞槍：兩把，平放在槍台上，槍口朝獎品，各有一個槍口的子物件，沒有碰撞體
            S.Stall stall = S.ShootingStall;
            Vector3 intoStall = -stall.Facing;
            Vector3[] stands = { S.ShootingPlayer, S.ShootingHeroine };
            for (int i = 0; i < 2; i++)
            {
                Transform gun = _park.CorkGuns[i];
                Assert.AreEqual(S.CorkGunNames[i], gun.name);
                Assert.IsTrue(gun.IsChildOf(_root.transform));
                Assert.IsNotNull(gun.GetComponent<MeshRenderer>());
                Assert.IsNull(gun.GetComponentInChildren<Collider>(), "槍還沒有碰撞體（之後接玩法的任務加）");
                Transform muzzle = gun.Find(S.CorkGunNames[i] + S.MuzzleSuffix);
                Assert.IsNotNull(muzzle, "槍口的子物件");
                Assert.Greater(Vector3.Dot(muzzle.forward, intoStall), 0.9f, "槍口朝獎品");
                Bounds b = gun.GetComponent<MeshRenderer>().bounds;
                Assert.AreEqual(stall.CounterHeight, b.min.y, 0.02f, "平放在槍台上");
                Assert.Less(Mathf.Abs(gun.position.z - stands[i].z), 0.15f, $"第 {i + 1} 把在{(i == 0 ? "玩家" : "她")}的前面");
                float length = Vector3.Dot(b.size, new Vector3(Mathf.Abs(intoStall.x), 0f, Mathf.Abs(intoStall.z)));
                Assert.That(length, Is.InRange(S.CorkGunLength - 0.05f, S.CorkGunLength + 0.08f), "槍長");
            }
            // 獎品：群組底下三層、每層 8 個，每個是獨立的物件，原點在架子的頂面上
            Transform prizes = _park.Prizes;
            Assert.AreEqual(S.PrizeGroupName, prizes.name);
            Assert.AreEqual(S.PrizeStepTops.Length * S.PrizesPerRow, prizes.childCount);
            for (int row = 1; row <= S.PrizeStepTops.Length; row++)
                for (int i = 1; i <= S.PrizesPerRow; i++)
                {
                    Transform prize = prizes.Find(S.PrizeName(row, i));
                    Assert.IsNotNull(prize, "找不到 " + S.PrizeName(row, i));
                    Assert.AreEqual(S.PrizeStepTops[row - 1], prize.position.y, 0.005f, prize.name + " 放在它那一層的頂面");
                    Assert.IsNotNull(prize.GetComponent<MeshRenderer>());
                    Assert.IsNull(prize.GetComponentInChildren<Collider>());
                    Assert.That(prize.position.x, Is.InRange(S.PrizeShelfFrontX, stall.BackX), prize.name + " 在攤位裡");
                }
            // 拿在手上的可麗餅：兩個，先藏起來
            Assert.AreEqual(2, _park.HandCrepes.Count);
            for (int i = 0; i < 2; i++)
            {
                Transform crepe = _park.HandCrepes[i];
                Assert.AreEqual(S.HandCrepeNames[i], crepe.name);
                Assert.IsFalse(crepe.gameObject.activeSelf, "先藏起來");
                Assert.IsNotNull(crepe.GetComponent<MeshRenderer>());
            }
        }

        // ---- 15. 會動的東西 ----

        [UnityTest]
        public IEnumerator MovingThings_AreSlow_HaveMotionVectors_AndNothingInTheMovingWorldIsStatic()
        {
            yield return null;
            AmusementParkRide ride = _park.Ride;
            float a0 = ride.PlazaWheelAngle;
            ride.Advance(1f / 90f);
            float perFrame = Mathf.DeltaAngle(a0, ride.PlazaWheelAngle);
            Assert.Greater(perFrame, 0f, "觀覽車在轉");
            Assert.Less(perFrame, 0.01f, "觀覽車每幀轉不到 0.01 度（一圈 9 分鐘）");
            Assert.GreaterOrEqual(S.SwingTowerRevolutionSeconds, 30f, "鞦韆塔一圈至少 30 秒");
            foreach (MeshRenderer r in _park.World.GetComponentsInChildren<MeshRenderer>(true))
            {
                Assert.IsFalse(r.gameObject.isStatic, r.name + "：World 會整個移動，不能標成靜態");
                Assert.AreEqual(MotionVectorGenerationMode.Object, r.motionVectorGenerationMode, r.name + " 要有物件的移動向量");
            }
            Material lights = _park.Materials.Lights;
            Assert.IsTrue(HasPass(lights, "HbTransparentMotionVectors"), "燈點的著色器要有透明物的移動向量 pass");
            Assert.AreEqual(AmusementParkMaterials.LightsShaderName, lights.shader.name);
            Assert.AreEqual(AmusementParkMaterials.SkyShaderName, _park.Materials.Sky.shader.name);
        }

        static bool HasPass(Material m, string pass)
        {
            for (int i = 0; i < m.passCount; i++)
                if (m.GetPassName(i) == pass) return true;
            return false;
        }

        // ---- 量亮度的小工具（同 AquariumPlayTests） ----

        void SkinSphere(Vector3 at)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "【自動測試】膚色的測試球";
            _people.Add(go);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.position = at;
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
            Assert.IsNotNull(type);
            Component data = go.GetComponent(type) ?? go.AddComponent(type);
            type.GetProperty("renderPostProcessing").SetValue(data, true);
            return _measureCamera;
        }

        static IEnumerator WarmUp(Camera camera, Vector3 eye)
        {
            for (int i = 0; i < 300; i++)
            {
                Render(camera, eye, eye + Vector3.back * 3f, 64, 36);
                Render(camera, eye, eye + Vector3.forward * 3f, 64, 36);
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

        static (float lit, float redOverBlue) MeasureSphere(Camera camera, Vector3 eye, Vector3 sphere)
        {
            Color32[] pixels = Render(camera, eye, sphere);
            var hits = new List<Color32>();
            for (int y = 0; y < MeasureHeight; y++)
                for (int x = 0; x < MeasureWidth; x++)
                {
                    Ray ray = camera.ViewportPointToRay(new Vector3((x + 0.5f) / MeasureWidth, (y + 0.5f) / MeasureHeight, 0f));
                    Vector3 oc = ray.origin - sphere;
                    float b = Vector3.Dot(oc, ray.direction);
                    float disc = b * b - (oc.sqrMagnitude - 0.01f);
                    if (disc < 0f || -b - Mathf.Sqrt(disc) < 0f) continue;
                    hits.Add(pixels[y * MeasureWidth + x]);
                }
            Assert.Greater(hits.Count, 1000, "畫面裡看得到測試球");
            List<Color32> lit = hits.OrderByDescending(Luma).Take(hits.Count / 2).ToList();
            float red = (float)lit.Average(p => (double)p.r), blue = (float)lit.Average(p => (double)p.b);
            return ((float)lit.Average(p => (double)Luma(p)), red / Mathf.Max(blue, 1e-3f));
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

        /// <summary>從 start 開始的最短路程（每 5 公分一格、八個方向）。</summary>
        static Dictionary<(int, int), float> PathLengths(System.Func<Vector3, bool> canStand, Vector3 start)
        {
            var dist = new Dictionary<(int, int), float>();
            var open = new SortedSet<(float d, int x, int z)>();
            (int sx, int sz) = Cell(start);
            dist[(sx, sz)] = 0f;
            open.Add((0f, sx, sz));
            var moves = new[] { (1, 0, 1f), (-1, 0, 1f), (0, 1, 1f), (0, -1, 1f), (1, 1, 1.4142f), (1, -1, 1.4142f), (-1, 1, 1.4142f), (-1, -1, 1.4142f) };
            while (open.Count > 0)
            {
                (float d, int x, int z) = open.Min;
                open.Remove(open.Min);
                if (d > dist[(x, z)] + 1e-4f) continue;
                foreach ((int dx, int dz, float cost) in moves)
                {
                    var next = (x + dx, z + dz);
                    if (!canStand(Point(next))) continue;
                    float nd = d + cost * GridStep;
                    if (dist.TryGetValue(next, out float old) && old <= nd) continue;
                    dist[next] = nd;
                    open.Add((nd, next.Item1, next.Item2));
                }
            }
            return dist;
        }

        static bool Reaches(System.Func<Vector3, bool> canStand, HashSet<(int, int)> reachable, Vector3 target)
        {
            if (!canStand(target)) return false;
            (int cx, int cz) = Cell(target);
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    (int, int) c = (cx + dx, cz + dz);
                    if (!reachable.Contains(c)) continue;
                    Vector3 from = Point(c);
                    bool clear = true;
                    for (int k = 0; k <= 4 && clear; k++) clear = canStand(Vector3.Lerp(from, target, k / 4f));
                    if (clear) return true;
                }
            return false;
        }

        static bool AimableFrom(Component target, HashSet<(int, int)> reachable, System.Func<Vector3, bool> canStand)
        {
            Vector3 point = target.GetComponent<Collider>().bounds.center;
            (int cx, int cz) = Cell(point);
            int span = Mathf.RoundToInt(1.5f / GridStep);
            for (int dx = -span; dx <= span; dx += 2)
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
            return false;
        }
    }
}
