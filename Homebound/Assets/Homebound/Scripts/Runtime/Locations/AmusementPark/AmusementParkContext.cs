using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 建遊樂園時各部分共用的東西：群組、材質、合併網格、碰撞體、燈、燈點（<see cref="AmusementParkLightPoints"/>）、自己產生的資源。
    /// <list type="bullet">
    /// <item><see cref="World"/>：整個園區看得到的東西（廣場、攤位、觀覽車、遠景、城市、燈）。鏡頭在觀覽車的車廂裡時整個群組會移到車廂外面
    /// （<see cref="AmusementParkRide"/>），所以碰撞體不放這裡。</item>
    /// <item><see cref="Solids"/>：廣場上實心的東西的碰撞體（沒有網格），永遠在原位。</item>
    /// <item><see cref="GondolaSet"/>：車廂裡面的佈景（在 <see cref="AmusementParkSpec.GondolaSetOrigin"/>），不會動；它自己的碰撞體在它底下的 Solids。</item>
    /// </list>
    /// 不會動的幾何依「材質 × 群組 × 64 公尺的區塊」合併成一個網格（物件不標成靜態：World 會整個移動，要有移動向量）。
    /// 產生的網格、材質、貼圖都加進 <see cref="Generated"/>，地點刪掉時一起刪掉。
    /// </summary>
    public sealed class AmusementParkContext
    {
        public const string WorldGroupName = "World";
        public const string StaticGroupName = "Static";
        public const string SolidsGroupName = "Solids";
        public const string SeatsGroupName = "Seats";
        public const string PropsGroupName = "Props";
        public const string LightingGroupName = "Lighting";
        public const string WheelGroupName = "FerrisWheel";
        public const string RotorGroupName = "Rotor";
        public const string GondolasGroupName = "Gondolas";
        public const string GondolaSetGroupName = "GondolaSet";
        public const string CityGroupName = "City";
        public const string CrowdGroupName = "CrowdFromAbove";

        public readonly Transform Root;
        public readonly Transform World;
        public readonly Transform Static;
        public readonly Transform Solids;
        public readonly Transform Seats;
        public readonly Transform Props;
        public readonly Transform Lights;
        public readonly Transform City;
        public readonly AmusementParkMaterials M;
        public readonly List<Object> Generated;
        public readonly System.Random Random;
        readonly List<Light> _lights = new List<Light>();
        readonly Dictionary<(Material, Transform, int, int), HomeStreetMeshBuilder> _builders =
            new Dictionary<(Material, Transform, int, int), HomeStreetMeshBuilder>();
        readonly List<(Material, Transform, int, int)> _order = new List<(Material, Transform, int, int)>();

        public IReadOnlyList<Light> RealtimeLights => _lights;

        public AmusementParkContext(Transform root, AmusementParkMaterials materials, List<Object> generated, int seed)
        {
            Root = root;
            M = materials;
            Generated = generated;
            Random = new System.Random(seed);
            World = Group(root, WorldGroupName);
            Static = Group(World, StaticGroupName);
            Seats = Group(World, SeatsGroupName);
            Props = Group(World, PropsGroupName);
            Lights = Group(World, LightingGroupName);
            City = Group(World, CityGroupName);
            Solids = Group(root, SolidsGroupName);
        }

        public static Transform Group(Transform parent, string name)
        {
            Transform group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        // ---- 合併網格 ----

        const float ChunkSize = 64f;
        /// <summary>區塊往西南錯開（廣場的中線在 x = 0：不錯開的話每種材質都會在廣場正中間被切成兩塊）。</summary>
        static readonly Vector3 ChunkOffset = new Vector3(32f, 0f, 20f);

        /// <summary>World/Static 底下、這種材質、在 at 附近的合併網格。</summary>
        public HomeStreetMeshBuilder Mesh(Material material, Vector3 at) => Mesh(material, Static, at);

        /// <summary>指定群組底下的合併網格（群組是會動的東西時，例如觀覽車的輪子、鞦韆塔的轉盤，座標用那個群組的區域座標）。</summary>
        public HomeStreetMeshBuilder Mesh(Material material, Transform group, Vector3 at)
        {
            Vector3 p = at + ChunkOffset;
            var key = (material, group, Mathf.FloorToInt(p.x / ChunkSize), Mathf.FloorToInt(p.z / ChunkSize));
            if (!_builders.TryGetValue(key, out HomeStreetMeshBuilder builder))
            {
                builder = new HomeStreetMeshBuilder();
                _builders.Add(key, builder);
                _order.Add(key);
            }
            return builder;
        }

        /// <summary>把所有的合併網格變成物件（全部加完之後呼叫一次）。</summary>
        public void FlushMeshes()
        {
            foreach (var key in _order)
            {
                HomeStreetMeshBuilder builder = _builders[key];
                if (builder.VertexCount == 0) continue;
                (Material material, Transform group, int cx, int cz) = key;
                string name = $"{material.name} ({cx},{cz})";
                Mesh mesh = builder.Build(name);
                Generated.Add(mesh);
                MeshObject(group, name, mesh, material);
            }
            _builders.Clear();
            _order.Clear();
        }

        /// <summary>一個網格物件（不標成靜態：要有移動向量）。影子照材質決定（<see cref="AmusementParkMaterials.CastsShadows"/>）。</summary>
        public MeshRenderer MeshObject(Transform parent, string name, Mesh mesh, params Material[] materials)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            bool shadows = false;
            foreach (Material m in materials) shadows |= M.CastsShadows(m);
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
            return renderer;
        }

        /// <summary>
        /// 把幾個合併網格合成一個有子網格的網格（一個物件、每種材質一個子網格）：車廂、獎品、槍這類獨立的小東西用。
        /// parts 裡是空的跳過；回傳的網格已經登記釋放。
        /// </summary>
        public Mesh Combine(string name, IReadOnlyList<(Material material, HomeStreetMeshBuilder builder)> parts, out Material[] materials)
        {
            var combine = new List<CombineInstance>();
            var used = new List<Material>();
            var temporary = new List<Mesh>();
            foreach ((Material material, HomeStreetMeshBuilder builder) in parts)
            {
                if (builder == null || builder.VertexCount == 0) continue;
                Mesh part = builder.Build(name + "_" + material.name);
                temporary.Add(part);
                combine.Add(new CombineInstance { mesh = part, transform = Matrix4x4.identity });
                used.Add(material);
            }
            var mesh = new Mesh { name = name };
            mesh.CombineMeshes(combine.ToArray(), false, false);
            mesh.RecalculateBounds();
            foreach (Mesh t in temporary) Object.DestroyImmediate(t);
            Generated.Add(mesh);
            materials = used.ToArray();
            return mesh;
        }

        // ---- 燈點（每個群組一組，各自一個 Renderer；群組會動時燈點跟著動） ----

        readonly Dictionary<Transform, AmusementParkLightPoints> _lightPoints = new Dictionary<Transform, AmusementParkLightPoints>();
        readonly List<Transform> _lightPointOrder = new List<Transform>();

        /// <summary>這個群組的燈點（座標用那個群組的區域座標）。</summary>
        public AmusementParkLightPoints LightPoints(Transform group)
        {
            if (!_lightPoints.TryGetValue(group, out AmusementParkLightPoints points))
            {
                points = new AmusementParkLightPoints();
                _lightPoints.Add(group, points);
                _lightPointOrder.Add(group);
            }
            return points;
        }

        /// <summary>World/Static 的燈點（燈串、路燈、攤位的燈泡……不會動的）。</summary>
        public AmusementParkLightPoints StaticLights => LightPoints(Static);

        /// <summary>把燈點變成物件（每個群組一個，放在那個群組底下，名稱是 LightPoints）。</summary>
        public List<MeshRenderer> FlushLightPoints()
        {
            var renderers = new List<MeshRenderer>();
            foreach (Transform group in _lightPointOrder)
            {
                AmusementParkLightPoints points = _lightPoints[group];
                if (points.Count == 0) continue;
                Mesh mesh = points.Build("LightPoints_" + group.name, Generated);
                MeshRenderer renderer = MeshObject(group, LightPointsName, mesh, M.Lights);
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderers.Add(renderer);
            }
            _lightPoints.Clear();
            _lightPointOrder.Clear();
            return renderers;
        }

        public const string LightPointsName = "LightPoints";

        // ---- 碰撞體（只放實心的東西） ----

        public GameObject Solid(string name, Vector3 center, Vector3 size, Quaternion? rotation = null) => Solid(Solids, name, center, size, rotation);

        public static GameObject Solid(Transform parent, string name, Vector3 center, Vector3 size, Quaternion? rotation = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(center, rotation ?? Quaternion.identity);
            go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        public GameObject Solid(string name, Matrix4x4 frame, Vector3 center, Vector3 size) =>
            Solid(name, frame.MultiplyPoint3x4(center), size, frame.rotation);

        /// <summary>直立的圓柱碰撞體（燈柱、樹幹、柱子）。</summary>
        public GameObject PoleSolid(string name, Vector3 bottom, float height, float radius) => PoleSolid(Solids, name, bottom, height, radius);

        public static GameObject PoleSolid(Transform parent, string name, Vector3 bottom, float height, float radius)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = bottom + Vector3.up * (height / 2f);
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.direction = 1;
            capsule.height = Mathf.Max(height, 2f * radius);
            capsule.radius = radius;
            return go;
        }

        /// <summary>單獨的方塊（內建的方塊網格，靠縮放決定大小）：座墊（SeatSpot 用自己的縮放算座面高度）。</summary>
        public GameObject Part(Transform parent, string name, Vector3 center, Vector3 size, Quaternion rotation, Material material, bool collider)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(center, rotation);
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = CarMeshes.Cube;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = M.CastsShadows(material) ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (collider) go.AddComponent<BoxCollider>();
            return go;
        }

        // ---- 燈 ----

        /// <summary>聚光燈：往 direction 照。shadows = true 的只能有兩盞（<see cref="AmusementParkSpec.MaxShadowedLights"/>）。</summary>
        public Light Spot(Transform parent, string name, Vector3 position, Vector3 direction, float range, float outerAngle, float innerAngle,
            float intensity, Color color, bool shadows)
        {
            Light light = NewLight(parent, name, LightType.Spot, position, color, intensity, range);
            light.transform.rotation = Quaternion.LookRotation(direction.normalized, Mathf.Abs(direction.normalized.y) > 0.99f ? Vector3.forward : Vector3.up);
            light.spotAngle = outerAngle;
            light.innerSpotAngle = innerAngle;
            if (shadows)
            {
                light.shadows = LightShadows.Soft;
                light.shadowStrength = 0.75f;
                light.shadowBias = 0.02f;
                light.shadowNormalBias = 0.4f;
                light.shadowNearPlane = 0.1f;
                if (Application.isPlaying)
                    light.GetUniversalAdditionalLightData().additionalLightsShadowResolutionTier =
                        UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium;
            }
            return light;
        }

        public Light Point(Transform parent, string name, Vector3 position, float range, float intensity, Color color)
        {
            return NewLight(parent, name, LightType.Point, position, color, intensity, range);
        }

        Light NewLight(Transform parent, string name, LightType type, Vector3 position, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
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

        public Light Directional(Transform parent, string name, Quaternion rotation, float intensity, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.rotation = rotation;
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            _lights.Add(light);
            return light;
        }

        public static float Range(System.Random r, float min, float max) => min + (float)r.NextDouble() * (max - min);
        public float Range(float min, float max) => Range(Random, min, max);
    }
}
