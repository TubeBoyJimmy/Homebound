using System;
using UnityEngine;
using Homebound.Interaction;

namespace Homebound.VR
{
    /// <summary>手上抓著的把手（決定握持的手勢）。</summary>
    public enum HandGripKind
    {
        None,
        /// <summary>吊環。</summary>
        Strap,
        /// <summary>扶桿、扶手。</summary>
        Pole,
    }

    /// <summary>一幀的手指輸入：手把讀到的值，加上意圖路由器說這隻手抓著什麼。</summary>
    public struct HandPoseInputs
    {
        /// <summary>扳機的值（0–1）。</summary>
        public float Trigger;
        /// <summary>手指碰到扳機（有觸碰感應的手把才有；沒有的手把由扳機的值判斷）。</summary>
        public bool TriggerTouched;
        /// <summary>握把的值（0–1）。</summary>
        public float Grip;
        /// <summary>手把有「握把被碰到」的感應（Valve 的 Steam Frame 設定檔才有）。</summary>
        public bool HasGripTouch;
        public bool GripTouched;
        /// <summary>拇指碰到搖桿、觸控板、A／B／X／Y（或 Steam Frame 的 shoulder）任一個。</summary>
        public bool ThumbTouched;
        /// <summary>這隻手抓著吊環、扶桿（意圖路由器的 HeldIn）。</summary>
        public HandGripKind Held;
    }

    /// <summary>
    /// 手指跟著手把動（docs/passenger-characters-and-vr-hands.md §2.4、§4 第 6 步的表），混合做好的手勢：
    /// <list type="bullet">
    /// <item>食指：沒碰扳機是 Open（握把按下時漸漸伸直成 Point）；碰到變 Relaxed；扳機 0→1 從 Relaxed 混到 Fist。
    /// 沒有扳機觸碰感應的手把（XRI 的模擬手把、Vive）：扳機有一點值就算碰到。</item>
    /// <item>中指、無名指、小指：握把 0→1 從 Relaxed 混到 Fist。有「握把被碰到」感應的手把：沒碰到時是 Open。</item>
    /// <item>拇指：碰到搖桿、A／B／X／Y 任一個就壓下（Relaxed 的拇指，握把按下時混到 Fist 的拇指）；都沒碰到就伸直：
    /// 手張開時是 Open 的拇指（往旁邊張開），握把按下時混到 ThumbUp 的拇指（比讚）。</item>
    /// <item>抓著吊環、扶桿（意圖路由器說的）：整隻手換成 Grip_Strap、Grip_Pole。只看結果，不改意圖層。</item>
    /// </list>
    /// 每幀往目標靠 <see cref="SmoothPerFrame"/>（以 <see cref="SmoothReferenceFps"/> fps 為準，幀率不同時換算成一樣快），避免抖動。
    /// 只動手指骨頭的旋轉，不動手的位置。
    /// </summary>
    public sealed class HandPoseDriver : MonoBehaviour
    {
        /// <summary>每幀往目標靠多少（0.2–0.3 之間；越大越跟手、越小越平順）。</summary>
        public const float SmoothPerFrame = 0.25f;
        public const float SmoothReferenceFps = 90f;
        /// <summary>扳機、握把的值超過這個就當作手指放在上面（沒有觸碰感應的手把）。</summary>
        public const float TouchThreshold = 0.05f;

        VrHandModel _model;
        VrHandAssets _assets;
        HandSide _side;
        Func<HandPoseInputs> _source;
        readonly Quaternion[] _current = new Quaternion[HandBones.Count];
        readonly Quaternion[] _target = new Quaternion[HandBones.Count];
        bool _started;

        /// <summary>測試、截圖用：不讀手把，改用這組輸入。</summary>
        public HandPoseInputs? InputOverride { get; set; }
        /// <summary>最近一次用的輸入。</summary>
        public HandPoseInputs LastInputs { get; private set; }
        public VrHandModel Model => _model;
        public HandSide Side => _side;

        /// <summary>source：每幀讀一次輸入（VrHand 從手把、路由器讀）。</summary>
        public void Init(VrHandModel model, VrHandAssets assets, Func<HandPoseInputs> source)
        {
            _model = model;
            _assets = assets;
            _side = model.Side;
            _source = source;
            _started = false;
        }

        void LateUpdate()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>經過 deltaTime 秒：算出目標手勢，手指往目標靠一點（第一次直接到位）。</summary>
        public void Tick(float deltaTime)
        {
            if (_model == null || _assets == null) return;
            HandPoseInputs inputs = InputOverride ?? (_source != null ? _source() : default);
            LastInputs = inputs;
            Evaluate(_assets, _side, inputs, _target);
            float k = SmoothFactor(deltaTime);
            bool first = !_started;
            _started = true;
            for (int i = 0; i < HandBones.Count; i++)
            {
                _current[i] = first ? _target[i] : Quaternion.Slerp(_current[i], _target[i], k);
                Transform bone = _model.Bone(i);
                if (bone != null) bone.localRotation = _current[i];
            }
        }

        /// <summary>直接到目標手勢（不平滑）。</summary>
        public void Snap()
        {
            _started = false;
            Tick(0f);
        }

        /// <summary>這一幀往目標靠的比例：90 fps 時正好是 <see cref="SmoothPerFrame"/>。</summary>
        public static float SmoothFactor(float deltaTime)
        {
            return 1f - Mathf.Pow(1f - SmoothPerFrame, Mathf.Max(0f, deltaTime) * SmoothReferenceFps);
        }

        public Quaternion Current(int bone) => _current[bone];
        public Quaternion Target(int bone) => _target[bone];

        /// <summary>照上面的規則算出 15 根手指骨頭的目標旋轉（純計算，測試可以直接呼叫）。</summary>
        public static void Evaluate(VrHandAssets assets, HandSide side, HandPoseInputs inputs, Quaternion[] output)
        {
            float grip = Mathf.Clamp01(inputs.Grip);
            float trigger = Mathf.Clamp01(inputs.Trigger);
            if (inputs.Held != HandGripKind.None)
            {
                HandPose hold = assets.Pose(inputs.Held == HandGripKind.Strap ? HandPoseId.GripStrap : HandPoseId.GripPole);
                for (int i = 0; i < HandBones.Count; i++) output[i] = hold.Rotation(side, i);
                return;
            }

            HandPose open = assets.Pose(HandPoseId.Open);
            HandPose relaxed = assets.Pose(HandPoseId.Relaxed);
            HandPose fist = assets.Pose(HandPoseId.Fist);
            HandPose point = assets.Pose(HandPoseId.Point);
            HandPose thumbUp = assets.Pose(HandPoseId.ThumbUp);

            for (int i = HandBones.Thumb; i < HandBones.Index; i++)
                output[i] = inputs.ThumbTouched
                    ? Quaternion.Slerp(relaxed.Rotation(side, i), fist.Rotation(side, i), grip)
                    : Quaternion.Slerp(open.Rotation(side, i), thumbUp.Rotation(side, i), grip);

            bool indexTouched = inputs.TriggerTouched || trigger > TouchThreshold;
            for (int i = HandBones.Index; i < HandBones.Middle; i++)
                output[i] = indexTouched
                    ? Quaternion.Slerp(relaxed.Rotation(side, i), fist.Rotation(side, i), trigger)
                    : Quaternion.Slerp(open.Rotation(side, i), point.Rotation(side, i), grip);

            bool openFingers = inputs.HasGripTouch && !inputs.GripTouched && grip <= TouchThreshold;
            for (int i = HandBones.Middle; i < HandBones.Count; i++)
                output[i] = openFingers
                    ? open.Rotation(side, i)
                    : Quaternion.Slerp(relaxed.Rotation(side, i), fist.Rotation(side, i), grip);
        }
    }
}
