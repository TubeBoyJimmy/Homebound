using UnityEngine;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime.Interactables;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// EK43（手沖用的磨豆機；DESIGN.md §5 M5 第五批）：豆子倒進豆倉、轉正面的大刻度盤選粗細、按開關，粉掉進下面的接粉杯。
    /// <list type="bullet">
    /// <item>豆倉是「用手上的東西對它做事」的目標：拿著豆杯對它按 E 就倒進去（VR 是在它上方把豆杯倒過來，見 <see cref="BeanCup"/>）。</item>
    /// <item>刻度盤是一個旋鈕（<see cref="HingeControl"/>），角度對應刻度（最細到最粗）。</item>
    /// <item>開關是一個按鈕（<see cref="PressButton"/>，VR 可以用手指戳）：按一下開、再按一下關；豆子磨完自己關。</item>
    /// <item>下面沒放接粉杯就開：粉灑掉了。</item>
    /// </list>
    /// </summary>
    public sealed class Ek43Grinder : MonoBehaviour
    {
        /// <summary>每秒磨幾公克；磨完之後空轉多久自己關（秒）。</summary>
        float GramsPerSecond => _station.Feel.ek43GramsPerSecond;
        float IdleOffSeconds => _station.Feel.ek43IdleOffSeconds;

        BarStation _station;
        SegmentDisplay _display;
        Transform _hopperMouth;
        float _idle;

        public HingeControl Dial { get; private set; }
        public PressButton Switch { get; private set; }
        public ItemSocket CatchSpot { get; private set; }
        public Ek43Hopper Hopper { get; private set; }
        public float HopperBeansG { get; private set; }
        public bool On { get; private set; }
        public bool Grinding => On && HopperBeansG > 0f;
        /// <summary>沒有接粉杯時灑掉的粉（公克）。</summary>
        public float SpilledG { get; private set; }

        /// <summary>現在的刻度。</summary>
        public float Grind
        {
            get
            {
                CoffeeSettings s = _station.Coffee;
                return Mathf.Lerp(s.grindMin, s.grindMax, Dial != null ? Dial.Value01 : 0.5f);
            }
        }

        public void Setup(BarStation station, HingeControl dial, PressButton button, ItemSocket catchSpot, Ek43Hopper hopper, Transform hopperMouth,
            SegmentDisplay display)
        {
            _station = station;
            Dial = dial;
            Switch = button;
            CatchSpot = catchSpot;
            Hopper = hopper;
            _hopperMouth = hopperMouth;
            _display = display;
            CatchSpot.Owner = this;
            hopper.Setup(this);
            button.Pressed += Toggle;
            ShowGrind();
            dial.Changed += _ => ShowGrind();
        }

        /// <summary>把刻度盤轉到 grind（一開始的設定、測試用）。</summary>
        public void SetGrind(float grind)
        {
            CoffeeSettings s = _station.Coffee;
            Dial.SetAngle(Mathf.Lerp(Dial.MinAngle, Dial.MaxAngle, Mathf.InverseLerp(s.grindMin, s.grindMax, grind)));
            ShowGrind();
        }

        void ShowGrind()
        {
            if (_display != null) _display.Show(Grind, 1);
        }

        public void Toggle()
        {
            On = !On;
            _idle = 0f;
        }

        public void AddBeans(float grams)
        {
            if (grams > 0f) HopperBeansG += grams;
        }

        /// <summary>這個位置是不是在豆倉開口的正上方（VR 倒豆子用）。</summary>
        public bool IsOverHopper(Vector3 point)
        {
            Vector3 mouth = _hopperMouth.position;
            float sideways = Vector2.Distance(new Vector2(point.x, point.z), new Vector2(mouth.x, mouth.z));
            return sideways <= BaristaLayout.Ek43HopperRadius && point.y >= mouth.y - 0.03f && point.y <= mouth.y + 0.35f;
        }

        void Update()
        {
            if (_station == null || !On) return;
            if (HopperBeansG <= 0f)
            {
                // 沒有豆子：空轉一下就自己關
                _idle += Time.deltaTime;
                if (_idle >= IdleOffSeconds) On = false;
                return;
            }
            _idle = 0f;
            float grams = Mathf.Min(HopperBeansG, GramsPerSecond * Time.deltaTime);
            HopperBeansG -= grams;
            if (HopperBeansG < 1e-3f) HopperBeansG = 0f;
            if (CatchSpot.Occupant is CatchCup cup) cup.AddGrounds(grams, Grind);
            else SpilledG += grams;
        }
    }

    /// <summary>EK43 的豆倉：拿著豆杯對它「使用」，豆子就倒進去。</summary>
    public sealed class Ek43Hopper : MonoBehaviour, IToolTarget
    {
        Ek43Grinder _grinder;

        public string InteractableName => "豆倉";

        internal void Setup(Ek43Grinder grinder)
        {
            _grinder = grinder;
        }

        public bool CanUse(IGrabbable tool, out string reason)
        {
            reason = string.Empty;
            if (!(tool is BeanCup cup)) return false;
            if (!cup.HasBeans)
            {
                reason = "豆杯是空的";
                return false;
            }
            reason = null;
            return true;
        }

        public void Use(IGrabbable tool, HandSide hand)
        {
            var cup = (BeanCup)tool;
            _grinder.AddBeans(cup.Take(float.MaxValue));
        }

        public string UseVerb(IGrabbable tool) => "把豆子倒進豆倉";
    }
}
