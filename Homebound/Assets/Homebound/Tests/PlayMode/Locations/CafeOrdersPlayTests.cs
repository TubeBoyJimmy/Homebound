using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Barista;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Events;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Player;
using Homebound.Runtime.Save;
using S = Homebound.Runtime.Locations.CafeSpec;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 吧台的點單循環（第八批，<see cref="CafeOrders"/>），單獨建的咖啡廳（沒有遊戲，提示記在 LastHint）：
    /// 出現點單 → 做一杯 → 放到出杯的位置 → 杯子被端走、出現在點單的那位客人桌上、點單翻面成結果的小卡、幾秒後收掉；
    /// 沒有點單時放一杯也有反應（收走、提示）；空杯不收、提示；連做五杯之後網格和材質的數量不變。
    /// 一杯的做法照 E14 的測試：杯子直接設定液量和結果，再經過意圖路由器拿起來、放到出杯的位置（真的把一杯做出來的每個步驟在 BaristaPlayTests）。
    /// 時間調短（端走前等 0.2 秒、淡出 0.2 秒、結果的小卡 0.5 秒），正式的數字在 <see cref="CafeTablesSpec"/>。
    /// </summary>
    public class CafeOrdersPlayTests
    {
        const string Folder = "Assets/Homebound/Content/Locations/Cafe/";

        LocationRoot _root;
        CafeBar _bar;
        CafeTables _tables;
        CafeOrders _orders;
        readonly List<(DrinkResult result, SeatSpot seat, bool ordered)> _served = new List<(DrinkResult, SeatSpot, bool)>();

        [UnitySetUp]
        public IEnumerator BuildCafe()
        {
            var definition = LocationTestUtil.LoadAsset<LocationDefinition>(Folder + "Cafe.asset");
            LocationTestUtil.ClearScene();
            _root = LocationTestUtil.BuildStandalone<CafeLocation>(definition: definition);
            yield return null;
            _bar = _root.GetComponent<CafeBar>();
            _tables = _root.GetComponent<CafeTables>();
            _orders = _root.GetComponent<CafeOrders>();
            Assert.IsNotNull(_orders, "咖啡廳的根物件上要有 CafeOrders");
            _tables.FollowPassengers = false;
            // 客人：西牆、東牆的幾個座位（測試直接指定）
            _tables.Arrange(new[] { 0, 1, 2, 5, 6, 9, 10, 12 }, 20261205, 2);
            _orders.PickupDelay = 0.2f;
            _orders.UnorderedDelay = 0.3f;
            _orders.FadeSeconds = 0.2f;
            _orders.ResultSeconds = 0.5f;
            _served.Clear();
            _orders.Served += (result, seat, ordered) => _served.Add((result, seat, ordered));
            Assert.IsTrue(_bar.SetOpen(true, out string why), why);
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            LocationTestUtil.DestroyAllLocations();
        }

        static DrinkResult Drink(DrinkKind kind, DrinkGrade grade, DrinkTaste taste = DrinkTaste.Balanced, DrinkNotes notes = DrinkNotes.None)
        {
            return kind == DrinkKind.Espresso
                ? new DrinkResult(kind, grade, taste, notes, 18f, 36f, 28f, 1f)
                : new DrinkResult(kind, grade, taste, notes, 15f, 240f, 165f, 1f);
        }

        /// <summary>做好一杯（測試直接設定結果），經過路由器拿起來、放到出杯的位置。回傳那個杯子。</summary>
        Cup ServeOne(DrinkKind kind, DrinkGrade grade)
        {
            BarStation station = _bar.Station;
            Cup cup = kind == DrinkKind.Espresso
                ? station.Cups.First(c => c.Height <= BaristaLayout.GroupCupClearance && !c.IsHeld && c.Socket != null && !(c.Socket.Owner is ServingSpot))
                : station.Cups.Last(c => c.Height > BaristaLayout.GroupCupClearance && !c.IsHeld && c.Socket != null && !(c.Socket.Owner is ServingSpot));
            DrinkResult result = Drink(kind, grade);
            cup.AddLiquid(kind == DrinkKind.Espresso ? 36f : 180f, kind);
            cup.SetResult(result, kind == DrinkKind.Espresso ? DrinkSources.Strada : DrinkSources.PourOver);
            IntentResult grab = station.Router.Submit(Intent.Grab(HandSide.Right, cup));
            Assert.IsTrue(grab.Accepted, grab.ToString());
            IntentResult put = station.Router.Submit(Intent.Offer(HandSide.Right, station.ServingSpots[0].Socket));
            Assert.IsTrue(put.Accepted, put.ToString());
            return cup;
        }

        IEnumerator WaitUntil(System.Func<bool> condition, float seconds, string what)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), what);
        }

        IEnumerator NewOrder()
        {
            int before = _orders.PendingCount;
            _orders.RequestOrderNow();
            yield return WaitUntil(() => _orders.PendingCount > before, 3f, "應該要出現一張點單");
        }

        // ---- 1. 點單 → 做一杯 → 送到那位客人桌上、小卡翻面、收掉 ----

        [UnityTest]
        public IEnumerator AnOrder_ThenACup_GoesToThatCustomersTable_TheCardFlipsToTheResult_ThenIsCleared()
        {
            Assert.IsTrue(_orders.IsActive, "吧台開著、沒有事件：點單循環在動作");
            Assert.AreEqual(0, _orders.PendingCount, "一開門不會馬上有點單");
            // 今天的累計跨地點保留（同一天回來還在）：單獨建的咖啡廳沒有遊戲，比較前後的差
            int cups = _orders.CupsToday, great = _orders.GreatToday;
            yield return NewOrder();
            CafeOrders.Order order = _orders.Orders.Single();
            Assert.IsTrue(_tables.IsOccupied(order.Seat), "點單的是坐著的客人");
            Assert.IsFalse(CafeTables.IsDateSeat(order.Seat));
            StringAssert.Contains("點單", _orders.LastHint);
            StringAssert.Contains(CafeTables.TableName(order.Seat), _orders.LastHint, "提示說是哪一桌");
            // 單夾上的小卡：按得到（看不見的碰撞體），準心對到時的名字說是哪一桌、點什麼
            Assert.IsNotNull(order.Card);
            Assert.IsNotNull(order.Card.GetComponent<Collider>());
            StringAssert.Contains(CafeTables.TableName(order.Seat), order.Card.InteractableName);
            StringAssert.Contains(order.Wanted == DrinkTasting.WantPourOver ? "手沖" : "義式", order.Card.InteractableName);

            DrinkKind kind = order.Wanted == DrinkTasting.WantPourOver ? DrinkKind.PourOver : DrinkKind.Espresso;
            Cup cup = ServeOne(kind, DrinkGrade.Great);
            Assert.IsTrue(_orders.PickingUp, "放上去之後：等一下就端走");
            Assert.AreSame(cup, _bar.Station.ServingSpots[0].Cup, "剛放上去時杯子還在出杯的位置");
            yield return WaitUntil(() => !_orders.PickingUp, 3f, "杯子應該要被端走");

            // 杯子回到原位、空了；新的一杯在那位客人的桌上
            Assert.IsNull(_bar.Station.ServingSpots[0].Cup, "出杯的位置空出來了");
            Assert.IsFalse(cup.HasDrink, "端走的杯子回到原位時是空的");
            Assert.IsNotNull(cup.Socket, "杯子回到它的放置點");
            CafeTables.Diner diner = _tables.Diners[order.Seat];
            Assert.IsTrue(diner.Served, "那位客人拿到吧台做的那一杯");
            Assert.AreEqual(DrinkLevel.Full, diner.Level);
            Assert.AreEqual(kind == DrinkKind.Espresso ? CafeDrink.Espresso : CafeDrink.MugCoffee, diner.Drink, "桌上的杯子和吧台用的杯子是同一種");
            Assert.GreaterOrEqual(diner.DrinkItem, 0);
            Assert.AreEqual(CafeTables.TableOf(order.Seat), _tables.Items[diner.DrinkItem].Table, "出現在點單的那一桌");

            // 結果的小卡：翻面、短評、累計
            Assert.IsTrue(order.Done);
            Assert.IsNotNull(order.Result, "小卡記著這一杯的結果");
            Assert.AreEqual(DrinkGrade.Great, order.Result.Grade);
            StringAssert.Contains("很棒", _orders.LastHint);
            Assert.AreEqual(cups + 1, _orders.CupsToday, "今天出了幾杯：多一杯");
            Assert.AreEqual(great + 1, _orders.GreatToday, "很棒的杯數：多一杯");
            Assert.AreEqual(1, _served.Count, "Served 發出一次");
            Assert.IsTrue(_served[0].ordered);
            Assert.AreSame(_tables.SeatSpotOf(order.Seat), _served[0].seat, "Served 帶的是點單的那個座位");
            Assert.AreEqual(DrinkGrade.Great, _served[0].result.Grade);
            yield return WaitUntil(() => _orders.Orders.Count == 0, 3f, "結果的小卡幾秒後收掉");
            Assert.IsTrue(order.Card == null, "小卡的按壓目標也收掉了");
        }

        // ---- 2. 點錯種類、沒有點單、空杯 ----

        [UnityTest]
        public IEnumerator TheWrongKind_IsStillAccepted_NoOrder_IsTakenAwayWithAHint_AndAnEmptyCupStays()
        {
            int cups = _orders.CupsToday;
            yield return NewOrder();
            CafeOrders.Order order = _orders.Orders.Single();
            DrinkKind wrong = order.Wanted == DrinkTasting.WantPourOver ? DrinkKind.Espresso : DrinkKind.PourOver;
            ServeOne(wrong, DrinkGrade.Good);
            yield return WaitUntil(() => !_orders.PickingUp, 3f, "杯子應該要被端走");
            Assert.IsTrue(order.Done, "點的和端的不一樣：客人照樣收下");
            Assert.IsFalse(order.Matched);
            StringAssert.Contains("客人還是收下了", _orders.LastHint);
            yield return WaitUntil(() => _orders.Orders.Count == 0, 3f, "小卡收掉");

            // 沒有點單：放上去的一杯過一下被收走，提示自己喝
            Cup cup = ServeOne(DrinkKind.Espresso, DrinkGrade.Good);
            Assert.IsTrue(_orders.PickingUp);
            yield return WaitUntil(() => !_orders.PickingUp, 3f, "沒有點單時，杯子也會被收走");
            StringAssert.Contains("自己喝", _orders.LastHint);
            Assert.IsNull(_bar.Station.ServingSpots[0].Cup);
            Assert.IsFalse(cup.HasDrink);
            Assert.AreEqual(2, _served.Count);
            Assert.IsFalse(_served[1].ordered, "沒有點單的那一杯");
            Assert.IsNull(_served[1].seat);
            Assert.AreEqual(cups + 1, _orders.CupsToday, "自己喝掉的不算出了一杯");

            // 空杯：不收，提示
            Cup empty = _bar.Station.Cups.First(c => c.Height <= BaristaLayout.GroupCupClearance && c.Socket != null);
            empty.Empty();
            Assert.IsTrue(_bar.Station.Router.Submit(Intent.Grab(HandSide.Right, empty)).Accepted);
            Assert.IsTrue(_bar.Station.Router.Submit(Intent.Offer(HandSide.Right, _bar.Station.ServingSpots[0].Socket)).Accepted);
            StringAssert.Contains("杯子是空的", _orders.LastHint);
            for (int i = 0; i < 40; i++) yield return null;
            Assert.AreSame(empty, _bar.Station.ServingSpots[0].Cup, "空杯留在出杯的位置");
            Assert.IsFalse(_orders.PickingUp);

            // 吧台關上：點單循環停下來
            empty.ReturnHomeNow();
            yield return NewOrder();
            Assert.IsTrue(_bar.SetOpen(false, out string why), why);
            yield return null;
            Assert.IsFalse(_orders.IsActive);
            Assert.AreEqual(0, _orders.Orders.Count, "吧台關上：點單收掉");
        }

        // ---- 3. 連做五杯：網格、材質的數量不變 ----

        static int CountAssets()
        {
            return Resources.FindObjectsOfTypeAll<Material>().Length + Resources.FindObjectsOfTypeAll<Texture2D>().Length + Resources.FindObjectsOfTypeAll<Mesh>().Length;
        }

        [UnityTest]
        public IEnumerator FiveCupsInARow_KeepMeshesAndMaterialsStable()
        {
            int before = CountAssets();
            int meshes = Resources.FindObjectsOfTypeAll<Mesh>().Length, materials = Resources.FindObjectsOfTypeAll<Material>().Length;
            int fades = _orders.FadeMaterialCount;
            int cups = _orders.CupsToday, great = _orders.GreatToday;
            Mesh station = _orders.StationMesh;
            for (int i = 0; i < 5; i++)
            {
                yield return NewOrder();
                CafeOrders.Order order = _orders.Orders.First(o => !o.Done);
                ServeOne(order.Wanted == DrinkTasting.WantPourOver ? DrinkKind.PourOver : DrinkKind.Espresso, i % 2 == 0 ? DrinkGrade.Great : DrinkGrade.Poor);
                yield return WaitUntil(() => !_orders.PickingUp, 3f, $"第 {i + 1} 杯應該要被端走");
                yield return WaitUntil(() => _orders.Orders.Count == 0, 3f, $"第 {i + 1} 張小卡收掉");
                // 剛送過的客人兩分鐘內不會再點：換一批「客人」讓點單照樣出得來（同樣的座位、不同的一天）
                _tables.Arrange(new[] { 0, 1, 2, 5, 6, 9, 10, 12 }, 20261205, 10 + i);
            }
            Assert.AreEqual(cups + 5, _orders.CupsToday);
            Assert.AreEqual(great + 3, _orders.GreatToday);
            Assert.AreEqual(meshes, Resources.FindObjectsOfTypeAll<Mesh>().Length, "連做五杯：網格的數量不變");
            Assert.AreEqual(materials, Resources.FindObjectsOfTypeAll<Material>().Length, "連做五杯：材質的數量不變");
            Assert.AreEqual(before, CountAssets());
            Assert.AreEqual(fades, _orders.FadeMaterialCount, "淡出用的材質沒有增加");
            Assert.AreSame(station, _orders.StationMesh, "單夾的網格是同一個");
        }
    }

    /// <summary>
    /// 點單循環和遊戲（Boot 場景、真的背景客人）：桌上的東西跟著背景客人坐的位置；吧台打開、沒有事件時會出點單（提示在畫面上）；
    /// 「一日店長」（E14）進行中，點單全部收掉、不會出新的、放上去的杯子交給事件（點單循環不收）。
    /// </summary>
    public class CafeOrdersEventPlayTests
    {
        string _savePath;

        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savePath = Path.Combine(Application.temporaryCachePath, "【自動測試】cafe_orders_" + System.Guid.NewGuid().ToString("N") + ".json");
            SaveSlot.PathOverride = _savePath;
            PassengerCrowd.DensityOverride = PassengerDensity.Some;
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.FindIncludingInactive(CharacterIds.Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            if (File.Exists(_savePath)) File.Delete(_savePath);
            SaveSlot.PathOverride = null;
            PassengerCrowd.DensityOverride = null;
        }

        IEnumerator WaitUntil(System.Func<bool> condition, float seconds, string what)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), what);
        }

        [UnityTest]
        public IEnumerator TablesFollowTheRealCustomers_OrdersAppearWhenTheBarIsOpen_AndDuringE14NoOrdersAppear()
        {
            LocationDefinition cafe = Root.Content.FindLocation("cafe");
            Assert.IsTrue(Root.Locations.TryEnter(cafe, LocationRoot.DefaultSpawnId, out string why), why);
            yield return null;
            yield return WaitUntil(() => !Root.Locations.IsTransitioning, 20f, "換到咖啡廳");
            CafeTables tables = CafeTables.Current;
            CafeOrders orders = CafeOrders.Current;
            CafeBar bar = CafeBar.Current;
            Assert.IsNotNull(tables);
            Assert.IsNotNull(orders);
            yield return null;

            // 桌上的東西跟著真的背景客人：坐在一般座位上的每一位客人面前都有一杯
            var seated = Root.Passengers.Passengers.Where(p => p != null && p.Seat != null).Select(p => tables.SeatIndexOf(p.Seat)).Where(i => i >= 0).ToList();
            Assume.That(seated.Count, Is.GreaterThan(0), "這一天咖啡廳裡沒有坐著的客人");
            CollectionAssert.AreEquivalent(seated, tables.Occupied, "桌上的東西跟著背景客人坐的位置");
            foreach (int seat in seated) Assert.GreaterOrEqual(tables.Diners[seat].DrinkItem, 0, $"座位 {seat} 的客人面前有一杯");
            // 換人數：桌上跟著重排
            Root.Passengers.Populate(Root.Location, PassengerDensity.Few, Root.State.Seed, Root.State.Clock.Day);
            yield return null;
            var fewer = Root.Passengers.Passengers.Where(p => p != null && p.Seat != null).Select(p => tables.SeatIndexOf(p.Seat)).Where(i => i >= 0).ToList();
            CollectionAssert.AreEquivalent(fewer, tables.Occupied, "人數變了：桌上跟著重排");
            Root.Passengers.Populate(Root.Location, PassengerDensity.Some, Root.State.Seed, Root.State.Clock.Day);
            yield return null;

            // 吧台打開（沒有事件）：出點單，提示在畫面上
            Assert.IsTrue(bar.SetOpen(true, out why), why);
            yield return null;
            Assert.IsTrue(orders.IsActive);
            orders.RequestOrderNow();
            yield return WaitUntil(() => orders.PendingCount == 1, 3f, "吧台開著、沒有事件：應該要出點單");
            StringAssert.Contains("新的點單", Root.Dialogue.View.Hint);

            // 「一日店長」開始：點單收掉、不出新的
            List<RelationshipState> states = Root.State.Relationships.Capture();
            RelationshipState her = states.FirstOrDefault(s => s.characterId == CharacterIds.Heroine);
            if (her == null) states.Add(her = new RelationshipState { characterId = CharacterIds.Heroine });
            her.stage = RelationshipStage.Dating;
            Root.State.Relationships.Restore(states);
            Assert.IsTrue(Root.Events.TryStartIgnoringChance(E14BarShift.EventId, out why), "一日店長應該要開始：" + why);
            yield return null;
            Assert.IsNotNull(Root.State.ActiveEvent);
            Assert.IsFalse(orders.IsActive, "事件進行中：點單循環不動作");
            Assert.AreEqual(0, orders.Orders.Count, "事件開始：單夾上的點單收掉");
            orders.RequestOrderNow();
            for (int i = 0; i < 30; i++) yield return null;
            Assert.AreEqual(0, orders.Orders.Count, "事件進行中：不出新的點單");

            // 放一杯上去：點單循環不收（交給事件）
            Cup cup = bar.Station.Cups.First(c => c.Height <= BaristaLayout.GroupCupClearance && c.Socket != null);
            cup.AddLiquid(36f, DrinkKind.Espresso);
            cup.SetResult(new DrinkResult(DrinkKind.Espresso, DrinkGrade.Good, DrinkTaste.Balanced, DrinkNotes.None, 18f, 36f, 28f, 1f), DrinkSources.Strada);
            Assert.IsTrue(Root.Router.Submit(Intent.Grab(HandSide.Right, cup)).Accepted);
            Assert.IsTrue(Root.Router.Submit(Intent.Offer(HandSide.Right, bar.Station.ServingSpots[0].Socket)).Accepted);
            for (int i = 0; i < 30; i++) yield return null;
            Assert.IsFalse(orders.PickingUp, "事件進行中：點單循環不收杯子");
            Assert.AreEqual(0, orders.CupsToday);
        }
    }
}
