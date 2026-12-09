using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>約會的三個等級（DESIGN「第八批」第三節第 3 點）。</summary>
    public enum DateTier
    {
        /// <summary>普通。</summary>
        Ordinary,
        /// <summary>開心。</summary>
        Happy,
        /// <summary>難忘：留下一筆回憶。</summary>
        Unforgettable,
    }

    public enum LearnOutcome
    {
        /// <summary>知道了一件新的事。</summary>
        Learned,
        /// <summary>本來就知道（重複呼叫沒關係）。</summary>
        AlreadyKnown,
        /// <summary>資料裡沒有這件事。</summary>
        Unknown,
        /// <summary>關係階段還不到這件事的 minStage。</summary>
        TooEarly,
        /// <summary>深的事不能這樣知道（約會的活動、去處只會揭曉淺的和中的事）。</summary>
        NotThisWay,
    }

    public readonly struct LearnResult
    {
        public readonly LearnOutcome Outcome;
        public readonly int Familiarity;
        public readonly int Affection;

        public LearnResult(LearnOutcome outcome, int familiarity = 0, int affection = 0)
        {
            Outcome = outcome;
            Familiarity = familiarity;
            Affection = affection;
        }

        public bool IsNew => Outcome == LearnOutcome.Learned;
    }

    public enum UseOutcome
    {
        /// <summary>算一次（好感照第幾次用上給；第三次以後是 0）。</summary>
        Counted,
        /// <summary>同一天已經用過這件事了（只算一次）。</summary>
        AlreadyToday,
        /// <summary>玩家還不知道這件事（不扣分，只是不算）。</summary>
        NotKnown,
        /// <summary>資料裡沒有這件事。</summary>
        Unknown,
    }

    public readonly struct UseResult
    {
        public readonly UseOutcome Outcome;
        public readonly int Affection;
        /// <summary>這是第幾次用上這件事（從 1 算）；沒有算的時候是 0。</summary>
        public readonly int Nth;

        public UseResult(UseOutcome outcome, int affection = 0, int nth = 0)
        {
            Outcome = outcome;
            Affection = affection;
            Nth = nth;
        }
    }

    /// <summary>約會評分的一項（除錯面板和測試看得到每一項）。</summary>
    public readonly struct ScorePart
    {
        public readonly string Label;
        public readonly int Points;

        public ScorePart(string label, int points)
        {
            Label = label;
            Points = points;
        }

        public override string ToString() => $"{Label} {Points:+0;-0;0}";
    }

    /// <summary>一次約會的評分結果。</summary>
    public sealed class DateScore
    {
        public string VenueId;
        public int Day;
        public readonly List<ScorePart> Parts = new List<ScorePart>();
        public int Total;
        public DateTier Tier;
        /// <summary>這次約會加的好感（不含禮物帶來的那一部分）。</summary>
        public int Affection;
        /// <summary>因為送了禮物而多加的好感（記在「禮物」底下：她的回答不看這一部分）。</summary>
        public int GiftLift;
        public readonly List<string> NewMemories = new List<string>();
        public readonly List<string> Revealed = new List<string>();
        public readonly List<string> UsedFacts = new List<string>();
        public readonly List<string> Activities = new List<string>();
        /// <summary>這次約會付了多少（去處＋做的事）。</summary>
        public int Spent;

        public int PointsOf(string label)
        {
            int sum = 0;
            foreach (ScorePart p in Parts)
                if (p.Label == label) sum += p.Points;
            return sum;
        }

        /// <summary>一行說明（除錯面板用）：每一項的分數、總分、等級。</summary>
        public string Describe()
        {
            var parts = new List<string>();
            foreach (ScorePart p in Parts)
                if (p.Points != 0) parts.Add(p.ToString());
            string detail = parts.Count == 0 ? "（都是 0）" : string.Join("、", parts);
            return $"{VenueId}：{detail} → {Total} 分，{TierName(Tier)}（好感 +{Affection + GiftLift}）";
        }

        public static string TierName(DateTier tier) => tier == DateTier.Unforgettable ? "難忘" : tier == DateTier.Happy ? "開心" : "普通";
    }

    public enum GiftOutcome
    {
        /// <summary>她收下了。</summary>
        Accepted,
        /// <summary>關係還不到這樣東西的 minStage：她客氣地婉拒（不扣分，東西還在你手上）。</summary>
        Declined,
        /// <summary>手上沒有這樣東西、或資料裡沒有。</summary>
        NotGiven,
    }

    public sealed class GiftResult
    {
        public GiftOutcome Outcome;
        public string ItemId;
        public int Fit;
        /// <summary>這份禮物帶來的好感（都記在「禮物」底下）。</summary>
        public int Affection;
        /// <summary>三天之內的第二份：收下了，但不加好感。</summary>
        public bool CoolingDown;
        public string Memory = string.Empty;
        public readonly List<string> UsedFacts = new List<string>();
    }

    /// <summary>某一天的收支和多知道的事（當天總結、手機用）。</summary>
    public sealed class DayReport
    {
        public int Day;
        public int Income;
        public int Spent;
        public int Balance;
        public readonly List<string> NewFacts = new List<string>();
        public readonly List<string> NewMemories = new List<string>();
        public readonly List<DateRecord> Dates = new List<DateRecord>();
    }
}
