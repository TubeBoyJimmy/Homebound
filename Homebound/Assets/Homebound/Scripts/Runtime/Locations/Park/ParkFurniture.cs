using UnityEngine;
using Homebound.Runtime.Interactables;
using S = Homebound.Runtime.Locations.ParkSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 公園的家具：四張長椅（<see cref="ParkSpec.Benches"/>）、飲水台、告示牌、入口的門柱和車止め。
    /// <para>
    /// 長椅：鑄鋁的側框（兩端有扶手，座位和座位之間也有一支框）、木條的椅背（三條、往後仰）、座位下面是空的。
    /// 每一格座位是一個看得到的座墊方塊（<see cref="SeatSpot"/>，縮放是 寬 × 厚 × 深、forward 是面向）：頂面就是座面（0.46 公尺），
    /// 木條的線畫在貼圖上，座面沒有真的縫。前腳、橫桿都比座墊前緣往後縮（<see cref="ParkSpec.FrontLegSetback"/>）。
    /// 碰撞體：座墊（SeatSpot 自己的）、椅背、兩端的側框；名字見 <see cref="BackrestName"/>、<see cref="ArmrestName"/>。
    /// </para>
    /// </summary>
    public static class ParkFurniture
    {
        public const string FountainName = "飲水台";
        public const string BoardName = "告示牌";
        public const string PillarName = "門柱";
        public const string BollardName = "車止め";

        public static string BackrestName(S.Bench bench) => bench.Name + "的靠背";
        public static string ArmrestName(S.Bench bench) => bench.Name + "的扶手";

        public static void Build(ParkContext c)
        {
            foreach (S.Bench bench in S.Benches) BuildBench(c, bench);
            BuildFountain(c);
            BuildBoard(c);
            BuildEntrance(c);
        }

        // ---- 長椅 ----

        static void BuildBench(ParkContext c, S.Bench bench)
        {
            ParkMaterials m = c.M;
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

            // 側框：兩端（含扶手）和座位之間（座位的分界線下面）
            for (int k = 0; k <= bench.Seats; k++)
            {
                bool end = k == 0 || k == bench.Seats;
                float x = k == 0 ? -half + endFrame / 2f : k == bench.Seats ? half - endFrame / 2f : -half + endFrame + k * S.SeatPitch;
                float t = end ? endFrame : 0.03f;
                // 前腳（比座墊前緣往後縮）、後腳（斜的，撐住後仰的椅背）
                metal.AddBox(f, new Vector3(x, seatBottom / 2f, legFront - 0.025f), new Vector3(t, seatBottom, 0.05f));
                Beam(metal, f, new Vector3(x, 0f, -S.BenchBackReach + 0.03f), new Vector3(x, seatBottom, rear - 0.02f), t, 0.05f);
                // 座板下面前後向的橫木、椅背後面往上的支柱
                metal.AddBox(f, new Vector3(x, seatBottom - 0.02f, (rear - 0.04f + legFront) / 2f), new Vector3(t, 0.04f, legFront - rear + 0.04f));
                Vector3 b0 = new Vector3(x, seatBottom, rear - 0.045f);
                Vector3 b1 = new Vector3(x, S.BackrestTop - 0.02f, rear - 0.045f - (S.BackrestTop - 0.02f - seatBottom) * tan);
                Beam(metal, f, b0, b1, t, 0.03f);
                if (!end) continue;
                // 扶手（座面上 20 公分；前端比座墊前緣往後縮）和它前面的支柱
                metal.AddBox(f, new Vector3(x, S.ArmrestTop - 0.015f, (-0.27f + legFront) / 2f), new Vector3(0.05f, 0.03f, legFront + 0.27f));
                metal.AddBox(f, new Vector3(x, (S.SeatSurfaceHeight + S.ArmrestTop) / 2f, legFront - 0.03f), new Vector3(0.03f, S.ArmrestTop - S.SeatSurfaceHeight, 0.03f));
            }
            // 座位下面左右向的橫桿（往後縮，不在座墊前緣的下面）
            metal.AddBox(f, new Vector3(0f, 0.16f, -0.04f), new Vector3(bench.Length - 2f * endFrame, 0.03f, 0.03f));
            metal.AddBox(f, new Vector3(0f, seatBottom - 0.015f, legFront - 0.02f), new Vector3(bench.Length - 2f * endFrame, 0.03f, 0.03f));

            // 椅背的三條木條（往後仰 BackrestTilt 度）：最上面那條的頂端在 BackrestTop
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

            // 座位：每一格一個看得到的座墊方塊（SeatSpot）
            foreach (S.Seat seat in S.Seats)
            {
                if (seat.BenchName != bench.Name) continue;
                GameObject cushion = ParkContext.Part(c.Seats, seat.Name, seat.CushionCenter, new Vector3(S.SeatWidth, S.SeatThickness, S.SeatDepth),
                    bench.Rotation, m.BenchSeat, collider: true, shadows: true);
                cushion.AddComponent<SeatSpot>().Configure(seat.StandOffset, S.HipsBackOffset, seat.StandSideOffset);
            }

            // 碰撞體：椅背（不包住座墊，準心才對得到座位）、兩端的側框
            float backZ = rear - span * sin - S.BackrestThickness;
            float backBottom = S.SeatSurfaceHeight + 0.01f;
            c.Solid(BackrestName(bench), f, new Vector3(0f, (backBottom + S.BackrestTop) / 2f, (rear - 0.005f + backZ) / 2f),
                new Vector3(bench.Length - 2f * endFrame, S.BackrestTop - backBottom, rear - 0.005f - backZ));
            foreach (float side in new[] { -1f, 1f })
                c.Solid(ArmrestName(bench), f, new Vector3(side * (half - 0.025f), S.ArmrestTop / 2f, (-S.BenchBackReach + 0.03f + legFront) / 2f),
                    new Vector3(0.05f, S.ArmrestTop, legFront + S.BenchBackReach - 0.03f));
        }

        /// <summary>frame 裡從 a 到 b 的方形斷面桿子（寬 width、厚 thickness）。</summary>
        static void Beam(HomeStreetMeshBuilder mesh, Matrix4x4 frame, Vector3 a, Vector3 b, float width, float thickness)
        {
            Vector3 d = b - a;
            float length = d.magnitude;
            if (length < 1e-4f) return;
            Quaternion rotation = Quaternion.FromToRotation(Vector3.up, d / length);
            mesh.AddBox(frame * Matrix4x4.TRS((a + b) / 2f, rotation, Vector3.one), Vector3.zero, new Vector3(width, length, thickness));
        }

        // ---- 飲水台 ----

        /// <summary>
        /// 飲水台：石材的台座在後面，不鏽鋼的水盤往前伸出（下面留給輪椅的膝蓋），出水口在水盤中央、高 <see cref="ParkSpec.FountainHeight"/>；
        /// 前緣有一顆按鈕。碰撞體是整個佔地。
        /// </summary>
        static void BuildFountain(ParkContext c)
        {
            ParkMaterials m = c.M;
            Matrix4x4 f = Matrix4x4.TRS(S.FountainCenter, Quaternion.Euler(0f, S.FountainYaw, 0f), Vector3.one);
            Vector3 at = S.FountainCenter;
            float halfDepth = S.FountainDepth / 2f;
            const float basinTop = 0.72f, basinRadius = 0.22f;
            const float bottom = S.FountainBasinBottom;
            HomeStreetMeshBuilder stone = c.Mesh(m.Granite, at);
            stone.AddBox(f, new Vector3(0f, 0.025f, -halfDepth + 0.15f), new Vector3(0.36f, 0.05f, 0.30f), bottom: false);
            stone.AddBox(f, new Vector3(0f, (0.05f + bottom) / 2f, -halfDepth + 0.15f), new Vector3(0.28f, bottom - 0.05f, 0.26f), bottom: false);
            Vector3 basin = f.MultiplyPoint3x4(new Vector3(0f, 0f, halfDepth - basinRadius - 0.01f));
            HomeStreetMeshBuilder steel = c.Mesh(m.Stainless, at);
            steel.AddCylinder(basin + Vector3.up * bottom, basin + Vector3.up * basinTop, basinRadius * 0.85f, basinRadius, 20, true, true);
            c.Mesh(m.Dark, at).AddDisc(basin + Vector3.up * (basinTop + 0.002f), Vector3.up, basinRadius * 0.72f, 20);
            steel.AddDisc(basin + Vector3.up * (basinTop + 0.004f), Vector3.up, 0.03f, 12);
            steel.AddCylinder(basin + Vector3.up * basinTop, basin + Vector3.up * S.FountainHeight, 0.014f, 0.011f, 8);
            Vector3 button = f.MultiplyPoint3x4(new Vector3(0f, (bottom + basinTop) / 2f, halfDepth - 0.02f));
            steel.AddCylinder(button - f.MultiplyVector(Vector3.forward) * 0.01f, button + f.MultiplyVector(Vector3.forward) * 0.015f, 0.022f, 0.022f, 12);
            c.Solid(FountainName, f, new Vector3(0f, S.FountainHeight / 2f, 0f), new Vector3(S.FountainWidth, S.FountainHeight, S.FountainDepth));
        }

        // ---- 告示牌 ----

        /// <summary>告示牌：兩支柱子、深綠的框、板面是抽象的平面圖（沒有字），上面一片小小的遮雨板。</summary>
        static void BuildBoard(ParkContext c)
        {
            ParkMaterials m = c.M;
            Matrix4x4 f = Matrix4x4.TRS(S.BoardCenter, Quaternion.Euler(0f, S.BoardYaw, 0f), Vector3.one);
            Vector3 at = S.BoardCenter;
            float w = S.BoardWidth, h = S.BoardHeight, bottom = S.BoardBottom;
            float top = bottom + h + 0.08f;
            HomeStreetMeshBuilder frame = c.Mesh(m.BoardFrame, at);
            foreach (float side in new[] { -1f, 1f })
                frame.AddBox(f, new Vector3(side * (w / 2f - 0.03f), top / 2f, -0.02f), new Vector3(0.06f, top, 0.06f), bottom: false);
            frame.AddBox(f, new Vector3(0f, bottom + h / 2f, 0f), new Vector3(w, h, 0.04f));
            frame.AddBox(f, new Vector3(0f, bottom + h + 0.05f, 0.01f), new Vector3(w + 0.1f, 0.025f, 0.12f));
            c.Mesh(m.BoardFace, at).AddFacingQuad(f, new Vector3(0f, bottom + h / 2f, 0.021f), w - 0.06f, h - 0.06f, new Rect(0f, 0f, 1f, 1f));
            c.Solid(BoardName, f, new Vector3(0f, top / 2f, 0f), new Vector3(w, top, S.BoardThickness));
        }

        // ---- 入口：門柱、車止め ----

        /// <summary>門柱（花崗岩、頂上一塊淺色的頂石，沒有名牌）和兩支車止め（不鏽鋼、黃色的反光帶、圓頂）。</summary>
        static void BuildEntrance(ParkContext c)
        {
            ParkMaterials m = c.M;
            foreach (int side in new[] { -1, 1 })
            {
                Rect r = S.PillarRect(side);
                var at = new Vector3(r.center.x, 0f, r.center.y);
                c.Mesh(m.Granite, at).AddBoxMinMax(r.xMin, r.xMax, -0.05f, S.PillarHeight - 0.05f, r.yMin, r.yMax, bottom: false);
                c.Mesh(m.Props.Material, at).AddBoxUv(Matrix4x4.identity, new Vector3(r.center.x, S.PillarHeight - 0.025f, r.center.y),
                    new Vector3(r.width + 0.04f, 0.05f, r.height + 0.04f), ParkMaterials.Uv(ParkColor.CapStone));
                c.Solid(PillarName, new Vector3(r.center.x, S.PillarHeight / 2f, r.center.y), new Vector3(r.width, S.PillarHeight, r.height));
            }
            foreach (Vector3 b in S.Bollards)
            {
                HomeStreetMeshBuilder steel = c.Mesh(m.Stainless, b);
                steel.AddCylinder(b + Vector3.down * 0.02f, b + Vector3.up * (S.BollardHeight - S.BollardRadius), S.BollardRadius, S.BollardRadius, 14, false, false);
                steel.AddSphere(b + Vector3.up * (S.BollardHeight - S.BollardRadius), Vector3.one * S.BollardRadius, 14, 6);
                HomeStreetMeshBuilder band = c.Mesh(m.Props.Material, b);
                int start = band.VertexCount;
                band.AddCylinder(b + Vector3.up * 0.62f, b + Vector3.up * 0.70f, S.BollardRadius + 0.002f, S.BollardRadius + 0.002f, 14, false, false);
                band.SetUvFrom(start, ParkMaterials.Uv(ParkColor.ReflectorYellow));
                c.PoleSolid(BollardName, b, S.BollardHeight, S.BollardRadius);
            }
        }
    }
}
