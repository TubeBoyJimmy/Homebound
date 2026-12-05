using System.Collections;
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
using Homebound.Runtime.Locations;
using Homebound.Runtime.Player;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// M2.5 車廂外觀 v1：真的 Boot 場景裡，車廂零件數量對、吊環高度合理、
    /// 每個座位和吊環從玩家能站的位置都對得到準心（裝飾品不能擋住）、站起來的位置都在可以走的範圍內。
    /// </summary>
    public class TrainCarPlayTests
    {
        GameRoot _root;

        FirstPersonController Player => _root.PlayerController;
        Camera Cam => _root.PlayerController.Camera;

        [UnitySetUp]
        public IEnumerator LoadBoot()
        {
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.Find(CharacterIds.Heroine) == null && Time.realtimeSinceStartup < deadline)
                yield return null;
            _root = Object.FindAnyObjectByType<GameRoot>();
            Assert.IsNotNull(_root);
            // 這裡只檢查車廂本身：先關掉角色的準心碰撞體，避免她剛好擋在射線上
            foreach (CharacterPresence c in Object.FindObjectsByType<CharacterPresence>())
                foreach (Collider collider in c.GetComponentsInChildren<Collider>())
                    collider.enabled = false;
            // 等一次物理更新，讓剛產生的碰撞體可以被射線打到
            yield return new WaitForFixedUpdate();
        }

        /// <summary>把玩家放在 standOn（地板上的點），看向 target，回傳準心對到的東西。</summary>
        IInteractable AimFrom(Vector3 standOn, Vector3 target)
        {
            Player.transform.position = new Vector3(standOn.x, 0f, standOn.z);
            Player.FaceTowards(target);
            return DesktopAim.FindTarget(Cam);
        }

        [UnityTest]
        public IEnumerator Car_HasTheExpectedParts()
        {
            yield return null;
            Assert.AreEqual(54, Object.FindObjectsByType<SeatSpot>().Length, "整節 54 個座位");
            GrabHandle[] handles = Object.FindObjectsByType<GrabHandle>();
            Assert.Greater(handles.Count(h => h.name == "吊環"), 120, "兩側都有成排的吊環");
            Assert.AreEqual(28, handles.Count(h => h.name == "扶桿"), "長椅中間 12 根＋擋板前緣 16 根扶桿（每道門兩側各一片擋板）");
            Assert.AreEqual(2, Object.FindObjectsByType<PressButton>().Length, "門邊的開門鈕、關門鈕");
            Assert.AreEqual(1, Object.FindObjectsByType<PickupItem>().Length, "地上的員工證");
            GameObject car = GameObject.Find("TrainCar");
            int doors = car.GetComponentsInChildren<Transform>().Count(t => t.name == "Door");
            Assert.AreEqual(2 * TrainCarSpec.DoorsPerSide, doors, "每側 4 道車門");
        }

        [UnityTest]
        public IEnumerator Straps_HangAtARealisticHeight()
        {
            yield return null;
            foreach (GrabHandle strap in Object.FindObjectsByType<GrabHandle>().Where(h => h.name == "吊環"))
            {
                float bottom = strap.transform.position.y - TrainCarSpec.StrapRingRadius;
                Assert.That(bottom, Is.InRange(1.55f, 1.70f), $"{strap.transform.position} 的吊環握把高度");
            }
        }

        [UnityTest]
        public IEnumerator EverySeat_CanBeAimedAtFromWhereYouStand_AndYouStandUpOntoTheWalkway()
        {
            yield return null;
            foreach (SeatSpot seat in Object.FindObjectsByType<SeatSpot>())
            {
                Assert.IsTrue(TrainCarSpec.IsWalkable(seat.StandPosition), $"{seat.SeatCenter} 站起來的位置不在走道上");
                IInteractable aimed = AimFrom(seat.StandPosition, seat.SeatCenter);
                Assert.AreSame(seat, aimed, $"站在 {seat.StandPosition} 看座位 {seat.SeatCenter}，準心被別的東西擋住：{aimed?.InteractableName}");
            }
        }

        [UnityTest]
        public IEnumerator EveryStrap_CanBeAimedAtFromTheAisle()
        {
            yield return null;
            foreach (GrabHandle strap in Object.FindObjectsByType<GrabHandle>().Where(h => h.name == "吊環"))
            {
                Vector3 p = strap.transform.position;
                var standOn = new Vector3(Mathf.Sign(p.x) * (Mathf.Abs(p.x) - 0.3f), 0f, p.z - 0.35f);
                IInteractable aimed = AimFrom(TrainCarSpec.ClampToWalkable(standOn), p);
                Assert.AreSame(strap, aimed, $"吊環 {p} 對不到準心：{aimed?.InteractableName}");
            }
        }

        [UnityTest]
        public IEnumerator Poles_CanBeAimedAtFromTheAisle()
        {
            yield return null;
            foreach (GrabHandle pole in Object.FindObjectsByType<GrabHandle>().Where(h => h.name == "扶桿"))
            {
                Vector3 p = pole.transform.position;
                var standOn = new Vector3(0f, 0f, p.z - 0.4f);
                IInteractable aimed = AimFrom(standOn, new Vector3(p.x, 1.2f, p.z));
                Assert.AreSame(pole, aimed, $"扶桿 {p} 對不到準心：{aimed?.InteractableName}");
            }
        }
    }
}
