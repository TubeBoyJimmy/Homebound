using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 車廂零件用的網格：Unity 內建的方塊、圓柱（從臨時的基本物件取得，全部共用同一份），以及吊環用的圓環。
    /// 零件預設沒有碰撞體：準心只需要打到可以互動的東西，裝飾品的碰撞體會擋住準心。
    /// </summary>
    public static class CarMeshes
    {
        static Mesh _cube;
        static Mesh _cylinder;
        static Material _defaultMaterial;
        static Mesh _strapRing;

        /// <summary>這個物件是不是這裡共用的網格或材質（所有車廂共用，刪掉一節車廂時不能一起刪）。</summary>
        public static bool IsShared(Object o)
        {
            return o != null && (o == _cube || o == _cylinder || o == _defaultMaterial || o == _strapRing);
        }

        public static Mesh Cube
        {
            get
            {
                EnsurePrimitives();
                return _cube;
            }
        }

        public static Mesh Cylinder
        {
            get
            {
                EnsurePrimitives();
                return _cylinder;
            }
        }

        /// <summary>算繪管線的預設材質（URP Lit），車廂材質都從它複製。</summary>
        public static Material DefaultMaterial
        {
            get
            {
                EnsurePrimitives();
                return _defaultMaterial;
            }
        }

        /// <summary>吊環的圓環（在 XY 平面上，法線是 +Z）。</summary>
        public static Mesh StrapRing
        {
            get
            {
                if (_strapRing == null) _strapRing = Torus(TrainCarSpec.StrapRingRadius, 0.009f, 28, 8);
                return _strapRing;
            }
        }

        static void EnsurePrimitives()
        {
            if (_cube != null && _cylinder != null && _defaultMaterial != null) return;
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            GameObject cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            _cube = cube.GetComponent<MeshFilter>().sharedMesh;
            _cylinder = cylinder.GetComponent<MeshFilter>().sharedMesh;
            _defaultMaterial = cube.GetComponent<MeshRenderer>().sharedMaterial;
            DestroyTemporary(cube);
            DestroyTemporary(cylinder);
        }

        static void DestroyTemporary(GameObject go)
        {
            if (Application.isPlaying) Object.Destroy(go);
            else Object.DestroyImmediate(go);
        }

        /// <summary>圓環網格：中心圓半徑 radius、管半徑 tube，躺在 XY 平面上。</summary>
        public static Mesh Torus(float radius, float tube, int segments, int tubeSegments)
        {
            var vertices = new Vector3[(segments + 1) * (tubeSegments + 1)];
            var normals = new Vector3[vertices.Length];
            var uv = new Vector2[vertices.Length];
            for (int i = 0; i <= segments; i++)
            {
                float u = (float)i / segments * Mathf.PI * 2f;
                var ring = new Vector3(Mathf.Cos(u), Mathf.Sin(u), 0f);
                for (int j = 0; j <= tubeSegments; j++)
                {
                    float v = (float)j / tubeSegments * Mathf.PI * 2f;
                    Vector3 normal = ring * Mathf.Cos(v) + Vector3.forward * Mathf.Sin(v);
                    int k = i * (tubeSegments + 1) + j;
                    vertices[k] = ring * radius + normal * tube;
                    normals[k] = normal;
                    uv[k] = new Vector2((float)i / segments, (float)j / tubeSegments);
                }
            }

            var triangles = new int[segments * tubeSegments * 6];
            int t = 0;
            for (int i = 0; i < segments; i++)
            {
                for (int j = 0; j < tubeSegments; j++)
                {
                    // Unity 以順時針為正面：這個順序讓面朝外（cross(b - a, a+1 - a) 指向圓環外側）
                    int a = i * (tubeSegments + 1) + j;
                    int b = (i + 1) * (tubeSegments + 1) + j;
                    triangles[t++] = a;
                    triangles[t++] = b;
                    triangles[t++] = a + 1;
                    triangles[t++] = b;
                    triangles[t++] = b + 1;
                    triangles[t++] = a + 1;
                }
            }

            var mesh = new Mesh { name = "StrapRing", vertices = vertices, normals = normals, uv = uv, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
