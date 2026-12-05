using UnityEngine;
using UnityEngine.UI;
using ChikanTrain.Core;

namespace ChikanTrain.UI
{
    /// Phase 2 HUD（DESIGN.md §5 Phase 2）：滿足度、可疑值、車廂倒數、到站結算面板。全部運行時生成。
    public class Hud : MonoBehaviour
    {
        const float SettlePanelSeconds = 6f;

        Text _satText, _susText, _stationText, _settleText;
        GameObject _panel;
        float _panelTimer;

        void Start()
        {
            var canvasGo = new GameObject("HudCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            canvasGo.AddComponent<GraphicRaycaster>();

            _stationText = MakeLabel(canvasGo.transform, "Station", new Vector2(20f, -20f), TextAnchor.UpperLeft);
            _satText = MakeLabel(canvasGo.transform, "Satisfaction 0", new Vector2(20f, -60f), TextAnchor.UpperLeft);
            _susText = MakeLabel(canvasGo.transform, "Suspicion 0", new Vector2(20f, -100f), TextAnchor.UpperLeft);

            _panel = new GameObject("SettlePanel");
            _panel.transform.SetParent(canvasGo.transform, false);
            var img = _panel.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0.6f);
            StretchFull(_panel.GetComponent<RectTransform>());

            _settleText = MakeLabel(_panel.transform, string.Empty, Vector2.zero, TextAnchor.MiddleCenter);
            StretchFull(_settleText.GetComponent<RectTransform>());
            _panel.SetActive(false);

            if (GameSession.Instance != null)
            {
                GameSession.Instance.OnStationArrived += ShowSettle;
            }
        }

        void ShowSettle()
        {
            var s = GameSession.Instance;
            if (s == null) return;
            _settleText.text = $"— 第{s.stationIndex - 1}站到站 —\n本輪滿足度：{s.satisfaction:F0}\n可疑值：{s.suspicion:F0}";
            _panel.SetActive(true);
            _panelTimer = SettlePanelSeconds;
        }

        void Update()
        {
            var s = GameSession.Instance;
            if (s != null)
            {
                _satText.text = $"滿足度 {s.satisfaction:F0}";
                _susText.text = $"可疑值 {s.suspicion:F0}";
                _stationText.text = $"第{s.stationIndex}站　{s.stationTimer:F0}s";
            }
            if (_panelTimer > 0f)
            {
                _panelTimer -= Time.deltaTime;
                if (_panelTimer <= 0f) _panel.SetActive(false);
            }
        }

        static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        Text MakeLabel(Transform parent, string text, Vector2 anchoredPos, TextAnchor alignment)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.text = text;
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = 22;
            t.color = Color.white;
            t.alignment = alignment;
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(400f, 40f);
            return t;
        }
    }
}