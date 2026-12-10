using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 山上的步道的合併網格（給 Homebound/Hill Nature 著色器用）：和 <see cref="HomeStreetMeshBuilder"/> 一樣把很多零件合成一個網格，
    /// 另外每個頂點帶著顏色和風的資料：
    /// <list type="bullet">
    /// <item>頂點色 rgb：這個零件的顏色（秋天的樹葉一棵一種顏色、一團一團略有不同；遠景的房子一棟一種顏色）；a：會被風吹動的比例（0 不動、1 動得最多）。</item>
    /// <item>uv1.x：風的相位（每棵樹、每叢草不一樣）；地面是「步道的比例」（0 落葉的地面、1 步道的土）。</item>
    /// <item>uv1.y：葉子細微晃動的比例；地面是「頭上樹冠的濃淡」（只在樹冠底下畫光斑）。</item>
    /// </list>
    /// 面的頂點順序：從外面看是順時針（Unity 的正面）。uv0 以公尺計算。
    /// </summary>
    public sealed class HillTrailNatureMesh
    {
        readonly List<Vector3> _vertices = new List<Vector3>();
        readonly List<Vector3> _normals = new List<Vector3>();
        readonly List<Color32> _colors = new List<Color32>();
        readonly List<Vector2> _uv0 = new List<Vector2>();
        readonly List<Vector4> _uv1 = new List<Vector4>();
        readonly List<int> _triangles = new List<int>();

        public int VertexCount => _vertices.Count;
        public int TriangleCount => _triangles.Count / 3;

        /// <summary>加一個頂點，回傳它的編號。</summary>
        public int Vertex(Vector3 position, Vector3 normal, Color color, Vector2 uv, Vector4 data)
        {
            _vertices.Add(position);
            _normals.Add(normal);
            _colors.Add(color);
            _uv0.Add(uv);
            _uv1.Add(data);
            return _vertices.Count - 1;
        }

        /// <summary>一個三角形（三個頂點編號；從外面看順時針）。</summary>
        public void Triangle(int a, int b, int c)
        {
            _triangles.Add(a);
            _triangles.Add(b);
            _triangles.Add(c);
        }

        /// <summary>
        /// 凹凸不平的球（樹冠、灌木、草叢的團）：半徑隨方向起伏 ±bumpiness。wind(local) 回傳每個頂點會動的比例（local 是相對中心、除以半徑的位置），
        /// 頂點色的明暗：越往下、越往裡越暗（樹冠下緣的陰影），上面亮一點。
        /// </summary>
        public void AddBlob(Vector3 center, Vector3 radii, float bumpiness, int seed, Color color, float phase, float flutter,
            System.Func<Vector3, float> wind, int longitude = 10, int latitude = 7)
        {
            var random = new System.Random(seed);
            var k = new Vector3[3];
            var phases = new float[3];
            for (int i = 0; i < 3; i++)
            {
                k[i] = new Vector3((float)random.NextDouble() * 2f - 1f, (float)random.NextDouble() * 2f - 1f, (float)random.NextDouble() * 2f - 1f).normalized * (3f + i * 2.4f);
                phases[i] = (float)random.NextDouble() * 6.283f;
            }
            int start = _vertices.Count;
            for (int j = 0; j <= latitude; j++)
            {
                float phi = Mathf.PI * j / latitude;
                for (int i = 0; i <= longitude; i++)
                {
                    float theta = Mathf.PI * 2f * (i % longitude) / longitude;
                    var unit = new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(theta));
                    float n = 0f;
                    for (int o = 0; o < 3; o++) n += Mathf.Sin(Vector3.Dot(unit, k[o]) + phases[o]) / (o + 1);
                    float scale = 1f + bumpiness * n / 1.83f;
                    Vector3 offset = Vector3.Scale(unit, radii) * scale;
                    var normal = new Vector3(offset.x / (radii.x * radii.x), offset.y / (radii.y * radii.y), offset.z / (radii.z * radii.z)).normalized;
                    // 上亮下暗、凹進去的地方暗一點
                    float shade = Mathf.Lerp(0.72f, 1.05f, unit.y * 0.5f + 0.5f) * Mathf.Lerp(0.88f, 1.04f, (n / 1.83f) * 0.5f + 0.5f);
                    Color c = color * shade;
                    c.a = 1f;
                    float w = wind != null ? Mathf.Clamp01(wind(unit * scale)) : 0f;
                    c.a = w;
                    Vertex(center + offset, normal, c, new Vector2(theta * Mathf.Max(radii.x, radii.z), phi * radii.y), new Vector4(phase, flutter, 0f, 0f));
                }
            }
            int row = longitude + 1;
            for (int j = 0; j < latitude; j++)
            {
                for (int i = 0; i < longitude; i++)
                {
                    int a = start + j * row + i;
                    int b = a + row;
                    Triangle(a, a + 1, b);
                    Triangle(a + 1, b + 1, b);
                }
            }
        }

        /// <summary>
        /// 樹冠外圍的葉叢（一片一片的小方片，貼圖是一叢葉子、葉子之間是透明的：材質剪掉透明的地方）：散在樹冠的表面上（半徑的 0.8–1.02 倍），
        /// 大致朝外、各自轉一個角度，讓樹冠的輪廓碎碎的、不是一顆球。法線用樹冠（橢圓球）在那一點的法線：整團的明暗和球一樣柔和。
        /// wind(local) 同 <see cref="AddBlob"/>（local 是相對中心、除以半徑的位置）。minY：葉叢最低的角不能低於這個高度（步道上方的樹）。
        /// </summary>
        public void AddLeafCards(Vector3 center, Vector3 radii, int count, float size, Color color, float phase, float flutter,
            System.Func<Vector3, float> wind, int seed, float minY = float.NegativeInfinity)
        {
            var random = new System.Random(seed);
            for (int i = 0; i < count; i++)
            {
                // 球面上隨機的方向（往上的多一點：樹冠的上半部葉子比較多）
                Vector3 dir;
                do
                {
                    dir = new Vector3((float)random.NextDouble() * 2f - 1f, (float)random.NextDouble() * 2f - 1f, (float)random.NextDouble() * 2f - 1f);
                } while (dir.sqrMagnitude > 1f || dir.sqrMagnitude < 0.01f);
                dir.Normalize();
                dir.y = Mathf.Lerp(dir.y, Mathf.Abs(dir.y), 0.35f);
                dir.Normalize();
                float shell = 0.8f + (float)random.NextDouble() * 0.22f;
                Vector3 local = dir * shell;
                Vector3 p = center + Vector3.Scale(local, radii);
                Vector3 normal = new Vector3(dir.x / radii.x, dir.y / radii.y, dir.z / radii.z).normalized;
                var jitter = new Vector3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f);
                Vector3 facing = (normal + jitter * 1.2f).normalized;
                Vector3 tangent = Vector3.Cross(facing, Mathf.Abs(facing.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                Vector3 bitangent = Vector3.Cross(facing, tangent);
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                Vector3 u = tangent * Mathf.Cos(angle) + bitangent * Mathf.Sin(angle);
                Vector3 v = Vector3.Cross(facing, u);
                float s = size * (0.75f + (float)random.NextDouble() * 0.5f) * 0.5f;
                Color c = color * (0.88f + (float)random.NextDouble() * 0.2f);
                c.a = wind != null ? Mathf.Clamp01(wind(local)) : 0f;
                var data = new Vector4(phase, flutter, 0f, 0f);
                // 步道上方的樹冠：葉叢不能垂到頭的高度（最低的角低於 minY 的那一片不放）
                if (Mathf.Min(Mathf.Min((p - u * s - v * s).y, (p - u * s + v * s).y), Mathf.Min((p + u * s + v * s).y, (p + u * s - v * s).y)) < minY) continue;
                int start = Vertex(p - u * s - v * s, normal, c, new Vector2(0f, 0f), data);
                Vertex(p - u * s + v * s, normal, c, new Vector2(0f, 1f), data);
                Vertex(p + u * s + v * s, normal, c, new Vector2(1f, 1f), data);
                Vertex(p + u * s - v * s, normal, c, new Vector2(1f, 0f), data);
                Triangle(start, start + 1, start + 2);
                Triangle(start, start + 2, start + 3);
            }
        }

        /// <summary>從 a 到 b 的圓柱（樹幹、樹枝）：側面平滑、不動（a 是 0）。capB：上面封起來。</summary>
        public void AddCylinder(Vector3 a, Vector3 b, float radiusA, float radiusB, int sides, Color color, bool capB = false)
        {
            Vector3 axis = b - a;
            float length = axis.magnitude;
            if (length < 1e-5f) return;
            axis /= length;
            Vector3 side = Mathf.Abs(Vector3.Dot(axis, Vector3.up)) > 0.9f ? Vector3.right : Vector3.up;
            Vector3 u = Vector3.Cross(axis, side).normalized;
            Vector3 v = Vector3.Cross(axis, u);
            int start = _vertices.Count;
            float circumference = Mathf.PI * (radiusA + radiusB);
            Color c = color;
            c.a = 0f;
            for (int i = 0; i <= sides; i++)
            {
                float t = (float)i / sides * Mathf.PI * 2f;
                Vector3 dir = u * Mathf.Cos(t) + v * Mathf.Sin(t);
                Vertex(a + dir * radiusA, dir, c, new Vector2((float)i / sides * circumference, 0f), Vector4.zero);
                Vertex(b + dir * radiusB, dir, c, new Vector2((float)i / sides * circumference, length), Vector4.zero);
            }
            for (int i = 0; i < sides; i++)
            {
                int k = start + i * 2;
                Triangle(k, k + 3, k + 1);
                Triangle(k, k + 2, k + 3);
            }
            if (!capB) return;
            int center = Vertex(b, axis, c, Vector2.zero, Vector4.zero);
            int ring = _vertices.Count;
            for (int i = 0; i <= sides; i++)
            {
                float t = (float)i / sides * Mathf.PI * 2f;
                Vertex(b + (u * Mathf.Cos(t) + v * Mathf.Sin(t)) * radiusB, axis, c, Vector2.zero, Vector4.zero);
            }
            // 從軸的方向看，i 增加是順時針（同側面的基底）
            for (int i = 0; i < sides; i++) Triangle(center, ring + i, ring + i + 1);
        }

        /// <summary>
        /// 圓錐（杉、檜的一層樹冠）：底圓在 baseCenter、尖端在 baseCenter + up × height。底面不畫（看不到）。
        /// 會動的比例從底（windBase）到尖（windTop）。
        /// </summary>
        public void AddCone(Vector3 baseCenter, float radius, float height, int sides, Color color, float phase, float flutter, float windBase, float windTop, int seed)
        {
            var random = new System.Random(seed);
            Vector3 tip = baseCenter + Vector3.up * height;
            int start = _vertices.Count;
            float slope = radius / Mathf.Max(height, 1e-3f);
            for (int i = 0; i <= sides; i++)
            {
                float t = (float)(i % sides) / sides * Mathf.PI * 2f;
                float jitter = 1f + ((float)random.NextDouble() - 0.5f) * 0.25f;
                var dir = new Vector3(Mathf.Cos(t), 0f, Mathf.Sin(t));
                var normal = (dir + Vector3.up * slope).normalized;
                Color low = color * 0.78f;
                low.a = Mathf.Clamp01(windBase);
                Color high = color * 1.04f;
                high.a = Mathf.Clamp01(windTop);
                Vertex(baseCenter + dir * radius * jitter + Vector3.down * (0.08f * height * (float)random.NextDouble()), normal, low,
                    new Vector2(t * radius, 0f), new Vector4(phase, flutter, 0f, 0f));
                Vertex(tip, normal, high, new Vector2(t * radius, height), new Vector4(phase, flutter, 0f, 0f));
            }
            // 每一面一個三角形：底圓的這一點 → 尖端 → 底圓的下一點（從外面看是順時針）
            for (int i = 0; i < sides; i++)
            {
                int k = start + i * 2;
                Triangle(k, k + 1, k + 2);
            }
        }

        /// <summary>
        /// 一片草葉（芒草的葉、細長的草）：從 root 往 tip 方向，寬 width（根部）→ 0（尖端），分 segments 段、自然地往外彎。
        /// 兩面都畫（材質不剔除背面）；會動的比例 = (高度比例)²，根部不動。
        /// </summary>
        public void AddBlade(Vector3 root, Vector3 direction, float length, float width, float droop, Color rootColor, Color tipColor, float phase, int segments = 4)
        {
            direction.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, new Vector3(direction.x, 0f, direction.z)).normalized;
            if (side.sqrMagnitude < 1e-6f) side = Vector3.right;
            Vector3 horizontal = new Vector3(direction.x, 0f, direction.z).normalized;
            int start = _vertices.Count;
            for (int s = 0; s <= segments; s++)
            {
                float t = (float)s / segments;
                // 越往上越往外彎下去（拋物線）
                Vector3 p = root + direction * (length * t) + horizontal * (droop * t * t) + Vector3.down * (droop * 0.6f * t * t * t);
                float w = width * (1f - t * 0.92f) * 0.5f;
                Color c = Color.Lerp(rootColor, tipColor, t);
                c.a = t * t;
                Vector3 normal = Vector3.Cross(side, direction + horizontal * (2f * droop * t / Mathf.Max(length, 1e-3f))).normalized;
                Vertex(p - side * w, normal, c, new Vector2(0f, t), new Vector4(phase, 0f, 0f, 0f));
                Vertex(p + side * w, normal, c, new Vector2(1f, t), new Vector4(phase, 0f, 0f, 0f));
            }
            for (int s = 0; s < segments; s++)
            {
                int k = start + s * 2;
                Triangle(k, k + 2, k + 1);
                Triangle(k + 1, k + 2, k + 3);
            }
        }

        /// <summary>
        /// 芒草的穗：細長、往一邊垂的一束（下午的陽光從後面照過來時會發亮）。用幾片很窄的葉片疊成一束（兩面都畫）。
        /// </summary>
        public void AddPlume(Vector3 stemTop, Vector3 lean, float length, float width, Color color, float phase, int strands, int seed)
        {
            var random = new System.Random(seed);
            for (int s = 0; s < strands; s++)
            {
                float a = (float)s / strands * Mathf.PI * 2f + (float)random.NextDouble() * 0.6f;
                Vector3 spread = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.12f;
                Vector3 dir = (lean.normalized + spread + Vector3.down * 0.15f).normalized;
                float len = length * (0.75f + 0.35f * (float)random.NextDouble());
                AddBlade(stemTop, dir, len, width, len * 0.35f, color * 0.92f, color * 1.08f, phase, 3);
            }
            // 穗都在莖的頂端：整束一起動（會動的比例在 AddBlade 裡是 t²，這裡把根部也設成會動）
            int count = strands * 8;
            for (int i = _colors.Count - count; i < _colors.Count; i++)
            {
                Color32 c = _colors[i];
                c.a = (byte)Mathf.Max(c.a, 200);
                _colors[i] = c;
            }
        }

        /// <summary>
        /// 一片地形（高度場）：x 從 xMin 到 xMax、z 從 zMin 到 zMax，每 step 公尺一個點；height(x, z) 是高度，
        /// paint(x, z) 回傳 (顏色, 步道的比例, 頭上樹冠的濃淡)。skip(x, z) 是 true 的格子不畫（被別的網格蓋住）。法線由高度差算。
        /// </summary>
        public void AddTerrain(float xMin, float xMax, float zMin, float zMax, float step, System.Func<float, float, float> height,
            System.Func<float, float, (Color color, float path, float canopy)> paint, System.Func<float, float, bool> skip = null)
        {
            int nx = Mathf.Max(1, Mathf.CeilToInt((xMax - xMin) / step));
            int nz = Mathf.Max(1, Mathf.CeilToInt((zMax - zMin) / step));
            float dx = (xMax - xMin) / nx, dz = (zMax - zMin) / nz;
            int start = _vertices.Count;
            for (int j = 0; j <= nz; j++)
            {
                for (int i = 0; i <= nx; i++)
                {
                    float x = xMin + i * dx, z = zMin + j * dz;
                    float h = height(x, z);
                    float hx = height(x + 0.25f, z) - height(x - 0.25f, z);
                    float hz = height(x, z + 0.25f) - height(x, z - 0.25f);
                    Vector3 normal = new Vector3(-hx / 0.5f, 1f, -hz / 0.5f).normalized;
                    (Color color, float path, float canopy) = paint(x, z);
                    color.a = 0f;
                    Vertex(new Vector3(x, h, z), normal, color, new Vector2(x, z), new Vector4(path, canopy, 0f, 0f));
                }
            }
            int row = nx + 1;
            for (int j = 0; j < nz; j++)
            {
                for (int i = 0; i < nx; i++)
                {
                    float cx = xMin + (i + 0.5f) * dx, cz = zMin + (j + 0.5f) * dz;
                    if (skip != null && skip(cx, cz)) continue;
                    int a = start + j * row + i;
                    int b = a + row;
                    // 從上面看：(i, j) → (i, j+1) → (i+1, j+1) 是順時針
                    Triangle(a, b, b + 1);
                    Triangle(a, b + 1, a + 1);
                }
            }
        }

        /// <summary>方塊（遠景的房子、高架橋、電車）：frame 裡的中心和大小，一種顏色；bottom = false 時不畫底面。uv 以公尺計算（每一面自己的左右、上下）。</summary>
        public void AddBox(Matrix4x4 frame, Vector3 center, Vector3 size, Color color, bool bottom = false, Vector2? uvScale = null, Vector2? uvOffset = null)
        {
            Vector3 h = size / 2f;
            Vector2 scale = uvScale ?? Vector2.one;
            Vector2 offset = uvOffset ?? Vector2.zero;
            Color c = color;
            c.a = 0f;
            // 六個面：法線、右、上（物件座標）
            var faces = new (Vector3 n, Vector3 r, Vector3 u, float w, float hgt)[]
            {
                (Vector3.forward, Vector3.left, Vector3.up, size.x, size.y),
                (Vector3.back, Vector3.right, Vector3.up, size.x, size.y),
                (Vector3.right, Vector3.forward, Vector3.up, size.z, size.y),
                (Vector3.left, Vector3.back, Vector3.up, size.z, size.y),
                (Vector3.up, Vector3.right, Vector3.forward, size.x, size.z),
                (Vector3.down, Vector3.right, Vector3.back, size.x, size.z),
            };
            foreach ((Vector3 n, Vector3 r, Vector3 u, float w, float hgt) in faces)
            {
                if (!bottom && n == Vector3.down) continue;
                Vector3 faceCenter = center + Vector3.Scale(n, h);
                Vector3 rr = r * (w / 2f), uu = u * (hgt / 2f);
                Vector3 normal = frame.MultiplyVector(n).normalized;
                int s = _vertices.Count;
                Vertex(frame.MultiplyPoint3x4(faceCenter - rr - uu), normal, c, offset + Vector2.Scale(new Vector2(0f, 0f), scale), Vector4.zero);
                Vertex(frame.MultiplyPoint3x4(faceCenter - rr + uu), normal, c, offset + Vector2.Scale(new Vector2(0f, hgt), scale), Vector4.zero);
                Vertex(frame.MultiplyPoint3x4(faceCenter + rr + uu), normal, c, offset + Vector2.Scale(new Vector2(w, hgt), scale), Vector4.zero);
                Vertex(frame.MultiplyPoint3x4(faceCenter + rr - uu), normal, c, offset + Vector2.Scale(new Vector2(w, 0f), scale), Vector4.zero);
                Triangle(s, s + 1, s + 2);
                Triangle(s, s + 2, s + 3);
            }
        }

        /// <summary>四邊形（左下、左上、右上、右下，從正面看）：一種顏色、指定 uv。</summary>
        public void AddQuad(Vector3 bottomLeft, Vector3 topLeft, Vector3 topRight, Vector3 bottomRight, Color color, Rect uv, float windWeight = 0f, float phase = 0f)
        {
            Vector3 normal = Vector3.Cross(topLeft - bottomLeft, bottomRight - bottomLeft).normalized;
            Color c = color;
            c.a = windWeight;
            int s = _vertices.Count;
            Vertex(bottomLeft, normal, c, new Vector2(uv.xMin, uv.yMin), new Vector4(phase, 0f, 0f, 0f));
            Vertex(topLeft, normal, c, new Vector2(uv.xMin, uv.yMax), new Vector4(phase, 0f, 0f, 0f));
            Vertex(topRight, normal, c, new Vector2(uv.xMax, uv.yMax), new Vector4(phase, 0f, 0f, 0f));
            Vertex(bottomRight, normal, c, new Vector2(uv.xMax, uv.yMin), new Vector4(phase, 0f, 0f, 0f));
            Triangle(s, s + 1, s + 2);
            Triangle(s, s + 2, s + 3);
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name };
            if (_vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetColors(_colors);
            mesh.SetUVs(0, _uv0);
            mesh.SetUVs(1, _uv1);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateBounds();
            // 風會把頂點推出原本的範圍一點點（最多十幾公分）：邊界放大，不會被提早剔除
            Bounds b = mesh.bounds;
            b.Expand(0.6f);
            mesh.bounds = b;
            return mesh;
        }
    }

    /// <summary>依材質和區塊分組的 <see cref="HillTrailNatureMesh"/>（同 <see cref="HomeStreetBatches"/>）。</summary>
    public sealed class HillTrailNatureBatches
    {
        readonly Dictionary<(Material material, int x, int z), HillTrailNatureMesh> _builders = new Dictionary<(Material, int, int), HillTrailNatureMesh>();
        readonly List<(Material material, int x, int z)> _order = new List<(Material, int, int)>();
        readonly float _chunkSize;

        public HillTrailNatureBatches(float chunkSize)
        {
            _chunkSize = chunkSize;
        }

        public HillTrailNatureMesh Get(Material material, Vector3 at)
        {
            var key = (material, Mathf.FloorToInt(at.x / _chunkSize), Mathf.FloorToInt(at.z / _chunkSize));
            if (!_builders.TryGetValue(key, out HillTrailNatureMesh builder))
            {
                builder = new HillTrailNatureMesh();
                _builders.Add(key, builder);
                _order.Add(key);
            }
            return builder;
        }

        /// <summary>把每個合併網格變成一個物件（放在 parent 底下）。產生的網格加進 generated，地點刪掉時一起刪。</summary>
        public void Flush(Transform parent, System.Func<Material, bool> castShadows, List<Object> generated)
        {
            foreach (var key in _order)
            {
                HillTrailNatureMesh builder = _builders[key];
                if (builder.VertexCount == 0) continue;
                string name = $"{key.material.name} ({key.x},{key.z})";
                Mesh mesh = builder.Build(name);
                generated?.Add(mesh);
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = key.material;
                renderer.shadowCastingMode = castShadows(key.material) ? ShadowCastingMode.On : ShadowCastingMode.Off;
                // 風在頂點著色器裡：每幀都要畫移動向量（物件本身不動也畫）
                renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
            }
            _builders.Clear();
            _order.Clear();
        }
    }
}
