using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Player;

namespace Homebound.Runtime.Characters
{
    /// <summary>
    /// R13 的個人空間（M1b，DESIGN.md §1、§6 U10）：玩家的手或頭未經邀請進入她的個人空間時，她立刻看你；
    /// 站著時露出稍微困擾的表情、往後退開（表情是你 2026-12-06 加的），坐著時皺眉；信任下降（<see cref="ContentRules.TrustPenaltyForUninvitedContact"/>），留下一筆紀錄
    /// （<see cref="ChangeSource.BoundaryViolation"/>，只能讓數值下降，R12）。不看有沒有別人看到。
    /// <list type="bullet">
    /// <item>手：握把的中心或指尖碰到她的身體（離表面 <see cref="HandTouchMargin"/> 以內）停留 <see cref="HandDwellSeconds"/> 秒。
    /// 只是靠近不算：滿員車廂裡手一定會在別人附近（U10）。</item>
    /// <item>頭：離她的頭 <see cref="HeadToHeadDistance"/>、軀幹中心線 <see cref="HeadToTorsoDistance"/>、腿 <see cref="HeadToLegDistance"/> 以內，
    /// 停留 <see cref="HeadDwellSeconds"/> 秒（湊到她臉前、蹲低湊近她的腿）。坐在她隔壁（兩個頭約 0.46 m）不算（U16）。</item>
    /// <item>不算的情況（2026-12-06，避免誤判）：
    /// 拿著她正在等的東西伸向她（遞東西）；
    /// 是她移動、不是你移動（她被放好、坐下、站起、退開，或你被傳送、換地點之後 <see cref="GraceSeconds"/> 秒內）；
    /// 進去之前沒有在外面待 <see cref="FreshOutsideSeconds"/> 秒（一放好就在裡面）；
    /// 進去前 <see cref="MotionWindowSeconds"/> 秒內，那隻手或頭在你自己的追蹤空間裡沒有移動 <see cref="MotionMinimum"/> 公尺以上
    /// （手把放在桌上、用搖桿走路帶過去的不算，只算你自己伸手、探頭）；
    /// 同意過的接觸（<see cref="CharacterPresence.ContactInvited"/>，由事件設定；M1b 沒有任何事件設定它）。</item>
    /// <item>同一次停留只算一次；兩次之間至少隔 <see cref="IncidentCooldown"/> 秒（頭和手同時進去只算一次）。</item>
    /// <item>退開：往「離開你的身體」的方向 <see cref="StepBackDistance"/> 公尺，避開牆（地點的可走範圍）、乘客和你；
    /// 離她被放好的位置累計不超過 <see cref="MaxDrift"/> 公尺，重複侵入不會把她推到車廂另一頭。坐著時只皺眉、看你（沒有挪位的動作）。</item>
    /// <item>表情：站著是「稍微困擾」（難過的表情一半強度，<see cref="CharacterFace.SlightlyTroubledWeight"/>）；坐著是皺眉（生氣的表情）。
    /// 維持 <see cref="FrownSeconds"/> 秒後換回原本的表情。</item>
    /// </list>
    /// 桌面玩家沒有自由移動的手、鏡頭高度固定而且走不進她的範圍，實際上只有 VR 會觸發。
    /// </summary>
    public sealed class PersonalSpaceMonitor : MonoBehaviour
    {
        public const float HandTouchMargin = 0.03f;
        public const float HandDwellSeconds = 0.15f;
        public const float HeadToHeadDistance = 0.35f;
        public const float HeadToTorsoDistance = 0.35f;
        public const float HeadToLegDistance = 0.30f;
        public const float HeadDwellSeconds = 0.3f;
        public const float FreshOutsideSeconds = 0.5f;
        public const float MotionWindowSeconds = 0.5f;
        public const float MotionMinimum = 0.03f;
        public const float GraceSeconds = 1.0f;
        public const float IncidentCooldown = 2.0f;
        public const float StepBackDistance = 0.35f;
        public const float StepBackSeconds = 0.4f;
        public const float MaxDrift = 0.7f;
        public const float FrownSeconds = 3f;
        public const float LookSeconds = 2.5f;
        /// <summary>她一幀移動超過這個距離（公尺），就當作她移動了（開始一段不算的時間）。</summary>
        const float HerMoveThreshold = 0.02f;
        /// <summary>玩家一幀移動超過這個距離（公尺），就當作被傳送（換地點、坐下、F12）。</summary>
        const float RigJumpThreshold = 0.25f;
        /// <summary>她一次移動超過這個距離就是被重新放好（不是退開）：退開的上限從新的位置重新算。</summary>
        const float PlacedThreshold = 0.3f;
        const float OthersClearance = 0.15f;

        static readonly ReachPart[] Parts = { ReachPart.Head, ReachPart.LeftHand, ReachPart.RightHand };

        sealed class PartState
        {
            public bool Seen;
            public bool Inside;
            public float InsideSince;
            public float OutsideSince;
            public bool Eligible;
            public bool Counted;
            public readonly List<(float time, Vector3 tracked)> History = new List<(float, Vector3)>();
        }

        GameRoot _root;
        readonly List<PlayerReachPoint> _points = new List<PlayerReachPoint>();
        readonly Dictionary<ReachPart, PartState> _states = new Dictionary<ReachPart, PartState>();
        CharacterActor _actor;
        CharacterPresence _presence;
        CharacterBodyVolume _volume;
        bool _hasLast;
        Vector3 _lastHerPosition;
        bool _lastHerSeated;
        IPlayerRig _lastRig;
        Vector3 _lastRigPosition;
        LocationRoot _lastLocation;
        float _graceUntil = float.NegativeInfinity;
        float _cooldownUntil = float.NegativeInfinity;
        bool _hasAnchor;
        Vector3 _anchor;
        bool _stepping;
        FaceExpression? _restoreExpression;
        float _restoreWeight = 1f;
        FaceExpression _reactionExpression;
        float _reactionWeight;
        float _frownUntil;

        /// <summary>false：不自己讀玩家的位置（測試直接呼叫 <see cref="Evaluate"/>）。</summary>
        public bool ReadRig { get; set; } = true;
        /// <summary>侵入的次數（這一次遊戲）。</summary>
        public int IncidentCount { get; private set; }
        /// <summary>最近一次侵入的部位。</summary>
        public ReachPart? LastPart { get; private set; }
        /// <summary>最近一次侵入實際扣掉的數值。</summary>
        public RelationshipDelta LastApplied { get; private set; }
        /// <summary>她最近一次退開的距離（公尺；沒有退開是 0）。</summary>
        public float LastStepDistance { get; private set; }
        /// <summary>她的身體形狀（VR 的「頭在她身體裡她就虛化」也用同一套形狀）。她不在場時是 null。</summary>
        public CharacterBodyVolume Volume => _actor != null && _actor.isActiveAndEnabled ? _volume : null;
        /// <summary>侵入時（部位、實際扣掉的數值）。</summary>
        public event Action<ReachPart, RelationshipDelta> Intruded;

        public void Init(GameRoot root)
        {
            _root = root;
            foreach (ReachPart part in Parts) _states[part] = new PartState();
        }

        void LateUpdate()
        {
            RestoreExpressionIfDue();
            if (!ReadRig) return;
            _points.Clear();
            CollectPoints(_points);
            Evaluate(_points, Time.time);
        }

        void CollectPoints(List<PlayerReachPoint> points)
        {
            IPlayerRig rig = _root != null ? _root.Rig : null;
            if (rig == null) return;
            if (rig is IPlayerReach reach)
            {
                reach.GetReachPoints(points);
                return;
            }
            // 桌面：只有鏡頭（頭）；追蹤空間的位置用「鏡頭相對於身體」，走路、轉身都不會改變它
            if (rig.Camera == null) return;
            Vector3 head = rig.Camera.transform.position;
            Vector3 tracked = rig.Body != null ? rig.Body.InverseTransformPoint(head) : rig.Camera.transform.localPosition;
            points.Add(new PlayerReachPoint(ReachPart.Head, head, tracked));
        }

        /// <summary>用這一幀玩家的頭、手位置判斷有沒有侵入（每幀由 LateUpdate 呼叫；測試可以自己給點和時間）。</summary>
        public void Evaluate(IReadOnlyList<PlayerReachPoint> points, float now)
        {
            if (!FindHer())
            {
                ResetStates();
                _hasLast = false;
                return;
            }
            _volume.Refresh();
            WatchForMovement(now);
            if (_presence != null && _presence.ContactInvited)
            {
                ResetStates();
                return;
            }
            foreach (ReachPart part in Parts)
            {
                bool present = false, inside = false;
                Vector3 tracked = Vector3.zero;
                IGrabbable held = null;
                for (int i = 0; i < points.Count; i++)
                {
                    PlayerReachPoint p = points[i];
                    if (p.Part != part) continue;
                    if (!present) tracked = p.TrackedPosition;
                    present = true;
                    if (p.Held != null) held = p.Held;
                    if (IsInside(part, p.Position)) inside = true;
                }
                // 遞東西：拿著她正在等的東西伸向她，不算侵入
                if (inside && part != ReachPart.Head && held != null && _presence != null && _presence.CanReceive(held, out _)) inside = false;
                Step(part, _states[part], present, inside, tracked, now);
            }
        }

        bool IsInside(ReachPart part, Vector3 position)
        {
            if (part == ReachPart.Head)
                return _volume.AxisDistance(position, BodyRegion.Head) < HeadToHeadDistance
                    || _volume.AxisDistance(position, BodyRegion.Torso) < HeadToTorsoDistance
                    || _volume.AxisDistance(position, BodyRegion.Leg) < HeadToLegDistance;
            return _volume.SurfaceDistance(position, out _) < HandTouchMargin;
        }

        void Step(ReachPart part, PartState s, bool present, bool inside, Vector3 tracked, float now)
        {
            if (!present)
            {
                // 沒有追蹤（手把沒連上、頭盔拿下來）：重新開始，再出現時要先在外面待夠久
                s.Seen = false;
                s.Inside = false;
                s.History.Clear();
                return;
            }
            s.History.Add((now, tracked));
            while (s.History.Count > 0 && s.History[0].time < now - MotionWindowSeconds - 0.1f) s.History.RemoveAt(0);
            if (!s.Seen)
            {
                s.Seen = true;
                s.Inside = inside;
                s.Eligible = false;
                s.Counted = false;
                s.InsideSince = now;
                s.OutsideSince = inside ? float.PositiveInfinity : now;
                return;
            }
            if (inside && !s.Inside)
            {
                bool fresh = now - s.OutsideSince >= FreshOutsideSeconds;
                bool moved = MovedRecently(s, tracked, now);
                s.Eligible = fresh && moved && now >= _graceUntil;
                s.Inside = true;
                s.InsideSince = now;
                s.Counted = false;
            }
            else if (!inside && s.Inside)
            {
                s.Inside = false;
                s.OutsideSince = now;
            }
            float dwell = part == ReachPart.Head ? HeadDwellSeconds : HandDwellSeconds;
            if (s.Inside && s.Eligible && !s.Counted && now - s.InsideSince >= dwell && now >= _cooldownUntil)
            {
                s.Counted = true;
                Trigger(part, now);
            }
        }

        static bool MovedRecently(PartState s, Vector3 tracked, float now)
        {
            foreach ((float time, Vector3 p) in s.History)
                if (time >= now - MotionWindowSeconds && (p - tracked).sqrMagnitude >= MotionMinimum * MotionMinimum) return true;
            return false;
        }

        bool FindHer()
        {
            CharacterActor actor = CharacterActor.Find(CharacterIds.Heroine);
            if (actor == null || !actor.isActiveAndEnabled)
            {
                _actor = null;
                return false;
            }
            if (actor != _actor)
            {
                _actor = actor;
                _presence = actor.GetComponent<CharacterPresence>();
                _volume = new CharacterBodyVolume(actor.transform, actor.Body != null ? actor.Body.Animator : actor.GetComponentInChildren<Animator>());
                _hasLast = false;
                _hasAnchor = false;
                ResetStates();
            }
            return true;
        }

        /// <summary>她移動了、你被傳送了、換了地點：開始一段不算的時間。她被重新放好時，退開的上限從新的位置算。</summary>
        void WatchForMovement(float now)
        {
            Vector3 her = _actor.transform.position;
            bool seated = _actor.Body != null && _actor.Body.IsSeated;
            bool changingPose = _actor.Body != null && _actor.Body.IsChangingPose;
            IPlayerRig rig = _root != null ? _root.Rig : null;
            Vector3 rigPosition = rig != null && rig.Body != null ? rig.Body.position : Vector3.zero;
            LocationRoot location = _root != null ? _root.Location : null;
            if (_hasLast)
            {
                float herMove = (her - _lastHerPosition).magnitude;
                if (herMove > HerMoveThreshold || seated != _lastHerSeated || changingPose) _graceUntil = Mathf.Max(_graceUntil, now + GraceSeconds);
                if (rig != _lastRig || (rigPosition - _lastRigPosition).magnitude > RigJumpThreshold || location != _lastLocation)
                    _graceUntil = Mathf.Max(_graceUntil, now + GraceSeconds);
                if (!_stepping && (herMove > PlacedThreshold || location != _lastLocation || seated != _lastHerSeated)) _hasAnchor = false;
            }
            if (!_hasAnchor && !_stepping)
            {
                _anchor = her;
                _hasAnchor = true;
            }
            _hasLast = true;
            _lastHerPosition = her;
            _lastHerSeated = seated;
            _lastRig = rig;
            _lastRigPosition = rigPosition;
            _lastLocation = location;
        }

        void ResetStates()
        {
            foreach (PartState s in _states.Values)
            {
                s.Seen = false;
                s.Inside = false;
                s.History.Clear();
            }
        }

        void Trigger(ReachPart part, float now)
        {
            string what = part == ReachPart.Head ? "頭湊進她的個人空間" : "手碰到她";
            RelationshipDelta applied = _root.State.Relationships.Apply(_presence.CharacterId,
                new RelationshipDelta(trust: -ContentRules.TrustPenaltyForUninvitedContact), ChangeSource.BoundaryViolation, $"R13：{what}（未經邀請）");
            IncidentCount++;
            LastPart = part;
            LastApplied = applied;
            _cooldownUntil = now + IncidentCooldown;
            bool seated = IsSeatedPose();
            bool stepped = React(seated);
            // 她退開的這段時間和之後一小段，是她在移動：不算
            if (stepped) _graceUntil = Mathf.Max(_graceUntil, now + StepBackSeconds + GraceSeconds);
            string reaction = seated ? "皺起眉頭" : stepped ? "有點困擾地退開了" : "有點困擾";
            Debug.Log($"[R13] {what}（未經邀請）：她{reaction}{(stepped ? $"（{LastStepDistance:F2} m）" : "")}，{applied}");
            _root.ShowHint($"她{reaction}（{applied}）");
            Intruded?.Invoke(part, applied);
        }

        /// <summary>她坐著（或正在坐下、站起）。</summary>
        bool IsSeatedPose() => _actor.Body != null && (_actor.Body.IsSeated || _actor.Body.IsChangingPose);

        /// <summary>
        /// 她的反應：看你；坐著時皺眉；站著時「稍微困擾」的表情（<see cref="CharacterFace.SetSlightlyTroubled"/>，你 2026-12-06 決定）、往後退開。
        /// 表情維持 <see cref="FrownSeconds"/> 秒後換回原本的（那段時間表情被別的東西換掉，例如對話，就不換回來）。回傳有沒有退開。
        /// </summary>
        bool React(bool seated)
        {
            if (_actor.Face != null)
            {
                if (!_restoreExpression.HasValue)
                {
                    _restoreExpression = _actor.Face.Current;
                    _restoreWeight = _actor.Face.CurrentWeight;
                }
                if (seated) _actor.Face.SetExpression(FaceExpression.Angry);
                else _actor.Face.SetSlightlyTroubled();
                _reactionExpression = _actor.Face.Current;
                _reactionWeight = _actor.Face.CurrentWeight;
                _frownUntil = Time.time + FrownSeconds;
            }
            if (_actor.Gaze != null) _actor.Gaze.LookAtViewer(LookSeconds);
            LastStepDistance = 0f;
            if (_actor.Body == null || seated || _stepping) return false;
            if (!TryFindStep(out Vector3 destination)) return false;
            LastStepDistance = Flat(destination - _actor.transform.position);
            StartCoroutine(StepTo(destination));
            return true;
        }

        bool TryFindStep(out Vector3 destination)
        {
            Vector3 her = _actor.transform.position;
            IPlayerRig rig = _root.Rig;
            Vector3 player = rig != null && rig.Body != null ? rig.Body.position : her - _actor.transform.forward;
            Vector3 away = her - player;
            away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) away = -_actor.transform.forward;
            away.y = 0f;
            away.Normalize();
            float before = Flat(her - player);
            IWalkableArea walkable = LocationRoot.CurrentWalkable;
            foreach (float angle in new[] { 0f, 35f, -35f, 70f, -70f })
            {
                Vector3 dir = Quaternion.AngleAxis(angle, Vector3.up) * away;
                Vector3 candidate = her + dir * StepBackDistance;
                if (_hasAnchor && Flat(candidate - _anchor) > MaxDrift) continue;
                if (Flat(candidate - player) <= before) continue;
                if (walkable != null && !walkable.Contains(candidate)) continue;
                if (BlockedByOthers(candidate)) continue;
                destination = candidate;
                return true;
            }
            destination = her;
            return false;
        }

        bool BlockedByOthers(Vector3 position)
        {
            foreach (KeepOutZone zone in KeepOutZone.ActiveAll)
            {
                if (zone == null || zone == _presence) continue;
                if (zone.HorizontalDistanceTo(position) < zone.KeepOutRadius + OthersClearance) return true;
            }
            return false;
        }

        IEnumerator StepTo(Vector3 destination)
        {
            _stepping = true;
            Transform her = _actor.transform;
            Vector3 start = her.position;
            for (float t = 0f; t < StepBackSeconds && her != null; t += Time.deltaTime)
            {
                her.position = Vector3.Lerp(start, destination, Mathf.SmoothStep(0f, 1f, t / StepBackSeconds));
                yield return null;
            }
            if (her != null) her.position = destination;
            // 記下退開後的位置：下一次評估不會把這一步當成「被重新放好」（退開的上限照樣從原本放好的位置算）
            if (_hasLast) _lastHerPosition = destination;
            _stepping = false;
        }

        void RestoreExpressionIfDue()
        {
            if (!_restoreExpression.HasValue || Time.time < _frownUntil) return;
            if (_actor != null && _actor.Face != null && _actor.Face.Current == _reactionExpression && Mathf.Approximately(_actor.Face.CurrentWeight, _reactionWeight))
                _actor.Face.SetExpression(_restoreExpression.Value, _restoreWeight);
            _restoreExpression = null;
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
    }
}
