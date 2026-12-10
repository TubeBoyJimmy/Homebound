using UnityEngine;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Player;

namespace Homebound.Runtime.Audio
{
    /// <summary>
    /// 五個新去處（約會的地方）自己的聲音（聲音第四輪，2026-12-10）：海邊、百貨的禮品樓層、遊樂園、電玩場所、山上的步道。
    /// 和 <see cref="PlaceAmbience"/> 一樣：自己看現在的地點、聽者的位置、人數、對話，決定哪些循環要播、多大聲、從哪裡來；不改地點的程式
    /// （位置全部用地點的 <c>…Spec</c> 常數算，山上的步道用活動點的位置）。
    /// <list type="bullet">
    /// <item><b>海邊</b>：2D 的底（遠處的海＋風）；沿著水邊三個 3D 的海浪（西、中、東）——開始播的位置照海面的時間（<see cref="BeachWaves.WaveTime"/>）算，
    /// 看到浪打上來的那一刻聽到它；暫停之類的讓聲音和畫面差了超過 <see cref="WaveResyncSeconds"/> 秒，就用另一組 key 交叉淡接回來。
    /// 背後黑松林兩個 3D 的「松籟」；遠處偶爾一聲海鳥。走到沙地靠近濱崖時海近（3D 的距離＋底跟著離水邊的距離變大），
    /// 退到松林的小路時海遠而悶（<see cref="BeachLevels"/>：海浪小、低通）。</item>
    /// <item><b>百貨</b>：2D 的底（空調、遠處的人）＋2D 的賣場音樂（天花板的喇叭）；3D 的電扶梯、甜點的冷藏展示櫃。書店角裡底和音樂小一點。</item>
    /// <item><b>遊樂園</b>：2D 的園區的底＋2D 的人（人越多越大）；3D 的鞦韆塔的音樂盒、可麗餅的鐵板、摩天輪的驅動；射擊攤偶爾「啵」。
    /// <b>坐摩天輪</b>（聽者在車廂的佈景裡）：3D 的音源跟著整個園區搬到車廂外面對的位置（和 AmusementParkRide 搬園區的算法一樣），所以越高越遠；
    /// 外面的聲音再隔著車廂變小、變悶（<see cref="RideLevels"/>：越高越悶），車廂裡只剩很輕的機械聲和風——到最高點時幾乎安靜。</item>
    /// <item><b>電玩場所</b>：2D 的「牆」；3D 的夾娃娃機兩排、音樂遊戲兩組、拍貼機；偶爾投幣、兌幣。<b>進拍貼機的隔間</b>：外面的聲音小 7.5 dB、變悶，隔間裡的風扇和小喇叭出來。</item>
    /// <item><b>山上的步道</b>：2D 的樹林；離觀景台越近越換成觀景台的風和遠處的城市（<see cref="HillLookoutBlend"/>）；遠處偶爾一聲鳥。</item>
    /// <item>對話進行中，這些聲音一起壓低 <see cref="DialogueDuckDb"/> dB。都屬於地點：換地點時跟著畫面淡出、地點換掉時停掉（<see cref="AudioService"/>）。</item>
    /// <item>長的循環不進版本控制：還沒產生的時候那一層就安靜，不報錯（<see cref="AudioService.HasClip"/>）。</item>
    /// </list>
    /// </summary>
    [DefaultExecutionOrder(215)]
    public sealed class OutingAmbience : MonoBehaviour
    {
        // ---- 循環的名稱 ----

        /// <summary>2D 的底（每個去處一個）。</summary>
        public const string BedKey = "outing.bed";
        /// <summary>第二層 2D（遊樂園的人、百貨的賣場音樂、山頂的風）。</summary>
        public const string Bed2Key = "outing.bed2";
        /// <summary>小空間裡（摩天輪的車廂、拍貼機的隔間）。</summary>
        public const string InsideKey = "outing.inside";
        /// <summary>3D 的循環（每個去處最多 5 個）。</summary>
        public static readonly string[] SourceKeys = { "outing.src.0", "outing.src.1", "outing.src.2", "outing.src.3", "outing.src.4" };
        /// <summary>海浪的三個音源：兩組 key（重新對時間的時候交叉淡接）。</summary>
        public static readonly string[] WaveKeysA = { "outing.wave.a.0", "outing.wave.a.1", "outing.wave.a.2" };
        public static readonly string[] WaveKeysB = { "outing.wave.b.0", "outing.wave.b.1", "outing.wave.b.2" };
        public static readonly string[] WaveSounds = { Sounds.AmbBeachWavesW, Sounds.AmbBeachWavesC, Sounds.AmbBeachWavesE };

        // ---- 海邊 ----

        /// <summary>海浪的音源：水邊往海幾公尺（白浪最後塌下來、溯上的地方）、海面上多高。</summary>
        public const float WaveSourceSeaward = 3f;
        public const float WaveSourceHeight = 0.4f;
        /// <summary>
        /// 第 0 道浪「白浪的前緣到水邊」在檔案的第幾秒（= 產生器的 SurfSynth.ArrivalInFile；EditMode 測試看住兩邊一樣）。
        /// 海面的時間 t 時，檔案要在 (t + 這個) 對檔案長度取模的地方。
        /// </summary>
        public const float WaveArrivalInFile = 6.5f;
        /// <summary>聲音和畫面差了超過這麼多秒就重新對（暫停、時間跳過去之後）。</summary>
        public const float WaveResyncSeconds = 0.5f;
        /// <summary>黑松林的音源：步道往陸地幾公尺、多高（松樹的樹冠）。</summary>
        public const float PineSourceInland = 7f;
        public const float PineSourceHeight = 4f;
        /// <summary>入口的小路往松林裡走這麼深（公尺）時，海最遠、最悶。</summary>
        public const float PineDepthFull = 8f;
        /// <summary>走到松林最深處時海浪的音量倍率、低通。</summary>
        public const float PineWaveLevel = 0.5f;
        public const float PineWaveCutoff = 2000f;
        /// <summary>海鳥：兩聲之間的秒數（最短、最長）。</summary>
        public const float GullGapMin = 25f, GullGapMax = 70f;

        // ---- 遊樂園 ----

        /// <summary>坐在摩天輪的車廂裡：外面的聲音隔著車廂（玻璃窗、鐵板，門和窗的縫）小多少（0.32 ≈ -10 dB）。</summary>
        public const float CabinLevel = 0.32f;
        /// <summary>車廂裡外面的聲音的低通：月台高度 → 最高點（越高越悶）。</summary>
        public const float CabinCutoffLow = 2600f, CabinCutoffTop = 1200f;
        /// <summary>
        /// 坐在車廂裡時，輪子下面的驅動（50 Hz 一族的嗡）再小一半（-6 dB）：只照距離和車廂算，最高點耳機裡 50 Hz 的嗡和車廂裡的風一樣大，
        /// 像一直開著的電器，蓋過最高點安靜的感覺（試聽的混音量到的：45–55 Hz 比 300–1500 Hz 只小 2 dB）。
        /// </summary>
        public const float RideDriveLevel = 0.5f;
        /// <summary>摩天輪最高點的車廂地板高度（公尺）：AmusementParkSpec 算的（軸心 22.43 + 半徑 19 − 吊點到地板 2.43 = 39）。</summary>
        public static float WheelTopFloor => AmusementParkSpec.GondolaFloorAt(0f).y;
        /// <summary>射擊攤：兩次（一串 1–3 發）之間的秒數。</summary>
        public const float CorkGapMin = 7f, CorkGapMax = 20f;

        // ---- 電玩場所 ----

        /// <summary>拍貼機的隔間裡：外面的聲音小多少（0.42 ≈ -7.5 dB）、多悶。</summary>
        public const float BoothLevel = 0.42f;
        public const float BoothCutoff = 2000f;
        /// <summary>投幣、兌幣：兩次之間的秒數（有人的時候）。</summary>
        public const float CoinGapMin = 5f, CoinGapMax = 15f;

        // ---- 百貨 ----

        /// <summary>書店角裡：底（-4 dB）、賣場音樂（-3 dB）小一點（書和木格柵天花板吸音，賣場的人在外面）。</summary>
        public const float BookBedLevel = 0.63f, BookMusicLevel = 0.71f;

        // ---- 山上的步道 ----

        /// <summary>鳥：兩聲之間的秒數。</summary>
        public const float BirdGapMin = 15f, BirdGapMax = 50f;

        /// <summary>對話進行中這些聲音一起壓低幾 dB（比背景音樂的 -5 輕一點：海浪、風這些本來就在那裡的聲音不要一下子縮掉）。</summary>
        public const float DialogueDuckDb = -4f;

        GameRoot _root;
        AudioService _audio;
        LocationRoot _location;
        string _kind;
        readonly Transform[] _anchors = new Transform[SourceKeys.Length];
        readonly Transform[] _waveAnchors = new Transform[3];
        readonly Vector3[] _anchorLocal = new Vector3[SourceKeys.Length];
        BeachWaves _waves;
        AmusementParkRide _ride;
        bool _wavesOnB;
        float _nextWaveCheck;
        float _nextOneShot = -1f;
        int _burstLeft;
        float _duckDb;
        float _bookBlend;
        float _boothBlend;
        float _lookoutOffSince = -1f;
        uint _random = 0x6C8E9CF5u;

        /// <summary>【可注入】對話是不是在進行中。預設看 GameRoot 的對話。</summary>
        public System.Func<bool> DialogueActive { get; set; }
        /// <summary>【可注入】現在的人數（預設看乘客系統）。</summary>
        public System.Func<int> PeopleOverride { get; set; }
        /// <summary>【可注入】聽者的位置（世界座標；預設是現在的玩家的鏡頭）。</summary>
        public System.Func<Vector3> ListenerOverride { get; set; }

        /// <summary>現在是哪個去處（不是這五個時是 null）。</summary>
        public string Venue => _kind;
        /// <summary>聽者現在在地點裡的哪個小區域（<see cref="VenueZones"/>）。</summary>
        public string Zone { get; private set; }
        /// <summary>外面的聲音現在的倍率（1 = 沒有隔著東西；車廂、拍貼機裡小於 1）。</summary>
        public float OutsideLevel { get; private set; } = 1f;
        /// <summary>外面的聲音現在的低通（Hz；0 = 沒有）。</summary>
        public float OutsideCutoff { get; private set; }
        /// <summary>坐在摩天輪的車廂裡。</summary>
        public bool Riding { get; private set; }
        /// <summary>摩天輪的車廂地板離廣場多高（公尺；沒坐是 0）。</summary>
        public float Height { get; private set; }
        /// <summary>海邊：最近一次量到的「聲音和畫面差幾秒」（三個海浪的音源裡最大的那個）。</summary>
        public float WaveSyncError { get; private set; }
        /// <summary>海邊：海浪重新對過幾次時間。</summary>
        public int WaveResyncs { get; private set; }
        /// <summary>山上的步道：觀景台那一層佔多少（0–1）。</summary>
        public float LookoutBlend { get; private set; }
        /// <summary>開機以來偶爾響一下的聲音（海鳥、軟木塞槍、硬幣、鳥）響了幾次。</summary>
        public int OneShots { get; private set; }
        /// <summary>下一次偶爾響一下的聲音的時間（不受時間縮放影響的時間；沒有是 -1）。</summary>
        public float NextOneShotAt => _nextOneShot;

        /// <summary>測試、除錯用：下一幀就響下一個偶爾響的聲音（海鳥、軟木塞槍、硬幣、鳥）。</summary>
        public void ForceNextOneShot()
        {
            if (_nextOneShot >= 0f) _nextOneShot = Time.unscaledTime;
        }
        /// <summary>3D 的循環的音源位置（世界座標；測試、除錯用）。</summary>
        public Transform Anchor(int i) => _anchors[i];
        public Transform WaveAnchor(int i) => _waveAnchors[i];
        /// <summary>現在的人數。</summary>
        public int People => PeopleOverride != null ? PeopleOverride() : _root != null && _root.Passengers != null ? _root.Passengers.Count : 0;
        /// <summary>這個地點最多幾個人（座位＋站的位置；進地點時數一次）。</summary>
        public int Capacity { get; private set; } = 1;

        public void Init(GameRoot root, AudioService audio)
        {
            _root = root;
            _audio = audio;
            for (int i = 0; i < _anchors.Length; i++)
            {
                if (_anchors[i] != null) continue;
                _anchors[i] = new GameObject($"去處的音源 {i + 1}").transform;
                _anchors[i].SetParent(transform, false);
            }
            for (int i = 0; i < _waveAnchors.Length; i++)
            {
                if (_waveAnchors[i] != null) continue;
                _waveAnchors[i] = new GameObject($"海浪的音源 {i + 1}").transform;
                _waveAnchors[i].SetParent(transform, false);
            }
        }

        /// <summary>[0, 1) 的亂數（xorshift，不配置記憶體；偶爾響的聲音的時間、位置用，不需要固定）。</summary>
        float Next()
        {
            _random ^= _random << 13;
            _random ^= _random >> 17;
            _random ^= _random << 5;
            return (_random & 0xFFFFFF) / 16777216f;
        }

        float Range(float a, float b) => a + (b - a) * Next();

        Vector3 ListenerPosition()
        {
            if (ListenerOverride != null) return ListenerOverride();
            UpdateListenerCache();
            return _listenerCache;
        }

        Vector3 _listenerCache;

        /// <summary>現在的玩家的鏡頭（桌面或 VR）；找不到時用 Camera.main，再找不到就用上一次的位置。</summary>
        void UpdateListenerCache()
        {
            IPlayerRig rig = _root != null ? _root.Rig : null;
            Camera cam = rig != null && !(rig is Object o && o == null) ? rig.Camera : null;
            if (cam != null) _listenerCache = cam.transform.position;
            else if (Camera.main != null) _listenerCache = Camera.main.transform.position;
        }

        // =====================================================================================
        // 給測試和試聽的混音用：每個去處的音源位置（地點的區域座標）、聽者在哪裡時各層多大聲（純函式）
        // =====================================================================================

        /// <summary>海邊：三個海浪的音源（西：撿貝殼的沙地前、中：看夕陽的展望台前、東：步道東半段的中間），水邊往海 3 公尺、海面上 0.4 公尺。</summary>
        public static Vector3 BeachWaveLocal(int k)
        {
            float x = k == 0 ? BeachSpec.ShellsCenter.x : k == 1 ? BeachSpec.LookoutCenterX : BeachSpec.PromenadeEastX * 0.5f;
            return new Vector3(x, BeachSpec.SeaLevel + WaveSourceHeight, BeachSpec.WaterlineZ(x) + WaveSourceSeaward);
        }

        /// <summary>海邊：背後黑松林的兩個音源（步道的西半、東半的中間，往陸地 7 公尺、樹冠的高度）。</summary>
        public static Vector3 BeachPineLocal(int k)
        {
            float x = k == 0 ? BeachSpec.PromenadeWestX * 0.5f : BeachSpec.PromenadeEastX * 0.5f;
            return new Vector3(x, PineSourceHeight, BeachSpec.PromenadeLandZ - PineSourceInland);
        }

        /// <summary>
        /// 海邊：聽者在 local（地點的區域座標）時，海浪的音量倍率和低通、底的音量倍率。
        /// 底（遠處的海＋風）照離水邊的距離：步道上（約 19 公尺）是 1，走到沙地的濱崖（約 14 公尺）大約 +1.3 dB，退到松林的小路（約 29 公尺）-1.8 dB；
        /// 在入口的小路往松林裡走（<see cref="VenueZones.PineDepth"/>）：海浪最多小 6 dB、低通到 2 kHz（樹幹、步道的邊擋住水邊），底小 2.5 dB。
        /// </summary>
        public static (float waves, float wavesCutoff, float bed) BeachLevels(Vector3 local)
        {
            float seaDistance = Mathf.Max(4f, BeachSpec.WaterlineZ(local.x) - local.z);
            float u = Mathf.Clamp01(VenueZones.PineDepth(local) / PineDepthFull);
            float waves = Mathf.Lerp(1f, PineWaveLevel, u);
            float cutoff = u <= 0.001f ? 0f : Mathf.Exp(Mathf.Lerp(Mathf.Log(16000f), Mathf.Log(PineWaveCutoff), u));
            float bed = Mathf.Clamp(Mathf.Sqrt(19f / seaDistance), 0.75f, 1.25f) * Mathf.Lerp(1f, 0.75f, u);
            return (waves, cutoff, bed);
        }

        /// <summary>海邊：海面的時間 waveTime 時，長度 clipSeconds 的海浪檔要從第幾秒播（看到浪打上來的那一刻聽到它）。</summary>
        public static float WaveFileTime(float waveTime, float clipSeconds) => Mathf.Repeat(waveTime + WaveArrivalInFile, clipSeconds);

        /// <summary>遊樂園（廣場的區域座標）：0 鞦韆塔的音樂盒（轉盤的高度）、1 可麗餅的鐵板、2 摩天輪的驅動（輪子下面）、3 射擊攤（槍台前）。</summary>
        public static Vector3 AmuseLocal(int k)
        {
            switch (k)
            {
                case 0: return AmusementParkSpec.SwingTowerCenter + Vector3.up * 6f;
                case 1:
                    Vector3 g = (AmusementParkSpec.Griddles[0] + AmusementParkSpec.Griddles[1]) * 0.5f;
                    return new Vector3(g.x, AmusementParkSpec.WorkCounterHeight + 0.05f, g.z);
                case 2: return new Vector3(AmusementParkSpec.WheelHub.x, 1.5f, (AmusementParkSpec.RimFrontZ + AmusementParkSpec.RimBackZ) * 0.5f);
                default:
                    AmusementParkSpec.Stall s = AmusementParkSpec.ShootingStall;
                    return new Vector3(s.FrontX + s.FacingSign * 0.2f, 1.25f, s.CenterZ);
            }
        }

        /// <summary>
        /// 坐摩天輪時整個園區搬到哪裡（和 AmusementParkRide.ApplyView 一樣：佈景的位置 − 第 0 台車廂在輪子上 rideAngle 度時的地板）。
        /// 廣場上的一個點 p 在車廂裡看起來在 p + 這個。
        /// </summary>
        public static Vector3 RideOffset(float rideAngle) => AmusementParkSpec.GondolaSetOrigin - AmusementParkSpec.GondolaFloorAt(rideAngle);

        /// <summary>
        /// 坐摩天輪、車廂地板在 h 公尺高時：外面的聲音隔著車廂的倍率、低通；廣場上的人（2D）、園區的底（2D）另外的距離倍率；車廂裡的循環的音量。
        /// 人：主要在廣場上約 8 公尺內，h 公尺高時遠了 8 ÷ (8 + h)（最高點約 -15 dB，再加車廂 -10 dB）；園區的底（遠處的城市、飛車）比較不受高度影響（1 ÷ (1 + h/50)）。
        /// 車廂裡：高一點風大一點（0.55 → 1）。
        /// </summary>
        public static (float cabin, float cutoff, float crowd, float bed, float inside) RideLevels(float h)
        {
            float t = Mathf.Clamp01(h / Mathf.Max(1f, WheelTopFloor));
            float cutoff = Mathf.Exp(Mathf.Lerp(Mathf.Log(CabinCutoffLow), Mathf.Log(CabinCutoffTop), t));
            float crowd = 8f / (8f + Mathf.Max(0f, h));
            float bed = 1f / (1f + Mathf.Max(0f, h) / 50f);
            float inside = 0.55f + 0.45f * Mathf.Sqrt(t);
            return (CabinLevel, cutoff, crowd, bed, inside);
        }

        /// <summary>遊樂園的人（2D）的音量：園裡本來就有人（底 0.35），背景人物越多越大（√ 人數 ÷ 容量）。</summary>
        public static float CrowdLevel(int people, int capacity) => Mathf.Clamp01(0.35f + 0.65f * Mathf.Sqrt(Mathf.Clamp01((float)people / Mathf.Max(1, capacity))));

        /// <summary>電玩場所（店的區域座標）：0 夾娃娃機的西排、1 東排（那一排的中間、機台裡的喇叭）、2 音樂遊戲西邊兩台的中間、3 最東邊那台、4 兩台拍貼機中間。</summary>
        public static Vector3 ArcadeLocal(int k)
        {
            switch (k)
            {
                case 0:
                case 1:
                {
                    float sign = k == 0 ? -1f : 1f;
                    float zMid = (ArcadeSpec.CraneRowZMin + ArcadeSpec.CraneRowZMax) * 0.5f;
                    return new Vector3(sign * (ArcadeSpec.CraneRowFrontX + ArcadeSpec.CraneDepth * 0.5f), 1.3f, zMid);
                }
                case 2:
                    return new Vector3((ArcadeSpec.RhythmCenterX[0] + ArcadeSpec.RhythmCenterX[1]) * 0.5f, ArcadeSpec.RhythmScreenCenterY, ArcadeSpec.RhythmFrontZ + ArcadeSpec.RhythmScreenFromFront);
                case 3:
                    return new Vector3(ArcadeSpec.RhythmCenterX[ArcadeSpec.ActivityRhythmIndex], ArcadeSpec.RhythmScreenCenterY, ArcadeSpec.RhythmFrontZ + ArcadeSpec.RhythmScreenFromFront);
                default:
                {
                    float x = (ArcadeSpec.AlleyXMin + ArcadeSpec.AlleyXMax) * 0.5f;
                    float z = ArcadeSpec.Booths[0].CameraFaceZ + ArcadeSpec.PhotoCameraUnitDepth * 0.5f;
                    return new Vector3(x, 1.6f, z);
                }
            }
        }

        /// <summary>百貨（樓層的區域座標）：0 電扶梯（上來的那一端，梳齒板下面的機房）、1 甜點的冷藏展示櫃（櫃子底下的壓縮機）。</summary>
        public static Vector3 DeptLocal(int k)
        {
            if (k == 0) return new Vector3(0f, -0.4f, DepartmentStoreSpec.EscalatorUpperCombZ - 0.4f);
            return new Vector3(DepartmentStoreSpec.Showcase.CenterX, 0.25f, DepartmentStoreSpec.Showcase.CenterZ);
        }

        /// <summary>山上的步道：離觀景台（活動點）水平 d 公尺時，觀景台那一層佔多少（<see cref="HillTrailAudio.LookoutBlendStart"/> → <see cref="HillTrailAudio.LookoutRadius"/>）。</summary>
        public static float HillLookoutBlend(float distance)
        {
            float t = Mathf.Clamp01((HillTrailAudio.LookoutBlendStart - distance) / (HillTrailAudio.LookoutBlendStart - HillTrailAudio.LookoutRadius));
            return t * t * (3f - 2f * t);
        }

        // =====================================================================================
        // 每一幀
        // =====================================================================================

        void Update()
        {
            if (_audio == null) return;
            LocationRoot location = LocationRoot.Current;
            if (location != _location) Enter(location);
            if (location == null || _kind == null) return;
            bool talking = DialogueActive != null ? DialogueActive() : _root != null && _root.Dialogue != null && _root.Dialogue.IsRunning;
            _duckDb = Mathf.MoveTowards(_duckDb, talking ? DialogueDuckDb : 0f, Time.unscaledDeltaTime * Mathf.Abs(DialogueDuckDb) / MusicDirector.DuckSlideSeconds);
            float duck = Mathf.Pow(10f, _duckDb / 20f);
            Vector3 listener = ListenerPosition();
            Vector3 local = location.transform.InverseTransformPoint(listener);
            Zone = VenueZones.ZoneAt(location, listener);
            switch (_kind)
            {
                case BeachSpec.LocationId: Beach(location, local, duck); break;
                case DepartmentStoreSpec.LocationId: Store(local, duck); break;
                case AmusementParkSpec.LocationId: Amuse(location, local, duck); break;
                case ArcadeSpec.LocationId: Arcade(location, local, duck); break;
                case GroundSurfaces.HillTrailId: Hill(location, listener, duck); break;
            }
        }

        void Enter(LocationRoot location)
        {
            _location = location;
            string id = location != null ? location.Id : null;
            bool ours = id == BeachSpec.LocationId || id == DepartmentStoreSpec.LocationId || id == AmusementParkSpec.LocationId || id == ArcadeSpec.LocationId
                        || id == GroundSurfaces.HillTrailId;
            _kind = ours ? id : null;
            _waves = null;
            _ride = null;
            _wavesOnB = false;
            _nextOneShot = -1f;
            _burstLeft = 0;
            _bookBlend = _boothBlend = 0f;
            _lookoutOffSince = -1f;
            OutsideLevel = 1f;
            OutsideCutoff = 0f;
            Riding = false;
            Height = 0f;
            LookoutBlend = 0f;
            WaveSyncError = 0f;
            Zone = null;
            Capacity = 1;
            if (_kind == null) return;
            int seats = location.GetComponentsInChildren<SeatSpot>(true).Length;
            Capacity = Mathf.Max(1, seats + location.PassengerSpots.Count);
            float now = Time.unscaledTime;
            switch (_kind)
            {
                case BeachSpec.LocationId:
                    _waves = location.GetComponentInChildren<BeachWaves>(true);
                    for (int k = 0; k < 3; k++) _waveAnchors[k].position = location.transform.TransformPoint(BeachWaveLocal(k));
                    for (int k = 0; k < 2; k++) Place(location, k, BeachPineLocal(k));
                    // 底和松林用同一條陣風（同樣長、同一幀開始：陣風對得上）
                    Loop(BedKey, Sounds.AmbBeachBed, null);
                    Loop(SourceKeys[0], Sounds.AmbBeachPinesW, _anchors[0]);
                    Loop(SourceKeys[1], Sounds.AmbBeachPinesE, _anchors[1]);
                    StartWaves(WaveKeysA);
                    _nextOneShot = now + Range(GullGapMin * 0.5f, GullGapMax * 0.6f);
                    break;
                case DepartmentStoreSpec.LocationId:
                    Place(location, 0, DeptLocal(0));
                    Place(location, 1, DeptLocal(1));
                    Loop(BedKey, Sounds.AmbDeptBed, null);
                    Loop(Bed2Key, Sounds.AmbDeptMusic, null);
                    Loop(SourceKeys[0], Sounds.AmbDeptEscalator, _anchors[0]);
                    Loop(SourceKeys[1], Sounds.AmbDeptFridge, _anchors[1]);
                    break;
                case AmusementParkSpec.LocationId:
                    _ride = location.GetComponentInChildren<AmusementParkRide>(true);
                    for (int k = 0; k < 3; k++) Place(location, k, AmuseLocal(k));
                    Loop(BedKey, Sounds.AmbAmuseBed, null);
                    Loop(Bed2Key, Sounds.AmbAmuseCrowd, null);
                    Loop(SourceKeys[0], Sounds.AmbAmuseMusicBox, _anchors[0]);
                    Loop(SourceKeys[1], Sounds.AmbAmuseGriddle, _anchors[1]);
                    Loop(SourceKeys[2], Sounds.AmbAmuseWheel, _anchors[2]);
                    _nextOneShot = now + Range(2f, CorkGapMax * 0.5f);
                    break;
                case ArcadeSpec.LocationId:
                    for (int k = 0; k < 5; k++) Place(location, k, ArcadeLocal(k));
                    Loop(BedKey, Sounds.AmbArcadeBed, null);
                    Loop(SourceKeys[0], Sounds.AmbArcadeCranesW, _anchors[0]);
                    Loop(SourceKeys[1], Sounds.AmbArcadeCranesE, _anchors[1]);
                    Loop(SourceKeys[2], Sounds.AmbArcadeRhythmA, _anchors[2]);
                    Loop(SourceKeys[3], Sounds.AmbArcadeRhythmB, _anchors[3]);
                    Loop(SourceKeys[4], Sounds.AmbArcadePhoto, _anchors[4]);
                    _nextOneShot = now + Range(2f, CoinGapMax * 0.6f);
                    break;
                case GroundSurfaces.HillTrailId:
                    VenueZones.ForgetHillSpots(location);
                    Loop(BedKey, Sounds.AmbHillForest, null);
                    _nextOneShot = now + Range(BirdGapMin * 0.4f, BirdGapMax * 0.5f);
                    break;
            }
        }

        void Place(LocationRoot location, int k, Vector3 local)
        {
            _anchorLocal[k] = local;
            _anchors[k].position = location.transform.TransformPoint(local);
        }

        /// <summary>開一個循環（檔案還沒產生就安靜，不一直要求：記帳不會被洗掉）。</summary>
        bool Loop(string key, string id, Transform follow, float volume = 1f)
        {
            if (!_audio.HasClip(id)) return false;
            return _audio.StartLoop(key, id, follow, volume);
        }

        void Level(string key, float volume, float cutoff = 0f)
        {
            _audio.SetLoop(key, volume, 1f);
            _audio.SetLoopMuffle(key, cutoff);
        }

        // ---- 海邊 ----

        void StartWaves(string[] keys)
        {
            float waveTime = _waves != null ? _waves.WaveTime : 0f;
            for (int k = 0; k < 3; k++)
            {
                if (!_audio.HasClip(WaveSounds[k])) continue;
                AudioClip clip = ClipOf(WaveSounds[k]);
                float start = clip != null ? WaveFileTime(waveTime, clip.length) : 0f;
                _audio.StartLoopAt(keys[k], WaveSounds[k], start, _waveAnchors[k]);
            }
            _nextWaveCheck = Time.unscaledTime + 1f;
        }

        AudioClip ClipOf(string id)
        {
            SoundEntry e = _audio.Bank != null ? _audio.Bank.Find(id) : null;
            return e != null && e.clips != null && e.clips.Count > 0 ? e.clips[0] : null;
        }

        void Beach(LocationRoot location, Vector3 local, float duck)
        {
            (float waves, float cutoff, float bed) = BeachLevels(local);
            OutsideLevel = waves;
            OutsideCutoff = cutoff;
            Level(BedKey, bed * duck);
            string[] keys = _wavesOnB ? WaveKeysB : WaveKeysA;
            for (int k = 0; k < 3; k++) Level(keys[k], waves * duck, cutoff);
            Level(SourceKeys[0], duck);
            Level(SourceKeys[1], duck);
            // 和畫面對時間：每秒看一次，差太多就用另一組 key 交叉淡接到對的位置
            if (_waves != null && Time.unscaledTime >= _nextWaveCheck)
            {
                _nextWaveCheck = Time.unscaledTime + 1f;
                float worst = 0f;
                for (int k = 0; k < 3; k++)
                {
                    float t = _audio.LoopTime(keys[k]);
                    AudioClip clip = ClipOf(WaveSounds[k]);
                    if (t < 0f || clip == null) continue;
                    float want = WaveFileTime(_waves.WaveTime, clip.length);
                    float diff = Mathf.Abs(Mathf.DeltaAngle(t / clip.length * 360f, want / clip.length * 360f)) / 360f * clip.length;
                    worst = Mathf.Max(worst, diff);
                }
                WaveSyncError = worst;
                if (worst > WaveResyncSeconds)
                {
                    foreach (string key in keys) _audio.StopLoop(key, 1.5f);
                    _wavesOnB = !_wavesOnB;
                    StartWaves(_wavesOnB ? WaveKeysB : WaveKeysA);
                    WaveResyncs++;
                }
            }
            // 遠處偶爾一聲海鳥（海的上面、離水邊 20–60 公尺、聽者左右 45 公尺內：離聽者大約 40–85 公尺）
            if (_nextOneShot >= 0f && Time.unscaledTime >= _nextOneShot)
            {
                float x = local.x + Range(-45f, 45f);
                Vector3 at = new Vector3(x, Range(8f, 22f), BeachSpec.WaterlineZ(Mathf.Clamp(x, BeachSpec.PlateauWestX, BeachSpec.SeawallEastX)) + Range(20f, 60f));
                _audio.PlayAt(Sounds.SfxBeachGull, location.transform.TransformPoint(at), Range(0.7f, 1f) * duck);
                OneShots++;
                _nextOneShot = Time.unscaledTime + Range(GullGapMin, GullGapMax);
            }
        }

        // ---- 百貨 ----

        void Store(Vector3 local, float duck)
        {
            bool book = VenueZones.InBookCorner(local);
            _bookBlend = Mathf.MoveTowards(_bookBlend, book ? 1f : 0f, Time.unscaledDeltaTime / 1.2f);
            float people = Mathf.Clamp01(0.8f + 0.25f * Mathf.Sqrt(Mathf.Clamp01((float)People / Mathf.Max(1, Capacity))));
            Level(BedKey, people * Mathf.Lerp(1f, BookBedLevel, _bookBlend) * duck);
            Level(Bed2Key, Mathf.Lerp(1f, BookMusicLevel, _bookBlend) * duck);
            Level(SourceKeys[0], duck);
            Level(SourceKeys[1], duck);
        }

        // ---- 遊樂園 ----

        void Amuse(LocationRoot location, Vector3 local, float duck)
        {
            Riding = VenueZones.InGondola(local);
            float angle = _ride != null ? _ride.RideAngle : AmusementParkSpec.RideStartAngle;
            Vector3 offset = Riding ? RideOffset(angle) : Vector3.zero;
            Height = Riding ? AmusementParkSpec.GondolaFloorAt(angle).y : 0f;
            for (int k = 0; k < 3; k++) _anchors[k].position = location.transform.TransformPoint(_anchorLocal[k] + offset);
            float crowd = CrowdLevel(People, Capacity);
            if (Riding)
            {
                (float cabin, float cutoff, float crowdFar, float bedFar, float inside) = RideLevels(Height);
                OutsideLevel = cabin;
                OutsideCutoff = cutoff;
                Level(BedKey, cabin * bedFar * duck, cutoff);
                Level(Bed2Key, crowd * cabin * crowdFar * duck, cutoff);
                for (int k = 0; k < 3; k++) Level(SourceKeys[k], cabin * (k == 2 ? RideDriveLevel : 1f) * duck, cutoff);
                if (!_audio.IsLoopPlaying(InsideKey)) Loop(InsideKey, Sounds.AmbAmuseGondola, null, inside);
                Level(InsideKey, inside * duck);
            }
            else
            {
                OutsideLevel = 1f;
                OutsideCutoff = 0f;
                Level(BedKey, duck);
                Level(Bed2Key, crowd * duck);
                for (int k = 0; k < 3; k++) Level(SourceKeys[k], duck);
                _audio.StopLoop(InsideKey, 1.5f);
                // 射擊攤：一串 1–3 發（每發隔 1.2–2 秒），一串和一串之間 7–20 秒；沒有人的時候少一點
                if (_nextOneShot >= 0f && Time.unscaledTime >= _nextOneShot)
                {
                    Vector3 at = location.transform.TransformPoint(AmuseLocal(3) + new Vector3(0f, 0f, Range(-1.5f, 1.5f)));
                    _audio.PlayAt(Sounds.SfxAmuseCork, at, Range(0.75f, 1f) * duck);
                    OneShots++;
                    if (_burstLeft <= 0) _burstLeft = 1 + (int)(Next() * 3f);
                    _burstLeft--;
                    float gap = _burstLeft > 0 ? Range(1.2f, 2f) : Range(CorkGapMin, CorkGapMax) * (People > 0 ? 1f : 2f);
                    _nextOneShot = Time.unscaledTime + gap;
                }
            }
        }

        // ---- 電玩場所 ----

        void Arcade(LocationRoot location, Vector3 local, float duck)
        {
            bool booth = VenueZones.InPhotoBooth(local);
            _boothBlend = Mathf.MoveTowards(_boothBlend, booth ? 1f : 0f, Time.unscaledDeltaTime / 0.4f);
            float outside = Mathf.Lerp(1f, BoothLevel, _boothBlend);
            float cutoff = _boothBlend > 0.5f ? BoothCutoff : 0f;
            OutsideLevel = outside;
            OutsideCutoff = cutoff;
            float people = Mathf.Clamp01(0.85f + 0.15f * Mathf.Sqrt(Mathf.Clamp01((float)People / Mathf.Max(1, Capacity))));
            Level(BedKey, people * outside * duck, cutoff);
            for (int k = 0; k < 5; k++) Level(SourceKeys[k], outside * duck, cutoff);
            if (_boothBlend > 0.01f)
            {
                if (!_audio.IsLoopPlaying(InsideKey)) Loop(InsideKey, Sounds.AmbArcadeBooth, null, _boothBlend);
                Level(InsideKey, _boothBlend * duck);
            }
            else _audio.StopLoop(InsideKey, 0.5f);
            // 投幣、兌幣：在一台夾娃娃機的前面、或兌幣機（排頭）；沒有人的時候很少
            if (_nextOneShot >= 0f && Time.unscaledTime >= _nextOneShot)
            {
                int c = (int)(Next() * ArcadeSpec.Cranes.Length);
                ArcadeSpec.CraneSlot slot = ArcadeSpec.Cranes[Mathf.Min(c, ArcadeSpec.Cranes.Length - 1)];
                Vector3 at = slot.ToWorld(new Vector3(ArcadeSpec.CranePanelCenterX, ArcadeSpec.CranePanelTop + 0.1f, 0.05f));
                _audio.PlayAt(Sounds.SfxArcadeCoin, location.transform.TransformPoint(at), Range(0.7f, 1f) * outside * duck);
                OneShots++;
                _nextOneShot = Time.unscaledTime + Range(CoinGapMin, CoinGapMax) * (People > 0 ? 1f : 2.5f);
            }
        }

        // ---- 山上的步道 ----

        void Hill(LocationRoot location, Vector3 listener, float duck)
        {
            (Transform lookout, Transform pavilion) = VenueZones.HillSpots(location);
            float blend = 0f;
            if (lookout != null)
            {
                Vector3 d = listener - lookout.position;
                blend = HillLookoutBlend(new Vector2(d.x, d.z).magnitude);
            }
            LookoutBlend = blend;
            bool underRoof = Zone == VenueZones.Pavilion;
            Level(BedKey, (1f - 0.75f * blend) * (underRoof ? 0.85f : 1f) * duck);
            if (blend > 0.01f)
            {
                _lookoutOffSince = -1f;
                if (!_audio.IsLoopPlaying(Bed2Key)) Loop(Bed2Key, Sounds.AmbHillLookout, null, blend);
                Level(Bed2Key, blend * duck);
            }
            else if (_audio.IsLoopPlaying(Bed2Key))
            {
                Level(Bed2Key, 0f);
                if (_lookoutOffSince < 0f) _lookoutOffSince = Time.unscaledTime;
                if (Time.unscaledTime - _lookoutOffSince > 3f) _audio.StopLoop(Bed2Key, 1f);
            }
            // 遠處偶爾一聲鳥：聽者附近 12–35 公尺的樹上
            if (_nextOneShot >= 0f && Time.unscaledTime >= _nextOneShot)
            {
                float a = Range(0f, Mathf.PI * 2f), r = Range(12f, 35f);
                Vector3 at = listener + new Vector3(Mathf.Cos(a) * r, Range(4f, 10f), Mathf.Sin(a) * r);
                _audio.PlayAt(Sounds.SfxHillBird, at, Range(0.6f, 1f) * duck);
                OneShots++;
                _nextOneShot = Time.unscaledTime + Range(BirdGapMin, BirdGapMax);
            }
        }
    }
}
