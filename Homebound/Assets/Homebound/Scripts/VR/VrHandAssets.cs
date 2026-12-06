using UnityEngine;
using Homebound.Interaction;

namespace Homebound.VR
{
    /// <summary>
    /// 玩家的手用到的素材：左右手的 prefab、七個手勢。放在 Content/VR/Hands/Resources/HB_PlayerHands.asset，
    /// 建立 VR 玩家時才載入（和 <see cref="VrDefaults"/> 一樣，不放在靜態欄位裡）。由 Editor 的 PlayerHandBuilder 產生。
    /// </summary>
    public sealed class VrHandAssets : ScriptableObject
    {
        public const string ResourcePath = "HB_PlayerHands";
        const int PoseCount = 7;

        [SerializeField] VrHandModel leftHand;
        [SerializeField] VrHandModel rightHand;
        [Tooltip("順序照 HandPoseId：Open、Relaxed、Fist、Point、ThumbUp、GripStrap、GripPole")]
        [SerializeField] HandPose[] poses = new HandPose[PoseCount];

        public VrHandModel Prefab(HandSide side) => side == HandSide.Left ? leftHand : rightHand;

        public HandPose Pose(HandPoseId id)
        {
            int i = (int)id;
            return poses != null && i < poses.Length ? poses[i] : null;
        }

        /// <summary>七個手勢都在、資料完整。</summary>
        public bool HasAllPoses
        {
            get
            {
                if (poses == null || poses.Length != PoseCount) return false;
                foreach (HandPose pose in poses)
                    if (pose == null || !pose.IsComplete) return false;
                return true;
            }
        }

        /// <summary>建立器用。poses 的順序照 <see cref="HandPoseId"/>。</summary>
        public void Set(VrHandModel left, VrHandModel right, HandPose[] allPoses)
        {
            leftHand = left;
            rightHand = right;
            poses = (HandPose[])allPoses.Clone();
        }

        public static VrHandAssets Load() => Resources.Load<VrHandAssets>(ResourcePath);
    }
}
