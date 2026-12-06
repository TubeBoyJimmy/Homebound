using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Player;
using InputDevice = UnityEngine.InputSystem.InputDevice;

namespace Homebound.VR
{
    /// <summary>
    /// VR 的玩家（DESIGN.md §4.4 PlayerRig 的 VR 版，M1b 的基礎）：XR Origin、頭盔的鏡頭、兩隻手、移動與轉向、對話框、手腕面板。
    /// <list type="bullet">
    /// <item>高度一律來自頭盔（Floor 追蹤原點），沒有固定的眼睛高度。</item>
    /// <item><see cref="PlaceAt"/>：只轉水平方向、只平移水平方向，讓頭盔落在出生點、看向出生點的方向（§2.10）。
    /// 開機時頭盔可能還沒有追蹤，第一次追蹤到時會再放一次。</item>
    /// <item>右搖桿每次轉 30 度；左搖桿短距離平移，移動時畫面邊緣變暗；移動和桌面一樣經過可走範圍和角色的走路範圍。
    /// 坐著、對話中、換地點中不能移動。</item>
    /// <item>坐下、站起（路由器接受「坐下」「站起來」意圖時，包括換地點時自動站起來）照桌面的位置移動玩家。</item>
    /// <item><see cref="Body"/> 是頭盔正下方的地板、面向頭盔的水平方向（玩家實際站的地方），不是 XR Origin。</item>
    /// </list>
    /// 所有動作都經過意圖路由器（<see cref="VrHand"/>）。女主角在 VR 場景暫時不出現（GameRoot 決定，見 R13、§6 U12）。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VrPlayerRig : MonoBehaviour, IPlayerRig
    {
        /// <summary>左搖桿的移動速度（公尺／秒）。比桌面的 1.6 慢一點，比較不會暈。</summary>
        public const float MoveSpeed = 1.2f;
        /// <summary>右搖桿每次轉的角度（度）。</summary>
        public const float SnapTurnDegrees = 30f;
        /// <summary>頭盔啟動之後，等多久還沒有畫面就在 Console 提醒（秒）。</summary>
        const float DisplayWarningSeconds = 10f;
        /// <summary>頭盔啟動之後，等多久還沒有畫面、也沒有追蹤，就判定不能用、退回桌面（秒）。</summary>
        public const float DefaultDisplayFallbackSeconds = 20f;
        /// <summary>目前用的秒數（測試可以暫時改短；每次進 Play Mode 都會改回預設）。</summary>
        public static float DisplayFallbackSeconds = DefaultDisplayFallbackSeconds;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            DisplayFallbackSeconds = DefaultDisplayFallbackSeconds;
        }

        /// <summary>
        /// 建好之後才發現不能用（IPlayerRig）：XR 啟動了，但頭盔 <see cref="DisplayFallbackSeconds"/> 秒都沒有畫面、也沒有追蹤
        /// （例如 SteamVR 開著但頭盔沒連上）。GameRoot 收到時改用桌面玩家，並刪掉這個 VR 玩家（XR 跟著關掉）。
        /// </summary>
        public event System.Action<string> Failed;

        GameRoot _root;
        InteractionRouter _router;
        IXrSession _session;
        XROrigin _origin;
        Camera _camera;
        Transform _cameraOffset;
        Transform _body;
        VrHand _left;
        VrHand _right;
        LocomotionMediator _mediator;
        VrMoveProvider _move;
        SnapTurnProvider _turn;
        TunnelingVignetteController _vignette;
        VrDialoguePanel _dialogue;
        VrWristPanel _wrist;
        InputAction _headPosition;
        InputAction _headTrackingState;
        readonly PickupItem[] _carried = new PickupItem[2];
        readonly List<Object> _created = new List<Object>();
        readonly FadeProvider _fade = new FadeProvider();
        SeatSpot _seat;
        bool _hasPlacement;
        Vector3 _placePosition;
        Quaternion _placeFacing = Quaternion.identity;
        bool _placementWaitsForTracking;
        bool _fading;
        float _startTime;
        bool _displayLogged;
        bool _displayWarned;
        bool _everTracked;
        bool _failed;

        public Transform Body => _body;
        public Camera Camera => _camera;
        public XROrigin Origin => _origin;
        public Transform CameraOffset => _cameraOffset;
        public VrHand LeftHand => _left;
        public VrHand RightHand => _right;
        public VrHand Hand(HandSide side) => side == HandSide.Left ? _left : _right;
        public VrMoveProvider MoveProvider => _move;
        public SnapTurnProvider TurnProvider => _turn;
        public TunnelingVignetteController Vignette => _vignette;
        public VrDialoguePanel Dialogue => _dialogue;
        public VrWristPanel WristPanel => _wrist;
        public IXrSession Session => _session;
        public InteractionRouter Router => _router;
        public GameRoot Root => _root;
        public SeatSpot Seat => _seat;
        /// <summary>換地點正在淡出淡入（頭盔裡用暗角整個蓋住）。</summary>
        public bool IsFading => _fading;

        /// <summary>對話框有台詞或選項（和桌面一樣：這時不能移動，扳機只用來繼續或選擇）。</summary>
        public bool DialogueActive => _root != null && _root.Dialogue != null && _root.Dialogue.View != null && _root.Dialogue.View.IsActive;

        /// <summary>換地點（開機時 GameRoot 還沒建好它，所以每次用到才拿）。</summary>
        LocationSwitcher Locations => _root != null ? _root.Locations : null;

        /// <summary>頭盔現在有沒有位置追蹤（直接讀頭盔的追蹤狀態，不依賴動作的階段）。</summary>
        public bool HeadTracked
        {
            get
            {
                if (_headPosition == null || _headPosition.controls.Count == 0) return false;
                if (_headTrackingState == null || _headTrackingState.controls.Count == 0) return true;
                return _headTrackingState.controls[0] is InputControl<int> state && (state.ReadValue() & (int)InputTrackingState.Position) != 0;
            }
        }

        /// <summary>建立 VR 玩家（XR 已經由 session 啟動）。</summary>
        public static VrPlayerRig Create(GameRoot root, IXrSession session, VrSceneOptions options)
        {
            var go = new GameObject("VR Player");
            go.SetActive(false);
            var rig = go.AddComponent<VrPlayerRig>();
            try
            {
                rig.Build(root, session, options);
            }
            catch
            {
                // 建到一半失敗：不留下半個玩家（沒啟用過的物件刪除時不會呼叫 OnDestroy，所以這裡自己清；XR 由呼叫的人關掉）
                rig.ReleaseResources();
                rig._session = null;
                Destroy(go);
                throw;
            }
            go.SetActive(true);
            // 追蹤原點要在啟用之後才設定（XR Origin 會在自己身上開協程，停用的物件不能開）
            rig._origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;
            session.OnRigCreated(rig);
            return rig;
        }

        void Build(GameRoot root, IXrSession session, VrSceneOptions options)
        {
            _root = root;
            _router = root.Router;
            _session = session;
            _startTime = Time.realtimeSinceStartup;

            _cameraOffset = new GameObject("Camera Offset").transform;
            _cameraOffset.SetParent(transform, false);
            // 模擬器的頭盔從地板開始；真正的頭盔由 XR Origin 依追蹤原點設定（Floor：0）
            if (session.NeedsStandingHeightOffset) _cameraOffset.localPosition = new Vector3(0f, FirstPersonController.StandingEyeHeight, 0f);
            _camera = CreateCamera(_cameraOffset);

            _body = new GameObject("Body（頭盔正下方的地板）").transform;
            _body.SetParent(transform, false);

            _origin = gameObject.AddComponent<XROrigin>();
            _origin.Origin = gameObject;
            _origin.CameraFloorOffsetObject = _cameraOffset.gameObject;
            _origin.Camera = _camera;
            // 只有執行環境不支援 Floor 時才會用到（Device 追蹤原點）
            _origin.CameraYOffset = FirstPersonController.StandingEyeHeight;

            _headPosition = new InputAction("頭盔位置", InputActionType.Value, VrBindings.HeadPosition, expectedControlType: "Vector3");
            _headTrackingState = new InputAction("頭盔追蹤狀態", InputActionType.Value, VrBindings.HeadTrackingState, expectedControlType: "Integer");
            _headPosition.Enable();
            _headTrackingState.Enable();

            _left = CreateHand(HandSide.Left);
            _right = CreateHand(HandSide.Right);
            BuildLocomotion();
            BuildVignette(options);

            _dialogue = VrDialoguePanel.Create(transform, _camera.transform, root.Dialogue != null ? root.Dialogue.View : null, _router);
            _wrist = VrWristPanel.Create(transform, _left.transform, this);

            _router.IntentHandled += OnIntentHandled;
            InputSystem.onDeviceChange += OnDeviceChange;
        }

        /// <summary>和桌面的鏡頭一樣（GameRoot.CreateCamera）：MainCamera、聲音的接收、裁切距離、URP 後製。位置和旋轉由頭盔決定。</summary>
        Camera CreateCamera(Transform parent)
        {
            var go = new GameObject("MainCamera");
            go.tag = "MainCamera";
            go.transform.SetParent(parent, false);
            go.AddComponent<AudioListener>();
            var camera = go.AddComponent<Camera>();
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 1500f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = CarLighting.NightSky;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            VrBindings.AddPoseDriver(go, VrBindings.HeadPosition, VrBindings.HeadRotation, VrBindings.HeadTrackingState);
            return camera;
        }

        VrHand CreateHand(HandSide side)
        {
            var go = new GameObject(side == HandSide.Left ? "Left Hand" : "Right Hand");
            go.transform.SetParent(_cameraOffset, false);
            // 還沒有追蹤到手把時，先放在身體前方、離地 1 公尺（Camera Offset 在模擬時會先抬到眼睛高度）
            go.transform.localPosition = new Vector3(side == HandSide.Left ? -0.2f : 0.2f, 1.0f - _cameraOffset.localPosition.y, 0.3f);
            VrBindings.AddPoseDriver(go, VrBindings.DevicePosition(side), VrBindings.DeviceRotation(side), VrBindings.TrackingState(side));
            var hand = go.AddComponent<VrHand>();
            hand.Init(this, side);
            return hand;
        }

        void BuildLocomotion()
        {
            var go = new GameObject("Locomotion");
            go.transform.SetParent(transform, false);
            var bodyTransformer = go.AddComponent<XRBodyTransformer>();
            bodyTransformer.xrOrigin = _origin;
            _mediator = go.AddComponent<LocomotionMediator>();

            var turnGo = new GameObject("Snap Turn（右搖桿）");
            turnGo.transform.SetParent(go.transform, false);
            _turn = turnGo.AddComponent<SnapTurnProvider>();
            _turn.mediator = _mediator;
            _turn.turnAmount = SnapTurnDegrees;
            _turn.enableTurnLeftRight = true;
            _turn.enableTurnAround = false;
            _turn.leftHandTurnInput = VrBindings.Unused("左手轉向（不使用）");
            _turn.rightHandTurnInput = VrBindings.StickReader("右手轉向", HandSide.Right);

            var moveGo = new GameObject("Move（左搖桿）");
            moveGo.transform.SetParent(go.transform, false);
            _move = moveGo.AddComponent<VrMoveProvider>();
            _move.mediator = _mediator;
            _move.Head = _camera.transform;
            _move.forwardSource = _camera.transform;
            _move.moveSpeed = MoveSpeed;
            _move.enableStrafe = true;
            _move.enableFly = false;
            _move.leftHandMoveInput = VrBindings.StickReader("左手移動", HandSide.Left);
            _move.rightHandMoveInput = VrBindings.Unused("右手移動（不使用）");
        }

        void BuildVignette(VrSceneOptions options)
        {
            GameObject prefab = options != null ? options.TunnelingVignettePrefab : null;
            if (prefab == null)
            {
                Debug.LogWarning("VR：場景沒有 VrSceneOptions 或沒有指定 TunnelingVignette，移動時不會有暗角、換地點也不會在頭盔裡淡出淡入");
                return;
            }
            GameObject instance = Instantiate(prefab, _camera.transform, false);
            instance.name = "Tunneling Vignette";
            _vignette = instance.GetComponent<TunnelingVignetteController>();
            if (_vignette == null) return;
            _vignette.locomotionVignetteProviders = new List<LocomotionVignetteProvider>
            {
                new LocomotionVignetteProvider { locomotionProvider = _move, enabled = true },
            };
        }

        /// <summary>產生一個純色材質（手把外觀用），玩家刪除時一起刪掉。</summary>
        public Material CreateColorMaterial(string materialName, Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            var material = new Material(shader) { name = "VR " + materialName };
            material.SetColor("_BaseColor", color);
            _created.Add(material);
            return material;
        }

        // ---- IPlayerRig ----

        /// <summary>
        /// 換地點、開機時放到出生點：轉動 XR Origin 的水平方向，讓頭盔看向 facing；平移，讓頭盔的水平位置落在 position。
        /// 不動頭盔離地的高度，也不讓畫面傾斜（§2.10）。頭盔還沒有追蹤時，第一次追蹤到會再放一次。
        /// </summary>
        public void PlaceAt(Vector3 position, Quaternion facing)
        {
            _hasPlacement = true;
            _placePosition = position;
            _placeFacing = facing;
            _placementWaitsForTracking = !HeadTracked;
            ApplyPlacement();
        }

        void ApplyPlacement()
        {
            Transform head = _camera.transform;
            Pose pose = VrPlacement.OriginFor(new Pose(transform.position, transform.rotation), new Pose(head.position, head.rotation), _placePosition, _placeFacing);
            transform.SetPositionAndRotation(pose.position, pose.rotation);
            SyncBody();
        }

        /// <summary>只平移、不轉向：頭盔的水平位置移到 position（站起來時用）。</summary>
        public void MoveHeadTo(Vector3 position)
        {
            Transform head = _camera.transform;
            Pose pose = VrPlacement.OriginForPositionOnly(new Pose(transform.position, transform.rotation), new Pose(head.position, head.rotation), position);
            transform.SetPositionAndRotation(pose.position, pose.rotation);
            SyncBody();
        }

        // ---- 意圖的結果 ----

        void OnIntentHandled(IntentResult result)
        {
            if (!result.Accepted) return;
            Intent intent = result.Intent;
            int hand = (int)intent.Hand;
            switch (intent.Kind)
            {
                case IntentKind.Grab:
                    if (intent.Target is PickupItem item)
                    {
                        item.AttachTo(Hand(intent.Hand).AttachPoint);
                        _carried[hand] = item;
                    }
                    break;
                case IntentKind.Release:
                    if (_carried[hand] != null) _carried[hand].Detach();
                    _carried[hand] = null;
                    break;
                case IntentKind.Offer:
                    _carried[hand] = null; // 對方接手，位置由對方決定
                    break;
                case IntentKind.Sit:
                    if (intent.Target is SeatSpot seat) SitOn(seat);
                    break;
                case IntentKind.Stand:
                    StandUp();
                    break;
            }
        }

        /// <summary>和桌面的 FirstPersonController.SitOn 一樣：站到座墊正下方的地板、面向走道（SeatSpot.CanSit 已確認不在角色的範圍內）。</summary>
        void SitOn(SeatSpot seat)
        {
            _seat = seat;
            PlaceAt(seat.SitPosition, Quaternion.LookRotation(seat.FacingDirection, Vector3.up));
        }

        /// <summary>和桌面的 StandUp 一樣：往走道方向離開座位，不改面向（SeatSpot.CanLeave 已確認不在角色的範圍內）。</summary>
        void StandUp()
        {
            if (_seat == null) return;
            Vector3 stand = _seat.StandPosition;
            _seat = null;
            MoveHeadTo(stand);
        }

        // ---- 每一幀 ----

        void Update()
        {
            if (_placementWaitsForTracking && HeadTracked)
            {
                _placementWaitsForTracking = false;
                if (_hasPlacement) ApplyPlacement();
            }

            LocationSwitcher locations = Locations;
            bool transitioning = locations != null && locations.IsTransitioning;
            bool canMove = !_router.IsSeated && !DialogueActive && !transitioning;
            if (_move.enabled != canMove) _move.enabled = canMove;
            if (_turn.enabled == transitioning) _turn.enabled = !transitioning;
            UpdateFade(transitioning);
            WatchDisplay();
        }

        void LateUpdate()
        {
            SyncBody();
        }

        void SyncBody()
        {
            if (_body == null || _camera == null) return;
            Transform head = _camera.transform;
            _body.SetPositionAndRotation(VrPlacement.FloorUnder(head.position, transform.position.y), Quaternion.Euler(0f, VrPlacement.Yaw(head.rotation), 0f));
        }

        /// <summary>換地點時頭盔裡也淡出淡入（LocationSwitcher 的淡出是桌面畫面的 IMGUI，頭盔裡看不到）：暗角整個闔上。</summary>
        void UpdateFade(bool transitioning)
        {
            if (_vignette == null || transitioning == _fading) return;
            _fading = transitioning;
            if (transitioning) _vignette.BeginTunnelingVignette(_fade);
            else _vignette.EndTunnelingVignette(_fade);
        }

        void WatchDisplay()
        {
            if (_session == null || !_session.ExpectsDisplay) return;
            if (_session.IsDisplayRunning)
            {
                if (_displayLogged) return;
                _displayLogged = true;
                VrDiagnostics.LogStarted(_session.Name);
                return;
            }
            // 有畫面過或有追蹤過，就是頭盔在用：不會因為畫面的判斷不準而被踢回桌面
            if (_displayLogged || _failed) return;
            if (HeadTracked) _everTracked = true;
            float waited = Time.realtimeSinceStartup - _startTime;
            if (!_displayWarned && waited >= DisplayWarningSeconds)
            {
                _displayWarned = true;
                Debug.LogWarning("[VR] 啟動 10 秒了，頭盔還沒有畫面：請確認 SteamVR 已經啟動、Steam Frame 已經透過 Steam Link 連上，而且 SteamVR 是預設的 OpenXR runtime");
            }
            if (_everTracked || waited < DisplayFallbackSeconds) return;
            _failed = true;
            Failed?.Invoke($"啟動 {DisplayFallbackSeconds:0.#} 秒了，頭盔還沒有畫面、也沒有追蹤（SteamVR 有沒有開？頭盔有沒有連上？）");
        }

        void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (!(device is XRController)) return;
            if (change == InputDeviceChange.Added || change == InputDeviceChange.Reconnected)
                Debug.Log("[VR] 手把連線：" + VrDiagnostics.Describe(device));
        }

        /// <summary>開關手腕面板（左手 B／Y 或選單鍵）。</summary>
        public void ToggleWristPanel()
        {
            if (_wrist != null) _wrist.Visible = !_wrist.Visible;
        }

        void OnGUI()
        {
            // 桌面畫面上的提醒：頭盔還沒有畫面時，桌面視窗會是一個沒有追蹤的鏡頭
            if (_session == null || !_session.ExpectsDisplay || _session.IsDisplayRunning || _failed) return;
            GUI.Label(new Rect(20f, Screen.height - 40f, 900f, 30f), "VR：等待頭盔的畫面…");
        }

        void OnDestroy()
        {
            ReleaseResources();
            // 這個玩家啟動的 XR 一定要關掉（離開 Play Mode、換場景時）
            _session?.Stop();
        }

        void ReleaseResources()
        {
            if (_router != null) _router.IntentHandled -= OnIntentHandled;
            InputSystem.onDeviceChange -= OnDeviceChange;
            _headPosition?.Dispose();
            _headTrackingState?.Dispose();
            _headPosition = null;
            _headTrackingState = null;
            DisposeReader(_move != null ? _move.leftHandMoveInput : null);
            DisposeReader(_turn != null ? _turn.rightHandTurnInput : null);
            foreach (Object o in _created)
                if (o != null) Destroy(o);
            _created.Clear();
        }

        static void DisposeReader(UnityEngine.XR.Interaction.Toolkit.Inputs.Readers.XRInputValueReader<Vector2> reader)
        {
            if (reader != null && reader.inputSourceMode == UnityEngine.XR.Interaction.Toolkit.Inputs.Readers.XRInputValueReader.InputSourceMode.InputAction)
                reader.inputAction?.Dispose();
        }

        /// <summary>換地點時讓暗角整個闔上（淡出淡入）的設定。</summary>
        sealed class FadeProvider : ITunnelingVignetteProvider
        {
            public VignetteParameters vignetteParameters { get; } = new VignetteParameters
            {
                apertureSize = 0f,
                featheringEffect = 0f,
                easeInTime = LocationSwitcher.FadeSeconds,
                easeOutTime = LocationSwitcher.FadeSeconds,
                easeInTimeLock = false,
                easeOutDelayTime = 0f,
                vignetteColor = Color.black,
                vignetteColorBlend = Color.black,
                apertureVerticalPosition = 0f,
            };
        }
    }
}
