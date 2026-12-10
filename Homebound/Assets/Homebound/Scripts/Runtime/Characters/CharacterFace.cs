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

        // 「先做這個表情、過幾秒自己換成那個」（SetExpressionThen）：還在等的那一次
        bool _thenPending;
        FaceExpression _thenFrom;
        FaceExpression _thenTo;
        float _thenAt;
        /// <summary>有一個「等一下自己換表情」正在等（測試、除錯看）。</summary>
        public bool HasPendingChange => _thenPending;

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
            _thenPending = false; // 別人換了表情：之前排的「等一下換成…」就不算了
            Current = expression;
            CurrentWeight = Mathf.Clamp01(weight);
            return true;
        }

        /// <summary>
        /// 先換成 first，seconds 秒之後自己換成 then；這段時間裡表情被別的地方換掉（下一句台詞、事件結束回到平常、她不舒服的反應）就不換。
        /// 用在對話裡的「笑」：這個模型的 Happy 是完全閉著眼睛的笑，一直閉著眼說話很怪——先閉眼笑一下，再換成睜著眼的微笑（Relaxed）。
        /// 模型沒有 then 這個表情時，就只是換成 first。
        /// </summary>
        public bool SetExpressionThen(FaceExpression first, float seconds, FaceExpression then)
        {
            if (!SetExpression(first)) return false;
            if (!Supports(then) || then == first) return true;
            _thenPending = true;
            _thenFrom = first;
            _thenTo = then;
            _thenAt = Time.time + Mathf.Max(0f, seconds);
            return true;
        }

        /// <summary>對話裡的「笑」閉眼笑多久之後換成睜著眼的微笑（秒）。</summary>
        public const float DialogueLaughSeconds = 1.3f;

        /// <summary>
        /// 對話換表情用的入口（腳本裡的 face 指令）：「笑」先閉眼笑一下，再換成睜著眼的微笑停著；其他表情照舊。
        /// 拍照的姿勢、除錯的 F2 直接呼叫 <see cref="SetExpression"/>，不受影響。
        /// </summary>
        public bool SetDialogueExpression(FaceExpression expression)
        {
            return expression == FaceExpression.Happy
                ? SetExpressionThen(FaceExpression.Happy, DialogueLaughSeconds, FaceExpression.Relaxed)
                : SetExpression(expression);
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
                    _thenPending = false;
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
            if (_thenPending && Time.time >= _thenAt)
            {
                FaceExpression to = _thenTo;
                bool still = Current == _thenFrom && CurrentWeight >= 0.99f;
                _thenPending = false;
                if (still) SetExpression(to);
            }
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
