using System.Collections.Generic;
using Homebound.Core;

namespace Homebound.Runtime.Commute
{
    /// <summary>
    /// 日常的小事（第八批 W4-A daily）畫面上的旁白、提示、她晚上的訊息（都是草稿，可以改寫；她說的長一點的台詞在 Dialogue/Daily/Daily.yarn）。
    /// 寫法照小傳：她有禮貌、句子短；不出現她和玩家的名字；稱呼一律「你」。<b>她睡著的時候，旁白只說「她睡著了」，不寫任何和她的外表有關的事</b>（R8）。
    /// </summary>
    public static class DailyTexts
    {
        // ---- 她在做的小事：第一次注意到（知道一件事）／已經知道（只是今天又看到）----

        /// <summary>注意到她在做的那件小事時，畫面下方的那一句旁白（第一次：之後筆記本會多一行）。</summary>
        public static string HabitLine(string factId)
        {
            switch (factId)
            {
                case "likes_hot_cocoa": return "她兩隻手捧著一罐熱可可，喝得很慢，像捨不得喝完。";
                case "sensitive_to_cold": return "她把手縮進袖子裡搓了兩下，又對著手心呵了一口氣。明明還沒有那麼冷。";
                case "shark_keychain": return "她拿出鑰匙看了一眼。鑰匙圈是一隻褪了色的小鯊魚，看得出來掛了很多年。";
                case "wants_jelly_exhibit": return "她一直看著那張水母的海報。";
                case "wants_dusk_film": return "她站在一張電影海報前面。整張都是傍晚的顏色。她看了很久。";
                case "wants_matching_scarf": return "她看著冬裝廣告上那條芥末黃的圍巾。和她說過的那件毛衣，是同一個顏色。";
                case "likes_window_seat": return "每到一站，她都會先看一眼窗外的站名，才放心地把視線移開。";
                case "likes_lit_windows": return "她看著窗外一格一格亮著的窗。經過一扇黃色的窗時，她小聲說了一句「咖哩」。";
                case "counts_stations": return "她看著門上的路線圖，嘴唇輕輕在動。每過一站，就像在心裡記下一筆。";
                case DailyLife.BookFact: return "她在看一本文庫本。封面是一塊一塊的色塊，看不出是什麼書。看兩三頁，就抬頭看一下窗外。";
                default: return string.Empty;
            }
        }

        /// <summary>那件事已經知道了、今天又看到她在做（不會再知道新的事，只是今天不一樣）。</summary>
        public static string HabitAgainLine(string factId)
        {
            switch (factId)
            {
                case "likes_hot_cocoa": return "她今天也捧著一罐熱可可。";
                case "sensitive_to_cold": return "她又在搓手了。手大概又是冰的。";
                case "shark_keychain": return "她又拿出了那串掛著小鯊魚的鑰匙。";
                case "wants_jelly_exhibit": return "她又在看那張水母的海報了。";
                case "wants_dusk_film": return "她又站到那張傍晚顏色的海報前面了。";
                case "wants_matching_scarf": return "她又在看那條芥末黃的圍巾。";
                case "likes_window_seat": return "她今天也在看窗外的站名。";
                case "likes_lit_windows": return "她在看窗外亮著的窗。今天大概也在猜晚餐。";
                case "counts_stations": return "她又在數站了。數到七，今天就撐過去了。";
                case DailyLife.BookFact: return "她今天也在看那本文庫本。";
                default: return string.Empty;
            }
        }

        /// <summary>你看著她，她注意到了：看回來、點個頭；熟了之後說一句（照階段）。</summary>
        public static string NoticedYou(RelationshipStage stage, int variant)
        {
            if (stage <= RelationshipStage.Acquaintance) return "（她注意到你在看，輕輕點了點頭。）";
            if (stage == RelationshipStage.Chatting) return "（她發現你在看，有點不好意思地笑了一下。）";
            string[] lines = stage >= RelationshipStage.Dating
                ? new[] { "她：……被你看到了。", "她：你在看什麼？……我嗎？", "她：不要一直看啦。……騙你的。" }
                : new[] { "她：……被你看到了。", "她：嗯？怎麼了？", "她：你今天也很準時呢。" };
            return lines[((variant % lines.Length) + lines.Length) % lines.Length];
        }

        // ---- 請她喝一罐 ----

        public const string VendingNotHere = "（自動販賣機。她不在月台上，今天就不用了。）";
        public const string VendingNotYet = "（你看了看自動販賣機。……還不太熟，突然請她喝東西，有點奇怪。）";
        public const string VendingDoneToday = "（今天已經請她喝過了。）";
        public const string VendingSheHasOne = "（她手上已經捧著一罐了。今天就不用了。）";
        public static string VendingCannotAfford(int price, int money) => $"（錢包裡只剩 {CommuteLoop.Yen(money)}，買不起一罐 {CommuteLoop.Yen(price)} 的飲料。）";
        public const string VendingBusy = "（現在不是時候。）";

        /// <summary>四種飲料的名稱（販賣機的按鈕旁邊是飲料的顏色和抽象的圖形，沒有字）。</summary>
        public static string DrinkName(string drinkId)
        {
            switch (drinkId)
            {
                case DailyDrinks.Cocoa: return "熱可可";
                case DailyDrinks.SweetCoffee: return "甜的罐裝咖啡";
                case DailyDrinks.Tea: return "熱茶";
                case DailyDrinks.Water: return "水";
                default: return drinkId ?? string.Empty;
            }
        }

        // ---- 三個小事件、下雨 ----

        /// <summary>她睡著了（R8：只說這一句，不寫她的樣子）。</summary>
        public const string DozeStarts = "她睡著了。這一趟，就讓她休息吧。";
        /// <summary>準心對著睡著的她：不能找她聊天。</summary>
        public const string DozePrompt = "她睡著了";
        public const string DelayAnnounce = "月台的廣播：列車因為前一站的訊號檢查，大約晚五分鐘進站。";
        public const string DelayAlone = "（你一個人看著電子看板。時間跳了一下：晚五分鐘。）";
        public const string RainOnTrain = "窗外下起了雨。雨滴斜斜地打在車窗上。";
        public const string RainHomePlatform = "外面在下雨。雨打在月台的屋頂上。";
        public const string RainStreetAlone = "雨還在下。你撐開傘，一個人走回家。";
        public const string UmbrellaJunction = "雨還在下。你們撐著一把傘，走到了路口。";
        public static string TrainChatHint => "她在車上：走到她旁邊，對著她按 E 可以找她聊天。";

        // ---- 她晚上的訊息（日常的那一天；朋友以上）----

        /// <summary>她晚上的訊息的種類（回覆的選項、隔天她接的那一句照這個）。</summary>
        public static class NightKinds
        {
            public const string Contacts = "contacts";
            public const string FirstDate = "first_date";
            public const string Date = "date";
            public const string InviteRefused = "invite_refused";
            public const string ConfessYes = "confess_yes";
            public const string ConfessNotYet = "confess_not_yet";
            public const string Visit = "visit";
            public const string SaturdayAgreed = "saturday_agreed";
            public const string SaturdayNoShow = "saturday_no_show";
            public const string DrinkCocoa = "drink_cocoa";
            public const string DrinkOther = "drink_other";
            public const string Woke = "woke";
            public const string BadDayQuiet = "bad_day_quiet";
            public const string BadDayTalk = "bad_day_talk";
            public const string BadDayAsked = "bad_day_asked";
            public const string Delay = "delay";
            public const string UmbrellaYours = "umbrella_yours";
            public const string UmbrellaHers = "umbrella_hers";
            public const string Plain = "plain";
        }

        /// <summary>日常的那一天晚上她傳的訊息（照今天發生的小事）；沒有是 null。</summary>
        public static string NightMessage(string kind, int day, RelationshipStage stage)
        {
            switch (kind)
            {
                case NightKinds.DrinkCocoa: return Pick(day, "今天的熱可可，謝謝你。……喝到最後一口都還是熱的。", "熱可可，謝謝。回家的路上，手一直是暖的。");
                case NightKinds.DrinkOther: return Pick(day, "今天謝謝你請我喝。下次換我請你，說好了喔。", "今天的飲料，謝謝。……下次我請。");
                case NightKinds.Woke: return Pick(day, "今天謝謝你叫我。差一點就坐到終點站了。……好丟臉。", "今天的事，可以忘掉嗎。……不過，謝謝你叫我。");
                case NightKinds.BadDayQuiet: return "今天謝謝你。……什麼都沒問，陪我站在那裡。";
                case NightKinds.BadDayTalk: return "今天謝謝你陪我說那些有的沒的。回到家，好像沒那麼糟了。";
                case NightKinds.BadDayAsked: return "今天跟你說了那些，抱歉。……說出來之後，好像輕一點了。";
                case NightKinds.Delay: return Pick(day, "今天誤點的那五分鐘，其實還不錯。", "今天的電車晚了五分鐘。……可是我不討厭。");
                case NightKinds.UmbrellaYours: return "到家了。今天謝謝你的傘。……你那邊的肩膀，濕掉了吧。";
                case NightKinds.UmbrellaHers: return "到家了嗎？今天兩個人撐一把傘，有點擠。……可是很好玩。";
                case NightKinds.Plain: return PlainMessage(day, stage);
                default: return null;
            }
        }

        /// <summary>什麼特別的事都沒有的晚上：她傳來的一則短訊息（照階段）。</summary>
        static string PlainMessage(int day, RelationshipStage stage)
        {
            if (stage >= RelationshipStage.Dating)
                return Pick(day,
                    "到家了。……今天也是在你旁邊下車。",
                    "現在在看別人沖咖啡的影片。你也早點睡。",
                    "巷口的「課長」今天又在審核我。晚安。",
                    "明天也是那一班嗎？……我只是問問。");
            return Pick(day,
                "到家了。今天的晚餐，又是便利商店。",
                "今天的月亮好圓。……就這樣，沒事。",
                "今天在車上，那個看報紙的大叔不在。有點寂寞。",
                "今天辛苦了。晚安。");
        }

        static string Pick(int day, params string[] variants) => variants[((day % variants.Length) + variants.Length) % variants.Length];

        // ---- 手機：回她的訊息 ----

        public const string ReplyKeyLine = "[R] 回她昨晚的訊息";
        public static string CannotReply(string why) => $"（回訊息：{why}）";
    }

    /// <summary>販賣機的四種飲料（id 給對話和測試用）。</summary>
    public static class DailyDrinks
    {
        public const string Cocoa = "cocoa";
        public const string SweetCoffee = "sweet_coffee";
        public const string Tea = "tea";
        public const string Water = "water";
        public static readonly IReadOnlyList<string> All = new[] { Cocoa, SweetCoffee, Tea, Water };

        public static bool Is(string drinkId)
        {
            foreach (string d in All)
                if (d == drinkId) return true;
            return false;
        }
    }
}
