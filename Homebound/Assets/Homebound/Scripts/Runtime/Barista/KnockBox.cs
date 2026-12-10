using System;
using UnityEngine;
using Homebound.Interaction;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 敲渣桶（DESIGN.md §5 M5 第五批）：拿著沖煮把手對它「使用」，粉餅就掉進去（把手留在手上）。
    /// 桌面是對準它按 E；VR 是把濾杯往它的橫桿敲下去（速度夠才算，見 <see cref="Portafilter"/>）。
    /// </summary>
    public sealed class KnockBox : MonoBehaviour, IToolTarget
    {
        [SerializeField] string displayName = "敲渣桶";
        Transform _bar;
        BarStation _station;

        public string InteractableName => displayName;
        /// <summary>橫桿的位置（VR 的敲渣看濾杯離這裡多近）。</summary>
        public Vector3 BarPoint => _bar != null ? _bar.position : transform.position;
        public int KnockCount { get; private set; }

        public event Action<Portafilter> Knocked;

        public void Setup(Transform bar, BarStation station = null)
        {
            _bar = bar;
            _station = station;
        }

        public bool CanUse(IGrabbable tool, out string reason)
        {
            if (!(tool is Portafilter p))
            {
                reason = "要拿著沖煮把手才能敲";
                return false;
            }
            if (!p.HasGrounds)
            {
                reason = "把手是空的";
                return false;
            }
            reason = null;
            return true;
        }

        public void Use(IGrabbable tool, HandSide hand)
        {
            var p = (Portafilter)tool;
            bool spent = p.Spent;
            p.Knock();
            if (_station != null) _station.Sound.Raise(BarCue.Knock, BarPoint, string.Empty, spent ? 1f : 0f);
            KnockCount++;
            Knocked?.Invoke(p);
        }

        public string UseVerb(IGrabbable tool) => "敲掉粉餅";
    }
}
