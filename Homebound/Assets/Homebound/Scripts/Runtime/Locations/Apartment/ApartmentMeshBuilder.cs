using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 公寓地點用的網格工具：把很多個方塊、圓柱、四邊形合併成一個網格。
    /// 零件可以旋轉但不縮放（尺寸直接給公尺），所以法線只要跟著旋轉。
    /// UV 用「世界座標的公尺」（每一面沿著自己的左右、上下兩軸投影）：同一種材質的零件拼在一起時，貼圖會接得起來，
    /// 比例也一樣（材質的 tiling 設成「每公尺幾張」）。需要整張貼圖剛好貼滿一面時（電視、海報、時鐘）改用 <see cref="AddQuad"/>。
    /// </summary>
    public sealed class ApartmentMeshBuilder
    {
        readonly List<Vector3> _vertices = new List<Vector3>();
        readonly List<Vector3> _normals = new List<Vector3>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<int> _triangles = new List<int>();

        public int VertexCount => _vertices.Count;
        public int TriangleCount => _triangles.Count / 3;

        /// <summary>方塊的六個面：法線和「上方」（貼圖的 v 方向）。側面的上方是 +Y，頂面、底面的上方是 +Z。</summary>
        static readonly (Vector3 normal, Vector3 up)[] Faces =
        {
            (Vector3.right, Vector3.up), (Vector3.left, Vector3.up), (Vector3.forward, Vector3.up), (Vector3.back, Vector3.up),
            (Vector3.up, Vector3.forward), (Vector3.down, Vector3.forward),
        };

        /// <summary>
        /// 一個方塊：中心、旋轉、大小（公尺）。
        /// flatUv 有值時，整個方塊的 UV 都是同一點（調色盤貼圖：書背、小東西用同一個材質但不同顏色）。
        /// </summary>
        public void AddBox(Vector3 center, Quaternion rotation, Vector3 size, float uvScale = 1f, Vector2? flatUv = null)
        {
            Vector3 half = size / 2f;
            foreach ((Vector3 normal, Vector3 up) in Faces)
            {
                // 從外面看這一面：右方是 cross(up, -normal)；四個角依左下、右下、右上、左上排列
                Vector3 right = Vector3.Cross(up, -normal);
                Vector3 faceCenter = Vector3.Scale(normal, half);
                Vector3 r = right * Mathf.Abs(Vector3.Dot(half, right));
                Vector3 u = up * Mathf.Abs(Vector3.Dot(half, up));
                Vector3 worldRight = rotation * right;
                Vector3 worldUp = rotation * up;
                int start = _vertices.Count;
                AddCorner(center + rotation * (faceCenter - r - u), rotation * normal, worldRight, worldUp, uvScale, flatUv);
                AddCorner(center + rotation * (faceCenter + r - u), rotation * normal, worldRight, worldUp, uvScale, flatUv);
                AddCorner(center + rotation * (faceCenter + r + u), rotation * normal, worldRight, worldUp, uvScale, flatUv);
                AddCorner(center + rotation * (faceCenter - r + u), rotation * normal, worldRight, worldUp, uvScale, flatUv);
                AddQuadTriangles(start);
            }
        }

        void AddCorner(Vector3 p, Vector3 normal, Vector3 right, Vector3 up, float uvScale, Vector2? flatUv)
        {
            _vertices.Add(p);
            _normals.Add(normal);
            _uv.Add(flatUv ?? new Vector2(Vector3.Dot(p, right), Vector3.Dot(p, up)) * uvScale);
        }

        /// <summary>四個角（左下、右下、右上、左上）組成兩個三角形。Unity 以順時針為正面，這個順序讓面朝外。</summary>
        void AddQuadTriangles(int i)
        {
            _triangles.Add(i);
            _triangles.Add(i + 3);
            _triangles.Add(i + 2);
            _triangles.Add(i);
            _triangles.Add(i + 2);
            _triangles.Add(i + 1);
        }

        /// <summary>
        /// 從 a 到 b 的圓柱（含兩端的蓋子）。側面的 UV：u 是圓周的弧長、v 是沿著軸的長度（公尺 × uvScale）。
        /// </summary>
        public void AddCylinder(Vector3 a, Vector3 b, float radius, int segments = 16, bool caps = true, float uvScale = 1f, Vector2? flatUv = null)
        {
            Vector3 axis = b - a;
            float length = axis.magnitude;
            if (length < 1e-6f) return;
            Quaternion rotation = Quaternion.FromToRotation(Vector3.up, axis / length);
            int side = _vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                float angle = (float)i / segments * Mathf.PI * 2f;
                Vector3 dir = rotation * new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float arc = angle * radius;
                _vertices.Add(a + dir * radius);
                _normals.Add(dir);
                _uv.Add(flatUv ?? new Vector2(arc, 0f) * uvScale);
                _vertices.Add(b + dir * radius);
                _normals.Add(dir);
                _uv.Add(flatUv ?? new Vector2(arc, length) * uvScale);
            }
            for (int i = 0; i < segments; i++)
            {
                // 底 i、頂 i、頂 i+1、底 i+1：從外面看是順時針
                int b0 = side + i * 2, t0 = b0 + 1, b1 = b0 + 2, t1 = b0 + 3;
                _triangles.Add(b0);
                _triangles.Add(t0);
                _triangles.Add(t1);
                _triangles.Add(b0);
                _triangles.Add(t1);
                _triangles.Add(b1);
            }
            if (!caps) return;
            Vector3 up = axis / length;
            AddCap(b, up, rotation, radius, segments, uvScale, flatUv, top: true);
            AddCap(a, -up, rotation, radius, segments, uvScale, flatUv, top: false);
        }

        void AddCap(Vector3 center, Vector3 normal, Quaternion rotation, float radius, int segments, float uvScale, Vector2? flatUv, bool top)
        {
            int c = _vertices.Count;
            _vertices.Add(center);
            _normals.Add(normal);
            _uv.Add(flatUv ?? new Vector2(center.x, center.z) * uvScale);
            for (int i = 0; i <= segments; i++)
            {
                float angle = (float)i / segments * Mathf.PI * 2f;
                Vector3 p = center + rotation * new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                _vertices.Add(p);
                _normals.Add(normal);
                _uv.Add(flatUv ?? new Vector2(p.x, p.z) * uvScale);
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
        /// 一片四邊形，正面朝 normal（從 normal 那一側看得到），整張 UV 是 uvRect：貼圖剛好貼滿（標籤、螢幕、海報）。
        /// up 是貼圖的上方（預設 +Y；貼在天花板、地板上時要另外給）。
        /// </summary>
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
            AddQuadTriangles(start);
        }

        /// <summary>
        /// 打褶的布（窗簾）：寬 width、高 height，沿著 right 方向起伏（褶的深度 depth、每公尺 pleatsPerMeter 個褶），
        /// 正面朝 normal，上緣中心在 topCenter。兩面都要畫時，材質關掉背面剔除（見 <see cref="ApartmentMaterials.DoubleSided"/>）。
        /// </summary>
        public void AddPleatedSheet(Vector3 topCenter, Vector3 normal, Vector3 right, float width, float height, float depth, float pleatsPerMeter, float uvScale = 1f)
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
                // 起伏面的法線：沿 right 的斜率是 d(offset)/dx
                float slope = Mathf.Cos(phase) * depth / 2f * pleatsPerMeter * Mathf.PI * 2f;
                Vector3 normalHere = (n - rt * slope).normalized;
                Vector3 top = topCenter + rt * x + n * offset;
                _vertices.Add(top - Vector3.up * height);
                _normals.Add(normalHere);
                _uv.Add(new Vector2(x, 0f) * uvScale);
                _vertices.Add(top);
                _normals.Add(normalHere);
                _uv.Add(new Vector2(x, height) * uvScale);
            }
            for (int i = 0; i < columns; i++)
            {
                int b0 = start + i * 2, t0 = b0 + 1, b1 = b0 + 2, t1 = b0 + 3;
                // 正面朝 normal：從 normal 那一側看，right 是右方
                if (Vector3.Dot(Vector3.Cross(Vector3.up, -n), rt) > 0f)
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
