using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>
    /// 同意閘門（DESIGN.md §2.6，R4–R11）。同意結果只能由這裡產生。這個類別負責：
    /// <list type="bullet">
    /// <item>R5：她提出的邀請要等玩家回答；玩家的詢問由她回答。</item>
    /// <item>R6：兩邊都可能得到「不要」。每個請求至少要有一個她會說「現在不要」的心情，不合格的請求一律丟出例外（DESIGN.md §6 U11）；
    /// 玩家回答她的邀請時，「婉拒」永遠是選項之一（見 Runtime 的對話橋接）。</item>
    /// <item>R7：被拒絕後，同一個事件裡不能再問同一件事。</item>
    /// <item>R8：有人睡著（或喝醉）時閘門關閉。</item>
    /// <item>R9：她的回答只看關係與心情（見 <see cref="ConsentDecision"/>）。</item>
    /// <item>R10：拒絕不扣分；好好接受拒絕會增加信任。</item>
    /// <item>R11：同意只針對一件事、只在當下的事件有效。</item>
    /// </list>
    /// </summary>
    public sealed class ConsentGate
    {
        sealed class EventRecord
        {
            public readonly HashSet<string> Declined = new HashSet<string>();
            public readonly HashSet<string> Accepted = new HashSet<string>();
        }

        readonly RelationshipService _relationships;
        readonly Signals _signals;
        readonly Dictionary<string, EventRecord> _events = new Dictionary<string, EventRecord>();
        readonly HashSet<int> _respectedRefusals = new HashSet<int>();
        readonly List<ConsentResolution> _log = new List<ConsentResolution>();
        int _sequence;

        public ConsentGate(RelationshipService relationships, Signals signals)
        {
            _relationships = relationships ?? throw new ArgumentNullException(nameof(relationships));
            _signals = signals ?? throw new ArgumentNullException(nameof(signals));
        }

        /// <summary>所有同意事件的紀錄（除錯面板用，不存檔）。</summary>
        public IReadOnlyList<ConsentResolution> Log => _log;

        /// <summary>
        /// 玩家現在能不能提出這個請求（UI 用來決定要不要顯示選項）：
        /// 閘門沒關、這個事件裡還沒被拒絕過、關係到了可以開口的階段；
        /// 里程碑請求還要剛好是「下一個」階段（已經走過的里程碑不會再出現，太遠的也還不能問）。
        /// </summary>
        public bool CanAsk(string eventInstanceId, ConsentRequestDefinition request, string characterId,
            ParticipantCondition player, ParticipantCondition character)
        {
            RequireArguments(eventInstanceId, request, characterId);
            if (Precheck(eventInstanceId, request.id, player, character).HasValue) return false;
            RelationshipState relationship = _relationships.Live(characterId);
            if (!IsNextMilestoneOrNotMilestone(request, relationship.stage)) return false;
            return relationship.stage >= request.askMinimumStage;
        }

        /// <summary>里程碑請求只在「目前階段的下一階」時有意義；不是里程碑的請求一律成立。</summary>
        public static bool IsNextMilestoneOrNotMilestone(ConsentRequestDefinition request, RelationshipStage current)
        {
            return !request.isMilestone || (int)request.milestoneStage == (int)current + 1;
        }

        /// <summary>玩家詢問她；她依關係與心情回答，可能是「不要」（R6）。</summary>
        public ConsentResolution PlayerAsks(string eventInstanceId, ConsentRequestDefinition request, string characterId,
            ParticipantCondition player, ParticipantCondition character)
        {
            RequireArguments(eventInstanceId, request, characterId);
            ConsentOutcome outcome = Precheck(eventInstanceId, request.id, player, character)
                ?? ConsentDecision.Decide(request, _relationships.Live(characterId));
            return Resolve(eventInstanceId, request, CharacterIds.Player, characterId, outcome);
        }

        /// <summary>
        /// 她主動提出邀請。條件不夠時她不會提出（回傳 null）；閘門關閉或這個事件裡已被拒絕過，也不會提出。
        /// 回傳的邀請要等玩家用 <see cref="PlayerAnswers"/> 回答，回答之前不算同意（R5）。
        /// </summary>
        public ConsentOffer CharacterOffers(string eventInstanceId, ConsentRequestDefinition request, string characterId,
            ParticipantCondition player, ParticipantCondition character)
        {
            RequireArguments(eventInstanceId, request, characterId);
            if (Precheck(eventInstanceId, request.id, player, character).HasValue) return null;
            RelationshipState relationship = _relationships.Live(characterId);
            if (!IsNextMilestoneOrNotMilestone(request, relationship.stage)) return null;
            if (!ConsentDecision.WouldOffer(request, relationship)) return null;
            return new ConsentOffer(eventInstanceId, characterId, request);
        }

        /// <summary>玩家回答她的邀請。答應和婉拒都是正常路線（R6）。回答時有人睡著，結果是「無法詢問」。</summary>
        public ConsentResolution PlayerAnswers(ConsentOffer offer, bool accept,
            ParticipantCondition player, ParticipantCondition character)
        {
            if (offer == null) throw new ArgumentNullException(nameof(offer));
            if (offer.IsAnswered) throw new InvalidOperationException("這個邀請已經回答過了。");
            offer.IsAnswered = true;

            ConsentOutcome outcome = Precheck(offer.EventInstanceId, offer.Request.id, player, character)
                ?? (accept ? ConsentOutcome.Accepted : ConsentOutcome.Declined);
            return Resolve(offer.EventInstanceId, offer.Request, offer.CharacterId, CharacterIds.Player, outcome);
        }

        /// <summary>R11：只有在同一個事件裡、同一個請求被接受過，才算有同意。</summary>
        public bool HasConsent(string eventInstanceId, string requestId)
        {
            return eventInstanceId != null
                && _events.TryGetValue(eventInstanceId, out var record)
                && record.Accepted.Contains(requestId);
        }

        /// <summary>
        /// R10：她拒絕之後，玩家好好接受了 → 信任增加 <see cref="ContentRules.TrustBonusForRespectingRefusal"/>。
        /// 同一次拒絕只算一次。拒絕本身從不扣分。
        /// </summary>
        public bool RespectRefusal(ConsentResolution refusal)
        {
            if (refusal == null || !refusal.IsRefusalByCharacter) return false;
            if (!_respectedRefusals.Add(refusal.Sequence)) return false;
            if (ContentRules.TrustBonusForRespectingRefusal > 0)
            {
                _relationships.Apply(refusal.CharacterId,
                    new RelationshipDelta(trust: ContentRules.TrustBonusForRespectingRefusal),
                    ChangeSource.ConsentFollowUp, $"好好接受了拒絕（{refusal.RequestId}）");
            }
            return true;
        }

        /// <summary>事件結束：清掉這個事件的同意與拒絕紀錄（同意只在當下有效，R11）。</summary>
        public void EndEvent(string eventInstanceId)
        {
            if (eventInstanceId != null) _events.Remove(eventInstanceId);
        }

        ConsentOutcome? Precheck(string eventInstanceId, string requestId,
            ParticipantCondition player, ParticipantCondition character)
        {
            if (ContentRules.ClosesConsentGate(player) || ContentRules.ClosesConsentGate(character))
                return ConsentOutcome.Closed;
            if (_events.TryGetValue(eventInstanceId, out var record) && record.Declined.Contains(requestId))
                return ConsentOutcome.AlreadyDeclined;
            return null;
        }

        ConsentResolution Resolve(string eventInstanceId, ConsentRequestDefinition request,
            string initiatorId, string responderId, ConsentOutcome outcome)
        {
            if (!_events.TryGetValue(eventInstanceId, out var record))
            {
                record = new EventRecord();
                _events.Add(eventInstanceId, record);
            }

            switch (outcome)
            {
                case ConsentOutcome.Accepted:
                    record.Accepted.Add(request.id);
                    break;
                case ConsentOutcome.NotNow:
                case ConsentOutcome.NotYet:
                case ConsentOutcome.Declined:
                    record.Declined.Add(request.id);
                    break;
            }

            var resolution = new ConsentResolution(++_sequence, eventInstanceId, request.id, initiatorId, responderId,
                outcome, request.isMilestone, request.milestoneStage, request.companionDestination, request.alternativeDestinations);
            _log.Add(resolution);
            _signals.Publish(resolution);
            return resolution;
        }

        static void RequireArguments(string eventInstanceId, ConsentRequestDefinition request, string characterId)
        {
            if (string.IsNullOrEmpty(eventInstanceId)) throw new ArgumentException("事件 id 不能是空的", nameof(eventInstanceId));
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (string.IsNullOrEmpty(request.id)) throw new ArgumentException("同意請求沒有 id", nameof(request));
            if (string.IsNullOrEmpty(characterId) || characterId == CharacterIds.Player)
                throw new ArgumentException("必須指定玩家以外的角色", nameof(characterId));
            // R6（U11）：不合格的請求（例如她永遠會答應）不能拿來問，在這裡就擋下
            List<string> problems = request.Validate();
            if (problems.Count > 0) throw new ArgumentException("同意請求不合格：" + string.Join("；", problems), nameof(request));
        }
    }
}
