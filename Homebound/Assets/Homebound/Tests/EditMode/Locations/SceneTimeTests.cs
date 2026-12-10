using NUnit.Framework;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Content;
using Homebound.Runtime.Locations;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 「現在是一天裡的哪一段」（第八批 W4-F daytime，<see cref="SceneTime"/>）：四段的邊界、繞過午夜、
    /// 平日下班的通勤（時刻表的每一班、每一站）全部是晚上、星期六的時刻是白天、蓋掉（Override）、沒有時鐘時是晚上；
    /// 太陽的位置（東京、11 月中旬）和方向；住處把傍晚當成晚上（平日選下班時間的 17:30 住處的樣子不變）。
    /// </summary>
    public class SceneTimeTests
    {
        [TearDown]
        public void TearDown()
        {
            SceneTime.Override = null;
        }

        static int M(int hour, int minute) => hour * 60 + minute;

        [Test]
        public void Phases_AndTheirBoundaries()
        {
            Assert.AreEqual(DayPhase.Night, SceneTime.PhaseAt(M(0, 0)), "午夜是晚上");
            Assert.AreEqual(DayPhase.Night, SceneTime.PhaseAt(M(5, 59)), "05:59 還是晚上");
            Assert.AreEqual(DayPhase.Morning, SceneTime.PhaseAt(M(6, 0)), "06:00 是早上");
            Assert.AreEqual(DayPhase.Morning, SceneTime.PhaseAt(M(10, 0)), "星期六 10:00 是早上");
            Assert.AreEqual(DayPhase.Morning, SceneTime.PhaseAt(M(11, 29)), "11:29 是早上");
            Assert.AreEqual(DayPhase.Afternoon, SceneTime.PhaseAt(M(11, 30)), "11:30 是下午");
            Assert.AreEqual(DayPhase.Afternoon, SceneTime.PhaseAt(M(16, 29)), "16:29 是下午");
            Assert.AreEqual(DayPhase.Dusk, SceneTime.PhaseAt(M(16, 30)), "16:30 是傍晚");
            Assert.AreEqual(DayPhase.Dusk, SceneTime.PhaseAt(M(18, 14)), "18:14 是傍晚");
            Assert.AreEqual(DayPhase.Night, SceneTime.PhaseAt(M(18, 15)), "18:15 是晚上");
            Assert.AreEqual(DayPhase.Night, SceneTime.PhaseAt(M(23, 59)), "23:59 是晚上");
            Assert.AreEqual(SceneTime.MorningStartMinute, M(6, 0));
            Assert.AreEqual(SceneTime.AfternoonStartMinute, M(11, 30));
            Assert.AreEqual(SceneTime.DuskStartMinute, M(16, 30));
            Assert.AreEqual(SceneTime.NightStartMinute, M(18, 15));
        }

        [Test]
        public void MinutesOutsideOneDay_WrapAround()
        {
            // 末班車過了午夜（班表的分鐘數可以超過 1440）、負的也照一天繞回來
            Assert.AreEqual(DayPhase.Night, SceneTime.PhaseAt(GameClock.MinutesPerDay + M(0, 3)));
            Assert.AreEqual(DayPhase.Morning, SceneTime.PhaseAt(GameClock.MinutesPerDay + M(10, 0)));
            Assert.AreEqual(DayPhase.Night, SceneTime.PhaseAt(-1));
            Assert.AreEqual(DayPhase.Afternoon, SceneTime.PhaseAt(M(14, 0) - 2 * GameClock.MinutesPerDay));
        }

        [Test]
        public void EveryWeekdayCommuteTime_IsNight()
        {
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<TimetableAsset>("Assets/Homebound/Content/Transit/Line.asset");
            Assert.IsNotNull(asset, "找不到時刻表 Content/Transit/Line.asset");
            var timetable = new Timetable(asset.ToData());
            int earliest = int.MaxValue;
            foreach (DepartureData d in timetable.Departures)
            {
                earliest = Mathf.Min(earliest, d.departureMinute);
                // 到月台（發車前幾分鐘）、每一站到站：都是晚上
                Assert.AreEqual(DayPhase.Night, SceneTime.PhaseAt(d.departureMinute - CommuteLoop.PlatformLeadMinutes), $"{d.id} 到月台的時刻");
                for (int s = 0; s < timetable.StationCount; s++)
                    Assert.AreEqual(DayPhase.Night, SceneTime.PhaseAt(timetable.ArrivalMinute(d, s)), $"{d.id} 到第 {s + 1} 站");
                // 下車之後在街上、電梯、住處、和她去約會：再過兩個小時也還是晚上
                int home = timetable.ArrivalMinute(d, timetable.StationCount - 1);
                for (int extra = 0; extra <= 120; extra += 15)
                    Assert.AreEqual(DayPhase.Night, SceneTime.PhaseAt(home + extra), $"{d.id} 到家之後 {extra} 分鐘");
            }
            Assert.Greater(earliest - CommuteLoop.PlatformLeadMinutes, SceneTime.NightStartMinute, "最早的班次（到月台的時刻）在晚上開始之後");
            Debug.Log($"最早的班次 {GameClock.Format(earliest)} 發車；晚上從 {GameClock.Format(SceneTime.NightStartMinute)} 開始");
        }

        [Test]
        public void ChoosingTheDeparture_At1730_IsDusk_ButTheRoomKeepsItsNightLook()
        {
            // 平日睡覺之後時鐘跳到隔天 17:30（選下班時間）：那時候人在住處，住處不會重建；傍晚的住處是晚上的樣子
            Assert.AreEqual(DayPhase.Dusk, SceneTime.PhaseAt(CommuteLoop.NextDayStartMinute));
            Assert.AreEqual(HisRoomDaylight.Look.Night, HisRoomDaylight.LookFor(DayPhase.Dusk));
            Assert.AreEqual(HisRoomDaylight.Look.Night, HisRoomDaylight.LookFor(DayPhase.Night));
            Assert.AreEqual(HisRoomDaylight.Look.Day, HisRoomDaylight.LookFor(DayPhase.Morning));
            Assert.AreEqual(HisRoomDaylight.Look.Day, HisRoomDaylight.LookFor(DayPhase.Afternoon));
            // 公園有傍晚（偏橘）的版本，咖啡廳的傍晚用下午的
            Assert.AreEqual(ParkDaylight.Look.Day, ParkDaylight.LookFor(DayPhase.Dusk));
            Assert.AreEqual(CafeDaylight.Look.Day, CafeDaylight.LookFor(DayPhase.Dusk));
            Assert.AreEqual(ParkDaylight.Look.Night, ParkDaylight.LookFor(DayPhase.Night));
            Assert.AreEqual(CafeDaylight.Look.Night, CafeDaylight.LookFor(DayPhase.Night));
        }

        [Test]
        public void SaturdayTimes_AreDaytime()
        {
            Assert.AreEqual(DayPhase.Morning, SceneTime.PhaseAt(FlowSpec.SaturdayStartMinute), "星期六在住處選今天要做什麼");
            // 交辦的人在主專案定的去處時刻：公園 14:00、咖啡廳 15:00、打工 10:00 起（這個副本裡還沒有，數字照交辦）
            Assert.AreEqual(DayPhase.Afternoon, SceneTime.PhaseAt(M(14, 0)), "公園");
            Assert.AreEqual(DayPhase.Afternoon, SceneTime.PhaseAt(M(15, 0)), "咖啡廳的約會");
            Assert.AreEqual(DayPhase.Morning, SceneTime.PhaseAt(M(10, 30)), "打工");
            Assert.AreEqual(DayPhase.Night, SceneTime.PhaseAt(M(19, 30)), "星期六回到街上和住處");
        }

        [Test]
        public void WithoutAClock_ItIsNight_AndOverrideWins()
        {
            // EditMode 沒有 Play Mode、沒有 GameRoot：一律晚上（編輯器裡單獨開地點、這裡的測試）
            Assert.IsFalse(SceneTime.TryGetClock(out _));
            Assert.AreEqual(DayPhase.Night, SceneTime.Current);
            foreach (DayPhase phase in new[] { DayPhase.Morning, DayPhase.Afternoon, DayPhase.Dusk, DayPhase.Night })
            {
                SceneTime.Override = phase;
                Assert.AreEqual(phase, SceneTime.Current, "蓋掉的時段");
            }
            SceneTime.Override = null;
            Assert.AreEqual(DayPhase.Night, SceneTime.Current, "拿掉蓋掉的時段又是晚上");
            Assert.IsTrue(SceneTime.IsDaytime(DayPhase.Morning));
            Assert.IsTrue(SceneTime.IsDaytime(DayPhase.Afternoon));
            Assert.IsFalse(SceneTime.IsDaytime(DayPhase.Dusk));
            Assert.IsFalse(SceneTime.IsDaytime(DayPhase.Night));
        }

        [Test]
        public void SunPosition_TokyoInMidNovember()
        {
            // 照 NOAA 的近似算式手算的值（東京、11 月 15 日前後）：10:00 高度 32、方位 156；14:00 高度 25、方位 220；15:00 高度 16、方位 232
            (float az10, float el10) = ApartmentDaySky.SunAt(M(10, 0));
            (float az14, float el14) = ApartmentDaySky.SunAt(M(14, 0));
            (float az15, float el15) = ApartmentDaySky.SunAt(M(15, 0));
            Assert.That(el10, Is.InRange(30f, 34f), "10:00 的高度");
            Assert.That(az10, Is.InRange(153f, 159f), "10:00 的方位（南南東）");
            Assert.That(el14, Is.InRange(23f, 27f), "14:00 的高度");
            Assert.That(az14, Is.InRange(217f, 224f), "14:00 的方位（南西）");
            Assert.That(el15, Is.InRange(14f, 18f), "15:00 的高度");
            Assert.That(az15, Is.InRange(229f, 236f), "15:00 的方位");
            (float azNoon, float elNoon) = ApartmentDaySky.SunAt(M(11, 26));
            Assert.That(azNoon, Is.InRange(175f, 185f), "正中午（日本標準時 11:26 前後）太陽在正南方");
            Assert.That(elNoon, Is.InRange(34f, 38f), "11 月中旬的正午高度約 36 度（90 − 35.7 − 18.5）");
            // 傍晚：太陽快下山的樣子（偏西南西、很低）
            (float azDusk, float elDusk) = ApartmentDaySky.SunFor(DayPhase.Dusk, M(17, 0));
            Assert.AreEqual(ApartmentDaySky.DuskElevation, elDusk, 1e-4f);
            Assert.That(azDusk, Is.InRange(236f, 248f));
            // 太低的早上墊高（06:00 太陽還沒出來）
            Assert.GreaterOrEqual(ApartmentDaySky.SunFor(DayPhase.Morning, M(6, 0)).elevation, ApartmentDaySky.MinDayElevation);
        }

        [Test]
        public void SunDirection_FollowsEachLocationsNorth()
        {
            // 住處的陽台朝南（+Z 是南）：早上的太陽在窗外（+Z）、偏東（−X）、在地平線上
            Vector3 room = ApartmentDaySky.Direction(156f, 32f, HisRoomDaylight.North);
            Assert.Greater(room.z, 0.7f, "住處：早上的太陽在落地窗外");
            Assert.Less(room.x, -0.2f, "住處：偏東（陽台朝南時東邊是 −X）");
            Assert.AreEqual(Mathf.Sin(32f * Mathf.Deg2Rad), room.y, 1e-4f);
            // 公園：北是 +Z（入口在南邊）；下午的太陽在西南（−X、−Z）
            Vector3 park = ApartmentDaySky.Direction(220f, 25f, ParkDaylight.North);
            Assert.Less(park.x, -0.4f, "公園：下午的太陽偏西");
            Assert.Less(park.z, -0.5f, "公園：下午的太陽偏南（在約會的長椅後面）");
            // 咖啡廳：北是 +Z（店面的街在南邊）
            Vector3 cafe = ApartmentDaySky.Direction(232f, 16f, CafeDaylight.North);
            Assert.Less(cafe.x, -0.6f, "咖啡廳：下午的太陽在西邊（巷子那一側）");
            Assert.AreEqual(1f, cafe.magnitude, 1e-4f);
            Assert.Less(ApartmentDaySky.SunColor(5f).b, ApartmentDaySky.SunColor(40f).b, "太陽越低越暖");
        }
    }
}
