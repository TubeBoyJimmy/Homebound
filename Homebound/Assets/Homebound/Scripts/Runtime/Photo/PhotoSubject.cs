using UnityEngine;
using Homebound.Runtime.Characters;

namespace Homebound.Runtime.Photo
{
    /// <summary>
    /// 拍照模式裡的她（第八批 W3-C）：站到合適的位置、面向鏡頭、擺姿勢、換表情、看鏡頭或看風景；離開時完全回到原本的樣子
    /// （位置、面向、坐著的照樣坐著、表情、視線）。只用角色系統現有的公開介面（CharacterGaze 的 Viewer、CharacterFace 的 SetExpression、
    /// CharacterBody 的座位），姿勢是另外掛上去的 <see cref="PhotoPoser"/>，拿掉就沒有了。
    /// <para>
    /// 視線借用 CharacterGaze 本來的機制（頭用 Animator 的 LookAt、眼睛用 VRM 的 LookAt）：「看鏡頭」時把它看的人換成拍照的鏡頭，
    /// 「看風景」時換成風景的那一點，害羞時換成鏡頭下面、旁邊一點的地方。離開時換回你的眼睛、回到平常的狀態。
    /// </para>
    /// 她是膠囊（沒有模型）時只有位置和面向。
    /// </summary>
    public sealed class PhotoSubject
    {
        readonly CharacterActor _actor;
        readonly Vector3 _originalPosition;
        readonly Quaternion _originalRotation;
        readonly bool _hadFace;
        readonly FaceExpression _originalFace;
        readonly float _originalFaceWeight;
        readonly Transform _originalViewer;
        readonly GameObject _gazeTargetObject;
        PhotoPoser _poser;
        bool _moved;
        float _turnFrom;
        float _turnTo;
        float _turnT = 1f;
        bool _lookAtCamera = true;
        Vector3 _sceneryPoint;
        PhotoPoseDef _pose;
        PhotoExpressionDef _expression;
        bool _restored;

        public PhotoSubject(CharacterActor actor)
        {
            _actor = actor;
            _originalPosition = actor.transform.position;
            _originalRotation = actor.transform.rotation;
            if (actor.Face != null)
            {
                _hadFace = true;
                _originalFace = actor.Face.Current;
                _originalFaceWeight = actor.Face.CurrentWeight;
            }
            if (actor.Gaze != null) _originalViewer = actor.Gaze.Viewer;
            _gazeTargetObject = new GameObject("拍照：她看的地方");
            _gazeTargetObject.hideFlags = HideFlags.DontSave;
            _poser = PhotoPoser.Attach(actor);
            Seated = actor.Body != null && actor.Body.IsSeated;
        }

        public CharacterActor Actor => _actor;
        /// <summary>拍照開始時她坐著（坐著拍；姿勢用坐著的那一組）。</summary>
        public bool Seated { get; private set; }
        public PhotoPoser Poser => _poser;
        public PhotoPoseDef Pose => _pose;
        public PhotoExpressionDef Expression => _expression;
        public bool LookingAtCamera => _lookAtCamera;
        /// <summary>她現在是不是還在（換地點、被刪掉時是 false）。</summary>
        public bool Alive => _actor != null && _actor.isActiveAndEnabled;

        /// <summary>站到別的位置（活動點）：只在畫面黑掉的時候用（她還不會走路）。</summary>
        public void MoveTo(Vector3 position)
        {
            if (_actor == null || Seated) return;
            _actor.transform.position = position;
            _moved = true;
        }

        /// <summary>
        /// 身體轉向那一點（只轉水平方向；extraYaw 是姿勢要的再轉開，例如側身回頭）。坐著不能轉。instant 時馬上轉好。
        /// </summary>
        public void Face(Vector3 point, float extraYaw, bool instant)
        {
            if (_actor == null || Seated) return;
            Vector3 flat = point - _actor.transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude < 1e-6f) return;
            float target = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg - extraYaw;
            float current = _actor.transform.eulerAngles.y;
            _turnFrom = current;
            _turnTo = current + Mathf.DeltaAngle(current, target);
            _turnT = instant ? 1f : 0f;
            if (instant) _actor.transform.rotation = Quaternion.Euler(0f, _turnTo, 0f);
        }

        public void SetPose(PhotoPoseDef pose, Vector3 cameraPosition, bool instant)
        {
            _pose = pose;
            if (_poser != null) _poser.SetPose(pose, instant);
            // 每次換姿勢她都轉向鏡頭（側身回頭是轉開）
            Face(cameraPosition, pose != null ? pose.BodyTurnDegrees : 0f, instant);
        }

        public void SetExpression(PhotoExpressionDef expression, bool instant)
        {
            _expression = expression;
            if (_poser != null) _poser.SetExpression(expression, instant);
            CharacterFace face = _actor != null ? _actor.Face : null;
            if (face == null || expression == null) return;
            if (face.Supports(expression.Face)) face.SetExpression(expression.Face, expression.Weight);
            else if (face.Supports(expression.Fallback)) face.SetExpression(expression.Fallback, expression.FallbackWeight);
        }

        /// <summary>看鏡頭，或看風景（那一點）。</summary>
        public void SetGaze(bool lookAtCamera, Vector3 sceneryPoint)
        {
            _lookAtCamera = lookAtCamera;
            _sceneryPoint = sceneryPoint;
        }

        /// <summary>每一幀：轉身、視線看的地方（跟著鏡頭）。</summary>
        public void Tick(float dt, Transform camera)
        {
            if (_actor == null) return;
            if (_turnT < 1f && !Seated)
            {
                _turnT = Mathf.MoveTowards(_turnT, 1f, PhotoSpec.TurnSeconds > 0f ? dt / PhotoSpec.TurnSeconds : 1f);
                float s = _turnT * _turnT * (3f - 2f * _turnT);
                _actor.transform.rotation = Quaternion.Euler(0f, Mathf.Lerp(_turnFrom, _turnTo, s), 0f);
            }
            CharacterGaze gaze = _actor.Gaze;
            if (gaze == null || camera == null) return;
            Transform target = _gazeTargetObject.transform;
            if (_lookAtCamera)
            {
                if (_expression != null && _expression.AvertsGaze)
                {
                    // 害羞：不正眼看鏡頭，視線落在鏡頭下面、她左邊一點的地方
                    Vector3 toCamera = camera.position - _actor.transform.position;
                    toCamera.y = 0f;
                    Vector3 side = toCamera.sqrMagnitude > 1e-6f ? Vector3.Cross(Vector3.up, toCamera.normalized) : Vector3.right;
                    target.position = camera.position - Vector3.up * 0.22f + side * 0.28f;
                }
                else target.position = camera.position;
            }
            else target.position = _sceneryPoint;
            if (gaze.Viewer != target) gaze.Viewer = target;
            // 一直看著（拍照模式結束時才回到平常的「偶爾看你一下」）
            if (gaze.State != CharacterGaze.Phase.LookingBack) gaze.LookAtViewer(1e6f);
        }

        /// <summary>
        /// 回到拍照之前的樣子：姿勢拿掉、位置和面向、表情、視線（看的人換回你的眼睛 viewer，回到平常的狀態）。可以重複呼叫。
        /// </summary>
        public void Restore(Transform viewer)
        {
            if (_restored) return;
            _restored = true;
            if (_poser != null)
            {
                _poser.BlendOut(instant: true);
                Object.Destroy(_poser);
                _poser = null;
            }
            if (_actor != null)
            {
                if (!Seated && (_moved || _actor.transform.rotation != _originalRotation))
                    _actor.transform.SetPositionAndRotation(_moved ? _originalPosition : _actor.transform.position, _originalRotation);
                if (_hadFace && _actor.Face != null) _actor.Face.SetExpression(_originalFace, _originalFaceWeight);
                if (_actor.Gaze != null)
                {
                    _actor.Gaze.Viewer = viewer != null ? viewer : _originalViewer;
                    _actor.Gaze.ResetToIdle();
                }
            }
            if (_gazeTargetObject != null) Object.Destroy(_gazeTargetObject);
        }
    }
}
