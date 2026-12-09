using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 三道餐點的網格（<see cref="RestaurantService"/> 用）：每一道是「盤子」和「食物」兩個網格（兩個 Renderer），
    /// 盤子用白瓷的材質、食物用食物調色盤（<see cref="RestaurantTextures.FoodColors"/>）的材質，看形狀和顏色就分得出是哪一道，沒有文字。
    /// 座標：原點是放餐點的位置（桌面上），+Z 朝向坐在那裡的人，+Y 朝上。整份餐點墊高 <see cref="PlacematLift"/>（放在餐墊上）。
    /// 三角形數（盤子＋食物）都在 1,200 以下（合約；測試會量）。
    /// 尺寸（推估）：蛋包飯的橢圓盤 29 × 23 公分（業務用的橢圓盤常見 23–27 cm，蛋包飯用大一號的，[S1] 摘要）、
    /// 漢堡排的圓盤和義大利麵的深一點的圓盤直徑 26.8 公分（約九寸）；蛋包長 18 公分、漢堡排 13 × 10 公分。
    /// </summary>
    public static class RestaurantDishMeshes
    {
        /// <summary>餐墊的厚度：餐點放在餐墊上。</summary>
        public const float PlacematLift = 0.003f;

        // 食物調色盤的顏色（索引同 RestaurantTextures.FoodColors）
        const int Egg = 0, Ketchup = 1, Parsley = 2, Lettuce = 3, Tomato = 4, Patty = 5, DemiGlace = 6, Carrot = 7, Broccoli = 8,
            Fries = 9, Corn = 10, Napolitan = 11, Pepper = 12, Sausage = 13, Onion = 14, Cheese = 15, ChickenRice = 17;

        static Vector2 Uv(int color) => RestaurantTextures.FoodUv(color);

        /// <summary>
        /// 平盤的輪廓（半徑, 高度）：盤底的圈足 → 盤背 → 盤緣（外緣 0.134、高 0.026）→ 盤面（中間平的部分高 0.013）。
        /// 照底面往外、外面往上、頂面往中心的順序（法線朝外）。
        /// </summary>
        static readonly Vector2[] PlateProfile =
        {
            new Vector2(0f, 0f), new Vector2(0.052f, 0f), new Vector2(0.058f, 0.004f), new Vector2(0.110f, 0.012f),
            new Vector2(0.134f, 0.022f), new Vector2(0.134f, 0.026f), new Vector2(0.118f, 0.021f), new Vector2(0.082f, 0.013f), new Vector2(0f, 0.013f),
        };
        /// <summary>平盤的盤面高度（從盤底算）。</summary>
        const float PlateWell = 0.013f;

        /// <summary>義大利麵用的深一點的圓盤：盤面中間低（0.010）、往外升高到盤緣 0.031。</summary>
        static readonly Vector2[] PastaPlateProfile =
        {
            new Vector2(0f, 0f), new Vector2(0.052f, 0f), new Vector2(0.058f, 0.004f), new Vector2(0.110f, 0.017f),
            new Vector2(0.134f, 0.027f), new Vector2(0.134f, 0.031f), new Vector2(0.116f, 0.028f), new Vector2(0.098f, 0.020f),
            new Vector2(0.068f, 0.010f), new Vector2(0f, 0.010f),
        };
        const float PastaPlateWell = 0.010f;

        /// <summary>建一道餐點的兩個網格（盤子、食物），名字帶上餐點的 id。</summary>
        public static (Mesh plate, Mesh food) Build(RestaurantDish dish)
        {
            var plate = new RestaurantMeshKit();
            var food = new RestaurantMeshKit();
            BuildInto(dish, EatenState.Fresh, plate, food, PlacematLift);
            return (plate.Build("RestaurantDishPlate_" + dish), food.Build("RestaurantDishFood_" + dish));
        }

        /// <summary>
        /// 把一道餐點畫進兩個網格工具（盤子、食物）：lift 是盤底離原點多高（約會桌上放在餐墊上是 <see cref="PlacematLift"/>；
        /// 客人桌上的東西由擺的人自己決定高度，給 0）。state：剛上桌、吃了一半、吃完（盤子上剩一點醬汁）。
        /// 座標同 <see cref="Build"/>：+Z 朝向坐在那裡的人。
        /// </summary>
        public static void BuildInto(RestaurantDish dish, EatenState state, RestaurantMeshKit plate, RestaurantMeshKit food, float lift)
        {
            switch (dish)
            {
                case RestaurantDish.Omurice:
                    plate.Lathe(Vector3.up * lift, Quaternion.identity, PlateProfile, 22, Vector2.zero, 1.08f, 0.86f);
                    if (state == EatenState.Fresh) Omurice(food, lift);
                    else if (state == EatenState.Half) OmuriceHalf(food, lift);
                    else Leftovers(food, lift + PlateWell, Ketchup, 1.3f, 0.7f);
                    break;
                case RestaurantDish.HamburgSteak:
                    plate.Lathe(Vector3.up * lift, Quaternion.identity, PlateProfile, 22, Vector2.zero);
                    if (state == EatenState.Fresh) Hamburg(food, lift);
                    else if (state == EatenState.Half) HamburgHalf(food, lift);
                    else Leftovers(food, lift + PlateWell, DemiGlace, 1.15f, 0.9f);
                    break;
                default:
                    plate.Lathe(Vector3.up * lift, Quaternion.identity, PastaPlateProfile, 20, Vector2.zero);
                    if (state == EatenState.Fresh) Pasta(food, lift, 1f, 5);
                    else if (state == EatenState.Half) Pasta(food, lift, 0.62f, 3);
                    else Leftovers(food, lift + PastaPlateWell, Napolitan, 1.0f, 0.85f);
                    break;
            }
        }

        /// <summary>吃完的盤子：一片淡淡的醬汁（扁的橢圓片）和一點巴西里。</summary>
        static void Leftovers(RestaurantMeshKit k, float y0, int sauce, float scaleX, float scaleZ)
        {
            k.Lathe(new Vector3(-0.010f, y0, 0.006f), Quaternion.Euler(0f, 25f, 0f),
                new[] { new Vector2(0.052f, 0f), new Vector2(0.048f, 0.0012f), new Vector2(0f, 0.0012f) }, 14, Uv(sauce), scaleX, scaleZ);
            k.Lathe(new Vector3(0.036f, y0, -0.022f), Quaternion.identity,
                new[] { new Vector2(0.016f, 0f), new Vector2(0.014f, 0.0012f), new Vector2(0f, 0.0012f) }, 10, Uv(sauce), 1.2f, 0.7f);
            k.Ellipsoid(new Vector3(-0.060f, y0 + 0.004f, -0.030f), new Vector3(0.009f, 0.006f, 0.009f), Quaternion.identity, 6, 4, -Mathf.PI / 2f, Mathf.PI / 2f, Uv(Parsley));
        }

        // ---- 蛋包飯 ----

        /// <summary>蛋包（長 18、寬 10、高 4 公分的橢圓體）、上面一條鋸齒狀的番茄醬；左邊一片生菜和一顆小番茄，右邊一小撮巴西里。</summary>
        static void Omurice(RestaurantMeshKit k, float lift)
        {
            float y0 = lift + PlateWell;
            var center = new Vector3(0f, y0, 0f);
            var radii = new Vector3(0.092f, 0.040f, 0.050f);
            k.Ellipsoid(center, radii, Quaternion.identity, 18, 7, -0.15f, Mathf.PI / 2f, Uv(Egg));

            // 番茄醬：沿著蛋包的頂上，左右來回的鋸齒
            var ketchup = new List<Vector3>();
            const int points = 9;
            for (int i = 0; i < points; i++)
            {
                float x = Mathf.Lerp(-0.062f, 0.062f, (float)i / (points - 1));
                float z = (i % 2 == 0 ? 1f : -1f) * 0.016f;
                ketchup.Add(new Vector3(x, SurfaceY(center, radii, x, z) + 0.0035f, z));
            }
            k.Tube(ketchup, 0.0055f, 5, Uv(Ketchup));

            // 左邊：生菜兩片、小番茄一顆；右邊：巴西里
            k.Box(new Vector3(-0.114f, y0 + 0.006f, 0.018f), Quaternion.Euler(-12f, 25f, 6f), new Vector3(0.046f, 0.004f, 0.032f), Uv(Lettuce));
            k.Box(new Vector3(-0.118f, y0 + 0.008f, -0.016f), Quaternion.Euler(10f, -30f, -8f), new Vector3(0.042f, 0.004f, 0.030f), Uv(Lettuce));
            k.Ellipsoid(new Vector3(-0.114f, y0 + 0.020f, 0.0f), new Vector3(0.013f, 0.012f, 0.013f), Quaternion.identity, 8, 5, -Mathf.PI / 2f, Mathf.PI / 2f, Uv(Tomato));
            foreach (Vector3 p in new[] { new Vector3(0.113f, 0f, -0.010f), new Vector3(0.121f, 0f, 0.006f), new Vector3(0.108f, 0f, 0.012f) })
                k.Ellipsoid(p + Vector3.up * (y0 + 0.006f), new Vector3(0.010f, 0.007f, 0.010f), Quaternion.identity, 6, 4, -Mathf.PI / 2f, Mathf.PI / 2f, Uv(Parsley));
        }

        /// <summary>
        /// 吃了一半的蛋包飯：蛋包剩靠右的一段（從 −X 那一端吃起），切開的地方露出番茄炒飯；番茄醬剩後半段；配菜照舊。
        /// </summary>
        static void OmuriceHalf(RestaurantMeshKit k, float lift)
        {
            float y0 = lift + PlateWell;
            var center = new Vector3(0.030f, y0, 0f);
            var radii = new Vector3(0.056f, 0.036f, 0.047f);
            k.Ellipsoid(center, radii, Quaternion.identity, 16, 6, -0.15f, Mathf.PI / 2f, Uv(Egg));
            // 切開的那一面：豎著的一片番茄炒飯，和掉在盤子上的一小撮
            k.Ellipsoid(new Vector3(center.x - radii.x + 0.004f, y0 + 0.016f, 0f), new Vector3(0.006f, 0.019f, 0.036f), Quaternion.identity, 10, 5,
                -Mathf.PI / 2f, Mathf.PI / 2f, Uv(ChickenRice));
            k.Ellipsoid(new Vector3(-0.042f, y0 + 0.002f, 0.010f), new Vector3(0.022f, 0.009f, 0.020f), Quaternion.Euler(0f, 20f, 0f), 10, 4,
                0f, Mathf.PI / 2f, Uv(ChickenRice));
            var ketchup = new List<Vector3>();
            for (int i = 0; i < 5; i++)
            {
                float x = Mathf.Lerp(0.000f, 0.062f, i / 4f);
                float z = (i % 2 == 0 ? 1f : -1f) * 0.014f;
                ketchup.Add(new Vector3(x, SurfaceY(center, radii, x, z) + 0.0035f, z));
            }
            k.Tube(ketchup, 0.0052f, 5, Uv(Ketchup));
            k.Box(new Vector3(-0.114f, y0 + 0.006f, 0.018f), Quaternion.Euler(-12f, 25f, 6f), new Vector3(0.046f, 0.004f, 0.032f), Uv(Lettuce));
            k.Ellipsoid(new Vector3(-0.114f, y0 + 0.020f, 0.0f), new Vector3(0.013f, 0.012f, 0.013f), Quaternion.identity, 8, 5, -Mathf.PI / 2f, Mathf.PI / 2f, Uv(Tomato));
        }

        /// <summary>橢圓體頂上 (x, z) 那一點的高度。</summary>
        static float SurfaceY(Vector3 center, Vector3 radii, float x, float z)
        {
            float dx = (x - center.x) / radii.x, dz = (z - center.z) / radii.z;
            return center.y + radii.y * Mathf.Sqrt(Mathf.Max(0f, 1f - dx * dx - dz * dz));
        }

        // ---- 漢堡排 ----

        /// <summary>
        /// 漢堡排（13 × 10 公分、厚 2.7 公分）：上半淋了深褐色的多蜜醬汁，下面一圈醬汁；後面（遠離你的那一側）是糖煮紅蘿蔔兩塊、綠花椰兩朵、薯條四根。
        /// </summary>
        static void Hamburg(RestaurantMeshKit k, float lift)
        {
            float y0 = lift + PlateWell;
            // 盤子上的一圈醬汁（扁的橢圓片）
            k.Lathe(new Vector3(0f, y0, 0.012f), Quaternion.identity,
                new[] { new Vector2(0.078f, 0f), new Vector2(0.074f, 0.0025f), new Vector2(0f, 0.0025f) }, 20, Uv(DemiGlace), 1.15f, 0.95f);
            // 漢堡排：下半是煎過的褐色、上半是醬汁（同一個橢圓體分兩段上色，接縫的頂點分開，顏色不會糊在一起）
            var center = new Vector3(0f, y0 + 0.0025f, 0.012f);
            var radii = new Vector3(0.064f, 0.027f, 0.050f);
            k.Ellipsoid(center, radii, Quaternion.identity, 18, 3, -0.25f, 0.55f, Uv(Patty));
            k.Ellipsoid(center, radii, Quaternion.identity, 18, 4, 0.55f, Mathf.PI / 2f, Uv(DemiGlace));

            // 糖煮紅蘿蔔（兩塊，上窄下寬）
            foreach (Vector3 p in new[] { new Vector3(0.052f, y0, -0.072f), new Vector3(0.078f, y0, -0.050f) })
                k.Lathe(p, Quaternion.identity, new[]
                {
                    new Vector2(0f, 0f), new Vector2(0.0125f, 0f), new Vector2(0.0115f, 0.016f), new Vector2(0.006f, 0.024f), new Vector2(0f, 0.025f),
                }, 8, Uv(Carrot));
            // 綠花椰（兩朵：一小段莖、兩團花球）
            foreach (Vector3 p in new[] { new Vector3(-0.048f, y0, -0.076f), new Vector3(-0.076f, y0, -0.046f) })
            {
                k.Cylinder(p, p + Vector3.up * 0.016f, 0.006f, 6, Uv(Lettuce));
                k.Ellipsoid(p + new Vector3(-0.006f, 0.022f, 0.004f), new Vector3(0.016f, 0.012f, 0.015f), Quaternion.identity, 7, 4, -Mathf.PI / 2f, Mathf.PI / 2f, Uv(Broccoli));
                k.Ellipsoid(p + new Vector3(0.008f, 0.020f, -0.005f), new Vector3(0.013f, 0.011f, 0.013f), Quaternion.identity, 7, 4, -Mathf.PI / 2f, Mathf.PI / 2f, Uv(Broccoli));
            }
            // 薯條（四根，斜斜地疊著）
            float[] yaws = { -32f, -10f, 14f, 36f };
            for (int i = 0; i < yaws.Length; i++)
            {
                var p = new Vector3(-0.004f + 0.008f * i, y0 + 0.006f + 0.004f * (i % 2), -0.090f + 0.004f * i);
                k.Box(p, Quaternion.Euler(i % 2 == 0 ? 4f : -5f, yaws[i] + 90f, 0f), new Vector3(0.009f, 0.009f, 0.064f), Uv(Fries));
            }
            // 一點玉米粒（點綴）
            foreach (Vector3 p in new[] { new Vector3(0.020f, y0 + 0.004f, -0.060f), new Vector3(0.030f, y0 + 0.004f, -0.066f), new Vector3(0.024f, y0 + 0.004f, -0.052f) })
                k.Box(p, Quaternion.Euler(0f, 20f, 0f), new Vector3(0.007f, 0.006f, 0.007f), Uv(Corn));
        }

        /// <summary>吃了一半的漢堡排：剩靠右的一半（切開的那一面是褐色的肉）、醬汁還在；配菜剩紅蘿蔔一塊、綠花椰一朵、薯條兩根。</summary>
        static void HamburgHalf(RestaurantMeshKit k, float lift)
        {
            float y0 = lift + PlateWell;
            k.Lathe(new Vector3(0.006f, y0, 0.012f), Quaternion.identity,
                new[] { new Vector2(0.070f, 0f), new Vector2(0.066f, 0.0022f), new Vector2(0f, 0.0022f) }, 18, Uv(DemiGlace), 1.15f, 0.95f);
            var center = new Vector3(0.026f, y0 + 0.0022f, 0.012f);
            var radii = new Vector3(0.036f, 0.026f, 0.048f);
            k.Ellipsoid(center, radii, Quaternion.identity, 14, 3, -0.25f, 0.55f, Uv(Patty));
            k.Ellipsoid(center, radii, Quaternion.identity, 14, 4, 0.55f, Mathf.PI / 2f, Uv(DemiGlace));
            // 切面：豎著的一片褐色
            k.Ellipsoid(new Vector3(center.x - radii.x + 0.003f, y0 + 0.012f, 0.012f), new Vector3(0.004f, 0.013f, 0.040f), Quaternion.identity, 10, 5,
                -Mathf.PI / 2f, Mathf.PI / 2f, Uv(Patty));
            k.Lathe(new Vector3(0.078f, y0, -0.050f), Quaternion.identity, new[]
            {
                new Vector2(0f, 0f), new Vector2(0.0125f, 0f), new Vector2(0.0115f, 0.016f), new Vector2(0.006f, 0.024f), new Vector2(0f, 0.025f),
            }, 8, Uv(Carrot));
            var b = new Vector3(-0.060f, y0, -0.060f);
            k.Cylinder(b, b + Vector3.up * 0.016f, 0.006f, 6, Uv(Lettuce));
            k.Ellipsoid(b + new Vector3(-0.006f, 0.022f, 0.004f), new Vector3(0.016f, 0.012f, 0.015f), Quaternion.identity, 7, 4, -Mathf.PI / 2f, Mathf.PI / 2f, Uv(Broccoli));
            for (int i = 0; i < 2; i++)
            {
                var p = new Vector3(0.004f + 0.012f * i, y0 + 0.006f, -0.088f + 0.004f * i);
                k.Box(p, Quaternion.Euler(i == 0 ? 4f : -5f, (i == 0 ? -20f : 18f) + 90f, 0f), new Vector3(0.009f, 0.009f, 0.060f), Uv(Fries));
            }
        }

        // ---- 拿坡里義大利麵 ----

        /// <summary>麵堆的輪廓（半徑, 高度）：由外往中心（只有頂面，底面埋在盤子裡）。</summary>
        static readonly Vector2[] MoundProfile =
        {
            new Vector2(0.090f, 0f), new Vector2(0.082f, 0.016f), new Vector2(0.060f, 0.033f), new Vector2(0.032f, 0.045f), new Vector2(0f, 0.050f),
        };
        /// <summary>麵堆的南北（朝你的方向）比東西窄一點。</summary>
        const float MoundScaleZ = 0.92f;

        /// <summary>
        /// 拿坡里義大利麵：一團橘紅色的麵（扁的圓丘）、上面繞著幾條麵、三個青椒圈、三片香腸、幾條洋蔥、一點起司粉和巴西里。
        /// </summary>
        static void Pasta(RestaurantMeshKit k, float lift, float scale, int strands)
        {
            float y0 = lift + PastaPlateWell;
            if (scale < 0.999f)
            {
                // 吃了一半：整盤麵照比例縮小（以麵堆的底部中心為準），麵條少幾條
                var full = new RestaurantMeshKit();
                Pasta(full, -PastaPlateWell, 1f, strands);
                k.Append(full, new Vector3(0.012f, y0, -0.008f), Quaternion.Euler(0f, 35f, 0f), scale);
                return;
            }
            var origin = new Vector3(0f, y0, 0f);
            k.Lathe(origin, Quaternion.identity, MoundProfile, 18, Uv(Napolitan), 1f, MoundScaleZ);

            // 麵條：從盤緣繞過頂上再下到另一邊，中間有一點彎
            var random = new System.Random(52);
            for (int s = 0; s < strands; s++)
            {
                float start = s * 72f * Mathf.Deg2Rad + 0.3f;
                float sweep = (150f + 20f * (float)random.NextDouble()) * Mathf.Deg2Rad;
                var points = new List<Vector3>();
                const int count = 8;
                for (int i = 0; i < count; i++)
                {
                    float t = (float)i / (count - 1);
                    float r = 0.084f - 0.060f * Mathf.Sin(Mathf.PI * t) + 0.005f * Mathf.Sin(4f * Mathf.PI * t + s);
                    float angle = start + sweep * t;
                    points.Add(OnMound(origin, r, angle, 0.0030f));
                }
                k.Tube(points, 0.0034f, 4, Uv(Napolitan), caps: false);
            }

            // 青椒圈（貼著麵堆的表面）
            foreach (float a in new[] { 20f, 140f, 260f })
            {
                float angle = a * Mathf.Deg2Rad;
                Vector3 c = OnMound(origin, 0.042f, angle, 0.004f);
                Quaternion tilt = Quaternion.FromToRotation(Vector3.up, MoundNormal(0.042f, angle));
                var ring = new List<Vector3>();
                for (int i = 0; i < 8; i++)
                {
                    float b = i / 8f * Mathf.PI * 2f;
                    ring.Add(c + tilt * new Vector3(Mathf.Cos(b) * 0.012f, 0f, Mathf.Sin(b) * 0.012f));
                }
                k.Tube(ring, 0.0026f, 3, Uv(Pepper), closed: true);
            }
            // 香腸片（斜切的圓片）
            foreach (float a in new[] { 80f, 200f, 320f })
            {
                float angle = a * Mathf.Deg2Rad;
                Vector3 n = MoundNormal(0.056f, angle);
                Vector3 c = OnMound(origin, 0.056f, angle, 0.002f);
                k.Cylinder(c - n * 0.001f, c + n * 0.005f, 0.012f, 8, Uv(Sausage));
            }
            // 洋蔥（細條）、起司粉、巴西里
            foreach (float a in new[] { 0f, 120f, 240f })
            {
                float angle = a * Mathf.Deg2Rad;
                Vector3 c = OnMound(origin, 0.026f, angle, 0.003f);
                k.Box(c, Quaternion.Euler(0f, a + 60f, 8f), new Vector3(0.024f, 0.003f, 0.006f), Uv(Onion));
            }
            for (int i = 0; i < 4; i++)
            {
                float angle = (i * 90f + 45f) * Mathf.Deg2Rad;
                Vector3 c = OnMound(origin, 0.014f + 0.006f * (i % 2), angle, 0.003f);
                k.Box(c, Quaternion.Euler(0f, i * 37f, 0f), new Vector3(0.006f, 0.004f, 0.006f), Uv(Cheese));
            }
            for (int i = 0; i < 3; i++)
            {
                float angle = (i * 120f + 100f) * Mathf.Deg2Rad;
                Vector3 c = OnMound(origin, 0.036f, angle, 0.003f);
                k.Box(c, Quaternion.Euler(0f, i * 53f, 0f), new Vector3(0.005f, 0.003f, 0.005f), Uv(Parsley));
            }
        }

        /// <summary>麵堆表面上（半徑 r、角度 angle）往外 lift 公尺的點。</summary>
        static Vector3 OnMound(Vector3 origin, float r, float angle, float lift)
        {
            float h = MoundHeight(r);
            Vector3 n = MoundNormal(r, angle);
            var p = new Vector3(Mathf.Cos(angle) * r, h, Mathf.Sin(angle) * r * MoundScaleZ);
            return origin + p + n * lift;
        }

        /// <summary>麵堆在半徑 r 的高度（輪廓的線性內插）。</summary>
        static float MoundHeight(float r)
        {
            for (int i = 0; i + 1 < MoundProfile.Length; i++)
            {
                Vector2 a = MoundProfile[i + 1], b = MoundProfile[i]; // a 比較靠中心
                if (r >= a.x && r <= b.x) return Mathf.Lerp(a.y, b.y, (r - a.x) / Mathf.Max(1e-5f, b.x - a.x));
            }
            return r < MoundProfile[MoundProfile.Length - 1].x ? MoundProfile[MoundProfile.Length - 1].y : 0f;
        }

        /// <summary>麵堆表面的法線（近似：用高度的斜率）。</summary>
        static Vector3 MoundNormal(float r, float angle)
        {
            const float d = 0.004f;
            float slope = (MoundHeight(r + d) - MoundHeight(Mathf.Max(0f, r - d))) / (2f * d);
            var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle) / MoundScaleZ).normalized;
            return (Vector3.up - dir * slope).normalized;
        }
    }
}
