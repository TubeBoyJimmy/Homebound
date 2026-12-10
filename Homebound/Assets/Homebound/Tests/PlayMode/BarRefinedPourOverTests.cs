using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime.Barista;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Player;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 手沖這一半的精修外觀（<see cref="RefinedPourOverVisuals"/>；DESIGN.md §5 M5 第五批）：單獨搭一個吧台（義式那一半用方塊版），檢查
    /// 外觀只有看得到的東西、EK43 不超出外框、安裝點（豆倉的開口、刻度盤、壺嘴）對得上、該空著的地方空著、支點的外觀對、
    /// 三角形／renderer／材質在預算內、搭了再刪不留東西，而且用精修的外觀照樣做得出一杯很棒的手沖。
    /// </summary>
    public class BarRefinedPourOverTests
    {
        const HandSide Hand = HandSide.Right;
        const float Step = 1f / 30f;
        /// <summary>外框的容許誤差（寬、高）。</summary>
        const float FrameTolerance = 0.015f;

        GameObject _root;
        InteractionRouter _router;
        BarStation _station;
        CoffeeSettings _coffee;
        BaristaFeel _feel;

        [SetUp]
        public void SetUp()
        {
            Time.captureDeltaTime = Step;
            _root = new GameObject("【自動測試】精修的手沖吧台");
            _router = new InteractionRouter();
            _coffee = new CoffeeSettings();
            _feel = new BaristaFeel();
            // 桌面的手（和 GameRoot 一樣掛在鏡頭上）：抓起來的工具會跟著它
            var cam = new GameObject("【自動測試】鏡頭");
            cam.transform.SetParent(_root.transform, false);
            cam.transform.localPosition = new Vector3(1.4f, 0.6f, -0.5f);
            cam.AddComponent<PlayerHands>().Init(_router);
            _station = BarBench.Build(_root.transform, Vector3.zero, Quaternion.identity, _router, _coffee, _feel,
                new BarVisuals(null, new RefinedPourOverVisuals()));
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            if (_root != null) UnityEngine.Object.Destroy(_root);
        }

        // ---- 找東西 ----

        Transform Ek43Visual => _station.Ek43.transform.Find(BarBench.VisualName);
        Transform DialVisual => _station.Ek43.Dial.transform.Find(BarBench.VisualName);
        Transform SwitchVisual => _station.Ek43.Switch.transform.Find(BarBench.VisualName);
        Transform StandVisual => _station.PourOver.transform.Find(BarBench.VisualName);
        Transform BedVisual => _station.PourOver.Dripper.transform.Find("粉床/" + BarBench.VisualName);

        static Transform VisualOf(Component item) => item.transform.Find(BarBench.VisualName);

        /// <summary>固定的東西（不會被拿走的）：EK43 的機身、刻度盤、開關、手沖區。</summary>
        Transform[] FixedVisuals => new[] { Ek43Visual, DialVisual, SwitchVisual, StandVisual };

        /// <summary>手沖這一半所有的外觀（器材、零件、工具、粉床）。</summary>
        IEnumerable<Transform> PourOverVisuals()
        {
            foreach (Transform t in FixedVisuals) yield return t;
            yield return BedVisual;
            yield return VisualOf(_station.Kettle);
            yield return VisualOf(_station.Server);
            yield return VisualOf(_station.BeanCup);
            yield return VisualOf(_station.CatchCup);
            for (int i = 0; i < BaristaLayout.MugCount; i++) yield return VisualOf(_station.Cups[BaristaLayout.CupCount + i]);
        }

        /// <summary>root 底下所有網格的頂點，換算到 space 的座標（space 的縮放也會被換算掉）。</summary>
        static IEnumerable<(Vector3 point, string owner)> Vertices(Transform root, Transform space, Func<Transform, bool> skip = null)
        {
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || (skip != null && skip(filter.transform))) continue;
                Matrix4x4 toSpace = space.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                foreach (Vector3 v in filter.sharedMesh.vertices) yield return (toSpace.MultiplyPoint3x4(v), filter.name);
            }
        }

        static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);

        static bool IsUnder(Transform t, string name)
        {
            for (Transform p = t; p != null; p = p.parent)
                if (p.name == name) return true;
            return false;
        }

        bool UnderVisual(Transform t)
        {
            for (Transform p = t; p != null && p != _station.transform; p = p.parent)
                if (p.name == BarBench.VisualName) return true;
            return false;
        }

        static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (Transform p = t; p != null; p = p.parent) parts.Insert(0, p.name);
            return string.Join("/", parts);
        }

        static int Triangles(Transform root)
        {
            int count = 0;
            foreach (MeshFilter f in root.GetComponentsInChildren<MeshFilter>(true))
                if (f.sharedMesh != null) count += f.sharedMesh.triangles.Length / 3;
            return count;
        }

        // ---- 1. 外觀只有看得到的東西 ----

        [UnityTest]
        public IEnumerator Visuals_HoldOnlyMeshes_AndEverythingVisibleIsUnderAVisual()
        {
            yield return null;
            int visuals = 0;
            foreach (Transform t in _station.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != BarBench.VisualName) continue;
                visuals++;
                foreach (Component c in t.GetComponentsInChildren<Component>(true))
                    Assert.IsTrue(c is Transform || c is MeshFilter || c is MeshRenderer,
                        $"{PathOf(c.transform)} 有 {c.GetType().Name}：外觀底下只能有 MeshFilter 和 MeshRenderer（不能有碰撞體、腳本、燈）");
            }
            Assert.Greater(visuals, 20, "每台器材、每個零件、每個工具都有自己的「外觀」");

            foreach (Renderer r in _station.GetComponentsInChildren<Renderer>(true))
            {
                if (r.GetComponent<SegmentDisplay>() != null) continue;
                Assert.IsTrue(UnderVisual(r.transform), $"{PathOf(r.transform)} 看得到，但不在任何「外觀」底下");
            }

            // 手沖這一半真的是精修版（材質是 PourOver 開頭的那一套，不是方塊版的）
            foreach (Transform visual in PourOverVisuals())
            {
                Renderer[] renderers = visual.GetComponentsInChildren<Renderer>(true);
                Assert.Greater(renderers.Length, 0, $"{PathOf(visual)} 沒有東西");
                foreach (Renderer r in renderers)
                    StringAssert.StartsWith("PourOver", r.sharedMaterial.name, $"{PathOf(r.transform)} 的材質");
            }
        }

        // ---- 2. EK43 的外框 ----

        [UnityTest]
        public IEnumerator Ek43_BodyStaysInsideItsFrame()
        {
            yield return null;
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            foreach (var (p, _) in Vertices(Ek43Visual, _station.transform))
            {
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }
            string bounds = $"EK43 機身的範圍 x {min.x:F4}–{max.x:F4}、y {min.y:F4}–{max.y:F4}、z {min.z:F4}–{max.z:F4}";
            Debug.Log(bounds);
            TestContext.WriteLine(bounds);
            float half = BaristaLayout.Ek43Width / 2f;
            Assert.GreaterOrEqual(min.x, BaristaLayout.Ek43CenterX - half - FrameTolerance, bounds);
            Assert.LessOrEqual(max.x, BaristaLayout.Ek43CenterX + half + FrameTolerance, bounds);
            Assert.GreaterOrEqual(min.y, -0.001f, bounds);
            Assert.LessOrEqual(max.y, BaristaLayout.Ek43Height + FrameTolerance, bounds);
            Assert.GreaterOrEqual(min.z, BaristaLayout.Ek43FrontZ, "機身不超出整台的最前面（刻度盤握把的正面，z = 0.19）：" + bounds);
            Assert.LessOrEqual(max.z, BaristaLayout.Ek43FrontZ + BaristaLayout.Ek43Depth + FrameTolerance, bounds);
            Assert.Greater(max.y, BaristaLayout.Ek43Height - 0.01f, "高高的一台：豆倉的杯口在外框的高度：" + bounds);
        }

        // ---- 3. 安裝點 ----

        [UnityTest]
        public IEnumerator MountPoints_HopperMouthIsOpen_DialPointerTurns_SpoutTipOnTheMark()
        {
            yield return null;
            // 豆倉的開口：開口的半徑內、y 0.80 以上沒有頂點
            Vector3 mouth = BaristaLayout.Ek43HopperMouth;
            foreach (var (p, owner) in Vertices(Ek43Visual, _station.transform))
            {
                if (p.y < mouth.y - 1e-4f) continue;
                float sideways = (Flat(p) - Flat(mouth)).magnitude;
                Assert.GreaterOrEqual(sideways, BaristaLayout.Ek43HopperRadius, $"{owner} 的頂點 {p:F3} 擋在豆倉的開口上");
            }

            // 刻度盤：外觀在盤面的範圍裡
            Transform dialPivot = _station.Ek43.Dial.transform;
            foreach (var (p, owner) in Vertices(DialVisual, dialPivot))
            {
                Assert.LessOrEqual(new Vector2(p.x, p.y).magnitude, BaristaLayout.Ek43DialRadius + 0.001f, $"{owner} 的頂點 {p:F4} 超出刻度盤的半徑");
                Assert.That(p.z, Is.InRange(-0.05f, 0.02f), $"{owner} 的頂點 {p:F4} 離盤面太遠");
            }
            // 轉到 0、135、270 度：指標（離軸最遠的那幾個點）跟著轉（從操作者看順時鐘）
            HingeControl dial = _station.Ek43.Dial;
            dial.SetAngle(0f);
            float atZero = PointerAngle();
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, atZero), 3f, $"角度 0 時指標朝正上方（量到 {atZero:F1} 度）");
            foreach (float target in new[] { 135f, 270f })
            {
                dial.SetAngle(target);
                float angle = PointerAngle();
                Debug.Log($"EK43 刻度盤轉到 {target} 度：指標在 {angle:F1} 度（轉之前 {atZero:F1} 度）");
                TestContext.WriteLine($"刻度盤轉到 {target} 度：指標在 {angle:F1} 度");
                Assert.AreEqual(0f, Mathf.DeltaAngle(target, angle), 3f, $"轉到 {target} 度，指標在 {angle:F1} 度");
            }
            dial.SetAngle(0f);

            // 開關：在按鈕中心附近，按鈕的面朝 +X（最外面的點在原點附近）
            Transform switchPivot = _station.Ek43.Switch.transform;
            float outermost = float.MinValue;
            foreach (var (p, owner) in Vertices(SwitchVisual, switchPivot))
            {
                outermost = Mathf.Max(outermost, p.x);
                Assert.That(Mathf.Abs(p.y), Is.LessThan(0.03f), $"{owner} 的頂點 {p:F4}");
                Assert.That(Mathf.Abs(p.z), Is.LessThan(0.03f), $"{owner} 的頂點 {p:F4}");
                Assert.That(p.x, Is.InRange(-0.03f, 0.012f), $"{owner} 的頂點 {p:F4}");
            }
            Assert.That(outermost, Is.InRange(-0.004f, 0.008f), "按鈕的面在原點附近");

            // 細口壺：壺嘴最前端（z 最大的頂點，不算水柱）在出水口 2 公釐內
            Transform kettle = _station.Kettle.transform;
            Vector3 front = Vertices(VisualOf(_station.Kettle), kettle, t => IsUnder(t, RefinedPourOverVisuals.StreamPivotName))
                .Select(v => v.point).OrderByDescending(p => p.z).First();
            float off = Vector3.Distance(front, BaristaLayout.KettleSpoutTip);
            Debug.Log($"細口壺的壺嘴最前端 {front:F4}，離出水口 {off * 1000f:F2} 公釐");
            TestContext.WriteLine($"壺嘴最前端 {front:F4}，離出水口 {off * 1000f:F2} 公釐");
            Assert.LessOrEqual(off, 0.002f, $"壺嘴最前端 {front:F4} 離出水口 {BaristaLayout.KettleSpoutTip:F4} {off * 1000f:F2} 公釐");
        }

        /// <summary>指標的方向：刻度盤外觀離軸最遠的那幾個點（吧台座標），從操作者看、從正上方順時鐘幾度。</summary>
        float PointerAngle()
        {
            Vector3 centre = BaristaLayout.Ek43Dial;
            List<Vector2> points = Vertices(DialVisual, _station.transform).Select(v => new Vector2(v.point.x - centre.x, v.point.y - centre.y)).ToList();
            float max = points.Max(p => p.magnitude);
            Vector2 sum = Vector2.zero;
            foreach (Vector2 p in points)
                if (p.magnitude >= max * 0.985f) sum += p;
            return Mathf.Atan2(sum.x, sum.y) * Mathf.Rad2Deg;
        }

        // ---- 4. 要空著的地方 ----

        [UnityTest]
        public IEnumerator PlacesThatMustStayEmpty_HaveNoFixedGeometry()
        {
            yield return null;
            Vector3 kettleHome = BaristaLayout.KettleHome;
            var zones = new List<(string name, Vector3 centre, float radius, float y0, float y1)>
            {
                // 接粉杯放在底座凹槽裡的托盤上（盤面在 CatchCupSpot.y）：盤面以上到出粉口下面要空著
                ("接粉杯的位置上方（到出粉口下面）", BaristaLayout.CatchCupSpot, BaristaLayout.CatchCupRadius + 0.005f, BaristaLayout.CatchCupSpot.y + 0.001f, BaristaLayout.Ek43Spout.y - 0.005f),
                ("豆杯的位置上方", BaristaLayout.BeanCupHome, BaristaLayout.BeanCupRadius + 0.005f, 0.001f, BaristaLayout.BeanCupHeight + 0.03f),
                ("下壺的空間（秤的頂面到濾杯底下）", BaristaLayout.ScaleTop, 0.06f, BaristaLayout.ScaleTop.y + 0.001f, 0.15f),
                ("濾杯杯口上方（注水的路）", BaristaLayout.DripperCentre, BaristaLayout.DripperRimRadius - 0.004f, BaristaLayout.DripperRimY + 0.001f, BaristaLayout.DripperRimY + 0.45f),
                ("壺座上方", kettleHome, 0.064f, 0.0125f, 0.16f),
            };
            for (int i = 0; i < BaristaLayout.MugCount; i++)
                zones.Add(($"馬克杯 {i + 1} 的位置上方", BaristaLayout.MugHome(i), BaristaLayout.MugRadius + 0.005f, 0.001f, BaristaLayout.MugHeight + 0.03f));

            var fixedPoints = new List<(Vector3 point, string owner)>();
            foreach (Transform visual in FixedVisuals) fixedPoints.AddRange(Vertices(visual, _station.transform));
            Assert.Greater(fixedPoints.Count, 1000);
            foreach (var zone in zones)
            {
                foreach (var (p, owner) in fixedPoints)
                {
                    if (p.y < zone.y0 || p.y > zone.y1) continue;
                    float sideways = (Flat(p) - Flat(zone.centre)).magnitude;
                    Assert.GreaterOrEqual(sideways, zone.radius, $"{zone.name}：{owner} 的頂點 {p:F3} 在裡面");
                }
            }

            // 三個數字顯示的前面（朝操作者那一側 8 公分內）沒有東西擋著（EK43 的刻度：字高 2.2 公分，「16.0」寬約 5.3 公分）
            var displays = new List<(Transform display, float halfWidth, float height)>
            {
                (_station.Ek43.transform.Find("刻度"), 0.03f, 0.022f),
                (_station.PourOver.transform.Find("秤的克數"), 0.02f, 0.016f),
                (_station.PourOver.transform.Find("秤的碼表"), 0.02f, 0.016f),
            };
            foreach (var (display, halfWidth, height) in displays)
            {
                Assert.IsNotNull(display);
                foreach (Transform visual in FixedVisuals)
                {
                    foreach (var (p, owner) in Vertices(visual, display))
                    {
                        bool inFront = p.z < -0.0005f && p.z > -0.08f && Mathf.Abs(p.x) < halfWidth && p.y > -0.002f && p.y < height + 0.002f;
                        Assert.IsFalse(inFront, $"{owner} 的頂點擋在 {display.name} 的前面（顯示器座標 {p:F4}）");
                    }
                }
            }
        }

        // ---- 4b. 刻度的數字從操作者的眼睛看得到 ----

        /// <summary>
        /// EK43 的刻度顯示（實機沒有，第二輪放在立柱正面的中段）：從操作者的眼睛（機器的中心線上、檯面上方 0.6、檯面邊緣外 0.45 公尺）
        /// 看向數字的四個角和中心，視線上沒有任何 EK43（機身、刻度盤、開關）和接粉杯（放在原位、裡面有粉）的三角形。
        /// </summary>
        [UnityTest]
        public IEnumerator Ek43GrindDisplay_IsVisibleFromTheOperatorsEyes_NotBlockedByTheBodyOrTheCatchCup()
        {
            yield return null;
            _station.CatchCup.AddGrounds(15f, 9f);
            _station.Ek43.SetGrind(16f);
            Transform display = _station.Ek43.transform.Find("刻度");
            Assert.IsNotNull(display);
            var eye = new Vector3(BaristaLayout.Ek43CenterX, 0.6f, -0.45f);
            // 數字的範圍（「16.0」：最寬的時候），換到吧台座標
            Bounds digits = display.GetComponent<MeshFilter>().sharedMesh.bounds;
            Assert.Greater(digits.size.x, 0.04f, "數字顯示有東西（「16.0」）");
            var targets = new List<Vector3> { digits.center };
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sy in new[] { -1f, 1f })
                    targets.Add(digits.center + new Vector3(sx * digits.extents.x * 0.95f, sy * digits.extents.y * 0.95f, 0f));

            var triangles = new List<(Vector3 a, Vector3 b, Vector3 c, string owner)>();
            foreach (Transform visual in new[] { Ek43Visual, DialVisual, SwitchVisual, VisualOf(_station.CatchCup) })
            {
                foreach (MeshFilter filter in visual.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (filter.sharedMesh == null) continue;
                    Matrix4x4 toBar = _station.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                    Vector3[] v = filter.sharedMesh.vertices;
                    int[] t = filter.sharedMesh.triangles;
                    for (int i = 0; i < t.Length; i += 3)
                        triangles.Add((toBar.MultiplyPoint3x4(v[t[i]]), toBar.MultiplyPoint3x4(v[t[i + 1]]), toBar.MultiplyPoint3x4(v[t[i + 2]]), filter.name));
                }
            }
            Assert.Greater(triangles.Count, 1000);
            foreach (Vector3 local in targets)
            {
                Vector3 target = _station.transform.InverseTransformPoint(display.TransformPoint(local));
                // 停在數字前面 1 公釐（數字後面的面板不算）
                Vector3 end = target + (eye - target).normalized * 0.001f;
                foreach (var (a, b, c, owner) in triangles)
                    Assert.IsFalse(SegmentHitsTriangle(eye, end, a, b, c), $"從操作者的眼睛 {eye} 看刻度的數字（{target:F3}），被 {owner} 擋住");
            }
            string message = $"EK43 的刻度顯示：數字的範圍 {digits.size.x * 100f:F1} × {digits.size.y * 100f:F1} 公分，從眼睛看過去 {targets.Count} 個點都沒被擋住";
            Debug.Log(message);
            TestContext.WriteLine(message);
        }

        /// <summary>線段 p→q 有沒有穿過三角形 (a, b, c)（Möller–Trumbore；不分正反面）。</summary>
        static bool SegmentHitsTriangle(Vector3 p, Vector3 q, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 d = q - p;
            Vector3 e1 = b - a, e2 = c - a;
            Vector3 h = Vector3.Cross(d, e2);
            float det = Vector3.Dot(e1, h);
            if (Mathf.Abs(det) < 1e-12f) return false;
            float f = 1f / det;
            Vector3 s = p - a;
            float u = f * Vector3.Dot(s, h);
            if (u < 0f || u > 1f) return false;
            Vector3 qv = Vector3.Cross(s, e1);
            float w = f * Vector3.Dot(d, qv);
            if (w < 0f || u + w > 1f) return false;
            float t = f * Vector3.Dot(e2, qv);
            return t > 0f && t < 1f;
        }

        // ---- 5. 支點 ----

        [UnityTest]
        public IEnumerator Pivots_SpanZeroToOne_InsideTheirContainers_EvenAtHalfTheInnerHeight()
        {
            yield return null;
            var cups = new List<(string name, Transform item, string pivot, float radius, float height)>
            {
                ("下壺", _station.Server.transform, RefinedPourOverVisuals.LiquidPivotName, BaristaLayout.ServerRadius, BaristaLayout.ServerHeight),
                ("豆杯", _station.BeanCup.transform, RefinedPourOverVisuals.BeansPivotName, BaristaLayout.BeanCupRadius, BaristaLayout.BeanCupHeight),
                ("接粉杯", _station.CatchCup.transform, RefinedPourOverVisuals.GroundsPivotName, BaristaLayout.CatchCupRadius, BaristaLayout.CatchCupHeight),
            };
            for (int i = 0; i < BaristaLayout.MugCount; i++)
                cups.Add(($"馬克杯 {i + 1}", _station.Cups[BaristaLayout.CupCount + i].transform, RefinedPourOverVisuals.LiquidPivotName,
                    BaristaLayout.MugRadius, BaristaLayout.MugHeight));

            foreach (var (name, item, pivotName, radius, height) in cups)
            {
                Transform pivot = item.Find(BarBench.VisualName + "/" + pivotName);
                Assert.IsNotNull(pivot, $"{name} 的支點「{pivotName}」");
                List<Vector3> local = Vertices(pivot, pivot).Select(v => v.point).ToList();
                Assert.Greater(local.Count, 0, name);
                Assert.AreEqual(0f, local.Min(p => p.y), 0.01f, $"{name}：支點底下的外觀從 y = 0 開始");
                Assert.AreEqual(1f, local.Max(p => p.y), 0.01f, $"{name}：支點底下的外觀到 y = 1");
                Assert.Less(local.Max(p => Flat(p).magnitude), radius, $"{name}：裡面的東西比容器的外徑小");

                // 縮放成容器內高的一半：還在容器裡
                Vector3 saved = pivot.localScale;
                float inner = height - pivot.localPosition.y;
                pivot.localScale = new Vector3(saved.x, inner / 2f, saved.z);
                foreach (var (p, owner) in Vertices(pivot, item))
                {
                    Assert.Less(Flat(p).magnitude, radius, $"{name}：{owner} 的頂點 {p:F4} 穿出容器");
                    Assert.That(p.y, Is.InRange(pivot.localPosition.y - 1e-4f, height), $"{name}：{owner} 的頂點 {p:F4} 超出容器的高度");
                }
                pivot.localScale = saved;
            }

            // 粉床：在濾杯（從粉床到杯口的錐形）裡面——內高的一半、和最高（粉＋水約 5.7 公分）的時候都一樣
            Transform bed = BedVisual.Find(RefinedPourOverVisuals.BedPivotName);
            Assert.IsNotNull(bed);
            Assert.AreSame(bed, _station.PourOver.Dripper.transform.Find("粉床/" + BarBench.VisualName + "/" + RefinedPourOverVisuals.BedPivotName));
            List<Vector3> bedLocal = Vertices(bed, bed).Select(v => v.point).ToList();
            Assert.AreEqual(0f, bedLocal.Min(p => p.y), 0.01f);
            Assert.AreEqual(1f, bedLocal.Max(p => p.y), 0.01f);
            Vector3 savedBed = bed.localScale;
            float rimHeight = BaristaLayout.DripperRimY - BaristaLayout.DripperBedY;
            foreach (float h in new[] { rimHeight / 2f, 0.057f })
            {
                bed.localScale = new Vector3(savedBed.x, h, savedBed.z);
                foreach (var (p, owner) in Vertices(bed, _station.transform))
                {
                    float t = (p.y - BaristaLayout.DripperBedY) / rimHeight;
                    float allowed = Mathf.Lerp(BaristaLayout.DripperBedRadius, BaristaLayout.DripperRimRadius, t);
                    Assert.That(p.y, Is.InRange(BaristaLayout.DripperBedY - 1e-4f, BaristaLayout.DripperRimY), $"粉床高 {h}：{owner} 的頂點 {p:F4}");
                    Assert.LessOrEqual((Flat(p) - Flat(BaristaLayout.DripperCentre)).magnitude, allowed, $"粉床高 {h}：{owner} 的頂點 {p:F4} 穿出濾杯");
                }
            }
            bed.localScale = savedBed;

            // 水柱：頂端在支點、往下長（y = 0 到 −1），細細的
            Transform stream = VisualOf(_station.Kettle).Find(RefinedPourOverVisuals.StreamPivotName);
            Assert.IsNotNull(stream);
            List<Vector3> streamLocal = Vertices(stream, stream).Select(v => v.point).ToList();
            Assert.AreEqual(0f, streamLocal.Max(p => p.y), 0.01f);
            Assert.AreEqual(-1f, streamLocal.Min(p => p.y), 0.01f);
            Assert.Less(streamLocal.Max(p => Flat(p).magnitude), 0.005f);
            Assert.AreEqual(0f, Vector3.Distance(stream.localPosition, BaristaLayout.KettleSpoutTip), 1e-4f, "水柱的支點一開始就在出水口");

            // 這些支點就是功能零件在用的那幾個：倒進去、裝豆子，支點的高度跟著變
            Transform beans = _station.BeanCup.transform.Find(BarBench.VisualName + "/" + RefinedPourOverVisuals.BeansPivotName);
            Assert.IsTrue(beans.gameObject.activeSelf, "豆杯一開始是滿的");
            Assert.AreEqual(BaristaLayout.BeanCupHeight * 0.7f, beans.localScale.y, 1e-4f);
            Transform liquid = _station.Server.transform.Find(BarBench.VisualName + "/" + RefinedPourOverVisuals.LiquidPivotName);
            Assert.IsFalse(liquid.gameObject.activeSelf, "下壺一開始是空的");
            _station.Server.AddLiquid(BaristaLayout.ServerCapacityG / 2f);
            Assert.IsTrue(liquid.gameObject.activeSelf);
            Assert.AreEqual(BaristaLayout.ServerHeight * 0.85f / 2f, liquid.localScale.y, 1e-4f);
            _station.Server.Empty();
        }

        // ---- 6. 數量 ----

        [UnityTest]
        public IEnumerator Budget_TrianglesRenderersAndMaterials_AreWithinTheLimits()
        {
            yield return null;
            var report = new StringBuilder("手沖這一半的精修外觀：\n");
            int total = 0;
            var materials = new HashSet<Material>();
            var failures = new List<string>();

            void Check(string name, int value, int limit)
            {
                if (value > limit) failures.Add($"{name} {value} 超過上限 {limit}");
            }

            // EK43（含刻度盤、開關）
            int ek43 = Triangles(Ek43Visual) + Triangles(DialVisual) + Triangles(SwitchVisual);
            // 機身不會動的部分依材質合併成 4 個以內，透明的豆倉可以另外多 1 個（不投射影子）
            Renderer[] body = Ek43Visual.GetComponentsInChildren<Renderer>(true);
            int bodyRenderers = body.Count(r => r.sharedMaterial.renderQueue < (int)UnityEngine.Rendering.RenderQueue.Transparent);
            Renderer[] hopper = body.Where(r => r.sharedMaterial.renderQueue >= (int)UnityEngine.Rendering.RenderQueue.Transparent).ToArray();
            int dialRenderers = DialVisual.GetComponentsInChildren<Renderer>(true).Length;
            int switchRenderers = SwitchVisual.GetComponentsInChildren<Renderer>(true).Length;
            report.AppendLine($"EK43：三角形 {ek43}（機身 {Triangles(Ek43Visual)}、刻度盤 {Triangles(DialVisual)}、開關 {Triangles(SwitchVisual)}）；" +
                $"Renderer 機身 {bodyRenderers}＋透明的豆倉 {hopper.Length}、刻度盤 {dialRenderers}、開關 {switchRenderers}");
            Check("EK43 的三角形", ek43, 9000);
            Check("EK43 機身（不透明）的 Renderer", bodyRenderers, 4);
            Check("EK43 透明的豆倉的 Renderer", hopper.Length, 1);
            foreach (Renderer r in hopper)
                if (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off) failures.Add($"{r.name}：透明的豆倉不能投射影子");
            Check("刻度盤的 Renderer", dialRenderers, 2);
            Check("開關的 Renderer", switchRenderers, 2);
            total += ek43;

            int stand = Triangles(StandVisual);
            int standRenderers = StandVisual.GetComponentsInChildren<Renderer>(true).Length;
            report.AppendLine($"手沖區（手沖架、濾杯、濾紙、電子秤、壺座）：三角形 {stand}、Renderer {standRenderers}");
            Check("手沖區的三角形", stand, 1500);
            Check("手沖區的 Renderer", standRenderers, 4);
            total += stand;

            int bed = Triangles(BedVisual);
            int bedRenderers = BedVisual.GetComponentsInChildren<Renderer>(true).Length;
            report.AppendLine($"粉床：三角形 {bed}、Renderer {bedRenderers}");
            Check("粉床的三角形", bed, 1500);
            Check("粉床的 Renderer", bedRenderers, 1);
            total += bed;

            var tools = new List<(string name, Component item, string pivot, int maxTriangles)>
            {
                ("細口壺", _station.Kettle, RefinedPourOverVisuals.StreamPivotName, 3000),
                ("下壺", _station.Server, RefinedPourOverVisuals.LiquidPivotName, 1500),
                ("豆杯", _station.BeanCup, RefinedPourOverVisuals.BeansPivotName, 1500),
                ("接粉杯", _station.CatchCup, RefinedPourOverVisuals.GroundsPivotName, 1500),
            };
            for (int i = 0; i < BaristaLayout.MugCount; i++)
                tools.Add(($"馬克杯 {i + 1}", _station.Cups[BaristaLayout.CupCount + i], RefinedPourOverVisuals.LiquidPivotName, 1500));
            foreach (var (name, item, pivot, maxTriangles) in tools)
            {
                Transform visual = VisualOf(item);
                Transform content = visual.Find(pivot);
                int triangles = Triangles(visual);
                int own = visual.GetComponentsInChildren<Renderer>(true).Count(r => !IsUnder(r.transform, pivot));
                int inside = content.GetComponentsInChildren<Renderer>(true).Length;
                report.AppendLine($"{name}：三角形 {triangles}（裡面的「{pivot}」{Triangles(content)}）、Renderer {own}＋{inside}");
                Check(name + "的三角形", triangles, maxTriangles);
                Check(name + "的 Renderer", own, 3);
                Check(name + "的「" + pivot + "」的 Renderer", inside, 1);
                total += triangles;
            }

            foreach (Transform visual in PourOverVisuals())
                foreach (Renderer r in visual.GetComponentsInChildren<Renderer>(true))
                    materials.Add(r.sharedMaterial);
            report.AppendLine($"全部：三角形 {total}、材質 {materials.Count} 個（{string.Join("、", materials.Select(m => m.name).OrderBy(n => n))}）");
            Check("手沖這一半的三角形", total, 25000);
            // 第二輪新增 EK43 透明豆倉、亮面鍍鉻兩個材質（說明書：兩台磨豆機合計最多新增 3 個）
            Check("手沖這一半的材質", materials.Count, 10);

            Debug.Log(report.ToString());
            TestContext.WriteLine(report.ToString());
            Assert.IsEmpty(failures, string.Join("\n", failures) + "\n" + report);
        }

        // ---- 7. 搭了再刪，不留東西 ----

        [UnityTest]
        public IEnumerator BuildingAndDestroyingTwice_LeavesNoMeshesMaterialsOrTextures()
        {
            // 先空轉幾幀：剛重新編譯後跑的第一個測試，URP 會在頭幾幀才建立自己的暫存貼圖和材質，
            // 不等的話會被算成「多出來的」（2026-12-09 在主專案第一次跑時多了 3 個，重跑就沒有）
            for (int warm = 0; warm < 15; warm++) yield return null;
            // 精修外觀自己產生的材質、網格、貼圖：刪掉吧台之後都不在了
            var mine = new List<UnityEngine.Object>();
            foreach (Transform visual in PourOverVisuals())
            {
                foreach (Renderer r in visual.GetComponentsInChildren<Renderer>(true))
                {
                    mine.Add(r.sharedMaterial);
                    if (r.sharedMaterial.mainTexture != null) mine.Add(r.sharedMaterial.mainTexture);
                    mine.Add(r.GetComponent<MeshFilter>().sharedMesh);
                }
            }
            Assert.Greater(mine.Count, 30);

            int before = CountAssets();
            for (int i = 0; i < 2; i++)
            {
                var root = new GameObject($"【自動測試】精修的手沖吧台 {i + 1}");
                BarBench.Build(root.transform, new Vector3(0f, 0f, 4f), Quaternion.identity, _router, new CoffeeSettings(), new BaristaFeel(),
                    new BarVisuals(null, new RefinedPourOverVisuals()));
                yield return null;
                Assert.Greater(CountAssets(), before, "搭好的吧台有自己的材質、網格、貼圖");
                UnityEngine.Object.Destroy(root);
                yield return null;
                yield return null;
            }
            int after = CountAssets();
            Assert.LessOrEqual(after, before, $"搭了再刪兩次之後，材質＋貼圖＋網格從 {before} 個變成 {after} 個：精修的外觀沒有刪乾淨");

            UnityEngine.Object.Destroy(_root);
            _root = null;
            yield return null;
            yield return null;
            for (int i = 0; i < mine.Count; i++)
                Assert.IsTrue(mine[i] == null, $"第 {i} 個（{(mine[i] != null ? mine[i].name : "")}）沒有跟著吧台刪掉");
        }

        static int CountAssets()
        {
            return Resources.FindObjectsOfTypeAll<Material>().Length + Resources.FindObjectsOfTypeAll<Texture2D>().Length
                + Resources.FindObjectsOfTypeAll<Mesh>().Length;
        }

        // ---- 8. 照樣做得出一杯手沖 ----

        IEnumerator WaitUntil(Func<bool> condition, float gameSeconds, string what)
        {
            for (float t = 0f; t < gameSeconds && !condition(); t += Step) yield return null;
            Assert.IsTrue(condition(), $"{what}（等了遊戲時間 {gameSeconds} 秒）");
        }

        void Grab(IInteractable target)
        {
            IntentResult result = _router.Submit(Intent.Grab(Hand, target));
            Assert.IsTrue(result.Accepted, result.ToString());
        }

        void PutOn(ItemSocket socket)
        {
            IntentResult result = _router.Submit(Intent.Offer(Hand, socket));
            Assert.IsTrue(result.Accepted, result.ToString());
        }

        void Release()
        {
            IntentResult result = _router.Submit(Intent.Release(Hand));
            Assert.IsTrue(result.Accepted, result.ToString());
        }

        /// <summary>拿著水壺，往濾杯注水（桌面：按住左鍵，準心在濾杯上畫圈），注到秤上顯示 untilG 公克為止。</summary>
        IEnumerator PourUntil(float untilG)
        {
            Kettle kettle = _station.Kettle;
            PourOverStation pourOver = _station.PourOver;
            Vector3 centre = pourOver.DripperCentre + Vector3.up * (BaristaLayout.DripperRimY - BaristaLayout.DripperBedY);
            float t = 0f;
            for (int i = 0; i < 6000 && (pourOver.Brew == null || pourOver.Brew.PouredG < untilG); i++)
            {
                float r = (0.5f + 0.42f * Mathf.Sin(t * 1.7f)) * BaristaLayout.DripperBedRadius;
                Vector3 aim = centre + new Vector3(Mathf.Cos(t * 3.1f), 0f, Mathf.Sin(t * 3.1f)) * r;
                kettle.DriveByPointer(new PointerDrive { Use = true, HasAimPoint = true, AimPoint = aim, Aimed = pourOver.Dripper, DeltaTime = Step });
                t += Step;
                yield return null;
            }
            kettle.DriveByPointer(new PointerDrive { UseUp = true, DeltaTime = Step });
        }

        [UnityTest]
        public IEnumerator PourOver_WithTheRefinedVisuals_GrindBloomPour_IsAGreatCup_IntoAMugAndServed()
        {
            for (int i = 0; i < 10; i++) yield return null;
            Ek43Grinder ek43 = _station.Ek43;
            PourOverStation pourOver = _station.PourOver;
            Transform bed = BedVisual.Find(RefinedPourOverVisuals.BedPivotName);
            Transform grounds = VisualOf(_station.CatchCup).Find(RefinedPourOverVisuals.GroundsPivotName);
            Transform beans = VisualOf(_station.BeanCup).Find(RefinedPourOverVisuals.BeansPivotName);
            Assert.IsFalse(bed.gameObject.activeSelf, "濾杯一開始是空的");
            // 第八批 bar1：先折一張濾紙放進濾杯（共用的小幫手，走的是玩家的意圖）
            BarTestSteps.FoldAndPlaceFilter(_router, _station, Hand);

            // 倒豆 → 轉刻度 → 磨
            Grab(_station.BeanCup);
            IntentResult poured = _router.Submit(Intent.Use(Hand, ek43.Hopper));
            Assert.IsTrue(poured.Accepted, poured.ToString());
            Assert.IsFalse(beans.gameObject.activeSelf, "豆杯倒空了，豆子的外觀收起來");
            Release();
            Grab(ek43.Dial);
            float perGrind = BaristaLayout.Ek43DialDegrees / (_coffee.grindMax - _coffee.grindMin);
            ek43.Dial.DriveByPointer(new PointerDrive { Use = true, Delta = new Vector2((_coffee.grindTarget - ek43.Grind) * perGrind / _feel.dialPointerGain, 0f), DeltaTime = Step });
            Release();
            Assert.AreEqual(_coffee.grindTarget, ek43.Grind, 0.02f);
            Assert.IsTrue(_router.Submit(Intent.Press(Hand, ek43.Switch)).Accepted);
            Assert.IsTrue(ek43.On);
            yield return WaitUntil(() => !ek43.On, 10f, "磨完自己關");
            Assert.IsTrue(grounds.gameObject.activeSelf, "接粉杯裡有粉");
            Assert.Greater(grounds.localScale.y, 0.01f);

            // 倒粉
            Grab(_station.CatchCup);
            IntentResult intoDripper = _router.Submit(Intent.Use(Hand, pourOver.Dripper));
            Assert.IsTrue(intoDripper.Accepted, intoDripper.ToString());
            Release();
            yield return WaitUntil(() => _station.CatchCup.Socket != null, 2f, "接粉杯飛回原位");
            Assert.AreEqual(_coffee.pourDoseG, pourOver.GroundsG, 0.05f, "粉都進濾杯了");
            Assert.IsTrue(bed.gameObject.activeSelf, "濾杯裡看得到粉床");
            float dryBed = bed.localScale.y;

            // 悶蒸
            Grab(_station.Kettle);
            yield return PourUntil(40f);
            Transform stream = VisualOf(_station.Kettle).Find(RefinedPourOverVisuals.StreamPivotName);
            Assert.IsNotNull(pourOver.Brew);
            for (float t = 0f; t < 9f; t += Step)
            {
                _station.Kettle.DriveByPointer(new PointerDrive { DeltaTime = Step });
                yield return null;
            }
            Assert.IsFalse(stream.gameObject.activeSelf, "停手了：水柱收起來");
            Assert.IsTrue(pourOver.Brew.Bloomed, $"悶蒸（注了 {pourOver.Brew.BloomWaterG:F0} g 之後停了夠久）");

            // 繞圈注到目標
            float highestBed = 0f;
            Kettle kettle = _station.Kettle;
            Vector3 centre = pourOver.DripperCentre + Vector3.up * (BaristaLayout.DripperRimY - BaristaLayout.DripperBedY);
            bool streamSeen = false;
            float time = 0f;
            for (int i = 0; i < 6000 && pourOver.Brew.PouredG < _coffee.pourWaterG - 2f; i++)
            {
                float r = (0.5f + 0.42f * Mathf.Sin(time * 1.7f)) * BaristaLayout.DripperBedRadius;
                Vector3 aim = centre + new Vector3(Mathf.Cos(time * 3.1f), 0f, Mathf.Sin(time * 3.1f)) * r;
                kettle.DriveByPointer(new PointerDrive { Use = true, HasAimPoint = true, AimPoint = aim, Aimed = pourOver.Dripper, DeltaTime = Step });
                streamSeen |= stream.gameObject.activeSelf && stream.localScale.y > 0.05f;
                highestBed = Mathf.Max(highestBed, bed.localScale.y);
                time += Step;
                yield return null;
            }
            kettle.DriveByPointer(new PointerDrive { UseUp = true, DeltaTime = Step });
            Assert.IsTrue(streamSeen, "注水的時候看得到水柱");
            Assert.Greater(highestBed, dryBed + 0.005f, "注水的時候粉床（粉＋水）變高");
            Assert.AreEqual(0f, _station.Kettle.WastedG, 0.5f, "都注在濾杯裡");
            Release();
            yield return WaitUntil(() => pourOver.Brew.Drained, 120f, "濾杯滴完");

            // 下壺裡有咖啡；拿起來，這一壺的結果就定了
            Server server = _station.Server;
            Transform serverLiquid = VisualOf(server).Find(RefinedPourOverVisuals.LiquidPivotName);
            Assert.IsTrue(serverLiquid.gameObject.activeSelf, "下壺裡看得到咖啡");
            Grab(server);
            Assert.IsNotNull(server.Result);
            Assert.AreEqual(DrinkGrade.Great, server.Result.Grade, server.Result.ToString());

            // 倒進馬克杯、出杯
            Cup mug = _station.Cups[BaristaLayout.CupCount];
            Transform mugLiquid = VisualOf(mug).Find(RefinedPourOverVisuals.LiquidPivotName);
            IntentResult pour = _router.Submit(Intent.Use(Hand, mug));
            Assert.IsTrue(pour.Accepted, pour.ToString());
            Assert.IsFalse(serverLiquid.gameObject.activeSelf, "下壺倒空了");
            Assert.IsTrue(mugLiquid.gameObject.activeSelf, "馬克杯裡看得到咖啡");
            Assert.AreEqual(DrinkGrade.Great, mug.Result.Grade);
            Release();
            Cup served = null;
            _station.Served += (_, c) => served = c;
            Grab(mug);
            PutOn(_station.ServingSpots[0].Socket);
            Assert.AreSame(mug, served, "很棒的一杯手沖出杯了");
        }
    }
}
