using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>同意事件的結果（DESIGN.md §2.6）。</summary>
    public enum ConsentOutcome
    {
        /// <summary>好。</summary>
        Accepted,
        /// <summary>她說「現在不要」（心情、疲累）。</summary>
        NotNow,
        /// <summary>她說「還不到時候」（關係條件還不夠）。</summary>
        NotYet,
        /// <summary>玩家婉拒了她的邀請。</summary>
        Declined,
        /// <summary>同意閘門關閉（有人睡著或喝醉）→ 無法詢問（R8）。</summary>
        Closed,
        /// <summary>這個事件裡已經被拒絕過，不能再問（R7）。</summary>
        AlreadyDeclined,
    }

    /// <summary>參與者當下的狀態（R8）。</summary>
    public enum ParticipantCondition { Awake, Asleep, Intoxicated }

    /// <summary>
    /// 一種同意請求的定義，例如「牽手」「交換聯絡方式」。
    /// 數值只決定「你能不能開口問」「她會不會提出」和她的回答；答不答應永遠是一個獨立的事件（R4）。
    /// </summary>
    [Serializable]
    public sealed class ConsentRequestDefinition
    {
        static readonly List<Mood> AllMoods = new List<Mood>((Mood[])Enum.GetValues(typeof(Mood)));

        public string id;

        /// <summary>關係到這個階段，玩家才能開口問（UI 才會顯示這個選項）。</summary>
        public RelationshipStage askMinimumStage = RelationshipStage.Recognized;

        /// <summary>她答應（或主動提出）需要的最低階段與數值；不夠時回答「還不到時候」。</summary>
        public RelationshipStage minimumStage = RelationshipStage.Recognized;
        public int minimumAffection;
        public int minimumTrust;

        /// <summary>
        /// 她當天心情是這些時，會回答「現在不要」。至少要有一個，但不能是全部的心情（見 <see cref="Validate"/>）：
        /// 這樣不論關係多好，她都可能說「不要」（R6，DESIGN.md §6 U11）。
        /// </summary>
        public List<Mood> declineMoods = new List<Mood>();

        /// <summary>里程碑請求：答應後，關係階段前進到 milestoneStage（DESIGN.md §2.5）。</summary>
        public bool isMilestone;
        public RelationshipStage milestoneStage;

        /// <summary>
        /// 同行的目的地（地點 id）：她答應之後，那一天會和你一起去這個地點（<see cref="Company"/>，DESIGN.md §5 M5 第四批）。
        /// 空白＝這個請求不帶同行。同行只代表「她在場」；到了那裡要做的任何事，照樣要另外問（R4、R11）。
        /// </summary>
        public string companionDestination = string.Empty;

        public List<string> Validate()
        {
            var problems = new List<string>();
            if (string.IsNullOrEmpty(id)) problems.Add("同意請求的 id 不能是空的");
            if (askMinimumStage > minimumStage)
                problems.Add($"{id}：能開口問的階段（{askMinimumStage}）不能高於她答應需要的階段（{minimumStage}）");
            if (minimumAffection < 0 || minimumTrust < 0) problems.Add($"{id}：數值門檻不能是負的");
            if (isMilestone && milestoneStage == RelationshipStage.Recognized)
                problems.Add($"{id}：里程碑必須指定要前進到的階段");
            // R6（U11）：只靠數值門檻不夠，關係好到超過門檻後她就永遠答應；所以至少要有一個會說「現在不要」的心情
            if (declineMoods == null || declineMoods.Count == 0)
                problems.Add($"{id}：至少要有一個她會說「現在不要」的心情（R6：同意一定可能得到「不要」）");
            else if (AllMoods.TrueForAll(declineMoods.Contains))
                problems.Add($"{id}：每一種心情都會拒絕，她永遠不會答應");
            return problems;
        }
    }

    /// <summary>
    /// 一次同意事件的結果。只能由 <see cref="ConsentGate"/> 產生，外部無法偽造。
    /// </summary>
    public sealed class ConsentResolution
    {
        /// <summary>流水號（從 1 開始），用來區分每一次結果。</summary>
        public int Sequence { get; }
        public string EventInstanceId { get; }
        public string RequestId { get; }
        public string InitiatorId { get; }
        public string ResponderId { get; }
        public ConsentOutcome Outcome { get; }
        public bool IsMilestone { get; }
        public RelationshipStage MilestoneStage { get; }
        /// <summary>這個請求帶的同行目的地（地點 id）；沒有就是空字串。只有被接受時才有意義（<see cref="Company"/>）。</summary>
        public string CompanionDestination { get; }

        internal ConsentResolution(int sequence, string eventInstanceId, string requestId, string initiatorId,
            string responderId, ConsentOutcome outcome, bool isMilestone, RelationshipStage milestoneStage,
            string companionDestination = null)
        {
            CompanionDestination = companionDestination ?? string.Empty;
            Sequence = sequence;
            EventInstanceId = eventInstanceId;
            RequestId = requestId;
            InitiatorId = initiatorId;
            ResponderId = responderId;
            Outcome = outcome;
            IsMilestone = isMilestone;
            MilestoneStage = milestoneStage;
        }

        public bool IsAccepted => Outcome == ConsentOutcome.Accepted;

        /// <summary>她拒絕了玩家的詢問（現在不要／還不到時候）。</summary>
        public bool IsRefusalByCharacter =>
            InitiatorId == CharacterIds.Player &&
            (Outcome == ConsentOutcome.NotNow || Outcome == ConsentOutcome.NotYet);

        /// <summary>這次同意事件中，玩家以外的那一方。</summary>
        public string CharacterId => InitiatorId == CharacterIds.Player ? ResponderId : InitiatorId;

        public override string ToString()
        {
            return $"#{Sequence} {EventInstanceId}/{RequestId}: {InitiatorId} → {ResponderId} = {Outcome}";
        }
    }

    /// <summary>她提出、等待玩家回答的邀請。</summary>
    public sealed class ConsentOffer
    {
        public string EventInstanceId { get; }
        public string CharacterId { get; }
        public ConsentRequestDefinition Request { get; }
        public bool IsAnswered { get; internal set; }

        internal ConsentOffer(string eventInstanceId, string characterId, ConsentRequestDefinition request)
        {
            EventInstanceId = eventInstanceId;
            CharacterId = characterId;
            Request = request;
        }
    }
}
