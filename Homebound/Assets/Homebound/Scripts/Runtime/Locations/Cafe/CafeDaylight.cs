using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Homebound.Core;
using S = Homebound.Runtime.Locations.CafeSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 咖啡廳的白天（第八批 W4-F daytime）：星期六上午來打工（交辦：10:00 起）、下午來約會（15:00）。掛在咖啡廳的根物件上，
    /// 建地點時決定一次，之後每 <see cref="SceneTime.PollSeconds"/> 秒看一次時鐘，時段變了就在原地換。
    /// <list type="bullet">
    /// <item>早上、下午（傍晚也照下午）是白天：窗外是同一條街的白天（人行道、對街的樓、巷子、自動販賣機的顏色換成白天的；路燈、防犯燈關掉；
    /// 白天建的咖啡廳，對街拉下鐵捲門的店有一半開門了：<see cref="CafeStreetView.Build"/>）。</item>
    /// <item>光：戶外的太陽（只照窗外：光照層 <see cref="ExteriorLayers"/>，不投影子）；店裡的燈還開著但暗一點（不是主角）；
    /// 從窗戶進來的天光（<see cref="WindowLightName"/>，約會桌旁的西窗那一側，不投影）；環境光換成白天的（亮一點、中性一點）。
    /// 店面朝南、對街是三到五層的樓：秋天的太陽低，整排店面都在對街的影子裡，所以店裡沒有直射的陽光（窗外的街是亮的）。</item>
    /// <item>晚上照原本建地點的數字：白天加的燈刪掉、燈的強度、材質、光照層、環境光、霧、背景色都換回來，晚上建出來的咖啡廳和以前一模一樣。</item>
    /// </list>
    /// 效能：白天的即時燈是店裡的 11 盞＋太陽＋窗光 = 13 盞，開著的和晚上一樣多（晚上是店裡 11 盞＋兩盞路燈）；會投影子的照舊 2 盞（主燈、吧台燈）。
    /// </summary>
    public sealed class CafeDaylight : MonoBehaviour
    {
        public const string SunName = "CafeSunOutdoors";
        public const string WindowLightName = "CafeWindowDaylight";
        public const uint InteriorLayers = 1u;
        public const uint ExteriorLayers = 2u;
        /// <summary>咖啡廳的北方是 +Z（店面的街在南邊、巷子在西邊）。</summary>
        public static readonly Vector3 North = Vector3.forward;

        /// <summary>沒有時鐘時（測試、截圖）用哪個時刻算太陽：上午 10:30（打工）、下午 15:00（約會）。</summary>
        public const int MorningMinute = 10 * 60 + 30;
        public const int AfternoonMinute = 15 * 60;

        /// <summary>店裡的燈在白天的亮度（晚上的幾倍）：開著，但不是主角。燈罩、壁燈、崁燈的發光面也一樣暗一點（<see cref="LampGlowScale"/>）。</summary>
        public const float LampScale = 0.55f;
        public const float LampGlowScale = 0.5f;
        public const float SunIntensity = 2.3f;
        /// <summary>
        /// 窗外的天光：白天的街在背光的那一面也是亮的（屋裡的環境光是全域的，不能只調窗外），窗外的材質加一點自己的亮度（底色 × 這個比例）。
        /// （對照截圖調的：沒有這一點，從店裡看出去像陰天的傍晚。）
        /// </summary>
        public const float StreetSkyLight = 0.42f;
        /// <summary>西窗的天光：窗邊、約會桌那一側往店裡照的寬聚光燈（偏中性的白，不投影）。</summary>
        public static readonly Color WindowLightColor = new Color(0.95f, 0.96f, 1.0f);
        public const float WindowLightIntensity = 1.7f;
        public const float WindowLightRange = 5.5f;
        public const float WindowLightAngle = 150f;

        /// <summary>白天的環境光（店裡：窗戶進來的天光，比晚上亮、中性一點；全域的，窗外也用這一組）。</summary>
        public static readonly Color AmbientSky = new Color(0.60f, 0.59f, 0.57f);
        public static readonly Color AmbientEquator = new Color(0.55f, 0.52f, 0.48f);
        public static readonly Color AmbientGround = new Color(0.41f, 0.37f, 0.32f);
        public const float DayFogStart = 40f;
        public const float DayFogEnd = 500f;

        public enum Look
        {
            Night,
            Day,
        }

        /// <summary>咖啡廳沒有傍晚的版本：早上、下午、傍晚都是白天的樣子（傍晚用下午的）。</summary>
        public static Look LookFor(DayPhase phase) => phase == DayPhase.Night ? Look.Night : Look.Day;

        public Look Current { get; private set; } = Look.Night;
        public DayPhase Phase { get; private set; } = DayPhase.Night;
        public Vector3 SunDirection { get; private set; }
        public Light Sun { get; private set; }
        public Light WindowLight { get; private set; }

        LocationRoot _root;
        CafeMaterials _m;
        Transform _exterior;
        Transform _lighting;
        ReflectionProbe _probe;
        Light[] _interiorLights;
        float[] _interiorIntensity;
        Light[] _streetLights;
        Renderer[] _street;
        uint[] _streetLayers;
        /// <summary>對街大樓的立面晚上亮著的窗（發光貼圖）：白天換成底色貼圖當天光，晚上換回來。</summary>
        Texture _facadeLights;
        readonly List<(Material material, Color baseColor, Color emission, bool emissive)> _nightMaterials = new List<(Material, Color, Color, bool)>();
        float _nextPoll;

        /// <summary>建地點時呼叫（反射探針拍之前）：記下晚上的燈、材質，時段是白天就換成白天（不拍反射探針，建造器最後會拍）。</summary>
        public void Init(LocationRoot root, CafeMaterials m, Transform exterior, Transform lighting, ReflectionProbe probe, DayPhase phase)
        {
            _root = root;
            _m = m;
            _exterior = exterior;
            _lighting = lighting;
            _probe = probe;
            _interiorLights = lighting.GetComponentsInChildren<Light>(true);
            _interiorIntensity = new float[_interiorLights.Length];
            for (int i = 0; i < _interiorLights.Length; i++) _interiorIntensity[i] = _interiorLights[i].intensity;
            var street = new List<Light>();
            foreach (Light light in exterior.GetComponentsInChildren<Light>(true)) street.Add(light);
            _streetLights = street.ToArray();
            _street = exterior.GetComponentsInChildren<Renderer>(true);
            _streetLayers = new uint[_street.Length];
            for (int i = 0; i < _street.Length; i++) _streetLayers[i] = _street[i].renderingLayerMask;
            _facadeLights = m.Facade.GetTexture("_EmissionMap");
            foreach (Material material in DayMaterials())
                _nightMaterials.Add((material, material.GetColor("_BaseColor"), material.GetColor("_EmissionColor"), material.IsKeywordEnabled("_EMISSION")));
            Phase = phase;
            if (LookFor(phase) == Look.Day) Apply(phase, MinuteFor(phase), renderProbe: false);
            _nextPoll = Time.unscaledTime + SceneTime.PollSeconds;
        }

        IEnumerable<Material> DayMaterials() => new[]
        {
            _m.Asphalt, _m.Sidewalk, _m.Curb, _m.RoadLine, _m.HouseWall, _m.HouseRoof, _m.Facade, _m.WindowWarm, _m.WindowCool,
            _m.Shutter, _m.StreetLamp, _m.Pole, _m.VendingBody, _m.LampGlow, _m.Downlight, _m.CeilingLamp, _m.Sconce,
        };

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

        public static int MinuteFor(DayPhase phase)
        {
            if (SceneTime.Override == null && SceneTime.TryGetClock(out GameClock clock)) return clock.MinuteOfDay;
            return phase == DayPhase.Morning ? MorningMinute : AfternoonMinute;
        }

        public void Apply(DayPhase phase, int minute, bool renderProbe)
        {
            Phase = phase;
            if (LookFor(phase) == Look.Day) ApplyDay(phase == DayPhase.Dusk ? DayPhase.Afternoon : phase, minute);
            else ApplyNight();
            if (renderProbe && _probe != null && _probe.isActiveAndEnabled) _probe.RenderProbe();
        }

        void ApplyDay(DayPhase phase, int minute)
        {
            Current = Look.Day;
            foreach (Light light in _streetLights)
                if (light != null) light.enabled = false;
            for (int i = 0; i < _interiorLights.Length; i++)
                if (_interiorLights[i] != null) _interiorLights[i].intensity = _interiorIntensity[i] * LampScale;

            (float azimuth, float elevation) = ApartmentDaySky.SunFor(phase, minute);
            SunDirection = ApartmentDaySky.Direction(azimuth, elevation, North);
            // 方向光的位置不影響照明：放在店裡（和其他燈一起）
            if (Sun == null) Sun = NewLight(SunName, LightType.Directional, new Vector3(0f, S.CeilingHeight - 0.25f, S.Depth / 2f), ExteriorLayers);
            Sun.transform.rotation = Quaternion.LookRotation(-SunDirection, Vector3.up);
            Sun.color = ApartmentDaySky.SunColor(elevation);
            Sun.intensity = SunIntensity;
            Sun.enabled = true;

            if (WindowLight == null)
            {
                // 西牆最北那一格窗（約會桌旁）的窗台上方、往店裡（東邊、稍微往下）照
                (float from, float to) bay = S.SideWindowBays[S.SideWindowBays.Length - 1];
                var position = new Vector3(-S.HalfWidth + 0.12f, (S.SideWindowSill + S.SideWindowHead) / 2f, (bay.from + bay.to) / 2f);
                WindowLight = NewLight(WindowLightName, LightType.Spot, position, InteriorLayers);
                WindowLight.transform.rotation = Quaternion.LookRotation(new Vector3(1f, -0.25f, 0f), Vector3.up);
                WindowLight.spotAngle = WindowLightAngle;
                WindowLight.innerSpotAngle = WindowLightAngle * 0.35f;
                WindowLight.range = WindowLightRange;
                WindowLight.color = WindowLightColor;
            }
            WindowLight.intensity = WindowLightIntensity;
            WindowLight.enabled = true;

            ApartmentDaySky.Palette palette = ApartmentDaySky.For(phase);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = AmbientSky;
            RenderSettings.ambientEquatorColor = AmbientEquator;
            RenderSettings.ambientGroundColor = AmbientGround;
            ApartmentLighting.Fog(true, palette.Horizon, DayFogStart, DayFogEnd);
            SetBackground(palette.Horizon);
            for (int i = 0; i < _street.Length; i++)
                if (_street[i] != null) _street[i].renderingLayerMask = ExteriorLayers;

            // 窗外換成白天的顏色（晚上的底色都很暗：室內的環境光是全域的，也會照到窗外），背光的那一面也有天光
            Street(_m.Asphalt, new Color(0.30f, 0.30f, 0.31f));
            Street(_m.Sidewalk, new Color(0.62f, 0.60f, 0.56f));
            Street(_m.Curb, new Color(0.68f, 0.68f, 0.66f));
            Street(_m.RoadLine, new Color(0.88f, 0.88f, 0.86f));
            Street(_m.HouseWall, new Color(0.80f, 0.76f, 0.68f));
            Street(_m.HouseRoof, new Color(0.30f, 0.30f, 0.32f));
            Street(_m.Facade, new Color(0.80f, 0.75f, 0.67f));
            Street(_m.Shutter, new Color(0.62f, 0.62f, 0.61f));
            Street(_m.StreetLamp, new Color(0.84f, 0.85f, 0.86f));
            Street(_m.Pole, new Color(0.56f, 0.56f, 0.54f));
            Street(_m.VendingBody, new Color(0.80f, 0.80f, 0.79f));
            // 開著的店：店裡的燈白天也開著（淡淡的暖光）；住宅的窗、電視的光：白天是暗的玻璃
            Set(_m.WindowWarm, new Color(0.16f, 0.15f, 0.13f), new Color(1f, 0.80f, 0.58f) * 0.22f);
            Set(_m.WindowCool, new Color(0.14f, 0.16f, 0.19f), Color.black);
            // 店裡的燈罩、壁燈、崁燈的發光面暗一點（白天看起來沒有那麼亮）
            foreach ((Material material, Color _, Color emission, bool _) in _nightMaterials)
                if (material == _m.LampGlow || material == _m.Downlight || material == _m.CeilingLamp || material == _m.Sconce)
                    material.SetColor("_EmissionColor", emission * LampGlowScale);
        }

        /// <summary>窗外的材質：白天的底色，加上天光（底色 × <see cref="StreetSkyLight"/>；立面貼圖原本的亮燈的窗不用）。</summary>
        void Street(Material m, Color baseColor)
        {
            m.SetColor("_BaseColor", baseColor);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            if (m == _m.Facade) m.SetTexture("_EmissionMap", m.GetTexture("_BaseMap"));
            m.SetColor("_EmissionColor", baseColor * StreetSkyLight);
        }

        void ApplyNight()
        {
            Current = Look.Night;
            foreach (Light light in _streetLights)
                if (light != null) light.enabled = true;
            for (int i = 0; i < _interiorLights.Length; i++)
                if (_interiorLights[i] != null) _interiorLights[i].intensity = _interiorIntensity[i];
            if (Sun != null) DestroyObject(Sun.gameObject);
            if (WindowLight != null) DestroyObject(WindowLight.gameObject);
            Sun = null;
            WindowLight = null;
            CafeLocation.ApplyNightEnvironment();
            SetBackground(CarLighting.NightSky);
            for (int i = 0; i < _street.Length; i++)
                if (_street[i] != null) _street[i].renderingLayerMask = _streetLayers[i];
            foreach ((Material material, Color baseColor, Color emission, bool emissive) in _nightMaterials)
            {
                material.SetColor("_BaseColor", baseColor);
                material.SetColor("_EmissionColor", emission);
                if (emissive) material.EnableKeyword("_EMISSION");
                else material.DisableKeyword("_EMISSION");
                if (material == _m.Facade) material.SetTexture("_EmissionMap", _facadeLights);
            }
        }

        static void Set(Material m, Color baseColor, Color emission)
        {
            m.SetColor("_BaseColor", baseColor);
            m.SetColor("_EmissionColor", emission);
        }

        void SetBackground(Color color)
        {
            Color before = _root.CameraBackground;
            _root.CameraBackground = color;
            Camera main = Camera.main;
            if (main != null && main.backgroundColor == before) main.backgroundColor = color;
            if (_probe != null) _probe.backgroundColor = color;
        }

        Light NewLight(string lightName, LightType type, Vector3 position, uint layers)
        {
            var go = new GameObject(lightName);
            go.transform.SetParent(_lighting, false);
            go.transform.localPosition = position;
            var light = go.AddComponent<Light>();
            light.type = type;
            light.shadows = LightShadows.None;
            light.GetUniversalAdditionalLightData().renderingLayers = layers;
            return light;
        }

        static void DestroyObject(GameObject go)
        {
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }
    }
}
