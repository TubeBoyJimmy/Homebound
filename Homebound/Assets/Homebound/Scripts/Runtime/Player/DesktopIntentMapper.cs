using System.Collections.Generic;
using Homebound.Interaction;
using Homebound.Runtime.Interactables;

namespace Homebound.Runtime.Player
{
    /// <summary>這一幀「剛按下」的桌面按鍵。</summary>
    public struct DesktopKeys
    {
        /// <summary>E：主要動作。</summary>
        public bool Primary;
        /// <summary>F：放開手上的東西。</summary>
        public bool Release;
        /// <summary>Q：揮手。</summary>
        public bool Wave;

        public bool Any => Primary || Release || Wave;
    }

    /// <summary>
    /// 桌面按鍵 → 意圖（DESIGN.md §2.9）。
    /// 只看「準心對到什麼」和「按了哪個鍵」，不讀裝置，所以可以直接測試；讀按鍵的部分在 DesktopInput。
    /// </summary>
    public static class DesktopIntentMapper
    {
        /// <summary>桌面版只用右手。</summary>
        public const HandSide Hand = HandSide.Right;

        public static void Map(DesktopKeys keys, IInteractable aimed, InteractionRouter state, List<Intent> output)
        {
            if (keys.Release && state.HeldIn(Hand) != null) output.Add(Intent.Release(Hand));
            if (keys.Wave) output.Add(Intent.Gesture(Hand, GestureKind.Wave, aimed));
            if (keys.Primary)
            {
                Intent? primary = ResolvePrimary(aimed, state);
                if (primary.HasValue) output.Add(primary.Value);
            }
        }

        /// <summary>主要動作鍵（E）在目前情況下代表的意圖；null 代表按了也不做事。</summary>
        public static Intent? ResolvePrimary(IInteractable aimed, InteractionRouter state)
        {
            IGrabbable held = state.HeldIn(Hand);

            // R13：對角色只可能是遞東西，絕不會變成抓或按
            if (aimed is ICharacterTarget)
                return held != null && aimed is IOfferRecipient ? Intent.Offer(Hand, aimed) : (Intent?)null;

            if (held != null)
            {
                if (aimed is IOfferRecipient) return Intent.Offer(Hand, aimed);
                // 用手上的工具對它做事（例如拿著沖煮把手敲敲渣桶）；工具留在手上
                if (aimed is IToolTarget) return Intent.Use(Hand, aimed);
                if (aimed is ISeat && !state.IsSeated) return Intent.Sit(aimed);
                return null;
            }

            if (aimed is ISeat && !state.IsSeated) return Intent.Sit(aimed);
            if (aimed is IGrabbable) return Intent.Grab(Hand, aimed);
            if (aimed is IPressable) return Intent.Press(Hand, aimed);
            if (aimed == null && state.IsSeated) return Intent.Stand();
            return null;
        }

        /// <summary>
        /// 按下滑鼠左鍵（M5 第五批的「按住＝握住」）：手是空的、準心對著固定的機構（撥桿、拉霸、刻度盤）→ 握住它。
        /// 其他情況不產生意圖（拿著工具時，左鍵是「用」，直接交給工具，見 DesktopInput）。
        /// </summary>
        public static Intent? ResolveUseDown(IInteractable aimed, InteractionRouter state)
        {
            if (state.HeldIn(Hand) != null || aimed is ICharacterTarget) return null;
            return aimed is IHandDriven driven && driven.LocksLook ? Intent.Grab(Hand, aimed) : (Intent?)null;
        }

        /// <summary>放開滑鼠左鍵：剛才是用左鍵握住的固定機構 → 放開。</summary>
        public static Intent? ResolveUseUp(InteractionRouter state, bool grabbedByHolding)
        {
            if (!grabbedByHolding) return null;
            return state.HeldIn(Hand) is IHandDriven driven && driven.LocksLook ? Intent.Release(Hand) : (Intent?)null;
        }

        /// <summary>畫面提示，例如「[E] 抓住 吊環」「[F] 放開」。沒有可做的事時回傳空字串。</summary>
        public static string PromptFor(IInteractable aimed, InteractionRouter state)
        {
            string text = string.Empty;
            IGrabbable held = state.HeldIn(Hand);
            // 握著固定的機構：只顯示怎麼操作它
            if (held is IHandDriven fixedMechanism && fixedMechanism.LocksLook)
                return fixedMechanism.PointerHint + "    [F] 放開";
            Intent? primary = ResolvePrimary(aimed, state);
            if (primary.HasValue)
            {
                // 對方現在不收這個東西時，直接說原因，不顯示按了也沒用的「[E] 遞給」
                if (primary.Value.Kind == IntentKind.Offer && aimed is IOfferRecipient recipient)
                    text = recipient.CanReceive(held, out string reason) ? "[E] 放到 " + aimed.InteractableName : reason;
                else if (primary.Value.Kind == IntentKind.Use && aimed is IToolTarget target)
                    text = target.CanUse(held, out string why) ? "[E] " + target.UseVerb(held) : why ?? string.Empty;
                else if (primary.Value.Kind == IntentKind.Grab && aimed is IHandDriven mechanism && mechanism.LocksLook)
                    text = "[按住左鍵] 握住 " + aimed.InteractableName;
                else
                    text = "[E] " + primary.Value;
                // 對角色遞東西維持原本的說法
                if (primary.Value.Kind == IntentKind.Offer && aimed is ICharacterTarget && aimed is IOfferRecipient who && who.CanReceive(held, out _))
                    text = "[E] " + primary.Value;
            }
            if (held is IHandDriven tool && tool.PointerHint.Length > 0) text += (text.Length > 0 ? "    " : string.Empty) + tool.PointerHint;
            if (held != null) text += (text.Length > 0 ? "    " : string.Empty) + "[F] 放開";
            return text;
        }
    }
}
