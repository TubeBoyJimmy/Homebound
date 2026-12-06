using System.Collections.Generic;
using UnityEngine;
using Homebound.Core;

namespace Homebound.Runtime.Content
{
    /// <summary>
    /// 一個事件的定義檔：發生條件（Core 的 <see cref="EventDefinition"/>）。
    /// 事件在場景裡要做的事（擺道具、什麼時候開始對話）寫在對應的事件腳本（Runtime.Events），用同一個 id 對起來。
    /// 你的內容層的事件請把 requiredPrivacy 設成 PrivateOnly（R17）。
    /// </summary>
    [CreateAssetMenu(menuName = "Homebound/事件", fileName = "Event")]
    public sealed class EventAsset : ScriptableObject
    {
        public EventDefinition definition = new EventDefinition();

        /// <summary>轉成 Core 的資料模型（複本，改它不會改到定義檔）。</summary>
        public EventDefinition ToDefinition()
        {
            EventDefinition d = definition ?? new EventDefinition();
            return new EventDefinition
            {
                id = d.id,
                characterId = d.characterId,
                locationIds = d.locationIds == null ? new List<string>() : new List<string>(d.locationIds),
                periods = d.periods == null ? new List<DeparturePeriod>() : new List<DeparturePeriod>(d.periods),
                requiredPrivacy = d.requiredPrivacy,
                requiresCharacterPresent = d.requiresCharacterPresent,
                minimumStage = d.minimumStage,
                maximumStage = d.maximumStage,
                minimumFamiliarity = d.minimumFamiliarity,
                minimumAffection = d.minimumAffection,
                minimumTrust = d.minimumTrust,
                requiredFlags = d.requiredFlags == null ? new List<string>() : new List<string>(d.requiredFlags),
                forbiddenFlags = d.forbiddenFlags == null ? new List<string>() : new List<string>(d.forbiddenFlags),
                chance = d.chance,
                cooldownDays = d.cooldownDays,
                oncePerSave = d.oncePerSave,
                priority = d.priority,
            };
        }
    }
}
