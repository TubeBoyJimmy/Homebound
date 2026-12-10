using UnityEngine;
using UniVRM10;

namespace Homebound.Runtime.Characters
{
    /// <summary>
    /// 自動眨眼：每隔 2–6 秒（隨機）眨一次，閉眼約 0.06 秒、停 0.04 秒、張開約 0.1 秒。
    /// 透過 VRM 的 Blink 表情；表情設定了 overrideBlink 時，VRM 會自動壓掉眨眼。
    /// </summary>
    public sealed class CharacterBlink : MonoBehaviour
    {
        public const float MinIntervalSeconds = 2f;
        public const float MaxIntervalSeconds = 6f;
        const float CloseSeconds = 0.06f;
        const float ClosedSeconds = 0.04f;
        const float OpenSeconds = 0.1f;

        Vrm10RuntimeExpression _expression;
        System.Random _random;
        float _timer;
        float _nextBlinkIn;
        bool _blinking;
        bool _holding;

        /// <summary>到目前為止眨了幾次（測試用）。</summary>
        public int BlinkCount { get; private set; }

        /// <summary>目前的閉眼程度（0 張開，1 閉上）。</summary>
        public float Weight { get; private set; }

        /// <summary>
        /// 眼睛一直閉著（第八批 W4-A daily 的掛勾：她在車上睡著的時候）。true 的時候慢慢閉上、不眨眼；改回 false 之後張開，照原本的節奏眨眼。
        /// false（預設）＝和原本一樣。只改外觀。
        /// </summary>
        public bool HoldClosed { get; set; }

        /// <summary>閉上、張開眼睛（<see cref="HoldClosed"/>）花幾秒。</summary>
        public const float HoldBlendSeconds = 0.4f;

        public void Init(Vrm10Instance instance, int seed)
        {
            _expression = instance.Runtime.Expression;
            _random = new System.Random(seed);
            _nextBlinkIn = NextInterval();
        }

        /// <summary>眨眼開始後第 t 秒的閉眼程度。</summary>
        public static float Curve(float t)
        {
            if (t < CloseSeconds) return t / CloseSeconds;
            t -= CloseSeconds;
            if (t < ClosedSeconds) return 1f;
            t -= ClosedSeconds;
            return Mathf.Clamp01(1f - t / OpenSeconds);
        }

        void Update()
        {
            if (_expression == null) return;
            if (HoldClosed || _holding)
            {
                // 睡著：慢慢閉上、一直閉著；醒來時慢慢張開，完全張開之後才照原本的節奏眨眼
                _holding = true;
                Weight = Mathf.MoveTowards(Weight, HoldClosed ? 1f : 0f, Time.deltaTime / HoldBlendSeconds);
                _blinking = false;
                _timer = 0f;
                _expression.SetWeight(ExpressionKey.Blink, Weight);
                if (!HoldClosed && Weight <= 0f)
                {
                    _holding = false;
                    _nextBlinkIn = NextInterval();
                }
                return;
            }
            _timer += Time.deltaTime;
            if (!_blinking && _timer >= _nextBlinkIn)
            {
                _blinking = true;
                _timer = 0f;
                BlinkCount++;
            }
            if (_blinking)
            {
                Weight = Curve(_timer);
                if (_timer >= CloseSeconds + ClosedSeconds + OpenSeconds)
                {
                    _blinking = false;
                    _timer = 0f;
                    Weight = 0f;
                    _nextBlinkIn = NextInterval();
                }
            }
            _expression.SetWeight(ExpressionKey.Blink, Weight);
        }

        float NextInterval()
        {
            return MinIntervalSeconds + (float)_random.NextDouble() * (MaxIntervalSeconds - MinIntervalSeconds);
        }
    }
}
