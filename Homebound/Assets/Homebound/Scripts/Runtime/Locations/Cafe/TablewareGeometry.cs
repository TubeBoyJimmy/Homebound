using System.Collections.Generic;
using UnityEngine;
using T = Homebound.Runtime.Locations.TablewareSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 咖啡廳和餐廳的客人桌上共用的器皿形狀：杯碟、有把手的杯子、平盤、小湯匙和叉子、布丁。
    /// 白瓷畫在 <see cref="CeramicSlot"/>、液面和食物畫在 <see cref="FoodSlot"/>（咖啡廳是 <see cref="CafeTablePalette"/>、
    /// 餐廳是 <see cref="RestaurantTextures.FoodColors"/>，顏色用 UV 傳進來）。尺寸見 <see cref="TablewareSpec"/>。
    /// 座標：原點在底部中心，+Z 是離開客人的方向，+X 是客人的右手邊（杯子的把手在 +X）。
    /// </summary>
    public static class TablewareGeometry
    {
        public const int CeramicSlot = 0;
        public const int FoodSlot = 1;
        static readonly Vector2 NoUv = Vector2.zero;

        /// <summary>剩量（剛上桌 1、半杯、快喝完、空杯 0）。</summary>
        public static float LevelFraction(DrinkLevel level)
        {
            switch (level)
            {
                case DrinkLevel.Full: return 1f;
                case DrinkLevel.Half: return 0.52f;
                case DrinkLevel.Low: return 0.18f;
                default: return 0f;
            }
        }

        /// <summary>杯碟：圈足、往外升起的盤面、邊緣；中間放杯子的凹處高 <see cref="TablewareSpec.SaucerWell"/>。</summary>
        public static void Saucer(RestaurantMeshKit k, float r)
        {
            float well = T.SaucerWell, h = T.SaucerHeight * (r / T.SaucerRadius);
            k.Lathe(Vector3.zero, Quaternion.identity, new[]
            {
                new Vector2(0f, 0f), new Vector2(0.45f * r, 0f), new Vector2(0.48f * r, 0.003f), new Vector2(0.80f * r, 0.0085f),
                new Vector2(0.97f * r, h - 0.002f), new Vector2(r, h), new Vector2(0.92f * r, h - 0.003f), new Vector2(0.55f * r, well + 0.0006f),
                new Vector2(0f, well),
            }, 20, NoUv);
        }

        /// <summary>
        /// 有把手的杯子（放在 baseY 的高度）：輪廓由圈足、杯身到杯口，再沿著內壁回到杯底；把手在 +X。
        /// fill 是「剛上桌」時液面在杯高的多少；剩量照 level 往下。空杯只剩杯底一圈咖啡漬。
        /// </summary>
        public static void CupWithHandle(TabletopPiece p, float baseY, float rim, float height, float foot, float fill, DrinkLevel level,
            Vector2 liquid, Vector2 stain, bool thick = false, bool wide = false)
        {
            float wall = thick ? 0.004f : 0.0028f;
            float bottom = thick ? 0.013f : 0.009f;
            float bellyR = wide ? rim * 0.93f : rim * 0.96f;
            float lowR = wide ? rim * 0.62f : rim * 0.80f;
            var outer = new List<Vector2>
            {
                new Vector2(0f, 0f), new Vector2(foot, 0f), new Vector2(foot + 0.001f, 0.004f), new Vector2(lowR, 0.012f),
                new Vector2(bellyR, height * 0.55f), new Vector2(rim, height - 0.001f), new Vector2(rim, height),
                new Vector2(rim - wall, height - 0.0008f), new Vector2(bellyR - wall, height * 0.55f), new Vector2(lowR - wall, bottom + 0.003f),
                new Vector2(0f, bottom),
            };
            var origin = new Vector3(0f, baseY, 0f);
            p[CeramicSlot].Lathe(origin, Quaternion.identity, outer, 18, NoUv);

            // 把手：杯身右側（+X）一個 C 形的管子
            float y1 = height * 0.80f, y2 = height * 0.30f;
            float reach = thick ? 0.017f : 0.021f;
            var handle = new List<Vector3>
            {
                new Vector3(rim * 0.96f, y1, 0f), new Vector3(rim + reach * 0.55f, y1 + 0.003f, 0f), new Vector3(rim + reach, y1 - 0.006f, 0f),
                new Vector3(rim + reach * 1.02f, (y1 + y2) / 2f, 0f), new Vector3(rim + reach * 0.70f, y2 + 0.003f, 0f), new Vector3(lowR + 0.004f, y2, 0f),
            };
            for (int i = 0; i < handle.Count; i++) handle[i] += origin;
            p[CeramicSlot].Tube(handle, thick ? 0.0042f : 0.0040f, 5, NoUv);

            float InnerAt(float y)
            {
                if (y <= bottom + 0.003f) return Mathf.Lerp(0f, lowR - wall, Mathf.InverseLerp(bottom, bottom + 0.003f, y));
                if (y <= height * 0.55f) return Mathf.Lerp(lowR - wall, bellyR - wall, Mathf.InverseLerp(bottom + 0.003f, height * 0.55f, y));
                return Mathf.Lerp(bellyR - wall, rim - wall, Mathf.InverseLerp(height * 0.55f, height - 0.0008f, y));
            }
            float level01 = LevelFraction(level);
            if (level01 > 0f)
            {
                float y = Mathf.Lerp(bottom + 0.004f, height * fill, level01);
                p[FoodSlot].FlatDisc(origin + Vector3.up * y, InnerAt(y) - 0.0004f, 18, liquid);
            }
            else
            {
                p[FoodSlot].FlatDisc(origin + Vector3.up * (bottom + 0.0006f), (lowR - wall) * 0.55f, 14, stain);
            }
        }

        /// <summary>杯碟上靠客人那一側（−Z）的小湯匙，柄朝右（+X）。</summary>
        public static void SpoonOnSaucer(RestaurantMeshKit k, float saucerR, float well, Vector2 metal, float scale = 1f)
        {
            float z = -saucerR * 0.70f;
            float y = well + 0.0045f;
            Quaternion yaw = Quaternion.Euler(0f, 8f, 0f);
            var c = new Vector3(0.012f * scale, y, z);
            k.Box(c + yaw * new Vector3(0.030f * scale, 0f, 0f), yaw, new Vector3(0.068f * scale, 0.0018f, 0.0045f * scale), metal);
            k.Ellipsoid(c + yaw * new Vector3(-0.012f * scale, 0.0005f, 0f), new Vector3(0.015f, 0.0028f, 0.010f) * scale, yaw, 10, 3, -Mathf.PI / 2f, Mathf.PI / 2f, metal);
        }

        /// <summary>平盤（甜點盤、麵包盤、白飯的盤子）：回傳放食物的盤面高度。</summary>
        public static float Plate(RestaurantMeshKit k, float r, int segments = 22)
        {
            const float well = 0.0065f;
            k.Lathe(Vector3.zero, Quaternion.identity, new[]
            {
                new Vector2(0f, 0f), new Vector2(0.45f * r, 0f), new Vector2(0.47f * r, 0.004f), new Vector2(0.80f * r, 0.0085f),
                new Vector2(0.97f * r, 0.0145f), new Vector2(r, 0.016f), new Vector2(0.93f * r, 0.013f), new Vector2(0.62f * r, well + 0.0004f),
                new Vector2(0f, well),
            }, segments, NoUv);
            return well;
        }

        /// <summary>盤子上的叉子或湯匙（yaw：轉幾度；0 是柄朝客人、頭朝桌子中間）。</summary>
        public static void Utensil(RestaurantMeshKit k, Vector3 at, float yaw, bool spoon, float length, Vector2 metal)
        {
            Quaternion r = Quaternion.Euler(0f, yaw, 0f);
            k.Box(at + r * new Vector3(0f, 0.0012f, -length * 0.18f), r, new Vector3(0.0055f, 0.0022f, length * 0.62f), metal);
            if (spoon)
                k.Ellipsoid(at + r * new Vector3(0f, 0.0018f, length * 0.30f), new Vector3(0.010f, 0.0025f, 0.015f), r, 10, 3, -Mathf.PI / 2f, Mathf.PI / 2f, metal);
            else
                k.Box(at + r * new Vector3(0f, 0.0012f, length * 0.30f), r, new Vector3(0.016f, 0.0016f, length * 0.34f), metal);
        }

        /// <summary>
        /// 布丁（放在盤面 at）：盤上一圈焦糖、布丁（上窄下寬）、頂上的焦糖、一小球鮮奶油和櫻桃。吃了一半剩矮矮的一塊，吃完只剩焦糖。
        /// </summary>
        public static void Pudding(RestaurantMeshKit k, Vector3 at, EatenState state, Vector2 caramel, Vector2 custard, Vector2 cream, Vector2 cherry)
        {
            k.FlatDisc(at + Vector3.up * 0.0005f, state == EatenState.Done ? 0.030f : 0.042f, 16, caramel, 1f, state == EatenState.Done ? 0.7f : 1f);
            if (state == EatenState.Done) return;
            float h = state == EatenState.Fresh ? T.PuddingHeight : T.PuddingHeight * 0.45f;
            float rTop = Mathf.Lerp(T.PuddingBottomRadius, T.PuddingTopRadius, h / T.PuddingHeight);
            k.Lathe(at + Vector3.up * 0.0006f, Quaternion.identity, new[] { new Vector2(T.PuddingBottomRadius, 0f), new Vector2(rTop, h - 0.005f) }, 18, custard);
            k.Lathe(at + Vector3.up * 0.0006f, Quaternion.identity, new[]
            {
                new Vector2(rTop, h - 0.005f), new Vector2(rTop - 0.0005f, h - 0.002f), new Vector2(rTop * 0.8f, h), new Vector2(0f, h + 0.0004f),
            }, 18, caramel);
            if (state == EatenState.Fresh)
            {
                k.Ellipsoid(at + new Vector3(0f, h + 0.006f, 0f), new Vector3(0.012f, 0.009f, 0.012f), Quaternion.identity, 10, 5, -0.5f, Mathf.PI / 2f, cream);
                k.Ellipsoid(at + new Vector3(0.002f, h + 0.0175f, 0.001f), new Vector3(0.0072f, 0.0072f, 0.0072f), Quaternion.identity, 8, 5, -Mathf.PI / 2f, Mathf.PI / 2f, cherry);
            }
        }

        /// <summary>盤子上的一點碎屑。</summary>
        public static void Crumbs(RestaurantMeshKit k, Vector3 at, float plateR, Vector2 color)
        {
            Vector3[] spots = { new Vector3(-0.022f, 0f, 0.012f), new Vector3(-0.030f, 0f, -0.006f), new Vector3(0.014f, 0f, 0.026f), new Vector3(-0.008f, 0f, 0.030f) };
            for (int i = 0; i < spots.Length; i++)
                k.Box(at + spots[i] * (plateR / 0.08f) + Vector3.up * 0.0018f, Quaternion.Euler(0f, i * 41f, 0f), new Vector3(0.006f, 0.0035f, 0.005f), color);
        }
    }
}
