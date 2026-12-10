using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>一棵樹做多細：近看（走得到樹下）、中等、遠景。</summary>
    public enum TreeDetail
    {
        Far = 0,
        Mid = 1,
        Near = 2,
    }

    /// <summary>種一棵樹的要求：樹種、樹根的位置（地面）、種子；高度、樹冠半徑是 0 時用樹種的典型值。</summary>
    public struct TreeRequest
    {
        public TreeKind Kind;
        public Vector3 Position;
        public int Seed;
        public float Height;
        public float CrownRadius;
        public TreeDetail Detail;
        /// <summary>樹幹往哪裡斜（水平；零向量時隨機，例如水邊的松往水面斜）。</summary>
        public Vector3 LeanToward;
        /// <summary>季節（負數時用 <see cref="TreeSpec.AutumnProgress"/>）。</summary>
        public float Autumn;

        public TreeRequest(TreeKind kind, Vector3 position, int seed, float height = 0f, float crownRadius = 0f, TreeDetail detail = TreeDetail.Near)
        {
            Kind = kind;
            Position = position;
            Seed = seed;
            Height = height;
            CrownRadius = crownRadius;
            Detail = detail;
            LeanToward = Vector3.zero;
            Autumn = -1f;
        }
    }

    /// <summary>長出來的一棵樹的數字（碰撞體、統計、測試用）。</summary>
    public sealed class TreeResult
    {
        public TreeKind Kind;
        public Vector3 Position;
        public float Height;
        public float CrownRadius;
        /// <summary>胸高的樹幹半徑（碰撞體用）、樹幹碰撞體的高度（分岔處，最少 2.2 公尺）。</summary>
        public float TrunkRadius;
        public float ColliderHeight;
        /// <summary>分岔（或第一根側枝）的高度（世界座標）。</summary>
        public float ForkY;
        /// <summary>樹冠的橢圓球（中心、半徑）：測試「樹冠裡面是空的」用。</summary>
        public Vector3 CrownCenter;
        public Vector3 CrownRadii;
        public int BarkTriangles;
        public int LeafTriangles;
        public int Cards;
        public int Clumps;
        public int Branches;
        /// <summary>分岔以上、根部半徑 2 公分以上、長 0.6 公尺以上的枝。</summary>
        public int VisibleBranches;
        /// <summary>每張葉叢卡片的中心。</summary>
        public readonly List<Vector3> CardCenters = new List<Vector3>();
        /// <summary>每張葉叢卡片的四個角（輪廓的測試用）。</summary>
        public readonly List<Vector3> CardCorners = new List<Vector3>();
        /// <summary>被高度限制（可走範圍上方、水面上方）拿掉的卡片數。</summary>
        public int CardsSkipped;
        /// <summary>
        /// 每一個分枝的接點（測試用：子枝的根部和母枝在那一點的風的資料，算出來的位移要一樣，風吹的時候不會斷開）：
        /// 位置、母枝在那一點的 uv1、子枝根部的 uv1、樹冠整體擺動的比例（兩邊一樣）。
        /// </summary>
        public readonly List<(Vector3 at, Vector4 parent, Vector4 child, float sway)> Junctions = new List<(Vector3, Vector4, Vector4, float)>();
        /// <summary>整棵樹的相位（uv2.x）。</summary>
        public float TreePhase;

        public int Triangles => BarkTriangles + LeafTriangles;
    }

    /// <summary>
    /// 長一棵樹（共用：每個地點都用它）。照樹種（<see cref="TreeSpecies"/>）的長法，用種子決定：同一個種子長出同一棵，不同的種子每一棵都不同。
    /// <list type="number">
    /// <item>樹幹：根部張開（板根）、往上變細、稍微斜、稍微彎；落葉闊葉樹在分岔處分成幾根大枝，銀杏、松的主幹一直到樹頂、側枝沿著主幹一層一層長。</item>
    /// <item>大枝往樹冠的外形（包絡）長：每根大枝的末端落在外形裡某個高度、某個方向（三次貝茲曲線，出來時的角度和末端的角度照樹種）。</item>
    /// <item>次級枝沿著大枝的外半段長，往外、往上（或往下垂），長度是「從這一點往這個方向到外形的距離」乘上一個亂數：
    /// 有的伸出去一點、有的短一點，輪廓凹凸不平；小枝再從次級枝長出去。越往外越細。</item>
    /// <item>葉叢：一簇一簇掛在小枝和次級枝的末端（不是把整個樹冠塞滿：裡面是空的，看得到枝條和天空）；每簇幾張卡片，
    /// 卡片的底邊接在枝上、往外伸；法線和樹冠的球面法線混（看起來是柔的一團）；外側、上面的葉子亮、先轉色，裡面暗。</item>
    /// </list>
    /// 樹皮加進 bark、葉叢加進 leaves（兩個合併網格；同一個地點的很多棵樹都加進同一組）。minHeight(位置) 是那個水平位置上枝葉最低的高度
    /// （可走範圍上方 2.5 公尺、水面上方……；null 時不限制）：低於它的卡片不放、樹枝往上抬。
    /// </summary>
    public static class TreeBuilder
    {
        sealed class Branch
        {
            public int Level;
            public readonly List<Vector3> Points = new List<Vector3>();
            public readonly List<float> Radii = new List<float>();
            public float[] Arc;
            public float Length;
            public float Phase1;
            public float Phase2;
            /// <summary>這根枝的根部從母枝繼承的彎曲比例（大枝、次級枝）。</summary>
            public float W1Base;
            public float W2Base;
            /// <summary>這根枝自己那一層的彎曲比例，從根部的 0 長到末端的 Flex。</summary>
            public float Flex;
            /// <summary>要不要畫成網格（小枝只畫一部分：葉叢照樣掛在每一根小枝的末端）。</summary>
            public bool Draw = true;

            public void Finish()
            {
                Arc = new float[Points.Count];
                float s = 0f;
                for (int i = 1; i < Points.Count; i++)
                {
                    s += Vector3.Distance(Points[i - 1], Points[i]);
                    Arc[i] = s;
                }
                Length = s;
            }

            /// <summary>沿著枝 t（0–1，照長度）的位置、切線、半徑。</summary>
            public Vector3 PointAt(float t, out Vector3 tangent, out float radius)
            {
                float target = Mathf.Clamp01(t) * Length;
                int i = 1;
                while (i < Points.Count - 1 && Arc[i] < target) i++;
                float segment = Mathf.Max(1e-5f, Arc[i] - Arc[i - 1]);
                float u = Mathf.Clamp01((target - Arc[i - 1]) / segment);
                tangent = (Points[i] - Points[i - 1]).normalized;
                radius = Mathf.Lerp(Radii[i - 1], Radii[i], u);
                return Vector3.Lerp(Points[i - 1], Points[i], u);
            }

            /// <summary>t 處的風：(大枝的相位, 大枝的彎曲, 次級枝的相位, 次級枝的彎曲)。</summary>
            public Vector4 WindAt(float t)
            {
                float grow = Flex * Mathf.Pow(Mathf.Clamp01(t), 1.5f);
                switch (Level)
                {
                    case 0: return Vector4.zero;
                    case 1: return new Vector4(Phase1, grow, 0f, 0f);
                    case 2: return new Vector4(Phase1, W1Base, Phase2, grow);
                    default: return new Vector4(Phase1, W1Base, Phase2, W2Base + grow);
                }
            }
        }

        struct Anchor
        {
            public Vector3 At;
            public Vector3 Direction;
            public Vector4 Wind;
            public float Size;
        }

        sealed class Grower
        {
            public TreeSpecies S;
            public TreeRequest Q;
            public System.Random R;
            public Vector3 Base;
            public float H;
            public float Rc;
            /// <summary>
            /// 比這個樹種一般的大小小很多的樹（院子裡修剪過的小樹）：葉叢卡片、葉叢、小枝跟著縮小（不然 3 公尺的樹會長出 7 公尺寬的葉子）。
            /// 和一般大小差不到兩成時是 1（公園的樹）。
            /// </summary>
            public float LeafScale = 1f;
            public float CrownBottomY;
            public float CrownTopY;
            public float ForkY;
            public Vector3 AxisBottom;
            public Vector3 AxisTop;
            public Vector3 LeanDir;
            public float Lean;
            public readonly float[] LumpPhase = new float[3];
            public float TreePhase;
            public float Autumn;
            public System.Func<Vector3, float> MinHeight;
            public readonly List<Branch> Branches = new List<Branch>();
            public readonly List<Anchor> Anchors = new List<Anchor>();
            public Branch Trunk;
            public TreeResult Result;
            public float TrunkBreast;

            public float Range(float a, float b) => a + (float)R.NextDouble() * (b - a);
            public float Hc => (CrownTopY - CrownBottomY) / 2f;
            public Vector3 CrownCenter => Vector3.Lerp(AxisBottom, AxisTop, 0.5f);

            public Vector3 AxisAt(float h) => Vector3.Lerp(AxisBottom, AxisTop, h);

            public float Lump(float theta, float h)
            {
                float n = 0.55f * Mathf.Sin(2f * theta + LumpPhase[0] + 1.7f * h)
                          + 0.3f * Mathf.Sin(3f * theta + LumpPhase[1] - 2.3f * h)
                          + 0.15f * Mathf.Sin(5f * theta + LumpPhase[2] + 4f * h);
                return 1f + S.Lumpiness * n;
            }

            /// <summary>樹冠在相對高度 h、水平方向 theta 的半徑（公尺）。</summary>
            public float EnvelopeRadius(float h, float theta) => Rc * S.EnvelopeAt(h) * Lump(theta, h);

            public bool Inside(Vector3 p)
            {
                float h = (p.y - CrownBottomY) / Mathf.Max(0.1f, CrownTopY - CrownBottomY);
                if (h < -0.04f || h > 1f) return false;
                Vector3 axis = AxisAt(Mathf.Clamp01(h));
                float dx = p.x - axis.x, dz = p.z - axis.z;
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                return d <= EnvelopeRadius(Mathf.Clamp01(h), Mathf.Atan2(dz, dx));
            }

            /// <summary>從 p 往 dir 走，離開樹冠外形的距離（一開始在外面時，先走進去再算；一直沒進去回傳 fallback）。</summary>
            public float RayToEnvelope(Vector3 p, Vector3 dir, float fallback)
            {
                bool wasInside = false;
                float max = Rc * 3f + H;
                for (float s = 0.05f; s < max; s += 0.08f)
                {
                    bool inside = Inside(p + dir * s);
                    if (inside) wasInside = true;
                    else if (wasInside) return s;
                }
                return wasInside ? max : fallback;
            }

            /// <summary>樹冠（橢圓球）在 p 的外向法線。</summary>
            public Vector3 CrownNormal(Vector3 p)
            {
                Vector3 c = CrownCenter;
                var n = new Vector3((p.x - c.x) / (Rc * Rc), (p.y - c.y) / (Hc * Hc), (p.z - c.z) / (Rc * Rc));
                return n.sqrMagnitude < 1e-8f ? Vector3.up : n.normalized;
            }

            /// <summary>p 在樹冠外側的程度（0 中心、1 外緣；上面多一點）。</summary>
            public float Exposure(Vector3 p)
            {
                Vector3 c = CrownCenter;
                var q = new Vector3((p.x - c.x) / Rc, (p.y - c.y) / Mathf.Max(0.3f, Hc), (p.z - c.z) / Rc);
                return Mathf.Clamp01(q.magnitude * 0.92f + 0.12f * Mathf.Max(0f, q.y));
            }

            /// <summary>水平方向從樹冠的軸往 p 的方向。</summary>
            public Vector3 Outward(Vector3 p, Vector3 fallback)
            {
                float h = Mathf.Clamp01((p.y - CrownBottomY) / Mathf.Max(0.1f, CrownTopY - CrownBottomY));
                Vector3 axis = AxisAt(h);
                var d = new Vector3(p.x - axis.x, 0f, p.z - axis.z);
                return d.sqrMagnitude < 0.01f ? fallback : d.normalized;
            }

            /// <summary>這個位置枝葉最低的高度。</summary>
            public float Floor(Vector3 p) => MinHeight != null ? MinHeight(p) : float.NegativeInfinity;
        }

        // ---------------------------------------------------------------------------------------------
        // 入口

        /// <summary>長一棵樹：樹皮加進 bark、葉叢加進 leaves。</summary>
        public static TreeResult Grow(TreeRequest request, TreeMesh bark, TreeMesh leaves, System.Func<Vector3, float> minHeight = null)
        {
            TreeSpecies s = TreeSpecies.For(request.Kind);
            var g = new Grower
            {
                S = s,
                Q = request,
                R = new System.Random(request.Seed),
                Base = request.Position,
                MinHeight = minHeight,
                Autumn = request.Autumn >= 0f ? request.Autumn : TreeSpec.AutumnProgress,
            };
            g.H = request.Height > 0f ? request.Height : s.Height;
            g.Rc = request.CrownRadius > 0f ? request.CrownRadius : s.CrownRadius;
            g.LeafScale = Mathf.Clamp(Mathf.Sqrt(g.H / s.Height * (g.Rc / s.CrownRadius)) / 0.8f, 0.6f, 1f);
            g.TreePhase = g.Range(0f, 6.283f);
            for (int i = 0; i < 3; i++) g.LumpPhase[i] = g.Range(0f, 6.283f);

            // 樹幹的傾斜：指定方向（水邊的松）或隨機
            Vector3 lean = request.LeanToward;
            lean.y = 0f;
            if (lean.sqrMagnitude < 1e-6f)
            {
                float a = g.Range(0f, 6.283f);
                lean = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                g.Lean = s.Lean * g.Range(0.4f, 1.2f);
            }
            else
            {
                lean.Normalize();
                g.Lean = s.Lean * g.Range(0.9f, 1.15f);
            }
            g.LeanDir = lean;

            g.ForkY = g.Base.y + g.H * s.Fork * g.Range(0.92f, 1.08f);
            g.CrownBottomY = g.Base.y + g.H * s.CrownBase * g.Range(0.95f, 1.05f);
            g.CrownTopY = g.Base.y + g.H;
            // 樹冠的軸：下端在分岔處的樹幹上方，上端再往斜的方向多偏一點，加上一點隨機的偏（樹冠不是正對著樹幹）
            Vector3 offset = new Vector3(g.Range(-1f, 1f), 0f, g.Range(-1f, 1f)) * (g.Rc * 0.08f);
            g.AxisBottom = TrunkCenter(g, g.CrownBottomY - g.Base.y) + offset;
            g.AxisBottom.y = g.CrownBottomY;
            g.AxisTop = TrunkCenter(g, g.H) + offset * 1.5f + g.LeanDir * (g.Lean * g.H * 0.15f);
            g.AxisTop.y = g.CrownTopY;

            var result = new TreeResult
            {
                Kind = s.Kind,
                Position = request.Position,
                Height = g.H,
                CrownRadius = g.Rc,
                ForkY = g.ForkY,
                CrownCenter = g.CrownCenter,
                CrownRadii = new Vector3(g.Rc, g.Hc, g.Rc),
                TreePhase = g.TreePhase,
            };
            g.Result = result;

            GrowTrunk(g);
            if (s.Excurrent) GrowLaterals(g);
            else GrowLimbs(g);
            int limbCount = g.Branches.Count - 1;
            for (int i = 1; i <= limbCount; i++) GrowSecondaries(g, g.Branches[i]);
            if (s.Excurrent) AddLeaderClump(g);

            int barkStart = bark.TriangleCount;
            foreach (Branch b in g.Branches) BuildTube(g, bark, b);
            result.BarkTriangles = bark.TriangleCount - barkStart;
            result.Branches = g.Branches.Count;
            foreach (Branch b in g.Branches)
                if (b.Level >= 1 && b.Radii[0] >= 0.02f && b.Length >= 0.6f) result.VisibleBranches++;

            int leafStart = leaves.TriangleCount;
            BuildFoliage(g, leaves, result);
            result.LeafTriangles = leaves.TriangleCount - leafStart;
            result.Clumps = g.Anchors.Count;

            result.TrunkRadius = g.TrunkBreast;
            result.ColliderHeight = Mathf.Max(2.2f, Mathf.Min(g.ForkY - g.Base.y, 4f));
            return result;
        }

        // ---------------------------------------------------------------------------------------------
        // 樹幹

        /// <summary>樹幹在高度 y（從樹根量）的中心：往 LeanDir 斜，越高斜得越少（樹會往上長回來），再加一點彎。</summary>
        static Vector3 TrunkCenter(Grower g, float y)
        {
            float bend = g.Lean * (y - 0.6f * y * y / (2f * Mathf.Max(1f, g.H)));
            return g.Base + Vector3.up * y + g.LeanDir * bend;
        }

        static float RadiusAtHeight(Grower g, float y)
        {
            Branch t = g.Trunk;
            for (int i = 1; i < t.Points.Count; i++)
                if (t.Points[i].y - g.Base.y >= y)
                {
                    float y0 = t.Points[i - 1].y - g.Base.y, y1 = t.Points[i].y - g.Base.y;
                    return Mathf.Lerp(t.Radii[i - 1], t.Radii[i], Mathf.InverseLerp(y0, y1, y));
                }
            return t.Radii[t.Radii.Count - 1];
        }

        static void GrowTrunk(Grower g)
        {
            TreeSpecies s = g.S;
            var trunk = new Branch { Level = 0 };
            float rBreast = g.H * s.TrunkRadius * g.Range(0.9f, 1.1f);
            g.TrunkBreast = rBreast;
            float top = s.Excurrent ? g.H * 0.97f : g.ForkY - g.Base.y;
            // 高度一定遞增（分岔很低的楓：1.3 公尺就是分岔）
            var heights = new List<float> { -0.15f, 0f, 0.22f, 0.55f };
            float step = s.Excurrent ? 1.4f : 1.2f;
            for (float y = 1.3f; y < top - 0.25f; y += step) heights.Add(y);
            while (heights.Count > 2 && heights[heights.Count - 1] > top - 0.15f) heights.RemoveAt(heights.Count - 1);
            heights.Add(Mathf.Max(top, heights[heights.Count - 1] + 0.2f));
            top = heights[heights.Count - 1];
            // 分岔的那一圈往上多一點點、收成一個尖（大枝會把它蓋住；從下往上看不會看到洞）
            if (!s.Excurrent) heights.Add(top + rBreast * 0.6f);
            Vector3 wobble = new Vector3(g.Range(-1f, 1f), 0f, g.Range(-1f, 1f)) * 0.035f;
            for (int i = 0; i < heights.Count; i++)
            {
                float y = heights[i];
                Vector3 p = TrunkCenter(g, Mathf.Max(0f, y));
                if (y < 0f) p.y = g.Base.y + y;
                p += wobble * Mathf.Sin(Mathf.Clamp01(y / Mathf.Max(1f, top)) * Mathf.PI) * top;
                float radius;
                if (y <= 1.3f)
                {
                    // 根部張開：地面 1.45 倍，往上很快收
                    radius = rBreast * (1f + 0.45f * Mathf.Exp(-Mathf.Max(0f, y) / 0.35f));
                }
                else if (s.Excurrent)
                {
                    radius = Mathf.Lerp(rBreast, 0.015f, Mathf.Pow(Mathf.InverseLerp(1.3f, top, y), 0.9f));
                }
                else
                {
                    radius = Mathf.Lerp(rBreast, rBreast * 0.84f, Mathf.InverseLerp(1.3f, top, y));
                }
                if (!s.Excurrent && i == heights.Count - 1) radius = rBreast * 0.25f;
                trunk.Points.Add(p);
                trunk.Radii.Add(radius);
            }
            trunk.Finish();
            g.Trunk = trunk;
            g.Branches.Add(trunk);
        }

        // ---------------------------------------------------------------------------------------------
        // 大枝（落葉闊葉樹：分岔處分成幾根）

        static void GrowLimbs(Grower g)
        {
            TreeSpecies s = g.S;
            int n = s.Limbs;
            double roll = g.R.NextDouble();
            if (roll < 0.35) n++;
            else if (roll > 0.85) n--;
            n = Mathf.Max(2, n);
            float a0 = g.Range(0f, 6.283f);
            float rFork = RadiusAtHeight(g, g.ForkY - g.Base.y);
            for (int i = 0; i < n; i++)
            {
                float a = a0 + i * 6.283f / n + g.Range(-0.3f, 0.3f) * 6.283f / n;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                // 大枝的根部：分岔處往下一點，錯開（不是全部從同一點出來）
                float drop = (i % 3) * 0.33f + g.Range(0f, 0.25f);
                float y0 = g.ForkY - g.Base.y - drop * Mathf.Min(1.2f, g.H * 0.08f);
                Vector3 origin = TrunkCenter(g, y0);
                float h = Mathf.Clamp01(s.LimbTop + g.Range(-0.16f, 0.16f));
                float reach = s.LimbReach * g.Range(0.85f, 1.12f);
                Vector3 target = g.AxisAt(h) + dir * (g.EnvelopeRadius(h, a) * reach);
                float e0 = (s.LimbElevation + g.Range(-9f, 9f)) * Mathf.Deg2Rad;
                float e1 = (s.LimbEndElevation + g.Range(-9f, 9f)) * Mathf.Deg2Rad;
                Vector3 d0 = (dir * Mathf.Cos(e0) + Vector3.up * Mathf.Sin(e0)).normalized;
                Vector3 d1 = (dir * Mathf.Cos(e1) + Vector3.up * Mathf.Sin(e1)).normalized;
                float length = Vector3.Distance(origin, target);
                var limb = new Branch
                {
                    Level = 1,
                    Phase1 = g.Range(0f, 6.283f),
                    Flex = Mathf.Clamp(length / 5f, 0.45f, 1f),
                };
                float r0 = rFork * g.Range(0.58f, 0.76f) * (n <= 3 ? 1f : Mathf.Sqrt(3f / n));
                Bezier(limb, origin, origin + d0 * (length * 0.38f), target - d1 * (length * 0.33f), target, 7, g, length * 0.03f);
                for (int k = 0; k < limb.Points.Count; k++)
                {
                    float t = (float)k / (limb.Points.Count - 1);
                    limb.Radii.Add(Mathf.Lerp(r0, r0 * 0.18f, Mathf.Pow(t, 0.9f)));
                }
                Lift(g, limb);
                limb.Finish();
                g.Branches.Add(limb);
            }
        }

        // ---------------------------------------------------------------------------------------------
        // 側枝（銀杏、松：沿著主幹一層一層）

        static void GrowLaterals(Grower g)
        {
            TreeSpecies s = g.S;
            Branch trunk = g.Trunk;
            int n = s.Limbs + g.R.Next(-1, 2);
            float y0 = g.ForkY - g.Base.y, y1 = g.H * 0.9f;
            float a = g.Range(0f, 6.283f);
            for (int i = 0; i < n; i++)
            {
                a += 2.4f + g.Range(-0.35f, 0.35f);
                float y = Mathf.Lerp(y0, y1, (i + g.Range(0.1f, 0.7f)) / n);
                Vector3 origin = TrunkCenter(g, y);
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float upper = Mathf.InverseLerp(y0, y1, y);
                float e0 = (s.LimbElevation + g.Range(-10f, 10f) + upper * 12f) * Mathf.Deg2Rad;
                float e1 = (s.LimbEndElevation + g.Range(-8f, 8f)) * Mathf.Deg2Rad;
                Vector3 d0 = (dir * Mathf.Cos(e0) + Vector3.up * Mathf.Sin(e0)).normalized;
                Vector3 d1 = (dir * Mathf.Cos(e1) + Vector3.up * Mathf.Sin(e1)).normalized;
                float toEdge = g.RayToEnvelope(origin, d0, g.Rc * 0.5f);
                float length = Mathf.Clamp(toEdge * s.LimbReach * g.Range(0.82f, 1.08f), 0.6f, g.Rc * 1.3f);
                Vector3 end = origin + d0 * (length * 0.5f) + d1 * (length * 0.5f);
                float trunkR = RadiusAtHeight(g, y);
                var limb = new Branch
                {
                    Level = 1,
                    Phase1 = g.Range(0f, 6.283f),
                    Flex = Mathf.Clamp(length / 3.5f, 0.4f, 1f),
                };
                Bezier(limb, origin, origin + d0 * (length * 0.4f), end - d1 * (length * 0.3f), end, 5, g, length * 0.03f);
                float r0 = Mathf.Max(0.02f, trunkR * g.Range(0.45f, 0.62f) * Mathf.Lerp(1f, 0.6f, upper));
                for (int k = 0; k < limb.Points.Count; k++)
                {
                    float t = (float)k / (limb.Points.Count - 1);
                    limb.Radii.Add(Mathf.Lerp(r0, 0.008f, Mathf.Pow(t, 0.85f)));
                }
                Lift(g, limb);
                limb.Finish();
                g.Branches.Add(limb);
            }
        }

        /// <summary>主幹的頂端一簇（銀杏、松）。</summary>
        static void AddLeaderClump(Grower g)
        {
            Branch trunk = g.Trunk;
            Vector3 tip = trunk.Points[trunk.Points.Count - 1];
            Vector3 below = trunk.Points[trunk.Points.Count - 2];
            g.Anchors.Add(new Anchor
            {
                At = tip,
                Direction = (tip - below).normalized,
                Wind = new Vector4(0f, 0f, g.Range(0f, 6.283f), 0.3f),
                Size = 1f,
            });
        }

        // ---------------------------------------------------------------------------------------------
        // 次級枝、小枝、葉叢的位置

        static void GrowSecondaries(Grower g, Branch limb)
        {
            TreeSpecies s = g.S;
            int count = Mathf.Max(2, Mathf.RoundToInt(s.BranchesPerLimb * g.Range(0.75f, 1.25f) * Mathf.Clamp(limb.Length / (g.Rc * 0.9f), 0.5f, 1.2f)));
            float psi = g.Range(0f, 6.283f);
            for (int j = 0; j < count; j++)
            {
                float t = Mathf.Lerp(s.BranchStart, 0.97f, (j + 0.5f + g.Range(-0.3f, 0.3f)) / count);
                Vector3 at = limb.PointAt(t, out Vector3 tangent, out float limbRadius);
                Frame(tangent, out Vector3 n1, out Vector3 n2);
                psi += 2.4f + g.Range(-0.3f, 0.3f);
                Vector3 perpendicular = n1 * Mathf.Cos(psi) + n2 * Mathf.Sin(psi);
                float beta = (s.BranchAngle + g.Range(-12f, 12f)) * Mathf.Deg2Rad;
                Vector3 outward = g.Outward(at, new Vector3(tangent.x, 0f, tangent.z).normalized);
                Vector3 dir = (tangent * Mathf.Cos(beta) + perpendicular * Mathf.Sin(beta)).normalized;
                dir = (dir + outward * 0.35f + Vector3.up * (s.UpCurve * 0.3f)).normalized;
                if (Vector3.Dot(dir, outward) < -0.15f) dir = (dir + outward * 0.9f).normalized;
                float toEdge = g.RayToEnvelope(at, dir, 0.5f);
                float length = Mathf.Clamp(toEdge * s.BranchReach * g.Range(0.72f, 1.14f), 0.35f, g.Rc * 0.85f);
                var branch = new Branch
                {
                    Level = 2,
                    Phase1 = limb.Phase1,
                    Phase2 = g.Range(0f, 6.283f),
                    W1Base = limb.WindAt(t).y,
                    Flex = Mathf.Clamp(length / 2.2f, 0.4f, 1f),
                };
                Vector3 end = at + dir * length + Vector3.up * (length * (s.UpCurve - s.Droop) * 0.35f);
                Vector3 control = at + dir * (length * 0.5f);
                Quadratic(branch, at, control, end, 4, g, length * 0.04f);
                float r0 = Mathf.Max(0.008f, limbRadius * g.Range(0.45f, 0.62f));
                for (int k = 0; k < branch.Points.Count; k++)
                {
                    float u = (float)k / (branch.Points.Count - 1);
                    branch.Radii.Add(Mathf.Lerp(r0, 0.005f, Mathf.Pow(u, 0.8f)));
                }
                Lift(g, branch);
                branch.Finish();
                g.Branches.Add(branch);
                g.Result.Junctions.Add((at, limb.WindAt(t), branch.WindAt(0f), CrownSway(g, at)));
                GrowTwigs(g, branch);
            }
            // 大枝自己的末端也是一簇
            Vector3 tip = limb.Points[limb.Points.Count - 1];
            Vector3 before = limb.Points[limb.Points.Count - 2];
            g.Anchors.Add(new Anchor { At = tip, Direction = (tip - before).normalized, Wind = limb.WindAt(1f), Size = 1.1f });
        }

        static void GrowTwigs(Grower g, Branch branch)
        {
            TreeSpecies s = g.S;
            int count = Mathf.Max(1, Mathf.RoundToInt(s.TwigsPerBranch * Mathf.Clamp(branch.Length / 1.6f, 0.5f, 1.6f) * g.Range(0.7f, 1.3f)));
            for (int q = 0; q < count; q++)
            {
                float t = Mathf.Lerp(0.35f, 0.92f, (q + 0.5f + g.Range(-0.3f, 0.3f)) / count);
                Vector3 at = branch.PointAt(t, out Vector3 tangent, out float radius);
                Frame(tangent, out Vector3 n1, out Vector3 n2);
                float psi = g.Range(0f, 6.283f);
                Vector3 perpendicular = n1 * Mathf.Cos(psi) + n2 * Mathf.Sin(psi);
                float beta = g.Range(28f, 55f) * Mathf.Deg2Rad;
                Vector3 outward = g.Outward(at, new Vector3(tangent.x, 0f, tangent.z).normalized);
                Vector3 dir = (tangent * Mathf.Cos(beta) + perpendicular * Mathf.Sin(beta) + outward * 0.3f).normalized;
                float length = s.TwigLength * g.LeafScale * g.Range(0.6f, 1.25f);
                float toEdge = g.RayToEnvelope(at, dir, length);
                length = Mathf.Min(length, toEdge * 1.15f + 0.1f);
                var twig = new Branch
                {
                    Level = 3,
                    // 畫出來的小枝：長的、和一半的短的（從樹下往上看得到末梢；葉叢照樣掛在每一根的末端）
                    Draw = g.R.NextDouble() < 0.4,
                    Phase1 = branch.Phase1,
                    Phase2 = branch.Phase2,
                    W1Base = branch.W1Base,
                    W2Base = branch.WindAt(t).w,
                    Flex = 0.3f,
                };
                Vector3 end = at + dir * length + Vector3.down * (length * s.Droop * 0.3f);
                Quadratic(twig, at, at + dir * (length * 0.5f), end, 2, g, 0f);
                float r0 = Mathf.Min(radius * 0.7f, 0.014f);
                for (int k = 0; k < twig.Points.Count; k++)
                    twig.Radii.Add(Mathf.Lerp(r0, 0.003f, (float)k / (twig.Points.Count - 1)));
                Lift(g, twig);
                twig.Finish();
                g.Branches.Add(twig);
                g.Result.Junctions.Add((at, branch.WindAt(t), twig.WindAt(0f), CrownSway(g, at)));
                g.Anchors.Add(new Anchor { At = end, Direction = dir, Wind = twig.WindAt(1f), Size = 1f });
            }
            // 次級枝的末端、外半段的中間
            Vector3 tip = branch.PointAt(1f, out Vector3 tipTangent, out _);
            g.Anchors.Add(new Anchor { At = tip, Direction = tipTangent, Wind = branch.WindAt(1f), Size = 1f });
            if (branch.Length > 1.4f)
            {
                Vector3 mid = branch.PointAt(0.68f, out Vector3 midTangent, out _);
                Vector3 outward = g.Outward(mid, new Vector3(midTangent.x, 0f, midTangent.z).normalized);
                g.Anchors.Add(new Anchor { At = mid + outward * 0.15f, Direction = (midTangent + outward).normalized, Wind = branch.WindAt(0.68f), Size = 0.85f });
            }
        }

        // ---------------------------------------------------------------------------------------------
        // 曲線、高度的限制

        static void Bezier(Branch b, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, int points, Grower g, float wiggle)
        {
            Vector3 side = new Vector3(g.Range(-1f, 1f), g.Range(-0.5f, 0.5f), g.Range(-1f, 1f));
            for (int k = 0; k < points; k++)
            {
                float t = (float)k / (points - 1);
                float u = 1f - t;
                Vector3 p = u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3;
                p += side * (wiggle * Mathf.Sin(t * Mathf.PI) * Mathf.Sin(t * 9f + g.TreePhase));
                b.Points.Add(p);
            }
        }

        static void Quadratic(Branch b, Vector3 p0, Vector3 p1, Vector3 p2, int points, Grower g, float wiggle)
        {
            Vector3 side = new Vector3(g.Range(-1f, 1f), g.Range(-0.5f, 0.5f), g.Range(-1f, 1f));
            for (int k = 0; k < points; k++)
            {
                float t = (float)k / (points - 1);
                float u = 1f - t;
                Vector3 p = u * u * p0 + 2f * u * t * p1 + t * t * p2;
                p += side * (wiggle * Mathf.Sin(t * Mathf.PI));
                b.Points.Add(p);
            }
        }

        /// <summary>樹枝低於那個位置的限制高度（可走範圍上方……）的點往上抬（加上枝的半徑）。</summary>
        static void Lift(Grower g, Branch b)
        {
            if (g.MinHeight == null) return;
            for (int k = 1; k < b.Points.Count; k++)
            {
                Vector3 p = b.Points[k];
                float floor = g.Floor(p) + (k < b.Radii.Count ? b.Radii[k] : 0.02f) + 0.05f;
                if (p.y < floor)
                {
                    p.y = floor;
                    b.Points[k] = p;
                }
            }
        }

        /// <summary>把 v 照「from 轉到 to」的那個旋轉轉過去（羅德里格斯公式；from、to 是單位向量）。</summary>
        static Vector3 RotateBetween(Vector3 from, Vector3 to, Vector3 v)
        {
            Vector3 axis = Vector3.Cross(from, to);
            float sin = axis.magnitude;
            float cos = Vector3.Dot(from, to);
            if (sin < 1e-6f) return cos > 0f ? v : -v;
            axis /= sin;
            return v * cos + Vector3.Cross(axis, v) * sin + axis * (Vector3.Dot(axis, v) * (1f - cos));
        }

        /// <summary>和 dir 垂直的兩個方向。</summary>
        static void Frame(Vector3 dir, out Vector3 a, out Vector3 b)
        {
            Vector3 reference = Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up;
            a = Vector3.Cross(dir, reference).normalized;
            b = Vector3.Cross(dir, a).normalized;
        }

        // ---------------------------------------------------------------------------------------------
        // 樹皮的網格

        static int Sides(Grower g, int level)
        {
            int detail = (int)g.Q.Detail;
            switch (level)
            {
                case 0: return detail == 2 ? 9 : detail == 1 ? 7 : 6;
                case 1: return detail == 2 ? 6 : detail == 1 ? 5 : 4;
                case 2: return detail == 2 ? 4 : 3;
                default: return detail == 2 ? 3 : 0;
            }
        }

        /// <summary>
        /// 一根枝的管子：沿著折線，每一點一圈（平行移動的座標系，不會扭），每圈 sides 個點（接縫多一個點）。
        /// 樹幹根部的幾圈有板根的凸起；貼圖的 u 是繞一圈（以一張貼圖計）、v 是沿著枝的長度。風的資料照每一點在枝上的位置。
        /// </summary>
        static void BuildTube(Grower g, TreeMesh mesh, Branch b)
        {
            int sides = Sides(g, b.Level);
            // 很細的次級枝畫成三角柱就夠了；中等、遠景的樹不畫細的次級枝（看不到，葉叢照樣掛著）
            if (b.Level == 2 && b.Radii[0] < 0.018f) sides = Mathf.Min(sides, 3);
            if (b.Level == 2 && g.Q.Detail == TreeDetail.Far && b.Radii[0] < 0.04f) return;
            if (b.Level == 2 && g.Q.Detail == TreeDetail.Mid && b.Radii[0] < 0.014f) return;
            if (!b.Draw || sides < 3 || b.Points.Count < 2) return;
            TreeSpecies s = g.S;
            Color barkColor = TreeSpec.Linear(s.Bark) * g.Range(0.9f, 1.08f);
            // 細的枝顏色淡一點、偏灰（嫩的枝的皮）
            if (b.Level >= 2) barkColor = Color.Lerp(barkColor, new Color(0.25f, 0.23f, 0.21f), 0.25f);
            Color32 color = new Color(barkColor.r, barkColor.g, barkColor.b, 1f);
            float circumference = 2f * Mathf.PI * Mathf.Max(0.01f, b.Radii[0]);
            float uScale = Mathf.Max(0.25f, Mathf.Round(circumference / s.BarkTile * 4f) / 4f);
            int pattern = s.BarkPattern;
            Vector3 tangent = (b.Points[1] - b.Points[0]).normalized;
            Frame(tangent, out Vector3 normal, out _);
            int start = mesh.VertexCount;
            float flarePhase = g.TreePhase * 1.7f;
            for (int i = 0; i < b.Points.Count; i++)
            {
                Vector3 next = i + 1 < b.Points.Count ? b.Points[i + 1] : b.Points[i];
                Vector3 prev = i > 0 ? b.Points[i - 1] : b.Points[i];
                Vector3 t = (next - prev).normalized;
                if (t.sqrMagnitude < 1e-8f) t = tangent;
                // 平行移動：把上一圈的法線轉到這一圈的切線
                normal = RotateBetween(tangent, t, normal).normalized;
                normal = (normal - t * Vector3.Dot(normal, t)).normalized;
                tangent = t;
                Vector3 binormal = Vector3.Cross(t, normal);
                float along = b.Arc[i];
                float tRel = b.Length > 0f ? along / b.Length : 0f;
                Vector4 wind = b.WindAt(tRel);
                Vector3 p = b.Points[i];
                float w0 = CrownSway(g, p);
                float height = p.y - g.Base.y;
                float flare = b.Level == 0 ? Mathf.Exp(-Mathf.Max(0f, height) / 0.4f) : 0f;
                for (int j = 0; j <= sides; j++)
                {
                    float angle = (float)j / sides * Mathf.PI * 2f;
                    Vector3 radial = normal * Mathf.Cos(angle) + binormal * Mathf.Sin(angle);
                    float r = b.Radii[i];
                    if (b.Level == 0)
                    {
                        // 不是正圓；根部有幾條板根
                        float buttress = Mathf.Max(0f, Mathf.Cos(5f * angle + flarePhase));
                        r *= 1f + 0.04f * Mathf.Sin(2f * angle + g.TreePhase) + 0.16f * flare * buttress * buttress;
                    }
                    var uv = new Vector4((float)j / sides * uScale, along / s.BarkTile, pattern, 0f);
                    mesh.Vertex(p + radial * r, radial, color, uv, wind, new Vector4(g.TreePhase, w0, 0f, 0f));
                }
            }
            int ring = sides + 1;
            for (int i = 0; i + 1 < b.Points.Count; i++)
            {
                for (int j = 0; j < sides; j++)
                {
                    int a = start + i * ring + j;
                    int bb = a + 1;
                    int c = a + ring;
                    int d = c + 1;
                    mesh.Triangle(a, bb, c);
                    mesh.Triangle(bb, d, c);
                }
            }
        }

        /// <summary>p 在樹冠（橢圓球）裡的正規化半徑（0 中心、1 外緣）。</summary>
        static float CrownDistance(Grower g, Vector3 p)
        {
            Vector3 c = g.CrownCenter;
            var q = new Vector3((p.x - c.x) / g.Rc, (p.y - c.y) / Mathf.Max(0.3f, g.Hc), (p.z - c.z) / g.Rc);
            return q.magnitude;
        }

        /// <summary>樹冠整體擺動的比例：分岔以下 0，越高越大（到樹頂 1）。</summary>
        static float CrownSway(Grower g, Vector3 p)
        {
            float t = Mathf.Clamp01((p.y - g.ForkY) / Mathf.Max(0.5f, g.CrownTopY - g.ForkY));
            return t * t;
        }

        // ---------------------------------------------------------------------------------------------
        // 葉叢

        static void BuildFoliage(Grower g, TreeMesh mesh, TreeResult result)
        {
            TreeSpecies s = g.S;
            int detail = (int)g.Q.Detail;
            float sizeScale = detail == 2 ? 1f : detail == 1 ? 1.22f : 1.55f;
            float left = s.FoliageLeft(g.Autumn);
            float turned = s.TurnedFraction(g.Autumn);
            // 卡片的總數照預算：樹越大給越多（照樹冠的表面積）
            float crownArea = g.Rc * Mathf.Max(1f, g.Hc);
            int budget = Mathf.RoundToInt(TreeSpec.CardBudget[detail] * Mathf.Clamp(crownArea / (4.5f * 3.6f), 0.55f, 1.45f));
            // 樹冠裡面（照不到光的地方）葉子少：正規化半徑 InnerHollow 以內沒有，再往外 0.25 慢慢變多（看得到裡面的枝和天空）
            var inner = new float[g.Anchors.Count];
            float wanted = 0f;
            for (int i = 0; i < g.Anchors.Count; i++)
            {
                inner[i] = Mathf.Clamp01((CrownDistance(g, g.Anchors[i].At) - s.InnerHollow) / 0.25f);
                wanted += s.CardsPerClump * g.Anchors[i].Size * inner[i];
            }
            wanted *= left;
            float perClumpScale = wanted > budget ? budget / wanted : 1f;
            // 卡片變少時，每張大一點（覆蓋的面積差不多）
            float sizeBoost = Mathf.Sqrt(1f / Mathf.Max(0.35f, perClumpScale));
            sizeBoost = Mathf.Min(sizeBoost, 1.35f);
            Rect[] cells = TreeTextures.Cells(s.LeafCell, s.LeafCellCount);

            for (int i = 0; i < g.Anchors.Count; i++)
            {
                Anchor anchor = g.Anchors[i];
                float exactCards = s.CardsPerClump * anchor.Size * left * perClumpScale * inner[i];
                int cards = Mathf.FloorToInt(exactCards);
                if (g.R.NextDouble() < exactCards - cards) cards++;
                if (cards <= 0) continue;
                float clumpRadius = s.ClumpRadius * g.LeafScale * g.Range(0.75f, 1.25f) * anchor.Size * Mathf.Lerp(1f, sizeScale, 0.5f);
                Vector3 outwardAtAnchor = g.CrownNormal(anchor.At);
                Vector3 center = anchor.At + (anchor.Direction * 0.6f + outwardAtAnchor * 0.4f).normalized * (clumpRadius * 0.45f);
                // 轉色是一簇一簇的（同一根小枝上的葉子一起轉，不是每一片隨機）：每一簇自己偏綠或偏紅黃一點。
                // 用樹的種子和簇的編號算（不用亂數產生器：不改變樹的形狀）
                float clumpBias = (Hash01(g.Q.Seed, i) - 0.5f) * 0.7f;
                for (int k = 0; k < cards; k++)
                    Card(g, mesh, result, anchor, center, clumpRadius, cells, sizeScale * sizeBoost, turned, clumpBias);
            }
        }

        /// <summary>0–1 的雜湊（同樣的輸入永遠一樣）。</summary>
        static float Hash01(int seed, int index)
        {
            unchecked
            {
                uint h = (uint)seed * 0x9E3779B1u ^ (uint)(index + 1) * 0x85EBCA77u;
                h ^= h >> 15;
                h *= 0x2C1B3C6Du;
                h ^= h >> 12;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        static void Card(Grower g, TreeMesh mesh, TreeResult result, Anchor anchor, Vector3 center, float clumpRadius, Rect[] cells, float sizeScale, float turned, float clumpBias)
        {
            TreeSpecies s = g.S;
            // 簇裡的位置：橢圓球裡隨機，偏外側
            Vector3 q;
            do
            {
                q = new Vector3(g.Range(-1f, 1f), g.Range(-1f, 1f), g.Range(-1f, 1f));
            } while (q.sqrMagnitude > 1f);
            Vector3 crownOut = g.CrownNormal(center);
            q = Vector3.ClampMagnitude(q + crownOut * 0.35f, 1f);
            Vector3 p = center + new Vector3(q.x * clumpRadius, q.y * clumpRadius * s.ClumpFlatten, q.z * clumpRadius);
            float size = s.CardSize * g.LeafScale * g.Range(0.8f, 1.2f) * sizeScale;

            // 卡片的「上」：從枝往外（葉子從枝上長出去）；面對的方向：樹冠的外側、隨機轉一點、朝上的傾向
            Vector3 up = p - anchor.At + crownOut * 0.25f + new Vector3(g.Range(-0.3f, 0.3f), g.Range(-0.3f, 0.3f), g.Range(-0.3f, 0.3f));
            if (up.sqrMagnitude < 1e-4f) up = crownOut;
            up.Normalize();
            Vector3 facing = (g.CrownNormal(p) + new Vector3(g.Range(-0.7f, 0.7f), g.Range(-0.7f, 0.7f), g.Range(-0.7f, 0.7f)) + Vector3.up * s.CardUpBias).normalized;
            Vector3 right = Vector3.Cross(facing, up);
            if (right.sqrMagnitude < 1e-4f) Frame(up, out right, out _);
            right.Normalize();
            Vector3 faceNormal = Vector3.Cross(up, right).normalized;
            if (Vector3.Dot(faceNormal, crownOut) < 0f) faceNormal = -faceNormal;

            // 簇的內側（朝樹冠中心的那一邊）暗一點：一簇一簇的明暗
            float clumpSide = Vector3.Dot((p - center).normalized, crownOut);
            float clumpShade = Mathf.Lerp(0.8f, 1.04f, clumpSide * 0.5f + 0.5f);

            Vector3 basePoint = p - up * (size * 0.22f);
            Vector3 bl = basePoint - right * (size * 0.5f);
            Vector3 br = basePoint + right * (size * 0.5f);
            Vector3 tl = bl + up * size;
            Vector3 tr = br + up * size;

            // 高度的限制：任何一個角低於它所在位置的限制，這張不放
            if (g.MinHeight != null)
            {
                foreach (Vector3 corner in new[] { bl, br, tl, tr })
                {
                    if (corner.y < g.Floor(corner) + 0.05f)
                    {
                        result.CardsSkipped++;
                        return;
                    }
                }
            }
            // 地面以下不放（低的灌木、松的下枝）
            if (Mathf.Min(Mathf.Min(bl.y, br.y), Mathf.Min(tl.y, tr.y)) < g.Base.y + 0.15f)
            {
                result.CardsSkipped++;
                return;
            }

            // 顏色：綠（隨機兩個混）、轉色的顏色；外側、上面亮，裡面暗；外側、上面的葉子先轉色
            float exposure = g.Exposure(p);
            Color green = Color.Lerp(s.Greens[g.R.Next(s.Greens.Length)], s.Greens[g.R.Next(s.Greens.Length)], g.Range(0f, 1f)) * g.Range(0.9f, 1.08f);
            Color turnedColor = s.Autumn[g.R.Next(s.Autumn.Length)] * g.Range(0.88f, 1.06f);
            float shade = Mathf.Lerp(s.InnerShade, 1f, Mathf.Pow(exposure, 1.3f)) * clumpShade;
            Color baseLinear = TreeSpec.Linear(green) * shade;
            Color turnLinear = TreeSpec.Linear(turnedColor) * shade;
            float mix = Mathf.Clamp01(turned * (0.55f + 0.9f * exposure) + (g.Range(-0.15f, 0.15f) + clumpBias) * Mathf.Min(1f, turned * 3f));
            var color = new Color32(
                (byte)Mathf.Clamp(Mathf.RoundToInt(baseLinear.r * 255f), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(baseLinear.g * 255f), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(baseLinear.b * 255f), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(exposure * 255f), 0, 255));
            float packed = TreeMesh.PackColor(turnLinear);

            Rect cell = cells[g.R.Next(cells.Length)];
            bool flip = g.R.NextDouble() < 0.5;
            float u0 = flip ? cell.xMax : cell.xMin, u1 = flip ? cell.xMin : cell.xMax;
            float w0 = CrownSway(g, p);
            float flutterPhaseShift = 0f;
            Vector4 wind = anchor.Wind;
            // 卡片的上緣比根部多彎一點（葉子在枝的末端）
            Vector4 windTop = wind + new Vector4(0f, 0f, 0f, 0.12f);
            int start = mesh.VertexCount;
            void Corner(Vector3 at, float u, float v, Vector4 w, float flutter)
            {
                // 法線：一部分朝這一簇的外側（每一簇自己有亮面和暗面）、一部分朝樹冠的外側（整棵的明暗）、一點點卡片自己的方向
                Vector3 clumpNormal = at - center;
                clumpNormal = clumpNormal.sqrMagnitude < 1e-6f ? crownOut : clumpNormal.normalized;
                Vector3 n = (clumpNormal * 0.45f + g.CrownNormal(at) * 0.37f + faceNormal * 0.18f).normalized;
                mesh.Vertex(at, n, color, new Vector4(u, v, mix, flutterPhaseShift), w, new Vector4(g.TreePhase, w0, flutter, packed));
            }
            Corner(bl, u0, cell.yMin, wind, 0.25f);
            Corner(tl, u0, cell.yMax, windTop, 1f);
            Corner(tr, u1, cell.yMax, windTop, 1f);
            Corner(br, u1, cell.yMin, wind, 0.25f);
            mesh.Triangle(start, start + 1, start + 2);
            mesh.Triangle(start, start + 2, start + 3);

            result.Cards++;
            result.CardCenters.Add((bl + tr) * 0.5f);
            result.CardCorners.Add(bl);
            result.CardCorners.Add(tl);
            result.CardCorners.Add(tr);
            result.CardCorners.Add(br);
        }
    }
}
