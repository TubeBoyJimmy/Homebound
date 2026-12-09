using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using Homebound.Core;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Content;
using Homebound.Runtime.Events;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 內容清單和對話腳本的檢查（像編譯器的警告）：資料要合格、腳本用到的同意請求要存在、表情名稱不能打錯、
    /// 每個事件都有事件腳本、對話專案編譯成功。你改了 .yarn 或定義檔之後，跑 EditMode 測試就會知道有沒有寫錯。
    /// </summary>
    public class M4ContentTests
    {
        const string LibraryPath = "Assets/Homebound/Content/ContentLibrary.asset";
        const string DialogueFolder = "Assets/Homebound/Dialogue";

        static ContentLibrary Library()
        {
            var library = AssetDatabase.LoadAssetAtPath<ContentLibrary>(LibraryPath);
            Assert.IsNotNull(library, $"找不到內容清單 {LibraryPath}");
            return library;
        }

        static string[] YarnFiles() => Directory.GetFiles(DialogueFolder, "*.yarn", SearchOption.AllDirectories);

        [Test]
        public void ConsentRequests_AreAllValid_IncludingR6()
        {
            ContentLibrary library = Library();
            Assert.IsTrue(library.consentRequests.All(a => a != null), "清單裡有空的同意請求");
            CollectionAssert.IsEmpty(ConsentCatalog.Validate(library.ConsentDefinitions()));
        }

        [Test]
        public void Events_AreAllValid_AndEachHasAnEventScript()
        {
            ContentLibrary library = Library();
            CollectionAssert.IsEmpty(EventDirector.Validate(library.EventDefinitions()));
            foreach (EventDefinition e in library.EventDefinitions())
                Assert.IsTrue(EventRunner.HasScript(e.id), $"事件 {e.id} 沒有事件腳本（EventRunner 的清單）");
        }

        [Test]
        public void GameState_AcceptsTheContent()
        {
            ContentLibrary library = Library();
            Assert.DoesNotThrow(() => new GameState(1, library.EventDefinitions(), library.ConsentDefinitions()));
        }

        [Test]
        public void DialogueProject_Compiles_AndHasTheEventStartNodes()
        {
            ContentLibrary library = Library();
            Assert.IsNotNull(library.dialogue, "內容清單沒有指定對話專案");
            // 編譯失敗時專案裡沒有任何節點（看 Console 的 Yarn 錯誤）
            CollectionAssert.IsSubsetOf(new[]
                {
                    E1DroppedBadge.StartNode, E2GiveUpSeat.StartNode,
                    E10PlatformMeet.Node, E4OvertimeMeet.Node, E8ExchangeContacts.Node,
                    E11AfterWorkInvite.Node, E12CafeDate.Node, E9Farewell.Node, E13Visit.Node,
                }, library.dialogue.NodeNames,
                "對話專案沒有編譯成功，或少了事件的開始節點");
        }

        [Test]
        public void Scripts_OnlyUseConsentRequestsThatExist()
        {
            var catalog = new ConsentCatalog(Library().ConsentDefinitions());
            var used = new Regex(@"<<\s*(?:ask|offer)\s+""([^""]+)""|can_ask\(\s*""([^""]+)""\s*\)");
            int checkedCount = 0;
            foreach (string file in YarnFiles())
            {
                foreach (Match m in used.Matches(File.ReadAllText(file)))
                {
                    string id = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                    Assert.IsTrue(catalog.TryGet(id, out _), $"{Path.GetFileName(file)} 用到不存在的同意請求「{id}」");
                    checkedCount++;
                }
            }
            Assert.Greater(checkedCount, 0, "應該至少檢查到一個同意請求");
        }

        [Test]
        public void Scripts_OnlyUseExpressionsThatExist()
        {
            var face = new Regex(@"<<\s*face\s+(\w+)\s*>>");
            foreach (string file in YarnFiles())
                foreach (Match m in face.Matches(File.ReadAllText(file)))
                    Assert.IsTrue(Enum.TryParse(m.Groups[1].Value, true, out FaceExpression _),
                        $"{Path.GetFileName(file)} 的表情名稱打錯了：{m.Groups[1].Value}");
        }
    }
}
