using System.Threading.Tasks;
using UnityEngine;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime.Barista;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Events
{
    /// <summary>
    /// E14 一日店長（M5 第五批）：在咖啡廳約會（E12）裡，她提議借吧台讓你煮咖啡給她喝；你答應了，約會結束之後接著進行。
    /// <list type="bullet">
    /// <item>開店（<see cref="Drive"/>，畫面淡出時做）：吧台的矮門打開、器材歸位，你站進吧台，她自己坐到吧台椅上（出杯位置的對面）。</item>
    /// <item>事件本身：她點一杯（義式 → 手沖 → 另一台義式機），你做好放到出杯位置，她喝、照這一杯的結果說話
    /// （台詞在 E14_BarShift.yarn，用 <c>BaristaYarnActions</c> 的函式讀結果）。最多 <see cref="Rounds"/> 杯；
    /// 隨時可以按檯面上的鈴（<see cref="BellName"/>）收工，一杯都不做也可以。她點的只是建議：端別的上來她照樣喝，不扣分。</item>
    /// <item>收店（畫面淡出時做）：器材歸位、你回到客席那一側、矮門關上。之後照常從門口離開、送她到路口。</item>
    /// </list>
    /// 兩個檢查（DESIGN.md §1.6）：沒有接觸——杯子放在檯面的出杯位置，她自己拿（出杯位置離她的身體約半公尺，R13）；
    /// 其他客人只是背景，沒有任何「被看到」的判斷（R15）。吧台不賣酒（R8）。
    /// </summary>
    public sealed class E14BarShift : EventScript
    {
        public const string EventId = "E14_bar_shift";
        public const string StartNode = "E14_Start";
        public const string TasteNode = "E14_Taste";
        public const string EndNode = "E14_End";
        /// <summary>她最多喝幾杯。</summary>
        public const int Rounds = 3;
        public const string BellName = "收工的鈴";
        /// <summary>收工的鈴在吧台上的位置（吧台座標）：檯面右端、出杯位置的旁邊，手沖壺的壺嘴前面。</summary>
        public static readonly Vector3 BellPosition = new Vector3(3.20f, 0f, 0.58f);
        /// <summary>她每一杯喝掉多少（說完話之後整杯喝完、空杯收回去）。</summary>
        const float SipFraction = 0.4f;

        CafeBar _bar;
        PressButton _bell;
        TaskCompletionSource<Cup> _turn;
        bool _closing;
        string _firstEspressoFrom = string.Empty;

        /// <summary>現在在等你端一杯上來（或按鈴收工）。</summary>
        public bool WaitingForDrink { get; private set; }

        /// <summary>開始前的場景條件：她在場，而且這個地點有吧台。</summary>
        public static string WhyNotNow(EventRunner runner)
        {
            string her = DialogueEvent.HeroineMustBePresent(runner);
            if (her != null) return her;
            return CafeBar.Current == null || CafeBar.Current.Station == null ? "這裡沒有吧台" : null;
        }

        /// <summary>第幾杯她想喝什麼（0 起算）：義式 → 手沖 → 另一台義式機（第一杯義式是拉桿那台做的，就換撥桿那台）。</summary>
        string WantedFor(int round)
        {
            switch (round)
            {
                case 0: return DrinkTasting.WantEspresso;
                case 1: return DrinkTasting.WantPourOver;
                case 2: return _firstEspressoFrom == DrinkSources.Leva ? DrinkSources.Strada : DrinkSources.Leva;
                default: return string.Empty;
            }
        }

        protected override void OnBegin()
        {
            Run();
        }

        async void Run()
        {
            _bar = CafeBar.Current;
            DrinkTasting.Begin(WantedFor(0));
            if (_bar != null && _bar.Station != null)
            {
                _bar.Station.Served += OnServed;
                Transform bell = _bar.Station.transform.Find(BellName);
                _bell = bell != null ? bell.GetComponent<PressButton>() : null;
                if (_bell != null) _bell.Pressed += OnBell;
            }
            await RunDialogueAsync(StartNode);
            while (this != null && !IsFinished && !_closing && DrinkTasting.Served < Rounds)
            {
                Cup cup = await NextCupAsync();
                if (this == null || IsFinished) return;
                if (cup == null) break; // 按鈴收工
                if (cup.Result != null && cup.Result.Kind == DrinkKind.Espresso && _firstEspressoFrom.Length == 0)
                    _firstEspressoFrom = cup.Source ?? string.Empty;
                DrinkTasting.Taste(cup.Result, cup.Built, cup.Source, DrinkTasting.Next, WantedFor(DrinkTasting.Served + 1));
                cup.Sip(SipFraction);
                await RunDialogueAsync(TasteNode);
                if (this == null || IsFinished) return;
                // 她喝完了：空杯收回去，出杯位置空出來放下一杯
                if (cup != null && !cup.IsHeld)
                {
                    cup.Empty();
                    cup.ReturnHomeNow();
                }
            }
            if (this == null || IsFinished) return;
            await RunDialogueAsync(EndNode);
            if (this != null) Finish();
        }

        /// <summary>等你端一杯上來；按鈴收工時回傳 null。出杯位置上已經有一杯做好的，就直接算。</summary>
        Task<Cup> NextCupAsync()
        {
            _turn = new TaskCompletionSource<Cup>();
            WaitingForDrink = true;
            if (_bar != null && _bar.Station != null)
                foreach (ServingSpot spot in _bar.Station.ServingSpots)
                    if (spot != null && spot.Cup != null && spot.Cup.HasDrink) EndTurn(spot.Cup);
            return _turn.Task;
        }

        void EndTurn(Cup cup)
        {
            if (!WaitingForDrink) return;
            WaitingForDrink = false;
            _turn?.TrySetResult(cup);
        }

        void OnServed(ServingSpot spot, Cup cup)
        {
            if (!WaitingForDrink || cup == null) return;
            if (!cup.HasDrink)
            {
                if (Runner != null && Runner.Dialogue != null && Runner.Dialogue.View != null)
                    Runner.Dialogue.View.ShowHint("杯子是空的：做好一杯再端上來。", 4f);
                return;
            }
            EndTurn(cup);
        }

        void OnBell()
        {
            if (!WaitingForDrink) return;
            _closing = true;
            EndTurn(null);
        }

        protected override void OnFinish()
        {
            // 第八批：真的煮了（至少端上一杯）就算這次約會做了「你沖給她」（約會離開時一起評分）
            if (DrinkTasting.Served > 0 && Session != null && Session.Story.CurrentDate != null) Session.Story.DoActivity(StoryHooks.BaristaActivity);
            if (_bar != null && _bar.Station != null) _bar.Station.Served -= OnServed;
            if (_bell != null) _bell.Pressed -= OnBell;
            WaitingForDrink = false;
            _turn?.TrySetResult(null);
            // 手上還拿著吧台的東西：放手，它會自己回原位（收店的淡出要兩手空空）
            if (Runner != null && Runner.Router != null)
            {
                foreach (HandSide hand in new[] { HandSide.Left, HandSide.Right })
                    if (Runner.Router.HeldIn(hand) is CarryItem) Runner.Router.Submit(Intent.Release(hand));
            }
        }

        // ---- 開店和收店（通勤流程在咖啡廳的每一幀呼叫 Drive）----

        enum Step
        {
            Idle,
            Opening,
            Running,
            Closing,
        }

        static Step s_Step;

        /// <summary>
        /// 「一日店長」正在進行（你剛答應、開店的淡出、事件、收店的淡出）：這段時間不能從門口離開。
        /// 「剛答應」也算：約會的事件結束的那一幀，流程還沒輪到 <see cref="Drive"/>。
        /// </summary>
        public static bool InProgress => s_Step != Step.Idle || E12CafeDate.BarShiftAccepted;

        /// <summary>新的一天、離開咖啡廳時把流程歸零。</summary>
        public static void ResetFlow()
        {
            s_Step = Step.Idle;
        }

        /// <summary>
        /// 推進「一日店長」的流程：你在約會裡答應了她的提議（<see cref="E12CafeDate.BarShiftAccepted"/>），約會的事件結束之後
        /// 淡出開店 → 開始事件 → 事件結束 → 淡出收店。進行中回傳 true（通勤流程這一幀不做別的事）。
        /// </summary>
        public static bool Drive(GameRoot root)
        {
            if (root == null || root.State == null) return false;
            bool busy = root.State.ActiveEvent != null || root.Dialogue.IsRunning || root.Locations.IsTransitioning;
            switch (s_Step)
            {
                case Step.Idle:
                    if (busy || !E12CafeDate.BarShiftAccepted) return false;
                    E12CafeDate.ClearBarShift();
                    if (CafeBar.Current == null || CafeBar.Current.Station == null) return false;
                    if (!root.Locations.TryBlink(() => SetStage(root), out string whyNot))
                    {
                        Debug.LogWarning("一日店長沒有開始：" + whyNot);
                        return false;
                    }
                    s_Step = Step.Opening;
                    return true;
                case Step.Opening:
                    if (busy) return true;
                    if (root.Events.TryStartIgnoringChance(EventId, out string why)) s_Step = Step.Running;
                    else
                    {
                        Debug.LogWarning("一日店長的事件沒有開始：" + why);
                        Strike(root);
                    }
                    return true;
                case Step.Running:
                    if (busy) return true;
                    Strike(root);
                    return true;
                case Step.Closing:
                    if (busy) return true;
                    s_Step = Step.Idle;
                    return false;
                default:
                    return false;
            }
        }

        /// <summary>
        /// 直接開店（不經過約會和淡出）：測試和除錯用，和正式流程同一個開店的步驟。正式的入口只有 <see cref="Drive"/>。
        /// </summary>
        public static void OpenBar(GameRoot root)
        {
            SetStage(root);
        }

        /// <summary>直接收店（測試和除錯用）。</summary>
        public static void CloseBar(GameRoot root)
        {
            StrikeStage(root);
        }

        static void Strike(GameRoot root)
        {
            s_Step = Step.Closing;
            if (!root.Locations.TryBlink(() => StrikeStage(root), out _)) StrikeStage(root);
        }

        /// <summary>開店（畫面是黑的時候）：矮門打開、器材歸位、放上收工的鈴；你站到出杯位置後面，她坐到吧台椅上。</summary>
        static void SetStage(GameRoot root)
        {
            CafeBar bar = CafeBar.Current;
            if (bar == null || bar.Station == null) return;
            if (root.Router.IsSeated) root.Router.Submit(Intent.Stand());
            bar.SetOpen(true, out _);
            bar.Station.Reopen();
            CreateBell(bar);
            // 站在出杯位置的後面、面向客席（她坐在對面）
            root.Rig.PlaceAt(CafeSpec.PathIntoBar[2], Quaternion.Euler(0f, CafeSpec.BarYaw, 0f));
            CharacterActor her = CharacterActor.Find(CharacterIds.Heroine);
            if (her == null) return;
            if (her.Body != null && bar.HeroineSeat != null && !bar.HeroineSeat.IsOccupied)
            {
                // 她自己換到吧台椅（她自己的動作，不是接觸）
                her.Body.ResetToStanding();
                her.Body.SitOn(bar.HeroineSeat, animate: false);
            }
            else
            {
                // 沒有模型（佔位的膠囊不會坐）：站在吧台椅旁邊
                LocationSpawnPoint spot = LocationRoot.Current != null ? LocationRoot.Current.FindSpawn(CafeSpec.HeroineBarSpawnId) : null;
                if (spot != null) her.transform.SetPositionAndRotation(spot.Position, spot.Facing);
            }
        }

        /// <summary>收店（畫面是黑的時候）：鈴收走、器材歸位，你回到客席那一側（矮門前），矮門關上。她留在吧台椅上。</summary>
        static void StrikeStage(GameRoot root)
        {
            CafeBar bar = CafeBar.Current;
            if (bar == null || bar.Station == null) return;
            Transform bell = bar.Station.transform.Find(BellName);
            if (bell != null) Destroy(bell.gameObject);
            bar.Station.TidyUp();
            root.Rig.PlaceAt(CafeSpec.PathIntoBar[0], Quaternion.Euler(0f, 180f, 0f));
            if (!bar.SetOpen(false, out string whyNot)) Debug.LogWarning("吧台的矮門沒有關上：" + whyNot);
            if (root.Dialogue != null && root.Dialogue.View != null)
                root.Dialogue.View.ShowHint("收工了。可以走了：到門口對準出口按 E 離開。", 9f);
        }

        /// <summary>收工的鈴：檯面上的一個按鈕（底座、半球形的鈴、上面的按鈕）。材質登記給吧台，吧台刪掉時一起釋放。</summary>
        static void CreateBell(CafeBar bar)
        {
            Transform station = bar.Station.transform;
            if (station.Find(BellName) != null) return;
            var bell = new GameObject(BellName);
            bell.transform.SetParent(station, false);
            bell.transform.localPosition = BellPosition;
            var box = bell.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.035f, 0f);
            box.size = new Vector3(0.09f, 0.07f, 0.09f);
            bell.AddComponent<PressButton>().SetDisplayName("收工（按鈴）");
            var brass = bar.Station.Own(new Material(CarMeshes.DefaultMaterial) { name = "ServiceBell", color = new Color(0.80f, 0.68f, 0.38f) });
            if (brass.HasProperty("_Smoothness")) brass.SetFloat("_Smoothness", 0.75f);
            if (brass.HasProperty("_Metallic")) brass.SetFloat("_Metallic", 0.9f);
            var dark = bar.Station.Own(new Material(CarMeshes.DefaultMaterial) { name = "ServiceBellBase", color = new Color(0.12f, 0.11f, 0.10f) });
            Shape(bell.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.005f, 0f), new Vector3(0.085f, 0.005f, 0.085f), dark);
            Shape(bell.transform, PrimitiveType.Sphere, new Vector3(0f, 0.012f, 0f), new Vector3(0.072f, 0.072f, 0.072f), brass);
            Shape(bell.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.054f, 0f), new Vector3(0.014f, 0.007f, 0.014f), dark);
        }

        static void Shape(Transform parent, PrimitiveType type, Vector3 localPosition, Vector3 localScale, Material material)
        {
            GameObject shape = GameObject.CreatePrimitive(type);
            Collider collider = shape.GetComponent<Collider>();
            if (collider != null)
            {
                collider.enabled = false;
                Destroy(collider);
            }
            shape.name = "外觀";
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = localPosition;
            shape.transform.localScale = localScale;
            shape.GetComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}
