using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Events;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// M5 換地點（LocationSwitcher，除錯面板 F8）：換到另一個地點再換回車廂時，玩家、女主角、乘客、訊號、事件的地點條件都跟著變；
    /// 事件進行中不能換；坐著時會先站起來。
    /// </summary>
    public class M5LocationSwitchPlayTests
    {
        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        GameObject _templateHolder;
        LocationDefinition _room;
        readonly List<LocationVisit> _visits = new List<LocationVisit>();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            PassengerCrowd.DensityOverride = PassengerDensity.Some;
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            // 等她出現（模型載入要幾秒；沒有模型時是膠囊佔位）
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.Find(CharacterIds.Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            Root.State.Signals.LocationEntered += _visits.Add;

            // 測試用的 Private 房間：模板放在停用的物件底下，複製出來移到外面時才會建
            _templateHolder = new GameObject("【自動測試】地點模板");
            _templateHolder.SetActive(false);
            var template = new GameObject("TestRoom");
            template.transform.SetParent(_templateHolder.transform, false);
            template.AddComponent<LocationContractPlayTests.TestRoomLocation>();
            template.AddComponent<LocationRoot>();
            _room = ScriptableObject.CreateInstance<LocationDefinition>();
            _room.id = "test_room";
            _room.displayName = "【自動測試】房間";
            _room.privacy = LocationPrivacy.Private;
            _room.hasPassengers = false;
            _room.prefab = template;
        }

        [TearDown]
        public void TearDown()
        {
            if (Root != null) Root.State.Signals.LocationEntered -= _visits.Add;
            if (_templateHolder != null) Object.Destroy(_templateHolder);
            if (_room != null) Object.Destroy(_room);
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
        }

        IEnumerator WaitForSwitch()
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            yield return null;
            while (Root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(Root.Locations.IsTransitioning, "換地點應該在幾秒內完成");
        }

        [UnityTest]
        public IEnumerator SwitchToARoomAndBack_MovesPlayerHeroinePassengersAndSignals()
        {
            LocationSwitcher switcher = Root.Locations;
            Assert.AreEqual(EventRunner.TrainCarLocationId, switcher.Current.Id);
            Assert.Greater(Root.Passengers.Count, 0, "開機時車上有乘客");

            Assert.IsTrue(switcher.TryEnter(_room, LocationRoot.DefaultSpawnId, out string why), why);
            yield return WaitForSwitch();
            Assert.AreEqual("test_room", switcher.Current.Id);
            Assert.AreSame(switcher.Current, LocationRoot.Current);
            Assert.IsFalse(Object.FindObjectsByType<TrainCarLocation>().Any(), "舊的車廂已經刪掉");
            Vector3 start = switcher.Current.FindSpawn(LocationRoot.DefaultSpawnId).Position;
            Assert.Less(Vector3.Distance(Root.PlayerController.transform.position, start), 0.01f, "玩家站在新地點的出生點");
            Assert.AreEqual(0, Root.Passengers.Count, "沒有掛乘客系統的地點沒有乘客（R18）");
            Assert.AreEqual(PassengerDensity.Some, Root.Passengers.TargetDensity, "想要的人數設定要記著，回到車廂時用");
            Assert.IsNull(CharacterActor.Find(CharacterIds.Heroine), "房間沒有 heroine_* 出生點，她不在場");
            Assert.IsTrue(_visits.Any(v => v.LocationId == "test_room" && v.Privacy == LocationPrivacy.Private
                && v.Participants.SequenceEqual(new[] { CharacterIds.Player })), "發出「進入地點」訊號：Private、只有玩家");
            Assert.IsFalse(Root.Events.TryStartIgnoringChance(E1DroppedBadge.EventId, out string e1Why), "E1 只在車廂發生");
            Assert.IsNotEmpty(e1Why);

            LocationDefinition car = Root.Content.FindLocation(EventRunner.TrainCarLocationId);
            Assert.IsTrue(switcher.TryEnter(car, LocationRoot.DefaultSpawnId, out why), why);
            yield return WaitForSwitch();
            Assert.AreEqual(EventRunner.TrainCarLocationId, switcher.Current.Id);
            Assert.AreEqual(PassengerDensity.Some, Root.Passengers.Density);
            Assert.Greater(Root.Passengers.Count, 0, "回到車廂，乘客又出現了");
            CharacterActor heroine = CharacterActor.Find(CharacterIds.Heroine);
            Assert.IsNotNull(heroine, "回到車廂，她也回來了");
            Vector3 her = switcher.Current.FindSpawn(TrainCarLocation.HeroineDefaultSpawnId).Position;
            Assert.Less(Vector3.Distance(heroine.transform.position, her), 0.01f, "她站在車廂的位置");
            Assert.IsTrue(_visits.Any(v => v.LocationId == EventRunner.TrainCarLocationId && v.Privacy == LocationPrivacy.Public
                && v.Participants.Contains(CharacterIds.Heroine)), "回到車廂的訊號：Public、她在場");
        }

        /// <summary>來回換地點不會讓記憶體一直漲：車廂刪掉時，它執行時產生的材質、貼圖、網格也一起刪掉。</summary>
        [UnityTest]
        public IEnumerator SwitchingBackAndForth_DoesNotPileUpCarMaterialsTexturesOrMeshes()
        {
            LocationDefinition car = Root.Content.FindLocation(EventRunner.TrainCarLocationId);
            // 先來回一次，讓第一次才會建的共用東西（例如乘客的網格）都建好
            Assert.IsTrue(Root.Locations.TryEnter(_room, LocationRoot.DefaultSpawnId, out string why), why);
            yield return WaitForSwitch();
            Assert.IsTrue(Root.Locations.TryEnter(car, LocationRoot.DefaultSpawnId, out why), why);
            yield return WaitForSwitch();
            yield return null;
            int before = CountAssets();
            for (int i = 0; i < 2; i++)
            {
                Assert.IsTrue(Root.Locations.TryEnter(_room, LocationRoot.DefaultSpawnId, out why), why);
                yield return WaitForSwitch();
                Assert.IsTrue(Root.Locations.TryEnter(car, LocationRoot.DefaultSpawnId, out why), why);
                yield return WaitForSwitch();
            }
            yield return null;
            int after = CountAssets();
            Assert.LessOrEqual(after, before + 10, $"來回兩次之後，材質＋貼圖＋網格從 {before} 個變成 {after} 個：舊車廂的東西沒有刪掉");
        }

        static int CountAssets()
        {
            return Resources.FindObjectsOfTypeAll<Material>().Length + Resources.FindObjectsOfTypeAll<Texture2D>().Length
                + Resources.FindObjectsOfTypeAll<Mesh>().Length;
        }

        /// <summary>
        /// 換到 Private 地點（機廠車廂本身有她的出生點）：她不在場，「進入地點」訊號只有玩家。
        /// 和她一起進 Private 地點必須是事件在她同意之後的結果，換地點不能繞過（R4、R17）。
        /// </summary>
        [UnityTest]
        public IEnumerator SwitchToAPrivateLocation_NeverBringsHerAlong()
        {
            LocationDefinition depot = Root.Content.FindLocation("depot_car");
            Assert.IsNotNull(depot);
            Assert.AreEqual(LocationPrivacy.Private, depot.privacy);
            Assert.IsNotNull(CharacterActor.Find(CharacterIds.Heroine), "開機時她在車廂裡");
            Assert.IsTrue(Root.Locations.TryEnter(depot, LocationRoot.DefaultSpawnId, out string why), why);
            yield return WaitForSwitch();
            Assert.IsNotNull(Root.Locations.Current.FindSpawn(TrainCarLocation.HeroineDefaultSpawnId), "機廠車廂本身有她的出生點");
            Assert.IsNull(CharacterActor.Find(CharacterIds.Heroine), "換地點不會把她帶進 Private 地點");
            Assert.IsNull(LocationSwitcher.HeroineSpotFor(Root.Locations.Current));
            Assert.IsTrue(_visits.Any(v => v.LocationId == "depot_car" && v.Privacy == LocationPrivacy.Private
                && v.Participants.SequenceEqual(new[] { CharacterIds.Player })), "訊號：Private、只有玩家");
            Assert.IsFalse(_visits.Any(v => v.Privacy == LocationPrivacy.Private && v.Participants.Contains(CharacterIds.Heroine)),
                "從來沒有發出「Private、她在場」的訊號");
        }

        [UnityTest]
        public IEnumerator CannotSwitchDuringAnEvent()
        {
            Assert.IsTrue(Root.Events.TryStartIgnoringChance(E1DroppedBadge.EventId, out string why), why);
            yield return null;
            Assert.IsFalse(Root.Locations.TryEnter(_room, LocationRoot.DefaultSpawnId, out why));
            StringAssert.Contains("事件", why);
            Assert.AreEqual(EventRunner.TrainCarLocationId, Root.Locations.Current.Id, "沒有換");
        }

        [UnityTest]
        public IEnumerator SeatedPlayer_StandsUpBeforeSwitching()
        {
            SeatSpot seat = Object.FindObjectsByType<SeatSpot>().First(s => s.CanSit(out _));
            Assert.IsTrue(Root.Router.Submit(Intent.Sit(seat)).Accepted);
            yield return null;
            Assert.IsTrue(Root.Router.IsSeated);
            Assert.IsTrue(Root.Locations.TryEnter(_room, LocationRoot.DefaultSpawnId, out string why), why);
            Assert.IsFalse(Root.Router.IsSeated, "換地點前先站起來");
            yield return WaitForSwitch();
            Assert.AreEqual("test_room", Root.Locations.Current.Id);
        }
    }
}
