using UnityEngine;
using Homebound.Runtime.Interactables;
using S = Homebound.Runtime.Locations.StationPlatformSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 月台中央帶的家具：三張 4 人座的長椅（塑膠座殼、鋼架；每個座墊是一個 SeatSpot）、
    /// 一台沒有品牌的飲料自動販賣機（按鈕面板是 PressButton「自動販賣機」）、旁邊的空瓶回收箱，以及背對背的分類垃圾桶。
    /// 座墊和按鈕有自己的物件和碰撞體（準心對得到）；機身、垃圾桶只有碰撞體（給地點檢查用），外觀合併進網格。
    /// </summary>
    public static class PlatformFurniture
    {
        public const string VendingButtonName = "自動販賣機";

        static readonly int[] Sides = { -1, 1 };

        public static void Build(PlatformBatch batch, Transform root, PlatformMaterials m)
        {
            Transform solids = root.Find("Solids");
            if (solids == null) solids = PlatformParts.Group(root, "Solids");
            Transform furniture = PlatformParts.Group(root, "Furniture");
            foreach (S.BenchLayout bench in S.Benches) BuildBench(batch, furniture, m, bench);
            BuildVendingMachine(batch, furniture, solids, m, S.VendingMachine);
            BuildBin(batch, solids, m, S.RecyclingBin, new[] { 0, 1 }, "RecyclingBin");
            BuildBin(batch, solids, m, S.TrashBins, new[] { 0, 1, 2 }, "TrashBins");
        }

        // ---- 長椅 ----

        static void BuildBench(PlatformBatch batch, Transform parent, PlatformMaterials m, S.BenchLayout bench)
        {
            Transform group = PlatformParts.Group(parent, bench.Facing < 0 ? "Bench_Track1" : "Bench_Track2");
            int f = bench.Facing;
            PlatformMesh frame = batch.Get("Furniture", m.SteelDark);
            PlatformMesh shell = batch.Get("Furniture", m.Seat);
            float halfLength = bench.Length / 2f;
            const float beamY = 0.34f;
            float beamX = f * 0.30f;

            // 鋼架：座位下方的橫樑、兩端的椅腳（T 形腳）、椅背後方的直柱和橫桿
            frame.AddBox(new Vector3(beamX, beamY, bench.CenterZ), new Vector3(0.06f, 0.05f, bench.Length + 0.04f));
            foreach (int e in Sides)
            {
                float z = bench.CenterZ + e * (halfLength + 0.02f);
                frame.AddBox(new Vector3(beamX, beamY / 2f, z), new Vector3(0.06f, beamY, 0.05f));
                frame.AddBox(new Vector3(f * 0.31f, 0.01f, z), new Vector3(0.48f, 0.02f, 0.07f));
                frame.AddBox(new Vector3(f * 0.08f, (beamY + 0.80f) / 2f, z), new Vector3(0.04f, 0.80f - beamY, 0.04f));
                frame.AddBeam(new Vector3(beamX, beamY, z), new Vector3(f * 0.08f, beamY + 0.12f, z), 0.04f, 0.04f, Vector3.forward);
            }
            frame.AddBox(new Vector3(f * 0.075f, 0.76f, bench.CenterZ), new Vector3(0.035f, 0.035f, bench.Length + 0.04f));

            Quaternion facing = Quaternion.LookRotation(bench.FacingDirection, Vector3.up);
            for (int i = 0; i < S.SeatsPerBench; i++)
            {
                Vector3 c = bench.SeatCenter(i);
                // 座墊（SeatSpot：forward 是面向，縮放的 y 是座墊厚度）
                GameObject seat = PlatformParts.Box(group, "座位", c, new Vector3(S.SeatShellWidth - 0.02f, S.SeatCushionThickness, S.SeatDepth), facing, m.Seat, collider: true);
                seat.AddComponent<SeatSpot>().Configure(S.SeatStandOffset, S.SeatHipsBackOffset);
                // 座殼：前緣的圓弧、往後彎上去的接縫、微微後仰的椅背
                float frontX = f * (S.BenchFrontX - 0.02f);
                shell.AddCylinder(new Vector3(frontX, S.SeatSurfaceHeight - 0.025f, c.z - (S.SeatShellWidth - 0.03f) / 2f),
                    new Vector3(frontX, S.SeatSurfaceHeight - 0.025f, c.z + (S.SeatShellWidth - 0.03f) / 2f), 0.025f, 10);
                shell.AddBeam(new Vector3(f * (S.FurnitureBackX + S.BackrestThickness + 0.03f), S.SeatSurfaceHeight - 0.02f, c.z),
                    new Vector3(f * (S.FurnitureBackX + S.BackrestThickness / 2f), S.SeatSurfaceHeight + 0.06f, c.z), S.SeatShellWidth - 0.02f, 0.03f, new Vector3(f, 1f, 0f));
                float backH = S.BackrestTop - S.SeatSurfaceHeight - 0.04f;
                var backCenter = new Vector3(f * (S.FurnitureBackX + S.BackrestThickness / 2f), S.SeatSurfaceHeight + 0.04f + backH / 2f, c.z);
                shell.AddBox(backCenter, new Vector3(0.05f, backH, S.SeatShellWidth - 0.02f), Quaternion.Euler(0f, 0f, f * 8f));
                // 座墊下方的托架
                frame.AddBox(new Vector3(f * 0.33f, (beamY + S.SeatSurfaceHeight - S.SeatCushionThickness) / 2f, c.z), new Vector3(0.12f, S.SeatSurfaceHeight - S.SeatCushionThickness - beamY, 0.04f));
            }
        }

        // ---- 自動販賣機 ----

        static void BuildVendingMachine(PlatformBatch batch, Transform parent, Transform solids, PlatformMaterials m, S.FixtureLayout v)
        {
            int f = v.Facing;
            float front = v.FrontX;
            float z = v.CenterZ;
            PlatformMesh body = batch.Get("Furniture", m.VendingBody);
            PlatformMesh dark = batch.Get("Furniture", m.Dark);
            const float plinth = 0.06f;

            // 機身（白色）和底座
            body.AddBox(v.Center(plinth + (v.Height - plinth) / 2f), new Vector3(v.Depth, v.Height - plinth, v.Width), null, PlatformMesh.Faces.NoBottom);
            dark.AddBox(new Vector3(f * (S.FurnitureBackX + (v.Depth - 0.03f) / 2f), plinth / 2f, z), new Vector3(v.Depth - 0.03f, plinth, v.Width - 0.04f), null, PlatformMesh.Faces.NoBottom);
            PlatformParts.Solid(solids, "VendingMachine", v.Center(v.Height / 2f), new Vector3(v.Depth, v.Height, v.Width));

            // 展示窗（背光的樣品、每瓶一顆按鈕）：在正面左邊（從正面看），右邊是投幣、選擇的面板
            var normal = new Vector3(f, 0f, 0f);
            float displayZ = z - f * 0.10f;
            dark.AddBox(new Vector3(front + f * 0.006f, 1.30f, displayZ), new Vector3(0.012f, 0.96f, 0.74f));
            batch.Get("Furniture", m.VendingDisplay).AddQuad(new Vector3(front + f * 0.0135f, 1.30f, displayZ), normal, Vector3.up, new Vector2(0.70f, 0.90f), new Rect(0f, 0f, 1f, 1f));
            batch.Get("Furniture", m.Led).AddBox(new Vector3(front + f * 0.006f, v.Height - 0.05f, z), new Vector3(0.012f, 0.035f, v.Width - 0.1f));

            // 取物口
            dark.AddBox(new Vector3(front + f * 0.004f, 0.25f, displayZ), new Vector3(0.008f, 0.22f, 0.62f));
            body.AddBox(new Vector3(front + f * 0.02f, 0.37f, displayZ), new Vector3(0.04f, 0.025f, 0.66f));

            // 按鈕面板：準心對這裡按（PressButton「自動販賣機」）；面板上的投幣口、紙鈔口、退幣口是裝飾
            float panelZ = z + f * 0.37f;
            GameObject panel = PlatformParts.Box(parent, VendingButtonName, new Vector3(front + f * 0.016f, 1.06f, panelZ), new Vector3(0.032f, 0.40f, 0.17f),
                Quaternion.identity, m.VendingButton, collider: true);
            panel.AddComponent<PressButton>().SetDisplayName(VendingButtonName);
            float panelFront = front + f * 0.033f;
            dark.AddBox(new Vector3(panelFront + f * 0.003f, 1.18f, panelZ), new Vector3(0.006f, 0.05f, 0.014f));
            dark.AddBox(new Vector3(panelFront + f * 0.003f, 1.04f, panelZ), new Vector3(0.006f, 0.014f, 0.10f));
            dark.AddBox(new Vector3(panelFront + f * 0.003f, 0.92f, panelZ), new Vector3(0.006f, 0.05f, 0.08f));
            batch.Get("Furniture", m.Led).AddBox(new Vector3(panelFront + f * 0.002f, 1.23f, panelZ), new Vector3(0.004f, 0.02f, 0.09f));
        }

        // ---- 垃圾桶 ----

        /// <summary>不鏽鋼的分類垃圾桶：每一格上方一塊圖示（罐瓶、寶特瓶、其他），下面是投入口。</summary>
        static void BuildBin(PlatformBatch batch, Transform solids, PlatformMaterials m, S.FixtureLayout b, int[] kinds, string name)
        {
            int f = b.Facing;
            float front = b.FrontX;
            PlatformMesh steel = batch.Get("Furniture", m.Stainless);
            PlatformMesh dark = batch.Get("Furniture", m.Dark);
            steel.AddBox(b.Center(b.Height / 2f), new Vector3(b.Depth, b.Height, b.Width), new Vector2(2f, 2f), PlatformMesh.Faces.NoBottom);
            batch.Get("Furniture", m.SteelDark).AddBox(b.Center(b.Height + 0.012f), new Vector3(b.Depth + 0.02f, 0.024f, b.Width + 0.02f));
            PlatformParts.Solid(solids, name, b.Center(b.Height / 2f), new Vector3(b.Depth, b.Height, b.Width));

            float cell = b.Width / kinds.Length;
            for (int i = 0; i < kinds.Length; i++)
            {
                float z = b.CenterZ - b.Width / 2f + cell * (i + 0.5f);
                int kind = kinds[i];
                batch.Get("Furniture", m.BinLabels).AddQuad(new Vector3(front + f * 0.003f, b.Height - 0.17f, z), new Vector3(f, 0f, 0f), Vector3.up,
                    new Vector2(0.22f, 0.22f), new Rect(kind / 3f, 0f, 1f / 3f, 1f));
                if (kind == 2)
                    dark.AddBox(new Vector3(front + f * 0.004f, b.Height - 0.42f, z), new Vector3(0.008f, 0.05f, 0.22f));
                else
                    dark.AddCylinder(new Vector3(front - f * 0.01f, b.Height - 0.42f, z), new Vector3(front + f * 0.006f, b.Height - 0.42f, z), 0.065f, 16);
            }
        }
    }
}
