using Yarn.Unity;
using Homebound.Core;
using Homebound.Runtime.Audio;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Events
{
    /// <summary>
    /// E5 末班車睡過頭（第八批 W4-B nights，一般版本；DESIGN.md §2.7 的 E5）的第一段：末班車上，她累到快睡著了。
    /// 你走到她旁邊（對著她按 E、對她揮手、坐到她旁邊的座位；自動事件開著時，電車離開第二站之後也會自己開始），
    /// <b>她</b>問能不能靠一下（新的同意請求 <see cref="RequestId"/>，<c>&lt;&lt;offer&gt;&gt;</c>：提出的是她，回答的是你，R5）。
    /// 台詞在 <c>Dialogue/Nights/E5_LastTrain.yarn</c> 的 <see cref="Node"/>。
    /// <list type="bullet">
    /// <item><b>什麼時候</b>（通勤流程判斷，<c>CommuteLoop.Nights.cs</c>）：曖昧以上、你搭末班車、她也在這班車上、她很累、今天沒有別的同行；
    /// 整份存檔只發生一次（機廠那一段發生過——旗標 <see cref="E5DepotNight.DoneFlag"/> 或回憶 depot_night——就不再問）。
    /// 條件都符合的第一次就發生（不擲骰子）。自動事件關著時不發生；除錯面板 Shift+F6 強制開始（條件照樣要符合）。</item>
    /// <item>你婉拒：不扣分（R6），這個事件今天就不再發生，之後條件符合還會再問；照常到站。</item>
    /// <item>你答應：結果經過同意閘門、發出 ConsentResolved。這個請求的同行目的地是機廠的車廂（depot_car）——
    /// 她靠著你睡著、兩個人一起坐到機廠，是她答應的那件事帶來的（她進 Private 地點的入口照舊只有同行，R17）。
    /// 「靠著」只用旁白和淡出帶過，不做姿勢、不做動畫。之後兩個人都睡著（R8：同意閘門關閉），流程直接跳到機廠醒來（<see cref="E5DepotNight"/>）。</item>
    /// </list>
    /// 對話裡的動作：<see cref="SitBesideAction"/>（你站著的話，在她旁邊的座位坐下）。
    /// 兩個檢查：靠肩是她提出、你答應的（公共地點的親密只到這裡，R16），沒有任何數值因為沒有答應的接觸而上升；
    /// 車上的其他乘客只是背景（末班車本來就是「人很少」），沒有任何「被看到」的判斷（R15）。
    /// </summary>
    public sealed class E5LastTrain : DialogueEvent
    {
        public const string EventId = "E5_last_train";
        public const string Node = "E5_LastTrain";
        /// <summary>她問能不能靠一下（Content/ConsentRequests/LeanOnShoulder.asset）。</summary>
        public const string RequestId = "lean_on_shoulder";
        public const string SitBesideAction = "sit_beside";

        protected override string StartNode => Node;

        protected override bool OnDialogueAction(string name)
        {
            if (name != SitBesideAction) return false;
            CommuteLoop.Current?.NightsSitBeside();
            return true;
        }

        /// <summary>開始前的場景條件：在營運中的車廂、她在這裡、她醒著（R8：睡著的人不會提出任何事）。</summary>
        public static string WhyNotNow(EventRunner runner)
        {
            if (LocationRoot.Current == null || LocationRoot.Current.Id != EventRunner.TrainCarLocationId) return "不在車上";
            if (runner != null && runner.IsAsleep != null && runner.IsAsleep(CharacterIds.Heroine)) return "她睡著了";
            return DialogueEvent.HeroineMustBePresent(runner);
        }
    }

    /// <summary>
    /// E5 末班車睡過頭的第二段：機廠的車廂（<c>depot_car</c>，Private、不掛乘客系統，R18）。
    /// <list type="bullet">
    /// <item>一開始兩個人都睡著：<b>同意閘門關閉</b>（R8，兩邊都是 <see cref="ParticipantCondition.Asleep"/>），這一段沒有任何互動、沒有任何請求，
    /// 一兩句旁白之後就是 <c>&lt;&lt;event wake&gt;&gt;</c>：兩個人醒來，閘門才打開。</item>
    /// <item>醒來的第一句是她道歉（小傳：不擅長麻煩別人）→ 打電話：大約一個小時後有人來開門 → 戲（窗外亮著燈的窗、星期五的布丁、話題）→
    /// 回憶 depot_night → 救援是場景切換（流程把時間跳到深夜，兩個人走回家，接到道別：E9 的這一晚的寫法）。</item>
    /// <item>事件的定義寫在程式裡（<see cref="Definition"/>）：PrivateOnly、只在機廠的車廂、整份存檔只發生一次。只有通勤流程在她答應靠著你之後才會開始。</item>
    /// <item>這個事件裡<b>沒有任何同意請求</b>，也沒有接觸（醒來時她已經往旁邊挪了一個位子）。</item>
    /// </list>
    /// 兩個檢查：沒有接觸；救援只是換場景，沒有任何「被看到」的判斷（R15）。
    /// </summary>
    public sealed class E5DepotNight : EventScript
    {
        public const string EventId = "E5_depot_night";
        public const string Node = "E5_Depot";
        public const string LocationId = "depot_car";
        /// <summary>這一份存檔在機廠醒來過了（沒有「她的事」的資料時也記得住）。</summary>
        public const string DoneFlag = "nights_depot_night";
        public const string MemoryId = "depot_night";
        public const string WakeAction = "wake";
        public const string PhoneCallAction = "phone_call";

        public static EventDefinition Definition => new EventDefinition
        {
            id = EventId,
            characterId = CharacterIds.Heroine,
            locationIds = { LocationId },
            requiredPrivacy = PrivacyRequirement.PrivateOnly,
            requiresCharacterPresent = true,
            minimumStage = RelationshipStage.Dating,
            oncePerSave = true,
        };

        /// <summary>兩個人醒了沒（<c>&lt;&lt;event wake&gt;&gt;</c> 之前，閘門是關的）。</summary>
        public bool Awake { get; private set; }

        protected override void OnBegin()
        {
            // R8：兩個人都還在睡。這時候問什麼都是「無法詢問」，所以這一段的台詞沒有任何詢問、沒有任何選項
            Session.PlayerCondition = ParticipantCondition.Asleep;
            Session.CharacterCondition = ParticipantCondition.Asleep;
            Session.SetFlag(DoneFlag);
            Run();
        }

        async void Run()
        {
            await RunDialogueAsync(Node);
            if (this != null) Finish();
        }

        protected override bool OnDialogueAction(string name)
        {
            switch (name)
            {
                case WakeAction:
                    Session.PlayerCondition = ParticipantCondition.Awake;
                    Session.CharacterCondition = ParticipantCondition.Awake;
                    Awake = true;
                    CommuteLoop.Current?.NightsWake();
                    return true;
                case PhoneCallAction:
                    E6StuckElevator.PlayPlaceholder(Sounds.PhoneMessage, 0.5f, 0.8f);
                    return true;
            }
            return false;
        }

        /// <summary>開始前的場景條件：在機廠的車廂、她在這裡（她靠著你睡著，同行帶她到這裡）。</summary>
        public static string WhyNotNow(EventRunner runner)
        {
            if (LocationRoot.Current == null || LocationRoot.Current.Id != LocationId) return "不在機廠的車廂";
            return DialogueEvent.HeroineMustBePresent(runner);
        }
    }

    /// <summary>
    /// 兩個夜晚的事件（E5、E6）的對話函式。和其他的 YarnActions 一樣只負責「讓 Yarn 認得」；沒有進行中的對話、沒有在跑通勤流程時回傳 false。
    /// </summary>
    public static class NightsYarnActions
    {
        /// <summary>
        /// <c>depot_tonight()</c>：今天（這個事件的日子）是在機廠醒來的那一晚（E9 道別的這一晚的寫法用）。
        /// 有「她的事」的資料時看回憶 depot_night 是不是今天留下的；沒有資料時（回憶安靜）看通勤流程記得的那一天。
        /// </summary>
        [YarnFunction("depot_tonight")]
        public static bool DepotTonight()
        {
            DialogueBridge bridge = DialogueBridge.Current;
            if (bridge == null) return false;
            int day = bridge.Session.Day;
            if (CommuteLoop.Current != null && CommuteLoop.Current.DepotNightDay == day) return true;
            foreach (MemoryRecord m in bridge.Session.Story.Memories)
                if (m.id == E5DepotNight.MemoryId && m.day == day) return true;
            return false;
        }

        /// <summary><c>stuck_tonight()</c>：今天這一趟電梯困住過（E6）、已經救出來了。E13 她進門的那幾句用；沒有通勤流程時是 false。</summary>
        [YarnFunction("stuck_tonight")]
        public static bool StuckTonight() => CommuteLoop.Current != null && CommuteLoop.Current.StuckElevatorTonight;

        /// <summary><c>nights_sat_beside()</c>：你現在坐在她旁邊的座位（E5 的開場：你坐下來，或你走過去）。</summary>
        [YarnFunction("nights_sat_beside")]
        public static bool SatBeside() => DialogueBridge.Current != null && CommuteLoop.Current != null && CommuteLoop.Current.PlayerSitsBesideHer();
    }
}
