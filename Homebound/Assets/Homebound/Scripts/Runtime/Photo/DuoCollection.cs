using System.Collections.Generic;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Collection;

namespace Homebound.Runtime.Photo
{
    /// <summary>
    /// 合照和收藏、手機接起來的地方（第八批 collect2；設計第 2.2、6.5 節）。
    /// <list type="bullet">
    /// <item>合照的紀錄寫在存檔的 <c>SaveData.collection.duo</c>（<see cref="CollectionState.RecordDuo"/>：一次約會、一種一筆，記張數）；
    /// <b>不是回憶</b>、不算進告白要的筆數、不碰任何數值。</item>
    /// <item>收藏：拍成哪一種、在哪裡，就收進合照的那一樣（<see cref="DuoSpec.Keepsakes"/>；大頭貼的一半在 Activities.yarn 撕成兩半的那一段）。
    /// 提示照收藏原本的做法（<see cref="CollectionTracker.Obtained"/>：排隊、等對話結束才出）。</item>
    /// <item>那天晚上的訊息：自拍是你的手機（你傳給她，她回一句）、請人拍是她的手機（她傳給你）。她回家之後才傳（約會結束、她不在了，或換了一天）。</item>
    /// </list>
    /// </summary>
    public static class DuoCollection
    {
        /// <summary>這一張存在哪一組：大頭貼照舊是這次約會的照片回憶（photo_d…）；其他是這次約會的合照（duo_d…）。</summary>
        public static string GroupFor(DuoKind kind, int day, string venue) =>
            kind == DuoKind.Booth ? PhotoStore.MemoryIdFor(day, venue) : PhotoStore.DuoGroupFor(day, venue);

        /// <summary>
        /// 第一張之前：大頭貼要有這次約會的照片回憶（拍貼機原本的樣子）；這份存檔第一次有這一組合照時，資料夾裡同一組舊的照片（別的存檔留下的）先收走。
        /// </summary>
        public static void BeforeFirstShot(GameState state, DuoKind kind, int day, string venue, string group, string line)
        {
            StoryState story = state.Story;
            if (kind == DuoKind.Booth)
            {
                if (story.HasMemory(group)) return;
                PhotoStore.ResetMemory(group);
                story.AddGeneratedMemory(group, MemoryKind.Photo, day, venue, PhotoSession.MemoryTitle(story, venue), line);
                return;
            }
            foreach (DuoRecord d in state.Collection.Duo)
                if (d.group == group) return;
            PhotoStore.ResetMemory(group);
        }

        /// <summary>拍了一張：記合照的紀錄、收藏（第一次才收）、那天晚上的訊息。</summary>
        public static void Record(GameState state, DuoKind kind, int day, string venue, string group)
        {
            bool firstOfKindToday = !TookToday(state, kind, day, venue);
            state.Collection.RecordDuo(group, day, venue, DuoSpec.KindName(kind));
            if (CollectionContent.ActiveFor(state))
                foreach (DuoKeepsakeRule rule in DuoSpec.Keepsakes)
                {
                    if (rule.Kind != kind) continue;
                    if (rule.Venue.Length > 0 && rule.Venue != venue) continue;
                    if (rule.MemoryToday.Length > 0 && !MemoryOn(state.Story, rule.MemoryToday, day)) continue;
                    if (CollectionContent.Catalog.Keepsake(rule.Id) == null) continue;
                    if (state.Collection.Add(rule.Id, day, venue)) CollectionTracker.Obtained(rule.Id);
                }
            if (firstOfKindToday && kind != DuoKind.Booth) Pending.Add((state, day, kind));
        }

        static bool MemoryOn(StoryState story, string memoryId, int day)
        {
            foreach (MemoryRecord m in story.Memories)
                if (m != null && m.id == memoryId && m.day == day) return true;
            return false;
        }

        /// <summary>這一天、這個去處拍過這一種了沒（kind 是 null：任何一種）。</summary>
        public static bool TookToday(GameState state, DuoKind? kind, int day, string venue)
        {
            if (state == null) return false;
            foreach (DuoRecord d in state.Collection.Duo)
            {
                if (d.day != day || d.count <= 0) continue;
                if (!string.IsNullOrEmpty(venue) && d.venue != venue) continue;
                if (kind.HasValue && d.kind != DuoSpec.KindName(kind.Value)) continue;
                return true;
            }
            return false;
        }

        /// <summary>這個去處有沒有拍過合照（她提議「一起拍一張？」看這個）。</summary>
        public static bool TookAt(GameState state, string venue)
        {
            if (state == null) return false;
            foreach (DuoRecord d in state.Collection.Duo)
                if (d.venue == venue && d.count > 0) return true;
            return false;
        }

        /// <summary>這份存檔的合照（每一組的檔案，舊的在前面；大頭貼在照片回憶那一組，也算）。</summary>
        public static List<PhotoEntry> Entries(GameState state)
        {
            var list = new List<PhotoEntry>();
            if (state == null) return list;
            var groups = new List<string>();
            foreach (DuoRecord d in state.Collection.Duo)
                if (!groups.Contains(d.group)) groups.Add(d.group);
            foreach (string g in groups)
                foreach (PhotoEntry e in PhotoStore.EntriesFor(g))
                    if (e.duo || g.StartsWith(PhotoStore.DuoPrefix, System.StringComparison.Ordinal)) list.Add(e);
            list.Sort((a, b) => a.day != b.day ? a.day.CompareTo(b.day) : string.CompareOrdinal(a.file, b.file));
            return list;
        }

        // ---- 那天晚上的訊息 ----

        static readonly List<(GameState state, int day, DuoKind kind)> Pending = new List<(GameState, int, DuoKind)>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Pending.Clear();

        /// <summary>還沒傳的訊息有幾則（測試用）。</summary>
        public static int PendingCount => Pending.Count;

        /// <summary>
        /// 每一幀（拍照模式呼叫）：約會結束、她回家了（不在這裡），或換了一天，就把那天的訊息放進手機（日期記拍的那一天）。
        /// 交換聯絡方式之前不會有約會，所以不用另外擋。
        /// </summary>
        public static void Tick(GameRoot root)
        {
            if (Pending.Count == 0 || root == null || root.State == null) return;
            GameState state = root.State;
            for (int i = Pending.Count - 1; i >= 0; i--)
            {
                (GameState s, int day, DuoKind kind) = Pending[i];
                if (s != state)
                {
                    Pending.RemoveAt(i);
                    continue;
                }
                bool dateOver = state.Story.CurrentDate == null;
                Characters.CharacterActor her = Characters.CharacterActor.Find(CharacterIds.Heroine);
                bool sheLeft = her == null || !her.isActiveAndEnabled;
                if (!(dateOver && sheLeft) && CollectionTracker.TodayOf(root) == day) continue;
                Deliver(state, day, kind);
                Pending.RemoveAt(i);
            }
        }

        /// <summary>現在就把還沒傳的訊息放進手機（讀本、測試用）。</summary>
        public static void DeliverNow(GameState state)
        {
            for (int i = Pending.Count - 1; i >= 0; i--)
            {
                if (Pending[i].state != state) continue;
                Deliver(state, Pending[i].day, Pending[i].kind);
                Pending.RemoveAt(i);
            }
        }

        static void Deliver(GameState state, int day, DuoKind kind)
        {
            bool lovers = state.Relationships.StageOf(CharacterIds.Heroine) >= RelationshipStage.Lovers;
            string text = kind == DuoKind.Selfie ? (lovers ? PhotoTexts.DuoSelfieReplyLovers : PhotoTexts.DuoSelfieReply) : PhotoTexts.DuoHelperMessage;
            state.Phone.AddMessage(day, CharacterIds.Heroine, text);
        }
    }
}
