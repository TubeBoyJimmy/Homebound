using UnityEngine;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Interactables;

namespace Homebound.Runtime.Events
{
    /// <summary>
    /// E2 讓座（DESIGN.md §2.7）的後半段：你坐著、她站著時，你把座位讓給她；她可能接受，也可能說「下一站就到了」。
    /// 她接不接受經過同意閘門（請求 take_seat：她累或壓力大時接受，其他心情婉拒；台詞見 E2_GiveUpSeat.yarn）。
    /// 接受時你站起來（經過意圖路由器）、她坐到你剛才的位子。
    /// 「怎麼開口讓座」（桌面按哪個鍵、VR 怎麼做）還沒定，暫時用除錯面板的 F6 觸發，見 STATUS.md 待辦。
    /// 對話裡的動作：<c>&lt;&lt;event take_seat&gt;&gt;</c>。
    /// </summary>
    public sealed class E2GiveUpSeat : EventScript
    {
        public const string EventId = "E2_give_up_seat";
        public const string StartNode = "E2_OfferSeat";
        public const string TakeSeatAction = "take_seat";
        /// <summary>她接不接受讓座的同意請求（Content/ConsentRequests/TakeSeat.asset）。</summary>
        public const string RequestId = "take_seat";

        /// <summary>她開始坐下時，你和她開始坐下的位置至少要隔這麼遠（她的個人空間 0.6 m 再加一點，R13）。</summary>
        public const float SitClearance = 0.7f;

        SeatSpot _seat;
        bool _waitingToSit;

        /// <summary>她答應了、在等你讓開才坐下。</summary>
        public bool WaitingToSit => _waitingToSit;

        /// <summary>開始前的場景條件：你坐著而且站得起來、她站著（有模型才能坐下）。</summary>
        public static string WhyNotNow(EventRunner runner)
        {
            if (!(runner.Router?.CurrentSeat is SeatSpot seat)) return "你要先坐著";
            CharacterActor heroine = CharacterActor.Find(CharacterIds.Heroine);
            if (heroine == null || heroine.Body == null) return "她沒有模型，不能坐下";
            if (heroine.Body.IsSeated) return "她已經坐著了";
            if (!seat.CanLeave(out string reason)) return "你現在站不起來：" + reason;
            return null;
        }

        protected override void OnBegin()
        {
            _seat = (SeatSpot)Runner.Router.CurrentSeat;
            RunDialogue();
        }

        async void RunDialogue()
        {
            await RunDialogueAsync(StartNode);
            // 她答應了、還在等你讓開：等她坐下之後才結束事件（見 Update）
            if (this != null && !_waitingToSit) Finish();
        }

        protected override bool OnDialogueAction(string name)
        {
            if (name != TakeSeatAction) return false;
            TakeSeatIfSheAgreed();
            return true;
        }

        /// <summary>
        /// 她答應了才換座位：你站起來（和按 E 站起來一樣經過路由器），她等你往旁邊讓開，再坐到你剛才的位子。
        /// 同意在程式裡檢查（R4、R11），就算對話腳本把這個動作寫在 if 外面，她沒答應也不會坐下。
        /// 不會強制移動你的鏡頭：你站起來的位置就在她開始坐下的地方，所以要你自己讓開（R13）。
        /// 回傳有沒有開始換座位。
        /// </summary>
        public bool TakeSeatIfSheAgreed()
        {
            if (!Session.HasConsent(RequestId))
            {
                Debug.LogWarning($"E2：她沒有答應讓座（{RequestId}），不會坐下（R4）");
                return false;
            }
            IntentResult stood = Runner.Router.Submit(Intent.Stand());
            if (!stood.Accepted)
            {
                Debug.LogWarning("E2：你站不起來，她沒辦法坐下：" + stood.Reason);
                return false;
            }
            CharacterActor heroine = Character;
            if (heroine == null || heroine.Body == null) return false;
            _waitingToSit = true;
            return true;
        }

        /// <summary>等你讓開：你離她開始坐下的位置夠遠就坐下；你又坐回那個位子，她就不坐了。</summary>
        void Update()
        {
            if (!_waitingToSit || Session == null || Runner.Dialogue.IsRunning) return;
            CharacterActor heroine = Character;
            if (heroine == null || heroine.Body == null || heroine.Body.IsSeated)
            {
                _waitingToSit = false;
                Finish();
                return;
            }
            if (_seat.IsOccupied)
            {
                // 座位又被坐走了（例如你坐回去）：她就繼續站著
                _waitingToSit = false;
                Finish();
                return;
            }
            Vector3 start = heroine.Body.SitStartPosition(_seat);
            // 你坐到別的位子也一樣：只看你人在哪裡
            Transform player = PlayerTransform();
            if (player == null) return;
            Vector3 offset = player.position - start;
            offset.y = 0f;
            if (offset.magnitude < SitClearance)
            {
                Runner.Dialogue.View.ShowHint("她要坐下了——往旁邊讓一點。", 0.5f);
                return;
            }
            _waitingToSit = false;
            heroine.Body.SitOn(_seat, animate: true);
            Finish();
        }

        /// <summary>你站在哪裡：桌面和 VR 都用 GameRoot 的玩家（VR 是頭盔正下方的地板）。</summary>
        static Transform PlayerTransform()
        {
            GameRoot root = FindAnyObjectByType<GameRoot>();
            return root != null && root.Rig != null ? root.Rig.Body : null;
        }
    }
}
