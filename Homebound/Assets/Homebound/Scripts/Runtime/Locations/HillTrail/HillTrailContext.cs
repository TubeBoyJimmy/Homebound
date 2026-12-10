using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 建造山上的步道時各部分共用的東西（照公園的 <see cref="ParkContext"/> 的做法）：
    /// <list type="bullet">
    /// <item>不會動的人造物（平台、涼亭、長椅、路標）用 URP Lit，依材質和 64 公尺的區塊合併（<see cref="HomeStreetBatches"/>），放在 <see cref="StaticGroupName"/> 底下。</item>
    /// <item>自然物（樹、草、地面）和遠景用 Homebound/Hill Nature，依材質和區塊合併（<see cref="HillTrailNatureBatches"/>），放在 <see cref="NatureGroupName"/> 底下；
    /// 遠景用很大的區塊（一種材質一兩個網格），放在 <see cref="PanoramaGroupName"/> 底下。</item>
    /// <item>碰撞體放在 <see cref="SolidsGroupName"/> 底下的空物件上（沒有網格），只給準心和「可走範圍有沒有穿過實心的東西」的檢查用：
    /// 只有實心的東西（樹幹、涼亭的柱子、桌子、長椅、欄杆、方位盤、路標）有碰撞體。</item>
    /// <item>可以互動的東西（座位）是自己的物件，有自己的 Renderer 和碰撞體。</item>
    /// </list>
    /// 產生的網格加進 <see cref="Generated"/>，地點刪掉時一起刪掉。
    /// </summary>
    public sealed class HillTrailContext
    {
        public const string StaticGroupName = "Static";
        public const string NatureGroupName = "Nature";
        public const string PanoramaGroupName = "Panorama";
        public const string SolidsGroupName = "Solids";
        public const string SeatsGroupName = "Seats";
        public const string ObjectsGroupName = "Objects";
        public const string LightingGroupName = "Lighting";

        public readonly Transform Root;
        public readonly HillTrailMaterials M;
        public readonly int Seed;
        public readonly List<Object> Generated;
        public readonly Transform Solids;
        public readonly Transform Seats;
        public readonly Transform Objects;
        public readonly Transform Lights;
        public readonly Transform Panorama;
        readonly Transform _static;
        readonly Transform _nature;
        readonly HomeStreetBatches _lit = new HomeStreetBatches();
        readonly HillTrailNatureBatches _natureBatches = new HillTrailNatureBatches(64f);
        readonly HillTrailNatureBatches _far = new HillTrailNatureBatches(4000f);
        readonly List<Light> _lights = new List<Light>();

        public IReadOnlyList<Light> RealtimeLights => _lights;

        public HillTrailContext(Transform root, HillTrailMaterials materials, int seed, List<Object> generated)
        {
            Root = root;
            M = materials;
            Seed = seed;
            Generated = generated;
            _static = Group(root, StaticGroupName);
            _nature = Group(root, NatureGroupName);
            Panorama = Group(root, PanoramaGroupName);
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

        /// <summary>
        /// 合併網格的區塊（64 公尺見方）錯開這麼多：步道（x 在 ±7、z 在 −5 到 52）整段落在同一個區塊裡，每種材質只有一個網格；
        /// 稜線兩側的斜坡在別的區塊（還能被視錐剔除）。
        /// </summary>
        static readonly Vector3 ChunkOffset = new Vector3(32f, 0f, 8f);

        /// <summary>這種材質（URP Lit）、在 at 附近的合併網格。</summary>
        public HomeStreetMeshBuilder Mesh(Material material, Vector3 at) => _lit.Get(material, at + ChunkOffset);

        /// <summary>這種材質（Hill Nature：樹、草、地面）、在 at 附近的合併網格。</summary>
        public HillTrailNatureMesh Nature(Material material, Vector3 at) => _natureBatches.Get(material, at + ChunkOffset);

        /// <summary>遠景（Hill Nature 的遠景模式）的合併網格：一種材質一個網格（區塊 4 公里）。</summary>
        public HillTrailNatureMesh Far(Material material) => _far.Get(material, Vector3.zero);

        /// <summary>把合併網格變成物件（全部加完之後呼叫一次）。</summary>
        public void FlushMeshes()
        {
            _lit.Flush(_static, M.CastsShadows, Generated);
            _natureBatches.Flush(_nature, M.CastsShadows, Generated);
            _far.Flush(Panorama, _ => false, Generated);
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

        /// <summary>直立的圓柱碰撞體（樹幹、柱子）：底部中心、高、半徑。</summary>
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

        // ---- 自己有 Renderer 的零件（座墊） ----

        /// <summary>單獨的方塊（內建的方塊網格，靠縮放決定大小）：可以互動的東西用。</summary>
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

        /// <summary>點光源（不投影）：臉上的補光、涼亭裡的反射光。</summary>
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

        /// <summary>方向光（太陽）：會投影子（這個地點唯一會投影子的燈）。</summary>
        public Light Sun(string name, Quaternion rotation, float intensity, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Lights, false);
            go.transform.rotation = rotation;
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 1f;
            light.shadowBias = 0.05f;
            light.shadowNormalBias = 0.4f;
            _lights.Add(light);
            return light;
        }
    }
}
