using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Homebound.Runtime.Locations;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 活動點（第八批）：地點裡「兩個人可以一起做一件事」的位置。建得出來、找得到；
    /// 檢查會抓到太近、太遠、拍照的鏡頭太低或往上仰的情況（公共地點的規則，R16）。
    /// </summary>
    public class ActivitySpotTests
    {
        GameObject _root;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("【自動測試】地點");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
        }

        [Test]
        public void Create_PutsBothPeopleOnTheFloor_AimsThePhotoCameraAtHerUpperBody_AndCanBeFound()
        {
            ActivitySpot spot = ActivitySpot.Create(_root.transform, "big_tank", "大水槽",
                new Vector3(0.4f, 0.3f, 2f), 0f, new Vector3(-0.4f, 0.2f, 2f), 0f,
                new Vector3(0f, 2f, 6f), new Vector3(-1.2f, 1.5f, 0.5f));
            Assert.AreEqual("big_tank", spot.ActivityId);
            Assert.AreEqual("大水槽", spot.DisplayName);
            Assert.AreEqual(0f, spot.PlayerStand.position.y, 1e-5f, "站的位置放在地板上");
            Assert.AreEqual(0f, spot.HeroineStand.position.y, 1e-5f);
            Assert.IsFalse(spot.IsSeated);
            Vector3 toHer = new Vector3(-0.4f, 1.25f, 2f) - spot.PhotoCamera.position;
            Assert.Less(Vector3.Angle(toHer, spot.PhotoCamera.forward), 0.5f, "拍照的鏡頭對著她的上半身");
            CollectionAssert.IsEmpty(spot.Validate());

            Assert.AreSame(spot, ActivitySpot.Find(_root.transform, "big_tank"));
            Assert.IsNull(ActivitySpot.Find(_root.transform, "nothing"));
            ActivitySpot second = ActivitySpot.Create(_root.transform, "jelly_hall", "水母廳",
                new Vector3(3f, 0f, 1f), 90f, new Vector3(3f, 0f, 1.8f), 90f, new Vector3(5f, 1.5f, 1.4f), new Vector3(1.5f, 1.4f, 1.4f),
                "date_seat_player", "date_seat_heroine");
            Assert.IsTrue(second.IsSeated);
            CollectionAssert.AreEqual(new[] { spot, second }, ActivitySpot.All(_root.transform));
        }

        [Test]
        public void Validate_CatchesBadIds_PeopleTooCloseOrTooFar_AndLowOrUpwardCameras()
        {
            ActivitySpot tooClose = ActivitySpot.Create(_root.transform, "Bad Id", "", Vector3.zero, 0f, new Vector3(0.2f, 0f, 0f), 0f, Vector3.forward * 3f, new Vector3(0f, 1.5f, -2f));
            List<string> problems = tooClose.Validate();
            Assert.IsTrue(problems.Exists(p => p.Contains("id")), "id 有空白和大寫");
            Assert.IsTrue(problems.Exists(p => p.Contains("名稱")), "沒有給人看的名稱");
            Assert.IsTrue(problems.Exists(p => p.Contains("相距")), "兩個人只差 0.2 公尺");

            ActivitySpot tooFar = ActivitySpot.Create(_root.transform, "far", "太遠", Vector3.zero, 0f, new Vector3(3f, 0f, 0f), 0f, Vector3.forward * 3f, new Vector3(0f, 1.5f, -2f));
            Assert.IsTrue(tooFar.Validate().Exists(p => p.Contains("相距")));

            // 鏡頭給得太低：建立時抬到 1.2 公尺，所以不會是「太低」；但它在她腳邊往上拍的話會是「往上仰」
            ActivitySpot low = ActivitySpot.Create(_root.transform, "low", "太低", new Vector3(0.8f, 0f, 0f), 0f, Vector3.zero, 0f, Vector3.forward * 3f, new Vector3(0f, 0.2f, -2f));
            Assert.GreaterOrEqual(low.PhotoCamera.position.y, ActivitySpot.MinPhotoCameraHeight - 1e-4f, "太低的鏡頭被抬到下限");
            CollectionAssert.IsEmpty(low.Validate(), "抬高之後對著她的上半身，幾乎是平視");

            low.PhotoCamera.rotation = Quaternion.Euler(-30f, 0f, 0f);
            Assert.IsTrue(low.Validate().Exists(p => p.Contains("仰")), "往上仰 30 度");
            low.PhotoCamera.position = new Vector3(0f, 0.6f, -2f);
            Assert.IsTrue(low.Validate().Exists(p => p.Contains("離地")), "事後被放低的鏡頭");
        }
    }
}
