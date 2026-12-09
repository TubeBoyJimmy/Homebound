using System;

namespace Homebound.Interaction
{
    /// <summary>
    /// 意圖路由器：判斷每個意圖能不能成立，成立就通知目標，並記住雙手拿著什麼、有沒有坐著。
    /// 桌面和 VR 的輸入都把意圖送到這裡，規則只寫一次。
    /// </summary>
    public sealed class InteractionRouter
    {
        /// <summary>R13：對角色只允許這些動作。其他動作（包括以後新增的）一律拒絕。</summary>
        static readonly IntentKind[] AllowedOnCharacters =
        {
            IntentKind.Offer,
            IntentKind.Gesture,
            IntentKind.Choose,
        };

        readonly IGrabbable[] _held = new IGrabbable[2];
        ISeat _seat;

        /// <summary>每處理完一個意圖（不論成功或被拒絕）就發出。</summary>
        public event Action<IntentResult> IntentHandled;

        public IntentResult? LastResult { get; private set; }
        public ISeat CurrentSeat => _seat;
        public bool IsSeated => _seat != null;

        public IGrabbable HeldIn(HandSide hand)
        {
            return _held[(int)hand];
        }

        public static bool IsAllowedOnCharacter(IntentKind kind)
        {
            return Array.IndexOf(AllowedOnCharacters, kind) >= 0;
        }

        public IntentResult Submit(Intent intent)
        {
            IntentResult result = Evaluate(intent);
            LastResult = result;
            IntentHandled?.Invoke(result);
            return result;
        }

        IntentResult Evaluate(Intent intent)
        {
            if (intent.Target is ICharacterTarget && !IsAllowedOnCharacter(intent.Kind))
                return Reject(intent, $"R13：角色只接受遞東西、手勢和對話，不能{Describe(intent.Kind)}");

            int hand = (int)intent.Hand;
            string reason;
            switch (intent.Kind)
            {
                case IntentKind.Grab:
                {
                    if (_held[hand] != null) return Reject(intent, "這隻手已經拿著東西");
                    if (!(intent.Target is IGrabbable grabbable)) return Reject(intent, "這個東西不能抓");
                    if (_held[0] == grabbable || _held[1] == grabbable) return Reject(intent, "已經抓著了");
                    if (grabbable is IGrabGate gate && !gate.CanGrab(intent.Hand, out reason)) return Reject(intent, reason);
                    _held[hand] = grabbable;
                    grabbable.OnGrabbed(intent.Hand);
                    return IntentResult.Accept(intent);
                }
                case IntentKind.Release:
                {
                    IGrabbable held = _held[hand];
                    if (held == null) return Reject(intent, "這隻手沒有拿東西");
                    _held[hand] = null;
                    held.OnReleased(intent.Hand);
                    return IntentResult.Accept(intent);
                }
                case IntentKind.Offer:
                {
                    IGrabbable item = _held[hand];
                    if (item == null) return Reject(intent, "手上沒有東西可以遞");
                    if (!(intent.Target is IOfferRecipient recipient)) return Reject(intent, "對方不能接東西");
                    if (!recipient.CanReceive(item, out reason)) return Reject(intent, reason);
                    _held[hand] = null;
                    item.OnReleased(intent.Hand);
                    recipient.Receive(item);
                    return IntentResult.Accept(intent);
                }
                case IntentKind.Press:
                {
                    if (!(intent.Target is IPressable pressable)) return Reject(intent, "這個東西不能按");
                    pressable.OnPressed();
                    return IntentResult.Accept(intent);
                }
                case IntentKind.Gesture:
                {
                    if (intent.GestureType == GestureKind.None) return Reject(intent, "沒有指定手勢");
                    if (intent.Target is IGestureReceiver receiver) receiver.OnGesture(intent.GestureType);
                    return IntentResult.Accept(intent);
                }
                case IntentKind.Choose:
                {
                    if (!(intent.Target is IChoiceTarget choice)) return Reject(intent, "沒有可以選擇的對象");
                    if (!choice.TryChoose(intent.ChoiceIndex, out reason)) return Reject(intent, reason);
                    return IntentResult.Accept(intent);
                }
                case IntentKind.Sit:
                {
                    if (_seat != null) return Reject(intent, "已經坐著了");
                    if (!(intent.Target is ISeat seat)) return Reject(intent, "這裡不能坐");
                    if (!seat.CanSit(out reason)) return Reject(intent, reason);
                    _seat = seat;
                    seat.OnSeated();
                    return IntentResult.Accept(intent);
                }
                case IntentKind.Stand:
                {
                    if (_seat == null) return Reject(intent, "沒有坐著");
                    if (!_seat.CanLeave(out reason)) return Reject(intent, reason);
                    ISeat left = _seat;
                    _seat = null;
                    left.OnLeft();
                    return IntentResult.Accept(intent);
                }
                case IntentKind.Use:
                {
                    IGrabbable tool = _held[hand];
                    if (tool == null) return Reject(intent, "手上沒有東西可以用");
                    if (!(intent.Target is IToolTarget target)) return Reject(intent, "這個東西不能這樣用");
                    if (!target.CanUse(tool, out reason)) return Reject(intent, reason);
                    target.Use(tool, intent.Hand);
                    return IntentResult.Accept(intent);
                }
                default:
                    return Reject(intent, $"不支援的動作：{intent.Kind}");
            }
        }

        static IntentResult Reject(Intent intent, string reason)
        {
            return IntentResult.Reject(intent, string.IsNullOrEmpty(reason) ? "不行" : reason);
        }

        /// <summary>動作的中文名稱（提示文字、紀錄用）。</summary>
        public static string Describe(IntentKind kind)
        {
            switch (kind)
            {
                case IntentKind.Grab: return "抓住";
                case IntentKind.Release: return "放開";
                case IntentKind.Offer: return "遞給";
                case IntentKind.Press: return "按下";
                case IntentKind.Gesture: return "打手勢";
                case IntentKind.Choose: return "選擇";
                case IntentKind.Sit: return "坐下";
                case IntentKind.Stand: return "站起來";
                case IntentKind.Use: return "使用";
                default: return kind.ToString();
            }
        }
    }
}
