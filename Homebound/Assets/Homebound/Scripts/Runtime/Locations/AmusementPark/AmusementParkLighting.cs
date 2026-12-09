using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using S = Homebound.Runtime.Locations.AmusementParkSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 遊樂園的黃昏（太陽在地平線下約 4 度，blue hour）：
    /// <list type="bullet">
    /// <item>天空：自己的著色器（<see cref="AmusementParkMaterials.Sky"/>），顏色在 <see cref="ApplySky"/>。</item>
    /// <item>夕陽的餘暉：一盞很弱的暖色方向光，從太陽那一側的地平線上 6 度照過來（不投影：天已經暗了，沒有清楚的影子）。</item>
    /// <item>環境光：上面是深藍、水平是帶一點暖的灰紫、地面很暗（三色）；霧是遠方的灰藍紫，遠處的城市變成剪影。</item>
    /// <item>反射探針（廣場上方，建好後拍一次）、這個地點自己的後製：不做色調映射、Bloom 比一般地點強一點（燈串、輪廓燈有一圈光暈）。</item>
    /// </list>
    /// 這些全域設定（RenderSettings）建的時候先記下原本的值，地點刪掉時還原（<see cref="Snapshot"/>）：進別的地點之後環境光和進來之前一樣。
    /// </summary>
    public static class AmusementParkLighting
    {
        public const string GlowLightName = "夕陽的餘暉";
        public const string ProbeName = "PlazaReflectionProbe";

        /// <summary>霧：遠方的灰藍紫（和天空地平線以下的顏色一樣）。</summary>
        public static readonly Color FogColor = new Color(0.040f, 0.040f, 0.072f);
        public const float FogStart = 150f;
        public const float FogEnd = 1650f;
        public static readonly Color AmbientSky = new Color(0.060f, 0.075f, 0.140f);
        public static readonly Color AmbientEquator = new Color(0.070f, 0.056f, 0.066f);
        public static readonly Color AmbientGround = new Color(0.020f, 0.018f, 0.018f);
        /// <summary>鏡頭的背景色（天空沒畫出來時才看得到）：地平線附近的顏色。</summary>
        public static readonly Color CameraBackground = new Color(0.10f, 0.10f, 0.17f);
        public static readonly Color GlowColor = new Color(0.96f, 0.80f, 0.68f);
        public const float GlowIntensity = 0.2f;

        /// <summary>夕陽的方向光、環境光、霧、反射探針、後製。</summary>
        public static Light Build(AmusementParkContext c)
        {
            Vector3 sunH = new Vector3(S.SunDirection.x, 0f, S.SunDirection.z).normalized;
            Vector3 towardGlow = (sunH * Mathf.Cos(S.GlowElevation * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(S.GlowElevation * Mathf.Deg2Rad)).normalized;
            Light glow = c.Directional(c.Lights, GlowLightName, Quaternion.LookRotation(-towardGlow, Vector3.up), GlowIntensity, GlowColor);

            RenderSettings.skybox = null;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = FogColor;
            RenderSettings.fogStartDistance = FogStart;
            RenderSettings.fogEndDistance = FogEnd;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = AmbientSky;
            RenderSettings.ambientEquatorColor = AmbientEquator;
            RenderSettings.ambientGroundColor = AmbientGround;

            var probeGo = new GameObject(ProbeName);
            probeGo.transform.SetParent(c.Lights, false);
            probeGo.transform.position = new Vector3(0f, 2.5f, 12f);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.size = new Vector3(60f, 30f, 60f);
            probe.boxProjection = false;
            probe.resolution = 128;
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = CameraBackground;

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "AmusementParkPost";
            Tonemapping tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.mode.Override(TonemappingMode.None);
            Bloom bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.85f);
            bloom.scatter.Override(0.72f);
            Vignette vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.12f);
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

            ApplySky(c.M.Sky);
            return glow;
        }

        /// <summary>天空的顏色（線性）和太陽、亮星的方向。</summary>
        public static void ApplySky(Material sky)
        {
            sky.SetColor("_ZenithColor", new Color(0.010f, 0.020f, 0.095f));
            sky.SetColor("_UpperColor", new Color(0.026f, 0.055f, 0.230f));
            sky.SetColor("_HorizonColor", new Color(0.150f, 0.125f, 0.250f));
            sky.SetColor("_GlowColor", new Color(1.000f, 0.330f, 0.090f));
            sky.SetColor("_GlowHighColor", new Color(0.420f, 0.150f, 0.240f));
            sky.SetColor("_ShadowColor", new Color(0.050f, 0.060f, 0.160f));
            sky.SetColor("_BeltColor", new Color(0.360f, 0.170f, 0.240f));
            sky.SetColor("_GroundColor", FogColor);
            sky.SetColor("_CityLightColor", new Color(1.0f, 0.78f, 0.50f));
            sky.SetVector("_SunDir", S.SunDirection);
            Vector3 sunH = new Vector3(S.SunDirection.x, 0f, S.SunDirection.z).normalized;
            Vector3 star = (Quaternion.Euler(0f, -24f, 0f) * sunH * Mathf.Cos(13f * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(13f * Mathf.Deg2Rad)).normalized;
            sky.SetVector("_StarDir", star);
            sky.SetFloat("_GlowStrength", 1f);
            sky.SetFloat("_Exposure", 1f);
        }

        public static void RenderProbe(AmusementParkContext c)
        {
            ReflectionProbe probe = c.Lights.GetComponentInChildren<ReflectionProbe>();
            if (probe != null) probe.RenderProbe();
        }

        /// <summary>建地點之前的全域設定（天空、霧、環境光）：地點刪掉時還原。</summary>
        public sealed class Snapshot
        {
            Material _skybox;
            bool _fog;
            FogMode _fogMode;
            Color _fogColor;
            float _fogStart, _fogEnd, _fogDensity;
            AmbientMode _ambientMode;
            Color _ambientSky, _ambientEquator, _ambientGround;
            float _ambientIntensity;

            public static Snapshot Capture()
            {
                return new Snapshot
                {
                    _skybox = RenderSettings.skybox,
                    _fog = RenderSettings.fog,
                    _fogMode = RenderSettings.fogMode,
                    _fogColor = RenderSettings.fogColor,
                    _fogStart = RenderSettings.fogStartDistance,
                    _fogEnd = RenderSettings.fogEndDistance,
                    _fogDensity = RenderSettings.fogDensity,
                    _ambientMode = RenderSettings.ambientMode,
                    _ambientSky = RenderSettings.ambientSkyColor,
                    _ambientEquator = RenderSettings.ambientEquatorColor,
                    _ambientGround = RenderSettings.ambientGroundColor,
                    _ambientIntensity = RenderSettings.ambientIntensity,
                };
            }

            public void Restore()
            {
                RenderSettings.skybox = _skybox;
                RenderSettings.fog = _fog;
                RenderSettings.fogMode = _fogMode;
                RenderSettings.fogColor = _fogColor;
                RenderSettings.fogStartDistance = _fogStart;
                RenderSettings.fogEndDistance = _fogEnd;
                RenderSettings.fogDensity = _fogDensity;
                RenderSettings.ambientMode = _ambientMode;
                RenderSettings.ambientSkyColor = _ambientSky;
                RenderSettings.ambientEquatorColor = _ambientEquator;
                RenderSettings.ambientGroundColor = _ambientGround;
                RenderSettings.ambientIntensity = _ambientIntensity;
            }
        }
    }
}
