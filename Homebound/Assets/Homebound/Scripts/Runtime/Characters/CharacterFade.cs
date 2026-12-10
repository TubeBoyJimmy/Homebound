using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Characters
{
    /// <summary>
    /// 角色「虛化」（淡出）：0 = 照常，1 = 完全看不到（你 2026-12-06 決定：VR 的三種「整個畫面變黑」改成她虛化，見 VR 的 VrBodyClipGuard）。
    /// <list type="bullet">
    /// <item>做法：模型的 MToon10 材質在載入時就換成「同一份程式加上網點淡出」的版本（<c>Assets/Homebound/Shaders/MToon10Fade</c>，
    /// 從 UniVRM v0.131.4 複製，MIT）。只換 shader，材質本身、關鍵字、繪製順序都不變，UniVRM 的表情綁定照樣指著同一個材質。
    /// 淡出 0 時畫出來和原本一模一樣；淡出 f 時大約 f 的像素不畫。</item>
    /// <item>為什麼是網點、不是半透明：每個像素只有「畫」或「不畫」，門檻只看像素在螢幕上的位置，所以同一個像素上她身上每一層的決定都一樣——
    /// 裙子不畫的像素，裡面那一層也不畫，淡出到一半時也看不進衣服裡面（R16）。半透明會讓裙子本身變成半透明。</item>
    /// <item>她身上不是 MToon 的東西（裙襬封口、坐著時的通勤包和深色布料）：淡出中換成同樣會淡出的材質（每個角色自己一份，
    /// 不改共用的材質），回到 0 時換回原本的。換不了的東西照常畫（比較不透明，不會比較透明）。</item>
    /// <item>淡出 1（完全看不到）：她底下所有的 Renderer 都設 <see cref="Renderer.forceRenderingOff"/>，不靠著色程式（膠囊佔位也一樣）。
    /// 不用 SetActive／enabled：裙襬封口、通勤包每一幀都會自己切換顯示。</item>
    /// <item>模型有任何一個材質換不了（不是 MToon10），或淡出版的 shader 不能用：不做部分淡出，只有 0 和 1
    /// （不能讓外面一層淡出、裡面一層照常畫）。</item>
    /// </list>
    /// 套件升級時：重新複製 MToon10 的 URP 版、照 <c>MToon10Fade/vrmc_materials_mtoon_urp.shader</c> 開頭的說明再改一次。
    /// </summary>
    public sealed class CharacterFade : MonoBehaviour
    {
        public const string FadeShaderName = "Homebound/MToon10 Fade";
        public const string StockShaderName = "VRM10/Universal Render Pipeline/MToon10";
        /// <summary>Resources 裡的範本材質（用淡出版的 shader）。放在 Resources 是為了讓發佈的版本一定帶著這個 shader。</summary>
        public const string TemplateResource = "HB_Mat_CharacterFade";
        public static readonly int FadeId = Shader.PropertyToID("_HbFade");
        /// <summary>淡出版的 shader 多的另一個開關：1 = 這個材質不接別人投過來的影子（見 <see cref="SetShadowless"/>）。</summary>
        public static readonly int ShadowlessId = Shader.PropertyToID("_HbShadowless");
        const string RenderTypeTag = "RenderType";
        /// <summary>淡出版的材質給陰影的顏色：本來的顏色乘上這個數。</summary>
        const float ExtraShadeFactor = 0.7f;

        static Material s_Template;

        readonly HashSet<Renderer> _modelRenderers = new HashSet<Renderer>();
        readonly List<Material> _modelMaterials = new List<Material>();
        readonly Dictionary<Renderer, Extra> _extras = new Dictionary<Renderer, Extra>();
        readonly List<Renderer> _scan = new List<Renderer>();
        readonly List<Material> _current = new List<Material>();
        readonly List<Renderer> _turnedOff = new List<Renderer>();
        bool _supportsPartial;
        float _fade;

        sealed class Extra
        {
            public Material[] Original;
            public Material[] Faded;
            public bool UsingFaded;
        }

        /// <summary>現在的淡出（0–1；不支援部分淡出時只有 0 或 1）。</summary>
        public float Fade => _fade;
        /// <summary>能不能部分淡出（模型現在的材質全部是淡出版；上一次 <see cref="SetFade"/> 時看的）。</summary>
        public bool SupportsPartialFade => _supportsPartial;
        /// <summary>完全看不到（所有 Renderer 都不畫）。</summary>
        public bool IsHidden => _fade >= 1f;
        /// <summary>模型自己的材質（載入時換成淡出版的那些）。</summary>
        public IReadOnlyList<Material> ModelMaterials => _modelMaterials;
        /// <summary>模型以外、掛在她身上的東西（裙襬封口、通勤包、深色布料），淡出過才會記下來。</summary>
        public int ExtraCount => _extras.Count;

        /// <summary>範本材質（找不到時是 null）。</summary>
        public static Material Template
        {
            get
            {
                if (s_Template == null) s_Template = Resources.Load<Material>(TemplateResource);
                return s_Template;
            }
        }

        /// <summary>淡出版的 shader（找不到或這台電腦不能用時是 null）。</summary>
        public static Shader FadeShader
        {
            get
            {
                Material template = Template;
                Shader shader = template != null ? template.shader : null;
                return shader != null && shader.isSupported && shader.name == FadeShaderName ? shader : null;
            }
        }

        /// <summary>
        /// 掛到剛載入好的角色上（要在裙襬封口之類的東西加上去之前）：這時底下的 Renderer 都算模型本身，
        /// MToon10 材質換成淡出版。已經掛過就直接回傳。
        /// </summary>
        public static CharacterFade Attach(GameObject character)
        {
            CharacterFade fade = character.GetComponent<CharacterFade>();
            if (fade != null) return fade;
            fade = character.AddComponent<CharacterFade>();
            fade.ConvertModel();
            return fade;
        }

        void ConvertModel()
        {
            Shader fadeShader = FadeShader;
            bool all = fadeShader != null;
            GetComponentsInChildren(true, _scan);
            foreach (Renderer r in _scan)
            {
                _modelRenderers.Add(r);
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null || _modelMaterials.Contains(m)) continue;
                    _modelMaterials.Add(m);
                    // shader 不能用時一個都不換（換過去會變成洋紅色）
                    if (fadeShader == null || !TryConvert(m, fadeShader)) all = false;
                }
            }
            _scan.Clear();
            _supportsPartial = all && _modelMaterials.Count > 0;
            if (!_supportsPartial && _modelMaterials.Count > 0 && fadeShader != null)
                Debug.Log($"[角色] {name} 有材質不是 MToon10，虛化只會「完全看不到」，不做部分淡出。");
        }

        /// <summary>
        /// 這個網格的材質不接別人投過來的影子（明暗照樣跟著光的方向；只有淡出版的 shader 有這個開關，其他材質不動）。回傳改了幾個材質。
        /// 男主角的臉用：他的頭髮比較蓬，影子落在幾乎和光平行的臉上會變成一條一條的亮帶（2026-12-10 在公園的合照看到）；
        /// 動漫風的臉不接影子是常見的做法。她的臉沒有這個問題，不動。
        /// </summary>
        public static int SetShadowless(Renderer renderer, bool shadowless)
        {
            if (renderer == null) return 0;
            int changed = 0;
            foreach (Material m in renderer.sharedMaterials)
            {
                if (m == null || !m.HasProperty(ShadowlessId)) continue;
                m.SetFloat(ShadowlessId, shadowless ? 1f : 0f);
                changed++;
            }
            return changed;
        }

        /// <summary>
        /// 把一個 MToon10 材質換成淡出版：只換 shader，關鍵字、繪製順序、RenderType 標籤照舊
        /// （換 shader 時 Unity 會清掉材質自己設的標籤、可能重設繪製順序，2026-12-06 測試抓到；這裡存起來再設回去）。
        /// 已經是淡出版的算成功；不是 MToon10 的回傳 false、不動它。
        /// </summary>
        public static bool TryConvert(Material material, Shader fadeShader)
        {
            if (material == null || fadeShader == null) return false;
            if (material.shader == fadeShader) return true;
            if (material.shader == null || material.shader.name != StockShaderName) return false;
            int queue = material.renderQueue;
            string[] keywords = material.shaderKeywords;
            string renderType = material.GetTag(RenderTypeTag, false);
            material.shader = fadeShader;
            material.renderQueue = queue;
            material.shaderKeywords = keywords;
            if (!string.IsNullOrEmpty(renderType)) material.SetOverrideTag(RenderTypeTag, renderType);
            material.SetFloat(FadeId, 0f);
            return true;
        }

        /// <summary>
        /// 設定淡出（0–1，每次呼叫都會照最新的狀態套用）。不支援部分淡出時，小於 1 一律當 0。
        /// 淡出大於 0 時會重新找一次她身上的東西（通勤包、深色布料是第一次坐下才產生的）。
        /// </summary>
        public void SetFade(float value)
        {
            value = Mathf.Clamp01(value);
            if (value <= 0f && _fade <= 0f && _turnedOff.Count == 0) return; // 平常：什麼都不做
            // 看模型「現在」的材質（之後如果有程式換了材質也跟得上）：全部是淡出版才可以部分淡出
            if (value > 0f && value < 1f) _supportsPartial = PrepareModelMaterials();
            if (!_supportsPartial && value < 1f) value = 0f;
            _fade = value;
            bool hide = value >= 1f;
            bool partial = value > 0f && !hide;

            float shaderFade = partial ? value : 0f;
            foreach (Renderer r in _modelRenderers)
            {
                if (r == null) continue;
                r.GetSharedMaterials(_current);
                foreach (Material m in _current)
                    if (m != null && m.HasProperty(FadeId)) m.SetFloat(FadeId, shaderFade);
            }
            _current.Clear();

            if (value > 0f)
            {
                GetComponentsInChildren(true, _scan);
                foreach (Renderer r in _scan)
                    if (r != null && !_modelRenderers.Contains(r) && !_extras.ContainsKey(r)) _extras.Add(r, MakeExtra(r));
            }
            foreach (KeyValuePair<Renderer, Extra> pair in _extras)
            {
                Renderer r = pair.Key;
                Extra e = pair.Value;
                if (r == null) continue;
                bool useFaded = partial && e.Faded != null;
                if (useFaded)
                    foreach (Material m in e.Faded) m.SetFloat(FadeId, value);
                if (useFaded != e.UsingFaded)
                {
                    r.sharedMaterials = useFaded ? e.Faded : e.Original;
                    e.UsingFaded = useFaded;
                }
            }

            if (hide)
            {
                // 每次都重新找：完全看不到的時候才產生的東西（例如這時坐下了）也不能畫
                if (_scan.Count == 0) GetComponentsInChildren(true, _scan);
                foreach (Renderer r in _scan)
                {
                    if (r == null || r.forceRenderingOff) continue;
                    r.forceRenderingOff = true;
                    _turnedOff.Add(r);
                }
            }
            else if (_turnedOff.Count > 0)
            {
                foreach (Renderer r in _turnedOff)
                    if (r != null) r.forceRenderingOff = false;
                _turnedOff.Clear();
            }
            _scan.Clear();
        }

        /// <summary>模型現在的材質：MToon10 的換成淡出版；全部是淡出版回傳 true。</summary>
        bool PrepareModelMaterials()
        {
            Shader fadeShader = FadeShader;
            if (fadeShader == null || _modelRenderers.Count == 0) return false;
            bool all = true;
            foreach (Renderer r in _modelRenderers)
            {
                if (r == null) continue;
                r.GetSharedMaterials(_current);
                foreach (Material m in _current)
                    if (m != null && !TryConvert(m, fadeShader)) all = false;
            }
            _current.Clear();
            return all;
        }

        Extra MakeExtra(Renderer r)
        {
            var extra = new Extra { Original = r.sharedMaterials };
            if (!_supportsPartial) return extra;
            var faded = new Material[extra.Original.Length];
            for (int i = 0; i < faded.Length; i++)
            {
                faded[i] = MakeFadedCopy(extra.Original[i]);
                if (faded[i] == null) return extra; // 有一個做不出來就整個照常畫
            }
            extra.Faded = faded;
            return extra;
        }

        /// <summary>做一份會淡出的材質（不改原本的材質；原本的通常是很多角色共用的）。</summary>
        static Material MakeFadedCopy(Material source)
        {
            Material template = Template;
            Shader fadeShader = FadeShader;
            if (source == null || template == null || fadeShader == null) return null;
            if (source.shader == fadeShader) return new Material(source) { name = source.name + "（虛化）" };
            if (source.shader != null && source.shader.name == StockShaderName)
            {
                var copy = new Material(source) { name = source.name + "（虛化）" };
                return TryConvert(copy, fadeShader) ? copy : null;
            }
            // URP Lit／Unlit 之類：用範本，顏色、貼圖、雙面照原本的
            var m = new Material(template) { name = source.name + "（虛化）" };
            Color color = source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor")
                : source.HasProperty("_Color") ? source.GetColor("_Color") : Color.white;
            color.a = 1f;
            m.SetColor("_Color", color);
            m.SetColor("_ShadeColor", new Color(color.r * ExtraShadeFactor, color.g * ExtraShadeFactor, color.b * ExtraShadeFactor, 1f));
            Texture texture = source.HasProperty("_BaseMap") ? source.GetTexture("_BaseMap") : null;
            if (texture != null) m.SetTexture("_MainTex", texture);
            if (source.HasProperty("_Cull") && Mathf.Approximately(source.GetFloat("_Cull"), 0f))
            {
                m.SetFloat("_M_CullMode", 0f);
                m.SetFloat("_DoubleSided", 1f);
            }
            m.SetFloat(FadeId, 0f);
            return m;
        }

        void OnDestroy()
        {
            foreach (Extra e in _extras.Values)
            {
                if (e.Faded == null) continue;
                foreach (Material m in e.Faded)
                    if (m != null) Destroy(m);
            }
            _extras.Clear();
        }
    }
}
