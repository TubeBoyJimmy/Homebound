using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>
    /// 路線的數字（DESIGN.md §5 M5 第四批）。每個預設值都是這裡的一個欄位，內容清單（ContentLibrary.route）可以改。
    /// 預設值是 2026-12-09 用模擬訂的（AgentScripts/RouteOdds.cs：有禮貌的玩家，第 12 週結束前約 97% 成為戀人）。
    /// </summary>
    [Serializable]
    public sealed class RouteSettings
    {
        /// <summary>期限：第幾週的星期五（從 1 算）。那天結束時還不是戀人，就是普通結局。</summary>
        public int deadlineWeek = 12;
        /// <summary>週末直接跳過：星期五睡覺之後是星期一傍晚（她週末不搭車）。</summary>
        public bool skipWeekends = true;
        /// <summary>成為戀人之後再過幾個通勤日，出現好結局（期限先到也算）。</summary>
        public int goodEndingCommuteDaysAfterLovers = 10;

        /// <summary>一天結束時戒心到這個數字，她開始躲你（算一次）。</summary>
        public int warinessThreshold = 10;
        /// <summary>沒有在躲的日子，每天結束時戒心減少多少。</summary>
        public int warinessDecayPerDay = 1;
        /// <summary>第一次躲你：換車廂幾個通勤日。</summary>
        public int firstAvoidDays = 2;
        /// <summary>第二次躲你：換班次幾個通勤日。</summary>
        public int secondAvoidDays = 5;
        /// <summary>第幾次就不再出現（壞結局）。</summary>
        public int strikesForBadEnding = 3;

        /// <summary>手機：交換聯絡方式之後，她當天傳訊息說自己搭哪班的機率（朋友、曖昧、戀人）。</summary>
        public double hintChanceFriends = 0.6;
        public double hintChanceDating = 0.8;
        public double hintChanceLovers = 0.95;

        /// <summary>期限那一天（第幾天，從 0 算；第 0 天是星期一）。</summary>
        public int DeadlineDay => (Math.Max(1, deadlineWeek) - 1) * 7 + (int)Weekday.Friday;

        /// <summary>這一天要不要通勤（跳過週末時，星期六、日不通勤）。</summary>
        public bool IsCommuteDay(int day)
        {
            if (!skipWeekends) return true;
            Weekday weekday = GameClock.WeekdayOf(day);
            return weekday != Weekday.Saturday && weekday != Weekday.Sunday;
        }

        /// <summary>這一天之後的下一個通勤日。</summary>
        public int NextCommuteDay(int day)
        {
            int next = day + 1;
            while (!IsCommuteDay(next)) next++;
            return next;
        }

        /// <summary>fromDay 之後、到 toDay（含）為止，有幾個通勤日。</summary>
        public int CommuteDaysBetween(int fromDay, int toDay)
        {
            int count = 0;
            for (int day = fromDay + 1; day <= toDay; day++)
                if (IsCommuteDay(day)) count++;
            return count;
        }

        public double HintChance(RelationshipStage stage)
        {
            if (stage >= RelationshipStage.Lovers) return hintChanceLovers;
            if (stage == RelationshipStage.Dating) return hintChanceDating;
            return stage == RelationshipStage.Friends ? hintChanceFriends : 0.0;
        }

        public List<string> Validate()
        {
            var problems = new List<string>();
            if (deadlineWeek < 1) problems.Add("期限至少是第 1 週");
            if (goodEndingCommuteDaysAfterLovers < 0) problems.Add("好結局要等的天數不能是負的");
            if (warinessThreshold < 1) problems.Add("戒心的門檻至少是 1");
            if (warinessDecayPerDay < 0) problems.Add("戒心每天減少的量不能是負的");
            if (firstAvoidDays < 1 || secondAvoidDays < 1) problems.Add("躲你的天數至少是 1");
            if (strikesForBadEnding < 1) problems.Add("幾次出局至少是 1");
            foreach (double chance in new[] { hintChanceFriends, hintChanceDating, hintChanceLovers })
                if (chance < 0 || chance > 1) problems.Add("手機訊息的機率必須在 0–1 之間");
            return problems;
        }
    }
}
