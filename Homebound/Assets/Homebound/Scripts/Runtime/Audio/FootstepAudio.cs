using UnityEngine;
using Homebound.Runtime.Player;

namespace Homebound.Runtime.Audio
{
    /// <summary>
    /// 玩家自己的腳步（M5 第七批）：看玩家（桌面或 VR，<see cref="GameRoot.Rig"/>）站的位置走了多遠，每走 <see cref="StepLength"/> 公尺響一步（2D）。
    /// <list type="bullet">
    /// <item>停下來不響：水平速度低於 <see cref="MinWalkSpeed"/>（站著晃、VR 頭盔的小移動）不算走路；停一下之後再走，走半步就響第一步。</item>
    /// <item>瞬間移動不算：換地點、坐下站起、VR 的轉向重新放置（一幀之內移動得比 <see cref="TeleportSpeed"/> 還快）。</item>
    /// <item>坐著、換地點中不響。切換桌面／VR 時跟著換新的玩家。</item>
    /// </list>
    /// 這一批只有硬地板（step_hard，三個變化輪流隨機）；之後不同的地面可以照地點換。
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class FootstepAudio : MonoBehaviour
    {
        /// <summary>一步的距離（公尺）。</summary>
        public const float StepLength = 0.7f;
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

        /// <summary>開機以來響了幾步（測試、除錯用）。</summary>
        public int Steps { get; private set; }

        public void Init(GameRoot root, AudioService audio)
        {
            _root = root;
            _audio = audio;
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
                if (_still >= StillSeconds) _toNextStep = StepLength * 0.5f;
                return;
            }
            _still = 0f;
            _toNextStep -= moved;
            if (_toNextStep <= 0f)
            {
                _toNextStep += StepLength;
                if (_toNextStep <= 0f) _toNextStep = StepLength;
                Steps++;
                _audio.Play(Sounds.StepHard);
            }
        }
    }
}
