using UnityEngine;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Events
{
    /// <summary>
    /// E13 來你家（M5 第四批，一般版本）：她答應 <c>come_over</c> 之後，兩個人進了你的住處（Private）。台詞在 E13_Visit.yarn：
    /// 參觀、坐沙發、喝茶聊天，然後她回家（通勤流程用淡出淡入帶過）。
    /// <list type="bullet">
    /// <item>她能進來，是因為今天有「同行：他的住處」（只能從她答應的同意建立，R4、R17）；除錯的換地點、預覽場景帶不進來。</item>
    /// <item>同行只代表她在場：這個事件裡沒有任何接觸，也沒有替任何接觸預先取得同意（R11）。</item>
    /// <item>對話裡的 <c>&lt;&lt;event sit&gt;&gt;</c>：她自己到沙發坐下（她自己的動作，不是接觸；沒有模型時略過）。</item>
    /// </list>
    /// 兩個檢查（DESIGN.md §1.6）：沒有接觸；「只有兩人」靠地點本身成立（R18），不是清場，也沒有任何「會不會有人來」的玩法。
    /// </summary>
    public sealed class E13Visit : EventScript
    {
        public const string EventId = "E13_visit";
        public const string Node = "E13_Start";
        public const string SitAction = "sit";

        protected override void OnBegin()
        {
            Run();
        }

        async void Run()
        {
            await RunDialogueAsync(Node);
            if (this != null) Finish();
        }

        protected override bool OnDialogueAction(string name)
        {
            if (name != SitAction) return false;
            SitOnNearestSeat(Character);
            return true;
        }

        /// <summary>
        /// 她到沙發坐下：離她最近、旁邊還有另一個空位的座位（兩人座的沙發；書桌的椅子旁邊沒有位子，所以不會選到）。
        /// 找不到這種座位時退而求其次，坐最近的空位。沒有模型、已經坐著、或沒有空位時什麼都不做。
        /// </summary>
        public static bool SitOnNearestSeat(CharacterActor her)
        {
            if (her == null || her.Body == null || her.Body.IsSeated || LocationRoot.Current == null) return false;
            SeatSpot[] seats = LocationRoot.Current.GetComponentsInChildren<SeatSpot>();
            SeatSpot nearest = null, nearestWithNeighbour = null;
            float best = float.MaxValue, bestWithNeighbour = float.MaxValue;
            foreach (SeatSpot seat in seats)
            {
                if (seat.IsOccupied) continue;
                float d = Vector3.Distance(seat.SeatCenter, her.transform.position);
                if (d < best)
                {
                    best = d;
                    nearest = seat;
                }
                if (d < bestWithNeighbour && HasFreeNeighbour(seat, seats))
                {
                    bestWithNeighbour = d;
                    nearestWithNeighbour = seat;
                }
            }
            SeatSpot chosen = nearestWithNeighbour != null ? nearestWithNeighbour : nearest;
            if (chosen == null) return false;
            her.Body.SitOn(chosen, animate: true);
            return true;
        }

        /// <summary>同一排、緊鄰（0.3–0.7 公尺）而且朝同一個方向的另一個空位。</summary>
        static bool HasFreeNeighbour(SeatSpot seat, SeatSpot[] all)
        {
            foreach (SeatSpot other in all)
            {
                if (other == seat || other.IsOccupied || Vector3.Dot(other.FacingDirection, seat.FacingDirection) < 0.9f) continue;
                Vector3 d = other.SeatCenter - seat.SeatCenter;
                d.y = 0f;
                if (d.magnitude > 0.3f && d.magnitude < 0.7f) return true;
            }
            return false;
        }
    }
}
