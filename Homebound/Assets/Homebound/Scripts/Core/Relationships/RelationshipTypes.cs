using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>關係階段（DESIGN.md §2.5）。只能靠里程碑同意一階一階往前。</summary>
    public enum RelationshipStage
    {
        Recognized = 0,   // 認得臉
        Acquaintance = 1, // 點頭之交
        Chatting = 2,     // 聊得來
        Friends = 3,      // 朋友
        Dating = 4,       // 曖昧
        Lovers = 5,       // 戀人
    }

    /// <summary>當天的心情。影響她想不想聊、會不會答應；因為累而拒絕不代表關係變差。</summary>
    public enum Mood { Neutral, Happy, Tired, Stressed }

    /// <summary>數值變化的來源。用來在程式層面擋住「未經邀請的接觸帶來進度」（R12）。</summary>
    public enum ChangeSource
    {
        /// <summary>一般互動：打招呼、遞東西、讓座……</summary>
        Interaction,
        /// <summary>對話選項。</summary>
        Dialogue,
        /// <summary>事件結果。</summary>
        Event,
        /// <summary>同意之後的行為，或好好接受了拒絕。</summary>
        ConsentFollowUp,
        /// <summary>未經邀請的接觸：只能讓數值下降。</summary>
        BoundaryViolation,
        /// <summary>除錯面板。</summary>
        Debug,
    }

    /// <summary>和某個角色的關係狀態（會存檔）。</summary>
    [Serializable]
    public sealed class RelationshipState
    {
        public string characterId;
        public int familiarity;
        public int affection;
        public int trust;
        public Mood mood;
        public RelationshipStage stage;
        public List<string> flags = new List<string>();

        public RelationshipState Clone()
        {
            var copy = (RelationshipState)MemberwiseClone();
            copy.flags = flags == null ? new List<string>() : new List<string>(flags);
            return copy;
        }
    }

    /// <summary>一次數值變化；正數代表增加。</summary>
    public readonly struct RelationshipDelta
    {
        public readonly int Familiarity;
        public readonly int Affection;
        public readonly int Trust;

        public RelationshipDelta(int familiarity = 0, int affection = 0, int trust = 0)
        {
            Familiarity = familiarity;
            Affection = affection;
            Trust = trust;
        }

        public bool HasIncrease => Familiarity > 0 || Affection > 0 || Trust > 0;

        public override string ToString()
        {
            return $"熟悉度 {Familiarity:+0;-0;0}、好感 {Affection:+0;-0;0}、信任 {Trust:+0;-0;0}";
        }
    }

    /// <summary>一筆數值變化紀錄（除錯面板用，不存檔）。</summary>
    public sealed class RelationshipChange
    {
        public string CharacterId;
        public ChangeSource Source;
        public string Reason;
        /// <summary>要求的變化。</summary>
        public RelationshipDelta Requested;
        /// <summary>夾在 0–100 之後實際發生的變化。</summary>
        public RelationshipDelta Applied;
    }
}
