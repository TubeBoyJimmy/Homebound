using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using S = Homebound.Runtime.Locations.BeachSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 地面和海：沙灘（含西端的沙地、濱崖、砂丘）和陸地的林床是一整片高度網格（高度照 <see cref="BeachSpec.GroundHeight"/>），
    /// 水邊上面一條濕的沙（拍上來的浪到得了的地方，邊緣是浪留下的弧形），一整片海面（<see cref="BeachMaterials.Sea"/>）。
    /// <para>
    /// 海面：近的地方是格子（每個頂點記著底下沙的高度、離岸距離、離岸的方向，浪的式子只看這些），遠的地方是一圈大三角形一直到海平線（半徑
    /// <see cref="BeachSpec.SeaRadius"/>）。兩部分的接縫上頂點完全一樣，浪在接縫前已經淡掉，接起來沒有縫。
    /// </para>
    /// </summary>
    public static class BeachShore
    {
        public const string SandName = "沙灘";
        public const string ForestFloorName = "林床";
        public const string WetSandName = "濕的沙";
        public const string SeaName = "海";
        public const string FarCoastName = "遠的海岸";

        /// <summary>海面的近的格子：x 的範圍、z 從這裡開始（比最靠陸地的水邊再往陸地一點，浪才爬得上沙灘）到這裡。</summary>
        public const float SeaNearHalfWidth = 200f;
        public const float SeaNearStartZ = 13f;
        public const float SeaNearEndZ = 160f;

        public static void Build(BeachContext c)
        {
            BuildTerrain(c);
            BuildFarTerrain(c);
            BuildWetSand(c);
            BuildSea(c);
        }

        // ---- 高度網格 ----

        static List<float> NearColumns()
        {
            var xs = new List<float>();
            for (float x = -70f; x < -42f; x += 1f) xs.Add(x);
            for (float x = -42f; x < -20f; x += 0.5f) xs.Add(x);
            for (float x = -20f; x <= 70.001f; x += 1f) xs.Add(x);
            return xs;
        }

        static List<float> NearRows()
        {
            var zs = new List<float>();
            for (float z = -40f; z < -3f; z += 2f) zs.Add(z);
            for (float z = -3f; z < 0f; z += 0.5f) zs.Add(z);
            for (float z = 0f; z < 3.6f; z += 0.6f) zs.Add(z);
            zs.Add(S.PromenadeSeaZ - 0.02f);
            zs.Add(S.PromenadeSeaZ + 0.03f);
            for (float z = 4.0f; z < S.ScarpZ; z += 0.4f) zs.Add(z);
            for (float z = S.ScarpZ; z < S.ScarpFootZ; z += 0.1f) zs.Add(z);
            for (float z = S.ScarpFootZ; z < 12f; z += 0.5f) zs.Add(z);
            for (float z = 12f; z <= 34.001f; z += 1f) zs.Add(z);
            return zs;
        }

        /// <summary>林床的範圍：步道那一段是步道陸地那一側往裡 1.6 公尺以後（植栽帶的下面），西端的沙地是防砂的竹籬後面。</summary>
        public static bool IsForestFloor(float x, float z) => z < (x < S.PromenadeWestX ? S.PlateauLandZ - 0.1f : S.PromenadeLandZ - 0.3f);

        static void BuildTerrain(BeachContext c)
        {
            List<float> xs = NearColumns(), zs = NearRows();
            BuildGrid(c, xs, zs, "Terrain");
        }

        /// <summary>遠的海岸：沙灘和林床往東西兩邊延伸到 1300 公尺（很粗的格子），走在步道上看海岸線一直延伸下去。</summary>
        static void BuildFarTerrain(BeachContext c)
        {
            float[] side = { 70f, 85f, 105f, 135f, 175f, 230f, 300f, 400f, 530f, 700f, 920f, 1150f, 1300f };
            // 和近的網格同樣的列（接縫上的頂點一樣，接起來沒有縫），再往陸地多兩列
            List<float> rows = NearRows();
            rows.Insert(0, -70f);
            rows.Insert(0, -140f);
            var west = new List<float>();
            for (int i = side.Length - 1; i >= 0; i--) west.Add(-side[i]);
            BuildGrid(c, west, rows, "FarWest");
            BuildGrid(c, new List<float>(side), rows, "FarEast");
        }

        /// <summary>
        /// 一片高度網格（xs、zs 都是由小到大）：每一格依中心是不是林床分到沙或林床的網格；整格都在海面下 0.6 公尺以下的略過（被海面蓋住，看不到）。
        /// 法線用高度函式的差分算；UV 是世界座標（公尺）。
        /// </summary>
        static void BuildGrid(BeachContext c, List<float> xs, List<float> zs, string name)
        {
            int nx = xs.Count, nz = zs.Count;
            var heights = new float[nx * nz];
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                    heights[j * nx + i] = S.GroundHeight(xs[i], zs[j]);

            var sand = new GridMesh();
            var forest = new GridMesh();
            for (int j = 0; j < nz - 1; j++)
            {
                for (int i = 0; i < nx - 1; i++)
                {
                    float h00 = heights[j * nx + i], h10 = heights[j * nx + i + 1], h01 = heights[(j + 1) * nx + i], h11 = heights[(j + 1) * nx + i + 1];
                    if (Mathf.Max(Mathf.Max(h00, h10), Mathf.Max(h01, h11)) < S.SeaLevel - 0.6f) continue;
                    float cx = (xs[i] + xs[i + 1]) / 2f, cz = (zs[j] + zs[j + 1]) / 2f;
                    GridMesh target = IsForestFloor(cx, cz) ? forest : sand;
                    int a = target.Vertex(xs[i], zs[j], h00);
                    int b = target.Vertex(xs[i + 1], zs[j], h10);
                    int d = target.Vertex(xs[i], zs[j + 1], h01);
                    int e = target.Vertex(xs[i + 1], zs[j + 1], h11);
                    // 從上面看順時針：(x0,z0) → (x0,z1) → (x1,z1)、(x0,z0) → (x1,z1) → (x1,z0)
                    target.Triangle(a, d, e);
                    target.Triangle(a, e, b);
                }
            }
            if (sand.Count > 0) c.AddRenderer(c.Static, SandName + "（" + name + "）", sand.Build(SandName + name, true), c.M.Sand, false);
            if (forest.Count > 0) c.AddRenderer(c.Static, ForestFloorName + "（" + name + "）", forest.Build(ForestFloorName + name, false), c.M.ForestFloor, false);
        }

        /// <summary>高度網格的網格：同一個 (x, z) 的頂點共用；法線用高度函式的差分算。</summary>
        sealed class GridMesh
        {
            readonly Dictionary<(float, float), int> _index = new Dictionary<(float, float), int>();
            readonly List<Vector3> _vertices = new List<Vector3>();
            readonly List<Vector3> _normals = new List<Vector3>();
            readonly List<Vector2> _uv = new List<Vector2>();
            readonly List<int> _triangles = new List<int>();

            public int Count => _triangles.Count;

            public int Vertex(float x, float z, float y)
            {
                if (_index.TryGetValue((x, z), out int i)) return i;
                i = _vertices.Count;
                _index.Add((x, z), i);
                _vertices.Add(new Vector3(x, y, z));
                const float e = 0.05f;
                float dx = (S.GroundHeight(x + e, z) - S.GroundHeight(x - e, z)) / (2f * e);
                float dz = (S.GroundHeight(x, z + e) - S.GroundHeight(x, z - e)) / (2f * e);
                _normals.Add(new Vector3(-dx, 1f, -dz).normalized);
                _uv.Add(new Vector2(x, z));
                return i;
            }

            public void Triangle(int a, int b, int c)
            {
                _triangles.Add(a);
                _triangles.Add(b);
                _triangles.Add(c);
            }

            public Mesh Build(string name, bool tangents)
            {
                var mesh = new Mesh { name = name };
                if (_vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(_vertices);
                mesh.SetNormals(_normals);
                mesh.SetUVs(0, _uv);
                mesh.SetTriangles(_triangles, 0);
                mesh.RecalculateBounds();
                if (tangents) mesh.RecalculateTangents();
                return mesh;
            }
        }

        // ---- 濕的沙 ----

        /// <summary>
        /// 濕的沙：水邊往陸地到浪拍得到的地方（比水面高 <see cref="BeachSpec.WetSandRise"/>）一條，邊緣是浪留下的一個一個弧形（海灘尖角），
        /// 一路鋪到水面下 1 公尺（被海面蓋住）。貼在沙上面 1 公分。
        /// </summary>
        static void BuildWetSand(BeachContext c)
        {
            var mesh = new HomeStreetMeshBuilder();
            float step = 0.5f;
            float prevX = -70f;
            float[] prev = WetColumn(prevX);
            for (float x = -70f + step; x <= 70.001f; x += step)
            {
                float[] next = WetColumn(x);
                for (int k = 0; k < prev.Length - 1; k++)
                {
                    Vector3 a = WetPoint(prevX, prev[k]), b = WetPoint(prevX, prev[k + 1]);
                    Vector3 d = WetPoint(x, next[k]), e = WetPoint(x, next[k + 1]);
                    BeachShapes.Quad(mesh, a, b, e, d, Vector3.up);
                }
                prev = next;
                prevX = x;
            }
            Mesh built = mesh.Build(WetSandName);
            built.RecalculateTangents();
            c.AddRenderer(c.Static, WetSandName, built, c.M.WetSand, false);
        }

        /// <summary>這個 x 的濕的沙從哪裡到哪裡（z 的幾個點，由陸地往海）。</summary>
        static float[] WetColumn(float x)
        {
            float edge = WetEdgeZ(x);
            float water = S.WaterlineZ(x);
            float end = water + 1.2f;
            var zs = new float[6];
            for (int k = 0; k < zs.Length; k++) zs[k] = Mathf.Lerp(edge, end, k / (float)(zs.Length - 1));
            return zs;
        }

        /// <summary>濕的沙的陸地那一邊（z）：比水面高 <see cref="BeachSpec.WetSandRise"/> 的地方，加上浪留下的弧形（約 6 公尺一個）。</summary>
        public static float WetEdgeZ(float x)
        {
            float target = S.SeaLevel + S.WetSandRise;
            float lo = 4f, hi = 60f;
            for (int i = 0; i < 30; i++)
            {
                float mid = (lo + hi) / 2f;
                if (S.GroundHeight(x, mid) > target) lo = mid;
                else hi = mid;
            }
            float cusp = Mathf.Abs(Mathf.Sin(x * Mathf.PI / 7.0f + 0.4f));
            return (lo + hi) / 2f - 0.40f * cusp + 0.20f + 0.15f * Mathf.Sin(x * 0.37f + 1.1f);
        }

        static Vector3 WetPoint(float x, float z) => new Vector3(x, S.GroundHeight(x, z) + 0.02f, z);

        // ---- 海 ----

        static void BuildSea(BeachContext c)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uv1 = new List<Vector4>();
            var uv2 = new List<Vector2>();
            var triangles = new List<int>();

            // 近的格子
            var xs = new List<float>();
            for (float x = -SeaNearHalfWidth; x <= SeaNearHalfWidth + 1e-3f;)
            {
                xs.Add(x);
                float ax = Mathf.Abs(x);
                x += Mathf.Lerp(1.25f, 9f, BeachNoise.Smooth(60f, SeaNearHalfWidth, ax));
            }
            xs[xs.Count - 1] = SeaNearHalfWidth;
            var zs = new List<float>();
            for (float z = SeaNearStartZ; z <= SeaNearEndZ + 1e-3f;)
            {
                zs.Add(z);
                z += z < 45f ? 1f : Mathf.Lerp(1.5f, 10f, BeachNoise.Smooth(45f, SeaNearEndZ, z));
            }
            zs[zs.Count - 1] = SeaNearEndZ;
            var waterline = new float[xs.Count];
            for (int i = 0; i < xs.Count; i++) waterline[i] = S.WaterlineZ(xs[i]);
            int nx = xs.Count;
            for (int j = 0; j < zs.Count; j++)
            {
                for (int i = 0; i < nx; i++)
                {
                    float x = xs[i], z = zs[j];
                    float s = z - waterline[i];
                    float amp = (1f - BeachNoise.Smooth(100f, SeaNearEndZ - 5f, z)) * (1f - BeachNoise.Smooth(140f, SeaNearHalfWidth - 5f, Mathf.Abs(x)));
                    vertices.Add(new Vector3(x, S.SeaLevel, z));
                    normals.Add(Vector3.up);
                    uv1.Add(new Vector4(S.GroundHeight(x, z), s, amp, 0f));
                    uv2.Add(new Vector2(0f, 1f));
                }
            }
            for (int j = 0; j < zs.Count - 1; j++)
            {
                for (int i = 0; i < nx - 1; i++)
                {
                    int a = j * nx + i, b = a + 1, d = a + nx, e = d + 1;
                    triangles.Add(a); triangles.Add(d); triangles.Add(e);
                    triangles.Add(a); triangles.Add(e); triangles.Add(b);
                }
            }

            // 遠的一圈：近的格子的外框（左邊、上面、右邊）和半徑 SeaRadius 的圓弧之間，照角度像拉鍊一樣接起來
            var inner = new List<int>();
            for (int j = 0; j < zs.Count; j++) inner.Add(j * nx);                       // 左邊（由近到遠）
            for (int i = 1; i < nx; i++) inner.Add((zs.Count - 1) * nx + i);           // 上面（由左到右）
            for (int j = zs.Count - 2; j >= 0; j--) inner.Add(j * nx + nx - 1);         // 右邊（由遠到近）
            var outer = new List<int>();
            const int arcSteps = 72;
            const float arcFrom = -89.5f, arcTo = 89.5f;
            for (int k = 0; k <= arcSteps; k++)
            {
                float angle = Mathf.Lerp(arcFrom, arcTo, k / (float)arcSteps) * Mathf.Deg2Rad;
                var p = new Vector3(Mathf.Sin(angle) * S.SeaRadius, S.SeaLevel, Mathf.Cos(angle) * S.SeaRadius);
                outer.Add(vertices.Count);
                vertices.Add(p);
                normals.Add(Vector3.up);
                uv1.Add(new Vector4(-30f, 2000f, 0f, 0f));
                uv2.Add(new Vector2(0f, 1f));
            }
            float Angle(int index) => Mathf.Atan2(vertices[index].x, vertices[index].z);
            int ii = 0, oo = 0;
            while (ii < inner.Count - 1 || oo < outer.Count - 1)
            {
                bool advanceInner;
                if (ii >= inner.Count - 1) advanceInner = false;
                else if (oo >= outer.Count - 1) advanceInner = true;
                else advanceInner = Angle(inner[ii + 1]) < Angle(outer[oo + 1]);
                if (advanceInner)
                {
                    AddUp(triangles, vertices, inner[ii], outer[oo], inner[ii + 1]);
                    ii++;
                }
                else
                {
                    AddUp(triangles, vertices, inner[ii], outer[oo], outer[oo + 1]);
                    oo++;
                }
            }

            var mesh = new Mesh { name = SeaName, indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(1, uv1);
            mesh.SetUVs(2, uv2);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            // 浪會把海面抬高、壓低一點：邊界框上下多留 1 公尺，視錐剔除才不會切到
            Bounds bounds = mesh.bounds;
            bounds.Expand(new Vector3(0f, 2f, 0f));
            mesh.bounds = bounds;
            MeshRenderer renderer = c.AddRenderer(c.Root, SeaName, mesh, c.M.Sea, false);
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        /// <summary>加一個從上面看順時針的三角形（正面朝上）。</summary>
        static void AddUp(List<int> triangles, List<Vector3> vertices, int a, int b, int c)
        {
            Vector3 n = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
            if (Mathf.Abs(n.y) < 1e-8f) return;
            triangles.Add(a);
            if (n.y > 0f)
            {
                triangles.Add(b);
                triangles.Add(c);
            }
            else
            {
                triangles.Add(c);
                triangles.Add(b);
            }
        }
    }
}
