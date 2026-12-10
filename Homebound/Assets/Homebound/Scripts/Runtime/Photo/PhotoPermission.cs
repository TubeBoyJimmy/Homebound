using Homebound.Core;

namespace Homebound.Runtime.Photo
{
    /// <summary>
    /// 她對「拍照」這件事的同意，在什麼範圍內有效、什麼時候不能再問（R4–R11，第八批 W3-C）。
    /// <list type="bullet">
    /// <item>同意只能來自同意閘門的結果（<see cref="ConsentResolution"/> 只有閘門產生得出來，R4、R5）：
    /// 你問她（<c>ask</c>）她答應，或她提議（<c>offer</c>）你答應。</item>
    /// <item>有效的範圍是<b>這一次約會、這個地點</b>（R11）：離開拍照模式之後想再拍不用重問；換了地點、換了一天（新的約會）要重問。
    /// 「這一次約會」看的是 Core 的 <see cref="DateSession"/> 物件本身（同一天約兩次也是兩次）。</item>
    /// <item>她拒絕之後，<b>同一次約會不能再問</b>（R7）：拍照鍵只會提示「她剛才說今天先不要拍」，不會再開口。
    /// 好好接受她的拒絕照樣加信任（R10，在對話裡的 respect_refusal）。</item>
    /// <item>你婉拒她的提議不算她拒絕你：之後你自己想拍還是可以問（婉拒不扣分，R6）。她同一次約會只提議一次。</item>
    /// </list>
    /// 不存檔：約會一結束（或一天結束）就沒有意義了。
    /// </summary>
    public sealed class PhotoPermission
    {
        /// <summary>同意請求的 id（Content/ConsentRequests/TakePhoto.asset）。</summary>
        public const string RequestId = "take_photo";

        DateSession _grantedDate;
        string _grantedLocation = string.Empty;
        ConsentResolution _grant;
        DateSession _refusedDate;
        DateSession _offeredDate;

        /// <summary>這一次約會、這個地點，她答應過了。</summary>
        public bool IsGranted(DateSession date, string locationId) =>
            date != null && ReferenceEquals(date, _grantedDate) && locationId == _grantedLocation && _grant != null && _grant.IsAccepted;

        /// <summary>這一次約會裡她拒絕過（不能再問，R7）。</summary>
        public bool WasRefused(DateSession date) => date != null && ReferenceEquals(date, _refusedDate);

        /// <summary>這一次約會裡她提議過了（她一次約會只提議一次）。</summary>
        public bool WasOffered(DateSession date) => date != null && ReferenceEquals(date, _offeredDate);

        /// <summary>目前有效的那一個同意結果（除錯、測試用）；沒有是 null。</summary>
        public ConsentResolution CurrentGrant => _grant;

        /// <summary>
        /// 記下一次同意閘門的結果。答應（她答應你的詢問，或你答應她的提議）→ 這次約會、這個地點有效；
        /// 她拒絕你（現在不要、還不到時候）→ 這次約會不能再問；你婉拒她的提議 → 什麼都不記（你之後還是可以問）。
        /// 請求不是拍照的、或結果是 null 時什麼都不做。
        /// </summary>
        public void Record(DateSession date, string locationId, ConsentResolution resolution)
        {
            if (date == null || resolution == null || resolution.RequestId != RequestId) return;
            if (resolution.IsAccepted)
            {
                _grantedDate = date;
                _grantedLocation = locationId ?? string.Empty;
                _grant = resolution;
                return;
            }
            if (resolution.IsRefusalByCharacter) _refusedDate = date;
        }

        public void MarkOffered(DateSession date)
        {
            if (date != null) _offeredDate = date;
        }

        /// <summary>全部忘掉（測試用；遊戲裡不需要：換了約會舊的自然就不算了）。</summary>
        public void Clear()
        {
            _grantedDate = null;
            _grantedLocation = string.Empty;
            _grant = null;
            _refusedDate = null;
            _offeredDate = null;
        }
    }
}
