using System.Collections.Generic;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Menu;

namespace Homebound.Runtime.Photo
{
    /// <summary>
    /// 全螢幕的相簿（第八批 W3-C）：照日期排的縮圖牆（每次約會一組，標題是那一筆回憶的標題和日期，最新的在上面）→
    /// 點一張（或 Enter）放大 → 左右翻 → 刪除（按兩次 Delete）。照片檔不見了的顯示「照片不見了」的灰格子。
    /// 打開時暫停一般的操作、放開游標（可以用滑鼠點），關上時還原。Esc 打開暫停選單時相簿跟著關上。
    /// 只列這份存檔裡有的照片回憶（另一份存檔的照片不會跑進來）。IMGUI 畫（暫時的樣式）。
    /// </summary>
    public sealed class PhotoAlbumView : MonoBehaviour
    {
        /// <summary>縮圖牆裡的一格。</summary>
        public sealed class Cell
        {
            public MemoryRecord Memory;
            /// <summary>null：這一組的照片一張都找不到（整組顯示一格「照片不見了」）。</summary>
            public PhotoEntry Entry;
            public bool Missing;
            public int Group;
        }

        GameRoot _root;
        PhotoKeys _keys;
        PhotoInputHold _hold;
        readonly List<Cell> _cells = new List<Cell>();
        readonly List<(MemoryRecord memory, int first, int count)> _groups = new List<(MemoryRecord, int, int)>();
        int _selected;
        bool _enlarged;
        float _confirmDeleteUntil = -1f;
        string _notice = string.Empty;
        float _noticeAt = -100f;
        Vector2 _scroll;
        Texture2D _full;
        PhotoEntry _fullEntry;
        bool _restoreCursorLock;
        bool _dirty = true;
        int _openedFrame = -1;
        // 上一次畫面上看得到的格子（OnGUI 算的；還沒畫過是 -1）
        int _visibleFirst = -1;
        int _visibleLast = -1;
        GUIStyle _title;
        GUIStyle _group;
        GUIStyle _text;
        GUIStyle _small;
        GUIStyle _cellText;

        public bool IsOpen { get; private set; }

        /// <summary>合照那一組在縮圖牆上的種類（不是回憶的種類，只是畫面用）。</summary>
        public const string DuoGroupKind = "Duo";

        /// <summary>縮圖牆上每一組的標題（新的在上面；讀本、測試用）。</summary>
        public IEnumerable<string> GroupTitles
        {
            get
            {
                foreach (var g in _groups) yield return string.Format(PhotoTexts.AlbumGroup, g.memory.day + 1, g.memory.title.Length > 0 ? g.memory.title : g.memory.id);
            }
        }
        public IReadOnlyList<Cell> Cells => _cells;
        public int Selected => _selected;
        public bool Enlarged => _enlarged;
        public bool ConfirmingDelete => Time.unscaledTime < _confirmDeleteUntil;

        public void Init(GameRoot root, PhotoKeys keys)
        {
            _root = root;
            _keys = keys;
            PhotoStore.Changed -= MarkDirty;
            PhotoStore.Changed += MarkDirty;
        }

        void MarkDirty() => _dirty = true;

        void OnDestroy()
        {
            PhotoStore.Changed -= MarkDirty;
            Close();
        }

        /// <summary>打開，跳到這一組（null：最新的一組的第一張）。</summary>
        public void Open(string memoryId)
        {
            if (IsOpen) Close();
            IsOpen = true;
            _openedFrame = Time.frameCount;
            _hold = new PhotoInputHold(_root, transform);
            _restoreCursorLock = Cursor.lockState == CursorLockMode.Locked;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _enlarged = false;
            _confirmDeleteUntil = -1f;
            _scroll = Vector2.zero;
            _visibleFirst = _visibleLast = -1;
            Rebuild();
            _selected = 0;
            if (!string.IsNullOrEmpty(memoryId))
                for (int i = 0; i < _cells.Count; i++)
                    if (_cells[i].Memory != null && _cells[i].Memory.id == memoryId)
                    {
                        _selected = i;
                        break;
                    }
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            PhotoMode.Current?.NoteAlbumClosed();
            DropFull();
            _hold?.Dispose();
            _hold = null;
            // 暫停選單開著的時候不要把游標鎖回去（暫停選單關上時 DesktopInput 會自己鎖）
            if (_restoreCursorLock && !GamePause.IsPaused)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        /// <summary>
        /// 照這份存檔的照片回憶重新排縮圖牆（最新的一組在上面）。合照（第八批 collect2）多一組一組：一次約會的合照一組，
        /// 標題是「合照：在（去處）」，排在同一天的照片回憶後面（它們不是回憶，只是放在一起看）。
        /// </summary>
        void Rebuild()
        {
            _dirty = false;
            _cells.Clear();
            _groups.Clear();
            List<MemoryRecord> memories = PhotoAlbum.PhotoMemories(_root != null && _root.State != null ? _root.State.Story : null);
            memories.AddRange(PhotoAlbum.DuoGroups(_root != null ? _root.State : null));
            memories.Sort((a, b) => a.day != b.day ? a.day.CompareTo(b.day) : (a.kind == DuoGroupKind ? 1 : 0).CompareTo(b.kind == DuoGroupKind ? 1 : 0));
            for (int g = memories.Count - 1; g >= 0; g--)
            {
                MemoryRecord m = memories[g];
                int first = _cells.Count;
                List<PhotoEntry> entries = PhotoStore.EntriesFor(m.id);
                foreach (PhotoEntry e in entries)
                    _cells.Add(new Cell { Memory = m, Entry = e, Missing = !PhotoStore.PhotoExists(e), Group = _groups.Count });
                if (entries.Count == 0) _cells.Add(new Cell { Memory = m, Entry = null, Missing = true, Group = _groups.Count });
                _groups.Add((m, first, _cells.Count - first));
            }
            _selected = Mathf.Clamp(_selected, 0, Mathf.Max(0, _cells.Count - 1));
        }

        void Update()
        {
            if (!IsOpen) return;
            PhotoCapture.Pump();
            if (GamePause.IsPaused || _root == null)
            {
                Close();
                return;
            }
            _hold?.Tick();
            if (_dirty) Rebuild();
            LoadVisibleThumbnails();
            // 打開的那一幀不收按鍵（打開相簿的那一下 V 不會又把它關掉）
            if (_keys == null || Time.frameCount == _openedFrame) return;
            if (_keys.AlbumDelete.WasPressedThisFrame())
            {
                Delete();
                return;
            }
            // 其他的鍵：取消刪除的確認
            bool other = _keys.AlbumLeft.WasPressedThisFrame() || _keys.AlbumRight.WasPressedThisFrame() || _keys.AlbumUp.WasPressedThisFrame()
                || _keys.AlbumDown.WasPressedThisFrame() || _keys.AlbumOpenItem.WasPressedThisFrame() || _keys.AlbumClose.WasPressedThisFrame();
            if (other) _confirmDeleteUntil = -1f;
            if (_keys.AlbumClose.WasPressedThisFrame())
            {
                if (_enlarged) Shrink();
                else Close();
                return;
            }
            if (_keys.AlbumOpenItem.WasPressedThisFrame())
            {
                if (_enlarged) Shrink();
                else Enlarge();
            }
            if (_keys.AlbumLeft.WasPressedThisFrame()) Move(-1);
            if (_keys.AlbumRight.WasPressedThisFrame()) Move(1);
            if (!_enlarged && _keys.AlbumUp.WasPressedThisFrame()) MoveGroup(-1);
            if (!_enlarged && _keys.AlbumDown.WasPressedThisFrame()) MoveGroup(1);
        }

        /// <summary>
        /// 讀縮圖：每幀最多 <see cref="PhotoSpec.ThumbLoadsPerFrame"/> 張，只讀看得到的那幾格（還沒畫過就從選到的那一格往後讀一些），
        /// 照片比快取（<see cref="PhotoSpec.ThumbnailCacheSize"/> 張）多的時候也不會一直讀了又丟。讀不到的那一格當作照片不見了（不會每幀重讀）。
        /// </summary>
        void LoadVisibleThumbnails()
        {
            if (_enlarged || _cells.Count == 0) return;
            int first = _visibleFirst >= 0 ? _visibleFirst : _selected;
            int last = _visibleLast >= 0 ? _visibleLast : _selected + PhotoSpec.ThumbnailCacheSize / 4;
            first = Mathf.Clamp(first, 0, _cells.Count - 1);
            last = Mathf.Clamp(last, first, _cells.Count - 1);
            int loads = 0;
            for (int i = first; i <= last && loads < PhotoSpec.ThumbLoadsPerFrame; i++)
            {
                Cell cell = _cells[i];
                if (cell.Missing || cell.Entry == null || PhotoThumbnails.Get(cell.Entry, loadNow: false) != null) continue;
                loads++;
                if (PhotoThumbnails.Get(cell.Entry, loadNow: true) == null) cell.Missing = true;
            }
        }

        /// <summary>選前一張、後一張（放大的時候就是翻頁）。</summary>
        public void Move(int step)
        {
            if (_cells.Count == 0) return;
            _selected = Mathf.Clamp(_selected + step, 0, _cells.Count - 1);
            if (_enlarged) LoadFull();
        }

        void MoveGroup(int step)
        {
            if (_cells.Count == 0) return;
            int group = Mathf.Clamp(_cells[_selected].Group + step, 0, _groups.Count - 1);
            _selected = _groups[group].first;
        }

        public void Enlarge()
        {
            if (_cells.Count == 0) return;
            _enlarged = true;
            LoadFull();
        }

        public void Shrink()
        {
            _enlarged = false;
            DropFull();
        }

        void LoadFull()
        {
            Cell cell = _cells.Count > 0 ? _cells[_selected] : null;
            if (cell == null || cell.Entry == null || cell.Missing)
            {
                DropFull();
                return;
            }
            if (_fullEntry == cell.Entry && _full != null) return;
            DropFull();
            try
            {
                _full = PhotoThumbnails.Decode(System.IO.File.ReadAllBytes(PhotoStore.FullPath(cell.Entry.file)), cell.Entry.file);
                _fullEntry = cell.Entry;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[拍照] 照片讀不到：{e.Message}");
                cell.Missing = true;
            }
        }

        void DropFull()
        {
            if (_full != null) Destroy(_full);
            _full = null;
            _fullEntry = null;
        }

        /// <summary>刪除：第一次按只是問「再按一次」，三秒內再按一次才真的刪。整組的「照片不見了」不能刪（那是回憶本身）。</summary>
        public void Delete()
        {
            if (_cells.Count == 0) return;
            Cell cell = _cells[_selected];
            if (cell.Entry == null) return;
            if (!ConfirmingDelete)
            {
                _confirmDeleteUntil = Time.unscaledTime + 3f;
                return;
            }
            _confirmDeleteUntil = -1f;
            if (_fullEntry == cell.Entry) DropFull();
            PhotoStore.Delete(cell.Entry);
            _notice = PhotoTexts.AlbumDeleted;
            _noticeAt = Time.unscaledTime;
            Rebuild();
            if (_enlarged) LoadFull();
        }

        // ---- 畫面 ----

        void EnsureStyles()
        {
            if (_title != null) return;
            _title = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold };
            _group = new GUIStyle(GUI.skin.label) { fontSize = 19, fontStyle = FontStyle.Bold };
            _text = new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = true };
            _small = new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleCenter };
            _cellText = new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            _title.normal.textColor = new Color(1f, 0.85f, 0.55f);
            _group.normal.textColor = new Color(1f, 0.9f, 0.7f);
            foreach (GUIStyle s in new[] { _text, _small, _cellText }) s.normal.textColor = Color.white;
        }

        void OnGUI()
        {
            if (!IsOpen) return;
            EnsureStyles();
            Vector2 screen = UiScale.Apply();
            GUI.depth = -60;
            PhotoOverlay.Fill(new Rect(0f, 0f, screen.x, screen.y), new Color(0.03f, 0.035f, 0.05f, 1f));
            if (_enlarged) DrawEnlarged(screen);
            else DrawGrid(screen);
            string footer = ConfirmingDelete ? PhotoTexts.AlbumConfirmDelete
                : Time.unscaledTime - _noticeAt < 2f ? _notice
                : _enlarged ? PhotoTexts.AlbumViewControls : PhotoTexts.AlbumGridControls;
            GUI.Label(new Rect(20f, screen.y - 40f, screen.x - 40f, 30f), footer, _small);
        }

        void DrawGrid(Vector2 screen)
        {
            GUI.Label(new Rect(40f, 24f, screen.x - 80f, 36f), PhotoTexts.AlbumTitle, _title);
            if (_cells.Count == 0)
            {
                GUI.Label(new Rect(40f, 90f, screen.x - 80f, 60f), PhotoTexts.AlbumEmpty, _text);
                return;
            }
            float cellW = 256f, cellH = 144f, gap = 14f;
            float width = screen.x - 80f;
            float inner = width - 20f; // 右邊留給捲軸
            int columns = Mathf.Max(1, Mathf.FloorToInt((inner + gap) / (cellW + gap)));
            // 縮圖牆（連同每一組的標題）放在畫面中間
            float left = Mathf.Max(0f, (inner - (columns * cellW + (columns - 1) * gap)) * 0.5f);
            float textWidth = inner - left;
            // 先算總高度
            float total = 0f;
            foreach (var g in _groups) total += 64f + Mathf.CeilToInt(g.count / (float)columns) * (cellH + gap) + 18f;
            var view = new Rect(40f, 74f, width, screen.y - 74f - 54f);
            _scroll = GUI.BeginScrollView(view, _scroll, new Rect(0f, 0f, inner, total));
            float y = 0f;
            int visibleFirst = -1, visibleLast = -1;
            float selectedTop = -1f, selectedBottom = -1f;
            foreach (var g in _groups)
            {
                MemoryRecord m = g.memory;
                GUI.Label(new Rect(left, y, textWidth, 28f), string.Format(PhotoTexts.AlbumGroup, m.day + 1, m.title.Length > 0 ? m.title : m.id), _group);
                if (!string.IsNullOrEmpty(m.text)) GUI.Label(new Rect(left, y + 28f, textWidth, 26f), "她說：「" + m.text + "」", _text);
                y += 64f;
                for (int k = 0; k < g.count; k++)
                {
                    int index = g.first + k;
                    Cell cell = _cells[index];
                    var r = new Rect(left + (k % columns) * (cellW + gap), y + (k / columns) * (cellH + gap), cellW, cellH);
                    if (r.yMax >= _scroll.y && r.y <= _scroll.y + view.height)
                    {
                        if (visibleFirst < 0) visibleFirst = index;
                        visibleLast = index;
                    }
                    bool selected = index == _selected;
                    if (selected)
                    {
                        PhotoOverlay.Fill(new Rect(r.x - 4f, r.y - 4f, r.width + 8f, r.height + 8f), new Color(1f, 0.85f, 0.55f, 0.95f));
                        selectedTop = r.y - 8f;
                        selectedBottom = r.yMax + 8f;
                    }
                    if (cell.Missing)
                    {
                        PhotoOverlay.Fill(r, new Color(0.32f, 0.33f, 0.36f, 1f));
                        GUI.Label(r, PhotoTexts.AlbumMissing, _cellText);
                    }
                    else
                    {
                        // 這裡只看快取；讀檔在 Update（LoadVisibleThumbnails）
                        Texture2D thumb = PhotoThumbnails.Get(cell.Entry, loadNow: false);
                        if (thumb != null) GUI.DrawTexture(r, thumb, ScaleMode.ScaleAndCrop, false);
                        else
                        {
                            PhotoOverlay.Fill(r, new Color(0.15f, 0.16f, 0.19f, 1f));
                            GUI.Label(r, PhotoTexts.AlbumLoading, _cellText);
                        }
                    }
                    if (GUI.Button(r, GUIContent.none, GUIStyle.none))
                    {
                        if (index == _selected) Enlarge();
                        _selected = index;
                    }
                }
                y += Mathf.CeilToInt(g.count / (float)columns) * (cellH + gap) + 18f;
            }
            GUI.EndScrollView();
            _visibleFirst = visibleFirst;
            _visibleLast = visibleLast;
            // 選到的那一格捲進畫面裡
            if (selectedTop >= 0f)
            {
                if (selectedTop < _scroll.y) _scroll.y = selectedTop;
                else if (selectedBottom > _scroll.y + view.height) _scroll.y = selectedBottom - view.height;
            }
        }

        void DrawEnlarged(Vector2 screen)
        {
            Cell cell = _cells.Count > 0 ? _cells[_selected] : null;
            if (cell == null) return;
            var area = new Rect(40f, 60f, screen.x - 80f, screen.y - 60f - 110f);
            Rect image = PhotoOverlay.ImageRect(new Vector2(area.width, area.height));
            image.x += area.x;
            image.y += area.y;
            if (cell.Missing || _full == null)
            {
                PhotoOverlay.Fill(image, new Color(0.32f, 0.33f, 0.36f, 1f));
                GUI.Label(image, cell.Missing ? PhotoTexts.AlbumMissing : PhotoTexts.AlbumLoading, _cellText);
            }
            else GUI.DrawTexture(image, _full, ScaleMode.ScaleToFit, false);
            var g = _groups[cell.Group];
            int number = _selected - g.first + 1;
            string caption = string.Format(PhotoTexts.AlbumGroup, cell.Memory.day + 1, cell.Memory.title) + $"　{number}／{g.count}";
            GUI.Label(new Rect(40f, 20f, screen.x - 80f, 34f), caption, _group);
            string line = cell.Entry != null && !string.IsNullOrEmpty(cell.Entry.line) ? "她：「" + cell.Entry.line + "」" : string.Empty;
            if (line.Length > 0) GUI.Label(new Rect(40f, image.yMax + 12f, screen.x - 80f, 30f), line, _small);
            if (GUI.Button(new Rect(0f, 0f, screen.x, screen.y), GUIContent.none, GUIStyle.none)) Shrink();
        }
    }
}
