using System;

namespace Homebound.Core
{
    /// <summary>結局（DESIGN.md §2.8）。</summary>
    public enum Ending
    {
        None,
        /// <summary>好結局：成為戀人，並走到某個時間點。</summary>
        Good,
        /// <summary>普通結局：期限到了還不是戀人（她調職了）。</summary>
        Normal,
        /// <summary>壞結局：一再不尊重界線，她不再出現。</summary>
        Bad,
    }

    /// <summary>她是不是在躲你（戒心到了門檻之後）。</summary>
    public enum Avoidance
    {
        None,
        /// <summary>換車廂：她照樣搭車，但不在你這一節，月台上也離你很遠。</summary>
        OtherCar,
        /// <summary>換班次：她改搭別班車。</summary>
        OtherTrain,
        /// <summary>不再出現。</summary>
        Gone,
    }

    /// <summary>路線的存檔資料。</summary>
    [Serializable]
    public sealed class RouteSaveData
    {
        /// <summary><see cref="Ending"/> 的數字。</summary>
        public int ending;
        public int endingDay = -1;
        /// <summary>結局那天的關係階段（<see cref="RelationshipStage"/> 的數字）。</summary>
        public int endingStage;
        public int loversSinceDay = -1;
    }

    /// <summary>
    /// 路線的進度（DESIGN.md §5 M5 第四批）：戒心與躲你、期限、結局。每天結束時呼叫一次 <see cref="EndDay"/>。
    /// <list type="bullet">
    /// <item><b>戒心</b>只來自不尊重界線（RelationshipService）；她拒絕你不會增加。一天結束時到了門檻，她開始躲你：
    /// 第一次換車廂、第二次換班次、第三次不再出現（壞結局）。躲完之後戒心歸零，等於再給一次機會。
    /// 沒有在躲的日子戒心每天減少。</item>
    /// <item><b>好結局</b>：成為戀人之後過了設定的通勤日數，或期限到了已經是戀人。</item>
    /// <item><b>普通結局</b>：期限那天結束時還不是戀人（朋友以下、或還在曖昧）。之後她調職，不再搭這條線。</item>
    /// <item><b>壞結局</b>不等期限：第三次的那一天就結束。</item>
    /// <item>結局只發生一次；之後照樣可以繼續玩（好結局之後她照常通勤）。</item>
    /// </list>
    /// </summary>
    public sealed class RouteDirector
    {
        readonly RelationshipService _relationships;

        public RouteSettings Settings { get; }
        public Ending Ending { get; private set; }
        /// <summary>結局是哪一天發生的；還沒有結局時是 -1。</summary>
        public int EndingDay { get; private set; } = -1;
        public RelationshipStage EndingStage { get; private set; }
        /// <summary>哪一天結束時第一次是戀人；還不是時是 -1。</summary>
        public int LoversSinceDay { get; private set; } = -1;
        public bool HasEnded => Ending != Ending.None;

        public RouteDirector(RelationshipService relationships, RouteSettings settings = null)
        {
            _relationships = relationships ?? throw new ArgumentNullException(nameof(relationships));
            Settings = settings ?? new RouteSettings();
            var problems = Settings.Validate();
            if (problems.Count > 0) throw new ArgumentException("路線的設定有誤：" + string.Join("；", problems));
        }

        /// <summary>她現在是不是在躲你。</summary>
        public Avoidance AvoidanceOf(string characterId)
        {
            RelationshipState s = _relationships.Live(characterId);
            if (s.strikes >= Settings.strikesForBadEnding) return Avoidance.Gone;
            if (s.avoidDaysLeft <= 0) return Avoidance.None;
            return s.strikes <= 1 ? Avoidance.OtherCar : Avoidance.OtherTrain;
        }

        /// <summary>
        /// 她還會不會出現在你搭的車上（她的行程排到同一班時）：沒有在躲你，而且沒有因為結局而離開這條線
        /// （普通結局之後她調職了；壞結局之後她不再出現）。
        /// </summary>
        public bool CanShareTrain(string characterId)
        {
            if (Ending == Ending.Normal || Ending == Ending.Bad) return false;
            return AvoidanceOf(characterId) == Avoidance.None;
        }

        /// <summary>
        /// 一天結束（day 是通勤的那一天）：更新戒心和躲你的天數，檢查結局。回傳「這一天剛發生的結局」，沒有就是 None。
        /// </summary>
        public Ending EndDay(string characterId, int day)
        {
            RelationshipState s = _relationships.Live(characterId);
            if (s.strikes < Settings.strikesForBadEnding)
            {
                if (s.avoidDaysLeft > 0)
                {
                    s.avoidDaysLeft--;
                    if (s.avoidDaysLeft == 0) s.wariness = 0; // 躲完了：再給一次機會
                }
                else if (s.wariness >= Settings.warinessThreshold)
                {
                    s.strikes++;
                    if (s.strikes < Settings.strikesForBadEnding)
                        s.avoidDaysLeft = s.strikes == 1 ? Settings.firstAvoidDays : Settings.secondAvoidDays;
                }
                else if (s.wariness > 0)
                {
                    s.wariness = Math.Max(0, s.wariness - Settings.warinessDecayPerDay);
                }
            }

            if (s.stage == RelationshipStage.Lovers && LoversSinceDay < 0) LoversSinceDay = day;
            if (HasEnded) return Ending.None;

            Ending reached = Ending.None;
            if (s.strikes >= Settings.strikesForBadEnding) reached = Ending.Bad;
            else if (s.stage == RelationshipStage.Lovers
                && (day >= Settings.DeadlineDay
                    || Settings.CommuteDaysBetween(LoversSinceDay, day) >= Settings.goodEndingCommuteDaysAfterLovers))
                reached = Ending.Good;
            else if (day >= Settings.DeadlineDay) reached = Ending.Normal;

            if (reached != Ending.None)
            {
                Ending = reached;
                EndingDay = day;
                EndingStage = s.stage;
            }
            return reached;
        }

        public RouteSaveData Capture()
        {
            return new RouteSaveData
            {
                ending = (int)Ending,
                endingDay = EndingDay,
                endingStage = (int)EndingStage,
                loversSinceDay = LoversSinceDay,
            };
        }

        public void Restore(RouteSaveData data)
        {
            if (data == null) data = new RouteSaveData();
            Ending = Enum.IsDefined(typeof(Ending), data.ending) ? (Ending)data.ending : Ending.None;
            EndingDay = Ending == Ending.None ? -1 : data.endingDay;
            EndingStage = Enum.IsDefined(typeof(RelationshipStage), data.endingStage) ? (RelationshipStage)data.endingStage : RelationshipStage.Recognized;
            LoversSinceDay = data.loversSinceDay < 0 ? -1 : data.loversSinceDay;
        }
    }
}
