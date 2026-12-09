using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 沙上的一個貝殼（撿貝殼的活動點，<see cref="BeachSpec.ShellsGroupName"/> 群組底下一個貝殼一個物件）。
    /// 現在只是資料：種類和給人看的名稱。之後的任務要讓玩家撿起來時，在這個物件上加抓握（GrabHandle）和碰撞體就好
    /// （現在不加碰撞體：還不能互動的東西不放碰撞體，準心才不會被擋住）。
    /// </summary>
    public sealed class BeachShell : MonoBehaviour
    {
        [SerializeField] BeachSpec.ShellKind kind;
        [SerializeField] string displayName;
        [SerializeField] float size;

        public BeachSpec.ShellKind Kind => kind;
        /// <summary>給人看的名稱（櫻花貝、文蛤…）。</summary>
        public string DisplayName => displayName;
        /// <summary>殼長（公尺）。</summary>
        public float Size => size;

        public void Configure(BeachSpec.ShellKind shellKind, string name, float shellSize)
        {
            kind = shellKind;
            displayName = name;
            size = shellSize;
        }
    }
}
