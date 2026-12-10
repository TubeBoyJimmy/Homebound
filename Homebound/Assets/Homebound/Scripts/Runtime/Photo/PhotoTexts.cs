using System.Collections.Generic;

namespace Homebound.Runtime.Photo
{
    /// <summary>
    /// 拍照模式、相簿畫面上的字，和換姿勢時她說的話（集中在這裡；之後搬進字串表 MenuStrings 時只改這個檔）。
    /// 她的話照角色小傳（tools-story 的 bible.md §6）：有禮貌、句子短、說重要的話之前會停一下；稱呼一律是「你」，不寫名字。
    /// 問她可不可以拍、她的回答在 <c>Dialogue/Photo/Photo.yarn</c>（同意的流程在那裡）。
    /// </summary>
    public static class PhotoTexts
    {
        // ---- 提示（畫面中間偏下，幾秒後消失）----

        public const string KeyPrompt = "[C] 拍照　[V] 相簿";
        public const string NotInDate = "約會的時候才能拍照。";
        public const string PrivatePlace = "現在不適合拍照。";
        public const string HerAbsent = "她不在這裡。";
        public const string AlreadyRefused = "她剛才說今天先不要拍。這次約會就別再問了。";
        public const string TooMany = "這次拍得夠多了。";
        public const string VrNotReady = "VR 的拍照還沒做好。";
        public const string VrAlbumNotReady = "VR 的相簿還沒做好。";
        public const string SavedHint = "存進相簿了";
        public const string SaveFailed = "照片沒有存成功（見 Console）。";

        // ---- 拍照模式的畫面 ----

        public const string ModeTitle = "拍照模式";
        public const string ControlsLine1 = "滑鼠：繞著她轉、上下移動　W S：遠近　Q E：升降　滾輪／Z X：變焦　方向鍵：構圖　R：重設";
        public const string ControlsLine2 = "1–{0}：姿勢　T：表情　G：看鏡頭／看風景　H：三分線　左鍵／空白鍵：拍照　U：換成一起拍　C：離開";
        public const string Counter = "{0}／{1}";
        public const string LookCamera = "看鏡頭";
        public const string LookScenery = "看風景";

        // 鏡頭碰到限制時（R16、R13、牆和道具）畫面上說一句
        public const string LimitTooClose = "不能再靠近她了";
        public const string LimitTooLow = "鏡頭不能再低了";
        public const string LimitTooHigh = "鏡頭不能再高了";
        public const string LimitPitchUp = "不能再往上仰了";
        public const string LimitBlocked = "那邊有東西擋住了";
        public const string LimitOthers = "那邊有人";
        public const string LimitTooFar = "不能再遠了";

        // ---- 回憶（相簿的一筆）----

        /// <summary>這次約會的照片那一筆回憶的標題（{0} 是去處的名稱）。</summary>
        public const string MemoryTitle = "在{0}拍的照片";
        /// <summary>拍貼機的那一筆（電玩場所的活動 photo_booth）。</summary>
        public const string BoothMemoryTitle = "在拍貼機拍的照片";

        /// <summary>去處的名稱（她的事的資料裡有就用資料的；沒有的時候用這裡的）。</summary>
        static readonly Dictionary<string, string> VenueNames = new Dictionary<string, string>
        {
            { "cafe", "咖啡廳" }, { "park", "公園" }, { "aquarium", "水族館" }, { "restaurant", "餐廳" }, { "cinema", "電影院" },
            { "department_store", "百貨公司" }, { "arcade", "電玩場所" }, { "beach", "海邊" }, { "hill_trail", "山上的步道" },
            { "amusement_park", "遊樂園" },
        };

        public static string VenueName(string venueId)
        {
            if (string.IsNullOrEmpty(venueId)) return "這裡";
            return VenueNames.TryGetValue(venueId, out string name) ? name : venueId;
        }

        // ---- 相簿 ----

        public const string AlbumTitle = "相簿";
        public const string AlbumEmpty = "還沒有照片。約會的時候按 C，問她可不可以拍一張。";
        public const string AlbumGroup = "第 {0} 天　{1}";
        public const string AlbumMissing = "照片不見了";
        public const string AlbumGridControls = "方向鍵：選照片　Enter：放大　Delete：刪除　V／Backspace：關閉";
        public const string AlbumViewControls = "← →：上一張／下一張　Delete：刪除　Enter／Backspace：回到縮圖";
        public const string AlbumConfirmDelete = "再按一次 Delete 刪掉這張照片（按別的鍵取消）";
        public const string AlbumDeleted = "刪掉了。";
        public const string AlbumLoading = "讀取中…";

        // ---- 她說的話 ----

        /// <summary>
        /// 換到這個姿勢時她偶爾說的一句（每種三句，不連續說同一句）。照小傳：她不太會擺姿勢，比 YA 的時候會自己吐槽自己；
        /// 這裡的話曖昧、戀人都會說（資料沒有「只在戀人時說」的欄位：戀人才說的那一句要等程式加欄位，見 lines2 的回報）。
        /// </summary>
        public static readonly Dictionary<PhotoPoseId, string[]> PoseLines = new Dictionary<PhotoPoseId, string[]>
        {
            { PhotoPoseId.StandNatural, new[] { "這樣站著就好？……好普通。", "……就這樣站著？好像在等紅綠燈。", "普通一點的，比較像我。" } },
            { PhotoPoseId.StandHandsFront, new[] { "這樣……好像在等公車。", "乖乖站好。……噗，好像在拍證件照。", "這樣好像在等課長開會。……換一個好不好。" } },
            { PhotoPoseId.StandPeace, new[] { "YA……我只會這個。不要笑。", "……比 YA 的時候，臉要怎麼辦。", "二十四歲還在比 YA。……這張不准給別人看。" } },
            { PhotoPoseId.StandWave, new[] { "要一直揮嗎？手會酸耶。", "這是在跟你揮手喔。不是跟鏡頭。", "嗨。……好像在月台上跟你打招呼。" } },
            { PhotoPoseId.StandLookBack, new[] { "回頭……這樣？好像在車站被叫住。", "……你在笑什麼。", "這個角度好難。脖子要抽筋了，快拍。" } },
            { PhotoPoseId.StandHair, new[] { "頭髮……有亂掉嗎？", "這樣好像在拍洗髮精的廣告。……好丟臉，快拍。", "等一下，我整理一下。……好，可以了。" } },
            { PhotoPoseId.SitNatural, new[] { "坐著拍也可以嗎？", "這樣就好。……我不太會擺姿勢。", "坐著的話，比較不緊張。……一點點。" } },
            { PhotoPoseId.SitHandsLap, new[] { "這樣坐，好像在面試。", "包包放好……嗯，可以了。", "手放在膝蓋上……好像在等叫號。" } },
            { PhotoPoseId.SitPeace, new[] { "坐著也要比嗎？……好吧。", "……YA。這樣？", "坐著比 YA……今天的我，好像有點放得開。" } },
        };

        /// <summary>按下快門之後她說的一句（拍之前沒說話的時候，相簿那一筆的那一句就用它）。</summary>
        public static readonly string[] ShutterLines =
        {
            "拍好了嗎？……給我看看。",
            "……眼睛有沒有閉起來？",
            "好了嗎？一直笑，臉都僵了。",
        };

        // ---- 合照（第八批 collect2）----

        public const string DuoSelfieTitle = "合照・自拍";
        public const string DuoBoothTitle = "合照・大頭貼";
        public const string DuoHelperTitle = "合照・請人幫忙拍";
        /// <summary>標題下面那一行：她的姿勢・表情・你・看哪裡。</summary>
        public const string DuoInfo = "她：{0}・{1}　你：{2}　{3}";
        public const string DuoLookEachOther = "看著對方";
        public const string DuoSelfieControls = "滑鼠左右／A D：手機左右　Q E：上下　S：手再伸遠一點　滾輪／Z X：視角　R：重設";
        public const string DuoHelperControls = "滑鼠左右／A D：左右　W S：遠近　滾輪／Z X：視角　R：重設　G：看鏡頭／看對方";
        public const string DuoControls2 = "1–{0}：她的姿勢　Y：你的手（自然／比 YA）　T：表情　H：三分線　左鍵／空白鍵：拍照　U：換成你拍她　C：離開";
        /// <summary>這個地方不能一起拍（例如電玩場所：只有拍貼機）。</summary>
        public const string DuoNotHere = "這裡沒辦法一起拍（可以試試別的地方）。";
        public const string DuoBoothControls = "（機台倒數中）";
        public const string DuoLimit = "這樣拍不到兩個人（或太近了）";
        public const string DuoTooMany = "這次的合照拍得夠多了。";
        public const string DuoSavedHint = "存進相簿了（合照）";
        public const string DuoSheIsSeated = "她坐著。等她站起來再一起拍吧。";
        /// <summary>相簿裡合照那一組的標題（{0} 是去處）。</summary>
        public const string DuoAlbumGroup = "合照：在{0}";

        public static string DuoHisPoseName(DuoHisPose pose, bool holdingPhone)
        {
            string hand = pose == DuoHisPose.Peace ? "比 YA" : pose == DuoHisPose.Wave ? "揮手" : "自然";
            return holdingPhone ? "拿手機、" + hand : hand;
        }

        /// <summary>自拍按下快門之後她說的一句（曖昧）：你的手機，所以要你傳給她。</summary>
        public static readonly string[] DuoSelfieShutter =
        {
            "……傳給我，好嗎？",
            "等一下，我看一下。……嗯，可以。傳給我。",
        };

        /// <summary>自拍（戀人）。第一句和「你拍她」戀人的第一句一樣。</summary>
        public static readonly string[] DuoSelfieShutterLovers =
        {
            "這張要傳給我。……說好了喔。",
            "兩個人都有笑。……這張，我要。",
        };

        /// <summary>請人幫忙拍（她的手機）。</summary>
        public static readonly string[] DuoHelperShutter =
        {
            "……兩個人一起，好不習慣。",
            "謝謝。……拍得好好。",
        };

        /// <summary>大頭貼（機台自己拍：不說話）。</summary>
        public static readonly string[] DuoBoothShutter = { string.Empty };

        /// <summary>那天晚上她回的訊息（自拍是你的手機：你傳給她，她回一句）。</summary>
        public const string DuoSelfieReply = "照片收到了。……這次我的眼睛有睜開。";
        public const string DuoSelfieReplyLovers = "照片收到了。設成桌布了。……不是那個意思。好吧，是。";
        /// <summary>那天晚上她傳的訊息（請人拍是她的手機）。</summary>
        public const string DuoHelperMessage = "［照片］今天的。……兩個人都在，好不習慣。";

        /// <summary>戀人之後，按下快門之後她說的一句（她會要你給她看照片）。</summary>
        public static readonly string[] ShutterLinesLovers =
        {
            "這張要傳給我。……說好了喔。",
            "……拍得好看嗎？給我看。不好看的話，要重拍。",
            "下次換我幫你拍。不准逃。",
            "拍得好看的話，我要拿來當手機桌布。",
        };
    }
}
