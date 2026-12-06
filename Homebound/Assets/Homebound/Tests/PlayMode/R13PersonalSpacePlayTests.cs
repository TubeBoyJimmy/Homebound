using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Player;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// R13 的個人空間（M1b，2026-12-06）：用假的手、頭位置（直接給 PersonalSpaceMonitor.Evaluate 點和時間），在 Boot 場景對真的女主角測：
    /// 手碰到她、頭湊到她臉前 → 信任 −10、有紀錄、皺眉、站著時退開；
    /// 不算的情況：只是靠近、遞她正在等的東西、她移動到不動的手上、用搖桿走路帶著不動的手過去、坐在她隔壁手自然放著；
    /// 同一次停留只算一次。另外檢查裙襬封口（R16）。需要 StreamingAssets/Characters/Heroine.vrm。
    /// </summary>
    public class R13PersonalSpacePlayTests
    {
        GameRoot _root;
        CharacterActor _heroine;
        PersonalSpaceMonitor _monitor;
        float _t;

        [UnitySetUp]
        public IEnumerator LoadBoot()
        {
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.Find(CharacterIds.Heroine) == null && Time.realtimeSinceStartup < deadline)
                yield return null;
            _root = Object.FindAnyObjectByType<GameRoot>();
            _heroine = CharacterActor.Find(CharacterIds.Heroine);
            Assert.IsNotNull(_heroine, "女主角沒有出現（模型或佔位都沒有）");
            Assume.That(!_heroine.IsPlaceholder, "需要 StreamingAssets/Characters/Heroine.vrm（模型檔不進版本控制）");
            _monitor = _root.PersonalSpace;
            Assert.IsNotNull(_monitor, "GameRoot 應該有個人空間的系統");
            _monitor.ReadRig = false; // 只用測試給的點
            if (_heroine.Body.IsSeated) _heroine.Body.StandUp(animate: false);
            // 信任先調到 50，扣 10 才看得出來（數值夾在 0–100）
            _root.State.Relationships.Apply(CharacterIds.Heroine, new RelationshipDelta(trust: 50), ChangeSource.Debug, "【自動測試】起始信任");
            // 玩家站在她正前方 1.3 公尺
            Vector3 front = _heroine.transform.position + _heroine.transform.forward * 1.3f;
            _root.PlayerController.transform.position = new Vector3(front.x, 0f, front.z);
            _t = 100f;
            yield return null;
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            PassengerCrowd.DensityOverride = null;
        }

        int Trust => _root.State.Relationships.Get(CharacterIds.Heroine).trust;
        Vector3 ToPlayer
        {
            get
            {
                Vector3 d = _root.PlayerController.transform.position - _heroine.transform.position;
                d.y = 0f;
                return d.normalized;
            }
        }

        /// <summary>她軀幹中段朝向玩家那一面的表面（往裡 inset 公尺）。</summary>
        Vector3 TorsoSurface(float inset = 0.01f)
        {
            CharacterBodyVolume volume = new CharacterBodyVolume(_heroine.transform, _heroine.Body.Animator);
            volume.Refresh();
            BodyCapsule torso = volume.Capsules.First(c => c.Region == BodyRegion.Torso);
            Vector3 mid = (torso.A + torso.B) / 2f;
            return mid + ToPlayer * (torso.Radius - inset);
        }

        Vector3 HeadCenter()
        {
            Transform head = _heroine.Body.Animator.GetBoneTransform(HumanBodyBones.Head);
            return head.position + head.up * CharacterBodyVolume.HeadCenterAboveBone;
        }

        static PlayerReachPoint Point(ReachPart part, Vector3 world, Vector3 tracked, IGrabbable held = null)
            => new PlayerReachPoint(part, world, tracked, held);

        /// <summary>同一個點停 seconds 秒（每 1/60 秒評估一次；追蹤空間的位置不動）。</summary>
        void Hold(ReachPart part, Vector3 world, float seconds, IGrabbable held = null, Vector3? tracked = null)
        {
            for (float s = 0f; s < seconds; s += 1f / 60f)
            {
                _t += 1f / 60f;
                _monitor.Evaluate(new[] { Point(part, world, tracked ?? world, held) }, _t);
            }
        }

        /// <summary>玩家自己把手或頭從 from 移到 to（追蹤空間的位置跟著動），花 seconds 秒。</summary>
        void Move(ReachPart part, Vector3 from, Vector3 to, float seconds, IGrabbable held = null)
        {
            int steps = Mathf.Max(2, Mathf.RoundToInt(seconds * 60f));
            for (int i = 1; i <= steps; i++)
            {
                _t += 1f / 60f;
                Vector3 p = Vector3.Lerp(from, to, (float)i / steps);
                _monitor.Evaluate(new[] { Point(part, p, p, held) }, _t);
            }
        }

        /// <summary>
        /// 手從 0.5 m 外伸過來碰到她的軀幹、停 0.3 秒：信任 −10、有一筆紀錄；站著的她露出稍微困擾的表情（你 2026-12-06 決定）、往後退開，
        /// 幾秒後表情換回原本的。
        /// </summary>
        [UnityTest]
        public IEnumerator HandTouchingHer_DropsTrust_Records_LooksTroubled_AndSheStepsBack()
        {
            int trust = Trust;
            FaceExpression faceBefore = _heroine.Face.Current;
            float weightBefore = _heroine.Face.CurrentWeight;
            int changes = _root.State.Relationships.Changes.Count;
            Vector3 herBefore = _heroine.transform.position;
            float playerDistance = Flat(herBefore - _root.PlayerController.transform.position);
            Vector3 touch = TorsoSurface();
            Vector3 start = touch + ToPlayer * 0.5f;
            Hold(ReachPart.RightHand, start, 0.6f);
            Move(ReachPart.RightHand, start, touch, 0.4f);
            Hold(ReachPart.RightHand, touch, 0.3f, tracked: touch);

            Assert.AreEqual(1, _monitor.IncidentCount, "手碰到她：算一次");
            Assert.AreEqual(ReachPart.RightHand, _monitor.LastPart);
            Assert.AreEqual(trust - ContentRules.TrustPenaltyForUninvitedContact, Trust, "信任 −10");
            RelationshipChange last = _root.State.Relationships.Changes.Last();
            Assert.AreEqual(changes + 1, _root.State.Relationships.Changes.Count, "留下一筆紀錄");
            Assert.AreEqual(ChangeSource.BoundaryViolation, last.Source, "紀錄的來源是未經邀請的接觸（R12：只能下降）");
            StringAssert.Contains("R13", last.Reason);
            FaceExpression troubled = _heroine.Face.Supports(FaceExpression.Sad) ? FaceExpression.Sad : FaceExpression.Angry;
            Assert.AreEqual(troubled, _heroine.Face.Current, "站著：稍微困擾（難過的表情）");
            Assert.AreEqual(CharacterFace.SlightlyTroubledWeight, _heroine.Face.CurrentWeight, 1e-4f, "只用一半的強度（稍微）");

            yield return WaitSeconds(PersonalSpaceMonitor.StepBackSeconds + 0.2f);
            Vector3 herAfter = _heroine.transform.position;
            Assert.Greater(Flat(herAfter - herBefore), 0.25f, "她往後退開");
            Assert.Greater(Flat(herAfter - _root.PlayerController.transform.position), playerDistance, "是離開你的方向");
            Assert.Less(Flat(herAfter - herBefore), PersonalSpaceMonitor.MaxDrift + 1e-3f, "退開的距離有上限");

            yield return WaitSeconds(0.3f);
            Assert.AreEqual(CharacterFace.SlightlyTroubledWeight, _heroine.Face.WeightOf(troubled), 0.02f, "表情送給模型的強度是一半");
            yield return WaitSeconds(PersonalSpaceMonitor.FrownSeconds);
            Assert.AreEqual(faceBefore, _heroine.Face.Current, "幾秒後換回原本的表情");
            Assert.AreEqual(weightBefore, _heroine.Face.CurrentWeight);
        }

        /// <summary>手只是靠近（離她的身體 6 公分）、停很久：不算。</summary>
        [UnityTest]
        public IEnumerator HandNearButNotTouching_DoesNotCount()
        {
            int trust = Trust;
            Vector3 near = TorsoSurface(inset: -0.06f);
            Vector3 start = near + ToPlayer * 0.5f;
            Hold(ReachPart.RightHand, start, 0.6f);
            Move(ReachPart.RightHand, start, near, 0.4f);
            Hold(ReachPart.RightHand, near, 2f, tracked: near);
            Assert.AreEqual(0, _monitor.IncidentCount, "沒碰到不算（滿員車廂裡手一定會在別人附近，U10）");
            Assert.AreEqual(trust, Trust);
            yield return null;
        }

        /// <summary>頭湊到她臉前 25 公分、停 0.4 秒：算一次（頭）。</summary>
        [UnityTest]
        public IEnumerator HeadLeaningIntoHerFace_Counts()
        {
            Vector3 face = HeadCenter();
            Vector3 far = face + ToPlayer * 0.8f;
            Vector3 close = face + ToPlayer * 0.25f;
            Hold(ReachPart.Head, far, 0.6f);
            Move(ReachPart.Head, far, close, 0.5f);
            Hold(ReachPart.Head, close, 0.4f, tracked: close);
            Assert.AreEqual(1, _monitor.IncidentCount, "頭湊到她臉前：算一次");
            Assert.AreEqual(ReachPart.Head, _monitor.LastPart);
            yield return null;
        }

        /// <summary>拿著她正在等的東西伸過去、碰到她：是遞東西，不算；她不收的東西照樣算。</summary>
        [UnityTest]
        public IEnumerator OfferingAnItemSheIsWaitingFor_DoesNotCount_ButAnUnwantedOneDoes()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "【自動測試】她在等的東西";
            go.transform.localScale = Vector3.one * 0.05f;
            go.AddComponent<Rigidbody>().isKinematic = true;
            var item = go.AddComponent<PickupItem>();
            var presence = _heroine.GetComponent<CharacterPresence>();
            presence.Receiver = new AcceptAll();
            try
            {
                Vector3 touch = TorsoSurface();
                Vector3 start = touch + ToPlayer * 0.5f;
                Hold(ReachPart.RightHand, start, 0.6f, item);
                Move(ReachPart.RightHand, start, touch, 0.4f, item);
                Hold(ReachPart.RightHand, touch, 1f, item, touch);
                Assert.AreEqual(0, _monitor.IncidentCount, "遞她正在等的東西：不算");

                presence.Receiver = null; // 她現在不收任何東西
                Move(ReachPart.RightHand, touch, start, 0.3f, item);
                Hold(ReachPart.RightHand, start, 0.6f, item);
                Move(ReachPart.RightHand, start, touch, 0.4f, item);
                Hold(ReachPart.RightHand, touch, 0.3f, item, touch);
                Assert.AreEqual(1, _monitor.IncidentCount, "拿著她不收的東西碰她：照樣算");
            }
            finally
            {
                presence.Receiver = null;
                Object.Destroy(go);
            }
            yield return null;
        }

        /// <summary>手不動、她移到手上（被重新放好）：不算。</summary>
        [UnityTest]
        public IEnumerator SheMovesOntoAStillHand_DoesNotCount()
        {
            Vector3 hand = _heroine.transform.position + ToPlayer * 0.45f + Vector3.up * 1.1f;
            Hold(ReachPart.RightHand, hand, 1f);
            // 她被放到手的位置（手在她胸前）
            Vector3 her = _heroine.transform.position + ToPlayer * 0.45f;
            _heroine.transform.position = her;
            Hold(ReachPart.RightHand, hand, 2f);
            Assert.AreEqual(0, _monitor.IncidentCount, "是她移動、不是你移動：不算");
            yield return null;
        }

        /// <summary>手在追蹤空間裡不動（手把放著），用搖桿走路帶過去碰到她：不算（不是你自己伸手）。</summary>
        [UnityTest]
        public IEnumerator StillHandCarriedByWalking_DoesNotCount()
        {
            Vector3 touch = TorsoSurface();
            Vector3 start = touch + ToPlayer * 0.6f;
            Vector3 tracked = new Vector3(0.2f, 1.0f, 0.3f);
            Hold(ReachPart.RightHand, start, 0.6f, tracked: tracked);
            int steps = 30;
            for (int i = 1; i <= steps; i++)
            {
                _t += 1f / 60f;
                _monitor.Evaluate(new[] { Point(ReachPart.RightHand, Vector3.Lerp(start, touch, (float)i / steps), tracked) }, _t);
            }
            Hold(ReachPart.RightHand, touch, 1f, tracked: tracked);
            Assert.AreEqual(0, _monitor.IncidentCount, "手把沒有動、是走路帶過去的：不算");
            yield return null;
        }

        /// <summary>同一次停留只算一次；離開、過了間隔再伸進去，算第二次。</summary>
        [UnityTest]
        public IEnumerator OneStayCountsOnce_AndANewEntryCountsAgain()
        {
            Vector3 touch = TorsoSurface();
            Vector3 start = touch + ToPlayer * 0.5f;
            Hold(ReachPart.LeftHand, start, 0.6f);
            Move(ReachPart.LeftHand, start, touch, 0.4f);
            Hold(ReachPart.LeftHand, touch, 3f, tracked: touch);
            Assert.AreEqual(1, _monitor.IncidentCount, "停很久也只算一次");
            yield return WaitSeconds(PersonalSpaceMonitor.StepBackSeconds + 0.2f);
            // 她退開了：從新的位置再伸一次
            touch = TorsoSurface();
            start = touch + ToPlayer * 0.5f;
            Hold(ReachPart.LeftHand, start, PersonalSpaceMonitor.GraceSeconds + 0.6f);
            Move(ReachPart.LeftHand, start, touch, 0.4f);
            Hold(ReachPart.LeftHand, touch, 0.3f, tracked: touch);
            Assert.AreEqual(2, _monitor.IncidentCount, "離開再伸進去：算第二次");
        }

        /// <summary>
        /// 坐在她隔壁（U16 開放）：頭照坐著的高度、兩隻手自然放（放在自己腿上、放在兩個座位中間的椅面上），還有一點自然的晃動，
        /// 左右兩邊的座位都不算（2026-12-06 顧問提醒要測手）。
        /// </summary>
        [UnityTest]
        public IEnumerator SittingNextToHer_HeadAndHandsAtRest_DoNotCount_OnBothSides()
        {
            SeatSpot[] seats = Object.FindObjectsByType<SeatSpot>();
            SeatSpot herSeat = seats.Where(s => !s.IsOccupied && Beside(s, seats).Count == 2)
                .OrderBy(s => Vector3.Distance(s.SeatCenter, _root.Location.transform.position)).FirstOrDefault();
            Assume.That(herSeat != null, "找不到左右都有座位的位子");
            _heroine.Body.SitOn(herSeat, animate: false);
            yield return WaitSeconds(0.5f);
            _t += 5f;
            float headHeight = HeadCenter().y;
            foreach (SeatSpot side in Beside(herSeat, seats))
            {
                Vector3 between = (side.SeatCenter + herSeat.SeatCenter) / 2f;
                Vector3 fwd = side.FacingDirection;
                Vector3 head = new Vector3(side.SeatCenter.x, headHeight, side.SeatCenter.z);
                Vector3 lap = side.SeatCenter + fwd * 0.2f + Vector3.up * 0.12f;
                Vector3 onSeat = between + Vector3.up * 0.04f;
                for (float s = 0f; s < 3f; s += 1f / 60f)
                {
                    _t += 1f / 60f;
                    Vector3 sway = new Vector3(Mathf.Sin(s * 3f), Mathf.Sin(s * 2.3f) * 0.5f, Mathf.Cos(s * 2.7f)) * 0.03f;
                    _monitor.Evaluate(new[]
                    {
                        Point(ReachPart.Head, head + sway, head + sway),
                        Point(ReachPart.LeftHand, lap + sway, lap + sway),
                        Point(ReachPart.RightHand, onSeat + sway, onSeat + sway),
                    }, _t);
                }
            }
            Assert.AreEqual(0, _monitor.IncidentCount, "坐在她隔壁、手自然放著：不算");

            // 對照：同樣坐在隔壁，手伸過去碰她的大腿，要算（證明上面的 0 不是因為坐著就什麼都不算）
            Transform knee = _heroine.Body.Animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            Transform hip = _heroine.Body.Animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            Vector3 thigh = (knee.position + hip.position) / 2f + Vector3.up * (CharacterBodyVolume.ThighRadius - 0.01f);
            Vector3 above = thigh + Vector3.up * 0.4f;
            Hold(ReachPart.RightHand, above, 0.6f);
            Move(ReachPart.RightHand, above, thigh, 0.4f);
            Hold(ReachPart.RightHand, thigh, 0.3f, tracked: thigh);
            Assert.AreEqual(1, _monitor.IncidentCount, "對照：手伸過去碰她的大腿，要算");
            Assert.AreEqual(FaceExpression.Angry, _heroine.Face.Current, "坐著：皺眉");
            Assert.AreEqual(1f, _heroine.Face.CurrentWeight, "皺眉是完整的表情");
            Assert.AreEqual(0f, _monitor.LastStepDistance, "坐著不退開");
            Assert.IsTrue(_heroine.Body.IsSeated, "照樣坐著");
        }

        /// <summary>R16：她身上有裙襬封口；公共場合顯示，端莊模式關掉（你的 Private 地點）時不顯示。</summary>
        [UnityTest]
        public IEnumerator SkirtHemCap_FollowsPublicModesty()
        {
            var cap = _heroine.GetComponent<SkirtHemCap>();
            Assert.IsNotNull(cap, "她有裙襬封口");
            Assert.Greater(cap.LoopCount, 8, "找到裙襬那一圈");
            yield return null;
            Assert.IsTrue(cap.Visible, "公共場合：顯示");
            Assert.Greater(cap.CapMesh.bounds.size.x, 0.1f, "封口有實際的大小");
            _heroine.Body.PublicModesty = false;
            yield return null;
            Assert.IsFalse(cap.Visible, "端莊模式關掉：不顯示");
            _heroine.Body.PublicModesty = true;
            yield return null;
            Assert.IsTrue(cap.Visible);
        }

        /// <summary>她不在場（物件停用，例如換到她不在的地點）時，裙襬封口跟著消失，不會留在原地（2026-12-06 顧問提醒）。</summary>
        [UnityTest]
        public IEnumerator SkirtHemCap_DisappearsWhenSheIsHidden()
        {
            var cap = _heroine.GetComponent<SkirtHemCap>();
            yield return null;
            Assert.IsTrue(cap.Visible);
            _heroine.gameObject.SetActive(false);
            yield return null;
            Assert.IsFalse(cap.Visible, "她不在場：封口也不在");
            Assert.IsFalse(Object.FindObjectsByType<MeshRenderer>().Any(r => r.name == "SkirtHemCap" && r.gameObject.activeInHierarchy), "場景裡沒有留下封口");
            _heroine.gameObject.SetActive(true);
            yield return null;
            yield return null;
            Assert.IsTrue(cap.Visible, "她回來：封口也回來");
        }

        /// <summary>她的身體形狀有一段「臀部到下襬」的裙子（VR 的變黑保護、R13 碰到裙子用），大小照實際的下襬。</summary>
        [UnityTest]
        public IEnumerator BodyVolume_IncludesTheSkirt()
        {
            yield return null;
            var cap = _heroine.GetComponent<SkirtHemCap>();
            Assert.IsTrue(cap.HasShape);
            Assert.That(cap.HemRadius, Is.InRange(0.08f, 0.3f), "下襬的平均半徑合理");
            var volume = new CharacterBodyVolume(_heroine.transform, _heroine.Body.Animator);
            volume.Refresh();
            Assert.IsTrue(volume.Capsules.Any(c => c.Region == BodyRegion.Skirt), "有裙子那一段");
            Assert.Less(volume.SurfaceDistance(cap.HemCentre, out BodyRegion region), 0f, "下襬的中心在身體形狀裡面");
        }

        static List<SeatSpot> Beside(SeatSpot herSeat, SeatSpot[] all)
        {
            var list = new List<SeatSpot>();
            foreach (SeatSpot s in all)
            {
                if (s == herSeat || Vector3.Dot(s.FacingDirection, herSeat.FacingDirection) < 0.9f) continue;
                Vector3 d = s.SeatCenter - herSeat.SeatCenter;
                d.y = 0f;
                if (d.magnitude > 0.3f && d.magnitude < 0.65f && Mathf.Abs(Vector3.Dot(d.normalized, herSeat.FacingDirection)) < 0.3f) list.Add(s);
            }
            return list;
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        static IEnumerator WaitSeconds(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end) yield return null;
        }

        sealed class AcceptAll : IItemReceiver
        {
            public bool Accepts(IGrabbable item, out string reason)
            {
                reason = null;
                return true;
            }

            public void OnReceived(IGrabbable item) { }
        }
    }
}
