using System.Collections.Generic;
using UnityEngine;
using Homebound.Runtime.Characters;

namespace Homebound.Runtime.Photo
{
    /// <summary>
    /// 拍照的姿勢（第八批 W3-C）：疊在角色原本的動畫上（站姿、坐姿、呼吸、視線、表情、彈簧骨都照常），只接管這個姿勢需要的那幾樣——
    /// 一隻或兩隻手放在哪裡、手指的樣子、頭歪一點、上半身扭一點。拿掉這個元件（或權重回到 0）就完全是原本的樣子。
    /// <para>
    /// <b>對任何人形骨架都能用</b>：不讀任何骨頭的軸向（每個模型的骨頭方向都不一樣）。
    /// <list type="bullet">
    /// <item>手的位置：Animator 的人形 IK（<c>OnAnimatorIK</c>，和 CharacterBody 的腳、CharacterGaze 的頭同一個 IK 階段）只管手腕的位置和手肘的方向，
    /// 目標照她自己的身體量（頭的中心、胸口、髖、肩膀、大腿上的通勤包），身材不同也會放在對的地方。</item>
    /// <item>手的方向（手指朝哪裡、手掌朝哪裡）：動畫和 IK 算完之後，從骨頭的位置算出手現在的方向（手腕 → 中指根部、小指根部 → 食指根部），
    /// 轉到要的方向：繞著前臂的扭轉一半給前臂、一半給手腕，彎曲給手腕（各有上限，不會折成不自然的角度）。只用骨頭的位置，不用骨頭的軸。
    /// （2026-12-10 實測：IK 的手的方向用 GetIKRotation 校正，在 UniVRM 的控制骨架上固定差 79 度，所以不用 IK 轉手。）</item>
    /// <item>手指、頭、上半身：人形骨架的肌肉值（<see cref="HumanPoseHandler"/>，Unity 的人形動畫本來就用這一套，每個模型都一樣），
    /// 在動畫和 IK 之後、UniVRM 把姿勢套到模型上之前（執行順序 10500，UniVRM 是 11000）改。</item>
    /// </list>
    /// 不碰腳和裙子：坐姿的併腿、通勤包、裙襬封口（R16）都照常由 CharacterBody、SkirtHemCap 處理。
    /// </para>
    /// 只在拍照模式裡、由 <see cref="PhotoSubject"/> 掛上；離開拍照模式就拿掉（Characters 的程式不用改）。
    /// </summary>
    [DefaultExecutionOrder(10500)]
    [DisallowMultipleComponent]
    public sealed class PhotoPoser : MonoBehaviour
    {
        const int L = 0, R = 1;
        static readonly AvatarIKGoal[] Goals = { AvatarIKGoal.LeftHand, AvatarIKGoal.RightHand };
        static readonly AvatarIKHint[] Hints = { AvatarIKHint.LeftElbow, AvatarIKHint.RightElbow };

        /// <summary>參考的身材：髖關節到頭骨約 0.55 公尺（身高約 1.6 公尺的成年女性）。目標的距離照這個比例放大縮小。</summary>
        const float ReferenceTorso = 0.55f;
        /// <summary>頭的中心在頭骨（頸、頭的接點）上方多遠（參考身材，公尺）。</summary>
        const float HeadCenterAboveBone = 0.09f;
        /// <summary>頭的半徑（參考身材，公尺；含一點頭髮）。</summary>
        const float HeadRadius = 0.105f;
        /// <summary>手腕最多彎幾度、手（前臂加手腕）最多扭幾度：超過的部分不做（手的方向差一點，比折斷的手腕好）。</summary>
        // 2026-12-10 在主專案用她本人量：坐著、手搭在腿上的通勤包上緣時，包包的上緣到胸口那麼高、手肘在手腕下面，
        // 前臂幾乎是直的往上，手掌要平貼就得往下折 82 度左右（手腕往手掌那一側彎，人做得到 80–90 度）。原本的上限 75 度讓她的右手
        // 差 7 度轉不到；其他姿勢都用不到 75 度，所以放寬只影響這一個。（試過讓手指往下垂：要折得更多，更糟。）
        const float MaxWristBend = 88f;
        const float MaxTwist = 150f;
        /// <summary>扭轉分給前臂的比例（其餘給手腕）：沒有扭轉骨的模型，全部擠在一個關節上皮膚會像糖果紙一樣扭。</summary>
        const float ForearmTwistShare = 0.5f;
        /// <summary>揮手：一秒擺幾次、擺多大（公尺）、手掌側傾幾度。</summary>
        const float WaveHz = 1.4f;
        const float WaveSway = 0.035f;
        const float WaveRoll = 14f;

        Animator _animator;
        CharacterBody _body;
        HumanPoseHandler _handler;
        HumanPose _humanPose;
        bool _musclesOk;

        PhotoPoseDef _from;
        PhotoPoseDef _to;
        float _t = 1f;
        PhotoExpressionDef _exprFrom;
        PhotoExpressionDef _exprTo;
        float _exprT = 1f;
        float _weight;
        float _weightTarget = 1f;
        float _time;

        // 她的身體（根節點的座標；每一幀 LateUpdate 量，下一幀的 IK 用）
        bool _measured;
        float _scale = 1f;
        Vector3 _headCenterL;
        Vector3 _hipsL;
        Vector3 _chestL;
        readonly Vector3[] _shoulderL = new Vector3[2];
        readonly Vector3[] _thighTopL = new Vector3[2];
        bool _hasLapBag;
        Vector3 _lapTopL;

        // 合照的自拍：拿手機的那隻手的手腕放哪裡、鏡頭朝哪裡（世界座標）
        bool _hasPhone;
        Vector3 _phoneWrist;
        Vector3 _phoneForward = Vector3.forward;

        // 量測（測試、工具用）：上一幀要的手的方向、位置，和實際做到的差多少
        readonly Quaternion[] _wantedFrame = new Quaternion[2];
        readonly Vector3[] _wantedPosition = new Vector3[2];
        readonly float[] _appliedWeight = new float[2];
        readonly float[] _angleError = new float[2];
        readonly float[] _positionError = new float[2];

        /// <summary>掛到角色身上（有 Animator、而且是人形骨架的那個物件）；已經有就回傳原本的。不是人形骨架時回傳 null。</summary>
        public static PhotoPoser Attach(CharacterActor actor)
        {
            if (actor == null) return null;
            Animator animator = actor.Body != null ? actor.Body.Animator : actor.GetComponentInChildren<Animator>();
            if (animator == null || !animator.isHuman || animator.avatar == null || !animator.avatar.isValid) return null;
            PhotoPoser poser = animator.GetComponent<PhotoPoser>();
            if (poser == null) poser = animator.gameObject.AddComponent<PhotoPoser>();
            poser.Init(animator, actor.Body);
            return poser;
        }

        void Init(Animator animator, CharacterBody body)
        {
            if (_animator == animator) return;
            _animator = animator;
            _body = body;
            _weight = 0f;
            _weightTarget = 1f;
            try
            {
                _handler = new HumanPoseHandler(animator.avatar, animator.transform);
                _humanPose = new HumanPose();
                _handler.GetHumanPose(ref _humanPose);
                _musclesOk = _humanPose.muscles != null && _humanPose.muscles.Length == HumanTrait.MuscleCount;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[拍照] {name} 的人形骨架讀不到肌肉值，手指和頭的姿勢略過：{e.Message}");
                _musclesOk = false;
            }
        }

        /// <summary>現在的姿勢（換的途中是要換成的那一個）。</summary>
        public PhotoPoseDef Pose => _to;
        public PhotoExpressionDef Expression => _exprTo;
        /// <summary>整個姿勢疊上去的程度（0 = 完全是原本的動畫，1 = 照姿勢）。</summary>
        public float Weight => _weight;
        /// <summary>淡出完了（可以拿掉了）。</summary>
        public bool IsBlendedOut => _weightTarget <= 0f && _weight <= 0f;
        /// <summary>換姿勢（instant：不淡入，例如一進拍照模式就是這個姿勢）。</summary>
        public void SetPose(PhotoPoseDef pose, bool instant = false)
        {
            if (pose == null) return;
            if (_to == null || instant)
            {
                _from = pose;
                _to = pose;
                _t = 1f;
                return;
            }
            if (pose == _to) return;
            // 換的途中又換：從現在混到一半的地方接著換（用目前比較接近的那一個當起點）
            _from = _t >= 0.5f ? _to : _from;
            _to = pose;
            _t = 0f;
        }

        public void SetExpression(PhotoExpressionDef expression, bool instant = false)
        {
            if (expression == null) return;
            if (_exprTo == null || instant)
            {
                _exprFrom = expression;
                _exprTo = expression;
                _exprT = 1f;
                return;
            }
            if (expression == _exprTo) return;
            _exprFrom = _exprT >= 0.5f ? _exprTo : _exprFrom;
            _exprTo = expression;
            _exprT = 0f;
        }

        /// <summary>
        /// 合照的自拍：拿手機的那隻手的手腕要到哪裡（<see cref="DuoPhotoSession"/> 算：往鏡頭伸、但整隻手停在畫面外），鏡頭朝哪裡。
        /// 「拿著手機」（<see cref="HandPlacement.HoldPhone"/>）的手指順著手臂、手掌朝著要拍的人（手機的背面貼著手掌）。
        /// </summary>
        public void SetPhone(Vector3 wrist, Vector3 lensForward)
        {
            _hasPhone = true;
            _phoneWrist = wrist;
            _phoneForward = lensForward.sqrMagnitude > 1e-8f ? lensForward.normalized : Vector3.forward;
        }

        /// <summary>整個姿勢淡出（離開拍照模式）；instant 時馬上回到原本的動畫。</summary>
        public void BlendOut(bool instant = false)
        {
            _weightTarget = 0f;
            if (instant) _weight = 0f;
        }

        /// <summary>一進來就是完整的姿勢（例如淡出淡入的畫面黑掉時換好）。</summary>
        public void SnapIn()
        {
            _weightTarget = 1f;
            _weight = 1f;
        }

        // ---- IK：手的位置和方向 ----

        void OnAnimatorIK(int layerIndex)
        {
            if (_animator == null || layerIndex != 0) return;
            for (int side = L; side <= R; side++)
            {
                AvatarIKGoal goal = Goals[side];
                if (!_measured || !TryHandTarget(side, out Vector3 position, out Quaternion frame, out Vector3 hint, out float weight))
                {
                    SetHandWeight(side, 0f);
                    continue;
                }
                weight *= _weight;
                if (weight <= 1e-4f)
                {
                    SetHandWeight(side, 0f);
                    continue;
                }
                _animator.SetIKPosition(goal, position);
                _animator.SetIKHintPosition(Hints[side], hint);
                SetHandWeight(side, weight);
                _wantedFrame[side] = frame;
                _wantedPosition[side] = position;
                _appliedWeight[side] = weight;
            }
        }

        void SetHandWeight(int side, float weight)
        {
            if (weight <= 0f) _appliedWeight[side] = 0f;
            _animator.SetIKPositionWeight(Goals[side], weight);
            _animator.SetIKRotationWeight(Goals[side], 0f);
            _animator.SetIKHintPositionWeight(Hints[side], weight);
        }

        /// <summary>這隻手現在要去哪裡（換姿勢的途中混合兩個姿勢的目標）。沒有任何一個姿勢接管這隻手時回傳 false。</summary>
        bool TryHandTarget(int side, out Vector3 position, out Quaternion frame, out Vector3 hint, out float weight)
        {
            float s = Smooth(_t);
            HandPlacement fromPlace = Placement(_from, side);
            HandPlacement toPlace = Placement(_to, side);
            Vector3 p0 = default, p1 = default, h0 = default, h1 = default;
            Quaternion r0 = Quaternion.identity, r1 = Quaternion.identity;
            bool hasFrom = fromPlace != HandPlacement.Animated && TargetFor(fromPlace, side, out p0, out r0, out h0);
            bool hasTo = toPlace != HandPlacement.Animated && TargetFor(toPlace, side, out p1, out r1, out h1);
            if (hasFrom && hasTo)
            {
                position = Vector3.Lerp(p0, p1, s);
                frame = Quaternion.Slerp(r0, r1, s);
                hint = Vector3.Lerp(h0, h1, s);
                weight = 1f;
                return true;
            }
            if (hasTo)
            {
                position = p1;
                frame = r1;
                hint = h1;
                weight = s;
                return true;
            }
            if (hasFrom)
            {
                position = p0;
                frame = r0;
                hint = h0;
                weight = 1f - s;
                return true;
            }
            position = default;
            frame = Quaternion.identity;
            hint = default;
            weight = 0f;
            return false;
        }

        static HandPlacement Placement(PhotoPoseDef pose, int side) => pose == null ? HandPlacement.Animated : side == L ? pose.Left : pose.Right;

        /// <summary>
        /// 一種擺法的目標（世界座標）：手腕的位置、手的方向（手指朝哪裡、手掌朝哪裡）、手肘的提示點。
        /// 方向用她自己的右邊、前面、上面；距離照她的身材（<see cref="_scale"/>）。左手的左右是鏡像。
        /// </summary>
        bool TargetFor(HandPlacement placement, int side, out Vector3 position, out Quaternion frame, out Vector3 hint)
        {
            Transform root = transform;
            Vector3 right = root.right;
            Vector3 forward = root.forward;
            right.y = 0f;
            forward.y = 0f;
            right = right.sqrMagnitude > 1e-6f ? right.normalized : Vector3.right;
            forward = forward.sqrMagnitude > 1e-6f ? forward.normalized : Vector3.forward;
            Vector3 up = Vector3.up;
            float k = side == R ? 1f : -1f; // 往她自己這隻手那一邊
            Vector3 outward = right * k;
            float s = _scale;
            Vector3 head = root.TransformPoint(_headCenterL);
            Vector3 hips = root.TransformPoint(_hipsL);
            Vector3 shoulder = root.TransformPoint(_shoulderL[side]);
            Vector3 fingers;
            Vector3 palm;
            switch (placement)
            {
                case HandPlacement.FrontClasp:
                {
                    // 小腹前、裙子前面一點點，雙手輕輕交疊（右手在上）；手指斜斜往下、朝中間
                    Vector3 center = hips + forward * (0.165f * s) - up * (0.075f * s);
                    position = center + outward * (0.065f * s) + up * (0.02f * s) + (side == R ? forward * (0.024f * s) : Vector3.zero);
                    fingers = (-outward * 0.8f - up * 0.6f).normalized;
                    palm = -forward;
                    hint = shoulder - up * (0.24f * s) + outward * (0.11f * s) - forward * (0.03f * s);
                    break;
                }
                case HandPlacement.Cheek:
                {
                    // 臉頰旁邊（不擋住臉）、比下巴低一點的手腕，手指朝上、稍微往外張，手掌朝前（鏡頭）
                    position = head + outward * (0.175f * s) + forward * (0.085f * s) - up * (0.125f * s);
                    fingers = (up * 0.93f + outward * 0.3f + forward * 0.06f).normalized;
                    palm = forward;
                    hint = shoulder - up * (0.22f * s) + outward * (0.16f * s) + forward * (0.08f * s);
                    break;
                }
                case HandPlacement.WaveHigh:
                {
                    float phase = Mathf.Sin(_time * WaveHz * 2f * Mathf.PI);
                    position = head + outward * (0.3f * s + WaveSway * phase) + forward * (0.1f * s) - up * (0.03f * s);
                    fingers = Quaternion.AngleAxis(-k * WaveRoll * phase, forward) * (up * 0.96f + outward * 0.15f).normalized;
                    palm = forward;
                    hint = shoulder + outward * (0.30f * s) - up * (0.12f * s) + forward * (0.04f * s);
                    break;
                }
                case HandPlacement.HairSide:
                {
                    // 手指輕輕碰到耳朵上面的頭髮（往後撥）：手掌朝著頭，手指朝上、往後；手腕在耳朵前下方
                    Vector3 contact = head + outward * (HeadRadius * s + 0.03f) + up * (0.01f * s) - forward * (0.015f * s);
                    fingers = (up * 0.7f - forward * 0.55f + outward * 0.08f).normalized;
                    palm = -outward;
                    position = contact - fingers * (0.075f * s) + outward * 0.012f;
                    hint = shoulder + outward * (0.22f * s) + forward * (0.17f * s) - up * (0.02f * s);
                    break;
                }
                case HandPlacement.ChestFront:
                {
                    // 自己的胸前、靠中線（對方就站在這隻手的那一邊，舉到臉旁會擋住對方的臉）：手指朝上、稍微往外張，手掌朝前（鏡頭）
                    Vector3 chest = root.TransformPoint(_chestL);
                    position = chest + forward * (0.19f * s) + outward * (0.035f * s) + up * (0.03f * s);
                    fingers = (up * 0.94f + outward * 0.22f + forward * 0.1f).normalized;
                    palm = forward;
                    hint = shoulder - up * (0.27f * s) + outward * (0.10f * s) + forward * (0.03f * s);
                    break;
                }
                case HandPlacement.HoldPhone:
                {
                    if (!_hasPhone)
                    {
                        position = default;
                        frame = Quaternion.identity;
                        hint = default;
                        return false;
                    }
                    // 手臂往手機伸（手停在畫面外）：手指順著手臂，手掌朝著要拍的人
                    position = _phoneWrist;
                    Vector3 armDir = _phoneWrist - shoulder;
                    fingers = armDir.sqrMagnitude > 1e-6f ? armDir.normalized : forward;
                    palm = Vector3.ProjectOnPlane(_phoneForward, fingers);
                    if (palm.sqrMagnitude < 1e-6f) palm = -up;
                    hint = shoulder + outward * (0.30f * s) - up * (0.25f * s) - forward * (0.04f * s);
                    break;
                }
                case HandPlacement.LapRest:
                {
                    if (_hasLapBag)
                    {
                        // 坐著、大腿上有通勤包（公共場合的端莊模式）：手放在包包的上緣，手指往前搭過去
                        Vector3 top = root.TransformPoint(_lapTopL);
                        position = top + outward * (0.06f * s) - forward * (0.05f * s) + up * (0.018f + (side == R ? 0.008f : 0f));
                        fingers = (forward * 0.85f - outward * 0.5f).normalized;
                    }
                    else
                    {
                        Vector3 thigh = root.TransformPoint(_thighTopL[side]);
                        position = thigh - forward * (0.03f * s) - outward * (0.01f * s) + up * 0.02f;
                        fingers = (forward * 0.85f - outward * 0.45f).normalized;
                    }
                    palm = -up;
                    hint = shoulder - up * (0.24f * s) + outward * (0.12f * s) - forward * (0.05f * s);
                    break;
                }
                default:
                    position = default;
                    frame = Quaternion.identity;
                    hint = default;
                    return false;
            }
            frame = HandFrame(fingers, palm);
            return true;
        }

        /// <summary>手的方向：手指朝 fingers、手掌朝 palm（兩個方向不一定要剛好垂直）。</summary>
        static Quaternion HandFrame(Vector3 fingers, Vector3 palm)
        {
            if (fingers.sqrMagnitude < 1e-8f) fingers = Vector3.forward;
            if (palm.sqrMagnitude < 1e-8f || Vector3.Cross(fingers, palm).sqrMagnitude < 1e-8f) palm = Vector3.up;
            return Quaternion.LookRotation(fingers, palm);
        }

        // ---- 每一幀：量身體、校正手的方向、手指和頭的肌肉 ----

        void LateUpdate()
        {
            if (_animator == null) return;
            float dt = Time.deltaTime;
            _time += dt;
            float step = PhotoSpec.PoseBlendSeconds > 0f ? dt / PhotoSpec.PoseBlendSeconds : 1f;
            _t = Mathf.MoveTowards(_t, 1f, step);
            _exprT = Mathf.MoveTowards(_exprT, 1f, step);
            _weight = Mathf.MoveTowards(_weight, _weightTarget, step);

            Measure();
            ApplyMuscles();
            OrientHands();
            MeasureErrors();
        }

        /// <summary>
        /// 手的方向：從骨頭的位置算出手現在的方向，轉到這一幀要的方向（<see cref="_wantedFrame"/>）。
        /// 要轉的量拆成「繞前臂的扭轉」和「手腕的彎曲」：扭轉一半給前臂（前臂繞自己的軸轉，手腕的位置不變）、一半給手腕，彎曲給手腕；各有上限。
        /// IK 的權重不到 1 的時候（換姿勢的途中）只轉那麼多。
        /// </summary>
        void OrientHands()
        {
            for (int side = L; side <= R; side++)
            {
                float w = _appliedWeight[side];
                if (w <= 1e-4f || !TryMeasureHandFrame(side, out Quaternion current)) continue;
                Transform lower = Bone(side == L ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                Transform hand = Bone(side == L ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                if (lower == null || hand == null) continue;
                Quaternion delta = _wantedFrame[side] * Quaternion.Inverse(current);
                if (w < 1f) delta = Quaternion.Slerp(Quaternion.identity, delta, w);
                Vector3 axis = hand.position - lower.position;
                if (axis.sqrMagnitude < 1e-8f) continue;
                SwingTwist(delta, axis.normalized, out Quaternion swing, out Quaternion twist);
                twist = LimitAngle(twist, MaxTwist);
                Quaternion forearm = Quaternion.Slerp(Quaternion.identity, twist, ForearmTwistShare);
                Quaternion wristTwist = twist * Quaternion.Inverse(forearm);
                swing = LimitAngle(swing, MaxWristBend);
                lower.rotation = forearm * lower.rotation;
                hand.rotation = swing * wristTwist * hand.rotation;
            }
        }

        /// <summary>把一個旋轉拆成「繞 axis 的扭轉」和「其餘的彎曲」（q = swing × twist）。</summary>
        static void SwingTwist(Quaternion q, Vector3 axis, out Quaternion swing, out Quaternion twist)
        {
            var r = new Vector3(q.x, q.y, q.z);
            Vector3 p = Vector3.Project(r, axis);
            twist = new Quaternion(p.x, p.y, p.z, q.w);
            float magnitude = Mathf.Sqrt(twist.x * twist.x + twist.y * twist.y + twist.z * twist.z + twist.w * twist.w);
            if (magnitude < 1e-6f) twist = Quaternion.identity;
            else twist = new Quaternion(twist.x / magnitude, twist.y / magnitude, twist.z / magnitude, twist.w / magnitude);
            swing = q * Quaternion.Inverse(twist);
        }

        /// <summary>旋轉的角度最多 maxDegrees（方向不變）。</summary>
        static Quaternion LimitAngle(Quaternion q, float maxDegrees)
        {
            q.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f) angle -= 360f;
            if (Mathf.Abs(angle) <= maxDegrees || float.IsNaN(axis.x)) return q;
            return Quaternion.AngleAxis(Mathf.Sign(angle) * maxDegrees, axis);
        }

        /// <summary>上一個 IK 階段要的手的方向、位置，和實際做到的差多少（只在完全接管的那隻手量）。</summary>
        void MeasureErrors()
        {
            for (int side = L; side <= R; side++)
            {
                if (_appliedWeight[side] < 0.99f || !TryMeasureHandFrame(side, out Quaternion actual))
                {
                    _angleError[side] = -1f;
                    _positionError[side] = -1f;
                    continue;
                }
                _angleError[side] = Quaternion.Angle(actual, _wantedFrame[side]);
                Transform hand = Bone(side == L ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                _positionError[side] = hand != null ? Vector3.Distance(hand.position, _wantedPosition[side]) : -1f;
            }
        }

        /// <summary>這隻手做到的方向差幾度、位置差幾公尺（沒有完全接管時是 -1）。測試、工具用。</summary>
        public float HandAngleError(bool rightHand) => _angleError[rightHand ? R : L];
        public float HandPositionError(bool rightHand) => _positionError[rightHand ? R : L];

        /// <summary>除錯：兩隻手現在的手指、手掌方向（她自己的右、上、前）和誤差。</summary>
        public string DebugHands()
        {
            var sb = new System.Text.StringBuilder();
            for (int side = L; side <= R; side++)
            {
                sb.Append(side == L ? "L" : " R");
                if (TryMeasureHandFrame(side, out Quaternion actual))
                {
                    Vector3 f = transform.InverseTransformDirection(actual * Vector3.forward);
                    Vector3 p = transform.InverseTransformDirection(actual * Vector3.up);
                    Vector3 wf = transform.InverseTransformDirection(_wantedFrame[side] * Vector3.forward);
                    Vector3 wp = transform.InverseTransformDirection(_wantedFrame[side] * Vector3.up);
                    sb.Append($" fingers={f:F2} palm={p:F2} wantF={wf:F2} wantP={wp:F2} w={_appliedWeight[side]:F2} err={_angleError[side]:F0}° pos={_positionError[side]:F3}m");
                }
                else sb.Append(" (量不到)");
            }
            return sb.ToString();
        }

        void Measure()
        {
            Transform root = transform;
            Transform head = Bone(HumanBodyBones.Head);
            Transform hips = Bone(HumanBodyBones.Hips);
            if (head == null || hips == null)
            {
                _measured = false;
                return;
            }
            Transform neck = Bone(HumanBodyBones.Neck) ?? Bone(HumanBodyBones.UpperChest) ?? Bone(HumanBodyBones.Chest);
            _scale = Mathf.Clamp(Vector3.Distance(head.position, hips.position) / ReferenceTorso, 0.8f, 1.3f);
            Vector3 headUp = neck != null ? (head.position - neck.position) : Vector3.up;
            headUp = headUp.sqrMagnitude > 1e-6f ? headUp.normalized : Vector3.up;
            _headCenterL = root.InverseTransformPoint(head.position + headUp * (HeadCenterAboveBone * _scale));
            _hipsL = root.InverseTransformPoint(hips.position);
            Transform chest = Bone(HumanBodyBones.UpperChest) ?? Bone(HumanBodyBones.Chest) ?? Bone(HumanBodyBones.Spine);
            _chestL = root.InverseTransformPoint(chest != null ? chest.position : hips.position + Vector3.up * 0.3f * _scale);
            for (int side = L; side <= R; side++)
            {
                Transform arm = Bone(side == L ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                _shoulderL[side] = root.InverseTransformPoint(arm != null ? arm.position : hips.position + Vector3.up * 0.4f * _scale);
                Transform thigh = Bone(side == L ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
                Transform knee = Bone(side == L ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
                Vector3 top = thigh != null && knee != null ? Vector3.Lerp(thigh.position, knee.position, 0.55f) : hips.position;
                _thighTopL[side] = root.InverseTransformPoint(top + Vector3.up * (0.075f * _scale));
            }
            GameObject bag = _body != null ? _body.LapBag : null;
            _hasLapBag = bag != null && bag.activeInHierarchy;
            if (_hasLapBag) _lapTopL = root.InverseTransformPoint(bag.transform.position + bag.transform.up * (CommuterBag.Height / 2f));
            _measured = true;
        }

        /// <summary>
        /// 從骨頭的位置算手的方向：手指朝「手腕 → 中指根部」，手掌的法線由「小指根部 → 食指根部」和手指的方向算（左右手鏡像）。
        /// 沒有手指的骨頭（少數模型）時量不到：那隻手只控制位置、不控制方向。
        /// </summary>
        bool TryMeasureHandFrame(int side, out Quaternion frame)
        {
            frame = Quaternion.identity;
            bool left = side == L;
            Transform hand = Bone(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            Transform middle = Bone(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
            Transform index = Bone(left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
            Transform little = Bone(left ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal)
                ?? Bone(left ? HumanBodyBones.LeftRingProximal : HumanBodyBones.RightRingProximal);
            if (hand == null || middle == null || index == null || little == null) return false;
            Vector3 fingers = middle.position - hand.position;
            Vector3 across = index.position - little.position;
            if (fingers.sqrMagnitude < 1e-8f || across.sqrMagnitude < 1e-8f) return false;
            Vector3 palm = left ? Vector3.Cross(across, fingers) : Vector3.Cross(fingers, across);
            if (palm.sqrMagnitude < 1e-10f) return false;
            frame = HandFrame(fingers.normalized, palm.normalized);
            return true;
        }

        Transform Bone(HumanBodyBones bone) => _animator != null ? _animator.GetBoneTransform(bone) : null;

        static float Smooth(float t) => t * t * (3f - 2f * t);

        // ---- 肌肉：手指、頭、上半身 ----

        void ApplyMuscles()
        {
            if (!_musclesOk || _weight <= 0f || _from == null || _to == null) return;
            float s = Smooth(_t);
            float e = Smooth(_exprT);
            float tilt = Mathf.Lerp(_from.HeadTiltDegrees, _to.HeadTiltDegrees, s) + Mathf.Lerp(ExprTilt(_exprFrom), ExprTilt(_exprTo), e);
            float nod = Mathf.Lerp(_from.HeadNodDegrees, _to.HeadNodDegrees, s) + Mathf.Lerp(ExprNod(_exprFrom), ExprNod(_exprTo), e);
            float twist = Mathf.Lerp(_from.ChestTwistDegrees, _to.ChestTwistDegrees, s);
            float lean = Mathf.Lerp(_from.BodyLeanDegrees, _to.BodyLeanDegrees, s);
            bool fingersChange = _from.LeftFingers != FingerShape.Animated || _to.LeftFingers != FingerShape.Animated
                || _from.RightFingers != FingerShape.Animated || _to.RightFingers != FingerShape.Animated;
            if (!fingersChange && Mathf.Abs(tilt) < 0.01f && Mathf.Abs(nod) < 0.01f && Mathf.Abs(twist) < 0.01f && Mathf.Abs(lean) < 0.01f) return;

            _handler.GetHumanPose(ref _humanPose);
            float[] m = _humanPose.muscles;
            for (int side = L; side <= R; side++)
            {
                FingerShape a = side == L ? _from.LeftFingers : _from.RightFingers;
                FingerShape b = side == L ? _to.LeftFingers : _to.RightFingers;
                if (a == FingerShape.Animated && b == FingerShape.Animated) continue;
                ApplyFingers(m, side, a, b, s);
            }
            // 頭：歪（往她右肩是正的）、點頭（往下是正的）；頸和頭各分一半，看起來比較自然
            AddDegrees(m, PhotoMuscles.HeadTilt, tilt * 0.6f * _weight);
            AddDegrees(m, PhotoMuscles.NeckTilt, tilt * 0.4f * _weight);
            AddDegrees(m, PhotoMuscles.HeadNod, -nod * 0.6f * _weight);
            AddDegrees(m, PhotoMuscles.NeckNod, -nod * 0.4f * _weight);
            // 上半身往鏡頭扭（側身回頭）
            AddDegrees(m, PhotoMuscles.ChestTwist, twist * 0.5f * _weight);
            AddDegrees(m, PhotoMuscles.UpperChestTwist, twist * 0.5f * _weight);
            // 上半身往旁邊靠（合照的依偎）：腰、胸、上胸各分一點，方向和歪頭一樣（往她右邊是正的）
            AddDegrees(m, PhotoMuscles.SpineLean, lean * 0.4f * _weight);
            AddDegrees(m, PhotoMuscles.ChestLean, lean * 0.35f * _weight);
            AddDegrees(m, PhotoMuscles.UpperChestLean, lean * 0.25f * _weight);
            // 身體（髖關節）的位置和方向不動：GetHumanPose 給的身體位置是世界座標、SetHumanPose 卻當成根節點底下的座標，
            // 直接寫回去整個人會被移到別的地方（2026-12-10 用乘客模型實測：髖關節跑到 7 公尺外）。只改肌肉，髖關節照動畫原本的樣子還原
            Transform hips = Bone(HumanBodyBones.Hips);
            Vector3 hipsPosition = hips != null ? hips.localPosition : Vector3.zero;
            Quaternion hipsRotation = hips != null ? hips.localRotation : Quaternion.identity;
            _handler.SetHumanPose(ref _humanPose);
            if (hips != null) hips.SetLocalPositionAndRotation(hipsPosition, hipsRotation);
        }

        static float ExprTilt(PhotoExpressionDef e) => e != null ? e.HeadTiltDegrees : 0f;
        static float ExprNod(PhotoExpressionDef e) => e != null ? e.HeadNodDegrees : 0f;

        void ApplyFingers(float[] m, int side, FingerShape from, FingerShape to, float s)
        {
            int[] indices = PhotoMuscles.Fingers(side == L);
            float[] a = PhotoMuscles.Shape(from);
            float[] b = PhotoMuscles.Shape(to);
            for (int i = 0; i < indices.Length; i++)
            {
                int index = indices[i];
                if (index < 0) continue;
                float animated = m[index];
                float va = a != null ? a[i] : animated;
                float vb = b != null ? b[i] : animated;
                float target = Mathf.Lerp(va, vb, s);
                m[index] = Mathf.Lerp(animated, target, _weight);
            }
        }

        /// <summary>在一個肌肉值上加幾度（照這條肌肉的預設範圍換算成 -1–1 的值）。</summary>
        static void AddDegrees(float[] m, int index, float degrees)
        {
            if (index < 0 || Mathf.Abs(degrees) < 1e-4f) return;
            float range = degrees > 0f ? HumanTrait.GetMuscleDefaultMax(index) : -HumanTrait.GetMuscleDefaultMin(index);
            if (range <= 1e-3f) return;
            m[index] = Mathf.Clamp(m[index] + degrees / range, -1.5f, 1.5f);
        }

        void OnDisable()
        {
            // IK 的目標每一幀都要在 OnAnimatorIK 裡重新設，拿掉這個元件之後下一幀就沒有了（不能在 OnAnimatorIK 外面設權重：Unity 會警告）
            _appliedWeight[L] = 0f;
            _appliedWeight[R] = 0f;
        }

        void OnDestroy()
        {
            _handler?.Dispose();
            _handler = null;
        }

        // ---- 測試、工具用 ----

        /// <summary>這隻手現在的 IK 目標（世界座標；沒有接管時回傳 false）。</summary>
        public bool TryGetHandTarget(bool rightHand, out Vector3 position)
        {
            position = default;
            if (!_measured) return false;
            return TryHandTarget(rightHand ? R : L, out position, out _, out _, out _);
        }
    }

    /// <summary>
    /// 人形骨架的肌肉（Unity 的 <see cref="HumanTrait.MuscleName"/>，每個人形模型都一樣）：拍照姿勢用到的那幾條，照名稱找一次。
    /// 手指的樣子是每根手指四個值：第一節彎曲（Stretched：-1 握起來、+1 伸直）、張開（Spread）、第二節、第三節。
    /// </summary>
    public static class PhotoMuscles
    {
        public static readonly int HeadNod = Find("Head Nod Down-Up");
        public static readonly int HeadTilt = Find("Head Tilt Left-Right");
        public static readonly int NeckNod = Find("Neck Nod Down-Up");
        public static readonly int NeckTilt = Find("Neck Tilt Left-Right");
        public static readonly int ChestTwist = Find("Chest Twist Left-Right");
        public static readonly int UpperChestTwist = Find("UpperChest Twist Left-Right");
        public static readonly int SpineLean = Find("Spine Left-Right");
        public static readonly int ChestLean = Find("Chest Left-Right");
        public static readonly int UpperChestLean = Find("UpperChest Left-Right");

        static readonly string[] FingerNames = { "Thumb", "Index", "Middle", "Ring", "Little" };
        static readonly string[] FingerParts = { "1 Stretched", "Spread", "2 Stretched", "3 Stretched" };
        static int[] s_left;
        static int[] s_right;

        /// <summary>一隻手 20 條手指的肌肉（拇指、食指、中指、無名指、小指 × 第一節、張開、第二節、第三節）；找不到的是 -1。</summary>
        public static int[] Fingers(bool left)
        {
            if (left) return s_left ?? (s_left = BuildFingers("Left"));
            return s_right ?? (s_right = BuildFingers("Right"));
        }

        static int[] BuildFingers(string side)
        {
            var list = new int[FingerNames.Length * FingerParts.Length];
            for (int f = 0; f < FingerNames.Length; f++)
                for (int p = 0; p < FingerParts.Length; p++)
                    list[f * FingerParts.Length + p] = Find($"{side} {FingerNames[f]} {FingerParts[p]}");
            return list;
        }

        static Dictionary<string, int> s_names;

        public static int Find(string name)
        {
            if (s_names == null)
            {
                s_names = new Dictionary<string, int>();
                string[] names = HumanTrait.MuscleName;
                for (int i = 0; i < names.Length; i++) s_names[Normalize(names[i])] = i;
            }
            return s_names.TryGetValue(Normalize(name), out int index) ? index : -1;
        }

        static string Normalize(string name) => name.Replace(" ", string.Empty).Replace(".", string.Empty).Replace("-", string.Empty).ToLowerInvariant();

        // 每根手指四個值：第一節、張開、第二節、第三節（順序：拇指、食指、中指、無名指、小指）
        static readonly float[] Relaxed =
        {
            0.10f, 0.10f, 0.25f, 0.30f,
            0.35f, 0.15f, 0.35f, 0.40f,
            0.30f, 0.05f, 0.30f, 0.35f,
            0.20f, -0.10f, 0.20f, 0.30f,
            0.10f, -0.25f, 0.15f, 0.25f,
        };

        static readonly float[] Open =
        {
            0.60f, 0.50f, 0.80f, 0.80f,
            0.90f, 0.40f, 0.95f, 0.95f,
            0.90f, 0.10f, 0.95f, 0.95f,
            0.85f, -0.25f, 0.90f, 0.90f,
            0.80f, -0.50f, 0.85f, 0.85f,
        };

        static readonly float[] Peace =
        {
            -0.40f, -0.40f, -0.60f, -0.70f,
            0.90f, 0.85f, 0.95f, 0.95f,
            0.90f, -0.60f, 0.95f, 0.95f,
            -0.85f, -0.10f, -0.90f, -0.80f,
            -0.85f, -0.20f, -0.90f, -0.80f,
        };

        static readonly float[] Soft =
        {
            0.20f, 0.05f, 0.30f, 0.35f,
            0.50f, 0.05f, 0.45f, 0.45f,
            0.45f, 0.00f, 0.40f, 0.40f,
            0.40f, -0.05f, 0.35f, 0.35f,
            0.35f, -0.10f, 0.30f, 0.30f,
        };

        /// <summary>手指的樣子的 20 個值；<see cref="FingerShape.Animated"/> 是 null（照動畫）。</summary>
        public static float[] Shape(FingerShape shape)
        {
            switch (shape)
            {
                case FingerShape.Relaxed: return Relaxed;
                case FingerShape.Open: return Open;
                case FingerShape.Peace: return Peace;
                case FingerShape.Soft: return Soft;
                default: return null;
            }
        }
    }
}
