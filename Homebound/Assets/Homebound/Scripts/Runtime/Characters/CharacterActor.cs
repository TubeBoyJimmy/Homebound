using System;
using System.Collections.Generic;
using UnityEngine;
using Homebound.Core;
using UniVRM10;

namespace Homebound.Runtime.Characters
{
    /// <summary>
    /// 場景裡的一個角色：把定義檔、授權資訊和各個部件（身體、表情、視線、眨眼）放在一起，
    /// 讓除錯面板、測試和之後的事件系統從同一個地方找到她。
    /// 膠囊佔位也有這個元件（<see cref="IsPlaceholder"/> = true，部件都是 null）。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CharacterActor : MonoBehaviour
    {
        static readonly List<CharacterActor> ActiveList = new List<CharacterActor>();
        /// <summary>所有還沒刪掉的角色，包括暫時不在場（停用）的：換地點時，她不在新地點就先停用，之後再找回來。</summary>
        static readonly List<CharacterActor> AllList = new List<CharacterActor>();

        public static IReadOnlyList<CharacterActor> Active => ActiveList;

        public static CharacterActor Find(string characterId)
        {
            foreach (CharacterActor actor in ActiveList)
            {
                if (actor.CharacterId == characterId) return actor;
            }
            return null;
        }

        /// <summary>和 <see cref="Find"/> 一樣，但也找得到暫時停用（不在目前地點）的角色。</summary>
        public static CharacterActor FindIncludingInactive(string characterId)
        {
            foreach (CharacterActor actor in AllList)
            {
                if (actor != null && actor.CharacterId == characterId) return actor;
            }
            return null;
        }

        /// <summary>序列化欄位：角色還在場景裡時，Unity 清理資源不會把定義檔銷毀。</summary>
        [SerializeField] CharacterDefinition definition;

        public CharacterDefinition Definition => definition;
        public string CharacterId { get; private set; } = "";
        public bool IsPlaceholder { get; private set; }
        /// <summary>模型的授權資訊；讀不到時是 null。</summary>
        public ModelLicense License { get; private set; }
        public IReadOnlyList<string> LicenseWarnings { get; private set; } = Array.Empty<string>();
        public Vrm10Instance Vrm { get; private set; }
        public CharacterBody Body { get; private set; }
        public CharacterFace Face { get; private set; }
        public CharacterGaze Gaze { get; private set; }
        public CharacterBlink Blink { get; private set; }

        internal void InitModel(CharacterDefinition definition, Vrm10Instance vrm, ModelLicense license,
            IReadOnlyList<string> licenseWarnings, CharacterBody body, CharacterFace face, CharacterGaze gaze, CharacterBlink blink)
        {
            this.definition = definition;
            CharacterId = definition.characterId;
            Vrm = vrm;
            License = license;
            LicenseWarnings = licenseWarnings;
            Body = body;
            Face = face;
            Gaze = gaze;
            Blink = blink;
        }

        internal void InitPlaceholder(CharacterDefinition definition)
        {
            this.definition = definition;
            CharacterId = definition.characterId;
            IsPlaceholder = true;
        }

        void Awake()
        {
            if (!AllList.Contains(this)) AllList.Add(this);
        }

        void OnEnable()
        {
            if (!ActiveList.Contains(this)) ActiveList.Add(this);
            if (!AllList.Contains(this)) AllList.Add(this);
        }

        void OnDisable()
        {
            ActiveList.Remove(this);
        }

        void OnDestroy()
        {
            AllList.Remove(this);
        }
    }
}
