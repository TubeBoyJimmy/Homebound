using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>
    /// DESIGN.md §1 內容規則裡可以用程式檢查的部分。
    /// Editor 驗證器和測試共用這裡的判斷，讓每條規則只寫在一個地方。
    /// R1 的 20 歲、R8 的喝醉、R10、R13 原本是提案，2026-12-05 經使用者確認；要調整時各自只改一行。
    /// </summary>
    public static class ContentRules
    {
        /// <summary>
        /// R1 角色年齡下限。
        /// 訂 20 歲是為了避開「剛滿 18、還在讀高中」的模糊地帶。
        /// </summary>
        public const int MinimumCharacterAge = 20;

        /// <summary>
        /// R8：會關閉同意閘門的狀態：睡著、喝醉。
        /// </summary>
        static readonly ParticipantCondition[] GateClosingConditions =
        {
            ParticipantCondition.Asleep,
            ParticipantCondition.Intoxicated,
        };

        /// <summary>R10：她拒絕後玩家好好接受時，增加的信任。</summary>
        public const int TrustBonusForRespectingRefusal = 3;

        /// <summary>
        /// R10（2026-12-06 你改寫）：同一天又問一次她已經拒絕過的事、又被拒絕時，信任下降的量（白目）。
        /// 這一次好好接受也不加分。
        /// </summary>
        public const int TrustPenaltyForAskingAgainSameDay = 3;

        /// <summary>
        /// 同一天又問一次（白目）時，戒心增加的量（M5 第四批，壞結局的路；和信任扣的一樣多）。
        /// 未經邀請的接觸則是「信任扣多少、戒心就加多少」（見 RelationshipService.Apply）。她拒絕你，戒心不會增加。
        /// </summary>
        public const int WarinessForAskingAgainSameDay = TrustPenaltyForAskingAgainSameDay;

        /// <summary>R13：未經邀請進入女主角個人空間時，信任下降的量（M1b 的個人空間系統使用，跟 VR 的手一起做）。</summary>
        public const int TrustPenaltyForUninvitedContact = 10;

        /// <summary>R1：年齡一定要填（沒填視為 0），而且不能低於下限。</summary>
        public static bool IsAllowedCharacterAge(int age)
        {
            return age >= MinimumCharacterAge;
        }

        /// <summary>R8：這個狀態會不會關閉同意閘門。</summary>
        public static bool ClosesConsentGate(ParticipantCondition condition)
        {
            return Array.IndexOf(GateClosingConditions, condition) >= 0;
        }

        /// <summary>R1：檢查角色資料，回傳問題清單（空清單代表通過）。</summary>
        public static List<string> ValidateCharacter(CharacterProfile character)
        {
            var problems = new List<string>();
            if (character == null)
            {
                problems.Add("沒有角色資料");
                return problems;
            }
            if (string.IsNullOrEmpty(character.id)) problems.Add("角色 id 不能是空的");
            if (character.age <= 0) problems.Add($"{character.id}：沒有填年齡（R1）");
            else if (!IsAllowedCharacterAge(character.age))
                problems.Add($"{character.id}：年齡 {character.age} 低於下限 {MinimumCharacterAge}（R1）");
            return problems;
        }

        /// <summary>R17、R18：檢查地點資料。Private 地點不能掛乘客系統，「只有兩人」要靠地點本身成立。</summary>
        public static List<string> ValidateLocation(LocationProfile location)
        {
            var problems = new List<string>();
            if (location == null)
            {
                problems.Add("沒有地點資料");
                return problems;
            }
            if (string.IsNullOrEmpty(location.id)) problems.Add("地點 id 不能是空的");
            if (location.privacy == LocationPrivacy.Private && location.hasPassengers)
                problems.Add($"{location.id}：Private 地點不能掛乘客系統（R18）");
            return problems;
        }
    }
}
