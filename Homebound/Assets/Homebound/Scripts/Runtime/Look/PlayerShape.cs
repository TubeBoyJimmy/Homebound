using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UniJSON;
using UniVRM10;

namespace Homebound.Runtime.Look
{
    /// <summary>一條滑桿的一邊（形狀鍵的名字、那一端的樣子）。</summary>
    [Serializable]
    public sealed class PlayerShapeSide
    {
        public string name = "";
        public string description = "";
    }

    /// <summary>一條滑桿（清單裡的一筆）：id、中文名、兩端的形狀鍵。</summary>
    [Serializable]
    public sealed class PlayerShapeSlider
    {
        public string id = "";
        public string label = "";
        public List<string> meshes = new List<string>();
        public PlayerShapeSide minus = new PlayerShapeSide();
        public PlayerShapeSide plus = new PlayerShapeSide();
    }

    /// <summary>一個表情修正鍵：滑桿調到某一邊時，某個表情（微笑、眨眼、說話的嘴形）要跟著修正。</summary>
    [Serializable]
    public sealed class PlayerShapeCorrective
    {
        public string name = "";
        public string mesh = "";
        public string slider = "";
        /// <summary>minus 或 plus。</summary>
        public string side = "";
        /// <summary>VRM 0.x 的表情名稱（a、i、u、e、o、blink、blink_l、blink_r、joy、angry、sorrow、fun、surprised）。</summary>
        public string expression = "";

        public bool IsPlus => string.Equals(side, "plus", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 男主角公版模型的滑桿清單（模型旁邊的 <c>*.blendshapes.json</c>，做模型的那一邊交來的；不改它）：22 條滑桿、每條正負兩個形狀鍵、
    /// 表情修正鍵和公式、骨頭位置的位移（<c>jointPivotOffsets</c>：身形烘進網格、骨頭沒有跟著動時，量身材用）。
    /// 讀不懂的欄位（例如每一端的最大位移）不讀。畫面的滑桿照這個清單列：模型多一條，畫面就多一條（不寫死在程式裡）。
    /// </summary>
    public sealed class PlayerShapeManifest
    {
        [Serializable]
        sealed class FileData
        {
            public int formatVersion;
            public string model = "";
            public string unit = "";
            public List<PlayerShapeSlider> sliders = new List<PlayerShapeSlider>();
            public List<PlayerShapeCorrective> correctives = new List<PlayerShapeCorrective>();
            public string correctiveFormula = "";
        }

        public int FormatVersion { get; private set; }
        /// <summary>清單說它是哪個模型檔的（檔名）。</summary>
        public string Model { get; private set; } = "";
        public string CorrectiveFormula { get; private set; } = "";
        public readonly List<PlayerShapeSlider> Sliders = new List<PlayerShapeSlider>();
        public readonly List<PlayerShapeCorrective> Correctives = new List<PlayerShapeCorrective>();
        /// <summary>讀的時候略過的東西（給人看；沒有是空的）。</summary>
        public readonly List<string> Notes = new List<string>();

        /// <summary>滑桿 id → 哪一邊 → 骨頭（VRM 的人形骨頭名稱，例如 leftUpperArm）→ 拉到底時的位移（公尺，已經換成 Unity 的軸）。</summary>
        readonly Dictionary<string, (Dictionary<string, Vector3> minus, Dictionary<string, Vector3> plus)> _pivots =
            new Dictionary<string, (Dictionary<string, Vector3>, Dictionary<string, Vector3>)>(StringComparer.Ordinal);

        public PlayerShapeSlider Find(string id)
        {
            foreach (PlayerShapeSlider s in Sliders)
                if (s.id == id) return s;
            return null;
        }

        /// <summary>這條滑桿拉到這一邊的底時，這根骨頭的位移（Unity 的軸、公尺；沒有寫是 0）。</summary>
        public Vector3 PivotOffset(string sliderId, bool plus, string bone)
        {
            if (!_pivots.TryGetValue(sliderId ?? "", out var sides)) return Vector3.zero;
            Dictionary<string, Vector3> map = plus ? sides.plus : sides.minus;
            return map != null && map.TryGetValue(bone ?? "", out Vector3 v) ? v : Vector3.zero;
        }

        /// <summary>有寫骨頭位移的滑桿 id。</summary>
        public IEnumerable<string> PivotSliders => _pivots.Keys;

        /// <summary>讀清單（讀不懂、缺必要的欄位時丟 ArgumentException）。</summary>
        public static PlayerShapeManifest Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new ArgumentException("清單是空的");
            FileData data;
            try
            {
                data = JsonUtility.FromJson<FileData>(json);
            }
            catch (Exception e)
            {
                throw new ArgumentException("清單讀不懂：" + e.Message);
            }
            if (data == null || data.sliders == null || data.sliders.Count == 0) throw new ArgumentException("清單裡沒有滑桿");
            var m = new PlayerShapeManifest
            {
                FormatVersion = data.formatVersion,
                Model = data.model ?? "",
                CorrectiveFormula = data.correctiveFormula ?? "",
            };
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (PlayerShapeSlider s in data.sliders)
            {
                if (s == null || string.IsNullOrEmpty(s.id) || s.minus == null || s.plus == null || string.IsNullOrEmpty(s.minus.name) || string.IsNullOrEmpty(s.plus.name))
                {
                    m.Notes.Add("略過一條寫不完整的滑桿" + (s != null && !string.IsNullOrEmpty(s.id) ? "（" + s.id + "）" : ""));
                    continue;
                }
                if (!ids.Add(s.id))
                {
                    m.Notes.Add("略過重複的滑桿 " + s.id);
                    continue;
                }
                if (string.IsNullOrEmpty(s.label)) s.label = s.id;
                if (s.meshes == null) s.meshes = new List<string>();
                m.Sliders.Add(s);
            }
            if (m.Sliders.Count == 0) throw new ArgumentException("清單裡沒有能用的滑桿");
            if (data.correctives != null)
                foreach (PlayerShapeCorrective c in data.correctives)
                {
                    if (c == null || string.IsNullOrEmpty(c.name) || string.IsNullOrEmpty(c.slider) || string.IsNullOrEmpty(c.expression)) continue;
                    if (!ids.Contains(c.slider))
                    {
                        m.Notes.Add($"修正鍵 {c.name} 的滑桿 {c.slider} 不在清單裡，略過");
                        continue;
                    }
                    m.Correctives.Add(c);
                }
            m.ReadPivots(json);
            return m;
        }

        /// <summary>
        /// 骨頭位置的位移（<c>jointPivotOffsets</c>：滑桿 → minus／plus → 骨頭 → [x, y, z]，VRM 0.x 檔案的軸：正面是 −Z、上面是 +Y）。
        /// 換成 Unity 的軸：UniVRM 讀進來的模型面向 +Z，所以 z 反過來（x、y 不變）。讀不懂時只記一筆說明，不影響滑桿。
        /// </summary>
        void ReadPivots(string json)
        {
            try
            {
                JsonNode root = JsonParser.Parse(json);
                if (!root.TryGet("jointPivotOffsets", out JsonNode pivots)) return;
                foreach (KeyValuePair<JsonNode, JsonNode> slider in pivots.ObjectItems())
                {
                    string id = slider.Key.GetString();
                    Dictionary<string, Vector3> Side(string name)
                    {
                        var map = new Dictionary<string, Vector3>(StringComparer.Ordinal);
                        if (!slider.Value.TryGet(name, out JsonNode side)) return map;
                        foreach (KeyValuePair<JsonNode, JsonNode> bone in side.ObjectItems())
                        {
                            var v = new List<float>();
                            foreach (JsonNode n in bone.Value.ArrayItems()) v.Add(n.GetSingle());
                            if (v.Count >= 3) map[bone.Key.GetString()] = new Vector3(v[0], v[1], -v[2]);
                        }
                        return map;
                    }
                    _pivots[id] = (Side("minus"), Side("plus"));
                }
            }
            catch (Exception e)
            {
                Notes.Add("骨頭的位移讀不懂（不影響滑桿）：" + e.Message);
                _pivots.Clear();
            }
        }

        /// <summary>讀這個檔；檔案不在、讀不懂時回傳 null（原因在 why），不丟例外。</summary>
        public static PlayerShapeManifest Load(string path, out string why)
        {
            why = null;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                why = "沒有滑桿的清單檔";
                return null;
            }
            try
            {
                return Parse(File.ReadAllText(path, Encoding.UTF8));
            }
            catch (Exception e) when (e is ArgumentException || e is IOException || e is UnauthorizedAccessException)
            {
                why = "滑桿的清單檔讀不懂：" + e.Message;
                return null;
            }
        }
    }

    /// <summary>滑桿和表情修正的算法（純函式，EditMode 測試）。</summary>
    public static class PlayerShapeMath
    {
        /// <summary>滑桿的值（−100…+100）→ 兩個形狀鍵的權重（0–100）：負的用 Minus、正的用 Plus，另一邊是 0。</summary>
        public static (float minus, float plus) SideWeights(int value)
        {
            value = Mathf.Clamp(value, -PlayerLookSpec.MaxShapeValue, PlayerLookSpec.MaxShapeValue);
            return value < 0 ? (-value, 0f) : (0f, value);
        }

        /// <summary>
        /// 修正鍵的百分比＝同方向滑桿的百分比 × 對應表情的百分比 ÷ 100（清單的 correctiveFormula）。
        /// sidePercent：0–100；expressionWeight：VRM 表情系統的權重（0–1，換成百分比再算）。
        /// </summary>
        public static float CorrectiveWeight(float sidePercent, float expressionWeight)
        {
            float expressionPercent = Mathf.Clamp01(expressionWeight) * 100f;
            return Mathf.Clamp(sidePercent, 0f, 100f) * expressionPercent / 100f;
        }

        /// <summary>
        /// 清單的表情名稱（VRM 0.x：a、i、u、e、o、blink、blink_l、blink_r、joy、angry、sorrow、fun、surprised）→ VRM 1.0 的表情（UniVRM 讀 0.x 的檔時照同一張表換）。
        /// 也認得 1.0 的名稱（aa、happy、relaxed…）。認不得的當作自訂的表情（同名）。
        /// </summary>
        public static ExpressionKey KeyOf(string expression)
        {
            switch ((expression ?? "").Trim().ToLowerInvariant())
            {
                case "a": return ExpressionKey.Aa;
                case "i": return ExpressionKey.Ih;
                case "u": return ExpressionKey.Ou;
                case "e": return ExpressionKey.Ee;
                case "o": return ExpressionKey.Oh;
                case "blink": return ExpressionKey.Blink;
                case "blink_l": return ExpressionKey.BlinkLeft;
                case "blink_r": return ExpressionKey.BlinkRight;
                case "joy": return ExpressionKey.Happy;
                case "angry": return ExpressionKey.Angry;
                case "sorrow": return ExpressionKey.Sad;
                case "fun": return ExpressionKey.Relaxed;
                case "surprised": return ExpressionKey.Surprised;
            }
            if (Enum.TryParse(expression, true, out ExpressionPreset preset) && preset != ExpressionPreset.custom) return ExpressionKey.CreateFromPreset(preset);
            return ExpressionKey.CreateCustom(expression ?? "");
        }

        /// <summary>VRM 的人形骨頭名稱（leftUpperArm）→ Unity 的 HumanBodyBones；認不得回傳 false。</summary>
        public static bool TryBone(string vrmBone, out HumanBodyBones bone)
        {
            bone = HumanBodyBones.LastBone;
            if (string.IsNullOrEmpty(vrmBone)) return false;
            return Enum.TryParse(vrmBone, true, out bone) && bone != HumanBodyBones.LastBone;
        }
    }
}
