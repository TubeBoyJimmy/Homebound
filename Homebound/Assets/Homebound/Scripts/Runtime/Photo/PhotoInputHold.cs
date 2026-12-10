using System;
using System.Threading;
using UnityEngine;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Player;

namespace Homebound.Runtime.Photo
{
    /// <summary>
    /// 拍照模式、相簿打開的時候，暫停一般的操作（走路、轉頭、E 坐下／抓東西、F 放開、Q 揮手、左鍵、準心和互動的提示），
    /// 結束時原樣還回去。只用現有的公開介面，不改 Player 的程式：
    /// <list type="bullet">
    /// <item>桌面的按鍵（<see cref="DesktopInput"/>）：它在「對話進行中」時只把 E、空白鍵交給對話框、數字鍵送「選擇」，其他動作都停，
    /// 也不畫準心和提示，游標照樣鎖著。這裡借用同一個狀態：給它一個沒有內容、但「進行中」的對話框（<see cref="DesktopInput.Dialogue"/>
    /// 是公開的屬性），結束時換回原本的對話框。數字鍵送出的「選擇」會被這個空的對話框拒絕（意圖路由器不做任何事）。</item>
    /// <item>走路和轉頭（<see cref="FirstPersonController"/>）：整個元件先停用，結束時恢復成原本的狀態。</item>
    /// <item>手機（Tab）開著就關掉，拍照模式、相簿開著的時候一直保持關著。</item>
    /// </list>
    /// Esc 照舊會打開暫停選單（那是 DesktopInput 在處理）：拍照模式、相簿看到暫停就自己結束。
    /// 之後如果 Player 加了正式的「暫停一般操作」的介面，換成那個就好（寫在回報裡）。
    /// </summary>
    public sealed class PhotoInputHold : IDisposable
    {
        readonly GameRoot _root;
        readonly DesktopInput _desktop;
        readonly DialogueView _original;
        readonly FirstPersonController _controller;
        readonly bool _controllerWasEnabled;
        GameObject _holder;
        DialogueView _hold;
        bool _disposed;

        public PhotoInputHold(GameRoot root, Transform parent)
        {
            _root = root;
            _desktop = root != null ? root.Desktop : null;
            if (_desktop != null)
            {
                _holder = new GameObject("拍照：暫停一般的操作");
                _holder.transform.SetParent(parent, false);
                _hold = _holder.AddComponent<DialogueView>();
                // 沒有台詞、沒有選項、但「進行中」：畫面上什麼都不畫
                _ = _hold.OnDialogueStartedAsync(CancellationToken.None);
                _original = _desktop.Dialogue;
                _desktop.Dialogue = _hold;
            }
            _controller = root != null ? root.PlayerController : null;
            if (_controller != null)
            {
                _controllerWasEnabled = _controller.enabled;
                _controller.enabled = false;
            }
            CloseThePhone();
        }

        /// <summary>一般的操作現在是不是停著（桌面的按鍵在「對話進行中」的狀態）。</summary>
        public bool Holding => !_disposed && _desktop != null && _desktop.Dialogue == _hold && _hold != null;

        /// <summary>每一幀：手機被打開了就關掉。</summary>
        public void Tick()
        {
            if (!_disposed) CloseThePhone();
        }

        void CloseThePhone()
        {
            if (_root != null && _root.Phone != null && _root.Phone.IsOpen) _root.Phone.Toggle();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            // 桌面的玩家可能已經換掉了（例如切到 VR 又切回來）：只還原還是同一個、還指著我們的那一個
            if (_desktop != null && _desktop.Dialogue == _hold) _desktop.Dialogue = _original;
            if (_controller != null) _controller.enabled = _controllerWasEnabled;
            if (_holder != null) UnityEngine.Object.Destroy(_holder);
            _holder = null;
            _hold = null;
        }
    }
}
