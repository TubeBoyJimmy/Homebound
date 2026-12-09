using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 窗外的夜景（M2.5 窗外景觀 v2）：用程式產生的 3D 街景，像跑步機一樣往車尾方向（-Z）移動；
    /// 車廂本身在世界座標裡不動，行進感來自窗外（DESIGN.md §2.10，VR 不會暈）。
    /// 由近到遠：鐵道旁的碎石和水泥圍牆、電車線桿、街燈、低樓層住宅和店面、公寓、遠方高樓（樓頂有紅色航空障礙燈）；
    /// 遠處漸漸融進夜霧，地平線附近的霧比天空亮一點，看起來像城市的光害。
    /// 街景分成 <see cref="SegmentCount"/> 段（每段 <see cref="SegmentLength"/> 公尺），
    /// 最後面那段離開範圍後移到最前面，所以可以一直跑下去。每段的建築合併成一個網格，物件很少。
    /// 晚上的室外幾乎沒有光：車廂的補光和環境光是全域的，也會照到窗外，所以窗外物體的底色都很暗。
    /// 只是背景：沒有碰撞體。
    /// </summary>
    public sealed class WindowScenery : MonoBehaviour
    {
        public const float SegmentLength = 600f;
        public const int SegmentCount = 3;
        /// <summary>地面（軌道面）比車廂地板低多少（推估：通勤電車地板約高於軌道面 1.15 公尺）。</summary>
        public const float GroundY = -1.15f;
        /// <summary>一層樓、一格窗的大小（公尺），窗戶貼圖照這個比例鋪。</summary>
        const float CellSize = 3f;
        /// <summary>窗戶貼圖一邊有幾格。</summary>
        const int CellsPerTexture = 8;

        /// <summary>列車速度（公尺／秒）：約 65 公里／小時（站間行駛的一般速度，推估）。設成 0 就停住。</summary>
        public float speed = 18f;

        readonly List<Transform> _segments = new List<Transform>();
        // 兩側（-X、+X）鐵道旁的東西：圍牆、電車線桿、街燈。停站時月台那一側換成月台佈景（StationSetPiece），要先藏起來，不然會穿過月台
        readonly List<Renderer>[] _trackside = { new List<Renderer>(), new List<Renderer>() };

        /// <summary>目前的各段（測試用）。</summary>
        public IReadOnlyList<Transform> Segments => _segments;

        public static WindowScenery Build(Transform parent, int seed)
        {
            var root = new GameObject("WindowScenery");
            root.transform.SetParent(parent, false);
            var scenery = root.AddComponent<WindowScenery>();
            Materials m = Materials.Create(seed);
            for (int i = 0; i < SegmentCount; i++)
            {
                Transform segment = BuildSegment(root.transform, m, new System.Random(seed * 31 + i), i, scenery._trackside);
                segment.localPosition = new Vector3(0f, 0f, (i - (SegmentCount - 1) / 2f) * SegmentLength);
                scenery._segments.Add(segment);
            }
            return scenery;
        }

        /// <summary>
        /// side（±1，車廂座標的 ±X）那一側鐵道旁的圍牆、電車線桿、街燈畫不畫（停站時門外的月台佈景出現在那一側時藏起來，見 CarDoors）。
        /// </summary>
        public void SetTracksideVisible(int side, bool visible)
        {
            foreach (Renderer r in _trackside[side > 0 ? 1 : 0])
                if (r != null) r.enabled = visible;
        }

        /// <summary>side 那一側鐵道旁的東西是不是都畫出來。</summary>
        public bool IsTracksideVisible(int side)
        {
            foreach (Renderer r in _trackside[side > 0 ? 1 : 0])
                if (r != null && !r.enabled) return false;
            return true;
        }

        void Update()
        {
            float dz = speed * Time.deltaTime;
            float total = SegmentLength * SegmentCount;
            foreach (Transform segment in _segments)
            {
                Vector3 p = segment.localPosition;
                p.z -= dz;
                if (p.z < -total / 2f) p.z += total;
                segment.localPosition = p;
            }
        }

        // ---- 一段街景 ----

        static Transform BuildSegment(Transform parent, Materials m, System.Random random, int index, List<Renderer>[] trackside)
        {
            var segment = new GameObject("Segment" + index).transform;
            segment.SetParent(parent, false);
            float half = SegmentLength / 2f;

            var buildings = new MeshBuilder();
            var aviation = new MeshBuilder();
            // 鐵道旁的東西兩側分開（[0] 是 -X、[1] 是 +X），停站時月台那一側才藏得起來
            MeshBuilder[] concrete = { new MeshBuilder(), new MeshBuilder() };
            MeshBuilder[] lamps = { new MeshBuilder(), new MeshBuilder() };
            MeshBuilder[] wall = { new MeshBuilder(), new MeshBuilder() };

            foreach (int s in new[] { -1, 1 })
            {
                int k = s > 0 ? 1 : 0;
                // 建築：近、中、遠三排
                AddBuildingRow(buildings, aviation, random, s, -half, half, 20f, 45f, 8f, 20f, 4f, 14f);
                AddBuildingRow(buildings, aviation, random, s, -half, half, 50f, 120f, 15f, 35f, 15f, 48f);
                AddBuildingRow(buildings, aviation, random, s, -half, half, 160f, 420f, 20f, 50f, 35f, 120f);

                // 電車線桿（每 50 公尺）：柱子和伸向軌道上方的橫臂
                for (float z = -half; z < half; z += 50f)
                {
                    concrete[k].AddBox(new Vector3(s * 3.6f, GroundY + 3.5f, z), new Vector3(0.3f, 7f, 0.3f));
                    concrete[k].AddBox(new Vector3(s * 1.9f, GroundY + 6.6f, z), new Vector3(3.4f, 0.16f, 0.16f));
                }

                // 鐵道旁的水泥圍牆（接縫每 2 公尺，會快速掠過）
                wall[k].AddBox(new Vector3(s * 6f, GroundY + 0.75f, 0f), new Vector3(0.2f, 1.5f, SegmentLength), uvScale: new Vector2(1f / 2f, 1f / 1.5f));

                // 街燈：圍牆外的路邊每 25 公尺一盞，燈高約 4.5 公尺（從車窗看得到）
                for (float z = -half + 10f; z < half; z += 25f)
                {
                    float x = s * 12f;
                    concrete[k].AddBox(new Vector3(x, GroundY + 2.25f, z), new Vector3(0.14f, 4.5f, 0.14f));
                    lamps[k].AddBox(new Vector3(x - s * 0.45f, GroundY + 4.5f, z), new Vector3(0.8f, 0.12f, 0.28f));
                }
            }

            // 地面：鐵道旁的碎石（近），再往外是暗色的地面（遠，延伸到霧裡）
            AddMesh(segment, "Ballast", MeshBuilder.Box(new Vector3(0f, GroundY - 0.05f, 0f), new Vector3(12f, 0.1f, SegmentLength), new Vector2(1f / 1.5f, 1f / 1.5f)), m.Ballast);
            foreach (int s in new[] { -1, 1 })
                AddMesh(segment, "Ground", MeshBuilder.Box(new Vector3(s * 606f, GroundY - 0.08f, 0f), new Vector3(1200f, 0.1f, SegmentLength), new Vector2(1f / 4f, 1f / 4f)), m.Ground);

            AddMesh(segment, "Buildings", buildings.Build("Buildings"), m.Facade);
            AddMesh(segment, "AviationLights", aviation.Build("AviationLights"), m.Aviation);
            for (int k = 0; k < 2; k++)
            {
                string side = k == 0 ? "Left" : "Right";
                trackside[k].Add(AddMesh(segment, "Poles" + side, concrete[k].Build("Poles" + side), m.Concrete));
                trackside[k].Add(AddMesh(segment, "StreetLamps" + side, lamps[k].Build("StreetLamps" + side), m.Lamp));
                trackside[k].Add(AddMesh(segment, "TrackWall" + side, wall[k].Build("TrackWall" + side), m.Wall));
            }
            return segment;
        }

        /// <summary>
        /// 一排建築：正面離軌道 near–far 公尺、寬 minW–maxW、高 minH–maxH，沿著 z 排滿這一段。
        /// 窗戶的 UV 以「格」為單位（一格 3 公尺），每棟起點隨機，所以亮燈的位置不會重複。
        /// </summary>
        static void AddBuildingRow(MeshBuilder buildings, MeshBuilder aviation, System.Random random, int s,
            float zFrom, float zTo, float near, float far, float minW, float maxW, float minH, float maxH)
        {
            float z = zFrom + (float)random.NextDouble() * 10f;
            while (z < zTo)
            {
                float width = Range(random, minW, maxW);
                if (z + width > zTo) break;
                float depth = Range(random, 8f, 20f);
                float height = Mathf.Round(Range(random, minH, maxH) / CellSize) * CellSize;
                if (height < CellSize) height = CellSize;
                float front = Range(random, near, far);
                var center = new Vector3(s * (front + depth / 2f), GroundY + height / 2f, z + width / 2f);
                var uvOffset = new Vector2(random.Next(0, CellsPerTexture), random.Next(0, CellsPerTexture));
                buildings.AddBuilding(center, new Vector3(depth, height, width), uvOffset, CellSize);
                if (height >= 60f)
                {
                    // 高樓樓頂的航空障礙燈
                    float top = GroundY + height + 0.4f;
                    aviation.AddBox(new Vector3(center.x - depth / 2f * 0.8f, top, center.z - width / 2f * 0.8f), Vector3.one * 0.8f);
                    aviation.AddBox(new Vector3(center.x + depth / 2f * 0.8f, top, center.z + width / 2f * 0.8f), Vector3.one * 0.8f);
                }
                z += width + Range(random, 2f, 12f);
            }
        }

        static float Range(System.Random random, float min, float max)
        {
            return min + (float)random.NextDouble() * (max - min);
        }

        static MeshRenderer AddMesh(Transform parent, string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        // ---- 材質與貼圖 ----

        internal sealed class Materials
        {
            public Material Facade;
            public Material Aviation;
            public Material Concrete;
            public Material Lamp;
            public Material Wall;
            public Material Ballast;
            public Material Ground;

            public static Materials Create(int seed)
            {
                var random = new System.Random(seed + 7);
                return new Materials
                {
                    // 外牆很暗（晚上只靠窗戶的燈），窗戶的燈是發光貼圖；UV 一格 = 貼圖的 1/8
                    Facade = Facades(random),
                    Aviation = Emissive(Color.black, null, 1f, Vector2.one, new Color(1f, 0.12f, 0.06f) * 4f),
                    Concrete = Lit(new Color(0.035f, 0.035f, 0.04f), 0.2f, null, Vector2.one),
                    Lamp = Emissive(Color.black, null, 1f, Vector2.one, new Color(1f, 0.72f, 0.42f) * 4f),
                    Wall = Lit(new Color(0.03f, 0.03f, 0.033f), 0.15f, PanelTexture(), Vector2.one),
                    Ballast = Lit(new Color(0.025f, 0.024f, 0.022f), 0.1f, GravelTexture(random), Vector2.one),
                    Ground = Lit(new Color(0.012f, 0.013f, 0.014f), 0.05f, GravelTexture(random), Vector2.one),
                };
            }

            static Material Lit(Color color, float smoothness, Texture2D texture, Vector2 tiling)
            {
                var m = new Material(CarMeshes.DefaultMaterial);
                m.SetColor("_BaseColor", color);
                m.SetFloat("_Smoothness", smoothness);
                m.SetFloat("_Metallic", 0f);
                if (texture != null)
                {
                    m.SetTexture("_BaseMap", texture);
                    m.SetTextureScale("_BaseMap", tiling);
                }
                return m;
            }

            static Material Emissive(Color baseColor, Texture2D emissionMap, float intensity, Vector2 tiling, Color? flatEmission = null)
            {
                Material m = Lit(baseColor, 0.3f, null, tiling);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                if (emissionMap != null)
                {
                    m.SetTexture("_EmissionMap", emissionMap);
                    m.SetColor("_EmissionColor", Color.white * intensity);
                    // URP Lit 的發光貼圖和底色貼圖共用同一組 tiling：放一張全白的底色貼圖，tiling 才會生效
                    m.SetTexture("_BaseMap", Texture2D.whiteTexture);
                    m.SetTextureScale("_BaseMap", tiling);
                }
                else
                {
                    m.SetColor("_EmissionColor", flatEmission ?? Color.white);
                }
                return m;
            }

            static Texture2D NewTexture(string name, int width, int height)
            {
                return new Texture2D(width, height, TextureFormat.RGBA32, true)
                {
                    name = name,
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Trilinear,
                    anisoLevel = 8,
                };
            }

            /// <summary>
            /// 大樓立面：一格 = 3 公尺寬、一層樓高。底色貼圖有樓板線和窗框（灰階，乘上很暗的底色）；
            /// 發光貼圖是亮著的窗戶（約 38%：多半是暖色，也有白光和偏藍的電視光，部分拉著百葉窗）。
            /// </summary>
            static Material Facades(System.Random random)
            {
                const int cell = 64;
                const int size = cell * CellsPerTexture;
                Texture2D albedo = NewTexture("FacadeAlbedo", size, size);
                Texture2D lights = NewTexture("WindowLights", size, size);
                var a = new Color[size * size];
                var l = new Color[size * size];
                for (int cy = 0; cy < CellsPerTexture; cy++)
                {
                    for (int cx = 0; cx < CellsPerTexture; cx++)
                    {
                        Color light = Color.black;
                        double r = random.NextDouble();
                        if (r < 0.23) light = new Color(1f, 0.78f, 0.50f);
                        else if (r < 0.34) light = new Color(0.92f, 0.95f, 1f);
                        else if (r < 0.38) light = new Color(0.55f, 0.66f, 1f);
                        light *= 0.45f + (float)random.NextDouble() * 0.45f;
                        bool blinds = random.NextDouble() < 0.3;
                        bool mullion = random.NextDouble() < 0.5;
                        float wall = 0.75f + (float)random.NextDouble() * 0.25f;
                        for (int y = 0; y < cell; y++)
                        {
                            for (int x = 0; x < cell; x++)
                            {
                                int i = (cy * cell + y) * size + cx * cell + x;
                                bool slab = y < 4;                                   // 樓板線
                                bool window = x >= 14 && x < 50 && y >= 18 && y < 46; // 窗戶（約 1.7 × 1.3 公尺）
                                bool frame = window && (x < 16 || x >= 48 || y < 20 || y >= 44 || (mullion && (x == 31 || x == 32)));
                                float v = slab ? 1.3f : wall;
                                if (window) v = frame ? 0.5f : 0.35f;
                                a[i] = new Color(v, v, v, 1f);
                                Color glow = Color.black;
                                if (window && !frame)
                                {
                                    glow = light;
                                    if (blinds && (y / 2) % 2 == 0) glow *= 0.45f;
                                }
                                l[i] = glow;
                            }
                        }
                    }
                }
                albedo.SetPixels(a);
                albedo.Apply(true);
                lights.SetPixels(l);
                lights.Apply(true);

                var tiling = new Vector2(1f / CellsPerTexture, 1f / CellsPerTexture);
                Material m = Lit(new Color(0.055f, 0.055f, 0.06f), 0.25f, albedo, tiling);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                m.SetTexture("_EmissionMap", lights);
                m.SetColor("_EmissionColor", Color.white * 1.1f);
                return m;
            }

            /// <summary>水泥圍牆：一片片的牆板，接縫是深色的直線（貼圖一張 = 2 公尺 × 1.5 公尺）。</summary>
            static Texture2D PanelTexture()
            {
                const int w = 128;
                const int h = 96;
                Texture2D tex = NewTexture("WallPanels", w, h);
                var pixels = new Color[w * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float v = x < 3 ? 0.45f : (y > h - 6 ? 0.8f : 1f);
                        v -= ((x * 7 + y * 13) % 17) / 400f;
                        pixels[y * w + x] = new Color(v, v, v, 1f);
                    }
                tex.SetPixels(pixels);
                tex.Apply(true);
                return tex;
            }

            /// <summary>碎石、地面的顆粒（灰階）。</summary>
            static Texture2D GravelTexture(System.Random random)
            {
                const int size = 128;
                Texture2D tex = NewTexture("Gravel", size, size);
                var pixels = new Color[size * size];
                for (int i = 0; i < pixels.Length; i++)
                {
                    float v = 0.6f + (float)random.NextDouble() * 0.4f;
                    pixels[i] = new Color(v, v, v, 1f);
                }
                tex.SetPixels(pixels);
                tex.Apply(true);
                return tex;
            }
        }

        // ---- 合併網格 ----

        /// <summary>把很多個方塊合併成一個網格（UV 可以照公尺計算，讓貼圖比例正確）。</summary>
        internal sealed class MeshBuilder
        {
            readonly List<Vector3> _vertices = new List<Vector3>();
            readonly List<Vector3> _normals = new List<Vector3>();
            readonly List<Vector2> _uv = new List<Vector2>();
            readonly List<int> _triangles = new List<int>();

            public static Mesh Box(Vector3 center, Vector3 size, Vector2 uvScale)
            {
                var b = new MeshBuilder();
                b.AddBox(center, size, uvScale);
                return b.Build("Box");
            }

            /// <summary>一般方塊：每一面的 UV = 這一面的寬高（公尺）× uvScale；沒給 uvScale 時每面都是 0–1。</summary>
            public void AddBox(Vector3 center, Vector3 size, Vector2? uvScale = null)
            {
                foreach ((Vector3 normal, Vector3 up) in Faces)
                {
                    FaceSize(size, normal, up, out float w, out float h);
                    Vector2 scale = uvScale.HasValue ? new Vector2(w * uvScale.Value.x, h * uvScale.Value.y) : Vector2.one;
                    AddFace(center, size, normal, up, Vector2.zero, scale);
                }
            }

            /// <summary>建築：四面牆的 UV 以「格」為單位（cellSize 公尺一格），屋頂用貼圖裡全黑的角落。</summary>
            public void AddBuilding(Vector3 center, Vector3 size, Vector2 uvOffset, float cellSize)
            {
                foreach ((Vector3 normal, Vector3 up) in Faces)
                {
                    if (normal == Vector3.down) continue;
                    if (normal == Vector3.up)
                    {
                        AddFace(center, size, normal, up, new Vector2(0.01f, 0.01f), new Vector2(0.02f, 0.02f));
                        continue;
                    }
                    FaceSize(size, normal, up, out float w, out float h);
                    AddFace(center, size, normal, up, uvOffset, new Vector2(w / cellSize, h / cellSize));
                }
            }

            static readonly (Vector3 normal, Vector3 up)[] Faces =
            {
                (Vector3.right, Vector3.up), (Vector3.left, Vector3.up), (Vector3.forward, Vector3.up), (Vector3.back, Vector3.up),
                (Vector3.up, Vector3.forward), (Vector3.down, Vector3.forward),
            };

            static void FaceSize(Vector3 size, Vector3 normal, Vector3 up, out float width, out float height)
            {
                Vector3 right = Vector3.Cross(up, -normal);
                width = Mathf.Abs(Vector3.Dot(size, right));
                height = Mathf.Abs(Vector3.Dot(size, up));
            }

            /// <summary>從外面看這一面：右方是 cross(up, -normal)；四個角左下、右下、右上、左上，依順時針組成兩個三角形。</summary>
            void AddFace(Vector3 center, Vector3 size, Vector3 normal, Vector3 up, Vector2 uvFrom, Vector2 uvSize)
            {
                Vector3 right = Vector3.Cross(up, -normal);
                Vector3 half = size / 2f;
                Vector3 faceCenter = center + Vector3.Scale(normal, half);
                Vector3 r = right * Mathf.Abs(Vector3.Dot(half, right));
                Vector3 u = up * Mathf.Abs(Vector3.Dot(half, up));
                int i = _vertices.Count;
                _vertices.Add(faceCenter - r - u);
                _vertices.Add(faceCenter + r - u);
                _vertices.Add(faceCenter + r + u);
                _vertices.Add(faceCenter - r + u);
                for (int k = 0; k < 4; k++) _normals.Add(normal);
                _uv.Add(uvFrom);
                _uv.Add(uvFrom + new Vector2(uvSize.x, 0f));
                _uv.Add(uvFrom + uvSize);
                _uv.Add(uvFrom + new Vector2(0f, uvSize.y));
                _triangles.Add(i);
                _triangles.Add(i + 3);
                _triangles.Add(i + 2);
                _triangles.Add(i);
                _triangles.Add(i + 2);
                _triangles.Add(i + 1);
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                if (_vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(_vertices);
                mesh.SetNormals(_normals);
                mesh.SetUVs(0, _uv);
                mesh.SetTriangles(_triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
