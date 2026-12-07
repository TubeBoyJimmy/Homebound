using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Homebound.Runtime.Locations
{
    /// <summary>建造時記下的一樣東西（車子、腳踏車、盆栽、錶……）：名稱、世界座標的範圍、有沒有碰撞體（實心）。</summary>
    public readonly struct HomeStreetItem
    {
        public readonly string Name;
        public readonly Bounds Bounds;
        public readonly bool Solid;

        public HomeStreetItem(string name, Bounds bounds, bool solid)
        {
            Name = name;
            Bounds = bounds;
            Solid = solid;
        }

        public override string ToString() => $"{Name} {Bounds.center:F2} 大小 {Bounds.size:F2}";
    }

    /// <summary>
    /// 公寓大樓的一扇窗（建造時記下來，測試用：從 start 看不看得到亮著燈的窗）：中心、朝外的方向、寬高、第幾層（1 起算）、亮不亮。
    /// </summary>
    public readonly struct HomeStreetWindow
    {
        public readonly Vector3 Center;
        public readonly Vector3 Outward;
        public readonly float Width;
        public readonly float Height;
        public readonly int Floor;
        public readonly bool Lit;

        public HomeStreetWindow(Vector3 center, Vector3 outward, float width, float height, int floor, bool lit)
        {
            Center = center;
            Outward = outward;
            Width = width;
            Height = height;
            Floor = floor;
            Lit = lit;
        }

        public override string ToString() => $"{Floor} 樓 {Center:F2} 朝 {Outward:F0}{(Lit ? " 亮著" : "")}";
    }

    /// <summary>
    /// 建造街道時各部分共用的東西：根物件、材質、合併網格（依材質和區塊）、碰撞體、燈光。
    /// 碰撞體放在獨立的空物件上（沒有網格），只給準心和「可走範圍有沒有穿過實心的東西」的檢查用；
    /// 只有實心的大東西（牆、建築、電線桿、販賣機、自行車、車子）有碰撞體，裝飾品沒有。
    /// </summary>
    public sealed class HomeStreetContext
    {
        public readonly Transform Root;
        public readonly HomeStreetMaterials M;
        public readonly int Seed;
        public readonly List<Object> Generated;
        public readonly Transform Colliders;
        public readonly Transform Lights;
        public readonly Transform Objects;
        readonly HomeStreetBatches _batches = new HomeStreetBatches();
        readonly Transform _static;
        readonly List<Light> _lights = new List<Light>();

        public IReadOnlyList<Light> RealtimeLights => _lights;

        /// <summary>各戶屋簷下接電線（引込線）的位置（地塊名稱 → 世界座標），蓋房子時記下來，拉電線時用。</summary>
        public readonly Dictionary<string, Vector3> ServicePoints = new Dictionary<string, Vector3>();

        /// <summary>各戶玄關門燈前面一點的位置（地塊名稱 → 世界座標），給少數幾戶加真的燈用。</summary>
        public readonly Dictionary<string, Vector3> PorchLamps = new Dictionary<string, Vector3>();

        /// <summary>
        /// 這次加的車子和街道小物（名稱、世界座標的範圍、有沒有碰撞體）：測試用來確認車子是實心的、小物不擋路。
        /// 合併網格看不出個別的東西，所以建的時候記下來。
        /// </summary>
        public readonly List<HomeStreetItem> Items = new List<HomeStreetItem>();

        public void Record(string name, Bounds bounds, bool solid)
        {
            Items.Add(new HomeStreetItem(name, bounds, solid));
        }

        /// <summary>公寓大樓的每一扇窗（見 <see cref="HomeStreetWindow"/>）。</summary>
        public readonly List<HomeStreetWindow> ApartmentWindows = new List<HomeStreetWindow>();

        public HomeStreetContext(Transform root, HomeStreetMaterials materials, int seed, List<Object> generated)
        {
            Root = root;
            M = materials;
            Seed = seed;
            Generated = generated;
            _static = Group(root, "Static");
            Colliders = Group(root, "Colliders");
            Lights = Group(root, "Lighting");
            Objects = Group(root, "Objects");
        }

        public static Transform Group(Transform parent, string name)
        {
            Transform group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        /// <summary>這種材質、在 at 附近的合併網格（不會動的幾何都加在這裡）。</summary>
        public HomeStreetMeshBuilder Mesh(Material material, Vector3 at) => _batches.Get(material, at);

        /// <summary>把合併網格變成物件（全部加完之後呼叫一次）。</summary>
        public void FlushMeshes()
        {
            _batches.Flush(_static, M.CastsShadows, Generated);
        }

        // ---- 碰撞體 ----

        /// <summary>方塊碰撞體：frame 裡的中心和大小。</summary>
        public GameObject BoxCollider(string name, Matrix4x4 frame, Vector3 center, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Colliders, false);
            go.transform.SetPositionAndRotation(frame.MultiplyPoint3x4(center), frame.rotation);
            go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        public GameObject BoxCollider(string name, Vector3 center, Vector3 size) => BoxCollider(name, Matrix4x4.identity, center, size);

        /// <summary>直立的圓柱碰撞體（電線桿、柱子）：底部中心、高、半徑。</summary>
        public GameObject PoleCollider(string name, Vector3 bottom, float height, float radius)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Colliders, false);
            go.transform.position = bottom + Vector3.up * (height / 2f);
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.direction = 1;
            capsule.height = height;
            capsule.radius = radius;
            return go;
        }

        // ---- 燈光 ----

        /// <summary>聚光燈（路燈、店面的燈）：往 direction 照。</summary>
        public Light Spot(string name, Vector3 position, Vector3 direction, float range, float outerAngle, float innerAngle, float intensity, Color color, bool shadows)
        {
            Light light = NewLight(name, LightType.Spot, position, color, intensity, range);
            light.transform.rotation = Quaternion.LookRotation(direction.normalized, Mathf.Abs(direction.normalized.y) > 0.99f ? Vector3.forward : Vector3.up);
            light.spotAngle = outerAngle;
            light.innerSpotAngle = innerAngle;
            if (shadows)
            {
                light.shadows = LightShadows.Soft;
                light.shadowStrength = 0.85f;
                light.shadowBias = 0.02f;
                light.shadowNormalBias = 0.4f;
                light.shadowNearPlane = 0.2f;
                // 陰影貼圖用中等解析度（512），幾盞投影的燈才放得進陰影圖集；URP 只允許在 Play Mode 裡改
                if (Application.isPlaying)
                    light.GetUniversalAdditionalLightData().additionalLightsShadowResolutionTier =
                        UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium;
            }
            return light;
        }

        /// <summary>點光源（不投影）：店裡、自動販賣機前、玄關燈。</summary>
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

        /// <summary>方向光（月光）。</summary>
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
            light.shadowStrength = 0.6f;
            _lights.Add(light);
            return light;
        }

        // ---- 單獨的物件（要有自己的 renderer 的東西，例如會閃的按鈕） ----

        /// <summary>單獨的方塊（有自己的 MeshRenderer）：可以互動的東西用。</summary>
        public GameObject SolidBox(string name, Vector3 center, Vector3 size, Quaternion rotation, Material material, bool collider)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Objects, false);
            go.transform.SetPositionAndRotation(center, rotation);
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = CarMeshes.Cube;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            if (collider) go.AddComponent<BoxCollider>();
            return go;
        }
    }
}
