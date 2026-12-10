using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Homebound.Core;
using S = Homebound.Runtime.Locations.ParkSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 公園的白天（第八批 W4-F daytime）：星期六下午兩個人來這裡約會（交辦：公園 14:00）。掛在公園的根物件上，建地點時決定一次，
    /// 之後每 <see cref="SceneTime.PollSeconds"/> 秒看一次時鐘，時段變了就在原地換（例如流程先換地點、再把時鐘設成約會的時刻）。
    /// <list type="bullet">
    /// <item>早上、下午、傍晚是白天的樣子（傍晚：太陽快下山、偏橘）；晚上照原本建地點的數字，白天加的東西關掉或刪掉，晚上建出來的公園和以前一模一樣。</item>
    /// <item>太陽（唯一會投影子的燈：樹、長椅、燈柱、護欄的影子；晚上投影子的是兩盞公園燈）。公園燈、月光、販賣機前的燈、入口外的防犯燈都關掉（燈具還在，燈罩不發光）。</item>
    /// <item>約會的長椅在一棵闊葉樹的北邊：下午的太陽從西南方的低處照過來，兩個人坐在樹蔭裡——
    /// 樹冠裡放一塊「只投影子、看不到」的板子（<see cref="BenchShadeName"/>，同山上的步道的做法），臉整個在穩定的影子裡，不會被葉縫的光打成花臉；
    /// 長椅前的一盞不投影的補光（<see cref="BenchFillName"/>）模擬前面被太陽照亮的園路反射上來的光。</item>
    /// <item>天空（<see cref="ApartmentDaySky"/>）、白天的環境光和薄霧、池子的反射探針重拍（池面映著天空）、鏡頭的背景色。</item>
    /// <item>周圍的房子：窗戶不亮（同一張窗戶貼圖、不發光）、遠景大樓的外牆換成白天的顏色、院子的地面亮一點。</item>
    /// </list>
    /// 效能：白天的即時燈是太陽和補光兩盞（晚上 10 盞），會投影子的 1 盞（晚上 2 盞）；網格多一個天空。
    /// </summary>
    public sealed class ParkDaylight : MonoBehaviour
    {
        public const string SunName = "Sun";
        public const string BenchFillName = "長椅的補光";
        public const string BenchShadeName = "樹蔭（只投影子）";
        /// <summary>公園的北方是 +Z（入口在南邊，約會的長椅面向北邊的池子）。</summary>
        public static readonly Vector3 North = Vector3.forward;

        /// <summary>沒有時鐘時（測試、截圖用 SceneTime.Override）用哪個時刻算太陽：早上 10:00、下午 14:00（約會的時刻）、傍晚 16:40。</summary>
        public const int MorningMinute = 10 * 60;
        public const int AfternoonMinute = 14 * 60;
        public const int DuskMinute = 16 * 60 + 40;

        /// <summary>天空圓頂的半徑：最遠的東西（遠景的大樓、外面的地面）在 170 公尺以內；反射探針看得到（遠裁切面 1,000）。</summary>
        public const float SkyRadius = 900f;
        public const float SunIntensity = 1.6f;
        public const float DuskSunIntensity = 1.15f;
        /// <summary>補光：暖白、不投影、範圍小（只照長椅附近的兩個人）。</summary>
        public static readonly Color FillColor = new Color(1.0f, 0.91f, 0.80f);
        public const float FillIntensity = 0.55f;
        public const float FillRange = 3.2f;

        /// <summary>白天的環境光（天空偏藍、四周的綠和鋪面、地面的草和土）；傍晚暖一點、暗一點。</summary>
        public static readonly Color AmbientSky = new Color(0.50f, 0.58f, 0.70f);
        public static readonly Color AmbientEquator = new Color(0.52f, 0.52f, 0.48f);
        public static readonly Color AmbientGround = new Color(0.28f, 0.27f, 0.20f);
        /// <summary>傍晚：太陽被西邊的房子擋住（高度 4 度），公園整個在影子裡，臉靠這一組（量過：池邊的臉亮的一半要到 100 以上）。</summary>
        public static readonly Color DuskAmbientSky = new Color(0.52f, 0.50f, 0.61f);
        public static readonly Color DuskAmbientEquator = new Color(0.65f, 0.54f, 0.46f);
        public static readonly Color DuskAmbientGround = new Color(0.28f, 0.23f, 0.17f);
        /// <summary>白天的霧（線性）：40 公尺以內沒有，150 公尺外的大樓混進兩成左右的霾。</summary>
        public const float DayFogStart = 40f;
        public const float DayFogEnd = 600f;

        public enum Look
        {
            Night,
            Day,
        }

        /// <summary>公園有傍晚的版本：早上、下午、傍晚都是白天的樣子（太陽的方向、顏色不同）。</summary>
        public static Look LookFor(DayPhase phase) => phase == DayPhase.Night ? Look.Night : Look.Day;

        public Look Current { get; private set; } = Look.Night;
        public DayPhase Phase { get; private set; } = DayPhase.Night;
        public Vector3 SunDirection { get; private set; }
        public Light Sun { get; private set; }
        public Light BenchFill { get; private set; }
        public Renderer Sky => _sky;

        LocationRoot _root;
        ParkMaterials _m;
        List<Object> _generated;
        Transform _lights;
        Light[] _nightLights;
        bool[] _nightLightsEnabled;
        ReflectionProbe _probe;
        MeshRenderer _sky;
        GameObject _shade;
        readonly List<(Material material, Color baseColor, Color emission)> _nightMaterials = new List<(Material, Color, Color)>();
        Light _sunBefore;
        bool _sunBeforeTaken;
        float _nextPoll;

        /// <summary>建地點時呼叫（反射探針拍之前）：記下晚上的燈和材質，時段是白天就換成白天（不拍反射探針，建造器最後會拍）。</summary>
        public void Init(LocationRoot root, ParkContext c, DayPhase phase)
        {
            _root = root;
            _m = c.M;
            _generated = c.Generated;
            _lights = c.Lights;
            _nightLights = c.Lights.GetComponentsInChildren<Light>(true);
            _nightLightsEnabled = new bool[_nightLights.Length];
            for (int i = 0; i < _nightLights.Length; i++) _nightLightsEnabled[i] = _nightLights[i].enabled;
            _probe = c.Lights.GetComponentInChildren<ReflectionProbe>(true);
            foreach (Material material in new[] { _m.LampGlass, _m.StreetLampEmitter, _m.Windows, _m.FarFacade, _m.Ground })
                _nightMaterials.Add((material, material.GetColor("_BaseColor"), material.GetColor("_EmissionColor")));
            Phase = phase;
            if (LookFor(phase) == Look.Day) Apply(phase, MinuteFor(phase), renderProbe: false);
            _nextPoll = Time.unscaledTime + SceneTime.PollSeconds;
        }

        void Update()
        {
            if (_root == null || Time.unscaledTime < _nextPoll) return;
            _nextPoll = Time.unscaledTime + SceneTime.PollSeconds;
            DayPhase phase = SceneTime.Current;
            if (phase == Phase) return;
            if (LookFor(phase) == Look.Night && Current == Look.Night)
            {
                Phase = phase;
                return;
            }
            Apply(phase, MinuteFor(phase), renderProbe: true);
        }

        /// <summary>這個時段用哪個時刻算太陽：有時鐘（而且沒有蓋掉）照時鐘，沒有就用代表的時刻。</summary>
        public static int MinuteFor(DayPhase phase)
        {
            if (SceneTime.Override == null && SceneTime.TryGetClock(out GameClock clock)) return clock.MinuteOfDay;
            return phase == DayPhase.Morning ? MorningMinute : phase == DayPhase.Dusk ? DuskMinute : AfternoonMinute;
        }

        public void Apply(DayPhase phase, int minute, bool renderProbe)
        {
            Phase = phase;
            if (LookFor(phase) == Look.Day) ApplyDay(phase, minute);
            else ApplyNight();
            if (renderProbe && _probe != null && _probe.isActiveAndEnabled) _probe.RenderProbe();
        }

        void ApplyDay(DayPhase phase, int minute)
        {
            Current = Look.Day;
            bool dusk = phase == DayPhase.Dusk;
            foreach (Light light in _nightLights)
                if (light != null) light.enabled = false;

            (float azimuth, float elevation) = ApartmentDaySky.SunFor(phase, minute);
            SunDirection = ApartmentDaySky.Direction(azimuth, elevation, North);
            if (Sun == null) Sun = NewSun();
            Sun.transform.rotation = Quaternion.LookRotation(-SunDirection, Vector3.up);
            Sun.color = ApartmentDaySky.SunColor(elevation);
            Sun.intensity = dusk ? DuskSunIntensity : SunIntensity;
            Sun.enabled = true;
            if (!_sunBeforeTaken)
            {
                _sunBefore = RenderSettings.sun;
                _sunBeforeTaken = true;
            }
            RenderSettings.sun = Sun;

            if (BenchFill == null) BenchFill = NewFill();
            BenchFill.enabled = true;
            if (_shade == null) _shade = NewShade();
            PlaceShade(SunDirection);
            _shade.SetActive(true);

            if (_sky == null) _sky = ApartmentDaySky.Build(_root.transform, SkyRadius, 20261210, o => _generated.Add(o));
            if (_sky != null) _sky.gameObject.SetActive(true);
            ApartmentDaySky.Palette palette = ApartmentDaySky.For(phase);
            ApartmentDaySky.Apply(_sky, palette, SunDirection);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = dusk ? DuskAmbientSky : AmbientSky;
            RenderSettings.ambientEquatorColor = dusk ? DuskAmbientEquator : AmbientEquator;
            RenderSettings.ambientGroundColor = dusk ? DuskAmbientGround : AmbientGround;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = palette.Horizon;
            RenderSettings.fogStartDistance = DayFogStart;
            RenderSettings.fogEndDistance = DayFogEnd;
            SetBackground(palette.Horizon);

            // 燈罩不發光（燈具還在）；窗戶不亮；遠景的大樓、院子的地面換成白天的顏色
            Off(_m.LampGlass, new Color(0.86f, 0.86f, 0.84f));
            Off(_m.StreetLampEmitter, new Color(0.84f, 0.85f, 0.86f));
            _m.Windows.SetColor("_EmissionColor", Color.black);
            Off(_m.FarFacade, new Color(0.80f, 0.78f, 0.74f));
            _m.Ground.SetColor("_BaseColor", new Color(0.34f, 0.35f, 0.31f));
        }

        void ApplyNight()
        {
            Current = Look.Night;
            for (int i = 0; i < _nightLights.Length; i++)
                if (_nightLights[i] != null) _nightLights[i].enabled = _nightLightsEnabled[i];
            if (Sun != null) DestroyObject(Sun.gameObject);
            if (BenchFill != null) DestroyObject(BenchFill.gameObject);
            if (_sunBeforeTaken)
            {
                RenderSettings.sun = _sunBefore;
                _sunBeforeTaken = false;
                _sunBefore = null;
            }
            Sun = null;
            BenchFill = null;
            if (_shade != null) _shade.SetActive(false);
            if (_sky != null) _sky.gameObject.SetActive(false);
            foreach ((Material material, Color baseColor, Color emission) in _nightMaterials)
            {
                material.SetColor("_BaseColor", baseColor);
                material.SetColor("_EmissionColor", emission);
            }
            // 晚上的環境光、霧、背景色：照 ParkLighting.BuildEnvironment 的數字
            ParkLighting.ApplyNightEnvironment();
            SetBackground(HomeStreetLighting.NightSky);
        }

        static void Off(Material m, Color baseColor)
        {
            m.SetColor("_BaseColor", baseColor);
            m.SetColor("_EmissionColor", Color.black);
        }

        void SetBackground(Color color)
        {
            Color before = _root.CameraBackground;
            _root.CameraBackground = color;
            Camera main = Camera.main;
            if (main != null && main.backgroundColor == before) main.backgroundColor = color;
            if (_probe != null) _probe.backgroundColor = color;
        }

        Light NewSun()
        {
            var go = new GameObject(SunName);
            go.transform.SetParent(_lights, false);
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.92f;
            light.shadowBias = 0.05f;
            light.shadowNormalBias = 0.4f;
            return light;
        }

        Light NewFill()
        {
            // 約會的長椅前方 1.2 公尺、頭的高度（兩個人中間）：照亮樹蔭裡的臉，不投影
            Vector3 benchMiddle = (S.DateBench.SeatCenter(0) + S.DateBench.SeatCenter(1)) / 2f;
            var go = new GameObject(BenchFillName);
            go.transform.SetParent(_lights, false);
            go.transform.position = benchMiddle + S.DateBench.Facing * 1.2f + Vector3.up * 1.5f;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = FillColor;
            light.intensity = FillIntensity;
            light.range = FillRange;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.ForcePixel;
            return light;
        }

        /// <summary>
        /// 只投影子、看不到的板子（沒有碰撞體）：從兩個人的臉中間往太陽的方向 3 公尺（在長椅後面那棵樹的樹冠裡），
        /// 寬 3.2、高 2.2 公尺、和陽光垂直，兩個人的上半身整個在穩定的影子裡（同山上的步道的 ShadeProxy）。
        /// </summary>
        GameObject NewShade()
        {
            var go = new GameObject(BenchShadeName);
            go.transform.SetParent(_lights, false);
            go.AddComponent<MeshFilter>().sharedMesh = CarMeshes.Cube;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _m.Trunk;
            renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            renderer.receiveShadows = false;
            return go;
        }

        void PlaceShade(Vector3 sun)
        {
            Vector3 faces = (S.DateBench.SeatCenter(0) + S.DateBench.SeatCenter(1)) / 2f + Vector3.up * 1.1f;
            _shade.transform.SetPositionAndRotation(faces + sun * 3f, Quaternion.LookRotation(sun, Vector3.up));
            _shade.transform.localScale = new Vector3(3.2f, 2.2f, 0.3f);
        }

        static void DestroyObject(GameObject go)
        {
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }

        void OnDestroy()
        {
            if (Sun != null && RenderSettings.sun == Sun) RenderSettings.sun = _sunBeforeTaken ? _sunBefore : null;
        }
    }
}
