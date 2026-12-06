using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 車廂的燈光與後製：
    /// - 天花板兩條 LED 燈帶下方各一排點光源（實際照明；燈帶本身是發光材質）。
    /// - 三色環境光：天花板亮、地板暗；夜霧和夜空（沒有天空盒）。
    /// - 一個只在開始時拍一次的反射探針，讓不鏽鋼扶桿和玻璃反射車內（PC 畫質要開「即時反射探針」）。
    /// - 全域後製：輕微 Bloom（讓燈帶微微發光），並把範本預設設定檔裡的色調映射、暗角、動態模糊關掉。
    ///   不做色調映射（Tonemapping = None）：2026-12-06 對照截圖，Neutral 會讓卡通膚色變淡、對比變低。
    /// 角落陰影（SSAO）由 PC_Renderer 本來就有的功能提供。
    /// </summary>
    public static class CarLighting
    {
        /// <summary>夜空的顏色（攝影機背景、反射探針背景）。</summary>
        public static readonly Color NightSky = new Color(0.012f, 0.016f, 0.035f);
        /// <summary>地平線附近的霧：比夜空亮一點、偏暖，看起來像城市的光害。</summary>
        public static readonly Color HorizonHaze = new Color(0.026f, 0.023f, 0.036f);

        const float LightSpacing = 3.2f;
        const float LightRowX = 0.55f;

        /// <summary>機廠的夜空：沒有城市光害那麼亮，偏藍。</summary>
        public static readonly Color DepotSky = new Color(0.008f, 0.011f, 0.022f);

        /// <summary>
        /// depot = true：停在機廠裡（E5）。車內燈只剩夜間待機的微光；主要光源是窗外照明塔的冷白光，
        /// 從左側的窗戶斜照進來（會在地板和座椅上投下窗框的影子）；環境光和霧都暗很多。
        /// </summary>
        public static void Build(Transform root, bool depot = false)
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
                    light.intensity = depot ? 0.1f : 0.9f;
                    light.color = depot ? new Color(1f, 0.9f, 0.78f) : new Color(1f, 0.97f, 0.92f);
                    light.shadows = LightShadows.None;
                }
            }

            // 夜空與夜霧：天空用攝影機的純色背景（見 GameRoot），遠處的街景融進比天空亮一點的霧（城市光害）
            RenderSettings.skybox = null;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = depot ? new Color(0.02f, 0.024f, 0.035f) : HorizonHaze;
            RenderSettings.fogStartDistance = depot ? 30f : 40f;
            RenderSettings.fogEndDistance = depot ? 900f : 650f;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = depot ? new Color(0.13f, 0.14f, 0.17f) : new Color(0.44f, 0.44f, 0.46f);
            RenderSettings.ambientEquatorColor = depot ? new Color(0.1f, 0.11f, 0.13f) : new Color(0.36f, 0.36f, 0.37f);
            RenderSettings.ambientGroundColor = depot ? new Color(0.05f, 0.05f, 0.06f) : new Color(0.22f, 0.22f, 0.23f);

            if (depot)
            {
                // 照明塔的光：從左側高處斜照進車窗
                var flood = new GameObject("FloodlightThroughWindows");
                flood.transform.SetParent(group, false);
                flood.transform.rotation = Quaternion.LookRotation(new Vector3(1f, -0.55f, 0.15f).normalized, Vector3.up);
                var light = flood.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 0.8f;
                light.color = new Color(0.82f, 0.88f, 1f);
                light.shadows = LightShadows.Soft;
            }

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
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = depot ? DepotSky : NightSky;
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
