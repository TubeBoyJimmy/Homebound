using System.Collections.Generic;
using UnityEngine;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Characters
{
    /// <summary>
    /// 通勤包：上班族女性常見、放得進 A4 文件的托特包（上寬下窄、細長的肩背提帶、灰褐色皮革、深色收邊、金色釦飾）。
    /// 坐著時放在大腿上：這是通勤族常見的坐姿，也讓窄裙的下襬在公共場合不會從上往下被看見（R16，DESIGN.md §6 U12）。
    /// 2026-12-06 依你的回饋，從原本方方正正的箱型提包改成這個樣式。
    /// 只是裝飾，沒有碰撞體（準心對她時用的是她自己的膠囊）。
    /// </summary>
    public static class CommuterBag
    {
        /// <summary>包包上緣的寬度（公尺）。約 30 × 22 公分的小型托特包（B5 大小；2026-12-06 依你的回饋從 A4 大小縮小）。</summary>
        public const float Width = 0.30f;
        /// <summary>包包底部的寬度（上寬下窄）。</summary>
        public const float BottomWidth = 0.24f;
        public const float Height = 0.22f;
        /// <summary>底部的厚度；上緣稍微收窄。</summary>
        public const float Depth = 0.10f;
        const float TopDepthRatio = 0.8f;
        /// <summary>提帶的弧寬佔包口寬度的比例、提帶高出包口多少（公尺）。</summary>
        const float StrapSpanRatio = 0.57f;
        const float StrapRise = 0.085f;

        static Material _leather;
        static Material _trim;
        static Material _metal;
        static Mesh _body;

        public static GameObject Create(string name)
        {
            EnsureAssets();
            var bag = new GameObject(name);
            float topDepth = Depth * TopDepthRatio;

            Part(bag.transform, "Body", _body, _leather, Vector3.zero, Vector3.one, Quaternion.identity);
            // 上緣的深色收邊
            Part(bag.transform, "Trim", CarMeshes.Cube, _trim, new Vector3(0f, Height / 2f - 0.01f, 0f),
                new Vector3(Width + 0.006f, 0.022f, topDepth + 0.006f), Quaternion.identity);
            // 兩條細長的肩背提帶：用吊環的圓環網格拉長、壓扁，看起來像扁平的皮帶；下半圈埋在包包裡。
            // 提帶不要立得太高，正面看才不會擋到她的臉
            float ring = TrainCarSpec.StrapRingRadius;
            var strapScale = new Vector3(StrapSpanRatio * Width / 2f / ring, StrapRise / ring, 0.45f);
            foreach (float z in new[] { -topDepth / 2f + 0.01f, topDepth / 2f - 0.01f })
                Part(bag.transform, "Strap", CarMeshes.StrapRing, _trim, new Vector3(0f, Height / 2f, z), strapScale, Quaternion.identity);
            // 正面的金色釦飾
            Part(bag.transform, "Clasp", CarMeshes.Cube, _metal, new Vector3(0f, Height / 2f - 0.045f, topDepth / 2f + 0.01f),
                new Vector3(0.03f, 0.024f, 0.007f), Quaternion.Euler(-8f, 0f, 0f));
            return bag;
        }

        static void EnsureAssets()
        {
            if (_leather == null)
            {
                _leather = new Material(CarMeshes.DefaultMaterial) { name = "BagLeather" };
                _leather.SetColor("_BaseColor", new Color(0.60f, 0.52f, 0.45f));
                _leather.SetFloat("_Smoothness", 0.42f);
            }
            if (_trim == null)
            {
                _trim = new Material(CarMeshes.DefaultMaterial) { name = "BagTrim" };
                _trim.SetColor("_BaseColor", new Color(0.30f, 0.23f, 0.19f));
                _trim.SetFloat("_Smoothness", 0.5f);
            }
            if (_metal == null)
            {
                _metal = new Material(CarMeshes.DefaultMaterial) { name = "BagClasp" };
                _metal.SetColor("_BaseColor", new Color(0.86f, 0.70f, 0.38f));
                _metal.SetFloat("_Metallic", 1f);
                _metal.SetFloat("_Smoothness", 0.8f);
            }
            if (_body == null) _body = TrapezoidBody();
        }

        /// <summary>上寬下窄、上緣稍微收薄的包身（以中心為原點）。</summary>
        static Mesh TrapezoidBody()
        {
            float y0 = -Height / 2f;
            float y1 = Height / 2f;
            float bx = BottomWidth / 2f;
            float tx = Width / 2f;
            float bz = Depth / 2f;
            float tz = Depth * TopDepthRatio / 2f;
            var b = new[] { new Vector3(-bx, y0, -bz), new Vector3(bx, y0, -bz), new Vector3(bx, y0, bz), new Vector3(-bx, y0, bz) };
            var t = new[] { new Vector3(-tx, y1, -tz), new Vector3(tx, y1, -tz), new Vector3(tx, y1, tz), new Vector3(-tx, y1, tz) };

            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            Quad(vertices, normals, triangles, b[0], b[1], b[2], b[3]); // 底
            Quad(vertices, normals, triangles, t[0], t[1], t[2], t[3]); // 上（收邊蓋住）
            Quad(vertices, normals, triangles, b[3], b[2], t[2], t[3]); // 正面
            Quad(vertices, normals, triangles, b[0], b[1], t[1], t[0]); // 背面
            Quad(vertices, normals, triangles, b[1], b[2], t[2], t[1]); // 右側
            Quad(vertices, normals, triangles, b[0], b[3], t[3], t[0]); // 左側

            var mesh = new Mesh { name = "ToteBody" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, new List<Vector2>(new Vector2[vertices.Count]));
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>加一個四邊形；依「從包包中心往外」的方向調整頂點順序，讓這一面朝外。</summary>
        static void Quad(List<Vector3> vertices, List<Vector3> normals, List<int> triangles, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Vector3 outward = (a + b + c + d) / 4f;
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            if (Vector3.Dot(normal, outward) < 0f)
            {
                (b, d) = (d, b);
                normal = -normal;
            }
            int i = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            vertices.Add(d);
            for (int k = 0; k < 4; k++) normals.Add(normal);
            triangles.Add(i);
            triangles.Add(i + 1);
            triangles.Add(i + 2);
            triangles.Add(i);
            triangles.Add(i + 2);
            triangles.Add(i + 3);
        }

        static void Part(Transform parent, string name, Mesh mesh, Material material, Vector3 position, Vector3 scale, Quaternion rotation)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}
