using UnityEngine;
using Homebound.Interaction;

namespace Homebound.VR
{
    /// <summary>
    /// 玩家的一隻手（prefab 的根，由 Editor 的 PlayerHandBuilder 產生）：真人的手（蒙皮網格，從設定檔指定的人形模型裁出來；
    /// v1 的過渡版是女主角的手改成成年男性的比例）、白色襯衫袖口、深色西裝袖子，和手指的 15 根骨頭（順序見 <see cref="HandBones"/>，
    /// 對應 Unity 人形骨架的指節）。
    /// <list type="bullet">
    /// <item>模型的座標就是手把的握把座標（OpenXR 的 grip pose，Unity 換算後）：
    /// 原點在握把的中心（對著手掌中心）、+Z 沿著握把從小指往拇指、+X 往右（右手是手背那一側，左手是手心那一側）、+Y 往手腕。
    /// 建立器用「握扶桿」的手勢算出手指包住的那根管子，把它對到 +Z。</item>
    /// <item>手的外觀沒有任何碰撞體：手邊、手指方向的查詢不會找到自己的手（R13）。</item>
    /// </list>
    /// 位置、角度的微調（戴頭盔時）在 <see cref="VrHand.GripPositionOffset"/>、<see cref="VrHand.GripRotationOffset"/>。
    /// </summary>
    public sealed class VrHandModel : MonoBehaviour
    {
        [SerializeField] HandSide side;
        [SerializeField] Transform[] fingerBones = new Transform[HandBones.Count];
        [SerializeField] SkinnedMeshRenderer skin;
        [SerializeField] MeshRenderer cuff;
        [SerializeField] MeshRenderer sleeve;
        [Tooltip("「指」的手勢時食指尖的位置（模型座標）")]
        [SerializeField] Vector3 pointTip;
        [Tooltip("「指」的手勢時食指的方向（模型座標）")]
        [SerializeField] Vector3 pointDirection = Vector3.forward;
        [Tooltip("對齊用的上方：拇指那一側（模型座標）")]
        [SerializeField] Vector3 pointUp = Vector3.up;
        [Tooltip("手背中心（模型座標），測試看手有沒有畫出來時用")]
        [SerializeField] Vector3 backOfHand;
        [Tooltip("手長：腕關節到中指尖（公尺）")]
        [SerializeField] float handLength;

        public HandSide Side => side;
        public Transform Bone(int index) => fingerBones[index];
        public int BoneCount => fingerBones != null ? fingerBones.Length : 0;
        public SkinnedMeshRenderer Skin => skin;
        public MeshRenderer Cuff => cuff;
        public MeshRenderer Sleeve => sleeve;
        public Vector3 PointTip => pointTip;
        public Vector3 PointDirection => pointDirection;
        public Vector3 PointUp => pointUp;
        public Vector3 BackOfHand => backOfHand;
        public float HandLength => handLength;

        /// <summary>手、袖口、袖子三個 renderer。</summary>
        public Renderer[] Renderers => new Renderer[] { skin, cuff, sleeve };

        /// <summary>
        /// 沒有指向姿勢的手把（XRI 的模擬手把、測試）把手把的 +Z 當成指的方向：整隻手轉到「指」的食指朝 +Z、
        /// 拇指那一側朝上，指尖落在 tip（手把的本地座標）。回傳模型放在手把底下的位置和旋轉。
        /// </summary>
        public Pose AlignPointingTo(Vector3 tip)
        {
            Quaternion rotation = Quaternion.Inverse(Quaternion.LookRotation(pointDirection, pointUp));
            return new Pose(tip - rotation * pointTip, rotation);
        }

        /// <summary>建立器用。</summary>
        public void Configure(HandSide handSide, Transform[] bones, SkinnedMeshRenderer skinRenderer, MeshRenderer cuffRenderer, MeshRenderer sleeveRenderer,
            Vector3 tip, Vector3 direction, Vector3 up, Vector3 back, float length)
        {
            side = handSide;
            fingerBones = (Transform[])bones.Clone();
            skin = skinRenderer;
            cuff = cuffRenderer;
            sleeve = sleeveRenderer;
            pointTip = tip;
            pointDirection = direction;
            pointUp = up;
            backOfHand = back;
            handLength = length;
        }
    }
}
