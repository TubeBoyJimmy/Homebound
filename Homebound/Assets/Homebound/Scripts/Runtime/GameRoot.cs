using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Content;
using Homebound.Runtime.DebugTools;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Events;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Player;

namespace Homebound.Runtime
{
    /// <summary>
    /// 組合根（DESIGN.md §4.4）：Boot 場景裡唯一的物件，開機時組裝整個遊戲。
    /// M1a：建立 GameState（M3 的規則服務）與意圖路由器，組出車廂、桌面玩家和除錯面板。
    /// M2：依角色定義檔生成女主角（模型、動畫、視線、表情）。
    /// M4：讀內容清單（同意請求、事件、對話專案），建立對話系統和事件執行器。
    /// </summary>
    public class GameRoot : MonoBehaviour
    {
        /// <summary>女主角的暫定位置：玩家起點前方 2 公尺、走道偏右（再往右會踩進長椅）。</summary>
        static readonly Vector3 HeroineSpot = new Vector3(0.35f, 0f, 2f);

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

        public GameState State { get; private set; }
        public InteractionRouter Router { get; private set; }
        public FirstPersonController PlayerController { get; private set; }
        public DesktopInput Desktop { get; private set; }
        public DebugOverlay Overlay { get; private set; }
        public CharacterLoader Characters { get; private set; }
        public DialogueHost Dialogue { get; private set; }
        public EventRunner Events { get; private set; }

        void Awake()
        {
            // 同意請求不合格（例如她永遠會答應，R6）時這裡就會丟出例外，不會帶著錯的資料開始遊戲
            State = content != null
                ? new GameState(seed, content.EventDefinitions(), content.ConsentDefinitions())
                : new GameState(seed, Array.Empty<EventDefinition>());
            if (content == null) Debug.LogWarning("GameRoot 沒有指定內容清單，沒有事件和對話");
            State.Clock.Set(0, StartMinute);
            Router = new InteractionRouter();
        }

        void Start()
        {
            CreateFillLight();

            var playerGo = new GameObject("Player");
            Camera cam = CreateCamera(playerGo.transform);
            cam.gameObject.AddComponent<PlayerHands>().Init(Router);
            Desktop = playerGo.AddComponent<DesktopInput>();
            Desktop.Init(cam, Router);

            var dialogueGo = new GameObject("Dialogue");
            Dialogue = dialogueGo.AddComponent<DialogueHost>();
            Dialogue.Init(content != null ? content.dialogue : null);
            Desktop.Dialogue = Dialogue.View;

            GameObject car = TrainCarBuilder.Build(Vector3.zero);

            var characters = new GameObject("Characters");
            characters.transform.SetParent(car.transform, false);
            Characters = characters.AddComponent<CharacterLoader>();
            Characters.viewer = cam.transform;
            Characters.seed = seed;
            // 面向車廂中央的玩家起點（VRM 預設面向 +Z）
            _ = Characters.SpawnAsync(heroineDefinition, HeroineSpot, 180f);

            PlayerController = playerGo.AddComponent<FirstPersonController>();
            PlayerController.Init(cam, Desktop, Router);

            Events = gameObject.AddComponent<EventRunner>();
            Events.Init(State, Dialogue, Router);

            Overlay = gameObject.AddComponent<DebugOverlay>();
            Overlay.Init(State, Router, Events);
        }

        /// <summary>低強度的方向光補光；車廂的主要照明是 TrainCarBuilder 的天花板燈。</summary>
        static void CreateFillLight()
        {
            var go = new GameObject("Fill Light");
            go.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 0.3f;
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
            camera.backgroundColor = CarLighting.NightSky;
            // 後製（Tonemapping、Bloom）由車廂的 Volume 決定，見 CarLighting
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            return camera;
        }
    }
}
