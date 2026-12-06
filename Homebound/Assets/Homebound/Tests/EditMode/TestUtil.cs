using NUnit.Framework;
using Homebound.Core;

namespace Homebound.Tests.EditMode
{
    /// <summary>測試共用工具。準備資料也走正規流程，不繞過規則。</summary>
    static class TestUtil
    {
        public const ParticipantCondition Awake = ParticipantCondition.Awake;

        /// <summary>用一連串「被接受的里程碑同意」，把關係推到指定階段（R4：沒有其他途徑）。</summary>
        public static void AdvanceTo(GameState state, string characterId, RelationshipStage target)
        {
            int step = 0;
            while (state.Relationships.StageOf(characterId) < target)
            {
                RelationshipStage current = state.Relationships.StageOf(characterId);
                // R6：每個請求都要有會說「現在不要」的心情；選一個和她現在心情不同的，準備步驟才會被接受
                Mood mood = state.Relationships.Get(characterId).mood;
                var milestone = new ConsentRequestDefinition
                {
                    id = "test_milestone_" + (current + 1),
                    minimumStage = current,
                    isMilestone = true,
                    milestoneStage = current + 1,
                    declineMoods = { mood == Mood.Stressed ? Mood.Tired : Mood.Stressed },
                };
                ConsentResolution r = state.Consent.PlayerAsks("test_setup_" + step++, milestone, characterId, Awake, Awake);
                Assert.AreEqual(ConsentOutcome.Accepted, r.Outcome, "測試準備：里程碑應該被接受");
                state.Relationships.AdvanceStage(r);
            }
        }

        /// <summary>直接設定數值（測試準備用，記為除錯來源）。</summary>
        public static void SetValues(GameState state, string characterId, int familiarity, int affection, int trust)
        {
            RelationshipState s = state.Relationships.Get(characterId);
            state.Relationships.Apply(characterId,
                new RelationshipDelta(familiarity - s.familiarity, affection - s.affection, trust - s.trust),
                ChangeSource.Debug, "測試準備");
        }
    }
}
