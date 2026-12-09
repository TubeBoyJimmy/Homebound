using Homebound.Interaction;
using Homebound.Runtime.Barista;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Interactables;

namespace Homebound.VR
{
    /// <summary>
    /// VR 手把 → 意圖（DESIGN.md §2.9 的 VR 欄）。和桌面的 DesktopIntentMapper 一樣只看「手邊／手指的方向有什麼」和「按了什麼」，
    /// 不讀裝置，所以可以直接測試；讀手把的部分在 <see cref="VrHand"/>。
    /// <list type="bullet">
    /// <item>握把：抓手邊的吊環、扶桿、物品；手邊沒有東西時，手指方向 2 公尺內的「物品」也可以抓（撿地上的東西不用彎腰）。放開握把 → 放開。</item>
    /// <item>扳機：手指方向的座位 → 坐下；按鈕、出入口 → 按下。手指方向沒有東西時，對手邊的按鈕有效。</item>
    /// <item>主要按鈕（A／X）：坐著時站起來。</item>
    /// <item>對角色：這裡永遠不產生任何意圖（R13）。遞東西是「拿著東西把手伸向她」的動作，見 <see cref="OfferGesture"/>。</item>
    /// </list>
    /// </summary>
    public static class VrIntentMapper
    {
        /// <summary>按下握把。<paramref name="near"/> 是手邊最近的可抓物，<paramref name="aimed"/> 是手指方向對到的東西。</summary>
        public static Intent? ForGrip(HandSide hand, IInteractable near, IInteractable aimed, InteractionRouter state)
        {
            if (state.HeldIn(hand) != null) return null;
            if (near is IGrabbable && !(near is ICharacterTarget)) return Intent.Grab(hand, near);
            // 遠距離只能撿「物品」：吊環、扶桿要真的伸手抓
            if (aimed is PickupItem && !(aimed is ICharacterTarget)) return Intent.Grab(hand, aimed);
            return null;
        }

        /// <summary>
        /// 放開握把：這隻手拿著東西就放開。拿著的是吧台的工具、旁邊剛好有收得下它的放置點（<paramref name="socket"/>）時，
        /// 改成放上去（M5 第五批；放置點不是角色，這和「把東西遞給她」的手勢無關）。
        /// </summary>
        public static Intent? ForGripRelease(HandSide hand, InteractionRouter state, ItemSocket socket = null)
        {
            IGrabbable held = state.HeldIn(hand);
            if (held == null) return null;
            if (socket != null && !(socket is ICharacterTarget) && socket.CanReceive(held, out _)) return Intent.Offer(hand, socket);
            return Intent.Release(hand);
        }

        /// <summary>按下扳機。手指方向對到的東西優先；那樣東西不能坐、不能按時，看手邊的按鈕或座位。</summary>
        public static Intent? ForTrigger(HandSide hand, IInteractable aimed, IInteractable near, InteractionRouter state)
        {
            return TriggerOn(hand, aimed, state) ?? TriggerOn(hand, near, state);
        }

        static Intent? TriggerOn(HandSide hand, IInteractable target, InteractionRouter state)
        {
            if (target == null || target is ICharacterTarget) return null; // R13：扳機對角色不做任何事
            if (target is ISeat) return state.IsSeated ? (Intent?)null : Intent.Sit(target);
            // 這隻手拿著東西：和桌面一樣（DesktopIntentMapper.ResolvePrimary），扳機只會「用手上的工具對它做事」，不會按東西。
            // 不然拿著水壺對著濾杯時不小心扣到扳機，會變成「換濾紙」，把正在沖的那一壺清掉（2026-12-09）。
            // 要按東西，用空著的那隻手；按鈕也可以照樣用手指戳（CanPoke）。
            if (state.HeldIn(hand) != null) return target is IToolTarget ? Intent.Use(hand, target) : (Intent?)null;
            if (target is IPressable) return Intent.Press(hand, target);
            return null;
        }

        /// <summary>主要按鈕（A／X）：坐著時站起來。</summary>
        public static Intent? ForStandButton(InteractionRouter state)
        {
            return state.IsSeated ? Intent.Stand() : (Intent?)null;
        }

        /// <summary>只有按鈕可以用手指直接戳（出入口是看不見的大方塊，手穿過車門不能就這樣下車）。</summary>
        public static bool CanPoke(IInteractable target)
        {
            return target is PressButton;
        }

        /// <summary>手上方的提示文字，例如「握把：抓住 吊環」「扳機：坐下」。沒有可做的事時回傳空字串。</summary>
        public static string PromptFor(HandSide hand, IInteractable near, IInteractable aimed, InteractionRouter state)
        {
            string text = string.Empty;
            Intent? grip = ForGrip(hand, near, aimed, state);
            if (grip.HasValue) text = "握把：" + grip.Value;
            else if (state.HeldIn(hand) is CarryItem carried)
            {
                ItemSocket socket = ItemSocket.FindFor(carried);
                text = socket != null ? "放開握把：放到 " + socket.InteractableName : "放開握把：放回原位";
            }
            else if (state.HeldIn(hand) != null) text = "放開握把：放開";
            Intent? trigger = ForTrigger(hand, aimed, near, state);
            if (trigger.HasValue) text += (text.Length > 0 ? "\n" : string.Empty) + "扳機：" + trigger.Value;
            if (aimed is LocationExit && !trigger.HasValue) text += (text.Length > 0 ? "\n" : string.Empty) + aimed.InteractableName;
            return text;
        }
    }

    /// <summary>
    /// 遞東西的手勢（§2.9：抓起 → 把手伸向她停 0.5 秒）：只看位置和方向，不看有沒有碰到她（R12、R13）。
    /// 每一幀告訴它「現在手伸向誰」（沒有就是 null），停滿 <see cref="HoldSeconds"/> 秒就回傳那個對象一次；
    /// 之後要把手收回（或轉向別人）才會再觸發，被拒絕時不會每一幀重送。
    /// </summary>
    public sealed class OfferGesture
    {
        public const float HoldSeconds = 0.5f;

        IInteractable _candidate;
        float _held;
        bool _fired;

        /// <summary>目前的進度（0–1），給提示用。</summary>
        public float Progress => _candidate == null || _fired ? 0f : UnityEngine.Mathf.Clamp01(_held / HoldSeconds);
        public IInteractable Candidate => _candidate;

        /// <summary>經過 deltaTime 秒、手伸向 candidate（null = 沒有伸向任何人）。停滿時回傳對象，其他時候回傳 null。</summary>
        public IInteractable Tick(IInteractable candidate, float deltaTime)
        {
            if (candidate == null)
            {
                Reset();
                return null;
            }
            if (!ReferenceEquals(candidate, _candidate))
            {
                _candidate = candidate;
                _held = 0f;
                _fired = false;
            }
            if (_fired) return null;
            _held += deltaTime;
            if (_held < HoldSeconds - 1e-4f) return null;
            _fired = true;
            return candidate;
        }

        public void Reset()
        {
            _candidate = null;
            _held = 0f;
            _fired = false;
        }
    }
}
