#if URP_SCREEN_SPACE_REFLECTION && SURFACE_CACHE
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Rendering.Lab
{
    /// <summary>
    /// 【畫面實驗室（render-lab 分支專用）】螢幕空間反射、光線追蹤的間接光（Surface Cache GI）的開關：PageUp＝反射、PageDown＝間接光。
    /// <para>
    /// 這兩個是 URP 17.6 的預覽功能，要專案加 <c>URP_SCREEN_SPACE_REFLECTION</c>、<c>SURFACE_CACHE</c> 兩個符號，PC_Renderer 上加兩個 Renderer Feature（預設 m_Active: 0）。
    /// 沒有那兩個符號時這整個檔案不編（主線沒有這些設定，切回主線也編得過）。
    /// </para>
    /// <list type="bullet">
    /// <item>預設全關。不按任何鍵的時候什麼都不做：不建任何物件、不改任何資產（每幀只看一下兩個鍵）。</item>
    /// <item>打開時：切 PC_Renderer 上那個 Feature 的開關（只有桌面那一組畫質；Mobile_Renderer 沒有這兩個 Feature）、加一個全域的 Volume 放兩個功能的參數，
    /// 並照現在的地點調整（<see cref="LabLocationAdjust"/>：誰參加間接光、水族館的水槽換成有 DepthNormals／Meta 的實驗版著色器、發光的材質算進間接光）。</item>
    /// <item><b>角色收間接光</b>（第二輪）：角色不用換著色器——專案的角色著色器 <c>Homebound/MToon10 Fade</c> 自己有 <c>_SCREEN_SPACE_IRRADIANCE</c> 的變體
    /// （<c>Shaders/MToon10Fade/hb_character_gi.hlsl</c>），間接光打開時 URP 開這個關鍵字，女主角、乘客就收得到。強度 <see cref="CharacterGiStrength"/>
    /// （Shift+PageDown 依序切 <see cref="CharacterGiLevels"/>；0 ＝ 和原本一樣）、亮度下限 <see cref="CharacterGiFloor"/> 用全域的著色器參數傳。</item>
    /// <item>VR（<see cref="XRSettings.isDeviceActive"/>）時一律關；這台電腦不支援（沒有 compute shader）時間接光開不了。不能開的原因寫在狀態那一行。</item>
    /// <item>換地點：前一個地點的調整還原，新的地點重新調整。關掉、離開 Play Mode 時全部還原（Feature 的 m_Active 回到原本的值：資產不會被存成開著的樣子）。</item>
    /// <item>狀態畫在畫面左下角的一小行字（IMGUI），除錯面板（F1）關著時不顯示；第一次按這兩個鍵之後才出現。</item>
    /// </list>
    /// 建置的注意：URP 建置時只保留「打開的」Renderer Feature 的著色器變體，這種「預設關、執行時才打開」的做法只在 Editor 裡有效（見 tools-render-lab/results/lab-settings.md）。
    /// </summary>
    public static class RenderLabKeys
    {
        public const string ReflectionFeatureType = "ScreenSpaceReflectionRendererFeature";
        public const string IndirectFeatureType = "SurfaceCacheGIRendererFeature";

        /// <summary>使用者要的（按 PageUp／PageDown 切換；量測、測試可以直接設）。實際開沒開看 <see cref="ReflectionsOn"/>、<see cref="IndirectOn"/>。</summary>
        public static bool WantReflections { get; set; }
        public static bool WantIndirect { get; set; }
        /// <summary>這一幀實際打開了沒有。</summary>
        public static bool ReflectionsOn { get; private set; }
        public static bool IndirectOn { get; private set; }
        /// <summary>開不了的原因（空字串＝可以開）。</summary>
        public static string ReflectionsBlocked { get; private set; } = "";
        public static string IndirectBlocked { get; private set; } = "";

        /// <summary>【可注入】現在是不是在 VR（測試用）。null 時看 <see cref="XRSettings.isDeviceActive"/>。</summary>
        public static Func<bool> VrActiveOverride;

        // ---- 反射的參數（照上一輪 aquart 在水族館調的：地板 0.55 算、木頭 0.40 不算） ----
        public const float ReflectionMinSmoothness = 0.45f;
        public const float ReflectionFadeStart = 0.55f;

        // ---- 角色收間接光（量法、為什麼是這些數字：tools-render-lab/results-gi/character-gi.md） ----
        /// <summary>Shift+PageDown 依序輪流的強度（最後一個之後回到 0）。</summary>
        public static readonly float[] CharacterGiLevels = { 0f, 0.5f, 1f, 1.5f, 2f };
        /// <summary>預設的強度：間接光 = SH ＋（螢幕空間的間接光 − SH）× 強度。</summary>
        public const float DefaultCharacterGiStrength = 1f;
        /// <summary>預設的亮度下限：角色的間接光不低於原本 SH 的這麼多倍（本來就亮的地方不會因為間接光變暗、變髒）。</summary>
        public const float DefaultCharacterGiFloor = 0.95f;
        /// <summary>著色器的全域參數（<c>hb_character_gi.hlsl</c>）。沒有人設的時候是 0：和原本一樣、沒有下限。</summary>
        public const string CharacterGiStrengthProperty = "_HbCharacterGiStrength";
        public const string CharacterGiFloorProperty = "_HbCharacterGiFloor";
        static readonly int s_characterGiStrengthId = Shader.PropertyToID(CharacterGiStrengthProperty);
        static readonly int s_characterGiFloorId = Shader.PropertyToID(CharacterGiFloorProperty);

        /// <summary>
        /// 角色收間接光的強度（0 ＝ 和沒有這個功能時一模一樣）。只有間接光開著時有作用；設定選單的「角色收間接光（預覽）」關掉時是 0。
        /// 間接光開著時改了馬上交給著色器（不等下一次 <see cref="Apply"/>）。
        /// </summary>
        public static float CharacterGiStrength
        {
            get => s_characterGiStrength;
            set
            {
                s_characterGiStrength = Mathf.Max(0f, value);
                if (s_characterGiStrength > 0f) s_lastCharacterGiStrength = s_characterGiStrength;
                if (IndirectOn) Shader.SetGlobalFloat(s_characterGiStrengthId, s_characterGiStrength);
            }
        }
        /// <summary>亮度下限（量測用；平常是 <see cref="DefaultCharacterGiFloor"/>，0 ＝ 不設下限）。間接光開著時改了馬上交給著色器。</summary>
        public static float CharacterGiFloor
        {
            get => s_characterGiFloor;
            set
            {
                s_characterGiFloor = Mathf.Max(0f, value);
                if (IndirectOn) Shader.SetGlobalFloat(s_characterGiFloorId, s_characterGiFloor);
            }
        }
        static float s_characterGiStrength = DefaultCharacterGiStrength;
        static float s_lastCharacterGiStrength = DefaultCharacterGiStrength;
        static float s_characterGiFloor = DefaultCharacterGiFloor;

        static readonly List<(ScriptableRendererFeature feature, bool wasActive)> s_saved = new List<(ScriptableRendererFeature, bool)>();
        static GameObject s_holder;
        static Volume s_volume;
        static VolumeProfile s_profile;
        static ScreenSpaceReflectionVolumeSettings s_ssr;
        static SurfaceCacheGIVolumeOverride s_gi;
        static LocationRoot s_location;
        static bool s_touched;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Install()
        {
            Application.onBeforeRender -= OnBeforeRender;
            Application.onBeforeRender += OnBeforeRender;
            WantReflections = WantIndirect = false;
            ReflectionsOn = IndirectOn = false;
            ReflectionsBlocked = IndirectBlocked = "";
            VrActiveOverride = null;
            s_saved.Clear();
            s_holder = null;
            s_volume = null;
            s_profile = null;
            s_ssr = null;
            s_gi = null;
            s_location = null;
            s_touched = false;
            s_characterGiStrength = s_lastCharacterGiStrength = DefaultCharacterGiStrength;
            s_characterGiFloor = DefaultCharacterGiFloor;
        }

        /// <summary>
        /// 設定選單「特效」頁的「實驗功能」：開關登記進去，和 PageUp／PageDown／Shift+PageDown 是同一組狀態（哪邊改，另一邊都跟著）。
        /// 「角色收間接光（預覽）」：開 ＝ 強度回到上一次不是 0 的值（一開始是預設值），關 ＝ 強度 0；間接光關著時沒有作用（字串表的名稱裡有寫）。
        /// 開關會存在設定檔，下次進遊戲照存的值打開。排在 SubsystemRegistration 之後（那時各系統的靜態狀態都重設好了）。
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterInSettings()
        {
            Homebound.Runtime.Settings.ExperimentalFeatures.Register("lab_reflections", "螢幕空間反射（預覽）",
                () => WantReflections, on => WantReflections = on, () => ReflectionsBlocked.Length > 0 ? ReflectionsBlocked : null);
            Homebound.Runtime.Settings.ExperimentalFeatures.Register("lab_indirect", "光線追蹤的間接光（預覽）",
                () => WantIndirect, on => WantIndirect = on, () => IndirectBlocked.Length > 0 ? IndirectBlocked : null);
            Homebound.Runtime.Settings.ExperimentalFeatures.Register(CharacterGiFeatureId, "角色收間接光（預覽）",
                () => CharacterGiStrength > 0f, SetCharacterGi, () => IndirectBlocked.Length > 0 ? IndirectBlocked : null);
        }

        /// <summary>設定選單裡「角色收間接光（預覽）」的 id（設定檔用它存開關）。</summary>
        public const string CharacterGiFeatureId = "lab_character_gi";

        /// <summary>設定選單的開關：開 ＝ 強度回到上一次不是 0 的值（一開始是預設值），關 ＝ 強度 0。</summary>
        public static void SetCharacterGi(bool on)
        {
            CharacterGiStrength = on ? (s_lastCharacterGiStrength > 0f ? s_lastCharacterGiStrength : DefaultCharacterGiStrength) : 0f;
        }

        /// <summary>Shift+PageDown：強度換到 <see cref="CharacterGiLevels"/> 的下一檔（最後一檔之後回到 0）。回傳新的強度。</summary>
        public static float CycleCharacterGi()
        {
            int next = 0;
            for (int i = 0; i < CharacterGiLevels.Length; i++)
                if (CharacterGiLevels[i] <= CharacterGiStrength + 1e-3f) next = i + 1;
            CharacterGiStrength = next < CharacterGiLevels.Length ? CharacterGiLevels[next] : 0f;
            return CharacterGiStrength;
        }

        static void OnBeforeRender()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.pageUpKey.wasPressedThisFrame) WantReflections = !WantReflections;
                if (kb.pageDownKey.wasPressedThisFrame)
                {
                    if (kb.shiftKey.isPressed) CycleCharacterGi();
                    else WantIndirect = !WantIndirect;
                }
            }
            Apply();
        }

        public static bool IsVrActive => VrActiveOverride != null ? VrActiveOverride() : XRSettings.isDeviceActive;

        /// <summary>照 <see cref="WantReflections"/>、<see cref="WantIndirect"/> 和現在的狀況（VR、畫質、地點）打開或關掉。每幀叫（Application.onBeforeRender）；量測、測試可以直接叫。</summary>
        public static void Apply()
        {
            if (!s_touched && !WantReflections && !WantIndirect) return; // 從來沒有打開過：什麼都不做（和主線一樣）
            s_touched = true;
            bool vr = IsVrActive;
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            bool pc = asset != null && asset.name == UpscalingSettings.PcAssetName;
            ScriptableRendererFeature ssr = FindFeature(asset, ReflectionFeatureType);
            ScriptableRendererFeature gi = FindFeature(asset, IndirectFeatureType);
            ReflectionsBlocked = vr ? "VR 中" : !pc ? "不是桌面的畫質" : ssr == null ? "PC_Renderer 沒有這個 Feature" : "";
            IndirectBlocked = vr ? "VR 中" : !pc ? "不是桌面的畫質" : gi == null ? "PC_Renderer 沒有這個 Feature"
                : !SystemInfo.supportsComputeShaders ? "這台電腦不支援（沒有 compute shader）" : "";
            bool reflections = WantReflections && ReflectionsBlocked.Length == 0;
            bool indirect = WantIndirect && IndirectBlocked.Length == 0;

            // 地點換了：前一個的調整還原
            LocationRoot location = LocationRoot.Current;
            if (location != s_location)
            {
                LabLocationAdjust.Restore();
                s_location = location;
            }
            // 先調整地點（誰參加間接光要在 GI 開始收集之前決定），再開 Feature
            LabLocationAdjust.Apply(location, reflections, indirect);
            EnsureVolume(reflections || indirect);
            if (s_ssr != null) s_ssr.active = reflections;
            if (s_gi != null)
            {
                s_gi.active = indirect;
                if (indirect) s_gi.volumeSize.Override(LabLocationAdjust.IndirectVolumeSize);
            }
            SetFeature(ssr, reflections);
            SetFeature(gi, indirect);
            // 角色收間接光：只有間接光開著時 URP 才開 _SCREEN_SPACE_IRRADIANCE，關著時這兩個參數沒有人讀；關掉時強度設回 0（和沒有設過一樣）
            Shader.SetGlobalFloat(s_characterGiStrengthId, indirect ? CharacterGiStrength : 0f);
            Shader.SetGlobalFloat(s_characterGiFloorId, CharacterGiFloor);
            ReflectionsOn = reflections;
            IndirectOn = indirect;
            if (reflections || indirect) EnsureStatus();
            if (!reflections && !indirect && !WantReflections && !WantIndirect) RestoreAll(); // 都關了：全部還原（物件、Volume 也拿掉）
        }

        /// <summary>全部還原：Feature 回到原本的開關、地點的調整還原、Volume 拿掉。關掉、離開 Play Mode 時叫。</summary>
        public static void RestoreAll()
        {
            foreach ((ScriptableRendererFeature feature, bool wasActive) in s_saved)
                if (feature != null) SetActive(feature, wasActive);
            s_saved.Clear();
            LabLocationAdjust.Restore();
            Shader.SetGlobalFloat(s_characterGiStrengthId, 0f);
            if (s_volume != null) UnityEngine.Object.Destroy(s_volume.gameObject);
            if (s_profile != null) UnityEngine.Object.Destroy(s_profile);
            s_volume = null;
            s_profile = null;
            s_ssr = null;
            s_gi = null;
            ReflectionsOn = IndirectOn = false;
            s_location = null;
            s_touched = false;
        }

        static void SetFeature(ScriptableRendererFeature feature, bool on)
        {
            if (feature == null || feature.isActive == on) return;
            if (!s_saved.Exists(s => s.feature == feature)) s_saved.Add((feature, feature.isActive));
            SetActive(feature, on);
        }

        /// <summary>關掉 GI 時叫 Create()：它會放掉 GI 的資源（加速結構、快取），關著時不會再建（照上一輪 aquart 的做法）。</summary>
        static void SetActive(ScriptableRendererFeature feature, bool active)
        {
            bool was = feature.isActive;
            feature.SetActive(active);
            if (was && !active && feature.GetType().Name == IndirectFeatureType) feature.Create();
        }

        /// <summary>現在的畫質上那個 Feature 開著嗎（測試、量測用；沒有那個 Feature 時是 null）。</summary>
        public static bool? FeatureActive(string typeName)
        {
            ScriptableRendererFeature feature = FindFeature(GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset, typeName);
            return feature != null ? feature.isActive : (bool?)null;
        }

        static ScriptableRendererFeature FindFeature(UniversalRenderPipelineAsset asset, string typeName)
        {
            if (asset == null) return null;
            foreach (ScriptableRendererData data in asset.rendererDataList)
            {
                if (data == null) continue;
                foreach (ScriptableRendererFeature feature in data.rendererFeatures)
                    if (feature != null && feature.GetType().Name == typeName) return feature;
            }
            return null;
        }

        /// <summary>兩個功能的參數：放在自己的全域 Volume（優先度很高，蓋過地點自己的）。打開時才建。</summary>
        static void EnsureVolume(bool needed)
        {
            if (!needed || s_volume != null) return;
            var go = new GameObject("【畫面實驗室】反射、間接光的 Volume");
            go.hideFlags = HideFlags.DontSave;
            UnityEngine.Object.DontDestroyOnLoad(go);
            s_volume = go.AddComponent<Volume>();
            s_volume.isGlobal = true;
            s_volume.priority = 1000f;
            s_profile = ScriptableObject.CreateInstance<VolumeProfile>();
            s_profile.name = "【畫面實驗室】反射、間接光";
            s_profile.hideFlags = HideFlags.DontSave;
            s_ssr = s_profile.Add<ScreenSpaceReflectionVolumeSettings>(true);
            s_ssr.mode.Override(ScreenSpaceReflectionVolumeSettings.ReflectionMode.OpaquesOnly);
            s_ssr.reflectionStrength.Override(1f);
            s_ssr.minimumSmoothness.Override(ReflectionMinSmoothness);
            s_ssr.smoothnessFadeStart.Override(ReflectionFadeStart);
            s_gi = s_profile.Add<SurfaceCacheGIVolumeOverride>(true);
            s_gi.enabled.Override(true);
            s_gi.renderingLayerMask.Override(LabLocationAdjust.IndirectLayerMask);
            s_gi.volumeSize.Override(LabLocationAdjust.IndirectVolumeSize);
            s_volume.sharedProfile = s_profile;
        }

        static void EnsureStatus()
        {
            if (s_holder != null) return;
            s_holder = new GameObject("【畫面實驗室】狀態");
            s_holder.hideFlags = HideFlags.DontSave;
            UnityEngine.Object.DontDestroyOnLoad(s_holder);
            s_holder.AddComponent<RenderLabStatus>();
        }

        /// <summary>狀態那一行的文字（測試也用它）。</summary>
        public static string StatusLine()
        {
            string Part(string what, bool want, bool on, string blocked) =>
                $"{what}：{(on ? "開" : "關")}" + (want && !on && blocked.Length > 0 ? $"（開不了：{blocked}）" : "");
            string character = "角色：" + (CharacterGiStrength > 0f ? $"強度 {CharacterGiStrength:0.0#}" : "強度 0（和原本一樣）")
                + (IndirectOn ? "" : "（間接光開著時才有作用）");
            return "畫面實驗室　" + Part("反射", WantReflections, ReflectionsOn, ReflectionsBlocked) + "　" + Part("間接光", WantIndirect, IndirectOn, IndirectBlocked)
                + "　" + character + "　（PageUp 反射、PageDown 間接光、Shift+PageDown 角色的強度）";
        }

#if UNITY_EDITOR
        /// <summary>Editor：離開 Play Mode 時全部還原（Feature 的 m_Active 不會留在開著）。</summary>
        [UnityEditor.InitializeOnLoadMethod]
        static void HookPlayMode()
        {
            UnityEditor.EditorApplication.playModeStateChanged += state =>
            {
                if (state == UnityEditor.PlayModeStateChange.ExitingPlayMode) RestoreAll();
            };
        }
#endif
    }

    /// <summary>畫面左下角的狀態（IMGUI）：除錯面板（F1）開著時才畫。</summary>
    public sealed class RenderLabStatus : MonoBehaviour
    {
        GUIStyle _style;
        Homebound.Runtime.DebugTools.DebugOverlay _overlay;

        void OnGUI()
        {
            if (_overlay == null) _overlay = FindAnyObjectByType<Homebound.Runtime.DebugTools.DebugOverlay>();
            if (_overlay == null || !_overlay.Visible) return;
            if (_style == null)
                _style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleLeft, fontSize = 14, padding = new RectOffset(8, 8, 4, 4) };
            Vector2 screen = UiScale.Apply();
            string text = RenderLabKeys.StatusLine();
            Vector2 size = _style.CalcSize(new GUIContent(text));
            GUI.Box(new Rect(10f, screen.y - size.y - 10f, size.x, size.y), text, _style);
        }
    }
}
#endif
