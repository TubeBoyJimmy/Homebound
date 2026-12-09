using System.Collections.Generic;
using UnityEngine;
using Homebound.Core;

namespace Homebound.Runtime.Content
{
    /// <summary>
    /// 一種同意請求的定義檔（例如「打招呼」「牽手」）。對話腳本用 id 指到它：<c>&lt;&lt;ask "greet"&gt;&gt;</c>。
    /// 至少要有一個她會說「現在不要」的心情（R6，開機時檢查，不合格就不能開始遊戲）。
    /// </summary>
    [CreateAssetMenu(menuName = "Homebound/同意請求", fileName = "ConsentRequest")]
    public sealed class ConsentRequestAsset : ScriptableObject
    {
        public ConsentRequestDefinition definition = new ConsentRequestDefinition();

        /// <summary>轉成 Core 的資料模型（複本，改它不會改到定義檔）。</summary>
        public ConsentRequestDefinition ToDefinition()
        {
            ConsentRequestDefinition d = definition ?? new ConsentRequestDefinition();
            return new ConsentRequestDefinition
            {
                id = d.id,
                askMinimumStage = d.askMinimumStage,
                minimumStage = d.minimumStage,
                minimumAffection = d.minimumAffection,
                minimumTrust = d.minimumTrust,
                declineMoods = d.declineMoods == null ? new List<Mood>() : new List<Mood>(d.declineMoods),
                isMilestone = d.isMilestone,
                milestoneStage = d.milestoneStage,
                companionDestination = d.companionDestination ?? string.Empty,
                alternativeDestinations = d.alternativeDestinations == null ? new List<string>() : new List<string>(d.alternativeDestinations),
            };
        }
    }
}
