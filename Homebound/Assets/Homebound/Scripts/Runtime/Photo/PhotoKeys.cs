using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Homebound.Runtime.Photo
{
    /// <summary>
    /// 拍照模式和相簿的按鍵（桌面），全部用程式建立的 Input System 動作，集中在這個檔：之後要搬進設定頁的「操作」（改鍵）時，
    /// 只要從這裡讀綁定、存回設定。不改共用的輸入資產。
    /// <list type="bullet">
    /// <item>一般的時候：C 拍照（問她可不可以拍；她答應過就直接進拍照模式）、V 相簿。</item>
    /// <item>拍照模式：滑鼠繞著她轉、上下移動；W S 遠近；A D 繞；Q E 升降；滾輪、Z X 變焦；方向鍵構圖；1–9 姿勢；T 表情；
    /// G 看鏡頭／看風景；H 三分線；R 重設構圖；左鍵、空白鍵快門；C、Backspace 離開。</item>
    /// <item>相簿：方向鍵選、Enter 放大、Delete 刪除（要再按一次）、V、Backspace 關閉。</item>
    /// </list>
    /// 這幾個鍵在拍照模式裡不會和一般的操作打架：進拍照模式時一般的操作（走路、轉頭、E、F、Q、左鍵）整個停住（<see cref="PhotoInputHold"/>）。
    /// Esc 照舊打開暫停選單（拍照模式會跟著結束）。
    /// </summary>
    public sealed class PhotoKeys : IDisposable
    {
        public const string TakePhotoKeyName = "C";
        public const string AlbumKeyName = "V";

        public readonly InputAction TakePhoto;
        public readonly InputAction OpenAlbum;

        public readonly InputAction Look;
        public readonly InputAction Move;
        public readonly InputAction Rise;
        public readonly InputAction Zoom;
        public readonly InputAction Scroll;
        public readonly InputAction Pan;
        public readonly InputAction Shutter;
        public readonly InputAction Exit;
        public readonly InputAction NextExpression;
        public readonly InputAction ToggleGaze;
        public readonly InputAction ToggleGrid;
        public readonly InputAction ResetFraming;
        /// <summary>合照：你的手（自然 ↔ 比 YA）。</summary>
        public readonly InputAction HisPose;
        /// <summary>換成另一種拍照（你拍她 ↔ 一起拍）。</summary>
        public readonly InputAction SwitchKind;
        public readonly InputAction[] Poses;

        public readonly InputAction AlbumClose;
        public readonly InputAction AlbumLeft;
        public readonly InputAction AlbumRight;
        public readonly InputAction AlbumUp;
        public readonly InputAction AlbumDown;
        public readonly InputAction AlbumOpenItem;
        public readonly InputAction AlbumDelete;

        readonly InputAction[] _all;

        public PhotoKeys()
        {
            TakePhoto = Button("拍照", "<Keyboard>/c");
            OpenAlbum = Button("相簿", "<Keyboard>/v");

            Look = new InputAction("拍照：滑鼠", InputActionType.Value, "<Mouse>/delta");
            Move = new InputAction("拍照：繞、遠近", InputActionType.Value);
            Move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            Rise = new InputAction("拍照：升降", InputActionType.Value);
            Rise.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/q").With("Positive", "<Keyboard>/e");
            Zoom = new InputAction("拍照：變焦", InputActionType.Value);
            Zoom.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/z").With("Positive", "<Keyboard>/x");
            Scroll = new InputAction("拍照：滾輪", InputActionType.Value, "<Mouse>/scroll/y");
            Pan = new InputAction("拍照：構圖", InputActionType.Value);
            Pan.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            Shutter = Button("拍照：快門", "<Mouse>/leftButton", "<Keyboard>/space");
            Exit = Button("拍照：離開", "<Keyboard>/c", "<Keyboard>/backspace");
            NextExpression = Button("拍照：表情", "<Keyboard>/t");
            ToggleGaze = Button("拍照：看鏡頭／看風景", "<Keyboard>/g");
            ToggleGrid = Button("拍照：三分線", "<Keyboard>/h");
            ResetFraming = Button("拍照：重設構圖", "<Keyboard>/r");
            HisPose = Button("合照：你的手", "<Keyboard>/y");
            SwitchKind = Button("拍照：換成另一種", "<Keyboard>/u");
            Poses = new InputAction[9];
            for (int i = 0; i < Poses.Length; i++)
                Poses[i] = Button($"拍照：姿勢 {i + 1}", $"<Keyboard>/{i + 1}", $"<Keyboard>/numpad{i + 1}");

            AlbumClose = Button("相簿：關閉", "<Keyboard>/v", "<Keyboard>/backspace");
            AlbumLeft = Button("相簿：左", "<Keyboard>/leftArrow", "<Keyboard>/a");
            AlbumRight = Button("相簿：右", "<Keyboard>/rightArrow", "<Keyboard>/d");
            AlbumUp = Button("相簿：上", "<Keyboard>/upArrow", "<Keyboard>/w");
            AlbumDown = Button("相簿：下", "<Keyboard>/downArrow", "<Keyboard>/s");
            AlbumOpenItem = Button("相簿：放大", "<Keyboard>/enter", "<Keyboard>/numpadEnter");
            AlbumDelete = Button("相簿：刪除", "<Keyboard>/delete");

            var list = new System.Collections.Generic.List<InputAction>
            {
                TakePhoto, OpenAlbum, Look, Move, Rise, Zoom, Scroll, Pan, Shutter, Exit, NextExpression, ToggleGaze, ToggleGrid, ResetFraming, HisPose, SwitchKind,
                AlbumClose, AlbumLeft, AlbumRight, AlbumUp, AlbumDown, AlbumOpenItem, AlbumDelete,
            };
            list.AddRange(Poses);
            _all = list.ToArray();
            foreach (InputAction a in _all) a.Enable();
        }

        static InputAction Button(string name, params string[] bindings)
        {
            var action = new InputAction(name, InputActionType.Button);
            foreach (string b in bindings) action.AddBinding(b);
            return action;
        }

        /// <summary>這一幀按下了第幾個姿勢鍵（0 起算，最多 count 個）；沒有是 -1。</summary>
        public int PressedPose(int count)
        {
            for (int i = 0; i < Mathf.Min(count, Poses.Length); i++)
                if (Poses[i].WasPressedThisFrame()) return i;
            return -1;
        }

        public void Dispose()
        {
            foreach (InputAction a in _all)
            {
                a.Disable();
                a.Dispose();
            }
        }
    }
}
