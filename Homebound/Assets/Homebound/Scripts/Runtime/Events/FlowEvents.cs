using Homebound.Core;
using Homebound.Runtime.Dialogue;

namespace Homebound.Runtime.Events
{
    /// <summary>
    /// 約會時在活動點一起做的一件事（第八批第三波，flow）：通勤流程把兩個人帶到活動點的位置之後開始。
    /// 依序跑：那件事的對話節點（venues.json 的 <c>Act_&lt;去處&gt;_&lt;活動&gt;</c>）→ 話題的一輪（整次約會合計最多兩個話題，
    /// 還有額度時才有）→ 手上有準備的禮物、今天還沒送時，問要不要拿給她（<c>Flow_GiftOffer</c>）。
    /// <list type="bullet">
    /// <item>事件的定義寫在程式裡（<see cref="Definition"/>，不在內容清單）：不會照機率自動發生，只有你在活動點按 E 才有。</item>
    /// <item>做這件事的錢、評分、揭曉在 Core（StoryState.DoActivity／FinishDate）；這裡只跑對話。</item>
    /// </list>
    /// 兩個檢查（DESIGN.md §1.6）：沒有接觸（兩個人各站各的位置，或各坐一個座位；只有對話）；其他人只是背景，沒有任何「被看到」的判斷（R15）。
    /// 只在公共地點（PublicOnly；R17：公共地點只有聊天）。
    /// </summary>
    public sealed class FlowActivityEvent : EventScript
    {
        public const string EventId = "E20_date_activity";
        /// <summary>活動之後聊一輪話題的節點（Dialogue/Flow/Flow.yarn）。</summary>
        public const string TopicNode = "Flow_ActivityTopic";
        /// <summary>問要不要把準備的東西拿給她的節點（Dialogue/Flow/Flow.yarn）。</summary>
        public const string GiftNode = "Flow_GiftOffer";

        public static EventDefinition Definition => new EventDefinition
        {
            id = EventId,
            characterId = CharacterIds.Heroine,
            requiredPrivacy = PrivacyRequirement.PublicOnly,
            requiresCharacterPresent = true,
        };

        /// <summary>這一次要跑的活動節點（開始事件之前由通勤流程設定；節點不在對話專案裡時跳過，只聊話題）。</summary>
        public static string PendingNode { get; set; } = string.Empty;

        /// <summary>這一次做的是哪一件事（活動 id；除錯和測試看）。</summary>
        public string ActivityId { get; private set; } = string.Empty;

        /// <summary>這一次要做的事（開始事件之前由通勤流程設定）。</summary>
        public static string PendingActivity { get; set; } = string.Empty;

        /// <summary>
        /// 這一次只跑活動的節點，後面不接話題和禮物（開始事件之前由通勤流程設定；用一次就清掉）。
        /// 拍貼機分兩段時第一段用：聊到倒數 →（流程真的拍一張）→ 第二段「照片印出來了」，話題和禮物接在第二段後面。
        /// </summary>
        public static bool SkipExtras { get; set; }

        protected override void OnBegin()
        {
            ActivityId = PendingActivity ?? string.Empty;
            string node = PendingNode ?? string.Empty;
            bool skipExtras = SkipExtras;
            PendingNode = string.Empty;
            PendingActivity = string.Empty;
            SkipExtras = false;
            Run(node, skipExtras);
        }

        async void Run(string node, bool skipExtras)
        {
            DialogueHost dialogue = Runner.Dialogue;
            if (node.Length > 0 && dialogue.Project != null && System.Array.IndexOf(dialogue.Project.NodeNames, node) >= 0)
            {
                await RunDialogueAsync(node);
                if (this == null || IsFinished) return;
            }
            if (skipExtras)
            {
                Finish();
                return;
            }
            if (DialogueBridge.DateTopicRoundsLeft(Session.Story) > 0 && Session.Story.Catalog.HasStoryLayer)
            {
                await RunDialogueAsync(TopicNode);
                if (this == null || IsFinished) return;
            }
            if (Session.Story.Inventory.Count > 0 && !GaveGiftToday(Session))
            {
                await RunDialogueAsync(GiftNode);
                if (this == null || IsFinished) return;
            }
            Finish();
        }

        /// <summary>今天有沒有把禮物交給她了（收下的那一份；客氣地婉拒的不算）。</summary>
        public static bool GaveGiftToday(EventSession session)
        {
            foreach (GiftRecord g in session.Story.Gifts)
                if (g.accepted && g.day == session.Day) return true;
            return false;
        }
    }

    /// <summary>
    /// 星期六和她出門，到了去處（第八批第三波）：一句旁白帶過路程，她說一兩句話（照去處）。之後就是一般的約會（坐下、活動點）。
    /// 台詞在 Dialogue/Flow/Flow.yarn 的 <c>Flow_SaturdayArrive</c>。兩個檢查：只有對話，沒有接觸；其他人只是背景（R15）。
    /// </summary>
    public sealed class FlowSaturdayArriveEvent : DialogueEvent
    {
        public const string EventId = "E21_saturday_arrive";
        public const string Node = "Flow_SaturdayArrive";
        protected override string StartNode => Node;

        public static EventDefinition Definition => new EventDefinition
        {
            id = EventId,
            characterId = CharacterIds.Heroine,
            requiredPrivacy = PrivacyRequirement.PublicOnly,
            requiresCharacterPresent = true,
            minimumStage = RelationshipStage.Dating,
        };
    }

    /// <summary>
    /// 用手機傳訊息問她這個星期六有沒有空（第八批第三波；交換聯絡方式之後、平日、一天一次）。走和車上聊天時一樣的同意請求（<c>saturday_date</c>）：
    /// 她可以說下次（R6），好好接受信任增加（R10）。她不在場（訊息），所以不需要她在這個地點。
    /// 台詞在 Dialogue/Flow/Flow.yarn 的 <c>Flow_PhoneSaturday</c>。兩個檢查：訊息沒有接觸；沒有任何「被看到」的判斷。
    /// </summary>
    public sealed class FlowPhoneSaturdayEvent : DialogueEvent
    {
        public const string EventId = "E22_phone_saturday";
        public const string Node = "Flow_PhoneSaturday";
        protected override string StartNode => Node;

        public static EventDefinition Definition => new EventDefinition
        {
            id = EventId,
            characterId = CharacterIds.Heroine,
            requiredPrivacy = PrivacyRequirement.Any,
            requiresCharacterPresent = false,
            minimumStage = RelationshipStage.Friends,
            cooldownDays = 1,
        };
    }

    /// <summary>
    /// 日曆上的日子（第八批第三波：她的生日、水母特展、那部電影上映）：通勤流程在對的時候開始，跑 calendar.json 的那個節點
    /// （或生日沒準備時的 <c>Day_her_birthday_after</c>）。節點由 <see cref="PendingNode"/> 指定。
    /// 兩個檢查：只有對話（遞禮物是 R13 白名單裡的動作，數值只來自 Core 的 GiveGift／對話的 use、memory）；沒有旁觀者玩法。
    /// </summary>
    public sealed class FlowCalendarEvent : EventScript
    {
        public const string EventId = "E23_calendar_day";

        public static EventDefinition Definition => new EventDefinition
        {
            id = EventId,
            characterId = CharacterIds.Heroine,
            requiredPrivacy = PrivacyRequirement.PublicOnly,
            requiresCharacterPresent = true,
        };

        public static string PendingNode { get; set; } = string.Empty;

        /// <summary>這一次跑的是哪個節點。</summary>
        public string Node { get; private set; } = string.Empty;

        protected override void OnBegin()
        {
            Node = PendingNode ?? string.Empty;
            PendingNode = string.Empty;
            Run();
        }

        async void Run()
        {
            if (Node.Length > 0) await RunDialogueAsync(Node);
            if (this != null) Finish();
        }
    }
}
