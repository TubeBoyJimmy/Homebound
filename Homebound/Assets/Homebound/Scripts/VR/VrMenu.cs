using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Homebound.Runtime;
using Homebound.Runtime.Commute;
using Homebound.Runtime.DebugTools;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Menu;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Settings;

namespace Homebound.VR
{
    /// <summary>
    /// VR 選單（2026-12-06 你試玩後的回饋：戴著頭盔看不到鍵盤，要有一個用手把就能操作的選單）。
    /// <list type="bullet">
    /// <item>左手 B／Y 或選單鍵打開、關上。打開時出現在面前、固定在那裡（跟著你移動），用手把指著按扳機選。</item>
    /// <item>打開時扳機只給選單：對話框、地點裡的東西都收不到（例如選班次的對話框開著時，先選選單）。</item>
    /// <item>內容對應桌面的除錯按鍵：回到桌面（F12）、通勤下一步（F9）、換地點（F8）、乘客人數（F7）；
    /// 加上 VR 的設定：轉向方式、走路速度、手腕狀態面板、回到出生點。</item>
    /// <item>事件要她在場，VR 裡現在沒有她（R13、R16 的 VR 處理還沒做），所以這一行先顯示原因、不能按。</item>
    /// <item>2026-12-09：第一行「遊戲選單」打開和桌面同一套的暫停選單（遊戲設定、回主選單、遊戲退出；世界空間的面板，放在這個選單的位置）。
    /// 面板開著時，手把的指向和扳機交給面板。參觀模式（場景選擇）時，通勤和開始事件那幾行不能按。
    /// 轉向的角度、進場時的走路速度照遊戲設定；轉向方式、走路速度在這裡改也會寫進遊戲設定（兩邊顯示同一個值）。</item>
    /// </list>
    /// </summary>
    public sealed class VrMenu : MonoBehaviour
    {
        public const float Width = 560f;        // 公釐
        public const float RowHeight = 62f;
        public const float Distance = 0.8f;     // 打開時離頭的水平距離（公尺）
        public const float BelowEyes = 0.15f;   // 比眼睛低一點
        const float Padding = 18f;
        const float TitleHeight = 56f;

        public const string GameMenu = "game_menu";
        public const string BackToDesktop = "desktop";
        public const string CommuteNext = "commute";
        public const string NextLocation = "location";
        public const string Passengers = "passengers";
        public const string TurnMode = "turn";
        public const string WalkSpeed = "walk";
        public const string EyeHeight = "eye_height";
        public const string EyeHeightReal = "eye_height_real";
        public const string WristPanel = "wrist";
        public const string BackToSpawn = "spawn";
        public const string Events = "events";
        public const string EventSeat = "events_seat";
        public const string EventRelationship = "events_relationship";
        public const string Close = "close";

        sealed class Item
        {
            public string Id;
            public Func<string> Label;
            public Func<bool> Enabled;
            public Action Run;
            public Image Back;
            public Text Text;
        }

        static readonly Color BackgroundColor = new Color(0.03f, 0.04f, 0.06f, 0.92f);
        static readonly Color ItemColor = new Color(0.14f, 0.16f, 0.22f, 1f);
        static readonly Color HoverColor = new Color(0.27f, 0.42f, 0.70f, 1f);
        static readonly Color TextColor = Color.white;
        static readonly Color DisabledColor = new Color(0.55f, 0.57f, 0.62f);

        VrPlayerRig _rig;
        Canvas _canvas;
        RectTransform _rect;
        readonly List<Item> _items = new List<Item>();
        int _hovered = -1;
        int _hoverFrame = -10;
        float _nextRefresh;

        public bool IsOpen => _canvas != null && (_canvas.enabled || GameMenuOpen);
        /// <summary>「遊戲選單」的面板（和桌面同一套的暫停選單）開著。</summary>
        public bool GameMenuOpen => _gameMenu != null && _gameMenu.IsShown;
        /// <summary>「遊戲選單」的面板（測試用：讓手把指著它的某一行）。</summary>
        public IWorldMenuView GameMenuPanel => _gameMenu;
        IWorldMenuView _gameMenu;
        /// <summary>手把指著的那一行（-1 = 沒有）。</summary>
        public int HoveredIndex => _hoverFrame >= Time.frameCount - 1 ? _hovered : -1;
        /// <summary>最近一次選單動作的結果（顯示在選單最上面，也給測試看）。</summary>
        public string LastMessage { get; private set; } = string.Empty;

        public static VrMenu Create(Transform parent, VrPlayerRig rig)
        {
            var go = new GameObject("VR 選單");
            go.transform.SetParent(parent, false);
            var menu = go.AddComponent<VrMenu>();
            menu.Init(rig);
            return menu;
        }

        void Init(VrPlayerRig rig)
        {
            _rig = rig;
            GameRoot Root() => _rig.Root;

            Add(GameMenu, () => MenuStrings.Get("vr.menu.game_menu"), () => PauseMenu.Current != null, OpenGameMenu);
            Add(BackToDesktop, () => $"回到桌面（鍵盤 {GameRoot.PlayerModeToggleKey}）", () => true, () =>
            {
                if (Root().TryTogglePlayerMode(out string why)) LastMessage = "回到桌面";
                else LastMessage = "不能回到桌面：" + why;
            });
            Add(CommuteNext, () =>
            {
                CommuteLoop commute = Root().Commute;
                return commute == null ? "通勤：下一步" : $"通勤：下一步（現在：{CommuteLoop.PhaseName(commute.Phase)}）";
            }, () => Root().Commute != null && !GameLaunch.IsTour, () =>
            {
                Root().Commute.SkipPhase();
                LastMessage = Root().Commute.LastMessage;
            });
            Add(NextLocation, () =>
            {
                LocationRoot here = Root().Location;
                string name = here != null && here.Definition != null ? here.Definition.displayName : here != null ? here.Id : "？";
                return $"換地點（現在：{name}）";
            }, () => Root().Locations != null, () =>
            {
                LocationSwitcher locations = Root().Locations;
                if (locations.TryEnter(locations.Next(), LocationRoot.DefaultSpawnId, out string why)) LastMessage = "換地點";
                else LastMessage = "不能換地點：" + why;
            });
            Add(Passengers, () =>
            {
                PassengerCrowd crowd = Root().Passengers;
                return crowd == null ? "乘客人數" : $"乘客人數：{DensityName(crowd.TargetDensity)}";
            }, () => Root().Passengers != null, () =>
            {
                PassengerDensity? next = DebugOverlay.CyclePassengerDensity(Root().Passengers, Root().State);
                LastMessage = next.HasValue ? "乘客人數：" + DensityName(next.Value) : "事件進行中，乘客不能換";
            });
            Add(TurnMode, () => "轉向：" + (VrComfort.SmoothTurn ? "平滑（無段）" : $"每次 {GameSettings.Current.vrSnapTurnDegrees} 度"), () => true, () =>
            {
                _rig.SetSmoothTurn(!VrComfort.SmoothTurn);
                SaveComfort();
                LastMessage = VrComfort.SmoothTurn ? "改成平滑轉向" : $"改成每次轉 {GameSettings.Current.vrSnapTurnDegrees} 度";
            });
            Add(WalkSpeed, () => "走路速度：" + (_rig.FastWalk ? "快" : "一般") + "（左搖桿按下也可以切換）", () => true, () =>
            {
                _rig.ToggleFastWalk();
                SaveComfort();
                LastMessage = _rig.FastWalk ? "走快一點" : "一般速度";
            });
            // 視線高度（2026-12-06 試玩：「像抬頭看女主」）：以現在的姿勢校正成站著的眼睛高度，或改回頭盔的實際高度
            Add(EyeHeight, () => "視線高度：" + (!_rig.HeightCalibrated ? "頭盔實際（按這裡校正）" : _rig.SeatedPlay ? "已校正・坐著玩（按這裡重新校正）" : "已校正（按這裡重新校正）"), () => true, () =>
            {
                _rig.CalibrateEyeHeight();
                LastMessage = _rig.SeatedPlay ? "校正好了：坐著玩，視線在站著的高度；遊戲裡坐下時會跟著降" : "校正好了：視線在站著的高度";
            });
            Add(EyeHeightReal, () => "視線高度改回頭盔的實際高度", () => _rig.HeightCalibrated, () =>
            {
                _rig.UseRealHeight();
                LastMessage = "視線高度照頭盔的實際高度";
            });
            Add(WristPanel, () => "手腕狀態面板：" + (VrComfort.WristPanel ? "開" : "關"), () => true, () =>
            {
                VrComfort.WristPanel = !VrComfort.WristPanel;
                LastMessage = VrComfort.WristPanel ? "手腕狀態面板打開了（左手）" : "手腕狀態面板關掉了";
            });
            Add(BackToSpawn, () => "回到這個地點的出生點", () => Root().Location != null, () =>
            {
                LocationSpawnPoint spawn = Root().Location.FindSpawnOrDefault(LocationRoot.DefaultSpawnId);
                if (spawn == null) return;
                _rig.PlaceAt(spawn.Position, spawn.Facing);
                LastMessage = "回到出生點";
            });
            // 事件（2026-12-06 起 VR 也有她）：和桌面的除錯鍵一樣，跳過機率直接開始；開始不了時選單下方說原因
            Add(Events, () => "開始事件：E1 員工證（F4）", CanStartEvent, () => StartEvent(Homebound.Runtime.Events.E1DroppedBadge.EventId, "E1 員工證"));
            Add(EventSeat, () => "開始事件：讓座 E2（F6）", CanStartEvent, () => StartEvent(Homebound.Runtime.Events.E2GiveUpSeat.EventId, "讓座 E2"));
            Add(EventRelationship, () => "開始這裡能發生的關係事件（F11）", CanStartEvent, () =>
            {
                bool ok = Root().Events.TryStartAnyIgnoringChance(DebugOverlay.RelationshipEvents);
                LastMessage = ok ? "開始關係事件" : "這裡現在沒有能發生的關係事件（月台巧遇、E4、E8）";
                if (ok) SetOpen(false);
            });
            Add(Close, () => "關閉選單", () => true, () => SetOpen(false));

            float height = TitleHeight + Padding * 2f + _items.Count * RowHeight;
            _canvas = VrText.CreateCanvas("VR 選單畫面", transform, new Vector2(Width, height));
            _rect = (RectTransform)_canvas.transform;
            Image background = VrText.CreateImage(_rect, "底色", BackgroundColor);
            background.rectTransform.anchorMin = Vector2.zero;
            background.rectTransform.anchorMax = Vector2.one;
            background.rectTransform.offsetMin = Vector2.zero;
            background.rectTransform.offsetMax = Vector2.zero;
            _title = VrText.CreateText(_rect, "標題", 26, new Color(1f, 0.92f, 0.7f));
            VrText.Block(_title.rectTransform, Padding, Padding, Width - Padding * 2f, TitleHeight - 8f);
            for (int i = 0; i < _items.Count; i++)
            {
                Item item = _items[i];
                item.Back = VrText.CreateImage(_rect, "選項 " + item.Id, ItemColor);
                VrText.Block(item.Back.rectTransform, Padding, Padding + TitleHeight + i * RowHeight, Width - Padding * 2f, RowHeight - 8f);
                item.Text = VrText.CreateText(item.Back.rectTransform, "文字", 26, TextColor, TextAnchor.MiddleLeft);
                VrText.Block(item.Text.rectTransform, 16f, 0f, Width - Padding * 2f - 32f, RowHeight - 8f);
            }
            _canvas.enabled = false;

            // 遊戲設定的 VR 那幾項（轉向的角度、進場時的走路速度）：現在套用一次，設定改了再套用；設定頁讀得到現在的走路速度
            ApplyComfortSettings(true);
            GameSettings.Changed += OnSettingsChanged;
            VrComfortBridge.ReadLiveFastWalk = () => _rig.FastWalk;
            VrComfortBridge.WriteLiveFastWalk = fast =>
            {
                if (_rig.FastWalk != fast) _rig.ToggleFastWalk();
            };
        }

        Text _title;

        /// <summary>沒有事件在進行時才能開始新的事件。參觀模式（場景選擇）不能開始任何事件。</summary>
        bool CanStartEvent() => _rig != null && _rig.Root != null && _rig.Root.Events != null && _rig.Root.Events.ActiveScript == null && !GameLaunch.IsTour;

        /// <summary>VR 組件載入時：平滑轉向（VrComfort，PlayerPrefs）和遊戲設定接起來（Runtime 不引用 VR 組件）。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void RegisterSettingsBridge()
        {
            VrComfortBridge.ReadSmoothTurn = () => VrComfort.SmoothTurn;
            VrComfortBridge.WriteSmoothTurn = smooth => VrComfort.SmoothTurn = smooth;
        }

        void OnSettingsChanged(SettingsCategory category)
        {
            if (category == SettingsCategory.Controls) ApplyComfortSettings(false);
        }

        /// <summary>每次轉的角度照設定；VR 玩家剛建好時，走路速度照設定的「進場時的速度」。</summary>
        void ApplyComfortSettings(bool entering)
        {
            GameSettings settings = GameSettings.Current;
            if (_rig.TurnProvider != null) _rig.TurnProvider.turnAmount = settings.vrSnapTurnDegrees;
            if (entering && settings.vrFastWalk && !_rig.FastWalk) _rig.ToggleFastWalk();
        }

        /// <summary>這個選單改了轉向、走路速度：寫進遊戲設定（設定頁顯示同一個值），存起來。</summary>
        void SaveComfort()
        {
            GameSettings.Edit(SettingsCategory.Controls, s =>
            {
                s.vrSmoothTurn = VrComfort.SmoothTurn;
                s.vrFastWalk = _rig.FastWalk;
            });
            GameSettings.SaveIfDirty();
        }

        /// <summary>「遊戲選單」：打開和桌面同一套的暫停選單（世界空間的面板，放在這個選單的位置）；這個選單自己的那幾行先藏起來。</summary>
        void OpenGameMenu()
        {
            PauseMenu pause = PauseMenu.Current;
            IWorldMenuView view = pause != null ? pause.OpenWorld(transform) : null;
            if (view == null)
            {
                LastMessage = MenuStrings.Get("vr.menu.game_menu_unavailable");
                return;
            }
            _gameMenu = view;
            _canvas.enabled = false;
        }

        void OnDestroy()
        {
            GameSettings.Changed -= OnSettingsChanged;
            VrComfortBridge.ReadLiveFastWalk = null;
            VrComfortBridge.WriteLiveFastWalk = null;
            if (GameMenuOpen && PauseMenu.Current != null) PauseMenu.Current.Close();
        }

        /// <summary>跳過機率開始一個事件（和桌面的除錯鍵一樣）；開始了就關掉選單，開始不了就在選單下方說原因。</summary>
        void StartEvent(string eventId, string name)
        {
            bool ok = _rig.Root.Events.TryStartIgnoringChance(eventId, out string why);
            LastMessage = ok ? $"開始 {name}" : $"不能開始 {name}：{why}";
            if (ok) SetOpen(false);
        }

        void Add(string id, Func<string> label, Func<bool> enabled, Action run)
        {
            _items.Add(new Item { Id = id, Label = label, Enabled = enabled, Run = run });
        }

        static string DensityName(PassengerDensity density)
        {
            switch (density)
            {
                case PassengerDensity.Empty: return "沒有乘客";
                case PassengerDensity.Few: return "人很少";
                case PassengerDensity.Some: return "有空位";
                case PassengerDensity.Crowded: return "擁擠";
                default: return density.ToString();
            }
        }

        /// <summary>打開或關上。打開時放在面前（頭的水平前方、比眼睛低一點）。</summary>
        public void SetOpen(bool open)
        {
            if (open == IsOpen) return;
            // 關上時「遊戲選單」的面板一起關（回到遊戲）
            if (!open && GameMenuOpen && PauseMenu.Current != null) PauseMenu.Current.Close();
            if (open)
            {
                Transform head = _rig.Camera.transform;
                Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
                if (forward.sqrMagnitude < 1e-6f) forward = _rig.transform.forward;
                forward.Normalize();
                transform.position = head.position + forward * Distance + Vector3.down * BelowEyes;
                VrText.FaceAwayFrom(transform, head.position);
                LastMessage = string.Empty;
                Refresh();
            }
            _canvas.enabled = open;
        }

        public void Toggle() => SetOpen(!IsOpen);

        /// <summary>每一幀由指著的手呼叫：高亮指到的那一行。</summary>
        public int Hover(Ray ray)
        {
            if (GameMenuOpen) return _gameMenu.Hover(ray);
            int index = IndexAt(ray);
            if (index >= 0)
            {
                _hovered = index;
                _hoverFrame = Time.frameCount;
            }
            return index;
        }

        /// <summary>按下扳機：執行指到的那一行（不能按的那一行不做事）。回傳有沒有用掉這次按鍵。</summary>
        public bool HandleTrigger(Ray ray)
        {
            if (GameMenuOpen) return _gameMenu.Trigger(ray);
            int index = IndexAt(ray);
            if (index < 0) return false;
            Item item = _items[index];
            if (!item.Enabled() || item.Run == null) return true;
            item.Run();
            if (this != null && IsOpen) Refresh();
            return true;
        }

        /// <summary>射線和選單平面的交點落在哪一行（-1 = 沒有）。</summary>
        public int IndexAt(Ray ray)
        {
            if (!IsOpen) return -1;
            var plane = new Plane(_rect.forward, _rect.position);
            if (!plane.Raycast(ray, out float distance) || distance > 4f) return -1;
            Vector3 hit = ray.GetPoint(distance);
            for (int i = 0; i < _items.Count; i++)
            {
                RectTransform row = _items[i].Back.rectTransform;
                Vector3 local = row.InverseTransformPoint(hit);
                if (row.rect.Contains(new Vector2(local.x, local.y))) return i;
            }
            return -1;
        }

        /// <summary>射線打到選單平面的距離（畫指向射線用）；沒有打到時回傳 null。</summary>
        public float? DistanceAlong(Ray ray)
        {
            if (GameMenuOpen) return _gameMenu.DistanceAlong(ray);
            if (!IsOpen) return null;
            var plane = new Plane(_rect.forward, _rect.position);
            return plane.Raycast(ray, out float distance) && distance <= 4f ? distance : (float?)null;
        }

        /// <summary>某一行中心的世界座標（測試用：讓手把指著它）。</summary>
        public Vector3 ItemCenter(string id)
        {
            Item item = _items.Find(i => i.Id == id);
            RectTransform row = item.Back.rectTransform;
            return row.TransformPoint(row.rect.center);
        }

        /// <summary>某一行現在的文字（測試用）。</summary>
        public string LabelOf(string id) => _items.Find(i => i.Id == id).Label();

        /// <summary>某一行現在能不能按（測試用）。</summary>
        public bool EnabledOf(string id) => _items.Find(i => i.Id == id).Enabled();

        void Refresh()
        {
            _title.text = LastMessage.Length > 0 ? "選單　·　" + LastMessage : "選單（手把指著按扳機；左手 B／Y 關上）";
            foreach (Item item in _items)
            {
                item.Text.text = item.Label();
                item.Text.color = item.Enabled() ? TextColor : DisabledColor;
            }
        }

        void LateUpdate()
        {
            if (!IsOpen) return;
            if (Time.unscaledTime >= _nextRefresh)
            {
                _nextRefresh = Time.unscaledTime + 0.25f;
                Refresh();
            }
            int hovered = HoveredIndex;
            for (int i = 0; i < _items.Count; i++)
                _items[i].Back.color = i == hovered && _items[i].Enabled() ? HoverColor : ItemColor;
        }
    }
}
