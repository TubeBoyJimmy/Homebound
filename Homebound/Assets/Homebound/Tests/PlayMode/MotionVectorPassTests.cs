using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using Homebound.Runtime.Rendering;
using Object = UnityEngine.Object;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 移動向量（render-lab，2026-12-10）：補了移動向量的著色器（水族館的魚、水槽裡的景、角色的 MToon10 Fade、透明的水母和漂浮的光點）
    /// 有那個 pass，而且打開時間累積的抗鋸齒（這裡用 URP 的 TAA）時真的寫出移動向量——讀 URP 的 _MotionVectorTexture（<see cref="MotionVectorCapture"/>），
    /// 和用鏡頭算出來的「這一幀比上一幀移動了多少」比；預設（MSAA 4×）時 URP 完全不算移動向量、也不加透明物的 pass。
    /// 鏡頭在 (0, 1.5, -2) 往 +Z 看，算進 640 × 360 的 RenderTexture；測試物件都是程式建的【自動測試】物件。
    /// </summary>
    public class MotionVectorPassTests
    {
        const int Width = 640, Height = 360;
        /// <summary>量到的和應該的差多少算對（相對）。</summary>
        const float Tolerance = 0.15f;

        Camera _camera;
        RenderTexture _target;
        MotionVectorCapture _capture;
        readonly List<Object> _owned = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            if (!UpscalingSettings.PcAssetIsCurrent)
                Assert.Ignore("目前的畫質不是桌面那一組（PC_RPAsset），這些測試只在桌面的設定下跑");
            LocationTestUtil.ClearScene();
            var go = new GameObject("【自動測試】移動向量的鏡頭");
            _camera = go.AddComponent<Camera>();
            _camera.nearClipPlane = 0.05f;
            _camera.farClipPlane = 100f;
            _camera.fieldOfView = 60f;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.3f, 0.3f, 0.3f);
            UpscalingSettings.PrepareCamera(_camera);
            _target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { name = "【自動測試】移動向量" };
            _camera.targetTexture = _target;
            _camera.aspect = (float)Width / Height;
            _camera.transform.SetPositionAndRotation(new Vector3(0f, 1.5f, -2f), Quaternion.identity);
            _capture = new MotionVectorCapture(_camera);
            var light = new GameObject("【自動測試】燈").AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            _owned.Add(light.gameObject);
            Shader.SetGlobalFloat("_HbAquaTime", 10f);
            Shader.SetGlobalFloat("_HbAquaTimePrev", 10f);
        }

        [TearDown]
        public void TearDown()
        {
            _capture?.Dispose();
            UpscalingSettings.Restore();
            UpscalingSettings.AvailableOverride = null;
            UpscalingSettings.VrActiveOverride = null;
            TransparentMotionVectors.Enabled = true;
            foreach (Object o in _owned)
                if (o != null) Object.Destroy(o);
            _owned.Clear();
            if (_camera != null) Object.Destroy(_camera.gameObject);
            if (_target != null)
            {
                _target.Release();
                Object.Destroy(_target);
            }
        }

        // ---------------- 工具 ----------------

        /// <summary>【自動測試】假的可用清單：只有 URP 的 TAA，用它讓 URP 算移動向量（原生抗鋸齒這一檔）。</summary>
        static void UseTaa()
        {
            UpscalingSettings.AvailableOverride = () => new[] { UpscalingSettings.Taa };
            Assert.IsTrue(UpscalingSettings.Apply(UpscalingMode.NativeAA, UpscalingSettings.Taa), "套用 URP 的 TAA");
        }

        static bool HasPass(Shader shader, string lightMode)
        {
            for (int i = 0; i < shader.passCount; i++)
                if (string.Equals(shader.FindPassTagValue(i, new ShaderTagId("LightMode")).name, lightMode, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        Material NewMaterial(string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            Assert.IsNotNull(shader, "找不到 " + shaderName);
            Assert.IsTrue(shader.isSupported, shaderName + " 這台電腦不能用");
            var m = new Material(shader) { name = "【自動測試】" + shaderName };
            _owned.Add(m);
            return m;
        }

        GameObject Primitive(PrimitiveType type, Material material, float scale)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = "【自動測試】" + type;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.localScale = Vector3.one * scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            _owned.Add(go);
            return go;
        }

        /// <summary>讀回這一幀的移動向量，回傳 viewport 點 (x, y) 附近（半徑 radius 像素）的中位數（螢幕 UV 的位移）和最大的大小。</summary>
        Vector2 MotionAt(Vector3 viewport, int radius, out float maxMagnitude, out int samples)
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
            samples = xs.Count;
            xs.Sort();
            ys.Sort();
            return samples == 0 ? Vector2.zero : new Vector2(xs[samples / 2], ys[samples / 2]);
        }

        Vector2 Expected(Vector3 now, Vector3 previous)
        {
            Vector3 a = _camera.WorldToViewportPoint(now), b = _camera.WorldToViewportPoint(previous);
            return new Vector2(a.x - b.x, a.y - b.y);
        }

        static void AssertClose(Vector2 expected, Vector2 measured, string what)
        {
            Assert.Greater(expected.magnitude, 1e-4f, what + "：應該要有可以量的移動（測試本身的設定錯了）");
            float error = (measured - expected).magnitude / expected.magnitude;
            Assert.Less(error, Tolerance, $"{what}：應該 ({expected.x * 1000f:F3}, {expected.y * 1000f:F3})‰，量到 ({measured.x * 1000f:F3}, {measured.y * 1000f:F3})‰");
        }

        // ---------------- 測試 ----------------

        [UnityTest]
        public IEnumerator Default_Msaa_ComputesNoMotionVectors_AndAddsNoTransparentPass()
        {
            int start = Time.frameCount;
            Material m = NewMaterial("Homebound/Aquarium Fish");
            GameObject fish = Primitive(PrimitiveType.Cube, m, 0.3f);
            for (int k = 0; k < 6; k++)
            {
                fish.transform.position = new Vector3(0.01f * k, 1.5f, 1f);
                _camera.enabled = true;
                yield return null;
            }
            Assert.AreEqual(UpscalingMode.Off, UpscalingSettings.Current);
            Assert.AreEqual(-1, _capture.CapturedFrame, "預設（MSAA 4×）時 URP 不算移動向量：補的 pass 一次都沒有畫");
            Assert.Less(TransparentMotionVectors.LastEnqueuedFrame, start, "預設時不加透明物的移動向量 pass");
        }

        [UnityTest]
        public IEnumerator AquariumFish_HasMotionVectorsPass_ForTheBodyAndForTheSwimming()
        {
            Material m = NewMaterial("Homebound/Aquarium Fish");
            Assert.IsTrue(HasPass(m.shader, "MotionVectors"), "AquariumFish 要有 MotionVectors pass");
            m.SetFloat("_Mode", 0f);            // 鯊魚的動法：物件本身移動＋尾巴在頂點著色器裡擺
            m.SetFloat("_SwimAmplitude", 0.2f);
            m.SetFloat("_WaterPlaneZ", 1000f);  // 不在水裡
            GameObject fish = Primitive(PrimitiveType.Quad, m, 0.4f);
            UseTaa();
            // 1. 游動時間不動，物件往右移：移動向量＝物件的移動（上一幀的物件矩陣）
            Vector3 Pos(int k) => new Vector3(-0.3f + 0.01f * k, 1.5f, 1f);
            const int frames = 8;
            for (int k = 0; k <= frames; k++)
            {
                fish.transform.position = Pos(k);
                yield return null;
            }
            Vector2 measured = MotionAt(_camera.WorldToViewportPoint(Pos(frames)), 3, out _, out int samples);
            Assert.Greater(samples, 0);
            AssertClose(Expected(Pos(frames), Pos(frames - 1)), measured, "魚的物件移動");
            // 2. 物件不動，游動時間在走：尾巴擺動（用上一幀的游動時間算上一幀的位置）要寫出移動向量
            float maxMagnitude = 0f;
            for (int k = 0; k <= frames; k++)
            {
                Shader.SetGlobalFloat("_HbAquaTimePrev", 10f + 0.05f * (k - 1));
                Shader.SetGlobalFloat("_HbAquaTime", 10f + 0.05f * k);
                yield return null;
            }
            MotionAt(_camera.WorldToViewportPoint(Pos(frames)), 30, out maxMagnitude, out _);
            Assert.Greater(maxMagnitude, 2e-4f, "物件不動、只有游動時間在走時，擺動的部分要有移動向量");
        }

        [UnityTest]
        public IEnumerator AquariumUnderwater_StaticButNotInTheDepthTexture_StillGetsTheCameraParallax()
        {
            Material m = NewMaterial("Homebound/Aquarium Underwater");
            Assert.IsTrue(HasPass(m.shader, "MotionVectors"), "AquariumUnderwater 要有 MotionVectors pass（它沒有 DepthNormals，不在深度貼圖裡）");
            m.SetFloat("_WaterPlaneZ", 1000f);
            GameObject wall = Primitive(PrimitiveType.Quad, m, 3f);
            Vector3 point = new Vector3(0f, 1.5f, 6f);
            wall.transform.position = point;
            UseTaa();
            const int frames = 8;
            Vector3 previousViewport = Vector3.zero;
            for (int k = 0; k <= frames; k++)
            {
                previousViewport = _camera.WorldToViewportPoint(point);
                _camera.transform.position = new Vector3(-0.2f + 0.02f * k, 1.5f, -2f);
                yield return null;
            }
            Vector3 nowViewport = _camera.WorldToViewportPoint(point);
            Vector2 expected = new Vector2(nowViewport.x - previousViewport.x, nowViewport.y - previousViewport.y);
            Vector2 measured = MotionAt(nowViewport, 3, out _, out _);
            AssertClose(expected, measured, "水槽裡的景（不動、鏡頭在平移）");
        }

        [UnityTest]
        public IEnumerator MToon10Fade_WritesMotionVectors_ForTheBody_TheOutlineRing_AndSkinnedMeshes()
        {
            Material sphereMaterial = NewMaterial("Homebound/MToon10 Fade");
            Assert.IsTrue(HasPass(sphereMaterial.shader, "MotionVectors"), "MToon10 Fade 要有 MotionVectors pass");
            sphereMaterial.SetFloat("_OutlineWidthMode", 1f);
            sphereMaterial.SetFloat("_OutlineWidth", 0.02f);
            sphereMaterial.EnableKeyword("_MTOON_OUTLINE_WORLD");
            GameObject sphere = Primitive(PrimitiveType.Sphere, sphereMaterial, 0.4f); // 半徑 0.2 公尺；描邊往法線（外面）撐開

            Material columnMaterial = NewMaterial("Homebound/MToon10 Fade");
            (GameObject column, Transform joint) = SkinnedColumn(columnMaterial, 0.8f, 0.1f);
            column.transform.SetPositionAndRotation(new Vector3(0.45f, 0.95f, 1f), Quaternion.identity);
            UseTaa();

            Vector3 SpherePos(int k) => new Vector3(-0.5f + 0.01f * k, 1.6f, 1f);
            // 球面上最靠近鏡頭的那一點（量身體用：比球心近，移動向量比較大）
            Vector3 FrontPos(int k) => SpherePos(k) + (_camera.transform.position - SpherePos(k)).normalized * 0.2f;
            float Angle(int k) => -2f * k;
            Vector3 TipAt(int k) => column.transform.TransformPoint(new Vector3(0f, 0.4f, 0f) + Quaternion.Euler(0f, 0f, Angle(k)) * new Vector3(0f, 0.3f, 0f));
            const int frames = 10;
            for (int k = 0; k <= frames; k++)
            {
                sphere.transform.position = SpherePos(k);
                joint.localRotation = Quaternion.Euler(0f, 0f, Angle(k));
                yield return null;
            }
            AssertClose(Expected(FrontPos(frames), FrontPos(frames - 1)), MotionAt(_camera.WorldToViewportPoint(FrontPos(frames)), 2, out _, out _), "MToon 的身體");
            // 描邊那一圈：球的左緣再往外半個描邊寬（球本身沒有蓋到，只有往外撐開的那一圈）；輪廓在球心的深度
            Vector3 ring = SpherePos(frames) + Vector3.left * (0.2f + 0.01f);
            AssertClose(Expected(SpherePos(frames), SpherePos(frames - 1)), MotionAt(_camera.WorldToViewportPoint(ring), 0, out _, out _), "MToon 的描邊那一圈");
            AssertClose(Expected(TipAt(frames), TipAt(frames - 1)), MotionAt(_camera.WorldToViewportPoint(TipAt(frames)), 1, out _, out _), "蒙皮網格（第二根骨頭在轉）");
            Vector2 still = MotionAt(_camera.WorldToViewportPoint(column.transform.TransformPoint(new Vector3(0f, 0.1f, 0f))), 1, out _, out _);
            Assert.Less(still.magnitude, 2e-5f, "蒙皮網格不動的那一段沒有移動向量");
        }

        [UnityTest]
        public IEnumerator JellyAndFloatingSpecks_WriteTransparentMotionVectors_OnlyWhenTemporal()
        {
            Material jelly = NewMaterial("Homebound/Aquarium Jelly");
            Material glow = NewMaterial("Homebound/Aquarium Glow");
            Assert.IsTrue(HasPass(jelly.shader, TransparentMotionVectors.LightMode), "水母要有透明物的移動向量 pass");
            Assert.IsTrue(HasPass(glow.shader, TransparentMotionVectors.LightMode), "水的光要有透明物的移動向量 pass（只有漂浮的光點會寫）");
            jelly.SetFloat("_PulseDepth", 0f);
            jelly.SetFloat("_BobAmplitude", 0f);
            jelly.SetFloat("_DriftAmplitude", 0f);
            GameObject jellyQuad = Primitive(PrimitiveType.Quad, jelly, 0.4f);
            glow.SetFloat("_Mode", 4f);
            glow.SetFloat("_Sway", 0f);
            var speck = new GameObject("【自動測試】漂浮的光點");
            _owned.Add(speck);
            var mesh = new Mesh { name = "【自動測試】光點" };
            mesh.SetVertices(new[] { Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero });
            mesh.SetUVs(0, new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) });
            mesh.SetUVs(1, new[] { new Vector4(0f, 0.15f, 0f, 0f), new Vector4(0f, 0.15f, 0f, 0f), new Vector4(0f, 0.15f, 0f, 0f), new Vector4(0f, 0.15f, 0f, 0f) });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 }, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one);
            _owned.Add(mesh);
            speck.AddComponent<MeshFilter>().sharedMesh = mesh;
            speck.AddComponent<MeshRenderer>().sharedMaterial = glow;
            UseTaa();
            Vector3 JellyPos(int k) => new Vector3(-0.4f + 0.01f * k, 1.5f, 1.5f);
            Vector3 SpeckPos(int k) => new Vector3(0.4f + 0.01f * k, 1.5f, 1.5f);
            const int frames = 8;
            int start = Time.frameCount;
            for (int k = 0; k <= frames; k++)
            {
                jellyQuad.transform.position = JellyPos(k);
                speck.transform.position = SpeckPos(k);
                yield return null;
            }
            Assert.GreaterOrEqual(TransparentMotionVectors.LastEnqueuedFrame, start, "打開時間累積的方法時，遊戲的鏡頭要加上透明物的移動向量 pass");
            AssertClose(Expected(JellyPos(frames), JellyPos(frames - 1)), MotionAt(_camera.WorldToViewportPoint(JellyPos(frames)), 2, out _, out _), "水母（透明）");
            AssertClose(Expected(SpeckPos(frames), SpeckPos(frames - 1)), MotionAt(_camera.WorldToViewportPoint(SpeckPos(frames)), 1, out _, out _), "漂浮的光點（透明）");
        }

        /// <summary>兩根骨頭的蒙皮柱子（高 height，關節在中間；關節附近兩根骨頭混合）。回傳 (物件, 第二根骨頭)。</summary>
        (GameObject, Transform) SkinnedColumn(Material material, float height, float width)
        {
            var go = new GameObject("【自動測試】蒙皮柱子");
            _owned.Add(go);
            var root = new GameObject("骨頭0").transform;
            root.SetParent(go.transform, false);
            var joint = new GameObject("骨頭1").transform;
            joint.SetParent(root, false);
            joint.localPosition = new Vector3(0f, height / 2f, 0f);
            const int rings = 12;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var weights = new List<BoneWeight>();
            var triangles = new List<int>();
            Vector3[] corners = { new Vector3(-1, 0, -1), new Vector3(1, 0, -1), new Vector3(1, 0, 1), new Vector3(-1, 0, 1) };
            for (int r = 0; r <= rings; r++)
            {
                float y = height * r / rings;
                float t = Mathf.Clamp01((y - height * 0.42f) / (height * 0.16f));
                for (int c = 0; c < 4; c++)
                {
                    vertices.Add(new Vector3(corners[c].x * width / 2f, y, corners[c].z * width / 2f));
                    normals.Add(new Vector3(corners[c].x, 0f, corners[c].z).normalized);
                    weights.Add(new BoneWeight { boneIndex0 = 0, weight0 = 1f - t, boneIndex1 = 1, weight1 = t });
                }
            }
            for (int r = 0; r < rings; r++)
                for (int c = 0; c < 4; c++)
                {
                    int a = r * 4 + c, b = r * 4 + (c + 1) % 4;
                    triangles.AddRange(new[] { a, a + 4, b, b, a + 4, b + 4 });
                }
            var mesh = new Mesh { name = "【自動測試】蒙皮柱子" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.boneWeights = weights.ToArray();
            mesh.bindposes = new[] { root.worldToLocalMatrix * go.transform.localToWorldMatrix, joint.worldToLocalMatrix * go.transform.localToWorldMatrix };
            mesh.RecalculateBounds();
            _owned.Add(mesh);
            var skinned = go.AddComponent<SkinnedMeshRenderer>();
            skinned.sharedMesh = mesh;
            skinned.bones = new[] { root, joint };
            skinned.rootBone = root;
            skinned.sharedMaterial = material;
            skinned.updateWhenOffscreen = true;
            Assert.IsTrue(skinned.skinnedMotionVectors, "蒙皮網格的移動向量預設是開的（UniVRM、專案都沒有關）");
            return (go, joint);
        }
    }
}
