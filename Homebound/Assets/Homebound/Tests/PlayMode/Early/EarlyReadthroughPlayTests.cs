using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Events;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Save;
using Object = UnityEngine.Object;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 【讀本、截圖用】第八批（early）：用真的內容（Resources 的她的事）在真的 Boot 場景走五天（第 3 週星期一到星期五、聊得來），
    /// 照玩家看到的順序記下畫面上的提示、台詞、選項（Homebound/Logs/early-readthrough.md），並在每一段的地點用玩家的眼睛高度截圖
    /// （Homebound/Logs/early-shots/）。Explicit：全部的測試不會跑，要用完整的測試名稱指定。存檔指到暫存檔（不碰使用者的存檔）。
    /// <list type="number">
    /// <item>星期一（她不在你這一班）：月台，剪票口旁邊的暖暖包，買兩個、一個留給她；照平常搭回去。</item>
    /// <item>星期二（她不在）：車上，窗裡的晚餐；選「直接回家」。</item>
    /// <item>星期三（她不在）：月台那一句、照平常搭回去；街上，站前咖啡廳的黑板，把價錢記下來。</item>
    /// <item>星期四（她在）：月台巧遇的開場，問她要不要那個暖暖包。</item>
    /// <item>星期五（她在）：車上聊天的開場，說起星期三看到的咖啡廳。</item>
    /// </list>
    /// </summary>
    public class EarlyReadthroughPlayTests
    {
        const string Heroine = CharacterIds.Heroine;

        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        CommuteLoop Loop => Root.Commute;
        GameState State => Root.State;
        DialogueView View => Root.Dialogue.View;
        string _savePath;
        readonly StringBuilder _text = new StringBuilder();
        Shots _shots;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savePath = Path.Combine(Application.temporaryCachePath, "【自動測試】early_read_" + Guid.NewGuid().ToString("N") + ".json");
            SaveSlot.PathOverride = _savePath;
            PassengerCrowd.DensityOverride = null;
            StoryContent.Override = null; // 真的內容
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.FindIncludingInactive(Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            // 讀本：跑到哪裡就寫到哪裡（中途失敗也看得到前面的）
            if (_text.Length > 0)
            {
                string folder = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Logs");
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, "early-readthrough.md"), _text.ToString(), Encoding.UTF8);
                if (_shots != null) File.WriteAllText(Path.Combine(folder, "early-shots.md"), _shots.Notes, Encoding.UTF8);
            }
            if (File.Exists(_savePath)) File.Delete(_savePath);
            SaveSlot.PathOverride = null;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            StoryContent.Override = StoryCatalog.Empty;
        }

        [UnityTest, Explicit("讀本、截圖用"), Timeout(900000)]
        public IEnumerator Readthrough_FiveDays_Week3_ThreeAloneDays_ThenSheIsThere()
        {
            Assert.IsTrue(State.Story.RequirementsActive, "真的內容");
            SetHer(RelationshipStage.Chatting, 24, 9, 6);
            foreach (string fact in new[] { "likes_hot_cocoa", "likes_window_seat", "likes_lit_windows", "counts_stations", "works_product_planning", "moved_alone",
                         "likes_bright_coffee", "noticed_you_early", "sensitive_to_cold", "reads_paperbacks" })
                State.Story.Learn(fact, 0, LearnWays.Topic);
            State.Story.Earn(0, 15000, "【自動測試】前兩週存下來的錢");
            _shots = new Shots();
            yield return _shots.WarmUp(Root);
            _text.AppendLine("# 讀本：一個人的回家路（第八批 early）");
            _text.AppendLine();
            _text.AppendLine("照玩家看到的順序。這是 PlayMode 在真的 Boot 場景、真的通勤流程、真的「她的事」資料裡走一遍時記下來的（`Tests/PlayMode/Early/EarlyReadthroughPlayTests`），不是手抄的。");
            _text.AppendLine("關係：聊得來（第 3 週）。今天演哪一段用 `EarlyForce` 指定（遊戲裡照種子挑）；其他都照遊戲（日常照種子、自動事件關著，月台巧遇和車上聊天由這裡開始）。");
            _text.AppendLine("*斜體*＝旁白；**她**／**你**＝台詞；〔〕＝選項（粗體是這一次選的）；`畫面`＝畫面上的提示。截圖在 `early-shots/`（鏡頭在玩家的眼睛高度 1.5 公尺）。");
            _text.AppendLine();

            int monday = 14;
            // 星期一：她不在。月台：暖暖包
            yield return AloneDay(monday, "warmer", "星期一（她不在你這一班）：月台", new[] { "（買兩個，一個留給她）", "（等車，照平常搭回去）" }, shot: "1_platform_warmer");
            yield return RideHome(walk: true, shot: "1_street_walk");
            yield return Sleep();
            // 星期二：她不在。車上：窗裡的晚餐；直接回家
            yield return AloneDay(monday + 1, "windows", "星期二（她不在）：車上", null, shot: null);
            yield return BoardAndRideUntilEvent("2_train_windows");
            yield return Play(new[] { "（也猜猜看）", "（直接回家）" });
            yield return WaitUntil(() => Loop.Phase == CommutePhase.Room && !Root.Locations.IsTransitioning, "直接回家：到家");
            Hint();
            _shots.Take("2_room_after_go_home", Root);
            yield return Sleep();
            // 星期三：她不在。月台那一句、照平常搭回去；街上：站前咖啡廳的黑板
            yield return AloneDay(monday + 2, "cafe", "星期三（她不在）：月台那一句、街上", new[] { "（等車，照平常搭回去）" }, shot: "3_platform_home_line");
            yield return RideHome(walk: false, shot: null);
            yield return WaitForEvent(EarlyLife.Segment("cafe").EventId, "3_street_cafe");
            yield return Play(new[] { "（把價錢記在手機裡）" });
            yield return Sleep();
            // 星期四、星期五：她在
            yield return MeetDay(monday + 3, "星期四（她在你這一班）：月台巧遇", train: false);
            yield return MeetDay(monday + 4, "星期五（她在）：車上聊天", train: true);
            // 第 4 週星期一：她不在。街上：今天晚上吃什麼（自己煮）
            yield return AloneDay(monday + 7, "dinner", "第 4 週星期一（她不在）：街上", new[] { "（等車，照平常搭回去）" }, shot: null);
            yield return RideHome(walk: false, shot: null);
            yield return WaitForEvent(EarlyLife.Segment("dinner").EventId, "6_street_dinner");
            yield return Play(new[] { "（買一點菜，回家自己煮）" });
            yield return Sleep();
            // 第 4 週星期二：她在。車上聊天：說起自己煮的晚餐
            yield return MeetDay(monday + 8, "第 4 週星期二（她在）：車上聊天", train: true);
            // 第 4 週星期三：她不在，下雨。車上：沒帶傘
            yield return AloneDay(monday + 9, "rain", "第 4 週星期三（她不在、下雨）：車上", null, shot: null, rain: true);
            yield return BoardAndRideUntilEvent("8_train_rain");
            yield return Play(new[] { "（到站之後，在便利商店買一把透明傘）", "（照平常，看著窗外搭回去）" });
            yield return RideRestOfTheWay();
            yield return Sleep();

            string folder = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Logs");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "early-readthrough.md"), _text.ToString(), Encoding.UTF8);
            File.WriteAllText(Path.Combine(folder, "early-shots.md"), _shots.Notes, Encoding.UTF8);
            Debug.Log("[第八批 early] 讀本：\n" + _text);
        }

        // ---- 一天 ----

        IEnumerator AloneDay(int day, string segment, string title, string[] choices, string shot, bool rain = false)
        {
            State.Clock.Set(day, CommuteLoop.NextDayStartMinute);
            if (Loop.Phase == CommutePhase.Off) Loop.Begin();
            yield return null;
            DepartureData hers = Loop.HeroineSchedule.DepartureOn(State.Seed, day);
            DepartureData mine = Loop.Timetable.DeparturesIn(DeparturePeriod.OnTime).First(d => hers == null || d.id != hers.id);
            Section(title, day, mine, hers);
            Loop.AutoEventsEnabled = false;
            Loop.DailyForce = new CommuteLoop.DailyForcing { Habit = string.Empty, Delay = false, Doze = false, BadDay = false, Rain = rain, SheHasUmbrella = false };
            Loop.EarlyForce = new CommuteLoop.EarlyForcing { Segment = segment };
            Loop.StartDay(mine.id);
            yield return WaitForSwitch();
            Hint();
            if (choices == null) yield break;
            float deadline = Time.realtimeSinceStartup + 10f;
            while (State.ActiveEvent == null && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNotNull(State.ActiveEvent, "月台上那一段：" + Loop.LastMessage);
            if (shot != null) _shots.Take(shot, Root);
            yield return Play(choices);
        }

        IEnumerator MeetDay(int fromDay, string title, bool train)
        {
            int day = Math.Max(fromDay, State.Clock.Day);
            int start = day;
            DepartureData hers = null;
            for (; day < start + 4; day++)
            {
                if (!DailyLife.IsWeekday(day)) continue;
                hers = Loop.HeroineSchedule.DepartureOn(State.Seed, day);
                if (hers != null) break;
            }
            Assert.IsNotNull(hers, "這幾天她都沒有搭這條線");
            State.Clock.Set(day, CommuteLoop.NextDayStartMinute);
            yield return null;
            Section(title, day, hers, hers);
            Loop.AutoEventsEnabled = false;
            Loop.DailyForce = new CommuteLoop.DailyForcing { Habit = string.Empty, Delay = false, Doze = false, BadDay = false, Rain = false, Mood = Mood.Neutral };
            Loop.EarlyForce = new CommuteLoop.EarlyForcing { Segment = string.Empty };
            Loop.StartDay(hers.id);
            yield return WaitForSwitch();
            Hint();
            if (!train)
            {
                Assert.IsTrue(Root.Events.TryStartIgnoringChance(E10PlatformMeet.EventId, out string why), why);
                _text.AppendLine("`〔月台巧遇〕`");
                _text.AppendLine();
                yield return Play(new[] { "（拿出來，問她要不要）" });
            }
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            yield return Press("上車");
            if (train)
            {
                Loop.AdvanceMinutes(1);
                yield return null;
                Assert.IsTrue(Loop.TryStartTrainChat(out string why), why);
                _text.AppendLine("`〔車上找她聊天〕`");
                _text.AppendLine();
                yield return Play(Array.Empty<string>());
            }
            yield return Sleep();
        }

        IEnumerator BoardAndRideUntilEvent(string shot)
        {
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            yield return Press("上車");
            Hint();
            for (int i = 0; i < 40 && State.ActiveEvent == null; i++)
            {
                Loop.AdvanceMinutes(1);
                yield return null;
            }
            Assert.IsNotNull(State.ActiveEvent, "車上的那一段");
            if (shot != null) _shots.Take(shot, Root);
        }

        /// <summary>車上的那一段之後（照平常搭回去）：坐到住家站、下車、出站、回家。</summary>
        IEnumerator RideRestOfTheWay()
        {
            Loop.AdvanceMinutes(24 * 60);
            yield return null;
            if (State.ActiveEvent != null) yield return Play(Array.Empty<string>());
            yield return Press("下車");
            Hint();
            yield return Press("出站");
            if (View.IsChoosing)
            {
                yield return null;
                int k = View.Options.ToList().IndexOf(FlowTexts.ExitGoHome);
                Root.Router.Submit(Intent.Choose(View, Math.Max(0, k)));
                yield return WaitForSwitch();
            }
            Hint();
        }

        IEnumerator RideHome(bool walk, string shot)
        {
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            yield return Press("上車");
            Hint();
            Loop.AdvanceMinutes(24 * 60);
            yield return null;
            if (State.ActiveEvent != null) yield return Play(Array.Empty<string>());
            yield return Press("下車");
            Hint();
            yield return Press("出站");
            if (View.IsChoosing)
            {
                yield return null;
                int k = View.Options.ToList().IndexOf(FlowTexts.ExitGoHome);
                _text.AppendLine("> 選項：" + string.Join("　", View.Options.Select((o, i) => i == k ? $"**〔{o}〕**" : $"〔{o}〕")));
                _text.AppendLine();
                Root.Router.Submit(Intent.Choose(View, Math.Max(0, k)));
                yield return WaitForSwitch();
            }
            yield return WaitUntil(() => Loop.Phase == CommutePhase.Street && !Root.Locations.IsTransitioning, "到了街上");
            Hint();
            if (shot != null) _shots.Take(shot, Root);
            if (!walk) yield break;
            yield return WaitSeconds(2f);
            if (State.ActiveEvent != null) yield return Play(Array.Empty<string>());
        }

        IEnumerator Sleep()
        {
            for (int step = 0; step < 20 && Loop.Phase != CommutePhase.DaySummary; step++)
            {
                if (State.ActiveEvent != null)
                {
                    yield return Play(Array.Empty<string>());
                    continue;
                }
                // 出站時的「回家／去百貨逛逛」（不是事件的選單）：回家
                if (View.IsChoosing)
                {
                    yield return null;
                    if (View.IsChoosing)
                    {
                        int k = View.Options.ToList().IndexOf(FlowTexts.ExitGoHome);
                        Root.Router.Submit(Intent.Choose(View, Math.Max(0, k)));
                        yield return WaitForSwitch();
                    }
                    continue;
                }
                CommutePhase before = Loop.Phase;
                Loop.SkipPhase();
                yield return WaitForSwitch();
                if (before == CommutePhase.Elevator)
                {
                    float deadline = Time.realtimeSinceStartup + 10f;
                    while (Loop.Phase != CommutePhase.Room && Time.realtimeSinceStartup < deadline) yield return null;
                    yield return WaitForSwitch();
                }
            }
            Assert.AreEqual(CommutePhase.DaySummary, Loop.Phase, "一天走得完");
            _text.AppendLine("`畫面：當天總結`");
            _text.AppendLine();
            foreach (string line in Loop.Summary.Split('\n').Where(l => l.Trim().Length > 0))
                _text.AppendLine("> " + line.Trim() + "  ");
            _text.AppendLine();
            Loop.ContinueToNextDay();
            yield return null;
            // 星期五之後是星期六（可以玩的一天）：照遊戲走，在家休息，直接到星期一
            if (Loop.Phase == CommutePhase.Saturday)
            {
                yield return WaitUntil(() => View.IsChoosing && View.Options.Contains(FlowTexts.RestLabel), "星期六的選單");
                yield return null;
                Root.Router.Submit(Intent.Choose(View, View.Options.ToList().IndexOf(FlowTexts.RestLabel)));
                _text.AppendLine("`星期六：在家休息（直接到星期一）`");
                _text.AppendLine();
                yield return WaitUntil(() => Loop.Phase == CommutePhase.ChooseDeparture || Loop.Phase == CommutePhase.DaySummary, "到星期一");
                if (Loop.Phase == CommutePhase.DaySummary)
                {
                    Loop.ContinueToNextDay();
                    yield return null;
                }
            }
        }

        // ---- 記錄 ----

        void Section(string title, int day, DepartureData mine, DepartureData hers)
        {
            _text.AppendLine($"## {title}");
            _text.AppendLine();
            _text.AppendLine($"第 {day + 1} 天。你搭 {GameClock.Format(mine.departureMinute)}；她今天{(hers == null ? "沒有搭這條線" : $"搭 {GameClock.Format(hers.departureMinute)}")}。");
            _text.AppendLine();
        }

        string _lastHint = string.Empty;

        void Hint()
        {
            string hint = Loop.LastMessage;
            if (string.IsNullOrEmpty(hint) || hint == _lastHint) return;
            _lastHint = hint;
            _text.AppendLine($"`畫面：{hint}`");
            _text.AppendLine();
        }

        /// <summary>把現在（或馬上要開始）的對話演完：照順序選 choices，沒寫的選單選第一個。台詞、選項都記下來。</summary>
        IEnumerator Play(string[] choices)
        {
            var queue = new Queue<string>(choices ?? Array.Empty<string>());
            string lastEvent = State.ActiveEvent?.InstanceId;
            if (lastEvent != null) _text.AppendLine($"<!-- 事件 {State.ActiveEvent.EventId} -->");
            float deadline = Time.realtimeSinceStartup + 60f;
            int idle = 0;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                if (State.ActiveEvent != null && State.ActiveEvent.InstanceId != lastEvent)
                {
                    lastEvent = State.ActiveEvent.InstanceId;
                    _text.AppendLine($"<!-- 事件 {State.ActiveEvent.EventId} -->");
                }
                if (State.ActiveEvent == null && !Root.Dialogue.IsRunning)
                {
                    if (++idle > 5) break;
                    continue;
                }
                idle = 0;
                if (View.IsShowingLine)
                {
                    string speaker = View.Speaker, line = View.Text;
                    if (View.Continue())
                        _text.AppendLine(string.IsNullOrEmpty(speaker) ? $"*{line}*  " : $"**{speaker}**：{line}  ");
                    continue;
                }
                if (View.IsChoosing)
                {
                    yield return null;
                    if (!View.IsChoosing) continue;
                    List<string> options = View.Options.ToList();
                    int pick = 0;
                    if (queue.Count > 0)
                    {
                        int k = options.IndexOf(queue.Peek());
                        if (k >= 0)
                        {
                            pick = k;
                            queue.Dequeue();
                        }
                    }
                    _text.AppendLine();
                    _text.AppendLine("> 選項：" + string.Join("　", options.Select((o, i) => i == pick ? $"**〔{o}〕**" : $"〔{o}〕")));
                    _text.AppendLine();
                    Root.Router.Submit(Intent.Choose(View, pick));
                }
            }
            _text.AppendLine();
            Hint();
        }

        // ---- 工具 ----

        void SetHer(RelationshipStage stage, int familiarity, int affection, int trust)
        {
            List<RelationshipState> states = State.Relationships.Capture();
            RelationshipState her = states.FirstOrDefault(s => s.characterId == Heroine);
            if (her == null) states.Add(her = new RelationshipState { characterId = Heroine });
            her.stage = stage;
            her.familiarity = familiarity;
            her.affection = affection;
            her.trust = trust;
            State.Relationships.Restore(states);
        }

        IEnumerator WaitForSwitch()
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            yield return null;
            while (Root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
        }

        IEnumerator WaitSeconds(float seconds)
        {
            float until = Time.time + seconds;
            while (Time.time < until) yield return null;
        }

        IEnumerator WaitForEvent(string eventId, string shot)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while ((State.ActiveEvent == null || State.ActiveEvent.EventId != eventId) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNotNull(State.ActiveEvent, $"事件 {eventId}（{Loop.LastMessage}）");
            if (shot != null) _shots.Take(shot, Root);
        }

        IEnumerator WaitUntil(Func<bool> condition, string what)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), what);
        }

        IEnumerator Press(string label)
        {
            LocationExit exit = Loop.Exits.FirstOrDefault(e => e != null && e.InteractableName == label);
            Assert.IsNotNull(exit, $"找不到出入口「{label}」（{Loop.Phase}）");
            Assert.IsTrue(Root.Router.Submit(Intent.Press(HandSide.Right, exit)).Accepted);
            yield return WaitForSwitch();
        }

        /// <summary>【截圖用】和遊戲同樣的視角（玩家的鏡頭的位置和方向，高度至少 1.2 公尺），算到 RenderTexture 存成 PNG。</summary>
        sealed class Shots
        {
            const int Width = 1600, Height = 900;
            readonly StringBuilder _notes = new StringBuilder();
            Camera _camera;

            public string Notes => _notes.ToString();

            public IEnumerator WarmUp(GameRoot root)
            {
                var go = new GameObject("【自動測試】截圖鏡頭");
                _camera = go.AddComponent<Camera>();
                _camera.enabled = false;
                Camera game = root.Rig.Camera;
                _camera.fieldOfView = game != null ? game.fieldOfView : 60f;
                _camera.nearClipPlane = 0.05f;
                _camera.farClipPlane = 500f;
                Type type = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
                if (type != null)
                {
                    Component data = go.GetComponent(type) ?? go.AddComponent(type);
                    type.GetProperty("renderPostProcessing")?.SetValue(data, true);
                }
                for (int i = 0; i < 300; i++)
                {
                    Object.Destroy(Render(Vector3.up * 1.5f, Vector3.forward, 64, 36));
                    yield return null;
#if UNITY_EDITOR
                    if (i >= 5 && !UnityEditor.ShaderUtil.anythingCompiling) yield break;
#else
                    if (i >= 5) yield break;
#endif
                }
            }

            Texture2D Render(Vector3 eye, Vector3 forward, int width, int height)
            {
                _camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(forward, Vector3.up));
                _camera.aspect = (float)width / height;
                RenderTexture rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                RenderTexture previous = RenderTexture.active;
                try
                {
                    var request = new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = rt };
                    if (UnityEngine.Rendering.RenderPipeline.SupportsRenderRequest(_camera, request)) UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(_camera, request);
                    else
                    {
                        _camera.targetTexture = rt;
                        _camera.Render();
                        _camera.targetTexture = null;
                    }
                    RenderTexture.active = rt;
                    var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
                    texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    texture.Apply();
                    return texture;
                }
                finally
                {
                    RenderTexture.active = previous;
                    RenderTexture.ReleaseTemporary(rt);
                }
            }

            public void Take(string name, GameRoot root)
            {
                Camera game = root.Rig.Camera;
                Vector3 eye = game != null ? game.transform.position : Vector3.up * 1.5f;
                if (eye.y < 1.2f) eye.y = 1.5f;
                Vector3 forward = game != null ? game.transform.forward : Vector3.forward;
                forward.y = Mathf.Clamp(forward.y, -0.2f, 0.05f);
                Texture2D texture = Render(eye, forward.normalized, Width, Height);
                try
                {
                    string folder = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Logs", "early-shots");
                    Directory.CreateDirectory(folder);
                    File.WriteAllBytes(Path.Combine(folder, name + ".png"), texture.EncodeToPNG());
                    _notes.AppendLine($"- {name}.png：{(LocationRoot.Current != null ? LocationRoot.Current.Id : "?")}，鏡頭 ({eye.x:F2}, {eye.y:F2}, {eye.z:F2})");
                }
                finally
                {
                    Object.Destroy(texture);
                }
            }
        }
    }
}
