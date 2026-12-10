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
using S = Homebound.Runtime.Locations.CafeSpec;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 咖啡廳（地點 cafe）實際建出來之後：通過地點的共通檢查；定義檔和 prefab 照合約；start、heroine_table 走得到；
    /// 約會那兩個座位（date_seat_heroine、date_seat_player）面對面、中間是桌子、離 heroine_table 都在 1.0 公尺內；
    /// 每個座位都對得到準心、站得起來；「離開」的位置（start 正後方）從 start 和約會桌都看得到；座面都是一般高度；
    /// 卡座的前面是封住的；沒有跟酒有關的東西；來回建、刪不會留下材質、貼圖、網格。
    /// </summary>
    public class CafePlayTests
    {
        /// <summary>吧台第二輪 B 段：後櫃上的吧台器材（牛奶冰箱、可可粉那一區，連同放在那裡的東西）。</summary>
        static bool OnTheBackCounter(Transform t)
        {
            for (; t != null; t = t.parent)
                if (t.name == "牛奶冰箱" || t.name == "可可粉") return true;
            return false;
        }

        const string Folder = "Assets/Homebound/Content/Locations/Cafe/";

        LocationRoot _root;
        LocationDefinition _definition;
        /// <summary>測試自己建的假人（坐著、站著的客人和她）：TearDown 只刪這些，不碰場景裡別人建的角色。</summary>
        readonly List<GameObject> _people = new List<GameObject>();

        [UnitySetUp]
        public IEnumerator BuildCafe()
        {
            _definition = LocationTestUtil.LoadAsset<LocationDefinition>(Folder + "Cafe.asset");
            Assert.IsNotNull(_definition, "找不到咖啡廳的定義檔 " + Folder + "Cafe.asset");
            LocationTestUtil.ClearScene(); // 前一個測試留下的 Boot 場景（玩家、女主角）不能干擾檢查
            _root = LocationTestUtil.BuildStandalone<CafeLocation>(definition: _definition);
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

        // ---- 1. 共通檢查 ----

        [UnityTest]
        public IEnumerator PassesTheLocationAudit_AndTheWalkableAreaDoesNotCutThroughSolids()
        {
            yield return null;
            Assert.AreEqual(S.LocationId, _root.Id);
            Assert.AreSame(_root, LocationRoot.Current);
            // 第 2 版：吧台上的器材要站在吧台裡面才操作得到，所以共通檢查在「吧台開放」的狀態跑（客席的東西照樣對得到）
            CafeBar bar = _root.GetComponent<CafeBar>();
            Assert.IsNotNull(bar);
            Assert.IsFalse(bar.IsOpen, "一開始吧台是關著的");
            Assert.IsTrue(bar.SetOpen(true, out string why), why);
            List<string> problems = LocationAudit.Check(_root);
            Assert.IsEmpty(problems, Lines(problems));
            List<string> openInside = LocationAudit.FindWalkableInsideSolids(_root, 0.05f, 40);
            Assert.IsEmpty(openInside, "吧台開放時：" + Lines(openInside));
            Assert.IsTrue(bar.SetOpen(false, out why), why);
            List<string> inside = LocationAudit.FindWalkableInsideSolids(_root, 0.25f, 40);
            Assert.IsEmpty(inside, Lines(inside));
            // 格子取細一點再查一次（桌子之間的空隙只有 0.30 公尺寬，0.25 的格子可能剛好跳過）
            List<string> fine = LocationAudit.FindWalkableInsideSolids(_root, 0.05f, 40);
            Assert.IsEmpty(fine, Lines(fine));
        }

        /// <summary>
        /// 第 2 版：吧台的矮門。關著時門的碰撞體擋住通道、吧台裡面不能走；打開時門貼到北牆上、碰撞體關掉、從客席走得進吧台；
        /// 兩張吧台椅是座位（面向吧台、往後站起來）；heroine_counter 在走道上。
        /// </summary>
        [UnityTest]
        public IEnumerator Bar_GateOpensAndCloses_StoolsAreSeats_AndTheStationIsOnTheCounter()
        {
            yield return null;
            CafeBar bar = _root.GetComponent<CafeBar>();
            Collider gate = _root.GetComponentsInChildren<Collider>(true).Single(c => c.name == S.StaffGate.Name);
            Vector3 inside = S.PathIntoBar[S.PathIntoBar.Length - 1];
            Assert.IsTrue(gate.enabled);
            Assert.IsFalse(_root.Walkable.Contains(inside));
            Assert.IsTrue(bar.SetOpen(true, out string why), why);
            Assert.IsFalse(gate.enabled, "打開：門的碰撞體關掉");
            Assert.IsTrue(_root.Walkable.Contains(inside), "打開：吧台裡面走得進去");
            HashSet<(int, int)> reachable = Flood(p => _root.Walkable.Contains(p), _root.FindSpawn(LocationRoot.DefaultSpawnId).Position);
            Assert.IsTrue(reachable.Any(cell => S.CounterWorkArea.Contains(new Vector2(Point(cell).x, Point(cell).z))), "從店門走得到吧台裡面");
            // 打開的門貼在北牆上：不擋通道
            Transform hinge = _root.GetComponentsInChildren<Transform>().Single(t => t.name == "吧台的矮門（鉸鏈）");
            foreach (Renderer r in hinge.GetComponentsInChildren<Renderer>())
                Assert.GreaterOrEqual(r.bounds.min.z, S.Depth - 0.12f, $"{r.name} 打開之後要貼在北牆上");
            Assert.IsTrue(bar.SetOpen(false, out why), why);
            Assert.IsTrue(gate.enabled);
            Assert.IsFalse(_root.Walkable.Contains(inside));

            // 吧台椅
            Assert.IsNotNull(bar.HeroineSeat);
            Assert.IsNotNull(bar.PlayerSeat);
            foreach (SeatSpot stool in new[] { bar.HeroineSeat, bar.PlayerSeat })
            {
                Assert.AreEqual(S.BarStoolSeatHeight, stool.SurfaceHeight, 1e-3f);
                Assert.Greater(Vector3.Dot(stool.FacingDirection, Vector3.right), 0.99f, "面向吧台（+X）");
                Assert.Less(stool.StandPosition.x, stool.SitPosition.x - 0.4f, "往後（走道）站起來");
                Assert.IsTrue(_root.Walkable.Contains(stool.StandPosition));
                Assert.AreEqual(0f, Vector3.Distance(stool.HipsPoint, stool.SeatCenter), 1e-4f, "坐在椅面正中間");
            }
            LocationSpawnPoint spawn = _root.FindSpawn(S.HeroineBarSpawnId);
            Assert.IsNotNull(spawn);
            Assert.IsTrue(_root.Walkable.Contains(spawn.Position));

            // 器材建在吧台西段的檯面上：每個放置點、每個工具都在檯面的範圍裡、在檯面以上
            Homebound.Runtime.Barista.BarStation station = bar.Station;
            Assert.IsNotNull(station);
            Assert.AreEqual(4, station.Groups.Count);
            foreach (Homebound.Runtime.Barista.ItemSocket socket in station.Sockets)
            {
                Vector3 p = socket.transform.position;
                // 吧台第二輪 B 段：後櫃的牛奶冰箱（門架在冰箱裡）、可可粉的小盤在後櫃的範圍裡
                if (OnTheBackCounter(socket.transform))
                {
                    Assert.That(p.x, Is.InRange(S.BackCounter.XMin - 0.12f, S.BackCounter.XMax), socket.InteractableName + "（後櫃）");
                    Assert.That(p.z, Is.InRange(S.BackCounter.ZMin, S.BackCounter.ZMax), socket.InteractableName + "（後櫃）");
                    Assert.That(p.y, Is.InRange(0.05f, S.BackCounterHeight + 0.05f), socket.InteractableName + "（後櫃）");
                    continue;
                }
                Assert.That(p.x, Is.InRange(S.CounterWest.XMin, S.CounterWest.XMax + 0.02f), socket.InteractableName);
                Assert.That(p.z, Is.InRange(S.CounterWest.ZMin, S.CounterWest.ZMax), socket.InteractableName);
                Assert.GreaterOrEqual(p.y, S.CounterHeight - 1e-3f, socket.InteractableName);
            }
            // 出杯的位置在她的吧台椅正前方，隔著一段距離（R13：把杯子放上去不用把手伸向她）
            Vector3 serving = station.ServingSpots[0].Socket.transform.position;
            Assert.AreEqual(bar.HeroineSeat.SitPosition.z, serving.z, 0.01f);
            Assert.GreaterOrEqual(serving.x - bar.HeroineSeat.SitPosition.x, 0.45f, "出杯的位置離她的椅子中心");
            // 沒有遊戲的時候（這個測試是單獨搭的地點）器材照樣建得出來
            Assert.IsNotNull(station.Router);
        }

        // ---- 2. 定義檔、prefab ----

        [UnityTest]
        public IEnumerator Definition_IsThePublicCafeWithPassengers_AndThePrefabOnlyHasTheRoot()
        {
            yield return null;
            Assert.AreEqual("cafe", _definition.id);
            Assert.AreEqual("咖啡廳", _definition.displayName);
            Assert.AreEqual(LocationPrivacy.Public, _definition.privacy);
            Assert.IsTrue(_definition.hasPassengers, "咖啡廳有背景客人");
            CollectionAssert.IsEmpty(_definition.Validate());

            GameObject prefab = _definition.prefab;
            Assert.IsNotNull(prefab, "定義檔要指定 prefab");
            var prefabRoot = prefab.GetComponent<LocationRoot>();
            Assert.IsNotNull(prefabRoot, "prefab 的根物件要有 LocationRoot");
            Assert.AreSame(_definition, prefabRoot.Definition, "prefab 記得自己的定義檔");
            Assert.IsNotNull(prefab.GetComponent<CafeLocation>(), "prefab 的根物件要有咖啡廳的建造器");
            Assert.AreEqual(1, prefab.GetComponents<LocationBuilder>().Length, "只有一個建造器");
            Assert.AreEqual(0, prefab.transform.childCount, "prefab 只有根物件，幾何在進入 Play Mode 時才建");

            // 從 prefab 建出來（和遊戲裡換地點一樣）也是同一家店
            LocationTestUtil.DestroyAllLocations();
            yield return null;
            LocationRoot fromPrefab = Homebound.Runtime.GameRoot.CreateLocation(_definition);
            yield return null;
            Assert.IsTrue(fromPrefab.IsBuilt);
            Assert.AreEqual("cafe", fromPrefab.Id);
            Assert.AreEqual(S.Seats.Length + 2, fromPrefab.GetComponentsInChildren<SeatSpot>().Length, "一般座位＋兩張吧台椅");
            Assert.IsNotNull(fromPrefab.GetComponent<CafeBar>(), "第 2 版：咖啡吧台");
            Assert.IsNotNull(fromPrefab.GetComponent<CafeBar>().Station);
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
            Assert.AreEqual(3, _root.Spawns.Count, "start、heroine_table，和第 2 版多的 heroine_counter（吧台椅那邊）");
            Assert.AreEqual(S.HeroineTableSpawnId, _root.Spawns.First(s => s.Id.StartsWith("heroine_")).Id, "沒指定時她用的是第一個：約會桌旁邊");
            Assert.AreSame(heroine, LocationSwitcher.HeroineSpotFor(_root), "換地點時她站在 heroine_table");
            Assert.IsTrue(_root.Walkable.Contains(start.Position), "start 在可走範圍內");
            Assert.IsTrue(_root.Walkable.Contains(heroine.Position), "heroine_table 在可走範圍內");

            Assert.Greater(Vector3.Dot(start.Facing * Vector3.forward, Vector3.forward), 0.999f, "start 面向店內（+Z，背對門）");
            Assert.AreEqual(1.0f, start.Position.z, 1e-3f, "start 在店門內側 1.0 m");
            Assert.That(start.Position.x, Is.InRange(S.DoorLeftX, S.DoorRightX), "start 正對著門");
            // start 的正後方是店門
            Collider door = _root.GetComponentsInChildren<Collider>().Single(c => c.name == "店門");
            Vector3 behind = start.Position - start.Facing * Vector3.forward * S.ExitBehindStart;
            Assert.Less(Mathf.Abs(door.bounds.center.x - behind.x), 0.01f, "門在 start 的正後方");
            Assert.That(behind.z, Is.InRange(door.bounds.min.z - 0.01f, door.bounds.max.z + 0.01f), "start 正後方 1.0 m 就是門面");

            // heroine_table 面向約會桌
            Collider table = _root.GetComponentsInChildren<Collider>().Single(c => c.name == S.DateTable.TableFootprint.Name);
            Vector3 toTable = table.bounds.center - heroine.Position;
            toTable.y = 0f;
            Assert.Greater(Vector3.Dot(heroine.Facing * Vector3.forward, toTable.normalized), 0.95f, "heroine_table 面向約會那張桌子");

            // 照規格的路線一步一步走，也用格子找路再走一次
            Vector3 end = Walk(_root.Walkable, S.PathToHeroineTable);
            Assert.Less(Vector3.Distance(end, heroine.Position), 0.02f);
            HashSet<(int, int)> reachable = Flood(p => _root.Walkable.Contains(p), start.Position);
            Assert.IsTrue(Reaches(p => _root.Walkable.Contains(p), reachable, heroine.Position), "從 start 走得到 heroine_table");
            float distance = Vector3.Distance(start.Position, heroine.Position);
            Debug.Log($"咖啡廳：start 到 heroine_table 的直線距離 {distance:F2} m");
        }

        // ---- 4. 約會的座位 ----

        [UnityTest]
        public IEnumerator DateSeats_FaceEachOtherAcrossTheTable_WithinOneMeterOfTheHeroineTable()
        {
            yield return null;
            SeatSpot her = DateSeat(S.HeroineDateSeatName);
            SeatSpot player = DateSeat(S.PlayerDateSeatName);
            Assert.AreEqual("date_seat_heroine", her.name);
            Assert.AreEqual("date_seat_player", player.name);

            Assert.Less(Vector3.Dot(her.FacingDirection, player.FacingDirection), -0.999f, "兩個座位朝向相反");
            Vector3 between = player.SitPosition - her.SitPosition;
            Assert.Greater(Vector3.Dot(her.FacingDirection, between.normalized), 0.999f, "面對面：她的正前方就是玩家的座位");
            Assert.That(between.magnitude, Is.InRange(0.9f, 1.4f), "隔著一張兩人桌的距離");

            // 中間有桌子：從她的座位往玩家的座位，在桌面底下的高度打一條線，打到的是約會桌
            string tableName = S.DateTable.TableFootprint.Name;
            Vector3 from = her.SitPosition + Vector3.up * 0.60f;
            Assert.IsTrue(Physics.Raycast(from, between.normalized, out RaycastHit hit, between.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                "兩個座位中間沒有東西");
            Assert.AreEqual(tableName, hit.collider.name, "兩個座位中間是約會桌");
            Bounds table = hit.collider.bounds;
            Assert.That(table.max.y, Is.InRange(0.70f, 0.73f), "桌面高");
            Vector3 middle = (her.SitPosition + player.SitPosition) / 2f;
            Assert.IsTrue(table.min.x < middle.x && middle.x < table.max.x && table.min.z < middle.z && middle.z < table.max.z, "桌子在兩個座位的正中間");

            LocationSpawnPoint heroineTable = _root.FindSpawn(S.HeroineTableSpawnId);
            float toHer = Vector3.Distance(her.SitPosition, heroineTable.Position);
            float toPlayer = Vector3.Distance(player.SitPosition, heroineTable.Position);
            Debug.Log($"咖啡廳：heroine_table 到 date_seat_heroine {toHer:F3} m、到 date_seat_player {toPlayer:F3} m");
            Assert.LessOrEqual(toHer, 1.0f, $"date_seat_heroine 離 heroine_table {toHer:F3} m");
            Assert.LessOrEqual(toPlayer, 1.0f, $"date_seat_player 離 heroine_table {toPlayer:F3} m");

            // 靠窗：桌子貼著西牆，旁邊就是窗
            Collider[] windows = _root.GetComponentsInChildren<Collider>().Where(c => c.name == "窗").ToArray();
            Assert.IsTrue(windows.Any(w => w.bounds.min.z < table.min.z && table.max.z < w.bounds.max.z && Mathf.Abs(w.bounds.max.x - table.min.x) < 0.1f),
                "約會桌旁邊要有窗");

            // 她的位子是靠牆的卡座、玩家的是椅子；玩家往走道（右手邊）站起來
            Assert.AreEqual(S.BanquetteSeatHeight, her.SurfaceHeight, 1e-3f);
            Assert.AreEqual(S.ChairSeatHeight, player.SurfaceHeight, 1e-3f);
            Vector3 side = player.StandPosition - player.SitPosition;
            Assert.Greater(Vector3.Dot(side, player.RightDirection), 0.5f, "date_seat_player 的 standSideOffset 往右手邊（走道）");
            Assert.LessOrEqual(Vector3.Dot(side, player.FacingDirection), 0f, "不會往前站進桌子");
            Assert.IsTrue(_root.Walkable.Contains(player.StandPosition));
        }

        /// <summary>乘客系統把客人放進來時，約會那兩個位子一定留空（它們在 heroine_table 的 1.2 公尺內），其他 14 個都可以坐。</summary>
        [UnityTest]
        public IEnumerator OnlyTheDateSeats_AreKeptFreeOfBackgroundCustomers()
        {
            yield return null;
            Vector3 heroineTable = _root.FindSpawn(S.HeroineTableSpawnId).Position;
            SeatSpot[] reserved = Seats().Where(s => Vector3.Distance(s.SitPosition, heroineTable) < PassengerCrowd.HeroineClearance).ToArray();
            CollectionAssert.AreEquivalent(new[] { S.HeroineDateSeatName, S.PlayerDateSeatName }, reserved.Select(s => s.name));
            Assert.AreEqual(S.WaitingSpots.Length, _root.PassengerSpots.Count, "站著等餐的位置");
            foreach (PassengerSpot spot in _root.PassengerSpots)
            {
                Assert.AreEqual(PassengerPose.Stand, spot.Pose);
                Assert.GreaterOrEqual(Vector3.Distance(spot.Position, heroineTable), PassengerCrowd.HeroineClearance);
                Assert.Greater(Vector3.Dot(spot.Facing * Vector3.forward, Vector3.right), 0.99f, "等餐的客人面向吧台");
            }
        }

        // ---- 5. 每個座位 ----

        [UnityTest]
        public IEnumerator EverySeat_CanBeAimedAt_AndStandsUpIntoTheWalkableArea()
        {
            yield return null;
            SeatSpot[] seats = Seats();
            Assert.AreEqual(18, seats.Length, "16 個座位＋第 2 版的兩張吧台椅");
            Assert.That(seats.Length, Is.InRange(14, 20));
            HashSet<(int, int)> reachable = Flood(p => _root.Walkable.Contains(p), _root.FindSpawn(LocationRoot.DefaultSpawnId).Position);
            foreach (SeatSpot seat in seats)
            {
                string label = $"{seat.name} {seat.SitPosition:F2}";
                Assert.IsNotNull(seat.GetComponent<Collider>(), label + " 要有碰撞體");
                Assert.IsTrue(_root.Walkable.Contains(seat.StandPosition), label + $" 站起來的位置 {seat.StandPosition:F2} 不在可走範圍內");
                Assert.IsTrue(Reaches(p => _root.Walkable.Contains(p), reachable, seat.StandPosition), label + " 站起來之後走不回 start");
                Assert.IsTrue(LocationAudit.CanAimAt(_root.Walkable, seat), label + " 從可走範圍對不到準心");
                // 從 start 走得到的某個位置就對得到（不是只有被家具圍住的角落才對得到）
                Assert.IsTrue(AimableFrom(seat, reachable, p => true), label + " 從 start 走得到的位置都對不到準心");
                Assert.IsTrue(seat.CanSit(out string reason), label + " 不能坐：" + reason);
            }
            // 座位和規格一一對應
            foreach (S.Seat spec in S.Seats)
            {
                SeatSpot seat = seats.Single(s => Vector3.Distance(s.SitPosition, spec.SitPosition) < 0.01f);
                Assert.AreEqual(spec.Name, seat.name);
                Assert.Greater(Vector3.Dot(seat.FacingDirection, spec.Facing), 0.999f, spec.Name + " 的面向");
                Assert.Less(Vector3.Distance(seat.StandPosition, spec.StandPosition), 0.005f, spec.Name + " 站起來的位置和規格一樣");
                Assert.AreEqual(spec.SurfaceHeight, seat.SurfaceHeight, 1e-3f);
                Assert.Less(Vector3.Distance(seat.HipsPoint, spec.CushionCenter - spec.Facing * spec.HipsBackOffset), 0.005f, spec.Name + " 的臀部位置");
            }
        }

        // ---- 6. 「離開」 ----

        /// <summary>
        /// 流程會在 start 正後方 1.0 公尺、高 1.2 公尺放「離開」的按壓目標（1.4 × 2.4 × 0.4）。這裡照同樣的數字放一個：
        /// 從 start 準心對得到（2 公尺內）；從 date_seat_player 站起來的位置看過去沒有東西擋住（約會桌離門約 7 公尺，
        /// 桌面準心的距離只有 2 公尺，所以這裡檢查的是「視線沒有被擋住」，要走近才按得到）。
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
                Assert.IsTrue(Physics.Raycast(dateEye, direction, out RaycastHit hit, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                    "從約會桌往店門看，什麼都沒打到");
                Assert.AreSame(box, hit.collider, $"從約會桌站起來的位置看「離開」（偏 {offset} m），被 {hit.collider.name} 擋住");
                if (offset == 0f) Debug.Log($"咖啡廳：date_seat_player 站起來的位置到「離開」 {hit.distance:F2} m（準心 2 m，要走近才按得到）");
            }
            // 走到門前就按得到：主走道上一路都看得到它，站到 2 公尺內準心就對到
            Vector3 near = new Vector3(start.Position.x, 0f, 1.6f);
            Assert.IsTrue(_root.Walkable.Contains(near));
            Vector3 nearEye = near + Vector3.up * LocationAudit.EyeHeight;
            Assert.AreSame(exit, DesktopAim.FindTarget(new Ray(nearEye, (box.bounds.center - nearEye).normalized)));

            // 可走範圍不會讓鏡頭進到「離開」裡面；它也沒有蓋到任何座位或站著等餐的位置
            List<string> inside = LocationAudit.FindWalkableInsideSolids(_root, 0.05f, 10);
            Assert.IsEmpty(inside, Lines(inside));
            Bounds grown = box.bounds;
            grown.Expand(0.1f);
            foreach (SeatSpot seat in Seats())
                Assert.IsFalse(grown.Intersects(seat.GetComponent<Collider>().bounds), $"座位 {seat.SitPosition} 伸進「離開」的範圍");
            foreach (PassengerSpot spot in _root.PassengerSpots)
                Assert.IsFalse(grown.Contains(spot.Position + Vector3.up), "站著等餐的位置在「離開」的範圍裡");
            Object.Destroy(exit.gameObject);
        }

        // ---- 7. 座面高度、內容規則 ----

        [UnityTest]
        public IEnumerator SeatHeights_AreOrdinary_AndBanquetteFrontsAreClosed()
        {
            yield return null;
            foreach (SeatSpot seat in Seats())
            {
                if (seat.name == S.HeroineBarSeatName || seat.name == S.PlayerBarSeatName)
                {
                    // 唯一的例外：她的吧台座位和旁邊那一張（2026-12-09 量過、跑過低角度檢查；背景客人不會坐，見 CafeSpec.BarStoolSeatHeight）
                    Assert.AreEqual(S.BarStoolSeatHeight, seat.SurfaceHeight, 1e-3f, $"吧台椅 {seat.name} 的座面高");
                    continue;
                }
                Assert.That(seat.SurfaceHeight, Is.InRange(0.42f, 0.46f), $"座位 {seat.name} {seat.SitPosition:F2} 的座面高（一般座位不能是高腳椅）");
            }
            // 座面和電車長椅一樣高（0.46）：比它低的座位，穿裙子的乘客的 R16 低角度檢查沒過（2026-12-09，見 CafeSpec.BanquetteSeatHeight）
            Assert.AreEqual(TrainCarSpec.SeatSurfaceHeight, DateSeat(S.HeroineDateSeatName).SurfaceHeight, 1e-3f, "date_seat_heroine（卡座）的座面高");
            Assert.AreEqual(TrainCarSpec.SeatSurfaceHeight, DateSeat(S.PlayerDateSeatName).SurfaceHeight, 1e-3f, "date_seat_player（椅子）的座面高");

            // 卡座的前面是封住的：從座位前面貼著地板、在座墊底下的幾個高度往座位打線，都在前板的位置被擋住（底下不是空的）
            int banquettes = 0;
            foreach (S.Seat spec in S.Seats.Where(s => s.Kind == S.SeatKind.Banquette))
            {
                banquettes++;
                float frontEdge = spec.SeatDepth / 2f;
                foreach (float y in new[] { 0.03f, 0.15f, 0.30f })
                {
                    foreach (float sideways in new[] { -0.2f, 0f, 0.2f })
                    {
                        Vector3 origin = spec.Center + spec.Facing * (frontEdge + 0.04f) + spec.Right * sideways + Vector3.up * y;
                        Assert.IsTrue(Physics.Raycast(origin, -spec.Facing, out RaycastHit hit, 1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                            $"{spec.Name} {spec.Center:F2}：高 {y} m 的地方卡座底下是空的");
                        Assert.LessOrEqual(hit.distance, 0.05f, $"{spec.Name} {spec.Center:F2}：高 {y} m 的地方前板退得太裡面（{hit.distance:F3} m）");
                    }
                }
            }
            Assert.AreEqual(8, banquettes);
            Assert.AreEqual(S.SeatKind.Banquette, S.HeroineDateSeat.Kind, "她的位子是卡座");
        }

        static readonly string[] AlcoholWords =
        {
            "酒", "啤", "wine", "beer", "sake", "whisk", "alcohol", "liquor", "cocktail", "vodka", "brandy", "champagne", "bottle", "瓶", "高腳",
        };
        static readonly Regex BarWord = new Regex(@"(^|[^a-z])(bar|pub|izakaya)([^a-z]|$)", RegexOptions.IgnoreCase);

        [UnityTest]
        public IEnumerator Nothing_IsNamedAfterAlcohol_AndThereAreNoCamerasOrText()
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
                    Texture texture = material.mainTexture;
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
                    Assert.IsFalse(lower.Contains(word), $"「{name}」的名字跟酒有關（{word}）：咖啡廳不賣酒");
                Assert.IsFalse(BarWord.IsMatch(name), $"「{name}」的名字像酒吧");
            }
            // 沒有監視器、鏡子（鏡頭），也沒有任何文字元件
            Assert.IsEmpty(_root.GetComponentsInChildren<Camera>(true), "地點裡不能有鏡頭（監視器、鏡子）");
            foreach (Component c in _root.GetComponentsInChildren<Component>(true))
            {
                if (c == null) continue;
                string type = c.GetType().Name;
                Assert.IsFalse(type.Contains("Text") || type.Contains("TMP"), $"{c.name} 上有文字元件 {type}：咖啡廳裡不能有任何文字");
            }
        }

        // ---- 8. 釋放 ----

        /// <summary>
        /// 咖啡廳來回建、刪兩次（像換地點那樣），材質、貼圖、網格的數量不會增加：建的時候產生的東西，地點刪掉時都一起刪掉。
        /// 第一次建（SetUp）已經把只建一次的共用東西建好了。
        /// </summary>
        [UnityTest]
        public IEnumerator RebuildingTheCafeTwice_LeavesNoMaterialsTexturesOrMeshesBehind()
        {
            // 這個地點自己產生的東西都登記在 OwnedAssets：刪掉地點之後它們都不在了
            var owned = _root.GetComponentInChildren<ApartmentOwnedAssets>();
            Assert.IsNotNull(owned, "咖啡廳產生的材質、貼圖、網格要登記給 ApartmentOwnedAssets");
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
            Assert.Greater(mine.Count, 40);

            Object.Destroy(_root.gameObject);
            yield return null;
            yield return null;
            for (int i = 0; i < mine.Count; i++)
                Assert.IsTrue(mine[i] == null, $"{names[i]} 沒有跟著地點刪掉");

            int before = CountAssets();
            for (int i = 0; i < 2; i++)
            {
                LocationRoot root = LocationTestUtil.BuildStandalone<CafeLocation>(definition: _definition);
                yield return null;
                Assert.IsTrue(root.IsBuilt);
                Assert.Greater(CountAssets(), before, "建好的咖啡廳有自己的材質、貼圖、網格");
                Object.Destroy(root.gameObject);
                yield return null;
                yield return null;
            }
            int after = CountAssets();
            Assert.LessOrEqual(after, before, $"來回兩次之後，材質＋貼圖＋網格從 {before} 個變成 {after} 個：咖啡廳的東西沒有刪乾淨");
        }

        static int CountAssets()
        {
            return Resources.FindObjectsOfTypeAll<Material>().Length + Resources.FindObjectsOfTypeAll<Texture2D>().Length
                + Resources.FindObjectsOfTypeAll<Mesh>().Length;
        }

        // ---- 其他：她和客人在場時、家具的碰撞體、預算、吧台 ----

        /// <summary>
        /// 她站在 heroine_table（走路範圍半徑 0.6 m）、其他 14 個位子都坐了客人、吧台前站著兩個人的時候：
        /// 從 start 還走得到一個對得到 date_seat_player 準心的位置，坐得下、也站得起來；她坐到自己的位子之後也一樣。
        /// 用的是真的 SeatSpot.CanSit／CanLeave 和 PlayerSpace（走路範圍）。
        /// </summary>
        [UnityTest]
        public IEnumerator WithTheHeroineAtTheTable_AndEveryOtherSeatTaken_ThePlayerCanStillReachSitAndLeaveHisSeat()
        {
            yield return null;
            SeatSpot her = DateSeat(S.HeroineDateSeatName);
            SeatSpot player = DateSeat(S.PlayerDateSeatName);
            LocationSpawnPoint start = _root.FindSpawn(LocationRoot.DefaultSpawnId);
            LocationSpawnPoint heroineTable = _root.FindSpawn(S.HeroineTableSpawnId);

            // 背景客人：每個非約會的座位一個坐著的（膠囊＋臀部到膝蓋的走路範圍），每個等餐的位置一個站著的
            foreach (SeatSpot seat in Seats())
            {
                if (seat == her || seat == player) continue;
                SeatedPerson<PassengerPresence>("【自動測試】坐著的客人", seat);
            }
            foreach (PassengerSpot spot in _root.PassengerSpots) StandingPerson<PassengerPresence>("【自動測試】站著的客人", spot.Position);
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

            // 她坐到自己的位子上（走路範圍變成臀部到膝蓋的膠囊）
            Object.DestroyImmediate(heroine.gameObject);
            SeatedPerson<CharacterPresence>("【自動測試】她", her);
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();
            reachable = Flood(canStand, start.Position);
            Assert.IsTrue(canStand(heroineTable.Position), "她坐下之後，heroine_table 那個位置空出來了");
            Assert.IsTrue(AimableFrom(player, reachable, canStand), "她坐著時對不到 date_seat_player 的準心");
            Assert.IsTrue(player.CanSit(out whyNot), "她坐著時不能坐 date_seat_player：" + whyNot);
            Assert.IsTrue(player.CanLeave(out whyNot), "她坐著時從 date_seat_player 站不起來：" + whyNot);
            // 坐著的眼睛高度看對面的她：中間沒有東西擋住（吊燈、桌上的東西都沒有碰撞體）
            Vector3 seatedEye = player.SitPosition + Vector3.up * FirstPersonController.SeatedEyeHeight;
            Vector3 herFace = her.HipsPoint;
            herFace.y = 1.0f;
            Assert.IsTrue(Physics.Linecast(seatedEye, herFace, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), "對面沒有人");
            Assert.IsNotNull(hit.collider.GetComponentInParent<CharacterPresence>(), $"從 date_seat_player 坐著看對面，被 {hit.collider.name} 擋住");
        }

        [UnityTest]
        public IEnumerator Furniture_HasSolidCollidersMatchingTheFootprints()
        {
            yield return null;
            Collider[] colliders = _root.GetComponentsInChildren<Collider>();
            var chairs = new HashSet<string>(S.Tables.Select(t => t.ChairFootprint.Name));
            foreach (S.Footprint f in S.Furniture)
            {
                if (chairs.Contains(f.Name)) continue; // 椅子的碰撞體是座面（SeatSpot）和椅背，下面另外檢查
                Collider c = colliders.SingleOrDefault(x => x.name == f.Name);
                Assert.IsNotNull(c, $"{f.Name} 要有一個碰撞體（不然「家具不在可走範圍裡」的檢查就沒有意義）");
                Bounds b = c.bounds;
                Assert.AreEqual(f.XMin, b.min.x, 0.01f, f.Name);
                Assert.AreEqual(f.XMax, b.max.x, 0.01f, f.Name);
                Assert.AreEqual(f.ZMin, b.min.z, 0.01f, f.Name);
                Assert.AreEqual(f.ZMax, b.max.z, 0.01f, f.Name);
                Assert.Greater(b.max.y, 0.2f, $"{f.Name} 高過 0.2 m（共通檢查才會把它當成實心的東西）");
            }
            // 卡座的靠背到 0.90；椅子的座面和椅背都在椅子的佔地裡
            foreach (S.Footprint banquette in new[] { S.WestBanquette, S.EastBanquette, S.DateBanquette })
            {
                Collider back = colliders.Single(x => x.name == CafeFurniture.BanquetteBackName(banquette));
                Assert.AreEqual(S.BanquetteBackTop, back.bounds.max.y, 0.01f, banquette.Name + " 的靠背");
            }
            Collider[] chairBacks = colliders.Where(x => x.name == "椅背" || x.name == "約會桌的椅背").ToArray();
            Assert.AreEqual(S.Tables.Length, chairBacks.Length, "每張椅子一個椅背的碰撞體");
            foreach (S.TableSet t in S.Tables)
            {
                S.Footprint chair = t.ChairFootprint;
                Bounds area = new Bounds(new Vector3((chair.XMin + chair.XMax) / 2f, 0.5f, (chair.ZMin + chair.ZMax) / 2f), new Vector3(chair.SizeX + 0.02f, 2f, chair.SizeZ + 0.02f));
                Collider back = chairBacks.Single(c => area.Contains(c.bounds.center));
                Assert.IsTrue(area.Contains(back.bounds.min) && area.Contains(back.bounds.max), $"{chair.Name} 的椅背超出椅子的佔地");
                Assert.AreEqual(S.ChairBackTop, back.bounds.max.y, 0.02f);
                SeatSpot seat = Seats().Single(s => Vector3.Distance(s.SitPosition, t.ChairSeatCenter) < 0.01f);
                Bounds cushion = seat.GetComponent<Collider>().bounds;
                Assert.IsTrue(area.Contains(cushion.min) && area.Contains(cushion.max), $"{chair.Name} 的座面超出椅子的佔地");
            }
        }

        [UnityTest]
        public IEnumerator Budget_TwoShadowLights_FewRealtimeLights_AndCollidersOnlyOnSolidsOrInteractables()
        {
            yield return null;
            Light[] lights = _root.GetComponentsInChildren<Light>(true);
            Light[] shadowed = lights.Where(l => l.shadows != LightShadows.None).ToArray();
            CollectionAssert.AreEquivalent(new[] { CafeLocation.MainLightName, CafeLocation.CounterLightName }, shadowed.Select(l => l.name),
                "會投影子的即時燈只有兩盞");
            Assert.LessOrEqual(lights.Length, 14, "即時燈最多 14 盞（其他靠發光材質）");
            Assert.AreEqual(S.Tables.Length, lights.Count(l => l.name == CafeLocation.PendantLightName), "每張桌子上方一盞吊燈的光");
            Transform street = _root.transform.Find(CafeLocation.ExteriorGroupName);
            foreach (Light light in lights)
            {
                if (light.transform.IsChildOf(street)) continue; // 窗外的路燈是冷白色
                Assert.Greater(light.color.r, light.color.b, $"{light.name}：室內是暖色的燈");
            }

            // 碰撞體只有兩種：可以互動的東西，或 Solids 底下的實心物件（裝飾品沒有碰撞體，才不會擋住準心）
            foreach (Collider c in _root.GetComponentsInChildren<Collider>())
            {
                bool interactable = c.GetComponentInParent<IInteractable>() != null;
                bool solid = c.transform.parent != null && c.transform.parent.name == CafeLocation.SolidsGroupName;
                // 咖啡吧台的器材自己有實心的機身（擋準心用），掛在吧台底下
                bool barSolid = c.GetComponentInParent<Homebound.Runtime.Barista.BarStation>() != null && c.name.EndsWith("（實心）");
                Assert.IsTrue(interactable || solid || barSolid, $"{c.name} 的碰撞體不是互動物件也不是實心物件");
            }
            Assert.AreEqual(1, _root.GetComponentsInChildren<ReflectionProbe>().Length, "一個反射探針");
            int renderers = _root.GetComponentsInChildren<MeshRenderer>().Length;
            Debug.Log($"咖啡廳：即時燈 {lights.Length} 盞（投影子 {shadowed.Length} 盞）、MeshRenderer {renderers} 個、碰撞體 {_root.GetComponentsInChildren<Collider>().Length} 個");
            // 第 2 版多了咖啡吧台：器材、工具、顯示器都是獨立的物件（要能拿、能轉）。方塊版的外觀大約 90 個；精修版合併之後要再壓低
            // 吧台第二輪 B 段：奶缸、牛奶瓶、蒸氣閥、冰箱門、濕毛巾、量匙、攪拌匙是拿得起來、會動的東西（不能併進大網格）：上限 170 → 190（說明書第 3 節）
            Assert.LessOrEqual(renderers, 190, "繪製的物件太多（裝飾零件要依材質合併）");
        }

        [UnityTest]
        public IEnumerator EverythingInside_IsInsideTheRoom_AndTheStreetIsOutside()
        {
            yield return null;
            Bounds interior = S.InteriorBounds;
            Bounds envelope = interior;
            envelope.Expand(new Vector3(2f * S.OuterWallThickness, 0.25f, 2f * S.OuterWallThickness) + Vector3.one * 0.02f);
            interior.Expand(0.02f);

            foreach (Collider c in _root.GetComponentsInChildren<Collider>())
                Assert.IsTrue(Inside(envelope, c.bounds), $"{c.name} 的碰撞體 {c.bounds} 超出店面（含牆）");
            foreach (S.Footprint f in S.Furniture)
                Assert.IsTrue(Inside(interior, new Bounds(f.Center, f.Size)), $"{f.Name} 在店裡");
            foreach (SeatSpot seat in Seats()) Assert.IsTrue(interior.Contains(seat.transform.position), $"{seat.name} 在店裡");
            foreach (LocationSpawnPoint spawn in _root.Spawns)
                Assert.IsTrue(interior.Contains(spawn.Position + Vector3.up * 0.01f), $"出生點 {spawn.Id} 在店裡");
            foreach (PassengerSpot spot in _root.PassengerSpots) Assert.IsTrue(interior.Contains(spot.Position + Vector3.up * 0.01f));

            Transform inside = _root.transform.Find(CafeLocation.InteriorGroupName);
            Transform outside = _root.transform.Find(CafeLocation.ExteriorGroupName);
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
        }

        /// <summary>
        /// 吧台（交辦指定）：檯面高 0.90、深至少 0.70、總長至少 3.0；吧台後面的工作走道淨寬至少 0.9，地板是平的、沒有任何東西擋住。
        /// 這一版從客席走不進去。
        /// </summary>
        [UnityTest]
        public IEnumerator Counter_TopIsAsRequested_AndTheWorkAisleBehindItIsClear()
        {
            yield return null;
            Collider[] colliders = _root.GetComponentsInChildren<Collider>();
            Collider west = colliders.Single(c => c.name == S.CounterWest.Name);
            Collider south = colliders.Single(c => c.name == S.CounterSouth.Name);
            Assert.AreEqual(0.90f, west.bounds.max.y, 0.011f, "吧台西段的檯面高");
            Assert.AreEqual(0.90f, south.bounds.max.y, 0.011f, "吧台南段的檯面高");
            Assert.GreaterOrEqual(west.bounds.size.x, 0.70f - 1e-3f, "吧台西段的檯面深");
            Assert.GreaterOrEqual(south.bounds.size.z, 0.70f - 1e-3f, "吧台南段的檯面深");
            float length = west.bounds.size.z + south.bounds.size.x;
            Assert.GreaterOrEqual(length, 3.0f, $"檯面總長 {length:F2} m");
            Debug.Log($"咖啡廳的吧台：檯面長 {length:F2} m（西段 {west.bounds.size.z:F2}＋南段 {south.bounds.size.x:F2}）、深 {west.bounds.size.x:F2} m、高 {west.bounds.max.y:F2} m；"
                + $"吧台後面的工作走道淨寬 {S.CounterWorkArea.width:F2} m、長 {S.CounterWorkArea.height:F2} m");

            // 工作走道：從地板上 2 公分到 2 公尺高，整塊範圍裡沒有任何碰撞體（往內縮 1 公分，不算貼著它的吧台和後櫃）
            Rect work = S.CounterWorkArea;
            Assert.GreaterOrEqual(work.width, 0.90f - 1e-4f);
            var center = new Vector3(work.center.x, 1.01f, work.center.y);
            var half = new Vector3(work.width / 2f - 0.01f, 0.99f, work.height / 2f - 0.01f);
            Collider[] blocking = Physics.OverlapBox(center, half, Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            // 咖啡吧台上的東西（沖煮把手的握柄）會伸出檯面邊緣幾公分，那是正常的；但不能伸出超過 12 公分，也不能有東西立在地上
            foreach (Collider c in blocking)
            {
                Assert.IsNotNull(c.GetComponentInParent<Homebound.Runtime.Barista.BarStation>(), $"吧台後面的工作走道上有東西：{c.name}");
                // 吧台第二輪 B 段：後櫃的牛奶冰箱門（和把手）貼在後櫃的正面，一樣不能伸出超過 12 公分、不能立在地上
                if (OnTheBackCounter(c.transform))
                {
                    Assert.GreaterOrEqual(c.bounds.min.x, work.xMax - 0.12f, $"{c.name}（後櫃）伸進工作走道太多");
                    Assert.GreaterOrEqual(c.bounds.min.y, 0.05f, $"{c.name}（後櫃）立在走道上？");
                    continue;
                }
                Assert.LessOrEqual(c.bounds.max.x, work.xMin + 0.12f, $"{c.name} 伸進工作走道太多");
                Assert.GreaterOrEqual(c.bounds.min.y, S.CounterHeight - 0.05f, $"{c.name} 比檯面低（立在走道上？）");
            }
            // 外觀也不伸進去（合併的網格是整間店一個，所以用地板上方的幾條線檢查有沒有碰撞體以外的東西是做不到的；這裡只確認地板是平的）
            Assert.IsTrue(Physics.Raycast(center, Vector3.down, out RaycastHit floor, 2f), "工作走道底下沒有地板");
            Assert.AreEqual(0f, floor.point.y, 1e-3f, "工作走道的地板是平的（y = 0）");
            Assert.AreEqual("地板", floor.collider.name);

            // 進吧台的通道現在被矮門擋住；吧台裡面不在可走範圍內
            Collider gate = colliders.Single(c => c.name == S.StaffGate.Name);
            Rect entry = S.CounterEntry;
            Assert.IsTrue(gate.bounds.Intersects(new Bounds(new Vector3(entry.center.x, 0.5f, entry.center.y), new Vector3(entry.width, 1f, entry.height))));
            HashSet<(int, int)> reachable = Flood(p => _root.Walkable.Contains(p), _root.FindSpawn(LocationRoot.DefaultSpawnId).Position);
            foreach ((int x, int z) in reachable)
            {
                Vector3 p = Point((x, z));
                Assert.IsFalse(work.Contains(new Vector2(p.x, p.z)), $"從客席走得進吧台（{p}）");
            }
        }

        /// <summary>從店門進來一眼看得到約會那一桌：站在 start 的眼睛到桌面、到她坐著的臉的位置，中間沒有實心的東西擋住。</summary>
        [UnityTest]
        public IEnumerator DateTable_IsInPlainSightFromTheDoor()
        {
            yield return null;
            LocationSpawnPoint start = _root.FindSpawn(LocationRoot.DefaultSpawnId);
            Vector3 eye = start.Position + Vector3.up * LocationAudit.EyeHeight;
            Collider table = _root.GetComponentsInChildren<Collider>().Single(c => c.name == S.DateTable.TableFootprint.Name);
            Vector3 tableTop = new Vector3(table.bounds.center.x, table.bounds.max.y + 0.03f, table.bounds.center.z);
            SeatSpot her = DateSeat(S.HeroineDateSeatName);
            Vector3 herFace = her.HipsPoint;
            herFace.y = 1.15f;
            foreach (Vector3 target in new[] { tableTop, herFace })
            {
                bool blocked = Physics.Linecast(eye, target, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                Assert.IsFalse(blocked, $"從 start 看約會桌的 {target}，被 {(blocked ? hit.collider.name : "")} 擋住");
            }
            // 在 start 面向的方向左右 45 度之內（不用轉頭）
            Vector3 toTable = tableTop - eye;
            toTable.y = 0f;
            float angle = Vector3.Angle(start.Facing * Vector3.forward, toTable);
            Debug.Log($"咖啡廳：從 start 看約會桌，偏左 {angle:F1} 度、距離 {toTable.magnitude:F2} m");
            Assert.Less(angle, 40f, "約會桌在 start 的視野裡");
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

        /// <summary>
        /// 從走得到的格點裡（座位周圍 1.5 公尺內、每 10 公分一點），有沒有一個位置站著看過去準心對得到這個座位
        /// （判斷方式和桌面準心一樣，最遠 2 公尺）。
        /// </summary>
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

        /// <summary>沿著路線一小步一小步走（每步 5 公分，經過可走範圍的 Clamp，和玩家移動一樣），每個轉角都要走到。</summary>
        static Vector3 Walk(IWalkableArea area, IReadOnlyList<Vector3> waypoints)
        {
            Vector3 p = waypoints[0];
            Assert.IsTrue(area.Contains(p), $"起點 {p} 不在可走範圍內");
            for (int i = 1; i < waypoints.Count; i++)
            {
                Vector3 target = waypoints[i];
                for (int guard = 0; guard < 2000 && (target - p).sqrMagnitude > 1e-6f; guard++)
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
