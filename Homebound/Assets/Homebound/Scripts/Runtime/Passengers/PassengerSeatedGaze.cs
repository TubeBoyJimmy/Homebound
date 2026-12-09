using UnityEngine;

namespace Homebound.Runtime.Passengers
{
    /// <summary>
    /// 坐著的背景人物看向這個地點「會看的東西」（電影院的銀幕、水族館的水槽…；地點用 LocationRoot.AddGazeTarget 指定）。
    /// 沒有這個元件時，背景人物照坐姿動畫原本的樣子——那是通勤的坐姿，頭微微低著，在電車上很自然，
    /// 在電影院就像整排的人都在滑手機（2026-12-10 用她本人看電影院時發現的）。
    /// <para>
    /// 只轉頭（Animator 的 LookAt IK：頭為主、上半身一點點），目標是固定的一個點，不會跟著玩家或任何人：
    /// 背景人物不會注意到任何事（R15）。必須掛在有 Animator 的物件上，OnAnimatorIK 才會被呼叫。
    /// </para>
    /// </summary>
    public sealed class PassengerSeatedGaze : MonoBehaviour
    {
        /// <summary>會看的東西要在座位正前方這個角度以內（水平）才看：不會為了看銀幕把頭扭到背後。</summary>
        public const float MaxYawDegrees = 65f;
        /// <summary>太近的不看（低頭看自己腳邊的東西很怪）。</summary>
        public const float MinDistance = 1.5f;
        const float BodyWeight = 0.08f;
        const float HeadWeight = 0.9f;
        /// <summary>轉頭的幅度上限（0 不限制、1 完全不轉）：留一點餘裕，脖子不會折過頭。</summary>
        const float ClampWeight = 0.45f;

        Animator _animator;

        /// <summary>看的那一點（世界座標）。</summary>
        public Vector3 Target { get; private set; }
        /// <summary>轉向那一點的程度（0–1）：每個人不太一樣，整排的頭不會像複製出來的。</summary>
        public float Weight { get; private set; }

        public void Init(Animator animator, Vector3 worldTarget, float weight)
        {
            _animator = animator;
            Target = worldTarget;
            Weight = Mathf.Clamp01(weight);
        }

        void OnAnimatorIK(int layerIndex)
        {
            if (layerIndex != 0 || _animator == null) return;
            _animator.SetLookAtWeight(Weight, BodyWeight, HeadWeight, 0f, ClampWeight);
            _animator.SetLookAtPosition(Target);
        }
    }
}
