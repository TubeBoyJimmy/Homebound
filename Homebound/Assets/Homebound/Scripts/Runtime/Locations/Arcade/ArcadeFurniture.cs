using UnityEngine;
using Homebound.Runtime.Interactables;
using S = Homebound.Runtime.Locations.ArcadeSpec;
using Hue = Homebound.Runtime.Locations.ArcadeMaterials.Hue;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 電玩場所的家具：櫃檯（沒有店員；後面的景品架放著抽象的盒子和抱枕）、入口兩側的獎品展示櫃、六張休息的方凳（SeatSpot）、
    /// 飲料自動販賣機（沒有品牌）、空氣曲棍球台（大型的機台，頂上一片發光的燈）。
    /// 外觀依材質合併；家具的本體有不可見的碰撞體（名字和 <see cref="ArcadeSpec.Footprint"/> 一致），凳子的座墊是 SeatSpot 自己的物件。
    /// </summary>
    public static class ArcadeFurniture
    {
        public static void Build(ArcadeParts parts, ArcadeMaterials m, Transform seats, Transform solids, System.Random random)
        {
            BuildCounter(parts, m, solids, random);
            for (int i = 0; i < S.ShowcaseAreas.Length; i++) BuildShowcase(parts, m, solids, random, i);
            BuildStools(parts, m, seats, solids);
            BuildVending(parts, m, solids);
            BuildAirHockey(parts, m, solids);
        }

        // ---- 櫃檯 ----

        static void BuildCounter(ArcadeParts parts, ArcadeMaterials m, Transform solids, System.Random random)
        {
            S.Footprint f = S.Counter;
            float front = S.CounterFrontX, back = front - S.CounterDepth, z0 = f.ZMin, z1 = f.ZMax, top = S.CounterHeight;
            // 櫃檯本體（深色）、白色的台面、正面下緣一條燈、兩端往牆的側板（工作空間關起來）
            parts.BoxMinMax(m.CounterBody, back, front - 0.02f, 0.06f, top - 0.04f, z0, z1);
            parts.BoxMinMax(m.Baseboard, back + 0.02f, front - 0.06f, 0f, 0.06f, z0 + 0.02f, z1 - 0.02f);
            parts.BoxMinMax(m.CounterTop, back - 0.02f, front + 0.03f, top - 0.04f, top, z0 - 0.02f, z1 + 0.02f);
            parts.BoxMinMax(m.NeonCyan, back, front - 0.015f, 0.10f, 0.115f, z0 - 0.005f, z1 + 0.005f);
            parts.BoxMinMax(m.NeonCyan, front - 0.025f, front - 0.01f, 0.10f, top - 0.06f, z0 + 0.4f, z0 + 0.415f);
            parts.BoxMinMax(m.NeonCyan, front - 0.025f, front - 0.01f, 0.10f, top - 0.06f, z1 - 0.415f, z1 - 0.4f);
            foreach (float z in new[] { z0, z1 - 0.04f })
                parts.BoxMinMax(m.CounterBody, -S.HalfWidth + S.CounterShelfDepth, back, 0f, top - 0.04f, z, z + 0.04f);
            // 台面上：一台收銀的平板（背面朝客人）、一個呼叫鈴、一疊景品袋
            parts.BoxMinMax(m.PanelBlack, back + 0.10f, back + 0.12f, top, top + 0.24f, 5.30f, 5.62f);
            parts.For(m.MachineTrim).AddDome(new Vector3(front - 0.12f, top, 6.40f), Vector3.up, 0.045f, 0.035f, 16, 4);
            parts.BoxMinMax(m.Palette, front - 0.30f, front - 0.08f, top, top + 0.05f, 6.70f, 7.05f, ArcadeMaterials.Uv(Hue.White));

            // 靠牆的景品架：三層，放抽象的盒子（調色盤的顏色）和抱枕
            float sx0 = -S.HalfWidth, sx1 = sx0 + S.CounterShelfDepth;
            parts.BoxMinMax(m.ShelfWood, sx0, sx1, 0f, 0.06f, z0, z1);
            parts.BoxMinMax(m.ShelfWood, sx0, sx0 + 0.02f, 0f, S.CounterShelfHeight, z0, z1);
            foreach (float z in new[] { z0, z1 - 0.02f }) parts.BoxMinMax(m.ShelfWood, sx0, sx1, 0f, S.CounterShelfHeight, z, z + 0.02f);
            Hue[] boxes = { Hue.Pink, Hue.BabyBlue, Hue.Butter, Hue.Mint, Hue.Lavender, Hue.Coral, Hue.White, Hue.Peach };
            for (int level = 0; level < 4; level++)
            {
                float y = 0.06f + level * 0.48f;
                if (level > 0) parts.BoxMinMax(m.ShelfWood, sx0, sx1, y - 0.02f, y, z0, z1);
                float z = z0 + 0.06f;
                while (z < z1 - 0.20f)
                {
                    float w = 0.18f + 0.12f * (float)random.NextDouble();
                    float h = 0.14f + 0.22f * (float)random.NextDouble();
                    float dpt = 0.20f + 0.12f * (float)random.NextDouble();
                    Hue hue = boxes[random.Next(boxes.Length)];
                    if (level == 3 || random.NextDouble() < 0.25)
                        parts.For(m.Prize).AddRoundedBlob(new Vector3(sx0 + 0.04f + dpt / 2f, y + h * 0.4f, z + w / 2f), Quaternion.Euler(0f, 0f, 8f), new Vector3(dpt / 2f, h * 0.4f, w / 2f), 3f, 12, 6, ArcadeMaterials.Uv(hue));
                    else
                        parts.BoxMinMax(m.Palette, sx0 + 0.03f, sx0 + 0.03f + dpt, y, y + h, z, z + w, ArcadeMaterials.Uv(hue));
                    z += w + 0.03f;
                }
            }
            // 架子上方的一條燈
            parts.BoxMinMax(m.NeonAmber, sx1 - 0.02f, sx1, S.CounterShelfHeight + 0.05f, S.CounterShelfHeight + 0.07f, z0, z1);

            ApartmentParts.Solid(solids, f.Name, new Vector3((back + front) / 2f, top / 2f, (z0 + z1) / 2f), new Vector3(front - back, top, z1 - z0));
            S.Footprint shelf = S.CounterShelf;
            ApartmentParts.Solid(solids, shelf.Name, shelf.Center, shelf.Size);
        }

        // ---- 獎品展示櫃（入口兩側、靠窗） ----

        static void BuildShowcase(ArcadeParts parts, ArcadeMaterials m, Transform solids, System.Random random, int index)
        {
            S.Footprint f = S.Showcase(index);
            float x0 = f.XMin, x1 = f.XMax, z0 = f.ZMin, z1 = f.ZMax, top = f.Height;
            parts.BoxMinMax(m.MachineBody, x0, x1, 0f, 0.55f, z0, z1, ArcadeMaterials.Uv(Hue.White));
            parts.BoxMinMax(m.Baseboard, x0 + 0.02f, x1 - 0.02f, 0f, 0.06f, z0 + 0.02f, z1 - 0.02f);
            parts.BoxMinMax(m.MachineBody, x0, x1, top - 0.08f, top, z0, z1, ArcadeMaterials.Uv(Hue.White));
            parts.BoxMinMax(m.LedWhite, x0 + 0.03f, x1 - 0.03f, top - 0.095f, top - 0.08f, z0 + 0.05f, z1 - 0.05f);
            foreach (float x in new[] { x0, x1 - 0.03f })
                foreach (float z in new[] { z0, z1 - 0.03f })
                    parts.BoxMinMax(m.MachineTrim, x, x + 0.03f, 0.55f, top - 0.08f, z, z + 0.03f);
            parts.BoxMinMax(m.ShowcaseGlass, x0 + 0.03f, x1 - 0.03f, 0.55f, top - 0.08f, z1 - 0.008f, z1 - 0.002f);
            parts.BoxMinMax(m.ShowcaseGlass, x0 + 0.002f, x0 + 0.008f, 0.55f, top - 0.08f, z0 + 0.03f, z1 - 0.03f);
            parts.BoxMinMax(m.ShowcaseGlass, x1 - 0.008f, x1 - 0.002f, 0.55f, top - 0.08f, z0 + 0.03f, z1 - 0.03f);
            parts.BoxMinMax(m.CraneBackdrop, x0 + 0.03f, x1 - 0.03f, 0.55f, top - 0.08f, z0 + 0.005f, z0 + 0.02f);
            // 兩層玻璃架，放抽象的抱枕和圓球
            Hue[] hues = { Hue.Pink, Hue.Lavender, Hue.Butter, Hue.Mint, Hue.BabyBlue, Hue.Cream };
            foreach (float y in new[] { 0.55f, 1.02f })
            {
                if (y > 0.6f) parts.BoxMinMax(m.ShowcaseGlass, x0 + 0.03f, x1 - 0.03f, y - 0.01f, y, z0 + 0.03f, z1 - 0.03f);
                for (float x = x0 + 0.18f; x < x1 - 0.12f; x += 0.30f)
                {
                    Hue hue = hues[random.Next(hues.Length)];
                    float r = 0.10f + 0.03f * (float)random.NextDouble();
                    if (random.NextDouble() < 0.5)
                        parts.For(m.Prize).AddRoundedBlob(new Vector3(x, y + r * 0.6f, (z0 + z1) / 2f), Quaternion.Euler(0f, (float)random.NextDouble() * 60f - 30f, 0f), new Vector3(r, r * 0.6f, r * 0.9f), 3f, 14, 8, ArcadeMaterials.Uv(hue));
                    else
                        parts.For(m.Prize).AddEllipsoid(new Vector3(x, y + r * 0.8f, (z0 + z1) / 2f), Quaternion.identity, Vector3.one * r * 0.8f, 14, 8, ArcadeMaterials.Uv(hue));
                }
            }
            ApartmentParts.Solid(solids, f.Name, f.Center, f.Size);
        }

        // ---- 休息的方凳（座位） ----

        static void BuildStools(ArcadeParts parts, ArcadeMaterials m, Transform seats, Transform solids)
        {
            for (int i = 0; i < S.Stools.Length; i++)
            {
                (Vector3 center, float yaw) = S.Stools[i];
                Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
                float seatTop = S.StoolSeatHeight, cushion = S.StoolCushionThickness, size = S.StoolSeatSize;
                // 底座：往內縮的黑色方塊（座墊前緣下面沒有更突出的東西）
                float baseSize = size - 2f * S.StoolBaseInset;
                parts.Box(m.StoolBase, new Vector3(center.x, (seatTop - cushion) / 2f, center.z), new Vector3(baseSize, seatTop - cushion, baseSize), rot);
                parts.Box(m.NeonViolet, new Vector3(center.x, 0.012f, center.z), new Vector3(baseSize + 0.004f, 0.006f, baseSize + 0.004f), rot);
                // 座墊（SeatSpot：縮放是 寬 × 厚 × 深，forward 是面向的方向）
                GameObject seat = ApartmentParts.Object3D(seats, S.SeatObjectName, CarMeshes.Cube, new Vector3(center.x, seatTop - cushion / 2f, center.z),
                    new Vector3(size, cushion, size), rot, m.StoolCushion);
                seat.AddComponent<BoxCollider>();
                seat.AddComponent<SeatSpot>().Configure(S.StoolStandForward, S.StoolHipsBackOffset);
                S.Footprint f = S.Stool(i);
                ApartmentParts.Solid(solids, f.Name, new Vector3(center.x, (seatTop - cushion) / 2f, center.z), new Vector3(baseSize, seatTop - cushion, baseSize), rot);
            }
        }

        // ---- 飲料自動販賣機（東牆，面向西；沒有品牌、沒有文字） ----

        static void BuildVending(ArcadeParts parts, ArcadeMaterials m, Transform solids)
        {
            S.Footprint f = S.Vending;
            float x0 = f.XMin, x1 = f.XMax, z0 = f.ZMin, z1 = f.ZMax, h = f.Height;
            parts.BoxMinMax(m.VendingBody, x0 + 0.02f, x1, 0.04f, h, z0, z1);
            parts.BoxMinMax(m.Baseboard, x0 + 0.05f, x1, 0f, 0.04f, z0 + 0.03f, z1 - 0.03f);
            // 正面（−X）：上面的樣品燈箱（發光）、右邊的投幣區、下面的取物口
            parts.Quad(m.VendingGlow, new Vector3(x0 + 0.015f, 1.30f, (z0 + z1) / 2f - 0.10f), Vector3.left, new Vector2(f.SizeZ - 0.36f, 0.86f), new Rect(0f, 0f, 1f, 1f));
            parts.BoxMinMax(m.PanelBlack, x0 + 0.01f, x0 + 0.02f, 0.95f, 1.45f, z1 - 0.22f, z1 - 0.06f);
            parts.BoxMinMax(m.ChuteDark, x0 + 0.005f, x0 + 0.02f, 0.16f, 0.36f, z0 + 0.12f, z1 - 0.30f);
            parts.BoxMinMax(m.Frame, x0, x0 + 0.02f, 0.14f, 0.16f, z0 + 0.10f, z1 - 0.28f);
            ApartmentParts.Solid(solids, f.Name, f.Center, f.Size);
        }

        // ---- 空氣曲棍球台（東側；長邊沿著 z） ----

        static void BuildAirHockey(ArcadeParts parts, ArcadeMaterials m, Transform solids)
        {
            S.Footprint f = S.AirHockey;
            float x0 = f.XMin, x1 = f.XMax, z0 = f.ZMin, z1 = f.ZMax, h = f.Height;
            float cx = (x0 + x1) / 2f, cz = (z0 + z1) / 2f;
            // 機身（兩端收進去一點的檯腳）、白色的台面（小孔）、四周的藍色擋邊、中線和兩端的半圓（細的彩色條）
            parts.BoxMinMax(m.HockeyRail, x0 + 0.08f, x1 - 0.08f, 0.10f, h - 0.10f, z0 + 0.10f, z1 - 0.10f);
            parts.BoxMinMax(m.Baseboard, x0 + 0.15f, x1 - 0.15f, 0f, 0.10f, z0 + 0.18f, z1 - 0.18f);
            parts.BoxMinMax(m.PanelBlack, x0, x1, h - 0.10f, h - 0.04f, z0, z1);
            parts.BoxMinMax(m.HockeyTop, x0 + 0.06f, x1 - 0.06f, h - 0.045f, h - 0.035f, z0 + 0.06f, z1 - 0.06f);
            foreach (float x in new[] { x0, x1 - 0.06f }) parts.BoxMinMax(m.HockeyRail, x, x + 0.06f, h - 0.04f, h, z0, z1);
            foreach (float z in new[] { z0, z1 - 0.06f })
            {
                parts.BoxMinMax(m.HockeyRail, x0, cx - 0.14f, h - 0.04f, h, z, z + 0.06f);
                parts.BoxMinMax(m.HockeyRail, cx + 0.14f, x1, h - 0.04f, h, z, z + 0.06f);
                // 球門（擋邊中間的開口）
                parts.BoxMinMax(m.PanelBlack, cx - 0.14f, cx + 0.14f, h - 0.10f, h - 0.035f, z, z + 0.06f);
            }
            parts.BoxMinMax(m.Palette, x0 + 0.06f, x1 - 0.06f, h - 0.035f, h - 0.034f, cz - 0.01f, cz + 0.01f, ArcadeMaterials.Uv(Hue.Red));
            parts.For(m.Palette).AddTorus(new Vector3(cx, h - 0.034f, cz), Vector3.up, 0.18f, 0.004f, 32, 3, ArcadeMaterials.Uv(Hue.Blue));
            // 兩個握把（mallet）和一個圓盤（puck）
            foreach (float z in new[] { z0 + 0.35f, z1 - 0.35f })
            {
                parts.For(m.Palette).AddCylinder(new Vector3(cx, h - 0.035f, z), new Vector3(cx, h - 0.005f, z), 0.048f, 0.046f, 20, false, true, ArcadeMaterials.Uv(Hue.Red));
                parts.For(m.Palette).AddCylinder(new Vector3(cx, h - 0.005f, z), new Vector3(cx, h + 0.055f, z), 0.016f, 0.020f, 12, false, true, ArcadeMaterials.Uv(Hue.Red));
            }
            parts.For(m.Palette).AddCylinder(new Vector3(cx + 0.12f, h - 0.035f, cz + 0.30f), new Vector3(cx + 0.12f, h - 0.029f, cz + 0.30f), 0.032f, 0.032f, 16, false, true, ArcadeMaterials.Uv(Hue.Yellow));
            // 兩側的柱子（立在台子的兩個長邊中間）和頂上一片發光的燈（抽象的圖案，沒有數字）
            foreach (float x in new[] { x0 + 0.03f, x1 - 0.03f })
                parts.BoxMinMax(m.HockeyRail, x - 0.03f, x + 0.03f, h, 2.30f, cz - 0.03f, cz + 0.03f);
            parts.BoxMinMax(m.PanelBlack, x0, x1, 2.24f, 2.40f, cz - 0.12f, cz + 0.12f);
            parts.BoxMinMax(m.HockeyGlow, x0 + 0.08f, x1 - 0.08f, 2.235f, 2.24f, cz - 0.10f, cz + 0.10f);
            foreach (float s in new[] { -1f, 1f })
                parts.Quad(m.SignArt, new Vector3(cx, 2.32f, cz + s * 0.121f), new Vector3(0f, 0f, s), new Vector2(f.SizeX - 0.04f, 0.13f), ArcadeMaterials.SignUv(3));
            ApartmentParts.Solid(solids, f.Name, f.Center, f.Size);
            ApartmentParts.Solid(solids, "空氣曲棍球台的燈架", new Vector3(cx, 2.32f, cz), new Vector3(f.SizeX, 0.16f, 0.24f));
            foreach (float x in new[] { x0 + 0.03f, x1 - 0.03f })
                ApartmentParts.Solid(solids, "空氣曲棍球台的燈架", new Vector3(x, (h + 2.30f) / 2f, cz), new Vector3(0.06f, 2.30f - h, 0.06f));
        }
    }
}
