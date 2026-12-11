using System.Collections.Generic;

namespace Homebound.Runtime.Photo
{
    /// <summary>合照的三種情境（設計 collection-design.md 第 6.3 節）：手機自拍、拍貼機的大頭貼、請人幫忙拍。</summary>
    public enum DuoKind
    {
        /// <summary>你的手機、你的手伸出去。</summary>
        Selfie,
        /// <summary>電玩場所的拍貼機（機台的鏡頭，倒數完自己拍）。</summary>
        Booth,
        /// <summary>請店員、館員、路過的人幫忙拍（幫忙的人只是旁白裡的一個動作）。</summary>
        Helper,
    }

    /// <summary>一個去處的合照：有哪幾種、幫忙拍的人是誰（旁白用）。設計第 6.4 節的表。</summary>
    public sealed class DuoPlace
    {
        public string Venue;
        public bool Selfie;
        public bool Helper;
        /// <summary>「（你請○○幫忙。）」的○○。</summary>
        public string HelperName = string.Empty;
    }

    /// <summary>拍成哪一種、在哪裡，就收進收藏的哪一樣（keepsakes.json 的 duo_…；設計第 2.2 節）。</summary>
    public sealed class DuoKeepsakeRule
    {
        public string Id;
        public DuoKind Kind;
        /// <summary>空字串：任何去處。</summary>
        public string Venue = string.Empty;
        /// <summary>這一天要有這一筆回憶（例：那部電影上映的那一天 film_premiere）；空字串不看。</summary>
        public string MemoryToday = string.Empty;
    }

    /// <summary>
    /// 合照的數字（第八批 collect2；設計第 6 節）。站位和鏡頭都照兩個人實際量到的骨頭和肩寬算（<see cref="DuoFraming"/>），這裡只放比例和範圍。
    /// <para>鏡頭的限制<b>不在這裡</b>：離地高度、往上仰、和她的距離、到她身體表面的距離一律用 <see cref="PhotoSpec"/> 的同一組數字（R16、R13；不放寬也不加嚴）。</para>
    /// 範圍（身高、頭的大小）只是技術上的考量：<see cref="DuoFraming"/> 對 1.50–2.00 公尺、頭 0.90–1.12 倍的組合都要構得出圖（EditMode 測試）。
    /// </summary>
    public static class DuoSpec
    {
        // ---- 站位（第 6.2 節；2026-12-10 晚上你看過照片之後重訂）----
        // 原本兩個人的肩膀之間至少留 8 公分、實際隔了 23 公分，你的原話：「情侶拍照應該是合理的會依偎彼此」「你的照片跟陌生人差不多」
        // 「一般朋友拍照都不至於離這麼遠」。現在站多近一律照兩個人量到的肩寬算（肩膀外側之間留多少），不是固定的距離：身材不同也一樣近。

        /// <summary>還不是戀人（曖昧）：肩並肩，兩個人肩膀外側之間大約三公分（朋友拍照的距離）。</summary>
        public const float SideGap = 0.03f;
        /// <summary>戀人、沒有靠在一起（你說並排就好）：肩膀幾乎貼著。</summary>
        public const float NearGap = 0.01f;
        /// <summary>依偎（戀人；她問可不可以靠著你、你答應之後）：她站在你前面一點、肩膀疊在你身前，重疊這麼多。</summary>
        public const float CloseOverlap = 0.11f;
        /// <summary>依偎：你站在她那一排後面多遠（她在前，你靠她那一邊的手臂在她背後）。</summary>
        public const float CloseBehind = 0.13f;
        /// <summary>
        /// 依偎的<b>自拍</b>：你站在她後面多遠（請人拍、拍貼機還是 <see cref="CloseBehind"/>）。
        /// 2026-12-10 你看到的：依偎的自拍裡她的臉像穿到你的左手臂後面。原因是手機離她要 0.9 公尺、原本不夠遠就往你的外側偏，
        /// 偏到從她看大約 50 度的地方；兩個人各自轉向手機之後，你反而比她靠近鏡頭 14 公分，她的頭就落在你肩膀的後面。
        /// 現在依偎的自拍手機不往外側偏、改成往前放遠（<see cref="DuoFraming.SelfieReach"/>），你再多退後一點：
        /// 從鏡頭看她比你近（一般的身材約 10 公分），她的頭在你的肩膀前面。
        /// </summary>
        public const float CloseSelfieBehind = 0.20f;
        /// <summary>肩並肩、貼著並排：你也稍微站後面一點（兩個人垂著的手才不會穿在一起；照片裡是她的手臂在你的手臂前面）。</summary>
        public const float SideBehind = 0.05f;
        public const float NearBehind = 0.07f;
        /// <summary>兩個人的身體中軸最近不會小於這個距離（很瘦的身材也不會整個疊在一起）。</summary>
        public const float MinAxisDistance = 0.22f;
        /// <summary>站位之前先把他擺在她旁邊量身材用的距離（只在畫面黑著的那兩幀）。</summary>
        public const float MeasureDistance = 0.62f;

        // 姿勢（度）：頭往對方那邊歪、身體往對方那邊轉、上半身往對方那邊靠
        public const float SideHerHeadLean = 5f;
        public const float SideHisHeadLean = 3f;
        public const float SideTurn = 4f;
        public const float NearHerHeadLean = 7f;
        public const float NearHisHeadLean = 4f;
        public const float NearTurn = 6f;
        public const float CloseHerHeadLean = 14f;
        public const float CloseHisHeadLean = 8f;
        public const float CloseHerTurn = 12f;
        public const float CloseHisTurn = 8f;
        public const float CloseHerBodyLean = 5f;
        public const float CloseHisBodyLean = 2f;
        /// <summary>姿勢原本的歪頭只留這個比例，再加上往對方那邊歪的角度（不然舉手那一邊的歪頭會把頭帶離對方）。</summary>
        public const float PoseTiltKeep = 0.35f;

        // ---- 自拍 ----

        /// <summary>手機離你身體中軸前方多遠：身高 × 0.40（身高 1.78 → 0.71）。</summary>
        public const float ArmReachPerHeight = 0.40f;
        /// <summary>手機往你的外側偏多少（從你的中軸算；手臂短、到她的距離不夠 0.9 時自動加大）。</summary>
        public const float SelfieLateral = 0.10f;
        /// <summary>手機的高度：眼睛再高 0.08。</summary>
        public const float SelfieAboveEyes = 0.08f;
        /// <summary>兩個人的眼睛高低差很大時，手機放在兩雙眼睛的中間往上這麼多（再加 <see cref="SelfieAboveEyes"/>），不放在高的那個人的眼睛上面。</summary>
        public const float SelfieAboveMidEyes = 0.125f;
        /// <summary>自拍往下俯的範圍（度；負的往下）。</summary>
        public const float SelfieMinPitch = -14f;
        public const float SelfieMaxPitch = -2f;
        /// <summary>自拍的垂直視角（度）：兩張臉進不來時自動放寬，最多 <see cref="MaxFov"/>。</summary>
        public const float SelfieFov = 46f;
        /// <summary>自拍時你可以調的：左右（度）、上下（公尺）、只能更遠（公尺）。</summary>
        public const float SelfieYawRange = 12f;
        public const float SelfieRiseRange = 0.15f;
        public const float SelfieReachExtra = 0.10f;
        /// <summary>拿手機的那隻手：手腕和手要在畫面外面再多留這麼多（畫面的比例）。</summary>
        public const float PhoneHandMargin = 0.15f;
        /// <summary>手（手腕到指尖）大約多長（公尺，照身材縮放前）：檢查整隻手都在畫面外用。</summary>
        public const float HandLength = 0.22f;

        // ---- 大頭貼 ----

        /// <summary>拍貼機的垂直視角（度）：50–55，高的人頭頂也進得來；再高的話自動放寬（最多 <see cref="MaxFov"/>）。</summary>
        public const float BoothFov = 52f;
        /// <summary>沒有機台的鏡頭位置時（不應該發生）：兩個人中間的正前方多遠、多高。</summary>
        public const float BoothFallbackDistance = 1.0f;
        public const float BoothFallbackHeight = 1.45f;
        public const float BoothMinPitch = -16f;
        public const float BoothMaxPitch = 9f;

        // ---- 請人幫忙拍 ----

        /// <summary>兩個人中間的正前方 2.4 公尺、高 1.50（一個站著的人的胸口）；那裡擋住時往前，最近 <see cref="HelperMinDistance"/>。</summary>
        public const float HelperDistance = 2.4f;
        public const float HelperMinDistance = 1.5f;
        public const float HelperHeight = 1.50f;
        public const float HelperFov = 38f;
        public const float HelperMinPitch = -6f;
        public const float HelperMaxPitch = 0f;
        /// <summary>請人拍時你可以調的：遠近（往前、往後，公尺）、左右（公尺）。</summary>
        public const float HelperDollyIn = 0.6f;
        public const float HelperDollyOut = 0.8f;
        public const float HelperPanRange = 0.3f;

        // ---- 構圖 ----

        /// <summary>視角最多放寬到這裡（和拍照模式的變焦上限一樣）。</summary>
        public const float MaxFov = PhotoSpec.MaxFov;
        /// <summary>兩顆頭（和請人拍時的腰）外面再留這麼多（比例）。</summary>
        public const float FrameMargin = 1.15f;
        /// <summary>鏡頭和她的距離：比 <see cref="PhotoSpec.MinDistance"/> 再多留一點（數字的誤差）。</summary>
        public const float DistanceMargin = 0.02f;
        /// <summary>鏡頭不能在你的身體裡面：到你的中軸至少是你的肩寬一半再加這麼多（自拍時你拿手機的那隻手例外）。</summary>
        public const float HisBodyClearance = 0.05f;

        /// <summary>一次約會合照最多幾張（和「你拍她」的 12 張分開算）。</summary>
        public const int MaxPhotosPerDate = 6;

        /// <summary>她提議時，這個地方還沒有合照的話，有這麼高的機會提的是「一起拍一張？」。</summary>
        public const float OfferTogetherChance = 0.5f;

        /// <summary>男主角的模型還在載入：淡出之後最多等幾秒（等不到就這一次不拍）。</summary>
        public const float BodyLoadWaitSeconds = 12f;

        // ---- 每個去處（第 6.4 節）----

        public static readonly DuoPlace[] Places =
        {
            new DuoPlace { Venue = "cafe", Selfie = true, Helper = true, HelperName = "老闆" },
            new DuoPlace { Venue = "park", Selfie = true, Helper = true, HelperName = "散步的人" },
            new DuoPlace { Venue = "aquarium", Selfie = true, Helper = true, HelperName = "館員" },
            new DuoPlace { Venue = "restaurant", Selfie = true, Helper = true, HelperName = "店員" },
            new DuoPlace { Venue = "cinema", Selfie = true, Helper = true, HelperName = "售票口的店員" },
            new DuoPlace { Venue = "department_store", Selfie = true, Helper = false },
            // 電玩場所只有拍貼機（活動）
            new DuoPlace { Venue = "arcade", Selfie = false, Helper = false },
            new DuoPlace { Venue = "beach", Selfie = true, Helper = true, HelperName = "散步的人" },
            new DuoPlace { Venue = "hill_trail", Selfie = true, Helper = true, HelperName = "一起爬山的人" },
            new DuoPlace { Venue = "amusement_park", Selfie = true, Helper = true, HelperName = "摩天輪的工作人員" },
        };

        /// <summary>這個去處的合照；不在表上的公共地點：自拍可以、請人拍的是「路過的人」。</summary>
        public static DuoPlace PlaceOf(string venue)
        {
            foreach (DuoPlace p in Places)
                if (p.Venue == venue) return p;
            return new DuoPlace { Venue = venue ?? string.Empty, Selfie = true, Helper = true, HelperName = "路過的人" };
        }

        /// <summary>這個去處可不可以拍這一種（大頭貼只在拍貼機的活動裡）。</summary>
        public static bool Allows(string venue, DuoKind kind)
        {
            DuoPlace p = PlaceOf(venue);
            return kind == DuoKind.Selfie ? p.Selfie : kind == DuoKind.Helper && p.Helper;
        }

        // ---- 收藏（第 2.2 節；DU-02 大頭貼的一半在 Activities.yarn 的撕成兩半那一段）----

        public static readonly DuoKeepsakeRule[] Keepsakes =
        {
            new DuoKeepsakeRule { Id = "duo_selfie_first", Kind = DuoKind.Selfie },
            new DuoKeepsakeRule { Id = "duo_aquarium", Kind = DuoKind.Helper, Venue = "aquarium" },
            new DuoKeepsakeRule { Id = "duo_ferris", Kind = DuoKind.Helper, Venue = "amusement_park" },
            new DuoKeepsakeRule { Id = "duo_sunset", Kind = DuoKind.Helper, Venue = "beach" },
            new DuoKeepsakeRule { Id = "duo_lookout", Kind = DuoKind.Selfie, Venue = "hill_trail" },
            new DuoKeepsakeRule { Id = "duo_premiere", Kind = DuoKind.Helper, Venue = "cinema", MemoryToday = "film_premiere" },
        };

        /// <summary>種類的名稱（存檔、檔案的紀錄用；不要改）。</summary>
        public static string KindName(DuoKind kind) => kind == DuoKind.Selfie ? "selfie" : kind == DuoKind.Booth ? "booth" : "helper";

        public static bool TryParseKind(string name, out DuoKind kind)
        {
            switch (name)
            {
                case "selfie": kind = DuoKind.Selfie; return true;
                case "booth": kind = DuoKind.Booth; return true;
                case "helper": kind = DuoKind.Helper; return true;
                default: kind = DuoKind.Selfie; return false;
            }
        }

        /// <summary>每一種的基本視角和俯仰的範圍。</summary>
        public static void Framing(DuoKind kind, out float fov, out float minPitch, out float maxPitch)
        {
            switch (kind)
            {
                case DuoKind.Booth: fov = BoothFov; minPitch = BoothMinPitch; maxPitch = BoothMaxPitch; break;
                case DuoKind.Helper: fov = HelperFov; minPitch = HelperMinPitch; maxPitch = HelperMaxPitch; break;
                default: fov = SelfieFov; minPitch = SelfieMinPitch; maxPitch = SelfieMaxPitch; break;
            }
            // 往上仰一律不超過拍照模式的上限（R16）
            maxPitch = System.Math.Min(maxPitch, PhotoSpec.MaxPitchUpDegrees - 0.5f);
        }

        /// <summary>去處 → 有哪幾種（給對話、測試看）。</summary>
        public static IEnumerable<DuoKind> KindsAt(string venue)
        {
            if (Allows(venue, DuoKind.Selfie)) yield return DuoKind.Selfie;
            if (Allows(venue, DuoKind.Helper)) yield return DuoKind.Helper;
        }
    }
}
