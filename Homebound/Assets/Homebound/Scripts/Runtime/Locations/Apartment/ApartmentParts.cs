using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 建公寓地點時收集零件。
    /// <list type="bullet">
    /// <item>裝飾零件（牆、家具、小東西）依材質合併：每種材質最後只有一個網格、一個 renderer（<see cref="Flush"/>）。</item>
    /// <item>碰撞體另外用不可見的方塊（<see cref="Solid"/>），名字就是共通檢查報告裡會看到的名字（例如「床」）。</item>
    /// <item>可以互動的東西（按鈕、座位、扶手、開關）一定要是自己的物件（<see cref="Object3D"/>）：
    /// PressButton、GrabHandle 用自己的 Renderer 閃色；SeatSpot 用自己的縮放算座面高度。</item>
    /// </list>
    /// 建出來的網格都登記到 <see cref="ApartmentOwnedAssets"/>，地點刪掉時一起釋放。
    /// </summary>
    public sealed class ApartmentParts
    {
        readonly Dictionary<Material, ApartmentMeshBuilder> _byMaterial = new Dictionary<Material, ApartmentMeshBuilder>();
        readonly List<Material> _order = new List<Material>();
        readonly HashSet<Material> _noShadow = new HashSet<Material>();
        readonly ApartmentOwnedAssets _owned;

        public ApartmentParts(ApartmentOwnedAssets owned)
        {
            _owned = owned;
        }

        public ApartmentMeshBuilder For(Material material)
        {
            if (!_byMaterial.TryGetValue(material, out ApartmentMeshBuilder builder))
            {
                builder = new ApartmentMeshBuilder();
                _byMaterial.Add(material, builder);
                _order.Add(material);
            }
            return builder;
        }

        /// <summary>這個材質的零件不投射陰影（發光的燈罩、靠近燈的零件：避免擋住自己的光）。</summary>
        public void NoShadows(Material material)
        {
            _noShadow.Add(material);
        }

        public void Box(Material material, Vector3 center, Vector3 size, float uvScale = 1f)
        {
            For(material).AddBox(center, Quaternion.identity, size, uvScale);
        }

        public void Box(Material material, Vector3 center, Vector3 size, Quaternion rotation, float uvScale = 1f)
        {
            For(material).AddBox(center, rotation, size, uvScale);
        }

        /// <summary>只用調色盤上一個顏色的方塊（書、小東西）。</summary>
        public void PaletteBox(Material palette, Vector3 center, Vector3 size, Vector2 paletteUv, Quaternion? rotation = null)
        {
            For(palette).AddBox(center, rotation ?? Quaternion.identity, size, 1f, paletteUv);
        }

        public void Rod(Material material, Vector3 a, Vector3 b, float radius, int segments = 12, bool caps = true)
        {
            For(material).AddCylinder(a, b, radius, segments, caps);
        }

        /// <summary>圓盤：中心、法線方向、半徑、厚度。</summary>
        public void Disc(Material material, Vector3 center, Vector3 normal, float radius, float thickness, int segments = 24)
        {
            Vector3 n = normal.normalized * (thickness / 2f);
            For(material).AddCylinder(center - n, center + n, radius, segments);
        }

        public void Quad(Material material, Vector3 center, Vector3 normal, Vector2 size, Rect uvRect, Vector3? up = null)
        {
            For(material).AddQuad(center, normal, size, uvRect, up);
        }

        /// <summary>把收集到的零件建成物件（每種材質一個），放在 parent 底下的 groupName 群組，然後清空。</summary>
        public Transform Flush(Transform parent, string groupName)
        {
            Transform group = Group(parent, groupName);
            foreach (Material material in _order)
            {
                ApartmentMeshBuilder builder = _byMaterial[material];
                if (builder.VertexCount == 0) continue;
                Mesh mesh = _owned.Add(builder.Build(groupName + "_" + material.name));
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

        // ---- 單獨的物件（可以互動的東西、碰撞體） ----

        public static Transform Group(Transform parent, string name)
        {
            Transform group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        /// <summary>
        /// 不可見的實心方塊（只有碰撞體）：牆、家具的本體。準心會被它擋住，共通檢查也用它判斷可走範圍有沒有穿過家具。
        /// </summary>
        public static GameObject Solid(Transform parent, string name, Vector3 center, Vector3 size, Quaternion? rotation = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localRotation = rotation ?? Quaternion.identity;
            go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        /// <summary>
        /// 自己一個物件的零件（不合併）：用內建的方塊或圓柱網格，靠縮放決定大小。
        /// 可以互動的東西用這個（它們用自己的 Renderer 閃色、用自己的縮放算座面高度）。
        /// </summary>
        public static GameObject Object3D(Transform parent, string name, Mesh mesh, Vector3 center, Vector3 scale, Quaternion rotation, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }
    }
}
