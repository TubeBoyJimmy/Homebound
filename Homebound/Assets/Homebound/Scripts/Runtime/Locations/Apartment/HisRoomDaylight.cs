using UnityEngine;
using UnityEngine.Rendering.Universal;
using Homebound.Core;
using S = Homebound.Runtime.Locations.HisRoomSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 他的住處的白天（第八批 W4-F daytime）：星期六早上在這裡選今天要做什麼。掛在住處的根物件上，建地點時決定一次，之後跟著時鐘換：
    /// 星期五睡覺之後時鐘跳到星期六 10:00，流程不會重建住處（CommuteLoop.EnterSaturday 看到人已經在住處就直接擺選單），
    /// 所以這個元件每 <see cref="SceneTime.PollSeconds"/> 秒看一次時鐘，時段變了就在原地換成另一個樣子（在當天總結的畫面底下換好）。
    /// <list type="bullet">
    /// <item>早上、下午是白天的樣子；傍晚、晚上是原本的晚上（住處沒有傍晚的版本：平日「選下班時間」時時鐘是 17:30，那時候住處要和以前一模一樣）。</item>
    /// <item>白天：窗外換成白天的住宅區和天空（<see cref="ApartmentDayView"/>）；兩盞方向光、都不投影子——
    /// 戶外的太陽（只照窗外的街景和陽台：<see cref="ExteriorLayers"/>）、從窗戶照進來的陽光（只照屋裡、形狀是窗戶的光罩 <see cref="HisRoomWindowCookie"/>，地板上一塊亮的）；
    /// 房間的燈預設關著（電燈開關照樣可以開關，環境光跟著換成白天的那一組）、走廊的燈和崁燈、流理台下的燈關掉；環境光、霧（遠處的薄霧）、鏡頭的背景色、反射探針換成白天的。</item>
    /// <item>晚上：一切照原本建地點的數字（<see cref="HisRoomLocation"/>），白天加的燈刪掉：晚上建出來的住處和以前一模一樣。</item>
    /// </list>
    /// 效能：白天的即時燈是兩盞方向光（晚上是吸頂燈、走廊燈兩盞），會投影子的 0 盞（晚上 1 盞；白天自己打開吸頂燈時是 1 盞）；
    /// 窗外的網格數和夜景一樣（加上天空是 7 個）。
    /// </summary>
    public sealed class HisRoomDaylight : MonoBehaviour
    {
        public const string SunName = "SunOutdoors";
        public const string WindowSunName = "SunThroughWindow";
        /// <summary>光照層：屋裡（預設）、戶外（窗外的街景、陽台）。只有戶外的太陽照得到戶外，只有窗光照得到屋裡。</summary>
        public const uint InteriorLayers = 1u;
        public const uint ExteriorLayers = 2u;
        /// <summary>陽台朝南（+Z）：北方是 −Z。</summary>
        public static readonly Vector3 North = Vector3.back;

        /// <summary>沒有時鐘時（測試、截圖用 SceneTime.Override）各時段用哪個時刻算太陽：星期六的選單 10:00、下午 14:00。</summary>
        public const int MorningMinute = 10 * 60;
        public const int AfternoonMinute = 14 * 60;

        /// <summary>
        /// 白天、房間的燈關著時的環境光（從窗戶進來的天光、木地板那一塊陽光反射到牆和天花板的暖光）：比晚上開燈時亮一點、不是全白。
        /// （對照截圖調的：中性的灰會讓白牆看起來像水泥。）
        /// </summary>
        public static readonly RoomLightSwitch.AmbientColors DayAmbientOff = new RoomLightSwitch.AmbientColors(
            new Color(0.53f, 0.52f, 0.51f), new Color(0.50f, 0.47f, 0.43f), new Color(0.44f, 0.39f, 0.33f));
        /// <summary>白天、開了房間的燈：再暖、亮一點。</summary>
        public static readonly RoomLightSwitch.AmbientColors DayAmbientOn = new RoomLightSwitch.AmbientColors(
            new Color(0.59f, 0.57f, 0.55f), new Color(0.56f, 0.52f, 0.47f), new Color(0.49f, 0.43f, 0.36f));
        /// <summary>從窗戶照進來的陽光的強度（地板的 N·L 約 0.53；乘上光罩之後地板那一塊約亮到 0.9，不過曝）。</summary>
        public const float WindowSunIntensity = 2.7f;
        /// <summary>戶外的太陽的強度（窗外比屋裡亮：看出去才像早上）。</summary>
        public const float OutdoorSunIntensity = 2.3f;
        /// <summary>天空圓頂的亮度（比 1 亮一點：窗外的天空在屋裡看出去要比白牆亮）。</summary>
        public const float SkyExposure = 1.08f;
        /// <summary>白天的霧（線性）：50 公尺以內沒有霧，遠方那一排高樓（650–800 公尺）混進四成多的霾；顏色是天空的地平線。</summary>
        public const float DayFogStart = 50f;
        public const float DayFogEnd = 1300f;

        public enum Look
        {
            Night,
            Day,
        }

        /// <summary>這個時段用哪一個樣子：早上、下午是白天；傍晚、晚上是晚上。</summary>
        public static Look LookFor(DayPhase phase) => SceneTime.IsDaytime(phase) ? Look.Day : Look.Night;

        public Look Current { get; private set; } = Look.Night;
        public DayPhase Phase { get; private set; } = DayPhase.Night;
        /// <summary>從房間看太陽的方向（白天才有意義）。</summary>
        public Vector3 SunDirection { get; private set; }
        public Light Sun { get; private set; }
        public Light WindowSun { get; private set; }
        public Transform NightView => _nightView;
        public Transform DayView => _dayView;
        public Renderer Sky => _sky;

        LocationRoot _root;
        ApartmentOwnedAssets _owned;
        int _seed;
        Transform _exterior;
        Transform _lighting;
        Transform _nightView;
        Transform _dayView;
        MeshRenderer _sky;
        Light _roomLight;
        Light _corridorLight;
        RoomLightSwitch _switch;
        ReflectionProbe[] _probes;
        Renderer[] _balcony;
        uint[] _balconyLayers;
        Material[] _alwaysOn;
        Color[] _alwaysOnBase;
        Color[] _alwaysOnEmission;
        Texture2D _cookie;
        Light _sunBefore;
        bool _sunBeforeTaken;
        float _nextPoll;

        /// <summary>
        /// 建地點時呼叫（反射探針拍之前）：記下要換的東西，時段是白天就換成白天（不拍反射探針，建造器最後會拍）。
        /// nightView 是 null 表示晚上的窗外還沒建（白天建的住處，換回晚上時才建）。
        /// </summary>
        public void Init(LocationRoot root, ApartmentOwnedAssets owned, int seed, Transform exterior, Transform lighting, Transform nightView,
            Light roomLight, Light corridorLight, RoomLightSwitch lightSwitch, ReflectionProbe[] probes, Material[] alwaysOnLamps, DayPhase phase)
        {
            _root = root;
            _owned = owned;
            _seed = seed;
            _exterior = exterior;
            _lighting = lighting;
            _nightView = nightView;
            _roomLight = roomLight;
            _corridorLight = corridorLight;
            _switch = lightSwitch;
            _probes = probes;
            Transform balcony = exterior.Find("Balcony");
            _balcony = balcony != null ? balcony.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            _balconyLayers = new uint[_balcony.Length];
            for (int i = 0; i < _balcony.Length; i++) _balconyLayers[i] = _balcony[i].renderingLayerMask;
            _alwaysOn = alwaysOnLamps ?? new Material[0];
            _alwaysOnBase = new Color[_alwaysOn.Length];
            _alwaysOnEmission = new Color[_alwaysOn.Length];
            for (int i = 0; i < _alwaysOn.Length; i++)
            {
                _alwaysOnBase[i] = _alwaysOn[i].GetColor("_BaseColor");
                _alwaysOnEmission[i] = _alwaysOn[i].GetColor("_EmissionColor");
            }
            Phase = phase;
            if (LookFor(phase) == Look.Day) Apply(phase, MinuteFor(phase), renderProbes: false);
            _nextPoll = Time.unscaledTime + SceneTime.PollSeconds;
        }

        void Update()
        {
            if (_root == null || Time.unscaledTime < _nextPoll) return;
            _nextPoll = Time.unscaledTime + SceneTime.PollSeconds;
            DayPhase phase = SceneTime.Current;
            Look look = LookFor(phase);
            // 晚上 ↔ 傍晚（例如平日睡覺之後時鐘跳到 17:30）：樣子不變，什麼都不動（你關掉的燈照樣關著）
            if (look == Current && (look == Look.Night || phase == Phase))
            {
                Phase = phase;
                return;
            }
            Apply(phase, MinuteFor(phase), renderProbes: true);
        }

        /// <summary>這個時段用哪個時刻算太陽：有時鐘（而且沒有蓋掉）照時鐘，沒有就用 <see cref="MorningMinute"/>、<see cref="AfternoonMinute"/>。</summary>
        public static int MinuteFor(DayPhase phase)
        {
            if (SceneTime.Override == null && SceneTime.TryGetClock(out GameClock clock)) return clock.MinuteOfDay;
            return phase == DayPhase.Afternoon ? AfternoonMinute : MorningMinute;
        }

        /// <summary>換成這個時段的樣子（測試也直接呼叫）。</summary>
        public void Apply(DayPhase phase, int minute, bool renderProbes)
        {
            Phase = phase;
            if (LookFor(phase) == Look.Day) ApplyDay(phase, minute);
            else ApplyNight();
            if (renderProbes)
                foreach (ReflectionProbe probe in _probes)
                    if (probe != null && probe.isActiveAndEnabled) probe.RenderProbe();
        }

        void ApplyDay(DayPhase phase, int minute)
        {
            Current = Look.Day;
            if (_nightView != null) _nightView.gameObject.SetActive(false);
            if (_dayView == null) _dayView = ApartmentDayView.Build(_exterior, _owned, _seed, out _sky);
            _dayView.gameObject.SetActive(true);

            (float azimuth, float elevation) = ApartmentDaySky.SunFor(phase, minute);
            SunDirection = ApartmentDaySky.Direction(azimuth, elevation, North);
            Color sunColor = ApartmentDaySky.SunColor(elevation);
            ApartmentDaySky.Palette palette = ApartmentDaySky.For(phase);
            ApartmentDaySky.Apply(_sky, palette, SunDirection, SkyExposure);
            Color horizon = HazeColor(palette);

            Quaternion rotation = Quaternion.LookRotation(-SunDirection, Vector3.up);
            if (Sun == null) Sun = NewDirectional(SunName, new Vector3(0f, S.CeilingHeight - 0.2f, S.RoomFarZ - 0.5f), ExteriorLayers);
            Sun.transform.rotation = rotation;
            Sun.color = sunColor;
            Sun.intensity = OutdoorSunIntensity;
            Sun.enabled = true;

            if (WindowSun == null) WindowSun = NewDirectional(WindowSunName, HisRoomWindowCookie.LightPosition, InteriorLayers);
            WindowSun.transform.rotation = rotation;
            WindowSun.color = sunColor;
            WindowSun.intensity = WindowSunIntensity;
            WindowSun.enabled = true;
            Release(_cookie);
            _cookie = HisRoomWindowCookie.Build(WindowSun.transform, out float size);
            WindowSun.cookie = _cookie;
            UniversalAdditionalLightData data = WindowSun.GetUniversalAdditionalLightData();
            data.lightCookieSize = new Vector2(size, size);
            data.lightCookieOffset = Vector2.zero;
            // URP 的主光源（光罩只有主光源保證支援）：窗光
            if (!_sunBeforeTaken)
            {
                _sunBefore = RenderSettings.sun;
                _sunBeforeTaken = true;
            }
            RenderSettings.sun = WindowSun;

            // 房間的燈預設關著（電燈開關照樣能開，開了用白天的那一組環境光）；走廊的燈、崁燈、流理台下的燈關掉
            if (_switch != null) _switch.Reconfigure(DayAmbientOn, DayAmbientOff, on: false, renderProbe: false);
            if (_corridorLight != null) _corridorLight.enabled = false;
            for (int i = 0; i < _alwaysOn.Length; i++)
            {
                _alwaysOn[i].SetColor("_BaseColor", new Color(0.86f, 0.86f, 0.85f));
                _alwaysOn[i].SetColor("_EmissionColor", Color.black);
            }

            ApartmentLighting.Fog(true, horizon, DayFogStart, DayFogEnd);
            SetBackground(horizon);
            for (int i = 0; i < _balcony.Length; i++) _balcony[i].renderingLayerMask = ExteriorLayers;
        }

        /// <summary>霧、鏡頭背景的顏色：天空圓頂在地平線的顏色（乘上圓頂的亮度），遠的建築才會融進天空。</summary>
        public static Color HazeColor(ApartmentDaySky.Palette palette)
        {
            Color c = palette.Horizon * SkyExposure;
            return new Color(Mathf.Min(c.r, 1f), Mathf.Min(c.g, 1f), Mathf.Min(c.b, 1f), 1f);
        }

        void ApplyNight()
        {
            Current = Look.Night;
            if (_dayView != null) _dayView.gameObject.SetActive(false);
            if (_nightView == null) _nightView = ApartmentNightView.Build(_exterior, _owned, _seed);
            _nightView.gameObject.SetActive(true);

            // 白天加的燈刪掉（晚上的燈和以前一樣只有兩盞）
            if (Sun != null) DestroyLight(Sun);
            if (WindowSun != null) DestroyLight(WindowSun);
            Sun = null;
            WindowSun = null;
            Release(_cookie);
            _cookie = null;
            if (_sunBeforeTaken)
            {
                RenderSettings.sun = _sunBefore;
                _sunBeforeTaken = false;
                _sunBefore = null;
            }

            if (_switch != null) _switch.Reconfigure(HisRoomLocation.AmbientOn, HisRoomLocation.AmbientOff, on: true, renderProbe: false);
            if (_corridorLight != null) _corridorLight.enabled = true;
            for (int i = 0; i < _alwaysOn.Length; i++)
            {
                _alwaysOn[i].SetColor("_BaseColor", _alwaysOnBase[i]);
                _alwaysOn[i].SetColor("_EmissionColor", _alwaysOnEmission[i]);
            }
            ApartmentLighting.Fog(true, HisRoomLocation.CityHaze, HisRoomLocation.NightFogStart, HisRoomLocation.NightFogEnd);
            SetBackground(CarLighting.NightSky);
            for (int i = 0; i < _balcony.Length; i++) _balcony[i].renderingLayerMask = _balconyLayers[i];
        }

        /// <summary>鏡頭的背景色（地點的設定；玩家的鏡頭在進地點時套用過，現在還是這個地點的顏色就跟著換）和反射探針的背景色。</summary>
        void SetBackground(Color color)
        {
            Color before = _root.CameraBackground;
            _root.CameraBackground = color;
            Camera main = Camera.main;
            if (main != null && main.backgroundColor == before) main.backgroundColor = color;
            foreach (ReflectionProbe probe in _probes)
                if (probe != null) probe.backgroundColor = color;
        }

        Light NewDirectional(string lightName, Vector3 position, uint layers)
        {
            var go = new GameObject(lightName);
            go.transform.SetParent(_lighting, false);
            go.transform.position = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.None;
            light.GetUniversalAdditionalLightData().renderingLayers = layers;
            return light;
        }

        static void DestroyLight(Light light)
        {
            light.enabled = false;
            if (Application.isPlaying) Destroy(light.gameObject);
            else DestroyImmediate(light.gameObject);
        }

        /// <summary>光罩是這個元件自己建的（不登記在地點的資產清單：換時段會重建）：換掉、刪掉時釋放。</summary>
        static void Release(Object asset)
        {
            if (asset == null) return;
            if (Application.isPlaying) Destroy(asset);
            else DestroyImmediate(asset);
        }

        void OnDestroy()
        {
            Release(_cookie);
            if (_sunBeforeTaken && RenderSettings.sun == WindowSun) RenderSettings.sun = _sunBefore;
        }
    }
}
