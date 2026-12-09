using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 手沖區固定的東西的精修外形（DESIGN.md §5 M5 第五批），吧台座標：
    /// <list type="bullet">
    /// <item>電子秤：霧面黑的薄板（頂面的秤盤在 <see cref="BaristaLayout.ScaleTop"/>），前緣一條亮面黑的斜面，正好在兩個數字顯示後面 1 公釐。</item>
    /// <item>手沖架：淺色木頭的小桌子——四支腳（在秤的左右兩邊，前面空著讓下壺進出）、兩側各一根橫撐、上面一片中間有圓洞的板子。</item>
    /// <item>濾杯：白瓷、V60 那種錐形（上寬下窄、一個大孔），底下一圈平的底座放在板子上，左邊一個扁的耳朵；裡面一張濾紙，上緣比杯口高出 1 公分。
    /// 濾杯的肋在濾紙後面（和真的一樣，放了濾紙就看不到），所以沒有做。杯口上方、底下到下壺的空間都空著。</item>
    /// <item>壺座：圓形的電熱座（霧面黑），前面一個小小的指示燈。</item>
    /// </list>
    /// </summary>
    public static class RefinedPourOverStand
    {
        const float Cx = BaristaLayout.PourOverCenterX;
        static readonly float Cz = BaristaLayout.DripperCentre.z;

        public static void Build(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            Scale(mesh, m);
            Table(mesh, m);
            Dripper(mesh, m);
            KettleBase(mesh, m);
        }

        // ---- 電子秤 ----

        static void Scale(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            Vector3 top = BaristaLayout.ScaleTop;
            Vector3 size = BaristaLayout.ScaleSize;
            float bodyTop = top.y - 0.006f;
            var outline = new List<Vector2>();
            var normals = new List<Vector2>();
            RefinedPourOverMesh.RoundedRect(new Vector2(top.x, top.z), new Vector2(size.x / 2f, size.z / 2f), 0.014f, 2, outline, normals);
            var body = new RefinedPourOverProfile()
                .To(-0.0015f, 0f)
                .To(0f, 0.0015f)
                .To(0f, bodyTop - 0.0035f)
                .Arc(-0.0035f, bodyTop - 0.0035f, 0.0035f, 0f, 90f, 2);
            mesh.Loft(m.Black, outline, normals, body.Points, true, false);

            // 秤盤：下壺放在上面（頂面 y = ScaleTop.y）
            const float panFront = 0.222f;
            float panBack = top.z + size.z / 2f - 0.008f;
            RefinedPourOverMesh.RoundedRect(new Vector2(top.x, (panFront + panBack) / 2f), new Vector2(size.x / 2f - 0.009f, (panBack - panFront) / 2f),
                0.010f, 2, outline, normals);
            var pan = new RefinedPourOverProfile()
                .To(0f, bodyTop - 0.001f)
                .To(0f, top.y - 0.0012f)
                .To(-0.0012f, top.y);
            mesh.Loft(m.Black, outline, normals, pan.Points, true, false);

            // 前緣的斜面：和兩個數字顯示同一個角度（往上、往操作者斜 60 度），在數字後面 1 公釐
            Quaternion tilt = Quaternion.Euler(60f, 0f, 0f);
            Vector3 normal = tilt * Vector3.back;
            Vector3 display = BaristaLayout.ScaleGramsDisplay;
            // 斜面上的點：0.866 (y − y₀) − 0.5 (z − z₀) = −0.001
            float SlopeY(float z) => display.y + (0.5f * (z - display.z) - 0.001f) / 0.866f;
            float zLow = display.z + (0.866f * (bodyTop - display.y) + 0.001f) / 0.5f;
            const float zHigh = 0.219f;
            float x0 = top.x - 0.076f, x1 = top.x + 0.076f;
            float yHigh = SlopeY(zHigh);
            mesh.Quad(m.Gloss, new Vector3(x0, bodyTop, zLow), new Vector3(x0, yHigh, zHigh), new Vector3(x1, yHigh, zHigh), new Vector3(x1, bodyTop, zLow), normal);
            mesh.Quad(m.Black, new Vector3(x0, bodyTop, zHigh), new Vector3(x0, yHigh, zHigh), new Vector3(x1, yHigh, zHigh), new Vector3(x1, bodyTop, zHigh), Vector3.forward);
            var leftSide = new List<Vector3> { new Vector3(x0, bodyTop, zLow), new Vector3(x0, yHigh, zHigh), new Vector3(x0, bodyTop, zHigh) };
            var rightSide = new List<Vector3> { new Vector3(x1, bodyTop, zLow), new Vector3(x1, yHigh, zHigh), new Vector3(x1, bodyTop, zHigh) };
            mesh.Polygon(m.Black, leftSide, Vector3.left);
            mesh.Polygon(m.Black, rightSide, Vector3.right);
        }

        // ---- 手沖架（木頭的小桌子） ----

        /// <summary>板子的頂面（濾杯的底座放在這上面）。</summary>
        public const float PlateTop = 0.180f;
        const float PlateBottom = 0.166f;

        static void Table(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            Rect wood = RefinedPourOverMaterials.WoodUv;
            const float legX = 0.105f, leg = 0.014f, legZ = 0.058f;
            foreach (float side in new[] { -1f, 1f })
            {
                foreach (float along in new[] { -1f, 1f })
                    mesh.Box(m.Atlas, new Vector3(Cx + side * legX, PlateBottom / 2f, Cz + along * legZ), new Vector3(leg, PlateBottom, leg), Quaternion.identity,
                        wood, 0.25f, true);
                mesh.Box(m.Atlas, new Vector3(Cx + side * legX, 0.030f, Cz), new Vector3(0.011f, 0.012f, 2f * legZ - leg), Quaternion.identity, wood);
            }
            mesh.Plate(m.Atlas, new Vector2(Cx, Cz), new Vector2(0.118f, 0.065f), 0.012f, 2, 0.025f, 12, PlateBottom, PlateTop, wood, 0.25f);
        }

        // ---- 濾杯 ----

        /// <summary>濾杯外側的輪廓（半徑, 高度；吧台座標的高度）：底座、頸部、錐形的外壁、圓的杯緣。</summary>
        static void Dripper(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            var origin = new Vector3(Cx, 0f, Cz);
            float rimY = BaristaLayout.DripperRimY;
            // 從大孔的邊開始：底座的底面 → 底座的側面 → 底座的頂面 → 頸部 → 外壁 → 杯緣 → 杯口的平面 → 杯口下面一小段內壁（再下面被濾紙蓋住）
            var ceramic = new RefinedPourOverProfile()
                .To(0.011f, PlateTop)
                .To(0.050f, PlateTop)
                .To(0.050f, 0.186f)
                .To(0.031f, 0.186f)
                .To(0.0345f, 0.1925f)
                .To(0.0455f, BaristaLayout.DripperBedY)
                .To(0.06645f, 0.2601f)
                .Arc(0.0627f, rimY - 0.0035f, 0.004f, -20.8f, 90f, 3)
                .To(0.0600f, rimY + 0.0005f)
                .To(0.0600f, 0.258f);
            mesh.Lathe(m.Ceramic, origin, ceramic.Points, 28);

            // 耳朵：扁的環，從錐形的外壁繞出去，回到底座
            var path = new List<Vector3>();
            Vector2[] ear =
            {
                new Vector2(0.052f, 0.236f), new Vector2(0.066f, 0.2395f), new Vector2(0.0785f, 0.236f), new Vector2(0.0855f, 0.2255f),
                new Vector2(0.0855f, 0.2065f), new Vector2(0.079f, 0.1935f), new Vector2(0.065f, 0.1865f), new Vector2(0.047f, 0.1835f),
            };
            foreach (Vector2 p in ear) path.Add(new Vector3(Cx - p.x, p.y, Cz));
            mesh.Sweep(m.Ceramic, path, 0.0065f, 0.0032f, 6, Vector3.forward, false, false, default, 2);

            // 濾紙：貼著內壁（往裡 1.2 公釐），上緣比杯口高 1 公分、往外張；朝裡的那一面（由上往下走）和杯口以上朝外的那一面
            Rect paper = RefinedPourOverMaterials.CellUv(RefinedPourOverMaterials.Cell.Paper);
            var inside = new RefinedPourOverProfile()
                .To(0.0641f, rimY + 0.0095f)
                .To(0.0606f, rimY - 0.0002f)
                .To(0.0398f, BaristaLayout.DripperBedY)
                .To(0.0352f, 0.1975f)
                .To(0.0225f, 0.1905f)
                .To(0f, 0.1885f);
            mesh.Lathe(m.Atlas, origin, inside.Points, 20, paper);
            var outside = new RefinedPourOverProfile()
                .To(0.0609f, rimY + 0.0004f)
                .To(0.0644f, rimY + 0.0095f);
            mesh.Lathe(m.Atlas, origin, outside.Points, 20, paper);
        }

        /// <summary>
        /// 濾杯內側（濾紙）在高度 y（吧台座標）的半徑，粉床的範圍：粉床底（DripperBedY）約 4 公分、杯口 6 公分。
        /// 粉床的外觀照這個做，越高越寬但不會穿出濾杯。
        /// </summary>
        public static float PaperRadius(float y)
        {
            float t = Mathf.InverseLerp(BaristaLayout.DripperBedY, BaristaLayout.DripperRimY, y);
            return Mathf.Lerp(0.0398f, 0.0606f, t);
        }

        // ---- 壺座 ----

        static void KettleBase(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            Vector3 home = BaristaLayout.KettleHome;
            var origin = new Vector3(home.x, 0f, home.z);
            const float top = 0.012f;
            var profile = new RefinedPourOverProfile()
                .To(0.074f, 0f)
                .To(0.074f, top - 0.0045f)
                .Arc(0.0695f, top - 0.0045f, 0.0045f, 0f, 90f, 2)
                .To(0f, top);
            mesh.Lathe(m.Black, origin, profile.Points, 16);
            // 前面一個小小的指示燈（淺色的點）
            Rect light = RefinedPourOverMaterials.CellUv(RefinedPourOverMaterials.Cell.White);
            float z = home.z - 0.0742f;
            mesh.Quad(m.Atlas, new Vector3(home.x - 0.003f, 0.0035f, z), new Vector3(home.x - 0.003f, 0.0055f, z),
                new Vector3(home.x + 0.003f, 0.0055f, z), new Vector3(home.x + 0.003f, 0.0035f, z), Vector3.back, light);
        }
    }
}
