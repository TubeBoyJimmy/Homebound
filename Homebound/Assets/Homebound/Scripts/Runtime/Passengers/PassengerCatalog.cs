using System;
using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Passengers
{
    public enum PassengerSex
    {
        Female = 0,
        Male = 1,
    }

    /// <summary>一組一起換色的材質（例如「外套」＝外衣、袖子、貼邊）。材質名稱以 <see cref="materialSuffixes"/> 其中一個結尾就算這一組。</summary>
    [Serializable]
    public sealed class PassengerMaterialGroup
    {
        public string id;
        public string[] materialSuffixes = Array.Empty<string>();

        public bool Matches(string materialName)
        {
            if (string.IsNullOrEmpty(materialName) || materialSuffixes == null) return false;
            foreach (string suffix in materialSuffixes)
                if (!string.IsNullOrEmpty(suffix) && materialName.EndsWith(suffix, StringComparison.Ordinal)) return true;
            return false;
        }
    }

    /// <summary>配色裡的一筆：哪一組材質換成什麼顏色。</summary>
    [Serializable]
    public sealed class PassengerGroupColor
    {
        public string group;
        public Color color = Color.gray;
    }

    /// <summary>一套衣服的一種配色。沒有列到的材質組保持原樣；整個清單是空的就是原本的顏色。</summary>
    [Serializable]
    public sealed class PassengerOutfitPalette
    {
        public string id;
        public string displayName;
        public List<PassengerGroupColor> colors = new List<PassengerGroupColor>();

        public bool TryGetColor(string group, out Color color)
        {
            foreach (PassengerGroupColor c in colors)
                if (c.group == group)
                {
                    color = c.color;
                    return true;
                }
            color = default;
            return false;
        }
    }

    /// <summary>一種髮色。髮型原本就是這個顏色時不換色（見 <see cref="PassengerMasterEntry.naturalHairColor"/>）。</summary>
    [Serializable]
    public sealed class PassengerHairColor
    {
        public string id;
        public string displayName;
        public Color color = Color.black;
        [Tooltip("臉的年齡段上限要到這個歲數才會用（灰髮、銀髮給年長的臉）")]
        public int minAge;
    }

    /// <summary>
    /// 一個乘客母版（一套固定造型的 VRM，Codex 產生；見 docs/passenger-integration-plan.md）。
    /// 模型檔放在 StreamingAssets/Characters/Passengers/，和女主角一樣不進版本控制；這份目錄進版本控制。
    /// </summary>
    [Serializable]
    public sealed class PassengerMasterEntry
    {
        [Tooltip("程式用的代號，不能重複")]
        public string id;
        [Tooltip("給人看的名稱")]
        public string displayName;
        [Tooltip("檔名（在 StreamingAssets/Characters/Passengers/ 底下）")]
        public string vrmFile;
        public PassengerSex sex;
        [Tooltip("外觀的年齡段（R1–R3）：下限不能低於 " + nameof(PassengerCatalog.MinimumAge))]
        public int minAge;
        public int maxAge;
        [Tooltip("裙裝（R16）：要通過低角度檢查（含 VR 蹲低），r16Verified 打勾之後才會上場")]
        public bool skirt;
        [Tooltip("裙裝已經通過 R16 的檢查（檢查方法和結果寫在 STATUS.md）")]
        public bool r16Verified;
        [Tooltip("通過 R16 檢查的是哪一個檔：它的 SHA-256（64 個十六進位字）。磁碟上的檔和這個不一樣時，這套裙裝不上場（臉和頭髮照樣用），要重跑檢查再更新")]
        public string r16VerifiedSha256;
        [Tooltip("關掉就不會上場（例如內容規則的簽核還沒過）")]
        public bool enabled = true;
        [Tooltip("服裝、髮型的標籤，用來對照 R2 的排除清單")]
        public string[] tags = Array.Empty<string>();
        [Tooltip("基底模型和授權（給人看；真正的授權以模型檔裡的資料和 Codex 的來源紀錄為準）")]
        public string source;
        [Tooltip("這個髮型原本的髮色（PassengerCatalog.hairColors 的代號）：抽到這個顏色時不用換色")]
        public string naturalHairColor;
        [Tooltip("衣服上可以換色的材質組")]
        public List<PassengerMaterialGroup> groups = new List<PassengerMaterialGroup>();
        [Tooltip("這套衣服的配色。第一個通常是原本的顏色（清單是空的）")]
        public List<PassengerOutfitPalette> palettes = new List<PassengerOutfitPalette>();

        /// <summary>
        /// 這套「衣服」會不會上場：有打開，而且裙裝已經通過 R16 的檢查。
        /// 裙裝還沒過檢查時，臉和頭髮仍然可以借給別的母版用（<see cref="PartsUsable"/>）：R16 管的是裙子。
        /// 這是目錄上的設定；實際上場還要磁碟上的檔就是通過檢查的那一個（<see cref="r16VerifiedSha256"/>，
        /// 載入時由 <see cref="PassengerModelBank"/> 比對，見 <see cref="PassengerTemplate.OutfitUsable"/>）。
        /// </summary>
        public bool Usable => enabled && (!skirt || r16Verified);

        /// <summary>臉和頭髮可不可以用：有打開就可以。</summary>
        public bool PartsUsable => enabled;

        /// <summary>這個材質屬於哪一組（沒有就回傳 null）。</summary>
        public string GroupOf(string materialName)
        {
            foreach (PassengerMaterialGroup g in groups)
                if (g != null && g.Matches(materialName)) return g.id;
            return null;
        }
    }

    /// <summary>
    /// 乘客母版的目錄（DESIGN.md §4.5 的內容資料）。內容清單 <see cref="Content.ContentLibrary.passengerCatalog"/> 引用它。
    /// <list type="bullet">
    /// <item>全員成年（R1–R3）：每個母版帶年齡段，下限不低於 <see cref="MinimumAge"/>。</item>
    /// <item>沒有學生制服（R2）：標籤不能出現在 <see cref="ExcludedTags"/>（調查報告 §3.11 的排除清單）。這只是防呆，成人外觀仍然要人看過。</item>
    /// <item>裙裝（R16）：通過低角度檢查之前不會上場。通過的是某一個檔（記它的 SHA-256）：模型檔不進版本控制、之後可能被新版蓋掉，
    /// 檔一換就自動不上場，直到重跑檢查。</item>
    /// </list>
    /// </summary>
    [CreateAssetMenu(menuName = "Homebound/乘客目錄", fileName = "PassengerCatalog")]
    public sealed class PassengerCatalog : ScriptableObject
    {
        /// <summary>模型檔在 StreamingAssets 底下的資料夾。</summary>
        public const string Folder = "Characters/Passengers";

        /// <summary>乘客外觀年齡的下限（調查報告 §3.11：全部 ≥ 25）。</summary>
        public const int MinimumAge = 25;

        /// <summary>R2 的排除清單（調查報告 §3.11）：有這些標籤的服裝、髮型、配件不能當乘客。</summary>
        public static readonly string[] ExcludedTags =
        {
            "sailor_collar",          // 水手領
            "gakuran",                // 立領黑色學生服（詰襟）
            "school_emblem_blazer",   // 胸口有校徽的西裝外套
            "plaid_pleated_skirt",    // 格子百褶裙
            "plaid_trousers",         // 格子褲
            "neck_ribbon",            // 領口的緞帶或蝴蝶結
            "knee_socks_loafers",     // 及膝襪配樂福鞋的裙裝
            "skirt_above_knee",       // 膝上的裙子
            "school_bag",             // 書包型的包包
            "jersey",                 // 運動服（ジャージ）
            "twin_tails",             // 雙馬尾
            "hair_band",              // 髮帶
            "big_bow",                // 大蝴蝶結
        };

        public List<PassengerMasterEntry> masters = new List<PassengerMasterEntry>();

        [Tooltip("髮色。每個髮型都可以換成這些顏色（年齡夠的臉才會用到灰髮、銀髮）")]
        public List<PassengerHairColor> hairColors = new List<PassengerHairColor>();

        [Tooltip("材質名稱裡有這些字就算頭髮（換髮色、換髮型時用）")]
        public string[] hairMaterialKeywords = { "HAIR", "Hair", "髪", "ヘア", "髮" };

        [Tooltip("乘客裡男性的比例")]
        [Range(0f, 1f)]
        public float maleShare = 0.55f;

        [Tooltip("乘客站著的姿勢（放鬆的站姿，取代角色共用的待機動作；Homebound → 重建乘客的站姿）。第一個最常出現、也用來量身高。空的就用共用的待機動作")]
        public List<AnimationClip> maleStandClips = new List<AnimationClip>();
        public List<AnimationClip> femaleStandClips = new List<AnimationClip>();

        public List<AnimationClip> StandClips(PassengerSex sex)
        {
            return sex == PassengerSex.Male ? maleStandClips : femaleStandClips;
        }

        public bool IsHairMaterial(string materialName)
        {
            if (string.IsNullOrEmpty(materialName) || hairMaterialKeywords == null) return false;
            foreach (string keyword in hairMaterialKeywords)
                if (!string.IsNullOrEmpty(keyword) && materialName.IndexOf(keyword, StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        public PassengerMasterEntry Find(string id)
        {
            foreach (PassengerMasterEntry m in masters)
                if (m != null && m.id == id) return m;
            return null;
        }

        public PassengerHairColor FindHairColor(string id)
        {
            foreach (PassengerHairColor c in hairColors)
                if (c != null && c.id == id) return c;
            return null;
        }

        /// <summary>是不是 SHA-256 的寫法（64 個十六進位字）。</summary>
        public static bool IsSha256(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length != 64) return false;
            foreach (char c in text)
                if (!Uri.IsHexDigit(c)) return false;
            return true;
        }

        /// <summary>檢查目錄；回傳問題清單（空的代表沒問題）。開機、測試都用這個。</summary>
        public List<string> Validate()
        {
            var problems = new List<string>();
            var ids = new HashSet<string>();
            var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < masters.Count; i++)
            {
                PassengerMasterEntry m = masters[i];
                string who = m != null && !string.IsNullOrEmpty(m.id) ? m.id : $"第 {i + 1} 個";
                if (m == null)
                {
                    problems.Add($"{who}：是空的");
                    continue;
                }
                if (string.IsNullOrEmpty(m.id)) problems.Add($"{who}：沒有代號");
                else if (!ids.Add(m.id)) problems.Add($"{who}：代號重複");
                if (string.IsNullOrEmpty(m.vrmFile) || !m.vrmFile.EndsWith(".vrm", StringComparison.OrdinalIgnoreCase))
                    problems.Add($"{who}：檔名要是 .vrm");
                else if (m.vrmFile.Contains("/") || m.vrmFile.Contains("\\") || m.vrmFile.Contains(".."))
                    problems.Add($"{who}：檔名不能帶資料夾");
                else if (!files.Add(m.vrmFile)) problems.Add($"{who}：檔名重複");
                if (m.skirt && m.r16Verified && !IsSha256(m.r16VerifiedSha256))
                    problems.Add($"{who}：裙裝打勾了（r16Verified），卻沒有記通過檢查的是哪一個檔（r16VerifiedSha256 要是 64 個十六進位字）");
                if (m.minAge < MinimumAge) problems.Add($"{who}：年齡段的下限 {m.minAge} 低於 {MinimumAge}（R1–R3）");
                if (m.maxAge < m.minAge) problems.Add($"{who}：年齡段的上限比下限小");
                if (m.tags != null)
                    foreach (string tag in m.tags)
                        if (Array.IndexOf(ExcludedTags, tag) >= 0) problems.Add($"{who}：標籤「{tag}」在 R2 的排除清單裡");
                if (hairColors.Count > 0 && FindHairColor(m.naturalHairColor) == null)
                    problems.Add($"{who}：原本的髮色「{m.naturalHairColor}」不在髮色清單裡");
                var groupIds = new HashSet<string>();
                foreach (PassengerMaterialGroup g in m.groups)
                    if (g == null || string.IsNullOrEmpty(g.id) || !groupIds.Add(g.id)) problems.Add($"{who}：材質組的代號是空的或重複");
                var paletteIds = new HashSet<string>();
                foreach (PassengerOutfitPalette p in m.palettes)
                {
                    if (p == null || string.IsNullOrEmpty(p.id) || !paletteIds.Add(p.id))
                    {
                        problems.Add($"{who}：配色的代號是空的或重複");
                        continue;
                    }
                    foreach (PassengerGroupColor c in p.colors)
                        if (c == null || !groupIds.Contains(c.group)) problems.Add($"{who}：配色「{p.id}」用到沒有定義的材質組「{(c != null ? c.group : "")}」");
                }
            }
            var colorIds = new HashSet<string>();
            foreach (PassengerHairColor c in hairColors)
                if (c == null || string.IsNullOrEmpty(c.id) || !colorIds.Add(c.id)) problems.Add("髮色的代號是空的或重複");
            return problems;
        }
    }
}
