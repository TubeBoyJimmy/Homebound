using System.Collections.Generic;
using UnityEngine;
using Homebound.Runtime.Interactables;
using S = Homebound.Runtime.Locations.AmusementParkSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 遊樂園的幾何小工具：調色盤顏色的方塊、圓柱、球；斜的方形斷面桿子；長椅（照公園長椅的做法）；秋天的樹、灌木、花。
    /// 都加進 <see cref="AmusementParkContext"/> 的合併網格，UV 以公尺計算（調色盤的零件所有頂點用同一格的 UV）。
    /// </summary>
    public static class AmusementParkParts
    {
        // ---- 調色盤顏色的基本形狀 ----

        public static void Box(HomeStreetMeshBuilder mesh, Matrix4x4 frame, Vector3 center, Vector3 size, Vector2 uv, bool bottom = true)
        {
            mesh.AddBoxUv(frame, center, size, uv, bottom);
        }

        public static void Box(HomeStreetMeshBuilder mesh, Vector3 center, Vector3 size, Vector2 uv, bool bottom = true)
        {
            mesh.AddBoxUv(Matrix4x4.identity, center, size, uv, bottom);
        }

        public static void Cylinder(HomeStreetMeshBuilder mesh, Vector3 a, Vector3 b, float radiusA, float radiusB, int sides, Vector2 uv, bool capA = false, bool capB = true)
        {
            int start = mesh.VertexCount;
            mesh.AddCylinder(a, b, radiusA, radiusB, sides, capA, capB);
            mesh.SetUvFrom(start, uv);
        }

        public static void Sphere(HomeStreetMeshBuilder mesh, Vector3 center, Vector3 radii, Vector2 uv, int longitude = 10, int latitude = 6)
        {
            int start = mesh.VertexCount;
            mesh.AddSphere(center, radii, longitude, latitude);
            mesh.SetUvFrom(start, uv);
        }

        public static void Blob(HomeStreetMeshBuilder mesh, Vector3 center, Vector3 radii, float bumpiness, int seed, Vector2 uv, int longitude = 9, int latitude = 6)
        {
            int start = mesh.VertexCount;
            mesh.AddBlob(center, radii, bumpiness, seed, longitude, latitude);
            mesh.SetUvFrom(start, uv);
        }

        /// <summary>從 a 到 b 的方形斷面桿子（寬 width、厚 thickness），frame 裡的座標。</summary>
        public static void Beam(HomeStreetMeshBuilder mesh, Matrix4x4 frame, Vector3 a, Vector3 b, float width, float thickness)
        {
            Vector3 d = b - a;
            float length = d.magnitude;
            if (length < 1e-4f) return;
            Quaternion rotation = Quaternion.FromToRotation(Vector3.up, d / length);
            mesh.AddBox(frame * Matrix4x4.TRS((a + b) / 2f, rotation, Vector3.one), Vector3.zero, new Vector3(width, length, thickness));
        }

        public static void Beam(HomeStreetMeshBuilder mesh, Vector3 a, Vector3 b, float width, float thickness) => Beam(mesh, Matrix4x4.identity, a, b, width, thickness);

        // ---- 長椅（木條的座面、鑄鋁的側框、三條木條的椅背；照公園長椅的做法和尺寸） ----

        public static string BackrestName(S.Bench bench) => bench.Name + "的靠背";
        public static string ArmrestName(S.Bench bench) => bench.Name + "的扶手";

        /// <summary>
        /// 一張長椅：側框、前後腳（前腳比座墊前緣往後縮）、椅背的三條木條；每一格座位是一個看得到的座墊方塊（SeatSpot：縮放是 寬 × 厚 × 深）。
        /// 碰撞體：座墊（SeatSpot 自己的）、椅背、兩端的側框。
        /// </summary>
        public static void Bench(AmusementParkContext c, S.Bench bench)
        {
            AmusementParkMaterials m = c.M;
            Matrix4x4 f = bench.Frame;
            Vector3 at = bench.Center;
            float half = bench.Length / 2f;
            const float endFrame = S.BenchEndFrame;
            const float seatBottom = S.SeatSurfaceHeight - S.SeatThickness;
            const float front = S.SeatDepth / 2f;
            const float rear = -S.SeatDepth / 2f;
            float legFront = front - S.FrontLegSetback;
            float tan = Mathf.Tan(S.BackrestTilt * Mathf.Deg2Rad);
            float cos = Mathf.Cos(S.BackrestTilt * Mathf.Deg2Rad);
            float sin = Mathf.Sin(S.BackrestTilt * Mathf.Deg2Rad);
            HomeStreetMeshBuilder metal = c.Mesh(m.MetalDark, at);
            HomeStreetMeshBuilder wood = c.Mesh(m.BenchWood, at);

            for (int k = 0; k <= bench.Seats; k++)
            {
                bool end = k == 0 || k == bench.Seats;
                float x = k == 0 ? -half + endFrame / 2f : k == bench.Seats ? half - endFrame / 2f : -half + endFrame + k * S.SeatPitch;
                float t = end ? endFrame : 0.03f;
                metal.AddBox(f, new Vector3(x, seatBottom / 2f, legFront - 0.025f), new Vector3(t, seatBottom, 0.05f));
                Beam(metal, f, new Vector3(x, 0f, -S.BenchBackReach + 0.03f), new Vector3(x, seatBottom, rear - 0.02f), t, 0.05f);
                metal.AddBox(f, new Vector3(x, seatBottom - 0.02f, (rear - 0.04f + legFront) / 2f), new Vector3(t, 0.04f, legFront - rear + 0.04f));
                Vector3 b0 = new Vector3(x, seatBottom, rear - 0.045f);
                Vector3 b1 = new Vector3(x, S.BackrestTop - 0.02f, rear - 0.045f - (S.BackrestTop - 0.02f - seatBottom) * tan);
                Beam(metal, f, b0, b1, t, 0.03f);
                if (!end) continue;
                metal.AddBox(f, new Vector3(x, S.ArmrestTop - 0.015f, (-0.27f + legFront) / 2f), new Vector3(0.05f, 0.03f, legFront + 0.27f));
                metal.AddBox(f, new Vector3(x, (S.SeatSurfaceHeight + S.ArmrestTop) / 2f, legFront - 0.03f), new Vector3(0.03f, S.ArmrestTop - S.SeatSurfaceHeight, 0.03f));
            }
            metal.AddBox(f, new Vector3(0f, 0.16f, -0.04f), new Vector3(bench.Length - 2f * endFrame, 0.03f, 0.03f));
            metal.AddBox(f, new Vector3(0f, seatBottom - 0.015f, legFront - 0.02f), new Vector3(bench.Length - 2f * endFrame, 0.03f, 0.03f));

            float span = (S.BackrestTop - S.SeatSurfaceHeight) / cos;
            const int slats = 3;
            const float slatHeight = 0.085f, firstGap = 0.05f;
            float gap = (span - firstGap - slats * slatHeight) / (slats - 1);
            Quaternion tilt = Quaternion.Euler(-S.BackrestTilt, 0f, 0f);
            for (int i = 0; i < slats; i++)
            {
                float s = firstGap + i * (slatHeight + gap) + slatHeight / 2f;
                var face = new Vector3(0f, S.SeatSurfaceHeight + s * cos, rear - s * sin);
                Vector3 center = face + tilt * new Vector3(0f, 0f, -S.BackrestThickness / 2f);
                wood.AddBox(f * Matrix4x4.TRS(center, tilt, Vector3.one), Vector3.zero, new Vector3(bench.Length - 2f * endFrame, slatHeight, S.BackrestThickness));
            }

            foreach (S.Seat seat in S.PlazaSeats)
            {
                if (seat.Owner != bench.Name) continue;
                GameObject cushion = c.Part(c.Seats, seat.Name, seat.CushionCenter, seat.Size, seat.Rotation, m.BenchSeat, collider: true);
                cushion.AddComponent<SeatSpot>().Configure(seat.StandOffset, seat.HipsBackOffset, seat.StandSideOffset);
            }

            float backZ = rear - span * sin - S.BackrestThickness;
            float backBottom = S.SeatSurfaceHeight + 0.01f;
            c.Solid(BackrestName(bench), f, new Vector3(0f, (backBottom + S.BackrestTop) / 2f, (rear - 0.005f + backZ) / 2f),
                new Vector3(bench.Length - 2f * endFrame, S.BackrestTop - backBottom, rear - 0.005f - backZ));
            foreach (float side in new[] { -1f, 1f })
                c.Solid(ArmrestName(bench), f, new Vector3(side * (half - 0.025f), S.ArmrestTop / 2f, (-S.BenchBackReach + 0.03f + legFront) / 2f),
                    new Vector3(0.05f, S.ArmrestTop, legFront + S.BenchBackReach - 0.03f));
        }

        // ---- 植物 ----

        /// <summary>
        /// 一棵秋天的樹（2026-12-10 第八批 W5-B：廣場、攤位後面、步道旁的換成共用的樹，<see cref="TreeBuilder"/>；使用者說樹「不要單純蘑菇頭」）。
        /// foliage 決定樹種：銀杏的黃 → 銀杏、櫸木的橘褐 → 櫸、楓的紅 → 楓、常綠的深綠 → 樟。
        /// 細節：角落的花台的兩棵（<paramref name="near"/>）是中等，其他都是遠景的長法（廣場的樹離玩家 10 公尺以上、晚上；遊樂園的三角形預算 25 萬，中等的長法會超過）。
        /// 園區外圍的遠景（clumps 4、detail 0，110 棵）照舊是低面數的團（換成葉叢會超過三角形的上限；晚上只看得到剪影）。
        /// 亂數照以前的算法消耗一樣多：後面的樹的位置和以前一樣（交辦：樹幹的位置照現在的）。collider = true 時樹幹有碰撞體（大小和以前一樣）。
        /// </summary>
        public static void Tree(AmusementParkContext c, Transform group, Vector3 at, float height, float spread, float crownBottom, Material foliage,
            System.Random r, bool collider, int clumps = 0, int detail = 1, bool near = false)
        {
            if (clumps == 4 && detail == 0)
            {
                BlobTree(c, group, at, height, spread, crownBottom, foliage, r, collider, clumps, detail);
                return;
            }
            if (clumps <= 0) clumps = 5 + r.Next(3);
            for (int i = 0; i < clumps; i++)
            {
                r.NextDouble();
                if (i > 0)
                {
                    r.NextDouble();
                    r.NextDouble();
                    r.NextDouble();
                }
                r.Next();
            }
            AmusementParkNature.For(c, group).Tree(new TreeRequest(KindFor(c, foliage), at, StableSeed(at), height, spread * 1.15f,
                near ? TreeDetail.Mid : TreeDetail.Far));
            if (collider)
            {
                float trunkTop = Mathf.Max(crownBottom + 0.3f, height * 0.45f);
                c.PoleSolid("樹幹", at, trunkTop, 0.10f + height * 0.012f);
            }
        }

        static TreeKind KindFor(AmusementParkContext c, Material foliage)
        {
            if (foliage == c.M.FoliageYellow) return TreeKind.Ichou;
            if (foliage == c.M.FoliageOrange) return TreeKind.Keyaki;
            if (foliage == c.M.FoliageRed) return TreeKind.Momiji;
            return TreeKind.Kusunoki;
        }

        static int StableSeed(Vector3 at) => Mathf.RoundToInt(at.x * 100f) * 73856093 ^ Mathf.RoundToInt(at.z * 100f) * 19349663;

        /// <summary>以前的樹（樹幹、幾根枝、頂端幾團凹凸不平的葉叢）：只剩園區外圍的遠景用。</summary>
        static void BlobTree(AmusementParkContext c, Transform group, Vector3 at, float height, float spread, float crownBottom, Material foliage,
            System.Random r, bool collider, int clumps, int detail)
        {
            AmusementParkMaterials m = c.M;
            float trunkTop = Mathf.Max(crownBottom + 0.3f, height * 0.45f);
            float baseRadius = 0.10f + height * 0.012f;
            Vector3 anchor = group == c.Static ? at : Vector3.zero;
            HomeStreetMeshBuilder bark = c.Mesh(m.Trunk, group, anchor);
            bark.AddCylinder(at + Vector3.down * 0.05f, at + Vector3.up * trunkTop, baseRadius, baseRadius * 0.7f, detail > 0 ? 8 : 5, false, false);
            Vector3 top = at + Vector3.up * trunkTop;
            if (clumps <= 0) clumps = 5 + r.Next(3);
            for (int i = 0; i < clumps; i++)
            {
                float t = (float)i / clumps;
                float angle = t * Mathf.PI * 2f + AmusementParkContext.Range(r, -0.35f, 0.35f);
                float reach = i == 0 ? 0f : spread * AmusementParkContext.Range(r, 0.45f, 0.8f);
                float radius = i == 0 ? spread * 0.62f : spread * AmusementParkContext.Range(r, 0.38f, 0.52f);
                float yHalf = radius * 0.75f;
                float y = i == 0 ? height - yHalf : Mathf.Lerp(crownBottom + yHalf, height - yHalf * 1.2f, AmusementParkContext.Range(r, 0.15f, 0.75f));
                y = Mathf.Max(y, crownBottom + yHalf);
                var clump = new Vector3(at.x + Mathf.Cos(angle) * reach, at.y + y, at.z + Mathf.Sin(angle) * reach);
                if (i > 0 && detail > 0) bark.AddCylinder(top, Vector3.Lerp(top, clump, 0.8f), baseRadius * 0.45f, baseRadius * 0.2f, 5, false, false);
                Material leaves = i % 4 == 3 ? m.FoliageDark : foliage;
                c.Mesh(leaves, group, anchor).AddBlob(clump, new Vector3(radius * 1.1f, yHalf, radius), 0.28f, r.Next(), detail > 0 ? 10 : 7, detail > 0 ? 6 : 4);
            }
            if (collider) c.PoleSolid("樹幹", at, trunkTop, baseRadius);
        }

        /// <summary>灌木（杜鵑之類的低木）：四、五團凹凸不平的小葉叢。沒有碰撞體。</summary>
        public static void Shrub(AmusementParkContext c, Vector3 at, float radius, float height, System.Random r, Material leaves = null)
        {
            int clumps = 4 + r.Next(2);
            for (int i = 0; i < clumps; i++)
            {
                float rr = radius * AmusementParkContext.Range(r, 0.42f, 0.62f);
                float yHalf = Mathf.Min(rr * 0.9f, height / 2f) * AmusementParkContext.Range(r, 0.75f, 1f);
                float angle = (float)i / clumps * Mathf.PI * 2f + AmusementParkContext.Range(r, -0.4f, 0.4f);
                float reach = i == 0 ? 0f : (radius - rr) * AmusementParkContext.Range(r, 0.6f, 1f);
                var offset = new Vector3(Mathf.Cos(angle) * reach, yHalf * 0.85f, Mathf.Sin(angle) * reach);
                Material mat = leaves ?? (i % 2 == 0 ? c.M.FoliageDark : c.M.FoliageGreen);
                c.Mesh(mat, at).AddBlob(at + offset, new Vector3(rr * 1.05f, yHalf, rr), 0.34f, r.Next(), 8, 5);
            }
        }

        /// <summary>
        /// 一片花：在 rect（地面的 x、z 範圍）裡、高度 y 的土上，散著一叢一叢的小花（三色菫、萬壽菊、大波斯菊、葉牡丹的顏色，秋天到初冬的花圃）。
        /// 每叢是幾顆壓扁的小球，顏色從 palette 裡挑；density 是每平方公尺幾叢。
        /// </summary>
        public static void Flowers(AmusementParkContext c, Rect rect, float y, float density, System.Random r, MatteColor[] palette)
        {
            HomeStreetMeshBuilder mesh = c.Mesh(c.M.Matte.Material, new Vector3(rect.center.x, 0f, rect.center.y));
            int count = Mathf.Max(1, Mathf.RoundToInt(rect.width * rect.height * density));
            for (int i = 0; i < count; i++)
            {
                var p = new Vector3(AmusementParkContext.Range(r, rect.xMin + 0.1f, rect.xMax - 0.1f), y, AmusementParkContext.Range(r, rect.yMin + 0.1f, rect.yMax - 0.1f));
                MatteColor color = palette[r.Next(palette.Length)];
                bool kale = color == MatteColor.KalePurple || color == MatteColor.KaleWhite;
                if (kale)
                {
                    // 葉牡丹：外圈綠、中間白或淡紫的一顆圓圓的
                    Blob(mesh, p + Vector3.up * 0.07f, new Vector3(0.16f, 0.08f, 0.16f), 0.35f, r.Next(), AmusementPalette.Uv(MatteColor.Kiwi), 6, 3);
                    Blob(mesh, p + Vector3.up * 0.12f, new Vector3(0.09f, 0.06f, 0.09f), 0.3f, r.Next(), AmusementPalette.Uv(color), 5, 3);
                    continue;
                }
                // 葉子（深綠）上面幾朵花（每朵是很低面數的扁球：從站著的高度看只是一點一點的顏色）
                Blob(mesh, p + Vector3.up * 0.06f, new Vector3(0.11f, 0.06f, 0.11f), 0.4f, r.Next(), AmusementPalette.Uv(MatteColor.ClothOlive), 6, 3);
                int blooms = 3 + r.Next(2);
                for (int k = 0; k < blooms; k++)
                {
                    var q = p + new Vector3(AmusementParkContext.Range(r, -0.08f, 0.08f), AmusementParkContext.Range(r, 0.10f, 0.15f), AmusementParkContext.Range(r, -0.08f, 0.08f));
                    Sphere(mesh, q, new Vector3(0.035f, 0.018f, 0.035f), AmusementPalette.Uv(color), 4, 2);
                }
            }
        }

        /// <summary>花圃：緣石（四邊，碰撞體只在緣石高於 0.3 公尺時才加）、土、花、少數灌木。</summary>
        public static void FlowerBed(AmusementParkContext c, Rect rect, float curbHeight, System.Random r, MatteColor[] palette, float flowerDensity, int shrubs)
        {
            AmusementParkMaterials m = c.M;
            var at = new Vector3(rect.center.x, 0f, rect.center.y);
            HomeStreetMeshBuilder curb = c.Mesh(m.Curb, at);
            const float w = 0.12f;
            curb.AddBoxMinMax(rect.xMin, rect.xMax, -0.05f, curbHeight, rect.yMin, rect.yMin + w, bottom: false);
            curb.AddBoxMinMax(rect.xMin, rect.xMax, -0.05f, curbHeight, rect.yMax - w, rect.yMax, bottom: false);
            curb.AddBoxMinMax(rect.xMin, rect.xMin + w, -0.05f, curbHeight, rect.yMin + w, rect.yMax - w, bottom: false);
            curb.AddBoxMinMax(rect.xMax - w, rect.xMax, -0.05f, curbHeight, rect.yMin + w, rect.yMax - w, bottom: false);
            float soilY = curbHeight - 0.04f;
            c.Mesh(m.Soil, at).AddBoxMinMax(rect.xMin + w, rect.xMax - w, -0.05f, soilY, rect.yMin + w, rect.yMax - w, bottom: false);
            var inner = Rect.MinMaxRect(rect.xMin + w, rect.yMin + w, rect.xMax - w, rect.yMax - w);
            Flowers(c, inner, soilY, flowerDensity, r, palette);
            for (int i = 0; i < shrubs; i++)
            {
                var p = new Vector3(AmusementParkContext.Range(r, inner.xMin + 0.3f, inner.xMax - 0.3f), soilY, AmusementParkContext.Range(r, inner.yMin + 0.3f, inner.yMax - 0.3f));
                Shrub(c, p, Mathf.Min(0.45f, Mathf.Min(inner.width, inner.height) * 0.45f), 0.55f, r);
            }
        }

        /// <summary>秋天到初冬的花圃的顏色。</summary>
        public static readonly MatteColor[] AutumnFlowers =
        {
            MatteColor.FlowerViolet, MatteColor.FlowerYellow, MatteColor.FlowerWhite, MatteColor.FlowerOrange, MatteColor.FlowerMagenta,
            MatteColor.FlowerPink, MatteColor.KalePurple, MatteColor.KaleWhite,
        };
    }
}
