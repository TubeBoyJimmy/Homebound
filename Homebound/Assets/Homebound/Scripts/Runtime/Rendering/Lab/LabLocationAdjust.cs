#if URP_SCREEN_SPACE_REFLECTION && SURFACE_CACHE
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Rendering.Lab
{
    /// <summary>
    /// 【畫面實驗室（render-lab 分支專用）】反射、間接光打開時，照現在的地點做的調整（全部可以還原，關掉、換地點時還原）：
    /// <list type="number">
    /// <item><b>誰參加間接光</b>（Surface Cache GI 只認得有 Meta pass 的材質；沒有的會換成灰色的備用材質、在 Console 報錯；透明的會被當成不透明、擋光）：
    /// 場景裡每個 MeshRenderer，所有材質都有 Meta pass、而且都不透明的，Rendering Layer 多加第 <see cref="IndirectLayer"/> 層；GI 的 Volume 只收這一層。
    /// 原本的那一層（第 0 層）不拿掉：這個專案開著 Light Layers（PC_RPAsset 的 m_SupportsLightLayers），燈照不照得到看第 0 層，拿掉的話 URP Lit 的透明物會變得燈照不到。
    /// 後來才出現的 Renderer 在下一次掃描（每 2 秒）才加：加之前不參加（不會報錯）。
    /// 蒙皮網格（SkinnedMeshRenderer：角色、乘客）本來就不在 GI 的光線追蹤世界裡（只收 MeshRenderer、Terrain）。</item>
    /// <item><b>發光的材質算進間接光</b>：URP Lit 開了發光（_EMISSION）的材質，globalIlluminationFlags 改成 RealtimeEmissive（GI 只認這個；專案建材質時是 None）。</item>
    /// <item><b>水族館的水槽</b>（<c>Homebound/Aquarium Underwater</c>）換成實驗版 <c>Homebound/Lab/Aquarium Underwater</c>：多了 DepthNormals（反射的光線才找得到水槽；
    /// SSAO 也會算到水槽）、Meta（水槽當發光體，水的顏色 × <see cref="UnderwaterEmissionScale"/>）。畫法和原本一樣。</item>
    /// </list>
    /// 角色（女主角、乘客）不用調整：專案的角色著色器 <c>Homebound/MToon10 Fade</c> 自己有 <c>_SCREEN_SPACE_IRRADIANCE</c> 的變體，間接光打開時就收得到
    /// （強度見 <see cref="RenderLabKeys.CharacterGiStrength"/>）。第二輪之前的「換成實驗版著色器」的原型已經拿掉。
    /// 反射需要 DepthNormals：專案自己的著色器裡沒有的是 AquariumFish（魚不會出現在反射裡）、AquariumUnderwater（上面換掉）；透明的本來就不參加。
    /// </summary>
    public static class LabLocationAdjust
    {
        /// <summary>參加間接光的 Renderer 加的那一層（第 6 層；專案沒有用到 Rendering Layer）。</summary>
        public const int IndirectLayer = 6;
        public const uint IndirectLayerMask = 1u << IndirectLayer;
        /// <summary>水槽當發光體時的倍數（上一輪 aquart：1 倍看不出來，15 倍以上長椅、測試球太亮，用 8 倍）。</summary>
        public const float UnderwaterEmissionScale = 8f;
        public static readonly Color UnderwaterWaterColor = new Color(0.10f, 0.45f, 0.70f);
        public const string UnderwaterShader = "Homebound/Aquarium Underwater";
        public const string UnderwaterLabShader = "Homebound/Lab/Aquarium Underwater";
        /// <summary>多久重新掃一次場景（秒）。</summary>
        const float RescanSeconds = 2f;

        /// <summary>Surface Cache GI 的範圍（立方體的邊長，公尺；跟著鏡頭走）：這個地點參加間接光的東西的大小，夾在 16–64 公尺。</summary>
        public static float IndirectVolumeSize { get; private set; } = 32f;
        /// <summary>現在有幾個 Renderer 參加間接光、幾個沒有（測試、狀態用）。</summary>
        public static int IncludedCount => s_layers.Count;
        public static int ExcludedCount { get; private set; }

        static readonly Dictionary<Renderer, uint> s_layers = new Dictionary<Renderer, uint>();
        static readonly Dictionary<Material, MaterialGlobalIlluminationFlags> s_giFlags = new Dictionary<Material, MaterialGlobalIlluminationFlags>();
        static readonly Dictionary<Material, (Shader shader, int queue, Color emission)> s_swaps = new Dictionary<Material, (Shader, int, Color)>();
        static readonly List<Material> s_materials = new List<Material>();
        static float s_nextScan;
        static bool s_indirect, s_reflections;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_layers.Clear();
            s_giFlags.Clear();
            s_swaps.Clear();
            s_nextScan = 0f;
            s_indirect = s_reflections = false;
            ExcludedCount = 0;
        }

        public static void Apply(LocationRoot location, bool reflections, bool indirect)
        {
            bool changed = reflections != s_reflections || indirect != s_indirect;
            s_reflections = reflections;
            s_indirect = indirect;
            if (!reflections && !indirect)
            {
                if (changed) Restore();
                return;
            }
            if (!changed && Time.unscaledTime < s_nextScan) return;
            s_nextScan = Time.unscaledTime + RescanSeconds;
            if (!indirect) RestoreIndirect();
            Scan(indirect);
        }

        static void Scan(bool indirect)
        {
            var bounds = new Bounds();
            bool hasBounds = false;
            int excluded = 0;
            foreach (MeshRenderer renderer in Object.FindObjectsByType<MeshRenderer>())
            {
                if (renderer == null) continue;
                renderer.GetSharedMaterials(s_materials);
                bool include = s_materials.Count > 0;
                foreach (Material m in s_materials)
                {
                    if (m == null || m.shader == null) { include = false; continue; }
                    // 水族館的水槽：換成實驗版（有 DepthNormals、Meta）
                    if (m.shader.name == UnderwaterShader) SwapUnderwater(m);
                    if (m.renderQueue > (int)RenderQueue.GeometryLast || m.FindPass("Meta") < 0) include = false;
                    if (indirect && m.IsKeywordEnabled("_EMISSION") && (m.globalIlluminationFlags & MaterialGlobalIlluminationFlags.RealtimeEmissive) == 0)
                    {
                        if (!s_giFlags.ContainsKey(m)) s_giFlags[m] = m.globalIlluminationFlags;
                        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                    }
                }
                s_materials.Clear();
                if (!indirect) continue;
                if (!include)
                {
                    excluded++;
                    continue;
                }
                if (!s_layers.ContainsKey(renderer)) s_layers[renderer] = renderer.renderingLayerMask;
                renderer.renderingLayerMask = s_layers[renderer] | IndirectLayerMask;
                Bounds b = renderer.bounds;
                if (b.size.x > 200f || b.size.z > 200f) continue; // 窗外的街景、遠景這種很大的不算地點的大小
                if (!hasBounds) { bounds = b; hasBounds = true; }
                else bounds.Encapsulate(b);
            }
            ExcludedCount = excluded;
            if (hasBounds) IndirectVolumeSize = Mathf.Clamp(Mathf.Max(bounds.size.x, bounds.size.z) * 1.1f, 16f, 64f);
        }

        static void SwapUnderwater(Material m)
        {
            Shader lab = Shader.Find(UnderwaterLabShader);
            if (lab == null || !lab.isSupported || s_swaps.ContainsKey(m)) return;
            Color emission = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
            s_swaps[m] = (m.shader, m.renderQueue, emission);
            if (!s_giFlags.ContainsKey(m)) s_giFlags[m] = m.globalIlluminationFlags;
            int queue = m.renderQueue;
            m.shader = lab;
            m.renderQueue = queue;
            m.SetColor("_EmissionColor", UnderwaterWaterColor * UnderwaterEmissionScale);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        static void RestoreIndirect()
        {
            foreach (var kv in s_layers)
                if (kv.Key != null) kv.Key.renderingLayerMask = kv.Value;
            s_layers.Clear();
            foreach (var kv in s_giFlags)
                if (kv.Key != null && !s_swaps.ContainsKey(kv.Key)) kv.Key.globalIlluminationFlags = kv.Value;
            var keep = new Dictionary<Material, MaterialGlobalIlluminationFlags>();
            foreach (var kv in s_giFlags)
                if (kv.Key != null && s_swaps.ContainsKey(kv.Key)) keep[kv.Key] = kv.Value;
            s_giFlags.Clear();
            foreach (var kv in keep) s_giFlags[kv.Key] = kv.Value;
            ExcludedCount = 0;
        }

        /// <summary>全部還原：Rendering Layer、發光的旗標、換掉的著色器。</summary>
        public static void Restore()
        {
            RestoreIndirect();
            foreach (var kv in s_swaps)
            {
                Material m = kv.Key;
                if (m == null) continue;
                m.shader = kv.Value.shader;
                m.renderQueue = kv.Value.queue;
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", kv.Value.emission);
            }
            foreach (var kv in s_giFlags)
                if (kv.Key != null) kv.Key.globalIlluminationFlags = kv.Value;
            s_giFlags.Clear();
            s_swaps.Clear();
            s_reflections = s_indirect = false;
            s_nextScan = 0f;
        }
    }
}
#endif
