using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using S = Homebound.Runtime.Locations.HillTrailSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 山上的步道的光和環境：秋天、晴天的下午三點多。
    /// <list type="bullet">
    /// <item>太陽（主光源，這個地點唯一會投影子的燈）：高度 20 度、從觀景台看在右前方 60 度（<see cref="HillTrailSpec.SunDirection"/>），暖白色。
    /// 步道上，右側的樹和灌木擋住低角度的光，地上有樹影和光斑（光斑畫在地面的著色器裡，人的臉不會被打成花臉）。</item>
    /// <item>環境光（三色）：天空偏藍、四周偏暖的灰、地面偏褐；樹蔭裡、涼亭底下的臉靠它和天空的亮度照亮（穩定、柔和）。</item>
    /// <item>霧（指數）：遠的城市、山一層一層變淡，顏色和天空的地平線一樣（<see cref="HorizonHaze"/>）。</item>
    /// <item>天空（Homebound/Hill Sky）的顏色、太陽的方向；鏡頭的背景色是地平線的霾的顏色。</item>
    /// <item>反射探針（整個地點一個，建好之後拍一次）、地點自己的後製（不做色調映射、輕微的 Bloom，和其他地點一樣）。</item>
    /// <item>兩盞不投影的補光：涼亭裡（屋簷下的反射光，桌邊兩個人的臉）、步道的活動點（樹蔭下的臉）。</item>
    /// </list>
    /// 全域的設定（RenderSettings）由地點自己設定；離開時還原成進來之前的樣子（<see cref="Snapshot"/>）。
    /// </summary>
    public static class HillTrailLighting
    {
        public const string SunName = "Sun";
        public const string ProbeName = "HillReflectionProbe";
        public const string PavilionFillName = "涼亭的補光";
        public const string TrailFillName = "樹蔭的補光";
        /// <summary>爬步道的活動點的樹蔭（只投影子、看不到）：在右前方的常綠樹的樹冠裡，擋住從葉縫漏到臉上的陽光。</summary>
        public const string TrailShadeName = "樹蔭（只投影子）";

        /// <summary>地平線的霾（＝霧的顏色、鏡頭的背景色）：秋天的晴天，帶一點暖的淡灰藍。</summary>
        public static readonly Color HorizonHaze = new Color(0.72f, 0.76f, 0.80f);
        public static readonly Color ZenithBlue = new Color(0.22f, 0.43f, 0.78f);
        /// <summary>太陽那一側的地平線（偏暖）。</summary>
        public static readonly Color SunHorizon = new Color(1.0f, 0.86f, 0.66f);
        /// <summary>霧的濃度（指數）：400 公尺外的城市混進 36% 的霾、1300 公尺外的山 76%。</summary>
        public const float FogDensity = 0.0011f;

        public static readonly Color AmbientSky = new Color(0.44f, 0.53f, 0.68f);
        public static readonly Color AmbientEquator = new Color(0.47f, 0.46f, 0.43f);
        public static readonly Color AmbientGround = new Color(0.22f, 0.19f, 0.15f);

        /// <summary>補光：暖白、很弱、不投影（照亮樹蔭裡、屋簷下的臉，模擬地面的反射光）。</summary>
        public static readonly Color FillColor = new Color(1.0f, 0.90f, 0.78f);
        public const float PavilionFillIntensity = 0.65f;
        public const float PavilionFillRange = 4.5f;
        public const float TrailFillIntensity = 0.75f;
        public const float TrailFillRange = 4f;

        /// <summary>進來之前的全域設定（離開時還原）。</summary>
        public struct Snapshot
        {
            bool _fog;
            FogMode _fogMode;
            Color _fogColor;
            float _fogDensity, _fogStart, _fogEnd;
            AmbientMode _ambientMode;
            Color _ambientSky, _ambientEquator, _ambientGround;
            float _ambientIntensity;
            Material _skybox;
            Light _sun;
            DefaultReflectionMode _reflectionMode;
            float _reflectionIntensity;
            Color _subtractiveShadow;
            public bool Taken { get; private set; }

            public static Snapshot Take()
            {
                return new Snapshot
                {
                    _fog = RenderSettings.fog,
                    _fogMode = RenderSettings.fogMode,
                    _fogColor = RenderSettings.fogColor,
                    _fogDensity = RenderSettings.fogDensity,
                    _fogStart = RenderSettings.fogStartDistance,
                    _fogEnd = RenderSettings.fogEndDistance,
                    _ambientMode = RenderSettings.ambientMode,
                    _ambientSky = RenderSettings.ambientSkyColor,
                    _ambientEquator = RenderSettings.ambientEquatorColor,
                    _ambientGround = RenderSettings.ambientGroundColor,
                    _ambientIntensity = RenderSettings.ambientIntensity,
                    _skybox = RenderSettings.skybox,
                    _sun = RenderSettings.sun,
                    _reflectionMode = RenderSettings.defaultReflectionMode,
                    _reflectionIntensity = RenderSettings.reflectionIntensity,
                    _subtractiveShadow = RenderSettings.subtractiveShadowColor,
                    Taken = true,
                };
            }

            public void Restore()
            {
                if (!Taken) return;
                RenderSettings.fog = _fog;
                RenderSettings.fogMode = _fogMode;
                RenderSettings.fogColor = _fogColor;
                RenderSettings.fogDensity = _fogDensity;
                RenderSettings.fogStartDistance = _fogStart;
                RenderSettings.fogEndDistance = _fogEnd;
                RenderSettings.ambientMode = _ambientMode;
                RenderSettings.ambientSkyColor = _ambientSky;
                RenderSettings.ambientEquatorColor = _ambientEquator;
                RenderSettings.ambientGroundColor = _ambientGround;
                RenderSettings.ambientIntensity = _ambientIntensity;
                RenderSettings.skybox = _skybox;
                RenderSettings.sun = _sun;
                RenderSettings.defaultReflectionMode = _reflectionMode;
                RenderSettings.reflectionIntensity = _reflectionIntensity;
                RenderSettings.subtractiveShadowColor = _subtractiveShadow;
            }
        }

        public static Light Build(HillTrailContext c)
        {
            Light sun = c.Sun(SunName, Quaternion.LookRotation(-S.SunDirection, Vector3.up), S.SunIntensity, S.SunColor);
            // 陰影貼圖用中等解析度以上（URP 只允許在 Play Mode 裡改每盞燈的設定；太陽用管線的設定）
            RenderSettings.sun = sun;
            RenderSettings.skybox = null;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = HorizonHaze;
            RenderSettings.fogDensity = FogDensity;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = AmbientSky;
            RenderSettings.ambientEquatorColor = AmbientEquator;
            RenderSettings.ambientGroundColor = AmbientGround;
            RenderSettings.ambientIntensity = 1f;

            Material sky = c.M.Sky;
            sky.SetColor("_ZenithColor", ZenithBlue);
            sky.SetColor("_HorizonColor", HorizonHaze);
            sky.SetColor("_SunHorizonColor", SunHorizon);
            sky.SetColor("_GroundColor", HorizonHaze * 0.85f);
            sky.SetVector("_SunDirection", S.SunDirection);
            sky.SetColor("_SunColor", S.SunColor);

            // 補光：涼亭的屋簷下（桌子上方，偏西：從空地反射進來的光）、步道的活動點（兩個人的前方、頭的高度）
            Vector3 table = S.DateTable.Center;
            c.Point(PavilionFillName, new Vector3(table.x + 0.9f, 1.9f, table.z - 0.3f), PavilionFillRange, PavilionFillIntensity, FillColor);
            c.Point(TrailFillName, new Vector3(0.1f, 1.7f, S.TrailHeroineStand.z + 1.6f), TrailFillRange, TrailFillIntensity, FillColor);

            ShadeProxy(c, TrailShadeName, (S.TrailHeroineStand + S.TrailPlayerStand) / 2f + Vector3.up * 1.5f, 3.2f, 2.2f);

            var probeGo = new GameObject(ProbeName);
            probeGo.transform.SetParent(c.Lights, false);
            probeGo.transform.position = new Vector3(0f, 8f, 24f);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.size = new Vector3(240f, 120f, 240f);
            probe.boxProjection = false;
            probe.resolution = 128;
            probe.farClipPlane = 1600f;
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = HorizonHaze;

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "HillTrailPost";
            Tonemapping tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.mode.Override(TonemappingMode.None);
            Bloom bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(0.35f);
            bloom.scatter.Override(0.65f);
            Vignette vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0f);
            MotionBlur motionBlur = profile.Add<MotionBlur>(true);
            motionBlur.intensity.Override(0f);
            c.Generated.Add(profile);
            foreach (VolumeComponent component in profile.components) c.Generated.Add(component);
            var volumeGo = new GameObject("PostProcess");
            volumeGo.transform.SetParent(c.Lights, false);
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = profile;
            return sun;
        }

        /// <summary>
        /// 只投影子的方塊（看不到、沒有碰撞體）：從 faces（兩個人的臉的中間）往太陽的方向 4 公尺、在常綠樹的樹冠裡，
        /// 寬 width、高 height（和太陽的光垂直），讓兩個人的臉整個在穩定的樹蔭裡（葉叢的縫漏下來的光斑不會落在臉上；
        /// 地上的光斑另外畫在地面的著色器裡）。
        /// </summary>
        static void ShadeProxy(HillTrailContext c, string name, Vector3 faces, float width, float height)
        {
            Vector3 sun = S.SunDirection;
            var go = new GameObject(name);
            go.transform.SetParent(c.Lights, false);
            go.transform.SetPositionAndRotation(faces + sun * 4f, Quaternion.LookRotation(sun, Vector3.up));
            go.transform.localScale = new Vector3(width, height, 0.4f);
            go.AddComponent<MeshFilter>().sharedMesh = CarMeshes.Cube;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = c.M.LogBark;
            renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            renderer.receiveShadows = false;
        }

        /// <summary>所有東西都建好之後，叫反射探針拍一次。</summary>
        public static void RenderProbe(HillTrailContext c)
        {
            ReflectionProbe probe = c.Lights.GetComponentInChildren<ReflectionProbe>();
            if (probe != null) probe.RenderProbe();
        }
    }
}
