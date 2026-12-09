using UnityEngine;
using G = Homebound.Runtime.Locations.DepartmentStoreGoods;
using S = Homebound.Runtime.Locations.DepartmentStoreSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 書店角（東北）：北牆和東牆的書架（胡桃木，七層，每一層的下面有一條暖色的燈條）、兩座雙面的島架、平台（一疊一疊平放的書、攤開的書）。
    /// 書背是不同顏色的條紋（<see cref="DepartmentStoreTextures.SpineUv"/>），封面是色塊和簡單的圖形，都沒有文字。
    /// 書是合併的陳列品；商品位置（item_slot_*）的周圍不放書。碰撞體：書架是背板、底座和頂板（放書的地方是空的），平台是實心的。
    /// </summary>
    public static class DepartmentStoreBooks
    {
        public static void Build(ApartmentParts parts, DepartmentStoreMaterials m, Transform solids, System.Random random)
        {
            var north = new CafeRun(new Vector3(0f, 0f, S.Depth), Vector3.right, Vector3.back);
            var east = new CafeRun(new Vector3(S.HalfWidth, 0f, 0f), Vector3.forward, Vector3.left);
            WallShelf(parts, m, solids, random, north, S.BookWallNorth.XMin, S.BookWallNorth.XMax, S.BookWallNorth.Name);
            WallShelf(parts, m, solids, random, east, S.BookWallEast.ZMin, S.BookWallEast.ZMax - S.BookShelfDepth, S.BookWallEast.Name);
            // 東北角：兩座書架相接的地方，一塊同材質的轉角板
            parts.Box(m.DarkWood, new Vector3(S.HalfWidth - S.BookShelfDepth / 2f, S.BookShelfHeight / 2f, S.Depth - S.BookShelfDepth / 2f), new Vector3(S.BookShelfDepth, S.BookShelfHeight, S.BookShelfDepth));
            Island(parts, m, solids, random, S.BookIslandA);
            Island(parts, m, solids, random, S.BookIslandB);
            FlatTable(parts, m, solids, random);
        }

        // ---- 靠牆的書架 ----

        static void WallShelf(ApartmentParts parts, DepartmentStoreMaterials m, Transform solids, System.Random random, CafeRun run, float a0, float a1, string name)
        {
            const float d = S.BookShelfDepth, top = S.BookShelfHeight;
            run.Box(parts, m.DarkWood, a0, a1, 0.03f, d - 0.03f, 0f, 0.10f);
            run.Box(parts, m.DarkWood, a0, a1, 0f, 0.02f, 0.10f, top);
            run.Box(parts, m.DarkWood, a0, a1, 0f, d + 0.01f, top, top + 0.04f);
            int bays = Mathf.Max(1, Mathf.RoundToInt((a1 - a0) / 0.9f));
            float bay = (a1 - a0) / bays;
            for (int b = 0; b <= bays; b++)
                run.Box(parts, m.DarkWood, a0 + b * bay - 0.012f, a0 + b * bay + 0.012f, 0.02f, d, 0.10f, top);
            float[] boards = S.BookShelfBoards;
            for (int k = 0; k < boards.Length; k++)
            {
                float y = boards[k];
                run.Box(parts, m.DarkWood, a0, a1, 0.02f, d, y - 0.02f, y);
                // 這一層棚板下面的燈條（照下一層的書背）
                if (k > 0) run.Box(parts, m.ShelfGlow, a0 + 0.02f, a1 - 0.02f, d - 0.05f, d - 0.03f, y - 0.026f, y - 0.02f);
            }
            run.Box(parts, m.ShelfGlow, a0 + 0.02f, a1 - 0.02f, d - 0.05f, d - 0.03f, top - 0.006f, top);
            for (int b = 0; b < bays; b++)
            {
                float ba = a0 + b * bay + 0.02f, bb = a0 + (b + 1) * bay - 0.02f;
                for (int k = 0; k < boards.Length; k++)
                {
                    float y = boards[k];
                    float next = k + 1 < boards.Length ? boards[k + 1] - 0.02f : top;
                    BookRow(parts, m, random, run, ba, bb, y, Mathf.Min(0.27f, next - y - 0.012f), d - 0.015f);
                }
            }
            run.Solid(solids, name, a0, a1, 0f, 0.06f, 0f, top + 0.04f);
            run.Solid(solids, name, a0, a1, 0f, d, 0f, 0.10f);
            run.Solid(solids, name, a0, a1, 0f, d, top, top + 0.04f);
        }

        /// <summary>
        /// 一排立著的書（書背朝外，貼著棚板的前緣往裡 1.5 公分）：厚 1.5–4.5、高 17–27 公分（照這一層的淨高）、深 13–19 公分；
        /// 偶爾一本封面朝外、一小疊平放、一本斜靠、空一點位置。避開商品位置。
        /// </summary>
        static void BookRow(ApartmentParts parts, DepartmentStoreMaterials m, System.Random random, CafeRun run, float a0, float a1, float y, float maxHeight, float front)
        {
            Vector3 outward = run.Outward;
            float a = a0 + 0.005f;
            int guard = 0;
            while (a < a1 - 0.02f && guard++ < 80)
            {
                Vector3 probe = run.Point(a + 0.03f, front - 0.08f, y);
                if (S.NearItemSlot(probe, 0.06f))
                {
                    a += 0.05f;
                    continue;
                }
                double roll = random.NextDouble();
                if (roll < 0.05 && a1 - a > 0.20f)
                {
                    // 封面朝外的一本（往後靠）
                    float w = 0.128f;
                    float h = Mathf.Min(maxHeight - 0.02f, 0.188f);
                    G.BookFaceOut(parts, m, run.Point(a + w / 2f + 0.01f, front - 0.05f, y), outward, w, h, 0.02f, random.Next(DepartmentStoreTextures.CoverCount));
                    a += w + 0.03f;
                }
                else if (roll < 0.09 && a1 - a > 0.20f)
                {
                    // 一小疊平放的書
                    int count = 2 + random.Next(3);
                    float t = 0.0f;
                    for (int i = 0; i < count; i++)
                    {
                        float th = 0.018f + (float)random.NextDouble() * 0.02f;
                        G.BookFlat(parts, m, run.Point(a + 0.07f, front - 0.10f, y + t), YawOf(outward) + 90f + (float)random.NextDouble() * 6f, 0.128f, 0.188f, th, random.Next(DepartmentStoreTextures.CoverCount));
                        t += th;
                    }
                    a += 0.20f;
                }
                else if (roll < 0.12)
                {
                    a += 0.03f + (float)random.NextDouble() * 0.04f; // 空一點
                }
                else
                {
                    float thickness = 0.015f + (float)random.NextDouble() * 0.030f;
                    if (a + thickness > a1 - 0.005f) break;
                    float height = Mathf.Clamp(0.17f + (float)random.NextDouble() * 0.10f, 0.12f, maxHeight);
                    float depth = 0.13f + (float)random.NextDouble() * 0.06f;
                    float lean = roll > 0.985 ? 8f : 0f;
                    G.BookSpine(parts, m, run.Point(a + thickness / 2f, front, y), outward, thickness, height, depth, random.Next(DepartmentStoreTextures.SpineCount), lean);
                    a += thickness + 0.001f;
                }
            }
        }

        static float YawOf(Vector3 forward) => Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;

        // ---- 雙面的島架 ----

        static void Island(ApartmentParts parts, DepartmentStoreMaterials m, Transform solids, System.Random random, S.Footprint f)
        {
            float cz = f.CenterZ, top = f.Height;
            float half = f.SizeZ / 2f;
            parts.Box(m.DarkWood, new Vector3(f.CenterX, 0.05f, cz), new Vector3(f.SizeX - 0.04f, 0.10f, f.SizeZ - 0.06f));
            parts.Box(m.DarkWood, new Vector3(f.CenterX, top / 2f, cz), new Vector3(f.SizeX, top, 0.03f));
            parts.Box(m.DarkWood, new Vector3(f.CenterX, top + 0.02f, cz), new Vector3(f.SizeX + 0.02f, 0.04f, f.SizeZ));
            foreach (float x in new[] { f.XMin + 0.015f, f.CenterX, f.XMax - 0.015f })
                parts.Box(m.DarkWood, new Vector3(x, top / 2f, cz), new Vector3(0.03f, top, f.SizeZ));
            foreach (float side in new[] { -1f, 1f })
            {
                var run = new CafeRun(new Vector3(0f, 0f, cz), Vector3.right, Vector3.forward * side);
                float[] boards = S.BookIslandBoards;
                for (int k = 0; k < boards.Length; k++)
                {
                    float y = boards[k];
                    run.Box(parts, m.DarkWood, f.XMin, f.XMax, 0.015f, half, y - 0.02f, y);
                    if (k > 0) run.Box(parts, m.ShelfGlow, f.XMin + 0.03f, f.XMax - 0.03f, half - 0.05f, half - 0.03f, y - 0.026f, y - 0.02f);
                    float next = k + 1 < boards.Length ? boards[k + 1] - 0.02f : top;
                    float h = Mathf.Min(0.27f, next - y - 0.012f);
                    BookRow(parts, m, random, run, f.XMin + 0.035f, f.CenterX - 0.02f, y, h, half - 0.015f);
                    BookRow(parts, m, random, run, f.CenterX + 0.02f, f.XMax - 0.035f, y, h, half - 0.015f);
                }
            }
            ApartmentParts.Solid(solids, f.Name, new Vector3(f.CenterX, top / 2f, cz), new Vector3(f.SizeX, top, 0.06f));
            ApartmentParts.Solid(solids, f.Name, new Vector3(f.CenterX, 0.06f, cz), new Vector3(f.SizeX, 0.12f, f.SizeZ));
            ApartmentParts.Solid(solids, f.Name, new Vector3(f.CenterX, top + 0.02f, cz), new Vector3(f.SizeX, 0.04f, f.SizeZ));
        }

        // ---- 平台 ----

        static void FlatTable(ApartmentParts parts, DepartmentStoreMaterials m, Transform solids, System.Random random)
        {
            S.Footprint f = S.FlatTable;
            float h = f.Height;
            parts.Box(m.Black, new Vector3(f.CenterX, 0.04f, f.CenterZ), new Vector3(f.SizeX - 0.10f, 0.08f, f.SizeZ - 0.10f));
            parts.Box(m.DarkWood, new Vector3(f.CenterX, (0.08f + h - 0.04f) / 2f, f.CenterZ), new Vector3(f.SizeX - 0.04f, h - 0.12f, f.SizeZ - 0.04f));
            parts.Box(m.DarkWood, new Vector3(f.CenterX, h - 0.02f, f.CenterZ), new Vector3(f.SizeX, 0.04f, f.SizeZ));
            ApartmentParts.Solid(solids, f.Name, f.Center, f.Size);
            // 三排 × 六疊平放的書（同一疊是同一本），北邊一排有三本攤開在小書架上
            for (int row = 0; row < 3; row++)
            {
                for (int col = 0; col < 6; col++)
                {
                    var p = new Vector3(f.XMin + 0.16f + col * 0.295f, h, f.ZMin + 0.20f + row * 0.26f);
                    if (S.NearItemSlot(p, 0.06f)) continue;
                    if (row == 2 && col % 2 == 1)
                    {
                        G.BookOpen(parts, m, p + Vector3.back * 0.02f, 0f, random.Next(DepartmentStoreTextures.CoverCount));
                        continue;
                    }
                    int cover = random.Next(DepartmentStoreTextures.CoverCount);
                    int count = 2 + random.Next(6);
                    float t = 0f;
                    for (int i = 0; i < count; i++)
                    {
                        float th = 0.022f;
                        G.BookFlat(parts, m, p + Vector3.up * t, (float)(random.NextDouble() - 0.5) * 4f, 0.128f, 0.188f, th, cover);
                        t += th;
                    }
                    if (col % 3 == 0) G.PriceCard(parts, m, p + new Vector3(0.09f, 0f, -0.11f), 180f);
                }
            }
        }
    }
}
