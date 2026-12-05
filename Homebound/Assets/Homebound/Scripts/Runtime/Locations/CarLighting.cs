using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 車廂的燈光與後製：
    /// - 天花板兩條 LED 燈帶下方各一排點光源（實際照明；燈帶本身是發光材質）。
    /// - 三色環境光：天花板亮、地板暗。
    /// - 一個只在開始時拍一次的反射探針，讓不鏽鋼扶桿和玻璃反射車內（PC 畫質要開「即時反射探針」）。
    /// - 全域後製：輕微 Bloom（讓燈帶微微發光），並把範本預設設定檔裡的色調映射、暗角、動態模糊關掉。
    ///   不做色調映射（Tonemapping = None）：2026-12-06 對照截圖，Neutral 會讓卡通膚色變淡、對比變低。
    /// 角落陰影（SSAO）由 PC_Renderer 本來就有的功能提供。
    /// </summary>
    public static class CarLighting
    {
        const float LightSpacing = 3.2f;
        const float LightRowX = 0.55f;

        public static void Build(Transform root)
        {
            var group = new GameObject("Lighting").transform;
            group.SetParent(root, false);

            for (float z = -2.5f * LightSpacing; z <= 2.5f * LightSpacing + 0.01f; z += LightSpacing)
            {
                foreach (float x in new[] { -LightRowX, LightRowX })
                {
                    var go = new GameObject("CeilingLight");
                    go.transform.SetParent(group, false);
                    go.transform.localPosition = new Vector3(x, TrainCarSpec.CeilingHeight - 0.08f, z);
                    var light = go.AddComponent<Light>();
                    light.type = LightType.Point;
                    light.range = 3.4f;
                    light.intensity = 0.9f;
                    light.color = new Color(1f, 0.97f, 0.92f);
                    light.shadows = LightShadows.None;
                }
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.44f, 0.44f, 0.46f);
            RenderSettings.ambientEquatorColor = new Color(0.36f, 0.36f, 0.37f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.22f, 0.23f);

            var probeGo = new GameObject("ReflectionProbe");
            probeGo.transform.SetParent(group, false);
            probeGo.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            // 「啟動時畫一次」（OnAwake）在探針剛加上、還是預設的烘焙模式時就錯過了，
            // 所以改成設定完之後由程式叫它畫一次（2026-12-06 實測：OnAwake 時貼圖一直是空的）。
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.size = new Vector3(TrainCarSpec.InteriorWidth, TrainCarSpec.CeilingHeight + 0.2f, TrainCarSpec.InteriorLength);
            probe.center = new Vector3(0f, TrainCarSpec.CeilingHeight / 2f - 1.2f, 0f);
            probe.boxProjection = true;
            probe.resolution = 128;
            probe.RenderProbe();

            var volumeGo = new GameObject("PostProcess");
            volumeGo.transform.SetParent(group, false);
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = CreateProfile();
        }

        static VolumeProfile CreateProfile()
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "TrainCarPost";

            Tonemapping tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.mode.Override(TonemappingMode.None);

            Bloom bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(0.35f);
            bloom.scatter.Override(0.6f);

            Vignette vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0f);

            MotionBlur motionBlur = profile.Add<MotionBlur>(true);
            motionBlur.intensity.Override(0f);
            return profile;
        }
    }
}
