using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 建造公園時各部分共用的東西（照住家街道的 <see cref="HomeStreetContext"/> 的做法）：根物件、材質、合併網格（依材質和 64 公尺的區塊，
    /// 用 <see cref="HomeStreetBatches"/>）、碰撞體、燈光、自己有 Renderer 的零件（座墊、按鈕）。
    /// <list type="bullet">
    /// <item>不會動的幾何都加進合併網格（<see cref="Mesh"/>），最後 <see cref="FlushMeshes"/> 一次變成物件，放在 <see cref="StaticGroupName"/> 底下。</item>
    /// <item>碰撞體放在 <see cref="SolidsGroupName"/> 底下的空物件上（沒有網格），只給準心和「可走範圍有沒有穿過實心的東西」的檢查用；
    /// 只有實心的東西（長椅的椅背和扶手、販賣機、燈柱、樹幹、護欄、生垣、門柱……）有碰撞體，裝飾品沒有。</item>
    /// <item>可以互動的東西（座位、按鈕）是自己的物件，有自己的 Renderer 和碰撞體。</item>
    /// </list>
    /// 產生的網格加進 <see cref="Generated"/>，地點刪掉時一起刪掉。
    /// </summary>
    public sealed class ParkContext
    {
        public const string StaticGroupName = "Static";
        public const string SolidsGroupName = "Solids";
        public const string SeatsGroupName = "Seats";
        public const string ObjectsGroupName = "Objects";
        public const string LightingGroupName = "Lighting";

        public readonly Transform Root;
        public readonly ParkMaterials M;
        public readonly int Seed;
        public readonly List<Object> Generated;
        public readonly Transform Solids;
        public readonly Transform Seats;
        public readonly Transform Objects;
        public readonly Transform Lights;
        readonly Transform _static;
        readonly HomeStreetBatches _batches = new HomeStreetBatches();
        readonly List<Light> _lights = new List<Light>();

        public IReadOnlyList<Light> RealtimeLights => _lights;

        public ParkContext(Transform root, ParkMaterials materials, int seed, List<Object> generated)
        {
            Root = root;
            M = materials;
            Seed = seed;
            Generated = generated;
            _static = Group(root, StaticGroupName);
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
        /// 合併網格的區塊（64 公尺見方）往西南錯開這麼多：公園的中線在 x = 0，不錯開的話每種材質都會在公園正中間被切成兩個網格；
        /// 錯開之後公園和入口外的道路在同一個區塊，遠景的大樓在別的區塊（還能被視錐剔除）。
        /// </summary>
        static readonly Vector3 ChunkOffset = new Vector3(32f, 0f, 22f);

        /// <summary>這種材質、在 at 附近的合併網格（不會動的幾何都加在這裡）。</summary>
        public HomeStreetMeshBuilder Mesh(Material material, Vector3 at) => _batches.Get(material, at + ChunkOffset);

        /// <summary>把合併網格變成物件（全部加完之後呼叫一次）。</summary>
        public void FlushMeshes()
        {
            _batches.Flush(_static, M.CastsShadows, Generated);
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

        /// <summary>直立的圓柱碰撞體（燈柱、樹幹、車止め）：底部中心、高、半徑。</summary>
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

        // ---- 自己有 Renderer 的零件（座墊、按鈕） ----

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

        /// <summary>聚光燈（公園燈、路燈）：往 direction 照。</summary>
        public Light Spot(string name, Vector3 position, Vector3 direction, float range, float outerAngle, float innerAngle, float intensity, Color color, bool shadows)
        {
            Light light = NewLight(name, LightType.Spot, position, color, intensity, range);
            light.transform.rotation = Quaternion.LookRotation(direction.normalized, Mathf.Abs(direction.normalized.y) > 0.99f ? Vector3.forward : Vector3.up);
            light.spotAngle = outerAngle;
            light.innerSpotAngle = innerAngle;
            if (shadows)
            {
                light.shadows = LightShadows.Soft;
                light.shadowStrength = 0.8f;
                light.shadowBias = 0.02f;
                light.shadowNormalBias = 0.4f;
                light.shadowNearPlane = 0.2f;
                // 陰影貼圖用中等解析度（512）；URP 只允許在 Play Mode 裡改
                if (Application.isPlaying)
                    light.GetUniversalAdditionalLightData().additionalLightsShadowResolutionTier =
                        UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium;
            }
            return light;
        }

        /// <summary>點光源（不投影）：自動販賣機前面。</summary>
        public Light Point(string name, Vector3 position, float range, float intensity, Color color)
        {
            return NewLight(name, LightType.Point, position, color, intensity, range);
        }

        Light NewLight(string name, LightType type, Vector3 position, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Lights, false);
            go.transform.position = position;
            var light = go.AddComponent<Light>();
            light.type = type;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.ForcePixel;
            _lights.Add(light);
            return light;
        }

        /// <summary>方向光（月光，不投影：會投影子的燈只留給兩盞公園燈）。</summary>
        public Light Directional(string name, Quaternion rotation, float intensity, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Lights, false);
            go.transform.rotation = rotation;
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            _lights.Add(light);
            return light;
        }
    }
}
