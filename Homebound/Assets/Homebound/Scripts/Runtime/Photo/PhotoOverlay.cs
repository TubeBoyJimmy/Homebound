using UnityEngine;

namespace Homebound.Runtime.Photo
{
    /// <summary>拍照模式的畫面要的東西（「你拍她」<see cref="PhotoSession"/>、合照 <see cref="DuoPhotoSession"/> 都是）。</summary>
    public interface IPhotoView
    {
        PhotoCapture Capture { get; }
        bool ShowGrid { get; }
        /// <summary>左上角的標題。</summary>
        string Title { get; }
        /// <summary>標題下面那一行（姿勢、表情、看哪裡）。</summary>
        string Info { get; }
        /// <summary>右上角的張數（沒有是空字串）。</summary>
        string CounterText { get; }
        /// <summary>下面的操作提示（可以有換行）。</summary>
        string Controls { get; }
        /// <summary>她最近說的那一句（沒有是空字串）。</summary>
        string CurrentLine { get; }
        /// <summary>碰到限制時的那一句（沒有是空字串）。</summary>
        string Notice { get; }
    }

    /// <summary>
    /// 拍照模式的畫面（IMGUI，和對話框、手機一樣的暫時樣式；第八批 W3-C）：拍照的鏡頭算到的畫面（16:9，畫面比例不同時上下或左右留黑邊）、
    /// 取景框的四個角、可以開關的三分線、上面的姿勢／表情／看哪裡、右上角的張數、下面的操作提示、她說的話、碰到限制時的一句、
    /// 快門的白光、拍好之後從右下角滑出來的小預覽。這些都畫在照片上面，<b>不會進到照片裡</b>（照片是直接從鏡頭的貼圖存的）。
    /// </summary>
    public static class PhotoOverlay
    {
        static Texture2D s_white;
        static GUIStyle s_title;
        static GUIStyle s_info;
        static GUIStyle s_controls;
        static GUIStyle s_line;
        static GUIStyle s_notice;
        static GUIStyle s_counter;
        static GUIStyle s_previewNote;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_title = null;
        }

        public static Texture2D White
        {
            get
            {
                if (s_white == null)
                {
                    s_white = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave, name = "拍照：白" };
                    s_white.SetPixel(0, 0, Color.white);
                    s_white.Apply();
                }
                return s_white;
            }
        }

        static void Ensure()
        {
            if (s_title != null) return;
            s_title = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperLeft };
            s_info = new GUIStyle(GUI.skin.label) { fontSize = 17, alignment = TextAnchor.UpperLeft };
            s_controls = new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            s_line = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            s_notice = new GUIStyle(GUI.skin.label) { fontSize = 19, alignment = TextAnchor.MiddleCenter };
            s_counter = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperRight };
            s_previewNote = new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleCenter };
            foreach (GUIStyle s in new[] { s_title, s_info, s_controls, s_line, s_notice, s_counter, s_previewNote }) s.normal.textColor = Color.white;
        }

        /// <summary>照片在畫面上的位置：16:9 塞進整個畫面（比例不同時留黑邊）。</summary>
        public static Rect ImageRect(Vector2 screen)
        {
            float aspect = (float)PhotoSpec.Width / PhotoSpec.Height;
            float w = screen.x, h = screen.x / aspect;
            if (h > screen.y)
            {
                h = screen.y;
                w = h * aspect;
            }
            return new Rect((screen.x - w) / 2f, (screen.y - h) / 2f, w, h);
        }

        public static void Fill(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, White);
            GUI.color = previous;
        }

        /// <summary>有陰影的字（亮的背景上也看得清楚）。</summary>
        static void Shadowed(Rect rect, string text, GUIStyle style, float alpha = 1f)
        {
            if (string.IsNullOrEmpty(text)) return;
            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.75f * alpha);
            GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), text, style);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.Label(rect, text, style);
            GUI.color = previous;
        }

        public static void Draw(IPhotoView session, Vector2 screen, float flashUntil, float previewShownAt, string savedNote)
        {
            if (session == null || session.Capture == null || session.Capture.Target == null) return;
            Ensure();
            float now = Time.unscaledTime;
            Fill(new Rect(0f, 0f, screen.x, screen.y), Color.black);
            Rect image = ImageRect(screen);
            GUI.DrawTexture(image, session.Capture.Target, ScaleMode.StretchToFill, false);

            DrawFrame(image, session.ShowGrid);

            // 上面：模式、姿勢、表情、看哪裡；右上角：這次約會拍了幾張（都在取景框的角裡面）
            float pad = FrameInset(image) + Mathf.Max(14f, image.width * 0.012f);
            Shadowed(new Rect(image.x + pad, image.y + pad, image.width * 0.6f, 28f), session.Title, s_title);
            Shadowed(new Rect(image.x + pad, image.y + pad + 30f, image.width * 0.8f, 24f), session.Info, s_info);
            Shadowed(new Rect(image.xMax - pad - 200f, image.y + pad, 200f, 28f), session.CounterText, s_counter);

            // 下面：操作提示（深色的帶子上）
            float bandHeight = 54f;
            var band = new Rect(image.x, image.yMax - bandHeight, image.width, bandHeight);
            Fill(band, new Color(0f, 0f, 0f, 0.45f));
            Shadowed(new Rect(band.x + 12f, band.y + 2f, band.width - 24f, band.height - 4f), session.Controls, s_controls);

            // 她說的話（字幕）、碰到限制的一句
            string line = session.CurrentLine;
            if (line.Length > 0)
                Shadowed(new Rect(image.x + image.width * 0.15f, band.y - 52f, image.width * 0.7f, 44f), "她：「" + line + "」", s_line);
            string notice = session.Notice;
            if (notice.Length > 0)
                Shadowed(new Rect(image.x, image.center.y + image.height * 0.22f, image.width, 30f), notice, s_notice);

            DrawPreview(session, image, previewShownAt, savedNote, now);

            // 快門的白光
            if (now < flashUntil)
            {
                float a = Mathf.Clamp01((flashUntil - now) / PhotoSpec.FlashSeconds);
                Fill(new Rect(0f, 0f, screen.x, screen.y), new Color(1f, 1f, 1f, a * a * 0.9f));
            }
        }

        /// <summary>取景框：四個角的直角，和三分線（開的時候）。</summary>
        static float FrameInset(Rect image) => image.width * 0.03f;

        static void DrawFrame(Rect image, bool grid)
        {
            float inset = FrameInset(image);
            var r = new Rect(image.x + inset, image.y + inset, image.width - inset * 2f, image.height - inset * 2f);
            float len = image.width * 0.045f;
            float t = Mathf.Max(2f, image.width * 0.0016f);
            var c = new Color(1f, 1f, 1f, 0.85f);
            // 左上、右上、左下、右下
            Fill(new Rect(r.x, r.y, len, t), c);
            Fill(new Rect(r.x, r.y, t, len), c);
            Fill(new Rect(r.xMax - len, r.y, len, t), c);
            Fill(new Rect(r.xMax - t, r.y, t, len), c);
            Fill(new Rect(r.x, r.yMax - t, len, t), c);
            Fill(new Rect(r.x, r.yMax - len, t, len), c);
            Fill(new Rect(r.xMax - len, r.yMax - t, len, t), c);
            Fill(new Rect(r.xMax - t, r.yMax - len, t, len), c);
            if (!grid) return;
            var g = new Color(1f, 1f, 1f, 0.32f);
            float thin = Mathf.Max(1f, t * 0.5f);
            for (int i = 1; i <= 2; i++)
            {
                Fill(new Rect(image.x + image.width * i / 3f, image.y, thin, image.height), g);
                Fill(new Rect(image.x, image.y + image.height * i / 3f, image.width, thin), g);
            }
        }

        /// <summary>拍好的小預覽：從右邊滑進來、停一下、滑回去。</summary>
        static void DrawPreview(IPhotoView session, Rect image, float shownAt, string note, float now)
        {
            if (shownAt < 0f || session.Capture.Preview == null) return;
            float t = now - shownAt;
            float total = PhotoSpec.PreviewSlideSeconds * 2f + PhotoSpec.PreviewHoldSeconds;
            if (t < 0f || t > total) return;
            float slide;
            if (t < PhotoSpec.PreviewSlideSeconds) slide = Ease(t / PhotoSpec.PreviewSlideSeconds);
            else if (t < PhotoSpec.PreviewSlideSeconds + PhotoSpec.PreviewHoldSeconds) slide = 1f;
            else slide = 1f - Ease((t - PhotoSpec.PreviewSlideSeconds - PhotoSpec.PreviewHoldSeconds) / PhotoSpec.PreviewSlideSeconds);
            float w = image.width * 0.2f, h = w * PhotoSpec.Height / PhotoSpec.Width;
            float margin = image.width * 0.025f;
            float x = Mathf.Lerp(image.xMax + 8f, image.xMax - margin - w, slide);
            float y = image.yMax - 54f - margin - h - 26f;
            Fill(new Rect(x - 4f, y - 4f, w + 8f, h + 30f), new Color(1f, 1f, 1f, 0.95f));
            GUI.DrawTexture(new Rect(x, y, w, h), session.Capture.Preview, ScaleMode.StretchToFill, false);
            Color previous = GUI.color;
            GUI.color = new Color(0.1f, 0.1f, 0.12f, 1f);
            GUI.Label(new Rect(x, y + h, w, 26f), string.IsNullOrEmpty(note) ? PhotoTexts.SavedHint : note, s_previewNote);
            GUI.color = previous;
        }

        static float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            return 1f - (1f - t) * (1f - t);
        }
    }
}
