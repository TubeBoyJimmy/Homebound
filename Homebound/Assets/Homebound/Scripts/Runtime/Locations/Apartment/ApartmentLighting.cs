using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 公寓地點的燈光與環境工具：點光源、全域環境光與霧（RenderSettings，每個地點進來時自己設定）、
    /// 反射探針（建好之後由程式拍一次，同 CarLighting）、後製 Volume（和車廂一樣不做色調映射）。
    /// </summary>
    public static class ApartmentLighting
    {
        public static Light Point(Transform parent, string name, Vector3 position, Color color, float intensity, float range, LightShadows shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = shadows;
            light.shadowStrength = 0.85f;
            light.shadowNearPlane = 0.05f;
            return light;
        }

        /// <summary>三色環境光（天花板方向、水平、地板方向）。室內沒有烘焙的間接光，靠它補牆面互相反射的光。</summary>
        public static void Ambient(Color sky, Color equator, Color ground)
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = equator;
            RenderSettings.ambientGroundColor = ground;
        }

        public static void Fog(bool enabled, Color color, float start, float end)
        {
            RenderSettings.fog = enabled;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = color;
            RenderSettings.fogStartDistance = start;
            RenderSettings.fogEndDistance = end;
        }

        /// <summary>
        /// 反射探針（盒狀投影）：範圍是 center ± size / 2（實際再往外多 5 公分）。先設定好，等整個地點（含燈光）建完再呼叫 RenderProbe 拍一次。
        /// </summary>
        public static ReflectionProbe Probe(Transform parent, string name, Vector3 center, Vector3 size, Color background, int resolution = 128)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            var probe = go.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            // 範圍往外多 5 公分：牆面剛好在邊界上時，混合的權重是 0（會變成預設的天空反射）
            probe.size = size + Vector3.one * 0.1f;
            probe.center = Vector3.zero;
            probe.boxProjection = true;
            // 預設的混合距離是 1 m：電梯只有 1.4 m 寬，整個車廂都會混到預設的天空反射（不鏽鋼變藍），所以幾乎不混合
            probe.blendDistance = 0.02f;
            probe.resolution = resolution;
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = background;
            return probe;
        }

        /// <summary>全域後製：輕微 Bloom，不做色調映射，關掉範本預設的暗角、動態模糊（同 CarLighting）；vignette 可以另外加一點。</summary>
        public static Volume PostProcess(Transform parent, ApartmentOwnedAssets owned, string name, float bloomIntensity, float vignette)
        {
            var profile = owned.Add(ScriptableObject.CreateInstance<VolumeProfile>());
            profile.name = name;
            Tonemapping tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.mode.Override(TonemappingMode.None);
            Bloom bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(bloomIntensity);
            bloom.scatter.Override(0.6f);
            Vignette v = profile.Add<Vignette>(true);
            v.intensity.Override(vignette);
            MotionBlur motionBlur = profile.Add<MotionBlur>(true);
            motionBlur.intensity.Override(0f);
            // 設定檔裡的每個效果也是獨立的 ScriptableObject，一起登記釋放
            foreach (VolumeComponent component in profile.components) owned.Add(component);

            var go = new GameObject("PostProcess");
            go.transform.SetParent(parent, false);
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = profile;
            return volume;
        }
    }
}
