using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>
    /// 關係數值與階段（DESIGN.md §2.5）。
    /// 數值一律夾在 0–100，每次變化都記下來源與原因。
    /// 對外只給複本，所以外部程式改不到內部狀態：
    /// 數值只能透過 <see cref="Apply"/> 改，階段只能透過 <see cref="AdvanceStage"/> 改（R4）。
    /// </summary>
    public sealed class RelationshipService
    {
        public const int MinValue = 0;
        public const int MaxValue = 100;

        readonly Dictionary<string, RelationshipState> _states = new Dictionary<string, RelationshipState>();
        readonly List<RelationshipChange> _changes = new List<RelationshipChange>();
        readonly Signals _signals;

        public RelationshipService(Signals signals)
        {
            _signals = signals ?? throw new ArgumentNullException(nameof(signals));
        }

        /// <summary>所有數值變化的紀錄（除錯面板用，不存檔）。</summary>
        public IReadOnlyList<RelationshipChange> Changes => _changes;

        /// <summary>
        /// 取得和某個角色的關係（複本）。第一次取用時建立初始狀態：認得臉、數值都是 0。
        /// 修改這個複本不會影響遊戲狀態。
        /// </summary>
        public RelationshipState Get(string characterId)
        {
            return Live(characterId).Clone();
        }

        public RelationshipStage StageOf(string characterId)
        {
            return Live(characterId).stage;
        }

        /// <summary>
        /// 套用數值變化，回傳夾在 0–100 之後實際發生的變化。
        /// 來源是未經邀請的接觸時，只允許下降（R12）。
        /// </summary>
        public RelationshipDelta Apply(string characterId, RelationshipDelta delta, ChangeSource source, string reason)
        {
            if (source == ChangeSource.BoundaryViolation && delta.HasIncrease)
                throw new InvalidOperationException("R12：未經邀請的接觸不能讓任何數值上升。");

            var s = Live(characterId);
            int familiarity = s.familiarity, affection = s.affection, trust = s.trust;
            s.familiarity = Clamp(s.familiarity + delta.Familiarity);
            s.affection = Clamp(s.affection + delta.Affection);
            s.trust = Clamp(s.trust + delta.Trust);

            var applied = new RelationshipDelta(s.familiarity - familiarity, s.affection - affection, s.trust - trust);
            _changes.Add(new RelationshipChange
            {
                CharacterId = characterId,
                Source = source,
                Reason = reason ?? string.Empty,
                Requested = delta,
                Applied = applied,
            });
            return applied;
        }

        /// <summary>設定她當天的心情（每天開始時由遊戲決定）。</summary>
        public void SetMood(string characterId, Mood mood)
        {
            Live(characterId).mood = mood;
        }

        public bool HasFlag(string characterId, string flag)
        {
            return Live(characterId).flags.Contains(flag);
        }

        public void SetFlag(string characterId, string flag)
        {
            if (string.IsNullOrEmpty(flag)) throw new ArgumentException("旗標名稱不能是空的", nameof(flag));
            var flags = Live(characterId).flags;
            if (!flags.Contains(flag)) flags.Add(flag);
        }

        public void ClearFlag(string characterId, string flag)
        {
            Live(characterId).flags.Remove(flag);
        }

        /// <summary>
        /// 用一個被接受的里程碑同意，把關係階段往前推一階（R4）。
        /// 拒絕、非里程碑、或想跳階，都會丟出例外。數值到了也不會自動升級。
        /// </summary>
        public void AdvanceStage(ConsentResolution milestone)
        {
            if (milestone == null) throw new ArgumentNullException(nameof(milestone));
            if (!milestone.IsMilestone)
                throw new InvalidOperationException($"同意請求 {milestone.RequestId} 不是里程碑。");
            if (milestone.Outcome != ConsentOutcome.Accepted)
                throw new InvalidOperationException("只有被接受的里程碑同意，才能推進關係階段。");

            var s = Live(milestone.CharacterId);
            if ((int)milestone.MilestoneStage != (int)s.stage + 1)
                throw new InvalidOperationException(
                    $"關係階段只能前進一階：目前是 {s.stage}，里程碑要到 {milestone.MilestoneStage}。");

            var from = s.stage;
            s.stage = milestone.MilestoneStage;
            _signals.Publish(new StageChange(s.characterId, from, s.stage));
        }

        /// <summary>存檔用：深拷貝目前所有關係，依角色 id 排序。</summary>
        public List<RelationshipState> Capture()
        {
            var list = new List<RelationshipState>();
            foreach (var s in _states.Values) list.Add(s.Clone());
            list.Sort((a, b) => string.CompareOrdinal(a.characterId, b.characterId));
            return list;
        }

        /// <summary>讀檔用：以存檔內容取代目前狀態（不發出訊號、清空變化紀錄）。</summary>
        public void Restore(IEnumerable<RelationshipState> states)
        {
            _states.Clear();
            _changes.Clear();
            if (states == null) return;
            foreach (var s in states)
            {
                if (s == null || string.IsNullOrEmpty(s.characterId)) continue;
                var copy = s.Clone();
                copy.familiarity = Clamp(copy.familiarity);
                copy.affection = Clamp(copy.affection);
                copy.trust = Clamp(copy.trust);
                _states[copy.characterId] = copy;
            }
        }

        /// <summary>Core 內部用的正本（同意閘門、事件導演讀取用）。</summary>
        internal RelationshipState Live(string characterId)
        {
            if (string.IsNullOrEmpty(characterId)) throw new ArgumentException("角色 id 不能是空的", nameof(characterId));
            if (!_states.TryGetValue(characterId, out var state))
            {
                state = new RelationshipState { characterId = characterId };
                _states.Add(characterId, state);
            }
            return state;
        }

        static int Clamp(int value)
        {
            return value < MinValue ? MinValue : (value > MaxValue ? MaxValue : value);
        }
    }
}
