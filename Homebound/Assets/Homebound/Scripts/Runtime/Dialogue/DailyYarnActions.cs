using UnityEngine;
using Yarn.Unity;
using Homebound.Core;
using Homebound.Runtime.Commute;

namespace Homebound.Runtime.Dialogue
{
    /// <summary>
    /// 第八批 W4-A（daily）的對話函式和指令。和 <see cref="HomeboundYarnActions"/>、<see cref="StoryYarnActions"/>、<see cref="FlowYarnActions"/> 一樣只負責「讓 Yarn 認得」：
    /// 實際做的事在通勤流程（<see cref="CommuteLoop"/>，CommuteLoop.Daily.cs）和 Core（StoryState、DailyLife）。
    /// <para><b>沒有進行中的對話、沒有資料時，函式回傳預設值、指令什麼都不做，都不出聲</b>（不記警告）。</para>
    /// <list type="bullet">
    /// <item>寫對話用的一般函式（BRIEF 第 6 節第 5 點，lines 寫對話時缺的）：<c>day()</c>、<c>week()</c>、<c>weekday()</c>、<c>days_since_date()</c>、
    /// <c>last_date_venue()</c>、<c>unforgettable_count()</c>、<c>she_treated()</c>、<c>last_topic_category()</c>。</item>
    /// <item>日常用的：買一罐給她、小事件的加分（數字在 StoryRules，照每天的上限）、回她晚上的訊息、隔天她接的那一句、下雨的傘在誰手上。</item>
    /// </list>
    /// 錢、知道幾件事都不會改變她對任何同意請求的回答（R4、R9）：它們只決定選項出不出現、她說什麼台詞。
    /// </summary>
    public static class DailyYarnActions
    {
        /// <summary>沒約過會時 <c>days_since_date()</c> 的值。</summary>
        public const int NoDateYet = 999;

        static DialogueBridge Bridge => DialogueBridge.Current;

        // ---- 一般的函式（BRIEF 第 6 節第 5 點）----

        /// <summary><c>day()</c>：第幾天（從 1 算；這個事件的日子——末班車過了午夜還是出發那天）。沒有對話時是 0。</summary>
        [YarnFunction("day")]
        public static int Day() => Bridge != null ? Bridge.Session.Day + 1 : 0;

        /// <summary><c>week()</c>：第幾週（從 1 算）。沒有對話時是 0。</summary>
        [YarnFunction("week")]
        public static int Week() => Bridge != null ? StoryState.WeekOf(Bridge.Session.Day) : 0;

        /// <summary><c>weekday()</c>：星期幾（1 星期一 … 7 星期日）。沒有對話時是 0。</summary>
        [YarnFunction("weekday")]
        public static int Weekday() => Bridge != null ? (int)GameClock.WeekdayOf(Bridge.Session.Day) + 1 : 0;

        /// <summary><c>days_since_date()</c>：離上一次約會（已經結束的那一次）幾天；今天約會過是 0；沒約過是 999。</summary>
        [YarnFunction("days_since_date")]
        public static int DaysSinceDate()
        {
            if (Bridge == null) return NoDateYet;
            int today = Bridge.Session.Day;
            int last = -1;
            foreach (DateRecord d in Bridge.Session.Story.Dates)
                if (d.day <= today && d.day > last) last = d.day;
            return last < 0 ? NoDateYet : today - last;
        }

        /// <summary><c>last_date_venue()</c>：上一次約會（已經結束的那一次）的去處 id；沒有是空字串。</summary>
        [YarnFunction("last_date_venue")]
        public static string LastDateVenue()
        {
            if (Bridge == null) return string.Empty;
            int today = Bridge.Session.Day;
            DateRecord last = null;
            foreach (DateRecord d in Bridge.Session.Story.Dates)
                if (d.day <= today && (last == null || d.day >= last.day)) last = d;
            return last != null ? last.venue ?? string.Empty : string.Empty;
        }

        /// <summary><c>unforgettable_count()</c>：難忘的回憶有幾筆。</summary>
        [YarnFunction("unforgettable_count")]
        public static int UnforgettableCount() => Bridge != null ? Bridge.Session.Story.CountMemories(MemoryKind.Unforgettable) : 0;

        /// <summary><c>she_treated()</c>：這次約會是不是她請客（錢不夠付去處的錢）。沒有在約會是 false。</summary>
        [YarnFunction("she_treated")]
        public static bool SheTreated() => Bridge != null && Bridge.Session.Story.CurrentDate != null && Bridge.Session.Story.CurrentDate.SheTreated;

        /// <summary><c>last_topic_category()</c>：這次相遇剛聊的話題是哪一類的事（Like、Dislike、Daily、Past、Wish、AboutYou）；沒聊是空字串。</summary>
        [YarnFunction("last_topic_category")]
        public static string LastTopicCategory() => Bridge != null ? Bridge.LastTopicCategory : string.Empty;

        // ---- 日常：請她喝一罐 ----

        /// <summary><c>&lt;&lt;buy_drink "cocoa"&gt;&gt;</c>：買一罐拿給她（cocoa、sweet_coffee、tea、water）。只在這個事件裡她答應了 offer_drink 之後才買得了（R4）。</summary>
        [YarnCommand("buy_drink")]
        public static void BuyDrink(string drinkId)
        {
            if (Bridge == null || CommuteLoop.Current == null) return;
            CommuteLoop.Current.BuyDrink(Bridge, drinkId);
        }

        /// <summary><c>drink_price()</c>：販賣機一罐多少錢（StoryRules.drinkPrice）。</summary>
        [YarnFunction("drink_price")]
        public static int DrinkPrice() => Bridge != null ? Bridge.Session.Story.Rules.drinkPrice : new StoryRules().drinkPrice;

        /// <summary><c>drink_today()</c>：今天請她喝的那一罐（id）；沒有是空字串。</summary>
        [YarnFunction("drink_today")]
        public static string DrinkToday() => CommuteLoop.Current != null ? CommuteLoop.Current.DrinkToday : string.Empty;

        // ---- 日常：小事件 ----

        /// <summary>
        /// <c>&lt;&lt;daily_bonus "wake"&gt;&gt;</c>：小事件的加分（wake 叫醒她、quiet 安靜陪她、delay 誤點時聊幾句、umbrella 共撐一把傘）。
        /// 數字在 StoryRules，一天的合計有上限；不碰好感。
        /// </summary>
        [YarnCommand("daily_bonus")]
        public static void DailyBonus(string kind)
        {
            if (Bridge == null || CommuteLoop.Current == null) return;
            CommuteLoop.Current.DailyBonusFromDialogue(Bridge, kind);
        }

        /// <summary><c>&lt;&lt;bad_day_choice "talk"&gt;&gt;</c>：她今天很糟的時候你選了什麼（talk 聊別的、asked 問怎麼了）；她晚上的訊息照這個。不加任何數值。</summary>
        [YarnCommand("bad_day_choice")]
        public static void BadDayChoice(string choice)
        {
            if (Bridge == null || CommuteLoop.Current == null) return;
            CommuteLoop.Current.BadDayChoice(choice);
        }

        /// <summary><c>she_has_umbrella()</c>：今天下雨，傘在她手上（你沒帶）。</summary>
        [YarnFunction("she_has_umbrella")]
        public static bool SheHasUmbrella() => CommuteLoop.Current != null && CommuteLoop.Current.Daily != null && CommuteLoop.Current.Daily.SheHasUmbrella;

        /// <summary><c>observed_today()</c>：今天注意到的那件她的事（facts 的 id；沒有、或本來就知道的是空字串）。</summary>
        [YarnFunction("observed_today")]
        public static string ObservedToday() => CommuteLoop.Current != null && CommuteLoop.Current.Daily != null ? CommuteLoop.Current.Daily.ObservedFact : string.Empty;

        /// <summary><c>day_variant("purpose", 3)</c>：同一種台詞有好幾種寫法時挑哪一種（0 到 n−1；照存檔種子和日子，同一天一樣，讀檔之後也一樣）。</summary>
        [YarnFunction("day_variant")]
        public static int DayVariant(string purpose, int count)
        {
            if (Bridge == null || count <= 1) return 0;
            return DailyLife.Variant(SeedOrZero(), Bridge.Session.Day, purpose ?? string.Empty, count);
        }

        static int SeedOrZero()
        {
            GameRoot root = Object.FindAnyObjectByType<GameRoot>();
            return root != null && root.State != null ? root.State.Seed : 0;
        }

        // ---- 日常：她晚上的訊息、你的回覆、隔天她接的那一句 ----

        /// <summary><c>night_kind()</c>：你要回的那一則訊息是哪一種（DailyTexts.NightKinds）；沒有是空字串。</summary>
        [YarnFunction("night_kind")]
        public static string NightKind() => Bridge != null ? Bridge.Session.Story.NightMessageKind : string.Empty;

        /// <summary><c>night_text()</c>：你要回的那一則訊息的文字。</summary>
        [YarnFunction("night_text")]
        public static string NightText()
        {
            if (Bridge == null) return string.Empty;
            GameRoot root = Object.FindAnyObjectByType<GameRoot>();
            if (root == null || root.State == null) return string.Empty;
            int day = Bridge.Session.Story.NightMessageDay;
            string text = string.Empty;
            foreach (PhoneMessage m in root.State.Phone.Messages)
                if (m.day == day && m.from == CharacterIds.Heroine) text = m.text;
            return text;
        }

        /// <summary><c>&lt;&lt;daily_reply "warm"&gt;&gt;</c>：你回了她的訊息（回的那一種；隔天她接的那一句照這個）。不加任何數值。</summary>
        [YarnCommand("daily_reply")]
        public static void DailyReply(string replyId)
        {
            if (Bridge == null) return;
            Bridge.Session.Story.Reply(Bridge.Session.Day, replyId);
        }

        /// <summary><c>followup_pending()</c>：她要不要接一句你昨晚回的訊息（遇到她的時候）。</summary>
        [YarnFunction("followup_pending")]
        public static bool FollowupPending() => Bridge != null && Bridge.Session.Story.FollowupPending(Bridge.Session.Day);

        /// <summary><c>followup_kind()</c>：你回的那一則訊息是哪一種。</summary>
        [YarnFunction("followup_kind")]
        public static string FollowupKind() => Bridge != null ? Bridge.Session.Story.ReplyKind : string.Empty;

        /// <summary><c>followup_reply()</c>：你回了哪一種（warm、sticker、tease、short）。</summary>
        [YarnFunction("followup_reply")]
        public static string FollowupReply() => Bridge != null ? Bridge.Session.Story.ReplyId : string.Empty;

        /// <summary><c>&lt;&lt;followup_heard&gt;&gt;</c>：她接過那一句了（不會再提）。</summary>
        [YarnCommand("followup_heard")]
        public static void FollowupHeard()
        {
            if (Bridge == null) return;
            Bridge.Session.Story.MarkFollowupHeard();
            if (CommuteLoop.Current != null && CommuteLoop.Current.Daily != null) CommuteLoop.Current.Daily.FollowupHeard = true;
        }
    }
}
