using UnityEngine;
using UnityEngine.Rendering.Universal;
using Homebound.Runtime.Content;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Settings;

namespace Homebound.Runtime.Menu
{
    /// <summary>
    /// 標題場景（<c>Scenes/Title.unity</c>，玩家的入口、Build Settings 的第一個）唯一的物件。
    /// <list type="bullet">
    /// <item>背景是活的場景：照內容清單建一個現有的地點（預設夜晚的月台，沒有角色也成立），鏡頭很慢地移動（不受暫停影響的時間；
    /// 高度至少 1.2 公尺）。不放角色、不放乘客。</item>
    /// <item>上面是選單（<see cref="MenuScreens.TitleMain"/>：繼續、開始、場景選擇、設定、銘謝、退出）。</item>
    /// <item>回到標題時：上一場留下來的暫停、時間、參觀模式的狀態全部清掉；游標放開。</item>
    /// </list>
    /// </summary>
    public sealed class TitleRoot : MonoBehaviour
    {
        [Tooltip("內容清單（Assets/Homebound/Content/ContentLibrary.asset）：背景的地點、場景選擇的地點")]
        [SerializeField] ContentLibrary content;

        [Tooltip("背景用哪個地點（內容清單裡的 id）")]
        [SerializeField] string backgroundLocationId = "station_platform";

        [Tooltip("鏡頭相對於地點出生點的位置（公尺；x 右、y 上、z 前，照出生點的方向）")]
        [SerializeField] Vector3 cameraOffset = new Vector3(-1.6f, 1.5f, 2.0f);

        [Tooltip("鏡頭相對於出生點方向多轉幾度（左右）")]
        [SerializeField] float cameraYaw = 14f;

        [Tooltip("鏡頭往下看幾度")]
        [SerializeField] float cameraPitch = -2f;

        [Tooltip("鏡頭慢慢移動的幅度（公尺，左右）")]
        [SerializeField] float driftMeters = 0.9f;

        [Tooltip("鏡頭來回一次幾秒")]
        [SerializeField] float driftPeriod = 70f;

        public static TitleRoot Current { get; private set; }

        public MenuController Controller { get; private set; }
        public MenuContext Context { get; private set; }
        public IMenuView View { get; private set; }
        public LocationRoot Background { get; private set; }
        public Camera Camera { get; private set; }
        public ContentLibrary Content => content;

        Vector3 _basePosition;
        float _baseYaw;
        float _startTime;

        /// <summary>場景用的設定（Editor 產生場景時呼叫）。</summary>
        public void Configure(ContentLibrary library, string locationId)
        {
            content = library;
            backgroundLocationId = locationId;
        }

        void Awake()
        {
            Current = this;
            // 上一場（暫停中回主選單、參觀模式）留下來的狀態清掉
            GamePause.ResetForSceneChange();
            GameLaunch.ClearActive();
            if (Time.timeScale == 0f) Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            SettingsRuntime.EnsureOn(gameObject);
        }

        void Start()
        {
            BuildBackground();
            Controller = new MenuController();
            Context = new MenuContext { Controller = Controller, InGame = false, Locations = content != null ? content.locations : null };
            Controller.SetRoot(MenuScreens.TitleMain(Context));
            if (MenuViews.CreateDesktop == null)
            {
                Debug.LogError("選單的畫面組件（Homebound.Menu.UI）沒有載入，標題畫面沒有選單");
                return;
            }
            View = MenuViews.CreateDesktop(Controller, MenuViewStyle.Title);
            View.Show();
        }

        void BuildBackground()
        {
            var camGo = new GameObject("TitleCamera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(transform, false);
            Camera = camGo.AddComponent<Camera>();
            Camera.nearClipPlane = 0.05f;
            Camera.farClipPlane = 1500f;
            Camera.fieldOfView = 55f;
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = CarLighting.NightSky;
            Camera.GetUniversalAdditionalCameraData().renderPostProcessing = GameSettings.Current.postProcessing;
            camGo.AddComponent<AudioListener>();

            LocationDefinition definition = content != null ? content.FindLocation(backgroundLocationId) : null;
            if (definition != null && definition.prefab != null)
            {
                Background = GameRoot.CreateLocation(definition);
                Camera.backgroundColor = Background.CameraBackground;
                LocationSpawnPoint spawn = Background.FindSpawnOrDefault(LocationRoot.DefaultSpawnId);
                if (spawn != null)
                {
                    _baseYaw = spawn.Facing.eulerAngles.y + cameraYaw;
                    Quaternion facing = Quaternion.Euler(0f, spawn.Facing.eulerAngles.y, 0f);
                    _basePosition = spawn.Position + facing * cameraOffset;
                }
            }
            else
            {
                Debug.LogWarning($"標題的背景：內容清單裡沒有地點 {backgroundLocationId}");
                _basePosition = new Vector3(0f, cameraOffset.y, 0f);
            }
            // 鏡頭高度至少 1.2 公尺
            _basePosition.y = Mathf.Max(_basePosition.y, 1.2f);
            _startTime = Time.unscaledTime;
            PlaceCamera(0f);
        }

        void Update()
        {
            if (Camera != null) PlaceCamera(Time.unscaledTime - _startTime);
        }

        /// <summary>鏡頭很慢地左右平移、微微轉頭（來回一次 <see cref="driftPeriod"/> 秒，用平滑的正弦，兩端不會頓）。</summary>
        void PlaceCamera(float seconds)
        {
            float phase = driftPeriod > 0f ? seconds / driftPeriod * Mathf.PI * 2f : 0f;
            Quaternion yaw = Quaternion.Euler(0f, _baseYaw, 0f);
            Vector3 right = yaw * Vector3.right;
            Vector3 position = _basePosition + right * (Mathf.Sin(phase) * driftMeters * 0.5f) + Vector3.up * (Mathf.Sin(phase * 0.5f) * 0.03f);
            float turn = Mathf.Sin(phase + 0.6f) * 2.5f;
            Camera.transform.SetPositionAndRotation(position, Quaternion.Euler(cameraPitch, _baseYaw + turn, 0f));
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            View?.Close();
        }
    }
}
