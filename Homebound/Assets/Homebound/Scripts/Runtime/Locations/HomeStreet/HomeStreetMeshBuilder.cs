using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 把很多個零件合併成一個網格（和 <see cref="WindowScenery"/> 一樣的做法）：住宅、圍牆、電線桿這類大量重複、
    /// 不會動的東西，同一種材質合併成一個網格，物件和 draw call 都很少。
    /// <para>
    /// UV 以公尺計算，而且以世界座標為準（u、v = 點投影到這個面的左右、上下方向），貼圖一張的實際大小由材質的 tiling 決定，
    /// 所以相鄰的牆、地面的貼圖會接起來（磚牆的磚縫從地面開始算）。需要指定貼圖範圍的面（窗戶、招牌）用 <see cref="AddQuad"/>。
    /// </para>
    /// 面的頂點順序：從外面看是順時針（Unity 的正面）。
    /// </summary>
    public sealed class HomeStreetMeshBuilder
    {
        readonly List<Vector3> _vertices = new List<Vector3>();
        readonly List<Vector3> _normals = new List<Vector3>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<int> _triangles = new List<int>();

        public int VertexCount => _vertices.Count;
        public int TriangleCount => _triangles.Count / 3;

        // ---- 平面 ----

        /// <summary>凸多邊形（從外面看順時針，至少 3 點）。UV 以世界座標投影到這個面上（公尺）。</summary>
        public void AddPolygon(IReadOnlyList<Vector3> p)
        {
            if (p.Count < 3) return;
            // Newell 法：把每條邊的外積加起來，有重複的點（例如四邊形退化成三角形）也算得出法線
            Vector3 normal = Vector3.zero;
            for (int k = 0; k < p.Count; k++) normal += Vector3.Cross(p[k], p[(k + 1) % p.Count]);
            if (normal.sqrMagnitude < 1e-12f) return;
            normal.Normalize();
            FaceAxes(normal, out Vector3 right, out Vector3 up);
            int start = _vertices.Count;
            for (int i = 0; i < p.Count; i++)
            {
                _vertices.Add(p[i]);
                _normals.Add(normal);
                _uv.Add(new Vector2(Vector3.Dot(p[i], right), Vector3.Dot(p[i], up)));
            }
            for (int i = 1; i < p.Count - 1; i++)
            {
                _triangles.Add(start);
                _triangles.Add(start + i);
                _triangles.Add(start + i + 1);
            }
        }

        readonly Vector3[] _quad = new Vector3[4];

        public void AddPolygon(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            _quad[0] = a;
            _quad[1] = b;
            _quad[2] = c;
            _quad[3] = d;
            AddPolygon(_quad);
        }

        public void AddTriangle(Vector3 a, Vector3 b, Vector3 c)
        {
            AddPolygon(new[] { a, b, c });
        }

        /// <summary>
        /// 四邊形，指定貼圖範圍：左下、左上、右上、右下（從正面看）。uv 是貼圖上的範圍（0–1），
        /// 給窗戶、招牌、販賣機的面板這類「一張貼圖對一個面」的東西用（材質的 tiling 要是 1）。
        /// </summary>
        public void AddQuad(Vector3 bottomLeft, Vector3 topLeft, Vector3 topRight, Vector3 bottomRight, Rect uv)
        {
            Vector3 normal = Vector3.Cross(topLeft - bottomLeft, topRight - bottomLeft).normalized;
            int i = _vertices.Count;
            _vertices.Add(bottomLeft);
            _vertices.Add(topLeft);
            _vertices.Add(topRight);
            _vertices.Add(bottomRight);
            for (int k = 0; k < 4; k++) _normals.Add(normal);
            _uv.Add(new Vector2(uv.xMin, uv.yMin));
            _uv.Add(new Vector2(uv.xMin, uv.yMax));
            _uv.Add(new Vector2(uv.xMax, uv.yMax));
            _uv.Add(new Vector2(uv.xMax, uv.yMin));
            _triangles.Add(i);
            _triangles.Add(i + 1);
            _triangles.Add(i + 2);
            _triangles.Add(i);
            _triangles.Add(i + 2);
            _triangles.Add(i + 3);
        }

        /// <summary>
        /// 貼在某個框架（frame）的面上的長方形（例如牆上的窗戶）：中心、寬高在框架的座標裡，面朝框架的 +Z。
        /// </summary>
        public void AddFacingQuad(Matrix4x4 frame, Vector3 center, float width, float height, Rect uv)
        {
            float w = width / 2f;
            float h = height / 2f;
            // 面朝 +Z：從 +Z 看過去，右手邊是 -X
            Vector3 bl = frame.MultiplyPoint3x4(center + new Vector3(w, -h, 0f));
            Vector3 tl = frame.MultiplyPoint3x4(center + new Vector3(w, h, 0f));
            Vector3 tr = frame.MultiplyPoint3x4(center + new Vector3(-w, h, 0f));
            Vector3 br = frame.MultiplyPoint3x4(center + new Vector3(-w, -h, 0f));
            AddQuad(bl, tl, tr, br, uv);
        }

        /// <summary>這個面的「右」和「上」（從外面看）：垂直的面上方是世界的上方；水平的面用 +Z 當上方；斜面用往上坡的方向。</summary>
        static void FaceAxes(Vector3 normal, out Vector3 right, out Vector3 up)
        {
            up = Vector3.up - normal * Vector3.Dot(Vector3.up, normal);
            if (up.sqrMagnitude < 1e-6f) up = Vector3.forward;
            up.Normalize();
            right = Vector3.Cross(up, -normal).normalized;
        }

        // ---- 方塊、六面體 ----

        /// <summary>方塊：frame 裡的中心和大小（frame 只能旋轉、平移，不能鏡射）。bottom = false 時省略底面（放在地上的東西）。</summary>
        public void AddBox(Matrix4x4 frame, Vector3 center, Vector3 size, bool bottom = true)
        {
            Vector3 h = size / 2f;
            var c = new Vector3[8];
            c[0] = frame.MultiplyPoint3x4(center + new Vector3(-h.x, -h.y, -h.z));
            c[1] = frame.MultiplyPoint3x4(center + new Vector3(h.x, -h.y, -h.z));
            c[2] = frame.MultiplyPoint3x4(center + new Vector3(h.x, -h.y, h.z));
            c[3] = frame.MultiplyPoint3x4(center + new Vector3(-h.x, -h.y, h.z));
            c[4] = frame.MultiplyPoint3x4(center + new Vector3(-h.x, h.y, -h.z));
            c[5] = frame.MultiplyPoint3x4(center + new Vector3(h.x, h.y, -h.z));
            c[6] = frame.MultiplyPoint3x4(center + new Vector3(h.x, h.y, h.z));
            c[7] = frame.MultiplyPoint3x4(center + new Vector3(-h.x, h.y, h.z));
            AddHexahedron(c, bottom);
        }

        /// <summary>世界座標的方塊（沒有旋轉）。</summary>
        public void AddBox(Vector3 center, Vector3 size, bool bottom = true)
        {
            AddBox(Matrix4x4.identity, center, size, bottom);
        }

        /// <summary>從 xMin 到 xMax、yMin 到 yMax、zMin 到 zMax 的方塊（世界座標）。</summary>
        public void AddBoxMinMax(float xMin, float xMax, float yMin, float yMax, float zMin, float zMax, bool bottom = true)
        {
            AddBox(new Vector3((xMin + xMax) / 2f, (yMin + yMax) / 2f, (zMin + zMax) / 2f), new Vector3(xMax - xMin, yMax - yMin, zMax - zMin), bottom);
        }

        /// <summary>
        /// 六面體（可以是斜的，例如車頂、屋頂板）：c[0..3] 是底面（-X-Z、+X-Z、+X+Z、-X+Z），c[4..7] 是對應的頂面。
        /// </summary>
        public void AddHexahedron(Vector3[] c, bool bottom = true)
        {
            AddPolygon(c[4], c[7], c[6], c[5]);          // 上
            if (bottom) AddPolygon(c[0], c[1], c[2], c[3]); // 下
            AddPolygon(c[0], c[4], c[5], c[1]);          // -Z
            AddPolygon(c[2], c[6], c[7], c[3]);          // +Z
            AddPolygon(c[3], c[7], c[4], c[0]);          // -X
            AddPolygon(c[1], c[5], c[6], c[2]);          // +X
        }

        /// <summary>
        /// 三角柱（山牆、屋頂下的三角形牆）：frame 裡底邊在 y = 0、寬 width（x 方向）、高 height（頂點在中間）、厚 depth（z 方向）。
        /// </summary>
        public void AddGable(Matrix4x4 frame, Vector3 baseCenter, float width, float height, float depth)
        {
            float w = width / 2f;
            float d = depth / 2f;
            Vector3 P(float x, float y, float z) => frame.MultiplyPoint3x4(baseCenter + new Vector3(x, y, z));
            Vector3 a0 = P(-w, 0f, -d), b0 = P(w, 0f, -d), t0 = P(0f, height, -d);
            Vector3 a1 = P(-w, 0f, d), b1 = P(w, 0f, d), t1 = P(0f, height, d);
            AddTriangle(a0, t0, b0);              // -Z
            AddTriangle(b1, t1, a1);              // +Z
            AddPolygon(a1, t1, t0, a0);           // 左斜面
            AddPolygon(b0, t0, t1, b1);           // 右斜面
        }

        // ---- 圓柱、球、圓環、電線 ----

        /// <summary>從 a 到 b 的圓柱（兩端半徑可以不同，例如往上變細的電線桿），側面是平滑的。</summary>
        public void AddCylinder(Vector3 a, Vector3 b, float radiusA, float radiusB, int sides, bool capA = false, bool capB = true)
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
            for (int i = 0; i <= sides; i++)
            {
                float t = (float)i / sides * Mathf.PI * 2f;
                Vector3 dir = u * Mathf.Cos(t) + v * Mathf.Sin(t);
                _vertices.Add(a + dir * radiusA);
                _normals.Add(dir);
                _uv.Add(new Vector2((float)i / sides * circumference, 0f));
                _vertices.Add(b + dir * radiusB);
                _normals.Add(dir);
                _uv.Add(new Vector2((float)i / sides * circumference, length));
            }
            for (int i = 0; i < sides; i++)
            {
                int k = start + i * 2;
                // 從外面看：a 端在下、b 端在上，i 往 i+1 是往左；三角形要從外面看是順時針
                _triangles.Add(k);
                _triangles.Add(k + 3);
                _triangles.Add(k + 1);
                _triangles.Add(k);
                _triangles.Add(k + 2);
                _triangles.Add(k + 3);
            }
            if (capB) AddDisc(b, axis, radiusB, sides);
            if (capA) AddDisc(a, -axis, radiusA, sides);
        }

        /// <summary>圓盤（法線方向 normal）：UV 把圓對到貼圖的 0–1 正方形（人孔蓋、反射鏡）。</summary>
        public void AddDisc(Vector3 center, Vector3 normal, float radius, int sides)
        {
            normal.Normalize();
            Vector3 side = Mathf.Abs(Vector3.Dot(normal, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up;
            Vector3 u = Vector3.Cross(side, normal).normalized;
            Vector3 v = Vector3.Cross(normal, u);
            int start = _vertices.Count;
            _vertices.Add(center);
            _normals.Add(normal);
            _uv.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= sides; i++)
            {
                float t = (float)i / sides * Mathf.PI * 2f;
                float cos = Mathf.Cos(t);
                float sin = Mathf.Sin(t);
                _vertices.Add(center + (u * cos + v * sin) * radius);
                _normals.Add(normal);
                _uv.Add(new Vector2(0.5f + cos * 0.5f, 0.5f + sin * 0.5f));
            }
            for (int i = 0; i < sides; i++)
            {
                // 點的順序從法線那一側看是順時針，所以中心、第 i 點、第 i+1 點也是順時針
                _triangles.Add(start);
                _triangles.Add(start + 1 + i);
                _triangles.Add(start + 2 + i);
            }
        }

        /// <summary>球（可以是橢圓球，radii 是三個方向的半徑），平滑的低面數；樹叢、灌木用。</summary>
        public void AddSphere(Vector3 center, Vector3 radii, int longitude = 10, int latitude = 6)
        {
            int start = _vertices.Count;
            for (int j = 0; j <= latitude; j++)
            {
                float phi = Mathf.PI * j / latitude; // 0 = 頂、π = 底
                for (int i = 0; i <= longitude; i++)
                {
                    float theta = Mathf.PI * 2f * i / longitude;
                    var unit = new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(theta));
                    _vertices.Add(center + Vector3.Scale(unit, radii));
                    _normals.Add(new Vector3(unit.x / radii.x, unit.y / radii.y, unit.z / radii.z).normalized);
                    _uv.Add(new Vector2(theta * Mathf.Max(radii.x, radii.z), phi * radii.y));
                }
            }
            int row = longitude + 1;
            for (int j = 0; j < latitude; j++)
            {
                for (int i = 0; i < longitude; i++)
                {
                    int a = start + j * row + i;
                    int b = a + row;
                    _triangles.Add(a);
                    _triangles.Add(a + 1);
                    _triangles.Add(b);
                    _triangles.Add(a + 1);
                    _triangles.Add(b + 1);
                    _triangles.Add(b);
                }
            }
        }

        /// <summary>
        /// 凹凸不平的球（樹叢、灌木）：半徑隨方向起伏 ±bumpiness（只看方向，所以接縫的頂點起伏一樣，不會裂開）。
        /// 法線用起伏後的位置相對中心的方向（近似），葉叢的輪廓不會是完美的圓。
        /// </summary>
        public void AddBlob(Vector3 center, Vector3 radii, float bumpiness, int seed, int longitude = 12, int latitude = 8)
        {
            var random = new System.Random(seed);
            var k = new Vector3[3];
            var phase = new float[3];
            for (int i = 0; i < 3; i++)
            {
                k[i] = new Vector3((float)random.NextDouble() * 2f - 1f, (float)random.NextDouble() * 2f - 1f, (float)random.NextDouble() * 2f - 1f).normalized * (3f + i * 2.2f);
                phase[i] = (float)random.NextDouble() * 6.283f;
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
                    for (int o = 0; o < 3; o++) n += Mathf.Sin(Vector3.Dot(unit, k[o]) + phase[o]) / (o + 1);
                    float scale = 1f + bumpiness * n / 1.83f;
                    Vector3 offset = Vector3.Scale(unit, radii) * scale;
                    _vertices.Add(center + offset);
                    _normals.Add(new Vector3(offset.x / radii.x, offset.y / radii.y, offset.z / radii.z).normalized);
                    _uv.Add(new Vector2(theta * Mathf.Max(radii.x, radii.z), phi * radii.y));
                }
            }
            int row = longitude + 1;
            for (int j = 0; j < latitude; j++)
            {
                for (int i = 0; i < longitude; i++)
                {
                    int a = start + j * row + i;
                    int b = a + row;
                    _triangles.Add(a);
                    _triangles.Add(a + 1);
                    _triangles.Add(b);
                    _triangles.Add(a + 1);
                    _triangles.Add(b + 1);
                    _triangles.Add(b);
                }
            }
        }

        /// <summary>圓環（自行車輪胎）：frame 裡的中心，圓環躺在 frame 的 YZ 平面（輪軸是 frame 的 X）。</summary>
        public void AddTorus(Matrix4x4 frame, Vector3 center, float radius, float tube, int segments = 20, int tubeSegments = 6)
        {
            int start = _vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                float a = (float)i / segments * Mathf.PI * 2f;
                var ring = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a));
                for (int j = 0; j <= tubeSegments; j++)
                {
                    float b = (float)j / tubeSegments * Mathf.PI * 2f;
                    Vector3 n = ring * Mathf.Cos(b) + Vector3.right * Mathf.Sin(b);
                    _vertices.Add(frame.MultiplyPoint3x4(center + ring * radius + n * tube));
                    _normals.Add(frame.MultiplyVector(n).normalized);
                    _uv.Add(new Vector2(a * radius, b * tube));
                }
            }
            int row = tubeSegments + 1;
            for (int i = 0; i < segments; i++)
            {
                for (int j = 0; j < tubeSegments; j++)
                {
                    int a = start + i * row + j;
                    int b = a + row;
                    _triangles.Add(a);
                    _triangles.Add(b);
                    _triangles.Add(a + 1);
                    _triangles.Add(b);
                    _triangles.Add(b + 1);
                    _triangles.Add(a + 1);
                }
            }
        }

        /// <summary>
        /// 一條架空的電線：從 a 到 b，中間往下垂 sag 公尺（拋物線近似懸鏈線），用細圓柱一段段接起來。
        /// </summary>
        public void AddWire(Vector3 a, Vector3 b, float sag, float radius, int segments = 10, int sides = 4)
        {
            Vector3 previous = a;
            for (int i = 1; i <= segments; i++)
            {
                float t = (float)i / segments;
                Vector3 p = Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4f * t * (1f - t));
                AddCylinder(previous, p, radius, radius, sides, false, false);
                previous = p;
            }
        }

        // ---- 曲面（車身、輪胎）：點陣＋平滑法線，每一格可以分給不同的材質 ----

        /// <summary>
        /// 把曲面 <paramref name="surface"/> 裡 include(row, col) 為 true 的格子加進來（null = 全部）。
        /// 法線用曲面整張一起算好的（見 <see cref="HomeStreetSurface.ComputeNormals"/>），所以分給不同材質的格子之間明暗是連續的；
        /// 同一個網格裡相鄰的格子共用頂點。uv 是所有頂點共用的貼圖座標（例如調色盤的一格）。
        /// 每一格的兩個三角形依法線決定繞行方向（從法線那一側看是順時針），面積是零的格子略過。
        /// </summary>
        public void AddSurface(HomeStreetSurface surface, Vector2 uv, System.Func<int, int, bool> include = null)
        {
            int rows = surface.Rows, cols = surface.Cols;
            var map = new int[rows * cols];
            for (int i = 0; i < map.Length; i++) map[i] = -1;
            int Vertex(int r, int c)
            {
                int k = r * cols + c;
                if (map[k] >= 0) return map[k];
                map[k] = _vertices.Count;
                _vertices.Add(surface.Positions[k]);
                _normals.Add(surface.Normals[k]);
                _uv.Add(uv);
                return map[k];
            }

            int rowCells = surface.WrapRows ? rows : rows - 1;
            int colCells = surface.WrapCols ? cols : cols - 1;
            for (int r = 0; r < rowCells; r++)
            {
                int r1 = (r + 1) % rows;
                for (int c = 0; c < colCells; c++)
                {
                    if (include != null && !include(r, c)) continue;
                    int c1 = (c + 1) % cols;
                    Vector3 p00 = surface[r, c], p10 = surface[r1, c], p11 = surface[r1, c1], p01 = surface[r, c1];
                    Vector3 face = Vector3.Cross(p10 - p00, p11 - p00) + Vector3.Cross(p11 - p00, p01 - p00);
                    if (face.sqrMagnitude < 1e-14f) continue;
                    Vector3 n = surface.Normal(r, c) + surface.Normal(r1, c) + surface.Normal(r1, c1) + surface.Normal(r, c1);
                    int a = Vertex(r, c), b = Vertex(r1, c), d = Vertex(r1, c1), e = Vertex(r, c1);
                    if (Vector3.Dot(face, n) >= 0f)
                    {
                        _triangles.Add(a); _triangles.Add(b); _triangles.Add(d);
                        _triangles.Add(a); _triangles.Add(d); _triangles.Add(e);
                    }
                    else
                    {
                        _triangles.Add(a); _triangles.Add(d); _triangles.Add(b);
                        _triangles.Add(a); _triangles.Add(e); _triangles.Add(d);
                    }
                }
            }
        }

        /// <summary>
        /// 平面的扇形（車頭、車尾的端面）：points 是一圈在同一個平面上的凸多邊形的點（順序不拘），normal 是朝外的方向。
        /// 從中心點連到每一條邊；uv 是所有頂點共用的貼圖座標。
        /// </summary>
        public void AddFan(IReadOnlyList<Vector3> points, Vector3 normal, Vector2 uv)
        {
            if (points.Count < 3) return;
            normal.Normalize();
            Vector3 center = Vector3.zero;
            foreach (Vector3 p in points) center += p;
            center /= points.Count;
            int start = _vertices.Count;
            _vertices.Add(center);
            _normals.Add(normal);
            _uv.Add(uv);
            foreach (Vector3 p in points)
            {
                _vertices.Add(p);
                _normals.Add(normal);
                _uv.Add(uv);
            }
            for (int i = 0; i < points.Count; i++)
            {
                int a = start + 1 + i, b = start + 1 + (i + 1) % points.Count;
                Vector3 face = Vector3.Cross(_vertices[a] - center, _vertices[b] - center);
                if (face.sqrMagnitude < 1e-14f) continue;
                // 從法線那一側看是順時針
                if (Vector3.Dot(face, normal) >= 0f)
                {
                    _triangles.Add(start); _triangles.Add(a); _triangles.Add(b);
                }
                else
                {
                    _triangles.Add(start); _triangles.Add(b); _triangles.Add(a);
                }
            }
        }

        /// <summary>
        /// 方塊，所有頂點用同一個貼圖座標（調色盤的一格）：frame 裡的中心和大小。和 <see cref="AddBox(Matrix4x4, Vector3, Vector3, bool)"/> 一樣，
        /// 只是貼圖座標固定。
        /// </summary>
        public void AddBoxUv(Matrix4x4 frame, Vector3 center, Vector3 size, Vector2 uv, bool bottom = true)
        {
            int start = _uv.Count;
            AddBox(frame, center, size, bottom);
            for (int i = start; i < _uv.Count; i++) _uv[i] = uv;
        }

        /// <summary>把從 start 開始加的頂點的貼圖座標都設成 uv（給調色盤材質用）。</summary>
        public void SetUvFrom(int start, Vector2 uv)
        {
            for (int i = start; i < _uv.Count; i++) _uv[i] = uv;
        }

        // ---- 輸出 ----

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name };
            if (_vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetUVs(0, _uv);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    /// <summary>
    /// 依材質（和所在的區塊）分組的合併網格：同一個區塊、同一種材質的零件合併成一個網格。
    /// 區塊（預設 64 公尺見方：整條街大約 2 × 2 塊，加上遠景）讓背後的東西還能被視錐剔除，陰影貼圖也只畫附近的區塊。
    /// </summary>
    public sealed class HomeStreetBatches
    {
        readonly Dictionary<(Material material, int x, int z), HomeStreetMeshBuilder> _builders =
            new Dictionary<(Material, int, int), HomeStreetMeshBuilder>();
        readonly List<(Material material, int x, int z)> _order = new List<(Material, int, int)>();
        readonly float _chunkSize;

        public HomeStreetBatches(float chunkSize = 64f)
        {
            _chunkSize = chunkSize;
        }

        /// <summary>這種材質、位置 at 所在的區塊的合併網格。</summary>
        public HomeStreetMeshBuilder Get(Material material, Vector3 at)
        {
            var key = (material, Mathf.FloorToInt(at.x / _chunkSize), Mathf.FloorToInt(at.z / _chunkSize));
            if (!_builders.TryGetValue(key, out HomeStreetMeshBuilder builder))
            {
                builder = new HomeStreetMeshBuilder();
                _builders.Add(key, builder);
                _order.Add(key);
            }
            return builder;
        }

        /// <summary>
        /// 把每個合併網格變成一個物件（放在 parent 底下）。castShadows 決定這種材質要不要投影
        /// （發光的窗戶、路面標線、電線不投影）。產生的網格加進 generated，地點刪掉時一起刪。
        /// </summary>
        public void Flush(Transform parent, System.Func<Material, bool> castShadows, List<Object> generated)
        {
            foreach (var key in _order)
            {
                HomeStreetMeshBuilder builder = _builders[key];
                if (builder.VertexCount == 0) continue;
                string name = $"{key.material.name} ({key.x},{key.z})";
                Mesh mesh = builder.Build(name);
                generated?.Add(mesh);
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.isStatic = true;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = key.material;
                renderer.shadowCastingMode = castShadows(key.material) ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            _builders.Clear();
            _order.Clear();
        }
    }
}
