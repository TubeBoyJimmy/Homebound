using System;
using System.Collections.Generic;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Passengers;
using P = Homebound.Runtime.Locations.RestaurantMealPieces;
using S = Homebound.Runtime.Locations.RestaurantSpec;
using X = Homebound.Runtime.Locations.RestaurantTablesSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 餐廳客人桌上的東西（第八批）：有客人坐的位置，面前就有一份主菜（六道洋食之一），有的人另外有濃湯、沙拉、白飯或麵包、果汁；
    /// 吃完的人盤子上剩一點醬汁、刀叉併在一起；飯後的人盤子收走了，換成咖啡、紅茶和甜點。
    /// 沒人坐的位置照舊（餐墊、餐巾、刀叉、水杯）；約會的那一桌永遠不動（餐具、餐巾固定在 RestaurantProps，餐點由 E17 自己上）。
    /// <list type="bullet">
    /// <item>東西跟著客人走：每一幀看背景乘客系統（<see cref="PassengerCrowd"/>，只讀哪幾位乘客坐在哪個座位），換人數、換一天時跟著重排。</item>
    /// <item>同一桌的人（一起來的）進度差不多：剛上菜、吃到一半、吃完了、飯後（<see cref="RestaurantTablesSpec.StageWeights"/>）；偶爾有一個人快一點或慢一點。</item>
    /// <item>吃飯的時候餐巾拿去用了（不在桌上），用過的刀叉放在盤子上，沒用到的留在餐墊上；吃完、收走的時候照真的順序。</item>
    /// <item>用固定的亂數種子（存檔種子＋乘客系統用的那一天＋桌子、座位），同一天進來兩次看到的一樣。</item>
    /// <item>擺放不超出桌緣、不重疊（<see cref="TabletopSpace"/>）；兩個人面對面時，自己的東西不伸進對面那一半；四人桌不伸到隔壁那個人的範圍。</item>
    /// <item>效能：合併成五個網格（白瓷、食物、玻璃、餐具、餐巾），五個 Draw Call；重排時寫回同一組網格，數量不變。</item>
    /// </list>
    /// 掛在地點的根物件上，由 RestaurantLocation 建。
    /// </summary>
    public sealed class RestaurantTables : MonoBehaviour
    {
        public const string GroupName = "客人桌上的東西";

        /// <summary>一桌吃到哪裡。</summary>
        public enum Stage { JustServed, Eating, Finished, AfterMeal }

        /// <summary>一位客人桌上有什麼（排出來的結果）。</summary>
        public sealed class Diner
        {
            public int Seat;
            public int Table;
            public Stage Stage;
            public RestaurantMeal Meal;
            public EatenState MealState;
            public bool HasSide;
            public RestaurantSide Side;
            public bool HasCold;
            public bool Juice;
            public bool HasHot;
            public bool Tea;
            public DrinkLevel HotLevel;
            public bool HasDessert;
            public RestaurantDessert Dessert;
            public EatenState DessertState;
        }

        readonly Dictionary<SeatSpot, int> _seatOf = new Dictionary<SeatSpot, int>();
        readonly List<TabletopItem> _items = new List<TabletopItem>();
        readonly Dictionary<int, Diner> _diners = new Dictionary<int, Diner>();
        readonly SortedSet<int> _occupied = new SortedSet<int>();
        readonly int[] _partner = new int[S.Seats.Length];
        TabletopLayer _layer;
        P _pieces;
        LocationRoot _root;
        GameRoot _game;
        float _nextFind;
        bool _arranged;
        ulong _mask;
        int _seed;
        int _day;

        public IReadOnlyList<TabletopItem> Items => _items;
        public IReadOnlyCollection<int> Occupied => _occupied;
        public IReadOnlyDictionary<int, Diner> Diners => _diners;
        public TabletopLayer Layer => _layer;
        public P Pieces => _pieces;
        public int Seed => _seed;
        public int Day => _day;
        public event Action Arranged;
        /// <summary>true（預設）：每一幀跟著背景乘客系統重排；測試自己指定座位時設成 false。</summary>
        public bool FollowPassengers { get; set; } = true;

        public static RestaurantTables Current => LocationRoot.Current != null ? LocationRoot.Current.GetComponent<RestaurantTables>() : null;

        public void Setup(LocationRoot root, Transform parent, ApartmentOwnedAssets owned, RestaurantMaterials m)
        {
            _root = root;
            _pieces = new P();
            _layer = new TabletopLayer(parent, GroupName, new[] { m.Ceramic, m.Food, m.GlassWare, m.Cutlery, m.Napkin }, owned);
            foreach (SeatSpot spot in root.GetComponentsInChildren<SeatSpot>(true))
            {
                int index = SpecSeatAt(spot.SitPosition);
                if (index >= 0) _seatOf[spot] = index;
            }
            // 面對面的那個座位：同一張桌子、面向相反、左右的位置一樣
            for (int i = 0; i < S.Seats.Length; i++)
            {
                _partner[i] = -1;
                for (int j = 0; j < S.Seats.Length; j++)
                {
                    if (i == j || S.Seats[i].TableName != S.Seats[j].TableName) continue;
                    if (Vector3.Dot(S.Seats[i].Facing, S.Seats[j].Facing) > -0.9f) continue;
                    float lateral = Mathf.Abs(Vector3.Dot(S.Seats[j].Center - S.Seats[i].Center, S.Seats[i].Right));
                    if (lateral < 0.10f) _partner[i] = j;
                }
            }
            // 沒有客人的時候，桌上照樣有每個座位的餐巾和刀叉（和以前一模一樣）
            Rebuild();
        }

        public static int SpecSeatAt(Vector3 sitPosition)
        {
            for (int i = 0; i < S.Seats.Length; i++)
            {
                Vector3 c = S.Seats[i].Center;
                if (new Vector2(c.x - sitPosition.x, c.z - sitPosition.z).sqrMagnitude < 0.02f * 0.02f) return i;
            }
            return -1;
        }

        public bool IsOccupied(int seat) => _occupied.Contains(seat);
        public int SeatIndexOf(SeatSpot spot) => spot != null && _seatOf.TryGetValue(spot, out int i) ? i : -1;
        public int PartnerOf(int seat) => seat >= 0 && seat < _partner.Length ? _partner[seat] : -1;
        public static bool IsDateSeat(int seat) => seat >= 0 && seat < S.Seats.Length && S.Seats[seat].IsDate;
        public static int TableOf(int seat)
        {
            for (int t = 0; t < S.Tables.Length; t++)
                if (S.Tables[t].Name == S.Seats[seat].TableName) return t;
            return -1;
        }

        // ---- 跟著背景乘客重排 ----

        void LateUpdate()
        {
            if (!FollowPassengers) return;
            if (_game == null)
            {
                if (Time.unscaledTime < _nextFind) return;
                _nextFind = Time.unscaledTime + 1f;
                _game = FindAnyObjectByType<GameRoot>();
                if (_game == null) return;
            }
            PassengerCrowd crowd = _game.Passengers;
            ulong mask = 0;
            if (crowd != null && crowd.Location == _root)
            {
                IReadOnlyList<CharacterBody> passengers = crowd.Passengers;
                for (int i = 0; i < passengers.Count; i++)
                {
                    CharacterBody body = passengers[i];
                    if (body != null && body.Seat != null && _seatOf.TryGetValue(body.Seat, out int seat)) mask |= 1UL << seat;
                }
            }
            int seed = _game.State != null ? _game.State.Seed : 0;
            int day = _game.Locations != null && _game.Locations.PassengerSeedDay.HasValue ? _game.Locations.PassengerSeedDay.Value
                : _game.State != null ? _game.State.Clock.Day : 0;
            if (_arranged && mask == _mask && seed == _seed && day == _day) return;
            var seats = new List<int>();
            for (int i = 0; i < S.Seats.Length; i++)
                if ((mask & (1UL << i)) != 0) seats.Add(i);
            Arrange(seats, seed, day);
        }

        /// <summary>照這幾個有客人的座位重排（同樣的座位、種子、那一天，結果一定一樣）。</summary>
        public void Arrange(IEnumerable<int> occupiedSeats, int seed, int day)
        {
            _occupied.Clear();
            ulong mask = 0;
            if (occupiedSeats != null)
            {
                foreach (int s in occupiedSeats)
                {
                    if (s < 0 || s >= S.Seats.Length || IsDateSeat(s)) continue;
                    _occupied.Add(s);
                    mask |= 1UL << s;
                }
            }
            _mask = mask;
            _seed = seed;
            _day = day;
            _arranged = true;
            Rebuild();
        }

        void Rebuild()
        {
            _items.Clear();
            _diners.Clear();
            _layer.Clear();
            for (int t = 0; t < S.Tables.Length; t++)
            {
                S.Table table = S.Tables[t];
                if (table.IsDate) continue;
                var seats = new List<int>();
                for (int i = 0; i < S.Seats.Length; i++)
                    if (S.Seats[i].TableName == table.Name) seats.Add(i);
                TabletopSpace space = SpaceFor(table, seats);

                DeterministicRandom tableRng = DeterministicRandom.For(_seed, _day, "restaurant-table:" + t);
                var stage = (Stage)CafeTables.Pick(tableRng, X.StageWeights);
                var plans = new List<Diner>();
                foreach (int s in seats)
                {
                    if (!_occupied.Contains(s)) continue;
                    DeterministicRandom rng = DeterministicRandom.For(_seed, _day, "restaurant-seat:" + s);
                    plans.Add(Plan(rng, s, t, stage));
                }
                // 第一輪：每個座位一定要有的東西（沒人的座位：餐巾和刀叉；有人的：主菜、留在餐墊上的刀叉、還沒用的餐巾）
                foreach (int s in seats)
                {
                    if (_occupied.Contains(s)) continue;
                    var frame = new Frame(S.Seats[s], _partner[s] >= 0 && _occupied.Contains(_partner[s]));
                    PutNeat(space, frame, t, s, napkin: true, fork: true, knife: true, spoon: true);
                    // 空位的整塊餐墊：別人的配菜、飲料不能擺上去（看起來會像空位上擺了一碗湯）
                    var setting = new RestaurantProps.Setting(S.Seats[s]);
                    space.AddObstacle(setting.Center, new Vector2(RestaurantProps.PlacematWidth / 2f, setting.MatDepth / 2f), S.Seats[s].Right);
                }
                foreach (Diner d in plans) PlaceRequired(d, space);
                // 第二輪：放得下才放的東西（配菜、飲料、甜點）
                foreach (Diner d in plans)
                {
                    DeterministicRandom rng = DeterministicRandom.For(_seed, _day, "restaurant-extra:" + d.Seat);
                    PlaceExtras(d, space, rng);
                    _diners[d.Seat] = d;
                }
            }
            _layer.Apply();
            Arranged?.Invoke();
        }

        /// <summary>桌面的範圍，和桌上本來就有的東西：每個座位的水杯、桌子中間的花瓶和鹽罐。</summary>
        static TabletopSpace SpaceFor(S.Table table, List<int> seats)
        {
            S.Footprint f = table.Footprint;
            var space = new TabletopSpace(Rect.MinMaxRect(f.XMin, f.ZMin, f.XMax, f.ZMax), X.EdgeMargin);
            foreach (int s in seats)
            {
                var setting = new RestaurantProps.Setting(S.Seats[s]);
                space.AddObstacle(setting.GlassPosition, RestaurantProps.TumblerRadius);
            }
            RestaurantProps.CenterpieceArea(table, out Vector3 center, out Vector2 half);
            space.AddObstacle(center, half, Vector3.right);
            return space;
        }

        /// <summary>這位客人點了什麼、吃到哪裡（亂數抽的次數固定）。</summary>
        Diner Plan(DeterministicRandom rng, int seat, int table, Stage tableStage)
        {
            var d = new Diner { Seat = seat, Table = table, Stage = tableStage };
            // 偶爾有一個人快一點（已經吃完）或慢一點（還在吃）
            bool own = rng.Chance(X.OwnPaceChance);
            bool faster = rng.Chance(0.5);
            if (own)
            {
                if (faster && tableStage < Stage.AfterMeal) d.Stage = tableStage + 1;
                else if (!faster && tableStage > Stage.JustServed) d.Stage = tableStage - 1;
            }
            d.Meal = (RestaurantMeal)CafeTables.Pick(rng, X.MealWeights);
            d.MealState = d.Stage == Stage.JustServed ? EatenState.Fresh : d.Stage == Stage.Eating ? EatenState.Half : EatenState.Done;
            bool soup = rng.Chance(X.SoupChance), salad = rng.Chance(X.SaladChance), rice = rng.Chance(X.RiceChance), bread = rng.Chance(X.BreadChance);
            if (d.Meal == RestaurantMeal.HamburgSteak || d.Meal == RestaurantMeal.EbiFry)
            {
                d.HasSide = rice || soup;
                d.Side = rice ? RestaurantSide.Rice : RestaurantSide.Soup;
            }
            else if (d.Meal == RestaurantMeal.Gratin)
            {
                d.HasSide = bread || salad;
                d.Side = bread ? RestaurantSide.Bread : RestaurantSide.Salad;
            }
            else
            {
                d.HasSide = soup || salad;
                d.Side = soup ? RestaurantSide.Soup : RestaurantSide.Salad;
            }
            d.HasCold = rng.Chance(X.ColdDrinkChance);
            d.Juice = rng.Chance(0.5);
            d.HasHot = rng.Chance(X.AfterMealDrinkChance);
            d.Tea = rng.Chance(X.TeaShare);
            d.HotLevel = rng.Chance(0.55) ? DrinkLevel.Full : DrinkLevel.Half;
            d.HasDessert = rng.Chance(X.DessertChance);
            d.Dessert = (RestaurantDessert)CafeTables.Pick(rng, X.DessertWeights);
            d.DessertState = rng.Chance(0.6) ? EatenState.Fresh : EatenState.Half;
            // 階段決定哪些東西還在桌上：配菜和冷飲在吃飯的時候、咖啡和甜點在飯後
            if (d.Stage == Stage.AfterMeal) d.HasSide = d.HasCold = false;
            else d.HasHot = d.HasDessert = false;
            if (d.Stage == Stage.Finished) d.HasSide = false;
            return d;
        }

        /// <summary>主菜（飯後就沒有）、留在餐墊上的刀叉、還沒用的餐巾。這些一定放得下（位置是固定的）。</summary>
        void PlaceRequired(Diner d, TabletopSpace space)
        {
            S.Seat seat = S.Seats[d.Seat];
            var frame = new Frame(seat, PartnerPresent(d.Seat));
            if (d.Stage == Stage.AfterMeal) return;
            (bool fork, bool knife, bool spoon) = P.UtensilsFor(d.Meal);
            bool napkin = d.Stage == Stage.JustServed;
            // 剛上菜：餐具都還在餐墊上；吃到一半、吃完：用過的放在盤子上，沒用到的留著
            bool keepFork = d.Stage == Stage.JustServed || !fork, keepKnife = d.Stage == Stage.JustServed || !knife, keepSpoon = d.Stage == Stage.JustServed || !spoon;
            PutNeat(space, frame, d.Table, d.Seat, napkin, keepFork, keepKnife, keepSpoon);
            TabletopPiece meal = _pieces.Meal(d.Meal, d.MealState);
            // 盤子的中心：餐墊中心；淺的桌子（沙發座前的 0.60）往桌子中間挪一點，盤子才不會超出桌緣
            float reach = meal.Shape.IsCircle || meal.Shape.IsCapsule ? meal.Shape.Radius + Mathf.Abs(meal.Shape.Center.y) : meal.Shape.Half.y + Mathf.Abs(meal.Shape.Center.y);
            float forward = Mathf.Max(0f, reach + X.EdgeMargin + 0.002f - frame.FromEdge);
            Put(space, frame, meal, d.Table, d.Seat, d.Seat, new Vector2(0f, forward), 0f, RestaurantProps.MatSurface, check: false);
        }

        /// <summary>餐墊上本來的那一套：餐巾和上面的叉子（餐巾拿去用了就只剩叉子，直接放在餐墊上）、刀子、湯匙。位置是固定的。</summary>
        void PutNeat(TabletopSpace space, Frame frame, int table, int seat, bool napkin, bool fork, bool knife, bool spoon)
        {
            if (napkin) Put(space, frame, _pieces.NapkinWithFork, table, seat, seat, Vector2.zero, 0f, RestaurantProps.MatSurface, check: false);
            else if (fork) Put(space, frame, _pieces.ForkOnMat, table, seat, seat, Vector2.zero, 0f, RestaurantProps.MatSurface, check: false);
            if (knife) Put(space, frame, _pieces.Knife, table, seat, seat, Vector2.zero, 0f, RestaurantProps.MatSurface, check: false);
            if (spoon) Put(space, frame, _pieces.Spoon, table, seat, seat, Vector2.zero, 0f, RestaurantProps.MatSurface, check: false);
        }

        /// <summary>配菜、冷飲（吃飯的時候），咖啡、紅茶和甜點（飯後）：照順序試候選的位置，放得下才放。</summary>
        void PlaceExtras(Diner d, TabletopSpace space, DeterministicRandom rng)
        {
            var frame = new Frame(S.Seats[d.Seat], PartnerPresent(d.Seat));
            if (d.HasSide) d.HasSide = TryPlace(d, space, frame, rng, _pieces.Side(d.Side, d.MealState), X.SideSpots);
            DrinkLevel cold = d.MealState == EatenState.Fresh ? DrinkLevel.Full : d.MealState == EatenState.Half ? DrinkLevel.Half : DrinkLevel.Low;
            if (d.HasCold) d.HasCold = TryPlace(d, space, frame, rng, _pieces.Cold(d.Juice, cold), X.ColdSpots);
            if (d.HasDessert) d.HasDessert = TryPlace(d, space, frame, rng, _pieces.Dessert(d.Dessert, d.DessertState), X.DessertSpots);
            if (d.HasHot) d.HasHot = TryPlace(d, space, frame, rng, _pieces.Hot(d.Tea, d.HotLevel), X.HotSpots, yawBase: 14f);
        }

        bool PartnerPresent(int seat) => _partner[seat] >= 0 && _occupied.Contains(_partner[seat]);

        bool TryPlace(Diner d, TabletopSpace space, Frame frame, DeterministicRandom rng, TabletopPiece piece, Vector2[] spots, float yawBase = 0f)
        {
            foreach (Vector2 spot in spots)
            {
                float jx = ((float)rng.NextDouble() * 2f - 1f) * X.Jitter;
                float jy = ((float)rng.NextDouble() * 2f - 1f) * X.Jitter;
                float jyaw = ((float)rng.NextDouble() * 2f - 1f) * X.YawJitter;
                var local = new Vector2(spot.x + jx, spot.y + jy);
                // 放在餐墊上（腳整個在餐墊裡）或桌面上（整個在餐墊外）：跨在餐墊邊緣的位置不放
                float? support = frame.SupportFor(local, piece);
                if (!support.HasValue) continue;
                if (Put(space, frame, piece, d.Table, d.Seat, d.Seat, local, yawBase + jyaw, support.Value, check: true)) return true;
            }
            return false;
        }

        /// <summary>
        /// 擺一件東西：local 是相對於餐墊中心的位置（x 右手邊、y 往桌子中間），yaw 是額外轉的角度。
        /// check = true 時先檢查放不放得下（桌面、重疊、自己那一半）；固定的東西（主菜、餐巾、刀叉）不檢查、直接佔位置。
        /// </summary>
        bool Put(TabletopSpace space, Frame frame, TabletopPiece piece, int table, int seat, int owner, Vector2 local, float yaw, float support, bool check)
        {
            Vector3 position = frame.Point(local, support);
            Quaternion rotation = frame.Rotation * Quaternion.Euler(0f, yaw, 0f);
            if (check)
            {
                if (!space.Fits(position, rotation, piece.Shape, X.Gap)) return false;
                if (!frame.WithinOwnArea(position, rotation, piece.Shape)) return false;
            }
            space.Occupy(position, rotation, piece.Shape);
            _layer.Add(piece, position, rotation);
            _items.Add(new TabletopItem(piece.Name, table < 0 ? TableOf(owner) : table, seat, position, rotation, piece.Shape, support,
                position.y + piece.Bounds.min.y, position.y + piece.Bounds.max.y));
            return true;
        }

        /// <summary>一位客人自己的座標：原點在他的餐墊中心（桌面上），x 是他的右手邊、y 往桌子中間。</summary>
        readonly struct Frame
        {
            readonly Vector3 _center;
            readonly Vector3 _forward;
            readonly Vector3 _right;
            readonly float _matHalfDepth;
            readonly bool _partner;
            /// <summary>從自己的桌緣到桌子中線多遠。</summary>
            readonly float _half;

            public float FromEdge { get; }

            public Frame(S.Seat seat, bool partnerPresent)
            {
                var setting = new RestaurantProps.Setting(seat);
                _center = setting.Center;
                _forward = seat.Facing;
                _right = seat.Right;
                FromEdge = setting.FromEdge;
                _matHalfDepth = setting.MatDepth / 2f;
                _partner = partnerPresent;
                S.Table table = S.FindTable(seat.TableName);
                _half = Mathf.Abs(Vector3.Dot(new Vector3(table.SizeX, 0f, table.SizeZ), new Vector3(Mathf.Abs(_forward.x), 0f, Mathf.Abs(_forward.z)))) / 2f;
            }

            public Quaternion Rotation => Quaternion.LookRotation(_forward, Vector3.up);

            public Vector3 Point(Vector2 local, float y)
            {
                Vector3 p = _center + _right * local.x + _forward * local.y;
                p.y = y;
                return p;
            }

            /// <summary>這個位置的東西放在餐墊上（腳整個在餐墊裡）還是桌面上（佔地整個在餐墊外）；跨在邊緣時回傳 null。</summary>
            public float? SupportFor(Vector2 local, TabletopPiece piece)
            {
                const float matHalfWidth = 0.20f;
                float foot = piece.FootRadius;
                bool footInside = Mathf.Abs(local.x) + foot <= matHalfWidth && Mathf.Abs(local.y) + foot <= _matHalfDepth;
                if (footInside) return RestaurantProps.MatSurface;
                float reach = piece.Shape.Reach;
                bool outside = Mathf.Abs(local.x) - reach >= matHalfWidth || Mathf.Abs(local.y) - reach >= _matHalfDepth;
                return outside ? S.TableHeight : (float?)null;
            }

            /// <summary>佔地在自己的範圍：左右不超過自己那一格（±0.30，四人桌不伸到隔壁那個人），對面有人時不過桌子的中線。</summary>
            public bool WithinOwnArea(Vector3 position, Quaternion rotation, TabletopShape shape)
            {
                Vector3 c = position + rotation * new Vector3(shape.Center.x, 0f, shape.Center.y);
                Vector3 d = c - _center;
                float along = Vector3.Dot(d, _forward), side = Vector3.Dot(d, _right);
                float reachF, reachS;
                if (shape.IsCircle) reachF = reachS = shape.Radius;
                else if (shape.IsCapsule)
                {
                    Vector3 ax = rotation * Vector3.right;
                    reachF = shape.HalfLength * Mathf.Abs(Vector3.Dot(ax, _forward)) + shape.Radius;
                    reachS = shape.HalfLength * Mathf.Abs(Vector3.Dot(ax, _right)) + shape.Radius;
                }
                else
                {
                    Vector3 ax = rotation * Vector3.right, az = rotation * Vector3.forward;
                    reachF = shape.Half.x * Mathf.Abs(Vector3.Dot(ax, _forward)) + shape.Half.y * Mathf.Abs(Vector3.Dot(az, _forward));
                    reachS = shape.Half.x * Mathf.Abs(Vector3.Dot(ax, _right)) + shape.Half.y * Mathf.Abs(Vector3.Dot(az, _right));
                }
                if (Mathf.Abs(side) + reachS > 0.30f + 0.0005f) return false;
                if (_partner && FromEdge + along + reachF > _half + 0.0005f) return false;
                return true;
            }
        }
    }
}
