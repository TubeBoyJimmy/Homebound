using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 手沖這一半的精修外觀（DESIGN.md §5 M5 第五批）用的網格工具。形狀有這幾種：
    /// <list type="bullet">
    /// <item>旋轉體（<see cref="Lathe"/>）：一條（半徑, 高度）的輪廓線繞著垂直的軸轉一圈——杯子、濾杯、豆倉、壺身。</item>
    /// <item>放樣的柱體（<see cref="Loft"/>）：一個底面形狀（圓角長方形、水滴形）往上長，邊緣可以倒圓角——機身、秤、旋鈕。</item>
    /// <item>管子（<see cref="Sweep"/>）：沿著一條曲線的圓或橢圓——鵝頸壺嘴、握把。</item>
    /// <item>方塊、四邊形、多邊形、中間有圓洞的板子（<see cref="Plate"/>）。</item>
    /// </list>
    /// 輪廓線的正面是「沿著折線走的右手邊」：由下往上走是朝外、由上往下走是朝內、往軸心走是朝上；轉折超過 smoothAngle 度（預設 50 度）的點是硬邊。
    /// 正面的定義和 Unity 一樣：三角形 (a, b, c) 的正面是 Cross(b − a, c − a) 指的那一邊。
    /// 同一種材質的形狀收集起來，最後合併成一個網格、一個 renderer（<see cref="Flush"/>）；網格用 <see cref="BarStation.OwnAsset"/> 登記，
    /// 吧台刪掉時一起釋放。只產生看得到的東西：沒有碰撞體、沒有腳本。
    /// </summary>
    public sealed class RefinedPourOverMesh
    {
        /// <summary>旋轉體的貼圖座標：繞一圈（u 繞著軸、v 沿著輪廓線），或從上面往下投影。</summary>
        public enum Mapping { Around, TopDown }

        /// <summary>做好的一個網格和它的材質（同一個形狀要放好幾份時，用 <see cref="Attach"/> 共用網格）。</summary>
        public readonly struct Part
        {
            public readonly Mesh Mesh;
            public readonly Material Material;

            public Part(Mesh mesh, Material material)
            {
                Mesh = mesh;
                Material = material;
            }
        }

        sealed class Batch
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<Vector2> Uv = new List<Vector2>();
            public readonly List<int> Triangles = new List<int>();
        }

        /// <summary>輪廓線上的一圈：位置、法線（在輪廓線的平面上）、從起點量的長度；硬邊的地方同一點有兩圈，中間不連面。</summary>
        struct Ring
        {
            public Vector2 Point;
            public Vector2 Normal;
            public float Length;
            public bool StartsStrip;
        }

        readonly Dictionary<Material, Batch> _batches = new Dictionary<Material, Batch>();
        readonly List<Material> _order = new List<Material>();
        Matrix4x4 _frame = Matrix4x4.identity;
        Matrix4x4 _normalFrame = Matrix4x4.identity;

        /// <summary>接下來加進來的形狀要套用的變換（位置、方向；也可以縮放，法線會跟著修正）。</summary>
        public Matrix4x4 Frame
        {
            get => _frame;
            set
            {
                _frame = value;
                _normalFrame = value.inverse.transpose;
            }
        }

        public void SetFrame(Vector3 position, Quaternion rotation)
        {
            Frame = Matrix4x4.TRS(position, rotation, Vector3.one);
        }

        public void ResetFrame()
        {
            Frame = Matrix4x4.identity;
        }

        /// <summary>目前收集了幾個三角形。</summary>
        public int TriangleCount
        {
            get
            {
                int count = 0;
                foreach (Batch b in _batches.Values) count += b.Triangles.Count / 3;
                return count;
            }
        }

        // ---- 旋轉體 ----

        /// <summary>
        /// 旋轉體：profile 是（半徑, 高度）的折線，繞著通過 origin 的垂直軸（Frame 裡的 +Y）轉一圈，分 segments 段。
        /// uv：貼圖上的範圍；mapping = Around 時 u 繞一圈、v 沿著輪廓線，TopDown 時從上往下投影（半徑 planarRadius 對到範圍的邊）。
        /// shape：每一點的變形（角度（弧度，0 = +X、往 +Z 轉）、位置 → 新的位置），例如杯口的嘴。
        /// </summary>
        public void Lathe(Material material, Vector3 origin, IList<Vector2> profile, int segments, Rect uv = default,
            Mapping mapping = Mapping.Around, float planarRadius = 0.05f, Func<float, Vector3, Vector3> shape = null, float smoothAngle = 50f)
        {
            if (profile == null || profile.Count < 2) return;
            Batch b = For(material);
            List<Ring> rings = Rings(profile, smoothAngle);
            float total = Mathf.Max(1e-6f, rings[rings.Count - 1].Length);
            int stride = segments + 1;
            int start = b.Vertices.Count;
            foreach (Ring ring in rings)
            {
                for (int i = 0; i <= segments; i++)
                {
                    float angle = 2f * Mathf.PI * i / segments;
                    var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    Vector3 local = dir * ring.Point.x + Vector3.up * ring.Point.y;
                    if (shape != null) local = shape(angle, local);
                    Vector3 normal = dir * ring.Normal.x + Vector3.up * ring.Normal.y;
                    Vector2 t = mapping == Mapping.Around
                        ? new Vector2((float)i / segments, ring.Length / total)
                        : new Vector2(0.5f + local.x / (2f * planarRadius), 0.5f + local.z / (2f * planarRadius));
                    Vertex(b, origin + local, normal, Map(uv, t));
                }
            }
            for (int j = 0; j < rings.Count - 1; j++)
            {
                if (rings[j + 1].StartsStrip) continue;
                if ((rings[j + 1].Point - rings[j].Point).sqrMagnitude < 1e-14f) continue;
                bool poleLow = rings[j].Point.x < 1e-6f, poleHigh = rings[j + 1].Point.x < 1e-6f;
                for (int i = 0; i < segments; i++)
                {
                    int a = start + j * stride + i, d = a + 1, up = a + stride, c = up + 1;
                    if (!poleHigh) Tri(b, a, up, c);
                    if (!poleLow) Tri(b, a, c, d);
                }
            }
        }

        // ---- 放樣的柱體 ----

        /// <summary>
        /// 柱體：outline 是底面的形狀（Frame 的 XZ 平面上、從上面看是逆時針——從 +X 轉向 +Z——的封閉折線；normals 是每一點往外的法線），
        /// profile 是（往外的偏移, 高度）的折線，用法和 <see cref="Lathe"/> 的（半徑, 高度）一樣。
        /// capTop、capBottom：把最上、最下那一圈封起來（從 fanCentre 拉三角形；沒給就用那一圈的重心）。
        /// </summary>
        public void Loft(Material material, IList<Vector2> outline, IList<Vector2> normals, IList<Vector2> profile, bool capTop, bool capBottom,
            Rect uv = default, Vector2? fanCentre = null, float smoothAngle = 50f)
        {
            if (outline == null || outline.Count < 3 || profile == null || profile.Count < 1) return;
            Batch b = For(material);
            int n = outline.Count;
            if (profile.Count >= 2)
            {
                List<Ring> rings = Rings(profile, smoothAngle);
                float total = Mathf.Max(1e-6f, rings[rings.Count - 1].Length);
                var along = new float[n + 1];
                for (int i = 1; i <= n; i++) along[i] = along[i - 1] + Vector2.Distance(outline[i % n], outline[i - 1]);
                float perimeter = Mathf.Max(1e-6f, along[n]);
                int stride = n + 1;
                int start = b.Vertices.Count;
                foreach (Ring ring in rings)
                {
                    for (int i = 0; i <= n; i++)
                    {
                        Vector2 outward = normals[i % n];
                        Vector2 p = outline[i % n] + outward * ring.Point.x;
                        var normal = new Vector3(outward.x * ring.Normal.x, ring.Normal.y, outward.y * ring.Normal.x);
                        Vertex(b, new Vector3(p.x, ring.Point.y, p.y), normal, Map(uv, new Vector2(along[i] / perimeter, ring.Length / total)));
                    }
                }
                for (int j = 0; j < rings.Count - 1; j++)
                {
                    if (rings[j + 1].StartsStrip) continue;
                    if ((rings[j + 1].Point - rings[j].Point).sqrMagnitude < 1e-14f) continue;
                    for (int i = 0; i < n; i++)
                    {
                        int a = start + j * stride + i, d = a + 1, up = a + stride, c = up + 1;
                        Tri(b, a, up, c);
                        Tri(b, a, c, d);
                    }
                }
            }
            if (capTop) Cap(b, outline, normals, profile[profile.Count - 1], true, uv, fanCentre);
            if (capBottom) Cap(b, outline, normals, profile[0], false, uv, fanCentre);
        }

        void Cap(Batch b, IList<Vector2> outline, IList<Vector2> normals, Vector2 ring, bool up, Rect uv, Vector2? fanCentre)
        {
            int n = outline.Count;
            var points = new Vector2[n];
            Vector2 sum = Vector2.zero;
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < n; i++)
            {
                points[i] = outline[i] + normals[i] * ring.x;
                sum += points[i];
                min = Vector2.Min(min, points[i]);
                max = Vector2.Max(max, points[i]);
            }
            Vector2 centre = fanCentre ?? sum / n;
            Vector2 size = Vector2.Max(max - min, new Vector2(1e-6f, 1e-6f));
            Vector3 normal = up ? Vector3.up : Vector3.down;
            int c = Vertex(b, new Vector3(centre.x, ring.y, centre.y), normal, Map(uv, new Vector2((centre.x - min.x) / size.x, (centre.y - min.y) / size.y)));
            int first = b.Vertices.Count;
            for (int i = 0; i < n; i++)
                Vertex(b, new Vector3(points[i].x, ring.y, points[i].y), normal, Map(uv, new Vector2((points[i].x - min.x) / size.x, (points[i].y - min.y) / size.y)));
            for (int i = 0; i < n; i++)
            {
                int p0 = first + i, p1 = first + (i + 1) % n;
                if (up) Tri(b, c, p1, p0);
                else Tri(b, c, p0, p1);
            }
        }

        // ---- 管子 ----

        /// <summary>
        /// 管子：path 是中心線；radiusA、radiusB 是每一點的截面半徑（橢圓：A 沿著「上」、B 沿著另一個方向），截面分 sides 段。
        /// 第一點的「上」是 up 投影到截面上的方向，之後沿著管子平行移動（不會扭）。capStart、capEnd：兩端封起來。
        /// subdivide &gt; 1 時，中心線每一段用平滑的曲線（Catmull-Rom，經過每一個點）再切成 subdivide 段，半徑照比例內插；兩端的點不變。
        /// 貼圖座標：u 繞著截面、v 沿著管子。
        /// </summary>
        public void Sweep(Material material, IList<Vector3> path, IList<float> radiusA, IList<float> radiusB, int sides, Vector3 up,
            bool capStart, bool capEnd, Rect uv = default, int subdivide = 1)
        {
            if (path.Count < 2) return;
            if (subdivide > 1) Smooth(ref path, ref radiusA, ref radiusB, subdivide);
            int count = path.Count;
            Batch b = For(material);
            var tangents = new Vector3[count];
            for (int j = 0; j < count; j++)
                tangents[j] = (path[Mathf.Min(count - 1, j + 1)] - path[Mathf.Max(0, j - 1)]).normalized;
            var ups = new Vector3[count];
            Vector3 first = Vector3.ProjectOnPlane(up, tangents[0]);
            if (first.sqrMagnitude < 1e-8f) first = Vector3.ProjectOnPlane(Vector3.right, tangents[0]);
            if (first.sqrMagnitude < 1e-8f) first = Vector3.ProjectOnPlane(Vector3.forward, tangents[0]);
            ups[0] = first.normalized;
            for (int j = 1; j < count; j++)
            {
                Vector3 carried = Quaternion.FromToRotation(tangents[j - 1], tangents[j]) * ups[j - 1];
                ups[j] = Vector3.ProjectOnPlane(carried, tangents[j]).normalized;
            }
            var along = new float[count];
            for (int j = 1; j < count; j++) along[j] = along[j - 1] + Vector3.Distance(path[j], path[j - 1]);
            float length = Mathf.Max(1e-6f, along[count - 1]);
            int stride = sides + 1;
            var ring = new Vector3[count, stride];
            int start = b.Vertices.Count;
            for (int j = 0; j < count; j++)
            {
                Vector3 side = Vector3.Cross(tangents[j], ups[j]);
                float a = Mathf.Max(1e-6f, radiusA[j]), r = Mathf.Max(1e-6f, radiusB[j]);
                for (int k = 0; k <= sides; k++)
                {
                    float phi = 2f * Mathf.PI * k / sides;
                    float cos = Mathf.Cos(phi), sin = Mathf.Sin(phi);
                    Vector3 offset = ups[j] * (cos * a) + side * (sin * r);
                    Vector3 normal = ups[j] * (cos / a) + side * (sin / r);
                    ring[j, k] = path[j] + offset;
                    Vertex(b, ring[j, k], normal, Map(uv, new Vector2((float)k / sides, along[j] / length)));
                }
            }
            // 截面的角度從「上」轉向 Cross(切線, 上)：(a, b, c) 會朝內，所以反過來排
            for (int j = 0; j < count - 1; j++)
            {
                for (int k = 0; k < sides; k++)
                {
                    int a = start + j * stride + k, d = a + 1, next = a + stride, c = next + 1;
                    Tri(b, a, c, next);
                    Tri(b, a, d, c);
                }
            }
            if (capStart) SweepCap(b, path[0], -tangents[0], ring, 0, sides, false, uv);
            if (capEnd) SweepCap(b, path[count - 1], tangents[count - 1], ring, count - 1, sides, true, uv);
        }

        void SweepCap(Batch b, Vector3 centre, Vector3 normal, Vector3[,] ring, int j, int sides, bool end, Rect uv)
        {
            Vector2 middle = Map(uv, new Vector2(0.5f, end ? 1f : 0f));
            int c = Vertex(b, centre, normal, middle);
            int first = b.Vertices.Count;
            for (int k = 0; k < sides; k++) Vertex(b, ring[j, k], normal, middle);
            for (int k = 0; k < sides; k++)
            {
                int p0 = first + k, p1 = first + (k + 1) % sides;
                if (end) Tri(b, c, p0, p1);
                else Tri(b, c, p1, p0);
            }
        }

        /// <summary>粗細固定的管子。</summary>
        public void Sweep(Material material, IList<Vector3> path, float radiusA, float radiusB, int sides, Vector3 up, bool capStart, bool capEnd,
            Rect uv = default, int subdivide = 1)
        {
            var a = new float[path.Count];
            var r = new float[path.Count];
            for (int i = 0; i < path.Count; i++)
            {
                a[i] = radiusA;
                r[i] = radiusB;
            }
            Sweep(material, path, a, r, sides, up, capStart, capEnd, uv, subdivide);
        }

        /// <summary>中心線每一段切成 subdivide 段（Catmull-Rom，經過原本的每一點；兩端往外延伸一點當作控制點），半徑線性內插。</summary>
        static void Smooth(ref IList<Vector3> path, ref IList<float> radiusA, ref IList<float> radiusB, int subdivide)
        {
            IList<Vector3> source = path;
            int n = source.Count;
            var points = new List<Vector3>();
            var a = new List<float>();
            var b = new List<float>();
            Vector3 At(int i) => i < 0 ? 2f * source[0] - source[1] : (i >= n ? 2f * source[n - 1] - source[n - 2] : source[i]);
            for (int i = 0; i < n - 1; i++)
            {
                Vector3 p0 = At(i - 1), p1 = At(i), p2 = At(i + 1), p3 = At(i + 2);
                for (int s = 0; s < subdivide; s++)
                {
                    float t = (float)s / subdivide;
                    float t2 = t * t, t3 = t2 * t;
                    points.Add(0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3));
                    a.Add(Mathf.Lerp(radiusA[i], radiusA[i + 1], t));
                    b.Add(Mathf.Lerp(radiusB[i], radiusB[i + 1], t));
                }
            }
            points.Add(path[n - 1]);
            a.Add(radiusA[n - 1]);
            b.Add(radiusB[n - 1]);
            path = points;
            radiusA = a;
            radiusB = b;
        }

        // ---- 方塊、平面 ----

        /// <summary>
        /// 方塊（中心、大小、方向；都在 Frame 裡）。每一面的貼圖座標以公尺計（uvMeters 公尺 = 整個 uv 範圍），
        /// v 沿著方塊最長的那一邊（木紋順著長邊）。skipBottom：底面不畫（放在檯面上看不到）。
        /// </summary>
        public void Box(Material material, Vector3 centre, Vector3 size, Quaternion rotation, Rect uv = default, float uvMeters = 0.25f, bool skipBottom = false)
        {
            Vector3 half = size * 0.5f;
            int longest = size.x >= size.y && size.x >= size.z ? 0 : (size.y >= size.z ? 1 : 2);
            for (int face = 0; face < 6; face++)
            {
                int axis = face / 2;
                float sign = face % 2 == 0 ? 1f : -1f;
                if (skipBottom && axis == 1 && sign < 0f) continue;
                int ua = (axis + 1) % 3, va = (axis + 2) % 3;
                if (ua == longest)
                {
                    int swap = ua;
                    ua = va;
                    va = swap;
                }
                Vector3 n = Axis(axis) * sign;
                Vector3 u = Axis(ua) * half[ua], v = Axis(va) * half[va];
                Vector3 c = centre + rotation * (n * half[axis]);
                Vector3 ru = rotation * u, rv = rotation * v, rn = rotation * n;
                float su = size[ua] / uvMeters, sv = size[va] / uvMeters;
                Quad(material, c - ru - rv, c - ru + rv, c + ru + rv, c + ru - rv, rn, uv,
                    new Vector2(0f, 0f), new Vector2(0f, sv), new Vector2(su, sv), new Vector2(su, 0f));
            }
        }

        static Vector3 Axis(int index)
        {
            return index == 0 ? Vector3.right : (index == 1 ? Vector3.up : Vector3.forward);
        }

        /// <summary>四邊形 p0–p1–p2–p3（繞一圈的順序）；正面朝 normal（順序反了會自己翻過來）。t0–t3 是在 uv 範圍裡的比例。</summary>
        public void Quad(Material material, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 normal, Rect uv,
            Vector2 t0, Vector2 t1, Vector2 t2, Vector2 t3)
        {
            Batch b = For(material);
            int i0 = Vertex(b, p0, normal, Map(uv, t0));
            int i1 = Vertex(b, p1, normal, Map(uv, t1));
            int i2 = Vertex(b, p2, normal, Map(uv, t2));
            int i3 = Vertex(b, p3, normal, Map(uv, t3));
            if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), normal) >= 0f)
            {
                Tri(b, i0, i1, i2);
                Tri(b, i0, i2, i3);
            }
            else
            {
                Tri(b, i0, i2, i1);
                Tri(b, i0, i3, i2);
            }
        }

        public void Quad(Material material, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 normal, Rect uv = default)
        {
            Quad(material, p0, p1, p2, p3, normal, uv, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f));
        }

        /// <summary>凸的（或從重心看是星形的）平面多邊形，正面朝 normal。</summary>
        public void Polygon(Material material, IList<Vector3> points, Vector3 normal, Rect uv = default)
        {
            int n = points.Count;
            if (n < 3) return;
            Batch b = For(material);
            Vector3 centre = Vector3.zero;
            foreach (Vector3 p in points) centre += p;
            centre /= n;
            Vector2 middle = Map(uv, new Vector2(0.5f, 0.5f));
            int c = Vertex(b, centre, normal, middle);
            int first = b.Vertices.Count;
            foreach (Vector3 p in points) Vertex(b, p, normal, middle);
            bool flip = Vector3.Dot(Vector3.Cross(points[0] - centre, points[1] - centre), normal) < 0f;
            for (int i = 0; i < n; i++)
            {
                int p0 = first + i, p1 = first + (i + 1) % n;
                if (flip) Tri(b, c, p1, p0);
                else Tri(b, c, p0, p1);
            }
        }

        /// <summary>
        /// 水平的簡單多邊形（可以是凹的，例如 EK43 前面開口的 U 形底座）：outline 是 XZ 平面上的點（從上面看逆時針），高度 y，
        /// 正面朝上（up）或朝下。用耳切法切成三角形；貼圖從上面投影（uvMeters 公尺 = 整個 uv 範圍）。
        /// </summary>
        public void FlatPolygon(Material material, IList<Vector2> outline, float y, bool up, Rect uv = default, float uvMeters = 0.25f)
        {
            int n = outline.Count;
            if (n < 3) return;
            Batch b = For(material);
            Vector3 normal = up ? Vector3.up : Vector3.down;
            int start = b.Vertices.Count;
            foreach (Vector2 p in outline)
                Vertex(b, new Vector3(p.x, y, p.y), normal, Map(uv, new Vector2(p.x / uvMeters, p.y / uvMeters)));
            List<int> triangles = EarClip(outline);
            for (int t = 0; t < triangles.Count; t += 3)
            {
                // 耳切法的三角形從上面看是逆時針（Cross 朝 −Y）：朝上要反過來
                if (up) Tri(b, start + triangles[t], start + triangles[t + 2], start + triangles[t + 1]);
                else Tri(b, start + triangles[t], start + triangles[t + 1], start + triangles[t + 2]);
            }
        }

        /// <summary>耳切法：簡單多邊形（逆時針，從 +X 轉向 +Z）切成三角形，回傳頂點索引（每個三角形照逆時針排）。</summary>
        static List<int> EarClip(IList<Vector2> polygon)
        {
            var result = new List<int>();
            int n = polygon.Count;
            var index = new List<int>(n);
            float area = 0f;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = polygon[i], c = polygon[(i + 1) % n];
                area += a.x * c.y - c.x * a.y;
            }
            for (int i = 0; i < n; i++) index.Add(area > 0f ? i : n - 1 - i);
            int guard = 0;
            while (index.Count > 3 && guard++ < 4 * n * n)
            {
                bool clipped = false;
                for (int i = 0; i < index.Count && !clipped; i++)
                {
                    int ia = index[(i - 1 + index.Count) % index.Count], ib = index[i], ic = index[(i + 1) % index.Count];
                    Vector2 a = polygon[ia], bb = polygon[ib], c = polygon[ic];
                    if (Cross2(bb - a, c - bb) <= 1e-12f) continue;
                    bool inside = false;
                    foreach (int j in index)
                    {
                        if (j == ia || j == ib || j == ic) continue;
                        Vector2 p = polygon[j];
                        if (Cross2(bb - a, p - a) >= -1e-12f && Cross2(c - bb, p - bb) >= -1e-12f && Cross2(a - c, p - c) >= -1e-12f)
                        {
                            inside = true;
                            break;
                        }
                    }
                    if (inside) continue;
                    result.Add(ia);
                    result.Add(ib);
                    result.Add(ic);
                    index.RemoveAt(i);
                    clipped = true;
                }
                if (clipped) continue;
                // 找不到耳朵：拿掉共線的點再試
                for (int i = 0; i < index.Count && !clipped; i++)
                {
                    Vector2 a = polygon[index[(i - 1 + index.Count) % index.Count]], bb = polygon[index[i]], c = polygon[index[(i + 1) % index.Count]];
                    if (Mathf.Abs(Cross2(bb - a, c - bb)) > 1e-12f) continue;
                    index.RemoveAt(i);
                    clipped = true;
                }
                if (!clipped) break;
            }
            if (index.Count == 3)
            {
                result.Add(index[0]);
                result.Add(index[1]);
                result.Add(index[2]);
            }
            return result;
        }

        static float Cross2(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        /// <summary>
        /// 中間有圓洞的板子（木頭的手沖架）：外形是圓角長方形（中心 centre、半寬 half，在 XZ 平面上），從 y0 到 y1；
        /// 洞的半徑 holeRadius。貼圖從上面投影，uvMeters 公尺 = 整個 uv 範圍，v 沿著 X（木紋順著長邊）。
        /// </summary>
        public void Plate(Material material, Vector2 centre, Vector2 half, float cornerRadius, int cornerSegments, float holeRadius, int holeSegments,
            float y0, float y1, Rect uv, float uvMeters)
        {
            var outline = new List<Vector2>();
            var normals = new List<Vector2>();
            RoundedRect(centre, half, cornerRadius, cornerSegments, outline, normals);
            // 外圈的側面
            Loft(material, outline, normals, new[] { new Vector2(0f, y0), new Vector2(0f, y1) }, false, false, uv);
            // 洞的內壁（由上往下走：朝向洞的中心）
            Lathe(material, new Vector3(centre.x, 0f, centre.y), new[] { new Vector2(holeRadius, y1), new Vector2(holeRadius, y0) }, holeSegments, uv);
            var hole = new List<Vector2>();
            for (int i = 0; i < holeSegments; i++)
            {
                float angle = 2f * Mathf.PI * i / holeSegments;
                hole.Add(centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * holeRadius);
            }
            Vector2 origin = centre - half;
            Annulus(material, centre, outline, hole, y1, true, uv, origin, uvMeters);
            Annulus(material, centre, outline, hole, y0, false, uv, origin, uvMeters);
        }

        /// <summary>兩圈之間的平面（outer、inner 都是以 centre 為中心的星形折線，從上面看逆時針），朝上或朝下。</summary>
        void Annulus(Material material, Vector2 centre, IList<Vector2> outer, IList<Vector2> inner, float y, bool up, Rect uv, Vector2 uvOrigin, float uvMeters)
        {
            Batch b = For(material);
            Vector3 normal = up ? Vector3.up : Vector3.down;
            int m = outer.Count, n = inner.Count;
            var outerIndex = new int[m];
            var innerIndex = new int[n];
            for (int i = 0; i < m; i++) outerIndex[i] = Vertex(b, new Vector3(outer[i].x, y, outer[i].y), normal, PlanarUv(uv, outer[i], uvOrigin, uvMeters));
            for (int j = 0; j < n; j++) innerIndex[j] = Vertex(b, new Vector3(inner[j].x, y, inner[j].y), normal, PlanarUv(uv, inner[j], uvOrigin, uvMeters));
            // 兩圈各自的角度（遞增、展開成連續的），內圈從最接近外圈第一點的那一點開始
            var outerAngle = new float[m + 1];
            for (int i = 0; i <= m; i++)
            {
                Vector2 d = outer[i % m] - centre;
                float a = Mathf.Atan2(d.y, d.x);
                while (i > 0 && a <= outerAngle[i - 1]) a += 2f * Mathf.PI;
                outerAngle[i] = a;
            }
            int shift = 0;
            float best = float.MaxValue;
            for (int j = 0; j < n; j++)
            {
                Vector2 d = inner[j] - centre;
                float delta = Mathf.Abs(Mathf.DeltaAngle(outerAngle[0] * Mathf.Rad2Deg, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg));
                if (delta < best)
                {
                    best = delta;
                    shift = j;
                }
            }
            var innerAngle = new float[n + 1];
            for (int j = 0; j <= n; j++)
            {
                Vector2 d = inner[(shift + j) % n] - centre;
                float a = Mathf.Atan2(d.y, d.x);
                if (j == 0) a = outerAngle[0] + Mathf.DeltaAngle(outerAngle[0] * Mathf.Rad2Deg, a * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                else
                    while (a <= innerAngle[j - 1]) a += 2f * Mathf.PI;
                innerAngle[j] = a;
            }
            int io = 0, ii = 0;
            while (io < m || ii < n)
            {
                bool advanceOuter = ii >= n || (io < m && outerAngle[io + 1] <= innerAngle[ii + 1]);
                int o0 = outerIndex[io % m], o1 = outerIndex[(io + 1) % m];
                int i0 = innerIndex[(shift + ii) % n], i1 = innerIndex[(shift + ii + 1) % n];
                if (advanceOuter)
                {
                    if (up) Tri(b, o0, i0, o1);
                    else Tri(b, o0, o1, i0);
                    io++;
                }
                else
                {
                    if (up) Tri(b, o0, i0, i1);
                    else Tri(b, o0, i1, i0);
                    ii++;
                }
            }
        }

        static Vector2 PlanarUv(Rect uv, Vector2 point, Vector2 origin, float meters)
        {
            // v 沿著 X、u 沿著 Z（木紋順著板子的長邊）
            return Map(uv, new Vector2((point.y - origin.y) / meters, (point.x - origin.x) / meters));
        }

        // ---- 外形的小工具 ----

        /// <summary>圓角長方形（中心 centre、半寬 half、圓角半徑 radius，每個角 cornerSegments 段），從上面看逆時針；normals 是往外的法線。</summary>
        public static void RoundedRect(Vector2 centre, Vector2 half, float radius, int cornerSegments, List<Vector2> points, List<Vector2> normals)
        {
            points.Clear();
            normals.Clear();
            radius = Mathf.Clamp(radius, 1e-4f, Mathf.Min(half.x, half.y));
            cornerSegments = Mathf.Max(1, cornerSegments);
            Vector2[] corners =
            {
                new Vector2(half.x - radius, half.y - radius), new Vector2(-half.x + radius, half.y - radius),
                new Vector2(-half.x + radius, -half.y + radius), new Vector2(half.x - radius, -half.y + radius),
            };
            for (int c = 0; c < 4; c++)
            {
                for (int s = 0; s <= cornerSegments; s++)
                {
                    float angle = (c * 90f + 90f * s / cornerSegments) * Mathf.Deg2Rad;
                    var n = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    points.Add(centre + corners[c] + n * radius);
                    normals.Add(n);
                }
            }
        }

        /// <summary>從一圈點（從上面看逆時針）算出每一點往外的法線。</summary>
        public static void OutlineNormals(IList<Vector2> points, List<Vector2> normals)
        {
            normals.Clear();
            int n = points.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 t = points[(i + 1) % n] - points[(i - 1 + n) % n];
                normals.Add(new Vector2(t.y, -t.x).normalized);
            }
        }

        // ---- 建成物件 ----

        /// <summary>把收集到的形狀建成網格（每種材質一個，用 station.OwnAsset 登記），然後清空。</summary>
        public List<Part> Build(BarStation station, string name)
        {
            var parts = new List<Part>();
            foreach (Material material in _order)
            {
                Batch b = _batches[material];
                if (b.Triangles.Count == 0) continue;
                var mesh = new Mesh { name = name + "_" + material.name };
                if (b.Vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(b.Vertices);
                mesh.SetNormals(b.Normals);
                mesh.SetUVs(0, b.Uv);
                mesh.SetTriangles(b.Triangles, 0);
                mesh.RecalculateBounds();
                station.OwnAsset(mesh);
                parts.Add(new Part(mesh, material));
            }
            _batches.Clear();
            _order.Clear();
            ResetFrame();
            return parts;
        }

        /// <summary>每個網格一個物件（只有 MeshFilter＋MeshRenderer），放在 parent 底下。透明的材質不投射陰影。</summary>
        public static List<MeshRenderer> Attach(Transform parent, IReadOnlyList<Part> parts, string name)
        {
            var renderers = new List<MeshRenderer>();
            foreach (Part part in parts)
            {
                var go = new GameObject(name + "（" + part.Material.name + "）");
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = part.Mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = part.Material;
                if (part.Material.renderQueue >= (int)RenderQueue.Transparent) renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderers.Add(renderer);
            }
            return renderers;
        }

        /// <summary><see cref="Build"/> 再 <see cref="Attach"/>。</summary>
        public List<MeshRenderer> Flush(Transform parent, BarStation station, string name)
        {
            return Attach(parent, Build(station, name), name);
        }

        // ---- 內部 ----

        Batch For(Material material)
        {
            if (material == null) throw new ArgumentNullException(nameof(material));
            if (!_batches.TryGetValue(material, out Batch batch))
            {
                batch = new Batch();
                _batches.Add(material, batch);
                _order.Add(material);
            }
            return batch;
        }

        int Vertex(Batch b, Vector3 position, Vector3 normal, Vector2 uv)
        {
            b.Vertices.Add(_frame.MultiplyPoint3x4(position));
            Vector3 n = _normalFrame.MultiplyVector(normal);
            b.Normals.Add(n.sqrMagnitude > 1e-12f ? n.normalized : Vector3.up);
            b.Uv.Add(uv);
            return b.Vertices.Count - 1;
        }

        static void Tri(Batch b, int i0, int i1, int i2)
        {
            b.Triangles.Add(i0);
            b.Triangles.Add(i1);
            b.Triangles.Add(i2);
        }

        static Vector2 Map(Rect rect, Vector2 t)
        {
            return new Vector2(rect.x + rect.width * Mathf.Clamp01(t.x), rect.y + rect.height * Mathf.Clamp01(t.y));
        }

        static List<Ring> Rings(IList<Vector2> profile, float smoothAngle)
        {
            var rings = new List<Ring>();
            float length = 0f;
            int count = profile.Count;
            for (int k = 0; k < count; k++)
            {
                if (k > 0) length += Vector2.Distance(profile[k], profile[k - 1]);
                Vector2 tin = k > 0 ? profile[k] - profile[k - 1] : Vector2.zero;
                Vector2 tout = k < count - 1 ? profile[k + 1] - profile[k] : Vector2.zero;
                bool hasIn = tin.sqrMagnitude > 1e-14f, hasOut = tout.sqrMagnitude > 1e-14f;
                if (hasIn) tin.Normalize();
                if (hasOut) tout.Normalize();
                if (hasIn && hasOut && Vector2.Angle(tin, tout) > smoothAngle)
                {
                    rings.Add(new Ring { Point = profile[k], Normal = Side(tin), Length = length });
                    rings.Add(new Ring { Point = profile[k], Normal = Side(tout), Length = length, StartsStrip = true });
                    continue;
                }
                Vector2 t = hasIn && hasOut ? tin + tout : (hasIn ? tin : tout);
                if (t.sqrMagnitude < 1e-14f) t = hasIn ? tin : (hasOut ? tout : Vector2.up);
                rings.Add(new Ring { Point = profile[k], Normal = Side(t.normalized), Length = length });
            }
            return rings;
        }

        /// <summary>沿著輪廓線走的右手邊（(dy, −dr)）：往上走 → 朝外；往內走 → 朝上；往下走 → 朝內。</summary>
        static Vector2 Side(Vector2 tangent)
        {
            return new Vector2(tangent.y, -tangent.x).normalized;
        }
    }
}
