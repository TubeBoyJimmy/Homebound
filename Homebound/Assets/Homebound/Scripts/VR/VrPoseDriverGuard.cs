using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;

namespace Homebound.VR
{
    /// <summary>
    /// 姿勢元件（Tracked Pose Driver）被取消之後救回來（2026-12-06 試玩：拿下頭盔、按快捷鍵，戴回去兩隻手停在原地，按鍵照樣能用）。
    /// <list type="bullet">
    /// <item>很可能的原因（讀 Input System 1.20.1 原始碼推論，用反射重現過；還沒在真的焦點變化、頭盔上看到）：
    /// Unity 6000.5 以後，Editor 裡遊戲畫面每次取得、失去焦點，Input System 會取消所有裝置上進行中的動作，
    /// 但不改裝置的數值（<c>InputManager.SkipEventDueToEditorBehaviour</c>）。</item>
    /// <item>姿勢元件只在通知裡更新「有沒有追蹤」：被取消就記成「沒有追蹤」、不再套用位置。手把的追蹤狀態一直是「有追蹤」、數值沒變，
    /// 就不會再有新的通知，手一直停住。按鍵按下去數值會變，所以照樣能用。</item>
    /// <item>修法：裝置自己說有追蹤、元件的追蹤狀態動作卻閒著（Waiting）連續幾幀，就停用再啟用元件。
    /// 動作重新啟用時會讀一次現在的值，元件就恢復了。剛啟用的那一幀本來就是閒著，所以要連續幾幀才算。
    /// 平常（沒有被取消）不會重新啟動：測試 VrPoseTrackingTests 檢查重新啟動的次數。</item>
    /// </list>
    /// </summary>
    public sealed class VrPoseDriverGuard
    {
        /// <summary>連續幾幀「閒著」才重新啟動（剛啟用的動作下一次更新才會讀到值）。</summary>
        public const int StaleFrames = 3;
        /// <summary>重新啟動之後至少隔多久才會再重新啟動（秒）：萬一重新啟動也救不回來，不會每幾幀就重來一次、洗版。</summary>
        public const float RestartCooldown = 1f;

        readonly TrackedPoseDriver _driver;
        int _staleFrames;
        float _nextAllowed = float.NegativeInfinity;

        public VrPoseDriverGuard(TrackedPoseDriver driver)
        {
            _driver = driver;
        }

        /// <summary>重新啟動過幾次（測試、診斷用）。</summary>
        public int Restarts { get; private set; }

        /// <summary>
        /// 每幀呼叫一次。deviceTracked：裝置自己回報的追蹤狀態有沒有「位置」（直接讀數值，不看動作的階段）。
        /// 元件被停用時（測試自己擺位置）不檢查、也不會把它打開。回傳這一幀有沒有重新啟動。
        /// </summary>
        public bool Check(bool deviceTracked)
        {
            InputAction state = _driver != null && _driver.enabled ? _driver.trackingStateInput.action : null;
            bool stale = deviceTracked && state != null && state.enabled && state.controls.Count > 0 && state.phase == InputActionPhase.Waiting;
            if (!stale)
            {
                _staleFrames = 0;
                return false;
            }
            if (++_staleFrames < StaleFrames || UnityEngine.Time.unscaledTime < _nextAllowed) return false;
            _staleFrames = 0;
            _nextAllowed = UnityEngine.Time.unscaledTime + RestartCooldown;
            Restarts++;
            _driver.enabled = false;
            _driver.enabled = true;
            return true;
        }
    }
}
