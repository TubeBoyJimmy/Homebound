using UnityEngine;
using UnityEngine.UI;
using Homebound.Interaction;

namespace Homebound.VR
{
    /// <summary>
    /// 左手手腕上方的小面板（DESIGN.md §4.4：DebugOverlay 在 VR 是手腕面板）。顯示 VR 的狀態
    /// （執行環境、頭盔的更新率與解析度、手把被當成哪一種、每秒幀數），加上桌面除錯面板（F1）的內容。
    /// 在 VR 選單打開（VrComfort.WristPanel），而且左手有追蹤時才顯示。只顯示，不能操作。
    /// 2026-12-06 試玩：原本 24 × 27 公分、一開始就顯示，手把還沒追蹤時幾乎貼在臉上；改成小一點、預設關。
    /// </summary>
    public sealed class VrWristPanel : MonoBehaviour
    {
        const float Width = 150f;   // 公釐
        const float Height = 170f;
        /// <summary>在手把上方、靠手腕這一側（手把的本地座標，公尺）。</summary>
        static readonly Vector3 OffsetFromHand = new Vector3(0f, 0.10f, -0.06f);

        VrPlayerRig _rig;
        Transform _hand;
        Canvas _canvas;
        Text _text;
        float _nextRefresh;
        float _fpsSeconds;
        int _fpsFrames;
        float _fps;

        public bool Visible
        {
            get => _canvas != null && _canvas.enabled;
            set { if (_canvas != null) _canvas.enabled = value; }
        }

        /// <summary>最近一次產生的文字（測試、除錯用；面板關著時也會更新）。</summary>
        public string LastText { get; private set; } = string.Empty;

        public static VrWristPanel Create(Transform parent, Transform hand, VrPlayerRig rig)
        {
            // 排在手之後畫、照深度比：手在面板前面時看得到手，面板在手前面時擋住手（VrText.OverHandsOrder）
            Canvas canvas = VrText.CreateCanvas("VR 手腕面板", parent, new Vector2(Width, Height), VrText.OverHandsOrder);
            var panel = canvas.gameObject.AddComponent<VrWristPanel>();
            panel._canvas = canvas;
            panel._hand = hand;
            panel._rig = rig;
            // 手腕面板不畫在最上層：手舉到面前抓東西時，不會整片擋住視線
            Image back = VrText.CreateImage(canvas.transform, "底色", new Color(0.03f, 0.04f, 0.06f, 0.85f), onTop: false);
            back.rectTransform.anchorMin = Vector2.zero;
            back.rectTransform.anchorMax = Vector2.one;
            back.rectTransform.offsetMin = Vector2.zero;
            back.rectTransform.offsetMax = Vector2.zero;
            panel._text = VrText.CreateText(canvas.transform, "內容", 6, new Color(0.9f, 0.93f, 1f), onTop: false);
            VrText.Block(panel._text.rectTransform, 10f, 8f, Width - 20f, Height - 16f);
            panel._text.verticalOverflow = VerticalWrapMode.Truncate;
            return panel;
        }

        void LateUpdate()
        {
            _fpsSeconds += Time.unscaledDeltaTime;
            _fpsFrames++;
            if (_fpsSeconds >= 0.5f)
            {
                _fps = _fpsFrames / _fpsSeconds;
                _fpsSeconds = 0f;
                _fpsFrames = 0;
            }

            if (_hand != null && _rig != null && _rig.Camera != null)
            {
                transform.position = _hand.TransformPoint(OffsetFromHand);
                Vector3 away = transform.position - _rig.Camera.transform.position;
                if (away.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
            }

            if (Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + 0.25f;
            LastText = Build();
            if (Visible) _text.text = LastText;
        }

        /// <summary>面板的文字。</summary>
        public string Build()
        {
            if (_rig == null) return string.Empty;
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("VR 狀態（在 VR 選單開關）");
            sb.AppendLine("執行方式：" + (_rig.Session != null ? _rig.Session.Name : "？"));
            sb.AppendLine("執行環境：" + VrDiagnostics.Runtime());
            sb.AppendLine("頭盔：" + (_rig.HeadTracked ? "追蹤中" : "沒有追蹤") + "，" + VrDiagnostics.Display());
            sb.AppendLine(VrDiagnostics.Controllers());
            sb.AppendLine($"每秒 {_fps:0} 幀（{(_fps > 0f ? 1000f / _fps : 0f):0.0} ms）");
            InteractionRouter router = _rig.Router;
            if (router != null)
            {
                IGrabbable left = router.HeldIn(HandSide.Left);
                IGrabbable right = router.HeldIn(HandSide.Right);
                sb.AppendLine($"左手：{(left == null ? "（空）" : left.InteractableName)}　右手：{(right == null ? "（空）" : right.InteractableName)}　{(router.IsSeated ? "坐著" : "站著")}");
            }
            string overlay = _rig.Root != null && _rig.Root.Overlay != null ? _rig.Root.Overlay.BuildText() : string.Empty;
            // 最後一行是桌面的按鍵說明，VR 用不到
            int keys = overlay.LastIndexOf("按鍵：", System.StringComparison.Ordinal);
            if (keys >= 0) overlay = overlay.Substring(0, keys);
            sb.Append("──\n").Append(overlay.TrimEnd());
            return sb.ToString();
        }
    }
}
