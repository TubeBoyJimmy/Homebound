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

        public ModeState State => _state;
        public PhotoSession Session => _session;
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
            _ready = true;
            return true;
        }

        // ---- 每一幀 ----

        void Update()
        {
            if (!TryInit()) return;
            PhotoCapture.Pump();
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
                    if (_session != null && MustLeave(out string why)) EndNow(why);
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
            if (_session == null)
            {
                _state = ModeState.Idle;
                return;
            }
            if (MustLeave(out string why))
            {
                EndNow(why);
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
            try
            {
                session = _root.State.BeginEvent(definition, _root.Events.Today);
                CharacterActor her = CharacterActor.Find(CharacterIds.Heroine);
                await _root.Dialogue.RunAsync(session, her, node, _ => false);
                if (offer) _permission.MarkOffered(date);
                ConsentResolution result = session.LastResolution;
                if (result != null && result.RequestId == PhotoPermission.RequestId)
                {
                    // 答應：事件裡真的有這個同意才算（R4、R11）；拒絕：這次約會不能再問（R7）
                    if (!result.IsAccepted || session.HasConsent(PhotoPermission.RequestId)) _permission.Record(date, location, result);
                }
                granted = _permission.IsGranted(date, location);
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
            if (this == null || !granted) return;
            if (WhyNot(out _) == null && _root.State.Story.CurrentDate == date && LocationRoot.Current != null && LocationRoot.Current.Id == location)
                StartCoroutine(EnterRoutine(date, location, auto: false, boothCamera: null, done: null));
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
            if (!ShouldOffer(date, out _)) return;
            _ = ConsentDialogueAsync(PhotoDialogue.Offer, PhotoDialogue.OfferNode, date, LocationRoot.Current.Id, offer: true);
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
            else if (_permission.IsGranted(date, LocationRoot.Current.Id) || _permission.WasRefused(date) || _permission.WasOffered(date)) why = "這次約會已經問過";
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
            if (_session == null) return false;
            if (GamePause.IsPaused) why = "暫停選單打開了";
            else if (_root == null || _root.Rig == null || _root.Rig.Camera == null || _root.IsVr) why = "玩家換了";
            else if (LocationRoot.Current == null || LocationRoot.Current.Id != _session.LocationId || _root.Locations.IsTransitioning) why = "換地點了";
            else if (!_session.Subject.Alive) why = "她不在了";
            else if (_root.State.Story.CurrentDate != _session.Date) why = "約會結束了";
            else if (_root.State.ActiveEvent != null || DialogueBridge.Current != null) why = "有別的事件開始了";
            return why != null;
        }

        /// <summary>馬上結束（不淡出）：還原你的鏡頭、平常的操作、她。</summary>
        public void EndNow(string why)
        {
            if (_session == null && _state == ModeState.Idle) return;
            StopAllCoroutines();
            EndSession();
            _state = ModeState.Idle;
            _autoShot = false;
            _fade = 0f;
            if (!string.IsNullOrEmpty(why)) LastMessage = why;
        }

        void EndSession()
        {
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

        // ---- 畫面 ----

        void OnGUI()
        {
            if (!_ready) return;
            Vector2 screen = UiScale.Apply();
            GUI.depth = -50;
            if (_session != null && (_state == ModeState.Active || _state == ModeState.Exiting || (_state == ModeState.Entering && _fade >= 0.999f)))
            {
                if (!GamePause.IsPaused) _session.Draw(screen);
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
