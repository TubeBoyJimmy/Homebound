using System.Collections.Generic;
using Homebound.Interaction;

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
                if (aimed is ISeat && !state.IsSeated) return Intent.Sit(aimed);
                return null;
            }

            if (aimed is ISeat && !state.IsSeated) return Intent.Sit(aimed);
            if (aimed is IGrabbable) return Intent.Grab(Hand, aimed);
            if (aimed is IPressable) return Intent.Press(Hand, aimed);
            if (aimed == null && state.IsSeated) return Intent.Stand();
            return null;
        }

        /// <summary>畫面提示，例如「[E] 抓住 吊環」「[F] 放開」。沒有可做的事時回傳空字串。</summary>
        public static string PromptFor(IInteractable aimed, InteractionRouter state)
        {
            string text = string.Empty;
            Intent? primary = ResolvePrimary(aimed, state);
            if (primary.HasValue)
            {
                // 對方現在不收這個東西時，直接說原因，不顯示按了也沒用的「[E] 遞給」
                if (primary.Value.Kind == IntentKind.Offer && aimed is IOfferRecipient recipient
                    && !recipient.CanReceive(state.HeldIn(Hand), out string reason))
                    text = reason;
                else
                    text = "[E] " + primary.Value;
            }
            if (state.HeldIn(Hand) != null) text += (text.Length > 0 ? "    " : string.Empty) + "[F] 放開";
            return text;
        }
    }
}
