using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Rendering;
using S = Homebound.Runtime.Locations.ParkSpec;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 共用的樹（Locations/Nature/，第八批 W5-B）建出來之後：
    /// <list type="bullet">
    /// <item>著色器 Homebound/Tree 有畫面、影子、深度、深度法線、移動向量五個 pass；範本材質在 Resources（建置一定帶著）；
    /// 公園的樹每幀都畫移動向量（風在頂點著色器裡）、都投影子。</item>
    /// <item>風吹的時候移動向量是對的：打開 URP 的 TAA，讀回 _MotionVectorTexture（<see cref="MotionVectorCapture"/>），
    /// 和用同一個算法（<see cref="TreeWind.Offset"/>）算出來的「這一幀比上一幀移動了多少」比（同 MotionVectorPassTests 的量法）；不動的部分沒有移動向量。</item>
    /// <item>公園：樹、灌木、樹籬、落葉合併成少數幾個網格、只有兩個材質；每棵樹的樹幹有碰撞體，樹冠沒有；園路上方 2.5 公尺以下、水面上方 1.85 公尺以下沒有枝葉。</item>
    /// </list>
    /// 來回建、刪不會留下網格、材質、貼圖：公園的 <c>ParkPlayTests.RebuildingTheParkTwice_LeavesNoMaterialsTexturesOrMeshesBehind</c>、
    /// 白天的 <c>DaytimePlayTests.RebuildingTheDaytimeVersionTwice…</c> 已經包含樹（樹的材質、貼圖、網格都登記在公園產生的清單裡）。
    /// </summary>
    public class TreePlayTests
    {
        const string ParkAsset = "Assets/Homebound/Content/Locations/Park/Park.asset";
        const int Width = 640, Height = 360;

        readonly List<Object> _owned = new List<Object>();
        Camera _camera;
        RenderTexture _target;
        MotionVectorCapture _capture;

        [SetUp]
        public void SetUp()
        {
            LocationTestUtil.ClearScene();
            SceneTime.Override = null;
        }

        [TearDown]
        public void TearDown()
        {
            _capture?.Dispose();
            _capture = null;
            UpscalingSettings.Restore();
            UpscalingSettings.AvailableOverride = null;
            UpscalingSettings.VrActiveOverride = null;
            foreach (Object o in _owned)
                if (o != null) Object.Destroy(o);
            _owned.Clear();
            if (_camera != null) Object.Destroy(_camera.gameObject);
            if (_target != null)
            {
                _target.Release();
                Object.Destroy(_target);
            }
            SceneTime.Override = null;
            LocationTestUtil.DestroyAllLocations();
        }

        static LocationRoot BuildPark()
        {
            var def = LocationTestUtil.LoadAsset<LocationDefinition>(ParkAsset);
            Assert.IsNotNull(def, "找不到公園的定義檔");
            return LocationTestUtil.BuildStandalone<ParkLocation>(null, def);
        }

        static bool HasPass(Shader shader, string lightMode)
        {
            for (int i = 0; i < shader.passCount; i++)
                if (string.Equals(shader.FindPassTagValue(i, new ShaderTagId("LightMode")).name, lightMode, System.StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        static bool IsTreeMaterial(Material m) => m != null && m.shader != null && m.shader.name == TreeSpec.ShaderName;

        // ---- 1. 著色器、範本、公園的 Renderer ----

        [UnityTest]
        public IEnumerator TreeShader_HasEveryPass_AndTheParkTreesDrawMotionVectorsAndShadows()
        {
            Shader shader = Shader.Find(TreeSpec.ShaderName);
            Assert.IsNotNull(shader, "找不到 " + TreeSpec.ShaderName);
            Assert.IsTrue(shader.isSupported, TreeSpec.ShaderName + " 這台電腦不能用");
            foreach (string mode in new[] { "UniversalForward", "ShadowCaster", "DepthOnly", "DepthNormals", "MotionVectors" })
                Assert.IsTrue(HasPass(shader, mode), $"{TreeSpec.ShaderName} 要有 {mode} pass");
            var template = Resources.Load<Material>(TreeSpec.TemplateResource);
            Assert.IsNotNull(template, "Resources 裡要有樹的範本材質（建置出來的遊戲才帶得到著色器）");
            Assert.AreEqual(shader, template.shader, "範本材質用的是樹的著色器");

            LocationRoot park = BuildPark();
            yield return null;
            MeshRenderer[] trees = park.GetComponentsInChildren<MeshRenderer>().Where(r => IsTreeMaterial(r.sharedMaterial)).ToArray();
            Assert.IsTrue(trees.Any(r => r.sharedMaterial.GetFloat("_Mode") < 0.5f), "有葉叢的 Renderer");
            Assert.IsTrue(trees.Any(r => r.sharedMaterial.GetFloat("_Mode") > 0.5f), "有樹皮的 Renderer");
            foreach (MeshRenderer r in trees)
            {
                Assert.AreEqual(MotionVectorGenerationMode.Object, r.motionVectorGenerationMode, $"{r.name} 每幀都要畫移動向量（風在頂點著色器裡）");
                Assert.AreEqual(ShadowCastingMode.On, r.shadowCastingMode, $"{r.name} 要投影子");
            }
            Assert.IsNotNull(park.GetComponentInChildren<TreeWindClock>(), "地點有樹的風的時鐘");
        }

        // ---- 2. 移動向量 ----

        static Mesh Quad(string name, Vector3 center, float size, Rect uv, Vector4 wind, Vector4 tree, Color32 color, float pattern)
        {
            var mesh = new Mesh { name = "【自動測試】" + name };
            float h = size / 2f;
            mesh.SetVertices(new[] { center + new Vector3(-h, -h, 0f), center + new Vector3(-h, h, 0f), center + new Vector3(h, h, 0f), center + new Vector3(h, -h, 0f) });
            mesh.SetNormals(Enumerable.Repeat(Vector3.back, 4).ToList());
            mesh.SetColors(Enumerable.Repeat(color, 4).ToList());
            mesh.SetUVs(0, new List<Vector4>
            {
                new Vector4(uv.xMin, uv.yMin, pattern, 0f), new Vector4(uv.xMin, uv.yMax, pattern, 0f),
                new Vector4(uv.xMax, uv.yMax, pattern, 0f), new Vector4(uv.xMax, uv.yMin, pattern, 0f),
            });
            mesh.SetUVs(1, Enumerable.Repeat(wind, 4).ToList());
            mesh.SetUVs(2, Enumerable.Repeat(tree, 4).ToList());
            // 從鏡頭看（往 +Z）是順時針
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.bounds = new Bounds(center, Vector3.one * 4f);
            return mesh;
        }

        GameObject Draw(Mesh mesh, Material material)
        {
            _owned.Add(mesh);
            var go = new GameObject("【自動測試】" + mesh.name);
            _owned.Add(go);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
            return go;
        }

        Vector2 MotionAt(Vector3 viewport, int radius, out float maxMagnitude)
        {
            Vector2[] mv = _capture.ReadBack(out int w, out int h);
            Assert.IsNotNull(mv, "讀不到移動向量（這一幀 URP 沒有算移動向量？）");
            int cx = Mathf.RoundToInt(viewport.x * w), cy = Mathf.RoundToInt(viewport.y * h);
            var xs = new List<float>();
            var ys = new List<float>();
            maxMagnitude = 0f;
            for (int y = cy - radius; y <= cy + radius; y++)
                for (int x = cx - radius; x <= cx + radius; x++)
                {
                    if (x < 0 || y < 0 || x >= w || y >= h) continue;
                    Vector2 v = mv[y * w + x];
                    xs.Add(v.x);
                    ys.Add(v.y);
                    maxMagnitude = Mathf.Max(maxMagnitude, v.magnitude);
                }
            xs.Sort();
            ys.Sort();
            return xs.Count == 0 ? Vector2.zero : new Vector2(xs[xs.Count / 2], ys[ys.Count / 2]);
        }

        /// <summary>
        /// 風吹的時候（物件不動，只有風的時間在走）：一片吹得動的板子（樹皮的材質、不透明，好量）在中心的移動向量，
        /// 和 <see cref="TreeWind.Offset"/> 算出來的「這一幀的位置 − 上一幀的位置」投影到畫面上的差，相差不到 15%（同 MotionVectorPassTests 的容許值）；
        /// 不動的板子（風的比例 0：樹幹）沒有移動向量；葉叢的材質（剪掉透明的地方）也寫出移動向量。
        /// </summary>
        [UnityTest]
        public IEnumerator Wind_WritesMotionVectors_ThatMatchTheVertexMovement()
        {
            if (!UpscalingSettings.PcAssetIsCurrent) Assert.Ignore("目前的畫質不是桌面那一組（PC_RPAsset），這個測試只在桌面的設定下跑");
            var cameraGo = new GameObject("【自動測試】樹的移動向量的鏡頭");
            _camera = cameraGo.AddComponent<Camera>();
            _camera.nearClipPlane = 0.05f;
            _camera.farClipPlane = 100f;
            _camera.fieldOfView = 60f;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.3f, 0.3f, 0.3f);
            UpscalingSettings.PrepareCamera(_camera);
            _target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { name = "【自動測試】樹的移動向量" };
            _camera.targetTexture = _target;
            _camera.aspect = (float)Width / Height;
            _camera.transform.SetPositionAndRotation(new Vector3(0f, 1.5f, -2f), Quaternion.identity);
            _capture = new MotionVectorCapture(_camera);
            var light = new GameObject("【自動測試】燈").AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            _owned.Add(light.gameObject);

            var generated = new List<Object>();
            TreeMaterials materials = TreeMaterials.Create(generated);
            _owned.AddRange(generated);
            // 風放大 6 倍（一幀移動 6 公釐左右，量得準；遊戲裡是 1）
            const float strength = 6f;
            materials.Bark.SetFloat("_WindStrength", strength);
            materials.Leaves.SetFloat("_WindStrength", strength);
            Vector2 dir = TreeMaterials.DefaultWindDirection;
            var windy = new Vector4(0.7f, 1f, 2.1f, 1f);
            var windyTree = new Vector4(1.3f, 1f, 0f, 0f);
            var center = new Vector3(0.45f, 1.5f, 1f);
            var stillCenter = new Vector3(-0.55f, 1.5f, 1f);
            Rect barkUv = new Rect(0f, 0f, 1f, 1f);
            Draw(Quad("吹得動的板子", center, 0.5f, barkUv, windy, windyTree, new Color32(120, 110, 100, 255), 2f), materials.Bark);
            Draw(Quad("不動的板子", stillCenter, 0.4f, barkUv, Vector4.zero, Vector4.zero, new Color32(120, 110, 100, 255), 2f), materials.Bark);
            var leafCenter = new Vector3(0f, 0.95f, 1f);
            var leafTree = new Vector4(1.3f, 1f, 0f, TreeMesh.PackColor(new Color(0.5f, 0.3f, 0.1f)));
            Draw(Quad("葉叢", leafCenter, 0.5f, TreeTextures.Cell(TreeTextures.HedgeCell), windy, leafTree, new Color32(60, 90, 40, 255), 0f), materials.Leaves);
            UpscalingSettings.AvailableOverride = () => new[] { UpscalingSettings.Taa };
            Assert.IsTrue(UpscalingSettings.Apply(UpscalingMode.NativeAA, UpscalingSettings.Taa), "套用 URP 的 TAA");

            const float t0 = 10f, dt = 0.1f;
            const int frames = 8;
            for (int k = 0; k <= frames; k++)
            {
                Shader.SetGlobalFloat(TreeWind.PrevTimeId, t0 + dt * (k - 1));
                Shader.SetGlobalFloat(TreeWind.TimeId, t0 + dt * k);
                yield return null;
            }
            float now = t0 + dt * frames, before = now - dt;
            Vector3 posNow = center + TreeWind.Offset(center, windy, windyTree, now, strength, dir);
            Vector3 posBefore = center + TreeWind.Offset(center, windy, windyTree, before, strength, dir);
            Vector3 a = _camera.WorldToViewportPoint(posNow), b = _camera.WorldToViewportPoint(posBefore);
            var expected = new Vector2(a.x - b.x, a.y - b.y);
            Vector2 measured = MotionAt(a, 2, out _);
            Debug.Log($"樹的移動向量：應該 ({expected.x * 1000f:F3}, {expected.y * 1000f:F3})‰、量到 ({measured.x * 1000f:F3}, {measured.y * 1000f:F3})‰；世界座標移動 {(posNow - posBefore).magnitude * 1000f:F1} 公釐");
            Assert.Greater(expected.magnitude, 1e-4f, "風吹的板子這一幀要有可以量的移動（測試本身的設定錯了）");
            float error = (measured - expected).magnitude / expected.magnitude;
            Assert.Less(error, 0.15f, $"風吹的板子：應該 ({expected.x * 1000f:F3}, {expected.y * 1000f:F3})‰，量到 ({measured.x * 1000f:F3}, {measured.y * 1000f:F3})‰");
            Vector2 still = MotionAt(_camera.WorldToViewportPoint(stillCenter), 2, out _);
            Assert.Less(still.magnitude, 2e-5f, "風的比例是 0 的部分（樹幹）沒有移動向量");
            MotionAt(_camera.WorldToViewportPoint(leafCenter), 30, out float leafMax);
            Assert.Greater(leafMax, 2e-4f, "葉叢（剪掉透明的地方）也寫出移動向量");
        }

        // ---- 3. 公園：合併、材質、碰撞體 ----

        [UnityTest]
        public IEnumerator Park_TreesAreMerged_WithTwoMaterials_TrunksBlock_AndCrownsDoNot()
        {
            LocationRoot park = BuildPark();
            yield return null;
            MeshRenderer[] renderers = park.GetComponentsInChildren<MeshRenderer>();
            MeshRenderer[] trees = renderers.Where(r => IsTreeMaterial(r.sharedMaterial)).ToArray();
            var materials = new HashSet<Material>(trees.SelectMany(r => r.sharedMaterials));
            int triangles = trees.Sum(r => r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3);
            Debug.Log($"公園的樹、灌木、樹籬、落葉：Renderer {trees.Length} 個、材質 {materials.Count} 個（{string.Join("、", materials.Select(m => m.name))}）、三角形 {triangles}");
            Assert.LessOrEqual(materials.Count, TreeSpec.MaxMaterialsPerLocation, "植物的材質（不是每棵樹一個）");
            Assert.LessOrEqual(trees.Length, 8, "植物合併成少數幾個網格（不是每棵樹一個 Draw Call）");
            Assert.IsFalse(renderers.Any(r => r.sharedMaterial != null && (r.sharedMaterial.name == "Foliage" || r.sharedMaterial.name == "FoliageDark" || r.sharedMaterial.name == "Hedge")),
                "舊的「一團一團的球」的葉子材質不再用");
            Assert.LessOrEqual(triangles, 110000, "植物的三角形（公園整個的上限是 15 萬）");

            Collider[] colliders = park.GetComponentsInChildren<Collider>();
            var trunks = colliders.Where(c => c.name == ParkPlanting.TrunkName).ToList();
            Assert.AreEqual(ParkPlanting.Trees.Length + 1, trunks.Count, "每棵樹（和池邊的松）一個樹幹的碰撞體");
            foreach (Vector3 at in ParkPlanting.Trees.Select(t => t.at).Concat(new[] { ParkPlanting.Pine }))
            {
                var chest = new Vector3(at.x, 1.2f, at.z);
                Assert.IsTrue(trunks.Any(c => c.bounds.Contains(chest)), $"{at} 的樹幹擋路（胸口的高度）");
            }
            foreach (Collider c in colliders)
                Assert.LessOrEqual(c.bounds.min.y, 2.6f, $"{c.name}（{c.bounds.center:F1}）的碰撞體懸在空中：樹冠、枝葉不能有碰撞體");
            foreach (Collider c in trunks)
                Assert.LessOrEqual(c.bounds.max.y, 4.6f, $"樹幹的碰撞體 {c.bounds.center:F1} 伸進樹冠");
        }

        // ---- 4. 公園：園路、水面上方 ----

        /// <summary>
        /// 植物的網格（每個三角形的頂點、邊的中點、重心）：在可走範圍上方的點都在 2.45 公尺以上（人行道的建築限界 2.5 公尺），
        /// 在水面上方的點都在 1.85 公尺以上（從池邊看得到水面）或貼著地（沒有）。
        /// </summary>
        [UnityTest]
        public IEnumerator Park_LeavesAndBranches_StayAboveThePathsAndTheWater([Values("night", "afternoon")] string when)
        {
            DayPhase? phase = when == "afternoon" ? DayPhase.Afternoon : (DayPhase?)null;
            SceneTime.Override = phase;
            LocationRoot park = BuildPark();
            yield return null;
            IWalkableArea walkable = park.Walkable;
            int overPaths = 0, overWater = 0;
            var problems = new List<string>();
            foreach (MeshRenderer r in park.GetComponentsInChildren<MeshRenderer>().Where(x => IsTreeMaterial(x.sharedMaterial)))
            {
                Mesh mesh = r.GetComponent<MeshFilter>().sharedMesh;
                Matrix4x4 toWorld = r.transform.localToWorldMatrix;
                Vector3[] v = mesh.vertices;
                int[] t = mesh.triangles;
                for (int i = 0; i < t.Length && problems.Count < 10; i += 3)
                {
                    Vector3 a = toWorld.MultiplyPoint3x4(v[t[i]]), b = toWorld.MultiplyPoint3x4(v[t[i + 1]]), c = toWorld.MultiplyPoint3x4(v[t[i + 2]]);
                    foreach (Vector3 p in new[] { a, b, c, (a + b) / 2f, (b + c) / 2f, (c + a) / 2f, (a + b + c) / 3f })
                    {
                        var flat = new Vector3(p.x, 0f, p.z);
                        if (walkable.Contains(flat))
                        {
                            overPaths++;
                            if (p.y < TreeSpec.HeadroomOverWalkable - 0.05f) problems.Add($"園路上方 {p:F2}（{mesh.name}）");
                        }
                        else if (S.InPond(flat))
                        {
                            overWater++;
                            if (p.y < ParkPlanting.AboveWater - 0.05f) problems.Add($"水面上方 {p:F2}（{mesh.name}）");
                        }
                    }
                }
            }
            Debug.Log($"公園（{phase?.ToString() ?? "晚上"}）：園路上方的枝葉 {overPaths} 點、水面上方 {overWater} 點");
            CollectionAssert.IsEmpty(problems, "園路上方 2.5 公尺、水面上方 1.9 公尺以下有枝葉");
            Assert.Greater(overPaths, 200, "有樹冠伸到園路上方（樹下走得到）");
        }
    }
}
