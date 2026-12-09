using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using S = Homebound.Runtime.Locations.BeachSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 海邊的光和環境（全部照 <see cref="BeachTimeOfDay"/> 那一組）：
    /// <list type="bullet">
    /// <item>陽光：一盞方向光（會投影子；這個地點唯一會投影子的燈），從海那一側低低地照過來，暖橘色。</item>
    /// <item>環境光：有方向的（球諧）——朝太陽那一側暖（地平線的金橘），朝陸地那一側偏藍紫（東邊的天空），朝上是天空的淡藍紫，朝下是沙和木棧道反上來的暖色。
    /// 逆光時臉不會黑成一片。</item>
    /// <item>兩盞補光（不投影子；陸地那一側的天空和沙灘反射上來的光）：展望台、西端沙地上兩個人的臉。</item>
    /// <item>霧（遠景變淡，接到地平線的顏色）、反射探針（建好後拍一次：濕的沙、欄杆的不鏽鋼、木頭映出夕陽的天空）、後製（和其他地點一樣：不做色調映射、輕微的 Bloom）。</item>
    /// <item>天空、海的著色器的全域變數（太陽、天空、雲、海的顏色、浪）。</item>
    /// </list>
    /// 這些全域設定（RenderSettings）離開時還原（<see cref="Snapshot"/>，由 <see cref="BeachLocation"/> 在刪掉時呼叫）：
    /// 咖啡廳、水族館這類不自己設定環境光的地點，進去之後和來海邊之前一樣。
    /// </summary>
    public static class BeachLighting
    {
        public const string SunName = "Sun";
        public const string LookoutFillName = "SunsetFill";
        public const string ShellsFillName = "ShellsFill";
        public const string ProbeName = "BeachReflectionProbe";
        public const string VolumeName = "PostProcess";

        /// <summary>陽光的陰影偏移（太陽很低：法線偏移大一點，地面、木棧道才不會出現條紋）。</summary>
        public const float SunShadowBias = 0.25f;
        public const float SunShadowNormalBias = 0.9f;
        /// <summary>補光的強度（乘上那一組的 <see cref="BeachTimeOfDay.FillIntensity"/>）、範圍、光錐。</summary>
        public const float FillRange = 9f;
        public const float FillAngle = 110f;

        public static void Build(BeachContext c)
        {
            BeachTimeOfDay t = c.Time;
            // 陽光
            Light sun = c.Directional(SunName, Quaternion.LookRotation(-t.LightDirection, Vector3.up), t.SunLightIntensity, t.SunLightColor, shadows: true);
            BeachContext.SetShadowBias(sun, SunShadowBias, SunShadowNormalBias);
            RenderSettings.sun = sun;

            // 補光：展望台（看夕陽的兩個人的臉）、西端沙地（撿貝殼）
            Vector3 sunsetFaces = (S.SunsetPlayer + S.SunsetHeroine) / 2f + Vector3.up * 1.45f;
            Vector3 lookoutFill = new Vector3(sunsetFaces.x + 0.6f, 2.6f, S.PromenadeLandZ + 1.0f);
            c.Spot(LookoutFillName, lookoutFill, sunsetFaces - lookoutFill, FillRange, FillAngle, 60f, t.FillIntensity, t.FillColor);
            Vector3 shellsFaces = (S.ShellsPlayer + S.ShellsHeroine) / 2f + Vector3.up * 1.3f;
            Vector3 shellsFill = new Vector3(shellsFaces.x + 0.4f, 2.5f, shellsFaces.z - 3.4f);
            c.Spot(ShellsFillName, shellsFill, shellsFaces - shellsFill, FillRange, FillAngle, 60f, t.FillIntensity, t.FillColor);

            // 環境光、霧、天空
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = t.AmbientSky * t.AmbientIntensity;
            RenderSettings.ambientEquatorColor = t.AmbientEquator * t.AmbientIntensity;
            RenderSettings.ambientGroundColor = t.AmbientGround * t.AmbientIntensity;
            RenderSettings.ambientProbe = AmbientProbe(t);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = t.FogColor;
            RenderSettings.fogStartDistance = t.FogStart;
            RenderSettings.fogEndDistance = t.FogEnd;
            ApplyShaderGlobals(t);

            // 反射探針：步道的中間，涵蓋步道、展望台、沙地、近的沙灘（天空的球也拍進去）
            var probeGo = new GameObject(ProbeName);
            probeGo.transform.SetParent(c.Lights, false);
            probeGo.transform.position = new Vector3(-6f, 1.6f, 2.5f);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.size = new Vector3(150f, 60f, 150f);
            probe.boxProjection = false;
            probe.resolution = 128;
            probe.hdr = true;
            probe.farClipPlane = 1500f;
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = t.Background;

            // 後製：和其他地點一樣（不做色調映射、輕微 Bloom，關掉暗角和動態模糊）
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "BeachPost";
            Tonemapping tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.mode.Override(TonemappingMode.None);
            Bloom bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(0.45f);
            bloom.scatter.Override(0.65f);
            Vignette vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0f);
            MotionBlur motionBlur = profile.Add<MotionBlur>(true);
            motionBlur.intensity.Override(0f);
            c.Generated.Add(profile);
            foreach (VolumeComponent component in profile.components) c.Generated.Add(component);
            var volumeGo = new GameObject(VolumeName);
            volumeGo.transform.SetParent(c.Lights, false);
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = profile;
        }

        /// <summary>所有東西都建好之後，叫反射探針拍一次。</summary>
        public static void RenderProbe(BeachContext c)
        {
            ReflectionProbe probe = c.Lights.GetComponentInChildren<ReflectionProbe>();
            if (probe != null) probe.RenderProbe();
        }

        /// <summary>
        /// 有方向的環境光（球諧）：基本的三色（朝上、水平、朝下）再加上「太陽那一側的地平線比較亮、比較暖」——
        /// 面向海的臉、欄杆的柱子的海那一面是暖的，面向陸地的那一面偏藍紫。
        /// </summary>
        public static SphericalHarmonicsL2 AmbientProbe(BeachTimeOfDay t)
        {
            var sh = new SphericalHarmonicsL2();
            Color sky = t.AmbientSky.linear * t.AmbientIntensity;
            Color equator = t.AmbientEquator.linear * t.AmbientIntensity;
            Color ground = t.AmbientGround.linear * t.AmbientIntensity;
            // 底：三色的平均
            sh.AddAmbientLight((sky + equator * 2f + ground) / 4f * 0.55f);
            // 天空從上面、地面從下面
            sh.AddDirectionalLight(Vector3.down, sky, 0.55f);
            sh.AddDirectionalLight(Vector3.up, ground, 0.45f);
            // 太陽那一側的地平線（暖）、反方向（偏藍紫）：方向是「光往哪裡走」
            Vector3 sunward = new Vector3(t.SunDirection.x, 0.15f, t.SunDirection.z).normalized;
            sh.AddDirectionalLight(-sunward, t.HorizonSun.linear * t.AmbientIntensity, 0.55f);
            Vector3 away = new Vector3(-t.SunDirection.x, 0.25f, -t.SunDirection.z).normalized;
            sh.AddDirectionalLight(-away, t.HorizonAway.linear * t.AmbientIntensity, 0.22f);
            return sh;
        }

        /// <summary>天空、海的著色器的全域變數（線性的值）。</summary>
        public static void ApplyShaderGlobals(BeachTimeOfDay t)
        {
            Vector3 sun = t.SunDirection;
            float radius = S.SunDiscDiameter * 0.5f * Mathf.Deg2Rad;
            Shader.SetGlobalVector("_HbBeachSunDir", new Vector4(sun.x, sun.y, sun.z, radius));
            Shader.SetGlobalVector("_HbBeachSunDisc", BeachTimeOfDay.Linear(t.SunDiscColor, t.SunDiscIntensity));
            Shader.SetGlobalVector("_HbBeachSunLight", BeachTimeOfDay.Linear(t.SunLightColor, t.SunLightIntensity));
            Shader.SetGlobalVector("_HbBeachZenith", BeachTimeOfDay.Linear(t.Zenith));
            Shader.SetGlobalVector("_HbBeachUpper", BeachTimeOfDay.Linear(t.UpperSky));
            Shader.SetGlobalVector("_HbBeachHorizonAway", BeachTimeOfDay.Linear(t.HorizonAway));
            Shader.SetGlobalVector("_HbBeachHorizonSun", BeachTimeOfDay.Linear(t.HorizonSun));
            Shader.SetGlobalVector("_HbBeachGlow", BeachTimeOfDay.Linear(t.SunGlow, t.SunGlowIntensity));
            Shader.SetGlobalVector("_HbBeachCloudLit", BeachTimeOfDay.Linear(t.CloudLit));
            Vector4 shade = BeachTimeOfDay.Linear(t.CloudShade);
            shade.w = t.CloudCover;
            Shader.SetGlobalVector("_HbBeachCloudShade", shade);
            Vector4 ambient = BeachTimeOfDay.Linear(t.AmbientSky, t.AmbientIntensity);
            Shader.SetGlobalVector("_HbBeachAmbient", ambient);
            Shader.SetGlobalVector("_HbBeachSeaDeep", BeachTimeOfDay.Linear(t.SeaDeep));
            Shader.SetGlobalVector("_HbBeachSeaShallow", BeachTimeOfDay.Linear(t.SeaShallow));
            Vector4 foam = BeachTimeOfDay.Linear(t.Foam);
            foam.w = t.GlitterIntensity;
            Shader.SetGlobalVector("_HbBeachFoam", foam);
            Shader.SetGlobalVector("_HbBeachWave", new Vector4(S.SwellPeriod, S.SwellWavelength, S.SwellAmplitude, S.BreakDistance));
            Shader.SetGlobalVector("_HbBeachSwash", new Vector4(S.SwashAmplitude, S.SeaLevel, 0f, 0f));
        }

        /// <summary>
        /// 進海邊之前的全域設定（環境光、霧、天空、太陽、反射）：建地點時記下來，地點刪掉時還原。
        /// </summary>
        public sealed class Snapshot
        {
            AmbientMode _ambientMode;
            Color _ambientSky, _ambientEquator, _ambientGround, _ambientLight;
            float _ambientIntensity;
            SphericalHarmonicsL2 _ambientProbe;
            bool _fog;
            FogMode _fogMode;
            Color _fogColor;
            float _fogStart, _fogEnd, _fogDensity;
            Material _skybox;
            Light _sun;
            DefaultReflectionMode _reflectionMode;
            Texture _customReflection;
            float _reflectionIntensity;
            Color _subtractiveShadow;

            public static Snapshot Capture()
            {
                return new Snapshot
                {
                    _ambientMode = RenderSettings.ambientMode,
                    _ambientSky = RenderSettings.ambientSkyColor,
                    _ambientEquator = RenderSettings.ambientEquatorColor,
                    _ambientGround = RenderSettings.ambientGroundColor,
                    _ambientLight = RenderSettings.ambientLight,
                    _ambientIntensity = RenderSettings.ambientIntensity,
                    _ambientProbe = RenderSettings.ambientProbe,
                    _fog = RenderSettings.fog,
                    _fogMode = RenderSettings.fogMode,
                    _fogColor = RenderSettings.fogColor,
                    _fogStart = RenderSettings.fogStartDistance,
                    _fogEnd = RenderSettings.fogEndDistance,
                    _fogDensity = RenderSettings.fogDensity,
                    _skybox = RenderSettings.skybox,
                    _sun = RenderSettings.sun,
                    _reflectionMode = RenderSettings.defaultReflectionMode,
                    _customReflection = RenderSettings.customReflectionTexture,
                    _reflectionIntensity = RenderSettings.reflectionIntensity,
                    _subtractiveShadow = RenderSettings.subtractiveShadowColor,
                };
            }

            public void Restore()
            {
                RenderSettings.ambientMode = _ambientMode;
                RenderSettings.ambientSkyColor = _ambientSky;
                RenderSettings.ambientEquatorColor = _ambientEquator;
                RenderSettings.ambientGroundColor = _ambientGround;
                RenderSettings.ambientLight = _ambientLight;
                RenderSettings.ambientIntensity = _ambientIntensity;
                RenderSettings.ambientProbe = _ambientProbe;
                RenderSettings.fog = _fog;
                RenderSettings.fogMode = _fogMode;
                RenderSettings.fogColor = _fogColor;
                RenderSettings.fogStartDistance = _fogStart;
                RenderSettings.fogEndDistance = _fogEnd;
                RenderSettings.fogDensity = _fogDensity;
                RenderSettings.skybox = _skybox;
                RenderSettings.sun = _sun;
                RenderSettings.defaultReflectionMode = _reflectionMode;
                RenderSettings.customReflectionTexture = _customReflection;
                RenderSettings.reflectionIntensity = _reflectionIntensity;
                RenderSettings.subtractiveShadowColor = _subtractiveShadow;
            }
        }
    }
}
