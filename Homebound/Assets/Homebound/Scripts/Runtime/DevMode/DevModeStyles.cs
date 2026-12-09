using UnityEngine;

namespace Homebound.Runtime.DevMode
{
    /// <summary>
    /// 開發者模式視窗（IMGUI）的字型和樣式。
    /// 字型：IMGUI 預設的字型不一定有中文、日文的字，所以和選單（MenuStyle）一樣用系統字型，依序找：
    /// 微軟正黑體（中文）→ Yu Gothic UI、Meiryo（日文的假名和日本用的漢字）→ Arial Unicode MS → Arial。
    /// 第一個找得到的是主字型，缺的字依序往後找（Font.CreateDynamicFontFromOSFont 的備援清單），
    /// 中文、日文的資料夾和檔名都顯示得出來。字型和底色貼圖只做一次，之後一直共用（開關視窗不會一直增加）。
    /// </summary>
    public static class DevModeStyles
    {
        static readonly string[] FontNames =
        {
            "Microsoft JhengHei UI", "Microsoft JhengHei", "Yu Gothic UI", "Meiryo UI", "Meiryo", "MS UI Gothic", "PMingLiU",
            "Noto Sans CJK TC", "Noto Sans CJK JP", "Arial Unicode MS", "Arial",
        };

        public static readonly Color Ink = new Color(0.93f, 0.93f, 0.92f);
        public static readonly Color InkDim = new Color(0.66f, 0.68f, 0.72f);
        public static readonly Color Amber = new Color(1.0f, 0.78f, 0.45f);
        public static readonly Color OkColor = new Color(0.55f, 0.86f, 0.58f);
        public static readonly Color CautionColor = new Color(1.0f, 0.76f, 0.32f);
        public static readonly Color ConflictColor = new Color(1.0f, 0.45f, 0.40f);

        static Font s_font;
        static Texture2D s_panel;
        static Texture2D s_section;
        static Texture2D s_button;
        static Texture2D s_buttonHover;
        static Texture2D s_buttonActive;
        static Texture2D s_selected;
        static Texture2D s_field;
        static Texture2D s_conflictBg;
        static Texture2D s_cautionBg;

        public static GUIStyle Panel, Section, Label, Small, Wrap, SmallWrap, Header, Title, Button, SmallButton, Selected, Row, RowSelected,
            RowRight, Field, Toggle, Tab, TabSelected, Ok, Caution, Conflict, ConflictBox, CautionBox, Center;

        /// <summary>字型（第一次用到時找系統字型）。</summary>
        public static Font Font
        {
            get
            {
                if (s_font == null) s_font = Font.CreateDynamicFontFromOSFont(FontNames, DevModeSpec.FontSize);
                return s_font;
            }
        }

        /// <summary>在 OnGUI 裡呼叫（GUI.skin 只能在 OnGUI 裡用）。</summary>
        public static void Ensure()
        {
            if (Panel != null && s_panel != null) return;
            s_panel = Solid(new Color(0.055f, 0.062f, 0.078f, 1f));
            s_section = Solid(new Color(1f, 1f, 1f, 0.045f));
            s_button = Solid(new Color(1f, 1f, 1f, 0.10f));
            s_buttonHover = Solid(new Color(1f, 1f, 1f, 0.17f));
            s_buttonActive = Solid(new Color(1f, 0.78f, 0.45f, 0.35f));
            s_selected = Solid(new Color(1f, 0.78f, 0.45f, 0.22f));
            s_field = Solid(new Color(0f, 0f, 0f, 0.45f));
            s_conflictBg = Solid(new Color(1f, 0.30f, 0.25f, 0.16f));
            s_cautionBg = Solid(new Color(1f, 0.70f, 0.20f, 0.12f));
            Font font = Font;
            int size = DevModeSpec.FontSize;

            Panel = new GUIStyle { normal = { background = s_panel } };
            Section = new GUIStyle { normal = { background = s_section }, padding = new RectOffset(8, 8, 6, 6), margin = new RectOffset(0, 0, 3, 3) };
            Label = Text(GUI.skin.label, font, size, Ink, false);
            Small = Text(GUI.skin.label, font, size - 2, InkDim, false);
            Wrap = Text(GUI.skin.label, font, size, Ink, true);
            SmallWrap = Text(GUI.skin.label, font, size - 2, InkDim, true);
            Header = Text(GUI.skin.label, font, size + 1, Amber, false);
            Header.fontStyle = FontStyle.Bold;
            Title = Text(GUI.skin.label, font, size + 3, Ink, false);
            Title.fontStyle = FontStyle.Bold;
            Center = Text(GUI.skin.label, font, size + 1, Ink, true);
            Center.alignment = TextAnchor.MiddleCenter;
            Ok = Text(GUI.skin.label, font, size, OkColor, true);
            Caution = Text(GUI.skin.label, font, size, CautionColor, true);
            Conflict = Text(GUI.skin.label, font, size, ConflictColor, true);
            Conflict.fontStyle = FontStyle.Bold;
            ConflictBox = new GUIStyle(Section) { normal = { background = s_conflictBg } };
            CautionBox = new GUIStyle(Section) { normal = { background = s_cautionBg } };

            Button = Text(GUI.skin.button, font, size, Ink, false);
            SetBackgrounds(Button, s_button, s_buttonHover, s_buttonActive);
            Button.padding = new RectOffset(8, 8, 4, 4);
            SmallButton = new GUIStyle(Button) { fontSize = size - 2, padding = new RectOffset(6, 6, 2, 2) };
            Selected = new GUIStyle(Button);
            SetBackgrounds(Selected, s_buttonActive, s_buttonActive, s_buttonActive);
            Selected.normal.textColor = Amber;
            Selected.hover.textColor = Amber;
            Tab = new GUIStyle(Button) { fontSize = size };
            TabSelected = new GUIStyle(Selected);

            Row = Text(GUI.skin.label, font, size, Ink, false);
            Row.padding = new RectOffset(6, 6, 3, 3);
            Row.margin = new RectOffset(0, 0, 0, 0);
            SetBackgrounds(Row, null, s_buttonHover, s_buttonActive);
            Row.clipping = TextClipping.Clip;
            RowSelected = new GUIStyle(Row);
            SetBackgrounds(RowSelected, s_selected, s_selected, s_buttonActive);
            RowSelected.normal.textColor = Amber;
            RowSelected.hover.textColor = Amber;
            RowRight = Text(GUI.skin.label, font, size - 2, InkDim, false);
            RowRight.alignment = TextAnchor.MiddleRight;
            RowRight.padding = new RectOffset(4, 6, 3, 3);

            Field = Text(GUI.skin.textField, font, size, Ink, false);
            SetBackgrounds(Field, s_field, s_field, s_field);
            Field.focused.background = s_field;
            Field.focused.textColor = Amber;
            Field.padding = new RectOffset(6, 6, 4, 4);
            Toggle = Text(GUI.skin.toggle, font, size, Ink, false);
            Toggle.onNormal.textColor = Amber;
            Toggle.onHover.textColor = Amber;
        }

        static GUIStyle Text(GUIStyle source, Font font, int size, Color color, bool wrap)
        {
            var s = new GUIStyle(source) { font = font, fontSize = size, wordWrap = wrap, richText = false };
            s.normal.textColor = color;
            s.hover.textColor = color;
            s.active.textColor = color;
            s.focused.textColor = color;
            return s;
        }

        static void SetBackgrounds(GUIStyle s, Texture2D normal, Texture2D hover, Texture2D active)
        {
            s.normal.background = normal;
            s.hover.background = hover;
            s.active.background = active;
            s.focused.background = normal;
            s.onNormal.background = active;
            s.onHover.background = active;
            s.onActive.background = active;
        }

        static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1, TextureFormat.RGBA32, false) { name = "開發者模式：底色", hideFlags = HideFlags.DontSave };
            t.SetPixel(0, 0, c);
            t.Apply(false, true);
            return t;
        }

        /// <summary>授權等級的顏色樣式。</summary>
        public static GUIStyle ForLevel(LicenseLevel level)
        {
            switch (level)
            {
                case LicenseLevel.Conflict: return Conflict;
                case LicenseLevel.Caution: return Caution;
                case LicenseLevel.Ok: return Ok;
                default: return Wrap;
            }
        }
    }
}
