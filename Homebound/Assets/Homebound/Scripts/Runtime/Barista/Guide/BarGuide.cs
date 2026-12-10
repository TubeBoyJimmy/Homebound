using System;
using System.Collections.Generic;
using UnityEngine;
using Homebound.Core;
using Homebound.Interaction;

namespace Homebound.Runtime.Barista
{
    /// <summary>一種做法正在做的那一杯：每一步做完了沒、跳過了沒、現在在哪一步，和這一杯開始之後發生過的事。</summary>
    public sealed class BarGuideRun
    {
        readonly Dictionary<Cup, DrinkResult> _startResults = new Dictionary<Cup, DrinkResult>();
        readonly Dictionary<Cup, float> _startVolumes = new Dictionary<Cup, float>();

        public BarRecipe Recipe { get; }
        public BarStation Station { get; }
        public bool[] Done { get; }
        /// <summary>沒做就過了的步驟（條件 skipWhen 成立、或可以跳過的步驟後面那一步先做了）。</summary>
        public bool[] Skipped { get; }
        /// <summary>現在這一步（第幾步，0 起算）；全部做完時等於步驟數，或停在最後幾個「可以跳過」的步驟上。</summary>
        public int Current { get; internal set; }
        /// <summary>這一杯該做的都做完了（剩下的只有可以跳過的）。</summary>
        public bool Complete { get; internal set; }
        public float CompletedAt { get; internal set; }
        /// <summary>這一杯用的沖煮把手（最後拿在手上的那一支）。</summary>
        public Portafilter Working { get; internal set; }
        public bool ServedFlag { get; internal set; }
        public bool DiscardedFlag { get; internal set; }
        /// <summary>
        /// 第一次輪到它的時候就已經成立的步驟（吧台第二輪：卡上標「（已經好了）」，不要讓人以為漏看了——例如接粉杯本來就夾著、下壺本來就在秤上、
        /// 第一杯的把手本來就是乾淨的）。
        /// </summary>
        public bool[] Already { get; }
        /// <summary>算過幾次（第一次算的時候成立的步驟都是「已經好了」）。</summary>
        public int Evaluations { get; internal set; }
        /// <summary>吧台第二輪：這一杯的杯子（拿鐵杯、卡布杯、馬克杯：這一杯開始之後放了東西進去、或拿在手上的那一個）。</summary>
        public Cup WorkingCup { get; internal set; }
        /// <summary>這一杯的牛奶是在哪一支蒸氣管打的（還沒打是 null）。</summary>
        public SteamWand MilkWand { get; internal set; }
        /// <summary>這一杯的牛奶打完之後有沒有搖過、敲過。</summary>
        public bool Swirled { get; internal set; }

        public BarGuideRun(BarRecipe recipe, BarStation station)
        {
            Recipe = recipe;
            Station = station;
            int n = recipe.steps != null ? recipe.steps.Length : 0;
            Done = new bool[n];
            Skipped = new bool[n];
            Already = new bool[n];
            foreach (Cup cup in station.Cups)
            {
                if (cup == null) continue;
                _startResults[cup] = cup.Result;
                _startVolumes[cup] = cup.Ingredients.VolumeMl(station.Milk) + cup.Ingredients.CocoaG;
            }
        }

        /// <summary>這個杯子在這一杯開始之後放了東西進去（濃縮、熱水、可可粉、牛奶…）。</summary>
        public bool ChangedSinceStart(Cup cup)
        {
            if (cup == null) return false;
            float now = cup.Ingredients.VolumeMl(Station.Milk) + cup.Ingredients.CocoaG;
            return !_startVolumes.TryGetValue(cup, out float before) || now > before + 0.5f;
        }

        public BarStep CurrentStep => Recipe.steps != null && Current < Recipe.steps.Length ? Recipe.steps[Current] : null;
        public int StepCount => Done.Length;

        /// <summary>這個杯子的結果是這一杯開始之後才有的。</summary>
        public bool IsNewResult(Cup cup)
        {
            if (cup == null || cup.Result == null) return false;
            return !_startResults.TryGetValue(cup, out DrinkResult before) || !ReferenceEquals(before, cup.Result);
        }

        /// <summary>做到第幾步（做完的＋跳過的）。</summary>
        public int Progress
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Done.Length; i++)
                    if (Done[i] || Skipped[i]) n++;
                return n;
            }
        }
    }

    /// <summary>
    /// 順序指引（第八批 bar1，使用者 2026-12-10 第 1 點：「不熟咖啡的根本不知道要怎麼煮」）：一本「店長的筆記」。
    /// <list type="bullet">
    /// <item>步驟是資料（<see cref="BarGuideData"/>）；條件和目標在 <see cref="BarGuideConditions"/>。</item>
    /// <item>現在做哪一種：你自己選的（桌面 Shift+N、VR 戳筆記本的頁角）＞點單（一日店長她點的、點單夾上最早的那一張）＞你手上拿的東西
    /// （沖煮把手、杯子是哪一台的、手沖的工具）＞上一次的。每一種做法各自記著做到哪裡，換來換去不會重來。</item>
    /// <item>指引只是提示，不是鎖：不照順序做，現在做得到的事照樣做得到；真的做不到的，畫面上說為什麼（<see cref="BarGuideConditions.Blocker"/>）。</item>
    /// <item>畫面：桌面一張步驟卡（<see cref="BarGuideCard"/>，按 N 收起、打開）；VR 是吧台上的一本攤開的筆記本（<see cref="BarGuideStand"/>）；
    /// 兩邊一樣在這一步要動手的東西上方標一個小箭頭（<see cref="BarGuideMarker"/>）。</item>
    /// </list>
    /// </summary>
    public sealed class BarGuide : MonoBehaviour
    {
        public const string ObjectName = "店長的筆記";
        /// <summary>沒有點單、也還沒拿東西時先顯示哪一種。</summary>
        public const string DefaultRecipe = "pour_over";

        readonly Dictionary<string, BarGuideRun> _runs = new Dictionary<string, BarGuideRun>();
        BarStation _station;
        string _lastOrder = string.Empty;
        string _recipeId = string.Empty;
        IGrabbable _lastHeldRight, _lastHeldLeft;

        public BarGuideData Data { get; private set; }
        /// <summary>讀資料檔時的問題（沒有就是 null）。</summary>
        public string LoadError { get; private set; }
        public BarGuideStand Stand { get; private set; }
        public BarGuideMarker Marker { get; private set; }
        public BarGuideCard Card { get; private set; }

        /// <summary>打開著（桌面的步驟卡、VR 的筆記本攤開）。按 N（VR：戳筆記本的封面）切換。預設開著。</summary>
        public bool Visible { get; private set; } = true;
        /// <summary>你自己選的做法（沒選就是 null）：新的點單來了就清掉。</summary>
        public string ManualRecipe { get; private set; }
        /// <summary>為什麼是這一種（畫面上的一行小字）。</summary>
        public string Reason { get; private set; } = string.Empty;

        /// <summary>現在的點單想要什麼（<see cref="DrinkTasting"/> 的字串：espresso、pour_over、strada、leva；沒有點單是空字串）。咖啡廳設定。</summary>
        public Func<string> OrderProvider { get; set; }
        /// <summary>桌面的步驟卡要不要畫、N 鍵要不要收（例如玩家在吧台裡面）。沒設定就是一直畫。</summary>
        public Func<bool> ShowCard { get; set; }

        /// <summary>步驟有變化（打勾、換做法、開關）。</summary>
        public event Action Changed;

        public BarStation Station => _station;
        public BarRecipe Recipe => Run?.Recipe;
        public BarGuideRun Run => _runs.TryGetValue(_recipeId ?? string.Empty, out BarGuideRun run) ? run : null;
        public BarStep CurrentStep => Run?.CurrentStep;

        /// <summary>這一步要動手的那一樣東西（標箭頭的地方）。</summary>
        public Component CurrentTarget => CurrentStep != null && Run != null && !Run.Complete ? BarGuideConditions.Target(CurrentStep.target, Run) : null;
        /// <summary>這一步現在做不到的原因（沒有就是 null）。</summary>
        public string CurrentBlocker => CurrentStep != null && Run != null && !Run.Complete ? BarGuideConditions.Blocker(CurrentStep, Run) : null;

        public static BarGuide Create(BarStation station, Transform parent)
        {
            var go = new GameObject(ObjectName);
            go.transform.SetParent(parent, false);
            var guide = go.AddComponent<BarGuide>();
            guide.Init(station);
            return guide;
        }

        void Init(BarStation station)
        {
            _station = station;
            Data = BarGuideData.Load(out string error);
            LoadError = error;
            if (Data != null)
            {
                List<string> problems = Data.Validate();
                if (problems.Count > 0) LoadError = string.Join("；", problems);
            }
            station.Served += OnServed;
            station.FilterDiscarded += OnFilterDiscarded;
            Card = gameObject.AddComponent<BarGuideCard>();
            Card.Setup(this);
            Marker = BarGuideMarker.Create(this, transform);
            Stand = BarGuideStand.Create(this, transform);
            Select(DefaultRecipe, manual: false, reason: "還沒開始：你拿起什麼，就照那一種");
        }

        /// <summary>換一份資料（測試用：把兩步對調之後，畫面上的順序跟著變）。所有做到一半的都重來。</summary>
        public void UseData(BarGuideData data)
        {
            Data = data;
            LoadError = null;
            string keep = _recipeId;
            _runs.Clear();
            _recipeId = string.Empty;
            Select(Data?.Find(keep) != null ? keep : DefaultRecipe, manual: false, reason: Reason);
        }

        void OnDestroy()
        {
            if (_station != null)
            {
                _station.Served -= OnServed;
                _station.FilterDiscarded -= OnFilterDiscarded;
            }
        }

        // ---- 開關、選擇 ----

        public void Toggle()
        {
            Visible = !Visible;
            Changed?.Invoke();
        }

        public void SetVisible(bool visible)
        {
            if (Visible == visible) return;
            Visible = visible;
            Changed?.Invoke();
        }

        /// <summary>你自己選一種（直接選）。</summary>
        public void Choose(string recipeId)
        {
            if (Data?.Find(recipeId) == null) return;
            ManualRecipe = recipeId;
            Select(recipeId, manual: true, reason: "你選的");
        }

        /// <summary>換下一種做法（桌面 Shift+N、VR 戳筆記本的頁角）。</summary>
        public void CycleRecipe()
        {
            if (Data?.recipes == null || Data.recipes.Length == 0) return;
            int index = Array.FindIndex(Data.recipes, r => r != null && r.id == _recipeId);
            BarRecipe next = Data.recipes[(index + 1 + Data.recipes.Length) % Data.recipes.Length];
            Choose(next.id);
        }

        /// <summary>全部重來（重新開店時）。</summary>
        public void ResetRuns()
        {
            _runs.Clear();
            ManualRecipe = null;
            if (!string.IsNullOrEmpty(_recipeId)) Select(_recipeId, manual: false, reason: Reason);
        }

        /// <summary>這一種做法從頭開始新的一杯。</summary>
        public void Restart(string recipeId = null)
        {
            BarRecipe recipe = Data?.Find(recipeId ?? _recipeId);
            if (recipe == null) return;
            _runs[recipe.id] = new BarGuideRun(recipe, _station);
            Evaluate(_runs[recipe.id]);
            Changed?.Invoke();
        }

        void Select(string recipeId, bool manual, string reason)
        {
            BarRecipe recipe = Data?.Find(recipeId);
            if (recipe == null) return;
            bool changed = _recipeId != recipeId || Reason != reason;
            _recipeId = recipeId;
            Reason = reason;
            if (!_runs.ContainsKey(recipeId)) _runs[recipeId] = new BarGuideRun(recipe, _station);
            if (changed) Changed?.Invoke();
        }

        // ---- 每一幀 ----

        void Update()
        {
            if (_station == null || Data == null) return;
            UpdateSelection();
            foreach (BarGuideRun run in _runs.Values) Evaluate(run);
        }

        /// <summary>照點單、手上的東西決定現在顯示哪一種。</summary>
        void UpdateSelection()
        {
            string order = OrderProvider != null ? OrderProvider() ?? string.Empty : string.Empty;
            if (order != _lastOrder)
            {
                _lastOrder = order;
                ManualRecipe = null;
            }
            InteractionRouter router = _station.Router;
            IGrabbable right = router.HeldIn(HandSide.Right), left = router.HeldIn(HandSide.Left);
            bool newGrab = (right != null && right != _lastHeldRight) || (left != null && left != _lastHeldLeft);
            _lastHeldRight = right;
            _lastHeldLeft = left;

            if (ManualRecipe != null)
            {
                Select(ManualRecipe, manual: true, reason: "你選的");
                return;
            }
            string held = RecipeForHeld(right) ?? RecipeForHeld(left);
            if (order.Length > 0)
            {
                string fromOrder = RecipeForOrder(order, held);
                if (fromOrder != null && Data.Find(fromOrder) != null)
                {
                    // 吧台第二輪：手上這一杯做到一半（已經動手做了），新的點單來了先不換，做完再換（你自己換也可以）
                    if (fromOrder != _recipeId && BarGuideConditions.CupUnderway(Run))
                    {
                        Select(_recipeId, manual: false, reason: $"先做完這一杯；下一張點單是{DrinkMenu.ShortName(order)}");
                        return;
                    }
                    Select(fromOrder, manual: false, reason: "照點單");
                    return;
                }
            }
            if (held != null && newGrab)
            {
                if (held != _recipeId && BarGuideConditions.CupUnderway(Run)) return;
                Select(held, manual: false, reason: "照你手上的東西");
            }
        }

        /// <summary>點單 → 做法：手沖、指定機器的義式照舊；「一杯義式」看你手上拿的是哪一台的；拿鐵、卡布、美式、熱可可找做這一種的做法。</summary>
        string RecipeForOrder(string order, string held)
        {
            if (order == DrinkTasting.WantPourOver) return "pour_over";
            if (order == DrinkSources.Strada || order == DrinkSources.Leva) return order;
            if (order == DrinkTasting.WantEspresso) return held == "strada" || held == "leva" ? held : Recipe?.machine == DrinkSources.Leva ? "leva" : "strada";
            if (Data?.recipes == null) return null;
            string baseId = DrinkMenu.Get(order)?.BaseId ?? order;
            foreach (BarRecipe r in Data.recipes)
                if (r != null && (r.drink == order || r.drink == baseId)) return r.id;
            return null;
        }

        /// <summary>手上拿的東西是哪一種做法用的（不知道就是 null）。</summary>
        string RecipeForHeld(IGrabbable held)
        {
            switch (held)
            {
                case null:
                    return null;
                case Portafilter p:
                {
                    EspressoGroup group = p.SeatedIn ?? p.HoveringAt;
                    if (group == null && p.HomeSocket != null) group = p.HomeSocket.Owner as EspressoGroup;
                    if (group == null) return null;
                    return group.SourceName;
                }
                case Cup cup:
                {
                    // 吧台第二輪：拿鐵杯、卡布杯、放了可可粉的馬克杯
                    if (cup.CupType == CupKind.LatteCup && Data?.Find("latte") != null) return "latte";
                    if (cup.CupType == CupKind.CappuccinoCup && Data?.Find("cappuccino") != null) return "cappuccino";
                    if (cup.CupType == CupKind.Mug && cup.Ingredients.CocoaG > 0.5f && Data?.Find("hot_cocoa") != null) return "hot_cocoa";
                    if (cup.Height > BaristaLayout.GroupCupClearance) return "pour_over";
                    string home = cup.HomeSocket != null ? cup.HomeSocket.InteractableName : string.Empty;
                    return home == "Leva 的溫杯格柵" ? "leva" : home == "溫杯區" ? "strada" : null;
                }
                case CocoaScoop _:
                case StirSpoon _:
                    return Data?.Find("hot_cocoa") != null ? "hot_cocoa" : null;
                case MilkPitcher _:
                case MilkBottle _:
                    // 牛奶：現在的做法本來就要牛奶就照舊，不然先當拿鐵
                    return Recipe != null && DrinkMenu.UsesSteamedMilk(Recipe.drink) ? Recipe.id : Data?.Find("latte") != null ? "latte" : null;
                case HingeControl hinge:
                {
                    if (hinge.GetComponent<LevaLever>() != null) return "leva";
                    if (hinge.GetComponent<StradaPaddle>() != null) return "strada";
                    return _station.Ek43 != null && hinge == _station.Ek43.Dial ? "pour_over" : null;
                }
                case BeanCup _:
                case CatchCup _:
                case Kettle _:
                case Server _:
                case FilterPaper _:
                    return "pour_over";
                default:
                    return null;
            }
        }

        void Evaluate(BarGuideRun run)
        {
            if (run == null || run.Recipe.steps == null) return;
            // 這一杯用的把手：最後拿在手上的那一支
            Portafilter held = BarGuideConditions.HeldPortafilter(run);
            if (held != null && !string.IsNullOrEmpty(run.Recipe.machine)) run.Working = held;
            // 還沒拿過：這一台的把手已經放在磨豆機、填壓墊上（不在沖煮頭上）的話，就是它
            if (run.Working == null && !string.IsNullOrEmpty(run.Recipe.machine))
                foreach (Portafilter p in _station.Portafilters)
                {
                    EspressoGroup home = p != null && p.HomeSocket != null ? p.HomeSocket.Owner as EspressoGroup : null;
                    if (p != null && !p.IsHeld && p.SeatedIn == null && home != null && home.SourceName == run.Recipe.machine) run.Working = p;
                }

            if (run.Complete)
            {
                // 做完了：過一下子，又拿起東西時，從頭開始新的一杯
                bool holding = _station.Router.HeldIn(HandSide.Right) != null || _station.Router.HeldIn(HandSide.Left) != null;
                if (Time.time - run.CompletedAt >= _station.Feel.guideRestartSeconds && holding && run == Run)
                {
                    _runs[run.Recipe.id] = new BarGuideRun(run.Recipe, _station) { Working = run.Working };
                    Changed?.Invoke();
                }
                return;
            }

            TrackMilkWork(run);
            BarStep[] steps = run.Recipe.steps;
            int n = steps.Length;
            bool moved = false;
            bool first = run.Evaluations == 0;
            run.Evaluations++;
            for (int guard = 0; guard <= n && run.Current < n; guard++)
            {
                BarStep step = steps[run.Current];
                if (BarGuideConditions.Evaluate(step.done, run))
                {
                    // 一輪到它就已經成立（第一次算、或前一步剛做完的這一刻）：卡上標「（已經好了）」
                    if (first || moved) run.Already[run.Current] = true;
                    run.Done[run.Current] = true;
                    run.Current++;
                    moved = true;
                    continue;
                }
                if (!string.IsNullOrEmpty(step.skipWhen) && BarGuideConditions.Evaluate(step.skipWhen, run))
                {
                    run.Skipped[run.Current] = true;
                    run.Current++;
                    moved = true;
                    continue;
                }
                if (step.optional)
                {
                    // 可以跳過的這一步沒做，但後面那一步（不能跳過的）已經做了：這一步就過了
                    int next = NextRequired(steps, run.Current + 1);
                    if (next >= 0 && BarGuideConditions.Evaluate(steps[next].done, run))
                    {
                        run.Skipped[run.Current] = true;
                        run.Current++;
                        moved = true;
                        continue;
                    }
                }
                break;
            }
            if (!run.Complete && NextRequired(steps, run.Current) < 0)
            {
                run.Complete = true;
                run.CompletedAt = Time.time;
                moved = true;
            }
            if (moved && run == Run) Changed?.Invoke();
        }

        /// <summary>吧台第二輪：這一杯的杯子、打牛奶的那一支蒸氣管、搖過了沒（條件要看這一杯的，不是吧台上任何一個）。</summary>
        void TrackMilkWork(BarGuideRun run)
        {
            if (run.WorkingCup != null && !run.WorkingCup.HasDrink && run.WorkingCup.Ingredients.CocoaG < 0.5f && !run.WorkingCup.IsHeld
                && run.WorkingCup.Socket != null && run.WorkingCup.Socket == run.WorkingCup.HomeSocket && !run.ChangedSinceStart(run.WorkingCup))
                run.WorkingCup = null;
            if (run.WorkingCup == null && !string.IsNullOrEmpty(run.Recipe.drink) && run.Recipe.drink != DrinkTasting.WantEspresso && run.Recipe.drink != DrinkTasting.WantPourOver)
            {
                CupKind want = DrinkMenu.CupFor(run.Recipe.drink);
                InteractionRouter router = _station.Router;
                Cup held = router.HeldIn(HandSide.Right) as Cup ?? router.HeldIn(HandSide.Left) as Cup;
                if (held != null && held.CupType == want) run.WorkingCup = held;
                else
                    foreach (Cup cup in _station.Cups)
                        if (cup != null && cup.CupType == want && run.ChangedSinceStart(cup))
                        {
                            run.WorkingCup = cup;
                            break;
                        }
            }
            MilkPitcher p = _station.Pitcher;
            if (p != null && p.Steaming && p.Under != null) run.MilkWand = p.Under;
            if (p != null && p.Steam != null && run.MilkWand != null && (p.Steam.SwirlSeconds > 0f || p.Steam.Taps > 0)) run.Swirled = true;
        }

        static int NextRequired(BarStep[] steps, int from)
        {
            for (int i = from; i < steps.Length; i++)
                if (!steps[i].optional) return i;
            return -1;
        }

        void OnServed(ServingSpot spot, Cup cup)
        {
            if (cup == null || cup.Result == null) return;
            foreach (BarGuideRun run in _runs.Values)
            {
                if (!run.IsNewResult(cup) && !run.ChangedSinceStart(cup)) continue;
                bool pourOver = run.Recipe.drink == DrinkTasting.WantPourOver;
                bool espresso = run.Recipe.drink == DrinkTasting.WantEspresso;
                if (pourOver && cup.Result.Kind == DrinkKind.PourOver) run.ServedFlag = true;
                else if (espresso && cup.Result.Kind == DrinkKind.Espresso && (string.IsNullOrEmpty(run.Recipe.machine) || cup.Source == run.Recipe.machine)) run.ServedFlag = true;
                // 吧台第二輪：拿鐵、卡布、美式、熱可可——端上來的就是這一種
                else if (!pourOver && !espresso && DrinkMenu.IdForKind(cup.Result.Kind) == (DrinkMenu.Get(run.Recipe.drink)?.BaseId ?? run.Recipe.drink)) run.ServedFlag = true;
            }
        }

        void OnFilterDiscarded(bool used)
        {
            if (!used) return;
            foreach (BarGuideRun run in _runs.Values)
                if (run.Recipe.drink == DrinkTasting.WantPourOver) run.DiscardedFlag = true;
        }

        /// <summary>某一種做法的進度（測試、除錯用；沒有開始過就是 null）。</summary>
        public BarGuideRun RunOf(string recipeId) => _runs.TryGetValue(recipeId ?? string.Empty, out BarGuideRun run) ? run : null;

        /// <summary>這一步怎麼按：VR 的時候用 vr 那一句，桌面用 desktop 那一句。</summary>
        public static string HowFor(BarStep step, bool vr) => step == null ? string.Empty : vr ? step.vr : step.desktop;

        static GameRoot s_Game;
        static float s_NextLookup;

        /// <summary>
        /// 現在是不是 VR（看場景裡的遊戲；沒有遊戲時是桌面）。沒有遊戲時一秒找一次 GameRoot；
        /// 找過的那一個被刪掉了（換了場景）就馬上重找（吧台第二輪：不然換場景後的一秒內會當成桌面，VR 握熱水旋鈕會被當成桌面的「按住全開」）。
        /// </summary>
        public static bool IsVr
        {
            get
            {
                if (s_Game == null && (!ReferenceEquals(s_Game, null) || Time.unscaledTime >= s_NextLookup))
                {
                    s_NextLookup = Time.unscaledTime + 1f;
                    s_Game = FindAnyObjectByType<GameRoot>();
                }
                return s_Game != null && s_Game.IsVr;
            }
        }
    }
}
