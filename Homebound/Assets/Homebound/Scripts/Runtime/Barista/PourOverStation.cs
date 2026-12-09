using UnityEngine;
using Homebound.Core;
using Homebound.Interaction;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 手沖區（DESIGN.md §5 M5 第五批）：手沖架上的濾杯、下面的電子秤、秤上的下壺。
    /// 粉倒進濾杯 → 水壺往濾杯注水（<see cref="Pour"/>）→ 咖啡滴進下壺 → 把下壺拿起來，這一壺的結果就定了。
    /// <list type="bullet">
    /// <item>濾杯是「用手上的東西對它做事」的目標：拿著接粉杯對它按 E 就把粉倒進去（VR 是在它上方把接粉杯倒過來）。</item>
    /// <item>秤顯示注進去的水量和碼表（第一滴水開始算；最後一次注水之後滴完就停住）。</item>
    /// <item>沖完的粉要先清掉才能再沖：空手對濾杯按 E（換濾紙）。</item>
    /// <item>水注在濾杯外面：算灑了。沒放下壺：滴下來的流掉了。</item>
    /// </list>
    /// </summary>
    public sealed class PourOverStation : MonoBehaviour
    {
        BarStation _station;
        Transform _bed;
        Transform _dripperCentre;
        SegmentDisplay _gramsDisplay;
        SegmentDisplay _timeDisplay;
        float _pendingG;
        float _pendingRadius;
        float _serverTaken;

        public ItemSocket ScaleSpot { get; private set; }
        public Dripper Dripper { get; private set; }
        /// <summary>濾杯裡的粉（還沒注水之前可以一直加）。</summary>
        public float GroundsG { get; private set; }
        public float Grind { get; private set; }
        /// <summary>進行中的沖煮（第一滴水之後才有）。</summary>
        public PourOverBrew Brew { get; private set; }
        /// <summary>這一份粉已經沖過、下壺也拿走了：要換濾紙才能再沖。</summary>
        public bool Spent { get; private set; }
        public DrinkResult LastResult { get; private set; }
        public Server ServerOnScale => ScaleSpot != null ? ScaleSpot.Occupant as Server : null;
        public Vector3 DripperCentre => _dripperCentre.position;

        public void Setup(BarStation station, ItemSocket scaleSpot, Dripper dripper, Transform dripperCentre, Transform bed,
            SegmentDisplay gramsDisplay, SegmentDisplay timeDisplay)
        {
            _station = station;
            ScaleSpot = scaleSpot;
            Dripper = dripper;
            _dripperCentre = dripperCentre;
            _bed = bed;
            _gramsDisplay = gramsDisplay;
            _timeDisplay = timeDisplay;
            ScaleSpot.Owner = this;
            ScaleSpot.Taken += OnServerTaken;
            dripper.Setup(this);
            ShowBed();
            ShowNumbers();
        }

        // ---- 粉 ----

        public bool CanTakeGrounds(out string reason)
        {
            if (Spent)
            {
                reason = "濾杯裡是沖過的粉，先換濾紙";
                return false;
            }
            if (Brew != null && Brew.Started)
            {
                reason = "已經開始注水了";
                return false;
            }
            reason = null;
            return true;
        }

        public void AddGrounds(float grams, float grind)
        {
            if (grams <= 0f || !CanTakeGrounds(out _)) return;
            Grind = (Grind * GroundsG + grind * grams) / (GroundsG + grams);
            GroundsG += grams;
            ShowBed();
        }

        /// <summary>換濾紙：把濾杯清空，可以重新開始。</summary>
        public void ChangeFilter()
        {
            GroundsG = 0f;
            Grind = 0f;
            Brew = null;
            Spent = false;
            LastResult = null;
            ShowBed();
            ShowNumbers();
        }

        // ---- 注水 ----

        /// <summary>
        /// 水柱落在杯口外面、但離濾杯中心還在杯口半徑的這個倍數以內：落在濾杯的外壁、手沖架上，算灑了（<see cref="Pour"/>）。
        /// 再遠就是根本沒對到濾杯，由水壺自己記成浪費掉的水。
        /// </summary>
        public const float SpillReach = 1.6f;

        /// <summary>
        /// 這個位置是不是在濾杯杯口的正上方（VR 倒粉、注水用）。reach 是杯口半徑的倍數：倒粉用 1（杯口要在濾杯裡面）；
        /// 注水用 <see cref="SpillReach"/>：水柱落在杯口外面一圈也要交給 <see cref="Pour"/>，算灑了（和桌面同一套規則）。
        /// </summary>
        public bool IsOverDripper(Vector3 point, float reach = 1f)
        {
            Vector3 centre = DripperCentre;
            float sideways = Vector2.Distance(new Vector2(point.x, point.z), new Vector2(centre.x, centre.z));
            float rimY = centre.y + (BaristaLayout.DripperRimY - BaristaLayout.DripperBedY);
            return sideways <= BaristaLayout.DripperRimRadius * reach && point.y >= rimY - 0.03f && point.y <= rimY + 0.45f;
        }

        /// <summary>水柱落在哪裡（世界座標）、這一幀注了幾公克。水壺每一幀呼叫。回傳有沒有落在濾杯的範圍裡（杯口外面一圈算灑了，也回傳 true）。</summary>
        public bool Pour(Vector3 landing, float grams)
        {
            if (grams <= 0f) return false;
            Vector3 centre = DripperCentre;
            float sideways = Vector2.Distance(new Vector2(landing.x, landing.z), new Vector2(centre.x, centre.z));
            if (sideways > BaristaLayout.DripperRimRadius * SpillReach) return false;
            // 落在粉床裡是 0–1；落在濾杯壁上（粉床外、杯口內）算最外圈；杯口外面算灑了
            float radius = sideways <= BaristaLayout.DripperRimRadius ? Mathf.Min(1f, sideways / BaristaLayout.DripperBedRadius) : 1.5f;
            _pendingRadius = _pendingG > 0f ? (_pendingRadius * _pendingG + radius * grams) / (_pendingG + grams) : radius;
            _pendingG += grams;
            return true;
        }

        void Update()
        {
            if (_station == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (Brew == null && _pendingG > 0f && GroundsG > 0.5f && !Spent)
                Brew = new PourOverBrew(_station.Coffee, GroundsG, Grind);
            if (Brew != null && !Spent)
            {
                float before = Brew.ServerG;
                Brew.Step(dt, _pendingG / dt, _pendingRadius);
                float dripped = Brew.ServerG - before;
                Server server = ServerOnScale;
                if (server != null && dripped > 0f) server.AddLiquid(dripped);
                ShowBed();
                ShowNumbers();
            }
            _pendingG = 0f;
        }

        void OnServerTaken(CarryItem item)
        {
            // 把下壺拿起來：這一壺的結果就定了；濾杯裡的粉算沖過了
            if (!(item is Server server) || Brew == null || !Brew.Started || Spent) return;
            LastResult = Brew.Finish();
            if (server.HasDrink) server.SetResult(LastResult);
            Spent = true;
            ShowNumbers();
        }

        void ShowBed()
        {
            if (_bed == null) return;
            float target = _station.Coffee.pourDoseG;
            float grounds = Mathf.Clamp01(GroundsG / Mathf.Max(1f, target)) * 0.022f;
            float water = Brew != null ? Mathf.Clamp01(Brew.BedG / 180f) * 0.035f : 0f;
            bool show = GroundsG > 0.3f || water > 0f;
            if (_bed.gameObject.activeSelf != show) _bed.gameObject.SetActive(show);
            Vector3 scale = _bed.localScale;
            scale.y = Mathf.Max(0.001f, grounds + water);
            _bed.localScale = scale;
        }

        void ShowNumbers()
        {
            float grams = Brew != null ? Brew.PouredG : 0f;
            // 滴完就停住（悶蒸時也會滴完：注的水還不到目標的六成之前，碼表照樣走）
            float seconds = 0f;
            if (Brew != null)
                seconds = Brew.Drained && (Spent || Brew.PouredG >= _station.Coffee.pourWaterG * 0.6f) ? Brew.BrewSeconds : Brew.Seconds;
            if (_gramsDisplay != null) _gramsDisplay.Show(Mathf.RoundToInt(grams).ToString());
            if (_timeDisplay != null)
            {
                int total = Mathf.FloorToInt(seconds);
                _timeDisplay.Show($"{total / 60}:{total % 60:00}");
            }
        }
    }

    /// <summary>
    /// 手沖架上的濾杯：拿著接粉杯對它「使用」就把粉倒進去；空手按它是換濾紙（把沖過的粉清掉）。
    /// </summary>
    public sealed class Dripper : MonoBehaviour, IToolTarget, IPressable
    {
        PourOverStation _station;

        public string InteractableName => _station != null && (_station.Spent || _station.GroundsG > 0.3f) ? "濾杯（換濾紙）" : "濾杯";

        internal void Setup(PourOverStation station)
        {
            _station = station;
        }

        public bool CanUse(IGrabbable tool, out string reason)
        {
            reason = string.Empty;
            if (!(tool is CatchCup cup)) return false;
            if (!cup.HasGrounds)
            {
                reason = "接粉杯是空的";
                return false;
            }
            return _station.CanTakeGrounds(out reason);
        }

        public void Use(IGrabbable tool, HandSide hand)
        {
            var cup = (CatchCup)tool;
            float grind = cup.Grind;
            _station.AddGrounds(cup.Take(float.MaxValue), grind);
        }

        public string UseVerb(IGrabbable tool) => "把粉倒進濾杯";

        public void OnPressed()
        {
            _station.ChangeFilter();
        }
    }
}
