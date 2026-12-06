using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 獨棟住宅的院子和外牆上的小物（日本住宅區晚上走過去看得到的東西，都沒有文字）：
    /// <list type="bullet">
    /// <item>門柱上的名牌（空白，石材、木頭或石板）和信箱的投信口。</item>
    /// <item>外牆上的電錶（往屋簷拉一根配線管）、瓦斯錶（下面兩根管子）；有些人家是桶裝瓦斯（兩支灰色的鋼瓶綁在側面的牆邊）。</item>
    /// <item>冷氣：地上的室外機拉一條米色的配管蓋上牆；有些二樓的外牆掛著室外機（鐵架撐著）。</item>
    /// <item>圍牆上的小盆栽、大門裡面的盆栽、矮牆後面的花台、步道旁的太陽能庭園燈（白色的小光點）、水管捲盤。</item>
    /// <item>車位空著的人家停腳踏車；矮牆（看得到裡面）的人家腳踏車靠在牆邊，或停在大門裡面。</item>
    /// </list>
    /// 全部在地界裡面（不會伸到路上），沒有碰撞體（都比牆矮或貼在牆上），登記在 <see cref="HomeStreetContext.Items"/>。
    /// 用和房子配置分開的亂數，加不加這些東西都不會改變房子的樣子。
    /// </summary>
    public static class HomeStreetYard
    {
        /// <summary>一戶的配置（地塊座標，見 <see cref="HomeStreetSpec.Lot"/>）：蓋房子時記下來，放小物時避開窗戶、灌木、車位。</summary>
        internal sealed class HouseLayout
        {
            public HomeStreetSpec.Lot Lot;
            public float Half;
            /// <summary>房子的 x、z 範圍（z1 是正面）、大門（玄關）的 x、屋簷高度。</summary>
            public float X0, X1, Z0, Z1, DoorX, Eave;
            public bool DoorRight;
            public bool Carport, CarportRight, HasCar;
            public float Cp0, Cp1;
            public int WallStyle;
            public float WallHeight;
            public bool AcUnit;
            public float AcX;
            /// <summary>正面的窗戶、陽台在牆面上的範圍（x、y = 地塊的 x、高度）。</summary>
            public readonly List<Rect> FrontWindows = new List<Rect>();
            /// <summary>院子裡已經有東西的地方（地塊的 x、z 和半徑）：灌木、庭木、盆栽、室外機。</summary>
            public readonly List<(Vector2 center, float radius)> Occupied = new List<(Vector2, float)>();
        }

        const float GatePost = 0.22f;
        const float GateHalf = 0.72f;

        internal static void House(HomeStreetHouses.LotDraw d, HouseLayout h, System.Random r)
        {
            GatePostDetails(d, h, r);
            Meters(d, h, r);
            AirConditioners(d, h, r);
            Plants(d, h, r);
            GardenLights(d, h, r);
            Bicycles(d, h, r);
            HoseReel(d, h, r);
        }

        // ---- 小工具 ----

        static float Range(System.Random r, float min, float max) => min + (float)r.NextDouble() * (max - min);

        static Vector2 Uv(HomeStreetColor color) => HomeStreetPalette.Uv((int)color);

        /// <summary>調色盤顏色的方塊（地塊座標的範圍）。</summary>
        static void Box(HomeStreetHouses.LotDraw d, HomeStreetColor color, float x0, float x1, float y0, float y1, float z0, float z1)
        {
            var center = new Vector3((x0 + x1) / 2f, (y0 + y1) / 2f, (z0 + z1) / 2f);
            d.C.Mesh(d.M.Props.Material, d.World(center)).AddBoxUv(d.F, center, new Vector3(x1 - x0, y1 - y0, z1 - z0), Uv(color));
        }

        static void Record(HomeStreetHouses.LotDraw d, string what, float x0, float x1, float y0, float y1, float z0, float z1)
        {
            var center = new Vector3((x0 + x1) / 2f, (y0 + y1) / 2f, (z0 + z1) / 2f);
            d.C.Record(what + "_" + Tag(d), HomeStreetCars.WorldBounds(d.F, center, new Vector3(x1 - x0, y1 - y0, z1 - z0)), solid: false);
        }

        /// <summary>登記用的名稱尾巴：地塊原點的世界座標（同一戶的東西名稱一樣，方便看）。</summary>
        static string Tag(HomeStreetHouses.LotDraw d)
        {
            Vector3 p = d.World(Vector3.zero);
            return $"{p.x:F0},{p.z:F0}";
        }

        /// <summary>牆面上 x 從 a 到 b、高度從 y0 到 y1 的地方有沒有窗戶（或陽台）。</summary>
        static bool HitsWindow(HouseLayout h, float a, float b, float y0, float y1)
        {
            foreach (Rect w in h.FrontWindows)
                if (b > w.xMin && a < w.xMax && y1 > w.yMin && y0 < w.yMax) return true;
            return false;
        }

        /// <summary>院子裡 (x, z) 半徑 radius 的地方是不是空的：不壓到灌木、庭木、盆栽、室外機、車位、大門的步道。</summary>
        static bool Free(HouseLayout h, float x, float z, float radius)
        {
            foreach ((Vector2 c, float r) in h.Occupied)
                if ((new Vector2(x, z) - c).sqrMagnitude < (r + radius) * (r + radius)) return false;
            if (h.Carport && x + radius > h.Cp0 - 0.1f && x - radius < h.Cp1 + 0.1f) return false;
            if (Mathf.Abs(x - h.DoorX) < 0.6f + radius) return false;
            if (Mathf.Abs(x) > h.Half - 0.2f - radius) return false;
            return true;
        }

        // ---- 門柱：名牌、投信口 ----

        static void GatePostDetails(HomeStreetHouses.LotDraw d, HouseLayout h, System.Random r)
        {
            float b = h.DoorX + GateHalf;
            HomeStreetColor plate = r.NextDouble() < 0.45 ? HomeStreetColor.NameStone : r.NextDouble() < 0.6 ? HomeStreetColor.NameWood : HomeStreetColor.NameSlate;
            bool vertical = r.NextDouble() < 0.35;
            if (vertical) Box(d, plate, b - 0.15f, b - 0.07f, 0.9f, 1.16f, -0.002f, 0.012f);
            else Box(d, plate, b - 0.2f, b - 0.02f, 1.0f, 1.12f, -0.002f, 0.012f);
            Record(d, "Nameplate", b - 0.2f, b - 0.02f, 0.9f, 1.16f, -0.002f, 0.012f);

            // 投信口：金屬面板和一條細縫（信箱本體在門柱裡面）
            HomeStreetColor mail = r.NextDouble() < 0.5 ? HomeStreetColor.MailboxSilver : r.NextDouble() < 0.5 ? HomeStreetColor.MailboxBrown : HomeStreetColor.MailboxBlack;
            Box(d, mail, b - 0.2f, b - 0.02f, 0.62f, 0.73f, -0.002f, 0.008f);
            Box(d, HomeStreetColor.MeterDark, b - 0.17f, b - 0.05f, 0.665f, 0.677f, 0.006f, 0.01f);
            Record(d, "MailSlot", b - 0.2f, b - 0.02f, 0.62f, 0.73f, -0.002f, 0.01f);

            // 有些人家另外在圍牆上掛一個信箱（圍牆夠高、門柱旁邊是牆的時候）
            bool wall = h.WallStyle == 0 || h.WallStyle == 1 || h.WallStyle == 4;
            float wx = h.DoorX - GateHalf - 0.3f;
            bool wallThere = wall && h.WallHeight >= 1.2f && !(h.Carport && wx + 0.2f > h.Cp0 && wx - 0.2f < h.Cp1) && Mathf.Abs(wx) < h.Half - 0.3f;
            if (wallThere && r.NextDouble() < 0.3)
            {
                Box(d, mail, wx - 0.16f, wx + 0.16f, 0.82f, 1.18f, 0f, 0.1f);
                Box(d, HomeStreetColor.MeterDark, wx - 0.11f, wx + 0.11f, 1.09f, 1.105f, 0.098f, 0.104f);
                Box(d, mail, wx - 0.17f, wx + 0.17f, 1.18f, 1.2f, -0.005f, 0.115f);
                Record(d, "Mailbox", wx - 0.17f, wx + 0.17f, 0.82f, 1.2f, 0f, 0.115f);
            }
        }

        // ---- 錶、桶裝瓦斯 ----

        static void Meters(HomeStreetHouses.LotDraw d, HouseLayout h, System.Random r)
        {
            float face = h.Z1;
            // 電錶：引込線那一側的牆角附近（避開窗戶），往上拉一根配線管到屋簷
            float corner = h.DoorRight ? h.X0 : h.X1;
            float inward = h.DoorRight ? 1f : -1f;
            float mx = float.NaN;
            foreach (float offset in new[] { 0.25f, 0.18f, 0.45f, 0.65f })
            {
                float x = corner + inward * offset;
                if (!HitsWindow(h, x - 0.1f, x + 0.1f, 1.55f, h.Eave - 0.3f)) { mx = x; break; }
            }
            if (!float.IsNaN(mx))
            {
                Box(d, HomeStreetColor.MeterWhite, mx - 0.085f, mx + 0.085f, 1.6f, 1.85f, face, face + 0.1f);
                Box(d, HomeStreetColor.MeterDark, mx - 0.05f, mx + 0.05f, 1.72f, 1.79f, face + 0.1f, face + 0.104f);
                Box(d, HomeStreetColor.PipeGray, mx + 0.03f, mx + 0.058f, 1.85f, h.Eave - 0.4f, face, face + 0.028f);
                Record(d, "ElectricMeter", mx - 0.085f, mx + 0.085f, 1.6f, h.Eave - 0.4f, face, face + 0.104f);
                h.FrontWindows.Add(Rect.MinMaxRect(mx - 0.12f, 1.55f, mx + 0.1f, h.Eave));
            }

            double roll = r.NextDouble();
            if (roll < 0.55)
            {
                // 都市瓦斯的錶：灰色的箱子，下面兩根管子接到地上
                foreach (float offset in new[] { 0.7f, 0.95f, 0.45f })
                {
                    float x = corner + inward * offset;
                    if (HitsWindow(h, x - 0.15f, x + 0.15f, 0f, 1.1f) || !FreeAlongWall(h, x, 0.2f)) continue;
                    Box(d, HomeStreetColor.MeterGray, x - 0.13f, x + 0.13f, 0.75f, 1.05f, face, face + 0.16f);
                    Box(d, HomeStreetColor.MeterDark, x - 0.06f, x + 0.06f, 0.92f, 0.98f, face + 0.16f, face + 0.164f);
                    foreach (float px in new[] { x - 0.07f, x + 0.07f })
                        Box(d, HomeStreetColor.PipeGray, px - 0.014f, px + 0.014f, 0.04f, 0.75f, face + 0.05f, face + 0.078f);
                    Record(d, "GasMeter", x - 0.13f, x + 0.13f, 0.04f, 1.05f, face, face + 0.164f);
                    h.FrontWindows.Add(Rect.MinMaxRect(x - 0.15f, 0f, x + 0.15f, 1.1f));
                    h.Occupied.Add((new Vector2(x, face + 0.1f), 0.2f));
                    break;
                }
            }
            else if (roll < 0.8)
            {
                // 桶裝瓦斯：兩支鋼瓶立在側面的牆邊（沒有車位的那一側，側院夠寬的時候）
                bool rightSide = !h.DoorRight;
                if (h.Carport && h.CarportRight == rightSide) rightSide = !rightSide;
                float wallX = rightSide ? h.X1 : h.X0;
                float yard = rightSide ? h.Half - h.X1 : h.X0 + h.Half;
                if (h.Carport && h.CarportRight == rightSide) yard = 0f;
                if (yard >= 0.62f)
                {
                    float out1 = rightSide ? 1f : -1f;
                    float cx = wallX + out1 * 0.24f;
                    Matrix4x4 f = d.F;
                    HomeStreetMeshBuilder mesh = d.C.Mesh(d.M.Props.Material, d.World(new Vector3(cx, 0f, h.Z1 - 0.6f)));
                    Box(d, HomeStreetColor.Concrete, cx - 0.24f, cx + 0.24f, 0f, 0.05f, h.Z1 - 1.05f, h.Z1 - 0.15f);
                    foreach (float z in new[] { h.Z1 - 0.38f, h.Z1 - 0.82f })
                    {
                        Vector3 b0 = d.World(new Vector3(cx, 0.05f, z));
                        int start = mesh.VertexCount;
                        mesh.AddCylinder(b0, d.World(new Vector3(cx, 1.08f, z)), 0.18f, 0.18f, 14);
                        mesh.AddCylinder(d.World(new Vector3(cx, 1.08f, z)), d.World(new Vector3(cx, 1.2f, z)), 0.18f, 0.09f, 14);
                        mesh.SetUvFrom(start, Uv(HomeStreetColor.PropaneGray));
                        start = mesh.VertexCount;
                        mesh.AddCylinder(d.World(new Vector3(cx, 1.15f, z)), d.World(new Vector3(cx, 1.32f, z)), 0.1f, 0.1f, 10);
                        mesh.SetUvFrom(start, Uv(HomeStreetColor.PropaneCap));
                    }
                    // 綁住鋼瓶的鏈條、牆上的調壓器和錶
                    Box(d, HomeStreetColor.MeterDark, cx - 0.2f, cx + 0.2f, 0.92f, 0.94f, h.Z1 - 1.02f, h.Z1 - 0.18f);
                    float wallFace = wallX + out1 * 0.005f;
                    Box(d, HomeStreetColor.MeterWhite, Mathf.Min(wallFace, wallFace + out1 * 0.14f), Mathf.Max(wallFace, wallFace + out1 * 0.14f), 1.35f, 1.6f, h.Z1 - 0.72f, h.Z1 - 0.48f);
                    Record(d, "Propane", cx - 0.24f, cx + 0.24f, 0f, 1.6f, h.Z1 - 1.05f, h.Z1 - 0.15f);
                }
            }
        }

        /// <summary>沿著正面的牆腳（z 在正面前 0.4 公尺內）x 附近有沒有別的東西。</summary>
        static bool FreeAlongWall(HouseLayout h, float x, float radius)
        {
            foreach ((Vector2 c, float r) in h.Occupied)
                if (Mathf.Abs(c.x - x) < r + radius && c.y < h.Z1 + 0.9f) return false;
            return Mathf.Abs(x - h.DoorX) > 0.75f + radius;
        }

        // ---- 冷氣 ----

        static void AirConditioners(HomeStreetHouses.LotDraw d, HouseLayout h, System.Random r)
        {
            float face = h.Z1;
            HomeStreetColor pipe = r.NextDouble() < 0.6 ? HomeStreetColor.PipeBeige : HomeStreetColor.PipeIvory;
            if (h.AcUnit)
            {
                // 地上的室外機：配管蓋從側面出來，沿著牆往上到室內機的高度，再轉進牆裡
                bool firstFloor = r.NextDouble() < 0.5;
                float top = firstFloor ? 2.3f : 2.3f + 2.85f;
                foreach (float sideSign in new[] { 1f, -1f })
                {
                    float x = h.AcX + sideSign * 0.5f;
                    if (HitsWindow(h, x - 0.06f, x + 0.06f, 0.3f, top + 0.1f)) continue;
                    if (x < h.X0 + 0.1f || x > h.X1 - 0.1f) continue;
                    float near = h.AcX + sideSign * 0.4f;
                    Box(d, pipe, Mathf.Min(near, x), Mathf.Max(near, x), 0.42f, 0.5f, face, face + 0.15f);
                    Box(d, pipe, x - 0.04f, x + 0.04f, 0.42f, top, face, face + 0.065f);
                    Box(d, pipe, x - 0.05f, x + 0.05f, top - 0.02f, top + 0.06f, face, face + 0.075f);
                    Record(d, "AcPipe", Mathf.Min(near, x) - 0.05f, Mathf.Max(near, x) + 0.05f, 0.42f, top + 0.06f, face, face + 0.15f);
                    h.FrontWindows.Add(Rect.MinMaxRect(x - 0.06f, 0.4f, x + 0.06f, top + 0.1f));
                    break;
                }
            }

            // 二樓外牆上掛著的室外機（鐵架撐著），配管蓋往上接到室內機
            if (r.NextDouble() < 0.35)
            {
                const float y0 = 3.42f, y1 = 3.97f;
                for (int attempt = 0; attempt < 8; attempt++)
                {
                    float x = Range(r, h.X0 + 0.6f, h.X1 - 0.6f);
                    if (HitsWindow(h, x - 0.5f, x + 0.6f, y0 - 0.2f, 5.1f)) continue;
                    d.Box(d.M.AcUnit, x - 0.39f, x + 0.39f, y0, y1, face, face + 0.28f);
                    d.Mesh(d.M.Dark, new Vector3(x, y0, face)).AddDisc(d.World(new Vector3(x + 0.11f, (y0 + y1) / 2f, face + 0.282f)), d.F.MultiplyVector(Vector3.forward), 0.19f, 14);
                    foreach (float bx in new[] { x - 0.3f, x + 0.3f })
                    {
                        d.Box(d.M.MetalDark, bx - 0.02f, bx + 0.02f, y0 - 0.06f, y0, face, face + 0.34f);
                        d.Box(d.M.MetalDark, bx - 0.015f, bx + 0.015f, y0 - 0.5f, y0 - 0.06f, face, face + 0.03f);
                    }
                    float px = x + 0.5f;
                    Box(d, pipe, x + 0.39f, px + 0.04f, (y0 + y1) / 2f - 0.04f, (y0 + y1) / 2f + 0.04f, face, face + 0.065f);
                    Box(d, pipe, px - 0.04f, px + 0.04f, (y0 + y1) / 2f - 0.04f, 5.0f, face, face + 0.065f);
                    d.C.Record("WallAc_" + Tag(d), HomeStreetCars.WorldBounds(d.F, new Vector3(x + 0.05f, (y0 - 0.5f + 5.0f) / 2f, face + 0.17f),
                        new Vector3(1.0f, 5.0f - y0 + 0.5f, 0.34f)), solid: false);
                    break;
                }
            }
        }

        // ---- 植物 ----

        static void Pot(HomeStreetHouses.LotDraw d, Vector3 at, float radius, float height, HomeStreetColor color, float leaf, System.Random r)
        {
            HomeStreetMeshBuilder mesh = d.C.Mesh(d.M.Props.Material, d.World(at));
            int start = mesh.VertexCount;
            mesh.AddCylinder(d.World(at), d.World(at + Vector3.up * height), radius * 0.78f, radius, 10);
            mesh.SetUvFrom(start, Uv(color));
            d.Mesh(d.M.Foliage, at).AddBlob(d.World(at + Vector3.up * (height + leaf * 0.55f)), new Vector3(leaf, leaf * 0.9f, leaf), 0.3f, r.Next(), 10, 6);
        }

        static HomeStreetColor PotColor(System.Random r)
        {
            double roll = r.NextDouble();
            return roll < 0.5 ? HomeStreetColor.Terracotta : roll < 0.8 ? HomeStreetColor.PotDark : HomeStreetColor.PotWhite;
        }

        static void Plants(HomeStreetHouses.LotDraw d, HouseLayout h, System.Random r)
        {
            bool tallWall = (h.WallStyle == 0 || h.WallStyle == 1 || h.WallStyle == 4) && h.WallHeight >= 1.2f;
            // 圍牆上的小盆栽（走在路上眼睛的高度看得到）
            if (tallWall && r.NextDouble() < 0.35)
            {
                int count = 1 + r.Next(3);
                float side = r.NextDouble() < 0.5 ? -1f : 1f;
                for (int i = 0; i < count; i++)
                {
                    float x = h.DoorX + side * (GateHalf + 0.25f + i * 0.32f);
                    if (Mathf.Abs(x) > h.Half - 0.25f) break;
                    if (h.Carport && x + 0.12f > h.Cp0 && x - 0.12f < h.Cp1) break;
                    float radius = Range(r, 0.06f, 0.085f);
                    Pot(d, new Vector3(x, h.WallHeight + 0.05f, -0.065f), radius, Range(r, 0.1f, 0.15f), PotColor(r), Range(r, 0.08f, 0.13f), r);
                    Record(d, "WallPot", x - 0.15f, x + 0.15f, h.WallHeight + 0.05f, h.WallHeight + 0.45f, -0.2f, 0.07f);
                }
            }

            // 大門裡面、步道兩旁的盆栽（從門的格柵看得到）
            if (r.NextDouble() < 0.45)
            {
                int count = 1 + r.Next(2);
                for (int i = 0; i < count; i++)
                {
                    float side = i == 0 ? (r.NextDouble() < 0.5 ? -1f : 1f) : -1f;
                    float x = h.DoorX + side * 0.66f;
                    float z = -0.5f - i * 0.05f;
                    if (h.Occupied.Exists(o => (o.center - new Vector2(x, z)).sqrMagnitude < (o.radius + 0.2f) * (o.radius + 0.2f))) continue;
                    float radius = Range(r, 0.13f, 0.18f);
                    Pot(d, new Vector3(x, 0f, z), radius, Range(r, 0.25f, 0.36f), PotColor(r), Range(r, 0.2f, 0.32f), r);
                    h.Occupied.Add((new Vector2(x, z), radius + 0.05f));
                    Record(d, "GatePot", x - 0.35f, x + 0.35f, 0f, 1.0f, z - 0.35f, z + 0.35f);
                }
            }

            // 矮牆加格柵的人家：牆後面一長條花台
            if (h.WallStyle == 2 && r.NextDouble() < 0.6)
            {
                float side = r.NextDouble() < 0.5 ? -1f : 1f;
                float a = h.DoorX + side * (GateHalf + 0.2f);
                float b = a + side * Range(r, 1.2f, 2.2f);
                float lo = Mathf.Max(Mathf.Min(a, b), -h.Half + 0.3f), hi = Mathf.Min(Mathf.Max(a, b), h.Half - 0.3f);
                if (h.Carport)
                {
                    if (lo < h.Cp1 + 0.1f && hi > h.Cp0 - 0.1f)
                    {
                        if (side > 0f) hi = Mathf.Min(hi, h.Cp0 - 0.1f);
                        else lo = Mathf.Max(lo, h.Cp1 + 0.1f);
                    }
                }
                if (hi - lo > 0.6f)
                {
                    Box(d, HomeStreetColor.Terracotta, lo, hi, 0f, 0.32f, -0.5f, -0.18f);
                    for (float x = lo + 0.18f; x < hi - 0.1f; x += 0.32f)
                        d.Mesh(d.M.Foliage, new Vector3(x, 0.32f, -0.34f)).AddBlob(d.World(new Vector3(x, 0.45f, -0.34f)),
                            new Vector3(0.2f, 0.17f, 0.16f), 0.3f, r.Next(), 10, 6);
                    for (float x = lo; x < hi; x += 0.5f) h.Occupied.Add((new Vector2(Mathf.Min(x + 0.25f, hi), -0.34f), 0.3f));
                    Record(d, "Planter", lo, hi, 0f, 0.65f, -0.5f, -0.18f);
                }
            }
        }

        // ---- 太陽能庭園燈 ----

        static void GardenLights(HomeStreetHouses.LotDraw d, HouseLayout h, System.Random r)
        {
            if (r.NextDouble() >= 0.3) return;
            float side = r.NextDouble() < 0.5 ? -1f : 1f;
            float x = h.DoorX + side * 0.66f;
            for (float z = -0.75f; z > h.Z1 + 1.1f; z -= 0.6f)
            {
                if (h.Occupied.Exists(o => (o.center - new Vector2(x, z)).sqrMagnitude < (o.radius + 0.05f) * (o.radius + 0.05f))) continue;
                Box(d, HomeStreetColor.PotDark, x - 0.012f, x + 0.012f, 0f, 0.26f, z - 0.012f, z + 0.012f);
                Box(d, HomeStreetColor.PotDark, x - 0.04f, x + 0.04f, 0.33f, 0.345f, z - 0.04f, z + 0.04f);
                d.Box(d.M.GardenLight, x - 0.03f, x + 0.03f, 0.26f, 0.33f, z - 0.03f, z + 0.03f);
                Record(d, "GardenLight", x - 0.04f, x + 0.04f, 0f, 0.345f, z - 0.04f, z + 0.04f);
            }
        }

        // ---- 腳踏車 ----

        static void Bicycles(HomeStreetHouses.LotDraw d, HouseLayout h, System.Random r)
        {
            if (r.NextDouble() >= 0.5) return;
            Material frame = d.M.BikeFrames[r.Next(d.M.BikeFrames.Length)];
            // 1. 車位空著：停在車位前半段（車頭朝路）
            if (h.Carport && !h.HasCar)
            {
                float cx = (h.Cp0 + h.Cp1) / 2f;
                int count = r.NextDouble() < 0.35 ? 2 : 1;
                for (int i = 0; i < count; i++)
                {
                    float x = cx + (i == 0 ? 0.5f : -0.2f);
                    PlaceBicycle(d, new Vector3(x, 0.015f, -1.55f - i * 0.15f), i == 0 ? 0f : 4f, i == 0 ? frame : d.M.BikeFrames[r.Next(d.M.BikeFrames.Length)]);
                }
                return;
            }
            // 2. 矮牆加格柵（看得到裡面）：靠著牆內側，和牆平行
            if (h.WallStyle == 2)
            {
                foreach (float side in new[] { 1f, -1f })
                {
                    float x = h.DoorX + side * 1.65f;
                    if (!Free(h, x, -0.5f, 0.9f)) continue;
                    PlaceBicycle(d, new Vector3(x, 0f, -0.48f), side > 0f ? 90f : -90f, frame);
                    h.Occupied.Add((new Vector2(x, -0.5f), 0.9f));
                    return;
                }
            }
            // 3. 大門裡面、步道旁邊（從門的格柵看得到；玄關前的台階要在車尾後面）
            float gx = h.DoorX + (r.NextDouble() < 0.5 ? -0.32f : 0.32f);
            if (h.Z1 + 1.0f < -2.25f && !h.Occupied.Exists(o => Mathf.Abs(o.center.x - gx) < o.radius + 0.3f && o.center.y > -2.3f))
                PlaceBicycle(d, new Vector3(gx, 0.02f, -1.28f), 0f, frame);
        }

        /// <summary>一台腳踏車：地塊座標的位置（兩輪中間的地面）和車頭的方向（0 = 朝路）。</summary>
        static void PlaceBicycle(HomeStreetHouses.LotDraw d, Vector3 local, float yaw, Material frame)
        {
            float worldYaw = d.F.rotation.eulerAngles.y + yaw;
            Vector3 world = d.World(local);
            HomeStreetProps.Bicycle(d.C, world, worldYaw, frame);
            Matrix4x4 f = Matrix4x4.TRS(world, Quaternion.Euler(0f, worldYaw, 0f), Vector3.one);
            d.C.Record("Bicycle_" + Tag(d), HomeStreetCars.WorldBounds(f, new Vector3(0f, 0.55f, 0.04f), new Vector3(0.62f, 1.1f, 1.9f)), solid: false);
        }

        // ---- 水管捲盤 ----

        static void HoseReel(HomeStreetHouses.LotDraw d, HouseLayout h, System.Random r)
        {
            if (r.NextDouble() >= 0.2) return;
            float x = h.DoorRight ? h.X0 + 0.45f : h.X1 - 0.45f;
            float z = h.Z1 + 0.25f;
            if (!FreeAlongWall(h, x, 0.25f)) return;
            HomeStreetMeshBuilder mesh = d.C.Mesh(d.M.Props.Material, d.World(new Vector3(x, 0f, z)));
            int start = mesh.VertexCount;
            Vector3 axis = d.F.MultiplyVector(Vector3.right);
            Vector3 c = d.World(new Vector3(x, 0.22f, z));
            mesh.AddCylinder(c - axis * 0.07f, c + axis * 0.07f, 0.11f, 0.11f, 12, true, true);
            mesh.SetUvFrom(start, Uv(HomeStreetColor.HoseGreen));
            start = mesh.VertexCount;
            mesh.AddCylinder(c - axis * 0.085f, c - axis * 0.07f, 0.17f, 0.17f, 14, true, true);
            mesh.AddCylinder(c + axis * 0.07f, c + axis * 0.085f, 0.17f, 0.17f, 14, true, true);
            mesh.SetUvFrom(start, Uv(HomeStreetColor.PlasticWhite));
            Box(d, HomeStreetColor.PlasticWhite, x - 0.12f, x + 0.12f, 0f, 0.05f, z - 0.12f, z + 0.12f);
            h.Occupied.Add((new Vector2(x, z), 0.25f));
            Record(d, "HoseReel", x - 0.17f, x + 0.17f, 0f, 0.4f, z - 0.17f, z + 0.17f);
        }
    }
}
