using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 海邊的幾何小工具（加進 <see cref="HomeStreetMeshBuilder"/> 的合併網格，UV 以公尺計算）：
    /// 指定朝向的四邊形、三角形（自動決定頂點順序），兩面都看得到的細長葉片（芒草、海邊的草）。
    /// </summary>
    public static class BeachShapes
    {
        /// <summary>四邊形 a、b、c、d（依序繞一圈），正面朝 facing：順序反了就自己倒過來（Unity 以順時針為正面）。</summary>
        public static void Quad(HomeStreetMeshBuilder mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a) + Vector3.Cross(c - a, d - a);
            if (normal.sqrMagnitude < 1e-12f) return;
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

        /// <summary>兩面都看得到的四邊形（兩個方向各一份，法線各自朝外：從哪一面看光照都對）。</summary>
        public static void TwoSided(HomeStreetMeshBuilder mesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a) + Vector3.Cross(c - a, d - a);
            if (normal.sqrMagnitude < 1e-12f) return;
            mesh.AddPolygon(a, b, c, d);
            mesh.AddPolygon(d, c, b, a);
        }

        /// <summary>
        /// 一片彎的細長葉片（芒草、海邊的草）：從 root 往 direction 長出去、長 length，往 bendDirection 彎（彎的程度 bend：0 直、1 彎到水平），
        /// 寬 width（尖端收成一點），segments 段。兩面都看得到。
        /// </summary>
        public static void Blade(HomeStreetMeshBuilder mesh, Vector3 root, Vector3 direction, Vector3 bendDirection, float length, float bend, float width, int segments)
        {
            direction.Normalize();
            Vector3 side = Vector3.Cross(direction, bendDirection);
            if (side.sqrMagnitude < 1e-6f) side = Vector3.Cross(direction, Vector3.right);
            side.Normalize();
            Vector3 prev = root;
            Vector3 prevDir = direction;
            float step = length / segments;
            for (int i = 0; i < segments; i++)
            {
                float t0 = (float)i / segments, t1 = (float)(i + 1) / segments;
                Vector3 dir = Vector3.Slerp(direction, bendDirection.normalized, bend * t1 * t1).normalized;
                Vector3 next = prev + (prevDir + dir).normalized * step;
                float w0 = width * (1f - t0 * 0.85f) / 2f, w1 = width * (1f - t1 * 0.85f) / 2f;
                if (i == segments - 1) w1 = 0.001f;
                TwoSided(mesh, prev - side * w0, prev + side * w0, next + side * w1, next - side * w1);
                prev = next;
                prevDir = dir;
            }
        }

        /// <summary>小的範圍內的亂數（min–max）。</summary>
        public static float Range(System.Random r, float min, float max) => min + (float)r.NextDouble() * (max - min);
    }
}
