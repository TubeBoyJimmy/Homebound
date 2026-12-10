using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 吧台第二輪 B 段的精修外觀（和義式那一半共用 <see cref="RefinedEspressoMesh"/>、<see cref="RefinedEspressoMaterials"/>，不多開材質）：
    /// 奶缸（350 ml 的不鏽鋼尖嘴壺，夾著一個圓形的溫度計：只有刻度和指針，沒有字）、Strada 的翼形蒸氣撥片、Leva 的蒸氣撥桿（會動的零件，從機身的網格拿出來）、
    /// 放蒸氣的白煙、熱水的水柱、牛奶冰箱的門（不鏽鋼門板、把手、內側的門架；下層的布丁和三明治只是外觀）、牛奶瓶（白色、沒有字）、
    /// 擦蒸氣管的濕毛巾、量匙、攪拌匙、卡布杯的杯碟和出杯位置旁邊的一疊杯碟。
    /// 每個方法畫在自己的座標裡（原點、方向見 <see cref="IMilkVisuals"/>）。
    /// </summary>
    internal static class RefinedMilkParts
    {
        static Vector2 V(float u, float v) => new Vector2(u, v);

        /// <summary>奶缸的壺身（不鏽鋼，下寬上窄的鐘形；壺口一圈捲邊）、壺嘴、握把、溫度計（不鏽鋼的外框、白色的錶面、刻度）。</summary>
        public static void Pitcher(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            float h = BaristaLayout.PitcherHeight, floor = BaristaLayout.PitcherFloorY;
            b.Use(m.Steel);
            b.Lathe(new[]
            {
                V(0f, 0f), V(0.034f, 0f), V(0.0395f, 0.004f), V(0.0400f, 0.030f), V(0.0385f, 0.070f), V(0.0368f, h - 0.004f), V(0.0378f, h),
                V(0.0360f, h), V(0.0352f, h - 0.004f), V(0.0368f, 0.070f), V(0.0383f, 0.030f), V(0.0380f, floor + 0.002f), V(0f, floor),
            }, 28);
            // 壺嘴：壺口往前拉出去的一小段（尖嘴）
            b.Tube(new[] { new Vector3(0f, h - 0.012f, 0.032f), new Vector3(0f, h - 0.002f, 0.046f), new Vector3(0f, h + 0.004f, 0.052f) }, 0.0065f, 10, false, true, false, 0.0035f);
            // 握把：壺身後面的 C 形
            b.Tube(RefinedEspressoMesh.Rounded(new[]
            {
                new Vector3(0f, h - 0.012f, -0.035f), new Vector3(0f, h - 0.010f, -0.062f), new Vector3(0f, 0.030f, -0.060f), new Vector3(0f, 0.024f, -0.038f),
            }, 0.012f, 5), 0.0042f, 8, false, false);
            // 溫度計：夾在 +X 側的壺口，錶面朝 −Z（掛在蒸氣管下時朝著操作的人）；探針伸進壺裡
            Vector3 dial = ThermometerCentre;
            b.Tube(new[] { dial + new Vector3(-0.004f, -0.012f, 0.006f), new Vector3(dial.x - 0.006f, 0.012f, 0.006f) }, 0.0018f, 6, true, true);
            b.Push(dial + new Vector3(0f, 0f, 0.002f), Quaternion.FromToRotation(Vector3.up, Vector3.back));
            b.Lathe(new[] { V(0f, -0.006f), V(0.0175f, -0.006f), V(0.0185f, -0.003f), V(0.0185f, 0.001f), V(0.0165f, 0.0015f), V(0.0160f, 0f) }, 22);
            b.Pop();
            // 刻度：每 10 度一條（不鏽鋼的細條），拿鐵「很棒」的 55–65 °C 那一段兩端長一點
            for (int i = 0; i <= 10; i++)
            {
                float c = i * 10f;
                float a = (-135f + c / 100f * 270f) * Mathf.Deg2Rad;
                bool mark = c >= 50f && c <= 70f;
                float r0 = mark ? 0.0095f : 0.0115f, r1 = 0.0145f;
                Vector3 dir = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
                Vector3 mid = dial + dir * ((r0 + r1) / 2f) + new Vector3(0f, 0f, -0.0012f);
                b.Box(mid, new Vector3(0.0011f, r1 - r0, 0.0008f), Quaternion.FromToRotation(Vector3.up, dir));
            }
            b.Use(m.Ceramic);
            b.Disc(dial + new Vector3(0f, 0f, -0.0003f), Vector3.back, 0.0160f, 22);
        }

        /// <summary>溫度計錶面的中心（奶缸的座標）。</summary>
        public static readonly Vector3 ThermometerCentre = new Vector3(BaristaLayout.PitcherRadius - 0.002f, BaristaLayout.PitcherHeight + 0.014f, -0.004f);

        /// <summary>溫度計的指針：原點在錶面的中心，指向 +Y（角度 0），轉的時候繞 −Z。</summary>
        public static void Needle(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            b.Use(m.Black);
            b.Box(new Vector3(0f, 0.005f, -0.0016f), new Vector3(0.0014f, 0.013f, 0.0008f));
            b.Disc(new Vector3(0f, 0f, -0.0018f), Vector3.back, 0.0022f, 10);
        }

        /// <summary>奶缸裡的液面：只有頂面（y = 1），功能零件改 localScale.y。</summary>
        public static void PitcherMilk(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            b.Use(m.Ceramic);
            b.Disc(new Vector3(0f, 1f, 0f), Vector3.up, 0.0365f, 24);
        }

        /// <summary>冒熱氣：壺口上方幾團淡淡的白煙（半透明，不投影子）。</summary>
        public static void Puff(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            b.Use(m.Hopper);
            b.Sphere(new Vector3(0.008f, 0.012f, 0f), 0.012f, 10, 6);
            b.Sphere(new Vector3(-0.010f, 0.026f, 0.006f), 0.010f, 10, 6);
            b.Sphere(new Vector3(0.002f, 0.042f, -0.006f), 0.008f, 10, 6);
        }

        /// <summary>倒出去的牛奶柱（往下長，y 0 到 −1）。</summary>
        public static void MilkStream(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            b.Use(m.Ceramic);
            b.Tube(new[] { Vector3.zero, Vector3.down }, 0.0042f, 8, false, false);
        }

        /// <summary>熱水的水柱（半透明、細）：往下長，y 0 到 −1。</summary>
        public static void WaterStream(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            b.Use(m.Hopper);
            b.Tube(new[] { Vector3.zero, Vector3.down }, 0.0032f, 8, false, false);
        }

        /// <summary>放蒸氣的白煙：管口下面一團往下噴、往外散的白煙（半透明）。</summary>
        public static void Plume(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            b.Use(m.Hopper);
            b.Sphere(new Vector3(0f, -0.018f, 0f), 0.010f, 10, 6);
            b.Sphere(new Vector3(0.006f, -0.036f, 0.004f), 0.015f, 10, 6);
            b.Sphere(new Vector3(-0.008f, -0.055f, -0.004f), 0.019f, 10, 6);
        }

        /// <summary>Strada 頂上的翼形蒸氣撥片（鍍鉻）：從轉軸往外伸出去的一片翼，根部一個小軸座。原點在轉軸（撥片的厚度中間）。</summary>
        public static void StradaWing(RefinedEspressoMesh b, RefinedEspressoMaterials m, float side)
        {
            b.Use(m.Chrome);
            // 外形和第二輪照照片做的一樣（以前併在機身的網格裡；現在會轉，拿出來自己一個）
            Vector2[] plate = { V(-0.002f, 0.027f), V(0.094f, 0.015f), V(0.094f, -0.009f), V(-0.002f, -0.027f) };
            var outline = new List<Vector2>();
            foreach (Vector2 p in plate) outline.Add(new Vector2(side * p.x, p.y));
            b.Prism(outline, Vector3.right, Vector3.forward, Vector3.up, -0.0055f, 0.0055f);
            b.Push(new Vector3(0f, -0.0035f, 0f));
            b.Lathe(new[] { V(0.012f, 0f), V(0.012f, 0.004f), V(0.009f, 0.008f), V(0f, 0.008f) }, 14);
            b.Pop();
        }

        /// <summary>Leva 頂面的蒸氣撥桿：一支支架從轉軸往上，接到黑色的橫向圓柱握把（全部黑色，少一個 Renderer）。原點在轉軸。</summary>
        public static void LevaLever(RefinedEspressoMesh b, RefinedEspressoMaterials m, float side)
        {
            b.Use(m.Black);
            Vector3 handle = BaristaLayout.LevaSteamLeverHandle(side);
            b.Tube(new[] { Vector3.zero, new Vector3(0f, 0.032f, -0.008f), new Vector3(side * 0.012f, handle.y, handle.z) }, 0.0045f, 10, false, false);
            b.Push(handle, Quaternion.FromToRotation(Vector3.up, Vector3.right));
            const float half = 0.0465f;
            b.Lathe(new[] { V(0f, -half), V(0.0135f, -half), V(0.0160f, -half + 0.004f), V(0.0160f, half - 0.004f), V(0.0135f, half), V(0f, half) }, 18);
            b.Pop();
        }

        /// <summary>牛奶冰箱的門（鉸鏈在原點、門往 −X、正面朝 +Z）：不鏽鋼門板、橫向把手，內側白色的內襯、門架，下層的布丁和三明治（外觀）。</summary>
        public static void FridgeDoor(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            float w = BaristaLayout.FridgeDoorWidth, h = BaristaLayout.FridgeDoorHeight, t = BaristaLayout.FridgeDoorThickness;
            b.Use(m.Steel);
            b.Box(new Vector3(-w / 2f, 0f, 0f), new Vector3(w - 0.002f, h, t));
            // 橫向把手：兩個腳把一根方管架在門板前面
            float hy = h / 2f - 0.07f;
            b.Box(new Vector3(-w / 2f, hy, t / 2f + 0.034f), new Vector3(w - 0.12f, 0.016f, 0.016f));
            foreach (float x in new[] { -0.07f, -w + 0.07f })
                b.Box(new Vector3(x, hy, t / 2f + 0.017f), new Vector3(0.012f, 0.012f, 0.034f));
            // 門架：牛奶瓶那一層（不鏽鋼的托板和前緣的擋條）、下層
            foreach (float y in new[] { 0.014f, -0.27f })
            {
                b.Box(new Vector3(-w / 2f, y, -t / 2f - 0.058f), new Vector3(w - 0.07f, 0.008f, 0.116f));
                b.Box(new Vector3(-w / 2f, y + 0.035f, -t / 2f - 0.114f), new Vector3(w - 0.07f, 0.008f, 0.004f));
            }
            b.Use(m.Ceramic);
            b.Box(new Vector3(-w / 2f, 0f, -t / 2f - 0.0015f), new Vector3(w - 0.05f, h - 0.05f, 0.003f));
            // 下層：布丁（杯子）、包好的三明治（三角形的盒子）
            b.Push(new Vector3(-0.15f, -0.266f, -t / 2f - 0.058f));
            b.Lathe(new[] { V(0f, 0f), V(0.028f, 0f), V(0.034f, 0.052f), V(0.036f, 0.056f), V(0f, 0.056f) }, 14);
            b.Pop();
            b.Box(new Vector3(-0.33f, -0.22f, -t / 2f - 0.058f), new Vector3(0.13f, 0.085f, 0.055f));
        }

        /// <summary>牛奶瓶：白色、沒有字，圓肩、瓶口一個蓋子。原點在瓶底中心。</summary>
        public static void Bottle(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            float r = BaristaLayout.MilkBottleRadius, h = BaristaLayout.MilkBottleHeight;
            b.Use(m.Ceramic);
            b.Lathe(new[]
            {
                V(0f, 0f), V(r - 0.004f, 0f), V(r, 0.004f), V(r, h * 0.66f), V(r * 0.80f, h * 0.80f), V(0.017f, h * 0.88f), V(0.017f, h - 0.012f),
                V(0.019f, h - 0.012f), V(0.019f, h), V(0f, h),
            }, 18);
        }

        /// <summary>擦蒸氣管的濕毛巾（黑色，摺兩層；和以前併在敲渣桶網格裡的擺設同一個樣子）。原點在底面的中心。</summary>
        public static void Towel(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            Vector3 s = BaristaLayout.SteamTowelSize;
            b.Use(m.Black);
            b.Box(new Vector3(0f, s.y * 0.36f, 0f), new Vector3(s.x, s.y * 0.72f, s.z));
            b.Box(new Vector3(-0.004f, s.y * 0.86f, 0.003f), new Vector3(s.x - 0.009f, s.y * 0.28f, s.z - 0.01f));
        }

        /// <summary>量匙（不鏽鋼）：半球形的碗、往 −Z 的握柄。原點在碗的中心。</summary>
        public static void Scoop(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            b.Use(m.Steel);
            b.Lathe(new[] { V(0f, -0.012f), V(0.010f, -0.010f), V(0.016f, -0.004f), V(0.0185f, 0.004f), V(0.0175f, 0.004f), V(0.0150f, -0.003f), V(0.009f, -0.008f), V(0f, -0.010f) }, 16);
            b.Box(new Vector3(0f, 0.004f, -0.062f), new Vector3(0.010f, 0.003f, 0.090f));
        }

        /// <summary>量匙裡的一匙可可粉（深棕色的小丘）。</summary>
        public static void ScoopPowder(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            b.Use(m.Coffee);
            b.Lathe(new[] { V(0f, 0.009f), V(0.010f, 0.007f), V(0.0165f, 0.002f), V(0.0165f, 0.0f), V(0f, 0.0f) }, 14);
        }

        /// <summary>攪拌匙（不鏽鋼、細長）：原點在匙尖，握柄往 +Y。</summary>
        public static void Spoon(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            b.Use(m.Steel);
            b.Box(new Vector3(0f, 0.012f, 0f), new Vector3(0.012f, 0.024f, 0.0025f));
            b.Box(new Vector3(0f, 0.082f, 0f), new Vector3(0.005f, 0.120f, 0.0025f));
        }

        /// <summary>卡布杯的杯碟（白瓷：圈足、往外斜上去的碟面、圓邊、中間放杯子的凹槽）。原點在杯碟底的中心。</summary>
        public static void Saucer(RefinedEspressoMesh b, RefinedEspressoMaterials m, Vector3 at, int segments)
        {
            float sr = BaristaLayout.CappuccinoSaucerRadius, sh = BaristaLayout.CappuccinoSaucerHeight;
            b.Use(m.Ceramic);
            b.Push(at);
            b.Lathe(new[]
            {
                V(0f, 0.0008f), V(0.040f, 0.0008f), V(0.046f, 0f), V(sr - 0.004f, sh - 0.0015f), V(sr, sh - 0.0005f),
                V(sr - 0.006f, sh - 0.0012f), V(0.0255f, 0.0038f), V(0f, 0.0038f),
            }, segments);
            b.Pop();
        }

        /// <summary>出杯位置旁邊的一疊杯碟（吧台座標；併在出杯的杯墊的網格裡）。</summary>
        public static void SaucerStack(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            Vector3 s = BaristaLayout.SaucerStack;
            for (int i = 0; i < BaristaLayout.SaucerStackCount; i++)
                Saucer(b, m, new Vector3(s.x, i * (BaristaLayout.CappuccinoSaucerHeight - 0.003f), s.z), 18);
        }
    }
}
