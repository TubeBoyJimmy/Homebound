using System;
using UnityEngine;
using Homebound.Interaction;
using Homebound.Runtime.Interactables;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 沖煮把手（DESIGN.md §5 M5 第五批）：濾杯裡有多少粉、壓了沒、壓得怎麼樣、萃取過了沒，都記在它身上。
    /// 原點在濾杯的中心（杯口的高度）；握柄沿著自己的 −Z 伸出去。
    /// <list type="bullet">
    /// <item>放到磨豆機的把手架 → 出粉；放到填壓墊 → 可以填壓；放進沖煮頭 → 可以萃取；拿去敲渣桶 → 清掉粉餅。</item>
    /// <item>VR：拿著它靠近沖煮頭會被吸住（還在手上，只是位置被沖煮頭帶住），握柄從左邊往中間轉就是鎖緊；
    /// 鬆開握把它就留在沖煮頭上。要拿下來：握住、轉回左邊、拉開。往敲渣桶的橫桿敲下去就是敲渣。</item>
    /// <item>桌面：對準沖煮頭按 E 直接裝上（自動鎖上）；對準裝著的把手按 E 直接拿下來。</item>
    /// <item>正在萃取的時候拿不下來。</item>
    /// </list>
    /// </summary>
    public sealed class Portafilter : CarryItem, IHandDriven, IGrabGate
    {
        const float KnockCooldown = 0.6f;
        const float WipeCooldown = 0.5f;

        BarStation _station;
        Transform _grounds;
        Renderer _groundsRenderer;
        MaterialPropertyBlock _block;
        float _basketDepth = 0.024f;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly Color FreshColor = new Color(0.36f, 0.22f, 0.12f);
        static readonly Color SpentColor = new Color(0.14f, 0.09f, 0.06f);

        EspressoGroup _hoverGroup;
        EspressoGroup _grabbedFrom;
        bool _wasHovering;
        bool _clicked;
        float _lastKnock = -10f;
        float _lastWipe = -10f;
        Vector3 _gripLocalPosition;
        Quaternion _gripLocalRotation = Quaternion.identity;

        /// <summary>濾杯裡的粉（公克）。</summary>
        public float DoseG { get; private set; }
        /// <summary>填壓的力道（0–1）和歪了幾度。</summary>
        public float Tamp { get; private set; }
        public float TiltDegrees { get; private set; }
        public bool Tamped { get; private set; }
        /// <summary>萃取過了（粉餅是濕的，不能再用）。</summary>
        public bool Spent { get; private set; }
        public bool HasGrounds => DoseG > 0.05f;
        /// <summary>
        /// 粉碗是濕的、沾著殘粉（敲掉一個用過的粉餅之後；第八批 bar1）。用毛巾擦過（<see cref="WipeBasket"/>）才乾淨。
        /// 一開始、重新開店時是乾淨的。
        /// </summary>
        public bool BasketDirty { get; private set; }
        /// <summary>現在這一份粉是接在沒擦過的粉碗裡（萃取時交給 <see cref="Homebound.Core.EspressoShot"/>，多一個小小的扣分）。</summary>
        public bool GroundsOnDirtyBasket { get; private set; }
        /// <summary>現在裝在哪個沖煮頭上（放在它的插槽裡）；沒有就是 null。</summary>
        public EspressoGroup SeatedIn => Socket != null ? Socket.Owner as EspressoGroup : null;
        /// <summary>VR：拿在手上、被哪個沖煮頭吸住；沒有就是 null。</summary>
        public EspressoGroup HoveringAt => IsHeld ? _hoverGroup : null;
        /// <summary>吸住時握柄轉了多少（0 = 剛插進去、在左邊；到 <see cref="BaristaFeel.groupLockDegrees"/> = 鎖緊）。</summary>
        public float HoverTwist { get; private set; }

        public event Action<Portafilter> StateChanged;

        public bool LocksLook => false;
        public float AutoReleaseDistance => 0f;
        public Vector3 GripPoint => transform.position;
        public string PointerHint => string.Empty;
        public override Vector3 PlugPoint => HoveringAt != null ? HoveringAt.SeatPoint : transform.position;

        /// <summary>grounds 是代表粉的物件（底在濾杯底、往上長）；basketDepth 是濾杯的深度（公尺）。</summary>
        public void SetupPortafilter(BarStation station, Transform grounds, Renderer groundsRenderer, float basketDepth)
        {
            _station = station;
            _grounds = grounds;
            _groundsRenderer = groundsRenderer;
            _basketDepth = basketDepth;
            ShowGrounds();
        }

        // ---- 粉 ----

        public void AddGrounds(float grams)
        {
            if (grams <= 0f || Spent) return;
            if (!HasGrounds) GroundsOnDirtyBasket = BasketDirty;
            DoseG += grams;
            Tamped = false;
            Tamp = 0f;
            TiltDegrees = 0f;
            Changed();
        }

        public void ApplyTamp(float pressure, float tiltDegrees)
        {
            if (!HasGrounds || Spent) return;
            // 壓過再壓：力道取大的、歪的角度取新的那一次壓得比較重時的
            bool first = !Tamped;
            if (!Tamped || pressure >= Tamp) TiltDegrees = Mathf.Abs(tiltDegrees);
            Tamp = Mathf.Max(Tamp, Mathf.Clamp01(pressure));
            Tamped = true;
            if (first && _station != null) _station.Sound.Raise(BarCue.Tamp, transform.position, string.Empty, Tamp);
            Changed();
        }

        public void MarkSpent()
        {
            if (!HasGrounds) return;
            Spent = true;
            Changed();
        }

        /// <summary>敲掉粉餅：濾杯清空。敲掉的是用過的（濕的）粉餅時，粉碗變成濕的、沾著殘粉（要用毛巾擦）。</summary>
        public void Knock()
        {
            if (HasGrounds && Spent) BasketDirty = true;
            GroundsOnDirtyBasket = false;
            DoseG = 0f;
            Tamp = 0f;
            TiltDegrees = 0f;
            Tamped = false;
            Spent = false;
            Changed();
        }

        /// <summary>用毛巾擦乾淨粉碗（<see cref="BarTowel"/>）。</summary>
        public void WipeBasket()
        {
            if (HasGrounds) return;
            BasketDirty = false;
            Changed();
        }

        /// <summary>重新開店：粉餅清掉、粉碗是乾淨的。</summary>
        public void ResetClean()
        {
            Knock();
            BasketDirty = false;
            Changed();
        }

        void Changed()
        {
            ShowGrounds();
            StateChanged?.Invoke(this);
        }

        void ShowGrounds()
        {
            if (_grounds == null) return;
            _grounds.gameObject.SetActive(HasGrounds);
            if (!HasGrounds) return;
            float target = _station != null ? _station.Coffee.espressoDoseG : 18f;
            // 沒壓的粉是蓬的（裝到快滿），壓過之後往下沉
            float loose = Mathf.Clamp01(DoseG / target) * _basketDepth * 0.95f;
            float height = Tamped ? loose * Mathf.Lerp(0.85f, 0.6f, Tamp) : loose;
            Vector3 scale = _grounds.localScale;
            scale.y = Mathf.Max(0.001f, height);
            _grounds.localScale = scale;
            if (_groundsRenderer != null)
            {
                _block ??= new MaterialPropertyBlock();
                _groundsRenderer.GetPropertyBlock(_block);
                _block.SetColor(BaseColorId, Spent ? SpentColor : FreshColor);
                _groundsRenderer.SetPropertyBlock(_block);
            }
        }

        // ---- 抓、放 ----

        public bool CanGrab(HandSide hand, out string reason)
        {
            EspressoGroup group = SeatedIn;
            if (group != null && group.Brewing)
            {
                reason = "正在萃取，現在拿不下來";
                return false;
            }
            reason = null;
            return true;
        }

        public override void OnGrabbed(HandSide hand)
        {
            _grabbedFrom = SeatedIn;
            _hoverGroup = null;
            _wasHovering = false;
            HoverTwist = 0f;
            base.OnGrabbed(hand);
        }

        public override void OnReleased(HandSide hand)
        {
            base.OnReleased(hand);
            _grabbedFrom = null;
        }

        public override void AttachTo(Transform anchor)
        {
            base.AttachTo(anchor);
            _gripLocalPosition = transform.localPosition;
            _gripLocalRotation = transform.localRotation;
        }

        public override void Detach()
        {
            _hoverGroup = null;
            _wasHovering = false;
            base.Detach();
        }

        // ---- VR：手的位置 ----

        public void DriveByHand(HandSide hand, Vector3 position, Quaternion rotation, float deltaTime)
        {
            if (!IsHeld || _station == null) return;
            BaristaFeel feel = _station.Feel;
            // 從沖煮頭上握住它（VR）：還裝在上面，要轉回左邊再拉開
            if (_grabbedFrom != null)
            {
                _hoverGroup = _grabbedFrom;
                _grabbedFrom = null;
                HoverTwist = feel.groupLockDegrees;
                _clicked = true;
            }

            // 沒有被吸住的話，濾杯現在會在哪裡（照握的方式跟著手）
            Transform anchor = transform.parent;
            Vector3 freeBasket = anchor != null ? anchor.TransformPoint(_gripLocalPosition) : position;

            if (_hoverGroup == null)
            {
                EspressoGroup near = _station.FindGroupNear(freeBasket, this);
                if (near != null)
                {
                    _hoverGroup = near;
                    HoverTwist = 0f;
                    _clicked = false;
                    _station.Pulse(hand, feel.hapticClick);
                }
            }
            else
            {
                // 握柄繞著沖煮頭的角度：手在「鎖緊時握柄的方向」的左邊幾度
                Vector3 toHand = Vector3.ProjectOnPlane(position - _hoverGroup.SeatPoint, Vector3.up);
                float left = toHand.sqrMagnitude > 1e-6f
                    ? Vector3.SignedAngle(_hoverGroup.LockedHandleDirection, toHand, Vector3.up)
                    : feel.groupLockDegrees - HoverTwist;
                HoverTwist = feel.groupLockDegrees - Mathf.Clamp(left, 0f, feel.groupLockDegrees);
                bool locked = HoverTwist >= feel.groupLockDegrees - 0.5f;
                if (locked && !_clicked) _station.Pulse(hand, feel.hapticLimit);
                _clicked = locked;
                if (HoverTwist <= feel.groupLockDegrees * feel.groupUnlockFraction
                    && Vector3.Distance(freeBasket, _hoverGroup.SeatPoint) > feel.groupUnseatDistance)
                    _hoverGroup = null;
            }

            // 敲渣：濾杯往下敲到敲渣桶的橫桿
            KnockBox box = _station.KnockBox;
            if (_hoverGroup == null && box != null && HasGrounds && Time.time - _lastKnock > KnockCooldown
                && Vector3.Distance(freeBasket, box.BarPoint) < feel.knockRadius && Velocity.y < -feel.knockSpeed)
            {
                _lastKnock = Time.time;
                _station.Submit(Intent.Use(hand, box));
                _station.Pulse(hand, feel.hapticLimit);
            }

            // 擦粉碗：空的濾杯在毛巾上抹一下（毛巾在檯面上、或拿在另一隻手上都可以）
            BarTowel towel = _station.Towel;
            if (_hoverGroup == null && towel != null && !HasGrounds && Time.time - _lastWipe > WipeCooldown
                && Vector3.Distance(freeBasket, towel.WipePoint) < feel.towelWipeRadius && Velocity.magnitude > feel.towelWipeSpeed)
            {
                _lastWipe = Time.time;
                if (_station.Submit(Intent.Use(hand, towel)).Accepted) _station.Pulse(hand, feel.hapticClick);
            }
        }

        public void DriveByPointer(in PointerDrive pointer)
        {
            // 桌面：把手沒有連續的操作（裝上、敲渣都是按 E）
        }

        void LateUpdate()
        {
            if (!IsHeld) return;
            if (_hoverGroup != null)
            {
                // 被沖煮頭吸住：位置由沖煮頭決定，握柄的角度照手轉的
                transform.SetPositionAndRotation(_hoverGroup.SeatPoint, _hoverGroup.SeatRotation(HoverTwist));
                _wasHovering = true;
            }
            else if (_wasHovering)
            {
                transform.localPosition = _gripLocalPosition;
                transform.localRotation = _gripLocalRotation;
                _wasHovering = false;
            }
        }
    }
}
