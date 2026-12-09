using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 建造海邊時各部分共用的東西（照公園的 <see cref="ParkContext"/> 的做法）：根物件、材質、合併網格（依材質和 96 公尺的區塊，
    /// 用 <see cref="HomeStreetMeshBuilder"/>；有法線貼圖的材質另外算切線）、碰撞體、燈光、自己產生的網格。
    /// <list type="bullet">
    /// <item>不會動的幾何都加進合併網格（<see cref="Mesh"/>），最後 <see cref="FlushMeshes"/> 一次變成物件，放在 <see cref="StaticGroupName"/> 底下。</item>
    /// <item>碰撞體放在 <see cref="SolidsGroupName"/> 底下的空物件上（沒有網格），只給準心和「可走範圍有沒有穿過實心的東西」的檢查用；
    /// 只有實心的東西（欄杆、長椅的椅背和扶手、燈柱、樹幹、流木）有碰撞體，裝飾品沒有。</item>
    /// <item>可以互動的東西（座位）是自己的物件，有自己的 Renderer 和碰撞體。</item>
    /// </list>
    /// 產生的網格加進 <see cref="Generated"/>，地點刪掉時一起刪掉。
    /// </summary>
    public sealed class BeachContext
    {
        public const string StaticGroupName = "Static";
        public const string SolidsGroupName = "Solids";
        public const string SeatsGroupName = "Seats";
        public const string ObjectsGroupName = "Objects";
        public const string LightingGroupName = "Lighting";

        public readonly Transform Root;
        public readonly BeachMaterials M;
        public readonly BeachTimeOfDay Time;
        public readonly int Seed;
        public readonly List<Object> Generated;
        public readonly Transform Static;
        public readonly Transform Solids;
        public readonly Transform Seats;
        public readonly Transform Objects;
        public readonly Transform Lights;
        readonly Dictionary<(Material, int, int), HomeStreetMeshBuilder> _builders = new Dictionary<(Material, int, int), HomeStreetMeshBuilder>();
        readonly List<(Material, int, int)> _order = new List<(Material, int, int)>();
        readonly List<Light> _lights = new List<Light>();

        /// <summary>合併網格的區塊：96 公尺見方，往西錯開 48 公尺（步道、沙地、展望台都在同一塊；遠的海岸、遠景在別塊，還能被視錐剔除）。</summary>
        public const float ChunkSize = 96f;
        static readonly Vector3 ChunkOffset = new Vector3(48f, 0f, 48f);

        public IReadOnlyList<Light> RealtimeLights => _lights;

        public BeachContext(Transform root, BeachMaterials materials, BeachTimeOfDay time, int seed, List<Object> generated)
        {
            Root = root;
            M = materials;
            Time = time;
            Seed = seed;
            Generated = generated;
            Static = Group(root, StaticGroupName);
            Solids = Group(root, SolidsGroupName);
            Seats = Group(root, SeatsGroupName);
            Objects = Group(root, ObjectsGroupName);
            Lights = Group(root, LightingGroupName);
        }

        public static Transform Group(Transform parent, string name)
        {
            Transform group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        /// <summary>這種材質、在 at 附近的合併網格（不會動的幾何都加在這裡）。</summary>
        public HomeStreetMeshBuilder Mesh(Material material, Vector3 at)
        {
            Vector3 p = at + ChunkOffset;
            var key = (material, Mathf.FloorToInt(p.x / ChunkSize), Mathf.FloorToInt(p.z / ChunkSize));
            if (!_builders.TryGetValue(key, out HomeStreetMeshBuilder builder))
            {
                builder = new HomeStreetMeshBuilder();
                _builders.Add(key, builder);
                _order.Add(key);
            }
            return builder;
        }

        /// <summary>把合併網格變成物件（全部加完之後呼叫一次）：有法線貼圖的材質算切線；地面、遠景、細的東西不投影。</summary>
        public void FlushMeshes()
        {
            foreach (var key in _order)
            {
                HomeStreetMeshBuilder builder = _builders[key];
                if (builder.VertexCount == 0) continue;
                (Material material, int cx, int cz) = key;
                string name = $"{material.name} ({cx},{cz})";
                Mesh mesh = builder.Build(name);
                if (M.NeedsTangents.Contains(material)) mesh.RecalculateTangents();
                AddRenderer(Static, name, mesh, material, M.CastsShadows(material));
            }
            _builders.Clear();
            _order.Clear();
        }

        /// <summary>一個自己產生的網格變成一個不動的物件（登記網格，地點刪掉時一起刪）。</summary>
        public MeshRenderer AddRenderer(Transform parent, string name, Mesh mesh, Material material, bool castShadows)
        {
            Generated.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return renderer;
        }

        // ---- 碰撞體 ----

        /// <summary>方塊碰撞體：世界座標的中心、大小、旋轉。</summary>
        public GameObject Solid(string name, Vector3 center, Vector3 size, Quaternion? rotation = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Solids, false);
            go.transform.SetPositionAndRotation(center, rotation ?? Quaternion.identity);
            go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        /// <summary>方塊碰撞體：frame 裡的中心和大小。</summary>
        public GameObject Solid(string name, Matrix4x4 frame, Vector3 center, Vector3 size)
        {
            return Solid(name, frame.MultiplyPoint3x4(center), size, frame.rotation);
        }

        /// <summary>直立的圓柱碰撞體（燈柱、樹幹）：底部中心、高、半徑。</summary>
        public GameObject PoleSolid(string name, Vector3 bottom, float height, float radius)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Solids, false);
            go.transform.position = bottom + Vector3.up * (height / 2f);
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.direction = 1;
            capsule.height = Mathf.Max(height, 2f * radius);
            capsule.radius = radius;
            return go;
        }

        /// <summary>單獨的方塊（內建的方塊網格，靠縮放決定大小）：座位用。</summary>
        public static GameObject Part(Transform parent, string name, Vector3 center, Vector3 size, Quaternion rotation, Material material, bool collider, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(center, rotation);
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = CarMeshes.Cube;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (collider) go.AddComponent<BoxCollider>();
            return go;
        }

        // ---- 燈光 ----

        /// <summary>方向光（陽光）。</summary>
        public Light Directional(string name, Quaternion rotation, float intensity, Color color, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Lights, false);
            go.transform.rotation = rotation;
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            if (shadows) light.shadowStrength = 0.92f;
            _lights.Add(light);
            return light;
        }

        /// <summary>聚光燈（不投影）：補光。</summary>
        public Light Spot(string name, Vector3 position, Vector3 direction, float range, float outerAngle, float innerAngle, float intensity, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Lights, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.spotAngle = outerAngle;
            light.innerSpotAngle = innerAngle;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.ForcePixel;
            _lights.Add(light);
            return light;
        }

        /// <summary>點光源（不投影）：日落之後的路燈。</summary>
        public Light Point(string name, Vector3 position, float range, float intensity, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Lights, false);
            go.transform.position = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.ForcePixel;
            _lights.Add(light);
            return light;
        }

        /// <summary>陽光的陰影偏移（不用管線的預設值：太陽很低時，地面、木棧道才不會出現一條一條的陰影雜紋）。</summary>
        public static void SetShadowBias(Light light, float depthBias, float normalBias)
        {
            light.shadowBias = depthBias;
            light.shadowNormalBias = normalBias;
            UniversalAdditionalLightData data = light.GetUniversalAdditionalLightData();
            if (data != null) data.usePipelineSettings = false;
        }
    }
}
