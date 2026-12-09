using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 手沖用的工具的精修外形（DESIGN.md §5 M5 第五批）：細口壺、下壺、馬克杯、豆杯、接粉杯，和濾杯裡的粉床。
    /// 每個工具的原點在杯底（壺底）的中心；握把都在 −Z 那一側（放好時朝著操作的人），壺嘴、杯嘴朝 +Z。
    /// 「裡面的東西」（液面、豆子、粉、粉床、水柱）是另外的網格，掛在支點底下，佔 y = 0 到 1（水柱是 0 到 −1）；
    /// 功能零件只改支點的 localScale.y（公尺），所以它們的寬度是固定的，高度跟著縮放。
    /// </summary>
    public static class RefinedPourOverTools
    {
        /// <summary>各容器裡面的底（支點的高度）。</summary>
        public const float ServerInnerBottom = 0.0065f;
        public const float MugInnerBottom = 0.009f;
        public const float BeanCupInnerBottom = 0.0028f;
        public const float CatchCupInnerBottom = 0.0028f;

        // ---- 細口壺 ----

        /// <summary>
        /// 細口壺：不鏽鋼的壺身（下寬上窄、圓肩），微微拱起的蓋子＋木頭的小把手；細長的鵝頸壺嘴從壺身的下緣往前、往上彎，
        /// 到頂上往前、尖端往下（出水口在 <see cref="BaristaLayout.KettleSpoutTip"/>，壺嘴最前端離它不到 2 公釐）；後面是木頭的握把。
        /// </summary>
        public static void Kettle(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            var body = new RefinedPourOverProfile()
                .To(0f, 0f)
                .To(0.054f, 0f)
                .Arc(0.054f, 0.0045f, 0.0045f, -90f, 0f, 3)
                .To(0.0606f, 0.014f)
                .To(0.0612f, 0.030f)
                .To(0.0592f, 0.058f)
                .To(0.0545f, 0.085f)
                .To(0.0478f, 0.104f)
                .To(0.0425f, 0.1165f)
                .To(0.0405f, 0.1215f)
                .To(0.0412f, 0.1245f)
                .To(0.0402f, 0.1262f)
                .To(0.0388f, 0.1252f)
                .To(0.0386f, 0.1205f);
            mesh.Lathe(m.Steel, Vector3.zero, body.Points, 40, RefinedPourOverMaterials.FullUv);
            var lid = new RefinedPourOverProfile()
                .To(0.0378f, 0.1195f)
                .To(0.0380f, 0.1250f)
                .To(0.0374f, 0.1268f)
                .To(0.0330f, 0.1300f)
                .To(0.0220f, 0.1328f)
                .To(0.0100f, 0.1338f)
                .To(0f, 0.1340f);
            mesh.Lathe(m.Steel, Vector3.zero, lid.Points, 40, RefinedPourOverMaterials.FullUv);
            var knob = new RefinedPourOverProfile()
                .To(0.0068f, 0.1336f)
                .To(0.0072f, 0.1385f)
                .To(0.0098f, 0.1432f)
                .To(0.0094f, 0.1478f)
                .To(0.0062f, 0.1500f)
                .To(0f, 0.1503f);
            mesh.Lathe(m.Atlas, Vector3.zero, knob.Points, 16, RefinedPourOverMaterials.WoodUv);

            // 鵝頸壺嘴：從壺身裡面開始，越往前越細
            Vector3 tip = BaristaLayout.KettleSpoutTip;
            Vector3[] spout =
            {
                new Vector3(0f, 0.018f, 0.046f), new Vector3(0f, 0.020f, 0.064f), new Vector3(0f, 0.027f, 0.083f), new Vector3(0f, 0.042f, 0.099f),
                new Vector3(0f, 0.063f, 0.110f), new Vector3(0f, 0.088f, 0.117f), new Vector3(0f, 0.108f, 0.124f), new Vector3(0f, 0.122f, 0.134f),
                new Vector3(0f, 0.1305f, 0.146f), new Vector3(0f, 0.1335f, 0.157f), new Vector3(0f, 0.1328f, 0.1645f), tip,
            };
            float[] spoutRadius = { 0.0068f, 0.0064f, 0.0059f, 0.0054f, 0.0049f, 0.0044f, 0.0039f, 0.0034f, 0.0029f, 0.0024f, 0.0021f, 0.0018f };
            mesh.Sweep(m.Steel, spout, spoutRadius, spoutRadius, 10, Vector3.right, false, true, RefinedPourOverMaterials.FullUv, 2);

            // 握把：木頭，從壺身的上緣繞到下緣（手握的地方大約在 (0, 0.075, −0.085)）
            Vector3[] handle =
            {
                new Vector3(0f, 0.112f, -0.040f), new Vector3(0f, 0.120f, -0.056f), new Vector3(0f, 0.119f, -0.075f), new Vector3(0f, 0.108f, -0.089f),
                new Vector3(0f, 0.088f, -0.095f), new Vector3(0f, 0.064f, -0.095f), new Vector3(0f, 0.044f, -0.089f), new Vector3(0f, 0.032f, -0.078f),
                new Vector3(0f, 0.026f, -0.064f), new Vector3(0f, 0.024f, -0.054f),
            };
            float[] width = { 0.0050f, 0.0056f, 0.0062f, 0.0062f, 0.0062f, 0.0062f, 0.0062f, 0.0060f, 0.0055f, 0.0050f };
            float[] depth = { 0.0060f, 0.0072f, 0.0085f, 0.0085f, 0.0085f, 0.0085f, 0.0085f, 0.0080f, 0.0070f, 0.0060f };
            mesh.Sweep(m.Atlas, handle, width, depth, 10, Vector3.right, false, false, RefinedPourOverMaterials.WoodUv, 2);
        }

        /// <summary>水柱：一條細細的水，頂端在支點、往下長（y = 0 到 −1），越往下越細一點。</summary>
        public static void KettleStream(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            mesh.Lathe(m.Water, Vector3.zero, new[] { new Vector2(0.0016f, -1f), new Vector2(0.0024f, 0f) }, 8);
        }

        // ---- 下壺 ----

        /// <summary>
        /// 下壺：透明的玻璃壺（圓柱形、上緣微微收、捲邊），+Z 那邊有一個捏出來的壺嘴，−Z 那邊是玻璃的握把（手握的地方大約在 (0, 0.05, −0.08)）。
        /// 內壁比外壁小 2.5 公釐；裡面的底在 <see cref="ServerInnerBottom"/>。
        /// </summary>
        public static void Server(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            var glass = new RefinedPourOverProfile()
                .To(0f, 0f)
                .To(0.044f, 0f)
                .Arc(0.044f, 0.004f, 0.004f, -90f, 0f, 3)
                .To(0.0495f, 0.020f)
                .To(0.0495f, 0.070f)
                .To(0.0482f, 0.094f)
                .To(0.0470f, 0.1050f)
                .To(0.0472f, 0.1085f)
                .To(0.0462f, 0.1100f)
                .To(0.0450f, 0.1093f)
                .To(0.0448f, 0.1050f)
                .To(0.0457f, 0.094f)
                .To(0.0470f, 0.070f)
                .To(0.0470f, 0.0085f)
                .Arc(0.0450f, 0.0085f, 0.002f, 0f, -90f, 2)
                .To(0f, ServerInnerBottom);
            mesh.Lathe(m.Glass, Vector3.zero, glass.Points, 32, default, RefinedPourOverMesh.Mapping.Around, 0.05f, Lip(0.094f, 0.110f, 0.005f, 0.0025f));
            Vector3[] handle =
            {
                new Vector3(0f, 0.094f, -0.044f), new Vector3(0f, 0.099f, -0.060f), new Vector3(0f, 0.093f, -0.074f), new Vector3(0f, 0.078f, -0.0815f),
                new Vector3(0f, 0.058f, -0.0825f), new Vector3(0f, 0.040f, -0.078f), new Vector3(0f, 0.028f, -0.066f), new Vector3(0f, 0.024f, -0.047f),
            };
            mesh.Sweep(m.Glass, handle, 0.0042f, 0.0042f, 8, Vector3.right, false, false, default, 2);
        }

        /// <summary>下壺裡的咖啡：比內壁小一點的圓柱（玻璃看得到側面和底）。</summary>
        public static void ServerLiquid(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            mesh.Lathe(m.Coffee, Vector3.zero, new[] { new Vector2(0f, 0f), new Vector2(0.0445f, 0f), new Vector2(0.0445f, 1f), new Vector2(0f, 1f) }, 32);
        }

        /// <summary>杯口的嘴：+Z 那一邊、從高度 from 到 to 之間的點往外推 outward、往上抬 rise（越靠杯口越多）。</summary>
        static System.Func<float, Vector3, Vector3> Lip(float from, float to, float outward, float rise)
        {
            return (angle, p) =>
            {
                float w = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(angle - Mathf.PI / 2f)), 10f);
                float s = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, p.y));
                float k = w * s;
                if (k <= 0f) return p;
                var radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                return p + radial * (outward * k) + Vector3.up * (rise * k);
            };
        }

        // ---- 馬克杯 ----

        /// <summary>馬克杯：厚瓷、直筒、杯底有一圈腳，杯緣圓的；−Z 那邊一個耳朵（手握的地方大約在 (0, 0.04, −0.075)）。內壁是直的，液面照著它。</summary>
        public static void Mug(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            float rimY = BaristaLayout.MugHeight - 0.0022f;
            var ceramic = new RefinedPourOverProfile()
                .To(0f, 0.0025f)
                .To(0.030f, 0.0025f)
                .To(0.032f, 0f)
                .To(0.036f, 0f)
                .Arc(0.036f, 0.004f, 0.004f, -90f, 0f, 2)
                .To(0.040f, rimY)
                .Arc(0.0378f, rimY, 0.0022f, 0f, 180f, 4)
                .To(0.0356f, 0.012f)
                .Arc(0.0326f, 0.012f, 0.003f, 0f, -90f, 2)
                .To(0f, MugInnerBottom);
            mesh.Lathe(m.Ceramic, Vector3.zero, ceramic.Points, 36);
            Vector3[] handle =
            {
                new Vector3(0f, 0.071f, -0.036f), new Vector3(0f, 0.0745f, -0.050f), new Vector3(0f, 0.069f, -0.0635f), new Vector3(0f, 0.055f, -0.0705f),
                new Vector3(0f, 0.038f, -0.069f), new Vector3(0f, 0.026f, -0.060f), new Vector3(0f, 0.021f, -0.047f), new Vector3(0f, 0.020f, -0.036f),
            };
            mesh.Sweep(m.Ceramic, handle, 0.0055f, 0.0036f, 8, Vector3.right, false, false, default, 2);
        }

        public static void MugLiquid(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            mesh.Lathe(m.Coffee, Vector3.zero, new[] { new Vector2(0.0350f, 0f), new Vector2(0.0350f, 1f), new Vector2(0f, 1f) }, 28);
        }

        // ---- 豆杯 ----

        /// <summary>豆杯：不鏽鋼的小量杯（直筒、捲邊），−Z 那邊一條扁的不鏽鋼握把（手握的地方大約在 (0, 0.03, −0.07)）。</summary>
        public static void BeanCup(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            var steel = new RefinedPourOverProfile()
                .To(0f, 0f)
                .To(0.0325f, 0f)
                .Arc(0.0325f, 0.0025f, 0.0025f, -90f, 0f, 2)
                .To(0.035f, 0.0583f)
                .To(0.0353f, 0.0594f)
                .To(0.0345f, 0.0601f)
                .To(0.0338f, 0.0592f)
                .To(0.0338f, 0.0045f)
                .To(0.0318f, BeanCupInnerBottom)
                .To(0f, BeanCupInnerBottom);
            mesh.Lathe(m.Steel, Vector3.zero, steel.Points, 32, RefinedPourOverMaterials.FullUv);
            Vector3[] handle =
            {
                new Vector3(0f, 0.050f, -0.032f), new Vector3(0f, 0.053f, -0.046f), new Vector3(0f, 0.048f, -0.059f), new Vector3(0f, 0.036f, -0.066f),
                new Vector3(0f, 0.022f, -0.062f), new Vector3(0f, 0.014f, -0.050f), new Vector3(0f, 0.012f, -0.033f),
            };
            mesh.Sweep(m.Steel, handle, 0.0055f, 0.0014f, 6, Vector3.right, false, false, RefinedPourOverMaterials.FullUv, 2);
        }

        /// <summary>
        /// 豆杯裡的豆子：一個圓柱（側面是豆子的深棕色），頂上微微隆起、貼一層「從上面看的豆子」，再放幾顆凸起來的豆子（便宜的小半橢球）。
        /// 佔 y = 0 到 1（最高的那一顆豆子的頂剛好在 1）。
        /// </summary>
        public static void Beans(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            const float radius = 0.0332f, shoulder = 0.88f, crown = 0.925f;
            mesh.Lathe(m.Atlas, Vector3.zero, new[] { new Vector2(radius, 0f), new Vector2(radius, shoulder) }, 28,
                RefinedPourOverMaterials.CellUv(RefinedPourOverMaterials.Cell.BeanDark));
            var top = new[] { new Vector2(radius, shoulder), new Vector2(0.024f, 0.905f), new Vector2(0.012f, 0.920f), new Vector2(0f, crown) };
            mesh.Lathe(m.Atlas, Vector3.zero, top, 28, RefinedPourOverMaterials.BeansUv, RefinedPourOverMesh.Mapping.TopDown, radius);

            // 凸起來的豆子：固定的位置和方向（每個豆杯一樣），每顆是 6 段的小半橢球
            Vector3[] beans =
            {
                new Vector3(0.004f, 0f, 0.003f), new Vector3(-0.012f, 0f, 0.008f), new Vector3(0.015f, 0f, -0.006f), new Vector3(-0.006f, 0f, -0.016f),
                new Vector3(0.010f, 0f, 0.017f), new Vector3(-0.019f, 0f, -0.004f), new Vector3(0.021f, 0f, 0.009f), new Vector3(0.002f, 0f, -0.024f),
                new Vector3(-0.015f, 0f, 0.020f),
            };
            float[] turn = { 20f, 110f, 65f, 160f, 35f, 95f, 140f, 5f, 75f };
            var dome = new[] { new Vector2(1f, 0f), new Vector2(0.87f, 0.5f), new Vector2(0.5f, 0.87f), new Vector2(0f, 1f) };
            Rect bean = RefinedPourOverMaterials.CellUv(RefinedPourOverMaterials.Cell.Bean);
            const float rise = 0.075f, sink = 0.012f;
            // 每顆豆子的底稍微埋進隆起的頂面；最高的那一顆的頂剛好在 y = 1
            float highest = 0f;
            foreach (Vector3 b in beans) highest = Mathf.Max(highest, Mathf.Lerp(crown, shoulder, new Vector2(b.x, b.z).magnitude / radius) - sink + rise);
            float lift = 1f - highest;
            for (int i = 0; i < beans.Length; i++)
            {
                float r = new Vector2(beans[i].x, beans[i].z).magnitude;
                float y = Mathf.Lerp(crown, shoulder, r / radius) - sink + lift;
                mesh.Frame = Matrix4x4.TRS(new Vector3(beans[i].x, y, beans[i].z), Quaternion.Euler(0f, turn[i], 0f), new Vector3(0.0048f, rise, 0.0033f));
                mesh.Lathe(m.Atlas, Vector3.zero, dome, 6, bean);
            }
            mesh.ResetFrame();
        }

        // ---- 接粉杯 ----

        /// <summary>接粉杯：不鏽鋼（直筒、捲邊），+Z 那邊一個倒粉的嘴，−Z 那邊一條扁的不鏽鋼握把（手握的地方大約在 (0, 0.03, −0.07)）。</summary>
        public static void CatchCup(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            var steel = new RefinedPourOverProfile()
                .To(0f, 0f)
                .To(0.0375f, 0f)
                .Arc(0.0375f, 0.0025f, 0.0025f, -90f, 0f, 2)
                .To(0.040f, 0.0683f)
                .To(0.0403f, 0.0694f)
                .To(0.0395f, 0.0701f)
                .To(0.0388f, 0.0692f)
                .To(0.0388f, 0.0045f)
                .To(0.0368f, CatchCupInnerBottom)
                .To(0f, CatchCupInnerBottom);
            mesh.Lathe(m.Steel, Vector3.zero, steel.Points, 32, RefinedPourOverMaterials.FullUv, RefinedPourOverMesh.Mapping.Around, 0.05f, Lip(0.056f, 0.0701f, 0.0045f, 0.0015f));
            Vector3[] handle =
            {
                new Vector3(0f, 0.060f, -0.037f), new Vector3(0f, 0.063f, -0.052f), new Vector3(0f, 0.057f, -0.065f), new Vector3(0f, 0.043f, -0.072f),
                new Vector3(0f, 0.027f, -0.068f), new Vector3(0f, 0.017f, -0.055f), new Vector3(0f, 0.015f, -0.037f),
            };
            mesh.Sweep(m.Steel, handle, 0.006f, 0.0015f, 6, Vector3.right, false, false, RefinedPourOverMaterials.FullUv, 2);
        }

        /// <summary>接粉杯裡的粉：圓柱（側面是粉的顏色），頂上堆成一個小丘（磨豆機出來的粉會堆起來），貼粉的顆粒。</summary>
        public static void Grounds(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            const float radius = 0.0382f;
            mesh.Lathe(m.Atlas, Vector3.zero, new[] { new Vector2(radius, 0f), new Vector2(radius, 0.80f) }, 28,
                RefinedPourOverMaterials.CellUv(RefinedPourOverMaterials.Cell.Grounds));
            var mound = new[] { new Vector2(radius, 0.80f), new Vector2(0.028f, 0.87f), new Vector2(0.015f, 0.94f), new Vector2(0.004f, 0.99f), new Vector2(0f, 1f) };
            mesh.Lathe(m.Atlas, Vector3.zero, mound, 28, RefinedPourOverMaterials.GroundsUv, RefinedPourOverMesh.Mapping.TopDown, radius);
        }

        // ---- 濾杯裡的粉床 ----

        /// <summary>
        /// 粉床：底在支點（粉床底的中心），往上越寬（照濾紙的斜度：在「15 g 粉」左右的高度剛好貼著濾紙，更高的時候比濾紙窄一點，不會穿出濾杯），
        /// 頂上微微隆起，貼粉的顆粒。
        /// </summary>
        public static void Bed(RefinedPourOverMesh mesh, RefinedPourOverMaterials m)
        {
            const float match = 0.018f, shoulder = 0.97f;
            float bottom = RefinedPourOverStand.PaperRadius(BaristaLayout.DripperBedY) - 0.0004f;
            float top = RefinedPourOverStand.PaperRadius(BaristaLayout.DripperBedY + match * shoulder) - 0.0004f;
            mesh.Lathe(m.Atlas, Vector3.zero, new[] { new Vector2(bottom, 0f), new Vector2(top, shoulder) }, 28,
                RefinedPourOverMaterials.CellUv(RefinedPourOverMaterials.Cell.Grounds));
            var dome = new[] { new Vector2(top, shoulder), new Vector2(0.030f, 0.99f), new Vector2(0.012f, 0.998f), new Vector2(0f, 1f) };
            mesh.Lathe(m.Atlas, Vector3.zero, dome, 28, RefinedPourOverMaterials.GroundsUv, RefinedPourOverMesh.Mapping.TopDown, top);
        }
    }
}
