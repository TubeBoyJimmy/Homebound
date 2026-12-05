using UnityEngine;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Characters
{
    /// <summary>
    /// 通勤包（深棕色手提包），坐著時放在大腿上。
    /// 這是通勤族常見的坐姿，也讓窄裙的下襬在公共場合不會從上往下被看見（R16，DESIGN.md §6 U12）。
    /// 只是裝飾，沒有碰撞體（準心對她時用的是她自己的膠囊）。
    /// </summary>
    public static class CommuterBag
    {
        public const float Width = 0.34f;
        public const float Height = 0.26f;
        public const float Depth = 0.11f;

        static Material _leather;

        public static GameObject Create(string name)
        {
            if (_leather == null)
            {
                _leather = new Material(CarMeshes.DefaultMaterial) { name = "BagLeather" };
                _leather.SetColor("_BaseColor", new Color(0.23f, 0.15f, 0.11f));
                _leather.SetFloat("_Smoothness", 0.45f);
            }

            var bag = new GameObject(name);
            Part(bag.transform, "Body", CarMeshes.Cube, Vector3.zero, new Vector3(Width, Height, Depth));
            Part(bag.transform, "Trim", CarMeshes.Cube, new Vector3(0f, Height / 2f - 0.03f, Depth / 2f + 0.004f), new Vector3(Width - 0.02f, 0.06f, 0.008f));
            // 兩條提把：用吊環的圓環網格，一半埋在包包裡，露出上半圈
            foreach (float z in new[] { -Depth / 2f + 0.02f, Depth / 2f - 0.02f })
                Part(bag.transform, "Handle", CarMeshes.StrapRing, new Vector3(0f, Height / 2f, z), new Vector3(1.3f, 1.1f, 0.6f));
            return bag;
        }

        static void Part(Transform parent, string name, Mesh mesh, Vector3 position, Vector3 scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = _leather;
        }
    }
}
