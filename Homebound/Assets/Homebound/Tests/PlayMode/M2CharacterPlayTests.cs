using System.Collections;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Runtime;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Characters;
using Homebound.Runtime.DebugTools;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Player;
using UniHumanoid;
using UniVRM10;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// M2 驗收（DESIGN.md §5）：在真的 Boot 場景裡檢查女主角站著、坐著都不是 T-pose，
    /// 被看時會在合適的時機看回來，表情可以切換，會眨眼；年齡不合格的定義檔不會生成角色（R1）。
    /// 骨頭位置一律讀模型本身的骨架（UniHumanoid.Humanoid），不讀 Animator 的控制骨架，
    /// 這樣「控制骨架有動、模型沒跟著動」的問題也測得出來。
    /// 模型檔不進版本控制：沒有 Heroine.vrm 時，需要模型的測試會標成「未執行」（Inconclusive）。
    /// </summary>
    public class M2CharacterPlayTests
    {
        sealed class ScriptedMotion : IPlayerMotionInput
        {
            public Vector2 Move { get; set; }
            public Vector2 Look => Vector2.zero;
        }

        GameRoot _root;
        CharacterActor _heroine;

        FirstPersonController Player => _root.PlayerController;
        Humanoid Skeleton => _heroine.GetComponent<Humanoid>();
        Transform Bone(HumanBodyBones bone) => Skeleton.GetBoneTransform(bone);

        [UnitySetUp]
        public IEnumerator LoadBoot()
        {
            // M4 以前的測試假設車廂是空的（瞄準每個座位、走道通行）；有乘客的情況見 M5PassengerPlayTests
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.Find(CharacterIds.Heroine) == null && Time.realtimeSinceStartup < deadline)
                yield return null;

            _root = Object.FindAnyObjectByType<GameRoot>();
            _heroine = CharacterActor.Find(CharacterIds.Heroine);
            Assert.IsNotNull(_root, "Boot 場景裡沒有 GameRoot");
            Assert.IsNotNull(_heroine, "女主角沒有出現（模型或佔位都沒有）");
            Player.SetMotionInput(new ScriptedMotion());
        }

        void RequireModel()
        {
            Assume.That(!_heroine.IsPlaceholder, "需要 StreamingAssets/Characters/Heroine.vrm（模型檔不進版本控制）");
        }

        static IEnumerator WaitSeconds(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end) yield return null;
        }

        bool InState(string state)
        {
            return _heroine.Body.Animator.GetCurrentAnimatorStateInfo(0).IsName(state);
        }

        /// <summary>T-pose 時手和肩膀一樣高、往兩側伸直；動畫正常時手垂在肩膀下方。</summary>
        void AssertArmsDownOnTheCorrectSides()
        {
            Transform root = _heroine.transform;
            Vector3 hips = Bone(HumanBodyBones.Hips).position;
            foreach ((HumanBodyBones upper, HumanBodyBones hand, float side) in new[]
                     {
                         (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftHand, -1f),
                         (HumanBodyBones.RightUpperArm, HumanBodyBones.RightHand, 1f),
                     })
            {
                Assert.Less(Bone(hand).position.y, Bone(upper).position.y - 0.25f, $"{hand} 應該垂在肩膀下方（T-pose 時一樣高）");
                // 控制骨架在旋轉之後才建立時，整個動畫會變成鏡像：左手跑到右邊（2026-12-06 遇過）
                float sideOffset = Vector3.Dot(Bone(upper).position - hips, root.right);
                Assert.Greater(sideOffset * side, 0.03f, $"{upper} 應該在身體的{(side < 0 ? "左" : "右")}側");
            }
        }

        [UnityTest]
        public IEnumerator Standing_IsNotTPose_AndOverlayShowsTheModel()
        {
            RequireModel();
            yield return WaitSeconds(1f);
            Assert.IsTrue(InState(CharacterAnimatorIds.StandIdle), "應該在播站姿 idle");
            AssertArmsDownOnTheCorrectSides();
            Assert.Greater(Bone(HumanBodyBones.Hips).position.y, 0.75f, "站著時髖關節不應該太低");

            string overlay = _root.Overlay.BuildText();
            StringAssert.Contains("女主角模型：VRM", overlay);
            StringAssert.Contains("授權：性相關用途 允許", overlay);
            StringAssert.Contains("女主角動作：站著", overlay);
        }

        /// <summary>
        /// 她站著是放鬆的站姿（2026-12-08；原本是握拳、兩腳一前一後張開的備戰姿勢）：兩腳併排、和髖差不多寬，腳踩在地上，
        /// 手垂在身體兩側。站著說話時腳留在原地（原本的說話動作一開口兩腳又會張開），兩隻手抬到肚子前面比劃、不會疊在一起。
        /// </summary>
        [UnityTest]
        public IEnumerator Standing_IsRelaxed_AndTalkingKeepsHerFeetInPlace()
        {
            RequireModel();
            CharacterBody body = _heroine.Body;
            if (body.IsSeated) body.StandUp(animate: false);
            Animator animator = body.Animator;
            Assert.IsInstanceOf<AnimatorOverrideController>(animator.runtimeAnimatorController, "她用自己的換片段設定（放鬆的站姿）");
            Transform root = _heroine.transform;
            Vector3 Local(HumanBodyBones bone) => root.InverseTransformPoint(Bone(bone).position);
            float speed = animator.speed;
            animator.speed = 0f;
            animator.Play(CharacterAnimatorIds.StandIdle, 0, 0.3f);
            yield return null;
            yield return null;
            yield return null;

            Vector3 leftFoot = Local(HumanBodyBones.LeftFoot), rightFoot = Local(HumanBodyBones.RightFoot), hips = Local(HumanBodyBones.Hips);
            Assert.Less(Mathf.Abs(leftFoot.x - rightFoot.x), 0.25f, "兩腳和髖差不多寬（原本左右就張開 0.32 m）");
            Assert.Less(Mathf.Abs(leftFoot.z - rightFoot.z), 0.03f, "兩腳併排（原本一前一後差 0.38 m）");
            foreach (Vector3 foot in new[] { leftFoot, rightFoot })
            {
                Assert.Greater(foot.y, 0.07f, "腳沒有沉進地板");
                Assert.Less(foot.y, 0.13f, "腳沒有懸空");
            }
            foreach (HumanBodyBones hand in new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand })
            {
                Vector3 h = Local(hand);
                Assert.Less(h.y, hips.y, "手垂在身體兩側（不高過臀部）");
                Assert.Greater(Mathf.Abs(h.x), 0.12f, "手在身體的兩邊");
            }
            Assert.Less(Mathf.Abs(hips.x), 0.02f, "站在自己的位置正中間");

            foreach (float t in new[] { 0.1f, 0.5f, 0.9f })
            {
                animator.Play(CharacterAnimatorIds.StandTalk, 0, t);
                yield return null;
                yield return null;
                yield return null;
                Assert.Less(Vector3.Distance(Local(HumanBodyBones.LeftFoot), leftFoot), 0.012f, $"說話（t={t}）：左腳留在原地");
                Assert.Less(Vector3.Distance(Local(HumanBodyBones.RightFoot), rightFoot), 0.012f, $"說話（t={t}）：右腳留在原地");
                Vector3 left = Local(HumanBodyBones.LeftHand), right = Local(HumanBodyBones.RightHand);
                Assert.Greater(Mathf.Max(left.y, right.y), hips.y + 0.05f, $"說話（t={t}）：手抬起來比劃");
                Assert.Greater(Vector3.Distance(left, right), 0.15f, $"說話（t={t}）：兩隻手沒有疊在一起");
                Assert.Greater(Mathf.Min(left.z, right.z), hips.z + 0.08f, $"說話（t={t}）：手在身體前面，沒有插進身體");
            }
            animator.speed = speed;
            animator.Play(CharacterAnimatorIds.StandIdle, 0, 0f);
        }

        [UnityTest]
        public IEnumerator SitsOnTheSeat_KneesTogether_ThenStandsUp()
        {
            RequireModel();
            yield return WaitSeconds(0.5f);
            float standingHipsY = Bone(HumanBodyBones.Hips).position.y;

            Assert.IsTrue(DebugOverlay.ToggleHeroineSeated(), "F3 應該讓她坐下");
            SeatSpot seat = _heroine.Body.Seat;
            Assert.IsNotNull(seat);
            Assert.IsTrue(seat.IsOccupied);
            Assert.IsFalse(seat.CanSit(out _), "她坐的位子，玩家不能坐");
            // 坐下的動作剛開始，大腿還沒抬起來：包包不能浮在她胸前，深色布料也還不用出現
            yield return null;
            yield return null;
            Assert.Less(_heroine.Body.ThighLiftDegrees(), _heroine.Body.ModestyThighAngle, "這時她應該還站著");
            Assert.IsNotNull(_heroine.Body.LapBag, "第一次坐下時就產生通勤包");
            Assert.IsFalse(_heroine.Body.LapBag.activeInHierarchy, "坐下的動作剛開始、大腿還沒抬起來時，通勤包先不出現");
            Assert.IsFalse(_heroine.Body.SkirtShade.activeInHierarchy, "大腿還沒抬起來時，深色布料也不出現（不然會從裙子正面穿出來）");
            yield return WaitSeconds(2.5f);

            Assert.IsTrue(InState(CharacterAnimatorIds.SitIdle), "應該在播坐姿 idle");
            Vector3 hips = Bone(HumanBodyBones.Hips).position;
            Assert.That(hips.y, Is.InRange(seat.SurfaceHeight + 0.03f, seat.SurfaceHeight + 0.16f), "髖關節應該在座面上方幾公分");
            Vector3 fromHipsPoint = hips - seat.HipsPoint;
            fromHipsPoint.y = 0f;
            Assert.Less(fromHipsPoint.magnitude, 0.15f, "髖關節應該落在座位的臀部位置（靠背靠）附近");
            Assert.Less(hips.y, standingHipsY - 0.2f, "坐下後髖關節應該明顯變低");
            AssertArmsDownOnTheCorrectSides();
            float kneeGap = Vector3.Distance(Bone(HumanBodyBones.LeftLowerLeg).position, Bone(HumanBodyBones.RightLowerLeg).position);
            float footGap = Vector3.Distance(Bone(HumanBodyBones.LeftFoot).position, Bone(HumanBodyBones.RightFoot).position);
            Assert.Less(kneeGap, 0.15f, "坐著時膝蓋要併攏（R16）");
            Assert.Less(footGap, 0.16f, "坐著時腳要併攏（R16）");
            GameObject bag = _heroine.Body.LapBag;
            Assert.IsNotNull(bag, "坐著時要有通勤包");
            Assert.IsTrue(bag.activeInHierarchy, "坐著時通勤包放在大腿上（R16）");
            Assert.IsTrue(_heroine.Body.PublicModesty, "公共場合的端莊模式預設開");
            Assert.IsTrue(_heroine.Body.SkirtShade.activeInHierarchy, "坐好時兩腿之間有深色布料（R16）");
            Vector3 knees = (Bone(HumanBodyBones.LeftLowerLeg).position + Bone(HumanBodyBones.RightLowerLeg).position) * 0.5f;
            Vector3 bagPos = bag.transform.position;
            Assert.Greater(bagPos.y, Mathf.Max(hips.y, knees.y), "通勤包在大腿上方");
            Assert.Less(Vector3.Distance(new Vector3(bagPos.x, 0f, bagPos.z), new Vector3((hips.x + knees.x) / 2f, 0f, (hips.z + knees.z) / 2f)), 0.15f,
                "通勤包在臀部和膝蓋之間（大腿中段）");
            StringAssert.Contains("女主角動作：坐著", _root.Overlay.BuildText());

            Assert.IsFalse(DebugOverlay.ToggleHeroineSeated(), "再按一次 F3 應該站起來");
            // 站起來的動畫播到一半時，人還在座位上，膝蓋也要維持併攏
            yield return WaitSeconds(0.5f);
            Assert.IsTrue(InState(CharacterAnimatorIds.SitExit), "應該正在播站起來的動畫");
            float kneeGapWhileRising = Vector3.Distance(Bone(HumanBodyBones.LeftLowerLeg).position, Bone(HumanBodyBones.RightLowerLeg).position);
            Assert.Less(kneeGapWhileRising, 0.15f, "站起來的途中膝蓋也要併攏（R16）");
            Assert.GreaterOrEqual(_heroine.Body.ThighLiftDegrees(), _heroine.Body.ModestyThighAngle, "這時她的大腿應該還抬著");
            Assert.IsTrue(_heroine.Body.SkirtShade.activeInHierarchy, "站起來的途中、大腿還抬著時，深色布料要維持（R16）");
            Assert.IsTrue(bag.activeInHierarchy, "站起來的途中、大腿還抬著時，通勤包也還在大腿上");
            // 快站好時（大腿放下來）：包包和深色布料都收起來，不會浮在她胸前、也不會從裙子正面穿出來
            float until = Time.realtimeSinceStartup + 3f;
            while (_heroine.Body.ThighLiftDegrees() >= _heroine.Body.ModestyThighAngle - 15f && Time.realtimeSinceStartup < until) yield return null;
            yield return null;
            Assert.IsTrue(InState(CharacterAnimatorIds.SitExit), "應該還在播站起來的動畫");
            Assert.IsFalse(bag.activeInHierarchy, "快站好時通勤包收起來，不會浮在她胸前");
            Assert.IsFalse(_heroine.Body.SkirtShade.activeInHierarchy, "快站好時深色布料收起來，不會從裙子正面穿出來");
            yield return WaitSeconds(2f);
            Assert.IsTrue(InState(CharacterAnimatorIds.StandIdle), "站起來後應該回到站姿 idle");
            Assert.Greater(Bone(HumanBodyBones.Hips).position.y, standingHipsY - 0.05f);
            Assert.IsFalse(seat.IsOccupied, "站起來後座位要空出來");
            Assert.IsFalse(bag.activeInHierarchy, "站起來後通勤包收起來（站姿拿包之後再做）");
            Assert.IsFalse(_heroine.Body.SkirtShade.activeInHierarchy, "站起來後深色布料收起來");
            AssertArmsDownOnTheCorrectSides();
        }

        ModestyProbe AddModestyProbe()
        {
            var probe = new GameObject("【自動測試】端莊模式探針").AddComponent<ModestyProbe>();
            probe.Init(_heroine.Body, Skeleton);
            return probe;
        }

        [TearDown]
        public void RestoreFrameTime()
        {
            Time.captureDeltaTime = 0f;
        }

        /// <summary>
        /// 坐下、站起的每一個畫出來的幀（在動畫算完、畫面畫出來之前檢查，見 <see cref="ModestyProbe"/>）：
        /// 大腿抬著時包包和深色布料都在、布料在兩腿之間；放下來時兩樣都收起來。
        /// 模擬卡頓（每一幀動畫前進 1/12 秒）：幀數很高時大腿每幀只動不到 1 度，「晚一幀才遮」的錯誤看不出來。
        /// </summary>
        [UnityTest]
        public IEnumerator Modesty_FollowsTheThighs_EveryRenderedFrameOfSittingDownAndStandingUp()
        {
            RequireModel();
            yield return WaitSeconds(0.5f);
            ModestyProbe probe = AddModestyProbe();
            Time.captureDeltaTime = 1f / 12f;

            Assert.IsTrue(DebugOverlay.ToggleHeroineSeated(), "F3 應該讓她坐下");
            float deadline = Time.time + 4f;
            while (!InState(CharacterAnimatorIds.SitIdle) && Time.time < deadline) yield return null;
            Assert.IsTrue(InState(CharacterAnimatorIds.SitIdle), "應該已經坐好");
            yield return WaitSeconds(0.3f);

            Assert.IsFalse(DebugOverlay.ToggleHeroineSeated(), "再按一次 F3 應該站起來");
            deadline = Time.time + 4f;
            while (!InState(CharacterAnimatorIds.StandIdle) && Time.time < deadline) yield return null;
            Assert.IsTrue(InState(CharacterAnimatorIds.StandIdle), "應該已經站好");
            yield return WaitSeconds(0.3f);

            Assert.IsEmpty(probe.Violations, string.Join("\n", probe.Violations.Take(10)));
            Assert.Greater(probe.CoveredFrames, 8, "大腿抬著的幀數");
            Assert.Greater(probe.UncoveredFrames, 8, "大腿放下來的幀數");
        }

        /// <summary>一出場就坐著（不播坐下的動畫）時，第一個畫出來的幀就要有遮、膝蓋就要併攏。</summary>
        [UnityTest]
        public IEnumerator SeatedFromTheStart_IsCoveredOnTheVeryFirstFrame()
        {
            RequireModel();
            yield return WaitSeconds(0.5f);
            ModestyProbe probe = AddModestyProbe();
            Vector3 here = _heroine.transform.position;
            SeatSpot seat = Object.FindObjectsByType<SeatSpot>()
                .Where(s => !s.IsOccupied)
                .OrderBy(s => Vector3.Distance(s.SeatCenter, here))
                .First();

            _heroine.Body.SitOn(seat, animate: false);
            probe.CaptureNextFrame();
            yield return null;
            Assert.IsTrue(probe.CapturedCovered.HasValue, "探針應該已經檢查過第一個畫出來的幀");
            Assert.IsTrue(probe.CapturedCovered.Value, "一出場就坐著時，第一個畫面就要有通勤包和深色布料（R16）");
            Assert.Less(probe.CapturedKneeGap, 0.15f, "一出場就坐著時，第一個畫面膝蓋就要併攏（R16）");
            yield return WaitSeconds(0.5f);
            Assert.IsEmpty(probe.Violations, string.Join("\n", probe.Violations.Take(10)));
            Assert.Greater(probe.CoveredFrames, 5);
        }

        /// <summary>
        /// 模型每個部位（臉、頭髮、身體）實際的頂點，都要在 Unity 判斷「在不在畫面裡」用的外框盒裡面；
        /// 不然近看往下看、外框盒跑出畫面時，那個部位會整塊不畫（2026-12-06 你回報的「臉部穿模」）。
        /// </summary>
        void AssertVisibilityBoxesCoverTheModel(string pose)
        {
            foreach (SkinnedMeshRenderer skinned in _heroine.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var baked = new Mesh();
                skinned.BakeMesh(baked, true);
                // BakeMesh(useScale: true) 已經套用縮放，轉到世界座標時只要位置和旋轉
                Matrix4x4 toWorld = Matrix4x4.TRS(skinned.transform.position, skinned.transform.rotation, Vector3.one);
                Vector3[] vertices = baked.vertices;
                Object.Destroy(baked);
                Bounds box = skinned.bounds;
                box.Expand(0.04f);
                int outside = vertices.Count(v => !box.Contains(toWorld.MultiplyPoint3x4(v)));
                Assert.AreEqual(0, outside, $"{pose}：{skinned.name} 有 {outside} 個頂點在外框盒（{box.center}，{box.size}）外面");
            }
        }

        [UnityTest]
        public IEnumerator EveryPartOfTheModel_StaysInsideItsVisibilityBox_StandingAndSeated()
        {
            RequireModel();
            yield return WaitSeconds(0.5f);
            AssertVisibilityBoxesCoverTheModel("站著");
            Assert.IsTrue(DebugOverlay.ToggleHeroineSeated(), "F3 應該讓她坐下");
            yield return WaitSeconds(2.5f);
            Assert.IsTrue(InState(CharacterAnimatorIds.SitIdle), "應該已經坐好");
            AssertVisibilityBoxesCoverTheModel("坐著");
        }

        [UnityTest]
        public IEnumerator WhenWatched_SheLooksBackAfterAMoment_ThenLooksAway_WithoutChangingAnyValue()
        {
            RequireModel();
            CharacterGaze gaze = _heroine.Gaze;
            Transform root = _heroine.transform;
            RelationshipState before = _root.State.Relationships.Get(CharacterIds.Heroine);

            // 玩家站在她右前方 45 度、1.5 公尺，先背對她、看別的地方
            Vector3 spot = root.position + (root.forward + root.right).normalized * 1.5f;
            Player.transform.position = new Vector3(spot.x, 0f, spot.z);
            Player.FaceTowards(Player.transform.position + Vector3.up * 1.6f + root.forward * 5f);
            gaze.ResetToIdle();
            yield return WaitSeconds(0.5f);
            Assert.AreEqual(CharacterGaze.Phase.Idle, gaze.State, "沒在看她時，她不會看過來");

            // 用「看前方時的頭」當基準，算出臉的方向（不假設骨頭的軸向）
            Transform head = Bone(HumanBodyBones.Head);
            Quaternion headAhead = head.rotation;
            Vector3 faceAhead = root.forward;
            Camera cam = Player.Camera;
            float FaceAngleToPlayer()
            {
                Vector3 face = head.rotation * Quaternion.Inverse(headAhead) * faceAhead;
                return Vector3.Angle(face, cam.transform.position - head.position);
            }
            float angleAhead = FaceAngleToPlayer();

            // 開始盯著她的臉
            Player.FaceTowards(gaze.HeadPosition);
            float watchStart = Time.time;
            yield return WaitSeconds(0.3f);
            Assert.IsTrue(gaze.IsWatched, "準心對著她的頭，應該算在看她");
            Assert.AreEqual(CharacterGaze.Phase.Idle, gaze.State, "不會一被看就立刻轉頭");
            while (gaze.State == CharacterGaze.Phase.Idle && Time.time - watchStart < 2f) yield return null;
            float noticedAfter = Time.time - watchStart;
            Assert.AreEqual(CharacterGaze.Phase.LookingBack, gaze.State, "被看一陣子後應該看回來");
            Assert.That(noticedAfter, Is.InRange(CharacterGaze.NoticeSeconds - 0.05f, CharacterGaze.NoticeSeconds + 0.4f));

            yield return WaitSeconds(CharacterGaze.BlendSeconds + 0.2f);
            float angleLooking = FaceAngleToPlayer();
            Assert.Less(angleLooking, 25f, "看回來時臉應該朝向玩家");
            Assert.Less(angleLooking, angleAhead - 15f, "頭應該有轉向玩家");

            float lookStart = Time.time;
            while (gaze.State == CharacterGaze.Phase.LookingBack && Time.time - lookStart < CharacterGaze.MaxLookSeconds + 1f)
                yield return null;
            float lookedFor = Time.time - lookStart + CharacterGaze.BlendSeconds + 0.2f;
            Assert.AreEqual(CharacterGaze.Phase.Cooldown, gaze.State, "看一陣子後應該移開視線");
            Assert.That(lookedFor, Is.InRange(CharacterGaze.MinLookSeconds - 0.2f, CharacterGaze.MaxLookSeconds + 0.6f));

            yield return WaitSeconds(CharacterGaze.BlendSeconds + 0.2f);
            Assert.AreEqual(0f, gaze.Weight, 1e-4f);
            Assert.Greater(FaceAngleToPlayer(), angleAhead - 10f, "移開後頭應該轉回前方");
            Assert.IsTrue(gaze.IsWatched, "玩家還在看她");
            Assert.AreEqual(CharacterGaze.Phase.Cooldown, gaze.State, "剛移開的這段時間，就算玩家還在看也不會再看回來");

            RelationshipState after = _root.State.Relationships.Get(CharacterIds.Heroine);
            Assert.AreEqual(before.stage, after.stage);
            Assert.AreEqual(before.familiarity, after.familiarity, "視線不改數值（DESIGN.md §2.5）");
            Assert.AreEqual(before.affection, after.affection, "視線不改數值（DESIGN.md §2.5）");
            Assert.AreEqual(before.trust, after.trust, "視線不改數值（DESIGN.md §2.5）");
        }

        [UnityTest]
        public IEnumerator Expressions_SwitchSmoothly_AndF2CyclesThem()
        {
            RequireModel();
            CharacterFace face = _heroine.Face;
            Vrm10RuntimeExpression expression = _heroine.Vrm.Runtime.Expression;
            FaceExpression[] three = { FaceExpression.Happy, FaceExpression.Surprised, FaceExpression.Sad };
            foreach (FaceExpression e in three)
            {
                Assert.IsTrue(face.Supports(e), $"模型應該有「{e}」表情");
                Assert.IsTrue(face.SetExpression(e));
                yield return WaitSeconds(CharacterFace.BlendSeconds + 0.15f);
                foreach (FaceExpression other in three)
                {
                    float expected = other == e ? 1f : 0f;
                    Assert.AreEqual(expected, expression.GetWeight(CharacterFace.KeyOf(other)), 0.01f, $"切到 {e} 後 {other} 的權重");
                }
            }

            Assert.IsTrue(face.SetExpression(FaceExpression.Neutral));
            yield return WaitSeconds(CharacterFace.BlendSeconds + 0.15f);
            foreach (FaceExpression e in three)
                Assert.AreEqual(0f, expression.GetWeight(CharacterFace.KeyOf(e)), 0.01f);

            Assert.AreEqual(FaceExpression.Happy, DebugOverlay.CycleHeroineExpression(), "F2 從平常換到開心");
            StringAssert.Contains("表情 開心", _root.Overlay.BuildText());
        }

        [UnityTest]
        public IEnumerator Blinks_EveryFewSeconds()
        {
            RequireModel();
            CharacterBlink blink = _heroine.Blink;
            int start = blink.BlinkCount;
            float deadline = Time.time + CharacterBlink.MaxIntervalSeconds + 1f;
            while (blink.BlinkCount == start && Time.time < deadline) yield return null;
            Assert.Greater(blink.BlinkCount, start, $"{CharacterBlink.MaxIntervalSeconds} 秒內應該至少眨一次眼");

            float peak = 0f;
            float end = Time.time + 0.3f;
            while (Time.time < end)
            {
                peak = Mathf.Max(peak, _heroine.Vrm.Runtime.Expression.GetWeight(ExpressionKey.Blink));
                yield return null;
            }
            Assert.Greater(peak, 0.3f, "眨眼時 VRM 的 Blink 權重應該上升");
        }

        [UnityTest]
        public IEnumerator R1_DefinitionWithoutAgeOrUnder20_IsNotSpawned()
        {
            foreach (int age in new[] { 0, 19 })
            {
                CharacterDefinition definition = Object.Instantiate(_heroine.Definition);
                definition.name = "【自動測試】年齡不合格的假角色";
                definition.characterId = "r1-test";
                definition.age = age;

                LogAssert.Expect(LogType.Error, new Regex("R1"));
                Task<CharacterActor> spawn = _root.Characters.SpawnAsync(definition, new Vector3(-0.5f, 0f, -4f), 0f);
                while (!spawn.IsCompleted) yield return null;

                Assert.IsNull(spawn.Result, $"年齡 {age} 的定義檔不應該生成角色");
                Assert.IsNull(CharacterActor.Find("r1-test"));
                Assert.IsFalse(Object.FindObjectsByType<CharacterPresence>().Any(p => p.CharacterId == "r1-test"));
                Object.Destroy(definition);
            }
        }

        [UnityTest]
        public IEnumerator MissingModelFile_SpawnsACapsulePlaceholder()
        {
            CharacterDefinition definition = Object.Instantiate(_heroine.Definition);
            definition.name = "【自動測試】佔位假角色";
            definition.characterId = "placeholder-test";
            definition.vrmFile = "Characters/__does_not_exist__.vrm";

            Task<CharacterActor> spawn = _root.Characters.SpawnAsync(definition, new Vector3(-0.5f, 0f, -4f), 0f);
            while (!spawn.IsCompleted) yield return null;

            CharacterActor actor = spawn.Result;
            Assert.IsNotNull(actor);
            Assert.IsTrue(actor.IsPlaceholder);
            Assert.AreEqual("placeholder-test", actor.GetComponent<CharacterPresence>().CharacterId);
            Object.Destroy(actor.gameObject);
            Object.Destroy(definition);
        }
    }
}
