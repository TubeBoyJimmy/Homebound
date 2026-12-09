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
using S = Homebound.Runtime.Locations.CinemaSpec;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 電影院（地點 cinema）實際建出來之後：
    /// <list type="bullet">
    /// <item>共通的合約：地點的共通檢查、可走範圍不穿過實心的東西；定義檔和 prefab；start、heroine_row 走得到；約會的兩個座位並肩、在最後一排靠中間走道；
    /// 每個座位對得到準心、站得起來、座面和膝蓋照她的坐姿；「離開」看得到；她站著、其他座位坐滿時玩家照樣坐得下、站得起來；
    /// 沒有文字、沒有跟酒、兒童、人像有關的東西；預算；來回建、刪不留下東西。</item>
    /// <item>這個地點特有的：從約會的座位看得到整個銀幕；銀幕（CinemaScreen）的段落、換段、循環、暫停；不閃（銀幕的平均亮度和跟著它的燈）；
    /// 臉的亮度（膚色的測試球）；排間的通道、走道、後面的橫走道的寬；出口的指示燈只是一個綠色的方塊；著色器畫出來的平均顏色和 AverageColor 一致。</item>
    /// <item>第八批（銀幕的大小和比例、階梯式的座位）：每一層地板的高度、玩家走到下面幾排時的高度（CinemaTiers）、畫面沒有被拉扁、
    /// 下面幾排的觀眾腳踩在自己那一排的地板上（要有乘客母版）、觀眾的人數和分布。</item>
    /// </list>
    /// 銀幕和燈的測試會關掉這兩個元件，用固定的時間步進自己推進（同一個時間永遠是同一個畫面）。
    /// 這個副本沒有角色模型：要看她坐下、看她的臉才驗得到的事（坐姿、低角度、她臉上的光）交辦的人在主專案驗。
    /// </summary>
    public class CinemaPlayTests
    {
        const string Folder = "Assets/Homebound/Content/Locations/Cinema/";
        /// <summary>取樣整個循環的時間步進（秒）。</summary>
        const float Step = 0.05f;

        LocationRoot _root;
        LocationDefinition _definition;
        /// <summary>測試自己建的假人、測試球：TearDown 只刪這些。</summary>
        readonly List<GameObject> _people = new List<GameObject>();
        readonly List<Material> _testMaterials = new List<Material>();
        Camera _measureCamera;

        [UnitySetUp]
        public IEnumerator BuildCinema()
        {
            _definition = LocationTestUtil.LoadAsset<LocationDefinition>(Folder + "Cinema.asset");
            Assert.IsNotNull(_definition, "找不到電影院的定義檔 " + Folder + "Cinema.asset");
            LocationTestUtil.ClearScene();
            _root = LocationTestUtil.BuildStandalone<CinemaLocation>(definition: _definition);
            yield return null;
            yield return new WaitForFixedUpdate();
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (GameObject person in _people)
                if (person != null) Object.DestroyImmediate(person);
            _people.Clear();
            if (_measureCamera != null) Object.DestroyImmediate(_measureCamera.gameObject);
            _measureCamera = null;
            foreach (Material m in _testMaterials) if (m != null) Object.DestroyImmediate(m);
            _testMaterials.Clear();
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

        CinemaLocation Builder => _root.GetComponent<CinemaLocation>();
        CinemaScreen Screen => Builder.Screen;
        CinemaScreenLight Follower => Builder.ScreenLight;
        Collider[] Colliders() => _root.GetComponentsInChildren<Collider>();

        /// <summary>銀幕和跟著它的燈改成由測試推進（關掉它們的 Update／LateUpdate）。</summary>
        void ManualTime()
        {
            Screen.enabled = false;
            Follower.enabled = false;
        }

        void Run(float seconds)
        {
            for (float t = 0f; t < seconds - 1e-4f; t += Step)
            {
                Screen.Advance(Step);
                Follower.Follow(Step);
            }
        }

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
            // 格子取細一點再查一次（排間的通道可走的那一條只有 0.36 m 寬）
            List<string> fine = LocationAudit.FindWalkableInsideSolids(_root, 0.05f, 40);
            Assert.IsEmpty(fine, Lines(fine));
            // 階梯：可走範圍底下的地板就是那裡的那一層（入口、她、約會的座位在 y = 0）
            foreach (Vector3 p in new[] { S.StartSpot, S.HeroineRowSpot, S.PlayerDateSeat.StandPosition, new Vector3(-5.0f, 0f, 9.5f), new Vector3(0f, 0f, 8.5f),
                         new Vector3(0f, 0f, 3.5f), new Vector3(5.0f, 0f, 4.6f), new Vector3(2.0f, 0f, 6.15f) })
            {
                Assert.IsTrue(_root.Walkable.Contains(p), $"{p} 在可走範圍內");
                float level = S.FloorAt(p.z);
                Assert.IsTrue(Physics.Raycast(new Vector3(p.x, level + 0.15f, p.z), Vector3.down, out RaycastHit floor, 1f), $"{p} 底下沒有地板");
                Assert.AreEqual(level, floor.point.y, 1e-3f, $"{p} 的地板不是 {level:F2}");
                Assert.AreEqual(CinemaHall.FloorName, floor.collider.name);
            }
            Assert.AreEqual(0f, S.FloorAt(S.StartSpot.z), 1e-6f);
        }

        // ---- 2. 定義檔、prefab ----

        [UnityTest]
        public IEnumerator Definition_IsThePublicCinemaWithPassengers_AndThePrefabReferencesTheShader()
        {
            yield return null;
            Assert.AreEqual("cinema", _definition.id);
            Assert.AreEqual("電影院", _definition.displayName);
            Assert.AreEqual(LocationPrivacy.Public, _definition.privacy);
            Assert.IsTrue(_definition.hasPassengers, "電影院有背景觀眾");
            CollectionAssert.IsEmpty(_definition.Validate());

            GameObject prefab = _definition.prefab;
            Assert.IsNotNull(prefab, "定義檔要指定 prefab");
            var prefabRoot = prefab.GetComponent<LocationRoot>();
            Assert.IsNotNull(prefabRoot, "prefab 的根物件要有 LocationRoot");
            Assert.AreSame(_definition, prefabRoot.Definition, "prefab 記得自己的定義檔");
            var builder = prefab.GetComponent<CinemaLocation>();
            Assert.IsNotNull(builder, "prefab 的根物件要有電影院的建造器");
            Assert.AreEqual(1, prefab.GetComponents<LocationBuilder>().Length, "只有一個建造器");
            Assert.AreEqual(0, prefab.transform.childCount, "prefab 只有根物件，幾何在進入 Play Mode 時才建");
            Material template = builder.ScreenTemplate;
            Assert.IsNotNull(template, "prefab 要引用銀幕的著色器的範本材質");
            Assert.AreEqual(CinemaMaterials.ScreenShaderName, template.shader.name);
            Assert.IsTrue(template.shader.isSupported, "銀幕的著色器在這台電腦不能用");
            Assert.IsTrue(template.enableInstancing, "範本材質要開 GPU instancing（VR 的單通道實例化變體才會留在建置裡）");

            // 從 prefab 建出來（和遊戲裡換地點一樣）
            LocationTestUtil.DestroyAllLocations();
            yield return null;
            LocationRoot fromPrefab = Homebound.Runtime.GameRoot.CreateLocation(_definition);
            yield return null;
            Assert.IsTrue(fromPrefab.IsBuilt);
            Assert.AreEqual("cinema", fromPrefab.Id);
            Assert.AreEqual(S.Seats.Length, fromPrefab.GetComponentsInChildren<SeatSpot>().Length);
            Assert.IsNotNull(fromPrefab.FindSpawn(S.HeroineRowSpawnId));
            var screen = fromPrefab.GetComponentInChildren<CinemaScreen>();
            Assert.IsNotNull(screen, "銀幕");
            Assert.AreEqual(template.shader, screen.GetComponent<MeshRenderer>().sharedMaterial.shader, "銀幕用範本的著色器");
            Assert.AreNotSame(template, screen.GetComponent<MeshRenderer>().sharedMaterial, "銀幕用的是範本的複本");
        }

        // ---- 3. 出生點 ----

        [UnityTest]
        public IEnumerator StartAndHeroineRow_Exist_AreWalkable_AndStartCanWalkToHeroineRow()
        {
            yield return null;
            LocationSpawnPoint start = _root.FindSpawn(LocationRoot.DefaultSpawnId);
            LocationSpawnPoint heroine = _root.FindSpawn(S.HeroineRowSpawnId);
            Assert.IsNotNull(start, "要有 start 出生點");
            Assert.IsNotNull(heroine, "要有 heroine_row 出生點");
            Assert.AreEqual(3, _root.Spawns.Count, "start、heroine_row，和讓約會座位正前方空著的 heroine_aisle");
            Assert.AreEqual(S.HeroineRowSpawnId, _root.Spawns.First(sp => sp.Id.StartsWith("heroine_")).Id, "沒指定時她用的是第一個：heroine_row");
            Assert.AreSame(heroine, LocationSwitcher.HeroineSpotFor(_root), "換地點時她站在 heroine_row");
            LocationSpawnPoint aisle = _root.FindSpawn(S.HeroineAisleSpawnId);
            Assert.IsNotNull(aisle, "要有 heroine_aisle 出生點");
            Assert.IsTrue(_root.Walkable.Contains(aisle.Position), "heroine_aisle 在可走範圍內");
            Assert.IsTrue(_root.Walkable.Contains(start.Position), "start 在可走範圍內");
            Assert.IsTrue(_root.Walkable.Contains(heroine.Position), "heroine_row 在可走範圍內");

            Vector3 forward = start.Facing * Vector3.forward;
            Assert.Greater(Vector3.Dot(forward, Vector3.forward), 0.999f, "start 面向廳裡（銀幕，背對出入口）");
            Assert.AreEqual(1.0f, start.Position.z, 1e-3f, "start 在出入口內側 1.0 m");
            // start 的正後方是出入口：那裡沒有牆
            Vector3 behind = start.Position - forward * S.ExitBehindStart + Vector3.up * S.ExitHeight;
            Assert.That(behind.x, Is.InRange(S.EntranceMinX, S.EntranceMaxX), "出入口在 start 的正後方");
            Assert.AreEqual(0f, behind.z, 1e-3f, "start 正後方 1.0 m 就是後牆");
            Collider screenCollider = Colliders().Single(c => c.name == CinemaHall.ScreenColliderName);
            Assert.Less(Vector3.Angle(forward, screenCollider.bounds.center - (start.Position + Vector3.up * LocationAudit.EyeHeight)), 15f, "一進門銀幕就在正前方");
            Assert.Less(Vector3.Distance(heroine.Position, start.Position), 1.6f, "她就在旁邊");
            Assert.IsFalse(Physics.Raycast(start.Position + Vector3.up * S.ExitHeight, -forward, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                "start 的正後方被擋住（出入口要在那裡）");
            Assert.Greater(Vector3.Dot(heroine.Facing * Vector3.forward, Vector3.forward), 0.999f, "heroine_row 面向銀幕");

            Vector3 end = Walk(_root.Walkable, S.PathToHeroineRow);
            Assert.Less(Vector3.Distance(end, heroine.Position), 0.02f);
            end = Walk(_root.Walkable, S.PathToPlayerSeat);
            Assert.Less(Vector3.Distance(end, DateSeat(S.PlayerDateSeatName).StandPosition), 0.02f);
            HashSet<(int, int)> reachable = Flood(p => _root.Walkable.Contains(p), start.Position);
            Assert.IsTrue(Reaches(p => _root.Walkable.Contains(p), reachable, heroine.Position), "從 start 走得到 heroine_row");
        }

        // ---- 4. 約會的座位（交辦的特有測試 1） ----

        [UnityTest]
        public IEnumerator DateSeats_AreSideBySide_InTheBackRowByTheCenterAisle_FacingTheScreen_AndHeroineRowIsBehindThem()
        {
            yield return null;
            SeatSpot her = DateSeat(S.HeroineDateSeatName);
            SeatSpot player = DateSeat(S.PlayerDateSeatName);
            Assert.GreaterOrEqual(Vector3.Dot(her.FacingDirection, player.FacingDirection), 0.98f, "兩個座位朝向相同（內積 ≥ 0.98）");
            Collider screen = Colliders().Single(c => c.name == CinemaHall.ScreenColliderName);
            foreach (SeatSpot seat in new[] { her, player })
            {
                Vector3 toScreen = screen.bounds.center - seat.SitPosition;
                toScreen.y = 0f;
                Assert.Greater(Vector3.Dot(seat.FacingDirection, toScreen.normalized), 0.95f, $"{seat.name} 面向銀幕");
            }
            float spacing = Vector3.Distance(her.SeatCenter, player.SeatCenter);
            Assert.That(spacing, Is.InRange(0.55f, 0.62f), $"兩個座位中心相距 {spacing:F3} m");
            // 最後一排：後面沒有別的座位；靠中間走道：同一排中間走道東邊的第一個是 date_seat_player，date_seat_heroine 緊鄰它（往裡面）
            SeatSpot[] seats = Seats();
            Assert.AreEqual(seats.Min(s => s.SitPosition.z), player.SitPosition.z, 1e-3f, "在最後一排");
            Assert.AreEqual(player.SitPosition.z, her.SitPosition.z, 1e-3f, "同一排");
            SeatSpot[] east = seats.Where(s => Mathf.Abs(s.SitPosition.z - player.SitPosition.z) < 0.01f && s.SitPosition.x > 0f).OrderBy(s => s.SitPosition.x).ToArray();
            Assert.AreSame(player, east[0], "date_seat_player 是中間走道東邊、靠走道的那一個");
            Assert.AreSame(her, east[1], "date_seat_heroine 在它旁邊（往裡面）");
            Assert.IsTrue(_root.Walkable.Contains(new Vector3(0f, 0f, player.SitPosition.z)), "旁邊就是中間走道");
            Assert.AreEqual(0f, player.SurfaceHeight - S.SeatHeight, 1e-4f, "約會的座位在 y = 0 那一層");

            LocationSpawnPoint heroine = _root.FindSpawn(S.HeroineRowSpawnId);
            float toHer = Vector3.Distance(her.SitPosition, heroine.Position), toPlayer = Vector3.Distance(player.SitPosition, heroine.Position);
            Debug.Log($"電影院：heroine_row 到 date_seat_heroine {toHer:F3} m、到 date_seat_player {toPlayer:F3} m；兩個座位相距 {spacing:F3} m");
            Assert.LessOrEqual(toHer, 1.0f, $"date_seat_heroine 離 heroine_row {toHer:F3} m");
            Assert.LessOrEqual(toPlayer, 1.0f, $"date_seat_player 離 heroine_row {toPlayer:F3} m");
            // heroine_row 在它們正後方的橫走道上：在兩個座位之間、在椅背後面，往後到後牆之間沒有座位
            Assert.That(heroine.Position.x, Is.InRange(Mathf.Min(her.SitPosition.x, player.SitPosition.x), Mathf.Max(her.SitPosition.x, player.SitPosition.x)));
            Collider backrest = Colliders().Where(c => c.name == CinemaSeating.BackrestName).OrderBy(c => c.bounds.center.z).First();
            Assert.Less(heroine.Position.z, backrest.bounds.min.z - 0.12f, "heroine_row 在最後一排椅背的後面");
            Assert.IsFalse(Physics.Raycast(heroine.Position + Vector3.up * 1.0f, Vector3.back, heroine.Position.z - 0.05f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                "heroine_row 後面到後牆之間沒有東西（橫走道）");
        }

        /// <summary>
        /// 乘客系統把觀眾放進來時：約會那兩個位子一定留空（在 heroine_row 的 1.2 公尺內），她旁邊的一個、走道對面的兩個也留空
        /// （heroine_row、heroine_aisle 的 1.2 公尺內）：約會座位兩邊都空著，不會被觀眾圍住。其他 65 個都可以坐。
        /// </summary>
        [UnityTest]
        public IEnumerator OnlyTheDateSeatsAndTheirNeighbours_AreKeptFreeOfBackgroundAudience()
        {
            yield return null;
            Vector3 row = _root.FindSpawn(S.HeroineRowSpawnId).Position;
            SeatSpot[] reserved = Seats().Where(s => Vector3.Distance(s.SitPosition, row) < PassengerCrowd.HeroineClearance).ToArray();
            Assert.AreEqual(3, reserved.Length, "heroine_row 1.2 m 內：約會的兩個和她旁邊的一個");
            Assert.IsTrue(reserved.Any(s => s.name == S.HeroineDateSeatName) && reserved.Any(s => s.name == S.PlayerDateSeatName));
            Vector3[] heroineSpots = _root.Spawns.Where(sp => sp.Id.StartsWith("heroine_")).Select(sp => sp.Position).ToArray();
            SeatSpot[] free = Seats().Where(s => heroineSpots.Any(p => Vector3.Distance(s.SitPosition, p) < PassengerCrowd.HeroineClearance)).ToArray();
            Assert.AreEqual(5, free.Length, "所有 heroine_* 出生點 1.2 m 內的座位：約會的兩個、她旁邊的一個、走道對面的兩個");
            SeatSpot player = DateSeat(S.PlayerDateSeatName);
            SeatSpot across = Seats().OrderBy(s => Vector3.Distance(s.SitPosition, player.SitPosition)).First(s => s.SitPosition.x < 0f);
            Assert.Contains(across, free, "走道對面的座位空著");
            Assert.IsTrue(free.All(s => Mathf.Abs(s.SitPosition.z - player.SitPosition.z) < 0.01f), "留空的都在最後一排");
            Assert.That(_root.PassengerSpots.Count, Is.InRange(0, 1), "站著的位置 0–1 個（交辦）");
            Vector3 start = _root.FindSpawn(LocationRoot.DefaultSpawnId).Position;
            foreach (PassengerSpot spot in _root.PassengerSpots)
            {
                Assert.AreEqual(PassengerPose.Stand, spot.Pose);
                foreach (Vector3 p in heroineSpots) Assert.GreaterOrEqual(Vector3.Distance(spot.Position, p), PassengerCrowd.HeroineClearance, "站著的位置離 heroine_* 出生點夠遠");
                Assert.GreaterOrEqual(Vector3.Distance(spot.Position, start), PassengerCrowd.PlayerStartClearance, "離 start 夠遠（乘客系統才會放人）");
                Assert.IsTrue(_root.Walkable.Contains(spot.Position), $"站著的位置 {spot.Position} 在地板上");
                Assert.Less(Vector3.Distance(spot.Position, start), 2.5f, "在入口旁邊");
            }
        }

        // ---- 5. 每個座位 ----

        [UnityTest]
        public IEnumerator EverySeat_CanBeAimedAt_StandsUpIntoTheWalkableArea_AndFitsHerSittingPose()
        {
            yield return null;
            SeatSpot[] seats = Seats();
            Assert.AreEqual(S.Seats.Length, seats.Length);
            Assert.That(seats.Length, Is.InRange(60, 90), "60–90 個座位（含約會的兩個，交辦）");
            HashSet<(int, int)> reachable = Flood(p => _root.Walkable.Contains(p), _root.FindSpawn(LocationRoot.DefaultSpawnId).Position);
            foreach (SeatSpot seat in seats)
            {
                string label = $"{seat.name} {seat.SitPosition:F2}";
                Assert.IsTrue(seat.name == S.SeatObjectName || seat.name == S.HeroineDateSeatName || seat.name == S.PlayerDateSeatName, label + " 的名稱");
                Assert.IsNotNull(seat.GetComponent<Collider>(), label + " 要有碰撞體");
                Assert.IsTrue(_root.Walkable.Contains(seat.StandPosition), label + $" 站起來的位置 {seat.StandPosition:F2} 不在可走範圍內");
                Assert.IsTrue(Reaches(p => _root.Walkable.Contains(p), reachable, seat.StandPosition), label + " 站起來之後走不回 start");
                Assert.IsTrue(LocationAudit.CanAimAt(_root.Walkable, seat), label + " 從可走範圍對不到準心");
                Assert.IsTrue(AimableFrom(seat, reachable, p => true), label + " 從 start 走得到的位置都對不到準心");
                Assert.IsTrue(seat.CanSit(out string reason), label + " 不能坐：" + reason);

                // 座面離那一排的地板 = 電車長椅的座面高；座墊深 0.40–0.46；膝蓋在前緣前面至少 3 公分
                float floor = S.FloorAt(seat.SitPosition.z);
                Assert.IsTrue(Physics.Raycast(new Vector3(seat.StandPosition.x, floor + 0.15f, seat.StandPosition.z), Vector3.down, out RaycastHit ground, 1f), label + " 前面沒有地板");
                Assert.AreEqual(floor, ground.point.y, 1e-3f, label + " 前面的地板不是那一排那一層");
                Assert.AreEqual(TrainCarSpec.SeatSurfaceHeight, seat.SurfaceHeight - floor, 1e-4f, label + " 的座面離那一排的地板");
                // 準心：真的站在那裡（眼睛在階梯上 1.5 m）也對得到
                Assert.IsTrue(AimableFromSteps(seat, reachable), label + " 站在階梯上（眼睛照那裡的地板）對不到準心");
                float depth = seat.transform.lossyScale.z;
                Assert.That(depth, Is.InRange(0.40f, 0.46f), label + " 的座墊深");
                float knee = Vector3.Dot(seat.HipsPoint - seat.SeatCenter, seat.FacingDirection) + 0.362f;
                Assert.GreaterOrEqual(knee, depth / 2f + 0.03f - 1e-4f, label + $"：膝蓋在前緣前面 {(knee - depth / 2f) * 100f:F1} 公分");
                Assert.Greater(Vector3.Dot(seat.FacingDirection, Vector3.forward), 0.999f, label + " 面向銀幕");
                Assert.Greater(Vector3.Dot(seat.StandPosition - seat.SitPosition, seat.FacingDirection), 0.4f, label + " 往前（排間的通道）站起來");
            }
        }

        /// <summary>座墊前緣的下面沒有比前緣更突出的東西：從座位前面、座墊底下的幾個高度往座位打線，打到的東西都不比座墊前緣突出；扶手、側板的碰撞體也是。</summary>
        [UnityTest]
        public IEnumerator NothingSticksOut_BelowTheCushionFrontEdge()
        {
            yield return null;
            foreach (SeatSpot seat in Seats())
            {
                float frontEdge = seat.SeatCenter.z + seat.transform.lossyScale.z / 2f;
                float floor = seat.SurfaceHeight - S.SeatHeight;
                foreach (float y in new[] { 0.05f, 0.20f, 0.33f })
                {
                    foreach (float sideways in new[] { -0.20f, 0f, 0.20f })
                    {
                        Vector3 origin = new Vector3(seat.SeatCenter.x + sideways, floor + y, frontEdge + 0.30f);
                        if (Physics.Raycast(origin, Vector3.back, out RaycastHit hit, 0.30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                            Assert.Fail($"{seat.name} {seat.SitPosition:F2}：座墊前緣下面（高 {y} m）有 {hit.collider.name} 突出 {0.30f - hit.distance:F3} m");
                    }
                }
            }
            foreach (Collider c in Colliders().Where(x => x.name == CinemaSeating.EndPanelName || x.name == CinemaSeating.BackrestName))
            {
                float rowFront = S.Seats.Where(s => Mathf.Abs(s.Center.z - c.bounds.center.z) < 0.6f).Max(s => s.Center.z) + S.CushionDepth / 2f;
                Assert.LessOrEqual(c.bounds.max.z, rowFront + 1e-3f, $"{c.name} 比座墊前緣突出");
            }
        }

        // ---- 6. 「離開」 ----

        [UnityTest]
        public IEnumerator Exit_BehindStart_CanBeAimedAtFromStart_AndIsInPlainSightFromTheDateSeat()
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

            SeatSpot player = DateSeat(S.PlayerDateSeatName);
            Vector3 dateEye = player.StandPosition + Vector3.up * LocationAudit.EyeHeight;
            foreach (float offset in new[] { 0f, -0.45f, 0.45f })
            {
                Vector3 target = box.bounds.center + exit.transform.right * offset;
                Vector3 direction = (target - dateEye).normalized;
                Assert.IsTrue(Physics.Raycast(dateEye, direction, out RaycastHit hit, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                    "從約會的座位往出入口看，什麼都沒打到");
                Assert.AreSame(box, hit.collider, $"從 date_seat_player 站起來的位置看「離開」（偏 {offset} m），被 {hit.collider.name} 擋住");
                if (offset == 0f) Debug.Log($"電影院：date_seat_player 站起來的位置到「離開」 {hit.distance:F2} m");
            }
            // 可走範圍不會讓鏡頭進到「離開」裡面；它沒有蓋到任何座位、站著的人的位置
            List<string> inside = LocationAudit.FindWalkableInsideSolids(_root, 0.05f, 10);
            Assert.IsEmpty(inside, Lines(inside));
            Bounds grown = box.bounds;
            grown.Expand(0.1f);
            foreach (SeatSpot seat in Seats()) Assert.IsFalse(grown.Intersects(seat.GetComponent<Collider>().bounds), $"座位 {seat.SitPosition} 伸進「離開」的範圍");
            foreach (PassengerSpot spot in _root.PassengerSpots) Assert.IsFalse(grown.Contains(spot.Position + Vector3.up), "站著的人的位置在「離開」的範圍裡");
            Object.Destroy(exit.gameObject);
        }

        // ---- 7. 她站著、其他座位坐滿 ----

        /// <summary>
        /// 她站在 heroine_row（走路範圍半徑 0.6 m）、其他 68 個座位都坐了觀眾、入口旁站著一個人的時候：
        /// 從 start 還走得到一個對得到 date_seat_player 準心的位置，坐得下、也站得起來；她坐到自己的位子之後也一樣，而且坐在旁邊看得到她。
        /// </summary>
        [UnityTest]
        public IEnumerator WithTheHeroineAtHerRow_AndEveryOtherSeatTaken_ThePlayerCanStillReachSitAndLeaveHisSeat()
        {
            yield return null;
            SeatSpot her = DateSeat(S.HeroineDateSeatName);
            SeatSpot player = DateSeat(S.PlayerDateSeatName);
            LocationSpawnPoint start = _root.FindSpawn(LocationRoot.DefaultSpawnId);
            LocationSpawnPoint row = _root.FindSpawn(S.HeroineRowSpawnId);
            foreach (SeatSpot seat in Seats())
            {
                if (seat == her || seat == player) continue;
                SeatedPerson<PassengerPresence>("【自動測試】坐著的觀眾", seat);
            }
            foreach (PassengerSpot spot in _root.PassengerSpots) StandingPerson<PassengerPresence>("【自動測試】站著的人", spot.Position);
            CharacterPresence heroine = StandingPerson<CharacterPresence>("【自動測試】她", row.Position);
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();

            System.Func<Vector3, bool> canStand = p => _root.Walkable.Contains(p) && PlayerSpace.IsFree(p);
            Assert.IsTrue(canStand(start.Position), "start 沒有被人擋住");
            HashSet<(int, int)> reachable = Flood(canStand, start.Position);
            Assert.IsTrue(AimableFrom(player, reachable, canStand), "她站在座位後面、觀眾坐滿時，從 start 走得到的地方都對不到 date_seat_player 的準心");
            Assert.IsTrue(player.CanSit(out string whyNot), "她站在 heroine_row 時不能坐 date_seat_player：" + whyNot);
            Assert.IsTrue(player.CanLeave(out whyNot), "她站在 heroine_row 時從 date_seat_player 站不起來：" + whyNot);
            Assert.IsTrue(Reaches(canStand, reachable, player.StandPosition), "站起來之後走得回 start");
            Assert.IsTrue(Reaches(canStand, reachable, new Vector3(S.EntranceCenterX, 0f, S.EntranceWallMargin + 0.05f)), "走得到出入口前");

            Object.DestroyImmediate(heroine.gameObject);
            SeatedPerson<CharacterPresence>("【自動測試】她", her);
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();
            reachable = Flood(canStand, start.Position);
            Assert.IsTrue(canStand(row.Position), "她坐下之後，heroine_row 那個位置空出來了");
            Assert.IsTrue(AimableFrom(player, reachable, canStand), "她坐著時對不到 date_seat_player 的準心");
            Assert.IsTrue(player.CanSit(out whyNot), "她坐著時不能坐 date_seat_player：" + whyNot);
            Assert.IsTrue(player.CanLeave(out whyNot), "她坐著時從 date_seat_player 站不起來：" + whyNot);
            // 坐在她旁邊往她看：中間沒有東西（扶手比肩膀低）
            Vector3 seatedEye = player.SitPosition + Vector3.up * FirstPersonController.SeatedEyeHeight;
            Vector3 herFace = her.HipsPoint;
            herFace.y = 1.0f;
            Assert.IsTrue(Physics.Linecast(seatedEye, herFace, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), "旁邊沒有人");
            Assert.IsNotNull(hit.collider.GetComponentInParent<CharacterPresence>(), $"從 date_seat_player 往旁邊看，被 {hit.collider.name} 擋住");
        }

        // ---- 8. 內容規則：名字、文字、鏡頭（交辦的特有測試 7） ----

        static readonly string[] ForbiddenWords =
        {
            // 酒
            "酒", "啤", "wine", "beer", "sake", "whisk", "alcohol", "liquor", "cocktail", "vodka", "brandy", "champagne", "bottle", "瓶", "高腳",
            // 兒童
            "兒童", "孩", "親子", "幼", "kid", "child", "toddler", "baby", "mascot", "吉祥物", "cartoon",
            // 人像、監視器、鏡子、海報、3D 眼鏡、文字
            "監視", "camera", "鏡子", "mirror", "poster", "海報", "照片", "photo", "人像", "portrait", "face", "glasses", "眼鏡", "logo", "text", "字",
        };
        static readonly Regex BarWord = new Regex(@"(^|[^a-z])(bar|pub|izakaya)([^a-z]|$)", RegexOptions.IgnoreCase);

        [UnityTest]
        public IEnumerator NothingIsNamedAfterAlcoholChildrenPortraitsCamerasOrMirrors_AndThereIsNoText()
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
                    if (material.mainTexture != null) names.Add(material.mainTexture.name);
                }
            }
            foreach (MeshFilter f in _root.GetComponentsInChildren<MeshFilter>(true))
                if (f.sharedMesh != null) names.Add(f.sharedMesh.name);
            Assert.Greater(names.Count, 60);
            foreach (string name in names)
            {
                string lower = name.ToLowerInvariant();
                foreach (string word in ForbiddenWords)
                    Assert.IsFalse(lower.Contains(word), $"「{name}」的名字跟酒、兒童、人像、監視器、鏡子、海報或文字有關（{word}）");
                Assert.IsFalse(BarWord.IsMatch(name), $"「{name}」的名字像酒吧");
            }
            Assert.IsEmpty(_root.GetComponentsInChildren<Camera>(true), "地點裡不能有鏡頭（監視器、鏡子）");
            foreach (Component c in _root.GetComponentsInChildren<Component>(true))
            {
                if (c == null) continue;
                string type = c.GetType().Name;
                Assert.IsFalse(type.Contains("Text") || type.Contains("TMP") || type.Contains("Canvas") || type.Contains("Sprite"), $"{c.name} 上有文字或圖片的元件 {type}：電影院裡不能有任何文字");
            }
            // 銀幕和裝飾底下沒有任何文字元件；出口的指示燈只是一個綠色的方塊（沒有子物件、沒有貼圖）
            Transform screen = _root.GetComponentsInChildren<Transform>(true).Single(t => t.name == CinemaHall.ScreenPictureName);
            Assert.AreEqual(0, screen.childCount, "銀幕的畫面沒有子物件");
            Transform sign = _root.GetComponentsInChildren<Transform>(true).Single(t => t.name == CinemaHall.ExitSignName);
            Assert.AreEqual(0, sign.childCount, "出口的指示燈沒有任何子物件（文字、圖案）");
            Material signMaterial = sign.GetComponent<MeshRenderer>().sharedMaterial;
            Assert.AreEqual(1, sign.GetComponent<MeshRenderer>().sharedMaterials.Length);
            Assert.IsNull(signMaterial.GetTexture("_BaseMap"), "出口的指示燈沒有貼圖（不能有字或人形的圖案）");
            Assert.IsNull(signMaterial.GetTexture("_EmissionMap"), "出口的指示燈沒有發光貼圖");
            Assert.IsTrue(signMaterial.IsKeywordEnabled("_EMISSION"), "出口的指示燈會發光");
            Color glow = signMaterial.GetColor("_EmissionColor");
            Assert.Greater(glow.g, glow.r * 2f, "綠色");
            Assert.Greater(glow.g, glow.b * 1.5f, "綠色");
            Assert.AreEqual(CarMeshes.Cube, sign.GetComponent<MeshFilter>().sharedMesh, "只是一個方塊");
        }

        // ---- 9. 預算、碰撞體 ----

        [UnityTest]
        public IEnumerator Budget_SixLightsOrFewer_NoShadowLights_RenderersAndTriangles_AndCollidersOnlyOnSolidsOrInteractables()
        {
            yield return null;
            Light[] lights = _root.GetComponentsInChildren<Light>(true);
            Light[] shadowed = lights.Where(l => l.shadows != LightShadows.None).ToArray();
            Assert.LessOrEqual(lights.Length, 6, "即時燈最多 6 盞（交辦）");
            Assert.LessOrEqual(shadowed.Length, 1, "會投影子的燈最多 1 盞（交辦）");
            foreach (Collider c in Colliders())
            {
                bool interactable = c.GetComponentInParent<IInteractable>() != null;
                bool solid = c.transform.parent != null && c.transform.parent.name == CinemaLocation.SolidsGroupName;
                Assert.IsTrue(interactable || solid, $"{c.name} 的碰撞體不是互動物件也不是實心物件");
            }
            Assert.AreEqual(1, _root.GetComponentsInChildren<ReflectionProbe>().Length, "一個反射探針");
            int renderers = _root.GetComponentsInChildren<MeshRenderer>().Length;
            long triangles = 0;
            foreach (MeshFilter f in _root.GetComponentsInChildren<MeshFilter>())
                if (f.sharedMesh != null)
                    for (int s = 0; s < f.sharedMesh.subMeshCount; s++) triangles += f.sharedMesh.GetIndexCount(s) / 3;
            Debug.Log($"電影院：MeshRenderer {renderers} 個、子網格 {SubMeshes()} 個、三角形 {triangles} 個、即時燈 {lights.Length} 盞（投影子 {shadowed.Length} 盞）、碰撞體 {Colliders().Length} 個");
            Assert.LessOrEqual(renderers, 160, "MeshRenderer 最多 160 個（裝飾零件要依材質合併）");
            Assert.LessOrEqual(triangles, 150000, "三角形最多 15 萬");
            // 座椅很多：座墊、椅背、扶手、椅腳全部依材質合併；座位本身（SeatSpot）是看不見的方塊（只有碰撞體），座位變多 Renderer 也不會跟著變多
            SeatSpot[] seats = _root.GetComponentsInChildren<SeatSpot>();
            Assert.AreEqual(S.Seats.Length, seats.Length);
            foreach (SeatSpot seat in seats) Assert.IsNull(seat.GetComponent<Renderer>(), $"{seat.name}：座位本身不畫（座墊畫在合併的網格裡）");
            Assert.LessOrEqual(renderers, 60, "全部的 Renderer 都依材質合併（舊的 35 席：72 個）");
            foreach (Renderer r in _root.GetComponentsInChildren<Renderer>())
                if (r.sharedMaterial != null && r.sharedMaterial.shader.name == CinemaMaterials.ScreenShaderName)
                    Assert.AreEqual(ShadowCastingMode.Off, r.shadowCastingMode, $"{r.name} 不投影子");
        }

        // ---- 10. 釋放 ----

        /// <summary>來回建、刪兩次（像換地點那樣），材質、貼圖、網格的數量不會增加；範本材質（資產）不會被刪掉。</summary>
        [UnityTest]
        public IEnumerator RebuildingTwice_LeavesNoMaterialsTexturesOrMeshesBehind()
        {
            var owned = _root.GetComponentInChildren<ApartmentOwnedAssets>();
            Assert.IsNotNull(owned, "電影院產生的材質、貼圖、網格要登記給 ApartmentOwnedAssets");
            Assert.Greater(owned.Count, 30);
            var mine = new List<Object>();
            foreach (Renderer r in _root.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material material in r.sharedMaterials)
                    if (material != null && !CarMeshes.IsShared(material)) mine.Add(material);
                var filter = r.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null && !CarMeshes.IsShared(filter.sharedMesh)) mine.Add(filter.sharedMesh);
            }
            Texture cookie = _root.GetComponentsInChildren<Light>().Single(l => l.name == CinemaLocation.ScreenLightName).cookie;
            Assert.IsNotNull(cookie, "銀幕的光的 cookie");
            mine.Add(cookie);
            Material template = _definition.prefab.GetComponent<CinemaLocation>().ScreenTemplate;
            Assert.IsFalse(mine.Contains(template), "地點用的是範本的複本，不是範本本身");
            List<string> names = mine.Select(o => o.name).ToList();
            Assert.Greater(mine.Count, 25);

            Object.Destroy(_root.gameObject);
            yield return null;
            yield return null;
            for (int i = 0; i < mine.Count; i++) Assert.IsTrue(mine[i] == null, $"{names[i]} 沒有跟著地點刪掉");
            Assert.IsTrue(template != null, "範本材質（資產）被刪掉了");

            int before = CountAssets();
            for (int i = 0; i < 2; i++)
            {
                LocationRoot root = LocationTestUtil.BuildStandalone<CinemaLocation>(definition: _definition);
                yield return null;
                Assert.IsTrue(root.IsBuilt);
                Assert.Greater(CountAssets(), before, "建好的電影院有自己的材質、貼圖、網格");
                Object.Destroy(root.gameObject);
                yield return null;
                yield return null;
            }
            int after = CountAssets();
            Assert.LessOrEqual(after, before, $"來回兩次之後，材質＋貼圖＋網格從 {before} 個變成 {after} 個：電影院的東西沒有刪乾淨");
        }

        static int CountAssets()
        {
            return Resources.FindObjectsOfTypeAll<Material>().Length + Resources.FindObjectsOfTypeAll<Texture2D>().Length
                + Resources.FindObjectsOfTypeAll<Mesh>().Length;
        }

        // ---- 交辦的特有測試 2：從約會的座位看得到整個銀幕 ----

        /// <summary>
        /// 從兩個約會座位的眼睛（玩家 1.15 m、參考 1.20 m）到銀幕的四個角和中心（往裡 5 公分），第一個打到的是銀幕（沒有被固定的東西擋住）；
        /// 前面每個座位上方到坐著的人頭頂（實測最高 1.30 m）也不會擋到銀幕的下緣。
        /// </summary>
        [UnityTest]
        public IEnumerator FromBothDateSeats_TheWholeScreenIsVisible_OverTheSeatsAndHeadsInFront()
        {
            yield return null;
            Collider screen = Colliders().Single(c => c.name == CinemaHall.ScreenColliderName);
            Bounds b = screen.bounds;
            Assert.Greater(b.min.y, S.LowestFloor + S.ReferenceEyeHeight, "銀幕下緣比最前排的眼睛高（階梯式：後面的人越過前面的頭）");
            const float inset = 0.05f;
            var targets = new[]
            {
                new Vector3(b.min.x + inset, b.min.y + inset, b.min.z), new Vector3(b.max.x - inset, b.min.y + inset, b.min.z),
                new Vector3(b.min.x + inset, b.max.y - inset, b.min.z), new Vector3(b.max.x - inset, b.max.y - inset, b.min.z),
                new Vector3(b.center.x, b.center.y, b.min.z),
            };
            var bottomEdge = new List<Vector3>();
            for (int k = 0; k <= 10; k++) bottomEdge.Add(new Vector3(Mathf.Lerp(b.min.x, b.max.x, k / 10f), b.min.y, b.min.z));
            SeatSpot[] seats = Seats();
            foreach (SeatSpot date in new[] { DateSeat(S.HeroineDateSeatName), DateSeat(S.PlayerDateSeatName) })
            {
                float dateFloor = date.SurfaceHeight - S.SeatHeight;
                foreach (float eyeHeight in new[] { S.PlayerSeatedEyeHeight, S.ReferenceEyeHeight })
                {
                    Vector3 eye = date.SitPosition + Vector3.up * (dateFloor + eyeHeight);
                    foreach (Vector3 target in targets)
                    {
                        Vector3 dir = target - eye;
                        Assert.IsTrue(Physics.Raycast(eye, dir.normalized, out RaycastHit hit, dir.magnitude + 0.1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                            $"{date.name} 看 {target} 什麼都沒打到");
                        Assert.AreSame(screen, hit.collider, $"{date.name} 看銀幕的 {target}，被 {hit.collider.name} 擋住");
                    }
                    // 前面每個座位上方到坐著的人頭頂（實測最高 1.30 m，從那一排的地板量）：不能擋住看銀幕下緣的視線
                    foreach (SeatSpot other in seats)
                    {
                        if (other.SitPosition.z >= date.SitPosition.z - 0.1f) continue;
                        Bounds cushion = other.GetComponent<Collider>().bounds;
                        float headTop = other.SurfaceHeight - S.SeatHeight + S.SeatedHeadTop;
                        var head = new Bounds(new Vector3(cushion.center.x, (cushion.max.y + headTop) / 2f, cushion.center.z),
                            new Vector3(cushion.size.x, headTop - cushion.max.y, cushion.size.z));
                        foreach (Vector3 target in bottomEdge)
                        {
                            Vector3 dir = target - eye;
                            Assert.IsFalse(head.IntersectRay(new Ray(eye, dir.normalized), out float distance) && distance < dir.magnitude,
                                $"{date.name}（眼睛 {eyeHeight:F2} m）看銀幕下緣 {target}，被 {other.name} {other.SitPosition:F2} 上方坐著的人（頭頂 {headTop:F2} m）擋住");
                        }
                    }
                }
            }
        }

        // ---- 交辦的特有測試 3：銀幕的段落 ----

        [UnityTest]
        public IEnumerator Screen_HasSixOrMoreScenes_AllMoods_JumpToFiresSceneChanged_RunsInOrder_Loops_AndStopsWhenPaused()
        {
            yield return null;
            CinemaScreen screen = Screen;
            Assert.IsNotNull(screen, "銀幕上要有 CinemaScreen");
            Assert.AreSame(screen, _root.GetComponentInChildren<CinemaScreen>());
            Assert.GreaterOrEqual(screen.SceneCount, 6, "至少 6 段");
            CollectionAssert.AreEquivalent(new[] { CinemaMood.Calm, CinemaMood.Bright, CinemaMood.Tense },
                CinemaReel.Segments.Select(s => s.Mood).Distinct(), "三種氣氛都有");
            foreach (CinemaReel.Segment segment in CinemaReel.Segments)
                Assert.That(segment.Duration, Is.InRange(40f, 60f), $"{segment.Name} 一段 40–60 秒");
            Assert.GreaterOrEqual(CinemaReel.FadeSeconds, 1.5f, "換段用 1.5 秒以上的淡入淡出");

            ManualTime();
            var events = new List<(int scene, CinemaMood mood)>();
            screen.SceneChanged += (scene, mood) => events.Add((scene, mood));
            // JumpTo：換段、發出事件、從這一段的開頭開始
            screen.JumpTo(3);
            Assert.AreEqual(3, screen.Scene);
            Assert.AreEqual(CinemaReel.Segments[3].Mood, screen.Mood);
            Assert.AreEqual(0f, screen.SceneProgress, 1e-4f);
            CollectionAssert.AreEqual(new[] { (3, CinemaReel.Segments[3].Mood) }, events);
            Assert.IsTrue(screen.IsFading, "JumpTo 也用淡入淡出換過去");
            Run(10f);
            Assert.That(screen.SceneProgress, Is.InRange(10f / CinemaReel.Segments[3].Duration - 0.01f, 10f / CinemaReel.Segments[3].Duration + 0.01f));
            Assert.IsFalse(screen.IsFading, "淡入淡出做完了");

            // 放著跑：照順序換段、循環回第 0 段
            events.Clear();
            Run(CinemaReel.CycleSeconds + 1f);
            int[] expected = Enumerable.Range(4, screen.SceneCount).Select(i => i % screen.SceneCount).ToArray();
            CollectionAssert.AreEqual(expected, events.Select(e => e.scene).ToArray(), "照順序換段、循環");
            foreach ((int scene, CinemaMood mood) in events) Assert.AreEqual(CinemaReel.Segments[scene].Mood, mood);
            Assert.That(screen.SceneProgress, Is.InRange(0f, 1f));
            Assert.Greater(screen.AverageColor.maxColorComponent, 0f, "AverageColor 是現在畫面的平均顏色");

            // 暫停（timeScale = 0）時不前進：打開元件，讓它自己用遊戲的時間跑
            screen.enabled = true;
            yield return null;
            float t0 = screen.PlayTime;
            yield return null;
            yield return null;
            Assert.Greater(screen.PlayTime, t0, "沒有暫停時會前進");
            Time.timeScale = 0f;
            yield return null;
            float paused = screen.PlayTime;
            int scene0 = screen.Scene;
            float progress0 = screen.SceneProgress;
            for (int i = 0; i < 10; i++) yield return null;
            Assert.AreEqual(paused, screen.PlayTime, 1e-6f, "暫停時停住");
            Assert.AreEqual(scene0, screen.Scene);
            Assert.AreEqual(progress0, screen.SceneProgress, 1e-6f);
            Time.timeScale = 1f;
        }

        // ---- 交辦的特有測試 4：不閃 ----

        /// <summary>
        /// 每 0.05 秒取樣整個循環（再多跑一段，包含循環回第 0 段的換段），還有在明亮的段落中間 JumpTo 到最暗的段落：
        /// 銀幕的平均亮度、跟著銀幕的燈發出來的亮度，任何一秒內的變化都不超過各自最大值的 25%；燈的平滑時間常數至少 0.5 秒。
        /// </summary>
        [UnityTest]
        public IEnumerator NoFlicker_TheScreenAverageAndTheScreenLight_ChangeLessThanAQuarterOfTheirMaximumPerSecond()
        {
            yield return null;
            Assert.GreaterOrEqual(CinemaScreenLight.TimeConstant, 0.5f, "燈的平滑時間常數至少 0.5 秒");
            ManualTime();
            Screen.JumpTo(0);
            Run(CinemaReel.FadeSeconds + 1f);
            Follower.Settle();
            var screenSeries = new List<float>();
            var lightSeries = new List<float>();
            float total = CinemaReel.CycleSeconds + 30f;
            for (float t = 0f; t < total; t += Step)
            {
                Screen.Advance(Step);
                Follower.Follow(Step);
                screenSeries.Add(Screen.AverageLuminance);
                lightSeries.Add(Follower.Output);
            }
            // 在明亮的段落中間跳到最暗的段落（流程的 JumpTo）
            int bright = System.Array.FindIndex(CinemaReel.Segments, s => s.Mood == CinemaMood.Bright);
            int tense = System.Array.FindIndex(CinemaReel.Segments, s => s.Mood == CinemaMood.Tense);
            Screen.JumpTo(bright);
            Run(20f);
            var jumpScreen = new List<float> { Screen.AverageLuminance };
            var jumpLight = new List<float> { Follower.Output };
            Screen.JumpTo(tense);
            for (float t = 0f; t < 20f; t += Step)
            {
                Screen.Advance(Step);
                Follower.Follow(Step);
                jumpScreen.Add(Screen.AverageLuminance);
                jumpLight.Add(Follower.Output);
            }
            // 兩串分開算（中間有一段沒有取樣），最大值用整個循環的
            (float screenMax, float screenWorst) = WorstSecond(screenSeries);
            (float lightMax, float lightWorst) = WorstSecond(lightSeries);
            screenWorst = Mathf.Max(screenWorst, WorstSecond(jumpScreen).worst);
            lightWorst = Mathf.Max(lightWorst, WorstSecond(jumpLight).worst);
            Debug.Log($"電影院：銀幕平均亮度最大 {screenMax:F3}、一秒內最大變化 {screenWorst:F4}（{screenWorst / screenMax:P1}）；"
                + $"燈最大 {lightMax:F2}、一秒內最大變化 {lightWorst:F3}（{lightWorst / lightMax:P1}）");
            Assert.Greater(screenMax, 0.1f, "銀幕有亮的時候");
            Assert.LessOrEqual(screenWorst, 0.25f * screenMax, $"銀幕的平均亮度一秒內變了最大值的 {screenWorst / screenMax:P1}");
            Assert.LessOrEqual(lightWorst, 0.25f * lightMax, $"跟著銀幕的燈一秒內變了最大值的 {lightWorst / lightMax:P1}");
            // 相鄰兩步（0.05 秒）也沒有跳動
            float stepWorst = 0f;
            for (int i = 1; i < screenSeries.Count; i++) stepWorst = Mathf.Max(stepWorst, Mathf.Abs(screenSeries[i] - screenSeries[i - 1]));
            Assert.Less(stepWorst, 0.02f * screenMax + 1e-4f, $"相鄰兩步變了 {stepWorst:F4}");
        }

        /// <summary>一串每 0.05 秒的取樣：最大值，和任何一秒（21 個取樣）之內最大值減最小值的最大者。</summary>
        static (float max, float worst) WorstSecond(List<float> series)
        {
            int window = Mathf.RoundToInt(1f / Step);
            float max = series.Max(), worst = 0f;
            for (int i = 0; i + window < series.Count; i++)
            {
                float lo = float.MaxValue, hi = float.MinValue;
                for (int k = i; k <= i + window; k++)
                {
                    lo = Mathf.Min(lo, series[k]);
                    hi = Mathf.Max(hi, series[k]);
                }
                worst = Mathf.Max(worst, hi - lo);
            }
            return (max, worst);
        }

        /// <summary>
        /// 跟著銀幕的燈：一盞、不投影子、在銀幕前朝向觀眾席；兩個約會座位的臉在它的範圍和光錐裡、中間沒有東西擋住；
        /// 顏色和亮度跟著銀幕（明亮的段落比緊張的段落亮、平靜的段落偏藍綠、明亮的段落偏暖）；平滑過（0.5 秒只走到差距的 63% 以內）。
        /// 放映的光束：從放映窗到銀幕、加亮、不投影子，亮度跟著銀幕。
        /// </summary>
        [UnityTest]
        public IEnumerator ScreenLight_FollowsTheScreen_Smoothly_AndReachesTheDateSeats_AndTheBeamGoesFromThePortToTheScreen()
        {
            yield return null;
            Light light = Follower.Light;
            Assert.AreEqual(CinemaLocation.ScreenLightName, light.name);
            Assert.AreEqual(LightShadows.None, light.shadows, "銀幕的光不投影子");
            Collider screenCollider = Colliders().Single(c => c.name == CinemaHall.ScreenColliderName);
            Assert.That(light.transform.position.z, Is.InRange(screenCollider.bounds.min.z - 1.0f, screenCollider.bounds.min.z), "燈在銀幕前");
            Assert.Less(light.transform.forward.z, -0.9f, "朝向觀眾席");
            foreach (SeatSpot seat in new[] { DateSeat(S.HeroineDateSeatName), DateSeat(S.PlayerDateSeatName) })
            {
                Vector3 face = FaceCenter(seat);
                Vector3 toFace = face - light.transform.position;
                Assert.Less(toFace.magnitude, light.range * 0.6f, $"{seat.name} 的臉在燈的範圍內");
                Assert.Less(Vector3.Angle(light.transform.forward, toFace), light.innerSpotAngle * 0.5f, $"{seat.name} 的臉在燈的內圈");
                Assert.IsFalse(Physics.Linecast(light.transform.position, face, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), $"燈照到 {seat.name} 的臉之前被擋住");
            }

            ManualTime();
            int calm = System.Array.FindIndex(CinemaReel.Segments, s => s.Mood == CinemaMood.Calm);
            int bright = System.Array.FindIndex(CinemaReel.Segments, s => s.Mood == CinemaMood.Bright);
            int tense = System.Array.FindIndex(CinemaReel.Segments, s => s.Mood == CinemaMood.Tense);
            Material beam = _root.GetComponentsInChildren<MeshRenderer>().Single(r => r.name == CinemaHall.BeamName).sharedMaterial;
            (float output, Color color, float beamGlow) Settled(int scene)
            {
                Screen.JumpTo(scene);
                Run(20f);
                return (Follower.Output, light.color, ((Vector4)beam.GetVector("_BaseColor")).x);
            }
            var b = Settled(bright);
            var c = Settled(calm);
            var t = Settled(tense);
            Debug.Log($"電影院：燈發出來的亮度 明亮 {b.output:F1}、平靜 {c.output:F1}、緊張 {t.output:F1}；光束 {b.beamGlow:F3}／{c.beamGlow:F3}／{t.beamGlow:F3}");
            Assert.Greater(b.output, c.output, "明亮的段落比平靜的亮");
            Assert.Greater(c.output, t.output, "平靜的段落比緊張的亮");
            Assert.Greater(b.beamGlow, t.beamGlow, "光束跟著銀幕的亮度");
            Assert.Greater(b.color.r, b.color.b, "明亮的段落：燈偏暖");
            Assert.Greater(c.color.b, c.color.r, "平靜的段落：燈偏藍綠");
            Assert.Greater(c.color.g, c.color.r, "平靜的段落：燈偏藍綠");

            // 平滑：銀幕已經換到明亮的段落（燈還停在緊張的段落），0.5 秒只走到差距的 63% 以內（時間常數 ≥ 0.5 秒）
            Screen.JumpTo(tense);
            Run(20f);
            float from = CinemaPicture.Luminance(Follower.SmoothedLinear);
            Screen.JumpTo(bright);
            for (float s = 0f; s < 20f; s += Step) Screen.Advance(Step);
            float target = Screen.AverageLuminance;
            Follower.Follow(0.5f);
            float moved = (CinemaPicture.Luminance(Follower.SmoothedLinear) - from) / (target - from);
            Assert.That(moved, Is.InRange(0.05f, 1f - Mathf.Exp(-1f) + 1e-3f), $"0.5 秒走到差距的 {moved:P1}");

            // 光束：從放映窗到銀幕、加亮、不投影子、不收影子
            MeshRenderer beamRenderer = _root.GetComponentsInChildren<MeshRenderer>().Single(r => r.name == CinemaHall.BeamName);
            Assert.AreEqual(ShadowCastingMode.Off, beamRenderer.shadowCastingMode);
            Assert.IsFalse(beamRenderer.receiveShadows);
            Assert.AreEqual((float)BlendMode.One, beam.GetFloat("_SrcBlend"));
            Assert.AreEqual((float)BlendMode.One, beam.GetFloat("_DstBlend"), "加亮");
            Assert.GreaterOrEqual(beam.renderQueue, (int)RenderQueue.Transparent);
            Bounds beamBounds = beamRenderer.bounds;
            Assert.Less(beamBounds.min.z, 0.05f, "從後牆的放映窗開始");
            Assert.Greater(beamBounds.max.z, screenCollider.bounds.min.z - 0.1f, "到銀幕");
            Assert.AreEqual(S.ScreenWidth, beamBounds.size.x, 0.1f, "到銀幕時和銀幕一樣寬");
        }

        // ---- 交辦的特有測試 5：臉的亮度 ----

        /// <summary>
        /// 交辦第 2 節的數字（膚色的測試球：半徑 0.1 m、中心在座面上方 0.70 m、sRGB (224, 172, 150)、標準 Lit、不發光）：
        /// 從旁邊的座位（眼睛 1.2 m）轉頭看，球面亮部（比較亮的那一半）的平均亮度：明亮 90–160、平靜 70–130、緊張 45–110；
        /// 整個循環裡最暗的時候（燈發出來的亮度最低的那一刻）也不低於 40。
        /// 亮度是 sRGB 的 Rec.709 加權（0–255），960 × 540、後製打開（和遊戲的鏡頭一樣）。
        /// </summary>
        [UnityTest]
        public IEnumerator FaceBrightness_MeetsTheTargetsForEachMood_AndNeverDropsBelowForty()
        {
            yield return null;
            SeatSpot her = DateSeat(S.HeroineDateSeatName), player = DateSeat(S.PlayerDateSeatName);
            SkinSphere(her);
            SkinSphere(player);
            ManualTime();
            Camera camera = MeasureCamera();
            yield return WarmUp(camera);
            Vector3 playerEye = new Vector3(player.SitPosition.x, 1.2f, player.SitPosition.z);
            Vector3 herEye = new Vector3(her.SitPosition.x, 1.2f, her.SitPosition.z);

            var ranges = new Dictionary<CinemaMood, (float min, float max)>
            {
                { CinemaMood.Bright, (90f, 160f) }, { CinemaMood.Calm, (70f, 130f) }, { CinemaMood.Tense, (45f, 110f) },
            };
            var log = new List<string>();
            var measured = new List<(CinemaMood mood, float her, float player)>();
            foreach (CinemaMood mood in new[] { CinemaMood.Bright, CinemaMood.Calm, CinemaMood.Tense })
            {
                int scene = System.Array.FindIndex(CinemaReel.Segments, s => s.Mood == mood);
                Screen.JumpTo(scene);
                Run(20f);
                float herFace = MeasureSphere(camera, playerEye, FaceCenter(her)).lit;
                float playerFace = MeasureSphere(camera, herEye, FaceCenter(player)).lit;
                log.Add($"{mood}（第 {scene} 段）她 {herFace:F1}、玩家 {playerFace:F1}");
                measured.Add((mood, herFace, playerFace));
            }
            Debug.Log("電影院的臉（測試球亮的一半，先記下來）：" + string.Join("；", log));
            foreach ((CinemaMood mood, float herFace, float playerFace) in measured)
            {
                Assert.That(herFace, Is.InRange(ranges[mood].min, ranges[mood].max), $"{mood}：date_seat_heroine 的臉 {herFace:F1}");
                Assert.That(playerFace, Is.InRange(ranges[mood].min, ranges[mood].max), $"{mood}：date_seat_player 的臉 {playerFace:F1}");
            }

            // 整個循環裡燈最暗的那一刻
            Screen.JumpTo(0);
            Run(CinemaReel.FadeSeconds + 1f);
            Follower.Settle();
            float darkestOutput = float.MaxValue, darkestAt = 0f;
            for (float t = 0f; t < CinemaReel.CycleSeconds; t += Step)
            {
                Screen.Advance(Step);
                Follower.Follow(Step);
                if (Follower.Output < darkestOutput)
                {
                    darkestOutput = Follower.Output;
                    darkestAt = t;
                }
            }
            Screen.JumpTo(0);
            Run(CinemaReel.FadeSeconds + 1f);
            Follower.Settle();
            for (float t = 0f; t <= darkestAt + 1e-4f; t += Step)
            {
                Screen.Advance(Step);
                Follower.Follow(Step);
            }
            float darkest = Mathf.Min(MeasureSphere(camera, playerEye, FaceCenter(her)).lit, MeasureSphere(camera, herEye, FaceCenter(player)).lit);
            log.Add($"最暗的時候（第 {Screen.Scene} 段的 {Screen.SceneTime:F1} 秒，燈 {darkestOutput:F1}）{darkest:F1}");
            Debug.Log("電影院的臉（測試球亮的一半）：" + string.Join("；", log));
            Assert.GreaterOrEqual(darkest, 40f, $"最暗的時候臉 {darkest:F1}");
        }

        // ---- 交辦的特有測試 6：通道、走道的寬 ----

        /// <summary>用實際的碰撞體量：排間的通道（座墊前緣到前一排椅背的最後面）≥ 0.65 m；兩側和中間的走道（座椅的側板到牆、側板到側板）≥ 0.9 m；最後一排後面的橫走道（椅背到後牆）≥ 1.2 m。</summary>
        [UnityTest]
        public IEnumerator Aisles_RowAislesAtLeast065_SideAndCenterAislesAtLeast09_AndTheRearCrossAisleAtLeast12()
        {
            yield return null;
            Collider[] colliders = Colliders();
            Collider[] allBackrests = colliders.Where(c => c.name == CinemaSeating.BackrestName).ToArray();
            Assert.AreEqual(2 * S.RowCount, allBackrests.Length, "每一排兩塊、每塊一條椅背的碰撞體");
            Collider[] backrests = allBackrests.Where(c => c.bounds.center.x > 0f).OrderBy(c => c.bounds.center.z).ToArray();
            SeatSpot[] seats = Seats();
            var log = new List<string>();
            for (int i = 1; i < backrests.Length; i++)
            {
                // backrests[i - 1] 是後面那一排（z 小）；它的座墊前緣到 backrests[i]（前一排）的最後面
                float rowZ = seats.Where(s => s.SitPosition.z < backrests[i].bounds.min.z).Max(s => s.SitPosition.z);
                float cushionFront = seats.Where(s => Mathf.Abs(s.SitPosition.z - rowZ) < 0.01f).Max(s => s.GetComponent<Collider>().bounds.max.z);
                float legRoom = backrests[i].bounds.min.z - cushionFront;
                log.Add($"{legRoom:F3}");
                Assert.GreaterOrEqual(legRoom, 0.65f - 1e-3f, $"排間的通道淨寬 {legRoom:F3} m");
            }
            Collider[] panels = colliders.Where(c => c.name == CinemaSeating.EndPanelName).ToArray();
            Assert.AreEqual(4 * S.RowCount, panels.Length, "每一排每一塊兩端各一片側板");
            float west = panels.Min(c => c.bounds.min.x) - (-S.SideWallInner);
            float east = S.SideWallInner - panels.Max(c => c.bounds.max.x);
            float center = panels.Where(c => c.bounds.center.x > 0f).Min(c => c.bounds.min.x) - panels.Where(c => c.bounds.center.x < 0f).Max(c => c.bounds.max.x);
            float rear = backrests.Min(c => c.bounds.min.z) - 0f;
            Debug.Log($"電影院：排間的通道 {string.Join("、", log)} m；西側走道 {west:F2} m、中間走道 {center:F2} m、東側走道 {east:F2} m；後面的橫走道 {rear:F2} m");
            Assert.GreaterOrEqual(west, 0.9f, "西側走道");
            Assert.GreaterOrEqual(east, 0.9f, "東側走道");
            Assert.GreaterOrEqual(center, 0.9f, "中間走道");
            Assert.GreaterOrEqual(rear, 1.2f, "最後一排後面的橫走道");
            Collider stage = colliders.Single(c => c.name == CinemaHall.StageName);
            float front = stage.bounds.min.z - seats.Max(s => s.GetComponent<Collider>().bounds.max.z);
            Assert.GreaterOrEqual(front, 0.9f, "最前排前面的橫走道");
        }

        // ---- 其他：著色器的平均和 AverageColor 一致、更新的成本、腳燈 ----

        /// <summary>用正交的鏡頭正對著銀幕算一張（不開後製），畫面的平均顏色（換成線性）和 CinemaScreen.AverageLinear 差不到 6%：AverageColor 是畫面真的平均。</summary>
        [UnityTest]
        public IEnumerator TheShaderPicture_AveragesToTheScreensAverageColor()
        {
            yield return null;
            ManualTime();
            Camera camera = MeasureCamera();
            yield return WarmUp(camera);
            int bright = System.Array.FindIndex(CinemaReel.Segments, s => s.Mood == CinemaMood.Bright);
            int calm = System.Array.FindIndex(CinemaReel.Segments, s => s.Mood == CinemaMood.Calm);
            // 光束是加亮的、在銀幕前面：量銀幕本身的時候先藏起來
            _root.GetComponentsInChildren<MeshRenderer>().Single(r => r.name == CinemaHall.BeamName).enabled = false;
            var log = new List<string>();
            foreach (int scene in new[] { bright, calm })
            {
                Screen.JumpTo(scene);
                Run(15f);
                Color expected = Screen.AverageLinear;
                Color measured = RenderScreenAverage(camera);
                log.Add($"第 {scene} 段：算的 {expected}、畫出來的 {measured}");
                foreach (int channel in new[] { 0, 1, 2 })
                    Assert.AreEqual(expected[channel], measured[channel], 0.06f * Mathf.Max(expected[channel], 0.05f) + 0.004f, $"第 {scene} 段的第 {channel} 個顏色");
            }
            Debug.Log("電影院：" + string.Join("；", log));
        }

        [UnityTest]
        public IEnumerator ScreenUpdate_CostsAFractionOfAMillisecondPerFrame()
        {
            yield return null;
            ManualTime();
            const int frames = 900;
            for (int i = 0; i < 30; i++) Screen.Advance(1f / 90f);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < frames; i++)
            {
                Screen.Advance(1f / 90f);
                Follower.Follow(1f / 90f);
            }
            watch.Stop();
            double perFrame = watch.Elapsed.TotalMilliseconds / frames;
            Debug.Log($"電影院：銀幕和燈每一幀的更新平均 {perFrame * 1000.0:F1} 微秒（{frames} 幀，90 fps 的時間步進；平均顏色每 1/30 秒算一次）");
            Assert.Less(perFrame, 0.25, $"銀幕和燈每一幀的更新 {perFrame:F3} ms");
        }

        /// <summary>
        /// 走道上有腳燈：每一排每一塊兩端的側板朝走道的那一面、中間和兩側走道每一階的前緣、後牆牆腳、矮台前緣；
        /// 從 start 看得到中間走道每一階的腳燈和約會的座位（中間沒有東西擋住）。
        /// </summary>
        [UnityTest]
        public IEnumerator FootLights_LineTheAisleSteps_AndFromStartTheStepsAndTheDateSeatsAreInSight()
        {
            yield return null;
            Renderer foot = _root.GetComponentsInChildren<MeshRenderer>().Single(r => r.sharedMaterial != null && r.sharedMaterial.name == "CinemaFootLight");
            Bounds lights = foot.bounds;
            Assert.LessOrEqual(lights.min.x, -S.BlockOuterX, "西側走道有腳燈");
            Assert.GreaterOrEqual(lights.max.x, S.BlockOuterX, "東側走道有腳燈");
            Assert.LessOrEqual(lights.min.z, 0.1f, "後牆牆腳有腳燈");
            Assert.GreaterOrEqual(lights.max.z, S.StageFrontZ - 0.05f, "矮台前緣有腳燈");
            Assert.Less(lights.max.y, 0.4f, "腳燈在腳邊");
            Assert.IsTrue(foot.sharedMaterial.IsKeywordEnabled("_EMISSION"), "腳燈會發光");

            Vector3 eye = S.StartSpot + Vector3.up * LocationAudit.EyeHeight;
            for (int row = 1; row < S.RowCount; row++)
            {
                // 中間走道這一階前緣上的燈條（往下走的人看得到；在燈條的面上一點點）
                float stripEnd = CinemaHall.AisleSpans().First().x0 + 0.06f;
                var lamp = new Vector3(stripEnd, S.RowFloor(row) + CinemaHall.NosingLightHeight + 0.002f, S.RiserZ(row) - CinemaHall.NosingLightDepth / 2f);
                Assert.IsFalse(Physics.Linecast(eye, lamp, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                    $"從 start 看中間走道第 {row} 排那一階前緣的燈條，被 {hit.collider?.name} 擋住");
                Assert.Less(NearestVertex(foot, lamp), 0.05f, $"第 {row} 排那一階的前緣有燈條");
                // 每一排每一塊兩端都有腳燈（側板朝走道的那一面）
                foreach (float x in new[] { -S.BlockOuterX, -S.BlockInnerX, S.BlockInnerX, S.BlockOuterX })
                {
                    float side = Mathf.Abs(x) > 1f ? Mathf.Sign(x) : -Mathf.Sign(x);
                    var endLamp = new Vector3(x + side * 0.006f, S.RowFloor(row) + CinemaSeating.EndLightHeight, S.RowZ(row) - 0.04f);
                    Assert.Less(NearestVertex(foot, endLamp), 0.10f, $"第 {row} 排 x = {x:F2} 那一端的腳燈");
                }
            }
            // 約會的座位：從 start（在它們左後方）看過去，坐著的臉的位置中間沒有東西擋住，椅背的頂端也看得到
            foreach (SeatSpot seat in new[] { DateSeat(S.HeroineDateSeatName), DateSeat(S.PlayerDateSeatName) })
            {
                Vector3 face = FaceCenter(seat);
                Assert.IsFalse(Physics.Linecast(eye, face, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                    $"從 start 看 {seat.name} 坐著的臉的位置，被 {hit.collider?.name} 擋住");
                Vector3 backTop = new Vector3(seat.SitPosition.x, S.BackrestTop - 0.02f, seat.SitPosition.z - S.CushionDepth / 2f - 0.06f);
                Assert.IsTrue(Physics.Linecast(eye, backTop, out hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
                Assert.AreEqual(CinemaSeating.BackrestName, hit.collider.name, $"從 start 看得到 {seat.name} 的椅背");
                Vector3 toSeat = seat.SitPosition - S.StartSpot;
                Assert.Less(Vector3.Angle(Quaternion.Euler(0f, S.StartYaw, 0f) * Vector3.forward, toSeat), 60f, $"{seat.name} 在 start 轉一點頭就看得到");
            }
        }

        [UnityTest]
        public IEnumerator EverythingInTheHall_IsInsideIt()
        {
            yield return null;
            Bounds interior = S.InteriorBounds;
            Bounds envelope = interior;
            envelope.Expand(new Vector3(2f * S.WallThickness, 0.25f, 2f * S.WallThickness) + Vector3.one * 0.02f);
            interior.Expand(0.02f);
            foreach (Collider c in Colliders())
                Assert.IsTrue(envelope.Contains(c.bounds.min) && envelope.Contains(c.bounds.max), $"{c.name} 的碰撞體 {c.bounds} 超出放映廳（含牆）");
            foreach (SeatSpot seat in Seats()) Assert.IsTrue(interior.Contains(seat.transform.position), $"{seat.name} 在廳裡");
            foreach (LocationSpawnPoint spawn in _root.Spawns) Assert.IsTrue(interior.Contains(spawn.Position + Vector3.up * 0.01f), $"出生點 {spawn.Id} 在廳裡");
            foreach (Light light in _root.GetComponentsInChildren<Light>()) Assert.IsTrue(interior.Contains(light.transform.position), $"燈 {light.name} 在廳裡");
        }


        // ---- 第八批：階梯、玩家的高度、畫面的比例、觀眾 ----

        /// <summary>畫面沒有被拉扁：畫面的四邊形、銀幕的碰撞體、著色器的寬高比、算平均顏色用的寬高比，都是銀幕的寬高比（1.85:1）。</summary>
        [UnityTest]
        public IEnumerator Picture_IsNotSquashed_TheQuadTheColliderTheShaderAndTheAverageShareTheScreenAspect()
        {
            yield return null;
            MeshRenderer picture = _root.GetComponentsInChildren<MeshRenderer>().Single(r => r.name == CinemaHall.ScreenPictureName);
            Bounds quad = picture.GetComponent<MeshFilter>().sharedMesh.bounds;
            Collider collider = Colliders().Single(c => c.name == CinemaHall.ScreenColliderName);
            float quadAspect = quad.size.x / quad.size.y;
            float colliderAspect = collider.bounds.size.x / collider.bounds.size.y;
            float shaderAspect = picture.sharedMaterial.GetFloat("_Aspect");
            Debug.Log($"電影院：畫面 {quad.size.x:F3} × {quad.size.y:F3} m（{quadAspect:F3}）、碰撞體 {colliderAspect:F3}、著色器 {shaderAspect:F3}、平均 {Screen.Picture.Aspect:F3}");
            Assert.AreEqual(S.ScreenWidth, quad.size.x, 1e-3f, "畫面和銀幕一樣寬");
            Assert.AreEqual(S.ScreenHeight, quad.size.y, 1e-3f, "畫面和銀幕一樣高");
            Assert.AreEqual(S.ScreenAspect, quadAspect, 1e-3f, "畫面的四邊形");
            Assert.AreEqual(S.ScreenAspect, colliderAspect, 1e-3f, "銀幕的碰撞體");
            Assert.AreEqual(S.ScreenAspect, shaderAspect, 1e-4f, "著色器畫畫面用的寬高比");
            Assert.AreEqual(S.ScreenAspect, Screen.Picture.Aspect, 1e-4f, "算平均顏色用的寬高比");
            Assert.AreEqual(S.ScreenWidth / S.Width, quad.size.x / (2f * S.HalfWidth), 1e-4f);
            Assert.GreaterOrEqual(quad.size.x / S.Width, S.MinScreenToHallWidth, "銀幕寬 ÷ 廳寬");
        }

        /// <summary>
        /// 玩家走到下面幾排：移動的程式把高度設成 0，CinemaTiers 把它放回那裡的階梯（站起來、坐下也一樣）；入口、她、約會的座位都在 y = 0，約會的流程不受影響。
        /// 站在那裡，腳下就是那一層的地板。
        /// </summary>
        [UnityTest]
        public IEnumerator Tiers_PutThePlayerOnTheSteps_AndTheDateFlowStaysAtZero()
        {
            yield return null;
            Assert.IsNotNull(Builder.Tiers, "電影院的根物件上要有 CinemaTiers");
            var body = new GameObject("【自動測試】玩家").transform;
            _people.Add(body.gameObject);
            var points = new List<Vector3> { S.StartSpot, S.HeroineRowSpot, new Vector3(0f, 0f, 8.5f), new Vector3(5.0f, 0f, 4.6f), new Vector3(-5.0f, 0f, 12.0f) };
            foreach (S.Seat seat in S.Seats.Where(s => s.Index == 3)) points.Add(seat.StandPosition);
            foreach (Vector3 p in points)
            {
                body.position = new Vector3(p.x, 0f, p.z);
                float y = CinemaTiers.Place(body);
                Assert.AreEqual(S.WalkHeightAt(p.z), y, 1e-5f);
                Assert.AreEqual(y, body.position.y, 1e-5f, $"{p} 的高度放到階梯上");
                Assert.AreEqual(p.x, body.position.x, 1e-6f, "水平位置不動");
                Assert.IsTrue(Physics.Raycast(new Vector3(p.x, y + 0.2f, p.z), Vector3.down, out RaycastHit hit, 0.5f), $"{p} 腳下沒有地板");
                Assert.AreEqual(y, hit.point.y, 0.02f, $"{p} 腳下的地板在 {hit.point.y:F3}，鏡頭照 {y:F3}");
            }
            // 坐在最前排：鏡頭的高度 = 那一排的地板 + 坐著的眼睛，和在平的地板上坐一樣
            S.Seat front = S.SeatAt(S.FrontRow, 3);
            body.position = front.SitPosition;
            CinemaTiers.Place(body);
            Assert.AreEqual(front.Floor + S.PlayerSeatedEyeHeight - front.Surface, body.position.y + S.PlayerSeatedEyeHeight - front.Surface, 1e-5f);
            Assert.AreEqual(front.Floor, body.position.y, 1e-5f, "坐在最前排：在那一排的地板上");
            foreach (Vector3 p in new[] { S.StartSpot, S.HeroineRowSpot, S.PlayerDateSeat.SitPosition, S.PlayerDateSeat.StandPosition, S.HeroineDateSeat.SitPosition })
            {
                body.position = p;
                Assert.AreEqual(0f, CinemaTiers.Place(body), 1e-6f, $"{p}：約會的流程都在 y = 0");
            }
        }

        /// <summary>
        /// 共通檢查用 y = 0 的膠囊；這裡照玩家真的高度（階梯上，<see cref="CinemaSpec.WalkHeightAt"/>）再查一次：站在可走範圍裡任何一點，
        /// 人（半徑 0.12 m、地板上方 0.3–1.6 m）都不會插進實心的東西（每一層的地板、階梯本身不算）。
        /// </summary>
        [UnityTest]
        public IEnumerator PlayerOnTheSteps_NeverCutsThroughSolids()
        {
            yield return null;
            var area = (RectWalkableArea)_root.Walkable;
            var hits = new Collider[16];
            var reports = new List<string>();
            int checkedPoints = 0;
            foreach (Rect rect in area.Areas)
            {
                for (float x = rect.xMin; x <= rect.xMax + 1e-4f; x += 0.1f)
                {
                    for (float z = rect.yMin; z <= rect.yMax + 1e-4f; z += 0.1f)
                    {
                        var p = new Vector3(x, 0f, z);
                        if (!area.Contains(p)) continue;
                        checkedPoints++;
                        p.y = S.WalkHeightAt(z);
                        int count = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * 0.3f, p + Vector3.up * 1.6f, 0.12f, hits, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                        for (int i = 0; i < count; i++)
                        {
                            Collider c = hits[i];
                            if (!c.transform.IsChildOf(_root.transform) || c.name == CinemaHall.FloorName) continue;
                            if (reports.Count < 20) reports.Add($"({x:F2}, {p.y:F2}, {z:F2}) 插進 {c.name}");
                        }
                    }
                }
            }
            Debug.Log($"電影院：照階梯的高度查了 {checkedPoints} 個點");
            Assert.Greater(checkedPoints, 2000);
            Assert.IsEmpty(reports, Lines(reports));
        }

        /// <summary>
        /// 背景觀眾（要有乘客母版：真的模型才量得到腳）：照電影院的人數（有空位、擁擠）坐進來——每一排都有人、不會全擠在前兩排、約會座位兩邊留空；
        /// 坐在每一排的人，腳踝都在自己那一排的地板上方 4–20 公分（平的地板上實測 10–12 公分；下面幾排靠 CinemaSeatedFeet 把腳放回那一層）。
        /// </summary>
        [UnityTest]
        public IEnumerator Audience_SitInEveryRow_WithTheirFeetOnTheirOwnFloor_AndLeaveTheDateSeatsSomeRoom()
        {
            var library = LocationTestUtil.LoadAsset<Homebound.Runtime.Content.ContentLibrary>("Assets/Homebound/Content/ContentLibrary.asset");
            var heroine = LocationTestUtil.LoadAsset<CharacterDefinition>("Assets/Homebound/Characters/Heroine.asset");
            Assert.IsNotNull(library, "找不到內容清單");
            Assert.IsNotNull(heroine, "找不到女主角的定義檔（動畫控制器）");
            var crowd = new GameObject("【自動測試】觀眾").AddComponent<PassengerCrowd>();
            _people.Add(crowd.gameObject);
            crowd.Init(library.passengerModel, heroine.animatorController, library.passengerCatalog);
            var log = new List<string>();
            Vector3[] heroineSpots = _root.Spawns.Where(sp => sp.Id.StartsWith("heroine_")).Select(sp => sp.Position).ToArray();
            int available = Seats().Count(s => heroineSpots.All(p => Vector3.Distance(s.SitPosition, p) >= PassengerCrowd.HeroineClearance));
            foreach (PassengerDensity density in new[] { PassengerDensity.Some, PassengerDensity.Crowded })
            {
                crowd.Populate(_root, density, 20261210, 3);
                if (!crowd.UsingMasters) Assert.Inconclusive("這台電腦沒有乘客母版的模型檔：觀眾的腳要用真的模型才驗得到，這個測試沒有執行");
                CharacterBody[] seated = crowd.Passengers.Where(b => b != null && b.Seat != null).ToArray();
                Assert.AreEqual(Mathf.RoundToInt(available * PassengerCrowd.SeatFraction(density)), seated.Length, $"{density}：坐著的人數照密度");
                int[] perRow = new int[S.RowCount];
                foreach (CharacterBody b in seated)
                {
                    int row = System.Array.FindIndex(Enumerable.Range(0, S.RowCount).ToArray(), r => Mathf.Abs(S.RowZ(r) - b.Seat.SitPosition.z) < 0.01f);
                    Assert.GreaterOrEqual(row, 0);
                    perRow[row]++;
                    Assert.IsTrue(heroineSpots.All(p => Vector3.Distance(b.Seat.SitPosition, p) >= PassengerCrowd.HeroineClearance), $"{b.name} 坐在約會座位旁邊留空的位子");
                }
                log.Add($"{density}：{seated.Length} 人（每排 前→後 {string.Join("、", perRow)}）");
                foreach (int n in perRow) Assert.Greater(n, 0, $"{density}：每一排都有人");
                Assert.LessOrEqual(perRow[0] + perRow[1], 0.6f * seated.Length, $"{density}：沒有全擠在前兩排");

                // 腳：讓動畫一直更新（測試裡沒有鏡頭會畫到他們），等幾幀讓 IK 跑過
                foreach (CharacterBody b in seated) b.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                Builder.Tiers.AttachFeet();
                for (int i = 0; i < 4; i++) yield return null;
                float worstLow = float.MaxValue, worstHigh = float.MinValue;
                foreach (CharacterBody b in seated)
                {
                    float floor = b.Seat.SurfaceHeight - S.SeatHeight;
                    if (floor < -0.005f) Assert.IsNotNull(b.GetComponent<CinemaSeatedFeet>(), $"{b.name}（地板 {floor:F2}）要有 CinemaSeatedFeet");
                    float ankle = Mathf.Min(b.Animator.GetBoneTransform(HumanBodyBones.LeftFoot).position.y, b.Animator.GetBoneTransform(HumanBodyBones.RightFoot).position.y) - floor;
                    worstLow = Mathf.Min(worstLow, ankle);
                    worstHigh = Mathf.Max(worstHigh, ankle);
                    Assert.That(ankle, Is.InRange(0.04f, 0.20f), $"{b.name}（第 {b.Seat.SitPosition.z:F2} 排、地板 {floor:F2}）的腳踝在地板上方 {ankle:F3} m");
                    float hips = b.Animator.GetBoneTransform(HumanBodyBones.Hips).position.y - b.Seat.SurfaceHeight;
                    Assert.That(hips, Is.InRange(0.0f, 0.25f), $"{b.name} 坐在座面上（髖關節在座面上方 {hips:F3} m）");
                }
                log.Add($"腳踝離自己那一排的地板 {worstLow:F3}–{worstHigh:F3} m");
            }
            Debug.Log("電影院的觀眾：" + string.Join("；", log));
        }

        /// <summary>
        /// 觀眾看銀幕（2026-12-10，用她本人看電影院時發現的）：坐著的背景人物用的是通勤的坐姿，頭微微低著——在電車上很自然，
        /// 在電影院就像整排的人都在滑手機。地點指定「坐著的人會看的東西」（銀幕的中心），每個坐著的觀眾的頭朝向它
        /// （<see cref="PassengerSeatedGaze"/>；目標是固定的一點，不會跟著任何人：R15）。每個人轉過去的程度不太一樣。
        /// </summary>
        [UnityTest]
        public IEnumerator Audience_LookAtTheScreen_NotDownAtTheirLaps()
        {
            Assert.AreEqual(1, _root.GazeTargets.Count, "電影院有一個「坐著的人會看的東西」：銀幕");
            Vector3 screen = _root.transform.TransformPoint(_root.GazeTargets[0].LocalPosition);
            Assert.Less(Vector3.Distance(screen, _root.transform.TransformPoint(new Vector3(0f, S.ScreenCenterY, S.ScreenZ))), 0.01f, "就是銀幕的中心");

            var library = LocationTestUtil.LoadAsset<Homebound.Runtime.Content.ContentLibrary>("Assets/Homebound/Content/ContentLibrary.asset");
            var heroine = LocationTestUtil.LoadAsset<CharacterDefinition>("Assets/Homebound/Characters/Heroine.asset");
            var crowd = new GameObject("【自動測試】觀眾").AddComponent<PassengerCrowd>();
            _people.Add(crowd.gameObject);
            crowd.Init(library.passengerModel, heroine.animatorController, library.passengerCatalog);
            crowd.Populate(_root, PassengerDensity.Crowded, 20261210, 3);
            if (!crowd.HasModel || crowd.Count == 0) Assert.Ignore("這台電腦沒有乘客的模型（人偶也沒有）：在有模型的地方跑");
            CharacterBody[] seated = crowd.Passengers.Where(b => b != null && b.Seat != null).ToArray();
            Assert.Greater(seated.Length, 10, "擁擠的時候坐著的觀眾很多");
            foreach (CharacterBody b in seated)
            {
                PassengerSeatedGaze gaze = b.GetComponent<PassengerSeatedGaze>();
                Assert.IsNotNull(gaze, $"{b.name}（座位 {b.Seat.SitPosition}）要看銀幕");
                Assert.Less(Vector3.Distance(gaze.Target, screen), 0.01f, "看的是銀幕的中心");
                Assert.That(gaze.Weight, Is.InRange(0.7f, 1f));
                b.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            Assert.Greater(seated.Select(b => Mathf.RoundToInt(b.GetComponent<PassengerSeatedGaze>().Weight * 100f)).Distinct().Count(), 3, "每個人轉過去的程度不太一樣");
            foreach (CharacterBody standing in crowd.Passengers.Where(b => b != null && b.Seat == null))
                Assert.IsNull(standing.GetComponent<PassengerSeatedGaze>(), "站著的人不加（他們照站的方向）");

            // 頭真的抬起來了：同一個人，有、沒有這個元件各等幾幀，比頭的方向（往座位面對的方向看過去的那個向量抬高了多少）
            for (int i = 0; i < 6; i++) yield return null;
            var with = seated.Select(b => b.Animator.GetBoneTransform(HumanBodyBones.Head).rotation).ToArray();
            foreach (CharacterBody b in seated) b.GetComponent<PassengerSeatedGaze>().enabled = false;
            for (int i = 0; i < 6; i++) yield return null;
            float lifted = 0f, turned = 0f;
            for (int i = 0; i < seated.Length; i++)
            {
                Quaternion without = seated[i].Animator.GetBoneTransform(HumanBodyBones.Head).rotation;
                Quaternion delta = with[i] * Quaternion.Inverse(without);
                lifted += (delta * seated[i].Seat.FacingDirection).y;
                turned += Quaternion.Angle(with[i], without);
            }
            lifted /= seated.Length;
            turned /= seated.Length;
            Debug.Log($"電影院的觀眾看銀幕：{seated.Length} 人，頭平均轉了 {turned:F1} 度、往前看的方向平均抬高 {lifted:F3}");
            Assert.Greater(turned, 4f, "頭有轉（沒有的話是 IK 沒有作用）");
            Assert.Greater(lifted, 0.04f, "平均是抬起來看銀幕，不是更低");
        }

        // ---- 量亮度的小工具（和 AquariumPlayTests 同一個做法） ----

        Vector3 FaceCenter(SeatSpot seat) => new Vector3(seat.SitPosition.x, seat.SurfaceHeight + 0.70f, seat.SitPosition.z);

        /// <summary>膚色的測試球（半徑 0.1 m、中心在座面上方 0.70 m、sRGB (224, 172, 150)、標準 Lit、不發光）。</summary>
        void SkinSphere(SeatSpot seat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "【自動測試】膚色的測試球";
            _people.Add(go);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.position = FaceCenter(seat);
            go.transform.localScale = Vector3.one * 0.2f;
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "【自動測試】膚色" };
            material.SetColor("_BaseColor", new Color32(224, 172, 150, 255));
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            _testMaterials.Add(material);
        }

        /// <summary>和遊戲的鏡頭一樣：視野 60°、近 0.05 m、後製打開（URP 的 UniversalAdditionalCameraData，用反射設定）。</summary>
        Camera MeasureCamera()
        {
            if (_measureCamera != null) return _measureCamera;
            var go = new GameObject("【自動測試】量亮度的鏡頭");
            _measureCamera = go.AddComponent<Camera>();
            _measureCamera.enabled = false;
            _measureCamera.fieldOfView = 60f;
            _measureCamera.nearClipPlane = 0.05f;
            _measureCamera.farClipPlane = 500f;
            _measureCamera.clearFlags = CameraClearFlags.SolidColor;
            _measureCamera.backgroundColor = _root != null ? _root.CameraBackground : Color.black;
            SetPostProcessing(_measureCamera, true);
            return _measureCamera;
        }

        static void SetPostProcessing(Camera camera, bool on)
        {
            System.Type type = System.Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            Assert.IsNotNull(type, "找不到 URP 的 UniversalAdditionalCameraData");
            Component data = camera.GetComponent(type) ?? camera.gameObject.AddComponent(type);
            type.GetProperty("renderPostProcessing").SetValue(data, on);
        }

        /// <summary>先畫幾次，等 Editor 把著色器編好（沒編好時是青色的替代品）；一直沒編好就這次不量。</summary>
        static IEnumerator WarmUp(Camera camera)
        {
            for (int i = 0; i < 300; i++)
            {
                camera.transform.SetPositionAndRotation(new Vector3(0f, 1.5f, 1f), Quaternion.LookRotation(Vector3.forward));
                Render(camera, 64, 36);
                camera.transform.SetPositionAndRotation(new Vector3(0f, 1.5f, 9.5f), Quaternion.LookRotation(Vector3.back));
                Render(camera, 64, 36);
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

        static Color32[] Render(Camera camera, int width, int height)
        {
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

        /// <summary>從 eye 看 sphere（半徑 0.1 m）：球上的像素（每個像素打一條線算有沒有打到球）裡比較亮的那一半，平均亮度和 紅 ÷ 藍。</summary>
        static (float lit, float redOverBlue) MeasureSphere(Camera camera, Vector3 eye, Vector3 sphere)
        {
            camera.orthographic = false;
            camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(sphere - eye, Vector3.up));
            Color32[] pixels = Render(camera, MeasureWidth, MeasureHeight);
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
            Assert.Greater(hits.Count, 1000, "畫面裡看得到測試球");
            List<Color32> lit = hits.OrderByDescending(Luma).Take(hits.Count / 2).ToList();
            float red = (float)lit.Average(p => (double)p.r), blue = (float)lit.Average(p => (double)p.b);
            return ((float)lit.Average(p => (double)Luma(p)), red / Mathf.Max(blue, 1e-3f));
        }

        /// <summary>正交的鏡頭正對著銀幕、剛好框住銀幕（不開後製），畫出來的像素換成線性之後的平均。</summary>
        static Color RenderScreenAverage(Camera camera)
        {
            SetPostProcessing(camera, false);
            camera.orthographic = true;
            camera.orthographicSize = S.ScreenHeight / 2f * 0.98f;
            camera.transform.SetPositionAndRotation(new Vector3(0f, S.ScreenCenterY, S.ScreenZ - 0.30f), Quaternion.LookRotation(Vector3.forward));
            const int height = 120;
            int width = Mathf.RoundToInt(height * S.ScreenAspect);
            Color32[] pixels = Render(camera, width, height);
            camera.orthographic = false;
            SetPostProcessing(camera, true);
            double r = 0, g = 0, b = 0;
            foreach (Color32 p in pixels)
            {
                Color c = ((Color)p).linear;
                r += c.r;
                g += c.g;
                b += c.b;
            }
            return new Color((float)(r / pixels.Length), (float)(g / pixels.Length), (float)(b / pixels.Length), 1f);
        }

        // ---- 走路、找路、準心的小工具（和 CafePlayTests 同一個做法） ----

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

        /// <summary>從 start 走得到、站在階梯上（眼睛照那裡的地板 + 1.5 m）對不對得到這個座位的準心。</summary>
        static bool AimableFromSteps(SeatSpot seat, HashSet<(int, int)> reachable)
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
                    Vector3 eye = new Vector3(stand.x, S.WalkHeightAt(stand.z) + LocationAudit.EyeHeight, stand.z);
                    Vector3 toTarget = point - eye;
                    if (toTarget.magnitude > DesktopAim.Reach - 0.05f) continue;
                    IInteractable aimed = DesktopAim.FindTarget(new Ray(eye, toTarget.normalized));
                    if (aimed != null && ReferenceEquals(aimed, seat)) return true;
                }
            }
            return false;
        }

        /// <summary>地點裡全部的子網格（每個 Renderer 的每一種材質一個 Draw Call，不算批次合併）。</summary>
        int SubMeshes()
        {
            int count = 0;
            foreach (MeshRenderer r in _root.GetComponentsInChildren<MeshRenderer>())
            {
                Mesh mesh = r.GetComponent<MeshFilter>()?.sharedMesh;
                if (mesh != null) count += Mathf.Min(mesh.subMeshCount, r.sharedMaterials.Length);
            }
            return count;
        }

        /// <summary>合併的網格（renderer）裡離 point 最近的頂點有多遠。</summary>
        static float NearestVertex(Renderer renderer, Vector3 point)
        {
            Mesh mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
            Matrix4x4 m = renderer.transform.localToWorldMatrix;
            float best = float.MaxValue;
            foreach (Vector3 v in mesh.vertices) best = Mathf.Min(best, Vector3.Distance(m.MultiplyPoint3x4(v), point));
            return best;
        }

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
