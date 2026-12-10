using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Homebound.Core;

namespace Homebound.Runtime.Photo
{
    /// <summary>
    /// 相簿的公開介面（第八批 W3-C）：手機的相簿頁（PhoneView，另一位幫手在改）和流程只需要這幾個。
    /// <list type="bullet">
    /// <item><see cref="HasPhotos"/>：這一筆回憶底下有沒有照片（檔案被刪掉的也算有：打開會看到「照片不見了」的灰格子）。</item>
    /// <item><see cref="Thumbnail"/>：這一筆回憶的縮圖（第一張還在的照片，320×180；沒有是 null）。用到才讀，有上限的快取，不要自己 Destroy。</item>
    /// <item><see cref="Open"/>：打開全螢幕的相簿，跳到這一組（null：從最新的一組開始）。不在對話、不在拍照模式、不是 VR 時才打得開。</item>
    /// </list>
    /// 合併時手機的相簿頁可以這樣接：照片的回憶（kind 是 Photo）那一行旁邊畫 <c>PhotoAlbum.Thumbnail(m.id)</c>，按 Enter 呼叫 <c>PhotoAlbum.Open(m.id)</c>。
    /// 在那之前，相簿用自己的按鍵打開（桌面 V）。
    /// </summary>
    public static class PhotoAlbum
    {
        /// <summary>這一筆回憶底下有沒有照片的紀錄。</summary>
        public static bool HasPhotos(string memoryId) => !string.IsNullOrEmpty(memoryId) && PhotoStore.EntriesFor(memoryId).Count > 0;

        /// <summary>這一筆回憶的縮圖（第一張還在的照片）；沒有是 null。</summary>
        public static Texture2D Thumbnail(string memoryId)
        {
            foreach (PhotoEntry entry in PhotoStore.EntriesFor(memoryId))
            {
                Texture2D texture = PhotoThumbnails.Get(entry, loadNow: true);
                if (texture != null) return texture;
            }
            return null;
        }

        /// <summary>打開全螢幕的相簿、跳到這一組（null：最新的一組）。打不開（對話中、拍照中、VR、沒有遊戲）時回傳 false。</summary>
        public static bool Open(string memoryId = null)
        {
            PhotoMode mode = PhotoMode.Current;
            return mode != null && mode.OpenAlbum(memoryId, out _);
        }

        /// <summary>相簿現在是不是開著。</summary>
        public static bool IsOpen => PhotoMode.Current != null && PhotoMode.Current.AlbumOpen;

        /// <summary>
        /// 這份存檔的合照，一次約會一組（相簿的縮圖牆用；第八批 collect2）。<b>不是回憶</b>：這裡做出來的 <see cref="MemoryRecord"/> 只是給畫面用的標題，
        /// 不會加進她的事。大頭貼在那次約會的照片回憶裡，不另外列。
        /// </summary>
        public static List<MemoryRecord> DuoGroups(GameState state)
        {
            var list = new List<MemoryRecord>();
            if (state == null) return list;
            var seen = new HashSet<string>();
            foreach (DuoRecord d in state.Collection.Duo)
            {
                if (d == null || string.IsNullOrEmpty(d.group) || !d.group.StartsWith(PhotoStore.DuoPrefix, StringComparison.Ordinal) || !seen.Add(d.group)) continue;
                string venue = PhotoSession.VenueTitle(state.Story, d.venue);
                list.Add(new MemoryRecord { id = d.group, day = d.day, kind = PhotoAlbumView.DuoGroupKind, venue = d.venue, title = string.Format(PhotoTexts.DuoAlbumGroup, venue), text = string.Empty });
            }
            return list;
        }

        /// <summary>這份存檔裡照片的回憶（照留下的順序：舊的在前面）。</summary>
        public static List<MemoryRecord> PhotoMemories(StoryState story)
        {
            var list = new List<MemoryRecord>();
            if (story == null) return list;
            string photo = MemoryKind.Photo.ToString();
            foreach (MemoryRecord m in story.Memories)
                if (m != null && m.kind == photo) list.Add(m);
            return list;
        }
    }

    /// <summary>
    /// 縮圖的快取：用到才讀（縮圖檔，沒有的話從照片縮一張存起來），最多 <see cref="PhotoSpec.ThumbnailCacheSize"/> 張，
    /// 最久沒用的先丟掉。照片被刪掉、資料夾換了的時候，不在的那幾張自動拿掉。
    /// </summary>
    public static class PhotoThumbnails
    {
        static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();
        static readonly LinkedList<string> Order = new LinkedList<string>();
        static bool s_hooked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Cache.Clear();
            Order.Clear();
            s_hooked = false;
        }

        public static int Count => Cache.Count;

        /// <summary>這張照片的縮圖。loadNow = false 時只看快取（還沒讀過就回傳 null，畫面先畫「讀取中」）。</summary>
        public static Texture2D Get(PhotoEntry entry, bool loadNow)
        {
            if (entry == null) return null;
            Hook();
            string key = PhotoStore.ThumbPath(entry.thumb);
            if (Cache.TryGetValue(key, out Texture2D cached) && cached != null)
            {
                Order.Remove(key);
                Order.AddFirst(key);
                return cached;
            }
            if (!loadNow) return null;
            Texture2D texture = Load(entry, key);
            if (texture == null) return null;
            Cache[key] = texture;
            Order.AddFirst(key);
            while (Order.Count > PhotoSpec.ThumbnailCacheSize)
            {
                string last = Order.Last.Value;
                Order.RemoveLast();
                if (Cache.TryGetValue(last, out Texture2D old) && old != null) UnityEngine.Object.Destroy(old);
                Cache.Remove(last);
            }
            return texture;
        }

        /// <summary>讀縮圖檔；沒有縮圖（或縮圖壞了）、只有照片時，從照片縮一張（存起來，下次直接讀）。都沒有回傳 null。</summary>
        static Texture2D Load(PhotoEntry entry, string thumbPath)
        {
            try
            {
                if (File.Exists(thumbPath))
                {
                    Texture2D saved = Decode(File.ReadAllBytes(thumbPath), "縮圖 " + entry.thumb);
                    if (saved != null) return saved;
                }
                string photoPath = PhotoStore.FullPath(entry.file);
                if (!File.Exists(photoPath)) return null;
                Texture2D full = Decode(File.ReadAllBytes(photoPath), entry.file);
                if (full == null) return null;
                var rt = new RenderTexture(PhotoSpec.ThumbWidth, PhotoSpec.ThumbHeight, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                rt.Create();
                var source = RenderTexture.GetTemporary(full.width, full.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(full, source);
                PhotoCapture.Downscale(source, rt);
                RenderTexture.ReleaseTemporary(source);
                UnityEngine.Object.Destroy(full);
                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = rt;
                var thumb = new Texture2D(PhotoSpec.ThumbWidth, PhotoSpec.ThumbHeight, TextureFormat.RGBA32, false) { name = "縮圖 " + entry.thumb, hideFlags = HideFlags.DontSave };
                thumb.ReadPixels(new Rect(0, 0, PhotoSpec.ThumbWidth, PhotoSpec.ThumbHeight), 0, 0);
                thumb.Apply(false, false);
                RenderTexture.active = previous;
                rt.Release();
                UnityEngine.Object.Destroy(rt);
                if (PhotoStore.WritesAllowed(out _))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(thumbPath));
                    File.WriteAllBytes(thumbPath, thumb.EncodeToPNG());
                }
                return thumb;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[拍照] 縮圖讀不到（{entry.file}）：{e.Message}");
                return null;
            }
        }

        /// <summary>PNG → 貼圖（讀不懂回傳 null）。</summary>
        public static Texture2D Decode(byte[] bytes, string name)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = name, hideFlags = HideFlags.DontSave };
            if (bytes != null && texture.LoadImage(bytes, markNonReadable: false)) return texture;
            UnityEngine.Object.Destroy(texture);
            return null;
        }

        static void Hook()
        {
            if (s_hooked) return;
            s_hooked = true;
            PhotoStore.Changed += DropMissing;
        }

        /// <summary>照片改了：檔案已經不在的那幾張從快取拿掉。</summary>
        static void DropMissing()
        {
            var gone = new List<string>();
            foreach (KeyValuePair<string, Texture2D> pair in Cache)
                if (pair.Value == null || !File.Exists(pair.Key)) gone.Add(pair.Key);
            foreach (string key in gone)
            {
                if (Cache.TryGetValue(key, out Texture2D texture) && texture != null) UnityEngine.Object.Destroy(texture);
                Cache.Remove(key);
                Order.Remove(key);
            }
        }

        /// <summary>全部丟掉（離開遊戲、測試）。</summary>
        public static void Clear()
        {
            foreach (Texture2D texture in Cache.Values)
                if (texture != null) UnityEngine.Object.Destroy(texture);
            Cache.Clear();
            Order.Clear();
        }
    }
}
