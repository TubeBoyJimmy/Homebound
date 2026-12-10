using UnityEngine;
using Homebound.Interaction;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Player;

namespace Homebound.Runtime.Audio
{
    /// <summary>
    /// 玩家自己的腳步（M5 第七批；2026-12-09 加了左右腳、快慢；2026-12-10 聲音第三輪重做：使用者「走路我覺得還是算不真實」）。
    /// 看玩家（桌面或 VR，<see cref="GameRoot.Rig"/>）的身體被移動了多遠，每走一步的距離響一步。
    /// <list type="bullet">
    /// <item><b>聲音從腳的位置來</b>（3D）：腳在頭（鏡頭）的正下方、地板的高度（聽者下方約 1.5 公尺），左腳偏左、右腳偏右 <see cref="FootSide"/> 公尺，
    /// 踏出去的那隻腳往前 <see cref="FootForward"/> 公尺。經過地點的殘響（<see cref="RoomAcoustics"/>）：同一步在月台、車廂、電影院聽起來不一樣。</item>
    /// <item><b>地面</b>：照地點（<see cref="GroundSurfaces"/>）用不同的一組聲音（十種地面，每一種左右腳跟各 4 個、前腳掌 4 個、收腳 4 個）。</item>
    /// <item><b>一步＝腳跟＋前腳掌</b>：兩個檔分開排（<see cref="AudioService.PlayAtScheduled"/>，準確到取樣），中間的間隔照走路的速度（<see cref="HeelToToe"/>：
    /// 站立期最前面的 8%，慢的時候長、快的時候短）。</item>
    /// <item><b>步幅、節奏、力度跟著速度</b>：步幅 ∝ 速度^0.42（Grieve 1968），<see cref="WalkSpeed"/> 時 <see cref="StepLength"/> 公尺
    /// （每秒約 2 步）；快的時候踩得重一點。</item>
    /// <item><b>起步、停下來</b>：停一下之後再走，走半步就響第一步，第一步輕一點；停下來時，最後一步之後另一隻腳跟上來輕輕一放（「收腳」），
    /// 停下來的時候已經走了大半步的話，先補那一步再收腳。</item>
    /// <item><b>轉身、小碎步不發出整步的聲音</b>：原地轉身身體沒有移動，不響；很慢地挪（<see cref="ShuffleSpeed"/> 以下）只有很輕的「收腳」那種聲音，每 <see cref="ShuffleStride"/> 公尺一下。</item>
    /// <item><b>坐下、站起來</b>：意圖路由器接受了「坐下」「站起來」（<see cref="InteractionRouter.IntentHandled"/>，現成的事件）時，在座位上響一聲衣服和椅子的輕響
    /// （軟的座位或硬的椅子，看地點）。</item>
    /// <item>瞬間移動（換地點、坐下站起、VR 的轉向重新放置）不算走路；坐著、換地點中不響。切換桌面／VR 時跟著換新的玩家。</item>
    /// </list>
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class FootstepAudio : MonoBehaviour
    {
        /// <summary>一步的距離（公尺；走路速度是 <see cref="WalkSpeed"/> 時）。Grieve 1968：成年人一般的速度 1.35 m/s 時約 0.75 公尺，1.6 m/s 約 0.8 公尺。</summary>
        public const float StepLength = 0.8f;
        /// <summary>桌面的走路速度（公尺／秒，FirstPersonController）：這個速度時一步剛好 <see cref="StepLength"/>。</summary>
        public const float WalkSpeed = 1.6f;
        /// <summary>步幅隨速度變的指數（步幅 ∝ 速度^0.42，Grieve 1968；所以步頻 ∝ 速度^0.58）。</summary>
        public const float StrideExponent = 0.42f;
        /// <summary>每一步的音量在這個範圍裡隨機（再乘上快慢）。</summary>
        public const float MinStepVolume = 0.84f;
        /// <summary>每一步的音高在 1 ± 這麼多之間隨機（聲音表本身還有一點）。</summary>
        public const float StepPitchJitter = 0.03f;
        /// <summary>比這個慢（公尺／秒）不算走路。</summary>
        public const float MinWalkSpeed = 0.25f;
        /// <summary>比這個慢（但比 <see cref="MinWalkSpeed"/> 快）是「挪」：小碎步，只有很輕的聲音。</summary>
        public const float ShuffleSpeed = 0.6f;
        /// <summary>小碎步每多遠一下（公尺）。</summary>
        public const float ShuffleStride = 0.35f;
        /// <summary>一幀之內移動得比這個快（公尺／秒）就是瞬間移動。</summary>
        public const float TeleportSpeed = 6f;
        /// <summary>腳在身體中線的左右多遠（公尺）。</summary>
        public const float FootSide = 0.09f;
        /// <summary>踏出去的那隻腳在頭的正下方往前多遠（公尺）。</summary>
        public const float FootForward = 0.15f;
        /// <summary>腳跟的聲音從現在起多久之後準確地開始（秒）：音量的淡入在這段時間裡做完，腳跟的敲擊不會被削掉。</summary>
        public const double ScheduleLead = 0.05;
        /// <summary>停多久（秒）之後下一次走路從半步開始。</summary>
        const float StillSeconds = 0.25f;
        /// <summary>停下來多久（秒）判定為「停了」，開始收腳。</summary>
        const float StopDetectSeconds = 0.08f;

        GameRoot _root;
        AudioService _audio;
        Transform _body;
        InteractionRouter _router;
        Vector3 _last;
        float _toNextStep = StepLength * 0.5f;
        float _still;
        float _speed = WalkSpeed;
        float _sinceStep = 10f;
        float _movedSinceStep;
        bool _walking;
        bool _stopHandled = true;
        float _lastStepStride = StepLength;
        uint _random = 0x2545F491u;
        SeatSpot _seat;
        Vector3 _seatPosition;

        /// <summary>開機以來響了幾步（腳跟；測試、除錯用）。</summary>
        public int Steps { get; private set; }
        /// <summary>開機以來排了幾個前腳掌。</summary>
        public int Toes { get; private set; }
        /// <summary>開機以來收了幾次腳（停下來、小碎步）。</summary>
        public int Settles { get; private set; }
        /// <summary>開機以來坐下、站起來響了幾次。</summary>
        public int SeatSounds { get; private set; }
        /// <summary>下一步是不是右腳（左右輪流）。</summary>
        public bool NextIsRight { get; private set; }
        /// <summary>最近一步的地面。</summary>
        public GroundSurface LastSurface { get; private set; } = GroundSurface.Hard;
        /// <summary>最近一步腳跟和前腳掌之間排了幾秒。</summary>
        public float LastHeelToToe { get; private set; }
        /// <summary>最近一步的聲音的位置（世界座標）。</summary>
        public Vector3 LastStepPosition { get; private set; }

        /// <summary>這個速度（公尺／秒）一步多長：<see cref="StepLength"/> ×（速度 / <see cref="WalkSpeed"/>）^0.42，夾在 0.65–1.25 倍。</summary>
        public static float StrideFor(float speed) =>
            StepLength * Mathf.Clamp(Mathf.Pow(Mathf.Max(0.01f, speed) / WalkSpeed, StrideExponent), 0.65f, 1.25f);

        /// <summary>這個速度踩得多重（0.75–1.08；走路速度時 1）。</summary>
        public static float WeightFor(float speed) => Mathf.Clamp(0.75f + 0.25f * (speed - 0.6f) / (WalkSpeed - 0.6f), 0.75f, 1.08f);

        /// <summary>
        /// 腳跟落地到前腳掌拍下的時間（秒）：約一個步態週期（兩步）的 8%（站立期最前面的承重期，Perry 的分期：0–10%），
        /// 也就是 0.16 ÷ 每秒幾步；夾在 50–130 毫秒。1.6 m/s 時約 80 毫秒（Nordahl 等 2010 的錄音約 75 毫秒）。
        /// </summary>
        public static float HeelToToe(float speed)
        {
            float cadence = Mathf.Max(0.1f, speed) / StrideFor(speed);
            return Mathf.Clamp(0.16f / cadence, 0.05f, 0.13f);
        }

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

        void WatchRouter(InteractionRouter router)
        {
            if (router == _router) return;
            if (_router != null) _router.IntentHandled -= OnIntent;
            _router = router;
            if (_router != null) _router.IntentHandled += OnIntent;
        }

        void OnDestroy()
        {
            if (_router != null) _router.IntentHandled -= OnIntent;
        }

        /// <summary>坐下、站起來：在座位上響一聲衣服和椅子的輕響。</summary>
        void OnIntent(IntentResult result)
        {
            if (!result.Accepted || _audio == null) return;
            if (result.Intent.Kind == IntentKind.Sit && result.Intent.Target is SeatSpot seat)
            {
                _seat = seat;
                _seatPosition = SeatPoint(seat);
                PlaySeat(Sounds.SeatSit, _seatPosition);
            }
            else if (result.Intent.Kind == IntentKind.Stand)
            {
                Vector3 at = _seat != null ? SeatPoint(_seat) : _seatPosition != Vector3.zero ? _seatPosition : FeetPoint(0f);
                PlaySeat(Sounds.SeatStand, at);
                _seat = null;
            }
        }

        /// <summary>座位的位置：座位正下方的地板往上 0.45 公尺（座面附近）。</summary>
        Vector3 SeatPoint(SeatSpot seat)
        {
            Vector3 p = seat.SitPosition;
            float floor = _body != null ? _body.position.y : seat.transform.position.y;
            return new Vector3(p.x, floor + 0.45f, p.z);
        }

        void PlaySeat(string id, Vector3 at)
        {
            LocationRoot location = LocationRoot.Current;
            bool soft = location == null || GroundSurfaces.SoftSeats(location.Id);
            _audio.PlayVariantAt(id, at, soft ? 0 : 1, 2, Mathf.Lerp(0.85f, 1f, Next()), 1f + (Next() * 2f - 1f) * 0.03f);
            SeatSounds++;
        }

        /// <summary>腳的位置：頭（鏡頭）的正下方、地板的高度；side：-1 左腳、+1 右腳、0 中間；forward：往前多少。</summary>
        Vector3 FeetPoint(float side, float forward = 0f)
        {
            Camera cam = _root != null && _root.Rig != null && !(_root.Rig is Object o && o == null) ? _root.Rig.Camera : null;
            Vector3 head = cam != null ? cam.transform.position : _body != null ? _body.position : Vector3.zero;
            float floor = _body != null ? _body.position.y : 0f;
            Vector3 facing = cam != null ? cam.transform.forward : _body != null ? _body.forward : Vector3.forward;
            facing.y = 0f;
            if (facing.sqrMagnitude < 1e-6f) facing = _body != null ? _body.forward : Vector3.forward;
            facing.Normalize();
            Vector3 right = new Vector3(facing.z, 0f, -facing.x);
            return new Vector3(head.x, floor, head.z) + right * (side * FootSide) + facing * forward;
        }

        GroundSurface SurfaceAt(Vector3 world)
        {
            LocationRoot location = LocationRoot.Current;
            if (location == null) return GroundSurface.Hard;
            // 第四輪：用地點本身查（山上的步道的觀景台、涼亭要看活動點的位置）
            return GroundSurfaces.At(location, world);
        }

        void LateUpdate()
        {
            if (_root == null || _audio == null) return;
            WatchRouter(_root.Router);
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
                _walking = false;
                _stopHandled = true;
                return;
            }
            Vector3 position = body.position;
            Vector3 delta = position - _last;
            delta.y = 0f;
            _last = position;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            _sinceStep += dt;
            float moved = delta.magnitude;
            float speed = moved / dt;
            if (speed > TeleportSpeed && moved > 0.3f)
            {
                _toNextStep = StepLength * 0.5f;
                _walking = false;
                _stopHandled = true;
                return;
            }
            if (speed < MinWalkSpeed)
            {
                _still += dt;
                if (_walking && !_stopHandled && _still >= StopDetectSeconds) Stop();
                if (_still >= StillSeconds)
                {
                    _toNextStep = StrideFor(_speed) * 0.5f;
                    _walking = false;
                }
                return;
            }
            _still = 0f;
            // 速度平滑一點（一幀一幀的位移會抖）
            _speed += (speed - _speed) * (1f - Mathf.Exp(-dt / 0.25f));
            _toNextStep -= moved;
            _movedSinceStep += moved;
            if (_toNextStep > 0f) return;

            if (_speed < ShuffleSpeed)
            {
                // 小碎步：很輕的「收腳」那種聲音，不是整步
                _toNextStep += ShuffleStride;
                if (_toNextStep <= 0f) _toNextStep = ShuffleStride;
                Settle(0.5f, 0.0);
                NextIsRight = !NextIsRight;
                return;
            }
            float stride = StrideFor(_speed);
            _toNextStep += stride;
            if (_toNextStep <= 0f) _toNextStep = stride;
            bool first = !_walking;
            Step(first ? 0.85f : 1f, stride);
            _walking = true;
            _stopHandled = false;
        }

        /// <summary>一步：腳跟（踏出去的那隻腳）＋照速度排的前腳掌。</summary>
        void Step(float weight, float stride)
        {
            Vector3 at = FeetPoint(NextIsRight ? 1f : -1f, FootForward);
            GroundSurface surface = SurfaceAt(at);
            string id = GroundSurfaces.StepSound(surface);
            float volume = weight * WeightFor(_speed) * Mathf.Lerp(MinStepVolume, 1f, Next());
            float pitch = 1f + (Next() * 2f - 1f) * StepPitchJitter;
            double start = AudioSettings.dspTime + ScheduleLead;
            float toe = HeelToToe(_speed);
            _audio.PlayAtScheduled(id, at, start, NextIsRight ? 1 : 0, 4, volume, pitch);
            _audio.PlayAtScheduled(id, at, start + toe, 2, 4, volume * Mathf.Lerp(0.82f, 1f, Next()), pitch);
            Steps++;
            Toes++;
            LastSurface = surface;
            LastHeelToToe = toe;
            LastStepPosition = at;
            _lastStepStride = stride;
            _sinceStep = 0f;
            _movedSinceStep = 0f;
            NextIsRight = !NextIsRight;
        }

        /// <summary>收腳：另一隻腳跟上來輕輕一放（delay 秒之後）。</summary>
        void Settle(float volume, double delay)
        {
            Vector3 at = FeetPoint(NextIsRight ? 1f : -1f, 0f);
            GroundSurface surface = SurfaceAt(at);
            _audio.PlayAtScheduled(GroundSurfaces.StepSound(surface), at, AudioSettings.dspTime + ScheduleLead + delay, 3, 4,
                volume * Mathf.Lerp(0.85f, 1f, Next()), 1f + (Next() * 2f - 1f) * StepPitchJitter);
            Settles++;
            LastSurface = surface;
        }

        /// <summary>停下來：走了大半步的話先補那一步（輕一點），然後另一隻腳跟上來收腳。</summary>
        void Stop()
        {
            _stopHandled = true;
            if (_sinceStep > 1.5f) return;
            if (_movedSinceStep > 0.4f * _lastStepStride)
            {
                Step(0.8f, _lastStepStride);
                Settle(0.75f, 0.33);
            }
            else Settle(0.75f, 0.12);
        }
    }
}
