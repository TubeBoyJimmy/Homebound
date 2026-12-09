using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// EK43 的精修外形（手沖用的磨豆機；DESIGN.md §5 M5 第五批）。數字是吧台座標（見 <see cref="BaristaLayout"/>），
    /// 機身不超出 EK43 的外框（寬 0.23 × 深 0.41 × 高 0.828）；只有磨豆室的蓋子、刻度盤、出粉管和夾袋子的夾片往操作者這邊凸出（最多到 z ≈ 0.20）。
    /// <list type="bullet">
    /// <item>霧面黑的機身：一塊往前伸出一點的底座（前緣停在接粉杯的位置後面），上面是圓角的方柱，中間一道接縫分出下面的馬達座和上面的磨豆室。</item>
    /// <item>正面：橫躺的圓筒形磨豆室的蓋子，外圈是刻度環（亮面黑的環＋31 條刻度線，每 5 格長一點；沒有數字），中間是會轉的旋鈕（<see cref="Dial"/>）。
    /// 刻度環上方是數字顯示後面的深色面板。</item>
    /// <item>磨豆室下面：往前下方斜出去的方形出粉管（下端的中心在 <see cref="BaristaLayout.Ek43Spout"/>、開口朝下），前面有夾袋子的不鏽鋼夾片、轉軸和扳手。</item>
    /// <item>機身頂上：高高的錐形豆倉（上寬下窄、捲邊的杯口），開口朝上、沒有蓋子；豆倉的頸部有一片閘門的小把手。</item>
    /// <item>開關在機身右側（<see cref="Switch"/>）：翹板開關。</item>
    /// </list>
    /// 沒有任何文字、商標。
    /// </summary>
    public static class RefinedPourOverEk43
    {
        const float Cx = BaristaLayout.Ek43CenterX;
        const float HalfWidth = 0.111f;
        const float BodyFrontZ = BaristaLayout.Ek43FrontZ;
        const float BodyBackZ = 0.664f;
        const float CornerRadius = 0.032f;
        const float PlinthFrontZ = 0.236f;
        const float PlinthBackZ = 0.672f;
        const float PlinthTop = 0.022f;
        const float SeamY = 0.345f;
        const float BodyTopY = 0.638f;
        const float ChamberRadius = 0.102f;
        /// <summary>磨豆室蓋子的正面（刻度盤的盤面中心在它前面 4 公釐）。</summary>
        const float ChamberFaceZ = 0.262f;
        const float ScaleInner = 0.0765f;
        const float ScaleOuter = 0.0955f;

        /// <summary>機身、底座、磨豆室的蓋子和刻度環、顯示器的面板、出粉管和夾片、豆倉（不含刻度盤和開關）。</summary>
        public static void Body(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            Plinth(mesh, m.Black);
            Column(mesh, m.Black);
            Chamber(mesh, m);
            DisplayPanel(mesh, m.Gloss);
            Spout(mesh, m);
            Hopper(mesh, m);
        }

        static void Plinth(RefinedPourOverMesh mesh, Material black)
        {
            var outline = new List<Vector2>();
            var normals = new List<Vector2>();
            RefinedPourOverMesh.RoundedRect(new Vector2(Cx, (PlinthFrontZ + PlinthBackZ) / 2f), new Vector2(0.1135f, (PlinthBackZ - PlinthFrontZ) / 2f),
                0.026f, 5, outline, normals);
            var profile = new RefinedPourOverProfile()
                .To(-0.001f, 0f)
                .To(0f, 0.001f)
                .To(0f, PlinthTop - 0.007f)
                .Arc(-0.007f, PlinthTop - 0.007f, 0.007f, 0f, 90f, 4);
            mesh.Loft(black, outline, normals, profile.Points, true, false);
        }

        /// <summary>圓角的方柱：底座上面到頂，中間一道 4 公釐深的接縫，頂上的邊倒圓角。</summary>
        static void Column(RefinedPourOverMesh mesh, Material black)
        {
            var outline = new List<Vector2>();
            var normals = new List<Vector2>();
            RefinedPourOverMesh.RoundedRect(new Vector2(Cx, (BodyFrontZ + BodyBackZ) / 2f), new Vector2(HalfWidth, (BodyBackZ - BodyFrontZ) / 2f),
                CornerRadius, 6, outline, normals);
            const float top = 0.013f;
            var profile = new RefinedPourOverProfile()
                .To(-0.002f, PlinthTop - 0.002f)
                .To(0f, PlinthTop + 0.002f)
                .To(0f, SeamY - 0.006f)
                .To(-0.004f, SeamY)
                .To(0f, SeamY + 0.006f)
                .To(0f, BodyTopY - top)
                .Arc(-top, BodyTopY - top, top, 0f, 90f, 5);
            mesh.Loft(black, outline, normals, profile.Points, true, false);
        }

        /// <summary>磨豆室的蓋子（橫躺的圓筒，朝操作者凸出 8 公釐）、刻度環和刻度線。</summary>
        static void Chamber(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            Vector3 dial = BaristaLayout.Ek43Dial;
            // 旋轉體的軸轉成 −Z（朝操作者）：高度 h 從機身正面往裡 1 公釐的地方算起
            float start = BodyFrontZ + 0.001f;
            float face = start - ChamberFaceZ;
            mesh.SetFrame(new Vector3(Cx, dial.y, start), Quaternion.Euler(-90f, 0f, 0f));
            var cover = new RefinedPourOverProfile()
                .To(ChamberRadius, 0f)
                .To(ChamberRadius, face - 0.004f)
                .Arc(ChamberRadius - 0.004f, face - 0.004f, 0.004f, 0f, 90f, 3)
                .To(0f, face);
            mesh.Lathe(m.Black, Vector3.zero, cover.Points, 56);
            var ring = new RefinedPourOverProfile()
                .To(ScaleOuter, face - 0.0005f)
                .To(ScaleOuter, face + 0.0008f)
                .To(ScaleInner, face + 0.0008f)
                .To(ScaleInner, face - 0.0005f);
            mesh.Lathe(m.Gloss, Vector3.zero, ring.Points, 56);
            mesh.ResetFrame();

            // 刻度線：從操作者看順時鐘，0 度在正上方（最細）、270 度在左邊（最粗）；整數的刻度 18 度一條，中間有半格，每 5 格長一點
            float tickZ = ChamberFaceZ - 0.0011f;
            var centre = new Vector3(Cx, dial.y, tickZ);
            Rect mark = RefinedPourOverMaterials.CellUv(RefinedPourOverMaterials.Cell.Marking);
            for (int i = 0; i <= 30; i++)
            {
                float angle = i * BaristaLayout.Ek43DialDegrees / 30f * Mathf.Deg2Rad;
                bool whole = i % 2 == 0, fifth = i % 10 == 0;
                float outer = fifth ? 0.0935f : (whole ? 0.0905f : 0.0858f);
                float halfWidth = whole ? 0.0011f : 0.0006f;
                var along = new Vector3(Mathf.Sin(angle), Mathf.Cos(angle), 0f);
                Vector3 across = new Vector3(Mathf.Cos(angle), -Mathf.Sin(angle), 0f) * halfWidth;
                Vector3 inner = centre + along * 0.0792f, tip = centre + along * outer;
                mesh.Quad(m.Atlas, inner - across, tip - across, tip + across, inner + across, Vector3.back, mark);
            }
        }

        /// <summary>刻度的數字顯示後面的深色面板（平的、亮面黑，比機身正面凸出不到 1 公釐）。</summary>
        static void DisplayPanel(RefinedPourOverMesh mesh, Material gloss)
        {
            Vector3 display = BaristaLayout.Ek43Display;
            var outline = new List<Vector2>();
            var normals = new List<Vector2>();
            RefinedPourOverMesh.RoundedRect(new Vector2(display.x, display.y + 0.016f), new Vector2(0.044f, 0.022f), 0.005f, 3, outline, normals);
            var points = new List<Vector3>();
            foreach (Vector2 p in outline) points.Add(new Vector3(p.x, p.y, BodyFrontZ - 0.0007f));
            mesh.Polygon(gloss, points, Vector3.back);
        }

        /// <summary>
        /// 出粉管：方形的管子從磨豆室下面的機身斜著往前下方伸出來（和垂直方向差 38 度），下端切成水平的開口（中心在 Ek43Spout）。
        /// 前面一片夾袋子的不鏽鋼夾片（上端有轉軸和兩個支架，右邊一支扳手；下緣往前翹，手指扳的地方）。
        /// </summary>
        static void Spout(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            Vector3 exit = BaristaLayout.Ek43Spout;
            float tilt = 38f * Mathf.Deg2Rad;
            var up = new Vector3(0f, Mathf.Cos(tilt), Mathf.Sin(tilt));
            var front = new Vector3(0f, up.z, -up.y);
            const float halfW = 0.022f, halfD = 0.017f, wall = 0.0025f, length = 0.112f, innerLength = 0.03f;

            Vector3 Edge(float sx, float sd, float hw, float hd, float s) => exit + Vector3.right * (sx * hw) + front * (sd * hd) + up * s;
            // 管子的四條稜線在下端的切口（y = exit.y）的位置
            float Cut(float sd, float hd) => -(front.y * sd * hd) / up.y;
            Vector3 Bottom(float sx, float sd, float hw, float hd) => Edge(sx, sd, hw, hd, Cut(sd, hd));

            Material black = m.Black;
            // 外面四面
            mesh.Quad(black, Bottom(-1, 1, halfW, halfD), Bottom(1, 1, halfW, halfD), Edge(1, 1, halfW, halfD, length), Edge(-1, 1, halfW, halfD, length), front);
            mesh.Quad(black, Bottom(-1, -1, halfW, halfD), Bottom(1, -1, halfW, halfD), Edge(1, -1, halfW, halfD, length), Edge(-1, -1, halfW, halfD, length), -front);
            mesh.Quad(black, Bottom(-1, -1, halfW, halfD), Bottom(-1, 1, halfW, halfD), Edge(-1, 1, halfW, halfD, length), Edge(-1, -1, halfW, halfD, length), Vector3.left);
            mesh.Quad(black, Bottom(1, -1, halfW, halfD), Bottom(1, 1, halfW, halfD), Edge(1, 1, halfW, halfD, length), Edge(1, -1, halfW, halfD, length), Vector3.right);
            // 裡面（從下面看得到一小段）和裡面的頂
            float iw = halfW - wall, id = halfD - wall;
            mesh.Quad(black, Bottom(-1, 1, iw, id), Bottom(1, 1, iw, id), Edge(1, 1, iw, id, innerLength), Edge(-1, 1, iw, id, innerLength), -front);
            mesh.Quad(black, Bottom(-1, -1, iw, id), Bottom(1, -1, iw, id), Edge(1, -1, iw, id, innerLength), Edge(-1, -1, iw, id, innerLength), front);
            mesh.Quad(black, Bottom(-1, -1, iw, id), Bottom(-1, 1, iw, id), Edge(-1, 1, iw, id, innerLength), Edge(-1, -1, iw, id, innerLength), Vector3.right);
            mesh.Quad(black, Bottom(1, -1, iw, id), Bottom(1, 1, iw, id), Edge(1, 1, iw, id, innerLength), Edge(1, -1, iw, id, innerLength), Vector3.left);
            mesh.Quad(black, Edge(-1, -1, iw, id, innerLength), Edge(1, -1, iw, id, innerLength), Edge(1, 1, iw, id, innerLength), Edge(-1, 1, iw, id, innerLength), -up);
            // 下端的切口（管壁的厚度），朝下
            mesh.Quad(black, Bottom(-1, 1, halfW, halfD), Bottom(1, 1, halfW, halfD), Bottom(1, 1, iw, id), Bottom(-1, 1, iw, id), Vector3.down);
            mesh.Quad(black, Bottom(-1, -1, halfW, halfD), Bottom(1, -1, halfW, halfD), Bottom(1, -1, iw, id), Bottom(-1, -1, iw, id), Vector3.down);
            mesh.Quad(black, Bottom(-1, -1, halfW, halfD), Bottom(-1, 1, halfW, halfD), Bottom(-1, 1, iw, id), Bottom(-1, -1, iw, id), Vector3.down);
            mesh.Quad(black, Bottom(1, -1, halfW, halfD), Bottom(1, 1, halfW, halfD), Bottom(1, 1, iw, id), Bottom(1, -1, iw, id), Vector3.down);

            // 夾片：平行於管子的正面、在它前面 4.5 公釐
            Material steel = m.Steel;
            Vector3 plateBottom = exit + front * (halfD + 0.0045f) + up * 0.016f;
            Vector3 plateTop = exit + front * (halfD + 0.0045f) + up * 0.072f;
            mesh.Box(steel, (plateBottom + plateTop) * 0.5f, new Vector3(0.034f, Vector3.Distance(plateBottom, plateTop), 0.0025f),
                Quaternion.LookRotation(front, up), RefinedPourOverMaterials.FullUv);
            Vector3 lipDirection = (-up + front * 0.9f).normalized;
            const float lipLength = 0.009f;
            mesh.Box(steel, plateBottom + lipDirection * (lipLength * 0.5f), new Vector3(0.034f, lipLength, 0.0025f),
                Quaternion.LookRotation(Vector3.Cross(Vector3.right, lipDirection), lipDirection), RefinedPourOverMaterials.FullUv);
            // 轉軸、兩個支架（接到機身正面）、右邊的扳手
            Vector3 rod = plateTop + front * 0.001f;
            mesh.Sweep(steel, new[] { rod - Vector3.right * 0.030f, rod + Vector3.right * 0.030f }, 0.0030f, 0.0030f, 10, Vector3.up, true, true, RefinedPourOverMaterials.FullUv);
            float depth = BodyFrontZ + 0.002f - rod.z;
            foreach (float side in new[] { -1f, 1f })
                mesh.Box(steel, new Vector3(Cx + side * 0.0235f, rod.y, rod.z + depth * 0.5f), new Vector3(0.005f, 0.011f, depth), Quaternion.identity, RefinedPourOverMaterials.FullUv);
            Vector3 leverStart = rod + Vector3.right * 0.030f;
            Vector3 leverEnd = leverStart + new Vector3(0f, 0.010f, -0.022f);
            mesh.Sweep(steel, new[] { leverStart, leverEnd }, 0.0026f, 0.0026f, 8, Vector3.up, false, true, RefinedPourOverMaterials.FullUv);
        }

        /// <summary>
        /// 錐形的豆倉：頸部（有閘門的小把手）在機身頂上，往上張開到捲邊的杯口（頂在外框的高度）。
        /// 開口的中心在 <see cref="BaristaLayout.Ek43HopperMouth"/>：y 0.80 以上、開口的半徑內沒有東西（內壁在那個高度的半徑約 9.3 公分）。
        /// </summary>
        static void Hopper(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            Vector3 mouth = BaristaLayout.Ek43HopperMouth;
            var origin = new Vector3(mouth.x, 0f, mouth.z);
            const float lip = 0.0035f;
            float top = BaristaLayout.Ek43Height;
            // 捲邊：半圓，外側接外壁（往外下方）、內側接內壁（往裡下方）
            var lipCentre = new Vector2(0.1065f, top - lip);
            var profile = new RefinedPourOverProfile()
                .To(0.040f, BodyTopY - 0.003f)
                .To(0.040f, 0.655f)
                .To(0.046f, 0.659f)
                .To(lipCentre.x + lip * 0.933f, lipCentre.y - lip * 0.36f)
                .Arc(lipCentre.x, lipCentre.y, lip, -21f, 159f, 6)
                .To(0.0412f, 0.665f)
                .To(0.033f, 0.657f)
                .To(0f, 0.657f);
            mesh.Lathe(m.Black, origin, profile.Points, 48);
            // 閘門的小把手（頸部的正面）
            mesh.Box(m.Steel, new Vector3(mouth.x, 0.646f, mouth.z - 0.040f - 0.007f), new Vector3(0.026f, 0.0045f, 0.016f), Quaternion.identity, RefinedPourOverMaterials.FullUv);
            mesh.Box(m.Steel, new Vector3(mouth.x, 0.6485f, mouth.z - 0.040f - 0.0145f), new Vector3(0.010f, 0.008f, 0.004f), Quaternion.identity, RefinedPourOverMaterials.FullUv);
        }

        // ---- 刻度盤（會轉）----

        /// <summary>
        /// 刻度盤的旋鈕：原點在盤面中心、盤面朝 −Z。水滴形的旋鈕（圓的部分半徑 4.7 公分，往 +Y 伸出一個指標，尖端離中心 7.25 公分），
        /// 前面一道握脊順著指標的方向，指標的尖端和握脊上有淺色的指示線。角度 0 時指標朝正上方（對到刻度環的 0 度：最細）。
        /// </summary>
        public static void Dial(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            // 放樣的「往上」轉成 −Z（朝操作者）；放樣的 +Z 轉成 +Y（指標的方向）
            mesh.SetFrame(Vector3.zero, Quaternion.Euler(-90f, 0f, 0f));
            var outline = new List<Vector2>();
            var normals = new List<Vector2>();
            Teardrop(outline, 0.047f, 0.0725f, 48);
            RefinedPourOverMesh.OutlineNormals(outline, normals);
            // 背面貼著磨豆室的蓋子（盤面中心後面 4.5 公釐），正面在盤面中心前面 1.4 公分，邊倒圓角
            var knob = new RefinedPourOverProfile()
                .To(-0.0015f, -0.0045f)
                .To(0f, -0.003f)
                .To(0f, 0.0095f)
                .Arc(-0.0045f, 0.0095f, 0.0045f, 0f, 90f, 3);
            mesh.Loft(m.Black, outline, normals, knob.Points, true, false, default, Vector2.zero);

            // 握脊：兩頭圓的長條，從中心後面一點到指標
            var ridge = new List<Vector2>();
            var ridgeNormals = new List<Vector2>();
            RefinedPourOverMesh.RoundedRect(new Vector2(0f, 0.016f), new Vector2(0.0065f, 0.040f), 0.0065f, 5, ridge, ridgeNormals);
            var ridgeProfile = new RefinedPourOverProfile()
                .To(0f, 0.012f)
                .To(0f, 0.026f)
                .Arc(-0.004f, 0.026f, 0.004f, 0f, 90f, 3);
            mesh.Loft(m.Black, ridge, ridgeNormals, ridgeProfile.Points, true, false);

            // 指示線：握脊頂上靠指標的那一段、旋鈕正面的指標尖端
            Rect mark = RefinedPourOverMaterials.CellUv(RefinedPourOverMaterials.Cell.Marking);
            const float ridgeTop = 0.0302f, faceTop = 0.0142f;
            mesh.Quad(m.Atlas, new Vector3(-0.0012f, ridgeTop, 0.034f), new Vector3(-0.0012f, ridgeTop, 0.052f),
                new Vector3(0.0012f, ridgeTop, 0.052f), new Vector3(0.0012f, ridgeTop, 0.034f), Vector3.up, mark);
            mesh.Quad(m.Atlas, new Vector3(-0.0013f, faceTop, 0.058f), new Vector3(-0.0013f, faceTop, 0.0665f),
                new Vector3(0.0013f, faceTop, 0.0665f), new Vector3(0.0013f, faceTop, 0.058f), Vector3.up, mark);
            mesh.ResetFrame();
        }

        /// <summary>水滴形：半徑 radius 的圓往 +Z 伸出一個尖，尖端離中心 tipRadius。從上面看逆時針，count 個點（尖端正好是一個點）。</summary>
        static void Teardrop(List<Vector2> points, float radius, float tipRadius, int count)
        {
            points.Clear();
            for (int i = 0; i < count; i++)
            {
                float angle = 2f * Mathf.PI * i / count;
                float fromTip = Mathf.DeltaAngle(angle * Mathf.Rad2Deg, 90f) * Mathf.Deg2Rad;
                float bump = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(fromTip), 14f);
                float r = radius + (tipRadius - radius) * bump;
                points.Add(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r);
            }
        }

        // ---- 開關 ----

        /// <summary>
        /// 翹板開關：原點在按鈕中心、按鈕朝 +X（機身右側）。圓角的底座（3.6 × 5.2 公分）貼在機身側面，
        /// 上面一片微微傾斜的翹板（2.6 × 4.2 公分），上半有一道紅線。沒有文字、符號。
        /// </summary>
        public static void Switch(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            // 放樣的「往上」轉成 +X；放樣的 X 是 −Y、Z 是 Z
            Quaternion facing = Quaternion.Euler(0f, 0f, -90f);
            float side = Cx + HalfWidth - BaristaLayout.Ek43Switch.x;
            mesh.SetFrame(Vector3.zero, facing);
            var outline = new List<Vector2>();
            var normals = new List<Vector2>();
            RefinedPourOverMesh.RoundedRect(Vector2.zero, new Vector2(0.026f, 0.018f), 0.006f, 4, outline, normals);
            var bezel = new RefinedPourOverProfile()
                .To(-0.001f, side - 0.002f)
                .To(0f, side)
                .To(0f, -0.0075f)
                .Arc(-0.0035f, -0.0075f, 0.0035f, 0f, 90f, 3);
            mesh.Loft(m.Black, outline, normals, bezel.Points, true, false);

            // 翹板：繞著前後的軸傾斜 7 度（上半按下去、下半翹起來）
            mesh.SetFrame(Vector3.zero, facing * Quaternion.AngleAxis(7f, Vector3.forward));
            RefinedPourOverMesh.RoundedRect(Vector2.zero, new Vector2(0.021f, 0.013f), 0.003f, 3, outline, normals);
            var rocker = new RefinedPourOverProfile()
                .To(0f, -0.009f)
                .To(0f, 0.0015f)
                .Arc(-0.0015f, 0.0015f, 0.0015f, 0f, 90f, 2);
            mesh.Loft(m.Black, outline, normals, rocker.Points, true, false);
            Rect red = RefinedPourOverMaterials.CellUv(RefinedPourOverMaterials.Cell.Red);
            const float face = 0.0032f;
            mesh.Quad(m.Atlas, new Vector3(-0.0175f, face, -0.0065f), new Vector3(-0.0175f, face, 0.0065f),
                new Vector3(-0.0135f, face, 0.0065f), new Vector3(-0.0135f, face, -0.0065f), Vector3.up, red);
            mesh.ResetFrame();
        }
    }
}
