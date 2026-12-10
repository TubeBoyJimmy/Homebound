using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// EK43 的精修外形（第二輪，2026-12-09：照使用者給的照片量過比例；量法和比例表見 tools-bar2 的 ratios-ek43.md）。
    /// 數字是吧台座標（見 <see cref="BaristaLayout"/>）；z 寫成「從整台最前面（<see cref="BaristaLayout.Ek43FrontZ"/>）往後幾公尺」。
    /// 輪廓像一個「T」加一個大碗：
    /// <list type="bullet">
    /// <item>最下面是扁平的 U 形底座：前面一個圓形的凹槽（前緣開口），凹槽裡一個圓托盤（接粉杯放在上面）；四個不鏽鋼的小腳，上緣倒斜角。</item>
    /// <item>底座後半立著一根上窄下寬的八角立柱（前面、兩個斜面、兩側、後面），右側（+X）面上有兩顆圓形的按鈕（開關，<see cref="Switch"/>）。</item>
    /// <item>立柱頂上橫躺一個粗圓筒（馬達，軸前後方向），後蓋倒圓角，兩側下方有散熱的細縫。</item>
    /// <item>圓筒的前端是磨豆室的蓋子（圓角方形的厚板），正面一圈凸起的亮面黑刻度環和刻度線（沒有數字），中間是會轉的握把（<see cref="Dial"/>）；
    /// 左右兩顆一字的銀色螺絲、四角四個小螺絲。</item>
    /// <item>蓋子下面：不鏽鋼的出粉滑槽（下端在 <see cref="BaristaLayout.Ek43Spout"/>）、左前方夾袋子的黑色夾片和銀色旋鈕、兩個彈簧、
    /// 往右伸出去的黑色拍粉桿。</item>
    /// <item>馬達前端上方：黑色的短頸和比它粗的頸圈，頂著透明的大豆倉（上寬、往下收成圓弧再接到頸部；中間一圈霧面；頂上黑色的蓋環，蓋子拿掉了、開口朝上）。豆倉是空的。</item>
    /// <item>刻度的數字顯示（實機沒有）放在立柱正面的中段：一小塊亮面黑的面板。</item>
    /// </list>
    /// 沒有任何文字、數字、商標。
    /// </summary>
    public static class RefinedPourOverEk43
    {
        const float Cx = BaristaLayout.Ek43CenterX;
        const float Z0 = BaristaLayout.Ek43FrontZ;

        // ---- 底座 ----
        const float BaseFront = 0.066f;
        const float BaseBack = 0.366f;
        const float BaseHalf = 0.115f;
        const float BaseBottom = 0.012f;
        const float BaseTop = 0.034f;
        const float BaseBevel = 0.006f;
        const float BaseCorner = 0.018f;
        /// <summary>前方圓形凹槽的中心（出粉口正下方）和半徑；凹槽裡的托盤。</summary>
        const float HoleZ = 0.082f;
        const float HoleRadius = 0.058f;
        const float TrayRadius = 0.054f;

        // ---- 立柱：底（站在底座上）和頂（伸進馬達裡）的十二角形（x, z），從上面看逆時針 ----
        // 照片上看得到的四個面（從正面往右）：正面、窄的小斜面（偏 25 度）、大斜面（偏 55 度）、右側面（有按鈕的那一面）；
        // 每一面在照片上量的寬度換算回來（鏡頭在右前方 33 度），往上越來越窄。後面兩個斜面和背面照片看不到，照比例補上。
        static readonly Vector2[] ColumnBottom = ColumnRing(0.0280f, 0.0166f, 0.0837f, 0.1054f, 0.0450f, 0.150f, 0.345f);
        static readonly Vector2[] ColumnTop = ColumnRing(0.0178f, 0.0166f, 0.0463f, 0.0341f, 0.0330f, 0.170f, 0.315f);

        /// <summary>立柱的一圈：正面的半寬、小斜面的寬、大斜面的寬、側面的長、背面的半寬、正面的 z、背面的 z。逆時針（從右前方開始）。</summary>
        static Vector2[] ColumnRing(float frontHalf, float small, float big, float side, float backHalf, float frontZ, float backZ)
        {
            const float smallAngle = 25f * Mathf.Deg2Rad, bigAngle = 55f * Mathf.Deg2Rad;
            var p0 = new Vector2(frontHalf, frontZ);
            Vector2 p1 = p0 + small * new Vector2(Mathf.Cos(smallAngle), Mathf.Sin(smallAngle));
            Vector2 p2 = p1 + big * new Vector2(Mathf.Cos(bigAngle), Mathf.Sin(bigAngle));
            Vector2 p3 = p2 + new Vector2(0f, side);
            var p4 = new Vector2(backHalf, backZ);
            var right = new[] { p0, p1, p2, p3, p4 };
            var ring = new List<Vector2>(right);
            for (int i = right.Length - 1; i >= 0; i--) ring.Add(new Vector2(-right[i].x, right[i].y));
            return ring.ToArray();
        }
        const float ColumnBottomY = BaseTop - 0.001f;
        const float ColumnTopY = 0.400f;

        // ---- 馬達、磨豆室的蓋子、刻度環 ----
        const float MotorFront = 0.098f;
        const float MotorBack = 0.385f;
        const float HousingFront = 0.050f;
        const float HousingBack = 0.100f;
        const float HousingHalfWidth = 0.073f;
        const float HousingHalfHeight = 0.066f;
        const float RingOuter = 0.0515f;
        const float RingInner = 0.0285f;
        const float TickOuter = 0.0485f;

        // ---- 頸、豆倉 ----
        const float HopperZ = 0.130f;
        const float NeckRadius = 0.030f;
        const float CollarRadius = 0.041f;
        const float CollarBottom = 0.553f;

        static float DialY => BaristaLayout.Ek43Dial.y;
        static Vector3 At(float x, float y, float z) => new Vector3(Cx + x, y, Z0 + z);

        /// <summary>機身、底座、馬達、磨豆室的蓋子和刻度環、出粉口和夾片、拍粉桿、頸和豆倉、顯示器的面板（不含刻度盤的握把和開關）。</summary>
        public static void Body(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            Base(mesh, m);
            Column(mesh, m.Black);
            Motor(mesh, m);
            Housing(mesh, m);
            Scale(mesh, m);
            Spout(mesh, m);
            Hopper(mesh, m);
            DisplayPanel(mesh, m.Gloss);
        }

        // ---- 底座 ----

        /// <summary>U 形底座的外形（吧台座標的 x, z；從上面看逆時針）：前緣中間被圓形的凹槽切開。</summary>
        static List<Vector2> BaseOutline()
        {
            var p = new List<Vector2>();
            float zf = Z0 + BaseFront, zb = Z0 + BaseBack, r = BaseCorner;
            float dz = BaseFront - HoleZ;
            float hx = Mathf.Sqrt(HoleRadius * HoleRadius - dz * dz);
            p.Add(new Vector2(Cx + hx, zf));
            Arc(p, new Vector2(Cx + BaseHalf - r, zf + r), r, -90f, 0f, 4);
            Arc(p, new Vector2(Cx + BaseHalf - r, zb - r), r, 0f, 90f, 4);
            Arc(p, new Vector2(Cx - BaseHalf + r, zb - r), r, 90f, 180f, 4);
            Arc(p, new Vector2(Cx - BaseHalf + r, zf + r), r, 180f, 270f, 4);
            p.Add(new Vector2(Cx - hx, zf));
            // 凹槽的弧：從左前方繞過凹槽的後面到右前方（繞凹槽的中心順時針）
            float from = Mathf.Atan2(dz, -hx) * Mathf.Rad2Deg + 360f, to = Mathf.Atan2(dz, hx) * Mathf.Rad2Deg;
            const int steps = 28;
            var centre = new Vector2(Cx, Z0 + HoleZ);
            for (int s = 1; s < steps; s++)
            {
                float a = Mathf.Lerp(from, to, (float)s / steps) * Mathf.Deg2Rad;
                p.Add(centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * HoleRadius);
            }
            return p;
        }

        /// <summary>圓弧上的點（含兩端），角度以度計（0 = +X、90 = +Z）。</summary>
        static void Arc(List<Vector2> points, Vector2 centre, float radius, float fromDegrees, float toDegrees, int steps)
        {
            for (int s = 0; s <= steps; s++)
            {
                float a = Mathf.Lerp(fromDegrees, toDegrees, (float)s / steps) * Mathf.Deg2Rad;
                points.Add(centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
            }
        }

        static void Base(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            List<Vector2> outline = BaseOutline();
            var normals = new List<Vector2>();
            RefinedPourOverMesh.OutlineNormals(outline, normals);
            var side = new RefinedPourOverProfile().To(0f, BaseBottom).To(0f, BaseTop - BaseBevel).To(-BaseBevel, BaseTop);
            mesh.Loft(m.Black, outline, normals, side.Points, false, false);
            var top = new List<Vector2>();
            for (int i = 0; i < outline.Count; i++) top.Add(outline[i] - normals[i] * BaseBevel);
            mesh.FlatPolygon(m.Black, top, BaseTop, true);
            mesh.FlatPolygon(m.Black, outline, BaseBottom, false);

            // 四個不鏽鋼的小腳
            var foot = new RefinedPourOverProfile().To(0.0108f, 0f).To(0.0130f, 0.002f).To(0.0130f, BaseBottom + 0.001f);
            foreach (float x in new[] { -0.093f, 0.093f })
                foreach (float z in new[] { BaseFront + 0.020f, BaseBack - 0.022f })
                    mesh.Lathe(m.Chrome, At(x, 0f, z), foot.Points, 16, RefinedPourOverMaterials.FullUv);

            // 凹槽裡的托盤（以前接粉杯放在這裡；第八批 bar1 起接粉杯夾在出粉口上，托盤留著當外觀）：外緣、矮矮的邊、盤面
            const float floor = 0.004f;
            var tray = new RefinedPourOverProfile()
                .To(TrayRadius, 0f)
                .To(TrayRadius, 0.007f)
                .To(TrayRadius - 0.004f, 0.007f)
                .To(TrayRadius - 0.0055f, floor)
                .To(0f, floor);
            mesh.Lathe(m.Black, At(0f, 0f, HoleZ), tray.Points, 40);
        }

        // ---- 立柱 ----

        /// <summary>上窄下寬的八角立柱：每一面是一塊平的梯形（稜線分明）。頂伸進馬達裡，看不到，不封。</summary>
        static void Column(RefinedPourOverMesh mesh, Material black)
        {
            int n = ColumnBottom.Length;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Vector3 b0 = At(ColumnBottom[i].x, ColumnBottomY, ColumnBottom[i].y), b1 = At(ColumnBottom[j].x, ColumnBottomY, ColumnBottom[j].y);
                Vector3 t0 = At(ColumnTop[i].x, ColumnTopY, ColumnTop[i].y), t1 = At(ColumnTop[j].x, ColumnTopY, ColumnTop[j].y);
                Vector2 edge = ColumnBottom[j] - ColumnBottom[i];
                var outward = new Vector3(edge.y, 0f, -edge.x).normalized;
                Vector3 normal = Vector3.Cross(b1 - b0, (t0 + t1 - b0 - b1) * 0.5f).normalized;
                if (Vector3.Dot(normal, outward) < 0f) normal = -normal;
                mesh.Quad(black, b0, b1, t1, t0, normal);
            }
        }

        /// <summary>立柱在高度 y 的正面（z，從整台最前面量）和半寬：給顯示器的面板、開關用。</summary>
        public static float ColumnFrontAt(float y) => Mathf.Lerp(ColumnBottom[0].y, ColumnTop[0].y, (y - ColumnBottomY) / (ColumnTopY - ColumnBottomY));

        // ---- 馬達 ----

        /// <summary>橫躺的圓筒（軸前後方向，和刻度盤同軸）：後蓋倒圓角、靠後有一道接縫；兩側下方兩組散熱的細縫。</summary>
        static void Motor(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            const float r = BaristaLayout.Ek43MotorRadius, length = MotorBack - MotorFront, fillet = 0.016f;
            // 旋轉體的軸轉成 +Z（往後）：高度 h 從馬達的前端往後量
            mesh.SetFrame(At(0f, DialY, MotorFront), Quaternion.Euler(90f, 0f, 0f));
            var body = new RefinedPourOverProfile()
                .To(0f, 0f)
                .To(r, 0f)
                .To(r, length - 0.036f)
                .To(r - 0.0012f, length - 0.035f)
                .To(r - 0.0012f, length - 0.033f)
                .To(r, length - 0.032f)
                .To(r, length - fillet)
                .Arc(r - fillet, length - fillet, fillet, 0f, 90f, 5)
                .To(0f, length + 0.002f);
            mesh.Lathe(m.Black, Vector3.zero, body.Points, 48);
            mesh.ResetFrame();

            // 散熱的細縫：沿著 z 的短縫，在兩側水平線以下排成一列（亮面黑，看起來是暗的縫）
            foreach (float side in new[] { -1f, 1f })
            {
                foreach ((float z0, float z1) in new[] { (0.150f, 0.205f), (0.262f, 0.352f) })
                {
                    for (int k = 0; k < 8; k++)
                    {
                        float phi = -(14f + 7.2f * k) * Mathf.Deg2Rad;
                        const float half = 0.75f * Mathf.Deg2Rad;
                        Vector3 Dir(float a) => new Vector3(side * Mathf.Cos(a), Mathf.Sin(a), 0f);
                        Vector3 a0 = Dir(phi - half) * (r + 0.0004f), a1 = Dir(phi + half) * (r + 0.0004f);
                        Vector3 centre = new Vector3(Cx, DialY, Z0);
                        mesh.Quad(m.Gloss, centre + a0 + Vector3.forward * z0, centre + a1 + Vector3.forward * z0,
                            centre + a1 + Vector3.forward * z1, centre + a0 + Vector3.forward * z1, (Dir(phi) + Vector3.down * 2f).normalized);
                    }
                }
            }
        }

        // ---- 磨豆室的蓋子、刻度環、螺絲 ----

        /// <summary>磨豆室的蓋子：圓角方形（超橢圓）的厚板，接在馬達前面，正面邊緣倒圓角；左右兩顆一字螺絲、四角四個小螺絲。</summary>
        static void Housing(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            // 放樣的「往上」轉成 −Z（朝操作者）；放樣的 +Z 轉成 +Y
            mesh.SetFrame(At(0f, DialY, HousingBack + 0.002f), Quaternion.Euler(-90f, 0f, 0f));
            var outline = new List<Vector2>();
            const int count = 56;
            for (int i = 0; i < count; i++)
            {
                float a = 2f * Mathf.PI * i / count;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                const float e = 2f / 2.8f;
                outline.Add(new Vector2(HousingHalfWidth * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), e), HousingHalfHeight * Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), e)));
            }
            var normals = new List<Vector2>();
            RefinedPourOverMesh.OutlineNormals(outline, normals);
            const float depth = HousingBack + 0.002f - HousingFront, round = 0.007f;
            var profile = new RefinedPourOverProfile()
                .To(0f, 0f)
                .To(0f, depth - round)
                .Arc(-round, depth - round, round, 0f, 90f, 3);
            mesh.Loft(m.Black, outline, normals, profile.Points, true, false);
            mesh.ResetFrame();

            // 左右兩顆一字的銀色螺絲（刻度環外面），四角四個小螺絲
            float face = Z0 + HousingFront;
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 screw = new Vector3(Cx + side * 0.0605f, DialY, face);
                mesh.SetFrame(screw, Quaternion.Euler(-90f, 0f, 0f));
                var head = new RefinedPourOverProfile().To(0.0058f, -0.001f).To(0.0058f, 0.0006f).To(0.0045f, 0.0018f).To(0f, 0.0022f);
                mesh.Lathe(m.Chrome, Vector3.zero, head.Points, 16, RefinedPourOverMaterials.FullUv);
                mesh.ResetFrame();
                mesh.Quad(m.Gloss, screw + new Vector3(-0.0050f, -0.0007f, -0.00225f), screw + new Vector3(0.0050f, -0.0007f, -0.00225f),
                    screw + new Vector3(0.0050f, 0.0007f, -0.00225f), screw + new Vector3(-0.0050f, 0.0007f, -0.00225f), Vector3.back);
                foreach (float up in new[] { -1f, 1f })
                {
                    mesh.SetFrame(new Vector3(Cx + side * 0.052f, DialY + up * 0.046f, face), Quaternion.Euler(-90f, 0f, 0f));
                    var dot = new RefinedPourOverProfile().To(0.0022f, -0.001f).To(0.0022f, 0.0004f).To(0f, 0.0010f);
                    mesh.Lathe(m.Chrome, Vector3.zero, dot.Points, 8, RefinedPourOverMaterials.FullUv);
                    mesh.ResetFrame();
                }
            }
        }

        /// <summary>
        /// 凸起的刻度環（亮面黑，盤面在 <see cref="BaristaLayout.Ek43Dial"/>）和刻度線：從操作者看順時鐘，0 度在正上方（最細）、
        /// 270 度在左邊（最粗）；每一格（整數）一條長的、半格一條中的、四分之一格一條短的。沒有數字。
        /// </summary>
        static void Scale(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            Vector3 dial = BaristaLayout.Ek43Dial;
            float rise = HousingFront - (dial.z - Z0);
            mesh.SetFrame(At(0f, DialY, HousingFront), Quaternion.Euler(-90f, 0f, 0f));
            var ring = new RefinedPourOverProfile()
                .To(RingOuter, -0.001f)
                .To(RingOuter, rise - 0.0025f)
                .To(RingOuter - 0.0025f, rise)
                .To(RingInner, rise);
            mesh.Lathe(m.Gloss, Vector3.zero, ring.Points, 64);
            mesh.ResetFrame();

            float tickZ = dial.z - 0.0004f;
            var centre = new Vector3(dial.x, dial.y, tickZ);
            Rect mark = RefinedPourOverMaterials.CellUv(RefinedPourOverMaterials.Cell.Marking);
            const int quarters = 60;
            for (int i = 0; i <= quarters; i++)
            {
                float angle = i * BaristaLayout.Ek43DialDegrees / quarters * Mathf.Deg2Rad;
                bool whole = i % 4 == 0, half = i % 2 == 0;
                float inner = whole ? 0.0405f : (half ? 0.0432f : 0.0450f);
                float halfWidth = whole ? 0.00062f : (half ? 0.00045f : 0.00034f);
                var along = new Vector3(Mathf.Sin(angle), Mathf.Cos(angle), 0f);
                Vector3 across = new Vector3(Mathf.Cos(angle), -Mathf.Sin(angle), 0f) * halfWidth;
                Vector3 a = centre + along * inner, b = centre + along * TickOuter;
                mesh.Quad(m.Atlas, a - across, b - across, b + across, a + across, Vector3.back, mark);
            }
        }

        // ---- 出粉口、夾片、拍粉桿 ----

        /// <summary>
        /// 蓋子下面：黑色的橫板（夾片的轉軸座）、兩個彈簧、不鏽鋼的出粉滑槽（圓管，下端開口在 Ek43Spout）、
        /// 左前方夾袋子的黑色夾片和銀色旋鈕、往右伸出去的黑色拍粉桿（尾端往下彎的握片）。
        /// </summary>
        static void Spout(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            Vector3 exit = BaristaLayout.Ek43Spout;
            float bottom = DialY - HousingHalfHeight;
            // 橫板
            mesh.Box(m.Black, At(0.008f, bottom - 0.004f, 0.074f), new Vector3(0.098f, 0.009f, 0.050f), Quaternion.identity, RefinedPourOverMaterials.FullUv);
            // 兩個彈簧（不鏽鋼的短圓柱，幾道凹槽）
            foreach (float x in new[] { -0.024f, 0.024f })
            {
                var spring = new RefinedPourOverProfile()
                    .To(0.0052f, bottom - 0.021f).To(0.0052f, bottom - 0.018f).To(0.0044f, bottom - 0.0165f).To(0.0052f, bottom - 0.015f)
                    .To(0.0052f, bottom - 0.012f).To(0.0044f, bottom - 0.0105f).To(0.0052f, bottom - 0.009f).To(0.0052f, bottom - 0.007f);
                mesh.Lathe(m.Chrome, At(x, 0f, 0.060f), spring.Points, 8, RefinedPourOverMaterials.FullUv);
            }
            // 滑槽：圓管，下端開口（看得到一小段內壁）
            var chute = new RefinedPourOverProfile()
                .To(0f, exit.y + 0.030f)
                .To(0.0075f, exit.y + 0.030f)
                .To(0.0075f, exit.y)
                .To(0.0105f, exit.y)
                .To(0.0105f, bottom - 0.006f);
            mesh.Lathe(m.Chrome, new Vector3(exit.x, 0f, exit.z), chute.Points, 20, RefinedPourOverMaterials.FullUv);

            // 夾片（黑色長板、旋鈕）是會動的另一個零件（第八批 bar1：接粉杯夾在出粉口），見 Clamp

            // 拍粉桿：扁的黑色桿子從滑槽右邊往右伸出去，尾端一片往下彎的握片
            Vector3 root = At(0.012f, bottom - 0.012f, 0.072f);
            Vector3 elbow = At(0.092f, bottom - 0.012f, 0.080f);
            Vector3 end = At(0.104f, bottom - 0.016f, 0.082f);
            mesh.Sweep(m.Black, new[] { root, elbow, end }, 0.0036f, 0.0052f, 8, Vector3.up, true, false);
            Quaternion droop = Quaternion.Euler(0f, 0f, -38f);
            mesh.Box(m.Black, end + droop * new Vector3(0.014f, 0f, 0f), new Vector3(0.031f, 0.0052f, 0.021f), droop, RefinedPourOverMaterials.FullUv);
        }

        /// <summary>
        /// EK43 的夾片（第八批 bar1 從機身拆出來，才能動）：原點在轉軸 <see cref="BaristaLayout.Ek43ClampPivot"/>（夾片頂端，橫板下面）。
        /// 滑槽左邊的黑色長板（往下、下端往右收 10 度），左邊一塊座和一顆銀色的旋鈕；下緣往前翹。
        /// 夾著接粉杯時整片往外轉，下緣壓著杯子的外壁（Ek43Grinder 轉它）。
        /// </summary>
        public static void Clamp(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            Vector3 pivot = BaristaLayout.Ek43ClampPivot;
            float bottom = DialY - HousingHalfHeight;
            Quaternion lean = Quaternion.Euler(0f, 0f, 10f);
            Vector3 plate = At(-0.033f, bottom - 0.043f, 0.070f) - pivot;
            mesh.Box(m.Black, plate, new Vector3(0.015f, 0.086f, 0.003f), lean, RefinedPourOverMaterials.FullUv);
            Vector3 lipBase = plate + lean * new Vector3(0f, -0.043f, 0f);
            mesh.Box(m.Black, lipBase + new Vector3(0f, 0.002f, -0.004f), new Vector3(0.015f, 0.003f, 0.009f), Quaternion.Euler(-30f, 0f, 10f), RefinedPourOverMaterials.FullUv);
            mesh.Box(m.Black, At(-0.041f, bottom - 0.030f, 0.072f) - pivot, new Vector3(0.010f, 0.020f, 0.014f), Quaternion.identity, RefinedPourOverMaterials.FullUv);
            // 旋鈕：用亮面黑（夾片是一個會動的零件，只用一種材質：少畫一次）
            mesh.SetFrame(At(-0.046f, bottom - 0.031f, 0.072f) - pivot, Quaternion.Euler(0f, 0f, 90f));
            var knob = new RefinedPourOverProfile().To(0.0068f, -0.001f).To(0.0068f, 0.0035f).To(0.0052f, 0.0060f).To(0f, 0.0066f);
            mesh.Lathe(m.Black, Vector3.zero, knob.Points, 18, RefinedPourOverMaterials.FullUv);
            mesh.ResetFrame();
        }

        // ---- 頸、豆倉 ----

        /// <summary>
        /// 豆倉的外壁（半徑, 高度）：照片量的輪廓（杯口最寬、上半段微微收、下半段收成圓弧接到頸部）。
        /// </summary>
        static readonly Vector2[] HopperWall =
        {
            new Vector2(0.0372f, 0.601f), new Vector2(0.0445f, 0.611f), new Vector2(0.0513f, 0.622f), new Vector2(0.0610f, 0.639f),
            new Vector2(0.0703f, 0.656f), new Vector2(0.0785f, 0.673f), new Vector2(0.0851f, 0.691f), new Vector2(0.0920f, 0.708f),
            new Vector2(0.0977f, 0.725f), new Vector2(0.1065f, 0.759f), new Vector2(0.1140f, 0.794f), new Vector2(0.1160f, 0.805f),
        };

        static void Hopper(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            Vector3 origin = At(0f, 0f, HopperZ);
            // 黑色的短頸（從馬達頂上）、比它粗的頸圈
            var neck = new RefinedPourOverProfile()
                .To(NeckRadius, DialY + 0.05f)
                .To(NeckRadius, CollarBottom)
                .To(CollarRadius - 0.0015f, CollarBottom)
                .To(CollarRadius, CollarBottom + 0.0015f)
                .To(CollarRadius, BaristaLayout.Ek43HopperBottomY - 0.0015f)
                .To(CollarRadius - 0.0015f, BaristaLayout.Ek43HopperBottomY)
                .To(0.030f, BaristaLayout.Ek43HopperBottomY);
            mesh.Lathe(m.Black, origin, neck.Points, 36);
            // 頸部正面的小螺絲（銀色）
            foreach ((float y, float radius) in new[] { (0.537f, NeckRadius), (0.586f, CollarRadius) })
            {
                mesh.SetFrame(At(0f, y, HopperZ - radius), Quaternion.Euler(-90f, 0f, 0f));
                var dot = new RefinedPourOverProfile().To(0.0026f, -0.0015f).To(0.0026f, 0.0003f).To(0f, 0.0010f);
                mesh.Lathe(m.Chrome, Vector3.zero, dot.Points, 8, RefinedPourOverMaterials.FullUv);
                mesh.ResetFrame();
            }
            // 頸的開口（從上面看是暗的洞）
            mesh.Lathe(m.Gloss, origin, new[] { new Vector2(0.030f, BaristaLayout.Ek43HopperBottomY + 0.0006f), new Vector2(0f, BaristaLayout.Ek43HopperBottomY + 0.0006f) }, 24);

            // 透明的豆倉：外壁往上、杯口、內壁往下（厚 3 公釐）
            const float wall = 0.003f;
            var glass = new RefinedPourOverProfile();
            foreach (Vector2 p in HopperWall) glass.To(p.x, p.y);
            for (int i = HopperWall.Length - 1; i >= 0; i--) glass.To(HopperWall[i].x - wall, HopperWall[i].y + (i == 0 ? 0.002f : 0f));
            mesh.Lathe(m.Hopper, origin, glass.Points, 40);

            // 中間一圈霧面：同一個透明材質在外壁外面、內壁裡面各多疊兩層（看起來是半透明的乳白色）
            foreach (float offset in new[] { 0.0007f, 0.0014f })
            {
                var band = new RefinedPourOverProfile()
                    .To(WallRadius(0.7255f) + offset, 0.7255f)
                    .To(WallRadius(0.7745f) + offset, 0.7745f)
                    .To(WallRadius(0.7745f) - wall - offset, 0.7745f)
                    .To(WallRadius(0.7255f) - wall - offset, 0.7255f);
                mesh.Lathe(m.Hopper, origin, band.Points, 40);
            }

            // 黑色的蓋環（蓋子拿掉了：開口朝上）
            float top = BaristaLayout.Ek43Height;
            var rim = new RefinedPourOverProfile()
                .To(0.1150f, 0.8020f)
                .To(0.1185f, 0.8045f)
                .To(0.1185f, top - 0.002f)
                .To(0.1165f, top)
                .To(0.1110f, top)
                .To(0.1110f, 0.8070f)
                .To(0.1135f, 0.8050f);
            mesh.Lathe(m.Black, origin, rim.Points, 44);
        }

        /// <summary>豆倉外壁在高度 y 的半徑（照 <see cref="HopperWall"/> 內插）。</summary>
        static float WallRadius(float y)
        {
            for (int i = 1; i < HopperWall.Length; i++)
                if (y <= HopperWall[i].y)
                    return Mathf.Lerp(HopperWall[i - 1].x, HopperWall[i].x, Mathf.InverseLerp(HopperWall[i - 1].y, HopperWall[i].y, y));
            return HopperWall[HopperWall.Length - 1].x;
        }

        // ---- 顯示器的面板 ----

        /// <summary>刻度的數字顯示後面的小面板（亮面黑），貼在立柱正面：比數字大一圈，背面埋進立柱。</summary>
        static void DisplayPanel(RefinedPourOverMesh mesh, Material gloss)
        {
            Vector3 display = BaristaLayout.Ek43Display;
            float face = display.z + 0.001f;
            float back = Z0 + ColumnFrontAt(display.y + 0.03f) + 0.004f;
            mesh.Box(gloss, new Vector3(display.x, display.y + 0.011f, (face + back) / 2f), new Vector3(0.064f, 0.032f, back - face), Quaternion.identity,
                RefinedPourOverMaterials.FullUv);
        }

        // ---- 刻度盤的握把（會轉）----

        /// <summary>
        /// 刻度盤的握把：原點在刻度環的盤面中心、盤面朝 −Z。黑色的圓鈕（半徑 2.9 公分，邊緣一圈小凸起），往 +Y 伸出一片寬的指標
        /// （尖端離中心 <see cref="BaristaLayout.Ek43DialRadius"/>，對到刻度線），正面中間一顆銀色的圓頂，指標上一道銀色的指示線。
        /// 角度 0 時指標朝正上方（對到刻度環的 0 度：最細）。
        /// </summary>
        public static void Dial(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            // 放樣的「往上」轉成 −Z（朝操作者）；放樣的 +Z 轉成 +Y（指標的方向）
            mesh.SetFrame(Vector3.zero, Quaternion.Euler(-90f, 0f, 0f));
            var outline = new List<Vector2>();
            var normals = new List<Vector2>();
            KnobOutline(outline, 0.029f, BaristaLayout.Ek43DialRadius, 60);
            RefinedPourOverMesh.OutlineNormals(outline, normals);
            const float front = 0.024f, round = 0.0035f;
            var knob = new RefinedPourOverProfile()
                .To(-0.0008f, -0.0008f)
                .To(0f, 0f)
                .To(0f, front - round)
                .Arc(-round, front - round, round, 0f, 90f, 3);
            mesh.Loft(m.Black, outline, normals, knob.Points, true, false, default, Vector2.zero);

            // 銀色的圓頂
            var dome = new RefinedPourOverProfile()
                .To(0.0096f, front - 0.0010f)
                .To(0.0096f, front + 0.0016f)
                .To(0.0083f, front + 0.0049f)
                .To(0.0052f, front + 0.0071f)
                .To(0f, front + 0.0079f);
            mesh.Lathe(m.Chrome, Vector3.zero, dome.Points, 24, RefinedPourOverMaterials.FullUv);

            // 指標上的指示線（銀色）
            const float lineY = front + 0.0002f;
            mesh.Quad(m.Chrome, new Vector3(-0.0009f, lineY, 0.0280f), new Vector3(-0.0009f, lineY, 0.0345f),
                new Vector3(0.0009f, lineY, 0.0345f), new Vector3(0.0009f, lineY, 0.0280f), Vector3.up, RefinedPourOverMaterials.FullUv);
            mesh.ResetFrame();
        }

        /// <summary>握把的外形：半徑 radius 的圓、邊緣一圈小凸起（握的地方），往 +Z 伸出一片寬的指標，尖端離中心 tipRadius。從上面看逆時針。</summary>
        static void KnobOutline(List<Vector2> points, float radius, float tipRadius, int count)
        {
            points.Clear();
            for (int i = 0; i < count; i++)
            {
                float angle = 2f * Mathf.PI * i / count;
                float fromTip = Mathf.DeltaAngle(angle * Mathf.Rad2Deg, 90f) * Mathf.Deg2Rad;
                float tip = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(fromTip), 6f);
                float scallop = 0.0018f * (0.5f + 0.5f * Mathf.Cos(18f * angle)) * (1f - tip);
                float r = radius + (tipRadius - radius) * tip + scallop;
                points.Add(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r);
            }
        }

        // ---- 開關 ----

        /// <summary>
        /// 開關：立柱右側（+X）面上上下兩顆圓形的按鈕（原點在兩顆中間、按鈕的面上；按鈕朝 +X）。
        /// 每一顆是黑色的框＋淡銀色、微微凸起的按鈕；沒有文字、符號。
        /// </summary>
        public static void Switch(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            // 照片量的：按鈕（含亮的框）直徑約 2 公分，上下相距約 3.9 公分；凸出立柱的側面約 3.5 公釐
            foreach (float y in new[] { 0.019f, -0.019f })
            {
                // 放樣的「往上」轉成 +X
                mesh.SetFrame(new Vector3(0f, y, 0f), Quaternion.Euler(0f, 0f, -90f));
                var bezel = new RefinedPourOverProfile()
                    .To(0.0102f, -0.012f)
                    .To(0.0102f, -0.0030f)
                    .To(0.0094f, -0.0022f)
                    .To(0.0087f, -0.0022f);
                mesh.Lathe(m.Black, Vector3.zero, bezel.Points, 16);
                var cap = new RefinedPourOverProfile()
                    .To(0.0086f, -0.006f)
                    .To(0.0086f, -0.0012f)
                    .To(0.0072f, -0.0002f)
                    .To(0.0040f, 0f)
                    .To(0f, 0f);
                mesh.Lathe(m.Chrome, Vector3.zero, cap.Points, 16, RefinedPourOverMaterials.FullUv);
            }
            mesh.ResetFrame();
        }
    }
}
