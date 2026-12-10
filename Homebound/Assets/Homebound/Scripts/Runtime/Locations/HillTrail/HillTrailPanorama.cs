using System.Collections.Generic;
using UnityEngine;
using S = Homebound.Runtime.Locations.HillTrailSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 山上的步道的遠景（從觀景台看出去的城市、山、天空）。鏡頭的遠裁切面只有 1500 公尺，所以城市和山都是「縮小、拉近」的模型
    /// （<see cref="HillTrailSpec.PanoramaScale"/>：從觀景台看過去的角度大小和真的一樣）。全部用 Hill Nature 的遠景模式（頂點色 × 紋理、不投影），
    /// 一種材質一個網格；遠的東西靠霧（空氣透視）一層一層變淡。
    /// <list type="bullet">
    /// <item>山腳的平地：森林和田（一大圈，一直到 1420 公尺）；城市的地面（觀景台的左邊 115 度到右邊 52 度、240–1250 公尺）蓋在上面，
    /// 地圖（道路、屋頂、公園、河）照世界座標畫（<see cref="CityTexture"/>）。</item>
    /// <item>房子（約 1450 棟，牆有窗、屋頂一種顏色）：靠車站的地方比較高、比較密，山腳是一戶一戶的住宅和田。河上、大路上、公園裡、電車線下不放。</item>
    /// <item>高架的電車線（軌道面高 3.5 公尺：真實約 10 公尺）：從左後方斜斜地橫過山腳的城市，兩側有隔音牆，每 10 公尺一根橋墩；
    /// 車站在稍微偏左的地方（加寬的月台、長長的雨棚、橋下的站房）。</item>
    /// <item>遠景的電車（<see cref="HillTrailTrain"/>）：四列 10 節的電車（銀色的車身、一條和遊戲裡的電車一樣顏色的色帶），兩個方向來回，在車站停 20 秒，很慢地橫過畫面。</item>
    /// <item>城市後面、地平線上三層一層比一層淡的山（最遠的偏藍）。</item>
    /// <item>天空的半球（Homebound/Hill Sky）：秋天的藍、地平線的霾、太陽和光暈、鱗雲。</item>
    /// </list>
    /// 沒有任何文字、招牌、標誌；電車的配色不是任何業者的配色（同遊戲裡的電車）。
    /// </summary>
    public static class HillTrailPanorama
    {
        public const string SkyName = "天空";

        /// <summary>城市的地圖畫的範圍（世界的 x、z）：包住城市的那一塊扇形。</summary>
        public static readonly Rect CityRect = Rect.MinMaxRect(-1260f, -490f, 1000f, 1310f);
        /// <summary>河（從左後方流到右邊、在電車線的另一側），一點一點連起來；寬 24 公尺（縮小後：真實約 70 公尺）。</summary>
        static readonly Vector2[] River =
        {
            new Vector2(-1260f, 330f), new Vector2(-800f, 420f), new Vector2(-350f, 500f), new Vector2(0f, 530f), new Vector2(380f, 520f),
            new Vector2(760f, 580f), new Vector2(1000f, 650f),
        };
        const float RiverHalfWidth = 12f;
        /// <summary>城市的大路（沿 X、沿 Z 的幾條，縮小後寬 5 公尺）。</summary>
        static readonly float[] MajorRoadsX = { -760f, -380f, 150f, 520f };
        static readonly float[] MajorRoadsZ = { 120f, 700f, 960f, 1180f };

        // ---- 城市的配置（地圖和房子共用：房子不會蓋在河上、大路上、公園裡） ----

        /// <summary>從觀景台看，這一點在不在城市的扇形裡（角度、距離）。</summary>
        public static bool InCitySector(float x, float z, float nearMargin = 0f)
        {
            Vector3 eye = S.PanoramaEye;
            float dx = x - eye.x, dz = z - eye.z;
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            if (d < S.CityNear + nearMargin || d > S.CityFar) return false;
            float angle = Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;
            return angle >= S.CityLeftAngle && angle <= S.CityRightAngle;
        }

        public static float RiverDistance(float x, float z)
        {
            var p = new Vector2(x, z);
            float best = float.PositiveInfinity;
            for (int i = 1; i < River.Length; i++)
            {
                Vector2 a = River[i - 1], ab = River[i] - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }
            return best;
        }

        static bool OnMajorRoad(float x, float z, float margin)
        {
            foreach (float rx in MajorRoadsX) if (Mathf.Abs(x - rx) < 3.5f + margin) return true;
            foreach (float rz in MajorRoadsZ) if (Mathf.Abs(z - rz) < 3.5f + margin) return true;
            return false;
        }

        static bool InPark(float x, float z) => HomeStreetMaterials.Fbm(x / 1700f + 0.37f, z / 1700f + 0.61f, 9, 2, 311) > 0.70f;

        /// <summary>高架橋的全長（中心在 From、To 的中點）：兩端各多出一列電車長＋10 公尺，跑到端頭的電車整列都在橋上。</summary>
        public static float ViaductLength => S.RailwayLength + 2f * (HillTrailTrain.TrainLength + 10f);

        /// <summary>電車線（高架橋）的中心線到這一點的距離。</summary>
        public static float RailwayDistance(float x, float z)
        {
            var p = new Vector2(x, z);
            var a = new Vector2(S.RailwayFrom.x, S.RailwayFrom.z);
            var b = new Vector2(S.RailwayTo.x, S.RailwayTo.z);
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        /// <summary>城市的地面比蓋房子的扇形左右各寬這麼多度（兩側是田和森林）。</summary>
        public const float CityGroundExtraLeft = 35f, CityGroundExtraRight = 53f;

        /// <summary>
        /// 這一點有多「鄉下」：0 是城市（蓋房子的扇形裡、離兩側的邊 14 度以上），往扇形的邊和外面慢慢變成 1（田和森林）。
        /// 地圖的田、森林和房子的密度都照這個，城市不會在一條直直的線上突然結束。
        /// </summary>
        public static float Rural(float x, float z)
        {
            Vector3 eye = S.PanoramaEye;
            float angle = Mathf.Atan2(x - eye.x, z - eye.z) * Mathf.Rad2Deg;
            float outside = Mathf.Max(S.CityLeftAngle - angle, angle - S.CityRightAngle);
            return Mathf.InverseLerp(-14f, 12f, outside);
        }

        /// <summary>這一點離山腳多遠（從觀景台量的距離減掉城市開始的距離）：越近山腳越是田和住宅。</summary>
        static float FromFoot(float x, float z)
        {
            Vector3 eye = S.PanoramaEye;
            return Mathf.Sqrt((x - eye.x) * (x - eye.x) + (z - eye.z) * (z - eye.z)) - S.CityNear;
        }

        /// <summary>
        /// 城市的地圖（1024 × 1024，一像素約 2.2 × 1.8 公尺，縮小後的公尺）：照世界座標畫——屋頂的顏色密密麻麻、格子狀的小路和大路、
        /// 一條河、公園的樹（秋天的顏色）、電車線底下的一條、靠近山腳是田和森林。房子用同一套判斷（不蓋在河上、大路上、公園裡）。
        /// </summary>
        public static Texture2D CityTexture(int seed)
        {
            const int size = 1024;
            Texture2D tex = HomeStreetMaterials.NewTexture("HillCityMap", size, size, clamp: true);
            var p = new Color[size * size];
            Color[] roofs =
            {
                new Color(0.42f, 0.42f, 0.43f), new Color(0.30f, 0.31f, 0.33f), new Color(0.50f, 0.40f, 0.32f), new Color(0.36f, 0.42f, 0.50f),
                new Color(0.55f, 0.34f, 0.26f), new Color(0.66f, 0.65f, 0.62f), new Color(0.24f, 0.25f, 0.27f),
            };
            for (int py = 0; py < size; py++)
            {
                float z = Mathf.Lerp(CityRect.yMin, CityRect.yMax, (py + 0.5f) / size);
                for (int px = 0; px < size; px++)
                {
                    float x = Mathf.Lerp(CityRect.xMin, CityRect.xMax, (px + 0.5f) / size);
                    int bx = px / 2, by = py / 2;
                    Color c = roofs[(int)(HomeStreetMaterials.Hash01(bx, by, seed) * roofs.Length) % roofs.Length];
                    c *= 0.85f + 0.3f * HomeStreetMaterials.Hash01(bx, by, seed + 1);
                    if (HomeStreetMaterials.Hash01(px, py, seed + 2) > 0.8f) c = new Color(0.38f, 0.37f, 0.35f);
                    float foot = FromFoot(x, z);
                    bool countryside = foot < 90f && HomeStreetMaterials.Fbm(x / 900f + 0.3f, z / 900f + 0.7f, 12, 2, seed + 7) < 0.62f - foot / 250f;
                    // 城市的扇形的兩側：越往外越是田和森林（地面比蓋房子的範圍寬，兩側不會是一條直直的邊）
                    float rural = Rural(x, z);
                    if (!countryside && rural > 0f) countryside = HomeStreetMaterials.Fbm(x / 700f + 0.1f, z / 700f + 0.9f, 12, 2, seed + 13) < rural * 1.05f - 0.05f;
                    if (countryside)
                    {
                        bool field = HomeStreetMaterials.Hash01(Mathf.FloorToInt(x / 9f), Mathf.FloorToInt(z / 6f), seed + 8) > 0.4f;
                        c = field ? new Color(0.56f, 0.49f, 0.33f) * (0.9f + 0.15f * HomeStreetMaterials.Hash01(Mathf.FloorToInt(x / 9f), Mathf.FloorToInt(z / 6f), seed + 9))
                                  : new Color(0.30f, 0.34f, 0.17f);
                    }
                    if (InPark(x, z))
                        c = Color.Lerp(new Color(0.32f, 0.37f, 0.17f), new Color(0.64f, 0.46f, 0.18f), HomeStreetMaterials.Hash01(bx, by, seed + 4)) * (0.8f + 0.3f * HomeStreetMaterials.Hash01(px, py, seed + 6));
                    // 小路（每 24 公尺左右一條）、大路
                    if (Mathf.Repeat(x + 7f * Mathf.Floor(z / 140f), 24f) < 1.6f || Mathf.Repeat(z + 5f * Mathf.Floor(x / 160f), 22f) < 1.5f) c = new Color(0.47f, 0.46f, 0.44f);
                    if (OnMajorRoad(x, z, 0f)) c = new Color(0.31f, 0.31f, 0.32f);
                    // 電車線的下面
                    if (RailwayDistance(x, z) < 3.4f) c = new Color(0.36f, 0.35f, 0.33f);
                    // 河：深一點的藍灰色，兩岸有一點綠
                    float river = RiverDistance(x, z);
                    if (river < RiverHalfWidth + 3f) c = river < RiverHalfWidth ? new Color(0.30f, 0.37f, 0.42f) : new Color(0.34f, 0.40f, 0.21f);
                    c.a = 1f;
                    p[py * size + px] = c;
                }
            }
            return HomeStreetMaterials.Finish(tex, p);
        }

        /// <summary>建出遠景；回傳四列電車的物件（<see cref="HillTrailTrain"/> 每幀移動它們）。</summary>
        public static List<Transform> Build(HillTrailContext c)
        {
            var random = new System.Random(c.Seed + 211);
            BuildPlain(c);
            BuildCityGround(c);
            BuildBuildings(c, random);
            BuildRailway(c);
            List<Transform> trains = BuildTrains(c);
            BuildMountains(c);
            BuildSky(c);
            return trains;
        }

        // ---- 地面 ----

        /// <summary>山腳的平地：森林和田（以稜線的中間為圓心，半徑 300–1420 公尺的一大圈），比地形的最低處再低一點（被地形、城市的地面蓋住的地方看不到）。</summary>
        static void BuildPlain(HillTrailContext c)
        {
            HillTrailNatureMesh mesh = c.Far(c.M.FarLand);
            var center = new Vector3(0f, 0f, 24f);
            const int sectors = 72;
            float[] rings = { 300f, 420f, 600f, 850f, 1150f, 1420f };
            float y = HillTrailTerrain.TerrainFloor - 0.2f;
            int start = mesh.VertexCount;
            for (int j = 0; j < rings.Length; j++)
            {
                for (int i = 0; i <= sectors; i++)
                {
                    float a = i * Mathf.PI * 2f / sectors;
                    var pos = new Vector3(center.x + Mathf.Sin(a) * rings[j], y, center.z + Mathf.Cos(a) * rings[j]);
                    float patch = HomeStreetMaterials.Fbm(pos.x / 3000f + 0.5f, pos.z / 3000f + 0.5f, 5, 2, 73);
                    Color tint = Color.Lerp(new Color(0.92f, 0.98f, 0.88f), new Color(1.1f, 0.95f, 0.78f), patch);
                    mesh.Vertex(pos, Vector3.up, tint, new Vector2(pos.x, pos.z), Vector4.zero);
                }
            }
            int row = sectors + 1;
            for (int j = 0; j < rings.Length - 1; j++)
                for (int i = 0; i < sectors; i++)
                {
                    int a = start + j * row + i, b = a + row;
                    // 從上面看順時針（角度往 +X 轉是順時針）
                    mesh.Triangle(a, b, b + 1);
                    mesh.Triangle(a, b + 1, a + 1);
                }
        }

        /// <summary>城市的地面：從觀景台看的扇形（每 3 度、九圈），地圖照世界座標貼（<see cref="CityRect"/>）。</summary>
        static void BuildCityGround(HillTrailContext c)
        {
            HillTrailNatureMesh mesh = c.Far(c.M.CityGround);
            Vector3 eye = S.PanoramaEye;
            float[] rings = { S.CityNear, 300f, 380f, 480f, 600f, 750f, 920f, 1100f, S.CityFar };
            float left = S.CityLeftAngle - CityGroundExtraLeft, right = S.CityRightAngle + CityGroundExtraRight;
            int sectors = Mathf.CeilToInt((right - left) / 3f);
            int start = mesh.VertexCount;
            for (int j = 0; j < rings.Length; j++)
            {
                for (int i = 0; i <= sectors; i++)
                {
                    float a = Mathf.Lerp(left, right, (float)i / sectors) * Mathf.Deg2Rad;
                    var pos = new Vector3(eye.x + Mathf.Sin(a) * rings[j], S.PlainY, eye.z + Mathf.Cos(a) * rings[j]);
                    var uv = new Vector2(Mathf.InverseLerp(CityRect.xMin, CityRect.xMax, pos.x), Mathf.InverseLerp(CityRect.yMin, CityRect.yMax, pos.z));
                    mesh.Vertex(pos, Vector3.up, Color.white, uv, Vector4.zero);
                }
            }
            int row = sectors + 1;
            for (int j = 0; j < rings.Length - 1; j++)
                for (int i = 0; i < sectors; i++)
                {
                    int a = start + j * row + i, b = a + row;
                    mesh.Triangle(a, b, b + 1);
                    mesh.Triangle(a, b + 1, a + 1);
                }
        }

        // ---- 房子 ----

        static readonly Color[] WallColors =
        {
            new Color(0.90f, 0.88f, 0.84f), new Color(0.82f, 0.76f, 0.64f), new Color(0.72f, 0.72f, 0.71f), new Color(0.68f, 0.58f, 0.46f),
            new Color(0.64f, 0.48f, 0.40f), new Color(0.86f, 0.85f, 0.80f), new Color(0.58f, 0.60f, 0.62f),
        };
        static readonly Color[] RoofColors =
        {
            new Color(0.30f, 0.31f, 0.33f), new Color(0.36f, 0.42f, 0.50f), new Color(0.46f, 0.36f, 0.28f), new Color(0.55f, 0.32f, 0.24f),
            new Color(0.62f, 0.62f, 0.60f), new Color(0.22f, 0.23f, 0.25f),
        };

        /// <summary>
        /// 房子（縮小 1/2.9）：住宅（3–3.8 公尺見方、高 2.4–3.2：真實的兩層樓）、公寓和大樓（5–10 公尺寬、高 5–17）、車站附近幾棟高的（16–28）。
        /// 越靠車站越密、越高；山腳（離城市的邊 90 公尺內）多半是田。
        /// </summary>
        static void BuildBuildings(HillTrailContext c, System.Random r)
        {
            HillTrailNatureMesh mesh = c.Far(c.M.Buildings);
            HillTrailNatureMesh roofs = c.Far(c.M.FarPlain);
            Vector3 station = S.RailwayPoint(S.StationAlong);
            int placed = 0;
            for (int attempt = 0; attempt < 30000 && placed < 1450; attempt++)
            {
                float x = Mathf.Lerp(CityRect.xMin, CityRect.xMax, (float)r.NextDouble());
                float z = Mathf.Lerp(CityRect.yMin, CityRect.yMax, (float)r.NextDouble());
                if (!InCitySector(x, z, 6f)) continue;
                float foot = FromFoot(x, z);
                float toStation = Vector2.Distance(new Vector2(x, z), new Vector2(station.x, station.z));
                float density = Mathf.Clamp01(0.35f + 0.65f * Mathf.InverseLerp(500f, 60f, toStation)) * Mathf.Clamp01(foot / 120f + 0.15f)
                    * Mathf.Clamp01(1f - Rural(x, z) * 1.6f);
                if (r.NextDouble() > density) continue;
                if (RiverDistance(x, z) < RiverHalfWidth + 8f || OnMajorRoad(x, z, 5f) || InPark(x, z) || RailwayDistance(x, z) < 9f) continue;
                float tall = Mathf.InverseLerp(420f, 40f, toStation);
                float w, d, h;
                double kind = r.NextDouble();
                if (kind < 0.66 - tall * 0.4)
                {
                    // 住宅（真實約 9–11 公尺見方、兩層樓 7–9 公尺）
                    w = Range(r, 3.0f, 3.8f); d = Range(r, 3.0f, 3.8f); h = Range(r, 2.4f, 3.2f);
                }
                else if (kind < 0.97 - tall * 0.15)
                {
                    // 公寓、店面、辦公大樓（真實 15–30 公尺寬、5–12 層）
                    w = Range(r, 5f, 10f); d = Range(r, 4.5f, 8f); h = Range(r, 5f, 10f + tall * 7f);
                }
                else
                {
                    // 車站附近的大樓（真實 15–25 層）
                    w = Range(r, 8f, 12f); d = Range(r, 8f, 12f); h = Range(r, 16f, 20f + tall * 8f);
                }
                Color wall = WallColors[r.Next(WallColors.Length)] * Range(r, 0.92f, 1.05f);
                Color roof = RoofColors[r.Next(RoofColors.Length)] * Range(r, 0.9f, 1.08f);
                Building(mesh, roofs, new Vector3(x, S.PlainY - 0.3f, z), w, d, h + 0.3f, wall, roof);
                placed++;
            }
        }

        /// <summary>一棟房子：四面牆（窗的紋理一格一個窗：寬 0.9、高 0.75 公尺）、平的屋頂（一種顏色：紋理左下角的白點）。</summary>
        static void Building(HillTrailNatureMesh mesh, HillTrailNatureMesh roofs, Vector3 baseCenter, float w, float d, float h, Color wall, Color roof)
        {
            float x0 = baseCenter.x - w / 2f, x1 = baseCenter.x + w / 2f, z0 = baseCenter.z - d / 2f, z1 = baseCenter.z + d / 2f;
            float y0 = baseCenter.y, y1 = baseCenter.y + h;
            Wall(mesh, new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), y1, wall, Vector3.back);
            Wall(mesh, new Vector3(x1, y0, z1), new Vector3(x0, y0, z1), y1, wall, Vector3.forward);
            Wall(mesh, new Vector3(x0, y0, z1), new Vector3(x0, y0, z0), y1, wall, Vector3.left);
            Wall(mesh, new Vector3(x1, y0, z0), new Vector3(x1, y0, z1), y1, wall, Vector3.right);
            roofs.AddQuad(new Vector3(x0, y1, z0), new Vector3(x0, y1, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0), roof, new Rect(0f, 0f, 1f, 1f));
        }

        /// <summary>一面牆：從 a 到 b（地面，從外面看由左到右）、高到 top；窗的紋理一格寬 0.9、高 0.75 公尺。</summary>
        static void Wall(HillTrailNatureMesh mesh, Vector3 a, Vector3 b, float top, Color color, Vector3 outward)
        {
            float width = Vector3.Distance(a, b), height = top - a.y;
            var uv = new Rect(0.15f, 0f, Mathf.Max(1f, Mathf.Round(width / 0.9f)), Mathf.Max(1f, Mathf.Round(height / 0.75f)));
            mesh.AddQuad(a, new Vector3(a.x, top, a.z), new Vector3(b.x, top, b.z), b, color, uv);
        }

        // ---- 高架的電車線、車站 ----

        static readonly Color Concrete = new Color(0.72f, 0.72f, 0.70f);
        static readonly Color ConcreteShade = new Color(0.60f, 0.60f, 0.58f);

        /// <summary>
        /// 高架橋（縮小 1/2.9）：橋面（厚 0.7、寬 3.8）、兩側的隔音牆（高 0.7：真實約 2 公尺，電車的下半截藏在牆後）、每 10 公尺一根橋墩；
        /// 兩端各再延伸 60 公尺（電車進出畫面時不會懸空）。車站：橋面加寬到 6.5 公尺的島式月台、只蓋月台中間的雨棚、橋下的站房、站前的廣場。
        /// </summary>
        static void BuildRailway(HillTrailContext c)
        {
            HillTrailNatureMesh mesh = c.Far(c.M.FarPlain);
            HillTrailNatureMesh windows = c.Far(c.M.Buildings);
            Vector3 dir = S.RailwayDirection;
            Quaternion rotation = Quaternion.LookRotation(dir, Vector3.up);
            float length = ViaductLength;
            Vector3 mid = (S.RailwayFrom + S.RailwayTo) / 2f;
            Matrix4x4 f = Matrix4x4.TRS(mid, rotation, Vector3.one);
            var white = new Vector2(0.5f, 0.5f);
            float deckTop = S.ViaductHeight;
            const float deckThickness = 0.7f, parapet = 0.7f;
            mesh.AddBox(f, new Vector3(0f, deckTop - deckThickness / 2f, 0f), new Vector3(S.ViaductWidth, deckThickness, length), ConcreteShade, true, Vector2.zero, white);
            foreach (float side in new[] { -1f, 1f })
                mesh.AddBox(f, new Vector3(side * (S.ViaductWidth / 2f - 0.08f), deckTop + parapet / 2f, 0f), new Vector3(0.16f, parapet, length), Concrete, false, Vector2.zero, white);
            for (float s = -length / 2f + 5f; s < length / 2f; s += 10f)
            {
                Vector3 p = mid + dir * s;
                if (!InCitySector(p.x, p.z, -60f) && Vector3.Distance(p, S.PanoramaEye) > S.CityFar + 40f) continue;
                Matrix4x4 pf = Matrix4x4.TRS(new Vector3(p.x, S.PlainY, p.z), rotation, Vector3.one);
                float pierTop = deckTop - deckThickness;
                mesh.AddBox(pf, new Vector3(0f, pierTop / 2f - 0.25f, 0f), new Vector3(3.0f, pierTop + 0.5f, 0.9f), ConcreteShade, false, Vector2.zero, white);
            }
            // 車站：島式月台（橋面加寬到 6.5 公尺）、只蓋月台中間的雨棚（寬 2.6、長 41：真實約 120 公尺；兩側的軌道和電車從上面看得到）、雨棚的柱子
            Vector3 station = S.RailwayPoint(S.StationAlong);
            Matrix4x4 sf = Matrix4x4.TRS(new Vector3(station.x, S.PlainY, station.z), rotation, Vector3.one);
            mesh.AddBox(sf, new Vector3(0f, deckTop - deckThickness / 2f, 0f), new Vector3(6.5f, deckThickness, S.StationLength + 6f), ConcreteShade, true, Vector2.zero, white);
            mesh.AddBox(sf, new Vector3(0f, deckTop + 0.15f, 0f), new Vector3(2.2f, 0.3f, S.StationLength), new Color(0.66f, 0.64f, 0.60f), false, Vector2.zero, white);
            mesh.AddBox(sf, new Vector3(0f, deckTop + 1.9f, 0f), new Vector3(2.6f, 0.15f, S.StationLength * 0.55f), new Color(0.82f, 0.82f, 0.80f), true, Vector2.zero, white);
            for (float s = -S.StationLength * 0.25f; s < S.StationLength * 0.27f; s += 7f)
                mesh.AddBox(sf, new Vector3(0f, deckTop + 1.0f, s), new Vector3(0.16f, 1.7f, 0.16f), new Color(0.55f, 0.56f, 0.58f), false, Vector2.zero, white);
            // 橋下的站房（有窗）、站前的廣場
            Matrix4x4 hall = sf * Matrix4x4.Translate(new Vector3(-6.2f, 0f, -3f));
            windows.AddBox(hall, new Vector3(0f, 1.4f, 0f), new Vector3(8f, 2.8f, 28f), new Color(0.86f, 0.85f, 0.82f), false, new Vector2(1f / 0.9f, 1f / 0.75f), new Vector2(0.15f, 0f));
            var plaza = new Rect(0.5f, 0.5f, 0f, 0f);
            Vector3 p0 = sf.MultiplyPoint3x4(new Vector3(-10.5f, 0.05f, -20f)), p1 = sf.MultiplyPoint3x4(new Vector3(-10.5f, 0.05f, 14f));
            Vector3 p2 = sf.MultiplyPoint3x4(new Vector3(-24f, 0.05f, 14f)), p3 = sf.MultiplyPoint3x4(new Vector3(-24f, 0.05f, -20f));
            mesh.AddQuad(p3, p2, p1, p0, new Color(0.62f, 0.61f, 0.58f), plaza);
        }

        /// <summary>
        /// 四列電車（每列 10 節，縮小 1/2.9：一節 7 公尺、寬 1.02、軌道面到車頂 1.25 公尺）：銀色的車身、深色的窗、
        /// 一條和遊戲裡的電車一樣顏色的色帶（<see cref="TrainExteriorSpec.BandColor"/>）、灰色的車頂。原點在車頭、軌道面，+Z 是前進的方向。
        /// </summary>
        static List<Transform> BuildTrains(HillTrailContext c)
        {
            var list = new List<Transform>();
            for (int k = 0; k < 4; k++)
            {
                var mesh = new HillTrailNatureMesh();
                var white = new Vector2(0.5f, 0.5f);
                for (int i = 0; i < S.TrainCars; i++)
                {
                    float z0 = -i * S.TrainCarLength - 0.08f, z1 = z0 - S.TrainCarLength + 0.16f;
                    float zc = (z0 + z1) / 2f, len = z0 - z1;
                    Matrix4x4 f = Matrix4x4.identity;
                    float w = S.TrainCarWidth;
                    // 車身（軌道面上 0.42–1.25：真實的地板 1.15、車頂 3.62 公尺）、色帶、窗、車頂、車底的機器
                    mesh.AddBox(f, new Vector3(0f, 0.835f, zc), new Vector3(w, 0.83f, len), new Color(0.80f, 0.81f, 0.83f), false, Vector2.zero, white);
                    mesh.AddBox(f, new Vector3(0f, 0.65f, zc), new Vector3(w + 0.012f, 0.055f, len - 0.03f), TrainExteriorSpec.BandColor, false, Vector2.zero, white);
                    mesh.AddBox(f, new Vector3(0f, 0.99f, zc), new Vector3(w + 0.01f, 0.26f, len - 0.9f), new Color(0.12f, 0.14f, 0.17f), false, Vector2.zero, white);
                    mesh.AddBox(f, new Vector3(0f, 1.285f, zc), new Vector3(w - 0.14f, 0.07f, len - 0.3f), new Color(0.50f, 0.51f, 0.52f), false, Vector2.zero, white);
                    mesh.AddBox(f, new Vector3(0f, 0.3f, zc), new Vector3(w - 0.1f, 0.24f, len - 1.1f), new Color(0.18f, 0.18f, 0.19f), false, Vector2.zero, white);
                }
                Mesh built = mesh.Build(S.TrainName + (k + 1));
                c.Generated.Add(built);
                var go = new GameObject(S.TrainName + (k + 1));
                go.transform.SetParent(c.Panorama, false);
                go.AddComponent<MeshFilter>().sharedMesh = built;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = c.M.FarPlain;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
                list.Add(go.transform);
            }
            return list;
        }

        // ---- 丘陵、山 ----

        /// <summary>
        /// 地平線上的山：三層（1300、1370、1430 公尺：城市的遠端 1250 公尺的後面），每一層是一串高高低低的山峰（每層 18–26 座、寬 4–14 度），
        /// 一層比一層高、一層比一層淡、偏藍（空氣透視；霧只再加一部分，三層分得出來）。
        /// 山頂比觀景台的眼睛高 0.3–2.8 度（真實是 15–40 公里外的 1000–2000 公尺級的山；推估）。整圈都有，背後的比較低；
        /// 右邊（太陽那一側、西）的山比較高，逆光時是剪影。
        /// </summary>
        static void BuildMountains(HillTrailContext c)
        {
            HillTrailNatureMesh mesh = c.Far(c.M.Mountains);
            Vector3 eye = S.PanoramaEye;
            (float distance, Color color, float lift, int seed)[] layers =
            {
                (1430f, new Color(0.52f, 0.59f, 0.70f), 1.0f, 17),
                (1370f, new Color(0.42f, 0.49f, 0.56f), 0.75f, 29),
                (1300f, new Color(0.33f, 0.40f, 0.41f), 0.48f, 43),
            };
            const int steps = 360;
            foreach ((float distance, Color color, float lift, int seed) in layers)
            {
                var random = new System.Random(seed);
                int count = 18 + random.Next(9);
                var peaks = new (float at, float width, float height)[count];
                for (int k = 0; k < count; k++)
                    peaks[k] = ((float)random.NextDouble() * 360f - 180f, 4f + (float)random.NextDouble() * 10f, 0.6f + (float)random.NextDouble() * 2.2f);
                int start = mesh.VertexCount;
                for (int i = 0; i <= steps; i++)
                {
                    float a = -180f + 360f * i / steps;
                    float rad = a * Mathf.Deg2Rad;
                    // 山峰疊起來（取最高的那一座，再加一點旁邊的），山腳連成一條稜線
                    float ridge = 0.25f;
                    foreach ((float at, float width, float height) in peaks)
                    {
                        float d = Mathf.DeltaAngle(a, at) / width;
                        ridge = Mathf.Max(ridge, height * Mathf.Exp(-d * d) + 0.12f * height * Mathf.Exp(-d * d * 0.25f));
                    }
                    ridge += 0.06f * Mathf.Sin(rad * 37f + seed) + 0.04f * Mathf.Sin(rad * 91f + seed * 0.3f);
                    float peakDeg = ridge * lift;
                    // 右邊（太陽那一側）比較高；正後方（−Z）低一點
                    peakDeg *= Mathf.Lerp(1.2f, 0.65f, Mathf.Clamp01(-Mathf.Cos(rad - 0.9f) * 0.5f + 0.5f));
                    float top = eye.y + Mathf.Tan(peakDeg * Mathf.Deg2Rad) * distance;
                    var dir = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
                    Vector3 bottom = eye + dir * distance;
                    bottom.y = S.PlainY - 4f;
                    Vector3 crest = eye + dir * (distance + 15f);
                    crest.y = top;
                    Vector3 normal = (-dir + Vector3.up * 0.6f).normalized;
                    mesh.Vertex(bottom, normal, color * 0.9f, new Vector2(bottom.x, bottom.y), Vector4.zero);
                    mesh.Vertex(crest, normal, color, new Vector2(crest.x, crest.y), Vector4.zero);
                }
                for (int i = 0; i < steps; i++)
                {
                    int a = start + i * 2, b = a + 2;
                    mesh.Triangle(a, a + 1, b + 1);
                    mesh.Triangle(a, b + 1, b);
                }
            }
        }

        // ---- 天空 ----

        /// <summary>天空的半球（半徑 1380 公尺，從地平線下 12 度到天頂；從裡面看，著色器剔除外側的面）：一個網格、不投影。</summary>
        static void BuildSky(HillTrailContext c)
        {
            const float radius = 1380f;
            const int longitude = 48, latitude = 18;
            var center = new Vector3(0f, 0f, 24f);
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int j = 0; j <= latitude; j++)
            {
                float elevation = Mathf.Lerp(-12f, 90f, (float)j / latitude) * Mathf.Deg2Rad;
                for (int i = 0; i <= longitude; i++)
                {
                    float a = i * Mathf.PI * 2f / longitude;
                    vertices.Add(center + new Vector3(Mathf.Cos(elevation) * Mathf.Sin(a), Mathf.Sin(elevation), Mathf.Cos(elevation) * Mathf.Cos(a)) * radius);
                }
            }
            int row = longitude + 1;
            for (int j = 0; j < latitude; j++)
                for (int i = 0; i < longitude; i++)
                {
                    int a = j * row + i, b = a + row;
                    // 從外面看順時針（著色器 Cull Front：畫的是從裡面看到的那一面）
                    triangles.Add(a);
                    triangles.Add(a + 1);
                    triangles.Add(b);
                    triangles.Add(a + 1);
                    triangles.Add(b + 1);
                    triangles.Add(b);
                }
            var mesh = new Mesh { name = "HillSkyDome" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            c.Generated.Add(mesh);
            var go = new GameObject(SkyName);
            go.transform.SetParent(c.Panorama, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = c.M.Sky;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
        }

        static float Range(System.Random r, float min, float max) => min + (float)r.NextDouble() * (max - min);
    }
}
