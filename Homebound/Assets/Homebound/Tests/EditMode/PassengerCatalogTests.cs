using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Homebound.Runtime.Content;
using Homebound.Runtime.Passengers;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 乘客母版的目錄（2026-12-07，docs/passenger-integration-plan.md）：內容清單有接上、通過檢查、
    /// 全員成年（R1–R3）、沒有 R2 排除清單裡的標籤、裙裝沒過 R16 的檢查不會上場；以及檢查函式真的擋得住寫錯的目錄。
    /// 模型檔本身不進版本控制，這裡只檢查目錄。
    /// </summary>
    public class PassengerCatalogTests
    {
        const string LibraryPath = "Assets/Homebound/Content/ContentLibrary.asset";

        static PassengerCatalog Catalog()
        {
            var library = AssetDatabase.LoadAssetAtPath<ContentLibrary>(LibraryPath);
            Assert.IsNotNull(library, $"找不到內容清單 {LibraryPath}");
            Assert.IsNotNull(library.passengerCatalog, "內容清單要指定乘客目錄");
            return library.passengerCatalog;
        }

        [Test]
        public void Catalog_PassesValidation_AndEveryoneIsAnAdult()
        {
            PassengerCatalog catalog = Catalog();
            CollectionAssert.IsEmpty(catalog.Validate(), "乘客目錄要通過檢查");
            Assert.IsNotEmpty(catalog.masters);
            foreach (PassengerMasterEntry m in catalog.masters)
            {
                Assert.GreaterOrEqual(m.minAge, PassengerCatalog.MinimumAge, $"{m.id}：全員成年（R1–R3）");
                Assert.IsNotEmpty(m.tags, $"{m.id}：要有服裝、髮型的標籤（對照 R2 的排除清單）");
                foreach (string tag in m.tags)
                    CollectionAssert.DoesNotContain(PassengerCatalog.ExcludedTags, tag, $"{m.id}：標籤「{tag}」在 R2 的排除清單裡");
                Assert.IsFalse(string.IsNullOrEmpty(m.source), $"{m.id}：要寫基底模型和授權");
            }
            Assert.IsTrue(catalog.masters.Any(m => m.sex == PassengerSex.Female && m.Usable), "要有可以上場的女性母版");
            Assert.IsTrue(catalog.masters.Any(m => m.sex == PassengerSex.Male && m.Usable), "要有可以上場的男性母版");
        }

        [Test]
        public void SkirtedMasters_StayOffStage_UntilR16IsVerified()
        {
            foreach (PassengerMasterEntry m in Catalog().masters.Where(m => m.skirt))
            {
                Assert.AreEqual(m.r16Verified && m.enabled, m.Usable, $"{m.id}：裙裝要通過 R16 的低角度檢查才會上場");
                // 打勾的是「某一個檔」：要記下它的 SHA-256（載入時比對，檔換了就不上場）
                if (m.r16Verified) Assert.IsTrue(PassengerCatalog.IsSha256(m.r16VerifiedSha256), $"{m.id}：打勾的裙裝要記通過檢查的檔案 SHA-256");
            }
            foreach (PassengerMasterEntry m in Catalog().masters.Where(m => !m.skirt))
                Assert.IsTrue(string.IsNullOrEmpty(m.r16VerifiedSha256), $"{m.id}：不是裙裝，不用記 R16 的檔案");

            var entry = new PassengerMasterEntry { id = "t", vrmFile = "t.vrm", minAge = 30, maxAge = 40, skirt = true, r16Verified = false, enabled = true };
            Assert.IsFalse(entry.Usable, "裙裝、還沒檢查：不上場");
            entry.r16Verified = true;
            Assert.IsTrue(entry.Usable, "裙裝、檢查通過：可以上場");
            entry.enabled = false;
            Assert.IsFalse(entry.Usable, "關掉的母版不上場");
        }

        [Test]
        public void Validate_CatchesBadEntries()
        {
            PassengerCatalog catalog = ScriptableObject.CreateInstance<PassengerCatalog>();
            try
            {
                catalog.masters = new List<PassengerMasterEntry>
                {
                    new PassengerMasterEntry { id = "a", vrmFile = "a.vrm", minAge = 30, maxAge = 40, tags = new[] { "business_suit" } },
                    new PassengerMasterEntry { id = "a", vrmFile = "b.vrm", minAge = 30, maxAge = 40 },                    // 代號重複
                    new PassengerMasterEntry { id = "c", vrmFile = "a.vrm", minAge = 30, maxAge = 40 },                    // 檔名重複
                    new PassengerMasterEntry { id = "d", vrmFile = "d.vrm", minAge = 19, maxAge = 22 },                    // 未成年的年齡段
                    new PassengerMasterEntry { id = "e", vrmFile = "e.vrm", minAge = 30, maxAge = 40, tags = new[] { "sailor_collar" } }, // R2 排除
                    new PassengerMasterEntry { id = "f", vrmFile = "../f.vrm", minAge = 30, maxAge = 40 },                 // 檔名帶資料夾
                    new PassengerMasterEntry { id = "g", vrmFile = "g.fbx", minAge = 30, maxAge = 40 },                    // 不是 .vrm
                    new PassengerMasterEntry { id = "h", vrmFile = "h.vrm", minAge = 40, maxAge = 30 },                    // 年齡段顛倒
                    new PassengerMasterEntry { id = "i", vrmFile = "i.vrm", minAge = 30, maxAge = 40, skirt = true, r16Verified = true }, // 裙裝打勾卻沒記是哪個檔
                    new PassengerMasterEntry { id = "j", vrmFile = "j.vrm", minAge = 30, maxAge = 40, skirt = true, r16Verified = true,
                        r16VerifiedSha256 = new string('a', 64) },                                                         // 裙裝打勾、有記：沒問題
                    new PassengerMasterEntry { id = "k", vrmFile = "k.vrm", minAge = 30, maxAge = 40, skirt = true },      // 裙裝還沒打勾：沒問題
                };
                List<string> problems = catalog.Validate();
                Assert.IsTrue(problems.Any(p => p.Contains("代號重複")), string.Join("；", problems));
                Assert.IsTrue(problems.Any(p => p.Contains("檔名重複")));
                Assert.IsTrue(problems.Any(p => p.StartsWith("d") && p.Contains("R1–R3")));
                Assert.IsTrue(problems.Any(p => p.StartsWith("e") && p.Contains("排除清單")));
                Assert.IsTrue(problems.Any(p => p.StartsWith("f") && p.Contains("資料夾")));
                Assert.IsTrue(problems.Any(p => p.StartsWith("g") && p.Contains(".vrm")));
                Assert.IsTrue(problems.Any(p => p.StartsWith("h") && p.Contains("上限")));
                Assert.IsTrue(problems.Any(p => p.StartsWith("i") && p.Contains("r16VerifiedSha256")));
                Assert.IsFalse(problems.Any(p => p.StartsWith("j") || p.StartsWith("k")), "有記檔案的、還沒打勾的裙裝都不算問題");
                Assert.IsFalse(problems.Any(p => p.StartsWith("a：") && !p.Contains("重複")), "正常的那一筆不應該有別的問題");
            }
            finally
            {
                Object.DestroyImmediate(catalog);
            }
        }

        [Test]
        public void Sha256_IsSixtyFourHexDigits()
        {
            Assert.IsTrue(PassengerCatalog.IsSha256("6ccc5d7a3b6e25f38b394576784399cf10550718cece88b7503951fed8109356"));
            Assert.IsTrue(PassengerCatalog.IsSha256(new string('A', 64)), "大寫也算（比對時不分大小寫）");
            Assert.IsFalse(PassengerCatalog.IsSha256(null));
            Assert.IsFalse(PassengerCatalog.IsSha256(""));
            Assert.IsFalse(PassengerCatalog.IsSha256(new string('a', 63)));
            Assert.IsFalse(PassengerCatalog.IsSha256(new string('g', 64)));
        }

        [Test]
        public void HeightRanges_AreInsideTheAdultRange()
        {
            foreach (PassengerSex sex in new[] { PassengerSex.Female, PassengerSex.Male })
            {
                PassengerModelBank.HeightRange(sex, out float min, out float max);
                Assert.GreaterOrEqual(min, PassengerModelBank.MinHeight);
                Assert.LessOrEqual(max, PassengerModelBank.MaxHeight);
                Assert.Less(min, max);
            }
        }
    }
}
