using System;
using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Audio
{
    /// <summary>背景音樂的播放清單（每個地點放哪一個，見 <see cref="Music.PlaylistFor"/>）。</summary>
    public enum MusicPlaylist
    {
        /// <summary>不放音樂（電影院、機廠的車廂、受困的電梯）。</summary>
        None,
        /// <summary>咖啡廳：爵士、LoFi。</summary>
        Cafe,
        /// <summary>水族館：夢幻、極光（無縫循環）。</summary>
        Aquarium,
        /// <summary>餐廳（街角的洋食屋）：輕的 Bossa Nova。</summary>
        Restaurant,
        /// <summary>其他地方和標題畫面：輕鬆、不干擾的「散步」。</summary>
        Stroll,
    }

    /// <summary>曲目表的一首：id、檔案（還沒產生時是空的）、播放清單、要不要無縫循環、音量、長度、作曲的說明。</summary>
    [Serializable]
    public sealed class MusicTrack
    {
        [Tooltip("曲子的 id（Music 的常數；也是 Audio/Music/Generated 裡的檔名）")]
        public string id;

        [Tooltip("檔案。WAV 不進版本控制：沒有產生的時候是空的（Missing），遊戲會跳過這一首")]
        public AudioClip clip;

        public MusicPlaylist playlist = MusicPlaylist.Stroll;

        [Tooltip("無縫循環（水族館）：播完直接從頭接著播，不留空白")]
        public bool seamlessLoop;

        [Tooltip("這一首的音量（0–1）：再乘上音樂的群組音量。檔案都調到一樣的響度，這裡只做細調。在這裡調過的，重新產生時保留")]
        [Range(0f, 1f)] public float volume = 0.5f;

        [Tooltip("長度（秒，產生器寫的，給人看）")]
        public float seconds;

        [Tooltip("調、速度、和弦進行、曲式、編曲（產生器寫的說明，只給人看）")]
        [TextArea(2, 6)] public string note;

        /// <summary>有檔案可以播。</summary>
        public bool Playable => clip != null;
    }

    /// <summary>
    /// 背景音樂的曲目表（Assets/Homebound/Content/Audio/MusicLibrary.asset，聲音表 <see cref="SoundBank.music"/> 引用它）。
    /// 曲子是 Editor 的產生器用程式作曲、合成的（Homebound／聲音／重新產生音樂）；WAV 很大、不進版本控制，所以 <see cref="MusicTrack.clip"/> 可能是空的：
    /// <see cref="Validate"/> 不把「沒有檔」當成問題（<see cref="MissingClips"/> 另外列），<see cref="MusicDirector"/> 跳過沒有檔的曲子。
    /// </summary>
    [CreateAssetMenu(menuName = "Homebound/音樂的曲目表", fileName = "MusicLibrary")]
    public sealed class MusicLibrary : ScriptableObject
    {
        public List<MusicTrack> tracks = new List<MusicTrack>();

        public MusicTrack Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (MusicTrack t in tracks)
                if (t != null && t.id == id) return t;
            return null;
        }

        /// <summary>這個播放清單裡的曲子填進 into（先清空；不配置記憶體）。playableOnly：只要有檔案的。</summary>
        public void Collect(MusicPlaylist playlist, List<MusicTrack> into, bool playableOnly)
        {
            into.Clear();
            foreach (MusicTrack t in tracks)
                if (t != null && t.playlist == playlist && (!playableOnly || t.Playable)) into.Add(t);
        }

        /// <summary>檢查曲目表；回傳問題（空的代表沒問題）：id 不重複、<see cref="Music.All"/> 每一首都有、音量在 0–1、有播放清單、無縫循環只用在水族館。沒有檔不算問題。</summary>
        public List<string> Validate()
        {
            var problems = new List<string>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < tracks.Count; i++)
            {
                MusicTrack t = tracks[i];
                string who = t != null && !string.IsNullOrEmpty(t.id) ? t.id : $"第 {i + 1} 首";
                if (t == null)
                {
                    problems.Add($"{who}：是空的");
                    continue;
                }
                if (string.IsNullOrEmpty(t.id)) problems.Add($"{who}：沒有 id");
                else if (!ids.Add(t.id)) problems.Add($"{who}：id 重複");
                if (float.IsNaN(t.volume) || t.volume < 0f || t.volume > 1f) problems.Add($"{who}：音量 {t.volume} 不在 0–1");
                if (t.playlist == MusicPlaylist.None) problems.Add($"{who}：沒有播放清單");
                if (t.seamlessLoop && t.playlist != MusicPlaylist.Aquarium) problems.Add($"{who}：只有水族館的曲子是無縫循環");
            }
            foreach (string id in Music.All)
                if (!ids.Contains(id)) problems.Add($"{id}：曲目表裡沒有這一首（Music.All 裡的每一首都要有）");
            return problems;
        }

        /// <summary>還沒有檔案的曲子（WAV 沒有產生；遊戲會跳過它們）。</summary>
        public List<string> MissingClips()
        {
            var missing = new List<string>();
            foreach (MusicTrack t in tracks)
                if (t != null && !t.Playable) missing.Add(t.id);
            return missing;
        }
    }
}
