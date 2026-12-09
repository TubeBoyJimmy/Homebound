using UnityEngine;
using S = Homebound.Runtime.Locations.CafeSpec;
using P = Homebound.Runtime.Locations.CafeProps;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 咖啡廳的吧台（東側，L 形）：靠入口轉角的糕點展示櫃、面向東牆座位區的南段、面向主走道的西段
    /// （收銀、兩台義式咖啡機、兩台磨豆機、手沖區）、靠東牆的後櫃（水槽、小烤箱）、牆上的層架和菜單板、員工進出的矮門。
    /// <para>
    /// 下一批要做「站進吧台操作咖啡器材」：檯面（高 0.90、深 0.72）和吧台後面的工作走道（<see cref="CafeSpec.CounterWorkArea"/>，
    /// 淨寬 0.95，地板上不放任何東西）照交辦指定的尺寸留好。咖啡機和磨豆機這一版只是簡單的箱形佔位，之後會整台換掉。
    /// </para>
    /// 沒有店員；這一版吧台裡面不能進去。沒有任何酒類：器具只有咖啡機、磨豆機、手沖壺、杯子、罐子、糕點。
    /// 外觀合併進網格；每一段有一個不可見的碰撞體，名字和 <see cref="CafeSpec.Footprint"/> 一致。
    /// </summary>
    public static class CafeCounter
    {
        const float Kick = 0.09f;
        const float Slab = 0.04f;
        const float Overhang = 0.03f;

        public static void Build(ApartmentParts parts, CafeLathe lathe, CafeMaterials m, Transform solids, System.Random random)
        {
            BuildShowcase(parts, m, solids, random);
            BuildSouthCounter(parts, lathe, m, solids, random);
            BuildWestCounter(parts, lathe, m, solids);
            BuildBackCounter(parts, lathe, m, solids, random);
            BuildGate(parts, m, solids);
        }

        // ---- 糕點展示櫃 ----

        /// <summary>
        /// 對面式的糕點櫃：下半是木頭的櫃身，上半是玻璃（正面、兩端），裡面兩層，暖白的燈條。
        /// 正面朝主走道（−X），南端的玻璃朝入口；員工那一側（+X）是不鏽鋼的拉門。
        /// </summary>
        static void BuildShowcase(ApartmentParts parts, CafeMaterials m, Transform solids, System.Random random)
        {
            S.Footprint f = S.Showcase;
            float x0 = f.XMin, x1 = f.XMax, z0 = f.ZMin, z1 = f.ZMax;
            float xMid = (x0 + x1) / 2f, zMid = (z0 + z1) / 2f;
            const float deck = 0.58f;
            float top = f.Height;
            const float post = 0.025f;

            parts.Box(m.Dark, new Vector3(xMid + 0.02f, Kick / 2f, zMid), new Vector3(f.SizeX - 0.04f, Kick, f.SizeZ - 0.04f));
            parts.Box(m.CounterWood, new Vector3(xMid, (Kick + deck - 0.02f) / 2f, zMid), new Vector3(f.SizeX, deck - 0.02f - Kick, f.SizeZ));
            // 櫃身正面的直條（和吧台一樣的分割）
            for (float z = z0 + 0.30f; z < z1 - 0.05f; z += 0.30f)
                parts.Box(m.Dark, new Vector3(x0 - 0.001f, (Kick + deck - 0.02f) / 2f, z), new Vector3(0.002f, deck - 0.02f - Kick, 0.004f));
            // 白色的底板（糕點放在上面）、中間的層板
            parts.Box(m.Ceramic, new Vector3(xMid, deck - 0.01f, zMid), new Vector3(f.SizeX, 0.02f, f.SizeZ));
            const float shelf = 0.84f;
            parts.Box(m.Ceramic, new Vector3(xMid + 0.05f, shelf - 0.005f, zMid), new Vector3(f.SizeX - 0.16f, 0.01f, f.SizeZ - 0.06f));
            // 四個角的細柱、頂框
            foreach (float x in new[] { x0 + post / 2f, x1 - post / 2f })
                foreach (float z in new[] { z0 + post / 2f, z1 - post / 2f })
                    parts.Box(m.Stainless, new Vector3(x, (deck + top) / 2f, z), new Vector3(post, top - deck, post));
            parts.Box(m.Stainless, new Vector3(xMid, top - 0.02f, zMid), new Vector3(f.SizeX, 0.04f, f.SizeZ));
            // 員工那一側（+X）是不鏽鋼的拉門
            parts.Box(m.Stainless, new Vector3(x1 - 0.006f, (deck + top - 0.04f) / 2f, zMid), new Vector3(0.012f, top - 0.04f - deck, f.SizeZ - 2f * post));
            // 玻璃：正面、兩端
            parts.Box(m.ShowcaseGlass, new Vector3(x0 + 0.004f, (deck + top - 0.04f) / 2f, zMid), new Vector3(0.006f, top - 0.04f - deck, f.SizeZ - 2f * post));
            foreach (float z in new[] { z0 + 0.004f, z1 - 0.004f })
                parts.Box(m.ShowcaseGlass, new Vector3(xMid, (deck + top - 0.04f) / 2f, z), new Vector3(f.SizeX - 2f * post, top - 0.04f - deck, 0.006f));
            // 燈條：頂框底下、層板前緣底下
            parts.Box(m.ShowcaseGlow, new Vector3(x0 + 0.06f, top - 0.045f, zMid), new Vector3(0.03f, 0.008f, f.SizeZ - 0.10f));
            parts.Box(m.ShowcaseGlow, new Vector3(x0 + 0.14f, shelf - 0.014f, zMid), new Vector3(0.02f, 0.006f, f.SizeZ - 0.12f));
            ApartmentParts.Solid(solids, f.Name, f.Center, f.Size);

            // 下層：三個整個的蛋糕、前排的小塔、一條瑞士捲
            int[][] cakes = { new[] { P.Cream, P.White, P.Berry }, new[] { P.DarkCoffee, P.Coffee, P.Cream }, new[] { P.Mustard, P.Cream, P.Orange } };
            for (int i = 0; i < cakes.Length; i++)
                P.WholeCake(parts, m, new Vector3(xMid + 0.07f, deck, z0 + 0.20f + i * 0.30f), cakes[i][0], cakes[i][1], cakes[i][2]);
            P.RollCake(parts, m, new Vector3(xMid + 0.07f, deck, z0 + 1.06f), Vector3.forward, P.Khaki);
            int[] fillings = { P.Berry, P.Yellow, P.DarkCoffee, P.Orange, P.Berry, P.Cream, P.Yellow, P.DarkCoffee, P.Orange, P.Berry };
            for (int i = 0; i < fillings.Length; i++)
                P.Tart(parts, m, new Vector3(x0 + 0.10f, deck, z0 + 0.12f + i * 0.106f), fillings[i]);
            // 上層：一排切片蛋糕
            int[][] slices = { new[] { P.Cream, P.Berry }, new[] { P.DarkCoffee, P.Cream }, new[] { P.Mustard, P.White }, new[] { P.Khaki, P.DarkCoffee } };
            for (int i = 0; i < 8; i++)
            {
                int[] s = slices[i % slices.Length];
                P.CakeSlice(parts, m, new Vector3(xMid + 0.07f, shelf, z0 + 0.13f + i * 0.135f), 90f + (float)(random.NextDouble() - 0.5) * 12f, s[0], s[1]);
            }
        }

        // ---- 吧台的櫃身 ----

        /// <summary>
        /// 一段吧台的櫃身：深色踢腳、木頭的面板（客人那一面有直條的分割）、石紋的檯面（客人那一側多伸出 3 公分）。
        /// customer 是客人那一側的方向（單位向量，和座標軸平行）。
        /// </summary>
        static void CounterBlock(ApartmentParts parts, CafeMaterials m, Transform solids, S.Footprint f, Vector3 customer)
        {
            float xMid = (f.XMin + f.XMax) / 2f, zMid = (f.ZMin + f.ZMax) / 2f;
            float top = f.Height;
            Vector3 inset = -customer * 0.02f;
            parts.Box(m.Dark, new Vector3(xMid, Kick / 2f, zMid) + inset, new Vector3(f.SizeX - 0.04f * Mathf.Abs(customer.x), Kick, f.SizeZ - 0.04f * Mathf.Abs(customer.z)));
            parts.Box(m.CounterWood, new Vector3(xMid, (Kick + top - Slab) / 2f, zMid), new Vector3(f.SizeX, top - Slab - Kick, f.SizeZ));
            Vector3 over = customer * (Overhang / 2f);
            parts.Box(m.CounterTop, new Vector3(xMid, top - Slab / 2f, zMid) + over,
                new Vector3(f.SizeX + Overhang * Mathf.Abs(customer.x), Slab, f.SizeZ + Overhang * Mathf.Abs(customer.z)));
            // 面板的直條：每 0.30 公尺一條
            bool alongZ = Mathf.Abs(customer.x) > 0.5f;
            float from = alongZ ? f.ZMin : f.XMin, to = alongZ ? f.ZMax : f.XMax;
            float face = alongZ ? (customer.x < 0f ? f.XMin : f.XMax) : (customer.z < 0f ? f.ZMin : f.ZMax);
            for (float a = from + 0.30f; a < to - 0.05f; a += 0.30f)
            {
                Vector3 c = alongZ ? new Vector3(face + customer.x * 0.001f, (Kick + top - Slab) / 2f, a) : new Vector3(a, (Kick + top - Slab) / 2f, face + customer.z * 0.001f);
                Vector3 size = alongZ ? new Vector3(0.002f, top - Slab - Kick, 0.004f) : new Vector3(0.004f, top - Slab - Kick, 0.002f);
                parts.Box(m.Dark, c, size);
            }
            ApartmentParts.Solid(solids, f.Name, f.Center, f.Size);
        }

        /// <summary>南段（面向東牆的座位區）：檯面上放咖啡豆的罐子、倒扣的杯子、水壺和水杯、一小盆植物。</summary>
        static void BuildSouthCounter(ApartmentParts parts, CafeLathe lathe, CafeMaterials m, Transform solids, System.Random random)
        {
            S.Footprint f = S.CounterSouth;
            CounterBlock(parts, m, solids, f, Vector3.back);
            float y = f.Height;
            float z = (f.ZMin + f.ZMax) / 2f;
            int[] colors = { P.DarkGreen, P.Mustard, P.DarkRed, P.Navy };
            for (int i = 0; i < colors.Length; i++)
                P.Canister(parts, m, new Vector3(f.XMin + 0.22f + i * 0.17f, y, z - 0.12f), 0.062f, 0.15f + 0.02f * (i % 2), colors[i]);
            // 自助的水：不鏽鋼的水壺（把手朝吧台裡面）和直筒水杯
            var pitcher = new Vector3(f.XMin + 1.02f, y, z - 0.08f);
            lathe.Add(m.Stainless, pitcher, new[]
            {
                new Vector2(0.060f, 0f), new Vector2(0.064f, 0.02f), new Vector2(0.056f, 0.20f), new Vector2(0.060f, 0.23f),
            }, 18, inside: true, capBottom: true);
            parts.Rod(m.Stainless, pitcher + new Vector3(0f, 0.19f, 0.058f), pitcher + new Vector3(0f, 0.16f, 0.105f), 0.007f, 8);
            parts.Rod(m.Stainless, pitcher + new Vector3(0f, 0.16f, 0.105f), pitcher + new Vector3(0f, 0.06f, 0.095f), 0.007f, 8);
            for (int i = 0; i < 6; i++)
                P.Tumbler(parts, m, new Vector3(f.XMin + 1.16f + (i % 3) * 0.075f, y, z - 0.20f + (i / 3) * 0.08f));
            P.Pot(parts, lathe, m, new Vector3(f.XMax - 0.22f, y, z - 0.06f), 0.085f, 0.13f, m.Ceramic);
            P.Leaves(parts, m, random, new Vector3(f.XMax - 0.22f, y + 0.10f, z - 0.06f), 9, 0.22f, 0.40f, 22f, 0.04f);
            // 吧台裡面那一側：倒扣的杯子、一疊盤子
            P.CupStack(parts, m, new Vector3(f.XMin + 0.50f, y, z + 0.20f), 3);
            P.CupStack(parts, m, new Vector3(f.XMin + 0.60f, y, z + 0.20f), 2);
            P.PlateStack(parts, m, new Vector3(f.XMin + 0.82f, y, z + 0.18f), 7);
        }

        /// <summary>
        /// 西段（面向主走道）：南端是收銀（斜放的平板、取餐的托盤），中間是兩台義式咖啡機和兩台磨豆機的佔位，北端是手沖區。
        /// 器材的正面朝吧台裡面（+X），客人看到的是器材的背面。
        /// </summary>
        static void BuildWestCounter(ApartmentParts parts, CafeLathe lathe, CafeMaterials m, Transform solids)
        {
            S.Footprint f = S.CounterWest;
            CounterBlock(parts, m, solids, f, Vector3.left);
            float y = f.Height;
            float x = (f.XMin + f.XMax) / 2f;

            // 收銀：斜放的平板（面向吧台裡面，螢幕沒亮，沒有任何字）
            float registerZ = (S.RegisterFromZ + S.RegisterToZ) / 2f;
            var register = new Vector3(f.XMax - 0.20f, y, registerZ + 0.08f);
            parts.Box(m.Black, register + Vector3.up * 0.008f, new Vector3(0.16f, 0.016f, 0.14f));
            parts.Box(m.Black, register + new Vector3(-0.02f, 0.07f, 0f), new Vector3(0.02f, 0.12f, 0.03f), Quaternion.Euler(0f, 0f, -20f));
            Quaternion tilt = Quaternion.Euler(0f, 0f, -62f);
            parts.Box(m.Black, register + new Vector3(0.005f, 0.15f, 0f), new Vector3(0.20f, 0.012f, 0.27f), tilt);
            parts.Box(m.Dark, register + new Vector3(0.005f, 0.15f, 0f) + tilt * new Vector3(0f, 0.0065f, 0f), new Vector3(0.18f, 0.001f, 0.25f), tilt);
            // 客人那一側：木托盤上兩杯咖啡（取餐）、一小疊紙巾
            var tray = new Vector3(f.XMin + 0.19f, y, registerZ + 0.04f);
            parts.Box(m.TableTop, tray + Vector3.up * 0.008f, new Vector3(0.24f, 0.016f, 0.34f));
            P.CupAndSaucer(parts, m, tray + new Vector3(0f, 0.016f, -0.08f), 200f);
            P.CupAndSaucer(parts, m, tray + new Vector3(0f, 0.016f, 0.08f), 160f);
            parts.Box(m.Paper, new Vector3(f.XMin + 0.40f, y + 0.02f, S.RegisterFromZ + 0.09f), new Vector3(0.11f, 0.04f, 0.11f));

            // 器材的佔位
            foreach (S.Equipment e in S.CounterEquipment)
            {
                var p = new Vector3(x, y, e.CenterZ);
                if (e.IsGrinder) GrinderPlaceholder(parts, lathe, m, p, e);
                else EspressoPlaceholder(parts, m, p, e);
            }

            // 手沖區：手沖架、手沖壺、一個咖啡豆罐
            float pourZ = (S.PourOverFromZ + S.PourOverToZ) / 2f;
            P.PourOverStand(parts, lathe, m, new Vector3(x + 0.04f, y, pourZ - 0.06f), Vector3.forward);
            P.Kettle(parts, lathe, m, new Vector3(x + 0.18f, y, S.PourOverToZ - 0.10f), 235f);
            P.Canister(parts, m, new Vector3(f.XMin + 0.14f, y, pourZ + 0.12f), 0.055f, 0.14f, P.DarkGreen);
        }

        /// <summary>
        /// 義式咖啡機的佔位（下一批會整台換掉）：不鏽鋼的箱形機身（店員那一側上面往前伸、下面是滴水盤）、兩個沖煮頭和把手、
        /// 頂上的溫杯架和幾個杯子。p 是機身底面的中心；正面朝 +X。沒有任何文字、標誌。
        /// </summary>
        static void EspressoPlaceholder(ApartmentParts parts, CafeMaterials m, Vector3 p, S.Equipment e)
        {
            float w = e.Width, d = e.Depth, h = e.Height;
            float front = p.x + d / 2f;
            float back = p.x - d / 2f;
            const float baseH = 0.10f;
            const float hood = 0.14f;
            // 底座（含滴水盤）、後半的機身、頂蓋
            parts.Box(m.Stainless, new Vector3(p.x, p.y + 0.02f + baseH / 2f, p.z), new Vector3(d, baseH, w));
            parts.Box(m.Black, new Vector3(front - 0.13f, p.y + 0.02f + baseH + 0.001f, p.z), new Vector3(0.22f, 0.002f, w - 0.12f));
            parts.Box(m.Stainless, new Vector3(back + (d - 0.26f) / 2f, p.y + (0.02f + baseH + h - hood) / 2f, p.z), new Vector3(d - 0.26f, h - hood - baseH - 0.02f, w));
            parts.Box(m.Stainless, new Vector3(p.x, p.y + h - hood / 2f, p.z), new Vector3(d, hood, w));
            foreach (float s in new[] { -1f, 1f })
                parts.Box(m.Black, new Vector3(p.x - 0.02f, p.y + (0.02f + h) / 2f, p.z + s * (w / 2f + 0.001f)), new Vector3(d - 0.08f, h - 0.04f, 0.012f));
            // 客人看到的背面：一條深色的飾條
            parts.Box(m.Dark, new Vector3(back - 0.001f, p.y + h * 0.55f, p.z), new Vector3(0.002f, 0.05f, w - 0.10f));
            // 沖煮頭和把手（朝店員）
            foreach (float s in new[] { -1f, 1f })
            {
                var head = new Vector3(front - 0.12f, p.y + h - hood, p.z + s * 0.19f);
                parts.Rod(m.Chrome, head, head + Vector3.down * 0.06f, 0.034f, 14);
                parts.Disc(m.Chrome, head + Vector3.down * 0.075f, Vector3.up, 0.038f, 0.03f, 14);
                parts.Rod(m.Black, head + new Vector3(0.03f, -0.075f, 0f), head + new Vector3(0.17f, -0.09f, 0f), 0.013f, 8);
            }
            // 頂上的溫杯架和杯子
            float topY = p.y + h;
            foreach (float s in new[] { -1f, 1f })
                parts.Rod(m.Chrome, new Vector3(back + 0.02f, topY + 0.03f, p.z + s * (w / 2f - 0.02f)), new Vector3(front - 0.02f, topY + 0.03f, p.z + s * (w / 2f - 0.02f)), 0.005f, 6);
            parts.Rod(m.Chrome, new Vector3(back + 0.02f, topY + 0.03f, p.z - w / 2f + 0.02f), new Vector3(back + 0.02f, topY + 0.03f, p.z + w / 2f - 0.02f), 0.005f, 6);
            for (int col = 0; col < 5; col++)
                P.CupStack(parts, m, new Vector3(p.x - 0.08f + (col % 2) * 0.12f, topY, p.z - w / 2f + 0.12f + col * 0.145f), 1 + col % 2);
        }

        /// <summary>
        /// 磨豆機的佔位（下一批會整台換掉）：黑色的箱形機身、上面半透明的豆槽、店員那一側的出粉口。p 是底面的中心；正面朝 +X。
        /// </summary>
        static void GrinderPlaceholder(ApartmentParts parts, CafeLathe lathe, CafeMaterials m, Vector3 p, S.Equipment e)
        {
            float w = e.Width, d = e.Depth, h = e.Height;
            float body = h * 0.56f;
            const float bodyDepth = 0.26f;
            float bx = p.x - d / 2f + bodyDepth / 2f + 0.02f;
            parts.Box(m.Black, new Vector3(bx, p.y + body / 2f, p.z), new Vector3(bodyDepth, body, w - 0.02f));
            parts.Box(m.Black, new Vector3(p.x + d / 2f - 0.07f, p.y + 0.012f, p.z), new Vector3(0.14f, 0.024f, w - 0.06f));
            parts.Box(m.Chrome, new Vector3(bx + bodyDepth / 2f + 0.03f, p.y + body - 0.10f, p.z), new Vector3(0.06f, 0.04f, 0.05f));
            float hopper = h - body - 0.02f;
            float r = Mathf.Min(w / 2f - 0.02f, 0.10f);
            lathe.Add(m.HopperGlass, new Vector3(bx, p.y + body, p.z), new[]
            {
                new Vector2(r * 0.5f, 0f), new Vector2(r, hopper * 0.45f), new Vector2(r, hopper),
            }, 16, capBottom: true);
            parts.Disc(m.Black, new Vector3(bx, p.y + h - 0.01f, p.z), Vector3.up, r + 0.004f, 0.02f, 16);
        }

        // ---- 後櫃 ----

        /// <summary>
        /// 後櫃（靠東牆）：櫃門、不鏽鋼的檯面；上面是水槽和水龍頭、小烤箱、托盤和杯子；牆上貼白色的小磁磚，
        /// 一層木頭的層架（杯子、罐子、手沖壺、盆栽），最上面是菜單板（只有線條和色塊）。
        /// </summary>
        static void BuildBackCounter(ApartmentParts parts, CafeLathe lathe, CafeMaterials m, Transform solids, System.Random random)
        {
            S.Footprint f = S.BackCounter;
            float front = f.XMin;
            float wall = S.HalfWidth;
            float top = f.Height;
            float zMid = (f.ZMin + f.ZMax) / 2f, xMid = (f.XMin + f.XMax) / 2f;
            parts.Box(m.Dark, new Vector3(xMid + 0.02f, Kick / 2f, zMid), new Vector3(f.SizeX - 0.04f, Kick, f.SizeZ));
            parts.Box(m.CounterWood, new Vector3(xMid, (Kick + top - 0.03f) / 2f, zMid), new Vector3(f.SizeX, top - 0.03f - Kick, f.SizeZ));
            parts.Box(m.Stainless, new Vector3(xMid - 0.01f, top - 0.015f, zMid), new Vector3(f.SizeX + 0.02f, 0.03f, f.SizeZ));
            // 櫃門的縫和把手
            for (float z = f.ZMin + 0.5f; z < f.ZMax - 0.2f; z += 0.5f)
            {
                parts.Box(m.Dark, new Vector3(front - 0.001f, (Kick + top - 0.03f) / 2f, z), new Vector3(0.002f, top - 0.03f - Kick, 0.004f));
                parts.Rod(m.Brass, new Vector3(front - 0.014f, 0.60f, z - 0.07f), new Vector3(front - 0.014f, 0.72f, z - 0.07f), 0.006f, 8);
            }
            ApartmentParts.Solid(solids, f.Name, f.Center, f.Size);

            // 牆上的磁磚（檯面到層架）
            const float shelfY = 1.52f;
            parts.Box(m.Tile, new Vector3(wall - 0.006f, (top + shelfY) / 2f, zMid), new Vector3(0.012f, shelfY - top, f.SizeZ));

            // 水槽和水龍頭
            float sz0 = f.ZMin + 0.50f, sz1 = f.ZMin + 1.00f, sx0 = front + 0.08f, sx1 = wall - 0.12f;
            parts.Box(m.Dark, new Vector3((sx0 + sx1) / 2f, top + 0.0005f, (sz0 + sz1) / 2f), new Vector3(sx1 - sx0, 0.001f, sz1 - sz0));
            parts.Box(m.Stainless, new Vector3((sx0 + sx1) / 2f, top + 0.004f, sz0 - 0.008f), new Vector3(sx1 - sx0 + 0.032f, 0.008f, 0.016f));
            parts.Box(m.Stainless, new Vector3((sx0 + sx1) / 2f, top + 0.004f, sz1 + 0.008f), new Vector3(sx1 - sx0 + 0.032f, 0.008f, 0.016f));
            parts.Box(m.Stainless, new Vector3(sx0 - 0.008f, top + 0.004f, (sz0 + sz1) / 2f), new Vector3(0.016f, 0.008f, sz1 - sz0));
            parts.Box(m.Stainless, new Vector3(sx1 + 0.008f, top + 0.004f, (sz0 + sz1) / 2f), new Vector3(0.016f, 0.008f, sz1 - sz0));
            var tap = new Vector3(wall - 0.07f, top, (sz0 + sz1) / 2f);
            parts.Rod(m.Chrome, tap, tap + Vector3.up * 0.26f, 0.014f, 12);
            parts.Rod(m.Chrome, tap + Vector3.up * 0.25f, tap + new Vector3(-0.18f, 0.25f, 0f), 0.011f, 10);
            parts.Rod(m.Chrome, tap + new Vector3(-0.18f, 0.255f, 0f), tap + new Vector3(-0.18f, 0.20f, 0f), 0.010f, 10);
            parts.Box(m.Chrome, tap + new Vector3(0f, 0.10f, 0.05f), new Vector3(0.014f, 0.014f, 0.08f));
            // 瀝水架上的杯子
            parts.Box(m.Stainless, new Vector3(xMid, top + 0.01f, f.ZMin + 1.32f), new Vector3(0.36f, 0.02f, 0.40f));
            for (int i = 0; i < 4; i++)
                P.CupStack(parts, m, new Vector3(xMid - 0.08f + (i % 2) * 0.16f, top + 0.02f, f.ZMin + 1.22f + (i / 2) * 0.18f), 1);

            // 小烤箱（烤吐司用）：不鏽鋼的箱子、深色的玻璃門、把手和兩個旋鈕
            var oven = new Vector3(xMid + 0.03f, top, f.ZMin + 2.10f);
            parts.Box(m.Stainless, oven + Vector3.up * 0.15f, new Vector3(0.36f, 0.26f, 0.46f));
            foreach (float s in new[] { -1f, 1f })
                parts.Box(m.Black, oven + new Vector3(0f, 0.01f, s * 0.19f), new Vector3(0.30f, 0.02f, 0.03f));
            parts.Box(m.Dark, oven + new Vector3(-0.181f, 0.15f, -0.05f), new Vector3(0.002f, 0.18f, 0.30f));
            parts.Rod(m.Chrome, oven + new Vector3(-0.20f, 0.245f, -0.18f), oven + new Vector3(-0.20f, 0.245f, 0.08f), 0.007f, 8);
            foreach (float y in new[] { 0.10f, 0.19f })
                parts.Disc(m.Black, oven + new Vector3(-0.184f, y, 0.17f), Vector3.left, 0.018f, 0.008f, 12);
            // 托盤、糖罐、備用的咖啡豆罐
            parts.Box(m.TableTop, new Vector3(xMid, top + 0.008f, f.ZMin + 2.86f), new Vector3(0.30f, 0.016f, 0.42f));
            P.CupAndSaucer(parts, m, new Vector3(xMid - 0.02f, top + 0.016f, f.ZMin + 2.76f), 210f, filled: false);
            P.CupAndSaucer(parts, m, new Vector3(xMid + 0.02f, top + 0.016f, f.ZMin + 2.95f), 150f, filled: false);
            int[] jars = { P.Khaki, P.Coffee, P.Cream };
            for (int i = 0; i < jars.Length; i++)
                P.Canister(parts, m, new Vector3(wall - 0.14f, top, f.ZMin + 3.40f + i * 0.16f), 0.058f, 0.16f, jars[i]);
            // 熱水壺（不鏽鋼）
            lathe.Add(m.Stainless, new Vector3(xMid, top, f.ZMin + 4.20f), new[]
            {
                new Vector2(0.085f, 0f), new Vector2(0.090f, 0.03f), new Vector2(0.080f, 0.20f), new Vector2(0.060f, 0.24f),
            }, 18, capBottom: true, capTop: true);
            parts.Disc(m.Black, new Vector3(xMid, top + 0.25f, f.ZMin + 4.20f), Vector3.up, 0.02f, 0.02f, 10);
            parts.Box(m.Black, new Vector3(xMid - 0.10f, top + 0.14f, f.ZMin + 4.20f), new Vector3(0.025f, 0.14f, 0.03f));

            // 層架：木板和黑色的托架
            const float shelfDepth = 0.26f;
            float sFrom = f.ZMin + 0.12f, sTo = f.ZMax - 0.16f;
            parts.Box(m.TableTop, new Vector3(wall - shelfDepth / 2f, shelfY + 0.015f, (sFrom + sTo) / 2f), new Vector3(shelfDepth, 0.03f, sTo - sFrom));
            const int brackets = 6;
            for (int i = 0; i < brackets; i++)
            {
                float z = Mathf.Lerp(sFrom + 0.12f, sTo - 0.12f, i / (brackets - 1f));
                parts.Box(m.Iron, new Vector3(wall - 0.012f, shelfY - 0.09f, z), new Vector3(0.024f, 0.18f, 0.02f));
                parts.Box(m.Iron, new Vector3(wall - shelfDepth / 2f, shelfY - 0.008f, z), new Vector3(shelfDepth - 0.02f, 0.016f, 0.02f));
            }
            float sy = shelfY + 0.03f;
            float sx = wall - shelfDepth / 2f;
            // 層架上：倒扣的杯子、罐子、手沖壺、盤子、盆栽
            for (int i = 0; i < 8; i++) P.CupStack(parts, m, new Vector3(sx + (i % 2 == 0 ? -0.03f : 0.05f), sy, sFrom + 0.14f + i * 0.095f), 1 + (i % 2));
            int[] colors = { P.Mustard, P.DarkGreen, P.Cream, P.DarkRed, P.Khaki, P.Navy };
            for (int i = 0; i < colors.Length; i++)
                P.Canister(parts, m, new Vector3(sx, sy, sFrom + 1.06f + i * 0.15f), 0.055f, 0.13f + 0.025f * (i % 2), colors[i]);
            P.Kettle(parts, lathe, m, new Vector3(sx, sy, sFrom + 2.14f), 250f);
            P.PlateStack(parts, m, new Vector3(sx, sy, sFrom + 2.42f), 6);
            P.PlateStack(parts, m, new Vector3(sx, sy, sFrom + 2.64f), 4, 0.07f);
            P.Pot(parts, lathe, m, new Vector3(sx, sy, sFrom + 2.98f), 0.07f, 0.10f, m.Ceramic);
            P.Leaves(parts, m, random, new Vector3(sx, sy + 0.08f, sFrom + 2.98f), 8, 0.16f, 0.30f, 26f, 0.035f);
            for (int i = 0; i < 6; i++) P.CupStack(parts, m, new Vector3(sx + (i % 2 == 0 ? 0.04f : -0.04f), sy, sFrom + 3.30f + i * 0.095f), 2 - (i % 2));
            P.Pot(parts, lathe, m, new Vector3(sx, sy, sTo - 0.16f), 0.07f, 0.10f, m.Ceramic);
            P.Leaves(parts, m, random, new Vector3(sx, sy + 0.08f, sTo - 0.16f), 8, 0.14f, 0.26f, 30f, 0.035f);

            // 菜單板（層架上方的牆上）：木框、只有線條和色塊
            const float boardW = 1.20f, boardH = 0.60f, boardY = 2.08f;
            float boardZ = (S.CounterWest.ZMin + S.CounterWest.ZMax) / 2f - 0.6f;
            parts.Box(m.PictureFrame, new Vector3(wall - 0.011f, boardY, boardZ), new Vector3(0.022f, boardH + 0.07f, boardW + 0.07f));
            parts.Quad(m.MenuBoard, new Vector3(wall - 0.0225f, boardY, boardZ), Vector3.left, new Vector2(boardW, boardH), new Rect(0f, 0f, 1f, 1f));
        }

        // ---- 員工進出的矮門 ----

        /// <summary>
        /// 吧台西段北端到北牆之間的木頭矮門（關著）：碰撞體是實心的，這一版從客席走不進吧台。
        /// 下一批要讓玩家進吧台時，把這扇門打開（或拿掉碰撞體），通道是 <see cref="CafeSpec.CounterEntry"/>。
        /// </summary>
        static void BuildGate(ApartmentParts parts, CafeMaterials m, Transform solids)
        {
            S.Footprint f = S.StaffGate;
            float x = (f.XMin + f.XMax) / 2f;
            float zMid = (f.ZMin + f.ZMax) / 2f;
            parts.Box(m.CounterWood, new Vector3(x, (0.12f + f.Height) / 2f, zMid), new Vector3(0.035f, f.Height - 0.12f, f.SizeZ - 0.04f));
            parts.Box(m.CounterTop, new Vector3(x, f.Height + 0.01f, zMid), new Vector3(0.09f, 0.02f, f.SizeZ - 0.02f));
            parts.Box(m.Brass, new Vector3(x - 0.02f, 0.5f, f.ZMax - 0.03f), new Vector3(0.012f, 0.08f, 0.03f));
            parts.Box(m.Brass, new Vector3(x - 0.02f, 0.8f, f.ZMax - 0.03f), new Vector3(0.012f, 0.08f, 0.03f));
            ApartmentParts.Solid(solids, f.Name, f.Center, f.Size);
        }
    }
}
