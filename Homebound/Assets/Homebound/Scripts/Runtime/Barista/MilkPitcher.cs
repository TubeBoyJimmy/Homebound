using System;
using UnityEngine;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime.Interactables;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 放在原位時可以倒扣的東西（吧台第二輪，使用者 2026-12-10 18:55：「咖啡機上的杯子應該要反著蓋住」）：
    /// 溫杯區的空杯子、橡膠墊上的空奶缸。放置點（<see cref="ItemSocket.InvertsEmpty"/>）照這個決定倒扣還是正放。
    /// </summary>
    public interface IRestsInverted
    {
        /// <summary>現在放回去要不要倒扣（空的才倒扣；裝著東西的照樣正放，不會倒掉）。</summary>
        bool RestsInverted { get; }
        /// <summary>倒扣時原點（底）離放置點多高（＝東西本身的高）。</summary>
        float InvertedHeight { get; }
    }

    /// <summary>
    /// 奶缸（吧台第二輪 B 段；設計 §2.1–§2.6）：不鏽鋼的尖嘴壺，裡面的牛奶是一個 <see cref="MilkSteam"/>（打奶泡的模擬）。原點在壺底中心，壺嘴朝 +Z、握把在 −Z，
    /// 溫度計夾在 +X 那一側的壺口、錶面朝 −Z（掛在蒸氣管下時朝著操作的人）。
    /// <list type="bullet">
    /// <item>牛奶從牛奶瓶倒進來（<see cref="MilkBottle"/>）；倒進杯子時泡照比例跟著出去（<see cref="MilkSteam.Pour"/>）。倒空了下一次從頭開始。</item>
    /// <item>桌面：拿著它對準蒸氣管按 E 掛上去（<see cref="SteamWand"/>）；掛著的時候按住左鍵開蒸氣（滾輪調大小）、滑鼠上下讓奶缸上下（管口變深、變淺），
    /// 鏡頭不轉；再按 E 拿開。沒掛著時：對準杯子按住左鍵倒進去；沒對準杯子時按住左鍵畫圈＝搖、點一下＝在檯面上敲一下。</item>
    /// <item>VR：拿著它把管口放進牛奶裡——管口在液面下多深、離中心多遠都照奶缸和管口的位置算（液面永遠是水平的）；另一隻手開蒸氣。
    /// 拿奶缸的那隻手跟著蒸氣震動，過 60 °C 多一個雙震。手腕畫圈＝搖；往檯面一放一碰＝敲；在杯子上方傾斜＝倒。</item>
    /// <item>溫度計的指針、60 °C 以上「冒熱氣」、液面的高度都畫在外觀上；空的奶缸放回橡膠墊時倒扣。</item>
    /// </list>
    /// 所有的數字都在 <see cref="MilkSettings"/>（<see cref="CoffeeSettings.milk"/>）。
    /// </summary>
    public sealed class MilkPitcher : CarryItem, IHandDriven, IRestsInverted
    {
        BarStation _station;
        Transform _milk;
        Transform _needle;
        Transform _puff;
        Transform _stream;
        MilkSteam _steam;
        SteamWand _docked;
        float _dockDepthMm;
        float _desktopSteam = 1f;
        float _desktopPour = -1f;
        Vector3 _gripLocalPosition;
        Quaternion _gripLocalRotation = Quaternion.identity;
        bool _wasDocked;
        float _pressStart = -1f;
        float _pressMove;
        float _tapAnimUntil = -1f;
        Vector3 _lastFlatVelocity;
        float _lastTap = -10f;
        float _nextPulse;
        float _secondHotPulseAt = -1f;
        bool _hotPulsed;
        HandSide _pulseHand;
        bool _wasPouring;
        bool _wasSwirling;

        /// <summary>這一缸牛奶（空的是 null）。</summary>
        public MilkSteam Steam => _steam;
        public float MilkG => _steam != null ? _steam.MilkG : 0f;
        public bool HasMilk => MilkG > 0.5f;
        public float TempC => _steam != null ? _steam.TempC : Milk.fridgeTempC;
        /// <summary>桌面：掛在哪一支蒸氣管下（沒掛著是 null）。</summary>
        public SteamWand Docked => _docked;
        /// <summary>這一幀管口在奶缸裡的那一支蒸氣管（沒有是 null）、管口在液面下幾公釐、離中心幾成半徑。</summary>
        public SteamWand Under { get; private set; }
        public float DepthMm { get; private set; }
        public float OffCenter { get; private set; }
        /// <summary>這一幀蒸氣有沒有打進牛奶裡（管口在牛奶裡、蒸氣開著）。</summary>
        public bool Steaming { get; private set; }
        /// <summary>最後打這一缸的那一支蒸氣管。</summary>
        public SteamWand LastWand { get; private set; }
        /// <summary>這一缸倒進杯子的牛奶（公克，累計；倒空了、重新開店時歸零）。</summary>
        public float PouredG { get; private set; }
        /// <summary>這一缸牛奶從冰箱倒進來之後有沒有打過（倒空了歸零）。</summary>
        public bool WasSteamed => _steam != null && _steam.Steamed;
        public bool RestsInverted => !HasMilk;
        public float InvertedHeight => BaristaLayout.PitcherHeight;

        public event Action<MilkPitcher> Changed;

        MilkSettings Milk => _station != null ? _station.Milk : FallbackMilk;
        static readonly MilkSettings FallbackMilk = new MilkSettings();

        /// <summary>桌面：掛在蒸氣管下、或按住左鍵搖奶缸的時候鏡頭不轉（滑鼠拿去控制奶缸）。</summary>
        public bool LocksLook => _docked != null || _pressStart >= 0f;
        public float AutoReleaseDistance => 0f;
        public Vector3 GripPoint => transform.position;

        public string PointerHint
        {
            get
            {
                if (_docked != null)
                    return $"按住左鍵：開蒸氣（滾輪調大小：{Mathf.RoundToInt(_desktopSteam * 100f)}%）　滑鼠往上：奶缸往上（管口變深）　往下：變淺　[E] 拿開";
                if (!HasMilk) return string.Empty;
                return "對準杯子按住左鍵：倒進去（滾輪調大小）　沒對準杯子：按住左鍵畫圈＝搖、點一下＝敲一下";
            }
        }

        /// <summary>液面離奶缸底多高（公尺）：牛奶＋泡的體積 ÷ 奶缸的截面積。</summary>
        public float SurfaceHeight
        {
            get
            {
                if (_steam == null) return 0f;
                float r = Milk.pitcherInnerRadiusM;
                return Mathf.Min(BaristaLayout.PitcherHeight, _steam.VolumeMl * 1e-6f / (Mathf.PI * r * r)) + BaristaLayout.PitcherFloorY;
            }
        }

        /// <summary>壺嘴的尖端（倒進杯子時牛奶從這裡出去）。</summary>
        public Vector3 SpoutPoint => transform.TransformPoint(new Vector3(0f, BaristaLayout.PitcherHeight, BaristaLayout.PitcherRadius + 0.012f));

        public void SetupPitcher(BarStation station, Transform milk, Transform needle, Transform puff, Transform stream)
        {
            _station = station;
            _milk = milk;
            _needle = needle;
            _puff = puff;
            _stream = stream;
            if (_stream != null) _stream.gameObject.SetActive(false);
            ShowMilk();
        }

        // ---- 牛奶 ----

        /// <summary>倒進 grams 公克、溫度 tempC 的牛奶（從牛奶瓶）。奶缸滿了（<see cref="MilkSettings.pitcherMl"/>）就倒不進去，回傳倒進去的量。</summary>
        public float AddMilk(float grams, float tempC)
        {
            if (grams <= 0f) return 0f;
            MilkSettings s = Milk;
            float room = s.pitcherMl * s.milkGPerMl - (_steam != null ? _steam.VolumeMl * s.milkGPerMl : 0f);
            grams = Mathf.Min(grams, Mathf.Max(0f, room));
            if (grams <= 0f) return 0f;
            if (_steam == null) _steam = new MilkSteam(s, 0f, tempC);
            _steam.AddMilk(grams, tempC);
            ShowMilk();
            Changed?.Invoke(this);
            // 倒扣在橡膠墊上的空奶缸：倒牛奶時先翻正
            if (Socket != null) Socket.Repose(this);
            return grams;
        }

        /// <summary>倒 grams 公克進杯子（泡照比例跟著出去）。回傳倒了多少。</summary>
        public float PourInto(Cup cup, float grams)
        {
            if (cup == null || _steam == null || grams <= 0f) return 0f;
            MilkPour pour = _steam.Pour(grams);
            if (pour.MilkG <= 0f) return 0f;
            cup.AddMilk(pour);
            PouredG += pour.MilkG;
            if (_steam.MilkG <= 1e-3f) _steam = null;
            ShowMilk();
            Changed?.Invoke(this);
            return pour.MilkG;
        }

        /// <summary>倒空（重新開店、洗好）。</summary>
        public void Empty()
        {
            _steam = null;
            PouredG = 0f;
            LastWand = null;
            ShowMilk();
            Changed?.Invoke(this);
            if (Socket != null) Socket.Repose(this);
        }

        public void Tap()
        {
            if (_steam == null) return;
            _steam.Tap();
            _tapAnimUntil = Time.time + 0.12f;
            if (_station != null) _station.Sound.Raise(BarCue.PitcherTap, transform.position, InteractableName, MilkG);
            Changed?.Invoke(this);
        }

        public void Swirl(float dt, float strength01)
        {
            if (_steam == null) return;
            _steam.Swirl(dt, strength01);
            if (_station != null) _station.Sound.Level(BarLoop.PitcherSwirl, InteractableName, transform.position, true, strength01, MilkG);
            _wasSwirling = true;
        }

        // ---- 掛上蒸氣管（桌面） ----

        /// <summary>桌面：掛到這一支蒸氣管下（管口在液面下 <see cref="MilkSettings.dockStartDepthMm"/>、自動擺在最好的偏心）。</summary>
        internal void Dock(SteamWand wand)
        {
            if (wand == null) return;
            _docked = wand;
            _dockDepthMm = Milk.dockStartDepthMm;
            wand.SetDesktopSteam(0f);
            LastWand = wand;
            Changed?.Invoke(this);
        }

        /// <summary>桌面：從蒸氣管拿開（蒸氣跟著關掉）。</summary>
        internal void Undock()
        {
            if (_docked == null) return;
            _docked.SetDesktopSteam(-1f);
            _docked = null;
            Changed?.Invoke(this);
        }

        // ---- 拿、放 ----

        public override void AttachTo(Transform anchor)
        {
            base.AttachTo(anchor);
            _gripLocalPosition = transform.localPosition;
            _gripLocalRotation = transform.localRotation;
        }

        public override void OnReleased(HandSide hand)
        {
            Undock();
            _pressStart = -1f;
            ShowStream(false, Vector3.zero);
            base.OnReleased(hand);
        }

        public override void Detach()
        {
            Undock();
            base.Detach();
        }

        // ---- 每一幀 ----

        protected override void Update()
        {
            base.Update();
            if (_station == null) return;
            float dt = Time.deltaTime;
            MilkSettings s = Milk;
            Under = null;
            Steaming = false;
            float depth = 0f, off = 0f;
            SteamWand wand = null;
            if (_docked != null)
            {
                wand = _docked;
                depth = _dockDepthMm;
                off = s.dockOffCenter;
            }
            else if (IsHeld)
            {
                wand = FindWandInside(out depth, out off);
            }
            if (wand != null)
            {
                Under = wand;
                DepthMm = depth;
                OffCenter = off;
            }
            if (dt > 0f && _steam != null && _steam.MilkG > 0f)
            {
                float steam = wand != null ? wand.Steam01 : 0f;
                SteamZone zone = wand != null ? MilkSteam.ZoneAt(s, steam, depth) : SteamZone.Off;
                if (wand != null && zone != SteamZone.Off && zone != SteamZone.Air)
                {
                    _steam.Step(dt, steam, depth, off);
                    Steaming = true;
                    LastWand = wand;
                    wand.NotifySteamedMilk(this);
                }
                else
                {
                    _steam.Rest(dt);
                }
            }
            if (!_wasSwirling && _station != null) _station.Sound.Level(BarLoop.PitcherSwirl, InteractableName, transform.position, false);
            _wasSwirling = false;
            if (_secondHotPulseAt > 0f && Time.time >= _secondHotPulseAt)
            {
                _secondHotPulseAt = -1f;
                _station.Pulse(_pulseHand, s.hapticHotPulse);
            }
            SteamSound(wand);
            ShowMilk();
        }

        void LateUpdate()
        {
            if (_docked != null && IsHeld)
            {
                // 掛在蒸氣管下：位置由管口決定（管口離中心幾成半徑、往操作的人那一側），奶缸直立、壺嘴朝機器
                Transform bench = _station.transform;
                Vector3 toward = Vector3.ProjectOnPlane(-bench.forward, Vector3.up).normalized;
                Vector3 axis = _docked.TipPoint + toward * (Milk.dockOffCenter * Milk.pitcherInnerRadiusM);
                // 桌面掛著時管口的深度是「離液面多深」：牛奶發起來液面往上，奶缸跟著往下一點（像真的吧台手跟著液面走）
                float bottom = _docked.TipPoint.y + _dockDepthMm * 0.001f - SurfaceHeight;
                transform.SetPositionAndRotation(new Vector3(axis.x, bottom, axis.z), bench.rotation);
                _wasDocked = true;
                return;
            }
            if (_wasDocked && IsHeld)
            {
                transform.localPosition = _gripLocalPosition;
                transform.localRotation = _gripLocalRotation;
            }
            _wasDocked = false;
            if (IsHeld && _tapAnimUntil > Time.time)
                transform.localPosition = _gripLocalPosition + Vector3.down * 0.02f;
            else if (IsHeld && _tapAnimUntil > 0f)
            {
                transform.localPosition = _gripLocalPosition;
                _tapAnimUntil = -1f;
            }
        }

        /// <summary>VR：哪一支蒸氣管的管口伸進了奶缸（在壺口的範圍裡、壺底和壺口之間）；管口在液面下幾公釐、離中心幾成半徑。</summary>
        SteamWand FindWandInside(out float depthMm, out float offCenter)
        {
            depthMm = 0f;
            offCenter = 0f;
            MilkSettings s = Milk;
            if (Vector3.Angle(transform.up, Vector3.up) >= s.pitcherPourStartTilt) return null;
            float r = s.pitcherInnerRadiusM;
            SteamWand best = null;
            float bestRadius = float.MaxValue;
            foreach (SteamWand wand in _station.SteamWands)
            {
                if (wand == null) continue;
                Vector3 local = transform.InverseTransformPoint(wand.TipPoint);
                float radial = new Vector2(local.x, local.z).magnitude;
                if (radial > r * s.wandInsideRadius01 || local.y < BaristaLayout.PitcherFloorY || local.y > BaristaLayout.PitcherHeight + 0.01f) continue;
                if (radial >= bestRadius) continue;
                best = wand;
                bestRadius = radial;
                depthMm = (SurfaceHeight - local.y) * 1000f;
                offCenter = Mathf.Clamp01(radial / r);
            }
            return best;
        }

        // ---- 桌面 ----

        public void DriveByPointer(in PointerDrive pointer)
        {
            if (_station == null) return;
            MilkSettings s = Milk;
            if (_docked != null)
            {
                if (Mathf.Abs(pointer.Scroll) > 1e-3f) _desktopSteam = Mathf.Clamp(_desktopSteam + pointer.Scroll * s.desktopSteamScrollStep, 0.1f, 1f);
                _docked.SetDesktopSteam(pointer.Use ? _desktopSteam : 0f);
                // 滑鼠往上＝奶缸往上＝管口變深；往下＝變淺。「簡單」：滑鼠不動的時候，進氣夠久了就自己慢慢沉到捲入的深度
                if (Mathf.Abs(pointer.Delta.y) > 1e-4f) _dockDepthMm += pointer.Delta.y * s.desktopDepthMmPerDegree;
                else if (s.desktopEasySteam && pointer.Use && _steam != null && _steam.StretchSeconds >= s.easyStretchSeconds)
                    _dockDepthMm = Mathf.MoveTowards(_dockDepthMm, s.easyRollDepthMm, s.easySinkMmPerSecond * pointer.DeltaTime);
                _dockDepthMm = Mathf.Clamp(_dockDepthMm, s.desktopDepthMinMm, s.desktopDepthMaxMm);
                return;
            }
            if (_desktopPour < 0f) _desktopPour = s.pitcherPourGPerSecond;
            if (Mathf.Abs(pointer.Scroll) > 1e-3f)
                _desktopPour = Mathf.Clamp(_desktopPour + pointer.Scroll * 2f, s.pitcherPourMinGPerSecond, s.pitcherPourMaxGPerSecond);
            if (pointer.Aimed is Cup cup && !cup.IsHeld && !cup.IsUpsideDown && HasMilk)
            {
                _pressStart = -1f;
                if (pointer.Use)
                {
                    float poured = PourInto(cup, _desktopPour * pointer.DeltaTime);
                    ShowStream(poured > 0f, cup.transform.position + Vector3.up * cup.Height);
                    PourSound(poured > 0f, cup, pointer.DeltaTime > 0f ? poured / pointer.DeltaTime : 0f);
                }
                else
                {
                    ShowStream(false, Vector3.zero);
                    PourSound(false, cup, 0f);
                }
                return;
            }
            ShowStream(false, Vector3.zero);
            PourSound(false, null, 0f);
            if (pointer.UseDown)
            {
                _pressStart = Time.time;
                _pressMove = 0f;
            }
            if (pointer.Use && _pressStart >= 0f && pointer.DeltaTime > 0f)
            {
                _pressMove += pointer.Delta.magnitude;
                float k = Mathf.Clamp01(pointer.Delta.magnitude / pointer.DeltaTime / s.desktopSwirlFullDegreesPerSecond);
                if (k > 0.05f) Swirl(pointer.DeltaTime, k);
            }
            if (pointer.UseUp && _pressStart >= 0f)
            {
                if (Time.time - _pressStart <= s.desktopTapClickSeconds && _pressMove < 3f) Tap();
                _pressStart = -1f;
            }
        }

        // ---- VR ----

        public void DriveByHand(HandSide hand, Vector3 position, Quaternion rotation, float deltaTime)
        {
            if (_station == null || deltaTime <= 0f) return;
            MilkSettings s = Milk;
            _pulseHand = hand;

            // 打奶泡時：蒸氣越大震動越強；過「燙」的溫度多一個雙震（只震一次，涼下來再熱才會再震）
            if (Steaming && Under != null)
            {
                if (Time.time >= _nextPulse)
                {
                    _nextPulse = Time.time + s.hapticSteamInterval;
                    _station.Pulse(hand, s.hapticSteamMax * Under.Steam01);
                }
                if (!_hotPulsed && TempC >= s.hapticHotC)
                {
                    _hotPulsed = true;
                    _station.Pulse(hand, s.hapticHotPulse);
                    _secondHotPulseAt = Time.time + 0.12f;
                }
            }
            if (TempC < s.hapticHotC - 5f) _hotPulsed = false;

            // 倒進杯子：在杯子上方傾斜
            float tilt = Vector3.Angle(transform.up, Vector3.up);
            bool poured = false;
            if (HasMilk && tilt >= s.pitcherPourStartTilt)
            {
                Vector3 lip = SpoutPoint;
                Cup cup = FindCupBelow(lip);
                if (cup != null)
                {
                    float rate = s.pitcherPourMaxGPerSecond * Mathf.InverseLerp(s.pitcherPourStartTilt, s.pitcherPourFullTilt, tilt);
                    float g = PourInto(cup, rate * deltaTime);
                    poured = g > 0f;
                    PourSound(poured, cup, g / deltaTime);
                    // VR 也看得到牛奶柱（和桌面同一個外觀：杯口上方直直往下）
                    ShowStream(poured, cup.transform.position + Vector3.up * cup.Height);
                }
            }
            if (!poured)
            {
                PourSound(false, null, 0f);
                ShowStream(false, Vector3.zero);
            }

            // 搖：手腕畫圈（水平的速度夠、方向一直在轉）
            Vector3 v = Velocity;
            var flat = new Vector3(v.x, 0f, v.z);
            if (!Steaming && Under == null && HasMilk && flat.magnitude > s.swirlMinSpeed && _lastFlatVelocity.sqrMagnitude > 1e-6f)
            {
                float turn = Vector3.Angle(_lastFlatVelocity, flat) / deltaTime;
                if (turn > s.swirlMinTurnDegreesPerSecond) Swirl(deltaTime, Mathf.Clamp01(flat.magnitude / s.swirlFullSpeed));
            }
            _lastFlatVelocity = flat;

            // 敲：奶缸底往下碰到檯面
            float barY = _station.transform.InverseTransformPoint(transform.position).y;
            if (HasMilk && tilt < 30f && barY <= s.tapHeight && v.y < -s.tapSpeed && Time.time - _lastTap > 0.35f)
            {
                _lastTap = Time.time;
                Tap();
                _station.Pulse(hand, _station.Feel.hapticClick);
            }
        }

        /// <summary>壺嘴下面的杯子（放著的、不在手上的）。</summary>
        Cup FindCupBelow(Vector3 lip)
        {
            foreach (Cup cup in _station.Cups)
            {
                if (cup == null || cup.IsHeld || cup.IsUpsideDown) continue;
                Vector3 mouth = cup.transform.position + cup.transform.up * cup.Height;
                float sideways = Vector2.Distance(new Vector2(lip.x, lip.z), new Vector2(mouth.x, mouth.z));
                if (sideways > Mathf.Max(0.05f, cup.MouthRadius) || lip.y < mouth.y - 0.02f || lip.y > mouth.y + 0.25f) continue;
                return cup;
            }
            return null;
        }

        // ---- 外觀、聲音 ----

        void ShowMilk()
        {
            MilkSettings s = Milk;
            if (_milk != null)
            {
                float h = _steam != null ? SurfaceHeight - BaristaLayout.PitcherFloorY : 0f;
                bool show = h > 0.001f;
                if (_milk.gameObject.activeSelf != show) _milk.gameObject.SetActive(show);
                Vector3 scale = _milk.localScale;
                scale.y = Mathf.Max(0.001f, h);
                _milk.localScale = scale;
            }
            if (_needle != null)
            {
                float t = Mathf.InverseLerp(s.thermometerMinC, s.thermometerMaxC, _steam != null ? _steam.TempC : s.roomTempC);
                _needle.localRotation = Quaternion.AngleAxis(-s.thermometerSweepDegrees / 2f + t * s.thermometerSweepDegrees, Vector3.back);
            }
            if (_puff != null)
            {
                bool hot = _steam != null && _steam.MilkG > 0f && _steam.TempC >= s.steamPuffAboveC;
                if (_puff.gameObject.activeSelf != hot) _puff.gameObject.SetActive(hot);
                if (hot) _puff.localRotation = Quaternion.Euler(0f, Time.time * 25f, 0f);
            }
        }

        void ShowStream(bool on, Vector3 cupMouth)
        {
            if (_stream == null) return;
            if (_stream.gameObject.activeSelf != on) _stream.gameObject.SetActive(on);
            if (!on) return;
            // 桌面：奶缸拿在畫面右下角，牛奶柱畫在杯口的上方（看得到倒在哪裡）；永遠直直往下，不跟著奶缸轉
            const float height = 0.10f;
            _stream.SetPositionAndRotation(cupMouth + Vector3.up * height, Quaternion.identity);
            Vector3 scale = _stream.localScale;
            scale.y = height;
            _stream.localScale = scale;
        }

        void PourSound(bool pouring, Cup cup, float gPerSecond)
        {
            if (_station == null) return;
            if (pouring && !_wasPouring) _station.Sound.Raise(BarCue.MilkIntoCupStart, cup.transform.position, cup.InteractableName, gPerSecond);
            _station.Sound.Level(BarLoop.MilkIntoCup, InteractableName, cup != null ? cup.transform.position : transform.position, pouring, gPerSecond,
                cup != null ? cup.FillRatio : 0f);
            _wasPouring = pouring;
        }

        void SteamSound(SteamWand wand)
        {
            BarSoundEvents sound = _station.Sound;
            bool active = Steaming && _steam != null;
            float intensity = 0f;
            if (active)
            {
                switch (_steam.Zone)
                {
                    case SteamZone.Stretch: intensity = Time.deltaTime > 0f ? _steam.LastAirMl / Time.deltaTime : 0f; break;
                    case SteamZone.Roll: intensity = _steam.Spin; break;
                    default: intensity = _steam.LastSteam; break;
                }
            }
            sound.Level(BarLoop.MilkSteam, InteractableName, transform.position + Vector3.up * SurfaceHeight, active,
                active ? _steam.LastSteam : 0f, active ? (float)_steam.Zone : 0f, intensity);
            sound.Level(BarLoop.MilkHeat, InteractableName, transform.position, active, active ? _steam.HeatPitch01 : 0f, active ? _steam.TempC : 0f);
        }

        // ---- 桌面：準心旁邊的小刻度（液面上／進氣／捲入），沒有字 ----

        void OnGUI()
        {
            if (_docked == null || !IsHeld || BarGuide.IsVr) return;
            MilkSettings s = Milk;
            Vector2 screen = UiScale.Apply();
            float x = screen.x / 2f + 46f, top = screen.y / 2f - 60f;
            const float w = 10f, h = 120f;
            float min = s.desktopDepthMinMm, max = s.desktopDepthMaxMm;
            float Y(float mm) => top + h * Mathf.InverseLerp(min, max, mm);
            Fill(new Rect(x, top, w, Y(0f) - top), new Color(0.55f, 0.55f, 0.58f, 0.75f));
            Fill(new Rect(x, Y(0f), w, Y(s.stretchMaxMm) - Y(0f)), new Color(1f, 0.82f, 0.35f, 0.85f));
            Fill(new Rect(x, Y(s.stretchMaxMm), w, Y(s.rollMaxMm) - Y(s.stretchMaxMm)), new Color(0.45f, 0.7f, 1f, 0.85f));
            Fill(new Rect(x, Y(s.rollMaxMm), w, top + h - Y(s.rollMaxMm)), new Color(0.25f, 0.32f, 0.45f, 0.85f));
            float mark = Y(Mathf.Clamp(DepthMm, min, max));
            Fill(new Rect(x - 5f, mark - 1.5f, w + 10f, 3f), Color.white);
        }

        static void Fill(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
