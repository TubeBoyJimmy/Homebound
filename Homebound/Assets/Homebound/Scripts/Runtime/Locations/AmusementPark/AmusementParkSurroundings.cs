using System.Collections.Generic;
using UnityEngine;
using S = Homebound.Runtime.Locations.AmusementParkSpec;
using P = Homebound.Runtime.Locations.AmusementParkParts;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 廣場以外看得到的東西（都不能走過去，沒有碰撞體）：
    /// <list type="bullet">
    /// <item>園區的其他地方：步道旁的路燈（燈點）、餐廳、休息處、大門、機械室這幾棟低的房子（窗亮著）、很多棵秋天的樹。</item>
    /// <item>遠處的遊樂設施：東邊的雲霄飛車（紅色的軌道、柱子，軌道上一排小燈）、西邊的鞦韆塔（頂上的轉盤和吊著的座椅慢慢轉，一圈 40 秒）。</item>
    /// <item>城市（園區外 170–1,420 公尺）：很暗的建築剪影（住宅、公寓；南偏西是市中心的高樓，剛好在夕陽那一側），
    /// 窗的燈、路燈、高架道路上的車燈都是燈點；窗的燈有各自的門檻，開燈的比例慢慢加大時一盞一盞亮起來。高樓頂上紅色的航空障礙燈（不閃）。</item>
    /// <item>天空（Homebound/Amusement Sky 著色器）：以鏡頭為中心的球。</item>
    /// <item>從上面看的人群（<see cref="AmusementParkContext.CrowdGroupName"/>）：坐觀覽車時才打開（真的背景人物留在廣場，看不到），
    /// 在站著的人的位置和一半的長椅上放很簡單的人形（從 40 公尺高看下去只是一個個小人）。</item>
    /// </list>
    /// 城市分成八個扇形，每個扇形一個網格（還能被視錐剔除）。
    /// </summary>
    public static class AmusementParkSurroundings
    {
        public const string SwingTowerRotorName = "鞦韆塔的轉盤";
        public const string ParkGroupName = "Park";
        public const string SkyName = "Sky";

        /// <summary>園區的範圍（城市從外面開始）。</summary>
        public static readonly Rect ParkArea = Rect.MinMaxRect(-125f, -115f, 125f, 120f);
        /// <summary>市中心（夕陽那一側）：高樓集中在這附近。</summary>
        public static readonly Vector3 Downtown = new Vector3(-330f, 0f, -880f);

        public struct Result
        {
            public Transform SwingRotor;
            public GameObject Crowd;
            public MeshRenderer Sky;
        }

        public static Result Build(AmusementParkContext c)
        {
            var result = new Result();
            Transform park = AmusementParkContext.Group(c.World, ParkGroupName);
            BuildParkGrounds(c, park);
            BuildCoaster(c, park);
            result.SwingRotor = BuildSwingTower(c, park);
            BuildCity(c);
            result.Crowd = BuildCrowd(c);
            result.Sky = BuildSky(c);
            return result;
        }

        static float R(System.Random r, float a, float b) => AmusementParkContext.Range(r, a, b);

        // ---- 園區 ----

        static void BuildParkGrounds(AmusementParkContext c, Transform park)
        {
            AmusementParkMaterials m = c.M;
            var r = new System.Random(5150);
            AmusementParkLightPoints lamps = c.LightPoints(park);
            HomeStreetMeshBuilder poles = c.Mesh(m.MetalDark, park, Vector3.zero);
            Color lampColor = new Color(1f, 0.80f, 0.58f);
            // 步道旁的路燈（每 16 公尺一支：細的柱子、頂上一顆燈）
            void LampRow(Vector3 a, Vector3 b, float side)
            {
                int n = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(a, b) / 16f));
                Vector3 dir = (b - a).normalized;
                Vector3 off = Vector3.Cross(Vector3.up, dir) * side;
                for (int i = 0; i <= n; i++)
                {
                    Vector3 p = Vector3.Lerp(a, b, (float)i / n) + off;
                    poles.AddCylinder(p, p + Vector3.up * 3.8f, 0.06f, 0.045f, 6, false, false);
                    lamps.Add(p + Vector3.up * 3.9f, lampColor, 0.12f, 12f);
                    lamps.AddPool(p, lampColor, 5f, 0.04f);
                }
            }
            LampRow(new Vector3(0f, 0f, -10f), new Vector3(0f, 0f, -70f), 3.0f);
            LampRow(new Vector3(-60f, 0f, -3f), new Vector3(60f, 0f, -3f), -1.9f);
            LampRow(new Vector3(-30f, 0f, 0f), new Vector3(-30f, 0f, 44f), 1.9f);
            LampRow(new Vector3(30f, 0f, 0f), new Vector3(30f, 0f, 44f), -1.9f);
            LampRow(new Vector3(-28f, 0f, 44.5f), new Vector3(28f, 0f, 44.5f), -1.9f);

            // 低的房子：餐廳、休息處、大門、洗手間
            Building(c, park, new Vector3(42f, 0f, -32f), new Vector3(22f, 6.5f, 15f), MatteColor.RoofRedBrown, r);
            Building(c, park, new Vector3(-44f, 0f, -30f), new Vector3(15f, 4.8f, 10f), MatteColor.RoofBlueGray, r);
            Building(c, park, new Vector3(0f, 0f, -78f), new Vector3(26f, 7.5f, 9f), MatteColor.RoofBlueGray, r);
            Building(c, park, new Vector3(24f, 0f, 54f), new Vector3(9f, 3.6f, 6f), MatteColor.RoofBlueGray, r);
            Building(c, park, new Vector3(-52f, 0f, 62f), new Vector3(18f, 5.5f, 12f), MatteColor.RoofRedBrown, r);

            // 樹：園區的邊、步道和設施之間
            Material[] autumn = { m.FoliageYellow, m.FoliageOrange, m.FoliageRed, m.FoliageGreen, m.FoliageGreen, m.FoliageOrange, m.FoliageDark };
            for (int i = 0; i < 110; i++)
            {
                Vector3 p;
                int guard = 0;
                do
                {
                    p = new Vector3(R(r, ParkArea.xMin + 4f, ParkArea.xMax - 4f), 0f, R(r, ParkArea.yMin + 4f, ParkArea.yMax - 4f));
                    guard++;
                }
                while (guard < 30 && !TreeSpot(p));
                if (guard >= 30) continue;
                P.Tree(c, park, p, R(r, 7f, 12f), R(r, 2.6f, 4.0f), 2.8f, autumn[r.Next(autumn.Length)], r, collider: false, clumps: 4, detail: 0);
            }
        }

        /// <summary>這裡可以種樹嗎：不在廣場、步道、設施、房子上。</summary>
        static bool TreeSpot(Vector3 p)
        {
            if (p.x > -24f && p.x < 24f && p.z > -10f && p.z < 47f) return false; // 廣場、攤位、觀覽車
            if (Mathf.Abs(p.x) < 5f && p.z < -8f) return false;                  // 往大門的步道
            if (p.z > -6.5f && p.z < 0f) return false;                           // 東西向的步道
            if (Mathf.Abs(Mathf.Abs(p.x) - 30f) < 4f && p.z > -6f && p.z < 48f) return false;
            if (p.z > 41f && p.z < 49f && Mathf.Abs(p.x) < 34f) return false;
            if (p.x > 34f && p.x < 100f && p.z > -25f && p.z < 85f && Random01(p) < 0.6f) return false; // 雲霄飛車那一帶少一點
            if ((p - S.SwingTowerCenter).sqrMagnitude < 14f * 14f) return false;
            foreach (Vector3 b in new[] { new Vector3(42f, 0f, -32f), new Vector3(-44f, 0f, -30f), new Vector3(0f, 0f, -78f), new Vector3(24f, 0f, 54f), new Vector3(-52f, 0f, 62f) })
                if (Mathf.Abs(p.x - b.x) < 14f && Mathf.Abs(p.z - b.z) < 11f) return false;
            return true;
        }

        static float Random01(Vector3 p) => HomeStreetMaterials.Hash01(Mathf.RoundToInt(p.x * 7f), Mathf.RoundToInt(p.z * 7f), 77);

        /// <summary>一棟低的房子：米色的牆、斜一點的屋頂（顏色）、一圈亮著的窗（發光）、門口一盞燈（燈點）。</summary>
        static void Building(AmusementParkContext c, Transform park, Vector3 at, Vector3 size, MatteColor roof, System.Random r)
        {
            AmusementParkMaterials m = c.M;
            c.Mesh(m.ParkWall, park, Vector3.zero).AddBox(at + Vector3.up * (size.y / 2f), size, bottom: false);
            HomeStreetMeshBuilder matte = c.Mesh(m.Matte.Material, park, Vector3.zero);
            P.Box(matte, at + Vector3.up * (size.y + 0.25f), new Vector3(size.x + 0.8f, 0.5f, size.z + 0.8f), AmusementPalette.Uv(roof));
            HomeStreetMeshBuilder glow = c.Mesh(m.GondolaWindowGlow, park, Vector3.zero);
            float wy = Mathf.Min(2.2f, size.y * 0.45f);
            foreach (float sz in new[] { -1f, 1f })
                for (float x = -size.x / 2f + 1.5f; x < size.x / 2f - 1f; x += 3f)
                    if (r.NextDouble() < 0.75)
                        glow.AddBox(at + new Vector3(x, wy, sz * (size.z / 2f + 0.01f)), new Vector3(1.6f, 1.2f, 0.04f));
            c.LightPoints(park).Add(at + new Vector3(0f, 3.0f, -size.z / 2f - 0.5f), new Color(1f, 0.82f, 0.6f), 0.15f, 10f);
            c.LightPoints(park).AddPool(at + new Vector3(0f, 0f, -size.z / 2f - 2.5f), new Color(1f, 0.82f, 0.6f), 4.5f, 0.06f);
        }

        // ---- 雲霄飛車（東邊，只是遠景） ----

        static void BuildCoaster(AmusementParkContext c, Transform park)
        {
            AmusementParkMaterials m = c.M;
            // 軌道的中心線（封閉的迴圈）：x、z 和高度
            Vector3[] control =
            {
                new Vector3(44f, 3f, -12f), new Vector3(44f, 12f, 6f), new Vector3(46f, 26f, 26f), new Vector3(54f, 27f, 34f), new Vector3(64f, 9f, 40f),
                new Vector3(78f, 18f, 46f), new Vector3(90f, 12f, 60f), new Vector3(84f, 6f, 76f), new Vector3(68f, 14f, 78f), new Vector3(58f, 8f, 62f),
                new Vector3(72f, 16f, 30f), new Vector3(86f, 10f, 14f), new Vector3(80f, 5f, -6f), new Vector3(62f, 4f, -18f),
            };
            var points = new List<Vector3>();
            int n = control.Length;
            for (int i = 0; i < n; i++)
            {
                Vector3 p0 = control[(i - 1 + n) % n], p1 = control[i], p2 = control[(i + 1) % n], p3 = control[(i + 2) % n];
                int steps = Mathf.Max(4, Mathf.RoundToInt(Vector3.Distance(p1, p2) / 1.6f));
                for (int s = 0; s < steps; s++)
                {
                    float t = (float)s / steps;
                    points.Add(CatmullRom(p0, p1, p2, p3, t));
                }
            }
            HomeStreetMeshBuilder track = c.Mesh(m.RideSteel, park, Vector3.zero);
            HomeStreetMeshBuilder support = c.Mesh(m.WheelPaint, park, Vector3.zero);
            AmusementParkLightPoints lights = c.LightPoints(park);
            for (int i = 0; i < points.Count; i++)
            {
                Vector3 a = points[i], b = points[(i + 1) % points.Count];
                Vector3 dir = (b - a).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, dir).normalized * 0.55f;
                track.AddCylinder(a + side, b + side, 0.07f, 0.07f, 4, false, false);
                track.AddCylinder(a - side, b - side, 0.07f, 0.07f, 4, false, false);
                track.AddCylinder(a + Vector3.down * 0.35f, b + Vector3.down * 0.35f, 0.12f, 0.12f, 4, false, false);
                if (i % 2 == 0) track.AddCylinder(a + side, a - side, 0.04f, 0.04f, 4, false, false);
                if (i % 5 == 0 && a.y > 1.5f)
                {
                    support.AddCylinder(new Vector3(a.x, 0f, a.z), a + Vector3.down * 0.4f, 0.18f, 0.14f, 6, false, false);
                    if (a.y > 12f) support.AddCylinder(new Vector3(a.x + side.x * 4f, 0f, a.z + side.z * 4f), a + Vector3.down * 0.4f, 0.12f, 0.10f, 5, false, false);
                }
                if (i % 2 == 0) lights.Add(a + Vector3.down * 0.5f, new Color(1f, 0.9f, 0.75f), 0.08f, 9f, 0f, i * 0.013f, 0.15f);
            }
        }

        static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        // ---- 鞦韆塔（西邊，只是遠景；頂上的轉盤慢慢轉） ----

        static Transform BuildSwingTower(AmusementParkContext c, Transform park)
        {
            AmusementParkMaterials m = c.M;
            Vector3 at = S.SwingTowerCenter;
            const float height = 19f;
            HomeStreetMeshBuilder paint = c.Mesh(m.WheelPaint, park, Vector3.zero);
            paint.AddCylinder(at, at + Vector3.up * height, 0.9f, 0.6f, 12, false, true);
            c.Mesh(m.Curb, park, Vector3.zero).AddCylinder(at + Vector3.down * 0.1f, at + Vector3.up * 0.5f, 7.5f, 7.2f, 28, false, true);
            // 轉盤（會轉的群組）：傘形的頂、一圈燈、16 張吊著的座椅（往外斜：轉的時候被甩出去的樣子）
            Transform rotor = AmusementParkContext.Group(park, SwingTowerRotorName);
            rotor.localPosition = at + Vector3.up * (height - 1.5f);
            HomeStreetMeshBuilder top = c.Mesh(m.Glossy.Material, rotor, Vector3.zero);
            P.Cylinder(top, Vector3.zero, Vector3.up * 1.6f, 6.2f, 0.5f, 24, AmusementPalette.Uv(GlossyColor.PaintRed), true, true);
            AmusementParkLightPoints lights = c.LightPoints(rotor);
            for (int i = 0; i < 48; i++)
            {
                float a = i * Mathf.PI * 2f / 48f;
                lights.Add(new Vector3(Mathf.Cos(a) * 6.25f, 0.05f, Mathf.Sin(a) * 6.25f), i % 2 == 0 ? new Color(1f, 0.85f, 0.55f) : new Color(1f, 0.55f, 0.5f), 0.1f, 10f, 0f, i / 48f, 0.2f);
            }
            HomeStreetMeshBuilder chains = c.Mesh(m.MetalDark, rotor, Vector3.zero);
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI * 2f / 16f;
                var hang = new Vector3(Mathf.Cos(a) * 5.4f, 0f, Mathf.Sin(a) * 5.4f);
                Vector3 seat = new Vector3(Mathf.Cos(a) * 8.2f, -6.5f, Mathf.Sin(a) * 8.2f);
                chains.AddCylinder(hang, seat, 0.03f, 0.03f, 4, false, false);
                P.Box(top, Matrix4x4.TRS(seat, Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f), Vector3.one), Vector3.zero, new Vector3(0.5f, 0.12f, 0.5f), AmusementPalette.Uv(GlossyColor.PaintBlue));
            }
            return rotor;
        }

        // ---- 城市 ----

        const int Sectors = 8;

        static void BuildCity(AmusementParkContext c)
        {
            AmusementParkMaterials m = c.M;
            var groups = new Transform[Sectors];
            for (int s = 0; s < Sectors; s++) groups[s] = AmusementParkContext.Group(c.City, "Sector" + s);
            // 地面（很暗）
            c.Mesh(m.CityGround, groups[0], Vector3.zero).AddBoxMinMax(-1600f, 1600f, -0.6f, -0.25f, -1600f, 1600f, bottom: false);
            var r = new System.Random(4242);
            var parkCenter = new Vector3(0f, 0f, 10f);
            const float block = 64f;
            // 窗的顏色：住家多半是燈泡色（暖），辦公大樓多半是白色、偏一點藍綠（日光燈）。住家的窗亮度壓低一點，畫面上才看得出暖色（太亮會變成白點）。
            Color[] homeColors = { new Color(1f, 0.60f, 0.30f), new Color(1f, 0.68f, 0.38f), new Color(1f, 0.76f, 0.48f), new Color(0.86f, 0.92f, 1f) };
            Color[] officeColors = { new Color(0.92f, 0.96f, 1f), new Color(0.78f, 0.88f, 1f), new Color(0.84f, 1f, 0.94f), new Color(1f, 0.74f, 0.46f) };
            Color street = new Color(1f, 0.64f, 0.32f), streetLed = new Color(0.92f, 0.94f, 1f);
            // 路燈另外用一組亂數（房子的配置才不會因為路燈的數量改變）
            var rs = new System.Random(4343);
            for (float bx = -1408f; bx <= 1408f; bx += block)
            {
                for (float bz = -1408f; bz <= 1408f; bz += block)
                {
                    var center = new Vector3(bx + block / 2f, 0f, bz + block / 2f);
                    float dist = Vector3.Distance(center, parkCenter);
                    if (dist > 1430f) continue;
                    if (center.x > ParkArea.xMin - 40f && center.x < ParkArea.xMax + 40f && center.z > ParkArea.yMin - 40f && center.z < ParkArea.yMax + 40f) continue;
                    int sector = Sector(center);
                    Transform g = groups[sector];
                    HomeStreetMeshBuilder lit = c.Mesh(m.FarBuilding, g, Vector3.zero);
                    HomeStreetMeshBuilder dark = c.Mesh(m.FarBuildingDark, g, Vector3.zero);
                    AmusementParkLightPoints lights = c.LightPoints(g);
                    float toDowntown = Vector3.Distance(center, Downtown);
                    bool downtown = toDowntown < 380f;
                    // 越遠越稀（遠處一個街區只放一兩棟、窗也少）：燈點的總數控制在一萬多顆
                    float density = Mathf.Lerp(1f, 0.35f, Mathf.InverseLerp(170f, 1430f, dist));
                    // 路燈：街區的南邊、西邊是街道（比窗早亮）。近的街區每邊兩盞、地上各一圈光暈：從觀覽車上往下看，街道是一條一條的光。
                    // 光暈離地 1 公尺（遠處的深度精度不夠，貼著地面會和地面互相蓋來蓋去）。
                    Color col = (Mathf.RoundToInt(bx / block) + Mathf.RoundToInt(bz / block)) % 3 == 0 ? streetLed : street;
                    bool near = dist < 900f;
                    for (int k = 0; k < (near ? 2 : 1); k++)
                    {
                        float along = k * block / 2f + R(rs, 4f, block / 2f - 4f);
                        float t0 = R(rs, 0.02f, 0.40f), t1 = R(rs, 0.02f, 0.40f);
                        var south = new Vector3(bx + along, 0f, bz + 2.5f);
                        var west = new Vector3(bx + 2.5f, 0f, bz + along);
                        lights.Add(south + Vector3.up * 8f, col, 0.35f, 9f, t0);
                        lights.Add(west + Vector3.up * 8f, col, 0.35f, 9f, t1);
                        if (!near) continue;
                        lights.AddPool(south + Vector3.up * 0.75f, col, 9f, 0.07f, t0);
                        lights.AddPool(west + Vector3.up * 0.75f, col, 9f, 0.07f, t1);
                    }
                    // 房子：一個街區切成幾塊（近的 2–4 塊、遠的 1–2 塊）
                    int lots = downtown ? 2 : Mathf.Max(1, Mathf.RoundToInt((2 + r.Next(3)) * density));
                    for (int i = 0; i < lots; i++)
                    {
                        float lx = R(r, 8f, block - 22f), lz = R(r, 8f, block - 22f);
                        float w = R(r, 12f, downtown ? 34f : 24f), d = R(r, 10f, downtown ? 30f : 20f);
                        w = Mathf.Min(w, block - 6f - lx);
                        d = Mathf.Min(d, block - 6f - lz);
                        if (w < 6f || d < 6f) continue;
                        float h;
                        if (downtown) h = R(r, 35f, 60f) + (1f - toDowntown / 380f) * R(r, 40f, 120f);
                        else if (r.NextDouble() < 0.14) h = R(r, 18f, 45f);
                        else h = R(r, 6f, 13f);
                        var p = new Vector3(bx + lx + w / 2f, 0f, bz + lz + d / 2f);
                        (r.NextDouble() < 0.5 ? lit : dark).AddBox(p + Vector3.up * (h / 2f), new Vector3(w, h, d), bottom: false);
                        Windows(lights, p, w, d, h, parkCenter, r, downtown || h > 30f ? officeColors : homeColors, downtown || h > 30f, density);
                        if (h > 60f)
                            lights.Add(p + Vector3.up * (h + 0.8f), new Color(1f, 0.12f, 0.08f), 0.6f, 14f);
                    }
                }
            }
            // 東邊的高架道路：一道弧，路燈和車燈（白的往這邊、紅的往那邊；不會動）
            HomeStreetMeshBuilder road = c.Mesh(m.FarBuildingDark, groups[Sector(new Vector3(400f, 0f, 0f))], Vector3.zero);
            AmusementParkLightPoints roadLights = c.LightPoints(groups[Sector(new Vector3(400f, 0f, 0f))]);
            for (int i = 0; i < 60; i++)
            {
                float a0 = Mathf.Lerp(-70f, 80f, i / 60f) * Mathf.Deg2Rad, a1 = Mathf.Lerp(-70f, 80f, (i + 1) / 60f) * Mathf.Deg2Rad;
                var p0 = new Vector3(Mathf.Cos(a0) * 430f, 12f, Mathf.Sin(a0) * 430f + 10f);
                var p1 = new Vector3(Mathf.Cos(a1) * 430f, 12f, Mathf.Sin(a1) * 430f + 10f);
                P.Beam(road, p0, p1, 18f, 1.2f);
                if (i % 3 == 0) road.AddBox(new Vector3(p0.x, 6f, p0.z), new Vector3(2.5f, 12f, 2.5f), bottom: false);
                Vector3 dir = (p1 - p0).normalized, side = Vector3.Cross(Vector3.up, dir);
                roadLights.Add(p0 + Vector3.up * 8f + side * 9f, street, 0.35f, 10f, R(r, 0.02f, 0.2f));
                for (int k = 0; k < 3; k++)
                {
                    Vector3 q = Vector3.Lerp(p0, p1, (float)r.NextDouble()) + Vector3.up * 1.4f;
                    roadLights.Add(q + side * 3f, new Color(1f, 0.95f, 0.85f), 0.25f, 10f);
                    roadLights.Add(q - side * 3f + dir * 4f, new Color(1f, 0.15f, 0.1f), 0.22f, 8f);
                }
            }
        }

        /// <summary>鏡頭在園區時這個點在哪個扇形（從園區的中心看的方位，八等分）。</summary>
        static int Sector(Vector3 p)
        {
            float a = Mathf.Atan2(p.z - 10f, p.x) * Mathf.Rad2Deg;
            return Mathf.Clamp(Mathf.FloorToInt(Mathf.Repeat(a + 22.5f, 360f) / 45f), 0, Sectors - 1);
        }

        /// <summary>
        /// 一棟房子的窗（燈點）：只放在面向園區的面（高的兩面、低的只有比較正對園區的那一面）；每層樓（3.2 公尺）、每 3.6 公尺一格，
        /// 有的格子有窗（越遠越少）。門檻是隨機的（一盞一盞亮起來）。
        /// </summary>
        static void Windows(AmusementParkLightPoints lights, Vector3 p, float w, float d, float h, Vector3 parkCenter, System.Random r, Color[] colors, bool tall, float density)
        {
            Vector3 toPark = parkCenter - p;
            var faces = new List<(Vector3 normal, float halfAlong, Vector3 along, float halfDepth)>();
            bool xMain = Mathf.Abs(toPark.x) >= Mathf.Abs(toPark.z);
            if (Mathf.Abs(toPark.x) > 1f && (tall || xMain)) faces.Add((new Vector3(Mathf.Sign(toPark.x), 0f, 0f), d / 2f, Vector3.forward, w / 2f));
            if (Mathf.Abs(toPark.z) > 1f && (tall || !xMain)) faces.Add((new Vector3(0f, 0f, Mathf.Sign(toPark.z)), w / 2f, Vector3.right, d / 2f));
            float chance = (tall ? 0.34f : 0.42f) * density;
            float floorStep = tall ? 3.6f : 3.2f, columnStep = tall ? 4.6f : 3.6f;
            foreach ((Vector3 normal, float halfAlong, Vector3 along, float halfDepth) in faces)
            {
                for (float y = 2.2f; y < h - 1f; y += floorStep)
                {
                    for (float a = -halfAlong + 1.8f; a < halfAlong - 1.2f; a += columnStep)
                    {
                        if (r.NextDouble() > chance) continue;
                        Vector3 q = p + normal * (halfDepth + 0.15f) + along * a + Vector3.up * y;
                        Color col = colors[r.Next(colors.Length)];
                        lights.Add(q, col, R(r, 0.6f, 0.9f), tall ? R(r, 2.0f, 3.6f) : R(r, 1.2f, 2.1f), R(r, 0.03f, 1.0f));
                    }
                }
            }
        }

        // ---- 從上面看的人群 ----

        static GameObject BuildCrowd(AmusementParkContext c)
        {
            Transform crowd = AmusementParkContext.Group(c.World, AmusementParkContext.CrowdGroupName);
            HomeStreetMeshBuilder mesh = c.Mesh(c.M.Matte.Material, crowd, Vector3.zero);
            var r = new System.Random(808);
            MatteColor[] coats = { MatteColor.ClothNavy, MatteColor.ClothBeige, MatteColor.ClothGray, MatteColor.ClothBlack, MatteColor.ClothCamel, MatteColor.ClothOlive, MatteColor.ClothWine, MatteColor.ClothWhite };
            void Person(Vector3 at, float yaw, bool seated)
            {
                Quaternion q = Quaternion.Euler(0f, yaw, 0f);
                MatteColor coat = coats[r.Next(coats.Length)];
                float hip = seated ? 0.46f : 0.85f;
                if (!seated)
                {
                    P.Box(mesh, Matrix4x4.TRS(at + Vector3.up * 0.42f, q, Vector3.one), Vector3.zero, new Vector3(0.28f, 0.84f, 0.18f), AmusementPalette.Uv(MatteColor.ClothBlack));
                }
                else
                {
                    P.Box(mesh, Matrix4x4.TRS(at + q * new Vector3(0f, 0.5f, 0.18f), q, Vector3.one), Vector3.zero, new Vector3(0.30f, 0.14f, 0.40f), AmusementPalette.Uv(MatteColor.ClothNavy));
                    P.Box(mesh, Matrix4x4.TRS(at + q * new Vector3(0f, 0.24f, 0.36f), q, Vector3.one), Vector3.zero, new Vector3(0.26f, 0.46f, 0.12f), AmusementPalette.Uv(MatteColor.ClothBlack));
                }
                P.Box(mesh, Matrix4x4.TRS(at + Vector3.up * (hip + 0.30f), q, Vector3.one), Vector3.zero, new Vector3(0.40f, 0.62f, 0.24f), AmusementPalette.Uv(coat));
                P.Sphere(mesh, at + Vector3.up * (hip + 0.74f), new Vector3(0.11f, 0.13f, 0.11f), AmusementPalette.Uv(r.Next(3) == 0 ? MatteColor.HairBrown : MatteColor.HairBlack), 7, 4);
            }
            foreach ((Vector3 position, float yaw, string _) in S.PassengerSpots) Person(position, yaw, false);
            int k = 0;
            foreach (S.Seat seat in S.PlazaSeats)
            {
                if (seat.Name != S.SeatObjectName) continue;
                if (k++ % 2 == 1) continue;
                Person(seat.HipsPoint - Vector3.up * seat.HipsPoint.y + seat.Facing * 0.0f, Quaternion.LookRotation(seat.Facing).eulerAngles.y, true);
            }
            crowd.gameObject.SetActive(false);
            return crowd.gameObject;
        }

        // ---- 天空 ----

        static MeshRenderer BuildSky(AmusementParkContext c)
        {
            var mesh = new Mesh { name = "AmuseSkyDome" };
            const int lon = 48, lat = 24;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int j = 0; j <= lat; j++)
            {
                float phi = Mathf.PI * j / lat;
                for (int i = 0; i <= lon; i++)
                {
                    float theta = Mathf.PI * 2f * i / lon;
                    vertices.Add(new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(theta)));
                }
            }
            for (int j = 0; j < lat; j++)
                for (int i = 0; i < lon; i++)
                {
                    int a = j * (lon + 1) + i, b = a + lon + 1;
                    triangles.Add(a);
                    triangles.Add(b);
                    triangles.Add(a + 1);
                    triangles.Add(a + 1);
                    triangles.Add(b);
                    triangles.Add(b + 1);
                }
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            // 著色器把它放在鏡頭的周圍：邊界框放很大，永遠不會被剔除
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
            c.Generated.Add(mesh);
            MeshRenderer renderer = c.MeshObject(c.Root, SkyName, mesh, c.M.Sky);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            return renderer;
        }
    }
}
