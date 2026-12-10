using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using Homebound.Core;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Events;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Menu;
using Homebound.Runtime.Protagonist;

namespace Homebound.Runtime.Photo
{
    /// <summary>問她可不可以拍照、她提議拍照的那一小段對話（事件的定義寫在程式裡，不在內容清單；照 TrainChat 的做法）。</summary>
    public static class PhotoDialogue
    {
        public const string AskEventId = "photo_ask";
        public const string OfferEventId = "photo_offer";
        /// <summary>你問她（Dialogue/Photo/Photo.yarn）。</summary>
        public const string AskNode = "Photo_Ask";
        /// <summary>她提議（同一個檔）。</summary>
        public const string OfferNode = "Photo_Offer";

        /// <summary>你問她的那一小段：在公共地點、她在場（拍照只在公共地點的約會中開放）。</summary>
        public static EventDefinition Ask => new EventDefinition
        {
            id = AskEventId,
            characterId = CharacterIds.Heroine,
            requiredPrivacy = PrivacyRequirement.PublicOnly,
            requiresCharacterPresent = true,
        };

        public static EventDefinition Offer => new EventDefinition
        {
            id = OfferEventId,
            characterId = CharacterIds.Heroine,
            requiredPrivacy = PrivacyRequirement.PublicOnly,
            requiresCharacterPresent = true,
        };

        // ---- 合照（第八批 collect2）----

        /// <summary>她提議「一起拍一張？」的那一小段事件。你問的時候用同一個 photo_ask 事件（Photo_Ask 選了「一起拍一張？」之後接著跑 <see cref="TogetherNode"/>）。</summary>
        public const string TogetherOfferEventId = "photo_together_offer";
        /// <summary>你問她一起拍（Dialogue/Photo/PhotoTogether.yarn）。</summary>
        public const string TogetherNode = "Photo_Together";
        /// <summary>她提議一起拍（同一個檔）。</summary>
        public const string TogetherOfferNode = "Photo_TogetherOffer";
        /// <summary>Photo_Ask 的「一起拍一張？」設的變數：對話跑完讀它，是 true 就在同一個事件裡接著跑 <see cref="TogetherNode"/>。</summary>
        public const string TogetherAskedVariable = "$photo_duo";

        public static EventDefinition TogetherOffer => new EventDefinition
        {
            id = TogetherOfferEventId,
            characterId = CharacterIds.Heroine,
            requiredPrivacy = PrivacyRequirement.PublicOnly,
            requiresCharacterPresent = true,
        };
    }

    /// <summary>
    /// 約會的拍照模式（第八批 W3-C）：約會時按 C 問她「可以拍一張嗎？」→ 她答應的話進拍照模式（她擺姿勢、你取景、按快門）→
    /// 照片存在存檔旁邊、進相簿、留下這次約會的一筆回憶。V 打開相簿。
    /// <para>
    /// <b>自己啟動</b>：遊戲開始後找到場景裡的 GameRoot，在它底下建一個「Photo」物件（<see cref="RuntimeInitializeOnLoadMethod"/>
    /// 和場景載入的通知），不用改 GameRoot。等 GameRoot 準備好（狀態、對話、地點都建好）才開始動作。
    /// </para>
    /// <para>
    /// <b>同意（R4–R11）</b>：能不能拍是她的決定，一律經過同意閘門（同意請求 <c>take_photo</c>，Content/ConsentRequests/TakePhoto.asset）：
    /// 她累、壓力大的時候說「今天不太想拍」（R6），關係還淺、信任不夠時說「還不太習慣被拍」；被拒絕有「好好接受」（R10），
    /// 同一次約會不能再問（R7）；答應的範圍是這一次約會、這個地點（R11，<see cref="PhotoPermission"/>）。
    /// 她心情好、曖昧以上、這個去處還沒拍過照時，約會的事件結束之後她會自己提議（offer，你可以婉拒、不扣分）。
    /// 拍照只在公共地點的約會中開放；私人地點按了只提示「現在不適合拍照」。不做任何「有沒有人看到」的判斷（R15）。
    /// </para>
    /// <para>
    /// <b>不是約會、對話進行中、換地點中、相簿開著</b>按了什麼都不做（對話中連提示都不出，免得蓋掉台詞）。VR 先提示「VR 的拍照還沒做好」。
    /// </para>
    /// 流程（另一位幫手）可以設定 <see cref="ActivitySpotProvider"/> 告訴這裡「現在在哪個活動點」；沒有設定時找三公尺內最近的活動點。
    /// <para>
    /// <b>合照（第八批 collect2）</b>：問她的選單多一個「一起拍一張？」（同意請求 <c>photo_together</c>，同一個事件裡接著問）；她答應之後選自拍或請人幫忙拍，
    /// 進合照（<see cref="DuoPhotoSession"/>：男主角 <see cref="ProtagonistBody"/> 擺出來、兩個人並排）。拍貼機的大頭貼也是合照（<see cref="TryTakeDuoBoothPhoto"/>）。
    /// 拒絕算同一家：她這次約會拒絕過「你拍她」或合照，兩種都不能再問（R7；拍貼機裡的拒絕也算，照同意閘門的通知記）。她提議時，這個地方還沒有合照的話一半的機會提的是一起拍。
    /// 合照不是回憶、不改任何數值。
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PhotoMode : MonoBehaviour
    {
        public enum ModeState
        {
            /// <summary>平常（可以按 C、V）。</summary>
            Idle,
            /// <summary>正在問她（或她在提議）。</summary>
            Asking,
            /// <summary>畫面淡出、準備拍照模式。</summary>
            Entering,
            /// <summary>拍照模式。</summary>
            Active,
            /// <summary>畫面淡出、回到平常。</summary>
            Exiting,
        }

        /// <summary>目前遊戲裡的拍照模式（場景裡的 GameRoot 底下那一個）；沒有遊戲時是 null。</summary>
        public static PhotoMode Current { get; private set; }

        /// <summary>
        /// 流程提供的「現在在哪個活動點」（另一位幫手接上；回傳 null 代表不在活動點）。沒有設定時用 <see cref="ActivitySpot.All"/>
        /// 找離她最近的一個（<see cref="PhotoSpec.ActivitySearchRadius"/> 公尺以內）。
        /// </summary>
        public static Func<ActivitySpot> ActivitySpotProvider;

        GameRoot _root;
        bool _ready;
        PhotoKeys _keys;
        readonly PhotoPermission _permission = new PhotoPermission();
        PhotoSession _session;
        PhotoAlbumView _album;
        ModeState _state = ModeState.Idle;
        float _fade;
        string _lastEventId;
        float _offerDueAt = -1f;
        DateSession _offerFor;
        int _albumClosedFrame = -1;
        bool _autoShot;
        int _sessions;
        DuoPhotoSession _duo;
        ProtagonistBody _body;
        DuoKind _lastDuoKind = DuoKind.Selfie;
        Signals _signals;

        /// <summary>對話裡選了哪一種合照（<c>&lt;&lt;duo_photo "selfie"&gt;&gt;</c>）；每次問她之前清掉。</summary>
        internal static string RequestedDuoKind;
        /// <summary>拍貼機這一次不拍（<c>&lt;&lt;booth_skip&gt;&gt;</c>）：通勤流程讀了就清掉。</summary>
        public static bool BoothSkipRequested;

        public ModeState State => _state;
        public PhotoSession Session => _session;
        /// <summary>合照進行中的那一次（不是合照時是 null）。</summary>
        public DuoPhotoSession Duo => _duo;
        /// <summary>男主角的身體（約會時在背景載入、合照時擺出來）。</summary>
        public ProtagonistBody Body => _body;
        public PhotoPermission Permission => _permission;
        public bool AlbumOpen => _album != null && _album.IsOpen;
        public PhotoAlbumView Album => _album;
        public bool Ready => _ready;
        /// <summary>最近一次不能拍的原因、或結束的原因（除錯、測試用）。</summary>
        public string LastMessage { get; private set; } = string.Empty;

        // ---- 自己啟動 ----

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Current = null;
            ActivitySpotProvider = null;
            s_prompt = null;
            RequestedDuoKind = null;
            BoothSkipRequested = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            // 「進 Play Mode 時重新載入程式」關掉了：先拿掉上一次留下的訂閱，再訂一次
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            AttachAll();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AttachAll();

        static void AttachAll()
        {
            foreach (GameRoot root in FindObjectsByType<GameRoot>(FindObjectsInactive.Exclude)) Attach(root);
        }

        /// <summary>在這個 GameRoot 底下建拍照模式（已經有就回傳原本的）。</summary>
        public static PhotoMode Attach(GameRoot root)
        {
            if (root == null) return null;
            PhotoMode existing = root.GetComponentInChildren<PhotoMode>(true);
            if (existing != null) return existing;
            var go = new GameObject("Photo");
            go.transform.SetParent(root.transform, false);
            PhotoMode mode = go.AddComponent<PhotoMode>();
            mode._root = root;
            return mode;
        }

        void OnEnable()
        {
            Current = this;
        }

        void OnDisable()
        {
            if (Current == this) Current = null;
        }

        void OnDestroy()
        {
            EndNow("拍照模式的物件被刪掉了");
            if (_signals != null) _signals.ConsentResolved -= OnConsentResolved;
            _signals = null;
            _keys?.Dispose();
            _keys = null;
            if (Current == this) Current = null;
        }

        /// <summary>GameRoot 準備好了（Start 跑完：狀態、對話、事件、地點、玩家都有了）才開始。</summary>
        bool TryInit()
        {
            if (_ready) return true;
            if (_root == null) _root = GetComponentInParent<GameRoot>();
            if (_root == null || _root.State == null || _root.Dialogue == null || _root.Events == null || _root.Locations == null || _root.Rig == null)
                return false;
            _keys = new PhotoKeys();
            _album = gameObject.AddComponent<PhotoAlbumView>();
            _album.Init(_root, _keys);
            _body = ProtagonistBody.Attach(_root);
            _ready = true;
            return true;
        }

        // ---- 每一幀 ----

        void Update()
        {
            if (!TryInit()) return;
            PhotoCapture.Pump();
            WatchConsent();
            DuoCollection.Tick(_root);
            switch (_state)
            {
                case ModeState.Idle:
                    UpdateIdle();
                    break;
                case ModeState.Active:
                    UpdateActive();
                    break;
                case ModeState.Entering:
                case ModeState.Exiting:
                    // 淡出淡入的途中出事了（暫停、換地點…）：直接結束
                    if ((_session != null || _duo != null) && MustLeave(out string why)) EndNow(why);
                    break;
            }
        }

        void UpdateIdle()
        {
            TrackDateEvents();
            if (AlbumOpen || _album != null && Time.frameCount == _albumClosedFrame) return;
            if (GamePause.BlocksGameplayInput) return;
            if (_keys.TakePhoto.WasPressedThisFrame())
            {
                TryStart(out _);
                return;
            }
            if (_keys.OpenAlbum.WasPressedThisFrame())
            {
                if (!OpenAlbum(null, out string why) && why == PhotoTexts.VrAlbumNotReady) _root.ShowHint(why);
                return;
            }
            UpdateOffer();
        }

        void UpdateActive()
        {
            if (_session == null && _duo == null)
            {
                _state = ModeState.Idle;
                return;
            }
            if (MustLeave(out string why))
            {
                EndNow(why);
                return;
            }
            if (_duo != null)
            {
                if (_autoShot)
                {
                    _duo.Tick(PhotoCommand.None, Time.unscaledDeltaTime);
                    return;
                }
                bool duoMouse = _root.Desktop != null && _root.Desktop.IsCursorLocked;
                PhotoCommand duoCommand = GamePause.BlocksGameplayInput ? PhotoCommand.None
                    : DesktopPhotoInput.Read(_keys, Time.unscaledDeltaTime, duoMouse, DuoPoses.HerPoseIds.Length);
                if (duoCommand.SwitchKind && !_duo.ShotPending)
                {
                    RequestSwitch();
                    return;
                }
                if (_duo.Tick(duoCommand, Time.unscaledDeltaTime)) BeginExit();
                return;
            }
            if (_autoShot)
            {
                // 拍貼機：不收輸入，但快門、她的轉身和視線照樣要跑
                _session.Tick(PhotoCommand.None, Time.unscaledDeltaTime);
                return;
            }
            bool mouse = _root.Desktop != null && _root.Desktop.IsCursorLocked;
            PhotoCommand command = GamePause.BlocksGameplayInput ? PhotoCommand.None
                : DesktopPhotoInput.Read(_keys, Time.unscaledDeltaTime, mouse, _session.Poses.Count);
            if (command.SwitchKind && !_session.ShotPending)
            {
                RequestSwitch();
                return;
            }
            if (_session.Tick(command, Time.unscaledDeltaTime)) BeginExit();
        }

        // ---- 能不能拍 ----

        /// <summary>
        /// 現在按拍照鍵會怎樣：null 代表可以（問她，或她答應過就直接進拍照模式）；不然是原因。silent 的原因不顯示（對話中、換地點中…）。
        /// </summary>
        public string WhyNot(out bool silent)
        {
            silent = true;
            if (!_ready) return "還沒準備好";
            if (_state != ModeState.Idle) return "拍照模式進行中";
            if (AlbumOpen) return "相簿開著";
            GameState state = _root.State;
            if (state.ActiveEvent != null || _root.Dialogue.IsRunning || DialogueBridge.Current != null
                || (_root.Dialogue.View != null && _root.Dialogue.View.IsActive)) return "對話進行中";
            if (_root.Locations.IsTransitioning) return "正在換地點";
            silent = false;
            if (_root.IsVr) return PhotoTexts.VrNotReady;
            LocationRoot location = LocationRoot.Current;
            if (location == null)
            {
                silent = true;
                return "沒有地點";
            }
            if (location.Definition != null && location.Definition.privacy == LocationPrivacy.Private) return PhotoTexts.PrivatePlace;
            if (state.Story.CurrentDate == null) return PhotoTexts.NotInDate;
            CharacterActor her = CharacterActor.Find(CharacterIds.Heroine);
            if (her == null || !her.isActiveAndEnabled) return PhotoTexts.HerAbsent;
            if (_root.Desktop == null)
            {
                silent = true;
                return "沒有桌面的玩家";
            }
            return null;
        }

        /// <summary>
        /// 按拍照鍵（測試也直接呼叫）：可以的話問她（她答應過這次約會、這個地點就直接進拍照模式）；她這次約會拒絕過就只提示。
        /// 開始了（問她或進拍照模式）回傳 true。
        /// </summary>
        public bool TryStart(out string why)
        {
            why = WhyNot(out bool silent);
            if (why != null)
            {
                LastMessage = why;
                if (!silent) _root.ShowHint(why);
                return false;
            }
            DateSession date = _root.State.Story.CurrentDate;
            string location = LocationRoot.Current.Id;
            if (_permission.IsGranted(date, location))
            {
                StartCoroutine(EnterRoutine(date, location, auto: false, boothCamera: null, done: null));
                return true;
            }
            if (_permission.IsTogetherGranted(date, location))
            {
                StartCoroutine(EnterDuoRoutine(date, location, _lastDuoKind, auto: false, lens: null, done: null));
                return true;
            }
            if (_permission.WasRefused(date))
            {
                why = PhotoTexts.AlreadyRefused;
                LastMessage = why;
                _root.ShowHint(why);
                return false;
            }
            _ = ConsentDialogueAsync(PhotoDialogue.Ask, PhotoDialogue.AskNode, date, location, offer: false);
            return true;
        }

        /// <summary>
        /// 問她、或她提議的那一小段對話：照 TrainChat 的做法開一個程式裡定義的事件（<see cref="GameState.BeginEvent"/>）、
        /// 跑對話（<see cref="DialogueHost.RunAsync"/>）；對話裡的 ask／offer 經過同意閘門。事件結束之前讀結果（R11：同意只在事件裡有效），
        /// 記進 <see cref="PhotoPermission"/>（這一次約會、這個地點）。她答應了就進拍照模式。
        /// </summary>
        async Task ConsentDialogueAsync(EventDefinition definition, string node, DateSession date, string location, bool offer)
        {
            _state = ModeState.Asking;
            EventSession session = null;
            bool granted = false;
            bool together = false;
            DuoKind kind = DuoKind.Selfie;
            RequestedDuoKind = null;
            SetDialogueFlag(PhotoDialogue.TogetherAskedVariable, false);
            try
            {
                session = _root.State.BeginEvent(definition, _root.Events.Today);
                CharacterActor her = CharacterActor.Find(CharacterIds.Heroine);
                await _root.Dialogue.RunAsync(session, her, node, _ => false);
                // 合照：Photo_Ask 選了「一起拍一張？」→ 同一個事件裡接著問（同意只在事件裡有效，R11）
                if (!offer && GetDialogueFlag(PhotoDialogue.TogetherAskedVariable) && !session.IsEnded)
                {
                    SetDialogueFlag(PhotoDialogue.TogetherAskedVariable, false);
                    await _root.Dialogue.RunAsync(session, her, PhotoDialogue.TogetherNode, _ => false);
                }
                if (offer) _permission.MarkOffered(date);
                ConsentResolution result = session.LastResolution;
                if (result != null && (result.RequestId == PhotoPermission.RequestId || result.RequestId == PhotoPermission.TogetherRequestId))
                {
                    // 答應：事件裡真的有這個同意才算（R4、R11）；拒絕：這次約會不能再問（R7，兩種算同一家）
                    if (!result.IsAccepted || session.HasConsent(result.RequestId)) _permission.Record(date, location, result);
                }
                // 靠著拍（photo_close）是她答應一起拍之後接著問的：這時最後一個結果是它，合照的同意已經在 OnConsentResolved 記下來了
                bool duoAsked = result != null
                    && (result.RequestId == PhotoPermission.TogetherRequestId || result.RequestId == PhotoPermission.CloseRequestId);
                if (duoAsked) together = _permission.IsTogetherGranted(date, location) && DuoSpec.TryParseKind(RequestedDuoKind, out kind);
                else granted = _permission.IsGranted(date, location);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            finally
            {
                session?.End();
                if (this != null && _state == ModeState.Asking) _state = ModeState.Idle;
            }
            RequestedDuoKind = null;
            if (this == null || (!granted && !together)) return;
            if (WhyNot(out _) == null && _root.State.Story.CurrentDate == date && LocationRoot.Current != null && LocationRoot.Current.Id == location)
            {
                if (together) StartCoroutine(EnterDuoRoutine(date, location, kind, auto: false, lens: null, done: null));
                else StartCoroutine(EnterRoutine(date, location, auto: false, boothCamera: null, done: null));
            }
        }

        /// <summary>對話的變數（Yarn 的變數儲存）：Photo_Ask 的「一起拍一張？」用。</summary>
        void SetDialogueFlag(string name, bool value)
        {
            HbVariableStorage storage = _root != null && _root.Dialogue != null ? _root.Dialogue.GetComponent<HbVariableStorage>() : null;
            if (storage != null) storage.SetValue(name, value);
        }

        bool GetDialogueFlag(string name)
        {
            HbVariableStorage storage = _root != null && _root.Dialogue != null ? _root.Dialogue.GetComponent<HbVariableStorage>() : null;
            return storage != null && storage.TryGetValue(name, out bool value) && value;
        }

        // ---- 同意閘門的通知：拍貼機（別的事件）裡的答應、拒絕也記下來 ----

        void WatchConsent()
        {
            Signals signals = _root != null && _root.State != null ? _root.State.Signals : null;
            if (signals == _signals) return;
            if (_signals != null) _signals.ConsentResolved -= OnConsentResolved;
            _signals = signals;
            if (_signals != null) _signals.ConsentResolved += OnConsentResolved;
        }

        /// <summary>
        /// 拍照的兩個同意請求，不管是在哪一段對話問的（拍貼機的活動也會問一起拍）：她拒絕了 → 這次約會兩種都不能再問（R7）；
        /// 她答應一起拍、事件裡真的有這個同意 → 這次約會、這個地點有效（R11；拍貼機倒數完拍的就是這一張）。
        /// </summary>
        void OnConsentResolved(ConsentResolution r)
        {
            if (r == null) return;
            bool close = r.RequestId == PhotoPermission.CloseRequestId;
            if (!close && r.RequestId != PhotoPermission.RequestId && r.RequestId != PhotoPermission.TogetherRequestId) return;
            GameState state = _root != null ? _root.State : null;
            DateSession date = state != null ? state.Story.CurrentDate : null;
            LocationRoot here = LocationRoot.Current;
            if (date == null || here == null) return;
            if (close)
            {
                // 靠著拍：事件裡真的有這個同意才算答應（R4、R11）；你說並排就好也記下來（這次不靠）
                if (!r.IsAccepted || (state.ActiveEvent != null && state.ActiveEvent.HasConsent(r.RequestId))) _permission.Record(date, here.Id, r);
                return;
            }
            if (r.IsRefusalByCharacter)
            {
                _permission.Record(date, here.Id, r);
                return;
            }
            if (r.IsAccepted && r.RequestId == PhotoPermission.TogetherRequestId && state.ActiveEvent != null && state.ActiveEvent.HasConsent(r.RequestId))
                _permission.Record(date, here.Id, r);
        }

        // ---- 她提議 ----

        /// <summary>約會的事件（E12、E15–E18…）剛結束：過一下子看她要不要提議拍照。</summary>
        void TrackDateEvents()
        {
            EventSession active = _root.State.ActiveEvent;
            string id = active != null ? active.EventId : null;
            if (_lastEventId != null && id == null && StoryHooks.IsDateEvent(_lastEventId))
            {
                _offerDueAt = Time.unscaledTime + PhotoSpec.OfferDelaySeconds;
                _offerFor = _root.State.Story.CurrentDate;
            }
            _lastEventId = id;
        }

        void UpdateOffer()
        {
            if (_offerDueAt < 0f || Time.unscaledTime < _offerDueAt) return;
            _offerDueAt = -1f;
            DateSession date = _offerFor;
            _offerFor = null;
            bool single = ShouldOffer(date, out _);
            bool together = ShouldOfferTogether(date, out _);
            if (!single && !together) return;
            // 這個地方還沒有合照：一半的機會她提的是「一起拍一張？」（同一份存檔、同一天、同一個地方結果一樣）
            if (together && (!single || OfferRoll(date) < DuoSpec.OfferTogetherChance))
                _ = ConsentDialogueAsync(PhotoDialogue.TogetherOffer, PhotoDialogue.TogetherOfferNode, date, LocationRoot.Current.Id, offer: true);
            else
                _ = ConsentDialogueAsync(PhotoDialogue.Offer, PhotoDialogue.OfferNode, date, LocationRoot.Current.Id, offer: true);
        }

        double OfferRoll(DateSession date)
        {
            int seed = unchecked(_root.State.Seed * 7919 + date.Day * 131 + (date.VenueId ?? string.Empty).Length * 17 + 5);
            return new System.Random(seed).NextDouble();
        }

        /// <summary>
        /// 她會不會提議「一起拍一張？」：條件和她提議拍照一樣（心情好、曖昧以上、這次約會還沒問過／提議過、同意閘門也會讓她提），
        /// 再加上：這個地方可以自拍、這個地方還沒有合照、她站著。不行時回傳原因（測試用）。
        /// </summary>
        public bool ShouldOfferTogether(DateSession date, out string why)
        {
            why = null;
            GameState state = _root != null ? _root.State : null;
            if (state == null || date == null || state.Story.CurrentDate != date) why = "不在這次約會";
            else if (WhyNot(out _) is string reason) why = reason;
            else if (E14BarShift.InProgress) why = "一日店長進行中";
            else if (_permission.IsGranted(date, LocationRoot.Current.Id) || _permission.IsTogetherGranted(date, LocationRoot.Current.Id)
                     || _permission.WasRefused(date) || _permission.WasOffered(date)) why = "這次約會已經問過";
            else
            {
                RelationshipState her = state.Relationships.Get(CharacterIds.Heroine);
                CharacterActor actor = CharacterActor.Find(CharacterIds.Heroine);
                if (her.mood != Mood.Happy) why = "她今天心情不是很好";
                else if (her.stage < RelationshipStage.Dating) why = "還不到曖昧";
                else if (!DuoSpec.Allows(date.VenueId, DuoKind.Selfie)) why = "這裡不能自拍";
                else if (DuoCollection.TookAt(state, date.VenueId)) why = "這個地方拍過合照了";
                else if (actor != null && actor.Body != null && actor.Body.IsSeated) why = "她坐著";
                else if (ProtagonistBody.LoadDefinition() == null) why = "沒有男主角的角色定義檔";
                else if (!state.ConsentRequests.TryGet(PhotoPermission.TogetherRequestId, out ConsentRequestDefinition request)) why = "內容清單沒有合照的同意請求";
                else if (!ConsentDecision.WouldOffer(request, her)) why = "她不會提議";
            }
            return why == null;
        }

        /// <summary>她現在提議一起拍（測試用：不等約會的事件結束；條件照 <see cref="ShouldOfferTogether"/>）。</summary>
        public bool TryOfferTogetherNow(out string why)
        {
            DateSession date = _root != null && _root.State != null ? _root.State.Story.CurrentDate : null;
            if (!ShouldOfferTogether(date, out why)) return false;
            _ = ConsentDialogueAsync(PhotoDialogue.TogetherOffer, PhotoDialogue.TogetherOfferNode, date, LocationRoot.Current.Id, offer: true);
            return true;
        }

        /// <summary>
        /// 她會不會提議拍照：心情好、曖昧以上、這個去處還沒拍過照、這次約會還沒問過／提議過，而且同意閘門也會讓她提（條件和她答應一樣）。
        /// 不行時回傳原因（測試用）。
        /// </summary>
        public bool ShouldOffer(DateSession date, out string why)
        {
            why = null;
            GameState state = _root != null ? _root.State : null;
            if (state == null || date == null || state.Story.CurrentDate != date) why = "不在這次約會";
            else if (WhyNot(out _) is string reason) why = reason;
            else if (E14BarShift.InProgress) why = "一日店長進行中";
            else if (_permission.IsGranted(date, LocationRoot.Current.Id) || _permission.IsTogetherGranted(date, LocationRoot.Current.Id)
                     || _permission.WasRefused(date) || _permission.WasOffered(date)) why = "這次約會已經問過";
            else
            {
                RelationshipState her = state.Relationships.Get(CharacterIds.Heroine);
                if (her.mood != Mood.Happy) why = "她今天心情不是很好";
                else if (her.stage < RelationshipStage.Dating) why = "還不到曖昧";
                else if (VenuePhotographed(state.Story, date.VenueId)) why = "這個地方拍過了";
                else if (!state.ConsentRequests.TryGet(PhotoPermission.RequestId, out ConsentRequestDefinition request)) why = "內容清單沒有拍照的同意請求";
                else if (!ConsentDecision.WouldOffer(request, her)) why = "她不會提議";
            }
            return why == null;
        }

        /// <summary>她現在提議拍照（測試用：不等約會的事件結束；條件照 <see cref="ShouldOffer"/>）。開始了回傳 true。</summary>
        public bool TryOfferNow(out string why)
        {
            DateSession date = _root != null && _root.State != null ? _root.State.Story.CurrentDate : null;
            if (!ShouldOffer(date, out why)) return false;
            _ = ConsentDialogueAsync(PhotoDialogue.Offer, PhotoDialogue.OfferNode, date, LocationRoot.Current.Id, offer: true);
            return true;
        }

        static bool VenuePhotographed(StoryState story, string venueId)
        {
            foreach (MemoryRecord m in PhotoAlbum.PhotoMemories(story))
                if (m.venue == venueId) return true;
            return false;
        }

        // ---- 進出拍照模式 ----

        IEnumerator EnterRoutine(DateSession date, string location, bool auto, Transform boothCamera, Action<bool> done)
        {
            _state = ModeState.Entering;
            _autoShot = auto;
            yield return Fade(0f, 1f);
            CharacterActor her = CharacterActor.Find(CharacterIds.Heroine);
            if (her == null || _root.State.Story.CurrentDate != date || LocationRoot.Current == null || LocationRoot.Current.Id != location
                || GamePause.IsPaused)
            {
                _state = ModeState.Idle;
                _autoShot = false;
                yield return Fade(1f, 0f);
                done?.Invoke(false);
                yield break;
            }
            bool built = false;
            try
            {
                ChooseStart(her, boothCamera, out Vector3 desiredCamera, out Vector3? standAt, out Vector3 scenery);
                _session = new PhotoSession(_root, transform, her, date, location, desiredCamera, standAt, scenery, unchecked(_root.State.Seed + 977 * ++_sessions));
                if (auto) PrepareBooth();
                built = true;
            }
            catch (Exception e)
            {
                // 建不起來（不應該發生）：還原、回到平常，不讓畫面停在黑的
                Debug.LogException(e);
                EndSession();
            }
            if (!built)
            {
                _state = ModeState.Idle;
                _autoShot = false;
                _fade = 0f;
                done?.Invoke(false);
                yield break;
            }
            yield return null;
            _state = ModeState.Active;
            yield return Fade(1f, 0f);
            if (!auto) yield break;

            // 拍貼機：她擺好、停一下、自己拍一張、存好再回去
            float until = Time.unscaledTime + 0.9f;
            while (Time.unscaledTime < until && _session != null) yield return null;
            bool ok = _session != null && _session.TryShoot(out _);
            int guard = 0;
            while (ok && _session != null && _session.ShotPending && guard++ < 120) yield return null;
            until = Time.unscaledTime + 0.8f;
            while (Time.unscaledTime < until && _session != null) yield return null;
            if (_session != null) BeginExit();
            done?.Invoke(ok);
        }

        /// <summary>
        /// 進合照：淡出 → 男主角還沒載好就等（畫面黑著，最多 <see cref="DuoSpec.BodyLoadWaitSeconds"/> 秒）→ 他先擺到她旁邊、等兩幀（姿勢、骨頭更新）→
        /// 建 <see cref="DuoPhotoSession"/>（找站位、量骨頭、算鏡頭）→ 淡入。大頭貼（auto）：擺好、停一下、自己拍一張、存好再回去。
        /// 她坐著、約會結束了、換地點了、等不到男主角：不拍，回到平常。
        /// </summary>
        IEnumerator EnterDuoRoutine(DateSession date, string location, DuoKind kind, bool auto, Transform lens, Action<bool> done)
        {
            _state = ModeState.Entering;
            _autoShot = auto;
            yield return Fade(0f, 1f);
            CharacterActor her = CharacterActor.Find(CharacterIds.Heroine);
            bool seated = her != null && her.Body != null && her.Body.IsSeated;
            if (her == null || seated || _root.State.Story.CurrentDate != date || LocationRoot.Current == null || LocationRoot.Current.Id != location
                || GamePause.IsPaused || _body == null)
            {
                LastMessage = seated ? PhotoTexts.DuoSheIsSeated : "不能拍合照";
                if (seated) _root.ShowHint(PhotoTexts.DuoSheIsSeated);
                yield return CancelEnter(done);
                yield break;
            }
            if (!_body.IsLoaded) yield return _body.WaitLoaded(DuoSpec.BodyLoadWaitSeconds);
            if (!_body.IsLoaded || _root.State.Story.CurrentDate != date || LocationRoot.Current == null || LocationRoot.Current.Id != location || GamePause.IsPaused)
            {
                LastMessage = _body.IsLoaded ? "等男主角的時候換了地方" : "男主角的模型沒有準備好：" + _body.LastMessage;
                Debug.LogWarning("[合照] " + LastMessage);
                yield return CancelEnter(done);
                yield break;
            }
            // 他先站到她旁邊（畫面黑著），讓姿勢、骨頭更新兩幀再量
            Vector3 toYou = _root.Rig != null && _root.Rig.Camera != null ? _root.Rig.Camera.transform.position - her.transform.position : her.transform.forward;
            toYou.y = 0f;
            Vector3 facing = toYou.sqrMagnitude > 1e-4f ? toYou.normalized : her.transform.forward;
            _body.Show(her.transform.position + Vector3.Cross(Vector3.up, facing) * DuoSpec.MeasureDistance, facing);
            yield return null;
            yield return null;
            bool built = false;
            try
            {
                Vector3? lensPosition = lens != null ? lens.position : (Vector3?)null;
                _duo = new DuoPhotoSession(_root, transform, her, _body, date, location, kind, lensPosition, null, unchecked(_root.State.Seed + 977 * ++_sessions),
                    closeAgreed: _permission.IsCloseGranted(date, location));
                if (auto) _duo.PrepareBooth(unchecked(_root.State.Seed * 31 + _root.State.Clock.Day + _sessions));
                built = true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EndSession();
            }
            if (!built)
            {
                _state = ModeState.Idle;
                _autoShot = false;
                _fade = 0f;
                done?.Invoke(false);
                yield break;
            }
            if (kind != DuoKind.Booth) _lastDuoKind = kind;
            yield return null;
            _state = ModeState.Active;
            yield return Fade(1f, 0f);
            if (!auto) yield break;

            // 大頭貼：擺好、停一下、自己拍一張、存好再回去
            float until = Time.unscaledTime + 0.9f;
            while (Time.unscaledTime < until && _duo != null) yield return null;
            bool ok = _duo != null && _duo.TryShoot(out _);
            int guard = 0;
            while (ok && _duo != null && _duo.ShotPending && guard++ < 120) yield return null;
            until = Time.unscaledTime + 0.8f;
            while (Time.unscaledTime < until && _duo != null) yield return null;
            if (_duo != null) BeginExit();
            done?.Invoke(ok);
        }

        IEnumerator CancelEnter(Action<bool> done)
        {
            _state = ModeState.Idle;
            _autoShot = false;
            if (_body != null && !(_duo != null)) _body.Hide();
            yield return Fade(1f, 0f);
            done?.Invoke(false);
        }

        /// <summary>
        /// 她答應過合照（這次約會、這個地點）時直接進合照的某一種（工具、測試用；玩家是按 C）。沒有答應過、不能拍時回傳 false。
        /// lens：大頭貼的機台鏡頭（null 找 photo_booth 活動點的）。
        /// </summary>
        public bool TryStartDuo(DuoKind kind, out string why, Transform lens = null)
        {
            why = WhyNot(out _);
            if (why != null) return false;
            DateSession date = _root.State.Story.CurrentDate;
            string location = LocationRoot.Current.Id;
            if (!_permission.IsTogetherGranted(date, location))
            {
                why = "她還沒答應一起拍";
                return false;
            }
            if (kind == DuoKind.Booth && lens == null)
            {
                ActivitySpot booth = ActivitySpot.Find(LocationRoot.Current.transform, "photo_booth");
                lens = booth != null ? booth.PhotoCamera : null;
            }
            StartCoroutine(EnterDuoRoutine(date, location, kind, auto: false, lens: lens, done: null));
            return true;
        }

        void PrepareBooth()
        {
            var random = new System.Random(unchecked(_root.State.Seed * 31 + _root.State.Clock.Day + _sessions));
            PhotoPoseId pose = PhotoPoses.BoothPoses[random.Next(PhotoPoses.BoothPoses.Length)];
            PhotoExpressionId expression = PhotoPoses.BoothExpressions[random.Next(PhotoPoses.BoothExpressions.Length)];
            if (!_session.SetPose(pose, instant: true)) _session.SetPose(PhotoPoseId.SitPeace, instant: true);
            _session.SetExpression(expression, instant: true);
        }

        /// <summary>
        /// 鏡頭從哪裡開始、她站哪裡、她看的風景：在活動點上（流程告訴我，或三公尺內最近的）就用那個活動點建議的拍照位置、
        /// 她站到活動點的位置（你離那裡夠遠的話）、風景是兩個人一起看的東西；不然鏡頭從你的眼睛開始，她在原地。
        /// </summary>
        void ChooseStart(CharacterActor her, Transform boothCamera, out Vector3 desiredCamera, out Vector3? standAt, out Vector3 scenery)
        {
            standAt = null;
            Camera eye = _root.Rig != null ? _root.Rig.Camera : null;
            desiredCamera = her.transform.position + her.transform.forward * PhotoSpec.DefaultDistance + Vector3.up * PhotoSpec.DefaultHeight;
            if (eye != null)
            {
                // 從你站的方向開始，距離收在好構圖的範圍（你站得很遠時她在畫面裡太小；太近、在她背後也沒關係，鏡頭的限制會往外找合格的位置）
                Vector3 flat = eye.transform.position - her.transform.position;
                float height = eye.transform.position.y;
                flat.y = 0f;
                if (flat.sqrMagnitude > 1e-4f)
                    desiredCamera = her.transform.position + flat.normalized * Mathf.Clamp(flat.magnitude, PhotoSpec.MinStartDistance, PhotoSpec.MaxStartDistance)
                        + Vector3.up * (height - her.transform.position.y);
            }
            Vector3 herForward = her.transform.forward;
            scenery = her.transform.position + Quaternion.AngleAxis(35f, Vector3.up) * herForward * 4f + Vector3.up * 1.7f;
            if (boothCamera != null)
            {
                desiredCamera = boothCamera.position;
                return;
            }
            ActivitySpot spot = FindActivitySpot(her);
            if (spot == null) return;
            if (spot.PhotoCamera != null) desiredCamera = spot.PhotoCamera.position;
            if (spot.LookTarget != null) scenery = spot.LookTarget.position;
            bool seatedActivity = !string.IsNullOrEmpty(spot.HeroineSeatName);
            if (!seatedActivity && spot.HeroineStand != null && her.Body != null && !her.Body.IsSeated)
            {
                Vector3 stand = spot.HeroineStand.position;
                Transform body = _root.Rig != null ? _root.Rig.Body : null;
                bool clear = body == null || new Vector2(body.position.x - stand.x, body.position.z - stand.z).magnitude >= PhotoSpec.PlayerClearanceForSpot;
                if (clear) standAt = new Vector3(stand.x, her.transform.position.y, stand.z);
            }
        }

        /// <summary>現在的活動點：流程提供的那一個；沒有的話，離她最近、三公尺以內的那一個。</summary>
        public ActivitySpot FindActivitySpot(CharacterActor her)
        {
            ActivitySpot provided = ActivitySpotProvider?.Invoke();
            if (provided != null) return provided;
            LocationRoot location = LocationRoot.Current;
            if (location == null || her == null) return null;
            ActivitySpot best = null;
            float bestDistance = PhotoSpec.ActivitySearchRadius;
            foreach (ActivitySpot spot in ActivitySpot.All(location.transform))
            {
                if (spot == null || spot.HeroineStand == null) continue;
                Vector3 d = spot.HeroineStand.position - her.transform.position;
                d.y = 0f;
                if (d.magnitude <= bestDistance)
                {
                    bestDistance = d.magnitude;
                    best = spot;
                }
            }
            return best;
        }

        void BeginExit()
        {
            if (_state != ModeState.Active) return;
            StartCoroutine(ExitRoutine());
        }

        IEnumerator ExitRoutine()
        {
            _state = ModeState.Exiting;
            yield return Fade(0f, 1f);
            EndSession();
            _state = ModeState.Idle;
            _autoShot = false;
            yield return Fade(1f, 0f);
            if (_switchTo.HasValue)
            {
                bool toDuo = _switchTo.Value;
                _switchTo = null;
                StartOtherKind(toDuo);
            }
        }

        /// <summary>按了 U 之後要換成哪一種（true：一起拍；false：你拍她）；沒有是 null。</summary>
        bool? _switchTo;

        /// <summary>
        /// 拍照模式裡換成另一種（U；測試也直接呼叫）：離開這一次（淡出），再照同意的規則開始另一種——她答應過那一種（這次約會、這個地點）就直接進去；
        /// 還沒問過就問她（換成一起拍：直接問「一起拍一張？」；換成你拍她：問她的選單）；她這次約會拒絕過就只提示（R7）。
        /// 大頭貼（機台自己拍）不能換。回傳有沒有開始換。
        /// </summary>
        public bool RequestSwitch()
        {
            if (_state != ModeState.Active || _autoShot || (_session == null && _duo == null)) return false;
            _switchTo = _duo == null;
            BeginExit();
            return true;
        }

        void StartOtherKind(bool toDuo)
        {
            string why = WhyNot(out bool silent);
            if (why != null)
            {
                LastMessage = why;
                if (!silent) _root.ShowHint(why);
                return;
            }
            DateSession date = _root.State.Story.CurrentDate;
            string location = LocationRoot.Current.Id;
            if (toDuo && !DuoSpec.Allows(date.VenueId, DuoKind.Selfie) && !DuoSpec.Allows(date.VenueId, DuoKind.Helper))
            {
                LastMessage = PhotoTexts.DuoNotHere;
                _root.ShowHint(PhotoTexts.DuoNotHere);
                return;
            }
            if (toDuo && _permission.IsTogetherGranted(date, location))
            {
                StartCoroutine(EnterDuoRoutine(date, location, _lastDuoKind, auto: false, lens: null, done: null));
                return;
            }
            if (!toDuo && _permission.IsGranted(date, location))
            {
                StartCoroutine(EnterRoutine(date, location, auto: false, boothCamera: null, done: null));
                return;
            }
            if (_permission.WasRefused(date))
            {
                LastMessage = PhotoTexts.AlreadyRefused;
                _root.ShowHint(PhotoTexts.AlreadyRefused);
                return;
            }
            _ = ConsentDialogueAsync(PhotoDialogue.Ask, toDuo ? PhotoDialogue.TogetherNode : PhotoDialogue.AskNode, date, location, offer: false);
        }

        IEnumerator Fade(float from, float to)
        {
            for (float t = 0f; t < PhotoSpec.FadeSeconds; t += Time.unscaledDeltaTime)
            {
                _fade = Mathf.Lerp(from, to, t / PhotoSpec.FadeSeconds);
                yield return null;
            }
            _fade = to;
        }

        /// <summary>拍照模式要馬上結束的情況：暫停選單、換地點、她不在了、約會結束、玩家換了（桌面／VR）、別的對話或事件開始了。</summary>
        bool MustLeave(out string why)
        {
            why = null;
            if (_session == null && _duo == null) return false;
            string locationId = _session != null ? _session.LocationId : _duo.LocationId;
            DateSession sessionDate = _session != null ? _session.Date : _duo.Date;
            bool alive = _session != null ? _session.Subject.Alive : _duo.Her.Alive;
            if (GamePause.IsPaused) why = "暫停選單打開了";
            else if (_root == null || _root.Rig == null || _root.Rig.Camera == null || _root.IsVr) why = "玩家換了";
            else if (LocationRoot.Current == null || LocationRoot.Current.Id != locationId || _root.Locations.IsTransitioning) why = "換地點了";
            else if (!alive) why = "她不在了";
            else if (_root.State.Story.CurrentDate != sessionDate) why = "約會結束了";
            else if (_root.State.ActiveEvent != null || DialogueBridge.Current != null) why = "有別的事件開始了";
            return why != null;
        }

        /// <summary>馬上結束（不淡出）：還原你的鏡頭、平常的操作、她。</summary>
        public void EndNow(string why)
        {
            _switchTo = null;
            if (_session == null && _duo == null && _state == ModeState.Idle) return;
            StopAllCoroutines();
            EndSession();
            _state = ModeState.Idle;
            _autoShot = false;
            _fade = 0f;
            if (!string.IsNullOrEmpty(why)) LastMessage = why;
        }

        void EndSession()
        {
            if (_duo != null)
            {
                DuoPhotoSession duo = _duo;
                _duo = null;
                duo.Dispose();
            }
            else if (_body != null && _body.IsShown) _body.Hide();
            if (_session == null) return;
            PhotoSession session = _session;
            _session = null;
            session.Dispose();
        }

        // ---- 相簿 ----

        /// <summary>打開全螢幕的相簿（跳到這一組；null 從最新的開始）。不行時回傳 false 和原因。</summary>
        public bool OpenAlbum(string memoryId, out string why)
        {
            why = null;
            if (!_ready) why = "還沒準備好";
            else if (_root.IsVr) why = PhotoTexts.VrAlbumNotReady;
            else if (_state != ModeState.Idle) why = "拍照模式進行中";
            else if (_root.State.ActiveEvent != null || _root.Dialogue.IsRunning || (_root.Dialogue.View != null && _root.Dialogue.View.IsActive)) why = "對話進行中";
            else if (GamePause.BlocksGameplayInput) why = "暫停中";
            else if (_root.Locations.IsTransitioning) why = "正在換地點";
            if (why != null) return false;
            _album.Open(memoryId);
            return true;
        }

        /// <summary>相簿關上的那一幀（同一個 V 不會又把它打開）。</summary>
        internal void NoteAlbumClosed() => _albumClosedFrame = Time.frameCount;

        // ---- 拍貼機（第二優先）----

        /// <summary>
        /// 拍貼機的「自動拍一張」（電玩場所的活動 <c>photo_booth</c>，流程在那個活動結束時呼叫）：固定的機位（cameraPose；null 時用
        /// <c>photo_booth</c> 活動點建議的拍照位置）、她擺一個隨機的可愛姿勢和表情、自己按快門、存檔、歸進這次約會的那一筆照片回憶。
        /// 鏡頭的位置照樣受 R16、R13 的限制（太近會往後退）。不用再問一次：拍貼本身就是兩個人在這個活動裡一起選的（活動的對話負責她的意願）。
        /// 不能拍時回傳 false 和原因；done 在存好（或失敗）之後呼叫。
        /// </summary>
        public bool TryTakeBoothPhoto(Transform cameraPose, Action<bool> done, out string why)
        {
            why = WhyNot(out _);
            if (why != null) return false;
            DateSession date = _root.State.Story.CurrentDate;
            string location = LocationRoot.Current.Id;
            if (cameraPose == null)
            {
                ActivitySpot booth = ActivitySpot.Find(LocationRoot.Current.transform, "photo_booth");
                cameraPose = booth != null ? booth.PhotoCamera : null;
            }
            StartCoroutine(EnterRoutine(date, location, auto: true, boothCamera: cameraPose, done: done));
            return true;
        }

        /// <summary>
        /// 拍貼機的大頭貼（合照；電玩場所的活動 <c>photo_booth</c>，流程在第一段對話說完、她答應一起進去拍之後呼叫）：
        /// 機台的鏡頭（lens；null 時用 <c>photo_booth</c> 活動點建議的拍照位置）、兩個人並排、從四種組合裡挑一種、自己按快門、
        /// 照舊存進這次約會的照片回憶，合照的紀錄記 booth。她沒有答應一起拍（這次約會、這個地點）時不拍。done 在存好（或失敗）之後呼叫。
        /// </summary>
        public bool TryTakeDuoBoothPhoto(Transform lens, Action<bool> done, out string why)
        {
            why = WhyNot(out _);
            if (why != null) return false;
            DateSession date = _root.State.Story.CurrentDate;
            string location = LocationRoot.Current.Id;
            if (!_permission.IsTogetherGranted(date, location))
            {
                why = "她沒有答應一起進去拍";
                return false;
            }
            if (lens == null)
            {
                ActivitySpot booth = ActivitySpot.Find(LocationRoot.Current.transform, "photo_booth");
                lens = booth != null ? booth.PhotoCamera : null;
            }
            StartCoroutine(EnterDuoRoutine(date, location, DuoKind.Booth, auto: true, lens: lens, done: done));
            return true;
        }

        /// <summary>這次約會、這個地點她答應過一起拍（拍貼機用）。</summary>
        public bool TogetherGrantedHere()
        {
            if (!_ready || _root.State.Story.CurrentDate == null || LocationRoot.Current == null) return false;
            return _permission.IsTogetherGranted(_root.State.Story.CurrentDate, LocationRoot.Current.Id);
        }

        // ---- 畫面 ----

        void OnGUI()
        {
            if (!_ready) return;
            Vector2 screen = UiScale.Apply();
            GUI.depth = -50;
            if ((_session != null || _duo != null) && (_state == ModeState.Active || _state == ModeState.Exiting || (_state == ModeState.Entering && _fade >= 0.999f)))
            {
                if (!GamePause.IsPaused)
                {
                    if (_duo != null) _duo.Draw(screen);
                    else _session.Draw(screen);
                }
            }
            else if (_state == ModeState.Idle && ShowPrompt())
            {
                EnsurePromptStyle();
                GUI.Label(new Rect(screen.x - 320f, screen.y - 46f, 300f, 30f), PhotoTexts.KeyPrompt, s_prompt);
            }
            if (_fade > 0f) PhotoOverlay.Fill(new Rect(0f, 0f, screen.x, screen.y), new Color(0f, 0f, 0f, _fade));
        }

        static GUIStyle s_prompt;

        static void EnsurePromptStyle()
        {
            if (s_prompt != null) return;
            s_prompt = new GUIStyle(GUI.skin.label) { fontSize = 17, alignment = TextAnchor.MiddleRight };
            s_prompt.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
        }

        /// <summary>畫面右下角的「[C] 拍照　[V] 相簿」：約會中、她在、公共地點、沒有對話、游標鎖著（在玩）的時候。</summary>
        bool ShowPrompt()
        {
            if (GamePause.BlocksGameplayInput || AlbumOpen || _root.IsVr) return false;
            if (_root.Desktop == null || !_root.Desktop.IsCursorLocked || _root.Desktop.InDialogue) return false;
            return WhyNot(out _) == null;
        }
    }
}
