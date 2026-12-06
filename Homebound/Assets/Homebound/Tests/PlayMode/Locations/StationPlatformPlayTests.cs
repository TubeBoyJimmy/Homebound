using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Homebound.Interaction;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Player;
using S = Homebound.Runtime.Locations.StationPlatformSpec;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 月台（M5，地點 station_platform）建出來之後：通過地點的共通檢查；可走範圍離月台邊緣夠遠、不含樓梯口；
    /// 每個座位都能用；from_train 在月台邊緣附近；鋼軌在月台面下 1 公尺以下；自動販賣機的按鈕對得到準心；
    /// 從 start 一步一步走得到每個出生點，而且乘客和女主角站好位置之後也不會擋住通道。
    /// 電扶梯：踏板和扶手帶以每秒 0.5 公尺同方向移動（上行、改成下行時反過來），繞回去的地方藏在乘降板底下，
    /// 每幀不配置記憶體，網格和扶手材質跟著地點刪掉。
    /// </summary>
    public class StationPlatformPlayTests
    {
        const string DefinitionPath = "Assets/Homebound/Content/Locations/StationPlatform/StationPlatform.asset";

        LocationRoot _root;
        LocationDefinition _definition;

        [UnitySetUp]
        public IEnumerator BuildPlatform()
        {
            var definition = LocationTestUtil.LoadAsset<LocationDefinition>(DefinitionPath);
            Assert.IsNotNull(definition, "找不到月台的定義檔 " + DefinitionPath);
            _definition = definition;
            LocationTestUtil.ClearScene(); // 前一個測試留下的 Boot 場景（玩家、女主角）不能干擾檢查
            _root = LocationTestUtil.BuildStandalone<StationPlatformLocation>(definition: definition);
            yield return null;
            // 等一次物理更新，讓剛產生的碰撞體可以被射線打到
            yield return new WaitForFixedUpdate();
        }

        [TearDown]
        public void TearDown()
        {
            LocationTestUtil.DestroyAllLocations();
        }

        [UnityTest]
        public IEnumerator PassesTheLocationAudit_AndTheWalkableAreaDoesNotCutThroughSolids()
        {
            yield return null;
            Assert.AreEqual("station_platform", _root.Id);
            Assert.AreSame(_root, LocationRoot.Current);
            CollectionAssert.IsEmpty(LocationAudit.Check(_root));
            CollectionAssert.IsEmpty(LocationAudit.FindWalkableInsideSolids(_root));
        }

        [UnityTest]
        public IEnumerator WalkableArea_IsNeverCloserThanTheMarginToEitherPlatformEdge()
        {
            yield return null;
            IWalkableArea area = _root.Walkable;
            int inside = 0;
            for (float x = -6f; x <= 6f; x += 0.05f)
            {
                for (float z = -45f; z <= 45f; z += 0.5f)
                {
                    var p = new Vector3(x, 0f, z);
                    if (!area.Contains(p)) continue;
                    inside++;
                    Assert.GreaterOrEqual(S.PlatformHalfWidth - Mathf.Abs(x), S.EdgeMargin - 1e-3f, $"可走範圍的 {p} 離月台邊緣太近");
                }
            }
            Assert.Greater(inside, 5000, "取樣點大部分要在可走範圍內");

            // 一直往軌道走：停在離邊緣 EdgeMargin 的地方
            foreach (int side in new[] { -1, 1 })
            {
                var p = new Vector3(side * 3.5f, 0f, -30f);
                for (int i = 0; i < 60; i++) p = area.Clamp(p, p + new Vector3(side * 0.05f, 0f, 0.01f));
                Assert.AreEqual(S.WalkableHalfWidth, Mathf.Abs(p.x), 1e-3f, "走到月台邊緣前就停下來");
            }
        }

        [UnityTest]
        public IEnumerator EveryBenchSeat_IsUsable_FacingTheTracks()
        {
            yield return null;
            SeatSpot[] seats = _root.GetComponentsInChildren<SeatSpot>();
            Assert.AreEqual(S.Benches.Length * S.SeatsPerBench, seats.Length, "三張長椅、每張 4 個座位");
            foreach (SeatSpot seat in seats)
            {
                Assert.IsTrue(_root.Walkable.Contains(seat.StandPosition), $"座位 {seat.SeatCenter} 站起來的位置 {seat.StandPosition} 不在可走範圍內");
                Assert.AreEqual(S.SeatSurfaceHeight, seat.SurfaceHeight, 0.005f, "座面高度和車廂一樣");
                Assert.Greater(Mathf.Abs(seat.FacingDirection.x), 0.99f, "長椅面向軌道");
                Vector3 eye = seat.StandPosition + Vector3.up * LocationAudit.EyeHeight;
                IInteractable aimed = DesktopAim.FindTarget(new Ray(eye, (seat.SeatCenter - eye).normalized));
                Assert.AreSame(seat, aimed, $"站在 {seat.StandPosition} 看座位 {seat.SeatCenter}，準心被別的東西擋住：{aimed?.InteractableName}");
            }
        }

        [UnityTest]
        public IEnumerator StairOpening_IsNotWalkable_YouStopAtTheFootOfTheStairs()
        {
            yield return null;
            IWalkableArea area = _root.Walkable;
            for (float z = S.StairFootZ; z <= S.ShaftEndZ; z += 0.25f)
                foreach (float x in new[] { S.StairCenterX, 0f, S.EscalatorCenterX, -S.ShaftHalfWidth + 0.1f, S.ShaftHalfWidth - 0.1f })
                    Assert.IsFalse(area.Contains(new Vector3(x, 0f, z)), $"樓梯井裡的 ({x}, {z}) 不能走");

            Vector3 p = _root.FindSpawn(LocationRoot.DefaultSpawnId).Position;
            for (int i = 0; i < 100; i++) p = area.Clamp(p, p + new Vector3(0f, 0f, 0.05f));
            Assert.LessOrEqual(p.z, S.StairFootZ - S.WallMargin + 1e-3f, "從 start 往樓梯走，停在樓梯口");
            Assert.Greater(p.z, S.StairFootZ - S.WallMargin - 0.05f, "可以走到樓梯口");
        }

        [UnityTest]
        public IEnumerator FromTrain_IsWithinOneAndAHalfMetersOfTheEdge_FacingAwayFromTheTrack()
        {
            yield return null;
            LocationSpawnPoint spawn = _root.FindSpawn(S.FromTrainSpawnId);
            Assert.IsNotNull(spawn, "要有 from_train 出生點");
            Vector3 p = spawn.Position;
            Assert.LessOrEqual(S.PlatformHalfWidth - Mathf.Abs(p.x), 1.5f, "from_train 離月台邊緣 1.5 公尺以內");
            Assert.IsTrue(_root.Walkable.Contains(p));
            Vector3 facing = spawn.Facing * Vector3.forward;
            Assert.Less(facing.x * Mathf.Sign(p.x), -0.99f, "下車後背對軌道");
        }

        [UnityTest]
        public IEnumerator Rails_AreBelowMinusOneMeter_OnBothTracks()
        {
            yield return null;
            Transform rails = _root.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Rails");
            Assert.IsNotNull(rails, "找不到鋼軌（Rails）");
            Renderer[] renderers = rails.GetComponentsInChildren<Renderer>();
            Assert.IsNotEmpty(renderers);
            var all = new Bounds();
            for (int i = 0; i < renderers.Length; i++)
            {
                Assert.Less(renderers[i].bounds.max.y, -1.0f, $"{renderers[i].name} 的頂端要在 y = -1.0 以下");
                if (i == 0) all = renderers[i].bounds;
                else all.Encapsulate(renderers[i].bounds);
            }
            Assert.AreEqual(S.RailTopY, all.max.y, 0.005f, "軌面在月台面下 1.1 公尺");
            Assert.Less(all.min.x, -S.TrackCenterX, "1 號線有鋼軌");
            Assert.Greater(all.max.x, S.TrackCenterX, "2 號線有鋼軌");
        }

        [UnityTest]
        public IEnumerator VendingMachineButton_CanBeAimedAt()
        {
            yield return null;
            PressButton[] buttons = _root.GetComponentsInChildren<PressButton>().Where(b => b.InteractableName == PlatformFurniture.VendingButtonName).ToArray();
            Assert.AreEqual(1, buttons.Length, "一台自動販賣機（PressButton「自動販賣機」）");
            PressButton button = buttons[0];
            Assert.IsTrue(LocationAudit.CanAimAt(_root.Walkable, button), "從走得到的地方要對得到自動販賣機");

            // 站在販賣機正前方 0.8 公尺看按鈕
            Vector3 c = button.GetComponent<Collider>().bounds.center;
            var stand = new Vector3(c.x + S.VendingMachine.Facing * 0.8f, 0f, c.z);
            Assert.IsTrue(_root.Walkable.Contains(stand), $"販賣機前面 {stand} 要能站");
            Vector3 eye = stand + Vector3.up * LocationAudit.EyeHeight;
            IInteractable aimed = DesktopAim.FindTarget(new Ray(eye, (c - eye).normalized));
            Assert.AreSame(button, aimed, $"準心被別的東西擋住：{aimed?.InteractableName}");
        }

        [UnityTest]
        public IEnumerator EverySpawn_IsReachableFromStart_StepByStep()
        {
            yield return null;
            var area = (RectWalkableArea)_root.Walkable;
            Vector3 start = _root.FindSpawn(LocationRoot.DefaultSpawnId).Position;
            var targets = _root.Spawns.Where(s => s.Id != LocationRoot.DefaultSpawnId).Select(s => (s.Id, s.Position)).ToList();
            Assert.GreaterOrEqual(targets.Count, 2, "除了 start 還有 from_train 和 heroine_wait");
            targets.AddRange(ExtraTargets());
            AssertReachable(area, start, targets);
        }

        [UnityTest]
        public IEnumerator PassengersAndHeroine_DoNotBlockTheWalkway()
        {
            yield return null;
            Assert.Greater(_root.PassengerSpots.Count, 8, "幾個門位各兩人，加上樓梯附近");
            Assert.IsTrue(_root.PassengerSpots.All(p => p.Pose == PassengerPose.Stand), "月台上的乘客都站著");
            var area = Clone((RectWalkableArea)_root.Walkable);
            const float passengerKeepOut = 0.35f;
            foreach (PassengerSpot spot in _root.PassengerSpots) area.BlockCircle(spot.Position, passengerKeepOut);
            LocationSpawnPoint heroine = _root.FindSpawn(S.HeroineWaitSpawnId);
            area.BlockCircle(heroine.Position, CharacterPresence.DefaultKeepOutRadius);

            Vector3 start = _root.FindSpawn(LocationRoot.DefaultSpawnId).Position;
            Assert.IsTrue(area.Contains(start), "乘客不能擋住 start");
            var targets = new List<(string, Vector3)> { (S.FromTrainSpawnId, _root.FindSpawn(S.FromTrainSpawnId).Position) };
            targets.AddRange(ExtraTargets());
            foreach (SeatSpot seat in _root.GetComponentsInChildren<SeatSpot>()) targets.Add(("座位前 " + seat.SeatCenter, seat.StandPosition));
            Vector3 vending = S.VendingMachine.Center(0f) + new Vector3(S.VendingMachine.Facing * (S.VendingMachine.Depth / 2f + 0.6f), 0f, 0f);
            targets.Add(("自動販賣機前", vending));
            AssertReachable(area, start, targets);
        }

        [UnityTest]
        public IEnumerator HeroineWait_IsAtABoardingPositionNearAColumn_AwayFromStartAndFromTrain()
        {
            yield return null;
            Vector3 heroine = _root.FindSpawn(S.HeroineWaitSpawnId).Position;
            Assert.GreaterOrEqual(Vector3.Distance(heroine, _root.FindSpawn(LocationRoot.DefaultSpawnId).Position), 1.5f);
            Assert.GreaterOrEqual(Vector3.Distance(heroine, _root.FindSpawn(S.FromTrainSpawnId).Position), 1.5f);
            Assert.Less(Mathf.Abs(heroine.x), S.WalkableHalfWidth, "她站在月台上、警示磚內側");
            float nearestColumn = _root.GetComponentsInChildren<Collider>().Where(c => c.name == "Column")
                .Min(c => Vector2.Distance(new Vector2(c.bounds.center.x, c.bounds.center.z), new Vector2(heroine.x, heroine.z)));
            Assert.LessOrEqual(nearestColumn, 1.5f, "她靠著柱子等車");
            Assert.IsTrue(S.BoardingDoorZs().Any(z => Mathf.Abs(z - heroine.z) < 1.0f), "她站在門位");
        }

        [UnityTest]
        public IEnumerator Budget_RealtimeLightsAndColliders()
        {
            yield return null;
            Light[] lights = _root.GetComponentsInChildren<Light>();
            Assert.LessOrEqual(lights.Length, 16, "即時燈最多 16 盞（亮的地方大多靠發光材質）");
            // 碰撞體只有兩種：可以互動的東西，或 Solids 底下的實心物件（裝飾品沒有碰撞體，才不會擋住準心）
            foreach (Collider c in _root.GetComponentsInChildren<Collider>())
            {
                bool interactable = c.GetComponentInParent<IInteractable>() != null;
                bool solid = c.transform.parent != null && c.transform.parent.name == "Solids";
                Assert.IsTrue(interactable || solid, $"{c.name} 的碰撞體不是互動物件也不是實心物件");
            }
        }

        // ---- 手扶梯 ----

        StationEscalator FindEscalator()
        {
            StationEscalator escalator = _root.GetComponentInChildren<StationEscalator>();
            Assert.IsNotNull(escalator, "月台要有一台會動的電扶梯（StationEscalator）");
            return escalator;
        }

        /// <summary>現在在斜段中間（再走 1 公尺以上都還在斜段上）的一階。</summary>
        static int StepOnTheIncline(StationEscalator escalator)
        {
            EscalatorPath path = escalator.Path;
            for (int i = 0; i < escalator.StepCount; i++)
            {
                float s = escalator.StepDistance(i);
                if (s > path.InclineStart + 1.5f && s < path.UpperArcStart - 1.5f) return i;
            }
            Assert.Fail("斜段上找不到踏板");
            return -1;
        }

        /// <summary>扶手貼圖從 before 到 after 的位移換算成花紋往上（u 增加的方向）走了幾公尺。</summary>
        static float HandrailPatternMoved(StationEscalator escalator, float before, float after)
        {
            return (Mathf.Repeat(before - after + 0.5f, 1f) - 0.5f) * escalator.HandrailPeriod;
        }

        [UnityTest]
        public IEnumerator Escalator_StepsAndHandrailMoveUpTogether_AtHalfAMeterPerSecond()
        {
            yield return null;
            StationEscalator escalator = FindEscalator();
            Assert.AreEqual(StationEscalator.Travel.Up, escalator.Direction, "樓梯井裡的電扶梯是上行");
            Assert.AreEqual(S.EscalatorSpeed, escalator.Speed, 1e-5f, "每分鐘 30 公尺");
            Assert.AreEqual(S.EscalatorStepCount(escalator.Path), escalator.StepCount);
            Assert.IsNotNull(escalator.HandrailMaterial, "扶手帶有自己的材質（要捲動）");
            MeshRenderer[] belts = escalator.GetComponentsInChildren<MeshRenderer>().Where(r => r.sharedMaterial == escalator.HandrailMaterial).ToArray();
            Assert.AreEqual(2, belts.Length, "兩側各一條扶手帶");
            foreach (MeshRenderer belt in belts)
            {
                // 扶手帶網格的 u 從下端往上端增加：貼圖位移減少時花紋往上走
                Mesh mesh = belt.GetComponent<MeshFilter>().sharedMesh;
                Vector3[] vertices = mesh.vertices;
                Vector2[] uv = mesh.uv;
                int lowest = 0, highest = 0;
                for (int i = 1; i < vertices.Length; i++)
                {
                    if (vertices[i].z < vertices[lowest].z) lowest = i;
                    if (vertices[i].z > vertices[highest].z) highest = i;
                }
                Assert.Greater(uv[highest].x, uv[lowest].x + 10f, $"{belt.name} 的 u 要從下端往上端增加（公尺）");
            }

            int k = StepOnTheIncline(escalator);
            Transform step = escalator.Step(k);
            Vector3 p0 = step.position;
            double travelled0 = escalator.Travelled;
            float offset0 = escalator.HandrailOffset;
            float t0 = Time.time;
            while (Time.time - t0 < 0.5f) yield return null;
            float expected = S.EscalatorSpeed * (Time.time - t0);
            Vector3 p1 = step.position;

            Assert.AreEqual(expected, (float)(escalator.Travelled - travelled0), 2e-3f, "沿路線走了 速度 × 經過的時間");
            Assert.AreEqual(expected, Vector3.Distance(p0, p1), 2e-3f, "斜段上的這一階移動了同樣的距離");
            Assert.Greater(p1.y, p0.y, "往上");
            Assert.AreEqual(Mathf.Tan(S.EscalatorAngle * Mathf.Deg2Rad), (p1.y - p0.y) / (p1.z - p0.z), 1e-2f, "沿 30 度的斜面");
            Assert.AreEqual(p0.x, p1.x, 1e-5f, "不會往旁邊偏");
            Assert.AreEqual(expected, HandrailPatternMoved(escalator, offset0, escalator.HandrailOffset), 2e-3f, "扶手帶和踏板同方向、同速度");
            Assert.AreEqual(escalator.HandrailOffset, escalator.HandrailMaterial.GetTextureOffset("_BaseMap").x, 1e-6f, "材質上的貼圖位移有跟著更新");
        }

        [UnityTest]
        public IEnumerator Escalator_SwitchedToDown_StepsAndHandrailRunTheOtherWay()
        {
            yield return null;
            StationEscalator escalator = FindEscalator();
            escalator.Direction = StationEscalator.Travel.Down;
            int k = StepOnTheIncline(escalator);
            Transform step = escalator.Step(k);
            Vector3 p0 = step.position;
            double travelled0 = escalator.Travelled;
            float offset0 = escalator.HandrailOffset;
            float t0 = Time.time;
            while (Time.time - t0 < 0.5f) yield return null;
            float expected = S.EscalatorSpeed * (Time.time - t0);
            Vector3 p1 = step.position;

            Assert.AreEqual(-expected, (float)(escalator.Travelled - travelled0), 2e-3f, "下行：沿路線往回走");
            Assert.Less(p1.y, p0.y, "下行：往下");
            Assert.Less(p1.z, p0.z, "下行：往樓梯口");
            Assert.AreEqual(expected, Vector3.Distance(p0, p1), 2e-3f, "下行也是每秒 0.5 公尺");
            Assert.AreEqual(-expected, HandrailPatternMoved(escalator, offset0, escalator.HandrailOffset), 2e-3f, "扶手帶也往下走");
        }

        [UnityTest]
        public IEnumerator Escalator_StepsDisappearUnderTheUpperCombPlate_AndComeBackUnderTheLowerOne()
        {
            yield return null;
            StationEscalator escalator = FindEscalator();
            escalator.enabled = false; // 自己一步一步推（每步 2.5 公分）
            Renderer[] renderers = Enumerable.Range(0, escalator.StepCount).Select(i => escalator.Step(i).GetComponent<Renderer>()).ToArray();
            float lowest = escalator.Path.StartZ;
            bool hidden = false, back = false;
            for (int n = 0; n < 2000 && !back; n++)
            {
                escalator.Advance(0.05f);
                for (int i = 0; i < escalator.StepCount; i++)
                {
                    Assert.AreEqual(escalator.IsStepShown(i), renderers[i].enabled, $"第 {i} 階的 renderer");
                    if (!renderers[i].enabled) continue;
                    float z = escalator.Step(i).localPosition.z;
                    Assert.That(z, Is.InRange(lowest - 1e-3f, S.EscalatorUpperCombZ + 1e-3f), $"看得到的第 {i} 階（z = {z:F3}）要在兩端的梳齒板之間");
                }
                if (!renderers[0].enabled) hidden = true;
                else if (hidden) back = true;
            }
            Assert.IsTrue(hidden, "第 0 階走過上端的梳齒板之後藏起來");
            Assert.IsTrue(back, "繞回下端之後又出現");
            Assert.Less(escalator.Step(0).localPosition.z, S.EscalatorLowerCombZ, "重新出現時還在下端的乘降板底下");
        }

        [UnityTest]
        public IEnumerator Escalator_EachFrame_AllocatesNothing()
        {
            yield return null;
            StationEscalator escalator = FindEscalator();
            escalator.Advance(0.02f); // 暖身
            // Unity 測試框架的「不配置 GC 記憶體」條件（Is.Not.AllocatingGCMemory()；這個檔案的 Is 是 NUnit 的，所以直接呼叫擴充方法）
            Assert.That(() =>
            {
                for (int i = 0; i < 120; i++) escalator.Advance(1f / 60f);
            }, UnityEngine.TestTools.Constraints.ConstraintExtensions.AllocatingGCMemory(Is.Not), "每幀的更新（移動踏板、開關 renderer、捲動扶手）不能配置記憶體");
        }

        [UnityTest]
        public IEnumerator Escalator_MeshesAndHandrailMaterial_AreDestroyedWithThePlatform_AndRebuildingDoesNotPileUp()
        {
            yield return null;
            StationEscalator escalator = FindEscalator();
            var owned = escalator.GetComponent<PlatformOwnedAssets>();
            Assert.IsNotNull(owned, "電扶梯建的網格和材質要登記給 PlatformOwnedAssets");
            List<Object> assets = owned.Assets.ToList();
            Assert.IsTrue(assets.Contains(escalator.HandrailMaterial), "扶手材質（每台一份）要登記");
            foreach (MeshFilter filter in escalator.GetComponentsInChildren<MeshFilter>())
                Assert.IsTrue(assets.Contains(filter.sharedMesh), $"{filter.name} 的網格沒有登記");
            List<string> names = assets.Select(a => a.name).ToList();

            LocationTestUtil.DestroyAllLocations();
            yield return null; // Play Mode 的 Destroy 在這一幀結束時才真的刪
            for (int i = 0; i < assets.Count; i++)
                Assert.IsTrue(assets[i] == null, $"{names[i]} 沒有跟著地點刪掉");

            // 第一次建（SetUp）當暖身；之後再來回建兩次，材質＋貼圖＋網格的數量不能增加
            int before = CountAssets();
            for (int round = 0; round < 2; round++)
            {
                _root = LocationTestUtil.BuildStandalone<StationPlatformLocation>(definition: _definition);
                yield return null;
                Assert.IsNotNull(_root.GetComponentInChildren<StationEscalator>());
                LocationTestUtil.DestroyAllLocations();
                yield return null;
            }
            int after = CountAssets();
            Assert.LessOrEqual(after, before, $"來回建兩次月台之後，材質＋貼圖＋網格從 {before} 個變成 {after} 個");
        }

        static int CountAssets()
        {
            return Resources.FindObjectsOfTypeAll<Material>().Length + Resources.FindObjectsOfTypeAll<Texture2D>().Length
                + Resources.FindObjectsOfTypeAll<Mesh>().Length;
        }

        // ---- 走路的工具 ----

        /// <summary>月台兩端、樓梯井兩側的通道、另一半月台：都要走得到。</summary>
        static IEnumerable<(string, Vector3)> ExtraTargets()
        {
            yield return ("月台 -Z 端", new Vector3(0f, 0f, -S.OpenHalfLength + 0.3f));
            yield return ("月台 +Z 端", new Vector3(0f, 0f, S.OpenHalfLength - 0.3f));
            yield return ("樓梯井 -X 側的通道", new Vector3(-3.6f, 0f, 1f));
            yield return ("樓梯井 +X 側的通道", new Vector3(3.6f, 0f, 1f));
            yield return ("樓梯井後面", new Vector3(0f, 0f, S.ShaftEndZ + 1.5f));
        }

        /// <summary>從 start 找路（格子上的廣度優先搜尋）到每個目標，再沿路線每次走 5 公分（RectWalkableArea.Clamp），確認真的走到。</summary>
        static void AssertReachable(RectWalkableArea area, Vector3 start, IEnumerable<(string name, Vector3 position)> targets)
        {
            Grid grid = Grid.Search(area, start);
            foreach ((string name, Vector3 target) in targets)
            {
                Assert.IsTrue(area.Contains(target), $"{name} {target} 不在可走範圍內");
                List<Vector3> path = grid.PathTo(area, target);
                Assert.IsNotNull(path, $"從 start {start} 找不到路走到 {name} {target}");
                Vector3 end = Walk(area, start, path);
                Assert.Less(Vector3.Distance(end, target), 0.05f, $"沿路線一步一步走，停在 {end}，走不到 {name} {target}");
            }
        }

        static Vector3 Walk(IWalkableArea area, Vector3 from, List<Vector3> waypoints)
        {
            Vector3 p = from;
            foreach (Vector3 w in waypoints)
            {
                for (int guard = 0; guard < 2000 && (w - p).sqrMagnitude > 1e-6f; guard++)
                {
                    Vector3 d = w - p;
                    float length = d.magnitude;
                    Vector3 next = p + d / length * Mathf.Min(0.05f, length);
                    Vector3 moved = area.Clamp(p, next);
                    if ((moved - p).sqrMagnitude < 1e-10f) break;
                    p = moved;
                }
            }
            return p;
        }

        static RectWalkableArea Clone(RectWalkableArea source)
        {
            var copy = new RectWalkableArea();
            foreach (Rect a in source.Areas) copy.AddArea(a.xMin, a.xMax, a.yMin, a.yMax);
            foreach (Rect b in source.BlockedRects) copy.Block(b.xMin, b.xMax, b.yMin, b.yMax);
            foreach ((Vector2 center, float radius) in source.BlockedCircles) copy.BlockCircle(new Vector3(center.x, 0f, center.y), radius);
            return copy;
        }

        /// <summary>可走範圍上每 0.25 公尺一個格點；相鄰格點之間的直線都在範圍內才算連通。</summary>
        sealed class Grid
        {
            const float Step = 0.25f;
            float _x0, _z0;
            int _nx, _nz;
            int[] _previous;
            bool[] _visited;
            int _startNode;

            Vector3 Node(int i) => new Vector3(_x0 + i % _nx * Step, 0f, _z0 + i / _nx * Step);

            static bool StraightLineInside(IWalkableArea area, Vector3 a, Vector3 b)
            {
                int samples = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(a, b) / 0.05f));
                for (int k = 0; k <= samples; k++)
                    if (!area.Contains(Vector3.Lerp(a, b, (float)k / samples))) return false;
                return true;
            }

            public static Grid Search(RectWalkableArea area, Vector3 start)
            {
                var g = new Grid();
                float x1 = float.MinValue, z1 = float.MinValue;
                g._x0 = float.MaxValue;
                g._z0 = float.MaxValue;
                foreach (Rect r in area.Areas)
                {
                    g._x0 = Mathf.Min(g._x0, r.xMin);
                    g._z0 = Mathf.Min(g._z0, r.yMin);
                    x1 = Mathf.Max(x1, r.xMax);
                    z1 = Mathf.Max(z1, r.yMax);
                }
                g._nx = Mathf.FloorToInt((x1 - g._x0) / Step) + 1;
                g._nz = Mathf.FloorToInt((z1 - g._z0) / Step) + 1;
                int count = g._nx * g._nz;
                g._previous = new int[count];
                g._visited = new bool[count];
                var inside = new bool[count];
                for (int i = 0; i < count; i++) inside[i] = area.Contains(g.Node(i));

                // 起點：離 start 最近、直線走得過去的格點
                g._startNode = -1;
                float best = float.MaxValue;
                for (int i = 0; i < count; i++)
                {
                    if (!inside[i]) continue;
                    float d = Vector3.Distance(g.Node(i), start);
                    if (d < best && d < 0.6f && StraightLineInside(area, start, g.Node(i)))
                    {
                        best = d;
                        g._startNode = i;
                    }
                }
                Assert.GreaterOrEqual(g._startNode, 0, $"start {start} 附近沒有可以走的格點");

                var queue = new Queue<int>();
                queue.Enqueue(g._startNode);
                g._visited[g._startNode] = true;
                g._previous[g._startNode] = -1;
                int[] dx = { 1, -1, 0, 0, 1, 1, -1, -1 };
                int[] dz = { 0, 0, 1, -1, 1, -1, 1, -1 };
                while (queue.Count > 0)
                {
                    int n = queue.Dequeue();
                    int ix = n % g._nx;
                    int iz = n / g._nx;
                    for (int k = 0; k < 8; k++)
                    {
                        int jx = ix + dx[k];
                        int jz = iz + dz[k];
                        if (jx < 0 || jz < 0 || jx >= g._nx || jz >= g._nz) continue;
                        int m = jz * g._nx + jx;
                        if (g._visited[m] || !inside[m]) continue;
                        if (!StraightLineInside(area, g.Node(n), g.Node(m))) continue;
                        g._visited[m] = true;
                        g._previous[m] = n;
                        queue.Enqueue(m);
                    }
                }
                return g;
            }

            /// <summary>到 target 的路線（格點，最後一點是 target）；走不到時回傳 null。</summary>
            public List<Vector3> PathTo(IWalkableArea area, Vector3 target)
            {
                int goal = -1;
                float best = float.MaxValue;
                for (int i = 0; i < _visited.Length; i++)
                {
                    if (!_visited[i]) continue;
                    float d = Vector3.Distance(Node(i), target);
                    if (d < best && d < 0.6f && StraightLineInside(area, Node(i), target))
                    {
                        best = d;
                        goal = i;
                    }
                }
                if (goal < 0) return null;
                var path = new List<Vector3> { target };
                for (int n = goal; n >= 0; n = _previous[n]) path.Add(Node(n));
                path.Reverse();
                return path;
            }
        }
    }
}
