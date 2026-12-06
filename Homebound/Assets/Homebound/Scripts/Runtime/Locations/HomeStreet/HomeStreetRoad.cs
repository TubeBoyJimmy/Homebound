using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 道路：地面、柏油路面（主要道路、兩端轉彎後的路、往西的岔路、便利商店的停車場）、側溝（水泥蓋，每隔幾片一片鋼格柵）、
    /// 白色外側線（轉角處跟著轉）、路側帶的綠色鋪面、岔路出口的停止線和「前方優先道路」的倒三角形（只有形狀，沒有「止まれ」字樣）、
    /// 人孔蓋、消防栓的蓋子（黃色框）、方形的蓋子和格柵、補過的柏油。
    /// 路面 y = 0；標線、人孔蓋只高出 3–4 公釐。地面的碰撞體頂端在 y = 0。
    /// </summary>
    public static class HomeStreetRoad
    {
        /// <summary>側溝蓋做成一片一片的範圍（再遠就是一整條，反正在霧裡）。</summary>
        const float DetailRange = 62f;
        const float LineHeight = 0.003f;
        const float LidGap = 0.008f;

        public static void Build(HomeStreetContext c)
        {
            HomeStreetMaterials m = c.M;
            float R = HomeStreetSpec.RoadHalfWidth;
            float D = HomeStreetSpec.DitchWidth;

            // 地面：一大塊碎石地（住宅的院子、空地），往外延伸到霧裡；頂端比路面低 2 公釐
            c.Mesh(m.Gravel, Vector3.zero).AddBoxMinMax(-230f, 230f, -0.2f, -0.002f, -230f, 230f);
            c.BoxCollider("Ground", new Vector3(0f, -0.1f, 0f), new Vector3(460f, 0.2f, 460f));

            // ---- 柏油（側溝之間） ----
            float o = HomeStreetSpec.BendOuterZ, i = HomeStreetSpec.BendInnerZ;
            Asphalt(c, -R + D, R - D, -o + D, o - D);                    // 主要道路
            Asphalt(c, -100f, -R + D, -o + D, -i - D);                   // 車站那一端往西
            Asphalt(c, R - D, 100f, i + D, o - D);                       // 住處那一端往東
            Asphalt(c, -100f, -R, HomeStreetSpec.SideStreetZMin + D, HomeStreetSpec.SideStreetZMax - D); // 岔路
            // 轉角：側溝不轉進去的那一小塊
            Asphalt(c, -R, -R + D, -o + D, -i - D);
            Asphalt(c, R - D, R, i + D, o - D);

            // ---- 側溝（沿著每一條路的邊） ----
            // 主要道路東側：從車站那一端的轉角到住處那一端的轉彎口
            DitchAlongZ(c, R - D, R, -o, i);
            // 主要道路西側：車站那一端的轉彎口到住處那一端的轉角（跨過岔路口的那一段是鋼格柵）
            DitchAlongZ(c, -R, -R + D, -i, o);
            // 車站那一端轉彎後的路：南側（外側）、北側
            DitchAlongX(c, -100f, R, -o, -o + D);
            DitchAlongX(c, -100f, -R, -i - D, -i);
            // 住處那一端轉彎後的路：北側（外側）、南側
            DitchAlongX(c, -R, 100f, o - D, o);
            DitchAlongX(c, R, 100f, i, i + D);
            // 岔路兩側
            DitchAlongX(c, -100f, -R, HomeStreetSpec.SideStreetZMin, HomeStreetSpec.SideStreetZMin + D);
            DitchAlongX(c, -100f, -R, HomeStreetSpec.SideStreetZMax - D, HomeStreetSpec.SideStreetZMax);

            // ---- 外側線（轉角處跟著轉） ----
            float e = HomeStreetSpec.EdgeLineX;
            float inset = HomeStreetSpec.EdgeLineFromBoundary;
            // 東側：車站那一端的外側轉角往西 → 主要道路 → 住處那一端轉彎口往東
            EdgeLine(c, new Vector3(-100f, 0f, -o + inset), new Vector3(e, 0f, -o + inset), new Vector3(e, 0f, i + inset), new Vector3(100f, 0f, i + inset));
            // 西側：車站那一端轉彎口往西 → 主要道路 → 岔路口（斷開）
            EdgeLine(c, new Vector3(-100f, 0f, -i - inset), new Vector3(-e, 0f, -i - inset), new Vector3(-e, 0f, HomeStreetSpec.SideStreetZMin + inset));
            // 岔路口的北側 → 主要道路 → 住處那一端的外側轉角往東
            EdgeLine(c, new Vector3(-100f, 0f, HomeStreetSpec.SideStreetZMax - inset), new Vector3(-e, 0f, HomeStreetSpec.SideStreetZMax - inset),
                new Vector3(-e, 0f, o - inset), new Vector3(100f, 0f, o - inset));
            // 岔路的南側（從岔路口往西）
            EdgeLine(c, new Vector3(-e, 0f, HomeStreetSpec.SideStreetZMin + inset), new Vector3(-100f, 0f, HomeStreetSpec.SideStreetZMin + inset));
            // 岔路出口的停止線（只有形狀）
            float stop = HomeStreetSpec.StopLineX;
            c.Mesh(m.Paint, new Vector3(stop, 0f, HomeStreetSpec.SideStreetCenterZ)).AddBoxMinMax(
                stop - HomeStreetSpec.StopLineWidth / 2f, stop + HomeStreetSpec.StopLineWidth / 2f, 0f, LineHeight,
                HomeStreetSpec.SideStreetZMin + D + 0.15f, HomeStreetSpec.SideStreetZMax - D - 0.15f, bottom: false);

            // ---- 人孔蓋、消防栓的蓋子、小的閥蓋 ----
            foreach (float z in HomeStreetSpec.ManholeZ) Manhole(c, new Vector3(0.15f, 0f, z));
            Manhole(c, new Vector3(-30f, 0f, HomeStreetSpec.SideStreetCenterZ));
            HydrantCover(c, new Vector3(-1.95f, 0f, -17.5f));
            foreach (Vector3 valve in Valves) ValveCover(c, valve);
            // 方形的蓋子：自來水、瓦斯的小蓋、電信的手孔、路邊的集水井格柵
            SquareCover(c, new Vector3(-0.9f, 0f, -28.0f), 0.3f, 0.3f, m.MetalDark);
            SquareCover(c, new Vector3(1.2f, 0f, 5.5f), 0.35f, 0.35f, m.MetalDark);
            SquareCover(c, new Vector3(-1.3f, 0f, 31.2f), 0.3f, 0.45f, m.MetalDark);
            SquareCover(c, new Vector3(0.8f, 0f, -3.0f), 0.45f, 0.9f, m.MetalDark);
            SquareCover(c, new Vector3(-30.6f, 0f, HomeStreetSpec.SideStreetZMin + 0.45f), 0.5f, 0.4f, m.Grate);

            // ---- 路側帶的綠色鋪面（外側線外面到側溝之間），岔路口、消防栓、閥蓋的地方斷開 ----
            float g0 = HomeStreetSpec.GreenStripInnerX, g1 = HomeStreetSpec.GreenStripOuterX, end = HomeStreetSpec.GreenStripEndZ;
            GreenStrip(c, g0, g1, -end, end);
            GreenStrip(c, -g1, -g0, -end, HomeStreetSpec.SideStreetZMin - 0.3f);
            GreenStrip(c, -g1, -g0, HomeStreetSpec.SideStreetZMax + 0.3f, end);

            // ---- 岔路的「前方優先道路」標示（兩個倒三角形，只有形狀） ----
            foreach (float zc in HomeStreetSpec.PriorityMarkCentersZ)
            {
                float bx = HomeStreetSpec.PriorityMarkBaseX, tx = HomeStreetSpec.PriorityMarkTipX;
                var a = new Vector3(bx, LineHeight, zc - 0.5f);
                var b = new Vector3(bx, LineHeight, zc + 0.5f);
                var tip = new Vector3(tx, LineHeight, zc);
                c.Mesh(m.Paint, tip).AddTriangle(a, tip, b);
            }

            // ---- 補過的柏油（深色的長方形，避開標線） ----
            var random = new System.Random(c.Seed + 101);
            foreach ((float z, float x, float w, float l) in new[]
                     {
                         (-34.5f, -0.4f, 1.6f, 2.4f), (-22f, 0.9f, 0.9f, 3.6f), (-9.5f, -0.6f, 2.4f, 1.2f), (6.5f, 0.3f, 3.0f, 0.8f),
                         (21f, -0.8f, 1.2f, 1.9f), (31.5f, 0.5f, 1.4f, 4.8f), (-44f, 0f, 2.8f, 1.0f),
                     })
            {
                float jitter = (float)random.NextDouble() * 0.2f;
                c.Mesh(m.AsphaltPatch, new Vector3(x, 0f, z)).AddBoxMinMax(x - w / 2f, x + w / 2f, 0f, 0.0015f + jitter * 0.001f, z - l / 2f, z + l / 2f, bottom: false);
            }
        }

        /// <summary>主要道路上的閥蓋（自來水、瓦斯）。</summary>
        static readonly Vector3[] Valves = { new Vector3(1.9f, 0f, -33.2f), new Vector3(-1.85f, 0f, 9.6f), new Vector3(1.95f, 0f, 27.3f) };
        /// <summary>消防栓的蓋子。</summary>
        static readonly Vector3 Hydrant = new Vector3(-1.95f, 0f, -17.5f);

        /// <summary>
        /// 一段綠色鋪面（x 從 xMin 到 xMax、z 從 zFrom 到 zTo）：比外側線低一點（0.0025 公尺），路面上的蓋子（消防栓、閥蓋）前後斷開，
        /// 長的分段跟著區塊。
        /// </summary>
        static void GreenStrip(HomeStreetContext c, float xMin, float xMax, float zFrom, float zTo)
        {
            var cuts = new List<(float a, float b)>();
            foreach (Vector3 v in Valves)
                if (v.x + 0.15f > xMin && v.x - 0.15f < xMax) cuts.Add((v.z - 0.22f, v.z + 0.22f));
            if (Hydrant.x + 0.35f > xMin && Hydrant.x - 0.35f < xMax) cuts.Add((Hydrant.z - 0.42f, Hydrant.z + 0.42f));
            cuts.Sort((p, q) => p.a.CompareTo(q.a));
            var pieces = new List<(float a, float b)>();
            float cursor = zFrom;
            foreach ((float a, float b) in cuts)
            {
                if (b < zFrom || a > zTo) continue;
                if (a > cursor) pieces.Add((cursor, a));
                cursor = Mathf.Max(cursor, b);
            }
            if (zTo > cursor) pieces.Add((cursor, zTo));
            const float piece = 20f;
            foreach ((float a, float b) in pieces)
                for (float z = a; z < b - 1e-3f; z += piece)
                {
                    float z1 = Mathf.Min(z + piece, b);
                    c.Mesh(c.M.GreenPaint, new Vector3(xMin, 0f, (z + z1) / 2f)).AddBoxMinMax(xMin, xMax, 0f, 0.0025f, z, z1, bottom: false);
                }
        }

        /// <summary>方形的蓋子：2 公分的水泥框、鐵蓋（或格柵），比路面高 3 公釐。</summary>
        static void SquareCover(HomeStreetContext c, Vector3 at, float sizeX, float sizeZ, Material lid)
        {
            c.Mesh(c.M.Concrete, at).AddBoxMinMax(at.x - sizeX / 2f - 0.03f, at.x + sizeX / 2f + 0.03f, -0.02f, 0.002f,
                at.z - sizeZ / 2f - 0.03f, at.z + sizeZ / 2f + 0.03f, bottom: false);
            c.Mesh(lid, at).AddBoxMinMax(at.x - sizeX / 2f, at.x + sizeX / 2f, -0.02f, 0.003f, at.z - sizeZ / 2f, at.z + sizeZ / 2f, bottom: false);
        }

        static void Asphalt(HomeStreetContext c, float xMin, float xMax, float zMin, float zMax)
        {
            if (xMax - xMin < 1e-3f || zMax - zMin < 1e-3f) return;
            // 很長的路分段（每段各自屬於一個區塊，遠處可以被剔除）
            const float piece = 24f;
            for (float x = xMin; x < xMax - 1e-3f; x += piece)
                for (float z = zMin; z < zMax - 1e-3f; z += piece)
                {
                    float x1 = Mathf.Min(x + piece, xMax), z1 = Mathf.Min(z + piece, zMax);
                    c.Mesh(c.M.Asphalt, new Vector3((x + x1) / 2f, 0f, (z + z1) / 2f)).AddBoxMinMax(x, x1, -0.1f, 0f, z, z1, bottom: false);
                }
        }

        /// <summary>沿著 Z 的側溝（x 從 xMin 到 xMax，z 從 zFrom 到 zTo）：一片片的水泥蓋，蓋子之間的縫看得到底下暗暗的溝。</summary>
        static void DitchAlongZ(HomeStreetContext c, float xMin, float xMax, float zFrom, float zTo)
        {
            HomeStreetMaterials m = c.M;
            float length = HomeStreetSpec.DitchLidLength;
            c.Mesh(m.DitchShadow, new Vector3((xMin + xMax) / 2f, 0f, (zFrom + zTo) / 2f)).AddBoxMinMax(xMin, xMax, -0.3f, -0.08f, zFrom, zTo, bottom: false);
            int index = 0;
            for (float z = zFrom; z < zTo - 1e-3f; z += length, index++)
            {
                float z1 = Mathf.Min(z + length, zTo);
                bool near = Mathf.Abs(z) < DetailRange;
                bool crossing = (xMin < 0f) && z1 > HomeStreetSpec.SideStreetZMin && z < HomeStreetSpec.SideStreetZMax;
                bool grate = crossing || index % HomeStreetSpec.DitchGrateEvery == HomeStreetSpec.DitchGrateEvery / 2;
                if (!near)
                {
                    // 遠處：一整條
                    float zEnd = zTo;
                    c.Mesh(m.DitchLid, new Vector3((xMin + xMax) / 2f, 0f, (z + zEnd) / 2f)).AddBoxMinMax(xMin, xMax, -0.08f, 0f, z, zEnd, bottom: false);
                    break;
                }
                Material lid = grate ? m.Grate : m.DitchLid;
                c.Mesh(lid, new Vector3(xMin, 0f, z)).AddBoxMinMax(xMin + 0.004f, xMax - 0.004f, grate ? -0.03f : -0.08f, 0f, z + LidGap / 2f, z1 - LidGap / 2f, bottom: false);
            }
        }

        /// <summary>沿著 X 的側溝。</summary>
        static void DitchAlongX(HomeStreetContext c, float xFrom, float xTo, float zMin, float zMax)
        {
            HomeStreetMaterials m = c.M;
            float length = HomeStreetSpec.DitchLidLength;
            c.Mesh(m.DitchShadow, new Vector3((xFrom + xTo) / 2f, 0f, (zMin + zMax) / 2f)).AddBoxMinMax(xFrom, xTo, -0.3f, -0.08f, zMin, zMax, bottom: false);
            // 從靠近主要道路的那一端開始排
            bool fromEast = Mathf.Abs(xTo) < Mathf.Abs(xFrom);
            float start = fromEast ? xTo : xFrom;
            float end = fromEast ? xFrom : xTo;
            float step = fromEast ? -length : length;
            int index = 0;
            for (float x = start; fromEast ? x > end + 1e-3f : x < end - 1e-3f; x += step, index++)
            {
                float x1 = fromEast ? Mathf.Max(x + step, end) : Mathf.Min(x + step, end);
                if (Mathf.Abs(x) > DetailRange)
                {
                    c.Mesh(m.DitchLid, new Vector3((x + end) / 2f, 0f, zMin)).AddBoxMinMax(Mathf.Min(x, end), Mathf.Max(x, end), -0.08f, 0f, zMin, zMax, bottom: false);
                    break;
                }
                bool grate = index % HomeStreetSpec.DitchGrateEvery == HomeStreetSpec.DitchGrateEvery / 2;
                float a = Mathf.Min(x, x1), b = Mathf.Max(x, x1);
                c.Mesh(grate ? m.Grate : m.DitchLid, new Vector3(a, 0f, zMin)).AddBoxMinMax(a + LidGap / 2f, b - LidGap / 2f, grate ? -0.03f : -0.08f, 0f, zMin + 0.004f, zMax - 0.004f, bottom: false);
            }
        }

        /// <summary>外側線：沿著折線（每一段都和 X 或 Z 平行），寬 15 公分，轉角處補滿。</summary>
        static void EdgeLine(HomeStreetContext c, params Vector3[] points)
        {
            float half = HomeStreetSpec.EdgeLineWidth / 2f;
            for (int k = 0; k < points.Length - 1; k++)
            {
                Vector3 a = points[k], b = points[k + 1];
                float xMin = Mathf.Min(a.x, b.x) - half, xMax = Mathf.Max(a.x, b.x) + half;
                float zMin = Mathf.Min(a.z, b.z) - half, zMax = Mathf.Max(a.z, b.z) + half;
                // 長的線分段，跟著區塊
                const float piece = 20f;
                bool alongX = xMax - xMin > zMax - zMin;
                float from = alongX ? xMin : zMin, to = alongX ? xMax : zMax;
                for (float s = from; s < to - 1e-3f; s += piece)
                {
                    float s1 = Mathf.Min(s + piece, to);
                    // 相鄰兩段只差一點高度，避免轉角重疊的地方閃爍
                    float y = LineHeight + (k % 2) * 0.0005f;
                    if (alongX) c.Mesh(c.M.Paint, new Vector3((s + s1) / 2f, 0f, zMin)).AddBoxMinMax(s, s1, 0f, y, zMin, zMax, bottom: false);
                    else c.Mesh(c.M.Paint, new Vector3(xMin, 0f, (s + s1) / 2f)).AddBoxMinMax(xMin, xMax, 0f, y, s, s1, bottom: false);
                }
            }
        }

        /// <summary>人孔蓋（直徑 0.6 公尺，高出路面 4 公釐）。</summary>
        static void Manhole(HomeStreetContext c, Vector3 at)
        {
            float r = HomeStreetSpec.ManholeDiameter / 2f;
            c.Mesh(c.M.Manhole, at).AddCylinder(at + Vector3.down * 0.02f, at + Vector3.up * 0.004f, r + 0.04f, r + 0.04f, 28);
        }

        /// <summary>消防栓的蓋子：黃色的漆框（沒有文字）圍著一塊長方形的鐵蓋。</summary>
        static void HydrantCover(HomeStreetContext c, Vector3 at)
        {
            HomeStreetMaterials m = c.M;
            const float outer = 0.32f, inner = 0.24f, lid = 0.2f;
            HomeStreetMeshBuilder paint = c.Mesh(m.HydrantPaint, at);
            paint.AddBoxMinMax(at.x - outer, at.x + outer, 0f, 0.003f, at.z - outer, at.z - inner, bottom: false);
            paint.AddBoxMinMax(at.x - outer, at.x + outer, 0f, 0.003f, at.z + inner, at.z + outer, bottom: false);
            paint.AddBoxMinMax(at.x - outer, at.x - inner, 0f, 0.003f, at.z - inner, at.z + inner, bottom: false);
            paint.AddBoxMinMax(at.x + inner, at.x + outer, 0f, 0.003f, at.z - inner, at.z + inner, bottom: false);
            c.Mesh(m.Manhole, at).AddBoxMinMax(at.x - lid, at.x + lid, 0f, 0.004f, at.z - lid * 0.7f, at.z + lid * 0.7f, bottom: false);
        }

        /// <summary>小的閥蓋（自來水、瓦斯；直徑 0.2 公尺）。</summary>
        static void ValveCover(HomeStreetContext c, Vector3 at)
        {
            c.Mesh(c.M.Manhole, at).AddCylinder(at + Vector3.down * 0.02f, at + Vector3.up * 0.003f, 0.11f, 0.11f, 16);
        }
    }
}
