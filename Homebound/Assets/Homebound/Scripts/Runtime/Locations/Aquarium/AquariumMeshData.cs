using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 水族館的魚、水母、水槽內部用的網格資料：比公寓的網格工具多了頂點色和兩組 Vector4 的 UV
    /// （著色器用它們算游動：每條魚的半徑和相位、每隻水母的中心、海龜鰭的關節）。
    /// 魚的範本（一條魚）先建好，再複製很多份合成一個網格（<see cref="Append"/>）。
    /// </summary>
    public sealed class AquariumMeshData
    {
        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly List<Vector3> Normals = new List<Vector3>();
        public readonly List<Color> Colors = new List<Color>();
        public readonly List<Vector2> Uv0 = new List<Vector2>();
        public readonly List<Vector4> Uv1 = new List<Vector4>();
        public readonly List<Vector4> Uv2 = new List<Vector4>();
        public readonly List<int> Triangles = new List<int>();

        public int VertexCount => Vertices.Count;
        public int TriangleCount => Triangles.Count / 3;

        public int Add(Vector3 position, Vector3 normal, Color color, Vector2 uv0, Vector4 uv1 = default, Vector4 uv2 = default)
        {
            Vertices.Add(position);
            Normals.Add(normal);
            Colors.Add(color);
            Uv0.Add(uv0);
            Uv1.Add(uv1);
            Uv2.Add(uv2);
            return Vertices.Count - 1;
        }

        /// <summary>一個三角形（Unity 以順時針為正面）。</summary>
        public void Triangle(int a, int b, int c)
        {
            Triangles.Add(a);
            Triangles.Add(b);
            Triangles.Add(c);
        }

        /// <summary>四個角（左下、右下、右上、左上，從正面看）組成兩個三角形。</summary>
        public void Quad(int a, int b, int c, int d)
        {
            Triangle(a, d, c);
            Triangle(a, c, b);
        }

        /// <summary>用三角形的面法線重新算每個頂點的法線（共用的頂點取平均，看起來是平滑的）。</summary>
        public void RecalculateNormals(int fromVertex = 0)
        {
            var sum = new Vector3[Vertices.Count];
            for (int i = 0; i < Triangles.Count; i += 3)
            {
                int a = Triangles[i], b = Triangles[i + 1], c = Triangles[i + 2];
                if (a < fromVertex && b < fromVertex && c < fromVertex) continue;
                Vector3 n = Vector3.Cross(Vertices[b] - Vertices[a], Vertices[c] - Vertices[a]);
                sum[a] += n;
                sum[b] += n;
                sum[c] += n;
            }
            for (int i = fromVertex; i < Vertices.Count; i++)
                Normals[i] = sum[i].sqrMagnitude > 1e-12f ? sum[i].normalized : Vector3.up;
        }

        /// <summary>
        /// 把另一份資料（例如一條魚的範本）整份加進來：頂點經過 position 轉換、法線經過 rotation 轉換，
        /// uv1、uv2 換成這一份自己的值（null 表示照抄範本的）。
        /// </summary>
        public void Append(AquariumMeshData other, Matrix4x4 position, Quaternion rotation, Vector4? uv1 = null, Vector4? uv2 = null, Color? tint = null)
        {
            int start = Vertices.Count;
            for (int i = 0; i < other.Vertices.Count; i++)
            {
                Vertices.Add(position.MultiplyPoint3x4(other.Vertices[i]));
                Normals.Add(rotation * other.Normals[i]);
                Colors.Add(tint.HasValue ? other.Colors[i] * tint.Value : other.Colors[i]);
                Uv0.Add(other.Uv0[i]);
                Uv1.Add(uv1 ?? other.Uv1[i]);
                Uv2.Add(uv2 ?? other.Uv2[i]);
            }
            foreach (int t in other.Triangles) Triangles.Add(start + t);
        }

        /// <summary>建成網格。bounds 有值時直接用它（頂點在著色器裡會移動的網格要給整個游動的範圍，不然會被視錐剔除掉）。</summary>
        public Mesh Build(string name, Bounds? bounds = null)
        {
            var mesh = new Mesh { name = name };
            if (Vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(Vertices);
            mesh.SetNormals(Normals);
            mesh.SetColors(Colors);
            mesh.SetUVs(0, Uv0);
            mesh.SetUVs(1, Uv1);
            mesh.SetUVs(2, Uv2);
            mesh.SetTriangles(Triangles, 0);
            if (bounds.HasValue) mesh.bounds = bounds.Value;
            else mesh.RecalculateBounds();
            return mesh;
        }
    }
}
