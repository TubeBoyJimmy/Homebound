using UnityEngine;
using Homebound.Runtime.Player;

namespace Homebound.Runtime.Audio
{
    /// <summary>
    /// 玩家自己的腳步（M5 第七批；2026-12-09 加了左右腳、快慢）：看玩家（桌面或 VR，<see cref="GameRoot.Rig"/>）站的位置走了多遠，每走一步的距離響一步（2D）。
    /// <list type="bullet">
    /// <item>一步的距離跟著速度：<see cref="WalkSpeed"/>（桌面走路的速度）時剛好 <see cref="StepLength"/> 公尺，走得快步伐大一點、慢的小一點
    /// （<see cref="StrideFor"/>）；所以快的時候間隔短、慢的時候長。走得快的時候也踩得重一點。</item>
    /// <item>左右腳輪流（step_hard 的 8 個變化：0、2、4、6 左腳，1、3、5、7 右腳），同一隻腳裡隨機、不連續兩次同一個；每一步的音量、音高再加一點隨機。</item>
    /// <item>停下來不響：水平速度低於 <see cref="MinWalkSpeed"/>（站著晃、VR 頭盔的小移動）不算走路；停一下之後再走，走半步就響第一步。</item>
    /// <item>瞬間移動不算：換地點、坐下站起、VR 的轉向重新放置（一幀之內移動得比 <see cref="TeleportSpeed"/> 還快）。</item>
    /// <item>坐著、換地點中不響。切換桌面／VR 時跟著換新的玩家。</item>
    /// </list>
    /// 這一批只有硬地板；之後不同的地面可以照地點換。
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class FootstepAudio : MonoBehaviour
    {
        /// <summary>一步的距離（公尺；走路速度是 <see cref="WalkSpeed"/> 時）。</summary>
        public const float StepLength = 0.7f;
        /// <summary>桌面的走路速度（公尺／秒，FirstPersonController）：這個速度時一步剛好 <see cref="StepLength"/>。</summary>
        public const float WalkSpeed = 1.6f;
        /// <summary>每一步的音量在這個範圍裡隨機（再乘上快慢）。</summary>
        public const float MinStepVolume = 0.84f;
        /// <summary>每一步的音高在 1 ± 這麼多之間隨機（聲音表本身還有一點）。</summary>
        public const float StepPitchJitter = 0.03f;
        /// <summary>比這個慢（公尺／秒）不算走路。</summary>
        public const float MinWalkSpeed = 0.25f;
        /// <summary>一幀之內移動得比這個快（公尺／秒）就是瞬間移動。</summary>
        public const float TeleportSpeed = 6f;
        /// <summary>停多久（秒）之後下一次走路從半步開始。</summary>
        const float StillSeconds = 0.25f;

        GameRoot _root;
        AudioService _audio;
        Transform _body;
        Vector3 _last;
        float _toNextStep = StepLength * 0.5f;
        float _still;
        float _speed = WalkSpeed;
        uint _random = 0x2545F491u;

        /// <summary>開機以來響了幾步（測試、除錯用）。</summary>
        public int Steps { get; private set; }
        /// <summary>下一步是不是右腳（左右輪流）。</summary>
        public bool NextIsRight { get; private set; }

        /// <summary>這個速度（公尺／秒）一步多長：(速度 / 1.6)^0.35 倍的 0.7 公尺，夾在 0.8–1.3 倍之間（慢走 1 m/s 約 0.59 公尺、小跑 3 m/s 約 0.87 公尺）。</summary>
        public static float StrideFor(float speed) => StepLength * Mathf.Clamp(Mathf.Pow(Mathf.Max(0.01f, speed) / WalkSpeed, 0.35f), 0.8f, 1.3f);

        /// <summary>這個速度踩得多重（0.8–1.05；走路速度時 1）。</summary>
        public static float WeightFor(float speed) => Mathf.Clamp(0.8f + 0.2f * (speed - 0.6f) / (WalkSpeed - 0.6f), 0.8f, 1.05f);

        public void Init(GameRoot root, AudioService audio)
        {
            _root = root;
            _audio = audio;
        }

        /// <summary>[0, 1) 的亂數（xorshift，不配置記憶體）。</summary>
        float Next()
        {
            _random ^= _random << 13;
            _random ^= _random >> 17;
            _random ^= _random << 5;
            return (_random & 0xFFFFFF) / 16777216f;
        }

        void LateUpdate()
        {
            if (_root == null || _audio == null) return;
            IPlayerRig rig = _root.Rig;
            Transform body = rig != null && !(rig is Object o && o == null) ? rig.Body : null;
            bool blocked = body == null || (_root.Router != null && _root.Router.IsSeated)
                || (_root.Locations != null && _root.Locations.IsTransitioning);
            if (body != _body || blocked)
            {
                // 換了玩家、坐著、換地點中：重新開始量
                _body = body;
                if (body != null) _last = body.position;
                _toNextStep = StepLength * 0.5f;
                return;
            }
            Vector3 position = body.position;
            Vector3 delta = position - _last;
            delta.y = 0f;
            _last = position;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            float moved = delta.magnitude;
            float speed = moved / dt;
            if (speed > TeleportSpeed && moved > 0.3f)
            {
                _toNextStep = StepLength * 0.5f;
                return;
            }
            if (speed < MinWalkSpeed)
            {
                _still += dt;
                if (_still >= StillSeconds) _toNextStep = StrideFor(_speed) * 0.5f;
                return;
            }
            _still = 0f;
            // 速度平滑一點（一幀一幀的位移會抖）
            _speed += (speed - _speed) * (1f - Mathf.Exp(-dt / 0.25f));
            _toNextStep -= moved;
            if (_toNextStep <= 0f)
            {
                float stride = StrideFor(_speed);
                _toNextStep += stride;
                if (_toNextStep <= 0f) _toNextStep = stride;
                Steps++;
                float volume = WeightFor(_speed) * Mathf.Lerp(MinStepVolume, 1f, Next());
                float pitch = 1f + (Next() * 2f - 1f) * StepPitchJitter;
                _audio.PlayVariant(Sounds.StepHard, NextIsRight ? 1 : 0, 2, volume, pitch);
                NextIsRight = !NextIsRight;
            }
        }
    }
}
