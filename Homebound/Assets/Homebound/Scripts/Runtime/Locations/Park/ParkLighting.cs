using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using S = Homebound.Runtime.Locations.ParkSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 公園的夜間照明與環境（照住家街道 <see cref="HomeStreetLighting"/> 的做法）：
    /// <list type="bullet">
    /// <item>公園燈（<see cref="ParkSpec.Lamps"/>）：細的燈柱、頂上的燈籠形燈具（發光的燈罩、深色的帽子）、往下照的聚光燈（暖白色）。
    /// 會投影子的只有兩盞：入口廣場、約會的長椅旁（<see cref="ParkSpec.MaxShadowedLights"/>）；其他不投影。</item>
    /// <item>很暗、偏藍的月光（不投影）；三色環境光；夜霧和夜空和住家街道一樣（遠處的大樓變成比天空暗的剪影）。</item>
    /// <item>反射探針在水池上方（建好後拍一次）：水面的倒影就是它拍到的燈和窗戶，不做即時反射。</item>
    /// <item>全域後製：不做色調映射、輕微 Bloom（和車廂、街道一樣）。</item>
    /// </list>
    /// </summary>
    public static class ParkLighting
    {
        public const string MoonName = "Moonlight";
        public const string ProbeName = "PondReflectionProbe";
        /// <summary>公園燈的強度、照射範圍（對照截圖調的；住家街道的防犯燈是 36、18 公尺）。</summary>
        public const float LampIntensity = 26f;
        public const float LampRange = 15f;

        /// <summary>公園燈的燈具和光（要在合併網格之前呼叫）。</summary>
        public static void BuildLamps(ParkContext c)
        {
            foreach (S.Lamp lamp in S.Lamps) BuildLamp(c, lamp);
        }

        /// <summary>
        /// 一盞公園燈：底座、往上變細的燈柱（燈具中心高 <see cref="ParkSpec.LampHeight"/>）、圓筒形的發光燈罩、上面的帽子和頂飾。
        /// 光是往下照的聚光燈（燈罩的位置），廣角、暖白色。燈柱有碰撞體。
        /// </summary>
        static void BuildLamp(ParkContext c, S.Lamp lamp)
        {
            ParkMaterials m = c.M;
            Vector3 b = lamp.Position;
            float glassBottom = S.LampHeight - 0.16f, glassTop = S.LampHeight + 0.16f;
            HomeStreetMeshBuilder pole = c.Mesh(m.LampPole, b);
            pole.AddCylinder(b + Vector3.down * 0.02f, b + Vector3.up * 0.35f, 0.11f, 0.09f, 12, false, true);
            pole.AddCylinder(b + Vector3.up * 0.35f, b + Vector3.up * (glassBottom - 0.06f), S.LampPoleRadius, 0.045f, 10, false, false);
            pole.AddCylinder(b + Vector3.up * (glassBottom - 0.08f), b + Vector3.up * glassBottom, 0.12f, 0.15f, 14, true, true);
            c.Mesh(m.LampGlass, b).AddCylinder(b + Vector3.up * glassBottom, b + Vector3.up * glassTop, 0.15f, 0.15f, 16, true, false);
            pole.AddCylinder(b + Vector3.up * glassTop, b + Vector3.up * (glassTop + 0.18f), 0.25f, 0.04f, 16, true, true);
            pole.AddSphere(b + Vector3.up * (glassTop + 0.21f), Vector3.one * 0.035f, 8, 4);
            c.PoleSolid("公園燈", b, glassTop + 0.2f, S.LampPoleRadius + 0.01f);
            c.Spot(lamp.Name, b + Vector3.up * (glassBottom - 0.02f), Vector3.down, LampRange, 155f, 70f, LampIntensity, S.LampColor, lamp.Shadows);
        }

        /// <summary>月光、環境光、霧、反射探針、後製（合併網格之後呼叫）。</summary>
        public static void BuildEnvironment(ParkContext c)
        {
            // 月光：很暗、偏藍，從西南方高處照下來（不投影：會投影子的燈只留給兩盞公園燈）
            c.Directional(MoonName, Quaternion.Euler(48f, 35f, 0f), 0.07f, new Color(0.62f, 0.70f, 0.95f));

            ApplyNightEnvironment();

            var probeGo = new GameObject(ProbeName);
            probeGo.transform.SetParent(c.Lights, false);
            probeGo.transform.position = new Vector3(S.PondCenter.x, 1.0f, S.PondCenter.z);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.size = new Vector3(70f, 30f, 70f);
            probe.boxProjection = false;
            probe.resolution = 128;
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = HomeStreetLighting.NightSky;

            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "ParkPost";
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
            // 設定檔裡的每個效果也是獨立的 ScriptableObject，一起登記釋放
            foreach (VolumeComponent component in profile.components) c.Generated.Add(component);
            var volumeGo = new GameObject("PostProcess");
            volumeGo.transform.SetParent(c.Lights, false);
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = profile;
        }

        /// <summary>
        /// 晚上的全域設定：夜霧、夜空（沒有天空盒）、三色環境光。建地點時設定；白天的公園換回晚上時（<see cref="ParkDaylight"/>）也用這一份。
        /// </summary>
        public static void ApplyNightEnvironment()
        {
            RenderSettings.skybox = null;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = HomeStreetLighting.NightFog;
            RenderSettings.fogStartDistance = 22f;
            RenderSettings.fogEndDistance = 210f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.060f, 0.070f, 0.110f);
            RenderSettings.ambientEquatorColor = new Color(0.040f, 0.042f, 0.055f);
            RenderSettings.ambientGroundColor = new Color(0.020f, 0.020f, 0.022f);
        }

        /// <summary>所有東西都建好之後，叫反射探針拍一次。</summary>
        public static void RenderProbe(ParkContext c)
        {
            ReflectionProbe probe = c.Lights.GetComponentInChildren<ReflectionProbe>();
            if (probe != null) probe.RenderProbe();
        }
    }
}
