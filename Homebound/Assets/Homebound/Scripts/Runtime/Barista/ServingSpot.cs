using UnityEngine;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 出杯的位置（DESIGN.md §5 M5 第五批）：把做好的那一杯放在這裡（她面前的檯面上）。它是一個放置點，
    /// 所以放上去不需要把手伸向她：位置在檯面上、離她的身體有一段距離（R13）。
    /// 掛在放置點的物件上；有杯子放上來就通知吧台（<see cref="BarStation.Served"/>）。空杯子也放得上去，要不要算由事件決定。
    /// </summary>
    [RequireComponent(typeof(ItemSocket))]
    public sealed class ServingSpot : MonoBehaviour
    {
        BarStation _station;

        public ItemSocket Socket { get; private set; }
        public Cup Cup => Socket != null ? Socket.Occupant as Cup : null;

        public void Setup(BarStation station)
        {
            _station = station;
            Socket = GetComponent<ItemSocket>();
            Socket.Owner = this;
            Socket.Placed += item =>
            {
                if (!(item is Cup cup)) return;
                _station.Sound.Raise(BarCue.Served, transform.position, string.Empty, cup.HasDrink && cup.Result != null ? 1f : 0f);
                _station.NotifyServed(this, cup);
            };
        }
    }
}
