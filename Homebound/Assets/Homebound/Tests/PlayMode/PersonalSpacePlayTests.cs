using System.Collections;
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

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// R13 桌面守則的範圍形狀（2026-12-06 修正「她坐下後周圍像空氣牆」）：
    /// 她坐著時，走道中間可以經過；不能從側面走進她；她旁邊的座位不能坐；
    /// 走路碰到範圍時沿著邊緣滑過去，不會卡住。
    /// </summary>
    public class PersonalSpacePlayTests
    {
        sealed class ScriptedMotion : IPlayerMotionInput
        {
            public Vector2 Move { get; set; }
            public Vector2 Look => Vector2.zero;
        }

        GameRoot _root;
        CharacterActor _heroine;
        ScriptedMotion _motion;

        FirstPersonController Player => _root.PlayerController;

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
            Assert.IsNotNull(_heroine, "女主角沒有出現（模型或佔位都沒有）");
            _motion = new ScriptedMotion();
            Player.SetMotionInput(_motion);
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

        void Teleport(Vector3 position)
        {
            Player.transform.position = new Vector3(position.x, 0f, position.z);
        }

        /// <summary>讓她坐下並等坐下的動畫播完，回傳她坐的座位。</summary>
        IEnumerator SeatHer()
        {
            Assert.IsTrue(DebugOverlay.ToggleHeroineSeated(), "F3 應該讓她坐下");
            yield return WaitSeconds(2.5f);
        }

        /// <summary>朝 forward 方向走 seconds 秒，回傳過程中離她的走路範圍最近的距離。</summary>
        IEnumerator Walk(Vector3 forward, float seconds, System.Action<float> minDistance)
        {
            CharacterPresence presence = _heroine.GetComponent<CharacterPresence>();
            Player.FaceTowards(Player.Camera.transform.position + forward * 5f);
            float min = presence.HorizontalDistanceTo(Player.transform.position);
            _motion.Move = new Vector2(0f, 1f);
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                yield return null;
                min = Mathf.Min(min, presence.HorizontalDistanceTo(Player.transform.position));
            }
            _motion.Move = Vector2.zero;
            minDistance(min);
        }

        [UnityTest]
        public IEnumerator SeatedHer_PlayerWalksDownTheAisle_WithoutGettingStuck()
        {
            RequireModel();
            yield return SeatHer();
            SeatSpot seat = _heroine.Body.Seat;
            CharacterPresence presence = _heroine.GetComponent<CharacterPresence>();
            Assert.AreEqual(CharacterPresence.SeatedWalkRadius, presence.KeepOutRadius, 1e-4f, "坐著時走路範圍要縮小");

            // 從她前方 2 公尺的走道中間，一直往前走過她面前
            Vector3 along = Vector3.Cross(Vector3.up, seat.FacingDirection).normalized;
            Vector3 aisle = new Vector3(0f, 0f, seat.SeatCenter.z);
            Teleport(aisle - along * 2f);
            float min = 0f;
            yield return Walk(along, 3f, m => min = m);

            float passed = Vector3.Dot(Player.transform.position - aisle, along);
            Assert.Greater(passed, 1.5f, "應該能沿著走道經過她面前，不會被卡住");
            Assert.GreaterOrEqual(min, presence.KeepOutRadius - 0.001f, "經過時也不能進入她的範圍");
        }

        [UnityTest]
        public IEnumerator SeatedHer_WalkingAlongTheSeatEdge_GuidesYouAroundHerKnees()
        {
            RequireModel();
            yield return SeatHer();
            SeatSpot seat = _heroine.Body.Seat;
            CharacterPresence presence = _heroine.GetComponent<CharacterPresence>();
            Vector3 hips = presence.PersonalSpaceCenter;
            Vector3 along = Vector3.Cross(Vector3.up, seat.FacingDirection).normalized;

            // 貼著座位前緣（走道最靠座位的那一條線）直直走向她：會碰到她膝蓋的範圍，應該順著邊緣繞過去
            Vector3 edgeStart = hips - along * 1.5f;
            edgeStart = FirstPersonController.ClampToCar(edgeStart);
            Teleport(edgeStart);
            float min = 0f;
            yield return Walk(along, 3f, m => min = m);

            Assert.GreaterOrEqual(min, presence.KeepOutRadius - 0.001f, "不能走進她坐著的身體（臀部到膝蓋）");
            float passed = Vector3.Dot(Player.transform.position - hips, along);
            Assert.Greater(passed, 0.5f, "應該順著她膝蓋前面繞過去，而不是被卡住");
        }

        /// <summary>
        /// 她坐著時，她旁邊的座位可以坐（2026-12-06 你決定，U16）：坐在隔壁座位是電車上的正常距離。
        /// 她自己的位子不能坐；走路照樣不能走進她坐著的身體（見上面的測試）。
        /// </summary>
        [UnityTest]
        public IEnumerator SeatedHer_TheSeatRightBesideHerCanBeTaken_HerOwnSeatCannot()
        {
            RequireModel();
            yield return SeatHer();
            SeatSpot herSeat = _heroine.Body.Seat;
            Vector3 along = Vector3.Cross(Vector3.up, herSeat.FacingDirection).normalized;

            // 在她兩邊（一般座位寬 0.46 公尺）和稍遠處各放一個測試用座位
            SeatSpot left = MakeSeat(herSeat, -along * 0.46f);
            SeatSpot right = MakeSeat(herSeat, along * 0.46f);
            SeatSpot farther = MakeSeat(herSeat, along * 1.4f);
            try
            {
                Assert.IsTrue(left.CanSit(out string leftReason), "她旁邊的座位可以坐：" + leftReason);
                Assert.IsTrue(right.CanSit(out string rightReason), "她另一邊的座位也可以坐：" + rightReason);
                Assert.IsTrue(farther.CanSit(out string farReason), "隔一段距離的座位可以坐：" + farReason);
                Assert.IsFalse(herSeat.CanSit(out string ownReason), "她自己的位子不能坐");
                StringAssert.Contains("有人", ownReason);
            }
            finally
            {
                Object.Destroy(left.gameObject);
                Object.Destroy(right.gameObject);
                Object.Destroy(farther.gameObject);
            }
        }

        static SeatSpot MakeSeat(SeatSpot like, Vector3 offset)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "測試座位";
            go.transform.SetPositionAndRotation(like.transform.position + offset, like.transform.rotation);
            go.transform.localScale = like.transform.lossyScale;
            return go.AddComponent<SeatSpot>();
        }

        [UnityTest]
        public IEnumerator WalkingPastHerSlightlyOffCentre_SlidesAroundInsteadOfStopping()
        {
            // 站著的她（模型或膠囊佔位都可以）：玩家偏一點點朝她直走，應該順著她的範圍邊緣繞過去
            CharacterPresence presence = _heroine.GetComponent<CharacterPresence>();
            Vector3 c = presence.PersonalSpaceCenter;
            Teleport(new Vector3(c.x - 0.15f, 0f, c.z - 1.5f));
            float min = 0f;
            yield return Walk(Vector3.forward, 3f, m => min = m);

            Assert.GreaterOrEqual(min, presence.KeepOutRadius - 0.001f, "繞過去的時候也不能進入她的範圍");
            Assert.Greater(Player.transform.position.z, c.z + 0.5f, "應該沿著她的範圍邊緣繞過去，而不是停在她面前");
        }
    }
}
