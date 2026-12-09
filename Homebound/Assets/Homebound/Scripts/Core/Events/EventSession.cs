using System;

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
    /// </list>
    /// </summary>
    public sealed class EventSession
    {
        readonly GameState _state;
        readonly Action<EventSession> _onEnded;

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

        /// <summary>玩家現在能不能提出這個請求（對話選項要不要出現）。</summary>
        public bool CanAsk(string requestId)
        {
            RequireActive();
            return _state.Consent.CanAsk(InstanceId, _state.ConsentRequests.Get(requestId), CharacterId, PlayerCondition, CharacterCondition);
        }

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

        /// <summary>她主動提出邀請；她不會提出時回傳 null。回傳的邀請要等玩家用 <see cref="Answer"/> 回答。</summary>
        public ConsentOffer Offer(string requestId)
        {
            RequireActive();
            return _state.Consent.CharacterOffers(InstanceId, _state.ConsentRequests.Get(requestId),
                CharacterId, PlayerCondition, CharacterCondition);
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
            // 同行：她答應了「一起去某個地方」的請求 → 今天她會和你一起去（只代表她在場；到了那裡要做的事另外問）
            if (resolution.IsAccepted && !string.IsNullOrEmpty(resolution.CompanionDestination))
                _state.Company.Grant(resolution, Day);
            return resolution;
        }

        void RequireActive()
        {
            if (IsEnded) throw new InvalidOperationException($"事件 {InstanceId} 已經結束。");
        }
    }
}
