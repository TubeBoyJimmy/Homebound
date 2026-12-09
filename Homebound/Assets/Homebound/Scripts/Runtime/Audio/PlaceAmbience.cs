using UnityEngine;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Audio
{
    /// <summary>
    /// 地點自己的環境聲（聲音第三輪，2026-12-10）：自己看現在的地點、乘客的人數、電影院銀幕的氣氛，決定哪些循環要播、多大聲；不改地點的程式。
    /// <list type="bullet">
    /// <item><b>咖啡廳、餐廳</b>：沒有人時的底噪（空調、冰箱、抽油煙機）一直在；交談聲分兩層——近的兩桌（<see cref="NearKey"/>）、遠的幾桌（<see cref="FarKey"/>）——
    /// 音量照乘客系統現在的人數（<see cref="ChatterLevels"/>：人越多越大、遠的那層越多；沒有人時兩層都是 0）。</item>
    /// <item><b>電影院</b>：銀幕後面左右兩個 3D 音源放配樂（位置用 <see cref="CinemaSpec"/> 的常數算：銀幕的寬、銀幕中心的高度、銀幕和前牆之間），
    /// 銀幕的氣氛（<see cref="CinemaScreen.Mood"/>）換了，配樂 <see cref="CinemaCrossfadeSeconds"/> 秒交叉淡接到那一種。電影院照舊不放背景音樂。</item>
    /// <item><b>水族館</b>：水循環的低鳴和隔著玻璃的氣泡（<see cref="RoomKey"/>）。</item>
    /// <item>對話進行中，交談聲和電影院的配樂照背景音樂的規則壓低（<see cref="MusicDirector.DialogueDuckDb"/>、<see cref="MusicDirector.DuckSlideSeconds"/>）。</item>
    /// <item>都屬於地點：換地點時跟著畫面淡出、地點換掉時停掉（<see cref="AudioService"/>）。都歸在「環境聲」的音量。</item>
    /// <item>長的循環（交談聲、配樂）不進版本控制：還沒產生的時候那一層就安靜，不報錯（請求照樣記帳）。</item>
    /// </list>
    /// </summary>
    [DefaultExecutionOrder(210)]
    public sealed class PlaceAmbience : MonoBehaviour
    {
        public const string RoomKey = "place.room";
        public const string NearKey = "place.chatter.near";
        public const string FarKey = "place.chatter.far";
        /// <summary>電影院的配樂：兩個位置（A、B，交叉淡接時一個淡出、一個淡入）× 左右。</summary>
        public static readonly string[] CinemaKeys = { "place.cinema.a.l", "place.cinema.a.r", "place.cinema.b.l", "place.cinema.b.r" };
        public const float CinemaCrossfadeSeconds = 3f;
        /// <summary>配樂的兩個喇叭在銀幕寬度的多少（左右各 ±這個比例 × 銀幕寬）。</summary>
        public const float SpeakerSpread = 0.35f;

        GameRoot _root;
        AudioService _audio;
        LocationRoot _location;
        string _kind;
        int _capacity = 1;
        CinemaScreen _screen;
        readonly Transform[] _speakers = new Transform[2];
        int _cinemaSlot = -1;
        CinemaMood _cinemaMood;
        readonly float[] _slotFade = new float[2];
        readonly float[] _slotTarget = new float[2];
        float _duckDb;

        /// <summary>【可注入】對話是不是在進行中（壓低用）。預設看 GameRoot 的對話；測試可以換成自己的。</summary>
        public System.Func<bool> DialogueActive { get; set; }
        /// <summary>【可注入】現在的人數（預設看乘客系統）。</summary>
        public System.Func<int> PeopleOverride { get; set; }

        /// <summary>現在的人數（乘客系統在這個地點放了幾個人）。</summary>
        public int People => PeopleOverride != null ? PeopleOverride() : _root != null && _root.Passengers != null ? _root.Passengers.Count : 0;
        /// <summary>這個地點最多坐、站幾個人（座位＋站的位置；進地點時數一次）。</summary>
        public int Capacity => _capacity;
        /// <summary>近的那層、遠的那層現在的音量（0–1，還沒壓低之前）。</summary>
        public float NearLevel { get; private set; }
        public float FarLevel { get; private set; }
        /// <summary>電影院現在放哪一種氣氛的配樂（不在電影院時沒有意義）。</summary>
        public CinemaMood CinemaMood => _cinemaMood;
        /// <summary>現在壓低了幾 dB（對話；0 = 沒有）。</summary>
        public float DuckDb => _duckDb;
        /// <summary>銀幕後面的兩個喇叭（電影院才有位置）。</summary>
        public Transform LeftSpeaker => _speakers[0];
        public Transform RightSpeaker => _speakers[1];

        public void Init(GameRoot root, AudioService audio)
        {
            _root = root;
            _audio = audio;
            for (int i = 0; i < 2; i++)
            {
                if (_speakers[i] != null) continue;
                _speakers[i] = new GameObject(i == 0 ? "電影院的喇叭（左）" : "電影院的喇叭（右）").transform;
                _speakers[i].SetParent(transform, false);
            }
        }

        /// <summary>
        /// 交談聲兩層的音量（0–1）：people 個人、這個地點最多 capacity 個人。
        /// 近的那層（兩桌、約 4–5 人）在前 5 個人裡就漲滿，遠的那層從第 4 個人開始、到坐滿時漲滿——能量照說話的人數加（振幅 ∝ √人數），
        /// 再乘上「越吵大家越大聲」（Lombard 效應：Rindel 2015 的模型裡人數加倍時背景噪音大 6 dB；這種小店不一定到那麼吵，取一半，約 4.5 dB）。
        /// 沒有人時兩層都是 0（只剩底噪）。
        /// </summary>
        public static void ChatterLevels(int people, int capacity, out float near, out float far)
        {
            if (people <= 0)
            {
                near = far = 0f;
                return;
            }
            capacity = Mathf.Max(5, capacity);
            float ratio = Mathf.Clamp01((float)people / capacity);
            float lombard = Mathf.Pow(Mathf.Max(0.05f, ratio), 0.25f);
            near = Mathf.Sqrt(Mathf.Clamp01(people / 5f)) * lombard;
            far = Mathf.Sqrt(Mathf.Clamp01((people - 4f) / Mathf.Max(1f, capacity - 4f))) * lombard;
        }

        /// <summary>這一種氣氛的配樂（左、右）的 id。</summary>
        public static (string left, string right) CinemaSounds(CinemaMood mood)
        {
            switch (mood)
            {
                case CinemaMood.Bright: return (Sounds.AmbCinemaBrightL, Sounds.AmbCinemaBrightR);
                case CinemaMood.Tense: return (Sounds.AmbCinemaTenseL, Sounds.AmbCinemaTenseR);
                default: return (Sounds.AmbCinemaCalmL, Sounds.AmbCinemaCalmR);
            }
        }

        void Update()
        {
            if (_audio == null) return;
            LocationRoot location = LocationRoot.Current;
            if (location != _location) Enter(location);
            if (location == null) return;
            bool talking = DialogueActive != null ? DialogueActive() : _root != null && _root.Dialogue != null && _root.Dialogue.IsRunning;
            _duckDb = Mathf.MoveTowards(_duckDb, talking ? MusicDirector.DialogueDuckDb : 0f,
                Time.unscaledDeltaTime * Mathf.Abs(MusicDirector.DialogueDuckDb) / MusicDirector.DuckSlideSeconds);
            float duck = Mathf.Pow(10f, _duckDb / 20f);
            switch (_kind)
            {
                case CafeSpec.LocationId:
                    Chatter(Sounds.AmbCafeRoom, Sounds.AmbCafeChatter, Sounds.AmbCafeCrowd, duck);
                    break;
                case RestaurantSpec.LocationId:
                    Chatter(Sounds.AmbRestaurantRoom, Sounds.AmbRestaurantChatter, Sounds.AmbRestaurantCrowd, duck);
                    break;
                case CinemaSpec.LocationId:
                    Cinema(duck);
                    break;
                case AquariumSpec.LocationId:
                    if (_audio.HasClip(Sounds.AmbAquarium)) _audio.StartLoop(RoomKey, Sounds.AmbAquarium);
                    break;
            }
        }

        /// <summary>換到新的地點：認出種類、數一下最多幾個人、找銀幕。上一個地點的循環由 AudioService 收掉（它們屬於那個地點）。</summary>
        void Enter(LocationRoot location)
        {
            _location = location;
            _kind = location != null ? location.Id : null;
            _screen = null;
            _cinemaSlot = -1;
            NearLevel = FarLevel = 0f;
            _capacity = 1;
            if (location == null) return;
            int seats = location.GetComponentsInChildren<SeatSpot>(true).Length;
            _capacity = Mathf.Max(1, seats + location.PassengerSpots.Count);
            if (_kind == CinemaSpec.LocationId)
            {
                _screen = location.GetComponentInChildren<CinemaScreen>(true);
                PlaceSpeakers(location.transform);
            }
        }

        void Chatter(string room, string near, string far, float duck)
        {
            if (_audio.HasClip(room)) _audio.StartLoop(RoomKey, room);
            ChatterLevels(People, _capacity, out float n, out float f);
            NearLevel = n;
            FarLevel = f;
            Layer(NearKey, near, n * duck);
            Layer(FarKey, far, f * duck);
        }

        /// <summary>一層循環：音量大於 0 就播（已經在播就只調音量），0 就慢慢停掉。</summary>
        void Layer(string key, string id, float volume)
        {
            if (volume > 0.001f && _audio.HasClip(id))
            {
                if (!_audio.IsLoopPlaying(key)) _audio.StartLoop(key, id, null, volume);
                _audio.SetLoop(key, volume, 1f);
            }
            else _audio.StopLoop(key, 1.5f);
        }

        /// <summary>銀幕後面的兩個喇叭：銀幕寬的 ±<see cref="SpeakerSpread"/> 倍、銀幕中心的高度、銀幕和前牆之間（地點的座標，用 CinemaSpec 的常數算）。</summary>
        void PlaceSpeakers(Transform frame)
        {
            float z = (CinemaSpec.ScreenZ + CinemaSpec.Depth) * 0.5f;
            for (int i = 0; i < 2; i++)
            {
                float x = (i == 0 ? -1f : 1f) * SpeakerSpread * CinemaSpec.ScreenWidth;
                _speakers[i].position = frame.TransformPoint(new Vector3(x, CinemaSpec.ScreenCenterY, z));
            }
        }

        void Cinema(float duck)
        {
            CinemaMood mood = _screen != null ? _screen.Mood : CinemaMood.Calm;
            if (_cinemaSlot < 0 || mood != _cinemaMood)
            {
                // 換氣氛：新的一首在另一個位置淡入，舊的淡出（第一次直接開始）
                int fresh = _cinemaSlot < 0 ? 0 : 1 - _cinemaSlot;
                if (_cinemaSlot >= 0) _slotTarget[_cinemaSlot] = 0f;
                (string left, string right) = CinemaSounds(mood);
                if (_audio.HasClip(left)) _audio.StartLoop(CinemaKeys[fresh * 2], left, _speakers[0], 0f);
                if (_audio.HasClip(right)) _audio.StartLoop(CinemaKeys[fresh * 2 + 1], right, _speakers[1], 0f);
                _slotFade[fresh] = 0f;
                _slotTarget[fresh] = 1f;
                _cinemaSlot = fresh;
                _cinemaMood = mood;
            }
            float step = Time.unscaledDeltaTime / CinemaCrossfadeSeconds;
            for (int s = 0; s < 2; s++)
            {
                _slotFade[s] = Mathf.MoveTowards(_slotFade[s], _slotTarget[s], step);
                // 等功率（交叉淡接時中間不會凹下去）
                float v = Mathf.Sin(_slotFade[s] * Mathf.PI * 0.5f) * duck;
                if (_slotTarget[s] <= 0f && _slotFade[s] <= 0f)
                {
                    _audio.StopLoop(CinemaKeys[s * 2]);
                    _audio.StopLoop(CinemaKeys[s * 2 + 1]);
                    continue;
                }
                _audio.SetLoop(CinemaKeys[s * 2], v, 1f);
                _audio.SetLoop(CinemaKeys[s * 2 + 1], v, 1f);
            }
        }
    }
}
