using System;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using Homebound.Runtime.DevMode;
using Homebound.Runtime.Settings;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 開發者模式的選檔：載入前的檔案檢查（<see cref="VrmFileProbe"/>：不存在、空的、太大、不是 VRM、不完整、壞掉的都只回一句說明）、
    /// 檔案瀏覽器（<see cref="VrmFileBrowser"/>：中文、日文的名稱、排序、篩選、上一層、貼上的路徑）、
    /// 工具自己的設定檔（<see cref="DevModePrefs"/>：最近的五個資料夾，用暫存檔，不碰 persistentDataPath）。
    /// </summary>
    public class DevModeFileTests
    {
        string _root;
        bool _testModeBefore;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "hb-devmode-files-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
            _testModeBefore = GameSettings.TestMode;
        }

        [TearDown]
        public void TearDown()
        {
            DevModePrefs.PathOverride = null;
            GameSettings.TestMode = _testModeBefore;
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }

        /// <summary>做一個最小的 GLB（glTF 二進位）：檔頭 + JSON 區塊（沒有 BIN）。declared：檔頭寫的總長度（測截斷用）。</summary>
        static byte[] Glb(string json, uint? declared = null, uint chunkType = 0x4E4F534A)
        {
            byte[] j = Encoding.UTF8.GetBytes(json);
            int pad = (4 - j.Length % 4) % 4;
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                uint total = (uint)(12 + 8 + j.Length + pad);
                w.Write(0x46546C67u);
                w.Write(2u);
                w.Write(declared ?? total);
                w.Write((uint)(j.Length + pad));
                w.Write(chunkType);
                w.Write(j);
                for (int i = 0; i < pad; i++) w.Write((byte)' ');
                w.Flush();
                return ms.ToArray();
            }
        }

        string Write(string name, byte[] bytes)
        {
            string path = Path.Combine(_root, name);
            File.WriteAllBytes(path, bytes);
            return path;
        }

        // ================================================================ 檔案檢查

        [Test]
        public void Probe_GivesOneSentence_ForEveryKindOfBadFile()
        {
            const long limit = 1024 * 1024;
            var cases = new (string what, VrmFileProbe.Result result, VrmFileProbe.Kind kind)[]
            {
                ("不存在", VrmFileProbe.Check(Path.Combine(_root, "不存在.vrm"), limit), VrmFileProbe.Kind.Missing),
                ("沒有選", VrmFileProbe.Check("", limit), VrmFileProbe.Kind.Missing),
                ("不是 .vrm", VrmFileProbe.Check(Write("模型.glb", Glb("{\"extensionsUsed\":[\"VRMC_vrm\"]}")), limit), VrmFileProbe.Kind.WrongExtension),
                ("空的", VrmFileProbe.Check(Write("空的.vrm", new byte[0]), limit), VrmFileProbe.Kind.Empty),
                ("太大", VrmFileProbe.Check(Write("太大.vrm", new byte[limit + 1]), limit), VrmFileProbe.Kind.TooLarge),
                ("文字檔改副檔名", VrmFileProbe.Check(Write("其實是文字.vrm", Encoding.UTF8.GetBytes("這不是模型，只是一段文字。")), limit), VrmFileProbe.Kind.NotGlb),
                ("下載到一半", VrmFileProbe.Check(Write("一半.vrm", Glb("{\"extensionsUsed\":[\"VRMC_vrm\"]}", declared: 999999)), limit), VrmFileProbe.Kind.Truncated),
                ("第一塊不是 JSON", VrmFileProbe.Check(Write("錯的區塊.vrm", Glb("{}", chunkType: 0x004E4942)), limit), VrmFileProbe.Kind.Corrupt),
                ("一般的 glTF", VrmFileProbe.Check(Write("一般的.vrm", Glb("{\"asset\":{\"version\":\"2.0\"},\"extensionsUsed\":[\"KHR_materials_unlit\"]}")), limit), VrmFileProbe.Kind.NotVrm),
            };
            foreach ((string what, VrmFileProbe.Result result, VrmFileProbe.Kind kind) in cases)
            {
                Assert.AreEqual(kind, result.Kind, what);
                Assert.IsFalse(result.Ok, what);
                Assert.IsFalse(string.IsNullOrWhiteSpace(result.Message), what + "：要有一句說明");
                Assert.IsFalse(result.Message.Contains("\n"), what + "：只有一句（一行）");
            }
            StringAssert.Contains("上限 1 MB", cases[4].result.Message, "太大：說明裡有上限");
            Assert.AreEqual(200L * 1024 * 1024, DevModeSpec.MaxModelBytes, "說明書的例子：超過 200 MB 不載入");
        }

        [Test]
        public void Probe_RecognisesVrm1AndVrm0()
        {
            VrmFileProbe.Result v1 = VrmFileProbe.Check(Write("一點零.vrm", Glb("{\"asset\":{\"version\":\"2.0\"},\"extensionsUsed\":[\"VRMC_vrm\",\"VRMC_springBone\"]}")), 1 << 20);
            Assert.IsTrue(v1.Ok, v1.Message);
            Assert.AreEqual("VRM 1.0", v1.VrmVersion);
            VrmFileProbe.Result v0 = VrmFileProbe.Check(Write("零點.vrm", Glb("{\"extensionsUsed\":[\"KHR_materials_unlit\",\"VRM\"],\"extensions\":{\"VRM\":{}}}")), 1 << 20);
            Assert.IsTrue(v0.Ok, v0.Message);
            Assert.AreEqual("VRM 0.x", v0.VrmVersion);
            Assert.AreEqual("VRM 0.x", VrmFileProbe.DetectVrmVersion("{\"extensions\":{\"VRM\" : {\"meta\":{}}}}"), "沒有 extensionsUsed 時看擴充本身");
            Assert.IsNull(VrmFileProbe.DetectVrmVersion("{\"nodes\":[{\"name\":\"VRM\"}]}"), "節點剛好叫 VRM 不算");
        }

        [Test]
        public void Probe_RealPassengerModels_AreVrm()
        {
            string folder = Path.Combine(Application.streamingAssetsPath, "Characters", "Passengers");
            string[] files = Directory.Exists(folder) ? Directory.GetFiles(folder, "*.vrm") : new string[0];
            if (files.Length == 0) Assert.Inconclusive("這台電腦沒有乘客的模型檔（不進版本控制），這個測試沒有執行");
            foreach (string f in files)
            {
                VrmFileProbe.Result r = VrmFileProbe.Check(f, DevModeSpec.MaxModelBytes);
                Assert.IsTrue(r.Ok, Path.GetFileName(f) + "：" + r.Message);
                StringAssert.StartsWith("VRM", r.VrmVersion);
            }
        }

        // ================================================================ 檔案瀏覽器

        [Test]
        public void Browser_ListsFoldersAndVrmFiles_WithChineseAndJapaneseNames()
        {
            Directory.CreateDirectory(Path.Combine(_root, "通勤服"));
            Directory.CreateDirectory(Path.Combine(_root, "ワンピース"));
            Directory.CreateDirectory(Path.Combine(_root, "A 資料夾"));
            string hidden = Path.Combine(_root, "藏起來的");
            Directory.CreateDirectory(hidden);
            File.SetAttributes(hidden, FileAttributes.Hidden | FileAttributes.Directory);
            string older = Write("a 舊的.vrm", new byte[10]);
            string newer = Write("秋の服.vrm", new byte[2000]);
            string upper = Write("米色風衣.VRM", new byte[300]);
            Write("說明.txt", new byte[5]);
            Write("不是.vrmx", new byte[5]);
            File.SetLastWriteTime(older, new DateTime(2025, 1, 1));
            File.SetLastWriteTime(newer, new DateTime(2026, 12, 1));
            File.SetLastWriteTime(upper, new DateTime(2026, 6, 1));

            var browser = new VrmFileBrowser();
            Assert.IsTrue(browser.Navigate(_root), browser.Message);
            string[] names = browser.Entries.Select(e => e.Name).ToArray();
            // 名稱照字碼排（不分大小寫）：A < ワ < 通；a < 秋 < 米
            CollectionAssert.AreEqual(new[] { "A 資料夾", "ワンピース", "通勤服", "a 舊的.vrm", "秋の服.vrm", "米色風衣.VRM" }, names,
                "資料夾在前、檔案在後；隱藏的資料夾、不是 .vrm 的檔不列；副檔名大寫的 .VRM 也列");
            Assert.IsTrue(browser.Entries.Take(3).All(e => e.IsFolder));
            Assert.IsFalse(names.Contains("藏起來的"));
            Assert.IsFalse(names.Contains("說明.txt"));
            Assert.IsFalse(names.Contains("不是.vrmx"));
            Assert.AreEqual(3, browser.VrmCount);
            VrmFileBrowser.Entry autumn = browser.Entries.First(e => e.Name == "秋の服.vrm");
            Assert.AreEqual(2000, autumn.Size);
            Assert.AreEqual(newer, autumn.FullPath, "日文的檔名照原樣");

            browser.Sort = VrmFileBrowser.SortMode.Date;
            CollectionAssert.AreEqual(new[] { "秋の服.vrm", "米色風衣.VRM", "a 舊的.vrm" }, browser.Entries.Where(e => !e.IsFolder).Select(e => e.Name).ToArray(), "照日期：新的在前");
            browser.Descending = false;
            Assert.AreEqual("a 舊的.vrm", browser.Entries.First(e => !e.IsFolder).Name, "照日期：舊的在前");
            browser.Sort = VrmFileBrowser.SortMode.Name;
            browser.Descending = true;
            Assert.AreEqual("米色風衣.VRM", browser.Entries.First(e => !e.IsFolder).Name, "照名稱倒過來");
            Assert.IsTrue(browser.Entries.First().IsFolder, "資料夾一律在前");

            browser.Filter = "秋";
            CollectionAssert.AreEqual(new[] { "秋の服.vrm" }, browser.Entries.Select(e => e.Name).ToArray(), "打字篩選");
            browser.Filter = "通勤";
            CollectionAssert.AreEqual(new[] { "通勤服" }, browser.Entries.Select(e => e.Name).ToArray(), "資料夾也篩選");
            browser.Filter = "";
            Assert.AreEqual(6, browser.Entries.Count);
        }

        [Test]
        public void Browser_UpTypedPathsAndUnreadableFolders()
        {
            string sub = Path.Combine(_root, "子資料夾");
            Directory.CreateDirectory(sub);
            string model = Write(Path.Combine("子資料夾", "通勤 01.vrm"), new byte[8]);
            Write("說明.txt", new byte[5]);

            var browser = new VrmFileBrowser();
            Assert.IsTrue(browser.Navigate(sub));
            Assert.IsTrue(browser.GoUp());
            Assert.AreEqual(Path.GetFullPath(_root), browser.CurrentFolder, "上一層");

            Assert.AreEqual(Path.GetFullPath(model), browser.Open("\"" + model + "\""), "貼上（含引號的）檔案路徑：回傳要載入的檔");
            Assert.AreEqual(Path.GetFullPath(sub), browser.CurrentFolder, "並換到它所在的資料夾");
            Assert.IsNull(browser.Open("  " + _root + "  "), "資料夾：換過去，沒有要載入的檔");
            Assert.AreEqual(Path.GetFullPath(_root), browser.CurrentFolder);
            Assert.IsNull(browser.Open(Path.Combine(_root, "說明.txt")));
            StringAssert.Contains(".vrm", browser.Message, "不是 .vrm 的檔：一句說明");
            Assert.IsNull(browser.Open(Path.Combine(_root, "不存在", "x.vrm")));
            StringAssert.Contains("找不到", browser.Message);
            Assert.IsNull(browser.Open(""));
            Assert.IsNotEmpty(browser.Message);

            Assert.IsFalse(browser.Navigate(Path.Combine(_root, "不存在的資料夾")), "讀不到的資料夾");
            Assert.AreEqual(Path.GetFullPath(_root), browser.CurrentFolder, "停在原本的資料夾");
            Assert.IsNotEmpty(browser.Message);

            // 磁碟機的根目錄再上一層：列出磁碟機
            browser.Navigate(Path.GetPathRoot(_root));
            Assert.IsTrue(browser.GoUp());
            Assert.IsTrue(browser.AtComputer);
            Assert.IsTrue(browser.Entries.Count > 0 && browser.Entries.All(e => e.IsDrive));
        }

        // ================================================================ 工具自己的設定檔

        [Test]
        public void Prefs_RemembersFiveRecentFolders_InItsOwnFile()
        {
            string file = Path.Combine(_root, "設定", "devmode_model_viewer.json");
            DevModePrefs.PathOverride = file;
            for (int i = 1; i <= 6; i++) DevModePrefs.AddRecentFolder(Path.Combine(_root, "資料夾" + i));
            Assert.AreEqual(5, DevModePrefs.RecentFolders.Count, "最多五個");
            Assert.AreEqual(Path.Combine(_root, "資料夾6"), DevModePrefs.RecentFolders[0], "最新的在前");
            DevModePrefs.AddRecentFolder(Path.Combine(_root, "資料夾3").ToUpperInvariant());
            Assert.AreEqual(5, DevModePrefs.RecentFolders.Count, "同一個資料夾（不分大小寫）不重複");
            Assert.IsTrue(File.Exists(file), "存在工具自己的檔");
            DevModePrefs.Reload();
            Assert.AreEqual(5, DevModePrefs.RecentFolders.Count, "重新讀之後還在");
            StringAssert.EndsWith("資料夾3", DevModePrefs.RecentFolders[0], "用過的移到最前面");

            File.WriteAllText(file, "{ 壞掉的");
            DevModePrefs.Reload();
            Assert.AreEqual(0, DevModePrefs.RecentFolders.Count, "壞掉的檔當作空的，不會當掉");
            Assert.IsNotEmpty(DevModePrefs.LastProblem);
        }

        [Test]
        public void Prefs_InTestModeWithoutOverride_DoNotUseAFile()
        {
            GameSettings.TestMode = true;
            DevModePrefs.PathOverride = null;
            Assert.IsFalse(DevModePrefs.UsesFile, "測試模式：不讀寫真正的設定檔（只在記憶體裡）");
            DevModePrefs.PathOverride = Path.Combine(_root, "暫存.json");
            Assert.IsTrue(DevModePrefs.UsesFile, "指定了暫存檔就用它");
        }
    }
}
