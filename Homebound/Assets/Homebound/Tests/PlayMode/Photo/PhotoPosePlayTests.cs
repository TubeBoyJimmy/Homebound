using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.DevMode;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Photo;
using Homebound.Runtime.Save;

namespace Homebound.Tests.PlayMode.Photo
{
    /// <summary>
    /// 拍照的姿勢、表情、視線，用真的人形模型測（第八批 W3-C）。姿勢系統要對任何人形骨架都能用，所以每一組測試換一個模型跑：
    /// 她本人（只有主專案有；這個副本裡她是膠囊 → 未執行）、三個女性乘客模型當替身（開發者模式的「試穿」那一條路換上去，
    /// 視線、表情、坐姿、裙襬封口都照樣掛上）。
    /// <list type="bullet">
    /// <item>每一種姿勢：手到了目標（位置、方向），手沒有插進頭和身體。</item>
    /// <item>坐著拍：坐著的三種姿勢；離開之後她照樣坐在原本的座位。</item>
    /// <item>表情：每一種都換上模型的預設表情（或備用的）；離開之後回到原本的表情。</item>
    /// <item>視線：看鏡頭、看風景；離開之後看的人換回你的眼睛。</item>
    /// </list>
    /// 同意的流程不在這裡測（<see cref="PhotoModePlayTests"/>）：這裡直接問同意閘門（她照關係和心情回答）。
    /// </summary>
    [TestFixtureSource(nameof(Models))]
    public class PhotoPosePlayTests
    {
        /// <summary>空字串＝她本人的模型；其他是 StreamingAssets/Characters/Passengers/ 底下的乘客模型。</summary>
        public static readonly string[] Models = { "", "HB_F_01_Aoi.vrm", "HB_F_02_Ritsu.vrm", "HB_F_03_Sumi.vrm" };

        readonly string _model;
        string _folder;

        public PhotoPosePlayTests(string model)
        {
            _model = model;
        }

        const string Heroine = CharacterIds.Heroine;
        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        GameState State => Root.State;
        PhotoMode Mode => PhotoMode.Current;
        CharacterActor Her => CharacterActor.Find(Heroine);

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _folder = Path.Combine(Application.temporaryCachePath, "【自動測試】photo_pose_" + System.Guid.NewGuid().ToString("N"));
            SaveSlot.PathOverride = Path.Combine(_folder, "save.json");
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.FindIncludingInactive(Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            while ((Mode == null || !Mode.Ready) && Time.realtimeSinceStartup < deadline) yield return null;
            LocationDefinition park = Root.Content.FindLocation(ParkSpec.LocationId);
            Assert.IsTrue(Root.Locations.TryEnter(park, LocationRoot.DefaultSpawnId, out string why), why);
            yield return null;
            while (Root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            if (_model.Length > 0)
            {
                string path = Path.Combine(Application.streamingAssetsPath, "Characters/Passengers", _model);
                if (!File.Exists(path)) Assert.Ignore("沒有乘客模型 " + _model + "（不進版本控制）");
                var tryOn = new HeroineTryOn();
                yield return tryOn.Swap(Root, path);
                Assert.IsNotNull(tryOn.LastActor, tryOn.LastMessage);
            }
            CharacterActor her = Her;
            Assert.IsNotNull(her, "她在公園");
            if (her.IsPlaceholder) Assert.Ignore("她是膠囊（這個副本沒有她的模型）：在有模型的主專案跑");
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            if (Mode != null) Mode.EndNow("【自動測試】結束");
            HeroineTryOn.Forget();
            SaveSlot.PathOverride = null;
            PhotoStore.Reload();
            try
            {
                if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
            }
            catch (IOException) { }
        }

        /// <summary>約會、她答應（直接問同意閘門）、進拍照模式。</summary>
        IEnumerator EnterPhotoMode()
        {
            List<RelationshipState> states = State.Relationships.Capture();
            RelationshipState r = states.FirstOrDefault(s => s.characterId == Heroine);
            if (r == null) states.Add(r = new RelationshipState { characterId = Heroine });
            r.stage = RelationshipStage.Dating;
            r.affection = 20;
            r.trust = 10;
            State.Relationships.Restore(states);
            State.Relationships.SetMood(Heroine, Mood.Happy);
            DateSession date = State.Story.CurrentDate ?? State.Story.BeginDate(ParkSpec.LocationId, State.Clock.Day);
            ConsentResolution yes = State.Consent.PlayerAsks("【自動測試】photo@d" + date.Day, State.ConsentRequests.Get(PhotoPermission.RequestId),
                Heroine, ParticipantCondition.Awake, ParticipantCondition.Awake);
            Assert.IsTrue(yes.IsAccepted, yes.ToString());
            Mode.Permission.Record(date, LocationRoot.Current.Id, yes);
            Assert.IsTrue(Mode.TryStart(out string why), why);
            float deadline = Time.realtimeSinceStartup + 5f;
            while (Mode.State != PhotoMode.ModeState.Active && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(PhotoMode.ModeState.Active, Mode.State);
            Assert.IsNotNull(Mode.Session.Subject.Poser, "人形模型：掛上了姿勢");
        }

        static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        /// <summary>手到了目標、方向對、沒有插進頭和身體（她身體的形狀用 CharacterBodyVolume：R13 用的那一套）。</summary>
        void AssertHands(PhotoPoseDef pose)
        {
            PhotoPoser poser = Mode.Session.Subject.Poser;
            CharacterActor her = Her;
            Animator animator = her.Body.Animator;
            var volume = new CharacterBodyVolume(her.transform, animator);
            volume.Refresh();
            foreach (bool right in new[] { false, true })
            {
                HandPlacement place = right ? pose.Right : pose.Left;
                if (place == HandPlacement.Animated) continue;
                string who = $"{_model}／{pose.Name}／{(right ? "右手" : "左手")}";
                float angle = poser.HandAngleError(right);
                float distance = poser.HandPositionError(right);
                Debug.Log($"[拍照・姿勢] {who}：方向差 {angle:F1} 度、位置差 {distance:F3} 公尺");
                Assert.GreaterOrEqual(angle, 0f, who + "：這隻手應該被接管");
                Assert.LessOrEqual(angle, 3f, who + "：手的方向（手指、手掌）沒有轉到");
                Assert.LessOrEqual(distance, 0.05f, who + "：手腕沒有到目標");
                Vector3 hand = animator.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand).position;
                Vector3 middle = animator.GetBoneTransform(right ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal).position;
                Vector3 palm = Vector3.Lerp(hand, middle, 0.6f);
                Assert.Greater(volume.AxisDistance(palm, BodyRegion.Head), CharacterBodyVolume.HeadRadius - 0.01f, who + "：手掌插進頭裡");
                Assert.Greater(volume.AxisDistance(palm, BodyRegion.Torso), CharacterBodyVolume.TorsoRadius * 0.8f, who + "：手掌插進身體");
            }
        }

        [UnityTest]
        public IEnumerator StandingPoses_HandsReachTheirTargets_AndStayOutOfHerHeadAndBody()
        {
            yield return EnterPhotoMode();
            Assert.IsFalse(Mode.Session.Subject.Seated);
            foreach (PhotoPoseDef pose in PhotoPoses.Standing)
            {
                Assert.IsTrue(Mode.Session.SetPose(pose.Id, instant: true));
                yield return Frames(4);
                AssertHands(pose);
            }
            Mode.EndNow("【自動測試】");
            yield return null;
            Assert.IsNull(Her.GetComponentInChildren<PhotoPoser>(), "離開之後姿勢拿掉了");
        }

        [UnityTest]
        public IEnumerator SeatedPoses_OnTheParkBench_AndSheStaysSeatedAfterwards()
        {
            SeatSpot seat = Root.Location.GetComponentsInChildren<SeatSpot>().First(s => s.name == ParkSpec.HeroineDateSeatName);
            Her.Body.SitOn(seat, animate: false);
            yield return Frames(3);
            yield return EnterPhotoMode();
            Assert.IsTrue(Mode.Session.Subject.Seated, "她坐著：坐著拍");
            CollectionAssert.AreEqual(PhotoPoses.Seated.Select(p => p.Id), Mode.Session.Poses.Select(p => p.Id), "坐著的姿勢那一組");
            foreach (PhotoPoseDef pose in PhotoPoses.Seated)
            {
                Assert.IsTrue(Mode.Session.SetPose(pose.Id, instant: true));
                yield return Frames(4);
                AssertHands(pose);
            }
            Mode.EndNow("【自動測試】");
            yield return Frames(2);
            Assert.IsTrue(Her.Body.IsSeated, "離開之後照樣坐著");
            Assert.AreSame(seat, Her.Body.Seat, "坐在原本的座位");
        }

        [UnityTest]
        public IEnumerator Expressions_AndGaze_AndEverythingComesBackAfterwards()
        {
            CharacterActor her = Her;
            FaceExpression face = her.Face.Current;
            float weight = her.Face.CurrentWeight;
            Transform eye = Root.Rig.Camera.transform;
            Vector3 position = her.transform.position;
            Quaternion rotation = her.transform.rotation;
            yield return EnterPhotoMode();
            foreach (PhotoExpressionDef e in PhotoPoses.Expressions)
            {
                Mode.Session.SetExpression(e.Id, instant: true);
                yield return Frames(2);
                FaceExpression expected = her.Face.Supports(e.Face) ? e.Face : e.Fallback;
                Assert.AreEqual(expected, her.Face.Current, e.Name);
            }
            Mode.Session.SetLookAtCamera(true);
            yield return Frames(3);
            Assert.AreEqual(CharacterGaze.Phase.LookingBack, her.Gaze.State, "看鏡頭");
            Assert.Less(Vector3.Distance(her.Gaze.Viewer.position, Mode.Session.Camera.transform.position), 0.6f, "看的是拍照的鏡頭（害羞時偏一點）");
            Mode.Session.SetLookAtCamera(false);
            yield return Frames(3);
            Assert.Greater(Vector3.Distance(her.Gaze.Viewer.position, Mode.Session.Camera.transform.position), 1f, "看風景：看的不是鏡頭");

            Mode.EndNow("【自動測試】");
            yield return Frames(2);
            Assert.AreEqual(face, her.Face.Current, "表情回到原本的");
            Assert.AreEqual(weight, her.Face.CurrentWeight, 1e-4f);
            Assert.AreSame(eye, her.Gaze.Viewer, "看的人換回你的眼睛");
            Assert.AreEqual(CharacterGaze.Phase.Idle, her.Gaze.State, "視線回到平常（偶爾看你一下）");
            Assert.Less(Vector3.Distance(position, her.transform.position), 1e-3f, "位置回來了");
            Assert.Less(Quaternion.Angle(rotation, her.transform.rotation), 0.1f, "面向回來了");
        }

        [UnityTest]
        public IEnumerator ATakenPhoto_ShowsHer_AndTheSkirtCapStillWorks()
        {
            yield return EnterPhotoMode();
            Mode.Session.SetPose(PhotoPoseId.StandPeace, instant: true);
            yield return Frames(4);
            SkirtHemCap cap = Her.GetComponent<SkirtHemCap>();
            if (cap != null && cap.LoopCount > 0) Assert.IsTrue(cap.Visible, "公共場合的裙襬封口照樣在（R16）");
            Assert.IsTrue(Her.Body.PublicModesty, "拍照模式不關掉端莊模式");
            string path = Path.Combine(_folder, "【自動測試】pose.png");
            Assert.Greater(Mode.Session.RenderToPng(path), 50_000L, "照片有內容");
        }
    }
}
