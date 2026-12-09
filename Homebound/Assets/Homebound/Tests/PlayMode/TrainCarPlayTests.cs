using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Passengers;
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
            // M4 以前的測試假設車廂是空的（瞄準每個座位、走道通行）；有乘客的情況見 M5PassengerPlayTests
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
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
        public IEnumerator DoorButtons_AreBesideTheSecondDoor_OnTheSideThatOpens_AndCanBeAimedAt()
        {
            yield return null;
            // 2026-12-09：開門鈕、關門鈕（沒有作用的道具）搬到會開門的那一側（TrainExteriorSpec.PlatformSide，車廂的 +X）
            Transform car = GameObject.Find("TrainCar").transform;
            PressButton[] buttons = Object.FindObjectsByType<PressButton>();
            Assert.AreEqual(2, buttons.Length, "門邊的開門鈕、關門鈕");
            float doorEdge = TrainCarSpec.DoorCenters[1] + TrainCarSpec.DoorWidth / 2f;
            foreach (PressButton button in buttons)
            {
                Bounds b = button.GetComponent<Collider>().bounds;
                Vector3 local = car.InverseTransformPoint(b.center);
                Assert.AreEqual(TrainExteriorSpec.PlatformSide, (int)Mathf.Sign(local.x), $"{button.InteractableName} 在會開門的那一側");
                Assert.LessOrEqual(Mathf.Abs(local.x) + b.extents.x, TrainCarSpec.HalfWidth + 1e-3f, $"{button.InteractableName} 貼在車內的牆面上（碰不到滑進牆裡的門板）");
                Assert.That(local.z - b.extents.z, Is.InRange(doorEdge, doorEdge + 0.15f), $"{button.InteractableName} 在第 2 道門旁邊的門柱上（門的開口外面）");
                Assert.IsTrue(LocationAudit.CanAimAt(_root.Location.Walkable, button), $"從走得到的地方對得到{button.InteractableName}");
            }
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

        [UnityTest]
        public IEnumerator WindowScenery_MovesTowardTheRear_AndWrapsAround()
        {
            var scenery = Object.FindAnyObjectByType<WindowScenery>();
            Assert.IsNotNull(scenery, "窗外要有 3D 街景");
            Assert.Greater(scenery.speed, 0f);
            Transform segment = scenery.Segments[1];
            float before = segment.localPosition.z;
            float start = Time.time;
            yield return new WaitForSeconds(1f);
            float moved = before - segment.localPosition.z;
            float expected = scenery.speed * (Time.time - start);
            Assert.AreEqual(expected, moved, expected * 0.15f + 0.5f, "街景應該照列車速度往車尾方向移動");

            // 最後面那段離開範圍後，要接到最前面（街景才能一直跑下去）
            float total = WindowScenery.SegmentLength * WindowScenery.SegmentCount;
            Transform rear = scenery.Segments.OrderBy(s => s.localPosition.z).First();
            rear.localPosition = new Vector3(0f, 0f, -total / 2f + 0.01f);
            // 至少兩幀、而且至少走 0.05 秒的遊戲時間（約 0.9 公尺）才看：沒有視窗的 Editor 一幀可能不到 0.2 毫秒，
            // 兩幀走不完這 1 公分（2026-12-09 實測：按鈕改回原位也一樣時過時不過），檢查的內容不變
            float placedAt = Time.time;
            yield return null;
            yield return null;
            while (Time.time - placedAt < 0.05f) yield return null;
            Assert.Greater(rear.localPosition.z, 0f, "最後面那段應該移到最前面");
        }

        [UnityTest]
        public IEnumerator WindowScenery_HasNoColliders_AndStaysOutsideTheCar()
        {
            yield return null;
            var scenery = Object.FindAnyObjectByType<WindowScenery>();
            Assert.AreEqual(0, scenery.GetComponentsInChildren<Collider>().Length, "窗外的街景不能擋住準心或物理");
            // 車廂內部（地板到天花板）；窗外街景的每一個頂點都要在外面
            var carInside = new Bounds(new Vector3(0f, TrainCarSpec.CeilingHeight / 2f, 0f),
                new Vector3(TrainCarSpec.InteriorWidth + 0.1f, TrainCarSpec.CeilingHeight, TrainCarSpec.InteriorLength));
            int checkedVertices = 0;
            foreach (MeshFilter filter in scenery.GetComponentsInChildren<MeshFilter>())
            {
                Matrix4x4 toWorld = filter.transform.localToWorldMatrix;
                foreach (Vector3 v in filter.sharedMesh.vertices)
                {
                    Vector3 world = toWorld.MultiplyPoint3x4(v);
                    Assert.IsFalse(carInside.Contains(world), $"{filter.name} 的頂點 {world} 穿進了車廂");
                    checkedVertices++;
                }
            }
            Assert.Greater(checkedVertices, 1000);
        }
    }
}
