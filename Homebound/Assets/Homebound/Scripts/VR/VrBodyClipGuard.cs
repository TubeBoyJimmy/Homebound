using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Characters;

namespace Homebound.VR
{
    /// <summary>
    /// 頭盔（鏡頭）靠近到她的身體裡、頭貼到她腿邊、趴在地上往上看時，她「虛化」（淡出到完全看不到），離開後慢慢恢復。
    /// 2026-12-06 原本是整個畫面變黑；你同一天決定改成虛化（範圍 A：只有這三種，標記 <c>虛化==true</c>）。
    /// <list type="bullet">
    /// <item>為什麼：房間裡實際走動沒有限制，頭可以直接走進她的身體；這時看到的是模型內側，而且 R13 的反應要停留 0.3 秒才觸發。
    /// 裙襬封口（<see cref="SkirtHemCap"/>）擋得住從外面往裙子裡看，擋不住鏡頭已經在身體裡面。</item>
    /// <item>判斷（和原本變黑的一樣，見 <see cref="InsideZone"/>）：鏡頭離她的身體（<see cref="CharacterBodyVolume"/>，含裙子那一段）表面
    /// <see cref="Margin"/> 以內；或離她的腿 <see cref="PersonalSpaceMonitor.HeadToLegDistance"/> 以內；
    /// 或頭離她的腳踝 <see cref="FloorPeekHeight"/> 以下、水平離她 <see cref="FloorPeekRadius"/> 以內（趴在地上往上看）。
    /// 在這些範圍裡她完全看不到（所有 Renderer 都不畫，不靠著色程式）。2026-12-06 低角度檢查（嚴格標記）：這樣之後，鏡頭在外面時看不到內褲。</item>
    /// <item>範圍外面再多 <see cref="FadeRamp"/>：越靠近越淡（網點式，見 <see cref="CharacterFade"/>：每個像素只有畫或不畫，
    /// 她身上每一層的決定都一樣，所以淡出中也看不進裙子裡）。這一段只往外加，原本看得到的地方（E1 對話的距離、坐在她隔壁、
    /// 對面座位、蹲下撿東西）完全不受影響（測試）。</item>
    /// <item>變淡馬上跟上（這一幀就生效）；恢復花 <see cref="ReappearSeconds"/>。在 LateUpdate 和畫面繪製前（Application.onBeforeRender）各檢查一次。</item>
    /// <item>每次檢查都重新找她（重新生成、換成佔位、被藏起來都跟得上）；不再管她時（換人、這個元件關掉、切回桌面）把她的淡出歸零。</item>
    /// </list>
    /// 只有 VR 有：桌面的鏡頭走不進她的範圍。
    /// </summary>
    public sealed class VrBodyClipGuard : MonoBehaviour
    {
        public const float Margin = 0.05f;
        /// <summary>頭離她最低的點（腳踝）這個高度以下、水平離她 <see cref="FloorPeekRadius"/> 以內：趴在地上往上看。</summary>
        public const float FloorPeekHeight = 0.25f;
        public const float FloorPeekRadius = 0.7f;
        /// <summary>範圍外面多這麼遠（公尺）開始淡出，越靠近越淡。</summary>
        public const float FadeRamp = 0.10f;
        /// <summary>離開之後，從完全看不到恢復到照常要幾秒。</summary>
        public const float ReappearSeconds = 0.3f;

        VrPlayerRig _rig;
        CharacterActor _her;
        CharacterBodyVolume _volume;
        float _fade;
        float _lastTime = -1f;

        /// <summary>現在給她的淡出（0 = 照常，1 = 完全看不到）。</summary>
        public float CurrentFade => _fade;
        /// <summary>她現在完全看不到。</summary>
        public bool IsHidden => _fade >= 1f;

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
            Release();
        }

        void LateUpdate()
        {
            Check();
        }

        /// <summary>照鏡頭現在的位置更新她的淡出。</summary>
        public void Check()
        {
            Check(Time.unscaledTime);
        }

        /// <summary>照鏡頭現在的位置更新她的淡出（測試可以自己給時間）。</summary>
        public void Check(float now)
        {
            Camera cam = _rig != null ? _rig.Camera : null;
            CharacterActor her = CharacterActor.Find(CharacterIds.Heroine);
            if (her != _her)
            {
                Release();
                _her = her;
                if (her != null)
                    _volume = new CharacterBodyVolume(her.transform, her.Body != null ? her.Body.Animator : her.GetComponentInChildren<Animator>());
            }
            if (her == null || cam == null)
            {
                _lastTime = now;
                return;
            }
            _volume.Refresh();
            float target = TargetFade(_volume, cam.transform.position);
            float dt = _lastTime < 0f ? 0f : Mathf.Max(0f, now - _lastTime);
            _lastTime = now;
            _fade = Smooth(_fade, target, dt);
            CharacterFade.Attach(her.gameObject).SetFade(_fade);
        }

        /// <summary>
        /// 鏡頭在這個位置時她要不要「完全看不到」：在她的身體（含裙子）裡；頭貼到她腳邊；或趴在地上、在她附近往上看
        /// （2026-12-06 嚴格標記的低角度檢查：只剩鏡頭離地 5 cm 的兩個角度各 1 個像素，所以把貼地這一段也蓋住）。
        /// </summary>
        public static bool InsideZone(CharacterBodyVolume volume, Vector3 head)
        {
            return volume.SurfaceDistance(head, out _) < Margin                                        // 虛化==true：鏡頭在她的身體或裙子裡
                || volume.AxisDistance(head, BodyRegion.Leg) < PersonalSpaceMonitor.HeadToLegDistance  // 虛化==true：頭貼到她腿邊
                || (head.y < volume.LowestY + FloorPeekHeight && volume.HorizontalDistance(head) < FloorPeekRadius); // 虛化==true：趴在地上、在她附近往上看
        }

        /// <summary>鏡頭在這個位置時她應該淡出多少：範圍裡是 1；範圍外面 <see cref="FadeRamp"/> 以內越近越淡；再遠是 0。</summary>
        public static float TargetFade(CharacterBodyVolume volume, Vector3 head)
        {
            if (InsideZone(volume, head)) return 1f;
            float body = Ramp(volume.SurfaceDistance(head, out _) - Margin);                                       // 虛化==true
            float leg = Ramp(volume.AxisDistance(head, BodyRegion.Leg) - PersonalSpaceMonitor.HeadToLegDistance); // 虛化==true
            float floor = Ramp(head.y - (volume.LowestY + FloorPeekHeight)) * Ramp(volume.HorizontalDistance(head) - FloorPeekRadius); // 虛化==true
            return Mathf.Max(body, Mathf.Max(leg, floor));
        }

        /// <summary>離範圍邊界 outside 公尺（負的代表在裡面）時的淡出。</summary>
        static float Ramp(float outside)
        {
            if (outside <= 0f) return 1f;
            if (outside >= FadeRamp) return 0f;
            return 1f - outside / FadeRamp;
        }

        /// <summary>變淡馬上跟上；變回來每秒最多 1 / <see cref="ReappearSeconds"/>。</summary>
        public static float Smooth(float current, float target, float dt)
        {
            if (target >= current) return target;
            return Mathf.Max(target, current - Mathf.Max(0f, dt) / ReappearSeconds);
        }

        /// <summary>不再管她：她的淡出歸零（重新照常畫）。</summary>
        void Release()
        {
            if (_her != null)
            {
                CharacterFade fade = _her.GetComponent<CharacterFade>();
                if (fade != null) fade.SetFade(0f);
            }
            _her = null;
            _volume = null;
            _fade = 0f;
            _lastTime = -1f;
        }
    }
}
