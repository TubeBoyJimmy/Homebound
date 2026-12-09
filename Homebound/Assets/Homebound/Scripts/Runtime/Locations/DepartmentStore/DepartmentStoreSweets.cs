using System.Collections.Generic;
using UnityEngine;
using G = Homebound.Runtime.Locations.DepartmentStoreGoods;
using S = Homebound.Runtime.Locations.DepartmentStoreSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 甜點櫃（東南）：面向主走道的冷藏展示櫃（兩台 1.8 公尺連在一起，前面是圓弧的玻璃，裡面兩層，一排一排的蛋糕、泡芙、布丁、巧克力），
    /// 兩端是收銀台和包裝台（客人進不去），後面是工作走道、不鏽鋼檯面的工作台、貼淺綠磁磚的隔牆和兩層開放的架子（白色的蛋糕盒）。
    /// 面向橫向走道的兩座陳列架：烘焙點心（餅乾盒、鐵盒、透明的禮盒）和禮盒（巧克力、餅乾的禮盒），商品位置在這兩座上。
    /// 後場的牆上有一扇關著的員工門（沒有字）。
    /// 玻璃不做即時反射、折射：用半透明的玻璃材質和幾條固定的淡白色斜帶（高光）。櫃子裡的燈是發光的燈條，另外有一盞往客人臉上照的燈（見 <see cref="DepartmentStoreLighting"/>）。
    /// </summary>
    public static class DepartmentStoreSweets
    {
        /// <summary>圓弧玻璃：圓心（x、y）和半徑——從前面下緣（x 2.72、y 0.74）彎到上面（x 3.17、y 1.19）。</summary>
        const float ArcCenterX = 3.17f;
        const float ArcCenterY = 0.74f;
        const float ArcRadius = 0.45f;
        const float DeckY = 0.76f;
        const float ShelfY = 0.98f;

        public static void Build(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, Transform solids, System.Random random)
        {
            Showcase(parts, lathe, m, solids, random);
            EndCounter(parts, m, solids, S.SweetsRegister, register: true);
            EndCounter(parts, m, solids, S.SweetsPacking, register: false);
            WorkArea(parts, lathe, m, solids, random);
            Shelf(parts, lathe, m, solids, random, S.SweetsShelfA, bakedGoods: true);
            Shelf(parts, lathe, m, solids, random, S.SweetsShelfB, bakedGoods: false);
            BackRoomWall(parts, m, solids);
        }

        static float ArcX(float y) => ArcCenterX - Mathf.Sqrt(Mathf.Max(0f, ArcRadius * ArcRadius - (y - ArcCenterY) * (y - ArcCenterY)));

        // ---- 冷藏展示櫃 ----

        static void Showcase(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, Transform solids, System.Random random)
        {
            S.Footprint f = S.Showcase;
            float x0 = f.XMin, x1 = f.XMax, z0 = f.ZMin, z1 = f.ZMax, cz = f.CenterZ, len = f.SizeZ;
            // 下面的櫃身（壓縮機在裡面）：退縮的黑色踢腳、淺粉色的正面、不鏽鋼的收邊
            parts.Box(m.Black, new Vector3((x0 + 0.06f + x1) / 2f, 0.04f, cz), new Vector3(x1 - x0 - 0.06f, 0.08f, len - 0.02f));
            parts.Box(m.PastelPanel, new Vector3((x0 + x1) / 2f, 0.39f, cz), new Vector3(x1 - x0, 0.62f, len));
            parts.Box(m.Stainless, new Vector3((x0 + x1) / 2f, 0.72f, cz), new Vector3(x1 - x0 + 0.01f, 0.04f, len + 0.01f));
            // 正面兩條細的橫溝（看得出是兩台連在一起：中間一條直的縫）
            parts.Box(m.Stainless, new Vector3(x0 - 0.002f, 0.30f, cz), new Vector3(0.004f, 0.01f, len - 0.04f));
            parts.Box(m.Stainless, new Vector3(x0 - 0.002f, 0.62f, cz), new Vector3(0.004f, 0.01f, len - 0.04f));
            parts.Box(m.Stainless, new Vector3(x0 - 0.001f, 0.39f, cz), new Vector3(0.004f, 0.62f, 0.008f));
            // 裡面：白色的底板（陳列台）、後面的拉門下緣
            parts.Box(m.ShowcaseInside, new Vector3((x0 + 0.04f + x1 - 0.02f) / 2f, DeckY - 0.01f, cz), new Vector3(x1 - x0 - 0.06f, 0.02f, len - 0.04f));
            // 前面的圓弧玻璃（8 段）、上面的平玻璃、兩端和中間的框
            const int segments = 8;
            for (int i = 0; i < segments; i++)
            {
                float a0 = Mathf.PI - (Mathf.PI / 2f) * i / segments, a1 = Mathf.PI - (Mathf.PI / 2f) * (i + 1) / segments;
                var p0 = new Vector2(ArcCenterX + ArcRadius * Mathf.Cos(a0), ArcCenterY + ArcRadius * Mathf.Sin(a0));
                var p1 = new Vector2(ArcCenterX + ArcRadius * Mathf.Cos(a1), ArcCenterY + ArcRadius * Mathf.Sin(a1));
                Vector2 mid = (p0 + p1) / 2f;
                Vector2 d = p1 - p0;
                // 朝外（客人那一側、上方）的法線：從圓心指向這一段的中間
                var outward = new Vector3(mid.x - ArcCenterX, mid.y - ArcCenterY, 0f).normalized;
                var tangent = new Vector3(d.x, d.y, 0f).normalized;
                parts.Quad(m.ShowcaseGlass, new Vector3(mid.x, mid.y, cz), outward, new Vector2(len - 0.04f, d.magnitude), new Rect(0f, 0f, 1f, 1f), tangent);
                // 固定的高光：上面兩段各一條淡淡的白色斜帶（不跟著燈和鏡頭變）
                if (i == 5 || i == 6)
                    parts.Quad(m.GlassStreak, new Vector3(mid.x, mid.y, cz) + outward * 0.002f, outward, new Vector2(len - 0.30f, d.magnitude * 0.35f), new Rect(0f, 0f, 1f, 1f), tangent);
            }
            float topY = ArcCenterY + ArcRadius;
            parts.Box(m.ShowcaseGlass, new Vector3((ArcCenterX + x1) / 2f, topY, cz), new Vector3(x1 - ArcCenterX, 0.008f, len - 0.04f));
            parts.Box(m.Stainless, new Vector3(x1 - 0.015f, topY, cz), new Vector3(0.03f, 0.02f, len));
            // 兩端和中間：沿著圓弧的不鏽鋼框；兩端的側玻璃（照圓弧切成幾條）
            foreach (float z in new[] { z0 + 0.01f, cz, z1 - 0.01f })
            {
                for (int i = 0; i < segments; i++)
                {
                    float a0 = Mathf.PI - (Mathf.PI / 2f) * i / segments, a1 = Mathf.PI - (Mathf.PI / 2f) * (i + 1) / segments;
                    var q0 = new Vector3(ArcCenterX + ArcRadius * Mathf.Cos(a0), ArcCenterY + ArcRadius * Mathf.Sin(a0), z);
                    var q1 = new Vector3(ArcCenterX + ArcRadius * Mathf.Cos(a1), ArcCenterY + ArcRadius * Mathf.Sin(a1), z);
                    parts.Rod(m.Stainless, q0, q1, 0.008f, 6);
                }
                parts.Rod(m.Stainless, new Vector3(ArcCenterX, topY, z), new Vector3(x1, topY, z), 0.008f, 6);
                parts.Rod(m.Stainless, new Vector3(x1 - 0.01f, DeckY, z), new Vector3(x1 - 0.01f, topY, z), 0.008f, 6);
            }
            foreach (float z in new[] { z0 + 0.01f, z1 - 0.01f })
            {
                for (int k = 0; k < 6; k++)
                {
                    float ya = DeckY + (topY - DeckY) * k / 6f, yb = DeckY + (topY - DeckY) * (k + 1) / 6f;
                    float xa = Mathf.Max(ArcX(ya), ArcX(yb)) + 0.004f;
                    parts.Box(m.ShowcaseGlass, new Vector3((xa + x1) / 2f, (ya + yb) / 2f, z), new Vector3(x1 - xa, yb - ya, 0.008f));
                }
            }
            // 店員那一側的拉門（玻璃，細框）
            parts.Box(m.ShowcaseGlass, new Vector3(x1 - 0.012f, (DeckY + topY) / 2f, cz), new Vector3(0.008f, topY - DeckY - 0.02f, len - 0.04f));
            for (int i = 0; i <= 4; i++)
                parts.Box(m.Stainless, new Vector3(x1 - 0.012f, (DeckY + topY) / 2f, z0 + 0.02f + (len - 0.04f) * i / 4f), new Vector3(0.02f, topY - DeckY, 0.02f));
            // 中間的玻璃層板（後半段）和支架、兩條燈條（上面的前緣、層板的前緣）
            const float shelfX0 = 3.00f;
            parts.Box(m.ShowcaseGlass, new Vector3((shelfX0 + x1 - 0.03f) / 2f, ShelfY, cz), new Vector3(x1 - 0.03f - shelfX0, 0.008f, len - 0.06f));
            for (int i = 0; i <= 6; i++)
                parts.Box(m.Stainless, new Vector3(x1 - 0.05f, (DeckY + ShelfY) / 2f, z0 + 0.04f + (len - 0.08f) * i / 6f), new Vector3(0.02f, ShelfY - DeckY, 0.02f));
            // 燈條藏在不鏽鋼的小蓋子下面，只有往下的那一面發光（從外面看不到一條亮線，只看到被照亮的蛋糕）
            parts.Box(m.Stainless, new Vector3(ArcCenterX - 0.02f, topY - 0.010f, cz), new Vector3(0.04f, 0.012f, len - 0.04f));
            parts.Quad(m.ShowcaseLed, new Vector3(ArcCenterX - 0.015f, topY - 0.0165f, cz), Vector3.down, new Vector2(0.018f, len - 0.08f), new Rect(0f, 0f, 1f, 1f), Vector3.forward);
            parts.Box(m.Stainless, new Vector3(shelfX0 + 0.006f, ShelfY, cz), new Vector3(0.012f, 0.016f, len - 0.06f));
            parts.Quad(m.ShowcaseLed, new Vector3(shelfX0 + 0.022f, ShelfY - 0.0045f, cz), Vector3.down, new Vector2(0.016f, len - 0.10f), new Rect(0f, 0f, 1f, 1f), Vector3.forward);
            ApartmentParts.Solid(solids, f.Name, f.Center, f.Size);

            // 甜點：底板前排（切片蛋糕、水果塔、泡芙、布丁輪流）、底板後排（整個的蛋糕、瑞士捲）、層板上（馬卡龍、打開的巧克力盒、布丁）
            int[][] slices =
            {
                new[] { G.Biscuit, G.WhippedCream, G.WhippedCream, G.Strawberry },
                new[] { G.Chocolate, G.MilkChocolate, G.Chocolate, G.Berry },
                new[] { G.Matcha, G.WhippedCream, G.Matcha, G.Strawberry },
                new[] { G.Custard, G.WhippedCream, G.Caramel, G.Blueberry },
            };
            int n = 0;
            for (float z = z0 + 0.12f; z < z1 - 0.08f; z += 0.13f, n++)
            {
                var p = new Vector3(2.93f, DeckY, z);
                switch (n % 5)
                {
                    case 0:
                    case 3:
                        int[] s = slices[(n / 2) % slices.Length];
                        G.CakeSlice(parts, lathe, m, p, 90f, s[0], s[1], s[2], s[3]);
                        break;
                    case 1: G.Tart(parts, lathe, m, p, n % 2 == 0 ? G.Custard : G.WhippedCream, n % 3 == 0 ? G.Blueberry : G.Strawberry); break;
                    case 2: G.CreamPuff(parts, lathe, m, p); break;
                    default: G.Pudding(parts, lathe, m, p); break;
                }
                if (n % 2 == 0) G.PriceCard(parts, m, new Vector3(2.80f, DeckY, z + 0.06f), 270f);
            }
            // 底板中間一排（小的：泡芙、布丁、水果塔、馬卡龍），在前排和後面的整個蛋糕之間
            n = 0;
            for (float z = z0 + 0.20f; z < z1 - 0.12f; z += 0.15f, n++)
            {
                var p = new Vector3(3.08f, DeckY, z);
                switch (n % 4)
                {
                    case 0: G.CreamPuff(parts, lathe, m, p); break;
                    case 1: G.Tart(parts, lathe, m, p, G.Custard, n % 3 == 0 ? G.Strawberry : G.Blueberry); break;
                    case 2: G.Pudding(parts, lathe, m, p); break;
                    default: G.Macarons(parts, m, p, new[] { G.Peach, G.Mint, G.DustyPink }); break;
                }
            }
            n = 0;
            for (float z = z0 + 0.18f; z < z1 - 0.12f; z += 0.26f, n++)
            {
                var p = new Vector3(3.24f, DeckY, z);
                if (n % 3 == 2) G.RollCake(parts, m, p, Vector3.forward, n % 2 == 0 ? G.Biscuit : G.Matcha);
                else G.WholeCake(parts, lathe, m, p, n % 4 == 1 ? G.Chocolate : G.WhippedCream, n % 4 == 1 ? G.MilkChocolate : G.WhippedCream, n % 4 == 3 ? G.Peach : G.Strawberry);
            }
            n = 0;
            for (float z = z0 + 0.14f; z < z1 - 0.10f; z += 0.17f, n++)
            {
                var p = new Vector3(3.22f, ShelfY + 0.004f, z);
                switch (n % 3)
                {
                    case 0: G.Macarons(parts, m, p, n % 2 == 0 ? new[] { G.DustyPink, G.Mint, G.Butter } : new[] { G.Lavender, G.Peach, G.Mint }); break;
                    case 1: G.OpenChocolates(parts, lathe, m, p, 90f, G.Chocolate); break;
                    default: G.Pudding(parts, lathe, m, p); break;
                }
            }
        }

        /// <summary>櫃子兩端的檯子（高 1.0）：收銀台（小收銀機、紙袋架）或包裝台（疊起來的白色蛋糕盒）。</summary>
        static void EndCounter(ApartmentParts parts, DepartmentStoreMaterials m, Transform solids, S.Footprint f, bool register)
        {
            float h = f.Height;
            parts.Box(m.Black, new Vector3(f.CenterX + 0.03f, 0.04f, f.CenterZ), new Vector3(f.SizeX - 0.06f, 0.08f, f.SizeZ - 0.02f));
            parts.Box(m.PastelPanel, new Vector3(f.CenterX, (0.08f + h - 0.03f) / 2f, f.CenterZ), new Vector3(f.SizeX, h - 0.11f, f.SizeZ));
            parts.Box(m.WhiteTop, new Vector3(f.CenterX, h - 0.015f, f.CenterZ), new Vector3(f.SizeX + 0.02f, 0.03f, f.SizeZ + 0.02f));
            ApartmentParts.Solid(solids, f.Name, f.Center, f.Size);
            if (register)
            {
                var reg = new Vector3(f.XMin + 0.35f, h, f.ZMax - 0.45f);
                parts.Box(m.Black, reg + Vector3.up * 0.035f, new Vector3(0.26f, 0.07f, 0.24f));
                parts.Box(m.Black, reg + new Vector3(0.04f, 0.13f, 0f), new Vector3(0.02f, 0.14f, 0.22f), Quaternion.Euler(0f, 0f, 18f));
                for (int i = 0; i < 2; i++)
                    G.TowelStack(parts, m, new Vector3(f.XMin + 0.30f, h, f.ZMin + 0.35f + i * 0.30f), 90f, 0.26f, 0.18f, 5, new[] { G.White, G.DustyPink });
            }
            else
            {
                for (int i = 0; i < 3; i++)
                {
                    var b = new Vector3(f.XMin + 0.45f + i * 0.32f, h, f.CenterZ);
                    for (int k = 0; k < 3 - i % 2; k++)
                        G.GiftBox(parts, m, b + Vector3.up * (k * 0.12f), 0f, new Vector3(0.24f, 0.12f, 0.22f), null, G.White, G.DustyPink);
                }
            }
        }

        // ---- 工作台、隔牆的磁磚和架子 ----

        static void WorkArea(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, Transform solids, System.Random random)
        {
            S.Footprint w = S.SweetsWorkTable;
            parts.Box(m.ShowcaseInside, new Vector3(w.CenterX, (0.05f + w.Height - 0.03f) / 2f, w.CenterZ), new Vector3(w.SizeX - 0.02f, w.Height - 0.08f, w.SizeZ));
            parts.Box(m.Stainless, new Vector3(w.CenterX, w.Height - 0.015f, w.CenterZ), new Vector3(w.SizeX, 0.03f, w.SizeZ));
            ApartmentParts.Solid(solids, w.Name, w.Center, w.Size);
            // 工作台上：一個蛋糕轉台和做到一半的蛋糕、不鏽鋼的盆、疊起來的白色盒子
            var turn = new Vector3(w.CenterX, w.Height, 2.2f);
            G.Cylinder(parts, m.PaletteGloss, turn, turn + Vector3.up * 0.08f, 0.03f, G.Silver);
            G.Cylinder(parts, m.PaletteGloss, turn + Vector3.up * 0.08f, turn + Vector3.up * 0.09f, 0.14f, G.Silver, 24);
            G.WholeCake(parts, lathe, m, turn + Vector3.up * 0.09f, G.WhippedCream, G.WhippedCream, G.WhippedCream);
            lathe.Add(m.Stainless, new Vector3(w.CenterX, w.Height, 3.4f), new[] { new Vector2(0.06f, 0f), new Vector2(0.13f, 0.09f) }, 20, inside: true, capBottom: true);
            for (int k = 0; k < 4; k++)
                G.GiftBox(parts, m, new Vector3(w.CenterX, w.Height + k * 0.10f, 4.6f), 0f, new Vector3(0.22f, 0.10f, 0.22f), null, G.White, G.White);
            // 隔牆：淺綠的磁磚（工作台以上到 2.0）、兩層開放的白色架子（放蛋糕盒和鐵盒）
            S.Footprint p = S.SweetsPartition;
            parts.Box(m.Wall, new Vector3(p.CenterX, S.CeilingHeight / 2f, p.CenterZ), new Vector3(p.SizeX, S.CeilingHeight, p.SizeZ));
            parts.Box(m.SweetsTile, new Vector3(p.XMin - 0.004f, (w.Height + 2.0f) / 2f, p.CenterZ), new Vector3(0.008f, 2.0f - w.Height, p.SizeZ));
            ApartmentParts.Solid(solids, p.Name, p.Center, p.Size);
            foreach (float y in new[] { 1.45f, 1.80f })
            {
                parts.Box(m.WhiteTop, new Vector3(p.XMin - 0.14f, y, p.CenterZ), new Vector3(0.28f, 0.025f, p.SizeZ - 0.4f));
                for (float z = 0.5f; z < p.ZMax - 0.4f; z += 0.42f)
                {
                    if (random.Next(3) == 0) G.Tin(parts, m, new Vector3(p.XMin - 0.12f, y + 0.0125f, z), G.Mint, G.Gold, G.White);
                    else G.GiftBox(parts, m, new Vector3(p.XMin - 0.14f, y + 0.0125f, z), 90f, new Vector3(0.22f, 0.14f, 0.20f), null, G.White, G.DustyPink);
                }
            }
        }

        // ---- 面向橫向走道的陳列架 ----

        static void Shelf(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, Transform solids, System.Random random, S.Footprint f, bool bakedGoods)
        {
            // 沿著 x、面向北（+Z）：背板在 z = ZMin
            var run = new CafeRun(new Vector3(0f, 0f, f.ZMin), Vector3.right, Vector3.forward);
            float d = f.SizeZ, top = f.Height;
            run.Box(parts, m.Black, f.XMin, f.XMax, 0f, d - 0.04f, 0f, 0.10f);
            run.Box(parts, m.ShelfBack, f.XMin, f.XMax, 0f, 0.03f, 0.10f, top);
            run.Box(parts, m.LightWood, f.XMin, f.XMax, 0f, d, top, top + 0.03f);
            run.Box(parts, m.HeaderGlow, f.XMin + 0.02f, f.XMax - 0.02f, d - 0.06f, d - 0.04f, top - 0.012f, top);
            int bays = Mathf.Max(1, Mathf.RoundToInt(f.SizeX / 0.9f));
            float bay = f.SizeX / bays;
            for (int b = 0; b <= bays; b++)
                run.Box(parts, m.LightWood, f.XMin + b * bay - 0.012f, f.XMin + b * bay + 0.012f, 0.03f, d, 0.10f, top);
            int[] colors = { G.DustyPink, G.Mint, G.Butter, G.Sky, G.Lavender, G.Cream, G.Peach };
            for (int k = 0; k < S.SweetsShelfBoards.Length; k++)
            {
                float y = S.SweetsShelfBoards[k];
                run.Box(parts, m.WhiteTop, f.XMin + 0.02f, f.XMax - 0.02f, 0.03f, d - 0.01f, y - 0.022f, y);
                if (k == 0) continue;
                for (int b = 0; b < bays; b++)
                {
                    float a0 = f.XMin + b * bay + 0.06f, a1 = f.XMin + (b + 1) * bay - 0.06f;
                    int kind = (b + k + (bakedGoods ? 0 : 2)) % 4;
                    float step = kind switch { 0 => 0.20f, 1 => 0.21f, 2 => 0.18f, _ => 0.22f };
                    for (float a = a0 + step / 2f; a < a1 - step / 2f + 0.02f; a += step)
                    {
                        Vector3 p = run.Point(a, d * 0.55f, y);
                        if (S.NearItemSlot(p, 0.08f)) continue;
                        int c = colors[random.Next(colors.Length)];
                        switch (kind)
                        {
                            case 0: G.CookieBox(parts, m, p, 0f, G.Biscuit, c); break;
                            case 1: G.CookieTin(parts, lathe, m, p, c, G.White, G.Gold); break;
                            case 2: G.ChocolateBox(parts, m, p, 0f, random.Next(2) == 0 ? G.Chocolate : G.Burgundy, G.Gold); break;
                            default: G.GiftBox(parts, m, p, 0f, new Vector3(0.18f, 0.06f + 0.04f * random.Next(2), 0.16f), random.Next(3) == 0 ? m.WrapDot : null, c, G.White); break;
                        }
                    }
                    if (random.Next(2) == 0) G.PriceCard(parts, m, run.Point(a0 + 0.06f, d - 0.03f, y), 0f);
                    // 後排：直立的細長禮盒（深 7 公分，在前排和商品位置的後面，不擋前面）
                    float next = k + 1 < S.SweetsShelfBoards.Length ? S.SweetsShelfBoards[k + 1] - 0.03f : top - 0.02f;
                    for (float a = a0 + 0.09f; a < a1 - 0.08f; a += 0.19f)
                    {
                        Vector3 p = run.Point(a, 0.09f, y);
                        if (S.NearItemSlot(p)) continue;
                        float h = Mathf.Min(next - y - 0.03f, 0.16f + 0.06f * (float)random.NextDouble());
                        G.GiftBox(parts, m, p, 0f, new Vector3(0.16f, h, 0.07f), random.Next(4) == 0 ? m.WrapStripe : null, colors[random.Next(colors.Length)], G.White);
                    }
                }
            }
            // 碰撞體：背板和底座（棚板上放商品的地方是空的）
            run.Solid(solids, f.Name, f.XMin, f.XMax, 0f, 0.10f, 0f, top + 0.03f);
            run.Solid(solids, f.Name, f.XMin, f.XMax, 0f, d, 0f, 0.12f);
        }

        // ---- 後場的牆和員工門 ----

        static void BackRoomWall(ApartmentParts parts, DepartmentStoreMaterials m, Transform solids)
        {
            S.Footprint w = S.BackRoomWall;
            parts.Box(m.Wall, w.Center, w.Size);
            ApartmentParts.Solid(solids, w.Name, w.Center, w.Size);
            // 員工門（關著，貼在牆面上；木頭的門板、門框、L 形的把手，沒有字）
            float z = w.ZMax;
            float x0 = S.StaffDoorXMin, x1 = S.StaffDoorXMax, top = S.StaffDoorHeight;
            parts.Box(m.LightWood, new Vector3((x0 + x1) / 2f, top / 2f, z + 0.015f), new Vector3(x1 - x0 - 0.08f, top - 0.04f, 0.03f));
            parts.Box(m.Baseboard, new Vector3(x0 + 0.02f, top / 2f, z + 0.02f), new Vector3(0.04f, top, 0.04f));
            parts.Box(m.Baseboard, new Vector3(x1 - 0.02f, top / 2f, z + 0.02f), new Vector3(0.04f, top, 0.04f));
            parts.Box(m.Baseboard, new Vector3((x0 + x1) / 2f, top - 0.02f, z + 0.02f), new Vector3(x1 - x0, 0.04f, 0.04f));
            parts.Rod(m.Stainless, new Vector3(x1 - 0.12f, 1.0f, z + 0.03f), new Vector3(x1 - 0.12f, 1.0f, z + 0.08f), 0.009f, 8);
            parts.Rod(m.Stainless, new Vector3(x1 - 0.12f, 1.0f, z + 0.08f), new Vector3(x1 - 0.25f, 1.0f, z + 0.08f), 0.009f, 8);
            // 禮盒架和門之間、門和東牆之間的牆面的踢腳
            parts.Box(m.Baseboard, new Vector3((S.SweetsShelfB.XMax + x0) / 2f, 0.04f, z + 0.006f), new Vector3(x0 - S.SweetsShelfB.XMax, 0.08f, 0.012f));
            parts.Box(m.Baseboard, new Vector3((x1 + S.HalfWidth) / 2f, 0.04f, z + 0.006f), new Vector3(S.HalfWidth - x1, 0.08f, 0.012f));
        }
    }
}
