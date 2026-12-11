using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Homebound.Core;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Protagonist;

namespace Homebound.Runtime.Photo
{
    /// <summary>
    /// 一次合照（第八批 collect2；設計第 6 節）：從她答應、畫面淡出開始，到你離開為止。和「你拍她」（<see cref="PhotoSession"/>）一樣：
    /// 拍照的鏡頭算到 16:9 的貼圖、你原本的鏡頭先停下來、平常的操作停住（R13：個人空間看的是你的頭和手，不看男主角的模型）、
    /// 結束時全部還原（她的位置、面向、姿勢、表情、視線；男主角收回去）。
    /// <list type="bullet">
    /// <item>站位和鏡頭：<see cref="DuoFraming"/>（照兩個人量到的骨頭和肩寬）。她站在原地；他站在她旁邊（右手邊，擋住就換左手邊），
    /// 面向的方向從「你剛才站的那一邊」開始，擋住（牆、家具、別人、可走的範圍外）就轉著找。</item>
    /// <item>你可以調：自拍是左右、上下、手再伸遠一點；請人拍是遠近、左右；大頭貼是機台，不能調。每一次調整照樣檢查規則，不合格就停在原本的構圖。</item>
    /// <item>她：站姿表的五種（舉起來的是外側那隻手）、四種表情、看鏡頭（請人拍時可以看對方）；你：自拍時外側的手拿手機、另一隻手自然或比 YA。</item>
    /// <item>存：<c>Photos/duo_d天_去處_序號.png</c>，一次約會最多 6 張；不是回憶、不改任何數值（<see cref="DuoCollection"/> 記合照的紀錄、收藏）。
    /// 大頭貼照舊存進這次約會的照片回憶（拍貼機原本就是這樣，那一筆回憶不是因為合照才多的）。</item>
    /// </list>
    /// </summary>
    public sealed class DuoPhotoSession : IDisposable, IPhotoView
    {
        readonly GameRoot _root;
        readonly DateSession _date;
        readonly string _locationId;
        readonly string _venue;
        readonly DuoKind _kind;
        readonly Camera _mainCamera;
        readonly bool _mainCameraWasEnabled;
        readonly GameObject _cameraObject;
        readonly Camera _camera;
        readonly GameObject _screenObject;
        readonly PhotoCapture _capture;
        readonly PhotoSubject _her;
        readonly PhotoSubject _him;
        readonly ProtagonistBody _body;
        readonly PhotoSpace _space;
        readonly PhotoInputHold _input;
        readonly System.Random _random;
        readonly DuoStance _stance;
        readonly DuoBody _herBody;
        readonly DuoBody _hisBody;
        /// <summary>她站的地方（她不動；他站在她旁邊）。</summary>
        readonly Vector3 _center;
        readonly Vector3 _forward;
        readonly int _side;
        readonly Vector3? _fixedCamera;
        DuoAdjust _adjust;
        DuoShot _shot;
        int _herPose;
        DuoHisPose _hisPose = DuoHisPose.Natural;
        int _expression;
        bool _lookAtEachOther;
        int _lastRenderedFrame = -1;
        bool _disposed;

        bool _shotPending;
        float _shotRequestedAt;
        float _flashUntil = -1f;
        float _previewShownAt = -1f;
        string _savedNote = string.Empty;
        string _line = string.Empty;
        float _lineAt = -100f;
        string _notice = string.Empty;
        float _noticeAt = -100f;
        string _lastShutterLine;

        /// <summary>
        /// 建一次合照（畫面黑著的時候）：男主角要已經載好（<see cref="ProtagonistBody.IsLoaded"/>）、她要站著。
        /// fixedCamera：大頭貼是機台的鏡頭位置；booth：大頭貼（不能調、自己拍）。
        /// </summary>
        public DuoPhotoSession(GameRoot root, Transform parent, CharacterActor heroine, ProtagonistBody body, DateSession date, string locationId,
            DuoKind kind, Vector3? fixedCamera, Vector3? preferredForward, int seed, bool closeAgreed = false)
        {
            _root = root;
            _date = date;
            _locationId = locationId ?? string.Empty;
            _venue = date != null ? date.VenueId : _locationId;
            _kind = kind;
            _body = body;
            _random = new System.Random(seed);
            _fixedCamera = fixedCamera;
            _mainCamera = root != null && root.Rig != null ? root.Rig.Camera : null;
            RelationshipState her = root != null && root.State != null ? root.State.Relationships.Get(CharacterIds.Heroine) : null;
            // closeAgreed：這次約會、這個地點有「靠著拍」的同意（只能來自同意閘門：PhotoPermission.IsCloseGranted）
            _stance = her != null ? DuoStances.For(her.stage, her.mood, closeAgreed) : DuoStances.Side;

            _her = new PhotoSubject(heroine);
            _herBody = DuoBodies.Measure(heroine, male: false);
            float floorY = heroine.transform.position.y;
            _space = new PhotoSpace(heroine, floorY);

            // 他先擺到她旁邊（量骨頭要他站著），找好位置再放到最後的地方
            Vector3 eye = _mainCamera != null ? _mainCamera.transform.position : heroine.transform.position + heroine.transform.forward;
            Vector3 toYou = eye - heroine.transform.position;
            toYou.y = 0f;
            Vector3 startForward = preferredForward ?? (toYou.sqrMagnitude > 1e-4f ? toYou.normalized : heroine.transform.forward);
            body.Show(heroine.transform.position + Vector3.Cross(Vector3.up, startForward) * DuoSpec.MeasureDistance, startForward);
            _hisBody = DuoBodies.Measure(body.Actor, male: true);

            FindPlacement(heroine, startForward, out _center, out _forward, out _side);
            _shot = DuoFraming.Solve(kind, _herBody, _hisBody, _center, _forward, _side, _stance, _adjust, _fixedCamera);
            body.Show(_shot.HisPosition, _forward);
            _him = new PhotoSubject(body.Actor);

            _capture = new PhotoCapture();
            _cameraObject = new GameObject("拍照：合照的鏡頭");
            _cameraObject.transform.SetParent(parent, false);
            _camera = _cameraObject.AddComponent<Camera>();
            PhotoSession.ConfigureCamera(_camera, _mainCamera, root);
            _camera.targetTexture = _capture.Target;
            ApplyShot();

            _screenObject = PhotoSession.CreateScreenCamera(parent);
            if (_mainCamera != null)
            {
                _mainCameraWasEnabled = _mainCamera.enabled;
                _mainCamera.enabled = false;
            }
            _input = new PhotoInputHold(root, parent);
            RenderPipelineManager.endCameraRendering += OnEndCameraRendering;

            _expression = 0;
            ApplyPoses(instant: true);
            SetExpressions(instant: true);
            ApplyGaze();
            if (_her.Poser != null) _her.Poser.SnapIn();
            if (_him.Poser != null) _him.Poser.SnapIn();
            TickSubjects(0f);
        }

        // ---- 給畫面、測試看 ----

        public Camera Camera => _camera;
        public PhotoCapture Capture => _capture;
        public DuoKind Kind => _kind;
        public DuoShot Shot => _shot;
        public DuoStance Stance => _stance;
        public DuoBody HerBody => _herBody;
        public DuoBody HisBody => _hisBody;
        public DuoAdjust Adjust => _adjust;
        public PhotoSubject Her => _her;
        public PhotoSubject Him => _him;
        public DateSession Date => _date;
        public string LocationId => _locationId;
        public bool ShotPending => _shotPending;
        public bool ShowGrid { get; private set; } = true;
        public PhotoPoseId HerPose => DuoPoses.HerPoseIds[_herPose];
        public DuoHisPose HisPose => _hisPose;
        public bool LookingAtEachOther => _lookAtEachOther;
        /// <summary>這張照片存在哪一組（大頭貼：這次約會的照片回憶；其他：這次約會的合照）。</summary>
        public string Group => DuoCollection.GroupFor(_kind, _date != null ? _date.Day : 0, _venue);
        /// <summary>這次約會已經拍了幾張合照（含正在背景寫的；大頭貼另外算）。</summary>
        public int PhotoCount => PhotoStore.CountFor(Group);
        public string CurrentLine => Time.unscaledTime - _lineAt < PhotoSpec.LineSeconds ? _line : string.Empty;
        public string Notice => Time.unscaledTime - _noticeAt < 1.6f ? _notice : string.Empty;
        /// <summary>現在這個構圖的檢查結果（每一條規則量到的數字）。</summary>
        public DuoCheck Check() => DuoFraming.Check(_shot, _herBody, _hisBody, _stance);
        /// <summary>她身體表面（伸出去的手也算，照她真的骨頭量）到鏡頭的距離。</summary>
        public float HerSurfaceDistance => _space.BodySurfaceDistance(_camera.transform.position);

        string IPhotoView.Title => _kind == DuoKind.Selfie ? PhotoTexts.DuoSelfieTitle : _kind == DuoKind.Booth ? PhotoTexts.DuoBoothTitle : PhotoTexts.DuoHelperTitle;
        string IPhotoView.Info
        {
            get
            {
                string pose = PhotoPoses.Get(HerPose).Name;
                string expression = PhotoPoses.Expressions[_expression].Name;
                string you = PhotoTexts.DuoHisPoseName(_hisPose, _kind == DuoKind.Selfie);
                string look = _lookAtEachOther ? PhotoTexts.DuoLookEachOther : PhotoTexts.LookCamera;
                return string.Format(PhotoTexts.DuoInfo, pose, expression, you, look);
            }
        }
        string IPhotoView.CounterText => _kind == DuoKind.Booth ? string.Empty : string.Format(PhotoTexts.Counter, PhotoCount, DuoSpec.MaxPhotosPerDate);
        string IPhotoView.Controls => _kind == DuoKind.Booth ? PhotoTexts.DuoBoothControls
            : (_kind == DuoKind.Selfie ? PhotoTexts.DuoSelfieControls : PhotoTexts.DuoHelperControls) + "\n" + string.Format(PhotoTexts.DuoControls2, DuoPoses.HerPoseIds.Length);

        // ---- 站位：從你剛才站的那一邊開始找，擋住就轉 ----

        static readonly float[] Turns = { 0f, 30f, -30f, 60f, -60f, 90f, -90f, 120f, -120f, 150f, -150f, 180f };

        void FindPlacement(CharacterActor heroine, Vector3 startForward, out Vector3 center, out Vector3 forward, out int side)
        {
            Vector3 her = heroine.transform.position;
            // 大頭貼：面向機台的鏡頭，他站在她靠拍照空間中間的那一邊（另一邊是機台的側牆）
            if (_kind == DuoKind.Booth && _fixedCamera.HasValue)
            {
                Vector3 toLens = _fixedCamera.Value - her;
                toLens.y = 0f;
                forward = toLens.sqrMagnitude > 1e-4f ? toLens.normalized : startForward;
                Vector3 right = Vector3.Cross(Vector3.up, forward);
                // 機台的鏡頭在拍照空間的正中間：他站在她靠中間的那一邊（活動點把你排在那一邊；另一邊是機台的側牆）
                Vector3 toLensSide = _fixedCamera.Value - her;
                side = Vector3.Dot(toLensSide, right) >= 0f ? 1 : -1;
                center = her;
                return;
            }
            DuoShot best = default;
            bool found = false;
            Vector3 firstCenter = her, firstForward = startForward;
            int firstSide = 1;
            bool haveFirst = false;
            foreach (float turn in Turns)
            {
                Vector3 f = Quaternion.AngleAxis(turn, Vector3.up) * startForward;
                f.y = 0f;
                f.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, f);
                foreach (int s in new[] { 1, -1 })
                {
                    DuoShot shot = DuoFraming.Solve(_kind, _herBody, _hisBody, her, f, s, _stance, default, _fixedCamera);
                    if (!StandFree(shot.HisPosition, heroine)) continue;
                    if (!haveFirst)
                    {
                        haveFirst = true;
                        firstCenter = her;
                        firstForward = f;
                        firstSide = s;
                    }
                    if (!WorldAllows(shot, heroine, out _)) continue;
                    best = shot;
                    found = true;
                    break;
                }
                if (found) break;
            }
            if (found)
            {
                center = best.HerPosition;
                forward = best.Forward;
                side = best.Side;
                return;
            }
            // 都不行（很擠的地方）：至少他站的地方是空的；鏡頭照算出來的（規則本身一定守住）
            Debug.Log("[合照] 這裡四周都有東西擋著：用他站得下的第一個方向");
            center = haveFirst ? firstCenter : her;
            forward = firstForward;
            side = firstSide;
        }

        /// <summary>他站的地方是空的：沒有牆、家具（腳踝以上）、別人，而且在可以走的範圍裡。</summary>
        bool StandFree(Vector3 feet, CharacterActor heroine)
        {
            LocationRoot location = LocationRoot.Current;
            if (location != null && location.Walkable != null && !location.Walkable.Contains(new Vector3(feet.x, 0f, feet.z))) return false;
            Vector3 a = feet + Vector3.up * 0.35f, b = feet + Vector3.up * 1.6f;
            Collider[] hits = Physics.OverlapCapsule(a, b, 0.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            foreach (Collider c in hits)
            {
                if (c == null || Ignored(c, heroine)) continue;
                return false;
            }
            foreach (KeepOutZone zone in KeepOutZone.ActiveAll)
            {
                if (zone == null || zone.transform.IsChildOf(heroine.transform)) continue;
                if (_body != null && _body.Actor != null && zone.transform.IsChildOf(_body.Actor.transform)) continue;
                if (zone.HorizontalDistanceTo(feet) < zone.KeepOutRadius + 0.15f) return false;
            }
            return true;
        }

        bool Ignored(Collider c, CharacterActor heroine)
        {
            Transform t = c.transform;
            if (heroine != null && t.IsChildOf(heroine.transform)) return true;
            if (_body != null && _body.Actor != null && t.IsChildOf(_body.Actor.transform)) return true;
            Transform you = _root != null && _root.Rig != null ? _root.Rig.Body : null;
            return you != null && t.IsChildOf(you);
        }

        /// <summary>
        /// 這個構圖在真的世界裡可不可以：規則（<see cref="DuoFraming.Check"/>）、鏡頭沒有在牆裡或別人身上、從她的胸口和他的頭看得到鏡頭、
        /// 到她身體表面（照她真的骨頭，伸出去的手也算）至少 0.35。
        /// </summary>
        bool WorldAllows(DuoShot shot, CharacterActor heroine, out PhotoLimit why)
        {
            why = PhotoLimit.None;
            DuoCheck check = DuoFraming.Check(shot, _herBody, _hisBody, _stance);
            if (!check.Ok)
            {
                why = PhotoLimit.TooClose;
                return false;
            }
            Vector3 c = shot.CameraPosition;
            if (_space.InsideOthers(c))
            {
                why = PhotoLimit.Others;
                return false;
            }
            Vector3 herChest = shot.HerPosition + Vector3.up * _herBody.ChestHeight;
            Vector3 hisHead = shot.HisPosition + Vector3.up * _hisBody.HeadCenterHeight;
            if (_space.Blocked(herChest, c, out _) || LineBlocked(hisHead, c, heroine))
            {
                why = PhotoLimit.Blocked;
                return false;
            }
            return true;
        }

        bool LineBlocked(Vector3 from, Vector3 to, CharacterActor heroine)
        {
            Vector3 delta = to - from;
            float length = delta.magnitude;
            if (length < 1e-3f) return false;
            RaycastHit[] hits = Physics.SphereCastAll(from, PhotoSpec.CameraRadius * 0.6f, delta / length, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            foreach (RaycastHit h in hits)
                if (h.collider != null && !Ignored(h.collider, heroine)) return true;
            return false;
        }

        // ---- 每一幀 ----

        void OnEndCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (camera == _camera) _lastRenderedFrame = Time.frameCount;
        }

        void ApplyShot()
        {
            _camera.transform.SetPositionAndRotation(_shot.CameraPosition, _shot.CameraRotation);
            _camera.fieldOfView = _shot.Fov;
            _camera.aspect = (float)PhotoSpec.Width / PhotoSpec.Height;
        }

        /// <summary>套用一幀的指令。回傳 true 代表要離開（按了 C）。</summary>
        public bool Tick(PhotoCommand command, float dt)
        {
            if (_disposed) return true;
            if (_capture.MatchSettings()) _camera.targetTexture = _capture.Target;
            _input.Tick();
            if (command.Exit && !_shotPending) return true;

            if (_kind != DuoKind.Booth && (command.MovesCamera || command.ResetFraming)) TryAdjust(command);
            if (command.Pose >= 0 && command.Pose < DuoPoses.HerPoseIds.Length && command.Pose != _herPose)
            {
                _herPose = command.Pose;
                ApplyPoses(instant: false);
                if (_random.NextDouble() < PhotoSpec.LineChance) Say(PickPoseLine(HerPose));
            }
            if (command.HisPoseStep != 0)
            {
                _hisPose = _hisPose == DuoHisPose.Natural ? DuoHisPose.Peace : DuoHisPose.Natural;
                ApplyPoses(instant: false);
            }
            if (command.ExpressionStep != 0)
            {
                int n = PhotoPoses.Expressions.Length;
                _expression = ((_expression + command.ExpressionStep) % n + n) % n;
                SetExpressions(instant: false);
            }
            if (command.ToggleGaze && _kind == DuoKind.Helper)
            {
                _lookAtEachOther = !_lookAtEachOther;
                ApplyGaze();
            }
            if (command.ToggleGrid) ShowGrid = !ShowGrid;
            TickSubjects(dt);
            if (command.Shutter) TryShoot(out _);
            UpdateShot();
            return false;
        }

        /// <summary>照指令調構圖（夾在這種情境的範圍裡）；新的構圖不合格就停在原本的，畫面上說一句。</summary>
        void TryAdjust(PhotoCommand command)
        {
            DuoAdjust next = _adjust;
            if (command.ResetFraming) next = default;
            else if (_kind == DuoKind.Selfie)
            {
                next.Yaw += command.Orbit * 0.5f;
                next.Rise += command.Rise;
                next.Dolly += command.Dolly;
                next.Zoom += command.Zoom;
            }
            else
            {
                next.Pan += command.Orbit * 0.01f + command.Pan.x;
                next.Dolly += command.Dolly;
                next.Zoom += command.Zoom;
            }
            next = DuoFraming.ClampAdjust(_kind, next);
            DuoShot candidate = DuoFraming.Solve(_kind, _herBody, _hisBody, _center, _forward, _side, _stance, next, _fixedCamera);
            CharacterActor her = _her.Actor;
            if (her != null && !WorldAllows(candidate, her, out PhotoLimit why))
            {
                ShowLimit(why == PhotoLimit.None ? PhotoLimit.Blocked : why);
                return;
            }
            _adjust = next;
            _shot = candidate;
            ApplyShot();
            UpdatePhoneHand();
        }

        void ApplyPoses(bool instant)
        {
            Vector3 cam = _camera.transform.position;
            // 他在她的右手邊（Side > 0）時：對她來說對方在右邊，對他來說對方在左邊
            _her.SetPose(DuoPoses.WithStance(DuoPoses.Her(HerPose, _shot.HerOuterIsRight), _stance, _shot.Side, her: true), cam, instant);
            UpdatePhoneHand();
            _him.SetPose(DuoPoses.WithStance(DuoPoses.Him(_hisPose, _kind == DuoKind.Selfie, _shot.HisOuterIsRight), _stance, -_shot.Side, her: false), cam, instant);
            if (instant)
            {
                if (_her.Poser != null) _her.Poser.SnapIn();
                if (_him.Poser != null) _him.Poser.SnapIn();
            }
        }

        void SetExpressions(bool instant)
        {
            PhotoExpressionDef hers = PhotoPoses.Expressions[_expression];
            _her.SetExpression(hers, instant);
            _him.SetExpression(DuoPoses.HisExpression(hers.Id), instant);
        }

        void ApplyGaze()
        {
            // 看對方：看對方的頭（兩個人的頭自然地轉過去一點，不靠近）
            _her.SetGaze(!_lookAtEachOther, _shot.HisPosition + Vector3.up * _hisBody.HeadCenterHeight);
            _him.SetGaze(!_lookAtEachOther, _shot.HerPosition + Vector3.up * _herBody.HeadCenterHeight);
        }

        void TickSubjects(float dt)
        {
            UpdatePhoneHand();
            _her.Tick(dt, _camera.transform);
            _him.Tick(dt, _camera.transform);
        }

        // ---- 自拍：拿手機的那隻手 ----

        /// <summary>自拍時拿手機的那隻手（手腕和整隻手）在畫面外（測試用；不是自拍時一律是 true）。</summary>
        public bool PhoneHandOutOfFrame { get; private set; } = true;

        /// <summary>
        /// 自拍：拿手機的那隻手往鏡頭伸（手臂從你的肩膀往畫面外側的下角那邊出去），手腕停在手臂搆得到的地方，而且整隻手都在畫面外——
        /// 照片裡看得到你的手臂往畫面外伸，看不到一隻空手。模型的手臂比真的人短（紺青西裝約 0.43 公尺），搆不到「身高 × 0.40」那麼遠的手機：
        /// 這是照片看不出來的取捨（自拍本來就看不到自己拿手機的手）。每一幀照肩膀現在的位置算（她轉身、你轉身時肩膀會動）。
        /// </summary>
        void UpdatePhoneHand()
        {
            if (_kind != DuoKind.Selfie || _him == null || _him.Poser == null || _body == null || _body.Actor == null) return;
            Transform cam = _camera.transform;
            Animator animator = _body.Actor.Body != null ? _body.Actor.Body.Animator : null;
            Transform bone = animator != null ? animator.GetBoneTransform(_shot.HisOuterIsRight ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm) : null;
            Vector3 shoulder = bone != null ? bone.position : _shot.HisPosition + Vector3.up * _hisBody.ShoulderHeight;
            float arm = _hisBody.ArmLength > 0.05f ? _hisBody.ArmLength : 0.3f * _hisBody.Height;
            float hand = DuoSpec.HandLength * _body.Actor.transform.lossyScale.y;
            float tanV = Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad), tanH = tanV * _camera.aspect;
            float side = Vector3.Dot(shoulder - cam.position, cam.right) < 0f ? -1f : 1f;
            Vector3 corner = cam.position + cam.forward * 0.3f + cam.right * (side * 0.3f * (tanH + 0.35f)) - cam.up * (0.3f * (tanV + 0.35f));
            Vector3 wrist = shoulder;
            bool outside = false;
            for (int i = 0; i <= 20 && !outside; i++)
                outside = AimPhoneArm(shoulder, Vector3.Lerp(cam.position, corner, i / 20f), arm, hand, tanV, tanH, ref wrist);
            // 手機比手臂遠很多的時候（依偎的自拍：手機在你前面約一公尺），往鏡頭伸的手會停在畫面裡：
            // 把手臂往下壓，直到手腕和整隻手都在畫面的下緣外面（照片裡是手臂從下面伸出畫面）
            for (int i = 1; i <= 30 && !outside; i++)
                outside = AimPhoneArm(shoulder, corner - cam.up * (0.03f * i), arm, hand, tanV, tanH, ref wrist);
            PhoneHandOutOfFrame = outside;
            _him.Poser.SetPhone(wrist, cam.forward);
        }

        /// <summary>手臂從肩膀往 aim 伸（最多伸到手臂的長度）：手腕和整隻手是不是都在畫面外。</summary>
        bool AimPhoneArm(Vector3 shoulder, Vector3 aim, float arm, float hand, float tanV, float tanH, ref Vector3 wrist)
        {
            Vector3 dir = aim - shoulder;
            float length = dir.magnitude;
            if (length < 1e-4f) return false;
            dir /= length;
            wrist = shoulder + dir * Mathf.Min(length, arm);
            return !InFrame(wrist, tanV, tanH) && !InFrame(wrist + dir * hand, tanV, tanH);
        }

        bool InFrame(Vector3 p, float tanV, float tanH)
        {
            Transform cam = _camera.transform;
            Vector3 v = p - cam.position;
            float z = Vector3.Dot(v, cam.forward);
            if (z <= _camera.nearClipPlane) return false;
            float m = 1f + DuoSpec.PhoneHandMargin;
            return Mathf.Abs(Vector3.Dot(v, cam.right) / z) < tanH * m && Mathf.Abs(Vector3.Dot(v, cam.up) / z) < tanV * m;
        }

        // ---- 她說的話 ----

        string PickPoseLine(PhotoPoseId id)
        {
            if (!PhotoTexts.PoseLines.TryGetValue(id, out string[] lines) || lines.Length == 0) return string.Empty;
            return lines[_random.Next(lines.Length)];
        }

        void Say(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            _line = line;
            _lineAt = Time.unscaledTime;
        }

        void ShowLimit(PhotoLimit limit)
        {
            switch (limit)
            {
                case PhotoLimit.Others: Notify(PhotoTexts.LimitOthers); break;
                case PhotoLimit.TooClose: Notify(PhotoTexts.DuoLimit); break;
                default: Notify(PhotoTexts.LimitBlocked); break;
            }
        }

        void Notify(string text)
        {
            _notice = text;
            _noticeAt = Time.unscaledTime;
        }

        // ---- 快門 ----

        /// <summary>按下快門：一次約會最多 <see cref="DuoSpec.MaxPhotosPerDate"/> 張合照（大頭貼一次一張，不受這個限制）。</summary>
        public bool TryShoot(out string why)
        {
            why = null;
            if (_shotPending) why = "上一張還在拍";
            else if (_kind != DuoKind.Booth && PhotoCount >= DuoSpec.MaxPhotosPerDate) why = PhotoTexts.DuoTooMany;
            else if (!PhotoStore.WritesAllowed(out string blocked)) why = blocked;
            if (why != null)
            {
                if (why == PhotoTexts.DuoTooMany) Notify(why);
                else Debug.LogWarning("[合照] " + why);
                return false;
            }
            _shotPending = true;
            _shotRequestedAt = Time.unscaledTime;
            _flashUntil = Time.unscaledTime + PhotoSpec.FlashSeconds;
            ShutterSound.Play();
            return true;
        }

        void UpdateShot()
        {
            if (!_shotPending) return;
            bool closing = Closing(_her.Actor) || Closing(_body.Actor);
            if (closing && Time.unscaledTime - _shotRequestedAt < PhotoSpec.BlinkWaitSeconds) return;
            _shotPending = false;
            TakeNow();
        }

        static bool Closing(CharacterActor actor) => actor != null && actor.Blink != null && actor.Blink.Weight > 0.05f;

        void TakeNow()
        {
            GameState state = _root != null ? _root.State : null;
            int day = _date != null ? _date.Day : 0;
            string line = CurrentLine;
            if (string.IsNullOrEmpty(line)) line = PickShutterLine(state);
            string group = Group;
            if (state != null) DuoCollection.BeforeFirstShot(state, _kind, day, _venue, group, line);
            PhotoEntry entry = PhotoStore.Reserve(group, day, _venue, HerPose.ToString(), PhotoPoses.Expressions[_expression].Id.ToString(), line);
            entry.duo = true;
            entry.kind = DuoSpec.KindName(_kind);
            bool renderNow = _lastRenderedFrame < Time.frameCount - 2;
            _capture.Capture(_camera, renderNow, entry, OnSaved);
            _previewShownAt = Time.unscaledTime;
            if (state != null) DuoCollection.Record(state, _kind, day, _venue, group);
            if (_kind != DuoKind.Booth) Say(line);
        }

        string PickShutterLine(GameState state)
        {
            bool lovers = state != null && state.Relationships.StageOf(CharacterIds.Heroine) >= RelationshipStage.Lovers;
            string[] lines = _kind == DuoKind.Selfie ? (lovers ? PhotoTexts.DuoSelfieShutterLovers : PhotoTexts.DuoSelfieShutter)
                : _kind == DuoKind.Helper ? PhotoTexts.DuoHelperShutter : PhotoTexts.DuoBoothShutter;
            int index = _random.Next(lines.Length);
            if (lines.Length > 1 && lines[index] == _lastShutterLine) index = (index + 1) % lines.Length;
            _lastShutterLine = lines[index];
            return lines[index];
        }

        void OnSaved(PhotoEntry entry, PhotoSaveStats stats)
        {
            PhotoStore.Complete(entry, stats.Ok);
            if (stats.Ok)
            {
                _savedNote = PhotoTexts.DuoSavedHint;
                Debug.Log($"[合照] 存好了：{entry.file}（{stats.Bytes / 1024} KB，{stats.TotalMs:F0} ms）");
            }
            else if (!_disposed) Notify(PhotoTexts.SaveFailed);
        }

        // ---- 拍貼機 ----

        /// <summary>大頭貼：從四種組合裡挑一種（兩個人各一種），表情是微笑或開心地笑。</summary>
        public void PrepareBooth(int seed)
        {
            var random = new System.Random(seed);
            (PhotoPoseId her, DuoHisPose him) combo = DuoPoses.BoothCombos[random.Next(DuoPoses.BoothCombos.Length)];
            _herPose = Array.IndexOf(DuoPoses.HerPoseIds, combo.her);
            if (_herPose < 0) _herPose = 0;
            _hisPose = combo.him;
            _expression = random.Next(2); // 微笑、開心地笑
            ApplyPoses(instant: true);
            SetExpressions(instant: true);
        }

        // ---- 工具、測試用 ----

        /// <summary>直接換她的姿勢（工具、測試用）。</summary>
        public bool SetHerPose(PhotoPoseId id, bool instant)
        {
            int index = Array.IndexOf(DuoPoses.HerPoseIds, id);
            if (index < 0) return false;
            _herPose = index;
            ApplyPoses(instant);
            return true;
        }

        public void SetHisPose(DuoHisPose pose, bool instant)
        {
            _hisPose = pose;
            ApplyPoses(instant);
        }

        /// <summary>直接調構圖（工具、測試用；照樣夾在範圍裡、照樣檢查）。回傳有沒有採用。</summary>
        public bool SetAdjust(DuoAdjust adjust)
        {
            adjust = DuoFraming.ClampAdjust(_kind, adjust);
            DuoShot candidate = DuoFraming.Solve(_kind, _herBody, _hisBody, _center, _forward, _side, _stance, adjust, _fixedCamera);
            if (_her.Actor != null && !WorldAllows(candidate, _her.Actor, out _)) return false;
            _adjust = adjust;
            _shot = candidate;
            ApplyShot();
            ApplyPoses(instant: true);
            TickSubjects(0f);
            return true;
        }

        /// <summary>把這台鏡頭現在看到的畫面算一次、存成 PNG（截圖工具、測試用；不進相簿）。</summary>
        public long RenderToPng(string path) => PhotoSession.RenderCameraToPng(_camera, path);

        public void Draw(Vector2 screen)
        {
            PhotoOverlay.Draw(this, screen, _flashUntil, _previewShownAt, _savedNote);
        }

        // ---- 結束 ----

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            if (_mainCamera != null) _mainCamera.enabled = _mainCameraWasEnabled;
            Transform viewer = _root != null && _root.Rig != null && _root.Rig.Camera != null ? _root.Rig.Camera.transform : null;
            _her.Restore(viewer);
            _him?.Restore(viewer);
            if (_body != null) _body.Hide();
            _input?.Dispose();
            if (_camera != null) _camera.targetTexture = null;
            if (_cameraObject != null) UnityEngine.Object.Destroy(_cameraObject);
            if (_screenObject != null) UnityEngine.Object.Destroy(_screenObject);
            _capture.Dispose();
        }
    }
}
