using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using Homebound.Runtime.DevMode;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 開發者模式的採用清單（approved.json，<see cref="OutfitCatalog"/>）：採用（複製、雜湊）、同一個檔不會變兩筆、改名稱和勾選、取消採用、
    /// 讀寫來回一致、比較新的版本只讀、壞掉的 JSON 不會當掉也不會被覆寫。全部在暫存資料夾裡做，不碰真正的 Outfits/。
    /// 測試用的「模型檔」只是一串位元組（採用清單不看檔案內容，只複製和算雜湊）。
    /// </summary>
    public class DevModeCatalogTests
    {
        string _root;
        string _outfits;
        string _source;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "hb-devmode-catalog-" + Guid.NewGuid().ToString("N"));
            _outfits = Path.Combine(_root, "Outfits");
            _source = Path.Combine(_root, "使用者的資料夾", "ワンピース 秋.vrm");
            Directory.CreateDirectory(Path.GetDirectoryName(_source));
            WriteBytes(_source, 4096, 1);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }

        static void WriteBytes(string path, int size, int seed)
        {
            var bytes = new byte[size];
            new Random(seed).NextBytes(bytes);
            File.WriteAllBytes(path, bytes);
        }

        static OutfitChecklist Complete(params string[] uses)
        {
            var c = new OutfitChecklist { looksAdult = true, notSchoolUniform = true, noNudity = true };
            foreach (string u in uses.Length > 0 ? uses : new[] { OutfitChecklist.UseWork }) c.Set(u, true);
            return c;
        }

        static readonly DateTime Now = new DateTime(2026, 12, 10, 8, 30, 0, DateTimeKind.Utc);

        [Test]
        public void Adopt_CopiesTheFile_AddsOneEntry_WithTheRightHash_AndLeavesTheOriginal()
        {
            OutfitCatalog catalog = OutfitCatalog.Load(_outfits);
            Assert.IsEmpty(catalog.Entries, "沒有 approved.json 時是空的清單");
            Assert.IsFalse(catalog.ReadOnly);

            var license = new OutfitLicenseSummary { format = "VRM 1.0", title = "【自動測試】", sexualUsage = "Allowed" };
            var model = new OutfitModelSummary { humanoid = true, heightMeters = 1.58f, triangles = 54000 };
            OutfitCatalog.AdoptResult result = catalog.Adopt(_source, "  米色風衣 ", Complete(OutfitChecklist.UseWork, OutfitChecklist.UseDate), license, model, Now);

            Assert.AreEqual(OutfitCatalog.AdoptStatus.Adopted, result.Status, result.Message);
            Assert.AreEqual(1, catalog.Entries.Count);
            OutfitEntry e = result.Entry;
            Assert.AreEqual("outfit_001", e.id);
            Assert.AreEqual("outfit_001.vrm", e.file, "檔名換成安全的英數名稱");
            Assert.AreEqual("米色風衣", e.displayName, "名稱去掉前後的空白");
            Assert.AreEqual("ワンピース 秋.vrm", e.originalFileName, "只記原本的檔名");
            StringAssert.DoesNotContain(_root, File.ReadAllText(catalog.FilePath), "approved.json 裡沒有使用者的完整路徑");
            Assert.AreEqual(OutfitCatalog.Sha256Of(_source), e.sha256, "雜湊是原本的檔的 SHA-256");
            Assert.AreEqual(64, e.sha256.Length);
            Assert.AreEqual(4096, e.sizeBytes);
            Assert.AreEqual("2026-12-10T08:30:00Z", e.adoptedAtUtc);
            CollectionAssert.AreEqual(new[] { "work", "date" }, e.checklist.uses);
            Assert.AreEqual("VRM 1.0", e.license.format);
            Assert.AreEqual(1.58f, e.model.heightMeters, 1e-4f);

            string copy = Path.Combine(_outfits, "outfit_001.vrm");
            Assert.IsTrue(File.Exists(copy), "檔案複製到採用的資料夾");
            Assert.AreEqual(OutfitCatalog.Sha256Of(_source), OutfitCatalog.Sha256Of(copy), "複製的檔和原本的一模一樣");
            Assert.IsTrue(File.Exists(_source), "原本的檔還在（是複製，不是搬移）");
            Assert.IsFalse(File.Exists(copy + ".part"), "沒有留下複製到一半的暫存檔");
            Assert.IsFalse(File.Exists(catalog.FilePath + ".tmp"), "沒有留下存到一半的暫存檔");

            OutfitCatalog reread = OutfitCatalog.Load(_outfits);
            Assert.AreEqual(1, reread.Entries.Count, "重新讀檔還在");
        }

        [Test]
        public void SameFileTwice_IsNotTwoEntries_AndCanBeRenamed()
        {
            OutfitCatalog catalog = OutfitCatalog.Load(_outfits);
            Assert.AreEqual(OutfitCatalog.AdoptStatus.Adopted, catalog.Adopt(_source, "第一次", Complete(), null, null, Now).Status);
            // 同一個檔換個名字、換個地方再採用一次
            string again = Path.Combine(_root, "別的資料夾", "改名過.vrm");
            Directory.CreateDirectory(Path.GetDirectoryName(again));
            File.Copy(_source, again);
            OutfitCatalog.AdoptResult second = catalog.Adopt(again, "第二次", Complete(), null, null, Now.AddMinutes(5));
            Assert.AreEqual(OutfitCatalog.AdoptStatus.AlreadyAdopted, second.Status, "雜湊一樣：提示已經採用過");
            StringAssert.Contains("已經採用過", second.Message);
            Assert.AreEqual("outfit_001", second.Entry.id);
            Assert.AreEqual(1, catalog.Entries.Count, "不會變兩筆");
            Assert.AreEqual(1, Directory.GetFiles(_outfits, "*.vrm").Length, "也沒有多複製一份");

            Assert.IsTrue(catalog.Update("outfit_001", "改過的名稱", Complete(OutfitChecklist.UseHome), Now.AddMinutes(6), out string why), why);
            OutfitCatalog reread = OutfitCatalog.Load(_outfits);
            Assert.AreEqual("改過的名稱", reread.Entries[0].displayName);
            CollectionAssert.AreEqual(new[] { "home" }, reread.Entries[0].checklist.uses);
            Assert.AreEqual("2026-12-10T08:36:00Z", reread.Entries[0].updatedAtUtc);
        }

        [Test]
        public void Unadopt_RemovesTheEntry_AndTheCopy_NotTheOriginal()
        {
            OutfitCatalog catalog = OutfitCatalog.Load(_outfits);
            catalog.Adopt(_source, "要取消的", Complete(), null, null, Now);
            string copy = Path.Combine(_outfits, "outfit_001.vrm");
            File.WriteAllText(copy + ".meta", "【自動測試】Editor 產生的 .meta");
            Assert.IsTrue(catalog.Unadopt("outfit_001", out string why), why);
            Assert.IsEmpty(catalog.Entries);
            Assert.IsFalse(File.Exists(copy), "複製過來的檔刪掉了");
            Assert.IsFalse(File.Exists(copy + ".meta"), ".meta 也一起刪");
            Assert.IsTrue(File.Exists(_source), "原本的檔不動");
            Assert.IsEmpty(OutfitCatalog.Load(_outfits).Entries, "存檔了");

            // 取消採用的號碼不再用（之後存檔、紀錄裡的 id 才不會對到別套衣服）：重新讀檔之後也一樣
            OutfitCatalog reread = OutfitCatalog.Load(_outfits);
            OutfitCatalog.AdoptResult next = reread.Adopt(_source, "再採用一次", Complete(), null, null, Now);
            Assert.AreEqual(OutfitCatalog.AdoptStatus.Adopted, next.Status, next.Message);
            Assert.AreEqual("outfit_002", next.Entry.id, "001 用過了，就算檔案已經刪掉也不再用");
            Assert.IsFalse(reread.Unadopt("outfit_999", out why), "沒有這一筆");
        }

        [Test]
        public void NextId_SkipsNumbersStillOnDisk()
        {
            Directory.CreateDirectory(_outfits);
            File.WriteAllText(Path.Combine(_outfits, "outfit_007.vrm"), "【自動測試】清單裡沒有、但資料夾裡有的檔");
            OutfitCatalog catalog = OutfitCatalog.Load(_outfits);
            Assert.AreEqual("outfit_008", catalog.NextId());
        }

        [Test]
        public void RoundTrip_KeepsEveryField()
        {
            OutfitCatalog catalog = OutfitCatalog.Load(_outfits);
            var license = new OutfitLicenseSummary
            {
                format = "VRM 0.x", title = "標題", version = "1.4", authors = "作者", licenseUrl = "https://example.invalid/license",
                otherLicenseUrl = "", sexualUsage = "NotAllowed",
            };
            license.items.Add(new OutfitLicenseItem { item = "性表現", value = "不允許", level = "Conflict" });
            license.cautions.Add("性表現：不能用在有性表現的內容");
            var model = new OutfitModelSummary
            {
                humanoid = true, heightMeters = 1.612f, meshCount = 3, materialCount = 12, opaqueMaterials = 8, cutoutMaterials = 2, transparentMaterials = 2,
                otherShaderMaterials = 0, triangles = 61234, textureCount = 20, textureMegabytes = 85.5f, customExpressions = 2, springChains = 10, springJoints = 40,
                skirtMaterial = "Bottoms_01",
            };
            model.missingRecommendedBones.Add("左眼");
            model.expressions.Add("happy");
            OutfitChecklist checklist = Complete(OutfitChecklist.UseOther);
            checklist.otherNote = "下雨天";
            catalog.Adopt(_source, "來回", checklist, license, model, Now);

            OutfitEntry a = catalog.Entries[0];
            OutfitEntry b = OutfitCatalog.Load(_outfits).Entries[0];
            Assert.AreEqual(UnityEngine.JsonUtility.ToJson(a), UnityEngine.JsonUtility.ToJson(b), "存了再讀，每個欄位都一樣");
            Assert.AreEqual("下雨天", b.checklist.otherNote);
            Assert.AreEqual("Bottoms_01", b.model.skirtMaterial);
            Assert.AreEqual("Conflict", b.license.items[0].level);

            string json = File.ReadAllText(catalog.FilePath, Encoding.UTF8);
            StringAssert.Contains("\"format\": \"homebound-outfits\"", json);
            StringAssert.Contains("\"version\": 1", json);
            StringAssert.Contains("來回", json, "中文照原樣存（UTF-8），人也看得懂");
        }

        [Test]
        public void NewerVersion_IsReadOnly_AndNotOverwritten()
        {
            Directory.CreateDirectory(_outfits);
            string path = Path.Combine(_outfits, "approved.json");
            string newer = "{\"format\":\"homebound-outfits\",\"version\":99,\"futureField\":true,\"outfits\":[{\"id\":\"outfit_003\",\"file\":\"outfit_003.vrm\",\"displayName\":\"新版的\",\"newThing\":{\"x\":1}}]}";
            File.WriteAllText(path, newer);
            OutfitCatalog catalog = OutfitCatalog.Load(_outfits);
            Assert.IsTrue(catalog.ReadOnly, "比較新的版本：只讀");
            StringAssert.Contains("比較新的版本", catalog.Problem);
            Assert.AreEqual(1, catalog.Entries.Count, "看得懂的欄位照樣讀得到");
            Assert.AreEqual("新版的", catalog.Entries[0].displayName);
            Assert.AreEqual(OutfitCatalog.AdoptStatus.Refused, catalog.Adopt(_source, "不能寫", Complete(), null, null, Now).Status);
            Assert.IsFalse(catalog.Unadopt("outfit_003", out _));
            Assert.AreEqual(newer, File.ReadAllText(path), "檔案沒有被改（新欄位不會弄丟）");
        }

        [Test]
        public void BrokenJson_DoesNotCrash_AndIsNotOverwritten()
        {
            Directory.CreateDirectory(_outfits);
            string path = Path.Combine(_outfits, "approved.json");
            foreach (string broken in new[] { "{ \"format\": \"homebound-outfits\", \"outfits\": [ { \"id\": ", "這不是 JSON", "[1, 2, 3]", "{\"something\":\"else\"}" })
            {
                File.WriteAllText(path, broken);
                OutfitCatalog catalog = null;
                Assert.DoesNotThrow(() => catalog = OutfitCatalog.Load(_outfits), "壞掉的 JSON 不能當掉：" + broken);
                Assert.IsTrue(catalog.ReadOnly, "壞掉的檔只讀：" + broken);
                Assert.IsNotEmpty(catalog.Problem);
                Assert.IsEmpty(catalog.Entries);
                Assert.AreEqual(OutfitCatalog.AdoptStatus.Refused, catalog.Adopt(_source, "不能寫", Complete(), null, null, Now).Status);
                Assert.IsFalse(catalog.Save(out _));
                Assert.AreEqual(broken, File.ReadAllText(path), "工具不會覆寫壞掉的檔：" + broken);
            }
            File.WriteAllText(path, "   ");
            Assert.IsFalse(OutfitCatalog.Load(_outfits).ReadOnly, "空白的檔當作空的清單");
        }

        [Test]
        public void Adopt_RefusesIncompleteChecklist_BadName_OrMissingFile()
        {
            OutfitCatalog catalog = OutfitCatalog.Load(_outfits);
            var partial = new OutfitChecklist { looksAdult = true, notSchoolUniform = true, noNudity = false };
            partial.Set(OutfitChecklist.UseWork, true);
            StringAssert.Contains("沒有裸露", catalog.Adopt(_source, "名稱", partial, null, null, Now).Message);
            var noUse = new OutfitChecklist { looksAdult = true, notSchoolUniform = true, noNudity = true };
            StringAssert.Contains("用在哪裡", catalog.Adopt(_source, "名稱", noUse, null, null, Now).Message);
            Assert.AreEqual(OutfitCatalog.AdoptStatus.Refused, catalog.Adopt(_source, "   ", Complete(), null, null, Now).Status, "名稱不能空白");
            Assert.AreEqual(OutfitCatalog.AdoptStatus.Refused, catalog.Adopt(_source, new string('長', 21), Complete(), null, null, Now).Status, "名稱最多 20 個字");
            Assert.AreEqual(OutfitCatalog.AdoptStatus.Adopted, catalog.Adopt(_source, new string('長', 20), Complete(), null, null, Now).Status, "20 個字可以");
            Assert.AreEqual(OutfitCatalog.AdoptStatus.Refused, catalog.Adopt(Path.Combine(_root, "不存在.vrm"), "名稱", Complete(), null, null, Now).Status);
            Assert.AreEqual(1, catalog.Entries.Count);
        }
    }
}
