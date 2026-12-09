using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.DevMode
{
    /// <summary>
    /// 展示台的布景（開發者模式）：地上一個有刻度的圓盤（每 15 度一格、0.5 和 1 公尺的圓圈、正前方一個箭頭）、
    /// 旁邊一支 2 公尺的刻度尺（每 10 公分一格、每 50 公分一條長的、1.6 公尺一條橘色的）、一個 1.6 公尺高的比例尺人形、
    /// 一張和電車座位一樣高的座位方塊（<see cref="DevModeSpec.SeatSurfaceHeight"/>，有 <see cref="SeatSpot"/>，只在「坐著」時出現）、
    /// 一條標出模型身高的橘色橫線。全部放在 <see cref="DevModeSpec.StageLayer"/>，只有展示台的鏡頭看得到。
    /// 網格合併成幾個（圓盤一個、刻度尺一個、人形一個），材質共用幾個；<see cref="Dispose"/> 時全部刪掉。
    /// </summary>
    public sealed class ShowcaseStage
    {
        public GameObject Root { get; }
        public SeatSpot Seat { get; }
        public GameObject Bench { get; }
        /// <summary>座位方塊的座面中心（展示台的本地座標）。</summary>
        public Vector3 SeatCushionLocal { get; }
        readonly GameObject _heightMarker;
        readonly List<Object> _owned = new List<Object>();

        static readonly Color DiscColor = new Color(0.66f, 0.67f, 0.69f);
        static readonly Color InkColor = new Color(0.22f, 0.23f, 0.25f);
        static readonly Color AccentColor = new Color(0.95f, 0.58f, 0.18f);
        static readonly Color RulerColor = new Color(0.93f, 0.93f, 0.92f);
        static readonly Color FigureColor = new Color(0.44f, 0.49f, 0.57f);
        static readonly Color BenchColor = new Color(0.25f, 0.36f, 0.42f);
        static readonly Color BenchBaseColor = new Color(0.32f, 0.33f, 0.35f);

        public ShowcaseStage(Transform parent)
        {
            Root = new GameObject("展示台的布景");
            Root.transform.SetParent(parent, false);

            Material disc = Mat("展示台：圓盤", DiscColor, 0.15f);
            Material ink = Mat("展示台：刻度", InkColor, 0.2f);
            Material accent = Mat("展示台：標記", AccentColor, 0.3f);
            Material ruler = Mat("展示台：尺", RulerColor, 0.3f);
            Material figure = Mat("展示台：人形", FigureColor, 0.25f);
            Material bench = Mat("展示台：座位", BenchColor, 0.1f);
            Material benchBase = Mat("展示台：座位底座", BenchBaseColor, 0.3f);

            // ---- 地上的圓盤：底盤、刻度、圓圈、正前方的箭頭
            var b = new BoxBuilder(3);
            b.AddDisc(Vector3.zero, DevModeSpec.FloorDiscRadius, DevModeSpec.FloorDiscThickness, 72, 0);
            float top = DevModeSpec.FloorDiscThickness + 0.001f;
            for (int deg = 0; deg < 360; deg += 15)
            {
                bool major = deg % 90 == 0;
                float length = major ? 0.22f : 0.12f;
                float radius = DevModeSpec.FloorDiscRadius - length / 2f - 0.02f;
                Quaternion rot = Quaternion.Euler(0f, deg, 0f);
                b.AddBox(rot * new Vector3(0f, top, radius), new Vector3(major ? 0.018f : 0.01f, 0.002f, length), rot, 1);
            }
            foreach (float ring in new[] { 0.5f, 1.0f })
                b.AddRing(new Vector3(0f, top, 0f), ring, 0.008f, 96, 1);
            // 正前方（模型面向的方向，+Z）的箭頭
            b.AddWedge(new Vector3(0f, top + 0.001f, DevModeSpec.FloorDiscRadius - 0.34f), 0.12f, 0.14f, 2);
            AddMesh("圓盤", b.Build("展示台：圓盤"), new[] { disc, ink, accent });

            // ---- 刻度尺（2 公尺；每 10 公分一格、每 50 公分長一點、1.6 公尺橘色）
            var r = new BoxBuilder(3);
            var rulerBase = new Vector3(DevModeSpec.RulerOffsetX, 0f, 0f);
            r.AddBox(rulerBase + new Vector3(0f, 0.005f, 0f), new Vector3(0.16f, 0.01f, 0.16f), Quaternion.identity, 1);
            r.AddBox(rulerBase + new Vector3(0f, DevModeSpec.RulerHeight / 2f, 0f), new Vector3(0.03f, DevModeSpec.RulerHeight, 0.03f), Quaternion.identity, 0);
            for (int cm = 10; cm <= Mathf.RoundToInt(DevModeSpec.RulerHeight * 100f); cm += 10)
            {
                float y = cm / 100f;
                bool half = cm % 50 == 0;
                bool figureMark = Mathf.Abs(y - DevModeSpec.ScaleFigureHeight) < 0.001f;
                float width = figureMark ? 0.16f : half ? 0.11f : 0.065f;
                r.AddBox(rulerBase + new Vector3(width / 2f - 0.015f, y, 0f), new Vector3(width, figureMark ? 0.012f : half ? 0.008f : 0.005f, 0.036f),
                    Quaternion.identity, figureMark ? 2 : 1);
            }
            AddMesh("刻度尺", r.Build("展示台：刻度尺"), new[] { ruler, ink, accent });

            // ---- 1.6 公尺的比例尺人形（方塊拼成的人偶，頭頂剛好 1.60）
            var f = new BoxBuilder(1);
            var figureBase = new Vector3(DevModeSpec.FigureOffsetX, 0f, 0f);
            float h = DevModeSpec.ScaleFigureHeight;
            float legTop = h * 0.49f, torsoTop = h * 0.835f, neckTop = h * 0.875f;
            f.AddBox(figureBase + new Vector3(-0.065f, legTop / 2f, 0f), new Vector3(0.10f, legTop, 0.12f), Quaternion.identity, 0);
            f.AddBox(figureBase + new Vector3(0.065f, legTop / 2f, 0f), new Vector3(0.10f, legTop, 0.12f), Quaternion.identity, 0);
            f.AddBox(figureBase + new Vector3(0f, (legTop + torsoTop) / 2f, 0f), new Vector3(0.32f, torsoTop - legTop, 0.19f), Quaternion.identity, 0);
            f.AddBox(figureBase + new Vector3(-0.205f, (legTop * 0.92f + torsoTop) / 2f, 0f), new Vector3(0.07f, torsoTop - legTop * 0.92f, 0.08f), Quaternion.identity, 0);
            f.AddBox(figureBase + new Vector3(0.205f, (legTop * 0.92f + torsoTop) / 2f, 0f), new Vector3(0.07f, torsoTop - legTop * 0.92f, 0.08f), Quaternion.identity, 0);
            f.AddBox(figureBase + new Vector3(0f, (torsoTop + neckTop) / 2f, 0f), new Vector3(0.08f, neckTop - torsoTop, 0.08f), Quaternion.identity, 0);
            f.AddBox(figureBase + new Vector3(0f, (neckTop + h) / 2f, 0f), new Vector3(0.17f, h - neckTop, 0.19f), Quaternion.identity, 0);
            AddMesh("比例尺人形（1.6 公尺）", f.Build("展示台：比例尺人形"), new[] { figure });

            // ---- 座位方塊（和電車座位一樣高）：座墊（掛 SeatSpot，面向 +Z）、底座、背靠
            Bench = new GameObject("座位方塊（電車座位的高度）");
            Bench.transform.SetParent(Root.transform, false);
            float cushionY = DevModeSpec.SeatSurfaceHeight - DevModeSpec.SeatCushionThickness / 2f;
            SeatCushionLocal = new Vector3(0f, DevModeSpec.SeatSurfaceHeight, -DevModeSpec.SeatCenterBack);
            float backZ = -DevModeSpec.SeatCenterBack - DevModeSpec.SeatDepth / 2f - DevModeSpec.SeatBackrestThickness / 2f;
            float benchWidth = DevModeSpec.SeatWidth * 3f;
            GameObject cushion = Cube(Bench.transform, "座位", new Vector3(0f, cushionY, -DevModeSpec.SeatCenterBack),
                new Vector3(DevModeSpec.SeatWidth - 0.012f, DevModeSpec.SeatCushionThickness, DevModeSpec.SeatDepth), bench);
            Cube(Bench.transform, "座位（左右）", new Vector3(0f, cushionY - 0.002f, -DevModeSpec.SeatCenterBack),
                new Vector3(benchWidth, DevModeSpec.SeatCushionThickness - 0.004f, DevModeSpec.SeatDepth - 0.004f), bench);
            float baseHeight = DevModeSpec.SeatSurfaceHeight - DevModeSpec.SeatCushionThickness;
            Cube(Bench.transform, "底座", new Vector3(0f, baseHeight / 2f, -DevModeSpec.SeatCenterBack - 0.03f),
                new Vector3(benchWidth, baseHeight, DevModeSpec.SeatDepth - 0.06f), benchBase);
            float backBottom = DevModeSpec.SeatSurfaceHeight - 0.02f;
            Cube(Bench.transform, "背靠", new Vector3(0f, (backBottom + DevModeSpec.SeatBackrestTop) / 2f, backZ),
                new Vector3(benchWidth, DevModeSpec.SeatBackrestTop - backBottom, DevModeSpec.SeatBackrestThickness), bench);
            Seat = cushion.AddComponent<SeatSpot>();
            Seat.Configure(TrainCarSpec.SeatStandOffset, TrainCarSpec.SeatHipsBackOffset);
            Bench.SetActive(false);

            // ---- 身高的橫線（量到身高之後才出現）
            _heightMarker = Cube(Root.transform, "身高", Vector3.zero, new Vector3(0.01f, 0.006f, 0.02f), accent);
            _heightMarker.SetActive(false);

            SetLayer(Root, DevModeSpec.StageLayer);
        }

        /// <summary>標出模型的身高：從刻度尺拉一條橫線到模型的中線。height ≤ 0 時藏起來。</summary>
        public void ShowHeight(float height)
        {
            if (_heightMarker == null) return;
            bool show = height > 0.3f;
            _heightMarker.SetActive(show);
            if (!show) return;
            float from = DevModeSpec.RulerOffsetX + 0.02f, to = 0.12f;
            _heightMarker.transform.localPosition = new Vector3((from + to) / 2f, height, 0f);
            _heightMarker.transform.localScale = new Vector3(to - from, 0.006f, 0.02f);
        }

        public void SetBenchVisible(bool visible)
        {
            if (Bench != null && Bench.activeSelf != visible) Bench.SetActive(visible);
        }

        /// <summary>刪掉布景和它自己做的網格、材質。</summary>
        public void Dispose()
        {
            if (Root != null) Object.Destroy(Root);
            foreach (Object o in _owned)
                if (o != null) Object.Destroy(o);
            _owned.Clear();
        }

        Material Mat(string name, Color color, float smoothness)
        {
            var m = new Material(CarMeshes.DefaultMaterial) { name = name };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            _owned.Add(m);
            return m;
        }

        void AddMesh(string name, Mesh mesh, Material[] materials)
        {
            _owned.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(Root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
        }

        static GameObject Cube(Transform parent, string name, Vector3 localPosition, Vector3 size, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = CarMeshes.Cube;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        public static void SetLayer(GameObject go, int layer)
        {
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        /// <summary>把方塊、圓盤、圓圈拼成一個網格（每個材質一個子網格）。</summary>
        sealed class BoxBuilder
        {
            readonly List<Vector3> _vertices = new List<Vector3>();
            readonly List<Vector3> _normals = new List<Vector3>();
            readonly List<int>[] _triangles;

            public BoxBuilder(int submeshes)
            {
                _triangles = new List<int>[submeshes];
                for (int i = 0; i < submeshes; i++) _triangles[i] = new List<int>();
            }

            public void AddBox(Vector3 center, Vector3 size, Quaternion rotation, int submesh)
            {
                Vector3 h = size * 0.5f;
                Quad(center, rotation, new Vector3(0, 0, 1), new Vector3(-h.x, -h.y, h.z), new Vector3(h.x, -h.y, h.z), new Vector3(h.x, h.y, h.z), new Vector3(-h.x, h.y, h.z), submesh);
                Quad(center, rotation, new Vector3(0, 0, -1), new Vector3(h.x, -h.y, -h.z), new Vector3(-h.x, -h.y, -h.z), new Vector3(-h.x, h.y, -h.z), new Vector3(h.x, h.y, -h.z), submesh);
                Quad(center, rotation, new Vector3(1, 0, 0), new Vector3(h.x, -h.y, h.z), new Vector3(h.x, -h.y, -h.z), new Vector3(h.x, h.y, -h.z), new Vector3(h.x, h.y, h.z), submesh);
                Quad(center, rotation, new Vector3(-1, 0, 0), new Vector3(-h.x, -h.y, -h.z), new Vector3(-h.x, -h.y, h.z), new Vector3(-h.x, h.y, h.z), new Vector3(-h.x, h.y, -h.z), submesh);
                Quad(center, rotation, new Vector3(0, 1, 0), new Vector3(-h.x, h.y, h.z), new Vector3(h.x, h.y, h.z), new Vector3(h.x, h.y, -h.z), new Vector3(-h.x, h.y, -h.z), submesh);
                Quad(center, rotation, new Vector3(0, -1, 0), new Vector3(-h.x, -h.y, -h.z), new Vector3(h.x, -h.y, -h.z), new Vector3(h.x, -h.y, h.z), new Vector3(-h.x, -h.y, h.z), submesh);
            }

            /// <summary>平放的圓盤：上面、側面（底面看不到，不做）。</summary>
            public void AddDisc(Vector3 center, float radius, float thickness, int segments, int submesh)
            {
                int c = _vertices.Count;
                _vertices.Add(center + new Vector3(0f, thickness, 0f));
                _normals.Add(Vector3.up);
                for (int i = 0; i <= segments; i++)
                {
                    float a = i * Mathf.PI * 2f / segments;
                    _vertices.Add(center + new Vector3(Mathf.Sin(a) * radius, thickness, Mathf.Cos(a) * radius));
                    _normals.Add(Vector3.up);
                }
                for (int i = 0; i < segments; i++) Tri(submesh, c, c + 1 + i, c + 2 + i);
                int s = _vertices.Count;
                for (int i = 0; i <= segments; i++)
                {
                    float a = i * Mathf.PI * 2f / segments;
                    var n = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    _vertices.Add(center + n * radius + new Vector3(0f, thickness, 0f));
                    _normals.Add(n);
                    _vertices.Add(center + n * radius);
                    _normals.Add(n);
                }
                for (int i = 0; i < segments; i++)
                {
                    int a0 = s + i * 2, a1 = a0 + 1, b0 = a0 + 2, b1 = a0 + 3;
                    Tri(submesh, a0, a1, b0);
                    Tri(submesh, b0, a1, b1);
                }
            }

            /// <summary>平放的細圓圈（地上的刻度）。</summary>
            public void AddRing(Vector3 center, float radius, float width, int segments, int submesh)
            {
                int s = _vertices.Count;
                for (int i = 0; i <= segments; i++)
                {
                    float a = i * Mathf.PI * 2f / segments;
                    var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    _vertices.Add(center + d * (radius - width / 2f));
                    _normals.Add(Vector3.up);
                    _vertices.Add(center + d * (radius + width / 2f));
                    _normals.Add(Vector3.up);
                }
                // Unity 的正面是從外面看順時針：內圈 → 外圈 → 下一個內圈
                for (int i = 0; i < segments; i++)
                {
                    int a0 = s + i * 2, a1 = a0 + 1, b0 = a0 + 2, b1 = a0 + 3;
                    Tri(submesh, a0, a1, b0);
                    Tri(submesh, a1, b1, b0);
                }
            }

            /// <summary>平放的三角形箭頭，尖端朝 +Z。</summary>
            public void AddWedge(Vector3 center, float width, float length, int submesh)
            {
                int s = _vertices.Count;
                _vertices.Add(center + new Vector3(0f, 0f, length / 2f));
                _vertices.Add(center + new Vector3(width / 2f, 0f, -length / 2f));
                _vertices.Add(center + new Vector3(-width / 2f, 0f, -length / 2f));
                for (int i = 0; i < 3; i++) _normals.Add(Vector3.up);
                Tri(submesh, s, s + 1, s + 2);
            }

            void Quad(Vector3 center, Quaternion rotation, Vector3 normal, Vector3 a, Vector3 b, Vector3 c, Vector3 d, int submesh)
            {
                int s = _vertices.Count;
                _vertices.Add(center + rotation * a);
                _vertices.Add(center + rotation * b);
                _vertices.Add(center + rotation * c);
                _vertices.Add(center + rotation * d);
                Vector3 n = rotation * normal;
                for (int i = 0; i < 4; i++) _normals.Add(n);
                // a、b、c、d 是從外面看順時針排的四個角：照 a → b → c、a → c → d 畫，才是 Unity 的正面
                Tri(submesh, s, s + 1, s + 2);
                Tri(submesh, s, s + 2, s + 3);
            }

            void Tri(int submesh, int a, int b, int c)
            {
                _triangles[submesh].Add(a);
                _triangles[submesh].Add(b);
                _triangles[submesh].Add(c);
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                if (_vertices.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(_vertices);
                mesh.SetNormals(_normals);
                mesh.subMeshCount = _triangles.Length;
                for (int i = 0; i < _triangles.Length; i++) mesh.SetTriangles(_triangles[i], i, false);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
