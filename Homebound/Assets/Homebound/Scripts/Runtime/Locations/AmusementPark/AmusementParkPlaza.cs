using UnityEngine;
using S = Homebound.Runtime.Locations.AmusementParkSpec;
using P = Homebound.Runtime.Locations.AmusementParkParts;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 廣場：鋪面、花圃、中間的花台和燈串的主柱、四周的燈柱和燈串、長椅、垃圾桶、入口的拱門、可麗餅長椅旁的路燈、廣場四周的樹。
    /// <list type="bullet">
    /// <item>燈串：從主柱的頂端往四周十一根燈柱拉開，再沿著廣場的邊在燈柱之間接起來；燈泡每 0.6 公尺一顆（燈點），黑色的電線往下垂。
    /// 從觀覽車上往下看是一個放射狀的光的圖案。</item>
    /// <item>即時燈：主柱頂上往下照的燈、入口那根燈柱上照入口的燈、可麗餅長椅旁的路燈（都不投影）。</item>
    /// <item>碰撞體：燈柱、主柱的花台、長椅、垃圾桶、拱門的柱子、高的花台和樹幹（裝飾品沒有）。</item>
    /// </list>
    /// </summary>
    public static class AmusementParkPlaza
    {
        public const string MastLightName = "主柱的燈";
        public const string EntranceLightName = "入口的燈";
        public const string CrepeBenchLightName = "長椅旁的路燈";
        public const string MastPlanterName = "中間的花台";
        public const string PoleName = "燈柱";
        public const string ArchPostName = "拱門的柱子";

        static readonly Color WarmWhite = new Color(1f, 0.84f, 0.64f);

        public static void Build(AmusementParkContext c)
        {
            BuildGround(c);
            BuildBeds(c);
            BuildMastPlanter(c);
            BuildPoles(c);
            BuildStrings(c);
            foreach (S.Bench bench in S.Benches) P.Bench(c, bench);
            BuildBins(c);
            BuildArch(c);
            BuildCrepeBenchLamp(c);
            BuildTrees(c);
            // 共用的樹（2026-12-10）：這裡種的全部變成網格（葉叢、樹皮各一個材質）
            AmusementParkNature.Flush(c);
        }

        // ---- 地面 ----

        static void BuildGround(AmusementParkContext c)
        {
            AmusementParkMaterials m = c.M;
            // 廣場（含攤位底下、南邊花圃底下）和往外的步道：鋪面的頂面是 0
            c.Mesh(m.Paving, Vector3.zero).AddBoxMinMax(-17.9f, 17.9f, -0.1f, 0f, -S.SouthBedDepth, 30.5f, bottom: false);
            // 南邊花圃外面的步道（東西向）和往南（園區大門那一邊）的步道
            HomeStreetMeshBuilder path = c.Mesh(m.PathPaving, new Vector3(0f, 0f, -8f));
            path.AddBoxMinMax(-62f, 62f, -0.11f, -0.005f, -4.6f, -S.SouthBedDepth, bottom: false);
            path.AddBoxMinMax(-2.6f, 2.6f, -0.11f, -0.005f, -70f, -4.6f, bottom: false);
            // 東、西往遊樂設施的步道，北邊（觀覽車後面）的步道
            path.AddBoxMinMax(-31.5f, -28.5f, -0.11f, -0.005f, -4.6f, 46f, bottom: false);
            path.AddBoxMinMax(28.5f, 31.5f, -0.11f, -0.005f, -4.6f, 46f, bottom: false);
            path.AddBoxMinMax(-31.5f, 31.5f, -0.11f, -0.005f, 43f, 46f, bottom: false);
            // 園區裡其他的地方是草地（秋天有一點枯黃），外面是城市的地面
            c.Mesh(m.Grass, new Vector3(0f, 0f, 0f)).AddBoxMinMax(-120f, 120f, -0.2f, -0.03f, -110f, 110f, bottom: false);
        }

        // ---- 花圃 ----

        static void BuildBeds(AmusementParkContext c)
        {
            System.Random r = c.Random;
            float x0 = S.PlazaXMax, x1 = S.EntranceHalfWidth;
            // 南邊：入口兩側
            P.FlowerBed(c, Rect.MinMaxRect(-x0, -S.SouthBedDepth, -x1, 0f), S.BedCurbHeight, r, P.AutumnFlowers, 2f, 6);
            P.FlowerBed(c, Rect.MinMaxRect(x1, -S.SouthBedDepth, x0, 0f), S.BedCurbHeight, r, P.AutumnFlowers, 2f, 6);
            // 北邊：搭乘處的兩側
            P.FlowerBed(c, Rect.MinMaxRect(-x0, S.NorthBedZMin, -S.NorthBedInnerX, S.NorthBedZMax), S.BedCurbHeight, r, P.AutumnFlowers, 2f, 4);
            P.FlowerBed(c, Rect.MinMaxRect(S.NorthBedInnerX, S.NorthBedZMin, x0, S.NorthBedZMax), S.BedCurbHeight, r, P.AutumnFlowers, 2f, 4);
            // 搭乘處月台前面（樓梯的兩側）的高花台：高 0.4 公尺，有碰撞體
            foreach (float side in new[] { -1f, 1f })
            {
                float inner = S.StairsHalfWidth + 0.15f, outer = S.PlatformHalfWidth - 0.1f;
                Rect bed = side < 0 ? Rect.MinMaxRect(-outer, S.NorthBedZMin, -inner, S.StairsZMax - 0.05f) : Rect.MinMaxRect(inner, S.NorthBedZMin, outer, S.StairsZMax - 0.05f);
                P.FlowerBed(c, bed, 0.40f, r, P.AutumnFlowers, 2.5f, 2);
                c.Solid("月台前的花台", new Vector3(bed.center.x, 0.2f, bed.center.y), new Vector3(bed.width, 0.4f, bed.height));
            }
            // 西北、東北的角落：放樹的花台（高 0.35）
            foreach (float side in new[] { -1f, 1f })
            {
                // 內緣離可走範圍 0.25 公尺（頭的半徑 0.12 再多留一點）
                Rect bed = side < 0 ? Rect.MinMaxRect(-S.PlazaXMax, 21.2f, S.PlazaWalk.xMin - 0.25f, 24.95f) : Rect.MinMaxRect(S.PlazaWalk.xMax + 0.25f, 21.2f, S.PlazaXMax, 24.95f);
                P.FlowerBed(c, bed, 0.35f, r, P.AutumnFlowers, 2f, 2);
                c.Solid("角落的花台", new Vector3(bed.center.x, 0.175f, bed.center.y), new Vector3(bed.width, 0.35f, bed.height));
                P.Tree(c, c.Static, new Vector3(bed.center.x, 0.31f, bed.center.y + 0.3f), 7.5f, 2.4f, 2.8f, side < 0 ? c.M.FoliageYellow : c.M.FoliageRed, r, collider: true, near: true);
            }
        }

        // ---- 中間的花台、主柱 ----

        static void BuildMastPlanter(AmusementParkContext c)
        {
            AmusementParkMaterials m = c.M;
            Vector3 center = S.MastPlanterCenter;
            float rOut = S.MastPlanterRadius, rIn = rOut - 0.25f, h = S.MastPlanterHeight;
            // 緣石：一圈（外側、內側的圓柱面加上頂面的環）
            HomeStreetMeshBuilder curb = c.Mesh(m.Curb, center);
            const int sides = 40;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector3 o0 = center + d0 * rOut, o1 = center + d1 * rOut, i0 = center + d0 * rIn, i1 = center + d1 * rIn;
                ParkParts.Quad(curb, o0, o1, o1 + Vector3.up * h, o0 + Vector3.up * h, d0 + d1);
                ParkParts.Quad(curb, i0 + Vector3.up * h, i1 + Vector3.up * h, i1 + Vector3.up * (h - 0.1f), i0 + Vector3.up * (h - 0.1f), -(d0 + d1));
                ParkParts.Quad(curb, i0 + Vector3.up * h, o0 + Vector3.up * h, o1 + Vector3.up * h, i1 + Vector3.up * h, Vector3.up);
            }
            c.Mesh(m.Soil, center).AddCylinder(center + Vector3.up * 0.1f, center + Vector3.up * (h - 0.06f), rIn, rIn, sides, false, true);
            System.Random r = c.Random;
            // 花：一圈一圈（外圈三色菫和葉牡丹，裡面萬壽菊和大波斯菊）
            for (int i = 0; i < 30; i++)
            {
                float a = (float)r.NextDouble() * Mathf.PI * 2f;
                float rr = Mathf.Lerp(0.35f, rIn - 0.12f, Mathf.Sqrt((float)r.NextDouble()));
                Vector3 p = center + new Vector3(Mathf.Cos(a) * rr, h - 0.06f, Mathf.Sin(a) * rr);
                MatteColor color = rr > rIn - 0.5f ? (i % 3 == 0 ? MatteColor.KaleWhite : MatteColor.FlowerViolet) : P.AutumnFlowers[r.Next(P.AutumnFlowers.Length)];
                P.Flowers(c, Rect.MinMaxRect(p.x - 0.1f, p.z - 0.1f, p.x + 0.1f, p.z + 0.1f), p.y, 25f, r, new[] { color });
            }
            // 碰撞體：四片交錯的扁方塊拼成接近圓的形狀（角都在半徑裡面，不會伸進可走範圍）
            for (int k = 0; k < 4; k++)
                c.Solid(MastPlanterName, new Vector3(center.x, h / 2f, center.z), new Vector3(0.76f * rOut, h, 1.84f * rOut), Quaternion.Euler(0f, k * 45f, 0f));

            // 主柱：深色的金屬、上面一圈掛燈串的環、往下照的投光燈
            HomeStreetMeshBuilder pole = c.Mesh(m.MetalDark, center);
            Vector3 b = new Vector3(center.x, h - 0.06f, center.z);
            pole.AddCylinder(b, b + Vector3.up * 0.4f, 0.20f, 0.16f, 16, false, true);
            pole.AddCylinder(b + Vector3.up * 0.4f, new Vector3(center.x, S.MastHeight, center.z), S.MastRadius, 0.07f, 12, false, false);
            Vector3 top = new Vector3(center.x, S.MastHeight, center.z);
            pole.AddTorus(Matrix4x4.TRS(top + Vector3.down * 0.15f, Quaternion.Euler(0f, 0f, 90f), Vector3.one), Vector3.zero, 0.28f, 0.02f, 24, 5);
            pole.AddSphere(top + Vector3.up * 0.06f, Vector3.one * 0.08f, 10, 6);
            // 投光燈的燈具（四個方向一顆）：燈面是發光材質
            for (int k = 0; k < 4; k++)
            {
                float a = k * 90f + 45f;
                Quaternion q = Quaternion.Euler(0f, a, 0f);
                Vector3 arm = top + Vector3.down * 0.55f + q * Vector3.forward * 0.22f;
                pole.AddCylinder(top + Vector3.down * 0.55f, arm, 0.025f, 0.025f, 6, false, false);
                pole.AddCylinder(arm + Vector3.up * 0.06f, arm + Vector3.down * 0.06f, 0.09f, 0.11f, 12, true, true);
                c.Mesh(m.LampGlass, center).AddDisc(arm + Vector3.down * 0.065f, Vector3.down, 0.095f, 12);
            }
            c.PoleSolid("燈串的主柱", b, S.MastHeight - b.y, S.MastRadius + 0.02f);
            c.Spot(c.Lights, MastLightName, top + Vector3.down * 0.62f, Vector3.down, 15f, 150f, 80f, 16f, WarmWhite, false);
        }

        // ---- 燈柱 ----

        /// <summary>燈柱：深色的金屬柱、基座、頂上一個小的燈籠（發光），燈串掛在燈籠上面的帽子上。</summary>
        static void BuildPoles(AmusementParkContext c)
        {
            AmusementParkMaterials m = c.M;
            foreach (Vector3 at in S.Poles)
            {
                HomeStreetMeshBuilder pole = c.Mesh(m.MetalDark, at);
                pole.AddCylinder(at + Vector3.down * 0.02f, at + Vector3.up * 0.35f, 0.12f, 0.09f, 12, false, true);
                pole.AddCylinder(at + Vector3.up * 0.35f, at + Vector3.up * (S.PoleHeight - 0.42f), S.PoleRadius, 0.05f, 10, false, false);
                float glassBottom = S.PoleHeight - 0.42f, glassTop = S.PoleHeight - 0.14f;
                pole.AddCylinder(at + Vector3.up * (glassBottom - 0.05f), at + Vector3.up * glassBottom, 0.08f, 0.11f, 12, true, true);
                c.Mesh(m.LampGlass, at).AddCylinder(at + Vector3.up * glassBottom, at + Vector3.up * glassTop, 0.10f, 0.12f, 12, false, false);
                pole.AddCylinder(at + Vector3.up * glassTop, at + Vector3.up * (glassTop + 0.10f), 0.17f, 0.04f, 12, true, true);
                pole.AddSphere(at + Vector3.up * (S.PoleHeight - 0.02f), Vector3.one * 0.035f, 8, 4);
                c.PoleSolid(PoleName, at, S.PoleHeight, S.PoleRadius + 0.01f);
            }
            // 入口那一根（西）上面照入口的燈（她和你一起站在 start 時臉上有光）
            Vector3 entrance = S.Poles[S.Poles.Length - 1];
            c.Spot(c.Lights, EntranceLightName, entrance + Vector3.up * (S.PoleHeight - 0.45f), new Vector3(0.0f, 0f, 2.2f) - (entrance + Vector3.up * (S.PoleHeight - 0.45f)),
                11f, 110f, 60f, 12f, WarmWhite, false);
        }

        // ---- 燈串 ----

        /// <summary>燈串的兩端：主柱的頂端往每一根燈柱、廣場邊上相鄰的燈柱之間（跨過入口和樓梯的那兩段不拉）。</summary>
        public static System.Collections.Generic.IEnumerable<(Vector3 a, Vector3 b)> Strings
        {
            get
            {
                Vector3 mastTop = S.MastPlanterCenter + Vector3.up * (S.MastHeight - 0.15f);
                foreach (Vector3 p in S.Poles) yield return (mastTop, p + Vector3.up * (S.PoleHeight - 0.05f));
                int[][] edges = { new[] { 0, 1 }, new[] { 1, 2 }, new[] { 2, 3 }, new[] { 4, 5 }, new[] { 5, 6 }, new[] { 6, 7 }, new[] { 7, 8 }, new[] { 8, 9 }, new[] { 10, 0 } };
                foreach (int[] e in edges)
                    yield return (S.Poles[e[0]] + Vector3.up * (S.PoleHeight - 0.05f), S.Poles[e[1]] + Vector3.up * (S.PoleHeight - 0.05f));
            }
        }

        static void BuildStrings(AmusementParkContext c)
        {
            HomeStreetMeshBuilder wire = c.Mesh(c.M.MetalDark, S.MastPlanterCenter);
            AmusementParkLightPoints bulbs = c.StaticLights;
            int k = 0;
            foreach ((Vector3 a, Vector3 b) in Strings)
            {
                float sag = Vector3.Distance(a, b) * S.StringSagRatio;
                wire.AddWire(a, b, sag, 0.006f, 16, 4);
                // 燈泡：電球色、很慢地起伏一點點（像燈絲的溫度，不會閃）
                bulbs.AddString(a + Vector3.down * 0.06f, b + Vector3.down * 0.06f, sag, S.BulbSpacing, S.BulbColor, 0.032f, 9f, 0.06f, k * 0.13f);
                k++;
            }
        }

        // ---- 垃圾桶 ----

        static void BuildBins(AmusementParkContext c)
        {
            foreach (Vector3 at in S.Bins)
            {
                HomeStreetMeshBuilder mesh = c.Mesh(c.M.Matte.Material, at);
                P.Cylinder(mesh, at, at + Vector3.up * (S.BinHeight - 0.08f), S.BinRadius, S.BinRadius, 16, AmusementPalette.Uv(MatteColor.BinGreen), false, false);
                P.Cylinder(mesh, at + Vector3.up * (S.BinHeight - 0.08f), at + Vector3.up * S.BinHeight, S.BinRadius + 0.01f, S.BinRadius - 0.03f, 16, AmusementPalette.Uv(MatteColor.PoleBase), false, true);
                c.Mesh(c.M.MetalDark, at).AddDisc(at + Vector3.up * (S.BinHeight + 0.002f), Vector3.up, 0.09f, 12);
                c.PoleSolid("垃圾桶", at, S.BinHeight, S.BinRadius);
            }
        }

        // ---- 入口的拱門 ----

        /// <summary>
        /// 入口的拱門：兩根奶油色的柱子（中段一圈紅色的帶子）、柱子之間一道往上拱的弧（帶狀的板，沿著弧一排燈泡），
        /// 正中間一個圓形的徽章（抽象的輪子和星星的圖案，不是字）。只有柱子有碰撞體；拱在 4.2 公尺以上。
        /// </summary>
        static void BuildArch(AmusementParkContext c)
        {
            AmusementParkMaterials m = c.M;
            HomeStreetMeshBuilder paint = c.Mesh(m.Glossy.Material, Vector3.zero);
            float h = S.ArchPostHeight, s = S.ArchPostSize;
            foreach (float side in new[] { -1f, 1f })
            {
                var at = new Vector3(side * S.ArchPostX, 0f, S.ArchPostZ);
                P.Box(paint, at + Vector3.up * (h / 2f), new Vector3(s, h, s), AmusementPalette.Uv(GlossyColor.GondolaCream), bottom: false);
                P.Box(paint, at + Vector3.up * 0.15f, new Vector3(s + 0.08f, 0.3f, s + 0.08f), AmusementPalette.Uv(GlossyColor.PaintRed), bottom: false);
                P.Box(paint, at + Vector3.up * 2.3f, new Vector3(s + 0.03f, 0.22f, s + 0.03f), AmusementPalette.Uv(GlossyColor.PaintRed));
                P.Box(paint, at + Vector3.up * (h + 0.06f), new Vector3(s + 0.1f, 0.12f, s + 0.1f), AmusementPalette.Uv(GlossyColor.PaintRed));
                P.Sphere(paint, at + Vector3.up * (h + 0.22f), Vector3.one * 0.13f, AmusementPalette.Uv(GlossyColor.Brass), 12, 6);
                c.Solid(ArchPostName, at + Vector3.up * (h / 2f), new Vector3(s, h, s));
            }
            // 弧：從兩根柱子的頂端拱起來，中間高 5.3 公尺；帶狀的板（高 0.32、厚 0.10）用一段段的斜板接起來
            const int segments = 20;
            float spanHalf = S.ArchPostX, rise = 1.15f;
            var points = new Vector3[segments + 1];
            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                float x = Mathf.Lerp(-spanHalf, spanHalf, t);
                points[i] = new Vector3(x, h + 0.05f + rise * (1f - (x / spanHalf) * (x / spanHalf)), S.ArchPostZ);
            }
            AmusementParkLightPoints bulbs = c.StaticLights;
            for (int i = 0; i < segments; i++)
            {
                Vector3 a = points[i], b = points[i + 1];
                Vector3 mid = (a + b) / 2f;
                Quaternion q = Quaternion.FromToRotation(Vector3.right, (b - a).normalized);
                paint.AddBoxUv(Matrix4x4.TRS(mid, q, Vector3.one), Vector3.zero, new Vector3(Vector3.Distance(a, b) + 0.01f, 0.32f, 0.10f), AmusementPalette.Uv(GlossyColor.PaintBlue));
                // 燈泡：板子的正面（朝廣場、朝外各一排）
                foreach (float face in new[] { -1f, 1f })
                    bulbs.Add(mid + Vector3.forward * (face * 0.075f) + Vector3.up * 0.0f, S.BulbColor, 0.03f, 8f, 0f, i * 0.07f, 0.05f);
            }
            // 徽章：圓盤（奶油色的底、藍色的輪子、八根輻條、上面一顆星）
            Vector3 badge = points[segments / 2] + Vector3.up * 0.05f;
            foreach (float face in new[] { -1f, 1f })
            {
                Vector3 n = Vector3.forward * face;
                Vector3 front = badge + n * 0.07f;
                P.Cylinder(paint, badge - n * 0.06f, badge + n * 0.06f, 0.55f, 0.55f, 28, AmusementPalette.Uv(GlossyColor.GondolaCream), true, true);
                HomeStreetMeshBuilder ring = c.Mesh(m.Glossy.Material, Vector3.zero);
                int start = ring.VertexCount;
                ring.AddTorus(Matrix4x4.TRS(front, Quaternion.LookRotation(Vector3.right, n), Vector3.one), Vector3.zero, 0.34f, 0.03f, 28, 5);
                ring.SetUvFrom(start, AmusementPalette.Uv(GlossyColor.PaintBlue));
                for (int k = 0; k < 8; k++)
                {
                    float a = k * Mathf.PI / 4f;
                    Vector3 d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    P.Cylinder(ring, front, front + d * 0.33f, 0.015f, 0.015f, 5, AmusementPalette.Uv(GlossyColor.PaintBlue), false, false);
                    bulbs.Add(front + d * 0.44f + n * 0.01f, new Color(1f, 0.70f, 0.42f), 0.028f, 7f, 0f, k * 0.11f, 0.08f);
                }
                P.Sphere(ring, front, new Vector3(0.07f, 0.07f, 0.02f), AmusementPalette.Uv(GlossyColor.PaintRed), 10, 5);
            }
        }

        // ---- 可麗餅長椅旁的路燈 ----

        static void BuildCrepeBenchLamp(AmusementParkContext c)
        {
            AmusementParkMaterials m = c.M;
            Vector3 at = S.CrepeBenchLamp;
            float h = S.CrepeBenchLampHeight;
            HomeStreetMeshBuilder pole = c.Mesh(m.MetalDark, at);
            pole.AddCylinder(at + Vector3.down * 0.02f, at + Vector3.up * 0.3f, 0.11f, 0.08f, 12, false, true);
            pole.AddCylinder(at + Vector3.up * 0.3f, at + Vector3.up * (h - 0.3f), S.PoleRadius, 0.05f, 10, false, false);
            // 往長椅那一側彎出去的燈臂、下垂的燈罩
            Vector3 head = at + new Vector3(0.45f, h - 0.12f, -0.25f);
            pole.AddCylinder(at + Vector3.up * (h - 0.3f), head + Vector3.up * 0.08f, 0.03f, 0.03f, 6, false, false);
            pole.AddCylinder(head + Vector3.up * 0.10f, head, 0.04f, 0.16f, 14, true, false);
            c.Mesh(m.LampGlass, at).AddDisc(head + Vector3.down * 0.002f, Vector3.down, 0.14f, 14);
            c.PoleSolid("長椅旁的路燈", at, h, S.PoleRadius + 0.01f);
            Vector3 target = S.CrepeBench.Center + S.CrepeBench.Facing * 0.3f;
            c.Spot(c.Lights, CrepeBenchLightName, head + Vector3.down * 0.03f, target - head, 7f, 105f, 55f, 7f, WarmWhite, false);
        }

        // ---- 廣場四周的樹 ----

        /// <summary>
        /// 攤位後面、南邊步道兩側、搭乘處兩側的樹（銀杏的黃、櫸木的橘褐、楓的紅、常綠的深綠混著）。都在可走範圍外；
        /// 廣場附近的（離可走範圍 6 公尺內）樹幹有碰撞體。
        /// </summary>
        static void BuildTrees(AmusementParkContext c)
        {
            System.Random r = c.Random;
            Material[] autumn = { c.M.FoliageYellow, c.M.FoliageOrange, c.M.FoliageRed, c.M.FoliageGreen, c.M.FoliageYellow, c.M.FoliageOrange };
            // 比較遠的樹（低面數）整個合成一組（不照 64 公尺的區塊切）
            Transform far = AmusementParkContext.Group(c.World, "FarTrees");
            // 攤位後面（東、西）
            foreach (float side in new[] { -1f, 1f })
            {
                for (float z = -2f; z <= 30f; z += AmusementParkContext.Range(r, 3.8f, 5.2f))
                {
                    var at = new Vector3(side * AmusementParkContext.Range(r, 18.8f, 21.5f), 0f, z);
                    P.Tree(c, c.Static, at, AmusementParkContext.Range(r, 7f, 10f), AmusementParkContext.Range(r, 2.4f, 3.4f), 3.0f, autumn[r.Next(autumn.Length)], r, collider: true);
                }
            }
            // 南邊步道的兩側（往園區大門）
            for (float z = -8f; z >= -60f; z -= AmusementParkContext.Range(r, 7f, 9f))
                foreach (float side in new[] { -1f, 1f })
                {
                    bool near = z > -20f;
                    P.Tree(c, near ? c.Static : far, new Vector3(side * AmusementParkContext.Range(r, 4.2f, 5.5f), 0f, z), AmusementParkContext.Range(r, 7f, 9.5f), 2.6f, 3.0f,
                        autumn[r.Next(autumn.Length)], r, collider: false, detail: near ? 1 : 0);
                }
            // 東西向步道的南側
            for (float x = -58f; x <= 58f; x += AmusementParkContext.Range(r, 7f, 9f))
            {
                if (Mathf.Abs(x) < 6f) continue;
                bool near = Mathf.Abs(x) < 22f;
                P.Tree(c, near ? c.Static : far, new Vector3(x, 0f, AmusementParkContext.Range(r, -7.2f, -6.0f)), AmusementParkContext.Range(r, 6.5f, 9f), 2.5f, 3.0f,
                    autumn[r.Next(autumn.Length)], r, collider: false, detail: near ? 1 : 0);
            }
            // 搭乘處、觀覽車的兩側
            foreach (float side in new[] { -1f, 1f })
                for (int i = 0; i < 3; i++)
                    P.Tree(c, far, new Vector3(side * AmusementParkContext.Range(r, 9.5f, 14f), 0f, 28.5f + i * 4.2f), AmusementParkContext.Range(r, 7f, 9f), 2.8f, 3.2f,
                        autumn[r.Next(autumn.Length)], r, collider: false, detail: 0);
        }
    }
}
