using System;

namespace Homebound.Core
{
    /// <summary>
    /// 她怎麼回應一個同意請求。輸入只有「請求本身」和「你們的關係（含當天心情）」。
    /// 地點、時間、是否受困都不是輸入，所以情境沒辦法變成施壓的理由（R9）。
    /// 第八批：知道她幾件事、回憶幾筆、錢、禮物都不是輸入（那些只決定能不能開口，見 EventSession.CanAsk）；
    /// 好感裡從禮物來的那一部分也不算（<see cref="AffectionForConsent"/>）。
    /// </summary>
    public static class ConsentDecision
    {
        public static ConsentOutcome Decide(ConsentRequestDefinition request, RelationshipState relationship)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (relationship == null) throw new ArgumentNullException(nameof(relationship));

            if (relationship.stage < request.minimumStage) return ConsentOutcome.NotYet;
            if (AffectionForConsent(relationship) < request.minimumAffection) return ConsentOutcome.NotYet;
            if (relationship.trust < request.minimumTrust) return ConsentOutcome.NotYet;
            if (request.declineMoods != null && request.declineMoods.Contains(relationship.mood)) return ConsentOutcome.NotNow;
            return ConsentOutcome.Accepted;
        }

        /// <summary>
        /// 她判斷時看的好感：扣掉從禮物來的那一部分（第八批：禮物和錢只動好感，不影響任何同意請求的結果；
        /// 同一個請求，有沒有送過禮物，她的回答一樣）。
        /// </summary>
        public static int AffectionForConsent(RelationshipState relationship)
        {
            int gift = Math.Max(0, Math.Min(relationship.giftAffection, relationship.affection));
            return relationship.affection - gift;
        }

        /// <summary>她會不會主動提出這個邀請：條件和她答應玩家詢問時相同。</summary>
        public static bool WouldOffer(ConsentRequestDefinition request, RelationshipState relationship)
        {
            return Decide(request, relationship) == ConsentOutcome.Accepted;
        }
    }
}
