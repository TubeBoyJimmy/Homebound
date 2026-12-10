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
            // ---- 第八批的新去處（聲音第四輪 2026-12-10 重新訂：理由裡的數字見 tools-audio4/results/reference.md 第 5 節）----
            new RoomPreset(BeachSpec.LocationId, "海邊", 0.9f, 0.35f, -1100f, -900f, -1900f, 0.045f, -750f, 0.03f, 35f, 55f,
                "最開闊：面前是海（聲音出去就不回來），腳下是木棧道、下面是沙灘；只有背後約 8 公尺的黑松林散回來一點點——第一個反射約 45 毫秒（2 × 8 公尺 ÷ 343 m/s）、" +
                "很小（比公園再小 2–3 dB）、高頻被松針吃掉（0.35）。所以海浪、腳步幾乎是乾的；空間的感覺來自海浪本身的遠近"),
            new RoomPreset(DepartmentStoreSpec.LocationId, "百貨的禮品樓層", 1.2f, 0.6f, -150f, -400f, -350f, 0.010f, 150f, 0.018f, 100f, 100f,
                "大賣場：20 × 16 × 3.2 m（約 1,000 m³）。購物中心的建議殘響時間 1.1–1.3 秒（NOISE-CON 2016 的建議值），這一層的天花板是吸音板、整排的商品和書在擴散和吸音，" +
                "取 0.8–0.9 秒（設 1.2：高頻散得快 0.6，量到的寬頻殘響比設定短）；地磚是硬的，但沒有金屬感（擴散、密度 100）。" +
                "臨界距離約 1.9 m（A = 0.161 V/T ≈ 180 m²）：1.5 公尺的腳步直達比殘響大約 2 dB，照第三輪的規則再乾一點"),
            new RoomPreset(AmusementParkSpec.LocationId, "遊樂園的廣場", 1.1f, 0.5f, -700f, -600f, -1200f, 0.025f, -500f, 0.035f, 55f, 70f,
                "戶外的廣場（30 × 25 m）：兩排攤位的正面在左右約 13 公尺、北邊是摩天輪的月台——反射回來的晚而且少（第一個約 25 毫秒），" +
                "和街道差不多開放、比街道小一點（地面是連鎖磚、四周有花圃）"),
            new RoomPreset(ArcadeSpec.LocationId, "電玩場所", 0.75f, 0.5f, -150f, -500f, -300f, 0.006f, 200f, 0.010f, 100f, 100f,
                "室內 14 × 18 × 3.2 m（約 800 m³）、天花板沒有吊頂（塗黑、露出風管）、深色地毯、二十幾台機台擠在一起（擴散得很均勻、吸掉高頻）：" +
                "殘響短，約 0.5–0.6 秒；機台的聲音大多是近的直達聲"),
            new RoomPreset(GroundSurfaces.HillTrailId, "山上的步道", 1.5f, 0.75f, -950f, -850f, -1600f, 0.028f, -550f, 0.04f, 60f, 70f,
                "樹林裡：芬蘭的森林量到 1 kHz 的殘響時間 1.3–1.7 秒（樹幹把聲音散回來，1 kHz 以上主要是樹幹的散射），但能量很小（大部分往上、往外散掉）：" +
                "殘響時間長、大小很小；第一個反射約 28 毫秒（最近的樹幹約 5 公尺）、密度不高（一下一下的散射）"),
        };

        /// <summary>
        /// 地點裡的小空間（第四輪，<see cref="VenueZones"/>）：聽者走進去時，殘響滑到這一組。id 是「地點 id#區域」。
        /// </summary>
        public static readonly RoomPreset[] ZonePresets =
        {
            new RoomPreset(AmusementParkSpec.LocationId + "#" + VenueZones.Gondola, "摩天輪的車廂", 0.3f, 0.95f, 0f, -150f, 0f, 0.0015f, 500f, 0.002f, 50f, 40f,
                "很小的玻璃盒子：裡面 1.45 × 1.6 × 1.95 m（約 4.5 m³），四面是玻璃和鐵板、只有座墊吸音——Sabine 算約 0.3 秒；反射很早（1.5 毫秒）、" +
                "玻璃不吃高頻（0.95），回聲和模態的密度低（盒子的染色，像電梯但更亮）。低頻壓 6 dB（同電梯：很小的硬盒子裡低頻會堆起來）", -600f),
            new RoomPreset(ArcadeSpec.LocationId + "#" + VenueZones.PhotoBooth, "拍貼機的隔間", 0.2f, 0.45f, -200f, -700f, -100f, 0.001f, 0f, 0.002f, 80f, 60f,
                "很小、很乾的布簾隔間：1.8 × 1.56 × 2.3 m（約 6.5 m³），背景板和兩側的布簾、布簾外是吵的店——殘響很短（約 0.12 秒）、高頻被布吃掉；" +
                "外面的聲音由 OutingAmbience 壓小、變悶", -300f),
            new RoomPreset(GroundSurfaces.HillTrailId + "#" + VenueZones.Lookout, "山頂的觀景台", 0.8f, 0.4f, -1200f, -900f, -2200f, 0.04f, -900f, 0.04f, 35f, 50f,
                "開闊的木造平台（樹林的上面）：幾乎沒有反射，只剩下面的樹林散上來一點點"),
        };

        /// <summary>不認得的地點：一般的房間。</summary>
        public static readonly RoomPreset Fallback = new RoomPreset("default", "其他（一般的房間）", 0.5f, 0.6f, -300f, -400f, -400f, 0.006f, 900f, 0.01f, 100f, 100f,
            "不認得的地點：一般的房間");

        static Dictionary<string, RoomPreset> _byId;

        static void Index()
        {
            if (_byId != null) return;
            _byId = new Dictionary<string, RoomPreset>();
            foreach (RoomPreset p in Presets) _byId[p.Id] = p;
            foreach (RoomPreset p in ZonePresets) _byId[p.Id] = p;
        }

        /// <summary>這個地點的殘響（不認得的用 <see cref="Fallback"/>）。</summary>
        public static RoomPreset For(string locationId)
        {
            Index();
            return locationId != null && _byId.TryGetValue(locationId, out RoomPreset preset) ? preset : Fallback;
        }

        /// <summary>這個地點裡這個小區域的殘響（<see cref="VenueZones"/>；區域是 null、或這個區域沒有自己的殘響時用地點的）。</summary>
        public static RoomPreset For(string locationId, string zone)
        {
            Index();
            if (locationId != null && zone != null && _byId.TryGetValue(locationId + "#" + zone, out RoomPreset preset)) return preset;
            return For(locationId);
        }

        /// <summary>現在聽者所在的小區域（沒有就是 null）。</summary>
        public string Zone { get; private set; }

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
            // 地點裡的小空間（摩天輪的車廂、拍貼機的隔間…）：看現在的聽者在哪裡（第四輪）
            Zone = location != null && _listener != null ? VenueZones.ZoneAt(location, _listener.transform.position) : null;
            if (location != null) Target = For(location.Id, Zone);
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
