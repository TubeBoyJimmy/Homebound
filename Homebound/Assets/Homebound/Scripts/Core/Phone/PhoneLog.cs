using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>手機裡的一則訊息（會存檔）。文字直接存下來，之後改了台詞也不會讓舊存檔的訊息對不上。</summary>
    [Serializable]
    public sealed class PhoneMessage
    {
        public int day;
        /// <summary>誰傳的（角色 id）。</summary>
        public string from;
        public string text;
    }

    /// <summary>通勤筆記的一筆（會存檔）：這一天搭了哪一班、有沒有遇到她。</summary>
    [Serializable]
    public sealed class RideRecord
    {
        public int day;
        public string departureId;
        public bool met;
    }

    /// <summary>她今天傳的訊息說到什麼程度。</summary>
    public enum HintKind
    {
        /// <summary>今天沒有傳。</summary>
        None,
        /// <summary>今天不搭這條線。</summary>
        Absent,
        /// <summary>只說大概的時段（朋友）。</summary>
        Period,
        /// <summary>說了哪一班（曖昧以上）。</summary>
        Train,
    }

    /// <summary>
    /// 手機（DESIGN.md §2.9、§5 M5 第四批）：訊息和通勤筆記。這一批只能看，不能用手機開口問事情。
    /// <list type="bullet">
    /// <item>通勤筆記：每天記「搭了哪一班、有沒有遇到她」，讓你摸得出她的習慣。從第一天就有。</item>
    /// <item>訊息：交換聯絡方式（朋友）之後才會有。她當天要不要說自己搭哪班，由存檔種子和日期決定（同一天結果固定）。</item>
    /// </list>
    /// </summary>
    public sealed class PhoneLog
    {
        /// <summary>最多留幾則訊息（舊的先丟），存檔才不會一直變大。</summary>
        public const int MaxMessages = 300;

        readonly List<PhoneMessage> _messages = new List<PhoneMessage>();
        readonly List<RideRecord> _rides = new List<RideRecord>();

        public IReadOnlyList<PhoneMessage> Messages => _messages;
        public IReadOnlyList<RideRecord> Rides => _rides;

        public void AddMessage(int day, string from, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            _messages.Add(new PhoneMessage { day = day, from = from ?? string.Empty, text = text });
            if (_messages.Count > MaxMessages) _messages.RemoveRange(0, _messages.Count - MaxMessages);
        }

        /// <summary>這一天有沒有這個人傳的訊息（同一天的提示只傳一次）。</summary>
        public bool HasMessage(int day, string from)
        {
            foreach (PhoneMessage m in _messages)
                if (m.day == day && m.from == from) return true;
            return false;
        }

        /// <summary>記下這一天搭了哪一班、有沒有遇到她。同一天只有一筆（重複呼叫會蓋掉）。</summary>
        public void RecordRide(int day, string departureId, bool met)
        {
            if (string.IsNullOrEmpty(departureId)) return;
            foreach (RideRecord r in _rides)
            {
                if (r.day != day) continue;
                r.departureId = departureId;
                r.met = met;
                return;
            }
            _rides.Add(new RideRecord { day = day, departureId = departureId, met = met });
        }

        /// <summary>這個星期幾、這一班：搭過幾次、其中幾次遇到她。</summary>
        public void Tally(Weekday weekday, string departureId, out int rides, out int met)
        {
            rides = 0;
            met = 0;
            foreach (RideRecord r in _rides)
            {
                if (r.departureId != departureId || GameClock.WeekdayOf(r.day) != weekday) continue;
                rides++;
                if (r.met) met++;
            }
        }

        /// <summary>
        /// 她今天的訊息說到什麼程度：朋友以上才會傳；傳不傳由存檔種子和日期決定；朋友只說時段，曖昧以上會說哪一班；
        /// 她今天不搭車時說「今天不搭」。
        /// </summary>
        public static HintKind HintFor(int seed, int day, RelationshipStage stage, bool sheRides, RouteSettings settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (stage < RelationshipStage.Friends) return HintKind.None;
            if (!DeterministicRandom.For(seed, day, "phone_hint").Chance(settings.HintChance(stage))) return HintKind.None;
            if (!sheRides) return HintKind.Absent;
            return stage >= RelationshipStage.Dating ? HintKind.Train : HintKind.Period;
        }

        public List<PhoneMessage> CaptureMessages()
        {
            var list = new List<PhoneMessage>();
            foreach (PhoneMessage m in _messages) list.Add(new PhoneMessage { day = m.day, from = m.from, text = m.text });
            return list;
        }

        public List<RideRecord> CaptureRides()
        {
            var list = new List<RideRecord>();
            foreach (RideRecord r in _rides) list.Add(new RideRecord { day = r.day, departureId = r.departureId, met = r.met });
            return list;
        }

        public void Restore(IEnumerable<PhoneMessage> messages, IEnumerable<RideRecord> rides)
        {
            _messages.Clear();
            _rides.Clear();
            if (messages != null)
                foreach (PhoneMessage m in messages)
                    if (m != null && !string.IsNullOrEmpty(m.text))
                        _messages.Add(new PhoneMessage { day = m.day, from = m.from ?? string.Empty, text = m.text });
            if (rides != null)
                foreach (RideRecord r in rides)
                    if (r != null && !string.IsNullOrEmpty(r.departureId))
                        _rides.Add(new RideRecord { day = r.day, departureId = r.departureId, met = r.met });
        }
    }
}
