using System;
using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Audio
{
    /// <summary>
    /// 聲音的群組：各有一個音量（遊戲設定的「音效」頁，<see cref="AudioService"/> 讀 <c>GameSettings</c>；測試可以用 <see cref="AudioService.SetGroupVolume"/>），
    /// 和總音量相乘。
    /// </summary>
    public enum SoundGroup
    {
        /// <summary>環境聲（車廂、月台的底）：要「在那裡但不吵」。</summary>
        Ambience,
        /// <summary>音效（門、列車、腳步）。</summary>
        Effects,
        /// <summary>介面（對話、選項、手機、選單）：最小聲。</summary>
        Interface,
        /// <summary>背景音樂（<see cref="MusicDirector"/>；曲子在 <see cref="MusicLibrary"/>，不在聲音表的條目裡）：襯底，不能蓋過環境聲和提示音。</summary>
        Music,
    }

    /// <summary>有好幾個檔（變化）時，每次播哪一個。</summary>
    public enum ClipOrder
    {
        /// <summary>隨機，但不會連續兩次同一個（腳步）。</summary>
        RandomNoRepeat,
        /// <summary>照順序輪流。</summary>
        RoundRobin,
    }

    /// <summary>聲音表的一筆：一個 id、一到數個檔、預設的音量和音高、循環、2D／3D、群組。</summary>
    [Serializable]
    public sealed class SoundEntry
    {
        [Tooltip("聲音的 id（Sounds 的常數）")]
        public string id;

        [Tooltip("檔案（一到數個變化）。由產生器（Homebound／聲音／重新產生全部）填")]
        public List<AudioClip> clips = new List<AudioClip>();

        public ClipOrder order = ClipOrder.RandomNoRepeat;

        [Tooltip("預設的音量（0–1）：再乘上群組的音量和總音量。在這裡調過的，重新產生時不會被蓋掉")]
        [Range(0f, 1f)] public float volume = 0.5f;

        [Tooltip("每次播放的音高在這個範圍裡隨機（1 = 原本的音高）")]
        public float pitchMin = 1f;
        public float pitchMax = 1f;

        [Tooltip("循環播放（環境聲、列車滾動聲）")]
        public bool loop;

        [Tooltip("有位置的聲音（3D）：PlayAt／PlayOn 時 spatialBlend = 1，照最近／最遠距離衰減。Play（2D）照樣可以用")]
        public bool spatial;

        [Tooltip("3D：在這個距離以內是原本的音量（公尺）")]
        public float minDistance = 1f;

        [Tooltip("3D：超過這個距離就不再變小（公尺；Unity 的對數衰減）")]
        public float maxDistance = 15f;

        public SoundGroup group = SoundGroup.Effects;

        [Tooltip("屬於地點的聲音：換地點時（畫面淡出時）一起淡出、地點換掉時停掉。介面、腳步不屬於地點")]
        public bool followsLocation = true;

        [Tooltip("不進版本控制的長循環（超過 20 秒的環境聲，比照背景音樂）：檔案可能還沒產生（Homebound／聲音／重新產生全部），那時這一筆就安靜、不算錯")]
        public bool untracked;

        [Tooltip("合成的方法（產生器寫的說明，只給人看）")]
        [TextArea(1, 4)] public string note;
    }

    /// <summary>
    /// 聲音表（Assets/Homebound/Content/Audio/SoundBank.asset，由內容清單 <see cref="Content.ContentLibrary"/> 引用）：
    /// 每個 id 一筆，播放時用 id 找。檔案和這張表由 Editor 的產生器建立、更新（Homebound／聲音／重新產生全部）；
    /// 音量、音高範圍、距離可以在 Inspector 調，重新產生時保留。
    /// </summary>
    [CreateAssetMenu(menuName = "Homebound/聲音表", fileName = "SoundBank")]
    public sealed class SoundBank : ScriptableObject
    {
        /// <summary>音高的合理範圍（太低太高都不是「輕微的變化」）。</summary>
        public const float MinPitch = 0.5f;
        public const float MaxPitch = 2f;

        public List<SoundEntry> entries = new List<SoundEntry>();

        [Tooltip("背景音樂的曲目表（Assets/Homebound/Content/Audio/MusicLibrary.asset）。由音樂的產生器（Homebound／聲音／重新產生音樂）接上")]
        public MusicLibrary music;

        [NonSerialized] Dictionary<string, SoundEntry> _index;

        /// <summary>依 id 找；找不到回傳 null。第一次呼叫時建索引（之後不配置記憶體）。</summary>
        public SoundEntry Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (_index == null) RebuildIndex();
            return _index.TryGetValue(id, out SoundEntry entry) ? entry : null;
        }

        /// <summary>表改過之後（Editor 的產生器、測試）重建索引。</summary>
        public void RebuildIndex()
        {
            _index = new Dictionary<string, SoundEntry>(entries.Count, StringComparer.Ordinal);
            foreach (SoundEntry e in entries)
                if (e != null && !string.IsNullOrEmpty(e.id) && !_index.ContainsKey(e.id)) _index.Add(e.id, e);
        }

        void OnValidate()
        {
            _index = null;
        }

        /// <summary>
        /// 檢查聲音表；回傳問題清單（空的代表沒問題）：id 不重複、<see cref="Sounds.All"/> 每一個都有、每一筆都有檔（沒有空的）、
        /// 音量在 0–1、音高的範圍合理、3D 的距離合理、循環的那一筆只有一個檔。
        /// </summary>
        public List<string> Validate()
        {
            var problems = new List<string>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < entries.Count; i++)
            {
                SoundEntry e = entries[i];
                string who = e != null && !string.IsNullOrEmpty(e.id) ? e.id : $"第 {i + 1} 筆";
                if (e == null)
                {
                    problems.Add($"{who}：是空的");
                    continue;
                }
                if (string.IsNullOrEmpty(e.id)) problems.Add($"{who}：沒有 id");
                else if (!ids.Add(e.id)) problems.Add($"{who}：id 重複");
                if (e.clips == null || e.clips.Count == 0) problems.Add($"{who}：沒有檔");
                else
                {
                    // 不進版本控制的長循環：檔案還沒產生是正常的（列在 MissingClips，不算錯）
                    if (!e.untracked)
                        for (int c = 0; c < e.clips.Count; c++)
                            if (e.clips[c] == null) problems.Add($"{who}：第 {c + 1} 個檔是空的");
                    if (e.loop && e.clips.Count != 1) problems.Add($"{who}：循環的聲音只能有一個檔");
                }
                if (float.IsNaN(e.volume) || e.volume < 0f || e.volume > 1f) problems.Add($"{who}：音量 {e.volume} 不在 0–1");
                if (e.pitchMin < MinPitch || e.pitchMax > MaxPitch || e.pitchMin > e.pitchMax)
                    problems.Add($"{who}：音高範圍 {e.pitchMin}–{e.pitchMax} 不合理（{MinPitch}–{MaxPitch}，下限不能大於上限）");
                if (e.spatial && (e.minDistance <= 0f || e.maxDistance <= e.minDistance))
                    problems.Add($"{who}：3D 的距離不合理（最近 {e.minDistance}、最遠 {e.maxDistance}）");
                if (e.group == SoundGroup.Interface && e.followsLocation) problems.Add($"{who}：介面的聲音不屬於地點");
            }
            foreach (string id in Sounds.All)
                if (!ids.Contains(id)) problems.Add($"{id}：聲音表裡沒有這一筆（Sounds.All 裡的每一個都要有）");
            return problems;
        }

        /// <summary>還沒產生的檔（不進版本控制的長循環；除錯、產生器的摘要用）：每一筆「id」。</summary>
        public List<string> MissingClips()
        {
            var missing = new List<string>();
            foreach (SoundEntry e in entries)
            {
                if (e == null || string.IsNullOrEmpty(e.id)) continue;
                bool any = false;
                if (e.clips != null)
                    foreach (AudioClip c in e.clips)
                        if (c == null) any = true;
                if (any || e.clips == null || e.clips.Count == 0) missing.Add(e.id);
            }
            return missing;
        }
    }
}
