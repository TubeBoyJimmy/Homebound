using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using Homebound.Core;
using Homebound.Runtime.Collection;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Events;

namespace Homebound.Runtime.Phone
{
    /// <summary>
    /// 手機（DESIGN.md §2.9：桌面按 Tab；M5 第四批）。這一批只能看，不能用手機開口問事情
    /// （對話的詢問要有事件才能跑；用訊息邀約之後再做）。
    /// <list type="bullet">
    /// <item>訊息：交換聯絡方式（朋友）之後，她會傳訊息，例如今天大概搭哪一班。今天的訊息在選班次時也會顯示在畫面上，不用開手機。</item>
    /// <item>通勤筆記：每個星期幾、每一班車，搭過幾次、其中幾次遇到她。從第一天就有，幫你摸出她的習慣。</item>
    /// </list>
    /// 用 IMGUI 畫（和對話框、除錯面板一樣是暫時的樣式）；VR 的版本之後再做。資料在 Core 的 <see cref="PhoneLog"/>，會存檔。
    /// <para>
    /// 第八批多兩頁（開著時按 ← → 換頁）：「筆記本」（她的事照六類列出來，不知道的顯示「？？？」和那一類還有幾件）、
    /// 「相簿」（回憶：標題、那一句話、哪一天；照片之後另一位會接）。錢包顯示在每一頁的標題旁邊（選班次的畫面也有）。資料在 Core 的 StoryState。
    /// </para>
    /// <para>
    /// 第八批 thread（把現有的東西串成「章」）：最前面多一頁「我們」，手機打開先看到它——現在是第幾章、今天是第幾天、走過的路（每一個跨過的階段、哪一天）、
    /// 下一步（你心裡的話，全部用字）、最近的回憶、接下來的日子。章的資料和提示在 Core 的 <see cref="StoryChapters"/>。
    /// 章的過場在播的時候，選班次畫面上的那一行先收起來（<see cref="Banner"/>）。
    /// </para>
    /// </summary>
    public sealed class PhoneView : MonoBehaviour
    {
        public const Key ToggleKey = Key.Tab;
        public const Key PreviousPageKey = Key.LeftArrow;
        public const Key NextPageKey = Key.RightArrow;
        const int MessagesShown = 8;

        /// <summary>
        /// 手機的頁：訊息和通勤筆記、筆記本（她的事）、相簿；第八批第三波多了包包（買了還沒送的東西）、日曆（這一週和下一週、星期六的約）；
        /// 第八批 thread 在最前面多了「我們」（手機打開先看到這一頁）；collect1 在相簿和包包中間多了「收藏」。
        /// </summary>
        public enum Page { Us, Messages, Notebook, Album, Keepsakes, Bag, Calendar }
        static readonly string[] PageNames = { "我們", "訊息", "筆記本", "相簿", "收藏", "包包", "日曆" };

        // ---- collect1：收藏和數值的呈現（今天開始時的數值、提示；手機每一幀叫一次，不用改 GameRoot）----
        readonly CollectionTracker _tracker = new CollectionTracker();
        /// <summary>這一次打開手機有沒有看到收藏頁（離開那一頁時才把「新」拿掉）。</summary>
        bool _keepsakesShown;

        /// <summary>筆記本的六類（順序就是顯示的順序）和名稱。</summary>
        public static readonly (FactCategory category, string name)[] NotebookSections =
        {
            (FactCategory.Like, "喜歡的"), (FactCategory.Dislike, "不喜歡、不擅長的"), (FactCategory.Daily, "她的日常"),
            (FactCategory.Past, "她的過去"), (FactCategory.Wish, "她的願望"), (FactCategory.AboutYou, "和你有關的"),
        };

        /// <summary>現在顯示哪一頁。</summary>
        public Page CurrentPage { get; private set; }
        Vector2 _scroll;

        GameRoot _root;
        GUIStyle _panelStyle;
        GUIStyle _titleStyle;
        GUIStyle _textStyle;
        GUIStyle _cellStyle;
        GUIStyle _bannerStyle;
        GUIStyle _chapterStyle;
        GUIStyle _subtleStyle;
        GUIStyle _tabsStyle;
        GUIStyle _richStyle;
        GUIStyle _barLabelStyle;
        GUIStyle _barNumberStyle;
        GUIStyle _barTodayStyle;
        GUIStyle _barNoteStyle;

        public bool IsOpen { get; private set; }

        public void Init(GameRoot root)
        {
            _root = root;
        }

        void Update()
        {
            // collect1：今天開始時的數值、收藏和數值變動的提示（沒有鍵盤時也要記：放在讀鍵盤之前）
            _tracker.Tick(_root);
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb[ToggleKey].wasPressedThisFrame) Toggle();
            if (!IsOpen) return;
            if (kb[NextPageKey].wasPressedThisFrame) ShowPage((Page)(((int)CurrentPage + 1) % PageNames.Length));
            if (kb[PreviousPageKey].wasPressedThisFrame) ShowPage((Page)(((int)CurrentPage + PageNames.Length - 1) % PageNames.Length));
            // 第八批第三波：訊息那一頁按 M 傳訊息問她這個星期六有沒有空（手機和這一批一樣只有桌面的版本；VR 的手機之後再做）
            if (CurrentPage == Page.Messages && !kb.ctrlKey.isPressed && kb[AskSaturdayKey].wasPressedThisFrame) AskSaturdayByMessage(out _);
            // 第八批 W4-A（日常）：訊息那一頁按 R 回她昨晚的訊息
            if (CurrentPage == Page.Messages && !kb.ctrlKey.isPressed && kb[ReplyKey].wasPressedThisFrame) ReplyByMessage(out _);
        }

        /// <summary>訊息那一頁：回她昨晚的訊息（第八批 W4-A）。</summary>
        public const Key ReplyKey = Key.R;

        /// <summary>
        /// 現在能不能回她最近那一則晚上的訊息（交換聯絡方式之後、那一則還沒回過、收到之後三天內；選班次的畫面、通勤的路上可以回，
        /// 約會中、星期六、當天總結的畫面不行；沒有事件和對話在進行）。不行時回傳原因。一則只能回一次，不加任何數值。
        /// </summary>
        public string WhyCannotReply()
        {
            if (_root == null || _root.State == null || _root.Events == null) return "遊戲還沒準備好";
            GameState state = _root.State;
            if (!state.Story.RequirementsActive) return "沒有她的事的資料";
            if (state.Relationships.StageOf(CharacterIds.Heroine) < RelationshipStage.Friends) return "還沒交換聯絡方式";
            if (!state.Route.CanShareTrain(CharacterIds.Heroine)) return "她現在不回你的訊息";
            if (!state.Story.CanReply(_root.Events.Today))
                return state.Story.NightMessageDay < 0 ? "她還沒有傳可以回的訊息" : "最近那一則已經回過了（或太久了）";
            CommutePhase phase = _root.Commute != null ? _root.Commute.Phase : CommutePhase.Off;
            if (phase != CommutePhase.ChooseDeparture && phase != CommutePhase.OriginPlatform && phase != CommutePhase.Riding
                && phase != CommutePhase.HomePlatform && phase != CommutePhase.Street && phase != CommutePhase.Elevator && phase != CommutePhase.Room)
                return "現在不是回訊息的時候（選班次、通勤的路上可以回）";
            if (state.ActiveEvent != null || (_root.Dialogue != null && _root.Dialogue.IsRunning)) return "現在正在說話";
            bool choosing = _root.Dialogue != null && _root.Dialogue.View != null && _root.Dialogue.View.IsChoosing;
            if (choosing && phase != CommutePhase.ChooseDeparture) return "畫面上的選單還開著，先選好再回";
            return null;
        }

        /// <summary>回她昨晚的訊息（兩三個照那則訊息寫的回覆）。不行時回傳 false 和原因。</summary>
        public bool ReplyByMessage(out string why)
        {
            why = WhyCannotReply();
            if (why != null) return false;
            IsOpen = false;
            // 選班次的畫面上回：選單先收起來（說完之後通勤流程會再擺出來）
            if (_root.Commute != null) _root.Commute.SuspendDepartureMenu();
            return _root.Events.TryStartScripted(DailyReplyEvent.Definition, typeof(DailyReplyEvent), null, out why);
        }

        /// <summary>訊息那一頁：傳訊息問她這個星期六有沒有空。</summary>
        public const Key AskSaturdayKey = Key.M;

        /// <summary>換到這一頁（測試也用這個）。</summary>
        public void ShowPage(Page page)
        {
            if (page != Page.Keepsakes) LeaveKeepsakes();
            CurrentPage = page;
            _scroll = Vector2.zero;
        }

        // ---- collect1：收藏那一頁 ----

        /// <summary>收藏那一頁的文字（合照、她送你的、紀念品、你送她的、她的照片、事件簿）。測試也用這個檢查。</summary>
        public string BuildKeepsakesText() => CollectionPage.Build(_root);

        /// <summary>離開收藏頁（換頁、關手機）：看過的就不再標「新」。</summary>
        void LeaveKeepsakes()
        {
            if (!_keepsakesShown || _root == null || _root.State == null) return;
            _keepsakesShown = false;
            _root.State.Collection.MarkSeen(CollectionTracker.TodayOf(_root));
        }

        /// <summary>
        /// 收藏頁：一段文字可以捲；還沒拿到、還沒發生的那幾行（「？？？」）畫得很淡。
        /// 「她的照片」那一行下面畫最近三張的縮圖（和相簿頁同一個快取：用到才讀、只讀捲到看得到的）。
        /// </summary>
        void DrawKeepsakes(Rect view)
        {
            _keepsakesShown = true;
            string plain = BuildKeepsakesText();
            string[] lines = plain.Split('\n');
            // 兩組縮圖：「【合照】」那一行下面是最近的合照（collect2），「【她的照片】」那一行下面是最近三次的照片回憶（collect1）
            int duoLine = System.Array.FindIndex(lines, l => l.StartsWith("【合照】", System.StringComparison.Ordinal));
            int photoLine = System.Array.FindIndex(lines, l => l.StartsWith("【她的照片】", System.StringComparison.Ordinal));
            List<Photo.PhotoEntry> duo = duoLine >= 0 ? RecentDuoPhotos(KeepsakeDuoThumbs) : new List<Photo.PhotoEntry>();
            List<MemoryRecord> photos = photoLine >= 0 ? RecentPhotoMemories(3) : new List<MemoryRecord>();
            var cuts = new List<(int after, int kind)>();
            if (duo.Count > 0) cuts.Add((duoLine, 0));
            if (photos.Count > 0) cuts.Add((photoLine, 1));
            cuts.Sort((a, b) => a.after.CompareTo(b.after));
            float width = view.width - 16f;
            int perRow = Mathf.Max(1, Mathf.FloorToInt((width + AlbumThumbGap) / (AlbumThumbWidth + AlbumThumbGap)));
            var blocks = new List<(string text, float height, int kind, float rowHeight)>();
            int from = 0;
            foreach ((int after, int kind) in cuts)
            {
                string text = Faint(lines, from, after + 1);
                int count = kind == 0 ? duo.Count : photos.Count;
                int rows = Mathf.CeilToInt(count / (float)perRow);
                blocks.Add((text, _richStyle.CalcHeight(new GUIContent(text), width), kind, rows * (AlbumThumbHeight + AlbumRowGap)));
                from = after + 1;
            }
            string rest = from < lines.Length ? Faint(lines, from, lines.Length) : string.Empty;
            float restHeight = rest.Length > 0 ? _richStyle.CalcHeight(new GUIContent(rest), width) : 0f;
            float total = restHeight;
            foreach (var b in blocks) total += b.height + b.rowHeight;
            _scroll = GUI.BeginScrollView(view, _scroll, new Rect(0f, 0f, width, total));
            float y = 0f;
            bool repaint = Event.current.type == EventType.Repaint;
            foreach (var b in blocks)
            {
                GUI.Label(new Rect(0f, y, width, b.height), b.text, _richStyle);
                y += b.height;
                bool visible = y + b.rowHeight >= _scroll.y && y <= _scroll.y + view.height;
                int count = b.kind == 0 ? duo.Count : photos.Count;
                if (repaint && visible)
                    for (int i = 0; i < count; i++)
                    {
                        var box = new Rect((i % perRow) * (AlbumThumbWidth + AlbumThumbGap), y + (i / perRow) * (AlbumThumbHeight + AlbumRowGap), AlbumThumbWidth, AlbumThumbHeight);
                        Texture2D thumb = b.kind == 0 ? Photo.PhotoThumbnails.Get(duo[i], loadNow: true) : Photo.PhotoAlbum.Thumbnail(photos[i].id);
                        if (thumb != null) GUI.DrawTexture(box, thumb, ScaleMode.ScaleToFit);
                        else GUI.Box(box, "照片不見了", _cellStyle);
                    }
                y += b.rowHeight;
            }
            if (rest.Length > 0) GUI.Label(new Rect(0f, y, width, restHeight), rest, _richStyle);
            GUI.EndScrollView();
        }

        /// <summary>收藏頁「合照」那一組最多畫幾張縮圖（最新的在前面；全部在 V 的相簿）。</summary>
        const int KeepsakeDuoThumbs = 6;

        /// <summary>最近幾張合照（新的在前面；collect2）。</summary>
        List<Photo.PhotoEntry> RecentDuoPhotos(int count)
        {
            List<Photo.PhotoEntry> all = Photo.DuoCollection.Entries(_root.State);
            var list = new List<Photo.PhotoEntry>();
            for (int i = all.Count - 1; i >= 0 && list.Count < count; i--)
                if (Photo.PhotoStore.PhotoExists(all[i])) list.Add(all[i]);
            return list;
        }

        /// <summary>收藏頁上「合照」那一組現在畫了幾張縮圖（測試、讀本用）。</summary>
        public int KeepsakeDuoThumbnailCount() => _root != null && _root.State != null ? RecentDuoPhotos(KeepsakeDuoThumbs).Count : 0;

        /// <summary>lines[from, to) 接成一段，「？？？」開頭的那幾行包上很淡的顏色。</summary>
        static string Faint(string[] lines, int from, int to)
        {
            var sb = new StringBuilder();
            for (int i = from; i < to; i++)
            {
                if (i > from) sb.Append('\n');
                sb.Append(CollectionPage.IsFaintLine(lines[i]) ? "<color=#8d939e>" + lines[i] + "</color>" : lines[i]);
            }
            return sb.ToString();
        }

        /// <summary>最近幾筆有照片的回憶（新的在前面）。</summary>
        List<MemoryRecord> RecentPhotoMemories(int count)
        {
            var list = new List<MemoryRecord>();
            IReadOnlyList<MemoryRecord> memories = _root.State.Story.Memories;
            for (int i = memories.Count - 1; i >= 0 && list.Count < count; i--)
                if (memories[i] != null && memories[i].kind == nameof(MemoryKind.Photo) && Photo.PhotoAlbum.HasPhotos(memories[i].id)) list.Add(memories[i]);
            return list;
        }

        // ---- collect1：「我們」頁最上面的那一塊（三條量表、今天的變化、說得出口的條件）----

        /// <summary>
        /// 「我們」頁最上面那一塊的文字版（測試照這個檢查；也放在 <see cref="BuildUsText"/> 的【現在】前面）：
        /// 【她和你】、熟悉度／好感／信任和今天的變化、下一個請求「說得出口的條件」還差多少。
        /// </summary>
        public string BuildUsStatusText()
        {
            if (_root == null || _root.State == null) return string.Empty;
            return RelationshipSummary.StatusText(_root.State, CollectionTracker.DayStart(_root.State, UsToday()));
        }

        Texture2D _white;

        /// <summary>畫三條量表（固定在上面、不捲動）；回傳用掉的高度。</summary>
        float DrawStatusBlock(Rect area)
        {
            GameState state = _root.State;
            RelationshipState her = state.Relationships.Get(CharacterIds.Heroine);
            RelationshipValues? start = CollectionTracker.DayStart(state, UsToday());
            RequirementView need = RelationshipSummary.Requirements(state);
            bool confess = need.HasItems && !need.AllMet;
            float y = area.y;
            void Row(string name, int value, int? from, Color color, int gift, int threshold)
            {
                float x = area.x;
                GUI.Label(new Rect(x, y, CollectionSpec.BarNameWidth, CollectionSpec.BarRowHeight), name, _barLabelStyle);
                x += CollectionSpec.BarNameWidth + CollectionSpec.BarGap;
                float barY = y + (CollectionSpec.BarRowHeight - CollectionSpec.BarHeight) / 2f;
                var bar = new Rect(x, barY, CollectionSpec.BarWidth, CollectionSpec.BarHeight);
                Fill(bar, CollectionSpec.BarBackground);
                float ratio = Mathf.Clamp01(value / (float)RelationshipService.MaxValue);
                float giftRatio = Mathf.Clamp01(Mathf.Min(gift, value) / (float)RelationshipService.MaxValue);
                Fill(new Rect(bar.x, bar.y, bar.width * (ratio - giftRatio), bar.height), color);
                if (giftRatio > 0f)
                    Fill(new Rect(bar.x + bar.width * (ratio - giftRatio), bar.y, bar.width * giftRatio, bar.height),
                        new Color(color.r, color.g, color.b, CollectionSpec.GiftAlpha));
                if (threshold > 0)
                {
                    float tx = bar.x + bar.width * Mathf.Clamp01(threshold / (float)RelationshipService.MaxValue);
                    Fill(new Rect(tx - 1f, bar.y - 3f, 2f, bar.height + 6f), CollectionSpec.ThresholdColor);
                }
                x += CollectionSpec.BarWidth + CollectionSpec.BarGap;
                GUI.Label(new Rect(x, y, CollectionSpec.BarNumberWidth, CollectionSpec.BarRowHeight), value.ToString(), _barNumberStyle);
                x += CollectionSpec.BarNumberWidth + CollectionSpec.BarGap;
                if (from != null)
                {
                    int d = value - from.Value;
                    Color old = _barTodayStyle.normal.textColor;
                    _barTodayStyle.normal.textColor = d > 0 ? CollectionSpec.UpColor : d < 0 ? CollectionSpec.DownColor : CollectionSpec.SameColor;
                    GUI.Label(new Rect(x, y, CollectionSpec.BarTodayWidth, CollectionSpec.BarRowHeight), "今天 " + RelationshipSummary.Delta(d), _barTodayStyle);
                    _barTodayStyle.normal.textColor = old;
                }
                y += CollectionSpec.BarRowHeight;
            }
            Row("熟悉度", her.familiarity, start?.Familiarity, CollectionSpec.FamiliarityColor, 0, 0);
            Row("好感", her.affection, start?.Affection, CollectionSpec.AffectionColor, her.giftAffection, confess ? need.AffectionLine : 0);
            Row("信任", her.trust, start?.Trust, CollectionSpec.TrustColor, 0, confess ? need.TrustLine : 0);
            var notes = new List<string>();
            if (her.giftAffection > 0) notes.Add($"淡色：禮物帶來的好感 {her.giftAffection}（她回答任何請求時不看這一部分）");
            if (confess)
            {
                // 圖例一行（「說得出口」的條件是什麼意思），還差多少一行（數字不要被擠到下一行）
                // 一行放得下（內寬約 512、字 14：三十多個字）；請求的名字在下一行（「告白還差：…」）
                notes.Add((need.AffectionLine > 0 || need.TrustLine > 0 ? "細線＝說得出口的條件。" : "說得出口的條件：") + RelationshipSummary.ConditionNote);
                notes.Add($"{need.Name}還差：{RelationshipSummary.RequirementParts(need)}");
            }
            else
            {
                string line = RelationshipSummary.RequirementLine(need);
                if (line.Length > 0) notes.Add(line);
            }
            if (notes.Count > 0)
            {
                string text = string.Join("\n", notes);
                float h = _barNoteStyle.CalcHeight(new GUIContent(text), area.width);
                GUI.Label(new Rect(area.x, y + 2f, area.width, h), text, _barNoteStyle);
                y += h + 4f;
            }
            return y - area.y;
        }

        void Fill(Rect r, Color color)
        {
            if (Event.current.type != EventType.Repaint || r.width <= 0f || r.height <= 0f) return;
            if (_white == null)
            {
                _white = new Texture2D(1, 1);
                _white.SetPixel(0, 0, Color.white);
                _white.Apply();
            }
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(r, _white);
            GUI.color = old;
        }

        /// <summary>
        /// 筆記本那一頁的文字：六類，每一類列出知道的事（你記下來的那一句），不知道的寫「？？？（還有幾件）」。測試也用這個檢查。
        /// 沒有她的事的資料時說一句還沒有內容。
        /// </summary>
        public string BuildNotebookText()
        {
            if (_root == null || _root.State == null) return string.Empty;
            StoryState story = _root.State.Story;
            if (!story.Catalog.HasStoryLayer) return "（還沒有她的事的資料）";
            var sb = new StringBuilder();
            sb.AppendLine($"知道 {story.KnownCount} 件（深的 {story.KnownDeepCount} 件）");
            foreach ((FactCategory category, string name) in NotebookSections)
            {
                int total = story.Catalog.CountIn(category);
                if (total == 0) continue;
                int known = 0;
                sb.AppendLine($"【{name}】");
                foreach (KnownFactRecord record in story.KnownFacts)
                {
                    FactInfo fact = story.Catalog.Fact(record.id);
                    if (fact == null || fact.Category != category) continue;
                    known++;
                    sb.AppendLine("・" + (fact.Note.Length > 0 ? fact.Note : fact.Id) + (record.uses > 0 ? "（用上過）" : string.Empty));
                }
                if (total > known) sb.AppendLine($"・？？？（還有 {total - known} 件）");
            }
            return sb.ToString().TrimEnd();
        }

        /// <summary>相簿那一頁的文字：每一筆回憶的哪一天、標題、那一句話（舊的在上面）。測試也用這個檢查。</summary>
        public string BuildAlbumText()
        {
            if (_root == null || _root.State == null) return string.Empty;
            IReadOnlyList<MemoryRecord> memories = _root.State.Story.Memories;
            if (memories.Count == 0) return "（還沒有回憶。一起去個地方吧）";
            var sb = new StringBuilder();
            foreach (MemoryRecord m in memories) sb.AppendLine(AlbumEntryText(m));
            return sb.ToString().TrimEnd();
        }

        /// <summary>相簿裡一筆回憶的文字：哪一天、標題，下一行是那一句話。</summary>
        static string AlbumEntryText(MemoryRecord m)
        {
            string head = $"第 {m.day + 1} 天　{(m.title.Length > 0 ? m.title : m.id)}";
            return m.text.Length > 0 ? head + "\n　" + m.text : head;
        }

        /// <summary>相簿頁上有照片的回憶有幾筆（旁邊會畫縮圖；測試也用這個檢查）。</summary>
        public int AlbumPhotoRowCount()
        {
            if (_root == null || _root.State == null) return 0;
            int count = 0;
            foreach (MemoryRecord m in _root.State.Story.Memories)
                if (m != null && Photo.PhotoAlbum.HasPhotos(m.id)) count++;
            return count;
        }

        /// <summary>相簿頁最近一次畫的時候，畫出了幾張縮圖（看得到的那幾列；除錯、驗收用）。</summary>
        public int AlbumThumbnailsDrawn { get; private set; }

        const float AlbumThumbWidth = 128f;
        const float AlbumThumbHeight = 72f;
        const float AlbumThumbGap = 10f;
        const float AlbumRowGap = 8f;

        /// <summary>
        /// 相簿頁（第八批的整合）：文字和 <see cref="BuildAlbumText"/> 一樣，一筆回憶一段；有照片的那幾筆左邊畫縮圖
        /// （<see cref="Photo.PhotoAlbum.Thumbnail"/>：用到才讀、有上限的快取；只讀捲到看得到的那幾列）。最上面一行提示相簿的按鍵。
        /// </summary>
        void DrawAlbum(Rect view)
        {
            IReadOnlyList<MemoryRecord> memories = _root.State.Story.Memories;
            if (memories.Count == 0)
            {
                GUI.Label(view, BuildAlbumText(), _textStyle);
                return;
            }
            float width = view.width - 16f;
            bool anyPhoto = AlbumPhotoRowCount() > 0;
            float header = 0f;
            if (anyPhoto)
            {
                header = 28f;
                GUI.Label(new Rect(view.x, view.y, view.width, 24f), "有照片的回憶：按 [V] 打開相簿看大圖", _textStyle);
            }
            _albumHeights.Clear();
            float total = 0f;
            foreach (MemoryRecord m in memories)
            {
                bool photo = Photo.PhotoAlbum.HasPhotos(m.id);
                float textWidth = photo ? width - AlbumThumbWidth - AlbumThumbGap : width;
                float h = _textStyle.CalcHeight(new GUIContent(AlbumEntryText(m)), textWidth);
                if (photo) h = Mathf.Max(h, AlbumThumbHeight);
                _albumHeights.Add(h);
                total += h + AlbumRowGap;
            }
            var area = new Rect(view.x, view.y + header, view.width, view.height - header);
            _scroll = GUI.BeginScrollView(area, _scroll, new Rect(0f, 0f, width, total));
            bool repaint = Event.current.type == EventType.Repaint;
            int drawn = 0;
            float cy = 0f;
            for (int i = 0; i < memories.Count; i++)
            {
                MemoryRecord m = memories[i];
                float h = _albumHeights[i];
                bool photo = Photo.PhotoAlbum.HasPhotos(m.id);
                float tx = 0f;
                if (photo)
                {
                    tx = AlbumThumbWidth + AlbumThumbGap;
                    bool visible = cy + h >= _scroll.y && cy <= _scroll.y + area.height;
                    if (repaint && visible)
                    {
                        var box = new Rect(0f, cy, AlbumThumbWidth, AlbumThumbHeight);
                        Texture2D thumb = Photo.PhotoAlbum.Thumbnail(m.id);
                        if (thumb != null)
                        {
                            GUI.DrawTexture(box, thumb, ScaleMode.ScaleToFit);
                            drawn++;
                        }
                        else
                        {
                            GUI.Box(box, "照片不見了", _cellStyle);
                        }
                    }
                }
                GUI.Label(new Rect(tx, cy, width - tx, h), AlbumEntryText(m), _textStyle);
                cy += h + AlbumRowGap;
            }
            GUI.EndScrollView();
            if (repaint) AlbumThumbnailsDrawn = drawn;
        }

        readonly List<float> _albumHeights = new List<float>();

        // ---- 第八批 thread：「我們」（現在是第幾章、走過的路、下一步）----

        /// <summary>「我們」那一頁的「今天」：通勤中是出發那天（末班車過了午夜也一樣）、星期六是那一天，其他時候是時鐘的日期。</summary>
        int UsToday() => _root.Commute != null && _root.Commute.Today >= 0 ? _root.Commute.Today : _root.State.Clock.Day;

        /// <summary>「第 23 天（第 4 週星期二）」。</summary>
        public static string DayLabel(int day) =>
            $"第 {day + 1} 天（第 {StoryState.WeekOf(day)} 週星期{"一二三四五六日"[(int)GameClock.WeekdayOf(day)]}）";

        ChapterInfo UsChapter() => StoryChapters.For(_root.State.Relationships.StageOf(CharacterIds.Heroine));

        /// <summary>「我們」那一頁最上面：現在的章（第幾章〈名字〉）、副標、今天和她現在是什麼。</summary>
        public string UsHeader()
        {
            if (_root == null || _root.State == null) return string.Empty;
            ChapterInfo chapter = UsChapter();
            return $"{chapter.Number}〈{chapter.Title}〉\n{UsSubline(chapter)}";
        }

        string UsSubline(ChapterInfo chapter) => $"{chapter.Subtitle}\n今天：{DayLabel(UsToday())}　她：{chapter.StageName}";

        /// <summary>
        /// 「我們」那一頁的內容：現在（這一章是什麼樣子）、走過的路（每一個跨過的階段一行、哪一天）、下一步（你心裡的話，一到三行，全部用字）、
        /// 最近的回憶（標題；全部在相簿）、接下來的日子（日曆上你知道的日子、星期六的約；她的生日要先知道是哪天才有）。
        /// </summary>
        public string UsBody()
        {
            if (_root == null || _root.State == null) return string.Empty;
            GameState state = _root.State;
            ChapterInfo chapter = UsChapter();
            int today = UsToday();
            var sb = new StringBuilder();
            sb.AppendLine("【現在】");
            sb.AppendLine(chapter.Now);
            List<ChapterMilestone> road = StoryChapters.Timeline(state);
            if (road.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("【走過的路】");
                foreach (ChapterMilestone m in road) sb.AppendLine("・" + (m.Day >= 0 ? DayLabel(m.Day) + "　" : string.Empty) + m.Line);
            }
            sb.AppendLine();
            sb.AppendLine("【下一步】");
            foreach (string line in StoryChapters.NextStepLines(state, today)) sb.AppendLine("・" + line);
            List<string> recent = RecentMemoryTitles(3);
            if (recent.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("【最近的回憶】（全部在相簿）");
                sb.AppendLine("・" + string.Join("、", recent));
            }
            List<string> days = UpcomingDays(today, 14, 3);
            if (days.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("【接下來的日子】");
                foreach (string line in days) sb.AppendLine("・" + line);
            }
            return sb.ToString().TrimEnd();
        }

        /// <summary>「我們」那一頁的全部文字（上面的三行＋數值那一塊（collect1）＋內容）。測試也用這個檢查。</summary>
        public string BuildUsText()
        {
            if (_root == null || _root.State == null) return string.Empty;
            return UsHeader() + "\n\n" + BuildUsStatusText() + "\n\n" + UsBody();
        }

        /// <summary>最近的幾筆回憶的標題（新的在前面：照哪一天，同一天照留下的順序）。</summary>
        List<string> RecentMemoryTitles(int count)
        {
            var recent = new List<(int day, int order, string title)>();
            IReadOnlyList<MemoryRecord> memories = _root.State.Story.Memories;
            for (int i = 0; i < memories.Count; i++)
            {
                MemoryRecord m = memories[i];
                if (m != null) recent.Add((m.day, i, m.title.Length > 0 ? m.title : m.id));
            }
            recent.Sort((a, b) => a.day != b.day ? b.day.CompareTo(a.day) : b.order.CompareTo(a.order));
            var titles = new List<string>();
            for (int i = 0; i < recent.Count && titles.Count < count; i++) titles.Add(recent[i].title);
            return titles;
        }

        /// <summary>
        /// 接下來 days 天裡日曆上的日子（照日曆頁的規則：特展、上映大家都知道；她的生日要先知道）和星期六的約，最多 max 行。
        /// 連續好幾天都是同一件事（水母特展一整週）時寫成一行：「星期一到星期六（第 36～41 天）：水族館的特展」。
        /// </summary>
        List<string> UpcomingDays(int today, int days, int max)
        {
            var lines = new List<string>();
            StoryState story = _root.State.Story;
            int runStart = -1, runEnd = -1;
            string runText = null;
            void Flush()
            {
                if (runText == null) return;
                string when = runStart == runEnd
                    ? $"星期{WeekdayChar(runStart)}（第 {runStart + 1} 天）"
                    : $"星期{WeekdayChar(runStart)}到星期{WeekdayChar(runEnd)}（第 {runStart + 1}～{runEnd + 1} 天）";
                bool includesToday = today >= runStart && today <= runEnd;
                lines.Add(when + (includesToday ? "【今天】" : string.Empty) + "：" + runText);
                runText = null;
            }
            for (int day = Mathf.Max(0, today); day < today + days; day++)
            {
                var items = new List<string>();
                foreach (CalendarDayInfo d in story.CalendarOn(day))
                    if (story.KnowsAbout(d)) items.Add(CalendarName(d));
                if (story.HasSaturdayPlan(day)) items.Add("和她去" + (_root.Commute != null ? _root.Commute.VenueName(story.SaturdayPlanVenue) : story.SaturdayPlanVenue));
                string text = items.Count > 0 ? string.Join("、", items) : null;
                if (text != null && text == runText && day == runEnd + 1)
                {
                    runEnd = day;
                    continue;
                }
                Flush();
                if (lines.Count >= max) break;
                if (text == null) continue;
                runText = text;
                runStart = runEnd = day;
            }
            if (lines.Count < max) Flush();
            return lines;
        }

        static char WeekdayChar(int day) => "一二三四五六日"[(int)GameClock.WeekdayOf(day)];

        /// <summary>標題下面那一行：每一頁的名字（現在這一頁加括號）和按鍵（← → 換頁、Tab 關閉）。</summary>
        public string PageTabs()
        {
            var sb = new StringBuilder("← ");
            for (int i = 0; i < PageNames.Length; i++)
            {
                if (i > 0) sb.Append('　');
                sb.Append(i == (int)CurrentPage ? "［" + PageNames[i] + "］" : PageNames[i]);
            }
            sb.Append(" →　Tab 關閉");
            return sb.ToString();
        }

        /// <summary>「我們」那一頁：章的名字用大一點的字，副標和今天用淡一點的字，內容可以捲。文字和 <see cref="BuildUsText"/> 一樣。</summary>
        void DrawUs(Rect view)
        {
            ChapterInfo chapter = UsChapter();
            float y = view.y;
            string head = $"{chapter.Number}〈{chapter.Title}〉";
            float h = _chapterStyle.CalcHeight(new GUIContent(head), view.width);
            GUI.Label(new Rect(view.x, y, view.width, h), head, _chapterStyle);
            y += h + 2f;
            string sub = UsSubline(chapter);
            h = _subtleStyle.CalcHeight(new GUIContent(sub), view.width);
            GUI.Label(new Rect(view.x, y, view.width, h), sub, _subtleStyle);
            y += h + 8f;
            // collect1：三條量表固定在上面（打開手機就看得到），下面的內容照舊可以捲
            y += DrawStatusBlock(new Rect(view.x, y, view.width - 16f, 200f)) + 8f;
            string body = UsBody();
            var area = new Rect(view.x, y, view.width, Mathf.Max(40f, view.yMax - y));
            float bh = _textStyle.CalcHeight(new GUIContent(body), area.width - 16f);
            _scroll = GUI.BeginScrollView(area, _scroll, new Rect(0f, 0f, area.width - 16f, bh));
            GUI.Label(new Rect(0f, 0f, area.width - 16f, bh), body, _textStyle);
            GUI.EndScrollView();
        }

        /// <summary>每一頁標題旁邊的那一行：錢包。</summary>
        public string WalletLine() => _root != null && _root.State != null ? "錢包 " + CommuteLoop.Yen(_root.State.Story.Money) : string.Empty;

        // ---- 第八批第三波（flow）：包包、日曆、星期六的約、傳訊息約她 ----

        /// <summary>包包那一頁的文字：買了（或夾到）還沒送的東西。測試也用這個檢查。</summary>
        public string BuildBagText()
        {
            if (_root == null || _root.State == null) return string.Empty;
            StoryState story = _root.State.Story;
            if (story.Inventory.Count == 0) return FlowTexts.BagEmpty;
            var sb = new StringBuilder();
            sb.AppendLine($"準備好的東西 {story.Inventory.Count} 樣：");
            foreach (string id in story.Inventory)
            {
                ItemInfo item = story.Catalog.Item(id);
                sb.AppendLine("・" + (item != null ? item.Name : id));
            }
            sb.AppendLine("（約會時做完一件事之後、送她到路口的時候，可以拿給她）");
            return sb.ToString().TrimEnd();
        }

        /// <summary>星期六的約那一行（「星期六（第 N 天）：和她去海邊」）；沒有約是空字串。</summary>
        public string SaturdayPlanLine()
        {
            if (_root == null || _root.State == null) return string.Empty;
            StoryState story = _root.State.Story;
            if (story.SaturdayPlanDay < _root.State.Clock.Day) return string.Empty;
            string venue = _root.Commute != null ? _root.Commute.VenueName(story.SaturdayPlanVenue) : story.SaturdayPlanVenue;
            return FlowTexts.PlanLine(story.SaturdayPlanDay, venue);
        }

        /// <summary>
        /// 日曆那一頁的文字：這一週和下一週（星期一到星期六）有日子的那幾天——特展、電影上映大家都知道；她的生日要先知道（KnowsAbout）——
        /// 和星期六的約。測試也用這個檢查。
        /// </summary>
        public string BuildCalendarText()
        {
            if (_root == null || _root.State == null) return string.Empty;
            StoryState story = _root.State.Story;
            int today = _root.State.Clock.Day;
            int monday = today - (int)GameClock.WeekdayOf(today);
            var sb = new StringBuilder();
            for (int week = 0; week < 2; week++)
            {
                int start = monday + week * 7;
                sb.AppendLine(week == 0 ? $"這一週（第 {StoryState.WeekOf(start)} 週）" : $"下一週（第 {StoryState.WeekOf(start)} 週）");
                int lines = 0;
                for (int day = start; day < start + 6; day++)
                {
                    var items = new List<string>();
                    foreach (CalendarDayInfo d in story.CalendarOn(day))
                        if (story.KnowsAbout(d)) items.Add(CalendarName(d));
                    if (story.HasSaturdayPlan(day)) items.Add("和她去" + (_root.Commute != null ? _root.Commute.VenueName(story.SaturdayPlanVenue) : story.SaturdayPlanVenue));
                    if (items.Count == 0) continue;
                    lines++;
                    sb.AppendLine($"・星期{"一二三四五六日"[(int)GameClock.WeekdayOf(day)]}（第 {day + 1} 天）{(day == today ? "【今天】" : string.Empty)}：{string.Join("、", items)}");
                }
                if (lines == 0) sb.AppendLine("・（沒有特別的日子）");
            }
            return sb.ToString().TrimEnd();
        }

        /// <summary>日曆上的日子給人看的名稱。</summary>
        string CalendarName(CalendarDayInfo d)
        {
            string venue = _root.Commute != null && d.Venue.Length > 0 ? _root.Commute.VenueName(d.Venue) : d.Venue;
            switch (d.Kind)
            {
                case CalendarKind.Birthday: return "她的生日";
                case CalendarKind.Exhibit: return $"{venue}的特展";
                default: return $"{venue}：她想看的電影上映";
            }
        }

        /// <summary>
        /// 現在能不能用手機問她這個星期六有沒有空（交換聯絡方式之後、平日、一天一次、這個星期六還沒約、沒有事件和對話在進行）；不行時回傳原因。
        /// 沒有「她的事」的資料時一律不行（星期六照舊跳過）。
        /// </summary>
        public string WhyCannotAskSaturday()
        {
            if (_root == null || _root.State == null || _root.Events == null) return "遊戲還沒準備好";
            GameState state = _root.State;
            if (!state.Story.RequirementsActive) return "沒有她的事的資料";
            if (state.Relationships.StageOf(CharacterIds.Heroine) < RelationshipStage.Friends) return "還沒交換聯絡方式";
            if (!state.Route.CanShareTrain(CharacterIds.Heroine)) return "她現在不回你的訊息";
            int day = _root.Events.Today;
            Weekday weekday = GameClock.WeekdayOf(day);
            if (weekday == Weekday.Saturday || weekday == Weekday.Sunday) return "今天是週末；下一個星期六，星期一之後再約";
            if (state.Story.HasSaturdayPlan(StoryState.ComingSaturday(day))) return "這個星期六已經約好了";
            if (state.ActiveEvent != null || (_root.Dialogue != null && _root.Dialogue.IsRunning)) return "現在正在說話";
            // 畫面上有別的選單（櫃位、出站時要不要去百貨…）：同一個對話框不能同時是兩個選單。選班次的選單例外：傳訊息時先收起來，說完再出現
            bool choosing = _root.Dialogue != null && _root.Dialogue.View != null && _root.Dialogue.View.IsChoosing;
            if (choosing && (_root.Commute == null || _root.Commute.Phase != CommutePhase.ChooseDeparture)) return "畫面上的選單還開著，先選好再傳";
            foreach (EventFireRecord r in state.Events.History)
                if (r.eventId == FlowPhoneSaturdayEvent.EventId && r.day == day) return "今天已經傳過了";
            return null;
        }

        /// <summary>用手機問她這個星期六有沒有空（走和車上聊天時一樣的同意請求）。不行時回傳 false 和原因。</summary>
        public bool AskSaturdayByMessage(out string why)
        {
            why = WhyCannotAskSaturday();
            if (why != null) return false;
            IsOpen = false;
            // 選班次的畫面上傳：選單先收起來（事件說完之後通勤流程會再擺出來；沒開始成功也一樣，下一幀就回來）
            if (_root.Commute != null) _root.Commute.SuspendDepartureMenu();
            return _root.Events.TryStartScripted(FlowPhoneSaturdayEvent.Definition, typeof(FlowPhoneSaturdayEvent), null, out why);
        }

        public void Toggle()
        {
            IsOpen = !IsOpen;
            if (!IsOpen) LeaveKeepsakes(); // collect1：關手機也算離開收藏頁
            // 打開的時候：有可以回的訊息，就先翻到「訊息」那一頁（第一頁是「我們」，不然回訊息要先多按一下）。
            // 其他時候留在上次看的那一頁。
            if (IsOpen && WhyCannotReply() == null) ShowPage(Page.Messages);
        }

        /// <summary>她今天傳來的最後一則訊息；沒有就是空字串。「今天」是時鐘的日期（選班次時就是今天）。</summary>
        public string TodaysMessage()
        {
            if (_root == null || _root.State == null) return string.Empty;
            GameState state = _root.State;
            string text = string.Empty;
            foreach (PhoneMessage m in state.Phone.Messages)
                if (m.day == state.Clock.Day && m.from == CharacterIds.Heroine) text = m.text;
            return text;
        }

        /// <summary>選班次時畫面上顯示的那一行（今天有她的訊息才有）。</summary>
        public string Banner()
        {
            if (_root == null || _root.Commute == null || _root.Commute.Phase != CommutePhase.ChooseDeparture) return string.Empty;
            // 第八批 thread：序章（或讀舊存檔補播的那一章）在播的時候，這一行先收起來（不疊在章的標題上）
            if (_root.Commute.ChapterSceneActive) return string.Empty;
            string text = TodaysMessage();
            string banner = text.Length == 0 ? string.Empty : $"她的訊息：「{text}」";
            // 第八批第三波：這個星期六約好了的話，選班次的畫面上也看得到
            string plan = SaturdayPlanLine();
            if (plan.Length > 0) banner = banner.Length == 0 ? plan : banner + "\n" + plan;
            return banner;
        }

        /// <summary>最近的訊息（舊的在上面）。測試也用這個檢查內容。</summary>
        public string BuildMessagesText()
        {
            if (_root == null || _root.State == null) return string.Empty;
            IReadOnlyList<PhoneMessage> messages = _root.State.Phone.Messages;
            if (messages.Count == 0)
                return _root.State.Relationships.StageOf(CharacterIds.Heroine) >= RelationshipStage.Friends
                    ? "（還沒有訊息）"
                    : "（交換聯絡方式之後，她的訊息會出現在這裡）";
            var sb = new StringBuilder();
            for (int i = Mathf.Max(0, messages.Count - MessagesShown); i < messages.Count; i++)
            {
                PhoneMessage m = messages[i];
                sb.AppendLine($"第 {m.day + 1} 天　她：{m.text}");
            }
            return sb.ToString().TrimEnd();
        }

        /// <summary>通勤筆記的一格：這個星期幾、這一班，「遇到幾次／搭過幾次」；沒搭過是「—」。</summary>
        public string NotebookCell(Weekday weekday, string departureId)
        {
            if (_root == null || _root.State == null) return "—";
            _root.State.Phone.Tally(weekday, departureId, out int rides, out int met);
            return rides == 0 ? "—" : $"{met}／{rides}";
        }

        void OnGUI()
        {
            if (_root == null || _root.State == null) return;
            EnsureStyles();
            Vector2 screen = UiScale.Apply();

            string banner = Banner();
            if (banner.Length > 0)
            {
                float bw = Mathf.Min(900f, screen.x - 40f);
                float bh = _bannerStyle.CalcHeight(new GUIContent(banner), bw);
                GUI.Box(new Rect((screen.x - bw) / 2f, screen.y / 2f - 130f - bh, bw, bh), banner, _bannerStyle);
            }

            if (!IsOpen) return;
            // 第八批 thread：寬一點（520 → 560）；按鍵的說明從標題那一行移到下一行（原本在 4K 175% 的畫面上，標題那一行的「Tab 關閉」被切掉）
            float width = Mathf.Min(560f, screen.x - 40f);
            float height = Mathf.Min(640f, screen.y - 40f);
            float x = screen.x - width - 20f;
            float y = 20f;
            GUI.Box(new Rect(x, y, width, height), GUIContent.none, _panelStyle);
            float inner = width - 32f;
            float cursor = y + 14f;

            GUI.Label(new Rect(x + 16f, cursor, inner, 30f), $"手機・{PageNames[(int)CurrentPage]}　{WalletLine()}", _titleStyle);
            cursor += 32f;
            GUI.Label(new Rect(x + 16f, cursor, inner, 22f), PageTabs(), _tabsStyle);
            cursor += 28f;
            if (CurrentPage == Page.Us)
            {
                DrawUs(new Rect(x + 16f, cursor, inner, y + height - cursor - 14f));
                return;
            }
            if (CurrentPage == Page.Album)
            {
                DrawAlbum(new Rect(x + 16f, cursor, inner, y + height - cursor - 14f));
                return;
            }
            if (CurrentPage == Page.Keepsakes)
            {
                DrawKeepsakes(new Rect(x + 16f, cursor, inner, y + height - cursor - 14f));
                return;
            }
            if (CurrentPage != Page.Messages)
            {
                string text = CurrentPage == Page.Notebook ? BuildNotebookText() : CurrentPage == Page.Album ? BuildAlbumText()
                    : CurrentPage == Page.Bag ? BuildBagText() : BuildCalendarText();
                float th = _textStyle.CalcHeight(new GUIContent(text), inner - 16f);
                Rect view = new Rect(x + 16f, cursor, inner, y + height - cursor - 14f);
                _scroll = GUI.BeginScrollView(view, _scroll, new Rect(0f, 0f, inner - 16f, th));
                GUI.Label(new Rect(0f, 0f, inner - 16f, th), text, _textStyle);
                GUI.EndScrollView();
                return;
            }

            GUI.Label(new Rect(x + 16f, cursor, inner, 26f), "訊息", _titleStyle);
            cursor += 30f;
            string messages = BuildMessagesText();
            float mh = _textStyle.CalcHeight(new GUIContent(messages), inner);
            GUI.Label(new Rect(x + 16f, cursor, inner, mh), messages, _textStyle);
            cursor += mh + 10f;
            // 第八批第三波：星期六的約、傳訊息問她這個星期六有沒有空（交換聯絡方式之後、平日、一天一次）
            string plan = SaturdayPlanLine();
            if (plan.Length > 0)
            {
                GUI.Label(new Rect(x + 16f, cursor, inner, 26f), plan, _textStyle);
                cursor += 28f;
            }
            if (_root.State.Story.RequirementsActive && _root.State.Relationships.StageOf(CharacterIds.Heroine) >= RelationshipStage.Friends)
            {
                string why = WhyCannotAskSaturday();
                GUI.Label(new Rect(x + 16f, cursor, inner, 26f), why == null ? "[M] 傳訊息問她這個星期六有沒有空" : $"（傳訊息約星期六：{why}）", _textStyle);
                cursor += 30f;
                // 第八批 W4-A（日常）：回她昨晚的訊息
                if (_root.State.Story.NightMessageDay >= 0)
                {
                    string replyWhy = WhyCannotReply();
                    GUI.Label(new Rect(x + 16f, cursor, inner, 26f), replyWhy == null ? DailyTexts.ReplyKeyLine : DailyTexts.CannotReply(replyWhy), _textStyle);
                    cursor += 30f;
                }
            }
            cursor += 8f;

            Timetable timetable = _root.Commute != null ? _root.Commute.Timetable : null;
            if (timetable == null) return;
            GUI.Label(new Rect(x + 16f, cursor, inner, 26f), "通勤筆記（遇到她／搭過，依星期幾）", _titleStyle);
            cursor += 32f;
            const float firstColumn = 92f;
            float column = (inner - firstColumn) / Mathf.Max(1, timetable.Departures.Count);
            for (int i = 0; i < timetable.Departures.Count; i++)
                GUI.Label(new Rect(x + 16f + firstColumn + column * i, cursor, column, 24f),
                    GameClock.Format(timetable.Departures[i].departureMinute), _cellStyle);
            cursor += 26f;
            Weekday today = _root.State.Clock.Weekday;
            foreach (Weekday weekday in new[] { Weekday.Monday, Weekday.Tuesday, Weekday.Wednesday, Weekday.Thursday, Weekday.Friday })
            {
                string name = "星期" + "一二三四五"[(int)weekday] + (weekday == today ? " ◀" : "");
                GUI.Label(new Rect(x + 16f, cursor, firstColumn, 24f), name, _textStyle);
                for (int i = 0; i < timetable.Departures.Count; i++)
                    GUI.Label(new Rect(x + 16f + firstColumn + column * i, cursor, column, 24f),
                        NotebookCell(weekday, timetable.Departures[i].id), _cellStyle);
                cursor += 26f;
            }
        }

        void EnsureStyles()
        {
            if (_panelStyle != null) return;
            var background = new Texture2D(1, 1);
            background.SetPixel(0, 0, new Color(0.05f, 0.06f, 0.09f, 0.9f));
            background.Apply();
            _panelStyle = new GUIStyle(GUI.skin.box);
            _panelStyle.normal.background = background;
            _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 19, fontStyle = FontStyle.Bold };
            _titleStyle.normal.textColor = new Color(1f, 0.85f, 0.55f);
            _textStyle = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true };
            _textStyle.normal.textColor = Color.white;
            _cellStyle = new GUIStyle(_textStyle) { alignment = TextAnchor.MiddleCenter, wordWrap = false, fontSize = 16 };
            _bannerStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 20,
                wordWrap = true,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(16, 16, 10, 10),
            };
            _bannerStyle.normal.background = background;
            _chapterStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, wordWrap = true };
            _chapterStyle.normal.textColor = new Color(1f, 0.85f, 0.55f);
            _subtleStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true };
            _subtleStyle.normal.textColor = new Color(0.8f, 0.83f, 0.9f);
            _tabsStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = false, clipping = TextClipping.Clip };
            _tabsStyle.normal.textColor = new Color(0.72f, 0.75f, 0.82f);
            _bannerStyle.normal.textColor = new Color(1f, 0.95f, 0.8f);
            // collect1：收藏頁（很淡的那幾行用 rich text 上色）、「我們」頁的量表
            _richStyle = new GUIStyle(_textStyle) { richText = true };
            _barLabelStyle = new GUIStyle(_textStyle) { fontSize = 15, wordWrap = false, alignment = TextAnchor.MiddleLeft };
            _barNumberStyle = new GUIStyle(_textStyle) { fontSize = 16, wordWrap = false, alignment = TextAnchor.MiddleRight, fontStyle = FontStyle.Bold };
            _barTodayStyle = new GUIStyle(_textStyle) { fontSize = 14, wordWrap = false, alignment = TextAnchor.MiddleLeft };
            _barNoteStyle = new GUIStyle(_textStyle) { fontSize = 14, wordWrap = true };
            _barNoteStyle.normal.textColor = new Color(0.8f, 0.83f, 0.9f);
        }
    }
}
