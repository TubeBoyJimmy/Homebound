using System;
using UnityEngine;
using Homebound.Interaction;
using Homebound.Runtime.Interactables;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 接粉杯（DESIGN.md §5 M5 第五批）：放在 EK43 的出粉口下面接粉，再倒進濾杯。原點在杯底中心。
    /// 裡面的粉記著是用哪個刻度磨的。桌面：拿著它對準濾杯按 E；VR：拿到濾杯上方、把杯子倒過來。
    /// </summary>
    public sealed class CatchCup : CarryItem, IHandDriven
    {
        float PourTilt => _station.Feel.catchCupPourTilt;
        float PourGPerSecond => _station.Feel.catchCupPourGPerSecond;

        BarStation _station;
        Transform _grounds;
        float _fullG = 20f;
        float _innerHeight = 0.05f;

        public float GroundsG { get; private set; }
        /// <summary>這些粉的刻度（混了不同刻度時是照重量的平均）。</summary>
        public float Grind { get; private set; }
        public bool HasGrounds => GroundsG > 0.05f;

        public event Action<CatchCup> Changed;

        public bool LocksLook => false;
        public float AutoReleaseDistance => 0f;
        public Vector3 GripPoint => transform.position;
        public string PointerHint => string.Empty;

        public void SetupCatchCup(BarStation station, Transform grounds, float fullG, float innerHeight)
        {
            _station = station;
            _grounds = grounds;
            _fullG = fullG;
            _innerHeight = innerHeight;
            Show();
        }

        public void AddGrounds(float grams, float grind)
        {
            if (grams <= 0f) return;
            Grind = (Grind * GroundsG + grind * grams) / (GroundsG + grams);
            GroundsG += grams;
            Show();
            Changed?.Invoke(this);
        }

        public float Take(float maxGrams)
        {
            float grams = Mathf.Min(GroundsG, Mathf.Max(0f, maxGrams));
            if (grams <= 0f) return 0f;
            GroundsG -= grams;
            if (GroundsG < 0.05f) GroundsG = 0f;
            Show();
            Changed?.Invoke(this);
            return grams;
        }

        public void Empty()
        {
            GroundsG = 0f;
            Show();
            Changed?.Invoke(this);
        }

        public void DriveByPointer(in PointerDrive pointer)
        {
        }

        public void DriveByHand(HandSide hand, Vector3 position, Quaternion rotation, float deltaTime)
        {
            if (_station == null || !HasGrounds || _station.PourOver == null) return;
            if (Vector3.Angle(transform.up, Vector3.up) < PourTilt) return;
            Vector3 mouth = transform.position + transform.up * (_innerHeight + 0.02f);
            PourOverStation station = _station.PourOver;
            if (!station.IsOverDripper(mouth) || !station.CanTakeGrounds(out _)) return;
            float grind = Grind;
            station.AddGrounds(Take(PourGPerSecond * deltaTime), grind);
        }

        void Show()
        {
            if (_grounds == null) return;
            float fill = Mathf.Clamp01(GroundsG / Mathf.Max(0.01f, _fullG));
            _grounds.gameObject.SetActive(fill > 0.01f);
            Vector3 scale = _grounds.localScale;
            scale.y = Mathf.Max(0.001f, _innerHeight * fill);
            _grounds.localScale = scale;
        }
    }
}
