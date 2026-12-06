using System.Collections.Generic;
using UnityEngine;
using UniVRM10;

namespace Homebound.Runtime.Characters
{
    /// <summary>角色可以做的表情，對應 VRM 的預設表情（preset）。</summary>
    public enum FaceExpression
    {
        Neutral,
        Happy,
        Surprised,
        Sad,
        Angry,
        Relaxed,
    }

    /// <summary>
    /// 表情 API：呼叫 <see cref="SetExpression"/> 後，在 <see cref="BlendSeconds"/> 秒內平滑換成新表情。
    /// 模型沒有的表情（VRM 裡沒有這個 preset，或 preset 是空的）不會切換：回傳 false，並在 Console 警告。
    /// 眨眼由 CharacterBlink 負責；表情若設定了 overrideBlink，VRM 會自動壓掉眨眼。
    /// </summary>
    public sealed class CharacterFace : MonoBehaviour
    {
        public const float BlendSeconds = 0.2f;
        /// <summary>
        /// 「稍微困擾」：難過的表情（眉毛中間往上）只用一半的強度（你 2026-12-06：R13 站著時退開，加上稍微困擾的表情）。
        /// 模型沒有難過的表情時，改用生氣的表情同樣一半的強度（見 <see cref="SetSlightlyTroubled"/>）。
        /// </summary>
        public const float SlightlyTroubledWeight = 0.5f;

        /// <summary>需要權重的表情（Neutral 是全部歸零，不需要）。</summary>
        static readonly FaceExpression[] Weighted =
        {
            FaceExpression.Happy,
            FaceExpression.Surprised,
            FaceExpression.Sad,
            FaceExpression.Angry,
            FaceExpression.Relaxed,
        };

        /// <summary>F2 依序切換時用的順序。</summary>
        public static readonly FaceExpression[] CycleOrder =
        {
            FaceExpression.Neutral,
            FaceExpression.Happy,
            FaceExpression.Surprised,
            FaceExpression.Sad,
            FaceExpression.Angry,
            FaceExpression.Relaxed,
        };

        readonly HashSet<FaceExpression> _supported = new HashSet<FaceExpression> { FaceExpression.Neutral };
        readonly float[] _weights = new float[Weighted.Length];
        Vrm10RuntimeExpression _expression;

        public FaceExpression Current { get; private set; } = FaceExpression.Neutral;
        /// <summary>目前表情的強度（0–1；一般是 1）。</summary>
        public float CurrentWeight { get; private set; } = 1f;

        public void Init(Vrm10Instance instance)
        {
            _expression = instance.Runtime.Expression;
            foreach ((ExpressionPreset preset, VRM10Expression clip) in instance.Vrm.Expression.Clips)
            {
                if (clip == null || IsEmpty(clip)) continue;
                if (TryFromPreset(preset, out FaceExpression face)) _supported.Add(face);
            }
        }

        public bool Supports(FaceExpression expression)
        {
            return _supported.Contains(expression);
        }

        /// <summary>換成某個表情；weight 是強度（0–1，預設 1：完整的表情）。</summary>
        public bool SetExpression(FaceExpression expression, float weight = 1f)
        {
            if (!Supports(expression))
            {
                Debug.LogWarning($"[表情] {name} 的模型沒有「{expression}」表情，維持「{Current}」");
                return false;
            }
            Current = expression;
            CurrentWeight = Mathf.Clamp01(weight);
            return true;
        }

        /// <summary>「稍微困擾」：難過的表情用 <see cref="SlightlyTroubledWeight"/> 的強度；模型沒有難過的表情時用生氣的表情。</summary>
        public bool SetSlightlyTroubled()
        {
            FaceExpression expression = Supports(FaceExpression.Sad) ? FaceExpression.Sad : FaceExpression.Angry;
            return SetExpression(expression, SlightlyTroubledWeight);
        }

        /// <summary>依 <see cref="CycleOrder"/> 換到下一個模型支援的表情，回傳換到的表情。</summary>
        public FaceExpression CycleNext()
        {
            int start = System.Array.IndexOf(CycleOrder, Current);
            for (int step = 1; step <= CycleOrder.Length; step++)
            {
                FaceExpression next = CycleOrder[(start + step) % CycleOrder.Length];
                if (Supports(next))
                {
                    Current = next;
                    CurrentWeight = 1f;
                    break;
                }
            }
            return Current;
        }

        /// <summary>這個表情目前送給 VRM 的權重（0–1）。Neutral 一律回傳 0。</summary>
        public float WeightOf(FaceExpression expression)
        {
            int i = System.Array.IndexOf(Weighted, expression);
            return i >= 0 ? _weights[i] : 0f;
        }

        public static ExpressionKey KeyOf(FaceExpression expression)
        {
            switch (expression)
            {
                case FaceExpression.Happy: return ExpressionKey.Happy;
                case FaceExpression.Surprised: return ExpressionKey.Surprised;
                case FaceExpression.Sad: return ExpressionKey.Sad;
                case FaceExpression.Angry: return ExpressionKey.Angry;
                case FaceExpression.Relaxed: return ExpressionKey.Relaxed;
                default: return ExpressionKey.Neutral;
            }
        }

        void Update()
        {
            if (_expression == null) return;
            float step = Time.deltaTime / BlendSeconds;
            for (int i = 0; i < Weighted.Length; i++)
            {
                float target = Weighted[i] == Current ? CurrentWeight : 0f;
                _weights[i] = Mathf.MoveTowards(_weights[i], target, step);
                _expression.SetWeight(KeyOf(Weighted[i]), _weights[i]);
            }
        }

        static bool IsEmpty(VRM10Expression clip)
        {
            return (clip.MorphTargetBindings == null || clip.MorphTargetBindings.Length == 0)
                && (clip.MaterialColorBindings == null || clip.MaterialColorBindings.Length == 0)
                && (clip.MaterialUVBindings == null || clip.MaterialUVBindings.Length == 0);
        }

        static bool TryFromPreset(ExpressionPreset preset, out FaceExpression face)
        {
            switch (preset)
            {
                case ExpressionPreset.happy: face = FaceExpression.Happy; return true;
                case ExpressionPreset.surprised: face = FaceExpression.Surprised; return true;
                case ExpressionPreset.sad: face = FaceExpression.Sad; return true;
                case ExpressionPreset.angry: face = FaceExpression.Angry; return true;
                case ExpressionPreset.relaxed: face = FaceExpression.Relaxed; return true;
                default: face = FaceExpression.Neutral; return false;
            }
        }
    }
}
