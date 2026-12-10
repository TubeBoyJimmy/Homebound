using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>
    /// 一個正在進行的事件（例如 E1 掉落的員工證）。對話腳本只透過這個類別碰規則核心：
    /// 詢問、她的邀請與玩家的回答、好好接受拒絕、關係數值、旗標。規則寫在這裡和同意閘門，不依賴對話系統。
    /// <list type="bullet">
    /// <item>同意的結果一律由同意閘門產生（R4、R5）；這裡只是轉交。</item>
    /// <item>被接受的里程碑，只在剛好是「下一階」時推進關係階段；已經走過的里程碑什麼都不做，不會出錯。</item>
    /// <item>玩家回答她的邀請，只能經過 <see cref="Answer"/>；誰來呼叫它（對話選項、VR 的點頭）由 Runtime 決定，
    /// 腳本不能替玩家回答（R5）。</item>
    /// <item>事件結束時清掉這個事件的同意與拒絕紀錄（R11）。</item>
    /// <item>同一天又問一次她已經拒絕過的事、又被拒絕：信任下降，好好接受也不加分（R10 的改寫，<see cref="SameDayRefusals"/>）；戒心增加。</item>
    /// <item>被接受、而且請求有設同行目的地：建立同行（<see cref="Company"/>），事件結束之後她當天還會和你一起去那個地點。</item>
    /// <item>約會的去處（M5 第五批）：她答應的請求有列出替代的目的地時，只有在這個事件裡、只有她剛答應的那個同行計畫，
    /// 可以在那份清單裡換目的地（<see cref="ChooseDestination"/>）。事件結束之後不能再回頭改去處（R11：同意只在當下有效）。</item>
    /// </list>
    /// </summary>
    public sealed class EventSession
    {
        readonly GameState _state;
        readonly Action<EventSession> _onEnded;
        /// <summary>這個事件裡她答應而建立的同行計畫的流水號（同意結果的流水號從 1 開始；沒有就是 0）。</summary>
        int _grantedSequence;

        public string EventId { get; }
        /// <summary>這一次事件的 id，例如 <c>E1_dropped_badge@d0#1</c>。同意與拒絕只在同一個 id 裡有效。</summary>
        public string InstanceId { get; }
        public string CharacterId { get; }
        /// <summary>這個事件的日子（通勤時是出發那天，末班車過了午夜也不變）。「同一天」用這個判斷。</summary>
        public int Day { get; }
        /// <summary>最近一次她的拒絕，是不是同一天第二次被問同一件事（對話腳本的 <c>asked_again()</c>）。</summary>
        public bool LastRefusalWasRepeat { get; private set; }
        public ParticipantCondition PlayerCondition { get; set; } = ParticipantCondition.Awake;
        public ParticipantCondition CharacterCondition { get; set; } = ParticipantCondition.Awake;
        /// <summary>這個事件裡最近一次同意的結果（除錯面板、接受拒絕用）。</summary>
        public ConsentResolution LastResolution { get; private set; }
        public bool IsEnded { get; private set; }

        internal EventSession(GameState state, string eventId, string instanceId, string characterId, int day, Action<EventSession> onEnded)
        {
            _state = state;
            EventId = eventId;
            InstanceId = instanceId;
            CharacterId = characterId;
            Day = day;
            _onEnded = onEnded;
        }

        public RelationshipStage Stage => _state.Relationships.StageOf(CharacterId);
        public Mood Mood => _state.Relationships.Get(CharacterId).mood;

        /// <summary>
        /// 玩家現在能不能提出這個請求（對話選項要不要出現）。第八批：里程碑多出來的條件（知道她幾件事、回憶幾筆、好感、信任；
        /// <see cref="StoryState.MissingFor"/>）也在這裡：還不到時這個選項不出現。這些條件只決定能不能開口（R4），
        /// 她答不答應照舊只由同意閘門決定。
        /// </summary>
        public bool CanAsk(string requestId)
        {
            RequireActive();
            return _state.Consent.CanAsk(InstanceId, _state.ConsentRequests.Get(requestId), CharacterId, PlayerCondition, CharacterCondition)
                && MissingFor(requestId).Length == 0;
        }

        /// <summary>
        /// 這個請求還缺什麼才能開口（facts、memories、affection、trust，或空字串；第八批）。對話用 confess_missing() 讀，
        /// 拿來挑「你心裡的那一句話」（還想再多了解她一點／我們一起做過的事還不多）。不是她拒絕你的理由（R4）。
        /// </summary>
        public string MissingFor(string requestId) => CharacterId == _state.Story.CharacterId ? _state.Story.MissingFor(requestId) : string.Empty;

        /// <summary>「她的事」這一層（第八批）：對話的 learn、use、memory、spend 和選話題都經過這裡。</summary>
        public StoryState Story => _state.Story;

        /// <summary>這個事件所屬的遊戲狀態（對話系統用它帶著「走過節點幾次」存檔）。</summary>
        public GameState State => _state;

        /// <summary>
        /// 玩家詢問她；她依關係與心情回答（R9：同一天問過幾次不影響她的判斷）。她拒絕時：今天第一次 → 記下來；
        /// 今天已經拒絕過這件事 → 白目，信任馬上下降，之後好好接受也不加分（R10 的改寫）。
        /// </summary>
        public ConsentResolution Ask(string requestId)
        {
            RequireActive();
            ConsentResolution resolution = Record(_state.Consent.PlayerAsks(InstanceId, _state.ConsentRequests.Get(requestId),
                CharacterId, PlayerCondition, CharacterCondition));
            if (resolution.IsRefusalByCharacter)
            {
                if (_state.Refusals.WasRefused(Day, CharacterId, requestId))
                {
                    LastRefusalWasRepeat = true;
                    _state.Relationships.Apply(CharacterId,
                        new RelationshipDelta(trust: -ContentRules.TrustPenaltyForAskingAgainSameDay),
                        ChangeSource.ConsentFollowUp, $"{EventId}：同一天又問了一次她已經拒絕過的事（{requestId}）");
                    // 戒心：白目是不尊重界線的一種（壞結局的路）；只是被拒絕不會到這裡
                    _state.Relationships.AddWariness(CharacterId, ContentRules.WarinessForAskingAgainSameDay,
                        $"{EventId}：同一天又問了一次（{requestId}）");
                }
                else
                {
                    _state.Refusals.Record(Day, CharacterId, requestId);
                }
            }
            return resolution;
        }

        /// <summary>
        /// 她主動提出邀請；她不會提出時回傳 null。回傳的邀請要等玩家用 <see cref="Answer"/> 回答。
        /// 里程碑多出來的條件還不到時（第八批），她也不會提出（R4：數值只決定她會不會提出、你能不能開口）。
        /// </summary>
        public ConsentOffer Offer(string requestId)
        {
            RequireActive();
            ConsentRequestDefinition request = _state.ConsentRequests.Get(requestId);
            if (MissingFor(requestId).Length > 0) return null;
            return _state.Consent.CharacterOffers(InstanceId, request, CharacterId, PlayerCondition, CharacterCondition);
        }

        /// <summary>玩家回答她的邀請。答應和婉拒都是正常路線（R6）。</summary>
        public ConsentResolution Answer(ConsentOffer offer, bool accept)
        {
            RequireActive();
            if (offer == null) throw new ArgumentNullException(nameof(offer));
            if (offer.EventInstanceId != InstanceId) throw new InvalidOperationException("這個邀請不屬於目前的事件。");
            return Record(_state.Consent.PlayerAnswers(offer, accept, PlayerCondition, CharacterCondition));
        }

        /// <summary>
        /// 這個事件裡，這件事有沒有被同意過（R4、R11）。需要同意才能做的事件動作（例如讓座時她坐下），
        /// 在程式裡先查這個，不能只靠對話腳本的 if。
        /// </summary>
        public bool HasConsent(string requestId) => _state.Consent.HasConsent(InstanceId, requestId);

        /// <summary>
        /// 她剛拒絕了玩家，玩家好好接受了 → 信任增加（R10）。最近一次不是她的拒絕時，什麼都不做；
        /// 這次是同一天又問的（白目）也不加分。
        /// </summary>
        public bool RespectLastRefusal()
        {
            RequireActive();
            if (LastRefusalWasRepeat) return false;
            return _state.Consent.RespectRefusal(LastResolution);
        }

        /// <summary>對話或事件結果帶來的數值變化。原因會加上事件名稱，留在變化紀錄裡。</summary>
        public RelationshipDelta Relate(int familiarity, int affection, int trust, string reason)
        {
            RequireActive();
            return _state.Relationships.Apply(CharacterId, new RelationshipDelta(familiarity, affection, trust),
                ChangeSource.Dialogue, $"{EventId}：{reason}");
        }

        public void SetFlag(string flag)
        {
            RequireActive();
            _state.Relationships.SetFlag(CharacterId, flag);
        }

        public bool HasFlag(string flag)
        {
            return _state.Relationships.HasFlag(CharacterId, flag);
        }

        // ---- 約會的去處（M5 第五批）----

        /// <summary>她今天（這個事件的日子）答應一起去的地點（同行的目的地）；沒有同行就是空字串。台詞的 <c>going_to()</c>。</summary>
        public string CompanionDestination =>
            _state.Company.IsWith(CharacterId, Day) ? _state.Company.Current.DestinationId : string.Empty;

        /// <summary>
        /// 這個事件裡她剛答應的同行計畫可以去的地點（主要目的地在第一個，再來是請求列出的替代目的地）。
        /// 這個事件裡沒有她答應的同行、計畫已經被換掉、或事件已經結束時是空的。
        /// 只是 Core 這一層的清單：地點是不是登記過的 Public 地點、現在開不開，由 Runtime 另外檢查（R17）。
        /// </summary>
        public IReadOnlyList<string> DestinationChoices
        {
            get
            {
                CompanionPlan plan = PlanGrantedHere();
                return plan != null ? plan.AllowedDestinations : (IReadOnlyList<string>)Array.Empty<string>();
            }
        }

        /// <summary>
        /// 現在能不能把同行換到這個地點：只有這個事件裡她剛答應的那個計畫（還是目前的計畫、同一個角色、同一天），
        /// 而且地點在那個計畫自己的清單裡。事件結束之後一律不行（R11）。不丟例外。
        /// </summary>
        public bool CanChooseDestination(string destinationId)
        {
            return PlanGrantedHere() != null && _state.Company.CanChangeDestination(CharacterId, Day, destinationId);
        }

        /// <summary>
        /// 把同行換到這個地點（<see cref="CanChooseDestination"/> 成立時）；換了之後還是同一個計畫，只有目的地不同。
        /// 不能換時什麼都不做、回傳 false，不丟例外。她答應的是「一起出去」這一件事，去哪裡是答應之後才選，不是另外三個請求（R7）。
        /// </summary>
        public bool ChooseDestination(string destinationId)
        {
            return PlanGrantedHere() != null && _state.Company.ChangeDestination(CharacterId, Day, destinationId);
        }

        /// <summary>這個事件裡她答應而建立、而且還是目前的那個同行計畫；沒有（或事件已經結束）時是 null。</summary>
        CompanionPlan PlanGrantedHere()
        {
            if (IsEnded || _grantedSequence <= 0) return null;
            CompanionPlan plan = _state.Company.Current;
            return plan != null && plan.ResolutionSequence == _grantedSequence && plan.CharacterId == CharacterId && plan.Day == Day
                ? plan : null;
        }

        /// <summary>事件結束：清掉這個事件的同意與拒絕紀錄（R11）。可以重複呼叫。</summary>
        public void End()
        {
            if (IsEnded) return;
            IsEnded = true;
            _state.Consent.EndEvent(InstanceId);
            _onEnded?.Invoke(this);
        }

        ConsentResolution Record(ConsentResolution resolution)
        {
            LastResolution = resolution;
            LastRefusalWasRepeat = false;
            if (resolution.IsAccepted && resolution.IsMilestone
                && (int)resolution.MilestoneStage == (int)_state.Relationships.StageOf(CharacterId) + 1)
            {
                _state.Relationships.AdvanceStage(resolution);
            }
            // 同行：她答應了「一起去某個地方」的請求 → 今天她會和你一起去（只代表她在場；到了那裡要做的事另外問）。
            // 記下是這個事件建立的：去哪裡只能在這個事件裡選（R11）
            if (resolution.IsAccepted && !string.IsNullOrEmpty(resolution.CompanionDestination))
                _grantedSequence = _state.Company.Grant(resolution, Day).ResolutionSequence;
            return resolution;
        }

        void RequireActive()
        {
            if (IsEnded) throw new InvalidOperationException($"事件 {InstanceId} 已經結束。");
        }
    }
}
