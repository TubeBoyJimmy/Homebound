using UnityEngine;
using Homebound.Runtime.Characters;

namespace Homebound.VR
{
    /// <summary>
    /// 頭盔（鏡頭）進到她的身體裡面時，這一幀就整個變黑，離開就恢復（2026-12-06，R16 的低角度檢查）。
    /// <list type="bullet">
    /// <item>為什麼：房間裡實際走動沒有限制，頭可以直接走進她的身體；這時看到的是模型內側，而且 R13 的反應要停留 0.3 秒才觸發。
    /// 裙襬封口（<see cref="SkirtHemCap"/>）擋得住從外面往裙子裡看，擋不住鏡頭已經在身體裡面。</item>
    /// <item>判斷：鏡頭離她的身體（<see cref="CharacterBodyVolume"/>，和 R13 同一套，含裙子那一段）表面 <see cref="Margin"/> 以內，
    /// 或離她的腿 <see cref="PersonalSpaceMonitor.HeadToLegDistance"/> 以內（頭貼到她腳邊；R13 要停留 0.3 秒才反應，這裡不等）。
    /// 多留的距離涵蓋畫面繪製前頭盔最後一次更新的移動量。2026-12-06 低角度檢查（嚴格標記）：這樣之後，鏡頭在外面時站姿看不到內褲。</item>
    /// <item>趴在地上往上看（頭離她的腳踝 <see cref="FloorPeekHeight"/> 以下、水平離她 <see cref="FloorPeekRadius"/> 以內）也變黑；一般蹲下時頭在 0.6 m 以上，不受影響。</item>
    /// <item>在 LateUpdate 和畫面繪製前（Application.onBeforeRender）各檢查一次。變黑的方式是鏡頭什麼都不畫、背景改成黑色。</item>
    /// </list>
    /// 只有 VR 有：桌面的鏡頭走不進她的範圍。
    /// </summary>
    public sealed class VrBodyClipGuard : MonoBehaviour
    {
        public const float Margin = 0.05f;
        /// <summary>頭離她最低的點（腳踝）這個高度以下、水平離她 <see cref="FloorPeekRadius"/> 以內：趴在地上往上看，也變黑。</summary>
        public const float FloorPeekHeight = 0.25f;
        public const float FloorPeekRadius = 0.7f;

        VrPlayerRig _rig;
        bool _black;
        int _savedMask;
        CameraClearFlags _savedFlags;
        Color _savedColor;

        /// <summary>現在是不是整個變黑。</summary>
        public bool IsBlack => _black;

        public void Init(VrPlayerRig rig)
        {
            _rig = rig;
        }

        void OnEnable()
        {
            Application.onBeforeRender += Check;
        }

        void OnDisable()
        {
            Application.onBeforeRender -= Check;
            Restore();
        }

        void LateUpdate()
        {
            Check();
        }

        /// <summary>鏡頭在她身體裡就變黑，離開就恢復。</summary>
        public void Check()
        {
            Camera cam = _rig != null ? _rig.Camera : null;
            if (cam == null) return;
            CharacterBodyVolume volume = _rig.Root != null && _rig.Root.PersonalSpace != null ? _rig.Root.PersonalSpace.Volume : null;
            bool inside = volume != null && ShouldBlack(volume, cam.transform.position);
            if (inside && !_black)
            {
                _savedMask = cam.cullingMask;
                _savedFlags = cam.clearFlags;
                _savedColor = cam.backgroundColor;
                cam.cullingMask = 0;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                _black = true;
            }
            else if (!inside && _black)
            {
                Restore();
            }
        }

        /// <summary>
        /// 鏡頭在這個位置要不要變黑：在她的身體（含裙子）裡；頭貼到她腳邊；或趴在地上、在她附近往上看
        /// （2026-12-06 嚴格標記的低角度檢查：只剩鏡頭離地 5 cm 的兩個角度各 1 個像素，所以把貼地這一段也蓋住）。
        /// 你 2026-12-06 提出：這三種情境要改成「虛化」（她慢慢淡出，不是整個畫面變黑），標記 虛化==true；改好之前先變黑。
        /// </summary>
        public static bool ShouldBlack(CharacterBodyVolume volume, Vector3 head)
        {
            return volume.SurfaceDistance(head, out _) < Margin                                        // 虛化==true：鏡頭在她的身體或裙子裡
                || volume.AxisDistance(head, BodyRegion.Leg) < PersonalSpaceMonitor.HeadToLegDistance  // 虛化==true：頭貼到她腿邊
                || (head.y < volume.LowestY + FloorPeekHeight && volume.HorizontalDistance(head) < FloorPeekRadius); // 虛化==true：趴在地上、在她附近往上看
        }

        void Restore()
        {
            if (!_black) return;
            _black = false;
            Camera cam = _rig != null ? _rig.Camera : null;
            if (cam == null) return;
            cam.cullingMask = _savedMask;
            cam.clearFlags = _savedFlags;
            cam.backgroundColor = _savedColor;
        }
    }
}
