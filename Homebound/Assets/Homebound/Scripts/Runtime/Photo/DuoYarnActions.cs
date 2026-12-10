using Yarn.Unity;
using Homebound.Core;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Protagonist;

namespace Homebound.Runtime.Photo
{
    /// <summary>
    /// 合照的對話指令和函式（第八批 collect2；設計第 3.3 節保留的名稱 <c>duo_today</c>、<c>photo_refused_today</c>、<c>booth_skip</c>，
    /// 加上這一段要用的幾個 <c>duo_…</c>）。和其他 *YarnActions 一樣只負責「讓 Yarn 認得」：規則在 <see cref="PhotoMode"/>、<see cref="DuoSpec"/>。
    /// <para><b>這裡沒有任何一個會改她的數值、寫回憶</b>。她答不答應一律由同意閘門決定（<c>&lt;&lt;ask "photo_together"&gt;&gt;</c>）。</para>
    /// <list type="bullet">
    /// <item><c>duo_can("selfie")</c>／<c>duo_can("helper")</c>／<c>duo_can("")</c>：這個去處可以拍這一種合照（第 6.4 節的表；<c>""</c> 是任何一種）。</item>
    /// <item><c>duo_helper()</c>：請誰幫忙拍（「老闆」「館員」…，旁白用）。</item>
    /// <item><c>&lt;&lt;duo_photo "selfie"&gt;&gt;</c>：選了哪一種（她答應之後進合照用；只記下來，不拍）。</item>
    /// <item><c>duo_today("booth")</c>：這次約會拍了這一種合照沒（<c>""</c> 任何一種）。</item>
    /// <item><c>photo_refused_today()</c>：這次約會她拒絕過拍照（「你拍她」或合照都算，R7）。</item>
    /// <item><c>&lt;&lt;booth_skip&gt;&gt;</c>：拍貼機這一次不拍、不印（活動照樣算做過）。</item>
    /// <item><c>duo_seated()</c>：她現在坐著（合照只有站著拍）。<c>duo_you_shorter()</c>：你比她矮（誰拿手機的那一句）。</item>
    /// </list>
    /// </summary>
    public static class DuoYarnActions
    {
        static DialogueBridge Bridge => DialogueBridge.Current;

        static string Venue()
        {
            DateSession date = Bridge != null ? Bridge.Session.Story.CurrentDate : null;
            if (date != null) return date.VenueId;
            return LocationRoot.Current != null ? LocationRoot.Current.Id : string.Empty;
        }

        [YarnFunction("duo_can")]
        public static bool Can(string kind)
        {
            string venue = Venue();
            if (string.IsNullOrEmpty(kind)) return DuoSpec.Allows(venue, DuoKind.Selfie) || DuoSpec.Allows(venue, DuoKind.Helper);
            return DuoSpec.TryParseKind(kind, out DuoKind k) && DuoSpec.Allows(venue, k);
        }

        [YarnFunction("duo_helper")]
        public static string Helper()
        {
            DuoPlace place = DuoSpec.PlaceOf(Venue());
            return string.IsNullOrEmpty(place.HelperName) ? "路過的人" : place.HelperName;
        }

        [YarnCommand("duo_photo")]
        public static void Choose(string kind)
        {
            if (DuoSpec.TryParseKind(kind, out DuoKind k) && k != DuoKind.Booth) PhotoMode.RequestedDuoKind = kind;
            else UnityEngine.Debug.LogWarning("duo_photo：不認得的合照種類「" + kind + "」");
        }

        [YarnFunction("duo_today")]
        public static bool Today(string kind)
        {
            if (Bridge == null) return false;
            GameState state = Bridge.Session.State;
            DateSession date = state.Story.CurrentDate;
            if (date == null) return false;
            if (string.IsNullOrEmpty(kind)) return DuoCollection.TookToday(state, null, date.Day, date.VenueId);
            return DuoSpec.TryParseKind(kind, out DuoKind k) && DuoCollection.TookToday(state, k, date.Day, date.VenueId);
        }

        [YarnFunction("photo_refused_today")]
        public static bool RefusedToday()
        {
            if (Bridge == null || PhotoMode.Current == null) return false;
            return PhotoMode.Current.Permission.WasRefused(Bridge.Session.Story.CurrentDate);
        }

        [YarnCommand("booth_skip")]
        public static void BoothSkip()
        {
            PhotoMode.BoothSkipRequested = true;
        }

        [YarnFunction("duo_seated")]
        public static bool Seated()
        {
            CharacterActor her = CharacterActor.Find(CharacterIds.Heroine);
            return her != null && her.Body != null && her.Body.IsSeated;
        }

        [YarnFunction("duo_you_shorter")]
        public static bool YouShorter()
        {
            ProtagonistBody body = ProtagonistBody.Current;
            CharacterActor her = CharacterActor.Find(CharacterIds.Heroine);
            if (body == null || body.Actor == null || body.NaturalHeight <= 0f) return false;
            float you = body.NaturalHeight * body.Actor.transform.lossyScale.y;
            float hers = DuoBodies.Measure(her, male: false).Height;
            return you + 0.01f < hers;
        }
    }
}
