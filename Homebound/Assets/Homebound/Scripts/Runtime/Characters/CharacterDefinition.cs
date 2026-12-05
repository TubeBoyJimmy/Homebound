using System.Collections.Generic;
using UnityEngine;
using Homebound.Core;

namespace Homebound.Runtime.Characters
{
    /// <summary>
    /// 角色定義檔：一個角色用哪個模型、哪個 Animator、幾歲。
    /// 年齡一定要填，而且不能低於 20（R1）。三道關卡都用 <see cref="Validate"/>：
    /// Editor 進入 Play Mode 前、打包前、執行時生成角色前，沒通過就擋下來。
    /// </summary>
    [CreateAssetMenu(menuName = "Homebound/角色定義檔", fileName = "Character")]
    public sealed class CharacterDefinition : ScriptableObject
    {
        public string characterId = CharacterIds.Heroine;
        public string displayName = "";

        [Tooltip("一定要填，不能低於 20（R1）。0 代表沒填。")]
        public int age;

        [Tooltip("模型檔，相對於 StreamingAssets 的路徑")]
        public string vrmFile = "Characters/Heroine.vrm";

        [Tooltip("人形動畫（預設用 Assets/Homebound/Animation/Character.controller）")]
        public RuntimeAnimatorController animatorController;

        [Tooltip("玩家不能進入的範圍半徑（公尺），從角色的中心線算起")]
        public float keepOutRadius = CharacterPresence.DefaultKeepOutRadius;

        public CharacterProfile ToProfile()
        {
            return new CharacterProfile { id = characterId, displayName = displayName, age = age };
        }

        /// <summary>回傳問題清單；空清單代表通過。</summary>
        public List<string> Validate()
        {
            List<string> problems = ContentRules.ValidateCharacter(ToProfile());
            if (string.IsNullOrEmpty(vrmFile)) problems.Add($"{characterId}：沒有指定模型檔");
            if (animatorController == null) problems.Add($"{characterId}：沒有指定 Animator，角色會維持 T 字姿勢");
            if (keepOutRadius <= 0f) problems.Add($"{characterId}：範圍半徑要大於 0（R13）");
            return problems;
        }
    }
}
