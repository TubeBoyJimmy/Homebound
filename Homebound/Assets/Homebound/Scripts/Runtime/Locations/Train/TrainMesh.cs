using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 列車外觀、車內停站佈景、車內會動的門板用的合併網格。每個面的 UV 都是調色盤上的一點（<see cref="TrainExteriorMaterials.Uv"/>），
    /// 所以一個材質畫得出很多顏色；車內的門板用不同材質時，分成幾個子網格。
    /// 三角形照法線自動排成正面（和 <see cref="PlatformMesh"/> 一樣：Unity 的正面三角形 (a, b, c) 滿足 cross(b - a, c - a) 指向法線那一側）。
    /// </summary>
    public sealed class TrainMesh
    {
        readonly List<Vector3> _vertices = new List<Vector3>();
        readonly List<Vector3> _normals = new List<Vector3>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<List<int>> _submeshes = new List<List<int>>();
        int _submesh;

        public TrainMesh(int submeshCount = 1)
        {
            for (int i = 0; i < Mathf.Max(1, submeshCount); i++) _submeshes.Add(new List<int>());
        }

        public int VertexCount => _vertices.Count;

        public int TriangleCount
        {
            get
            {
                int count = 0;
                foreach (List<int> s in _submeshes) count += s.Count / 3;
                return count;
            }
        }

        /// <summary>之後加的面放進第幾個子網格（車內的門板：0 不鏽鋼、1 橡膠、2 玻璃）。</summary>
        public void UseSubmesh(int index)
        {
            _submesh = Mathf.Clamp(index, 0, _submeshes.Count - 1);
        }

        [Flags]
        public enum Faces
        {
            None = 0,
            PosX = 1,
            NegX = 2,
            PosY = 4,
            NegY = 8,
            PosZ = 16,
            NegZ = 32,
            All = 63,
            NoBottom = All & ~NegY,
            NoTop = All & ~PosY,
            Sides = PosX | NegX | PosZ | NegZ,
        }

        // ---- 平面 ----

        /// <summary>四邊形：四個角依序繞一圈，normal 是正面的方向。</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Vector2 uv)
        {
            int i = _vertices.Count;
            Add(a, normal, uv);
            Add(b, normal, uv);
            Add(c, normal, uv);
            Add(d, normal, uv);
            Triangle(i, i + 1, i + 2, normal);
            Triangle(i, i + 2, i + 3, normal);
        }

        /// <summary>x = 常數的長方形（y0–y1、z0–z1），facing 是 ±1（法線 ±X）。</summary>
        public void RectX(float x, float y0, float y1, float z0, float z1, int facing, Vector2 uv)
        {
            if (Mathf.Abs(y1 - y0) < 1e-5f || Mathf.Abs(z1 - z0) < 1e-5f) return;
            Quad(new Vector3(x, y0, z0), new Vector3(x, y0, z1), new Vector3(x, y1, z1), new Vector3(x, y1, z0), new Vector3(facing, 0f, 0f), uv);
        }

        /// <summary>y = 常數的長方形（x0–x1、z0–z1），facing 是 ±1（法線 ±Y）。</summary>
        public void RectY(float y, float x0, float x1, float z0, float z1, int facing, Vector2 uv)
        {
            if (Mathf.Abs(x1 - x0) < 1e-5f || Mathf.Abs(z1 - z0) < 1e-5f) return;
            Quad(new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x0, y, z1), new Vector3(0f, facing, 0f), uv);
        }

        /// <summary>z = 常數的長方形（x0–x1、y0–y1），facing 是 ±1（法線 ±Z）。</summary>
        public void RectZ(float z, float x0, float x1, float y0, float y1, int facing, Vector2 uv)
        {
            if (Mathf.Abs(x1 - x0) < 1e-5f || Mathf.Abs(y1 - y0) < 1e-5f) return;
            Quad(new Vector3(x0, y0, z), new Vector3(x1, y0, z), new Vector3(x1, y1, z), new Vector3(x0, y1, z), new Vector3(0f, 0f, facing), uv);
        }

        /// <summary>凸多邊形（點依序繞一圈），從第一個點拉扇形三角形。</summary>
        public void Polygon(IList<Vector3> points, Vector3 normal, Vector2 uv)
        {
            if (points.Count < 3) return;
            int start = _vertices.Count;
            foreach (Vector3 p in points) Add(p, normal, uv);
            for (int i = 1; i < points.Count - 1; i++) Triangle(start, start + i, start + i + 1, normal);
        }

        /// <summary>圓盤（風扇格柵、燈）：中心、法線、半徑、分段數。</summary>
        public void Disc(Vector3 center, Vector3 normal, float radius, int segments, Vector2 uv)
        {
            Vector3 n = normal.normalized;
            Vector3 side = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 side2 = Vector3.Cross(n, side);
            var points = new Vector3[segments];
            for (int i = 0; i < segments; i++)
            {
                float angle = (float)i / segments * Mathf.PI * 2f;
                points[i] = center + (side * Mathf.Cos(angle) + side2 * Mathf.Sin(angle)) * radius;
            }
            Polygon(points, n, uv);
        }

        // ---- 立體 ----

        /// <summary>和軸對齊的方塊（最小角、最大角），可以只畫其中幾面（看不到的面省掉）。</summary>
        public void Box(Vector3 min, Vector3 max, Vector2 uv, Faces faces = Faces.All)
        {
            if ((faces & Faces.PosX) != 0) RectX(max.x, min.y, max.y, min.z, max.z, 1, uv);
            if ((faces & Faces.NegX) != 0) RectX(min.x, min.y, max.y, min.z, max.z, -1, uv);
            if ((faces & Faces.PosY) != 0) RectY(max.y, min.x, max.x, min.z, max.z, 1, uv);
            if ((faces & Faces.NegY) != 0) RectY(min.y, min.x, max.x, min.z, max.z, -1, uv);
            if ((faces & Faces.PosZ) != 0) RectZ(max.z, min.x, max.x, min.y, max.y, 1, uv);
            if ((faces & Faces.NegZ) != 0) RectZ(min.z, min.x, max.x, min.y, max.y, -1, uv);
        }

        /// <summary>中心、大小的方塊。</summary>
        public void BoxCentered(Vector3 center, Vector3 size, Vector2 uv, Faces faces = Faces.All)
        {
            Box(center - size / 2f, center + size / 2f, uv, faces);
        }

        /// <summary>從 a 到 b 的方形桿件（集電弓的臂）：截面 width × height，height 的方向盡量對齊 upHint。</summary>
        public void Beam(Vector3 a, Vector3 b, float width, float height, Vector3 upHint, Vector2 uv)
        {
            Vector3 along = b - a;
            float length = along.magnitude;
            if (length < 1e-5f) return;
            Vector3 forward = along / length;
            Vector3 up = Vector3.ProjectOnPlane(upHint, forward);
            if (up.sqrMagnitude < 1e-6f) up = Vector3.ProjectOnPlane(Mathf.Abs(forward.y) < 0.9f ? Vector3.up : Vector3.right, forward);
            up.Normalize();
            Vector3 right = Vector3.Cross(up, forward);
            Vector3 c = (a + b) / 2f;
            Vector3 hx = right * (width / 2f), hy = up * (height / 2f), hz = forward * (length / 2f);
            // 四個側面（兩端蓋起來）
            Quad(c + hx - hy - hz, c + hx - hy + hz, c + hx + hy + hz, c + hx + hy - hz, right, uv);
            Quad(c - hx - hy - hz, c - hx + hy - hz, c - hx + hy + hz, c - hx - hy + hz, -right, uv);
            Quad(c - hx + hy - hz, c + hx + hy - hz, c + hx + hy + hz, c - hx + hy + hz, up, uv);
            Quad(c - hx - hy - hz, c - hx - hy + hz, c + hx - hy + hz, c + hx - hy - hz, -up, uv);
            Quad(c - hx - hy + hz, c - hx + hy + hz, c + hx + hy + hz, c + hx - hy + hz, forward, uv);
            Quad(c - hx - hy - hz, c + hx - hy - hz, c + hx + hy - hz, c - hx + hy - hz, -forward, uv);
        }

        /// <summary>從 a 到 b 的圓柱（側面平滑），可以只蓋其中一端。</summary>
        public void Cylinder(Vector3 a, Vector3 b, float radius, int segments, Vector2 uv, bool capA = true, bool capB = true)
        {
            Vector3 along = b - a;
            float length = along.magnitude;
            if (length < 1e-5f) return;
            Vector3 axis = along / length;
            Vector3 side = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 side2 = Vector3.Cross(axis, side);
            int start = _vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                float angle = (float)i / segments * Mathf.PI * 2f;
                Vector3 n = side * Mathf.Cos(angle) + side2 * Mathf.Sin(angle);
                Add(a + n * radius, n, uv);
                Add(b + n * radius, n, uv);
            }
            for (int i = 0; i < segments; i++)
            {
                int k = start + i * 2;
                Vector3 faceNormal = (_normals[k] + _normals[k + 2]).normalized;
                Triangle(k, k + 1, k + 3, faceNormal);
                Triangle(k, k + 3, k + 2, faceNormal);
            }
            if (capA) Disc(a, -axis, radius, segments, uv);
            if (capB) Disc(b, axis, radius, segments, uv);
        }

        /// <summary>
        /// 斷面沿 Z 擠出（車頂）：profile 是 (x, y) 的點，依序沿著表面走；inside 是斷面裡面的一點，用來決定法線朝外。
        /// uvOf(i) 是第 i 段（profile[i] 到 profile[i + 1]）的顏色；smooth 時相鄰兩段的法線平均（曲面看起來是圓的）。
        /// </summary>
        public void ExtrudeZ(IList<Vector2> profile, float z0, float z1, Vector2 inside, Func<int, Vector2> uvOf, bool smooth)
        {
            int count = profile.Count;
            if (count < 2) return;
            var segmentNormals = new Vector3[count - 1];
            for (int i = 0; i < count - 1; i++)
            {
                Vector2 d = profile[i + 1] - profile[i];
                var n = new Vector2(d.y, -d.x).normalized;
                Vector2 mid = (profile[i] + profile[i + 1]) / 2f;
                if (Vector2.Dot(n, mid - inside) < 0f) n = -n;
                segmentNormals[i] = new Vector3(n.x, n.y, 0f);
            }
            for (int i = 0; i < count - 1; i++)
            {
                Vector3 na = smooth ? PointNormal(segmentNormals, i) : segmentNormals[i];
                Vector3 nb = smooth ? PointNormal(segmentNormals, i + 1) : segmentNormals[i];
                Vector2 uv = uvOf(i);
                int start = _vertices.Count;
                Add(new Vector3(profile[i].x, profile[i].y, z0), na, uv);
                Add(new Vector3(profile[i + 1].x, profile[i + 1].y, z0), nb, uv);
                Add(new Vector3(profile[i + 1].x, profile[i + 1].y, z1), nb, uv);
                Add(new Vector3(profile[i].x, profile[i].y, z1), na, uv);
                Triangle(start, start + 1, start + 2, segmentNormals[i]);
                Triangle(start, start + 2, start + 3, segmentNormals[i]);
            }
        }

        static Vector3 PointNormal(Vector3[] segmentNormals, int point)
        {
            Vector3 sum = Vector3.zero;
            if (point > 0) sum += segmentNormals[point - 1];
            if (point < segmentNormals.Length) sum += segmentNormals[point];
            return sum.normalized;
        }

        // ---- 底層 ----

        void Add(Vector3 position, Vector3 normal, Vector2 uv)
        {
            _vertices.Add(position);
            _normals.Add(normal);
            _uv.Add(uv);
        }

        /// <summary>加一個三角形，順序自動調成「從 normal 那一側看是正面」。</summary>
        void Triangle(int a, int b, int c, Vector3 normal)
        {
            List<int> list = _submeshes[_submesh];
            Vector3 cross = Vector3.Cross(_vertices[b] - _vertices[a], _vertices[c] - _vertices[a]);
            list.Add(a);
            if (Vector3.Dot(cross, normal) >= 0f)
            {
                list.Add(b);
                list.Add(c);
            }
            else
            {
                list.Add(c);
                list.Add(b);
            }
        }

        /// <summary>變成 Unity 的網格（每個子網格一份三角形清單）。</summary>
        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (_vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetUVs(0, _uv);
            mesh.subMeshCount = _submeshes.Count;
            for (int i = 0; i < _submeshes.Count; i++) mesh.SetTriangles(_submeshes[i], i);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
