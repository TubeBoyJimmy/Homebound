using UnityEngine;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime.Interactables;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 細口壺（DESIGN.md §5 M5 第五批）：拿著它往濾杯注水。原點在壺底中心，壺嘴朝自己的 +Z。
    /// <list type="bullet">
    /// <item>VR：手腕往前傾（壺嘴往下）就出水，傾得越多水越大；水從壺嘴直直落下，落在哪裡就注在哪裡——在濾杯上方畫圈。</item>
    /// <item>桌面：拿著它，按住左鍵出水（滾輪調水量）；水落在準心對到的地方，移動滑鼠畫圈。</item>
    /// </list>
    /// 壺裡的水用不完（不用加水）。注到濾杯以外的地方就是灑了。
    /// </summary>
    public sealed class Kettle : CarryItem, IHandDriven
    {
        BarStation _station;
        Transform _spout;
        Transform _stream;
        float _desktopFlow = 5f;
        bool _wasPouring;

        /// <summary>現在的水量（每秒公克）。</summary>
        public float FlowGPerSecond { get; private set; }
        /// <summary>
        /// 這一幀的水有沒有落在濾杯的範圍裡：落在杯口外面一圈（濾杯的外壁、手沖架上）也算，那些水這一壺記成灑了；
        /// 完全沒對到濾杯是 false，水記在 <see cref="WastedG"/>。
        /// </summary>
        public bool OnTarget { get; private set; }
        /// <summary>沒注進濾杯的水（公克，累計）。</summary>
        public float WastedG { get; private set; }
        public Vector3 SpoutTip => _spout != null ? _spout.position : transform.position;

        public bool LocksLook => false;
        public float AutoReleaseDistance => 0f;
        public Vector3 GripPoint => transform.position;
        public string PointerHint => $"對準濾杯按住左鍵注水（滾輪調水量：{_desktopFlow:0} g/s）";

        /// <summary>spout 是壺嘴的出水口；stream 是水柱的外觀（頂端在出水口、往下長；可以是 null）。</summary>
        public void SetupKettle(BarStation station, Transform spout, Transform stream)
        {
            _station = station;
            _spout = spout;
            _stream = stream;
            ShowStream(false, Vector3.zero, 0f);
        }

        public override void OnReleased(HandSide hand)
        {
            FlowGPerSecond = 0f;
            OnTarget = false;
            ShowStream(false, Vector3.zero, 0f);
            Sound(false, SpoutTip, 0f);
            base.OnReleased(hand);
        }

        /// <summary>
        /// 聲音的時刻（第八批 bar1）：開始出水、停水；出水的時候每一幀交出水量、落差（壺嘴到粉床）、是不是悶蒸
        /// （這一壺注的水還不到粉的 2.5 倍、還沒悶蒸過）。水落在哪裡都有聲音，所以沒對到濾杯也照樣交出來。
        /// </summary>
        void Sound(bool pouring, Vector3 landing, float drop)
        {
            if (_station == null) return;
            BarSoundEvents sound = _station.Sound;
            if (pouring && !_wasPouring) sound.Raise(BarCue.PourStart, landing, "細口壺", FlowGPerSecond);
            if (!pouring && _wasPouring) sound.Raise(BarCue.PourStop, landing, "細口壺");
            float bloom = 0f;
            PourOverStation station = _station.PourOver;
            if (station != null && station.GroundsG > 0.5f)
            {
                PourOverBrew brew = station.Brew;
                bloom = brew == null || (!brew.Bloomed && brew.PouredG < 2.5f * station.GroundsG) ? 1f : 0f;
            }
            sound.Level(BarLoop.KettlePour, "細口壺", landing, pouring, FlowGPerSecond, drop, bloom);
            _wasPouring = pouring;
        }

        public void DriveByHand(HandSide hand, Vector3 position, Quaternion rotation, float deltaTime)
        {
            if (_station == null) return;
            BaristaFeel feel = _station.Feel;
            // 壺嘴往下傾幾度（水平是 0）
            float pitch = -Mathf.Asin(Mathf.Clamp(transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
            FlowGPerSecond = feel.kettleMaxFlow * Mathf.InverseLerp(feel.kettleStartTilt, feel.kettleFullTilt, pitch);
            Deliver(SpoutTip, deltaTime, straightDown: true);
        }

        public void DriveByPointer(in PointerDrive pointer)
        {
            if (_station == null) return;
            BaristaFeel feel = _station.Feel;
            if (Mathf.Abs(pointer.Scroll) > 1e-3f)
                _desktopFlow = Mathf.Clamp(_desktopFlow + pointer.Scroll, feel.kettleMinDesktopFlow, feel.kettleMaxFlow);
            FlowGPerSecond = pointer.Use ? _desktopFlow : 0f;
            if (FlowGPerSecond <= 0f || !pointer.HasAimPoint)
            {
                // 沒有對到東西：水灑掉了
                if (FlowGPerSecond > 0f) WastedG += FlowGPerSecond * pointer.DeltaTime;
                OnTarget = false;
                ShowStream(false, Vector3.zero, 0f);
                Sound(FlowGPerSecond > 0f, SpoutTip, DesktopStreamHeight);
                return;
            }
            Deliver(pointer.AimPoint, pointer.DeltaTime, straightDown: false);
        }

        /// <summary>這一幀的水：from 是水柱的起點（VR 是壺嘴，往下找落點）或落點本身（桌面是準心對到的位置）。</summary>
        void Deliver(Vector3 from, float deltaTime, bool straightDown)
        {
            float grams = FlowGPerSecond * deltaTime;
            if (grams <= 0f)
            {
                OnTarget = false;
                ShowStream(false, Vector3.zero, 0f);
                Sound(false, from, 0f);
                return;
            }
            PourOverStation station = _station.PourOver;
            Vector3 landing = from;
            bool hit = false;
            if (station != null)
            {
                if (straightDown)
                {
                    // 壺嘴在濾杯上方，或在杯口外面一圈（水落在濾杯的外壁、手沖架上）：水落在粉床的高度，
                    // 落在哪裡由 Pour 判斷——杯口裡面是注進去、杯口外面是灑了，和桌面同一套規則
                    if (station.IsOverDripper(from, PourOverStation.SpillReach))
                    {
                        landing = new Vector3(from.x, station.DripperCentre.y, from.z);
                        hit = station.Pour(landing, grams);
                    }
                }
                else
                {
                    hit = station.Pour(landing, grams);
                }
            }
            OnTarget = hit;
            if (!hit) WastedG += grams;
            if (straightDown)
            {
                // VR：水柱從壺嘴直直落下；沒落在濾杯裡就畫 25 公分
                float drop = hit ? Mathf.Max(0.02f, SpoutTip.y - landing.y) : 0.25f;
                ShowStream(true, SpoutTip, drop);
                Sound(true, hit ? landing : SpoutTip + Vector3.down * drop, drop);
            }
            else
            {
                // 桌面：壺拿在畫面右下角，水柱畫在準心對到的地方的上方（看得到水落在哪裡）
                ShowStream(true, landing + Vector3.up * DesktopStreamHeight, DesktopStreamHeight);
                Sound(true, landing, DesktopStreamHeight);
            }
        }

        const float DesktopStreamHeight = 0.14f;

        /// <summary>水柱：頂端在 top、往下 length 公尺。永遠直直往下（不跟著壺轉）。</summary>
        void ShowStream(bool on, Vector3 top, float length)
        {
            if (_stream == null) return;
            if (_stream.gameObject.activeSelf != on) _stream.gameObject.SetActive(on);
            if (!on) return;
            _stream.position = top;
            _stream.rotation = Quaternion.identity;
            Vector3 scale = _stream.localScale;
            scale.y = length;
            _stream.localScale = scale;
        }
    }
}
