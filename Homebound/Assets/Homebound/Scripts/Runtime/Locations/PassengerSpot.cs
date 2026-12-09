using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>乘客在這個位置的姿勢。</summary>
    public enum PassengerPose
    {
        /// <summary>站著（等車、扶吊環、靠牆）。</summary>
        Stand,
        /// <summary>坐著（沒有 SeatSpot 的地方，例如花台邊緣；一般座位直接用 SeatSpot）。</summary>
        Sit,
    }

    /// <summary>
    /// 公共地點裡乘客（背景的通勤族）可以待的位置。只是一個標記：乘客系統依時段決定要用哪些位置，
    /// 乘客不會和玩家、女主角互動，也不會「注意到」任何事（R15）。Private 地點不放（R18）。
    /// 位置要在玩家可以走的範圍外，或至少不要擋住唯一的通道，玩家才走得過去。
    /// </summary>
    public sealed class PassengerSpot : MonoBehaviour
    {
        [SerializeField] PassengerPose pose = PassengerPose.Stand;

        public PassengerPose Pose => pose;

        /// <summary>站或坐的位置（地板上，y = 0；坐的高度由乘客系統處理）。</summary>
        public Vector3 Position => new Vector3(transform.position.x, 0f, transform.position.z);

        public Quaternion Facing
        {
            get
            {
                Vector3 flat = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
                return flat.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(flat.normalized, Vector3.up) : Quaternion.identity;
            }
        }

        public void Configure(PassengerPose spotPose)
        {
            pose = spotPose;
        }
    }

    /// <summary>
    /// 坐著的背景人物會看的東西（電影院的銀幕、水族館的水槽、海…；地點用 <see cref="LocationRoot.AddGazeTarget"/> 加）。
    /// 位置是地點的區域座標；離座位 <see cref="MaxDistance"/> 公尺以內、而且在那個人前方的才會看。
    /// 只影響背景人物頭的方向，他們不會注意到任何事（R15）。
    /// </summary>
    public readonly struct GazeTarget
    {
        public readonly Vector3 LocalPosition;
        public readonly float MaxDistance;

        public GazeTarget(Vector3 localPosition, float maxDistance)
        {
            LocalPosition = localPosition;
            MaxDistance = maxDistance;
        }
    }
}
