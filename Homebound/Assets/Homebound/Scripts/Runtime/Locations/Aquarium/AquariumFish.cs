using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using S = Homebound.Runtime.Locations.AquariumSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 水族館的魚和水母（便宜的做法，之後要在 VR 頭盔裡跑）：
    /// <list type="bullet">
    /// <item>沙丁魚群：<see cref="AquariumSpec.SardineCount"/> 條魚合成一個網格、一個 Renderer、一次繪製；每條魚怎麼繞、怎麼擺尾都在頂點著色器裡算，
    /// CPU 每幀只給魚群的中心和形狀。不是一條魚一個 GameObject。</item>
    /// <item>大的動物（鯊魚 2、魟魚 2、海龜 2）：各是一個物件，沿著封閉的路線游（<see cref="AquariumSwimmer"/> 每幀設定位置和方向），
    /// 身體的擺動在著色器裡算。</item>
    /// <item>水母：七個水母水槽的水母合成一個網格、一次繪製，開合和上下漂都在著色器裡。</item>
    /// <item>小魚缸的小魚（收尾的走廊）：四個魚缸的小魚合成一個網格、一次繪製（魚群的算法，每一群繞著自己的魚缸）。只是背景，沒有 FishMarker。</item>
    /// <item>FishMarker（合約）：魚群的中心一個、每隻大動物身上一個、每個水母水槽一個（跟著整群上下漂）。</item>
    /// </list>
    /// 魚的 Renderer 全部不投影子、不收影子、不用光探針和反射探針。全部的魚加起來是 9 個 Renderer（9 次繪製，加上深度預先繪製時每個不透明的再多一次）。
    /// </summary>
    public static class AquariumFish
    {
        public const string GroupName = "Fish";
        public const string SchoolRendererName = "沙丁魚群（網格）";
        public const string JellyRendererName = "水母（網格）";
        public const string ReefRendererName = "小魚缸的小魚（網格）";

        public static AquariumSwimmer Build(Transform root, ApartmentOwnedAssets owned, AquariumMaterials m, System.Random random)
        {
            Transform group = ApartmentParts.Group(root, GroupName);
            var swimmer = group.gameObject.AddComponent<AquariumSwimmer>();

            // 沙丁魚群：一個網格（放在原點不動，著色器直接算出每條魚的世界座標）、中心的標記
            Mesh school = AquariumFishMeshes.School(owned, random, S.SardineCount);
            Renderer(group, SchoolRendererName, school, m.School);
            Transform schoolMarker = Marker(group, S.SardinesName, S.SardinesId, S.SardinesName, S.SchoolGazeRadius);
            swimmer.SetSchool(m.School, schoolMarker);

            // 大的動物：同一種共用一個網格，各自一個材質（擺動的相位不同）
            Mesh shark = null, ray = null, turtle = null;
            int sharks = 0, rays = 0, turtles = 0;
            foreach (S.Animal animal in S.Animals)
            {
                Mesh mesh;
                Material material;
                string name;
                switch (animal.Id)
                {
                    case S.SharkId:
                        if (shark == null) shark = AquariumFishMeshes.Shark(owned, "AquariumShark");
                        mesh = shark;
                        material = m.Sharks[sharks];
                        name = $"{S.SharkName} {++sharks}";
                        break;
                    case S.RayId:
                        if (ray == null) ray = AquariumFishMeshes.Ray(owned, "AquariumRay");
                        mesh = ray;
                        material = m.Rays[rays];
                        name = $"{S.RayName} {++rays}";
                        break;
                    default:
                        if (turtle == null) turtle = AquariumFishMeshes.Turtle(owned, "AquariumTurtle");
                        mesh = turtle;
                        material = m.Turtles[turtles];
                        name = $"{S.TurtleName} {++turtles}";
                        break;
                }
                GameObject go = Renderer(group, name, mesh, material);
                go.AddComponent<FishMarker>().Configure(animal.Id, animal.Name, animal.GazeRadius);
                swimmer.AddAnimal(go.transform, animal.Loop);
            }

            // 水母：所有水母水槽的一個網格；每個水槽一個標記（跟著整群上下漂）
            Mesh jellies = AquariumFishMeshes.Jellyfish(owned, random, null);
            Renderer(group, JellyRendererName, jellies, m.Jelly);
            foreach (S.JellyTank tank in S.JellyTanks)
            {
                float gaze = tank.IsColumn ? Mathf.Max(S.JellyGazeRadius, tank.Radius) : Mathf.Max(tank.Water.size.x, tank.Water.size.z) / 2f;
                Transform marker = Marker(group, tank.Name + "的水母", S.JellyfishId, S.JellyfishName, gaze);
                swimmer.AddJellyGroup(marker, tank.Center, tank.DriftPhase);
            }

            // 小魚缸的小魚（收尾的走廊）：一個網格；材質的魚群中心固定（每一群的中心在 uv2），游動的時間是全域的
            Renderer(group, ReefRendererName, AquariumFishMeshes.ReefSchools(owned, random), m.ReefFish);

            swimmer.Advance(0f);
            return swimmer;
        }

        static GameObject Renderer(Transform parent, string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.allowOcclusionWhenDynamic = false;
            return go;
        }

        static Transform Marker(Transform parent, string name, string speciesId, string displayName, float gazeRadius)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<FishMarker>().Configure(speciesId, displayName, gazeRadius);
            return go.transform;
        }

        /// <summary>這個地點裡所有魚的 Renderer（魚群、大動物、水母）：量效能、檢查繪製數用。</summary>
        public static List<Renderer> Renderers(Transform root)
        {
            var list = new List<Renderer>();
            Transform group = root.Find(GroupName);
            if (group != null) list.AddRange(group.GetComponentsInChildren<Renderer>(true));
            return list;
        }
    }
}
