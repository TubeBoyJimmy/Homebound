using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 電玩場所的網格工具：把很多個方塊、圓柱（可以兩端不同粗細）、橢球、圓角的「抱枕」、圓頂（按鈕）、圓環、四邊形合併成一個網格。
    /// 寫法照 <see cref="ApartmentMeshBuilder"/>（零件可以旋轉但不縮放，尺寸直接給公尺；UV 用世界座標的公尺），
    /// 多了圓的東西（獎品、按鈕、爪子）：那些一律用「平的 UV」（整個零件取調色盤上同一點的顏色）。
    /// </summary>
    public sealed class ArcadeMeshBuilder
    {
        readonly List<Vector3> _vertices = new List<Vector3>();
        readonly List<Vector3> _normals = new List<Vector3>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<int> _triangles = new List<int>();

        public int VertexCount => _vertices.Count;
        public int TriangleCount => _triangles.Count / 3;

        static readonly (Vector3 normal, Vector3 up)[] Faces =
        {
            (Vector3.right, Vector3.up), (Vector3.left, Vector3.up), (Vector3.forward, Vector3.up), (Vector3.back, Vector3.up),
            (Vector3.up, Vector3.forward), (Vector3.down, Vector3.forward),
        };

        /// <summary>方塊：中心、旋轉、大小（公尺）。flatUv 有值時整個方塊取同一點的顏色（調色盤）。</summary>
        public void AddBox(Vector3 center, Quaternion rotation, Vector3 size, float uvScale = 1f, Vector2? flatUv = null)
        {
            Vector3 half = size / 2f;
            foreach ((Vector3 normal, Vector3 up) in Faces)
            {
                Vector3 right = Vector3.Cross(up, -normal);
                Vector3 faceCenter = Vector3.Scale(normal, half);
                Vector3 r = right * Mathf.Abs(Vector3.Dot(half, right));
                Vector3 u = up * Mathf.Abs(Vector3.Dot(half, up));
                Vector3 worldRight = rotation * right;
                Vector3 worldUp = rotation * up;
                int start = _vertices.Count;
                Corner(center + rotation * (faceCenter - r - u), rotation * normal, worldRight, worldUp, uvScale, flatUv);
                Corner(center + rotation * (faceCenter + r - u), rotation * normal, worldRight, worldUp, uvScale, flatUv);
                Corner(center + rotation * (faceCenter + r + u), rotation * normal, worldRight, worldUp, uvScale, flatUv);
                Corner(center + rotation * (faceCenter - r + u), rotation * normal, worldRight, worldUp, uvScale, flatUv);
                Quad(start);
            }
        }

        /// <summary>方塊（不旋轉）：x、y、z 的最小到最大。</summary>
        public void AddBoxMinMax(float x0, float x1, float y0, float y1, float z0, float z1, Vector2? flatUv = null)
        {
            AddBox(new Vector3((x0 + x1) / 2f, (y0 + y1) / 2f, (z0 + z1) / 2f), Quaternion.identity,
                new Vector3(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0), Mathf.Abs(z1 - z0)), 1f, flatUv);
        }

        void Corner(Vector3 p, Vector3 normal, Vector3 right, Vector3 up, float uvScale, Vector2? flatUv)
        {
            _vertices.Add(p);
            _normals.Add(normal);
            _uv.Add(flatUv ?? new Vector2(Vector3.Dot(p, right), Vector3.Dot(p, up)) * uvScale);
        }

        /// <summary>左下、右下、右上、左上四個角組成兩個三角形（Unity 以順時針為正面）。</summary>
        void Quad(int i)
        {
            _triangles.Add(i);
            _triangles.Add(i + 3);
            _triangles.Add(i + 2);
            _triangles.Add(i);
            _triangles.Add(i + 2);
            _triangles.Add(i + 1);
        }

        /// <summary>一片四邊形，正面朝 normal，整張 UV 是 uvRect（貼圖剛好貼滿：招牌、螢幕、海報）。up 是貼圖的上方（預設 +Y）。</summary>
        public void AddQuad(Vector3 center, Vector3 normal, Vector2 size, Rect uvRect, Vector3? up = null)
        {
            Vector3 n = normal.normalized;
            Vector3 v = up ?? Vector3.up;
            Vector3 right = Vector3.Cross(v, -n).normalized;
            Vector3 trueUp = Vector3.Cross(-n, right).normalized;
            Vector3 r = right * (size.x / 2f);
            Vector3 u = trueUp * (size.y / 2f);
            int start = _vertices.Count;
            _vertices.Add(center - r - u);
            _vertices.Add(center + r - u);
            _vertices.Add(center + r + u);
            _vertices.Add(center - r + u);
            for (int k = 0; k < 4; k++) _normals.Add(n);
            _uv.Add(new Vector2(uvRect.xMin, uvRect.yMin));
            _uv.Add(new Vector2(uvRect.xMax, uvRect.yMin));
            _uv.Add(new Vector2(uvRect.xMax, uvRect.yMax));
            _uv.Add(new Vector2(uvRect.xMin, uvRect.yMax));
            Quad(start);
        }

        /// <summary>
        /// 從 a 到 b 的圓柱（兩端的半徑可以不同：圓錐台）。側面的 UV：u 是圓周的弧長、v 是沿著軸的長度（公尺）；flatUv 有值時整個取同一點。
        /// </summary>
        public void AddCylinder(Vector3 a, Vector3 b, float radiusA, float radiusB, int segments = 16, bool capA = true, bool capB = true, Vector2? flatUv = null)
        {
            Vector3 axis = b - a;
            float length = axis.magnitude;
            if (length < 1e-6f) return;
            Vector3 dir = axis / length;
            Quaternion rotation = Quaternion.FromToRotation(Vector3.up, dir);
            // 側面的法線：圓錐台要往軸的方向傾一點
            float slope = (radiusA - radiusB) / length;
            int side = _vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                float angle = (float)i / segments * Mathf.PI * 2f;
                Vector3 radial = rotation * new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 normal = (radial + dir * slope).normalized;
                _vertices.Add(a + radial * radiusA);
                _normals.Add(normal);
                _uv.Add(flatUv ?? new Vector2(angle * radiusA, 0f));
                _vertices.Add(b + radial * radiusB);
                _normals.Add(normal);
                _uv.Add(flatUv ?? new Vector2(angle * radiusB, length));
            }
            for (int i = 0; i < segments; i++)
            {
                int b0 = side + i * 2, t0 = b0 + 1, b1 = b0 + 2, t1 = b0 + 3;
                _triangles.Add(b0);
                _triangles.Add(t0);
                _triangles.Add(t1);
                _triangles.Add(b0);
                _triangles.Add(t1);
                _triangles.Add(b1);
            }
            if (capB && radiusB > 1e-5f) Cap(b, dir, rotation, radiusB, segments, flatUv, top: true);
            if (capA && radiusA > 1e-5f) Cap(a, -dir, rotation, radiusA, segments, flatUv, top: false);
        }

        void Cap(Vector3 center, Vector3 normal, Quaternion rotation, float radius, int segments, Vector2? flatUv, bool top)
        {
            int c = _vertices.Count;
            _vertices.Add(center);
            _normals.Add(normal);
            _uv.Add(flatUv ?? new Vector2(center.x, center.z));
            for (int i = 0; i <= segments; i++)
            {
                float angle = (float)i / segments * Mathf.PI * 2f;
                Vector3 p = center + rotation * new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                _vertices.Add(p);
                _normals.Add(normal);
                _uv.Add(flatUv ?? new Vector2(p.x, p.z));
            }
            for (int i = 0; i < segments; i++)
            {
                int p0 = c + 1 + i, p1 = p0 + 1;
                _triangles.Add(c);
                if (top)
                {
                    _triangles.Add(p1);
                    _triangles.Add(p0);
                }
                else
                {
                    _triangles.Add(p0);
                    _triangles.Add(p1);
                }
            }
        }

        /// <summary>
        /// 「超橢球」：exponent = 2 是橢球（圓球），越大越接近圓角方塊（抱枕、方塊形的獎品用 3–5）。radii 是三個軸的半徑（旋轉之前）。
        /// </summary>
        public void AddRoundedBlob(Vector3 center, Quaternion rotation, Vector3 radii, float exponent, int longitude, int latitude, Vector2? flatUv = null)
        {
            float e = 2f / Mathf.Max(2f, exponent);
            int start = _vertices.Count;
            for (int j = 0; j <= latitude; j++)
            {
                float v = (float)j / latitude;
                float phi = Mathf.Lerp(-Mathf.PI / 2f, Mathf.PI / 2f, v);
                float cp = Mathf.Cos(phi), sp = Mathf.Sin(phi);
                for (int i = 0; i <= longitude; i++)
                {
                    float theta = (float)i / longitude * Mathf.PI * 2f;
                    float ct = Mathf.Cos(theta), st = Mathf.Sin(theta);
                    // 超橢球的參數式：x = cos^e(φ) cos^e(θ)…（符號另外處理）
                    float x = SignedPow(cp, e) * SignedPow(ct, e);
                    float y = SignedPow(sp, e);
                    float z = SignedPow(cp, e) * SignedPow(st, e);
                    Vector3 local = new Vector3(x * radii.x, y * radii.y, z * radii.z);
                    // 法線：隱函數 |x/a|^n + |y/b|^n + |z/c|^n = 1 的梯度
                    float n = Mathf.Max(2f, exponent);
                    Vector3 grad = new Vector3(
                        SignedPow(x, n - 1f) / Mathf.Max(radii.x, 1e-5f),
                        SignedPow(y, n - 1f) / Mathf.Max(radii.y, 1e-5f),
                        SignedPow(z, n - 1f) / Mathf.Max(radii.z, 1e-5f));
                    if (grad.sqrMagnitude < 1e-10f) grad = local.sqrMagnitude > 1e-10f ? local : Vector3.up;
                    _vertices.Add(center + rotation * local);
                    _normals.Add((rotation * grad).normalized);
                    _uv.Add(flatUv ?? new Vector2((float)i / longitude, v));
                }
            }
            int row = longitude + 1;
            for (int j = 0; j < latitude; j++)
            {
                for (int i = 0; i < longitude; i++)
                {
                    int a = start + j * row + i, b = a + 1, c = a + row, d = c + 1;
                    _triangles.Add(a);
                    _triangles.Add(c);
                    _triangles.Add(d);
                    _triangles.Add(a);
                    _triangles.Add(d);
                    _triangles.Add(b);
                }
            }
        }

        static float SignedPow(float value, float power)
        {
            return Mathf.Sign(value) * Mathf.Pow(Mathf.Abs(value), power);
        }

        /// <summary>橢球（獎品的圓球、燈泡）。</summary>
        public void AddEllipsoid(Vector3 center, Quaternion rotation, Vector3 radii, int longitude = 14, int latitude = 8, Vector2? flatUv = null)
        {
            AddRoundedBlob(center, rotation, radii, 2f, longitude, latitude, flatUv);
        }

        /// <summary>
        /// 圓頂（按鈕的鈕面、燈罩）：底面的中心、往上的方向、半徑、高度。只有上半部的曲面加一個底（從下面看不到）。
        /// </summary>
        public void AddDome(Vector3 baseCenter, Vector3 up, float radius, float height, int segments = 20, int rings = 4, Vector2? flatUv = null)
        {
            Vector3 u = up.normalized;
            Quaternion rotation = Quaternion.FromToRotation(Vector3.up, u);
            int start = _vertices.Count;
            for (int j = 0; j <= rings; j++)
            {
                float t = (float)j / rings;
                float angle = t * Mathf.PI / 2f;
                float r = Mathf.Cos(angle) * radius;
                float y = Mathf.Sin(angle) * height;
                for (int i = 0; i <= segments; i++)
                {
                    float theta = (float)i / segments * Mathf.PI * 2f;
                    var local = new Vector3(Mathf.Cos(theta) * r, y, Mathf.Sin(theta) * r);
                    var normal = new Vector3(Mathf.Cos(theta) * Mathf.Cos(angle) / Mathf.Max(radius, 1e-5f), Mathf.Sin(angle) / Mathf.Max(height, 1e-5f), Mathf.Sin(theta) * Mathf.Cos(angle) / Mathf.Max(radius, 1e-5f));
                    _vertices.Add(baseCenter + rotation * local);
                    _normals.Add((rotation * normal).normalized);
                    _uv.Add(flatUv ?? new Vector2((float)i / segments, t));
                }
            }
            int row = segments + 1;
            for (int j = 0; j < rings; j++)
            {
                for (int i = 0; i < segments; i++)
                {
                    int a = start + j * row + i, b = a + 1, c = a + row, d = c + 1;
                    _triangles.Add(a);
                    _triangles.Add(c);
                    _triangles.Add(d);
                    _triangles.Add(a);
                    _triangles.Add(d);
                    _triangles.Add(b);
                }
            }
        }

        /// <summary>圓環（按鈕的框、爪子的轉軸）：中心、法線（環的軸）、半徑、管的半徑。</summary>
        public void AddTorus(Vector3 center, Vector3 normal, float radius, float tube, int segments = 20, int tubeSegments = 6, Vector2? flatUv = null)
        {
            Quaternion rotation = Quaternion.FromToRotation(Vector3.up, normal.normalized);
            int start = _vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                float a = (float)i / segments * Mathf.PI * 2f;
                var ring = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                for (int j = 0; j <= tubeSegments; j++)
                {
                    float b = (float)j / tubeSegments * Mathf.PI * 2f;
                    Vector3 n = ring * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                    _vertices.Add(center + rotation * (ring * radius + n * tube));
                    _normals.Add(rotation * n);
                    _uv.Add(flatUv ?? new Vector2((float)i / segments, (float)j / tubeSegments));
                }
            }
            int row = tubeSegments + 1;
            for (int i = 0; i < segments; i++)
            {
                for (int j = 0; j < tubeSegments; j++)
                {
                    int a = start + i * row + j, b = a + 1, c = a + row, d = c + 1;
                    _triangles.Add(a);
                    _triangles.Add(b);
                    _triangles.Add(d);
                    _triangles.Add(a);
                    _triangles.Add(d);
                    _triangles.Add(c);
                }
            }
        }

        /// <summary>
        /// 打褶的布（拍貼機的布簾）：上緣中心 topCenter、寬 width、高 height，沿著 right 方向起伏（褶深 depth、每公尺幾個褶），正面朝 normal。
        /// 材質要關掉背面剔除（兩面都看得到）。UV 以公尺計。
        /// </summary>
        public void AddPleatedSheet(Vector3 topCenter, Vector3 normal, Vector3 right, float width, float height, float depth, float pleatsPerMeter)
        {
            int columns = Mathf.Max(2, Mathf.CeilToInt(width * pleatsPerMeter * 6f));
            int start = _vertices.Count;
            Vector3 n = normal.normalized;
            Vector3 rt = right.normalized;
            for (int i = 0; i <= columns; i++)
            {
                float t = (float)i / columns;
                float x = (t - 0.5f) * width;
                float phase = x * pleatsPerMeter * Mathf.PI * 2f;
                float offset = Mathf.Sin(phase) * depth / 2f;
                float slope = Mathf.Cos(phase) * depth / 2f * pleatsPerMeter * Mathf.PI * 2f;
                Vector3 normalHere = (n - rt * slope).normalized;
                Vector3 top = topCenter + rt * x + n * offset;
                _vertices.Add(top - Vector3.up * height);
                _normals.Add(normalHere);
                _uv.Add(new Vector2(x, 0f));
                _vertices.Add(top);
                _normals.Add(normalHere);
                _uv.Add(new Vector2(x, height));
            }
            bool flip = Vector3.Dot(Vector3.Cross(Vector3.up, -n), rt) <= 0f;
            for (int i = 0; i < columns; i++)
            {
                int b0 = start + i * 2, t0 = b0 + 1, b1 = b0 + 2, t1 = b0 + 3;
                if (!flip)
                {
                    _triangles.Add(b0);
                    _triangles.Add(t0);
                    _triangles.Add(t1);
                    _triangles.Add(b0);
                    _triangles.Add(t1);
                    _triangles.Add(b1);
                }
                else
                {
                    _triangles.Add(b0);
                    _triangles.Add(t1);
                    _triangles.Add(t0);
                    _triangles.Add(b0);
                    _triangles.Add(b1);
                    _triangles.Add(t1);
                }
            }
        }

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

        public void Clear()
        {
            _vertices.Clear();
            _normals.Clear();
            _uv.Clear();
            _triangles.Clear();
        }
    }
}
