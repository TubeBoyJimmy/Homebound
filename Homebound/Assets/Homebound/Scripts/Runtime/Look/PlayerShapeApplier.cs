using System;
using System.Collections.Generic;
using UnityEngine;
using UniVRM10;

namespace Homebound.Runtime.Look
{
    /// <summary>
    /// 掛在男主角的模型上（遊戲裡的他、造型畫面展示台上的他）：照滑桿清單（<see cref="PlayerShapeManifest"/>）把每一條滑桿的值設到形狀鍵上，
    /// 每一幀照表情的力道設表情修正鍵。
    /// <list type="bullet">
    /// <item><b>滑桿</b>：值是 −100…+100（負的用 <c>…_Minus</c>、正的用 <c>…_Plus</c>）。同一個名字可能同時在臉、身體、頭髮三個網格上：<b>每一個有這個名字的網格都設</b>
    /// （不看清單的 meshes 欄位，網格改名也照樣找得到）。改了才設，每一幀不動。</item>
    /// <item><b>表情修正</b>：修正鍵的百分比＝同方向滑桿的百分比 × 對應表情的百分比 ÷ 100（清單的 correctiveFormula）。表情的力道每一幀從 VRM 的表情系統讀
    /// （<see cref="Vrm10RuntimeExpression.ActualWeights"/>：眨眼被微笑壓掉之類的規則套完之後、真的畫上去的那個值）。
    /// 這個元件在 UniVRM（11000）之後跑（<see cref="DefaultExecutionOrder"/> 11100），讀到的是這一幀的表情，同一幀就畫上去。
    /// 只算「那條滑桿不是 0 的那一邊」的修正鍵；滑桿回到 0 時把它的修正鍵設回 0 一次。</item>
    /// <item><b>模型沒有那些形狀鍵</b>（退回乘客母版時）：那幾條 <see cref="Supports"/> 是 false，畫面灰掉；其他的照樣能用。</item>
    /// <item><b>骨頭的位移</b>：身形烘進網格、骨頭沒有跟著動；量身材（合照的站位、鏡頭）時用 <see cref="BoneOffset"/> 補上清單的 jointPivotOffsets。</item>
    /// </list>
    /// </summary>
    [DefaultExecutionOrder(11100)]
    [DisallowMultipleComponent]
    public sealed class PlayerShapeApplier : MonoBehaviour
    {
        sealed class Key
        {
            public SkinnedMeshRenderer Renderer;
            public int Index;
        }

        sealed class SliderBinding
        {
            public PlayerShapeSlider Slider;
            public readonly List<Key> Minus = new List<Key>();
            public readonly List<Key> Plus = new List<Key>();
            public int Value;
            public bool Supported => Minus.Count > 0 && Plus.Count > 0;
        }

        sealed class CorrectiveBinding
        {
            public PlayerShapeCorrective Corrective;
            public readonly List<Key> Keys = new List<Key>();
            public int Slider;
            public bool Plus;
            public int Expression;
            public float Last = -1f;
        }

        public PlayerShapeManifest Manifest { get; private set; }

        readonly List<SliderBinding> _sliders = new List<SliderBinding>();
        readonly Dictionary<string, int> _sliderIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        readonly List<CorrectiveBinding> _correctives = new List<CorrectiveBinding>();
        readonly List<CorrectiveBinding> _active = new List<CorrectiveBinding>();
        readonly List<ExpressionKey> _expressions = new List<ExpressionKey>();
        float[] _expressionWeights = new float[0];
        Vrm10Instance _vrm;
        bool _activeDirty = true;

        /// <summary>清單裡有幾條滑桿、模型上真的找得到兩端形狀鍵的有幾條、表情修正鍵找得到幾個。</summary>
        public int SliderCount => _sliders.Count;
        public int SupportedCount { get; private set; }
        public int CorrectiveCount => _correctives.Count;
        /// <summary>至少有一條滑桿能調。</summary>
        public bool HasAny => SupportedCount > 0;
        /// <summary>改了幾次形狀鍵（測試用：每一幀不動）。</summary>
        public int ShapeWrites { get; private set; }

        /// <summary>
        /// 表情修正鍵要不要算（預設要）。關掉時修正鍵全部設回 0、每一幀不動——只給截圖的對照用（「有修正／沒修正」並排看修正鍵有沒有作用）。
        /// </summary>
        public bool CorrectivesEnabled
        {
            get => _correctivesEnabled;
            set
            {
                if (_correctivesEnabled == value) return;
                _correctivesEnabled = value;
                if (!value)
                    foreach (CorrectiveBinding c in _correctives)
                    {
                        foreach (Key k in c.Keys)
                            if (k.Renderer != null) k.Renderer.SetBlendShapeWeight(k.Index, 0f);
                        c.Last = 0f;
                    }
                _activeDirty = true;
            }
        }

        bool _correctivesEnabled = true;

        /// <summary>掛上（已經有就換成這份清單）。manifest 是 null 時回傳 null（沒有清單：這個模型不能調）。</summary>
        public static PlayerShapeApplier Attach(GameObject model, PlayerShapeManifest manifest)
        {
            if (model == null || manifest == null) return null;
            PlayerShapeApplier applier = model.GetComponent<PlayerShapeApplier>();
            if (applier == null) applier = model.AddComponent<PlayerShapeApplier>();
            if (applier.Manifest != manifest) applier.Bind(manifest);
            return applier;
        }

        void Bind(PlayerShapeManifest manifest)
        {
            Manifest = manifest;
            _sliders.Clear();
            _sliderIndex.Clear();
            _correctives.Clear();
            _active.Clear();
            _expressions.Clear();
            _vrm = GetComponent<Vrm10Instance>();
            SkinnedMeshRenderer[] renderers = GetComponentsInChildren<SkinnedMeshRenderer>(true);

            List<Key> Find(string blendShape)
            {
                var keys = new List<Key>();
                foreach (SkinnedMeshRenderer r in renderers)
                {
                    if (r == null || r.sharedMesh == null) continue;
                    int index = r.sharedMesh.GetBlendShapeIndex(blendShape);
                    if (index >= 0) keys.Add(new Key { Renderer = r, Index = index });
                }
                return keys;
            }

            SupportedCount = 0;
            foreach (PlayerShapeSlider s in manifest.Sliders)
            {
                var b = new SliderBinding { Slider = s };
                b.Minus.AddRange(Find(s.minus.name));
                b.Plus.AddRange(Find(s.plus.name));
                // 新綁的每一條從 0 開始（和 Value 一致；換了清單時舊的值不會留在網格上）
                foreach (Key k in b.Minus) k.Renderer.SetBlendShapeWeight(k.Index, 0f);
                foreach (Key k in b.Plus) k.Renderer.SetBlendShapeWeight(k.Index, 0f);
                _sliderIndex[s.id] = _sliders.Count;
                _sliders.Add(b);
                if (b.Supported) SupportedCount++;
            }
            foreach (PlayerShapeCorrective c in manifest.Correctives)
            {
                if (!_sliderIndex.TryGetValue(c.slider, out int slider)) continue;
                List<Key> keys = Find(c.name);
                if (keys.Count == 0) continue;
                ExpressionKey key = PlayerShapeMath.KeyOf(c.expression);
                int e = _expressions.FindIndex(k => ExpressionKey.Comparer.Equals(k, key));
                if (e < 0)
                {
                    e = _expressions.Count;
                    _expressions.Add(key);
                }
                var cb = new CorrectiveBinding { Corrective = c, Slider = slider, Plus = c.IsPlus, Expression = e };
                cb.Keys.AddRange(keys);
                _correctives.Add(cb);
            }
            _expressionWeights = new float[_expressions.Count];
            _activeDirty = true;
        }

        /// <summary>這條滑桿在這個模型上能不能調（兩端的形狀鍵都找得到）。</summary>
        public bool Supports(string sliderId) => sliderId != null && _sliderIndex.TryGetValue(sliderId, out int i) && _sliders[i].Supported;

        /// <summary>現在的值（−100…+100；清單裡沒有是 0）。</summary>
        public int ValueOf(string sliderId) => sliderId != null && _sliderIndex.TryGetValue(sliderId, out int i) ? _sliders[i].Value : 0;

        /// <summary>全部的值換成這一份（沒寫到的是 0）。只設變了的。</summary>
        public void SetAll(IReadOnlyDictionary<string, int> values)
        {
            for (int i = 0; i < _sliders.Count; i++)
            {
                int v = 0;
                if (values != null && values.TryGetValue(_sliders[i].Slider.id, out int found)) v = found;
                SetIndex(i, v);
            }
        }

        /// <summary>設一條滑桿（−100…+100）。清單裡沒有這條時什麼都不做。</summary>
        public void Set(string sliderId, int value)
        {
            if (sliderId != null && _sliderIndex.TryGetValue(sliderId, out int i)) SetIndex(i, value);
        }

        void SetIndex(int i, int value)
        {
            SliderBinding b = _sliders[i];
            value = Mathf.Clamp(value, -PlayerLookSpec.MaxShapeValue, PlayerLookSpec.MaxShapeValue);
            if (b.Value == value) return; // 剛載入的模型每個形狀鍵都是 0，和 Value 的初始值一樣
            b.Value = value;
            (float minus, float plus) = PlayerShapeMath.SideWeights(value);
            foreach (Key k in b.Minus)
                if (k.Renderer != null) k.Renderer.SetBlendShapeWeight(k.Index, minus);
            foreach (Key k in b.Plus)
                if (k.Renderer != null) k.Renderer.SetBlendShapeWeight(k.Index, plus);
            ShapeWrites++;
            _activeDirty = true;
        }

        /// <summary>這個形狀鍵現在的權重（第一個有這個名字的網格；測試用）。找不到是 −1。</summary>
        public float WeightOf(string blendShape)
        {
            foreach (SkinnedMeshRenderer r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r == null || r.sharedMesh == null) continue;
                int index = r.sharedMesh.GetBlendShapeIndex(blendShape);
                if (index >= 0) return r.GetBlendShapeWeight(index);
            }
            return -1f;
        }

        /// <summary>每一個有這個形狀鍵的網格上的權重（測試用：三個網格都設了）。</summary>
        public List<(string renderer, float weight)> WeightsOf(string blendShape)
        {
            var list = new List<(string, float)>();
            foreach (SkinnedMeshRenderer r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r == null || r.sharedMesh == null) continue;
                int index = r.sharedMesh.GetBlendShapeIndex(blendShape);
                if (index >= 0) list.Add((r.name, r.GetBlendShapeWeight(index)));
            }
            return list;
        }

        // ================================================================ 表情修正（每一幀）

        void LateUpdate()
        {
            UpdateCorrectives();
        }

        /// <summary>照這一幀的表情設修正鍵（LateUpdate 自己會叫；測試可以直接叫）。</summary>
        public void UpdateCorrectives()
        {
            if (!_correctivesEnabled) return;
            if (_activeDirty) RebuildActive();
            if (_active.Count == 0) return;
            if (_vrm == null) _vrm = GetComponent<Vrm10Instance>();
            IReadOnlyDictionary<ExpressionKey, float> actual = null;
            try
            {
                actual = _vrm != null ? _vrm.Runtime.Expression.ActualWeights : null;
            }
            catch (Exception)
            {
                actual = null; // 模型正在被刪掉
            }
            for (int e = 0; e < _expressions.Count; e++)
                _expressionWeights[e] = actual != null && actual.TryGetValue(_expressions[e], out float w) ? w : 0f;
            foreach (CorrectiveBinding c in _active)
            {
                SliderBinding s = _sliders[c.Slider];
                (float minus, float plus) = PlayerShapeMath.SideWeights(s.Value);
                float weight = PlayerShapeMath.CorrectiveWeight(c.Plus ? plus : minus, _expressionWeights[c.Expression]);
                if (Mathf.Abs(weight - c.Last) < 0.01f) continue;
                c.Last = weight;
                foreach (Key k in c.Keys)
                    if (k.Renderer != null) k.Renderer.SetBlendShapeWeight(k.Index, weight);
            }
        }

        /// <summary>只留「滑桿在那一邊」的修正鍵；不在那一邊的（滑桿回到 0、換到另一邊）設回 0 一次。</summary>
        void RebuildActive()
        {
            _activeDirty = false;
            _active.Clear();
            foreach (CorrectiveBinding c in _correctives)
            {
                int v = _sliders[c.Slider].Value;
                bool on = c.Plus ? v > 0 : v < 0;
                if (on)
                {
                    _active.Add(c);
                    continue;
                }
                if (c.Last != 0f)
                {
                    foreach (Key k in c.Keys)
                        if (k.Renderer != null) k.Renderer.SetBlendShapeWeight(k.Index, 0f);
                    c.Last = 0f;
                }
            }
        }

        /// <summary>修正鍵現在的權重（測試用；這個模型沒有時是 −1）。</summary>
        public float CorrectiveWeightOf(string name)
        {
            foreach (CorrectiveBinding c in _correctives)
                if (c.Corrective.name == name)
                    foreach (Key k in c.Keys)
                        if (k.Renderer != null) return k.Renderer.GetBlendShapeWeight(k.Index);
            return -1f;
        }

        /// <summary>全部的修正鍵和它們現在的權重（測試、截圖的筆記用）。</summary>
        public List<(PlayerShapeCorrective corrective, float weight)> CorrectiveWeights()
        {
            var list = new List<(PlayerShapeCorrective, float)>();
            foreach (CorrectiveBinding c in _correctives)
            {
                float w = 0f;
                foreach (Key k in c.Keys)
                    if (k.Renderer != null)
                    {
                        w = k.Renderer.GetBlendShapeWeight(k.Index);
                        break;
                    }
                list.Add((c.Corrective, w));
            }
            return list;
        }

        // ================================================================ 骨頭的位移（量身材用）

        /// <summary>
        /// 這根骨頭因為滑桿「應該」移動多少（模型自己的座標、還沒乘上整體縮放；公尺）：每一條有寫骨頭位移的滑桿，照拉到那一邊的比例加起來。
        /// 骨頭本身沒有動（身形烘進網格）：合照量眼睛的高度、肩寬時加上這個（<see cref="Photo.DuoBodies.Measure"/>）。
        /// </summary>
        public Vector3 BoneOffset(HumanBodyBones bone)
        {
            if (Manifest == null) return Vector3.zero;
            string name = VrmBoneName(bone);
            Vector3 sum = Vector3.zero;
            foreach (string id in Manifest.PivotSliders)
            {
                if (!Supports(id)) continue;
                int v = ValueOf(id);
                if (v == 0) continue;
                sum += Manifest.PivotOffset(id, v > 0, name) * (Mathf.Abs(v) / (float)PlayerLookSpec.MaxShapeValue);
            }
            return sum;
        }

        /// <summary>這根骨頭在世界座標裡應該移動多少（含模型的旋轉和縮放）。</summary>
        public Vector3 WorldBoneOffset(HumanBodyBones bone) => transform.TransformVector(BoneOffset(bone));

        /// <summary>Unity 的骨頭名稱換成 VRM 的寫法（LeftUpperArm → leftUpperArm）。</summary>
        public static string VrmBoneName(HumanBodyBones bone)
        {
            string s = bone.ToString();
            return s.Length == 0 ? s : char.ToLowerInvariant(s[0]) + s.Substring(1);
        }
    }
}
