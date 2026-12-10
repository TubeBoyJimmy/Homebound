using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Homebound.Runtime.Look
{
    /// <summary>
    /// 照材質名稱把模型的材質分成部位（<see cref="LookPart"/>）。
    /// <list type="bullet">
    /// <item>名稱的慣例：VRoid 匯出的英文（<c>…_Hair_…</c>、<c>…_EyeIris_…</c>、<c>…_Face_…</c>、<c>…_Body_…_SKIN</c>、<c>…_Tops_…</c>、<c>…_Bottoms_…</c>、<c>…_Shoes_…</c>、<c>…_Accessory_…</c>）、
    /// VRoid 的日文（髪、ベースヘア、瞳、顔肌、まゆげ、まつげ、アイライン、パンプス）、自己做的中文（外衣、翻領、襯衣、褲料、縫線、滾邊、金屬…）。</item>
    /// <item>先看「一定要分對」的幾類，照順序：髮飾、眼鏡、眉毛、睫毛和眼線、瞳孔、頭髮、皮膚和臉（不能改）、金屬（不換）。
    /// 衣服的幾類（外套、上衣、下身、鞋襪、配件、衣服的一片、細節）看名稱裡<b>最後面</b>的那個字：
    /// 很多模型把模型自己的名字放在每個材質前面（例如 <c>HB_02-Teal-Field-Jacket_shirt</c>），後面的才是這個材質是什麼。</item>
    /// <item>同一件衣服常常好幾個材質（外衣＋翻領、外套的袖子和領子）：袖子、領子、口袋這類「衣服的一片」照模型有沒有外套，歸外套或上衣。</item>
    /// <item>縫線、滾邊、暗部、扣子這類「細節」和名稱看不出來的：看用到它的網格叫什麼（例如「西褲外側窄縫」用到滾邊 → 下身），一半以上的網格是同一件衣服才跟著它換，否則不換。</item>
    /// <item>金屬（扣環、鏡框的金屬部分）不換：金屬換成布的顏色會像塑膠。皮膚、臉、嘴、眼白、眼睛的高光一律不能換（R2）。</item>
    /// <item>分錯的用一份很小的設定覆寫（<see cref="LookPartOverrides"/>：某個模型的某個材質其實是什麼部位）。</item>
    /// </list>
    /// </summary>
    public static class LookClassifier
    {
        /// <summary>只看材質名稱的初步分類。</summary>
        public enum Kind
        {
            Unknown,
            Part,
            /// <summary>衣服的一片（領子、袖子、口袋）：有外套歸外套，沒有歸上衣。</summary>
            Piece,
            /// <summary>細節（縫線、滾邊、暗部、扣子）：看網格的名稱投票。</summary>
            Detail,
            /// <summary>金屬：不換。</summary>
            Metal,
        }

        // 日文字形的兩個字（VRoid 的日文材質名稱就是這樣寫的，要一字不差才比對得到；用字碼組出來）
        static readonly string JpMouth = "口" + (char)0x5185;
        static readonly string JpMetal = "金" + (char)0x5C5E;

        // ---- 一定要分對的幾類（照順序）
        static readonly string[] AsciiHairAccessory = { "hairpin", "hairclip", "hairband", "hairtie", "scrunchie", "headband", "hairornament" };
        static readonly string[] CjkHairAccessory = { "ヘアピン", "ヘアゴム", "ヘアバンド", "カチューシャ", "髮夾", "髮圈", "髮帶", "髮箍", "髮飾", "髪飾", "髪留め", "かんざし" };
        static readonly string[] AsciiGlasses = { "glasses", "eyewear", "spectacles" };
        static readonly string[] CjkGlasses = { "眼鏡", "メガネ", "めがね", "鏡框", "眉框" };
        static readonly string[] AsciiBrow = { "brow", "eyebrow" };
        static readonly string[] CjkBrow = { "まゆ", "眉毛", "眉" };
        static readonly string[] AsciiLash = { "eyelash", "lash", "eyeline", "eyeliner" };
        static readonly string[] CjkLash = { "まつげ", "まつ毛", "睫", "アイライン", "眼線" };
        static readonly string[] AsciiIris = { "iris", "eyeiris", "pupil" };
        static readonly string[] CjkIris = { "瞳", "虹膜" };
        static readonly string[] AsciiHair = { "hair", "hairback", "bang", "bangs", "ponytail", "ahoge", "braid" };
        static readonly string[] CjkHair = { "髪", "髮", "ヘア", "頭髪" };
        static readonly string[] AsciiLocked = { "skin", "mouth", "tooth", "teeth", "tongue", "eyewhite", "eyehighlight", "eyeextra", "sclera", "face", "cheek", "blush", "highlight" };
        static readonly string[] CjkLocked = { "肌", "皮膚", "顔", "顏", "臉", JpMouth, "口內", "口腔", "嘴", "白目", "眼白", "ハイライト", "高光", "歯", "牙齒", "舌", "手部", "頸部", "脖子", "腮紅", "頬" };
        static readonly string[] AsciiMetal = { "metal", "hardware", "gold", "silver", "buckle", "zipper", "zip", "chain" };
        static readonly string[] CjkMetal = { "金屬", JpMetal, "金具", "メタル", "金", "銀", "拉鍊", "皮帶扣", "釦環", "扣環" };

        // ---- 衣服的幾類（名稱裡最後面的那個字算數）
        static readonly string[] AsciiAccessory = { "accessory", "accessories", "acce", "ribbon", "hat", "cap", "beret", "bag", "necklace", "earring", "watch", "scarf", "tie", "necktie", "belt", "glove", "bracelet", "choker", "brooch" };
        static readonly string[] CjkAccessory = { "配件", "アクセ", "飾", "リボン", "緞帶", "蝴蝶結", "帽", "包包", "手提包", "背包", "提包", "バッグ", "項鍊", "ネックレス", "耳環", "イヤリング", "ピアス", "錶", "圍巾", "マフラー", "スカーフ", "絲巾", "領帶", "ネクタイ", "ベルト", "皮帶", "腰帶", "手套", "手環", "頸鍊", "胸針" };
        static readonly string[] AsciiOuter = { "outer", "coat", "jacket", "blazer", "cardigan", "parka", "trench", "lapel", "facing" };
        static readonly string[] CjkOuter = { "外衣", "外套", "大衣", "夾克", "風衣", "西裝", "開襟", "翻領", "ジャケット", "コート", "カーディガン", "アウター", "パーカー", "ブレザー" };
        static readonly string[] AsciiTops = { "tops", "top", "shirt", "blouse", "sweater", "knit", "onepiece", "dress", "tshirt", "camisole", "vest", "turtleneck", "inner" };
        static readonly string[] CjkTops = { "襯衣", "襯衫", "上衣", "毛衣", "針織", "連身", "洋裝", "背心", "內搭", "高領", "トップス", "シャツ", "ブラウス", "セーター", "ニット", "ワンピース", "ドレス", "インナー", "キャミ" };
        static readonly string[] AsciiBottoms = { "bottoms", "bottom", "pants", "trousers", "slacks", "skirt", "shorts", "jeans" };
        static readonly string[] CjkBottoms = { "褲", "裙", "ボトムス", "パンツ", "スラックス", "スカート", "ズボン" };
        static readonly string[] AsciiShoes = { "shoes", "shoe", "boots", "boot", "sneaker", "heels", "pumps", "loafer", "socks", "sock", "tights", "stocking", "legwear", "sandal" };
        static readonly string[] CjkShoes = { "鞋", "靴", "襪", "パンプス", "シューズ", "ブーツ", "ソックス", "タイツ", "ストッキング", "スニーカー", "ローファー", "サンダル" };
        static readonly string[] AsciiPiece = { "collar", "sleeve", "cuff", "pocket", "placket", "yoke", "hem" };
        static readonly string[] CjkPiece = { "領", "袖", "口袋", "門襟", "下擺", "下襬", "襟", "えり", "そで", "ポケット" };
        static readonly string[] AsciiDetail = { "thread", "stitch", "seam", "piping", "trim", "lining", "button", "dark" };
        static readonly string[] CjkDetail = { "縫線", "車線", "明線", "線", "滾邊", "暗部", "裡布", "內裡", "鈕扣", "扣", "ボタン", "ステッチ", "裏地" };

        enum Garment
        {
            None,
            Accessory,
            Outer,
            Tops,
            Bottoms,
            Shoes,
            Piece,
            Detail,
        }

        /// <summary>材質名稱的基本形：拿掉 Unity 加的「 (Instance)」。</summary>
        public static string CleanName(string name)
        {
            if (string.IsNullOrEmpty(name)) return string.Empty;
            const string instance = " (Instance)";
            while (name.EndsWith(instance, StringComparison.Ordinal)) name = name.Substring(0, name.Length - instance.Length);
            return name.Trim();
        }

        /// <summary>名稱拆好的樣子：英文的字（小寫、和它在名稱裡的位置）、去掉符號的小寫整串（和每個字元原本的位置）。</summary>
        sealed class Parsed
        {
            public string Name;
            public readonly List<(string word, int at)> Words = new List<(string, int)>();
            public string Squashed;
            public List<int> SquashedAt;
        }

        static Parsed Parse(string raw)
        {
            var p = new Parsed { Name = CleanName(raw) };
            var all = new StringBuilder();
            var at = new List<int>();
            var cur = new StringBuilder();
            int start = 0;
            char prev = '\0';
            for (int i = 0; i < p.Name.Length; i++)
            {
                char ch = p.Name[i];
                bool ascii = ch < 128 && char.IsLetterOrDigit(ch);
                if (!ascii)
                {
                    Flush(p, cur, start);
                    prev = '\0';
                    continue;
                }
                all.Append(char.ToLowerInvariant(ch));
                at.Add(i);
                // 小寫後面接大寫：新的字（EyeIris）；字母和數字之間也切開（Hair00）
                if (cur.Length > 0 && ((char.IsUpper(ch) && char.IsLower(prev)) || (char.IsDigit(ch) != char.IsDigit(prev)))) Flush(p, cur, start);
                if (cur.Length == 0) start = i;
                cur.Append(char.ToLowerInvariant(ch));
                prev = ch;
            }
            Flush(p, cur, start);
            p.Squashed = all.ToString();
            p.SquashedAt = at;
            return p;
        }

        static void Flush(Parsed p, StringBuilder cur, int start)
        {
            if (cur.Length > 0) p.Words.Add((cur.ToString(), start));
            cur.Clear();
        }

        /// <summary>英文的字（小寫，照大小寫、符號、數字切開；EyeIris → eye、iris）。測試、皮膚的判斷用。</summary>
        public static List<string> Words(string name, out string squashed)
        {
            Parsed p = Parse(name);
            squashed = p.Squashed;
            var list = new List<string>();
            foreach ((string w, int _) in p.Words) list.Add(w);
            return list;
        }

        /// <summary>
        /// 這組鍵在名稱裡最後出現的地方：回傳那個字<b>結尾</b>的位置（沒有是 -1）；len 是那個鍵的長度（結尾一樣時長的優先：「翻領」比裡面的「領」優先）。
        /// </summary>
        static int LastAt(Parsed p, string[] ascii, string[] cjk, out int len)
        {
            int best = -1;
            int bestLen = 0;
            void Take(int end, int keyLength)
            {
                if (end > best || (end == best && keyLength > bestLen))
                {
                    best = end;
                    bestLen = keyLength;
                }
            }
            foreach (string k in ascii)
            {
                foreach ((string w, int at) in p.Words)
                    if (w == k || w == k + "s") Take(at + w.Length, k.Length);
                // 複合字（eyeiris、hairback、eyewhite…）：整串裡有就算（只用在 6 個字以上的鍵，免得短字誤判）
                if (k.Length >= 6)
                {
                    int i = p.Squashed.LastIndexOf(k, StringComparison.Ordinal);
                    if (i >= 0) Take(p.SquashedAt[i + k.Length - 1] + 1, k.Length);
                }
            }
            foreach (string k in cjk)
            {
                int i = p.Name.LastIndexOf(k, StringComparison.Ordinal);
                if (i >= 0) Take(i + k.Length, k.Length);
            }
            len = bestLen;
            return best;
        }

        static bool Has(Parsed p, string[] ascii, string[] cjk) => LastAt(p, ascii, cjk, out _) >= 0;

        /// <summary>衣服的幾類裡，名稱最後面的是哪一類。explicitOnly：只看真的衣服（不看衣服的一片、細節）。</summary>
        static Garment LastGarment(Parsed p, bool explicitOnly)
        {
            Garment best = Garment.None;
            int bestAt = -1, bestLen = 0;
            void Try(Garment g, string[] ascii, string[] cjk)
            {
                int at = LastAt(p, ascii, cjk, out int len);
                if (at < 0) return;
                if (at > bestAt || (at == bestAt && len > bestLen))
                {
                    best = g;
                    bestAt = at;
                    bestLen = len;
                }
            }
            Try(Garment.Accessory, AsciiAccessory, CjkAccessory);
            Try(Garment.Outer, AsciiOuter, CjkOuter);
            Try(Garment.Tops, AsciiTops, CjkTops);
            Try(Garment.Bottoms, AsciiBottoms, CjkBottoms);
            Try(Garment.Shoes, AsciiShoes, CjkShoes);
            if (!explicitOnly)
            {
                Try(Garment.Piece, AsciiPiece, CjkPiece);
                Try(Garment.Detail, AsciiDetail, CjkDetail);
            }
            return best;
        }

        static LookPart PartOf(Garment g)
        {
            switch (g)
            {
                case Garment.Accessory: return LookPart.Accessory;
                case Garment.Outer: return LookPart.Outer;
                case Garment.Tops: return LookPart.Tops;
                case Garment.Bottoms: return LookPart.Bottoms;
                case Garment.Shoes: return LookPart.Shoes;
                default: return LookPart.Other;
            }
        }

        /// <summary>只看材質名稱：是什麼部位（Kind.Part 時看 part）、衣服的一片、細節、金屬，或分不出來。reason 是給人看的理由。</summary>
        public static Kind ByMaterialName(string rawName, out LookPart part, out string reason)
        {
            Parsed p = Parse(rawName);
            part = LookPart.Other;
            if (Has(p, AsciiHairAccessory, CjkHairAccessory)) return Found(LookPart.Accessory, "髮飾", out part, out reason);
            if (Has(p, AsciiGlasses, CjkGlasses)) return Found(LookPart.Accessory, "眼鏡", out part, out reason);
            if (Has(p, AsciiBrow, CjkBrow)) return Found(LookPart.Brows, "眉毛", out part, out reason);
            if (Has(p, AsciiLash, CjkLash)) return Found(LookPart.Lashes, "睫毛、眼線", out part, out reason);
            if (Has(p, AsciiIris, CjkIris)) return Found(LookPart.Eyes, "瞳孔、虹膜", out part, out reason);
            // 頭髮在「金」之前（金髪是頭髮）、在高光之前（頭髮的高光是頭髮）
            if (Has(p, AsciiHair, CjkHair)) return Found(LookPart.Hair, "頭髮", out part, out reason);
            if (Has(p, AsciiLocked, CjkLocked)) return Found(LookPart.Locked, "皮膚、臉、嘴、眼白或眼睛的高光（不能改）", out part, out reason);
            if (Has(p, AsciiMetal, CjkMetal))
            {
                reason = "金屬（不換：換成布的顏色會像塑膠）";
                return Kind.Metal;
            }
            switch (LastGarment(p, false))
            {
                case Garment.Accessory: return Found(LookPart.Accessory, "配件", out part, out reason);
                case Garment.Outer: return Found(LookPart.Outer, "外套", out part, out reason);
                case Garment.Tops: return Found(LookPart.Tops, "上衣", out part, out reason);
                case Garment.Bottoms: return Found(LookPart.Bottoms, "下身", out part, out reason);
                case Garment.Shoes: return Found(LookPart.Shoes, "鞋襪", out part, out reason);
                case Garment.Piece:
                    reason = "衣服的一片（領子、袖子、口袋）";
                    return Kind.Piece;
                case Garment.Detail:
                    reason = "細節（縫線、滾邊、暗部、扣子）";
                    return Kind.Detail;
            }
            reason = "名稱看不出來";
            return Kind.Unknown;
        }

        static Kind Found(LookPart p, string why, out LookPart part, out string reason)
        {
            part = p;
            reason = why;
            return Kind.Part;
        }

        /// <summary>
        /// 網格（Renderer）的名稱屬於哪一件衣服（細節投票用）；看不出來回傳 Other。
        /// 真的衣服的名字（褲、外套、針織、襪…）優先，名稱最後面的那個算；都沒有時才看衣服的一片（領、袖），照 hasOuter 歸外套或上衣。
        /// </summary>
        public static LookPart GarmentOfRenderer(string rendererName, bool hasOuter)
        {
            Parsed p = Parse(rendererName);
            Garment g = LastGarment(p, true);
            if (g != Garment.None) return PartOf(g);
            if (Has(p, AsciiPiece, CjkPiece)) return hasOuter ? LookPart.Outer : LookPart.Tops;
            return LookPart.Other;
        }

        /// <summary>細節的投票：用到它的網格有一半以上是同一件衣服，就跟著那件衣服；否則不換。</summary>
        public static LookPart VoteDetail(IReadOnlyList<string> rendererNames, bool hasOuter, out string reason)
        {
            var votes = new Dictionary<LookPart, int>();
            foreach (string r in rendererNames)
            {
                LookPart g = GarmentOfRenderer(r, hasOuter);
                if (g == LookPart.Other) continue;
                votes.TryGetValue(g, out int n);
                votes[g] = n + 1;
            }
            LookPart best = LookPart.Other;
            int bestVotes = 0;
            foreach (var kv in votes)
                if (kv.Value > bestVotes)
                {
                    best = kv.Key;
                    bestVotes = kv.Value;
                }
            int total = Math.Max(1, rendererNames.Count);
            if (best != LookPart.Other && bestVotes * 2 >= total)
            {
                reason = $"細節：用到它的網格 {bestVotes}/{total} 個是{LookText.PartName(best)}";
                return best;
            }
            reason = bestVotes > 0 ? $"細節：用到它的網格只有 {bestVotes}/{total} 個是同一件衣服，不換" : "細節：網格的名稱看不出是哪一件衣服，不換";
            return LookPart.Other;
        }
    }

    /// <summary>
    /// 分部位的覆寫：某個模型的某個材質其實是什麼部位。檔案在 Resources/HbLook/LookPartOverrides.json（第 1 版）：
    /// <code>
    /// { "format": "homebound-look-parts", "version": 1,
    ///   "rules": [ { "model": "HB_F_03_Sumi.vrm", "material": "襯衣", "part": "Accessory", "note": "其實是胸針" } ] }
    /// </code>
    /// model：模型檔的檔名、SHA-256（小寫十六進位），或 "*"（每個模型）。material：材質名稱（不含「 (Instance)」）。
    /// part：Hair、Eyes、Tops、Bottoms、Outer、Shoes、Accessory、Brows、Lashes、Other（不換）、Locked（不能改）。
    /// 寫錯的規則會被略過，Console 有一則說明。測試可以用 <see cref="Extra"/> 加規則（每次進 Play Mode 清掉）。
    /// </summary>
    public static class LookPartOverrides
    {
        [Serializable]
        public sealed class Rule
        {
            public string model = "*";
            public string material = "";
            public string part = "";
            /// <summary>給人看的說明（程式不讀）。</summary>
            public string note = "";
        }

        [Serializable]
        public sealed class FileData
        {
            public string format = "homebound-look-parts";
            public int version = 1;
            public List<Rule> rules = new List<Rule>();
        }

        static List<Rule> s_loaded;

        /// <summary>測試用：額外的規則（優先於檔案）。</summary>
        public static readonly List<Rule> Extra = new List<Rule>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_loaded = null;
            Extra.Clear();
        }

        /// <summary>檔案裡的規則（第一次用到時讀）。</summary>
        public static IReadOnlyList<Rule> FileRules
        {
            get
            {
                if (s_loaded != null) return s_loaded;
                s_loaded = new List<Rule>();
                TextAsset text = Resources.Load<TextAsset>(LookSpec.PartOverridesResource);
                if (text == null) return s_loaded;
                try
                {
                    FileData data = JsonUtility.FromJson<FileData>(text.text);
                    if (data != null && data.rules != null) s_loaded.AddRange(data.rules);
                }
                catch (ArgumentException e)
                {
                    Debug.LogWarning($"[造型] 分部位的覆寫設定（{LookSpec.PartOverridesResource}.json）讀不懂，先不用：{e.Message}");
                }
                return s_loaded;
            }
        }

        /// <summary>這個模型（檔名、指紋）的這個材質有沒有覆寫；有的話回傳 true。</summary>
        public static bool TryFind(string fileName, string sha256, string materialName, out LookPart part)
        {
            string clean = LookClassifier.CleanName(materialName);
            foreach (IReadOnlyList<Rule> list in new[] { (IReadOnlyList<Rule>)Extra, FileRules })
                foreach (Rule r in list)
                {
                    if (r == null || r.material != clean) continue;
                    bool model = string.IsNullOrEmpty(r.model) || r.model == "*"
                        || (!string.IsNullOrEmpty(fileName) && string.Equals(r.model, fileName, StringComparison.OrdinalIgnoreCase))
                        || (!string.IsNullOrEmpty(sha256) && string.Equals(r.model, sha256, StringComparison.OrdinalIgnoreCase));
                    if (!model) continue;
                    if (Enum.TryParse(r.part, true, out part) && Enum.IsDefined(typeof(LookPart), part)) return true;
                    Debug.LogWarning($"[造型] 分部位的覆寫：「{r.material}」的部位「{r.part}」看不懂，略過");
                }
            part = LookPart.Other;
            return false;
        }
    }
}
