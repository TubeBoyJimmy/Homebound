using UnityEngine;
using UniVRM10;

namespace Homebound.Runtime.Characters
{
    /// <summary>
    /// 視線（DESIGN.md §2.5）：玩家盯著她看超過 <see cref="NoticeSeconds"/> 秒，她會轉頭看回來 2–4 秒，
    /// 然後移開視線，並在 5–8 秒內不再看回來（不會一直盯著玩家）。
    /// 頭用 Animator 的 LookAt IK 轉；眼睛用 VRM 的 LookAt 看同一個目標。
    /// 視線只影響她的反應動畫，不改任何關係數值。
    /// 必須掛在有 Animator 的物件上（VRM 根節點），OnAnimatorIK 才會被呼叫；Animator 的 Base Layer 要開 IK Pass。
    /// </summary>
    public sealed class CharacterGaze : MonoBehaviour
    {
        /// <summary>玩家要盯著她多久，她才會注意到。</summary>
        public const float NoticeSeconds = 0.6f;
        public const float MinLookSeconds = 2f;
        public const float MaxLookSeconds = 4f;
        public const float MinCooldownSeconds = 5f;
        public const float MaxCooldownSeconds = 8f;
        /// <summary>玩家畫面中心離她的頭幾度以內，算是在看她（桌面版的視線＝畫面中心，DESIGN.md §2.9）。</summary>
        public const float WatchedAngleDegrees = 12f;
        public const float MaxWatchDistance = 8f;
        /// <summary>轉頭和轉回來各花多久。</summary>
        public const float BlendSeconds = 0.35f;

        const float BodyWeight = 0.15f;
        const float HeadWeight = 0.7f;
        const float ClampWeight = 0.5f;
        const float AheadDistance = 2f;

        public enum Phase
        {
            /// <summary>沒在看玩家；玩家看她夠久就會看回來。</summary>
            Idle,
            /// <summary>正在看玩家。</summary>
            LookingBack,
            /// <summary>剛移開視線，這段時間不會再看回來。</summary>
            Cooldown,
        }

        Animator _animator;
        Transform _eyeTarget;
        System.Random _random;
        float _watchedSeconds;
        float _phaseSeconds;
        float _phaseLength;

        public Phase State { get; private set; } = Phase.Idle;
        /// <summary>轉向玩家的程度（0 看前方，1 看玩家）。</summary>
        public float Weight { get; private set; }
        /// <summary>這一幀玩家有沒有在看她。</summary>
        public bool IsWatched { get; private set; }
        /// <summary>看的人（玩家的頭或攝影機）。</summary>
        public Transform Viewer { get; set; }

        /// <summary>
        /// 「現在看向這個點」（第八批 W4-A daily 的掛勾：她盯著月台的海報、看窗外、看手上的書）：設了之後，沒有在看玩家的時候頭和眼睛看這一點
        /// （看回玩家的那幾秒照原本的權重轉過去）。null（預設）＝和原本一樣看前方。只改外觀，不碰任何數值。
        /// </summary>
        public Vector3? FocusPoint { get; set; }

        /// <summary>
        /// 不理會玩家的視線（第八批 W4-A daily 的掛勾：她睡著的時候不會「注意到你在看」而轉頭）。true 的時候不會看回玩家，正在看的也轉回去。
        /// false（預設）＝和原本一樣。
        /// </summary>
        public bool IgnoreViewer { get; set; }

        /// <summary>看著 <see cref="FocusPoint"/> 時頭轉過去的程度。</summary>
        public const float FocusHeadWeight = 0.8f;

        public void Init(Animator animator, Vrm10Instance vrm, Transform viewer, int seed)
        {
            _animator = animator;
            Viewer = viewer;
            _random = new System.Random(seed);
            _eyeTarget = new GameObject("GazeTarget").transform;
            _eyeTarget.SetParent(transform, false);
            _eyeTarget.position = AheadPoint();
            vrm.LookAtTargetType = VRM10ObjectLookAt.LookAtTargetTypes.SpecifiedTransform;
            vrm.LookAtTarget = _eyeTarget;
        }

        /// <summary>立刻回到「看前方」：換場景、事件開始時用（測試也用它從乾淨的狀態開始）。</summary>
        /// <summary>馬上轉頭看玩家 seconds 秒，之後照常移開視線（R13：手或頭伸進她的個人空間時）。</summary>
        public void LookAtViewer(float seconds)
        {
            if (Viewer == null || IgnoreViewer) return;
            Enter(Phase.LookingBack, seconds);
        }

        public void ResetToIdle()
        {
            Enter(Phase.Idle, 0f);
            Weight = 0f;
        }

        /// <summary>頭的位置（Animator 的頭骨）。</summary>
        public Vector3 HeadPosition
        {
            get
            {
                Transform head = _animator != null ? _animator.GetBoneTransform(HumanBodyBones.Head) : null;
                return head != null ? head.position : transform.position + Vector3.up * 1.4f;
            }
        }

        void Update()
        {
            if (_animator == null) return;
            float dt = Time.deltaTime;
            IsWatched = !IgnoreViewer && IsWatchedBy(Viewer);
            _phaseSeconds += dt;
            switch (State)
            {
                case Phase.Idle:
                    _watchedSeconds = IsWatched ? _watchedSeconds + dt : 0f;
                    if (_watchedSeconds >= NoticeSeconds) Enter(Phase.LookingBack, Range(MinLookSeconds, MaxLookSeconds));
                    break;
                case Phase.LookingBack:
                    if (_phaseSeconds >= _phaseLength) Enter(Phase.Cooldown, Range(MinCooldownSeconds, MaxCooldownSeconds));
                    break;
                case Phase.Cooldown:
                    if (_phaseSeconds >= _phaseLength) Enter(Phase.Idle, 0f);
                    break;
            }

            float target = State == Phase.LookingBack && Viewer != null && !IgnoreViewer ? 1f : 0f;
            Weight = Mathf.MoveTowards(Weight, target, dt / BlendSeconds);
            Vector3 rest = FocusPoint ?? AheadPoint();
            _eyeTarget.position = Viewer != null ? Vector3.Lerp(rest, Viewer.position, Weight) : rest;
        }

        void OnAnimatorIK(int layerIndex)
        {
            if (_animator == null) return;
            if (FocusPoint.HasValue)
            {
                // 「現在看向這個點」：沒有在看玩家時看那一點；看回玩家的那幾秒照原本的權重轉過去
                Vector3 focus = FocusPoint.Value;
                _animator.SetLookAtWeight(FocusHeadWeight, BodyWeight, HeadWeight, 0f, ClampWeight);
                _animator.SetLookAtPosition(Viewer != null ? Vector3.Lerp(focus, Viewer.position, Weight) : focus);
                return;
            }
            if (Viewer == null || Weight <= 0f)
            {
                _animator.SetLookAtWeight(0f);
                return;
            }
            _animator.SetLookAtWeight(Weight, BodyWeight, HeadWeight, 0f, ClampWeight);
            _animator.SetLookAtPosition(Viewer.position);
        }

        bool IsWatchedBy(Transform viewer)
        {
            if (viewer == null) return false;
            Vector3 toHead = HeadPosition - viewer.position;
            if (toHead.sqrMagnitude > MaxWatchDistance * MaxWatchDistance) return false;
            return Vector3.Angle(viewer.forward, toHead) <= WatchedAngleDegrees;
        }

        Vector3 AheadPoint()
        {
            return HeadPosition + transform.forward * AheadDistance;
        }

        void Enter(Phase phase, float length)
        {
            State = phase;
            _phaseSeconds = 0f;
            _phaseLength = length;
            _watchedSeconds = 0f;
        }

        float Range(float min, float max)
        {
            return min + (float)_random.NextDouble() * (max - min);
        }
    }
}
