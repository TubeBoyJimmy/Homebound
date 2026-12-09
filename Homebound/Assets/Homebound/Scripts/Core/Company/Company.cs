using System;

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
        /// <summary>目的地的地點 id。</summary>
        public string DestinationId { get; }
        /// <summary>只在這一天有效（通勤時是出發那天，末班車過了午夜也不變）。</summary>
        public int Day { get; }

        internal CompanionPlan(int resolutionSequence, string characterId, string requestId, string destinationId, int day)
        {
            ResolutionSequence = resolutionSequence;
            CharacterId = characterId;
            RequestId = requestId;
            DestinationId = destinationId;
            Day = day;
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
        /// </summary>
        internal CompanionPlan Grant(ConsentResolution resolution, int day)
        {
            if (resolution == null) throw new ArgumentNullException(nameof(resolution));
            if (!resolution.IsAccepted)
                throw new InvalidOperationException("只有被接受的同意，才能建立同行（R4）。");
            if (string.IsNullOrEmpty(resolution.CompanionDestination))
                throw new InvalidOperationException($"同意請求 {resolution.RequestId} 沒有設同行的目的地。");
            Current = new CompanionPlan(resolution.Sequence, resolution.CharacterId, resolution.RequestId,
                resolution.CompanionDestination, day);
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

        /// <summary>同行結束（到了、她回家了、一天結束）。可以重複呼叫。</summary>
        public void End()
        {
            Current = null;
        }
    }
}
