using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 樹的合併網格（給 Homebound/Tree 著色器用）：很多棵樹的樹皮、或很多棵樹的葉叢，合成一個網格。每個頂點帶著：
    /// <list type="bullet">
    /// <item>頂點色 rgb：顏色（樹皮的顏色、葉子的綠，已經乘上樹冠裡面的暗）；a：葉叢在樹冠外側的程度（外側逆光時透光多）。</item>
    /// <item>uv0：xy 貼圖座標（葉叢：圖集裡的 0–1；樹皮：以「一張貼圖」為單位，會重複）；z：葉叢轉色的比例，樹皮是紋路（0–3）；w：1 = 側對著鏡頭也不淡掉（平躺的落葉）。</item>
    /// <item>uv1、uv2：風的資料（見 <see cref="TreeWind"/>）；uv2.w 是轉色的葉子的顏色（三個 0–255 的整數壓成一個浮點數）。</item>
    /// </list>
    /// 面的頂點順序：從外面看是順時針（Unity 的正面）。
    /// </summary>
    public sealed class TreeMesh
    {
        readonly List<Vector3> _positions = new List<Vector3>();
        readonly List<Vector3> _normals = new List<Vector3>();
        readonly List<Color32> _colors = new List<Color32>();
        readonly List<Vector4> _uv0 = new List<Vector4>();
        readonly List<Vector4> _uv1 = new List<Vector4>();
        readonly List<Vector4> _uv2 = new List<Vector4>();
        readonly List<int> _triangles = new List<int>();

        public int VertexCount => _positions.Count;
        public int TriangleCount => _triangles.Count / 3;
        public IReadOnlyList<Vector3> Positions => _positions;
        public IReadOnlyList<Vector4> Wind => _uv1;
        public IReadOnlyList<Vector4> TreeWindData => _uv2;
        public IReadOnlyList<int> Triangles => _triangles;

        public int Vertex(Vector3 position, Vector3 normal, Color32 color, Vector4 uv0, Vector4 wind, Vector4 tree)
        {
            _positions.Add(position);
            _normals.Add(normal);
            _colors.Add(color);
            _uv0.Add(uv0);
            _uv1.Add(wind);
            _uv2.Add(tree);
            return _positions.Count - 1;
        }

        public void Triangle(int a, int b, int c)
        {
            _triangles.Add(a);
            _triangles.Add(b);
            _triangles.Add(c);
        }

        /// <summary>把另一個網格的內容整個加進來（位置、資料都不變）。</summary>
        public void Append(TreeMesh other)
        {
            int start = _positions.Count;
            _positions.AddRange(other._positions);
            _normals.AddRange(other._normals);
            _colors.AddRange(other._colors);
            _uv0.AddRange(other._uv0);
            _uv1.AddRange(other._uv1);
            _uv2.AddRange(other._uv2);
            foreach (int i in other._triangles) _triangles.Add(i + start);
        }

        /// <summary>三個 0–1 的顏色壓成一個浮點數（0–255 的整數，r × 65536 + g × 256 + b；浮點數 24 位元的整數部分放得下，不會失真）。</summary>
        public static float PackColor(Color c)
        {
            int r = Mathf.Clamp(Mathf.RoundToInt(c.r * 255f), 0, 255);
            int g = Mathf.Clamp(Mathf.RoundToInt(c.g * 255f), 0, 255);
            int b = Mathf.Clamp(Mathf.RoundToInt(c.b * 255f), 0, 255);
            return r * 65536 + g * 256 + b;
        }

        public static Color UnpackColor(float packed)
        {
            int p = Mathf.Max(0, Mathf.RoundToInt(packed));
            return new Color(((p >> 16) & 255) / 255f, ((p >> 8) & 255) / 255f, (p & 255) / 255f, 1f);
        }

        /// <summary>網格的雜湊（位置、索引、風的資料；測試「同一個種子長出同一棵樹」用）。</summary>
        public ulong Hash()
        {
            unchecked
            {
                ulong h = 1469598103934665603UL;
                void Mix(float f)
                {
                    h ^= (ulong)Mathf.RoundToInt(f * 1000f);
                    h *= 1099511628211UL;
                }
                foreach (Vector3 p in _positions)
                {
                    Mix(p.x);
                    Mix(p.y);
                    Mix(p.z);
                }
                foreach (Vector4 w in _uv1)
                {
                    Mix(w.x);
                    Mix(w.y);
                    Mix(w.z);
                    Mix(w.w);
                }
                foreach (int i in _triangles)
                {
                    h ^= (ulong)i;
                    h *= 1099511628211UL;
                }
                return h;
            }
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name };
            if (_positions.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(_positions);
            mesh.SetNormals(_normals);
            mesh.SetColors(_colors);
            mesh.SetUVs(0, _uv0);
            mesh.SetUVs(1, _uv1);
            mesh.SetUVs(2, _uv2);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateBounds();
            // 風會把頂點推出原本的範圍一點點：邊界放大，不會被提早剔除
            Bounds b = mesh.bounds;
            b.Expand(TreeWind.MaxOffset(1.5f) * 2f);
            mesh.bounds = b;
            return mesh;
        }
    }
}
