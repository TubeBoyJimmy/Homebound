using UnityEngine;
using Homebound.Core;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 熱水出水管（吧台第二輪 B 段；設計 §2.2、§2.4）：兩台各一支（以前只是外觀）。美式的熱水、熱可可攪糊的那一點熱水都從這裡來。
    /// <list type="bullet">
    /// <item>杯子放在出水管下面的滴水盤上（一個放置點，濃縮杯、馬克杯、卡布杯、拿鐵杯都放得下）。</item>
    /// <item>旋鈕是一個 <see cref="HingeControl"/>：VR 轉多少開多少（放手停在那裡）；桌面對準它按住左鍵＝全開，放開就關。</item>
    /// <item>出水量顯示在旁邊那個沖煮頭的克數螢幕上（和萃取同一個螢幕，省一個顯示器）：杯子裡現在有幾公克熱水。</item>
    /// <item>下面沒有杯子時，水流進滴水盤（不算任何東西）。</item>
    /// </list>
    /// </summary>
    public sealed class HotWaterTap : MonoBehaviour
    {
        BarStation _station;
        HingeControl _knob;
        ItemSocket _spot;
        Transform _stream;
        Transform _outlet;
        EspressoGroup _display;
        string _displayName = "熱水出水管";
        bool _wasFlowing;

        public string DisplayName => _displayName;
        public string Machine { get; private set; } = string.Empty;
        public HingeControl Knob => _knob;
        /// <summary>出水管下面放杯子的位置。</summary>
        public ItemSocket Spot => _spot;
        public Cup CupUnder => _spot != null ? _spot.Occupant as Cup : null;
        /// <summary>現在每秒出幾公克熱水。</summary>
        public float FlowGPerSecond { get; private set; }
        /// <summary>流進滴水盤的熱水（下面沒有杯子；公克，累計）。</summary>
        public float WastedG { get; private set; }
        public Vector3 OutletPoint => _outlet != null ? _outlet.position : transform.position;

        public void Setup(BarStation station, string displayName, string machine, HingeControl knob, ItemSocket spot, Transform outlet, Transform stream, EspressoGroup display)
        {
            _station = station;
            _displayName = displayName;
            Machine = machine ?? string.Empty;
            _knob = knob;
            _spot = spot;
            _outlet = outlet;
            _stream = stream;
            _display = display;
            if (_stream != null) _stream.gameObject.SetActive(false);
            if (_knob != null)
            {
                _knob.Grabbed += OnKnobGrabbed;
                _knob.Released += OnKnobReleased;
            }
            if (_spot != null) _spot.Placed += _ => ShowGrams();
        }

        void OnDestroy()
        {
            if (_knob == null) return;
            _knob.Grabbed -= OnKnobGrabbed;
            _knob.Released -= OnKnobReleased;
        }

        // 桌面：按住旋鈕＝全開、放開＝關（VR 照轉的角度，放手停在那裡）
        void OnKnobGrabbed()
        {
            if (!BarGuide.IsVr) _knob.SetAngle(_knob.MaxAngle);
        }

        void OnKnobReleased()
        {
            if (!BarGuide.IsVr) _knob.SetAngle(_knob.MinAngle);
        }

        /// <summary>關掉（重新開店）。</summary>
        public void Close()
        {
            if (_knob != null && !_knob.IsHeld) _knob.SetAngle(_knob.MinAngle);
        }

        void Update()
        {
            if (_station == null || _knob == null) return;
            float dt = Time.deltaTime;
            MilkSettings s = _station.Milk;
            FlowGPerSecond = s.hotWaterGPerSecond * _knob.Value01;
            bool flowing = FlowGPerSecond > 0.01f;
            Cup cup = CupUnder;
            if (flowing && dt > 0f)
            {
                float grams = FlowGPerSecond * dt;
                if (cup != null) cup.AddHotWater(grams);
                else WastedG += grams;
                ShowGrams();
            }
            ShowStream(flowing, cup);
            BarSoundEvents sound = _station.Sound;
            if (flowing && !_wasFlowing) sound.Raise(BarCue.HotWaterOpen, OutletPoint, _displayName, FlowGPerSecond);
            if (!flowing && _wasFlowing) sound.Raise(BarCue.HotWaterClose, OutletPoint, _displayName);
            sound.Level(BarLoop.HotWater, _displayName, OutletPoint, flowing, FlowGPerSecond, cup != null ? cup.FillRatio : 0f);
            _wasFlowing = flowing;
        }

        /// <summary>旁邊那個沖煮頭的克數螢幕：出水管下面那一杯的熱水（萃取中的時候不蓋掉萃取的數字）。</summary>
        void ShowGrams()
        {
            Cup cup = CupUnder;
            if (_display != null && cup != null) _display.ShowHotWater(cup.Ingredients.HotWaterG);
        }

        void ShowStream(bool on, Cup cup)
        {
            if (_stream == null) return;
            if (_stream.gameObject.activeSelf != on) _stream.gameObject.SetActive(on);
            if (!on) return;
            Vector3 top = OutletPoint;
            float bottomY = cup != null ? cup.transform.position.y + cup.Height * Mathf.Max(0.3f, cup.FillRatio) * 0.85f : _spot.transform.position.y;
            _stream.SetPositionAndRotation(top, Quaternion.identity);
            Vector3 scale = _stream.localScale;
            scale.y = Mathf.Max(0.005f, top.y - bottomY);
            _stream.localScale = scale;
        }
    }
}
