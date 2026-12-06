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
        public ParticipantCondition PlayerCondition { get; set; } = ParticipantCondition.Awake;
        public ParticipantCondition CharacterCondition { get; set; } = ParticipantCondition.Awake;
        /// <summary>這個事件裡最近一次同意的結果（除錯面板、接受拒絕用）。</summary>
        public ConsentResolution LastResolution { get; private set; }
        public bool IsEnded { get; private set; }

        internal EventSession(GameState state, string eventId, string instanceId, string characterId, Action<EventSession> onEnded)
        {
            _state = state;
            EventId = eventId;
            InstanceId = instanceId;
            CharacterId = characterId;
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

        /// <summary>玩家詢問她；她依關係與心情回答。</summary>
        public ConsentResolution Ask(string requestId)
        {
            RequireActive();
            ConsentResolution resolution = _state.Consent.PlayerAsks(InstanceId, _state.ConsentRequests.Get(requestId),
                CharacterId, PlayerCondition, CharacterCondition);
            return Record(resolution);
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

        /// <summary>她剛拒絕了玩家，玩家好好接受了 → 信任增加（R10）。最近一次不是她的拒絕時，什麼都不做。</summary>
        public bool RespectLastRefusal()
        {
            RequireActive();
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
            if (resolution.IsAccepted && resolution.IsMilestone
                && (int)resolution.MilestoneStage == (int)_state.Relationships.StageOf(CharacterId) + 1)
            {
                _state.Relationships.AdvanceStage(resolution);
            }
            return resolution;
        }

        void RequireActive()
        {
            if (IsEnded) throw new InvalidOperationException($"事件 {InstanceId} 已經結束。");
        }
    }
}
