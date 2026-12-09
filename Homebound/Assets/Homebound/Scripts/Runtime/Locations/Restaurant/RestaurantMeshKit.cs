using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 餐廳的小網格工具（餐點、盤子這類需要橢圓、曲線的小東西；公寓的網格工具只有方塊、圓柱、四邊形）：
    /// 車床（可以壓成橢圓）、橢圓體（可以只取一段緯度）、沿著折線的管子、方塊、圓柱。
    /// 顏色用調色盤：每個零件整個用同一個 UV（調色盤上的一格），一個材質就能畫出很多顏色。
    /// 每個三角形照「頂點法線」決定正反面，不用手算繞的方向。
    /// </summary>
    public sealed class RestaurantMeshKit
    {
        readonly List<Vector3> _vertices = new List<Vector3>();
        readonly List<Vector3> _normals = new List<Vector3>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<int> _triangles = new List<int>();

        public int VertexCount => _vertices.Count;
        public int TriangleCount => _triangles.Count / 3;

        int AddVertex(Vector3 position, Vector3 normal, Vector2 uv)
        {
            _vertices.Add(position);
            _normals.Add(normal.sqrMagnitude > 1e-12f ? normal.normalized : Vector3.up);
            _uv.Add(uv);
            return _vertices.Count - 1;
        }

        /// <summary>加一個三角形，正面朝三個頂點法線的平均方向（Unity 的正面是從正面看順時針）。退化的三角形不加。</summary>
        void Triangle(int a, int b, int c)
        {
            Vector3 cross = Vector3.Cross(_vertices[b] - _vertices[a], _vertices[c] - _vertices[a]);
            if (cross.sqrMagnitude < 1e-16f) return;
            Vector3 n = _normals[a] + _normals[b] + _normals[c];
            if (Vector3.Dot(cross, n) >= 0f)
            {
                _triangles.Add(a);
                _triangles.Add(b);
                _triangles.Add(c);
            }
            else
            {
                _triangles.Add(a);
                _triangles.Add(c);
                _triangles.Add(b);
            }
        }

        /// <summary>
        /// 車床：輪廓 profile 是（半徑, 高度），繞著 rotation 的上方軸轉一圈；scaleX、scaleZ 把圓壓成橢圓（橢圓盤）。
        /// 半徑是 0 的點（輪廓的兩端）用扇形接起來。法線照輪廓的方向算（壓扁時照比例修正），outward = false 時朝內。
        /// 輪廓的方向決定哪一面朝外：照「底面由中心往外 → 側面往上 → 頂面往中心」的順序排（在半徑－高度平面上逆時針），法線才朝外。
        /// </summary>
        public void Lathe(Vector3 origin, Quaternion rotation, IReadOnlyList<Vector2> profile, int segments, Vector2 uv,
            float scaleX = 1f, float scaleZ = 1f, bool outward = true)
        {
            if (profile == null || profile.Count < 2) return;
            int rings = profile.Count;
            float sign = outward ? 1f : -1f;
            var ringStart = new int[rings];
            for (int r = 0; r < rings; r++)
            {
                Vector2 previous = profile[Mathf.Max(0, r - 1)];
                Vector2 next = profile[Mathf.Min(rings - 1, r + 1)];
                Vector2 tangent = (next - previous).normalized;
                var normal2 = new Vector2(tangent.y, -tangent.x) * sign;
                ringStart[r] = _vertices.Count;
                bool apex = profile[r].x < 1e-5f;
                int count = apex ? 1 : segments;
                for (int i = 0; i < count; i++)
                {
                    float angle = (float)i / segments * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    Vector3 local = new Vector3(dir.x * profile[r].x * scaleX, profile[r].y, dir.z * profile[r].x * scaleZ);
                    Vector3 n = apex ? new Vector3(0f, Mathf.Sign(normal2.y) == 0f ? 1f : Mathf.Sign(normal2.y), 0f)
                        : new Vector3(dir.x * normal2.x / scaleX, normal2.y, dir.z * normal2.x / scaleZ);
                    AddVertex(origin + rotation * local, rotation * n, uv);
                }
            }
            for (int r = 0; r + 1 < rings; r++)
            {
                bool apexA = profile[r].x < 1e-5f, apexB = profile[r + 1].x < 1e-5f;
                for (int i = 0; i < segments; i++)
                {
                    int i1 = (i + 1) % segments;
                    int a0 = apexA ? ringStart[r] : ringStart[r] + i;
                    int a1 = apexA ? ringStart[r] : ringStart[r] + i1;
                    int b0 = apexB ? ringStart[r + 1] : ringStart[r + 1] + i;
                    int b1 = apexB ? ringStart[r + 1] : ringStart[r + 1] + i1;
                    if (!apexA) Triangle(a0, b0, a1);
                    if (!apexB) Triangle(a1, b0, b1);
                }
            }
        }

        /// <summary>
        /// 橢圓體（可以只取緯度 latMin 到 latMax 那一段，弧度，−π/2 是底、π/2 是頂）：半徑 radii、segments 是經線的段數、rings 是緯線的段數。
        /// 頂點在頂、底的時候收成一個點。
        /// </summary>
        public void Ellipsoid(Vector3 center, Vector3 radii, Quaternion rotation, int segments, int rings, float latMin, float latMax, Vector2 uv)
        {
            var ringStart = new int[rings + 1];
            var isApex = new bool[rings + 1];
            for (int r = 0; r <= rings; r++)
            {
                float lat = Mathf.Lerp(latMin, latMax, (float)r / rings);
                float cos = Mathf.Cos(lat), sin = Mathf.Sin(lat);
                isApex[r] = cos < 1e-4f;
                ringStart[r] = _vertices.Count;
                int count = isApex[r] ? 1 : segments;
                for (int i = 0; i < count; i++)
                {
                    float angle = (float)i / segments * Mathf.PI * 2f;
                    var unit = new Vector3(cos * Mathf.Cos(angle), sin, cos * Mathf.Sin(angle));
                    Vector3 local = Vector3.Scale(unit, radii);
                    var n = new Vector3(unit.x / radii.x, unit.y / radii.y, unit.z / radii.z);
                    AddVertex(center + rotation * local, rotation * n, uv);
                }
            }
            for (int r = 0; r < rings; r++)
            {
                for (int i = 0; i < segments; i++)
                {
                    int i1 = (i + 1) % segments;
                    int a0 = isApex[r] ? ringStart[r] : ringStart[r] + i;
                    int a1 = isApex[r] ? ringStart[r] : ringStart[r] + i1;
                    int b0 = isApex[r + 1] ? ringStart[r + 1] : ringStart[r + 1] + i;
                    int b1 = isApex[r + 1] ? ringStart[r + 1] : ringStart[r + 1] + i1;
                    if (!isApex[r]) Triangle(a0, b0, a1);
                    if (!isApex[r + 1]) Triangle(a1, b0, b1);
                }
            }
        }

        /// <summary>沿著折線的管子（麵條、番茄醬、青椒圈）：每一點一圈 sides 個頂點；closed = true 時頭尾接起來（圈）。</summary>
        public void Tube(IReadOnlyList<Vector3> points, float radius, int sides, Vector2 uv, bool closed = false, bool caps = true)
        {
            int count = points.Count;
            if (count < 2) return;
            var start = new int[count];
            Vector3 reference = Vector3.up;
            for (int p = 0; p < count; p++)
            {
                Vector3 prev = closed ? points[(p - 1 + count) % count] : points[Mathf.Max(0, p - 1)];
                Vector3 next = closed ? points[(p + 1) % count] : points[Mathf.Min(count - 1, p + 1)];
                Vector3 tangent = (next - prev).normalized;
                if (Mathf.Abs(Vector3.Dot(tangent, reference)) > 0.95f) reference = Vector3.right;
                Vector3 side = Vector3.Cross(tangent, reference).normalized;
                Vector3 up = Vector3.Cross(side, tangent).normalized;
                start[p] = _vertices.Count;
                for (int s = 0; s < sides; s++)
                {
                    float angle = (float)s / sides * Mathf.PI * 2f;
                    Vector3 n = side * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                    AddVertex(points[p] + n * radius, n, uv);
                }
            }
            int segmentsAlong = closed ? count : count - 1;
            for (int p = 0; p < segmentsAlong; p++)
            {
                int q = (p + 1) % count;
                for (int s = 0; s < sides; s++)
                {
                    int s1 = (s + 1) % sides;
                    Triangle(start[p] + s, start[q] + s, start[p] + s1);
                    Triangle(start[p] + s1, start[q] + s, start[q] + s1);
                }
            }
            if (closed || !caps) return;
            foreach ((int p, int towards) in new[] { (0, 1), (count - 1, count - 2) })
            {
                Vector3 outward = (points[p] - points[towards]).normalized;
                int c = AddVertex(points[p], outward, uv);
                var ring = new int[sides];
                for (int s = 0; s < sides; s++) ring[s] = AddVertex(_vertices[start[p] + s], outward, uv);
                for (int s = 0; s < sides; s++) Triangle(c, ring[s], ring[(s + 1) % sides]);
            }
        }

        /// <summary>方塊：中心、旋轉、大小（公尺）。</summary>
        public void Box(Vector3 center, Quaternion rotation, Vector3 size, Vector2 uv)
        {
            Vector3 h = size / 2f;
            Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
            for (int a = 0; a < 3; a++)
            {
                Vector3 n = axes[a];
                Vector3 u = axes[(a + 1) % 3];
                Vector3 v = axes[(a + 2) % 3];
                float hn = Vector3.Dot(h, n), hu = Vector3.Dot(h, u), hv = Vector3.Dot(h, v);
                foreach (float sign in new[] { -1f, 1f })
                {
                    Vector3 normal = rotation * (n * sign);
                    Vector3 c = center + rotation * (n * (hn * sign));
                    Vector3 du = rotation * (u * hu), dv = rotation * (v * hv);
                    int i0 = AddVertex(c - du - dv, normal, uv);
                    int i1 = AddVertex(c + du - dv, normal, uv);
                    int i2 = AddVertex(c + du + dv, normal, uv);
                    int i3 = AddVertex(c - du + dv, normal, uv);
                    Triangle(i0, i1, i2);
                    Triangle(i0, i2, i3);
                }
            }
        }

        /// <summary>從 a 到 b 的圓柱（caps：兩端封起來）。</summary>
        public void Cylinder(Vector3 a, Vector3 b, float radius, int segments, Vector2 uv, bool caps = true)
        {
            Vector3 axis = b - a;
            if (axis.sqrMagnitude < 1e-12f) return;
            Quaternion rotation = Quaternion.FromToRotation(Vector3.up, axis.normalized);
            float length = axis.magnitude;
            // 側面和兩端分開做（法線不要被平均成圓角）。輪廓的方向決定法線：底面由中心往外、頂面由外往中心
            Lathe(a, rotation, new[] { new Vector2(radius, 0f), new Vector2(radius, length) }, segments, uv);
            if (!caps) return;
            Lathe(a, rotation, new[] { new Vector2(0f, 0f), new Vector2(radius, 0f) }, segments, uv);
            Lathe(a, rotation, new[] { new Vector2(radius, length), new Vector2(0f, length) }, segments, uv);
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
    }
}
