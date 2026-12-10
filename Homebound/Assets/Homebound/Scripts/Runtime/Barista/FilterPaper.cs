using System;
using UnityEngine;
using Homebound.Interaction;
using Homebound.Runtime.Interactables;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 手沖的濾紙（第八批 bar1，使用者 2026-12-10 第 7 點）：從一疊濾紙拿一張 → 沿著接縫折一下 → 放進濾杯 → 沖完連粉一起拿起來丟進濾紙桶。
    /// 吧台上只有一張「拿得起來的濾紙」：它平常放在那一疊的最上面（原位），丟掉之後回到那一疊上面，代表下一張。
    /// <list type="bullet">
    /// <item>折：桌面是拿著它按一下左鍵；VR 是另一隻（空著的）手伸到接縫、扣一下扳機（捏一下），見 <see cref="FilterSeam"/>。</item>
    /// <item>放：濾杯上有一個收濾紙的放置點（<see cref="PourOverStation.FilterSpot"/>）：桌面對準濾杯按 E；VR 在濾杯上方放開握把。沒折的放不進去（說原因）。</item>
    /// <item>放進濾杯之後，原位換成濾杯（放開時回到濾杯，不會飛回那一疊）。濾杯裡的粉、正在沖的那一壺都記在 <see cref="PourOverStation"/>。</item>
    /// <item>拿起來：沖過、或裝過粉的，拿起來的那一刻濾杯清空（<see cref="PourOverStation.ChangeFilter"/>），這張變成「用過的」，要丟進濾紙桶（<see cref="FilterBin"/>）。
    /// 正在滴的時候拿不起來。</item>
    /// <item>放在濾杯裡時，準心對到它等於對到濾杯：拿著接粉杯對它按 E 一樣是把粉倒進濾杯。</item>
    /// </list>
    /// 原點：在那一疊上面時是濾紙的中心（攤平）；在濾杯裡時是濾杯杯口的中心（錐形往下）。
    /// </summary>
    public sealed class FilterPaper : CarryItem, IHandDriven, IToolTarget, IGrabGate
    {
        BarStation _station;
        ItemSocket _stack;
        Transform _flat;
        Transform _folded;
        Transform _cone;
        Transform _used;
        FilterSeam _seam;
        BoxCollider _body;

        /// <summary>折好了（沿著接縫折一下）。</summary>
        public bool Folded { get; private set; }
        /// <summary>用過的：沖過、或裝過粉之後從濾杯拿起來的。只能丟掉。</summary>
        public bool Used { get; private set; }
        /// <summary>現在放在濾杯裡。</summary>
        public bool InDripper => Socket != null && Socket.Owner is PourOverStation;
        /// <summary>現在在那一疊上面（還沒拿）。</summary>
        public bool OnStack => Socket != null && Socket == _stack;
        /// <summary>那一疊濾紙的放置點（這張濾紙的家）。</summary>
        public ItemSocket Stack => _stack;
        /// <summary>VR：另一隻手捏的接縫（測試用）。</summary>
        public FilterSeam Seam => _seam;

        public event Action<FilterPaper> Changed;

        public bool LocksLook => false;
        public float AutoReleaseDistance => 0f;
        public Vector3 GripPoint => transform.position;
        public string PointerHint => Used ? "對準濾紙桶按 E：丟掉" : Folded ? "對準濾杯按 E：放進去" : "按一下左鍵：沿著接縫折一下";

        public void SetupFilter(BarStation station, ItemSocket stack, Transform flat, Transform folded, Transform cone, Transform used, FilterSeam seam)
        {
            _station = station;
            _stack = stack;
            _flat = flat;
            _folded = folded;
            _cone = cone;
            _used = used;
            _seam = seam;
            _body = GetComponent<BoxCollider>();
            if (_seam != null)
            {
                _seam.Setup(this);
                _seam.SetActive(false);
            }
            Show();
        }

        /// <summary>沿著接縫折一下（已經折過、用過的不會再折）。</summary>
        public void Fold()
        {
            if (Folded || Used) return;
            Folded = true;
            if (_seam != null) _seam.SetActive(false);
            if (_station != null) _station.Sound.Raise(BarCue.FilterFold, transform.position);
            Show();
            Changed?.Invoke(this);
        }

        // ---- 抓、放 ----

        public bool CanGrab(HandSide hand, out string reason)
        {
            reason = null;
            if (InDripper && _station != null && _station.PourOver != null && _station.PourOver.StillDripping)
            {
                reason = "還在滴，等它滴完再拿";
                return false;
            }
            return true;
        }

        public override void OnGrabbed(HandSide hand)
        {
            bool fromStack = OnStack;
            bool fromDripper = InDripper;
            base.OnGrabbed(hand);
            if (fromStack && _station != null) _station.Sound.Raise(BarCue.FilterTake, transform.position);
            if (fromDripper && _station != null && _station.PourOver != null)
            {
                // 沖過、或裝過粉：連粉一起拿起來，濾杯清空；這一張要丟掉
                if (_station.PourOver.HasUsedContents)
                {
                    Used = true;
                    _station.PourOver.ChangeFilter();
                    _station.Sound.Raise(BarCue.FilterLift, transform.position);
                }
                // 拿起來之後放開：乾淨的回到那一疊上面；用過的直接飛進濾紙桶（寬鬆：放錯地方也不會弄丟）
                if (!Used) SetHome(_stack);
                else if (_station.FilterBin != null) SetHome(_station.FilterBin.Socket);
            }
            Show();
            Changed?.Invoke(this);
        }

        public override void OnReleased(HandSide hand)
        {
            if (_seam != null) _seam.SetActive(false);
            base.OnReleased(hand);
        }

        /// <summary>放進濾杯了（濾杯的放置點呼叫）：之後放開就回到濾杯。</summary>
        internal void OnPlacedInDripper(ItemSocket dripperSpot)
        {
            SetHome(dripperSpot);
            Show();
            Changed?.Invoke(this);
        }

        /// <summary>回到那一疊上面（一開始、丟掉之後、乾淨的放開之後）：變回一張新的、攤平的濾紙。</summary>
        internal void OnBackOnStack()
        {
            Folded = false;
            Used = false;
            Show();
            Changed?.Invoke(this);
        }

        /// <summary>丟進濾紙桶：這一張不見了，那一疊上面換成新的一張。</summary>
        public void Discard()
        {
            bool used = Used;
            Used = false;
            Folded = false;
            SetHome(_stack);
            if (Socket != null) Socket.NotifyTaken(this);
            ReturnHomeNow();
            if (_station != null) _station.NotifyFilterDiscarded(used);
            Show();
            Changed?.Invoke(this);
        }

        /// <summary>重新開店：濾紙回到那一疊上面（濾杯裡的拿掉）。</summary>
        public void ResetToStack()
        {
            if (IsHeld) return;
            Used = false;
            Folded = false;
            SetHome(_stack);
            ReturnHomeNow();
            Show();
        }

        // ---- 手 ----

        public void DriveByPointer(in PointerDrive pointer)
        {
            // 桌面：拿著濾紙按一下左鍵＝沿著接縫折一下
            if (pointer.UseDown && !Folded && !Used) Fold();
        }

        public void DriveByHand(HandSide hand, Vector3 position, Quaternion rotation, float deltaTime)
        {
            // VR：拿著的時候，接縫讓另一隻手捏得到（桌面不開：拿在鏡頭前面的東西不能擋準心）
            if (_seam != null) _seam.SetActive(!Folded && !Used);
        }

        // ---- 放在濾杯裡時，準心對到它等於對到濾杯 ----

        public bool CanUse(IGrabbable tool, out string reason)
        {
            reason = string.Empty;
            if (!InDripper || _station == null || _station.PourOver == null) return false;
            return _station.PourOver.Dripper.CanUse(tool, out reason);
        }

        public void Use(IGrabbable tool, HandSide hand)
        {
            _station.PourOver.Dripper.Use(tool, hand);
        }

        public string UseVerb(IGrabbable tool) => _station != null && _station.PourOver != null ? _station.PourOver.Dripper.UseVerb(tool) : string.Empty;

        // ---- 外觀 ----

        void Show()
        {
            bool cone = InDripper || Used;
            // 在那一疊上面時，最上面那一張由那一疊的網格畫（少畫一次）；拿起來之後才畫自己
            if (_flat != null) _flat.gameObject.SetActive(!cone && !Folded && !OnStack);
            if (_folded != null) _folded.gameObject.SetActive(!cone && Folded);
            if (_cone != null) _cone.gameObject.SetActive(cone);
            // 濾杯裡的粉由濾杯自己的粉床畫；這裡只畫拿起來之後、錐形濾紙裡的濕粉
            if (_used != null) _used.gameObject.SetActive(Used && !InDripper);
            if (_body != null)
            {
                // 攤平時是一片薄薄的扇形；錐形（在濾杯裡、拿著用過的）時蓋住杯口，準心對濾杯的上面就是對到它
                if (cone)
                {
                    _body.center = new Vector3(0f, BaristaLayout.FilterAboveRim / 2f, 0f);
                    _body.size = new Vector3(2f * BaristaLayout.DripperRimRadius + 0.012f, BaristaLayout.FilterAboveRim + 0.012f, 2f * BaristaLayout.DripperRimRadius + 0.012f);
                }
                else
                {
                    _body.center = new Vector3(0f, 0.004f, 0f);
                    _body.size = new Vector3(BaristaLayout.FilterFlatWidth, 0.012f, BaristaLayout.FilterFlatDepth);
                }
            }
        }

        /// <summary>濾杯裡的粉、水變了（外觀的濕粉跟著變）。</summary>
        internal void RefreshLook() => Show();
    }

    /// <summary>
    /// 濾紙的接縫（VR）：拿著濾紙時，另一隻空著的手伸過來扣扳機＝捏一下接縫，濾紙就折好了。
    /// 只有拿在 VR 的手上、還沒折的時候才開（桌面拿在鏡頭前面，不能擋準心）。
    /// </summary>
    public sealed class FilterSeam : MonoBehaviour, IPressable, Homebound.Runtime.Locations.IAuditAimTarget
    {
        FilterPaper _paper;
        Collider _collider;

        public string InteractableName => "濾紙的接縫（捏一下：折）";
        /// <summary>地點的共通檢查用：接縫平常是關著的（只有拿在 VR 的手上才打開），準心對到的是濾紙本身。</summary>
        public Component AuditAimTarget => _paper;

        internal void Setup(FilterPaper paper)
        {
            _paper = paper;
            _collider = GetComponent<Collider>();
        }

        internal void SetActive(bool on)
        {
            if (_collider == null) _collider = GetComponent<Collider>();
            if (_collider != null && _collider.enabled != on) _collider.enabled = on;
        }

        public bool IsActive => _collider != null && _collider.enabled;

        public void OnPressed()
        {
            if (_paper != null) _paper.Fold();
        }
    }

    /// <summary>
    /// 濾紙桶（第八批 bar1）：放置點（桌面：拿著濾紙對準桶口按 E；VR：在桶口上方放開握把）。放進來的濾紙就丟掉了，
    /// 那一疊上面換成新的一張。掛在桶口的放置點上。
    /// </summary>
    [RequireComponent(typeof(ItemSocket))]
    public sealed class FilterBin : MonoBehaviour
    {
        BarStation _station;

        public ItemSocket Socket { get; private set; }
        /// <summary>丟了幾張（測試用）。</summary>
        public int Tossed { get; private set; }

        public void Setup(BarStation station)
        {
            _station = station;
            Socket = GetComponent<ItemSocket>();
            Socket.Owner = this;
            Socket.Placed += item =>
            {
                if (!(item is FilterPaper paper)) return;
                Tossed++;
                _station.Sound.Raise(BarCue.FilterToss, transform.position, string.Empty, paper.Used ? 1f : 0f);
                paper.Discard();
            };
        }
    }
}
