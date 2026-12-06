using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Homebound.Core;
using Homebound.Interaction;
using System.Collections.Generic;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Content;
using Homebound.Runtime.DebugTools;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Events;
using Homebound.Runtime.Locations;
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
        /// <summary>背景乘客（M5）。</summary>
        public PassengerCrowd Passengers { get; private set; }
        /// <summary>換地點（M5）。</summary>
        public LocationSwitcher Locations { get; private set; }
        /// <summary>目前的地點（換地點之後跟著變；換地點的功能還沒建好時是開機的地點）。</summary>
        public LocationRoot Location => Locations != null && Locations.Current != null ? Locations.Current : _firstLocation;
        LocationRoot _firstLocation;

        /// <summary>通勤的一天（M5 第二批）。沙盒模式時也在，但沒有開始（除錯面板 F9 可以開始）。</summary>
        public CommuteLoop Commute { get; private set; }

        void Awake()
        {
            // 同意請求不合格（例如她永遠會答應，R6）時這裡就會丟出例外，不會帶著錯的資料開始遊戲
            SaveData load = PendingLoad;
            PendingLoad = null;
            LoadedFromSave = load != null;
            if (load != null)
            {
                State = GameState.Restore(load, content != null ? content.EventDefinitions() : new List<EventDefinition>(),
                    content != null ? content.ConsentDefinitions() : null);
            }
            else
            {
                State = content != null
                    ? new GameState(seed, content.EventDefinitions(), content.ConsentDefinitions())
                    : new GameState(seed, Array.Empty<EventDefinition>());
                State.Clock.Set(0, StartMinute);
            }
            if (content == null) Debug.LogWarning("GameRoot 沒有指定內容清單，沒有事件和對話");
            Router = new InteractionRouter();
        }

        void Start()
        {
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
            Rig.Failed += OnRigFailed;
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
            // VR 先不放她：R13 的個人空間反應（手伸進她的範圍時退開、信任下降）和蹲低視角的 R16 檢查（§6 U12）都還沒做
            if (playerMode != PlayerMode.VR || PlayerController != null)
            {
                LocationSpawnPoint heroineSpot = LocationSwitcher.HeroineSpotFor(Location);
                _ = SpawnHeroineAsync(heroineSpot);
            }

            Passengers = new GameObject("PassengerCrowd").AddComponent<PassengerCrowd>();
            Passengers.Init(content != null ? content.passengerModel : null, heroineDefinition != null ? heroineDefinition.animatorController : null);
            Passengers.Populate(Location, PassengerCrowd.DensityOverride ?? PassengerCrowd.DefaultDensity, seed, State.Clock.Day);

            Events = gameObject.AddComponent<EventRunner>();
            Events.Init(State, Dialogue, Router);

            Overlay = gameObject.AddComponent<DebugOverlay>();
            Locations = gameObject.AddComponent<LocationSwitcher>();
            Locations.Init(State, Router, Rig, cam, Passengers, Events, content != null ? content.locations : null);
            Commute = gameObject.AddComponent<CommuteLoop>();
            Commute.Init(this);
            Locations.Adopt(_firstLocation);

            Overlay.Init(State, Router, Events);
            Overlay.Passengers = Passengers;
            Overlay.Locations = Locations;
            Overlay.Commute = Commute;
            if (startMode == GameStartMode.Commute) Commute.Begin();
        }

        /// <summary>
        /// VR 玩家建好之後才發現不能用（例如 XR 啟動了，但頭盔一直沒有畫面、也沒有追蹤）：改用桌面玩家，站在同一個位置，
        /// 遊戲照樣能玩。舊的 VR 玩家刪掉時會自己關掉 XR。VR 模式原本不放她，換成桌面之後才生成。
        /// </summary>
        void OnRigFailed(string why)
        {
            IPlayerRig failed = Rig;
            if (failed == null || ReferenceEquals(failed, PlayerController)) return;
            failed.Failed -= OnRigFailed;
            Debug.LogWarning($"VR 玩家不能用：{why}；改用桌面");
            Transform body = failed.Body;
            Vector3 position = body != null ? body.position : Vector3.zero;
            Quaternion facing = body != null ? Quaternion.Euler(0f, body.eulerAngles.y, 0f) : Quaternion.identity;
            if (failed is Component component && component != null) Destroy(component.gameObject);

            Rig = CreateDesktopPlayer();
            Rig.Failed += OnRigFailed;
            Rig.Camera.backgroundColor = Location.CameraBackground;
            Rig.PlaceAt(position, facing);
            if (Characters != null) Characters.viewer = Rig.Camera.transform;
            if (Locations != null) Locations.ReplacePlayer(Rig, Rig.Camera);
            if (CharacterActor.FindIncludingInactive(CharacterIds.Heroine) == null)
                _ = SpawnHeroineAsync(LocationSwitcher.HeroineSpotFor(Location));
            if (Dialogue != null && Dialogue.View != null)
                Dialogue.View.ShowHint("頭盔一直沒有畫面，先改用桌面玩。接好頭盔之後，重新進 Play Mode。", 8f);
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
