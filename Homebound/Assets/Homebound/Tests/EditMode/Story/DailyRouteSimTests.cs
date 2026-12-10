using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Content;

namespace Homebound.Tests.EditMode.StoryLayer
{
    /// <summary>
    /// 【自動測試】第八批 W4-A（日常）用機器人玩家量一次（<see cref="RouteSim"/> 打開 <see cref="RouteSim.World.Daily"/>，流程也打開）：
    /// 日常的小事件加分很小、有每天的上限——<b>只會乾等的機器人不能因為這些小事件就走到戀人</b>（就算它每天都看著她、每次都選第一個選項）。
    /// 真的內容、假資料各跑一次；數字寫到 Homebound/Logs/route-sim-daily-*.txt（回報照這裡抄）。
    /// </summary>
    public class DailyRouteSimTests
    {
        const string LibraryPath = "Assets/Homebound/Content/ContentLibrary.asset";
        const int DefaultSeed = 20261205;

        static RouteSim.World World(bool realContent, bool daily)
        {
            var library = AssetDatabase.LoadAssetAtPath<ContentLibrary>(LibraryPath);
            Assert.IsNotNull(library, $"找不到內容清單 {LibraryPath}");
            StoryCatalog story = realContent ? StoryRealContentBotTests.RealCatalog(out _) : StoryFakeData.Catalog(string.Empty);
            return new RouteSim.World
            {
                Timetable = library.timetable.ToData(),
                HeroineSchedule = library.heroineSchedule.ToData(),
                Events = library.EventDefinitions(),
                ConsentRequests = library.ConsentDefinitions(),
                Route = library.RouteSettings(),
                Story = story,
                Rules = new StoryRules(),
                Flow = true,
                Daily = daily,
            };
        }

        /// <summary>【自動測試】包一個機器人：做法照它，另外每天看著她一會兒（觀察）、要不要請她喝一罐。</summary>
        sealed class DailyBot : RouteSim.Bot
        {
            readonly RouteSim.Bot _inner;
            readonly bool _drinks;

            public DailyBot(RouteSim.Bot inner, bool drinks)
            {
                _inner = inner;
                _drinks = drinks;
            }

            public override string Name => _inner.Name + (_drinks ? "＋每天觀察、請她喝一罐" : "＋每天看著她（觀察）");
            public override int ChooseTopic(RouteSim sim, IReadOnlyList<TopicInfo> offer) => _inner.ChooseTopic(sim, offer);
            public override string ChooseVenue(RouteSim sim, IReadOnlyList<string> options) => _inner.ChooseVenue(sim, options);
            public override bool TalksOnTrain => _inner.TalksOnTrain;
            public override bool MakesCoffee => _inner.MakesCoffee;
            public override bool AsksComeOverBeforeConfessing => _inner.AsksComeOverBeforeConfessing;
            public override string GiftFor(RouteSim sim, string venue) => _inner.GiftFor(sim, venue);
            public override bool AsksTodayOnTrain(RouteSim sim) => _inner.AsksTodayOnTrain(sim);
            public override bool AsksSaturdayOnTrain(RouteSim sim) => _inner.AsksSaturdayOnTrain(sim);
            public override string ChooseSaturdayVenue(RouteSim sim, IReadOnlyList<string> options) => _inner.ChooseSaturdayVenue(sim, options);
            public override List<string> ChooseActivities(RouteSim sim, VenueInfo venue, IReadOnlyList<ActivityInfo> available, int slots) =>
                _inner.ChooseActivities(sim, venue, available, slots);
            public override (int cups, int great) Shift(RouteSim sim) => _inner.Shift(sim);
            public override bool Observes => true;
            public override bool BuysDrinks => _drinks;
        }

        static RouteSim Play(RouteSim.Bot bot, bool real, bool daily, int seed = DefaultSeed) => new RouteSim(World(real, daily), bot, seed).Run();

        static string Row(string name, RouteSim sim)
        {
            RelationshipState her = sim.State.Relationships.Get(CharacterIds.Heroine);
            return $"| {name} | {sim.Ending} | {(sim.LoversWeek == 0 ? "沒有" : $"第 {sim.LoversWeek} 週")} | {CommuteLoopStage(her.stage)} | 熟 {her.familiarity} 好 {her.affection} 信 {her.trust} | " +
                $"{sim.Story.KnownCount}（觀察 {sim.DailyLearnedByObserving}） | {sim.Story.MemoryCount} | 觀察 {sim.DailyObserved}、喝 {sim.DailyDrinks}、很糟 {sim.DailyBadDays}、誤點 {sim.DailyDelayChats}、共傘 {sim.DailyUmbrellas} |";
        }

        static string CommuteLoopStage(RelationshipStage stage)
        {
            string[] names = { "認得臉", "點頭之交", "聊得來", "朋友", "曖昧", "戀人" };
            return names[(int)stage];
        }

        static void Write(string fileName, string text)
        {
            string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Logs", fileName);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, text, Encoding.UTF8);
        }

        [Test]
        public void IdleBot_StillCannotReachLovers_WithTheDailySmallEvents()
        {
            var text = new StringBuilder();
            text.AppendLine("| 機器人 | 結局 | 戀人 | 最後的階段 | 數值 | 知道的事 | 回憶 | 日常 |");
            text.AppendLine("|---|---|---|---|---|---|---|---|");
            foreach (bool real in new[] { true, false })
            {
                string data = real ? "真的內容" : "假資料";
                RouteSim politeBefore = Play(new PoliteBot(), real, daily: false);
                RouteSim polite = Play(new PoliteBot(), real, daily: true);
                RouteSim politeWatching = Play(new DailyBot(new PoliteBot(), drinks: false), real, daily: true);
                RouteSim attentiveBefore = Play(new AttentiveBot(), real, daily: false);
                RouteSim attentive = Play(new DailyBot(new AttentiveBot(), drinks: true), real, daily: true);
                text.AppendLine(Row($"{data}：有禮貌、只會乾等（沒有日常）", politeBefore));
                text.AppendLine(Row($"{data}：有禮貌、只會乾等（有日常）", polite));
                text.AppendLine(Row($"{data}：有禮貌、只會乾等＋每天看著她", politeWatching));
                text.AppendLine(Row($"{data}：用心（沒有日常）", attentiveBefore));
                text.AppendLine(Row($"{data}：用心＋每天觀察、請她喝一罐", attentive));
                Write($"route-sim-daily-{(real ? "real" : "fake")}-polite-watching-{DefaultSeed}.txt", politeWatching.Report + "\n" + politeWatching.Summary());
                Write($"route-sim-daily-{(real ? "real" : "fake")}-attentive-{DefaultSeed}.txt", attentive.Report + "\n" + attentive.Summary());

                foreach (RouteSim idle in new[] { polite, politeWatching })
                {
                    Assert.AreNotEqual(Ending.Good, idle.Ending, $"{data}：只會乾等的機器人不能因為日常的小事件就走到戀人：\n" + idle.Summary());
                    Assert.AreEqual(0, idle.LoversWeek, $"{data}：{idle.Player.Name} 沒有成為戀人");
                }
                // 用心的機器人什麼時候成為戀人是規則核心的平衡（不在這裡檢查）；這裡只確定日常沒有讓它走得比乾等的慢
                Assert.GreaterOrEqual((int)attentive.State.Relationships.StageOf(CharacterIds.Heroine), (int)politeWatching.State.Relationships.StageOf(CharacterIds.Heroine),
                    $"{data}：用心的機器人走得至少和乾等的一樣遠");
                Assert.Greater(polite.DailyBadDays + polite.DailyDelayChats, 0, $"{data}：日常的小事件真的有發生");
                if (real)
                {
                    Assert.Greater(politeWatching.DailyLearnedByObserving, 0, "真的內容有可以觀察的事：每天看著她會知道一些");
                    Assert.Greater(attentive.DailyDrinks, 0, "用心的機器人會請她喝");
                    Assert.Greater(attentive.DailyUmbrellas, 0, "下雨的日子共撐過一把傘");
                }
            }
            Write("route-sim-daily.txt", text.ToString());
            Debug.Log("[第八批 W4-A] 日常和機器人玩家：\n" + text);
        }
    }
}
