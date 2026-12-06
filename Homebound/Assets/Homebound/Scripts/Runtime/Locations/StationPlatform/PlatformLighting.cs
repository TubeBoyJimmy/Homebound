using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using S = Homebound.Runtime.Locations.StationPlatformSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 月台的燈光與後製（和 CarLighting 同樣的做法）：
    /// - 雨棚下兩排朝下的聚光燈（每排 6 盞，在乘車區上方，張角 150 度，像 LED 燈具一樣只往下照，屋面不會出現光斑），
    ///   樓梯井裡兩盞點光源，再加一盞很弱的偏藍方向光當月光補光，共 15 盞即時燈。
    ///   燈具本身、標誌、自動販賣機、遠方的窗戶都是發光材質，不是即時燈。PC_Renderer 是 Forward+，沒有每個物件 4 盞燈的限制。
    /// - 三色環境光、線性夜霧（遠方的街景融進比夜空亮一點的霧，看起來像城市的光害）、沒有天空盒。
    /// - 一個只在建好時拍一次的反射探針（讓地板、不鏽鋼反射燈具），全域後製：Bloom，不做色調映射（和車廂一致）。
    /// 燈都不投影（陰影的成本高；角落的暗部由 PC_Renderer 的 SSAO 提供）。
    /// </summary>
    public static class PlatformLighting
    {
        /// <summary>地平線附近的霧：比夜空亮一點、偏紫灰（城市的光害）。這裡的顏色是 sRGB（鏡頭背景、霧色都是），畫面上約 (22, 20, 26)。</summary>
        public static readonly Color HorizonHaze = new Color(0.085f, 0.08f, 0.10f);
        /// <summary>
        /// 夜空（鏡頭背景）：比車廂窗外的 CarLighting.NightSky 亮，郊外車站上方有一點光害，大樓的輪廓才分得出來。
        /// 畫面上約 (14, 17, 26)，比地平線的霧暗（2026-12-06 截圖：用 NightSky 時天空是全黑的）。
        /// </summary>
        public static readonly Color NightSky = new Color(0.055f, 0.065f, 0.10f);

        public const float CanopyLightX = 3.3f;
        /// <summary>
        /// 聚光燈放在燈具的高度（3.6 公尺）：放低一點地板會比較亮，但站在燈正下方的人頭頂離燈太近，
        /// 淺色的頭髮、肩膀會變成一片白（2026-12-06 用 0.8 灰的假人量過：燈在 3.25 公尺時頭頂到 254）。
        /// </summary>
        public const float CanopyLightY = 3.6f;
        /// <summary>
        /// 雨棚燈的 z：每排 6 盞，間距 12.8 公尺，避開樓梯井的正上方。+Z 那一半從樓梯井後牆前 2 公尺開始排，
        /// 後牆才照得到（2026-12-06 截圖：燈在 6.4 時在後牆的另一側，後牆一片暗）。
        /// </summary>
        public static readonly float[] CanopyLightZs = { -32f, -19.2f, -6.4f, 9.6f, 22.4f, 35.2f };

        /// <summary>
        /// 雨棚燈的 |x|：在樓梯井旁邊的移到燈具那一排（3.55 公尺，離樓梯井外牆 0.65 公尺）。
        /// 2026-12-06 樓梯井加寬成 5.8 公尺之後，3.3 公尺的燈離外牆只剩 0.4 公尺，牆上照出一大片白。
        /// </summary>
        public static float CanopyLightXAt(float z) => S.FrameInShaft(z) ? Mathf.Max(CanopyLightX, S.FixtureLineX) : CanopyLightX;

        /// <summary>建燈光、霧、反射探針和後製；回傳建出來的後製設定（地點刪掉時要一起刪）。</summary>
        public static VolumeProfile Build(Transform root)
        {
            Transform group = PlatformParts.Group(root, "Lighting");

            foreach (float z in CanopyLightZs)
                foreach (int s in new[] { -1, 1 })
                    SpotLightDown(group, "CanopyLight", new Vector3(s * CanopyLightXAt(z), CanopyLightY, z), 11f, 6.5f, new Color(1f, 0.97f, 0.92f));
            // 樓梯井：樓梯口附近和中間的平台上方各一盞，都在中心線上（樓梯在中間、兩台電扶梯在兩側；樓梯井是有牆的室內，雨棚的燈照不進去）
            PointLight(group, "StairLight", new Vector3(S.StairCenterX, 2.2f, S.StairFootZ + 2.0f), 6f, 1.8f, new Color(1f, 0.96f, 0.9f));
            PointLight(group, "StairLight", new Vector3(0f, S.SoffitY(S.StairFootZ + 7f) - 0.7f, S.StairFootZ + 7f), 9f, 3.0f, new Color(1f, 0.95f, 0.86f));

            var moonGo = new GameObject("MoonFill");
            moonGo.transform.SetParent(group, false);
            moonGo.transform.rotation = Quaternion.Euler(38f, -35f, 0f);
            var moon = moonGo.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.intensity = 0.12f;
            moon.color = new Color(0.62f, 0.7f, 1f);
            moon.shadows = LightShadows.None;

            RenderSettings.skybox = null;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = HorizonHaze;
            RenderSettings.fogStartDistance = 30f;
            RenderSettings.fogEndDistance = 520f;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            // 環境光的顏色和霧色一樣是 sRGB（線性色彩空間的專案會先轉成線性值）
            RenderSettings.ambientSkyColor = new Color(0.40f, 0.40f, 0.43f);
            RenderSettings.ambientEquatorColor = new Color(0.27f, 0.27f, 0.29f);
            // 往下的面（雨棚的屋面底面）只靠環境光：實際上是地板反射上來的光
            RenderSettings.ambientGroundColor = new Color(0.38f, 0.38f, 0.39f);

            var probeGo = new GameObject("ReflectionProbe");
            probeGo.transform.SetParent(group, false);
            probeGo.transform.localPosition = new Vector3(0f, 1.6f, -14f);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            // 和車廂一樣：設定完才叫它畫一次（OnAwake 會在探針剛加上時就錯過）
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.size = new Vector3(S.PlatformWidth + 4f, 8f, S.OpenHalfLength * 2f + 4f);
            probe.center = new Vector3(0f, 1.0f, 14f);
            probe.boxProjection = true;
            probe.resolution = 128;
            probe.clearFlags = ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = NightSky;
            probe.RenderProbe();

            var volumeGo = new GameObject("PostProcess");
            volumeGo.transform.SetParent(group, false);
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = CreateProfile();
            return volume.sharedProfile;
        }

        static void SpotLightDown(Transform parent, string name, Vector3 position, float range, float intensity, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.spotAngle = 150f;
            light.innerSpotAngle = 110f;
            light.range = range;
            light.intensity = intensity;
            light.color = color;
            light.shadows = LightShadows.None;
        }

        static void PointLight(Transform parent, string name, Vector3 position, float range, float intensity, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = range;
            light.intensity = intensity;
            light.color = color;
            light.shadows = LightShadows.None;
        }

        static VolumeProfile CreateProfile()
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "StationPlatformPost";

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
