using UnityEngine;
using S = Homebound.Runtime.Locations.RestaurantSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 開放式廚房的出菜檯和後面的廚房（只要「從出菜檯看進去像廚房」：不能走進去，東西不用做細，也沒有碰撞體）。
    /// <list type="bullet">
    /// <item>出菜檯：客席那一側是木頭的腰牆和木頭檯面（高 1.05、往客席伸出 0.15），檯面上方是出菜口，廚房那一側吊著三盞保溫燈（發光）。
    /// 碰撞體：伸進客席的那一段叫「出菜檯」、牆裡那一段叫「牆」、出菜口是一片看不見的「出菜口」（準心和鏡頭都過不去）。</item>
    /// <item>廚房：白色磁磚的牆、地磚；北牆一排爐台（四口爐、烤箱、平底煎台）、上面的抽油煙機（底下有燈）、
    /// 爐上的湯鍋、醬汁鍋、平底鍋；左邊的工作台和牆上的層架（盤子、碗、罐子），右邊的冰箱和掛勺子的橫桿；天花板的日光燈（發光）。</item>
    /// </list>
    /// 沒有廚師、沒有店員（這個遊戲沒有店員的角色）；沒有任何像酒的東西。
    /// </summary>
    public static class RestaurantKitchen
    {
        public const string PassOpeningName = "出菜口";

        const float HW = S.HalfWidth;
        const float D = S.Depth;
        const float H = S.CeilingHeight;
        const float KitchenFront = S.KitchenFrontZ;
        /// <summary>廚房的作業台高 0.85（推估，業務用調理台多半 0.80–0.85，摘要）。</summary>
        const float WorkHeight = 0.85f;
        const float TileTop = 1.90f;

        public static void Build(ApartmentParts parts, CafeLathe lathe, RestaurantMaterials m, Transform solids)
        {
            BuildPassCounter(parts, lathe, m, solids);
            BuildRoom(parts, m);
            BuildCookLine(parts, lathe, m);
            BuildPrepAndStorage(parts, lathe, m);
        }

        // ---- 出菜檯 ----

        static void BuildPassCounter(ApartmentParts parts, CafeLathe lathe, RestaurantMaterials m, Transform solids)
        {
            float x0 = S.PassFromX, x1 = S.PassToX;
            float front = S.PassCounter.ZMin;
            float top = S.PassCounterHeight;
            const float slab = 0.04f;
            float cx = (x0 + x1) / 2f, width = x1 - x0;
            // 腰牆（客席那一側是木板）：前面往內縮 2 公分，下面是深色的踢腳
            float wallFront = front + 0.02f;
            parts.Box(m.BenchWood, new Vector3(cx, (top - slab) / 2f, (wallFront + KitchenFront) / 2f), new Vector3(width, top - slab, KitchenFront - wallFront));
            parts.Box(m.Dark, new Vector3(cx, 0.04f, wallFront - 0.004f), new Vector3(width, 0.08f, 0.008f));
            for (float x = x0 + 0.25f; x < x1 - 0.1f; x += 0.50f)
                parts.Box(m.Beam, new Vector3(x, (0.08f + top - slab) / 2f, wallFront - 0.004f), new Vector3(0.04f, top - slab - 0.08f, 0.008f));
            parts.Box(m.Beam, new Vector3(cx, top - slab - 0.03f, wallFront - 0.006f), new Vector3(width, 0.03f, 0.012f));
            // 檯面（木頭，往客席伸出、往廚房伸出）
            float back = KitchenFront + S.PassCounterKitchenDepth;
            parts.Box(m.TableTop, new Vector3(cx, top - slab / 2f, (front + back) / 2f), new Vector3(width + 0.10f, slab, back - front));
            // 碰撞體：伸進客席的那一段（出菜檯）、牆裡那一段（牆）、出菜口（看不見）
            S.Footprint f = S.PassCounter;
            ApartmentParts.Solid(solids, f.Name, f.Center, f.Size);
            ApartmentParts.Solid(solids, RestaurantShell.WallName, new Vector3(cx, top / 2f, (S.DiningDepth + KitchenFront) / 2f),
                new Vector3(width, top, S.PassWallThickness));
            ApartmentParts.Solid(solids, PassOpeningName, new Vector3(cx, (top + S.PassOpeningTop) / 2f, (S.DiningDepth + KitchenFront) / 2f),
                new Vector3(width, S.PassOpeningTop - top, 0.10f));

            // 出菜口的木框（上緣和兩側）
            parts.Box(m.Beam, new Vector3(cx, S.PassOpeningTop + 0.02f, S.DiningDepth - 0.01f), new Vector3(width + 0.10f, 0.06f, 0.03f));
            foreach (float x in new[] { x0, x1 })
                parts.Box(m.Beam, new Vector3(x + (x == x0 ? -0.02f : 0.02f), (top + S.PassOpeningTop) / 2f, S.DiningDepth - 0.01f), new Vector3(0.05f, S.PassOpeningTop - top, 0.03f));

            // 檯面上：一疊乾淨的盤子、叫人的小鈴（黃銅）
            for (int i = 0; i < 5; i++)
                parts.Disc(m.Ceramic, new Vector3(x1 - 0.30f, top + 0.006f + i * 0.010f, S.DiningDepth + 0.08f), Vector3.up, 0.12f, 0.008f, 24);
            lathe.Add(m.Brass, new Vector3(x0 + 0.40f, top, S.DiningDepth - 0.04f), new[]
            {
                new Vector2(0.040f, 0f), new Vector2(0.038f, 0.012f), new Vector2(0.026f, 0.034f), new Vector2(0.006f, 0.046f), new Vector2(0.004f, 0.058f),
            }, 18, capBottom: true, capTop: true);

            // 保溫燈：廚房那一側的不鏽鋼層板，底下吊三盞燈（發光，琥珀色）
            float shelfZ = KitchenFront + 0.16f;
            parts.Box(m.Stainless, new Vector3(cx, 1.86f, shelfZ), new Vector3(width - 0.10f, 0.025f, 0.30f));
            foreach (float x in new[] { x0 + 0.10f, x1 - 0.10f })
                parts.Rod(m.Stainless, new Vector3(x, 1.86f, shelfZ), new Vector3(x, H, shelfZ), 0.010f, 8);
            foreach (float x in new[] { -1.20f, -0.15f, 0.90f })
            {
                var shade = new Vector3(x, 1.66f, shelfZ);
                parts.Rod(m.Stainless, shade + Vector3.up * 0.14f, new Vector3(x, 1.86f, shelfZ), 0.006f, 6);
                lathe.Add(m.Stainless, shade, new[]
                {
                    new Vector2(0.085f, 0f), new Vector2(0.075f, 0.05f), new Vector2(0.035f, 0.11f), new Vector2(0.020f, 0.14f),
                }, 18, inside: true);
                parts.Disc(m.HeatLamp, shade + Vector3.up * 0.04f, Vector3.up, 0.060f, 0.006f, 18);
                // 燈泡從燈罩底下露出一點（從客席看得到琥珀色的光）
                parts.Rod(m.HeatLamp, shade + Vector3.up * 0.06f, shade + Vector3.down * 0.018f, 0.032f, 12);
            }
        }

        // ---- 廚房的牆、天花板的燈 ----

        static void BuildRoom(ApartmentParts parts, RestaurantMaterials m)
        {
            // 白色的磁磚：北牆、東西兩面牆的廚房那一段、隔牆的廚房那一面
            RestaurantShell.North.Box(parts, m.KitchenTile, -HW, HW, 0f, 0.008f, 0f, TileTop);
            RestaurantShell.West.Box(parts, m.KitchenTile, KitchenFront, D, 0f, 0.008f, 0f, TileTop);
            RestaurantShell.East.Box(parts, m.KitchenTile, KitchenFront, D, 0f, 0.008f, 0f, TileTop);
            var passBack = new CafeRun(new Vector3(0f, 0f, KitchenFront), Vector3.right, Vector3.forward);
            passBack.Box(parts, m.KitchenTile, -HW, S.PassFromX, 0f, 0.008f, 0f, TileTop);
            passBack.Box(parts, m.KitchenTile, S.PassToX, S.StaffDoorFromX, 0f, 0.008f, 0f, TileTop);
            passBack.Box(parts, m.KitchenTile, S.StaffDoorToX, HW, 0f, 0.008f, 0f, TileTop);
            // 磁磚的上緣一條收邊
            RestaurantShell.North.Box(parts, m.Stainless, -HW, HW, 0f, 0.014f, TileTop - 0.01f, TileTop + 0.01f);

            // 天花板的日光燈（兩排，發光）
            foreach (float z in new[] { 7.25f, 8.15f })
            {
                parts.Box(m.Stainless, new Vector3(-0.20f, H - 0.02f, z), new Vector3(2.6f, 0.04f, 0.14f));
                parts.Box(m.KitchenTube, new Vector3(-0.20f, H - 0.045f, z), new Vector3(2.5f, 0.012f, 0.08f));
            }

            // 出菜口後面（廚房那一側）的不鏽鋼作業台：盛盤的地方
            float cx = (S.PassFromX + S.PassToX) / 2f, width = S.PassToX - S.PassFromX;
            const float depth = 0.55f;
            float z0 = KitchenFront + S.PassCounterKitchenDepth - 0.02f;
            parts.Box(m.Stainless, new Vector3(cx, WorkHeight / 2f, z0 + depth / 2f), new Vector3(width, WorkHeight, depth));
            parts.Box(m.Stainless, new Vector3(cx, WorkHeight + 0.01f, z0 + depth / 2f), new Vector3(width + 0.02f, 0.02f, depth + 0.02f));
            for (int i = 0; i < 4; i++)
                parts.Disc(m.Ceramic, new Vector3(cx - 0.9f, WorkHeight + 0.026f + i * 0.010f, z0 + 0.30f), Vector3.up, 0.13f, 0.008f, 20);
        }

        // ---- 爐台、抽油煙機、鍋子 ----

        static void BuildCookLine(ApartmentParts parts, CafeLathe lathe, RestaurantMaterials m)
        {
            const float lineFront = 8.25f;
            const float lineDepth = D - lineFront;
            // 四口爐＋烤箱（x −1.20 到 0.30）
            const float rangeX0 = -1.20f, rangeX1 = 0.30f;
            float rangeCx = (rangeX0 + rangeX1) / 2f;
            parts.Box(m.Stainless, new Vector3(rangeCx, WorkHeight / 2f, lineFront + lineDepth / 2f), new Vector3(rangeX1 - rangeX0, WorkHeight, lineDepth));
            parts.Box(m.Black, new Vector3(rangeCx, WorkHeight + 0.01f, lineFront + lineDepth / 2f), new Vector3(rangeX1 - rangeX0, 0.02f, lineDepth));
            // 烤箱的門（深色的玻璃、不鏽鋼的把手）、旋鈕
            parts.Box(m.Black, new Vector3(rangeCx, 0.42f, lineFront - 0.004f), new Vector3(0.80f, 0.40f, 0.008f));
            parts.Rod(m.Stainless, new Vector3(rangeCx - 0.35f, 0.66f, lineFront - 0.03f), new Vector3(rangeCx + 0.35f, 0.66f, lineFront - 0.03f), 0.012f, 8);
            for (int i = 0; i < 6; i++)
                parts.Disc(m.Black, new Vector3(rangeX0 + 0.18f + i * 0.23f, 0.76f, lineFront - 0.012f), Vector3.back, 0.022f, 0.024f, 12);
            // 爐口：黑色的爐架（十字的鐵條）和爐圈
            var burners = new[] { new Vector3(-0.85f, 0f, 8.48f), new Vector3(-0.25f, 0f, 8.48f), new Vector3(-0.85f, 0f, 8.80f), new Vector3(-0.25f, 0f, 8.80f) };
            foreach (Vector3 b in burners)
            {
                parts.Disc(m.Iron, new Vector3(b.x, WorkHeight + 0.024f, b.z), Vector3.up, 0.075f, 0.008f, 16);
                parts.Box(m.Iron, new Vector3(b.x, WorkHeight + 0.034f, b.z), new Vector3(0.26f, 0.014f, 0.014f));
                parts.Box(m.Iron, new Vector3(b.x, WorkHeight + 0.034f, b.z), new Vector3(0.014f, 0.014f, 0.26f));
            }
            // 平底煎台（x 0.30 到 1.10）：不鏽鋼的機身、黑色的鐵板、後面和兩側的擋板
            const float griddleX0 = 0.30f, griddleX1 = 1.10f;
            float griddleCx = (griddleX0 + griddleX1) / 2f;
            parts.Box(m.Stainless, new Vector3(griddleCx, WorkHeight / 2f, lineFront + lineDepth / 2f), new Vector3(griddleX1 - griddleX0, WorkHeight, lineDepth));
            parts.Box(m.Black, new Vector3(griddleCx, WorkHeight + 0.015f, lineFront + lineDepth / 2f + 0.03f), new Vector3(griddleX1 - griddleX0 - 0.06f, 0.03f, lineDepth - 0.12f));
            parts.Box(m.Stainless, new Vector3(griddleCx, WorkHeight + 0.07f, D - 0.06f), new Vector3(griddleX1 - griddleX0, 0.14f, 0.02f));

            // 抽油煙機（x −1.30 到 1.20）：不鏽鋼的罩子、前緣往下一截、底下三塊燈（發光）、通到天花板的風管
            const float hoodX0 = -1.30f, hoodX1 = 1.20f;
            float hoodCx = (hoodX0 + hoodX1) / 2f, hoodW = hoodX1 - hoodX0;
            const float hoodFront = 8.05f;
            parts.Box(m.Stainless, new Vector3(hoodCx, 2.37f, (hoodFront + D) / 2f), new Vector3(hoodW, 0.50f, D - hoodFront));
            parts.Box(m.Stainless, new Vector3(hoodCx, 2.06f, hoodFront + 0.025f), new Vector3(hoodW, 0.12f, 0.05f));
            foreach (float x in new[] { -0.85f, -0.05f, 0.75f })
                parts.Box(m.HoodGlow, new Vector3(x, 2.115f, 8.55f), new Vector3(0.36f, 0.008f, 0.16f));
            parts.Box(m.Stainless, new Vector3(hoodCx, 2.66f, 8.70f), new Vector3(0.50f, 0.08f, 0.40f));

            // 鍋子：後面左邊的湯鍋（有蓋子）、後面右邊的醬汁鍋、前面左邊的平底鍋、平底煎台上一支鍋鏟
            Vector3 stock = burners[2] + Vector3.up * (WorkHeight + 0.041f);
            lathe.Add(m.Stainless, stock, new[] { new Vector2(0.15f, 0f), new Vector2(0.15f, 0.26f), new Vector2(0.155f, 0.265f) }, 22, inside: true, capBottom: true);
            parts.Disc(m.Stainless, stock + Vector3.up * 0.262f, Vector3.up, 0.152f, 0.006f, 22);
            parts.Disc(m.Black, stock + Vector3.up * 0.285f, Vector3.up, 0.022f, 0.03f, 10);
            foreach (float s in new[] { -1f, 1f })
                parts.Box(m.Stainless, stock + new Vector3(s * 0.165f, 0.22f, 0f), new Vector3(0.04f, 0.016f, 0.05f));
            Vector3 sauce = burners[3] + Vector3.up * (WorkHeight + 0.041f);
            lathe.Add(m.Stainless, sauce, new[] { new Vector2(0.09f, 0f), new Vector2(0.09f, 0.10f), new Vector2(0.094f, 0.104f) }, 18, inside: true, capBottom: true);
            parts.Rod(m.Stainless, sauce + new Vector3(0.09f, 0.085f, 0f), sauce + new Vector3(0.30f, 0.11f, -0.04f), 0.010f, 8);
            // 鍋裡的多蜜醬汁（食物調色盤上的深褐色：整片用同一個 UV）
            parts.For(m.Food).AddCylinder(sauce + Vector3.up * 0.073f, sauce + Vector3.up * 0.077f, 0.084f, 18, true, 1f, RestaurantTextures.FoodUv(6));
            Vector3 pan = burners[0] + Vector3.up * (WorkHeight + 0.041f);
            lathe.Add(m.Black, pan, new[] { new Vector2(0.10f, 0f), new Vector2(0.13f, 0.045f), new Vector2(0.134f, 0.048f) }, 20, inside: true, capBottom: true);
            parts.Rod(m.Black, pan + new Vector3(-0.13f, 0.04f, -0.02f), pan + new Vector3(-0.34f, 0.07f, -0.12f), 0.012f, 8);
            parts.Box(m.Stainless, new Vector3(0.80f, WorkHeight + 0.035f, 8.55f), new Vector3(0.10f, 0.004f, 0.08f), Quaternion.Euler(0f, 20f, 0f));
            parts.Rod(m.Black, new Vector3(0.80f, WorkHeight + 0.04f, 8.55f), new Vector3(0.66f, WorkHeight + 0.08f, 8.30f), 0.008f, 6);
        }

        // ---- 工作台、層架、冰箱、掛勺子的橫桿 ----

        static void BuildPrepAndStorage(ApartmentParts parts, CafeLathe lathe, RestaurantMaterials m)
        {
            // 爐台左邊的工作台：不鏽鋼的檯面、下層的層板、四支腳；檯面上一塊砧板和兩個碗
            const float x0 = -2.00f, x1 = -1.25f, z0 = 8.30f;
            float cx = (x0 + x1) / 2f, cz = (z0 + D) / 2f;
            parts.Box(m.Stainless, new Vector3(cx, WorkHeight - 0.02f, cz), new Vector3(x1 - x0, 0.04f, D - z0));
            parts.Box(m.Stainless, new Vector3(cx, 0.18f, cz), new Vector3(x1 - x0 - 0.06f, 0.02f, D - z0 - 0.06f));
            foreach (float sx in new[] { x0 + 0.03f, x1 - 0.03f })
                foreach (float sz in new[] { z0 + 0.03f, D - 0.03f })
                    parts.Box(m.Stainless, new Vector3(sx, (WorkHeight - 0.04f) / 2f, sz), new Vector3(0.035f, WorkHeight - 0.04f, 0.035f));
            parts.Box(m.CuttingBoard, new Vector3(cx - 0.05f, WorkHeight + 0.012f, cz - 0.05f), new Vector3(0.42f, 0.025f, 0.28f));
            foreach (Vector3 p in new[] { new Vector3(cx + 0.26f, WorkHeight, cz + 0.12f), new Vector3(cx + 0.22f, WorkHeight, cz - 0.15f) })
                lathe.Add(m.Ceramic, p, new[] { new Vector2(0.04f, 0f), new Vector2(0.075f, 0.05f), new Vector2(0.078f, 0.055f) }, 18, inside: true, capBottom: true);

            // 牆上的兩層層板：盤子、碗、罐子（罐子用調色盤上的顏色，沒有標籤）
            foreach (float y in new[] { 1.42f, 1.78f })
            {
                parts.Box(m.Stainless, new Vector3(cx, y, D - 0.15f), new Vector3(x1 - x0, 0.02f, 0.30f));
                for (int i = 0; i < 5; i++)
                    parts.Disc(m.Ceramic, new Vector3(x0 + 0.14f, y + 0.014f + i * 0.010f, D - 0.15f), Vector3.up, 0.11f, 0.008f, 18);
            }
            for (int i = 0; i < 3; i++)
                lathe.Add(m.Ceramic, new Vector3(x0 + 0.40f + i * 0.0f, 1.43f + i * 0.05f, D - 0.15f), new[]
                {
                    new Vector2(0.035f, 0f), new Vector2(0.065f, 0.045f), new Vector2(0.068f, 0.05f),
                }, 16, inside: true, capBottom: true);
            int[] canisterColors = { 3, 4, 9 };
            for (int i = 0; i < canisterColors.Length; i++)
            {
                var p = new Vector3(x0 + 0.38f + i * 0.12f, 1.79f, D - 0.14f);
                parts.For(m.Palette).AddCylinder(p, p + Vector3.up * 0.16f, 0.045f, 14, true, 1f, ApartmentMaterials.PaletteUv(canisterColors[i]));
                parts.Disc(m.Stainless, p + Vector3.up * 0.168f, Vector3.up, 0.047f, 0.016f, 14);
            }

            // 冰箱（x 1.30 到 2.05）：不鏽鋼、上下兩扇門、直的把手
            const float fx0 = 1.30f, fx1 = 2.05f, fz0 = 8.25f, fridgeTop = 1.90f;
            float fcx = (fx0 + fx1) / 2f;
            parts.Box(m.Stainless, new Vector3(fcx, fridgeTop / 2f, (fz0 + D) / 2f), new Vector3(fx1 - fx0, fridgeTop, D - fz0));
            parts.Box(m.Dark, new Vector3(fcx, 1.10f, fz0 - 0.002f), new Vector3(fx1 - fx0 - 0.02f, 0.008f, 0.004f));
            parts.Box(m.Dark, new Vector3(fcx, 0.06f, fz0 - 0.002f), new Vector3(fx1 - fx0, 0.12f, 0.004f));
            foreach ((float y0, float y1) in new[] { (0.70f, 1.00f), (1.25f, 1.65f) })
                parts.Rod(m.Stainless, new Vector3(fx0 + 0.08f, y0, fz0 - 0.04f), new Vector3(fx0 + 0.08f, y1, fz0 - 0.04f), 0.012f, 8);

            // 掛勺子的橫桿（冰箱東邊的北牆上，從廚房的門上的小窗看得到）：四支湯勺
            parts.Rod(m.Stainless, new Vector3(2.15f, 1.62f, D - 0.05f), new Vector3(2.85f, 1.62f, D - 0.05f), 0.008f, 8);
            for (int i = 0; i < 4; i++)
            {
                float x = 2.28f + i * 0.12f;
                parts.Rod(m.Stainless, new Vector3(x, 1.62f, D - 0.05f), new Vector3(x, 1.30f, D - 0.05f), 0.006f, 6);
                lathe.Add(m.Stainless, new Vector3(x, 1.24f, D - 0.05f), new[] { new Vector2(0.01f, 0f), new Vector2(0.04f, 0.03f), new Vector2(0.042f, 0.06f) }, 12, inside: true);
            }
        }
    }
}
