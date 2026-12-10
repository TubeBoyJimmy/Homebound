using System.Collections.Generic;
using Homebound.Core;

namespace Homebound.Runtime.Commute
{
    /// <summary>
    /// 第八批第三波（flow）畫面上的提示、選單、手機訊息、當天總結的句子（都是草稿，可以改寫；她說的台詞在 Dialogue/Flow/*.yarn）。
    /// 寫法：完整的句子，寫清楚「現在可以做什麼、為什麼不能」；金額用 <see cref="CommuteLoop.Yen"/>。
    /// </summary>
    public static class FlowTexts
    {
        static string Yen(int amount) => CommuteLoop.Yen(amount);

        // ---- 星期六的選單 ----

        public static string SaturdayPrompt(int day, int money, string plannedVenue)
        {
            string head = $"第 {day + 1} 天（第 {StoryState.WeekOf(day)} 週星期六）：今天要做什麼？（數字鍵選擇；錢包 {Yen(money)}）";
            return string.IsNullOrEmpty(plannedVenue) ? head : head + $"——今天和她約好了去{plannedVenue}。";
        }

        public static string OutingLabel(string venue, int cost) => $"和她出門：去{venue}（{CostText(cost)}）";
        public const string ShopThenOutingLabel = "先去百貨，再去找她（買一樣東西帶去）";
        public static string ShiftLabel(int perCup, int bonus) => $"去站前的咖啡廳打工（一杯 {Yen(perCup)}，做得很好另外 +{Yen(bonus)}）";
        public const string ShopAloneLabel = "一個人去百貨逛逛";
        public const string RestLabel = "在家休息（直接到星期一）";

        public static string NoShowConfirm(string venue) => $"今天和她約好了去{venue}。不去的話，她會在車站等不到你，這個約也就取消了。";
        public const string NoShowBack = "還是去找她";
        public const string NoShowAnyway = "不去了";

        public static string CostText(int cost) => cost > 0 ? $"兩個人 {Yen(cost)}" : "不用花錢";

        /// <summary>手機、選班次的畫面、當天總結上的那一行：星期六的約。</summary>
        public static string PlanLine(int saturday, string venue) => $"星期六（第 {saturday + 1} 天）：和她去{venue}";

        /// <summary>她在躲你、或已經不搭這條線時，星期六的約取消（她傳來的訊息）。</summary>
        public const string PlanCancelledByHer = "抱歉，這個星期六……還是先不要好了。";

        // ---- 星期六：打工 ----

        public static string ShiftIntro(int max, int perCup, int bonus) =>
            $"今天在站前的咖啡廳打工：單夾上出現點單時，做好一杯放到出杯的位置。最多 {max} 張點單；想收工時按吧台上的鈴。（一杯 {Yen(perCup)}，做得很好另外 +{Yen(bonus)}）";
        public static string ShiftDone(int cups, int great, int pay) =>
            cups == 0 ? "收工了。今天一杯都沒有出，所以沒有薪水。到門口對準出口按 E 離開。"
                : $"收工了：出了 {cups} 杯（很好的 {great} 杯），賺了 {Yen(pay)}。到門口對準出口按 E 離開。";
        public static string ShiftFull(int max) => $"{max} 張點單都做完了：今天的打工到這裡。";
        public const string ShiftStillWorking = "還在打工：要收工的話，按吧台檯面上的鈴。";

        // ---- 百貨（買東西）----

        public const string StoreIntroAlone = "百貨的禮品樓層：禮品區、書店角、甜點櫃前面各有一圈發亮的圓圈，對準按 E 看看賣什麼。逛完從入口離開。";
        public const string StoreIntroThenHer = "先在百貨挑一樣東西：對準櫃位前發亮的圓圈按 E。挑好了從入口離開，去找她。";
        public static string CounterPrompt(string counter, int money, int bag) =>
            $"{counter}：要買什麼？（錢包 {Yen(money)}，包包裡 {bag} 樣）";
        public static string ItemLabel(string name, int price) => $"{name}　{Yen(price)}";
        public static string ItemShortLabel(string name, int price, int shortBy) => $"{name}　{Yen(price)}（錢不夠，還差 {Yen(shortBy)}）";
        public const string NotBuying = "不買了，再看看";
        /// <summary>櫃位的東西一頁放不下時，翻頁的那一格（page 從 1 算）。</summary>
        public static string MoreItems(int page, int pages) => $"看其他的東西（第 {page}／{pages} 頁）";
        public static string Bought(string name, int price, int bag) => $"買了{name}（{Yen(price)}）。包包裡現在有 {bag} 樣東西，送她的時機在約會的時候。";
        public static string CannotAfford(string name, int shortBy) => $"錢不夠：買{name}還差 {Yen(shortBy)}。";
        public static string NothingHere(string counter) => $"{counter}：現在沒有適合送她的東西。";
        public const string CounterNeedsHer = "這裡要和她一起來才能做。";

        // ---- 下車出站：回家或去百貨 ----

        public const string ExitChoicePrompt = "出站了。直接回家，還是去百貨逛一下？";
        public const string ExitGoHome = "回家";
        public const string ExitGoShopping = "去百貨逛逛（一個人）";

        // ---- 約會的活動點 ----

        public static string ActivityLabel(string name, int cost) => cost > 0 ? $"{name}（{Yen(cost)}）" : name;
        public static string ActivityDoneLabel(string name) => $"{name}（今天做過了）";
        public static string ActivityEnoughLabel(string name) => $"{name}（今天差不多了）";
        public static string CounterLabel(string counter) => $"{counter}：看看賣什麼";
        public static string AlreadyDid(string name) => $"「{name}」今天已經一起做過了。";
        public static string EnoughForToday(int max) => $"今天差不多了：已經一起做了 {max} 件事。可以在這裡多待一下，或回到入口離開。";
        public static string ActivityCannotAfford(string name, int cost, int shortBy) => $"錢不夠：「{name}」要 {Yen(cost)}，還差 {Yen(shortBy)}。";
        public static string ActivityStillOpen(string name) => $"離開之前，也可以一起「{name}」：站起來，走到發亮的圓圈前按 E。";
        public const string ActivityAfterFirst ="還可以再一起做一件事：走到別的圓圈前按 E。想走的話，回到入口對準出口按 E。";
        public const string ActivityAfterLast = "今天一起做了兩件事。可以走了：回到入口，對準出口按 E 離開。";
        public const string ActivityNeedsHer = "這裡要和她一起來才能做。";

        // ---- 當天總結（星期六）----

        public static string SaturdayDoneLine(SaturdaySummary s)
        {
            var parts = new List<string>();
            if (s.Outing) parts.Add($"和她去了{s.Venue}");
            if (s.MissedDate) parts.Add($"沒有去和她約好的{s.Venue}（這個約取消了）");
            if (s.Shift) parts.Add(s.ShiftCups > 0 ? $"在咖啡廳打工：出了 {s.ShiftCups} 杯（很好的 {s.ShiftGreat} 杯），賺了 {Yen(s.ShiftPay)}" : "在咖啡廳打工，但一杯都沒有出");
            if (s.Shopped) parts.Add(s.Bought.Count > 0 ? $"在百貨買了{string.Join("、", s.Bought)}" : "在百貨逛了一圈，什麼都沒買");
            if (s.Rested) parts.Add("在家休息");
            return parts.Count == 0 ? "今天：（沒有出門）" : "今天：" + string.Join("；", parts);
        }

        /// <summary>星期六一天發生的事（當天總結用）。</summary>
        public sealed class SaturdaySummary
        {
            public bool Outing;
            public bool MissedDate;
            public string Venue = string.Empty;
            public bool Shift;
            public int ShiftCups;
            public int ShiftGreat;
            public int ShiftPay;
            public bool Shopped;
            public readonly List<string> Bought = new List<string>();
            public bool Rested;
        }

        // ---- 她晚上的訊息 ----

        /// <summary>星期六約好了你卻沒來（不是懲罰的口氣：她擔心你，然後放下）。</summary>
        public static string NoShowMessage(int day)
        {
            string[] variants =
            {
                "今天在車站等了一下。……是臨時有事嗎？沒關係，下次再約吧。",
                "今天沒等到你。你還好嗎？……下次再說吧。",
                "今天的約，就當作下次再去好了。你也早點休息。",
            };
            return variants[((day % variants.Length) + variants.Length) % variants.Length];
        }

        /// <summary>她答應了這個星期六的那天晚上。</summary>
        public static string SaturdayAgreedMessage(string venue) => $"星期六的{venue}，我很期待。……說好了喔。";

        /// <summary>手機的「包包」那一頁沒有東西時。</summary>
        public const string BagEmpty = "（包包是空的。百貨的禮品樓層有適合送她的東西）";
    }
}
