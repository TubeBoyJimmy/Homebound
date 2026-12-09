using System;
using System.Threading.Tasks;
using UnityEngine;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Events
{
    /// <summary>
    /// E18 電影院（M5 第六批，約會的去處）：她答應一起出去、選了電影院之後（都開著，有午夜場），兩個人並肩坐在小放映廳最後一排靠走道的兩個位子。
    /// 你在她旁邊靠走道的座位（date_seat_player）坐下時由通勤流程開始。台詞在 E18_CinemaDate.yarn：開場前小聲聊兩句 → 電影開始 →
    /// 照銀幕的氣氛走三段（平靜 → 明亮 → 緊張，每一段她小聲說一兩句）→ 散場前回到平靜的一段，聊剛才的電影。
    /// 前三次各有不同的話題（旗標 cine_1..3），之後看她當天的心情；每一條路都剛好一個 <c>relate 2 4 3</c>。她說的話句首都是「（小聲）」。
    /// <para>
    /// 換段：對話裡的 <c>&lt;&lt;event scene_calm&gt;&gt;</c>、<c>scene_bright</c>、<c>scene_tense</c> 把銀幕（<see cref="CinemaScreen"/>）
    /// 換到「下一個是這種氣氛的段落」（<see cref="NextSceneWith"/>，用 <see cref="CinemaScreen.JumpTo"/>），換好了台詞才繼續
    /// （<see cref="DialogueBridge.ContinueAfter"/>）。不能閃：JumpTo 本身用 <see cref="CinemaReel.FadeSeconds"/> 秒的淡入淡出換段；
    /// 這裡另外等銀幕自己正在做的淡入淡出做完才跳（不把兩個淡入淡出疊在一起），再等這一次的淡入淡出做完才讓台詞往下。
    /// 不改銀幕的程式、不停銀幕：事件結束之後銀幕照常往下播。銀幕停住（遊戲暫停）時一起等；等太久（<see cref="MaxWaitSeconds"/>，遊戲的時間）就不等了，對話不會卡住。
    /// </para>
    /// 台詞用 screen_mood() 讀銀幕現在的氣氛（calm、bright、tense；不在電影院是空字串）：資料由通勤流程接給對話（<see cref="Fact"/>）。
    /// 電影的內容是程式產生的抽象畫面：她說的是顏色、節奏、氣氛帶給她的感覺，沒有劇情、角色、片名。
    /// <para>
    /// 兩個檢查（DESIGN.md §1.6）：
    /// <list type="number">
    /// <item>很暗、並肩坐——沒有任何接觸（R13）：她緊張的時候也不會抓你的手、不會靠過來；你也沒有任何「趁暗」的選項或玩法（選項只有小聲回一句、點點頭、專心看）。
    /// 換段不改任何數值（數值只來自對話的 relate）：整段跑完她的戒心不變，個人空間的事件數不增加。</item>
    /// <item>其他觀眾只是背景，沒有任何「被看到」的判斷或玩法（R15）。</item>
    /// </list>
    /// 電影院沒有酒（R8）；沒有未成年的角色（R3）。
    /// </para>
    /// </summary>
    public sealed class E18CinemaDate : DialogueEvent
    {
        public const string EventId = "E18_cinema_date";
        public const string Node = "E18_Start";
        /// <summary>換段：<c>scene_</c> ＋ 氣氛的名稱（<see cref="MoodId"/>：calm、bright、tense）。</summary>
        public const string ScenePrefix = "scene_";

        /// <summary>換一次段最多等多久（遊戲的時間，秒）：先等銀幕自己的淡入淡出、再等這一次的淡入淡出，再多留一點。</summary>
        public static float MaxWaitSeconds => 2f * CinemaReel.FadeSeconds + 6f;

        protected override string StartNode => Node;

        CinemaScreen _screen;
        TaskCompletionSource<bool> _switching;
        CinemaMood _wanted;
        bool _jumped;
        float _waited;

        /// <summary>正在換段（台詞在等）。</summary>
        public bool IsSwitching => _switching != null;
        /// <summary>這一次約會換過幾次段（每一句 scene_* 一次）。</summary>
        public int SwitchCount { get; private set; }
        /// <summary>最近一次換到哪一段（還沒換過是 -1）。</summary>
        public int LastScene { get; private set; } = -1;

        protected override bool OnDialogueAction(string name)
        {
            if (string.IsNullOrEmpty(name) || !name.StartsWith(ScenePrefix, StringComparison.Ordinal)) return false;
            if (!TryParseMood(name.Substring(ScenePrefix.Length), out CinemaMood mood)) return false;
            BeginSwitch(mood);
            return true;
        }

        protected override void OnFinish()
        {
            EndSwitch();
        }

        void Update()
        {
            if (_switching != null) Step(Time.deltaTime);
        }

        /// <summary>開始換段，台詞等到換好才往下。不在電影院時不換（記警告），台詞照樣往下。</summary>
        void BeginSwitch(CinemaMood mood)
        {
            EndSwitch(); // 上一次還沒換好（不應該發生：台詞會等）就先放掉
            CinemaScreen screen = FindScreen();
            if (screen == null)
            {
                Debug.LogWarning($"E18：這裡沒有電影院的銀幕，沒有換段（{MoodId(mood)}）");
                return;
            }
            _screen = screen;
            _wanted = mood;
            _jumped = false;
            _waited = 0f;
            _switching = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            DialogueBridge.Current?.ContinueAfter(_switching.Task);
            Step(0f);
        }

        /// <summary>
        /// 每一幀：銀幕自己正在淡入淡出就先等它做完 → JumpTo 下一個是這種氣氛的段落 → 等這一次的淡入淡出做完 → 台詞往下。
        /// 銀幕不見了（換地點）就不等了。
        /// </summary>
        void Step(float dt)
        {
            if (_screen == null)
            {
                EndSwitch();
                return;
            }
            _waited += dt;
            bool tooLong = _waited >= MaxWaitSeconds;
            if (!_jumped)
            {
                if (_screen.IsFading && !tooLong) return;
                int next = NextSceneWith(_screen.Scene, _wanted);
                if (next < 0)
                {
                    Debug.LogWarning($"E18：片子裡沒有「{MoodId(_wanted)}」的段落，沒有換段");
                    EndSwitch();
                    return;
                }
                _screen.JumpTo(next);
                _jumped = true;
                LastScene = next;
                SwitchCount++;
            }
            if (!_screen.IsFading) EndSwitch();
            else if (tooLong)
            {
                Debug.LogWarning($"E18：銀幕換段等了 {_waited:F0} 秒還沒做完（銀幕可能停住了），台詞先往下");
                EndSwitch();
            }
        }

        void EndSwitch()
        {
            TaskCompletionSource<bool> switching = _switching;
            _switching = null;
            _screen = null;
            switching?.TrySetResult(true);
        }

        /// <summary>現在所在地點的銀幕；不在電影院、地點已經刪掉時是 null。</summary>
        static CinemaScreen FindScreen()
        {
            LocationRoot location = LocationRoot.Current;
            return location != null ? location.GetComponentInChildren<CinemaScreen>() : null;
        }

        /// <summary>
        /// 從第 current 段往後（照順序、循環）下一個是這種氣氛的段落；只有 current 自己是這種氣氛時回傳 current（重新開始這一段）。
        /// 整卷片子都沒有這種氣氛時回傳 -1。
        /// </summary>
        public static int NextSceneWith(int current, CinemaMood mood)
        {
            int count = CinemaReel.Segments.Length;
            if (count == 0) return -1;
            for (int k = 1; k <= count; k++)
            {
                int index = ((current + k) % count + count) % count;
                if (CinemaReel.Segments[index].Mood == mood) return index;
            }
            return -1;
        }

        /// <summary>氣氛 → 台詞用的名稱（calm、bright、tense）。</summary>
        public static string MoodId(CinemaMood mood)
        {
            switch (mood)
            {
                case CinemaMood.Calm: return "calm";
                case CinemaMood.Bright: return "bright";
                default: return "tense";
            }
        }

        /// <summary>台詞用的名稱 → 氣氛。</summary>
        public static bool TryParseMood(string id, out CinemaMood mood)
        {
            foreach (CinemaMood m in (CinemaMood[])Enum.GetValues(typeof(CinemaMood)))
            {
                if (MoodId(m) != id) continue;
                mood = m;
                return true;
            }
            mood = default;
            return false;
        }

        /// <summary>
        /// 給台詞的 screen_mood()（通勤流程經過 <c>DateSpots.SceneFact</c> 接給 DialogueHost.SceneFactProvider）：
        /// 這個地點的銀幕現在的氣氛；不在電影院是空字串。其他名稱回傳 null（不是這個事件的事實）。
        /// </summary>
        public static string Fact(string name, LocationRoot location)
        {
            if (name != DialogueBridge.ScreenMoodFact) return null;
            CinemaScreen screen = location != null ? location.GetComponentInChildren<CinemaScreen>() : null;
            return screen != null ? MoodId(screen.Mood) : string.Empty;
        }
    }
}
