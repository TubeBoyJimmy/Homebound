using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 兩台義式咖啡機共用的零件（精修外觀）：滴水盤、蒸氣管和閥門的旋鈕、熱水出口、顯示器後面的螢幕面板、壓力錶、主開關。
    /// 座標都是吧台座標（見 <see cref="BaristaLayout"/>）；器材的正面朝 −Z。
    /// </summary>
    internal static class RefinedEspressoParts
    {
        /// <summary>沖煮頭的秒數、克數顯示一位數的高度（<see cref="BarBench"/> 建顯示器時用的數字）：面板照它的大小做。</summary>
        public const float GroupDigitHeight = 0.018f;

        /// <summary>
        /// 滴水盤：x 從 x0 到 x1、前緣在 zFront、往後伸到機身下面的 zBack；頂面（格柵的頂）剛好在 <see cref="BaristaLayout.TrayY"/>，
        /// 所以杯子放上去是平的。格柵是一排沿著 Z 的細條，條和條之間看得到深色的盤底。
        /// </summary>
        public static void DripTray(RefinedEspressoMesh b, RefinedEspressoMaterials m, float x0, float x1, float zFront, float zBack)
        {
            const float top = BaristaLayout.TrayY;
            const float bottom = top - 0.042f;
            const float wall = 0.008f;
            const float barDepth = 0.008f;
            float xm = (x0 + x1) / 2f;
            b.Use(m.Steel);
            // 前面和左右兩面的外殼（頂和格柵齊平）
            b.Box(new Vector3(xm, (top + bottom) / 2f, zFront + wall / 2f), new Vector3(x1 - x0, top - bottom, wall),
                RefinedEspressoMesh.Faces.All & ~RefinedEspressoMesh.Faces.PosZ);
            foreach (float x in new[] { x0 + wall / 2f, x1 - wall / 2f })
                b.Box(new Vector3(x, (top + bottom) / 2f, (zFront + wall + zBack) / 2f), new Vector3(wall, top - bottom, zBack - zFront - wall),
                    RefinedEspressoMesh.Faces.PosX | RefinedEspressoMesh.Faces.NegX | RefinedEspressoMesh.Faces.PosY | RefinedEspressoMesh.Faces.NegY);
            // 格柵的前後框
            float gx0 = x0 + wall, gx1 = x1 - wall;
            b.Box(new Vector3(xm, top - barDepth / 2f, zFront + wall + 0.004f), new Vector3(gx1 - gx0, barDepth, 0.008f),
                RefinedEspressoMesh.Faces.PosY | RefinedEspressoMesh.Faces.PosZ);
            b.Box(new Vector3(xm, top - barDepth / 2f, zBack - 0.004f), new Vector3(gx1 - gx0, barDepth, 0.008f),
                RefinedEspressoMesh.Faces.PosY | RefinedEspressoMesh.Faces.NegZ);
            // 格柵的細條（沿 Z）：條寬 6.5 公釐、間距 11 公釐
            float z0 = zFront + wall + 0.008f, z1 = zBack - 0.008f;
            const float pitch = 0.011f, bar = 0.0065f;
            int count = Mathf.FloorToInt((gx1 - gx0 - 0.004f) / pitch);
            float first = xm - (count - 1) * pitch / 2f;
            for (int i = 0; i < count; i++)
                b.Box(new Vector3(first + i * pitch, top - barDepth / 2f, (z0 + z1) / 2f), new Vector3(bar, barDepth, z1 - z0),
                    RefinedEspressoMesh.Faces.PosY | RefinedEspressoMesh.Faces.PosX | RefinedEspressoMesh.Faces.NegX);
            // 盤底（深色，從格柵的縫看得到）和整個盤子的底面
            b.Use(m.Black);
            b.Box(new Vector3(xm, (bottom + top - 0.02f) / 2f, (zFront + wall + zBack) / 2f), new Vector3(gx1 - gx0, top - 0.02f - bottom, zBack - zFront - wall),
                RefinedEspressoMesh.Faces.PosY | RefinedEspressoMesh.Faces.NegY);
        }

        /// <summary>
        /// 蒸氣管：從機身正面（z = front 的平面上的 x, y）伸出來、往前彎下去，管口在 tipY。outward = −1 往左歪一點、+1 往右歪一點（左右兩支對稱）。
        /// 根部有一顆球形的接頭，管口有一段比較粗的噴嘴。
        /// </summary>
        public static void SteamWand(RefinedEspressoMesh b, RefinedEspressoMaterials m, float front, float x, float y, float tipY, float outward)
        {
            b.Use(m.Chrome);
            b.Sphere(new Vector3(x, y, front - 0.004f), 0.0115f, 16, 8);
            Vector3 bend = new Vector3(x, y, front - 0.050f);
            Vector3 tip = new Vector3(x + outward * 0.010f, tipY + 0.020f, front - 0.068f);
            List<Vector3> path = RefinedEspressoMesh.Rounded(new[] { new Vector3(x, y, front + 0.004f), bend, tip }, 0.032f, 8);
            b.Tube(path, 0.0062f, 12, false, false);
            Vector3 dir = (tip - bend).normalized;
            // 噴嘴：沿著管子再往下 2 公分，比管子粗一點，尖端收圓
            b.Push(tip + dir * 0.020f, Quaternion.FromToRotation(Vector3.up, -dir));
            b.Lathe(new[] { new Vector2(0f, 0f), new Vector2(0.0042f, 0f), new Vector2(0.0068f, 0.0028f), new Vector2(0.0070f, 0.0060f), new Vector2(0.0070f, 0.0180f), new Vector2(0.0062f, 0.0205f) }, 12);
            b.Pop();
        }

        /// <summary>閥門的旋鈕：一顆黑色的圓球，用一根短短的鍍鉻桿接到機身正面（z = front）。</summary>
        public static void Knob(RefinedEspressoMesh b, RefinedEspressoMaterials m, float front, Vector3 ball, float radius)
        {
            b.Use(m.Chrome);
            b.Tube(new[] { new Vector3(ball.x, ball.y - 0.010f, front + 0.004f), new Vector3(ball.x, ball.y - 0.003f, (front + ball.z) / 2f), ball }, 0.0042f, 10, false, false);
            b.Use(m.Black);
            b.Sphere(ball, radius, 18, 10);
        }

        /// <summary>熱水出口：從機身正面（z = front 的平面上的 x, y）伸出來、彎下去，出口在 tipY。</summary>
        public static void HotWater(RefinedEspressoMesh b, RefinedEspressoMaterials m, float front, float x, float y, float tipY)
        {
            b.Use(m.Chrome);
            b.Push(new Vector3(x, y, front), Quaternion.FromToRotation(Vector3.up, Vector3.back));
            b.Lathe(new[] { new Vector2(0.012f, 0f), new Vector2(0.012f, 0.003f), new Vector2(0.009f, 0.006f), new Vector2(0f, 0.006f) }, 16);
            b.Pop();
            Vector3 bend = new Vector3(x, y, front - 0.030f);
            Vector3 down = new Vector3(x, tipY + 0.010f, front - 0.040f);
            b.Tube(RefinedEspressoMesh.Rounded(new[] { new Vector3(x, y, front + 0.002f), bend, down }, 0.018f, 6), 0.0050f, 10, false, false);
            Vector3 dir = (down - bend).normalized;
            b.Push(down + dir * 0.010f, Quaternion.FromToRotation(Vector3.up, -dir));
            b.Lathe(new[] { new Vector2(0f, 0f), new Vector2(0.0035f, 0f), new Vector2(0.0058f, 0.0020f), new Vector2(0.0058f, 0.0100f), new Vector2(0.0050f, 0.0115f) }, 12);
            b.Pop();
        }

        /// <summary>
        /// 顯示器後面的深色面板（螢幕玻璃）＋一圈鍍鉻的細框。center 是面板的中心（x, y），面板的正面在 z = faceZ、背面在 backZ；
        /// 框的正面比面板退後一點點，所以不會擋到前面的數字。
        /// </summary>
        public static void Screen(RefinedEspressoMesh b, RefinedEspressoMaterials m, Vector2 center, Vector2 size, float faceZ, float backZ)
        {
            b.Use(m.Screen);
            b.Box(new Vector3(center.x, center.y, (faceZ + backZ) / 2f), new Vector3(size.x, size.y, backZ - faceZ), RefinedEspressoMesh.Faces.NegZ);
            b.Use(m.Chrome);
            const float rim = 0.003f;
            var inner = new List<Vector2>
            {
                new Vector2(center.x + size.x / 2f, center.y - size.y / 2f), new Vector2(center.x + size.x / 2f, center.y + size.y / 2f),
                new Vector2(center.x - size.x / 2f, center.y + size.y / 2f), new Vector2(center.x - size.x / 2f, center.y - size.y / 2f),
            };
            var outer = new List<Vector2>
            {
                new Vector2(center.x + size.x / 2f + rim, center.y - size.y / 2f - rim), new Vector2(center.x + size.x / 2f + rim, center.y + size.y / 2f + rim),
                new Vector2(center.x - size.x / 2f - rim, center.y + size.y / 2f + rim), new Vector2(center.x - size.x / 2f - rim, center.y - size.y / 2f - rim),
            };
            b.Frame(outer, inner, Vector3.right, Vector3.up, Vector3.forward, faceZ + 0.0003f, backZ,
                RefinedEspressoMesh.FrameFaces.Start | RefinedEspressoMesh.FrameFaces.Outer | RefinedEspressoMesh.FrameFaces.Inner);
        }

        /// <summary>
        /// 圓形的壓力錶：鍍鉻的錶框、白色（或暗色，darkFace）的錶面、刻度線和指針。沒有數字、沒有字。
        /// center 是錶背貼著機身正面的中心；錶面朝 −Z。
        /// </summary>
        public static void Gauge(RefinedEspressoMesh b, RefinedEspressoMaterials m, Vector3 center, float radius, bool darkFace = false)
        {
            // 座標框的 +Y 朝操作的人（−Z）；X 還是右邊，Z 是上面
            b.Push(center, Quaternion.FromToRotation(Vector3.up, Vector3.back));
            float face = radius - 0.0048f;
            b.Use(m.Chrome);
            b.Lathe(new[]
            {
                new Vector2(radius, 0f), new Vector2(radius, 0.0065f), new Vector2(radius - 0.0015f, 0.0095f), new Vector2(radius - 0.0035f, 0.0100f),
                new Vector2(face, 0.0088f), new Vector2(face, 0.0080f),
            }, 28);
            b.Use(darkFace ? m.Screen : m.Ceramic);
            b.Lathe(new[] { new Vector2(face, 0.0080f), new Vector2(0f, 0.0080f) }, 28);
            // 刻度、指針：白的錶面用黑色，暗的錶面用鍍鉻
            b.Use(darkFace ? m.Chrome : m.Black);
            // 刻度：270 度，從左下（225 度）順時針到右下（−45 度）；長短交替
            for (int i = 0; i <= 8; i++)
            {
                float a = (225f - i * 33.75f) * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 side = new Vector3(-dir.z, 0f, dir.x) * (i % 2 == 0 ? 0.0009f : 0.0006f);
                float r0 = face * (i % 2 == 0 ? 0.68f : 0.78f), r1 = face * 0.90f;
                Vector3 h = Vector3.up * 0.0082f;
                b.Quad(dir * r0 - side + h, dir * r1 - side + h, dir * r1 + side + h, dir * r0 + side + h, Vector3.up);
            }
            // 指針停在低的那一端（沒有在萃取）
            float na = 212f * Mathf.Deg2Rad;
            var needle = new Vector3(Mathf.Cos(na), 0f, Mathf.Sin(na));
            var across = new Vector3(-needle.z, 0f, needle.x);
            Vector3 hn = Vector3.up * 0.0086f;
            b.Quad(-needle * 0.004f - across * 0.0010f + hn, needle * face * 0.84f - across * 0.0003f + hn,
                needle * face * 0.84f + across * 0.0003f + hn, -needle * 0.004f + across * 0.0010f + hn, Vector3.up);
            b.Lathe(new[] { new Vector2(0.0028f, 0.0086f), new Vector2(0.0028f, 0.0092f), new Vector2(0f, 0.0093f) }, 12);
            b.Pop();
        }

        /// <summary>主開關：一片不鏽鋼的小板子，上面一顆黑色的旋鈕（有一條凸起的指示）。at 是板子貼著機身的中心。</summary>
        public static void MainSwitch(RefinedEspressoMesh b, RefinedEspressoMaterials m, Vector3 at)
        {
            b.Use(m.Steel);
            b.Box(new Vector3(at.x, at.y, at.z - 0.0015f), new Vector3(0.044f, 0.054f, 0.003f), RefinedEspressoMesh.Faces.All & ~RefinedEspressoMesh.Faces.PosZ);
            b.Use(m.Black);
            b.Push(new Vector3(at.x, at.y, at.z - 0.003f), Quaternion.FromToRotation(Vector3.up, Vector3.back));
            b.Lathe(new[] { new Vector2(0.0125f, 0f), new Vector2(0.0125f, 0.0090f), new Vector2(0.0105f, 0.0120f), new Vector2(0f, 0.0125f) }, 20);
            b.Box(new Vector3(0f, 0.0130f, 0.0040f), new Vector3(0.0030f, 0.0030f, 0.0120f));
            b.Pop();
        }
    }
}
