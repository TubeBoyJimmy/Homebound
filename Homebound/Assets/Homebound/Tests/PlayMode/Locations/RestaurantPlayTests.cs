using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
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
using S = Homebound.Runtime.Locations.RestaurantSpec;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 餐廳（地點 restaurant）實際建出來之後：通過地點的共通檢查、可走範圍沒有穿過實心的東西、靜態的網格沒有伸進可走範圍；定義檔和 prefab 照合約；
    /// start、heroine_table 走得到；約會那兩個座位（date_seat_heroine、date_seat_player）面對面、中間是桌子、靠窗、離 heroine_table 都在 1.0 公尺內；
    /// 每個座位都對得到準心、站得起來、座面 0.46、膝蓋在前緣前面、桌下留得出大腿和腳的空間；「離開」的位置從 start 和約會桌都看得到；
    /// 她站在桌邊、其他座位坐滿時玩家照樣坐得下、站得起來；放餐點的位置和上菜的服務（RestaurantService）；沒有文字、酒、兒童、鏡頭；
    /// 效能的上限；來回建、刪不會留下材質、貼圖、網格。
    /// 專案副本沒有女主角的模型（膠囊不會坐）：她坐在約會座位上時腿和桌子的關係，照樣寫，沒有模型時標成未執行（Assert.Ignore），在有模型的主專案跑。
    /// </summary>
    public class RestaurantPlayTests
    {
        const string Folder = "Assets/Homebound/Content/Locations/Restaurant/";

        LocationRoot _root;
        LocationDefinition _definition;
        /// <summary>測試自己建的假人（坐著、站著的客人和她）：TearDown 只刪這些，不碰場景裡別人建的角色。</summary>
        readonly List<GameObject> _people = new List<GameObject>();

        [UnitySetUp]
        public IEnumerator BuildRestaurant()
        {
            _definition = LocationTestUtil.LoadAsset<LocationDefinition>(Folder + "Restaurant.asset");
            Assert.IsNotNull(_definition, "找不到餐廳的定義檔 " + Folder + "Restaurant.asset");
            LocationTestUtil.ClearScene(); // 前一個測試留下的 Boot 場景（玩家、女主角）不能干擾檢查
            _root = LocationTestUtil.BuildStandalone<RestaurantLocation>(definition: _definition);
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
            PassengerCrowd.DensityOverride = null;
        }

        static string Lines(IEnumerable<string> items) => string.Join("\n", items);

        SeatSpot[] Seats() => _root.GetComponentsInChildren<SeatSpot>();

        SeatSpot DateSeat(string name)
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

        bool IsMine(Collider c) => c != null && c.transform.IsChildOf(_root.transform);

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
            // 格子取細一點再查一次（沙發座前桌子之間的空隙只有 0.35 公尺寬，0.25 的格子可能剛好跳過）
            List<string> fine = LocationAudit.FindWalkableInsideSolids(_root, 0.05f, 40);
            Assert.IsEmpty(fine, Lines(fine));
        }

        /// <summary>
        /// 直接看建出來的幾何（不靠規格）：每個網格的每個三角形取頂點、邊的中點、重心，高度在 0.2–1.9 公尺（膝蓋到頭）的點，
        /// 都不能落在可走範圍裡——不管有沒有碰撞體，玩家都不會穿過任何東西（同 ParkPlayTests）。
        /// </summary>
        [UnityTest]
        public IEnumerator StaticGeometry_NeverPokesIntoTheWalkableArea_BetweenKneeAndHeadHeight()
        {
            yield return null;
            IWalkableArea walkable = _root.Walkable;
            Transform interior = _root.transform.Find(RestaurantLocation.InteriorGroupName);
            Assert.IsNotNull(interior);
            var problems = new List<string>();
            int checkedPoints = 0;
            var samples = new Vector3[7];
            foreach (MeshFilter filter in interior.GetComponentsInChildren<MeshFilter>())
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
            Assert.Greater(checkedPoints, 20000, "檢查的點太少");
        }

        // ---- 2. 定義檔、prefab ----

        [UnityTest]
        public IEnumerator Definition_IsThePublicRestaurantWithPassengers_AndThePrefabOnlyHasTheRoot()
        {
            yield return null;
            Assert.AreEqual("restaurant", _definition.id);
            Assert.AreEqual("餐廳", _definition.displayName);
            Assert.AreEqual(LocationPrivacy.Public, _definition.privacy);
            Assert.IsTrue(_definition.hasPassengers, "餐廳有背景客人");
            CollectionAssert.IsEmpty(_definition.Validate());

            GameObject prefab = _definition.prefab;
            Assert.IsNotNull(prefab, "定義檔要指定 prefab");
            var prefabRoot = prefab.GetComponent<LocationRoot>();
            Assert.IsNotNull(prefabRoot, "prefab 的根物件要有 LocationRoot");
            Assert.AreSame(_definition, prefabRoot.Definition, "prefab 記得自己的定義檔");
            Assert.IsNotNull(prefab.GetComponent<RestaurantLocation>(), "prefab 的根物件要有餐廳的建造器");
            Assert.AreEqual(1, prefab.GetComponents<LocationBuilder>().Length, "只有一個建造器");
            Assert.AreEqual(0, prefab.transform.childCount, "prefab 只有根物件，幾何在進入 Play Mode 時才建");

            // 從 prefab 建出來（和遊戲裡換地點一樣）也是同一家店
            LocationTestUtil.DestroyAllLocations();
            yield return null;
            LocationRoot fromPrefab = GameRoot.CreateLocation(_definition);
            yield return null;
            Assert.IsTrue(fromPrefab.IsBuilt);
            Assert.AreEqual("restaurant", fromPrefab.Id);
            Assert.AreEqual(S.Seats.Length, fromPrefab.GetComponentsInChildren<SeatSpot>().Length);
            Assert.IsNotNull(fromPrefab.GetComponent<RestaurantService>(), "根物件上有上菜的服務");
            Assert.IsNotNull(fromPrefab.FindSpawn(S.HeroineTableSpawnId));
        }

        // ---- 3. 出生點 ----

        [UnityTest]
        public IEnumerator StartAndHeroineTable_Exist_AreWalkable_AndStartCanWalkToTheHeroineTable()
        {
            yield return null;
            LocationSpawnPoint start = _root.FindSpawn(LocationRoot.DefaultSpawnId);
            LocationSpawnPoint heroine = _root.FindSpawn(S.HeroineTableSpawnId);
            Assert.IsNotNull(start, "要有 start 出生點");
            Assert.IsNotNull(heroine, "要有 heroine_table 出生點");
            Assert.AreEqual(2, _root.Spawns.Count, "只有 start 和 heroine_table 兩個出生點");
            Assert.AreSame(heroine, LocationSwitcher.HeroineSpotFor(_root), "換地點時她站在 heroine_table");
            Assert.IsTrue(_root.Walkable.Contains(start.Position), "start 在可走範圍內");
            Assert.IsTrue(_root.Walkable.Contains(heroine.Position), "heroine_table 在可走範圍內");

            Assert.Greater(Vector3.Dot(start.Facing * Vector3.forward, Vector3.forward), 0.999f, "start 面向店內（+Z，背對門）");
            Assert.AreEqual(1.0f, start.Position.z, 1e-3f, "start 在店門內側 1.0 m");
            Assert.That(start.Position.x, Is.InRange(S.DoorLeftX, S.DoorRightX), "start 正對著門");
            Collider door = _root.GetComponentsInChildren<Collider>().Single(c => c.name == RestaurantShell.DoorName);
            Vector3 behind = start.Position - start.Facing * Vector3.forward * S.ExitBehindStart;
            Assert.Less(Mathf.Abs(door.bounds.center.x - behind.x), 0.01f, "門在 start 的正後方");
            Assert.That(behind.z, Is.InRange(door.bounds.min.z - 0.01f, door.bounds.max.z + 0.01f), "start 正後方 1.0 m 就是門面");

            // heroine_table 面向約會桌
            Collider table = _root.GetComponentsInChildren<Collider>().Single(c => c.name == S.DateTable.Name);
            Vector3 toTable = table.bounds.center - heroine.Position;
            toTable.y = 0f;
            Assert.Greater(Vector3.Dot(heroine.Facing * Vector3.forward, toTable.normalized), 0.95f, "heroine_table 面向約會那張桌子");

            Vector3 end = Walk(_root.Walkable, S.PathToHeroineTable);
            Assert.Less(Vector3.Distance(end, heroine.Position), 0.02f);
            HashSet<(int, int)> reachable = Flood(p => _root.Walkable.Contains(p), start.Position);
            Assert.IsTrue(Reaches(p => _root.Walkable.Contains(p), reachable, heroine.Position), "從 start 走得到 heroine_table");
            Debug.Log($"餐廳：start 到 heroine_table 的直線距離 {Vector3.Distance(start.Position, heroine.Position):F2} m");
        }

        // ---- 4. 約會的座位 ----

        /// <summary>
        /// 兩個約會座位：朝向相反（內積 ≤ −0.9）、中心相距 1.0–1.3 m、中間是一張桌子（桌面在兩個座位中間、高 0.70–0.75 m）、
        /// 離 heroine_table 都在 1.0 m 內；桌子靠窗；她坐靠牆的長椅、玩家坐走道側的椅子；兩個人坐著都看得到窗外和店裡。
        /// </summary>
        [UnityTest]
        public IEnumerator DateSeats_FaceEachOtherAcrossTheTable_ByTheWindow_WithinOneMeterOfTheHeroineTable()
        {
            yield return null;
            SeatSpot her = DateSeat(S.HeroineDateSeatName);
            SeatSpot player = DateSeat(S.PlayerDateSeatName);
            Assert.AreEqual("date_seat_heroine", her.name);
            Assert.AreEqual("date_seat_player", player.name);

            float dot = Vector3.Dot(her.FacingDirection, player.FacingDirection);
            Assert.LessOrEqual(dot, -0.9f, $"兩個座位朝向相反（內積 {dot:F3}）");
            Vector3 between = player.SitPosition - her.SitPosition;
            Assert.Greater(Vector3.Dot(her.FacingDirection, between.normalized), 0.99f, "面對面：她的正前方就是玩家的座位");
            Assert.That(between.magnitude, Is.InRange(1.0f, 1.3f), $"座位中心相距 {between.magnitude:F3} m");

            // 中間有桌子：兩個座位的正中間，從上往下打一條線，先打到約會桌的桌面（高 0.70–0.75）
            Vector3 middle = (her.SitPosition + player.SitPosition) / 2f;
            Assert.IsTrue(Physics.Raycast(middle + Vector3.up * 1.3f, Vector3.down, out RaycastHit top, 1.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                "兩個座位中間沒有桌子");
            Assert.AreEqual(S.DateTable.Name, top.collider.name, "兩個座位中間是約會桌");
            Assert.That(top.point.y, Is.InRange(0.70f, 0.75f), $"桌面高 {top.point.y:F3}");
            Bounds table = top.collider.bounds;
            Assert.IsTrue(table.min.x < middle.x && middle.x < table.max.x && table.min.z < middle.z && middle.z < table.max.z, "桌子在兩個座位的正中間");
            // 在桌板的高度從她的座位往玩家的座位打一條線，打到的是約會桌
            Vector3 from = her.SitPosition + Vector3.up * (S.TableHeight - 0.015f);
            Assert.IsTrue(Physics.Raycast(from, between.normalized, out RaycastHit side, between.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
            Assert.AreEqual(S.DateTable.Name, side.collider.name);

            LocationSpawnPoint heroineTable = _root.FindSpawn(S.HeroineTableSpawnId);
            float toHer = Vector3.Distance(her.SitPosition, heroineTable.Position);
            float toPlayer = Vector3.Distance(player.SitPosition, heroineTable.Position);
            Debug.Log($"餐廳：heroine_table 到 date_seat_heroine {toHer:F3} m、到 date_seat_player {toPlayer:F3} m；座位中心相距 {between.magnitude:F3} m");
            Assert.LessOrEqual(toHer, 1.0f, $"date_seat_heroine 離 heroine_table {toHer:F3} m");
            Assert.LessOrEqual(toPlayer, 1.0f, $"date_seat_player 離 heroine_table {toPlayer:F3} m");

            // 靠窗：桌子貼著西牆，旁邊就是窗
            Collider[] windows = _root.GetComponentsInChildren<Collider>().Where(c => c.name == RestaurantShell.WindowName).ToArray();
            Assert.IsTrue(windows.Any(w => w.bounds.min.z < table.min.z && table.max.z < w.bounds.max.z && Mathf.Abs(w.bounds.max.x - table.min.x) < 0.1f),
                "約會桌旁邊要有窗");

            // 她坐靠牆的長椅（背後是長椅的靠背、再後面是牆），玩家坐走道側的椅子、往走道站起來
            Assert.IsTrue(Physics.Raycast(her.SeatCenter + Vector3.up * 0.30f, -her.FacingDirection, out RaycastHit back, 1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
            Assert.AreEqual(RestaurantFurniture.BenchBackName(S.DateBench), back.collider.name, "她背後是長椅的靠背");
            // 從靠背裡面（離牆 2 公分）再往後打：下一個打到的是牆
            Assert.IsTrue(Physics.Raycast(back.point - her.FacingDirection * 0.10f, -her.FacingDirection, out RaycastHit wall, 0.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
            Assert.AreEqual(RestaurantShell.WallName, wall.collider.name, "長椅靠著牆");
            Vector3 stand = player.StandPosition - player.SitPosition;
            Assert.Greater(Vector3.Dot(stand, player.RightDirection), 0.5f, "date_seat_player 往右手邊（走道）站起來");
            Assert.LessOrEqual(Vector3.Dot(stand, player.FacingDirection), 0f, "不會往前站進桌子");
            Assert.IsTrue(_root.Walkable.Contains(player.StandPosition));

            // 兩個人坐著（眼睛高 1.15）都看得到窗外（視線先打到窗）和店裡（看得到店門口、出菜口，中間沒有東西擋住）
            (float wFrom, float wTo) = S.SideWindowBays[S.SideWindowBays.Length - 1];
            var windowPoint = new Vector3(-S.HalfWidth - 0.05f, 1.55f, (wFrom + wTo) / 2f);
            Vector3 startEye = S.StartSpot + Vector3.up * LocationAudit.EyeHeight;
            var pass = new Vector3((S.PassFromX + S.PassToX) / 2f, 1.5f, S.DiningDepth - 0.3f);
            foreach (SeatSpot seat in new[] { her, player })
            {
                Vector3 eye = seat.HipsPoint;
                eye.y = FirstPersonController.SeatedEyeHeight;
                Assert.IsTrue(Physics.Linecast(eye, windowPoint, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), $"{seat.name}：看不到窗");
                Assert.AreEqual(RestaurantShell.WindowName, hit.collider.name, $"{seat.name} 坐著看窗外，被 {hit.collider.name} 擋住");
                foreach (Vector3 target in new[] { startEye, pass })
                {
                    bool blocked = Physics.Linecast(eye, target, out RaycastHit h, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    Assert.IsFalse(blocked, $"{seat.name} 坐著看店裡的 {target}，被 {(blocked ? h.collider.name : "")} 擋住");
                }
            }
        }

        /// <summary>背景客人不會坐約會那兩個位子（在 heroine_table 的 1.2 公尺內），其他 16 個都可以坐；站著的客人 1–2 個在門口等位。</summary>
        [UnityTest]
        public IEnumerator OnlyTheDateSeats_AreKeptFreeOfBackgroundCustomers_AndOneOrTwoWaitAtTheDoor()
        {
            yield return null;
            Vector3 heroineTable = _root.FindSpawn(S.HeroineTableSpawnId).Position;
            SeatSpot[] reserved = Seats().Where(s => Vector3.Distance(s.SitPosition, heroineTable) < PassengerCrowd.HeroineClearance).ToArray();
            CollectionAssert.AreEquivalent(new[] { S.HeroineDateSeatName, S.PlayerDateSeatName }, reserved.Select(s => s.name));
            Assert.That(_root.PassengerSpots.Count, Is.InRange(1, 2), "站著的客人 1–2 個");
            Vector3 start = _root.FindSpawn(LocationRoot.DefaultSpawnId).Position;
            foreach (PassengerSpot spot in _root.PassengerSpots)
            {
                Assert.AreEqual(PassengerPose.Stand, spot.Pose);
                Assert.GreaterOrEqual(Vector3.Distance(spot.Position, heroineTable), PassengerCrowd.HeroineClearance);
                Assert.GreaterOrEqual(Vector3.Distance(spot.Position, start), PassengerCrowd.PlayerStartClearance);
                Assert.IsTrue(_root.Walkable.Contains(spot.Position), "站在走得到的地方");
                Assert.Less(spot.Position.z, 1.5f, "在門口");
            }
        }

        // ---- 5. 每個座位 ----

        /// <summary>
        /// 每個座位：對得到準心、站起來的位置在可走範圍內而且走得回 start、坐得下；座面高 = 電車長椅；座墊深 0.40–0.46；
        /// 膝蓋在座墊前緣前面至少 3 公分；座墊前緣的下面沒有更突出的東西；
        /// 桌子前的座位：座位前方（前緣往前 0.50、左右各 0.20）座面上方 0.20 以內沒有任何碰撞體（桌板、桌框都比較高），地上也沒有桌腳。
        /// </summary>
        [UnityTest]
        public IEnumerator EverySeat_CanBeAimedAt_StandsUp_AndHasTheContractHeightDepthAndClearance()
        {
            yield return null;
            SeatSpot[] seats = Seats();
            Assert.AreEqual(S.Seats.Length, seats.Length);
            Assert.That(seats.Length, Is.InRange(14, 20), "14–20 個座位");
            HashSet<(int, int)> reachable = Flood(p => _root.Walkable.Contains(p), _root.FindSpawn(LocationRoot.DefaultSpawnId).Position);
            var hits = new Collider[16];
            foreach (SeatSpot seat in seats)
            {
                string label = $"{seat.name} {seat.SitPosition:F2}";
                Collider own = seat.GetComponent<Collider>();
                Assert.IsNotNull(own, label + " 要有碰撞體");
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

                // 座墊前緣的下面沒有比前緣更突出的東西：從前緣前面 2 公分往下打線，到地板上方 1.5 公分為止都打不到東西
                Vector3 front = seat.SeatCenter + seat.FacingDirection * (depth / 2f + 0.02f);
                foreach (float sideways in new[] { -0.2f, 0f, 0.2f })
                {
                    Vector3 o = front + seat.RightDirection * sideways;
                    o.y = seat.SurfaceHeight - 0.005f;
                    bool hit = Physics.Raycast(o, Vector3.down, out RaycastHit below, seat.SurfaceHeight - 0.02f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    Assert.IsFalse(hit, $"{label}：座墊前緣的下面有東西 {(hit ? below.collider.name : "")}");
                }

                // 桌下的淨空：大腿（座面上方 0.20 以內）和腳（地上）放的地方沒有任何碰撞體
                Quaternion facing = Quaternion.LookRotation(seat.FacingDirection, Vector3.up);
                Vector3 frontEdge = seat.SeatCenter + seat.FacingDirection * (depth / 2f);
                frontEdge.y = 0f;
                Vector3 zoneCenter = frontEdge + seat.FacingDirection * (0.005f + S.FeetZoneLength / 2f);
                var thigh = new Vector3(S.FeetZoneHalfWidth, (S.ThighClearance - 0.01f) / 2f, S.FeetZoneLength / 2f - 0.005f);
                int count = Physics.OverlapBoxNonAlloc(zoneCenter + Vector3.up * (seat.SurfaceHeight + 0.01f + thigh.y), thigh, hits, facing,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                    Assert.IsFalse(IsMine(hits[i]) && hits[i] != own, $"{label}：大腿上方 0.20 以內有 {hits[i].name}（桌板的下緣或桌框太低）");
                var feet = new Vector3(S.FeetZoneHalfWidth, (seat.SurfaceHeight - 0.02f) / 2f, S.FeetZoneLength / 2f - 0.005f);
                count = Physics.OverlapBoxNonAlloc(zoneCenter + Vector3.up * (0.01f + feet.y), feet, hits, facing, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                    Assert.IsFalse(IsMine(hits[i]) && hits[i] != own, $"{label}：腳放的地方（前緣往前 0.50、左右各 0.20）有 {hits[i].name}");
            }
            // 座位和規格一一對應
            foreach (S.Seat spec in S.Seats)
            {
                SeatSpot seat = seats.Single(s => Vector3.Distance(s.SitPosition, spec.SitPosition) < 0.01f);
                Assert.AreEqual(spec.Name, seat.name);
                Assert.Greater(Vector3.Dot(seat.FacingDirection, spec.Facing), 0.999f, spec.Name + " 的面向");
                Assert.Less(Vector3.Distance(seat.StandPosition, spec.StandPosition), 0.005f, spec.Name + " 站起來的位置和規格一樣");
                Assert.Less(Vector3.Distance(seat.HipsPoint, spec.HipsPoint), 0.005f, spec.Name + " 的臀部位置");
            }
        }

        // ---- 6. 「離開」 ----

        /// <summary>
        /// 流程會在 start 正後方 1.0 公尺、高 1.2 公尺放「離開」的按壓目標（1.4 × 2.4 × 0.4）。這裡照同樣的數字放一個：
        /// 從 start 準心對得到；從 date_seat_player 站起來的位置看過去沒有東西擋住（約會桌離門約 6 公尺，準心只有 2 公尺，所以檢查的是「視線沒有被擋住」）；
        /// 走近了按得到；它沒有蓋到任何座位、站著的人的位置、家具（牆、門、窗以外）。
        /// </summary>
        [UnityTest]
        public IEnumerator Exit_BehindStart_CanBeAimedAtFromStart_AndIsInPlainSightFromTheDateTable()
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
                Vector3 target = box.bounds.center + Vector3.right * offset;
                Vector3 direction = (target - dateEye).normalized;
                Assert.IsTrue(Physics.Raycast(dateEye, direction, out RaycastHit hit, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                    "從約會桌往店門看，什麼都沒打到");
                Assert.AreSame(box, hit.collider, $"從約會桌站起來的位置看「離開」（偏 {offset} m），被 {hit.collider.name} 擋住");
                if (offset == 0f) Debug.Log($"餐廳：date_seat_player 站起來的位置到「離開」 {hit.distance:F2} m（準心 2 m，要走近才按得到）");
            }
            foreach (float z in new[] { 1.6f, 3.0f })
            {
                var near = new Vector3(start.Position.x, 0f, z);
                Assert.IsTrue(_root.Walkable.Contains(near));
                Vector3 nearEye = near + Vector3.up * LocationAudit.EyeHeight;
                Assert.IsTrue(Physics.Raycast(nearEye, (box.bounds.center - nearEye).normalized, out RaycastHit hit, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
                Assert.AreSame(box, hit.collider, $"從主走道 z = {z} 看「離開」被 {hit.collider.name} 擋住");
                if (Vector3.Distance(nearEye, box.bounds.center) < DesktopAim.Reach - 0.05f)
                    Assert.AreSame(exit, DesktopAim.FindTarget(new Ray(nearEye, (box.bounds.center - nearEye).normalized)));
            }

            List<string> inside = LocationAudit.FindWalkableInsideSolids(_root, 0.05f, 10);
            Assert.IsEmpty(inside, Lines(inside));
            Bounds grown = box.bounds;
            grown.Expand(0.1f);
            foreach (SeatSpot seat in Seats())
                Assert.IsFalse(grown.Intersects(seat.GetComponent<Collider>().bounds), $"座位 {seat.SitPosition} 伸進「離開」的範圍");
            foreach (PassengerSpot spot in _root.PassengerSpots)
                Assert.IsFalse(grown.Contains(spot.Position + Vector3.up), "站著等位的位置在「離開」的範圍裡");
            var allowed = new HashSet<string> { RestaurantShell.WallName, RestaurantShell.DoorName, RestaurantShell.WindowName, RestaurantShell.FloorName };
            foreach (Collider c in _root.GetComponentsInChildren<Collider>())
                if (c != box && !allowed.Contains(c.name)) Assert.IsFalse(grown.Intersects(c.bounds), $"{c.name} 伸進「離開」的範圍");
            Object.Destroy(exit.gameObject);
        }

        // ---- 7. 她和客人在場時 ----

        /// <summary>
        /// 她站在 heroine_table（走路範圍半徑 0.6 m）、其他 16 個位子都坐了客人、門口站著等位的人的時候：
        /// 從 start 還走得到一個對得到 date_seat_player 準心的位置，坐得下、也站得起來；她坐到自己的位子之後也一樣，
        /// 而且從玩家坐著的眼睛看得到她（中間沒有東西）。用的是真的 SeatSpot.CanSit／CanLeave 和 PlayerSpace（走路範圍）。
        /// </summary>
        [UnityTest]
        public IEnumerator WithTheHeroineAtTheTable_AndEveryOtherSeatTaken_ThePlayerCanStillReachSitAndLeaveHisSeat()
        {
            yield return null;
            SeatSpot her = DateSeat(S.HeroineDateSeatName);
            SeatSpot player = DateSeat(S.PlayerDateSeatName);
            LocationSpawnPoint start = _root.FindSpawn(LocationRoot.DefaultSpawnId);
            LocationSpawnPoint heroineTable = _root.FindSpawn(S.HeroineTableSpawnId);

            foreach (SeatSpot seat in Seats())
            {
                if (seat == her || seat == player) continue;
                SeatedPerson<PassengerPresence>("【自動測試】坐著的客人", seat);
            }
            foreach (PassengerSpot spot in _root.PassengerSpots) StandingPerson<PassengerPresence>("【自動測試】等位的客人", spot.Position);
            CharacterPresence heroine = StandingPerson<CharacterPresence>("【自動測試】她", heroineTable.Position);
            Assert.AreEqual(CharacterPresence.DefaultKeepOutRadius, heroine.KeepOutRadius, 1e-4f);
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();

            System.Func<Vector3, bool> canStand = p => _root.Walkable.Contains(p) && PlayerSpace.IsFree(p);
            Assert.IsTrue(canStand(start.Position), "start 沒有被客人擋住");
            HashSet<(int, int)> reachable = Flood(canStand, start.Position);
            Assert.IsTrue(AimableFrom(player, reachable, canStand), "她站在桌邊、客人坐滿時，從 start 走得到的地方都對不到 date_seat_player 的準心");
            Assert.IsTrue(player.CanSit(out string whyNot), "她站在 heroine_table 時不能坐 date_seat_player：" + whyNot);
            Assert.IsTrue(player.CanLeave(out whyNot), "她站在 heroine_table 時從 date_seat_player 站不起來：" + whyNot);
            Assert.IsTrue(Reaches(canStand, reachable, player.StandPosition), "站起來之後走得回 start");
            Assert.IsTrue(Reaches(canStand, reachable, new Vector3(start.Position.x, 0f, 0.6f)), "走得到店門前");

            Object.DestroyImmediate(heroine.gameObject);
            SeatedPerson<CharacterPresence>("【自動測試】她", her);
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();
            reachable = Flood(canStand, start.Position);
            Assert.IsTrue(canStand(heroineTable.Position), "她坐下之後，heroine_table 那個位置空出來了");
            Assert.IsTrue(AimableFrom(player, reachable, canStand), "她坐著時對不到 date_seat_player 的準心");
            Assert.IsTrue(player.CanSit(out whyNot), "她坐著時不能坐 date_seat_player：" + whyNot);
            Assert.IsTrue(player.CanLeave(out whyNot), "她坐著時從 date_seat_player 站不起來：" + whyNot);
            Vector3 seatedEye = player.SitPosition + Vector3.up * FirstPersonController.SeatedEyeHeight;
            Vector3 herFace = her.HipsPoint;
            herFace.y = 1.0f;
            Assert.IsTrue(Physics.Linecast(seatedEye, herFace, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), "對面沒有人");
            Assert.IsNotNull(hit.collider.GetComponentInParent<CharacterPresence>(), $"從 date_seat_player 坐著看對面，被 {hit.collider.name} 擋住");
        }

        // ---- 8. 內容規則 ----

        static readonly string[] AlcoholWords =
        {
            "酒", "啤", "wine", "beer", "sake", "whisk", "alcohol", "liquor", "cocktail", "vodka", "brandy", "champagne", "bottle", "瓶", "高腳",
        };
        static readonly string[] ChildWords =
        {
            "兒童", "幼兒", "嬰兒", "子供", "子ども", "kid", "child", "baby", "toddler", "infant", "highchair", "high chair", "booster",
        };
        static readonly string[] ScreenWords = { "電視", "television", "monitor", "監視" };
        static readonly Regex BarWord = new Regex(@"(^|[^a-z])(bar|pub|izakaya)([^a-z]|$)", RegexOptions.IgnoreCase);
        static readonly Regex TvWord = new Regex(@"(^|[^a-z])tv([^a-z]|$)", RegexOptions.IgnoreCase);

        /// <summary>
        /// 沒有任何物件、材質、貼圖、網格的名字跟酒、兒童、電視有關；沒有攝影機以外的 Camera（監視器、鏡子）；沒有任何文字元件；
        /// 菜單板、招牌都在（只有色塊和圖形），底下也沒有文字元件。擺上餐點之後再查一次。
        /// </summary>
        [UnityTest]
        public IEnumerator Nothing_IsNamedAfterAlcoholOrChildren_AndThereAreNoCamerasOrText()
        {
            yield return null;
            var service = _root.GetComponent<RestaurantService>();
            service.Serve(S.HeroineDishSpotName, RestaurantDish.Omurice);
            service.Serve(S.PlayerDishSpotName, RestaurantDish.Pasta);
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
                foreach (string word in AlcoholWords)
                    Assert.IsFalse(lower.Contains(word), $"「{name}」的名字跟酒有關（{word}）：餐廳不賣酒");
                foreach (string word in ChildWords)
                    Assert.IsFalse(lower.Contains(word), $"「{name}」的名字跟兒童有關（{word}）");
                foreach (string word in ScreenWords)
                    Assert.IsFalse(lower.Contains(word), $"「{name}」的名字像電視、監視器（{word}）");
                Assert.IsFalse(BarWord.IsMatch(name), $"「{name}」的名字像酒吧");
                Assert.IsFalse(TvWord.IsMatch(name), $"「{name}」的名字像電視");
            }
            Assert.IsEmpty(_root.GetComponentsInChildren<Camera>(true), "地點裡不能有鏡頭（監視器、鏡子）");
            foreach (Component c in _root.GetComponentsInChildren<Component>(true))
            {
                if (c == null) continue;
                string type = c.GetType().Name;
                Assert.IsFalse(type.Contains("Text") || type.Contains("TMP"), $"{c.name} 上有文字元件 {type}：餐廳裡不能有任何文字");
            }
            // 菜單板和招牌：在牆上、有畫面，底下沒有任何文字元件
            foreach (string sign in new[] { S.MenuBoardName, S.SignboardName })
            {
                Transform t = Named(sign);
                Assert.IsNotNull(t.GetComponent<Renderer>(), $"{sign} 要有畫面");
                foreach (Component c in t.GetComponentsInChildren<Component>(true))
                {
                    string type = c.GetType().Name;
                    Assert.IsFalse(type.Contains("Text") || type.Contains("TMP") || type.Contains("Font"), $"{sign} 底下有文字元件 {type}");
                }
            }
        }

        // ---- 9. 效能、燈、碰撞體 ----

        [UnityTest]
        public IEnumerator Budget_TwoShadowLights_AtMostTwelveRealtimeLights_RenderersTriangles_AndCollidersOnlyOnSolidsOrInteractables()
        {
            yield return null;
            Light[] lights = _root.GetComponentsInChildren<Light>(true);
            Light[] shadowed = lights.Where(l => l.shadows != LightShadows.None).ToArray();
            CollectionAssert.AreEquivalent(new[] { RestaurantLocation.MainLightName, RestaurantLocation.WestLightName }, shadowed.Select(l => l.name), "會投影子的即時燈只有兩盞");
            Assert.LessOrEqual(shadowed.Length, S.MaxShadowedLights);
            Assert.LessOrEqual(lights.Length, S.MaxRealtimeLights, "即時燈太多：" + string.Join(", ", lights.Select(l => l.name)));
            Transform street = _root.transform.Find(RestaurantLocation.ExteriorGroupName);
            foreach (Light light in lights)
            {
                if (light.transform.IsChildOf(street)) continue; // 窗外的路燈是冷白色
                Assert.Greater(light.color.r, light.color.b, $"{light.name}：室內是暖色的燈");
            }
            Assert.AreEqual(S.Tables.Length - 1, lights.Count(l => l.name == RestaurantLocation.PendantLightName), "每張桌子上方一盞吊燈的光");
            Light date = lights.Single(l => l.name == RestaurantLocation.DateTableLightName);
            Assert.AreEqual(LightType.Spot, date.type);
            Assert.Greater(date.color.r, date.color.b, "約會桌上方是暖色的燈");
            Vector3 lampFlat = date.transform.position - S.DateTable.Center;
            lampFlat.y = 0f;
            Assert.Less(lampFlat.magnitude, 0.05f, "那盞燈在約會桌的正上方");
            foreach (SeatSpot seat in new[] { DateSeat(S.HeroineDateSeatName), DateSeat(S.PlayerDateSeatName) })
            {
                Vector3 face = seat.HipsPoint + Vector3.up * 0.70f;
                Vector3 toFace = face - date.transform.position;
                Assert.Less(toFace.magnitude, date.range, $"{seat.name} 的臉在燈的範圍內");
                Assert.Less(Vector3.Angle(date.transform.forward, toFace), date.innerSpotAngle / 2f, $"{seat.name} 的臉在燈的光錐裡（內圈）");
            }
            // 廚房的燈照不到隔牆另一邊她的臉（不投影子的燈會穿過牆）
            Light kitchen = lights.Single(l => l.name == RestaurantLocation.KitchenLightName);
            Vector3 herFace = DateSeat(S.HeroineDateSeatName).HipsPoint + Vector3.up * 0.70f;
            Assert.Greater(Vector3.Distance(kitchen.transform.position, herFace), kitchen.range, "廚房的燈照得到她的臉");
            Assert.AreEqual(CarLighting.NightSky, _root.CameraBackground);
            Assert.IsTrue(RenderSettings.fog, "窗外的夜霧");
            Assert.AreEqual(1, _root.GetComponentsInChildren<ReflectionProbe>().Length, "一個反射探針");
            Assert.IsTrue(_root.GetComponentsInChildren<Behaviour>().Any(b => b.GetType().Name == "Volume"), "地點自己的後製 Volume");

            MeshRenderer[] renderers = _root.GetComponentsInChildren<MeshRenderer>();
            int triangles = renderers.Sum(r => r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3);
            int casters = renderers.Count(r => r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off);
            Debug.Log($"餐廳：MeshRenderer {renderers.Length} 個（投影子的 {casters} 個）、三角形 {triangles}、即時燈 {lights.Length} 盞（投影子 {shadowed.Length} 盞）、" +
                      $"碰撞體 {_root.GetComponentsInChildren<Collider>().Length} 個");
            Assert.LessOrEqual(renderers.Length, S.MaxRenderers, "繪製的物件太多（裝飾零件要依材質合併）");
            Assert.LessOrEqual(triangles, S.MaxTriangles, "三角形太多");

            foreach (Collider c in _root.GetComponentsInChildren<Collider>())
            {
                bool interactable = c.GetComponentInParent<IInteractable>() != null;
                bool solid = c.transform.parent != null && c.transform.parent.name == RestaurantLocation.SolidsGroupName;
                Assert.IsTrue(interactable || solid, $"{c.name} 的碰撞體不是互動物件也不是實心物件");
            }
        }

        [UnityTest]
        public IEnumerator Furniture_HasSolidCollidersMatchingTheFootprints_AndTheTablesAreShapedLikeTables()
        {
            yield return null;
            Collider[] colliders = _root.GetComponentsInChildren<Collider>();
            foreach (S.Footprint f in new[] { S.DateBench, S.Sofa, S.ReceptionCounter, S.Sideboard, S.PassCounter })
            {
                Collider c = colliders.SingleOrDefault(x => x.name == f.Name);
                Assert.IsNotNull(c, $"{f.Name} 要有一個碰撞體");
                Bounds b = c.bounds;
                Assert.AreEqual(f.XMin, b.min.x, 0.01f, f.Name);
                Assert.AreEqual(f.XMax, b.max.x, 0.01f, f.Name);
                Assert.AreEqual(f.ZMin, b.min.z, 0.01f, f.Name);
                Assert.AreEqual(f.ZMax, b.max.z, 0.01f, f.Name);
                Assert.Greater(b.max.y, 0.2f, $"{f.Name} 高過 0.2 m（共通檢查才會把它當成實心的東西）");
            }
            foreach (S.Footprint bench in new[] { S.DateBench, S.Sofa })
            {
                Collider back = colliders.Single(x => x.name == RestaurantFurniture.BenchBackName(bench));
                Assert.AreEqual(bench.Height, back.bounds.max.y, 0.01f, bench.Name + " 的靠背");
            }
            // 桌子：桌板（名字就是桌子的名字，高 0.72）、四支桌腳、兩條桌框，都在桌子的佔地裡
            foreach (S.Table t in S.Tables)
            {
                Collider top = colliders.Single(x => x.name == t.Name);
                Assert.AreEqual(S.TableHeight, top.bounds.max.y, 0.005f, t.Name + " 的桌面高");
                Assert.AreEqual(S.TableUnderside, top.bounds.min.y, 0.005f, t.Name + " 的桌板下緣");
                Rect area = t.Footprint.Area;
                Assert.AreEqual(area.xMin, top.bounds.min.x, 0.01f);
                Assert.AreEqual(area.xMax, top.bounds.max.x, 0.01f);
                Assert.AreEqual(area.yMin, top.bounds.min.z, 0.01f);
                Assert.AreEqual(area.yMax, top.bounds.max.z, 0.01f);
                Collider[] legs = colliders.Where(x => x.name == t.LegName).ToArray();
                Collider[] aprons = colliders.Where(x => x.name == t.ApronName).ToArray();
                Assert.AreEqual(4, legs.Length, t.Name + " 的桌腳");
                Assert.AreEqual(2, aprons.Length, t.Name + " 的桌框");
                foreach (Collider part in legs.Concat(aprons))
                {
                    Assert.GreaterOrEqual(part.bounds.min.x, area.xMin - 0.01f, part.name);
                    Assert.LessOrEqual(part.bounds.max.x, area.xMax + 0.01f, part.name);
                    Assert.GreaterOrEqual(part.bounds.min.z, area.yMin - 0.01f, part.name);
                    Assert.LessOrEqual(part.bounds.max.z, area.yMax + 0.01f, part.name);
                }
            }
            Assert.AreEqual(S.Seats.Count(s => s.Kind == S.SeatKind.Chair), colliders.Count(c => c.name == S.ChairBackName), "每張椅子一個椅背的碰撞體");
            foreach (S.Seat seat in S.Seats.Where(s => s.Kind == S.SeatKind.Chair))
            {
                S.Footprint chair = S.ChairFootprint(seat);
                var area = new Bounds(chair.Center, new Vector3(chair.SizeX + 0.02f, 2f, chair.SizeZ + 0.02f));
                Collider back = colliders.Single(c => c.name == S.ChairBackName && area.Contains(c.bounds.center));
                Assert.IsTrue(area.Contains(back.bounds.min) && area.Contains(back.bounds.max), $"{seat.Center} 的椅背超出椅子的佔地");
                Assert.AreEqual(S.ChairBackTop, back.bounds.max.y, 0.02f);
            }
        }

        [UnityTest]
        public IEnumerator EverythingInside_IsInsideTheRoom_TheStreetIsOutside_AndTheKitchenIsBehindThePass()
        {
            yield return null;
            Bounds interior = S.InteriorBounds;
            Bounds envelope = interior;
            envelope.Expand(new Vector3(2f * S.OuterWallThickness, 0.25f, 2f * S.OuterWallThickness) + Vector3.one * 0.02f);
            interior.Expand(0.02f);
            foreach (Collider c in _root.GetComponentsInChildren<Collider>())
                Assert.IsTrue(Inside(envelope, c.bounds), $"{c.name} 的碰撞體 {c.bounds} 超出店面（含牆）");
            foreach (SeatSpot seat in Seats()) Assert.IsTrue(S.DiningBounds.Contains(seat.transform.position), $"{seat.name} 在客席");
            foreach (LocationSpawnPoint spawn in _root.Spawns)
                Assert.IsTrue(S.DiningBounds.Contains(spawn.Position + Vector3.up * 0.01f), $"出生點 {spawn.Id} 在客席");
            foreach (PassengerSpot spot in _root.PassengerSpots) Assert.IsTrue(S.DiningBounds.Contains(spot.Position + Vector3.up * 0.01f));

            Transform inside = _root.transform.Find(RestaurantLocation.InteriorGroupName);
            Transform outside = _root.transform.Find(RestaurantLocation.ExteriorGroupName);
            Assert.IsNotNull(inside, "室內的東西放在同一個群組");
            Assert.IsNotNull(outside, "窗外的街景另外一組");
            foreach (Renderer r in inside.GetComponentsInChildren<Renderer>())
                Assert.IsTrue(Inside(envelope, r.bounds), $"{r.name} 的範圍 {r.bounds} 超出店面（含牆）");
            foreach (Light light in inside.GetComponentsInChildren<Light>())
                Assert.IsTrue(interior.Contains(light.transform.position), $"燈 {light.name} 在店裡");
            Assert.IsNotEmpty(outside.GetComponentsInChildren<Renderer>(), "窗外有夜晚的街景");
            Assert.IsEmpty(outside.GetComponentsInChildren<Collider>(), "窗外的東西沒有碰撞體");
            foreach (Light light in outside.GetComponentsInChildren<Light>())
            {
                Assert.IsFalse(interior.Contains(light.transform.position), $"路燈 {light.name} 在店外");
                Assert.AreEqual(LightShadows.None, light.shadows);
            }

            // 廚房：在出菜檯後面，看得到（從 start 看出菜口，視線先打到出菜口那一片），走不進去（可走範圍沒有任何一點在隔牆以北）
            Collider opening = _root.GetComponentsInChildren<Collider>().Single(c => c.name == RestaurantKitchen.PassOpeningName);
            Assert.AreEqual(S.PassCounterHeight, opening.bounds.min.y, 0.01f, "出菜口的下緣是出菜檯的檯面");
            Assert.AreEqual(S.PassOpeningTop, opening.bounds.max.y, 0.01f);
            Vector3 startEye = S.StartSpot + Vector3.up * LocationAudit.EyeHeight;
            var hood = new Vector3(0f, 1.55f, S.Depth - 0.3f);
            Assert.IsTrue(Physics.Linecast(startEye, hood, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore));
            Assert.AreEqual(RestaurantKitchen.PassOpeningName, hit.collider.name, $"從 start 看廚房，視線先被 {hit.collider.name} 擋住（應該穿過出菜口）");
            int kitchenRenderers = 0;
            foreach (MeshFilter f in inside.GetComponentsInChildren<MeshFilter>())
            {
                Vector3[] vertices = f.sharedMesh.vertices;
                Matrix4x4 toWorld = f.transform.localToWorldMatrix;
                if (vertices.Any(v => toWorld.MultiplyPoint3x4(v).z > S.KitchenFrontZ + 0.5f)) kitchenRenderers++;
            }
            Assert.Greater(kitchenRenderers, 5, "廚房裡有東西（爐台、鍋子、層架…）");
            var area = (RectWalkableArea)_root.Walkable;
            foreach (Rect r in area.Areas) Assert.LessOrEqual(r.yMax, S.DiningDepth, "可走範圍不會伸進隔牆或廚房");
        }

        // ---- 10. 釋放 ----

        /// <summary>
        /// 餐廳來回建、刪兩次（像換地點那樣），材質、貼圖、網格的數量不會增加：建的時候產生的東西（含三道餐點的網格），地點刪掉時都一起刪掉。
        /// </summary>
        [UnityTest]
        public IEnumerator RebuildingTheRestaurantTwice_LeavesNoMaterialsTexturesOrMeshesBehind()
        {
            var owned = _root.GetComponentInChildren<ApartmentOwnedAssets>();
            Assert.IsNotNull(owned, "餐廳產生的材質、貼圖、網格要登記給 ApartmentOwnedAssets");
            Assert.Greater(owned.Count, 60);
            var mine = new List<Object>();
            foreach (Renderer r in _root.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material material in r.sharedMaterials)
                    if (material != null && !CarMeshes.IsShared(material)) mine.Add(material);
                var filter = r.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null && !CarMeshes.IsShared(filter.sharedMesh)) mine.Add(filter.sharedMesh);
            }
            // 擺一份餐點：它的網格也要跟著地點一起刪掉
            GameObject dish = _root.GetComponent<RestaurantService>().Serve(S.PlayerDishSpotName, RestaurantDish.HamburgSteak);
            foreach (MeshFilter f in dish.GetComponentsInChildren<MeshFilter>()) mine.Add(f.sharedMesh);
            List<string> names = mine.Select(o => o.name).ToList();
            Assert.Greater(mine.Count, 40);

            Object.Destroy(_root.gameObject);
            yield return null;
            yield return null;
            for (int i = 0; i < mine.Count; i++)
                Assert.IsTrue(mine[i] == null, $"{names[i]} 沒有跟著地點刪掉");

            int before = CountAssets();
            for (int i = 0; i < 2; i++)
            {
                LocationRoot root = LocationTestUtil.BuildStandalone<RestaurantLocation>(definition: _definition);
                yield return null;
                Assert.IsTrue(root.IsBuilt);
                Assert.Greater(CountAssets(), before, "建好的餐廳有自己的材質、貼圖、網格");
                root.GetComponent<RestaurantService>().Serve(S.HeroineDishSpotName, RestaurantDish.Omurice);
                Object.Destroy(root.gameObject);
                yield return null;
                yield return null;
            }
            int after = CountAssets();
            Assert.LessOrEqual(after, before, $"來回兩次之後，材質＋貼圖＋網格從 {before} 個變成 {after} 個：餐廳的東西沒有刪乾淨");
        }

        static int CountAssets()
        {
            return Resources.FindObjectsOfTypeAll<Material>().Length + Resources.FindObjectsOfTypeAll<Texture2D>().Length
                + Resources.FindObjectsOfTypeAll<Mesh>().Length;
        }

        // ---- 餐廳特有：放餐點的位置、上菜的服務 ----

        /// <summary>
        /// dish_spot_heroine、dish_spot_player：空的 Transform、在約會桌的桌面上（y = 桌面高）、各自在對應座位的正前方 0.25–0.55 m、
        /// 離自己那一側的桌緣約 0.20、forward 朝向坐在那裡的人；上面沒有別的東西（半徑 0.15、桌面上方 0.30 以內沒有任何碰撞體、也沒有任何網格）。
        /// </summary>
        [UnityTest]
        public IEnumerator DishSpots_AreOnTheDateTable_InFrontOfTheirSeats_AndNothingElseIsOnThem()
        {
            yield return null;
            Collider table = _root.GetComponentsInChildren<Collider>().Single(c => c.name == S.DateTable.Name);
            Transform served = Named(RestaurantService.ServedGroupName);
            foreach ((string spotName, string seatName) in new[] { (S.HeroineDishSpotName, S.HeroineDateSeatName), (S.PlayerDishSpotName, S.PlayerDateSeatName) })
            {
                Transform spot = Named(spotName);
                SeatSpot seat = DateSeat(seatName);
                Assert.AreEqual(1, spot.GetComponents<Component>().Length, $"{spotName} 是空的 Transform");
                Assert.AreEqual(0, spot.childCount, $"{spotName} 底下沒有東西");
                Vector3 p = spot.position;
                Assert.AreEqual(table.bounds.max.y, p.y, 1e-3f, $"{spotName} 在桌面上（y = 桌面高）");
                Assert.AreEqual(S.TableHeight, p.y, 1e-3f);
                Assert.IsTrue(p.x > table.bounds.min.x && p.x < table.bounds.max.x && p.z > table.bounds.min.z && p.z < table.bounds.max.z, $"{spotName} 在桌面的範圍內");
                float ahead = Vector3.Dot(p - seat.SeatCenter, seat.FacingDirection);
                Assert.That(ahead, Is.InRange(0.25f, 0.55f), $"{spotName} 在 {seatName} 前方 {ahead:F3} m");
                Assert.Less(Mathf.Abs(Vector3.Dot(p - seat.SeatCenter, seat.RightDirection)), 0.01f, $"{spotName} 在 {seatName} 的正前方");
                Assert.Greater(Vector3.Dot(spot.forward, -seat.FacingDirection), 0.999f, $"{spotName} 的 forward 朝向坐在那裡的人");
                Assert.Greater(Vector3.Dot(spot.up, Vector3.up), 0.999f, $"{spotName} 是水平的");
                // 離自己那一側的桌緣約 0.20
                float toEdge = Mathf.Min(Mathf.Abs(p.z - table.bounds.min.z), Mathf.Abs(table.bounds.max.z - p.z));
                Assert.AreEqual(0.20f, toEdge, 0.03f, $"{spotName} 離桌緣 {toEdge:F3} m");

                // 上面沒有別的東西：碰撞體
                Collider[] overlaps = Physics.OverlapCapsule(p + Vector3.up * 0.01f, p + Vector3.up * 0.30f, S.DishClearRadius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                foreach (Collider c in overlaps)
                    Assert.IsFalse(IsMine(c) && c.bounds.max.y > p.y + 0.004f, $"{spotName} 上面有 {c.name}");
                // 上面沒有別的東西：網格（餐墊在桌面上 3 公釐以內，不算）
                foreach (MeshFilter f in _root.GetComponentsInChildren<MeshFilter>())
                {
                    if (f.transform.IsChildOf(served)) continue;
                    Vector3[] vertices = f.sharedMesh.vertices;
                    int[] tris = f.sharedMesh.triangles;
                    Matrix4x4 toWorld = f.transform.localToWorldMatrix;
                    for (int t = 0; t < tris.Length; t += 3)
                    {
                        Vector3 a = toWorld.MultiplyPoint3x4(vertices[tris[t]]);
                        Vector3 b = toWorld.MultiplyPoint3x4(vertices[tris[t + 1]]);
                        Vector3 c = toWorld.MultiplyPoint3x4(vertices[tris[t + 2]]);
                        foreach (Vector3 q in new[] { a, b, c, (a + b) / 2f, (b + c) / 2f, (c + a) / 2f, (a + b + c) / 3f })
                        {
                            if (q.y < p.y + 0.004f || q.y > p.y + 0.30f) continue;
                            float flat = new Vector2(q.x - p.x, q.z - p.z).magnitude;
                            Assert.GreaterOrEqual(flat, S.DishClearRadius, $"{spotName} 上面有 {f.name}（{f.sharedMesh.name}）的 {q:F3}");
                        }
                    }
                }
            }
        }

        /// <summary>
        /// RestaurantService：三種餐點在兩個位置都擺得出來（盤子＋食物，位置、朝向和放餐點的位置一樣，三角形 ≤ 1,200、Renderer ≤ 2、沒有碰撞體、在桌面上）；
        /// 同一個位置連續上菜只會有一份；ClearTable 之後桌上沒有餐點；上菜和收走重複十次，Mesh／Material／Texture 的數量沒有增加。
        /// </summary>
        [UnityTest]
        public IEnumerator Service_ServesEveryDish_ReplacesOnTheSameSpot_ClearsTheTable_AndLeaksNothing()
        {
            yield return null;
            var service = _root.GetComponent<RestaurantService>();
            Assert.IsNotNull(service, "地點的根物件上要有 RestaurantService");
            Transform group = Named(RestaurantService.ServedGroupName);
            Transform[] spots = { Named(S.HeroineDishSpotName), Named(S.PlayerDishSpotName) };
            foreach (Transform spot in spots) Assert.AreSame(spot, service.FindDishSpot(spot.name));
            Assert.AreEqual(0, service.ServedCount, "一開始桌上沒有餐點");
            int before = CountAssets();

            var dishes = (RestaurantDish[])System.Enum.GetValues(typeof(RestaurantDish));
            Assert.AreEqual(3, dishes.Length);
            var stats = new List<string>();
            foreach (RestaurantDish dish in dishes)
            {
                foreach (Transform spot in spots)
                {
                    GameObject previous = service.ServedAt(spot.name);
                    GameObject go = service.Serve(spot.name, dish);
                    Assert.IsNotNull(go, $"{dish} 擺不出來");
                    Assert.IsTrue(previous == null, "同一個位置原本的那一份要收走（刪掉）");
                    Assert.AreSame(go, service.ServedAt(spot.name));
                    Assert.Less(Vector3.Distance(go.transform.position, spot.position), 1e-4f, $"{dish} 的位置");
                    Assert.Greater(Mathf.Abs(Quaternion.Dot(go.transform.rotation, spot.rotation)), 0.9999f, $"{dish} 的朝向");
                    Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
                    Assert.That(renderers.Length, Is.InRange(1, S.MaxDishRenderers), $"{dish} 的 Renderer 數");
                    int triangles = go.GetComponentsInChildren<MeshFilter>().Sum(f => f.sharedMesh.triangles.Length / 3);
                    Assert.LessOrEqual(triangles, S.MaxDishTriangles, $"{dish} 的三角形 {triangles}");
                    Assert.IsEmpty(go.GetComponentsInChildren<Collider>(), $"{dish} 不能有碰撞體（不擋準心）");
                    Bounds b = renderers[0].bounds;
                    foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
                    Assert.That(b.min.y, Is.InRange(S.TableHeight - 0.002f, S.TableHeight + 0.01f), $"{dish} 放在桌面（餐墊）上");
                    Assert.Less(b.max.y, S.TableHeight + 0.15f, $"{dish} 的高度");
                    Assert.LessOrEqual(Mathf.Max(b.extents.x, b.extents.z), S.DishClearRadius + 0.005f, $"{dish} 的大小（{b.size:F3}）");
                    if (spot == spots[0]) stats.Add($"{RestaurantService.DisplayName(dish)}：三角形 {triangles}、Renderer {renderers.Length}");
                }
                Assert.AreEqual(2, service.ServedCount);
                Assert.AreEqual(2, group.childCount, "兩個位置各一份");
            }
            Debug.Log("餐廳的餐點：" + string.Join("；", stats));

            // 同一個位置連續上菜（同一幀裡）：只會有一份
            for (int i = 0; i < 4; i++) service.Serve(S.PlayerDishSpotName, dishes[i % dishes.Length]);
            Assert.AreEqual(2, service.ServedCount);
            Assert.AreEqual(2, group.childCount);
            Assert.AreEqual(1, group.Cast<Transform>().Count(t => Vector3.Distance(t.position, spots[1].position) < 1e-3f), "同一個位置只有一份");

            service.ClearTable();
            Assert.AreEqual(0, service.ServedCount);
            Assert.AreEqual(0, group.childCount, "ClearTable 之後桌上沒有餐點");
            foreach (Transform spot in spots) Assert.IsNull(service.ServedAt(spot.name));
            Assert.IsNull(service.Serve("no_such_spot", RestaurantDish.Pasta), "名字不對的位置不擺");

            // 上菜、收走重複十次：不會多出任何網格、材質、貼圖
            for (int i = 0; i < 10; i++)
            {
                service.Serve(S.HeroineDishSpotName, dishes[i % 3]);
                service.Serve(S.PlayerDishSpotName, dishes[(i + 1) % 3]);
                yield return null;
                service.ClearTable();
                yield return null;
            }
            int after = CountAssets();
            Assert.LessOrEqual(after, before, $"上菜、收走十次之後，材質＋貼圖＋網格從 {before} 個變成 {after} 個");
            Assert.AreEqual(0, group.childCount);
        }

        // ---- 需要她的模型（專案副本沒有：標成未執行，在主專案跑）----

        /// <summary>
        /// 她坐在 date_seat_heroine（真的模型、真的坐姿）：兩邊膝蓋都在桌板下緣下面（大腿上方有空隙）、在座墊前緣前面；
        /// 腳和小腿沒有插進桌腳、長椅或對面的椅子；從玩家坐著的眼睛看得到她的頭；她的臉在約會桌那盞燈的光錐裡。
        /// </summary>
        [UnityTest]
        public IEnumerator HerLegsFitUnderTheDateTable_AndHerFaceIsLit_NeedsHerModel()
        {
            LocationTestUtil.DestroyAllLocations();
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.FindIncludingInactive(CharacterIds.Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            GameRoot game = Object.FindAnyObjectByType<GameRoot>();
            Assert.IsNotNull(game, "Boot 場景沒有 GameRoot");
            if (game.Commute != null) game.Commute.AutoEventsEnabled = false; // 這個測試只看她坐在約會座位上的樣子，不讓事件跳出來
            Assert.IsTrue(game.Locations.TryEnter(_definition, LocationRoot.DefaultSpawnId, out string why), "進不了餐廳：" + why);
            deadline = Time.realtimeSinceStartup + 10f;
            yield return null;
            while (game.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            LocationRoot location = game.Locations.Current;
            Assert.AreEqual(S.LocationId, location.Id);
            CharacterActor heroine = CharacterActor.Find(CharacterIds.Heroine);
            Assert.IsNotNull(heroine, "她在餐廳（heroine_table）");
            if (heroine.IsPlaceholder) Assert.Ignore("沒有女主角的模型（膠囊不會坐）：在有模型的主專案跑");

            SeatSpot seat = location.GetComponentsInChildren<SeatSpot>().Single(s => s.name == S.HeroineDateSeatName);
            SeatSpot mine = location.GetComponentsInChildren<SeatSpot>().Single(s => s.name == S.PlayerDateSeatName);
            heroine.Body.SitOn(seat, animate: false);
            for (int i = 0; i < 5; i++) yield return null;
            Physics.SyncTransforms();
            Animator animator = heroine.Body.Animator;
            float depth = seat.transform.lossyScale.z;
            var report = new List<string>();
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
                report.Add($"{knee}：膝蓋高 {k.y:F3}、在前緣前面 {kneeAhead:F3}；大腿中段高 {((h + k) / 2f).y:F3}；腳踝 {f:F3}、腳尖 {t:F3}");
                Assert.Less(k.y + 0.05f, S.TableUnderside, $"{knee} 的膝蓋（{k.y:F3}）頂到桌板的下緣（{S.TableUnderside:F3}）");
                Assert.Less(((h + k) / 2f).y + 0.06f, S.TableUnderside, "大腿頂到桌板的下緣");
                Assert.GreaterOrEqual(kneeAhead, 0.02f, $"{knee} 的膝蓋只在座墊前緣前面 {kneeAhead:F3} m（小腿會穿進長椅）");
                Assert.That(f.y, Is.InRange(-0.03f, 0.20f), $"{foot} 的腳踝高 {f.y:F3}（腳要放在地上）");
                // 小腿、腳沒有插進桌腳、長椅、對面的椅子（地板不算）
                foreach (Collider c in Physics.OverlapCapsule(k, f, 0.035f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    .Concat(Physics.OverlapSphere(t, 0.03f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)))
                {
                    if (!c.transform.IsChildOf(location.transform) || c.name == RestaurantShell.FloorName) continue;
                    Assert.Fail($"{knee}／{foot}：小腿或腳插進 {c.name}");
                }
            }
            Debug.Log("餐廳・她坐在約會座位：" + string.Join("；", report));

            // 從玩家坐著的眼睛看她的頭：中間沒有地點的東西（吊燈、桌上的東西都沒有碰撞體）
            Vector3 head = animator.GetBoneTransform(HumanBodyBones.Head).position;
            Vector3 eye = mine.SitPosition + Vector3.up * FirstPersonController.SeatedEyeHeight;
            foreach (RaycastHit hit in Physics.RaycastAll(eye, (head - eye).normalized, Vector3.Distance(eye, head) - 0.15f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                Assert.IsFalse(hit.collider.transform.IsChildOf(location.transform), $"從 date_seat_player 坐著看她的頭，被 {hit.collider.name} 擋住");
            Light lamp = location.GetComponentsInChildren<Light>().Single(l => l.name == RestaurantLocation.DateTableLightName);
            Vector3 toHead = head - lamp.transform.position;
            Debug.Log($"餐廳・她的頭 {head:F3}：離約會桌的燈 {toHead.magnitude:F2} m、偏 {Vector3.Angle(lamp.transform.forward, toHead):F0} 度（內圈 {lamp.innerSpotAngle / 2f:F0} 度）");
            Assert.Less(toHead.magnitude, lamp.range, "她的臉在燈的範圍內");
            Assert.Less(Vector3.Angle(lamp.transform.forward, toHead), lamp.spotAngle / 2f, "她的臉在約會桌那盞燈的光錐裡");
        }

        // ---- 小工具 ----

        static bool Inside(Bounds outer, Bounds inner)
        {
            return outer.Contains(inner.min) && outer.Contains(inner.max);
        }

        /// <summary>坐在座位上的人（客人或她）：走路範圍是臀部到膝蓋的膠囊，另外有一個擋準心的膠囊碰撞體（同 PassengerCrowd）。</summary>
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

        /// <summary>從走得到的格點裡（目標周圍 1.5 公尺內、每 10 公分一點），有沒有一個位置站著看過去準心對得到這個東西（最遠 2 公尺）。</summary>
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
