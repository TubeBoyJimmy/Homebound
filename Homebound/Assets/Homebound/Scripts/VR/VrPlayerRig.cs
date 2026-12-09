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
    /// <item>高度來自頭盔（Floor 追蹤原點）。坐著玩、或頭盔的地板沒校正好時，用「視線高度校正」（<see cref="CalibrateEyeHeight"/>）
    /// 把視線調到站著的眼睛高度（和桌面一樣 1.5 m）；2026-12-06 試玩：「玩家高度又變成過低，有點像抬頭看女主」。</item>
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
    public sealed class VrPlayerRig : MonoBehaviour, IPlayerRig, IPlayerReach
    {
        /// <summary>左搖桿的移動速度（公尺／秒）。比桌面的 1.6 慢一點，比較不會暈。</summary>
        public const float MoveSpeed = 1.2f;
        /// <summary>右搖桿每次轉的角度（度）。</summary>
        public const float SnapTurnDegrees = 30f;
        /// <summary>左搖桿按下切換的「走快一點」（公尺／秒）。2026-12-06 試玩：出了車廂之後 1.2 有點慢。</summary>
        public const float FastMoveSpeed = 2.0f;
        /// <summary>平滑轉向的速度（度／秒），在 VR 選單切換（<see cref="VrComfort.SmoothTurn"/>）。</summary>
        public const float SmoothTurnSpeed = 75f;
        /// <summary>頭盔啟動之後，等多久還沒有畫面就在 Console 提醒（秒）。</summary>
        const float DisplayWarningSeconds = 10f;
        /// <summary>
        /// 真的頭盔第一次追蹤穩定後，頭離地板低於這個高度（公尺）就當作坐著玩，自動校正視線高度（推估：站著的成年人眼睛約 1.45 m 以上，
        /// 坐著約 1.1–1.25 m）。只有真的頭盔會自動校正；測試、模擬器不會。
        /// </summary>
        public const float AutoCalibrateBelow = 1.3f;
        /// <summary>頭盔追蹤穩定多久之後才量高度（秒）：剛戴上時位置還在跳。</summary>
        public const float AutoCalibrateAfterSeconds = 1.0f;
        /// <summary>坐著玩時，遊戲裡坐下視線要降多少（公尺）：桌面站著和坐著的眼睛高度差（1.5 − 1.15）。</summary>
        public const float SeatedDrop = FirstPersonController.StandingEyeHeight - FirstPersonController.SeatedEyeHeight;


        GameRoot _root;
        InteractionRouter _router;
        IXrSession _session;
        XROrigin _origin;
        Camera _camera;
        Transform _cameraOffset;
        Transform _heightCalibration;
        float _heightOffset;
        bool _heightCalibrated;
        bool _seatedPlay;
        bool _autoHeightChecked;
        float _headTrackedSince = -1f;
        Transform _body;
        VrHand _left;
        VrHand _right;
        LocomotionMediator _mediator;
        VrMoveProvider _move;
        SnapTurnProvider _turn;
        ContinuousTurnProvider _smoothTurn;
        VrMenu _menu;
        bool _fastWalk;
        bool _headWasTracked = true;
        float _displayStartedAt = -1f;
        bool _displayDetailsLogged;
        TunnelingVignetteController _vignette;
        VrDialoguePanel _dialogue;
        VrWristPanel _wrist;
        InputAction _headPosition;
        InputAction _headTrackingState;
        VrPoseDriverGuard _headGuard;
        readonly ICarried[] _carried = new ICarried[2];
        System.Action<HandSide, float, float> _barHaptics;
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

        public Transform Body => _body;
        public Camera Camera => _camera;
        public XROrigin Origin => _origin;
        public Transform CameraOffset => _cameraOffset;
        /// <summary>視線高度校正那一層（Camera Offset 的上一層；XR Origin 在 Floor 模式會把 Camera Offset 的高度歸零，所以校正放在這一層）。</summary>
        public Transform HeightCalibration => _heightCalibration;
        /// <summary>視線高度有沒有校正過（沒有：照頭盔的實際高度）。</summary>
        public bool HeightCalibrated => _heightCalibrated;
        /// <summary>坐著玩：校正時頭比較低（或在遊戲裡坐著）；遊戲裡坐下時視線會跟著降 <see cref="SeatedDrop"/>。</summary>
        public bool SeatedPlay => _seatedPlay;
        /// <summary>現在加在頭盔高度上的校正（公尺，可以是負的）。</summary>
        public float AppliedHeightOffset => _heightCalibration != null ? _heightCalibration.localPosition.y : 0f;
        /// <summary>頭盔現在離 XR Origin 地板的實際高度（公尺，不含校正）。</summary>
        public float RealHeadHeight => _camera != null && _cameraOffset != null ? _camera.transform.localPosition.y + _cameraOffset.localPosition.y : 0f;
        public VrHand LeftHand => _left;
        public VrHand RightHand => _right;
        public VrHand Hand(HandSide side) => side == HandSide.Left ? _left : _right;
        public VrMoveProvider MoveProvider => _move;
        public SnapTurnProvider TurnProvider => _turn;
        public ContinuousTurnProvider SmoothTurnProvider => _smoothTurn;
        /// <summary>VR 選單（左手 B／Y 或選單鍵）。</summary>
        public VrMenu Menu => _menu;
        /// <summary>現在是不是「走快一點」（左搖桿按下切換，每次開 VR 都從一般速度開始）。</summary>
        public bool FastWalk => _fastWalk;
        /// <summary>
        /// 真的頭盔（不是模擬器、也不是測試）：應該有真的手把。這時還沒有手把的手當作沒有追蹤、藏起來（<see cref="VrHand.IsTracked"/>）。
        /// </summary>
        public bool ExpectsRealDevices => _session != null && _session.ExpectsDisplay;
        /// <summary>要不要在 Console 記診斷（只有真的頭盔才記；測試、模擬器不記）。</summary>
        public bool LogsDiagnostics => ExpectsRealDevices;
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

            // 視線高度校正放在 Camera Offset 的上一層：XR Origin 在 Floor 模式會把 Camera Offset 的高度設回 0（XROrigin.MoveOffsetHeight）。
            // 手掛在 Camera Offset 底下，跟著頭一起移；Body（頭盔正下方的地板）掛在根節點，不受影響。
            _heightCalibration = new GameObject("視線高度校正").transform;
            _heightCalibration.SetParent(transform, false);
            _cameraOffset = new GameObject("Camera Offset").transform;
            _cameraOffset.SetParent(_heightCalibration, false);
            // 模擬器的頭盔從地板開始；真正的頭盔由 XR Origin 依追蹤原點設定（Floor：0）
            if (session.NeedsStandingHeightOffset) _cameraOffset.localPosition = new Vector3(0f, FirstPersonController.StandingEyeHeight, 0f);
            _camera = CreateCamera(_cameraOffset);
            _headGuard = new VrPoseDriverGuard(_camera.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>());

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
            _wrist.Visible = false;
            _menu = VrMenu.Create(transform, this);
            // 頭盔進到她的身體裡面、頭貼到她腿邊、趴在地上往上看時她虛化（R16 的低角度檢查；虛化==true，見 VrBodyClipGuard）
            gameObject.AddComponent<VrBodyClipGuard>().Init(this);
            // 穿裙子的乘客也一樣：頭伸進她的裙子、貼到她腿邊、趴在地上往上看時，她整個不畫（R16；虛化==true，見 VrPassengerClipGuard）
            gameObject.AddComponent<VrPassengerClipGuard>().Init(this);

            _router.IntentHandled += OnIntentHandled;
            // 咖啡吧台的震動（到底、卡榫、鎖上）：交給吧台用（Runtime 不引用 VR 組件）
            _barHaptics = (side, strength, seconds) => { VrHand hand = Hand(side); if (hand != null) hand.Pulse(strength, seconds); };
            Homebound.Runtime.Barista.BarStation.GlobalHaptics = _barHaptics;
            InputSystem.onDeviceChange += OnDeviceChange;
            Application.focusChanged += OnFocusChanged;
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

            var smoothGo = new GameObject("Smooth Turn（右搖桿）");
            smoothGo.transform.SetParent(go.transform, false);
            _smoothTurn = smoothGo.AddComponent<ContinuousTurnProvider>();
            _smoothTurn.mediator = _mediator;
            _smoothTurn.turnSpeed = SmoothTurnSpeed;
            _smoothTurn.leftHandTurnInput = VrBindings.Unused("左手平滑轉向（不使用）");
            _smoothTurn.rightHandTurnInput = VrBindings.StickReader("右手平滑轉向", HandSide.Right);
            _smoothTurn.enabled = false;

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
            // 不是 VR 場景（例如在通勤場景按 F12 切到 VR）：用預設的暗角
            if (prefab == null)
            {
                VrDefaults defaults = VrDefaults.Load();
                prefab = defaults != null ? defaults.TunnelingVignettePrefab : null;
            }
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

        /// <summary>產生一個純色材質（手的射線、找不到手的模型時的方塊用），玩家刪除時一起刪掉。</summary>
        public Material CreateColorMaterial(string materialName, Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            var material = new Material(shader) { name = "VR " + materialName };
            material.SetColor("_BaseColor", color);
            _created.Add(material);
            return material;
        }

        /// <summary>複製一份材質（手的外觀用：改畫的順序、測試改顏色都不會動到素材本身），玩家刪除時一起刪掉。</summary>
        public Material CopyMaterial(Material source)
        {
            var material = new Material(source) { name = "VR " + source.name };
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
                    if (intent.Target is ICarried item)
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
            ApplyHeight();
            PlaceAt(seat.SitPosition, Quaternion.LookRotation(seat.FacingDirection, Vector3.up));
        }

        /// <summary>和桌面的 StandUp 一樣：往走道方向離開座位，不改面向（SeatSpot.CanLeave 已確認不在角色的範圍內）。</summary>
        void StandUp()
        {
            if (_seat == null) return;
            Vector3 stand = _seat.StandPosition;
            _seat = null;
            ApplyHeight();
            MoveHeadTo(stand);
        }

        // ---- 視線高度校正（2026-12-06 試玩：「玩家高度又變成過低，有點像抬頭看女主」）----

        /// <summary>
        /// 以現在的頭高校正：之後站著時視線在 <see cref="FirstPersonController.StandingEyeHeight"/>（和桌面一樣 1.5 m）。
        /// 校正時頭比較低（低於 <see cref="AutoCalibrateBelow"/>）或在遊戲裡坐著，就當作坐著玩：遊戲裡坐下時視線降 <see cref="SeatedDrop"/>、站起來恢復。
        /// 不存檔：坐著玩和站著玩不一樣，每次開 VR 都重新判斷。
        /// </summary>
        public void CalibrateEyeHeight()
        {
            float real = RealHeadHeight;
            _heightOffset = FirstPersonController.StandingEyeHeight - real;
            _seatedPlay = _seat != null || real < AutoCalibrateBelow;
            _heightCalibrated = true;
            ApplyHeight();
            if (LogsDiagnostics)
                Debug.Log($"[VR] 視線高度校正：頭盔離地板 {real:F2} 公尺 → 加 {_heightOffset:+0.00;-0.00} 公尺（{(_seatedPlay ? "坐著玩" : "站著玩")}）");
        }

        /// <summary>改回頭盔的實際高度（不校正）。</summary>
        public void UseRealHeight()
        {
            _heightCalibrated = false;
            _seatedPlay = false;
            _heightOffset = 0f;
            ApplyHeight();
            if (LogsDiagnostics) Debug.Log("[VR] 視線高度：照頭盔的實際高度");
        }

        /// <summary>第一次追蹤到的頭高要不要自動校正（低於 <see cref="AutoCalibrateBelow"/>：當作坐著玩）。</summary>
        public static bool ShouldAutoCalibrate(float realHeadHeight) => realHeadHeight < AutoCalibrateBelow;

        void ApplyHeight()
        {
            if (_heightCalibration == null) return;
            float y = _heightCalibrated ? _heightOffset - (_seatedPlay && _seat != null ? SeatedDrop : 0f) : 0f;
            _heightCalibration.localPosition = new Vector3(0f, y, 0f);
        }

        /// <summary>真的頭盔：追蹤穩定 <see cref="AutoCalibrateAfterSeconds"/> 秒後量一次頭高，記進診斷；太低就自動校正、提示一次。</summary>
        void WatchHeight()
        {
            if (_autoHeightChecked || !ExpectsRealDevices) return;
            if (!HeadTracked)
            {
                _headTrackedSince = -1f;
                return;
            }
            if (_headTrackedSince < 0f) _headTrackedSince = Time.unscaledTime;
            if (Time.unscaledTime - _headTrackedSince < AutoCalibrateAfterSeconds) return;
            _autoHeightChecked = true;
            float real = RealHeadHeight;
            string mode = _origin != null ? _origin.CurrentTrackingOriginMode.ToString() : "？";
            bool calibrate = ShouldAutoCalibrate(real) && !_heightCalibrated;
            if (LogsDiagnostics)
                Debug.Log($"[VR] 追蹤原點 {mode}；第一次追蹤穩定時頭盔離地板 {real:F2} 公尺 → {(calibrate ? "當作坐著玩，自動校正視線高度" : "照實際高度")}");
            if (!calibrate) return;
            CalibrateEyeHeight();
            if (_root != null) _root.ShowHint($"看起來你是坐著玩：視線調到站著的高度（{FirstPersonController.StandingEyeHeight:0.0#} 公尺）。VR 選單可以重新校正，或改回實際高度。");
        }

        // ---- 每一幀 ----

        /// <summary>頭盔的姿勢元件被取消、馬上重新啟動過幾次（測試、診斷用）。</summary>
        public int HeadDriverRestarts => _headGuard != null ? _headGuard.Restarts : 0;

        void Update()
        {
            // 頭盔的姿勢元件被取消了（Editor 的遊戲畫面取得或失去焦點時會這樣），頭盔卻還說有追蹤：馬上重新啟動，畫面才不會跟著頭轉
            if (_headGuard != null && _headGuard.Check(HeadTracked) && LogsDiagnostics)
                Debug.Log("[VR] 頭盔：姿勢元件被取消了，頭盔還在追蹤 → 重新啟動");
            if (_placementWaitsForTracking && HeadTracked)
            {
                _placementWaitsForTracking = false;
                if (_hasPlacement) ApplyPlacement();
            }

            LocationSwitcher locations = Locations;
            bool transitioning = locations != null && locations.IsTransitioning;
            bool canMove = !_router.IsSeated && !DialogueActive && !transitioning;
            if (_move.enabled != canMove) _move.enabled = canMove;
            // 轉向：每次 30 度或平滑（VR 選單切換）；換地點中兩種都不能轉
            bool smooth = VrComfort.SmoothTurn;
            bool snapOn = !transitioning && !smooth;
            bool smoothOn = !transitioning && smooth;
            if (_turn.enabled != snapOn) _turn.enabled = snapOn;
            if (_smoothTurn.enabled != smoothOn) _smoothTurn.enabled = smoothOn;
            float speed = _fastWalk ? FastMoveSpeed : MoveSpeed;
            if (!Mathf.Approximately(_move.moveSpeed, speed)) _move.moveSpeed = speed;
            // 手腕狀態面板：在選單打開，而且左手有追蹤時才顯示（一開始手把還沒追蹤時不會貼在臉上）
            bool wrist = VrComfort.WristPanel && _left != null && _left.IsTracked;
            if (_wrist != null && _wrist.Visible != wrist) _wrist.Visible = wrist;
            UpdateFade(transitioning);
            WatchDisplay();
            WatchHead();
            WatchHeight();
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
                if (!_displayLogged)
                {
                    _displayLogged = true;
                    _displayStartedAt = Time.realtimeSinceStartup;
                    VrDiagnostics.LogStarted(_session.Name);
                }
                // 剛開始顯示的那一刻還讀不到更新率和解析度（2026-12-06 實測是 0 Hz、0×0）：3 秒後再記一次（U4）
                else if (!_displayDetailsLogged && Time.realtimeSinceStartup - _displayStartedAt >= 3f)
                {
                    _displayDetailsLogged = true;
                    Debug.Log($"[VR] 頭盔顯示（開始 3 秒後）：{VrDiagnostics.Display()}\n手把：{VrDiagnostics.Controllers().Replace('\n', '；')}");
                }
                return;
            }
            // 不會自動退回桌面（2026-12-06 你決定）：只提醒，要不要切回桌面由你按 F12
            if (_displayLogged || _displayWarned || Time.realtimeSinceStartup - _startTime < DisplayWarningSeconds) return;
            _displayWarned = true;
            Debug.LogWarning("[VR] 啟動 10 秒了，頭盔還沒有畫面：請確認 SteamVR 已經啟動、Steam Frame 已經透過 Steam Link 連上，而且 SteamVR 是預設的 OpenXR runtime。按 F12 可以切回桌面");
        }

        void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (!(device is XRController) && !(device is XRHMD)) return;
            if (device is XRController && (change == InputDeviceChange.Added || change == InputDeviceChange.Reconnected))
                Debug.Log("[VR] 手把連線：" + VrDiagnostics.Describe(device));
            else if (LogsDiagnostics && change != InputDeviceChange.ConfigurationChanged)
                Debug.Log($"[VR] 裝置 {change}：#{device.deviceId} {VrDiagnostics.Describe(device)}");
        }

        /// <summary>診斷：Unity 視窗取得、失去焦點（例如拿下頭盔去按鍵盤）。取得焦點時兩隻手重新啟動姿勢追蹤。</summary>
        void OnFocusChanged(bool focused)
        {
            if (LogsDiagnostics)
                Debug.Log($"[VR] Unity 視窗{(focused ? "取得" : "失去")}焦點；左手 {VrDiagnostics.DescribeHand(HandSide.Left)}；右手 {VrDiagnostics.DescribeHand(HandSide.Right)}");
            if (!focused) return;
            if (_left != null) _left.RestartPoseDriver();
            if (_right != null) _right.RestartPoseDriver();
        }

        /// <summary>診斷：頭盔追蹤中斷、恢復（例如拿下頭盔）。</summary>
        void WatchHead()
        {
            if (!LogsDiagnostics) return;
            bool tracked = HeadTracked;
            if (tracked == _headWasTracked) return;
            _headWasTracked = tracked;
            Debug.Log($"[VR] 頭盔：{(tracked ? "恢復追蹤" : "追蹤中斷")}");
        }

        /// <summary>頭在她身體裡面時讓她虛化的保護（見 <see cref="VrBodyClipGuard"/>）。</summary>
        public VrBodyClipGuard BodyClipGuard => GetComponent<VrBodyClipGuard>();
        /// <summary>頭貼近穿裙子的乘客時讓她不畫的保護（見 <see cref="VrPassengerClipGuard"/>）。</summary>
        public VrPassengerClipGuard PassengerClipGuard => GetComponent<VrPassengerClipGuard>();

        /// <summary>
        /// R13 的個人空間用：頭（頭盔有追蹤時；測試、模擬器沒有頭盔也算）和兩隻有追蹤的手。
        /// 手有兩個點：握把的中心和指尖。追蹤空間的位置用 Camera Offset 底下的位置（搖桿走路、被傳送都不會改變它）。
        /// </summary>
        public void GetReachPoints(List<PlayerReachPoint> points)
        {
            if (_camera != null && (HeadTracked || !ExpectsRealDevices))
                points.Add(new PlayerReachPoint(ReachPart.Head, _camera.transform.position, _camera.transform.localPosition));
            AddHand(points, _left, ReachPart.LeftHand);
            AddHand(points, _right, ReachPart.RightHand);
        }

        void AddHand(List<PlayerReachPoint> points, VrHand hand, ReachPart part)
        {
            if (hand == null || !hand.IsTracked) return;
            IGrabbable held = _router != null ? _router.HeldIn(hand.Side) : null;
            Vector3 tracked = hand.transform.localPosition;
            points.Add(new PlayerReachPoint(part, hand.transform.position, tracked, held));
            points.Add(new PlayerReachPoint(part, hand.PokePoint, tracked, held));
        }

        /// <summary>開關 VR 選單（左手 B／Y 或選單鍵）。</summary>
        public void ToggleMenu()
        {
            if (_menu != null) _menu.Toggle();
        }

        /// <summary>切換走路速度（左搖桿按下、或 VR 選單）。</summary>
        public void ToggleFastWalk()
        {
            _fastWalk = !_fastWalk;
        }

        /// <summary>轉向方式：平滑或每次 30 度（記住，下次開 VR 還是一樣）。</summary>
        public void SetSmoothTurn(bool smooth)
        {
            VrComfort.SmoothTurn = smooth;
        }

        /// <summary>開關手腕狀態面板（也記住）。手腕面板只在左手有追蹤時顯示。</summary>
        public void ToggleWristPanel()
        {
            VrComfort.WristPanel = !VrComfort.WristPanel;
        }

        void OnGUI()
        {
            // 桌面畫面上的提醒：頭盔還沒有畫面時，桌面視窗會是一個沒有追蹤的鏡頭
            if (_session == null || !_session.ExpectsDisplay || _session.IsDisplayRunning) return;
            GUI.Label(new Rect(20f, Screen.height - 40f, 900f, 30f), "VR：等待頭盔的畫面…（按 F12 切回桌面）");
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
            if (Homebound.Runtime.Barista.BarStation.GlobalHaptics == _barHaptics) Homebound.Runtime.Barista.BarStation.GlobalHaptics = null;
            InputSystem.onDeviceChange -= OnDeviceChange;
            Application.focusChanged -= OnFocusChanged;
            _headPosition?.Dispose();
            _headTrackingState?.Dispose();
            _headPosition = null;
            _headTrackingState = null;
            DisposeReader(_move != null ? _move.leftHandMoveInput : null);
            DisposeReader(_turn != null ? _turn.rightHandTurnInput : null);
            DisposeReader(_smoothTurn != null ? _smoothTurn.rightHandTurnInput : null);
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
