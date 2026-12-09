using System.Collections.Generic;
using UnityEngine;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Audio
{
    /// <summary>一個空間的殘響（Unity 的 AudioReverbFilter 的參數；mB = 百分之一 dB）＋為什麼這樣設。</summary>
    public readonly struct RoomPreset
    {
        public readonly string Id;
        public readonly string Name;
        /// <summary>殘響時間（秒，中頻）：實測 decayTime 1.5 時 T20 量到 1.41 秒，差不多就是 RT60。</summary>
        public readonly float DecayTime;
        /// <summary>高頻的殘響時間／低頻的殘響時間（越小越「暖」：布、人、家具吃掉高頻）。</summary>
        public readonly float DecayHfRatio;
        /// <summary>殘響整體的大小（mB，-10000–0）。</summary>
        public readonly float Room;
        /// <summary>殘響的高頻衰減（mB）。</summary>
        public readonly float RoomHf;
        /// <summary>早期反射的大小（mB，相對 Room）。</summary>
        public readonly float Reflections;
        /// <summary>第一個反射比直達聲晚多少（秒）：牆、天花板、雨棚離你多遠。</summary>
        public readonly float ReflectionsDelay;
        /// <summary>後段殘響的大小（mB，相對 Room；-10000–2000）。</summary>
        public readonly float Reverb;
        /// <summary>後段殘響比第一個反射晚多少（秒）。</summary>
        public readonly float ReverbDelay;
        /// <summary>回聲的密度（%）：低的時候聽得到一下一下的回聲（月台、小盒子）。</summary>
        public readonly float Diffusion;
        /// <summary>模態的密度（%）：低的時候有「盒子」「金屬」的染色。</summary>
        public readonly float Density;
        /// <summary>為什麼（給人看）。</summary>
        public readonly string Why;
        /// <summary>殘響的低頻衰減（mB，250 Hz 以下）：很小的硬盒子（電梯）不加的話，腳步的低頻會在殘響裡堆起來（2026-12-10 錄過：大了 15 dB）。</summary>
        public readonly float RoomLf;

        public RoomPreset(string id, string name, float decayTime, float decayHfRatio, float room, float roomHf, float reflections, float reflectionsDelay,
            float reverb, float reverbDelay, float diffusion, float density, string why, float roomLf = 0f)
        {
            RoomLf = roomLf;
            Id = id;
            Name = name;
            DecayTime = decayTime;
            DecayHfRatio = decayHfRatio;
            Room = room;
            RoomHf = roomHf;
            Reflections = reflections;
            ReflectionsDelay = reflectionsDelay;
            Reverb = reverb;
            ReverbDelay = reverbDelay;
            Diffusion = diffusion;
            Density = density;
            Why = why;
        }
    }

    /// <summary>
    /// 每個地點自己的空間感（聲音第三輪，2026-12-10；使用者：「空間音訊的算法可能不太擬真」）：
    /// 在現在的 AudioListener 上掛一個 Unity 內建的 AudioReverbFilter，照現在的地點（<see cref="LocationRoot.Current"/>）的 <see cref="RoomPreset"/>
    /// 慢慢滑過去（換地點時不會一下跳掉；時間常數 <see cref="GlideSeconds"/>）。桌面↔VR 換了聽者時跟著換過去。
    /// <list type="bullet">
    /// <item>經過殘響的：3D 的聲音（腳步、門、列車、電影院的喇叭、坐下站起）——它們在那個空間裡發生。</item>
    /// <item>不經過的（AudioSource.bypassListenerEffects）：2D 的聲音——介面、背景音樂、已經自己帶著空間的環境底（車廂的行駛聲、月台、咖啡廳的交談聲）。</item>
    /// <item>為什麼不用 AudioReverbZone：2026-12-10 在這個版本實測（tools-audio3/results/audio3.md），區域的殘響錄不到任何東西（不管 2D、3D、預設的 Hangar）；
    /// 聽者上的 AudioReverbFilter 量得到（T20 和設定的 decayTime 差 6%）。它的限制：殘響的量跟著每個聲音的直達聲走，
    /// 所以「越遠殘響的比例越高」做不到——遠的聲音照樣變小、變悶（<see cref="AudioService"/> 的距離低通），但直達和殘響的比例不變。這一點要 Steam Audio 這類外掛才會對（results/hrtf.md）。</item>
    /// </list>
    /// 參數的理由寫在 <see cref="Presets"/> 每一筆的 Why；直達／殘響的比例（腳步，1.5 公尺）比物理上算出來的乾約 6 dB——耳機裡沒有真的空間幫忙把直達聲分出來，
    /// 照物理的量會糊（遊戲的混音常見的做法）。
    /// </summary>
    [DefaultExecutionOrder(950)]
    public sealed class RoomAcoustics : MonoBehaviour
    {
        /// <summary>換地點時參數滑過去的時間常數（秒）。</summary>
        public const float GlideSeconds = 0.35f;

        /// <summary>
        /// 每個地點的殘響。數字的來源：殘響時間照同類的真實空間（results/reference.md）；大小照「直達／殘響比」的目標，
        /// 在這個 Unity 裡錄拍手量過再調（2026-12-10：results/audio3.md 的殘響表有目標、量到的 T20 和直達／殘響比）。
        /// 注意 DecayTime 是 Unity 的參數（低頻的衰減時間）：高頻散得快（DecayHfRatio）時，量到的寬頻殘響時間比它短（咖啡廳設 1.0 秒、量到約 0.6 秒），
        /// 理由裡寫的秒數是「聽起來」的目標。
        /// </summary>
        public static readonly RoomPreset[] Presets =
        {
            new RoomPreset(CommuteLoop.CarId, "電車的車廂", 0.69f, 0.78f, 0f, -150f, -300f, 0.004f, 210f, 0.008f, 85f, 70f,
                "小、硬、有點金屬感：約 19.5×2.9×2.3 m（約 130 m³），金屬的牆和窗、塑膠地墊、布的座椅和乘客吸音；實測的通勤電車殘響約 0.5–0.8 秒。" +
                "第一個反射 4 毫秒（側牆和天花板約 1 公尺）；高頻散得不快（0.78）、模態的密度低一點（70%）：一點金屬的染色"),
            new RoomPreset(GroundSurfaces.DepotCarId, "機廠的車廂（沒有乘客）", 0.94f, 0.8f, 0f, -120f, -200f, 0.004f, 370f, 0.008f, 85f, 65f,
                "同一種車廂，但空的（沒有乘客吸音）、晚上的機廠很安靜：殘響長一點（0.85 秒）"),
            new RoomPreset(CommuteLoop.PlatformId, "月台", 1.77f, 0.7f, -200f, -300f, -700f, 0.012f, -274f, 0.04f, 65f, 90f,
                "半開放：島式月台、上面有雨棚、兩側是軌道和開闊的夜空——能量大部分跑掉（殘響小），但雨棚、對面的月台和建築反射回來的拖得長。" +
                "第一個反射 12 毫秒（雨棚約 3.5 公尺高），後段再晚 40 毫秒；回聲的密度低一點（65%）：聽得出遠處一下一下的回聲"),
            new RoomPreset(CommuteLoop.StreetId, "住家附近的街道", 1.23f, 0.5f, -600f, -600f, -1000f, 0.018f, -450f, 0.025f, 50f, 70f,
                "開放：兩旁是兩三層的住宅，牆面反射一點點（第一個反射約 18 毫秒），幾乎沒有殘響；遠處的城市的底噪在環境聲裡"),
            new RoomPreset(ParkSpec.LocationId, "夜晚的公園", 1.03f, 0.4f, -800f, -800f, -1500f, 0.03f, -420f, 0.03f, 40f, 60f,
                "最開放：樹和草吸掉高頻，幾乎沒有殘響（大小比月台小約 20 dB）"),
            new RoomPreset(CafeSpec.LocationId, "咖啡廳", 1.0f, 0.55f, -100f, -450f, -200f, 0.007f, 362f, 0.011f, 100f, 100f,
                "小而暖：一般的咖啡店約 200–300 m³，有客人時殘響約 0.5–0.7 秒（DIN 18041 對 300 m³ 的餐飲空間建議 0.85 秒以下）；" +
                "木頭、布、人吃掉高頻（0.55），反射密、平滑"),
            new RoomPreset(RestaurantSpec.LocationId, "餐廳（洋食屋）", 1.09f, 0.55f, -100f, -450f, -250f, 0.008f, 460f, 0.012f, 100f, 100f,
                "和咖啡廳差不多，空間大一點、硬的桌面和盤子多一點：殘響 0.7 秒"),
            new RoomPreset(AquariumSpec.LocationId, "水族館的展示廳", 2.5f, 0.75f, 0f, -250f, -500f, 0.02f, -226f, 0.04f, 95f, 100f,
                "大廳、長殘響：天花板高、大片的玻璃水槽和硬的牆，地毯吸一點；大的展示廳殘響約 2–3 秒。第一個反射 20 毫秒、後段再晚 40 毫秒"),
            new RoomPreset(CinemaSpec.LocationId, "電影院", 0.49f, 0.4f, -300f, -800f, -800f, 0.012f, 964f, 0.015f, 100f, 100f,
                "很乾、吸音：放映廳的牆是吸音布板、椅子是布的、地毯（電影院的殘響時間通常控制在 0.3–0.5 秒，對白才聽得清楚）；高頻散得很快"),
            new RoomPreset(CommuteLoop.ElevatorId, "公寓的電梯", 0.32f, 0.9f, 0f, -100f, 0f, 0.002f, 600f, 0.003f, 55f, 45f,
                "很小的金屬盒子（約 1.4×1.5×2.4 m）：反射很早（2 毫秒）、很密、金屬不太吃高頻（0.9）；回聲和模態的密度低：「盒子」的染色。" +
                "低頻壓 6 dB：腳步的低頻在這麼小的殘響裡會堆起來（錄過：沒壓的時候腳步大了 15 dB）", -600f),
            new RoomPreset(GroundSurfaces.ElevatorStuckId, "受困的電梯", 0.32f, 0.9f, 0f, -100f, 0f, 0.002f, 600f, 0.003f, 55f, 45f,
                "同一座電梯", -600f),
            new RoomPreset(CommuteLoop.RoomId, "他的住處", 0.68f, 0.55f, -100f, -400f, -200f, 0.004f, 1220f, 0.006f, 100f, 100f,
                "一般的房間：一房一廳約 3×7×2.4 m，有家具、沙發、窗簾，殘響約 0.4–0.5 秒"),
            // ---- 第八批的新去處（2026-12-10 合併時先給合理的初值；它們自己的環境聲——海浪、機台、賣場的背景音——還沒做）----
            new RoomPreset(BeachSpec.LocationId, "海邊", 0.9f, 0.35f, -1000f, -900f, -1800f, 0.035f, -700f, 0.03f, 35f, 55f,
                "最開闊：面前是海、腳下是木棧道和沙，聲音幾乎都散掉；只有背後的黑松林散回來一點點，高頻被吃掉"),
            new RoomPreset(DepartmentStoreSpec.LocationId, "百貨的禮品樓層", 1.2f, 0.6f, -150f, -400f, -350f, 0.010f, 250f, 0.018f, 100f, 100f,
                "大賣場：約 20×16×3.2 m（約 1,000 m³），磁磚地面是硬的，但吸音的天花板、整排的商品和書會吸音、擴散：殘響約 0.8–1.0 秒，平滑、不金屬"),
            new RoomPreset(GroundSurfaces.AmusementParkId, "遊樂園", 1.2f, 0.5f, -650f, -600f, -1100f, 0.022f, -480f, 0.03f, 55f, 70f,
                "戶外的廣場：和街道差不多開放，四周的攤位、設施反射一點點"),
            new RoomPreset(GroundSurfaces.ArcadeId, "電玩場所", 0.75f, 0.5f, -100f, -500f, -250f, 0.006f, 300f, 0.010f, 100f, 100f,
                "室內、天花板低、鋪地毯，機台很多（擴散得很均勻、吸掉高頻）：殘響短，約 0.5–0.6 秒"),
            new RoomPreset(GroundSurfaces.HillTrailId, "山上的步道", 1.1f, 0.35f, -900f, -900f, -1600f, 0.03f, -500f, 0.035f, 45f, 60f,
                "樹林裡：樹幹之間散回來一點、葉子吃掉高頻，幾乎沒有殘響"),
        };

        /// <summary>不認得的地點：一般的房間。</summary>
        public static readonly RoomPreset Fallback = new RoomPreset("default", "其他（一般的房間）", 0.5f, 0.6f, -300f, -400f, -400f, 0.006f, 900f, 0.01f, 100f, 100f,
            "不認得的地點：一般的房間");

        static Dictionary<string, RoomPreset> _byId;

        /// <summary>這個地點的殘響（不認得的用 <see cref="Fallback"/>）。</summary>
        public static RoomPreset For(string locationId)
        {
            if (_byId == null)
            {
                _byId = new Dictionary<string, RoomPreset>();
                foreach (RoomPreset p in Presets) _byId[p.Id] = p;
            }
            return locationId != null && _byId.TryGetValue(locationId, out RoomPreset preset) ? preset : Fallback;
        }

        AudioListener _listener;
        AudioReverbFilter _filter;
        float _nextLookup;
        bool _hasCurrent;
        // 現在的參數（滑動中）
        float _decay, _hfRatio, _room, _roomHf, _roomLf, _reflections, _reflectionsDelay, _reverb, _reverbDelay, _diffusion, _density;

        /// <summary>現在的目標（地點的殘響）。</summary>
        public RoomPreset Target { get; private set; } = Fallback;
        /// <summary>現在掛著殘響的聽者（沒有就是 null）。</summary>
        public AudioListener Listener => _listener;
        /// <summary>掛在聽者上的殘響（測試、除錯用）。</summary>
        public AudioReverbFilter Filter => _filter;
        /// <summary>現在實際的殘響時間（滑動中的值）。</summary>
        public float CurrentDecayTime => _decay;
        /// <summary>現在實際的後段殘響大小（mB；滑動中的值）。</summary>
        public float CurrentReverbLevel => _reverb;

        void LateUpdate()
        {
            LocationRoot location = LocationRoot.Current;
            if (location != null) Target = For(location.Id);
            if (!_hasCurrent)
            {
                CopyFrom(Target);
                _hasCurrent = true;
            }
            else
            {
                float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime / GlideSeconds);
                RoomPreset t = Target;
                _decay += (t.DecayTime - _decay) * k;
                _hfRatio += (t.DecayHfRatio - _hfRatio) * k;
                _room += (t.Room - _room) * k;
                _roomHf += (t.RoomHf - _roomHf) * k;
                _roomLf += (t.RoomLf - _roomLf) * k;
                _reflections += (t.Reflections - _reflections) * k;
                _reflectionsDelay += (t.ReflectionsDelay - _reflectionsDelay) * k;
                _reverb += (t.Reverb - _reverb) * k;
                _reverbDelay += (t.ReverbDelay - _reverbDelay) * k;
                _diffusion += (t.Diffusion - _diffusion) * k;
                _density += (t.Density - _density) * k;
            }
            EnsureFilter();
            if (_filter != null) Apply(_filter);
        }

        void CopyFrom(RoomPreset p)
        {
            _decay = p.DecayTime;
            _hfRatio = p.DecayHfRatio;
            _room = p.Room;
            _roomHf = p.RoomHf;
            _roomLf = p.RoomLf;
            _reflections = p.Reflections;
            _reflectionsDelay = p.ReflectionsDelay;
            _reverb = p.Reverb;
            _reverbDelay = p.ReverbDelay;
            _diffusion = p.Diffusion;
            _density = p.Density;
        }

        /// <summary>
        /// 確認現在啟用中的聽者上有殘響：聽者換了（桌面↔VR）就掛到新的上；舊的聽者如果還在，拿掉舊的殘響。
        /// 找聽者每 0.25 秒最多一次（FindAnyObjectByType 不便宜）；現在的聽者還好好的就不找。
        /// </summary>
        void EnsureFilter()
        {
            bool alive = _listener != null && _listener.isActiveAndEnabled;
            if (!alive && Time.unscaledTime >= _nextLookup)
            {
                _nextLookup = Time.unscaledTime + 0.25f;
                AudioListener found = null;
                foreach (AudioListener l in FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude))
                    if (l.isActiveAndEnabled) { found = l; break; }
                if (found != _listener)
                {
                    if (_filter != null) Destroy(_filter);
                    _filter = null;
                    _listener = found;
                }
            }
            if (_listener != null && _filter == null)
            {
                _filter = _listener.GetComponent<AudioReverbFilter>();
                if (_filter == null) _filter = _listener.gameObject.AddComponent<AudioReverbFilter>();
                _filter.reverbPreset = AudioReverbPreset.User;
                _filter.dryLevel = 0f;
                _filter.hfReference = 5000f;
                _filter.lfReference = 250f;
                _lastApplied = -1f;
            }
        }

        float _lastApplied = -1f;

        void Apply(AudioReverbFilter f)
        {
            // 參數有變才寫（每一幀寫會一直重設 FMOD 的 DSP 參數）
            float signature = _decay * 13f + _reverb * 0.01f + _room * 0.001f + _reflections * 0.0001f + _hfRatio + _reflectionsDelay * 100f + _reverbDelay * 50f
                + _diffusion * 0.03f + _density * 0.07f + _roomLf * 0.0003f + _roomHf * 0.0002f;
            if (Mathf.Abs(signature - _lastApplied) < 1e-3f) return;
            _lastApplied = signature;
            f.decayTime = Mathf.Clamp(_decay, 0.1f, 20f);
            f.decayHFRatio = Mathf.Clamp(_hfRatio, 0.1f, 2f);
            f.room = Mathf.Clamp(_room, -10000f, 0f);
            f.roomHF = Mathf.Clamp(_roomHf, -10000f, 0f);
            f.roomLF = Mathf.Clamp(_roomLf, -10000f, 0f);
            f.reflectionsLevel = Mathf.Clamp(_reflections, -10000f, 1000f);
            f.reflectionsDelay = Mathf.Clamp(_reflectionsDelay, 0f, 0.3f);
            f.reverbLevel = Mathf.Clamp(_reverb, -10000f, 2000f);
            f.reverbDelay = Mathf.Clamp(_reverbDelay, 0f, 0.1f);
            f.diffusion = Mathf.Clamp(_diffusion, 0f, 100f);
            f.density = Mathf.Clamp(_density, 0f, 100f);
        }

        void OnDestroy()
        {
            if (_filter != null) Destroy(_filter);
        }
    }
}
