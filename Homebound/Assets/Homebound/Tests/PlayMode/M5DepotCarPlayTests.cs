using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// M5 機廠車廂（E5「末班車睡過頭」用的 Private 地點）：通過地點的共通檢查、沒有乘客也沒有乘客位置（R18）、
    /// 窗外是不動的機廠夜景（不是會移動的街景）、車內燈調暗。
    /// </summary>
    public class M5DepotCarPlayTests
    {
        const string DefinitionPath = "Assets/Homebound/Content/Locations/DepotCar/DepotCar.asset";

        [SetUp]
        public void SetUp()
        {
            LocationTestUtil.ClearScene();
        }

        [TearDown]
        public void TearDown()
        {
            LocationTestUtil.DestroyAllLocations();
        }

        [UnityTest]
        public IEnumerator DepotCar_IsPrivate_PassesTheAudit_AndHasNoPassengers()
        {
            var definition = LocationTestUtil.LoadAsset<LocationDefinition>(DefinitionPath);
            Assert.IsNotNull(definition, "找不到機廠車廂的定義檔");
            Assert.AreEqual("depot_car", definition.id);
            Assert.AreEqual(LocationPrivacy.Private, definition.privacy);
            Assert.IsFalse(definition.hasPassengers, "機廠車廂不掛乘客系統（R18）");

            LocationRoot depot = LocationTestUtil.BuildStandalone<TrainCarLocation>(b => b.Configure(20261205, depot: true), definition);
            yield return null;
            CollectionAssert.IsEmpty(LocationAudit.Check(depot));
            Assert.AreEqual(0, depot.PassengerSpots.Count, "Private 地點沒有乘客位置（R18）");

            var crowd = new GameObject("【自動測試】乘客").AddComponent<PassengerCrowd>();
            crowd.Populate(depot, PassengerDensity.Crowded, 1, 0);
            Assert.AreEqual(0, crowd.Count, "就算設成擁擠，機廠車廂也沒有乘客");
            Object.Destroy(crowd.gameObject);
        }

        [UnityTest]
        public IEnumerator DepotCar_HasStillDepotScenery_AndDimInteriorLights()
        {
            LocationRoot depot = LocationTestUtil.BuildStandalone<TrainCarLocation>(b => b.Configure(20261205, depot: true));
            yield return null;
            Assert.IsNull(depot.GetComponentInChildren<WindowScenery>(), "機廠裡窗外景色不動，不用會移動的街景");
            Assert.IsNotNull(depot.transform.Find("TrainCar/DepotScenery"), "窗外是機廠夜景");
            Light[] ceiling = depot.GetComponentsInChildren<Light>().Where(l => l.name == "CeilingLight").ToArray();
            Assert.IsNotEmpty(ceiling);
            Assert.IsTrue(ceiling.All(l => l.intensity <= 0.2f), "車內燈只剩夜間待機的微光");
            int realtime = depot.GetComponentsInChildren<Light>().Length;
            Assert.LessOrEqual(realtime, 20, $"即時燈的數量（{realtime}）要控制住，VR 才跑得動");
        }
    }
}
