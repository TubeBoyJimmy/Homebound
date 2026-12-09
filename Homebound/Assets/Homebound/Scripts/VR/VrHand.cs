using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.UI;
using Homebound.Interaction;
using Homebound.Runtime.Barista;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Player;

namespace Homebound.VR
{
    /// <summary>
    /// 一隻 VR 手（手把）：讀握把、扳機、A／X，找出手邊和手指方向的東西，把動作變成意圖送進路由器（§2.9 的 VR 欄）。
    /// 所有效果都經過 <see cref="InteractionRouter.Submit"/>：這裡不直接改任何物件，也沒有任何「碰到角色」的路徑（R12、R13）。
    /// <list type="bullet">
    /// <item>手邊、手指方向的目標用物理查詢找（和桌面的準心 <see cref="DesktopAim"/> 同一套碰撞體），
    /// 不在每個吊環上掛 XRI 的互動元件（地點換一次就重建幾百個）。</item>
    /// <item>手指尖戳到按鈕 → 按下（只限按鈕；出入口要用扳機）。</item>
    /// <item>拿著物品、把手伸向她停 0.5 秒 → 遞給她（<see cref="OfferGesture"/>）。</item>
    /// <item>抓著吊環、扶桿時手離開太遠 → 自動放開。</item>
    /// <item>外觀是真人的手（v1，2026-12-07：照女主角的 VRoid 手改成男性比例的動漫手＋白色襯衫袖口＋深色西裝袖子，建立器可以換成任何人形模型當來源；<see cref="VrHandModel"/>），
    /// 手指由 <see cref="HandPoseDriver"/> 跟著扳機、握把、拇指的觸碰動，抓著吊環、扶桿時換成握持的手勢（只看路由器的結果）。</item>
    /// </list>
    /// 手的位置由 Tracked Pose Driver 照手把移動。按鍵處理是公開方法，測試可以不用手把直接呼叫。
    /// </summary>
    public sealed class VrHand : MonoBehaviour
    {
        /// <summary>手邊多近的東西抓得到（公尺，從握把中心算）。</summary>
        public const float GrabRadius = 0.14f;
        /// <summary>手把指向的距離和粗射線半徑：比桌面準心（2 公尺、6 公分）遠、寬一點，手把比滑鼠難瞄準（2026-12-06 試玩回饋）。</summary>
        public const float AimReach = 3.0f;
        public const float AimRadius = 0.10f;
        /// <summary>手把在動、手卻沒有跟上多久，就重新啟動姿勢追蹤（秒）。第二道保險，平常由 <see cref="VrPoseDriverGuard"/> 先救回來。</summary>
        const float StuckSeconds = 0.5f;
        /// <summary>診斷：有追蹤、回報的位置卻完全沒變多久，就記一行（秒；只有真的頭盔才記）。</summary>
        const float FrozenPoseSeconds = 2f;
        /// <summary>指尖戳按鈕的範圍（公尺）。</summary>
        public const float PokeRadius = 0.015f;
        /// <summary>戳了一個按鈕之後，至少隔多久才算下一次（秒）。</summary>
        public const float PokeCooldown = 0.4f;
        /// <summary>遞東西：手離頭的水平距離至少這麼遠，才算「把手伸出去」（公尺）。</summary>
        public const float OfferMinReach = 0.3f;
        /// <summary>抓著吊環、扶桿時，手離開它超過這個距離就自動放開（公尺）。</summary>
        public const float HandleReleaseDistance = 0.3f;
        /// <summary>沒有指向姿勢的手把（XRI 的模擬手把、測試）：食指尖在手把前方多遠（公尺）。</summary>
        public const float TipForward = 0.08f;

        /// <summary>
        /// 手的模型相對於手把握把姿勢（OpenXR 的 grip pose）的位置偏移（公尺）。寫的是右手，左手自動左右對稱（x 變號）。
        /// 握把座標：+X 往右（右手是手背那一側）、+Y 往手腕、+Z 沿著握把往上（小指→拇指）。
        /// 0 就是建立器算好的位置：手指包住的管子對到握把的軸、手掌中心對到原點（<see cref="VrHandModel"/>）。
        /// 戴頭盔時在這裡調，例如手要往握把上方移 1 公分就把 z 加 0.01。
        /// </summary>
        public static readonly Vector3 GripPositionOffset = Vector3.zero;
        /// <summary>
        /// 手的模型相對於握把姿勢的角度偏移（度，Unity 的 Euler 角，在握把座標裡）：x 繞左右軸（手往前、往後倒），
        /// y 繞往手腕的軸，z 繞握把的軸（手繞著握把轉）。寫的是右手，左手自動對稱（y、z 變號）。
        /// </summary>
        public static readonly Vector3 GripRotationOffset = Vector3.zero;
        /// <summary>
        /// 手的外觀和射線排在對話框、選單之後畫：它們永遠畫在最上層（<see cref="VrText"/>），手排在前面的話，
        /// 手伸到面板前面就會被整片蓋掉、像是不見了（2026-12-06 檢查試玩回饋時發現）。
        /// 排序只在透明物件的時段裡比，所以材質也放進透明的時段（3100），但照樣寫入深度：手還是會被椅背、牆擋住。
        /// 手上的提示、手腕面板再排在手之後（<see cref="VrText.OverHandsOrder"/>）。
        /// </summary>
        public const int DrawOrder = VrText.SortingOrder + 100;
        public const int DrawQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 100;

        static readonly Collider[] Hits = new Collider[32];

        readonly OfferGesture _offer = new OfferGesture();
        VrPlayerRig _rig;
        InteractionRouter _router;
        VrHandControls _controls;
        TrackedPoseDriver _driver;
        VrPoseDriverGuard _guard;
        Vector3 _lastReported;
        float _sameSeconds;
        bool _frozenLogged;
        Transform _attach;
        Transform _tip;
        LineRenderer _ray;
        Canvas _promptCanvas;
        Text _prompt;
        PressButton _poking;
        readonly List<GameObject> _parts = new List<GameObject>();
        Transform _mount;
        VrHandModel _model;
        HandPoseDriver _poses;
        bool? _placedForGrip;
        bool _wasTracked = true;
        float _stuckSeconds;
        float _lastPoke = -10f;
        Vector3 _pokePoint;

        public HandSide Side { get; private set; }
        public VrHandControls Controls => _controls;
        /// <summary>拿起的物品掛在這裡。</summary>
        public Transform AttachPoint => _attach;
        /// <summary>false：不讀手把的按鍵（測試直接呼叫按鍵方法時可以關掉）。</summary>
        public bool ReadDeviceButtons { get; set; } = true;
        /// <summary>false：姿勢元件被取消時不馬上救（只給測試的對照組用，證明不救的話手會停住）。</summary>
        public bool RepairsCanceledDriver { get; set; } = true;
        /// <summary>姿勢元件被取消、馬上重新啟動過幾次（測試、診斷用）。</summary>
        public int DriverRestarts => _guard != null ? _guard.Restarts : 0;
        /// <summary>手邊最近的可抓物（吊環、扶桿、物品）。</summary>
        public IInteractable NearGrabbable { get; private set; }
        /// <summary>手邊最近的按鈕、出入口或座位。</summary>
        public IInteractable NearTriggerTarget { get; private set; }
        /// <summary>手指方向 2 公尺內對到的東西（和桌面準心同一套規則）。</summary>
        public IInteractable Aimed { get; private set; }
        public Ray AimRay { get; private set; }
        public Vector3 PokePoint => _pokePoint;
        public OfferGesture Offer => _offer;
        /// <summary>手上方顯示的提示，例如「握把：抓住 吊環」。</summary>
        public string Prompt { get; private set; } = string.Empty;
        /// <summary>
        /// 手把現在有沒有在追蹤（沒有追蹤時手和射線都藏起來，見 <see cref="VrHandControls.IsTracked"/>）。
        /// 還沒有手把時：真的頭盔當作沒有追蹤（手停在預設的位置沒有意義，2026-12-06 試玩：一開始面板幾乎貼在臉上）；
        /// 測試、模擬器當作有追蹤（它們不一定有手把，手的位置由測試自己決定）。
        /// </summary>
        public bool IsTracked => _controls != null && (_controls.IsBound ? _controls.IsTracked : !_rig.ExpectsRealDevices);
        /// <summary>手的外觀現在有沒有顯示（測試用）。</summary>
        public bool VisualsShown => _parts.Count > 0 && _parts[0] != null && _parts[0].activeSelf;
        /// <summary>手的模型（真人的手＋袖子）；素材不見時是 null（改用方塊）。</summary>
        public VrHandModel Model => _model;
        /// <summary>手指跟著手把動的元件（手的模型上）。</summary>
        public HandPoseDriver Poses => _poses;
        /// <summary>
        /// 手的模型怎麼放：null（預設）看手把有沒有指向姿勢；true 一律照握把姿勢＋偏移（真的頭盔的放法），
        /// false 一律把「指」的食指對到手把的 +Z（模擬手把、測試的放法）。截圖、測試用。
        /// </summary>
        public bool? GripPlacementOverride { get; set; }
        /// <summary>手的模型現在是照握把姿勢放的（真的頭盔的放法）。</summary>
        public bool PlacedForGrip => _placedForGrip == true;
        bool MenuOpen => _rig.Menu != null && _rig.Menu.IsOpen;
        string SideName => Side == HandSide.Left ? "左手" : "右手";

        public void Init(VrPlayerRig rig, HandSide side)
        {
            _rig = rig;
            _router = rig.Router;
            Side = side;
            _controls = new VrHandControls(side);
            _driver = GetComponent<TrackedPoseDriver>();
            _guard = new VrPoseDriverGuard(_driver);
            _attach = new GameObject("拿東西的位置").transform;
            _attach.SetParent(transform, false);
            _attach.localPosition = new Vector3(0f, 0f, 0.05f);
            _tip = new GameObject("指尖").transform;
            _tip.SetParent(transform, false);
            _tip.localPosition = new Vector3(0f, 0f, TipForward);
            _pokePoint = transform.position;
            BuildVisuals();
        }

        void OnEnable()
        {
            _controls?.Enable();
        }

        void OnDisable()
        {
            _controls?.Disable();
        }

        void OnDestroy()
        {
            _controls?.Dispose();
        }

        void Update()
        {
            if (_rig == null) return;
            WatchTracking();
            WatchDriver();
            Refresh();
            if (ReadDeviceButtons) ReadButtons();
            UpdateDriven(Time.deltaTime);
            UpdateHandle();
            UpdatePoke();
            UpdateOffer(Time.deltaTime);
            UpdateVisuals();
        }

        // 按鍵上一幀是不是按著（自己比對「現在按著沒有」，見 ReadButtons）
        bool _gripHeld;
        bool _triggerHeld;
        bool _primaryHeld;
        bool _secondaryHeld;
        bool _stickHeld;

        /// <summary>
        /// 每一幀看按鍵「現在有沒有按著」，和上一幀比對，按下、放開各做一次。不用 Input System 的 WasPressedThisFrame：
        /// XR 手把在「畫面繪製前」也會更新，按下如果剛好在那時處理，算在已經跑完 Update 的那一幀，下一幀的 Update 就看不到
        /// 「這一幀剛按下」（有視窗的 Editor 實測按鍵全部漏掉；沒有視窗的 batchmode 不繪製，所以看不出來）。
        /// </summary>
        void ReadButtons()
        {
            if (Changed(_controls.Grip, ref _gripHeld, out bool gripDown))
            {
                if (gripDown) GripDown();
                else GripUp();
            }
            if (Changed(_controls.Trigger, ref _triggerHeld, out bool triggerDown) && triggerDown) TriggerDown();
            if (Changed(_controls.Primary, ref _primaryHeld, out bool primaryDown) && primaryDown) PrimaryDown();
            // 左手 B／Y 或選單鍵：打開、關上 VR 選單（戴著頭盔看不到鍵盤）
            if (Changed(_controls.Secondary, ref _secondaryHeld, out bool secondaryDown) && secondaryDown && Side == HandSide.Left)
                _rig.ToggleMenu();
            // 左手按下搖桿：切換走路速度
            if (Changed(_controls.StickClick, ref _stickHeld, out bool stickDown) && stickDown && Side == HandSide.Left)
                _rig.ToggleFastWalk();
        }

        /// <summary>按鍵和上一幀不一樣時回傳 true；down 是現在按著（剛按下）還是放開了。</summary>
        static bool Changed(InputAction action, ref bool held, out bool down)
        {
            down = action.IsPressed();
            if (down == held) return false;
            held = down;
            return true;
        }

        /// <summary>重新找手邊、手指方向的東西（每一幀做一次；按鍵方法也會先呼叫）。</summary>
        public void Refresh()
        {
            UpdatePlacement();
            AimRay = ComputeAimRay();
            // 戳按鈕的位置：手的模型「指」的手勢時的食指尖（跟著手的放法走；不用手把的指向原點，那裡不一定在看得到的指尖上）
            _pokePoint = _tip.position;
            bool menu = MenuOpen;
            bool dialogue = _rig.DialogueActive;
            // 選單開著時，扳機只給選單；對話中只給對話框
            bool busy = menu || dialogue;
            Aimed = busy ? null : DesktopAim.FindTarget(AimRay, AimReach, AimRadius);
            NearGrabbable = busy ? null : FindNear(transform.position, GrabRadius, true);
            NearTriggerTarget = busy ? null : FindNear(transform.position, GrabRadius, false);
            if (menu) _rig.Menu.Hover(AimRay);
            else if (dialogue && _rig.Dialogue != null) _rig.Dialogue.Hover(AimRay);
        }

        Ray ComputeAimRay()
        {
            if (_controls.HasAimPose)
            {
                Quaternion r = _controls.AimRotation.ReadValue<Quaternion>();
                // 手把剛連上、還沒有追蹤時旋轉可能是 0：改用握把的方向
                if (Mathf.Abs(r.x * r.x + r.y * r.y + r.z * r.z + r.w * r.w - 1f) < 0.1f)
                {
                    Vector3 p = _controls.AimPosition.ReadValue<Vector3>();
                    Transform space = transform.parent; // Camera Offset：手把的姿勢都在這個座標系
                    if (space != null)
                    {
                        p = space.TransformPoint(p);
                        r = space.rotation * r;
                    }
                    return new Ray(p, r * Vector3.forward);
                }
            }
            return new Ray(transform.position, transform.forward);
        }

        IInteractable FindNear(Vector3 center, float radius, bool grabbable)
        {
            int count = Physics.OverlapSphereNonAlloc(center, radius, Hits, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            IInteractable best = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                IInteractable candidate = Hits[i].GetComponentInParent<IInteractable>();
                if (candidate == null || candidate is ICharacterTarget) continue; // R13：角色永遠不是手邊的目標
                bool wanted = grabbable ? candidate is IGrabbable : candidate is IPressable || candidate is ISeat;
                if (!wanted) continue;
                float distance = (Hits[i].bounds.ClosestPoint(center) - center).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = candidate;
                }
            }
            return best;
        }

        // ---- 按鍵（手把讀到按下、放開時呼叫；測試也可以直接呼叫）----

        /// <summary>按下握把：抓手邊的東西（或手指方向的物品）。對話中不能抓。</summary>
        public IntentResult? GripDown()
        {
            Refresh();
            if (_rig.DialogueActive || MenuOpen) return null;
            return Submit(VrIntentMapper.ForGrip(Side, NearGrabbable, Aimed, _router));
        }

        /// <summary>
        /// 放開握把：放開這隻手的東西（對話中也可以放開）。拿著吧台的工具、旁邊有收得下它的放置點時，改成放上去。
        /// </summary>
        public IntentResult? GripUp()
        {
            ItemSocket socket = _router.HeldIn(Side) is CarryItem carried ? ItemSocket.FindFor(carried) : null;
            return Submit(VrIntentMapper.ForGripRelease(Side, _router, socket));
        }

        /// <summary>按下扳機：選單開著時交給選單；對話中交給對話框（繼續或選擇）；否則坐下或按下。</summary>
        public IntentResult? TriggerDown()
        {
            Refresh();
            if (MenuOpen)
            {
                _rig.Menu.HandleTrigger(AimRay);
                return null;
            }
            if (_rig.DialogueActive)
            {
                if (_rig.Dialogue != null) _rig.Dialogue.HandleTrigger(AimRay);
                return null;
            }
            return Submit(VrIntentMapper.ForTrigger(Side, Aimed, NearTriggerTarget, _router));
        }

        /// <summary>主要按鈕（A／X）：坐著時站起來。</summary>
        public IntentResult? PrimaryDown()
        {
            if (_rig.DialogueActive) return null;
            return Submit(VrIntentMapper.ForStandButton(_router));
        }

        IntentResult? Submit(Intent? intent)
        {
            return intent.HasValue ? _router.Submit(intent.Value) : (IntentResult?)null;
        }

        // ---- 每一幀的判斷 ----

        /// <summary>
        /// 握著「握著操作的東西」（撥桿、拉霸、刻度盤、填壓器、沖煮把手；M5 第五批）：把這隻手現在的位置和旋轉交給它。
        /// 固定的機構，手離握點太遠就自動放開（和吊環一樣）。測試可以直接呼叫。
        /// </summary>
        public void UpdateDriven(float deltaTime)
        {
            if (!(_router.HeldIn(Side) is IHandDriven driven)) return;
            // 握著的東西所在的地點被刪掉了（正常流程換地點前會先確認手是空的；這裡是保險）
            if (driven is Object unityObject && unityObject == null) return;
            driven.DriveByHand(Side, transform.position, transform.rotation, deltaTime);
            float limit = driven.AutoReleaseDistance;
            if (limit > 0f && (driven.GripPoint - transform.position).sqrMagnitude > limit * limit)
                _router.Submit(Intent.Release(Side));
        }

        /// <summary>震一下（強度 0–1、秒）。沒有手把、手把不支援時什麼都不做。</summary>
        public void Pulse(float strength, float seconds)
        {
            LastPulse = strength;
            PulseCount++;
            if (_controls == null || !_controls.IsBound) return;
            foreach (InputControl control in _controls.Grip.controls)
            {
                if (control.device is XRControllerWithRumble rumble)
                {
                    rumble.SendImpulse(Mathf.Clamp01(strength), Mathf.Max(0.01f, seconds));
                    return;
                }
            }
        }

        /// <summary>震了幾次、最後一次的強度（測試用）。</summary>
        public int PulseCount { get; private set; }
        public float LastPulse { get; private set; }

        void UpdateHandle()
        {
            if (!(_router.HeldIn(Side) is GrabHandle handle) || handle == null) return;
            var c = handle.GetComponent<Collider>();
            Vector3 closest = c != null ? c.bounds.ClosestPoint(transform.position) : handle.transform.position;
            if ((closest - transform.position).sqrMagnitude > HandleReleaseDistance * HandleReleaseDistance)
                _router.Submit(Intent.Release(Side));
        }

        void UpdatePoke()
        {
            if (_rig.DialogueActive)
            {
                _poking = null;
                return;
            }
            PressButton touched = null;
            int count = Physics.OverlapSphereNonAlloc(_pokePoint, PokeRadius, Hits, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count && touched == null; i++)
            {
                IInteractable candidate = Hits[i].GetComponentInParent<IInteractable>();
                if (VrIntentMapper.CanPoke(candidate)) touched = (PressButton)candidate;
            }
            if (touched != null && touched != _poking && Time.time - _lastPoke >= PokeCooldown)
            {
                _lastPoke = Time.time;
                _router.Submit(Intent.Press(Side, touched));
            }
            _poking = touched;
        }

        /// <summary>這隻手拿著物品伸向誰：只看位置和方向（從頭經過手的方向、2 公尺內），沒有伸向任何人時回傳 null。</summary>
        public IInteractable OfferCandidate()
        {
            if (_rig.DialogueActive || !(_router.HeldIn(Side) is PickupItem)) return null;
            Vector3 head = _rig.Camera.transform.position;
            Vector3 toHand = transform.position - head;
            if (new Vector2(toHand.x, toHand.z).magnitude < OfferMinReach) return null;
            IInteractable target = DesktopAim.FindTarget(new Ray(head, toHand.normalized));
            // 這個手勢只用來把東西遞給角色；吧台的放置點也是「可以收東西的對象」，但不能用指的就吸過去
            return target is IOfferRecipient && target is ICharacterTarget ? target : null;
        }

        // ---- 追蹤 ----

        /// <summary>
        /// 手把開始追蹤、追蹤中斷（例如頭盔拿下來）：手和射線跟著顯示、藏起來，Console 記一行（只有真的頭盔才記）。
        /// 恢復追蹤時重新啟動姿勢追蹤（Tracked Pose Driver）。
        /// </summary>
        void WatchTracking()
        {
            bool tracked = IsTracked;
            if (tracked == _wasTracked) return;
            _wasTracked = tracked;
            SetVisualsShown(tracked);
            string what = tracked ? "開始追蹤" : _controls.IsBound ? "追蹤中斷" : "還沒有手把";
            if (_rig.LogsDiagnostics) Debug.Log($"[VR] {SideName}：{what}（{VrDiagnostics.DescribeHand(Side)}）");
            if (tracked) RestartPoseDriver();
        }

        /// <summary>
        /// 姿勢元件被取消了（Editor 的遊戲畫面取得或失去焦點時會這樣），手把卻還說有追蹤：馬上重新啟動，手才不會停住
        /// （2026-12-06 試玩：手停在原地的原因，見 <see cref="VrPoseDriverGuard"/>）。
        /// </summary>
        void WatchDriver()
        {
            if (!RepairsCanceledDriver || !_guard.Check(_controls.IsTracked)) return;
            if (_rig.LogsDiagnostics) Debug.Log($"[VR] {SideName}：姿勢元件被取消了，手把還在追蹤 → 重新啟動（{VrDiagnostics.DescribeHand(Side)}）");
        }

        void LateUpdate()
        {
            WatchStuck();
            WatchFrozenPose();
        }

        /// <summary>
        /// 第二道保險：手把回報的位置一直在變、手卻沒有跟上半秒，就記一行警告並重新啟動姿勢追蹤
        /// （平常 <see cref="WatchDriver"/> 會先救回來；這裡抓其他原因）。
        /// 在 LateUpdate 檢查：這時 Tracked Pose Driver 這一幀已經套用過位置。
        /// </summary>
        void WatchStuck()
        {
            InputAction position = _driver != null ? _driver.positionInput.action : null;
            if (_driver == null || !_driver.enabled || position == null || position.controls.Count == 0 || !IsTracked)
            {
                _stuckSeconds = 0f;
                return;
            }
            Vector3 reported = position.ReadValue<Vector3>();
            if ((reported - transform.localPosition).sqrMagnitude < 0.01f * 0.01f)
            {
                _stuckSeconds = 0f;
                return;
            }
            _stuckSeconds += Time.unscaledDeltaTime;
            if (_stuckSeconds < StuckSeconds) return;
            _stuckSeconds = 0f;
            Debug.LogWarning($"[VR] {SideName}：手把回報的位置在變，手卻沒有跟上（回報 {reported}，手在 {transform.localPosition}）→ 重新啟動姿勢追蹤");
            RestartPoseDriver();
        }

        /// <summary>
        /// 診斷（只有真的頭盔才記）：手把說有追蹤，回報的位置卻 2 秒完全沒變，就記一行（每一段只記一次）。
        /// 這種情況手的位置和回報的一樣，上面兩個檢查都看不出來：可能是 SteamVR 停止送手把的位置（手把放著不動也可能這樣）。
        /// 直接讀手把的數值，不看動作的階段（被取消的動作讀出來是 0）。
        /// </summary>
        void WatchFrozenPose()
        {
            InputAction position = _driver != null ? _driver.positionInput.action : null;
            if (!_rig.LogsDiagnostics || position == null || position.controls.Count == 0 || !IsTracked
                || !(position.controls[0] is InputControl<Vector3> control))
            {
                _sameSeconds = 0f;
                _frozenLogged = false;
                return;
            }
            Vector3 reported = control.ReadValue();
            if (reported != _lastReported)
            {
                _lastReported = reported;
                _sameSeconds = 0f;
                _frozenLogged = false;
                return;
            }
            _sameSeconds += Time.unscaledDeltaTime;
            if (_frozenLogged || _sameSeconds < FrozenPoseSeconds) return;
            _frozenLogged = true;
            Debug.Log($"[VR] {SideName}：手把說有追蹤，回報的位置卻 {FrozenPoseSeconds:0} 秒完全沒變（SteamVR 可能停止送位置；手把放著不動也可能這樣）（{VrDiagnostics.DescribeHand(Side)}）");
        }

        /// <summary>
        /// 重新啟動這隻手的姿勢追蹤（重新綁定手把的位置、旋轉）。**原本就關著的不動**：關著代表有人接管了手的位置
        /// （自動測試自己擺手），視窗取得焦點、手把恢復追蹤時不能把它打開——2026-12-10 實際發生過：測試跑到一半 Unity 的視窗被點到，
        /// 兩隻手被拉走、抓錯東西，手沖的測試每次壞不同的一題。平常姿勢元件一直是開著的，這個判斷不影響遊戲。
        /// </summary>
        public void RestartPoseDriver()
        {
            if (_driver == null || !_driver.enabled) return;
            _driver.enabled = false;
            _driver.enabled = true;
        }

        void SetVisualsShown(bool shown)
        {
            foreach (GameObject part in _parts)
                if (part != null) part.SetActive(shown);
        }

        /// <summary>經過 deltaTime 秒：伸向同一個對象停滿 0.5 秒，就送出「遞給」意圖一次。</summary>
        public IntentResult? UpdateOffer(float deltaTime)
        {
            IInteractable recipient = _offer.Tick(OfferCandidate(), deltaTime);
            return recipient != null ? _router.Submit(Intent.Offer(Side, recipient)) : (IntentResult?)null;
        }

        // ---- 外觀 ----

        void BuildVisuals()
        {
            Material accent = _rig.CreateColorMaterial("手把指尖", new Color(0.55f, 0.85f, 1f));
            accent.renderQueue = DrawQueue;
            BuildHandModel();

            _ray = gameObject.AddComponent<LineRenderer>();
            _ray.sharedMaterial = accent;
            _ray.useWorldSpace = true;
            _ray.positionCount = 2;
            _ray.startWidth = 0.004f;
            _ray.endWidth = 0.002f;
            _ray.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _ray.receiveShadows = false;
            _ray.sortingOrder = DrawOrder;
            _ray.enabled = false;

            // 提示排在手之後畫（永遠在最上層），才不會被手蓋住
            _promptCanvas = VrText.CreateCanvas("手上的提示", transform, new Vector2(240f, 70f), VrText.OverHandsOrder);
            _prompt = VrText.CreateText(_promptCanvas.transform, "文字", 14, new Color(1f, 0.97f, 0.85f), TextAnchor.LowerCenter);
            VrText.Block(_prompt.rectTransform, 0f, 0f, 240f, 70f);
            _promptCanvas.enabled = false;
        }

        /// <summary>
        /// 真人的手（v1：照女主角的 VRoid 手改成男性比例的動漫手＋白色襯衫袖口＋深色西裝袖子，見 <see cref="VrHandModel"/>）：
        /// 手指由 <see cref="HandPoseDriver"/> 跟著扳機、握把、拇指的觸碰動。材質複製一份（素材本身不動），
        /// 排在對話框、選單之後畫（<see cref="DrawQueue"/>、<see cref="DrawOrder"/>）、不投影子；外觀沒有碰撞體（R13）。
        /// 素材不見時（建立器沒跑過）改用原本的方塊，手不會整個消失。
        /// </summary>
        void BuildHandModel()
        {
            VrHandAssets assets = VrHandAssets.Load();
            VrHandModel prefab = assets != null ? assets.Prefab(Side) : null;
            if (prefab == null || !assets.HasAllPoses)
            {
                Debug.LogWarning("VR：找不到玩家的手（Content/VR/Hands/Resources/HB_PlayerHands.asset），先用方塊代替；請在 Editor 執行選單 Homebound/VR/重建玩家的手");
                Material body = _rig.CreateColorMaterial("手把", new Color(0.2f, 0.21f, 0.25f));
                body.renderQueue = DrawQueue;
                _parts.Add(CreatePart(PrimitiveType.Cube, "手把外觀", transform, new Vector3(0f, -0.01f, -0.02f), new Vector3(0.035f, 0.035f, 0.11f), body));
                return;
            }

            _mount = new GameObject("手的外觀").transform;
            _mount.SetParent(transform, false);
            _model = Instantiate(prefab, _mount, false);
            _model.name = prefab.name;
            foreach (Collider collider in _model.GetComponentsInChildren<Collider>(true))
                DestroyImmediate(collider); // 外觀不能有碰撞體（prefab 本來就沒有，這裡再保險一次）
            foreach (Renderer renderer in _model.Renderers)
            {
                if (renderer == null) continue;
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    materials[i] = materials[i] != null ? _rig.CopyMaterial(materials[i]) : _rig.CreateColorMaterial("手", new Color(0.85f, 0.66f, 0.55f));
                    materials[i].renderQueue = DrawQueue;
                }
                renderer.sharedMaterials = materials;
                renderer.sortingOrder = DrawOrder;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            // 戳按鈕的位置：「指」的手勢時的食指尖
            _tip.SetParent(_model.transform, false);
            _tip.localPosition = _model.PointTip;
            _poses = _model.gameObject.AddComponent<HandPoseDriver>();
            _poses.Init(_model, assets, ReadFingers);
            _parts.Add(_mount.gameObject);
            UpdatePlacement();
            _poses.Snap();
        }

        /// <summary>手指的輸入：手把的扳機、握把、觸碰，加上路由器說這隻手抓著什麼（吊環、扶桿換成握持的手勢）。</summary>
        HandPoseInputs ReadFingers()
        {
            HandPoseInputs inputs = _controls.ReadFingers();
            inputs.Held = HeldKind(_router.HeldIn(Side));
            return inputs;
        }

        /// <summary>抓著的把手是哪一種：名稱是「吊環」的是吊環；其他把手（扶桿、電梯的扶手）都當扶桿。不是把手時是 None。</summary>
        public static HandGripKind HeldKind(IGrabbable held)
        {
            if (!(held is GrabHandle handle) || handle == null) return HandGripKind.None;
            return handle.name == "吊環" ? HandGripKind.Strap : HandGripKind.Pole;
        }

        /// <summary>
        /// 手的模型放在手把底下的位置。有指向姿勢的手把（真的頭盔）：照握把姿勢＋<see cref="GripPositionOffset"/>、<see cref="GripRotationOffset"/>。
        /// 沒有指向姿勢的手把（XRI 的模擬手把、測試）把手把的 +Z 當成指的方向：「指」的食指對到 +Z，指尖在前方 <see cref="TipForward"/>。
        /// 手把連上、換手把時會重新判斷。
        /// </summary>
        void UpdatePlacement()
        {
            if (_model == null) return;
            bool grip = GripPlacementOverride ?? _controls.HasAimPose;
            if (_placedForGrip == grip) return;
            _placedForGrip = grip;
            Pose pose = grip ? GripPlacement(Side) : _model.AlignPointingTo(new Vector3(0f, 0f, TipForward));
            _mount.SetLocalPositionAndRotation(pose.position, pose.rotation);
        }

        /// <summary>手的模型相對於握把姿勢的偏移（右手照常數；左手左右對稱）。</summary>
        public static Pose GripPlacement(HandSide side)
        {
            Vector3 position = GripPositionOffset;
            Quaternion rotation = Quaternion.Euler(GripRotationOffset);
            if (side == HandSide.Left)
            {
                position.x = -position.x;
                rotation = new Quaternion(rotation.x, -rotation.y, -rotation.z, rotation.w);
            }
            return new Pose(position, rotation);
        }

        static GameObject CreatePart(PrimitiveType type, string name, Transform parent, Vector3 localPosition, Vector3 localScale, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            // 外觀不能有碰撞體：不然手邊、手指方向的查詢會找到自己的手
            DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingOrder = DrawOrder;
            return go;
        }

        void UpdateVisuals()
        {
            bool menu = MenuOpen;
            bool dialogue = _rig.DialogueActive;
            bool tracked = IsTracked;
            Prompt = dialogue || menu || !tracked ? string.Empty : VrIntentMapper.PromptFor(Side, NearGrabbable, Aimed, _router);
            if (!dialogue && _offer.Candidate != null && _offer.Progress > 0f)
                Prompt = $"遞給{_offer.Candidate.InteractableName}…{Mathf.RoundToInt(_offer.Progress * 100f)}%";

            float? menuDistance = menu ? _rig.Menu.DistanceAlong(AimRay) : null;
            bool pointing = tracked && (menu ? menuDistance.HasValue : dialogue ? _rig.Dialogue != null && _rig.Dialogue.IsVisible : Aimed != null);
            _ray.enabled = pointing;
            if (pointing)
            {
                float length = menuDistance ?? 1.5f;
                if (!menu && !dialogue && Physics.Raycast(AimRay, out RaycastHit hit, AimReach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    length = hit.distance;
                _ray.SetPosition(0, AimRay.origin);
                _ray.SetPosition(1, AimRay.GetPoint(length));
            }

            bool showPrompt = Prompt.Length > 0;
            if (_promptCanvas.enabled != showPrompt) _promptCanvas.enabled = showPrompt;
            if (!showPrompt) return;
            if (_prompt.text != Prompt) _prompt.text = Prompt;
            Transform t = _promptCanvas.transform;
            t.position = transform.position + Vector3.up * 0.09f;
            VrText.FaceAwayFrom(t, _rig.Camera.transform.position);
        }
    }
}
