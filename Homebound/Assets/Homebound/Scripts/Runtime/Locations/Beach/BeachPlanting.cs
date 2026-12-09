using System.Collections.Generic;
using UnityEngine;
using S = Homebound.Runtime.Locations.BeachSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 海邊的植物和防砂的東西：
    /// <list type="bullet">
    /// <item>防風林的黑松（[K1]：海岸的防風、防潮林）：步道後面和西端沙地後面，樹幹被海風吹得往陸地斜、往上分枝，一團一團扁平的針葉叢。
    /// 高 7–12 公尺（種在海邊的防風林，比自然長的矮；推估）。樹幹有碰撞體。更遠的地方是一條便宜的樹林剪影。</item>
    /// <item>芒草（[G1]：高 1–2 公尺、秋天出穗，穗結種之後變銀白）：步道陸地那一側的植栽帶、西端沙地的邊上，整叢被海風吹得往陸地歪。</item>
    /// <item>枯黃的海邊的草（低，20 公分以下）：濱崖的頂、砂丘上。</item>
    /// <item>防砂的竹籬（堆砂垣）：西端沙地的後面和西邊（高 0.9 公尺）。有碰撞體。</item>
    /// </list>
    /// 植物都不在可走範圍裡（測試會檢查膝蓋到頭的高度沒有任何網格伸進可走範圍）。
    /// </summary>
    public static class BeachPlanting
    {
        public const string TrunkName = "樹幹";
        public const string FenceName = "竹籬";

        /// <summary>步道陸地那一側的植栽帶：步道的邊往陸地 0.15–1.6 公尺。</summary>
        public const float StripNearZ = S.PromenadeLandZ - 0.15f;
        public const float StripFarZ = S.PromenadeLandZ - 1.6f;
        /// <summary>防砂的竹籬：西端沙地的後面（z）、西邊（x）。</summary>
        public const float FenceBackZ = S.PlateauLandZ - 0.15f;
        public const float FenceWestX = S.PlateauWestX - 0.3f;
        public const float FenceHeight = 0.9f;

        public static void Build(BeachContext c)
        {
            var r = new System.Random(c.Seed + 41);
            BuildPines(c, r);
            BuildFarForest(c, r);
            BuildSusuki(c, r);
            BuildLowGrass(c, r);
            BuildFences(c);
        }

        // ---- 黑松 ----

        /// <summary>樹的位置能不能種：避開入口的小路、長椅的凹處、路燈、植栽帶、西端沙地的可走範圍和竹籬。</summary>
        static bool CanPlantTree(Vector3 p)
        {
            if (Mathf.Abs(p.x) < S.EntryHalfWidth + 1.6f && p.z > S.EntryFarZ) return false;
            if (p.x >= S.PromenadeWestX - 0.5f)
            {
                if (p.z > StripFarZ - 0.8f) return false;
                foreach (S.Bench b in S.Benches)
                    if (Mathf.Abs(p.x - b.Center.x) < S.AlcoveHalfWidth + 1.2f && p.z > S.PromenadeLandZ - S.AlcoveDepth - 1.4f) return false;
                foreach (float x in S.LampXs)
                    if (Mathf.Abs(p.x - x) < 1.5f && p.z > S.LampZ - 1.6f) return false;
            }
            else if (p.z > FenceBackZ - 0.9f || p.x < FenceWestX - 60f) return false;
            return true;
        }

        /// <summary>入口小路兩邊、靠步道的兩棵黑松（從 start 往海看，兩棵樹框住步道和海）。</summary>
        public static readonly Vector3[] GatePines = { new Vector3(-3.5f, 0f, -3.2f), new Vector3(3.8f, 0f, -4.4f) };

        static void BuildPines(BeachContext c, System.Random r)
        {
            foreach (Vector3 gate in GatePines)
            {
                Vector3 g = gate;
                g.y = S.GroundHeight(g.x, g.z);
                Pine(c, g, BeachShapes.Range(r, 9f, 10.5f), r, true);
            }
            float[] rows = { -3.4f, -7.4f, -11.8f, -17.5f };
            for (int row = 0; row < rows.Length; row++)
            {
                float spacing = row < 2 ? 4.6f : 5.6f;
                float startX = -46f + (row % 2) * spacing * 0.5f;
                for (float x = startX; x < 38f; x += spacing)
                {
                    var p = new Vector3(x + BeachShapes.Range(r, -1.2f, 1.2f), 0f, rows[row] + BeachShapes.Range(r, -1.0f, 1.0f));
                    if (p.x < S.PromenadeWestX) p.z -= 0.8f; // 沙地後面：竹籬再往後
                    if (!CanPlantTree(p)) continue;
                    bool nearGate = false;
                    foreach (Vector3 gate in GatePines)
                        if (Vector3.Distance(new Vector3(p.x, 0f, p.z), gate) < 3f) nearGate = true;
                    if (nearGate) continue;
                    p.y = S.GroundHeight(p.x, p.z);
                    float height = BeachShapes.Range(r, 7f, 11.5f) + (row >= 3 ? 1.0f : 0f);
                    Pine(c, p, height, r, row <= 1);
                }
            }
        }

        /// <summary>
        /// 一棵黑松：彎的樹幹（被海風吹得往陸地斜，基部粗 0.16–0.24 公尺）、上半部往外分出的枝、枝端扁平的針葉叢（深淺兩種綠）。
        /// 第一、二排（靠步道）的樹下面的枝比較高（步道上方不會碰到頭），後面的樹比較茂密。
        /// </summary>
        static void Pine(BeachContext c, Vector3 at, float height, System.Random r, bool front)
        {
            BeachMaterials m = c.M;
            HomeStreetMeshBuilder bark = c.Mesh(m.Bark, at);
            float baseRadius = 0.14f + height * 0.008f + BeachShapes.Range(r, 0f, 0.04f);
            // 樹幹的彎：往陸地（−Z）斜，再往上稍微彎回來
            float lean = r.NextDouble() < 0.3 ? BeachShapes.Range(r, 0.1f, 0.5f) : BeachShapes.Range(r, 0.6f, 1.9f);
            float sideLean = BeachShapes.Range(r, -0.9f, 0.9f);
            const int segments = 6;
            var points = new Vector3[segments + 1];
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float bend = Mathf.Sin(t * Mathf.PI * 0.75f);
                points[i] = at + new Vector3(sideLean * bend, height * 0.72f * t, -lean * bend);
            }
            for (int i = 0; i < segments; i++)
            {
                float r0 = baseRadius * (1f - 0.55f * i / segments), r1 = baseRadius * (1f - 0.55f * (i + 1) / segments);
                // 每一段往兩頭多伸 3 公分，彎的地方接縫不會露出縫
                Vector3 axis = (points[i + 1] - points[i]).normalized;
                bark.AddCylinder(points[i] - axis * (i == 0 ? 0.12f : 0.03f), points[i + 1] + axis * (i == segments - 1 ? 0f : 0.03f), r0, r1, 8, false, i == segments - 1);
            }
            Vector3 top = points[segments];
            c.PoleSolid(TrunkName, at, height * 0.6f, baseRadius);

            // 枝和針葉叢：樹冠在樹高的 45%–100%（前排從 55% 開始）
            int clumps = 5 + r.Next(3);
            float crownBottom = height * (front ? 0.58f : 0.45f);
            for (int i = 0; i < clumps; i++)
            {
                float t = clumps <= 1 ? 1f : i / (float)(clumps - 1);
                float angle = i * 2.39996f + BeachShapes.Range(r, -0.4f, 0.4f);
                float y = Mathf.Lerp(crownBottom, height * 0.96f, t);
                float reach = Mathf.Lerp(height * 0.26f, height * 0.08f, t) * BeachShapes.Range(r, 0.7f, 1.15f);
                // 往陸地那一側長得多（海風）
                var outDir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle) * 0.8f - 0.35f).normalized;
                Vector3 trunkPoint = Vector3.Lerp(at, top, Mathf.InverseLerp(0f, height * 0.72f, Mathf.Min(y - 0.6f, height * 0.72f)));
                trunkPoint.y = at.y + Mathf.Min(y - 0.6f, height * 0.72f);
                Vector3 tip = new Vector3(trunkPoint.x, at.y + y, trunkPoint.z) + outDir * reach;
                bark.AddCylinder(trunkPoint, tip, baseRadius * 0.38f, baseRadius * 0.14f, 5, false, false);
                float padRadius = Mathf.Lerp(1.5f, 0.9f, t) * BeachShapes.Range(r, 0.8f, 1.15f) * (height / 9f);
                float padHalf = padRadius * BeachShapes.Range(r, 0.30f, 0.40f);
                Material leaves = (i + r.Next(2)) % 3 == 0 ? m.NeedlesDark : m.Needles;
                // 一片針葉叢是兩、三團擠在一起（輪廓不規則，不是一顆完整的圓餅）
                int subs = front ? 2 + r.Next(2) : 1 + r.Next(2);
                for (int k = 0; k < subs; k++)
                {
                    var offset = new Vector3(BeachShapes.Range(r, -0.45f, 0.45f) * padRadius, BeachShapes.Range(r, -0.2f, 0.25f) * padHalf,
                        BeachShapes.Range(r, -0.45f, 0.45f) * padRadius);
                    float k0 = BeachShapes.Range(r, 0.55f, 0.8f);
                    c.Mesh(leaves, at).AddBlob(tip + Vector3.up * padHalf * 0.3f + offset, new Vector3(padRadius * k0, padHalf * BeachShapes.Range(r, 0.8f, 1.15f), padRadius * k0 * 0.9f),
                        0.48f, r.Next(), 7, front ? 5 : 4);
                }
            }
            // 頂上一團
            c.Mesh(m.Needles, at).AddBlob(top + Vector3.up * height * 0.24f, new Vector3(height * 0.12f, height * 0.06f, height * 0.11f), 0.45f, r.Next(), 7, 4);
        }

        /// <summary>
        /// 遠的樹林（剪影）：近的黑松後面、沿著海岸往東西延伸的防風林。一團一團的樹冠排成一長條，底下幾根看得到的樹幹；很便宜（沒有碰撞體）。
        /// </summary>
        static void BuildFarForest(BeachContext c, System.Random r)
        {
            BeachMaterials m = c.M;
            // 近的黑松後面（z −34 到 −60）、和兩邊延伸出去的海岸（|x| 45 到 1250）
            for (float x = -1250f; x <= 1250f;)
            {
                float ax = Mathf.Abs(x);
                float step = ax < 60f ? 5f : Mathf.Lerp(6f, 40f, BeachNoise.Smooth(60f, 1250f, ax));
                float zFront = ax < 46f ? -22f : -4.5f - Mathf.Min(ax * 0.004f, 3f);
                int layers = ax < 46f ? 3 : ax < 150f ? 2 : 1;
                for (int k = 0; k < layers; k++)
                {
                    float z = zFront - k * 9f - BeachShapes.Range(r, 0f, 4f);
                    float h = BeachShapes.Range(r, 8f, 12.5f) * (1f + Mathf.Min(ax / 1500f, 0.6f));
                    float ground = S.GroundHeight(x, z);
                    var p = new Vector3(x + BeachShapes.Range(r, -step * 0.3f, step * 0.3f), ground, z);
                    if (Mathf.Abs(p.x) < S.EntryHalfWidth + 2.2f && z > S.EntryFarZ - 2f) continue; // 入口的小路從林子中間穿過去
                    float w = Mathf.Max(step * 0.85f, 4f);
                    // 遠的樹林全部合成一個網格（很遠、一直看得到，分區塊只會多出很多個 Renderer）
                    c.Mesh(m.ForestFar, Vector3.zero).AddBlob(p + Vector3.up * h * 0.72f, new Vector3(w * 0.8f, h * 0.28f, w * 0.7f), 0.35f, r.Next(), 6, 4);
                    if (ax < 200f && k <= 1) c.Mesh(m.Bark, p).AddCylinder(p, p + Vector3.up * h * 0.6f, 0.18f, 0.12f, 6, false, false);
                }
                x += step;
            }
        }

        // ---- 芒草 ----

        static void BuildSusuki(BeachContext c, System.Random r)
        {
            var spots = new List<Vector3>();
            // 植栽帶：步道的西端到東端，避開入口、凹處、路燈
            for (float x = S.PromenadeWestX + 1.2f; x < S.PromenadeEastX - 0.5f; x += BeachShapes.Range(r, 0.9f, 1.5f))
            {
                if (Mathf.Abs(x) < S.EntryHalfWidth + 0.5f) continue;
                bool blocked = false;
                foreach (S.Bench b in S.Benches)
                    if (Mathf.Abs(x - b.Center.x) < S.AlcoveHalfWidth + 0.45f) blocked = true;
                foreach (float lx in S.LampXs)
                    if (Mathf.Abs(x - lx) < 0.6f) blocked = true;
                if (blocked) continue;
                spots.Add(new Vector3(x, 0f, BeachShapes.Range(r, StripFarZ + 0.35f, StripNearZ - 0.6f)));
            }
            // 入口小路的兩邊（林子的邊上）
            foreach (float side in new[] { -1f, 1f })
                for (float z = -11f; z < -2.4f; z += BeachShapes.Range(r, 2.4f, 3.2f))
                    spots.Add(new Vector3(side * (S.EntryHalfWidth + 0.75f), 0f, z));
            // 西端沙地：竹籬的前面、西邊
            for (float x = S.PlateauWestX + 1.4f; x < S.PromenadeWestX - 1f; x += BeachShapes.Range(r, 2.2f, 3.4f))
                spots.Add(new Vector3(x, 0f, FenceBackZ - 0.75f));
            for (float z = -1.5f; z < 6.8f; z += BeachShapes.Range(r, 2.4f, 3.4f))
                spots.Add(new Vector3(FenceWestX - 0.8f, 0f, z));
            // 砂丘往護岸落下去的斜面上（步道西端的海那一側，看夕陽、撿貝殼時看得到）
            spots.Add(new Vector3(-24.6f, 0f, 6.6f));
            spots.Add(new Vector3(-23.8f, 0f, 8.4f));
            foreach (Vector3 spot in spots)
            {
                Vector3 p = spot;
                p.y = S.GroundHeight(p.x, p.z);
                Susuki(c, p, r);
            }
        }

        /// <summary>
        /// 一叢芒草：根部 25 公分的範圍裡十幾片細長的葉子（往外彎垂）、六到九根花莖（高 1.1–1.6 公尺），頂上一束往下垂的穗（20–30 公分、十幾支分枝 [G1]，
        /// 這裡做六支）。整叢被海風吹得往陸地（−Z）歪。
        /// </summary>
        static void Susuki(BeachContext c, Vector3 at, System.Random r)
        {
            BeachMaterials m = c.M;
            HomeStreetMeshBuilder leaf = c.Mesh(m.SusukiLeaf, at);
            HomeStreetMeshBuilder plume = c.Mesh(m.SusukiPlume, at);
            var wind = new Vector3(BeachShapes.Range(r, -0.25f, 0.25f), 0f, -1f).normalized;
            int leaves = 14 + r.Next(6);
            for (int i = 0; i < leaves; i++)
            {
                float angle = (float)r.NextDouble() * Mathf.PI * 2f;
                var outDir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 root = at + outDir * BeachShapes.Range(r, 0f, 0.13f);
                Vector3 up = (Vector3.up * 1.6f + outDir * 0.5f + wind * 0.35f).normalized;
                Vector3 droop = (outDir + wind * 0.6f + Vector3.down * 0.6f).normalized;
                BeachShapes.Blade(leaf, root, up, droop, BeachShapes.Range(r, 0.7f, 1.15f), BeachShapes.Range(r, 0.45f, 0.75f), 0.018f, 3);
            }
            int stems = 5 + r.Next(3);
            for (int i = 0; i < stems; i++)
            {
                float angle = (float)r.NextDouble() * Mathf.PI * 2f;
                var outDir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 root = at + outDir * BeachShapes.Range(r, 0f, 0.08f);
                float height = BeachShapes.Range(r, 1.2f, 1.75f);
                Vector3 lean = (Vector3.up + wind * BeachShapes.Range(r, 0.15f, 0.35f) + outDir * 0.1f).normalized;
                Vector3 tip = root + lean * height;
                BeachShapes.Blade(leaf, root, lean, lean, height, 0f, 0.006f, 2);
                // 穗：從頂上往下垂的幾支（逆光時發亮）
                int branches = 8;
                for (int k = 0; k < branches; k++)
                {
                    float a = k * Mathf.PI * 2f / branches + BeachShapes.Range(r, -0.3f, 0.3f);
                    var spread = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 start = tip - lean * BeachShapes.Range(r, 0f, 0.12f);
                    Vector3 down = (spread * 0.3f + wind * 1.0f + Vector3.down * 0.8f).normalized;
                    BeachShapes.Blade(plume, start, (lean + spread * 0.2f + wind * 0.2f).normalized, down, BeachShapes.Range(r, 0.22f, 0.32f), 0.8f, 0.013f, 3);
                }
            }
        }

        /// <summary>枯黃的低矮的草（20 公分以下）：濱崖的頂、砂丘上，一小撮一小撮。</summary>
        static void BuildLowGrass(BeachContext c, System.Random r)
        {
            HomeStreetMeshBuilder grass = c.Mesh(c.M.DryGrass, new Vector3(-32f, 0f, 0f));
            for (int i = 0; i < 70; i++)
            {
                Vector3 p;
                if (i < 30) p = new Vector3(BeachShapes.Range(r, S.PlateauWestX, S.PromenadeWestX - 0.6f), 0f, BeachShapes.Range(r, S.PlateauWalkSeaZ + 0.1f, S.ScarpZ - 0.05f));
                else if (i < 50) p = new Vector3(BeachShapes.Range(r, -60f, S.PlateauWestX - 1f), 0f, BeachShapes.Range(r, -2f, S.ScarpZ - 0.1f));
                else p = new Vector3(BeachShapes.Range(r, -25.4f, -22.8f), 0f, BeachShapes.Range(r, 4.2f, 9.5f));
                p.y = S.GroundHeight(p.x, p.z);
                int blades = 5 + r.Next(5);
                for (int k = 0; k < blades; k++)
                {
                    float a = (float)r.NextDouble() * Mathf.PI * 2f;
                    var outDir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 up = (Vector3.up + outDir * 0.5f).normalized;
                    BeachShapes.Blade(grass, p + outDir * 0.03f, up, (outDir + Vector3.down * 0.3f).normalized, BeachShapes.Range(r, 0.10f, 0.18f), 0.5f, 0.008f, 2);
                }
            }
        }

        // ---- 竹籬 ----

        /// <summary>
        /// 防砂的竹籬（堆砂垣）：細的竹子一支一支並排（間隔 6 公分，留縫讓風和沙過去），上下兩條橫的竹子綁住；高 0.9 公尺。
        /// 西端沙地的後面（沿著 x）和西邊（沿著 z）。碰撞體每一段一個。
        /// </summary>
        static void BuildFences(BeachContext c)
        {
            Fence(c, new Vector3(S.PlateauWestX - 0.3f, 0f, FenceBackZ), new Vector3(S.PromenadeWestX - 0.3f, 0f, FenceBackZ));
            Fence(c, new Vector3(FenceWestX, 0f, FenceBackZ), new Vector3(FenceWestX, 0f, S.ScarpZ - 0.2f));
        }

        static void Fence(BeachContext c, Vector3 a, Vector3 b)
        {
            HomeStreetMeshBuilder bamboo = c.Mesh(c.M.Bamboo, (a + b) / 2f);
            Vector3 dir = (b - a).normalized;
            float length = Vector3.Distance(a, b);
            var r = new System.Random(Mathf.RoundToInt(a.x * 31f + a.z * 17f));
            for (float s = 0f; s <= length; s += 0.06f)
            {
                Vector3 p = a + dir * s;
                float ground = S.GroundHeight(p.x, p.z);
                float h = FenceHeight + BeachShapes.Range(r, -0.08f, 0.05f);
                Vector3 tilt = new Vector3(BeachShapes.Range(r, -0.02f, 0.02f), 1f, BeachShapes.Range(r, -0.02f, 0.02f)).normalized;
                bamboo.AddCylinder(new Vector3(p.x, ground - 0.1f, p.z), new Vector3(p.x, ground, p.z) + tilt * h, 0.012f, 0.010f, 5, false, true);
            }
            foreach (float y in new[] { 0.25f, 0.7f })
            {
                Vector3 p0 = a + Vector3.up * (S.GroundHeight(a.x, a.z) + y), p1 = b + Vector3.up * (S.GroundHeight(b.x, b.z) + y);
                Vector3 offset = Vector3.Cross(Vector3.up, dir) * 0.02f;
                bamboo.AddCylinder(p0 - offset, p1 - offset, 0.014f, 0.014f, 6, true, true);
            }
            Vector3 mid = (a + b) / 2f;
            float midGround = S.GroundHeight(mid.x, mid.z);
            c.Solid(FenceName, new Vector3(mid.x, midGround + FenceHeight / 2f, mid.z), new Vector3(Mathf.Abs(dir.x) * length + 0.06f, FenceHeight, Mathf.Abs(dir.z) * length + 0.06f));
        }
    }
}
