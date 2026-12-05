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
        CharacterPresence _presence;
        float _postureWeight;
        CapsuleCollider _aimCapsule;
        Vector3 _standingCapsuleCenter;
        float _standingCapsuleHeight;
        Vector3? _seatedHips;
        Vector3 _seatedKnees;
        GameObject _lapBag;
        GameObject _skirtShade;
        static Material _shadeMaterial;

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

        /// <summary>坐著時放在大腿上的通勤包（第一次坐下時產生；站著時隱藏）。</summary>
        public GameObject LapBag => _lapBag;

        /// <summary>坐好時填在兩腿之間、裙子下襬裡面的深色布料（看起來像裙子內側的陰影）。</summary>
        public GameObject SkirtShade => _skirtShade;

        /// <summary>
        /// 公共場合的端莊模式（R16，預設開）：坐著時大腿上放通勤包，兩腿之間補一片深色布料，
        /// 從站著往下看、或從對面座位平視，都看不到窄裙下襬裡面。
        /// 這是給一般系統用的；你的 Private 地點（成人內容層）可以把它關掉。
        /// </summary>
        public bool PublicModesty { get; set; } = true;

        /// <summary>坐姿時髖關節相對於根節點的位置（量過之後才有值）。</summary>
        public Vector3? SeatedHipsOffset => _seatedHips;

        public bool Talking
        {
            get => _animator.GetBool(CharacterAnimatorIds.TalkingParameter);
            set => _animator.SetBool(CharacterAnimatorIds.TalkingParameter, value);
        }

        public void Init(Animator animator)
        {
            _animator = animator;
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
            Vector3 hipsOffset = rotation * new Vector3(hips.x, 0f, hips.z);
            Vector3 center = seat.HipsPoint;
            // 身材比較矮、坐下時髖關節低於座面的角色，整個人抬高一點（腳會稍微離地）
            float rootY = Mathf.Max(seat.SitPosition.y, seat.SurfaceHeight + HipsAboveSeat - hips.y);
            _seatedRoot = new Vector3(center.x - hipsOffset.x, rootY, center.z - hipsOffset.z);
            _standRoot = _seatedRoot + seat.FacingDirection * StandClearance;
            _standRoot.y = seat.SitPosition.y;
            _hasSeatRoots = true;
            transform.SetPositionAndRotation(animate ? _standRoot : _seatedRoot, rotation);

            Seat = seat;
            seat.OnSeated();
            _animator.SetBool(CharacterAnimatorIds.SeatedParameter, true);
            _animator.Play(animate ? CharacterAnimatorIds.StandIdle : CharacterAnimatorIds.SitIdle, 0, 0f);
            SetAimCapsule(seated: true, hips);
            // 坐著時，玩家可以從走道經過她面前，但不能走進臀部到膝蓋這一段（R13）
            if (_presence != null) _presence.SetSeatedShape(hips, _seatedKnees);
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
            }
            SetAimCapsule(seated: false, Vector3.zero);
            if (_presence != null) _presence.SetStandingShape();
        }

        void LeaveSeat()
        {
            Seat.OnLeft();
            Seat = null;
        }

        void Update()
        {
            // 站起來的動畫（Sit_Exit）播完之前，人還在座位上，所以併腿要維持到離開所有坐姿狀態為止
            bool sitting = IsSeated || InSittingState();
            _postureWeight = Mathf.MoveTowards(_postureWeight, sitting ? 1f : 0f, Time.deltaTime / PostureBlendSeconds);
            // 通勤包跟著坐姿出現：放在大腿上（坐下、站起的途中跟著骨盆移動，像拿在身前）
            bool showBag = PublicModesty && sitting;
            if (_lapBag != null && _lapBag.activeSelf != showBag) _lapBag.SetActive(showBag);
            // 深色布料只在完全坐好時出現：坐下、站起的途中腿的角度不同，會從大腿之間露出來
            bool showShade = PublicModesty && IsSeated && InSeatedIdle();
            if (_skirtShade != null && _skirtShade.activeSelf != showShade) _skirtShade.SetActive(showShade);
            if (sitting) FollowSittingMotion();
            // 站起來的動畫剛結束：停在座位前方的站立位置
            else if (_wasSitting && _hasSeatRoots) transform.position = _standRoot;
            _wasSitting = sitting;
        }

        /// <summary>
        /// 坐下、站起的途中，根節點在「站著的位置」和「坐著的位置」之間移動，
        /// 跟著動畫的進度（坐下的動畫播完時剛好坐到座位上，站起來的動畫播完時剛好站在座位前方）。
        /// </summary>
        void FollowSittingMotion()
        {
            if (!_hasSeatRoots || _animator == null || _animator.runtimeAnimatorController == null) return;
            AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(0);
            float seatedness;
            if (state.IsName(CharacterAnimatorIds.SitEnter)) seatedness = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(state.normalizedTime));
            else if (state.IsName(CharacterAnimatorIds.SitExit)) seatedness = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(state.normalizedTime));
            else if (state.IsName(CharacterAnimatorIds.SitIdle) || state.IsName(CharacterAnimatorIds.SitTalk)) seatedness = 1f;
            else seatedness = 0f; // 還沒開始坐下（站姿）
            transform.position = Vector3.Lerp(_standRoot, _seatedRoot, seatedness);
        }

        /// <summary>Animator 是否完全坐好（坐著或坐著聊天，而且不在切換中）。</summary>
        bool InSeatedIdle()
        {
            if (_animator == null || _animator.runtimeAnimatorController == null || _animator.IsInTransition(0)) return false;
            AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(0);
            return state.IsName(CharacterAnimatorIds.SitIdle) || state.IsName(CharacterAnimatorIds.SitTalk);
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
            KeepLegTogether(AvatarIKGoal.LeftFoot, AvatarIKHint.LeftKnee, HumanBodyBones.LeftLowerLeg, -1f);
            KeepLegTogether(AvatarIKGoal.RightFoot, AvatarIKHint.RightKnee, HumanBodyBones.RightLowerLeg, 1f);
        }

        /// <summary>
        /// 把一隻腳和膝蓋拉到離中線固定的距離（左邊 side = -1，右邊 +1；角色本身面向 +Z）。
        /// 只改左右方向，前後和高度維持動畫原本的樣子；每一幀都設定成固定值，不會越拉越近。
        /// </summary>
        void KeepLegTogether(AvatarIKGoal foot, AvatarIKHint knee, HumanBodyBones kneeBone, float side)
        {
            float w = _postureWeight;
            _animator.SetIKPositionWeight(foot, w);
            _animator.SetIKRotationWeight(foot, w);
            _animator.SetIKHintPositionWeight(knee, w);
            if (w <= 0f) return;

            Vector3 footLocal = transform.InverseTransformPoint(_animator.GetIKPosition(foot));
            footLocal.x = side * SeatedFootHalfGap;
            _animator.SetIKPosition(foot, transform.TransformPoint(footLocal));
            _animator.SetIKRotation(foot, _animator.GetIKRotation(foot));

            Transform kneeTransform = _animator.GetBoneTransform(kneeBone);
            if (kneeTransform == null) return;
            Vector3 kneeLocal = transform.InverseTransformPoint(kneeTransform.position);
            kneeLocal.x = side * SeatedKneeHalfGap;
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
        /// 在坐姿取樣的當下產生通勤包（和兩腿之間的深色布料）：通勤包放在大腿中段上方，都掛在 Animator 的骨盆骨頭底下，
        /// 之後就跟著骨盆一起動。這時根節點和骨盆都是同一個姿勢，算出來的相對位置才對。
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

            // 兩腿之間、從胯下到裙子下襬的深色布料（大小以坐姿的骨頭位置量出來）
            if (_shadeMaterial == null)
            {
                _shadeMaterial = new Material(Locations.CarMeshes.DefaultMaterial) { name = "SkirtShade" };
                _shadeMaterial.SetColor("_BaseColor", new Color(0.06f, 0.06f, 0.07f));
                _shadeMaterial.SetFloat("_Smoothness", 0.1f);
            }
            float from = seatedHips.z + 0.05f;
            float to = Mathf.Lerp(seatedHips.z, _seatedKnees.z, 0.8f);
            var shadeCenter = new Vector3(0f, Mathf.Lerp(seatedHips.y, _seatedKnees.y, 0.5f), (from + to) / 2f);
            _skirtShade = new GameObject("SkirtShade");
            _skirtShade.AddComponent<MeshFilter>().sharedMesh = Locations.CarMeshes.Cube;
            _skirtShade.AddComponent<MeshRenderer>().sharedMaterial = _shadeMaterial;
            _skirtShade.transform.SetParent(pelvis, true);
            _skirtShade.transform.SetPositionAndRotation(transform.TransformPoint(shadeCenter), transform.rotation);
            _skirtShade.transform.localScale = Vector3.one;
            Vector3 lossy = _skirtShade.transform.lossyScale;
            var size = new Vector3(0.10f, 0.11f, Mathf.Max(0.05f, to - from));
            _skirtShade.transform.localScale = new Vector3(size.x / lossy.x, size.y / lossy.y, size.z / lossy.z);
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
