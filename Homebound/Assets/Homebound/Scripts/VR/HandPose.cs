using UnityEngine;
using Homebound.Interaction;

namespace Homebound.VR
{
    /// <summary>
    /// 手指的 15 根骨頭（每指 3 節）在姿勢資料、<see cref="VrHandModel"/> 裡的順序：拇指、食指、中指、無名指、小指，
    /// 每指從手掌往指尖（01、02、03），和 Unity 人形骨架 <see cref="HumanBodyBones"/> 的指節一一對應（<see cref="Humanoid"/>）。
    /// 建立器從任何人形模型的手指找骨頭都用 HumanBodyBones，不看來源的骨頭名稱；
    /// 手的 prefab 裡的骨頭一律取這裡的名稱（<see cref="Name"/>，例如 index_02_r，和 MPFB 的 GameEngine 骨架相同）。
    /// </summary>
    public static class HandBones
    {
        public const int Count = 15;
        public const int Thumb = 0;
        public const int Index = 3;
        public const int Middle = 6;
        public const int Ring = 9;
        public const int Pinky = 12;
        public static readonly string[] Fingers = { "thumb", "index", "middle", "ring", "pinky" };
        static readonly string[] HumanFingers = { "Thumb", "Index", "Middle", "Ring", "Little" };
        static readonly string[] HumanJoints = { "Proximal", "Intermediate", "Distal" };

        /// <summary>骨頭名稱，例如 index_02_r。</summary>
        public static string Name(int bone, HandSide side)
        {
            return $"{Fingers[bone / 3]}_0{bone % 3 + 1}_{Suffix(side)}";
        }

        public static string Suffix(HandSide side) => side == HandSide.Left ? "l" : "r";

        /// <summary>這根手指骨頭在 Unity 人形骨架裡是哪一根，例如 index_02_r → RightIndexIntermediate（拇指 01 是 ThumbProximal）。</summary>
        public static HumanBodyBones Humanoid(int bone, HandSide side)
        {
            string name = (side == HandSide.Left ? "Left" : "Right") + HumanFingers[bone / 3] + HumanJoints[bone % 3];
            return (HumanBodyBones)System.Enum.Parse(typeof(HumanBodyBones), name);
        }

        public static HumanBodyBones HumanoidHand(HandSide side) => side == HandSide.Left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand;
        public static HumanBodyBones HumanoidLowerArm(HandSide side) => side == HandSide.Left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm;
        public static HumanBodyBones HumanoidUpperArm(HandSide side) => side == HandSide.Left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm;
    }

    /// <summary>做好的手勢（docs/passenger-characters-and-vr-hands.md §4 第 6 步）。</summary>
    public enum HandPoseId
    {
        Open,
        Relaxed,
        Fist,
        Point,
        ThumbUp,
        /// <summary>握吊環（環的粗細 1.8 公分）。</summary>
        GripStrap,
        /// <summary>握扶桿、扶手（3.4 公分）。</summary>
        GripPole,
    }

    /// <summary>
    /// 一個手勢：15 根手指骨頭各自的區域旋轉（localRotation），左右手各一組。
    /// 由 Editor 的建立器（PlayerHandBuilder）產生，不要手改；要改手勢就改建立器裡的角度表再重建。
    /// 角度表是照指節定義的（張開、彎向手心幾度；彎曲是相對於前一節的絕對角度），建立器再依來源模型的關節位置換算成這裡的旋轉，
    /// 所以換了來源模型，同一張角度表照樣適用。
    /// </summary>
    public sealed class HandPose : ScriptableObject
    {
        [SerializeField] HandPoseId id;
        [SerializeField] Quaternion[] left = new Quaternion[HandBones.Count];
        [SerializeField] Quaternion[] right = new Quaternion[HandBones.Count];

        public HandPoseId Id => id;

        public Quaternion Rotation(HandSide side, int bone) => (side == HandSide.Left ? left : right)[bone];

        public bool IsComplete => left != null && right != null && left.Length == HandBones.Count && right.Length == HandBones.Count;

        /// <summary>建立器用。</summary>
        public void Set(HandPoseId poseId, Quaternion[] leftRotations, Quaternion[] rightRotations)
        {
            id = poseId;
            left = (Quaternion[])leftRotations.Clone();
            right = (Quaternion[])rightRotations.Clone();
        }
    }
}
