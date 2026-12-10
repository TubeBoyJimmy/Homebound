using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Events;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Rendering;

namespace Homebound.Runtime.DebugTools
{
    /// <summary>
    /// 除錯面板：遊戲內時間、女主角的關係數值、最近的同意紀錄、手上拿的東西、最近一次動作，
    /// 以及女主角模型的狀態（授權、表情、視線、坐或站）。
    /// 按 F1 開關；F2 換她的表情、F3 讓她坐下或站起來（只改外觀，不碰任何關係數值）。
    /// M4：F4 開始 E1（跳過機率，其他條件照樣要符合），F5 換她今天的心情（測試「好」和「現在不要」兩條路），
    /// F6 你坐著時讓座給她（正式的讓座按法還沒定，見 STATUS.md 待辦）。
    /// M5：F7 換乘客的人數（沒有乘客 → 人很少 → 有空位 → 擁擠），F8 換到下一個地點（內容清單的地點依序輪流），
    /// F9 開始通勤的一天，或跳到通勤的下一步；F11 開始這裡現在能發生的關係事件（月台巧遇、E4、E8，跳過機率）。
    /// M5 第四批：Shift+F5 熟悉度、好感、信任各 +10（只加數值，階段照樣要靠事件裡的同意）；
    /// Shift+F9 選班次時跳到期限那一天（看結局用）。Tab 開關手機（PhoneView 處理）。
    /// M5 第六批：Shift+F7 抗鋸齒／超解析度換下一檔（關 → 原生抗鋸齒 → 品質 → 平衡 → 效能；只作用在桌面的畫質，進 VR 會自動還原）；
    /// Ctrl+F7 換方法（這一檔、這台機器可用的輪流：沒有加 DLSS、FSR2 的模組時放大是 STP、FSR 1.0，原生抗鋸齒是 STP、URP 的 TAA）。
    /// F12（GameRoot 處理，不是除錯面板）切換桌面／VR。
    /// </summary>
    public class DebugOverlay : MonoBehaviour
    {
        const int ConsentLinesShown = 3;

        readonly StringBuilder _text = new StringBuilder();
        GameState _state;
        InteractionRouter _router;
        EventRunner _events;
        GUIStyle _style;

        public bool Visible { get; set; } = true;

        /// <summary>背景乘客（M5，由 GameRoot 設定）。</summary>
        public PassengerCrowd Passengers { get; set; }

        /// <summary>換地點（M5，由 GameRoot 設定）。</summary>
        public LocationSwitcher Locations { get; set; }

        /// <summary>通勤的一天（M5 第二批，由 GameRoot 設定）。</summary>
        public Commute.CommuteLoop Commute { get; set; }

        /// <summary>F11（和 VR 選單）會試的關係事件：在這裡、現在能發生的裡面，挑優先度最高的一個（E8 → 月台巧遇 → E4）。</summary>
        public static readonly string[] RelationshipEvents =
        {
            E10PlatformMeet.EventId, E4OvertimeMeet.EventId, E8ExchangeContacts.EventId, E11AfterWorkInvite.EventId,
        };

        public void Init(GameState state, InteractionRouter router, EventRunner events = null)
        {
            _state = state;
            _router = router;
            _events = events;
        }

        void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.f1Key.wasPressedThisFrame) Visible = !Visible;
            if (kb.f2Key.wasPressedThisFrame) CycleHeroineExpression();
            if (kb.f3Key.wasPressedThisFrame) ToggleHeroineSeated();
            if (kb.f4Key.wasPressedThisFrame && _events != null) _events.TryStartIgnoringChance(E1DroppedBadge.EventId, out _);
            bool shift = kb.shiftKey.isPressed;
            bool ctrl = kb.ctrlKey.isPressed;
            if (kb.f5Key.wasPressedThisFrame && _state != null)
            {
                if (ctrl && shift)
                    LastFlowMessage = _state.Relationships.StageOf(CharacterIds.Heroine) >= RelationshipStage.Dating
                        ? SetHeroineLovers(_state)
                        : SetHeroineDating(_state);
                else if (ctrl) GiveDebugMoney(_state);
                else if (shift) BoostHeroineValues(_state);
                else CycleHeroineMood(_state);
            }
            if (kb.f6Key.wasPressedThisFrame)
            {
                // 第八批 W4-B（nights）：Ctrl+F6 下一次和她搭電梯會卡住（E6）、Shift+F6 末班車上她問能不能靠一下（E5）
                if (ctrl && Commute != null) LastFlowMessage = Commute.DebugArmStuckElevator();
                else if (shift && Commute != null) LastFlowMessage = Commute.DebugStartLastTrainNight();
                else if (!ctrl && !shift && _events != null) _events.TryStartIgnoringChance(E2GiveUpSeat.EventId, out _);
            }
            if (kb.f7Key.wasPressedThisFrame && kb.ctrlKey.isPressed) CycleUpscalingMethod();
            else if (kb.f7Key.wasPressedThisFrame && shift) CycleUpscaling();
            else if (kb.f7Key.wasPressedThisFrame && _state != null) CyclePassengerDensity(Passengers, _state);
            // 超解析度只給桌面用：開著的時候切到 VR 就還原（DLSS、FSR2 在這一版沒有處理兩眼的算圖）
            if (UpscalingSettings.Current != UpscalingMode.Off && UpscalingSettings.IsVrActive) UpscalingSettings.Restore();
            if (kb.f8Key.wasPressedThisFrame && shift) ToggleCafeBar();
            else if (kb.f8Key.wasPressedThisFrame && Locations != null) Locations.TryEnter(Locations.Next(), LocationRoot.DefaultSpawnId, out _);
            if (kb.f9Key.wasPressedThisFrame && Commute != null)
            {
                if (ctrl) Commute.DebugJumpToSaturday();
                else if (shift) Commute.DebugJumpToDeadline();
                else Commute.SkipPhase();
            }
            // F10 不用：Windows 會把 F10 當成「打開選單列」，焦點會跳離遊戲畫面
            if (kb.f11Key.wasPressedThisFrame && ctrl && Commute != null) LastFlowMessage = Commute.DebugPlanSaturday();
            else if (kb.f11Key.wasPressedThisFrame && _events != null) _events.TryStartAnyIgnoringChance(RelationshipEvents);
        }

        // ---- 第八批第三波（flow）：驗收用的幾個鍵 ----

        /// <summary>Ctrl+F5 每按一次，錢包加多少（圓）。</summary>
        public const int DebugMoney = 10000;

        /// <summary>最近一次 Ctrl+F11（約好星期六）的結果，面板上顯示。</summary>
        public string LastFlowMessage { get; private set; } = string.Empty;

        /// <summary>
        /// Ctrl+Shift+F5（驗收用的捷徑）：她直接變成「曖昧」，熟悉度、好感、信任補到夠用的數字。正式玩是靠事件一步一步走到的；
        /// 這個鍵只是讓人不用玩好幾週就能試車上約她、星期六、約會、拍照。已經是曖昧以上時只補數值。
        /// 和讀檔還原階段是同一條路（不經過里程碑的同意、不發階段改變的訊號）。回傳做了什麼（面板上顯示）。
        /// </summary>
        public static string SetHeroineDating(GameState state)
        {
            List<RelationshipState> states = state.Relationships.Capture();
            RelationshipState her = states.FirstOrDefault(s => s.characterId == CharacterIds.Heroine);
            if (her == null) states.Add(her = new RelationshipState { characterId = CharacterIds.Heroine });
            if (her.stage < RelationshipStage.Dating) her.stage = RelationshipStage.Dating;
            her.familiarity = Mathf.Max(her.familiarity, DebugDatingFamiliarity);
            her.affection = Mathf.Max(her.affection, DebugDatingAffection);
            her.trust = Mathf.Max(her.trust, DebugDatingTrust);
            state.Relationships.Restore(states);
            return $"（Ctrl+Shift+F5）她現在是「曖昧」：熟 {her.familiarity}、好 {her.affection}、信 {her.trust}";
        }

        /// <summary>
        /// Ctrl+Shift+F5 再按一次（已經是曖昧）：她直接變成「戀人」（驗收用的捷徑）。讓人不用玩到告白就能看戀人才有的東西
        /// （合照時她問可不可以靠著你拍、之後戀人的日常）。不演告白、不寫回憶、不發階段改變的訊號（和讀檔還原階段是同一條路）；
        /// 好結局的倒數從路線下一次看到「戀人」的那一天開始算（<c>RouteDirector</c> 本來就這樣）。已經是戀人時只補數值。
        /// </summary>
        public static string SetHeroineLovers(GameState state)
        {
            List<RelationshipState> states = state.Relationships.Capture();
            RelationshipState her = states.FirstOrDefault(s => s.characterId == CharacterIds.Heroine);
            if (her == null) states.Add(her = new RelationshipState { characterId = CharacterIds.Heroine });
            if (her.stage < RelationshipStage.Lovers) her.stage = RelationshipStage.Lovers;
            her.familiarity = Mathf.Max(her.familiarity, DebugLoversFamiliarity);
            her.affection = Mathf.Max(her.affection, DebugLoversAffection);
            her.trust = Mathf.Max(her.trust, DebugLoversTrust);
            state.Relationships.Restore(states);
            return $"（Ctrl+Shift+F5 第二次）她現在是「戀人」：熟 {her.familiarity}、好 {her.affection}、信 {her.trust}";
        }

        /// <summary>Ctrl+Shift+F5 第二次補到的數字。</summary>
        public const int DebugLoversFamiliarity = 70;
        public const int DebugLoversAffection = 70;
        public const int DebugLoversTrust = 30;

        /// <summary>Ctrl+Shift+F5 補到的數字（照流程那一批試玩腳本用的：熟 50、好 45、信 18）。</summary>
        public const int DebugDatingFamiliarity = 50;
        public const int DebugDatingAffection = 45;
        public const int DebugDatingTrust = 18;

        /// <summary>Ctrl+F5：錢包 +<see cref="DebugMoney"/> 圓（除錯用，記在收支裡）。錢只動錢包：她的數值、回答都不變。回傳現在有多少錢。</summary>
        public static int GiveDebugMoney(GameState state)
        {
            state.Story.Earn(state.Clock.Day, DebugMoney, "除錯面板：Ctrl+F5");
            return state.Story.Money;
        }

        /// <summary>Shift+F7 輪流的順序：關 → 原生抗鋸齒 → 品質 → 平衡 → 效能 →（回到）關。</summary>
        public static readonly UpscalingMode[] UpscalingCycle =
        {
            UpscalingMode.Off, UpscalingMode.NativeAA, UpscalingMode.Quality, UpscalingMode.Balanced, UpscalingMode.Performance,
        };

        /// <summary>
        /// Shift+F7：抗鋸齒／超解析度換下一檔（關 → 原生抗鋸齒 → 品質 → 平衡 → 效能 → 關）。原生抗鋸齒用原本的解析度算圖、時間累積的方法代替 MSAA 4×；
        /// 品質以下用比較低的解析度算圖、再放大成畫面的大小。方法由 <see cref="UpscalingSettings"/> 照這台機器可用的挑（Ctrl+F7 選過的優先）。
        /// 只作用在桌面那一組畫質；套不上去的檔位跳過（例如只有 FSR 1.0 時沒有原生抗鋸齒），VR 時全部套不上去，回到「關」。
        /// 除錯用：正式的畫質選單還沒做。回傳現在的模式。
        /// </summary>
        public static UpscalingMode CycleUpscaling()
        {
            int start = System.Array.IndexOf(UpscalingCycle, UpscalingSettings.Current);
            for (int step = 1; step < UpscalingCycle.Length; step++)
            {
                UpscalingMode next = UpscalingCycle[(start + step) % UpscalingCycle.Length];
                if (next == UpscalingMode.Off) break;
                if (UpscalingSettings.Apply(next, PreferredUpscalingMethod(next))) return UpscalingSettings.Current;
            }
            UpscalingSettings.Restore();
            return UpscalingSettings.Current;
        }

        /// <summary>Ctrl+F7 選的方法（空字串＝還沒選，用優先順序的第一個）。每次進 Play Mode 清掉。</summary>
        static string s_upscalingMethod = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetUpscalingMethod()
        {
            s_upscalingMethod = "";
        }

        /// <summary>忘記 Ctrl+F7 選過的方法（回到照優先順序挑；測試用，每個測試從同一個狀態開始）。</summary>
        public static void ForgetUpscalingMethod() => s_upscalingMethod = "";

        /// <summary>Ctrl+F7 選的方法在這一檔可以用就用它，不然交給 <see cref="UpscalingSettings"/> 照優先順序挑（例如選了 TAA 之後換到放大的檔位）。</summary>
        static string PreferredUpscalingMethod(UpscalingMode mode)
        {
            return UpscalingSettings.MethodsFor(mode).Contains(s_upscalingMethod) ? s_upscalingMethod : "";
        }

        /// <summary>
        /// Ctrl+F7：方法換成這一檔下一個可用的（<see cref="UpscalingSettings.MethodsFor"/> 的順序輪流：原生抗鋸齒是 DLSS → STP → FSR2 → TAA，
        /// 不會輪到 FSR 1.0；放大的檔位是 DLSS → STP → FSR2 → FSR 1.0）。開著時馬上換；關著時在所有可用的方法裡輪流、先記著，
        /// 之後按 Shift+F7 到了能用它的檔位就用它（例如記著 FSR 1.0 時，原生抗鋸齒照樣用 STP，品質以下用 FSR 1.0）。
        /// 回傳現在選的方法（沒有可用的方法時是空字串）。
        /// </summary>
        public static string CycleUpscalingMethod()
        {
            UpscalingMode mode = UpscalingSettings.Current;
            List<string> methods = mode != UpscalingMode.Off ? UpscalingSettings.MethodsFor(mode) : AllUpscalingMethods();
            if (methods.Count == 0) return s_upscalingMethod = "";
            string current = mode != UpscalingMode.Off ? UpscalingSettings.ActiveMethod : s_upscalingMethod;
            // 還沒選過時，現在等於優先順序的第一個（按一下就換到第二個）；選過的已經不能用時從第一個開始
            int index = methods.IndexOf(string.IsNullOrEmpty(current) ? methods[0] : current);
            s_upscalingMethod = methods[(index + 1) % methods.Count];
            if (mode != UpscalingMode.Off && !UpscalingSettings.Apply(mode, s_upscalingMethod))
                UpscalingSettings.Restore();
            return s_upscalingMethod;
        }

        /// <summary>所有檔位可以用的方法（放大的清單，再加上只在原生抗鋸齒能用的），關著時 Ctrl+F7 在這裡面輪流。</summary>
        static List<string> AllUpscalingMethods()
        {
            List<string> all = UpscalingSettings.MethodsFor(UpscalingMode.Quality);
            foreach (string method in UpscalingSettings.MethodsFor(UpscalingMode.NativeAA))
                if (!all.Contains(method)) all.Add(method);
            return all;
        }

        /// <summary>抗鋸齒／超解析度每一檔在面板上的名稱。</summary>
        public static string UpscalingName(UpscalingMode mode)
        {
            switch (mode)
            {
                case UpscalingMode.NativeAA: return "原生抗鋸齒";
                case UpscalingMode.Quality: return "品質";
                case UpscalingMode.Balanced: return "平衡";
                case UpscalingMode.Performance: return "效能";
                default: return "關";
            }
        }

        /// <summary>方法在面板上的名稱（短名稱；不認得的照原樣）。</summary>
        public static string UpscalingMethodName(string method)
        {
            switch (method)
            {
                case UpscalingSettings.Dlss: return "DLSS";
                case UpscalingSettings.Fsr2: return "FSR2";
                case UpscalingSettings.Stp: return "STP";
                case UpscalingSettings.Fsr1: return "FSR 1.0";
                case UpscalingSettings.Taa: return "URP 的 TAA";
                default: return method;
            }
        }

        /// <summary>面板上「抗鋸齒／超解析度」那一行（關著、也沒有用 Ctrl+F7 選過方法時是空字串）。</summary>
        public static string UpscalingStatusLine()
        {
            UpscalingMode mode = UpscalingSettings.Current;
            if (mode != UpscalingMode.Off)
            {
                string method = UpscalingMethodName(UpscalingSettings.ActiveMethod);
                if (mode == UpscalingMode.NativeAA && UpscalingSettings.ActiveMethod == UpscalingSettings.Dlss) method += "（DLAA）";
                return $"抗鋸齒／超解析度：{UpscalingName(mode)}（{method}，算圖比例 {UpscalingSettings.RenderScaleFor(mode):F2}，MSAA 關）";
            }
            return string.IsNullOrEmpty(s_upscalingMethod) ? "" : $"抗鋸齒／超解析度：關（MSAA 4×；按 Shift+F7 打開時用 {UpscalingMethodName(s_upscalingMethod)}）";
        }

        /// <summary>
        /// F7：乘客換下一種人數，重新安排乘客（除錯用；正式的「依時段決定人數」等時鐘開始走再做）。
        /// 進行中的事件會用到座位（例如讓座）時不換，避免乘客坐到事件要用的座位。回傳新的人數。
        /// </summary>
        public static PassengerDensity? CyclePassengerDensity(PassengerCrowd crowd, GameState state)
        {
            if (crowd == null || crowd.Location == null) return null;
            if (state.ActiveEvent != null) return crowd.Density;
            var next = (PassengerDensity)(((int)crowd.TargetDensity + 1) % 4);
            crowd.Populate(crowd.Location, next, state.Seed, state.Clock.Day);
            return next;
        }

        /// <summary>Shift+F5 每按一次，熟悉度、好感、信任各加多少。</summary>
        public const int DebugBoost = 10;

        /// <summary>
        /// Shift+F5：熟悉度、好感、信任各加 <see cref="DebugBoost"/>（除錯用，來源記成「除錯」）。只加數值——
        /// 關係階段照樣只能靠事件裡被接受的里程碑同意前進（R4），所以這個鍵沒辦法跳過任何一次同意；
        /// 它只是讓你不用玩很多天，就能看到後面階段的事件（例如好感到了，車上才會出現下班後的邀約）。
        /// </summary>
        public static RelationshipState BoostHeroineValues(GameState state)
        {
            state.Relationships.Apply(CharacterIds.Heroine, new RelationshipDelta(DebugBoost, DebugBoost, DebugBoost),
                ChangeSource.Debug, "除錯面板：Shift+F5");
            return state.Relationships.Get(CharacterIds.Heroine);
        }

        static readonly Mood[] MoodOrder = { Mood.Neutral, Mood.Happy, Mood.Tired, Mood.Stressed };

        /// <summary>
        /// Shift+F8：在咖啡廳裡開放／關閉吧台（矮門打開、吧台裡面走得進去；M5 第五批的除錯鍵，正式的時機由事件決定）。
        /// 回傳做了什麼（不在咖啡廳時說明原因）。
        /// </summary>
        public string ToggleCafeBar()
        {
            CafeBar bar = CafeBar.Current;
            if (bar == null) return "這裡不是咖啡廳";
            bool open = !bar.IsOpen;
            return bar.SetOpen(open, out string why) ? (open ? "吧台開放了（矮門打開）" : "吧台關起來了") : "關不了：" + why;
        }

        /// <summary>F5：女主角換下一種心情（除錯用；正式的每日心情在 M5 決定）。回傳新的心情。</summary>
        public static Mood CycleHeroineMood(GameState state)
        {
            Mood current = state.Relationships.Get(CharacterIds.Heroine).mood;
            Mood next = MoodOrder[(System.Array.IndexOf(MoodOrder, current) + 1) % MoodOrder.Length];
            state.Relationships.SetMood(CharacterIds.Heroine, next);
            return next;
        }

        /// <summary>F2：女主角換下一個表情（只換模型支援的）。</summary>
        public static FaceExpression? CycleHeroineExpression()
        {
            CharacterActor heroine = CharacterActor.Find(CharacterIds.Heroine);
            if (heroine == null || heroine.Face == null) return null;
            return heroine.Face.CycleNext();
        }

        /// <summary>F3：女主角坐到離她最近的空座位，或從座位站起來。回傳她現在是否坐著。</summary>
        public static bool ToggleHeroineSeated()
        {
            CharacterActor heroine = CharacterActor.Find(CharacterIds.Heroine);
            if (heroine == null || heroine.Body == null) return false;
            CharacterBody body = heroine.Body;
            if (body.IsSeated)
            {
                body.StandUp(animate: true);
                return false;
            }
            Vector3 here = heroine.transform.position;
            SeatSpot seat = Object.FindObjectsByType<SeatSpot>()
                .Where(s => !s.IsOccupied)
                .OrderBy(s => Vector3.Distance(s.SeatCenter, here))
                .FirstOrDefault();
            if (seat == null) return false;
            body.SitOn(seat, animate: true);
            return true;
        }

        /// <summary>面板上顯示的文字（測試也用這個檢查內容）。</summary>
        public string BuildText()
        {
            _text.Clear();
            if (_state == null) return "（GameState 尚未建立）";

            GameClock clock = _state.Clock;
            _text.AppendLine($"Day {clock.Day}（{WeekdayName(clock.Weekday)}）{GameClock.Format(clock.MinuteOfDay)}");

            RelationshipState r = _state.Relationships.Get(CharacterIds.Heroine);
            _text.AppendLine($"女主角：{StageName(r.stage)}　熟悉度 {r.familiarity}　好感 {r.affection}　信任 {r.trust}　心情 {MoodName(r.mood)}");
            AppendRoute(r);
            AppendStory(r);

            IReadOnlyList<ConsentResolution> log = _state.Consent.Log;
            if (log.Count == 0) _text.AppendLine("同意紀錄：（無）");
            for (int i = System.Math.Max(0, log.Count - ConsentLinesShown); i < log.Count; i++)
                _text.AppendLine("同意紀錄：" + log[i]);

            if (_router != null)
            {
                IGrabbable held = _router.HeldIn(HandSide.Right);
                _text.AppendLine($"右手：{(held == null ? "（空）" : held.InteractableName)}　{(_router.IsSeated ? "坐著" : "站著")}");
                if (_router.LastResult.HasValue) _text.AppendLine("最近的動作：" + _router.LastResult.Value);
            }

            AppendHeroineModel();
            AppendEvent();
            if (Locations != null && Locations.Current != null)
            {
                LocationDefinition d = Locations.Current.Definition;
                string where = d != null ? $"{d.displayName}（{d.id}，{d.privacy}）" : Locations.Current.Id;
                _text.AppendLine($"地點：{where}" + (Locations.LastMessage.StartsWith("不能") ? "　" + Locations.LastMessage : ""));
            }
            if (Commute != null && Commute.Phase != Homebound.Runtime.Commute.CommutePhase.Off)
            {
                string train = Commute.Plan != null
                    ? $"　{GameClock.Format(Commute.Plan.Departure.departureMinute)} 發車　第 {Commute.Station + 1}/{Commute.Plan.StationCount} 站{(Commute.AtStation ? "（停車中）" : "")}　{(Commute.Plan.HeroineRides ? "她搭同一班" : "她不在這班")}"
                    : string.Empty;
                _text.AppendLine($"通勤：{Homebound.Runtime.Commute.CommuteLoop.PhaseName(Commute.Phase)}{train}");
            }
            if (Passengers != null)
                _text.AppendLine($"乘客：{PassengerCrowd.DisplayName(Passengers.Density)}，{Passengers.Count} 人" +
                    (Passengers.TargetDensity != Passengers.Density ? $"（設定：{PassengerCrowd.DisplayName(Passengers.TargetDensity)}）" : ""));
            string upscaling = UpscalingStatusLine();
            if (upscaling.Length > 0) _text.AppendLine(upscaling);
            if (Homebound.Runtime.Audio.AudioService.Current != null) _text.AppendLine(Homebound.Runtime.Audio.AudioService.Current.DebugLine());

            _text.Append("按鍵：點畫面鎖定游標／Esc 選單　WASD 移動　E 動作　F 放開　Q 揮手　F1 面板　F2 她的表情　F3 她坐下／站起　F4 開始 E1　F5 她的心情　F6 讓座　F7 乘客人數　F8 換地點　F9 通勤的下一步　F11 關係事件　F12 桌面／VR　Tab 手機　Shift+F5 數值 +10　Shift+F7 抗鋸齒／超解析度　Ctrl+F7 換方法　Shift+F8 開關咖啡廳的吧台　Shift+F9 跳到期限那天（選班次時）　Ctrl+F5 錢 +10,000　Ctrl+Shift+F5 她直接變成曖昧（驗收用）　Ctrl+F9 跳到星期六（選班次時）　Ctrl+F11 約好這個星期六（照樣要她答應；再按換去處）　Ctrl+F6 下一次和她搭電梯會卡住（E6，只跳過機率）　Shift+F6 末班車上她問能不能靠一下（E5，條件照樣要符合）");
            return _text.ToString();
        }

        /// <summary>路線（M5 第四批）：戒心和躲你、今天的同行、結局、期限。</summary>
        void AppendRoute(RelationshipState r)
        {
            RouteDirector route = _state.Route;
            string avoid;
            switch (route.AvoidanceOf(CharacterIds.Heroine))
            {
                case Avoidance.OtherCar: avoid = $"　她在躲你：換車廂（還有 {r.avoidDaysLeft} 天）"; break;
                case Avoidance.OtherTrain: avoid = $"　她在躲你：換班次（還有 {r.avoidDaysLeft} 天）"; break;
                case Avoidance.Gone: avoid = "　她不再出現"; break;
                default: avoid = string.Empty; break;
            }
            CompanionPlan plan = _state.Company.Current;
            string company = plan != null ? $"　同行：{plan.DestinationId}（{plan.RequestId}）" : string.Empty;
            string ending;
            switch (route.Ending)
            {
                case Ending.Good: ending = $"　結局：好（第 {route.EndingDay + 1} 天）"; break;
                case Ending.Normal: ending = $"　結局：普通（第 {route.EndingDay + 1} 天）"; break;
                case Ending.Bad: ending = $"　結局：壞（第 {route.EndingDay + 1} 天）"; break;
                default: ending = $"　期限：第 {route.Settings.deadlineWeek} 週星期五（第 {route.Settings.DeadlineDay + 1} 天）"; break;
            }
            _text.AppendLine($"路線：戒心 {r.wariness}／{route.Settings.warinessThreshold}　躲過 {r.strikes} 次{avoid}{company}{ending}");
        }

        /// <summary>
        /// 她的事（第八批）：錢、知道幾件事（深的幾件）、回憶幾筆（難忘幾筆）、告白還缺什麼；最近一次約會的分數明細（每一項）。
        /// </summary>
        void AppendStory(RelationshipState r)
        {
            StoryState story = _state.Story;
            string confess = story.MissingFor("confess");
            string gate = !story.RequirementsActive ? "（沒有她的事的資料：里程碑多的條件不算）"
                : confess.Length == 0 ? "　告白：可以開口" : $"　告白還缺：{MissingName(confess)}";
            _text.AppendLine($"她的事：錢 {story.Money} 圓　知道 {story.KnownCount} 件（深 {story.KnownDeepCount}）　回憶 {story.MemoryCount} 筆" +
                $"（難忘 {story.CountMemories(MemoryKind.Unforgettable)}）　好感裡的禮物 {r.giftAffection}{gate}");
            DateScore last = story.LastDate;
            if (story.CurrentDate != null) _text.AppendLine($"約會中：{story.CurrentDate.VenueId}　做了 {string.Join("、", story.CurrentDate.Activities)}　用上 {story.CurrentDate.UsedFacts.Count} 件"
                + (Commute != null && Commute.CurrentActivitySpot != null ? $"　活動點：{Commute.CurrentActivityId}" : string.Empty));
            else if (last != null && last.Day == _state.Clock.Day) _text.AppendLine("今天的約會：" + last.Describe());
            // 第八批第三波：包包、星期六的約
            if (story.Inventory.Count > 0)
            {
                var names = new List<string>();
                foreach (string id in story.Inventory) names.Add(story.Catalog.Item(id)?.Name ?? id);
                _text.AppendLine($"包包：{string.Join("、", names)}");
            }
            if (story.SaturdayPlanDay >= 0) _text.AppendLine($"星期六的約：第 {story.SaturdayPlanDay + 1} 天，{story.SaturdayPlanVenue}");
            if (LastFlowMessage.Length > 0) _text.AppendLine("除錯：" + LastFlowMessage);
        }

        static string MissingName(string missing)
        {
            switch (missing)
            {
                case StoryState.MissingFacts: return "知道的事（或深的事）";
                case StoryState.MissingMemories: return "回憶（或難忘的約會）";
                case StoryState.MissingAffection: return "好感";
                case StoryState.MissingTrust: return "信任";
                default: return missing;
            }
        }

        void AppendHeroineModel()
        {
            CharacterActor heroine = CharacterActor.Find(CharacterIds.Heroine);
            if (heroine == null)
            {
                _text.AppendLine("女主角模型：（還沒出現）");
                return;
            }
            if (heroine.IsPlaceholder)
            {
                _text.AppendLine("女主角模型：膠囊佔位（找不到模型檔）");
                return;
            }
            ModelLicense license = heroine.License;
            string title = license != null ? $"{license.format}「{license.title}」" : "（讀不到 meta）";
            _text.AppendLine($"女主角模型：{title}　授權：性相關用途 {ModelLicenseReader.DescribeSexualUsage(license)}"
                + (license != null ? $"、使用者 {license.allowedUsers}" : ""));
            foreach (string warning in heroine.LicenseWarnings) _text.AppendLine("授權警告：" + warning);
            _text.AppendLine($"女主角動作：{(heroine.Body.IsSeated ? "坐著" : "站著")}　表情 {ExpressionName(heroine.Face.Current)}　視線 {GazeName(heroine.Gaze.State)}");
        }

        void AppendEvent()
        {
            if (_events == null) return;
            EventSession active = _state.ActiveEvent;
            string dialogue = DialogueBridge.Current != null ? "（對話中）" : string.Empty;
            _text.AppendLine(active != null ? $"事件：{active.InstanceId}{dialogue}" : "事件：（無）");
            if (_events.LastMessage.Length > 0) _text.AppendLine("除錯：" + _events.LastMessage);
        }

        static string ExpressionName(FaceExpression expression)
        {
            switch (expression)
            {
                case FaceExpression.Happy: return "開心";
                case FaceExpression.Surprised: return "驚訝";
                case FaceExpression.Sad: return "難過";
                case FaceExpression.Angry: return "生氣";
                case FaceExpression.Relaxed: return "放鬆";
                default: return "平常";
            }
        }

        static string GazeName(CharacterGaze.Phase phase)
        {
            switch (phase)
            {
                case CharacterGaze.Phase.LookingBack: return "看著你";
                case CharacterGaze.Phase.Cooldown: return "剛移開";
                default: return "看前方";
            }
        }

        void OnGUI()
        {
            if (!Visible) return;
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.box)
                {
                    alignment = TextAnchor.UpperLeft,
                    fontSize = 14,
                    wordWrap = true,
                    padding = new RectOffset(8, 8, 6, 6),
                };
            }
            Vector2 screen = UiScale.Apply();
            string text = BuildText();
            float width = Mathf.Min(700f, screen.x - 20f);
            float height = _style.CalcHeight(new GUIContent(text), width);
            GUI.Box(new Rect(10f, 10f, width, height), text, _style);
        }

        static string WeekdayName(Weekday weekday)
        {
            switch (weekday)
            {
                case Weekday.Monday: return "一";
                case Weekday.Tuesday: return "二";
                case Weekday.Wednesday: return "三";
                case Weekday.Thursday: return "四";
                case Weekday.Friday: return "五";
                case Weekday.Saturday: return "六";
                default: return "日";
            }
        }

        static string StageName(RelationshipStage stage)
        {
            switch (stage)
            {
                case RelationshipStage.Recognized: return "認得臉";
                case RelationshipStage.Acquaintance: return "點頭之交";
                case RelationshipStage.Chatting: return "聊得來";
                case RelationshipStage.Friends: return "朋友";
                case RelationshipStage.Dating: return "曖昧";
                default: return "戀人";
            }
        }

        static string MoodName(Mood mood)
        {
            switch (mood)
            {
                case Mood.Happy: return "開心";
                case Mood.Tired: return "疲累";
                case Mood.Stressed: return "壓力大";
                default: return "普通";
            }
        }
    }
}
