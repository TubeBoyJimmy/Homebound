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
    /// <item>第八批 bar1：接粉杯是<b>夾在出粉口</b>的（<see cref="BaristaLayout.CatchCupSpot"/>）。夾上、拿下時夾片會動一下；VR 拿著接粉杯靠近時夾片先張開。
    /// 聲音的時刻（開機、開始磨、最後幾顆、空轉、關機、倒豆子、夾上）送到 <see cref="BarStation.Sound"/>。</item>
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
        Transform _clamp;
        float _clampAngle;
        bool _wasGrinding;
        bool _wasOn;
        float _lastBeansAt = -10f;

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

        /// <summary>夾片現在轉了幾度（0：貼著滑槽；負的：往外張開、壓著杯子）。</summary>
        public float ClampAngle => _clampAngle;
        /// <summary>接粉杯現在夾在出粉口上。</summary>
        public bool CupClamped => CatchSpot != null && CatchSpot.Occupant is CatchCup;

        public void Setup(BarStation station, HingeControl dial, PressButton button, ItemSocket catchSpot, Ek43Hopper hopper, Transform hopperMouth,
            SegmentDisplay display, Transform clamp = null)
        {
            _clamp = clamp;
            _station = station;
            Dial = dial;
            Switch = button;
            CatchSpot = catchSpot;
            Hopper = hopper;
            _hopperMouth = hopperMouth;
            _display = display;
            CatchSpot.Owner = this;
            CatchSpot.Placed += item =>
            {
                if (item is CatchCup && _station != null) _station.Sound.Raise(BarCue.CatchCupClamp, CatchSpot.transform.position, "EK43");
            };
            CatchSpot.Taken += item =>
            {
                if (item is CatchCup && _station != null) _station.Sound.Raise(BarCue.CatchCupUnclamp, CatchSpot.transform.position, "EK43");
            };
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
            if (_station != null) _station.Sound.Raise(On ? BarCue.Ek43SwitchOn : BarCue.Ek43SwitchOff, Switch != null ? Switch.transform.position : transform.position, "EK43");
        }

        public void AddBeans(float grams)
        {
            if (grams <= 0f) return;
            // 一次倒的開頭才算一聲（VR 是一幀一幀慢慢倒進去的）
            if (_station != null && Time.time - _lastBeansAt > 0.3f) _station.Sound.Raise(BarCue.BeansIntoHopper, _hopperMouth != null ? _hopperMouth.position : transform.position, "EK43", grams);
            _lastBeansAt = Time.time;
            HopperBeansG += grams;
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
            if (_station == null) return;
            UpdateClamp();
            if (On)
            {
                if (HopperBeansG <= 0f)
                {
                    // 沒有豆子：空轉一下就自己關
                    _idle += Time.deltaTime;
                    if (_idle >= IdleOffSeconds) On = false;
                }
                else
                {
                    _idle = 0f;
                    float grams = Mathf.Min(HopperBeansG, GramsPerSecond * Time.deltaTime);
                    HopperBeansG -= grams;
                    if (HopperBeansG < 1e-3f) HopperBeansG = 0f;
                    if (CatchSpot.Occupant is CatchCup cup) cup.AddGrounds(grams, Grind);
                    else SpilledG += grams;
                }
            }
            UpdateSound();
        }

        /// <summary>聲音的時刻：開始磨（豆子把轉速拖慢）、最後幾顆（之後空轉）、馬達停了；轉著的時候每一幀交出狀態和豆倉的克數。</summary>
        void UpdateSound()
        {
            Vector3 at = _station.transform.TransformPoint(BaristaLayout.Ek43Spout);
            bool grinding = Grinding;
            if (grinding && !_wasGrinding) _station.Sound.Raise(BarCue.Ek43GrindStart, at, "EK43", HopperBeansG);
            if (!grinding && _wasGrinding && On) _station.Sound.Raise(BarCue.Ek43LastBeans, at, "EK43");
            if (!On && _wasOn) _station.Sound.Raise(BarCue.Ek43Stop, at, "EK43");
            _station.Sound.Level(BarLoop.Ek43Motor, "EK43", at, On, grinding ? 1f : 0f, HopperBeansG, grinding ? GramsPerSecond : 0f);
            _wasGrinding = grinding;
            _wasOn = On;
        }

        /// <summary>夾片：沒夾杯子時貼著滑槽；夾著杯子時往外轉，壓著杯子的外壁；VR 拿著接粉杯靠近時先張開一點。</summary>
        void UpdateClamp()
        {
            if (_clamp == null) return;
            float open = BaristaLayout.Ek43ClampOpenDegrees;
            float target = 0f;
            if (CupClamped) target = -open;
            else if (_station.CatchCup != null && _station.CatchCup.IsHeld
                     && Vector3.Distance(_station.CatchCup.PlugPoint, CatchSpot.transform.position) < CatchSpot.CaptureRadius)
                target = -open * 1.3f;
            float speed = open / Mathf.Max(0.01f, _station.Feel.clampSnapSeconds);
            _clampAngle = Mathf.MoveTowards(_clampAngle, target, speed * Time.deltaTime);
            _clamp.localRotation = Quaternion.Euler(0f, 0f, _clampAngle);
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
