using UnityEngine;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 定量磨豆機（義式用，E80S GbW；DESIGN.md §5 M5 第五批）：把沖煮把手放上把手架，它自己磨到設定的克數就停。
    /// 還沒磨完就把把手拿走，粉就不夠。把手裡已經有壓過的粉或用過的粉餅時，把手架不收（先敲掉）。
    /// </summary>
    public sealed class GrinderByWeight : MonoBehaviour
    {
        BarStation _station;
        SegmentDisplay _display;
        bool _wasGrinding;

        public ItemSocket Fork { get; private set; }
        public bool Grinding { get; private set; }

        public void Setup(BarStation station, ItemSocket fork, SegmentDisplay display)
        {
            _station = station;
            Fork = fork;
            _display = display;
            Fork.Owner = this;
            Fork.Gate = item =>
            {
                if (!(item is Portafilter p)) return null;
                if (p.Spent) return "把手裡還有用過的粉餅，先敲掉";
                return null;
            };
            if (_display != null) _display.Show(0f, 1);
        }

        void Update()
        {
            if (_station == null) return;
            var p = Fork.Occupant as Portafilter;
            float target = _station.Coffee.espressoDoseG;
            // 壓過的粉不再加（再磨會把壓好的粉蓋住）
            Grinding = p != null && !p.Spent && !p.Tamped && p.DoseG < target - 1e-3f;
            if (Grinding) p.AddGrounds(Mathf.Min(target - p.DoseG, _station.Feel.grinderGramsPerSecond * Time.deltaTime));
            if (_display != null) _display.Show(p != null ? p.DoseG : 0f, 1);
            // 聲音的時刻（第八批 bar1）：開始磨、停、磨的時候的粉量
            Vector3 at = Fork.transform.position;
            if (Grinding && !_wasGrinding) _station.Sound.Raise(BarCue.E80sGrindStart, at, "E80S", target);
            if (!Grinding && _wasGrinding) _station.Sound.Raise(BarCue.E80sGrindStop, at, "E80S", p != null ? p.DoseG : 0f);
            _station.Sound.Level(BarLoop.E80sMotor, "E80S", at, Grinding, p != null ? p.DoseG : 0f, target, _station.Feel.grinderGramsPerSecond);
            _wasGrinding = Grinding;
        }
    }
}
