using UnityEngine;
using Homebound.Runtime.Interactables;
using S = Homebound.Runtime.Locations.HillTrailSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 山上的步道的小家具：
    /// <list type="bullet">
    /// <item>trail_rest_seat：步道旁的小凹處裡、半剖的圓木做的長椅（平面朝上就是座面，下面是圓的樹皮，兩截短圓木當腳）。
    /// 座位是一個看得到的座墊方塊（<see cref="SeatSpot"/>：半剖的平面），圓木的身體在它下面、不超出前緣。</item>
    /// <item>路標（道標）：方的木柱、頂上一個小屋頂，箭頭形的木牌指著方向，牌上只有圖案（山頂、涼亭、往下的階梯），沒有任何字。</item>
    /// <item>觀景台的長椅：兩人座、有靠背（三條往後仰的木條），面向景；兩端的側框比座墊前緣往後縮。</item>
    /// </list>
    /// 碰撞體：座墊（SeatSpot 自己的）、圓木長椅的身體、路標的柱子、觀景台長椅的靠背和側框（名字見常數）。
    /// </summary>
    public static class HillTrailFurniture
    {
        public const string LogBenchName = "圓木長椅";
        public const string SignpostName = "路標";
        public const string LookoutBenchBackName = "觀景台的長椅的靠背";
        public const string LookoutBenchEndName = "觀景台的長椅的側框";

        public static void Build(HillTrailContext c)
        {
            BuildLogBench(c);
            BuildSignpost(c, S.SignpostAtStart, new[] { (0f, 0), (180f, 2) });
            BuildSignpost(c, S.SignpostAtBend, new[] { (-18f, 0), (12f, 1), (195f, 2) });
            BuildLookoutBench(c);
        }

        /// <summary>座位（SeatSpot）的座墊方塊：縮放是 寬 × 厚 × 深、forward 是面向；尺寸照規格。</summary>
        public static SeatSpot AddSeat(HillTrailContext c, S.Seat seat, Material material)
        {
            GameObject cushion = HillTrailContext.Part(c.Seats, seat.Name, seat.CushionCenter, new Vector3(seat.Width, S.SeatThickness, S.SeatDepth),
                seat.Rotation, material, collider: true, shadows: true);
            var spot = cushion.AddComponent<SeatSpot>();
            spot.Configure(seat.StandForward, S.HipsBackOffset, seat.StandSide);
            return spot;
        }

        // ---- trail_rest_seat：半剖的圓木長椅 ----

        static void BuildLogBench(HillTrailContext c)
        {
            HillTrailMaterials m = c.M;
            S.Seat seat = S.FindSeat(S.TrailRestSeatName);
            AddSeat(c, seat, m.LogTop);
            Matrix4x4 f = Matrix4x4.TRS(seat.Center, seat.Rotation, Vector3.one);
            float half = seat.Width / 2f;
            float radius = S.SeatDepth / 2f;
            float flatY = S.SeatSurfaceHeight - S.SeatThickness;
            // 圓的身體（半圓柱，軸沿著長椅的長邊，平面在座墊方塊的下面）
            HomeStreetMeshBuilder bark = c.Mesh(m.LogBark, seat.Center);
            const int segments = 9;
            for (int i = 0; i < segments; i++)
            {
                float a0 = Mathf.PI + Mathf.PI * i / segments, a1 = Mathf.PI + Mathf.PI * (i + 1) / segments;
                Vector3 P(float a, float x) => f.MultiplyPoint3x4(new Vector3(x, flatY + Mathf.Sin(a) * radius * 0.82f, Mathf.Cos(a) * radius * 0.99f));
                ParkParts.Quad(bark, P(a0, -half), P(a1, -half), P(a1, half), P(a0, half), f.MultiplyVector(new Vector3(0f, Mathf.Sin((a0 + a1) / 2f), Mathf.Cos((a0 + a1) / 2f))));
            }
            // 兩端的切口（半圓）
            HomeStreetMeshBuilder cut = c.Mesh(m.Props.Material, seat.Center);
            foreach (float side in new[] { -1f, 1f })
            {
                int start = cut.VertexCount;
                for (int i = 0; i < segments; i++)
                {
                    float a0 = Mathf.PI + Mathf.PI * i / segments, a1 = Mathf.PI + Mathf.PI * (i + 1) / segments;
                    Vector3 center = f.MultiplyPoint3x4(new Vector3(side * half, flatY, 0f));
                    Vector3 p0 = f.MultiplyPoint3x4(new Vector3(side * half, flatY + Mathf.Sin(a0) * radius * 0.82f, Mathf.Cos(a0) * radius * 0.99f));
                    Vector3 p1 = f.MultiplyPoint3x4(new Vector3(side * half, flatY + Mathf.Sin(a1) * radius * 0.82f, Mathf.Cos(a1) * radius * 0.99f));
                    ParkParts.Triangle(cut, center, p0, p1, f.MultiplyVector(Vector3.right * side));
                }
                cut.SetUvFrom(start, HillTrailMaterials.Uv(HillTrailColor.LogCut));
            }
            // 兩截短圓木當腳（比前緣往後縮）
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 leg = f.MultiplyPoint3x4(new Vector3(side * (half - 0.2f), 0f, -0.02f));
                bark.AddCylinder(leg + Vector3.down * 0.05f, leg + Vector3.up * (flatY - radius * 0.7f), 0.085f, 0.08f, 9, false, true);
            }
            c.Solid(LogBenchName, f, new Vector3(0f, flatY / 2f, 0f), new Vector3(seat.Width, flatY, S.SeatDepth * 0.9f));
        }

        // ---- 路標 ----

        /// <summary>
        /// 一支路標：方柱（高 <see cref="HillTrailSpec.SignpostHeight"/>）、頂上的小屋頂；每一塊箭頭形的木牌（寬 0.5、高 0.13、厚 2.5 公分）
        /// 指向 yaw（度，0 = +Z），兩面都有圖案（picture 是 <see cref="HillTrailMaterials.SignPicture"/> 的第幾格：0 山頂、1 涼亭、2 往下的階梯）。
        /// </summary>
        static void BuildSignpost(HillTrailContext c, Vector3 at, (float yaw, int picture)[] arrows)
        {
            HillTrailMaterials m = c.M;
            float post = S.SignpostPostSize;
            float height = S.SignpostHeight;
            c.Mesh(m.Timber, at).AddBoxMinMax(at.x - post / 2f, at.x + post / 2f, -0.3f, height, at.z - post / 2f, at.z + post / 2f, bottom: false);
            c.Mesh(m.Timber, at).AddGable(Matrix4x4.TRS(at + Vector3.up * height, Quaternion.identity, Vector3.one), Vector3.zero, post + 0.06f, 0.07f, post + 0.06f);
            c.PoleSolid(SignpostName, at, height, post * 0.71f);
            for (int i = 0; i < arrows.Length; i++)
            {
                (float yaw, int picture) = arrows[i];
                float y = height - 0.28f - i * 0.2f;
                Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
                // 木牌的座標：原點在柱子的中心、+Z 是箭頭指的方向、+X 是木牌的面
                Matrix4x4 f = Matrix4x4.TRS(new Vector3(at.x, y, at.z), rotation, Vector3.one);
                const float length = 0.5f, h = 0.13f, t = 0.025f;
                float x0 = post / 2f + t / 2f + 0.002f;
                // 把木牌放在柱子的一側（箭頭往外伸），尖端在 +Z
                var board = new[]
                {
                    new Vector3(0f, -h / 2f, -0.06f), new Vector3(0f, h / 2f, -0.06f), new Vector3(0f, h / 2f, length - 0.08f),
                    new Vector3(0f, 0f, length), new Vector3(0f, -h / 2f, length - 0.08f),
                };
                HomeStreetMeshBuilder wood = c.Mesh(m.SignBoard, at);
                // 木牌是一片厚 t 的板子，貼在柱子的 +X 面（x0 ± t/2）：兩面各畫一次（從外面看順時針）
                foreach (float side in new[] { -1f, 1f })
                {
                    var face = new Vector3[board.Length];
                    for (int k = 0; k < board.Length; k++) face[k] = f.MultiplyPoint3x4(board[side > 0 ? k : board.Length - 1 - k] + Vector3.right * (x0 + side * t / 2f));
                    wood.AddPolygon(face);
                }
                // 木牌的邊
                for (int k = 0; k < board.Length; k++)
                {
                    Vector3 a = board[k], b = board[(k + 1) % board.Length];
                    ParkParts.Quad(wood, f.MultiplyPoint3x4(a + Vector3.right * (x0 - t / 2f)), f.MultiplyPoint3x4(b + Vector3.right * (x0 - t / 2f)),
                        f.MultiplyPoint3x4(b + Vector3.right * (x0 + t / 2f)), f.MultiplyPoint3x4(a + Vector3.right * (x0 + t / 2f)),
                        f.MultiplyVector(Vector3.Cross(Vector3.right, b - a)).normalized * -1f);
                }
                // 圖案（兩面）
                var uv = new Rect(picture / 3f + 0.02f, 0.04f, 1f / 3f - 0.04f, 0.92f);
                HomeStreetMeshBuilder pictures = c.Mesh(m.SignPicture, at);
                float cz = length * 0.42f, half = h * 0.42f;
                // 從 +X 看，右手邊是 +Z；從 −X 看，右手邊是 −Z：兩面都照「從正面看」的左下、左上、右上、右下排
                foreach (float side in new[] { -1f, 1f })
                {
                    float x = x0 + side * (t / 2f + 0.002f);
                    Vector3 bl = f.MultiplyPoint3x4(new Vector3(x, -half, cz - half * side * 1.2f));
                    Vector3 tl = f.MultiplyPoint3x4(new Vector3(x, half, cz - half * side * 1.2f));
                    Vector3 tr = f.MultiplyPoint3x4(new Vector3(x, half, cz + half * side * 1.2f));
                    Vector3 br = f.MultiplyPoint3x4(new Vector3(x, -half, cz + half * side * 1.2f));
                    pictures.AddQuad(bl, tl, tr, br, uv);
                }
            }
        }

        // ---- 觀景台的長椅 ----

        /// <summary>
        /// 觀景台的長椅（兩人座、面向景 +Z）：木頭的側框（兩端，含扶手）、三條往後仰的靠背木條、座位下面是空的；
        /// 前腳、橫木都比座墊前緣往後縮。座位是兩個座墊方塊（<see cref="SeatSpot"/>，物件名稱「座位」）。
        /// </summary>
        static void BuildLookoutBench(HillTrailContext c)
        {
            HillTrailMaterials m = c.M;
            Vector3 at = S.LookoutBenchCenter;
            Matrix4x4 f = Matrix4x4.TRS(at, Quaternion.identity, Vector3.one);
            float half = S.LookoutBenchSeats * S.SeatPitch / 2f + 0.035f;
            const float frame = 0.035f;
            float seatBottom = S.SeatSurfaceHeight - S.SeatThickness;
            float front = S.SeatDepth / 2f, rear = -S.SeatDepth / 2f;
            float legFront = front - S.FrontLegSetback;
            float tan = Mathf.Tan(S.BackrestTilt * Mathf.Deg2Rad), cos = Mathf.Cos(S.BackrestTilt * Mathf.Deg2Rad), sin = Mathf.Sin(S.BackrestTilt * Mathf.Deg2Rad);
            HomeStreetMeshBuilder wood = c.Mesh(m.Timber, at);
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (half - frame / 2f);
                wood.AddBox(f, new Vector3(x, seatBottom / 2f, legFront - 0.03f), new Vector3(frame, seatBottom, 0.06f));
                Beam(wood, f, new Vector3(x, 0f, -S.BenchBackReach + 0.03f), new Vector3(x, seatBottom, rear - 0.02f), frame, 0.06f);
                wood.AddBox(f, new Vector3(x, seatBottom - 0.03f, (rear + legFront) / 2f), new Vector3(frame, 0.05f, legFront - rear + 0.03f));
                Beam(wood, f, new Vector3(x, seatBottom, rear - 0.05f), new Vector3(x, S.BackrestTop - 0.02f, rear - 0.05f - (S.BackrestTop - 0.02f - seatBottom) * tan), frame, 0.04f);
                // 扶手（座面上 20 公分）
                wood.AddBox(f, new Vector3(x, 0.655f, (-0.28f + legFront) / 2f), new Vector3(0.06f, 0.035f, legFront + 0.28f));
                wood.AddBox(f, new Vector3(x, (S.SeatSurfaceHeight + 0.64f) / 2f, legFront - 0.03f), new Vector3(0.035f, 0.64f - S.SeatSurfaceHeight, 0.035f));
            }
            wood.AddBox(f, new Vector3(0f, 0.16f, -0.05f), new Vector3(2f * half - 2f * frame, 0.04f, 0.04f));
            // 靠背的三條木條（往後仰）
            HomeStreetMeshBuilder slats = c.Mesh(m.TableWood, at);
            float span = (S.BackrestTop - S.SeatSurfaceHeight) / cos;
            const int count = 3;
            const float slatHeight = 0.085f, firstGap = 0.05f, thickness = 0.03f;
            float gap = (span - firstGap - count * slatHeight) / (count - 1);
            Quaternion tilt = Quaternion.Euler(-S.BackrestTilt, 0f, 0f);
            for (int i = 0; i < count; i++)
            {
                float s = firstGap + i * (slatHeight + gap) + slatHeight / 2f;
                var face = new Vector3(0f, S.SeatSurfaceHeight + s * cos, rear - s * sin);
                Vector3 center = face + tilt * new Vector3(0f, 0f, -thickness / 2f);
                slats.AddBox(f * Matrix4x4.TRS(center, tilt, Vector3.one), Vector3.zero, new Vector3(2f * half - 2f * frame, slatHeight, thickness));
            }
            foreach (S.Seat seat in S.Seats)
                if (seat.Kind == S.SeatKind.Backrest) AddSeat(c, seat, m.BenchSeat);
            float backZ = rear - span * sin - thickness;
            float backBottom = S.SeatSurfaceHeight + 0.01f;
            c.Solid(LookoutBenchBackName, f, new Vector3(0f, (backBottom + S.BackrestTop) / 2f, (rear - 0.005f + backZ) / 2f),
                new Vector3(2f * half - 2f * frame, S.BackrestTop - backBottom, rear - 0.005f - backZ));
            foreach (float side in new[] { -1f, 1f })
                c.Solid(LookoutBenchEndName, f, new Vector3(side * (half - 0.03f), 0.68f / 2f, (-S.BenchBackReach + 0.03f + legFront) / 2f),
                    new Vector3(0.06f, 0.68f, legFront + S.BenchBackReach - 0.03f));
        }

        /// <summary>frame 裡從 a 到 b 的方形斷面桿子（寬 width、厚 thickness）。</summary>
        public static void Beam(HomeStreetMeshBuilder mesh, Matrix4x4 frame, Vector3 a, Vector3 b, float width, float thickness)
        {
            Vector3 d = b - a;
            float length = d.magnitude;
            if (length < 1e-4f) return;
            Quaternion rotation = Quaternion.FromToRotation(Vector3.up, d / length);
            mesh.AddBox(frame * Matrix4x4.TRS((a + b) / 2f, rotation, Vector3.one), Vector3.zero, new Vector3(width, length, thickness));
        }
    }
}
