using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using Homebound.Runtime.Content;
using Homebound.Runtime.Events;

namespace Homebound.Tests.EditMode.StoryLayer
{
    /// <summary>
    /// 第八批的台詞那一邊：話題的選單、約會的活動、車上聊天的節點都在對話專案裡；現有的事件只多了叫出選單的那一行；
    /// 測試用的假節點都是 Fixture_ 開頭；台詞裡稱呼對方是「你」。
    /// </summary>
    public class StoryYarnTests
    {
        const string Folder = "Assets/Homebound/Dialogue/";

        static string Yarn(string file) => File.ReadAllText(Folder + file);

        /// <summary>台詞檔裡註解以外的行。</summary>
        static string Script(string file) => string.Join("\n", Yarn(file).Split('\n').Where(l => !l.TrimStart().StartsWith("//")));

        [Test]
        public void MenuNodes_AreInTheDialogueProject()
        {
            var library = AssetDatabase.LoadAssetAtPath<ContentLibrary>("Assets/Homebound/Content/ContentLibrary.asset");
            string[] nodes = library.dialogue.NodeNames;
            foreach (string node in new[] { "TopicMenu", "TopicRound", "DateActivity", TrainChat.Node })
                CollectionAssert.Contains(nodes, node, $"對話專案裡要有 {node}");
            CollectionAssert.Contains(nodes, "Fixture_Act_cafe_order_for_her", "PlayMode 測試用的假節點也在（Dialogue/Fixture_Story.yarn）");
        }

        [Test]
        public void TopicMenu_JumpsToTheChosenNode_AndComesBack()
        {
            string menus = Yarn("StoryMenus.yarn");
            StringAssert.Contains("<<detour {picked_node()}>>", menus, "跳到名字存在函式裡的節點，走完回來（Yarn Spinner 3 的 detour）");
            StringAssert.Contains("<<detour {callback_node()}>>", menus);
            StringAssert.Contains("<<detour TopicRound>>", menus);
            StringAssert.Contains("-> 只是隨便聊聊。", menus);
            int topics = menus.IndexOf("-> {topic_prompt(1)}"), smallTalk = menus.IndexOf("-> 只是隨便聊聊。");
            Assert.Less(topics, smallTalk, "話題在前面，「只是隨便聊聊」在最後");
        }

        [Test]
        public void ExistingEvents_OnlyGainTheOneLineThatOpensTheMenu()
        {
            Assert.AreEqual(2, Regex.Matches(Script("E10_PlatformMeet.yarn"), "<<detour TopicMenu>>").Count, "E10：聊得來、曖昧以後聊幾句的地方");
            Assert.AreEqual(2, Regex.Matches(Script("E4_OvertimeMeet.yarn"), "<<detour TopicMenu>>").Count, "E4：同上");
            string cafe = Script("E12_CafeDate.yarn");
            StringAssert.Contains("<<detour DateActivity>>", cafe, "咖啡廳先做「幫她點」");
            StringAssert.Contains("<<detour TopicMenu>>", cafe);
            foreach (string file in new[] { "E15_ParkDate.yarn", "E16_AquariumDate.yarn", "E17_RestaurantDate.yarn", "E18_CinemaDate.yarn" })
                Assert.AreEqual(1, Regex.Matches(Script(file), "<<detour TopicMenu>>").Count, file);
            StringAssert.Contains("confess_missing()", Yarn("E9_Farewell.yarn"), "告白還不能開口時，道別時你心裡的那一句話");
            StringAssert.Contains("short_places()", Yarn("E11_AfterWorkInvite.yarn"), "錢不夠的去處說一句差多少");
        }

        [Test]
        public void FixtureNodes_AreAllPrefixed_AndMarkedAsTests()
        {
            string fixture = Yarn("Fixture_Story.yarn");
            foreach (Match title in Regex.Matches(fixture, @"^title:\s*(\S+)", RegexOptions.Multiline))
                StringAssert.StartsWith("Fixture_", title.Groups[1].Value, "測試用的假節點一律用 Fixture_ 開頭");
            foreach (string line in fixture.Split('\n').Where(l => l.TrimStart().StartsWith("她:") || l.TrimStart().StartsWith("->")))
                StringAssert.Contains("【自動測試】", line, "假台詞標上【自動測試】");
        }

        [Test]
        public void NewLines_CallYouYou_AndHaveNoAlcohol()
        {
            foreach (string file in new[] { "StoryMenus.yarn", "Fixture_Story.yarn", "E9_Farewell.yarn", "E11_AfterWorkInvite.yarn" })
            {
                string text = Yarn(file);
                Assert.IsFalse(text.Contains("妳"), $"{file}：稱呼對方一律寫「你」");
                foreach (string line in text.Split('\n').Where(l => !l.TrimStart().StartsWith("//")))
                    Assert.IsFalse(line.Contains("酒"), $"{file}：沒有酒（R8）：{line}");
            }
        }
    }
}
