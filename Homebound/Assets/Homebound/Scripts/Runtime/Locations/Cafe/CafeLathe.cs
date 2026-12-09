using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 咖啡廳用的「車床」網格：把一條輪廓線（半徑、高度）繞著垂直的軸轉一圈，做出上下粗細不同的圓形零件
    /// （吊燈的燈罩、花盆、手沖壺、杯子），公寓的網格工具只有粗細固定的圓柱。
    /// 同一種材質的零件全部收集起來，最後合併成一個網格、一個 renderer（<see cref="Flush"/>）；沒有碰撞體。
    /// 建出來的網格登記到 <see cref="ApartmentOwnedAssets"/>，地點刪掉時一起釋放。
    /// </summary>
    public sealed class CafeLathe
    {
        sealed class Batch
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<Vector2> Uv = new List<Vector2>();
            public readonly List<int> Triangles = new List<int>();
        }

        readonly Dictionary<Material, Batch> _byMaterial = new Dictionary<Material, Batch>();
        readonly List<Material> _order = new List<Material>();
        readonly HashSet<Material> _noShadow = new HashSet<Material>();
        readonly ApartmentOwnedAssets _owned;

        public CafeLathe(ApartmentOwnedAssets owned)
        {
            _owned = owned;
        }

        /// <summary>這個材質的零件不投射陰影（發光的燈罩內側）。</summary>
        public void NoShadows(Material material)
        {
            _noShadow.Add(material);
        }

        Batch For(Material material)
        {
            if (!_byMaterial.TryGetValue(material, out Batch batch))
            {
                batch = new Batch();
                _byMaterial.Add(material, batch);
                _order.Add(material);
            }
            return batch;
        }

        /// <summary>
        /// 加一個旋轉體：origin 是輪廓線的原點（軸的底端），profile 是由下往上的（半徑, 高度）。
        /// 外側朝外；inside = true 時另外加一層朝內的面（開口的燈罩、杯子從裡面也看得到）。
        /// capBottom、capTop：把最下面、最上面那一圈封起來（平的圓面）。flatUv 有值時整個零件用調色盤上的同一個顏色。
        /// </summary>
        public void Add(Material material, Vector3 origin, IReadOnlyList<Vector2> profile, int segments = 20,
            bool inside = false, bool capBottom = false, bool capTop = false, Vector2? flatUv = null)
        {
            if (profile == null || profile.Count < 2) return;
            Batch b = For(material);
            AddSurface(b, origin, profile, segments, outward: true, flatUv);
            if (inside) AddSurface(b, origin, profile, segments, outward: false, flatUv);
            if (capBottom) AddCap(b, origin, profile[0], segments, up: false, flatUv);
            if (capTop) AddCap(b, origin, profile[profile.Count - 1], segments, up: true, flatUv);
        }

        static void AddSurface(Batch b, Vector3 origin, IReadOnlyList<Vector2> profile, int segments, bool outward, Vector2? flatUv)
        {
            int rings = profile.Count;
            int start = b.Vertices.Count;
            float sign = outward ? 1f : -1f;
            for (int r = 0; r < rings; r++)
            {
                // 輪廓線在這一點的方向（前後兩段的平均），轉 90 度就是法線在（半徑, 高度）平面上的方向
                Vector2 previous = profile[Mathf.Max(0, r - 1)];
                Vector2 next = profile[Mathf.Min(rings - 1, r + 1)];
                Vector2 tangent = (next - previous).normalized;
                var normal2 = new Vector2(tangent.y, -tangent.x) * sign;
                for (int i = 0; i <= segments; i++)
                {
                    float angle = (float)i / segments * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    b.Vertices.Add(origin + dir * profile[r].x + Vector3.up * profile[r].y);
                    b.Normals.Add((dir * normal2.x + Vector3.up * normal2.y).normalized);
                    b.Uv.Add(flatUv ?? new Vector2(angle * profile[r].x, profile[r].y));
                }
            }
            int stride = segments + 1;
            for (int r = 0; r < rings - 1; r++)
            {
                for (int i = 0; i < segments; i++)
                {
                    int a = start + r * stride + i, c = a + stride;
                    // 下 i、上 i、上 i+1、下 i+1：從外面看是順時針（Unity 的正面）；朝內的面反過來
                    if (outward)
                    {
                        b.Triangles.Add(a); b.Triangles.Add(c); b.Triangles.Add(c + 1);
                        b.Triangles.Add(a); b.Triangles.Add(c + 1); b.Triangles.Add(a + 1);
                    }
                    else
                    {
                        b.Triangles.Add(a); b.Triangles.Add(c + 1); b.Triangles.Add(c);
                        b.Triangles.Add(a); b.Triangles.Add(a + 1); b.Triangles.Add(c + 1);
                    }
                }
            }
        }

        static void AddCap(Batch b, Vector3 origin, Vector2 ring, int segments, bool up, Vector2? flatUv)
        {
            Vector3 center = origin + Vector3.up * ring.y;
            Vector3 normal = up ? Vector3.up : Vector3.down;
            int c = b.Vertices.Count;
            b.Vertices.Add(center);
            b.Normals.Add(normal);
            b.Uv.Add(flatUv ?? Vector2.zero);
            for (int i = 0; i <= segments; i++)
            {
                float angle = (float)i / segments * Mathf.PI * 2f;
                var offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * ring.x;
                b.Vertices.Add(center + offset);
                b.Normals.Add(normal);
                b.Uv.Add(flatUv ?? new Vector2(offset.x, offset.z));
            }
            for (int i = 0; i < segments; i++)
            {
                int p0 = c + 1 + i, p1 = p0 + 1;
                b.Triangles.Add(c);
                if (up)
                {
                    b.Triangles.Add(p1); b.Triangles.Add(p0);
                }
                else
                {
                    b.Triangles.Add(p0); b.Triangles.Add(p1);
                }
            }
        }

        /// <summary>把收集到的零件建成物件（每種材質一個），放在 parent 底下的 groupName 群組，然後清空。</summary>
        public Transform Flush(Transform parent, string groupName)
        {
            Transform group = ApartmentParts.Group(parent, groupName);
            foreach (Material material in _order)
            {
                Batch batch = _byMaterial[material];
                if (batch.Vertices.Count == 0) continue;
                var mesh = new Mesh { name = groupName + "_" + material.name };
                if (batch.Vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(batch.Vertices);
                mesh.SetNormals(batch.Normals);
                mesh.SetUVs(0, batch.Uv);
                mesh.SetTriangles(batch.Triangles, 0);
                mesh.RecalculateBounds();
                _owned.Add(mesh);
                var go = new GameObject(material.name);
                go.transform.SetParent(group, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                if (_noShadow.Contains(material)) renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            _byMaterial.Clear();
            _order.Clear();
            return group;
        }
    }
}
