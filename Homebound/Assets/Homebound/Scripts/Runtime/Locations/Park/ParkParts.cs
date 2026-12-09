using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 公園的幾何小工具：指定朝向的四邊形（自動決定頂點順序）、環狀的面（池的四周那一圈草地）、樹、灌木。
    /// 都加進 <see cref="HomeStreetMeshBuilder"/> 的合併網格，UV 以公尺計算。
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
        /// 一棵樹：往上稍微變細的樹幹、往上分出的幾根枝、頂端幾團凹凸不平的葉叢（日本公園常見的櫸木、櫻花這類闊葉樹的樹形；推估）。
        /// 葉叢的下緣至少 crownBottom 公尺高（園路的上方要留 2.2 公尺以上）。樹幹有碰撞體。
        /// </summary>
        public static void Tree(ParkContext c, Vector3 at, float height, float spread, float crownBottom, System.Random r)
        {
            ParkMaterials m = c.M;
            float trunkTop = Mathf.Max(crownBottom + 0.3f, height * 0.45f);
            float baseRadius = 0.12f + height * 0.012f;
            HomeStreetMeshBuilder bark = c.Mesh(m.Trunk, at);
            bark.AddCylinder(at + Vector3.down * 0.05f, at + Vector3.up * trunkTop, baseRadius, baseRadius * 0.7f, 8, false, false);
            Vector3 top = at + Vector3.up * trunkTop;
            int clumps = 6 + r.Next(3);
            for (int i = 0; i < clumps; i++)
            {
                float t = (float)i / clumps;
                float angle = t * Mathf.PI * 2f + Range(r, -0.35f, 0.35f);
                float reach = i == 0 ? 0f : spread * Range(r, 0.45f, 0.8f);
                float radius = i == 0 ? spread * 0.62f : spread * Range(r, 0.38f, 0.52f);
                float yHalf = radius * 0.72f;
                float y = i == 0 ? height - yHalf : Mathf.Lerp(crownBottom + yHalf, height - yHalf * 1.2f, Range(r, 0.15f, 0.75f));
                y = Mathf.Max(y, crownBottom + yHalf);
                var clump = new Vector3(at.x + Mathf.Cos(angle) * reach, y, at.z + Mathf.Sin(angle) * reach);
                if (i > 0) bark.AddCylinder(top, Vector3.Lerp(top, clump, 0.8f), baseRadius * 0.45f, baseRadius * 0.2f, 5, false, false);
                c.Mesh(i % 3 == 2 ? m.FoliageDark : m.Foliage, at).AddBlob(clump, new Vector3(radius * 1.1f, yHalf, radius), 0.26f, r.Next(), 12, 7);
            }
            c.PoleSolid("樹幹", at, trunkTop, baseRadius);
        }

        /// <summary>
        /// 灌木（杜鵑之類的低木）：半徑 radius 裡面擠著四、五團大小不一、凹凸不平的小葉叢（深淺兩種綠），高 height 公尺以內，
        /// 輪廓是一叢一叢的，不是一顆圓石頭。沒有碰撞體。
        /// </summary>
        public static void Shrub(ParkContext c, Vector3 at, float radius, float height, System.Random r)
        {
            int clumps = 4 + r.Next(2);
            for (int i = 0; i < clumps; i++)
            {
                float rr = radius * Range(r, 0.42f, 0.62f);
                float yHalf = Mathf.Min(rr * 0.9f, height / 2f) * Range(r, 0.75f, 1f);
                float angle = (float)i / clumps * Mathf.PI * 2f + Range(r, -0.4f, 0.4f);
                float reach = i == 0 ? 0f : (radius - rr) * Range(r, 0.6f, 1f);
                var offset = new Vector3(Mathf.Cos(angle) * reach, ParkSpec.LawnTop + yHalf * 0.85f, Mathf.Sin(angle) * reach);
                Material leaves = i % 2 == 0 ? c.M.FoliageDark : c.M.Foliage;
                c.Mesh(leaves, at).AddBlob(at + offset, new Vector3(rr * 1.05f, yHalf, rr), 0.34f, r.Next(), 9, 6);
            }
        }

        public static float Range(System.Random r, float min, float max) => min + (float)r.NextDouble() * (max - min);
    }
}
