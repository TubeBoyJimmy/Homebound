using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 街道的夜間照明與環境：
    /// <list type="bullet">
    /// <item>光主要來自路燈（防犯燈的聚光燈，地上一圈圈的光池）、便利商店（店裡的燈透過玻璃、招牌上方的投光燈）、
    /// 自動販賣機、公寓大樓玄關的燈；住宅的窗戶、招牌、燈具都是發光材質，不是燈。即時燈光的數量見 <see cref="HomeStreetSpec.MaxRealtimeLights"/>。</item>
    /// <item>很暗的月光（偏藍的方向光，有淡淡的影子），環境光也很暗、偏藍，讓沒有燈的地方還看得出輪廓。</item>
    /// <item>夜空（攝影機的背景色，和車廂窗外的夜空一樣）和夜霧：霧比天空暗，遠處的房子變成比天空暗的剪影，路的盡頭沒入黑暗。</item>
    /// <item>反射探針（建好後畫一次）、全域後製（和車廂一樣：不做色調映射、輕微 Bloom，關掉暗角和動態模糊）。</item>
    /// </list>
    /// 這些全域設定（RenderSettings）由每個地點自己設定，下一個地點會蓋掉。
    /// </summary>
    public static class HomeStreetLighting
    {
        /// <summary>
        /// 夜空：比車廂窗外的夜空（<see cref="CarLighting.NightSky"/>）亮一點的深藍色——站在室外、眼睛適應了黑暗，
        /// 郊外的天空帶著一點城市的光害。
        /// </summary>
        public static readonly Color NightSky = new Color(0.024f, 0.032f, 0.062f);
        /// <summary>夜霧的顏色：比夜空暗，遠處的房子變成比天空暗的剪影，路的盡頭沒入黑暗。</summary>
        public static readonly Color NightFog = new Color(0.011f, 0.013f, 0.024f);

        public static void Build(HomeStreetContext c)
        {
            // 月光：很暗、偏藍，從西南方高處照下來
            c.Directional("Moonlight", Quaternion.Euler(48f, 35f, 0f), 0.06f, new Color(0.62f, 0.70f, 0.95f), shadows: true);

            // 公寓大樓的玄關（遮雨棚下、自動門前的步道和門廳）和兩戶人家的門燈：暖色的點光源（不投影）
            c.Point("ApartmentEntrance", new Vector3(HomeStreetSpec.ApartmentFrontX - 1.2f, HomeStreetSpec.ApartmentCanopyBottom - 0.75f,
                HomeStreetSpec.ApartmentDoorCenterZ), 8f, 1.7f, new Color(1f, 0.86f, 0.66f));
            foreach (string lot in new[] { "W2", "E4" })
                if (c.PorchLamps.TryGetValue(lot, out Vector3 lamp))
                    c.Point("PorchLight_" + lot, lamp, 4.5f, 0.7f, new Color(1f, 0.8f, 0.55f));

            RenderSettings.skybox = null;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = NightFog;
            RenderSettings.fogStartDistance = 18f;
            RenderSettings.fogEndDistance = 210f;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.055f, 0.064f, 0.10f);
            RenderSettings.ambientEquatorColor = new Color(0.036f, 0.038f, 0.05f);
            RenderSettings.ambientGroundColor = new Color(0.018f, 0.018f, 0.02f);

            var probeGo = new GameObject("ReflectionProbe");
            probeGo.transform.SetParent(c.Lights, false);
            probeGo.transform.position = new Vector3(-3f, 1.6f, -2f);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            // 和車廂一樣：設定完之後由程式叫它畫一次（RenderProbe 在所有東西建好之後呼叫）
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.size = new Vector3(120f, 40f, 120f);
            probe.boxProjection = false;
            probe.resolution = 128;
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = NightSky;

            var volumeGo = new GameObject("PostProcess");
            volumeGo.transform.SetParent(c.Lights, false);
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            VolumeProfile profile = CreateProfile();
            c.Generated.Add(profile);
            volume.sharedProfile = profile;
        }

        /// <summary>所有東西都建好之後，叫反射探針畫一次。</summary>
        public static void RenderProbe(HomeStreetContext c)
        {
            ReflectionProbe probe = c.Lights.GetComponentInChildren<ReflectionProbe>();
            if (probe != null) probe.RenderProbe();
        }

        /// <summary>和車廂一樣的後製（<see cref="CarLighting"/>）：不做色調映射、輕微 Bloom，關掉暗角和動態模糊。</summary>
        static VolumeProfile CreateProfile()
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "HomeStreetPost";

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
            return profile;
        }
    }
}
