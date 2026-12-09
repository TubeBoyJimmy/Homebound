using System;
using System.Collections;
using System.Collections.Generic;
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
    /// 咖啡吧台義式這一半的精修外觀（DESIGN.md §5 M5 第五批）：單獨搭一個用 <see cref="RefinedEspressoVisuals"/> 的吧台（手沖那一半是方塊版），
    /// 檢查外觀守合約——只有網格、不超出外框、握把對上握點並跟著轉、該空的地方是空的、放東西的面是平的、工具的支點、數量上限、
    /// 搭出來再刪掉不留東西——最後照 <see cref="BaristaPlayTests"/> 的步驟做一杯義式，確認功能零件用得起來。
    /// 吧台的根物件在原點、沒有旋轉，所以世界座標就是吧台座標；頂點都換算到吧台座標再比。
    /// </summary>
    public class BarRefinedEspressoTests
    {
        const HandSide Hand = HandSide.Right;
        const float Step = 1f / 30f;
        /// <summary>公開的深度：Strada X 69 公分、Leva X 64.5 公分（滴水盤的前緣到整台最後面）。</summary>
        const float StradaDepth = 0.69f;
        const float LevaDepth = 0.645f;

        GameObject _root;
        InteractionRouter _router;
        BarStation _station;
        CoffeeSettings _coffee;
        BaristaFeel _feel;

        [SetUp]
        public void SetUp()
        {
            Time.captureDeltaTime = Step;
            _root = new GameObject("【自動測試】精修的吧台");
            _router = new InteractionRouter();
            _coffee = new CoffeeSettings();
            _feel = new BaristaFeel();
            // 桌面的手（和 GameRoot 一樣掛在鏡頭上）：抓起來的工具會跟著它
            var cam = new GameObject("【自動測試】鏡頭");
            cam.transform.SetParent(_root.transform, false);
            cam.transform.localPosition = new Vector3(1.4f, 0.6f, -0.5f);
            cam.AddComponent<PlayerHands>().Init(_router);
            _station = Build();
        }

        BarStation Build()
        {
            return BarBench.Build(_root.transform, Vector3.zero, Quaternion.identity, _router, _coffee, _feel,
                new BarVisuals(new RefinedEspressoVisuals(), null));
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            if (_root != null) UnityEngine.Object.Destroy(_root);
        }

        // ---- 找外觀、量網格 ----

        Transform Find(string path)
        {
            Transform t = _station.transform.Find(path);
            Assert.IsNotNull(t, $"找不到 {path}");
            return t;
        }

        static Transform VisualOf(Transform owner)
        {
            Transform visual = owner.Find(BarBench.VisualName);
            Assert.IsNotNull(visual, $"{owner.name} 沒有「{BarBench.VisualName}」");
            return visual;
        }

        static List<Renderer> RenderersOf(params Transform[] visuals)
        {
            var list = new List<Renderer>();
            foreach (Transform v in visuals) list.AddRange(v.GetComponentsInChildren<Renderer>(true));
            return list;
        }

        /// <summary>義式這一半的每一個「外觀」：機身、會動的零件、水柱、填壓區、敲渣桶、杯墊、工具。</summary>
        List<(string label, Transform visual)> EspressoVisuals()
        {
            var list = new List<(string, Transform)>
            {
                ("Strada", VisualOf(Find("Strada"))),
                ("Leva", VisualOf(Find("Leva"))),
                ("E80S GbW", VisualOf(Find("E80S GbW"))),
                ("填壓區", VisualOf(Find("填壓區"))),
                ("敲渣桶", VisualOf(Find("敲渣桶"))),
                ("出杯區", VisualOf(Find("出杯區"))),
            };
            for (int i = 1; i <= 2; i++)
            {
                list.Add(($"Strada 撥桿 {i}", VisualOf(Find($"Strada/Strada 沖煮頭 {i} 的撥桿"))));
                list.Add(($"Strada 水柱 {i}", VisualOf(Find($"Strada/Strada 沖煮頭 {i} 的水柱"))));
                list.Add(($"Leva 拉霸 {i}", VisualOf(Find($"Leva/Leva 沖煮頭 {i} 的拉霸"))));
                list.Add(($"Leva 水柱 {i}", VisualOf(Find($"Leva/Leva 沖煮頭 {i} 的水柱"))));
            }
            for (int i = 0; i < _station.Portafilters.Count; i++) list.Add(($"沖煮把手 {i + 1}", VisualOf(_station.Portafilters[i].transform)));
            list.Add(("填壓器", VisualOf(_station.Tamper.transform)));
            for (int i = 0; i < BaristaLayout.CupCount; i++) list.Add(($"濃縮杯 {i + 1}", VisualOf(_station.Cups[i].transform)));
            return list;
        }

        /// <summary>這些 Renderer 的所有頂點，換算到 space 的座標（預設是吧台座標）。</summary>
        List<Vector3> Vertices(IEnumerable<Renderer> renderers, Transform space = null)
        {
            space = space != null ? space : _station.transform;
            var list = new List<Vector3>();
            foreach (Renderer r in renderers)
            {
                Mesh mesh = r.GetComponent<MeshFilter>().sharedMesh;
                Matrix4x4 m = space.worldToLocalMatrix * r.transform.localToWorldMatrix;
                foreach (Vector3 v in mesh.vertices) list.Add(m.MultiplyPoint3x4(v));
            }
            return list;
        }

        /// <summary>這些 Renderer 的所有三角形，換算到 space 的座標（預設是吧台座標）。</summary>
        List<(Vector3 a, Vector3 b, Vector3 c)> Triangles(IEnumerable<Renderer> renderers, Transform space = null)
        {
            space = space != null ? space : _station.transform;
            var list = new List<(Vector3, Vector3, Vector3)>();
            foreach (Renderer r in renderers)
            {
                Mesh mesh = r.GetComponent<MeshFilter>().sharedMesh;
                Matrix4x4 m = space.worldToLocalMatrix * r.transform.localToWorldMatrix;
                Vector3[] vertices = mesh.vertices;
                int[] triangles = mesh.triangles;
                for (int i = 0; i < triangles.Length; i += 3)
                    list.Add((m.MultiplyPoint3x4(vertices[triangles[i]]), m.MultiplyPoint3x4(vertices[triangles[i + 1]]), m.MultiplyPoint3x4(vertices[triangles[i + 2]])));
            }
            return list;
        }

        Bounds BoundsOf(IEnumerable<Renderer> renderers, Transform space = null)
        {
            List<Vector3> vertices = Vertices(renderers, space);
            Assert.IsNotEmpty(vertices, "沒有任何網格");
            var bounds = new Bounds(vertices[0], Vector3.zero);
            foreach (Vector3 v in vertices) bounds.Encapsulate(v);
            return bounds;
        }

        /// <summary>從 (x, z) 正上方往下看，maxY 以下第一個碰到的面的高度；沒有面就是負無限大。</summary>
        static float SurfaceBelow(List<(Vector3 a, Vector3 b, Vector3 c)> triangles, float x, float z, float maxY)
        {
            float best = float.NegativeInfinity;
            foreach ((Vector3 a, Vector3 b, Vector3 c) in triangles)
            {
                float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                if (Mathf.Abs(d) < 1e-12f) continue;
                float w0 = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / d;
                float w1 = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / d;
                float w2 = 1f - w0 - w1;
                if (w0 < -1e-5f || w1 < -1e-5f || w2 < -1e-5f) continue;
                float y = w0 * a.y + w1 * b.y + w2 * c.y;
                if (y <= maxY && y > best) best = y;
            }
            return best;
        }

        /// <summary>水平距離 centre（x, z）半徑 radius 以內、高度在 yMin 到 yMax 之間，沒有任何頂點。</summary>
        static void AssertEmpty(List<Vector3> vertices, Vector2 centre, float radius, float yMin, float yMax, string what)
        {
            foreach (Vector3 v in vertices)
            {
                if (v.y <= yMin || v.y >= yMax) continue;
                float d = Vector2.Distance(new Vector2(v.x, v.z), centre);
                Assert.GreaterOrEqual(d, radius, $"{what}：頂點 ({v.x:F3}, {v.y:F3}, {v.z:F3}) 在要空著的範圍裡（離中心 {d:F3} 公尺）");
            }
        }

        static int TriangleCount(IEnumerable<Renderer> renderers)
        {
            int count = 0;
            foreach (Renderer r in renderers)
            {
                Mesh mesh = r.GetComponent<MeshFilter>().sharedMesh;
                for (int s = 0; s < mesh.subMeshCount; s++) count += (int)mesh.GetIndexCount(s) / 3;
            }
            return count;
        }

        static Transform Child(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static Renderer GripOf(Transform pivot)
        {
            Transform grip = VisualOf(pivot).Find(RefinedEspressoVisuals.GripName);
            Assert.IsNotNull(grip, $"{pivot.name} 的外觀裡沒有「{RefinedEspressoVisuals.GripName}」");
            return grip.GetComponent<Renderer>();
        }

        // ---- 1. 外觀只有網格 ----

        [UnityTest]
        public IEnumerator Visuals_AreOnlyMeshes_AndEverythingVisibleIsUnderAVisual()
        {
            yield return null;
            int visuals = 0;
            foreach (Transform t in _station.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != BarBench.VisualName) continue;
                visuals++;
                foreach (Component c in t.GetComponentsInChildren<Component>(true))
                    Assert.IsTrue(c is Transform || c is MeshFilter || c is MeshRenderer,
                        $"{t.parent.name} 的外觀裡有 {c.GetType().Name}（{c.name}）：外觀只能有 MeshFilter、MeshRenderer（不能有碰撞體、腳本、燈）");
            }
            Assert.Greater(visuals, 20, "每台器材、零件、工具都有「外觀」");
            foreach (Renderer r in _station.GetComponentsInChildren<Renderer>(true))
            {
                if (r.GetComponent<SegmentDisplay>() != null) continue;
                Transform t = r.transform;
                while (t != null && t.name != BarBench.VisualName) t = t.parent;
                Assert.IsNotNull(t, $"{r.name}：看得到的東西（顯示器除外）都要在「外觀」底下");
            }
            // 義式這一半用的是精修的外觀（材質是精修的那一套，不是方塊版的）
            foreach ((string label, Transform visual) in EspressoVisuals())
            {
                List<Renderer> renderers = RenderersOf(visual);
                Assert.IsNotEmpty(renderers, $"{label} 的外觀是空的");
                foreach (Renderer r in renderers)
                {
                    Assert.IsNotNull(r.sharedMaterial, $"{label} 的 {r.name} 沒有材質");
                    StringAssert.StartsWith("Espresso", r.sharedMaterial.name, $"{label} 的 {r.name} 不是精修外觀的材質");
                    Assert.IsNotNull(r.GetComponent<MeshFilter>().sharedMesh, $"{label} 的 {r.name} 沒有網格");
                }
            }
        }

        // ---- 2. 外框 ----

        [UnityTest]
        public IEnumerator Machines_StayInsideTheirLayoutBoxes()
        {
            yield return null;
            const float tolerance = 0.015f;
            var report = new StringBuilder("外框：\n");
            // Strada X、Leva X：機身連休息時（角度 0）的撥桿、拉霸一起量（Leva X 整台最高的地方是拉霸的握把）；深度是滴水盤的前緣到整台最後面
            Assert.AreEqual(StradaDepth, BaristaLayout.StradaBackZ - BaristaLayout.StradaTrayFrontZ, 1e-4f, "Strada X 的公開深度");
            Assert.AreEqual(LevaDepth, BaristaLayout.LevaBackZ - BaristaLayout.LevaTrayFrontZ, 1e-4f, "Leva X 的公開深度");
            CheckBox("Strada",
                new Vector3(BaristaLayout.StradaFromX, 0f, BaristaLayout.StradaTrayFrontZ),
                new Vector3(BaristaLayout.StradaFromX + BaristaLayout.StradaWidth, BaristaLayout.StradaHeight, BaristaLayout.StradaBackZ), tolerance, report,
                "Strada/Strada 沖煮頭 1 的撥桿", "Strada/Strada 沖煮頭 2 的撥桿");
            CheckBox("Leva",
                new Vector3(BaristaLayout.LevaFromX, 0f, BaristaLayout.LevaTrayFrontZ),
                new Vector3(BaristaLayout.LevaFromX + BaristaLayout.LevaWidth, BaristaLayout.LevaHeight, BaristaLayout.LevaBackZ), tolerance, report,
                "Leva/Leva 沖煮頭 1 的拉霸", "Leva/Leva 沖煮頭 2 的拉霸");
            // E80S：整台從托盤的前緣到機身（圓筒）的後緣深 GrinderDepth（第二輪照照片改：出粉口、把手架、托盤都在機身正面的前面）
            CheckBox("E80S GbW",
                new Vector3(BaristaLayout.GrinderCenterX - BaristaLayout.GrinderWidth / 2f, 0f, BaristaLayout.GrinderBackZ - BaristaLayout.GrinderDepth),
                new Vector3(BaristaLayout.GrinderCenterX + BaristaLayout.GrinderWidth / 2f, BaristaLayout.GrinderHeight, BaristaLayout.GrinderBackZ),
                tolerance, report);
            Debug.Log(report.ToString());
            TestContext.WriteLine(report.ToString());
        }

        void CheckBox(string machine, Vector3 min, Vector3 max, float tolerance, StringBuilder report, params string[] parts)
        {
            List<Renderer> renderers = RenderersOf(VisualOf(Find(machine)));
            foreach (string part in parts) renderers.AddRange(RenderersOf(VisualOf(Find(part))));
            Bounds b = BoundsOf(renderers);
            report.AppendLine($"{machine}：{b.min.ToString("F3")} – {b.max.ToString("F3")}（外框 {min.ToString("F3")} – {max.ToString("F3")}）");
            for (int axis = 0; axis < 3; axis++)
            {
                string name = "XYZ"[axis].ToString();
                Assert.GreaterOrEqual(b.min[axis], min[axis] - tolerance, $"{machine} 的外觀往 −{name} 超出外框：{b.min[axis]:F3} < {min[axis]:F3}");
                Assert.LessOrEqual(b.max[axis], max[axis] + tolerance, $"{machine} 的外觀往 +{name} 超出外框：{b.max[axis]:F3} > {max[axis]:F3}");
                // 也要真的佔滿外框，不是縮成一小塊
                Assert.Greater(b.size[axis], (max[axis] - min[axis]) * 0.8f, $"{machine} 的外觀在 {name} 只有 {b.size[axis]:F3}，外框是 {max[axis] - min[axis]:F3}");
            }
        }

        // ---- 3. 握把對上握點 ----

        [UnityTest]
        public IEnumerator Handles_SitOnTheGripPoints_AndFollowThemThroughTheirRange()
        {
            yield return null;
            for (int i = 1; i <= BaristaLayout.StradaGroupX.Length; i++)
            {
                Transform pivot = Find($"Strada/Strada 沖煮頭 {i} 的撥桿");
                HingeControl hinge = pivot.GetComponent<HingeControl>();
                Renderer grip = GripOf(pivot);
                Vector3 atZero = pivot.position + pivot.parent.TransformDirection(BaristaLayout.PaddleHandleAtZero);
                Assert.Less(Vector3.Distance(BoundsOf(new[] { grip }).center, atZero), 0.005f, $"Strada 撥桿 {i} 的握把在 PaddleHandleAtZero");
                foreach (float angle in new[] { _feel.paddleMaxDegrees / 2f, _feel.paddleMaxDegrees })
                {
                    hinge.SetAngle(angle);
                    Assert.AreEqual(angle, hinge.Angle, 1e-3f);
                    Assert.Less(Vector3.Distance(BoundsOf(new[] { grip }).center, hinge.GripPoint), 0.005f, $"Strada 撥桿 {i} 轉到 {angle} 度：握把跟著握點");
                }
                hinge.SetAngle(0f);
            }
            for (int i = 1; i <= BaristaLayout.LevaGroupX.Length; i++)
            {
                Transform pivot = Find($"Leva/Leva 沖煮頭 {i} 的拉霸");
                HingeControl hinge = pivot.GetComponent<HingeControl>();
                Renderer grip = GripOf(pivot);
                Vector3 atZero = pivot.position + pivot.parent.TransformDirection(BaristaLayout.LeverHandleAtZero);
                Assert.Less(Vector3.Distance(BoundsOf(new[] { grip }).center, atZero), 0.005f, $"Leva 拉霸 {i} 的握把在 LeverHandleAtZero");
                foreach (float angle in new[] { _feel.leverDownDegrees / 2f, _feel.leverDownDegrees })
                {
                    hinge.SetAngle(angle);
                    Assert.AreEqual(angle, hinge.Angle, 1e-3f);
                    Assert.Less(Vector3.Distance(BoundsOf(new[] { grip }).center, hinge.GripPoint), 0.005f, $"Leva 拉霸 {i} 拉到 {angle} 度：握把跟著握點");
                }
                // 拉到底：整支拉霸都在滴水盤的頂面以上，也沒有往後穿進機身
                Bounds lever = BoundsOf(RenderersOf(VisualOf(pivot)));
                Assert.GreaterOrEqual(lever.min.y, BaristaLayout.TrayY, $"Leva 拉霸 {i} 拉到底時低於滴水盤的頂面");
                Assert.LessOrEqual(lever.max.z, BaristaLayout.LevaBodyFrontZ, $"Leva 拉霸 {i} 拉到底時穿進機身");
                hinge.SetAngle(0f);
            }
        }

        // ---- 4. 該空的地方是空的、放東西的面是平的 ----

        [UnityTest]
        public IEnumerator SpacesForCupsAndPortafilters_AreEmpty_AndSurfacesAreFlatWhereThingsSit()
        {
            yield return null;
            var machines = new[]
            {
                (name: "Strada", groups: BaristaLayout.StradaGroupX, groupZ: BaristaLayout.StradaGroupZ, part: " 的撥桿"),
                (name: "Leva", groups: BaristaLayout.LevaGroupX, groupZ: BaristaLayout.LevaGroupZ, part: " 的拉霸"),
            };
            foreach ((string name, float[] groups, float groupZ, string part) in machines)
            {
                // 機身＋角度 0 的撥桿、拉霸
                List<Renderer> renderers = RenderersOf(VisualOf(Find(name)));
                for (int i = 1; i <= groups.Length; i++) renderers.AddRange(RenderersOf(VisualOf(Find($"{name}/{name} 沖煮頭 {i}{part}"))));
                List<Vector3> vertices = Vertices(renderers);
                List<(Vector3, Vector3, Vector3)> triangles = Triangles(renderers);
                foreach (float gx in groups)
                {
                    var centre = new Vector2(gx, groupZ);
                    AssertEmpty(vertices, centre, 0.06f, BaristaLayout.TrayY + 0.002f, BaristaLayout.GroupSeatY - 0.002f, $"{name} 沖煮頭（x = {gx}）正下方放把手和杯子的空間");
                    float lowest = float.PositiveInfinity;
                    foreach (Vector3 v in vertices)
                        if (v.y > 0.2f && v.y < 0.45f && Vector2.Distance(new Vector2(v.x, v.z), centre) < 0.05f) lowest = Mathf.Min(lowest, v.y);
                    Assert.AreEqual(BaristaLayout.GroupSeatY, lowest, 0.002f, $"{name} 沖煮頭（x = {gx}）的底面");
                    float tray = float.NegativeInfinity;
                    for (int k = 0; k < 9; k++)
                    {
                        Vector2 p = centre + (k == 0 ? Vector2.zero : 0.02f * new Vector2(Mathf.Cos(k * Mathf.PI / 4f), Mathf.Sin(k * Mathf.PI / 4f)));
                        tray = Mathf.Max(tray, SurfaceBelow(triangles, p.x, p.y, BaristaLayout.GroupSeatY - 0.01f));
                    }
                    Assert.AreEqual(BaristaLayout.TrayY, tray, 0.002f, $"{name} 沖煮頭（x = {gx}）正下方的滴水盤頂面");
                }
            }

            // E80S：把手架周圍半徑 5 公分、從杯口往下 6 公分（往上到出粉口下面）是空的；出粉口在正上方
            Vector3 fork = BaristaLayout.GrinderFork;
            List<Renderer> grinderRenderers = RenderersOf(VisualOf(Find("E80S GbW")));
            List<Vector3> grinder = Vertices(grinderRenderers);
            AssertEmpty(grinder, new Vector2(fork.x, fork.z), 0.05f, fork.y - 0.06f, fork.y + 0.03f, "E80S 把手架周圍");
            bool spoutAbove = false;
            foreach (Vector3 v in grinder)
                if (v.y > fork.y + 0.03f && v.y < fork.y + 0.10f && Vector2.Distance(new Vector2(v.x, v.z), new Vector2(fork.x, fork.z)) < 0.012f) spoutAbove = true;
            Assert.IsTrue(spoutAbove, "E80S 的出粉口在把手架的正上方");
            float forkArms = SurfaceBelow(Triangles(grinderRenderers), fork.x + 0.0565f, fork.z, fork.y);
            Assert.That(forkArms, Is.InRange(fork.y - 0.012f, fork.y), "把手架的臂托在杯口下面一點點");

            // 填壓墊：上方是空的、頂面在 TampMat 的高度；填壓器的小墊子頂面在 TamperHome 的高度
            Vector3 mat = BaristaLayout.TampMat;
            List<Renderer> tampRenderers = RenderersOf(VisualOf(Find("填壓區")));
            AssertEmpty(Vertices(tampRenderers), new Vector2(mat.x, mat.z), 0.06f, mat.y + 0.001f, mat.y + BaristaLayout.PortafilterRestHeight + 0.03f, "填壓墊上方");
            List<(Vector3, Vector3, Vector3)> tamp = Triangles(tampRenderers);
            Assert.AreEqual(mat.y, SurfaceBelow(tamp, mat.x, mat.z, 0.1f), 0.001f, "填壓墊的頂面");
            Vector3 rest = BaristaLayout.TamperHome;
            Assert.AreEqual(rest.y, SurfaceBelow(tamp, rest.x, rest.z, 0.1f), 0.001f, "填壓器小墊子的頂面");

            // 溫杯區：四個杯子的位置上方是空的、頂面平的在 StradaHeight
            List<Renderer> stradaRenderers = RenderersOf(VisualOf(Find("Strada")));
            List<Vector3> strada = Vertices(stradaRenderers);
            List<(Vector3, Vector3, Vector3)> stradaTriangles = Triangles(stradaRenderers);
            for (int i = 0; i < BaristaLayout.CupCount; i++)
            {
                Vector3 home = BaristaLayout.CupHome(i);
                AssertEmpty(strada, new Vector2(home.x, home.z), BaristaLayout.CupRadius + 0.006f, home.y + 0.001f, home.y + BaristaLayout.CupHeight + 0.01f, $"溫杯區 {i + 1} 上方");
                for (int k = 0; k < 5; k++)
                {
                    Vector2 p = new Vector2(home.x, home.z) + (k == 0 ? Vector2.zero : 0.025f * new Vector2(Mathf.Cos(k * Mathf.PI / 2f), Mathf.Sin(k * Mathf.PI / 2f)));
                    Assert.AreEqual(home.y, SurfaceBelow(stradaTriangles, p.x, p.y, home.y + 0.1f), 0.002f, $"溫杯區 {i + 1} 的頂面");
                }
            }

            // 敲渣桶：橫桿在 KnockBar（頂比它高 1 公分多），桶是開口朝上的（桶裡往下看是桶底）
            Vector3 bar = BaristaLayout.KnockBar;
            Vector3 box = BaristaLayout.KnockBox;
            List<(Vector3, Vector3, Vector3)> knock = Triangles(RenderersOf(VisualOf(Find("敲渣桶"))));
            Assert.That(SurfaceBelow(knock, bar.x, bar.z, 1f) - bar.y, Is.InRange(0.006f, 0.02f), "敲渣桶的橫桿在 KnockBar");
            Assert.Less(SurfaceBelow(knock, box.x + 0.05f, box.z + 0.05f, 1f), 0.03f, "敲渣桶開口朝上：桶裡往下看是桶底");
            Assert.That(SurfaceBelow(knock, box.x + 0.081f, box.z + 0.05f, 1f), Is.InRange(BaristaLayout.KnockBoxSize.y - 0.004f, BaristaLayout.KnockBoxSize.y + 0.004f), "敲渣桶的桶邊");

            // 出杯的杯墊：頂面在出杯位置往上 4 公釐（放置點的高度）
            Vector3 serve = BaristaLayout.ServingSpot;
            Assert.AreEqual(0.004f, SurfaceBelow(Triangles(RenderersOf(VisualOf(Find("出杯區")))), serve.x, serve.z, 0.1f), 0.001f, "杯墊的頂面");
        }

        // ---- 5. 工具 ----

        [UnityTest]
        public IEnumerator Tools_FollowTheContract_OriginsPivotsAndShapes()
        {
            yield return null;
            var visuals = new RefinedEspressoVisuals();
            Transform holder = Child(_root.transform, "【自動測試】工具的外觀");
            holder.position = new Vector3(5f, 1f, 5f);

            // 沖煮把手：原點以上沒有東西、握柄往 −Z 伸出去、粉的支點在濾杯底、底下的外觀佔 y 0–1
            Transform portafilter = Child(holder, "沖煮把手");
            Transform grounds = visuals.Portafilter(portafilter, _station, out Renderer groundsRenderer);
            Assert.IsNotNull(grounds, "回傳粉的支點");
            Assert.IsNotNull(groundsRenderer, "回傳粉的 Renderer");
            Assert.AreSame(portafilter, grounds.parent, "粉的支點掛在外觀底下");
            Assert.IsTrue(groundsRenderer.transform.IsChildOf(grounds), "粉的 Renderer 在支點底下");
            Assert.Less(Vector3.Distance(grounds.localPosition, new Vector3(0f, -BaristaLayout.BasketDepth, 0f)), 1e-4f, "粉的支點在濾杯底的中心");
            Assert.AreEqual(Vector3.one, grounds.localScale);
            Bounds groundsShape = BoundsOf(new[] { groundsRenderer }, grounds);
            Assert.AreEqual(0f, groundsShape.min.y, 1e-4f, "粉的外觀從支點往上長");
            Assert.AreEqual(1f, groundsShape.max.y, 1e-4f, "粉的外觀高 1（功能零件改 localScale.y）");
            Assert.Less(groundsShape.extents.x, BaristaLayout.BasketRadius, "粉比濾杯小");
            var body = new List<Renderer>();
            foreach (Renderer r in portafilter.GetComponentsInChildren<Renderer>(true))
                if (!r.transform.IsChildOf(grounds)) body.Add(r);
            Bounds shape = BoundsOf(body, portafilter);
            Assert.LessOrEqual(shape.max.y, 0.002f, "沖煮把手：原點（濾杯杯口）以上沒有東西");
            Assert.That(-shape.min.z, Is.InRange(0.12f, 0.18f), "握柄往 −Z 伸出去 12–18 公分");
            Assert.AreEqual(-BaristaLayout.PortafilterRestHeight, shape.min.y, 0.003f, "出水口的底端（放在填壓墊上剛好踩著墊子）");
            Assert.LessOrEqual(body.Count, 3, "沖煮把手的 Renderer（粉另外算）");

            // 濃縮杯：液面的支點在杯子裡面的底、外觀佔 y 0–1、比杯子的外徑小；杯子是空心的
            Transform cup = Child(holder, "濃縮杯");
            Transform liquid = visuals.EspressoCup(cup, _station);
            Assert.IsNotNull(liquid, "回傳液面的支點");
            Assert.AreSame(cup, liquid.parent);
            Assert.That(liquid.localPosition.y, Is.GreaterThan(0f).And.LessThan(BaristaLayout.CupHeight * 0.3f), "液面的支點在杯子裡面的底");
            Assert.Less(new Vector2(liquid.localPosition.x, liquid.localPosition.z).magnitude, 1e-4f, "液面的支點在杯子的中心線上");
            Renderer[] liquidRenderers = liquid.GetComponentsInChildren<Renderer>(true);
            Assert.AreEqual(1, liquidRenderers.Length, "液面一個 Renderer");
            Bounds liquidShape = BoundsOf(liquidRenderers, liquid);
            Assert.AreEqual(0f, liquidShape.min.y, 1e-4f);
            Assert.AreEqual(1f, liquidShape.max.y, 1e-4f);
            Assert.Less(Mathf.Max(liquidShape.extents.x, liquidShape.extents.z), BaristaLayout.CupRadius - 0.006f, "液面在杯壁裡面（比外徑小）");
            var ceramic = new List<Renderer>();
            foreach (Renderer r in cup.GetComponentsInChildren<Renderer>(true))
                if (!r.transform.IsChildOf(liquid)) ceramic.Add(r);
            Assert.AreEqual(liquid.localPosition.y, SurfaceBelow(Triangles(ceramic, cup), 0f, 0f, 1f), 0.002f, "杯子是空心的：從杯口往下看到的是杯底內側");
            Bounds cupShape = BoundsOf(ceramic, cup);
            Assert.AreEqual(0f, cupShape.min.y, 1e-4f, "杯底在原點");
            Assert.AreEqual(BaristaLayout.CupHeight, cupShape.max.y, 0.001f, "杯子的高度");
            Assert.LessOrEqual(cupShape.max.z, BaristaLayout.CupRadius + 0.0005f, "杯身的半徑（耳朵在 +X）");

            // 填壓器：原點在壓粉那一面、半徑 TamperRadius，握柄往 +Y
            Transform tamper = Child(holder, "填壓器");
            visuals.Tamper(tamper, _station);
            Bounds tamperShape = BoundsOf(RenderersOf(tamper), tamper);
            Assert.AreEqual(0f, tamperShape.min.y, 1e-4f, "壓粉的那一面在原點");
            Assert.AreEqual(BaristaLayout.TamperRadius, tamperShape.extents.x, 0.001f, "填壓器的半徑");
            Assert.That(tamperShape.max.y, Is.InRange(0.08f, 0.12f), "握柄往 +Y");

            // 水柱：從出水口往下到滴水盤，兩道細的
            Transform stream = Child(holder, "水柱");
            visuals.GroupStream(stream, _station);
            Bounds streamShape = BoundsOf(RenderersOf(stream), stream);
            Assert.AreEqual(-(BaristaLayout.SpoutY - BaristaLayout.TrayY), streamShape.min.y, 0.003f, "水柱往下到滴水盤");
            Assert.GreaterOrEqual(streamShape.max.y, 0f, "水柱從出水口開始");
            Assert.Less(streamShape.extents.x, 0.02f, "兩道細細的水柱");
            UnityEngine.Object.Destroy(holder.gameObject);
        }

        // ---- 6. 數量 ----

        [UnityTest]
        public IEnumerator Budgets_TrianglesRenderersAndMaterials_AreWithinTheLimits()
        {
            yield return null;
            var report = new StringBuilder("義式這一半（三角形／Renderer）：\n");
            var materials = new HashSet<Material>();
            int total = 0;

            int Measure(string label, int maxRenderers, params Transform[] visuals)
            {
                List<Renderer> renderers = RenderersOf(visuals);
                foreach (Renderer r in renderers) materials.Add(r.sharedMaterial);
                int triangles = TriangleCount(renderers);
                total += triangles;
                report.AppendLine($"{label}：{triangles}／{renderers.Count}");
                foreach (Transform v in visuals)
                    Assert.LessOrEqual(RenderersOf(v).Count, maxRenderers, $"{label}：Renderer 太多");
                return triangles;
            }

            Transform paddle1 = VisualOf(Find("Strada/Strada 沖煮頭 1 的撥桿")), paddle2 = VisualOf(Find("Strada/Strada 沖煮頭 2 的撥桿"));
            Transform lever1 = VisualOf(Find("Leva/Leva 沖煮頭 1 的拉霸")), lever2 = VisualOf(Find("Leva/Leva 沖煮頭 2 的拉霸"));
            int strada = Measure("Strada 機身", 7, VisualOf(Find("Strada"))) + Measure("Strada 撥桿 ×2", 2, paddle1, paddle2);
            Assert.LessOrEqual(strada, 14000, "Strada（機身＋撥桿）的三角形");
            int leva = Measure("Leva 機身", 7, VisualOf(Find("Leva"))) + Measure("Leva 拉霸 ×2", 2, lever1, lever2);
            Assert.LessOrEqual(leva, 16000, "Leva（機身＋拉霸）的三角形");
            // 兩台咖啡機不會動的部分：依材質合併，不透明的 ≤ 6 個；半透明的（Strada X 側框的玻璃、Leva X 的透明外殼和圓盤）另外最多 1 個，不投射影子
            foreach (string machine in new[] { "Strada", "Leva" })
            {
                List<Renderer> body = RenderersOf(VisualOf(Find(machine)));
                List<Renderer> see = body.FindAll(r => r.sharedMaterial.renderQueue >= (int)UnityEngine.Rendering.RenderQueue.Transparent);
                Assert.LessOrEqual(body.Count - see.Count, 6, $"{machine} 不透明的 Renderer");
                Assert.LessOrEqual(see.Count, 1, $"{machine} 半透明的 Renderer");
                foreach (Renderer r in see)
                    Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, r.shadowCastingMode, $"{machine} 的 {r.name}：半透明的部分不投射影子");
            }
            Assert.LessOrEqual(Measure("E80S GbW", 5, VisualOf(Find("E80S GbW"))), 6000, "E80S 的三角形");
            // E80S：不會動的部分依材質合併成 4 個以內，透明的豆倉另外 1 個（不投射影子）
            List<Renderer> e80s = RenderersOf(VisualOf(Find("E80S GbW")));
            List<Renderer> clear = e80s.FindAll(r => r.sharedMaterial.renderQueue >= (int)UnityEngine.Rendering.RenderQueue.Transparent);
            Assert.LessOrEqual(e80s.Count - clear.Count, 4, "E80S 不透明的 Renderer");
            Assert.LessOrEqual(clear.Count, 1, "E80S 透明的豆倉的 Renderer");
            foreach (Renderer r in clear)
                Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, r.shadowCastingMode, $"{r.name}：透明的豆倉不投射影子");
            for (int i = 1; i <= 2; i++)
            {
                Assert.LessOrEqual(Measure($"Strada 水柱 {i}", 2, VisualOf(Find($"Strada/Strada 沖煮頭 {i} 的水柱"))), 1500, $"Strada 水柱 {i} 的三角形");
                Assert.LessOrEqual(Measure($"Leva 水柱 {i}", 2, VisualOf(Find($"Leva/Leva 沖煮頭 {i} 的水柱"))), 1500, $"Leva 水柱 {i} 的三角形");
            }
            foreach (string station in new[] { "填壓區", "敲渣桶", "出杯區" })
                Assert.LessOrEqual(Measure(station, 3, VisualOf(Find(station))), 1500, $"{station}的三角形");
            for (int i = 0; i < _station.Portafilters.Count; i++)
            {
                Transform visual = VisualOf(_station.Portafilters[i].transform);
                Transform grounds = visual.Find(RefinedEspressoVisuals.GroundsPivotName);
                Assert.IsNotNull(grounds);
                Assert.AreEqual(1, RenderersOf(grounds).Count, "粉一個 Renderer");
                Assert.LessOrEqual(RenderersOf(visual).Count - 1, 3, "沖煮把手的 Renderer（粉另外算）");
                Assert.LessOrEqual(Measure($"沖煮把手 {i + 1}（含粉）", 4, visual), 1500, $"沖煮把手 {i + 1}（含粉）的三角形");
            }
            Assert.LessOrEqual(Measure("填壓器", 3, VisualOf(_station.Tamper.transform)), 1500, "填壓器的三角形");
            for (int i = 0; i < BaristaLayout.CupCount; i++)
            {
                Transform visual = VisualOf(_station.Cups[i].transform);
                Transform liquid = visual.Find(RefinedEspressoVisuals.LiquidPivotName);
                Assert.IsNotNull(liquid);
                Assert.AreEqual(1, RenderersOf(liquid).Count, "液面一個 Renderer");
                Assert.LessOrEqual(RenderersOf(visual).Count - 1, 3, "濃縮杯的 Renderer（液面另外算）");
                Assert.LessOrEqual(Measure($"濃縮杯 {i + 1}（含液面）", 4, visual), 1500, $"濃縮杯 {i + 1}（含液面）的三角形");
            }
            report.AppendLine($"合計三角形 {total}；材質 {materials.Count} 個");
            Debug.Log(report.ToString());
            TestContext.WriteLine(report.ToString());
            Assert.LessOrEqual(total, 45000, "義式這一半全部加起來的三角形");
            // 第二輪新增 3 個（Strada X 的霧面深灰、半透明的玻璃、格柵的貼圖集）：最多 11 個
            Assert.LessOrEqual(materials.Count, 11, "義式這一半的材質");
        }

        // ---- 6b. 佔的範圍 ----

        /// <summary>
        /// 兩台咖啡機（含蒸氣管、撥片、側框、腳）佔的範圍：Strada X 在 x 0.00–0.85（右邊 0.90 是填壓器）、Leva X 在 x 1.80–2.68
        /// （左邊是 EK43 的大豆倉、右邊是馬克杯），兩台的 z 都在 0.00–0.72（不凸出檯面）。撥桿轉過整個範圍都算；
        /// 拉霸算休息的時候（拉下來的時候本來就是往操作者那邊伸出去）。
        /// </summary>
        [UnityTest]
        public IEnumerator Machines_StayInsideTheirFootprintsOnTheCounter()
        {
            yield return null;
            var report = new StringBuilder("佔的範圍（吧台座標）：\n");
            void Check(string label, List<Renderer> renderers, float minX, float maxX)
            {
                Bounds b = BoundsOf(renderers);
                report.AppendLine($"{label}：x {b.min.x:F3}–{b.max.x:F3}、z {b.min.z:F3}–{b.max.z:F3}");
                Assert.GreaterOrEqual(b.min.x, minX - 1e-4f, $"{label} 往 −X 超出範圍：{b.min.x:F3} < {minX:F2}");
                Assert.LessOrEqual(b.max.x, maxX + 1e-4f, $"{label} 往 +X 超出範圍：{b.max.x:F3} > {maxX:F2}");
                Assert.GreaterOrEqual(b.min.z, -1e-4f, $"{label} 凸出檯面的前緣：z {b.min.z:F3}");
                Assert.LessOrEqual(b.max.z, BaristaLayout.CounterDepth + 1e-4f, $"{label} 凸出檯面的後緣：z {b.max.z:F3}");
            }
            List<Renderer> strada = RenderersOf(VisualOf(Find("Strada")));
            for (int i = 1; i <= 2; i++) strada.AddRange(RenderersOf(VisualOf(Find($"Strada/Strada 沖煮頭 {i} 的撥桿"))));
            foreach (float angle in new[] { 0f, _feel.paddleMaxDegrees / 2f, _feel.paddleMaxDegrees })
            {
                for (int i = 1; i <= 2; i++) Find($"Strada/Strada 沖煮頭 {i} 的撥桿").GetComponent<HingeControl>().SetAngle(angle);
                Check($"Strada X（撥桿 {angle:F0} 度）", strada, 0.00f, 0.85f);
            }
            List<Renderer> leva = RenderersOf(VisualOf(Find("Leva")));
            for (int i = 1; i <= 2; i++) leva.AddRange(RenderersOf(VisualOf(Find($"Leva/Leva 沖煮頭 {i} 的拉霸"))));
            Check("Leva X（拉霸休息）", leva, 1.80f, 2.68f);
            Debug.Log(report.ToString());
            TestContext.WriteLine(report.ToString());
        }

        // ---- 6c. 秒數、克數從操作者的眼睛看得到 ----

        /// <summary>
        /// 每個沖煮頭的秒數、克數（兩台都在沖煮頭左邊的小螢幕上）：從操作者的眼睛（那個沖煮頭的正前方、檯面上方 0.6、檯面邊緣外 0.45 公尺）
        /// 看向數字的四個角和中心（顯示最寬的數字時），視線上沒有任何機身、沖煮把手（裝在每一個沖煮頭上）、撥桿或拉霸（轉到範圍裡的五個角度）的三角形。
        /// </summary>
        [UnityTest]
        public IEnumerator GroupDisplays_AreVisibleFromTheOperatorsEyes_NotBlockedByTheBodyHandlesOrLevers()
        {
            yield return null;
            var machines = new[]
            {
                (name: "Strada", groups: BaristaLayout.StradaGroupX, part: " 的撥桿", max: _feel.paddleMaxDegrees),
                (name: "Leva", groups: BaristaLayout.LevaGroupX, part: " 的拉霸", max: _feel.leverDownDegrees),
            };
            var report = new StringBuilder("秒數、克數的顯示：\n");
            foreach ((string name, float[] groups, string part, float max) in machines)
            {
                // 沖煮把手：原位的那一支（插在這台的第一個沖煮頭上），複製到每一個沖煮頭（左右平移）
                Portafilter home = null;
                foreach (Portafilter p in _station.Portafilters)
                    if (p.SeatedIn != null && p.SeatedIn.transform.parent == Find(name)) home = p;
                Assert.IsNotNull(home, $"{name} 的第一個沖煮頭上插著沖煮把手");
                List<(Vector3 a, Vector3 b, Vector3 c)> handle = Triangles(RenderersOf(VisualOf(home.transform)));
                float homeX = _station.transform.InverseTransformPoint(home.transform.position).x;
                for (int angleStep = 0; angleStep <= 4; angleStep++)
                {
                    float angle = max * angleStep / 4f;
                    List<Renderer> renderers = RenderersOf(VisualOf(Find(name)));
                    for (int i = 1; i <= groups.Length; i++)
                    {
                        Transform pivot = Find($"{name}/{name} 沖煮頭 {i}{part}");
                        pivot.GetComponent<HingeControl>().SetAngle(angle);
                        renderers.AddRange(RenderersOf(VisualOf(pivot)));
                    }
                    List<(Vector3 a, Vector3 b, Vector3 c)> triangles = Triangles(renderers);
                    foreach (float gx in groups)
                        foreach ((Vector3 a, Vector3 b, Vector3 c) in handle)
                        {
                            var shift = new Vector3(gx - homeX, 0f, 0f);
                            triangles.Add((a + shift, b + shift, c + shift));
                        }
                    for (int i = 1; i <= groups.Length; i++)
                    {
                        var eye = new Vector3(groups[i - 1], 0.6f, -0.45f);
                        foreach ((string what, string text) in new[] { ("秒數", "88"), ("克數", "88.8") })
                        {
                            SegmentDisplay display = Find($"{name}/{name} 沖煮頭 {i} 的{what}").GetComponent<SegmentDisplay>();
                            display.Show(text);
                            Bounds digits = display.GetComponent<MeshFilter>().sharedMesh.bounds;
                            Assert.Greater(digits.size.x, 0.02f, $"{name} 沖煮頭 {i} 的{what}有東西");
                            var targets = new List<Vector3> { digits.center };
                            foreach (float sx in new[] { -1f, 1f })
                                foreach (float sy in new[] { -1f, 1f })
                                    targets.Add(digits.center + new Vector3(sx * digits.extents.x * 0.95f, sy * digits.extents.y * 0.95f, 0f));
                            foreach (Vector3 local in targets)
                            {
                                Vector3 target = _station.transform.InverseTransformPoint(display.transform.TransformPoint(local));
                                Vector3 end = target + (eye - target).normalized * 0.001f;
                                foreach ((Vector3 a, Vector3 b, Vector3 c) in triangles)
                                    Assert.IsFalse(SegmentHitsTriangle(eye, end, a, b, c),
                                        $"{name} 沖煮頭 {i}（{part.Trim()} {angle:F0} 度）：從操作者的眼睛 {eye} 看{what}（{target:F3}）被擋住");
                            }
                        }
                    }
                }
                for (int i = 1; i <= groups.Length; i++) Find($"{name}/{name} 沖煮頭 {i}{part}").GetComponent<HingeControl>().SetAngle(0f);
                report.AppendLine($"{name}：{groups.Length} 個沖煮頭 × 2 個顯示 × 5 個點 × 5 個角度，都沒被擋住");
            }
            Debug.Log(report.ToString());
            TestContext.WriteLine(report.ToString());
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

        // ---- 7. 搭出來再刪掉 ----

        [UnityTest]
        public IEnumerator BuildingAndDestroyingTwice_LeavesNoMeshesMaterialsOrTexturesBehind()
        {
            yield return null;
            // 這個吧台自己產生的網格、材質、貼圖：刪掉吧台之後都要不見
            var mine = new List<UnityEngine.Object>();
            foreach ((string _, Transform visual) in EspressoVisuals())
            {
                foreach (Renderer r in RenderersOf(visual))
                {
                    mine.Add(r.GetComponent<MeshFilter>().sharedMesh);
                    mine.Add(r.sharedMaterial);
                    Texture texture = r.sharedMaterial.GetTexture("_BaseMap");
                    if (texture != null) mine.Add(texture);
                }
            }
            var names = new List<string>();
            foreach (UnityEngine.Object o in mine) names.Add(o.name);
            Assert.Greater(_station.OwnedCount, 10);
            UnityEngine.Object.Destroy(_station.gameObject);
            yield return null;
            yield return null;
            for (int i = 0; i < mine.Count; i++)
                Assert.IsTrue(mine[i] == null, $"{names[i]} 沒有跟著吧台刪掉");

            int before = CountAssets();
            for (int i = 0; i < 2; i++)
            {
                BarStation station = Build();
                yield return null;
                Assert.Greater(CountAssets(), before, "搭好的吧台有自己的網格、材質、貼圖");
                UnityEngine.Object.Destroy(station.gameObject);
                yield return null;
                yield return null;
            }
            int after = CountAssets();
            Assert.LessOrEqual(after, before, $"搭出來再刪掉兩次之後，網格＋材質＋貼圖從 {before} 個變成 {after} 個：精修的外觀沒有刪乾淨");
        }

        static int CountAssets()
        {
            return Resources.FindObjectsOfTypeAll<Material>().Length + Resources.FindObjectsOfTypeAll<Texture2D>().Length
                + Resources.FindObjectsOfTypeAll<Mesh>().Length;
        }

        // ---- 8. 用精修的外觀做一杯義式 ----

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

        static void Push(HingeControl hinge, Vector2 delta)
        {
            hinge.DriveByPointer(new PointerDrive { Use = true, Delta = delta, DeltaTime = Step });
        }

        [UnityTest]
        public IEnumerator AGreatEspresso_WithTheRefinedVisuals_GrindTampLockPullKnockServe()
        {
            EspressoGroup group = _station.Groups[0];
            Portafilter portafilter = _station.Portafilters[0];
            Cup cup = _station.Cups[0];
            yield return WaitUntil(() => group.Locked, 2f, "一開始把手鎖著");
            Transform grounds = portafilter.transform.Find(BarBench.VisualName + "/" + RefinedEspressoVisuals.GroundsPivotName);
            Transform liquid = cup.transform.Find(BarBench.VisualName + "/" + RefinedEspressoVisuals.LiquidPivotName);
            Transform stream = group.transform.parent.Find(group.GroupName + " 的水柱");
            Assert.IsNotNull(grounds, "把手的外觀裡有「粉」的支點");
            Assert.IsNotNull(liquid, "杯子的外觀裡有「液面」的支點");
            Assert.IsNotNull(stream);
            Assert.IsFalse(grounds.gameObject.activeSelf, "空的把手看不到粉");
            Assert.IsFalse(liquid.gameObject.activeSelf, "空杯看不到液面");
            Assert.IsFalse(stream.gameObject.activeSelf, "還沒出水");

            // 磨豆：放上把手架、等它磨完
            Grab(portafilter);
            PutOn(_station.Grinder.Fork);
            yield return WaitUntil(() => !_station.Grinder.Grinding && portafilter.DoseG > 1f, 10f, "磨到設定的克數");
            Assert.AreEqual(_coffee.espressoDoseG, portafilter.DoseG, 0.01f);
            Assert.IsTrue(grounds.gameObject.activeSelf, "有粉了");
            float loose = grounds.localScale.y;
            Assert.That(loose, Is.InRange(0.015f, BaristaLayout.BasketDepth), "蓬鬆的粉快裝滿濾杯");

            // 填壓
            Grab(portafilter);
            PutOn(_station.TampMat);
            Tamper tamper = _station.Tamper;
            Grab(tamper);
            for (int i = 0; i < 300 && tamper.Pressure < 1f - 1e-3f; i++)
            {
                tamper.DriveByPointer(new PointerDrive { Use = true, UseDown = i == 0, Aimed = portafilter, DeltaTime = Step });
                yield return null;
            }
            tamper.DriveByPointer(new PointerDrive { UseUp = true, Aimed = portafilter, DeltaTime = Step });
            Release();
            yield return WaitUntil(() => tamper.Socket != null, 2f, "填壓器飛回原位");
            Assert.IsTrue(portafilter.Tamped);
            Assert.Less(grounds.localScale.y, loose, "壓過的粉往下沉");

            // 裝上沖煮頭、放杯子
            Grab(portafilter);
            PutOn(group.Seat);
            yield return WaitUntil(() => group.Locked, 2f, "把手自動轉到鎖緊");
            Grab(cup);
            PutOn(group.Tray);

            // 撥桿撥到底
            HingeControl paddle = group.transform.parent.Find(group.GroupName + " 的撥桿").GetComponent<HingeControl>();
            Grab(paddle);
            Push(paddle, new Vector2(-200f, 0f));
            Assert.AreEqual(_feel.paddleMaxDegrees, paddle.Angle, 1e-3f);
            yield return null;
            Assert.IsNotNull(group.Shot, "開始萃取");
            Release();
            yield return WaitUntil(() => cup.LiquidG >= _coffee.espressoYieldG - 1.2f, 60f, "杯子裡接到目標的液重");
            Assert.IsTrue(stream.gameObject.activeSelf, "萃取中看得到水柱");
            Assert.IsTrue(liquid.gameObject.activeSelf, "杯子裡有咖啡");
            Assert.Greater(liquid.localScale.y, 0.005f, "液面升上來了");
            Assert.Less(liquid.localScale.y, BaristaLayout.CupHeight, "液面在杯子裡");

            // 撥回去
            Grab(paddle);
            Push(paddle, new Vector2(200f, 0f));
            Release();
            yield return WaitUntil(() => group.Shot == null, 5f, "滴完、這一次萃取結束");
            Assert.IsNotNull(cup.Result);
            Assert.AreEqual(DrinkGrade.Great, cup.Result.Grade, cup.Result.ToString());
            Assert.IsTrue(portafilter.Spent);
            // 功能零件把用過的粉餅改成深色（MaterialPropertyBlock 改在我們回傳的 Renderer 上）
            Renderer groundsRenderer = grounds.GetComponentInChildren<Renderer>(true);
            var block = new MaterialPropertyBlock();
            groundsRenderer.GetPropertyBlock(block);
            Assert.Less(block.GetColor("_BaseColor").r, 0.2f, "用過的粉餅是深色的");
            yield return WaitUntil(() => !stream.gameObject.activeSelf, 3f, "水柱關掉了");

            // 敲渣、出杯
            Grab(portafilter);
            IntentResult knock = _router.Submit(Intent.Use(Hand, _station.KnockBox));
            Assert.IsTrue(knock.Accepted, knock.ToString());
            Assert.IsFalse(grounds.gameObject.activeSelf, "敲掉之後看不到粉");
            PutOn(group.Seat);
            Cup served = null;
            _station.Served += (_, c) => served = c;
            Grab(cup);
            PutOn(_station.ServingSpots[0].Socket);
            Assert.AreSame(cup, served);
            Assert.AreEqual(DrinkGrade.Great, served.Result.Grade);
        }
    }
}
