using UnityEngine;
using S = Homebound.Runtime.Locations.ParkSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 公園外面的住宅區（只看得到，走不到，都沒有碰撞體；配置都是推估）：
    /// <list type="bullet">
    /// <item>入口外面的道路：寬 5.3 公尺（含兩側的側溝蓋），白色的外側線；對面一排水泥磚牆和兩層樓的獨棟住宅（窗戶有的亮、有的暗）。</item>
    /// <item>道路靠公園這一側的電線桿和架空線，入口旁邊那一根掛著 LED 的防犯燈（不投影的聚光燈，照亮入口外面）。</item>
    /// <item>西邊生垣外面是住宅的背面；東邊是一棟 4 層的小公寓和一戶住宅；北邊（坐在約會的長椅上正前方）是一棟 6 層的中高層公寓。</item>
    /// <item>遠景的中高層住宅（70–150 公尺），融進夜霧裡。</item>
    /// </list>
    /// 窗戶和遠景大樓的外牆借用住家街道的貼圖集（<see cref="HomeStreetAtlas"/>）。
    /// </summary>
    public static class ParkSurroundings
    {
        public const string StreetLampName = "防犯燈（入口外）";
        /// <summary>道路：北緣（公園的地界）z = 0，南緣 z = <see cref="RoadSouthZ"/>（含側溝）。</summary>
        public const float RoadSouthZ = -5.3f;
        const float DitchWidth = 0.3f;
        const float StoryHeight = 2.85f;
        const float FoundationHeight = 0.45f;
        const float RoofSlope = 0.45f;

        public static void Build(ParkContext c)
        {
            var random = new System.Random(c.Seed + 23);
            BuildRoad(c);
            BuildHousesAcrossTheRoad(c, random);
            BuildNeighbours(c, random);
            BuildPolesAndWires(c);
            DistantBlocks(c);
        }

        // ---- 道路 ----

        static void BuildRoad(ParkContext c)
        {
            ParkMaterials m = c.M;
            const float x0 = -75f, x1 = 75f;
            var at = new Vector3(0f, 0f, -2.6f);
            c.Mesh(m.Asphalt, at).AddBoxMinMax(x0, x1, -0.15f, 0f, RoadSouthZ + DitchWidth, -DitchWidth, bottom: false);
            c.Mesh(m.DitchLid, at).AddBoxMinMax(x0, x1, -0.15f, 0.005f, -DitchWidth, 0f, bottom: false);
            c.Mesh(m.DitchLid, at).AddBoxMinMax(x0, x1, -0.15f, 0.005f, RoadSouthZ, RoadSouthZ + DitchWidth, bottom: false);
            // 側溝蓋的接縫（每 0.6 公尺）
            HomeStreetMeshBuilder joints = c.Mesh(m.Dark, at);
            for (float x = x0 + 0.6f; x < x1; x += 0.6f)
            {
                joints.AddBoxMinMax(x - 0.006f, x + 0.006f, 0.005f, 0.007f, -DitchWidth + 0.01f, -0.01f);
                joints.AddBoxMinMax(x - 0.006f, x + 0.006f, 0.005f, 0.007f, RoadSouthZ + 0.01f, RoadSouthZ + DitchWidth - 0.01f);
            }
            // 外側線（寬 15 公分，離兩側的地界 0.75 公尺）
            foreach (float z in new[] { -0.75f, RoadSouthZ + 0.75f })
                c.Mesh(m.RoadLine, at).AddBoxMinMax(x0, x1, -0.01f, 0.004f, z - 0.075f, z + 0.075f, bottom: false);
            // 入口前面：從道路進公園的地方，水泥的斜坡（和側溝蓋同高）
            c.Mesh(m.Curb, at).AddBoxMinMax(-S.EntranceHalfWidth, S.EntranceHalfWidth, -0.15f, 0.006f, -DitchWidth - 0.02f, 0f, bottom: false);
        }

        // ---- 對面的住宅 ----

        static void BuildHousesAcrossTheRoad(ParkContext c, System.Random r)
        {
            ParkMaterials m = c.M;
            const float wallZ = RoadSouthZ - 0.15f;
            for (int i = -3; i <= 3; i++)
            {
                float cx = i * 10f + (i % 2 == 0 ? 0.4f : -0.3f);
                float lot0 = cx - 5f, lot1 = cx + 5f;
                // 臨路的水泥磚牆（高 1.2 公尺；中間的大門開口 1.2 公尺，大門是深色的格柵）
                float gate = cx + (i % 2 == 0 ? 2.2f : -2.4f);
                var wallAt = new Vector3(cx, 0f, wallZ);
                c.Mesh(m.BlockWall, wallAt).AddBoxMinMax(lot0 + 0.05f, gate - 0.6f, 0f, 1.2f, wallZ - 0.12f, wallZ, bottom: false);
                c.Mesh(m.BlockWall, wallAt).AddBoxMinMax(gate + 0.6f, lot1 - 0.05f, 0f, 1.2f, wallZ - 0.12f, wallZ, bottom: false);
                c.Mesh(m.WallCap, wallAt).AddBoxMinMax(lot0 + 0.03f, gate - 0.58f, 1.2f, 1.25f, wallZ - 0.14f, wallZ + 0.02f);
                c.Mesh(m.WallCap, wallAt).AddBoxMinMax(gate + 0.58f, lot1 - 0.03f, 1.2f, 1.25f, wallZ - 0.14f, wallZ + 0.02f);
                c.Mesh(m.BenchFrame, wallAt).AddBoxMinMax(gate - 0.58f, gate + 0.58f, 0.05f, 1.1f, wallZ - 0.09f, wallZ - 0.06f);
                // 兩層樓的住宅：正面朝北（公園），離牆 2.6 公尺
                float w = ParkParts.Range(r, 7.6f, 8.6f), d = ParkParts.Range(r, 7.5f, 8.5f);
                const float front = wallZ - 2.6f;
                var footprint = Rect.MinMaxRect(cx - w / 2f, front - d, cx + w / 2f, front);
                House(c, footprint, Vector3.forward, m.HouseWalls[(i + 7) % m.HouseWalls.Length], m.Roofs[(i + 6) % m.Roofs.Length], r, door: true, doorAt: gate - cx);
            }
        }

        // ---- 西、東、北的鄰居 ----

        static void BuildNeighbours(ParkContext c, System.Random r)
        {
            ParkMaterials m = c.M;
            // 西邊：住宅的背面（朝東，看得到二樓的窗）
            foreach (float z in new[] { 4.5f, 15.5f, 26.5f })
                House(c, Rect.MinMaxRect(-30.5f, z - 4.3f, -22.0f, z + 4.3f), Vector3.right, m.HouseWalls[(int)z % m.HouseWalls.Length], m.Roofs[(int)z % m.Roofs.Length], r, door: false, doorAt: 0f);
            // 東邊：4 層的小公寓（陽台朝西，對著公園）和一戶住宅
            MidRise(c, Rect.MinMaxRect(22.0f, 3.0f, 31.0f, 17.0f), Vector3.left, 4, r);
            House(c, Rect.MinMaxRect(22.5f, 21.0f, 30.5f, 30.0f), Vector3.left, m.HouseWalls[1], m.Roofs[0], r, door: false, doorAt: 0f);
            // 北邊：6 層的中高層公寓（陽台朝南；坐在約會的長椅上正前方，隔著水池看得到亮著的窗）
            MidRise(c, Rect.MinMaxRect(-15.0f, 43.0f, 13.0f, 55.0f), Vector3.back, 6, r);
            House(c, Rect.MinMaxRect(17.0f, 40.0f, 25.0f, 48.0f), Vector3.back, m.HouseWalls[2], m.Roofs[1], r, door: false, doorAt: 0f);
            House(c, Rect.MinMaxRect(-27.0f, 40.5f, -19.0f, 48.5f), Vector3.back, m.HouseWalls[3], m.Roofs[2], r, door: false, doorAt: 0f);
        }

        /// <summary>
        /// 兩層樓的住宅（簡化）：基礎、外牆、切妻屋頂（屋脊和正面平行、屋簷出挑 0.5 公尺、斜率 4.5 寸）、正面的窗戶（一半左右亮著）；
        /// door 時一樓有玄關門和亮著的門燈。facing 是正面朝的方向（軸向）。
        /// </summary>
        static void House(ParkContext c, Rect footprint, Vector3 facing, Material wall, Material roof, System.Random r, bool door, float doorAt)
        {
            ParkMaterials m = c.M;
            var center = new Vector3(footprint.center.x, 0f, footprint.center.y);
            Quaternion rotation = Quaternion.LookRotation(facing, Vector3.up);
            Matrix4x4 f = Matrix4x4.TRS(center, rotation, Vector3.one);
            bool turned = Mathf.Abs(facing.x) > 0.5f;
            float w = turned ? footprint.height : footprint.width; // 沿著正面
            float d = turned ? footprint.width : footprint.height; // 前後
            float eave = FoundationHeight + 2f * StoryHeight;
            const float overhang = 0.5f;
            float ridge = eave + d / 2f * RoofSlope;
            c.Mesh(m.DitchLid, center).AddBox(f, new Vector3(0f, FoundationHeight / 2f, 0f), new Vector3(w + 0.04f, FoundationHeight, d + 0.04f), bottom: false);
            c.Mesh(wall, center).AddBox(f, new Vector3(0f, (FoundationHeight + eave) / 2f, 0f), new Vector3(w, eave - FoundationHeight, d), bottom: false);
            // 山牆（兩側的三角形）
            HomeStreetMeshBuilder walls = c.Mesh(wall, center);
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 a = f.MultiplyPoint3x4(new Vector3(side * w / 2f, eave, -d / 2f));
                Vector3 b = f.MultiplyPoint3x4(new Vector3(side * w / 2f, eave, d / 2f));
                Vector3 t = f.MultiplyPoint3x4(new Vector3(side * w / 2f, ridge, 0f));
                ParkParts.Triangle(walls, a, b, t, f.MultiplyVector(new Vector3(side, 0f, 0f)));
            }
            // 屋頂（前後兩片，含出挑）和屋簷下面（深色）
            HomeStreetMeshBuilder tiles = c.Mesh(roof, center);
            HomeStreetMeshBuilder soffit = c.Mesh(m.Dark, center);
            float hw = w / 2f + overhang;
            foreach (float side in new[] { -1f, 1f })
            {
                float edgeZ = side * (d / 2f + overhang);
                float edgeY = eave - overhang * RoofSlope;
                Vector3 e0 = f.MultiplyPoint3x4(new Vector3(-hw, edgeY, edgeZ)), e1 = f.MultiplyPoint3x4(new Vector3(hw, edgeY, edgeZ));
                Vector3 r0 = f.MultiplyPoint3x4(new Vector3(-hw, ridge, 0f)), r1 = f.MultiplyPoint3x4(new Vector3(hw, ridge, 0f));
                Vector3 up = f.MultiplyVector(new Vector3(0f, 1f, side * RoofSlope).normalized);
                ParkParts.Quad(tiles, e0, e1, r1, r0, up);
                Vector3 l0 = e0 + Vector3.down * 0.12f, l1 = e1 + Vector3.down * 0.12f;
                ParkParts.Quad(soffit, l0, l1, r1 + Vector3.down * 0.12f, r0 + Vector3.down * 0.12f, -up);
                ParkParts.Quad(soffit, e0, e1, l1, l0, f.MultiplyVector(new Vector3(0f, 0f, side)));
            }
            // 正面的窗戶：每層 2–3 扇
            HomeStreetMeshBuilder windows = c.Mesh(m.Windows, center);
            int perFloor = w > 8f ? 3 : 2;
            for (int floor = 0; floor < 2; floor++)
            {
                float y = FoundationHeight + floor * StoryHeight + 1.45f;
                for (int k = 0; k < perFloor; k++)
                {
                    float x = Mathf.Lerp(-w / 2f + 1.3f, w / 2f - 1.3f, perFloor == 1 ? 0.5f : (float)k / (perFloor - 1));
                    if (door && floor == 0 && Mathf.Abs(x - doorAt) < 1.4f) continue;
                    float ww = floor == 0 ? 1.65f : 1.2f;
                    windows.AddFacingQuad(f, new Vector3(x, y, d / 2f + 0.012f), ww, 1.1f, HomeStreetAtlas.WindowUv(HomeStreetAtlas.RandomLook(r, false)));
                }
            }
            if (!door) return;
            float doorX = Mathf.Clamp(doorAt, -w / 2f + 0.8f, w / 2f - 0.8f);
            c.Mesh(m.DoorDark, center).AddBox(f, new Vector3(doorX, FoundationHeight + 1.0f, d / 2f + 0.02f), new Vector3(0.9f, 2.0f, 0.04f));
            c.Mesh(m.LampGlass, center).AddBox(f, new Vector3(doorX + 0.7f, FoundationHeight + 1.85f, d / 2f + 0.05f), new Vector3(0.1f, 0.18f, 0.08f));
        }

        /// <summary>
        /// 中高層的公寓（マンション，簡化）：磁磚的外牆、頂上深色的女兒牆；朝公園那一面（facing）每層一排陽台
        /// （樓板往外伸 1.2 公尺、扶手牆高 1.05 公尺、每戶之間一片隔板），陽台後面是落地窗和小窗（住家街道的窗戶貼圖集，約一半亮著）。
        /// 一樓沒有陽台。每層 3.0 公尺、每戶寬 5.6 公尺（推估）。
        /// </summary>
        static void MidRise(ParkContext c, Rect footprint, Vector3 facing, int floors, System.Random r)
        {
            ParkMaterials m = c.M;
            var center = new Vector3(footprint.center.x, 0f, footprint.center.y);
            Matrix4x4 f = Matrix4x4.TRS(center, Quaternion.LookRotation(facing, Vector3.up), Vector3.one);
            bool turned = Mathf.Abs(facing.x) > 0.5f;
            float w = turned ? footprint.height : footprint.width;
            float d = turned ? footprint.width : footprint.height;
            const float story = 3.0f, ground = 0.3f, unit = 5.6f, balcony = 1.2f;
            float height = ground + floors * story + 0.3f;
            c.Mesh(m.ApartmentWall, center).AddBox(f, new Vector3(0f, height / 2f, 0f), new Vector3(w, height, d), bottom: false);
            c.Mesh(m.Dark, center).AddBox(f, new Vector3(0f, height + 0.45f, 0f), new Vector3(w + 0.3f, 0.9f, d + 0.3f));
            HomeStreetMeshBuilder trim = c.Mesh(m.ApartmentTrim, center);
            HomeStreetMeshBuilder windows = c.Mesh(m.Windows, center);
            int units = Mathf.Max(1, Mathf.FloorToInt((w - 0.6f) / unit));
            float span = units * unit;
            for (int floor = 1; floor <= floors; floor++)
            {
                float y0 = ground + (floor - 1) * story;
                for (int u = 0; u < units; u++)
                {
                    float x = -span / 2f + (u + 0.5f) * unit;
                    windows.AddFacingQuad(f, new Vector3(x - 0.6f, y0 + 1.15f, d / 2f + 0.012f), 2.6f, 2.0f, HomeStreetAtlas.WindowUv(HomeStreetAtlas.RandomLook(r, false)));
                    windows.AddFacingQuad(f, new Vector3(x + 1.75f, y0 + 1.5f, d / 2f + 0.012f), 0.9f, 0.9f, HomeStreetAtlas.WindowUv(HomeStreetAtlas.RandomLook(r, true)));
                }
                if (floor == 1) continue;
                trim.AddBox(f, new Vector3(0f, y0 - 0.09f, d / 2f + balcony / 2f), new Vector3(span + 0.2f, 0.18f, balcony));
                trim.AddBox(f, new Vector3(0f, y0 + 0.525f, d / 2f + balcony - 0.06f), new Vector3(span + 0.2f, 1.05f, 0.12f));
                for (int u = 0; u <= units; u++)
                    trim.AddBox(f, new Vector3(-span / 2f + u * unit, y0 + 1.4f, d / 2f + balcony / 2f), new Vector3(0.1f, 2.8f, balcony));
            }
            trim.AddBox(f, new Vector3(0f, ground + floors * story - 0.09f, d / 2f + balcony / 2f), new Vector3(span + 0.2f, 0.18f, balcony));
        }

        // ---- 電線桿、架空線、防犯燈 ----

        /// <summary>
        /// 道路靠公園這一側的電線桿（混凝土桿，地上約 11.7 公尺，同住家街道）：入口東邊一根、東西遠一點各一根，
        /// 高壓 3 條、低壓 2 條、電信 1 條。入口東邊那一根掛著 LED 防犯燈（真的燈，不投影），其他兩根的燈只有發光的燈罩。
        /// </summary>
        static void BuildPolesAndWires(ParkContext c)
        {
            ParkMaterials m = c.M;
            const float z = -0.42f;
            float[] xs = { -26.0f, 3.4f, 31.0f };
            foreach (float x in xs)
            {
                var b = new Vector3(x, 0f, z);
                c.Mesh(m.PoleConcrete, b).AddCylinder(b + Vector3.down * 0.1f, b + Vector3.up * HomeStreetSpec.UtilityPoleHeight,
                    HomeStreetSpec.UtilityPoleBaseRadius, HomeStreetSpec.UtilityPoleTopRadius, 12);
                HomeStreetMeshBuilder metal = c.Mesh(m.BenchFrame, b);
                metal.AddBox(b + Vector3.up * 11.1f, new Vector3(1.8f, 0.08f, 0.09f));
                metal.AddBox(b + Vector3.up * 9.65f, new Vector3(1.0f, 0.07f, 0.08f));
                // 防犯燈：從桿子伸向道路（-Z）的燈臂和扁平的燈具
                Vector3 head = b + new Vector3(0f, HomeStreetSpec.StreetLampHeight, -HomeStreetSpec.StreetLampReach);
                c.Mesh(m.StreetLampHousing, b).AddCylinder(b + new Vector3(0f, HomeStreetSpec.StreetLampHeight - 0.2f, -0.15f), head + Vector3.forward * 0.18f, 0.022f, 0.022f, 6, false, false);
                Matrix4x4 lamp = Matrix4x4.TRS(head, Quaternion.LookRotation(Vector3.back, Vector3.up) * Quaternion.Euler(-8f, 0f, 0f), Vector3.one);
                c.Mesh(m.StreetLampHousing, b).AddBox(lamp, Vector3.zero, new Vector3(0.2f, 0.07f, 0.5f));
                c.Mesh(m.StreetLampEmitter, b).AddBox(lamp, new Vector3(0f, -0.038f, 0.02f), new Vector3(0.15f, 0.008f, 0.36f));
                if (Mathf.Abs(x - 3.4f) < 0.01f)
                    c.Spot(StreetLampName, head + Vector3.down * 0.06f, (Vector3.down + Vector3.back * 0.3f).normalized, 16f, 150f, 100f, 30f, HomeStreetProps.LampColor, false);
            }
            HomeStreetMeshBuilder wire = c.Mesh(m.Wire, new Vector3(0f, 10f, z));
            for (int i = 0; i + 1 < xs.Length; i++)
            {
                var a = new Vector3(xs[i], 0f, z);
                var b = new Vector3(xs[i + 1], 0f, z);
                float sag = Mathf.Abs(xs[i + 1] - xs[i]) * 0.012f;
                foreach (float along in new[] { -0.7f, 0f, 0.7f })
                    wire.AddWire(a + new Vector3(0f, 11.2f, along), b + new Vector3(0f, 11.2f, along), sag, 0.008f, 12);
                foreach (float along in new[] { -0.3f, 0.3f })
                    wire.AddWire(a + new Vector3(0f, 9.7f, along), b + new Vector3(0f, 9.7f, along), sag * 1.3f, 0.01f, 12);
                wire.AddWire(a + new Vector3(0f, 6.6f, 0.18f), b + new Vector3(0f, 6.6f, 0.18f), sag * 1.6f, 0.02f, 12);
            }
        }

        // ---- 遠景 ----

        /// <summary>遠景的中高層住宅（距離 70–150 公尺，高 15–36 公尺）：外牆很暗，約三成的窗戶亮著，融進夜霧裡。</summary>
        static void DistantBlocks(ParkContext c)
        {
            (Vector3 center, Vector3 size)[] blocks =
            {
                (new Vector3(70f, 0f, -70f), new Vector3(30f, 21f, 14f)),
                (new Vector3(-80f, 0f, -45f), new Vector3(14f, 27f, 36f)),
                (new Vector3(95f, 0f, 30f), new Vector3(16f, 15f, 40f)),
                (new Vector3(-95f, 0f, 55f), new Vector3(18f, 24f, 30f)),
                (new Vector3(25f, 0f, 120f), new Vector3(40f, 30f, 15f)),
                (new Vector3(-45f, 0f, 115f), new Vector3(30f, 18f, 14f)),
                (new Vector3(-20f, 0f, -110f), new Vector3(40f, 33f, 15f)),
                (new Vector3(60f, 0f, 85f), new Vector3(24f, 36f, 14f)),
            };
            foreach ((Vector3 center, Vector3 size) in blocks)
            {
                c.Mesh(c.M.FarFacade, center).AddBoxMinMax(center.x - size.x / 2f, center.x + size.x / 2f, 0f, size.y,
                    center.z - size.z / 2f, center.z + size.z / 2f, bottom: false);
                c.Mesh(c.M.Dark, center).AddBoxMinMax(center.x - size.x / 2f - 0.2f, center.x + size.x / 2f + 0.2f, size.y, size.y + 0.6f,
                    center.z - size.z / 2f - 0.2f, center.z + size.z / 2f + 0.2f);
            }
        }
    }
}
