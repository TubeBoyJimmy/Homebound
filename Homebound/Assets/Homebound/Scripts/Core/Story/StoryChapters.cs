using System;
using System.Collections.Generic;

namespace Homebound.Core
{
    /// <summary>一章：一個關係階段（主線的串聯，第八批 thread）。都是給人看的字，沒有規則。</summary>
    public sealed class ChapterInfo
    {
        public ChapterInfo(RelationshipStage stage, string number, string title, string stageName, string subtitle, string now,
            string nextRequest, string milestoneLine)
        {
            Stage = stage;
            Number = number;
            Title = title;
            StageName = stageName;
            Subtitle = subtitle;
            Now = now;
            NextRequest = nextRequest;
            MilestoneLine = milestoneLine;
        }

        public RelationshipStage Stage { get; }
        /// <summary>第幾章（0 是序章）＝關係階段的數字。</summary>
        public int Index => (int)Stage;
        /// <summary>序章、第一章……第五章。</summary>
        public string Number { get; }
        /// <summary>這一章的名字（例如「一則訊息」）。</summary>
        public string Title { get; }
        /// <summary>關係階段的名字（認得臉、點頭之交……戀人；和 CommuteLoop.StageName 一樣）。</summary>
        public string StageName { get; }
        /// <summary>一句副標。</summary>
        public string Subtitle { get; }
        /// <summary>這一章「現在是什麼樣子」的兩三句話（手機「我們」那一頁）。</summary>
        public string Now { get; }
        /// <summary>通往下一章的那個同意請求（greet → talk → exchange_contacts → first_date → confess）；最後一章是空字串。</summary>
        public string NextRequest { get; }
        /// <summary>「走過的路」上，跨進這一章的那一件事（第一次打招呼……）；序章是空字串。</summary>
        public string MilestoneLine { get; }
        /// <summary>這一章的過場在對話檔裡的節點（Dialogue/Story/Chapters.yarn）。</summary>
        public string Node => StoryChapters.NodePrefix + Index;
        /// <summary>「第三章　一則訊息」。</summary>
        public string Heading => Number + "　" + Title;
    }

    /// <summary>下一步缺的是什麼（提示用；只是你心裡的話，不是她的條件，R4）。</summary>
    public enum ChapterNeed
    {
        /// <summary>認得臉：在月台遇到時打聲招呼。</summary>
        Greet,
        /// <summary>點頭之交：等車的時候找她聊聊。</summary>
        Talk,
        /// <summary>知道她的事還太少（MissingFor 是 facts，而且是件數不夠）。</summary>
        Facts,
        /// <summary>件數夠了，缺的是她心裡最深的那幾件（MissingFor 是 facts、深的事不夠）。</summary>
        DeepFacts,
        /// <summary>一起做過的事還不多（MissingFor 是 memories，筆數不夠）。</summary>
        Memories,
        /// <summary>筆數夠了，還沒有（足夠的）她會記一輩子的那種日子（MissingOnlyUnforgettable）。</summary>
        Unforgettable,
        /// <summary>還想多讓她開心（MissingFor 是 affection）。</summary>
        Affection,
        /// <summary>還要一點時間讓她放心（MissingFor 是 trust）。</summary>
        Trust,
        /// <summary>開得了口了（MissingFor 是空字串）：她怎麼回答照舊是她的決定。</summary>
        Ready,
        /// <summary>戀人：沒有下一個請求，一起回家、一起去還沒去過的地方。</summary>
        Together,
        /// <summary>她這幾天在躲你（戒心）：給她一點空間。</summary>
        Distance,
        /// <summary>她已經不搭這條線了（普通結局、壞結局）。</summary>
        Gone,
    }

    /// <summary>離開得了口還有多遠（只用來挑哪一句話；畫面上只有字）。</summary>
    public enum ChapterProgress { Far, Halfway, Near }

    /// <summary>下一步：缺什麼、還差多遠、是哪一個請求。</summary>
    public readonly struct ChapterStep
    {
        public ChapterStep(ChapterNeed need, ChapterProgress progress, string requestId)
        {
            Need = need;
            Progress = progress;
            RequestId = requestId ?? string.Empty;
        }

        public ChapterNeed Need { get; }
        public ChapterProgress Progress { get; }
        public string RequestId { get; }
        public override string ToString() => $"{Need}／{Progress}（{RequestId}）";
    }

    /// <summary>「走過的路」的一行：跨進第幾章、那一件事、哪一天（不知道是 -1）。</summary>
    public readonly struct ChapterMilestone
    {
        public ChapterMilestone(int index, string line, int day)
        {
            Index = index;
            Line = line;
            Day = day;
        }

        public int Index { get; }
        public string Line { get; }
        public int Day { get; }
    }

    /// <summary>
    /// 章（第八批 thread：把現有的東西串成「章」）。一個關係階段一章：序章〈同一扇門〉……第五章〈回家的路〉。
    /// 這裡只有資料和純函式（不依賴 Unity）：章的名字、「現在是什麼樣子」、下一步的提示（你心裡的話）、走過的路。
    /// <list type="bullet">
    /// <item><b>下一步</b>從現有的 <see cref="StoryState.MissingFor"/>、<see cref="StoryState.MissingOnlyUnforgettable"/> 組出來；
    /// 還差多遠用現有的公開數字算比例（例如知道的事 ÷ 需要的件數），分「還差很多／一半／快了」三級，畫面上只有字。</item>
    /// <item><b>R4</b>：這些條件只決定你能不能開口，不是她答應的理由。提示一律寫成你自己的心情（「我對她知道的還太少」），
    /// 不寫成她的條件；開得了口的那一句也一定說「她怎麼回答，都是她的決定」這一類的話。提示裡沒有阿拉伯數字，也沒有「好感」「信任」「熟悉度」。</item>
    /// <item><b>看過了沒、哪一天開始的</b>：用她的旗標（Relationships 的 flag，會存檔），不加存檔欄位：
    /// <see cref="SeenFlag"/>（這一章的過場播過了或略過了）、<see cref="DayFlag"/>（跨進這一章的那一天；階段前進的那一刻記下）。</item>
    /// </list>
    /// 不改任何數值、不改她答不答應的邏輯：這裡只讀。
    /// </summary>
    public static class StoryChapters
    {
        /// <summary>過場的節點名稱的開頭（Chapter_0 … Chapter_5）。</summary>
        public const string NodePrefix = "Chapter_";
        const string FlagPrefix = "chapter_";

        static readonly ChapterInfo[] Chapters =
        {
            new ChapterInfo(RelationshipStage.Recognized, "序章", "同一扇門", "認得臉",
                "每天同一班車、同一扇門，還沒說過一句話。",
                "你們每天搭同一條線回家：公司站到住家站，七站、十五分鐘。她總是站在同一扇門旁邊，靠窗的那一側。你認得她的臉——她大概也認得你。",
                "greet", string.Empty),
            new ChapterInfo(RelationshipStage.Acquaintance, "第一章", "你好", "點頭之交",
                "月台上遇到，會互相點個頭了。",
                "在月台上遇到，你們會互相點個頭、說一聲你好。還沒有真正聊過：她在哪裡上班、每天累不累，都還不知道。",
                "talk", "第一次打招呼"),
            new ChapterInfo(RelationshipStage.Chatting, "第二章", "下次再聊", "聊得來",
                "等車的時候、車上的十五分鐘，開始有話可以說了。",
                "等車的時候、車上的十五分鐘，你們開始有話可以說。她說話很客氣，累的時候句子很短。你對她知道的，還只有一點點。",
                "exchange_contacts", "第一次聊開"),
            new ChapterInfo(RelationshipStage.Friends, "第三章", "一則訊息", "朋友",
                "交換了聯絡方式。下了車，也找得到彼此了。",
                "交換了聯絡方式。她偶爾會傳訊息來，說今天大概幾點下班。下了車之後的她是什麼樣子，你還不太知道。",
                "first_date", "交換了聯絡方式"),
            new ChapterInfo(RelationshipStage.Dating, "第四章", "下車之後", "曖昧",
                "第一次一起去坐坐。回家的路，變長了一點。",
                "下車之後，你們會一起去坐坐；約好的星期六，也會一起出門。她開始說一些，以前不說的事。",
                "confess", "第一次約會"),
            new ChapterInfo(RelationshipStage.Lovers, "第五章", "回家的路", "戀人",
                "說出口了。她也是。",
                "你們會在月台上等對方，一起搭同一班車回家。年底之前，還有很多地方想一起去。",
                string.Empty, "告白，她說她也是"),
        };

        /// <summary>全部的章（序章到第五章，照順序）。</summary>
        public static IReadOnlyList<ChapterInfo> All => Chapters;

        /// <summary>這個階段的那一章。</summary>
        public static ChapterInfo For(RelationshipStage stage)
        {
            int index = Math.Max(0, Math.Min(Chapters.Length - 1, (int)stage));
            return Chapters[index];
        }

        // =====================================================================
        // 旗標（看過了沒、哪一天開始的）
        // =====================================================================

        /// <summary>這一章的過場播過了（或在 VR、測試只看流程時略過了）。</summary>
        public static string SeenFlag(int index) => $"{FlagPrefix}{index}_seen";

        /// <summary>跨進這一章的那一天（day 從 0 算）：階段前進的那一刻記下來。</summary>
        public static string DayFlag(int index, int day) => $"{FlagPrefix}{index}_day_{day}";

        /// <summary>旗標裡記的「跨進第 index 章的那一天」；沒有是 -1（例如這個功能之前的存檔）。</summary>
        public static int ReachedDay(IEnumerable<string> flags, int index)
        {
            if (flags == null) return -1;
            string prefix = $"{FlagPrefix}{index}_day_";
            foreach (string flag in flags)
                if (flag != null && flag.StartsWith(prefix, StringComparison.Ordinal) && int.TryParse(flag.Substring(prefix.Length), out int day) && day >= 0)
                    return day;
            return -1;
        }

        // =====================================================================
        // 下一步
        // =====================================================================

        /// <summary>
        /// 下一步缺什麼（照 <see cref="StoryState.MissingFor"/>：facts、memories、affection、trust 的順序找第一個缺的），還差多遠。
        /// 認得臉、點頭之交沒有多出來的條件：下一步就是打招呼、找她聊聊。戀人沒有下一個請求。她在躲你、已經離開這條線時另外說。
        /// </summary>
        public static ChapterStep NextStep(GameState state)
        {
            if (state == null) return new ChapterStep(ChapterNeed.Greet, ChapterProgress.Far, "greet");
            string heroine = CharacterIds.Heroine;
            Avoidance avoidance = state.Route.AvoidanceOf(heroine);
            if (state.Route.Ending == Ending.Normal || state.Route.Ending == Ending.Bad || avoidance == Avoidance.Gone)
                return new ChapterStep(ChapterNeed.Gone, ChapterProgress.Far, string.Empty);
            if (avoidance != Avoidance.None) return new ChapterStep(ChapterNeed.Distance, ChapterProgress.Far, string.Empty);

            RelationshipState her = state.Relationships.Get(heroine);
            ChapterInfo chapter = For(her.stage);
            switch (her.stage)
            {
                case RelationshipStage.Recognized: return new ChapterStep(ChapterNeed.Greet, ChapterProgress.Far, chapter.NextRequest);
                case RelationshipStage.Acquaintance: return new ChapterStep(ChapterNeed.Talk, ChapterProgress.Far, chapter.NextRequest);
                case RelationshipStage.Lovers: return new ChapterStep(ChapterNeed.Together, ChapterProgress.Far, string.Empty);
            }

            StoryState story = state.Story;
            string request = chapter.NextRequest;
            string missing = story.MissingFor(request);
            MilestoneRequirement req = story.Rules.Requirement(request);
            switch (missing)
            {
                case StoryState.MissingFacts:
                {
                    int need = Math.Min(req != null ? req.facts : 0, story.Catalog.Facts.Count);
                    int deepInCatalog = 0;
                    foreach (FactInfo f in story.Catalog.Facts)
                        if (f.IsDeep) deepInCatalog++;
                    int deepNeed = Math.Min(req != null ? req.deepFacts : 0, deepInCatalog);
                    if (story.KnownCount >= need && story.KnownDeepCount < deepNeed)
                        return new ChapterStep(ChapterNeed.DeepFacts, ProgressOf(story.KnownDeepCount, deepNeed), request);
                    return new ChapterStep(ChapterNeed.Facts, ProgressOf(story.KnownCount, need), request);
                }
                case StoryState.MissingMemories:
                {
                    if (story.MissingOnlyUnforgettable(request))
                    {
                        int need = Math.Min(req != null ? req.unforgettable : 0, story.Catalog.CountMemories(MemoryKind.Unforgettable));
                        return new ChapterStep(ChapterNeed.Unforgettable, ProgressOf(story.CountMemories(MemoryKind.Unforgettable), need), request);
                    }
                    int memories = Math.Min(req != null ? req.memories : 0, story.Catalog.Memories.Count);
                    return new ChapterStep(ChapterNeed.Memories, ProgressOf(story.MilestoneMemoryCount, memories), request);
                }
                case StoryState.MissingAffection:
                    return new ChapterStep(ChapterNeed.Affection, ProgressOf(her.affection, req != null ? req.affection : 0), request);
                case StoryState.MissingTrust:
                    return new ChapterStep(ChapterNeed.Trust, ProgressOf(her.trust, req != null ? req.trust : 0), request);
                default:
                    return new ChapterStep(ChapterNeed.Ready, ChapterProgress.Near, request);
            }
        }

        /// <summary>「還差很多／一半／快了」：have ÷ need 不到一半是還差很多，八成五以上是快了。</summary>
        public static ChapterProgress ProgressOf(int have, int need)
        {
            if (need <= 0) return ChapterProgress.Near;
            double ratio = (double)Math.Max(0, have) / need;
            return ratio >= NearRatio ? ChapterProgress.Near : ratio >= HalfwayRatio ? ChapterProgress.Halfway : ChapterProgress.Far;
        }

        /// <summary>比例到這裡算「一半」、算「快了」（只用來挑哪一句話）。</summary>
        public const double HalfwayRatio = 0.5;
        public const double NearRatio = 0.85;

        /// <summary>現在的下一步（一到三行你心裡的話；第一行是最主要的那一句，當天總結也用它）。day 用來輪流換說法（同一天一樣）。</summary>
        public static IReadOnlyList<string> NextStepLines(GameState state, int day)
        {
            ChapterStep step = NextStep(state);
            int unforgettable = state != null ? state.Story.CountMemories(MemoryKind.Unforgettable) : 0;
            int placesLeft = state != null ? PlacesNotVisited(state.Story) : 0;
            bool storyLayer = state != null && state.Story.RequirementsActive;
            return LinesFor(step, day, unforgettable, placesLeft, storyLayer);
        }

        /// <summary>
        /// 每一種「缺什麼」的那幾行（測試照這個檢查每一種都有、都沒有數字和那幾個詞）。unforgettable：難忘的回憶有幾筆；
        /// placesLeft：資料裡還沒一起去過的去處有幾個（戀人那一章用）；storyLayer：有「她的事」的資料（錢、星期六才有意義）。
        /// </summary>
        public static IReadOnlyList<string> LinesFor(ChapterStep step, int day, int unforgettable, int placesLeft, bool storyLayer)
        {
            var lines = new List<string>();
            switch (step.Need)
            {
                case ChapterNeed.Greet:
                    lines.Add(Pick(day, "下次在月台遇到她，先打聲招呼吧。", "在月台上看到她的時候，先開口說一聲你好吧。"));
                    lines.Add("她常搭哪一班，手機的通勤筆記記得到。");
                    lines.Add("她累的時候，點個頭就好。");
                    break;
                case ChapterNeed.Talk:
                    lines.Add(Pick(day, "等車的時候，找她聊聊吧。", "想在等車的時候，和她多說幾句話。"));
                    lines.Add("月台上、加班晚歸的那一班車上，都遇得到她。");
                    lines.Add("她說今天想放空，就讓她放空。");
                    break;
                case ChapterNeed.Facts:
                    lines.Add(FactsLine(step, day));
                    lines.Add(step.RequestId == "confess"
                        ? "車上、約會的時候，聽她說自己的事。看著她，也會發現一些事。"
                        : "車上可以走到她旁邊找她聊；看著她，也會注意到一些事。");
                    if (step.RequestId == "first_date" && storyLayer && step.Progress != ChapterProgress.Near)
                        lines.Add("約她出去要花錢……星期六，去站前的咖啡廳打個工吧。");
                    break;
                case ChapterNeed.DeepFacts:
                    lines.Add(Pick(day, "她說了很多事。可是她心裡最深的那幾件，還沒聽她說過。",
                        "她總是說「還好啦」。她真正放在心上的事，我還沒聽過幾件。"));
                    lines.Add("這種話，要等她有精神、心情平靜的日子，慢慢聊。");
                    break;
                case ChapterNeed.Memories:
                    lines.Add(step.Progress == ChapterProgress.Far
                        ? Pick(day, "我們一起做過的事，還不多。想和她多去幾個地方。", "除了回家的這段路，我們還沒有一起去過幾個地方。")
                        : step.Progress == ChapterProgress.Halfway
                            ? Pick(day, "一起去過幾個地方了。還想再多一點，只屬於我們兩個的事。", "相簿開始有東西了。想和她再多去幾個地方。")
                            : Pick(day, "相簿快滿一頁了。再一起去一兩個地方吧。", "再多一點……再多一兩個，一起過的日子。"));
                    lines.Add("平日下車之後約她，或者約她這個星期六。");
                    break;
                case ChapterNeed.Unforgettable:
                    lines.Add(unforgettable >= 1
                        ? "那一天，她到現在還會提起。想再給她一次那樣的日子——換一個她會喜歡的地方。"
                        : Pick(day, "一起去過不少地方了。可是，還沒有一天是她會記一輩子的。", "想為她安排一天：照她喜歡的，讓她回家之後還一直想起來。"));
                    lines.Add("挑她喜歡的地方，用上我記得的那些事。");
                    break;
                case ChapterNeed.Affection:
                    lines.Add(Pick(day, "還想再多讓她開心一點。等她想到我的時候會先笑出來，再說那句話。", "她今天笑了幾次？下次，想讓她多笑幾次。"));
                    break;
                case ChapterNeed.Trust:
                    lines.Add(Pick(day, "說好的事，一件一件做到。她不急，我也不急。", "她說不要的時候，好好聽她說。……這種事，是一點一點來的。"));
                    break;
                case ChapterNeed.Ready:
                    lines.Add(ReadyLine(step.RequestId));
                    break;
                case ChapterNeed.Together:
                    lines.Add("和她一起回家。還沒一起去過的地方，慢慢去。");
                    if (storyLayer)
                        lines.Add(placesLeft > 2 ? "還有好幾個地方，沒有一起去過。"
                            : placesLeft > 0 ? "只剩一兩個地方，還沒一起去過。"
                            : "想去的地方都一起去過了。下次，換她挑。");
                    break;
                case ChapterNeed.Distance:
                    lines.Add("她好像需要一點空間。這幾天，不要打擾她。");
                    break;
                default:
                    lines.Add("她已經不搭這條線了。");
                    break;
            }
            return lines;
        }

        static string FactsLine(ChapterStep step, int day)
        {
            switch (step.RequestId)
            {
                case "exchange_contacts":
                    return step.Progress == ChapterProgress.Far
                        ? Pick(day, "想問她要不要交換聯絡方式……可是我對她知道的，還太少。", "她喜歡什麼、在哪裡上班……我知道的還只有一點點。交換聯絡方式，還太早。")
                        : step.Progress == ChapterProgress.Halfway
                            ? Pick(day, "她說過的事，筆記本上慢慢多了起來。再多聊幾次，再問她要不要交換聯絡方式。", "開始知道她是什麼樣的人了。等再熟一點，再問她的聯絡方式。")
                            : Pick(day, "她的事，我已經記了不少。再多聽幾件，就問得出口了——要不要交換聯絡方式。", "再多聊幾次……也許就能問她，要不要交換聯絡方式。");
                case "first_date":
                    return step.Progress == ChapterProgress.Far
                        ? Pick(day, "想約她下車之後去坐坐。可是我對她知道的，還不夠。", "她平常下班之後都去哪裡？我還不知道。約她出去，還太早。")
                        : step.Progress == ChapterProgress.Halfway
                            ? Pick(day, "她喜歡什麼樣的店、幾點要回家……再多認識她一點，再開口約她。", "筆記本上她的事越來越多了。再多聽她說一些，再約她出去。")
                            : Pick(day, "她的事，筆記本快寫滿了。快可以開口約她了。", "再多知道她一點點……就約她下車之後去坐坐吧。");
                default:
                    return step.Progress == ChapterProgress.Far
                        ? Pick(day, "有一句話，想找一天對她說。……可是她的家、她的過去、她怕什麼，我知道的還太少。", "她心裡還有很多話，我還沒聽她說過。那句話，還不是時候。")
                        : step.Progress == ChapterProgress.Halfway
                            ? Pick(day, "她說過的事越來越多了。還想再聽她多說一些，再告訴她那句話。", "一起的時間多了，她說的話也多了。那句話，再等一等。")
                            : Pick(day, "她的事，我已經知道很多了。再多聽幾件……那句話，就說得出口了。", "快了。再多聽她說幾件事。");
            }
        }

        /// <summary>開得了口的那一句：一定帶著「她可以說不」（R4、R6）。</summary>
        static string ReadyLine(string requestId)
        {
            switch (requestId)
            {
                case "exchange_contacts": return "好像可以問她，要不要交換聯絡方式了。……她說要再等等，也沒關係。";
                case "first_date": return "下車之後，約她去站前那家咖啡廳坐坐吧。她說今天不行，就改天。";
                case "confess": return "送她到路口的時候……也許，說得出口了。她怎麼回答，都是她的決定。";
                default: return "下次見到她，就開口吧。她說不要，也沒關係。";
            }
        }

        /// <summary>資料裡還沒一起去過的去處有幾個。</summary>
        public static int PlacesNotVisited(StoryState story)
        {
            if (story == null) return 0;
            int count = 0;
            foreach (VenueInfo venue in story.Catalog.Venues)
                if (!story.Visited(venue.Id)) count++;
            return count;
        }

        static string Pick(int day, params string[] variants)
        {
            if (variants.Length == 0) return string.Empty;
            return variants[((day % variants.Length) + variants.Length) % variants.Length];
        }

        /// <summary>當天總結多的那一段：「〈第三章　一則訊息〉　下一步：……」。</summary>
        public static string SummaryLine(GameState state, int day)
        {
            if (state == null) return string.Empty;
            ChapterInfo chapter = For(state.Relationships.StageOf(CharacterIds.Heroine));
            IReadOnlyList<string> lines = NextStepLines(state, day);
            return $"〈{chapter.Heading}〉　下一步：{(lines.Count > 0 ? lines[0] : string.Empty)}";
        }

        // =====================================================================
        // 走過的路
        // =====================================================================

        /// <summary>
        /// 走過的路：每一個已經跨過的階段一行（第一次打招呼、第一次聊開、交換了聯絡方式、第一次約會、告白）和那一天。
        /// 日子從最可靠的地方拿：跨進那一章時記下的旗標（<see cref="DayFlag"/>）→ 那件事的回憶（first_talk、exchanged_contacts、first_date、confession）
        /// → 第一次約會的紀錄；都沒有就是 -1（畫面上只寫那一句、不寫日子）。第一次約會有紀錄時，後面寫去了哪裡。
        /// </summary>
        public static List<ChapterMilestone> Timeline(GameState state)
        {
            var road = new List<ChapterMilestone>();
            if (state == null) return road;
            RelationshipState her = state.Relationships.Get(CharacterIds.Heroine);
            StoryState story = state.Story;
            for (int index = 1; index <= (int)her.stage && index < Chapters.Length; index++)
            {
                int day = ReachedDay(her.flags, index);
                string line = Chapters[index].MilestoneLine;
                switch (index)
                {
                    case 2:
                        if (day < 0) day = MemoryDay(story, "first_talk");
                        break;
                    case 3:
                        if (day < 0) day = MemoryDay(story, "exchanged_contacts");
                        break;
                    case 4:
                    {
                        if (day < 0) day = MemoryDay(story, "first_date");
                        DateRecord first = FirstDate(story);
                        if (day < 0 && first != null) day = first.day;
                        if (first != null && (day < 0 || first.day >= day))
                        {
                            VenueInfo venue = story.Catalog.Venue(first.venue);
                            string name = venue != null && venue.Name.Length > 0 ? venue.Name : string.Empty;
                            if (name.Length > 0) line += "（" + name + "）";
                        }
                        break;
                    }
                    case 5:
                        if (day < 0) day = MemoryDay(story, "confession");
                        break;
                }
                road.Add(new ChapterMilestone(index, line, day));
            }
            return road;
        }

        static int MemoryDay(StoryState story, string memoryId)
        {
            foreach (MemoryRecord m in story.Memories)
                if (m != null && m.id == memoryId) return m.day;
            return -1;
        }

        static DateRecord FirstDate(StoryState story)
        {
            DateRecord first = null;
            foreach (DateRecord d in story.Dates)
                if (d != null && (first == null || d.day < first.day)) first = d;
            return first;
        }
    }
}
