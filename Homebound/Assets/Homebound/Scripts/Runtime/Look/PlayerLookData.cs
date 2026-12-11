using System;
using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Look
{
    /// <summary>一條滑桿的值：id（清單的 id）、百分比（−100…+100；負的是 Minus 那一端）。</summary>
    [Serializable]
    public sealed class PlayerShapeValue
    {
        public string id = "";
        public int value;
    }

    /// <summary>一個模型檔的滑桿（照模型檔各存一份：同一個 id 在別的模型上效果不一定一樣）。</summary>
    [Serializable]
    public sealed class PlayerShapeEntry
    {
        /// <summary>模型檔的 SHA-256（小寫十六進位）。</summary>
        public string sha256 = "";
        /// <summary>檔名：同一個檔名的新版本（做模型的那一邊再交一次）沒有自己的紀錄時，沿用這一份（只套新清單裡還有的 id）。</summary>
        public string fileName = "";
        public List<PlayerShapeValue> keys = new List<PlayerShapeValue>();
    }

    /// <summary>
    /// 你的造型（男主角）存在造型小檔（<see cref="LookBook.player"/>，第 3 版）的部分：
    /// <code>
    /// "player": { "hair": {…}, "eyes": {…}, "skin": { "part": "Skin", "color": "mst05", "tone": 0, "vivid": 0 },
    ///             "models": [ { "sha256": "…", "fileName": "HB_M_Protagonist_Base.vrm", "parts": [ { "part": "Outer", "color": "charcoal", … } ] } ],
    ///             "heightCm": 180,
    ///             "shapes": [ { "sha256": "…", "fileName": "HB_M_Protagonist_Base.vrm", "keys": [ { "id": "HB_Face_EyeSize", "value": 50 } ] } ] }
    /// </code>
    /// 髮色、瞳色、膚色、身高跟著「你」走（換了模型也延續）；衣服的配色照模型檔記（和她一樣）；滑桿照模型檔各存一份。
    /// 年齡不在這裡：在存檔（<c>SaveData.protagonist.age</c>；它影響台詞）。
    /// </summary>
    [Serializable]
    public sealed class PlayerLookData
    {
        public LookChoice hair = new LookChoice(LookPart.Hair);
        public LookChoice eyes = new LookChoice(LookPart.Eyes);
        public LookChoice skin = new LookChoice(LookPart.Skin);
        public List<LookModelEntry> models = new List<LookModelEntry>();
        /// <summary>站著的身高（公分，含鞋子和頭髮）；0＝模型原本的身高（不縮放）。</summary>
        public int heightCm;
        public List<PlayerShapeEntry> shapes = new List<PlayerShapeEntry>();

        /// <summary>什麼都沒改（顏色、身高、滑桿都是原本的）：遊戲裡的他完全不動（連元件都不加）。</summary>
        public bool IsEmpty =>
            hair.IsOriginal && eyes.IsOriginal && skin.IsOriginal && heightCm == 0
            && models.TrueForAll(m => m.parts.Count == 0)
            && shapes.TrueForAll(s => s.keys.TrueForAll(k => k.value == 0));

        /// <summary>整理讀進來的資料：缺的補上、看不懂的顏色當作原本的、滑桿收進 −100…+100、身高不合理（壞掉的檔）當作原本的。</summary>
        public void Sanitize()
        {
            if (hair == null) hair = new LookChoice(LookPart.Hair);
            if (eyes == null) eyes = new LookChoice(LookPart.Eyes);
            if (skin == null) skin = new LookChoice(LookPart.Skin);
            hair.part = LookPart.Hair.ToString();
            eyes.part = LookPart.Eyes.ToString();
            skin.part = LookPart.Skin.ToString();
            hair.Sanitize();
            eyes.Sanitize();
            skin.Sanitize();
            if (models == null) models = new List<LookModelEntry>();
            models.RemoveAll(m => m == null || string.IsNullOrEmpty(m.sha256));
            foreach (LookModelEntry m in models)
            {
                if (m.parts == null) m.parts = new List<LookChoice>();
                m.parts.RemoveAll(c => c == null || !LookParts.IsClothing(c.Part));
                foreach (LookChoice c in m.parts) c.Sanitize();
                m.parts.RemoveAll(c => c.IsOriginal);
            }
            if (heightCm != 0 && (heightCm < PlayerLookSpec.SaneMinHeightCm || heightCm > PlayerLookSpec.SaneMaxHeightCm)) heightCm = 0;
            if (shapes == null) shapes = new List<PlayerShapeEntry>();
            shapes.RemoveAll(s => s == null || (string.IsNullOrEmpty(s.sha256) && string.IsNullOrEmpty(s.fileName)));
            foreach (PlayerShapeEntry s in shapes)
            {
                if (s.keys == null) s.keys = new List<PlayerShapeValue>();
                s.keys.RemoveAll(k => k == null || string.IsNullOrEmpty(k.id));
                foreach (PlayerShapeValue k in s.keys) k.value = Mathf.Clamp(k.value, -PlayerLookSpec.MaxShapeValue, PlayerLookSpec.MaxShapeValue);
            }
        }

        public PlayerLookData Clone() => JsonUtility.FromJson<PlayerLookData>(JsonUtility.ToJson(this));

        // ---------------------------------------------------------------- 顏色

        LookModelEntry ModelEntry(string sha256, string fileName, bool create)
        {
            if (!string.IsNullOrEmpty(sha256))
                foreach (LookModelEntry m in models)
                    if (string.Equals(m.sha256, sha256, StringComparison.OrdinalIgnoreCase))
                    {
                        if (!string.IsNullOrEmpty(fileName)) m.fileName = fileName;
                        return m;
                    }
            if (!create || string.IsNullOrEmpty(sha256)) return null;
            var entry = new LookModelEntry { sha256 = sha256.ToLowerInvariant(), fileName = fileName ?? "" };
            models.Add(entry);
            return entry;
        }

        /// <summary>這個模型檔的完整顏色（髮色、瞳色、膚色＋這個模型的衣服；沒記過的衣服是原本的顏色）。</summary>
        public LookSelection SelectionFor(string sha256)
        {
            var sel = new LookSelection();
            sel.Set(hair);
            sel.Set(eyes);
            sel.Set(skin);
            LookModelEntry entry = ModelEntry(sha256, null, false);
            if (entry != null)
                foreach (LookChoice c in entry.parts)
                    sel.Set(c);
            return sel;
        }

        /// <summary>記下一組顏色（髮色、瞳色、膚色記在你身上；衣服記在這個模型檔底下）。</summary>
        public void StoreColors(string sha256, string fileName, LookSelection selection)
        {
            hair = selection.Get(LookPart.Hair).Clone();
            eyes = selection.Get(LookPart.Eyes).Clone();
            skin = selection.Get(LookPart.Skin).Clone();
            if (string.IsNullOrEmpty(sha256)) return;
            LookModelEntry entry = ModelEntry(sha256, fileName, true);
            foreach (LookPart p in LookParts.Clothing) entry.Set(selection.Get(p));
            if (entry.parts.Count == 0) models.Remove(entry);
        }

        // ---------------------------------------------------------------- 滑桿

        PlayerShapeEntry ShapeEntry(string sha256, string fileName, bool create)
        {
            if (!string.IsNullOrEmpty(sha256))
                foreach (PlayerShapeEntry s in shapes)
                    if (string.Equals(s.sha256, sha256, StringComparison.OrdinalIgnoreCase)) return s;
            if (!create)
            {
                // 同一個檔名的新版本：沿用（新清單裡沒有的 id，套用時自己會略過）
                if (!string.IsNullOrEmpty(fileName))
                    for (int i = shapes.Count - 1; i >= 0; i--)
                        if (string.Equals(shapes[i].fileName, fileName, StringComparison.OrdinalIgnoreCase)) return shapes[i];
                return null;
            }
            var entry = new PlayerShapeEntry { sha256 = (sha256 ?? "").ToLowerInvariant(), fileName = fileName ?? "" };
            shapes.Add(entry);
            return entry;
        }

        /// <summary>這個模型檔的滑桿（id → −100…+100；沒有記過的是空的＝全部 0）。</summary>
        public Dictionary<string, int> ShapesFor(string sha256, string fileName)
        {
            var values = new Dictionary<string, int>(StringComparer.Ordinal);
            PlayerShapeEntry entry = ShapeEntry(sha256, fileName, false);
            if (entry != null)
                foreach (PlayerShapeValue k in entry.keys)
                    if (k.value != 0) values[k.id] = Mathf.Clamp(k.value, -PlayerLookSpec.MaxShapeValue, PlayerLookSpec.MaxShapeValue);
            return values;
        }

        /// <summary>記下這個模型檔的滑桿（0 的不記；全部 0 時拿掉那一筆）。sha256 是空的（算不出指紋）時照檔名記。同一個檔名的舊版本那一筆留著不動。</summary>
        public void StoreShapes(string sha256, string fileName, IReadOnlyDictionary<string, int> values)
        {
            PlayerShapeEntry entry = null;
            foreach (PlayerShapeEntry s in shapes)
            {
                bool same = !string.IsNullOrEmpty(sha256)
                    ? string.Equals(s.sha256, sha256, StringComparison.OrdinalIgnoreCase)
                    : string.IsNullOrEmpty(s.sha256) && string.Equals(s.fileName, fileName, StringComparison.OrdinalIgnoreCase);
                if (same)
                {
                    entry = s;
                    break;
                }
            }
            if (entry == null) entry = ShapeEntry(sha256, fileName, true);
            if (!string.IsNullOrEmpty(fileName)) entry.fileName = fileName;
            entry.keys.Clear();
            if (values != null)
                foreach (KeyValuePair<string, int> kv in values)
                    if (kv.Value != 0) entry.keys.Add(new PlayerShapeValue { id = kv.Key, value = Mathf.Clamp(kv.Value, -PlayerLookSpec.MaxShapeValue, PlayerLookSpec.MaxShapeValue) });
            entry.keys.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
            if (entry.keys.Count == 0) shapes.Remove(entry);
        }
    }

    /// <summary>你的造型畫面上正在改的樣子（還沒套用）：顏色、滑桿、身高、年齡。</summary>
    public sealed class PlayerLookDraft
    {
        public LookSelection Colors = new LookSelection();
        public Dictionary<string, int> Shapes = new Dictionary<string, int>(StringComparer.Ordinal);
        /// <summary>站著的身高（公分）；0＝模型原本的身高。</summary>
        public int HeightCm;
        public int Age;

        public int ShapeValue(string id) => id != null && Shapes.TryGetValue(id, out int v) ? v : 0;

        public void SetShape(string id, int value)
        {
            if (string.IsNullOrEmpty(id)) return;
            value = Mathf.Clamp(value, -PlayerLookSpec.MaxShapeValue, PlayerLookSpec.MaxShapeValue);
            if (value == 0) Shapes.Remove(id);
            else Shapes[id] = value;
        }

        public PlayerLookDraft Clone() => new PlayerLookDraft
        {
            Colors = Colors.Clone(),
            Shapes = new Dictionary<string, int>(Shapes, StringComparer.Ordinal),
            HeightCm = HeightCm,
            Age = Age,
        };

        /// <summary>外觀和另一份一樣（顏色、滑桿、身高；年齡另外比）。</summary>
        public bool SameLookAs(PlayerLookDraft other)
        {
            if (other == null || HeightCm != other.HeightCm || Shapes.Count != other.Shapes.Count) return false;
            foreach (KeyValuePair<string, int> kv in Shapes)
                if (other.ShapeValue(kv.Key) != kv.Value) return false;
            foreach (LookPart p in LookParts.PlayerChoosable)
                if (!Colors.Get(p).SameAs(other.Colors.Get(p))) return false;
            return true;
        }
    }
}
