using System;
using UnityEngine;
using Homebound.Runtime.Interactables;

namespace Homebound.Runtime.Characters
{
    /// <summary>
    /// 角色的身體：站著、坐下、站起來（人形 Animator，片段來自 Quaternius，見 Character.controller）。
    /// 動畫的根節點位移都烘進姿勢裡，角色的根節點只在 <see cref="SitOn"/> 時移動。
    /// 坐下時把根節點放在座位前方，讓坐姿的髖關節落在座位的臀部位置（SeatSpot.HipsPoint，靠背靠）；
    /// 坐姿的髖關節位置依模型的身材而不同，第一次坐下時用 Animator 量一次。
    /// 坐著時用腳的 IK 把膝蓋和腳併攏（見 <see cref="SeatedKneeHalfGap"/>）。
    /// 必須掛在有 Animator 的物件上，OnAnimatorIK 才會被呼叫。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CharacterBody : MonoBehaviour
    {
        /// <summary>坐著時，髖關節中心在座面上方多高（公尺）。成年人大約 8–10 公分。</summary>
        public const float HipsAboveSeat = 0.09f;

        /// <summary>
        /// 坐著時膝蓋中心離身體中線的距離（公尺）。Quaternius 的坐姿是中性人偶的開腿坐姿（兩膝相距約 24 公分）；
        /// 穿裙子的上班族在電車上會併攏雙腿，所以用 IK 收到約 11 公分（膝蓋本身約 10 公分寬）。
        /// 營運中的列車不能有性暗示的姿勢（R16）。
        /// </summary>
        public const float SeatedKneeHalfGap = 0.055f;
        /// <summary>坐著時腳（腳踝）離身體中線的距離（公尺）。</summary>
        public const float SeatedFootHalfGap = 0.06f;
        /// <summary>坐下、站起時，併腿的 IK 淡入淡出的時間（秒）。</summary>
        const float PostureBlendSeconds = 0.4f;
        /// <summary>膝蓋提示點放在膝蓋前方多遠，讓膝蓋穩定地往前彎。</summary>
        const float KneeHintForward = 0.1f;

        Animator _animator;
        KeepOutZone _presence;
        float _postureWeight;
        CapsuleCollider _aimCapsule;
        Vector3 _standingCapsuleCenter;
        float _standingCapsuleHeight;
        Vector3? _seatedHips;
        Vector3 _seatedKnees;
        GameObject _lapBag;
        GameObject _skirtShade;
        static Material _shadeMaterial;
        // 深色布料每一幀照兩條大腿的實際位置擺：用的是 Animator 的骨頭（和併腿 IK 同一套），
        // 以及坐姿取樣時記下的「布料相對於大腿」的位置和方向
        Transform _leftThigh;
        Transform _rightThigh;
        Transform _leftKnee;
        Transform _rightKnee;
        Vector3 _shadeOffsetInThighFrame;
        Quaternion _shadeRotationInThighFrame = Quaternion.identity;
        bool _hasShadeCalibration;

        /// <summary>通勤包放在大腿上時，包包底部比大腿中段的骨頭高多少（大腿的厚度，公尺）。</summary>
        const float ThighTopAboveBone = 0.075f;
        /// <summary>包包放在大腿的哪裡：0 是髖關節，1 是膝蓋。</summary>
        const float BagAlongThigh = 0.55f;

        /// <summary>
        /// 坐下前、站起後，她站的位置比坐姿的根節點往走道多這麼多（公尺），腳才不會插進座位前緣。
        /// 坐下的動畫播放時從這裡往後退到座位上；站起來時再往前移出來。
        /// </summary>
        public const float StandClearance = 0.30f;

        Vector3 _seatedRoot;
        Vector3 _standRoot;
        bool _hasSeatRoots;
        bool _wasSitting;

        public Animator Animator => _animator;
        public SeatSpot Seat { get; private set; }
        public bool IsSeated => Seat != null;

        /// <summary>坐著時放在大腿上的通勤包（第一次坐下時產生；大腿抬到 <see cref="ModestyThighAngle"/> 以上才出現）。</summary>
        public GameObject LapBag => _lapBag;

        /// <summary>
        /// 坐下、坐著、站起的途中，大腿抬到這個角度以上（和正下方的夾角；站直約 13 度、坐好約 89 度），
        /// 通勤包和深色布料才出現。2026-12-06 逐幀量過：
        /// 不遮的話，大腿抬到 62–70 度之間下襬正中央開始看得到紅色；
        /// 深色布料在 62 度以下會從窄裙正面穿出來（要靠包包擋住）；包包在這個角度已經放在大腿上，不會浮在胸前。
        /// 裙子比較長的服裝可以調高。
        /// </summary>
        public float ModestyThighAngle { get; set; } = DefaultModestyThighAngle;
        public const float DefaultModestyThighAngle = 60f;

        /// <summary>
        /// 填在兩腿之間、裙子下襬裡面的深色布料（看起來像裙子內側的陰影）。
        /// 和通勤包一起，大腿抬到 <see cref="ModestyThighAngle"/> 以上才出現；每一幀照兩條大腿的實際位置擺（見 <see cref="LateUpdate"/>）。
        /// </summary>
        public GameObject SkirtShade => _skirtShade;

        /// <summary>
        /// 公共場合的端莊模式（R16，預設開）：坐著時大腿上放通勤包，兩腿之間補一片深色布料，
        /// 從站著往下看、或從對面座位平視，都看不到窄裙下襬裡面。
        /// 這是給一般系統用的；你的 Private 地點（成人內容層）可以把它關掉。
        /// </summary>
        public bool PublicModesty { get; set; } = true;

        /// <summary>坐姿時髖關節相對於根節點的位置（量過之後才有值）。</summary>
        public Vector3? SeatedHipsOffset => _seatedHips;

        /// <summary>
        /// 坐下時讓臀部剛好在座面上方 <see cref="HipsAboveSeat"/>，就算根節點要比地板低；腳用 IK 留在地板上（2026-12-07，乘客母版用）。
        /// 人形動畫會照模型的大小換算坐姿的高度：腿比較長的模型坐下時臀部比座面高很多（紺青西裝高 18.5 公分），
        /// 根節點不能低於地板的話，看起來只坐在座位前緣、大腿往下斜。
        /// 預設關：女主角的坐法（根節點不低於地板）是 R16 逐幀檢查時的樣子，不改。坐下之前就要設定好。
        /// </summary>
        public bool SeatHipsOnSurface { get; set; }

        /// <summary>坐著時膝蓋、腳離身體中線的距離（公尺）。預設是併腿的 <see cref="SeatedKneeHalfGap"/>、<see cref="SeatedFootHalfGap"/>；乘客可以各自設定（例如穿西裝褲的男性膝蓋開一點）。</summary>
        public float KneeHalfGap { get; set; } = SeatedKneeHalfGap;
        public float FootHalfGap { get; set; } = SeatedFootHalfGap;

        public bool Talking
        {
            get => _animator.GetBool(CharacterAnimatorIds.TalkingParameter);
            set => _animator.SetBool(CharacterAnimatorIds.TalkingParameter, value);
        }

        public void Init(Animator animator)
        {
            _animator = animator;
            _leftThigh = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            _rightThigh = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            _leftKnee = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            _rightKnee = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            TryGetComponent(out _presence);
            if (TryGetComponent(out _aimCapsule))
            {
                _standingCapsuleCenter = _aimCapsule.center;
                _standingCapsuleHeight = _aimCapsule.height;
            }
        }

        /// <summary>
        /// 坐到座位上，面向座位的前方（走道）。
        /// animate = true：根節點移到座位前方，從站姿播坐下的動畫；false：直接變成坐姿（例如一出場就坐著）。
        /// </summary>
        public void SitOn(SeatSpot seat, bool animate)
        {
            if (seat == null) throw new ArgumentNullException(nameof(seat));
            if (IsSeated) LeaveSeat();

            Vector3 hips = MeasureSeatedHips();
            Quaternion rotation = Quaternion.LookRotation(seat.FacingDirection, Vector3.up);
            ComputeSeatRoots(seat, hips, out _seatedRoot, out _standRoot);
            _hasSeatRoots = true;
            transform.SetPositionAndRotation(animate ? _standRoot : _seatedRoot, rotation);

            Seat = seat;
            seat.OnSeated();
            _animator.SetBool(CharacterAnimatorIds.SeatedParameter, true);
            _animator.Play(animate ? CharacterAnimatorIds.StandIdle : CharacterAnimatorIds.SitIdle, 0, 0f);
            // 直接變成坐姿時，第一個畫面膝蓋就要併攏（不等 IK 慢慢淡入，R16）
            if (!animate) _postureWeight = 1f;
            SetAimCapsule(seated: true, hips);
            // 坐著時，玩家可以從走道經過她面前，但不能走進臀部到膝蓋這一段（R13）
            if (_presence != null) _presence.SetSeatedShape(hips, _seatedKnees);
        }

        /// <summary>
        /// 坐這個座位時，她「開始坐下」的位置（座位前方，見 <see cref="StandClearance"/>）。
        /// 事件要讓她坐下之前，可以先確認玩家沒有站在這裡（例如讓座時等你讓開）。
        /// </summary>
        public Vector3 SitStartPosition(SeatSpot seat)
        {
            if (seat == null) throw new ArgumentNullException(nameof(seat));
            ComputeSeatRoots(seat, MeasureSeatedHips(), out _, out Vector3 standRoot);
            return standRoot;
        }

        /// <summary>坐這個座位時，坐好的根節點位置和開始坐下（站在座位前方）的根節點位置。</summary>
        void ComputeSeatRoots(SeatSpot seat, Vector3 hips, out Vector3 seatedRoot, out Vector3 standRoot)
        {
            // hips 是本地座標；角色有縮放（例如身高不同的背景乘客）時換算成公尺
            Vector3 scale = transform.lossyScale;
            Quaternion rotation = Quaternion.LookRotation(seat.FacingDirection, Vector3.up);
            Vector3 hipsOffset = rotation * new Vector3(hips.x * scale.x, 0f, hips.z * scale.z);
            Vector3 center = seat.HipsPoint;
            // 身材比較矮、坐下時髖關節低於座面的角色，整個人抬高一點（腳會稍微離地）。
            // 腿比較長、髖關節高出座面太多的角色：預設根節點留在地板上（臀部比座面高）；
            // SeatHipsOnSurface 時根節點往下放，讓臀部貼到座面，腳由 KeepLegTogether 用 IK 留在地板上
            float hipsOnSurface = seat.SurfaceHeight + HipsAboveSeat - hips.y * scale.y;
            float rootY = SeatHipsOnSurface ? hipsOnSurface : Mathf.Max(seat.SitPosition.y, hipsOnSurface);
            seatedRoot = new Vector3(center.x - hipsOffset.x, rootY, center.z - hipsOffset.z);
            standRoot = seatedRoot + seat.FacingDirection * StandClearance;
            standRoot.y = seat.SitPosition.y;
        }

        /// <summary>站起來，停在原地（座位前方）。animate = false 時直接變成站姿。</summary>
        public void StandUp(bool animate)
        {
            if (!IsSeated) return;
            LeaveSeat();
            _animator.SetBool(CharacterAnimatorIds.SeatedParameter, false);
            if (!animate)
            {
                _animator.Play(CharacterAnimatorIds.StandIdle, 0, 0f);
                if (_hasSeatRoots) transform.position = _standRoot;
                _postureWeight = 0f;
            }
            SetAimCapsule(seated: false, Vector3.zero);
            if (_presence != null) _presence.SetStandingShape();
        }

        void LeaveSeat()
        {
            Seat.OnLeft();
            Seat = null;
        }

        /// <summary>
        /// 直接變回站姿，不管座位還在不在。換地點時用：她坐著的座位會跟著舊地點一起刪掉，這時 <see cref="IsSeated"/> 已經是 false，
        /// <see cref="StandUp"/> 什麼都不會做，但動畫、併腿、準心的形狀、走路時擋住你的形狀都還停在坐姿
        /// （M5 第四批：她和你一起下車、一起離開咖啡廳之後還在場，才會遇到；以前她離開座位所在的地點就不在場了）。
        /// 位置不動，由呼叫的人放到新的位置。
        /// </summary>
        public void ResetToStanding()
        {
            if (IsSeated)
            {
                StandUp(animate: false);
                _hasSeatRoots = false;
                _wasSitting = false;
                return;
            }
            Seat = null; // 座位已經被刪掉時，這裡還留著一個失效的參考
            _hasSeatRoots = false;
            _wasSitting = false;
            _postureWeight = 0f;
            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                _animator.SetBool(CharacterAnimatorIds.SeatedParameter, false);
                if (InSittingState()) _animator.Play(CharacterAnimatorIds.StandIdle, 0, 0f);
            }
            SetAimCapsule(seated: false, Vector3.zero);
            if (_presence != null) _presence.SetStandingShape();
        }

        void Update()
        {
            // 站起來的動畫（Sit_Exit）播完之前，人還在座位上，所以併腿要維持到離開所有坐姿狀態為止
            bool sitting = IsSeated || InSittingState();
            _postureWeight = Mathf.MoveTowards(_postureWeight, sitting ? 1f : 0f, Time.deltaTime / PostureBlendSeconds);
            if (sitting) FollowSittingMotion();
            // 站起來的動畫剛結束：停在座位前方的站立位置
            else if (_wasSitting && _hasSeatRoots) transform.position = _standRoot;
            _wasSitting = sitting;
        }

        /// <summary>
        /// 動畫（含併腿 IK）算完之後、畫面畫出來之前：決定通勤包和深色布料要不要出現，再把布料放到兩條大腿之間。
        /// 看的是「大腿實際抬多高」，不看動畫播到哪裡（2026-12-06 逐幀截圖）：只看動畫進度的話，坐下途中有一幀下襬正中央看得到紅色；
        /// 大腿還沒抬起來就開，包包會浮在胸前、布料會從裙子正面穿出來。
        /// 一定要在這裡判斷，不能在 Update：Update 時骨頭還是上一幀的姿勢，跨過門檻的那一幀、或一出場就坐著的第一幀會沒遮到。
        /// 布料的位置和方向是「坐姿取樣時布料相對於大腿」的樣子，所以坐好時和量好的位置一樣，坐下、站起的途中也跟著大腿走。
        /// UniVRM 在更晚的 LateUpdate（執行順序 11000）才把姿勢套到模型上，那時用的是同一個姿勢。
        /// </summary>
        void LateUpdate()
        {
            bool modestyPose = PublicModesty && (IsSeated || InSittingState()) && ThighLiftDegrees() >= ModestyThighAngle;
            if (_lapBag != null && _lapBag.activeSelf != modestyPose) _lapBag.SetActive(modestyPose);
            if (_skirtShade != null && _skirtShade.activeSelf != modestyPose) _skirtShade.SetActive(modestyPose);
            PlaceSkirtShade();
        }

        void PlaceSkirtShade()
        {
            if (_skirtShade == null || !_skirtShade.activeSelf || !_hasShadeCalibration) return;
            if (!TryGetThighFrame(out Vector3 origin, out Quaternion frame)) return;
            _skirtShade.transform.SetPositionAndRotation(origin + frame * _shadeOffsetInThighFrame, frame * _shadeRotationInThighFrame);
        }

        /// <summary>
        /// 大腿和正下方的夾角（度）：站直約 13 度、坐好約 89 度。量的是 Animator 的骨頭：
        /// 在 LateUpdate 裡是這一幀要畫出來的姿勢，在 Update 或 coroutine 裡是上一幀的姿勢。
        /// </summary>
        public float ThighLiftDegrees()
        {
            if (!TryGetThighFrame(out _, out Quaternion frame)) return 0f;
            return Vector3.Angle(frame * Vector3.forward, Vector3.down);
        }

        /// <summary>
        /// 兩條大腿的座標：原點在兩個髖關節的中點，前方沿著大腿指向兩膝的中點，右方是左髖到右髖，上方和這兩個方向垂直。
        /// 併腿的 IK 是左右對稱地把膝蓋往內收，兩膝的中點幾乎不動，所以這個座標幾乎不受 IK 影響。
        /// </summary>
        bool TryGetThighFrame(out Vector3 origin, out Quaternion frame)
        {
            origin = Vector3.zero;
            frame = Quaternion.identity;
            if (_leftThigh == null || _rightThigh == null || _leftKnee == null || _rightKnee == null) return false;
            origin = (_leftThigh.position + _rightThigh.position) * 0.5f;
            Vector3 along = (_leftKnee.position + _rightKnee.position) * 0.5f - origin;
            Vector3 up = Vector3.Cross(along, _rightThigh.position - _leftThigh.position);
            if (along.sqrMagnitude < 1e-6f || up.sqrMagnitude < 1e-8f) return false;
            frame = Quaternion.LookRotation(along, up);
            return true;
        }

        /// <summary>
        /// 坐下、站起的途中，根節點在「站著的位置」和「坐著的位置」之間移動，
        /// 跟著動畫的進度（坐下的動畫播完時剛好坐到座位上，站起來的動畫播完時剛好站在座位前方）。
        /// </summary>
        void FollowSittingMotion()
        {
            if (!_hasSeatRoots || _animator == null || _animator.runtimeAnimatorController == null) return;
            transform.position = Vector3.Lerp(_standRoot, _seatedRoot, Seatedness());
        }

        /// <summary>
        /// 身體實際「坐了幾分」：0 是站著，1 是坐好。坐下的動畫從 0 漸漸到 1，站起來的動畫從 1 漸漸到 0。
        /// 看的是 Animator 目前播的狀態（切換到下一個狀態的途中，仍以目前的狀態為準）。
        /// </summary>
        public float Seatedness()
        {
            if (_animator == null || _animator.runtimeAnimatorController == null) return 0f;
            AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(0);
            if (state.IsName(CharacterAnimatorIds.SitEnter)) return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(state.normalizedTime));
            if (state.IsName(CharacterAnimatorIds.SitExit)) return 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(state.normalizedTime));
            if (state.IsName(CharacterAnimatorIds.SitIdle) || state.IsName(CharacterAnimatorIds.SitTalk)) return 1f;
            return 0f;
        }

        /// <summary>正在坐下、站起，或在兩個動作之間切換（她的身體在移動，R13 不算這段時間的接觸）。</summary>
        public bool IsChangingPose
        {
            get
            {
                if (_animator == null || _animator.runtimeAnimatorController == null) return false;
                AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(0);
                return state.IsName(CharacterAnimatorIds.SitEnter) || state.IsName(CharacterAnimatorIds.SitExit) || _animator.IsInTransition(0);
            }
        }

        /// <summary>Animator 是否在坐下、坐著、聊天（坐著）或站起來的狀態，或正要切換進去。</summary>
        bool InSittingState()
        {
            if (_animator == null || _animator.runtimeAnimatorController == null) return false;
            if (IsSittingState(_animator.GetCurrentAnimatorStateInfo(0))) return true;
            return _animator.IsInTransition(0) && IsSittingState(_animator.GetNextAnimatorStateInfo(0));
        }

        static bool IsSittingState(AnimatorStateInfo state)
        {
            return state.IsName(CharacterAnimatorIds.SitEnter)
                || state.IsName(CharacterAnimatorIds.SitIdle)
                || state.IsName(CharacterAnimatorIds.SitTalk)
                || state.IsName(CharacterAnimatorIds.SitExit);
        }

        void OnAnimatorIK(int layerIndex)
        {
            if (_animator == null) return;
            // 根節點比地板低了多少（只有 SeatHipsOnSurface 的角色坐著時才會大於 0）：腳要抬回這麼多，才會留在地板上
            float sink = SeatHipsOnSurface && _hasSeatRoots && (IsSeated || InSittingState())
                ? Mathf.Max(0f, _standRoot.y - transform.position.y)
                : 0f;
            KeepLegTogether(AvatarIKGoal.LeftFoot, AvatarIKHint.LeftKnee, HumanBodyBones.LeftLowerLeg, -1f, sink);
            KeepLegTogether(AvatarIKGoal.RightFoot, AvatarIKHint.RightKnee, HumanBodyBones.RightLowerLeg, 1f, sink);
        }

        /// <summary>
        /// 把一隻腳和膝蓋拉到離中線固定的距離（左邊 side = -1，右邊 +1；角色本身面向 +Z）。
        /// 只改左右方向，前後和高度維持動畫原本的樣子；每一幀都設定成固定值，不會越拉越近。
        /// sink &gt; 0（根節點比地板低）時，另外把腳抬回地板的高度：這時 IK 一定要全開（不然腳會沉進地板），
        /// 併腿的程度改用手動混合，結果和原本「IK 權重 = 併腿程度」一樣。
        /// </summary>
        void KeepLegTogether(AvatarIKGoal foot, AvatarIKHint knee, HumanBodyBones kneeBone, float side, float sink)
        {
            float gather = _postureWeight;
            bool plant = sink > 1e-4f;
            float w = plant ? 1f : gather;
            _animator.SetIKPositionWeight(foot, w);
            _animator.SetIKRotationWeight(foot, w);
            _animator.SetIKHintPositionWeight(knee, w);
            if (w <= 0f) return;

            Vector3 footLocal = transform.InverseTransformPoint(_animator.GetIKPosition(foot));
            footLocal.x = plant ? Mathf.Lerp(footLocal.x, side * FootHalfGap, gather) : side * FootHalfGap;
            Vector3 footWorld = transform.TransformPoint(footLocal);
            footWorld.y += sink;
            _animator.SetIKPosition(foot, footWorld);
            _animator.SetIKRotation(foot, _animator.GetIKRotation(foot));

            Transform kneeTransform = _animator.GetBoneTransform(kneeBone);
            if (kneeTransform == null) return;
            Vector3 kneeLocal = transform.InverseTransformPoint(kneeTransform.position);
            kneeLocal.x = plant ? Mathf.Lerp(kneeLocal.x, side * KneeHalfGap, gather) : side * KneeHalfGap;
            kneeLocal.z += KneeHintForward;
            _animator.SetIKHintPosition(knee, transform.TransformPoint(kneeLocal));
        }

        /// <summary>
        /// 讓 Animator 立刻取樣一次坐姿，量髖關節和膝蓋相對根節點的位置，再回到原本的狀態。
        /// UniVRM 的控制骨架會把髖關節位置原樣搬到模型上，所以量 Animator 的骨頭就等於量模型。
        /// 膝蓋位置存到 <see cref="_seatedKnees"/>，坐著時的走路範圍要用。
        /// </summary>
        Vector3 MeasureSeatedHips()
        {
            if (_seatedHips.HasValue) return _seatedHips.Value;
            AnimatorStateInfo before = _animator.GetCurrentAnimatorStateInfo(0);
            _animator.Play(CharacterAnimatorIds.SitIdle, 0, 0f);
            _animator.Update(0f);
            Transform hipsBone = _animator.GetBoneTransform(HumanBodyBones.Hips);
            Vector3 hips = hipsBone != null ? transform.InverseTransformPoint(hipsBone.position) : new Vector3(0f, 0.55f, -0.2f);
            Transform leftKnee = _animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            Transform rightKnee = _animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            _seatedKnees = leftKnee != null && rightKnee != null
                ? transform.InverseTransformPoint((leftKnee.position + rightKnee.position) * 0.5f)
                : hips + new Vector3(0f, 0f, 0.36f);
            if (hipsBone != null) CreateLapBag(hipsBone, hips);
            _animator.Play(before.fullPathHash, 0, before.normalizedTime);
            _animator.Update(0f);
            _seatedHips = hips;
            return hips;
        }

        /// <summary>
        /// 在坐姿取樣的當下產生通勤包（和兩腿之間的深色布料）：通勤包放在大腿中段上方，掛在 Animator 的骨盆骨頭底下，
        /// 之後就跟著骨盆一起動；深色布料記下相對於兩條大腿的位置，之後每一幀照大腿擺。
        /// 這時根節點、骨盆、大腿都是同一個坐姿，算出來的相對位置才對。
        /// </summary>
        void CreateLapBag(Transform pelvis, Vector3 seatedHips)
        {
            if (_lapBag != null) return;
            Vector3 lap = Vector3.Lerp(seatedHips, _seatedKnees, BagAlongThigh);
            lap.x = 0f;
            lap.y += ThighTopAboveBone + CommuterBag.Height / 2f;
            _lapBag = CommuterBag.Create("CommuterBag");
            _lapBag.transform.SetParent(pelvis, true);
            _lapBag.transform.SetPositionAndRotation(transform.TransformPoint(lap), transform.rotation);
            _lapBag.SetActive(false);

            // 兩腿之間、從胯下到裙子下襬的深色布料（大小以坐姿的骨頭位置量出來）。
            // 只延伸到大腿中段（裙襬附近）：再往膝蓋那邊就只剩腿，不需要遮，近看也不會像一塊黑方塊
            if (_shadeMaterial == null)
            {
                _shadeMaterial = new Material(Locations.CarMeshes.DefaultMaterial) { name = "SkirtShade" };
                _shadeMaterial.SetColor("_BaseColor", new Color(0.06f, 0.06f, 0.07f));
                _shadeMaterial.SetFloat("_Smoothness", 0.1f);
            }
            float from = seatedHips.z + 0.05f;
            float to = Mathf.Lerp(seatedHips.z, _seatedKnees.z, 0.55f);
            var shadeCenter = new Vector3(0f, Mathf.Lerp(seatedHips.y, _seatedKnees.y, 0.5f), (from + to) / 2f);
            _skirtShade = new GameObject("SkirtShade");
            _skirtShade.AddComponent<MeshFilter>().sharedMesh = Locations.CarMeshes.Cube;
            _skirtShade.AddComponent<MeshRenderer>().sharedMaterial = _shadeMaterial;
            // 掛在角色的根節點下，每一幀由 LateUpdate 照大腿的位置擺（不掛在骨盆上：骨盆的方向跟不上大腿抬起、放下）
            _skirtShade.transform.SetParent(transform, false);
            _skirtShade.transform.SetPositionAndRotation(transform.TransformPoint(shadeCenter), transform.rotation);
            _skirtShade.transform.localScale = Vector3.one;
            Vector3 lossy = _skirtShade.transform.lossyScale;
            var size = new Vector3(0.10f, 0.11f, Mathf.Max(0.05f, to - from));
            _skirtShade.transform.localScale = new Vector3(size.x / lossy.x, size.y / lossy.y, size.z / lossy.z);

            // 記下坐好時布料相對於兩條大腿的位置和方向
            if (TryGetThighFrame(out Vector3 origin, out Quaternion frame))
            {
                Quaternion toThighFrame = Quaternion.Inverse(frame);
                _shadeOffsetInThighFrame = toThighFrame * (_skirtShade.transform.position - origin);
                _shadeRotationInThighFrame = toThighFrame * _skirtShade.transform.rotation;
                _hasShadeCalibration = true;
            }
            _skirtShade.SetActive(false);
        }

        /// <summary>準心用的膠囊跟著姿勢調整：坐著時變矮，並往座位那一側移。</summary>
        void SetAimCapsule(bool seated, Vector3 seatedHips)
        {
            if (_aimCapsule == null) return;
            if (seated)
            {
                float height = Mathf.Max(seatedHips.y * 2f, 0.8f);
                _aimCapsule.height = height;
                _aimCapsule.center = new Vector3(0f, height * 0.5f, seatedHips.z * 0.5f);
            }
            else
            {
                _aimCapsule.height = _standingCapsuleHeight;
                _aimCapsule.center = _standingCapsuleCenter;
            }
        }
    }
}
