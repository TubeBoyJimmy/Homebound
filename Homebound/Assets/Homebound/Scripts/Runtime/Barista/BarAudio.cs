using System;
using System.Collections.Generic;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Audio;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 吧台的聲音（第八批 barsfx，2026-12-10；使用者第 9 點「磨豆、手沖、義式咖啡機沖煮，都需要音效」）：訂閱吧台發的聲音事件
    /// （<see cref="BarStation.Sound"/>：bar1、barmilk 加的），照 tools-barsound/results/hookup.md 第 3 節叫聲音服務播 barsound 合成的聲音，
    /// 每一幀帶動循環的音量和音高。數字和讓你挑的版本在 <see cref="BarAudioSpec"/>。EK43、E80S、Strada、Leva、打奶泡預設用使用者試聽過的音效包（版本 m：
    /// 從交接包剪出來的循環和片段，Audio/BarPack；音效包沒有的聲音照樣用合成的），總開關 <see cref="BarAudioSpec.UseGeneratedPack"/> 關掉就全部用合成的。
    /// <list type="bullet">
    /// <item>EK43：開關的「喀」、開機（1.8 秒）接空轉的循環；豆子進來，磨豆的循環 0.2 秒進來、空轉的音高掉到 0.95（被豆子拖慢）；磨完回到空轉；自己關掉時循環都停、播停下來的那一段。</item>
    /// <item>E80S：一份 18 g（4 秒）用「磨一份」的檔；不是一份、或中途把把手拿走，用「起動 → 磨豆的循環 → 停」三段。</item>
    /// <item>手沖：注水三個循環照水量（2／5／9 g/s）等功率交叉淡接，落差越高越大、越亮；悶蒸時換成悶蒸的循環；咖啡滴進下壺（細流照滿的程度、最後一滴一滴）。</item>
    /// <item>Strada：閥、幫浦（版本 a：音高、音量跟著壓力）、撥回的洩壓；咖啡流進杯子（越滿越高）、滴完。Leva：拉下來、預浸的水聲、彈簧帶回去、回到頂。</item>
    /// <item>打奶泡：噴濺、進氣、捲入、太深四個循環照管口在哪一段交叉淡接（0.15 秒），捲入的音高跟著溫度；放蒸氣、撥片、關蒸氣。熱水、倒牛奶、搖、攪拌、冰箱的門、出杯的鈴、新點單的鈴。</item>
    /// <item>東西放下（杯子照放在哪一種地方）：只有你自己放的才響——整理吧台時一次把東西放回原位（事件開始、收工）不會叮叮噹噹一大串。</item>
    /// <item>說話的時候吧台的聲音一起壓低 4 dB。吧台關著（<see cref="InUse"/>）時沒有任何循環；換地點時聲音服務自己停掉屬於地點的聲音。</item>
    /// </list>
    /// 桌面和 VR 走同一條路（事件是同一組）。由 <see cref="CafeBar"/> 掛在咖啡廳的吧台上（一日店長、星期六打工、平常開著的吧台都是同一個吧台）；
    /// 測試可以自己掛（<see cref="Attach"/>）。每一幀不配置記憶體（記錄 <see cref="Transcript"/> 打開時除外）。
    /// </summary>
    [DefaultExecutionOrder(900)]
    public sealed class BarAudio : MonoBehaviour
    {
        // ---- 循環的名稱（聲音服務的 key ＝ "bar." + 名稱 + "." + 哪一台；用 <see cref="Key"/> 算）----

        public const string Ek43IdleLayer = "ek43.idle";
        public const string Ek43GrindLayer = "ek43.grind";
        public const string E80sGrindLayer = "e80s.grind";
        public const string PourLowLayer = "pour.low";
        public const string PourMidLayer = "pour.mid";
        public const string PourHighLayer = "pour.high";
        public const string PourBloomLayer = "pour.bloom";
        public static readonly string[] ServerLayers = { "server.1", "server.2", "server.3" };
        public const string PumpLayer = "pump";
        public const string PumpLineLayer = "pump.line";
        public const string CupLayer = "cup";
        /// <summary>音效包（m）的 Strada 出液中的循環（每個沖煮頭一個）。</summary>
        public const string FlowLayer = "flow";
        public const string LevaLineLayer = "leva.line";
        public const string LevaRiseLayer = "leva.rise";
        /// <summary>音效包（m）的 Leva 機身低鳴。</summary>
        public const string LevaBodyLayer = "leva.body";
        public const string SpitLayer = "steam.spit";
        public const string StretchLayer = "steam.stretch";
        public const string RollLayer = "steam.roll";
        public const string DeepLayer = "steam.deep";
        public const string PurgeLayer = "steam.purge";
        public const string HotWaterLayer = "hotwater";
        public const string MilkBottleLayer = "milk.bottle";
        public const string MilkPourLayer = "milk.pour";
        public const string SwirlLayer = "swirl";
        public const string StirLayer = "stir";

        /// <summary>器材在聲音事件裡的名字（<see cref="BarSoundEvents"/> 的 Key）。</summary>
        public const string Ek43Key = "EK43", E80sKey = "E80S", KettleKey = "細口壺", ServerKey = "下壺";

        /// <summary>聲音服務裡的循環名稱：layer 是上面的名稱，instance 是哪一台（事件的 Key：沖煮頭、奶缸、出水管…）。</summary>
        public static string Key(string layer, string instance) => "bar." + layer + "." + instance;

        /// <summary>一個持續的聲音（BarLoop＋Key）最近的數字。</summary>
        sealed class LoopIn
        {
            public string Key;
            public bool Active;
            public float A, B, C;
            public Vector3 Position;
            /// <summary>最近一次收到「在動」的遊戲時間、這一次開始動的時間。</summary>
            public float LastSeen, StartedAt;
        }

        /// <summary>聲音服務裡的一個循環（一層）。</summary>
        sealed class Layer
        {
            public string Key;
            public Transform Anchor;
            public string Id;
            public bool Playing;
            public float Pitch = 1f;
            /// <summary>最近一次音量大於 0 的遊戲時間（交叉淡接的層：變成 0 之後過一陣子才停）。</summary>
            public float LastAudible = -100f;
        }

        sealed class GroupAudio
        {
            public EspressoGroup Group;
            public string Name;
            public bool Strada;
            public Layer Pump, Line, Cup, Flow;
            public float PumpOnAt = -1f;
            public bool VanePumping;
            public float VaneOnAt = -1f;
        }

        sealed class LevaAudio
        {
            public bool Line, Rise;
            public Layer LineLayer, RiseLayer, BodyLayer;
            public Vector3 Grip;
        }

        sealed class PitcherAudio
        {
            public Layer Spit, Stretch, Roll, Deep;
            /// <summary>四段（噴濺、進氣、捲入、太深）的交叉淡接的位置、各自最近一次的大小。</summary>
            public readonly float[] Weight = new float[4];
            public readonly float[] Level = new float[4];
            public float LastSteamed = -100f;
        }

        enum GrindMode { None, Dose, Parts }

        static readonly int LoopKinds = Enum.GetValues(typeof(BarLoop)).Length;
        static readonly string[] KindNames = Enum.GetNames(typeof(ItemKind));

        BarStation _station;
        AudioService _audio;
        bool _hooked;
        readonly Dictionary<string, LoopIn>[] _ins = new Dictionary<string, LoopIn>[LoopKinds];
        readonly Dictionary<string, Dictionary<string, Layer>> _layers = new Dictionary<string, Dictionary<string, Layer>>(StringComparer.Ordinal);
        readonly List<Layer> _allLayers = new List<Layer>();
        readonly List<GroupAudio> _groups = new List<GroupAudio>();
        readonly Dictionary<string, LevaAudio> _levas = new Dictionary<string, LevaAudio>(StringComparer.Ordinal);
        readonly Dictionary<string, PitcherAudio> _pitchers = new Dictionary<string, PitcherAudio>(StringComparer.Ordinal);
        readonly Dictionary<string, float> _purgeAt = new Dictionary<string, float>(StringComparer.Ordinal);
        readonly HashSet<string> _purgePlayed = new HashSet<string>(StringComparer.Ordinal);
        readonly List<CarryItem> _items = new List<CarryItem>();
        readonly HashSet<CarryItem> _handled = new HashSet<CarryItem>();
        readonly List<CarryItem> _handledList = new List<CarryItem>();
        readonly Dictionary<CarryItem, float> _grabbedAt = new Dictionary<CarryItem, float>();
        CafeOrders _orders;
        GameRoot _game;
        float _nextFind;
        float _duckDb;
        float _duck = 1f;

        // EK43
        Layer _ek43Idle, _ek43Grind;
        float _ek43OnAt = -1f;
        /// <summary>這一次開機有播開機的檔（空轉的循環接在它後面，用短的淡入）。</summary>
        bool _ek43StartPlayed;
        GameObject _ek43StartAnchor;
        float _ek43Load;
        float _ek43IdlePitch = 1f;
        // E80S
        Layer _e80Grind;
        GrindMode _e80Mode;
        float _e80StartAt, _e80EndAt;
        GameObject _e80DoseAnchor;
        // 手沖
        Layer _pourLow, _pourMid, _pourHigh, _pourBloom;
        float _bloomMix;
        readonly Layer[] _server = new Layer[3];
        float _dropTimer;

        /// <summary>【可注入】對話是不是在進行中（預設看 GameRoot 的對話）。說話的時候吧台的聲音壓低 <see cref="BarAudioSpec.DialogueDuckDb"/> dB。</summary>
        public Func<bool> DialogueActive { get; set; }

        /// <summary>吧台有沒有人在用（咖啡廳交進來：矮門打開）。false：所有的循環停掉、不開新的（單次的聲音照樣）。null：一直在用（單獨搭的吧台、測試）。</summary>
        public Func<bool> InUse { get; set; }

        /// <summary>【除錯、測試】打開時（不是 null）記下這個元件叫聲音服務播的每一個聲音：遊戲時間、那時筆記本上的步驟、做什麼、id、音量、音高（tab 分隔）。</summary>
        public List<string> Transcript { get; set; }

        /// <summary>現在壓低了幾 dB（0 或往 <see cref="BarAudioSpec.DialogueDuckDb"/> 滑）。</summary>
        public float DuckDb => _duckDb;

        public BarStation Station => _station;

        /// <summary>用哪一個聲音服務：建的時候交進來的；沒有就用現在場景的（<see cref="AudioService.Current"/>）。</summary>
        AudioService Audio => _audio != null ? _audio : AudioService.Current;

        /// <summary>掛在吧台上（已經有就用那一個）。audio 可以是 null：用現在場景的聲音服務。</summary>
        public static BarAudio Attach(BarStation station, AudioService audio)
        {
            if (station == null) return null;
            BarAudio bar = station.GetComponent<BarAudio>();
            if (bar == null) bar = station.gameObject.AddComponent<BarAudio>();
            bar.Init(station, audio);
            return bar;
        }

        public void Init(BarStation station, AudioService audio)
        {
            _audio = audio;
            if (_station == station && _hooked) return;
            Unhook();
            _station = station;
            if (_station == null) return;
            for (int i = 0; i < _ins.Length; i++)
                if (_ins[i] == null) _ins[i] = new Dictionary<string, LoopIn>(StringComparer.Ordinal);
            _station.Sound.Cue += OnCue;
            _station.Sound.Loop += OnLoop;
            // 拿起來過的東西：放下時才算「你放的」（整理吧台時一次放回原位的不出聲）
            var seen = new HashSet<CarryItem>();
            void Add(CarryItem item)
            {
                if (item == null || !seen.Add(item)) return;
                _items.Add(item);
                item.Grabbed += OnGrabbed;
            }
            foreach (CarryItem item in _station.GetComponentsInChildren<CarryItem>(true)) Add(item);
            foreach (Cup c in _station.Cups) Add(c);
            foreach (Portafilter p in _station.Portafilters) Add(p);
            foreach (CarryItem item in new CarryItem[] { _station.Tamper, _station.BeanCup, _station.CatchCup, _station.Kettle, _station.Server, _station.Filter,
                         _station.Pitcher, _station.SteamTowel, _station.CocoaScoop, _station.StirSpoon })
                Add(item);
            if (_station.Fridge != null)
                foreach (MilkBottle b in _station.Fridge.Bottles) Add(b);
            _groups.Clear();
            foreach (EspressoGroup g in _station.Groups)
            {
                if (g == null) continue;
                _groups.Add(new GroupAudio
                {
                    Group = g, Name = g.GroupName, Strada = g.Source is StradaPaddle,
                    Pump = LayerFor(PumpLayer, g.GroupName), Line = LayerFor(PumpLineLayer, g.GroupName), Cup = LayerFor(CupLayer, g.GroupName),
                    Flow = LayerFor(FlowLayer, g.GroupName),
                });
            }
            _ek43Idle = LayerFor(Ek43IdleLayer, Ek43Key);
            _ek43Grind = LayerFor(Ek43GrindLayer, Ek43Key);
            _e80Grind = LayerFor(E80sGrindLayer, E80sKey);
            _pourLow = LayerFor(PourLowLayer, KettleKey);
            _pourMid = LayerFor(PourMidLayer, KettleKey);
            _pourHigh = LayerFor(PourHighLayer, KettleKey);
            _pourBloom = LayerFor(PourBloomLayer, KettleKey);
            for (int i = 0; i < _server.Length; i++) _server[i] = LayerFor(ServerLayers[i], ServerKey);
            _hooked = true;
        }

        void Start()
        {
            // 新點單的輕鈴：咖啡廳的點單（和吧台掛在同一個地點上；沒有就算了）
            _orders = GetComponentInParent<CafeOrders>();
            if (_orders != null) _orders.OrderPlaced += OnOrderPlaced;
        }

        void OnDestroy()
        {
            StopAll();
            Unhook();
            if (_orders != null) _orders.OrderPlaced -= OnOrderPlaced;
            _orders = null;
        }

        void OnDisable()
        {
            StopAll();
        }

        void Unhook()
        {
            if (_station != null && _hooked)
            {
                _station.Sound.Cue -= OnCue;
                _station.Sound.Loop -= OnLoop;
            }
            foreach (CarryItem item in _items)
                if (item != null) item.Grabbed -= OnGrabbed;
            _items.Clear();
            _hooked = false;
        }

        // =====================================================================================
        // 事件
        // =====================================================================================

        void OnGrabbed(CarryItem item)
        {
            if (_handled.Add(item)) _handledList.Add(item);
            _grabbedAt[item] = Time.time;
        }

        void OnLoop(BarLoopEvent e)
        {
            Dictionary<string, LoopIn> map = _ins[(int)e.Loop];
            if (map == null) return;
            if (!map.TryGetValue(e.Key, out LoopIn s))
            {
                if (!e.Active) return;
                s = new LoopIn { Key = e.Key };
                map.Add(e.Key, s);
            }
            if (!e.Active)
            {
                s.Active = false;
                return;
            }
            if (!s.Active)
            {
                s.Active = true;
                s.StartedAt = Time.time;
            }
            s.A = e.A;
            s.B = e.B;
            s.C = e.C;
            s.Position = e.Position;
            s.LastSeen = Time.time;
        }

        void OnCue(BarCueEvent e)
        {
            if (Audio == null) return;
            switch (e.Cue)
            {
                // ---- EK43 ----
                case BarCue.Ek43SwitchOn:
                    Play(Sounds.BarEk43Switch, e.Position);
                    // 開機的檔跟著一個空物件播：還沒轉到全速就關掉（豆倉空的，0.6 秒自己關）時把它切掉
                    PlayFollowing(ref _ek43StartAnchor, "聲音：EK43 開機", BarAudioSpec.Ek43Start, Ek43Spout, BarAudioSpec.Ek43SynthTrim);
                    _ek43OnAt = Time.time;
                    _ek43StartPlayed = true;
                    break;
                case BarCue.Ek43SwitchOff:
                    Play(Sounds.BarEk43Switch, e.Position);
                    break;
                case BarCue.Ek43LastBeans:
                    Play(BarAudioSpec.Ek43Last, e.Position, BarAudioSpec.Ek43SynthTrim);
                    break;
                case BarCue.Ek43Stop:
                    if (_ek43OnAt >= 0f && Time.time - _ek43OnAt < BarAudioSpec.Ek43IdleAt && _ek43StartAnchor != null)
                    {
                        Destroy(_ek43StartAnchor);
                        _ek43StartAnchor = null;
                    }
                    Stop(_ek43Idle, true);
                    Stop(_ek43Grind, true);
                    Play(BarAudioSpec.Ek43Stop, e.Position, BarAudioSpec.Ek43SynthTrim);
                    _ek43OnAt = -1f;
                    _ek43StartPlayed = false;
                    _ek43Load = 0f;
                    _ek43IdlePitch = 1f;
                    break;
                case BarCue.BeansIntoHopper:
                    Play(Sounds.BarBeansHopper, e.Position);
                    break;
                case BarCue.CatchCupClamp:
                    if (ByHand(OccupantAt(e.Position))) Play(BarAudioSpec.ClampSound, e.Position, BarAudioSpec.ClampVolume);
                    break;
                case BarCue.CatchCupUnclamp:
                    if (_station.CatchCup != null && _station.CatchCup.IsHeld) Play(BarAudioSpec.ClampSound, e.Position, BarAudioSpec.UnclampVolume, BarAudioSpec.UnclampPitch);
                    break;
                // ---- E80S ----
                case BarCue.E80sGrindStart:
                    StartE80s(e);
                    break;
                case BarCue.E80sGrindStop:
                    StopE80s(e);
                    break;
                // ---- 手沖 ----
                case BarCue.FilterTake:
                    Play(Sounds.BarFilterPlace, e.Position, BarAudioSpec.FilterTakeVolume);
                    break;
                case BarCue.FilterFold:
                    Play(Sounds.BarFilterFold, e.Position);
                    break;
                case BarCue.FilterPlace:
                    Play(Sounds.BarFilterPlace, e.Position);
                    break;
                case BarCue.FilterToss:
                    // 用過的：拿起來的「啵」和丟進桶裡的「啪」都在這一個檔裡（拿起來的那一刻 FilterLift 不另外出聲）
                    if (e.Value >= 0.5f) Play(Sounds.BarFilterToss, e.Position);
                    else Play(Sounds.BarFilterPlace, e.Position, BarAudioSpec.CleanFilterTossVolume);
                    break;
                case BarCue.GroundsIntoDripper:
                    Play(Sounds.BarGroundsPour, e.Position);
                    break;
                case BarCue.PourStart:
                    Play(Sounds.BarPourStart, e.Position, BarAudioSpec.PourStartVolume(e.Value));
                    break;
                case BarCue.PourStop:
                    Play(Sounds.BarPourStop, e.Position);
                    break;
                // ---- 義式 ----
                case BarCue.ValveOpen:
                    if (IsStrada(e.Key)) Play(Sounds.BarStradaValve, e.Position);
                    break;
                case BarCue.ValveClose:
                    if (IsStrada(e.Key)) Play(BarAudioSpec.StradaRelease, e.Position);
                    break;
                case BarCue.ShotFinished:
                    FinishShot(e);
                    break;
                case BarCue.PortafilterUnlock:
                    if (PortafilterJustGrabbed()) Play(Sounds.BarPfUnlock, e.Position);
                    break;
                case BarCue.Tamp:
                    Play(Sounds.BarTampPress, e.Position, BarAudioSpec.TampVolume(e.Value));
                    break;
                case BarCue.Knock:
                    Play(Sounds.BarKnock, e.Position, e.Value >= 0.5f ? 1f : BarAudioSpec.DryKnockVolume);
                    break;
                case BarCue.TowelWipe:
                    Play(Sounds.BarTowelWipe, e.Position);
                    break;
                case BarCue.LevaPullStart:
                    Play(BarAudioSpec.LevaPull, e.Position);
                    break;
                case BarCue.LevaCocked:
                    Leva(e.Key).Line = true;
                    break;
                case BarCue.LevaReleased:
                {
                    LevaAudio l = Leva(e.Key);
                    l.Line = false;
                    l.Rise = true;
                    // 音效包：手帶回位的接觸聲（合成的沒有這一聲：放手之後只有彈簧帶回去的循環）
                    if (BarAudioSpec.LevaPack) Play(Sounds.BarPackLevaReturn, e.Position);
                    break;
                }
                case BarCue.LevaTop:
                    Leva(e.Key).Rise = false;
                    Play(BarAudioSpec.LevaPack ? Sounds.BarPackLevaTap : Sounds.BarLevaTop, e.Position);
                    break;
                // ---- 放下、出杯 ----
                case BarCue.ItemPlaced:
                    Placed(e);
                    break;
                case BarCue.Served:
                    if (e.Value >= 0.5f) Play(Sounds.BarReadyBell, e.Position);
                    break;
                // ---- 牛奶、熱水、可可、冰箱 ----
                case BarCue.SteamOpen:
                    Play(Sounds.BarSteamLever, e.Position);
                    break;
                case BarCue.SteamClose:
                    Play(Sounds.BarSteamLever, e.Position, BarAudioSpec.LeverCloseVolume);
                    // 關汽的尾聲：只在打牛奶的時候關才響一次（只是放蒸氣的話，放蒸氣的檔自己有關閥的聲音）
                    if (SteamedJustNow()) Play(BarAudioSpec.SteamOff, e.Position, BarAudioSpec.SteamOffTrim);
                    break;
                case BarCue.PitcherTap:
                    Play(Sounds.BarPitcherTap, e.Position);
                    break;
                case BarCue.WandWipe:
                    Play(Sounds.BarTowelWand, e.Position);
                    break;
                case BarCue.CocoaScoop:
                    Play(BarAudioSpec.CocoaScoopSound, e.Position, BarAudioSpec.CocoaScoopVolume);
                    break;
                case BarCue.FridgeOpen:
                    Play(Sounds.BarFridgeOpen, e.Position);
                    break;
                case BarCue.FridgeClose:
                    Play(Sounds.BarFridgeClose, e.Position);
                    break;
                case BarCue.EspressoIntoCup:
                    Play(BarAudioSpec.EspressoIntoCupSound, e.Position, BarAudioSpec.EspressoIntoCupVolume);
                    break;
                // 不另外出聲的：Ek43GrindStart（磨豆的循環自己進來）、ShotStart、PortafilterLock（鎖上的聲音從放進沖煮頭的那一刻開始）、
                // FilterLift（丟進濾紙桶時一起響）、MilkIntoPitcherStart、MilkIntoCupStart、HotWaterOpen、HotWaterClose（持續的聲音自己開始、停）
            }
        }

        void OnOrderPlaced(CafeOrders.Order order)
        {
            if (_station == null) return;
            Vector3 at = _station.ServingSpots.Count > 0 && _station.ServingSpots[0] != null ? _station.ServingSpots[0].transform.position : _station.transform.position;
            Play(Sounds.BarOrderBell, at);
        }

        // ---- 事件的小幫手 ----

        Vector3 Ek43Spout => _station.transform.TransformPoint(BaristaLayout.Ek43Spout);

        bool IsStrada(string groupName)
        {
            foreach (GroupAudio g in _groups)
                if (g.Name == groupName) return g.Strada;
            return false;
        }

        /// <summary>這個位置的放置點上面的東西（ItemPlaced、夾上接粉杯的事件帶的是放置點的位置）。</summary>
        CarryItem OccupantAt(Vector3 position, out ItemSocket socket)
        {
            foreach (ItemSocket s in _station.Sockets)
            {
                if (s == null || s.Occupant == null) continue;
                if ((s.transform.position - position).sqrMagnitude < 1e-8f)
                {
                    socket = s;
                    return s.Occupant;
                }
            }
            socket = null;
            return null;
        }

        CarryItem OccupantAt(Vector3 position) => OccupantAt(position, out _);

        /// <summary>是你放的：拿起來之後還沒放下過（整理吧台時一次放回原位的不是）。</summary>
        bool ByHand(CarryItem item) => item != null && (item.IsHeld || _handled.Contains(item));

        bool PortafilterJustGrabbed()
        {
            foreach (Portafilter p in _station.Portafilters)
            {
                if (p == null) continue;
                if (p.IsHeld) return true;
                if (_grabbedAt.TryGetValue(p, out float at) && Time.time - at <= 0.3f) return true;
            }
            return false;
        }

        bool SteamedJustNow()
        {
            foreach (KeyValuePair<string, PitcherAudio> pair in _pitchers)
                if (Time.time - pair.Value.LastSteamed <= BarAudioSpec.SteamOffWindow) return true;
            return false;
        }

        void Placed(BarCueEvent e)
        {
            CarryItem item = OccupantAt(e.Position, out ItemSocket socket);
            if (item == null || socket == null || !ByHand(item)) return;
            int kind = (int)item.Kind;
            if (kind < 0 || kind >= KindNames.Length || KindNames[kind] != e.Key) return;
            bool cappuccino = item is Cup cup && cup.CupType == CupKind.CappuccinoCup;
            if (BarAudioSpec.PlacedSound(item.Kind, socket.Surface, cappuccino, out string id, out float volume)) Play(id, e.Position, volume);
        }

        LevaAudio Leva(string name)
        {
            if (!_levas.TryGetValue(name, out LevaAudio l))
            {
                l = new LevaAudio { LineLayer = LayerFor(LevaLineLayer, name), RiseLayer = LayerFor(LevaRiseLayer, name), BodyLayer = LayerFor(LevaBodyLayer, name) };
                _levas.Add(name, l);
            }
            return l;
        }

        PitcherAudio Pitcher(string name)
        {
            if (!_pitchers.TryGetValue(name, out PitcherAudio p))
            {
                p = new PitcherAudio
                {
                    Spit = LayerFor(SpitLayer, name), Stretch = LayerFor(StretchLayer, name), Roll = LayerFor(RollLayer, name), Deep = LayerFor(DeepLayer, name),
                };
                _pitchers.Add(name, p);
            }
            return p;
        }

        // ---- E80S：一份用「磨一份」的檔；其他用三段 ----

        void StartE80s(BarCueEvent e)
        {
            AudioService audio = Audio;
            var p = _station.Grinder != null ? _station.Grinder.Fork.Occupant as Portafilter : null;
            float dose = p != null ? p.DoseG : 0f;
            float speed = Mathf.Max(0.1f, _station.Feel.grinderGramsPerSecond);
            // 這一幀已經磨了一點（磨豆機先加粉、再發事件）
            float seconds = Mathf.Max(0f, e.Value - dose) / speed + Time.deltaTime;
            _e80StartAt = Time.time;
            if (!BarAudioSpec.E80sPack && Mathf.Abs(seconds - BarAudioSpec.E80sDoseSeconds) <= BarAudioSpec.E80sDoseTolerance && audio.HasClip(BarAudioSpec.E80sDose))
            {
                _e80Mode = GrindMode.Dose;
                _e80EndAt = Time.time + seconds;
                // 跟著一個空物件播：中途停的時候把它刪掉，聲音服務就把這個檔切掉（0.08 秒淡出）
                PlayFollowing(ref _e80DoseAnchor, "聲音：E80S 磨一份", BarAudioSpec.E80sDose, e.Position, 1f);
            }
            else
            {
                _e80Mode = GrindMode.Parts;
                Play(BarAudioSpec.E80sStart, e.Position);
            }
        }

        void StopE80s(BarCueEvent e)
        {
            switch (_e80Mode)
            {
                case GrindMode.Dose:
                    // 照預定的時間停：檔案裡已經有停下來的聲音；提早停（把手被拿走）：切掉、換成停的那一段
                    if (Time.time < _e80EndAt - BarAudioSpec.E80sDoseCutSlack)
                    {
                        if (_e80DoseAnchor != null) Destroy(_e80DoseAnchor);
                        _e80DoseAnchor = null;
                        Play(BarAudioSpec.E80sStop, e.Position);
                    }
                    break;
                case GrindMode.Parts:
                    Stop(_e80Grind, true);
                    Play(BarAudioSpec.E80sStop, e.Position);
                    break;
            }
            _e80Mode = GrindMode.None;
        }

        void FinishShot(BarCueEvent e)
        {
            bool packStrada = false;
            foreach (GroupAudio g in _groups)
            {
                if (g.Name != e.Key) continue;
                Stop(g.Cup, false);
                packStrada = g.Strada && BarAudioSpec.StradaPack;
            }
            // 音效包的 Strada：出液的循環和撥回的收尾已經有落杯的細流和最後的滴，不再疊合成的
            if (!packStrada) Play(Sounds.BarEspressoDrips, e.Position);
        }

        // =====================================================================================
        // 每一幀
        // =====================================================================================

        void LateUpdate()
        {
            if (_station == null) return;
            AudioService audio = Audio;
            float dt = Time.deltaTime;
            UpdateDuck();
            ExpireStale();
            bool inUse = InUse == null || InUse();
            if (audio != null && inUse)
            {
                DriveEk43(dt);
                DriveE80s();
                DriveKettle(dt);
                DriveServer(dt);
                DriveGroups();
                DriveLevas();
                DriveSteam(dt);
                DriveFlows();
            }
            else StopAll();
            ForgetPlaced();
        }

        void UpdateDuck()
        {
            bool talking = DialogueActive != null ? DialogueActive() : Talking();
            _duckDb = Mathf.MoveTowards(_duckDb, talking ? BarAudioSpec.DialogueDuckDb : 0f,
                Time.unscaledDeltaTime * Mathf.Abs(BarAudioSpec.DialogueDuckDb) / BarAudioSpec.DuckSlideSeconds);
            _duck = Mathf.Pow(10f, _duckDb / 20f);
        }

        bool Talking()
        {
            if (_game == null && Time.unscaledTime >= _nextFind)
            {
                _nextFind = Time.unscaledTime + 1f;
                _game = FindAnyObjectByType<GameRoot>();
            }
            return _game != null && _game.Dialogue != null && _game.Dialogue.IsRunning;
        }

        /// <summary>一陣子沒有新的數字的持續聲音：當作停了（器材被刪掉、沒來得及發「停」）。遊戲暫停時時間不走，不會被當作停了。</summary>
        void ExpireStale()
        {
            float now = Time.time;
            foreach (Dictionary<string, LoopIn> map in _ins)
            {
                if (map == null) continue;
                foreach (KeyValuePair<string, LoopIn> pair in map)
                    if (pair.Value.Active && now - pair.Value.LastSeen > BarAudioSpec.StaleSeconds) pair.Value.Active = false;
            }
        }

        /// <summary>放下了的東西：下一次放下要重新拿起來才算「你放的」。</summary>
        void ForgetPlaced()
        {
            for (int i = _handledList.Count - 1; i >= 0; i--)
            {
                CarryItem item = _handledList[i];
                if (item != null && (item.IsHeld || item.IsReturning)) continue;
                _handled.Remove(item);
                _handledList.RemoveAt(i);
            }
        }

        LoopIn In(BarLoop loop, string key)
        {
            Dictionary<string, LoopIn> map = _ins[(int)loop];
            return map != null && key != null && map.TryGetValue(key, out LoopIn s) ? s : null;
        }

        static bool On(LoopIn s) => s != null && s.Active;

        /// <summary>在動，或剛停不到 hold 秒（一幀一幀交出來的流量偶爾一幀是 0）。</summary>
        static bool Held(LoopIn s, float hold) => s != null && (s.Active || Time.time - s.LastSeen <= hold);

        // ---- EK43 ----

        void DriveEk43(float dt)
        {
            LoopIn m = In(BarLoop.Ek43Motor, Ek43Key);
            if (!On(m))
            {
                Stop(_ek43Idle, true);
                Stop(_ek43Grind, true);
                _ek43Load = 0f;
                _ek43IdlePitch = 1f;
                // 馬達在這次開機之後動過、現在停了：忘掉這次開機。開關剛按下、馬達的數字下一幀才來的時候不忘
                // （不然下一幀會當作「沒聽到開機」直接接上空轉，和開機的檔疊在一起；提早關也切不掉開機的檔）
                if (m != null && m.LastSeen >= _ek43OnAt)
                {
                    _ek43OnAt = -1f;
                    _ek43StartPlayed = false;
                }
                return;
            }
            // 沒聽到開機（例如這個元件比較晚才接上）：當作已經在空轉
            if (_ek43OnAt < 0f) _ek43OnAt = m.StartedAt - BarAudioSpec.Ek43IdleAt;
            bool grinding = m.A >= 0.5f;
            _ek43Load = Mathf.MoveTowards(_ek43Load, grinding ? 1f : 0f, dt / (grinding ? BarAudioSpec.Ek43LoadSeconds : BarAudioSpec.Ek43UnloadSeconds));
            float drop = 1f - BarAudioSpec.Ek43LoadedPitch;
            _ek43IdlePitch = Mathf.MoveTowards(_ek43IdlePitch, grinding ? BarAudioSpec.Ek43LoadedPitch : 1f,
                dt * drop / (grinding ? BarAudioSpec.Ek43LoadSeconds : BarAudioSpec.Ek43PitchUpSeconds));
            Vector3 at = Ek43Spout;
            float since = Time.time - _ek43OnAt;
            // 空轉：開機的檔放完時接上，之後一直在。合成的：磨豆時音量 0、音高跟著轉速掉下來（磨豆的檔本來就慢 5%）。
            // 音效包：研磨疊在空轉上面（兩條分軌原增益相加就是混音；空轉是 100 Hz 一族的嗡，不跟著負載變音高——負載下照樣聽得到馬達）
            bool pack = BarAudioSpec.Ek43Pack;
            if (since >= BarAudioSpec.Ek43IdleAt)
                Set(_ek43Idle, BarAudioSpec.Ek43Idle, true, at, pack ? 1f : 1f - _ek43Load, pack ? 1f : _ek43IdlePitch,
                    _ek43StartPlayed && since < BarAudioSpec.Ek43IdleAt + 0.1f ? BarAudioSpec.Ek43IdleFade : -1f);
            Set(_ek43Grind, BarAudioSpec.Ek43Grind, grinding || _ek43Load > 0.001f, at, _ek43Load, 1f);
        }

        // ---- E80S ----

        void DriveE80s()
        {
            LoopIn m = In(BarLoop.E80sMotor, E80sKey);
            float at = BarAudioSpec.E80sLoopAt;
            bool on = On(m) && _e80Mode == GrindMode.Parts && Time.time - _e80StartAt >= at;
            float since = Time.time - _e80StartAt;
            Set(_e80Grind, BarAudioSpec.E80sGrind, on, m != null ? m.Position : default, 1f, 1f, since < at + 0.1f ? BarAudioSpec.E80sLoopFade : -1f);
            if (!On(m) && _e80Mode == GrindMode.Parts && Time.time - _e80StartAt > BarAudioSpec.StaleSeconds) _e80Mode = GrindMode.None;
        }

        // ---- 手沖：注水 ----

        void DriveKettle(float dt)
        {
            LoopIn k = In(BarLoop.KettlePour, KettleKey);
            if (!On(k))
            {
                Stop(_pourLow, true);
                Stop(_pourMid, true);
                Stop(_pourHigh, true);
                Stop(_pourBloom, true);
                _bloomMix = 0f;
                return;
            }
            float flow = k.A, height = k.B;
            float bloomTarget = k.C >= 0.5f ? 1f : 0f;
            _bloomMix = Time.time - k.StartedAt < 1e-4f ? bloomTarget : Mathf.MoveTowards(_bloomMix, bloomTarget, dt / BarAudioSpec.BloomCrossfadeSeconds);
            BarAudioSpec.PourWeights(flow, out float low, out float mid, out float high);
            float drop = BarAudioSpec.PourDropGain(height);
            float pour = (1f - _bloomMix) * drop;
            float bloom = _bloomMix * BarAudioSpec.BloomLevel(flow) * drop;
            SetLazy(_pourLow, BarAudioSpec.PourLow, k.Position, low * pour, 1f);
            SetLazy(_pourMid, BarAudioSpec.PourMid, k.Position, mid * pour, 1f);
            SetLazy(_pourHigh, BarAudioSpec.PourHigh, k.Position, high * pour, 1f);
            SetLazy(_pourBloom, Sounds.BarPourBloom, k.Position, bloom, 1f);
            // 落差：低的悶、高的亮（每一個在響的層都套）
            float cutoff = BarAudioSpec.PourMuffleHz(height);
            AudioService audio = Audio;
            if (_pourLow.Playing) audio.SetLoopMuffle(_pourLow.Key, cutoff);
            if (_pourMid.Playing) audio.SetLoopMuffle(_pourMid.Key, cutoff);
            if (_pourHigh.Playing) audio.SetLoopMuffle(_pourHigh.Key, cutoff);
            if (_pourBloom.Playing) audio.SetLoopMuffle(_pourBloom.Key, cutoff);
        }

        // ---- 手沖：咖啡滴進下壺 ----

        void DriveServer(float dt)
        {
            LoopIn s = In(BarLoop.ServerInflow, ServerKey);
            if (!Held(s, BarAudioSpec.ServerHoldSeconds))
            {
                for (int i = 0; i < _server.Length; i++) Stop(_server[i], true);
                _dropTimer = 0f;
                return;
            }
            float flow = s.A, fill = s.B;
            bool stream = flow > BarAudioSpec.ServerStreamMinFlow;
            float level = stream ? Mathf.Clamp(flow / BarAudioSpec.ServerStreamRefFlow, BarAudioSpec.ServerStreamMinLevel, 1f) : 0f;
            BarAudioSpec.ServerWeights(fill, out float w1, out float w2, out float w3);
            SetLazy(_server[0], Sounds.BarServerStream1, s.Position, w1 * level, 1f);
            SetLazy(_server[1], Sounds.BarServerStream2, s.Position, w2 * level, 1f);
            SetLazy(_server[2], Sounds.BarServerStream3, s.Position, w3 * level, 1f);
            // 細流斷了：一滴一滴（每 0.05 ÷ 流量 秒一滴，照滿的程度挑哪一滴）
            if (!stream && s.Active && flow > 0f)
            {
                _dropTimer -= dt;
                if (_dropTimer <= 0f)
                {
                    int index = BarAudioSpec.DropIndex(fill);
                    float v = _duck;
                    Audio.PlayVariantIndexAt(Sounds.BarServerDrop, s.Position, index, v);
                    Note("單次（第 " + (index + 1) + " 滴）", Sounds.BarServerDrop, v, 1f);
                    _dropTimer = Mathf.Max(BarAudioSpec.DropGrams / flow, 1f / BarAudioSpec.MaxDropsPerSecond);
                }
            }
            else _dropTimer = 0f;
        }

        // ---- Strada 的幫浦、咖啡流進杯子 ----

        void DriveGroups()
        {
            float now = Time.time;
            foreach (GroupAudio g in _groups)
            {
                LoopIn p = In(BarLoop.GroupPressure, g.Name);
                float bar = On(p) ? p.A : 0f;
                Vector3 at = p != null ? p.Position : g.Group != null ? g.Group.SeatPoint : transform.position;
                bool packStrada = g.Strada && BarAudioSpec.StradaPack;
                if (packStrada)
                {
                    // 音效包（m）：出液中的循環（幫浦、機械聲、落杯的細流混在一起）照壓力簡化地帶動；兩個沖煮頭各自一個循環。合成的幫浦、杯流不放
                    bool pressure = bar > BarAudioSpec.NoPressureBar;
                    Set(g.Flow, Sounds.BarPackStradaFlow, pressure, at, BarAudioSpec.PackFlowVolume(bar), BarAudioSpec.PackFlowPitch(bar));
                    Set(g.Pump, null, false, at, 0f, 1f);
                    Set(g.Line, null, false, at, 0f, 1f);
                    Set(g.Cup, null, false, at, 0f, 1f);
                    g.PumpOnAt = -1f;
                    g.VanePumping = false;
                    continue;
                }
                Set(g.Flow, null, false, at, 0f, 1f);
                if (g.Strada)
                {
                    bool pressure = bar > BarAudioSpec.NoPressureBar;
                    if (!BarAudioSpec.VanePump)
                    {
                        // 版本 a（齒輪泵）：閥一開 0.25 秒從 0.2 滑到該有的音高；音高 0.3 + 0.7 × bar ÷ 9、音量 = 音高^1.5
                        if (pressure && g.PumpOnAt < 0f) g.PumpOnAt = now;
                        if (!pressure) g.PumpOnAt = -1f;
                        float target = BarAudioSpec.PumpPitch(bar);
                        float t = g.PumpOnAt >= 0f ? (now - g.PumpOnAt) / BarAudioSpec.PumpGlideSeconds : 1f;
                        float pitch = t < 1f ? Mathf.Lerp(BarAudioSpec.PumpGlideFrom, target, t) : target;
                        Set(g.Pump, Sounds.BarStradaPumpA, pressure, at, BarAudioSpec.PumpVolume(pitch), pitch);
                        Set(g.Line, null, false, at, 0f, 1f);
                    }
                    else
                    {
                        // 版本 b（葉片泵）：預浸（4 bar 以下）只有水流過的聲音；4 bar 以上起動、接循環；回到 4 bar 以下停
                        if (bar >= BarAudioSpec.VaneOnBar && !g.VanePumping)
                        {
                            g.VanePumping = true;
                            g.VaneOnAt = now;
                            Play(Sounds.BarStradaPumpStartB, at);
                        }
                        else if (bar < BarAudioSpec.VaneOnBar && g.VanePumping)
                        {
                            g.VanePumping = false;
                            Stop(g.Pump, true);
                            Play(Sounds.BarStradaPumpStopB, at);
                        }
                        Set(g.Line, Sounds.BarStradaLine, pressure && !g.VanePumping, at, 1f, 1f);
                        float since = now - g.VaneOnAt;
                        Set(g.Pump, Sounds.BarStradaPumpB, g.VanePumping && since >= BarAudioSpec.VanePumpAt, at, 1f, 1f,
                            since < BarAudioSpec.VanePumpAt + 0.1f ? BarAudioSpec.VanePumpFade : -1f);
                    }
                }
                // 咖啡流進杯子（兩台都有）：音量照流量、杯子越滿音越高
                LoopIn c = In(BarLoop.CupStream, g.Name);
                bool flowing = Held(c, BarAudioSpec.CupHoldSeconds);
                Set(g.Cup, Sounds.BarEspressoStream, flowing, c != null ? c.Position : at, flowing ? c.A / BarAudioSpec.CupRefFlow : 0f,
                    flowing ? 1f + BarAudioSpec.CupPitchPerFill * Mathf.Clamp01(c.B) : 1f);
            }
        }

        // ---- Leva ----

        void DriveLevas()
        {
            foreach (KeyValuePair<string, LevaAudio> pair in _levas)
            {
                LevaAudio l = pair.Value;
                LoopIn lever = In(BarLoop.LevaLever, pair.Key);
                if (lever != null) l.Grip = lever.Position;
                // 拉霸停在頂端（沒有在動）：沒有水聲
                if (!On(lever))
                {
                    l.Line = false;
                    l.Rise = false;
                }
                if (BarAudioSpec.LevaPack)
                {
                    // 音效包（m）：拉到底（預浸）到回到頂之間，機身的低鳴一直在（保持段剪成的循環）
                    Set(l.BodyLayer, Sounds.BarPackLevaBody, l.Line || l.Rise, l.Grip, 1f, 1f);
                    Set(l.LineLayer, null, false, l.Grip, 0f, 1f);
                    Set(l.RiseLayer, null, false, l.Grip, 0f, 1f);
                    continue;
                }
                Set(l.BodyLayer, null, false, l.Grip, 0f, 1f);
                Set(l.LineLayer, Sounds.BarStradaLine, l.Line, l.Grip, BarAudioSpec.LevaLineVolume, 1f);
                Set(l.RiseLayer, Sounds.BarLevaRise, l.Rise, l.Grip, 1f, 1f);
            }
        }

        // ---- 打奶泡、放蒸氣 ----

        void DriveSteam(float dt)
        {
            float now = Time.time;
            Dictionary<string, LoopIn> steams = _ins[(int)BarLoop.MilkSteam];
            foreach (KeyValuePair<string, LoopIn> pair in steams)
            {
                LoopIn s = pair.Value;
                PitcherAudio p = Pitcher(pair.Key);
                if (!s.Active)
                {
                    Stop(p.Spit, true);
                    Stop(p.Stretch, true);
                    Stop(p.Roll, true);
                    Stop(p.Deep, true);
                    for (int k = 0; k < 4; k++) p.Weight[k] = 0f;
                    continue;
                }
                p.LastSteamed = now;
                int zone = Mathf.RoundToInt(s.B) - (int)SteamZone.Spray; // 0 噴濺、1 進氣、2 捲入、3 太深
                float steam = s.A;
                bool first = now - s.StartedAt < 1e-4f;
                for (int k = 0; k < 4; k++)
                    p.Weight[k] = first ? (k == zone ? 1f : 0f) : Mathf.MoveTowards(p.Weight[k], k == zone ? 1f : 0f, dt / BarAudioSpec.SteamZoneCrossfadeSeconds);
                // 這一段現在的大小（換段的時候，淡出的那一段留著最後的大小）
                switch (zone)
                {
                    case 0:
                        p.Level[0] = steam;
                        break;
                    case 1:
                        float air = Mathf.Clamp01(s.C / Mathf.Max(0.01f, _station.Milk.aerateMlPerSecond));
                        p.Level[1] = Mathf.Max(air, BarAudioSpec.StretchFloor * steam);
                        break;
                    case 2:
                        p.Level[2] = steam * (BarAudioSpec.RollSpinBase + BarAudioSpec.RollSpinGain * Mathf.Clamp01(s.C));
                        break;
                    case 3:
                        p.Level[3] = steam;
                        break;
                }
                LoopIn heat = In(BarLoop.MilkHeat, pair.Key);
                float rollPitch = BarAudioSpec.RollPitch(heat != null ? heat.A : 0f);
                SetLazy(p.Spit, Sounds.BarSteamSpit, s.Position, p.Weight[0] * p.Level[0], 1f);
                // 進氣：合成的照蒸氣改一陣一陣的快慢（音高）；音效包的是錄好的一陣一陣，不改音高
                SetLazy(p.Stretch, BarAudioSpec.SteamStretch, s.Position, p.Weight[1] * p.Level[1],
                    BarAudioSpec.SteamPack ? 1f : BarAudioSpec.StretchPitchBase + BarAudioSpec.StretchPitchPerSteam * steam);
                SetLazy(p.Roll, BarAudioSpec.SteamRoll, s.Position, p.Weight[2] * p.Level[2], rollPitch);
                SetLazy(p.Deep, Sounds.BarSteamDeep, s.Position, p.Weight[3] * p.Level[3], rollPitch);
            }

            // 放蒸氣（管口下面沒有牛奶）：開始的那一刻放蒸氣的檔；放很久時接上一直在放的聲音
            Dictionary<string, LoopIn> purges = _ins[(int)BarLoop.SteamPurge];
            foreach (KeyValuePair<string, LoopIn> pair in purges)
            {
                LoopIn w = pair.Value;
                Layer sustain = LayerFor(PurgeLayer, pair.Key);
                if (!w.Active)
                {
                    _purgeAt.Remove(pair.Key);
                    _purgePlayed.Remove(pair.Key);
                    Stop(sustain, true);
                    continue;
                }
                if (!_purgeAt.TryGetValue(pair.Key, out float since))
                {
                    since = now;
                    _purgeAt[pair.Key] = now;
                }
                // 持續了一下才算真的在放蒸氣（一幀的不算，見 BarAudioSpec.PurgeConfirmSeconds）
                if (now - since >= BarAudioSpec.PurgeConfirmSeconds && _purgePlayed.Add(pair.Key))
                    Play(Sounds.BarSteamPurge, w.Position, Mathf.Clamp(w.A, 0.35f, 1f));
                Set(sustain, Sounds.BarSteamSpit, now - since >= BarAudioSpec.PurgeSustainAt, w.Position, BarAudioSpec.PurgeSustainLevel * w.A, 1f);
            }
        }

        // ---- 熱水、倒牛奶、搖、攪拌 ----

        void DriveFlows()
        {
            MilkSettings milk = _station.Milk;
            Flow(BarLoop.HotWater, HotWaterLayer, Sounds.BarHotWater, BarAudioSpec.FlowHoldSeconds, milk.hotWaterGPerSecond, BarAudioSpec.HotWaterPitchPerFill);
            Flow(BarLoop.MilkIntoPitcher, MilkBottleLayer, Sounds.BarMilkBottle, BarAudioSpec.FlowHoldSeconds, milk.bottlePourGPerSecond, BarAudioSpec.MilkPitchPerFill);
            Flow(BarLoop.MilkIntoCup, MilkPourLayer, Sounds.BarMilkPour, BarAudioSpec.FlowHoldSeconds, milk.pitcherPourGPerSecond, BarAudioSpec.MilkPitchPerFill);
            // 搖：B 是奶缸裡的牛奶（不是滿度），音高不變
            Flow(BarLoop.PitcherSwirl, SwirlLayer, Sounds.BarPitcherSwirl, BarAudioSpec.MotionHoldSeconds, 1f, 0f);
            foreach (KeyValuePair<string, LoopIn> pair in _ins[(int)BarLoop.Stir])
            {
                LoopIn s = pair.Value;
                bool on = Held(s, BarAudioSpec.MotionHoldSeconds);
                float speed = s.A / BarAudioSpec.StirRefTurns;
                Set(LayerFor(StirLayer, pair.Key), Sounds.BarSpoonStir, on, s.Position, speed,
                    Mathf.Clamp(speed, BarAudioSpec.StirPitchMin, BarAudioSpec.StirPitchMax));
            }
        }

        void Flow(BarLoop loop, string layer, string id, float hold, float refValue, float pitchPerFill)
        {
            foreach (KeyValuePair<string, LoopIn> pair in _ins[(int)loop])
            {
                LoopIn s = pair.Value;
                bool on = Held(s, hold);
                Set(LayerFor(layer, pair.Key), id, on, s.Position, s.A / Mathf.Max(0.01f, refValue), 1f + pitchPerFill * Mathf.Clamp01(s.B));
            }
        }

        // =====================================================================================
        // 聲音服務
        // =====================================================================================

        Layer LayerFor(string layer, string instance)
        {
            if (!_layers.TryGetValue(layer, out Dictionary<string, Layer> byInstance))
            {
                byInstance = new Dictionary<string, Layer>(StringComparer.Ordinal);
                _layers.Add(layer, byInstance);
            }
            if (!byInstance.TryGetValue(instance, out Layer l))
            {
                var anchor = new GameObject("聲音：" + layer + "（" + instance + "）").transform;
                anchor.SetParent(transform, false);
                l = new Layer { Key = Key(layer, instance), Anchor = anchor };
                byInstance.Add(instance, l);
                _allLayers.Add(l);
            }
            return l;
        }

        /// <summary>
        /// 這一層這一幀要不要響、多大聲（還沒乘說話時的壓低）、音高。不要了就很快地停（先把音量設 0 再停：不會拖 0.3 秒）。
        /// handoffFade &gt; 0：接在一個單次的聲音後面開始（短的淡入，見 <see cref="AudioService.StartLoopHandoff"/>）。
        /// </summary>
        void Set(Layer layer, string id, bool on, Vector3 at, float volume, float pitch, float handoffFade = -1f)
        {
            if (!on)
            {
                Stop(layer, true);
                return;
            }
            AudioService audio = Audio;
            layer.Anchor.position = at;
            float v = Mathf.Clamp01(volume) * _duck;
            layer.Pitch = pitch;
            if (v > 0.001f) layer.LastAudible = Time.time;
            // 被別的聲音搶走了、換了版本：重新開始
            if (layer.Playing && (layer.Id != id || !audio.IsLoopPlaying(layer.Key))) layer.Playing = false;
            if (!layer.Playing)
            {
                layer.Id = id;
                // 聲音表裡沒有這個檔（還沒產生）：安靜，不一直要求（請求的記帳才不會被洗掉）
                if (!audio.HasClip(id)) return;
                layer.Playing = handoffFade > 0f
                    ? audio.StartLoopHandoff(layer.Key, id, layer.Anchor, v, pitch, handoffFade)
                    : audio.StartLoop(layer.Key, id, layer.Anchor, v, pitch);
                if (layer.Playing) Note("開始循環", id, v, pitch);
                return;
            }
            audio.SetLoop(layer.Key, v, pitch);
        }

        /// <summary>交叉淡接的一層：音量大於 0 才開；變成 0 之後再過 <see cref="BarAudioSpec.LazyStopSeconds"/> 秒才停（來回變的時候不一直開開關關）。</summary>
        void SetLazy(Layer layer, string id, Vector3 at, float volume, float pitch)
        {
            bool audible = volume * _duck > 0.001f;
            bool on = audible || (layer.Playing && Time.time - layer.LastAudible < BarAudioSpec.LazyStopSeconds);
            Set(layer, id, on, at, volume, pitch);
        }

        void Stop(Layer layer, bool quick)
        {
            if (layer == null || !layer.Playing) return;
            AudioService audio = Audio;
            layer.Playing = false;
            if (audio == null) return;
            if (quick) audio.SetLoop(layer.Key, 0f, layer.Pitch);
            audio.StopLoop(layer.Key);
            Note("停止循環", layer.Id, 0f, layer.Pitch);
        }

        void StopAll()
        {
            foreach (Layer l in _allLayers) Stop(l, true);
        }

        /// <summary>
        /// 播一次、跟著一個新的空物件（在 at）：之後要中途切掉時刪掉那個空物件（聲音服務看到跟著的物件不見了，0.08 秒淡出停掉）。
        /// 上一個還在的話先刪掉。
        /// </summary>
        void PlayFollowing(ref GameObject anchor, string name, string id, Vector3 at, float volume)
        {
            AudioService audio = Audio;
            if (audio == null || string.IsNullOrEmpty(id)) return;
            if (anchor != null) Destroy(anchor);
            anchor = new GameObject(name);
            anchor.transform.SetParent(transform, false);
            anchor.transform.position = at;
            float v = Mathf.Clamp01(volume) * _duck;
            audio.PlayOn(id, anchor.transform, v);
            Note("單次（跟著）", id, v, 1f);
        }

        /// <summary>播一次（3D，在 at）。說話的時候一起壓低。</summary>
        void Play(string id, Vector3 at, float volume = 1f, float pitch = 1f)
        {
            AudioService audio = Audio;
            if (audio == null || string.IsNullOrEmpty(id)) return;
            float v = Mathf.Clamp01(volume) * _duck;
            if (Mathf.Abs(pitch - 1f) > 1e-4f) audio.PlayVariantAt(id, at, 0, 1, v, pitch);
            else audio.PlayAt(id, at, v);
            Note("單次", id, v, pitch);
        }

        void Note(string what, string id, float volume, float pitch)
        {
            if (Transcript == null) return;
            string step = _station != null && _station.Guide != null && _station.Guide.CurrentStep != null ? _station.Guide.CurrentStep.text : "—";
            Transcript.Add($"{Time.time:F2}\t{step}\t{what}\t{id}\t{volume:F2}\t{pitch:F2}");
        }

        // ---- 給測試、除錯看的 ----

        /// <summary>這一層（layer、instance）現在在不在響（這個元件以為的；聲音服務自己的狀態用 <see cref="AudioService.IsLoopPlaying"/> 查）。</summary>
        public bool IsPlaying(string layer, string instance)
        {
            return _layers.TryGetValue(layer, out Dictionary<string, Layer> byInstance) && byInstance.TryGetValue(instance, out Layer l) && l.Playing;
        }

        /// <summary>現在在響的層有幾個。</summary>
        public int PlayingCount
        {
            get
            {
                int n = 0;
                foreach (Layer l in _allLayers)
                    if (l.Playing) n++;
                return n;
            }
        }
    }
}
