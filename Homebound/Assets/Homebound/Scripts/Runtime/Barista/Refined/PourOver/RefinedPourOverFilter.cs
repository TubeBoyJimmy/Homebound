using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 第八批 bar1：手沖的濾紙（攤平的扇形、折好的接縫、放進濾杯的錐形、錐形裡的濕粉）、一疊濾紙的底座、濾紙桶的精修外觀。
    /// 錐形照原本畫在濾杯裡的那一張（以前濾紙是濾杯外觀的一部分，現在是拿得起來的 <see cref="FilterPaper"/>）：貼著內壁、上緣比杯口高、往外張。
    /// 沒有文字和商標。
    /// </summary>
    internal static class RefinedPourOverFilter
    {
        static Rect Paper => RefinedPourOverMaterials.CellUv(RefinedPourOverMaterials.Cell.Paper);
        static Rect Grounds => RefinedPourOverMaterials.CellUv(RefinedPourOverMaterials.Cell.Grounds);

        /// <summary>攤平的濾紙（扇形：圓心在後、弧在前，左右張 80 度；兩層，所以有一點厚度）。原點在扇形外框的中心，底面貼著 y = 0。</summary>
        public static void Flat(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            List<Vector2> fan = FanOutline();
            mesh.FlatPolygon(m.Atlas, fan, 0.0016f, true, Paper);
            mesh.FlatPolygon(m.Atlas, fan, 0.0002f, false, Paper);
            Sides(mesh, m.Atlas, fan, 0.0002f, 0.0016f, Paper);
        }

        /// <summary>折好的那一道：沿著扇形一邊（左邊的直邊）往裡折了一條 1 公分寬的邊（壓出來的摺痕看得到）。</summary>
        public static void Crease(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            List<Vector2> fan = FanOutline();
            Vector2 apex = fan[0], end = fan[1];
            Vector2 along = (end - apex).normalized;
            Vector2 inward = new Vector2(along.y, -along.x);
            if (Vector2.Dot(inward, -apex) < 0f) inward = -inward;
            var strip = new List<Vector2> { apex + inward * 0.002f, end + inward * 0.002f, end + inward * 0.011f, apex + along * 0.01f + inward * 0.011f };
            mesh.FlatPolygon(m.Atlas, strip, 0.0026f, true, Paper);
            Sides(mesh, m.Atlas, strip, 0.0016f, 0.0026f, Paper);
        }

        static List<Vector2> FanOutline()
        {
            // 圓心（錐形的尖）在 z = −0.045，半徑 0.09，從 −40 度到 40 度（以 +Z 為 0）
            var points = new List<Vector2>();
            var apex = new Vector2(0f, -0.045f);
            points.Add(apex);
            const int steps = 10;
            for (int i = 0; i <= steps; i++)
            {
                float a = Mathf.Lerp(-40f, 40f, i / (float)steps) * Mathf.Deg2Rad;
                points.Add(apex + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * 0.09f);
            }
            // 從上面看要逆時針（從 +X 轉向 +Z）：上面是順時針就反過來
            float area = 0f;
            for (int i = 0; i < points.Count; i++)
            {
                Vector2 a = points[i], b = points[(i + 1) % points.Count];
                area += a.x * b.y - b.x * a.y;
            }
            if (area < 0f) points.Reverse();
            return points;
        }

        static void Sides(RefinedPourOverMesh mesh, Material material, IList<Vector2> outline, float y0, float y1, Rect uv)
        {
            for (int i = 0; i < outline.Count; i++)
            {
                Vector2 a = outline[i], b = outline[(i + 1) % outline.Count];
                Vector2 d = (b - a).normalized;
                var normal = new Vector3(d.y, 0f, -d.x);
                mesh.Quad(material, new Vector3(a.x, y0, a.y), new Vector3(b.x, y0, b.y), new Vector3(b.x, y1, b.y), new Vector3(a.x, y1, a.y), normal, uv);
                mesh.Quad(material, new Vector3(a.x, y1, a.y), new Vector3(b.x, y1, b.y), new Vector3(b.x, y0, b.y), new Vector3(a.x, y0, a.y), -normal, uv);
            }
        }

        /// <summary>放進濾杯的錐形：原點在濾杯杯口的中心；貼著內壁往下（往裡 1.2 公釐），上緣比杯口高 <see cref="BaristaLayout.FilterAboveRim"/>、往外張。裡外兩面。</summary>
        public static void Cone(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            float above = BaristaLayout.FilterAboveRim;
            float bed = BaristaLayout.DripperBedY - BaristaLayout.DripperRimY;
            var inside = new RefinedPourOverProfile()
                .To(0.0660f, above)
                .To(0.0606f, -0.0002f)
                .To(0.0398f, bed)
                .To(0.0352f, bed - 0.0075f)
                .To(0.0225f, bed - 0.0145f)
                .To(0f, bed - 0.0165f);
            mesh.Lathe(m.Atlas, Vector3.zero, inside.Points, 20, Paper);
            var outside = new RefinedPourOverProfile()
                .To(0.0609f, 0.0004f)
                .To(0.0664f, above);
            mesh.Lathe(m.Atlas, Vector3.zero, outside.Points, 20, Paper);
        }

        /// <summary>錐形裡的濕粉（拿起來的用過的濾紙）：一層深色、表面微微凹的粉。</summary>
        public static void UsedGrounds(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            float bed = BaristaLayout.DripperBedY - BaristaLayout.DripperRimY;
            var profile = new RefinedPourOverProfile()
                .To(0f, bed + 0.014f)
                .To(0.030f, bed + 0.017f)
                .To(0.0445f, bed + 0.021f)
                .To(0.0395f, bed - 0.002f);
            mesh.Lathe(m.Atlas, Vector3.zero, profile.Points, 18, Grounds);
        }

        /// <summary>
        /// 一疊濾紙的底座（深色的淺盤，上面疊著幾張攤平的濾紙；最上面那一張是功能零件的濾紙，放在這一疊上的時候它自己不畫，這裡畫）、
        /// 濾紙桶（深色的小桶）、兩本店長的筆記本（深色的架子和封面、米白的頁）。吧台座標；全部用拼貼貼圖的格子（一個材質）。
        /// </summary>
        public static void Stand(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            Rect dark = RefinedPourOverMaterials.CellUv(RefinedPourOverMaterials.Cell.Rubber);
            Rect wood = RefinedPourOverMaterials.CellUv(RefinedPourOverMaterials.Cell.WoodDark);
            Vector3 s = BaristaLayout.FilterStackBase;
            // 淺盤
            mesh.Box(m.Atlas, new Vector3(s.x, 0.002f, s.z), new Vector3(BaristaLayout.FilterFlatWidth + 0.016f, 0.004f, BaristaLayout.FilterFlatDepth + 0.016f), Quaternion.identity, dark);
            // 疊著的濾紙（一塊扇形的厚片；頂面就是最上面那一張）
            List<Vector2> fan = FanOutline();
            var lower = new List<Vector2>();
            foreach (Vector2 p in fan) lower.Add(new Vector2(p.x + s.x, p.y + s.z));
            float top = BaristaLayout.FilterStackHeight + 0.0016f;
            mesh.FlatPolygon(m.Atlas, lower, top, true, Paper);
            Sides(mesh, m.Atlas, lower, 0.004f, top, Paper);

            // 濾紙桶（深色的小桶，桶口一圈）：段數少一點（遠看是圓的就好）
            Vector3 b = BaristaLayout.FilterBin;
            float r = BaristaLayout.FilterBinRadius, h = BaristaLayout.FilterBinHeight;
            var body = new RefinedPourOverProfile()
                .To(0f, 0.002f).To(r - 0.004f, 0f).To(r, h - 0.006f).To(r + 0.002f, h).To(r - 0.005f, h).To(r - 0.005f, 0.012f).To(0f, 0.012f);
            mesh.Lathe(m.Atlas, new Vector3(b.x, 0f, b.z), body.Points, 14, dark);

            // 兩本店長的筆記本
            foreach (Vector3 slot in new[] { BaristaLayout.GuideStandStrada, BaristaLayout.GuideStandRight })
                foreach ((BarNotebookShape.Part part, Vector3 centre, Vector3 size, Quaternion rotation) in BarNotebookShape.Boxes(slot))
                    mesh.Box(m.Atlas, centre, size, rotation, part == BarNotebookShape.Part.Page ? Paper : part == BarNotebookShape.Part.Cover ? dark : wood);

            BackBar(mesh, m);
        }

        /// <summary>咖啡廳座標 → 吧台座標（吧台在咖啡廳裡的原點和朝向，CafeSpec.BarOrigin、BarYaw）。</summary>
        static Vector3 FromCafe(Vector3 cafe) => Quaternion.Inverse(Homebound.Runtime.Locations.CafeSpec.BarRotation) * (cafe - Homebound.Runtime.Locations.CafeSpec.BarOrigin);
        static Quaternion CafeAxes => Quaternion.Inverse(Homebound.Runtime.Locations.CafeSpec.BarRotation);

        /// <summary>
        /// 後吧台的備料（使用者第 6 點的擺設；位置照 CafeSpec 的「後吧台的備料」，同名的空物件在咖啡廳的 CafeSpec.BackBarGroupName 底下）：
        /// 牛奶冰箱的不鏽鋼門（淺灰）、橫向把手、門封和通風格子（黑），門後面兩瓶牛奶、布丁、三明治；冰桶（裡面是冰塊）和冰勺；可可粉罐（深棕色）、
        /// 量匙和攪拌匙；一疊工作用的盤子、蛋糕夾；木盤上的三個可頌；倒扣的冰飲玻璃杯（霧面）。
        /// 用拼貼貼圖的格子畫（和濾紙架同一個網格、同一個材質）：咖啡廳的繪製數量已經到上限，也不能動咖啡廳的大網格（晚上和開工前一模一樣的檢查）。
        /// 所以沒有金屬的反光、玻璃也不透明：可頌的玻璃罩這一段先不做（第三段做成會開的時候再加）。
        /// </summary>
        static void BackBar(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            Rect metal = RefinedPourOverMaterials.CellUv(RefinedPourOverMaterials.Cell.Marking);
            Rect white = RefinedPourOverMaterials.CellUv(RefinedPourOverMaterials.Cell.White);
            Rect dark = RefinedPourOverMaterials.CellUv(RefinedPourOverMaterials.Cell.Rubber);
            Rect brown = RefinedPourOverMaterials.CellUv(RefinedPourOverMaterials.Cell.BeanDark);
            Rect crust = RefinedPourOverMaterials.CellUv(RefinedPourOverMaterials.Cell.Grounds);
            Rect wood = RefinedPourOverMaterials.CellUv(RefinedPourOverMaterials.Cell.WoodDark);
            Rect cream = RefinedPourOverMaterials.CellUv(RefinedPourOverMaterials.Cell.Paper);
            Quaternion axes = CafeAxes;
            void Box(Vector3 cafeCentre, Vector3 cafeSize, Rect uv) => mesh.Box(m.Atlas, FromCafe(cafeCentre), cafeSize, axes, uv);
            void Cylinder(Vector3 cafeBase, float radius, float height, int segments, Rect uv)
                => mesh.Lathe(m.Atlas, FromCafe(cafeBase), new[] { new Vector2(0f, 0f), new Vector2(radius, 0f), new Vector2(radius, height), new Vector2(0f, height) }, segments, uv);

            // 牛奶冰箱：門（比櫃子的正面凸出 1–2.6 公分，蓋住原本那一格的木門和把手）、門封、橫向把手、下面的通風格子
            Vector3 door = Homebound.Runtime.Locations.CafeSpec.MilkFridgeDoor;
            float w = Homebound.Runtime.Locations.CafeSpec.MilkFridgeDoorWidth, h = Homebound.Runtime.Locations.CafeSpec.MilkFridgeDoorHeight;
            Box(door + new Vector3(-0.007f, 0f, 0f), new Vector3(0.026f, h, w), metal);
            Box(door + new Vector3(-0.0205f, 0f, 0f), new Vector3(0.002f, h + 0.006f, 0.008f), dark);
            Box(door + new Vector3(-0.05f, h / 2f - 0.07f, 0f), new Vector3(0.016f, 0.016f, w - 0.12f), metal);
            foreach (float z in new[] { -w / 2f + 0.07f, w / 2f - 0.07f })
                Box(door + new Vector3(-0.034f, h / 2f - 0.07f, z), new Vector3(0.03f, 0.012f, 0.012f), metal);
            Box(door + new Vector3(-0.021f, -h / 2f + 0.035f, 0f), new Vector3(0.002f, 0.03f, w - 0.10f), dark);
            Vector3[] items = Homebound.Runtime.Locations.CafeSpec.MilkFridgeItems;
            for (int i = 0; i < 2; i++)
            {
                Cylinder(items[i], 0.045f, 0.22f, 10, white);
                Cylinder(items[i] + Vector3.up * 0.22f, 0.018f, 0.03f, 8, metal);
            }
            Cylinder(items[2], 0.035f, 0.06f, 10, cream);
            Box(items[3] + Vector3.up * 0.045f, new Vector3(0.05f, 0.09f, 0.12f), cream);

            // 冰桶（蓋子往後掀開一點，裡面看得到冰塊）、冰勺
            Vector3 ice = Homebound.Runtime.Locations.CafeSpec.IceBin;
            Box(ice + new Vector3(0f, 0.08f, 0f), new Vector3(0.22f, 0.16f, 0.20f), metal);
            Box(ice + new Vector3(0f, 0.161f, 0f), new Vector3(0.19f, 0.004f, 0.17f), white);
            mesh.Box(m.Atlas, FromCafe(ice + new Vector3(0.105f, 0.20f, 0f)), new Vector3(0.012f, 0.10f, 0.21f), axes * Quaternion.Euler(0f, 0f, -18f), dark);
            Vector3 scoop = Homebound.Runtime.Locations.CafeSpec.IceScoop;
            Box(scoop + new Vector3(0f, 0.025f, 0f), new Vector3(0.07f, 0.05f, 0.08f), metal);
            Box(scoop + new Vector3(0f, 0.022f, -0.085f), new Vector3(0.02f, 0.02f, 0.09f), dark);

            // 可可粉罐（深棕色、沒有字）、量匙、攪拌匙（放在小盤上）
            Vector3 cocoa = Homebound.Runtime.Locations.CafeSpec.CocoaCanister;
            Cylinder(cocoa, 0.058f, 0.16f, 14, brown);
            Cylinder(cocoa + Vector3.up * 0.16f, 0.061f, 0.016f, 14, metal);
            Vector3 spoons = Homebound.Runtime.Locations.CafeSpec.CocoaSpoons;
            Box(spoons + new Vector3(0f, 0.004f, 0f), new Vector3(0.10f, 0.008f, 0.16f), dark);
            Cylinder(spoons + new Vector3(-0.02f, 0.009f, -0.04f), 0.018f, 0.008f, 10, metal);
            Box(spoons + new Vector3(-0.02f, 0.011f, 0.02f), new Vector3(0.008f, 0.004f, 0.08f), metal);
            Box(spoons + new Vector3(0.025f, 0.011f, 0.005f), new Vector3(0.006f, 0.004f, 0.13f), metal);

            // 一疊工作用的盤子（8 個）、蛋糕夾
            Vector3 plates = Homebound.Runtime.Locations.CafeSpec.WorkPlates;
            for (int i = 0; i < 8; i++) Cylinder(plates + Vector3.up * (0.001f + i * 0.009f), 0.10f, 0.007f, 18, white);
            Vector3 tongs = Homebound.Runtime.Locations.CafeSpec.CakeTongs;
            Box(tongs + new Vector3(-0.008f, 0.008f, 0f), new Vector3(0.006f, 0.006f, 0.18f), metal);
            Box(tongs + new Vector3(0.008f, 0.008f, 0f), new Vector3(0.006f, 0.006f, 0.18f), metal);
            Box(tongs + new Vector3(0f, 0.008f, -0.09f), new Vector3(0.03f, 0.006f, 0.012f), metal);

            // 木盤上的三個可頌（玻璃罩之後再加）
            Vector3 dome = Homebound.Runtime.Locations.CafeSpec.CroissantDome;
            Cylinder(dome, 0.12f, 0.016f, 18, wood);
            for (int i = 0; i < 3; i++)
                mesh.Box(m.Atlas, FromCafe(dome + new Vector3(-0.04f + i * 0.04f, 0.03f, (i - 1) * 0.035f)), new Vector3(0.09f, 0.03f, 0.04f),
                    axes * Quaternion.Euler(0f, 35f + i * 50f, 0f), crust);

            // 倒扣的冰飲玻璃杯（霧面）：瀝水架的前排
            Vector3 glasses = Homebound.Runtime.Locations.CafeSpec.IcedGlasses;
            for (int i = 0; i < 4; i++) Cylinder(glasses + new Vector3(-0.12f + i * 0.08f, 0f, -0.02f), 0.036f, 0.12f, 12, metal);
        }
    }
}
