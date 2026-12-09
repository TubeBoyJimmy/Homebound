using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// Mahlkönig E80S GbW（定量磨豆機；24 × 34 × 63 公分）的精修外觀，照官方產品頁的照片抓輪廓：
    /// <list type="bullet">
    /// <item>霧面黑的塔形機身：平面是圓角矩形（前面兩個角小圓角、後面兩個角大圓角），底下一圈底座，頂上一圈黑環和一條細的鍍鉻線。</item>
    /// <item>正面上方一塊凸出來的螢幕框：中間是深色的觸控螢幕（克數是功能零件畫的），左邊兩顆小按鈕、右邊一顆圓鈕。</item>
    /// <item>螢幕下面一個黑色的鼻子，伸出一支斜的鍍鉻出粉口；出粉口正下方是兩支臂的把手架（托住把手的耳朵），
    /// 把手架下面一根黑柱接到底下往前凸的圓托盤（GbW 的秤）。</item>
    /// <item>頂上是煙燻色、上寬下窄的豆倉（半透明，看得到裡面的豆子）、鍍鉻的頸、黑色的蓋子。</item>
    /// </list>
    /// 出粉口和把手架照安裝點（<see cref="BaristaLayout.GrinderFork"/>）伸到機身前面 9 公分；把手架周圍半徑 5 公分、往下 6 公分是空的。
    /// 沒有任何文字、商標。
    /// </summary>
    internal static class RefinedEspressoGrinder
    {
        const float Cx = BaristaLayout.GrinderCenterX;
        const float HalfWidth = BaristaLayout.GrinderWidth / 2f;
        /// <summary>機身的正面（螢幕框比它凸出 4.5 公釐，螢幕的正面在顯示器後面 1.5 公釐）。</summary>
        const float FrontZ = BaristaLayout.GrinderFrontZ + 0.003f;
        const float BackZ = BaristaLayout.GrinderFrontZ + BaristaLayout.GrinderDepth;
        /// <summary>豆倉的中心（z）。</summary>
        const float HopperZ = 0.462f;

        static Vector2 V(float u, float v) => new Vector2(u, v);

        public static void Body(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            Tower(b, m);
            DisplayModule(b, m);
            SpoutAndFork(b, m);
            Hopper(b, m);
        }

        /// <summary>機身的平面：圓角矩形，inset 是往內縮多少。</summary>
        static List<Vector2> Footprint(float inset, float front, float frontRadius, float backRadius)
        {
            float back = BackZ - inset;
            float half = HalfWidth - inset;
            return RefinedEspressoMesh.RoundedRect(V(Cx, (front + back) / 2f), V(half, (back - front) / 2f), frontRadius, backRadius, 6);
        }

        static void Tower(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            b.Use(m.Black);
            // 底座、機身、頂上的黑環（平面在 x, z；沿 y 擠出）
            b.Prism(Footprint(0.001f, FrontZ - 0.004f, 0.020f, 0.060f), Vector3.right, Vector3.forward, Vector3.up, 0f, 0.022f, capStart: false);
            b.Prism(Footprint(0.003f, FrontZ, 0.024f, 0.072f), Vector3.right, Vector3.forward, Vector3.up, 0.022f, 0.452f, capStart: false, capEnd: false);
            b.Prism(Footprint(0.005f, FrontZ + 0.002f, 0.022f, 0.070f), Vector3.right, Vector3.forward, Vector3.up, 0.456f, 0.484f, capStart: false, capEnd: true);
            b.Use(m.Chrome);
            b.Prism(Footprint(0.0025f, FrontZ - 0.0005f, 0.0245f, 0.0725f), Vector3.right, Vector3.forward, Vector3.up, 0.452f, 0.456f, capStart: false, capEnd: false);
        }

        /// <summary>正面上方凸出來的螢幕框：深色的觸控螢幕、左邊兩顆小按鈕、右邊一顆圓鈕。</summary>
        static void DisplayModule(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            const float face = FrontZ - 0.0045f;
            b.Use(m.Black);
            b.Prism(RefinedEspressoMesh.RoundedRect(V(Cx, 0.434f), V(0.070f, 0.036f), 0.008f, 4), Vector3.right, Vector3.up, Vector3.forward, face, FrontZ + 0.001f,
                capStart: true, capEnd: false);
            // 螢幕：正面在顯示器（GrinderDisplay）後面 1.5 公釐
            float screenFace = BaristaLayout.GrinderDisplay.z + 0.0015f;
            RefinedEspressoParts.Screen(b, m, V(Cx, 0.443f), V(0.078f, 0.046f), screenFace, face + 0.0005f);
            b.Use(m.Chrome);
            Button(b, new Vector3(Cx - 0.0545f, 0.455f, face), 0.0048f, 0.0025f);
            Button(b, new Vector3(Cx - 0.0545f, 0.431f, face), 0.0048f, 0.0025f);
            Button(b, new Vector3(Cx + 0.0545f, 0.443f, face), 0.0072f, 0.0055f);
        }

        static void Button(RefinedEspressoMesh b, Vector3 at, float radius, float depth)
        {
            b.Push(at, Quaternion.FromToRotation(Vector3.up, Vector3.back));
            b.Lathe(new[] { V(radius, 0f), V(radius, depth * 0.7f), V(radius * 0.8f, depth), V(0f, depth) }, 16);
            b.Pop();
        }

        /// <summary>
        /// 黑色的鼻子和斜的出粉口（出口在把手架的正上方）、兩支臂的把手架（臂的內側離中心 5.2 公分，前端微微翹起）、
        /// 下面的黑柱和往前凸的圓托盤。把手架周圍半徑 5 公分、從杯口往下 6 公分都沒有東西。
        /// </summary>
        static void SpoutAndFork(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            Vector3 fork = BaristaLayout.GrinderFork;
            // 黑色的鼻子從機身正面往前伸到把手架的上方（安裝點在機身前 9 公分），斜的前臉
            b.Use(m.Black);
            Vector2[] nose = { V(FrontZ + 0.003f, 0.340f), V(FrontZ + 0.003f, 0.262f), V(0.252f, 0.262f), V(0.234f, 0.275f), V(0.234f, 0.318f), V(0.256f, 0.340f) };
            b.Prism(nose, Vector3.forward, Vector3.up, Vector3.right, Cx - 0.028f, Cx + 0.028f);
            // 短短一截斜的鍍鉻出粉口，出口在把手架的正上方
            b.Use(m.Chrome);
            var top = new Vector3(Cx, 0.278f, 0.240f);
            var outlet = new Vector3(Cx, fork.y + 0.0685f, fork.z + 0.0055f);
            b.Tube(new[] { top, Vector3.Lerp(top, outlet, 0.5f), outlet }, 0.0115f, 16, false, true);
            Vector3 dir = (outlet - top).normalized;
            // 出口看起來是一個深色的洞
            b.Use(m.Black);
            b.Disc(outlet + dir * 0.0004f, dir, 0.0090f, 16);

            // 把手架：兩支圓桿（頂比杯口低 4.5 公釐，托住把手的耳朵），前端往上翹，後面一根橫桿接到機身
            b.Use(m.Chrome);
            const float rod = 0.0045f;
            float armY = fork.y - 0.009f;
            foreach (float side in new[] { -1f, 1f })
            {
                float x = Cx + side * 0.0565f;
                b.Tube(RefinedEspressoMesh.Rounded(new[] { new Vector3(x, armY, FrontZ + 0.002f), new Vector3(x, armY, fork.z - 0.030f), new Vector3(x, fork.y + 0.002f, fork.z - 0.040f) }, 0.008f, 5),
                    rod, 10, false, true);
            }
            b.Tube(new[] { new Vector3(Cx - 0.0565f, armY, fork.z + 0.075f), new Vector3(Cx + 0.0565f, armY, fork.z + 0.075f) }, rod, 10, true, true);
            b.Use(m.Black);
            b.Box(new Vector3(Cx, fork.y - 0.023f, FrontZ - 0.005f), new Vector3(0.072f, 0.048f, 0.012f));
            // 秤（GbW）：把手架下面的黑柱接到底下的圓托盤
            b.Box(new Vector3(Cx, 0.078f, FrontZ - 0.010f), new Vector3(0.050f, 0.100f, 0.020f),
                RefinedEspressoMesh.Faces.NegZ | RefinedEspressoMesh.Faces.PosX | RefinedEspressoMesh.Faces.NegX | RefinedEspressoMesh.Faces.PosY);
            b.Push(new Vector3(Cx, 0f, 0.228f));
            b.Lathe(new[]
            {
                V(0f, 0f), V(0.067f, 0f), V(0.0705f, 0.0035f), V(0.0705f, 0.0245f), V(0.0690f, 0.0270f), V(0.0655f, 0.0270f),
                V(0.0640f, 0.0240f), V(0.0630f, 0.0215f), V(0f, 0.0215f),
            }, 40);
            b.Use(m.Chrome);
            b.Lathe(new[] { V(0.060f, 0.0228f), V(0f, 0.0228f) }, 40);
            b.Pop();
        }

        /// <summary>豆倉：鍍鉻的頸、煙燻色上寬下窄的倉（外壁＋內壁）、裡面的豆子、黑色的蓋子和小把手。</summary>
        static void Hopper(RefinedEspressoMesh b, RefinedEspressoMaterials m)
        {
            b.Push(new Vector3(Cx, 0f, HopperZ));
            b.Use(m.Chrome);
            b.Lathe(new[] { V(0.040f, 0.484f), V(0.050f, 0.484f), V(0.051f, 0.487f), V(0.046f, 0.491f), V(0.046f, 0.500f), V(0.049f, 0.503f), V(0.049f, 0.509f), V(0.044f, 0.511f) }, 32);
            b.Use(m.Smoke);
            b.Lathe(new[]
            {
                V(0.044f, 0.509f), V(0.048f, 0.509f), V(0.051f, 0.513f), V(0.0975f, 0.609f), V(0.0995f, 0.6125f), V(0.0995f, 0.6155f),
                V(0.0968f, 0.6160f), V(0.0942f, 0.6120f), V(0.0480f, 0.5160f), V(0.0445f, 0.5115f),
            }, 40);
            b.Use(m.Coffee);
            b.Lathe(new[] { V(0.0440f, 0.5120f), V(0.0472f, 0.5165f), V(0.0775f, 0.5800f), V(0.0700f, 0.5880f), V(0.0450f, 0.5950f), V(0.0200f, 0.5980f), V(0f, 0.5985f) }, 32);
            b.Use(m.Black);
            b.Lathe(new[]
            {
                V(0f, 0.6150f), V(0.0985f, 0.6150f), V(0.1015f, 0.6165f), V(0.1020f, 0.6215f), V(0.0990f, 0.6250f), V(0.0600f, 0.6268f),
                V(0.0200f, 0.6275f), V(0f, 0.6275f),
            }, 40);
            b.Lathe(new[] { V(0.0120f, 0.6270f), V(0.0120f, 0.6315f), V(0.0100f, 0.6340f), V(0f, 0.6345f) }, 16);
            b.Pop();
        }
    }
}
