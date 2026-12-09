using UnityEngine;
using Homebound.Interaction;
using Homebound.Runtime.Interactables;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 填壓器（DESIGN.md §5 M5 第五批）：拿著它往放好的沖煮把手（在填壓墊或磨豆機的把手架上）壓下去。
    /// 原點在壓粉的那一面的中心，握柄往自己的 +Y。
    /// <list type="bullet">
    /// <item>VR：對準濾杯往下壓——壓多深就是力道，壓到最深時填壓器歪幾度就是壓歪幾度；提起來就壓完了。</item>
    /// <item>桌面：拿著它對準把手，按住左鍵蓄力、放開；按住的時候滑鼠動得越多，壓得越歪。</item>
    /// </list>
    /// 結果記在把手上（<see cref="Portafilter.ApplyTamp"/>）。
    /// </summary>
    public sealed class Tamper : CarryItem, IHandDriven
    {
        BarStation _station;
        Portafilter _pressing;
        float _pressure;
        float _tilt;

        /// <summary>正在壓的把手（沒有就是 null）和目前的力道（0–1）。</summary>
        public Portafilter Pressing => _pressing;
        public float Pressure => Mathf.Clamp01(_pressure);
        public float Tilt => _tilt;

        public bool LocksLook => false;
        public float AutoReleaseDistance => 0f;
        public Vector3 GripPoint => transform.position;
        public string PointerHint => _pressing != null ? $"填壓 {Mathf.RoundToInt(Pressure * 100f)}%（放開左鍵）" : "對準沖煮把手，按住左鍵填壓";

        public void SetupTamper(BarStation station)
        {
            _station = station;
        }

        /// <summary>這支把手現在能不能壓：放在某個放置點上（不在沖煮頭上）、有粉、還沒用過。</summary>
        public static bool CanTamp(Portafilter p)
        {
            return p != null && !p.IsHeld && p.Socket != null && p.SeatedIn == null && p.HasGrounds && !p.Spent;
        }

        public override void OnReleased(HandSide hand)
        {
            Finish();
            base.OnReleased(hand);
        }

        public void DriveByPointer(in PointerDrive pointer)
        {
            if (_station == null) return;
            BaristaFeel feel = _station.Feel;
            Portafilter target = pointer.Aimed as Portafilter;
            if (pointer.Use && CanTamp(target))
            {
                if (_pressing != target)
                {
                    Finish();
                    _pressing = target;
                    _pressure = 0f;
                    _tilt = 0f;
                }
                _pressure += pointer.DeltaTime / Mathf.Max(0.05f, feel.tampSecondsToFull);
                _tilt += pointer.Delta.magnitude * feel.tampWobbleGain;
                return;
            }
            // 放開左鍵、或準心離開了把手：壓完
            Finish();
        }

        public void DriveByHand(HandSide hand, Vector3 position, Quaternion rotation, float deltaTime)
        {
            if (_station == null) return;
            BaristaFeel feel = _station.Feel;
            Vector3 face = transform.position;
            if (_pressing == null)
            {
                // 找填壓器正下方、放好的把手
                foreach (Portafilter p in _station.Portafilters)
                {
                    if (!CanTamp(p)) continue;
                    Vector3 basket = p.transform.position;
                    float horizontal = Vector2.Distance(new Vector2(face.x, face.z), new Vector2(basket.x, basket.z));
                    if (horizontal > feel.tampAlignRadius || face.y > basket.y || face.y < basket.y - feel.tampDepthMeters * 3f) continue;
                    _pressing = p;
                    _pressure = 0f;
                    _tilt = 0f;
                    _station.Pulse(hand, feel.hapticClick);
                    break;
                }
                if (_pressing == null) return;
            }

            Vector3 rim = _pressing.transform.position;
            float depth = rim.y - face.y;
            float sideways = Vector2.Distance(new Vector2(face.x, face.z), new Vector2(rim.x, rim.z));
            if (!CanTamp(_pressing) || depth < -0.005f || sideways > feel.tampAlignRadius * 1.6f)
            {
                // 提起來了（或移開了）：壓完
                Finish();
                return;
            }
            float pressure = Mathf.Clamp01(depth / Mathf.Max(0.001f, feel.tampDepthMeters));
            if (pressure > _pressure)
            {
                if (_pressure < 1f && pressure >= 1f) _station.Pulse(hand, feel.hapticLimit);
                _pressure = pressure;
                _tilt = Vector3.Angle(transform.up, Vector3.up);
            }
        }

        void Finish()
        {
            if (_pressing != null && _pressure > 0.02f && CanTamp(_pressing)) _pressing.ApplyTamp(Mathf.Clamp01(_pressure), _tilt);
            _pressing = null;
            _pressure = 0f;
            _tilt = 0f;
        }
    }
}
