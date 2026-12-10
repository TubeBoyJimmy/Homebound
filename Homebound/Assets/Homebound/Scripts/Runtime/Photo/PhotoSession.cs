using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Homebound.Core;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Settings;

namespace Homebound.Runtime.Photo
{
    /// <summary>
    /// 一次拍照模式（第八批 W3-C）：從她答應、畫面淡入開始，到你離開為止。負責拍照的鏡頭、她（<see cref="PhotoSubject"/>）、
    /// 軌道鏡頭的限制（<see cref="PhotoCameraRig"/>）、快門、畫面上的取景框和提示。結束時（<see cref="Dispose"/>）全部還原：
    /// 你的鏡頭、平常的操作、她的位置和姿勢、表情、視線。
    /// <para>
    /// 效能：不在拍照模式的時候這些東西都不存在（沒有多開的鏡頭、沒有貼圖）。拍照模式開著的時候，你原本的鏡頭先停下來，
    /// 只算拍照的鏡頭（1920×1080）和一台什麼都不畫、只清成黑色的鏡頭（讓畫面一定有東西），所以每一幀算的東西和平常差不多。
    /// </para>
    /// </summary>
    public sealed class PhotoSession : IDisposable, IPhotoView
    {
        readonly GameRoot _root;
        readonly Transform _parent;
        readonly DateSession _date;
        readonly string _locationId;
        readonly Camera _mainCamera;
        readonly bool _mainCameraWasEnabled;
        readonly GameObject _cameraObject;
        readonly Camera _camera;
        readonly GameObject _screenObject;
        readonly PhotoCapture _capture;
        readonly PhotoSubject _subject;
        readonly PhotoCameraRig _rig;
        readonly PhotoInputHold _input;
        readonly System.Random _random;
        readonly IReadOnlyList<PhotoPoseDef> _poses;
        int _poseIndex;
        int _expressionIndex;
        bool _lookAtCamera = true;
        Vector3 _sceneryPoint;
        int _lastRenderedFrame = -1;
        bool _disposed;

        // 快門
        bool _shotPending;
        float _shotRequestedAt;
        float _flashUntil = -1f;
        float _previewShownAt = -1f;
        string _lastSavedNote = string.Empty;

        // 她說的話
        string _line = string.Empty;
        float _lineAt = -100f;
        readonly Dictionary<PhotoPoseId, int> _lastLineIndex = new Dictionary<PhotoPoseId, int>();
        string _lastShutterLine;

        // 碰到限制時的那一句
        string _limitText = string.Empty;
        float _limitAt = -100f;

        public PhotoSession(GameRoot root, Transform parent, CharacterActor heroine, DateSession date, string locationId,
            Vector3 desiredCamera, Vector3? standAt, Vector3 sceneryPoint, int seed)
        {
            _root = root;
            _parent = parent;
            _date = date;
            _locationId = locationId ?? string.Empty;
            _random = new System.Random(seed);
            _mainCamera = root != null && root.Rig != null ? root.Rig.Camera : null;
            float floorY = root != null && root.Rig != null && root.Rig.Body != null ? root.Rig.Body.position.y : 0f;

            _subject = new PhotoSubject(heroine);
            if (standAt.HasValue && !_subject.Seated) _subject.MoveTo(standAt.Value);
            _poses = PhotoPoses.For(_subject.Seated);
            _sceneryPoint = sceneryPoint;

            _rig = new PhotoCameraRig(new PhotoSpace(heroine, floorY));
            float aim = (_subject.Seated ? PhotoSpec.SeatedAimHeight : PhotoSpec.StandingAimHeight);
            _rig.Begin(desiredCamera, aim, PhotoSpec.DefaultFov);

            // 拍照的鏡頭：照你原本的鏡頭的設定（後製照遊戲設定、背景色、遠近的裁切），算到 16:9 的貼圖
            _capture = new PhotoCapture();
            _cameraObject = new GameObject("拍照：鏡頭");
            _cameraObject.transform.SetParent(parent, false);
            _camera = _cameraObject.AddComponent<Camera>();
            ConfigureCamera(_camera, _mainCamera, root);
            _camera.targetTexture = _capture.Target;
            ApplyRig();

            // 只清成黑色、什麼都不畫的鏡頭：你的鏡頭停下來的時候畫面上一定有東西（拍照的畫面是畫在它上面的）
            _screenObject = CreateScreenCamera(parent);

            if (_mainCamera != null)
            {
                _mainCameraWasEnabled = _mainCamera.enabled;
                _mainCamera.enabled = false;
            }
            _input = new PhotoInputHold(root, parent);
            RenderPipelineManager.endCameraRendering += OnEndCameraRendering;

            // 一開始：自然的姿勢、微笑、看鏡頭（畫面還黑著，直接就位）
            _poseIndex = 0;
            _expressionIndex = 0;
            _subject.SetPose(_poses[_poseIndex], _camera.transform.position, instant: true);
            _subject.SetExpression(PhotoPoses.Expressions[_expressionIndex], instant: true);
            _subject.SetGaze(true, _sceneryPoint);
            if (_subject.Poser != null) _subject.Poser.SnapIn();
            _subject.Tick(0f, _camera.transform);
        }

        public Camera Camera => _camera;
        public PhotoCameraRig Rig => _rig;
        public PhotoSubject Subject => _subject;
        public PhotoCapture Capture => _capture;
        public DateSession Date => _date;
        public string LocationId => _locationId;
        public bool ShowGrid { get; private set; } = true;
        public bool ShotPending => _shotPending;
        public IReadOnlyList<PhotoPoseDef> Poses => _poses;
        public PhotoPoseDef CurrentPose => _poses[_poseIndex];
        public PhotoExpressionDef CurrentExpression => PhotoPoses.Expressions[_expressionIndex];
        public bool LookingAtCamera => _lookAtCamera;
        /// <summary>這一次約會的照片那一筆回憶的 id。</summary>
        public string MemoryId => PhotoStore.MemoryIdFor(_date != null ? _date.Day : 0, _date != null ? _date.VenueId : _locationId);
        /// <summary>這次約會已經拍了幾張（含正在背景寫的）。</summary>
        public int PhotoCount => PhotoStore.CountFor(MemoryId);
        /// <summary>她最近說的那一句（畫面上的字幕；沒有就是空字串）。</summary>
        public string CurrentLine => Time.unscaledTime - _lineAt < PhotoSpec.LineSeconds ? _line : string.Empty;

        /// <summary>只清成黑色、什麼都不畫的鏡頭（合照也用）。</summary>
        public static GameObject CreateScreenCamera(Transform parent)
        {
            var go = new GameObject("拍照：畫面底色");
            go.transform.SetParent(parent, false);
            Camera screen = go.AddComponent<Camera>();
            screen.cullingMask = 0;
            screen.clearFlags = CameraClearFlags.SolidColor;
            screen.backgroundColor = Color.black;
            screen.depth = -100f;
            screen.allowMSAA = false;
            screen.allowHDR = false;
            screen.useOcclusionCulling = false;
            UniversalAdditionalCameraData screenData = screen.GetUniversalAdditionalCameraData();
            screenData.renderPostProcessing = false;
            screenData.renderShadows = false;
            return go;
        }

        // ---- 畫面上的字（IPhotoView）----

        string IPhotoView.Title => PhotoTexts.ModeTitle;
        string IPhotoView.Info => $"{CurrentPose.Name}・{CurrentExpression.Name}・{(LookingAtCamera ? PhotoTexts.LookCamera : PhotoTexts.LookScenery)}";
        string IPhotoView.CounterText => string.Format(PhotoTexts.Counter, PhotoCount, PhotoSpec.MaxPhotosPerDate);
        string IPhotoView.Controls => PhotoTexts.ControlsLine1 + "\n" + string.Format(PhotoTexts.ControlsLine2, Poses.Count);

        /// <summary>照遊戲的鏡頭設定拍照的鏡頭（不改遊戲的鏡頭；合照也用）。</summary>
        public static void ConfigureCamera(Camera camera, Camera main, GameRoot root)
        {
            camera.nearClipPlane = main != null ? main.nearClipPlane : 0.05f;
            camera.farClipPlane = main != null ? main.farClipPlane : 1500f;
            camera.clearFlags = main != null ? main.clearFlags : CameraClearFlags.SolidColor;
            camera.backgroundColor = root != null && root.Location != null ? root.Location.CameraBackground : (main != null ? main.backgroundColor : Color.black);
            camera.allowHDR = main == null || main.allowHDR;
            camera.allowMSAA = main == null || main.allowMSAA;
            camera.depth = main != null ? main.depth : 0f;
            camera.cullingMask = main != null ? main.cullingMask : ~0;
            camera.tag = "MainCamera";
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = GameSettings.Current == null || GameSettings.Current.postProcessing;
            if (main != null && main.TryGetComponent(out UniversalAdditionalCameraData mainData))
            {
                data.antialiasing = mainData.antialiasing;
                data.antialiasingQuality = mainData.antialiasingQuality;
                data.dithering = mainData.dithering;
                data.stopNaN = mainData.stopNaN;
                data.renderShadows = mainData.renderShadows;
                data.volumeLayerMask = mainData.volumeLayerMask;
            }
        }

        void OnEndCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (camera == _camera) _lastRenderedFrame = Time.frameCount;
        }

        void ApplyRig()
        {
            _camera.transform.SetPositionAndRotation(_rig.Position, _rig.Rotation);
            _camera.fieldOfView = _rig.Fov;
            _camera.aspect = (float)PhotoSpec.Width / PhotoSpec.Height;
        }

        // ---- 每一幀 ----

        /// <summary>套用一幀的指令。回傳 true 代表要離開拍照模式（按了 C）。</summary>
        public bool Tick(PhotoCommand command, float dt)
        {
            if (_disposed) return true;
            if (_capture.MatchSettings()) _camera.targetTexture = _capture.Target;
            _input.Tick();
            if (command.Exit && !_shotPending) return true;

            if (_rig.Apply(command) || command.ResetFraming) ApplyRig();
            ShowLimit(_rig.LastLimit);

            if (command.Pose >= 0 && command.Pose < _poses.Count && command.Pose != _poseIndex) ChangePose(command.Pose);
            if (command.ExpressionStep != 0)
            {
                int n = PhotoPoses.Expressions.Length;
                _expressionIndex = ((_expressionIndex + command.ExpressionStep) % n + n) % n;
                _subject.SetExpression(PhotoPoses.Expressions[_expressionIndex], instant: false);
            }
            if (command.ToggleGaze)
            {
                _lookAtCamera = !_lookAtCamera;
                _subject.SetGaze(_lookAtCamera, _sceneryPoint);
            }
            if (command.ToggleGrid) ShowGrid = !ShowGrid;
            _subject.Tick(dt, _camera.transform);
            if (command.Shutter) TryShoot(out _);
            UpdateShot();
            return false;
        }

        void ChangePose(int index)
        {
            _poseIndex = index;
            PhotoPoseDef pose = _poses[index];
            _subject.SetPose(pose, _camera.transform.position, instant: false);
            if (_random.NextDouble() < PhotoSpec.LineChance) Say(PickLine(pose.Id));
        }

        /// <summary>直接換成某個姿勢（工具、測試用；照現在站著或坐著的清單找）。</summary>
        public bool SetPose(PhotoPoseId id, bool instant)
        {
            for (int i = 0; i < _poses.Count; i++)
            {
                if (_poses[i].Id != id) continue;
                _poseIndex = i;
                _subject.SetPose(_poses[i], _camera.transform.position, instant);
                if (instant && _subject.Poser != null) _subject.Poser.SnapIn();
                return true;
            }
            return false;
        }

        /// <summary>直接換成某個表情（工具、測試用）。</summary>
        public void SetExpression(PhotoExpressionId id, bool instant)
        {
            for (int i = 0; i < PhotoPoses.Expressions.Length; i++)
            {
                if (PhotoPoses.Expressions[i].Id != id) continue;
                _expressionIndex = i;
                _subject.SetExpression(PhotoPoses.Expressions[i], instant);
            }
        }

        /// <summary>看鏡頭或看風景（工具、測試用）。</summary>
        public void SetLookAtCamera(bool lookAtCamera)
        {
            _lookAtCamera = lookAtCamera;
            _subject.SetGaze(lookAtCamera, _sceneryPoint);
        }

        string PickLine(PhotoPoseId id)
        {
            if (!PhotoTexts.PoseLines.TryGetValue(id, out string[] lines) || lines.Length == 0) return string.Empty;
            _lastLineIndex.TryGetValue(id, out int last);
            int index = _random.Next(lines.Length);
            if (lines.Length > 1 && index == last) index = (index + 1) % lines.Length;
            _lastLineIndex[id] = index;
            return lines[index];
        }

        void Say(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            _line = line;
            _lineAt = Time.unscaledTime;
        }

        void ShowLimit(PhotoLimit limit)
        {
            string text;
            switch (limit)
            {
                case PhotoLimit.TooClose: text = PhotoTexts.LimitTooClose; break;
                case PhotoLimit.TooLow: text = PhotoTexts.LimitTooLow; break;
                case PhotoLimit.TooHigh: text = PhotoTexts.LimitTooHigh; break;
                case PhotoLimit.PitchUp: text = PhotoTexts.LimitPitchUp; break;
                case PhotoLimit.TooFar: text = PhotoTexts.LimitTooFar; break;
                case PhotoLimit.Blocked: text = PhotoTexts.LimitBlocked; break;
                case PhotoLimit.Others: text = PhotoTexts.LimitOthers; break;
                default: return;
            }
            _limitText = text;
            _limitAt = Time.unscaledTime;
        }

        /// <summary>畫面中間偏下的一句（碰到限制、拍夠了、存不進去）；沒有是空字串。</summary>
        public string Notice => Time.unscaledTime - _limitAt < 1.6f ? _limitText : string.Empty;

        void Notify(string text)
        {
            _limitText = text;
            _limitAt = Time.unscaledTime;
        }

        // ---- 快門 ----

        /// <summary>
        /// 按下快門：一次約會最多 <see cref="PhotoSpec.MaxPhotosPerDate"/> 張（之後提示「這次拍得夠多了」）。
        /// 聲音和白光馬上出來；她正在眨眼的話等她睜開眼睛（最多 <see cref="PhotoSpec.BlinkWaitSeconds"/> 秒）再存。
        /// </summary>
        public bool TryShoot(out string why)
        {
            why = null;
            if (_shotPending) why = "上一張還在拍";
            else if (PhotoCount >= PhotoSpec.MaxPhotosPerDate) why = PhotoTexts.TooMany;
            else if (!PhotoStore.WritesAllowed(out string blocked)) why = blocked;
            if (why != null)
            {
                if (why == PhotoTexts.TooMany) Notify(why);
                else Debug.LogWarning("[拍照] " + why);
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
            CharacterBlink blink = _subject.Actor != null ? _subject.Actor.Blink : null;
            bool eyesClosing = blink != null && blink.Weight > 0.05f;
            if (eyesClosing && Time.unscaledTime - _shotRequestedAt < PhotoSpec.BlinkWaitSeconds) return;
            _shotPending = false;
            TakeNow();
        }

        /// <summary>存這一張：第一張時留下這次約會的那一筆回憶（之後的都歸在它底下，回憶不會因為多按快門而增加）。</summary>
        void TakeNow()
        {
            StoryState story = _root != null && _root.State != null ? _root.State.Story : null;
            string memoryId = MemoryId;
            string line = CurrentLine;
            if (string.IsNullOrEmpty(line)) line = PickShutterLine();
            if (story != null && !story.HasMemory(memoryId))
            {
                // 這份存檔第一次留下這筆回憶：同一個 id 舊的照片（別的存檔留下的）先清掉
                PhotoStore.ResetMemory(memoryId);
                string venue = _date != null ? _date.VenueId : _locationId;
                story.AddGeneratedMemory(memoryId, MemoryKind.Photo, _date != null ? _date.Day : 0, venue, MemoryTitle(story, venue), line);
            }
            PhotoEntry entry = PhotoStore.Reserve(memoryId, _date != null ? _date.Day : 0, _date != null ? _date.VenueId : _locationId,
                CurrentPose.Id.ToString(), CurrentExpression.Id.ToString(), line);
            bool renderNow = _lastRenderedFrame < Time.frameCount - 2;
            _capture.Capture(_camera, renderNow, entry, OnSaved);
            _previewShownAt = Time.unscaledTime;
            if (_random.NextDouble() < 0.5) Say(line);
        }

        string PickShutterLine()
        {
            bool lovers = _root != null && _root.State != null && _root.State.Relationships.StageOf(CharacterIds.Heroine) >= RelationshipStage.Lovers;
            string[] lines = lovers ? PhotoTexts.ShutterLinesLovers : PhotoTexts.ShutterLines;
            // 跟上一張說的不一樣
            int index = _random.Next(lines.Length);
            if (lines.Length > 1 && lines[index] == _lastShutterLine) index = (index + 1) % lines.Length;
            _lastShutterLine = lines[index];
            return lines[index];
        }

        /// <summary>回憶的標題：「在（去處）拍的照片」（去處的名稱用她的事的資料，沒有就用 <see cref="PhotoTexts.VenueName"/>）。</summary>
        public static string MemoryTitle(StoryState story, string venueId) => string.Format(PhotoTexts.MemoryTitle, VenueTitle(story, venueId));

        /// <summary>去處的名稱（她的事的資料；沒有就用 <see cref="PhotoTexts.VenueName"/>）。</summary>
        public static string VenueTitle(StoryState story, string venueId)
        {
            VenueInfo venue = story != null && story.Catalog != null ? story.Catalog.Venue(venueId) : null;
            return venue != null && !string.IsNullOrEmpty(venue.Name) ? venue.Name : PhotoTexts.VenueName(venueId);
        }

        void OnSaved(PhotoEntry entry, PhotoSaveStats stats)
        {
            PhotoStore.Complete(entry, stats.Ok);
            if (stats.Ok)
            {
                _lastSavedNote = PhotoTexts.SavedHint;
                Debug.Log($"[拍照] 存好了：{entry.file}（{stats.Bytes / 1024} KB，按快門到寫完 {stats.TotalMs:F0} ms，主執行緒 {stats.MainThreadMs:F1} ms）");
            }
            else if (!_disposed) Notify(PhotoTexts.SaveFailed);
        }

        // ---- 畫面 ----

        /// <summary>畫拍照模式的畫面（拍照模式的 OnGUI 呼叫；已經套用了 UiScale）。</summary>
        public void Draw(Vector2 screen)
        {
            PhotoOverlay.Draw(this, screen, _flashUntil, _previewShownAt, _lastSavedNote);
        }

        // ---- 工具、測試用 ----

        /// <summary>
        /// 從這個位置重新構圖（瞄準離地 aimHeight 的高度、視角 fov）：照樣經過鏡頭的限制（太低、太近、往上仰、撞牆都會被修正）。
        /// 截圖工具、測試用；玩家是用按鍵移動的。
        /// </summary>
        public void Frame(Vector3 desiredCamera, float aimHeight, float fov)
        {
            _rig.Begin(desiredCamera, aimHeight, fov);
            ApplyRig();
            _subject.Tick(0f, _camera.transform);
        }

        /// <summary>
        /// 把這台鏡頭現在看到的畫面（和照片一樣：沒有取景框、沒有提示）明確地算一次、同步存成 PNG（截圖工具、測試用；不進相簿、不算張數）。
        /// 回傳寫出去的大小（位元組）。
        /// </summary>
        public long RenderToPng(string path) => RenderCameraToPng(_camera, path);

        /// <summary>把一台鏡頭現在看到的畫面明確地算一次、同步存成 PNG（1920×1080；截圖工具、測試用）。</summary>
        public static long RenderCameraToPng(Camera camera, string path)
        {
            var rt = RenderTexture.GetTemporary(new RenderTextureDescriptor(PhotoSpec.Width, PhotoSpec.Height,
                UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_SRGB, UnityEngine.Experimental.Rendering.GraphicsFormat.D24_UNorm_S8_UInt));
            try
            {
                PhotoCapture.RenderInto(camera, rt);
                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = rt;
                var texture = new Texture2D(PhotoSpec.Width, PhotoSpec.Height, TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0, 0, PhotoSpec.Width, PhotoSpec.Height), 0, 0);
                texture.Apply(false, false);
                RenderTexture.active = previous;
                byte[] png = texture.EncodeToPNG();
                UnityEngine.Object.Destroy(texture);
                string folder = System.IO.Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder)) System.IO.Directory.CreateDirectory(folder);
                System.IO.File.WriteAllBytes(path, png);
                return png.LongLength;
            }
            finally
            {
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        // ---- 結束 ----

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            if (_mainCamera != null) _mainCamera.enabled = _mainCameraWasEnabled;
            Transform viewer = _root != null && _root.Rig != null && _root.Rig.Camera != null ? _root.Rig.Camera.transform : null;
            _subject.Restore(viewer);
            _input.Dispose();
            if (_camera != null) _camera.targetTexture = null;
            if (_cameraObject != null) UnityEngine.Object.Destroy(_cameraObject);
            if (_screenObject != null) UnityEngine.Object.Destroy(_screenObject);
            _capture.Dispose();
        }
    }
}
