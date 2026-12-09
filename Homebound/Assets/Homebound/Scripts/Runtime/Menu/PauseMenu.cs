using System.Collections.Generic;
using UnityEngine;
using Homebound.Runtime.Settings;

namespace Homebound.Runtime.Menu
{
    /// <summary>
    /// GameRoot 開機時接上選單（GameRoot.Start 最後呼叫一行 <see cref="Attach"/>）：設定套用一次、暫停選單、參觀模式。
    /// </summary>
    public static class GameMenus
    {
        public static void Attach(GameRoot root, LaunchRequest launch)
        {
            if (root == null) return;
            SettingsRuntime.EnsureOn(root.gameObject);
            PauseMenu pause = root.GetComponent<PauseMenu>();
            if (pause == null) pause = root.gameObject.AddComponent<PauseMenu>();
            pause.Init(root);
            if (launch != null && launch.IsTour) TourSession.Begin(root, launch);
        }
    }

    /// <summary>
    /// 暫停選單（遊戲進行中）：和主選單同一套畫面，項目是「回到遊戲、遊戲設定、（參觀時）換地點、回主選單、遊戲退出」。
    /// <list type="bullet">
    /// <item>桌面按 Esc 打開（DesktopInput 解除游標鎖定之後呼叫 <see cref="GamePause.Request"/>）；VR 從 VR 選單的「遊戲選單」那一行打開（世界空間的面板）。</item>
    /// <item>打開時遊戲時間停住（timeScale = 0，關掉時還原）；遊戲收不到輸入（DesktopInput、GameRoot 看 <see cref="GamePause.BlocksGameplayInput"/>）；
    /// 對話框、手機、除錯面板、通勤的總結畫面先藏起來（它們是 IMGUI，會畫在選單上面），關掉時放回來。事件進行中也可以暫停。</item>
    /// <item>畫面第一次打開時才建（沒有按 Esc 的測試不會多出任何畫布）。</item>
    /// </list>
    /// </summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        GameRoot _root;
        MenuController _controller;
        MenuContext _context;
        IMenuView _view;
        IWorldMenuView _world;
        readonly List<Behaviour> _suspended = new List<Behaviour>();

        /// <summary>目前場景的暫停選單。</summary>
        public static PauseMenu Current { get; private set; }

        public MenuController Controller => _controller;
        public MenuContext Context => _context;
        public IMenuView View => _view;
        public IWorldMenuView WorldView => _world;
        public bool IsOpen => GamePause.IsPaused && ((_view != null && _view.IsShown) || (_world != null && _world.IsShown));

        public void Init(GameRoot root)
        {
            _root = root;
            Current = this;
            _controller = new MenuController();
            _context = new MenuContext
            {
                Controller = _controller,
                InGame = true,
                Root = root,
                Locations = root.Content != null ? root.Content.locations : null,
                Resume = Close,
            };
            _controller.OnBackAtRoot = Close;
            GamePause.RequestHandler = Open;
        }

        /// <summary>換地點的淡出淡入中按了 Esc：淡入結束就打開。</summary>
        bool _openWhenSettled;

        /// <summary>
        /// 桌面：打開暫停選單。VR 時（用 VR 選單）、沒有畫面的組件時不打開，回傳 false。
        /// 換地點的淡出淡入中先記著，淡入結束就打開（這時也回傳 false：游標照樣放開）。
        /// </summary>
        public bool Open()
        {
            if (_root == null || GamePause.IsPaused || _root.IsVr || !MenuViews.Available)
            {
                _openWhenSettled = false;
                return false;
            }
            if (_root.Locations != null && _root.Locations.IsTransitioning)
            {
                _openWhenSettled = true;
                return false;
            }
            _openWhenSettled = false;
            _context.InVr = false;
            _controller.SetRoot(MenuScreens.PauseMain(_context));
            if (_view == null) _view = MenuViews.CreateDesktop(_controller, MenuViewStyle.Pause);
            Suspend();
            GamePause.Pause();
            _view.Show();
            return true;
        }

        /// <summary>VR：從 VR 選單打開同一套暫停選單（世界空間的面板，掛在 parent 底下）。</summary>
        public IWorldMenuView OpenWorld(Transform parent)
        {
            if (_root == null || MenuViews.CreateWorld == null) return null;
            if (GamePause.IsPaused && _world != null && _world.IsShown) return _world;
            if (_root.Locations != null && _root.Locations.IsTransitioning) return null;
            if (_world == null) _world = MenuViews.CreateWorld(_controller, parent);
            _context.InVr = true;
            _controller.SetRoot(MenuScreens.PauseMain(_context));
            Suspend();
            GamePause.Pause();
            _world.Show();
            return _world;
        }

        /// <summary>回到遊戲：設定頁開著的話先存檔，時間恢復，藏起來的畫面放回來。</summary>
        public void Close()
        {
            if (!GamePause.IsPaused) return;
            _controller.Clear();
            _view?.Hide();
            _world?.Hide();
            Restore();
            GamePause.Resume();
        }

        /// <summary>IMGUI 的畫面（對話框、手機、除錯面板、通勤的總結）先停用：它們會畫在 uGUI 的選單上面，也會自己讀鍵盤。</summary>
        void Suspend()
        {
            _suspended.Clear();
            Behaviour dialogue = _root.Dialogue != null ? _root.Dialogue.View : null;
            foreach (Behaviour b in new Behaviour[] { dialogue, _root.Phone, _root.Overlay, _root.Commute })
            {
                if (b == null || !b.enabled) continue;
                b.enabled = false;
                _suspended.Add(b);
            }
        }

        void Restore()
        {
            foreach (Behaviour b in _suspended)
                if (b != null) b.enabled = true;
            _suspended.Clear();
        }

        void Update()
        {
            // 遊戲中途換成 VR（F12）時，桌面的暫停畫面不會開著；VR 的面板跟著 VR 選單
            if (_world != null && _world.IsShown && !GamePause.IsPaused) _world.Hide();
            if (_openWhenSettled && _root != null && (_root.Locations == null || !_root.Locations.IsTransitioning)) Open();
        }

        void OnDestroy()
        {
            if (GamePause.IsPaused)
            {
                Restore();
                GamePause.Resume();
            }
            if (GamePause.RequestHandler == (System.Func<bool>)Open) GamePause.RequestHandler = null;
            if (Current == this) Current = null;
            _view?.Close();
            _world?.Close();
        }
    }
}
