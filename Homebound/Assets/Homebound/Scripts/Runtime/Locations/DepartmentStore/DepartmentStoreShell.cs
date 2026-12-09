using UnityEngine;
using S = Homebound.Runtime.Locations.DepartmentStoreSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 百貨的禮品樓層的外殼：地板（三個區和走道各用不同的材質，交界是細的金屬條）、四面牆（南牆中間是電扶梯口、北牆中間是隔壁店的入口）、
    /// 天花板（禮品區中間挑高的方格和間接照明、書店角的木格柵、甜點櫃上方降下來的天花板、主走道的兩條光帶、崁燈）、
    /// 西牆的裝飾牆和矮台、扶手椅上方的抽象畫、隔壁店（關著的玻璃門、裡面暗暗的、看得到掛著的衣服）。
    /// 外觀合併進網格；牆、地板、隔壁店的門有不可見的碰撞體（Solids 群組）。
    /// </summary>
    public static class DepartmentStoreShell
    {
        const float H = S.CeilingHeight;
        const float HW = S.HalfWidth;
        const float D = S.Depth;
        const float T = S.WallThickness;

        public static void Build(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, Transform solids, System.Random random)
        {
            BuildFloors(parts, m, solids);
            BuildWalls(parts, m, solids);
            BuildCeilings(parts, lathe, m);
            BuildNiche(parts, lathe, m, solids);
            BuildNextShop(parts, m, solids, random);
            // 扶手椅上方的抽象畫（東牆）
            var picture = new Vector3(HW, 1.62f, (S.PlayerArmchairZ + S.HeroineArmchairZ) / 2f);
            parts.Box(m.PictureFrame, picture + Vector3.left * 0.015f, new Vector3(0.03f, 0.66f, 0.96f));
            parts.Quad(m.Picture, picture + Vector3.left * 0.0305f, Vector3.left, new Vector2(0.90f, 0.60f), new Rect(0f, 0f, 1f, 1f));
        }

        // ---- 地板 ----

        static void BuildFloors(ApartmentParts parts, DepartmentStoreMaterials m, Transform solids)
        {
            float a = S.MainAisleHalfWidth;
            // 主走道（淺灰的石材）一路到隔壁店的入口；禮品區（米色的大地磚）；甜點櫃（奶油色的小磁磚）；橫向走道（石材）；書店角（橡木）
            Slab(parts, m.AisleFloor, -a, a, 0f, D + S.NextShopRecess);
            Slab(parts, m.GiftFloor, -HW, -a, 0f, D);
            Slab(parts, m.SweetsFloor, a, HW, 0f, S.CrossAisleSouthZ);
            Slab(parts, m.AisleFloor, a, HW, S.CrossAisleSouthZ, S.CrossAisleNorthZ);
            Slab(parts, m.BookFloor, a, HW, S.CrossAisleNorthZ, D);
            // 區和區的交界：細的金屬條（寬 1.2 公分，和地板齊平）
            Strip(parts, m, -a, 0f, D);
            StripX(parts, m, a, 0f, S.CrossAisleSouthZ);
            StripX(parts, m, a, S.CrossAisleNorthZ, D);
            StripZ(parts, m, S.CrossAisleSouthZ, a, S.SweetsBlock.XMin);
            StripZ(parts, m, S.CrossAisleNorthZ, a, HW);
            ApartmentParts.Solid(solids, "地板", new Vector3(0f, -0.05f, D / 2f), new Vector3(S.Width, 0.1f, D));
        }

        static void Slab(ApartmentParts parts, Material material, float x0, float x1, float z0, float z1)
        {
            parts.Box(material, new Vector3((x0 + x1) / 2f, -0.05f, (z0 + z1) / 2f), new Vector3(x1 - x0, 0.1f, z1 - z0));
        }

        static void Strip(ApartmentParts parts, DepartmentStoreMaterials m, float x, float z0, float z1) => StripX(parts, m, x, z0, z1);

        static void StripX(ApartmentParts parts, DepartmentStoreMaterials m, float x, float z0, float z1)
        {
            parts.Box(m.FloorStrip, new Vector3(x, 0.0005f, (z0 + z1) / 2f), new Vector3(0.012f, 0.001f, z1 - z0));
        }

        static void StripZ(ApartmentParts parts, DepartmentStoreMaterials m, float z, float x0, float x1)
        {
            parts.Box(m.FloorStrip, new Vector3((x0 + x1) / 2f, 0.0005f, z), new Vector3(x1 - x0, 0.001f, 0.012f));
        }

        // ---- 牆 ----

        static void BuildWalls(ApartmentParts parts, DepartmentStoreMaterials m, Transform solids)
        {
            float e = S.EscalatorOpeningHalfWidth;
            float n = S.NextShopHalfWidth;
            // 南牆：電扶梯口的兩側、開口上面的樑
            WallBox(parts, m.Wall, solids, -HW - T, -e, -T, 0f, 0f, H);
            WallBox(parts, m.Wall, solids, e, HW + T, -T, 0f, 0f, H);
            WallBox(parts, m.Wall, solids, -e, e, -T, 0f, S.EscalatorOpeningHeight, H);
            // 北牆：隔壁店入口的兩側、入口上面
            WallBox(parts, m.Wall, solids, -HW - T, -n, D, D + T, 0f, H);
            WallBox(parts, m.Wall, solids, n, HW + T, D, D + T, 0f, H);
            WallBox(parts, m.Wall, solids, -n, n, D, D + T, S.NextShopHeight, H);
            // 東、西牆
            WallBox(parts, m.Wall, solids, -HW - T, -HW, 0f, D, 0f, H);
            WallBox(parts, m.Wall, solids, HW, HW + T, 0f, D, 0f, H);

            // 踢腳板（深灰，高 8 公分）：架子後面看不到也照樣做（很便宜）
            const float bb = 0.08f, bt = 0.012f;
            parts.Box(m.Baseboard, new Vector3((-HW - e) / 2f, bb / 2f, bt / 2f), new Vector3(HW - e, bb, bt));
            parts.Box(m.Baseboard, new Vector3((HW + e) / 2f, bb / 2f, bt / 2f), new Vector3(HW - e, bb, bt));
            parts.Box(m.Baseboard, new Vector3((-HW - n) / 2f, bb / 2f, D - bt / 2f), new Vector3(HW - n, bb, bt));
            parts.Box(m.Baseboard, new Vector3((HW + n) / 2f, bb / 2f, D - bt / 2f), new Vector3(HW - n, bb, bt));
            parts.Box(m.Baseboard, new Vector3(-HW + bt / 2f, bb / 2f, D / 2f), new Vector3(bt, bb, D));
            parts.Box(m.Baseboard, new Vector3(HW - bt / 2f, bb / 2f, D / 2f), new Vector3(bt, bb, D));

            // 電扶梯口的框（不鏽鋼的收邊）
            const float f = 0.06f;
            parts.Box(m.Stainless, new Vector3(-e + f / 2f, S.EscalatorOpeningHeight / 2f, -T / 2f), new Vector3(f, S.EscalatorOpeningHeight, T + 0.02f));
            parts.Box(m.Stainless, new Vector3(e - f / 2f, S.EscalatorOpeningHeight / 2f, -T / 2f), new Vector3(f, S.EscalatorOpeningHeight, T + 0.02f));
            parts.Box(m.Stainless, new Vector3(0f, S.EscalatorOpeningHeight - f / 2f, -T / 2f), new Vector3(2f * e, f, T + 0.02f));
        }

        /// <summary>一塊牆：外觀（合併）和碰撞體（名字「牆」）。</summary>
        static void WallBox(ApartmentParts parts, Material material, Transform solids, float x0, float x1, float z0, float z1, float y0, float y1)
        {
            if (x1 - x0 < 1e-3f || z1 - z0 < 1e-3f || y1 - y0 < 1e-3f) return;
            var center = new Vector3((x0 + x1) / 2f, (y0 + y1) / 2f, (z0 + z1) / 2f);
            var size = new Vector3(x1 - x0, y1 - y0, z1 - z0);
            parts.Box(material, center, size);
            ApartmentParts.Solid(solids, "牆", center, size);
        }

        // ---- 天花板 ----

        /// <summary>禮品區中間挑高的方格（凹進去的範圍）。</summary>
        public static readonly Rect GiftCoffer = Rect.MinMaxRect(-9.0f, 1.4f, -2.0f, 12.4f);
        /// <summary>甜點櫃上方降下來的天花板。</summary>
        public static readonly Rect SweetsBulkhead = Rect.MinMaxRect(1.55f, 0f, S.SweetsPartition.XMin, S.CrossAisleSouthZ);
        /// <summary>書店角的木格柵。</summary>
        public static readonly Rect BookSlats = Rect.MinMaxRect(1.55f, S.CrossAisleNorthZ, HW, D);

        static void BuildCeilings(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m)
        {
            const float th = 0.1f;
            // 主要的天花板（3.2 公尺），挖掉禮品區的方格、書店角（換成深色）
            Rect c = GiftCoffer;
            CeilingPanel(parts, m.Ceiling, -HW, S.MainAisleHalfWidth + 0.30f, 0f, c.yMin, H);
            CeilingPanel(parts, m.Ceiling, -HW, S.MainAisleHalfWidth + 0.30f, c.yMax, D, H);
            CeilingPanel(parts, m.Ceiling, -HW, c.xMin, c.yMin, c.yMax, H);
            CeilingPanel(parts, m.Ceiling, c.xMax, S.MainAisleHalfWidth + 0.30f, c.yMin, c.yMax, H);
            CeilingPanel(parts, m.Ceiling, S.MainAisleHalfWidth + 0.30f, HW, 0f, BookSlats.yMin, H);
            CeilingPanel(parts, m.CeilingDark, BookSlats.xMin, HW, BookSlats.yMin, D, H);
            CeilingPanel(parts, m.Ceiling, S.MainAisleHalfWidth + 0.30f, BookSlats.xMin, BookSlats.yMin, D, H);

            // 禮品區挑高的方格：上面的天花板（3.45）、四周的側面、側面上緣的間接照明（發光的燈條）
            float top = S.GiftCofferHeight;
            parts.Box(m.Ceiling, new Vector3(c.center.x, top + th / 2f, c.center.y), new Vector3(c.width, th, c.height));
            parts.Box(m.Ceiling, new Vector3(c.xMin, (H + top) / 2f, c.center.y), new Vector3(0.02f, top - H, c.height));
            parts.Box(m.Ceiling, new Vector3(c.xMax, (H + top) / 2f, c.center.y), new Vector3(0.02f, top - H, c.height));
            parts.Box(m.Ceiling, new Vector3(c.center.x, (H + top) / 2f, c.yMin), new Vector3(c.width, top - H, 0.02f));
            parts.Box(m.Ceiling, new Vector3(c.center.x, (H + top) / 2f, c.yMax), new Vector3(c.width, top - H, 0.02f));
            const float cove = 0.035f;
            parts.Box(m.Cove, new Vector3(c.xMin + 0.02f, top - cove, c.center.y), new Vector3(0.02f, cove, c.height - 0.06f));
            parts.Box(m.Cove, new Vector3(c.xMax - 0.02f, top - cove, c.center.y), new Vector3(0.02f, cove, c.height - 0.06f));
            parts.Box(m.Cove, new Vector3(c.center.x, top - cove, c.yMin + 0.02f), new Vector3(c.width - 0.06f, cove, 0.02f));
            parts.Box(m.Cove, new Vector3(c.center.x, top - cove, c.yMax - 0.02f), new Vector3(c.width - 0.06f, cove, 0.02f));
            // 方格裡的崁燈（2 × 6）和三條軌道燈（黑色的軌道，每條六顆往斜下照的投射燈：照中島和主題展示桌，只是外觀，光是即時燈和環境光）
            for (int i = 0; i < 2; i++)
                for (int j = 0; j < 6; j++)
                    Downlight(parts, m, new Vector3(Mathf.Lerp(c.xMin + 1.0f, c.xMax - 1.0f, i), top, Mathf.Lerp(c.yMin + 0.9f, c.yMax - 0.9f, j / 5f)));
            foreach (float x in new[] { -7.6f, -5.5f, -3.4f })
            {
                parts.Box(m.Black, new Vector3(x, top - 0.02f, c.center.y), new Vector3(0.035f, 0.035f, c.height - 1.0f));
                for (int j = 0; j < 6; j++)
                {
                    float z = Mathf.Lerp(c.yMin + 1.0f, c.yMax - 1.0f, j / 5f);
                    Vector3 mount = new Vector3(x, top - 0.04f, z);
                    Vector3 aim = new Vector3(x + (j % 2 == 0 ? 0.6f : -0.6f), 0.9f, z + 0.4f) - mount;
                    Vector3 head = mount + Vector3.down * 0.06f;
                    parts.Rod(m.Black, mount, head, 0.008f, 6);
                    Vector3 dir = aim.normalized;
                    parts.Rod(m.Black, head - dir * 0.05f, head + dir * 0.08f, 0.032f, 12);
                    parts.Disc(m.Downlight, head + dir * 0.081f, dir, 0.024f, 0.003f, 12);
                }
            }
            // 方格外面、靠牆的陳列架上方的崁燈（照架子）
            for (float z = 1.1f; z < 15.0f; z += 1.6f) Downlight(parts, m, new Vector3(-9.35f, H, z));
            for (float x = -8.6f; x < -2.5f; x += 1.6f) Downlight(parts, m, new Vector3(x, H, 0.85f));
            for (float x = -6.4f; x < -2.3f; x += 1.1f) Downlight(parts, m, new Vector3(x, H, 13.75f));

            // 主走道：兩條長長的光帶（嵌在天花板裡）
            foreach (float x in new[] { -0.55f, 0.55f })
            {
                parts.Box(m.Ceiling, new Vector3(x, H - 0.004f, D / 2f), new Vector3(0.16f, 0.008f, D - 1.0f));
                parts.Box(m.LightLine, new Vector3(x, H - 0.009f, D / 2f), new Vector3(0.09f, 0.004f, D - 1.1f));
            }

            // 甜點櫃上方降下來的天花板（2.75）和它的側面；三盞小吊燈在展示櫃前緣的正上方
            Rect b = SweetsBulkhead;
            float low = S.SweetsBulkheadHeight;
            parts.Box(m.Bulkhead, new Vector3(b.center.x, (low + H) / 2f, b.center.y), new Vector3(b.width, H - low, b.height));
            // 降下來的天花板面向主走道的那一面：一條細細的發光線（像店的招牌位置，但沒有任何字）
            parts.Box(m.SignPanel, new Vector3(b.xMin - 0.004f, low + 0.18f, b.center.y), new Vector3(0.008f, 0.05f, b.height - 0.6f));
            for (int i = 0; i < 3; i++)
            {
                var p = new Vector3(S.ShowcaseFrontX + 0.20f, low, Mathf.Lerp(S.Showcase.ZMin + 0.6f, S.Showcase.ZMax - 0.6f, i / 2f));
                Pendant(parts, lathe, m, p, 2.12f);
            }
            Downlight(parts, m, new Vector3(1.95f, low, 1.0f));
            Downlight(parts, m, new Vector3(1.95f, low, 5.6f));

            // 書店角：深色的天花板下面一片木格柵（2.95，寬 4 公分、高 8 公分、每 12 公分一支，南北向），格柵之間是暖色的崁燈
            Rect s = BookSlats;
            float slatY = S.BookSlatCeilingHeight;
            for (float x = s.xMin + 0.06f; x < s.xMax - 0.04f; x += 0.12f)
                parts.Box(m.WoodSlat, new Vector3(x, slatY + 0.04f, s.center.y), new Vector3(0.04f, 0.08f, s.height));
            // 格柵的邊框（木頭的封邊）
            parts.Box(m.WoodSlat, new Vector3(s.center.x, (slatY + H) / 2f, s.yMin), new Vector3(s.width, H - slatY, 0.04f));
            parts.Box(m.WoodSlat, new Vector3(s.xMin, (slatY + H) / 2f, s.center.y), new Vector3(0.04f, H - slatY, s.height));
            for (float x = s.xMin + 0.90f; x < s.xMax - 0.3f; x += 1.44f)
                for (float z = s.yMin + 0.8f; z < s.yMax - 0.3f; z += 1.5f)
                    WarmDownlight(parts, m, new Vector3(x + 0.06f, slatY + 0.02f, z));

            // 天花板的空調出風口（四方吹，白色的框、深色的格子）：主走道兩側各兩個
            foreach (Vector3 ac in new[] { new Vector3(-1.6f, H, 4.0f), new Vector3(-1.6f, H, 11.6f), new Vector3(1.2f, H, 7.0f) })
            {
                parts.Box(m.Ceiling, ac + Vector3.down * 0.012f, new Vector3(0.66f, 0.024f, 0.66f));
                parts.Box(m.Baseboard, ac + Vector3.down * 0.025f, new Vector3(0.40f, 0.002f, 0.40f));
            }
        }

        static void CeilingPanel(ApartmentParts parts, Material material, float x0, float x1, float z0, float z1, float y)
        {
            if (x1 - x0 < 1e-3f || z1 - z0 < 1e-3f) return;
            parts.Box(material, new Vector3((x0 + x1) / 2f, y + 0.05f, (z0 + z1) / 2f), new Vector3(x1 - x0, 0.1f, z1 - z0));
        }

        /// <summary>一盞崁燈（白色的框、發光的燈面）：p 是天花板面上的點。</summary>
        public static void Downlight(ApartmentParts parts, DepartmentStoreMaterials m, Vector3 p)
        {
            parts.Disc(m.Ceiling, new Vector3(p.x, p.y - 0.003f, p.z), Vector3.up, 0.065f, 0.006f, 18);
            parts.Disc(m.Downlight, new Vector3(p.x, p.y - 0.007f, p.z), Vector3.up, 0.048f, 0.006f, 18);
        }

        /// <summary>書店角的暖色崁燈（深色的框、暖色的燈面）。</summary>
        static void WarmDownlight(ApartmentParts parts, DepartmentStoreMaterials m, Vector3 p)
        {
            parts.Disc(m.Black, new Vector3(p.x, p.y - 0.003f, p.z), Vector3.up, 0.055f, 0.006f, 16);
            parts.Disc(m.ShelfGlow, new Vector3(p.x, p.y - 0.007f, p.z), Vector3.up, 0.040f, 0.006f, 16);
        }

        /// <summary>甜點櫃上方的小吊燈：p 是天花板上的吊點，bottom 是燈罩下緣的高度。淺粉色的琺瑯燈罩、裡面發光。</summary>
        static void Pendant(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, Vector3 p, float bottom)
        {
            var b = new Vector3(p.x, bottom, p.z);
            parts.Disc(m.Brass, p + Vector3.down * 0.008f, Vector3.up, 0.04f, 0.016f, 14);
            parts.Rod(m.Black, p, b + Vector3.up * 0.17f, 0.003f, 6);
            lathe.Add(m.PendantShade, b, new[]
            {
                new Vector2(0.120f, 0f), new Vector2(0.115f, 0.02f), new Vector2(0.075f, 0.10f), new Vector2(0.030f, 0.15f), new Vector2(0.020f, 0.17f),
            }, 22, inside: true);
            parts.Disc(m.PendantGlow, b + Vector3.up * 0.045f, Vector3.up, 0.092f, 0.005f, 18);
        }

        // ---- 西牆的裝飾牆 ----

        static void BuildNiche(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, Transform solids)
        {
            float z0 = S.GiftNicheZMin, z1 = S.GiftNicheZMax;
            // 發光的抽象色塊（燈箱，寬 1.1、高 1.9）和木框
            var panel = new Vector3(-HW, 1.40f, (z0 + z1) / 2f);
            parts.Box(m.LightWood, panel + Vector3.right * 0.02f, new Vector3(0.04f, 2.02f, 1.22f));
            parts.Quad(m.GraphicWall, panel + Vector3.right * 0.041f, Vector3.right, new Vector2(1.10f, 1.90f), new Rect(0f, 0f, 1f, 1f));
            // 矮台（淺色的木頭、白色的檯面）和三件陶器的擺設（抽象的形狀）
            S.Footprint f = S.GiftNichePlinth;
            parts.Box(m.LightWood, new Vector3(f.CenterX, (f.Height - 0.02f) / 2f, f.CenterZ), new Vector3(f.SizeX, f.Height - 0.02f, f.SizeZ));
            parts.Box(m.WhiteTop, new Vector3(f.CenterX, f.Height - 0.01f, f.CenterZ), new Vector3(f.SizeX + 0.01f, 0.02f, f.SizeZ + 0.01f));
            ApartmentParts.Solid(solids, f.Name, f.Center, f.Size);
            int[] colors = { DepartmentStoreGoods.Cream, DepartmentStoreGoods.Sage, DepartmentStoreGoods.Terracotta };
            float[] heights = { 0.42f, 0.30f, 0.22f };
            for (int i = 0; i < 3; i++)
            {
                var p = new Vector3(f.CenterX, f.Height, f.ZMin + 0.18f + i * 0.27f);
                float h = heights[i];
                lathe.Add(m.PaletteGloss, p, new[]
                {
                    new Vector2(0.001f, 0f), new Vector2(0.055f, 0.004f), new Vector2(0.085f, h * 0.35f), new Vector2(0.070f, h * 0.70f), new Vector2(0.032f, h * 0.92f), new Vector2(0.036f, h),
                }, 20, inside: false, capTop: true, flatUv: DepartmentStoreTextures.PaletteUv(colors[i]));
            }
        }

        // ---- 隔壁店（北牆的入口，關著） ----

        static void BuildNextShop(ApartmentParts parts, DepartmentStoreMaterials m, Transform solids, System.Random random)
        {
            float n = S.NextShopHalfWidth, top = S.NextShopHeight, rec = S.NextShopRecess;
            float doorZ = D + rec - 0.05f;
            // 凹進去的入口：兩側的牆、上面的天花板（黑色的金屬框）
            parts.Box(m.Black, new Vector3(-n - 0.04f, top / 2f, D + rec / 2f), new Vector3(0.08f, top, rec + 0.02f));
            parts.Box(m.Black, new Vector3(n + 0.04f, top / 2f, D + rec / 2f), new Vector3(0.08f, top, rec + 0.02f));
            parts.Box(m.Black, new Vector3(0f, top + 0.04f, D + rec / 2f), new Vector3(2f * n + 0.16f, 0.08f, rec + 0.02f));
            // 關著的兩扇玻璃拉門：細的黑框、中間一支把手
            const float frame = 0.04f;
            foreach (float s in new[] { -1f, 1f })
            {
                float x0 = s < 0f ? -n : 0.01f, x1 = s < 0f ? -0.01f : n;
                float cx = (x0 + x1) / 2f, w = x1 - x0;
                parts.Box(m.Black, new Vector3(x0 + frame / 2f, top / 2f, doorZ), new Vector3(frame, top, 0.04f));
                parts.Box(m.Black, new Vector3(x1 - frame / 2f, top / 2f, doorZ), new Vector3(frame, top, 0.04f));
                parts.Box(m.Black, new Vector3(cx, frame / 2f + 0.06f, doorZ), new Vector3(w, frame + 0.12f, 0.04f));
                parts.Box(m.Black, new Vector3(cx, top - frame / 2f, doorZ), new Vector3(w, frame, 0.04f));
                parts.Box(m.DoorGlass, new Vector3(cx, top / 2f + 0.06f, doorZ), new Vector3(w - 2f * frame, top - 0.16f, 0.01f));
                parts.Rod(m.Stainless, new Vector3(s * 0.08f, 0.85f, doorZ - 0.035f), new Vector3(s * 0.08f, 1.25f, doorZ - 0.035f), 0.012f, 10);
            }
            ApartmentParts.Solid(solids, "隔壁店的門", new Vector3(0f, top / 2f, D + rec / 2f), new Vector3(2f * n, top, rec));
            // 招牌的位置：空白的燈箱（沒有字）
            parts.Box(m.Black, new Vector3(0f, 2.93f, D - 0.03f), new Vector3(2f * n + 0.20f, 0.34f, 0.06f));
            parts.Box(m.SignPanel, new Vector3(0f, 2.93f, D - 0.061f), new Vector3(2f * n + 0.08f, 0.24f, 0.004f));

            // 店裡（打烊了，只剩一點點燈）：地板、三面牆、天花板，兩座掛著衣服的架子、一張放摺好的衣服的矮桌
            float room0 = D + rec, room1 = room0 + S.NextShopRoomDepth, hw = S.NextShopRoomHalfWidth;
            parts.Box(m.BookFloor, new Vector3(0f, -0.05f, (room0 + room1) / 2f), new Vector3(2f * hw, 0.1f, room1 - room0));
            parts.Box(m.NextShopDark, new Vector3(0f, 1.6f, room1 + 0.05f), new Vector3(2f * hw, 3.2f, 0.1f));
            parts.Box(m.NextShopDark, new Vector3(-hw - 0.05f, 1.6f, (room0 + room1) / 2f), new Vector3(0.1f, 3.2f, room1 - room0));
            parts.Box(m.NextShopDark, new Vector3(hw + 0.05f, 1.6f, (room0 + room1) / 2f), new Vector3(0.1f, 3.2f, room1 - room0));
            parts.Box(m.NextShopDark, new Vector3(0f, 3.05f, (room0 + room1) / 2f), new Vector3(2f * hw, 0.1f, room1 - room0));
            parts.Box(m.NextShopGlow, new Vector3(0f, 2.99f, room1 - 1.2f), new Vector3(2.4f, 0.01f, 0.3f));
            foreach (float x in new[] { -1.6f, 1.6f })
            {
                float rz = room0 + 1.9f;
                parts.Rod(m.Brass, new Vector3(x - 0.6f, 1.55f, rz), new Vector3(x + 0.6f, 1.55f, rz), 0.012f, 8);
                foreach (float e in new[] { -0.6f, 0.6f }) parts.Rod(m.Brass, new Vector3(x + e, 0f, rz), new Vector3(x + e, 1.55f, rz), 0.012f, 8);
                for (int i = 0; i < 8; i++)
                {
                    float gx = x - 0.5f + i * 0.14f;
                    int color = new[] { DepartmentStoreGoods.Beige, DepartmentStoreGoods.Navy, DepartmentStoreGoods.Cream, DepartmentStoreGoods.Sage, DepartmentStoreGoods.Charcoal }[random.Next(5)];
                    float len = 0.55f + (float)random.NextDouble() * 0.35f;
                    DepartmentStoreGoods.Box(parts, m.Palette, new Vector3(gx, 1.50f - len / 2f, rz), new Vector3(0.03f, len, 0.46f), color, Quaternion.identity);
                }
            }
            DepartmentStoreGoods.Box(parts, m.Palette, new Vector3(0f, 0.22f, room0 + 2.6f), new Vector3(1.2f, 0.44f, 0.6f), DepartmentStoreGoods.WoodLight, Quaternion.identity);
            for (int i = 0; i < 4; i++)
                DepartmentStoreGoods.TowelStack(parts, m, new Vector3(-0.42f + i * 0.28f, 0.44f, room0 + 2.6f), 0f, 0.24f, 0.30f, 3,
                    new[] { DepartmentStoreGoods.Cream, DepartmentStoreGoods.Gray, DepartmentStoreGoods.Navy });
        }
    }
}
