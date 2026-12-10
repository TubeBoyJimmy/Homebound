using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>
    /// 同行計畫：她答應了「今天一起去某個地方」。只能由 <see cref="Company"/> 從被接受的同意結果建立，外部無法偽造。
    /// </summary>
    public sealed class CompanionPlan
    {
        /// <summary>來源的同意結果流水號（<see cref="ConsentResolution.Sequence"/>）。</summary>
        public int ResolutionSequence { get; }
        public string CharacterId { get; }
        public string RequestId { get; }
        /// <summary>
        /// 目前的目的地的地點 id。她答應的請求有列出替代的目的地時（M5 第五批，約會的去處），可以在 <see cref="AllowedDestinations"/> 之間換
        /// （<see cref="Company"/>），換了之後還是同一個計畫。
        /// </summary>
        public string DestinationId { get; private set; }
        /// <summary>
        /// 這個計畫可以去的地點（唯讀）：主要的目的地（第一個，就是請求的 companionDestination）＋請求列出的替代目的地。
        /// 沒有替代目的地的請求（例如 <c>come_over</c>）只有一個。
        /// </summary>
        public IReadOnlyList<string> AllowedDestinations { get; }
        /// <summary>只在這一天有效（通勤時是出發那天，末班車過了午夜也不變）。</summary>
        public int Day { get; }

        internal CompanionPlan(int resolutionSequence, string characterId, string requestId, string destinationId, int day,
            IEnumerable<string> alternativeDestinations = null)
        {
            ResolutionSequence = resolutionSequence;
            CharacterId = characterId;
            RequestId = requestId;
            DestinationId = destinationId;
            Day = day;
            var allowed = new List<string> { destinationId };
            if (alternativeDestinations != null)
                foreach (string alternative in alternativeDestinations)
                    if (!string.IsNullOrEmpty(alternative) && !allowed.Contains(alternative)) allowed.Add(alternative);
            AllowedDestinations = allowed.AsReadOnly();
        }

        /// <summary>這個地點在不在這個計畫自己那份「可以去的地點」裡（主要目的地也算）。</summary>
        public bool CanGoTo(string destinationId)
        {
            if (string.IsNullOrEmpty(destinationId)) return false;
            foreach (string allowed in AllowedDestinations)
                if (allowed == destinationId) return true;
            return false;
        }

        /// <summary>換目的地：只有 <see cref="Company.ChangeDestination"/> 檢查過之後會呼叫。</summary>
        internal void MoveTo(string destinationId)
        {
            DestinationId = destinationId;
        }

        public override string ToString()
        {
            return $"{CharacterId} → {DestinationId}（{RequestId}，第 {Day} 天）";
        }
    }

    /// <summary>
    /// 同行（DESIGN.md §5 M5 第四批）：她答應和你一起去某個地點的憑證。
    /// 事件一結束，同意閘門就把這個事件的同意清掉（R11）；「一起去某處」要跨到下一個地點，所以另外記在這裡。
    /// <list type="bullet">
    /// <item>只能從被接受的同意結果建立，而且那個請求要有設目的地（R4）。她拒絕、玩家婉拒、沒設目的地的請求都建不出來。</item>
    /// <item>綁一個請求、一個目的地、一天。同一時間只有一個計畫；隔天就不算，不存檔（R11：同意只在當下有效）。</item>
    /// <item>換目的地（M5 第五批，約會的去處）：只能換到這個計畫自己那份清單裡的地點（她答應的那個請求自己列出的），同一個角色、同一天；
    /// 換了之後還是同一個計畫。只有 Core 的事件流程能換，而且只在她剛答應的那個事件裡（<see cref="EventSession.ChooseDestination"/>，R11）。</item>
    /// <item>只代表「她在場」。到了目的地要做的任何事，照樣要另外問。</item>
    /// <item>她進 Private 地點的唯一入口：地點系統只在 <see cref="Allows"/> 成立時才把她放進去（R17）；
    /// 除錯的換地點、預覽場景沒有計畫，所以帶不進去。</item>
    /// <item>結束（<see cref="End"/>）誰都可以呼叫：讓她離開不需要任何人同意。</item>
    /// </list>
    /// </summary>
    public sealed class Company
    {
        /// <summary>目前的同行計畫；沒有就是 null。</summary>
        public CompanionPlan Current { get; private set; }

        /// <summary>
        /// 用一個被接受、有設目的地的同意結果建立同行（取代原本的計畫）。只有 Core 的事件流程（EventSession）會呼叫。
        /// 計畫記住這個請求列出的替代目的地（<see cref="CompanionPlan.AllowedDestinations"/>）。
        /// </summary>
        internal CompanionPlan Grant(ConsentResolution resolution, int day)
        {
            if (resolution == null) throw new ArgumentNullException(nameof(resolution));
            if (!resolution.IsAccepted)
                throw new InvalidOperationException("只有被接受的同意，才能建立同行（R4）。");
            if (string.IsNullOrEmpty(resolution.CompanionDestination))
                throw new InvalidOperationException($"同意請求 {resolution.RequestId} 沒有設同行的目的地。");
            Current = new CompanionPlan(resolution.Sequence, resolution.CharacterId, resolution.RequestId,
                resolution.CompanionDestination, day, resolution.AlternativeDestinations);
            return Current;
        }

        /// <summary>
        /// 星期六的約（第八批第三波）：平日她答應了「這個星期六一起出門」（被接受的同意結果，<see cref="StoryState.PlanSaturday"/> 只收這個），
        /// 到了那一天才變成同行。只有 <see cref="StoryState.BeginSaturdayOuting"/> 會呼叫：綁那個去處、那一天（R11），沒有替代的目的地；
        /// 流水號是 0，所以任何事件都不能把它換到別的地方（<see cref="EventSession.ChooseDestination"/> 只換它自己建立的計畫）。
        /// </summary>
        internal CompanionPlan GrantPlanned(string characterId, string requestId, string destinationId, int day)
        {
            if (string.IsNullOrEmpty(characterId) || characterId == CharacterIds.Player) throw new ArgumentException("必須指定玩家以外的角色", nameof(characterId));
            if (string.IsNullOrEmpty(destinationId)) throw new ArgumentException("星期六的約要有去處", nameof(destinationId));
            Current = new CompanionPlan(0, characterId, requestId ?? string.Empty, destinationId, day);
            return Current;
        }

        /// <summary>這一天，這個角色有沒有答應和你一起走（不管目的地）。</summary>
        public bool IsWith(string characterId, int day)
        {
            return Current != null && Current.CharacterId == characterId && Current.Day == day;
        }

        /// <summary>這一天，這個角色有沒有答應和你一起去這個地點。Private 地點要這個成立她才進得去（R17）。</summary>
        public bool Allows(string characterId, string destinationId, int day)
        {
            return IsWith(characterId, day) && Current.DestinationId == destinationId;
        }

        /// <summary>
        /// 這一天、這個角色的同行計畫能不能換到這個地點：要有計畫、同一個角色、同一天，而且地點在這個計畫自己那份清單裡
        /// （現在的目的地也算，換過去等於不變）。只回答能不能，不會換。
        /// Core 不知道地點是不是 Public：那一層由內容檢查和執行時的對話指令另外把關（R17）。
        /// </summary>
        public bool CanChangeDestination(string characterId, int day, string destinationId)
        {
            return IsWith(characterId, day) && Current.CanGoTo(destinationId);
        }

        /// <summary>
        /// 換目的地：只能換到這個計畫自己那份清單裡的地點、同一個角色、同一天。換了之後還是同一個計畫
        /// （同一個同意結果的流水號、同一個請求、同一天），只有目的地不同。
        /// 清單以外的地點、別的角色、別的日子、沒有計畫：一律不換、回傳 false，不丟例外。
        /// 不對外公開：只有 Core 的事件流程（<see cref="EventSession.ChooseDestination"/>，只在她剛答應的那個事件裡，R11）會呼叫，
        /// 事件結束之後誰都不能回頭改去處。
        /// </summary>
        internal bool ChangeDestination(string characterId, int day, string destinationId)
        {
            if (!CanChangeDestination(characterId, day, destinationId)) return false;
            Current.MoveTo(destinationId);
            return true;
        }

        /// <summary>同行結束（到了、她回家了、一天結束）。可以重複呼叫。</summary>
        public void End()
        {
            Current = null;
        }
    }
}
