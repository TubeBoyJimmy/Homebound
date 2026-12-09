using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 義式這一半的精修外觀用的網格工具（DESIGN.md §5 M5 第五批）：零件依「材質＋名稱」收集，最後每一組合併成一個網格、一個 Renderer
    /// （同一種材質的零件合成一個；要單獨認得出來的零件，例如握把，給它一個名稱就自成一個）。
    /// <list type="bullet">
    /// <item>尺寸都用公尺。零件寫在「目前的座標框」裡（<see cref="Push"/>：原點＋旋轉，沒有縮放），所以一個沖煮頭可以在自己的座標裡畫好再擺到位置上。</item>
    /// <item>每個三角形都照指定的法線決定正反面（Unity 以順時針為正面），不用記每種形狀的頂點順序；面積是 0 的三角形不畫。</item>
    /// <item>UV 以公尺計（材質的 tiling 設成「每公尺幾張」），同一種材質的零件拼在一起時髮絲紋、木紋的比例一樣。</item>
    /// <item>建出來的網格登記到吧台（<see cref="BarStation.OwnAsset"/>），吧台刪掉時一起釋放。</item>
    /// </list>
    /// </summary>
    internal sealed class RefinedEspressoMesh
    {
        /// <summary>方塊的六個面（可以只畫其中幾面：藏在別的零件裡的面不畫）。</summary>
        [System.Flags]
        public enum Faces
        {
            None = 0,
            PosX = 1,
            NegX = 2,
            PosY = 4,
            NegY = 8,
            PosZ = 16,
            NegZ = 32,
            All = 63,
        }

        /// <summary>框的哪幾面要畫（擠出方向的起點那一面、終點那一面、外圈的側面、內圈的側面）。</summary>
        [System.Flags]
        public enum FrameFaces
        {
            None = 0,
            Start = 1,
            End = 2,
            Outer = 4,
            Inner = 8,
            All = 15,
        }

        /// <summary>烘好的一塊：一個網格、一個材質、Renderer 物件的名稱、要不要投射陰影。</summary>
        public readonly struct Part
        {
            public readonly string Name;
            public readonly Mesh Mesh;
            public readonly Material Material;
            public readonly bool CastShadows;

            public Part(string name, Mesh mesh, Material material, bool castShadows)
            {
                Name = name;
                Mesh = mesh;
                Material = material;
                CastShadows = castShadows;
            }
        }

        sealed class Batch
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<Vector2> Uv = new List<Vector2>();
            public readonly List<int> Triangles = new List<int>();
            public Material Material;
            public string Name;
        }

        static readonly Vector3[] BoxNormals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };

        readonly BarStation _station;
        readonly Dictionary<(Material material, string name), Batch> _batches = new Dictionary<(Material, string), Batch>();
        readonly List<Batch> _order = new List<Batch>();
        readonly HashSet<Material> _noShadows = new HashSet<Material>();
        readonly Stack<(Vector3 origin, Quaternion rotation)> _frames = new Stack<(Vector3, Quaternion)>();
        Vector3 _origin = Vector3.zero;
        Quaternion _rotation = Quaternion.identity;
        Batch _b;

        public RefinedEspressoMesh(BarStation station)
        {
            _station = station;
        }

        /// <summary>到目前為止收集了幾個三角形。</summary>
        public int TriangleCount
        {
            get
            {
                int count = 0;
                foreach (Batch batch in _order) count += batch.Triangles.Count / 3;
                return count;
            }
        }

        /// <summary>這個材質的零件不投射陰影（半透明的豆倉、細細的水柱）。</summary>
        public void NoShadows(Material material)
        {
            _noShadows.Add(material);
        }

        /// <summary>之後的零件用這個材質。name 有值時另外成一個 Renderer（物件名稱就是 name，例如握把）；沒有就和同材質的合併成一個。</summary>
        public void Use(Material material, string name = null)
        {
            var key = (material, name ?? string.Empty);
            if (!_batches.TryGetValue(key, out Batch batch))
            {
                batch = new Batch { Material = material, Name = name };
                _batches.Add(key, batch);
                _order.Add(batch);
            }
            _b = batch;
        }

        // ---- 座標框 ----

        /// <summary>進入一個新的座標框：原點和旋轉都寫在目前的座標框裡。用完要 <see cref="Pop"/>。</summary>
        public void Push(Vector3 origin, Quaternion rotation)
        {
            _frames.Push((_origin, _rotation));
            _origin += _rotation * origin;
            _rotation *= rotation;
        }

        public void Push(Vector3 origin)
        {
            Push(origin, Quaternion.identity);
        }

        public void Pop()
        {
            (_origin, _rotation) = _frames.Pop();
        }

        Vector3 P(Vector3 local) => _origin + _rotation * local;

        Vector3 N(Vector3 local)
        {
            Vector3 n = _rotation * local;
            return n.sqrMagnitude > 1e-12f ? n.normalized : n;
        }

        // ---- 最底層：頂點、三角形 ----

        int Vertex(Vector3 position, Vector3 normal, Vector2 uv)
        {
            _b.Vertices.Add(position);
            _b.Normals.Add(normal);
            _b.Uv.Add(uv);
            return _b.Vertices.Count - 1;
        }

        /// <summary>三角形 a、b、c（頂點索引），正面朝 facing（世界方向）。</summary>
        void Tri(int a, int b, int c, Vector3 facing)
        {
            List<Vector3> v = _b.Vertices;
            Vector3 cross = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
            if (cross.sqrMagnitude < 1e-22f) return;
            _b.Triangles.Add(a);
            if (Vector3.Dot(cross, facing) >= 0f)
            {
                _b.Triangles.Add(b);
                _b.Triangles.Add(c);
            }
            else
            {
                _b.Triangles.Add(c);
                _b.Triangles.Add(b);
            }
        }

        // ---- 平面：四邊形、方塊、圓片 ----

        /// <summary>平的四邊形：四個角依序繞一圈（目前座標框裡的點），正面朝 normal。</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            Vector3 n = N(normal);
            Vector3 pa = P(a), pb = P(b), pc = P(c), pd = P(d);
            Vector3 u = pb - pa;
            u = u.sqrMagnitude > 1e-12f ? u.normalized : Vector3.Cross(n, Vector3.up).normalized;
            Vector3 w = Vector3.Cross(n, u);
            int ia = Vertex(pa, n, new Vector2(Vector3.Dot(pa, u), Vector3.Dot(pa, w)));
            int ib = Vertex(pb, n, new Vector2(Vector3.Dot(pb, u), Vector3.Dot(pb, w)));
            int ic = Vertex(pc, n, new Vector2(Vector3.Dot(pc, u), Vector3.Dot(pc, w)));
            int id = Vertex(pd, n, new Vector2(Vector3.Dot(pd, u), Vector3.Dot(pd, w)));
            Tri(ia, ib, ic, n);
            Tri(ia, ic, id, n);
        }

        /// <summary>平的四邊形，UV 自己給（貼圖集的格子用：例如格柵、打孔板的一格）。</summary>
        public void QuadUv(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Vector2 uva, Vector2 uvb, Vector2 uvc, Vector2 uvd)
        {
            Vector3 n = N(normal);
            int ia = Vertex(P(a), n, uva);
            int ib = Vertex(P(b), n, uvb);
            int ic = Vertex(P(c), n, uvc);
            int id = Vertex(P(d), n, uvd);
            Tri(ia, ib, ic, n);
            Tri(ia, ic, id, n);
        }

        /// <summary>
        /// 鋪成一格一格的長方形（格柵、打孔板）：從 origin 沿 uAxis 長 sizeU、沿 vAxis 長 sizeV，正面朝 normal；
        /// 每一格大約 tile 公尺見方（剛好整除），每一格都貼滿貼圖集裡的同一個格子 cell（UV 的範圍：x、y 是左下角，z、w 是寬、高）。
        /// 這樣孔的大小不會跟著板子的大小變，也不用把孔一個一個挖出來。
        /// </summary>
        public void Tiled(Vector3 origin, Vector3 uAxis, Vector3 vAxis, Vector3 normal, float sizeU, float sizeV, float tile, Vector4 cell)
        {
            int nu = Mathf.Max(1, Mathf.RoundToInt(sizeU / tile)), nv = Mathf.Max(1, Mathf.RoundToInt(sizeV / tile));
            Vector3 du = uAxis.normalized * (sizeU / nu), dv = vAxis.normalized * (sizeV / nv);
            var uv00 = new Vector2(cell.x, cell.y);
            var uv10 = new Vector2(cell.x + cell.z, cell.y);
            var uv11 = new Vector2(cell.x + cell.z, cell.y + cell.w);
            var uv01 = new Vector2(cell.x, cell.y + cell.w);
            for (int i = 0; i < nu; i++)
            {
                for (int j = 0; j < nv; j++)
                {
                    Vector3 p = origin + du * i + dv * j;
                    QuadUv(p, p + du, p + du + dv, p + dv, normal, uv00, uv10, uv11, uv01);
                }
            }
        }

        public void Box(Vector3 center, Vector3 size, Faces faces = Faces.All)
        {
            Box(center, size, Quaternion.identity, faces);
        }

        /// <summary>方塊：中心、大小、旋轉（都在目前的座標框裡）。faces 是要畫的面（以方塊自己的軸算）。</summary>
        public void Box(Vector3 center, Vector3 size, Quaternion rotation, Faces faces = Faces.All)
        {
            Vector3 h = size * 0.5f;
            for (int f = 0; f < 6; f++)
            {
                if ((faces & (Faces)(1 << f)) == 0) continue;
                Vector3 n = BoxNormals[f];
                Vector3 axisA = Mathf.Abs(n.x) > 0.5f ? Vector3.up : Vector3.right;
                Vector3 axisB = Mathf.Abs(n.z) > 0.5f ? Vector3.up : Vector3.forward;
                Vector3 fc = Vector3.Scale(n, h);
                Vector3 a = Vector3.Scale(axisA, h), b = Vector3.Scale(axisB, h);
                Quad(center + rotation * (fc - a - b), center + rotation * (fc + a - b), center + rotation * (fc + a + b), center + rotation * (fc - a + b), rotation * n);
            }
        }

        /// <summary>圓片：中心、正面的方向、半徑。</summary>
        public void Disc(Vector3 center, Vector3 normal, float radius, int segments = 24)
        {
            Push(center, Quaternion.FromToRotation(Vector3.up, normal));
            Lathe(new[] { new Vector2(radius, 0f), new Vector2(0f, 0f) }, segments);
            Pop();
        }

        // ---- 旋轉體 ----

        /// <summary>
        /// 旋轉體：輪廓線（半徑, 高度）繞目前座標框的 Y 軸轉一圈。輪廓線照「外側在前進方向的右手邊」的方向走
        /// （半徑往右、高度往上畫的時候）：外壁由下往上、杯口往內、內壁由上往下、杯底往中心。
        /// 轉角小於 hardAngle 度的地方是平滑的（圓角），大於的是分明的稜線。
        /// </summary>
        public void Lathe(IList<Vector2> profile, int segments, float hardAngle = 35f)
        {
            int count = profile.Count;
            if (count < 2 || _b == null) return;
            var normals = new Vector2[count - 1];
            var valid = new bool[count - 1];
            for (int s = 0; s < count - 1; s++)
            {
                Vector2 d = profile[s + 1] - profile[s];
                valid[s] = d.sqrMagnitude > 1e-14f;
                normals[s] = valid[s] ? new Vector2(d.y, -d.x).normalized : Vector2.zero;
            }
            float cosHard = Mathf.Cos(hardAngle * Mathf.Deg2Rad);
            float along = 0f;
            for (int s = 0; s < count - 1; s++)
            {
                if (!valid[s]) continue;
                Vector2 n = normals[s];
                Vector2 nStart = n, nEnd = n;
                int previous = s - 1;
                while (previous >= 0 && !valid[previous]) previous--;
                int next = s + 1;
                while (next < count - 1 && !valid[next]) next++;
                if (previous >= 0 && Vector2.Dot(normals[previous], n) > cosHard) nStart = (normals[previous] + n).normalized;
                if (next < count - 1 && Vector2.Dot(normals[next], n) > cosHard) nEnd = (normals[next] + n).normalized;
                Vector2 p0 = profile[s], p1 = profile[s + 1];
                float length = (p1 - p0).magnitude;
                int start = _b.Vertices.Count;
                for (int i = 0; i <= segments; i++)
                {
                    float t = (float)i / segments * Mathf.PI * 2f;
                    float c = Mathf.Cos(t), sn = Mathf.Sin(t);
                    Vertex(P(new Vector3(p0.x * c, p0.y, p0.x * sn)), N(new Vector3(nStart.x * c, nStart.y, nStart.x * sn)), new Vector2(t * p0.x, along));
                    Vertex(P(new Vector3(p1.x * c, p1.y, p1.x * sn)), N(new Vector3(nEnd.x * c, nEnd.y, nEnd.x * sn)), new Vector2(t * p1.x, along + length));
                }
                for (int i = 0; i < segments; i++)
                {
                    // a = (p0, i)、d = (p1, i)、b = (p0, i+1)、c = (p1, i+1)
                    int a = start + i * 2, d = a + 1, b = a + 2, c = a + 3;
                    float t = (i + 0.5f) / segments * Mathf.PI * 2f;
                    Vector3 facing = N(new Vector3(n.x * Mathf.Cos(t), n.y, n.x * Mathf.Sin(t)));
                    Tri(a, d, b, facing);
                    Tri(d, c, b, facing);
                }
                along += length;
            }
        }

        /// <summary>
        /// 只轉一段角度的旋轉體（彎的板子，例如貼著沖煮頭蓋子的撥桿翼片）：封閉的斷面 section（半徑, 高度）從 fromDegrees 轉到 toDegrees
        /// （0 度是 +X，往 +Z 是正的），兩端各補一個斷面。
        /// </summary>
        public void LatheArc(IList<Vector2> section, int segments, float fromDegrees, float toDegrees)
        {
            if (section.Count < 3 || _b == null) return;
            var closed = new List<Vector2>(section) { section[0] };
            float a0 = fromDegrees * Mathf.Deg2Rad, a1 = toDegrees * Mathf.Deg2Rad;
            // 外表面：每一段斷面的邊掃過去（斷面要照「外側在前進方向的右手邊」繞，和 Lathe 一樣）
            for (int s = 0; s < closed.Count - 1; s++)
            {
                Vector2 p0 = closed[s], p1 = closed[s + 1];
                Vector2 d = p1 - p0;
                if (d.sqrMagnitude < 1e-14f) continue;
                Vector2 n = new Vector2(d.y, -d.x).normalized;
                for (int i = 0; i < segments; i++)
                {
                    float t0 = Mathf.Lerp(a0, a1, (float)i / segments), t1 = Mathf.Lerp(a0, a1, (float)(i + 1) / segments);
                    Vector3 A = new Vector3(p0.x * Mathf.Cos(t0), p0.y, p0.x * Mathf.Sin(t0)), B = new Vector3(p0.x * Mathf.Cos(t1), p0.y, p0.x * Mathf.Sin(t1));
                    Vector3 C = new Vector3(p1.x * Mathf.Cos(t1), p1.y, p1.x * Mathf.Sin(t1)), D = new Vector3(p1.x * Mathf.Cos(t0), p1.y, p1.x * Mathf.Sin(t0));
                    float tm = (t0 + t1) / 2f;
                    Quad(A, B, C, D, new Vector3(n.x * Mathf.Cos(tm), n.y, n.x * Mathf.Sin(tm)));
                }
            }
            // 兩端的斷面
            foreach ((float a, float sign) in new[] { (a0, -1f), (a1, 1f) })
            {
                Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 tangent = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * (a1 > a0 ? sign : -sign);
                Push(Vector3.zero, Quaternion.identity);
                Face(section, radial, Vector3.up, tangent, 0f, tangent);
                Pop();
            }
        }

        /// <summary>球（旋轉體的半圓）。</summary>
        public void Sphere(Vector3 center, float radius, int segments = 16, int rings = 10)
        {
            var profile = new Vector2[rings + 1];
            for (int i = 0; i <= rings; i++)
            {
                float a = Mathf.PI * i / rings;
                profile[i] = new Vector2(Mathf.Sin(a) * radius, -Mathf.Cos(a) * radius);
            }
            Push(center);
            Lathe(profile, segments, 89f);
            Pop();
        }

        // ---- 管子 ----

        /// <summary>
        /// 管子：圓形的斷面沿著一條折線（目前座標框裡的點）掃過去，斷面的方向用平行移動（不會扭）。
        /// endRadius ≥ 0 時半徑從頭到尾線性變到 endRadius（例如越流越細的水柱）。closed = true 是一圈接回起點的環（欄杆）。
        /// </summary>
        public void Tube(IList<Vector3> path, float radius, int sides = 10, bool capStart = true, bool capEnd = true, bool closed = false, float endRadius = -1f)
        {
            int count = path.Count;
            if (count < 2 || _b == null) return;
            var points = new Vector3[count];
            for (int i = 0; i < count; i++) points[i] = P(path[i]);
            var tangents = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                Vector3 previous = closed ? points[(i - 1 + count) % count] : points[Mathf.Max(0, i - 1)];
                Vector3 next = closed ? points[(i + 1) % count] : points[Mathf.Min(count - 1, i + 1)];
                tangents[i] = (next - previous).normalized;
            }
            Vector3 reference = Mathf.Abs(tangents[0].y) < 0.9f ? Vector3.up : Vector3.right;
            Vector3 normal = Vector3.Cross(tangents[0], reference).normalized;
            int rings = closed ? count + 1 : count;
            int start = _b.Vertices.Count;
            float along = 0f;
            for (int r = 0; r < rings; r++)
            {
                int i = r % count;
                if (r > 0)
                {
                    // 平行移動：上一圈的法線投影到這一點切線的垂直面上
                    Vector3 projected = normal - tangents[i] * Vector3.Dot(normal, tangents[i]);
                    if (projected.sqrMagnitude > 1e-12f) normal = projected.normalized;
                    along += (points[i] - points[(r - 1) % count]).magnitude;
                }
                Vector3 binormal = Vector3.Cross(tangents[i], normal);
                float rr = endRadius < 0f ? radius : Mathf.Lerp(radius, endRadius, rings > 1 ? (float)r / (rings - 1) : 0f);
                for (int j = 0; j <= sides; j++)
                {
                    float a = (float)j / sides * Mathf.PI * 2f;
                    Vector3 o = normal * Mathf.Cos(a) + binormal * Mathf.Sin(a);
                    Vertex(points[i] + o * rr, o, new Vector2(a * rr, along));
                }
            }
            int stride = sides + 1;
            for (int r = 0; r < rings - 1; r++)
            {
                for (int j = 0; j < sides; j++)
                {
                    int a = start + r * stride + j, b = a + 1, d = a + stride, c = d + 1;
                    Vector3 facing = _b.Normals[a] + _b.Normals[c];
                    Tri(a, b, d, facing);
                    Tri(b, c, d, facing);
                }
            }
            if (closed) return;
            if (capStart) TubeCap(start, sides, points[0], -tangents[0]);
            if (capEnd) TubeCap(start + (rings - 1) * stride, sides, points[count - 1], tangents[count - 1]);
        }

        void TubeCap(int ringStart, int sides, Vector3 center, Vector3 normal)
        {
            int c = Vertex(center, normal, Vector2.zero);
            int first = _b.Vertices.Count;
            for (int j = 0; j <= sides; j++)
            {
                Vector3 p = _b.Vertices[ringStart + j];
                Vertex(p, normal, new Vector2(Vector3.Dot(p - center, Vector3.right), Vector3.Dot(p - center, Vector3.forward)));
            }
            for (int j = 0; j < sides; j++) Tri(c, first + j, first + j + 1, normal);
        }

        /// <summary>折線的每個轉角換成圓弧（用二次貝茲曲線近似，steps 段），給管子用。radius 是轉角的圓角半徑。</summary>
        public static List<Vector3> Rounded(IList<Vector3> corners, float radius, int steps = 6)
        {
            var result = new List<Vector3> { corners[0] };
            for (int i = 1; i < corners.Count - 1; i++) AddCorner(result, corners[i - 1], corners[i], corners[i + 1], radius, steps);
            result.Add(corners[corners.Count - 1]);
            return result;
        }

        /// <summary>一圈封閉的折線（最後一點接回第一點），每個轉角都換成圓弧。</summary>
        public static List<Vector3> RoundedLoop(IList<Vector3> corners, float radius, int steps = 6)
        {
            var result = new List<Vector3>();
            int n = corners.Count;
            for (int i = 0; i < n; i++) AddCorner(result, corners[(i - 1 + n) % n], corners[i], corners[(i + 1) % n], radius, steps);
            return result;
        }

        static void AddCorner(List<Vector3> result, Vector3 previous, Vector3 corner, Vector3 next, float radius, int steps)
        {
            Vector3 a = previous - corner, b = next - corner;
            float la = a.magnitude, lb = b.magnitude;
            if (la < 1e-6f || lb < 1e-6f)
            {
                result.Add(corner);
                return;
            }
            a /= la;
            b /= lb;
            float angle = Vector3.Angle(a, b) * Mathf.Deg2Rad;
            if (angle > Mathf.PI - 1e-3f || angle < 1e-3f)
            {
                result.Add(corner);
                return;
            }
            // 切點離轉角多遠（不超過兩邊長度的一半）
            float t = Mathf.Min(radius / Mathf.Tan(angle / 2f), la * 0.5f, lb * 0.5f);
            Vector3 s = corner + a * t, e = corner + b * t;
            for (int k = 0; k <= steps; k++)
            {
                float u = (float)k / steps;
                result.Add((1f - u) * (1f - u) * s + 2f * (1f - u) * u * corner + u * u * e);
            }
        }

        // ---- 擠出的多邊形 ----

        /// <summary>
        /// 柱體：平面上的多邊形 outline（u, v 座標，順時針、逆時針都可以）沿 w 從 w0 擠到 w1。三個軸是目前座標框裡互相垂直的方向。
        /// 兩端的面用耳切法切成三角形（凹的多邊形也可以）。walls = false 時只畫兩端的面（凹進框裡的側板）。
        /// </summary>
        public void Prism(IList<Vector2> outline, Vector3 uAxis, Vector3 vAxis, Vector3 wAxis, float w0, float w1,
            bool capStart = true, bool capEnd = true, bool walls = true, float hardAngle = 35f)
        {
            if (outline.Count < 3 || _b == null) return;
            bool ccw = SignedArea(outline) > 0f;
            if (walls) Wall(outline, true, ccw, uAxis, vAxis, wAxis, w0, w1, hardAngle, true, null);
            if (capStart) Cap(outline, uAxis, vAxis, wAxis, w0, -wAxis);
            if (capEnd) Cap(outline, uAxis, vAxis, wAxis, w1, wAxis);
        }

        /// <summary>
        /// 一片彎的板子：一條開放的折線（u, v）沿 w 從 w0 擠到 w1，正面朝 outside 那一側（u, v 平面上的方向，例如機身背板朝 +Z）。
        /// </summary>
        public void Sheet(IList<Vector2> polyline, Vector3 uAxis, Vector3 vAxis, Vector3 wAxis, float w0, float w1, Vector2 outside, float hardAngle = 35f)
        {
            if (polyline.Count < 2 || _b == null) return;
            Wall(polyline, false, true, uAxis, vAxis, wAxis, w0, w1, hardAngle, true, outside);
        }

        /// <summary>
        /// 一片彎的板子（繞一圈的外殼用）：開放的折線（u, v）沿 w 從 w0 擠到 w1，正面一律在「前進方向的左手邊」
        /// （u 往右、v 往上看的時候）。沿著外殼的外面逆時針走（例如機身從正面的頂、經過頂面、背面、底面）時正面都朝外。
        /// </summary>
        public void SheetLeft(IList<Vector2> polyline, Vector3 uAxis, Vector3 vAxis, Vector3 wAxis, float w0, float w1, float hardAngle = 35f)
        {
            if (polyline.Count < 2 || _b == null) return;
            Wall(polyline, false, false, uAxis, vAxis, wAxis, w0, w1, hardAngle, true, null);
        }

        /// <summary>
        /// 框：外圈 outer 和內圈 inner（點數一樣、一一對應）之間的實心框，沿 w 從 w0 擠到 w1。
        /// 內圈的側面朝向洞的中間（從洞看進去看得到框的厚度）。
        /// </summary>
        public void Frame(IList<Vector2> outer, IList<Vector2> inner, Vector3 uAxis, Vector3 vAxis, Vector3 wAxis, float w0, float w1,
            FrameFaces faces = FrameFaces.All, float hardAngle = 35f)
        {
            int n = outer.Count;
            if (n < 3 || inner.Count != n || _b == null) return;
            if ((faces & FrameFaces.Outer) != 0) Wall(outer, true, SignedArea(outer) > 0f, uAxis, vAxis, wAxis, w0, w1, hardAngle, true, null);
            if ((faces & FrameFaces.Inner) != 0) Wall(inner, true, SignedArea(inner) > 0f, uAxis, vAxis, wAxis, w0, w1, hardAngle, false, null);
            for (int side = 0; side < 2; side++)
            {
                if ((faces & (side == 0 ? FrameFaces.Start : FrameFaces.End)) == 0) continue;
                float w = side == 0 ? w0 : w1;
                Vector3 facing = side == 0 ? -wAxis : wAxis;
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    Quad(Point(outer[i], uAxis, vAxis, wAxis, w), Point(outer[j], uAxis, vAxis, wAxis, w),
                        Point(inner[j], uAxis, vAxis, wAxis, w), Point(inner[i], uAxis, vAxis, wAxis, w), facing);
                }
            }
        }

        static Vector3 Point(Vector2 p, Vector3 uAxis, Vector3 vAxis, Vector3 wAxis, float w) => uAxis * p.x + vAxis * p.y + wAxis * w;

        /// <summary>封閉多邊形的側面（沿 w 從 w0 到 w1）：outward = true 朝多邊形的外面（外輪廓），false 朝裡面（洞的內緣）。</summary>
        public void Walls(IList<Vector2> loop, Vector3 uAxis, Vector3 vAxis, Vector3 wAxis, float w0, float w1, bool outward, float hardAngle = 35f)
        {
            if (loop.Count < 3 || _b == null) return;
            Wall(loop, true, SignedArea(loop) > 0f, uAxis, vAxis, wAxis, w0, w1, hardAngle, outward, null);
        }

        /// <summary>平面上的一塊多邊形（可以是凹的），在 w 的位置，正面朝 facing（目前座標框裡的方向）。</summary>
        public void Face(IList<Vector2> polygon, Vector3 uAxis, Vector3 vAxis, Vector3 wAxis, float w, Vector3 facing)
        {
            if (polygon.Count < 3 || _b == null) return;
            Cap(polygon, uAxis, vAxis, wAxis, w, facing);
        }

        /// <summary>
        /// 中間有一個洞的平面（側框：外輪廓 outer、洞 inner）：用水平線 v = cut 把它切成上、下兩塊沒有洞的多邊形再各自切三角形。
        /// cut 要同時穿過外輪廓和洞（兩條輪廓都剛好被切到兩次）。
        /// </summary>
        public void RingFace(IList<Vector2> outer, IList<Vector2> inner, float cut, Vector3 uAxis, Vector3 vAxis, Vector3 wAxis, float w, Vector3 facing)
        {
            if (!SplitAt(outer, cut, out List<Vector2> outerAbove, out List<Vector2> outerBelow)) return;
            if (!SplitAt(inner, cut, out List<Vector2> innerAbove, out List<Vector2> innerBelow)) return;
            // 上半塊：外輪廓的上半（由小 u 到大 u）接洞的上半（由大 u 回到小 u）；下半塊一樣
            Face(Join(outerAbove, innerAbove), uAxis, vAxis, wAxis, w, facing);
            Face(Join(outerBelow, innerBelow), uAxis, vAxis, wAxis, w, facing);
        }

        static List<Vector2> Join(List<Vector2> outerPart, List<Vector2> innerPart)
        {
            var polygon = new List<Vector2>(outerPart);
            for (int i = innerPart.Count - 1; i >= 0; i--) polygon.Add(innerPart[i]);
            return polygon;
        }

        /// <summary>把一圈輪廓在 v = cut 的地方切開：above、below 都是從 u 小的切點走到 u 大的切點（含切點）。</summary>
        static bool SplitAt(IList<Vector2> loop, float cut, out List<Vector2> above, out List<Vector2> below)
        {
            above = new List<Vector2>();
            below = new List<Vector2>();
            int n = loop.Count;
            var crossings = new List<(int index, Vector2 point)>();
            for (int i = 0; i < n; i++)
            {
                Vector2 a = loop[i], b = loop[(i + 1) % n];
                if ((a.y - cut) * (b.y - cut) < 0f || (Mathf.Approximately(a.y, cut) && !Mathf.Approximately(b.y, cut)))
                {
                    float t = Mathf.Approximately(a.y, b.y) ? 0f : (cut - a.y) / (b.y - a.y);
                    crossings.Add((i, Vector2.Lerp(a, b, t)));
                }
            }
            if (crossings.Count != 2) return false;
            (int i0, Vector2 p0) = crossings[0];
            (int i1, Vector2 p1) = crossings[1];
            // 第一段：p0 → 經過 i0+1 … i1 → p1；第二段：p1 → i1+1 … i0 → p0
            var first = new List<Vector2> { p0 };
            for (int k = i0 + 1; k <= i1; k++) first.Add(loop[k]);
            first.Add(p1);
            var second = new List<Vector2> { p1 };
            for (int k = i1 + 1; k <= i0 + n; k++) second.Add(loop[k % n]);
            second.Add(p0);
            float firstMeanV = 0f;
            foreach (Vector2 p in first) firstMeanV += p.y;
            firstMeanV /= first.Count;
            List<Vector2> up = firstMeanV > cut ? first : second, down = firstMeanV > cut ? second : first;
            // 都改成從 u 小的切點走到 u 大的切點
            if (up[0].x > up[up.Count - 1].x) up.Reverse();
            if (down[0].x > down[down.Count - 1].x) down.Reverse();
            above = up;
            below = down;
            return true;
        }

        /// <summary>側面：折線（或封閉的多邊形）每一段一個四邊形；轉角小的地方法線平滑（圓角），大的地方分明。</summary>
        void Wall(IList<Vector2> loop, bool closedLoop, bool ccw, Vector3 uAxis, Vector3 vAxis, Vector3 wAxis, float w0, float w1,
            float hardAngle, bool outward, Vector2? outsideHint)
        {
            int n = loop.Count;
            int edges = closedLoop ? n : n - 1;
            var edgeNormals = new Vector2[edges];
            for (int e = 0; e < edges; e++)
            {
                Vector2 d = loop[(e + 1) % n] - loop[e];
                // 逆時針的多邊形：前進方向往右轉 90 度是外側
                Vector2 o = ccw ? new Vector2(d.y, -d.x) : new Vector2(-d.y, d.x);
                if (!outward) o = -o;
                if (outsideHint.HasValue && Vector2.Dot(o, outsideHint.Value) < 0f) o = -o;
                edgeNormals[e] = o.sqrMagnitude > 1e-14f ? o.normalized : Vector2.zero;
            }
            float cosHard = Mathf.Cos(hardAngle * Mathf.Deg2Rad);
            float along = 0f;
            for (int e = 0; e < edges; e++)
            {
                Vector2 en = edgeNormals[e];
                if (en == Vector2.zero) continue;
                int previous = closedLoop ? (e - 1 + edges) % edges : e - 1;
                int next = closedLoop ? (e + 1) % edges : e + 1;
                Vector2 nA = en, nB = en;
                if (previous >= 0 && edgeNormals[previous] != Vector2.zero && Vector2.Dot(edgeNormals[previous], en) > cosHard)
                    nA = (edgeNormals[previous] + en).normalized;
                if (next < edges && edgeNormals[next] != Vector2.zero && Vector2.Dot(edgeNormals[next], en) > cosHard)
                    nB = (edgeNormals[next] + en).normalized;
                Vector2 a = loop[e], b = loop[(e + 1) % n];
                float length = (b - a).magnitude;
                Vector3 normalA = N(uAxis * nA.x + vAxis * nA.y);
                Vector3 normalB = N(uAxis * nB.x + vAxis * nB.y);
                int i0 = Vertex(P(Point(a, uAxis, vAxis, wAxis, w0)), normalA, new Vector2(along, w0));
                int i1 = Vertex(P(Point(a, uAxis, vAxis, wAxis, w1)), normalA, new Vector2(along, w1));
                int i2 = Vertex(P(Point(b, uAxis, vAxis, wAxis, w1)), normalB, new Vector2(along + length, w1));
                int i3 = Vertex(P(Point(b, uAxis, vAxis, wAxis, w0)), normalB, new Vector2(along + length, w0));
                Vector3 facing = N(uAxis * en.x + vAxis * en.y);
                Tri(i0, i1, i2, facing);
                Tri(i0, i2, i3, facing);
                along += length;
            }
        }

        void Cap(IList<Vector2> outline, Vector3 uAxis, Vector3 vAxis, Vector3 wAxis, float w, Vector3 facingLocal)
        {
            List<int> triangles = Triangulate(outline);
            Vector3 facing = N(facingLocal);
            int start = _b.Vertices.Count;
            for (int i = 0; i < outline.Count; i++)
            {
                Vector3 p = P(Point(outline[i], uAxis, vAxis, wAxis, w));
                Vertex(p, facing, outline[i]);
            }
            for (int t = 0; t < triangles.Count; t += 3) Tri(start + triangles[t], start + triangles[t + 1], start + triangles[t + 2], facing);
        }

        static float SignedArea(IList<Vector2> polygon)
        {
            float area = 0f;
            for (int i = 0; i < polygon.Count; i++)
            {
                Vector2 a = polygon[i], b = polygon[(i + 1) % polygon.Count];
                area += a.x * b.y - b.x * a.y;
            }
            return area * 0.5f;
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        static bool InTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            // 逆時針的三角形：點在三條邊的左邊（含邊上）
            return Cross(b - a, p - a) >= -1e-12f && Cross(c - b, p - b) >= -1e-12f && Cross(a - c, p - c) >= -1e-12f;
        }

        /// <summary>耳切法：把簡單多邊形（可以是凹的）切成三角形，回傳頂點索引。共線的點直接拿掉。</summary>
        static List<int> Triangulate(IList<Vector2> polygon)
        {
            var result = new List<int>();
            int n = polygon.Count;
            if (n < 3) return result;
            bool ccw = SignedArea(polygon) > 0f;
            var index = new List<int>(n);
            for (int i = 0; i < n; i++) index.Add(ccw ? i : n - 1 - i);
            int guard = 0;
            while (index.Count > 3 && guard++ < 4 * n * n)
            {
                bool clipped = false;
                for (int i = 0; i < index.Count && !clipped; i++)
                {
                    int ia = index[(i - 1 + index.Count) % index.Count], ib = index[i], ic = index[(i + 1) % index.Count];
                    Vector2 a = polygon[ia], b = polygon[ib], c = polygon[ic];
                    if (Cross(b - a, c - b) <= 1e-12f) continue;
                    bool inside = false;
                    foreach (int j in index)
                    {
                        if (j == ia || j == ib || j == ic) continue;
                        if (InTriangle(polygon[j], a, b, c))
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
                // 找不到耳朵：先拿掉共線的點再試；還是沒有就放棄剩下的（不是簡單多邊形）
                for (int i = 0; i < index.Count && !clipped; i++)
                {
                    Vector2 a = polygon[index[(i - 1 + index.Count) % index.Count]], b = polygon[index[i]], c = polygon[index[(i + 1) % index.Count]];
                    if (Mathf.Abs(Cross(b - a, c - b)) > 1e-12f) continue;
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

        /// <summary>圓角矩形（u, v 平面上的中心、半寬、半高、圓角半徑），逆時針。</summary>
        public static List<Vector2> RoundedRect(Vector2 center, Vector2 half, float radius, int steps = 4)
        {
            return RoundedRect(center, half, radius, radius, steps);
        }

        /// <summary>圓角矩形：v 小的那一邊（例如機身的正面）用 radiusLow，v 大的那一邊用 radiusHigh。逆時針。</summary>
        public static List<Vector2> RoundedRect(Vector2 center, Vector2 half, float radiusLow, float radiusHigh, int steps = 4)
        {
            var points = new List<Vector2>();
            (Vector2 corner, float radius, float startAngle)[] corners =
            {
                (new Vector2(center.x + half.x, center.y - half.y), radiusLow, -90f),
                (new Vector2(center.x + half.x, center.y + half.y), radiusHigh, 0f),
                (new Vector2(center.x - half.x, center.y + half.y), radiusHigh, 90f),
                (new Vector2(center.x - half.x, center.y - half.y), radiusLow, 180f),
            };
            foreach ((Vector2 corner, float radius, float startAngle) in corners)
            {
                Vector2 inward = new Vector2(corner.x > center.x ? -radius : radius, corner.y > center.y ? -radius : radius);
                Vector2 arcCenter = corner + inward;
                for (int k = 0; k <= steps; k++)
                {
                    float a = (startAngle + 90f * k / steps) * Mathf.Deg2Rad;
                    points.Add(arcCenter + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
                }
            }
            return points;
        }

        // ---- 烘焙 ----

        /// <summary>把收集到的零件建成網格（每一組一個），登記給吧台，然後清空。prefix 用在 Renderer 物件和網格的名稱。</summary>
        public List<Part> Bake(string prefix)
        {
            var parts = new List<Part>();
            foreach (Batch batch in _order)
            {
                if (batch.Triangles.Count == 0) continue;
                string objectName = batch.Name ?? $"{prefix}（{batch.Material.name}）";
                var mesh = new Mesh { name = $"{prefix}_{batch.Name ?? batch.Material.name}" };
                if (batch.Vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(batch.Vertices);
                mesh.SetNormals(batch.Normals);
                mesh.SetUVs(0, batch.Uv);
                mesh.SetTriangles(batch.Triangles, 0);
                mesh.RecalculateBounds();
                _station.OwnAsset(mesh);
                parts.Add(new Part(objectName, mesh, batch.Material, !_noShadows.Contains(batch.Material)));
            }
            _batches.Clear();
            _order.Clear();
            _b = null;
            return parts;
        }

        /// <summary>把烘好的網格放到 parent 底下（每一塊一個 MeshFilter＋MeshRenderer，沒有碰撞體）。同一份網格可以放很多次（四個杯子共用）。</summary>
        public static List<Renderer> Place(Transform parent, IList<Part> parts)
        {
            var renderers = new List<Renderer>();
            foreach (Part part in parts)
            {
                var go = new GameObject(part.Name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = part.Mesh;
                var meshRenderer = go.AddComponent<MeshRenderer>();
                meshRenderer.sharedMaterial = part.Material;
                meshRenderer.shadowCastingMode = part.CastShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                renderers.Add(meshRenderer);
            }
            return renderers;
        }
    }
}
