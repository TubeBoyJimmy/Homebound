using UnityEngine;
using Homebound.Runtime.Interactables;
using S = Homebound.Runtime.Locations.BeachSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 海邊的步道：木棧道（步道、展望台、入口的小路、長椅的凹處）、封邊板、石砌的護岸、欄杆、展望台的木樁、三張長椅、路燈。
    /// <para>
    /// 床板是一整片貼圖（<see cref="BeachTextures.Deck"/>：一片一片的板、縫、螺絲、木紋，加上法線貼圖），床板的方向和走的方向垂直
    /// （步道的板子沿著 z、入口小路的板子沿著 x）。欄杆是木頭的扶手和柱子、不鏽鋼的直欄；碰撞體每一段一個（名稱 <see cref="RailingName"/>）。
    /// 長椅和公園的一樣（木條的座板、鑄鋁的側框、背付），每一格是一個座墊方塊（<see cref="SeatSpot"/>）。
    /// </para>
    /// </summary>
    public static class BeachPromenade
    {
        public const string RailingName = "欄杆";
        public const string LampName = "路燈";
        public const string PileName = "展望台的木樁";

        public static string BackrestName(S.Bench bench) => bench.Name + "的靠背";
        public static string ArmrestName(S.Bench bench) => bench.Name + "的扶手";

        public static void Build(BeachContext c)
        {
            BuildDeck(c);
            BuildSeawall(c);
            BuildLookoutStructure(c);
            BuildRailings(c);
            foreach (S.Bench bench in S.Benches) BuildBench(c, bench);
            foreach (float x in S.LampXs) BuildLamp(c, new Vector3(x, S.LandGround, S.LampZ));
        }

        // ---- 床板、封邊板 ----

        static void BuildDeck(BeachContext c)
        {
            BeachMaterials m = c.M;
            float t = S.DeckBoardThickness;
            // 步道、展望台、長椅的凹處：床板沿著 z（和步道的方向垂直）；世界座標投影的 UV：u = x、v = z
            HomeStreetMeshBuilder deck = c.Mesh(m.Deck, Vector3.zero);
            deck.AddBoxMinMax(S.PromenadeWestX, S.PromenadeEastX, -t, 0f, S.PromenadeLandZ, S.PromenadeSeaZ, bottom: false);
            deck.AddBoxMinMax(S.LookoutXMin, S.LookoutXMax, -t, 0f, S.PromenadeSeaZ, S.LookoutSeaZ, bottom: false);
            foreach (S.Bench bench in S.Benches)
            {
                Rect a = bench.Alcove;
                deck.AddBoxMinMax(a.xMin, a.xMax, -t, 0f, a.yMin, a.yMax, bottom: false);
            }
            // 入口的小路：床板沿著 x（和小路的方向垂直）：貼圖轉 90 度（u 沿著 z、v 沿著 −x）
            float x0 = -S.EntryHalfWidth, x1 = S.EntryHalfWidth, z0 = S.EntryFarZ, z1 = S.PromenadeLandZ;
            deck.AddQuad(new Vector3(x1, 0f, z0), new Vector3(x0, 0f, z0), new Vector3(x0, 0f, z1), new Vector3(x1, 0f, z1),
                new Rect(z0, -x1, z1 - z0, x1 - x0));

            // 封邊板（遮住根太）：步道陸地那一側（入口、凹處的地方斷開）、展望台的三面、入口小路的兩側、步道的東端
            HomeStreetMeshBuilder fascia = c.Mesh(m.DeckFascia, Vector3.zero);
            float d = S.DeckFasciaDepth;
            const float th = 0.03f;
            // 陸地那一側：分成幾段（入口的小路、三個凹處）
            var cuts = new System.Collections.Generic.List<(float, float)> { (-S.EntryHalfWidth, S.EntryHalfWidth) };
            foreach (S.Bench bench in S.Benches) cuts.Add((bench.Alcove.xMin, bench.Alcove.xMax));
            cuts.Sort((p, q) => p.Item1.CompareTo(q.Item1));
            float from = S.PromenadeWestX;
            foreach ((float a, float b) in cuts)
            {
                if (a > from) fascia.AddBoxMinMax(from, a, -d, -t, S.PromenadeLandZ - th, S.PromenadeLandZ, bottom: false);
                from = b;
            }
            fascia.AddBoxMinMax(from, S.PromenadeEastX, -d, -t, S.PromenadeLandZ - th, S.PromenadeLandZ, bottom: false);
            foreach (S.Bench bench in S.Benches)
            {
                Rect a = bench.Alcove;
                fascia.AddBoxMinMax(a.xMin, a.xMax, -d, -t, a.yMin - th, a.yMin, bottom: false);
                fascia.AddBoxMinMax(a.xMin - th, a.xMin, -d, -t, a.yMin, a.yMax, bottom: false);
                fascia.AddBoxMinMax(a.xMax, a.xMax + th, -d, -t, a.yMin, a.yMax, bottom: false);
            }
            fascia.AddBoxMinMax(-S.EntryHalfWidth - th, -S.EntryHalfWidth, -d, -t, S.EntryFarZ, S.PromenadeLandZ, bottom: false);
            fascia.AddBoxMinMax(S.EntryHalfWidth, S.EntryHalfWidth + th, -d, -t, S.EntryFarZ, S.PromenadeLandZ, bottom: false);
            fascia.AddBoxMinMax(S.PromenadeEastX, S.PromenadeEastX + th, -d, -t, S.PromenadeLandZ, S.PromenadeSeaZ, bottom: false);
            // 展望台：前面、兩側
            fascia.AddBoxMinMax(S.LookoutXMin, S.LookoutXMax, -d, -t, S.LookoutSeaZ, S.LookoutSeaZ + th, bottom: false);
            fascia.AddBoxMinMax(S.LookoutXMin - th, S.LookoutXMin, -d, -t, S.PromenadeSeaZ, S.LookoutSeaZ + th, bottom: false);
            fascia.AddBoxMinMax(S.LookoutXMax, S.LookoutXMax + th, -d, -t, S.PromenadeSeaZ, S.LookoutSeaZ + th, bottom: false);
        }

        // ---- 石砌的護岸 ----

        /// <summary>
        /// 護岸：步道靠海那一側的邊往下，先是一條混凝土的壓頂（0.22–0.40 公尺），再往下是斜的石砌（每往下 1 公尺往外 0.3 公尺），
        /// 一直埋進沙裡。從步道的西端一直到東端外面 8 公尺（東端外面的護岸看得到、走不到）。
        /// </summary>
        static void BuildSeawall(BeachContext c)
        {
            BeachMaterials m = c.M;
            float x0 = S.PromenadeWestX, x1 = S.SeawallEastX;
            float top = -S.DeckFasciaDepth, capBottom = -0.40f, bottom = S.SeawallToeHeight - 0.45f;
            float z = S.PromenadeSeaZ;
            HomeStreetMeshBuilder cap = c.Mesh(m.Concrete, Vector3.zero);
            cap.AddBoxMinMax(x0, x1, capBottom, top, z - 0.3f, z + 0.04f, bottom: false);
            // 步道東端外面：護岸的頂（沒有床板）也是混凝土
            cap.AddBoxMinMax(S.PromenadeEastX, x1, top, 0f, z - 1.2f, z + 0.04f, bottom: false);
            float zTop = z + 0.04f;
            float zBottom = zTop + S.SeawallBatter * (capBottom - bottom);
            HomeStreetMeshBuilder stone = c.Mesh(m.Stone, Vector3.zero);
            // 斜面（朝海、稍微朝上）：從壓頂的下緣到埋在沙裡的地方
            BeachShapes.Quad(stone, new Vector3(x0, capBottom, zTop), new Vector3(x1, capBottom, zTop), new Vector3(x1, bottom, zBottom), new Vector3(x0, bottom, zBottom),
                new Vector3(0f, S.SeawallBatter, 1f));
            // 石砌的貼圖：濕的那一條對齊護岸的腳（世界座標投影的 v 在腳的位置剛好是一張的開頭）
            Vector3 n = new Vector3(0f, S.SeawallBatter, 1f).normalized;
            Vector3 up = (Vector3.up - n * Vector3.Dot(Vector3.up, n)).normalized;
            float toeY = S.SeawallToeHeight;
            Vector3 toe = new Vector3(0f, toeY, zTop + S.SeawallBatter * (capBottom - toeY));
            float vToe = Vector3.Dot(toe, up) / BeachTextures.StoneTileHeight;
            m.Stone.SetTextureOffset("_BaseMap", new Vector2(0f, -Mathf.Repeat(vToe, 1f)));
            // 東端外面的護岸的收尾：往陸地轉回去的一小段牆
            BeachShapes.Quad(stone, new Vector3(x1, top, z - 1.2f), new Vector3(x1, top, zTop), new Vector3(x1, bottom, zBottom), new Vector3(x1, bottom, z - 1.2f), Vector3.right);
        }

        // ---- 展望台的下面 ----

        /// <summary>展望台的木樁（直徑 25 公分，四支）和下面的兩根大梁。</summary>
        static void BuildLookoutStructure(BeachContext c)
        {
            BeachMaterials m = c.M;
            HomeStreetMeshBuilder pile = c.Mesh(m.Pile, Vector3.zero);
            float under = -S.DeckFasciaDepth;
            foreach (float x in new[] { S.LookoutXMin + 0.35f, S.LookoutXMax - 0.35f })
            {
                foreach (float z in new[] { S.PromenadeSeaZ + 0.75f, S.LookoutSeaZ - 0.3f })
                {
                    float ground = S.GroundHeight(x, z);
                    var b = new Vector3(x, ground - 0.4f, z);
                    pile.AddCylinder(b, new Vector3(x, under, z), 0.125f, 0.12f, 12, false, false);
                }
            }
            foreach (float z in new[] { S.PromenadeSeaZ + 0.75f, S.LookoutSeaZ - 0.3f })
                pile.AddBoxMinMax(S.LookoutXMin + 0.1f, S.LookoutXMax - 0.1f, under - 0.22f, under, z - 0.09f, z + 0.09f);
        }

        // ---- 欄杆 ----

        static void BuildRailings(BeachContext c)
        {
            float z = S.RailingZ;
            // 靠海那一側：西端到展望台、展望台到東端
            Run(c, new Vector3(S.RailingWestX, 0f, z), new Vector3(S.LookoutWestRailX, 0f, z));
            Run(c, new Vector3(S.LookoutEastRailX, 0f, z), new Vector3(S.EndRailingX, 0f, z));
            // 展望台：兩側、前面
            Run(c, new Vector3(S.LookoutWestRailX, 0f, z), new Vector3(S.LookoutWestRailX, 0f, S.LookoutRailZ));
            Run(c, new Vector3(S.LookoutWestRailX, 0f, S.LookoutRailZ), new Vector3(S.LookoutEastRailX, 0f, S.LookoutRailZ));
            Run(c, new Vector3(S.LookoutEastRailX, 0f, S.LookoutRailZ), new Vector3(S.LookoutEastRailX, 0f, z));
            // 東端：橫過整個步道
            Run(c, new Vector3(S.EndRailingX, 0f, z), new Vector3(S.EndRailingX, 0f, S.PromenadeLandZ + 0.1f));
        }

        /// <summary>
        /// 一段直的欄杆（a 到 b，水平）：兩端和中間每 2 公尺以內一支木柱、木頭的扶手（寬 14 公分）、下橫木、不鏽鋼的直欄（間隔 12 公分）。
        /// 碰撞體是整段一個方塊（地面到扶手的上緣）。
        /// </summary>
        static void Run(BeachContext c, Vector3 a, Vector3 b)
        {
            BeachMaterials m = c.M;
            Vector3 along = b - a;
            float length = along.magnitude;
            if (length < 0.05f) return;
            Vector3 dir = along / length;
            var rotation = Quaternion.LookRotation(dir, Vector3.up);
            Matrix4x4 f = Matrix4x4.TRS(a, rotation, Vector3.one); // 欄杆自己的座標：+Z 沿著欄杆
            Vector3 mid = (a + b) / 2f;
            HomeStreetMeshBuilder post = c.Mesh(m.PostWood, mid);
            HomeStreetMeshBuilder rail = c.Mesh(m.RailWood, mid);
            HomeStreetMeshBuilder steel = c.Mesh(m.Steel, mid);
            float h = S.RailingHeight, hw = S.HandrailWidth, ht = S.HandrailThickness, ps = S.RailPostSize;
            int spans = Mathf.Max(1, Mathf.CeilToInt(length / S.RailPostSpacing - 1e-3f));
            float spacing = length / spans;
            for (int i = 0; i <= spans; i++)
            {
                float s = i * spacing;
                post.AddBox(f, new Vector3(0f, (h - ht) / 2f, s), new Vector3(ps, h - ht, ps), bottom: false);
            }
            // 扶手（上緣 1.10）、下橫木
            rail.AddBox(f, new Vector3(0f, h - ht / 2f, length / 2f), new Vector3(hw, ht, length + ps));
            rail.AddBox(f, new Vector3(0f, S.BottomRailHeight - 0.02f, length / 2f), new Vector3(0.07f, 0.045f, length));
            // 直欄：柱子之間
            for (int i = 0; i < spans; i++)
            {
                float s0 = i * spacing + ps / 2f, s1 = (i + 1) * spacing - ps / 2f;
                int count = Mathf.Max(1, Mathf.RoundToInt((s1 - s0) / S.BalusterSpacing));
                float step = (s1 - s0) / count;
                for (int k = 1; k < count; k++)
                {
                    Vector3 p = f.MultiplyPoint3x4(new Vector3(0f, 0f, s0 + k * step));
                    steel.AddCylinder(p + Vector3.up * (S.BottomRailHeight + 0.002f), p + Vector3.up * (h - ht), S.BalusterRadius, S.BalusterRadius, 6, false, false);
                }
                // 直欄上端的扁鐵（扶手下面）
                steel.AddBox(f, new Vector3(0f, h - ht - 0.012f, (s0 + s1) / 2f), new Vector3(0.03f, 0.024f, s1 - s0));
            }
            c.Solid(RailingName, f, new Vector3(0f, h / 2f, length / 2f), new Vector3(Mathf.Max(hw, ps), h, length + ps));
        }

        // ---- 長椅（和公園的一樣） ----

        static void BuildBench(BeachContext c, S.Bench bench)
        {
            BeachMaterials m = c.M;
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
            HomeStreetMeshBuilder metal = c.Mesh(m.BenchFrame, at);
            HomeStreetMeshBuilder wood = c.Mesh(m.BenchWood, at);

            for (int k = 0; k <= bench.Seats; k++)
            {
                bool end = k == 0 || k == bench.Seats;
                float x = k == 0 ? -half + endFrame / 2f : k == bench.Seats ? half - endFrame / 2f : -half + endFrame + k * S.SeatPitch;
                float t = end ? endFrame : 0.03f;
                metal.AddBox(f, new Vector3(x, seatBottom / 2f, legFront - 0.025f), new Vector3(t, seatBottom, 0.05f), bottom: false);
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

            foreach (S.Seat seat in S.Seats)
            {
                if (seat.BenchName != bench.Name) continue;
                GameObject cushion = BeachContext.Part(c.Seats, seat.Name, seat.CushionCenter, new Vector3(S.SeatWidth, S.SeatThickness, S.SeatDepth),
                    bench.Rotation, m.BenchSeat, collider: true, shadows: true);
                cushion.AddComponent<SeatSpot>().Configure(S.StandOffset, S.HipsBackOffset);
            }

            float backZ = rear - span * sin - S.BackrestThickness;
            float backBottom = S.SeatSurfaceHeight + 0.01f;
            c.Solid(BackrestName(bench), f, new Vector3(0f, (backBottom + S.BackrestTop) / 2f, (rear - 0.005f + backZ) / 2f),
                new Vector3(bench.Length - 2f * endFrame, S.BackrestTop - backBottom, rear - 0.005f - backZ));
            foreach (float side in new[] { -1f, 1f })
                c.Solid(ArmrestName(bench), f, new Vector3(side * (half - 0.025f), S.ArmrestTop / 2f, (-S.BenchBackReach + 0.03f + legFront) / 2f),
                    new Vector3(0.05f, S.ArmrestTop, legFront + S.BenchBackReach - 0.03f));
        }

        static void Beam(HomeStreetMeshBuilder mesh, Matrix4x4 frame, Vector3 a, Vector3 b, float width, float thickness)
        {
            Vector3 d = b - a;
            float length = d.magnitude;
            if (length < 1e-4f) return;
            Quaternion rotation = Quaternion.FromToRotation(Vector3.up, d / length);
            mesh.AddBox(frame * Matrix4x4.TRS((a + b) / 2f, rotation, Vector3.one), Vector3.zero, new Vector3(width, length, thickness));
        }

        // ---- 路燈 ----

        /// <summary>
        /// 步道的路燈：底座、往上變細的燈柱（燈具高 <see cref="BeachSpec.LampHeight"/>）、頂上一個圓筒形的燈具（玻璃罩、帽子）。
        /// 傍晚還沒亮（玻璃罩不發光、沒有燈）；日落之後的那一組（<see cref="BeachTimeOfDay.LampsOn"/>）才發光、加一盞往下照的燈。
        /// </summary>
        static void BuildLamp(BeachContext c, Vector3 b)
        {
            BeachMaterials m = c.M;
            float glassBottom = S.LampHeight - 0.2f, glassTop = S.LampHeight + 0.12f;
            HomeStreetMeshBuilder pole = c.Mesh(m.LampPole, b);
            pole.AddCylinder(b + Vector3.down * 0.05f, b + Vector3.up * 0.40f, 0.12f, 0.10f, 12, false, true);
            pole.AddCylinder(b + Vector3.up * 0.40f, b + Vector3.up * (glassBottom - 0.05f), S.LampPoleRadius, 0.05f, 10, false, false);
            pole.AddCylinder(b + Vector3.up * (glassBottom - 0.07f), b + Vector3.up * glassBottom, 0.10f, 0.13f, 14, true, true);
            c.Mesh(m.LampGlass, b).AddCylinder(b + Vector3.up * glassBottom, b + Vector3.up * glassTop, 0.12f, 0.12f, 14, false, false);
            pole.AddCylinder(b + Vector3.up * glassTop, b + Vector3.up * (glassTop + 0.14f), 0.21f, 0.05f, 14, true, true);
            c.PoleSolid(LampName, b, glassTop + 0.14f, S.LampPoleRadius + 0.01f);
            if (c.Time.LampsOn)
                c.Point(LampName + "的光", b + Vector3.up * (glassBottom + 0.1f), 12f, 2.5f, new Color(1f, 0.85f, 0.68f));
        }
    }
}
