using System.Linq;
using Homebound.Core;
using Homebound.Runtime.Events;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Commute
{
    /// <summary>
    /// 日曆上的日子（第八批第三波，flow；BRIEF 第 6 點；細節照 tools-story 的 bible.md 附表三和 Days.yarn 的註解）。
    /// <list type="bullet">
    /// <item><b>特展、上映</b>：那一天和她一起去那個去處（約會），進場時跑那一天的節點（calendar.json 的 node，節點自己留回憶）。特展一整週每天一筆、
    /// 同一個節點：一輪只跑一次。電影的節點寫的是「上映的第一天」，所以只在那一天。要先知道有這回事（KnowsAbout：特展有海報，大家都知道）。</item>
    /// <item><b>她的生日</b>：你知道（KnowsAbout）而且那天遇到她（月台、車上或約會）→ Day_her_birthday（節點自己照手上有沒有禮物、今天有沒有約分三種）；
    /// 手上有禮物時，節點說「你把準備好的禮物遞給她」，跑完由這裡交給 Core 的 GiveGift（禮物只動好感）。
    /// 你不知道 → 那天什麼都不發生；隔天遇到她時 Day_her_birthday_after（她淡淡地提一句，你就知道了；節點說的是「昨天」，所以只在隔天）。</item>
    /// </list>
    /// 跑過的日子記在她的旗標裡（會存檔），不會跑第二次。沒有「她的事」的資料時什麼都不做。
    /// 兩個檢查：只有對話（遞禮物是 R13 白名單裡的動作）；沒有旁觀者玩法。
    /// </summary>
    public sealed partial class CommuteLoop
    {
        const string BirthdayAfterNode = "Day_her_birthday_after";
        const string BirthdayAfterPendingFlag = "flow_birthday_after_pending";

        bool _calendarEventStarted;
        string _calendarGiftAtStart = string.Empty;

        static string PlayedFlag(string node) => "flow_day_" + node;

        bool HasHerFlag(string flag) => _root.State.Relationships.HasFlag(CharacterIds.Heroine, flag);
        void SetHerFlag(string flag) => _root.State.Relationships.SetFlag(CharacterIds.Heroine, flag);

        /// <summary>現在（她在場）要跑哪一個日子的節點；沒有是 null。</summary>
        string CalendarNodeNow()
        {
            StoryState story = _root.State.Story;
            int day = Today;
            if (day < 0 || !story.RequirementsActive || !HeroineIsHere()) return null;
            // 第八批 W4-A（日常）：她睡著的時候不開始任何事（R8）；醒來之後（到站時）才輪到
            if (HeroineDozing) return null;
            LocationRoot location = _root.Location;
            foreach (CalendarDayInfo d in story.CalendarOn(day))
            {
                if (string.IsNullOrEmpty(d.Node) || !story.NodeExists(d.Node) || HasHerFlag(PlayedFlag(d.Node)) || !story.KnowsAbout(d)) continue;
                if (d.Kind == CalendarKind.Birthday) return d.Node;
                // 特展、上映：那一天和她一起在那個去處（約會）
                if (Phase == CommutePhase.Cafe && story.CurrentDate != null && location != null && d.Venue == location.Id) return d.Node;
            }
            // 生日那天你不知道：隔天遇到她時，她淡淡地提一句
            if (HasHerFlag(BirthdayAfterPendingFlag) && !HasHerFlag(PlayedFlag(BirthdayAfterNode)) && story.NodeExists(BirthdayAfterNode))
                foreach (CalendarDayInfo d in story.Catalog.Days)
                    if (d.Kind == CalendarKind.Birthday && d.DayIndex + 1 == day) return BirthdayAfterNode;
            return null;
        }

        /// <summary>
        /// 每一幀（月台、車上、約會的去處）：沒有別的事在進行、她在場、今天有日子 → 開始那一段（只一次）。進行中回傳 true（這一幀不做別的事）。
        /// </summary>
        bool TryStartCalendarEvent()
        {
            if (_calendarEventStarted)
            {
                if (_root.State.ActiveEvent != null || Busy()) return true;
                AfterCalendarEvent();
                return false;
            }
            if (Busy()) return false;
            string node = CalendarNodeNow();
            if (node == null) return false;
            SetHerFlag(PlayedFlag(node));
            StoryState story = _root.State.Story;
            _calendarGiftAtStart = node.StartsWith("Day_her_birthday") && node != BirthdayAfterNode ? story.HeldGift : string.Empty;
            FlowCalendarEvent.PendingNode = node;
            if (!_root.Events.TryStartScripted(FlowCalendarEvent.Definition, typeof(FlowCalendarEvent), DialogueEvent.HeroineMustBePresent, out string why))
            {
                UnityEngine.Debug.LogWarning($"日曆上的日子（{node}）沒有開始：{why}");
                _calendarGiftAtStart = string.Empty;
                return false;
            }
            _calendarEventStarted = true;
            return true;
        }

        /// <summary>生日的那一段跑完：手上有禮物的話（節點說了「遞給她」），交給 Core 的 GiveGift。</summary>
        void AfterCalendarEvent()
        {
            _calendarEventStarted = false;
            string gift = _calendarGiftAtStart;
            _calendarGiftAtStart = string.Empty;
            StoryState story = _root.State.Story;
            if (gift.Length > 0 && story.Inventory.Contains(gift)) LastGift = story.GiveGift(gift, Today);
        }

        /// <summary>一天結束：今天是她的生日、你卻不知道（節點沒有跑）→ 記下來，隔天她會提一句。</summary>
        void SettleBirthday(int day)
        {
            StoryState story = _root.State.Story;
            if (!story.RequirementsActive) return;
            foreach (CalendarDayInfo d in story.CalendarOn(day))
                if (d.Kind == CalendarKind.Birthday && !HasHerFlag(PlayedFlag(d.Node)) && !story.KnowsAbout(d))
                    SetHerFlag(BirthdayAfterPendingFlag);
        }
    }
}
