using System.Collections.Generic;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Events;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Menu;
using Homebound.Runtime.Save;

namespace Homebound.Runtime.Commute
{
    /// <summary>
    /// 章的過場（第八批 thread：把現有的東西串成「章」）接進通勤流程的地方。章的資料、下一步的提示在 Core 的 <see cref="StoryChapters"/>；
    /// 台詞在 Dialogue/Story/Chapters.yarn（一章一個節點，只有旁白和你心裡的話：沒有詢問、不加任何數值）。
    /// <list type="bullet">
    /// <item><b>什麼時候播</b>：關係階段前進的那一刻（Core 的 StageChange 訊號，只有被接受的里程碑才會發出）記下「這一章還沒播」和那一天；
    /// 那一天收尾時——你在住處對準床按 E 睡覺的那一下——先播這一章的過場（畫面暗下來、章的標題、兩到四句你心裡的話），播完才結束這一天
    /// （存檔、當天總結）。所以過場不會插進對話、換地點、事件中間；告白那一章也一定在 E9 的道別之後、好結局的畫面之前。
    /// 同一天跨過兩個階段（少見）就照順序播兩段。</item>
    /// <item><b>序章</b>：開新遊戲的第一天、選班次之前（選單先收起來，播完再出現）。有存檔可以「繼續」時不播（那時候選單第一個是繼續）。</item>
    /// <item><b>一章只播一次</b>：播的那一刻記旗標 <see cref="StoryChapters.SeenFlag"/>（她的旗標，會存檔）。存檔只在一天結束時存，而過場在那之前播完，
    /// 所以存檔裡「階段到了、過場還沒看」不會發生；中途關掉遊戲的話那一天本來就從頭來（階段也還沒到）。</item>
    /// <item><b>讀舊的存檔</b>（這個功能之前的進度）：已經過了的章不補播，只補「現在這一章」一次——從標題選「繼續遊戲」之後的第一個選班次之前。</item>
    /// <item><b>不播、只記旗標</b>：VR（過場的畫面還沒做）、參觀模式、自動事件關著（測試只看流程時；和日常一樣），還有沒有「她的事」的資料時
    /// （第七批的規則、現有的測試）。測試要看過場時用 <see cref="ChapterScenesForced"/>。</item>
    /// </list>
    /// 流程的共用檔（CommuteLoop.cs）只加了三行：Update 的最後呼叫 <see cref="UpdateChapters"/>、Sleep 的開頭呼叫 <see cref="ChapterBeforeSleep"/>、
    /// EndDay 組好當天總結之後，在最前面加上章的那一段（<see cref="WithChapterLine"/>）。
    /// </summary>
    public sealed partial class CommuteLoop
    {
        /// <summary>一段還沒播的章：第幾章、哪一天跨進來的、在哪裡（台詞的 chapter_where()）。</summary>
        public readonly struct PendingChapter
        {
            public PendingChapter(int index, int day, string where)
            {
                Index = index;
                Day = day;
                Where = where ?? string.Empty;
            }

            public int Index { get; }
            public int Day { get; }
            public string Where { get; }
        }

        /// <summary>
        /// 測試、除錯用：章的過場要不要播（null＝照遊戲平常的規則：自動事件開著才播）。true＝自動事件關著也播（VR、沒有資料時照樣不播）；false＝都不播、只記旗標。
        /// </summary>
        public bool? ChapterScenesForced { get; set; }

        /// <summary>現在正在播章的過場（畫面暗著；手機的提示、選班次的選單先收起來）。</summary>
        public bool ChapterSceneActive => _chapterSceneStarted;

        /// <summary>正在播的過場（測試看；沒有是 null）。</summary>
        public ChapterSceneEvent ChapterScene => _chapterScene;

        /// <summary>還沒播的章（階段前進了、還沒到睡覺的時候）。</summary>
        public IReadOnlyList<PendingChapter> PendingChapters => _chapterPending;

        /// <summary>現在這一章（照她現在的關係階段）。</summary>
        public ChapterInfo CurrentChapter => StoryChapters.For(_root != null ? HerStage : RelationshipStage.Recognized);

        /// <summary>台詞的 chapter_framing()：start（開新遊戲的序章）、night（那一天晚上的第一段）、more（同一晚的第二段以後）、replay（讀舊存檔補播）；沒有在播是空字串。</summary>
        public string ChapterFraming => _chapterScene != null && !_chapterScene.IsFinished ? _chapterScene.CurrentFraming : string.Empty;

        /// <summary>台詞的 chapter_where()：跨進這一章的時候在哪裡（platform、train、date、junction、home；不知道是空字串）。</summary>
        public string ChapterWhere => _chapterScene != null && !_chapterScene.IsFinished ? _chapterScene.CurrentWhere : string.Empty;

        readonly List<PendingChapter> _chapterPending = new List<PendingChapter>();
        bool _chaptersWired;
        bool _chapterSceneStarted;
        ChapterSceneEvent _chapterScene;
        /// <summary>過場是睡覺的時候開始的：播完之後接著結束這一天。</summary>
        bool _chapterSleepAfter;
        /// <summary>這一次開機之後，第一次停在選班次的畫面時看過要不要播序章、要不要補播現在這一章了（只看一次）。</summary>
        bool _chapterOpeningChecked;

        /// <summary>
        /// 章的過場現在播不播（播不了的時候只記旗標）：有「她的事」的資料、桌面（VR 先不做過場的畫面）、不是參觀模式、
        /// 自動事件開著（測試只看流程時關著；<see cref="ChapterScenesForced"/> 可以蓋過）、有對話專案。
        /// </summary>
        public bool ChapterScenesAllowed =>
            _root != null && _root.State != null && _root.State.Story.RequirementsActive && !_root.IsVr && !GameLaunch.IsTour
            && (ChapterScenesForced ?? AutoEventsEnabled) && _root.Dialogue != null && _root.Dialogue.HasProject;

        /// <summary>第一次用到時接上 Core 的「關係階段改變」訊號（不改 Init；和 Nights 的 WireNights 一樣）。</summary>
        void WireChapters()
        {
            if (_chaptersWired || _root == null || _root.State == null) return;
            _chaptersWired = true;
            _root.State.Signals.RelationshipStageChanged += OnChapterStageChanged;
        }

        /// <summary>
        /// 階段前進的那一刻（她答應了里程碑的請求，Core 發出的訊號）：記下跨進這一章的那一天（旗標），這一章的過場還沒播的話排進「今晚要播」。
        /// 這裡不播（那一刻多半在對話中間）。
        /// </summary>
        void OnChapterStageChanged(StageChange change)
        {
            if (this == null || _root == null || change.CharacterId != CharacterIds.Heroine) return;
            int index = (int)change.To;
            int day = Today >= 0 ? Today : _root.State.Clock.Day;
            if (StoryChapters.ReachedDay(_root.State.Relationships.Get(CharacterIds.Heroine).flags, index) < 0)
                SetHerFlag(StoryChapters.DayFlag(index, day));
            if (HasHerFlag(StoryChapters.SeenFlag(index))) return;
            foreach (PendingChapter p in _chapterPending)
                if (p.Index == index) return;
            _chapterPending.Add(new PendingChapter(index, day, ChapterPlaceNow()));
        }

        /// <summary>跨進這一章的時候在哪裡（台詞換說法用）。</summary>
        string ChapterPlaceNow()
        {
            string id = _root.Location != null && _root.Location.Definition != null ? _root.Location.Definition.id : string.Empty;
            if (id == PlatformId) return "platform";
            if (id == CarId || id == DepotCarId) return "train";
            if (Phase == CommutePhase.Farewell) return "junction";
            if (id == RoomId || id == ElevatorId) return "home";
            if (Phase == CommutePhase.Cafe) return "date";
            return string.Empty;
        }

        /// <summary>
        /// 每一幀（Update 的最後）：過場播完了就收尾（睡覺的話接著結束這一天）；選班次的畫面上看要不要播序章、或讀舊存檔之後補播現在這一章。
        /// </summary>
        void UpdateChapters()
        {
            WireChapters();
            if (_chapterSceneStarted)
            {
                if (_chapterScene != null && !_chapterScene.IsFinished) return;
                _chapterSceneStarted = false;
                _chapterScene = null;
                AfterChapterScene();
            }
            if (_chapterSleepAfter)
            {
                if (Phase != CommutePhase.Room) _chapterSleepAfter = false;
                else if (!Busy())
                {
                    _chapterSleepAfter = false;
                    Sleep();
                }
                return;
            }
            if (Phase == CommutePhase.ChooseDeparture && !_departureMenuSuspended && !Busy()) TryOpeningChapter();
        }

        /// <summary>
        /// 選班次的畫面：開新遊戲的第一天播序章；從標題「繼續遊戲」讀了舊的存檔（現在這一章的過場沒看過）就補播一次。
        /// 選單先收起來，播完由選班次的那一段自己再擺出來（和手機傳訊息時一樣）。
        /// </summary>
        void TryOpeningChapter()
        {
            // 這一次開機只看一次（第一次停在選班次的畫面時）
            if (_chapterOpeningChecked || _root == null || _root.State == null) return;
            _chapterOpeningChecked = true;
            if (!_root.State.Story.RequirementsActive) return;
            int stage = (int)HerStage;
            if (_root.State.Clock.Day == 0 && stage == 0 && !_root.LoadedFromSave)
            {
                // 有存檔的話，選單第一個是「繼續上次的進度」：這時候不播序章
                if (!HasHerFlag(StoryChapters.SeenFlag(0)) && !SaveSlot.Exists)
                    PlayOpening(new PendingChapter(0, 0, string.Empty), ChapterSceneEvent.FramingStart);
                return;
            }
            LaunchRequest launch = GameLaunch.Active;
            if (!_root.LoadedFromSave || launch == null || launch.IsTour || launch.NewGame) return;
            if (HasHerFlag(StoryChapters.SeenFlag(stage))) return;
            // 舊的存檔：之前的章不補播（記成看過），只補現在這一章
            for (int i = 0; i < stage; i++) SetHerFlag(StoryChapters.SeenFlag(i));
            PlayOpening(new PendingChapter(stage, _root.State.Clock.Day, string.Empty), ChapterSceneEvent.FramingReplay);
        }

        void PlayOpening(PendingChapter chapter, string framing)
        {
            if (!ChapterScenesAllowed)
            {
                SetHerFlag(StoryChapters.SeenFlag(chapter.Index));
                return;
            }
            SuspendDepartureMenu();
            if (!StartChapterScene(new List<PendingChapter> { chapter }, framing)) SetHerFlag(StoryChapters.SeenFlag(chapter.Index));
        }

        /// <summary>
        /// 睡覺（Sleep 的開頭）：今天有還沒播的章 → 先播過場，播完才結束這一天（回傳 true：這一下先不睡）。
        /// 播不了（VR、測試只看流程）時只記旗標、照常睡。過場正在播的時候又按了一次（暗下來的那一秒又對著床按 E、除錯的 F9）：
        /// 不理它，過場照常播完（不會被按掉）。現在本來就不能睡（她還在、事件或對話進行中、手上拿著東西）時什麼都不做，讓 Sleep 照原本的方式說原因。
        /// </summary>
        bool ChapterBeforeSleep()
        {
            WireChapters();
            if (_chapterSceneStarted) return true;
            if (_chapterPending.Count == 0) return false;
            if (_root.Locations.WhyNotNow() != null || HeroineIsHere()) return false;
            var chapters = new List<PendingChapter>(_chapterPending);
            _chapterPending.Clear();
            chapters.Sort((a, b) => a.Index.CompareTo(b.Index));
            if (!ChapterScenesAllowed || !StartChapterScene(chapters, ChapterSceneEvent.FramingNight))
            {
                foreach (PendingChapter c in chapters) SetHerFlag(StoryChapters.SeenFlag(c.Index));
                return false;
            }
            _chapterSleepAfter = true;
            return true;
        }

        /// <summary>開始播（一段或好幾段）：開始的那一刻就記「看過了」，一章只播一次。開始不了時回傳 false（呼叫的人只記旗標）。</summary>
        bool StartChapterScene(List<PendingChapter> chapters, string framing)
        {
            var entries = new List<ChapterSceneEvent.Entry>();
            for (int i = 0; i < chapters.Count; i++)
            {
                string f = framing == ChapterSceneEvent.FramingNight && i > 0 ? ChapterSceneEvent.FramingMore : framing;
                entries.Add(new ChapterSceneEvent.Entry(StoryChapters.All[chapters[i].Index], f, chapters[i].Where));
            }
            ChapterSceneEvent.PendingEntries = entries;
            // 畫面中間的提示（「到家了：對準床按 E 睡覺」、選班次的說明）先收掉，不要疊在章的標題上
            if (_root.Dialogue != null && _root.Dialogue.View != null) _root.Dialogue.View.ShowHint(string.Empty, 0f);
            if (!_root.Events.TryStartScripted(ChapterSceneEvent.Definition, typeof(ChapterSceneEvent), null, out string why))
            {
                ChapterSceneEvent.PendingEntries = null;
                Debug.LogWarning("章的過場沒有開始（只記旗標）：" + why);
                return false;
            }
            _chapterScene = _root.Events.ActiveScript as ChapterSceneEvent;
            _chapterSceneStarted = true;
            foreach (PendingChapter c in chapters) SetHerFlag(StoryChapters.SeenFlag(c.Index));
            return true;
        }

        /// <summary>
        /// 過場播完：事件的發生紀錄裡拿掉它（它不是「今天發生的事件」，當天總結的事件數不算它；冷卻、只發生一次都和它無關）。
        /// 選班次的畫面上播的（序章、補播）：再要一次選班次的選單——播的時候有人直接出發（除錯的 F9），出發會被「事件進行中」擋下來、
        /// 選單也被收掉，不補這一下的話畫面上就沒有選單了（2026-12-10 自己走一遍時遇到的）。
        /// </summary>
        void AfterChapterScene()
        {
            if (_root == null || _root.State == null) return;
            IReadOnlyList<EventFireRecord> history = _root.State.Events.History;
            var kept = new List<EventFireRecord>(history.Count);
            foreach (EventFireRecord r in history)
                if (r.eventId != ChapterSceneEvent.EventId) kept.Add(r);
            if (kept.Count != history.Count) _root.State.Events.RestoreHistory(kept);
            bool menuUp = _root.Dialogue != null && _root.Dialogue.View != null && _root.Dialogue.View.IsChoosing;
            if (Phase == CommutePhase.ChooseDeparture && !menuUp && !_departureMenuSuspended) SuspendDepartureMenu();
        }

        /// <summary>
        /// 當天總結多的那一段（最前面，後面空一行）：「〈第三章　一則訊息〉　下一步：……」。放最前面：總結的方框在畫面正中間，
        /// 結束這一天時畫面中間還會出現「已存檔。按 E 進入隔天。」的提示（疊在方框的中下段，原本就這樣），放最前面才不會被它蓋到。
        /// </summary>
        string WithChapterLine(string summary)
        {
            string line = ChapterSummaryLine();
            if (string.IsNullOrEmpty(line)) return summary;
            return string.IsNullOrEmpty(summary) ? line : line + "\n\n" + summary;
        }

        /// <summary>「〈章的標題〉　下一步：……」（今天的那一句；測試、手機也用）。</summary>
        public string ChapterSummaryLine()
        {
            if (_root == null || _root.State == null) return string.Empty;
            int day = Today >= 0 ? Today : _root.State.Clock.Day;
            return StoryChapters.SummaryLine(_root.State, day);
        }
    }

    /// <summary>
    /// 章的過場（事件）：畫面暗下來 → 章的標題（第幾章、名字、副標）→ 兩到四句你心裡的話（Chapters.yarn 的那一章的節點）→ 畫面亮回來。
    /// 同一晚有兩章就一章接一章。只有旁白：沒有詢問、不加任何數值、她不需要在場。
    /// <para>事件的定義寫在程式裡（不在內容清單、不照機率）；播完之後通勤流程會把它從發生紀錄裡拿掉（不算今天發生的事件）。</para>
    /// <para>畫面用 IMGUI 畫（和對話框、手機一樣是桌面的樣式）；台詞的對話框畫在暗幕的上面。VR 不播（只記旗標）。</para>
    /// </summary>
    public sealed class ChapterSceneEvent : EventScript
    {
        public const string EventId = "chapter_scene";
        public const string FramingStart = "start";
        public const string FramingNight = "night";
        public const string FramingMore = "more";
        public const string FramingReplay = "replay";

        /// <summary>暗下來、亮回來各幾秒（不受暫停的時間縮放影響）；節點不在對話專案裡時，標題停幾秒。</summary>
        public const float FadeInSeconds = 0.8f;
        public const float FadeOutSeconds = 0.7f;
        public const float TitleOnlySeconds = 2.5f;
        /// <summary>暗幕最暗的時候有多暗（1 是全黑）。</summary>
        public const float CurtainOpacity = 0.97f;
        /// <summary>IMGUI 的前後：數字大的畫在下面（對話框是 0，台詞要在暗幕上面）。</summary>
        const int CurtainDepth = 2;

        /// <summary>一段：哪一章、怎麼開頭、在哪裡跨進來的。</summary>
        public readonly struct Entry
        {
            public Entry(ChapterInfo chapter, string framing, string where)
            {
                Chapter = chapter;
                Framing = framing ?? string.Empty;
                Where = where ?? string.Empty;
            }

            public ChapterInfo Chapter { get; }
            public string Framing { get; }
            public string Where { get; }
        }

        enum Step { FadingIn, Talking, TitleOnly, FadingOut }

        public static EventDefinition Definition => new EventDefinition
        {
            id = EventId,
            characterId = CharacterIds.Heroine,
            requiredPrivacy = PrivacyRequirement.Any,
            requiresCharacterPresent = false,
        };

        /// <summary>這一次要播的（開始事件之前由通勤流程設定；用一次就清掉）。</summary>
        public static List<Entry> PendingEntries { get; set; }

        readonly List<Entry> _entries = new List<Entry>();
        int _index;
        Step _step;
        float _alpha;
        float _titleTimer;
        bool _talking;
        GUIStyle _numberStyle;
        GUIStyle _titleStyle;
        GUIStyle _subtitleStyle;

        /// <summary>這一次播的每一段（測試看）。</summary>
        public IReadOnlyList<Entry> Entries => _entries;
        /// <summary>現在播到的那一章（播完是最後一章）。</summary>
        public ChapterInfo Shown => _entries.Count == 0 ? null : _entries[Mathf.Min(_index, _entries.Count - 1)].Chapter;
        public string CurrentFraming => _entries.Count == 0 ? string.Empty : _entries[Mathf.Min(_index, _entries.Count - 1)].Framing;
        public string CurrentWhere => _entries.Count == 0 ? string.Empty : _entries[Mathf.Min(_index, _entries.Count - 1)].Where;
        /// <summary>暗幕現在多暗（0–1）。</summary>
        public float Curtain => _alpha;
        /// <summary>台詞說完了、正在亮回來。</summary>
        public bool FadingOut => _step == Step.FadingOut;

        protected override void OnBegin()
        {
            if (PendingEntries != null) _entries.AddRange(PendingEntries);
            PendingEntries = null;
            _step = Step.FadingIn;
            if (_entries.Count == 0) Finish();
        }

        void Update()
        {
            // 暫停選單開著的時候停住（暗下來、亮回來都等關掉選單再繼續）
            if (IsFinished || GamePause.IsPaused) return;
            float dt = Time.unscaledDeltaTime;
            switch (_step)
            {
                case Step.FadingIn:
                    _alpha = Mathf.MoveTowards(_alpha, 1f, dt / FadeInSeconds);
                    if (_alpha >= 1f) BeginEntry();
                    break;
                case Step.Talking:
                    if (!_talking) NextEntry();
                    break;
                case Step.TitleOnly:
                    _titleTimer -= dt;
                    if (_titleTimer <= 0f) NextEntry();
                    break;
                case Step.FadingOut:
                    _alpha = Mathf.MoveTowards(_alpha, 0f, dt / FadeOutSeconds);
                    if (_alpha <= 0f) Finish();
                    break;
            }
        }

        void BeginEntry()
        {
            string node = _entries[_index].Chapter.Node;
            if (Runner != null && Runner.Dialogue != null && Runner.Dialogue.HasProject && System.Array.IndexOf(Runner.Dialogue.Project.NodeNames, node) >= 0)
            {
                _step = Step.Talking;
                _talking = true;
                RunEntry(node);
            }
            else
            {
                // 對話專案裡沒有這個節點（例如還沒重新匯入）：只看標題，不能卡住
                Debug.LogWarning($"章的過場：對話專案裡沒有節點 {node}，只顯示標題");
                _step = Step.TitleOnly;
                _titleTimer = TitleOnlySeconds;
            }
        }

        async void RunEntry(string node)
        {
            await RunDialogueAsync(node);
            _talking = false;
        }

        void NextEntry()
        {
            _index++;
            if (_index < _entries.Count) BeginEntry();
            else
            {
                _index = _entries.Count - 1;
                _step = Step.FadingOut;
            }
        }

        void OnGUI()
        {
            // 暫停選單開著的時候不畫：IMGUI 會畫在選單上面（暫停選單會把對話框、手機、總結這些 IMGUI 停掉，這一個不在它的清單裡，所以自己讓開）
            if (_alpha <= 0f || _entries.Count == 0 || GamePause.IsPaused) return;
            GUI.depth = CurtainDepth;
            EnsureStyles();
            Vector2 screen = UiScale.Apply();
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, _alpha * CurtainOpacity);
            GUI.DrawTexture(new Rect(0f, 0f, screen.x, screen.y), Texture2D.whiteTexture);
            GUI.color = new Color(1f, 1f, 1f, _alpha);
            ChapterInfo chapter = Shown;
            float width = Mathf.Min(900f, screen.x - 60f);
            float x = (screen.x - width) / 2f;
            float y = screen.y * 0.27f;
            string number = chapter.Number + "　" + chapter.StageName;
            float h = _numberStyle.CalcHeight(new GUIContent(number), width);
            GUI.Label(new Rect(x, y, width, h), number, _numberStyle);
            y += h + 10f;
            h = _titleStyle.CalcHeight(new GUIContent(chapter.Title), width);
            GUI.Label(new Rect(x, y, width, h), chapter.Title, _titleStyle);
            y += h + 14f;
            h = _subtitleStyle.CalcHeight(new GUIContent(chapter.Subtitle), width);
            GUI.Label(new Rect(x, y, width, h), chapter.Subtitle, _subtitleStyle);
            GUI.color = old;
        }

        void EnsureStyles()
        {
            if (_titleStyle != null) return;
            _numberStyle = new GUIStyle(GUI.skin.label) { fontSize = 24, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            _numberStyle.normal.textColor = new Color(1f, 0.85f, 0.55f);
            _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 46, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            _titleStyle.normal.textColor = new Color(1f, 0.97f, 0.9f);
            _subtitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 21, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            _subtitleStyle.normal.textColor = new Color(0.82f, 0.84f, 0.9f);
        }
    }
}
