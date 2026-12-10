using UnityEngine;
using Homebound.Runtime.Interactables;
using S = Homebound.Runtime.Locations.CafeSpec;
using P = Homebound.Runtime.Locations.CafeProps;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 咖啡廳的吧台（東側，L 形）：靠入口轉角的糕點展示櫃、面向東牆座位區的南段、面向主走道的西段
    /// （收銀、兩台義式咖啡機、兩台磨豆機、手沖區）、靠東牆的後櫃（水槽、小烤箱）、牆上的層架和菜單板、員工進出的矮門。
    /// <para>
    /// 第 2 版（M5 第五批）：西段的檯面（高 0.90、深 0.72）整段是咖啡吧台的器材和工具（<see cref="CafeBar"/> 建的，這裡不做）；
    /// 吧台後面的工作走道（<see cref="CafeSpec.CounterWorkArea"/>，淨寬 0.95）地板上不放任何東西，借吧台時走得進去。
    /// </para>
    /// 沒有店員；吧台裡面平常不能進去，借吧台時矮門會打開（CafeBar）。沒有任何酒類：器具只有咖啡機、磨豆機、手沖壺、杯子、罐子、糕點。
    /// 外觀合併進網格；每一段有一個不可見的碰撞體，名字和 <see cref="CafeSpec.Footprint"/> 一致。
    /// </summary>
    public static class CafeCounter
    {
        const float Kick = 0.09f;
        const float Slab = 0.04f;
        const float Overhang = 0.03f;

        public static void Build(ApartmentParts parts, CafeLathe lathe, CafeMaterials m, Transform solids, Transform seats, System.Random random)
        {
            BuildShowcase(parts, m, solids, random);
            BuildSouthCounter(parts, lathe, m, solids, random);
            BuildWestCounter(parts, lathe, m, solids);
            BuildBackCounter(parts, lathe, m, solids, random);
            BuildBarStools(parts, m, seats);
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
                P.Canister(parts, m, new Vector3(f.XMin + 0.46f + i * 0.14f, y, z - 0.18f), 0.058f, 0.15f + 0.02f * (i % 2), colors[i]);
            BuildRegister(parts, m);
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
        /// 西段（面向主走道）：整段檯面留給咖啡吧台的器材和工具（第 2 版，由 <see cref="CafeBar"/> 用 Barista.BarBench 建；
        /// 器材的正面朝吧台裡面，客人看到的是器材的背面）。這裡只做櫃身，和客人那一面吧台椅腳邊的腳踏桿。
        /// </summary>
        static void BuildWestCounter(ApartmentParts parts, CafeLathe lathe, CafeMaterials m, Transform solids)
        {
            S.Footprint f = S.CounterWest;
            CounterBlock(parts, m, solids, f, Vector3.left);

            // 腳踏桿：沿著兩張吧台椅那一段，頂面的高度就是她坐著時腳底的高度
            float x = f.XMin - S.BarFootrestFromCounter;
            float y = S.BarFootrestHeight - S.BarFootrestRadius;
            float from = S.PlayerBarStool.z - 0.32f;
            float to = Mathf.Min(S.HeroineBarStool.z + 0.32f, f.ZMax - 0.03f);
            parts.Rod(m.Brass, new Vector3(x, y, from), new Vector3(x, y, to), S.BarFootrestRadius, 10);
            foreach (float z in new[] { from + 0.06f, (from + to) / 2f, to - 0.06f })
                parts.Rod(m.Brass, new Vector3(x, y, z), new Vector3(f.XMin, y, z), 0.008f, 8);
        }

        /// <summary>
        /// 收銀（第 2 版搬到南段靠糕點櫃的那一頭）：斜放的平板，面向吧台裡面（+Z），螢幕沒亮、沒有任何字；
        /// 客人那一側是木托盤上的兩杯咖啡（取餐）和一小疊紙巾。
        /// </summary>
        static void BuildRegister(ApartmentParts parts, CafeMaterials m)
        {
            Vector3 register = S.RegisterPosition;
            // 原本的零件是面向 +X 做的：整組轉到面向 +Z
            Quaternion turn = Quaternion.Euler(0f, -90f, 0f);
            parts.Box(m.Black, register + Vector3.up * 0.008f, new Vector3(0.14f, 0.016f, 0.16f));
            parts.Box(m.Black, register + turn * new Vector3(-0.02f, 0.07f, 0f), new Vector3(0.02f, 0.12f, 0.03f), turn * Quaternion.Euler(0f, 0f, -20f));
            Quaternion tilt = turn * Quaternion.Euler(0f, 0f, -62f);
            parts.Box(m.Black, register + turn * new Vector3(0.005f, 0.15f, 0f), new Vector3(0.20f, 0.012f, 0.27f), tilt);
            parts.Box(m.Dark, register + turn * new Vector3(0.005f, 0.15f, 0f) + tilt * new Vector3(0f, 0.0065f, 0f), new Vector3(0.18f, 0.001f, 0.25f), tilt);
            var tray = new Vector3(register.x + 0.02f, register.y, S.CounterSouthZ + 0.17f);
            parts.Box(m.TableTop, tray + Vector3.up * 0.008f, new Vector3(0.34f, 0.016f, 0.24f));
            P.CupAndSaucer(parts, m, tray + new Vector3(-0.08f, 0.016f, 0f), 110f);
            P.CupAndSaucer(parts, m, tray + new Vector3(0.08f, 0.016f, 0f), 70f);
            parts.Box(m.Paper, new Vector3(register.x + 0.27f, register.y + 0.02f, S.CounterSouthZ + 0.12f), new Vector3(0.11f, 0.04f, 0.11f));
        }

        // ---- 吧台椅 ----

        /// <summary>
        /// 兩張吧台椅（客人那一面、手沖區的對面）：圓形的皮面座墊（SeatSpot，座面高 <see cref="CafeSpec.BarStoolSeatHeight"/>）、
        /// 一支中柱、圓盤底座。面向吧台（+X）；站起來是往後退到走道上。椅腳很細，不做碰撞體（座墊自己有）。
        /// </summary>
        static void BuildBarStools(ApartmentParts parts, CafeMaterials m, Transform seats)
        {
            var stools = new (string name, Vector3 position)[]
            {
                (S.HeroineBarSeatName, S.HeroineBarStool),
                (S.PlayerBarSeatName, S.PlayerBarStool),
            };
            Quaternion facing = Quaternion.LookRotation(Vector3.right, Vector3.up);
            foreach ((string name, Vector3 p) in stools)
            {
                float seatBottom = S.BarStoolSeatHeight - S.BarStoolSeatThickness;
                parts.Disc(m.Black, new Vector3(p.x, 0.012f, p.z), Vector3.up, 0.19f, 0.024f, 20);
                parts.Rod(m.Chrome, new Vector3(p.x, 0.02f, p.z), new Vector3(p.x, seatBottom, p.z), 0.022f, 10);
                parts.Disc(m.Black, new Vector3(p.x, seatBottom - 0.012f, p.z), Vector3.up, S.BarStoolSeatSize / 2f - 0.02f, 0.024f, 16);
                GameObject cushion = ApartmentParts.Object3D(seats, name, CarMeshes.Cube,
                    new Vector3(p.x, S.BarStoolSeatHeight - S.BarStoolSeatThickness / 2f, p.z),
                    new Vector3(S.BarStoolSeatSize, S.BarStoolSeatThickness, S.BarStoolSeatSize), facing, m.Leather);
                cushion.AddComponent<BoxCollider>();
                // 往後站起來（前面是吧台）；椅面很小，坐在正中間
                cushion.AddComponent<SeatSpot>().Configure(-S.BarStoolStandBack, 0f);
            }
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
            // 櫃門的縫和把手（牛奶冰箱那一格的不鏽鋼門蓋在這上面，見 BuildBackBarPrep）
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

            BuildBackBarPrep(parts, lathe, m, solids.parent);

            // 菜單板（層架上方的牆上）：木框、只有線條和色塊
            const float boardW = 1.20f, boardH = 0.60f, boardY = 2.08f;
            float boardZ = (S.CounterWest.ZMin + S.CounterWest.ZMax) / 2f - 0.6f;
            parts.Box(m.PictureFrame, new Vector3(wall - 0.011f, boardY, boardZ), new Vector3(0.022f, boardH + 0.07f, boardW + 0.07f));
            parts.Quad(m.MenuBoard, new Vector3(wall - 0.0225f, boardY, boardZ), Vector3.left, new Vector2(boardW, boardH), new Rect(0f, 0f, 1f, 1f));
        }

        // ---- 後吧台的備料（第八批 bar1）----

        /// <summary>
        /// 後吧台的備料（使用者 2026-12-10 第 6 點：吧台後方放牛奶、冰塊、輕食……）：牛奶冰箱（檯下冷藏櫃的不鏽鋼門、橫向把手，裡面兩瓶牛奶、布丁、三明治）、
        /// 冰桶和冰勺、可可粉罐和量匙、攪拌匙、一疊工作用的盤子和蛋糕夾、可頌的玻璃罩、倒扣的冰飲玻璃杯。
        /// 這一段只是擺設：每一樣在 <see cref="CafeSpec.BackBarGroupName"/> 底下有一個同名的空物件（位置照 CafeSpec），之後的段落照名字找來做成拿得起來的；
        /// 外觀畫在吧台的網格裡（Barista.BarBackBar）。沒有任何文字、商標。
        /// </summary>
        static void BuildBackBarPrep(ApartmentParts parts, CafeLathe lathe, CafeMaterials m, Transform interior)
        {
            // 外觀不在這裡畫：咖啡廳的大網格是「晚上和開工前一模一樣」檢查的對象（DaytimePlayTests），
            // 備料是吧台的一部分（之後會變成拿得起來的），外觀畫在吧台的網格裡（BarBench 的濾紙架那一組，Barista.BarBackBar）。
            // 這裡只放同名的空物件，讓之後的段落照名字找。
            if (interior == null) return;
            Transform group = ApartmentParts.Group(interior, S.BackBarGroupName);
            void Anchor(string name, Vector3 at, Transform parent = null)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent != null ? parent : group, false);
                go.transform.localPosition = parent != null ? at - parent.localPosition : at;
            }
            var fridge = new GameObject("牛奶冰箱").transform;
            fridge.SetParent(group, false);
            fridge.localPosition = S.MilkFridgeDoor;
            for (int i = 0; i < S.MilkFridgeItems.Length; i++) Anchor(S.MilkFridgeItemNames[i], S.MilkFridgeItems[i], fridge);
            Anchor("冰桶", S.IceBin);
            Anchor("冰勺", S.IceScoop);
            Anchor("可可粉罐", S.CocoaCanister);
            Anchor("量匙", S.CocoaSpoons + new Vector3(0f, 0f, -0.04f));
            Anchor("攪拌匙", S.CocoaSpoons + new Vector3(0f, 0f, 0.03f));
            Anchor("工作用的盤子", S.WorkPlates);
            Anchor("蛋糕夾", S.CakeTongs);
            Anchor("可頌", S.CroissantDome);
            Anchor("冰飲的玻璃杯", S.IcedGlasses);
        }

        // ---- 員工進出的矮門 ----

        /// <summary>
        /// 吧台西段北端到北牆之間的木頭矮門。平常關著（碰撞體是實心的，從客席走不進吧台）；借吧台時由 <see cref="CafeBar"/> 打開：
        /// 整扇門繞著北牆那一端的鉸鏈轉 90 度、貼到北牆上，碰撞體關掉。所以它是獨立的物件，不併進大網格。
        /// 回傳鉸鏈的物件（轉它就是開門）；solid 是門的碰撞體。
        /// </summary>
        public static Transform BuildGate(Transform interior, CafeMaterials m, Transform solids, out Collider solid)
        {
            S.Footprint f = S.StaffGate;
            float x = (f.XMin + f.XMax) / 2f;
            float length = f.SizeZ;
            var hinge = new GameObject("吧台的矮門（鉸鏈）").transform;
            hinge.SetParent(interior, false);
            hinge.localPosition = new Vector3(x, 0f, f.ZMax - 0.01f);
            // 門板從鉸鏈往 −Z 伸出去
            ApartmentParts.Object3D(hinge, "門板", CarMeshes.Cube, new Vector3(0f, (0.12f + f.Height) / 2f, -length / 2f),
                new Vector3(0.035f, f.Height - 0.12f, length - 0.04f), Quaternion.identity, m.CounterWood);
            ApartmentParts.Object3D(hinge, "門板的頂條", CarMeshes.Cube, new Vector3(0f, f.Height + 0.01f, -length / 2f),
                new Vector3(0.09f, 0.02f, length - 0.02f), Quaternion.identity, m.CounterTop);
            foreach (float y in new[] { 0.5f, 0.8f })
                ApartmentParts.Object3D(hinge, "鉸鏈片", CarMeshes.Cube, new Vector3(-0.02f, y, -0.02f), new Vector3(0.012f, 0.08f, 0.03f), Quaternion.identity, m.Brass);
            solid = ApartmentParts.Solid(solids, f.Name, f.Center, f.Size).GetComponent<Collider>();
            return hinge;
        }
    }
}
