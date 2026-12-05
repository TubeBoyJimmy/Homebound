using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>關係階段改變。</summary>
    public readonly struct StageChange
    {
        public readonly string CharacterId;
        public readonly RelationshipStage From;
        public readonly RelationshipStage To;

        public StageChange(string characterId, RelationshipStage from, RelationshipStage to)
        {
            CharacterId = characterId;
            From = from;
            To = to;
        }
    }

    /// <summary>進入某個地點。</summary>
    public readonly struct LocationVisit
    {
        public readonly string LocationId;
        public readonly LocationPrivacy Privacy;
        public readonly IReadOnlyList<string> Participants;

        public LocationVisit(string locationId, LocationPrivacy privacy, IReadOnlyList<string> participants)
        {
            LocationId = locationId;
            Privacy = privacy;
            Participants = participants ?? Array.Empty<string>();
        }
    }

    /// <summary>
    /// 對外的三種訊號（DESIGN.md §3.2）。外部內容只透過這裡接上來。
    /// 關係階段與同意結果只由 Core 發出，外部無法偽造；進入地點由 Runtime 的地點系統發出。
    /// </summary>
    public sealed class Signals
    {
        public event Action<StageChange> RelationshipStageChanged;
        public event Action<ConsentResolution> ConsentResolved;
        public event Action<LocationVisit> LocationEntered;

        internal void Publish(StageChange change)
        {
            RelationshipStageChanged?.Invoke(change);
        }

        internal void Publish(ConsentResolution resolution)
        {
            ConsentResolved?.Invoke(resolution);
        }

        /// <summary>由地點系統在玩家進入地點時呼叫。</summary>
        public void PublishLocationEntered(LocationVisit visit)
        {
            LocationEntered?.Invoke(visit);
        }
    }
}
