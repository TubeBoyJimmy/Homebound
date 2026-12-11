using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Menu;
using Homebound.Runtime.Settings;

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
    /// <item>四個群組的音量（環境、音效、介面、音樂）讀遊戲設定（<see cref="GameSettings.Volume01"/>，改了收 <see cref="GameSettings.Changed"/>）：
    /// 設定是預設值時就是原本調好的混音（<see cref="DefaultAmbienceVolume"/>…），設定的數字照比例放大縮小。
    /// <b>總音量和靜音由設定直接放在 AudioListener.volume 上，這裡不去動它。</b></item>
    /// <item>背景音樂（<see cref="MusicDirector"/>）的音源也從這個池借：不會被效果音搶走，不算在 <see cref="VoicesInUse"/>、<see cref="ActiveLoopCount"/> 裡
    /// （池的總數照樣是 <see cref="MaxVoices"/>）。</item>
    /// <item>暫停（<see cref="GamePause.IsPaused"/>）：環境聲和音效的循環壓低到 <see cref="PausedLoopLevel"/>，新的音效不播（照樣記帳）；介面的聲音、音樂照樣。關上後恢復。</item>
    /// <item>空間（聲音第三輪，2026-12-10）：3D 的聲音經過聽者上的殘響（<see cref="RoomAcoustics"/>，每個地點不一樣），而且距離越遠高頻越少
    /// （每個音源上的 AudioLowPassFilter，曲線見 <see cref="DistanceCutoff"/>）；2D 的聲音（介面、音樂、自己帶著空間的環境底）不經過殘響。</item>
    /// <item>排程（<see cref="PlayAtScheduled"/>）：照 AudioSettings.dspTime 準確到取樣地開始（腳步的腳跟和前腳掌）。</item>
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
        /// <summary>暫停選單開著時，環境聲和音效的循環壓到這麼大（0–1；0.3 秒滑過去，關上後 0.5 秒滑回來）。</summary>
        public const float PausedLoopLevel = 0.25f;

        /// <summary>現在這個場景的聲音服務（遊戲的 GameRoot 建的、或標題畫面的；沒有就是 null）。除錯面板用。</summary>
        public static AudioService Current { get; private set; }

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
            MuteBypassedVoices = false;
            Current = null;
        }

        /// <summary>
        /// 沒有視窗的 Unity（-batchmode：自動測試、幫手截圖用的那種）一律靜音，和測試時一樣只記帳。
        /// 2026-12-09 實測：-batchmode 的 Editor 也會真的輸出聲音（48 kHz 立體聲），而這台電腦接著喇叭；
        /// 使用者自己開的 Editor、遊戲本身不受影響。
        /// </summary>
        public static bool SilentInBatchMode = true;

        /// <summary>
        /// 量測用（錄下聽者聽到的聲音時）：不經過聽者效果的聲音（2D 的介面、音樂、環境底）一律靜音。
        /// 錄音是掛在聽者上的效果，那些聲音不經過它、會直接出到喇叭；錄的時候把它們關掉才不會從喇叭出聲。遊戲裡不用。
        /// </summary>
        public static bool MuteBypassedVoices;

        /// <summary>現在是不是靜音（測試、或沒有視窗的 Unity）：請求照樣記帳、音源照樣在播，實際音量是 0。</summary>
        public bool Muted => SilentForTests || (_batchMode && SilentInBatchMode);

        // ---- 預設的音量（保守：環境聲「在那裡但不吵」，介面最小；音樂是襯底）----
        // 遊戲設定是預設值（環境 80、音效 100、介面 80、音樂 60）時，群組的音量就是這幾個數字；設定改了照比例放大縮小（見 GroupGainFromSettings）。

        public const float DefaultMasterVolume = 0.8f;
        public const float DefaultAmbienceVolume = 0.7f;
        public const float DefaultEffectsVolume = 0.85f;
        public const float DefaultInterfaceVolume = 0.6f;
        /// <summary>
        /// 音樂的群組（設定是預設的 60 時）。音樂的檔都調到一樣的響度（約 -21 LU），乘上總音量 0.8、這個 0.45、曲目表的 0.5，
        /// 在遊戲裡大約比月台的環境聲小 2–4 dB（A 加權），對話時再壓低 5 dB。
        /// </summary>
        public const float DefaultMusicVolume = 0.45f;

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
            /// <summary>背景音樂借去的音源（MusicDirector 管；不會被搶）。</summary>
            public bool Music;
            /// <summary>距離的低通（3D 的聲音才打開）。</summary>
            public AudioLowPassFilter LowPass;
            public AnimationCurve LowPassCurve;
            /// <summary>這個音源不經過聽者上的殘響（2D）。</summary>
            public bool Bypass;
            /// <summary>遮擋的低通（<see cref="SetLoopMuffle"/>）用哪一格（-1 = 沒有）。</summary>
            public int MuffleStep = -1;
        }

        /// <summary>
        /// 遮擋的低通（第四輪：摩天輪的車廂、拍貼機的隔間、松林裡，外面的聲音變悶）可以用的截止頻率（Hz）。要求的頻率取最接近的一格（對數），
        /// 每一格的曲線開機時先算好：換格子時只是換一條已經有的曲線，播放的時候不配置記憶體。
        /// </summary>
        public static readonly float[] MuffleSteps = { 12000f, 8000f, 5000f, 3200f, 2000f, 1300f, 800f, 500f };

        /// <summary>這個截止頻率用哪一格（≥ 16 kHz 或 ≤ 0 是 -1：不遮擋）。</summary>
        public static int MuffleStepFor(float cutoffHz)
        {
            if (cutoffHz <= 0f || cutoffHz >= 16000f) return -1;
            int best = 0;
            float bestDiff = float.MaxValue;
            for (int i = 0; i < MuffleSteps.Length; i++)
            {
                float d = Mathf.Abs(Mathf.Log(cutoffHz / MuffleSteps[i]));
                if (d < bestDiff)
                {
                    bestDiff = d;
                    best = i;
                }
            }
            return best;
        }

        readonly Voice[] _voices = new Voice[MaxVoices];
        readonly SoundRequest[] _history = new SoundRequest[HistorySize];
        readonly Dictionary<string, int> _counts = new Dictionary<string, int>(64, StringComparer.Ordinal);
        readonly Dictionary<string, int> _lastClip = new Dictionary<string, int>(64, StringComparer.Ordinal);
        readonly HashSet<string> _warned = new HashSet<string>(StringComparer.Ordinal);
        readonly float[] _groupVolumes = { DefaultAmbienceVolume, DefaultEffectsVolume, DefaultInterfaceVolume, DefaultMusicVolume };
        readonly Dictionary<string, int[]> _lastClipInSet = new Dictionary<string, int[]>(8, StringComparer.Ordinal);
        readonly Dictionary<string, AudioClip> _lastPlayed = new Dictionary<string, AudioClip>(64, StringComparer.Ordinal);
        /// <summary>每種「最遠距離」一條距離低通的曲線（開機時先算好：播放的時候不配置記憶體）。</summary>
        readonly Dictionary<float, AnimationCurve> _cutoffCurves = new Dictionary<float, AnimationCurve>(16);
        /// <summary>遮擋的低通：每種最遠距離 × 每一格一條（距離的低通和遮擋取比較低的那個）；2D 的音源用平的。</summary>
        readonly Dictionary<float, AnimationCurve[]> _muffleCurves = new Dictionary<float, AnimationCurve[]>(16);
        AnimationCurve[] _flatMuffle;
        int _peakVoices;
        float _pauseLevel = 1f;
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

        /// <summary>群組的音量（0–1）。遊戲設定改了（音效那一類）的時候會照設定重設。</summary>
        public void SetGroupVolume(SoundGroup group, float volume)
        {
            _groupVolumes[(int)group] = Mathf.Clamp01(volume);
        }

        /// <summary>暫停時循環的音量倍率（1 = 沒有暫停；暫停時往 <see cref="PausedLoopLevel"/> 滑）。</summary>
        public float PauseLevel => _pauseLevel;

        /// <summary>
        /// 某個群組照遊戲設定的音量：設定是預設值時 = 程式調好的預設（Default*Volume），設定的數字照比例放大縮小（例如環境聲預設 80，調到 100 → ×1.25）；
        /// 靜音時 0。總音量不在這裡（設定直接放在 AudioListener.volume 上）。
        /// </summary>
        public static float GroupGainFromSettings(SoundGroup group, GameSettings settings)
        {
            AudioChannel channel;
            float baseline;
            switch (group)
            {
                case SoundGroup.Ambience: channel = AudioChannel.Ambience; baseline = DefaultAmbienceVolume; break;
                case SoundGroup.Interface: channel = AudioChannel.Interface; baseline = DefaultInterfaceVolume; break;
                case SoundGroup.Music: channel = AudioChannel.Music; baseline = DefaultMusicVolume; break;
                default: channel = AudioChannel.Effects; baseline = DefaultEffectsVolume; break;
            }
            float defaultSetting = GameSettings.DefaultVolume(channel) / 100f;
            float value = settings != null ? settings.Volume01(channel) : defaultSetting;
            return defaultSetting > 0f ? Mathf.Clamp01(baseline * value / defaultSetting) : 0f;
        }

        void OnEnable()
        {
            GameSettings.Changed += OnSettingsChanged;
            ApplySettings();
        }

        void OnDisable()
        {
            GameSettings.Changed -= OnSettingsChanged;
        }

        void OnSettingsChanged(SettingsCategory category)
        {
            if (category == SettingsCategory.Audio) ApplySettings();
        }

        /// <summary>四個群組的音量照遊戲設定（開機時、設定的「音效」改了的時候）。</summary>
        public void ApplySettings()
        {
            GameSettings settings = GameSettings.Current;
            for (int g = 0; g < _groupVolumes.Length; g++) _groupVolumes[g] = GroupGainFromSettings((SoundGroup)g, settings);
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
            go.AddComponent<MenuAudio>().Init(audio);
            go.AddComponent<MusicDirector>().Init(audio, root, root.Content != null && root.Content.sounds != null ? root.Content.sounds.music : null);
            go.AddComponent<RoomAcoustics>();
            go.AddComponent<PlaceAmbience>().Init(root, audio);
            go.AddComponent<OutingAmbience>().Init(root, audio);
            return audio;
        }

        /// <summary>
        /// 標題畫面用的聲音（標題場景沒有 GameRoot：由 <see cref="AudioBootstrap"/> 在標題場景載入時建立）：服務本身＋背景音樂（固定放「散步」）＋選單的聲音。
        /// </summary>
        public static AudioService CreateForTitle(SoundBank bank)
        {
            var go = new GameObject("Audio");
            AudioService audio = go.AddComponent<AudioService>();
            audio.Init(bank, null);
            go.AddComponent<MenuAudio>().Init(audio);
            MusicDirector music = go.AddComponent<MusicDirector>();
            music.Init(audio, null, bank != null ? bank.music : null);
            music.ForcedPlaylist = MusicPlaylist.Stroll;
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
            {
                if (!_lastClip.ContainsKey(id)) _lastClip.Add(id, -1);
                if (!_lastPlayed.ContainsKey(id)) _lastPlayed.Add(id, null);
            }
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
                    source.bypassReverbZones = true; // 殘響用聽者上的 AudioReverbFilter（RoomAcoustics），不用區域
                    AudioLowPassFilter lowPass = go.AddComponent<AudioLowPassFilter>();
                    lowPass.lowpassResonanceQ = 1f;
                    lowPass.enabled = false;
                    _voices[i] = new Voice { Source = source, Transform = go.transform, LowPass = lowPass };
                }
                _initialized = true;
            }
            _location = LocationRoot.Current;
            Current = this;
            // 3D 的聲音的距離低通：每一種最遠距離一條曲線，先算好（遮擋的低通也是）
            if (_bank != null)
                foreach (SoundEntry e in _bank.entries)
                    if (e != null && e.spatial)
                    {
                        CutoffCurveFor(e.maxDistance);
                        MuffleCurvesFor(e.maxDistance);
                    }
            if (_flatMuffle == null)
            {
                _flatMuffle = new AnimationCurve[MuffleSteps.Length];
                for (int k = 0; k < MuffleSteps.Length; k++)
                    _flatMuffle[k] = new AnimationCurve(new Keyframe(0f, MuffleSteps[k] / 22000f), new Keyframe(1f, MuffleSteps[k] / 22000f));
            }
            // 有好幾個變化的聲音：先放好「每一組上一次用哪個」的欄位（之後播放不配置記憶體）
            if (_bank != null)
                foreach (SoundEntry e in _bank.entries)
                    if (e != null && !string.IsNullOrEmpty(e.id) && e.clips != null && e.clips.Count > 1 && !_lastClipInSet.ContainsKey(e.id))
                        _lastClipInSet.Add(e.id, new[] { -1, -1, -1, -1 });
            ApplySettings();
        }

        // ---- 播放 ----

        /// <summary>播一次（2D，沒有位置；3D 的聲音也可以這樣播，例如車內的提示音）。</summary>
        public bool Play(string id, float volume = 1f)
        {
            return StartOneShot(id, SoundRequestKind.Play, false, Vector3.zero, null, volume);
        }

        /// <summary>播一次（2D），指定音高的倍率（1 = 原本；再乘上聲音表的音高範圍）。選單的「移動」「返回」用同一個短音換音高。</summary>
        public bool Play(string id, float volume, float pitch)
        {
            return StartOneShot(id, SoundRequestKind.Play, false, Vector3.zero, null, volume, pitch);
        }

        /// <summary>
        /// 有好幾個變化的聲音，只在其中一組裡挑（變化的編號 % sets == set；同一組裡隨機、不連續兩次同一個）：
        /// 腳步左右腳輪流（0、2、4、6 左腳，1、3、5、7 右腳）。2D。
        /// </summary>
        public bool PlayVariant(string id, int set, int sets, float volume = 1f, float pitch = 1f)
        {
            return StartOneShot(id, SoundRequestKind.Play, false, Vector3.zero, null, volume, pitch, set, sets);
        }

        /// <summary>在世界座標播一次（3D；聲音表沒標 3D 的照樣當 2D 播）。</summary>
        public bool PlayAt(string id, Vector3 position, float volume = 1f)
        {
            return StartOneShot(id, SoundRequestKind.PlayAt, true, position, null, volume);
        }

        /// <summary>在世界座標播一次，只在一組變化裡挑（變化編號 % sets == set；同一組裡隨機、不連續兩次同一個）。3D。</summary>
        public bool PlayVariantAt(string id, Vector3 position, int set, int sets, float volume = 1f, float pitch = 1f)
        {
            return StartOneShot(id, SoundRequestKind.PlayAt, true, position, null, volume, pitch, set, sets);
        }

        /// <summary>
        /// 在世界座標播一次「指定的那一個」變化（index：聲音表裡的檔案順序，超出範圍取模）。3D。
        /// 第八批 barsfx：咖啡滴進下壺的水滴有 6 個變化，照下壺的滿度挑（<see cref="PlayVariantAt"/> 最多分 4 組，不夠用）。
        /// </summary>
        public bool PlayVariantIndexAt(string id, Vector3 position, int index, float volume = 1f, float pitch = 1f)
        {
            return StartOneShot(id, SoundRequestKind.PlayAt, true, position, null, volume, pitch, 0, 1, 0.0, Mathf.Max(0, index));
        }

        /// <summary>
        /// 在世界座標、在指定的時刻（<see cref="AudioSettings.dspTime"/>）開始播，準確到取樣（AudioSource.PlayScheduled）。
        /// 腳步用它排腳跟和前腳掌之間的時間（照走路的速度）。dspTime 已經過了就馬上播。只在一組變化裡挑（同 <see cref="PlayVariantAt"/>）。
        /// </summary>
        public bool PlayAtScheduled(string id, Vector3 position, double dspTime, int set, int sets, float volume = 1f, float pitch = 1f)
        {
            return StartOneShot(id, SoundRequestKind.PlayAt, true, position, null, volume, pitch, set, sets, dspTime);
        }

        /// <summary>
        /// 距離 d 公尺時的低通截止頻率（Hz）：3 公尺以內不濾（22 kHz），之後 22 kHz ×（3/d）^0.62——10 公尺約 10 kHz、20 公尺約 7 kHz、40 公尺約 4.4 kHz、60 公尺約 3.4 kHz。
        /// 純粹的空氣吸收（ISO 9613-1）在這些距離小得多（20 °C、50%：8 kHz 每公尺約 0.1 dB）；這裡刻意多一點，代表路上的人、車、牆的遮擋和地面的反射，
        /// 讓遠的聲音聽起來「遠」（遠處的列車、門）。
        /// </summary>
        public static float DistanceCutoff(float distance)
        {
            if (distance <= 3f) return 22000f;
            return 22000f * Mathf.Pow(3f / distance, 0.62f);
        }

        /// <summary>最遠距離 maxDistance 的聲音用的低通曲線（橫軸是 距離 ÷ 最遠距離，縱軸是 截止頻率 ÷ 22 kHz）。</summary>
        AnimationCurve CutoffCurveFor(float maxDistance)
        {
            maxDistance = Mathf.Max(1f, maxDistance);
            if (_cutoffCurves.TryGetValue(maxDistance, out AnimationCurve curve)) return curve;
            var keys = new List<Keyframe>();
            foreach (float d in new[] { 0f, 3f, 5f, 8f, 12f, 20f, 30f, 45f, 60f, 90f, 120f })
            {
                if (d > maxDistance) break;
                keys.Add(new Keyframe(d / maxDistance, DistanceCutoff(d) / 22000f));
            }
            keys.Add(new Keyframe(1f, DistanceCutoff(maxDistance) / 22000f));
            curve = new AnimationCurve(keys.ToArray());
            _cutoffCurves.Add(maxDistance, curve);
            return curve;
        }

        /// <summary>最遠距離 maxDistance 的聲音的遮擋曲線（每一格一條：截止頻率 = min(距離的低通, 那一格)）。</summary>
        AnimationCurve[] MuffleCurvesFor(float maxDistance)
        {
            maxDistance = Mathf.Max(1f, maxDistance);
            if (_muffleCurves.TryGetValue(maxDistance, out AnimationCurve[] curves)) return curves;
            curves = new AnimationCurve[MuffleSteps.Length];
            for (int k = 0; k < MuffleSteps.Length; k++)
            {
                var keys = new List<Keyframe>();
                foreach (float d in new[] { 0f, 3f, 5f, 8f, 12f, 20f, 30f, 45f, 60f, 90f, 120f })
                {
                    if (d > maxDistance) break;
                    keys.Add(new Keyframe(d / maxDistance, Mathf.Min(DistanceCutoff(d), MuffleSteps[k]) / 22000f));
                }
                keys.Add(new Keyframe(1f, Mathf.Min(DistanceCutoff(maxDistance), MuffleSteps[k]) / 22000f));
                curves[k] = new AnimationCurve(keys.ToArray());
            }
            _muffleCurves.Add(maxDistance, curves);
            return curves;
        }

        /// <summary>
        /// 循環的遮擋（第四輪）：外面的聲音隔著東西（摩天輪的車廂、拍貼機的布簾、松林）時變悶——在距離的低通之外再加一個上限 cutoffHz
        /// （≥ 16 kHz 或 0 = 拿掉）。2D 的循環（環境的底）也可以：打開它的低通、用平的曲線。取最接近的一格（<see cref="MuffleSteps"/>），換格子才真的改。
        /// </summary>
        public void SetLoopMuffle(string key, float cutoffHz)
        {
            Voice v = FindLoop(key);
            if (v == null || v.Stopping) return;
            ApplyMuffle(v, MuffleStepFor(cutoffHz));
        }

        /// <summary>這個循環現在遮擋的截止頻率（Hz；沒有遮擋是 0）。</summary>
        public float LoopMuffle(string key)
        {
            Voice v = FindLoop(key);
            return v != null && !v.Stopping && v.MuffleStep >= 0 ? MuffleSteps[v.MuffleStep] : 0f;
        }

        void ApplyMuffle(Voice v, int step)
        {
            if (v.MuffleStep == step || v.LowPass == null || v.Entry == null) return;
            v.MuffleStep = step;
            bool spatial = !v.Bypass;
            AnimationCurve curve;
            if (step < 0)
            {
                if (!spatial)
                {
                    v.LowPass.enabled = false;
                    return;
                }
                curve = CutoffCurveFor(v.Entry.maxDistance);
            }
            else curve = spatial ? MuffleCurvesFor(v.Entry.maxDistance)[step] : _flatMuffle[step];
            v.LowPass.enabled = true;
            if (v.LowPassCurve != curve)
            {
                v.LowPass.customCutoffCurve = curve;
                v.LowPassCurve = curve;
            }
        }

        /// <summary>
        /// 開始一個循環、從檔案的第 startSeconds 秒開始播（取模；和畫面對時間的循環用：海浪照海面的時間）。其他同 <see cref="StartLoop(string,string,Transform,float,float)"/>。
        /// 已經在播同一個 id 時不會重頭播（要重新對時間請用另一個 key 交叉淡接）。
        /// </summary>
        public bool StartLoopAt(string key, string id, float startSeconds, Transform follow = null, float volume = 1f, float pitch = 1f)
        {
            bool existed = IsLoopPlaying(key) && LoopSoundId(key) == id;
            if (!StartLoop(key, id, follow, volume, pitch)) return false;
            if (existed) return true;
            Voice v = FindLoop(key);
            if (v != null && v.Source.clip != null && v.Source.clip.samples > 0)
            {
                AudioClip clip = v.Source.clip;
                int at = (int)(Mathf.Repeat(startSeconds, clip.length) * clip.frequency);
                v.Source.timeSamples = Mathf.Clamp(at, 0, clip.samples - 1);
            }
            return true;
        }

        /// <summary>
        /// 開始一個循環，接在一個單次的聲音後面（第八批 barsfx：EK43、E80S 的起動接空轉／磨豆的循環，葉片泵的起動接循環）：淡入只有 fadeInSeconds
        /// （至少 <see cref="MinStartFade"/>）。只給「接過來的那一刻，前面那個聲音已經是這個大小」的時候用——那不是突然的大聲；
        /// 其他時候用 <see cref="StartLoop(string,string,Transform,float,float)"/>（至少 <see cref="MinLoopFade"/> 秒的淡入：接的時候會掉下去一段）。
        /// 同一個 key 已經在播同一個 id 時和 StartLoop 一樣（不重頭播、不改淡入）。
        /// </summary>
        public bool StartLoopHandoff(string key, string id, Transform follow, float volume, float pitch, float fadeInSeconds)
        {
            bool existed = IsLoopPlaying(key) && LoopSoundId(key) == id;
            if (!StartLoop(key, id, follow, volume, pitch)) return false;
            if (existed) return true;
            Voice v = FindLoop(key);
            if (v != null && !v.Stopping) v.FadeIn = Mathf.Max(MinStartFade, fadeInSeconds);
            return true;
        }

        /// <summary>這個循環現在播到檔案的第幾秒（AudioSource.time；沒有這個循環是 -1）。</summary>
        public float LoopTime(string key)
        {
            Voice v = FindLoop(key);
            return v != null && !v.Stopping && v.Source.clip != null ? v.Source.time : -1f;
        }

        /// <summary>開機（或上一次 <see cref="ResetPeakVoices"/>）以來，同時用掉最多幾個音源（含背景音樂借去的）。</summary>
        public int PeakVoicesInUse => _peakVoices;

        public void ResetPeakVoices() => _peakVoices = 0;

        /// <summary>跟著物件播一次（3D）：每一幀移到物件的位置，物件不見了就停掉。</summary>
        public bool PlayOn(string id, Transform target, float volume = 1f)
        {
            return StartOneShot(id, SoundRequestKind.PlayOn, true, target != null ? target.position : Vector3.zero, target, volume);
        }

        bool StartOneShot(string id, SoundRequestKind kind, bool positional, Vector3 position, Transform follow, float volume,
            float pitch = 1f, int set = 0, int sets = 1, double dspStart = 0.0, int exact = -1)
        {
            SoundEntry entry = Lookup(id);
            Record(id, kind, null, entry != null);
            if (entry == null) return false;
            // 暫停選單開著：不會有新的音效、環境聲冒出來（照樣記帳）；介面的聲音照樣播
            if (GamePause.IsPaused && entry.group != SoundGroup.Interface) return false;
            AudioClip clip = exact >= 0 ? PickExact(entry, exact) : sets > 1 ? PickClipInSet(entry, set, sets) : PickClip(entry);
            if (clip == null) return false;
            if (_lastPlayed.ContainsKey(id)) _lastPlayed[id] = clip;
            Voice v = Acquire();
            Configure(v, entry, clip, positional && entry.spatial, false);
            if (pitch > 0f && Mathf.Abs(pitch - 1f) > 1e-4f) v.BasePitch *= Mathf.Clamp(pitch, 0.25f, 3f);
            v.HasFollow = follow != null;
            v.Follow = follow;
            v.Transform.position = position;
            v.RequestVolume = Mathf.Clamp01(volume);
            v.LoopVolume = v.SmoothedLoopVolume = 1f;
            v.LoopPitch = 1f;
            v.FadeIn = MinStartFade;
            double delay = dspStart > 0.0 ? Math.Max(0.0, dspStart - AudioSettings.dspTime) : 0.0;
            v.EndTime = v.StartTime + (float)delay + clip.length / Mathf.Max(0.05f, v.BasePitch) + 0.05f;
            if (dspStart > 0.0)
            {
                // 排程：音量在等待的這段時間裡淡入（檔案開頭本來就留了空白），時間到了準確地開始
                Apply(v, Time.unscaledTime);
                v.Source.PlayScheduled(Math.Max(dspStart, AudioSettings.dspTime));
            }
            else Begin(v);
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

        // ---- 背景音樂的音源（MusicDirector 用）----

        /// <summary>
        /// 借一個音源放音樂（2D；loop：無縫循環的曲子）：先用空的，沒有空的就搶一個效果音（最小聲、最舊的；循環最後才搶）。
        /// 音樂的音源不會被效果音搶走，不算在 <see cref="VoicesInUse"/>、<see cref="ActiveLoopCount"/> 裡。回傳編號（借不到是 -1）。
        /// 音量從 0 開始：用 <see cref="SetMusicVolume"/> 設（淡入淡出由 MusicDirector 做）。
        /// </summary>
        public int StartMusic(AudioClip clip, bool loop)
        {
            if (clip == null || !_initialized) return -1;
            Voice v = Acquire();
            if (v == null || v.Music) return -1;
            AudioSource s = v.Source;
            s.Stop();
            s.clip = clip;
            s.loop = loop;
            s.spatialBlend = 0f;
            s.bypassListenerEffects = true; // 背景音樂不經過地點的殘響
            v.Bypass = true;
            if (v.LowPass != null) v.LowPass.enabled = false;
            s.priority = 0; // 最高：引擎的聲道不夠時也不會被切掉
            s.pitch = 1f;
            s.volume = 0f;
            v.InUse = true;
            v.Music = true;
            v.Entry = null;
            v.Id = clip.name;
            v.Loop = loop;
            v.LoopKey = null;
            v.Stopping = false;
            v.LocationBound = false;
            v.Location = null;
            v.HasFollow = false;
            v.Follow = null;
            v.BasePitch = 1f;
            v.LoopPitch = 1f;
            v.RequestVolume = 0f;
            v.StartTime = Time.unscaledTime;
            v.EndTime = float.PositiveInfinity;
            v.Intended = 0f;
            s.Play();
            for (int i = 0; i < _voices.Length; i++)
                if (_voices[i] == v) return i;
            return -1;
        }

        /// <summary>音樂的音量（0–1，MusicDirector 算好的：曲子的音量 × 淡入淡出 × 壓低）；實際 = 總音量 × 音樂的群組 × 這個（靜音時 0）。</summary>
        public void SetMusicVolume(int handle, float volume)
        {
            Voice v = MusicVoice(handle);
            if (v == null) return;
            v.RequestVolume = Mathf.Clamp01(volume);
            Apply(v, Time.unscaledTime);
        }

        /// <summary>還回音樂的音源（MusicDirector 先淡到 0 再還）。</summary>
        public void StopMusic(int handle)
        {
            Voice v = MusicVoice(handle);
            if (v != null) Release(v);
        }

        /// <summary>這個音樂的音源還在（沒有被還回去）。</summary>
        public bool IsMusicVoice(int handle) => MusicVoice(handle) != null;

        /// <summary>音樂的音源現在播到第幾秒（AudioSource.time；沒有視窗的 Unity 不一定可靠，MusicDirector 自己用時間算）。</summary>
        public float MusicTime(int handle)
        {
            Voice v = MusicVoice(handle);
            return v != null ? v.Source.time : 0f;
        }

        /// <summary>音樂的音源沒有靜音時應該有的音量（總音量 × 群組 × 要求的）。</summary>
        public float MusicIntended(int handle)
        {
            Voice v = MusicVoice(handle);
            return v != null ? v.Intended : 0f;
        }

        /// <summary>音樂的音源實際的音量（AudioSource.volume；測試時靜音是 0）。</summary>
        public float MusicSourceVolume(int handle)
        {
            Voice v = MusicVoice(handle);
            return v != null ? v.Source.volume : 0f;
        }

        /// <summary>音樂借去的音源數。</summary>
        public int MusicVoicesInUse
        {
            get
            {
                int count = 0;
                foreach (Voice v in _voices)
                    if (v != null && v.InUse && v.Music) count++;
                return count;
            }
        }

        Voice MusicVoice(int handle)
        {
            if (handle < 0 || handle >= _voices.Length) return null;
            Voice v = _voices[handle];
            return v != null && v.InUse && v.Music ? v : null;
        }

        /// <summary>全部停掉（循環淡出 <see cref="MinLoopFade"/> 秒，其他的很快淡出）。背景音樂不在這裡（MusicDirector 管）。</summary>
        public void StopAll()
        {
            foreach (Voice v in _voices)
            {
                if (v == null || !v.InUse || v.Stopping || v.Music) continue;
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
                    if (v != null && v.InUse && v.Loop && !v.Stopping && !v.Music) count++;
                return count;
            }
        }

        /// <summary>效果音、環境聲現在用掉的音源數（含淡出中的；不含背景音樂借去的，見 <see cref="MusicVoicesInUse"/>）。</summary>
        public int VoicesInUse
        {
            get
            {
                int count = 0;
                foreach (Voice v in _voices)
                    if (v != null && v.InUse && !v.Music) count++;
                return count;
            }
        }

        /// <summary>有幾個音源正在播這個 id（含淡出中的；循環不應該疊好幾層）。</summary>
        public int CountVoices(string id)
        {
            int count = 0;
            foreach (Voice v in _voices)
                if (v != null && v.InUse && !v.Music && v.Id == id) count++;
            return count;
        }

        /// <summary>把正在播的循環填進 into（先清空；不配置記憶體）。</summary>
        public void GetActiveLoops(List<LoopStatus> into)
        {
            into.Clear();
            foreach (Voice v in _voices)
            {
                if (v == null || !v.InUse || !v.Loop || v.LoopKey == null || v.Music) continue;
                into.Add(new LoopStatus(v.LoopKey, v.Id, v.LoopVolume, v.LoopPitch, v.Source.volume, v.Intended, v.Stopping));
            }
        }

        /// <summary>每個音源（含背景音樂）現在實際的音量（AudioSource.volume）裡最大的一個（測試時靜音應該是 0）。</summary>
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

        /// <summary>效果音、環境聲沒有靜音時應該有的音量裡最大的一個（測試用來確認「有在播，只是被靜音」；不含背景音樂）。</summary>
        public float MaxIntendedVolume
        {
            get
            {
                float max = 0f;
                foreach (Voice v in _voices)
                    if (v != null && v.InUse && !v.Music) max = Mathf.Max(max, v.Intended);
                return max;
            }
        }

        /// <summary>
        /// 聲音表裡有這個 id、而且至少有一個檔（不進版本控制的長循環還沒產生時是 false：那一層就不要一直要求，請求的記帳才不會被洗掉）。
        /// </summary>
        public bool HasClip(string id)
        {
            SoundEntry entry = _bank != null ? _bank.Find(id) : null;
            if (entry == null || entry.clips == null) return false;
            foreach (AudioClip c in entry.clips)
                if (c != null) return true;
            return false;
        }

        /// <summary>這個 id 最近一次真的播出去的檔（有好幾個變化時看挑了哪一個；沒有就是 null）。</summary>
        public AudioClip LastClip(string id) => id != null && _lastPlayed.TryGetValue(id, out AudioClip clip) ? clip : null;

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
                if (v == null || !v.InUse || !v.Loop || v.Music) continue;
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
            if (GamePause.IsPaused) sb.Append("；暫停中（循環壓低）");
            return sb.ToString();
        }

        /// <summary>除錯面板的一行：<see cref="Describe"/>＋現在的背景音樂（會配置字串）。</summary>
        public string DebugLine()
        {
            MusicDirector music = GetComponent<MusicDirector>();
            return Describe() + "；" + (music != null ? music.Describe() : "音樂：沒有");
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
                if (v.Music) continue; // 背景音樂的音源不搶
                float age = Mathf.Min(30f, now - v.StartTime);
                float score = v.Intended + (v.Loop ? 100f : 0f) + (v.Stopping ? -10f : 0f) - age * 0.001f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = v;
                }
            }
            if (best != null) Release(best);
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

        /// <summary>指定的那一個變化（超出範圍取模；<see cref="PlayVariantIndexAt"/>）。</summary>
        static AudioClip PickExact(SoundEntry entry, int index)
        {
            List<AudioClip> clips = entry.clips;
            if (clips == null || clips.Count == 0) return null;
            return clips[index % clips.Count];
        }

        /// <summary>只在一組（編號 % sets == set）裡挑：隨機、不連續兩次同一個。</summary>
        AudioClip PickClipInSet(SoundEntry entry, int set, int sets)
        {
            List<AudioClip> clips = entry.clips;
            if (clips == null || clips.Count == 0) return null;
            sets = Mathf.Clamp(sets, 1, 4);
            set = ((set % sets) + sets) % sets;
            int inSet = (clips.Count - set + sets - 1) / sets;
            if (inSet <= 0) return PickClip(entry);
            if (!_lastClipInSet.TryGetValue(entry.id, out int[] last))
            {
                last = new[] { -1, -1, -1, -1 };
                _lastClipInSet.Add(entry.id, last);
            }
            int k;
            if (inSet == 1) k = 0;
            else if (last[set] < 0) k = Mathf.Min(inSet - 1, (int)(NextRandom() * inSet));
            else
            {
                k = Mathf.Min(inSet - 2, (int)(NextRandom() * (inSet - 1)));
                if (k >= last[set]) k++;
            }
            last[set] = k;
            return clips[set + k * sets];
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
            // 3D 的聲音在那個空間裡發生：經過殘響、遠的高頻少；2D 的（介面、環境底）不經過
            v.Bypass = !spatial;
            s.bypassListenerEffects = v.Bypass;
            v.MuffleStep = -1;
            if (v.LowPass != null)
            {
                v.LowPass.enabled = spatial;
                if (spatial)
                {
                    AnimationCurve curve = CutoffCurveFor(entry.maxDistance);
                    if (v.LowPassCurve != curve)
                    {
                        v.LowPass.customCutoffCurve = curve;
                        v.LowPassCurve = curve;
                    }
                }
            }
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
            v.Music = false;
            v.Source.loop = false;
            v.Source.priority = 128;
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
            if (v.Music)
            {
                float music = _masterVolume * _groupVolumes[(int)SoundGroup.Music] * v.RequestVolume;
                v.Intended = music;
                v.Source.volume = Muted || MuteBypassedVoices ? 0f : music;
                return;
            }
            SoundEntry e = v.Entry;
            float scene = v.LocationBound ? _sceneFade : 1f;
            // 暫停時環境聲和音效的循環壓低（介面不壓）
            float paused = v.Loop && e.group != SoundGroup.Interface ? _pauseLevel : 1f;
            float intended = _masterVolume * _groupVolumes[(int)e.group] * e.volume * v.RequestVolume * v.SmoothedLoopVolume * Envelope(v, now) * scene * paused;
            v.Intended = intended;
            v.Source.volume = Muted || (MuteBypassedVoices && v.Bypass) ? 0f : intended;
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
            // 暫停：0.3 秒壓下去、0.5 秒回來（用不受時間縮放影響的時間：暫停時 timeScale 是 0）
            bool paused = GamePause.IsPaused;
            _pauseLevel = Mathf.MoveTowards(_pauseLevel, paused ? PausedLoopLevel : 1f, dt * (1f - PausedLoopLevel) / (paused ? 0.3f : 0.5f));

            float smoothing = 1f - Mathf.Exp(-dt / 0.06f);
            int used = 0;
            foreach (Voice v in _voices)
                if (v != null && v.InUse) used++;
            if (used > _peakVoices) _peakVoices = used;
            foreach (Voice v in _voices)
            {
                if (v == null || !v.InUse) continue;
                if (v.Music)
                {
                    // 背景音樂：MusicDirector 管開始、結束、音量；這裡只照群組的音量、靜音套用
                    Apply(v, now);
                    continue;
                }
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
            if (Current == this) Current = null;
        }
    }
}
