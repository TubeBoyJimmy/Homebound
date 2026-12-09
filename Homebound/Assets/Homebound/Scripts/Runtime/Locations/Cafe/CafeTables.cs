using System;
using System.Collections.Generic;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Passengers;
using S = Homebound.Runtime.Locations.CafeSpec;
using X = Homebound.Runtime.Locations.CafeTablesSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 咖啡廳客人桌上的東西（第八批）：有客人坐的位置，面前就有一杯飲料；大約一半的人另外有一份甜點或輕食，有的人桌上有書、手機、筆記本、筆電。
    /// 沒人坐的位置是乾淨的（只有本來就有的糖罐和紙巾架）。約會的那一桌永遠不放東西（留給 E12、E14 自己擺）。
    /// <list type="bullet">
    /// <item>東西跟著客人走：每一幀看背景乘客系統（<see cref="PassengerCrowd"/>，只讀它公開的資料：哪幾位乘客坐在哪個座位）；
    /// 換人數、換一天、換地點重新排人時跟著重排。</item>
    /// <item>用固定的亂數種子：存檔種子＋乘客系統用的那一天＋座位（<see cref="DeterministicRandom"/>），同一天進來兩次看到的一樣。</item>
    /// <item>擺得像人擺的：杯子在慣用手那一側、把手朝那一側（左撇子整個對調）；甜點在正前方偏另一側；每一件都有一點隨機的偏移和轉角；
    /// 不超出桌緣、不和別的東西（包括糖罐、紙巾架）重疊（<see cref="TabletopSpace"/>）。喝到一半、快喝完、剛上桌的都有。</item>
    /// <item>效能：全部合併成四個網格（白瓷、調色盤、玻璃、筆電的螢幕），四個 Draw Call；重排時寫回同一組網格，數量不變（<see cref="TabletopLayer"/>）。</item>
    /// </list>
    /// 吧台的點單循環（<see cref="CafeOrders"/>）端過去的那一杯用 <see cref="ServeDrink"/> 換上去。掛在地點的根物件上，由 CafeLocation 建。
    /// </summary>
    public sealed class CafeTables : MonoBehaviour
    {
        public const string GroupName = "客人桌上的東西";

        /// <summary>一位客人桌上有什麼（排出來的結果）。</summary>
        public sealed class Diner
        {
            public int Seat;
            public int Table;
            public bool RightHanded;
            public CafeDrink Drink;
            public DrinkLevel Level;
            public bool Spoon;
            public bool HasSweet;
            public CafeSweet Sweet;
            public EatenState SweetState;
            public bool HasBelonging;
            public CafeBelonging Belonging;
            public int Variant;
            /// <summary>這一杯是吧台端過來的（點單循環）。</summary>
            public bool Served;
            /// <summary>飲料在 <see cref="Items"/> 裡的位置（沒擺上去是 −1）。</summary>
            public int DrinkItem = -1;
        }

        readonly Dictionary<SeatSpot, int> _seatOf = new Dictionary<SeatSpot, int>();
        readonly SeatSpot[] _spots = new SeatSpot[S.Seats.Length];
        readonly List<TabletopItem> _items = new List<TabletopItem>();
        readonly Dictionary<int, Diner> _diners = new Dictionary<int, Diner>();
        readonly SortedSet<int> _occupied = new SortedSet<int>();
        readonly Dictionary<int, (CafeDrink drink, DrinkLevel level)> _served = new Dictionary<int, (CafeDrink, DrinkLevel)>();
        TabletopLayer _layer;
        CafeTablePieces _pieces;
        LocationRoot _root;
        GameRoot _game;
        float _nextFind;
        bool _arranged;
        ulong _mask;
        int _seed;
        int _day;

        /// <summary>擺好的東西（測試、除錯用）。</summary>
        public IReadOnlyList<TabletopItem> Items => _items;
        /// <summary>有客人坐的座位（<see cref="CafeSpec.Seats"/> 的索引）。</summary>
        public IReadOnlyCollection<int> Occupied => _occupied;
        public IReadOnlyDictionary<int, Diner> Diners => _diners;
        public TabletopLayer Layer => _layer;
        public CafeTablePieces Pieces => _pieces;
        public int Seed => _seed;
        public int Day => _day;
        /// <summary>每次重排之後通知（點單循環用來確認點單的客人還在）。</summary>
        public event Action Arranged;
        /// <summary>
        /// true（預設）：每一幀跟著背景乘客系統重排。測試自己指定座位時設成 false。
        /// 沒有遊戲（單獨建的地點）時本來就不會自己重排，桌上是空的。
        /// </summary>
        public bool FollowPassengers { get; set; } = true;

        /// <summary>目前地點的咖啡廳桌子；不在咖啡廳時是 null。</summary>
        public static CafeTables Current => LocationRoot.Current != null ? LocationRoot.Current.GetComponent<CafeTables>() : null;

        public void Setup(LocationRoot root, Transform parent, ApartmentOwnedAssets owned, CafeMaterials m)
        {
            _root = root;
            _pieces = new CafeTablePieces();
            _layer = new TabletopLayer(parent, GroupName, new[] { m.Ceramic, m.TablePalette, m.IcedGlass, m.TableScreen }, owned);
            foreach (SeatSpot spot in root.GetComponentsInChildren<SeatSpot>(true))
            {
                int index = SpecSeatAt(spot.SitPosition);
                if (index < 0) continue;
                _seatOf[spot] = index;
                _spots[index] = spot;
            }
        }

        /// <summary>這個位置是 <see cref="CafeSpec.Seats"/> 的第幾個座位（吧台椅不是，回傳 −1）。</summary>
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
        public SeatSpot SeatSpotOf(int seat) => seat >= 0 && seat < _spots.Length ? _spots[seat] : null;
        public static int TableOf(int seat) => seat / 2;
        /// <summary>座位那一桌的名字（例如「西3桌」）。</summary>
        public static string TableName(int seat) => seat >= 0 && seat < S.Seats.Length ? S.Tables[TableOf(seat)].Name : "?";
        /// <summary>約會那一桌的座位（永遠不放東西）。</summary>
        public static bool IsDateSeat(int seat) => seat >= 0 && seat < S.Seats.Length && S.Seats[seat].IsDate;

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

        /// <summary>
        /// 照這幾個有客人的座位重排（同樣的座位、種子、那一天，結果一定一樣）。換了一批客人時，吧台端過去的那幾杯也不算了。
        /// </summary>
        public void Arrange(IEnumerable<int> occupiedSeats, int seed, int day)
        {
            var next = new SortedSet<int>();
            ulong mask = 0;
            if (occupiedSeats != null)
            {
                foreach (int s in occupiedSeats)
                {
                    if (s < 0 || s >= S.Seats.Length) continue;
                    next.Add(s);
                    mask |= 1UL << s;
                }
            }
            if (!next.SetEquals(_occupied) || seed != _seed || day != _day) _served.Clear();
            _occupied.Clear();
            _occupied.UnionWith(next);
            _mask = mask;
            _seed = seed;
            _day = day;
            _arranged = true;
            Rebuild();
        }

        /// <summary>
        /// 吧台端過來的一杯（點單循環）：換掉這位客人原本的飲料（空杯收走、新的一杯剛上桌）。這個座位沒有客人時回傳 false。
        /// </summary>
        public bool ServeDrink(int seat, CafeDrink drink)
        {
            if (!_occupied.Contains(seat) || IsDateSeat(seat)) return false;
            _served[seat] = (drink, DrinkLevel.Full);
            Rebuild();
            return true;
        }

        /// <summary>
        /// 吧台端過去的那一杯往下喝一格（剛上桌 → 半杯 → 快喝完 → 空杯；點單循環隔一段時間呼叫，客人桌上看得到在喝，空了就會再點）。
        /// 這位客人沒有吧台端過去的杯子、或已經是空杯時回傳 false。
        /// </summary>
        public bool SipServed(int seat)
        {
            if (!_served.TryGetValue(seat, out (CafeDrink drink, DrinkLevel level) served) || served.level == DrinkLevel.Empty) return false;
            _served[seat] = (served.drink, served.level + 1);
            Rebuild();
            return true;
        }

        void Rebuild()
        {
            _items.Clear();
            _diners.Clear();
            _layer.Clear();
            for (int t = 0; t < S.Tables.Length; t++)
            {
                S.TableSet table = S.Tables[t];
                if (table.IsDate) continue;
                int a = 2 * t, b = 2 * t + 1;
                bool hasA = _occupied.Contains(a), hasB = _occupied.Contains(b);
                if (!hasA && !hasB) continue;
                TabletopSpace space = SpaceFor(table);
                DeterministicRandom tableRng = DeterministicRandom.For(_seed, _day, "cafe-table:" + t);
                bool together = hasA && hasB && tableRng.Chance(X.TogetherChance);
                var shared = (DrinkLevel)Pick(tableRng, X.LevelWeights);
                foreach (int s in new[] { a, b })
                {
                    if (!_occupied.Contains(s)) continue;
                    DeterministicRandom rng = DeterministicRandom.For(_seed, _day, "cafe-seat:" + s);
                    Diner d = Plan(rng, s, t, !(hasA && hasB), together ? shared : (DrinkLevel?)null);
                    Place(d, space, rng);
                    _diners[s] = d;
                }
            }
            _layer.Apply();
            Arranged?.Invoke();
        }

        /// <summary>桌面的範圍，和桌上本來就有的糖罐、紙巾架。</summary>
        static TabletopSpace SpaceFor(S.TableSet table)
        {
            S.Footprint f = table.TableFootprint;
            var space = new TabletopSpace(Rect.MinMaxRect(f.XMin, f.ZMin, f.XMax, f.ZMax), X.EdgeMargin);
            S.Condiments(table, out Vector3 jar, out Vector3 napkin, out Vector3 along);
            space.AddObstacle(jar, S.JarRadius);
            // 紙巾架：長邊沿著卡座方向（along），寬的那一邊是 along 的右手邊
            space.AddObstacle(napkin, new Vector2(S.NapkinHolderSize.x / 2f, S.NapkinHolderSize.y / 2f), Vector3.Cross(Vector3.up, along));
            return space;
        }

        /// <summary>
        /// 決定這位客人點了什麼、喝到哪裡（亂數抽的次數固定，不管結果如何：換一張桌子的結果不會讓別的座位跟著變）。
        /// </summary>
        Diner Plan(DeterministicRandom rng, int seat, int table, bool alone, DrinkLevel? shared)
        {
            var d = new Diner { Seat = seat, Table = table };
            d.RightHanded = rng.Chance(X.RightHanded);
            d.Drink = (CafeDrink)Pick(rng, X.DrinkWeights);
            var own = (DrinkLevel)Pick(rng, X.LevelWeights);
            bool follow = rng.Chance(0.75);
            d.Level = shared.HasValue && follow ? shared.Value : own;
            d.Spoon = rng.Chance(X.SpoonChance);
            d.HasSweet = rng.Chance(X.SweetChance);
            d.Sweet = (CafeSweet)Pick(rng, X.SweetWeights);
            d.SweetState = StateFor(d.Level, rng.NextDouble());
            d.HasBelonging = rng.Chance(alone ? X.BelongingChanceAlone : X.BelongingChance);
            d.Belonging = (CafeBelonging)Pick(rng, X.BelongingWeights);
            // 筆電只有一個人坐那一桌的時候（兩個人的話桌子太小）：改成手機
            if (d.Belonging == CafeBelonging.Laptop && !alone) d.Belonging = CafeBelonging.Phone;
            d.Variant = rng.NextInt(0, 12);
            if (_served.TryGetValue(seat, out (CafeDrink drink, DrinkLevel level) served))
            {
                d.Drink = served.drink;
                d.Level = served.level;
                d.Spoon = false;
                d.Served = true;
            }
            return d;
        }

        /// <summary>甜點吃到哪裡，大致跟著飲料喝到哪裡。</summary>
        static EatenState StateFor(DrinkLevel level, double roll)
        {
            switch (level)
            {
                case DrinkLevel.Full: return roll < 0.70 ? EatenState.Fresh : EatenState.Half;
                case DrinkLevel.Half: return roll < 0.25 ? EatenState.Fresh : roll < 0.80 ? EatenState.Half : EatenState.Done;
                case DrinkLevel.Low: return roll < 0.40 ? EatenState.Half : EatenState.Done;
                default: return roll < 0.25 ? EatenState.Half : EatenState.Done;
            }
        }

        /// <summary>照順序：筆電（最佔位置）→ 飲料 → 甜點 → 其他隨身的東西。</summary>
        void Place(Diner d, TabletopSpace space, DeterministicRandom rng)
        {
            S.Seat seat = S.Seats[d.Seat];
            var frame = new Frame(S.Tables[d.Table], seat);
            float side = d.RightHanded ? 1f : -1f;

            if (d.HasBelonging && d.Belonging == CafeBelonging.Laptop)
                d.HasBelonging = TryPlace(d, space, frame, rng, _pieces.Belonging(CafeBelonging.Laptop, d.Variant), X.LaptopSpots, 1f, 0f, 3f) >= 0;

            TabletopPiece drink = _pieces.Drink(d.Drink, d.Level, d.Spoon);
            // 把手朝慣用手那一側、稍微朝自己（正的角度把 +X 轉向客人）；空杯、冰飲的方向是隨意的
            bool freeTurn = d.Level == DrinkLevel.Empty || CafeTablePieces.IsIced(d.Drink);
            float yawBase = freeTurn ? (float)rng.NextDouble() * 360f : (side > 0f ? 12f : 192f);
            float yawSpread = freeTurn ? 0f : 22f;
            d.DrinkItem = TryPlace(d, space, frame, rng, drink, ToSpots(X.DrinkSpots), side, yawBase, yawSpread);
            if (d.DrinkItem < 0) d.DrinkItem = PlaceAnywhere(d, space, frame, drink, side, yawBase);

            if (d.HasSweet)
                d.HasSweet = TryPlace(d, space, frame, rng, _pieces.Sweet(d.Sweet, d.SweetState), ToSpots(X.SweetSpots), side, 0f, X.YawJitter) >= 0;

            if (d.HasBelonging && d.Belonging != CafeBelonging.Laptop)
            {
                Vector3[] spots = d.Belonging == CafeBelonging.Phone || d.Belonging == CafeBelonging.PhoneDown ? X.PhoneSpots
                    : d.Belonging == CafeBelonging.Notebook ? X.NotebookSpots : X.BookSpots;
                d.HasBelonging = TryPlace(d, space, frame, rng, _pieces.Belonging(d.Belonging, d.Variant), spots, side, 0f, X.YawJitter * 0.8f) >= 0;
            }
        }

        static Vector3[] ToSpots(Vector2[] spots)
        {
            var result = new Vector3[spots.Length];
            for (int i = 0; i < spots.Length; i++) result[i] = new Vector3(spots[i].x, spots[i].y, 0f);
            return result;
        }

        /// <summary>
        /// 照順序試每一個候選位置（x 乘上 side：左撇子左右對調；z 是額外的轉角），每一個都加一點隨機的偏移；放得下就擺上去，回傳它在 Items 的位置。
        /// 一個人坐那一桌時可以用到對面那一半（y 超過桌子的一半）；兩個人坐時只能用自己這一半。
        /// </summary>
        int TryPlace(Diner d, TabletopSpace space, Frame frame, DeterministicRandom rng, TabletopPiece piece, Vector3[] spots, float side, float yawBase, float yawSpread)
        {
            bool alone = !_occupied.Contains(Partner(d.Seat));
            foreach (Vector3 spot in spots)
            {
                float jx = ((float)rng.NextDouble() * 2f - 1f) * X.Jitter;
                float jy = ((float)rng.NextDouble() * 2f - 1f) * X.Jitter;
                float jyaw = ((float)rng.NextDouble() * 2f - 1f) * yawSpread;
                if (!alone && spot.y > S.TableDepth / 2f - 0.02f) continue;
                var local = new Vector2(spot.x * side + jx, spot.y + jy);
                float yaw = yawBase + spot.z * side + jyaw;
                if (Put(d, space, frame, piece, local, yaw, alone, out int index)) return index;
            }
            return -1;
        }

        /// <summary>候選位置都放不下時（很少見）：在自己那一半的格點上找一個最靠近慣用手前方的位置。</summary>
        int PlaceAnywhere(Diner d, TabletopSpace space, Frame frame, TabletopPiece piece, float side, float yaw)
        {
            bool alone = !_occupied.Contains(Partner(d.Seat));
            var best = new List<Vector2>();
            for (float x = -0.24f; x <= 0.241f; x += 0.02f)
                for (float y = 0.06f; y <= 0.281f; y += 0.02f) best.Add(new Vector2(x, y));
            var prefer = new Vector2(0.14f * side, 0.13f);
            best.Sort((a, b) => (a - prefer).sqrMagnitude.CompareTo((b - prefer).sqrMagnitude));
            foreach (Vector2 local in best)
                if (Put(d, space, frame, piece, local, yaw, alone, out int index)) return index;
            return -1;
        }

        bool Put(Diner d, TabletopSpace space, Frame frame, TabletopPiece piece, Vector2 local, float yaw, bool alone, out int index)
        {
            index = -1;
            Vector3 position = frame.Point(local);
            Quaternion rotation = frame.Rotation * Quaternion.Euler(0f, yaw, 0f);
            if (!space.Fits(position, rotation, piece.Shape, X.Gap)) return false;
            // 兩個人坐時，自己的東西不能伸進對面那一半
            if (!alone && !frame.WithinOwnHalf(position, rotation, piece.Shape)) return false;
            space.Occupy(position, rotation, piece.Shape);
            _layer.Add(piece, position, rotation);
            _items.Add(new TabletopItem(piece.Name, d.Table, d.Seat, position, rotation, piece.Shape, S.TableHeight,
                position.y + piece.Bounds.min.y, position.y + piece.Bounds.max.y));
            index = _items.Count - 1;
            return true;
        }

        static int Partner(int seat) => seat % 2 == 0 ? seat + 1 : seat - 1;

        /// <summary>
        /// 抽一個索引（照權重）。
        /// </summary>
        public static int Pick(DeterministicRandom rng, float[] weights)
        {
            float total = 0f;
            foreach (float w in weights) total += Mathf.Max(0f, w);
            double roll = rng.NextDouble() * total;
            for (int i = 0; i < weights.Length; i++)
            {
                float w = Mathf.Max(0f, weights[i]);
                if (roll < w) return i;
                roll -= w;
            }
            return weights.Length - 1;
        }

        /// <summary>一位客人自己的座標：x 是他的右手邊、y 是從他面前的桌緣往桌子中間。</summary>
        readonly struct Frame
        {
            readonly Vector3 _edge;
            readonly Vector3 _forward;
            readonly Vector3 _right;
            readonly Vector3 _center;

            public Frame(S.TableSet table, S.Seat seat)
            {
                _forward = seat.Facing;
                _right = seat.Right;
                _center = table.TableCenter;
                _edge = _center - _forward * (S.TableDepth / 2f);
                _edge.y = S.TableHeight;
                _center.y = S.TableHeight;
            }

            public Quaternion Rotation => Quaternion.LookRotation(_forward, Vector3.up);
            public Vector3 Point(Vector2 local) => _edge + _right * local.x + _forward * local.y;

            /// <summary>佔地整個在自己這一半（桌子中線以內）。</summary>
            public bool WithinOwnHalf(Vector3 position, Quaternion rotation, TabletopShape shape)
            {
                Vector3 c = position + rotation * new Vector3(shape.Center.x, 0f, shape.Center.y);
                float along = Vector3.Dot(c - _center, _forward);
                float reach;
                if (shape.IsCircle) reach = shape.Radius;
                else if (shape.IsCapsule) reach = shape.HalfLength * Mathf.Abs(Vector3.Dot(rotation * Vector3.right, _forward)) + shape.Radius;
                else
                {
                    Vector3 ax = rotation * Vector3.right, az = rotation * Vector3.forward;
                    reach = shape.Half.x * Mathf.Abs(Vector3.Dot(ax, _forward)) + shape.Half.y * Mathf.Abs(Vector3.Dot(az, _forward));
                }
                return along + reach <= 0.0005f;
            }
        }
    }
}
