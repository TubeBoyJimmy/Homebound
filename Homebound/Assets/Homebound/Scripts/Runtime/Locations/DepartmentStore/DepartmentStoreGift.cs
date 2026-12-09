using UnityEngine;
using G = Homebound.Runtime.Locations.DepartmentStoreGoods;
using S = Homebound.Runtime.Locations.DepartmentStoreSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 禮品區（主走道的西邊）：靠牆的陳列架（南牆、西牆兩段、北牆一小段；淺色的橡木框、白色的棚板、上面一條發光的頂板）、
    /// 四座兩層的中島展示台、圓形三層的主題展示桌（gift_corner 的那一座）、南北向的低雙面陳列架。
    /// 架上的商品都是合併的陳列品（馬克杯、茶葉罐、蠟燭、毛巾、圍巾、手帕、筆記本、小盆栽、包好的禮物、玻璃擺飾、傘），
    /// 商品位置（item_slot_*）周圍和前面不放東西。價格牌是空白的小卡。
    /// 碰撞體（Solids）：陳列架是背板和底座（棚板上放商品的地方是空的，之後準心才對得到放上去的商品）、展示台和桌子是實心的。
    /// </summary>
    public static class DepartmentStoreGift
    {
        public static void Build(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, Transform solids, System.Random random, ApartmentOwnedAssets owned)
        {
            const float hw = S.HalfWidth;
            var south = new CafeRun(Vector3.zero, Vector3.right, Vector3.forward);
            var west = new CafeRun(new Vector3(-hw, 0f, 0f), Vector3.forward, Vector3.right);
            var north = new CafeRun(new Vector3(0f, 0f, S.Depth), Vector3.right, Vector3.back);
            WallShelf(parts, lathe, m, solids, random, south, S.GiftWallSouth.XMin, S.GiftWallSouth.XMax, S.GiftWallSouth.Name, 6, 0);
            WallShelf(parts, lathe, m, solids, random, west, S.GiftWallWestA.ZMin, S.GiftWallWestA.ZMax, S.GiftWallWestA.Name, 5, 6);
            WallShelf(parts, lathe, m, solids, random, west, S.GiftWallWestB.ZMin, S.GiftWallWestB.ZMax, S.GiftWallWestB.Name, 6, 11);
            WallShelf(parts, lathe, m, solids, random, north, S.GiftWallNorth.XMin, S.GiftWallNorth.XMax, S.GiftWallNorth.Name, 2, 17);
            for (int i = 0; i < S.IslandCenters.Length; i++) Island(parts, lathe, m, solids, random, i);
            FeatureTable(parts, lathe, m, solids, random, owned);
            LowGondola(parts, lathe, m, solids, random);
        }

        // ---- 靠牆的陳列架 ----

        /// <summary>
        /// 一段靠牆的陳列架：沿著 run 從 a0 到 a1，分成 bays 格。底座（踢腳）、背板、格和格之間的側板、六片棚板、上面的頂板和頂板下的燈條。
        /// theme 決定每一格放什麼商品（輪流）。
        /// </summary>
        static void WallShelf(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, Transform solids, System.Random random, CafeRun run,
            float a0, float a1, string name, int bays, int theme)
        {
            const float d = S.GiftShelfDepth, top = S.GiftShelfHeight, header = S.GiftShelfHeaderTop;
            run.Box(parts, m.Black, a0, a1, 0f, d - 0.04f, 0f, 0.10f);
            run.Box(parts, m.LightWood, a0, a1, 0f, d, 0.10f, 0.12f);
            run.Box(parts, m.ShelfBack, a0, a1, 0f, 0.03f, 0.12f, top);
            run.Box(parts, m.LightWood, a0, a1, 0f, d, top, top + 0.03f);
            run.Box(parts, m.LightWood, a0, a1, d - 0.03f, d, top + 0.03f, header);
            run.Box(parts, m.HeaderGlow, a0 + 0.02f, a1 - 0.02f, d - 0.06f, d - 0.04f, top - 0.012f, top);
            float bay = (a1 - a0) / bays;
            for (int b = 0; b <= bays; b++)
            {
                float a = a0 + b * bay;
                run.Box(parts, m.LightWood, a - 0.012f, a + 0.012f, 0.03f, d, 0.12f, top);
            }
            for (int b = 0; b < bays; b++)
            {
                float ba = a0 + b * bay + 0.03f, bb = a0 + (b + 1) * bay - 0.03f;
                for (int k = 1; k < S.GiftShelfBoards.Length; k++)
                {
                    float y = S.GiftShelfBoards[k];
                    run.Box(parts, m.WhiteTop, ba, bb, 0.03f, d - 0.01f, y - 0.022f, y);
                    // 棚板前緣的價格牌（空白）
                    if (random.NextDouble() < 0.5)
                        G.PriceCard(parts, m, run.Point(ba + 0.10f + (float)random.NextDouble() * (bb - ba - 0.2f), d - 0.03f, y), YawOf(run.Outward));
                }
                int kind = (theme + b) % 8;
                for (int k = 1; k < S.GiftShelfBoards.Length; k++)
                {
                    ShelfGoods(parts, lathe, m, random, run, ba, bb, S.GiftShelfBoards[k], d, (kind + k) % 8);
                    // 眼睛高度以下的棚板多一排（後排：裝在盒子裡的同一種商品），架子看起來是滿的；最上面一層從下面看不到後排，不放
                    if (S.GiftShelfBoards[k] < 1.5f) BackRow(parts, m, random, run, ba, bb, S.GiftShelfBoards[k], (kind + k) % 8);
                }
            }
            // 碰撞體：背板（到頂板）和底座；放商品的地方是空的
            run.Solid(solids, name, a0, a1, 0f, 0.10f, 0f, header);
            run.Solid(solids, name, a0, a1, 0f, d, 0f, 0.12f);
        }

        static float YawOf(Vector3 forward) => Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;

        /// <summary>一格棚板上的一排商品（kind：0 馬克杯、1 茶葉罐、2 蠟燭、3 毛巾、4 禮物盒、5 筆記本和鋼筆盒、6 小盆栽和玻璃擺飾、7 圍巾和手帕）。避開商品位置。</summary>
        static void ShelfGoods(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, System.Random random, CafeRun run, float a0, float a1, float y, float depth, int kind)
        {
            float yaw = YawOf(run.Outward);
            float o = depth * 0.55f;
            int[] warm = { G.Cream, G.DustyPink, G.Sage, G.Sky, G.Mustard, G.Lavender, G.Mint, G.Coral, G.Navy, G.White };
            switch (kind)
            {
                case 0:
                    for (float a = a0 + 0.08f; a < a1 - 0.06f; a += 0.13f)
                        Place(run, a, o, y, p => G.Mug(parts, lathe, m, p, yaw + 90f, warm[random.Next(warm.Length)]));
                    break;
                case 1:
                    for (float a = a0 + 0.07f; a < a1 - 0.05f; a += 0.10f)
                        Place(run, a, o, y, p => G.Tin(parts, m, p, warm[random.Next(warm.Length)], G.Gold, G.White));
                    break;
                case 2:
                    for (float a = a0 + 0.07f; a < a1 - 0.05f; a += 0.11f)
                        Place(run, a, o, y, p => G.Candle(parts, lathe, m, p, new[] { G.Cream, G.DustyPink, G.Lavender, G.Mint }[random.Next(4)]));
                    break;
                case 3:
                    for (float a = a0 + 0.15f; a < a1 - 0.12f; a += 0.30f)
                        Place(run, a, o, y, p => G.TowelStack(parts, m, p, yaw, 0.26f, 0.22f, 4, new[] { warm[random.Next(warm.Length)], G.White, warm[random.Next(warm.Length)] }));
                    break;
                case 4:
                    for (float a = a0 + 0.10f; a < a1 - 0.08f; a += 0.20f)
                    {
                        var size = new Vector3(0.14f + (float)random.NextDouble() * 0.04f, 0.07f + (float)random.NextDouble() * 0.06f, 0.12f);
                        Material wrap = random.Next(4) switch { 0 => m.WrapStripe, 1 => m.WrapDot, 2 => m.WrapCheck, _ => null };
                        Place(run, a, o, y, p => G.GiftBox(parts, m, p, yaw, size, wrap, G.Kraft, random.Next(2) == 0 ? G.Gold : G.Berry));
                    }
                    break;
                case 5:
                    for (float a = a0 + 0.10f; a < a1 - 0.08f; a += 0.19f)
                    {
                        int count = 2 + random.Next(3);
                        int color = warm[random.Next(warm.Length)];
                        Place(run, a, o, y, p =>
                        {
                            for (int i = 0; i < count; i++) G.Notebook(parts, m, p + Vector3.up * (i * 0.0125f), yaw, color);
                        });
                    }
                    break;
                case 6:
                    for (float a = a0 + 0.08f; a < a1 - 0.06f; a += 0.15f)
                    {
                        bool plant = random.Next(2) == 0;
                        Place(run, a, o, y, p =>
                        {
                            if (plant) G.SmallPlant(parts, lathe, m, p, new[] { G.White, G.Terracotta, G.Charcoal }[random.Next(3)], random);
                            else G.GlassOrnament(parts, lathe, m, p, G.WoodLight);
                        });
                    }
                    break;
                default:
                    for (float a = a0 + 0.13f; a < a1 - 0.10f; a += 0.24f)
                    {
                        bool scarf = random.Next(2) == 0;
                        int color = warm[random.Next(warm.Length)];
                        Place(run, a, o, y, p =>
                        {
                            if (scarf)
                                for (int i = 0; i < 3; i++) G.Scarf(parts, m, p + Vector3.up * (i * 0.036f), yaw, i == 1 ? G.Beige : color, G.Charcoal);
                            else
                                for (int i = 0; i < 4; i++) G.Handkerchief(parts, m, p + Vector3.up * (i * 0.0065f), yaw + 3f * i, i % 2 == 0 ? color : G.White, G.Gold);
                        });
                    }
                    break;
            }
        }

        /// <summary>
        /// 棚板的後排（離背板 0.12）：裝在盒子裡的商品（白色、牛皮紙色、淺色的小盒子，盒子上一條色帶），比前排矮一點。
        /// 後排在前排和商品位置的後面，不擋前面；商品位置要放東西的地方（前面 0.16 公尺內）不放。
        /// </summary>
        static void BackRow(ApartmentParts parts, DepartmentStoreMaterials m, System.Random random, CafeRun run, float a0, float a1, float y, int kind)
        {
            // 只有前排比較淺的（馬克杯、罐子、蠟燭、禮物盒）才放後排；毛巾、筆記本、圍巾本身就很深，植物一排就夠了
            if (kind != 0 && kind != 1 && kind != 2 && kind != 4) return;
            float yaw = YawOf(run.Outward);
            int[] boxColors = { G.White, G.Kraft, G.Cream, G.Beige, G.Sky, G.DustyPink };
            const float w = 0.10f;
            for (float a = a0 + w / 2f + 0.02f; a < a1 - w / 2f; a += w + 0.025f)
            {
                Vector3 p = run.Point(a, 0.12f, y);
                if (S.NearItemSlot(p)) continue;
                float h = 0.10f + 0.03f * (float)random.NextDouble();
                int c = boxColors[random.Next(boxColors.Length)];
                Quaternion r = Quaternion.Euler(0f, yaw, 0f);
                G.Box(parts, m.Palette, p + Vector3.up * (h / 2f), new Vector3(w, h, 0.10f), c, r);
                G.Box(parts, m.Palette, p + Vector3.up * (h * 0.55f) + r * new Vector3(0f, 0f, 0.051f), new Vector3(w + 0.002f, h * 0.18f, 0.001f), c == G.White ? G.Sage : G.White, r);
            }
        }

        /// <summary>在 run 的（a, o, y）放一件商品：離商品位置太近就不放（商品位置的周圍和前面留空）。</summary>
        static void Place(CafeRun run, float a, float o, float y, System.Action<Vector3> add)
        {
            Vector3 p = run.Point(a, o, y);
            if (S.NearItemSlot(p, 0.08f)) return;
            add(p);
        }

        // ---- 中島展示台（兩層） ----

        static void Island(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, Transform solids, System.Random random, int index)
        {
            S.Footprint f = S.IslandFootprint(index);
            Vector3 c = S.IslandCenters[index];
            float low = S.IslandLowTop, high = S.IslandHighTop;
            // 下層：退縮的黑色底座、淺色木頭的身體、白色的檯面（比身體多出 1.5 公分）
            parts.Box(m.Black, new Vector3(c.x, 0.03f, c.z), new Vector3(f.SizeX - 0.08f, 0.06f, f.SizeZ - 0.08f));
            parts.Box(m.LightWood, new Vector3(c.x, (0.06f + low - 0.03f) / 2f, c.z), new Vector3(f.SizeX - 0.03f, low - 0.09f, f.SizeZ - 0.03f));
            parts.Box(m.WhiteTop, new Vector3(c.x, low - 0.015f, c.z), new Vector3(f.SizeX, 0.03f, f.SizeZ));
            // 上層：中間的台
            float rl = S.IslandRiserLength, rw = S.IslandRiserWidth;
            parts.Box(m.LightWood, new Vector3(c.x, (low + high - 0.03f) / 2f, c.z), new Vector3(rl - 0.02f, high - low - 0.03f, rw - 0.02f));
            parts.Box(m.WhiteTop, new Vector3(c.x, high - 0.015f, c.z), new Vector3(rl, 0.03f, rw));
            ApartmentParts.Solid(solids, f.Name, new Vector3(c.x, low / 2f, c.z), new Vector3(f.SizeX, low, f.SizeZ));
            ApartmentParts.Solid(solids, f.Name, new Vector3(c.x, (low + high) / 2f, c.z), new Vector3(rl, high - low, rw));

            // 商品：每座的主題不同（餐具、香氛、文具、布製品），下層四周一圈、上層一排
            int theme = index % 4;
            float face = index < 2 ? 180f : 0f;
            // 下層：沿著長邊兩排（台的前後）；西端一座三層的小展示架（站著看得到的高度也有東西）、東端一小區
            float towerX = c.x - f.SizeX / 2f + 0.24f;
            foreach (float side in new[] { -1f, 1f })
            {
                float z = c.z + side * (rw / 2f + 0.17f);
                for (float x = c.x - f.SizeX / 2f + 0.13f; x < c.x + f.SizeX / 2f - 0.10f; x += 0.17f)
                {
                    var p = new Vector3(x, low, z);
                    if (S.NearItemSlot(p, 0.08f)) continue;
                    IslandGood(parts, lathe, m, random, p, side > 0f ? 0f : 180f, theme);
                }
            }
            Tower(parts, lathe, m, random, new Vector3(towerX, low, c.z), face, (theme + 1) % 4);
            {
                var p = new Vector3(c.x + rl / 2f + 0.25f, low, c.z);
                if (!S.NearItemSlot(p, 0.08f)) IslandGood(parts, lathe, m, random, p, face, (theme + 1) % 4);
            }
            // 上層：一排
            for (float x = c.x - rl / 2f + 0.15f; x < c.x + rl / 2f - 0.1f; x += 0.24f)
            {
                var p = new Vector3(x, high, c.z);
                if (S.NearItemSlot(p, 0.08f)) continue;
                IslandGood(parts, lathe, m, random, p, face, (theme + 2) % 4);
            }
            // 兩張空白的價格牌
            G.PriceCard(parts, m, new Vector3(c.x - 0.6f, low, c.z - (rw / 2f + 0.36f) * (index < 2 ? 1f : -1f)), face);
            G.PriceCard(parts, m, new Vector3(c.x + 0.3f, high, c.z + (index < 2 ? -0.2f : 0.2f)), face);
        }

        /// <summary>中島台一端的三層小展示架（白色的方塊一層比一層小，每層上面放一兩件小東西）。p 是底部的中心。</summary>
        static void Tower(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, System.Random random, Vector3 p, float yaw, int theme)
        {
            float[] sizes = { 0.36f, 0.26f, 0.16f };
            float y = 0f;
            for (int i = 0; i < sizes.Length; i++)
            {
                float s = sizes[i];
                parts.Box(m.WhiteTop, p + Vector3.up * (y + 0.06f), new Vector3(s, 0.12f, s));
                y += 0.12f;
                float inset = s / 2f - 0.06f;
                if (i == 0)
                {
                    foreach (Vector3 corner in new[] { new Vector3(-inset, 0f, -inset), new Vector3(inset, 0f, inset) })
                        SmallGood(parts, lathe, m, random, p + corner + Vector3.up * y, yaw, theme);
                }
                else if (i == 1) SmallGood(parts, lathe, m, random, p + new Vector3(inset, 0f, -inset) + Vector3.up * y, yaw, theme + 1);
            }
            SmallGood(parts, lathe, m, random, p + Vector3.up * y, yaw, theme + 2);
        }

        /// <summary>小展示架上的一件小東西（直徑 10 公分以內）。</summary>
        static void SmallGood(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, System.Random random, Vector3 p, float yaw, int kind)
        {
            int[] colors = { G.Cream, G.Sage, G.DustyPink, G.Sky, G.Lavender, G.Mint };
            switch (kind % 4)
            {
                case 0: G.Candle(parts, lathe, m, p, colors[random.Next(colors.Length)]); break;
                case 1: G.GlassOrnament(parts, lathe, m, p, G.WoodLight); break;
                case 2: G.Tin(parts, m, p, colors[random.Next(colors.Length)], G.Gold, G.White); break;
                default: G.SmallPlant(parts, lathe, m, p, G.White, random); break;
            }
        }

        /// <summary>中島台上的一件（或一小組）商品：theme 0 餐具（馬克杯）、1 香氛（蠟燭、玻璃擺飾）、2 文具（筆記本、鋼筆盒）、3 布製品（毛巾、圍巾）。</summary>
        static void IslandGood(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, System.Random random, Vector3 p, float yaw, int theme)
        {
            int[] colors = { G.Cream, G.Sage, G.DustyPink, G.Sky, G.Mustard, G.Lavender, G.White, G.Navy };
            int color = colors[random.Next(colors.Length)];
            switch (theme)
            {
                case 0:
                    G.Mug(parts, lathe, m, p + new Vector3(-0.045f, 0f, 0f), yaw + 90f, color);
                    G.Mug(parts, lathe, m, p + new Vector3(0.045f, 0f, 0.02f), yaw + 70f, color);
                    break;
                case 1:
                    if (random.Next(3) == 0) G.GlassOrnament(parts, lathe, m, p, G.WoodLight);
                    else G.Candle(parts, lathe, m, p, color);
                    break;
                case 2:
                    if (random.Next(2) == 0)
                        for (int i = 0; i < 3; i++) G.Notebook(parts, m, p + Vector3.up * (i * 0.0125f), yaw + i * 4f, color);
                    else G.PenBox(parts, m, p, yaw, random.Next(2) == 0 ? G.Navy : G.Burgundy);
                    break;
                default:
                    if (random.Next(2) == 0) G.TowelStack(parts, m, p, yaw, 0.18f, 0.16f, 3, new[] { color, G.White });
                    else for (int i = 0; i < 2; i++) G.Scarf(parts, m, p + Vector3.up * (i * 0.036f), yaw, color, G.Charcoal);
                    break;
            }
        }

        // ---- 主題展示桌（圓形三層） ----

        static void FeatureTable(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, Transform solids, System.Random random, ApartmentOwnedAssets owned)
        {
            S.RoundFootprint t = S.FeatureTable;
            Vector3 c = t.Center;
            float bottom = 0f;
            for (int i = 0; i < S.FeatureTierRadii.Length; i++)
            {
                float r = S.FeatureTierRadii[i], top = S.FeatureTierTops[i];
                if (i == 0) parts.Rod(m.Black, c, c + Vector3.up * 0.06f, r - 0.05f, 40);
                parts.Rod(m.LightWood, c + Vector3.up * Mathf.Max(bottom, 0.06f), c + Vector3.up * (top - 0.03f), r - 0.015f, 40);
                parts.Rod(m.WhiteTop, c + Vector3.up * (top - 0.03f), c + Vector3.up * top, r, 40);
                // 碰撞體：每一層一個圓柱（凸的 MeshCollider，24 邊形，內接在圓裡），上面放東西的那一圈也有面
                var builder = new ApartmentMeshBuilder();
                builder.AddCylinder(Vector3.zero, Vector3.up * (top - bottom), r, 24);
                Mesh tier = owned.Add(builder.Build("DeptFeatureTier" + i));
                var go = new GameObject(t.Name);
                go.transform.SetParent(solids, false);
                go.transform.localPosition = new Vector3(c.x, bottom, c.z);
                var collider = go.AddComponent<MeshCollider>();
                collider.sharedMesh = tier;
                collider.convex = true;
                bottom = top;
            }
            // 季節的禮物：最上層一盆植物和兩個大禮盒；中層一圈禮盒、蠟燭、馬克杯；下層一圈包好的禮物和茶葉罐
            float y2 = S.FeatureTierTops[2], y1 = S.FeatureTierTops[1], y0 = S.FeatureTierTops[0];
            G.SmallPlant(parts, lathe, m, c + Vector3.up * y2 + new Vector3(-0.08f, 0f, 0.05f), G.White, random);
            G.GiftBox(parts, m, c + Vector3.up * y2 + new Vector3(0.10f, 0f, -0.08f), 20f, new Vector3(0.16f, 0.12f, 0.16f), m.WrapDot, G.White, G.Gold);
            G.GiftBox(parts, m, c + Vector3.up * y2 + new Vector3(0.12f, 0f, 0.12f), -15f, new Vector3(0.12f, 0.09f, 0.10f), null, G.Berry, G.White);
            for (int i = 0; i < 9; i++)
            {
                float a = i * Mathf.PI * 2f / 9f + 0.2f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 p = c + dir * 0.46f + Vector3.up * y1;
                if (S.NearItemSlot(p, 0.08f)) continue;
                float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                switch (i % 3)
                {
                    case 0: G.GiftBox(parts, m, p, yaw, new Vector3(0.14f, 0.08f, 0.12f), i % 2 == 0 ? m.WrapStripe : m.WrapCheck, G.Kraft, G.Gold); break;
                    case 1: G.Candle(parts, lathe, m, p, G.Cream); break;
                    default: G.Mug(parts, lathe, m, p, yaw + 90f, G.Sage); break;
                }
            }
            for (int i = 0; i < 14; i++)
            {
                float a = i * Mathf.PI * 2f / 14f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 p = c + dir * 0.76f + Vector3.up * y0;
                if (S.NearItemSlot(p, 0.08f)) continue;
                float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                if (i % 2 == 0) G.GiftBox(parts, m, p, yaw, new Vector3(0.13f, 0.06f + 0.03f * (i % 3), 0.11f), null, new[] { G.DustyPink, G.Cream, G.Sky, G.Mint }[i % 4], G.Gold);
                else G.Tin(parts, m, p, new[] { G.Navy, G.Forest, G.Burgundy }[i % 3], G.Gold, G.Cream);
            }
            G.PriceCard(parts, m, c + new Vector3(0.80f, y0, -0.05f), 90f);
            G.PriceCard(parts, m, c + new Vector3(0.52f, y1, 0.36f), 90f);
        }

        // ---- 低的雙面陳列架（南北向） ----

        static void LowGondola(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, Transform solids, System.Random random)
        {
            S.Footprint full = S.LowGondola;
            // 北端的端架：一支橫桿，掛著六把收起來的長傘（傘尖離地 0.08）
            float endZ = (S.LowGondolaBodyZMax + full.ZMax) / 2f;
            parts.Box(m.LightWood, new Vector3(full.CenterX, 0.03f, endZ), new Vector3(full.SizeX, 0.06f, full.ZMax - S.LowGondolaBodyZMax));
            foreach (float s in new[] { -1f, 1f })
                parts.Box(m.LightWood, new Vector3(full.CenterX + s * (full.SizeX / 2f - 0.02f), 0.55f, endZ), new Vector3(0.04f, 1.1f, 0.04f));
            parts.Rod(m.Brass, new Vector3(full.XMin + 0.02f, 0.94f, endZ), new Vector3(full.XMax - 0.02f, 0.94f, endZ), 0.012f, 10);
            int[] canopies = { G.Navy, G.Burgundy, G.Sage, G.Beige, G.Charcoal, G.DustyPink };
            for (int i = 0; i < canopies.Length; i++)
            {
                float x = full.XMin + 0.10f + i * (full.SizeX - 0.30f) / (canopies.Length - 1);
                G.Umbrella(parts, lathe, m, new Vector3(x, 0.10f, endZ + 0.02f * ((i % 2) * 2 - 1)), Vector3.up, canopies[i]);
            }
            ApartmentParts.Solid(solids, full.Name, new Vector3(full.CenterX, 0.55f, endZ), new Vector3(full.SizeX, 1.1f, 0.06f));

            var f = new S.Footprint(full.Name, full.XMin, full.XMax, full.ZMin, S.LowGondolaBodyZMax, full.Height);
            float cx = f.CenterX, top = f.Height;
            parts.Box(m.Black, new Vector3(cx, 0.05f, f.CenterZ), new Vector3(f.SizeX - 0.06f, 0.10f, f.SizeZ - 0.04f));
            parts.Box(m.ShelfBack, new Vector3(cx, (0.10f + top) / 2f, f.CenterZ), new Vector3(0.04f, top - 0.10f, f.SizeZ - 0.04f));
            parts.Box(m.LightWood, new Vector3(cx, top - 0.015f, f.CenterZ), new Vector3(f.SizeX, 0.03f, f.SizeZ));
            foreach (float z in new[] { f.ZMin + 0.015f, f.ZMax - 0.015f, f.CenterZ })
                parts.Box(m.LightWood, new Vector3(cx, top / 2f, z), new Vector3(f.SizeX, top, 0.03f));
            // 兩側：沿著 z 的棚板（面向東、西），商品朝外
            foreach (float side in new[] { -1f, 1f })
            {
                var run = new CafeRun(new Vector3(cx, 0f, 0f), Vector3.forward, Vector3.right * side);
                for (int k = 0; k < S.LowGondolaBoards.Length; k++)
                {
                    float y = S.LowGondolaBoards[k];
                    run.Box(parts, m.WhiteTop, f.ZMin + 0.03f, f.ZMax - 0.03f, 0.02f, f.SizeX / 2f, y - 0.02f, y);
                    if (k == 0) continue;
                    ShelfGoods(parts, lathe, m, random, run, f.ZMin + 0.03f, f.CenterZ - 0.02f, y, f.SizeX / 2f, (k * 2 + (side > 0f ? 1 : 0)) % 8);
                    ShelfGoods(parts, lathe, m, random, run, f.CenterZ + 0.02f, f.ZMax - 0.03f, y, f.SizeX / 2f, (k * 2 + 3 + (side > 0f ? 1 : 0)) % 8);
                }
            }
            ApartmentParts.Solid(solids, f.Name, new Vector3(cx, (0.10f + top) / 2f, f.CenterZ), new Vector3(0.06f, top - 0.10f, f.SizeZ));
            ApartmentParts.Solid(solids, f.Name, new Vector3(cx, 0.06f, f.CenterZ), new Vector3(f.SizeX, 0.12f, f.SizeZ));
        }
    }
}
