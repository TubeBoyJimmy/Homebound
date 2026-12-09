using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Passengers;
using Homebound.VR;

namespace Homebound.Tests.VR
{
    /// <summary>
    /// 真人的手（v0 2026-12-06；v1 2026-12-07 改成從人形模型的手做出來，過渡版是女主角的手改成成年男性的比例）：
    /// 手的模型、手指跟著扳機／握把／觸碰動（HandPoseDriver）、抓吊環或扶桿時換成握持的手勢、握扶桿時手指包住扶桿、
    /// 戳按鈕的指尖、外觀沒有碰撞體、畫的順序、F12 來回切換。都用假的 XR，不會開 SteamVR。
    /// </summary>
    public class VrHandTests
    {
        const float Exact = 0.05f; // 度

        static VrHandAssets Assets()
        {
            VrHandAssets assets = VrHandAssets.Load();
            Assert.IsNotNull(assets, "找不到 Content/VR/Hands/Resources/HB_PlayerHands.asset（Homebound/VR/重建玩家的手）");
            Assert.IsTrue(assets.HasAllPoses, "七個手勢都要在");
            return assets;
        }

        static Quaternion[] Evaluate(HandPoseInputs inputs, HandSide side)
        {
            var output = new Quaternion[HandBones.Count];
            HandPoseDriver.Evaluate(Assets(), side, inputs, output);
            return output;
        }

        static void AssertBones(Quaternion[] actual, HandPoseId pose, int from, int to, HandSide side, string what, float tolerance = Exact)
        {
            HandPose expected = Assets().Pose(pose);
            for (int i = from; i < to; i++)
                Assert.LessOrEqual(Quaternion.Angle(actual[i], expected.Rotation(side, i)), tolerance, $"{what}：{HandBones.Name(i, side)} 應該是 {pose}");
        }

        // ---- 素材 ----

        /// <summary>兩隻手、七個手勢；每隻手（含袖子）2–6k 三角形；手長（腕關節到中指尖）18.5–19.5 公分；沒有碰撞體。</summary>
        [Test]
        public void Assets_BothHands_TriangleBudget_HandLength_NoColliders()
        {
            VrHandAssets assets = Assets();
            foreach (HandSide side in new[] { HandSide.Left, HandSide.Right })
            {
                VrHandModel prefab = assets.Prefab(side);
                Assert.IsNotNull(prefab, side + " 的 prefab");
                Assert.AreEqual(side, prefab.Side);
                Assert.AreEqual(HandBones.Count, prefab.BoneCount);
                for (int i = 0; i < HandBones.Count; i++) Assert.AreEqual(HandBones.Name(i, side), prefab.Bone(i).name);
                int triangles = prefab.Skin.sharedMesh.triangles.Length / 3
                    + prefab.Cuff.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3
                    + prefab.Sleeve.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3;
                Assert.That(triangles, Is.InRange(2000, 6000), $"{side}：手＋袖子的三角形數");
                Assert.IsEmpty(prefab.GetComponentsInChildren<Collider>(true), "手的外觀不能有碰撞體（R13）");
                float length = MeasureHandLength(prefab);
                Assert.That(length, Is.InRange(0.185f, 0.195f), $"{side}：手長 {length * 100f:F1} 公分");
            }
        }

        /// <summary>從網格量手長：綁定姿勢（手指伸直）時，腕關節到中指第 3 節的頂點沿手的方向最遠的距離。</summary>
        static float MeasureHandLength(VrHandModel prefab)
        {
            Mesh mesh = prefab.Skin.sharedMesh;
            Transform[] bones = prefab.Skin.bones;
            string s = HandBones.Suffix(prefab.Side);
            int hand = System.Array.FindIndex(bones, b => b.name == "hand_" + s);
            int knuckle = System.Array.FindIndex(bones, b => b.name == "middle_01_" + s);
            int tip = System.Array.FindIndex(bones, b => b.name == "middle_03_" + s);
            Vector3 wrist = mesh.bindposes[hand].inverse.GetColumn(3);
            Vector3 direction = ((Vector3)mesh.bindposes[knuckle].inverse.GetColumn(3) - wrist).normalized;
            Vector3[] vertices = mesh.vertices;
            BoneWeight[] weights = mesh.boneWeights;
            float length = 0f;
            for (int i = 0; i < vertices.Length; i++)
            {
                BoneWeight w = weights[i];
                int dominant = w.weight0 >= w.weight1 && w.weight0 >= w.weight2 && w.weight0 >= w.weight3 ? w.boneIndex0
                    : w.weight1 >= w.weight2 && w.weight1 >= w.weight3 ? w.boneIndex1 : w.weight2 >= w.weight3 ? w.boneIndex2 : w.boneIndex3;
                if (dominant == tip) length = Mathf.Max(length, Vector3.Dot(vertices[i] - wrist, direction));
            }
            return length;
        }

        /// <summary>手指的 15 根骨頭照順序對應到 Unity 人形骨架的指節（建立器靠這個從任何人形模型找骨頭），左右手不重複。</summary>
        [Test]
        public void FingerBones_AreTheHumanoidFingerJoints_InOrder()
        {
            Assert.AreEqual(HumanBodyBones.RightThumbProximal, HandBones.Humanoid(HandBones.Thumb, HandSide.Right));
            Assert.AreEqual(HumanBodyBones.RightIndexIntermediate, HandBones.Humanoid(HandBones.Index + 1, HandSide.Right));
            Assert.AreEqual(HumanBodyBones.LeftLittleDistal, HandBones.Humanoid(HandBones.Pinky + 2, HandSide.Left));
            var all = new System.Collections.Generic.HashSet<HumanBodyBones>();
            foreach (HandSide side in new[] { HandSide.Left, HandSide.Right })
                for (int i = 0; i < HandBones.Count; i++)
                {
                    HumanBodyBones bone = HandBones.Humanoid(i, side);
                    Assert.IsTrue(all.Add(bone), $"{HandBones.Name(i, side)} → {bone} 重複了");
                    StringAssert.StartsWith(side == HandSide.Left ? "Left" : "Right", bone.ToString());
                    StringAssert.Contains(new[] { "Thumb", "Index", "Middle", "Ring", "Little" }[i / 3], bone.ToString());
                    StringAssert.EndsWith(new[] { "Proximal", "Intermediate", "Distal" }[i % 3], bone.ToString());
                }
            Assert.AreEqual(30, all.Count);
        }

        /// <summary>
        /// 握扶桿的手勢（擺在 prefab 上、蒙皮算出來）：四指和拇指的表面都在扶桿（半徑 1.7 公分，就是握把的 Z 軸）外面，
        /// 而且四指的指尖確實包在扶桿旁邊（不是張開的手）。左右手都一樣。
        /// </summary>
        [Test]
        public void GripPole_FingersAndThumbWrapAroundThePole_WithoutGoingInside()
        {
            VrHandAssets assets = Assets();
            HandPose pole = assets.Pose(HandPoseId.GripPole);
            foreach (HandSide side in new[] { HandSide.Left, HandSide.Right })
            {
                VrHandModel model = Object.Instantiate(assets.Prefab(side));
                var baked = new Mesh();
                try
                {
                    for (int i = 0; i < HandBones.Count; i++) model.Bone(i).localRotation = pole.Rotation(side, i);
                    model.Skin.BakeMesh(baked, true);
                    Matrix4x4 toModel = model.transform.worldToLocalMatrix * model.Skin.transform.localToWorldMatrix;
                    Vector3[] vertices = baked.vertices;
                    BoneWeight[] weights = model.Skin.sharedMesh.boneWeights;
                    Transform[] bones = model.Skin.bones;
                    float fingerMin = float.MaxValue, thumbMin = float.MaxValue, tipSum = 0f;
                    int tips = 0;
                    for (int v = 0; v < vertices.Length; v++)
                    {
                        BoneWeight w = weights[v];
                        int dominant = w.weight0 >= w.weight1 && w.weight0 >= w.weight2 && w.weight0 >= w.weight3 ? w.boneIndex0
                            : w.weight1 >= w.weight2 && w.weight1 >= w.weight3 ? w.boneIndex1 : w.weight2 >= w.weight3 ? w.boneIndex2 : w.boneIndex3;
                        int finger = System.Array.FindIndex(Enumerable.Range(0, HandBones.Count).ToArray(), i => bones[dominant] == model.Bone(i));
                        if (finger < 0) continue;
                        Vector3 p = toModel.MultiplyPoint3x4(vertices[v]);
                        float d = new Vector2(p.x, p.y).magnitude;
                        if (finger < HandBones.Index) thumbMin = Mathf.Min(thumbMin, d);
                        else
                        {
                            fingerMin = Mathf.Min(fingerMin, d);
                            if (finger % 3 == 2) { tipSum += d; tips++; }
                        }
                    }
                    Assert.GreaterOrEqual(fingerMin, 0.016f, $"{side}：四指離扶桿中心 {fingerMin * 100f:F2} 公分（扶桿半徑 1.7）");
                    Assert.GreaterOrEqual(thumbMin, 0.016f, $"{side}：拇指離扶桿中心 {thumbMin * 100f:F2} 公分（扶桿半徑 1.7）");
                    Assert.Less(tipSum / tips, 0.035f, $"{side}：四指的第 3 節平均離扶桿中心 {tipSum / tips * 100f:F2} 公分，應該包在扶桿旁邊");
                }
                finally
                {
                    Object.Destroy(baked);
                    Object.Destroy(model.gameObject);
                }
            }
        }

        // ---- 手指的規則（純計算）----

        /// <summary>七個手勢都能剛好到位：張開、放鬆、握拳、指、比讚、握吊環、握扶桿。兩隻手都一樣。</summary>
        [Test]
        public void AllSevenPoses_AreReachedExactly_ByTheirInputs()
        {
            var cases = new (HandPoseId pose, HandPoseInputs inputs, string what)[]
            {
                (HandPoseId.Open, new HandPoseInputs { HasGripTouch = true }, "什麼都沒碰（有握把觸碰的手把）"),
                (HandPoseId.Relaxed, new HandPoseInputs { TriggerTouched = true, ThumbTouched = true }, "手指放在扳機、拇指放在搖桿上"),
                (HandPoseId.Fist, new HandPoseInputs { TriggerTouched = true, Trigger = 1f, Grip = 1f, ThumbTouched = true }, "扳機、握把都按到底"),
                (HandPoseId.Point, new HandPoseInputs { Grip = 1f, ThumbTouched = true }, "握把按下、食指離開扳機"),
                (HandPoseId.ThumbUp, new HandPoseInputs { TriggerTouched = true, Trigger = 1f, Grip = 1f }, "握拳、拇指離開按鍵"),
                (HandPoseId.GripStrap, new HandPoseInputs { Held = HandGripKind.Strap, Trigger = 0.3f }, "抓著吊環（不管按鍵）"),
                (HandPoseId.GripPole, new HandPoseInputs { Held = HandGripKind.Pole, ThumbTouched = true }, "抓著扶桿（不管按鍵）"),
            };
            foreach (HandSide side in new[] { HandSide.Left, HandSide.Right })
                foreach (var c in cases)
                    AssertBones(Evaluate(c.inputs, side), c.pose, 0, HandBones.Count, side, $"{side} {c.what}");
        }

        /// <summary>食指：沒碰扳機是 Open；碰到變 Relaxed；扳機 0→1 從 Relaxed 混到 Fist，每一節都單調變化。沒有觸碰感應的手把：扳機有值就算碰到。</summary>
        [Test]
        public void Index_FollowsTheTriggerTouchAndValue_Monotonically()
        {
            const HandSide side = HandSide.Right;
            AssertBones(Evaluate(new HandPoseInputs(), side), HandPoseId.Open, HandBones.Index, HandBones.Middle, side, "沒碰扳機");
            AssertBones(Evaluate(new HandPoseInputs { TriggerTouched = true }, side), HandPoseId.Relaxed, HandBones.Index, HandBones.Middle, side, "碰到扳機");
            AssertBones(Evaluate(new HandPoseInputs { TriggerTouched = true, Trigger = 1f }, side), HandPoseId.Fist, HandBones.Index, HandBones.Middle, side, "扳機按到底");
            AssertBones(Evaluate(new HandPoseInputs { Trigger = 1f }, side), HandPoseId.Fist, HandBones.Index, HandBones.Middle, side, "沒有觸碰感應、扳機按到底");
            AssertMonotonic(t => new HandPoseInputs { TriggerTouched = true, Trigger = t }, HandPoseId.Relaxed, HandPoseId.Fist, HandBones.Index, HandBones.Middle, "扳機");
        }

        /// <summary>中指、無名指、小指：握把 0→1 從 Relaxed 混到 Fist（單調）。有握把觸碰的手把：沒碰到是 Open、碰到是 Relaxed。</summary>
        [Test]
        public void OtherFingers_FollowTheGrip_Monotonically()
        {
            const HandSide side = HandSide.Left;
            AssertBones(Evaluate(new HandPoseInputs(), side), HandPoseId.Relaxed, HandBones.Middle, HandBones.Count, side, "握把沒按（沒有握把觸碰）");
            AssertBones(Evaluate(new HandPoseInputs { Grip = 1f }, side), HandPoseId.Fist, HandBones.Middle, HandBones.Count, side, "握把按到底");
            AssertBones(Evaluate(new HandPoseInputs { HasGripTouch = true }, side), HandPoseId.Open, HandBones.Middle, HandBones.Count, side, "沒碰握把（有握把觸碰）");
            AssertBones(Evaluate(new HandPoseInputs { HasGripTouch = true, GripTouched = true }, side), HandPoseId.Relaxed, HandBones.Middle, HandBones.Count, side, "碰到握把");
            AssertMonotonic(g => new HandPoseInputs { Grip = g }, HandPoseId.Relaxed, HandPoseId.Fist, HandBones.Middle, HandBones.Count, "握把");
            // 食指沒碰扳機時，握把按下會漸漸伸直成「指」
            AssertMonotonic(g => new HandPoseInputs { Grip = g }, HandPoseId.Open, HandPoseId.Point, HandBones.Index, HandBones.Middle, "握把（食指伸直）");
        }

        /// <summary>拇指：碰到搖桿、A／B／X／Y 就壓下（Relaxed → 握把按下時 Fist）；都沒碰到就伸直（Open → 握把按下時 ThumbUp）。</summary>
        [Test]
        public void Thumb_IsDownWhenTouching_AndExtendedWhenNot()
        {
            const HandSide side = HandSide.Right;
            AssertBones(Evaluate(new HandPoseInputs { ThumbTouched = true }, side), HandPoseId.Relaxed, HandBones.Thumb, HandBones.Index, side, "拇指碰到");
            AssertBones(Evaluate(new HandPoseInputs { ThumbTouched = true, Grip = 1f }, side), HandPoseId.Fist, HandBones.Thumb, HandBones.Index, side, "拇指碰到、握拳");
            AssertBones(Evaluate(new HandPoseInputs(), side), HandPoseId.Open, HandBones.Thumb, HandBones.Index, side, "拇指沒碰到、手張開");
            AssertBones(Evaluate(new HandPoseInputs { Grip = 1f }, side), HandPoseId.ThumbUp, HandBones.Thumb, HandBones.Index, side, "拇指沒碰到、握拳");
            AssertMonotonic(g => new HandPoseInputs { ThumbTouched = true, Grip = g }, HandPoseId.Relaxed, HandPoseId.Fist, HandBones.Thumb, HandBones.Index, "握把（拇指壓著）");
        }

        /// <summary>輸入從 0 到 1：每根骨頭離 from 越來越遠、離 to 越來越近（容許 0.01 度的誤差）。</summary>
        static void AssertMonotonic(System.Func<float, HandPoseInputs> inputs, HandPoseId from, HandPoseId to, int first, int end, string what)
        {
            const HandSide side = HandSide.Right;
            HandPose a = Assets().Pose(from), b = Assets().Pose(to);
            var lastFrom = new float[HandBones.Count];
            var lastTo = new float[HandBones.Count];
            for (int i = first; i < end; i++)
            {
                lastFrom[i] = -1f;
                lastTo[i] = float.MaxValue;
            }
            bool moved = false;
            for (int step = 0; step <= 10; step++)
            {
                Quaternion[] r = Evaluate(inputs(step / 10f), side);
                for (int i = first; i < end; i++)
                {
                    float dFrom = Quaternion.Angle(r[i], a.Rotation(side, i));
                    float dTo = Quaternion.Angle(r[i], b.Rotation(side, i));
                    Assert.GreaterOrEqual(dFrom, lastFrom[i] - 0.01f, $"{what} {step / 10f:F1}：{HandBones.Name(i, side)} 離 {from} 應該越來越遠");
                    Assert.LessOrEqual(dTo, lastTo[i] + 0.01f, $"{what} {step / 10f:F1}：{HandBones.Name(i, side)} 離 {to} 應該越來越近");
                    lastFrom[i] = dFrom;
                    lastTo[i] = dTo;
                    if (dFrom > 1f) moved = true;
                }
            }
            Assert.IsTrue(moved, $"{what}：{from} 和 {to} 應該不一樣");
        }

        /// <summary>抓著的把手是哪一種：「吊環」是吊環，扶桿、電梯的扶手當扶桿；拿著的物品不換手勢。</summary>
        [Test]
        public void HeldKind_StrapPoleOrNothing()
        {
            var strap = new GameObject("吊環").AddComponent<GrabHandle>();
            var pole = new GameObject("扶桿").AddComponent<GrabHandle>();
            var rail = new GameObject("扶手").AddComponent<GrabHandle>();
            var item = new GameObject("【自動測試】物品").AddComponent<PickupItem>();
            try
            {
                Assert.AreEqual(HandGripKind.Strap, VrHand.HeldKind(strap));
                Assert.AreEqual(HandGripKind.Pole, VrHand.HeldKind(pole));
                Assert.AreEqual(HandGripKind.Pole, VrHand.HeldKind(rail));
                Assert.AreEqual(HandGripKind.None, VrHand.HeldKind(item));
                Assert.AreEqual(HandGripKind.None, VrHand.HeldKind(null));
            }
            finally
            {
                Object.Destroy(strap.gameObject);
                Object.Destroy(pole.gameObject);
                Object.Destroy(rail.gameObject);
                Object.Destroy(item.gameObject);
            }
        }

        // ---- VR 場景裡（假的 XR）----

        GameRoot _root;
        VrPlayerRig _rig;

        VrHand Right => _rig.RightHand;
        VrHand Left => _rig.LeftHand;
        Transform Head => _rig.Camera.transform;
        InteractionRouter Router => _root.Router;

        IEnumerator LoadScene()
        {
            VrTestUtil.UseDefaultComfort();
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            yield return VrTestUtil.LoadVrScene(new FakeXrSession());
            _root = VrTestUtil.Root();
            _rig = (VrPlayerRig)_root.Rig;
            VrTestUtil.TakeOverPoses(_rig);
            Head.localPosition = new Vector3(0f, 1.6f, 0f);
            Head.localRotation = Quaternion.identity;
            Left.transform.position = Head.position + new Vector3(-0.3f, -0.7f, 0f);
            Right.transform.position = Head.position + new Vector3(0.3f, -0.7f, 0f);
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            VrTestUtil.RestoreComfort();
            VrBootstrap.SessionOverride = null;
            PassengerCrowd.DensityOverride = null;
        }

        /// <summary>
        /// 測試接管了手的位置（姿勢元件關著）時，Unity 的視窗取得焦點不能把姿勢元件重新打開、把手拉走。
        /// 2026-12-10：全部的測試跑到一半視窗被點到，手沖的測試每次壞不同的一題（抓到別的東西、放開變成掉下去）。
        /// </summary>
        [UnityTest]
        public IEnumerator WindowGainingFocus_DoesNotTurnBackOnAPoseDriverTheTestTurnedOff()
        {
            yield return LoadScene();
            var drivers = new[]
            {
                Left.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>(),
                Right.GetComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>(),
            };
            foreach (var driver in drivers) Assert.IsFalse(driver.enabled, "測試接管了手的位置（VrTestUtil.TakeOverPoses）");
            Vector3 left = Left.transform.position, right = Right.transform.position;

            // 視窗取得焦點時 VrPlayerRig 做的事（Application.focusChanged 不能從外面觸發，直接呼叫它接的那個方法）
            System.Reflection.MethodInfo onFocus = typeof(VrPlayerRig).GetMethod("OnFocusChanged",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(onFocus, "VrPlayerRig.OnFocusChanged 改名了的話，這個測試要跟著改");
            onFocus.Invoke(_rig, new object[] { false });
            onFocus.Invoke(_rig, new object[] { true });
            yield return null;
            yield return null;

            foreach (var driver in drivers) Assert.IsFalse(driver.enabled, "原本關著的姿勢元件不能被打開");
            Assert.Less(Vector3.Distance(left, Left.transform.position), 1e-4f, "左手留在測試擺的位置");
            Assert.Less(Vector3.Distance(right, Right.transform.position), 1e-4f, "右手留在測試擺的位置");
            VrTestUtil.AssertXrNotStarted("視窗取得焦點");
        }

        /// <summary>方塊換成真人的手：兩隻手都有模型和手指驅動；沒有碰撞體；排在對話框、選單之後畫；不投影子；材質是複製的（素材不動）。</summary>
        [UnityTest]
        public IEnumerator HandModels_ReplaceTheCube_NoColliders_DrawnAfterThePanels_NoShadows()
        {
            yield return LoadScene();
            VrHandAssets assets = Assets();
            foreach (VrHand hand in new[] { Left, Right })
            {
                Assert.IsNotNull(hand.Model, hand.Side + "：手的模型");
                Assert.IsNotNull(hand.Poses, hand.Side + "：手指驅動");
                Assert.AreEqual(hand.Side, hand.Model.Side);
                Assert.IsNull(hand.transform.Find("手把外觀"), "不再有方塊");
                Assert.IsTrue(hand.VisualsShown);
                Assert.IsEmpty(hand.GetComponentsInChildren<Collider>(true), "手的外觀不能有碰撞體（R13）");
                Renderer[] prefabRenderers = assets.Prefab(hand.Side).Renderers;
                Renderer[] renderers = hand.Model.Renderers;
                for (int r = 0; r < renderers.Length; r++)
                {
                    Renderer renderer = renderers[r];
                    Assert.IsNotNull(renderer);
                    Assert.AreEqual(VrHand.DrawOrder, renderer.sortingOrder, renderer.name);
                    Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, renderer.shadowCastingMode, renderer.name + " 不投影子");
                    Assert.IsFalse(renderer.receiveShadows, renderer.name);
                    Assert.AreEqual(VrHand.DrawQueue, renderer.sharedMaterial.renderQueue, renderer.name);
                    Assert.AreNotSame(prefabRenderers[r].sharedMaterial, renderer.sharedMaterial, renderer.name + " 的材質是複製的");
                }
            }
            VrTestUtil.AssertXrNotStarted("手的模型");
        }

        /// <summary>
        /// 戳按鈕的位置是食指尖：沒有指向姿勢的手把（測試、模擬手把）時「指」的食指對到手把的 +Z、指尖在前方 TipForward（原本的戳按鈕測試照樣成立）；
        /// 照握把姿勢放時（真的頭盔），指尖跟著偏移常數走。擺成「指」時，看得到的食指尖就在那裡。
        /// </summary>
        [UnityTest]
        public IEnumerator PokePoint_IsTheIndexFingertip()
        {
            yield return LoadScene();
            Right.Refresh();
            Assert.IsFalse(Right.PlacedForGrip, "測試沒有手把：沒有指向姿勢");
            Assert.Less(Vector3.Distance(Right.PokePoint, Right.transform.TransformPoint(0f, 0f, VrHand.TipForward)), 0.001f, "指尖在手把前方 TipForward");

            Right.Poses.InputOverride = new HandPoseInputs { Grip = 1f, ThumbTouched = true };
            Right.Poses.Snap();
            AssertFingertipAtPokePoint();

            Right.GripPlacementOverride = true;
            Right.Refresh();
            Assert.IsTrue(Right.PlacedForGrip);
            Pose grip = VrHand.GripPlacement(HandSide.Right);
            Assert.Less(Vector3.Distance(Right.PokePoint, Right.transform.TransformPoint(grip.position + grip.rotation * Right.Model.PointTip)), 0.001f,
                "照握把姿勢放：指尖跟著偏移常數");
            AssertFingertipAtPokePoint();
            Right.GripPlacementOverride = null;
            Right.Poses.InputOverride = null;
            yield return null;
        }

        void AssertFingertipAtPokePoint()
        {
            Transform root = Right.Model.Bone(HandBones.Index);
            Transform distal = Right.Model.Bone(HandBones.Index + 2);
            float distalToTip = Vector3.Distance(distal.position, Right.PokePoint);
            Assert.Less(distalToTip, 0.035f, $"指尖離食指第 3 節的關節 {distalToTip * 100f:F1} 公分");
            Vector3 finger = (distal.position - root.position).normalized;
            Vector3 toTip = (Right.PokePoint - root.position).normalized;
            Assert.Greater(Vector3.Dot(finger, toTip), 0.98f, "指尖在伸直的食指前端");
            Assert.Greater(Vector3.Distance(root.position, Right.PokePoint), Vector3.Distance(root.position, distal.position), "指尖在第 3 節的外面");
        }

        /// <summary>平滑：90 fps 時每幀往目標靠 25%；幀率不同時一樣快；大約 0.7 秒內到位。</summary>
        [UnityTest]
        public IEnumerator Smoothing_MovesAQuarterOfTheWayPerFrame()
        {
            yield return LoadScene();
            HandPoseDriver driver = Right.Poses;
            const int bone = HandBones.Index + 1;
            driver.InputOverride = new HandPoseInputs();
            driver.Snap();
            Quaternion start = driver.Current(bone);
            driver.InputOverride = new HandPoseInputs { TriggerTouched = true, Trigger = 1f };
            driver.Tick(1f / 90f);
            Quaternion target = driver.Target(bone);
            float total = Quaternion.Angle(start, target);
            Assert.Greater(total, 20f, "Open 和 Fist 的食指差很多");
            Assert.AreEqual(HandPoseDriver.SmoothPerFrame, Quaternion.Angle(start, driver.Current(bone)) / total, 0.01f, "90 fps 一幀靠近 25%");

            driver.InputOverride = new HandPoseInputs();
            driver.Snap();
            driver.InputOverride = new HandPoseInputs { TriggerTouched = true, Trigger = 1f };
            driver.Tick(2f / 90f);
            float twoFrames = 1f - (1f - HandPoseDriver.SmoothPerFrame) * (1f - HandPoseDriver.SmoothPerFrame);
            Assert.AreEqual(twoFrames, Quaternion.Angle(start, driver.Current(bone)) / total, 0.01f, "45 fps 一幀 = 90 fps 兩幀");

            for (int i = 0; i < 62; i++) driver.Tick(1f / 90f);
            Assert.Less(Quaternion.Angle(driver.Current(bone), target), 0.5f, "0.7 秒內到位");
            driver.InputOverride = null;
        }

        /// <summary>手把真的接得上：XRI 的模擬手把的扳機、握把的值和拇指的觸碰，會帶動手指（Input System 的綁定對得上）。</summary>
        [UnityTest]
        public IEnumerator SimulatedController_TriggerGripAndThumbTouch_DriveTheFingers()
        {
            yield return LoadScene();
            var controller = VrTestUtil.AddController(HandSide.Right);
            try
            {
                var state = new XRSimulatedControllerState();
                state.Reset();
                state.isTracked = true;
                state.trackingState = (int)(UnityEngine.XR.InputTrackingState.Position | UnityEngine.XR.InputTrackingState.Rotation);
                state.devicePosition = new Vector3(0.3f, 0.9f, 0.2f);
                state.deviceRotation = Quaternion.identity;
                InputSystem.QueueStateEvent(controller, state);
                yield return null;
                yield return null;
                Assert.Greater(Right.Controls.TriggerValue.controls.Count, 0, "扳機的值綁到模擬手把");
                Assert.Greater(Right.Controls.GripValue.controls.Count, 0, "握把的值綁到模擬手把");
                Assert.Greater(Right.Controls.ThumbTouch.controls.Count, 0, "拇指的觸碰綁到模擬手把");
                Assert.IsTrue(Right.VisualsShown);
                HandPoseInputs idle = Right.Poses.LastInputs;
                Assert.AreEqual(0f, idle.Trigger, 1e-3f);
                Assert.AreEqual(0f, idle.Grip, 1e-3f);
                Assert.IsFalse(idle.ThumbTouched);

                // 扳機、握把按到底，拇指碰到 A：握拳（只送數值，不送「按下」的位元：不會抓東西、按按鈕）
                var fist = state;
                fist.trigger = 1f;
                fist.grip = 1f;
                fist = fist.WithButton(ControllerButton.PrimaryTouch, true);
                InputSystem.QueueStateEvent(controller, fist);
                yield return null;
                yield return null;
                HandPoseInputs pressed = Right.Poses.LastInputs;
                Assert.AreEqual(1f, pressed.Trigger, 1e-3f, "扳機的值");
                Assert.AreEqual(1f, pressed.Grip, 1e-3f, "握把的值");
                Assert.IsTrue(pressed.ThumbTouched, "拇指碰到 A");
                var targets = new Quaternion[HandBones.Count];
                for (int i = 0; i < HandBones.Count; i++) targets[i] = Right.Poses.Target(i);
                AssertBones(targets, HandPoseId.Fist, 0, HandBones.Count, HandSide.Right, "模擬手把握拳");
                yield return WaitForPose(HandPoseId.Fist, "模擬手把握拳");
                for (int i = 0; i < HandBones.Count; i++)
                    Assert.Less(Quaternion.Angle(Right.Model.Bone(i).localRotation, Right.Poses.Current(i)), 0.01f, "骨頭照驅動的結果擺");

                // 全部放開、拇指離開：回到張開（食指 Open、拇指伸直）
                InputSystem.QueueStateEvent(controller, state);
                yield return null;
                yield return null;
                for (int i = 0; i < HandBones.Count; i++) targets[i] = Right.Poses.Target(i);
                AssertBones(targets, HandPoseId.Open, HandBones.Thumb, HandBones.Middle, HandSide.Right, "模擬手把放開");
                Assert.IsNull(Router.HeldIn(HandSide.Right), "只動手指，沒有抓任何東西");
            }
            finally
            {
                InputSystem.RemoveDevice(controller);
            }
            VrTestUtil.AssertXrNotStarted("模擬手把帶動手指");
        }

        /// <summary>抓著吊環：整隻手換成握吊環的手勢；放開就回到照手把的手勢；抓扶桿換成握扶桿的手勢。意圖照舊經過路由器。</summary>
        [UnityTest]
        public IEnumerator HoldingAStrapOrAPole_ShowsTheGripPose()
        {
            yield return LoadScene();
            GrabHandle strap = Object.FindObjectsByType<GrabHandle>().Where(h => h.name == "吊環")
                .OrderBy(h => VrTestUtil.Flat(h.transform.position, Head.position)).First();
            Vector3 c = strap.GetComponent<Collider>().bounds.center;
            VrTestUtil.PointHand(Right, c + new Vector3(0f, -0.03f, 0f), c + Vector3.forward);
            IntentResult? grab = Right.GripDown();
            Assert.IsTrue(grab.HasValue && grab.Value.Accepted, "抓吊環");
            yield return null;
            Assert.AreEqual(HandGripKind.Strap, Right.Poses.LastInputs.Held);
            yield return WaitForPose(HandPoseId.GripStrap, "抓著吊環");

            Assert.IsTrue(Right.GripUp().Value.Accepted, "放開");
            yield return null;
            Assert.AreEqual(HandGripKind.None, Right.Poses.LastInputs.Held);
            var targets = new Quaternion[HandBones.Count];
            for (int i = 0; i < HandBones.Count; i++) targets[i] = Right.Poses.Target(i);
            AssertBones(targets, HandPoseId.Open, HandBones.Thumb, HandBones.Middle, HandSide.Right, "放開吊環：回到照手把（沒有手把＝張開）");

            GrabHandle pole = Object.FindObjectsByType<GrabHandle>().Where(h => h.name == "扶桿")
                .OrderBy(h => VrTestUtil.Flat(h.transform.position, Head.position)).First();
            Collider poleCollider = pole.GetComponent<Collider>();
            Vector3 p = poleCollider.bounds.center;
            Vector3 beside = p + Vector3.ProjectOnPlane(Head.position - p, Vector3.up).normalized * 0.05f;
            VrTestUtil.PointHand(Right, beside, p);
            grab = Right.GripDown();
            Assert.IsTrue(grab.HasValue && grab.Value.Accepted, "抓扶桿");
            Assert.AreSame(pole, Router.HeldIn(HandSide.Right));
            yield return null;
            Assert.AreEqual(HandGripKind.Pole, Right.Poses.LastInputs.Held);
            yield return WaitForPose(HandPoseId.GripPole, "抓著扶桿");
            Right.GripUp();
            yield return null;
        }

        /// <summary>
        /// 等右手的骨頭到位（1 度以內）：平滑照時間算（90 fps 每幀 25%），所以照時間等、不照幀數等
        /// （batchmode 不繪製畫面，一幀很短）。最多等 3 秒。
        /// </summary>
        IEnumerator WaitForPose(HandPoseId pose, string what)
        {
            HandPose expected = Assets().Pose(pose);
            float start = Time.time;
            while (Time.time - start < 3f)
            {
                bool done = true;
                for (int i = 0; i < HandBones.Count && done; i++)
                    done = Quaternion.Angle(Right.Model.Bone(i).localRotation, expected.Rotation(HandSide.Right, i)) < 1f;
                if (done) yield break;
                yield return null;
            }
            for (int i = 0; i < HandBones.Count; i++)
                Assert.Less(Quaternion.Angle(Right.Model.Bone(i).localRotation, expected.Rotation(HandSide.Right, i)), 1f, $"{what}：{HandBones.Name(i, HandSide.Right)} 應該是 {pose}");
        }

        /// <summary>拿著東西、坐下、站起來：手的模型一直跟著手、照樣顯示、手指照樣更新，沒有錯誤。</summary>
        [UnityTest]
        public IEnumerator HoldingAnItem_SittingAndStanding_TheHandsKeepWorking()
        {
            yield return LoadScene();
            PickupItem card = Object.FindAnyObjectByType<PickupItem>();
            Assert.IsTrue(Router.Submit(Intent.Grab(HandSide.Right, card)).Accepted, "拿起員工證");
            yield return null;
            yield return null;
            Assert.AreSame(Right.AttachPoint, card.transform.parent, "掛在右手");
            Assert.AreEqual(HandGripKind.None, Right.Poses.LastInputs.Held, "拿著物品不是吊環、扶桿：手指照手把");
            Vector3 modelInHand = Right.transform.InverseTransformPoint(Right.Model.transform.position);

            SeatSpot seat = Object.FindObjectsByType<SeatSpot>().Where(s => s.CanSit(out _))
                .OrderBy(s => VrTestUtil.Flat(s.StandPosition, Head.position)).First();
            Assert.IsTrue(Router.Submit(Intent.Sit(seat)).Accepted, "坐下");
            for (int i = 0; i < 5; i++) yield return null;
            Assert.IsTrue(Router.IsSeated);
            foreach (VrHand hand in new[] { Left, Right })
            {
                Assert.IsTrue(hand.VisualsShown, hand.Side + " 坐著也看得到手");
                Assert.IsTrue(hand.Model.transform.IsChildOf(hand.transform), "手的模型跟著手");
            }
            Assert.Less(Vector3.Distance(Right.transform.InverseTransformPoint(Right.Model.transform.position), modelInHand), 1e-4f, "模型相對於手的位置不變");
            Assert.AreSame(Right.AttachPoint, card.transform.parent, "坐下時東西還在手上");

            Assert.IsTrue(Router.Submit(Intent.Stand()).Accepted, "站起來");
            for (int i = 0; i < 5; i++) yield return null;
            Assert.IsTrue(Router.Submit(Intent.Release(HandSide.Right)).Accepted, "放下");
            yield return null;
            Assert.IsTrue(Right.VisualsShown);
        }

        /// <summary>F12：桌面 → VR → 桌面來回兩次：每次 VR 的手都建好（模型、驅動、複製的材質），回到桌面時手的模型和複製的材質都刪掉。</summary>
        [UnityTest]
        public IEnumerator F12_ToggleToVrAndBackTwice_BuildsAndCleansUpTheHands()
        {
            var session = new FakeXrSession();
            VrBootstrap.SessionOverride = () => session;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.Find(CharacterIds.Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            GameRoot root = VrTestUtil.Root();
            Assert.IsFalse(root.IsVr);

            for (int round = 1; round <= 2; round++)
            {
                Assert.IsTrue(root.TryTogglePlayerMode(out string why), why);
                yield return null;
                yield return null;
                var rig = root.Rig as VrPlayerRig;
                Assert.IsNotNull(rig, $"第 {round} 次：換成 VR 玩家");
                foreach (VrHand hand in new[] { rig.LeftHand, rig.RightHand })
                {
                    Assert.IsNotNull(hand.Model, $"第 {round} 次：{hand.Side} 的模型");
                    Assert.IsNotNull(hand.Poses, $"第 {round} 次：{hand.Side} 的手指驅動");
                }
                Material copied = rig.RightHand.Model.Skin.sharedMaterial;
                Assert.IsTrue(copied != null);

                Assert.IsTrue(root.TryTogglePlayerMode(out why), why);
                yield return null;
                yield return null;
                Assert.IsFalse(root.IsVr, $"第 {round} 次：回到桌面");
                Assert.IsEmpty(Object.FindObjectsByType<VrHandModel>(), "手的模型跟著 VR 玩家刪掉");
                Assert.IsTrue(copied == null, "複製的材質跟著 VR 玩家刪掉");
            }
            Assert.AreEqual(2, session.StartCalls);
            Assert.AreEqual(2, session.StopCalls);
            VrTestUtil.AssertXrNotStarted("F12 來回兩次之後");
        }
    }
}
