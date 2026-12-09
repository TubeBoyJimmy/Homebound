using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using Homebound.Core;
using Homebound.Interaction;
using System.Collections.Generic;
using Homebound.Runtime.Audio;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Content;
using Homebound.Runtime.DebugTools;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Events;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Menu;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Player;

namespace Homebound.Runtime
{
    /// <summary>
    /// 組合根（DESIGN.md §4.4）：Boot 場景裡唯一的物件，開機時組裝整個遊戲。
    /// M1a：建立 GameState（M3 的規則服務）與意圖路由器，組出車廂、桌面玩家和除錯面板。
    /// M2：依角色定義檔生成女主角（模型、動畫、視線、表情）。
    /// M4：讀內容清單（同意請求、事件、對話專案），建立對話系統和事件執行器。
    /// M5：車廂改成「地點」（LocationRoot＋TrainCarLocation，定義檔在內容清單），玩家的可走範圍、出生點都從地點來；
    /// 有乘客的地點放進背景乘客（PassengerCrowd）。
    /// </summary>
    /// <summary>開機後做什麼。</summary>
    public enum GameStartMode
    {
        /// <summary>沙盒：站在開機的地點自由測試（M4 以前的行為；測試和各地點的預覽場景用這個）。</summary>
        Sandbox,
        /// <summary>通勤的一天：從選下班時間開始，一天接一天（M5 第二批，Scenes/Commute.unity）。</summary>
        Commute,
    }

    public class GameRoot : MonoBehaviour
    {
        /// <summary>
        /// 下一次開機要讀的存檔（通勤場景選「繼續上次的進度」時設定，然後重新載入場景）。
        /// 每次進 Play Mode 都清掉：專案關掉了重新載入程式，靜態欄位會留著，不清的話按 Play 會讀到舊的存檔。
        /// </summary>
        public static SaveData PendingLoad;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetPendingLoad()
        {
            PendingLoad = null;
        }

        [Tooltip("Desktop：滑鼠＋鍵盤。VR：頭盔＋手把（要有 VR 組件；只在 VR 場景設定，開機不會自動啟動 VR）")]
        [SerializeField] PlayerMode playerMode = PlayerMode.Desktop;

        public PlayerMode PlayerMode => playerMode;

        [Tooltip("Sandbox：在開機的地點自由測試。Commute：從選下班時間開始玩通勤的一天")]
        [SerializeField] GameStartMode startMode = GameStartMode.Sandbox;

        public GameStartMode StartMode => startMode;

        /// <summary>這次開機是讀存檔開始的（通勤選單就不再問「繼續」）。</summary>
        public bool LoadedFromSave { get; private set; }
        /// <summary>遊戲開始的時刻：第 0 天 18:40（準時下班的第一班車）。時鐘在 M5 才開始走。</summary>
        const int StartMinute = 18 * 60 + 40;

        [SerializeField] int seed = 20261205;

        /// <summary>
        /// 女主角定義檔（Assets/Homebound/Characters/Heroine.asset），在 Boot 場景裡指定。
        /// 一定要由場景直接引用：只用 Resources.Load 拿到、沒有物件引用的話，
        /// Unity 載入場景後清理資源時會把它銷毀（2026-12-06 在 PlayMode 測試遇過）。
        /// </summary>
        [SerializeField] CharacterDefinition heroineDefinition;

        public CharacterDefinition HeroineDefinition => heroineDefinition;

        /// <summary>內容清單（Assets/Homebound/Content/ContentLibrary.asset），在 Boot 場景裡指定；理由同上。</summary>
        [SerializeField] ContentLibrary content;

        public ContentLibrary Content => content;

        /// <summary>
        /// 開機時進入的地點。沒指定時是營運中的車廂（M4 以前的行為）。
        /// 預覽用：複製一份 Boot 場景、在這裡指定別的地點定義檔，按 Play 就能直接在那個地點走動。
        /// 那個地點沒有 <c>heroine_*</c> 出生點時，女主角不會出現。
        /// </summary>
        [SerializeField] LocationDefinition startLocation;

        public GameState State { get; private set; }
        public InteractionRouter Router { get; private set; }
        /// <summary>桌面的第一人稱控制（VR 模式時是 null；需要玩家位置的地方請用 <see cref="Rig"/>）。</summary>
        public FirstPersonController PlayerController { get; private set; }
        /// <summary>玩家（桌面或 VR）：身體、眼睛、換地點時放到出生點。</summary>
        public IPlayerRig Rig { get; private set; }
        public DesktopInput Desktop { get; private set; }
        public DebugOverlay Overlay { get; private set; }
        public CharacterLoader Characters { get; private set; }
        public DialogueHost Dialogue { get; private set; }
        public EventRunner Events { get; private set; }
        /// <summary>R13 的個人空間：手或頭未經邀請伸進她的範圍時，她皺眉退開、信任下降（M1b）。</summary>
        public PersonalSpaceMonitor PersonalSpace { get; private set; }
        /// <summary>背景乘客（M5）。</summary>
        public PassengerCrowd Passengers { get; private set; }
        /// <summary>換地點（M5）。</summary>
        public LocationSwitcher Locations { get; private set; }
        /// <summary>目前的地點（換地點之後跟著變；換地點的功能還沒建好時是開機的地點）。</summary>
        public LocationRoot Location => Locations != null && Locations.Current != null ? Locations.Current : _firstLocation;
        LocationRoot _firstLocation;

        /// <summary>通勤的一天（M5 第二批）。沙盒模式時也在，但沒有開始（除錯面板 F9 可以開始）。</summary>
        public CommuteLoop Commute { get; private set; }

        /// <summary>手機（M5 第四批：桌面按 Tab；訊息和通勤筆記）。</summary>
        public Homebound.Runtime.Phone.PhoneView Phone { get; private set; }

        /// <summary>聲音（M5 第七批）：播放用聲音表的 id；通勤、介面、腳步的聲音由它底下的元件自己看狀態決定什麼時候響。</summary>
        public AudioService Audio { get; private set; }

        void Awake()
        {
            // 同意請求不合格（例如她永遠會答應，R6）時這裡就會丟出例外，不會帶著錯的資料開始遊戲
            SaveData load = PendingLoad;
            PendingLoad = null;
            LoadedFromSave = load != null;
            // 她的事（第八批）：讀 Resources 的資料、檢查（有問題只在 Console 留一則說明）；資料缺的時候是空的，遊戲照樣開
            HashSet<string> nodes = content != null && content.dialogue != null ? new HashSet<string>(content.dialogue.NodeNames) : null;
            Func<string, bool> nodeExists = nodes != null ? (Func<string, bool>)nodes.Contains : _ => false;
            StoryCatalog story = StoryContent.LoadForGame(nodes != null ? nodeExists : null);
            if (load != null)
            {
                State = GameState.Restore(load, content != null ? content.EventDefinitions() : new List<EventDefinition>(),
                    content != null ? content.ConsentDefinitions() : null, content != null ? content.RouteSettings() : null, story);
            }
            else
            {
                State = content != null
                    ? new GameState(seed, content.EventDefinitions(), content.ConsentDefinitions(), content.RouteSettings(), story)
                    : new GameState(seed, Array.Empty<EventDefinition>(), story: story);
                State.Clock.Set(0, StartMinute);
            }
            State.Story.NodeExists = nodeExists;
            if (content == null) Debug.LogWarning("GameRoot 沒有指定內容清單，沒有事件和對話");
            Router = new InteractionRouter();
        }

        void Start()
        {
            // 從標題進來時照標題選的模式、地點開機（沒有經過標題時是 null：測試、直接開場景，行為和以前一樣）
            LaunchRequest launch = GameLaunch.TakeForGameRoot();
            launch?.ApplyTo(ref startMode, ref startLocation, content);

            var dialogueGo = new GameObject("Dialogue");
            Dialogue = dialogueGo.AddComponent<DialogueHost>();
            Dialogue.Init(content != null ? content.dialogue : null);

            LocationDefinition first = startLocation != null ? startLocation : content != null ? content.FindLocation(EventRunner.TrainCarLocationId) : null;
            _firstLocation = first != null && first.prefab != null ? CreateLocation(first) : CreateTrainCar(seed);

            // 玩家：VR 場景而且 VR 組件有登記時用 VR，否則用桌面（開機不會自動啟動 VR）
            if (playerMode == PlayerMode.VR)
            {
                Rig = PlayerRigFactory.CreateVr != null ? PlayerRigFactory.CreateVr(this) : null;
                if (Rig == null) Debug.LogWarning("VR 模式：VR 組件沒有登記，或 VR 啟動失敗，改用桌面");
            }
            if (Rig == null) Rig = CreateDesktopPlayer();
            Camera cam = Rig.Camera;
            cam.backgroundColor = Location.CameraBackground;
            LocationSpawnPoint start = Location.FindSpawnOrDefault(LocationRoot.DefaultSpawnId);
            if (start != null) Rig.PlaceAt(start.Position, start.Facing);

            // 角色不放在地點底下：換地點時地點會整個刪掉，她要留著
            var characters = new GameObject("Characters");
            Characters = characters.AddComponent<CharacterLoader>();
            Characters.viewer = cam.transform;
            Characters.seed = seed;
            // 她一定會生成（之後換到她在的地點時要用）；開機的地點是 Private 或沒有她的位置時，生成後就讓她不在場。
            // VR 也有她（2026-12-06）：R13 的個人空間（PersonalSpaceMonitor）、R16 的低角度檢查與裙襬封口（SkirtHemCap）、
            // 頭在她身體裡她就虛化（VR 的 VrBodyClipGuard、CharacterFade）都做好了
            LocationSpawnPoint heroineSpot = LocationSwitcher.HeroineSpotFor(Location);
            _ = SpawnHeroineAsync(heroineSpot);

            Passengers = new GameObject("PassengerCrowd").AddComponent<PassengerCrowd>();
            // 有乘客母版的檔案時在這裡載入（每個 Play 階段只載一次，約 1.4 秒）；沒有就用人偶
            Passengers.Init(content != null ? content.passengerModel : null, heroineDefinition != null ? heroineDefinition.animatorController : null,
                content != null ? content.passengerCatalog : null);
            Passengers.Populate(Location, PassengerCrowd.DensityOverride ?? PassengerCrowd.DefaultDensity, seed, State.Clock.Day);

            Events = gameObject.AddComponent<EventRunner>();
            Events.Init(State, Dialogue, Router);

            PersonalSpace = gameObject.AddComponent<PersonalSpaceMonitor>();
            PersonalSpace.Init(this);

            Overlay = gameObject.AddComponent<DebugOverlay>();
            Locations = gameObject.AddComponent<LocationSwitcher>();
            Locations.Init(State, Router, Rig, cam, Passengers, Events, content != null ? content.locations : null);
            Commute = gameObject.AddComponent<CommuteLoop>();
            Commute.Init(this);
            Phone = gameObject.AddComponent<Homebound.Runtime.Phone.PhoneView>();
            Phone.Init(this);
            Audio = AudioService.Create(this);
            Locations.Adopt(_firstLocation);

            Overlay.Init(State, Router, Events);
            Overlay.Passengers = Passengers;
            Overlay.Locations = Locations;
            Overlay.Commute = Commute;
            GameMenus.Attach(this, launch); // 設定套用一次、暫停選單（Esc）、參觀模式
            if (startMode == GameStartMode.Commute) Commute.Begin();
        }

        // ---- 切換桌面／VR（2026-12-06 你決定：用按鍵切換，不用「幾秒沒有畫面就退回」的門檻）----

        /// <summary>切換桌面和 VR 的按鍵。在 F 鍵列的最右邊，戴著頭盔也摸得到。</summary>
        public const Key PlayerModeToggleKey = Key.F12;

        /// <summary>現在是不是 VR 玩家。</summary>
        public bool IsVr => Rig != null && PlayerController == null;

        void Update()
        {
            if (GamePause.BlocksGameplayInput) return; // 暫停選單開著時 F12 不切換
            Keyboard kb = Keyboard.current;
            if (kb != null && kb[PlayerModeToggleKey].wasPressedThisFrame) TryTogglePlayerMode(out _);
        }

        /// <summary>
        /// 桌面 ⇄ VR（F12）。VR → 桌面：只有正在換地點時不行（頭盔沒畫面時要能切回來）。
        /// 桌面 → VR：事件進行中、坐著、手上拿著東西、正在換地點時不行，XR 啟動不了也不行；不行時回傳 false 和原因，畫面上也會提示。
        /// </summary>
        public bool TryTogglePlayerMode(out string why)
        {
            why = null;
            if (Locations != null && Locations.IsTransitioning) why = "正在換地點";
            else if (IsVr) SwitchToDesktop();
            else TrySwitchToVr(out why);
            if (why != null) Hint($"不能切換：{why}");
            return why == null;
        }

        bool TrySwitchToVr(out string why)
        {
            why = null;
            if (State.ActiveEvent != null) why = "事件進行中";
            else if (Router.IsSeated) why = "坐著的時候不能切換，先站起來";
            else if (Router.HeldIn(HandSide.Right) != null || Router.HeldIn(HandSide.Left) != null) why = "手上拿著東西";
            else if (PlayerRigFactory.CreateVr == null) why = "VR 組件沒有載入";
            if (why != null) return false;

            Transform body = Rig.Body;
            Vector3 position = body.position;
            Quaternion facing = Quaternion.Euler(0f, body.eulerAngles.y, 0f);
            IPlayerRig vr = PlayerRigFactory.CreateVr(this);
            if (vr == null)
            {
                why = "VR 沒有啟動（原因見 Console）";
                return false;
            }
            Destroy(PlayerController.gameObject); // 鏡頭、手、桌面按鍵一起刪掉
            PlayerController = null;
            Desktop = null;
            AdoptRig(vr, position, facing);
            Hint($"VR 模式：按 {PlayerModeToggleKey} 回到桌面");
            return true;
        }

        void SwitchToDesktop()
        {
            // 手上的東西先放下：VR 的手刪掉時不會帶走它，路由器也不會以為你還拿著（不然換不了地點）
            foreach (HandSide hand in new[] { HandSide.Left, HandSide.Right })
                if (Router.HeldIn(hand) != null) Router.Submit(Intent.Release(hand));
            Transform body = Rig.Body;
            Vector3 position = body != null ? body.position : Vector3.zero;
            Quaternion facing = body != null ? Quaternion.Euler(0f, body.eulerAngles.y, 0f) : Quaternion.identity;
            if (Rig is Component vr && vr != null) Destroy(vr.gameObject); // VR 玩家刪掉時會關掉它啟動的 XR
            AdoptRig(CreateDesktopPlayer(), position, facing);
            // 坐著就照樣坐著（站不站得起來照平常的規則）
            if (Router.CurrentSeat is SeatSpot seat) PlayerController.AdoptSeat(seat);
            // 她一直都在（VR 也有她）；還沒生成的話（例如模型還在載入時切換）在這裡補（載入完成時會自己放到正確的位置）
            if (CharacterActor.FindIncludingInactive(CharacterIds.Heroine) == null)
                _ = SpawnHeroineAsync(LocationSwitcher.HeroineSpotFor(Location));
            Hint($"桌面模式：按 {PlayerModeToggleKey} 切到 VR");
        }

        /// <summary>換成新的玩家：站在原本的位置，鏡頭背景色、她的視線、換地點都改用新的玩家。</summary>
        void AdoptRig(IPlayerRig rig, Vector3 position, Quaternion facing)
        {
            Rig = rig;
            rig.Camera.backgroundColor = Location.CameraBackground;
            rig.PlaceAt(position, facing);
            if (Characters != null) Characters.viewer = rig.Camera.transform;
            // 她生成時記下了當時的鏡頭（視線）：改成新的鏡頭，不然她會一直看著刪掉的鏡頭
            foreach (CharacterGaze gaze in Resources.FindObjectsOfTypeAll<CharacterGaze>())
                if (gaze != null && gaze.gameObject.scene.IsValid()) gaze.Viewer = rig.Camera.transform;
            if (Locations != null) Locations.ReplacePlayer(rig, rig.Camera);
        }

        /// <summary>畫面上（對話框的位置）顯示一行提示 4 秒。</summary>
        public void ShowHint(string text) => Hint(text);

        void Hint(string text)
        {
            if (Dialogue != null && Dialogue.View != null) Dialogue.View.ShowHint(text, 4f);
        }

        /// <summary>桌面的玩家：第一人稱鏡頭、桌面按鍵、手、走路與坐下（M1a）。</summary>
        IPlayerRig CreateDesktopPlayer()
        {
            var playerGo = new GameObject("Player");
            Camera cam = CreateCamera(playerGo.transform);
            cam.gameObject.AddComponent<PlayerHands>().Init(Router);
            Desktop = playerGo.AddComponent<DesktopInput>();
            Desktop.Init(cam, Router);
            Desktop.Dialogue = Dialogue.View;
            PlayerController = playerGo.AddComponent<FirstPersonController>();
            PlayerController.Init(cam, Desktop, Router);
            return PlayerController;
        }

        /// <summary>營運中的車廂（地點 train_car）：先掛建造器，再掛 LocationRoot，LocationRoot 醒來時就會建好車廂。</summary>
        static LocationRoot CreateTrainCar(int carSeed)
        {
            var go = new GameObject("Location: " + EventRunner.TrainCarLocationId);
            go.SetActive(false);
            go.AddComponent<TrainCarLocation>().Configure(carSeed);
            LocationRoot root = go.AddComponent<LocationRoot>();
            go.SetActive(true);
            return root;
        }

        /// <summary>
        /// 從定義檔建出地點：prefab 先放在一個停用的物件底下複製（這時還不會建），設定好定義檔再移出來，
        /// 移出來的那一刻 LocationRoot 醒來、建造器開始建。
        /// </summary>
        public static LocationRoot CreateLocation(LocationDefinition definition)
        {
            var holder = new GameObject("(建立地點中)");
            holder.SetActive(false);
            GameObject go = Instantiate(definition.prefab, holder.transform);
            go.name = "Location: " + definition.id;
            LocationRoot root = go.GetComponent<LocationRoot>();
            root.SetDefinition(definition);
            go.transform.SetParent(null, false);
            Destroy(holder);
            return root;
        }

        /// <summary>
        /// 生成女主角，載入完成後放到目前地點她該在的位置（或讓她不在場）：
        /// 模型載入要幾秒，這段時間玩家可能已經換了地點；Private 地點她一律不在場（見 LocationSwitcher）。
        /// </summary>
        async System.Threading.Tasks.Task SpawnHeroineAsync(LocationSpawnPoint spot)
        {
            Vector3 position = spot != null ? spot.Position : Vector3.zero;
            float yaw = spot != null ? spot.Facing.eulerAngles.y : 0f;
            CharacterActor actor = await Characters.SpawnAsync(heroineDefinition, position, yaw);
            if (actor == null || this == null || Locations == null) return;
            Locations.RefreshHeroine();
        }

        static Camera CreateCamera(Transform player)
        {
            var go = new GameObject("MainCamera");
            go.tag = "MainCamera";
            go.transform.SetParent(player, false);
            go.transform.localPosition = new Vector3(0f, FirstPersonController.StandingEyeHeight, 0f);
            go.AddComponent<AudioListener>();
            var camera = go.AddComponent<Camera>();
            camera.nearClipPlane = 0.05f; // 站在擋板、扶桿旁邊時，近的東西不要被切掉
            camera.farClipPlane = 1500f;  // 窗外遠方的高樓（霧在 650 公尺處完全遮住）
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = CarLighting.NightSky; // 進入地點後改用地點的背景色
            // 後製（Tonemapping、Bloom）由車廂的 Volume 決定，見 CarLighting
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            return camera;
        }
    }
}
