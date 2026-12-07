using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Locations;
using Guide = Homebound.Runtime.Commute.CommuteLoop.StreetGuide;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 街上「回家」的提示什麼時候再說一次（<see cref="CommuteLoop.StreetGuide"/>）：直直走向大樓的人不被打擾；
    /// 站著不動或在原地打轉，一陣子之後再提示；越走越遠時提示「往車站的反方向」；走到玄關附近就不再提示。
    /// 直接餵時間和位置，不建場景。
    /// </summary>
    public class StreetGuideTests
    {
        static readonly Vector3 Start = HomeStreetSpec.StartSpot;
        static readonly Vector3 Goal = HomeStreetSpec.ApartmentEntranceSpot;
        const float Step = 0.1f;

        /// <summary>從 from 以 speed 公尺／秒走到 to（每 0.1 秒一步），收集提示；回傳走到時的位置。</summary>
        static Vector3 Walk(Guide guide, Vector3 from, Vector3 to, float speed, List<Guide.Reminder> said)
        {
            Vector3 p = from;
            for (int guard = 0; guard < 100000 && (p - to).sqrMagnitude > 1e-6f; guard++)
            {
                p = Vector3.MoveTowards(p, to, speed * Step);
                Guide.Reminder r = guide.Tick(Step, p);
                if (r != Guide.Reminder.None) said.Add(r);
            }
            return p;
        }

        static void Stay(Guide guide, Vector3 at, float seconds, List<Guide.Reminder> said)
        {
            for (float t = 0f; t < seconds; t += Step)
            {
                Guide.Reminder r = guide.Tick(Step, at);
                if (r != Guide.Reminder.None) said.Add(r);
            }
        }

        [Test]
        public void WalkingToTheTower_EvenSlowly_NeverRepeatsTheHint()
        {
            foreach (float speed in new[] { 1.6f, 0.4f })
            {
                var guide = new Guide(Goal, Start);
                var said = new List<Guide.Reminder>();
                Vector3 p = Walk(guide, Start, new Vector3(0f, 0f, 27f), speed, said);
                Walk(guide, p, Goal, speed, said);
                CollectionAssert.IsEmpty(said, $"以 {speed} 公尺／秒一直往大樓走，不需要再提示");
                Assert.IsTrue(guide.Arrived, "走到玄關附近");
            }
        }

        [Test]
        public void StandingStillAtStart_RepeatsEveryFortySeconds()
        {
            var guide = new Guide(Goal, Start);
            var said = new List<Guide.Reminder>();
            Stay(guide, Start, Guide.RepeatSeconds - 1f, said);
            CollectionAssert.IsEmpty(said, "還不到再提示的時間");
            Stay(guide, Start, 2f, said);
            CollectionAssert.AreEqual(new[] { Guide.Reminder.StillFar }, said, "站著不動一陣子：再提示一次");
            Stay(guide, Start, Guide.RepeatSeconds, said);
            Assert.AreEqual(2, said.Count, "之後每隔一陣子再提示（不會每一幀都說）");
        }

        [Test]
        public void TurningBackTowardsTheStation_SaysWhichWayToGo()
        {
            var guide = new Guide(Goal, Start);
            var said = new List<Guide.Reminder>();
            // 走到便利商店前面，再往車站那一端走回去
            Vector3 p = Walk(guide, Start, new Vector3(0f, 0f, 0f), 1.4f, said);
            CollectionAssert.IsEmpty(said);
            p = Walk(guide, p, new Vector3(0f, 0f, -Guide.AwayMeters - 1f), 1.4f, said);
            CollectionAssert.AreEqual(new[] { Guide.Reminder.WrongWay }, said, "越走越遠：提示往車站的反方向");
            Walk(guide, p, new Vector3(0f, 0f, -Guide.AwayMeters - 3f), 1.4f, said);
            Assert.AreEqual(1, said.Count, "提示過之後從那裡重新算，不會一直說");
        }

        [Test]
        public void HintsKeepAGap_AndStopOnceThePlayerReachesTheEntrance()
        {
            var guide = new Guide(Goal, Start);
            var said = new List<Guide.Reminder>();
            // 一進街道就往回走（剛說過提示，間隔還不夠）：不會馬上又說一次
            Walk(guide, Start, Start + new Vector3(0f, 0f, -1.5f), 1.4f, said);
            Stay(guide, Start + new Vector3(0f, 0f, -1.5f), Guide.MinGapSeconds - 2f, said);
            CollectionAssert.IsEmpty(said, "兩次提示至少隔一段時間");

            Vector3 p = Walk(guide, Start + new Vector3(0f, 0f, -1.5f), Goal + new Vector3(-1.5f, 0f, 0f), 1.6f, said);
            Assert.IsTrue(guide.Arrived, "站到門前的步道上");
            said.Clear();
            Walk(guide, p, new Vector3(0f, 0f, 0f), 1.6f, said);
            Stay(guide, new Vector3(0f, 0f, 0f), 3f * Guide.RepeatSeconds, said);
            CollectionAssert.IsEmpty(said, "找到玄關之後就不再提示");
        }

        [Test]
        public void WalkingPastTheDoorToTheDeadEnd_StillGetsReminded()
        {
            var guide = new Guide(Goal, Start);
            var said = new List<Guide.Reminder>();
            // 沿著路中央走過門口（離玄關約 4 公尺），走到路的盡頭停在那裡
            Vector3 end = new Vector3(0f, 0f, HomeStreetSpec.WalkZMax);
            Walk(guide, Start, end, 1.6f, said);
            Assert.IsFalse(guide.Arrived, "只是從路上經過門口，不算找到玄關");
            Stay(guide, end, Guide.RepeatSeconds + Guide.StallSeconds, said);
            CollectionAssert.Contains(said, Guide.Reminder.StillFar, "走過頭停在路的盡頭：再提示一次");
        }

        [Test]
        public void StartingNextToTheEntrance_CountsAsArrived()
        {
            var guide = new Guide(Goal, Goal + new Vector3(-1f, 1.5f, 0f));
            Assert.IsTrue(guide.Arrived, "只看水平距離（眼睛的高度不算）");
            Assert.AreEqual(Guide.Reminder.None, guide.Tick(100f, Start));
        }
    }
}
