using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Homebound.Runtime.Menu.UI
{
    /// <summary>
    /// 選單的外觀：下班後的夜晚、安靜、溫暖。深色半透明的底、一個暖色的重點色（車廂燈的琥珀色）、大而清楚的中文字、一致的留白。
    /// 顏色和現有的對話框、手機（深藍黑的底、琥珀色的標題）同一個調性。
    /// </summary>
    static class MenuStyle
    {
        public static readonly Color Ink = new Color(0.955f, 0.945f, 0.925f);
        public static readonly Color InkDim = new Color(0.72f, 0.735f, 0.77f);
        public static readonly Color InkFaint = new Color(0.53f, 0.55f, 0.60f);
        public static readonly Color InkDisabled = new Color(0.40f, 0.42f, 0.47f);
        public static readonly Color Amber = new Color(1.0f, 0.76f, 0.42f);
        public static readonly Color AmberText = new Color(1.0f, 0.87f, 0.68f);
        public static readonly Color AmberGlow = new Color(1.0f, 0.74f, 0.40f, 0.13f);
        public static readonly Color Panel = new Color(0.030f, 0.037f, 0.056f, 0.93f);
        public static readonly Color PanelEdge = new Color(1f, 1f, 1f, 0.075f);
        public static readonly Color Divider = new Color(1f, 1f, 1f, 0.085f);
        public static readonly Color Track = new Color(1f, 1f, 1f, 0.15f);
        public static readonly Color Caution = new Color(1f, 0.62f, 0.50f);
        public static readonly Color Scrim = new Color(0.008f, 0.012f, 0.022f, 0.60f);
        public static readonly Color DialogScrim = new Color(0f, 0f, 0f, 0.55f);
        public static readonly Color Vignette = new Color(0.012f, 0.016f, 0.03f, 0.88f);
        public static readonly Color KeyCap = new Color(1f, 1f, 1f, 0.10f);
        public static readonly Color ButtonIdle = new Color(1f, 1f, 1f, 0.07f);
        public static readonly Color ButtonText = new Color(0.07f, 0.06f, 0.05f);

        /// <summary>中文字型：和 VR 的文字（VrText）一樣，依序找系統字型；Windows 一定有微軟正黑體。</summary>
        static readonly string[] BodyFonts =
        {
            "Microsoft JhengHei UI", "Microsoft JhengHei", "PMingLiU", "Microsoft YaHei UI", "Noto Sans CJK TC", "Arial Unicode MS", "Arial",
        };

        /// <summary>標題「Homebound」的西文字型（細的無襯線字）；沒有時退回中文字型。</summary>
        static readonly string[] DisplayFonts = { "Segoe UI Light", "Segoe UI Semilight", "Bahnschrift Light", "Segoe UI", "Arial" };

        static Font s_body;
        static Font s_display;
        static Sprite s_rounded;
        static Sprite s_roundedSmall;
        static Sprite s_pill;
        static Sprite s_hGradient;
        static Sprite s_vGradient;
        static Sprite s_glow;
        static Material s_onTop;

        public static Font Body => s_body != null ? s_body : s_body = Font.CreateDynamicFontFromOSFont(BodyFonts, 32);
        public static Font Display => s_display != null ? s_display : s_display = Font.CreateDynamicFontFromOSFont(DisplayFonts, 64);

        /// <summary>圓角的底（九宮格，圓角半徑 18）。</summary>
        public static Sprite Rounded => s_rounded != null ? s_rounded : s_rounded = MakeRounded(64, 18);
        /// <summary>小圓角（按鍵提示、按鈕；半徑 8）。</summary>
        public static Sprite RoundedSmall => s_roundedSmall != null ? s_roundedSmall : s_roundedSmall = MakeRounded(32, 8);
        /// <summary>膠囊形（開關）。</summary>
        public static Sprite Pill => s_pill != null ? s_pill : s_pill = MakeRounded(64, 31);
        /// <summary>左邊不透明、往右漸漸透明（標題左側的暗角，讓字在活的背景上也清楚）。</summary>
        public static Sprite HorizontalGradient => s_hGradient != null ? s_hGradient : s_hGradient = MakeGradient(true);
        /// <summary>下面不透明、往上漸漸透明。</summary>
        public static Sprite VerticalGradient => s_vGradient != null ? s_vGradient : s_vGradient = MakeGradient(false);
        /// <summary>焦點那一行的光：左邊亮、往右淡掉。</summary>
        public static Sprite Glow => s_glow != null ? s_glow : s_glow = MakeGlow();

        /// <summary>VR 的面板：UI 的預設 shader，深度測試永遠通過（不會被場景裡的東西擋住，和 VR 選單一樣）。</summary>
        public static Material OnTopMaterial
        {
            get
            {
                if (s_onTop == null)
                {
                    s_onTop = new Material(Shader.Find("UI/Default")) { name = "選單（最上層）" };
                    s_onTop.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
                }
                return s_onTop;
            }
        }

        static Sprite MakeRounded(int size, int radius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "選單圓角", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[size * size];
            float r = radius;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // 到最近的圓角圓心的距離（不在角落的區域是 0）
                    float cx = Mathf.Clamp(x + 0.5f, r, size - r);
                    float cy = Mathf.Clamp(y + 0.5f, r, size - r);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    float a = Mathf.Clamp01(r - d + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            float border = radius + 1;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
        }

        static Sprite MakeGradient(bool horizontal)
        {
            // 另一邊至少 8 像素、網格用完整的矩形：1 像素高的圖在螢幕空間的畫布上會整個畫不出來（2026-12-09 實測）
            const int n = 256;
            const int m = 8;
            int width = horizontal ? n : m;
            int height = horizontal ? m : n;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
                { name = "選單漸層", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float t = (horizontal ? x : y) / (float)(n - 1);
                    // 平滑的曲線（ease），漸層的尾巴不會有一條明顯的邊
                    float a = 1f - Mathf.SmoothStep(0f, 1f, t);
                    pixels[y * width + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        static Sprite MakeGlow()
        {
            const int w = 256, h = 32;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "選單焦點光", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = 1f - Mathf.Abs((y + 0.5f) / h * 2f - 1f);
                v = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(v * 1.6f));
                for (int x = 0; x < w; x++)
                {
                    float u = 1f - Mathf.SmoothStep(0f, 1f, x / (float)(w - 1));
                    pixels[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(u * v * 255f));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        // ---- 建物件的捷徑（座標：從父物件左上角算，往下為正）----

        public static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        public static RectTransform Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        public static Image Image(Transform parent, string name, Color color, Sprite sprite = null, bool sliced = false, Material material = null)
        {
            RectTransform rect = Rect(parent, name);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = sliced ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            image.color = color;
            image.raycastTarget = false;
            if (material != null) image.material = material;
            return image;
        }

        public static Text Text(Transform parent, string name, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft,
            Font font = null, Material material = null, bool wrap = false)
        {
            RectTransform rect = Rect(parent, name);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font != null ? font : Body;
            text.fontSize = size;
            text.color = color;
            text.alignment = anchor;
            text.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = false;
            text.raycastTarget = false;
            text.lineSpacing = 1.1f;
            if (material != null) text.material = material;
            return text;
        }

        /// <summary>設文字（一樣就不動，免得每一幀重建網格）。</summary>
        public static void Set(Text text, string value)
        {
            if (text == null) return;
            value = value ?? string.Empty;
            if (text.text != value) text.text = value;
        }

        public static void Set(Graphic graphic, Color color)
        {
            if (graphic != null && graphic.color != color) graphic.color = color;
        }
    }
}
