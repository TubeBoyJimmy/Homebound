using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Audio
{
    /// <summary>一次播放請求的種類（記帳用）。</summary>
    public enum SoundRequestKind
    {
        /// <summary>Play：2D（沒有位置）。</summary>
        Play,
        /// <summary>PlayAt：在一個世界座標（3D）。</summary>
        PlayAt,
        /// <summary>PlayOn：跟著一個物件（3D）。</summary>
        PlayOn,
        /// <summary>StartLoop：開始（或從淡出中救回）一個循環。</summary>
        StartLoop,
        /// <summary>StopLoop：開始淡出一個循環。</summary>
        StopLoop,
    }

    /// <summary>一筆播放請求（記帳）：第幾個請求、id、種類、循環的名稱、時間。</summary>
    public readonly struct SoundRequest
    {
        public readonly long Sequence;
        public readonly string Id;
        public readonly SoundRequestKind Kind;
        /// <summary>循環的名稱（StartLoop／StopLoop；其他是 null）。</summary>
        public readonly string LoopKey;
        /// <summary>不受 timeScale 影響的時間（Time.unscaledTime）。</summary>
        public readonly float Time;
        /// <summary>遊戲時間（Time.time）。</summary>
        public readonly float GameTime;
        public readonly int Frame;
        /// <summary>聲音表裡有沒有這個 id（沒有就沒有真的播）。</summary>
        public readonly bool Found;

        public SoundRequest(long sequence, string id, SoundRequestKind kind, string loopKey, bool found)
        {
            Sequence = sequence;
            Id = id;
            Kind = kind;
            LoopKey = loopKey;
            Time = UnityEngine.Time.unscaledTime;
            GameTime = UnityEngine.Time.time;
            Frame = UnityEngine.Time.frameCount;
            Found = found;
        }

        public override string ToString() => $"#{Sequence} {Kind} {Id}{(LoopKey != null ? "（" + LoopKey + "）" : "")} @{GameTime:F2}s";
    }

    /// <summary>一個正在播的循環（查詢用）。</summary>
    public readonly struct LoopStatus
    {
        public readonly string Key;
        public readonly string Id;
        /// <summary>SetLoop 設的音量（0–1，還沒乘群組、總音量）。</summary>
        public readonly float Volume;
        public readonly float Pitch;
        /// <summary>現在實際的音量（AudioSource.volume；測試時靜音是 0）。</summary>
        public readonly float SourceVolume;
        /// <summary>沒有靜音時應該有的音量（測試用來確認「有在播，只是被靜音」）。</summary>
        public readonly float IntendedVolume;
        public readonly bool Stopping;

        public LoopStatus(string key, string id, float volume, float pitch, float sourceVolume, float intendedVolume, bool stopping)
        {
            Key = key;
            Id = id;
            Volume = volume;
            Pitch = pitch;
            SourceVolume = sourceVolume;
            IntendedVolume = intendedVolume;
            Stopping = stopping;
        }
    }

    /// <summary>
    /// 聲音的服務（M5 第七批）：由 <see cref="GameRoot"/> 建立，公開成 <c>GameRoot.Audio</c>。播放都用聲音表（<see cref="SoundBank"/>）的 id。
    /// <list type="bullet">
    /// <item>音源用池：最多 <see cref="MaxVoices"/> 個，開機時一次建好（之後播放不配置記憶體、數量不會變）。
    /// 不夠時搶「最小聲、最舊」的那一個；循環最後才搶。</item>
    /// <item>每次開始播都先淡入（至少 <see cref="MinStartFade"/> 秒，循環至少 <see cref="MinLoopFade"/> 秒）；循環停止時淡出至少 <see cref="MinLoopFade"/> 秒。
    /// 不會有突然的大聲（VR 戴耳機）。</item>
    /// <item>音量 = 總音量 × 群組音量 × 聲音表的音量 × 呼叫時的音量 × 淡入淡出 ×（屬於地點的聲音）換地點的淡出淡入。
    /// 用 AudioSource.volume 相乘，不用 AudioMixer。</item>
    /// <item>屬於地點的聲音（聲音表的 followsLocation）：記下開始時的地點（<see cref="LocationRoot.Current"/>）。換地點時跟著畫面淡出，
    /// 地點換掉（舊的刪掉）時停掉、收回池裡。介面和腳步不屬於地點。</item>
    /// <item>跟著物件的聲音（PlayOn、有 follow 的循環）：每一幀把音源移到物件的位置；物件不見了就停掉。</item>
    /// <item>測試時靜音（<see cref="SilentForTests"/>）：請求照樣記帳、音源照樣在播，但實際音量是 0。
    /// 沒有視窗的 Unity（-batchmode）也一樣（<see cref="SilentInBatchMode"/>）。</item>
    /// </list>
    /// 這個元件不自己決定「什麼時候響」：那是掛在它底下的 <see cref="CommuteAudio"/>、<see cref="UiAudio"/>、<see cref="FootstepAudio"/> 的事，
    /// 它們各自去看現有的公開狀態。
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class AudioService : MonoBehaviour
    {
        /// <summary>音源池的上限。</summary>
        public const int MaxVoices = 16;
        /// <summary>每次開始播的最短淡入（秒）。短的音效在檔案開頭留了 12–20 毫秒的空白，敲擊的瞬間不會被這段淡入削掉。</summary>
        public const float MinStartFade = 0.02f;
        /// <summary>循環開始、結束的最短淡入淡出（秒）。</summary>
        public const float MinLoopFade = 0.3f;
        /// <summary>單次的聲音被停掉（地點換掉、搶音源）時的淡出（秒）。</summary>
        public const float OneShotStopFade = 0.08f;
        /// <summary>記帳保留最近幾筆。</summary>
        public const int HistorySize = 512;

        /// <summary>
        /// 測試時靜音：打開時所有請求照樣記帳（測試查得到要求過什麼），音源照樣播，但實際音量是 0。
        /// PlayMode 測試組件的 SetUpFixture 在跑測試前打開（另外把 AudioListener.volume 也設成 0 當保險）；跑完不關，
        /// 留到下一次進 Play Mode 時由 ResetStatics 關掉（最後一個測試的場景在離開 Play Mode 之前還會跑幾幀，那時還原就會出聲）。
        /// 每次進 Play Mode 都先關掉（這個專案進 Play Mode 不重新載入程式，靜態欄位會留著）。
        /// </summary>
        public static bool SilentForTests;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            SilentForTests = false;
        }

        /// <summary>
        /// 沒有視窗的 Unity（-batchmode：自動測試、幫手截圖用的那種）一律靜音，和測試時一樣只記帳。
        /// 2026-12-09 實測：-batchmode 的 Editor 也會真的輸出聲音（48 kHz 立體聲），而這台電腦接著喇叭；
        /// 使用者自己開的 Editor、遊戲本身不受影響。
        /// </summary>
        public static bool SilentInBatchMode = true;

        /// <summary>現在是不是靜音（測試、或沒有視窗的 Unity）：請求照樣記帳、音源照樣在播，實際音量是 0。</summary>
        public bool Muted => SilentForTests || (_batchMode && SilentInBatchMode);

        // ---- 預設的音量（保守：環境聲「在那裡但不吵」，介面最小）----

        public const float DefaultMasterVolume = 0.8f;
        public const float DefaultAmbienceVolume = 0.7f;
        public const float DefaultEffectsVolume = 0.85f;
        public const float DefaultInterfaceVolume = 0.6f;

        sealed class Voice
        {
            public AudioSource Source;
            public Transform Transform;
            public bool InUse;
            public SoundEntry Entry;
            public string Id;
            public string LoopKey;
            public bool Loop;
            public bool HasFollow;
            public Transform Follow;
            public bool LocationBound;
            public LocationRoot Location;
            public float StartTime;
            public float EndTime;
            public float FadeIn;
            public bool Stopping;
            public float StopTime;
            public float StopFade;
            public float RequestVolume;
            public float LoopVolume = 1f;
            public float SmoothedLoopVolume = 1f;
            public float BasePitch = 1f;
            public float LoopPitch = 1f;
            public float Intended;
            public long Sequence;
        }

        readonly Voice[] _voices = new Voice[MaxVoices];
        readonly SoundRequest[] _history = new SoundRequest[HistorySize];
        readonly Dictionary<string, int> _counts = new Dictionary<string, int>(64, StringComparer.Ordinal);
        readonly Dictionary<string, int> _lastClip = new Dictionary<string, int>(64, StringComparer.Ordinal);
        readonly HashSet<string> _warned = new HashSet<string>(StringComparer.Ordinal);
        readonly float[] _groupVolumes = { DefaultAmbienceVolume, DefaultEffectsVolume, DefaultInterfaceVolume };
        SoundBank _bank;
        LocationSwitcher _switcher;
        long _sequence;
        int _historyCount;
        uint _random = 0x9E3779B9u;
        float _masterVolume = DefaultMasterVolume;
        float _sceneFade = 1f;
        bool _wasTransitioning;
        LocationRoot _transitionFrom;
        LocationRoot _location;
        bool _initialized;
        bool _batchMode;

        public SoundBank Bank => _bank;
        /// <summary>換地點時聲音跟著畫面淡出淡入的程度（0–1；屬於地點的聲音乘上它）。</summary>
        public float SceneFade => _sceneFade;
        /// <summary>總共發出過幾個請求（記帳的序號；測試用它分段）。</summary>
        public long LastSequence => _sequence;

        /// <summary>總音量（0–1）。</summary>
        public float MasterVolume
        {
            get => _masterVolume;
            set => _masterVolume = Mathf.Clamp01(value);
        }

        public float GroupVolume(SoundGroup group) => _groupVolumes[(int)group];

        /// <summary>群組的音量（0–1）。</summary>
        public void SetGroupVolume(SoundGroup group, float volume)
        {
            _groupVolumes[(int)group] = Mathf.Clamp01(volume);
        }

        /// <summary>
        /// GameRoot 開機時建立：服務本身＋什麼時候響的三個元件（通勤、介面、腳步），都掛在同一個物件 "Audio" 上，
        /// 和遊戲在同一個場景（重新載入場景時一起換新的）。
        /// </summary>
        public static AudioService Create(GameRoot root)
        {
            var go = new GameObject("Audio");
            AudioService audio = go.AddComponent<AudioService>();
            audio.Init(root.Content != null ? root.Content.sounds : null, root.Locations);
            go.AddComponent<CommuteAudio>().Init(root, audio);
            go.AddComponent<UiAudio>().Init(root, audio);
            go.AddComponent<FootstepAudio>().Init(root, audio);
            return audio;
        }

        /// <summary>建好音源池（開機時呼叫一次）。bank 可以是 null（那就什麼都不會響，只記帳）。</summary>
        public void Init(SoundBank bank, LocationSwitcher switcher)
        {
            _bank = bank;
            _switcher = switcher;
            _batchMode = Application.isBatchMode;
            if (_bank != null)
            {
                _bank.RebuildIndex();
                foreach (SoundEntry e in _bank.entries)
                    if (e != null && !string.IsNullOrEmpty(e.id) && !_counts.ContainsKey(e.id)) _counts.Add(e.id, 0);
            }
            else Debug.LogWarning("聲音：內容清單沒有聲音表（ContentLibrary.sounds），不會有聲音");
            foreach (string id in Sounds.All)
                if (!_counts.ContainsKey(id)) _counts.Add(id, 0);
            // 先放好每個 id 的欄位：之後播放時只改值，不配置記憶體
            foreach (string id in _counts.Keys)
                if (!_lastClip.ContainsKey(id)) _lastClip.Add(id, -1);
            if (!_initialized)
            {
                for (int i = 0; i < MaxVoices; i++)
                {
                    var go = new GameObject($"Voice {i + 1:00}");
                    go.transform.SetParent(transform, false);
                    AudioSource source = go.AddComponent<AudioSource>();
                    source.playOnAwake = false;
                    source.dopplerLevel = 0f; // 音源會被池重複使用、搬來搬去：不要都卜勒（瞬間移動會變調）
                    source.spread = 0f;
                    source.rolloffMode = AudioRolloffMode.Logarithmic;
                    source.volume = 0f;
                    _voices[i] = new Voice { Source = source, Transform = go.transform };
                }
                _initialized = true;
            }
            _location = LocationRoot.Current;
        }

        // ---- 播放 ----

        /// <summary>播一次（2D，沒有位置；3D 的聲音也可以這樣播，例如車內的提示音）。</summary>
        public bool Play(string id, float volume = 1f)
        {
            return StartOneShot(id, SoundRequestKind.Play, false, Vector3.zero, null, volume);
        }

        /// <summary>在世界座標播一次（3D；聲音表沒標 3D 的照樣當 2D 播）。</summary>
        public bool PlayAt(string id, Vector3 position, float volume = 1f)
        {
            return StartOneShot(id, SoundRequestKind.PlayAt, true, position, null, volume);
        }

        /// <summary>跟著物件播一次（3D）：每一幀移到物件的位置，物件不見了就停掉。</summary>
        public bool PlayOn(string id, Transform target, float volume = 1f)
        {
            return StartOneShot(id, SoundRequestKind.PlayOn, true, target != null ? target.position : Vector3.zero, target, volume);
        }

        bool StartOneShot(string id, SoundRequestKind kind, bool positional, Vector3 position, Transform follow, float volume)
        {
            SoundEntry entry = Lookup(id);
            Record(id, kind, null, entry != null);
            if (entry == null) return false;
            AudioClip clip = PickClip(entry);
            if (clip == null) return false;
            Voice v = Acquire();
            Configure(v, entry, clip, positional && entry.spatial, false);
            v.HasFollow = follow != null;
            v.Follow = follow;
            v.Transform.position = position;
            v.RequestVolume = Mathf.Clamp01(volume);
            v.LoopVolume = v.SmoothedLoopVolume = 1f;
            v.LoopPitch = 1f;
            v.FadeIn = MinStartFade;
            v.EndTime = v.StartTime + clip.length / Mathf.Max(0.05f, v.BasePitch) + 0.05f;
            Begin(v);
            return true;
        }

        /// <summary>
        /// 開始一個循環（key 是呼叫的人取的名字，例如 "commute.platform"）。同一個 key 已經在播同一個 id 時什麼都不做
        /// （在淡出中的會救回來）；是別的 id 時舊的淡出、換新的。follow：跟著的物件（null = 2D）。
        /// </summary>
        public bool StartLoop(string key, string id, Transform follow = null, float volume = 1f, float pitch = 1f)
        {
            if (string.IsNullOrEmpty(key)) return false;
            Voice existing = FindLoop(key);
            if (existing != null)
            {
                // 屬於上一個地點的（地點已經換掉，正在或馬上要淡出）不能救回來：讓它淡完，這裡開新的
                bool sameLocation = !existing.LocationBound || existing.Location == LocationRoot.Current;
                if (existing.Id == id && sameLocation)
                {
                    if (!existing.Stopping) return true;
                    // 淡出中：救回來（從現在的音量淡回去，不會跳）
                    float now = Time.unscaledTime;
                    float level = Envelope(existing, now);
                    existing.Stopping = false;
                    existing.FadeIn = MinLoopFade;
                    existing.StartTime = now - MinLoopFade * level;
                    Record(id, SoundRequestKind.StartLoop, key, true);
                    return true;
                }
                BeginStop(existing, MinLoopFade);
                existing.LoopKey = null; // 讓出名字，淡完自己收掉
            }
            SoundEntry entry = Lookup(id);
            Record(id, SoundRequestKind.StartLoop, key, entry != null);
            if (entry == null) return false;
            AudioClip clip = PickClip(entry);
            if (clip == null) return false;
            Voice v = Acquire();
            Configure(v, entry, clip, follow != null && entry.spatial, true);
            v.LoopKey = key;
            v.HasFollow = follow != null;
            v.Follow = follow;
            if (follow != null) v.Transform.position = follow.position;
            v.RequestVolume = 1f;
            v.LoopVolume = v.SmoothedLoopVolume = Mathf.Clamp01(volume);
            v.LoopPitch = Mathf.Clamp(pitch, 0.1f, 3f);
            v.FadeIn = MinLoopFade;
            v.EndTime = float.PositiveInfinity;
            Begin(v);
            return true;
        }

        /// <summary>停止一個循環（淡出至少 <see cref="MinLoopFade"/> 秒）。沒有這個循環時什麼都不做。</summary>
        public void StopLoop(string key, float fadeSeconds = MinLoopFade)
        {
            Voice v = FindLoop(key);
            if (v == null || v.Stopping) return;
            Record(v.Id, SoundRequestKind.StopLoop, key, true);
            BeginStop(v, Mathf.Max(MinLoopFade, fadeSeconds));
        }

        /// <summary>循環的音量（0–1）和音高（1 = 原本）：給「跟著速度變」的聲音每一幀設。音量有很短的平滑，不會一階一階地跳。</summary>
        public void SetLoop(string key, float volume, float pitch)
        {
            Voice v = FindLoop(key);
            if (v == null) return;
            v.LoopVolume = Mathf.Clamp01(volume);
            v.LoopPitch = Mathf.Clamp(pitch, 0.1f, 3f);
        }

        /// <summary>全部停掉（循環淡出 <see cref="MinLoopFade"/> 秒，其他的很快淡出）。</summary>
        public void StopAll()
        {
            foreach (Voice v in _voices)
            {
                if (v == null || !v.InUse || v.Stopping) continue;
                if (v.Loop) Record(v.Id, SoundRequestKind.StopLoop, v.LoopKey, true);
                BeginStop(v, v.Loop ? MinLoopFade : OneShotStopFade);
            }
        }

        // ---- 查詢（測試、除錯面板）----

        /// <summary>這個循環在播（而且不是在淡出）。</summary>
        public bool IsLoopPlaying(string key)
        {
            Voice v = FindLoop(key);
            return v != null && !v.Stopping;
        }

        /// <summary>這個循環在播哪個 id（沒有就是 null）。</summary>
        public string LoopSoundId(string key)
        {
            Voice v = FindLoop(key);
            return v != null && !v.Stopping ? v.Id : null;
        }

        /// <summary>這個循環用 SetLoop 設的音量（沒有這個循環時是 0）。</summary>
        public float LoopVolume(string key)
        {
            Voice v = FindLoop(key);
            return v != null && !v.Stopping ? v.LoopVolume : 0f;
        }

        /// <summary>這個循環用 SetLoop 設的音高（沒有這個循環時是 0）。</summary>
        public float LoopPitch(string key)
        {
            Voice v = FindLoop(key);
            return v != null && !v.Stopping ? v.LoopPitch : 0f;
        }

        /// <summary>現在在播（不含淡出中）的循環數。</summary>
        public int ActiveLoopCount
        {
            get
            {
                int count = 0;
                foreach (Voice v in _voices)
                    if (v != null && v.InUse && v.Loop && !v.Stopping) count++;
                return count;
            }
        }

        /// <summary>現在用掉的音源數（含淡出中的）。</summary>
        public int VoicesInUse
        {
            get
            {
                int count = 0;
                foreach (Voice v in _voices)
                    if (v != null && v.InUse) count++;
                return count;
            }
        }

        /// <summary>有幾個音源正在播這個 id（含淡出中的；循環不應該疊好幾層）。</summary>
        public int CountVoices(string id)
        {
            int count = 0;
            foreach (Voice v in _voices)
                if (v != null && v.InUse && v.Id == id) count++;
            return count;
        }

        /// <summary>把正在播的循環填進 into（先清空；不配置記憶體）。</summary>
        public void GetActiveLoops(List<LoopStatus> into)
        {
            into.Clear();
            foreach (Voice v in _voices)
            {
                if (v == null || !v.InUse || !v.Loop || v.LoopKey == null) continue;
                into.Add(new LoopStatus(v.LoopKey, v.Id, v.LoopVolume, v.LoopPitch, v.Source.volume, v.Intended, v.Stopping));
            }
        }

        /// <summary>每個音源現在實際的音量（AudioSource.volume）裡最大的一個（測試時靜音應該是 0）。</summary>
        public float MaxSourceVolume
        {
            get
            {
                float max = 0f;
                foreach (Voice v in _voices)
                    if (v != null && v.InUse) max = Mathf.Max(max, v.Source.volume);
                return max;
            }
        }

        /// <summary>沒有靜音時應該有的音量裡最大的一個（測試用來確認「有在播，只是被靜音」）。</summary>
        public float MaxIntendedVolume
        {
            get
            {
                float max = 0f;
                foreach (Voice v in _voices)
                    if (v != null && v.InUse) max = Mathf.Max(max, v.Intended);
                return max;
            }
        }

        /// <summary>開機以來這個 id 被要求過幾次（Play／PlayAt／PlayOn／StartLoop）。</summary>
        public int RequestCount(string id)
        {
            return id != null && _counts.TryGetValue(id, out int count) ? count : 0;
        }

        /// <summary>把序號大於 afterSequence 的請求照順序填進 into（先清空）。只保留最近 <see cref="HistorySize"/> 筆。</summary>
        public void GetRequestsSince(long afterSequence, List<SoundRequest> into)
        {
            into.Clear();
            int count = Math.Min(_historyCount, HistorySize);
            for (int i = count; i >= 1; i--)
            {
                SoundRequest r = _history[(int)((_sequence - i) % HistorySize)];
                if (r.Sequence > afterSequence) into.Add(r);
            }
        }

        /// <summary>最近一次要求這個 id 的請求（沒有就回傳 false）。</summary>
        public bool TryGetLastRequest(string id, out SoundRequest request)
        {
            int count = Math.Min(_historyCount, HistorySize);
            for (int i = 1; i <= count; i++)
            {
                SoundRequest r = _history[(int)((_sequence - i) % HistorySize)];
                if (r.Id == id && r.Kind != SoundRequestKind.StopLoop)
                {
                    request = r;
                    return true;
                }
            }
            request = default;
            return false;
        }

        /// <summary>一行的狀態（除錯面板用；會配置字串，不要每一幀叫）。</summary>
        public string Describe()
        {
            var sb = new StringBuilder();
            sb.Append($"聲音：{VoicesInUse}/{MaxVoices} 個音源{(Muted ? "（靜音：測試或沒有視窗的 Unity）" : "")}；循環 ");
            bool any = false;
            foreach (Voice v in _voices)
            {
                if (v == null || !v.InUse || !v.Loop) continue;
                sb.Append(any ? "、" : "").Append(v.Id).Append(' ').Append(v.LoopVolume.ToString("F2"));
                if (v.Stopping) sb.Append("（淡出）");
                any = true;
            }
            if (!any) sb.Append("沒有");
            int count = Math.Min(_historyCount, 4);
            if (count > 0)
            {
                sb.Append("；最近 ");
                for (int i = 1; i <= count; i++)
                {
                    SoundRequest r = _history[(int)((_sequence - i) % HistorySize)];
                    sb.Append(i > 1 ? "、" : "").Append(r.Id).Append(' ').Append(r.GameTime.ToString("F1")).Append('s');
                }
            }
            return sb.ToString();
        }

        // ---- 內部 ----

        SoundEntry Lookup(string id)
        {
            SoundEntry entry = _bank != null ? _bank.Find(id) : null;
            if (entry == null && id != null && _warned.Add(id) && _bank != null) Debug.LogWarning($"聲音：聲音表裡沒有「{id}」");
            return entry;
        }

        void Record(string id, SoundRequestKind kind, string loopKey, bool found)
        {
            _sequence++;
            _history[(int)((_sequence - 1) % HistorySize)] = new SoundRequest(_sequence, id, kind, loopKey, found);
            _historyCount++;
            if (kind != SoundRequestKind.StopLoop && id != null && _counts.TryGetValue(id, out int count)) _counts[id] = count + 1;
        }

        Voice FindLoop(string key)
        {
            if (key == null) return null;
            foreach (Voice v in _voices)
                if (v != null && v.InUse && v.Loop && v.LoopKey == key) return v;
            return null;
        }

        /// <summary>挑一個音源：先用空的；都在用時搶「最小聲、最舊」的單次聲音，全部都是循環時才搶循環。</summary>
        Voice Acquire()
        {
            foreach (Voice v in _voices)
                if (!v.InUse) return v;
            Voice best = null;
            float bestScore = float.MaxValue;
            float now = Time.unscaledTime;
            foreach (Voice v in _voices)
            {
                float age = Mathf.Min(30f, now - v.StartTime);
                float score = v.Intended + (v.Loop ? 100f : 0f) + (v.Stopping ? -10f : 0f) - age * 0.001f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = v;
                }
            }
            Release(best);
            return best;
        }

        AudioClip PickClip(SoundEntry entry)
        {
            List<AudioClip> clips = entry.clips;
            if (clips == null || clips.Count == 0) return null;
            if (clips.Count == 1) return clips[0];
            int last = _lastClip.TryGetValue(entry.id, out int l) ? l : -1;
            int index;
            if (entry.order == ClipOrder.RoundRobin) index = (last + 1) % clips.Count;
            else if (last < 0 || last >= clips.Count) index = Mathf.Min(clips.Count - 1, (int)(NextRandom() * clips.Count));
            else
            {
                // 隨機挑「上一次以外」的一個
                index = Mathf.Min(clips.Count - 2, (int)(NextRandom() * (clips.Count - 1)));
                if (index >= last) index++;
            }
            _lastClip[entry.id] = index;
            return clips[index];
        }

        /// <summary>[0, 1) 的亂數（xorshift，不配置記憶體）。</summary>
        float NextRandom()
        {
            _random ^= _random << 13;
            _random ^= _random >> 17;
            _random ^= _random << 5;
            return (_random & 0xFFFFFF) / 16777216f;
        }

        void Configure(Voice v, SoundEntry entry, AudioClip clip, bool spatial, bool loop)
        {
            AudioSource s = v.Source;
            s.Stop();
            s.clip = clip;
            s.loop = loop;
            s.spatialBlend = spatial ? 1f : 0f;
            s.minDistance = Mathf.Max(0.01f, entry.minDistance);
            s.maxDistance = Mathf.Max(s.minDistance + 0.01f, entry.maxDistance);
            s.priority = entry.group == SoundGroup.Ambience ? 40 : entry.group == SoundGroup.Interface ? 60 : 128;
            v.InUse = true;
            v.Entry = entry;
            v.Id = entry.id;
            v.Loop = loop;
            v.LoopKey = null;
            v.Stopping = false;
            v.LocationBound = entry.followsLocation;
            v.Location = LocationRoot.Current;
            v.BasePitch = entry.pitchMax > entry.pitchMin ? Mathf.Lerp(entry.pitchMin, entry.pitchMax, NextRandom()) : entry.pitchMin;
            if (v.BasePitch <= 0f) v.BasePitch = 1f;
            v.StartTime = Time.unscaledTime;
            v.Sequence = _sequence;
        }

        void Begin(Voice v)
        {
            Apply(v, Time.unscaledTime);
            v.Source.Play();
        }

        void BeginStop(Voice v, float fadeSeconds)
        {
            if (v.Stopping) return;
            v.Stopping = true;
            v.StopTime = Time.unscaledTime;
            v.StopFade = Mathf.Max(0.01f, fadeSeconds);
        }

        void Release(Voice v)
        {
            if (v == null) return;
            v.Source.Stop();
            v.Source.clip = null;
            v.Source.volume = 0f;
            v.InUse = false;
            v.Entry = null;
            v.Id = null;
            v.LoopKey = null;
            v.Follow = null;
            v.HasFollow = false;
            v.Location = null;
            v.Stopping = false;
            v.Intended = 0f;
        }

        /// <summary>淡入淡出的包絡（0–1）。</summary>
        static float Envelope(Voice v, float now)
        {
            float fadeIn = v.FadeIn > 0f ? Mathf.Clamp01((now - v.StartTime) / v.FadeIn) : 1f;
            float fadeOut = v.Stopping ? 1f - Mathf.Clamp01((now - v.StopTime) / v.StopFade) : 1f;
            return fadeIn * fadeOut;
        }

        void Apply(Voice v, float now)
        {
            SoundEntry e = v.Entry;
            float scene = v.LocationBound ? _sceneFade : 1f;
            float intended = _masterVolume * _groupVolumes[(int)e.group] * e.volume * v.RequestVolume * v.SmoothedLoopVolume * Envelope(v, now) * scene;
            v.Intended = intended;
            v.Source.volume = Muted ? 0f : intended;
            v.Source.pitch = v.BasePitch * v.LoopPitch;
        }

        void LateUpdate()
        {
            if (!_initialized) return;
            float now = Time.unscaledTime;
            float dt = Time.unscaledDeltaTime;

            // 換地點：畫面淡出時，屬於地點的聲音跟著淡出；換到新的地點（或淡入結束）時淡回來
            LocationRoot current = LocationRoot.Current;
            bool transitioning = _switcher != null && _switcher.IsTransitioning;
            if (transitioning && !_wasTransitioning) _transitionFrom = current;
            if (!transitioning) _transitionFrom = null;
            _wasTransitioning = transitioning;
            bool leaving = transitioning && current != null && current == _transitionFrom;
            _sceneFade = Mathf.MoveTowards(_sceneFade, leaving ? 0f : 1f, dt / LocationSwitcher.FadeSeconds);
            if (current != _location) _location = current;

            float smoothing = 1f - Mathf.Exp(-dt / 0.06f);
            foreach (Voice v in _voices)
            {
                if (v == null || !v.InUse) continue;
                // 屬於地點的聲音：地點換掉（舊的刪掉）就停掉
                if (v.LocationBound && v.Location != current && !v.Stopping) BeginStop(v, v.Loop ? MinLoopFade : OneShotStopFade);
                // 跟著的物件不見了：停掉
                if (v.HasFollow)
                {
                    if (v.Follow == null)
                    {
                        v.HasFollow = false;
                        if (!v.Stopping) BeginStop(v, v.Loop ? MinLoopFade : OneShotStopFade);
                    }
                    else v.Transform.position = v.Follow.position;
                }
                v.SmoothedLoopVolume += (v.LoopVolume - v.SmoothedLoopVolume) * smoothing;
                bool finished = (v.Stopping && now - v.StopTime >= v.StopFade) || (!v.Loop && now >= v.EndTime);
                if (finished)
                {
                    Release(v);
                    continue;
                }
                Apply(v, now);
            }
        }

        void OnDestroy()
        {
            foreach (Voice v in _voices)
                if (v != null && v.Source != null) v.Source.Stop();
        }
    }
}
