using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Menu;

namespace Homebound.Runtime.Audio
{
    /// <summary>背景音樂的一筆記帳：哪一首、哪個清單、什麼時候開始（不受時間縮放影響的時間）。</summary>
    public readonly struct MusicStart
    {
        public readonly string TrackId;
        public readonly MusicPlaylist Playlist;
        public readonly float Time;

        public MusicStart(string trackId, MusicPlaylist playlist, float time)
        {
            TrackId = trackId;
            Playlist = playlist;
            Time = time;
        }
    }

    /// <summary>
    /// 背景音樂（掛在 <see cref="AudioService"/> 底下，自己看現在的地點；標題畫面固定放「散步」）：
    /// <list type="bullet">
    /// <item>地點 → 播放清單（<see cref="Music.PlaylistFor"/>）。換地點時 <see cref="CrossfadeSeconds"/> 秒交叉淡接；清單一樣（例如月台 → 街道，都是散步）就不重頭播。
    /// 換地點的途中（舊的刪掉、新的還沒建好）照舊。</item>
    /// <item>一首播完隔 <see cref="GapMin"/>–<see cref="GapMax"/> 秒的空白再播下一首；同一個清單隨機、不連續重複（這裡用真的隨機，不用固定種子）。
    /// 無縫循環的曲子（水族館）一直接著播，不留空白（清單裡有別首的話，播完 <see cref="LoopCyclesBeforeChange"/> 圈換一首）。</item>
    /// <item>對話進行中壓低 <see cref="DialogueDuckDb"/> dB（<see cref="DuckSlideSeconds"/> 秒滑過去，結束後滑回來）；車廂行駛中再低一點（照行駛聲的大小）；
    /// 暫停選單開著時照樣播、低一點。</item>
    /// <item>音樂是 2D 的、不受暫停影響；淡入淡出用不受時間縮放影響的時間（Time.timeScale = 0 時照樣會動）。</item>
    /// <item>曲子的檔案不存在（WAV 不進版本控制，還沒產生）就跳過；一個清單一首都沒有就安靜，不報錯。</item>
    /// <item>測試時照 <see cref="AudioService"/> 的規則靜音；記帳查得到「現在哪個清單、哪一首、音量多少」（<see cref="CurrentPlaylist"/>、<see cref="CurrentTrackId"/>、<see cref="CurrentVolume"/>、<see cref="History"/>）。</item>
    /// </list>
    /// </summary>
    [DefaultExecutionOrder(900)]
    public sealed class MusicDirector : MonoBehaviour
    {
        public const float CrossfadeSeconds = 2f;
        /// <summary>一首播完、從安靜開始播下一首時的淡入（曲子本身有前奏，這裡只是保險）。</summary>
        public const float StartFadeSeconds = 1.5f;
        public const float GapMin = 4f;
        public const float GapMax = 10f;
        public const float DialogueDuckDb = -5f;
        public const float DuckSlideSeconds = 0.4f;
        /// <summary>車廂全速行駛時再壓低幾 dB（照行駛聲的大小，0–1）。</summary>
        public const float RidingDuckDb = -3f;
        public const float PausedDuckDb = -3f;
        public const int LoopCyclesBeforeChange = 2;
        public const int HistorySize = 32;

        sealed class Slot
        {
            public int Voice = -1;
            public MusicTrack Track;
            public float Fade;
            public float FadeTarget;
            public float FadeSpeed;
            public float StartedAt;
            public float Length;
            public bool Active => Voice >= 0;
        }

        AudioService _audio;
        GameRoot _root;
        MusicLibrary _library;
        CommuteAudio _commute;
        readonly Slot _a = new Slot(), _b = new Slot();
        Slot _current;
        MusicPlaylist _playlist = MusicPlaylist.None;
        bool _started;
        float _nextStartAt = -1f;
        string _lastTrack;
        float _duckDb;
        readonly List<MusicTrack> _candidates = new List<MusicTrack>(8);
        readonly MusicStart[] _history = new MusicStart[HistorySize];
        int _historyCount;

        /// <summary>指定的播放清單（標題畫面：散步）。None = 照地點。</summary>
        public MusicPlaylist ForcedPlaylist { get; set; } = MusicPlaylist.None;

        /// <summary>【可注入】對話是不是在進行中（壓低音樂用）。預設看 GameRoot 的對話；測試可以換成自己的。</summary>
        public System.Func<bool> DialogueActive { get; set; }

        public MusicLibrary Library => _library;
        /// <summary>現在的播放清單。</summary>
        public MusicPlaylist CurrentPlaylist => _playlist;
        /// <summary>現在在播（不含正在淡出的）的曲子；沒有就是 null（安靜、或兩首之間的空白）。</summary>
        public string CurrentTrackId => _current != null && _current.Active && _current.FadeTarget > 0f ? _current.Track.id : null;
        /// <summary>現在的曲子沒有靜音時應該有的音量（總音量 × 音樂的群組 × 曲子 × 淡入淡出 × 壓低）。</summary>
        public float CurrentVolume => _current != null && _current.Active ? _audio.MusicIntended(_current.Voice) : 0f;
        /// <summary>現在的曲子實際的音量（AudioSource.volume；測試時靜音是 0）。</summary>
        public float CurrentSourceVolume => _current != null && _current.Active ? _audio.MusicSourceVolume(_current.Voice) : 0f;
        /// <summary>現在壓低了幾 dB（對話、行駛、暫停；0 = 沒有壓）。</summary>
        public float DuckDb => _duckDb;
        /// <summary>在淡出的上一首（交叉淡接的時候；沒有就是 null）。</summary>
        public string FadingTrackId
        {
            get
            {
                Slot other = _current == _a ? _b : _a;
                return other.Active ? other.Track.id : null;
            }
        }
        /// <summary>下一首預定什麼時候開始（不受時間縮放影響的時間；沒有預定是 -1）。</summary>
        public float NextStartAt => _nextStartAt;
        /// <summary>開機以來開始播過幾首。</summary>
        public int StartCount => _historyCount;

        public void Init(AudioService audio, GameRoot root, MusicLibrary library)
        {
            _audio = audio;
            _root = root;
            _library = library;
            _commute = GetComponent<CommuteAudio>();
            _current = _a;
        }

        /// <summary>換一份曲目表（測試用：例如每一首都很短、或沒有檔的曲目表）。正在播的會淡出，照新的表重新挑。</summary>
        public void UseLibrary(MusicLibrary library)
        {
            _library = library;
            FadeOut(_a, CrossfadeSeconds);
            FadeOut(_b, CrossfadeSeconds);
            _playlist = MusicPlaylist.None;
            _started = false;
            _nextStartAt = -1f;
        }

        /// <summary>最近開始播的曲子（舊的在前），填進 into（先清空）。</summary>
        public void GetHistory(List<MusicStart> into)
        {
            into.Clear();
            int count = Mathf.Min(_historyCount, HistorySize);
            for (int i = count; i >= 1; i--) into.Add(_history[(_historyCount - i) % HistorySize]);
        }

        MusicPlaylist Desired()
        {
            if (ForcedPlaylist != MusicPlaylist.None) return ForcedPlaylist;
            LocationRoot location = LocationRoot.Current;
            // 換地點的途中（舊的刪掉、新的還沒建好）：照舊
            if (location == null) return _started ? _playlist : MusicPlaylist.None;
            return Music.PlaylistFor(location.Id);
        }

        void Update()
        {
            if (_audio == null) return;
            float now = Time.unscaledTime;
            float dt = Time.unscaledDeltaTime;

            // 被別人還掉的音源（例如場景換掉）：當成沒有了
            if (_a.Active && !_audio.IsMusicVoice(_a.Voice)) Clear(_a);
            if (_b.Active && !_audio.IsMusicVoice(_b.Voice)) Clear(_b);

            MusicPlaylist want = Desired();
            if (!_started || want != _playlist)
            {
                bool first = !_started;
                _started = true;
                _playlist = want;
                SwitchTo(want, now, first);
            }

            // 一首播完：還回去，排下一首（4–10 秒之後）；無縫循環的照樣接著播，播了幾圈之後可能換一首
            if (_current.Active && _current.FadeTarget > 0f)
            {
                float elapsed = now - _current.StartedAt;
                if (!_current.Track.seamlessLoop)
                {
                    if (elapsed >= _current.Length)
                    {
                        Clear(_current);
                        _nextStartAt = now + Random.Range(GapMin, GapMax);
                    }
                }
                else if (elapsed >= _current.Length * LoopCyclesBeforeChange && HasAnother(_current.Track))
                {
                    Crossfade(now, CrossfadeSeconds);
                }
            }
            if (!_current.Active && _nextStartAt >= 0f && now >= _nextStartAt)
            {
                _nextStartAt = -1f;
                StartTrack(_current, Pick(_playlist), now, StartFadeSeconds);
            }

            // 壓低：對話、車廂行駛、暫停（dB，每秒最多滑 5 / 0.4 = 12.5 dB）
            float target = 0f;
            bool talking = DialogueActive != null ? DialogueActive() : _root != null && _root.Dialogue != null && _root.Dialogue.IsRunning;
            if (talking) target += DialogueDuckDb;
            if (_commute != null && _commute.InCar) target += RidingDuckDb * Mathf.Clamp01(_commute.RunLevel);
            if (GamePause.IsPaused) target += PausedDuckDb;
            // 地點本身的壓低（第四輪：山上的步道，樹林在前面）
            LocationRoot here = LocationRoot.Current;
            if (here != null && ForcedPlaylist == MusicPlaylist.None) target += Music.PlaceDuckDb(here.Id);
            _duckDb = Mathf.MoveTowards(_duckDb, target, dt * Mathf.Abs(DialogueDuckDb) / DuckSlideSeconds);
            float duck = Mathf.Pow(10f, _duckDb / 20f);

            Step(_a, dt, duck);
            Step(_b, dt, duck);
        }

        void Step(Slot s, float dt, float duck)
        {
            if (!s.Active) return;
            s.Fade = Mathf.MoveTowards(s.Fade, s.FadeTarget, s.FadeSpeed * dt);
            if (s.FadeTarget <= 0f && s.Fade <= 0f)
            {
                Clear(s);
                return;
            }
            // 等功率的淡入淡出（交叉淡接時中間不會凹下去）
            float shape = Mathf.Sin(s.Fade * Mathf.PI * 0.5f);
            _audio.SetMusicVolume(s.Voice, s.Track.volume * shape * duck);
        }

        /// <summary>換播放清單：一樣就不動；不一樣就交叉淡接到新清單的一首（新清單沒有曲子 → 淡出變安靜）。</summary>
        void SwitchTo(MusicPlaylist playlist, float now, bool first)
        {
            _nextStartAt = -1f;
            if (_current.Active && _current.FadeTarget > 0f && _current.Track.playlist == playlist) return;
            MusicTrack next = Pick(playlist);
            if (next == null)
            {
                FadeOut(_current, CrossfadeSeconds);
                return;
            }
            // 現在的位置空著就直接開始；還在播（或正在淡出）就交叉淡接到另一個位置
            if (!_current.Active) StartTrack(_current, next, now, first ? StartFadeSeconds : CrossfadeSeconds);
            else Crossfade(now, CrossfadeSeconds, next);
        }

        /// <summary>現在的這一首淡出、另一個位置開始下一首淡入（同時，交叉淡接）。</summary>
        void Crossfade(float now, float seconds, MusicTrack next = null)
        {
            next = next ?? Pick(_playlist);
            if (next == null) return;
            Slot old = _current;
            Slot fresh = old == _a ? _b : _a;
            if (fresh.Active) Clear(fresh); // 第三首來得太快：上上一首直接收掉（它已經在淡出）
            FadeOut(old, seconds);
            _current = fresh;
            StartTrack(fresh, next, now, seconds);
        }

        void StartTrack(Slot s, MusicTrack track, float now, float fadeSeconds)
        {
            if (track == null || track.clip == null) return;
            if (s.Active) Clear(s); // 不會蓋掉還沒還的音源
            int voice = _audio.StartMusic(track.clip, track.seamlessLoop);
            if (voice < 0) return;
            s.Voice = voice;
            s.Track = track;
            s.Fade = 0f;
            s.FadeTarget = 1f;
            s.FadeSpeed = 1f / Mathf.Max(0.05f, fadeSeconds);
            s.StartedAt = now;
            s.Length = track.clip.length;
            _lastTrack = track.id;
            _history[_historyCount % HistorySize] = new MusicStart(track.id, track.playlist, now);
            _historyCount++;
            _audio.SetMusicVolume(voice, 0f);
        }

        void FadeOut(Slot s, float seconds)
        {
            if (!s.Active) return;
            s.FadeTarget = 0f;
            s.FadeSpeed = 1f / Mathf.Max(0.05f, seconds);
        }

        void Clear(Slot s)
        {
            if (s.Voice >= 0 && _audio != null) _audio.StopMusic(s.Voice);
            s.Voice = -1;
            s.Track = null;
            s.Fade = 0f;
            s.FadeTarget = 0f;
        }

        bool HasAnother(MusicTrack track)
        {
            if (_library == null) return false;
            _library.Collect(track.playlist, _candidates, true);
            foreach (MusicTrack t in _candidates)
                if (t != track) return true;
            return false;
        }

        /// <summary>清單裡有檔的曲子隨機挑一首（有兩首以上時不連續重複上一首）。沒有就是 null。</summary>
        MusicTrack Pick(MusicPlaylist playlist)
        {
            if (_library == null || playlist == MusicPlaylist.None) return null;
            _library.Collect(playlist, _candidates, true);
            if (_candidates.Count == 0) return null;
            if (_candidates.Count == 1) return _candidates[0];
            int skip = -1;
            for (int i = 0; i < _candidates.Count; i++)
                if (_candidates[i].id == _lastTrack) skip = i;
            int count = skip >= 0 ? _candidates.Count - 1 : _candidates.Count;
            int k = Random.Range(0, count);
            if (skip >= 0 && k >= skip) k++;
            return _candidates[k];
        }

        /// <summary>一行的狀態（除錯面板；會配置字串）。</summary>
        public string Describe()
        {
            var sb = new StringBuilder("音樂：");
            sb.Append(PlaylistName(_playlist));
            if (_current != null && _current.Active)
                sb.Append(" ").Append(_current.Track.id).Append(' ').Append(CurrentVolume.ToString("F2"))
                  .Append("（").Append((Time.unscaledTime - _current.StartedAt).ToString("F0")).Append("／").Append(_current.Length.ToString("F0")).Append(" 秒）");
            else if (_nextStartAt >= 0f) sb.Append("（").Append((_nextStartAt - Time.unscaledTime).ToString("F0")).Append(" 秒後下一首）");
            else sb.Append("（安靜）");
            string fading = FadingTrackId;
            if (fading != null) sb.Append("；淡出 ").Append(fading);
            if (_duckDb < -0.05f) sb.Append("；壓低 ").Append(_duckDb.ToString("F1")).Append(" dB");
            if (_library == null) sb.Append("；沒有曲目表");
            else
            {
                int missing = _library.MissingClips().Count;
                if (missing > 0) sb.Append("；").Append(missing).Append(" 首還沒產生");
            }
            return sb.ToString();
        }

        public static string PlaylistName(MusicPlaylist playlist)
        {
            switch (playlist)
            {
                case MusicPlaylist.Cafe: return "咖啡廳";
                case MusicPlaylist.Aquarium: return "水族館";
                case MusicPlaylist.Restaurant: return "餐廳";
                case MusicPlaylist.Stroll: return "散步";
                default: return "不放";
            }
        }

        void OnDestroy()
        {
            Clear(_a);
            Clear(_b);
        }
    }
}
