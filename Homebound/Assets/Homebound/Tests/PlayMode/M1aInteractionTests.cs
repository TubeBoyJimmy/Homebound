using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Player;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// M1a 驗收（DESIGN.md §5）：在真的 Boot 場景裡，用真的鏡頭射線（準心）加上按鍵對應來操作；
    /// 只有「讀實體按鍵」這一步沒測到，那部分要人實際按按看。
    /// </summary>
    public class M1aInteractionTests
    {
        static readonly DesktopKeys E = new DesktopKeys { Primary = true };
        static readonly DesktopKeys F = new DesktopKeys { Release = true };

        sealed class ScriptedMotion : IPlayerMotionInput
        {
            public Vector2 Move { get; set; }
            public Vector2 Look => Vector2.zero;
        }

        GameRoot _root;
        ScriptedMotion _motion;

        FirstPersonController Player => _root.PlayerController;
        Camera Cam => _root.PlayerController.Camera;

        [UnitySetUp]
        public IEnumerator LoadBoot()
        {
            // M4 以前的測試假設車廂是空的（瞄準每個座位、走道通行）；有乘客的情況見 M5PassengerPlayTests
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            // 等角色出現：以真實秒數計算，因為 VRM 模型載入可能要好幾秒
            float deadline = Time.realtimeSinceStartup + 30f;
            while (Object.FindAnyObjectByType<CharacterPresence>() == null && Time.realtimeSinceStartup < deadline)
                yield return null;

            _root = Object.FindAnyObjectByType<GameRoot>();
            Assert.IsNotNull(_root, "Boot 場景裡沒有 GameRoot");
            Assert.IsNotNull(_root.PlayerController, "玩家沒有建立");
            Assert.IsNotNull(Object.FindAnyObjectByType<CharacterPresence>(), "角色沒有出現");

            // 測試期間不吃實體鍵盤的移動，避免干擾
            _motion = new ScriptedMotion();
            Player.SetMotionInput(_motion);
        }

        void Teleport(Vector3 position)
        {
            Player.transform.position = new Vector3(position.x, 0f, position.z);
        }

        IntentResult PressKeys(DesktopKeys keys, IInteractable aimed)
        {
            var intents = new List<Intent>();
            DesktopIntentMapper.Map(keys, aimed, _root.Router, intents);
            Assert.AreEqual(1, intents.Count, "這組按鍵應該剛好產生一個意圖");
            return _root.Router.Submit(intents[0]);
        }

        [UnityTest]
        public IEnumerator Aim_PickUpCard_ThenPutItDown()
        {
            var card = Object.FindAnyObjectByType<PickupItem>();
            Vector3 c = card.transform.position;
            Teleport(new Vector3(c.x, 0f, c.z - 0.8f));
            Player.FaceTowards(c);
            yield return null;

            IInteractable aimed = DesktopAim.FindTarget(Cam);
            Assert.AreSame(card, aimed, "準心應該對到員工證");
            IntentResult grab = PressKeys(E, aimed);
            Assert.IsTrue(grab.Accepted, grab.Reason);
            Assert.IsTrue(card.IsHeld);
            Assert.IsNotNull(card.transform.parent, "拿起來後應該掛在手上");

            yield return null;
            IntentResult release = PressKeys(F, DesktopAim.FindTarget(Cam));
            Assert.IsTrue(release.Accepted, release.Reason);
            Assert.IsNull(card.transform.parent, "放開後不應該再掛在手上");

            float heldY = card.transform.position.y;
            yield return new WaitForSeconds(1.5f);
            Assert.Less(card.transform.position.y, heldY - 0.5f, "放開後應該掉下去");
            Assert.Greater(card.transform.position.y, -0.05f, "不應該穿過地板");
        }

        [UnityTest]
        public IEnumerator Aim_PressButton()
        {
            var button = Object.FindAnyObjectByType<PressButton>();
            Vector3 b = button.transform.position;
            // 站在按鈕往車廂中央 0.7 公尺的地方（按鈕在哪一側的牆上都可以：2026-12-09 按鈕搬到會開門的那一側）
            Teleport(new Vector3(b.x - Mathf.Sign(b.x) * 0.7f, 0f, b.z - 0.3f));
            Player.FaceTowards(b);
            yield return null;

            IInteractable aimed = DesktopAim.FindTarget(Cam);
            Assert.AreSame(button, aimed, "準心應該對到按鈕");
            IntentResult press = PressKeys(E, aimed);
            Assert.IsTrue(press.Accepted, press.Reason);
            Assert.AreEqual(1, button.PressCount);
        }

        [UnityTest]
        public IEnumerator Aim_GrabStrap_ThenRelease()
        {
            GrabHandle strap = Object.FindObjectsByType<GrabHandle>()
                .Where(h => h.name == "吊環")
                .OrderBy(h => Vector3.Distance(h.transform.position, new Vector3(0.5f, 1.7f, 0f)))
                .First();
            Vector3 s = strap.transform.position;
            Teleport(new Vector3(s.x - 0.3f, 0f, s.z - 0.35f));
            Player.FaceTowards(s);
            yield return null;

            IInteractable aimed = DesktopAim.FindTarget(Cam);
            Assert.AreSame(strap, aimed, "準心應該對到吊環");
            IntentResult grab = PressKeys(E, aimed);
            Assert.IsTrue(grab.Accepted, grab.Reason);
            Assert.IsTrue(strap.IsHeld);

            IntentResult release = PressKeys(F, aimed);
            Assert.IsTrue(release.Accepted, release.Reason);
            Assert.IsFalse(strap.IsHeld);
        }

        [UnityTest]
        public IEnumerator Aim_SitDown_ThenStandUp()
        {
            var character = Object.FindAnyObjectByType<CharacterPresence>();
            SeatSpot seat = Object.FindObjectsByType<SeatSpot>()
                .Where(x => PlayerSpace.IsFree(x.SitPosition) && PlayerSpace.IsFree(x.StandPosition))
                .OrderByDescending(x => character.HorizontalDistanceTo(x.SitPosition))
                .First();
            Teleport(seat.StandPosition + seat.FacingDirection * 0.2f);
            Player.FaceTowards(seat.transform.position);
            yield return null;

            IInteractable aimed = DesktopAim.FindTarget(Cam);
            Assert.AreSame(seat, aimed, "準心應該對到座位");
            IntentResult sit = PressKeys(E, aimed);
            Assert.IsTrue(sit.Accepted, sit.Reason);
            Assert.IsTrue(Player.IsSeated);
            Assert.Less(Vector3.Distance(Player.transform.position, seat.SitPosition), 0.01f);
            Assert.AreEqual(FirstPersonController.SeatedEyeHeight, Cam.transform.localPosition.y, 0.001f);

            yield return null;
            IntentResult stand = PressKeys(E, null); // 坐著、準心沒對到東西 → 站起來
            Assert.IsTrue(stand.Accepted, stand.Reason);
            Assert.IsFalse(Player.IsSeated);
            Assert.Less(Vector3.Distance(Player.transform.position, seat.StandPosition), 0.01f);
            Assert.AreEqual(FirstPersonController.StandingEyeHeight, Cam.transform.localPosition.y, 0.001f);
            Assert.IsTrue(PlayerSpace.IsFree(Player.transform.position));
        }

        [UnityTest]
        public IEnumerator R13_SeatInsideHerRange_CannotBeTaken()
        {
            yield return null;
            var character = Object.FindAnyObjectByType<CharacterPresence>();
            SeatSpot seat = Object.FindObjectsByType<SeatSpot>()
                .OrderBy(x => character.HorizontalDistanceTo(x.SitPosition))
                .First();
            // 讓她站到這個座位前面（M2.5 的車廂裡，她原本站的門邊離座位比較遠）
            Transform her = character.transform;
            her.position = new Vector3(seat.StandPosition.x, her.position.y, seat.StandPosition.z);
            yield return null;
            Assert.Less(character.DistanceToPersonalSpaceCenter(seat.SitPosition), character.PersonalSpaceRadius,
                "測試前提：這個座位在她的範圍內");

            IntentResult sit = _root.Router.Submit(Intent.Sit(seat));
            Assert.IsFalse(sit.Accepted);
            StringAssert.Contains("R13", sit.Reason);
            Assert.IsFalse(Player.IsSeated);
        }

        [UnityTest]
        public IEnumerator R13_AimingAtHer_EDoesNothing_AndDirectIntentsAreRefused()
        {
            var character = Object.FindAnyObjectByType<CharacterPresence>();
            Vector3 h = character.transform.position;
            Teleport(new Vector3(h.x - 0.3f, 0f, h.z - 1.0f));
            Player.FaceTowards(new Vector3(h.x, 1.2f, h.z));
            yield return null;

            IInteractable aimed = DesktopAim.FindTarget(Cam);
            Assert.AreSame(character, aimed, "準心應該對到她");
            var intents = new List<Intent>();
            DesktopIntentMapper.Map(E, aimed, _root.Router, intents);
            Assert.AreEqual(0, intents.Count, "空手對著她按 E，不應該產生任何意圖");

            foreach (IntentKind kind in new[] { IntentKind.Grab, IntentKind.Press, IntentKind.Sit })
            {
                IntentResult r = _root.Router.Submit(Intent.Of(kind, HandSide.Right, character));
                Assert.IsFalse(r.Accepted, kind.ToString());
                StringAssert.Contains("R13", r.Reason);
            }
        }

        [UnityTest]
        public IEnumerator R13_WalkingStraightAtHer_StopsOutsideHerRange()
        {
            var character = Object.FindAnyObjectByType<CharacterPresence>();
            Vector3 h = character.transform.position;
            yield return WalkAndCheck(character, new Vector3(h.x, 0f, h.z - 1.5f), new Vector3(h.x, 1.6f, h.z + 5f), new Vector2(0f, 1f));
        }

        [UnityTest]
        public IEnumerator R13_WalkingAlongTheWallBesideHer_StopsOutsideHerRange()
        {
            var character = Object.FindAnyObjectByType<CharacterPresence>();
            Vector3 h = character.transform.position;
            float wallX = FirstPersonController.ClampToCar(new Vector3(Mathf.Sign(h.x) * 10f, 0f, 0f)).x;
            // 斜著往牆和她的方向擠：牆邊限制和她的範圍同時作用
            yield return WalkAndCheck(character, new Vector3(wallX, 0f, h.z - 1.5f), new Vector3(wallX, 1.6f, h.z + 5f),
                new Vector2(0.4f * Mathf.Sign(h.x), 1f));
        }

        IEnumerator WalkAndCheck(CharacterPresence character, Vector3 start, Vector3 lookAt, Vector2 move)
        {
            Teleport(start);
            Player.FaceTowards(lookAt);
            float startDistance = character.HorizontalDistanceTo(Player.transform.position);
            float minDistance = startDistance;

            _motion.Move = move;
            for (float elapsed = 0f; elapsed < 2f; elapsed += Time.deltaTime)
            {
                yield return null;
                minDistance = Mathf.Min(minDistance, character.HorizontalDistanceTo(Player.transform.position));
            }
            _motion.Move = Vector2.zero;

            Assert.GreaterOrEqual(minDistance, character.KeepOutRadius - 0.001f, "玩家進入了角色的範圍");
            Assert.Less(minDistance, startDistance - 0.5f, "玩家應該有往前走一段，而不是一開始就卡住");
        }

        [UnityTest]
        public IEnumerator GameState_IsWired_AndOverlayShowsTimeAndRelationship()
        {
            yield return null;
            Assert.IsNotNull(_root.State, "GameRoot 沒有建立 GameState");
            Assert.AreEqual(18 * 60 + 40, _root.State.Clock.MinuteOfDay);

            string text = _root.Overlay.BuildText();
            StringAssert.Contains("Day 0", text);
            StringAssert.Contains("18:40", text);
            StringAssert.Contains("熟悉度", text);
        }
    }
}
