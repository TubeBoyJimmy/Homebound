using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 建電玩場所時收集零件（做法同 <see cref="ApartmentParts"/>）：
    /// <list type="bullet">
    /// <item>裝飾零件依材質合併：每種材質最後只有一個網格、一個 renderer（<see cref="Flush"/>）。十台夾娃娃機的機身、玻璃、獎品都這樣合併。</item>
    /// <item>之後要動、要玩的東西（活動點那一台的爪子、軌道、獎品、搖桿、按鈕）是自己的物件（<see cref="Single"/>）。</item>
    /// <item>碰撞體另外用不可見的方塊（<see cref="ApartmentParts.Solid"/>），名字就是共通檢查報告裡的名字。</item>
    /// </list>
    /// 建出來的網格都登記到 <see cref="ApartmentOwnedAssets"/>，地點刪掉時一起釋放。
    /// </summary>
    public sealed class ArcadeParts
    {
        readonly Dictionary<Material, ArcadeMeshBuilder> _byMaterial = new Dictionary<Material, ArcadeMeshBuilder>();
        readonly List<Material> _order = new List<Material>();
        readonly HashSet<Material> _noShadow = new HashSet<Material>();
        readonly ApartmentOwnedAssets _owned;

        public ArcadeParts(ApartmentOwnedAssets owned)
        {
            _owned = owned;
        }

        public ApartmentOwnedAssets Owned => _owned;

        public ArcadeMeshBuilder For(Material material)
        {
            if (!_byMaterial.TryGetValue(material, out ArcadeMeshBuilder builder))
            {
                builder = new ArcadeMeshBuilder();
                _byMaterial.Add(material, builder);
                _order.Add(material);
            }
            return builder;
        }

        /// <summary>這個材質的零件不投射陰影（發光的面、玻璃、細小的東西）。</summary>
        public void NoShadows(Material material)
        {
            _noShadow.Add(material);
        }

        public bool CastsShadows(Material material) => !_noShadow.Contains(material);

        public void Box(Material material, Vector3 center, Vector3 size, Quaternion? rotation = null, Vector2? flatUv = null)
        {
            For(material).AddBox(center, rotation ?? Quaternion.identity, size, 1f, flatUv);
        }

        public void BoxMinMax(Material material, float x0, float x1, float y0, float y1, float z0, float z1, Vector2? flatUv = null)
        {
            For(material).AddBoxMinMax(x0, x1, y0, y1, z0, z1, flatUv);
        }

        public void Rod(Material material, Vector3 a, Vector3 b, float radius, int segments = 10, Vector2? flatUv = null)
        {
            For(material).AddCylinder(a, b, radius, radius, segments, true, true, flatUv);
        }

        public void Quad(Material material, Vector3 center, Vector3 normal, Vector2 size, Rect uvRect, Vector3? up = null)
        {
            For(material).AddQuad(center, normal, size, uvRect, up);
        }

        /// <summary>把收集到的零件建成物件（每種材質一個），放在 parent 底下的 groupName 群組，然後清空。</summary>
        public Transform Flush(Transform parent, string groupName)
        {
            Transform group = ApartmentParts.Group(parent, groupName);
            foreach (Material material in _order)
            {
                ArcadeMeshBuilder builder = _byMaterial[material];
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

        /// <summary>
        /// 自己一個物件的零件：用 build 在「物件自己的座標」裡畫好網格，掛在 parent 底下、放在 localPosition／localRotation。
        /// 網格登記給 owned（地點刪掉時釋放）。castShadows = false 時不投影子。
        /// </summary>
        public static GameObject Single(ApartmentOwnedAssets owned, Transform parent, string name, Material material,
            Vector3 localPosition, Quaternion localRotation, System.Action<ArcadeMeshBuilder> build, bool castShadows = true)
        {
            var builder = new ArcadeMeshBuilder();
            build(builder);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = localRotation;
            if (builder.VertexCount > 0)
            {
                Mesh mesh = owned.Add(builder.Build("Arcade_" + name));
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                if (!castShadows) renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            return go;
        }

        /// <summary>空的物件（之後的玩法要用的位置、樞紐）。</summary>
        public static Transform Pivot(Transform parent, string name, Vector3 localPosition, Quaternion localRotation)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = localRotation;
            return go.transform;
        }
    }
}
