using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 住宅區的建築（<see cref="HomeStreetSpec.Lots"/> 每塊地蓋一戶）：
    /// <list type="bullet">
    /// <item>獨棟住宅：兩層樓（基礎 0.45 公尺、每層 2.85 公尺，推估），外牆板或塗牆，切妻（山牆朝側面或朝路）或寄棟屋頂，
    /// 斜率 4.5 寸（約 24 度），屋簷出挑 0.5 公尺。正面有玄關（雨遮、門燈）、窗戶，二樓有時是陽台（曬衣桿）。
    /// 臨路是水泥磚牆（或大谷石、矮牆加鋁格柵、或樹籬），大門關著；有車位的人家用伸縮門擋住車位（有車的人家多半把門收到一邊），
    /// 有的停著車（<see cref="HomeStreetCars"/>）、有的有車棚。院子和外牆上的小物（名牌、信箱、錶、冷氣、盆栽、腳踏車……）見 <see cref="HomeStreetYard"/>。</item>
    /// <item>月租停車場（W3）：一排三格，停著兩台車，招牌沒有字。</item>
    /// <item>第二排的住宅：只看得到屋頂和二樓，簡化。</item>
    /// <item>關著鐵捲門的小店（自動販賣機放在它門前）、住處的公寓（外廊、鋼骨樓梯、車棚、信箱）。</item>
    /// <item>遠景的中高層住宅（窗戶有的亮著），融進夜霧裡。</item>
    /// </list>
    /// 每塊地有自己的座標（見 <see cref="HomeStreetSpec.Lot"/>）：+Z 朝道路，地界在 z = 0，地塊在 z &lt; 0。
    /// 窗戶的亮暗、外牆和屋頂的顏色、車位的位置由種子決定，每次建出來都一樣。
    /// </summary>
    public static class HomeStreetHouses
    {
        enum RoofKind
        {
            /// <summary>切妻，屋脊和道路平行（屋簷朝路）。</summary>
            GableAlongRoad,
            /// <summary>切妻，山牆朝路。</summary>
            GableFacingRoad,
            /// <summary>寄棟（四面都是斜的）。</summary>
            Hip,
        }

        /// <summary>屋頂斜率（4.5 寸，約 24 度；推估）。</summary>
        const float Pitch = 0.45f;
        /// <summary>每層樓高（推估 2.85 公尺）。</summary>
        const float StoryHeight = 2.85f;
        /// <summary>基礎露出地面的高度（推估 0.45 公尺）。</summary>
        const float FoundationHeight = 0.45f;
        const float RoofThickness = 0.14f;
        const float WindowOffset = 0.012f;

        public static void Build(HomeStreetContext c)
        {
            foreach (HomeStreetSpec.Lot lot in HomeStreetSpec.Lots)
            {
                var random = new System.Random(c.Seed * 31 + StableHash(lot.Name));
                switch (lot.Kind)
                {
                    case HomeStreetSpec.LotKind.House:
                        HouseLot(c, lot, random);
                        break;
                    case HomeStreetSpec.LotKind.BackHouse:
                        BackHouse(c, lot, random);
                        break;
                    case HomeStreetSpec.LotKind.Shop:
                        ShopLot(c, lot, random);
                        break;
                    case HomeStreetSpec.LotKind.Apartment:
                        ApartmentLot(c, lot, random);
                        break;
                    case HomeStreetSpec.LotKind.Parking:
                        ParkingLot(c, lot);
                        break;
                }
            }
            DistantBlocks(c);
        }

        static int StableHash(string s)
        {
            int h = 17;
            foreach (char ch in s) h = h * 31 + ch;
            return h;
        }

        static float Range(System.Random r, float min, float max) => min + (float)r.NextDouble() * (max - min);

        // ---- 在某塊地的座標裡畫東西 ----

        internal readonly struct LotDraw
        {
            public readonly HomeStreetContext C;
            public readonly Matrix4x4 F;

            public LotDraw(HomeStreetContext c, Matrix4x4 frame)
            {
                C = c;
                F = frame;
            }

            public HomeStreetMaterials M => C.M;
            public Vector3 World(Vector3 local) => F.MultiplyPoint3x4(local);
            public HomeStreetMeshBuilder Mesh(Material m, Vector3 local) => C.Mesh(m, World(local));

            public void Box(Material m, Vector3 center, Vector3 size, bool bottom = true) => Mesh(m, center).AddBox(F, center, size, bottom);

            public void Box(Material m, float x0, float x1, float y0, float y1, float z0, float z1, bool bottom = true) =>
                Box(m, new Vector3((x0 + x1) / 2f, (y0 + y1) / 2f, (z0 + z1) / 2f), new Vector3(x1 - x0, y1 - y0, z1 - z0), bottom);

            public void Collider(string name, float x0, float x1, float y0, float y1, float z0, float z1) =>
                C.BoxCollider(name, F, new Vector3((x0 + x1) / 2f, (y0 + y1) / 2f, (z0 + z1) / 2f), new Vector3(x1 - x0, y1 - y0, z1 - z0));

            /// <summary>窗戶：貼在牆面（outward 是牆面朝外的方向，地塊座標）上，下面有窗台。</summary>
            public void Window(Vector3 center, Vector3 outward, float width, float height, HomeStreetWindowLook look, Material sill)
            {
                Vector3 right = Vector3.Cross(Vector3.up, -outward);
                Vector3 p = center + outward * WindowOffset;
                Vector3 w = right * (width / 2f), h = Vector3.up * (height / 2f);
                Mesh(M.Windows, center).AddQuad(World(p - w - h), World(p - w + h), World(p + w + h), World(p + w - h), HomeStreetAtlas.WindowUv(look));
                if (sill == null) return;
                bool alongX = Mathf.Abs(outward.z) > 0.5f;
                Vector3 sillCenter = center + outward * 0.035f - Vector3.up * (height / 2f + 0.02f);
                Box(sill, sillCenter, alongX ? new Vector3(width + 0.08f, 0.035f, 0.07f) : new Vector3(0.07f, 0.035f, width + 0.08f));
                if (look == HomeStreetWindowLook.StormShutter)
                {
                    // 防雨板收納箱（戸袋）在窗戶旁邊
                    Vector3 box = center + right * (width / 2f + 0.3f) + outward * 0.05f;
                    Box(sill, box, alongX ? new Vector3(0.56f, height + 0.06f, 0.1f) : new Vector3(0.1f, height + 0.06f, 0.56f));
                }
            }
        }

        static readonly Vector3 Front = Vector3.forward;
        static readonly Vector3 Back = Vector3.back;
        static readonly Vector3 RightSide = Vector3.right;
        static readonly Vector3 LeftSide = Vector3.left;

        // ---- 獨棟住宅 ----

        static void HouseLot(HomeStreetContext c, HomeStreetSpec.Lot lot, System.Random r)
        {
            var d = new LotDraw(c, lot.Frame);
            HomeStreetMaterials m = c.M;
            float half = lot.Width / 2f;
            // 院子裡的小物（信箱、錶、腳踏車……）用另一個亂數：r 的順序不變，房子的配置就和以前一樣
            var detail = new System.Random(c.Seed * 41 + StableHash(lot.Name) + 99);
            var layout = new HomeStreetYard.HouseLayout { Lot = lot, Half = half };

            // 配置：車位（一側）、房子、玄關和大門
            const float carportWidth = 2.8f;
            bool carport = lot.Width >= 9.4f && r.NextDouble() < 0.6;
            HomeStreetCarKind? featured = FeaturedCar(lot.Name);
            if (featured.HasValue && lot.Width >= 9.4f) carport = true;
            bool carportRight = r.NextDouble() < 0.5;
            float cp0 = carportRight ? half - 0.25f - carportWidth : -half + 0.25f;
            float cp1 = cp0 + carportWidth;
            float x0 = -half + Range(r, 0.85f, 1.15f);
            float x1 = half - Range(r, 0.85f, 1.15f);
            if (carport)
            {
                if (carportRight) x1 = cp0 - 0.35f;
                else x0 = cp1 + 0.35f;
            }
            float setback = Range(r, 2.3f, 3.5f);
            float z1 = -setback;
            float z0 = z1 - Mathf.Min(lot.Depth - setback - 1.0f, Range(r, 7.4f, 8.8f));
            bool doorRight = r.NextDouble() < 0.5;
            float doorX = doorRight ? x1 - 0.9f : x0 + 0.9f;

            int wallStyle = r.Next(10);
            wallStyle = wallStyle < 5 ? 0 : (wallStyle < 7 ? 1 : (wallStyle < 9 ? 2 : 3));
            float wallHeight = wallStyle == 0 ? (r.NextDouble() < 0.5 ? 1.2f : 1.4f) : (wallStyle == 1 ? 1.2f : 0f);
            // 灰色水泥磚牆的人家，有一些是大谷石的牆（比較舊的房子常見）
            if (wallStyle == 0 && detail.NextDouble() < 0.25) wallStyle = 4;

            var openings = new List<(float a, float b)> { (doorX - 0.72f, doorX + 0.72f) };
            if (carport) openings.Add((cp0, cp1));
            openings.Sort((p, q) => p.a.CompareTo(q.a));
            RoadWall(d, lot.Name, -half, half, openings, wallStyle, wallHeight, r);
            Gate(d, lot.Name, doorX, r.NextDouble() < 0.6, r);
            SideWalls(d, lot, wallStyle == 3 ? 3 : 0);

            // 院子：車位的水泥地、大門到玄關的步道、灌木、庭木
            if (carport)
            {
                d.Box(m.Concrete, cp0, cp1, 0f, 0.015f, z0, -0.13f, bottom: false);
                bool hasCar = r.NextDouble() < 0.6;
                if (hasCar) r.Next(4); // 以前在這裡抽車漆：保留這一次，後面的配置（屋頂、窗戶……）才和以前一樣
                hasCar |= featured.HasValue;
                if (hasCar) CarportCar(c, lot, (cp0 + cp1) / 2f, featured);
                // 伸縮門：有車的人家大多收到一邊（晚上停好車常常沒拉上），沒車的多半拉上
                bool gateOpen = featured.HasValue || detail.NextDouble() < (hasCar ? 0.6 : 0.45);
                if (gateOpen) CarportGateFolded(d, lot.Name, cp0, cp1, carportRight);
                else CarportGate(d, lot.Name, cp0, cp1, r);
                if (r.NextDouble() < 0.5) CarportRoof(d, cp0, cp1, z0 + 0.6f, carportRight);
                layout.HasCar = hasCar;
            }
            d.Box(m.Concrete, doorX - 0.55f, doorX + 0.55f, 0f, 0.02f, z1 + 1.0f, -0.25f, bottom: false);
            d.Box(m.Concrete, doorX - 0.75f, doorX + 0.75f, 0f, 0.2f, z1, z1 + 1.0f, bottom: false);
            int shrubs = 1 + r.Next(3);
            for (int i = 0; i < shrubs; i++)
            {
                float sx = Range(r, x0 + 0.4f, x1 - 0.4f);
                if (Mathf.Abs(sx - doorX) < 1.1f) continue;
                if (carport && sx > cp0 - 0.6f && sx < cp1 + 0.6f) continue;
                float radius = Range(r, 0.35f, 0.6f);
                float sz = Range(r, z1 + radius + 0.2f, -0.55f - radius);
                if (sz > -0.55f - radius) continue;
                Shrub(d, new Vector3(sx, 0f, sz), radius, r);
                layout.Occupied.Add((new Vector2(sx, sz), radius + 0.1f));
            }
            if (r.NextDouble() < 0.35)
            {
                GardenTree(d, new Vector3(doorRight ? x0 + 0.3f : x1 - 0.3f, 0f, z1 + 1.2f), r);
                layout.Occupied.Add((new Vector2(doorRight ? x0 + 0.3f : x1 - 0.3f, z1 + 1.0f), 0.8f));
            }
            // 玄關旁的盆栽（0–2 盆）
            int pots = r.Next(3);
            for (int i = 0; i < pots; i++)
            {
                float px = doorX + (doorRight ? -1.0f - i * 0.45f : 1.0f + i * 0.45f);
                if (px < x0 + 0.2f || px > x1 - 0.2f) continue;
                PottedPlant(d, new Vector3(px, 0f, z1 + 0.35f), r);
                layout.Occupied.Add((new Vector2(px, z1 + 0.35f), 0.3f));
            }

            // 房子
            float eave = FoundationHeight + 2f * StoryHeight + Range(r, -0.15f, 0.1f);
            bool stucco = r.NextDouble() < 0.3;
            Material wall = stucco ? m.Stuccos[r.Next(m.Stuccos.Length)] : m.Sidings[r.Next(m.Sidings.Length)];
            Material roof = m.Roofs[r.Next(m.Roofs.Length)];
            Material trim = r.NextDouble() < 0.5 ? m.TrimDark : m.TrimLight;
            float roll = (float)r.NextDouble();
            RoofKind kind = roll < 0.4f ? RoofKind.GableAlongRoad : (roll < 0.7f ? RoofKind.GableFacingRoad : RoofKind.Hip);
            HouseBody(d, lot.Name, x0, x1, z0, z1, eave, wall, roof, trim, kind, 0.5f);
            c.ServicePoints[lot.Name] = d.World(new Vector3(doorRight ? x0 + 0.25f : x1 - 0.25f, eave - 0.35f, z1 + 0.03f));

            // 正面：玄關、一樓的窗、二樓的窗或陽台
            Material door = r.NextDouble() < 0.6 ? m.DoorWood : m.DoorGray;
            d.Box(door, doorX - 0.45f, doorX + 0.45f, 0.45f, 2.5f, z1 - 0.03f, z1 + 0.025f);
            d.Box(m.Chrome, doorX + (doorRight ? -0.33f : 0.33f) - 0.015f, doorX + (doorRight ? -0.33f : 0.33f) + 0.015f, 1.25f, 1.55f, z1, z1 + 0.06f);
            d.Box(trim, doorX - 0.85f, doorX + 0.85f, 2.68f, 2.76f, z1, z1 + 0.85f);
            float lampX = doorX + (doorRight ? -0.65f : 0.65f);
            d.Box(m.PorchLight, lampX - 0.06f, lampX + 0.06f, 1.95f, 2.2f, z1, z1 + 0.09f);
            c.PorchLamps[lot.Name] = d.World(new Vector3(lampX, 2.05f, z1 + 0.35f));

            float spanA = doorRight ? x0 + 0.45f : doorX + 0.8f;
            float spanB = doorRight ? doorX - 0.8f : x1 - 0.45f;
            WindowRow(d, r, spanA, spanB, z1, r.NextDouble() < 0.45 ? 0.55f : 1.3f, r.NextDouble() < 0.45 ? 2.0f : 1.17f, trim, layout.FrontWindows);
            float upperY = FoundationHeight + StoryHeight + 0.75f;
            if (x1 - x0 >= 6.4f && r.NextDouble() < 0.45)
            {
                float bw = Mathf.Clamp((x1 - x0) * 0.55f, 3.0f, 4.6f);
                bool balconyLeft = r.NextDouble() < 0.5;
                float bx0 = balconyLeft ? x0 + 0.3f : x1 - 0.3f - bw;
                Balcony(d, r, bx0, bx0 + bw, z1, wall, trim);
                layout.FrontWindows.Add(Rect.MinMaxRect(bx0 - 0.1f, FoundationHeight + StoryHeight - 0.3f, bx0 + bw + 0.1f, FoundationHeight + StoryHeight + 2.4f));
                if (balconyLeft) WindowRow(d, r, bx0 + bw + 0.4f, x1 - 0.4f, z1, upperY, 1.17f, trim, layout.FrontWindows);
                else WindowRow(d, r, x0 + 0.4f, bx0 - 0.4f, z1, upperY, 1.17f, trim, layout.FrontWindows);
            }
            else
            {
                WindowRow(d, r, x0 + 0.4f, x1 - 0.4f, z1, upperY, 1.17f, trim, layout.FrontWindows);
            }
            SideWindows(d, r, x0, x1, z0, z1, trim);
            layout.AcUnit = r.NextDouble() < 0.6;
            layout.AcX = doorRight ? x0 + 1.1f : x1 - 1.1f;
            if (layout.AcUnit)
            {
                AcUnit(d, new Vector3(layout.AcX, 0f, z1 + 0.25f), Front);
                layout.Occupied.Add((new Vector2(layout.AcX, z1 + 0.4f), 0.55f));
            }

            // 院子裡、牆上的小物
            layout.X0 = x0;
            layout.X1 = x1;
            layout.Z0 = z0;
            layout.Z1 = z1;
            layout.DoorX = doorX;
            layout.DoorRight = doorRight;
            layout.Eave = eave;
            layout.Carport = carport;
            layout.CarportRight = carportRight;
            layout.Cp0 = cp0;
            layout.Cp1 = cp1;
            layout.WallStyle = wallStyle;
            layout.WallHeight = wallHeight;
            HomeStreetYard.House(d, layout, detail);
        }

        /// <summary>這塊地的車位是不是一定停著某種車（<see cref="HomeStreetSpec.FeaturedCars"/>）。</summary>
        static HomeStreetCarKind? FeaturedCar(string lotName)
        {
            foreach ((string lot, HomeStreetCarKind kind) in HomeStreetSpec.FeaturedCars)
                if (lot == lotName) return kind;
            return null;
        }

        /// <summary>
        /// 車位上的車：倒車停進去（車頭朝路，車頭在地界後 0.9 公尺），停在水泥地上。種類（輕自動車最多）和顏色用這塊地自己的亂數，
        /// 不動到配置房子用的亂數。離走路的地方很遠的車（岔路、轉彎後）用比較少的面。
        /// </summary>
        static void CarportCar(HomeStreetContext c, HomeStreetSpec.Lot lot, float centerX, HomeStreetCarKind? featured)
        {
            var random = new System.Random(c.Seed * 17 + StableHash(lot.Name) + 5);
            HomeStreetCarKind kind;
            if (featured.HasValue) kind = featured.Value;
            else
            {
                double roll = random.NextDouble();
                kind = roll < 0.4 ? HomeStreetCarKind.KeiWagon
                    : roll < 0.65 ? HomeStreetCarKind.Compact
                    : roll < 0.85 ? HomeStreetCarKind.Minivan
                    : HomeStreetCarKind.Sedan;
            }
            HomeStreetCarShape shape = HomeStreetCarShape.For(kind);
            HomeStreetCarPaint paint = shape.Paints[random.Next(shape.Paints.Length)];
            var local = new Vector3(centerX, 0.015f, -0.9f - shape.Length / 2f);
            Vector3 world = lot.Frame.MultiplyPoint3x4(local);
            bool far = Mathf.Abs(world.x) > 14f || Mathf.Abs(world.z) > 47f;
            HomeStreetCars.Park(c, lot.Frame, local, 0f, kind, paint, "Car_" + lot.Name, far);
        }

        /// <summary>房子的本體：基礎、外牆、屋頂、碰撞體。</summary>
        static void HouseBody(LotDraw d, string name, float x0, float x1, float z0, float z1, float eave, Material wall, Material roof, Material trim,
            RoofKind kind, float overhang)
        {
            d.Box(d.M.Foundation, x0 - 0.02f, x1 + 0.02f, 0f, FoundationHeight, z0 - 0.02f, z1 + 0.02f, bottom: false);
            d.Box(wall, x0, x1, FoundationHeight, eave, z0, z1, bottom: false);
            Roof(d, roof, wall, trim, x0, x1, z0, z1, eave, kind, overhang);
            d.Collider("House_" + name, x0, x1, 0f, eave, z0, z1);
            // 雨水管（正面的一角）
            d.Box(trim, x0 + 0.08f, x0 + 0.15f, 0.05f, eave, z1 + 0.02f, z1 + 0.09f);
        }

        /// <summary>
        /// 屋頂。在屋子中心的框架 g 裡算（屋脊沿著 g 的 X）：切妻是兩片有厚度的斜板加上三角形的山牆；寄棟是一個封閉的實體（四個斜面、
        /// 屋簷的封簷板和簷下的平面）。屋頂的上表面在牆的位置是 eave + 厚度，所以牆不會從屋頂穿出來。
        /// </summary>
        static void Roof(LotDraw d, Material roof, Material wall, Material trim, float x0, float x1, float z0, float z1, float eave, RoofKind kind, float overhang)
        {
            float xc = (x0 + x1) / 2f, zc = (z0 + z1) / 2f;
            bool ridgeAlongX = kind == RoofKind.GableAlongRoad || (kind == RoofKind.Hip && x1 - x0 >= z1 - z0);
            Matrix4x4 g = ridgeAlongX
                ? d.F * Matrix4x4.Translate(new Vector3(xc, 0f, zc))
                : d.F * Matrix4x4.TRS(new Vector3(xc, 0f, zc), Quaternion.Euler(0f, 90f, 0f), Vector3.one);
            float hl = ridgeAlongX ? (x1 - x0) / 2f : (z1 - z0) / 2f;
            float hd = ridgeAlongX ? (z1 - z0) / 2f : (x1 - x0) / 2f;
            float t = RoofThickness, ov = overhang;
            float eaveTop = eave + t - ov * Pitch;
            float ridgeTop = eave + t + hd * Pitch;
            Vector3 center = d.World(new Vector3(xc, eave, zc));
            HomeStreetMeshBuilder roofMesh = d.C.Mesh(roof, center);
            HomeStreetMeshBuilder trimMesh = d.C.Mesh(trim, center);

            if (kind == RoofKind.Hip)
            {
                float L = hl + ov, D = hd + ov, rr = Mathf.Max(0f, hl - hd);
                Vector3 P(float x, float y, float z) => g.MultiplyPoint3x4(new Vector3(x, y, z));
                Vector3 e0 = P(-L, eaveTop, -D), e1 = P(L, eaveTop, -D), e2 = P(L, eaveTop, D), e3 = P(-L, eaveTop, D);
                Vector3 r0 = P(-rr, ridgeTop, 0f), r1 = P(rr, ridgeTop, 0f);
                roofMesh.AddPolygon(new[] { e2, r1, r0, e3 });
                roofMesh.AddPolygon(new[] { e0, r0, r1, e1 });
                roofMesh.AddTriangle(e1, r1, e2);
                roofMesh.AddTriangle(e3, r0, e0);
                float yb = eaveTop - t;
                trimMesh.AddPolygon(P(-L, yb, -D), P(L, yb, -D), P(L, yb, D), P(-L, yb, D)); // 簷下
                trimMesh.AddBox(g, new Vector3(0f, eaveTop - t / 2f, D - 0.01f), new Vector3(2f * L, t, 0.02f));
                trimMesh.AddBox(g, new Vector3(0f, eaveTop - t / 2f, -D + 0.01f), new Vector3(2f * L, t, 0.02f));
                trimMesh.AddBox(g, new Vector3(L - 0.01f, eaveTop - t / 2f, 0f), new Vector3(0.02f, t, 2f * D));
                trimMesh.AddBox(g, new Vector3(-L + 0.01f, eaveTop - t / 2f, 0f), new Vector3(0.02f, t, 2f * D));
                roofMesh.AddBox(g, new Vector3(0f, ridgeTop + 0.03f, 0f), new Vector3(2f * rr + 0.2f, 0.08f, 0.22f));
                // 屋簷的雨水溝（前後）
                trimMesh.AddBox(g, new Vector3(0f, eaveTop - t - 0.04f, D + 0.05f), new Vector3(2f * L, 0.1f, 0.1f));
                trimMesh.AddBox(g, new Vector3(0f, eaveTop - t - 0.04f, -D - 0.05f), new Vector3(2f * L, 0.1f, 0.1f));
                return;
            }

            const float gableOverhang = 0.35f;
            float x = hl + gableOverhang;
            // 前（+Z）、後（-Z）兩片斜板
            Hexa(roofMesh, g, new[]
            {
                new Vector3(-x, ridgeTop - t, 0f), new Vector3(x, ridgeTop - t, 0f), new Vector3(x, eaveTop - t, hd + ov), new Vector3(-x, eaveTop - t, hd + ov),
                new Vector3(-x, ridgeTop, 0f), new Vector3(x, ridgeTop, 0f), new Vector3(x, eaveTop, hd + ov), new Vector3(-x, eaveTop, hd + ov),
            });
            Hexa(roofMesh, g, new[]
            {
                new Vector3(-x, eaveTop - t, -hd - ov), new Vector3(x, eaveTop - t, -hd - ov), new Vector3(x, ridgeTop - t, 0f), new Vector3(-x, ridgeTop - t, 0f),
                new Vector3(-x, eaveTop, -hd - ov), new Vector3(x, eaveTop, -hd - ov), new Vector3(x, ridgeTop, 0f), new Vector3(-x, ridgeTop, 0f),
            });
            // 山牆（三角柱，兩端的三角形就是山牆）
            d.C.Mesh(wall, center).AddGable(g * Matrix4x4.Rotate(Quaternion.Euler(0f, 90f, 0f)), new Vector3(0f, eave, 0f), 2f * hd, hd * Pitch, 2f * hl);
            roofMesh.AddBox(g, new Vector3(0f, ridgeTop + 0.03f, 0f), new Vector3(2f * x, 0.08f, 0.24f));
            trimMesh.AddBox(g, new Vector3(0f, eaveTop - t - 0.04f, hd + ov + 0.05f), new Vector3(2f * x, 0.1f, 0.1f));
            trimMesh.AddBox(g, new Vector3(0f, eaveTop - t - 0.04f, -hd - ov - 0.05f), new Vector3(2f * x, 0.1f, 0.1f));
        }

        static void Hexa(HomeStreetMeshBuilder mesh, Matrix4x4 frame, Vector3[] local)
        {
            var world = new Vector3[8];
            for (int i = 0; i < 8; i++) world[i] = frame.MultiplyPoint3x4(local[i]);
            mesh.AddHexahedron(world);
        }

        /// <summary>沿著正面一排窗戶（spanA 到 spanB 之間放 1–2 扇），窗戶下緣在 bottom。placed 不是 null 時記下每扇窗（含窗台、防雨板收納箱）在牆面上的範圍。</summary>
        static void WindowRow(LotDraw d, System.Random r, float spanA, float spanB, float faceZ, float bottom, float height, Material sill, List<Rect> placed = null)
        {
            float span = spanB - spanA;
            if (span < 1.0f) return;
            int count = span >= 4.2f ? 2 : 1;
            for (int i = 0; i < count; i++)
            {
                float slot = span / count;
                float width = Mathf.Min(slot - 0.5f, height > 1.5f ? 1.69f : (r.NextDouble() < 0.6 ? 1.69f : 1.2f));
                if (width < 0.6f) continue;
                float cx = spanA + slot * (i + 0.5f);
                HomeStreetWindowLook look = HomeStreetAtlas.RandomLook(r, false);
                d.Window(new Vector3(cx, bottom + height / 2f, faceZ), Front, width, height, look, sill);
                placed?.Add(Rect.MinMaxRect(cx - width / 2f - 0.1f, bottom - 0.1f, cx + width / 2f + (look == HomeStreetWindowLook.StormShutter ? 0.7f : 0.1f), bottom + height + 0.1f));
            }
        }

        /// <summary>兩側的小窗（一、二樓各一扇，偶爾是毛玻璃亮著的浴室或樓梯間）。</summary>
        static void SideWindows(LotDraw d, System.Random r, float x0, float x1, float z0, float z1, Material sill)
        {
            foreach (int side in new[] { -1, 1 })
            {
                float faceX = side < 0 ? x0 : x1;
                Vector3 outward = side < 0 ? LeftSide : RightSide;
                for (int floor = 0; floor < 2; floor++)
                {
                    if (r.NextDouble() < 0.25) continue;
                    bool small = r.NextDouble() < 0.6;
                    float width = small ? 0.6f : 1.2f;
                    float height = small ? 0.9f : 1.17f;
                    float bottom = FoundationHeight + floor * StoryHeight + (small ? 1.05f : 0.85f);
                    float z = Range(r, z0 + 1.2f, z1 - 1.2f);
                    d.Window(new Vector3(faceX, bottom + height / 2f, z), outward, width, height, HomeStreetAtlas.RandomLook(r, small), sill);
                }
            }
        }

        /// <summary>二樓的陽台：實心的扶手牆、上緣的蓋板、後面的落地窗、曬衣桿。</summary>
        static void Balcony(LotDraw d, System.Random r, float bx0, float bx1, float faceZ, Material wall, Material trim)
        {
            HomeStreetMaterials m = d.M;
            float floorY = FoundationHeight + StoryHeight - 0.1f;
            const float depth = 0.95f;
            Material parapet = r.NextDouble() < 0.5 ? wall : m.TrimLight;
            d.Box(parapet, bx0, bx1, floorY - 0.1f, floorY + 1.1f, faceZ, faceZ + depth);
            d.Box(trim, bx0 - 0.02f, bx1 + 0.02f, floorY + 1.1f, floorY + 1.14f, faceZ, faceZ + depth + 0.02f);
            float doorWidth = Mathf.Min(1.69f, bx1 - bx0 - 0.4f);
            d.Window(new Vector3((bx0 + bx1) / 2f, floorY + 0.15f + 1.0f, faceZ), Front, doorWidth, 2.0f, HomeStreetAtlas.RandomLook(r, false), null);
            // 曬衣桿（兩支吊架加一根桿子）
            float poleY = floorY + 1.55f, poleZ = faceZ + 0.6f;
            d.Box(m.Chrome, bx0 + 0.25f, bx0 + 0.28f, poleY, floorY + 2.25f, poleZ - 0.015f, poleZ + 0.015f);
            d.Box(m.Chrome, bx1 - 0.28f, bx1 - 0.25f, poleY, floorY + 2.25f, poleZ - 0.015f, poleZ + 0.015f);
            d.Mesh(m.Chrome, new Vector3(bx0, poleY, poleZ)).AddCylinder(d.World(new Vector3(bx0 + 0.15f, poleY, poleZ)), d.World(new Vector3(bx1 - 0.15f, poleY, poleZ)), 0.014f, 0.014f, 6, true, true);
        }

        static void AcUnit(LotDraw d, Vector3 at, Vector3 facing)
        {
            HomeStreetMaterials m = d.M;
            d.Box(m.AcUnit, at.x - 0.4f, at.x + 0.4f, 0.1f, 0.7f, at.z, at.z + 0.28f);
            d.Mesh(m.Dark, at).AddDisc(d.World(new Vector3(at.x + 0.12f, 0.4f, at.z + 0.282f)), d.F.MultiplyVector(facing), 0.2f, 16);
            d.Box(m.TrimDark, at.x - 0.36f, at.x + 0.36f, 0f, 0.1f, at.z + 0.04f, at.z + 0.24f, bottom: false);
        }

        /// <summary>
        /// 庭木：細的樹幹往上分成兩三枝，頂端是幾團凹凸不平、大小不一的葉叢（日本庭院常見的修剪成一團團的樹）。
        /// </summary>
        static void GardenTree(LotDraw d, Vector3 at, System.Random r)
        {
            HomeStreetMaterials m = d.M;
            float height = Range(r, 2.4f, 3.3f);
            Vector3 trunkTop = at + Vector3.up * (height * 0.55f);
            d.Mesh(m.Trunk, at).AddCylinder(d.World(at), d.World(trunkTop), 0.075f, 0.055f, 6);
            int clumps = 4 + r.Next(3);
            for (int i = 0; i < clumps; i++)
            {
                float t = (float)i / clumps;
                float angle = t * Mathf.PI * 2f + Range(r, -0.4f, 0.4f);
                float spread = i == 0 ? 0f : Range(r, 0.3f, 0.6f);
                var offset = new Vector3(Mathf.Cos(angle) * spread, height * Range(0.65f, 1.0f, r), Mathf.Sin(angle) * spread * 0.7f - 0.15f);
                float radius = i == 0 ? Range(r, 0.55f, 0.7f) : Range(r, 0.32f, 0.5f);
                Vector3 clump = at + offset;
                d.Mesh(m.Trunk, at).AddCylinder(d.World(trunkTop), d.World(clump - Vector3.up * radius * 0.5f), 0.035f, 0.022f, 4, false, false);
                d.Mesh(m.Foliage, at).AddBlob(d.World(clump), new Vector3(radius * 1.15f, radius * 0.8f, radius * 1.1f), 0.28f, r.Next());
            }
        }

        static float Range(float min, float max, System.Random r) => Range(r, min, max);

        /// <summary>盆栽：深色的花盆和一團葉子。</summary>
        static void PottedPlant(LotDraw d, Vector3 at, System.Random r)
        {
            HomeStreetMaterials m = d.M;
            float height = Range(r, 0.25f, 0.38f);
            d.Mesh(m.TrimDark, at).AddCylinder(d.World(at), d.World(at + Vector3.up * height), 0.13f, 0.17f, 10);
            float leaf = Range(r, 0.2f, 0.32f);
            d.Mesh(m.Foliage, at).AddBlob(d.World(at + Vector3.up * (height + leaf * 0.6f)), new Vector3(leaf, leaf * 0.9f, leaf), 0.3f, r.Next(), 10, 6);
        }

        /// <summary>灌木：一兩團貼著地面、凹凸不平的葉叢。</summary>
        static void Shrub(LotDraw d, Vector3 at, float radius, System.Random r)
        {
            HomeStreetMaterials m = d.M;
            int clumps = 1 + r.Next(2);
            for (int i = 0; i < clumps; i++)
            {
                var offset = new Vector3(i * radius * 0.9f - radius * 0.3f * i, radius * 0.62f, Range(r, -0.15f, 0.15f) * i);
                float rr = radius * (i == 0 ? 1f : 0.75f);
                d.Mesh(m.Foliage, at).AddBlob(d.World(at + offset), new Vector3(rr * 1.1f, rr * 0.75f, rr), 0.25f, r.Next());
            }
        }

        // ---- 圍牆、大門、伸縮門 ----

        /// <summary>
        /// 臨路的圍牆（地界的內側，厚 0.12 公尺）：style 0 灰色水泥磚、1 化粧磚（米色）、2 矮磚牆加鋁格柵、3 矮磚牆加樹籬、4 大谷石。
        /// openings 是大門、車位的開口（地塊的 x 範圍）。頂端的蓋板和圍牆都不超出地界。
        /// </summary>
        static void RoadWall(LotDraw d, string name, float from, float to, List<(float a, float b)> openings, int style, float height, System.Random r)
        {
            HomeStreetMaterials m = d.M;
            float cursor = from;
            var segments = new List<(float a, float b)>();
            foreach ((float a, float b) in openings)
            {
                if (a > cursor + 0.01f) segments.Add((cursor, a));
                cursor = Mathf.Max(cursor, b);
            }
            if (to > cursor + 0.01f) segments.Add((cursor, to));

            foreach ((float a, float b) in segments)
            {
                switch (style)
                {
                    case 0:
                    case 1:
                    case 4:
                        d.Box(style == 0 ? m.BlockGray : style == 1 ? m.BlockTan : m.OyaStone, a, b, 0f, height, -0.12f, 0f, bottom: false);
                        d.Box(m.WallCap, a, b, height, height + 0.05f, -0.13f, 0f);
                        d.Collider("Wall_" + name, a, b, 0f, height + 0.05f, -0.13f, 0f);
                        break;
                    case 2:
                    {
                        const float low = 0.6f, fence = 0.8f;
                        d.Box(m.BlockTan, a, b, 0f, low, -0.12f, 0f, bottom: false);
                        d.Box(m.WallCap, a, b, low, low + 0.05f, -0.13f, 0f);
                        float top = low + 0.05f + fence;
                        d.Box(m.AluminumDark, a, b, top - 0.04f, top, -0.09f, -0.04f);
                        d.Box(m.AluminumDark, a, b, low + 0.06f, low + 0.1f, -0.09f, -0.04f);
                        for (float x = a + 0.06f; x < b - 0.03f; x += 0.11f)
                            d.Box(m.AluminumDark, x - 0.012f, x + 0.012f, low + 0.1f, top - 0.04f, -0.08f, -0.05f, bottom: false);
                        d.Collider("Wall_" + name, a, b, 0f, top, -0.13f, 0f);
                        break;
                    }
                    default:
                    {
                        const float low = 0.4f;
                        float hedgeTop = Range(r, 1.5f, 1.75f);
                        d.Box(m.BlockGray, a, b, 0f, low, -0.12f, 0f, bottom: false);
                        d.Box(m.WallCap, a, b, low, low + 0.05f, -0.13f, 0f);
                        d.Box(m.Hedge, a + 0.05f, b - 0.05f, low + 0.05f, hedgeTop, -0.6f, -0.08f);
                        d.Collider("Hedge_" + name, a, b, 0f, hedgeTop, -0.6f, 0f);
                        break;
                    }
                }
            }
        }

        /// <summary>大門：兩根門柱（一根有對講機、有的有門燈）、關著的鋁製門扉。開口寬 1.0 公尺（推估）。</summary>
        static void Gate(LotDraw d, string name, float x, bool lamp, System.Random r)
        {
            HomeStreetMaterials m = d.M;
            Material post = r.NextDouble() < 0.5 ? m.BlockTan : m.Stuccos[0];
            const float postWidth = 0.22f, postHeight = 1.35f;
            float a = x - 0.72f, b = x + 0.72f;
            d.Box(post, a, a + postWidth, 0f, postHeight, -postWidth, 0f, bottom: false);
            d.Box(post, b - postWidth, b, 0f, postHeight, -postWidth, 0f, bottom: false);
            d.Box(m.WallCap, a - 0.01f, a + postWidth + 0.01f, postHeight, postHeight + 0.05f, -postWidth - 0.01f, 0f);
            d.Box(m.WallCap, b - postWidth - 0.01f, b + 0.01f, postHeight, postHeight + 0.05f, -postWidth - 0.01f, 0f);
            // 對講機（門柱朝路的那一面，凹進去一點）
            d.Box(m.TrimDark, a + 0.05f, a + 0.17f, 1.1f, 1.28f, -0.012f, 0f);
            if (lamp) d.Box(m.PorchLight, b - postWidth + 0.04f, b - 0.04f, postHeight + 0.05f, postHeight + 0.24f, -postWidth + 0.04f, -0.04f);
            // 門扉（兩扇，關著）：外框和直條
            float g0 = a + postWidth, g1 = b - postWidth;
            const float gz0 = -0.19f, gz1 = -0.15f;
            d.Box(m.AluminumDark, g0, g1, 0.06f, 0.1f, gz0, gz1);
            d.Box(m.AluminumDark, g0, g1, 1.06f, 1.1f, gz0, gz1);
            for (float gx = g0 + 0.04f; gx < g1 - 0.02f; gx += 0.09f)
                d.Box(m.AluminumDark, gx - 0.012f, gx + 0.012f, 0.1f, 1.06f, gz0 + 0.01f, gz1 - 0.01f, bottom: false);
            d.Collider("Gate_" + name, a, b, 0f, postHeight, -postWidth, 0f);
        }

        /// <summary>車位的伸縮門（關著）：上下兩條軌、直柱和交叉的斜桿，銀色。</summary>
        static void CarportGate(LotDraw d, string name, float a, float b, System.Random r)
        {
            HomeStreetMaterials m = d.M;
            const float z0 = -0.16f, z1 = -0.1f, top = 1.15f;
            d.Box(m.AluminumSilver, a + 0.02f, b - 0.02f, 0.06f, 0.11f, z0, z1);
            d.Box(m.AluminumSilver, a + 0.02f, b - 0.02f, top - 0.05f, top, z0, z1);
            d.Box(m.AluminumSilver, a, a + 0.08f, 0f, top + 0.05f, z0 - 0.02f, z1 + 0.02f, bottom: false);
            const float pitch = 0.34f;
            for (float x = a + 0.08f; x < b - 0.05f; x += pitch)
            {
                d.Box(m.AluminumSilver, x - 0.012f, x + 0.012f, 0.11f, top - 0.05f, z0 + 0.01f, z1 - 0.01f, bottom: false);
                float x2 = Mathf.Min(x + pitch, b - 0.03f);
                float len = Mathf.Sqrt((x2 - x) * (x2 - x) + (top - 0.16f) * (top - 0.16f));
                float angle = Mathf.Atan2(top - 0.16f, x2 - x) * Mathf.Rad2Deg;
                var mid = new Vector3((x + x2) / 2f, (top + 0.06f) / 2f, (z0 + z1) / 2f);
                foreach (float sign in new[] { 1f, -1f })
                {
                    Matrix4x4 bar = d.F * Matrix4x4.TRS(mid, Quaternion.Euler(0f, 0f, sign * angle), Vector3.one);
                    d.C.Mesh(m.AluminumSilver, d.World(mid)).AddBox(bar, Vector3.zero, new Vector3(len, 0.018f, 0.015f));
                }
            }
            d.Collider("CarportGate_" + name, a, b, 0f, top + 0.05f, -0.2f, -0.06f);
        }

        /// <summary>
        /// 收到一邊的伸縮門（車位開著）：摺起來的一束直柱和斜桿靠在車棚那一側的門柱旁，地上留著一小段軌道。
        /// </summary>
        static void CarportGateFolded(LotDraw d, string name, float a, float b, bool foldRight)
        {
            HomeStreetMaterials m = d.M;
            const float z0 = -0.16f, z1 = -0.1f, top = 1.15f, bundle = 0.3f;
            float f0 = foldRight ? b - bundle : a, f1 = foldRight ? b : a + bundle;
            float post = foldRight ? b - 0.08f : a;
            d.Box(m.AluminumSilver, post, post + 0.08f, 0f, top + 0.05f, z0 - 0.02f, z1 + 0.02f, bottom: false);
            d.Box(m.AluminumSilver, f0, f1, 0.06f, 0.11f, z0, z1);
            d.Box(m.AluminumSilver, f0, f1, top - 0.05f, top, z0, z1);
            for (float x = f0 + 0.03f; x < f1 - 0.06f; x += 0.04f)
                d.Box(m.AluminumSilver, x - 0.01f, x + 0.01f, 0.11f, top - 0.05f, z0 + 0.008f, z1 - 0.008f, bottom: false);
            // 收起來的斜桿幾乎是直的，交錯著
            for (float x = f0 + 0.05f; x < f1 - 0.08f; x += 0.08f)
            {
                var mid = new Vector3(x + 0.02f, (top + 0.06f) / 2f, (z0 + z1) / 2f);
                foreach (float sign in new[] { 1f, -1f })
                {
                    Matrix4x4 bar = d.F * Matrix4x4.TRS(mid, Quaternion.Euler(0f, 0f, sign * 85f), Vector3.one);
                    d.C.Mesh(m.AluminumSilver, d.World(mid)).AddBox(bar, Vector3.zero, new Vector3(top - 0.2f, 0.016f, 0.014f));
                }
            }
            d.Collider("CarportGate_" + name, f0, f1, 0f, top + 0.05f, -0.2f, -0.06f);
        }

        /// <summary>鋁製車棚：一側兩根柱子、半透明的屋頂板。</summary>
        static void CarportRoof(LotDraw d, float a, float b, float zBack, bool postsOnRight)
        {
            HomeStreetMaterials m = d.M;
            const float height = 2.3f, zFront = -0.6f;
            float postX = postsOnRight ? b - 0.12f : a + 0.12f;
            foreach (float z in new[] { zFront - 0.4f, zBack + 0.3f })
                d.Box(m.AluminumSilver, postX - 0.05f, postX + 0.05f, 0f, height, z - 0.05f, z + 0.05f, bottom: false);
            d.Box(m.AluminumSilver, postX - 0.06f, postX + 0.06f, height - 0.12f, height, zBack, zFront);
            d.Box(m.AluminumSilver, a - 0.1f, b + 0.1f, height - 0.08f, height, zFront - 0.06f, zFront);
            d.Box(m.AluminumSilver, a - 0.1f, b + 0.1f, height - 0.08f, height, zBack, zBack + 0.06f);
            d.Box(m.ShelterRoof, a - 0.1f, b + 0.1f, height - 0.02f, height, zBack + 0.06f, zFront - 0.06f);
        }

        /// <summary>兩側的界牆（灰色水泥磚 1.6 公尺，或樹籬）：從地界往裡面延伸到地塊的後端。</summary>
        static void SideWalls(LotDraw d, HomeStreetSpec.Lot lot, int style)
        {
            HomeStreetMaterials m = d.M;
            float half = lot.Width / 2f;
            foreach ((bool build, float x) in new[] { (lot.RightWall, half - 0.06f), (lot.LeftWall, -half + 0.06f) })
            {
                if (!build) continue;
                if (style == 3)
                {
                    d.Box(m.Hedge, x - 0.25f, x + 0.25f, 0f, 1.6f, -lot.Depth, -0.1f);
                    d.Collider("Hedge_" + lot.Name, x - 0.25f, x + 0.25f, 0f, 1.6f, -lot.Depth, -0.1f);
                    continue;
                }
                d.Box(m.BlockGray, x - 0.06f, x + 0.06f, 0f, 1.6f, -lot.Depth, -0.13f, bottom: false);
                d.Box(m.WallCap, x - 0.065f, x + 0.065f, 1.6f, 1.65f, -lot.Depth, -0.13f);
                d.Collider("Wall_" + lot.Name, x - 0.065f, x + 0.065f, 0f, 1.65f, -lot.Depth, -0.13f);
            }
        }

        // ---- 月租停車場 ----

        /// <summary>
        /// 月租停車場：柏油、白線、每格後端的車輪擋，後面一道水泥磚牆（牆上每格一塊空白的號碼牌）、兩側的界牆，
        /// 臨路那一側是開的；路邊的角落立一塊沒有字的招牌。車子倒車停進去（車頭朝路）。
        /// </summary>
        static void ParkingLot(HomeStreetContext c, HomeStreetSpec.Lot lot)
        {
            var d = new LotDraw(c, lot.Frame);
            HomeStreetMaterials m = c.M;
            float half = lot.Width / 2f;
            const float back = HomeStreetSpec.ParkingBackZ;
            float stall = HomeStreetSpec.ParkingStallWidth;
            float x0 = -1.5f * stall;

            // 地面：柏油（到後面的牆）、白線、車輪擋
            d.Box(m.LotAsphalt, -half, half, -0.1f, 0.004f, back, -0.02f, bottom: false);
            for (int i = 0; i <= 3; i++)
            {
                float x = x0 + i * stall;
                d.Box(m.Paint, x - 0.06f, x + 0.06f, 0.004f, 0.007f, back + 0.3f, -0.6f, bottom: false);
            }
            for (int i = 0; i < 3; i++)
            {
                float cx = x0 + (i + 0.5f) * stall;
                float stopZ = HomeStreetSpec.ParkingCarStopZ;
                foreach (float side in new[] { -0.6f, 0.6f })
                    d.Box(m.Concrete, cx + side - 0.3f, cx + side + 0.3f, 0f, 0.12f, stopZ - 0.075f, stopZ + 0.075f, bottom: false);
            }

            // 後面的牆（水泥磚 1.5 公尺）和每格一塊空白的號碼牌
            d.Box(m.BlockGray, -half, half, 0f, 1.5f, back - 0.12f, back, bottom: false);
            d.Box(m.WallCap, -half, half, 1.5f, 1.55f, back - 0.13f, back);
            d.Collider("Wall_" + lot.Name, -half, half, 0f, 1.55f, back - 0.13f, back);
            HomeStreetMeshBuilder props = c.Mesh(m.Props.Material, d.World(new Vector3(0f, 1f, back)));
            for (int i = 0; i < 3; i++)
            {
                float cx = x0 + (i + 0.5f) * stall;
                props.AddBoxUv(d.F, new Vector3(cx, 1.1f, back + 0.008f), new Vector3(0.3f, 0.2f, 0.012f), HomeStreetPalette.Uv((int)HomeStreetColor.SignWhite));
                props.AddBoxUv(d.F, new Vector3(cx, 1.1f, back + 0.004f), new Vector3(0.32f, 0.22f, 0.008f), HomeStreetPalette.Uv((int)HomeStreetColor.SignBlue));
            }
            SideWalls(d, lot, 0);

            // 路邊角落（車站那一側）的招牌：兩根柱子、白底藍框的板子，沒有字（離界牆 0.4 公尺）
            float sx = half - 0.65f;
            const float sz = -0.35f;
            foreach (float px in new[] { sx - 0.42f, sx + 0.02f })
                props.AddBoxUv(d.F, new Vector3(px, 0.95f, sz), new Vector3(0.05f, 1.9f, 0.05f), HomeStreetPalette.Uv((int)HomeStreetColor.MeterGray));
            props.AddBoxUv(d.F, new Vector3(sx - 0.2f, 1.62f, sz + 0.03f), new Vector3(0.9f, 0.6f, 0.02f), HomeStreetPalette.Uv((int)HomeStreetColor.SignBlue));
            props.AddBoxUv(d.F, new Vector3(sx - 0.2f, 1.6f, sz + 0.042f), new Vector3(0.84f, 0.5f, 0.008f), HomeStreetPalette.Uv((int)HomeStreetColor.SignWhite));
            c.Record("ParkingSign_" + lot.Name, HomeStreetCars.WorldBounds(d.F, new Vector3(sx - 0.2f, 0.96f, sz), new Vector3(0.95f, 1.92f, 0.12f)), solid: false);

            // 車子：倒車停進去，後輪碰到車輪擋
            foreach ((int i, HomeStreetCarKind kind, HomeStreetCarPaint paint) in HomeStreetSpec.ParkingCars)
            {
                HomeStreetCarShape shape = HomeStreetCarShape.For(kind);
                float cx = x0 + (i + 0.5f) * stall;
                float front = HomeStreetSpec.ParkingCarFrontZ(kind);
                HomeStreetCars.Park(c, lot.Frame, new Vector3(cx, 0.004f, front - shape.Length / 2f), 0f, kind, paint, $"Car_{lot.Name}_{i}");
            }
        }

        // ---- 第二排的住宅（簡化） ----

        static void BackHouse(HomeStreetContext c, HomeStreetSpec.Lot lot, System.Random r)
        {
            var d = new LotDraw(c, lot.Frame);
            HomeStreetMaterials m = c.M;
            float half = lot.Width / 2f;
            float x0 = -half + Range(r, 0.8f, 1.4f), x1 = half - Range(r, 0.8f, 1.4f);
            float z1 = -Range(r, 1.5f, 2.5f), z0 = z1 - Range(r, 7.0f, 8.5f);
            float eave = FoundationHeight + 2f * StoryHeight + Range(r, -0.2f, 0.2f);
            Material wall = r.NextDouble() < 0.3 ? m.Stuccos[r.Next(m.Stuccos.Length)] : m.Sidings[r.Next(m.Sidings.Length)];
            float roll = (float)r.NextDouble();
            RoofKind kind = roll < 0.4f ? RoofKind.GableAlongRoad : (roll < 0.7f ? RoofKind.GableFacingRoad : RoofKind.Hip);
            Material trim = r.NextDouble() < 0.5 ? m.TrimDark : m.TrimLight;
            HouseBody(d, lot.Name, x0, x1, z0, z1, eave, wall, m.Roofs[r.Next(m.Roofs.Length)], trim, kind, 0.5f);
            float upperY = FoundationHeight + StoryHeight + 0.75f;
            WindowRow(d, r, x0 + 0.4f, x1 - 0.4f, z1, upperY, 1.17f, null);
            WindowRow(d, r, x0 + 0.4f, x1 - 0.4f, z1, 1.3f, 1.17f, null);
            SideWindows(d, r, x0, x1, z0, z1, null);
            // 背面（朝第一排的房子那一側看得到）
            for (int floor = 0; floor < 2; floor++)
            {
                float y = FoundationHeight + floor * StoryHeight + 1.3f;
                d.Window(new Vector3(Range(r, x0 + 1f, x1 - 1f), y, z0), Back, 1.2f, 1.1f, HomeStreetAtlas.RandomLook(r, false), null);
            }
        }

        // ---- 關著的小店（自動販賣機放在它門前） ----

        static void ShopLot(HomeStreetContext c, HomeStreetSpec.Lot lot, System.Random r)
        {
            var d = new LotDraw(c, lot.Frame);
            HomeStreetMaterials m = c.M;
            float half = lot.Width / 2f;
            // 地塊座標：x = 世界 z - 中心、z = -(世界 x - 地界)
            float L(float worldZ) => worldZ - lot.FrontCenter.z;
            const float setback = 2.2f;
            float x0 = -half + 0.4f, x1 = half - 0.4f, z1 = -setback, z0 = z1 - 9f;
            float eave = FoundationHeight + 2f * StoryHeight - 0.2f;
            Material wall = m.Stuccos[2];
            HouseBody(d, lot.Name, x0, x1, z0, z1, eave, wall, m.Roofs[3], m.TrimDark, RoofKind.GableFacingRoad, 0.45f);

            // 門前的水泥地（自動販賣機站在上面）
            d.Box(m.Concrete, x0, L(-21.2f), 0f, 0.012f, z1, -0.01f, bottom: false);
            // 一樓：鐵捲門、捲門箱、遮雨棚、沒有字的舊招牌
            float s0 = L(-29.0f), s1 = L(-24.0f);
            d.Box(m.Shutter, s0, s1, 0.02f, 2.6f, z1, z1 + 0.04f);
            d.Box(m.TrimDark, s0 - 0.1f, s1 + 0.1f, 2.6f, 2.95f, z1, z1 + 0.32f);
            float awningOut = 0.95f;
            Matrix4x4 awning = d.F * Matrix4x4.TRS(new Vector3((s0 + s1) / 2f, 3.05f, z1 + awningOut / 2f), Quaternion.Euler(16f, 0f, 0f), Vector3.one);
            d.C.Mesh(m.Awning, d.World(new Vector3(0f, 3f, z1))).AddBox(awning, Vector3.zero, new Vector3(s1 - s0 + 0.4f, 0.04f, awningOut + 0.1f));
            d.Box(m.TrimLight, s0 + 0.3f, s1 - 0.3f, 3.35f, 3.95f, z1, z1 + 0.06f);
            d.Box(m.TrimDark, s0 + 0.25f, s1 - 0.25f, 3.32f, 3.35f, z1, z1 + 0.07f);
            // 店旁邊的住家入口（門燈亮著）
            float doorX = L(-30.6f);
            d.Box(m.DoorWood, doorX - 0.45f, doorX + 0.45f, 0.1f, 2.15f, z1 - 0.03f, z1 + 0.025f);
            d.Box(m.PorchLight, doorX + 0.6f, doorX + 0.72f, 1.9f, 2.15f, z1, z1 + 0.09f);
            d.Box(m.TrimDark, doorX - 0.7f, doorX + 0.7f, 2.4f, 2.47f, z1, z1 + 0.7f);
            // 二樓
            float upperY = FoundationHeight + StoryHeight + 0.6f;
            d.Window(new Vector3(L(-28.6f), upperY + 0.58f, z1), Front, 1.69f, 1.17f, HomeStreetWindowLook.WarmCurtain, m.TrimDark);
            d.Window(new Vector3(L(-25.0f), upperY + 0.58f, z1), Front, 1.69f, 1.17f, HomeStreetWindowLook.StormShutter, m.TrimDark);
            d.Window(new Vector3(L(-22.6f), upperY + 0.45f, z1), Front, 0.6f, 0.9f, HomeStreetWindowLook.Frosted, m.TrimDark);
            SideWindows(d, r, x0, x1, z0, z1, m.TrimDark);

            // 臨路：販賣機和回收箱的北邊是花台，南邊是矮磚牆和大門
            float planter0 = L(-24.6f), planter1 = L(-21.15f);
            d.Box(m.BlockTan, planter0, planter1, 0f, 0.45f, -0.65f, -0.05f, bottom: false);
            d.Box(m.Gravel, planter0 + 0.06f, planter1 - 0.06f, 0.45f, 0.46f, -0.59f, -0.11f);
            for (float x = planter0 + 0.45f; x < planter1 - 0.3f; x += 0.85f)
                d.Mesh(m.Foliage, new Vector3(x, 0f, -0.35f)).AddBlob(d.World(new Vector3(x, 0.72f, -0.35f)), new Vector3(0.38f, 0.3f, 0.28f), 0.22f, (int)(x * 100f));
            d.Collider("Planter_" + lot.Name, planter0, planter1, 0f, 1.0f, -0.65f, -0.05f);
            var openings = new List<(float a, float b)> { (L(-31.3f), L(-29.9f)), (L(-28.65f), half + 1f) };
            RoadWall(d, lot.Name, -half, half, openings, 0, 1.2f, r);
            Gate(d, lot.Name, L(-30.6f), false, r);
            d.Box(m.Concrete, L(-31.3f), L(-29.9f), 0f, 0.015f, z1, -0.05f, bottom: false);
            // 南邊的界牆在 E1b 那塊地；北邊（+Z）的界牆
            SideWalls(d, lot, 0);
        }

        // ---- 住處的公寓 ----

        static void ApartmentLot(HomeStreetContext c, HomeStreetSpec.Lot lot, System.Random r)
        {
            var d = new LotDraw(c, lot.Frame);
            HomeStreetMaterials m = c.M;
            float half = lot.Width / 2f;
            float L(float worldZ) => worldZ - lot.FrontCenter.z;
            float Z(float worldX) => -(worldX - HomeStreetSpec.RoadHalfWidth);
            float x0 = L(HomeStreetSpec.ApartmentZMin), x1 = L(HomeStreetSpec.ApartmentZMax);
            float z1 = Z(HomeStreetSpec.ApartmentFrontX), z0 = Z(HomeStreetSpec.ApartmentBackX);
            float corridor = HomeStreetSpec.ApartmentCorridorWidth;
            const float floorHeight = 2.75f;
            const float floor2 = 0.35f + floorHeight;
            float eave = 0.35f + 2f * floorHeight + 0.1f;

            // 本體、屋頂（蓋住外廊）
            d.Box(m.Foundation, x0, x1, 0f, 0.35f, z0, z1, bottom: false);
            d.Box(m.ApartmentSiding, x0, x1, 0.35f, eave, z0, z1, bottom: false);
            Roof(d, m.Roofs[1], m.ApartmentSiding, m.TrimLight, x0, x1, z0, z1 + corridor, eave, RoofKind.GableAlongRoad, 0.45f);
            d.Collider("Apartment", x0, x1, 0f, eave, z0, z1);
            c.ServicePoints[lot.Name] = d.World(new Vector3(x1 - 0.3f, eave - 0.4f, z1 + 0.03f));

            // 二樓外廊：樓板、實心的扶手牆、樓板下的燈
            d.Box(m.Concrete, x0, x1, floor2 - 0.2f, floor2, z1, z1 + corridor);
            d.Box(m.Railing, x0, x1, floor2, floor2 + 1.1f, z1 + corridor - 0.06f, z1 + corridor);
            d.Box(m.Railing, x1 - 0.06f, x1, floor2, floor2 + 1.1f, z1, z1 + corridor);
            d.Box(m.TrimLight, x0 - 0.02f, x1 + 0.02f, floor2 + 1.1f, floor2 + 1.14f, z1 + corridor - 0.08f, z1 + corridor + 0.02f);
            // 外廊的柱子
            for (float x = x0 + 0.1f; x < x1; x += (x1 - x0 - 0.2f) / 3f)
                d.Box(m.SteelDark, x - 0.06f, x + 0.06f, 0f, floor2 - 0.2f, z1 + corridor - 0.14f, z1 + corridor - 0.02f, bottom: false);

            // 每層 4 戶：門、門上的燈、廚房的小窗（毛玻璃）
            const float unit = 3.5f;
            for (int floor = 0; floor < 2; floor++)
            {
                float y = floor == 0 ? 0.35f : floor2;
                for (int u = 0; u < 4; u++)
                {
                    float ux = x0 + unit * u;
                    float doorX = ux + 0.75f;
                    d.Box(m.ApartmentDoor, doorX - 0.42f, doorX + 0.42f, y, y + 2.0f, z1 - 0.02f, z1 + 0.03f);
                    d.Box(m.Chrome, doorX + 0.28f, doorX + 0.32f, y + 0.9f, y + 1.1f, z1, z1 + 0.06f);
                    d.Box(m.CorridorLight, doorX - 0.1f, doorX + 0.1f, y + 2.12f, y + 2.22f, z1, z1 + 0.08f);
                    HomeStreetWindowLook look = r.NextDouble() < 0.55 ? HomeStreetWindowLook.Frosted : HomeStreetWindowLook.Dark;
                    d.Window(new Vector3(ux + 2.2f, y + 1.45f, z1), Front, 0.9f, 0.8f, look, m.TrimLight);
                    // 電錶箱
                    d.Box(m.TrimLight, ux + 3.0f, ux + 3.3f, y + 1.3f, y + 1.75f, z1, z1 + 0.12f);
                }
            }
            // 樓板下（一樓的走廊上方）的燈
            for (float x = x0 + 1.75f; x < x1; x += 3.5f)
                d.Box(m.CorridorLight, x - 0.15f, x + 0.15f, floor2 - 0.23f, floor2 - 0.2f, z1 + 0.4f, z1 + 0.75f);

            // 北端（朝轉彎後的路）的窗戶
            for (int floor = 0; floor < 2; floor++)
            {
                float y = (floor == 0 ? 0.35f : floor2) + 1.35f;
                d.Window(new Vector3(x1, y, (z0 + z1) / 2f), RightSide, 1.2f, 1.1f, HomeStreetAtlas.RandomLook(r, false), m.TrimLight);
            }

            // 鋼骨樓梯：沿著外廊的方向，從車站那一端爬上二樓外廊
            float sb = L(HomeStreetSpec.ApartmentStairBottomZ);
            int steps = 14;
            float run = (x0 - sb) / steps;
            float rise = floor2 / steps;
            for (int i = 0; i < steps; i++)
            {
                float sx = sb + run * i;
                d.Box(m.SteelDark, sx, sx + run + 0.03f, rise * (i + 1) - 0.04f, rise * (i + 1), z1 + 0.05f, z1 + corridor - 0.05f);
            }
            foreach (float sz in new[] { z1 + 0.03f, z1 + corridor - 0.03f })
            {
                Vector3 a = d.World(new Vector3(sb, 0.05f, sz)), b = d.World(new Vector3(x0, floor2 - 0.05f, sz));
                // 斜梁（兩側）和扶手
                d.C.Mesh(m.SteelDark, a).AddCylinder(a, b, 0.05f, 0.05f, 4, true, true);
                Vector3 ha = d.World(new Vector3(sb, 0.95f, sz)), hb = d.World(new Vector3(x0, floor2 + 0.95f, sz));
                d.C.Mesh(m.SteelDark, ha).AddCylinder(ha, hb, 0.02f, 0.02f, 6, true, true);
                for (float t = 0.15f; t < 1f; t += 0.3f)
                {
                    Vector3 p = Vector3.Lerp(a, b, t);
                    d.C.Mesh(m.SteelDark, p).AddCylinder(p, p + Vector3.up * 0.95f, 0.015f, 0.015f, 4, false, false);
                }
            }
            d.Collider("ApartmentStair", sb, x0, 0f, floor2 + 1f, z1, z1 + corridor);

            // 前院：大門到樓梯、外廊的步道，車棚（自行車），信箱
            float gate0 = L(HomeStreetSpec.ApartmentGateZMin), gate1 = L(HomeStreetSpec.ApartmentGateZMax);
            d.Box(m.Concrete, gate0, gate1, 0f, 0.015f, z1 + corridor, -0.05f, bottom: false);
            d.Box(m.Concrete, sb - 0.3f, x1, 0f, 0.012f, z1 - 0.05f, z1 + corridor + 0.4f, bottom: false);
            float shelter0 = L(28.0f), shelter1 = L(32.4f);
            const float shelterHeight = 2.2f;
            float sz0 = z1 + corridor + 0.25f, sz1 = -0.35f;
            foreach (float x in new[] { shelter0 + 0.05f, shelter1 - 0.05f })
                d.Box(m.SteelDark, x - 0.04f, x + 0.04f, 0f, shelterHeight, sz0, sz0 + 0.08f, bottom: false);
            d.Box(m.SteelDark, shelter0, shelter1, shelterHeight - 0.08f, shelterHeight, sz0, sz0 + 0.1f);
            d.Box(m.ShelterRoof, shelter0, shelter1, shelterHeight - 0.02f, shelterHeight + 0.01f, sz0, sz1);
            for (int i = 0; i < 6; i++)
            {
                float bx = shelter0 + 0.4f + i * 0.68f;
                Vector3 at = d.World(new Vector3(bx, 0f, (sz0 + sz1) / 2f + 0.05f));
                HomeStreetProps.Bicycle(c, at, lot.FacingYaw + 180f + (i % 2 == 0 ? 0f : 4f), c.M.BikeFrames[(i + 1) % c.M.BikeFrames.Length]);
            }
            d.Collider("BicycleShelter", shelter0, shelter1, 0f, shelterHeight, sz0, sz1);
            // 集合信箱（2 排 × 4 個）
            float mb = L(35.3f);
            d.Box(m.AluminumSilver, mb, mb + 0.82f, 0.8f, 1.42f, -0.62f, -0.3f);
            d.Box(m.SteelDark, mb + 0.05f, mb + 0.77f, 0f, 0.8f, -0.55f, -0.37f, bottom: false);
            for (int row = 0; row < 2; row++)
                for (int col = 0; col < 4; col++)
                    d.Box(m.TrimDark, mb + 0.06f + col * 0.19f, mb + 0.21f + col * 0.19f, 0.88f + row * 0.28f, 0.9f + row * 0.28f, -0.3f, -0.29f);
            d.Collider("Mailboxes", mb, mb + 0.82f, 0f, 1.42f, -0.62f, -0.3f);

            // 臨路：矮磚牆加鋁格柵，入口是開的
            var openings = new List<(float a, float b)> { (gate0 - 0.22f, gate1 + 0.22f) };
            RoadWall(d, lot.Name, -half, half, openings, 2, 0f, r);
            // 入口兩側的門柱
            d.Box(m.BlockTan, gate0 - 0.22f, gate0, 0f, 1.3f, -0.22f, 0f, bottom: false);
            d.Box(m.BlockTan, gate1, gate1 + 0.22f, 0f, 1.3f, -0.22f, 0f, bottom: false);
            d.Collider("ApartmentGatePost", gate0 - 0.22f, gate0, 0f, 1.3f, -0.22f, 0f);
            d.Collider("ApartmentGatePost", gate1, gate1 + 0.22f, 0f, 1.3f, -0.22f, 0f);
            SideWalls(d, lot, 0);
        }

        // ---- 遠景 ----

        /// <summary>遠景的中高層住宅（距離 70–150 公尺，高 15–39 公尺）：外牆很暗，約三成的窗戶亮著。</summary>
        static void DistantBlocks(HomeStreetContext c)
        {
            (Vector3 center, Vector3 size)[] blocks =
            {
                (new Vector3(72f, 0f, -96f), new Vector3(36f, 21f, 14f)),
                (new Vector3(-82f, 0f, -58f), new Vector3(14f, 27f, 40f)),
                (new Vector3(96f, 0f, 22f), new Vector3(16f, 15f, 44f)),
                (new Vector3(-96f, 0f, 48f), new Vector3(18f, 24f, 30f)),
                (new Vector3(28f, 0f, 118f), new Vector3(42f, 30f, 15f)),
                (new Vector3(-42f, 0f, 128f), new Vector3(30f, 18f, 14f)),
                (new Vector3(-30f, 0f, -138f), new Vector3(40f, 33f, 15f)),
                (new Vector3(122f, 0f, -40f), new Vector3(15f, 39f, 30f)),
                (new Vector3(60f, 0f, 70f), new Vector3(24f, 18f, 14f)),
                (new Vector3(-62f, 0f, 98f), new Vector3(14f, 21f, 24f)),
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
