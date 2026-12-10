using UnityEngine;
using Homebound.Core;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// Leva 的拉霸（DESIGN.md §5 M5 第五批）：握住往下拉到底（水進來，預浸）、放手，彈簧把它慢慢帶回去，回彈的過程就是萃取。
    /// 拉霸本身是一個 <see cref="HingeControl"/>（角度 0 在頂、最大角度在底）；彈簧的規則在 <see cref="LeverSpring"/>。
    /// <list type="bullet">
    /// <item>握著、拉到底：算拉到底了（預浸開始）。</item>
    /// <item>拉到底之後放手，或握著把它抬回去一段：彈簧接手。這時拉霸鎖住不能抓，角度照活塞走的距離慢慢回到頂。</item>
    /// <item>沒拉到底就放手：彈回頂端，什麼都不會發生。</item>
    /// </list>
    /// </summary>
    public sealed class LevaLever : MonoBehaviour, IPressureSource
    {
        BarStation _station;
        LeverSpring _spring;
        bool _pulling;
        bool _wasReturning;

        public HingeControl Hinge { get; private set; }
        public LeverSpring Spring => _spring;
        /// <summary>拉到底了、還握著（預浸中）。</summary>
        public bool HeldDown => _spring != null && _spring.HeldDown;
        /// <summary>彈簧正在把拉霸帶回去。</summary>
        public bool Returning => _spring != null && _spring.Returning;

        public void Setup(BarStation station, HingeControl hinge)
        {
            _station = station;
            Hinge = hinge;
            _spring = new LeverSpring(station.Coffee);
            hinge.Released += OnReleased;
            hinge.LockedReason = "彈簧還在回彈";
        }

        public float PressureBar => _spring != null ? _spring.PressureBar : 0f;

        void OnReleased()
        {
            if (_spring.HeldDown) LetGo();
        }

        void LetGo()
        {
            _spring.Release();
            Hinge.Locked = true;
            _station.Sound.Raise(BarCue.LevaReleased, Hinge.GripPoint, name);
        }

        /// <summary>聲音（第八批 bar1）：開始往下拉、拉到底、放手、回到頂；每一幀交出拉霸的位置、壓力和狀態。</summary>
        void UpdateSound()
        {
            BarSoundEvents sound = _station.Sound;
            bool returning = _spring.Returning;
            bool away = Hinge.Value01 > 0.02f;
            if (Hinge.IsHeld && away && !_pulling && !returning && !_spring.HeldDown)
            {
                _pulling = true;
                sound.Raise(BarCue.LevaPullStart, Hinge.GripPoint, name);
            }
            if (!away) _pulling = false;
            if (!returning && _wasReturning) sound.Raise(BarCue.LevaTop, Hinge.GripPoint, name);
            _wasReturning = returning;
            float state = _spring.HeldDown ? 1f : returning ? 2f : 0f;
            sound.Level(BarLoop.LevaLever, name, Hinge.GripPoint, away || state > 0f, Hinge.Value01, PressureBar, state);
        }

        public void OnWaterMoved(float grams, float deltaTime)
        {
            if (_spring.Returning) _spring.Advance(grams);
        }

        void Update()
        {
            if (_station == null) return;
            UpdateLever();
            UpdateSound();
        }

        void UpdateLever()
        {
            BaristaFeel feel = _station.Feel;
            float fraction = Hinge.Value01;
            if (_spring.Returning)
            {
                // 彈簧帶著拉霸回去：角度照活塞走的距離
                Hinge.SetAngle(Mathf.Lerp(Hinge.MaxAngle, Hinge.MinAngle, _spring.Travel));
                return;
            }
            if (Hinge.Locked && !_spring.HeldDown)
            {
                // 剛走完：回到頂、解鎖
                Hinge.SetAngle(Hinge.MinAngle);
                Hinge.Locked = false;
                return;
            }
            if (Hinge.IsHeld)
            {
                if (!_spring.HeldDown && fraction >= feel.leverCockedFraction)
                {
                    _spring.Cock();
                    _station.Pulse(Hinge.HeldBy, feel.hapticLimit);
                    _station.Sound.Raise(BarCue.LevaCocked, Hinge.GripPoint, name);
                }
                else if (_spring.HeldDown && fraction < feel.leverLetGoFraction)
                {
                    // 握著把它抬回去：當作放手
                    LetGo();
                }
                return;
            }
            // 沒人握、也沒拉到底：彈回頂端
            if (!_spring.HeldDown && Hinge.Angle > Hinge.MinAngle)
                Hinge.SetAngle(Mathf.MoveTowards(Hinge.Angle, Hinge.MinAngle, feel.leverSnapBackDegreesPerSecond * Time.deltaTime));
        }
    }
}
