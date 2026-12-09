using System;
using UnityEngine;
using Homebound.Interaction;
using Homebound.Runtime.Interactables;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 豆杯（DESIGN.md §5 M5 第五批）：裡面是秤好的一份豆子（手沖一次的量），倒進 EK43 的豆倉。原點在杯底中心。
    /// 桌面：拿著它對準豆倉按 E；VR：拿到豆倉上方、把杯子倒過來。
    /// </summary>
    public sealed class BeanCup : CarryItem, IHandDriven
    {
        float PourTilt => _station.Feel.beanCupPourTilt;
        float PourGPerSecond => _station.Feel.beanCupPourGPerSecond;

        BarStation _station;
        Transform _beans;
        float _fullG = 15f;
        float _innerHeight = 0.04f;

        public float BeansG { get; private set; }
        public bool HasBeans => BeansG > 0.05f;

        public event Action<BeanCup> Changed;

        public bool LocksLook => false;
        public float AutoReleaseDistance => 0f;
        public Vector3 GripPoint => transform.position;
        public string PointerHint => string.Empty;

        public void SetupBeanCup(BarStation station, Transform beans, float fullG, float innerHeight)
        {
            _station = station;
            _beans = beans;
            _fullG = fullG;
            _innerHeight = innerHeight;
            Refill();
        }

        /// <summary>重新裝一份豆子（整理吧台時）。</summary>
        public void Refill()
        {
            BeansG = _fullG;
            Show();
            Changed?.Invoke(this);
        }

        /// <summary>倒出最多 maxGrams 公克，回傳實際倒了多少。</summary>
        public float Take(float maxGrams)
        {
            float grams = Mathf.Min(BeansG, Mathf.Max(0f, maxGrams));
            if (grams <= 0f) return 0f;
            BeansG -= grams;
            if (BeansG < 0.05f) BeansG = 0f;
            Show();
            Changed?.Invoke(this);
            return grams;
        }

        public void DriveByPointer(in PointerDrive pointer)
        {
        }

        public void DriveByHand(HandSide hand, Vector3 position, Quaternion rotation, float deltaTime)
        {
            if (_station == null || !HasBeans || _station.Ek43 == null) return;
            if (Vector3.Angle(transform.up, Vector3.up) < PourTilt) return;
            // 杯口在豆倉開口的上方
            Vector3 mouth = transform.position + transform.up * (_innerHeight + 0.02f);
            if (_station.Ek43.IsOverHopper(mouth)) _station.Ek43.AddBeans(Take(PourGPerSecond * deltaTime));
        }

        void Show()
        {
            if (_beans == null) return;
            float fill = Mathf.Clamp01(BeansG / Mathf.Max(0.01f, _fullG));
            _beans.gameObject.SetActive(fill > 0.01f);
            Vector3 scale = _beans.localScale;
            scale.y = Mathf.Max(0.001f, _innerHeight * fill);
            _beans.localScale = scale;
        }
    }
}
