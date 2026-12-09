using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
using S = Homebound.Runtime.Locations.AquariumSpec;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 水族館（地點 aquarium）實際建出來之後：通過地點的共通檢查、可走範圍沒有穿過實心的東西也沒有進水槽；定義檔和 prefab 照合約；
    /// start、heroine_bench 走得到；約會那兩個座位（date_seat_heroine、date_seat_player）是同一張長椅上相鄰的兩格、面向大水槽、離 heroine_bench 1.0 公尺內，
    /// 坐著往前看中間沒有東西；每個座位都對得到準心、站得起來、座面高和深度照她的身材；「離開」的位置（start 正後方）看得到；
    /// 五種魚的 FishMarker 照合約、跟著魚移動、留在水槽裡；沒有跟兒童區或酒有關的東西；來回建、刪不會留下材質、貼圖、網格。
    /// <para>
    /// 第二版（2026-12-09，夢幻感的光）：用鏡頭算到 RenderTexture 量亮度（約會座位上的膚色測試球、從座位往前看、從入口往裡看）；
    /// 會動的光變化很慢（相鄰兩幀幾乎一樣）；水槽的光的 cookie 是會動的水波光影；新加的面片少、便宜、不投影子；
    /// 來回兩次不留下 RenderTexture；水族館不碰共用的渲染設定（沒有加、也不開關任何 Renderer Feature）。
    /// </para>
    /// <para>
    /// 第三版（2026-12-10，四區、16 × 5 m 的大窗、三張無背長凳）：數字跟著新的格局改（每一處都有註明原本的數字）；
    /// 「從約會長凳看得到出口」改成「回到入口通道就看得到出口」（交辦要「轉個彎或穿過開口才看到大水槽」，大水槽廳本來就看不到入口）。
    /// 參觀的人（真的乘客）的檢查在 <see cref="AquariumVisitorPlayTests"/>。
    /// </para>
    /// </summary>
    public class AquariumPlayTests
    {
        const string Folder = "Assets/Homebound/Content/Locations/Aquarium/";

        LocationRoot _root;
        LocationDefinition _definition;
        /// <summary>測試自己建的假人（坐著、站著的人和她）：TearDown 只刪這些。</summary>
        readonly List<GameObject> _people = new List<GameObject>();

        [UnitySetUp]
        public IEnumerator BuildAquarium()
        {
            _definition = LocationTestUtil.LoadAsset<LocationDefinition>(Folder + "Aquarium.asset");
            Assert.IsNotNull(_definition, "找不到水族館的定義檔 " + Folder + "Aquarium.asset");
            LocationTestUtil.ClearScene();
            _root = LocationTestUtil.BuildStandalone<AquariumLocation>(definition: _definition);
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

        Collider Acrylic => _root.GetComponentsInChildren<Collider>().Single(c => c.name == AquariumHall.AcrylicName);

        // ---- 1. 共通檢查、可走範圍 ----

        [UnityTest]
        public IEnumerator PassesTheLocationAudit_AndTheWalkableAreaNeitherCutsThroughSolidsNorEntersTheTank()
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

            // 不能進水槽：可走範圍的每一點都在壓克力的這一側，而且水槽的水（含水母水槽）裡沒有任何一點走得到
            var area = (RectWalkableArea)_root.Walkable;
            Bounds water = S.TankWater;
            foreach (Rect r in area.Areas)
            {
                Assert.LessOrEqual(r.yMax, Acrylic.bounds.min.z - 0.12f, "可走範圍伸到壓克力（鏡頭會貼進去）");
                Assert.LessOrEqual(r.yMax, water.min.z, "可走範圍伸進水槽");
            }
            foreach (S.JellyTank tank in S.JellyTanks)
                Assert.IsFalse(_root.Walkable.Contains(new Vector3(tank.Center.x, 0f, tank.Center.z)), $"{tank.Name} 的中心在可走範圍內");
            // 地面是平的：可走範圍底下都是 y = 0 的地板（每一區、每個開口都取一點）
            var floorProbes = new List<Vector3> { S.StartSpot, S.HeroineBenchSpot, S.PlayerDateSeat.StandPosition };
            foreach (S.Room room in S.Rooms) floorProbes.Add(new Vector3(S.WalkableRect(room).center.x, 0f, S.WalkableRect(room).center.y));
            foreach (Rect passage in S.PassageRects) floorProbes.Add(new Vector3(passage.center.x, 0f, passage.center.y));
            foreach (Vector3 p in floorProbes.Where(q => _root.Walkable.Contains(q)))
            {
                Assert.IsTrue(Physics.Raycast(p + Vector3.up * 0.15f, Vector3.down, out RaycastHit floor, 1f), $"{p} 底下沒有地板");
                Assert.AreEqual(0f, floor.point.y, 1e-3f, $"{p} 的地板不是 y = 0");
                Assert.AreEqual(AquariumHall.FloorName, floor.collider.name);
            }
        }

        // ---- 2. 定義檔、prefab ----

        [UnityTest]
        public IEnumerator Definition_IsThePublicAquariumWithPassengers_AndThePrefabReferencesTheShaders()
        {
            yield return null;
            Assert.AreEqual("aquarium", _definition.id);
            Assert.AreEqual("水族館", _definition.displayName);
            Assert.AreEqual(LocationPrivacy.Public, _definition.privacy);
            Assert.IsTrue(_definition.hasPassengers, "水族館有背景人物");
            CollectionAssert.IsEmpty(_definition.Validate());

            GameObject prefab = _definition.prefab;
            Assert.IsNotNull(prefab, "定義檔要指定 prefab");
            var prefabRoot = prefab.GetComponent<LocationRoot>();
            Assert.IsNotNull(prefabRoot, "prefab 的根物件要有 LocationRoot");
            Assert.AreSame(_definition, prefabRoot.Definition, "prefab 記得自己的定義檔");
            var builder = prefab.GetComponent<AquariumLocation>();
            Assert.IsNotNull(builder, "prefab 的根物件要有水族館的建造器");
            Assert.AreEqual(1, prefab.GetComponents<LocationBuilder>().Length, "只有一個建造器");
            Assert.AreEqual(0, prefab.transform.childCount, "prefab 只有根物件，幾何在進入 Play Mode 時才建");

            // 自己的著色器：prefab 引用四個範本材質（建置出來的遊戲一定帶著它們），著色器在這台電腦能用
            var templates = new (Material material, string shader)[]
            {
                (builder.FishTemplate, AquariumMaterials.FishShaderName), (builder.JellyTemplate, AquariumMaterials.JellyShaderName),
                (builder.UnderwaterTemplate, AquariumMaterials.UnderwaterShaderName), (builder.GlowTemplate, AquariumMaterials.GlowShaderName),
            };
            foreach ((Material material, string shader) in templates)
            {
                Assert.IsNotNull(material, $"prefab 要引用 {shader} 的範本材質");
                Assert.AreEqual(shader, material.shader.name);
                Assert.IsTrue(material.shader.isSupported, $"{shader} 在這台電腦不能用");
                Assert.IsTrue(material.enableInstancing, $"{shader} 的範本材質要開 GPU instancing（VR 的單通道實例化變體才會留在建置裡）");
            }

            // 從 prefab 建出來（和遊戲裡換地點一樣）：魚的材質是範本的複本
            LocationTestUtil.DestroyAllLocations();
            yield return null;
            LocationRoot fromPrefab = Homebound.Runtime.GameRoot.CreateLocation(_definition);
            yield return null;
            Assert.IsTrue(fromPrefab.IsBuilt);
            Assert.AreEqual("aquarium", fromPrefab.Id);
            Assert.AreEqual(S.Seats.Length, fromPrefab.GetComponentsInChildren<SeatSpot>().Length);
            Assert.IsNotNull(fromPrefab.FindSpawn(S.HeroineBenchSpawnId));
            foreach (Renderer r in AquariumFish.Renderers(fromPrefab.transform))
                Assert.IsTrue(templates.Any(t => t.material.shader == r.sharedMaterial.shader), $"{r.name} 的材質不是用範本的著色器");
            Assert.AreEqual(5, fromPrefab.GetComponentsInChildren<FishMarker>().Select(f => f.SpeciesId).Distinct().Count());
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

            Vector3 forward = start.Facing * Vector3.forward;
            Assert.Greater(Vector3.Dot(forward, Vector3.forward), 0.999f, "start 面向廳內（+Z，背對出入口）");
            Assert.AreEqual(1.0f, start.Position.z, 1e-3f, "start 在出入口內側 1.0 m");
            // start 的正後方是出入口：那裡沒有牆（打一條往後的線，穿過開口、打到走廊的盡頭以外的東西都不是牆）
            Vector3 behind = start.Position - forward * S.ExitBehindStart + Vector3.up * S.ExitHeight;
            Assert.That(behind.x, Is.InRange(S.EntranceLeftX, S.EntranceRightX), "出入口在 start 的正後方");
            Assert.AreEqual(0f, behind.z, 1e-3f, "start 正後方 1.0 m 就是出入口那面牆");
            Assert.IsFalse(Physics.Raycast(start.Position + Vector3.up * S.ExitHeight, -forward, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                "start 的正後方被擋住（出入口要在那裡）");

            // heroine_bench 面向約會長椅（也面向大水槽）
            Vector3 toBench = DateSeat(S.HeroineDateSeatName).SitPosition - heroine.Position;
            Assert.Greater(Vector3.Dot(heroine.Facing * Vector3.forward, Vector3.forward), 0.99f, "heroine_bench 面向大水槽");
            Assert.Greater(Vector3.Dot(heroine.Facing * Vector3.forward, toBench.normalized), 0.7f, "heroine_bench 面向長椅");

            Vector3 end = Walk(_root.Walkable, S.PathToHeroineBench);
            Assert.Less(Vector3.Distance(end, heroine.Position), 0.02f);
            HashSet<(int, int)> reachable = Flood(p => _root.Walkable.Contains(p), start.Position);
            Assert.IsTrue(Reaches(p => _root.Walkable.Contains(p), reachable, heroine.Position), "從 start 走得到 heroine_bench");
        }

        // ---- 4. 約會的座位 ----

        [UnityTest]
        public IEnumerator DateSeats_AreNeighboursFacingTheTank_WithinOneMeterOfTheBenchSpot_AndTheViewIsClear()
        {
            yield return null;
            SeatSpot her = DateSeat(S.HeroineDateSeatName);
            SeatSpot player = DateSeat(S.PlayerDateSeatName);
            Assert.AreEqual("date_seat_heroine", her.name);
            Assert.AreEqual("date_seat_player", player.name);
            Assert.Greater(Vector3.Dot(her.FacingDirection, player.FacingDirection), 0.999f, "兩個座位朝向相同");
            Vector3 toAcrylic = Acrylic.bounds.center - player.SitPosition;
            toAcrylic.y = 0f;
            Assert.Greater(Vector3.Dot(player.FacingDirection, toAcrylic.normalized), 0.99f, "面向大水槽");
            float spacing = Vector3.Distance(her.SeatCenter, player.SeatCenter);
            Assert.That(spacing, Is.InRange(0.55f, 0.65f), $"兩格中心相距 {spacing:F3} m");
            Assert.AreSame(her.transform.parent, player.transform.parent);
            // 同一張長椅：兩格之間沒有扶手、沒有空隙（中間正下方是同一張長椅的底座）
            Vector3 middle = (her.SeatCenter + player.SeatCenter) / 2f;
            Assert.IsTrue(Physics.Raycast(middle + Vector3.up * 0.3f, Vector3.down, out RaycastHit under, 1f));
            Assert.AreEqual(S.DateBench.Name, under.collider.name, "兩格之間是同一張長椅");

            LocationSpawnPoint bench = _root.FindSpawn(S.HeroineBenchSpawnId);
            float toHer = Vector3.Distance(her.SitPosition, bench.Position);
            float toPlayer = Vector3.Distance(player.SitPosition, bench.Position);
            Debug.Log($"水族館：heroine_bench 到 date_seat_heroine {toHer:F3} m、到 date_seat_player {toPlayer:F3} m；兩格相距 {spacing:F3} m");
            Assert.LessOrEqual(toHer, 1.0f, $"date_seat_heroine 離 heroine_bench {toHer:F3} m");
            Assert.LessOrEqual(toPlayer, 1.0f, $"date_seat_player 離 heroine_bench {toPlayer:F3} m");

            // 坐著的眼睛（座位上方 1.15 m）往前看：第一個打到的是大水槽的壓克力，中間沒有實心的東西；
            // 往前看的視野（左右各 25 度、往上 10 度、往下 4 度；再往下就是窗下緣的矮牆）裡也沒有站著的人的位置
            foreach (SeatSpot seat in new[] { player, her })
            {
                Vector3 eye = seat.SitPosition + Vector3.up * 1.15f;
                foreach (float yaw in new[] { 0f, -25f, 25f })
                {
                    foreach (float pitch in new[] { 0f, -10f, 4f })
                    {
                        Vector3 dir = Quaternion.Euler(pitch, yaw, 0f) * seat.FacingDirection;
                        Assert.IsTrue(Physics.Raycast(eye, dir, out RaycastHit hit, 12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                            $"{seat.name} 坐著往前看（{yaw}°、{pitch}°）什麼都沒打到");
                        Assert.AreEqual(AquariumHall.AcrylicName, hit.collider.name, $"{seat.name} 坐著往前看（{yaw}°、{pitch}°），被 {hit.collider.name} 擋住");
                        float distance = hit.distance;
                        foreach (PassengerSpot spot in _root.PassengerSpots)
                        {
                            Vector3 body = spot.Position + Vector3.up * 1.2f;
                            Vector3 along = Vector3.Project(body - eye, dir);
                            if (Vector3.Dot(along, dir) < 0f || along.magnitude > distance) continue;
                            Assert.Greater(Vector3.Distance(body, eye + along), PassengerPresence.DefaultStandingRadius,
                                $"站著的人的位置 {spot.Position} 擋在 {seat.name} 和大水槽之間");
                        }
                    }
                }
            }
            float view = Vector3.Distance(new Vector3(player.SitPosition.x, 0f, player.SitPosition.z), new Vector3(player.SitPosition.x, 0f, Acrylic.bounds.min.z));
            // 第三版：3–5 m → 5.5–8 m（窗從 8 m 變 16 m 寬：窗佔滿視野，前面留得出站著看的空地）
            Assert.That(view, Is.InRange(5.5f, 8.0f), $"約會長凳離壓克力 {view:F2} m");
        }

        /// <summary>乘客系統把人放進來時，約會那兩格一定留空（在 heroine_bench 的 1.2 公尺內），其他座位都可以坐。</summary>
        [UnityTest]
        public IEnumerator OnlyTheDateSeats_AreKeptFreeOfBackgroundPeople()
        {
            yield return null;
            Vector3 bench = _root.FindSpawn(S.HeroineBenchSpawnId).Position;
            SeatSpot[] reserved = Seats().Where(s => Vector3.Distance(s.SitPosition, bench) < PassengerCrowd.HeroineClearance).ToArray();
            CollectionAssert.AreEquivalent(new[] { S.HeroineDateSeatName, S.PlayerDateSeatName }, reserved.Select(s => s.name));
            // 第三版：4–6 個 → 30–40 個（地方大了四倍；「有空位」時乘客系統只抽一成五站著，要夠多個才有「大部分站著看缸」）
            Assert.That(_root.PassengerSpots.Count, Is.InRange(30, 40), "站著看魚的位置 30–40 個");
            foreach (PassengerSpot spot in _root.PassengerSpots)
            {
                Assert.AreEqual(PassengerPose.Stand, spot.Pose);
                Assert.GreaterOrEqual(Vector3.Distance(spot.Position, bench), PassengerCrowd.HeroineClearance);
                Assert.IsTrue(_root.Walkable.Contains(spot.Position), $"站著的位置 {spot.Position} 在地板上（可走範圍內）");
            }
        }

        // ---- 5. 每個座位 ----

        [UnityTest]
        public IEnumerator EverySeat_CanBeAimedAt_StandsUpIntoTheWalkableArea_AndFitsHerSittingPose()
        {
            yield return null;
            SeatSpot[] seats = Seats();
            Assert.AreEqual(S.Seats.Length, seats.Length);
            Assert.That(seats.Length, Is.InRange(8, 12), "8–12 個座位（含約會那兩個）");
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

                // 座面高 = 電車長椅；座墊深 0.40–0.46；膝蓋在前緣前面至少 3 公分
                Assert.AreEqual(TrainCarSpec.SeatSurfaceHeight, seat.SurfaceHeight, 1e-4f, label + " 的座面高");
                float depth = seat.transform.lossyScale.z;
                Assert.That(depth, Is.InRange(0.40f, 0.46f), label + " 的座墊深");
                float knee = Vector3.Dot(seat.HipsPoint - seat.SeatCenter, seat.FacingDirection) + 0.362f;
                Assert.GreaterOrEqual(knee, depth / 2f + 0.03f - 1e-4f, label + $"：膝蓋在前緣前面 {(knee - depth / 2f) * 100f:F1} 公分");
                Assert.Greater(Vector3.Dot(seat.FacingDirection, Vector3.forward), 0.999f, label + " 面向大水槽");
            }
        }

        /// <summary>
        /// 長凳的底座前後都封到地板、和座墊的邊切齊（座墊前緣的下面沒有比它更突出的東西）。
        /// 第三版是無背長凳：原本檢查「靠背要有一個碰撞體」，改成「座面以上沒有任何長凳的東西」（沒有靠背、沒有扶手，從後面看不擋大水槽）。
        /// </summary>
        [UnityTest]
        public IEnumerator BenchFronts_AreClosedAndFlush_NothingSticksOutUnderTheCushionEdge()
        {
            yield return null;
            Collider[] colliders = _root.GetComponentsInChildren<Collider>();
            foreach (SeatSpot seat in Seats())
            {
                float frontEdge = seat.SeatCenter.z + seat.transform.lossyScale.z / 2f;
                float backEdge = seat.SeatCenter.z - seat.transform.lossyScale.z / 2f;
                // 從前面（和後面）貼著地板、在座墊底下的幾個高度往座位打線：都在座墊的邊的位置被擋住（箱形，底下不是空的）
                foreach (float y in new[] { 0.10f, 0.20f, 0.33f })
                {
                    Vector3 origin = new Vector3(seat.SeatCenter.x, y, frontEdge + 0.04f);
                    Assert.IsTrue(Physics.Raycast(origin, Vector3.back, out RaycastHit hit, 1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                        $"{seat.name} {seat.SitPosition:F2}：高 {y} m 的地方長凳底下是空的");
                    Assert.AreEqual(0.04f, hit.distance, 0.012f, $"{seat.name}：前板沒有和座墊前緣切齊（{hit.distance:F3} m）");
                    origin = new Vector3(seat.SeatCenter.x, y, backEdge - 0.04f);
                    Assert.IsTrue(Physics.Raycast(origin, Vector3.forward, out hit, 1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                        $"{seat.name} {seat.SitPosition:F2}：高 {y} m 的地方，從後面看長凳底下是空的");
                    Assert.AreEqual(0.04f, hit.distance, 0.012f, $"{seat.name}：後板沒有和座墊後緣切齊（{hit.distance:F3} m）");
                }
            }
            // 長凳的碰撞體都不比座墊的邊突出；無背：座面以上沒有任何長凳的東西
            foreach (S.Bench bench in S.Benches)
            {
                Collider[] mine = colliders.Where(x => x.name == bench.Name).ToArray();
                Assert.AreEqual(1, mine.Length, $"{bench.Name} 的底座要有一個碰撞體");
                Assert.LessOrEqual(mine[0].bounds.max.z, bench.FrontZ + 1e-3f, $"{bench.Name} 比座墊前緣突出");
                Assert.GreaterOrEqual(mine[0].bounds.min.z, bench.BackZ - 1e-3f, $"{bench.Name} 比座墊後緣突出");
                Assert.LessOrEqual(mine[0].bounds.max.y, S.SeatHeight + 1e-3f, $"{bench.Name} 是無背長凳");
                Assert.IsFalse(colliders.Any(x => x.name.StartsWith(bench.Name) && x.name.Contains("靠背")), $"{bench.Name} 沒有靠背");
                var above = new Vector3(bench.CenterX, S.SeatHeight + 0.3f, bench.SeatZ - S.CushionDepth / 2f - 0.05f);
                Assert.IsFalse(Physics.Raycast(above, Vector3.forward, 1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), $"{bench.Name} 座面以上有東西");
            }
            Transform hall = _root.transform.Find(AquariumLocation.InteriorGroupName + "/" + AquariumZoneParts.GroupName(AquariumZone.TankHall));
            Assert.IsNotNull(hall, "大水槽廳的零件合併在自己的群組");
        }

        // ---- 6. 「離開」 ----

        /// <summary>
        /// 流程會在 start 正後方 1.0 公尺、高 1.2 公尺放「離開」的按壓目標（1.4 × 2.4 × 0.4）。這裡照同樣的數字放一個：
        /// 從 start 準心對得到；回到入口通道（從水母廳回來、從小魚缸的走廊回來）就看得到它、中間沒有東西擋住（離得遠，要走近才按得到）。
        /// 第三版：原本是「從 date_seat_player 站起來的位置看得到」；交辦要大水槽「轉個彎或穿過開口才看到」，大水槽廳和入口之間隔著水母廳，
        /// 看不到入口是格局本來的樣子。改成：從約會座位站起來走得回出入口（連通），回到通道就看得到出口。
        /// </summary>
        [UnityTest]
        public IEnumerator Exit_BehindStart_CanBeAimedAtFromStart_AndIsInPlainSightOnceBackInTheCorridor()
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
            // 從約會座位站起來，走得回出入口（可走範圍連通）
            HashSet<(int, int)> fromSeat = Flood(p => _root.Walkable.Contains(p), player.StandPosition);
            Assert.IsTrue(Reaches(p => _root.Walkable.Contains(p), fromSeat, new Vector3(start.Position.x, 0f, 0.6f)), "從約會座位站起來走得回出入口");
            // 回到入口通道就看得到出口：從水母廳回到通道的開口前、從小魚缸的走廊回到通道的開口前、通道的中間
            var backInCorridor = new[]
            {
                new Vector3(-0.6f, 0f, S.CorridorToJelly.Center), new Vector3(0.9f, 0f, S.FinaleToCorridor.Center + 0.3f), new Vector3(0f, 0f, 6.0f),
            };
            foreach (Vector3 stand in backInCorridor)
            {
                Assert.IsTrue(_root.Walkable.Contains(stand), $"{stand} 在可走範圍內");
                Vector3 corridorEye = stand + Vector3.up * LocationAudit.EyeHeight;
                foreach (float offset in new[] { 0f, -0.45f, 0.45f })
                {
                    Vector3 target = box.bounds.center + Vector3.right * offset;
                    Vector3 direction = (target - corridorEye).normalized;
                    Assert.IsTrue(Physics.Raycast(corridorEye, direction, out RaycastHit hit, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                        $"從 {stand} 往出入口看，什麼都沒打到");
                    Assert.AreSame(box, hit.collider, $"從 {stand} 看「離開」（偏 {offset} m），被 {hit.collider.name} 擋住");
                    if (offset == 0f) Debug.Log($"水族館：從 {stand} 到「離開」 {hit.distance:F2} m（準心 2 m，要走近才按得到）");
                }
            }
            // 走到出入口前就按得到
            Vector3 near = new Vector3(start.Position.x, 0f, 1.6f);
            Assert.IsTrue(_root.Walkable.Contains(near));
            Vector3 nearEye = near + Vector3.up * LocationAudit.EyeHeight;
            Assert.AreSame(exit, DesktopAim.FindTarget(new Ray(nearEye, (box.bounds.center - nearEye).normalized)));

            // 可走範圍不會讓鏡頭進到「離開」裡面；它沒有蓋到任何座位或站著的人的位置
            List<string> inside = LocationAudit.FindWalkableInsideSolids(_root, 0.05f, 10);
            Assert.IsEmpty(inside, Lines(inside));
            Bounds grown = box.bounds;
            grown.Expand(0.1f);
            foreach (SeatSpot seat in Seats()) Assert.IsFalse(grown.Intersects(seat.GetComponent<Collider>().bounds), $"座位 {seat.SitPosition} 伸進「離開」的範圍");
            foreach (PassengerSpot spot in _root.PassengerSpots) Assert.IsFalse(grown.Contains(spot.Position + Vector3.up), "站著的人的位置在「離開」的範圍裡");
            Object.Destroy(exit.gameObject);
        }

        // ---- 7. 魚的標記 ----

        [UnityTest]
        public IEnumerator FishMarkers_FollowTheContract_MoveWithTheFish_AndStayInTheirTanks()
        {
            yield return null;
            FishMarker[] markers = _root.GetComponentsInChildren<FishMarker>();
            Assert.GreaterOrEqual(markers.Length, 5, "至少 5 個 FishMarker");
            foreach ((string id, string name) in S.Species)
            {
                FishMarker[] ofSpecies = markers.Where(m => m.SpeciesId == id).ToArray();
                Assert.IsNotEmpty(ofSpecies, $"沒有 {id} 的 FishMarker");
                foreach (FishMarker m in ofSpecies)
                {
                    Assert.AreEqual(name, m.DisplayName, $"{id} 的顯示名稱");
                    Assert.Greater(m.GazeRadius, 0.1f, $"{id} 的 GazeRadius");
                    Assert.Less(m.GazeRadius, 3f, $"{id} 的 GazeRadius");
                    Assert.IsEmpty(m.GetComponentsInChildren<Collider>(), $"{id} 的標記不能有碰撞體");
                }
            }
            CollectionAssert.IsSubsetOf(markers.Select(m => m.SpeciesId).Distinct(), S.Species.Select(s => s.Id), "沒有合約以外的魚種 id");

            Dictionary<FishMarker, Vector3> before = markers.ToDictionary(m => m, m => m.transform.position);
            // 跑幾十幀（至少 40 幀，而且游動的時間至少過了 0.5 秒：沒有畫面的 Unity 一幀可能不到 1 毫秒）
            var swimmer = _root.GetComponentInChildren<AquariumSwimmer>();
            Assert.IsNotNull(swimmer);
            float started = swimmer.SwimTime;
            for (int i = 0; i < 40 || (swimmer.SwimTime - started < 0.5f && i < 20000); i++) yield return null;
            Assert.GreaterOrEqual(swimmer.SwimTime - started, 0.5f, "游動的時間沒有前進");
            Bounds water = S.TankWater;
            foreach (FishMarker m in markers)
            {
                Vector3 p = m.transform.position;
                float moved = Vector3.Distance(p, before[m]);
                if (m.SpeciesId == S.JellyfishId)
                {
                    S.JellyTank tank = S.JellyTanks.Single(t => new Vector2(t.Center.x - p.x, t.Center.z - p.z).magnitude < 0.01f);
                    Assert.IsTrue(tank.Water.Contains(p), $"{m.name} 不在 {tank.Name} 的水裡");
                    Assert.Greater(Mathf.Abs(p.y - before[m].y), 1e-5f, $"{m.name} 沒有上下漂");
                    continue;
                }
                Assert.IsTrue(water.Contains(p), $"{m.name}（{m.SpeciesId}）{p} 不在大水槽裡");
                Assert.Greater(moved, 1e-3f, $"{m.name}（{m.SpeciesId}）40 幀之後沒有移動");
            }

            // 長時間（直接算 20 分鐘的每一秒）：大水槽的標記一直在水裡
            float now = swimmer.SwimTime;
            for (float t = 0f; t <= 1200f; t += 1f)
            {
                swimmer.Advance(t);
                foreach (FishMarker m in markers)
                    if (m.SpeciesId != S.JellyfishId) Assert.IsTrue(water.Contains(m.transform.position), $"t = {t}：{m.name} 游出大水槽");
            }
            swimmer.Advance(now);
        }

        // ---- 8. 內容規則：名字 ----

        static readonly string[] ForbiddenWords =
        {
            // 兒童區
            "兒童", "孩", "親子", "幼", "kid", "child", "toddler", "baby", "觸摸", "touch", "遊戲區", "playground", "吉祥物", "mascot",
            "海豚", "dolphin", "表演", "show", "海獅", "sea lion",
            // 酒
            "酒", "啤", "wine", "beer", "sake", "whisk", "alcohol", "liquor", "cocktail", "vodka", "brandy", "champagne", "bottle", "瓶", "高腳",
            // 人像、監視器、鏡子
            "監視", "camera", "鏡子", "mirror", "poster", "海報", "照片", "photo", "人像", "portrait", "潛水員", "diver",
        };
        static readonly Regex BarWord = new Regex(@"(^|[^a-z])(bar|pub|izakaya)([^a-z]|$)", RegexOptions.IgnoreCase);

        [UnityTest]
        public IEnumerator NothingIsNamedAfterAChildrensArea_Alcohol_PortraitsCamerasOrMirrors_AndThereIsNoText()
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
            Assert.Greater(names.Count, 80);
            foreach (string name in names)
            {
                string lower = name.ToLowerInvariant();
                foreach (string word in ForbiddenWords)
                    Assert.IsFalse(lower.Contains(word), $"「{name}」的名字跟兒童區、酒、人像、監視器或鏡子有關（{word}）");
                Assert.IsFalse(BarWord.IsMatch(name), $"「{name}」的名字像酒吧");
            }
            Assert.IsEmpty(_root.GetComponentsInChildren<Camera>(true), "地點裡不能有鏡頭（監視器、鏡子）");
            foreach (Component c in _root.GetComponentsInChildren<Component>(true))
            {
                if (c == null) continue;
                string type = c.GetType().Name;
                Assert.IsFalse(type.Contains("Text") || type.Contains("TMP"), $"{c.name} 上有文字元件 {type}：水族館裡不能有任何文字");
            }
        }

        // ---- 9. 釋放 ----

        /// <summary>
        /// 來回建、刪兩次（像換地點那樣），材質、貼圖、網格的數量不會增加。魚群和水母是合成好的網格（沒有 ComputeBuffer／GraphicsBuffer），
        /// 所以「緩衝區有釋放」這一項是：魚用的網格、材質都跟著地點刪掉。
        /// </summary>
        [UnityTest]
        public IEnumerator RebuildingTwice_LeavesNoMaterialsTexturesOrMeshesBehind_IncludingTheFish()
        {
            var owned = _root.GetComponentInChildren<ApartmentOwnedAssets>();
            Assert.IsNotNull(owned, "水族館產生的材質、貼圖、網格要登記給 ApartmentOwnedAssets");
            Assert.Greater(owned.Count, 40);
            var mine = new List<Object>();
            foreach (Renderer r in _root.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material material in r.sharedMaterials)
                    if (material != null && !CarMeshes.IsShared(material)) mine.Add(material);
                var filter = r.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null && !CarMeshes.IsShared(filter.sharedMesh)) mine.Add(filter.sharedMesh);
            }
            var fish = new List<Object>();
            foreach (Renderer r in AquariumFish.Renderers(_root.transform))
            {
                fish.Add(r.sharedMaterial);
                fish.Add(r.GetComponent<MeshFilter>().sharedMesh);
            }
            Assert.AreEqual(18, fish.Count, "9 個魚的 Renderer（魚群、6 隻大動物、水母、小魚缸的小魚）");
            // 範本材質（資產）不在裡面：刪地點不能刪到它們
            var builder = _definition.prefab.GetComponent<AquariumLocation>();
            foreach (Material template in new[] { builder.FishTemplate, builder.JellyTemplate, builder.UnderwaterTemplate, builder.GlowTemplate })
                Assert.IsFalse(mine.Contains(template), "地點用的是範本的複本，不是範本本身");
            List<string> names = mine.Select(o => o.name).ToList();
            Assert.Greater(mine.Count, 30);

            Object.Destroy(_root.gameObject);
            yield return null;
            yield return null;
            for (int i = 0; i < mine.Count; i++) Assert.IsTrue(mine[i] == null, $"{names[i]} 沒有跟著地點刪掉");
            foreach (Object o in fish) Assert.IsTrue(o == null, "魚用的網格、材質沒有跟著地點刪掉");
            foreach (Material template in new[] { builder.FishTemplate, builder.JellyTemplate, builder.UnderwaterTemplate, builder.GlowTemplate })
                Assert.IsTrue(template != null, "範本材質（資產）被刪掉了");

            int before = CountAssets();
            for (int i = 0; i < 2; i++)
            {
                LocationRoot root = LocationTestUtil.BuildStandalone<AquariumLocation>(definition: _definition);
                yield return null;
                Assert.IsTrue(root.IsBuilt);
                Assert.Greater(CountAssets(), before, "建好的水族館有自己的材質、貼圖、網格");
                Object.Destroy(root.gameObject);
                yield return null;
                yield return null;
            }
            int after = CountAssets();
            Assert.LessOrEqual(after, before, $"來回兩次之後，材質＋貼圖＋網格從 {before} 個變成 {after} 個：水族館的東西沒有刪乾淨");
        }

        static int CountAssets()
        {
            return Resources.FindObjectsOfTypeAll<Material>().Length + Resources.FindObjectsOfTypeAll<Texture2D>().Length
                + Resources.FindObjectsOfTypeAll<Mesh>().Length;
        }

        // ---- 其他：預算、效能、她和人在場時、補光、範圍 ----

        [UnityTest]
        public IEnumerator Budget_OneShadowLight_FewRealtimeLights_FishInSevenDraws_AndCollidersOnlyOnSolidsOrInteractables()
        {
            yield return null;
            Light[] lights = _root.GetComponentsInChildren<Light>(true);
            Light[] shadowed = lights.Where(l => l.shadows != LightShadows.None).ToArray();
            CollectionAssert.AreEquivalent(new[] { AquariumLocation.TankLightName }, shadowed.Select(l => l.name), "會投影子的即時燈只有水槽的藍光一盞（上限 2 盞）");
            Assert.LessOrEqual(lights.Length, 10, "即時燈最多 10 盞（其他靠發光材質；第二版從 8 放寬到 10）");

            List<Renderer> fish = AquariumFish.Renderers(_root.transform);
            Assert.AreEqual(9, fish.Count, "魚：魚群 1、大動物 6、水母 1、小魚缸的小魚 1（第三版：7 → 9）");
            Assert.LessOrEqual(fish.Count, 10, "整個水族館的魚，繪製批次在 10 個以內");
            int fishTriangles = 0;
            foreach (Renderer r in fish)
            {
                Assert.AreEqual(ShadowCastingMode.Off, r.shadowCastingMode, $"{r.name} 不投影子");
                Assert.AreEqual(1, r.sharedMaterials.Length, $"{r.name} 只有一個材質（一次繪製）");
                Mesh mesh = r.GetComponent<MeshFilter>().sharedMesh;
                Assert.AreEqual(1, mesh.subMeshCount);
                fishTriangles += (int)mesh.GetIndexCount(0) / 3;
            }
            // 魚群不是一條一個物件
            Assert.Less(_root.GetComponentsInChildren<Transform>(true).Length, 900, "物件數不能跟著魚的數量增加");
            Renderer school = fish.Single(r => r.name == AquariumFish.SchoolRendererName);
            Assert.GreaterOrEqual(school.GetComponent<MeshFilter>().sharedMesh.vertexCount, S.SardineCount * 10, "整群合成一個網格");
            Assert.IsTrue(school.bounds.Contains(S.TankWater.center) && school.bounds.size.x >= S.TankWidth, "魚群的包圍盒是整個水槽（著色器裡會動）");

            foreach (Collider c in _root.GetComponentsInChildren<Collider>())
            {
                bool interactable = c.GetComponentInParent<IInteractable>() != null;
                bool solid = c.transform.parent != null && c.transform.parent.name == AquariumLocation.SolidsGroupName;
                Assert.IsTrue(interactable || solid, $"{c.name} 的碰撞體不是互動物件也不是實心物件");
            }
            Assert.AreEqual(1, _root.GetComponentsInChildren<ReflectionProbe>().Length, "一個反射探針");
            int renderers = _root.GetComponentsInChildren<MeshRenderer>().Length;
            long triangles = 0;
            foreach (MeshFilter f in _root.GetComponentsInChildren<MeshFilter>())
                if (f.sharedMesh != null) triangles += f.sharedMesh.GetIndexCount(0) / 3;
            int passes = school.sharedMaterial.passCount;
            Debug.Log($"水族館：MeshRenderer {renderers} 個、三角形 {triangles} 個（魚 {fishTriangles} 個）、即時燈 {lights.Length} 盞（投影子 {shadowed.Length} 盞）、"
                + $"魚的 Renderer {fish.Count} 個（每個一個材質；著色器有 Forward、DepthOnly、MotionVectors 三個 pass：只有做深度預先繪製時多畫 DepthOnly，"
                + $"只有打開時間累積的抗鋸齒時多畫 MotionVectors）、碰撞體 {_root.GetComponentsInChildren<Collider>().Length} 個");
            // 2026-12-10（render-lab）：多了 MotionVectors pass（時間累積的抗鋸齒、放大用；預設的 MSAA 4× 不畫它），pass 的清單照樣逐一檢查
            Assert.AreEqual(3, passes, "魚的著色器：Forward、DepthOnly、MotionVectors");
            CollectionAssert.AreEqual(new[] { "Forward", "DepthOnly", "MotionVectors" },
                Enumerable.Range(0, passes).Select(i => school.sharedMaterial.GetPassName(i)).ToArray(), "魚的著色器的 pass（順序也不變：截圖、cookie 用的序號不變）");
            Assert.LessOrEqual(renderers, 110, "繪製的物件太多（裝飾零件要依材質合併）");
        }

        [UnityTest]
        public IEnumerator FishUpdate_CostsAFractionOfAMillisecondPerFrame()
        {
            yield return null;
            var swimmer = _root.GetComponentInChildren<AquariumSwimmer>();
            Assert.AreEqual(S.Animals.Length, swimmer.AnimalCount);
            Assert.AreEqual(6, swimmer.AnimalCount, "大動物 6 隻（第三版：5 → 6）");
            Assert.AreEqual(S.JellyTanks.Length, swimmer.JellyGroupCount);
            const int frames = 2000;
            for (int i = 0; i < 50; i++) swimmer.Advance(i / 90f);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < frames; i++) swimmer.Advance(i / 90f);
            watch.Stop();
            double perFrame = watch.Elapsed.TotalMilliseconds / frames;
            Debug.Log($"水族館：魚每一幀的更新（AquariumSwimmer.Advance：時間、魚群中心、{swimmer.AnimalCount} 隻大動物、{swimmer.JellyGroupCount} 個水母標記）平均 {perFrame * 1000.0:F1} 微秒（{frames} 次）");
            Assert.Less(perFrame, 0.2, $"魚每一幀的更新 {perFrame:F3} ms");
        }

        /// <summary>
        /// 她站在 heroine_bench（走路範圍半徑 0.6 m）、其他座位都坐了人、站著的位置都站了人的時候：
        /// 從 start 還走得到一個對得到 date_seat_player 準心的位置，坐得下、也站得起來；她坐到自己的位子之後也一樣，而且坐在旁邊看得到她。
        /// </summary>
        [UnityTest]
        public IEnumerator WithTheHeroineAtTheBench_AndEveryOtherSeatTaken_ThePlayerCanStillReachSitAndLeaveHisSeat()
        {
            yield return null;
            SeatSpot her = DateSeat(S.HeroineDateSeatName);
            SeatSpot player = DateSeat(S.PlayerDateSeatName);
            LocationSpawnPoint start = _root.FindSpawn(LocationRoot.DefaultSpawnId);
            LocationSpawnPoint bench = _root.FindSpawn(S.HeroineBenchSpawnId);
            foreach (SeatSpot seat in Seats())
            {
                if (seat == her || seat == player) continue;
                SeatedPerson<PassengerPresence>("【自動測試】坐著的人", seat);
            }
            foreach (PassengerSpot spot in _root.PassengerSpots) StandingPerson<PassengerPresence>("【自動測試】站著的人", spot.Position);
            CharacterPresence heroine = StandingPerson<CharacterPresence>("【自動測試】她", bench.Position);
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();

            System.Func<Vector3, bool> canStand = p => _root.Walkable.Contains(p) && PlayerSpace.IsFree(p);
            Assert.IsTrue(canStand(start.Position), "start 沒有被人擋住");
            HashSet<(int, int)> reachable = Flood(canStand, start.Position);
            Assert.IsTrue(AimableFrom(player, reachable, canStand), "她站在長椅後面、人坐滿時，從 start 走得到的地方都對不到 date_seat_player 的準心");
            Assert.IsTrue(player.CanSit(out string whyNot), "她站在 heroine_bench 時不能坐 date_seat_player：" + whyNot);
            Assert.IsTrue(player.CanLeave(out whyNot), "她站在 heroine_bench 時從 date_seat_player 站不起來：" + whyNot);
            Assert.IsTrue(Reaches(canStand, reachable, player.StandPosition), "站起來之後走得回 start");
            Assert.IsTrue(Reaches(canStand, reachable, new Vector3(start.Position.x, 0f, 0.6f)), "走得到出入口前");

            Object.DestroyImmediate(heroine.gameObject);
            SeatedPerson<CharacterPresence>("【自動測試】她", her);
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();
            reachable = Flood(canStand, start.Position);
            Assert.IsTrue(canStand(bench.Position), "她坐下之後，heroine_bench 那個位置空出來了");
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

        [UnityTest]
        public IEnumerator DateFillLight_IsSoftWarmWhite_CastsNoShadows_AndReachesTheSeatedFaces()
        {
            yield return null;
            Light[] lights = _root.GetComponentsInChildren<Light>(true);
            Light fill = lights.Single(l => l.name == AquariumLocation.DateFillName);
            Light tank = lights.Single(l => l.name == AquariumLocation.TankLightName);
            Assert.AreEqual(LightShadows.None, fill.shadows, "補光不投影子");
            Assert.Greater(fill.color.r, fill.color.b, "補光偏暖");
            Assert.Greater(fill.color.b, 0.6f, "補光是暖白");
            Assert.Less(fill.intensity, tank.intensity, "補光比水槽的藍光弱");
            Assert.Greater(tank.color.b, tank.color.r + 0.3f, "水槽的光是藍的");
            Assert.AreEqual(S.DateFillIntensity, fill.intensity, 1e-4f, "補光的強度照 AquariumSpec");
            Assert.AreEqual(S.TankLightIntensity, tank.intensity, 1e-4f, "藍光的強度照 AquariumSpec");
            foreach (SeatSpot seat in new[] { DateSeat(S.HeroineDateSeatName), DateSeat(S.PlayerDateSeatName) })
            {
                Vector3 face = seat.HipsPoint + Vector3.up * 0.65f;
                Vector3 toFace = face - fill.transform.position;
                Assert.Less(toFace.magnitude, fill.range * 0.8f, $"{seat.name} 的臉在補光的範圍內");
                Assert.Less(Vector3.Angle(fill.transform.forward, toFace), fill.spotAngle * 0.4f, $"{seat.name} 的臉在補光的光錐中間");
                Assert.IsFalse(Physics.Linecast(fill.transform.position, face, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), $"補光照到 {seat.name} 的臉之前被擋住");
                Vector3 toTank = face - tank.transform.position;
                Assert.Less(toTank.magnitude, tank.range, $"{seat.name} 的臉在水槽的光的範圍內");
            }
        }

        [UnityTest]
        public IEnumerator EverythingInTheHall_IsInsideIt_TheTankIsBehindTheAcrylic_AndTheJellyTanksAreSolid()
        {
            yield return null;
            // 第三版：整個水族館（四區）的範圍；牆最厚是大水槽的壓克力（0.4 m），嵌在牆裡的水槽往外 0.6 m
            Bounds interior = S.InteriorBounds;
            Bounds envelope = interior;
            envelope.Expand(new Vector3(2f * (S.HalfWall + S.WallTankDepth), 0.25f, 2f * (S.AcrylicThickness + S.WallTankDepth)) + Vector3.one * 0.02f);
            interior.Expand(0.02f);
            foreach (Collider c in _root.GetComponentsInChildren<Collider>())
                Assert.IsTrue(Inside(envelope, c.bounds), $"{c.name} 的碰撞體 {c.bounds} 超出水族館（含牆）");
            foreach (SeatSpot seat in Seats()) Assert.IsTrue(S.TankHall.Bounds.Contains(seat.transform.position), $"{seat.name} 在大水槽廳裡");
            foreach (LocationSpawnPoint spawn in _root.Spawns) Assert.IsTrue(interior.Contains(spawn.Position + Vector3.up * 0.01f), $"出生點 {spawn.Id} 在水族館裡");
            // 每一區都有自己的地板、天花板、牆（分區合併：VR 每個物件最多吃 4 盞燈，每一區只碰得到自己的燈）
            foreach (AquariumZone zone in System.Enum.GetValues(typeof(AquariumZone)))
            {
                Transform group = _root.transform.Find(AquariumLocation.InteriorGroupName + "/" + AquariumZoneParts.GroupName(zone));
                Assert.IsNotNull(group, $"{AquariumZoneParts.GroupName(zone)} 的群組");
                var renderers = group.GetComponentsInChildren<MeshRenderer>();
                Assert.IsTrue(renderers.Any(r => r.sharedMaterial.name == "AquariumCeiling" || r.sharedMaterial.name == "AquariumPassageCeiling"),
                    $"{AquariumZoneParts.GroupName(zone)} 有天花板");
                Assert.IsTrue(renderers.Any(r => r.sharedMaterial.name.Contains("Floor")), $"{AquariumZoneParts.GroupName(zone)} 有地板");
                foreach (S.Room room in S.RoomsOf(zone))
                {
                    Bounds b = renderers.Select(r => r.bounds).Aggregate((x, y) => { x.Encapsulate(y); return x; });
                    Assert.IsTrue(b.Contains(room.Bounds.center), $"{room.Name} 在 {AquariumZoneParts.GroupName(zone)} 的網格裡");
                }
            }
            // 壓克力的碰撞體蓋住整個窗；水槽裡的東西都在壓克力後面
            Bounds acrylic = Acrylic.bounds;
            Assert.AreEqual(S.WindowWidth, acrylic.size.x, 0.01f);
            Assert.AreEqual(S.WindowHeight, acrylic.size.y, 0.01f);
            Transform tank = _root.transform.Find(AquariumTank.GroupName);
            Assert.IsNotNull(tank);
            foreach (Renderer r in tank.GetComponentsInChildren<Renderer>())
                Assert.GreaterOrEqual(r.bounds.min.z, S.AcrylicFaceZ, $"{r.name} 在壓克力的前面");
            Assert.IsEmpty(tank.GetComponentsInChildren<Collider>(), "水槽裡面沒有碰撞體（壓克力擋住）");
            // 水母的水槽、小魚缸有碰撞體（準心、鏡頭過不去）
            Collider[] colliders = _root.GetComponentsInChildren<Collider>();
            foreach (S.JellyTank t in S.JellyTanks)
                Assert.IsTrue(colliders.Any(c => c.name == t.Name || c.name == t.Name + AquariumJellyTanks.GlassSuffix), $"{t.Name} 要有碰撞體");
            foreach (S.ReefTank t in S.ReefTanks)
                Assert.IsTrue(colliders.Any(c => c.name == t.Name + AquariumJellyTanks.GlassSuffix), $"{t.Name} 要有碰撞體");
        }

        // ---- 第二版：夢幻感的光（2026-12-09） ----

        /// <summary>新加的燈：臉上的燈從水槽那一側照兩張臉、不投影子；新加的面片少、便宜、不投影子（交辦：新增的 Renderer ≤ 12 個、三角形 ≤ 3,000）。</summary>
        [UnityTest]
        public IEnumerator DreamLights_AreAFewCheapShadowlessRenderers_AndTheFaceLightReachesBothFaces()
        {
            yield return null;
            Transform group = _root.transform.Find(AquariumDreamLights.GroupName);
            Assert.IsNotNull(group, "要有夢幻感的光的群組");
            Renderer[] renderers = group.GetComponentsInChildren<Renderer>(true);
            Assert.That(renderers.Length, Is.InRange(1, 12), "新加的 Renderer 最多 12 個");
            long triangles = 0;
            foreach (Renderer r in renderers)
            {
                Assert.AreEqual(ShadowCastingMode.Off, r.shadowCastingMode, $"{r.name} 不投影子");
                Assert.IsFalse(r.receiveShadows, $"{r.name} 不收影子");
                Assert.AreEqual(1, r.sharedMaterials.Length, $"{r.name} 一個材質（一次繪製）");
                Assert.AreEqual(AquariumMaterials.GlowShaderName, r.sharedMaterial.shader.name, $"{r.name} 用水的光的著色器（加亮、不用即時燈）");
                Mesh mesh = r.GetComponent<MeshFilter>().sharedMesh;
                for (int s = 0; s < mesh.subMeshCount; s++) triangles += mesh.GetIndexCount(s) / 3;
            }
            Assert.LessOrEqual(triangles, 3000, "新加的三角形最多 3,000 個");
            Debug.Log($"水族館：夢幻感的光 {renderers.Length} 個 Renderer、{triangles} 個三角形");

            Light[] lights = _root.GetComponentsInChildren<Light>(true);
            Light face = lights.Single(l => l.name == AquariumLocation.FaceLightName);
            Assert.AreEqual(LightShadows.None, face.shadows, "臉上的燈不投影子");
            Assert.AreEqual(AquariumLighting.FaceLightIntensity, face.intensity, 1e-4f, "臉上的燈的強度照 AquariumLighting 最上面的常數");
            Assert.AreEqual(AquariumLighting.FaceLightColor, face.color, "臉上的燈的顏色照 AquariumLighting 最上面的常數");
            foreach (SeatSpot seat in new[] { DateSeat(S.HeroineDateSeatName), DateSeat(S.PlayerDateSeatName) })
            {
                Vector3 faceCenter = FaceCenter(seat);
                Vector3 toFace = faceCenter - face.transform.position;
                Assert.Greater(face.transform.position.z, faceCenter.z + 1f, $"臉上的燈在 {seat.name} 的臉和水槽之間（從水槽那一側照）");
                Assert.Less(toFace.magnitude, face.range * 0.8f, $"{seat.name} 的臉在臉上的燈的範圍內");
                Assert.Less(Vector3.Angle(face.transform.forward, toFace), face.innerSpotAngle * 0.5f, $"{seat.name} 的臉在臉上的燈的內圈");
            }
            // 不投影子的燈照不遠：其他長凳的座位在範圍外
            foreach (S.Seat seat in S.Seats.Where(s => !s.IsDate))
                Assert.Greater(Vector3.Distance(face.transform.position, seat.Center + Vector3.up * 1.1f), face.range, "其他長凳在臉上的燈的範圍外");
        }

        /// <summary>水槽的光的 cookie 是會慢慢流動的水波光影：有亮紋也有底、不同時間圖樣不同、相鄰兩幀幾乎一樣。</summary>
        [UnityTest]
        public IEnumerator TankLightCookie_IsAMovingCausticPattern_ThatMovesSlowly()
        {
            yield return null;
            var motion = _root.GetComponentInChildren<AquariumLightMotion>();
            Assert.IsNotNull(motion, "要有會動的光（AquariumLightMotion）");
            Light tank = _root.GetComponentsInChildren<Light>(true).Single(l => l.name == AquariumLocation.TankLightName);
            Assert.AreSame(motion.Cookie, tank.cookie, "水槽的光的 cookie 是會動的水波光影");
            Assert.AreEqual(AquariumLighting.CausticCookieSize, motion.Cookie.width);
            var swimmer = _root.GetComponentInChildren<AquariumSwimmer>();

            byte[] a = ReadCookie(motion, swimmer, 30f);
            byte[] next = ReadCookie(motion, swimmer, 30f + 1f / 90f);
            byte[] later = ReadCookie(motion, swimmer, 36f);
            int floor = Mathf.RoundToInt(AquariumLighting.CausticCookieFloor * 255f);
            Assert.GreaterOrEqual(a.Min(), floor - 2, "亮紋以外留一個底（燈不會整片變暗）");
            Assert.GreaterOrEqual(a.Max(), 240, "有很亮的水紋");
            double mean = a.Average(v => (double)v);
            Assert.That(mean, Is.InRange(floor + 5.0, 220.0), $"cookie 的平均 {mean:F1}");
            double changedLater = a.Zip(later, (x, y) => System.Math.Abs(x - y)).Average();
            double changedNext = a.Zip(next, (x, y) => System.Math.Abs(x - y)).Average();
            Assert.Greater(changedLater, 2.0, $"6 秒之後水紋的圖樣變了（平均差 {changedLater:F2}）");
            Assert.Less(changedNext, 1.0, $"相鄰兩幀（1/90 秒）水紋幾乎一樣，不閃（平均差 {changedNext:F2}）");
            Debug.Log($"水族館：cookie 平均 {mean:F1}；相鄰兩幀的平均差 {changedNext:F3}、6 秒後 {changedLater:F2}");
        }

        static byte[] ReadCookie(AquariumLightMotion motion, AquariumSwimmer swimmer, float time)
        {
            swimmer.Advance(time);
            motion.DrawCookieNow();
            RenderTexture rt = motion.Cookie;
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false, true);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = previous;
            byte[] red = tex.GetPixels32().Select(p => p.r).ToArray();
            Object.DestroyImmediate(tex);
            return red;
        }

        /// <summary>
        /// 交辦第 3 節的數字（膚色的測試球：半徑 0.1 m、中心在座面上方 0.70 m、sRGB (224, 172, 150)、標準 Lit）：
        /// 從玩家的座位（眼睛 1.2 m）轉頭看旁邊那顆球，亮的那一半平均亮度 110–170、紅 ≥ 藍 × 0.75；
        /// 從玩家的座位往前看水槽，整張平均亮度 55–110；從入口往裡看，最暗的四分之一平均 ≥ 8。
        /// 亮度是 sRGB 的 Rec.709 加權（0.2126 R + 0.7152 G + 0.0722 B，0–255），960 × 540、後製打開（和遊戲的鏡頭一樣）。
        /// </summary>
        [UnityTest]
        public IEnumerator Brightness_TheFacesTheTankViewAndTheEntranceView_MeetTheTargets()
        {
            yield return null;
            foreach (SeatSpot seat in new[] { DateSeat(S.HeroineDateSeatName), DateSeat(S.PlayerDateSeatName) }) SkinSphere(seat);
            Camera camera = MeasureCamera();
            var swimmer = _root.GetComponentInChildren<AquariumSwimmer>();
            swimmer.Advance(30f);
            yield return WarmUp(camera);
            swimmer.Advance(30f);

            Vector3 seatEye = new Vector3(DateSeat(S.PlayerDateSeatName).SitPosition.x, 1.2f, DateSeat(S.PlayerDateSeatName).SitPosition.z);
            Vector3 sphere = FaceCenter(DateSeat(S.HeroineDateSeatName));
            (float lit, float redOverBlue) = MeasureSphere(camera, seatEye, sphere);
            float forward = Mean(Render(camera, seatEye, seatEye + Vector3.forward * 5f));
            Vector3 entrance = new Vector3(S.StartSpot.x, 1.5f, S.StartSpot.z);
            float[] luma = Render(camera, entrance, entrance + Vector3.forward * 5f).Select(Luma).OrderBy(v => v).ToArray();
            float darkest = (float)luma.Take(luma.Length / 4).Average();
            Debug.Log($"水族館的亮度：測試球亮的一半 {lit:F1}（紅 ÷ 藍 {redOverBlue:F2}）、座位往前看 {forward:F1}、入口往裡看最暗的四分之一 {darkest:F1}");
            Assert.That(lit, Is.InRange(110f, 170f), $"約會座位上的臉（測試球）亮的一半平均亮度 {lit:F1}");
            Assert.GreaterOrEqual(redOverBlue, 0.75f, $"臉不能藍成一片：紅 ÷ 藍 = {redOverBlue:F2}");
            Assert.That(forward, Is.InRange(55f, 110f), $"從玩家的座位往前看水槽，整張平均亮度 {forward:F1}");
            Assert.GreaterOrEqual(darkest, 8f, $"從入口往裡看，最暗的四分之一平均亮度 {darkest:F1}（不能有一大片純黑）");
        }

        /// <summary>
        /// 會動的光都很慢（之後要在 VR 頭盔裡看，忽明忽暗會不舒服）：
        /// 水母那一側的燈每幀（1/90 秒）變不到 0.5%；畫出來的臉（測試球）和整張畫面，相鄰兩幀的平均亮度差 &lt; 1（0–255），一秒內 &lt; 6。
        /// </summary>
        [UnityTest]
        public IEnumerator MovingLights_ChangeSlowly_TheFaceAndTheViewDoNotFlicker()
        {
            yield return null;
            const float frame = 1f / 90f;
            var motion = _root.GetComponentInChildren<AquariumLightMotion>();
            Assert.Greater(motion.BreathingLightCount, 0);
            for (float t = 0f; t < AquariumLighting.JellyBreathPeriod; t += 0.05f)
            {
                float change = Mathf.Abs(AquariumLightMotion.BreathAt(t + frame, 0f) - AquariumLightMotion.BreathAt(t, 0f));
                Assert.Less(change, 0.005f, $"t = {t:F2}：水母那一側的燈一幀變了 {change:P2}");
            }
            Assert.GreaterOrEqual(AquariumLighting.JellyBreathPeriod, 8f, "起伏的週期至少 8 秒");

            foreach (SeatSpot seat in new[] { DateSeat(S.HeroineDateSeatName), DateSeat(S.PlayerDateSeatName) }) SkinSphere(seat);
            Camera camera = MeasureCamera();
            var swimmer = _root.GetComponentInChildren<AquariumSwimmer>();
            swimmer.Advance(10f);
            yield return WarmUp(camera);
            Vector3 seatEye = new Vector3(DateSeat(S.PlayerDateSeatName).SitPosition.x, 1.2f, DateSeat(S.PlayerDateSeatName).SitPosition.z);
            Vector3 sphere = FaceCenter(DateSeat(S.HeroineDateSeatName));
            float worstFrame = 0f, worstSecond = 0f;
            foreach (float t in new[] { 10f, 31.7f, 77.3f })
            {
                swimmer.Advance(t);
                float face0 = MeasureSphere(camera, seatEye, sphere).lit;
                float view0 = Mean(Render(camera, seatEye, seatEye + Vector3.forward * 5f));
                swimmer.Advance(t + frame);
                float face1 = MeasureSphere(camera, seatEye, sphere).lit;
                float view1 = Mean(Render(camera, seatEye, seatEye + Vector3.forward * 5f));
                swimmer.Advance(t + 1f);
                float face2 = MeasureSphere(camera, seatEye, sphere).lit;
                worstFrame = Mathf.Max(worstFrame, Mathf.Abs(face1 - face0), Mathf.Abs(view1 - view0));
                worstSecond = Mathf.Max(worstSecond, Mathf.Abs(face2 - face0));
            }
            Debug.Log($"水族館：相鄰兩幀的平均亮度差最多 {worstFrame:F2}、一秒內臉的亮度差最多 {worstSecond:F2}");
            Assert.Less(worstFrame, 1f, $"相鄰兩幀的平均亮度差 {worstFrame:F2}");
            Assert.Less(worstSecond, 6f, $"一秒內臉的亮度差 {worstSecond:F2}");
        }

        /// <summary>
        /// 進出水族館兩次（建、刪，像換地點那樣），所有貼圖（含 RenderTexture，例如水槽的光的 cookie）、網格、材質都沒有增加；
        /// cookie 跟著地點刪掉；刪掉之後再算圖不會出錯（算圖前的回呼已經拿掉）。
        /// </summary>
        [UnityTest]
        public IEnumerator EnteringAndLeavingTwice_LeavesNoTexturesRenderTexturesMeshesOrMaterials()
        {
            yield return null;
            // 先在水族館裡算一張：URP 第一次用到 cookie 時才建的東西（cookie 圖集等）先建好，才不會算成水族館留下的
            Camera camera = MeasureCamera();
            Render(camera, new Vector3(0f, 1.5f, 1f), new Vector3(0f, 1.5f, 6f), 64, 36);
            RenderTexture cookie = _root.GetComponentInChildren<AquariumLightMotion>().Cookie;
            Assert.IsNotNull(cookie);
            Object.Destroy(_root.gameObject);
            yield return null;
            yield return null;
            Assert.IsTrue(cookie == null, "水槽的光的 cookie（RenderTexture）跟著地點刪掉");

            // URP 的 RenderGraph 會把用過的暫存貼圖留 10 幀才還：先多畫幾幀，數到的才是穩定的
            yield return Settle(camera);
            int before = CountAllAssets(), renderTextures = Resources.FindObjectsOfTypeAll<RenderTexture>().Length;
            for (int i = 0; i < 2; i++)
            {
                LocationRoot root = LocationTestUtil.BuildStandalone<AquariumLocation>(definition: _definition);
                yield return null;
                Assert.IsTrue(root.IsBuilt);
                Render(camera, new Vector3(0f, 1.5f, 1f), new Vector3(0f, 1.5f, 6f), 64, 36);
                Assert.Greater(CountAllAssets(), before, "建好的水族館有自己的貼圖、網格、材質");
                Object.Destroy(root.gameObject);
                yield return null;
                yield return null;
            }
            yield return Settle(camera);
            int after = CountAllAssets();
            int renderTexturesAfter = Resources.FindObjectsOfTypeAll<RenderTexture>().Length;
            Assert.LessOrEqual(after, before, $"進出兩次之後，貼圖（含 RenderTexture）＋網格＋材質從 {before} 個變成 {after} 個");
            Assert.LessOrEqual(renderTexturesAfter, renderTextures, $"RenderTexture 從 {renderTextures} 個變成 {renderTexturesAfter} 個");
        }

        /// <summary>沒有水族館時連續畫 15 幀（URP 的 RenderGraph 把 10 幀沒用到的暫存貼圖還掉）。</summary>
        static IEnumerator Settle(Camera camera)
        {
            for (int i = 0; i < 15; i++)
            {
                Render(camera, new Vector3(0f, 1.5f, 1f), new Vector3(0f, 1.5f, 6f), 64, 36);
                yield return null;
            }
        }

        static int CountAllAssets()
        {
            return Resources.FindObjectsOfTypeAll<Texture>().Length + Resources.FindObjectsOfTypeAll<Mesh>().Length
                + Resources.FindObjectsOfTypeAll<Material>().Length;
        }

        /// <summary>
        /// 光線追蹤的兩個功能（Surface Cache GI、螢幕空間反射）這一版要改 Player 設定才編得進來，所以沒有用：
        /// 桌面（PC_Renderer）和 VR／低畫質（Mobile_Renderer）的渲染設定裡都沒有它們；水族館建好、刪掉都不會加、也不會開關任何 Renderer Feature
        /// （別的地點的畫面和效能和以前一樣）。
        /// </summary>
        [UnityTest]
        public IEnumerator TheAquarium_LeavesTheSharedRendererFeaturesAlone_AndAddsNoRayTracingFeatures()
        {
            yield return null;
            foreach (string path in new[] { "Assets/Settings/PC_Renderer.asset", "Assets/Settings/Mobile_Renderer.asset" })
            {
                var data = LocationTestUtil.LoadAsset<ScriptableObject>(path);
                Assert.IsNotNull(data, path);
                foreach (string feature in Features(data))
                {
#if URP_SCREEN_SPACE_REFLECTION && SURFACE_CACHE
                    // 【render-lab 分支】分支的全域設定在 PC_Renderer 上加了這兩個 Feature：預設一定要關著（由 RenderLabKeys 按鍵才打開）；
                    // Mobile_Renderer（VR／低畫質）照樣不能有。主線沒有這兩個符號，下面原本的檢查不變。
                    if ((feature.Contains("ScreenSpaceReflection") || feature.Contains("SurfaceCache")) && path.EndsWith("PC_Renderer.asset"))
                    {
                        StringAssert.EndsWith("= False", feature, $"{path} 的光線追蹤 Feature 預設要關：{feature}");
                        continue;
                    }
#endif
                    Assert.IsFalse(feature.Contains("ScreenSpaceReflection"), $"{path} 不應該有螢幕空間反射：{feature}");
                    Assert.IsFalse(feature.Contains("SurfaceCache"), $"{path} 不應該有 Surface Cache GI：{feature}");
                }
            }
            LocationTestUtil.DestroyAllLocations();
            yield return null;
            List<string> without = ActiveRendererFeatures();
            LocationRoot root = LocationTestUtil.BuildStandalone<AquariumLocation>(definition: _definition);
            yield return null;
            CollectionAssert.AreEqual(without, ActiveRendererFeatures(), "水族館建好之後，共用的 Renderer Feature 和開關都和沒有水族館時一樣");
            Object.Destroy(root.gameObject);
            yield return null;
            yield return null;
            CollectionAssert.AreEqual(without, ActiveRendererFeatures(), "離開水族館之後，共用的 Renderer Feature 和開關都和以前一樣");
        }

        /// <summary>目前的渲染管線（畫質設定的 RenderPipelineAsset）每個 Renderer 的每個 Feature：「Renderer/Feature（型別）= 開關」。</summary>
        static List<string> ActiveRendererFeatures()
        {
            var list = new List<string>();
            RenderPipelineAsset asset = GraphicsSettings.currentRenderPipeline;
            if (asset == null) return list;
            FieldInfo field = asset.GetType().GetField("m_RendererDataList", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, "URP 的 RenderPipelineAsset 找不到 m_RendererDataList（URP 改版了？）");
            foreach (object data in (System.Array)field.GetValue(asset))
                if (data is ScriptableObject so) list.AddRange(Features(so).Select(f => so.name + "/" + f));
            return list;
        }

        /// <summary>一個 ScriptableRendererData 的 Feature：「名稱（型別）= 開關」（測試的組件沒有引用 URP，用反射讀）。</summary>
        static IEnumerable<string> Features(ScriptableObject rendererData)
        {
            var features = rendererData.GetType().GetProperty("rendererFeatures")?.GetValue(rendererData) as System.Collections.IList;
            Assert.IsNotNull(features, $"{rendererData.name} 讀不到 rendererFeatures");
            foreach (object f in features)
            {
                if (!(f is ScriptableObject feature)) continue;
                object active = f.GetType().GetProperty("isActive")?.GetValue(f);
                yield return $"{feature.name}（{f.GetType().Name}）= {active}";
            }
        }

        // ---- 量亮度的小工具 ----

        Vector3 FaceCenter(SeatSpot seat) => new Vector3(seat.SitPosition.x, S.SeatHeight + 0.70f, seat.SitPosition.z);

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

        /// <summary>測試自己建的材質、量亮度的鏡頭（TearDown 刪掉）。</summary>
        readonly List<Material> _testMaterials = new List<Material>();
        Camera _measureCamera;

        /// <summary>和遊戲的鏡頭一樣：視野 60°、近 0.05 m、後製打開（URP 的 UniversalAdditionalCameraData，用反射設定）。</summary>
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

        /// <summary>先畫幾次，等 Editor 把著色器編好（沒編好時是青色的替代品）；一直沒編好就這次不量。</summary>
        static IEnumerator WarmUp(Camera camera)
        {
            for (int i = 0; i < 300; i++)
            {
                Render(camera, new Vector3(0f, 1.5f, 1f), new Vector3(0f, 1.5f, 6f), 64, 36);
                Render(camera, new Vector3(0.3f, 1.2f, S.DateBenchZ), new Vector3(0.3f, 1.2f, S.Depth), 64, 36);
                Render(camera, new Vector3(-7.0f, 1.6f, 9.5f), new Vector3(-7.0f, 1.6f, 4.0f), 64, 36);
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

        /// <summary>從 eye 看 sphere（半徑 0.1 m）：球上的像素（每個像素打一條線算有沒有打到球）裡比較亮的那一半，平均亮度和 紅 ÷ 藍。</summary>
        static (float lit, float redOverBlue) MeasureSphere(Camera camera, Vector3 eye, Vector3 sphere)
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
            Assert.Greater(hits.Count, 1000, "畫面裡看得到測試球");
            List<Color32> lit = hits.OrderByDescending(Luma).Take(hits.Count / 2).ToList();
            float red = (float)lit.Average(p => (double)p.r), blue = (float)lit.Average(p => (double)p.b);
            return ((float)lit.Average(p => (double)Luma(p)), red / Mathf.Max(blue, 1e-3f));
        }

        // ---- 小工具 ----

        static bool Inside(Bounds outer, Bounds inner) => outer.Contains(inner.min) && outer.Contains(inner.max);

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
