using System;
using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Look
{
    /// <summary>一個部位選了什麼：顏色的代號（空字串＝原本的顏色）、深淺（-2..+2）、鮮豔（-2..+2）。</summary>
    [Serializable]
    public sealed class LookChoice
    {
        /// <summary>部位的名稱（<see cref="LookPart"/> 的名稱，例如 Hair）。</summary>
        public string part = "";
        /// <summary>顏色的代號（<see cref="LookSpec"/> 的顏色表）；空字串是原本的顏色。</summary>
        public string color = "";
        /// <summary>深一點（負）／淺一點（正），-2..+2。</summary>
        public int tone;
        /// <summary>柔和一點（負）／鮮豔一點（正），-2..+2。</summary>
        public int vivid;

        public LookChoice() { }

        public LookChoice(LookPart p, string colorId = "", int tone = 0, int vivid = 0)
        {
            part = p.ToString();
            color = colorId ?? "";
            this.tone = tone;
            this.vivid = vivid;
        }

        public LookPart Part => Enum.TryParse(part, out LookPart p) ? p : LookPart.Other;

        /// <summary>完全是原本的樣子（沒有選顏色、也沒有微調）。</summary>
        public bool IsOriginal => string.IsNullOrEmpty(color) && tone == 0 && vivid == 0;

        public LookChoice Clone() => new LookChoice { part = part, color = color ?? "", tone = tone, vivid = vivid };

        public bool SameAs(LookChoice other)
        {
            if (other == null) return IsOriginal;
            return (color ?? "") == (other.color ?? "") && tone == other.tone && vivid == other.vivid;
        }

        /// <summary>整理：沒有這個顏色的代號當作原本的顏色；微調限制在 ±<see cref="LookSpec.FineSteps"/>。</summary>
        public void Sanitize()
        {
            LookPart p = Part;
            if (!string.IsNullOrEmpty(color) && LookSpec.FindSwatch(p, color) == null) color = "";
            tone = Mathf.Clamp(tone, -LookSpec.FineSteps, LookSpec.FineSteps);
            vivid = Mathf.Clamp(vivid, -LookSpec.FineSteps, LookSpec.FineSteps);
        }

        public override string ToString()
        {
            LookSwatch s = LookSpec.FindSwatch(Part, color);
            string name = s != null ? s.Name : LookText.Original;
            string fine = LookText.FineText(tone, vivid);
            return fine.Length > 0 ? $"{name}（{fine}）" : name;
        }
    }

    /// <summary>一個模型檔（照檔案的指紋認）的衣服配色。</summary>
    [Serializable]
    public sealed class LookModelEntry
    {
        /// <summary>模型檔的 SHA-256（小寫十六進位）：鍵。</summary>
        public string sha256 = "";
        /// <summary>檔名（只給人看；不記資料夾）。</summary>
        public string fileName = "";
        public List<LookChoice> parts = new List<LookChoice>();

        public LookChoice Get(LookPart part)
        {
            foreach (LookChoice c in parts)
                if (c != null && c.Part == part) return c;
            return null;
        }

        public void Set(LookChoice choice)
        {
            parts.RemoveAll(c => c == null || c.Part == choice.Part);
            if (!choice.IsOriginal) parts.Add(choice.Clone());
            parts.Sort((x, y) => x.Part.CompareTo(y.Part));
        }
    }

    /// <summary>
    /// 她的造型的全部資料（存成存檔旁邊的小檔，見 <see cref="LookStore"/>；之後交辦的人會併進存檔）。第 2 版：
    /// <code>
    /// { "format": "homebound-look", "version": 2,
    ///   "hair": { "part": "Hair", "color": "chestnut", "tone": 0, "vivid": 0 },
    ///   "eyes": { "part": "Eyes", "color": "", "tone": 0, "vivid": 0 },
    ///   "models": [ { "sha256": "…", "fileName": "Heroine.vrm", "parts": [ { "part": "Outer", "color": "camel", … } ] } ],
    ///   "outfitId": "",
    ///   "wardrobe": { "slots": [ { "outfitId": "", "weekday": true, "holiday": false }, { "outfitId": "outfit_002", "weekday": false, "holiday": true } ],
    ///                 "today": { "day": 12, "seed": 20261205, "outfitId": "outfit_002", "chosen": false } } }
    /// </code>
    /// 髮色、瞳色跟著「她」走（換了別套服裝模型也延續）；衣服的配色照模型檔的指紋記（每套服裝自己一份；沒記過就是原本的顏色）。
    /// 第 2 版（第八批 W4-G，衣櫃）多了 <see cref="wardrobe"/>；第 1 版的檔照樣讀（衣櫃用預設：只有原本的套裝，平日、假日都穿）。
    /// 第 3 版（第八批 collect3，你的造型）多了 <see cref="player"/>（男主角的顏色、滑桿、身高，見 <see cref="PlayerLookData"/>）；第 1、2 版的檔照樣讀（沒有就是原本的樣子）。
    /// </summary>
    [Serializable]
    public sealed class LookBook
    {
        public const string FormatName = "homebound-look";
        /// <summary>第 1 版：顏色。第 2 版：加了衣櫃（<see cref="wardrobe"/>）。第 3 版：加了你的造型（<see cref="player"/>）。</summary>
        public const int CurrentVersion = 3;

        public string format = FormatName;
        public int version = CurrentVersion;
        public LookChoice hair = new LookChoice(LookPart.Hair);
        public LookChoice eyes = new LookChoice(LookPart.Eyes);
        public List<LookModelEntry> models = new List<LookModelEntry>();
        /// <summary>
        /// 最後一次在造型畫面按「今天改穿這一套」再「套用」的服裝（approved.json 的 id，例如 outfit_003；空字串＝原本的服裝）。
        /// 只是紀錄：她今天穿哪一套看 <see cref="wardrobe"/> 的 today（第 1 版的時候換場景就會回到原本的服裝，現在由衣櫃記住）。
        /// </summary>
        public string outfitId = "";
        /// <summary>她的衣櫃：每一套服裝平日、假日穿不穿，和今天固定下來的那一套（<see cref="LookWardrobe"/>）。</summary>
        public WardrobeData wardrobe = new WardrobeData();
        /// <summary>你的造型（男主角）：髮色、瞳色、膚色、衣服的配色、滑桿、身高（第 3 版；<see cref="PlayerLookData"/>）。年齡不在這裡，在存檔（它影響台詞）。</summary>
        public PlayerLookData player = new PlayerLookData();

        public LookBook Clone() => FromJson(ToJson());

        public string ToJson() => JsonUtility.ToJson(this, true);

        /// <summary>讀 JSON（壞掉、不是這個格式時丟 ArgumentException）。缺的欄位補預設值、看不懂的顏色當作原本的顏色。</summary>
        public static LookBook FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new ArgumentException("空的");
            LookBook book = JsonUtility.FromJson<LookBook>(json);
            if (book == null) throw new ArgumentException("讀不出內容");
            if (!string.IsNullOrEmpty(book.format) && book.format != FormatName) throw new ArgumentException("不是造型的格式：" + book.format);
            book.format = FormatName;
            if (book.version <= 0) book.version = CurrentVersion;
            if (book.hair == null) book.hair = new LookChoice(LookPart.Hair);
            if (book.eyes == null) book.eyes = new LookChoice(LookPart.Eyes);
            book.hair.part = LookPart.Hair.ToString();
            book.eyes.part = LookPart.Eyes.ToString();
            book.hair.Sanitize();
            book.eyes.Sanitize();
            if (book.models == null) book.models = new List<LookModelEntry>();
            book.models.RemoveAll(m => m == null || string.IsNullOrEmpty(m.sha256));
            foreach (LookModelEntry m in book.models)
            {
                if (m.parts == null) m.parts = new List<LookChoice>();
                m.parts.RemoveAll(c => c == null || !LookParts.IsClothing(c.Part));
                foreach (LookChoice c in m.parts) c.Sanitize();
                m.parts.RemoveAll(c => c.IsOriginal);
            }
            if (book.outfitId == null) book.outfitId = "";
            // 第 1 版的檔沒有衣櫃：用預設（只有原本的套裝，平日、假日都穿）
            if (book.wardrobe == null) book.wardrobe = new WardrobeData();
            book.wardrobe.Sanitize();
            // 第 1、2 版的檔沒有你的造型：原本的樣子
            if (book.player == null) book.player = new PlayerLookData();
            book.player.Sanitize();
            return book;
        }

        public LookModelEntry ModelFor(string sha256, bool create, string fileName = null)
        {
            if (string.IsNullOrEmpty(sha256)) return null;
            foreach (LookModelEntry m in models)
                if (string.Equals(m.sha256, sha256, StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.IsNullOrEmpty(fileName)) m.fileName = fileName;
                    return m;
                }
            if (!create) return null;
            var entry = new LookModelEntry { sha256 = sha256.ToLowerInvariant(), fileName = fileName ?? "" };
            models.Add(entry);
            return entry;
        }

        /// <summary>這個模型檔的完整選擇（髮色、瞳色＋這個模型的衣服）。</summary>
        public LookSelection SelectionFor(string sha256)
        {
            var sel = new LookSelection();
            sel.Set(hair);
            sel.Set(eyes);
            LookModelEntry entry = ModelFor(sha256, false);
            if (entry != null)
                foreach (LookChoice c in entry.parts)
                    sel.Set(c);
            return sel;
        }

        /// <summary>把一組選擇記下來（髮色、瞳色記在她身上；衣服記在這個模型檔底下）。</summary>
        public void Store(string sha256, string fileName, LookSelection selection)
        {
            hair = selection.Get(LookPart.Hair).Clone();
            eyes = selection.Get(LookPart.Eyes).Clone();
            if (string.IsNullOrEmpty(sha256)) return;
            LookModelEntry entry = ModelFor(sha256, true, fileName);
            foreach (LookPart p in LookParts.Clothing) entry.Set(selection.Get(p));
            if (entry.parts.Count == 0) models.Remove(entry);
        }

        /// <summary>顏色什麼都沒選（每個部位都是原本的樣子）。只看顏色：衣櫃的勾選另外看 <see cref="wardrobe"/>。</summary>
        public bool IsEmpty => hair.IsOriginal && eyes.IsOriginal && models.TrueForAll(m => m.parts.Count == 0);
    }

    /// <summary>套用到一個模型上的選擇（每個可以選的部位一個；沒有的部位是原本的樣子）。</summary>
    public sealed class LookSelection
    {
        readonly Dictionary<LookPart, LookChoice> _choices = new Dictionary<LookPart, LookChoice>();

        public LookChoice Get(LookPart part) => _choices.TryGetValue(part, out LookChoice c) ? c : new LookChoice(part);

        public void Set(LookChoice choice)
        {
            if (choice == null) return;
            LookChoice c = choice.Clone();
            c.Sanitize();
            _choices[c.Part] = c;
        }

        public void Set(LookPart part, string colorId, int tone = 0, int vivid = 0) => Set(new LookChoice(part, colorId, tone, vivid));

        public LookSelection Clone()
        {
            var s = new LookSelection();
            foreach (LookChoice c in _choices.Values) s.Set(c);
            return s;
        }

        public bool IsAllOriginal
        {
            get
            {
                foreach (LookChoice c in _choices.Values)
                    if (!c.IsOriginal) return false;
                return true;
            }
        }

        /// <summary>一鍵換一套配色：衣服各件照預設的組合，髮色、瞳色不動。</summary>
        public void ApplyPreset(LookPreset preset)
        {
            foreach (KeyValuePair<LookPart, string> kv in preset.Colors) Set(kv.Key, kv.Value);
        }

        /// <summary>全部還原成原本的顏色。</summary>
        public void ResetAll() => _choices.Clear();

        public override string ToString()
        {
            var parts = new List<string>();
            foreach (LookPart p in LookParts.Choosable)
            {
                LookChoice c = Get(p);
                if (!c.IsOriginal) parts.Add(LookText.PartName(p) + "：" + c);
            }
            return parts.Count == 0 ? "全部是原本的顏色" : string.Join("；", parts);
        }

        /// <summary>
        /// 這個選擇的目標顏色（OKLab）。source：那個部位原本主要的顏色（「原本的顏色＋微調」用它當起點）；skin：模型的膚色（頭髮的對比用）。
        /// twoWay：頭髮和皮膚的對比可以是「頭髮比較亮」（男主角換了深的膚色、選了淺的頭髮時；見 <see cref="KeepAwayFromSkin"/>）。她的造型不傳（照舊只往暗的方向留對比）。
        /// 原本的樣子回傳 null（不換）。
        /// </summary>
        public static Lab? TargetOf(LookChoice choice, Lab source, Lab skin, bool twoWay = false)
        {
            if (choice == null || choice.IsOriginal) return null;
            LookPart part = choice.Part;
            LookSwatch swatch = LookSpec.FindSwatch(part, choice.color);
            Lab t = swatch != null ? swatch.Lab : source;
            t.L += choice.tone * LookSpec.ToneStep;
            float c = t.C * (1f + choice.vivid * LookSpec.VividStep);
            c = Mathf.Min(c, swatch != null ? LookSpec.MaxChromaFor(part) : Mathf.Max(source.C, LookSpec.MaxChromaFor(part)));
            float h = t.H;
            if (t.C > 1e-5f) t = new Lab(t.L, Mathf.Cos(h) * c, Mathf.Sin(h) * c);
            if (part == LookPart.Hair) t = KeepAwayFromSkin(t, skin, twoWay);
            t.L = Mathf.Clamp(t.L, LookSpec.MinLightness, Mathf.Pow(LookSpec.MaxAlbedoLinear, 1f / 3f));
            return LookColor.GamutMap(t, LookSpec.MaxAlbedoLinear);
        }

        /// <summary>
        /// 頭髮至少比皮膚暗 <see cref="LookSpec.HairBelowSkinLightness"/>、而且距離至少 <see cref="LookSpec.HairSkinMinDistance"/>：不夠就把頭髮壓暗。
        /// twoWay（男主角）：選的頭髮本來就比皮膚亮時（深的膚色配淺色的頭髮），改成往亮的方向留同樣的對比，不把淺色的頭髮壓成深灰；
        /// 亮不上去（皮膚已經很淺）時照舊往暗的方向。
        /// </summary>
        public static Lab KeepAwayFromSkin(Lab hair, Lab skin, bool twoWay = false)
        {
            float maxL = Mathf.Pow(LookSpec.MaxAlbedoLinear, 1f / 3f);
            if (twoWay && hair.L > skin.L && skin.L + LookSpec.HairBelowSkinLightness <= maxL)
            {
                hair.L = Mathf.Max(hair.L, skin.L + LookSpec.HairBelowSkinLightness);
                for (int i = 0; i < 40 && LookColor.Distance(hair, skin) < LookSpec.HairSkinMinDistance && hair.L + 0.01f <= maxL; i++) hair.L += 0.01f;
                if (LookColor.Distance(hair, skin) >= LookSpec.HairSkinMinDistance) return hair;
            }
            hair.L = Mathf.Min(hair.L, skin.L - LookSpec.HairBelowSkinLightness);
            for (int i = 0; i < 40 && LookColor.Distance(hair, skin) < LookSpec.HairSkinMinDistance; i++) hair.L -= 0.01f;
            return hair;
        }
    }
}
