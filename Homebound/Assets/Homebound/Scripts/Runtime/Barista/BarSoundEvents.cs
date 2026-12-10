using System;
using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 吧台「這裡該出聲」的單次時刻（第八批 bar1，使用者第 9 點的準備）。名稱照「器材＋動作」排，之後的段落往後加
    /// （例如 <c>SteamOpen</c>、<c>MilkPour</c>、<c>FridgeOpen</c>…），現有的數值不要改（測試和接聲音的人照名稱找）。
    /// 每一個帶的數字（<see cref="BarCueEvent.Value"/>）寫在各自的說明裡；表格在 tools-bar1/results/sound-events.md。
    /// </summary>
    public enum BarCue
    {
        // ---- EK43 ----
        /// <summary>按下開關、馬達開始轉（開機的那一聲）。</summary>
        Ek43SwitchOn,
        /// <summary>按下開關把它關掉（手動關）。</summary>
        Ek43SwitchOff,
        /// <summary>開著、豆倉有豆子：開始磨（豆子把轉速拖慢）。Value＝豆倉裡的豆子（g）。</summary>
        Ek43GrindStart,
        /// <summary>開著、豆倉剛磨空（最後幾顆）：之後是空轉。</summary>
        Ek43LastBeans,
        /// <summary>馬達停了（手動關或空轉後自己關）。</summary>
        Ek43Stop,
        /// <summary>豆子倒進豆倉（一次倒的開頭；VR 是慢慢倒，0.3 秒內的連續倒入只算一次）。Value＝這一次倒進去的克數（開頭那一幀）。</summary>
        BeansIntoHopper,
        /// <summary>接粉杯夾上出粉口（夾片彈回去的那一聲）。</summary>
        CatchCupClamp,
        /// <summary>接粉杯從出粉口拿下來。</summary>
        CatchCupUnclamp,

        // ---- E80S ----
        /// <summary>定量磨豆機開始磨（把手放上把手架）。Value＝目標的粉量（g）。</summary>
        E80sGrindStart,
        /// <summary>定量磨豆機停了（磨到量或把手被拿走）。Value＝把手裡的粉量（g）。</summary>
        E80sGrindStop,

        // ---- 手沖 ----
        /// <summary>從一疊濾紙拿起一張。</summary>
        FilterTake,
        /// <summary>沿著接縫折濾紙。</summary>
        FilterFold,
        /// <summary>濾紙放進濾杯。</summary>
        FilterPlace,
        /// <summary>用過的濾紙從濾杯拿起來（濕的、帶著粉）。</summary>
        FilterLift,
        /// <summary>濾紙丟進濾紙桶。Value＝1 是用過的（帶著粉），0 是乾淨的。</summary>
        FilterToss,
        /// <summary>接粉杯的粉倒進濾杯（一次倒的開頭）。Value＝這一次倒的克數（開頭那一幀）。</summary>
        GroundsIntoDripper,
        /// <summary>細口壺開始出水（水量從 0 變成大於 0，而且落在濾杯的範圍裡）。Value＝水量（g/s）。</summary>
        PourStart,
        /// <summary>細口壺停水。</summary>
        PourStop,

        // ---- 義式 ----
        /// <summary>沖煮頭的壓力從 0 變成大於 0（Strada 撥桿撥開、Leva 拉到底水進來）。Value＝壓力（bar）。</summary>
        ValveOpen,
        /// <summary>沖煮頭的壓力回到 0（Strada 撥回；Leva 彈簧走完）。</summary>
        ValveClose,
        /// <summary>這一份粉開始萃取（壓力來了、把手鎖著、有粉）。</summary>
        ShotStart,
        /// <summary>這一次萃取結束（撥回、滴完）。Value＝杯子裡的克數。</summary>
        ShotFinished,
        /// <summary>沖煮把手轉到鎖緊。</summary>
        PortafilterLock,
        /// <summary>沖煮把手從沖煮頭卸下來。</summary>
        PortafilterUnlock,
        /// <summary>填壓（第一次壓下去的那一刻；再壓一次不再發）。Value＝力道（0–1）。</summary>
        Tamp,
        /// <summary>把手在敲渣桶的橫桿上敲（粉餅掉進去）。Value＝1 是用過的濕粉餅、0 是沒用過的粉。</summary>
        Knock,
        /// <summary>用乾毛巾擦粉碗。</summary>
        TowelWipe,
        /// <summary>Leva：拉霸離開頂端、開始往下拉。</summary>
        LevaPullStart,
        /// <summary>Leva：拉到底（預浸開始，水進來）。</summary>
        LevaCocked,
        /// <summary>Leva：放手，彈簧開始把拉霸帶回去。</summary>
        LevaReleased,
        /// <summary>Leva：拉霸回到頂端（彈簧走完）。</summary>
        LevaTop,

        // ---- 放下、出杯 ----
        /// <summary>
        /// 工具或杯子放到一個放置點上（滴水盤、檯面上的原位、溫杯區、出杯的位置…）。Key＝放下的東西（<see cref="ItemKind"/> 的名稱），
        /// Value＝放在哪一種地方（<see cref="BarSurface"/> 的數值）。
        /// </summary>
        ItemPlaced,
        /// <summary>一杯放到出杯的位置（出杯的鈴可以接這裡）。Value＝1 是有做好的結果、0 是空杯或還沒好。</summary>
        Served,
    }

    /// <summary>放置點是哪一種地方（<see cref="BarCue.ItemPlaced"/> 帶的數字；聲音照這個挑：瓷杯碰滴水盤、碰檯面、碰溫杯區不一樣）。</summary>
    public enum BarSurface
    {
        Counter = 0,
        DripTray = 1,
        CupWarmer = 2,
        Serving = 3,
        GrinderFork = 4,
        TampMat = 5,
        GroupHead = 6,
        Ek43Clamp = 7,
        Dripper = 8,
        Bin = 9,
        Scale = 10,
    }

    /// <summary>
    /// 會持續的聲音的連續數字（每一幀在動的時候發一次，停的那一幀再發一次 <see cref="BarLoopEvent.Active"/> = false）。
    /// A、B、C 三個數字的意思見每一個值的說明。之後的段落往後加（蒸氣、牛奶…）。
    /// </summary>
    public enum BarLoop
    {
        /// <summary>EK43 的馬達：A＝狀態（0 空轉、1 正在磨）、B＝豆倉裡剩幾克、C＝這一幀的磨豆速度（g/s）。</summary>
        Ek43Motor,
        /// <summary>E80S 正在磨：A＝把手裡的粉（g）、B＝目標（g）、C＝磨豆速度（g/s）。</summary>
        E80sMotor,
        /// <summary>細口壺的水：A＝水量（g/s）、B＝落差（壺嘴到粉床，公尺；桌面固定 0.14）、C＝1 是悶蒸（這一壺注的水還不到粉的兩倍、第一段）。</summary>
        KettlePour,
        /// <summary>咖啡滴進下壺：A＝這一幀的流量（g/s）、B＝下壺的滿度（0–1）。</summary>
        ServerInflow,
        /// <summary>沖煮頭的壓力和水：A＝壓力（bar）、B＝粉餅流出來的流速（g/s；只是出水時是出水的量）、C＝1 是只是出水（沒裝把手、用過的粉餅）。Key＝沖煮頭。</summary>
        GroupPressure,
        /// <summary>咖啡流進杯子：A＝流量（g/s）、B＝杯子的滿度（0–1）。Key＝沖煮頭。</summary>
        CupStream,
        /// <summary>Leva 的拉霸：A＝角度的比例（0 頂、1 底）、B＝壓力（bar）、C＝狀態（0 停著、1 拉到底在預浸、2 彈簧在帶回去）。Key＝沖煮頭。</summary>
        LevaLever,
    }

    /// <summary>一次單次的時刻。</summary>
    public struct BarCueEvent
    {
        public BarCue Cue;
        /// <summary>聲音該出在哪裡（世界座標）。</summary>
        public Vector3 Position;
        /// <summary>哪一台、哪一個（例如「Strada 沖煮頭 1」「EK43」、放下的東西的種類）；沒有就是空字串。</summary>
        public string Key;
        public float Value;
        public float Time;
    }

    /// <summary>會持續的聲音這一幀的數字。</summary>
    public struct BarLoopEvent
    {
        public BarLoop Loop;
        public string Key;
        public Vector3 Position;
        /// <summary>false：這個聲音停了（最後一次）。</summary>
        public bool Active;
        public float A;
        public float B;
        public float C;
    }

    /// <summary>
    /// 吧台的聲音事件（第八批 bar1）：器材在「該出聲」的時候通知這裡，接聲音的人只要訂閱 <see cref="Cue"/>、<see cref="Loop"/>。
    /// 這裡不播任何聲音，也不碰聲音的核心（Scripts/Runtime/Audio/）。每個吧台一份（<see cref="BarStation.Sound"/>）。
    /// 測試和除錯可以看 <see cref="Recent"/>（最近 64 個單次的時刻）。
    /// </summary>
    public sealed class BarSoundEvents
    {
        const int RecentLimit = 64;
        readonly List<BarCueEvent> _recent = new List<BarCueEvent>();
        readonly Dictionary<string, BarLoopEvent> _loops = new Dictionary<string, BarLoopEvent>();

        /// <summary>單次的時刻。</summary>
        public event Action<BarCueEvent> Cue;
        /// <summary>會持續的聲音：動的時候每一幀一次，停的時候一次（Active = false）。</summary>
        public event Action<BarLoopEvent> Loop;

        /// <summary>最近的單次時刻（舊的在前）。</summary>
        public IReadOnlyList<BarCueEvent> Recent => _recent;

        /// <summary>現在在動的持續聲音（key 是「種類/Key」）。</summary>
        public IEnumerable<BarLoopEvent> ActiveLoops => _loops.Values;

        /// <summary>這一種時刻最近發過幾次（測試用）。</summary>
        public int Count(BarCue cue)
        {
            int n = 0;
            foreach (BarCueEvent e in _recent)
                if (e.Cue == cue) n++;
            return n;
        }

        public void Raise(BarCue cue, Vector3 position, string key = "", float value = 0f)
        {
            var e = new BarCueEvent { Cue = cue, Position = position, Key = key ?? string.Empty, Value = value, Time = UnityEngine.Time.time };
            _recent.Add(e);
            if (_recent.Count > RecentLimit) _recent.RemoveAt(0);
            Cue?.Invoke(e);
        }

        /// <summary>持續的聲音這一幀的數字。active = false 時只在原本在動的時候發一次（停）。</summary>
        public void Level(BarLoop loop, string key, Vector3 position, bool active, float a = 0f, float b = 0f, float c = 0f)
        {
            string id = loop + "/" + (key ?? string.Empty);
            if (!active)
            {
                if (!_loops.Remove(id)) return;
                Loop?.Invoke(new BarLoopEvent { Loop = loop, Key = key ?? string.Empty, Position = position, Active = false });
                return;
            }
            var e = new BarLoopEvent { Loop = loop, Key = key ?? string.Empty, Position = position, Active = true, A = a, B = b, C = c };
            _loops[id] = e;
            Loop?.Invoke(e);
        }

        /// <summary>這一個持續的聲音現在在不在動（測試用）。</summary>
        public bool IsActive(BarLoop loop, string key = "")
        {
            return _loops.ContainsKey(loop + "/" + (key ?? string.Empty));
        }

        public bool TryGet(BarLoop loop, string key, out BarLoopEvent value)
        {
            return _loops.TryGetValue(loop + "/" + (key ?? string.Empty), out value);
        }
    }
}
