using UnityEngine;
using Homebound.Interaction;

namespace Homebound.Runtime.Interactables
{
    /// <summary>
    /// 拿在手上會跟著手走的東西（掉落的員工證、咖啡吧台的工具）。抓起來時玩家的手（桌面的 PlayerHands、VR 的手）
    /// 呼叫 <see cref="AttachTo"/> 把它掛到手上；放開而且沒有人接手時呼叫 <see cref="Detach"/>，接下來去哪裡由它自己決定
    /// （員工證掉到地上，吧台的工具回到原位）。
    /// </summary>
    public interface ICarried : IGrabbable
    {
        void AttachTo(Transform anchor);
        void Detach();
    }
}
