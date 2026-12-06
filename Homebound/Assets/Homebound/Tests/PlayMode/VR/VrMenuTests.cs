using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Save;
using Homebound.VR;

namespace Homebound.Tests.VR
{
    /// <summary>
    /// 2026-12-06 試玩回饋的 VR 修正：頭盔裡的選單（手把操作）、選單開著時扳機只給選單、平滑轉向、左搖桿按下切換走路速度、
    /// 手把沒有追蹤時手和手腕面板藏起來、指向和抓的範圍放寬。都用假的 XR，不會開 SteamVR。
    /// </summary>
    public class VrMenuTests
    {
        FakeXrSession _session;
        GameRoot _root;
        VrPlayerRig _rig;

        VrHand Right => _rig.RightHand;
        Transform Head => _rig.Camera.transform;

        [UnitySetUp]
        public IEnumerator LoadVrScene()
        {
            VrTestUtil.UseDefaultComfort();
            // 不碰使用者真的存檔（有存檔時，選班次的第一個選項是「繼續上次的進度」）
            SaveSlot.PathOverride = System.IO.Path.Combine(Application.temporaryCachePath, "【自動測試】vr_menu_" + System.Guid.NewGuid().ToString("N") + ".json");
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            _session = new FakeXrSession();
            yield return VrTestUtil.LoadVrScene(_session);
            _root = VrTestUtil.Root();
            _rig = (VrPlayerRig)_root.Rig;
            VrTestUtil.TakeOverPoses(_rig);
            Head.localPosition = new Vector3(0f, 1.6f, 0f);
            Head.localRotation = Quaternion.identity;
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

        /// <summary>打開選單，右手指著某一行、按扳機（走手的扳機處理，和真的按扳機同一條路）。</summary>
        IEnumerator Pick(string item)
        {
            if (!_rig.Menu.IsOpen) _rig.ToggleMenu();
            yield return null;
            Vector3 target = _rig.Menu.ItemCenter(item);
            Vector3 from = target + (Head.position - target).normalized * 0.4f;
            VrTestUtil.PointHand(Right, from, target);
            yield return null;
            Right.TriggerDown();
            yield return null;
        }

        [UnityTest]
        public IEnumerator Menu_BackToDesktop_ThroughTheTrigger_StopsXr()
        {
            yield return Pick(VrMenu.BackToDesktop);
            yield return null;
            Assert.IsFalse(_root.IsVr, "選單的「回到桌面」：換成桌面玩家");
            Assert.IsNull(Object.FindAnyObjectByType<VrPlayerRig>(), "VR 玩家刪掉了");
            Assert.AreEqual(1, _session.StopCalls, "XR 關掉了");
            VrTestUtil.AssertXrNotStarted("從選單回到桌面之後");
        }

        /// <summary>選單開著時，扳機只給選單：選班次的對話框收不到；關掉選單之後，扳機又回到對話框。</summary>
        [UnityTest]
        public IEnumerator MenuOpen_TheTriggerGoesToTheMenu_NotTheDepartureChoice()
        {
            _root.Commute.Begin();
            yield return null;
            yield return null;
            Assert.AreEqual(CommutePhase.ChooseDeparture, _root.Commute.Phase);
            Assert.IsTrue(_rig.Dialogue.IsVisible, "選班次的對話框在頭盔裡");

            yield return Pick(VrMenu.Close);
            Assert.IsFalse(_rig.Menu.IsOpen, "選了「關閉選單」");
            Assert.AreEqual(CommutePhase.ChooseDeparture, _root.Commute.Phase, "扳機沒有被對話框拿去選班次");

            Vector3 option = _rig.Dialogue.OptionCenter(0);
            VrTestUtil.PointHand(Right, option + (Head.position - option).normalized * 0.4f, option);
            yield return null;
            Right.TriggerDown();
            yield return null;
            yield return null;
            Assert.AreNotEqual(CommutePhase.ChooseDeparture, _root.Commute.Phase, "選單關掉之後，扳機選得到班次");
            VrTestUtil.AssertXrNotStarted("選班次之後");
        }

        /// <summary>轉向方式：選單切到平滑轉向（每次 30 度的轉向停用），再切回來；設定會記住。</summary>
        [UnityTest]
        public IEnumerator Menu_TurnMode_SwitchesToSmoothTurn_AndBack()
        {
            Assert.IsTrue(_rig.TurnProvider.enabled);
            Assert.IsFalse(_rig.SmoothTurnProvider.enabled);
            yield return Pick(VrMenu.TurnMode);
            yield return null;
            Assert.IsTrue(VrComfort.SmoothTurn, "記住平滑轉向");
            Assert.IsTrue(_rig.SmoothTurnProvider.enabled, "平滑轉向開了");
            Assert.IsFalse(_rig.TurnProvider.enabled, "每次 30 度的轉向關了");
            StringAssert.Contains("平滑", _rig.Menu.LabelOf(VrMenu.TurnMode));

            yield return Pick(VrMenu.TurnMode);
            yield return null;
            Assert.IsFalse(VrComfort.SmoothTurn);
            Assert.IsTrue(_rig.TurnProvider.enabled);
            Assert.IsFalse(_rig.SmoothTurnProvider.enabled);
        }

        /// <summary>左手按下搖桿（模擬手把）：切換走路速度；選單的那一行也會跟著變。</summary>
        [UnityTest]
        public IEnumerator LeftStickClick_TogglesWalkSpeed()
        {
            var left = InputSystem.AddDevice<XRSimulatedController>();
            InputSystem.SetDeviceUsage(left, UnityEngine.InputSystem.CommonUsages.LeftHand);
            try
            {
                yield return null;
                var idle = new XRSimulatedControllerState();
                idle.Reset();
                // WithButton 會改到呼叫它的那個變數：按下的狀態另外複製一份，放開時送的才真的是放開
                var click = idle;
                click = click.WithButton(ControllerButton.Primary2DAxisClick, true);
                Assert.IsFalse(_rig.FastWalk);
                InputSystem.QueueStateEvent(left, click);
                yield return null;
                yield return null;
                Assert.IsTrue(_rig.FastWalk, "左手按下搖桿：走快一點");
                Assert.AreEqual(VrPlayerRig.FastMoveSpeed, _rig.MoveProvider.moveSpeed, 1e-4f);
                StringAssert.Contains("快", _rig.Menu.LabelOf(VrMenu.WalkSpeed));
                InputSystem.QueueStateEvent(left, idle);
                yield return null;
                yield return null;
                InputSystem.QueueStateEvent(left, click);
                yield return null;
                yield return null;
                Assert.IsFalse(_rig.FastWalk, "再按一次：回到一般速度");
                Assert.AreEqual(VrPlayerRig.MoveSpeed, _rig.MoveProvider.moveSpeed, 1e-4f);
            }
            finally
            {
                InputSystem.RemoveDevice(left);
            }
        }

        /// <summary>
        /// 手把還沒追蹤時，手和手腕面板都藏起來（2026-12-06：一開始面板幾乎貼在臉上）；開始追蹤之後才出現。
        /// </summary>
        [UnityTest]
        public IEnumerator UntrackedHand_HidesItsVisuals_AndTheWristPanel()
        {
            VrComfort.WristPanel = true;
            var left = InputSystem.AddDevice<XRSimulatedController>();
            InputSystem.SetDeviceUsage(left, UnityEngine.InputSystem.CommonUsages.LeftHand);
            try
            {
                var untracked = new XRSimulatedControllerState();
                untracked.Reset();
                untracked.isTracked = false;
                untracked.trackingState = 0;
                InputSystem.QueueStateEvent(left, untracked);
                yield return null;
                yield return null;
                Assert.IsFalse(_rig.LeftHand.IsTracked);
                Assert.IsFalse(_rig.LeftHand.VisualsShown, "沒有追蹤：手藏起來");
                Assert.IsFalse(_rig.WristPanel.Visible, "沒有追蹤：手腕面板也藏起來");

                var tracked = untracked;
                tracked.isTracked = true;
                tracked.trackingState = (int)(UnityEngine.XR.InputTrackingState.Position | UnityEngine.XR.InputTrackingState.Rotation);
                InputSystem.QueueStateEvent(left, tracked);
                yield return null;
                yield return null;
                Assert.IsTrue(_rig.LeftHand.IsTracked);
                Assert.IsTrue(_rig.LeftHand.VisualsShown, "開始追蹤：手出現");
                Assert.IsTrue(_rig.WristPanel.Visible, "手腕面板（設定是開）也出現");
            }
            finally
            {
                InputSystem.RemoveDevice(left);
            }
        }

        /// <summary>
        /// 真的頭盔、手把還沒連上（沒有綁到任何手把）：兩隻手和手腕面板都藏起來，不會停在預設的位置；
        /// 左手手把連上、開始追蹤，左手和手腕面板才出現，右手還沒有手把就繼續藏著。
        /// </summary>
        [UnityTest]
        public IEnumerator RealHeadset_BeforeTheControllersConnect_HandsAndWristPanelAreHidden()
        {
            VrComfort.WristPanel = true;
            _session.ExpectsDisplay = true; // 假裝是真的頭盔（其實什麼都沒有啟動）
            yield return null;
            yield return null;
            Assert.IsTrue(_rig.ExpectsRealDevices);
            Assert.IsFalse(_rig.LeftHand.IsTracked, "真的頭盔、還沒有手把：當作沒有追蹤");
            Assert.IsFalse(_rig.LeftHand.VisualsShown, "左手藏起來");
            Assert.IsFalse(_rig.RightHand.VisualsShown, "右手藏起來");
            Assert.IsFalse(_rig.WristPanel.Visible, "手腕面板（設定是開）也藏起來");

            var left = VrTestUtil.AddController(HandSide.Left);
            try
            {
                VrTestUtil.SendPose(left, new Vector3(-0.2f, 1.2f, 0.3f));
                yield return null;
                yield return null;
                Assert.IsTrue(_rig.LeftHand.IsTracked, "左手手把連上、有追蹤");
                Assert.IsTrue(_rig.LeftHand.VisualsShown, "左手出現");
                Assert.IsTrue(_rig.WristPanel.Visible, "手腕面板出現");
                Assert.IsFalse(_rig.RightHand.IsTracked);
                Assert.IsFalse(_rig.RightHand.VisualsShown, "右手還沒有手把：繼續藏著");
            }
            finally
            {
                InputSystem.RemoveDevice(left);
            }
        }

        /// <summary>
        /// 手伸到選單前面時看得到手：選單永遠畫在最上層，手要排在它之後畫（2026-12-06 檢查「手不見了」時發現會被蓋住）。
        /// 用鏡頭畫一張圖、數手背的位置有多少綠色像素（手、袖口、袖子暫時換成亮綠色的純色材質，畫的順序照舊；只數、不存圖）。
        /// 對照組：改回原本的畫法（手排在面板之前），同一個位置應該被選單蓋住，證明這個檢查看得出差別。
        /// 真人的手有前臂和袖子：手指朝右、手背朝著眼睛擺（指著選單的話，前臂和袖子會擋在眼睛和手之間）。
        /// </summary>
        [UnityTest]
        public IEnumerator HandInFrontOfTheMenu_IsDrawnOverIt()
        {
            _rig.ToggleMenu();
            yield return null;
            Assert.IsTrue(_rig.Menu.IsOpen);
            Vector3 item = _rig.Menu.ItemCenter(VrMenu.TurnMode);
            // 手放在眼睛和選單之間（離眼睛 35 公分），手指朝右、手背朝著眼睛
            Vector3 at = Head.position + (item - Head.position).normalized * 0.35f;
            VrTestUtil.PointHand(Right, at, at + Head.right);
            yield return null;
            AssertDrawnAfterThePanels(Right);

            using (var green = new GreenHand(Right))
            {
                float now = GreenAround(BackOfHand(Right));
                green.DrawBeforeThePanels();
                float before = GreenAround(BackOfHand(Right));
                Assert.Less(before, 0.2f, $"對照組：手排在面板之前畫，會被選單蓋住（綠色 {before:P0}）");
                Assert.Greater(now, 0.8f, $"手伸到選單前面，看得到手（綠色 {now:P0}）");
            }
        }

        /// <summary>
        /// 手腕面板和手照深度互相遮擋（面板排在手之後畫，VrText.OverHandsOrder）：右手在面板後面時被面板擋住，
        /// 右手在面板前面時看得到手。面板不寫深度，如果排在手之前，手在後面也會整個畫到面板上。
        /// </summary>
        [UnityTest]
        public IEnumerator WristPanel_AndTheOtherHand_HideEachOtherByDepth()
        {
            VrComfort.WristPanel = true;
            // 左手放在眼睛前下方，手腕面板（手把上方 10 公分、往手腕 6 公分）剛好在眼睛正前方 35 公分
            VrTestUtil.PointHand(_rig.LeftHand, Head.TransformPoint(new Vector3(0f, -0.10f, 0.41f)), Head.TransformPoint(new Vector3(0f, -0.10f, 1.41f)));
            yield return null;
            yield return null;
            Assert.IsTrue(_rig.WristPanel.Visible, "手腕面板開著");
            Assert.Less(Vector3.Distance(_rig.WristPanel.transform.position, Head.TransformPoint(new Vector3(0f, 0f, 0.35f))), 0.01f, "面板在眼睛正前方 35 公分");

            AssertDrawnAfterThePanels(Right);
            using (new GreenHand(Right))
            {
                // 手指朝右、手背朝著眼睛（前臂和袖子往左伸，整隻手和面板的前後關係一致）
                VrTestUtil.PointHand(Right, Head.TransformPoint(new Vector3(0.03f, 0f, 0.6f)), Head.TransformPoint(new Vector3(1.03f, 0f, 0.6f)));
                yield return null;
                float behind = GreenAround(BackOfHand(Right));
                VrTestUtil.PointHand(Right, Head.TransformPoint(new Vector3(0.03f, 0f, 0.25f)), Head.TransformPoint(new Vector3(1.03f, 0f, 0.25f)));
                yield return null;
                float front = GreenAround(BackOfHand(Right));
                Assert.Less(behind, 0.2f, $"右手在手腕面板後面：被面板擋住（綠色 {behind:P0}）");
                Assert.Greater(front, 0.8f, $"右手在手腕面板前面：看得到手（綠色 {front:P0}）");
            }
        }

        /// <summary>手背中心（世界座標）：手背朝著眼睛時，這一點一定在手上。</summary>
        static Vector3 BackOfHand(VrHand hand)
        {
            Assert.IsNotNull(hand.Model, "手的模型（真人的手）應該建好了");
            return hand.Model.transform.TransformPoint(hand.Model.BackOfHand);
        }

        /// <summary>手的外觀（手、袖口、袖子）都排在對話框、選單之後畫：renderer 的 sortingOrder 和材質的 renderQueue。</summary>
        static void AssertDrawnAfterThePanels(VrHand hand)
        {
            foreach (Renderer renderer in hand.Model.Renderers)
            {
                Assert.AreEqual(VrHand.DrawOrder, renderer.sortingOrder, renderer.name + " 的 sortingOrder");
                foreach (Material material in renderer.sharedMaterials)
                    Assert.AreEqual(VrHand.DrawQueue, material.renderQueue, renderer.name + " 的材質 renderQueue");
            }
        }

        /// <summary>
        /// 暫時把手的外觀換成亮綠色：複製真正的手的材質（同一個 shader，寫深度、畫的順序都一樣），
        /// 亮部、陰影色設成黑色，自發光設成綠色（燈光怎麼照都是同一個綠，數像素才準），結束時換回來。
        /// </summary>
        sealed class GreenHand : System.IDisposable
        {
            readonly Renderer[] _renderers;
            readonly Material[][] _original;
            readonly System.Collections.Generic.List<Material> _green = new System.Collections.Generic.List<Material>();

            public GreenHand(VrHand hand)
            {
                _renderers = hand.Model.Renderers;
                _original = new Material[_renderers.Length][];
                for (int i = 0; i < _renderers.Length; i++)
                {
                    _original[i] = _renderers[i].sharedMaterials;
                    var replaced = new Material[_original[i].Length];
                    for (int m = 0; m < replaced.Length; m++)
                    {
                        Material green = new Material(_original[i][m]) { name = "【自動測試】綠色的手" };
                        foreach (string color in new[] { "_Color", "_BaseColor", "_ShadeColor" })
                            if (green.HasProperty(color)) green.SetColor(color, Color.black);
                        green.SetColor("_EmissionColor", Color.green);
                        green.EnableKeyword("_EMISSION"); // URP Lit 才需要；MToon 沒有自發光貼圖時直接用 _EmissionColor
                        Assert.AreEqual(_original[i][m].renderQueue, green.renderQueue);
                        replaced[m] = green;
                        _green.Add(green);
                    }
                    _renderers[i].sharedMaterials = replaced;
                }
            }

            /// <summary>對照組：改回「手排在面板之前畫」。</summary>
            public void DrawBeforeThePanels()
            {
                foreach (Renderer renderer in _renderers) renderer.sortingOrder = 0;
                foreach (Material material in _green) material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;
            }

            public void Dispose()
            {
                for (int i = 0; i < _renderers.Length; i++)
                {
                    _renderers[i].sharedMaterials = _original[i];
                    _renderers[i].sortingOrder = VrHand.DrawOrder;
                }
                foreach (Material material in _green) Object.Destroy(material);
            }
        }

        /// <summary>從頭盔的鏡頭畫一張 640×360 的圖，回傳 world 位置附近 9×9 像素裡綠色的比例。</summary>
        float GreenAround(Vector3 world)
        {
            const int width = 640;
            const int height = 360;
            Camera camera = _rig.Camera;
            camera.aspect = (float)width / height;
            try
            {
                Vector3 v = camera.WorldToViewportPoint(world);
                Assert.Greater(v.z, 0f, "手在鏡頭前面");
                Color32[] pixels = VrTestUtil.RenderPixels(camera, width, height);
                int cx = Mathf.RoundToInt(v.x * width);
                int cy = Mathf.RoundToInt(v.y * height);
                int green = 0;
                int total = 0;
                for (int y = cy - 4; y <= cy + 4; y++)
                    for (int x = cx - 4; x <= cx + 4; x++)
                    {
                        if (x < 0 || y < 0 || x >= width || y >= height) continue;
                        Color32 c = pixels[y * width + x];
                        total++;
                        if (c.g > 120 && c.g > 2 * c.r && c.g > 2 * c.b) green++;
                    }
                return total > 0 ? (float)green / total : 0f;
            }
            finally
            {
                camera.ResetAspect();
            }
        }

        /// <summary>放寬的範圍：手離吊環 12 公分也抓得到；手把指著 2.6 公尺外的東西也指得到（桌面準心只有 2 公尺）。</summary>
        [UnityTest]
        public IEnumerator WiderReach_GrabsAt12cm_AndPointsBeyondTwoMeters()
        {
            GrabHandle strap = Object.FindObjectsByType<GrabHandle>().Where(h => h.name == "吊環")
                .OrderBy(h => VrTestUtil.Flat(h.transform.position, Head.position)).First();
            Vector3 c = strap.GetComponent<Collider>().bounds.ClosestPoint(Head.position);
            VrTestUtil.PointHand(Right, c + Vector3.down * 0.12f, c + Vector3.down * 0.12f + Vector3.forward);
            yield return null;
            IntentResult? grab = Right.GripDown();
            Assert.IsTrue(grab.HasValue && grab.Value.Accepted, "離吊環 12 公分也抓得到");
            Assert.IsTrue(strap.IsHeld);
            Right.GripUp();

            // 空中放一個測試用的東西，避開車廂裡的扶桿
            var target = GameObject.CreatePrimitive(PrimitiveType.Cube);
            target.name = "【自動測試】遠處的東西";
            target.transform.localScale = Vector3.one * 0.2f;
            target.AddComponent<Rigidbody>().isKinematic = true;
            var item = target.AddComponent<PickupItem>();
            try
            {
                Vector3 from = Head.position + Vector3.up * 8f;
                target.transform.position = from + Vector3.forward * 2.6f;
                Physics.SyncTransforms();
                VrTestUtil.PointHand(Right, from, target.transform.position);
                yield return null;
                Right.Refresh();
                Assert.AreSame(item, Right.Aimed, "2.6 公尺外指得到");
            }
            finally
            {
                Object.Destroy(target);
            }
            VrTestUtil.AssertXrNotStarted("範圍測試");
        }
    }
}
