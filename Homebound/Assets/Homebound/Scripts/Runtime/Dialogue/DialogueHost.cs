using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using Yarn.Unity;
using Homebound.Core;
using Homebound.Runtime.Characters;

namespace Homebound.Runtime.Dialogue
{
    /// <summary>
    /// 對話系統的入口：建立 Yarn 的 DialogueRunner 和桌面對話框，替事件跑一段對話。
    /// 對話期間，Yarn 的指令透過 <see cref="DialogueBridge.Current"/> 找到這個事件。
    /// 不使用 Yarn 內建的對話框（它用 TextMeshPro，預設字型沒有中文）。
    /// </summary>
    public sealed class DialogueHost : MonoBehaviour
    {
        /// <summary>對話腳本的語言，和 Assets/Homebound/Dialogue/Homebound.yarnproject 的 baseLanguage 相同。</summary>
        public const string ScriptLanguage = "zh-TW";

        DialogueRunner _runner;
        HbVariableStorage _storage;
        /// <summary>對話的次數現在是照哪一份遊戲狀態放進來的（換了一份——讀檔、開新遊戲——就重新放）。</summary>
        GameState _countersFor;
        CancellationTokenSource _stop;

        public DialogueView View { get; private set; }
        public YarnProject Project { get; private set; }

        /// <summary>
        /// 現在是哪個下班時段（對話腳本的 <c>period()</c>；通勤中照出發的班次）。由事件執行器設定；沒有設定時當成準時下班。
        /// 只給台詞用（例如末班車上不說「今天好早」）。她答不答應不看這個（R9：判斷函式不接收時間和情境）。
        /// </summary>
        public Func<DeparturePeriod> PeriodProvider { get; set; }

        /// <summary>
        /// 約會的去處（M5 第五批，對話的 <c>go_to</c>、<c>can_go</c>、<c>open_spots</c>）在執行時的檢查：這個地點在這個下班時段之後
        /// 能不能當約會的去處（登記過的 Public 地點、在約會地點表裡、現在開著，R17 的第二層）。回傳 null 代表可以，不然是原因。
        /// 由通勤流程設定；沒有設定時一律不能換（不知道地點是不是 Public，就不讓她換過去）。
        /// </summary>
        public Func<string, DeparturePeriod, string> DestinationCheck { get; set; }

        /// <summary>對話的 <c>held_drink()</c>：玩家手上拿著販賣機的哪一種飲料（coffee、green_tea、cocoa；沒有就是空字串）。由通勤流程設定。</summary>
        public Func<string> HeldDrinkProvider { get; set; }

        /// <summary>對話的 <c>watching()</c>：玩家現在看著哪一種魚（sardines、ray、shark、turtle、jellyfish；沒有就是空字串）。由通勤流程設定。</summary>
        public Func<string> WatchingProvider { get; set; }

        /// <summary>
        /// 台詞讀場景的事實（M5 第六批）：名稱 → 值，例如 <c>my_dish()</c>、<c>her_dish()</c>（餐廳的約會兩個人點了什麼）、
        /// <c>screen_mood()</c>（電影院的銀幕現在的氣氛）。一個通用的提供者，之後再加這種函式不用多一個屬性；不認得的名稱回傳 null。
        /// 由通勤流程設定；沒有設定時這些函式都是空字串。
        /// </summary>
        public Func<string, string> SceneFactProvider { get; set; }

        /// <summary>
        /// 話題的選單（第八批，StoryMenus.yarn 的 TopicMenu）在這個事件裡算哪裡（platform、overtime、train、date）和去處。由事件執行器設定；
        /// 沒有設定、或不是會聊天的事件時，選單什麼都不擺。
        /// </summary>
        public Func<EventSession, (string place, string venue)> TopicPlaceProvider { get; set; }

        public bool HasProject => _runner != null;
        public bool IsRunning => _runner != null && _runner.IsDialogueRunning;

        public void Init(YarnProject project)
        {
            View = gameObject.AddComponent<DialogueView>();
            Project = project;
            if (project == null)
            {
                Debug.LogWarning("沒有指定對話專案（ContentLibrary.dialogue），事件的對話不會出現");
                return;
            }
            _runner = gameObject.AddComponent<DialogueRunner>();
            // 換成我們的變數儲存：「走過這個節點幾次」要跟著存檔走（見 HbVariableStorage）。
            // DialogueRunner 一加上去就自己建了一個內建的；它的 Dialogue 要到第一次用才建，所以在那之前換掉。
            VariableStorageBehaviour builtIn = _runner.VariableStorage;
            _storage = gameObject.AddComponent<HbVariableStorage>();
            _runner.VariableStorage = _storage;
            if (builtIn != null && builtIn != _storage) Destroy(builtIn);
            _runner.SetProject(project);
            // 內建的 visited_count 查不到節點、永遠是 0（見 VisitCountResponder）：夾一層把節點名稱取對
            _runner.Dialogue.Responder = new VisitCountResponder(_runner, () => _runner != null ? _runner.Dialogue : null);
            _runner.AddPresenter(View);
            if (_runner.LineProvider is BuiltinLocalisedLineProvider builtin)
            {
                builtin.LocaleCode = ScriptLanguage;
                builtin.AssetLocaleCode = ScriptLanguage;
            }
        }

        /// <summary>
        /// 替事件跑一段對話，對話結束（或被停止）才完成。同一時間只能有一段對話。
        /// eventActions：事件自己的動作（腳本裡的 <c>&lt;&lt;event 名稱&gt;&gt;</c>）。
        /// </summary>
        public async Task RunAsync(EventSession session, CharacterActor character, string startNode,
            Func<string, bool> eventActions = null)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            if (_runner == null) throw new InvalidOperationException("沒有對話專案，不能開始對話");
            if (DialogueBridge.Current != null) throw new InvalidOperationException("已經有一段對話在進行");
            if (!Project.NodeNames.Contains(startNode)) throw new ArgumentException($"對話專案裡沒有節點 {startNode}", nameof(startNode));

            _stop = new CancellationTokenSource();
            var bridge = new DialogueBridge(session, View, character, eventActions, _stop.Token, PeriodProvider,
                DestinationCheck, HeldDrinkProvider, WatchingProvider, SceneFactProvider,
                currentNode: () => _runner != null ? _runner.Dialogue.CurrentNode : null,
                topicPlace: TopicPlaceProvider != null ? () => TopicPlaceProvider(session) : (Func<(string, string)>)null,
                nodeExists: name => Project != null && Project.NodeNames.Contains(name));
            DialogueBridge.Current = bridge;
            // 「走過這個節點幾次」跟著遊戲狀態（存檔）走：第一次替這份狀態跑對話時放進來，每段對話結束時抄回去
            GameState gameState = session.State;
            if (_storage != null && !ReferenceEquals(_countersFor, gameState))
            {
                _storage.LoadCounters(gameState);
                _countersFor = gameState;
            }
            try
            {
                await _runner.RunDialogue(startNode);
            }
            finally
            {
                if (_storage != null) _storage.SaveCounters(gameState);
                // 對話結束或被停掉：還在等的選擇（例如她的邀請）一律取消，不會把下一次選擇當成這次的回答
                _stop.Cancel();
                _stop.Dispose();
                _stop = null;
                if (DialogueBridge.Current == bridge) DialogueBridge.Current = null;
                // 指令丟出例外時 Yarn 不一定會通知對話結束；這裡一律把對話框清掉，玩家才不會卡在對話中
                View.ResetAfterDialogue();
            }
        }

        /// <summary>中途停止對話（例如事件被取消）。還在等的選擇會跟著取消。</summary>
        public async Task StopAsync()
        {
            _stop?.Cancel();
            if (_runner != null && _runner.IsDialogueRunning) await _runner.Stop();
        }

        void OnDestroy()
        {
            if (DialogueBridge.Current != null && _runner != null) DialogueBridge.Current = null;
        }
    }
}
