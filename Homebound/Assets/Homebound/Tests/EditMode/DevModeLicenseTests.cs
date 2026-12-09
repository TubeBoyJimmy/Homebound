using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UniGLTF.Extensions.VRMC_vrm;
using UniVRM10.Migration;
using Homebound.Runtime.DevMode;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 開發者模式顯示的授權（<see cref="ModelLicenseDetails"/>）：每一項和這個遊戲的用途比（有成人內容層、會發佈、執行時會換著色器），
    /// 有衝突的標成 Conflict、要注意的標成 Caution，都有一句白話的說明；VRoid Hub 的授權網址照參數讀出來。
    /// 以及按鍵什麼時候沒有反應（<see cref="DevModeGate"/>）。
    /// </summary>
    public class DevModeLicenseTests
    {
        static LicenseLine Line(ModelLicenseDetails d, string item) => d.Lines.FirstOrDefault(l => l.Item == item);

        static Meta PermissiveVrm1() => new Meta
        {
            Name = "【自動測試】寬鬆的模型",
            Version = "1.0",
            Authors = new List<string> { "作者甲", "作者乙" },
            AvatarPermission = AvatarPermissionType.everyone,
            AllowExcessivelySexualUsage = true,
            AllowExcessivelyViolentUsage = false,
            CommercialUsage = CommercialUsageType.corporation,
            AllowPoliticalOrReligiousUsage = false,
            AllowAntisocialOrHateUsage = false,
            CreditNotation = CreditNotationType.unnecessary,
            AllowRedistribution = true,
            Modification = ModificationType.allowModificationRedistribution,
        };

        [Test]
        public void Vrm1_Permissive_HasNoConflicts()
        {
            ModelLicenseDetails d = ModelLicenseDetails.Read(PermissiveVrm1(), null, "寬鬆.vrm");
            Assert.AreEqual("VRM 1.0", d.Format);
            Assert.AreEqual("作者甲、作者乙", d.Authors);
            Assert.AreEqual(0, d.CountOf(LicenseLevel.Conflict), string.Join("；", d.Lines.Select(l => l.Item + "=" + l.Level)));
            Assert.AreEqual(0, d.CountOf(LicenseLevel.Caution));
            Assert.AreEqual(LicenseLevel.Ok, Line(d, "性表現").Level);
            Assert.AreEqual(LicenseLevel.Info, Line(d, "暴力表現").Level, "遊戲沒有暴力表現：不影響");
            Assert.IsEmpty(d.GameWarnings, "遊戲本來的授權檢查也沒有警告");
            Assert.IsTrue(d.Lines.All(l => !string.IsNullOrWhiteSpace(l.Note)), "每一項都有白話的說明");
        }

        [Test]
        public void Vrm1_Restrictive_FlagsWhatConflictsWithThisGame()
        {
            Meta m = PermissiveVrm1();
            m.AvatarPermission = AvatarPermissionType.onlyAuthor;
            m.AllowExcessivelySexualUsage = null; // 沒寫：規格是不允許
            m.CommercialUsage = CommercialUsageType.personalNonProfit;
            m.CreditNotation = CreditNotationType.required;
            m.AllowRedistribution = null;
            m.Modification = ModificationType.prohibited;
            m.OtherLicenseUrl = "https://example.invalid/terms";
            ModelLicenseDetails d = ModelLicenseDetails.Read(m, null, "嚴格.vrm");
            Assert.AreEqual(LicenseLevel.Conflict, Line(d, "誰可以用").Level);
            Assert.AreEqual(LicenseLevel.Conflict, Line(d, "性表現").Level, "成人內容層不能用");
            StringAssert.Contains("成人內容層", Line(d, "性表現").Note);
            Assert.AreEqual(LicenseLevel.Conflict, Line(d, "再配布").Level, "發佈時模型檔會跟著散布");
            Assert.AreEqual(LicenseLevel.Caution, Line(d, "商用").Level, "會不會收費還沒定：要注意，不是衝突");
            Assert.AreEqual(LicenseLevel.Caution, Line(d, "改造").Level);
            StringAssert.Contains("作者甲", Line(d, "標示作者").Note, "要標示作者：說明裡有作者的名字");
            Assert.AreEqual(LicenseLevel.Caution, Line(d, "其他條件").Level);
            Assert.IsNotEmpty(d.GameWarnings, "遊戲本來的授權檢查也會警告（不允許性相關用途）");

            OutfitLicenseSummary s = d.ToSummary();
            Assert.AreEqual(d.Lines.Count, s.items.Count);
            Assert.AreEqual("NotAllowed", s.sexualUsage);
            Assert.AreEqual(d.CountOf(LicenseLevel.Conflict) + d.CountOf(LicenseLevel.Caution), s.cautions.Count, "要注意、有衝突的都記進摘要");
        }

        [Test]
        public void Vrm0_WithVroidHubUrl_ReadsTheTermsFromTheUrl_AndShowsTheUrlOnce()
        {
            const string url = "https://hub.vroid.com/license?allowed_to_use_user=everyone&characterization_allowed_user=everyone&corporate_commercial_use=allow" +
                               "&credit=unnecessary&modification=allow&personal_commercial_use=profit&redistribution=disallow&sexual_expression=disallow&version=1&violent_expression=allow";
            var meta = new Vrm0Meta
            {
                title = "【自動測試】VRoid 的模型",
                author = "作者丙",
                allowedUser = AllowedUser.Everyone,
                sexualUsage = false,
                commercialUsage = true,
                licenseType = LicenseType.Other,
                otherLicenseUrl = url,
                otherPermissionUrl = url,
            };
            ModelLicenseDetails d = ModelLicenseDetails.Read(null, meta, "vroid.vrm");
            Assert.AreEqual("VRM 0.x", d.Format);
            Assert.AreEqual(url, d.LicenseUrl, "上面顯示一次網址");
            Assert.IsNull(Line(d, "其他條件"), "讀得懂的網址不用再列一次");
            Assert.IsNull(Line(d, "其他許可"));
            Assert.AreEqual(LicenseLevel.Info, Line(d, "授權條款").Level, "條件從網址讀出來了：不用叫使用者自己去看");
            const string hub = ModelLicenseDetails.VroidHubLicense.Prefix;
            Assert.AreEqual(LicenseLevel.Conflict, Line(d, hub + "再配布").Level);
            Assert.AreEqual(LicenseLevel.Conflict, Line(d, hub + "性表現").Level);
            Assert.AreEqual(LicenseLevel.Ok, Line(d, hub + "誰可以用").Level);
            Assert.AreEqual(LicenseLevel.Ok, Line(d, hub + "個人商用").Level);
            Assert.AreEqual(LicenseLevel.Info, Line(d, hub + "暴力表現").Level);
            Assert.IsFalse(d.Lines.Any(l => l.Item.EndsWith("version")), "版本號不用列");

            // VRoid Hub 的 default＝作者沒有設定：不能當成允許
            Assert.IsTrue(ModelLicenseDetails.VroidHubLicense.TryRead(
                "https://hub.vroid.com/license?sexual_expression=default&redistribution=default&characterization_allowed_user=author&violent_expression=default", out List<LicenseLine> lines));
            Assert.AreEqual(LicenseLevel.Caution, lines.First(l => l.Item == hub + "性表現").Level);
            StringAssert.Contains("沒有設定", lines.First(l => l.Item == hub + "再配布").Value);
            Assert.AreEqual(LicenseLevel.Conflict, lines.First(l => l.Item == hub + "當成角色使用").Level, "只有作者");
            Assert.AreEqual(LicenseLevel.Info, lines.First(l => l.Item == hub + "暴力表現").Level);
            Assert.IsFalse(ModelLicenseDetails.VroidHubLicense.TryRead("https://example.invalid/license?x=1", out _), "不是 VRoid Hub 的網址不讀");
        }

        [Test]
        public void Vrm0_RedistributionProhibited_IsAConflict()
        {
            var meta = new Vrm0Meta { allowedUser = AllowedUser.OnlyAuthor, sexualUsage = true, licenseType = LicenseType.Redistribution_Prohibited };
            ModelLicenseDetails d = ModelLicenseDetails.Read(null, meta, "x.vrm");
            Assert.AreEqual(LicenseLevel.Conflict, Line(d, "授權條款").Level);
            Assert.AreEqual(LicenseLevel.Conflict, Line(d, "誰可以用").Level);
            Assert.AreEqual(LicenseLevel.Ok, Line(d, "性表現").Level);
        }

        [Test]
        public void NoMeta_IsShownAsUnreadable()
        {
            ModelLicenseDetails d = ModelLicenseDetails.Read(null, null, "沒有授權.vrm");
            Assert.IsFalse(d.HasMeta);
            Assert.AreEqual(1, d.CountOf(LicenseLevel.Conflict));
            StringAssert.Contains("讀不到", d.Lines[0].Value);
            Assert.IsNotEmpty(d.GameWarnings, "遊戲本來的授權檢查：讀不到授權資訊");
        }

        // ================================================================ 按鍵什麼時候沒有反應

        static DevModeGate.Situation Normal() => new DevModeGate.Situation { Enabled = true, InGame = true };

        [Test]
        public void Gate_OpensOnlyOnTheDesktop_OutsideTestsDialogueAndPause()
        {
            Assert.IsNull(DevModeGate.WhyBlocked(Normal()), "桌面、遊戲中、沒有對話：可以打開");
            DevModeGate.Situation s = Normal();
            s.AutomatedTest = true;
            StringAssert.Contains("自動測試", DevModeGate.WhyBlocked(s));
            s = Normal();
            s.Vr = true;
            StringAssert.Contains("VR", DevModeGate.WhyBlocked(s));
            s = Normal();
            s.InDialogue = true;
            StringAssert.Contains("對話", DevModeGate.WhyBlocked(s));
            s = Normal();
            s.Paused = true;
            StringAssert.Contains("暫停", DevModeGate.WhyBlocked(s));
            s = Normal();
            s.Transitioning = true;
            StringAssert.Contains("換地點", DevModeGate.WhyBlocked(s));
            s = Normal();
            s.InGame = false;
            Assert.IsNotNull(DevModeGate.WhyBlocked(s), "標題畫面沒有開發者模式");
            s = Normal();
            s.Enabled = false;
            Assert.IsNotNull(DevModeGate.WhyBlocked(s), "關掉的版本沒有");
            Assert.AreEqual("Ctrl+Shift+M", DevModeSpec.HotkeyText, "按鍵（2026-12-10 更正：不用 F10）");
        }
    }
}
