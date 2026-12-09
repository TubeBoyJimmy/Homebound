using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 吧台上不會動的小東西（精修外觀）：填壓墊（L 形的黑色橡膠墊，前緣往下折到檯面邊緣）和放填壓器的小墊子、
    /// 敲渣桶（黑色方桶、包膠的橫桿、桶底兩塊用過的粉餅）、出杯的木頭杯墊。座標都是吧台座標。
    /// </summary>
    internal static class RefinedEspressoStations
    {
        static Vector2 V(float u, float v) => new Vector2(u, v);

        /// <summary>
        /// 填壓墊：厚 6 公釐（頂面在 <see cref="BaristaLayout.TampMat"/> 的高度）、從檯面邊緣鋪到後面，前緣往下折 2.6 公分包住檯面的邊（L 形）。
        /// 墊子上方（放把手的地方）是空的。旁邊放填壓器的小圓墊，頂面在 <see cref="BaristaLayout.TamperHome"/> 的高度。
        /// </summary>
        public static void TampStation(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            Vector3 mat = BaristaLayout.TampMat;
            float top = mat.y;
            const float halfWidth = 0.080f;
            float back = mat.z + 0.100f;
            b.Use(m.Black);
            // L 形的斷面（z, y）：往下折的那一段在檯面邊緣（z = 0）的外面，上緣是圓的
            Vector2[] section =
            {
                V(-0.0060f, -0.0260f), V(0f, -0.0260f), V(0f, 0f), V(back - 0.004f, 0f), V(back, 0.0025f), V(back, top - 0.0015f),
                V(back - 0.0015f, top), V(0.0010f, top), V(-0.0030f, top - 0.0012f), V(-0.0052f, top - 0.0035f), V(-0.0060f, top - 0.0065f),
            };
            b.Prism(section, Vector3.forward, Vector3.up, Vector3.right, mat.x - halfWidth, mat.x + halfWidth);

            Vector3 rest = BaristaLayout.TamperHome;
            b.Push(new Vector3(rest.x, 0f, rest.z));
            b.Lathe(new[] { V(0f, 0f), V(0.0380f, 0f), V(0.0395f, 0.0015f), V(0.0395f, rest.y - 0.0015f), V(0.0375f, rest.y), V(0f, rest.y) }, 36);
            b.Pop();
        }

        /// <summary>敲渣桶：黑色的方桶（圓角、開口朝上、壁厚 8 公釐），包黑膠的橫桿剛好在 <see cref="BaristaLayout.KnockBar"/>，鋼芯的兩端擱在桶邊的座上；桶底兩塊粉餅。</summary>
        public static void KnockBox(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            Vector3 k = BaristaLayout.KnockBox;
            Vector3 size = BaristaLayout.KnockBoxSize;
            const float wall = 0.008f, floor = 0.014f, radius = 0.016f;
            List<Vector2> outer = RefinedEspressoMesh.RoundedRect(V(k.x, k.z), V(size.x / 2f, size.z / 2f), radius, 4);
            List<Vector2> inner = RefinedEspressoMesh.RoundedRect(V(k.x, k.z), V(size.x / 2f - wall, size.z / 2f - wall), radius - wall, 4);
            b.Use(m.Black);
            b.Frame(outer, inner, Vector3.right, Vector3.forward, Vector3.up, 0f, size.y,
                RefinedEspressoMesh.FrameFaces.End | RefinedEspressoMesh.FrameFaces.Outer | RefinedEspressoMesh.FrameFaces.Inner);
            b.Prism(inner, Vector3.right, Vector3.forward, Vector3.up, 0f, floor, capStart: false, capEnd: true, walls: false);
            // 橫桿：橡膠套
            Vector3 bar = BaristaLayout.KnockBar;
            Quaternion alongX = Quaternion.FromToRotation(Vector3.up, Vector3.right);
            float halfRubber = size.x / 2f - wall - 0.003f;
            b.Push(bar, alongX);
            b.Lathe(new[] { V(0f, -halfRubber), V(0.0105f, -halfRubber), V(0.0125f, -halfRubber + 0.003f), V(0.0125f, halfRubber - 0.003f), V(0.0105f, halfRubber), V(0f, halfRubber) }, 20);
            b.Pop();
            // 桶邊上擱鋼芯的座
            foreach (float side in new[] { -1f, 1f })
                b.Box(new Vector3(bar.x + side * (size.x / 2f - wall / 2f), size.y + 0.003f, bar.z), new Vector3(wall + 0.004f, 0.006f, 0.022f));
            // 鋼芯（兩端露出來）
            b.Use(m.Steel);
            float halfRod = size.x / 2f + 0.004f;
            b.Push(bar, alongX);
            b.Lathe(new[] { V(0f, -halfRod), V(0.0055f, -halfRod), V(0.0060f, -halfRod + 0.001f), V(0.0060f, halfRod - 0.001f), V(0.0055f, halfRod), V(0f, halfRod) }, 12);
            b.Pop();
            // 桶底兩塊用過的粉餅
            b.Use(m.Coffee);
            Vector2[] puck = { V(0f, 0f), V(0.0280f, 0f), V(0.0292f, 0.0020f), V(0.0292f, 0.0100f), V(0.0280f, 0.0120f), V(0f, 0.0120f) };
            b.Push(new Vector3(k.x - 0.026f, floor, k.z + 0.022f), Quaternion.Euler(0f, 20f, 0f));
            b.Lathe(puck, 24);
            b.Pop();
            b.Push(new Vector3(k.x + 0.028f, floor + 0.006f, k.z - 0.018f), Quaternion.Euler(14f, -30f, 8f));
            b.Lathe(puck, 24);
            b.Pop();
        }

        /// <summary>出杯的木頭杯墊：半徑 5.5 公分、厚 4 公釐（杯子放在它上面），邊緣倒圓。</summary>
        public static void ServingMat(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            Vector3 s = BaristaLayout.ServingSpot;
            b.Use(m.Wood);
            b.Push(new Vector3(s.x, 0f, s.z));
            b.Lathe(new[] { V(0f, 0f), V(0.0530f, 0f), V(0.0550f, 0.0015f), V(0.0550f, 0.0028f), V(0.0535f, 0.0040f), V(0f, 0.0040f) }, 40);
            b.Pop();
        }
    }
}
