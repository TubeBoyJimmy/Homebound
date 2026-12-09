using System;
using System.Collections.Generic;
using UniGLTF.Extensions.VRMC_vrm;
using UniVRM10.Migration;
using Homebound.Core;
using Homebound.Runtime.Characters;

namespace Homebound.Runtime.DevMode
{
    /// <summary>授權的一項和這個遊戲的用途比起來：沒關係、沒問題、要注意、有衝突。</summary>
    public enum LicenseLevel
    {
        Info,
        Ok,
        Caution,
        Conflict,
    }

    /// <summary>授權的一項：名稱、模型寫的值、等級、一句白話的說明。</summary>
    public sealed class LicenseLine
    {
        public string Item;
        public string Value;
        public LicenseLevel Level;
        public string Note;
    }

    /// <summary>
    /// 模型授權的完整內容（開發者模式顯示用）。和 <see cref="ModelLicenseReader"/> 讀同一份 meta，但讀全部的欄位，
    /// 每一項和這個遊戲的用途比一比（<see cref="GameUse"/>），有衝突的用醒目的顏色、寫一句白話的說明。
    /// <b>只顯示，不替使用者判斷能不能用</b>：採用的按鈕不看這裡。
    /// VRM 0.x 讀轉換前的 meta（UniVRM 把 0.x 轉成 1.0 時會把部分欄位改成預設值，見 <see cref="ModelLicense"/> 的說明）。
    /// </summary>
    public sealed class ModelLicenseDetails
    {
        /// <summary>
        /// 這個遊戲的用途（比對授權的依據；改了遊戲的方向要跟著改這裡的說明）：
        /// 有成人內容層（只在保證兩人的 Private 地點）；之後會發佈，模型檔會跟著安裝檔一起散布；
        /// 執行時會換模型的著色器、在裙子下襬加封口，之後可能換色；沒有暴力、政治、宗教、仇恨的內容。
        /// 會不會收費還沒定，所以「商用」列成要注意，不列成衝突。
        /// </summary>
        public static class GameUse
        {
            public const bool HasAdultLayer = true;
            public const bool DistributesModelFile = true;
            public const bool ModifiesAtRuntime = true;
        }

        public string Format = "";
        public string Title = "";
        public string Version = "";
        public string Authors = "";
        public string Copyright = "";
        public string Contact = "";
        public string References = "";
        public string LicenseUrl = "";
        public string OtherLicenseUrl = "";
        public readonly List<LicenseLine> Lines = new List<LicenseLine>();
        /// <summary>遊戲本來就有的授權檢查（<see cref="ModelLicenseRules"/>，Console 也會印）。</summary>
        public readonly List<string> GameWarnings = new List<string>();
        /// <summary>遊戲本來的授權摘要（<see cref="ModelLicenseReader.From"/>）。</summary>
        public ModelLicense Core;

        public bool HasMeta => Core != null;

        /// <summary>有衝突或要注意的項目各幾個。</summary>
        public int CountOf(LicenseLevel level)
        {
            int n = 0;
            foreach (LicenseLine line in Lines)
                if (line.Level == level) n++;
            return n;
        }

        /// <summary>從 Vrm10.LoadPathAsync 的 vrmMetaInformationCallback 拿到的 meta 讀出全部的授權；兩個都是 null 時是「讀不到」。</summary>
        public static ModelLicenseDetails Read(Meta vrm10Meta, Vrm0Meta vrm0Meta, string fileName)
        {
            var d = new ModelLicenseDetails { Core = ModelLicenseReader.From(vrm10Meta, vrm0Meta) };
            if (vrm10Meta != null) d.ReadVrm1(vrm10Meta);
            else if (vrm0Meta != null) d.ReadVrm0(vrm0Meta);
            else
            {
                d.Format = "讀不到";
                d.Lines.Add(new LicenseLine
                {
                    Item = "授權資訊",
                    Value = "讀不到",
                    Level = LicenseLevel.Conflict,
                    Note = "模型裡沒有 VRM 的授權資訊（meta）：不能確認誰可以用、能不能用在有性表現的內容，請自己向作者確認。",
                });
            }
            d.GameWarnings.AddRange(ModelLicenseRules.Warnings(d.Core, fileName ?? ""));
            return d;
        }

        void ReadVrm1(Meta m)
        {
            Format = "VRM 1.0";
            Title = m.Name ?? "";
            Version = m.Version ?? "";
            Authors = m.Authors != null ? string.Join("、", m.Authors) : "";
            Copyright = m.CopyrightInformation ?? "";
            Contact = m.ContactInformation ?? "";
            References = m.References != null ? string.Join("、", m.References) : "";
            LicenseUrl = m.LicenseUrl ?? "";
            OtherLicenseUrl = m.OtherLicenseUrl ?? "";

            switch (m.AvatarPermission)
            {
                case AvatarPermissionType.everyone:
                    Add("誰可以用", "所有人", LicenseLevel.Ok, "所有人都可以用這個模型當角色。");
                    break;
                case AvatarPermissionType.onlySeparatelyLicensedPerson:
                    Add("誰可以用", "另外取得授權的人", LicenseLevel.Caution, "只有另外向作者取得授權的人可以用：要確認你手上有這份授權。");
                    break;
                default:
                    Add("誰可以用", "只有作者", LicenseLevel.Conflict, "只有作者本人可以用：除非你就是作者，否則不能放進遊戲。");
                    break;
            }
            AddSexual(m.AllowExcessivelySexualUsage == true);
            Add("暴力表現", YesNo(m.AllowExcessivelyViolentUsage), LicenseLevel.Info, "遊戲沒有暴力表現，這一項不影響。");
            switch (m.CommercialUsage)
            {
                case CommercialUsageType.corporation:
                    Add("商用", "可以（含公司、團體）", LicenseLevel.Ok, "個人、公司都可以拿來營利。");
                    break;
                case CommercialUsageType.personalProfit:
                    Add("商用", "個人可以營利", LicenseLevel.Caution, "個人可以拿來營利；如果用公司或團體的名義發行，要另外確認。");
                    break;
                default:
                    Add("商用", "只能個人非營利", LicenseLevel.Caution, "只能個人、非營利使用：遊戲如果要販售、收費或放廣告，就不能用這個模型。");
                    break;
            }
            Add("政治、宗教", YesNo(m.AllowPoliticalOrReligiousUsage), LicenseLevel.Info, "遊戲沒有這類內容，這一項不影響。");
            Add("反社會、仇恨", YesNo(m.AllowAntisocialOrHateUsage), LicenseLevel.Info, "遊戲沒有這類內容，這一項不影響。");
            if (m.CreditNotation == CreditNotationType.required)
                Add("標示作者", "要", LicenseLevel.Caution, $"要標示作者：遊戲的製作人員名單要寫上「{(Authors.Length > 0 ? Authors : "作者")}」。");
            else
                Add("標示作者", "不用", LicenseLevel.Ok, "不用標示作者（寫上也可以）。");
            if (m.AllowRedistribution == true)
                Add("再配布", "可以", LicenseLevel.Ok, "可以把模型檔再散布出去。");
            else
                Add("再配布", "不可以", LicenseLevel.Conflict, "不能再散布模型檔：遊戲發佈時模型檔會跟著安裝檔一起散布，這算再配布，發佈前要另外取得作者同意。");
            switch (m.Modification)
            {
                case ModificationType.allowModificationRedistribution:
                    Add("改造", "可以（改過的也可以散布）", LicenseLevel.Ok, "可以改，改過的也可以散布。");
                    break;
                case ModificationType.allowModification:
                    Add("改造", "可以（改過的不能散布）", LicenseLevel.Caution, "可以改，但改過的模型檔不能散布：遊戲發佈時要注意。");
                    break;
                default:
                    Add("改造", "不可以", LicenseLevel.Caution, "不能改造：遊戲在執行時會換著色器、在裙子下襬加封口；之後要換色、改衣服都要先向作者確認。");
                    break;
            }
            if (VroidHubLicense.TryRead(OtherLicenseUrl, out List<LicenseLine> hub)) Lines.AddRange(hub);
            else if (OtherLicenseUrl.Length > 0)
                Add("其他條件", OtherLicenseUrl, LicenseLevel.Caution, "作者另外寫了條件，請自己打開這個網址看（這個工具不連網路）。");
        }

        void ReadVrm0(Vrm0Meta m)
        {
            Format = "VRM 0.x";
            Title = m.title ?? "";
            Version = m.version ?? "";
            Authors = m.author ?? "";
            Contact = m.contactInformation ?? "";
            References = m.reference ?? "";
            OtherLicenseUrl = m.otherLicenseUrl ?? "";
            // 上面顯示一個網址就好：0.x 的「其他許可」和「其他條件」常常是同一個（例如 VRoid Hub 的授權網址）
            string permission = m.otherPermissionUrl ?? "";
            LicenseUrl = OtherLicenseUrl.Length > 0 ? OtherLicenseUrl : permission;
            bool fromHub = VroidHubLicense.TryRead(OtherLicenseUrl, out List<LicenseLine> hub) || VroidHubLicense.TryRead(permission, out hub);

            switch (m.allowedUser)
            {
                case AllowedUser.Everyone:
                    Add("誰可以用", "所有人", LicenseLevel.Ok, "所有人都可以用這個模型當角色。");
                    break;
                case AllowedUser.ExplicitlyLicensedPerson:
                    Add("誰可以用", "另外取得授權的人", LicenseLevel.Caution, "只有另外向作者取得授權的人可以用：要確認你手上有這份授權。");
                    break;
                default:
                    Add("誰可以用", "只有作者", LicenseLevel.Conflict, "只有作者本人可以用：除非你就是作者，否則不能放進遊戲。");
                    break;
            }
            AddSexual(m.sexualUsage);
            Add("暴力表現", m.violentUsage ? "允許" : "不允許", LicenseLevel.Info, "遊戲沒有暴力表現，這一項不影響。");
            if (m.commercialUsage) Add("商用", "允許", LicenseLevel.Ok, "可以拿來營利。");
            else Add("商用", "不允許", LicenseLevel.Caution, "不能商用：遊戲如果要販售、收費或放廣告，就不能用這個模型。");

            switch (m.licenseType)
            {
                case LicenseType.CC0:
                    Add("授權條款", "CC0", LicenseLevel.Ok, "放棄著作權（CC0）：怎麼用都可以。");
                    break;
                case LicenseType.CC_BY:
                    Add("授權條款", "CC BY", LicenseLevel.Caution, "要標示作者（CC BY）：製作人員名單要寫上作者；可以改、可以散布。");
                    break;
                case LicenseType.CC_BY_SA:
                    Add("授權條款", "CC BY-SA", LicenseLevel.Caution, "要標示作者；改過的模型要用同樣的條款散布（CC BY-SA）。");
                    break;
                case LicenseType.CC_BY_NC:
                    Add("授權條款", "CC BY-NC", LicenseLevel.Caution, "要標示作者、不能商用（CC BY-NC）。");
                    break;
                case LicenseType.CC_BY_NC_SA:
                    Add("授權條款", "CC BY-NC-SA", LicenseLevel.Caution, "要標示作者、不能商用、改過的要用同樣的條款（CC BY-NC-SA）。");
                    break;
                case LicenseType.CC_BY_ND:
                    Add("授權條款", "CC BY-ND", LicenseLevel.Caution, "要標示作者、不能改作（CC BY-ND）：遊戲在執行時會換著色器、加裙襬封口，要先向作者確認。");
                    break;
                case LicenseType.CC_BY_NC_ND:
                    Add("授權條款", "CC BY-NC-ND", LicenseLevel.Caution, "要標示作者、不能商用、不能改作（CC BY-NC-ND）。");
                    break;
                case LicenseType.Other:
                    if (fromHub) Add("授權條款", "其他（VRoid Hub）", LicenseLevel.Info, "條件寫在 VRoid Hub 的授權網址裡：下面「VRoid Hub：」的幾項是從網址讀出來的（沒有連網路）。");
                    else Add("授權條款", "其他", LicenseLevel.Caution, "作者用自己的條款：請自己打開授權網址看（這個工具不連網路）。");
                    break;
                default:
                    Add("授權條款", "禁止再配布", LicenseLevel.Conflict, "不能再散布模型檔：遊戲發佈時模型檔會跟著安裝檔一起散布，這算再配布，發佈前要另外取得作者同意。");
                    break;
            }
            if (fromHub) Lines.AddRange(hub);
            else
            {
                if (OtherLicenseUrl.Length > 0) Add("其他條件", OtherLicenseUrl, LicenseLevel.Caution, "作者另外寫了條件，請自己打開這個網址看（這個工具不連網路）。");
                if (permission.Length > 0 && permission != OtherLicenseUrl)
                    Add("其他許可", permission, LicenseLevel.Info, "作者另外寫的使用許可網址（這個工具不連網路）。");
            }
        }

        void AddSexual(bool allowed)
        {
            if (allowed)
                Add("性表現", "允許", LicenseLevel.Ok, "可以用在有性表現的內容（遊戲的成人內容層可以用）。");
            else
                Add("性表現", "不允許", GameUse.HasAdultLayer ? LicenseLevel.Conflict : LicenseLevel.Info,
                    "不能用在有性表現的內容：遊戲的成人內容層不能用這個模型（一般內容可以）。");
        }

        void Add(string item, string value, LicenseLevel level, string note)
        {
            Lines.Add(new LicenseLine { Item = item, Value = value, Level = level, Note = note });
        }

        static string YesNo(bool? value) => value == true ? "允許" : "不允許";

        /// <summary>
        /// VRoid Hub 的授權網址（<c>https://hub.vroid.com/license?allowed_to_use_user=everyone&amp;…</c>）：條件就寫在網址的參數裡，
        /// 照參數讀成白話（不連網路）。VRoid Studio 匯出的 VRM 0.x 常常把授權條款設成「其他」、條件放在這個網址。
        /// </summary>
        public static class VroidHubLicense
        {
            public const string Prefix = "VRoid Hub：";

            public static bool TryRead(string url, out List<LicenseLine> lines)
            {
                lines = null;
                if (string.IsNullOrEmpty(url) || url.IndexOf("hub.vroid.com/license", StringComparison.OrdinalIgnoreCase) < 0) return false;
                int q = url.IndexOf('?');
                if (q < 0 || q == url.Length - 1) return false;
                lines = new List<LicenseLine>();
                foreach (string pair in url.Substring(q + 1).Split('&'))
                {
                    int eq = pair.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = Uri.UnescapeDataString(pair.Substring(0, eq)).Trim();
                    string value = Uri.UnescapeDataString(pair.Substring(eq + 1)).Trim();
                    LicenseLine line = Read(key, value);
                    if (line != null) lines.Add(line);
                }
                return lines.Count > 0;
            }

            /// <summary>VRoid Hub 的 default：作者沒有設定這一項。</summary>
            const string NotSet = "default";

            static LicenseLine Read(string key, string value)
            {
                bool allow = value == "allow";
                if (value == NotSet && key != "version")
                {
                    // 作者沒有設定：不能當成允許（VRoid Hub 的開發者說明：default＝沒有設定）
                    if (key == "violent_expression") return Line("暴力表現", "沒有設定", LicenseLevel.Info, "遊戲沒有暴力表現，這一項不影響。");
                    return Line(ItemName(key), "沒有設定", LicenseLevel.Caution, "作者沒有設定這一項：不能當成允許，使用前請向作者確認。");
                }
                switch (key)
                {
                    case "allowed_to_use_user":
                        return Line("誰可以用", value == "everyone" ? "所有人" : value, value == "everyone" ? LicenseLevel.Ok : LicenseLevel.Conflict,
                            value == "everyone" ? "所有人都可以使用這個模型。" : "不是所有人都能用：除非你符合條件（例如就是作者），否則不能放進遊戲。");
                    case "characterization_allowed_user":
                        return Line("當成角色使用", value == "everyone" ? "所有人" : value == "author" ? "只有作者" : value, value == "everyone" ? LicenseLevel.Ok : LicenseLevel.Conflict,
                            value == "everyone" ? "所有人都可以拿這個模型當成角色使用（遊戲裡的女主角就是這個用法）。" : "只有作者可以拿它當成角色使用：遊戲的女主角就是這個用法，除非你就是作者，否則要先取得同意。");
                    case "corporate_commercial_use":
                        return Line("公司、團體商用", allow ? "可以" : "不可以", allow ? LicenseLevel.Ok : LicenseLevel.Caution,
                            allow ? "公司、團體可以拿來營利。" : "公司、團體不能拿來營利：如果用公司或團體的名義發行遊戲，就不能用。");
                    case "personal_commercial_use":
                        switch (value)
                        {
                            case "profit": return Line("個人商用", "可以營利", LicenseLevel.Ok, "個人可以拿來營利。");
                            case "nonprofit": return Line("個人商用", "只能非營利", LicenseLevel.Caution, "個人只能非營利使用：遊戲如果要販售、收費或放廣告，就不能用。");
                            default: return Line("個人商用", "不可以", LicenseLevel.Caution, "個人不能商用：遊戲如果要販售、收費或放廣告，就不能用。");
                        }
                    case "credit":
                        return Line("標示作者", value == "unnecessary" ? "不用" : "要", value == "unnecessary" ? LicenseLevel.Ok : LicenseLevel.Caution,
                            value == "unnecessary" ? "不用標示作者（寫上也可以）。" : "要標示作者：遊戲的製作人員名單要寫上作者。");
                    case "modification":
                        return Line("改造", allow ? "可以" : "不可以", allow ? LicenseLevel.Ok : LicenseLevel.Caution,
                            allow ? "可以改造。" : "不能改造：遊戲在執行時會換著色器、在裙子下襬加封口；之後要換色、改衣服都要先向作者確認。");
                    case "redistribution":
                        return Line("再配布", allow ? "可以" : "不可以", allow ? LicenseLevel.Ok : LicenseLevel.Conflict,
                            allow ? "可以把模型檔再散布出去。" : "不能再散布模型檔：遊戲發佈時模型檔會跟著安裝檔一起散布，這算再配布，發佈前要另外取得作者同意。");
                    case "sexual_expression":
                        return Line("性表現", allow ? "允許" : "不允許", allow ? LicenseLevel.Ok : (GameUse.HasAdultLayer ? LicenseLevel.Conflict : LicenseLevel.Info),
                            allow ? "可以用在有性表現的內容（遊戲的成人內容層可以用）。" : "不能用在有性表現的內容：遊戲的成人內容層不能用這個模型（一般內容可以）。");
                    case "violent_expression":
                        return Line("暴力表現", allow ? "允許" : "不允許", LicenseLevel.Info, "遊戲沒有暴力表現，這一項不影響。");
                    case "version":
                        return null;
                    default:
                        return Line(key, value, LicenseLevel.Info, "VRoid Hub 的其他條件（這個工具還不認得這一項，請自己看網址）。");
                }
            }

            static LicenseLine Line(string item, string value, LicenseLevel level, string note)
            {
                return new LicenseLine { Item = Prefix + item, Value = value, Level = level, Note = note };
            }

            static string ItemName(string key)
            {
                switch (key)
                {
                    case "allowed_to_use_user": return "誰可以用";
                    case "characterization_allowed_user": return "當成角色使用";
                    case "corporate_commercial_use": return "公司、團體商用";
                    case "personal_commercial_use": return "個人商用";
                    case "credit": return "標示作者";
                    case "modification": return "改造";
                    case "redistribution": return "再配布";
                    case "sexual_expression": return "性表現";
                    default: return key;
                }
            }
        }

        /// <summary>寫進採用清單的摘要。</summary>
        public OutfitLicenseSummary ToSummary()
        {
            var s = new OutfitLicenseSummary
            {
                format = Format,
                title = Title,
                version = Version,
                authors = Authors,
                licenseUrl = LicenseUrl,
                otherLicenseUrl = OtherLicenseUrl,
                sexualUsage = Core != null ? Core.sexualUsage.ToString() : LicensePermission.Unknown.ToString(),
            };
            foreach (LicenseLine line in Lines)
            {
                s.items.Add(new OutfitLicenseItem { item = line.Item, value = line.Value, level = line.Level.ToString() });
                if (line.Level == LicenseLevel.Conflict || line.Level == LicenseLevel.Caution) s.cautions.Add($"{line.Item}：{line.Note}");
            }
            return s;
        }
    }
}
