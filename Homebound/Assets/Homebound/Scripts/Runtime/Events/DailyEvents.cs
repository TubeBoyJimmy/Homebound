using Homebound.Core;

namespace Homebound.Runtime.Events
{
    /// <summary>
    /// 日常的小事件（第八批 W4-A daily）：事件的定義寫在程式裡（不在內容清單、不照事件導演的機率），由通勤流程在對的時候開始
    /// （「今天」的骰子照種子和日期固定，在 Core 的 DailyLife）。台詞在 Dialogue/Daily/Daily.yarn。
    /// 全部只有對話：<b>沒有接觸</b>（R13）、<b>沒有任何「被看到」的判斷</b>（R15：其他人只是背景）；加分都很小、有每天的上限（StoryRules）。
    /// 只有「她的事」有資料時才會發生（沒有資料時通勤流程根本不會開始它們）。
    /// </summary>
    public static class DailyEvents
    {
        public const string DrinkId = "E24_daily_drink";
        public const string DozeId = "E25_daily_doze";
        public const string BadDayId = "E26_daily_bad_day";
        public const string DelayId = "E27_daily_delay";
        public const string ReplyId = "E28_daily_reply";
        public const string UmbrellaId = "E29_daily_umbrella";
        public const string UmbrellaWalkId = "E30_daily_umbrella_walk";

        /// <summary>這個事件是不是日常的小事件。</summary>
        public static bool IsDaily(string eventId) => eventId != null && eventId.StartsWith("E2", System.StringComparison.Ordinal) && eventId.Contains("_daily_");

        /// <summary>在月台、車上、街上（公共地點）她在場的一段對話。</summary>
        public static EventDefinition WithHer(string id, RelationshipStage minimumStage = RelationshipStage.Recognized) => new EventDefinition
        {
            id = id,
            characterId = CharacterIds.Heroine,
            requiredPrivacy = PrivacyRequirement.PublicOnly,
            requiresCharacterPresent = true,
            minimumStage = minimumStage,
        };
    }

    /// <summary>
    /// 請她喝一罐（月台的自動販賣機）：先問她「要不要喝點什麼？」（同意請求 offer_drink：她可以婉拒——心情好的時候她會說「今天換我請你」），
    /// 她答應之後選一罐（知道她喜歡熱可可而且買對了＝用上那件事；買了別的她照樣道謝，然後你就知道她喜歡什麼）、付錢、拿給她。一天一次。
    /// 錢只動好感（用上她的事的那一點），不碰信任、戒心，也不改變她對任何請求的回答（R4、R9）。
    /// 兩個檢查：遞東西是 R13 的白名單（不是碰她）；沒有旁觀者玩法。
    /// </summary>
    public sealed class DailyDrinkEvent : DialogueEvent
    {
        public const string Node = "Daily_Drink";
        protected override string StartNode => Node;
        public static EventDefinition Definition => DailyEvents.WithHer(DailyEvents.DrinkId, RelationshipStage.Acquaintance);
    }

    /// <summary>
    /// 她睡著了：快到住家站時，你可以輕聲叫她（「到了喔」）——她醒來、有點不好意思地道謝（信任 +1，有每天的上限）；
    /// 你不叫，她自己在關門前驚醒（沒有懲罰）。<b>R8</b>：她睡著的時候同意閘門關閉（這個事件一開始她的狀態是「睡著」，叫醒她之後才是醒著），
    /// 這一段沒有任何詢問；整趟車都不能找她聊天、不會有別的事件；旁白不寫她的樣子。完全沒有接觸（不拍肩、不碰她）。
    /// </summary>
    public sealed class DailyDozeEvent : DialogueEvent
    {
        public const string Node = "Daily_Doze";
        protected override string StartNode => Node;
        public static EventDefinition Definition => DailyEvents.WithHer(DailyEvents.DozeId);

        protected override void OnBegin()
        {
            Session.CharacterCondition = ParticipantCondition.Asleep;
            base.OnBegin();
        }

        protected override bool OnDialogueAction(string name)
        {
            if (name != "she_wakes") return false;
            Session.CharacterCondition = ParticipantCondition.Awake;
            Commute.CommuteLoop.Current?.SheWokeUp();
            return true;
        }
    }

    /// <summary>
    /// 她今天很糟（月台、她壓力大的日子）：她站得比平常遠一點、沒有看手機。你可以安靜地站在旁邊陪她等車（常常是最好的那一個）／
    /// 聊點別的（隨便聊聊）／問怎麼了（她可能說不想講——那不是拒絕你；熟了之後她會說一點）。這一天月台巧遇不再另外發生。
    /// </summary>
    public sealed class DailyBadDayEvent : DialogueEvent
    {
        public const string Node = "Daily_BadDay";
        protected override string StartNode => Node;
        public static EventDefinition Definition => DailyEvents.WithHer(DailyEvents.BadDayId, RelationshipStage.Acquaintance);
    }

    /// <summary>列車誤點（每兩週一次左右）：多出來的五分鐘，她在的話多一段只有誤點時才有的閒聊（照階段）。</summary>
    public sealed class DailyDelayEvent : DialogueEvent
    {
        public const string Node = "Daily_Delay";
        protected override string StartNode => Node;
        public static EventDefinition Definition => DailyEvents.WithHer(DailyEvents.DelayId);
    }

    /// <summary>
    /// 回她晚上的訊息（交換聯絡方式之後；手機的訊息頁）：兩三個照那則訊息寫的回覆，一天一次，不加任何數值（這是日常，不是刷分）。
    /// 回了之後，隔天遇到她時她會接一句（Daily_Followup）。她不在場（訊息），所以不需要她在這個地點。
    /// </summary>
    public sealed class DailyReplyEvent : DialogueEvent
    {
        public const string Node = "Daily_Reply";
        protected override string StartNode => Node;
        public static EventDefinition Definition => new EventDefinition
        {
            id = DailyEvents.ReplyId,
            characterId = CharacterIds.Heroine,
            requiredPrivacy = PrivacyRequirement.Any,
            requiresCharacterPresent = false,
            minimumStage = RelationshipStage.Friends,
        };
    }

    /// <summary>
    /// 下雨（每兩週一兩天）：住家站的車門打開時外面在下雨。你有傘、她沒有時，你可以問「要不要一起撐？」（同意請求 share_umbrella：她可以婉拒，
    /// 說跑一下就到了）；她有傘、你沒有時，由她問、你回答（R5）。她答應就是同行（到路口為止）：一起下車、出站，淡出淡入走到路口（Daily_UmbrellaWalk）。
    /// </summary>
    public sealed class DailyUmbrellaEvent : DialogueEvent
    {
        public const string Node = "Daily_Umbrella";
        protected override string StartNode => Node;
        public static EventDefinition Definition => DailyEvents.WithHer(DailyEvents.UmbrellaId, RelationshipStage.Chatting);
    }

    /// <summary>共撐一把傘走到路口：一段只有雨天才有的對話，留下回憶 shared_umbrella。並肩的距離照 R13，不碰到（旁白也這樣寫）。</summary>
    public sealed class DailyUmbrellaWalkEvent : DialogueEvent
    {
        public const string Node = "Daily_UmbrellaWalk";
        protected override string StartNode => Node;
        public static EventDefinition Definition => DailyEvents.WithHer(DailyEvents.UmbrellaWalkId, RelationshipStage.Chatting);
    }
}
