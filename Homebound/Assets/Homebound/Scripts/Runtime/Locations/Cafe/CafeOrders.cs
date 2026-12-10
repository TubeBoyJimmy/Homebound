using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime.Barista;
using Homebound.Runtime.Events;
using Homebound.Runtime.Interactables;
using C = Homebound.Runtime.Locations.CafeTablePalette;
using X = Homebound.Runtime.Locations.CafeTablesSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 吧台的點單循環（第八批）：吧台開著、沒有事件在進行的時候（例如場景選擇進咖啡廳、把吧台打開），隔一陣子會有一張點單夾在出杯位置旁邊的單夾上。
    /// 不是經營遊戲：不催促、沒有倒數、不接金錢和好感（之後的任務接 <see cref="Served"/>）。
    /// <list type="bullet">
    /// <item>點單是一張小卡：上半是飲料的圖示（義式是小杯子、手沖是濾杯），下半是店裡的平面圖、點單的那一桌塗成橘色（沒有文字）。
    /// 出現時畫面上有一句提示（桌面的提示，VR 的對話面板也會顯示同一句）；準心對到小卡、按 E 會再說一次。同時最多兩張。</item>
    /// <item>做好一杯、放到出杯的位置（桌面照現有的按法、VR 照現有的放法）：過一兩秒杯子淡出（被端走），新的一杯出現在點單的那位客人桌上
    /// （<see cref="CafeTables.ServeDrink"/>）；點單翻面變成結果的小卡（◎ 很棒、○ 不錯、△ 可惜），提示照這一杯的結果（<see cref="DrinkResult"/>，
    /// 和 E14 她喝的時候看的是同一份結果）說一句短評，幾秒後收掉。點的是義式、端的是手沖，客人照樣收下。</item>
    /// <item>沒有點單時放上去：杯子留在出杯的位置，過幾秒淡出，提示「這杯就自己喝吧」。空杯、還沒煮好的不收，提示原因。</item>
    /// <item>單夾旁邊的小黑板記今天出了幾杯（白色的粉筆，五筆一組）、幾杯很棒（金色的點）；提示裡也有數字。</item>
    /// <item>事件進行中（E12 約會、E14 一日店長，讀 GameState 的 ActiveEvent 和 <see cref="E14BarShift.InProgress"/>）、對話中、換地點中、吧台關著時，
    /// 這個循環完全不動作：點單全部收掉、不出新的、放上去的杯子不收（E14 照原本的流程自己處理）。</item>
    /// </list>
    /// 外觀（單夾、小卡、小黑板）合併成一個網格、一個 Draw Call（咖啡廳桌上東西的調色盤材質）；小卡另外有一個看不見的碰撞體（按得到）。
    /// 淡出用的半透明材質第一次用時複製一份、之後重複用（地點刪掉時一起釋放），做幾杯都不會越來越多。
    /// </summary>
    public sealed class CafeOrders : MonoBehaviour
    {
        public const string StationName = "點單夾";
        public const string CardObjectName = "點單";

        /// <summary>一張點單。</summary>
        public sealed class Order
        {
            public int Id;
            /// <summary>點單的客人坐的座位（<see cref="CafeSpec.Seats"/> 的索引）。</summary>
            public int Seat;
            /// <summary>想喝什麼（<see cref="DrinkTasting.WantEspresso"/> 或 <see cref="DrinkTasting.WantPourOver"/>）。</summary>
            public string Wanted;
            /// <summary>在單夾的哪一格（0 左、1 右）。</summary>
            public int Slot;
            public float CreatedAt;
            /// <summary>已經端過去了（小卡翻面顯示結果）。</summary>
            public bool Done;
            public DrinkResult Result;
            public bool Matched;
            public float FlipStart;
            public float RemoveAt;
            public OrderCard Card;
        }

        /// <summary>
        /// 出了一杯（給之後的金錢、好感的接口；這一版沒有任何東西接它）：
        /// result 是這一杯的結果（和 E14 她喝的時候看的是同一個 <see cref="DrinkResult"/>）；
        /// seat 是送到哪個座位（沒有點單、自己喝掉時是 null）；ordered 是不是有點單（false：沒有點單時放上去、被收走的那一杯）。
        /// 只在點單循環動作時（吧台開著、沒有事件）才會發出；E14 的杯子不會。
        /// </summary>
        public event Action<DrinkResult, SeatSpot, bool> Served;

        /// <summary>單夾上出現了一張新的點單（給之後做聲音、提示的人接：例如輕輕的一聲鈴；這一版沒有東西接它）。</summary>
        public event Action<Order> OrderPlaced;

        sealed class Pickup
        {
            public Cup Cup;
            public ServingSpot Spot;
            public Order Order;
            public float At;
            public bool Fading;
            public float FadeStart;
            public DrinkResult Result;
            public string Source;
            public bool Mug;
            public readonly List<(Renderer renderer, Material[] original)> Saved = new List<(Renderer, Material[])>();
        }

        readonly List<Order> _orders = new List<Order>();
        readonly Dictionary<int, float> _recentlyServed = new Dictionary<int, float>();
        readonly Dictionary<Material, Material> _fadeCopies = new Dictionary<Material, Material>();
        readonly RestaurantMeshKit _kit = new RestaurantMeshKit();
        CafeBar _bar;
        CafeTables _tables;
        ApartmentOwnedAssets _owned;
        GameRoot _game;
        float _nextFind;
        Transform _station;
        Mesh _mesh;
        MeshRenderer _renderer;
        Pickup _pickup;
        bool _active;
        bool _dirty = true;
        float _nextOrderAt = -1f;
        int _nextId = 1;
        System.Random _random = new System.Random(20261210);

        static int s_TallyDay = int.MinValue;
        static int s_Cups;
        static int s_Great;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetTally()
        {
            s_TallyDay = int.MinValue;
            s_Cups = 0;
            s_Great = 0;
        }

        // ---- 給測試、除錯看的狀態 ----

        /// <summary>點單循環現在有沒有在動作（吧台開著、沒有事件、沒有對話、不在換地點）。</summary>
        public bool IsActive => _active;
        /// <summary>單夾上的點單（還沒做的、和正在顯示結果的）。</summary>
        public IReadOnlyList<Order> Orders => _orders;
        public int PendingCount
        {
            get
            {
                int n = 0;
                foreach (Order o in _orders)
                    if (!o.Done) n++;
                return n;
            }
        }
        /// <summary>今天出了幾杯（送到點單的客人桌上的）、其中幾杯很棒。</summary>
        public int CupsToday
        {
            get
            {
                SyncTallyDay();
                return s_Cups;
            }
        }
        public int GreatToday
        {
            get
            {
                SyncTallyDay();
                return s_Great;
            }
        }
        /// <summary>最近一次的提示（沒有遊戲時也記著，測試用）。</summary>
        public string LastHint { get; private set; } = string.Empty;
        /// <summary>杯子正在被端走（等待或淡出中）。</summary>
        public bool PickingUp => _pickup != null;
        public Mesh StationMesh => _mesh;
        public MeshRenderer StationRenderer => _renderer;
        /// <summary>淡出用的半透明材質有幾個（做幾杯都不會增加）。</summary>
        public int FadeMaterialCount => _fadeCopies.Count;

        /// <summary>等多久才端走、淡出多久、結果的小卡留多久（秒）。預設照 <see cref="CafeTablesSpec"/>；測試可以調短。</summary>
        public float PickupDelay { get; set; } = X.PickupDelay;
        public float UnorderedDelay { get; set; } = X.UnorderedDelay;
        public float FadeSeconds { get; set; } = X.FadeSeconds;
        public float ResultSeconds { get; set; } = X.ResultSeconds;

        public static CafeOrders Current => LocationRoot.Current != null ? LocationRoot.Current.GetComponent<CafeOrders>() : null;

        public void Setup(CafeBar bar, CafeTables tables, ApartmentOwnedAssets owned, CafeMaterials m)
        {
            _bar = bar;
            _tables = tables;
            _owned = owned;
            if (bar == null || bar.Station == null) return;
            var go = new GameObject(StationName);
            _station = go.transform;
            // 掛在吧台底下：位置用吧台座標（同 E14 收工的鈴）
            _station.SetParent(bar.Station.transform, false);
            _mesh = owned.Add(new Mesh { name = "CafeOrderStation" });
            _mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = go.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = m.TablePalette;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            bar.Station.Served += OnServed;
            if (tables != null) tables.Arranged += OnTablesArranged;
            // 淡出用的半透明材質：開店時就把吧台上每個杯子用到的都準備好（之後做幾杯都不會再多出材質）
            foreach (Cup cup in bar.Station.Cups)
                if (cup != null)
                    foreach (Renderer r in cup.GetComponentsInChildren<Renderer>(true))
                        foreach (Material material in r.sharedMaterials) FadeCopy(material);
            Rebuild();
        }

        void OnDestroy()
        {
            if (_bar != null && _bar.Station != null) _bar.Station.Served -= OnServed;
            if (_tables != null) _tables.Arranged -= OnTablesArranged;
            if (_pickup != null) Restore(_pickup);
        }

        GameRoot Game
        {
            get
            {
                if (_game == null && Time.unscaledTime >= _nextFind)
                {
                    _nextFind = Time.unscaledTime + 1f;
                    _game = FindAnyObjectByType<GameRoot>();
                }
                return _game;
            }
        }

        /// <summary>現在能不能出點單、收杯子：吧台開著，而且沒有事件、對話、換地點。</summary>
        bool ShouldRun()
        {
            if (_bar == null || !_bar.IsOpen || _bar.Station == null) return false;
            if (E14BarShift.InProgress) return false;
            GameRoot game = Game;
            if (game != null)
            {
                if (game.State != null && game.State.ActiveEvent != null) return false;
                if (game.Dialogue != null && game.Dialogue.IsRunning) return false;
                if (game.Locations != null && game.Locations.IsTransitioning) return false;
            }
            return true;
        }

        /// <summary>馬上出一張點單（測試、除錯用；正式的時機照 <see cref="CafeTablesSpec"/> 的間隔）。</summary>
        public void RequestOrderNow()
        {
            _nextOrderAt = 0f;
        }

        void Update()
        {
            bool run = ShouldRun();
            if (run != _active)
            {
                _active = run;
                if (run) _nextOrderAt = Time.time + Range(X.FirstOrderMin, X.FirstOrderMax);
                else Stop();
            }
            float now = Time.time;
            if (_pickup != null) Advance(_pickup, now);
            if (_active)
            {
                SipServedCups(now);
                if (_nextOrderAt >= 0f && now >= _nextOrderAt && PendingCount < X.MaxOrders) TryCreateOrder(now);
                for (int i = _orders.Count - 1; i >= 0; i--)
                {
                    Order o = _orders[i];
                    if (!o.Done) continue;
                    if (now >= o.RemoveAt) RemoveOrder(o);
                    else if (now <= o.FlipStart + X.FlipSeconds + 0.05f) _dirty = true;
                }
            }
            if (_dirty) Rebuild();
        }

        /// <summary>停下來（事件開始、吧台關上）：點單全部收掉，正在等著端走的杯子留在原地。</summary>
        void Stop()
        {
            if (_pickup != null)
            {
                Restore(_pickup);
                _pickup = null;
            }
            for (int i = _orders.Count - 1; i >= 0; i--) RemoveOrder(_orders[i]);
            _nextOrderAt = -1f;
            _dirty = true;
        }

        // ---- 點單 ----

        void TryCreateOrder(float now)
        {
            if (_tables == null)
            {
                _nextOrderAt = now + X.RetrySeconds;
                return;
            }
            var candidates = new List<(int seat, float weight)>();
            foreach (CafeTables.Diner d in _tables.Diners.Values)
            {
                if (CafeTables.IsDateSeat(d.Seat) || HasOrder(d.Seat)) continue;
                if (_recentlyServed.TryGetValue(d.Seat, out float served) && now - served < X.RecentlyServedSeconds) continue;
                float w = OrderWeight(d);
                if (w > 0f) candidates.Add((d.Seat, w));
            }
            if (candidates.Count == 0)
            {
                _nextOrderAt = now + X.RetrySeconds;
                return;
            }
            candidates.Sort((a, b) => a.seat.CompareTo(b.seat));
            float total = 0f;
            foreach ((int _, float w) in candidates) total += w;
            double roll = _random.NextDouble() * total;
            int seat = candidates[candidates.Count - 1].seat;
            foreach ((int s, float w) in candidates)
            {
                if (roll < w)
                {
                    seat = s;
                    break;
                }
                roll -= w;
            }

            CafeTables.Diner diner = _tables.Diners[seat];
            // 想喝什麼：原本喝濃縮的多半再一杯義式、喝咖啡的多半想試手沖，其他一半一半
            double espressoChance = diner.Drink == CafeDrink.Espresso ? 0.7 : diner.Drink == CafeDrink.Coffee || diner.Drink == CafeDrink.MugCoffee ? 0.4 : 0.5;
            string wanted = _random.NextDouble() < espressoChance ? DrinkTasting.WantEspresso : DrinkTasting.WantPourOver;
            var order = new Order { Id = _nextId++, Seat = seat, Wanted = wanted, Slot = FreeSlot(), CreatedAt = now };
            order.Card = CreateCard(order);
            _orders.Add(order);
            _dirty = true;
            Hint($"新的點單：{CafeTables.TableName(seat)}，一杯{WantedName(wanted)}。");
            _nextOrderAt = now + Range(X.NextOrderMin, X.NextOrderMax);
            OrderPlaced?.Invoke(order);
        }

        /// <summary>誰會加點：杯子空了、快喝完的人最常；喝到一半的偶爾；剛上桌（或剛從吧台端過去）的人不會。</summary>
        static float OrderWeight(CafeTables.Diner d)
        {
            switch (d.Level)
            {
                case DrinkLevel.Empty: return 5f;
                case DrinkLevel.Low: return 4f;
                case DrinkLevel.Half: return 1.5f;
                default: return d.Served ? 0f : 0.3f;
            }
        }

        /// <summary>吧台端過去的那幾杯，隔一段時間往下喝一格（客人桌上看得到；空了就會再點）。</summary>
        void SipServedCups(float now)
        {
            if (_tables == null || _recentlyServed.Count == 0) return;
            List<int> due = null;
            foreach (KeyValuePair<int, float> served in _recentlyServed)
                if (now - served.Value >= X.SipSeconds) (due ??= new List<int>()).Add(served.Key);
            if (due == null) return;
            foreach (int seat in due)
            {
                if (_tables.SipServed(seat)) _recentlyServed[seat] = now;
                else _recentlyServed.Remove(seat);
            }
        }

        bool HasOrder(int seat)
        {
            foreach (Order o in _orders)
                if (!o.Done && o.Seat == seat) return true;
            return false;
        }

        int FreeSlot()
        {
            for (int slot = 0; slot < X.MaxOrders; slot++)
            {
                bool used = false;
                foreach (Order o in _orders)
                    if (o.Slot == slot) used = true;
                if (!used) return slot;
            }
            return 0;
        }

        // 吧台第二輪 B 段：名稱從飲料表來（手沖、義式和以前一樣；拿鐵、卡布、熱可可端上來也叫得出名字）
        static string WantedName(string wanted) => DrinkMenu.ShortName(wanted);

        float Range(float min, float max) => min + (float)_random.NextDouble() * (max - min);

        /// <summary>點單的客人不在了（換了一批客人）：那張點單收掉。</summary>
        void OnTablesArranged()
        {
            if (_tables == null) return;
            for (int i = _orders.Count - 1; i >= 0; i--)
                if (!_orders[i].Done && !_tables.IsOccupied(_orders[i].Seat)) RemoveOrder(_orders[i]);
        }

        void RemoveOrder(Order order)
        {
            _orders.Remove(order);
            if (order.Card != null) Destroy(order.Card.gameObject);
            order.Card = null;
            _dirty = true;
        }

        /// <summary>小卡的按壓目標（看不見的碰撞體）：準心對到時顯示點單的內容，按下去再說一次。</summary>
        OrderCard CreateCard(Order order)
        {
            var go = new GameObject(CardObjectName);
            go.transform.SetParent(_station, false);
            Pose pose = CardPose(order.Slot, 0f);
            go.transform.SetLocalPositionAndRotation(pose.position, pose.rotation);
            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(X.CardWidth, X.CardHeight, 0.01f);
            var card = go.AddComponent<OrderCard>();
            card.Setup(this, order.Id, CardLabel(order));
            return card;
        }

        static string CardLabel(Order order)
        {
            if (!order.Done) return $"點單：{CafeTables.TableName(order.Seat)}・一杯{WantedName(order.Wanted)}";
            return $"點單（已送出）：{CafeTables.TableName(order.Seat)}・{GradeName(order.Result)}";
        }

        /// <summary>小卡被按下去：再說一次點單的內容（或結果）。</summary>
        internal void ShowDetails(int orderId)
        {
            Order order = _orders.Find(o => o.Id == orderId);
            if (order == null) return;
            if (!order.Done) Hint($"{CafeTables.TableName(order.Seat)}點了一杯{WantedName(order.Wanted)}。做好放到出杯的位置就會送過去。");
            else Hint($"{CafeTables.TableName(order.Seat)}：{Comment(order.Result, order.Wanted, order.Matched)}");
        }

        // ---- 放到出杯的位置 ----

        void OnServed(ServingSpot spot, Cup cup)
        {
            if (!_active || cup == null || _pickup != null) return;
            if (!cup.HasDrink)
            {
                Hint("杯子是空的：做好一杯再端上來。");
                return;
            }
            if (cup.Result == null)
            {
                Hint("這杯好像還沒煮好：等它做完再放上來。");
                return;
            }
            Order order = OrderFor(cup);
            _pickup = new Pickup
            {
                Cup = cup,
                Spot = spot,
                Order = order,
                At = Time.time + (order != null ? PickupDelay : UnorderedDelay),
                Result = cup.Result,
                Source = cup.Source,
                Mug = cup.Height > BaristaLayout.GroupCupClearance,
            };
            if (order != null) Hint($"送去{CafeTables.TableName(order.Seat)}……");
        }

        /// <summary>這一杯要送給哪一張點單：先找點的就是這一種的（最早的那張），沒有就給最早的那張（點義式、端手沖，客人照樣收下）。</summary>
        Order OrderFor(Cup cup)
        {
            Order first = null, match = null;
            foreach (Order o in _orders)
            {
                if (o.Done) continue;
                if (first == null || o.CreatedAt < first.CreatedAt) first = o;
                if (DrinkTasting.IsWhatSheWanted(cup.Result, cup.Source, o.Wanted) && (match == null || o.CreatedAt < match.CreatedAt)) match = o;
            }
            return match ?? first;
        }

        void Advance(Pickup p, float now)
        {
            if (!p.Fading)
            {
                if (now < p.At) return;
                // 等的時候又被拿起來了（或吧台的流程收走了）：不端了，點單還在
                if (p.Cup == null || p.Cup.IsHeld || p.Spot == null || p.Spot.Cup != p.Cup)
                {
                    _pickup = null;
                    return;
                }
                p.Fading = true;
                p.FadeStart = now;
                p.Cup.SetColliders(false);
                BeginFade(p);
                return;
            }
            float t = FadeSeconds <= 0f ? 1f : Mathf.Clamp01((now - p.FadeStart) / FadeSeconds);
            SetAlpha(p, 1f - t);
            if (t < 1f) return;
            Restore(p);
            _pickup = null;
            if (p.Cup != null)
            {
                p.Cup.Empty();
                p.Cup.ReturnHomeNow();
                p.Cup.SetColliders(true);
            }
            Complete(p, now);
        }

        void Complete(Pickup p, float now)
        {
            Order order = p.Order != null && _orders.Contains(p.Order) && !p.Order.Done ? p.Order : null;
            SeatSpot seat = null;
            if (order != null && _tables != null && _tables.IsOccupied(order.Seat))
            {
                _tables.ServeDrink(order.Seat, TableDrinkFor(p));
                seat = _tables.SeatSpotOf(order.Seat);
                order.Done = true;
                order.Result = p.Result;
                order.Matched = DrinkTasting.IsWhatSheWanted(p.Result, p.Source, order.Wanted);
                order.FlipStart = now;
                order.RemoveAt = now + X.FlipSeconds + ResultSeconds;
                if (order.Card != null) order.Card.SetLabel(CardLabel(order));
                _recentlyServed[order.Seat] = now;
                SyncTallyDay();
                s_Cups++;
                if (p.Result != null && p.Result.Grade == DrinkGrade.Great) s_Great++;
                _dirty = true;
                Hint($"{CafeTables.TableName(order.Seat)}：{Comment(p.Result, order.Wanted, order.Matched)}（今天出了 {s_Cups} 杯，很棒 {s_Great} 杯）");
                // 剛送完一杯，下一張點單不會馬上來
                _nextOrderAt = Mathf.Max(_nextOrderAt, now + X.NextOrderMin * 0.5f);
                Served?.Invoke(p.Result, seat, true);
                return;
            }
            Hint("現在沒有點單。這杯就自己喝吧。");
            Served?.Invoke(p.Result, null, false);
        }

        /// <summary>
        /// 端到客人桌上的那一杯長什麼樣子（吧台第二輪 B 段：拿鐵、卡布是拿鐵的杯子；美式、熱可可是馬克杯；其他照杯子的高度，和以前一樣）。
        /// 卡布、熱可可、冰飲自己的桌上外觀是下一段（點單 2.0）的事。
        /// </summary>
        static CafeDrink TableDrinkFor(Pickup p)
        {
            switch (p.Result != null ? p.Result.Kind : DrinkKind.Other)
            {
                case DrinkKind.Latte:
                case DrinkKind.Cappuccino:
                    return CafeDrink.Latte;
                case DrinkKind.Americano:
                case DrinkKind.HotCocoa:
                case DrinkKind.PourOver:
                    return CafeDrink.MugCoffee;
                case DrinkKind.Espresso:
                    return p.Mug ? CafeDrink.MugCoffee : CafeDrink.Espresso;
                default:
                    return p.Mug ? CafeDrink.MugCoffee : CafeDrink.Espresso;
            }
        }

        // ---- 淡出（端走） ----

        void BeginFade(Pickup p)
        {
            p.Saved.Clear();
            foreach (Renderer r in p.Cup.GetComponentsInChildren<Renderer>())
            {
                Material[] original = r.sharedMaterials;
                var faded = new Material[original.Length];
                bool any = false;
                for (int i = 0; i < original.Length; i++)
                {
                    faded[i] = FadeCopy(original[i]);
                    any |= faded[i] != original[i];
                }
                if (!any) continue;
                p.Saved.Add((r, original));
                r.sharedMaterials = faded;
            }
        }

        /// <summary>半透明的複本（URP Lit 才做得到；其他的材質原樣回傳，淡出結束時直接收走）。第一次用時建立，之後重複用。</summary>
        Material FadeCopy(Material source)
        {
            if (source == null || !source.HasProperty("_Surface") || !source.HasProperty("_BaseColor")) return source;
            if (_fadeCopies.TryGetValue(source, out Material copy) && copy != null) return copy;
            copy = new Material(source) { name = source.name + "（淡出）" };
            copy.SetFloat("_Surface", 1f);
            copy.SetFloat("_Blend", 0f);
            copy.SetOverrideTag("RenderType", "Transparent");
            copy.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            copy.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            copy.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            copy.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            copy.SetFloat("_ZWrite", 0f);
            copy.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            copy.renderQueue = (int)RenderQueue.Transparent;
            if (_owned != null) _owned.Add(copy);
            _fadeCopies[source] = copy;
            return copy;
        }

        void SetAlpha(Pickup p, float alpha)
        {
            foreach ((Renderer r, Material[] original) in p.Saved)
            {
                if (r == null) continue;
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null || !m.HasProperty("_BaseColor")) continue;
                    Color c = m.GetColor("_BaseColor");
                    c.a = alpha;
                    m.SetColor("_BaseColor", c);
                }
            }
        }

        static void Restore(Pickup p)
        {
            foreach ((Renderer r, Material[] original) in p.Saved)
                if (r != null) r.sharedMaterials = original;
            p.Saved.Clear();
            if (p.Cup != null && !p.Cup.IsHeld) p.Cup.SetColliders(true);
        }

        // ---- 短評 ----

        static string GradeName(DrinkResult result)
        {
            if (result == null) return "已送出";
            return result.Grade == DrinkGrade.Great ? "很棒" : result.Grade == DrinkGrade.Good ? "不錯" : "有點可惜";
        }

        /// <summary>
        /// 結果的小卡上那一句短評（照這一杯的結果，和 E14 她的感想同一套判斷）：很棒／不錯（偏酸、偏苦、很順口）／可惜（說出最主要的原因）。
        /// 點的和端的不一樣時先說一句（客人照樣收下）。
        /// </summary>
        public static string Comment(DrinkResult result, string wanted, bool matched)
        {
            string prefix = matched ? string.Empty : $"點的是{WantedName(wanted)}，送去的是{(result != null ? DrinkMenu.ShortName(DrinkMenu.IdForKind(result.Kind)) : "義式")}——客人還是收下了。";
            if (result == null) return prefix + "客人收下了。";
            bool milk = result.Kind == DrinkKind.Latte || result.Kind == DrinkKind.Cappuccino || result.Kind == DrinkKind.HotCocoa;
            switch (result.Grade)
            {
                case DrinkGrade.Great:
                    if (milk) return prefix + (result.Kind == DrinkKind.HotCocoa ? "很棒！暖到手心裡。" : "很棒！好綿的奶泡。");
                    return prefix + (result.Kind == DrinkKind.Espresso ? "很棒！一點都不刺，最後帶一點甜。" : "很棒！味道很乾淨，香氣一直留著。");
                case DrinkGrade.Good:
                    if (result.Taste == DrinkTaste.Sour) return prefix + "不錯，稍微偏酸。";
                    if (result.Taste == DrinkTaste.Bitter) return prefix + "不錯，尾巴有一點苦。";
                    return prefix + "不錯，很順口。";
                default:
                    if (result.Has(DrinkNotes.TooHot)) return prefix + "可惜，太燙了（牛奶的甜味不見了）。";
                    if (result.Has(DrinkNotes.NotHot)) return prefix + "可惜，有點涼了。";
                    if (result.Has(DrinkNotes.Lumpy)) return prefix + "可惜，底下有粉沒化開。";
                    if (result.Has(DrinkNotes.ThinFoam)) return prefix + "可惜，奶泡太少了。";
                    if (result.Has(DrinkNotes.ThickFoam)) return prefix + "可惜，喝到的都是泡。";
                    if (result.Has(DrinkNotes.Spilled)) return prefix + "可惜，味道有點淡（剛剛灑出來了）。";
                    if (result.Has(DrinkNotes.NoBloom)) return prefix + "可惜，有點澀（一開始沒有悶蒸）。";
                    if (result.Has(DrinkNotes.TooFast) || result.Has(DrinkNotes.TooCoarse)) return prefix + "偏酸了（流得太快）。";
                    if (result.Has(DrinkNotes.TooSlow) || result.Has(DrinkNotes.TooFine)) return prefix + "偏苦了（滴了太久）。";
                    if (result.Has(DrinkNotes.UnderDosed)) return prefix + "味道有點薄（粉不夠）。";
                    if (result.Has(DrinkNotes.LightTamp) || result.Has(DrinkNotes.UnevenTamp)) return prefix + "有點水水的（粉餅沒有壓平）。";
                    if (result.Has(DrinkNotes.TooLittle)) return prefix + "只有一點點，很濃。";
                    if (result.Has(DrinkNotes.TooMuch)) return prefix + "太大杯，味道被沖淡了。";
                    if (result.Has(DrinkNotes.UnevenPour)) return prefix + "味道有點散（水沒有均勻地注在粉上）。";
                    if (result.Taste == DrinkTaste.Sour) return prefix + "偏酸了。";
                    if (result.Taste == DrinkTaste.Bitter) return prefix + "偏苦了。";
                    return prefix + "這杯有點可惜。";
            }
        }

        void Hint(string text)
        {
            LastHint = text;
            GameRoot game = Game;
            if (game != null && game.Dialogue != null && game.Dialogue.View != null) game.Dialogue.View.ShowHint(text, X.HintSeconds);
        }

        void SyncTallyDay()
        {
            GameRoot game = Game;
            int day = game != null && game.State != null ? game.State.Clock.Day : 0;
            if (day == s_TallyDay) return;
            s_TallyDay = day;
            s_Cups = 0;
            s_Great = 0;
        }

        // ---- 外觀：單夾、小卡、小黑板（合併成一個網格，吧台座標） ----

        /// <summary>第 slot 格的小卡（翻面 flip 度）在吧台座標裡的位置和朝向：正面朝站在吧台裡的人（−Z），往後仰。</summary>
        static Pose CardPose(int slot, float flip)
        {
            Vector3 h = X.HolderPosition;
            float x = h.x + (slot - (X.MaxOrders - 1) / 2f) * X.CardSpacing;
            Quaternion rotation = Quaternion.Euler(X.CardTilt, 0f, 0f) * Quaternion.Euler(0f, flip, 0f);
            Vector3 bottom = new Vector3(x, X.HolderSize.y - 0.006f, h.z);
            return new Pose(bottom + rotation * new Vector3(0f, X.CardHeight / 2f, 0f), rotation);
        }

        void Rebuild()
        {
            _dirty = false;
            if (_mesh == null) return;
            _kit.Clear();
            BuildHolder(_kit);
            BuildTally(_kit, CupsToday, GreatToday);
            float now = Time.time;
            foreach (Order o in _orders)
            {
                float flip = o.Done ? Mathf.SmoothStep(0f, 180f, Mathf.Clamp01((now - o.FlipStart) / X.FlipSeconds)) : 0f;
                Pose pose = CardPose(o.Slot, flip);
                BuildCard(_kit, pose, o);
                if (o.Card != null) o.Card.transform.SetLocalPositionAndRotation(pose.position, pose.rotation);
            }
            _kit.WriteTo(_mesh);
        }

        static Vector2 P(int color) => C.Uv(color);

        static void BuildHolder(RestaurantMeshKit k)
        {
            Vector3 h = X.HolderPosition;
            Vector3 s = X.HolderSize;
            k.Box(h + Vector3.up * (s.y / 2f), Quaternion.identity, s, P(C.Wood));
            // 頂上的一條夾縫和每一格的金屬夾
            k.Box(h + Vector3.up * (s.y + 0.0004f), Quaternion.identity, new Vector3(s.x - 0.010f, 0.0008f, 0.004f), P(C.Ink));
            for (int slot = 0; slot < X.MaxOrders; slot++)
            {
                float x = h.x + (slot - (X.MaxOrders - 1) / 2f) * X.CardSpacing;
                k.Box(new Vector3(x, s.y + 0.004f, h.z - 0.004f), Quaternion.identity, new Vector3(0.016f, 0.008f, 0.003f), P(C.Clip));
            }
        }

        /// <summary>累計的小黑板：木框、黑板面；上一排白色的粉筆記號（每一杯一筆，五筆一組：四直一斜）、下一排金色的點（很棒的杯數）。</summary>
        static void BuildTally(RestaurantMeshKit k, int cups, int great)
        {
            Quaternion r = Quaternion.Euler(X.TallyTilt, 0f, 0f);
            Vector3 bottom = X.TallyPosition;
            float w = X.TallyWidth, h = X.TallyHeight;
            Vector3 center = bottom + r * new Vector3(0f, h / 2f, 0f);
            k.Box(center, r, new Vector3(w, h, 0.006f), P(C.Wood));
            k.Box(center + r * new Vector3(0f, 0f, -0.0032f), r, new Vector3(w - 0.010f, h - 0.010f, 0.0008f), P(C.Slate));
            // 後面的支架（斜撐在檯面上）
            k.Box(bottom + new Vector3(0f, h * 0.38f, 0.020f), Quaternion.Euler(-24f, 0f, 0f), new Vector3(0.010f, h * 0.80f, 0.004f), P(C.Wood));
            Vector3 face = center + r * new Vector3(0f, 0f, -0.0040f);
            float left = -w / 2f + 0.010f;
            // 每五筆一組（四直一斜），一排兩組；很棒的杯數是下面一排金色的點
            int marks = Mathf.Min(cups, X.TallyMaxMarks);
            for (int i = 0; i < marks; i++)
            {
                int group = i / 5, inGroup = i % 5;
                float gx = left + (group % 2) * 0.026f;
                float gy = h * 0.22f - (group / 2) * 0.020f;
                if (inGroup < 4)
                    k.Box(face + r * new Vector3(gx + inGroup * 0.0042f, gy, 0f), r, new Vector3(0.0016f, 0.015f, 0.0006f), P(C.Chalk));
                else
                    k.Box(face + r * new Vector3(gx + 0.0063f, gy, 0f), r * Quaternion.Euler(0f, 0f, -60f), new Vector3(0.0016f, 0.019f, 0.0006f), P(C.Chalk));
            }
            int dots = Mathf.Min(great, 10);
            for (int i = 0; i < dots; i++)
                k.Box(face + r * new Vector3(left + 0.002f + i * 0.0052f, -h * 0.30f, 0f), r * Quaternion.Euler(0f, 0f, 45f), new Vector3(0.0030f, 0.0030f, 0.0006f), P(C.Gold));
        }

        /// <summary>
        /// 一張小卡：紙、正面（飲料的圖示、店裡的平面圖和點單的那一桌）、背面（結果：◎ 很棒、○ 不錯、△ 可惜）。
        /// 卡片自己的座標：x 往右（從正面看）、y 往上、z 往卡片的背面；正面的圖案貼在 −z 那一面。
        /// </summary>
        static void BuildCard(RestaurantMeshKit k, Pose pose, Order order)
        {
            Quaternion r = pose.rotation;
            Vector3 c = pose.position;
            k.Box(c, r, new Vector3(X.CardWidth, X.CardHeight, X.CardThickness), P(C.Card));
            float front = -(X.CardThickness / 2f + 0.00025f);
            // 正面：上半是飲料的圖示
            var icon = new Vector2(0f, X.CardHeight * 0.22f);
            if (order.Wanted == DrinkTasting.WantPourOver)
            {
                // 濾杯（往下變窄的三層）、下面的杯子
                Mark(k, c, r, front, icon + new Vector2(0f, 0.012f), new Vector2(0.024f, 0.0042f), C.Ink);
                Mark(k, c, r, front, icon + new Vector2(0f, 0.0072f), new Vector2(0.018f, 0.0042f), C.Ink);
                Mark(k, c, r, front, icon + new Vector2(0f, 0.0026f), new Vector2(0.011f, 0.0040f), C.Ink);
                Mark(k, c, r, front, icon + new Vector2(0f, -0.0075f), new Vector2(0.016f, 0.0105f), C.Ink);
                Mark(k, c, r, front, icon + new Vector2(0.0102f, -0.0072f), new Vector2(0.0042f, 0.0060f), C.Ink);
            }
            else
            {
                // 小杯子、把手、杯碟
                Mark(k, c, r, front, icon + new Vector2(-0.002f, 0.0010f), new Vector2(0.016f, 0.0130f), C.Ink);
                Mark(k, c, r, front, icon + new Vector2(0.0085f, 0.0020f), new Vector2(0.0045f, 0.0065f), C.Ink);
                Mark(k, c, r, front, icon + new Vector2(0f, -0.0072f), new Vector2(0.027f, 0.0022f), C.Ink);
            }
            // 正面：下半是店裡的平面圖（站在吧台裡看：上面是西窗、左邊是店門），點單的那一桌是橘色
            var plan = new Vector2(0f, -X.CardHeight * 0.20f);
            const float planW = 0.054f;
            float scale = planW / CafeSpec.Depth;
            float planH = CafeSpec.Width * scale;
            Vector2 Map(float x, float z) => plan + new Vector2((z - CafeSpec.Depth / 2f) * scale, -x * scale);
            // 房間的外框
            Mark(k, c, r, front, plan + new Vector2(0f, planH / 2f), new Vector2(planW + 0.0012f, 0.0010f), C.PlanGray);
            Mark(k, c, r, front, plan - new Vector2(0f, planH / 2f), new Vector2(planW + 0.0012f, 0.0010f), C.PlanGray);
            Mark(k, c, r, front, plan + new Vector2(planW / 2f, 0f), new Vector2(0.0010f, planH), C.PlanGray);
            Mark(k, c, r, front, plan - new Vector2(planW / 2f, 0f), new Vector2(0.0010f, planH), C.PlanGray);
            // 吧台（L 形）
            CafeSpec.Footprint west = CafeSpec.CounterWest, south = CafeSpec.CounterSouth;
            Mark(k, c, r, front, Map((west.XMin + west.XMax) / 2f, (west.ZMin + west.ZMax) / 2f), new Vector2(west.SizeZ * scale, west.SizeX * scale), C.PlanGray);
            Mark(k, c, r, front, Map((south.XMin + south.XMax) / 2f, (south.ZMin + south.ZMax) / 2f), new Vector2(south.SizeZ * scale, south.SizeX * scale), C.PlanGray);
            int table = CafeTables.TableOf(order.Seat);
            for (int t = 0; t < CafeSpec.Tables.Length; t++)
            {
                Vector3 tc = CafeSpec.Tables[t].TableCenter;
                bool mine = t == table;
                float size = mine ? 0.0062f : 0.0040f;
                Mark(k, c, r, front, Map(tc.x, tc.z), new Vector2(size, size), mine ? C.Highlight : C.PlanGray);
            }
            if (!order.Done) return;
            // 背面：結果（從背面看，x 是反過來的）
            float back = X.CardThickness / 2f + 0.00025f;
            Vector2 mid = new Vector2(0f, X.CardHeight * 0.05f);
            DrinkGrade grade = order.Result != null ? order.Result.Grade : DrinkGrade.Good;
            if (grade == DrinkGrade.Great)
            {
                Ring(k, c, r, back, mid, 0.0170f, C.Red);
                Ring(k, c, r, back, mid, 0.0105f, C.Red);
            }
            else if (grade == DrinkGrade.Good) Ring(k, c, r, back, mid, 0.0150f, C.Ink);
            else
            {
                const float side = 0.030f;
                float hgt = side * 0.866f;
                Vector2 top = mid + new Vector2(0f, hgt * 0.6f), bl = mid + new Vector2(-side / 2f, -hgt * 0.4f), br = mid + new Vector2(side / 2f, -hgt * 0.4f);
                Line(k, c, r, back, top, bl, C.Ink);
                Line(k, c, r, back, bl, br, C.Ink);
                Line(k, c, r, back, br, top, C.Ink);
            }
            // 點的和端的不一樣：右下角一個小小的橘點
            if (!order.Matched) Mark(k, c, r, back, new Vector2(-0.020f, -X.CardHeight * 0.36f), new Vector2(0.006f, 0.006f), C.Highlight);
        }

        /// <summary>卡片上的一小塊（貼在卡片的面上；z 是正面或背面）。</summary>
        static void Mark(RestaurantMeshKit k, Vector3 c, Quaternion r, float z, Vector2 at, Vector2 size, int color)
        {
            k.Box(c + r * new Vector3(at.x, at.y, z), r, new Vector3(size.x, size.y, 0.0003f), P(color));
        }

        static void Line(RestaurantMeshKit k, Vector3 c, Quaternion r, float z, Vector2 a, Vector2 b, int color)
        {
            Vector2 d = b - a;
            float angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            Vector2 m = (a + b) / 2f;
            k.Box(c + r * new Vector3(m.x, m.y, z), r * Quaternion.Euler(0f, 0f, angle), new Vector3(d.magnitude + 0.0016f, 0.0018f, 0.0003f), P(color));
        }

        static void Ring(RestaurantMeshKit k, Vector3 c, Quaternion r, float z, Vector2 center, float radius, int color)
        {
            const int segments = 20;
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2f / segments, a1 = (i + 1) * Mathf.PI * 2f / segments;
                Line(k, c, r, z, center + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * radius, center + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * radius, color);
            }
        }
    }

    /// <summary>
    /// 單夾上一張點單的按壓目標（看不見的碰撞體）：準心對到時畫面上顯示點單的內容（「點單：西3桌・一杯手沖」），按下去再說一次。
    /// 它不是器材、也不是角色：按它不會改變任何狀態。
    /// </summary>
    public sealed class OrderCard : MonoBehaviour, IPressable
    {
        CafeOrders _owner;
        string _label = "點單";

        public int OrderId { get; private set; }
        public string InteractableName => _label;

        public void Setup(CafeOrders owner, int orderId, string label)
        {
            _owner = owner;
            OrderId = orderId;
            _label = label;
        }

        public void SetLabel(string label)
        {
            _label = label;
        }

        public void OnPressed()
        {
            if (_owner != null) _owner.ShowDetails(OrderId);
        }
    }
}
