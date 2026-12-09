using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
using S = Homebound.Runtime.Locations.ArcadeSpec;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 電玩場所（地點 arcade，第八批 W2-F）實際建出來之後：共通檢查；定義檔和 prefab；start、heroine_start；三個活動點（id 照合約、
    /// 兩個人站得到、不重疊、看得到要看的東西、拍照的鏡頭）；夾娃娃機「之後可以玩」的結構；音樂遊戲的兩組按鈕；拍貼機裡面；
    /// 凳子（座位）；人坐滿、站滿時走得到每個活動點；臉的亮度；會動的光很慢；沒有文字、酒、兒童、賭博的東西；效能的上限；
    /// 來回建、刪沒有留下資源；離開時還原環境光。
    /// </summary>
    public class ArcadePlayTests
    {
        const string Folder = "Assets/Homebound/Content/Locations/Arcade/";

        LocationRoot _root;
        LocationDefinition _definition;
        readonly List<GameObject> _people = new List<GameObject>();
        readonly List<Object> _testAssets = new List<Object>();
        Camera _measureCamera;

        [UnitySetUp]
        public IEnumerator BuildArcade()
        {
            _definition = LocationTestUtil.LoadAsset<LocationDefinition>(Folder + "Arcade.asset");
            Assert.IsNotNull(_definition, "找不到電玩場所的定義檔 " + Folder + "Arcade.asset");
            LocationTestUtil.ClearScene();
            _root = LocationTestUtil.BuildStandalone<ArcadeLocation>(definition: _definition);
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
            if (_measureCamera != null) Object.DestroyImmediate(_measureCamera.gameObject);
            foreach (Object o in _testAssets) if (o != null) Object.DestroyImmediate(o);
            _testAssets.Clear();
            LocationTestUtil.DestroyAllLocations();
        }

        static string Lines(IEnumerable<string> items) => string.Join("\n", items);

        ActivitySpot Spot(string id)
        {
            ActivitySpot spot = ActivitySpot.Find(_root.transform, id);
            Assert.IsNotNull(spot, "找不到活動點 " + id);
            return spot;
        }

        SeatSpot[] Seats() => _root.GetComponentsInChildren<SeatSpot>();

        // ---- 1. 共通檢查 ----

        [UnityTest]
        public IEnumerator PassesTheLocationAudit_AndTheWalkableAreaDoesNotCutThroughSolids()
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

        // ---- 2. 定義檔、prefab ----

        [UnityTest]
        public IEnumerator Definition_IsThePublicArcadeWithPassengers_AndThePrefabOnlyHasTheRoot()
        {
            yield return null;
            Assert.AreEqual("arcade", _definition.id);
            Assert.AreEqual("電玩場所", _definition.displayName);
            Assert.AreEqual(LocationPrivacy.Public, _definition.privacy);
            Assert.IsTrue(_definition.hasPassengers, "電玩場所有背景人物");
            CollectionAssert.IsEmpty(_definition.Validate());
            GameObject prefab = _definition.prefab;
            Assert.IsNotNull(prefab);
            var prefabRoot = prefab.GetComponent<LocationRoot>();
            Assert.IsNotNull(prefabRoot);
            Assert.AreSame(_definition, prefabRoot.Definition, "prefab 記得自己的定義檔");
            Assert.IsNotNull(prefab.GetComponent<ArcadeLocation>());
            Assert.AreEqual(1, prefab.GetComponents<LocationBuilder>().Length);
            Assert.AreEqual(0, prefab.transform.childCount, "prefab 只有根物件，幾何在進入 Play Mode 時才建");

            LocationTestUtil.DestroyAllLocations();
            yield return null;
            LocationRoot fromPrefab = Homebound.Runtime.GameRoot.CreateLocation(_definition);
            yield return null;
            Assert.IsTrue(fromPrefab.IsBuilt);
            Assert.AreEqual("arcade", fromPrefab.Id);
            Assert.AreEqual(3, ActivitySpot.All(fromPrefab.transform).Count);
            Assert.AreEqual(S.Stools.Length, fromPrefab.GetComponentsInChildren<SeatSpot>().Length);
            Assert.IsNotNull(fromPrefab.FindSpawn(S.HeroineStartSpawnId));
        }

        // ---- 3. 出生點 ----

        [UnityTest]
        public IEnumerator StartAndHeroineStart_AreSideBySide_InsideTheDoor_AndWalkable()
        {
            yield return null;
            LocationSpawnPoint start = _root.FindSpawn(LocationRoot.DefaultSpawnId);
            LocationSpawnPoint heroine = _root.FindSpawn(S.HeroineStartSpawnId);
            Assert.IsNotNull(start);
            Assert.IsNotNull(heroine);
            Assert.AreEqual(2, _root.Spawns.Count);
            Assert.AreSame(heroine, LocationSwitcher.HeroineSpotFor(_root), "換地點時她站在 heroine_start");
            Assert.IsTrue(_root.Walkable.Contains(start.Position));
            Assert.IsTrue(_root.Walkable.Contains(heroine.Position));
            Assert.Greater(Vector3.Dot(start.Facing * Vector3.forward, Vector3.forward), 0.999f, "start 面向店內（背對門）");
            Assert.Greater(Vector3.Dot(heroine.Facing * Vector3.forward, start.Facing * Vector3.forward), 0.999f, "她面向同一邊");
            float apart = Vector3.Distance(start.Position, heroine.Position);
            Assert.That(apart, Is.InRange(0.7f, 0.9f), "並肩相距 0.7–0.9 公尺");
            Assert.AreEqual(1.0f, start.Position.z, 1e-3f, "start 在店門內側 1.0 m");
            Collider door = _root.GetComponentsInChildren<Collider>().Single(c => c.name == "店門");
            Vector3 behind = start.Position - start.Facing * Vector3.forward * S.ExitBehindStart;
            Assert.Less(Mathf.Abs(door.bounds.center.x - behind.x), 0.01f, "門在 start 的正後方");
            Assert.That(behind.z, Is.InRange(door.bounds.min.z - 0.01f, door.bounds.max.z + 0.01f));
            HashSet<(int, int)> reachable = Flood(p => _root.Walkable.Contains(p), start.Position);
            Assert.IsTrue(Reaches(p => _root.Walkable.Contains(p), reachable, heroine.Position));
        }

        // ---- 4. 活動點 ----

        [UnityTest]
        public IEnumerator ActivitySpots_AreTheThreeContractIds_Valid_Reachable_AndClearOfProps()
        {
            yield return null;
            List<ActivitySpot> all = ActivitySpot.All(_root.transform);
            CollectionAssert.AreEquivalent(new[] { "crane_game", "rhythm_game", "photo_booth" }, all.Select(a => a.ActivityId), "活動點的 id 一個字都不能改");
            LocationSpawnPoint start = _root.FindSpawn(LocationRoot.DefaultSpawnId);
            HashSet<(int, int)> reachable = Flood(p => _root.Walkable.Contains(p), start.Position);
            Dictionary<(int, int), float> distance = Distances(p => _root.Walkable.Contains(p), start.Position);
            foreach (ActivitySpot a in all)
            {
                string who = a.ActivityId;
                List<string> problems = a.Validate();
                Assert.IsEmpty(problems, Lines(problems));
                Assert.IsFalse(a.IsSeated, $"{who}：站著的活動");
                Vector3 player = a.PlayerStand.position, heroine = a.HeroineStand.position;
                Assert.IsTrue(_root.Walkable.Contains(player), $"{who}：玩家的位置在可走範圍內");
                Assert.IsTrue(_root.Walkable.Contains(heroine), $"{who}：她的位置在可走範圍內");
                Assert.IsTrue(Reaches(p => _root.Walkable.Contains(p), reachable, player), $"{who}：從 start 走得到玩家的位置");
                Assert.IsTrue(Reaches(p => _root.Walkable.Contains(p), reachable, heroine), $"{who}：從 start 走得到她的位置");
                float route = RouteTo(distance, player);
                Debug.Log($"電玩場所：從 start 走到 {who} 約 {route:F1} 公尺（格子路線）");
                Assert.LessOrEqual(route, 60f, $"{who}：路程不超過 60 公尺");
                Assert.GreaterOrEqual(Vector3.Distance(player, heroine), CharacterPresence.DefaultKeepOutRadius + 0.05f, $"{who}：玩家站在她走路的範圍外（R13）");
                // 兩個人的位置都沒有和道具重疊（站著的人：半徑 0.18、高 0.10–1.70 的膠囊）
                foreach ((string label, Vector3 p) in new[] { ("玩家", player), ("她", heroine) })
                {
                    Collider[] hits = Physics.OverlapCapsule(p + Vector3.up * 0.28f, p + Vector3.up * 1.52f, 0.18f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    Collider hit = hits.FirstOrDefault(c => c.transform.IsChildOf(_root.transform) && c.bounds.max.y > 0.05f && c.name != "地板");
                    Assert.IsNull(hit, $"{who}：{label}站的位置和 {hit?.name} 重疊");
                }
                // 面向要看的東西
                Vector3 toLook = a.LookTarget.position - player;
                toLook.y = 0f;
                Assert.Greater(Vector3.Dot(a.PlayerStand.forward, toLook.normalized), 0.5f, $"{who}：玩家面向要看的東西");
                toLook = a.LookTarget.position - heroine;
                toLook.y = 0f;
                Assert.Greater(Vector3.Dot(a.HeroineStand.forward, toLook.normalized), 0.5f, $"{who}：她面向要看的東西");
                // 拍照的鏡頭看得到她的上半身（中間沒有實心的東西）
                Vector3 chest = new Vector3(heroine.x, 1.25f, heroine.z);
                Assert.IsFalse(Physics.Linecast(a.PhotoCamera.position, chest, out RaycastHit block, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                    $"{who}：拍照的鏡頭看她被 {block.collider?.name} 擋住");
                Assert.GreaterOrEqual(a.PhotoCamera.position.y, ActivitySpot.MinPhotoCameraHeight);
            }
        }

        /// <summary>從玩家的眼睛看得到要看的東西：音樂遊戲的螢幕、拍貼機的鏡頭中間沒有東西；夾娃娃機第一個打到的是那一台的玻璃櫃（正面）。</summary>
        [UnityTest]
        public IEnumerator FromThePlayersEye_TheThingToLookAtIsInPlainSight()
        {
            yield return null;
            foreach (ActivitySpot a in ActivitySpot.All(_root.transform))
            {
                Vector3 eye = a.PlayerStand.position + Vector3.up * LocationAudit.EyeHeight;
                Vector3 target = a.LookTarget.position;
                bool blocked = Physics.Linecast(eye, target, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                if (a.ActivityId == S.CraneActivityId)
                {
                    Assert.IsTrue(blocked, "夾娃娃機：看的東西在玻璃櫃裡");
                    Assert.AreEqual(ArcadeCranes.CraneSolidName, hit.collider.name);
                    S.CraneSlot slot = S.ActivityCrane;
                    Assert.Less(Vector3.Distance(hit.collider.bounds.center, slot.ToWorld(new Vector3(0f, S.CraneHeight / 2f, S.CraneDepth / 2f))), 0.05f, "打到的是活動點那一台");
                    Assert.Less(Mathf.Abs(hit.point.x - slot.Front.x), 0.02f, "打到的是正面（玻璃）");
                    Assert.Greater(hit.point.y, S.CraneBaseTop, "視線從玻璃櫃進去，不是被下面的機櫃擋住");
                }
                else
                {
                    Assert.IsFalse(blocked, $"{a.ActivityId}：從玩家的眼睛看 {target}，被 {(blocked ? hit.collider.name : "")} 擋住");
                }
            }
        }

        // ---- 夾娃娃機的結構 ----

        [UnityTest]
        public IEnumerator CraneGame_HasAPlayableStructure_ClawOnRails_SeparatePrizes_StickButtonAndExit()
        {
            yield return null;
            var machine = _root.GetComponentInChildren<ArcadeCraneMachine>();
            Assert.IsNotNull(machine);
            Assert.AreEqual(S.CraneMachineName, machine.name);
            Assert.AreEqual(1, _root.GetComponentsInChildren<ArcadeCraneMachine>().Length, "只有活動點那一台有獨立的零件");
            Assert.AreEqual(S.CraneRailZName, machine.RailZ.name);
            Assert.AreEqual(S.CraneRailXName, machine.RailX.name);
            Assert.AreEqual(S.CraneClawName, machine.Claw.name);
            Assert.AreSame(machine.transform, machine.RailZ.parent, "crane_rail_z 掛在機台底下");
            Assert.AreSame(machine.RailZ, machine.RailX.parent, "crane_rail_x 掛在 crane_rail_z 底下（橫樑帶著台車前後走）");
            Assert.AreSame(machine.RailX, machine.Claw.parent, "crane_claw 掛在 crane_rail_x 底下");
            Assert.AreSame(machine.RailX, machine.Cable.parent);
            Assert.AreEqual(3, machine.Arms.Count, "三爪");
            foreach (Transform arm in machine.Arms)
            {
                Assert.AreSame(machine.Claw, arm.parent);
                StringAssert.StartsWith(S.CraneClawArmPrefix, arm.name);
                Assert.IsNotNull(arm.GetComponent<MeshRenderer>());
            }
            foreach (Transform t in new[] { machine.RailZ, machine.RailX, machine.Claw, machine.Joystick, machine.Button, machine.ExitFlap })
                Assert.IsNotNull(t.GetComponent<MeshRenderer>(), $"{t.name} 是自己有外觀的物件");
            Assert.AreEqual(S.CraneJoystickName, machine.Joystick.name);
            Assert.AreEqual(S.CraneButtonName, machine.Button.name);
            Assert.AreEqual(S.CraneExitName, machine.Exit.name);
            Assert.AreEqual(S.CraneHoleName, machine.Hole.name);
            Assert.AreEqual(S.CranePrizesName, machine.Prizes.name);
            Assert.GreaterOrEqual(machine.Prizes.childCount, 5, "獎品各自是獨立的物件");
            // 活動點那一台在玩家的正前方
            ActivitySpot crane = Spot(S.CraneActivityId);
            Vector3 toMachine = machine.transform.position - crane.PlayerStand.position;
            toMachine.y = 0f;
            Assert.Less(toMachine.magnitude, 0.75f);
            Assert.Greater(Vector3.Dot(crane.PlayerStand.forward, machine.transform.forward), 0.99f, "玩家面向玻璃櫃");

            // 玻璃櫃裡面（機台座標）：爪子、獎品都在裡面
            var inside = new Bounds(new Vector3(0f, (S.CraneBaseTop + S.CraneCaseTop) / 2f, S.CraneDepth / 2f), new Vector3(S.CraneWidth - 0.04f, S.CraneCaseTop - S.CraneBaseTop, S.CraneDepth - 0.06f));
            Assert.IsTrue(inside.Contains(machine.ClawLocal), "爪子平常在玻璃櫃裡");
            Vector3 home = machine.ClawLocal;
            Assert.AreEqual(S.CraneClawHome.x, home.x, 0.01f);
            Assert.AreEqual(S.CraneClawHome.y, home.z, 0.01f);
            // 軌道移到四個角，爪子（含三支爪的範圍）都還在玻璃櫃裡；高度不變
            foreach ((float x, float z) in new[] { (S.CraneTravelXMin, S.CraneTravelZMin), (S.CraneTravelXMax, S.CraneTravelZMin), (S.CraneTravelXMin, S.CraneTravelZMax), (S.CraneTravelXMax, S.CraneTravelZMax), (9f, -9f) })
            {
                machine.PlaceGantry(x, z);
                foreach (Renderer r in machine.Claw.GetComponentsInChildren<Renderer>())
                {
                    Bounds b = r.bounds;
                    foreach (Vector3 corner in new[] { b.min, b.max })
                        Assert.IsTrue(inside.Contains(machine.transform.InverseTransformPoint(corner)), $"軌道在 ({x}, {z}) 時 {r.name} 跑出玻璃櫃");
                }
                Assert.AreEqual(S.CraneClawRestY, machine.Claw.position.y, 1e-3f);
            }
            machine.PlaceGantry(S.CraneClawHome.x, S.CraneClawHome.y);
            // 獎品：在獎品台上、在玻璃櫃裡、不壓到洞
            foreach (Transform prize in machine.Prizes)
            {
                StringAssert.StartsWith(S.CranePrizePrefix, prize.name);
                var r = prize.GetComponent<MeshRenderer>();
                Assert.IsNotNull(r);
                Bounds b = r.bounds;
                Vector3 bottom = machine.transform.InverseTransformPoint(new Vector3(b.center.x, b.min.y, b.center.z));
                Assert.AreEqual(S.CraneBedHeight, b.min.y, 0.01f, $"{prize.name} 放在獎品台上");
                Assert.IsTrue(inside.Contains(machine.transform.InverseTransformPoint(b.min)) && inside.Contains(machine.transform.InverseTransformPoint(b.max)), $"{prize.name} 在玻璃櫃裡");
                Assert.IsFalse(S.CraneHole.Contains(new Vector2(bottom.x, bottom.z)), $"{prize.name} 壓在洞上");
            }
            // 搖桿和按鈕在操作面板上、取出口在機櫃正面
            Assert.AreEqual(S.CranePanelTop, machine.Joystick.position.y, 0.01f);
            Assert.That(machine.Exit.position.y, Is.InRange(S.CraneExitBottom, S.CraneExitTop));
            Assert.Less(machine.transform.InverseTransformPoint(machine.Exit.position).z, 0.01f, "取出口在正面");
        }

        // ---- 音樂遊戲 ----

        [UnityTest]
        public IEnumerator RhythmGame_TwoSetsOfFiveButtons_InFrontOfEachPerson_AndTheScreenFacesThem()
        {
            yield return null;
            ActivitySpot rhythm = Spot(S.RhythmActivityId);
            Transform machine = _root.GetComponentsInChildren<Transform>().Single(t => t.name == S.RhythmMachineName);
            Transform playerButtons = machine.Find(S.RhythmPlayerButtonsName);
            Transform heroineButtons = machine.Find(S.RhythmHeroineButtonsName);
            Assert.IsNotNull(playerButtons);
            Assert.IsNotNull(heroineButtons);
            foreach ((Transform group, Transform stand) in new[] { (playerButtons, rhythm.PlayerStand), (heroineButtons, rhythm.HeroineStand) })
            {
                Assert.AreEqual(S.RhythmButtonsPerPlayer, group.childCount, $"{group.name}：5 顆按鈕");
                Assert.AreEqual(stand.position.x, group.position.x, 0.02f, $"{group.name} 在 {stand.name} 的正前方");
                Assert.That(group.position.z - stand.position.z, Is.InRange(0.4f, 0.8f), $"{group.name} 在手伸得到的地方");
                foreach (Transform button in group)
                {
                    Bounds b = button.GetComponent<MeshRenderer>().bounds;
                    Assert.AreEqual(S.RhythmButtonDiameter, b.size.x, 0.005f, $"{button.name} 直徑 100 mm");
                    Assert.That(b.min.y, Is.InRange(S.RhythmConsoleTop - 0.01f, S.RhythmConsoleTop + 0.03f), $"{button.name} 在面板上");
                }
            }
            Transform screen = machine.Find(S.RhythmScreenName);
            Assert.IsNotNull(screen);
            Mesh mesh = screen.GetComponent<MeshFilter>().sharedMesh;
            Vector3 normal = screen.TransformDirection(mesh.normals[0]);
            Vector3 toPeople = ((rhythm.PlayerStand.position + rhythm.HeroineStand.position) / 2f + Vector3.up * 1.5f) - screen.GetComponent<Renderer>().bounds.center;
            Assert.Greater(Vector3.Dot(normal, toPeople.normalized), 0.85f, "螢幕朝著兩個人");
            Assert.Less(Vector3.Distance(screen.GetComponent<Renderer>().bounds.center, rhythm.LookTarget.position), 0.05f, "兩個人看的就是螢幕的中心");
        }

        // ---- 拍貼機 ----

        [UnityTest]
        public IEnumerator PhotoBooth_TheyStandInsideTheBooth_FacingTheLens_WithTheGlowingBackdropBehind()
        {
            yield return null;
            ActivitySpot photo = Spot(S.PhotoActivityId);
            Transform booth = _root.GetComponentsInChildren<Transform>().Single(t => t.name == S.PhotoBoothName);
            Transform lens = booth.Find(S.PhotoLensName);
            Transform backdrop = booth.Find(S.PhotoBackdropName);
            Assert.IsNotNull(lens);
            Assert.IsNotNull(backdrop);
            Assert.IsNotNull(booth.Find(S.PhotoScreenName), "鏡頭下面的小螢幕（抽象的圖案）");
            Assert.Less(Vector3.Distance(photo.PhotoCamera.position, lens.position), 0.02f, "拍照的鏡頭就是機器的鏡頭");
            Assert.AreEqual(S.PhotoLensHeight, photo.PhotoCamera.position.y, 0.01f);
            S.BoothSlot slot = S.ActivityBooth;
            foreach (Transform stand in new[] { photo.PlayerStand, photo.HeroineStand })
            {
                Vector3 p = stand.position;
                Assert.That(p.x, Is.InRange(slot.XMin + S.PhotoSideWall, slot.XMax - S.PhotoSideWall), $"{stand.name} 在拍貼機的兩面牆中間");
                Assert.That(p.z, Is.InRange(slot.Origin.z, slot.CameraFaceZ), $"{stand.name} 在背景板和鏡頭之間");
                Assert.Greater(Vector3.Dot(stand.forward, Vector3.forward), 0.99f, $"{stand.name} 面向鏡頭");
                // 背後是背景板
                Vector3 chest = p + Vector3.up * 1.2f;
                Assert.IsTrue(Physics.Raycast(chest, Vector3.back, out RaycastHit hit, 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
                Assert.AreEqual(ArcadePhotoBooths.BoothSolidName, hit.collider.name);
                Assert.Less(hit.distance, 1.0f, "背景板就在背後");
            }
            Renderer glow = backdrop.GetComponent<Renderer>();
            Assert.IsTrue(glow.sharedMaterial.IsKeywordEnabled("_EMISSION"), "背景板是發光的柔光板");
            Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, glow.shadowCastingMode);
            // 拉上的布簾：平常關掉（入口是開的，走得進去）；打開時蓋住整個入口
            Transform closed = booth.Find(S.PhotoCurtainClosedName);
            Assert.IsNotNull(closed, "拍照時可以拉上的布簾");
            Assert.IsFalse(closed.gameObject.activeSelf, "平常是綁起來的（入口開著）");
            closed.gameObject.SetActive(true);
            Bounds curtain = closed.GetComponent<Renderer>().bounds;
            Assert.LessOrEqual(curtain.min.z, slot.Origin.z + S.PhotoEntranceFrom + 0.01f);
            Assert.GreaterOrEqual(curtain.max.z, slot.Origin.z + S.PhotoEntranceTo - 0.01f);
            Assert.AreEqual(slot.EntranceSideX, curtain.center.x, 0.08f, "布簾掛在入口那一側");
            closed.gameObject.SetActive(false);
        }

        // ---- 凳子（座位） ----

        [UnityTest]
        public IEnumerator Stools_AreSeats_FollowTheSeatRules_AndCanBeAimedAt()
        {
            yield return null;
            SeatSpot[] seats = Seats();
            Assert.AreEqual(S.Stools.Length, seats.Length);
            HashSet<(int, int)> reachable = Flood(p => _root.Walkable.Contains(p), _root.FindSpawn(LocationRoot.DefaultSpawnId).Position);
            foreach (SeatSpot seat in seats)
            {
                string label = $"{seat.name} {seat.SitPosition:F2}";
                Assert.AreEqual(S.SeatObjectName, seat.name);
                Assert.AreEqual(TrainCarSpec.SeatSurfaceHeight, seat.SurfaceHeight, 1e-3f, label + " 的座面高");
                float depth = seat.transform.lossyScale.z;
                Assert.That(depth, Is.InRange(0.40f, 0.46f), label + " 座墊深");
                float knees = Vector3.Dot(seat.HipsPoint - seat.SeatCenter, seat.FacingDirection) + 0.362f;
                Assert.GreaterOrEqual(knees, depth / 2f + 0.03f - 1e-4f, label + " 膝蓋要在座墊前緣前面 3 公分以上");
                Assert.IsTrue(_root.Walkable.Contains(seat.StandPosition), label + " 站起來的位置在可走範圍內");
                Assert.IsTrue(Reaches(p => _root.Walkable.Contains(p), reachable, seat.StandPosition), label + " 站起來走得回 start");
                Assert.IsTrue(LocationAudit.CanAimAt(_root.Walkable, seat), label + " 對得到準心");
                Assert.IsTrue(seat.CanSit(out string why), label + " 不能坐：" + why);
                // 座墊前緣的下面沒有更突出的東西：前緣外 1–8 公分、地板到座墊底下沒有碰撞體
                Vector3 front = seat.SeatCenter + seat.FacingDirection * (depth / 2f + 0.045f);
                Collider[] below = Physics.OverlapBox(new Vector3(front.x, (seat.SurfaceHeight - S.StoolCushionThickness) / 2f, front.z),
                    new Vector3(0.18f, (seat.SurfaceHeight - S.StoolCushionThickness) / 2f - 0.01f, 0.035f), Quaternion.LookRotation(seat.FacingDirection), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                Assert.IsEmpty(below.Where(c => c.transform.IsChildOf(_root.transform) && c.name != "地板"), label + " 前緣的下面有東西凸出來");
            }
        }

        // ---- 人坐滿、站滿時 ----

        /// <summary>
        /// 她站在 heroine_start、每個站位都有人、每張凳子都坐了人：從 start 照樣走得到每個活動點玩家的位置；
        /// 她走到某個活動點她的位置時，玩家的位置不在任何人的走路範圍裡（站得進去）。
        /// </summary>
        [UnityTest]
        public IEnumerator WithEverySpotTaken_ThePlayerCanStillReachEveryActivity()
        {
            yield return null;
            foreach (SeatSpot seat in Seats()) SeatedPerson<PassengerPresence>("【自動測試】坐著的人", seat);
            foreach (PassengerSpot spot in _root.PassengerSpots) StandingPerson<PassengerPresence>("【自動測試】站著的人", spot.Position);
            LocationSpawnPoint start = _root.FindSpawn(LocationRoot.DefaultSpawnId);
            CharacterPresence heroine = StandingPerson<CharacterPresence>("【自動測試】她", _root.FindSpawn(S.HeroineStartSpawnId).Position);
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();
            System.Func<Vector3, bool> canStand = p => _root.Walkable.Contains(p) && PlayerSpace.IsFree(p);
            Assert.IsTrue(canStand(start.Position), "start 沒有被擋住");
            HashSet<(int, int)> reachable = Flood(canStand, start.Position);
            foreach (ActivitySpot a in ActivitySpot.All(_root.transform))
            {
                Assert.IsTrue(Reaches(canStand, reachable, a.PlayerStand.position), $"人站滿、坐滿時走不到 {a.ActivityId} 玩家的位置");
                // 她走到活動點她的位置
                heroine.transform.position = a.HeroineStand.position;
                Physics.SyncTransforms();
                Assert.IsTrue(PlayerSpace.IsFree(a.PlayerStand.position), $"她站在 {a.ActivityId} 她的位置時，玩家的位置在別人的範圍裡");
                heroine.transform.position = _root.FindSpawn(S.HeroineStartSpawnId).Position;
                Physics.SyncTransforms();
            }
        }

        // ---- 「離開」 ----

        [UnityTest]
        public IEnumerator Exit_BehindStart_CanBeAimedAtFromStart()
        {
            yield return null;
            LocationSpawnPoint start = _root.FindSpawn(LocationRoot.DefaultSpawnId);
            Vector3 center = start.Position - start.Facing * Vector3.forward * 1.0f + Vector3.up * 1.2f;
            Assert.Less(Vector3.Distance(center, S.ExitCenter), 1e-3f);
            LocationExit exit = LocationExit.Create(_root.transform, "離開", center, new Vector3(1.4f, 2.4f, 0.4f));
            exit.transform.rotation = start.Facing;
            Physics.SyncTransforms();
            Assert.IsTrue(LocationAudit.CanAimAt(_root.Walkable, exit), "從走得到的地方對得到「離開」");
            Vector3 eye = start.Position + Vector3.up * LocationAudit.EyeHeight;
            Collider box = exit.GetComponent<Collider>();
            Assert.AreSame(exit, DesktopAim.FindTarget(new Ray(eye, (box.bounds.center - eye).normalized)), "站在 start 看「離開」");
            // 從夾娃娃機的活動點看過去沒有被擋住（走近了就按得到）
            ActivitySpot crane = Spot(S.CraneActivityId);
            Vector3 craneEye = crane.PlayerStand.position + Vector3.up * LocationAudit.EyeHeight;
            Assert.IsTrue(Physics.Raycast(craneEye, (box.bounds.center - craneEye).normalized, out RaycastHit hit, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
            Assert.AreSame(box, hit.collider, $"從夾娃娃機那裡看「離開」被 {hit.collider.name} 擋住");
            List<string> inside = LocationAudit.FindWalkableInsideSolids(_root, 0.05f, 10);
            Assert.IsEmpty(inside, Lines(inside));
            Object.Destroy(exit.gameObject);
        }

        // ---- 臉的亮度 ----

        /// <summary>
        /// 整體偏暗，但每個活動點上她的臉要被機台的光照到（交辦第 3 節）：膚色的測試球（半徑 0.1、中心在她站的位置上方 1.48、sRGB (224, 172, 150)、標準 Lit），
        /// 從玩家的眼睛（站的位置上方 1.5）轉頭看過去，亮的那一半的平均亮度（Rec.709，0–255，960 × 540，後製打開）；拍貼機另外從機器的鏡頭量。
        /// 下限是 2026-12-10 截圖確認過的值往下留一點；拍貼機要是最亮的（打光最好的地方），也不能過曝。
        /// </summary>
        [UnityTest]
        public IEnumerator FaceBrightness_EveryActivityLightsHerFace_AndThePhotoBoothIsTheBrightest()
        {
            yield return null;
            _root.GetComponent<ArcadeMotion>().Advance(20f);
            Camera camera = MeasureCamera();
            yield return WarmUp(camera);
            var results = new Dictionary<string, (float lit, float redOverBlue)>();
            foreach (ActivitySpot a in ActivitySpot.All(_root.transform))
            {
                Vector3 face = a.HeroineStand.position + Vector3.up * FaceHeight;
                GameObject sphere = SkinSphere(face);
                Vector3 eye = a.PlayerStand.position + Vector3.up * LocationAudit.EyeHeight;
                results[a.ActivityId] = MeasureSphere(camera, eye, face);
                Object.DestroyImmediate(sphere);
            }
            ActivitySpot photo = Spot(S.PhotoActivityId);
            Vector3 photoFace = photo.HeroineStand.position + Vector3.up * FaceHeight;
            GameObject photoSphere = SkinSphere(photoFace);
            (float lensLit, float lensRed) = MeasureSphere(camera, photo.PhotoCamera.position, photoFace);
            Object.DestroyImmediate(photoSphere);
            Debug.Log("電玩場所的臉（測試球亮的一半）：" + string.Join("、", results.Select(r => $"{r.Key} {r.Value.lit:F1}（紅 ÷ 藍 {r.Value.redOverBlue:F2}）"))
                + $"；從拍貼機的鏡頭看 {lensLit:F1}（紅 ÷ 藍 {lensRed:F2}）");
            Assert.GreaterOrEqual(results[S.CraneActivityId].lit, MinFaceCrane, "夾娃娃機前她的臉");
            Assert.GreaterOrEqual(results[S.RhythmActivityId].lit, MinFaceRhythm, "音樂遊戲前她的臉");
            Assert.GreaterOrEqual(results[S.PhotoActivityId].lit, MinFacePhoto, "拍貼機裡她的臉（從玩家的位置）");
            Assert.GreaterOrEqual(lensLit, MinFacePhotoLens, "拍貼機裡她的臉（從機器的鏡頭）");
            Assert.LessOrEqual(lensLit, 235f, "拍貼機的臉不能過曝成一片白");
            Assert.Greater(lensLit, results[S.CraneActivityId].lit, "拍貼機是臉最亮的地方");
            Assert.Greater(lensLit, results[S.RhythmActivityId].lit, "拍貼機是臉最亮的地方");
            foreach (var r in results) Assert.GreaterOrEqual(r.Value.redOverBlue, 0.75f, $"{r.Key}：臉不能藍成一片或紫成一片");
            Assert.GreaterOrEqual(lensRed, 0.75f);
        }

        public const float FaceHeight = 1.48f;
        /// <summary>下限（2026-12-10 量到：夾娃娃機約 185、音樂遊戲約 150、拍貼機從玩家的位置約 188、從鏡頭約 217；下限各往下留一點）。</summary>
        public const float MinFaceCrane = 140f;
        public const float MinFaceRhythm = 115f;
        public const float MinFacePhoto = 150f;
        public const float MinFacePhotoLens = 180f;

        // ---- 會動的光 ----

        /// <summary>
        /// 會動的東西都很慢（之後要在 VR 頭盔裡看）：霓虹燈條每幀（1/90 秒）變不到 0.5%、週期至少 8 秒；螢幕的貼圖每幀移動不到 0.1%（一個光條流過螢幕要好幾秒）；
        /// 螢幕的光的顏色每幀變不到 0.5%；畫出來的臉（音樂遊戲前的測試球）相鄰兩幀的平均亮度差 &lt; 1、一秒內 &lt; 6。
        /// </summary>
        [UnityTest]
        public IEnumerator MovingLightsAndScreens_ChangeSlowly_AndNothingFlickers()
        {
            yield return null;
            const float frame = 1f / 90f;
            var motion = _root.GetComponent<ArcadeMotion>();
            Assert.IsNotNull(motion);
            Assert.AreEqual(4, motion.NeonCount, "四種顏色的霓虹燈條");
            Assert.GreaterOrEqual(ArcadeMotion.NeonPeriod, 8f);
            Assert.GreaterOrEqual(ArcadeMotion.ScreenLightPeriod, 8f);
            for (float t = 0f; t < ArcadeMotion.NeonPeriod * 2f; t += 0.05f)
            {
                Assert.Less(Mathf.Abs(ArcadeMotion.NeonFactor(t + frame, 0.3f) - ArcadeMotion.NeonFactor(t, 0.3f)), 0.005f, $"t = {t:F2}：霓虹燈一幀變太多");
                Color a = ArcadeMotion.ScreenLightColor(t), b = ArcadeMotion.ScreenLightColor(t + frame);
                Assert.Less(Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b)), 0.005f, $"t = {t:F2}：螢幕的光一幀變太多");
            }
            Assert.Less(ArcadeMotion.ScreenScrollPerSecond * frame, 0.001f, "螢幕一幀移動不到 0.1%");
            float crossing = 0.5f / ArcadeMotion.ScreenScrollPerSecond;
            Debug.Log($"電玩場所：一個光條流過整個螢幕約 {crossing:F1} 秒");
            Assert.GreaterOrEqual(crossing, 5f);

            ActivitySpot rhythm = Spot(S.RhythmActivityId);
            Vector3 face = rhythm.HeroineStand.position + Vector3.up * FaceHeight;
            SkinSphere(face);
            Camera camera = MeasureCamera();
            motion.Advance(5f);
            yield return WarmUp(camera);
            Vector3 eye = rhythm.PlayerStand.position + Vector3.up * LocationAudit.EyeHeight;
            float worstFrame = 0f, worstSecond = 0f;
            foreach (float t in new[] { 3f, 7.9f, 12.4f })
            {
                motion.Advance(t);
                float f0 = MeasureSphere(camera, eye, face).lit;
                float v0 = Mean(Render(camera, eye, rhythm.LookTarget.position));
                motion.Advance(t + frame);
                float f1 = MeasureSphere(camera, eye, face).lit;
                float v1 = Mean(Render(camera, eye, rhythm.LookTarget.position));
                motion.Advance(t + 1f);
                float f2 = MeasureSphere(camera, eye, face).lit;
                worstFrame = Mathf.Max(worstFrame, Mathf.Abs(f1 - f0), Mathf.Abs(v1 - v0));
                worstSecond = Mathf.Max(worstSecond, Mathf.Abs(f2 - f0));
            }
            Debug.Log($"電玩場所：相鄰兩幀的平均亮度差最多 {worstFrame:F2}、一秒內臉的亮度差最多 {worstSecond:F2}");
            Assert.Less(worstFrame, 1f);
            Assert.Less(worstSecond, 6f);
        }

        // ---- 內容規則 ----

        static readonly string[] ForbiddenWords =
        {
            "酒", "啤", "wine", "beer", "sake", "whisk", "alcohol", "liquor", "cocktail", "bottle", "瓶",
            "兒童", "child", "kid", "baby", "嬰", "幼",
            "賭", "pachinko", "パチンコ", "柏青", "slot", "casino", "poker", "medal", "pusher", "推幣", "吃角子",
            "mirror", "鏡子", "monitor", "監視",
        };

        [UnityTest]
        public IEnumerator Nothing_IsNamedAfterAlcoholChildrenOrGambling_AndThereAreNoCamerasOrText()
        {
            yield return null;
            var names = new List<string>();
            foreach (Transform t in _root.GetComponentsInChildren<Transform>(true)) names.Add(t.name);
            foreach (Renderer r in _root.GetComponentsInChildren<Renderer>(true))
                foreach (Material material in r.sharedMaterials)
                {
                    if (material == null) continue;
                    names.Add(material.name);
                    if (material.mainTexture != null) names.Add(material.mainTexture.name);
                }
            foreach (MeshFilter f in _root.GetComponentsInChildren<MeshFilter>(true))
                if (f.sharedMesh != null) names.Add(f.sharedMesh.name);
            Assert.Greater(names.Count, 100);
            foreach (string name in names)
            {
                string lower = name.ToLowerInvariant();
                foreach (string word in ForbiddenWords)
                    Assert.IsFalse(lower.Contains(word), $"「{name}」的名字和不能有的東西有關（{word}）");
            }
            Assert.IsEmpty(_root.GetComponentsInChildren<Camera>(true), "地點裡不能有鏡頭（監視器、鏡子）");
            foreach (Component c in _root.GetComponentsInChildren<Component>(true))
            {
                if (c == null) continue;
                string type = c.GetType().Name;
                Assert.IsFalse(type.Contains("Text") || type.Contains("TMP"), $"{c.name} 上有文字元件 {type}");
            }
        }

        // ---- 效能、碰撞體 ----

        [UnityTest]
        public IEnumerator Budget_LightsRenderersTriangles_AndCollidersOnlyOnSolidsOrInteractables()
        {
            yield return null;
            Light[] lights = _root.GetComponentsInChildren<Light>(true);
            Light[] shadowed = lights.Where(l => l.shadows != LightShadows.None).ToArray();
            CollectionAssert.AreEquivalent(new[] { ArcadeLighting.AisleKeyName, ArcadeLighting.BackKeyName }, shadowed.Select(l => l.name), "會投影子的即時燈只有兩盞");
            Assert.LessOrEqual(lights.Length, S.MaxRealtimeLights, "即時燈最多 12 盞");
            MeshRenderer[] renderers = _root.GetComponentsInChildren<MeshRenderer>(true);
            long triangles = 0;
            int slots = 0;
            foreach (MeshRenderer r in renderers)
            {
                var f = r.GetComponent<MeshFilter>();
                if (f != null && f.sharedMesh != null)
                    for (int s = 0; s < f.sharedMesh.subMeshCount; s++) triangles += f.sharedMesh.GetIndexCount(s) / 3;
                slots += r.sharedMaterials.Length;
            }
            int colliders = _root.GetComponentsInChildren<Collider>().Length;
            Debug.Log($"電玩場所：即時燈 {lights.Length} 盞（投影子 {shadowed.Length} 盞）、MeshRenderer {renderers.Length} 個（材質槽 {slots}）、三角形 {triangles:N0}、碰撞體 {colliders} 個");
            Assert.LessOrEqual(renderers.Length, 220, "MeshRenderer 不超過 220 個（VENUE8）");
            Assert.LessOrEqual(triangles, 250000, "三角形不超過 25 萬（VENUE8）");
            Assert.AreEqual(1, _root.GetComponentsInChildren<ReflectionProbe>().Length);
            foreach (Collider c in _root.GetComponentsInChildren<Collider>())
            {
                bool interactable = c.GetComponentInParent<IInteractable>() != null;
                bool solid = c.transform.parent != null && c.transform.parent.name == ArcadeLocation.SolidsGroupName;
                Assert.IsTrue(interactable || solid, $"{c.name} 的碰撞體不是互動物件也不是實心物件");
            }
            Transform outside = _root.transform.Find(ArcadeLocation.ExteriorGroupName);
            Assert.IsNotNull(outside);
            Assert.IsNotEmpty(outside.GetComponentsInChildren<Renderer>(), "窗外有夜景");
            Assert.IsEmpty(outside.GetComponentsInChildren<Collider>(), "窗外的東西沒有碰撞體");
            // 九台夾娃娃機的玻璃櫃、獎品是合併的（每種材質一個 renderer）
            Assert.AreEqual(1, renderers.Count(r => r.name == "ArcadePrize"), "九台的獎品合併成一個");
            Assert.AreEqual(1, renderers.Count(r => r.name == "ArcadeCraneGlass"), "十台的玻璃合併成一個");
        }

        [UnityTest]
        public IEnumerator EverythingInside_IsInsideTheRoom()
        {
            yield return null;
            Bounds interior = S.InteriorBounds;
            Bounds envelope = interior;
            envelope.Expand(new Vector3(2f * S.OuterWallThickness, 0.25f, 2f * S.OuterWallThickness) + Vector3.one * 0.02f);
            interior.Expand(0.02f);
            foreach (Collider c in _root.GetComponentsInChildren<Collider>())
                Assert.IsTrue(envelope.Contains(c.bounds.min) && envelope.Contains(c.bounds.max), $"{c.name} 的碰撞體 {c.bounds} 超出店面（含牆）");
            foreach (SeatSpot seat in Seats()) Assert.IsTrue(interior.Contains(seat.transform.position));
            foreach (LocationSpawnPoint spawn in _root.Spawns) Assert.IsTrue(interior.Contains(spawn.Position + Vector3.up * 0.01f));
            foreach (PassengerSpot spot in _root.PassengerSpots) Assert.IsTrue(interior.Contains(spot.Position + Vector3.up * 0.01f));
            Transform inside = _root.transform.Find(ArcadeLocation.InteriorGroupName);
            foreach (Renderer r in inside.GetComponentsInChildren<Renderer>())
                Assert.IsTrue(envelope.Contains(r.bounds.min) && envelope.Contains(r.bounds.max), $"{r.name} 的範圍 {r.bounds} 超出店面（含牆）");
            foreach (Light light in _root.GetComponentsInChildren<Light>()) Assert.IsTrue(interior.Contains(light.transform.position), $"燈 {light.name} 在店裡");
            Assert.AreEqual(S.StandingSpots.Length, _root.PassengerSpots.Count);
            foreach (PassengerSpot spot in _root.PassengerSpots) Assert.AreEqual(PassengerPose.Stand, spot.Pose);
        }

        // ---- 釋放、還原 ----

        [UnityTest]
        public IEnumerator RebuildingTwice_LeavesNoMaterialsTexturesOrMeshesBehind()
        {
            var owned = _root.GetComponentInChildren<ApartmentOwnedAssets>();
            Assert.IsNotNull(owned);
            Assert.Greater(owned.Count, 50);
            var mine = new List<Object>();
            foreach (Renderer r in _root.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material material in r.sharedMaterials)
                    if (material != null && !CarMeshes.IsShared(material)) mine.Add(material);
                var filter = r.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null && !CarMeshes.IsShared(filter.sharedMesh)) mine.Add(filter.sharedMesh);
            }
            List<string> names = mine.Select(o => o.name).ToList();
            Object.Destroy(_root.gameObject);
            yield return null;
            yield return null;
            for (int i = 0; i < mine.Count; i++) Assert.IsTrue(mine[i] == null, $"{names[i]} 沒有跟著地點刪掉");

            int before = CountAssets();
            for (int i = 0; i < 2; i++)
            {
                LocationRoot root = LocationTestUtil.BuildStandalone<ArcadeLocation>(definition: _definition);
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
            return Resources.FindObjectsOfTypeAll<Material>().Length + Resources.FindObjectsOfTypeAll<Texture2D>().Length + Resources.FindObjectsOfTypeAll<Mesh>().Length;
        }

        /// <summary>
        /// 離開時還原天空和環境光（VENUE8 第 3 節）：先建咖啡廳、記下它的環境光和霧 → 刪掉 → 建電玩場所（環境光變成這裡的）→ 刪掉（還原）→ 再建咖啡廳，和第一次一模一樣；
        /// 而且電玩場所刪掉的那一刻就已經還原成進來之前的值。
        /// </summary>
        [UnityTest]
        public IEnumerator LeavingRestoresTheAmbientLightAndFog_TheNextLocationLooksTheSameAsBefore()
        {
            LocationTestUtil.DestroyAllLocations();
            yield return null;
            var cafeDef = LocationTestUtil.LoadAsset<LocationDefinition>("Assets/Homebound/Content/Locations/Cafe/Cafe.asset");
            Assert.IsNotNull(cafeDef);
            LocationRoot cafe = LocationTestUtil.BuildStandalone<CafeLocation>(definition: cafeDef);
            yield return null;
            ArcadeLocation.RenderState cafeState = ArcadeLocation.RenderState.Capture();
            Object.DestroyImmediate(cafe.gameObject);
            yield return null;

            ArcadeLocation.RenderState beforeArcade = ArcadeLocation.RenderState.Capture();
            LocationRoot arcade = LocationTestUtil.BuildStandalone<ArcadeLocation>(definition: _definition);
            yield return null;
            Assert.Less(Vector4.Distance(ArcadeLighting.AmbientSky, RenderSettings.ambientSkyColor), 1e-3f, "電玩場所自己的環境光");
            Assert.IsFalse(ArcadeLocation.RenderState.Capture().Equals(beforeArcade));
            Object.DestroyImmediate(arcade.gameObject);
            yield return null;
            Assert.IsTrue(ArcadeLocation.RenderState.Capture().Equals(beforeArcade), "電玩場所刪掉時還原成進來之前的環境光、霧、天空");

            cafe = LocationTestUtil.BuildStandalone<CafeLocation>(definition: cafeDef);
            yield return null;
            Assert.IsTrue(ArcadeLocation.RenderState.Capture().Equals(cafeState), "去過電玩場所之後，咖啡廳的環境光和第一次一樣");
            Object.DestroyImmediate(cafe.gameObject);
        }

        // ---- 量亮度的小工具（同 AquariumPlayTests） ----

        GameObject SkinSphere(Vector3 center)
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
            _testAssets.Add(material);
            return go;
        }

        Camera MeasureCamera()
        {
            if (_measureCamera != null) return _measureCamera;
            var go = new GameObject("【自動測試】量亮度的鏡頭");
            _measureCamera = go.AddComponent<Camera>();
            _measureCamera.enabled = false;
            _measureCamera.fieldOfView = 60f;
            _measureCamera.nearClipPlane = 0.05f;
            _measureCamera.farClipPlane = 600f;
            _measureCamera.clearFlags = CameraClearFlags.SolidColor;
            _measureCamera.backgroundColor = _root != null ? _root.CameraBackground : Color.black;
            System.Type type = System.Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            Assert.IsNotNull(type);
            Component data = go.GetComponent(type) ?? go.AddComponent(type);
            type.GetProperty("renderPostProcessing").SetValue(data, true);
            return _measureCamera;
        }

        static IEnumerator WarmUp(Camera camera)
        {
            for (int i = 0; i < 300; i++)
            {
                Render(camera, new Vector3(0f, 1.5f, 1f), new Vector3(0f, 1.5f, 6f), 64, 36);
                Render(camera, new Vector3(4.5f, 1.5f, 13f), new Vector3(5.9f, 1.5f, 15.5f), 64, 36);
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
            Assert.Greater(hits.Count, 500, "畫面裡看得到測試球");
            List<Color32> lit = hits.OrderByDescending(Luma).Take(hits.Count / 2).ToList();
            float red = (float)lit.Average(p => (double)p.r), blue = (float)lit.Average(p => (double)p.b);
            return ((float)lit.Average(p => (double)Luma(p)), red / Mathf.Max(blue, 1e-3f));
        }

        // ---- 假人、找路的小工具（同 CafePlayTests） ----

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
            return new HashSet<(int, int)>(Distances(canStand, start).Keys);
        }

        /// <summary>從 start 開始在每 5 公分一格的格點上往八個方向擴散，回傳走得到的格點和走過去的距離（公尺）。</summary>
        static Dictionary<(int, int), float> Distances(System.Func<Vector3, bool> canStand, Vector3 start)
        {
            var distance = new Dictionary<(int, int), float>();
            var queue = new SortedSet<(float, int, int)>();
            (int, int) first = Cell(start);
            Assert.IsTrue(canStand(Point(first)), $"起點 {start} 附近的格點不能站");
            distance[first] = 0f;
            queue.Add((0f, first.Item1, first.Item2));
            (int, int, float)[] moves = { (1, 0, 1f), (-1, 0, 1f), (0, 1, 1f), (0, -1, 1f), (1, 1, 1.4142f), (1, -1, 1.4142f), (-1, 1, 1.4142f), (-1, -1, 1.4142f) };
            while (queue.Count > 0)
            {
                (float d, int x, int z) = queue.Min;
                queue.Remove(queue.Min);
                if (d > distance[(x, z)] + 1e-5f) continue;
                foreach ((int dx, int dz, float cost) in moves)
                {
                    (int, int) next = (x + dx, z + dz);
                    float nd = d + cost * GridStep;
                    if (distance.TryGetValue(next, out float old) && old <= nd + 1e-5f) continue;
                    if (!canStand(Point(next))) continue;
                    distance[next] = nd;
                    queue.Add((nd, next.Item1, next.Item2));
                }
            }
            return distance;
        }

        /// <summary>走到 target 的格子路線長度（target 周圍一格內最近的格點，再加上最後一小段直線）。</summary>
        static float RouteTo(Dictionary<(int, int), float> distance, Vector3 target)
        {
            (int cx, int cz) = Cell(target);
            float best = float.PositiveInfinity;
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                    if (distance.TryGetValue((cx + dx, cz + dz), out float d))
                        best = Mathf.Min(best, d + Vector3.Distance(Point((cx + dx, cz + dz)), target));
            Assert.IsFalse(float.IsPositiveInfinity(best), $"走不到 {target}");
            return best;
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
    }
}
