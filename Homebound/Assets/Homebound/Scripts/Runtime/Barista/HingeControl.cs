using System;
using UnityEngine;
using Homebound.Interaction;
using Homebound.Runtime.Interactables;

namespace Homebound.Runtime.Barista
{
    /// <summary>鉸鏈怎麼跟著手：擺動（看手繞著軸心的位置，例如拉霸、撥桿）、旋鈕（看手自己轉了多少，例如刻度盤）。</summary>
    public enum HingeDrive { Swing, Twist }

    /// <summary>
    /// 握著操作的鉸鏈（DESIGN.md §5 M5 第五批）：繞一根軸轉、有角度範圍的零件——拉霸、撥桿、刻度盤、開關。
    /// 這個元件掛在「會轉的那個物件」上（軸心就是它的位置），把手的碰撞體放在它底下。
    /// <list type="bullet">
    /// <item>VR：握著時每一幀照手的位置（或手的轉動）算角度。抓住的那一刻記下角度差，所以不會跳。</item>
    /// <item>桌面：握著時照滑鼠的移動量轉。</item>
    /// <item>角度也可以由程式設定（<see cref="SetAngle"/>，例如彈簧把拉霸帶回去）；<see cref="Locked"/> 時不能抓。</item>
    /// </list>
    /// 它只管角度；角度代表什麼（壓力、粗細）由用它的器材決定。
    /// </summary>
    public class HingeControl : MonoBehaviour, IHandDriven, IGrabGate
    {
        [SerializeField] string displayName = "把手";
        [SerializeField] string pointerHint = "按住左鍵拖";

        Vector3 _axis = Vector3.right;
        Vector3 _handle = new Vector3(0f, 0.2f, 0f);
        float _min;
        float _max = 90f;
        HingeDrive _drive;
        Vector2 _pointerDegrees = new Vector2(0f, -1f);
        float _autoRelease = 0.3f;
        Quaternion _baseRotation;
        bool _configured;
        bool _firstDrive;
        float _grabOffset;
        Quaternion _lastHandRotation;

        public string InteractableName => displayName;
        public string PointerHint => pointerHint;
        /// <summary>現在的角度（度）。</summary>
        public float Angle { get; private set; }
        public float MinAngle => _min;
        public float MaxAngle => _max;
        /// <summary>角度在範圍裡的比例（0 = 最小、1 = 最大）。</summary>
        public float Value01 => Mathf.Approximately(_max, _min) ? 0f : Mathf.InverseLerp(_min, _max, Angle);
        public bool IsHeld { get; private set; }
        public HandSide HeldBy { get; private set; }
        /// <summary>鎖住時不能抓（例如彈簧正在把拉霸帶回去）。</summary>
        public bool Locked { get; set; }
        public string LockedReason { get; set; } = "現在動不了";
        public bool LocksLook => true;
        public float AutoReleaseDistance => _autoRelease;

        /// <summary>角度變了（不管是手、滑鼠還是程式）。</summary>
        public event Action<float> Changed;
        public event Action Grabbed;
        public event Action Released;

        /// <summary>
        /// 設定（建造器呼叫一次）。軸和握點都寫在「父物件的座標系」裡，角度 0 是呼叫這個方法時的姿勢。
        /// </summary>
        /// <param name="axis">轉軸的方向（照右手定則，角度是正的往哪邊轉）。</param>
        /// <param name="handleAtZero">角度 0 時握點相對於軸心的位置。</param>
        /// <param name="pointerDegrees">桌面：滑鼠往右 1 度、往上 1 度，各轉幾度（可以是負的）。</param>
        public void Configure(string name, Vector3 axis, Vector3 handleAtZero, float minAngle, float maxAngle, HingeDrive drive,
            Vector2 pointerDegrees, float autoReleaseDistance, string hint = null)
        {
            displayName = name;
            _axis = axis.normalized;
            _handle = handleAtZero;
            _min = Mathf.Min(minAngle, maxAngle);
            _max = Mathf.Max(minAngle, maxAngle);
            _drive = drive;
            _pointerDegrees = pointerDegrees;
            _autoRelease = autoReleaseDistance;
            if (hint != null) pointerHint = hint;
            _baseRotation = transform.localRotation;
            _configured = true;
            Angle = Mathf.Clamp(0f, _min, _max);
            Apply();
        }

        void Awake()
        {
            if (!_configured) _baseRotation = transform.localRotation;
        }

        Vector3 WorldAxis => transform.parent != null ? transform.parent.TransformDirection(_axis) : _axis;

        Vector3 WorldHandleAt(float angle)
        {
            Vector3 local = Quaternion.AngleAxis(angle, _axis) * _handle;
            return transform.parent != null ? transform.parent.TransformDirection(local) : local;
        }

        public Vector3 GripPoint => transform.position + WorldHandleAt(Angle);

        public bool CanGrab(HandSide hand, out string reason)
        {
            reason = Locked ? LockedReason : null;
            return !Locked;
        }

        public void OnGrabbed(HandSide hand)
        {
            IsHeld = true;
            HeldBy = hand;
            _firstDrive = true;
            Grabbed?.Invoke();
        }

        public void OnReleased(HandSide hand)
        {
            IsHeld = false;
            Released?.Invoke();
        }

        public void DriveByHand(HandSide hand, Vector3 position, Quaternion rotation, float deltaTime)
        {
            if (!IsHeld || Locked) return;
            Vector3 axis = WorldAxis;
            if (_drive == HingeDrive.Twist)
            {
                if (_firstDrive)
                {
                    _firstDrive = false;
                    _lastHandRotation = rotation;
                    return;
                }
                float twist = TwistDegrees(rotation * Quaternion.Inverse(_lastHandRotation), axis);
                _lastHandRotation = rotation;
                SetAngle(Angle + twist);
                return;
            }

            // 擺動：手繞著軸心的角度（投影到垂直於軸的平面上），和角度 0 時握點的方向比
            Vector3 reference = Vector3.ProjectOnPlane(WorldHandleAt(0f), axis);
            Vector3 toHand = Vector3.ProjectOnPlane(position - transform.position, axis);
            if (reference.sqrMagnitude < 1e-8f || toHand.sqrMagnitude < 1e-6f) return;
            float handAngle = Vector3.SignedAngle(reference, toHand, axis);
            if (_firstDrive)
            {
                _firstDrive = false;
                _grabOffset = Angle - handAngle;
            }
            float target = handAngle + _grabOffset;
            // 手繞過 ±180 度時角度不能跳一整圈：選離現在最近的那一個
            target += 360f * Mathf.Round((Angle - target) / 360f);
            SetAngle(target);
        }

        public void DriveByPointer(in PointerDrive pointer)
        {
            if (!IsHeld || Locked) return;
            float delta = pointer.Delta.x * _pointerDegrees.x + pointer.Delta.y * _pointerDegrees.y;
            if (Mathf.Abs(delta) > 1e-5f) SetAngle(Angle + delta);
        }

        /// <summary>直接設定角度（會夾在範圍內）。</summary>
        public void SetAngle(float angle)
        {
            float clamped = Mathf.Clamp(angle, _min, _max);
            if (Mathf.Approximately(clamped, Angle)) return;
            Angle = clamped;
            Apply();
            Changed?.Invoke(Angle);
        }

        void Apply()
        {
            transform.localRotation = Quaternion.AngleAxis(Angle, _axis) * _baseRotation;
        }

        /// <summary>一個旋轉裡「繞著 axis 轉」的那一部分（度，-180–180）。</summary>
        public static float TwistDegrees(Quaternion rotation, Vector3 axis)
        {
            axis.Normalize();
            var vector = new Vector3(rotation.x, rotation.y, rotation.z);
            float along = Vector3.Dot(vector, axis);
            float angle = 2f * Mathf.Atan2(along, rotation.w) * Mathf.Rad2Deg;
            if (angle > 180f) angle -= 360f;
            if (angle < -180f) angle += 360f;
            return angle;
        }
    }
}
