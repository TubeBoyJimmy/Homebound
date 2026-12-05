using UnityEngine;
using Homebound.Interaction;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Player
{
    /// <summary>
    /// 第一人稱控制：身體負責左右轉，相機負責上下看。
    /// 移動限制在車廂內，而且走不進角色周圍的範圍（R13，見 PlayerSpace）。
    /// 坐下、站起時，位置同樣經過範圍檢查（由座位在接受意圖前判斷）。
    /// </summary>
    public class FirstPersonController : MonoBehaviour
    {
        public const float StandingEyeHeight = 1.6f;
        public const float SeatedEyeHeight = 1.15f;

        const float WalkSpeed = 1.6f;   // 公尺／秒，車廂內慢走
        const float MaxPitch = 80f;     // 上下看的角度上限，避免視角翻過頭
        const float WallMargin = 0.25f; // 與側牆保持的距離（公尺）
        const float EndMargin = 0.5f;   // 與車廂兩端保持的距離（公尺）

        Camera _camera;
        IPlayerMotionInput _input;
        InteractionRouter _router;
        SeatSpot _seat;
        float _pitch;

        public Camera Camera => _camera;
        public bool IsSeated => _seat != null;

        public void Init(Camera playerCamera, IPlayerMotionInput input, InteractionRouter router)
        {
            _camera = playerCamera;
            _input = input;
            if (_router != null) _router.IntentHandled -= OnIntentHandled;
            _router = router;
            if (_router != null) _router.IntentHandled += OnIntentHandled;
        }

        /// <summary>換成別的移動輸入（測試用）。</summary>
        public void SetMotionInput(IPlayerMotionInput input)
        {
            _input = input;
        }

        /// <summary>讓身體和視線轉向某個點（測試、劇情演出用）。</summary>
        public void FaceTowards(Vector3 worldPoint)
        {
            Vector3 eye = _camera.transform.position;
            Vector3 flat = worldPoint - eye;
            flat.y = 0f;
            if (flat.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);

            Vector3 toTarget = worldPoint - eye;
            float horizontal = new Vector2(toTarget.x, toTarget.z).magnitude;
            _pitch = Mathf.Clamp(-Mathf.Atan2(toTarget.y, horizontal) * Mathf.Rad2Deg, -MaxPitch, MaxPitch);
            _camera.transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        void Update()
        {
            if (_camera == null || _input == null) return;

            Vector2 look = _input.Look;
            transform.Rotate(0f, look.x, 0f);
            _pitch = Mathf.Clamp(_pitch - look.y, -MaxPitch, MaxPitch);
            _camera.transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);

            if (IsSeated) return; // 坐著時不能走，要先站起來

            Vector2 move = _input.Move;
            if (move.sqrMagnitude < 1e-6f) return;
            Vector3 delta = (transform.right * move.x + transform.forward * move.y) * (WalkSpeed * Time.deltaTime);
            delta.y = 0f;
            transform.position = ResolveMove(transform.position, delta);
        }

        /// <summary>
        /// 這一步實際能走到哪裡：先限制在車廂內，再確認沒有進入角色的範圍。
        /// 整步不行就試著只沿 X 或只沿 Z 滑動；都不行就停在原地。
        /// 每個候選位置都是「先夾在車廂內、再檢查範圍」，所以不會被牆邊限制推回角色範圍裡。
        /// </summary>
        public static Vector3 ResolveMove(Vector3 from, Vector3 delta)
        {
            Vector3 full = ClampToCar(from + delta);
            if (PlayerSpace.Allows(from, full)) return full;

            Vector3 alongX = ClampToCar(new Vector3(from.x + delta.x, 0f, from.z));
            if (PlayerSpace.Allows(from, alongX)) return alongX;

            Vector3 alongZ = ClampToCar(new Vector3(from.x, 0f, from.z + delta.z));
            if (PlayerSpace.Allows(from, alongZ)) return alongZ;

            return from;
        }

        /// <summary>限制在車廂內（車廂中心在原點；M5 改成地點場景後改用地點的邊界）。</summary>
        public static Vector3 ClampToCar(Vector3 position)
        {
            float halfWidth = TrainCarBuilder.CarWidth / 2f - WallMargin;
            float halfLength = TrainCarBuilder.CarLength / 2f - EndMargin;
            position.x = Mathf.Clamp(position.x, -halfWidth, halfWidth);
            position.z = Mathf.Clamp(position.z, -halfLength, halfLength);
            position.y = 0f;
            return position;
        }

        void OnIntentHandled(IntentResult result)
        {
            if (!result.Accepted) return;
            if (result.Intent.Kind == IntentKind.Sit && result.Intent.Target is SeatSpot seat) SitOn(seat);
            else if (result.Intent.Kind == IntentKind.Stand) StandUp();
        }

        void SitOn(SeatSpot seat)
        {
            _seat = seat;
            transform.position = seat.SitPosition; // SeatSpot.CanSit 已確認不在角色範圍內
            transform.rotation = Quaternion.LookRotation(seat.FacingDirection, Vector3.up);
            SetEyeHeight(SeatedEyeHeight);
        }

        void StandUp()
        {
            if (_seat == null) return;
            transform.position = _seat.StandPosition; // SeatSpot.CanLeave 已確認不在角色範圍內
            _seat = null;
            SetEyeHeight(StandingEyeHeight);
        }

        void SetEyeHeight(float height)
        {
            Vector3 p = _camera.transform.localPosition;
            p.y = height;
            _camera.transform.localPosition = p;
        }

        void OnDestroy()
        {
            if (_router != null) _router.IntentHandled -= OnIntentHandled;
        }
    }
}
