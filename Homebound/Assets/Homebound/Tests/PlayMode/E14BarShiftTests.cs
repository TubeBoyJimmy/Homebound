using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Barista;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Events;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Player;
using Homebound.Runtime.Save;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// M5 第五批：「一日店長」（E14）。前三次咖啡廳約會之後，她在約會裡提議借吧台；你答應 → 淡出開店（你站進吧台、她坐到吧台椅）→
    /// 你端三杯、她照每一杯的結果說話 → 收工（淡出收店）→ 照常離開。也測婉拒、提早按鈴、進行中不能直接走。
    /// 這裡的杯子是測試直接設定結果、再經過意圖路由器放到出杯位置的；真的把一杯做出來的每個步驟在 BaristaPlayTests。
    /// 兩個檢查：整段沒有接觸（戒心不變）；沒有任何「被看到」的判斷（這個事件根本不看其他客人）。
    /// </summary>
    public class E14BarShiftTests
    {
        const string Heroine = CharacterIds.Heroine;
        const string AskFirstDate = "車站前那家咖啡廳好像開到很晚。下車之後，要不要一起去坐一下？";
        const string HowWasToday = "今天過得怎麼樣？";
        const string AcceptShift = "好啊，試試看。";
        const string DeclineShift = "今天先不要，下次吧。";
        const string CookAgain = "下次再煮給你喝。";
        const string AnotherMachine = "換另一台機器，再一杯義式。";
        const string WhatWouldYouLike = "你想喝什麼？";

        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        CommuteLoop Loop => Root.Commute;
        GameState State => Root.State;
        DialogueView View => Root.Dialogue.View;
        RelationshipState Her => State.Relationships.Get(Heroine);
        string _savePath;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savePath = Path.Combine(Application.temporaryCachePath, "【自動測試】barshift_" + System.Guid.NewGuid().ToString("N") + ".json");
            SaveSlot.PathOverride = _savePath;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.FindIncludingInactive(Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            if (File.Exists(_savePath)) File.Delete(_savePath);
            SaveSlot.PathOverride = null;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
        }

        // ---- 步驟 ----

        IEnumerator WaitForSwitch()
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            yield return null;
            while (Root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(Root.Locations.IsTransitioning, "換地點（或淡出淡入）應該在幾秒內完成");
        }

        IEnumerator Press(string label)
        {
            LocationExit exit = Loop.Exits.FirstOrDefault(e => e != null && e.InteractableName == label);
            Assert.IsNotNull(exit, $"找不到出入口「{label}」（{Loop.Phase}）");
            Assert.IsTrue(Root.Router.Submit(Intent.Press(HandSide.Right, exit)).Accepted);
            yield return WaitForSwitch();
        }

        IEnumerator WaitUntil(System.Func<bool> condition, string what)
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), what);
        }

        /// <summary>一直按「繼續」，直到 condition 成立。看過的台詞加進 seen。</summary>
        IEnumerator ContinueUntil(System.Func<bool> condition, List<string> seen, string what)
        {
            float deadline = Time.realtimeSinceStartup + 15f;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                if (condition()) yield break;
                if (View.IsShowingLine)
                {
                    string line = View.Text;
                    if (View.Continue()) seen.Add(line);
                }
            }
            Assert.Fail(what + "。看過的台詞：" + string.Join("／", seen));
        }

        /// <summary>等選項出現，選這一個（經過意圖路由器）。</summary>
        IEnumerator Choose(string option, List<string> seen)
        {
            yield return ContinueUntil(() => View.IsChoosing, seen, $"應該要出現選項「{option}」");
            yield return null; // 選項出現的那一幀不能選
            int index = View.Options.ToList().IndexOf(option);
            Assert.GreaterOrEqual(index, 0, $"選項裡沒有「{option}」：{string.Join("／", View.Options)}");
            IntentResult result = Root.Router.Submit(Intent.Choose(View, index));
            Assert.IsTrue(result.Accepted, result.ToString());
        }

        IEnumerator WaitForEventToEnd(List<string> seen)
        {
            yield return ContinueUntil(() => State.ActiveEvent == null && !Root.Dialogue.IsRunning, seen, "事件應該要結束");
        }

        /// <summary>直接設定她的關係（只測這一段；正式的階段只能經過里程碑前進）。</summary>
        void SetHer(RelationshipStage stage, int familiarity, int affection)
        {
            List<RelationshipState> states = State.Relationships.Capture();
            RelationshipState her = states.FirstOrDefault(s => s.characterId == Heroine);
            if (her == null) states.Add(her = new RelationshipState { characterId = Heroine });
            her.stage = stage;
            her.familiarity = familiarity;
            her.affection = affection;
            her.trust = 0;
            her.wariness = 0;
            her.strikes = 0;
            her.avoidDaysLeft = 0;
            State.Relationships.Restore(states);
        }

        /// <summary>
        /// 走到「之後的約會」裡她提議借吧台的那個選項之前：已經約會過三次（旗標直接設），今天在車上問她、她答應 →
        /// 住家站 → 咖啡廳 → 坐下 → 約會的對話。回傳時約會的事件還在進行。
        /// </summary>
        IEnumerator DateUntilTheUsualTalk(List<string> seen)
        {
            Assert.IsNotNull(Root.Content.FindLocation(CommuteLoop.CafeId), "內容清單裡沒有咖啡廳（cafe）");
            SetHer(RelationshipStage.Friends, 15, 12);
            foreach (string flag in new[] { "date_1", "date_2", "date_3" }) State.Relationships.SetFlag(Heroine, flag);
            DepartureData hers = null;
            for (int day = State.Clock.Day; day < State.Clock.Day + 42 && hers == null; day++)
            {
                hers = Loop.HeroineSchedule.DepartureOn(State.Seed, day);
                if (hers != null) State.Clock.Set(day, CommuteLoop.NextDayStartMinute);
            }
            Assert.IsNotNull(hers, "六週內找不到她搭車的日子");
            if (Loop.Phase == CommutePhase.Off) Loop.Begin();
            Loop.AutoEventsEnabled = false;
            Loop.StartDay(hers.id);
            yield return WaitForSwitch();
            State.Relationships.SetMood(Heroine, Mood.Neutral);
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            yield return Press("上車");
            Assert.IsTrue(Root.Events.TryStartIgnoringChance(E11AfterWorkInvite.EventId, out string why), why);
            yield return Choose(AskFirstDate, seen);
            yield return WaitForEventToEnd(seen);
            Assert.IsNotNull(State.Company.Current, "她答應了：今天有同行。看過的台詞：" + string.Join("／", seen));
            Loop.AdvanceMinutes(24 * 60);
            yield return Press("下車");
            yield return Press("出站");
            Assert.AreEqual(CommuteLoop.CafeId, Root.Location.Id);
            SeatSpot mine = Root.Location.GetComponentsInChildren<SeatSpot>().FirstOrDefault(s => s.name == CommuteLoop.CafePlayerSeatName);
            Assert.IsNotNull(mine, "咖啡廳要有你的座位");
            Assert.IsTrue(Root.Router.Submit(Intent.Sit(mine)).Accepted);
            yield return WaitUntil(() => State.ActiveEvent != null, "約會的事件應該要開始（" + Loop.LastMessage + "）");
            Assert.AreEqual(E12CafeDate.EventId, State.ActiveEvent.EventId);
            yield return Choose(HowWasToday, seen);
        }

        /// <summary>你答應之後：等淡出開店、事件開始、開場說完，回傳時她在等第一杯。</summary>
        IEnumerator OpenTheBar(List<string> seen)
        {
            yield return Choose(AcceptShift, seen);
            yield return ContinueUntil(() => State.ActiveEvent != null && State.ActiveEvent.EventId == E14BarShift.EventId, seen,
                "一日店長的事件應該要開始（" + Loop.LastMessage + "）");
            var shift = Root.Events.ActiveScript as E14BarShift;
            Assert.IsNotNull(shift);
            yield return ContinueUntil(() => shift.WaitingForDrink, seen, "開場說完之後，應該在等你端咖啡");
        }

        static DrinkResult Drink(DrinkKind kind, DrinkGrade grade, DrinkTaste taste, DrinkNotes notes)
        {
            return kind == DrinkKind.Espresso
                ? new DrinkResult(kind, grade, taste, notes, 18f, 36f, 28f, 1f)
                : new DrinkResult(kind, grade, taste, notes, 15f, 240f, 165f, 1f);
        }

        /// <summary>把一杯（結果由測試設定）拿起來、放到出杯位置；等她說完，回傳她這一輪說的話。</summary>
        IEnumerator Serve(Cup cup, DrinkResult result, string source, List<string> seen, System.Func<bool> until)
        {
            CafeBar bar = CafeBar.Current;
            cup.AddLiquid(result.Kind == DrinkKind.Espresso ? 36f : 180f, result.Kind);
            cup.SetResult(result, source);
            IntentResult grab = Root.Router.Submit(Intent.Grab(HandSide.Right, cup));
            Assert.IsTrue(grab.Accepted, grab.ToString());
            IntentResult put = Root.Router.Submit(Intent.Offer(HandSide.Right, bar.Station.ServingSpots[0].Socket));
            Assert.IsTrue(put.Accepted, put.ToString());
            _from = seen.Count;
            yield return ContinueUntil(until, seen, "她喝完這一杯之後應該往下走");
            _said = string.Join("／", seen.Skip(_from));
        }

        int _from;
        string _said;

        // ---- 測試 ----

        [UnityTest]
        public IEnumerator Accept_BarOpens_SheSitsAtTheCounter_ThreeCups_SheReactsToEach_ThenTheBarCloses()
        {
            var seen = new List<string>();
            yield return DateUntilTheUsualTalk(seen);
            yield return ContinueUntil(() => View.IsChoosing, seen, "她應該提議借吧台");
            Assert.IsTrue(seen.Any(l => l.Contains("當一天店長")), "第一次的提議。看過的台詞：" + string.Join("／", seen));
            (int f, int a, int t, int w) before = (Her.familiarity, Her.affection, Her.trust, Her.wariness);
            yield return OpenTheBar(seen);

            CafeBar bar = CafeBar.Current;
            var shift = (E14BarShift)Root.Events.ActiveScript;
            Assert.IsTrue(bar.IsOpen, "吧台的矮門打開了");
            Assert.IsTrue(CafeBar.InsideBar(Root.Rig.Body.position), "你站在吧台裡面");
            Assert.IsFalse(Root.Router.IsSeated, "你站著");
            CharacterActor her = CharacterActor.Find(Heroine);
            Assert.IsNotNull(her, "她在場");
            if (her.Body != null) Assert.AreSame(bar.HeroineSeat, her.Body.Seat, "她坐在吧台椅上");
            Transform bell = bar.Station.transform.Find(E14BarShift.BellName);
            Assert.IsNotNull(bell, "檯面上有收工的鈴");
            // 桌面：站在開店時的位置，準心對得到鈴（它是唯一的提早收工的方法，不能被水壺、機器擋住，也不能太遠）
            Physics.SyncTransforms();
            Vector3 eye = Root.Rig.Camera.transform.position;
            Vector3 bellCentre = bell.GetComponent<Collider>().bounds.center;
            Assert.LessOrEqual(Vector3.Distance(eye, bellCentre), DesktopAim.Reach, "鈴在準心搆得到的距離內");
            IInteractable aimed = DesktopAim.FindTarget(new Ray(eye, bellCentre - eye));
            Assert.AreSame(bell.GetComponent<PressButton>(), aimed, "從吧台裡對準鈴，準心對到的就是鈴（沒有被別的東西擋住）");
            ServingSpot spot = bar.Station.ServingSpots[0];
            Assert.Greater(Vector3.Distance(bell.position, her.transform.position), 0.45f, "鈴離她夠遠（按鈴的手不會碰到她）");
            Assert.AreEqual(DrinkTasting.WantEspresso, DrinkTasting.Next, "第一杯她想喝義式");

            // 第一杯：撥桿那台做的、很棒的義式
            Cup first = bar.Station.Cups[0];
            yield return Serve(first, Drink(DrinkKind.Espresso, DrinkGrade.Great, DrinkTaste.Balanced, DrinkNotes.GoodPreinfusion), DrinkSources.Strada,
                seen, () => shift.WaitingForDrink);
            StringAssert.Contains("拿出去賣也沒問題", _said);
            StringAssert.Contains("我有偷看", _said);
            StringAssert.Contains("我想喝手沖", _said);
            Assert.IsFalse(first.HasDrink, "她喝完了");
            Assert.IsNull(spot.Cup, "空杯收回去了，出杯位置空著");
            Assert.AreEqual(1, DrinkTasting.Served);

            // 第二杯：不錯、偏酸的手沖
            Cup mug = bar.Station.Cups[bar.Station.Cups.Count - 1];
            yield return Serve(mug, Drink(DrinkKind.PourOver, DrinkGrade.Good, DrinkTaste.Sour, DrinkNotes.None), DrinkSources.PourOver,
                seen, () => View.IsChoosing);
            StringAssert.Contains("偏酸", _said);
            // 吧台第二輪 B 段：吧台有牛奶，最後一杯她先問你推薦什麼；這一次選「另一台義式」（和以前一樣的第三杯）
            StringAssert.Contains("有推薦的嗎", _said, "吧台有牛奶：最後一杯她問你推薦什麼");
            int asked = seen.Count;
            yield return Choose(AnotherMachine, seen);
            yield return ContinueUntil(() => shift.WaitingForDrink, seen, "選了另一台義式之後，她等第三杯");
            _said = string.Join("／", seen.Skip(asked));
            StringAssert.Contains("有拉桿的機器", _said, "第一杯是撥桿那台做的，所以最後一杯她想看拉桿那台");
            Assert.AreEqual(DrinkSources.Leva, DrinkTasting.Next);

            // 第三杯：她點拉桿那台，你端的是撥桿那台做壞的（流太快）——她照樣喝，不扣分
            yield return Serve(first, Drink(DrinkKind.Espresso, DrinkGrade.Poor, DrinkTaste.Sour, DrinkNotes.TooFast), DrinkSources.Strada,
                seen, () => View.IsChoosing);
            StringAssert.Contains("另一台做的吧", _said);
            StringAssert.Contains("好酸", _said);
            StringAssert.Contains("三杯都喝完了", _said);
            yield return Choose(CookAgain, seen);
            yield return WaitForEventToEnd(seen);

            Assert.AreEqual(before.f + 1, Her.familiarity, "收工時加一次分（熟悉度）");
            Assert.AreEqual(before.a + 2, Her.affection, "好感");
            Assert.AreEqual(before.t + 1, Her.trust, "信任");
            Assert.AreEqual(before.w, Her.wariness, "整段沒有接觸：戒心不變");
            Assert.IsTrue(State.Relationships.HasFlag(Heroine, "bar_unlocked"));

            // 收店：淡出、你回到客席那一側、矮門關上、鈴收走
            yield return WaitUntil(() => !E14BarShift.InProgress, "收店應該在幾秒內完成");
            yield return null;
            Assert.IsFalse(bar.IsOpen, "矮門關上了");
            Assert.IsFalse(CafeBar.InsideBar(Root.Rig.Body.position), "你在客席那一側");
            Assert.IsNull(bar.Station.transform.Find(E14BarShift.BellName), "鈴收走了");
            Assert.IsNotNull(CharacterActor.Find(Heroine), "她還在");
            Assert.IsNull(Root.Router.HeldIn(HandSide.Right));

            // 照常離開：送她到路口
            yield return Press("離開");
            Assert.AreEqual(CommutePhase.Farewell, Loop.Phase, Loop.LastMessage);
        }

        /// <summary>
        /// 吧台第二輪 B 段（設計 §2.8）：第三杯她問「店長，有推薦的嗎？」→ 你問她想喝什麼 → 熱可可（<c>&lt;&lt;order_next "hot_cocoa"&gt;&gt;</c>）→
        /// 端上一杯很棒的熱可可（成分照店裡的做法：兩匙可可粉、一點熱水攪成糊、蒸好的牛奶）→ 她捧著喝、說不會太甜 → 收工時「今天的最後一杯，是熱可可」、
        /// 告訴你星期六可以來幫忙（只說一次）。戒心不變、加分和以前一樣（不加新的 relate）。
        /// 測試用的「她的事」是空的資料（現有的 PlayMode 測試都這樣），所以「記得」的選項（熱可可，對吧？那一晚的熱可可）不會出現：那兩個在 EditMode 檢查台詞的結構。
        /// </summary>
        [UnityTest]
        public IEnumerator ThirdCup_SheAsksForARecommendation_HotCocoa_SheReacts_AndTellsYouAboutSaturdays()
        {
            var seen = new List<string>();
            yield return DateUntilTheUsualTalk(seen);
            yield return ContinueUntil(() => View.IsChoosing, seen, "她應該提議借吧台");
            (int f, int a, int t, int w) before = (Her.familiarity, Her.affection, Her.trust, Her.wariness);
            yield return OpenTheBar(seen);
            CafeBar bar = CafeBar.Current;
            var shift = (E14BarShift)Root.Events.ActiveScript;
            Assert.IsTrue(BaristaYarnActions.BarHasMilk(), "咖啡廳的吧台有牛奶冰箱，裡面有牛奶");

            Cup first = bar.Station.Cups[0];
            yield return Serve(first, Drink(DrinkKind.Espresso, DrinkGrade.Good, DrinkTaste.Balanced, DrinkNotes.None), DrinkSources.Strada, seen, () => shift.WaitingForDrink);
            Cup second = bar.Station.Cups[bar.Station.Cups.Count - 1];
            yield return Serve(second, Drink(DrinkKind.PourOver, DrinkGrade.Good, DrinkTaste.Balanced, DrinkNotes.None), DrinkSources.PourOver, seen, () => View.IsChoosing);
            StringAssert.Contains("最後一杯……店長，有推薦的嗎？", _said);
            int asked = seen.Count;
            yield return Choose(WhatWouldYouLike, seen);
            yield return ContinueUntil(() => shift.WaitingForDrink, seen, "她說了想喝什麼之後等第三杯");
            string answer = string.Join("／", seen.Skip(asked));
            StringAssert.Contains("熱可可。我是不是很好猜？", answer, "不知道她喜歡熱可可：她自己說出來");
            Assert.AreEqual(DrinkMenu.HotCocoa, DrinkTasting.Next, "<<order_next \"hot_cocoa\">>：下一杯是熱可可");
            StringAssert.DoesNotContain("有拉桿的機器", answer, "說好熱可可之後，不再宣布另一台義式");

            // 第三杯：一杯很棒的熱可可（成分照店裡的做法；評分由 DrinkBuild 算，不是測試直接給的）
            MilkSettings milk = bar.Station.Milk;
            Cup mug = bar.Station.Cups[BaristaLayout.CupCount];
            mug.AddCocoa(milk.CocoaRecipeG);
            mug.AddHotWater(milk.cocoaPasteWaterG);
            mug.Stir(milk.cocoaStirTurns + 2f);
            mug.AddMilk(new MilkPour(200f, 30f, 62f, 0.9f, 0.9f, 0f, true));
            Assert.AreEqual(DrinkKind.HotCocoa, mug.Result.Kind, mug.Built?.ToString());
            Assert.AreEqual(DrinkGrade.Great, mug.Result.Grade, mug.Built?.ToString());
            Assert.IsTrue(Root.Router.Submit(Intent.Grab(HandSide.Right, mug)).Accepted);
            Assert.IsTrue(Root.Router.Submit(Intent.Offer(HandSide.Right, bar.Station.ServingSpots[0].Socket)).Accepted);
            int third = seen.Count;
            yield return ContinueUntil(() => View.IsChoosing, seen, "喝完第三杯、收工的選項");
            string said = string.Join("／", seen.Skip(third));
            StringAssert.Contains("把冰冰的手貼在上面", said, "她兩隻手捧著熱可可");
            StringAssert.Contains("……好喝。不會太甜。", said);
            StringAssert.Contains("今天的最後一杯，是熱可可。", said);
            StringAssert.Contains("今天就真的結束了", said);
            Assert.IsTrue(DrinkTasting.Matches, "點的就是熱可可");
            Assert.AreEqual("HotCocoa", BaristaYarnActions.DrinkKindName());
            Assert.AreEqual("Great", BaristaYarnActions.DrinkMilk(), "牛奶那一半的等級");
            yield return Choose(CookAgain, seen);
            yield return WaitForEventToEnd(seen);
            StringAssert.Contains("你星期六也可以來幫忙喔", string.Join("／", seen.Skip(third)), "收工時她告訴你星期六可以來打工");
            Assert.IsTrue(State.Relationships.HasFlag(Heroine, "told_shift"), "只說一次：記下來了");
            Assert.AreEqual(before.f + 1, Her.familiarity, "加分和以前一樣（收工時一次）");
            Assert.AreEqual(before.a + 2, Her.affection);
            Assert.AreEqual(before.t + 1, Her.trust);
            Assert.AreEqual(before.w, Her.wariness, "整段沒有接觸：戒心不變");
            // 收店做完再結束（收店的狀態是靜態的：沒等完會留給下一個測試）
            yield return WaitUntil(() => !E14BarShift.InProgress, "收店應該在幾秒內完成");
        }

        [UnityTest]
        public IEnumerator Decline_NothingOpens_NoPenalty_AndYouCanLeave()
        {
            var seen = new List<string>();
            yield return DateUntilTheUsualTalk(seen);
            yield return ContinueUntil(() => View.IsChoosing, seen, "她應該提議借吧台");
            (int f, int a, int t, int w) before = (Her.familiarity, Her.affection, Her.trust, Her.wariness);
            yield return Choose(DeclineShift, seen);
            yield return WaitForEventToEnd(seen);
            for (int i = 0; i < 30; i++) yield return null;

            Assert.IsFalse(E14BarShift.InProgress, "你婉拒了：沒有開店");
            Assert.IsNull(State.ActiveEvent);
            Assert.IsFalse(CafeBar.Current.IsOpen);
            Assert.AreEqual(before, (Her.familiarity, Her.affection, Her.trust, Her.wariness), "婉拒她的提議沒有任何扣分");
            Assert.IsFalse(State.Relationships.HasFlag(Heroine, "bar_unlocked"));
            yield return Press("離開");
            Assert.AreEqual(CommutePhase.Farewell, Loop.Phase, Loop.LastMessage);
        }

        [UnityTest]
        public IEnumerator BellClosesEarly_NoCups_NoBonus_HeldToolGoesBack_AndYouCannotWalkOutMidShift()
        {
            var seen = new List<string>();
            yield return DateUntilTheUsualTalk(seen);
            yield return ContinueUntil(() => View.IsChoosing, seen, "她應該提議借吧台");
            (int f, int a, int t, int w) before = (Her.familiarity, Her.affection, Her.trust, Her.wariness);
            yield return OpenTheBar(seen);
            CafeBar bar = CafeBar.Current;

            // 當店長的時候不能直接從門口走掉
            LocationExit exit = Loop.Exits.FirstOrDefault(e => e != null && e.InteractableName == "離開");
            Assert.IsNotNull(exit);
            Root.Router.Submit(Intent.Press(HandSide.Right, exit));
            yield return null;
            Assert.AreEqual(CommutePhase.Cafe, Loop.Phase, "還在咖啡廳");
            StringAssert.Contains("收工", Loop.LastMessage);

            // 空杯端上來不算
            Cup cup = bar.Station.Cups[1];
            Assert.IsTrue(Root.Router.Submit(Intent.Grab(HandSide.Right, cup)).Accepted);
            Assert.IsTrue(Root.Router.Submit(Intent.Offer(HandSide.Right, bar.Station.ServingSpots[0].Socket)).Accepted);
            yield return null;
            Assert.AreEqual(0, DrinkTasting.Served, "空杯不算一杯");
            Assert.IsTrue(((E14BarShift)Root.Events.ActiveScript).WaitingForDrink);

            // 左手拿著東西、右手按鈴收工
            Assert.IsTrue(Root.Router.Submit(Intent.Grab(HandSide.Left, bar.Station.Cups[0])).Accepted);
            PressButton bell = bar.Station.transform.Find(E14BarShift.BellName).GetComponent<PressButton>();
            Assert.IsTrue(Root.Router.Submit(Intent.Press(HandSide.Right, bell)).Accepted);
            int from = seen.Count;
            yield return WaitForEventToEnd(seen);
            StringAssert.Contains("今天先到這裡", string.Join("／", seen.Skip(from)));
            yield return WaitUntil(() => !E14BarShift.InProgress, "收店應該在幾秒內完成");
            yield return null;

            Assert.IsNull(Root.Router.HeldIn(HandSide.Left), "手上的東西放回去了");
            Assert.IsFalse(bar.IsOpen);
            Assert.IsFalse(CafeBar.InsideBar(Root.Rig.Body.position));
            Assert.AreEqual(before, (Her.familiarity, Her.affection, Her.trust, Her.wariness), "一杯都沒做：不加分也不扣分");
            Assert.IsFalse(State.Relationships.HasFlag(Heroine, "bar_unlocked"));
            yield return Press("離開");
            Assert.AreEqual(CommutePhase.Farewell, Loop.Phase, Loop.LastMessage);
        }
    }
}
