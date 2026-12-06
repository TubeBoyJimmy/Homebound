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

        /// <summary>
        /// 關係的階梯走得通：每個里程碑請求（打招呼、聊開、交換聯絡方式）都至少有一個「通勤時自動發生、不限時段、可以重複發生」的事件
        /// 會問到它，那個事件在可以開口的階段會出現，而且事件出現的門檻不低於她答應需要的數值（不然事件出現了卻只能被拒絕）。
        /// 只搭準時班次、或某一次被拒絕的玩家，也走得到每一階（E1 整份存檔只發生一次，所以不算）。
        /// </summary>
        [Test]
        public void Ladder_EveryMilestoneIsReachable_OnAnyTrain()
        {
            ContentLibrary library = Library();
            List<EventDefinition> events = library.EventDefinitions();
            List<ConsentRequestDefinition> milestones = library.ConsentDefinitions().Where(r => r.isMilestone).ToList();
            Assert.Greater(milestones.Count, 0);
            foreach (ConsentRequestDefinition r in milestones)
            {
                List<string> ways = events.Where(e =>
                        CommuteLoop.IsAutoEvent(e.id) && e.periods.Count == 0 && !e.oncePerSave
                        && e.minimumStage <= r.askMinimumStage && r.askMinimumStage <= e.maximumStage
                        && e.minimumAffection >= r.minimumAffection && e.minimumTrust >= r.minimumTrust
                        && StartNodes.TryGetValue(e.id, out string node) && YarnWithNode(node).Contains($"\"{r.id}\""))
                    .Select(e => e.id).ToList();
                Assert.IsNotEmpty(ways, $"里程碑 {r.id}（{r.askMinimumStage} → {r.milestoneStage}）沒有不限時段的自動事件走得到");
            }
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
