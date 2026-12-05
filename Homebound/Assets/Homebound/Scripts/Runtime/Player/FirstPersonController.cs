using UnityEngine;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Player
{
    /// <summary>
    /// 桌面第一人稱控制：只讀輸入抽象層，不直接讀裝置。
    /// 身體負責左右轉，相機負責上下看；位置限制在車廂內。
    /// </summary>
    public class FirstPersonController : MonoBehaviour
    {
        const float WalkSpeed = 1.6f;   // 公尺／秒，車廂內慢走
        const float MaxPitch = 80f;     // 上下看的角度上限，避免視角翻過頭
        const float WallMargin = 0.25f; // 與側牆保持的距離（公尺）
        const float EndMargin = 0.5f;   // 與車廂兩端保持的距離（公尺）

        Camera _cam;
        IInteractionDevice _device;
        float _pitch;

        public void Init(Camera cam, IInteractionDevice device)
        {
            _cam = cam;
            _device = device;
        }

        void Update()
        {
            // Init 之前的那一幀先跳過
            if (_cam == null || _device == null) return;

            if (_device is DesktopInteractionDevice desktop) desktop.PollLockToggle();

            Vector2 look = _device.LookDelta;
            transform.Rotate(0f, look.x, 0f);
            _pitch = Mathf.Clamp(_pitch - look.y, -MaxPitch, MaxPitch);
            _cam.transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);

            Vector2 move = _device.MoveAxis;
            Vector3 dir = transform.right * move.x + transform.forward * move.y;
            Vector3 pos = transform.position + dir * (WalkSpeed * Time.deltaTime);

            // 車廂中心在原點（M5 改成地點場景後再改用地點的邊界）
            float halfWidth = TrainCarBuilder.CarWidth / 2f - WallMargin;
            float halfLength = TrainCarBuilder.CarLength / 2f - EndMargin;
            pos.x = Mathf.Clamp(pos.x, -halfWidth, halfWidth);
            pos.z = Mathf.Clamp(pos.z, -halfLength, halfLength);
            pos.y = 0f;
            transform.position = pos;
        }

        void OnDestroy()
        {
            // 離開 Play Mode 時把游標還給使用者
            if (_device is DesktopInteractionDevice desktop) desktop.Unlock();
        }
    }
}
