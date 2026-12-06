using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Runtime;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Player;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 地點的共用規格（M5）：車廂改成地點後照樣通過共通檢查；共通檢查真的抓得到錯；玩家移動用的是目前地點的範圍。
    /// </summary>
    public class LocationContractPlayTests
    {
        /// <summary>測試用的小地點：4 × 3 公尺的房間，一張椅子、一個按鈕。可以故意做錯，確認檢查抓得到。</summary>
        public sealed class TestRoomLocation : LocationBuilder
        {
            public bool SkipStartSpawn;
            public bool ButtonWithoutCollider;
            public bool SeatFacingTheWall;

            public override void Build(LocationRoot root)
            {
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.name = "Floor";
                floor.transform.SetParent(root.transform, false);
                floor.transform.localPosition = new Vector3(0f, -0.05f, 0f);
                floor.transform.localScale = new Vector3(4f, 0.1f, 3f);

                var seat = GameObject.CreatePrimitive(PrimitiveType.Cube);
                seat.name = "Chair";
                seat.transform.SetParent(root.transform, false);
                seat.transform.localPosition = new Vector3(0f, 0.45f, 1.2f);
                seat.transform.localScale = new Vector3(0.45f, 0.06f, 0.45f);
                // 面向房間中央（-Z）；做錯時面向牆（+Z），站起來的位置就在牆外
                seat.transform.localRotation = Quaternion.Euler(0f, SeatFacingTheWall ? 0f : 180f, 0f);
                seat.AddComponent<SeatSpot>().Configure(0.45f, 0.08f);

                var button = GameObject.CreatePrimitive(PrimitiveType.Cube);
                button.name = "Button";
                button.transform.SetParent(root.transform, false);
                button.transform.localPosition = new Vector3(1.9f, 1.1f, 0f);
                button.transform.localScale = new Vector3(0.04f, 0.1f, 0.1f);
                if (ButtonWithoutCollider) Object.DestroyImmediate(button.GetComponent<Collider>());
                button.AddComponent<PressButton>().SetDisplayName("【自動測試】按鈕");

                root.SetWalkable(new RectWalkableArea().AddArea(-1.8f, 1.8f, -1.3f, 0.85f));
                if (!SkipStartSpawn) root.AddSpawn(LocationRoot.DefaultSpawnId, new Vector3(0f, 0f, -1f), 0f);
            }
        }

        [SetUp]
        public void SetUp()
        {
            LocationTestUtil.ClearScene();
        }

        [TearDown]
        public void TearDown()
        {
            LocationTestUtil.DestroyAllLocations();
        }

        [UnityTest]
        public IEnumerator Boot_TrainCarIsTheCurrentLocation_AndPassesTheAudit()
        {
            // M4 以前的測試假設車廂是空的（瞄準每個座位、走道通行）；有乘客的情況見 M5PassengerPlayTests
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            yield return null;
            LocationRoot car = LocationRoot.Current;
            Assert.IsNotNull(car, "開機後要有目前的地點");
            Assert.IsNotNull(car.GetComponent<TrainCarLocation>(), "目前的地點是營運中的車廂");
            Assert.AreSame(TrainCarWalkableArea.Instance, car.Walkable, "車廂沿用原本的可走範圍");
            Assert.IsNotNull(car.FindSpawn(TrainCarLocation.HeroineDefaultSpawnId));
            CollectionAssert.IsEmpty(LocationAudit.Check(car));
        }

        [UnityTest]
        public IEnumerator Audit_PassesAGoodRoom()
        {
            LocationRoot room = LocationTestUtil.BuildStandalone<TestRoomLocation>();
            yield return null;
            Assert.IsTrue(room.IsBuilt);
            Assert.AreSame(room, LocationRoot.Current, "建好的地點成為目前的地點");
            CollectionAssert.IsEmpty(LocationAudit.Check(room));
            CollectionAssert.IsEmpty(LocationAudit.FindWalkableInsideSolids(room));
        }

        [UnityTest]
        public IEnumerator Audit_CatchesMissingStart_SeatStandingIntoTheWall_AndButtonWithoutCollider()
        {
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("沒有 start 出生點"));
            LocationRoot room = LocationTestUtil.BuildStandalone<TestRoomLocation>(b =>
            {
                b.SkipStartSpawn = true;
                b.ButtonWithoutCollider = true;
                b.SeatFacingTheWall = true;
            });
            yield return null;
            var problems = LocationAudit.Check(room);
            Assert.IsTrue(problems.Any(p => p.Contains("start")), "沒有 start 出生點：" + string.Join("\n", problems));
            Assert.IsTrue(problems.Any(p => p.Contains("沒有碰撞體")), "按鈕沒有碰撞體：" + string.Join("\n", problems));
            Assert.IsTrue(problems.Any(p => p.Contains("站起來的位置")), "座位站起來會在牆外：" + string.Join("\n", problems));
        }

        [UnityTest]
        public IEnumerator Audit_CatchesWalkableAreaThroughASolidThing()
        {
            LocationRoot room = LocationTestUtil.BuildStandalone<TestRoomLocation>();
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "【自動測試】擋路的箱子";
            box.transform.SetParent(room.transform, false);
            box.transform.localPosition = new Vector3(0f, 0.5f, -0.5f);
            yield return null;
            var reports = LocationAudit.FindWalkableInsideSolids(room);
            Assert.IsTrue(reports.Any(r => r.Contains("擋路的箱子")), "走路範圍穿過箱子要被抓到：" + string.Join("\n", reports));
        }

        [UnityTest]
        public IEnumerator Player_WalksWithinTheCurrentLocation()
        {
            LocationRoot room = LocationTestUtil.BuildStandalone<TestRoomLocation>();
            yield return null;
            Vector3 from = new Vector3(1.7f, 0f, 0f);
            Vector3 to = FirstPersonController.ResolveMove(from, new Vector3(0.5f, 0f, 0f));
            Assert.AreEqual(1.8f, to.x, 1e-3f, "走到房間的牆邊就停（不是車廂的範圍）");
            Assert.AreSame(room.Walkable, LocationRoot.CurrentWalkable);
        }
    }
}
