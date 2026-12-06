using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 機廠車廂（E5「末班車睡過頭」）窗外的夜景：停在機廠裡，景色不動（§2.10，車廂本來就不動）。
    /// 右側隔壁兩條軌道停著關了燈的列車；左側是空的軌道、照明塔、檢修庫，遠方是城市的燈。
    /// 只用方塊拼，相同材質的東西合併成一個網格（和 <see cref="WindowScenery"/> 一樣），不放任何真實業者的塗裝或標誌：
    /// 停著的列車是不鏽鋼車身加一條灰綠色的線，沒有文字。
    /// 數字：軌道間距 4.6 m、軌距 1.067 m（日本窄軌）、軌面在車廂地板下 1.15 m，都是推估。
    /// </summary>
    public static class DepotScenery
    {
        /// <summary>軌面在車廂地板下方多少（公尺，推估）。</summary>
        public const float RailTopBelowFloor = 1.15f;
        /// <summary>道碴（碎石）面的高度。</summary>
        public const float GroundY = -RailTopBelowFloor - 0.15f;
        /// <summary>機廠裡相鄰軌道的間距（公尺，推估）。</summary>
        public const float TrackSpacing = 4.6f;
        /// <summary>軌距 1067 公釐（日本的窄軌）。</summary>
        public const float Gauge = 1.067f;
        const float TrackLength = 260f;

        /// <summary>照明塔的位置（左側，離車廂 19 公尺）。</summary>
        public static readonly Vector3[] FloodlightTowers =
        {
            new Vector3(-19f, 0f, -45f), new Vector3(-19f, 0f, 0f), new Vector3(-19f, 0f, 45f),
        };

        public static GameObject Build(Transform parent, int seed)
        {
            var root = new GameObject("DepotScenery");
            root.transform.SetParent(parent, false);
            WindowScenery.Materials m = WindowScenery.Materials.Create(seed);
            Material body = Lit("ParkedTrainBody", new Color(0.62f, 0.64f, 0.66f), 0.6f, 0.55f);
            Material stripe = Lit("ParkedTrainStripe", new Color(0.12f, 0.28f, 0.27f), 0.3f, 0f);
            Material darkGlass = Lit("ParkedTrainGlass", new Color(0.015f, 0.018f, 0.025f), 0.85f, 0f);
            Material rail = Lit("Rail", new Color(0.28f, 0.27f, 0.26f), 0.7f, 0.8f);
            Material sleeper = Lit("Sleeper", new Color(0.2f, 0.19f, 0.17f), 0.1f, 0f);
            // 機廠的道碴：比車窗外街景用的亮（照明塔照得到，看得出碎石）
            Material ballast = Lit("DepotBallast", new Color(0.16f, 0.155f, 0.145f), 0.1f, 0f);
            ballast.SetTexture("_BaseMap", m.Ballast.GetTexture("_BaseMap"));
            Material floodlight = Emissive("FloodlightLamp", new Color(0.9f, 0.95f, 1f) * 6f);

            // 地面（道碴）
            var ground = new WindowScenery.MeshBuilder();
            ground.AddBox(new Vector3(0f, GroundY - 0.1f, 0f), new Vector3(240f, 0.2f, 320f), new Vector2(0.25f, 0.25f));
            Add(root.transform, "Ballast", ground.Build("Ballast"), ballast);

            // 軌道：自己這條（x = 0）加左右各 3 條
            var rails = new WindowScenery.MeshBuilder();
            var sleepers = new WindowScenery.MeshBuilder();
            for (int track = -3; track <= 3; track++)
            {
                float x = track * TrackSpacing;
                foreach (float side in new[] { -1f, 1f })
                    rails.AddBox(new Vector3(x + side * Gauge / 2f, -RailTopBelowFloor - 0.08f, 0f), new Vector3(0.07f, 0.16f, TrackLength));
                for (float z = -TrackLength / 2f; z <= TrackLength / 2f; z += 0.62f)
                    sleepers.AddBox(new Vector3(x, GroundY + 0.06f, z), new Vector3(2.0f, 0.14f, 0.24f));
            }
            Add(root.transform, "Rails", rails.Build("Rails"), rail);
            Add(root.transform, "Sleepers", sleepers.Build("Sleepers"), sleeper);

            // 右側兩條軌道停著關燈的列車（每列 4 節）
            var bodies = new WindowScenery.MeshBuilder();
            var stripes = new WindowScenery.MeshBuilder();
            var glass = new WindowScenery.MeshBuilder();
            foreach (float x in new[] { TrackSpacing, 2f * TrackSpacing })
                for (int car = -2; car < 2; car++)
                    AddParkedCar(bodies, stripes, glass, new Vector3(x, 0f, (car + 0.5f) * 20.5f));
            Add(root.transform, "ParkedTrains", bodies.Build("ParkedTrains"), body);
            Add(root.transform, "ParkedTrainStripes", stripes.Build("ParkedTrainStripes"), stripe);
            Add(root.transform, "ParkedTrainWindows", glass.Build("ParkedTrainWindows"), darkGlass);

            // 左側：照明塔（燈頭發光，再加一盞往下照的聚光燈）、檢修庫、圍籬
            var poles = new WindowScenery.MeshBuilder();
            var lamps = new WindowScenery.MeshBuilder();
            foreach (Vector3 tower in FloodlightTowers)
            {
                poles.AddBox(new Vector3(tower.x, GroundY + 8f, tower.z), new Vector3(0.5f, 16f, 0.5f));
                lamps.AddBox(new Vector3(tower.x + 0.6f, GroundY + 16.2f, tower.z), new Vector3(0.5f, 0.8f, 2.4f));
                var go = new GameObject("Floodlight");
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = new Vector3(tower.x + 0.8f, GroundY + 16f, tower.z);
                go.transform.localRotation = Quaternion.LookRotation(new Vector3(14f, -16f, 0f).normalized, Vector3.up);
                var light = go.AddComponent<Light>();
                light.type = LightType.Spot;
                light.range = 90f;
                light.spotAngle = 90f;
                // URP 的點光、聚光照度隨距離平方衰減：燈在 16 公尺高、照到 20–30 公尺外，強度要很大才看得到光暈
                light.intensity = 60f;
                light.color = new Color(0.88f, 0.93f, 1f);
                light.shadows = LightShadows.None;
            }
            var shed = new WindowScenery.MeshBuilder();
            shed.AddBox(new Vector3(-36f, GroundY + 6.5f, 25f), new Vector3(22f, 13f, 80f), new Vector2(0.2f, 0.2f));
            var fence = new WindowScenery.MeshBuilder();
            for (float z = -130f; z <= 130f; z += 3f)
                fence.AddBox(new Vector3(-26f, GroundY + 1f, z), new Vector3(0.08f, 2f, 0.08f));
            fence.AddBox(new Vector3(-26f, GroundY + 1.9f, 0f), new Vector3(0.05f, 0.05f, 260f));
            Add(root.transform, "FloodlightPoles", poles.Build("FloodlightPoles"), m.Concrete);
            Add(root.transform, "FloodlightLamps", lamps.Build("FloodlightLamps"), floodlight);
            Add(root.transform, "MaintenanceShed", shed.Build("MaintenanceShed"), m.Wall);
            Add(root.transform, "Fence", fence.Build("Fence"), m.Concrete);

            // 遠方城市：左側 120–320 公尺外的高樓，窗戶是發光貼圖（和車窗外的街景同一套）
            var city = new WindowScenery.MeshBuilder();
            var random = new System.Random(seed * 13 + 5);
            for (int i = 0; i < 40; i++)
            {
                float x = -(80f + (float)random.NextDouble() * 180f);
                float z = -200f + (float)random.NextDouble() * 400f;
                float w = 14f + (float)random.NextDouble() * 22f;
                float h = 18f + (float)random.NextDouble() * 70f;
                city.AddBuilding(new Vector3(x, GroundY + h / 2f, z), new Vector3(w, h, w), new Vector2((float)random.NextDouble(), (float)random.NextDouble()), 3.2f);
            }
            Add(root.transform, "City", city.Build("City"), m.Facade);
            return root;
        }

        /// <summary>一節停著的列車：不鏽鋼車身、窗戶那一圈深色玻璃、窗下一條線、車頂和車底。地板高度和我們的車廂一樣（y = 0）。</summary>
        static void AddParkedCar(WindowScenery.MeshBuilder bodies, WindowScenery.MeshBuilder stripes, WindowScenery.MeshBuilder glass, Vector3 center)
        {
            const float width = 2.95f, length = 19.8f;
            bodies.AddBox(center + new Vector3(0f, 1.15f, 0f), new Vector3(width, 2.8f, length));          // 車身（地板下 0.25 到車頂 2.55）
            bodies.AddBox(center + new Vector3(0f, -0.65f, 0f), new Vector3(2.4f, 0.8f, length - 2f));    // 車底的設備
            foreach (float side in new[] { -1f, 1f })
            {
                float x = center.x + side * (width / 2f + 0.005f);
                glass.AddBox(new Vector3(x, (TrainCarSpec.WindowBottom + TrainCarSpec.WindowTop) / 2f, center.z),
                    new Vector3(0.01f, TrainCarSpec.WindowTop - TrainCarSpec.WindowBottom, length - 1f));
                stripes.AddBox(new Vector3(x, TrainCarSpec.WindowBottom - 0.12f, center.z), new Vector3(0.012f, 0.1f, length));
                foreach (float door in TrainCarSpec.DoorCenters)
                    glass.AddBox(new Vector3(x + side * 0.002f, 1.15f, center.z + door), new Vector3(0.01f, 0.65f, 0.5f));
            }
        }

        static void Add(Transform parent, string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        static Material Lit(string name, Color color, float smoothness, float metallic)
        {
            var m = new Material(CarMeshes.DefaultMaterial) { name = name };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            return m;
        }

        static Material Emissive(string name, Color emission)
        {
            Material m = Lit(name, Color.black, 0.2f, 0f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return m;
        }
    }
}
