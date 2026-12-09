using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Content;
using Homebound.Runtime.Events;
using Homebound.Runtime.Locations;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// M5 內容清單的檢查：每個地點定義檔都合格（R17、R18）、id 不重複、prefab 有 LocationRoot 和建造器、
    /// 營運中的車廂一定有乘客系統（R18：不會有空車）、乘客模型是可以讀取的人形模型。
    /// 你之後加地點時，跑 EditMode 測試就會知道定義檔有沒有填錯。
    /// </summary>
    public class M5ContentTests
    {
        const string LibraryPath = "Assets/Homebound/Content/ContentLibrary.asset";

        static ContentLibrary Library()
        {
            var library = AssetDatabase.LoadAssetAtPath<ContentLibrary>(LibraryPath);
            Assert.IsNotNull(library, $"找不到內容清單 {LibraryPath}");
            return library;
        }

        /// <summary>事件 → 它的對話開始節點（只有對話的事件和 E1、E2）。</summary>
        static readonly Dictionary<string, string> StartNodes = new Dictionary<string, string>
        {
            { E1DroppedBadge.EventId, E1DroppedBadge.StartNode },
            { E2GiveUpSeat.EventId, E2GiveUpSeat.StartNode },
            { E10PlatformMeet.EventId, E10PlatformMeet.Node },
            { E4OvertimeMeet.EventId, E4OvertimeMeet.Node },
            { E8ExchangeContacts.EventId, E8ExchangeContacts.Node },
            { E11AfterWorkInvite.EventId, E11AfterWorkInvite.Node },
            { E12CafeDate.EventId, E12CafeDate.Node },
            { E9Farewell.EventId, E9Farewell.Node },
            { E13Visit.EventId, E13Visit.Node },
        };

        /// <summary>有這個節點的 .yarn 檔內容；找不到時是空字串。</summary>
        static string YarnWithNode(string node)
        {
            foreach (string file in Directory.GetFiles("Assets/Homebound/Dialogue", "*.yarn", SearchOption.AllDirectories))
            {
                string text = File.ReadAllText(file);
                if (System.Text.RegularExpressions.Regex.IsMatch(text, $@"^title:\s*{node}\s*$", System.Text.RegularExpressions.RegexOptions.Multiline))
                    return text;
            }
            return string.Empty;
        }

        /// <summary>這個事件的對話（開始節點所在的 .yarn 檔）會不會問到這個請求。</summary>
        static bool Asks(EventDefinition e, ConsentRequestDefinition r)
        {
            return StartNodes.TryGetValue(e.id, out string node) && YarnWithNode(node).Contains($"\"{r.id}\"");
        }

        /// <summary>
        /// 直接的路：有一個「通勤時自動發生、不限時段、可以重複發生」的事件會問到這個請求，那個事件在可以開口的階段會出現，
        /// 而且事件出現的門檻不低於她答應需要的數值（不然事件出現了卻只能被拒絕）。
        /// </summary>
        static List<string> AskedOnAnyTrain(ConsentRequestDefinition r, List<EventDefinition> events)
        {
            return events.Where(e =>
                    CommuteLoop.IsAutoEvent(e.id) && e.periods.Count == 0 && !e.oncePerSave
                    && e.minimumStage <= r.askMinimumStage && r.askMinimumStage <= e.maximumStage
                    && e.minimumAffection >= r.minimumAffection && e.minimumTrust >= r.minimumTrust
                    && Asks(e, r))
                .Select(e => e.id).ToList();
        }

        /// <summary>
        /// 兩步的路（M5 第四批，例如告白）：先有一個可以重複的邀約（不是里程碑、有同行的目的地、在這個階段問得出口，而且它自己走得到「直接的路」），
        /// 她答應之後，通勤流程在那個目的地開始的事件（<see cref="CommuteLoop.EventsAfterCompanion"/>）裡問到這個請求。
        /// 這條路上她可以說「還不到時候」（請求的門檻可以比事件高）：因為邀約可以一直重複，數值夠了再問就好，不會卡住。
        /// </summary>
        static List<string> AskedAfterARepeatableInvite(ConsentRequestDefinition r, List<EventDefinition> events, List<ConsentRequestDefinition> requests)
        {
            var ways = new List<string>();
            foreach (ConsentRequestDefinition invite in requests)
            {
                if (invite.isMilestone || string.IsNullOrEmpty(invite.companionDestination)) continue;
                if (invite.askMinimumStage > r.askMinimumStage || invite.minimumStage > r.askMinimumStage) continue;
                List<string> inviteWays = AskedOnAnyTrain(invite, events);
                if (inviteWays.Count == 0) continue;
                foreach (string eventId in CommuteLoop.EventsAfterCompanion(invite.companionDestination))
                {
                    EventDefinition e = events.FirstOrDefault(x => x.id == eventId);
                    if (e == null || e.oncePerSave || e.periods.Count > 0 || e.cooldownDays > 0) continue;
                    if (e.minimumStage > r.askMinimumStage || r.askMinimumStage > e.maximumStage) continue;
                    if (Asks(e, r)) ways.Add($"{inviteWays[0]}（{invite.id}）→ {e.id}");
                }
            }
            return ways;
        }

        /// <summary>
        /// 關係的階梯走得通：每個里程碑請求（打招呼、聊開、交換聯絡方式、第一次約會、告白）都走得到——
        /// 直接的路（<see cref="AskedOnAnyTrain"/>），或兩步的路（<see cref="AskedAfterARepeatableInvite"/>）。
        /// 只搭準時班次、或某一次被拒絕的玩家，也走得到每一階（E1 整份存檔只發生一次，所以不算）。
        /// </summary>
        [Test]
        public void Ladder_EveryMilestoneIsReachable_OnAnyTrain()
        {
            ContentLibrary library = Library();
            List<EventDefinition> events = library.EventDefinitions();
            List<ConsentRequestDefinition> requests = library.ConsentDefinitions();
            List<ConsentRequestDefinition> milestones = requests.Where(r => r.isMilestone).ToList();
            Assert.Greater(milestones.Count, 0);
            foreach (ConsentRequestDefinition r in milestones)
            {
                List<string> ways = AskedOnAnyTrain(r, events);
                if (ways.Count == 0) ways = AskedAfterARepeatableInvite(r, events, requests);
                Assert.IsNotEmpty(ways, $"里程碑 {r.id}（{r.askMinimumStage} → {r.milestoneStage}）沒有不限時段、可以重複的路走得到");
            }
            // 每一階都要有里程碑：0 → 5 一階都不能少
            for (int stage = 1; stage <= (int)RelationshipStage.Lovers; stage++)
                Assert.IsTrue(milestones.Any(r => (int)r.milestoneStage == stage), $"沒有通往「{(RelationshipStage)stage}」的里程碑");
        }

        /// <summary>
        /// 告白走的是兩步的路（先約會、再在道別時問），而且曖昧之後一定有一個可以重複的邀約：
        /// 第一次約會是里程碑，走過就不能再問；沒有另一個可以重複的邀約，告白被說「還不到時候」的人就再也約不到她。
        /// </summary>
        [Test]
        public void Confession_IsReachedThroughARepeatableDate()
        {
            ContentLibrary library = Library();
            List<EventDefinition> events = library.EventDefinitions();
            List<ConsentRequestDefinition> requests = library.ConsentDefinitions();
            ConsentRequestDefinition confess = requests.Single(r => r.id == "confess");
            Assert.IsEmpty(AskedOnAnyTrain(confess, events), "告白不在通勤時自動問");
            List<string> ways = AskedAfterARepeatableInvite(confess, events, requests);
            Assert.IsNotEmpty(ways);
            Assert.IsTrue(ways.Any(w => w.Contains("go_out")), "曖昧之後要用可以重複的邀約（go_out）走到告白：" + string.Join("；", ways));
            ConsentRequestDefinition firstDate = requests.Single(r => r.id == "first_date");
            Assert.IsTrue(firstDate.isMilestone, "第一次約會是里程碑，所以不能拿它當「可以重複的邀約」");
        }

        /// <summary>
        /// 同行的目的地都是內容清單裡的地點。通勤流程認得的目的地（咖啡廳、他的住處）：到了那裡要開始的事件都在、她要在場、
        /// 不會在車上自動發生；Private 的目的地，那些事件只能在那個 Private 地點發生（R17）。
        /// 通勤流程不認得的目的地不算錯：你的內容層可以用自己的同意請求把她帶到自己的地點（DESIGN.md §3.2），到了那裡要做什麼由你的內容層決定。
        /// </summary>
        [Test]
        public void CompanionDestinations_AreRealLocations_WithEvents()
        {
            ContentLibrary library = Library();
            List<EventDefinition> events = library.EventDefinitions();
            List<ConsentRequestDefinition> companions = library.ConsentDefinitions().Where(r => !string.IsNullOrEmpty(r.companionDestination)).ToList();
            Assert.Greater(companions.Count, 0);
            foreach (ConsentRequestDefinition r in companions)
            {
                LocationDefinition location = library.FindLocation(r.companionDestination);
                Assert.IsNotNull(location, $"{r.id} 的同行目的地 {r.companionDestination} 不在內容清單裡");
                IReadOnlyList<string> after = CommuteLoop.EventsAfterCompanion(r.companionDestination);
                if (r.companionDestination == CommuteLoop.CafeId || r.companionDestination == CommuteLoop.RoomId)
                    Assert.IsNotEmpty(after, $"通勤流程應該認得 {r.companionDestination}");
                foreach (string eventId in after)
                {
                    EventDefinition e = events.FirstOrDefault(x => x.id == eventId);
                    Assert.IsNotNull(e, $"內容清單裡沒有事件 {eventId}");
                    Assert.IsTrue(e.requiresCharacterPresent, $"{eventId}：她要在場");
                    Assert.IsFalse(CommuteLoop.IsAutoEvent(eventId), $"{eventId} 只由通勤流程在她答應之後開始，不能在車上自動發生");
                }
                // Private 的目的地：到了那裡的事件只能在 Private 地點發生（R17）
                if (location != null && location.privacy == LocationPrivacy.Private)
                    foreach (string eventId in after)
                    {
                        EventDefinition e = events.First(x => x.id == eventId);
                        Assert.AreEqual(PrivacyRequirement.PrivateOnly, e.requiredPrivacy, $"{eventId}");
                        CollectionAssert.AreEqual(new[] { r.companionDestination }, e.locationIds, $"{eventId} 只在 {r.companionDestination} 發生");
                    }
            }
        }

        /// <summary>路線的設定合格；她的慣用班次都在班表裡（85% 是 2026-12-09 模擬訂的）。</summary>
        [Test]
        public void RouteSettings_AndUsualDepartures_AreValid()
        {
            ContentLibrary library = Library();
            CollectionAssert.IsEmpty(library.RouteSettings().Validate());
            var timetable = new Timetable(library.timetable.ToData());
            CommuteScheduleData data = library.heroineSchedule.ToData();
            Assert.DoesNotThrow(() => new CommuteSchedule(data, timetable));
            Assert.AreEqual(85, data.usualPercent);
            foreach (WeekdayPlan plan in data.plans)
                foreach (PeriodWeight p in plan.periods)
                    Assert.IsFalse(string.IsNullOrEmpty(p.usualDepartureId), $"{plan.weekday} {p.period} 沒有慣用班次");
        }

        [Test]
        public void Locations_AreAllValid_WithUniqueIds()
        {
            List<LocationDefinition> locations = Library().locations;
            Assert.IsTrue(locations.All(l => l != null), "內容清單裡有空的地點");
            foreach (LocationDefinition location in locations)
            {
                CollectionAssert.IsEmpty(location.Validate(), $"地點 {location.id} 的定義檔不合格");
                Assert.IsNotNull(location.prefab.GetComponent<LocationBuilder>(), $"地點 {location.id} 的 prefab 沒有建造器");
            }
            var duplicates = locations.GroupBy(l => l.id).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            CollectionAssert.IsEmpty(duplicates, "地點 id 重複");
        }

        [Test]
        public void TrainCar_IsPublic_WithPassengers_R18()
        {
            LocationDefinition car = Library().FindLocation("train_car");
            Assert.IsNotNull(car, "內容清單要有營運中的車廂（train_car）");
            Assert.AreEqual(LocationPrivacy.Public, car.privacy);
            Assert.IsTrue(car.hasPassengers, "營運中的列車不會有「空車」狀態（R18）");
            Assert.IsNotNull(car.prefab.GetComponent<TrainCarLocation>());
        }

        [Test]
        public void PassengerModel_IsAReadableHumanoid()
        {
            GameObject model = Library().passengerModel;
            Assert.IsNotNull(model, "內容清單要指定乘客模型");
            var animator = model.GetComponent<Animator>();
            Assert.IsNotNull(animator, "乘客模型的根物件要有 Animator");
            Assert.IsNotNull(animator.avatar);
            Assert.IsTrue(animator.avatar.isHuman, "乘客模型要是人形骨架，才能共用女主角的動畫");
            var renderer = model.GetComponentInChildren<SkinnedMeshRenderer>();
            Assert.IsNotNull(renderer, "乘客模型要有蒙皮網格");
            Assert.IsTrue(renderer.sharedMesh.isReadable, "乘客的網格要可以讀取（執行時依身體部位分區上色）");
        }
    }
}
