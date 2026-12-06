using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Events;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Save;
using Homebound.VR;

namespace Homebound.Tests.VR
{
    /// <summary>
    /// 她出現在 VR 裡（2026-12-06）：視線看頭盔；手伸進她的身體 → R13（信任 −10、她退開）；頭盔進到她身體裡 → 她虛化（原本是整個變黑）；
    /// E1 在 VR 從頭玩到尾：用手撿起員工證、把手伸向她遞過去（遞的時候手離她 10 公分，不算侵入）、選項、結束。
    /// 都用假的 XR，不會開 SteamVR。需要 StreamingAssets/Characters/Heroine.vrm。
    /// </summary>
    public class VrHeroineTests
    {
        FakeXrSession _session;
        GameRoot _root;
        VrPlayerRig _rig;
        CharacterActor _heroine;

        VrHand Right => _rig.RightHand;
        Transform Head => _rig.Camera.transform;

        [UnitySetUp]
        public IEnumerator LoadVrScene()
        {
            VrTestUtil.UseDefaultComfort();
            SaveSlot.PathOverride = System.IO.Path.Combine(Application.temporaryCachePath, "【自動測試】vr_heroine_" + System.Guid.NewGuid().ToString("N") + ".json");
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            _session = new FakeXrSession();
            yield return VrTestUtil.LoadVrScene(_session);
            _root = VrTestUtil.Root();
            _rig = (VrPlayerRig)_root.Rig;
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.Find(CharacterIds.Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            _heroine = CharacterActor.Find(CharacterIds.Heroine);
            Assert.IsNotNull(_heroine, "VR 場景也有她");
            Assume.That(!_heroine.IsPlaceholder, "需要 StreamingAssets/Characters/Heroine.vrm（模型檔不進版本控制）");
            if (_heroine.Body.IsSeated) _heroine.Body.StandUp(animate: false);
            VrTestUtil.TakeOverPoses(_rig);
            Head.localPosition = new Vector3(0f, 1.6f, 0f);
            Head.localRotation = Quaternion.identity;
            _root.State.Relationships.Apply(CharacterIds.Heroine, new RelationshipDelta(trust: 50), ChangeSource.Debug, "【自動測試】起始信任");
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            if (SaveSlot.PathOverride != null && System.IO.File.Exists(SaveSlot.PathOverride)) System.IO.File.Delete(SaveSlot.PathOverride);
            SaveSlot.PathOverride = null;
            VrTestUtil.RestoreComfort();
            VrBootstrap.SessionOverride = null;
            PassengerCrowd.DensityOverride = null;
        }

        int Trust => _root.State.Relationships.Get(CharacterIds.Heroine).trust;

        /// <summary>你站到她正前方 distance 公尺、面向她（頭盔的水平位置），等傳送之後的不算時間過去。</summary>
        IEnumerator StandInFrontOfHer(float distance)
        {
            Vector3 her = _heroine.transform.position;
            Vector3 spot = her + _heroine.transform.forward * distance;
            _rig.PlaceAt(new Vector3(spot.x, her.y, spot.z), Quaternion.LookRotation(-_heroine.transform.forward, Vector3.up));
            yield return WaitSeconds(PersonalSpaceMonitor.GraceSeconds + 0.2f);
        }

        Vector3 TorsoMid()
        {
            Animator a = _heroine.Body.Animator;
            Vector3 hips = a.GetBoneTransform(HumanBodyBones.Hips).position;
            Transform chestBone = a.GetBoneTransform(HumanBodyBones.UpperChest) ?? a.GetBoneTransform(HumanBodyBones.Chest);
            return (hips + chestBone.position) / 2f;
        }

        /// <summary>手從 from 移到 to，每一幀移一點，花 seconds 秒（手指向 to 的前方）。</summary>
        IEnumerator MoveHand(VrHand hand, Vector3 from, Vector3 to, float seconds, Vector3 lookAt)
        {
            float start = Time.time;
            while (Time.time - start < seconds)
            {
                float k = (Time.time - start) / seconds;
                Vector3 p = Vector3.Lerp(from, to, k);
                VrTestUtil.PointHand(hand, p, lookAt);
                yield return null;
            }
            VrTestUtil.PointHand(hand, to, lookAt);
            yield return null;
        }

        static IEnumerator WaitSeconds(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end) yield return null;
        }

        /// <summary>VR 選單的「開始事件：E1 員工證」：用手把指著按扳機，事件開始、選單關掉；事件進行中這一行不能按。</summary>
        [UnityTest]
        public IEnumerator MenuEventRow_StartsE1_AndClosesTheMenu()
        {
            _rig.ToggleMenu();
            yield return null;
            Vector3 row = _rig.Menu.ItemCenter(VrMenu.Events);
            VrTestUtil.PointHand(Right, row + (Head.position - row).normalized * 0.4f, row);
            yield return null;
            Right.TriggerDown();
            yield return null;
            Assert.IsInstanceOf<E1DroppedBadge>(_root.Events.ActiveScript, "選單開始了 E1：" + _rig.Menu.LastMessage);
            Assert.IsFalse(_rig.Menu.IsOpen, "開始事件後選單關掉");

            _rig.ToggleMenu();
            yield return null;
            row = _rig.Menu.ItemCenter(VrMenu.EventRelationship);
            VrTestUtil.PointHand(Right, row + (Head.position - row).normalized * 0.4f, row);
            yield return null;
            Right.TriggerDown();
            yield return null;
            Assert.IsInstanceOf<E1DroppedBadge>(_root.Events.ActiveScript, "事件進行中，不會再開始別的事件");
            VrTestUtil.AssertXrNotStarted("選單開始事件");
        }

        [UnityTest]
        public IEnumerator SheIsInVr_LooksAtTheHeadset_AndHasTheHemCap()
        {
            Assert.IsTrue(_heroine.isActiveAndEnabled, "她在場");
            Assert.AreSame(Head, _heroine.Gaze.Viewer, "她的視線看頭盔的鏡頭");
            Assert.IsNotNull(_root.PersonalSpace.Volume, "個人空間在看她");
            var cap = _heroine.GetComponent<SkirtHemCap>();
            Assert.IsNotNull(cap);
            yield return null;
            Assert.IsTrue(cap.Visible, "公共場合：裙襬封口顯示");
            VrTestUtil.AssertXrNotStarted("VR 場景有她");
        }

        /// <summary>VR 的手（照著手把動）伸進她的身體：算一次 R13，信任 −10，她退開。</summary>
        [UnityTest]
        public IEnumerator PushingAHandIntoHer_CountsOnce_AndSheStepsBack()
        {
            yield return StandInFrontOfHer(1.0f);
            int trust = Trust;
            Vector3 herBefore = _heroine.transform.position;
            Vector3 toYou = (Head.position - TorsoMid());
            toYou.y = 0f;
            toYou.Normalize();
            Vector3 touch = TorsoMid() + toYou * (CharacterBodyVolume.TorsoRadius - 0.02f);
            Vector3 start = touch + toYou * 0.5f;
            VrTestUtil.PointHand(Right, start, touch);
            yield return WaitSeconds(0.6f);
            yield return MoveHand(Right, start, touch, 0.4f, touch - toYou);
            yield return WaitSeconds(0.4f);
            Assert.AreEqual(1, _root.PersonalSpace.IncidentCount, "手伸進她的身體：算一次");
            Assert.AreEqual(Homebound.Runtime.Player.ReachPart.RightHand, _root.PersonalSpace.LastPart);
            Assert.AreEqual(trust - ContentRules.TrustPenaltyForUninvitedContact, Trust);
            yield return WaitSeconds(PersonalSpaceMonitor.StepBackSeconds + 0.2f);
            Assert.Greater(VrTestUtil.Flat(_heroine.transform.position, herBefore), 0.25f, "她退開了");
            VrTestUtil.AssertXrNotStarted("R13");
        }

        /// <summary>
        /// 虛化的範圍（虛化==true，2026-12-06 原本是變黑）：頭貼著她的小腿、趴在她面前的地上、在她身體裡 → 完全看不到；
        /// 平常的位置淡出一定是 0（只往外多淡出 10 cm，不影響原本看得到的地方）：站在 0.6 m 外、E1 對話的距離、
        /// 蹲在 0.9 m 和 0.6 m 外（頭高 0.6–0.7 m）、坐在她隔壁、她對面的座位（2026-12-06 顧問提醒）。
        /// </summary>
        [UnityTest]
        public IEnumerator FadeRule_OnlyForBodyLegsAndFloorPeeking_ZeroAtNormalSpots()
        {
            yield return null;
            CharacterBodyVolume volume = _root.PersonalSpace.Volume;
            Assert.IsNotNull(volume);
            volume.Refresh();
            Transform her = _heroine.transform;
            Vector3 fwd = her.forward;
            fwd.y = 0f;
            fwd.Normalize();
            Vector3 floor = her.position;
            AssertNoFade(volume, floor + fwd * 0.6f + Vector3.up * 1.6f, "站在 0.6 m 外");
            AssertNoFade(volume, floor + fwd * 0.9f + Vector3.up * 1.6f, "E1 對話的距離（0.9 m）");
            AssertNoFade(volume, floor + fwd * 0.9f + Vector3.up * 0.7f, "蹲在 0.9 m 外、頭高 0.7 m（撿東西）");
            AssertNoFade(volume, floor + fwd * 0.6f + Vector3.up * 0.6f, "蹲在 0.6 m 外、頭高 0.6 m");
            Animator a = _heroine.Body.Animator;
            Vector3 shin = (a.GetBoneTransform(HumanBodyBones.LeftLowerLeg).position + a.GetBoneTransform(HumanBodyBones.LeftFoot).position) / 2f;
            Assert.IsTrue(VrBodyClipGuard.InsideZone(volume, shin + fwd * 0.15f), "頭貼著她的小腿：完全看不到");
            Assert.IsTrue(VrBodyClipGuard.InsideZone(volume, floor + fwd * 0.5f + Vector3.up * 0.1f), "趴在她面前的地上：完全看不到");
            Vector3 torso = (a.GetBoneTransform(HumanBodyBones.Hips).position + a.GetBoneTransform(HumanBodyBones.Chest).position) / 2f;
            Assert.IsTrue(VrBodyClipGuard.InsideZone(volume, torso), "在她身體裡：完全看不到");
            Assert.AreEqual(1f, VrBodyClipGuard.TargetFade(volume, torso));
            // 胸口前面、剛好在範圍外面一點點：部分淡出（肚子前面不行：離大腿根部不到 30 cm，算「頭貼到她腿邊」）
            Transform chestBone = a.GetBoneTransform(HumanBodyBones.UpperChest) ?? a.GetBoneTransform(HumanBodyBones.Chest);
            float edge = VrBodyClipGuard.TargetFade(volume, chestBone.position + fwd * (CharacterBodyVolume.TorsoRadius + VrBodyClipGuard.Margin + VrBodyClipGuard.FadeRamp * 0.5f));
            Assert.Greater(edge, 0f, "範圍外 5 cm：開始淡");
            Assert.Less(edge, 1f, "範圍外 5 cm：還看得到一部分");

            // 坐著：坐在她隔壁、她對面座位的頭都不淡
            SeatSpot[] seats = Object.FindObjectsByType<SeatSpot>();
            SeatSpot herSeat = seats.Where(s => !s.IsOccupied && seats.Any(o => o != s && IsBeside(s, o)))
                .OrderBy(s => Vector3.Distance(s.SeatCenter, her.position)).FirstOrDefault();
            Assume.That(herSeat != null, "找不到旁邊有座位的位子");
            SeatSpot beside = seats.First(o => o != herSeat && IsBeside(herSeat, o));
            _heroine.Body.SitOn(herSeat, animate: false);
            yield return null;
            yield return null;
            volume = _root.PersonalSpace.Volume;
            volume.Refresh();
            Transform head = a.GetBoneTransform(HumanBodyBones.Head);
            float seatedHeadY = head.position.y + 0.08f;
            Vector3 besideHead = new Vector3(beside.SeatCenter.x, seatedHeadY, beside.SeatCenter.z);
            AssertNoFade(volume, besideHead, "坐在她隔壁");
            SeatSpot opposite = seats.Where(o => Vector3.Dot(o.FacingDirection, herSeat.FacingDirection) < -0.9f)
                .OrderBy(o => Vector3.Distance(o.SeatCenter, herSeat.SeatCenter)).FirstOrDefault();
            if (opposite != null)
                AssertNoFade(volume, new Vector3(opposite.SeatCenter.x, seatedHeadY, opposite.SeatCenter.z), "她對面的座位");
        }

        static void AssertNoFade(CharacterBodyVolume volume, Vector3 head, string where)
        {
            Assert.IsFalse(VrBodyClipGuard.InsideZone(volume, head), where + "：不在範圍裡");
            Assert.AreEqual(0f, VrBodyClipGuard.TargetFade(volume, head), where + "：完全不淡");
        }

        static bool IsBeside(SeatSpot a, SeatSpot b)
        {
            if (Vector3.Dot(a.FacingDirection, b.FacingDirection) < 0.9f) return false;
            Vector3 d = b.SeatCenter - a.SeatCenter;
            d.y = 0f;
            return d.magnitude > 0.3f && d.magnitude < 0.65f && Mathf.Abs(Vector3.Dot(d.normalized, a.FacingDirection)) < 0.3f;
        }

        /// <summary>
        /// 頭盔走進她的身體：這一幀她就完全看不到（她底下所有的 Renderer 都不畫），頭盔的畫面照常（不再變黑）；
        /// 離開後慢慢回來（<see cref="VrBodyClipGuard.ReappearSeconds"/>），中途是網點式的部分淡出。
        /// </summary>
        [UnityTest]
        public IEnumerator HeadInsideHerBody_SheFadesOut_NotTheHeadset_AndComesBack()
        {
            VrBodyClipGuard guard = _rig.BodyClipGuard;
            Assert.IsNotNull(guard);
            CharacterFade fade = _heroine.GetComponent<CharacterFade>();
            Assert.IsNotNull(fade, "她載入時就掛了虛化");
            Assert.IsTrue(fade.SupportsPartialFade, "她的材質都換成會淡出的版本");
            int mask = _rig.Camera.cullingMask;
            CameraClearFlags flags = _rig.Camera.clearFlags;
            Assert.IsFalse(guard.IsHidden);
            Head.position = TorsoMid();
            yield return null;
            Assert.IsTrue(guard.IsHidden, "頭在她身體裡：她完全看不到");
            Assert.IsTrue(fade.IsHidden);
            Renderer[] renderers = _heroine.GetComponentsInChildren<Renderer>(true);
            Assert.IsTrue(renderers.Length > 0);
            Assert.IsTrue(renderers.All(r => r.forceRenderingOff), "她身上每一個東西都不畫（含裙襬封口）");
            Assert.AreEqual(mask, _rig.Camera.cullingMask, "頭盔的畫面照常（不再變黑）");
            Assert.AreEqual(flags, _rig.Camera.clearFlags);

            Head.position = TorsoMid() + _heroine.transform.forward * 1.2f + Vector3.up * 0.4f;
            yield return null;
            Assert.Less(guard.CurrentFade, 1f, "離開：開始回來");
            Assert.IsTrue(renderers.All(r => r == null || !r.forceRenderingOff), "部分淡出時照常畫（網點）");
            yield return WaitSeconds(VrBodyClipGuard.ReappearSeconds + 0.2f);
            Assert.AreEqual(0f, guard.CurrentFade, "完全回來");
            Assert.AreEqual(0f, fade.Fade);
            foreach (Material m in fade.ModelMaterials)
                Assert.AreEqual(0f, m.GetFloat(CharacterFade.FadeId), m.name + "：淡出歸零");
        }

        /// <summary>她完全看不到的時候按 F12 換成桌面：VR 的保護不在了，她要馬上回來（不能一直看不到）。</summary>
        [UnityTest]
        public IEnumerator ToggleToDesktop_WhileSheIsHidden_SheComesBack()
        {
            Head.position = TorsoMid();
            yield return null;
            CharacterFade fade = _heroine.GetComponent<CharacterFade>();
            Assert.IsTrue(fade.IsHidden, "頭在她身體裡：她完全看不到");
            Assert.IsTrue(_root.TryTogglePlayerMode(out string why), why);
            yield return null;
            yield return null;
            Assert.IsFalse(_root.IsVr);
            Assert.AreEqual(0f, fade.Fade, "換成桌面：她回來");
            Assert.IsTrue(_heroine.GetComponentsInChildren<Renderer>(true).All(r => !r.forceRenderingOff), "每一個東西都照常畫");
        }

        /// <summary>
        /// E1 在 VR 從頭玩到尾：她掉了員工證 → 你的右手伸到地上的員工證、按握把撿起來 → 把手伸向她、停 0.5 秒遞過去
        /// （手停在離她身體約 10 公分，不算 R13）→ 她收下、對話、選項 → 事件結束。
        /// </summary>
        [UnityTest]
        public IEnumerator E1_InVr_GrabTheBadge_HandItOver_WithoutAnR13Incident()
        {
            _root.State.Relationships.SetMood(CharacterIds.Heroine, Mood.Neutral);
            Assert.IsTrue(_root.Events.TryStartIgnoringChance(E1DroppedBadge.EventId, out string whyNot), whyNot);
            var e1 = _root.Events.ActiveScript as E1DroppedBadge;
            Assert.IsNotNull(e1);
            yield return WaitSeconds(1.5f);
            var badge = e1.Badge;
            Assert.Less(badge.transform.position.y, 0.1f, "員工證掉到地上");

            // 站到她前方 0.9 m（她的範圍外），右手伸到地上的員工證、按握把撿起來
            yield return StandInFrontOfHer(0.9f);
            Vector3 onFloor = badge.transform.position;
            Vector3 reachForward = (onFloor - Head.position);
            reachForward.y = 0f;
            reachForward = reachForward.normalized;
            yield return MoveHand(Right, Head.position + Vector3.down * 0.5f + reachForward * 0.3f, onFloor + Vector3.up * 0.04f, 0.4f, onFloor + Vector3.down * 0.3f + reachForward * 0.3f);
            IntentResult? grab = Right.GripDown();
            Assert.IsTrue(grab.HasValue && grab.Value.Accepted, "撿得起地上的員工證：" + (grab.HasValue ? grab.Value.ToString() : "沒有意圖"));
            Assert.AreSame(badge, _root.Router.HeldIn(HandSide.Right));

            // 把手伸向她：手停在她胸前、離身體約 10 公分，等「遞給她」
            Vector3 toYou = Head.position - TorsoMid();
            toYou.y = 0f;
            toYou.Normalize();
            Vector3 nearHer = TorsoMid() + toYou * (CharacterBodyVolume.TorsoRadius + 0.10f) + Vector3.up * 0.1f;
            yield return MoveHand(Right, Right.transform.position, nearHer, 0.4f, TorsoMid());
            float deadline = Time.time + 2f;
            while (!e1.Returned && Time.time < deadline) yield return null;
            Assert.IsTrue(e1.Returned, "把手伸向她停 0.5 秒：她收下員工證");
            Assert.AreEqual(0, _root.PersonalSpace.IncidentCount, "遞東西的時候手靠近她：不算 R13");

            // 對話用 VR 的操作：台詞按扳機繼續；出現選項時用手把指著「點頭」那一行按扳機
            VrDialoguePanel panel = _rig.Dialogue;
            DialogueView view = panel.View;
            var seen = new List<string>();
            deadline = Time.realtimeSinceStartup + 20f;
            bool chose = false;
            while (_root.State.ActiveEvent != null && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                if (!_rig.DialogueActive) continue;
                if (view.IsChoosing && !chose)
                {
                    yield return null; // 選項出現的那一幀不能選
                    int index = view.Options.ToList().FindIndex(o => o.Contains("點頭"));
                    if (index < 0) index = view.Options.Count - 1;
                    Vector3 option = panel.OptionCenter(index);
                    VrTestUtil.PointHand(Right, option + (Head.position - option).normalized * 0.4f, option);
                    yield return null;
                    Right.TriggerDown();
                    chose = true;
                }
                else if (view.IsShowingLine)
                {
                    string line = view.Text;
                    Right.TriggerDown();
                    if (seen.Count == 0 || seen[seen.Count - 1] != line) seen.Add(line);
                    yield return null;
                }
            }
            Assert.IsNull(_root.State.ActiveEvent, "E1 在 VR 走得完：" + string.Join("／", seen));
            Assert.IsTrue(chose, "出現過選項");
            Assert.AreEqual(0, _root.PersonalSpace.IncidentCount, "整個 E1 沒有 R13 的侵入");
            VrTestUtil.AssertXrNotStarted("E1");
        }
    }

    /// <summary>虛化的時間規則（不需要場景）：變淡馬上跟上（安全），恢復照 ReappearSeconds 慢慢來。</summary>
    public class VrFadeTimingTests
    {
        [Test]
        public void Smooth_FadesOutAtOnce_ComesBackOverTime()
        {
            Assert.AreEqual(1f, VrBodyClipGuard.Smooth(0f, 1f, 0f), "變淡：同一幀就到");
            Assert.AreEqual(0.6f, VrBodyClipGuard.Smooth(0.2f, 0.6f, 0.001f), 1e-6f, "變淡：不等");
            float half = VrBodyClipGuard.Smooth(1f, 0f, VrBodyClipGuard.ReappearSeconds / 2f);
            Assert.AreEqual(0.5f, half, 1e-4f, "恢復：一半的時間回來一半");
            Assert.AreEqual(0f, VrBodyClipGuard.Smooth(1f, 0f, VrBodyClipGuard.ReappearSeconds + 0.01f), "恢復：時間到就完全回來");
            Assert.AreEqual(0.3f, VrBodyClipGuard.Smooth(1f, 0.3f, 10f), 1e-6f, "恢復：不會比目標更淡");
            Assert.AreEqual(1f, VrBodyClipGuard.Smooth(1f, 0f, -1f), "時間倒退：不動");
        }
    }
}
