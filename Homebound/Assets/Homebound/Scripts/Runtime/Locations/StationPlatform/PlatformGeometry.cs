using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 月台用的合併網格：同一組（例如「軌道」）、同一個材質的方塊、圓柱、斜板全部合併成一個網格，
    /// 上千個零件也只有幾十個物件（和 WindowScenery 一樣的做法）。
    /// 只有可以互動的東西（座位、按鈕）和會動的東西（時鐘的指針）是獨立的物件；碰撞體另外放（見 <see cref="PlatformParts"/>）。
    /// </summary>
    public sealed class PlatformBatch
    {
        readonly Dictionary<(string group, Material material), PlatformMesh> _meshes = new Dictionary<(string, Material), PlatformMesh>();
        readonly List<(string group, Material material)> _order = new List<(string, Material)>();

        /// <summary>取得某一組、某個材質的網格（沒有就新建）。</summary>
        public PlatformMesh Get(string group, Material material)
        {
            var key = (group, material);
            if (!_meshes.TryGetValue(key, out PlatformMesh mesh))
            {
                mesh = new PlatformMesh();
                _meshes.Add(key, mesh);
                _order.Add(key);
            }
            return mesh;
        }

        /// <summary>
        /// 把所有網格變成物件：每一組一個子物件，底下每個材質一個網格。建出來的網格會加進 owned
        /// （地點刪掉時由 <see cref="PlatformOwnedAssets"/> 一起釋放）。回傳建立的 renderer 數量。
        /// </summary>
        public int Flush(Transform parent, List<Object> owned)
        {
            var groups = new Dictionary<string, Transform>();
            int count = 0;
            foreach ((string group, Material material) in _order)
            {
                PlatformMesh data = _meshes[(group, material)];
                if (data.VertexCount == 0) continue;
                if (!groups.TryGetValue(group, out Transform g))
                {
                    g = new GameObject(group).transform;
                    g.SetParent(parent, false);
                    groups.Add(group, g);
                }
                var go = new GameObject(group + "_" + material.name);
                go.transform.SetParent(g, false);
                Mesh mesh = data.ToMesh(go.name);
                owned?.Add(mesh);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                count++;
            }
            _meshes.Clear();
            _order.Clear();
            return count;
        }
    }

    /// <summary>
    /// 一個合併中的網格。UV 有兩種：給 uvPerMeter 時用世界座標投影（每公尺幾格，相鄰的方塊接得起來），
    /// 不給時每一面都是 0–1（招牌、貼紙）。
    /// </summary>
    public sealed class PlatformMesh
    {
        readonly List<Vector3> _vertices = new List<Vector3>();
        readonly List<Vector3> _normals = new List<Vector3>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<int> _triangles = new List<int>();

        public int VertexCount => _vertices.Count;

        /// <summary>方塊的六個面（本地座標），可以只畫其中幾面（看不到的面省掉）。</summary>
        [Flags]
        public enum Faces
        {
            None = 0,
            Right = 1,
            Left = 2,
            Top = 4,
            Bottom = 8,
            Front = 16,
            Back = 32,
            All = 63,
            NoBottom = All & ~Bottom,
        }

        static readonly (Faces face, Vector3 normal, Vector3 up)[] BoxFaces =
        {
            (Faces.Right, Vector3.right, Vector3.up),
            (Faces.Left, Vector3.left, Vector3.up),
            (Faces.Front, Vector3.forward, Vector3.up),
            (Faces.Back, Vector3.back, Vector3.up),
            (Faces.Top, Vector3.up, Vector3.forward),
            (Faces.Bottom, Vector3.down, Vector3.forward),
        };

        /// <summary>和軸對齊的方塊。</summary>
        public void AddBox(Vector3 center, Vector3 size, Vector2? uvPerMeter = null, Faces faces = Faces.All)
        {
            AddBox(center, size, Quaternion.identity, uvPerMeter, faces);
        }

        /// <summary>旋轉過的方塊：size 是本地尺寸，繞 center 旋轉。uvOffset 加在世界座標投影的 UV 上（例如每棟大樓的窗戶從不同的格子開始）。</summary>
        public void AddBox(Vector3 center, Vector3 size, Quaternion rotation, Vector2? uvPerMeter = null, Faces faces = Faces.All, Vector2 uvOffset = default)
        {
            Vector3 half = size / 2f;
            foreach ((Faces face, Vector3 n, Vector3 u) in BoxFaces)
            {
                if ((faces & face) == 0) continue;
                Vector3 r = Vector3.Cross(u, -n);
                Vector3 faceCenter = Vector3.Scale(n, half);
                Vector3 rv = r * Mathf.Abs(Vector3.Dot(half, r));
                Vector3 uv = u * Mathf.Abs(Vector3.Dot(half, u));
                Vector3[] corners =
                {
                    center + rotation * (faceCenter - rv - uv),
                    center + rotation * (faceCenter + rv - uv),
                    center + rotation * (faceCenter + rv + uv),
                    center + rotation * (faceCenter - rv + uv),
                };
                Vector3 worldNormal = rotation * n;
                Vector3 worldRight = rotation * r;
                Vector3 worldUp = rotation * u;
                Vector2[] uvs = new Vector2[4];
                if (uvPerMeter.HasValue)
                {
                    for (int k = 0; k < 4; k++)
                        uvs[k] = new Vector2(Vector3.Dot(corners[k], worldRight) * uvPerMeter.Value.x, Vector3.Dot(corners[k], worldUp) * uvPerMeter.Value.y) + uvOffset;
                }
                else
                {
                    uvs[0] = new Vector2(0f, 0f);
                    uvs[1] = new Vector2(1f, 0f);
                    uvs[2] = new Vector2(1f, 1f);
                    uvs[3] = new Vector2(0f, 1f);
                }
                AddQuadVertices(corners, worldNormal, uvs);
            }
        }

        /// <summary>從 a 到 b 的方形桿件（斜撐、扶手、電線）：截面 width × height，height 的方向盡量對齊 upHint。</summary>
        public void AddBeam(Vector3 a, Vector3 b, float width, float height, Vector3 upHint, Vector2? uvPerMeter = null, Faces faces = Faces.All)
        {
            Vector3 along = b - a;
            float length = along.magnitude;
            if (length < 1e-5f) return;
            Vector3 forward = along / length;
            Vector3 up = Vector3.ProjectOnPlane(upHint, forward);
            if (up.sqrMagnitude < 1e-6f) up = Vector3.ProjectOnPlane(Mathf.Abs(forward.y) < 0.9f ? Vector3.up : Vector3.right, forward);
            Quaternion rotation = Quaternion.LookRotation(forward, up.normalized);
            AddBox((a + b) / 2f, new Vector3(width, height, length), rotation, uvPerMeter, faces);
        }

        /// <summary>單面四邊形（招牌面、貼紙）：center、朝外的法線、上方向、寬高、UV 範圍。從法線那一側看是正面。</summary>
        public void AddQuad(Vector3 center, Vector3 normal, Vector3 up, Vector2 size, Rect uvRect)
        {
            Vector3 n = normal.normalized;
            Vector3 u = Vector3.ProjectOnPlane(up, n).normalized;
            Vector3 r = Vector3.Cross(u, -n);
            Vector3 rv = r * (size.x / 2f);
            Vector3 uv = u * (size.y / 2f);
            Vector3[] corners = { center - rv - uv, center + rv - uv, center + rv + uv, center - rv + uv };
            Vector2[] uvs =
            {
                new Vector2(uvRect.xMin, uvRect.yMin), new Vector2(uvRect.xMax, uvRect.yMin),
                new Vector2(uvRect.xMax, uvRect.yMax), new Vector2(uvRect.xMin, uvRect.yMax),
            };
            AddQuadVertices(corners, n, uvs);
        }

        /// <summary>從 a 到 b 的圓柱（側面平滑），可以加兩端的蓋子。UV：u 繞圓周一圈 = 1，v 沿長度每公尺 1。</summary>
        public void AddCylinder(Vector3 a, Vector3 b, float radius, int segments, bool caps = true)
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
                _vertices.Add(a + n * radius);
                _normals.Add(n);
                _uv.Add(new Vector2((float)i / segments, 0f));
                _vertices.Add(b + n * radius);
                _normals.Add(n);
                _uv.Add(new Vector2((float)i / segments, length));
            }
            for (int i = 0; i < segments; i++)
            {
                int k = start + i * 2;
                // 從外面看順時針：(k, k+1, k+3)、(k, k+3, k+2)
                AddTriangleFacing(k, k + 1, k + 3, _normals[k]);
                AddTriangleFacing(k, k + 3, k + 2, _normals[k]);
            }
            if (!caps) return;
            foreach ((Vector3 c, Vector3 n) in new[] { (a, -axis), (b, axis) })
            {
                int center = _vertices.Count;
                _vertices.Add(c);
                _normals.Add(n);
                _uv.Add(new Vector2(0.5f, 0.5f));
                for (int i = 0; i <= segments; i++)
                {
                    float angle = (float)i / segments * Mathf.PI * 2f;
                    Vector3 dir = side * Mathf.Cos(angle) + side2 * Mathf.Sin(angle);
                    _vertices.Add(c + dir * radius);
                    _normals.Add(n);
                    _uv.Add(new Vector2(0.5f + Mathf.Cos(angle) * 0.5f, 0.5f + Mathf.Sin(angle) * 0.5f));
                }
                for (int i = 0; i < segments; i++) AddTriangleFacing(center, center + 1 + i, center + 2 + i, n);
            }
        }

        /// <summary>
        /// 彎成圓弧的圓管（手扶梯扶手在兩端繞回去的那一段）：圓心 center、圓弧所在平面的法線 axis，
        /// 從 startDir 開始繞 axis 轉 angleDegrees 度（正負決定方向），弧的半徑 radius、管的半徑 tube。
        /// </summary>
        public void AddArcTube(Vector3 center, Vector3 axis, Vector3 startDir, float radius, float tube, float angleDegrees, int segments, int tubeSegments)
        {
            Vector3 n = axis.normalized;
            Vector3 d0 = Vector3.ProjectOnPlane(startDir, n).normalized;
            int start = _vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                Vector3 dir = Quaternion.AngleAxis(angleDegrees * i / segments, n) * d0;
                Vector3 ring = center + dir * radius;
                for (int j = 0; j <= tubeSegments; j++)
                {
                    float phi = (float)j / tubeSegments * Mathf.PI * 2f;
                    Vector3 normal = dir * Mathf.Cos(phi) + n * Mathf.Sin(phi);
                    _vertices.Add(ring + normal * tube);
                    _normals.Add(normal);
                    _uv.Add(new Vector2((float)i / segments, (float)j / tubeSegments));
                }
            }
            for (int i = 0; i < segments; i++)
            {
                for (int j = 0; j < tubeSegments; j++)
                {
                    int a = start + i * (tubeSegments + 1) + j;
                    int b = a + tubeSegments + 1;
                    AddTriangleFacing(a, b, a + 1, _normals[a]);
                    AddTriangleFacing(b, b + 1, a + 1, _normals[b]);
                }
            }
        }

        /// <summary>
        /// 凸多邊形擠出成厚板：polygon 的點在 (uAxis, vAxis) 平面上（以 origin 為原點），沿 uAxis × vAxis 的方向厚 thickness（以平面為中心）。
        /// 用在樓梯井的側牆（上緣是斜的）、道碴的梯形斷面。
        /// </summary>
        public void AddPrism(Vector3 origin, Vector3 uAxis, Vector3 vAxis, IList<Vector2> polygon, float thickness, Vector2? uvPerMeter = null)
        {
            Vector3 n = Vector3.Cross(uAxis, vAxis).normalized;
            int count = polygon.Count;
            var front = new Vector3[count];
            var back = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                Vector3 p = origin + uAxis * polygon[i].x + vAxis * polygon[i].y;
                front[i] = p + n * (thickness / 2f);
                back[i] = p - n * (thickness / 2f);
            }
            Vector2 scale = uvPerMeter ?? Vector2.one;
            AddPolygon(front, n, uAxis, vAxis, scale);
            var reversed = new Vector3[count];
            for (int i = 0; i < count; i++) reversed[i] = back[count - 1 - i];
            AddPolygon(reversed, -n, uAxis, vAxis, scale);
            for (int i = 0; i < count; i++)
            {
                int j = (i + 1) % count;
                Vector3 edge = front[j] - front[i];
                Vector3 sideNormal = Vector3.Cross(edge, n).normalized;
                // 側面的法線要朝外：和多邊形中心的方向相反
                Vector3 mid = (front[i] + front[j]) / 2f;
                Vector3 centroid = Vector3.zero;
                foreach (Vector3 p in front) centroid += p;
                centroid /= count;
                if (Vector3.Dot(sideNormal, mid - centroid) < 0f) sideNormal = -sideNormal;
                float len = edge.magnitude;
                Vector3[] corners = { back[i], back[j], front[j], front[i] };
                Vector2[] uvs =
                {
                    new Vector2(0f, 0f), new Vector2(len * scale.x, 0f), new Vector2(len * scale.x, thickness * scale.y), new Vector2(0f, thickness * scale.y),
                };
                AddQuadVertices(corners, sideNormal, uvs);
            }
        }

        void AddPolygon(Vector3[] points, Vector3 normal, Vector3 uAxis, Vector3 vAxis, Vector2 scale)
        {
            int start = _vertices.Count;
            foreach (Vector3 p in points)
            {
                _vertices.Add(p);
                _normals.Add(normal);
                _uv.Add(new Vector2(Vector3.Dot(p, uAxis.normalized) * scale.x, Vector3.Dot(p, vAxis.normalized) * scale.y));
            }
            for (int i = 1; i < points.Length - 1; i++) AddTriangleFacing(start, start + i, start + i + 1, normal);
        }

        /// <summary>H 型鋼：從 a 到 b，翼板寬 flangeWidth、斷面高 depth；webDirection 是腹板的方向（兩片翼板沿這個方向分開）。</summary>
        public void AddHBeam(Vector3 a, Vector3 b, float depth, float flangeWidth, float flangeThickness, float webThickness, Vector3 webDirection, Vector2? uvPerMeter = null)
        {
            Vector3 along = b - a;
            float length = along.magnitude;
            if (length < 1e-5f) return;
            Vector3 forward = along / length;
            Vector3 web = Vector3.ProjectOnPlane(webDirection, forward).normalized;
            Quaternion rotation = Quaternion.LookRotation(forward, web);
            Vector3 mid = (a + b) / 2f;
            float flangeOffset = depth / 2f - flangeThickness / 2f;
            // 本地 y = 腹板方向：兩片翼板在 ±y，腹板在中間
            AddBox(mid + rotation * new Vector3(0f, flangeOffset, 0f), new Vector3(flangeWidth, flangeThickness, length), rotation, uvPerMeter);
            AddBox(mid + rotation * new Vector3(0f, -flangeOffset, 0f), new Vector3(flangeWidth, flangeThickness, length), rotation, uvPerMeter);
            AddBox(mid, new Vector3(webThickness, depth - 2f * flangeThickness, length), rotation, uvPerMeter, Faces.Right | Faces.Left);
        }

        void AddQuadVertices(Vector3[] corners, Vector3 normal, Vector2[] uvs)
        {
            int i = _vertices.Count;
            for (int k = 0; k < 4; k++)
            {
                _vertices.Add(corners[k]);
                _normals.Add(normal);
                _uv.Add(uvs[k]);
            }
            AddTriangleFacing(i, i + 1, i + 2, normal);
            AddTriangleFacing(i, i + 2, i + 3, normal);
        }

        /// <summary>
        /// 加一個三角形，順序自動調成「從 normal 那一側看是順時針」（Unity 的正面）。
        /// Unity 的正面三角形 (a, b, c) 滿足 cross(b - a, c - a) 指向法線那一側（內建 Quad 的第一個三角形就是這樣）。
        /// </summary>
        void AddTriangleFacing(int a, int b, int c, Vector3 normal)
        {
            Vector3 cross = Vector3.Cross(_vertices[b] - _vertices[a], _vertices[c] - _vertices[a]);
            _triangles.Add(a);
            if (Vector3.Dot(cross, normal) >= 0f)
            {
                _triangles.Add(b);
                _triangles.Add(c);
            }
            else
            {
                _triangles.Add(c);
                _triangles.Add(b);
            }
        }

        public Mesh ToMesh(string name)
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
    /// 地點建出來的網格和後製設定：地點（root）刪掉時一起刪掉。執行時用程式建的 Mesh、ScriptableObject 不屬於任何場景，
    /// 不刪的話每進一次月台就多一份（約 5 MB）。材質和貼圖有快取（<see cref="PlatformMaterials.Create"/>），不在這裡刪。
    /// </summary>
    public sealed class PlatformOwnedAssets : MonoBehaviour
    {
        readonly List<Object> _assets = new List<Object>();

        public IReadOnlyList<Object> Assets => _assets;

        public void Add(IEnumerable<Object> assets)
        {
            foreach (Object a in assets)
                if (a != null) _assets.Add(a);
        }

        void OnDestroy()
        {
            foreach (Object a in _assets)
            {
                if (a == null) continue;
                if (Application.isPlaying) Destroy(a);
                else DestroyImmediate(a);
            }
            _assets.Clear();
        }
    }

    /// <summary>獨立物件的小工具：可以互動的方塊、只有碰撞體的實心物件、分組。</summary>
    public static class PlatformParts
    {
        public static Transform Group(Transform parent, string name)
        {
            Transform group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        /// <summary>一個看得到的方塊（有自己的物件，例如座墊、按鈕）。</summary>
        public static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Quaternion rotation, Material material, bool collider)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localRotation = rotation;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = CarMeshes.Cube;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            if (collider) go.AddComponent<BoxCollider>();
            return go;
        }

        /// <summary>
        /// 只有碰撞體的實心物件（柱子、牆、自動販賣機的機身）：看不到，但地點檢查（LocationAudit.FindWalkableInsideSolids）
        /// 用它確認可走範圍沒有穿過實心的東西。
        /// </summary>
        public static BoxCollider Solid(Transform parent, string name, Vector3 center, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            var collider = go.AddComponent<BoxCollider>();
            collider.size = size;
            return collider;
        }
    }
}
