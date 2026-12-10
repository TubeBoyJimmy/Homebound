using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 公園的幾何小工具：指定朝向的四邊形（自動決定頂點順序）、環狀的面（池的四周那一圈草地）、灌木。
    /// 四邊形、環狀的面加進 <see cref="HomeStreetMeshBuilder"/> 的合併網格，UV 以公尺計算；灌木交給共用的種樹工具（<see cref="ParkPlanting.Nature"/>）。
    /// </summary>
    public static class ParkParts
    {
        /// <summary>四邊形 a、b、c、d（依序繞一圈），正面朝 facing：順序反了就自己倒過來（Unity 以順時針為正面）。</summary>
        public static void Quad(HomeStreetMeshBuilder mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a) + Vector3.Cross(c - a, d - a);
            if (normal.sqrMagnitude < 1e-12f) return;
            // AddPolygon 把「從外面看順時針」當正面：順時針的四邊形用左手定則算出來的 Cross 指向正面
            if (Vector3.Dot(normal, facing) >= 0f) mesh.AddPolygon(a, b, c, d);
            else mesh.AddPolygon(d, c, b, a);
        }

        /// <summary>三角形，正面朝 facing。</summary>
        public static void Triangle(HomeStreetMeshBuilder mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 facing)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a);
            if (normal.sqrMagnitude < 1e-12f) return;
            if (Vector3.Dot(normal, facing) >= 0f) mesh.AddTriangle(a, b, c);
            else mesh.AddTriangle(c, b, a);
        }

        /// <summary>
        /// 多邊形每個頂點往外的方向（水平）：相鄰兩條邊的外側法線平均，再依轉角放大（斜接），往外推 width 時兩條邊都剛好平移 width。
        /// polygon 從上面看逆時針。
        /// </summary>
        public static Vector3[] OutwardOffsets(IReadOnlyList<Vector3> polygon, float width)
        {
            int n = polygon.Count;
            var result = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 prev = polygon[(i + n - 1) % n], here = polygon[i], next = polygon[(i + 1) % n];
                Vector3 e0 = (here - prev).normalized, e1 = (next - here).normalized;
                // 逆時針的多邊形，沿著邊前進時外側在右手邊：(dz, -dx)
                var n0 = new Vector3(e0.z, 0f, -e0.x);
                var n1 = new Vector3(e1.z, 0f, -e1.x);
                Vector3 bisector = (n0 + n1).normalized;
                float miter = Mathf.Max(0.5f, Vector3.Dot(bisector, n1));
                result[i] = bisector * (width / miter);
            }
            return result;
        }

        /// <summary>
        /// 環狀的面（朝上）：內圈 inner（從 center 看是星形，逆時針）到外框 rect（x、y 是世界的 x、z）之間，高度 y。
        /// 從 center 往每個內圈頂點、外框的四個角各射一條線，相鄰兩條線之間是一個四邊形；內圈頂點和外框之間距離太近的略過。
        /// </summary>
        public static void RingToRect(HomeStreetMeshBuilder mesh, IReadOnlyList<Vector3> inner, Vector3 center, Rect rect, float y)
        {
            var angles = new List<float>();
            foreach (Vector3 p in inner) angles.Add(Angle(p - center));
            foreach (Vector2 corner in new[] { new Vector2(rect.xMin, rect.yMin), new Vector2(rect.xMax, rect.yMin), new Vector2(rect.xMax, rect.yMax), new Vector2(rect.xMin, rect.yMax) })
                angles.Add(Angle(new Vector3(corner.x - center.x, 0f, corner.y - center.z)));
            angles.Sort();
            int count = angles.Count;
            var innerPts = new Vector3[count];
            var outerPts = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                var dir = new Vector3(Mathf.Cos(angles[i]), 0f, Mathf.Sin(angles[i]));
                innerPts[i] = RayToPolygon(inner, center, dir);
                outerPts[i] = RayToRect(rect, center, dir);
                innerPts[i].y = y;
                outerPts[i].y = y;
            }
            for (int i = 0; i < count; i++)
            {
                int j = (i + 1) % count;
                if ((outerPts[i] - innerPts[i]).sqrMagnitude < 1e-4f && (outerPts[j] - innerPts[j]).sqrMagnitude < 1e-4f) continue;
                Quad(mesh, innerPts[i], innerPts[j], outerPts[j], outerPts[i], Vector3.up);
            }
        }

        static float Angle(Vector3 d) => Mathf.Repeat(Mathf.Atan2(d.z, d.x), Mathf.PI * 2f);

        /// <summary>從 center 往 dir 的射線和多邊形（從 center 看是星形）的交點；找不到時用最遠的頂點方向。</summary>
        static Vector3 RayToPolygon(IReadOnlyList<Vector3> polygon, Vector3 center, Vector3 dir)
        {
            float best = float.PositiveInfinity;
            var o = new Vector2(center.x, center.z);
            var d = new Vector2(dir.x, dir.z);
            for (int i = 0; i < polygon.Count; i++)
            {
                Vector3 a3 = polygon[i], b3 = polygon[(i + 1) % polygon.Count];
                var a = new Vector2(a3.x, a3.z);
                var e = new Vector2(b3.x - a3.x, b3.z - a3.z);
                float denom = d.x * e.y - d.y * e.x;
                if (Mathf.Abs(denom) < 1e-9f) continue;
                Vector2 ao = a - o;
                float t = (ao.x * e.y - ao.y * e.x) / denom;
                float s = (ao.x * d.y - ao.y * d.x) / denom;
                if (t > 0f && s >= -1e-4f && s <= 1f + 1e-4f && t < best) best = t;
            }
            if (float.IsPositiveInfinity(best)) best = 0f;
            return new Vector3(center.x + dir.x * best, 0f, center.z + dir.z * best);
        }

        /// <summary>從 center（在 rect 裡面）往 dir 的射線和 rect 的邊的交點。</summary>
        static Vector3 RayToRect(Rect rect, Vector3 center, Vector3 dir)
        {
            float t = float.PositiveInfinity;
            if (dir.x > 1e-6f) t = Mathf.Min(t, (rect.xMax - center.x) / dir.x);
            if (dir.x < -1e-6f) t = Mathf.Min(t, (rect.xMin - center.x) / dir.x);
            if (dir.z > 1e-6f) t = Mathf.Min(t, (rect.yMax - center.z) / dir.z);
            if (dir.z < -1e-6f) t = Mathf.Min(t, (rect.yMin - center.z) / dir.z);
            return new Vector3(center.x + dir.x * t, 0f, center.z + dir.z * t);
        }

        /// <summary>
        /// 灌木（杜鵑之類的低木，2026-12-10 換成共用的葉叢：<see cref="NatureShrubs.Shrub"/>）：一顆暗的芯，外面一片一片的葉叢卡片，
        /// 輪廓碎碎的，不是一顆圓石頭。高 height 公尺以內；可走範圍的上方不放卡片（<see cref="ParkPlanting.Floor"/>）。沒有碰撞體。
        /// 樹（共用的 <see cref="TreeBuilder"/>）在 <see cref="ParkPlanting"/> 種。
        /// </summary>
        public static void Shrub(ParkContext c, Vector3 at, float radius, float height, System.Random r)
        {
            // 亂數照以前的算法消耗一樣多（四、五團球）：後面的景石、灌木的位置和大小和以前一樣
            int clumps = 4 + r.Next(2);
            for (int i = 0; i < clumps; i++)
            {
                r.NextDouble();
                r.NextDouble();
                r.NextDouble();
                if (i > 0) r.NextDouble();
                r.Next();
            }
            int seed = Mathf.RoundToInt(at.x * 100f) * 73856093 ^ Mathf.RoundToInt(at.z * 100f) * 19349663;
            ParkPlanting.Nature(c).Shrub(new Vector3(at.x, ParkSpec.LawnTop, at.z), radius, height, seed);
        }

        public static float Range(System.Random r, float min, float max) => min + (float)r.NextDouble() * (max - min);
    }
}
