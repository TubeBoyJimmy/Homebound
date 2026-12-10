using System;
using UnityEngine;
using Homebound.Core;

namespace Homebound.Runtime.Barista
{
    /// <summary>沖煮頭的壓力從哪裡來：Strada 是撥桿的角度，Leva 是拉霸的彈簧。</summary>
    public interface IPressureSource
    {
        /// <summary>現在的壓力（bar）。</summary>
        float PressureBar { get; }
        /// <summary>這一幀有多少水被推進粉餅（公克）：拉霸的活塞照這個量前進。</summary>
        void OnWaterMoved(float grams, float deltaTime);
    }

    /// <summary>
    /// 一個沖煮頭（DESIGN.md §5 M5 第五批）：上面是沖煮把手的插槽，下面的滴水盤是放杯子的位置。
    /// 把手鎖上、裡面有粉、壓力來了，就開始一次萃取（<see cref="EspressoShot"/>）；流出來的進到下面的杯子。
    /// <list type="bullet">
    /// <item>把手放進插槽之後會自動轉到鎖緊（VR 裡自己轉到底也可以，見 <see cref="Portafilter"/>）；鎖緊了才出水。</item>
    /// <item>這一杯的結果在「杯子不再接」的那一刻算：撥桿撥回、滴完；或萃取到一半把杯子拿走（拉霸機都是這樣收）。</item>
    /// <item>沒放把手、沒有粉、粉餅用過了：壓力來了只會出水，不算一杯。</item>
    /// </list>
    /// 插槽這個物件的方向：把手鎖緊時握柄沿著它的 −Z（朝向站在機器前面的人）。
    /// </summary>
    public sealed class EspressoGroup : MonoBehaviour
    {
        BarStation _station;
        IPressureSource _source;

        /// <summary>這個沖煮頭是哪一台機器的（<see cref="DrinkSources"/>）：有拉桿的是 Leva，其他是 Strada。</summary>
        public string SourceName => _source is LevaLever ? DrinkSources.Leva : DrinkSources.Strada;
        float _flowScale = 1f;
        float _lockAngle;
        bool _cupFinal;
        Transform _stream;
        SegmentDisplay _secondsDisplay;
        SegmentDisplay _gramsDisplay;
        bool _wasPressurised;
        bool _wasLocked;

        public string GroupName { get; private set; } = "沖煮頭";
        public ItemSocket Seat { get; private set; }
        public ItemSocket Tray { get; private set; }
        public Portafilter Loaded => Seat != null ? Seat.Occupant as Portafilter : null;
        public Cup CupOnTray => Tray != null ? Tray.Occupant as Cup : null;
        /// <summary>把手轉到鎖緊了。</summary>
        public bool Locked => Loaded != null && _lockAngle >= _station.Feel.groupLockDegrees - 0.01f;
        /// <summary>進行中的萃取（沒有就是 null）。</summary>
        public EspressoShot Shot { get; private set; }
        /// <summary>最近做完的那一次萃取的結果（照杯子接到的量算；沒放杯子是 0 公克的那種結果）。</summary>
        public DrinkResult LastResult { get; private set; }
        public float PressureBar => _source != null ? _source.PressureBar : 0f;
        /// <summary>壓力從哪裡來（Strada 的撥桿或 Leva 的拉霸）。</summary>
        public IPressureSource Source => _source;
        /// <summary>正在加壓或還在滴：這時把手拿不下來。</summary>
        public bool Brewing => Shot != null || (Loaded != null && PressureBar > EspressoShot.NoPressure);
        /// <summary>壓力來了但不算一杯（沒有把手、沒有粉、粉餅用過了）：只是出水。</summary>
        public bool Rinsing { get; private set; }

        public Vector3 SeatPoint => Seat.transform.position;
        /// <summary>把手鎖緊時握柄指的方向（世界座標，水平）。</summary>
        public Vector3 LockedHandleDirection => Vector3.ProjectOnPlane(-Seat.transform.forward, Vector3.up).normalized;

        public event Action<EspressoGroup> ShotStarted;
        public event Action<EspressoGroup, DrinkResult> ShotFinished;

        /// <summary>把手在插槽裡、握柄轉了 twist 度時的旋轉（0 = 剛插進去、握柄在左邊；鎖緊的角度 = 握柄朝正前方）。</summary>
        public Quaternion SeatRotation(float twist)
        {
            float lockDegrees = _station.Feel.groupLockDegrees;
            return Seat.transform.rotation * Quaternion.AngleAxis(lockDegrees - Mathf.Clamp(twist, 0f, lockDegrees), Vector3.up);
        }

        public void Setup(BarStation station, string groupName, ItemSocket seat, ItemSocket tray, IPressureSource source, float flowScale,
            Transform stream, SegmentDisplay secondsDisplay, SegmentDisplay gramsDisplay)
        {
            _station = station;
            GroupName = groupName;
            Seat = seat;
            Tray = tray;
            _source = source;
            _flowScale = flowScale;
            _stream = stream;
            _secondsDisplay = secondsDisplay;
            _gramsDisplay = gramsDisplay;
            Seat.Owner = this;
            Tray.Owner = this;
            Seat.Placed += OnPortafilterPlaced;
            Tray.Taken += OnCupTaken;
            Tray.Placed += _ => _cupFinal = false;
            if (_stream != null) _stream.gameObject.SetActive(false);
            ShowNumbers(0f, 0f);
        }

        void OnPortafilterPlaced(CarryItem item)
        {
            // VR：放開握把時握柄已經轉了多少，從那裡接著自動轉到鎖緊；桌面從 0 開始
            _lockAngle = item is Portafilter p ? Mathf.Clamp(p.HoverTwist, 0f, _station.Feel.groupLockDegrees) : 0f;
            ApplyLock();
        }

        void OnCupTaken(CarryItem item)
        {
            // 萃取到一半把杯子拿走：這一杯就算到這裡
            if (Shot != null && Shot.Started && !_cupFinal && item is Cup cup && cup.HasDrink)
            {
                cup.SetResult(Shot.Finish(cup.LiquidG), SourceName);
                LastResult = cup.Result;
                _cupFinal = true;
            }
        }

        void ApplyLock()
        {
            Portafilter p = Loaded;
            if (p != null) p.transform.localRotation = Quaternion.AngleAxis(_station.Feel.groupLockDegrees - _lockAngle, Vector3.up);
        }

        void Update()
        {
            if (_station == null) return;
            float dt = Time.deltaTime;
            BaristaFeel feel = _station.Feel;
            Portafilter loaded = Loaded;

            // 放進來的把手自動轉到鎖緊
            if (loaded != null && _lockAngle < feel.groupLockDegrees)
            {
                _lockAngle = Mathf.MoveTowards(_lockAngle, feel.groupLockDegrees, feel.groupLockDegrees / Mathf.Max(0.01f, feel.groupAutoLockSeconds) * dt);
                ApplyLock();
            }
            if (loaded == null) _lockAngle = 0f;

            float pressure = PressureBar;
            bool pressurised = pressure > EspressoShot.NoPressure;
            bool canBrew = loaded != null && Locked && loaded.HasGrounds && !loaded.Spent;
            if (Shot == null && pressurised && canBrew)
            {
                Shot = new EspressoShot(_station.Coffee, loaded.DoseG, loaded.Tamp, loaded.TiltDegrees, _flowScale, loaded.GroundsOnDirtyBasket);
                _cupFinal = false;
                _station.Sound.Raise(BarCue.ShotStart, SeatPoint, GroupName);
                ShotStarted?.Invoke(this);
            }
            Rinsing = pressurised && Shot == null;

            float moved = 0f;
            float intoCup = 0f;
            if (Shot != null)
            {
                float before = Shot.YieldG;
                Shot.Step(dt, pressure);
                float outG = Shot.YieldG - before;
                moved = Shot.LastMovedG;
                Cup cup = CupOnTray;
                if (cup != null && !_cupFinal && outG > 0f)
                {
                    cup.AddLiquid(outG, DrinkKind.Espresso);
                    intoCup = outG;
                }
                ShowNumbers(Shot.Seconds, cup != null ? cup.LiquidG : 0f);
                if (Shot.Started && !pressurised && !Shot.Dripping) FinishShot(loaded);
            }
            else if (Rinsing)
            {
                // 只是出水：讓拉霸照樣走完（每秒十幾公克）
                moved = 12f * dt;
            }
            _source?.OnWaterMoved(moved, dt);
            if (_stream != null)
            {
                bool flowing = (Shot != null && Shot.Dripping) || Rinsing;
                if (_stream.gameObject.activeSelf != flowing) _stream.gameObject.SetActive(flowing);
            }
            UpdateSound(pressure, pressurised, dt, intoCup);
        }

        /// <summary>
        /// 聲音的時刻（第八批 bar1）：閥開、閥關（壓力 0 ↔ 有壓力）、把手鎖上、卸下；每一幀交出壓力和流速、流進杯子的流量和杯子的滿度。
        /// </summary>
        void UpdateSound(float pressure, bool pressurised, float dt, float intoCup)
        {
            BarSoundEvents sound = _station.Sound;
            Vector3 at = SeatPoint;
            if (pressurised && !_wasPressurised) sound.Raise(BarCue.ValveOpen, at, GroupName, pressure);
            if (!pressurised && _wasPressurised) sound.Raise(BarCue.ValveClose, at, GroupName);
            bool locked = Locked;
            if (locked && !_wasLocked) sound.Raise(BarCue.PortafilterLock, at, GroupName);
            if (!locked && _wasLocked) sound.Raise(BarCue.PortafilterUnlock, at, GroupName);
            float flow = Shot != null ? Shot.FlowGPerSecond : Rinsing ? 12f : 0f;
            sound.Level(BarLoop.GroupPressure, GroupName, at, pressurised || (Shot != null && Shot.Dripping), pressure, flow, Rinsing ? 1f : 0f);
            Cup cup = CupOnTray;
            Vector3 cupAt = cup != null ? cup.transform.position : Tray.transform.position;
            sound.Level(BarLoop.CupStream, GroupName, cupAt, intoCup > 0f && dt > 0f, dt > 0f ? intoCup / dt : 0f,
                cup != null ? cup.LiquidG / Mathf.Max(1f, cup.CapacityG) : 0f);
            _wasPressurised = pressurised;
            _wasLocked = locked;
        }

        void FinishShot(Portafilter loaded)
        {
            Cup cup = CupOnTray;
            if (!_cupFinal)
            {
                LastResult = Shot.Finish(cup != null ? cup.LiquidG : 0f);
                if (cup != null && cup.HasDrink) cup.SetResult(LastResult, SourceName);
                _cupFinal = true;
            }
            if (loaded != null) loaded.MarkSpent();
            Shot = null;
            _station.Sound.Raise(BarCue.ShotFinished, cup != null ? cup.transform.position : SeatPoint, GroupName, cup != null ? cup.LiquidG : 0f);
            ShotFinished?.Invoke(this, LastResult);
        }

        /// <summary>
        /// 旁邊的熱水出水管在出水（吧台第二輪 B 段）：克數那一行顯示出水管下面那一杯的熱水（和萃取同一個螢幕，設計 §2.4）；秒數那一行空著。
        /// 這個沖煮頭正在萃取的時候不蓋掉萃取的數字。
        /// </summary>
        public void ShowHotWater(float grams)
        {
            if (Shot != null) return;
            if (_secondsDisplay != null) _secondsDisplay.Show(string.Empty);
            if (_gramsDisplay != null) _gramsDisplay.Show(grams, 1);
        }

        void ShowNumbers(float seconds, float grams)
        {
            if (_secondsDisplay != null) _secondsDisplay.Show(Mathf.FloorToInt(seconds).ToString());
            if (_gramsDisplay != null) _gramsDisplay.Show(grams, 1);
        }
    }
}
