using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Homebound.VR
{
    /// <summary>
    /// VR 的世界空間文字（對話框、手腕面板、手上的提示）。
    /// 用 UGUI 的 Text 加上系統字型：TextMeshPro 的預設字型沒有中文，系統字型（微軟正黑體）有。
    /// 文字和底色永遠畫在最上層（不會被車廂的牆、椅背擋住）。
    /// </summary>
    public static class VrText
    {
        /// <summary>依序找系統字型；Windows 一定有微軟正黑體。</summary>
        static readonly string[] FontNames =
        {
            "Microsoft JhengHei UI", "Microsoft JhengHei", "PMingLiU", "Microsoft YaHei UI", "Noto Sans CJK TC", "Arial Unicode MS", "Arial",
        };

        /// <summary>
        /// VR 畫布的排序（排在一般的透明物件之後）：對話框、選單用這個。畫的先後（小的先畫）：
        /// 對話框、選單（100，永遠在最上層）→ 手和射線（<see cref="VrHand.DrawOrder"/>，200，才不會被面板蓋住）
        /// → 手上的提示、手腕面板（<see cref="OverHandsOrder"/>，300）→ 移動時的暗角（XRI 範例，30010，照樣蓋住全部）。
        /// </summary>
        public const int SortingOrder = 100;
        /// <summary>
        /// 排在手之後的畫布。手上的提示永遠在最上層，不會被手蓋住；手腕面板照深度比
        /// （手在面板前面時手擋住面板、面板在手前面時面板擋住手；面板不寫深度，所以一定要比手晚畫）。
        /// </summary>
        public const int OverHandsOrder = 300;

        static Font s_Font;
        static Material s_OnTop;

        public static Font Font
        {
            get
            {
                if (s_Font == null) s_Font = Font.CreateDynamicFontFromOSFont(FontNames, 32);
                return s_Font;
            }
        }

        /// <summary>UGUI 的預設 shader，但深度測試改成永遠通過：面板不會被場景裡的東西遮住。</summary>
        public static Material OnTopMaterial
        {
            get
            {
                if (s_OnTop == null)
                {
                    s_OnTop = new Material(Shader.Find("UI/Default")) { name = "VR UI（最上層）" };
                    s_OnTop.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
                }
                return s_OnTop;
            }
        }

        /// <summary>建一個世界空間的畫布：1 個單位 = 1 公釐。sortingOrder 見 <see cref="SortingOrder"/>。</summary>
        public static Canvas CreateCanvas(string name, Transform parent, Vector2 sizeMillimeters, int sortingOrder = SortingOrder)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 3f; // 文字用比較高的解析度產生，頭盔裡比較清楚
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = sizeMillimeters;
            rect.localScale = Vector3.one * 0.001f;
            return canvas;
        }

        /// <summary>在 parent 左上角放一個區塊（位置、大小用公釐，往下為正）。</summary>
        public static RectTransform Block(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        /// <param name="onTop">true：永遠畫在最上層（對話框）；false：和場景一樣會被前面的東西擋住（手腕面板）。</param>
        public static Image CreateImage(Transform parent, string name, Color color, bool onTop = true)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.color = color;
            if (onTop) image.material = OnTopMaterial;
            image.raycastTarget = false;
            return image;
        }

        public static Text CreateText(Transform parent, string name, int fontSize, Color color, TextAnchor alignment = TextAnchor.UpperLeft, bool onTop = true)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<Text>();
            text.font = Font;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = false;
            if (onTop) text.material = OnTopMaterial;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>文字在指定寬度下需要的高度（公釐）。</summary>
        public static float HeightFor(Text text, float width)
        {
            text.rectTransform.sizeDelta = new Vector2(width, text.rectTransform.sizeDelta.y);
            return Mathf.Ceil(text.preferredHeight);
        }

        /// <summary>讓一個物件面向頭（只轉水平方向，畫面裡不會歪斜）。</summary>
        public static void FaceAwayFrom(Transform panel, Vector3 head)
        {
            Vector3 away = panel.position - head;
            away.y = 0f;
            if (away.sqrMagnitude > 1e-6f) panel.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
        }
    }
}
