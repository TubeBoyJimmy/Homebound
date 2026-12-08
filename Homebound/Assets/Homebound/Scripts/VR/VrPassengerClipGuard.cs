using System.Collections.Generic;
using UnityEngine;
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Passengers;

namespace Homebound.VR
{
    /// <summary>
    /// 穿裙子的乘客在 VR 裡的保護（R16，2026-12-07）：頭盔（鏡頭）進到她的身體或裙子裡、頭貼到她腿邊、趴在地上往上看時，
    /// 她整個不畫；離開之後再回來。範圍和女主角的一樣（<see cref="VrBodyClipGuard.InsideZone"/>），標記 <c>虛化==true</c>。
    /// <list type="bullet">
    /// <item>為什麼：裙裝母版的下襬有封底，從外面往裙子裡看只看得到裙子的布（低角度檢查，測試 PassengerSkirtR16Tests）；
    /// 但房間裡實際走動沒有限制，頭可以直接伸進裙子裡，那時看到的是裡面的深色內層。</item>
    /// <item>和女主角不同的地方：乘客的材質是很多人共用的，不能像她那樣改材質做網點式的淡出，所以只有「畫」和「不畫」兩種。
    /// 為了不在邊界上一閃一閃：進到範圍裡才不畫，退到範圍外 <see cref="VrBodyClipGuard.FadeRamp"/> 以外才回來。</item>
    /// <item>只管穿裙子的乘客（<see cref="PassengerPresence.Skirt"/>）。穿褲子的乘客和人偶不管：頭伸進去只會看到模型內側，和 R16 無關。</item>
    /// <item>離得遠的乘客（水平 <see cref="SkipDistance"/> 以外）直接略過，不算身體形狀。</item>
    /// <item>在 LateUpdate 和畫面繪製前（Application.onBeforeRender）各檢查一次；這個元件關掉、切回桌面時，藏起來的乘客全部回來。</item>
    /// </list>
    /// 只有 VR 有：桌面的鏡頭高度固定（坐著 1.15 m、站著 1.5 m），到不了這些位置。
    /// </summary>
    public sealed class VrPassengerClipGuard : MonoBehaviour
    {
        /// <summary>
        /// 頭離乘客的根節點水平這麼遠（公尺）以外直接略過。保護的範圍最遠是「趴在地上、水平 0.7 m 內」再加回來的 0.1 m，
        /// 從她身體的任何一段算起；坐著的人腳在根節點前面約 0.6 m，所以留到 2 m。
        /// </summary>
        public const float SkipDistance = 2.0f;

        sealed class Tracked
        {
            public CharacterBodyVolume Volume;
            public Renderer[] Renderers;
            public bool Hidden;
        }

        VrPlayerRig _rig;
        /// <summary>看過的乘客：穿裙子的有紀錄，其他的是 null（不用每次重查）。</summary>
        readonly Dictionary<CharacterBody, Tracked> _known = new Dictionary<CharacterBody, Tracked>();
        readonly List<CharacterBody> _stale = new List<CharacterBody>();

        /// <summary>現在有幾位乘客被藏起來。</summary>
        public int HiddenCount
        {
            get
            {
                int n = 0;
                foreach (KeyValuePair<CharacterBody, Tracked> pair in _known)
                    if (pair.Value != null && pair.Value.Hidden && pair.Key != null) n++;
                return n;
            }
        }

        /// <summary>這位乘客現在是不是被藏起來。</summary>
        public bool IsHidden(CharacterBody passenger)
        {
            return passenger != null && _known.TryGetValue(passenger, out Tracked t) && t != null && t.Hidden;
        }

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

        /// <summary>照鏡頭現在的位置更新場上穿裙子的乘客。</summary>
        public void Check()
        {
            Camera cam = _rig != null ? _rig.Camera : null;
            GameRoot root = _rig != null ? _rig.Root : null;
            PassengerCrowd crowd = root != null ? root.Passengers : null;
            if (cam == null || crowd == null)
            {
                Release();
                return;
            }
            Check(crowd.Passengers, cam.transform.position);
        }

        /// <summary>照頭的位置更新這些乘客（測試和低角度檢查可以自己給乘客和頭的位置）。</summary>
        public void Check(IReadOnlyList<CharacterBody> passengers, Vector3 head)
        {
            int alive = 0;
            for (int i = 0; i < passengers.Count; i++)
            {
                CharacterBody passenger = passengers[i];
                if (passenger == null) continue;
                alive++;
                if (!_known.TryGetValue(passenger, out Tracked t))
                {
                    t = null;
                    if (passenger.TryGetComponent(out PassengerPresence presence) && presence.Skirt)
                        t = new Tracked
                        {
                            Volume = new CharacterBodyVolume(passenger.transform, passenger.Animator),
                            Renderers = passenger.GetComponentsInChildren<Renderer>(true),
                        };
                    _known.Add(passenger, t);
                }
                if (t == null) continue;

                Vector3 flat = head - passenger.transform.position;
                flat.y = 0f;
                bool hide = false;
                if (flat.sqrMagnitude <= SkipDistance * SkipDistance)
                {
                    t.Volume.Refresh();
                    hide = t.Hidden ? ShouldStayHidden(t.Volume, head) : ShouldHide(t.Volume, head);
                }
                if (hide != t.Hidden) Apply(t, hide);
            }
            // 乘客重排、換地點之後，舊的乘客已經刪掉了：把它們的紀錄丟掉（物件不在了，不用還原）
            if (_known.Count > alive) Forget();
        }

        /// <summary>
        /// 鏡頭在這個位置時，這位穿裙子的乘客要不要開始「整個不畫」：和女主角完全看不到的範圍一樣——
        /// 鏡頭在她的身體裡（表面 5 cm 內）、頭貼到她腿邊（30 cm 內，裙子裡面都在這個範圍）、或趴在地上在她附近往上看。
        /// </summary>
        public static bool ShouldHide(CharacterBodyVolume volume, Vector3 head)
        {
            return VrBodyClipGuard.InsideZone(volume, head); // 虛化==true：穿裙子的乘客整個不畫
        }

        /// <summary>已經不畫的乘客要不要繼續不畫：退到範圍外 <see cref="VrBodyClipGuard.FadeRamp"/> 以外才回來（不然站在邊界上會一閃一閃）。</summary>
        public static bool ShouldStayHidden(CharacterBodyVolume volume, Vector3 head)
        {
            return VrBodyClipGuard.TargetFade(volume, head) > 0f; // 虛化==true：還在範圍邊上，先不回來
        }

        static void Apply(Tracked t, bool hide)
        {
            t.Hidden = hide;
            foreach (Renderer r in t.Renderers)
                if (r != null) r.forceRenderingOff = hide;
        }

        void Forget()
        {
            _stale.Clear();
            foreach (KeyValuePair<CharacterBody, Tracked> pair in _known)
                if (pair.Key == null) _stale.Add(pair.Key);
            foreach (CharacterBody gone in _stale) _known.Remove(gone);
            _stale.Clear();
        }

        /// <summary>不再管任何乘客：藏起來的全部回來（照常畫），紀錄清掉。</summary>
        public void Release()
        {
            foreach (KeyValuePair<CharacterBody, Tracked> pair in _known)
                if (pair.Key != null && pair.Value != null && pair.Value.Hidden) Apply(pair.Value, false);
            _known.Clear();
        }
    }
}
