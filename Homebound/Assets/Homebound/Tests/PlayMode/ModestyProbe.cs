using System.Collections.Generic;
using UnityEngine;
using Homebound.Runtime.Characters;
using UniHumanoid;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 測試用：每一幀在 UniVRM 把姿勢套到模型上之後（執行順序排在最後）、畫面畫出來之前，
    /// 檢查「這一幀要畫出來的姿勢」和通勤包、深色布料有沒有對上：
    /// 大腿抬到門檻以上時兩樣都要在、布料在兩腿之間；放下來時兩樣都收起來。
    /// 量的是模型本身的骨架（不是 CharacterBody 判斷時用的 Animator 控制骨架）；門檻前後 1.5 度內不判斷。
    /// 不用 WaitForEndOfFrame：Editor 在背景時 Game 視窗不一定重畫。
    /// </summary>
    [DefaultExecutionOrder(32000)]
    public sealed class ModestyProbe : MonoBehaviour
    {
        const float ThresholdBand = 1.5f;

        CharacterBody _body;
        Humanoid _skeleton;
        bool _captureNext;

        /// <summary>每一個不合格的幀（說明文字）。</summary>
        public readonly List<string> Violations = new List<string>();
        public int CoveredFrames { get; private set; }
        public int UncoveredFrames { get; private set; }
        /// <summary><see cref="CaptureNextFrame"/> 之後第一次檢查時，包包和布料是不是都在。</summary>
        public bool? CapturedCovered { get; private set; }
        /// <summary><see cref="CaptureNextFrame"/> 之後第一次檢查時，兩膝的距離（公尺）。</summary>
        public float CapturedKneeGap { get; private set; }

        public void Init(CharacterBody body, Humanoid skeleton)
        {
            _body = body;
            _skeleton = skeleton;
        }

        /// <summary>記下接下來第一個畫出來的幀（例如一出場就坐著的第一幀）。</summary>
        public void CaptureNextFrame()
        {
            _captureNext = true;
            CapturedCovered = null;
        }

        Vector3 BonePosition(HumanBodyBones bone) => _skeleton.GetBoneTransform(bone).position;

        void LateUpdate()
        {
            if (_body == null || _skeleton == null) return;
            Vector3 left = BonePosition(HumanBodyBones.LeftUpperLeg);
            Vector3 right = BonePosition(HumanBodyBones.RightUpperLeg);
            Vector3 origin = (left + right) * 0.5f;
            Vector3 leftKnee = BonePosition(HumanBodyBones.LeftLowerLeg);
            Vector3 rightKnee = BonePosition(HumanBodyBones.RightLowerLeg);
            Vector3 along = (leftKnee + rightKnee) * 0.5f - origin;
            float angle = Vector3.Angle(along, Vector3.down);
            bool bag = _body.LapBag != null && _body.LapBag.activeInHierarchy;
            bool shade = _body.SkirtShade != null && _body.SkirtShade.activeInHierarchy;
            if (_captureNext)
            {
                CapturedCovered = bag && shade;
                CapturedKneeGap = Vector3.Distance(leftKnee, rightKnee);
                _captureNext = false;
            }

            if (Mathf.Abs(angle - _body.ModestyThighAngle) < ThresholdBand) return;
            string at = $"第 {Time.frameCount} 幀（大腿 {angle:F1} 度）";
            if (angle < _body.ModestyThighAngle)
            {
                UncoveredFrames++;
                if (bag) Violations.Add($"{at}：大腿放下來了，通勤包還在（會浮在胸前）");
                if (shade) Violations.Add($"{at}：大腿放下來了，深色布料還在（會從裙子正面穿出來）");
                return;
            }

            CoveredFrames++;
            if (!bag) Violations.Add($"{at}：大腿抬著，通勤包卻沒出現（R16）");
            if (!shade)
            {
                Violations.Add($"{at}：大腿抬著，深色布料卻沒出現（R16）");
                return;
            }
            Vector3 offset = _body.SkirtShade.transform.position - origin;
            Vector3 across = (right - left).normalized;
            Vector3 up = Vector3.Cross(along, across).normalized;
            float alongThigh = Vector3.Dot(offset, along.normalized);
            if (Mathf.Abs(Vector3.Dot(offset, across)) > 0.03f) Violations.Add($"{at}：深色布料不在兩腿的中線上");
            if (alongThigh < 0.02f || alongThigh > along.magnitude) Violations.Add($"{at}：深色布料不在髖關節和膝蓋之間");
            if (Mathf.Abs(Vector3.Dot(offset, up)) > 0.08f) Violations.Add($"{at}：深色布料離大腿太遠，會浮在外面");
        }
    }
}
