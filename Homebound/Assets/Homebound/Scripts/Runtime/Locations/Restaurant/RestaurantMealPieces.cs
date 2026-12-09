using System.Collections.Generic;
using UnityEngine;
using G = Homebound.Runtime.Locations.TablewareGeometry;
using T = Homebound.Runtime.Locations.TablewareSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 餐廳客人點的主菜（六道洋食）：原本的三道（<see cref="RestaurantDish"/>，約會時 E17 也點這三道）加上第八批的咖哩飯、炸蝦、焗烤。
    /// 約會的菜單（<see cref="Events.E17RestaurantDate.Dishes"/>）不變，這裡只是背景客人桌上的東西。
    /// </summary>
    public enum RestaurantMeal { Omurice, HamburgSteak, Napolitan, Curry, EbiFry, Gratin }

    /// <summary>配菜：濃湯、沙拉、白飯、小餐包。</summary>
    public enum RestaurantSide { Soup, Salad, Rice, Bread }

    /// <summary>飯後的甜點：布丁、香草冰淇淋、草莓蛋糕。</summary>
    public enum RestaurantDessert { Pudding, IceCream, Shortcake }

    /// <summary>
    /// 餐廳客人桌上的東西的零件（<see cref="TabletopPiece"/>）：六道主菜 × 吃的進度（剛上桌、吃了一半、吃完）、四種配菜、飯後的咖啡和紅茶、
    /// 三種甜點、果汁和冰紅茶、留在餐墊上的餐具（叉子、刀子、湯匙的八種組合）。
    /// 材質分四槽：<see cref="Ceramic"/> 白瓷（盤子、湯杯、咖啡杯）、<see cref="Food"/> 食物調色盤（<see cref="RestaurantTextures.FoodColors"/>）、
    /// <see cref="Glass"/> 玻璃（果汁杯、冰淇淋杯）、<see cref="Cutlery"/> 餐具（和餐墊上本來的刀叉同一個材質）。
    /// 座標：原點在底部中心，+Z 是離開客人的方向（往桌子中間），+X 是客人的右手邊；原本三道的網格（+Z 朝向客人）轉 180 度放進來。
    /// 吃了一半、吃完的主菜，用過的餐具放在盤子上（吃一半：靠在盤緣；吃完：併在一起放在四點鐘方向）。
    /// </summary>
    public sealed class RestaurantMealPieces
    {
        public const int Ceramic = 0, Food = 1, Glass = 2, Cutlery = 3, Napkin = 4, SlotCount = 5;

        // 食物調色盤的顏色（索引同 RestaurantTextures.FoodColors）
        const int Parsley = 2, Lettuce = 3, Tomato = 4, Carrot = 7, Rice = 16, CurryRoux = 18, CurryDark = 19, Potato = 20, Beef = 21,
            Pickles = 22, Batter = 23, BatterDark = 24, ShrimpTail = 25, Cabbage = 26, Lemon = 27, Tartar = 28, GratinCheese = 29, GratinBrown = 30,
            WhiteSauce = 31, Potage = 32, Croutons = 33, Dressing = 34, Cucumber = 35, BreadRoll = 36, Coffee = 37, Tea = 38, Juice = 39,
            IcedTea = 40, Custard = 41, Caramel = 42, Cream = 43, Vanilla = 44, Wafer = 45, Cherry = 46, Smear = 47, CurrySmear = 19,
            Crumbs = 50, CoffeeStain = 51, Sponge = 53, Strawberry = 54, Butter = 56;

        static Vector2 F(int color) => RestaurantTextures.FoodUv(color);
        static readonly Vector2 NoUv = Vector2.zero;
        static readonly Quaternion Flip = Quaternion.Euler(0f, 180f, 0f);

        readonly Dictionary<(RestaurantMeal, EatenState), TabletopPiece> _meals = new Dictionary<(RestaurantMeal, EatenState), TabletopPiece>();
        readonly Dictionary<(RestaurantSide, EatenState), TabletopPiece> _sides = new Dictionary<(RestaurantSide, EatenState), TabletopPiece>();
        readonly Dictionary<(bool tea, DrinkLevel), TabletopPiece> _hot = new Dictionary<(bool, DrinkLevel), TabletopPiece>();
        readonly Dictionary<(bool juice, DrinkLevel), TabletopPiece> _cold = new Dictionary<(bool, DrinkLevel), TabletopPiece>();
        readonly Dictionary<(RestaurantDessert, EatenState), TabletopPiece> _desserts = new Dictionary<(RestaurantDessert, EatenState), TabletopPiece>();
        TabletopPiece _napkinWithFork, _forkOnMat, _knife, _spoon;

        public RestaurantMealPieces()
        {
            foreach (RestaurantMeal meal in System.Enum.GetValues(typeof(RestaurantMeal)))
                foreach (EatenState state in System.Enum.GetValues(typeof(EatenState)))
                    _meals[(meal, state)] = BuildMeal(meal, state);
            foreach (RestaurantSide side in System.Enum.GetValues(typeof(RestaurantSide)))
                foreach (EatenState state in System.Enum.GetValues(typeof(EatenState)))
                    _sides[(side, state)] = BuildSide(side, state);
            foreach (DrinkLevel level in System.Enum.GetValues(typeof(DrinkLevel)))
            {
                _hot[(false, level)] = HotDrink(false, level);
                _hot[(true, level)] = HotDrink(true, level);
                _cold[(false, level)] = ColdDrink(false, level);
                _cold[(true, level)] = ColdDrink(true, level);
            }
            foreach (RestaurantDessert dessert in System.Enum.GetValues(typeof(RestaurantDessert)))
                foreach (EatenState state in System.Enum.GetValues(typeof(EatenState)))
                    _desserts[(dessert, state)] = BuildDessert(dessert, state);
            _napkinWithFork = BuildNeat("餐巾和叉子", napkin: true, kind: 0);
            _forkOnMat = BuildNeat("叉子", napkin: false, kind: 0);
            _knife = BuildNeat("刀子", napkin: false, kind: 1);
            _spoon = BuildNeat("湯匙", napkin: false, kind: 2);
        }

        public TabletopPiece Meal(RestaurantMeal meal, EatenState state) => _meals[(meal, state)];
        public TabletopPiece Side(RestaurantSide side, EatenState state) => _sides[(side, state)];
        /// <summary>飯後的咖啡（tea = false）或紅茶（杯子、杯碟、小湯匙）。</summary>
        public TabletopPiece Hot(bool tea, DrinkLevel level) => _hot[(tea, level)];
        /// <summary>柳橙汁（juice = true）或冰紅茶（直筒的玻璃杯、吸管）。</summary>
        public TabletopPiece Cold(bool juice, DrinkLevel level) => _cold[(juice, level)];
        public TabletopPiece Dessert(RestaurantDessert dessert, EatenState state) => _desserts[(dessert, state)];
        /// <summary>
        /// 餐墊上本來的那一套（同 RestaurantProps 的擺法；原點是那個座位的餐墊中心，高度以餐墊的上面為 0）：
        /// 左手邊摺好的餐巾和上面的叉子、右手邊的刀子和湯匙。沒人的座位、剛上菜的時候都在；吃飯的時候餐巾拿去用了，
        /// 用過的餐具移到盤子上，沒用到的留著（叉子直接放在餐墊上：<see cref="ForkOnMat"/>）。
        /// </summary>
        public TabletopPiece NapkinWithFork => _napkinWithFork;
        public TabletopPiece ForkOnMat => _forkOnMat;
        public TabletopPiece Knife => _knife;
        public TabletopPiece Spoon => _spoon;

        /// <summary>所有零件（測試量三角形用）。</summary>
        public IEnumerable<TabletopPiece> All
        {
            get
            {
                foreach (TabletopPiece p in _meals.Values) yield return p;
                foreach (TabletopPiece p in _sides.Values) yield return p;
                foreach (TabletopPiece p in _hot.Values) yield return p;
                foreach (TabletopPiece p in _cold.Values) yield return p;
                foreach (TabletopPiece p in _desserts.Values) yield return p;
                yield return _napkinWithFork;
                yield return _forkOnMat;
                yield return _knife;
                yield return _spoon;
            }
        }

        public static string DisplayName(RestaurantMeal meal)
        {
            switch (meal)
            {
                case RestaurantMeal.Omurice: return "蛋包飯";
                case RestaurantMeal.HamburgSteak: return "漢堡排";
                case RestaurantMeal.Napolitan: return "拿坡里義大利麵";
                case RestaurantMeal.Curry: return "咖哩飯";
                case RestaurantMeal.EbiFry: return "炸蝦";
                default: return "焗烤通心粉";
            }
        }

        static string StateName(EatenState state) => state == EatenState.Fresh ? "剛上桌" : state == EatenState.Half ? "吃了一半" : "吃完";

        /// <summary>這道菜用哪些餐具吃（湯匙：蛋包飯、咖哩、焗烤；刀叉：漢堡排、炸蝦；叉子：拿坡里）。</summary>
        public static (bool fork, bool knife, bool spoon) UtensilsFor(RestaurantMeal meal)
        {
            switch (meal)
            {
                case RestaurantMeal.HamburgSteak:
                case RestaurantMeal.EbiFry: return (true, true, false);
                case RestaurantMeal.Napolitan: return (true, false, false);
                default: return (false, false, true);
            }
        }

        /// <summary>主菜的盤子在客人前面多遠（盤子的中心離桌緣）：盤子大（0.134）的放 0.20，桌子淺的再往前一點。</summary>
        public static float PlateRadius(RestaurantMeal meal)
        {
            switch (meal)
            {
                case RestaurantMeal.Omurice: return 0.134f * 1.08f;
                case RestaurantMeal.Curry: return T.CurryPlateRadius;
                case RestaurantMeal.Gratin: return T.GratinUnderplateRadius;
                default: return 0.134f;
            }
        }

        // ================= 主菜 =================

        TabletopPiece BuildMeal(RestaurantMeal meal, EatenState state)
        {
            var p = new TabletopPiece($"{DisplayName(meal)}（{StateName(state)}）", SlotCount);
            float well;
            switch (meal)
            {
                case RestaurantMeal.Omurice:
                case RestaurantMeal.HamburgSteak:
                case RestaurantMeal.Napolitan:
                {
                    // 原本的三道：同一份網格（約會桌上 E17 擺的也是它），+Z 朝向客人，所以轉 180 度
                    var plate = new RestaurantMeshKit();
                    var food = new RestaurantMeshKit();
                    var dish = meal == RestaurantMeal.Omurice ? RestaurantDish.Omurice : meal == RestaurantMeal.HamburgSteak ? RestaurantDish.HamburgSteak : RestaurantDish.Pasta;
                    RestaurantDishMeshes.BuildInto(dish, state, plate, food, 0f);
                    p[Ceramic].Append(plate, Vector3.zero, Flip);
                    p[Food].Append(food, Vector3.zero, Flip);
                    well = meal == RestaurantMeal.Napolitan ? 0.010f : 0.013f;
                    break;
                }
                case RestaurantMeal.Curry:
                    well = CurryPlate(p[Ceramic]);
                    Curry(p[Food], well, state);
                    break;
                case RestaurantMeal.EbiFry:
                    well = FlatPlate(p[Ceramic], 0.134f);
                    EbiFry(p[Food], well, state);
                    break;
                default:
                    well = Gratin(p, state);
                    break;
            }
            if (state != EatenState.Fresh) UtensilsOnPlate(p[Cutlery], meal, state, well);
            // 佔地只看盤子（翹在盤緣外的刀叉柄不算）；蛋包飯的橢圓盤用膠囊形（圓會比實際大很多、長方形的角也多出太多）
            return meal == RestaurantMeal.Omurice ? p.Finish(false, 0.06f, Ceramic, capsule: true) : p.Finish(true, 0.06f, Ceramic);
        }

        /// <summary>主菜用的平盤（同 RestaurantDishMeshes 的輪廓，半徑 r）：回傳盤面的高度。</summary>
        static float FlatPlate(RestaurantMeshKit k, float r)
        {
            float s = r / 0.134f;
            k.Lathe(Vector3.zero, Quaternion.identity, new[]
            {
                new Vector2(0f, 0f), new Vector2(0.052f * s, 0f), new Vector2(0.058f * s, 0.004f), new Vector2(0.110f * s, 0.012f),
                new Vector2(0.134f * s, 0.022f), new Vector2(0.134f * s, 0.026f), new Vector2(0.118f * s, 0.021f), new Vector2(0.082f * s, 0.013f), new Vector2(0f, 0.013f),
            }, 22, NoUv);
            return 0.013f;
        }

        /// <summary>咖哩盤：有一點深度的圓盤（外徑 24 cm）：盤面中間低、往外升高到盤緣。</summary>
        static float CurryPlate(RestaurantMeshKit k)
        {
            float r = T.CurryPlateRadius;
            k.Lathe(Vector3.zero, Quaternion.identity, new[]
            {
                new Vector2(0f, 0f), new Vector2(0.05f, 0f), new Vector2(0.055f, 0.005f), new Vector2(0.095f, 0.020f), new Vector2(r, 0.032f),
                new Vector2(r, 0.035f), new Vector2(r - 0.016f, 0.031f), new Vector2(0.085f, 0.020f), new Vector2(0.060f, 0.011f), new Vector2(0f, 0.011f),
            }, 22, NoUv);
            return 0.011f;
        }

        /// <summary>咖哩飯：左邊一座白飯、右邊一灘咖哩（紅蘿蔔、馬鈴薯、牛肉塊），盤緣一小撮紅色的福神漬。</summary>
        static void Curry(RestaurantMeshKit k, float y0, EatenState state)
        {
            if (state == EatenState.Done)
            {
                k.Lathe(new Vector3(0.010f, y0, 0.004f), Quaternion.Euler(0f, 30f, 0f),
                    new[] { new Vector2(0.058f, 0f), new Vector2(0.054f, 0.0013f), new Vector2(0f, 0.0013f) }, 14, F(CurrySmear), 1.25f, 0.75f);
                for (int i = 0; i < 3; i++)
                    k.Box(new Vector3(-0.030f + 0.012f * i, y0 + 0.0018f, -0.022f + 0.016f * i), Quaternion.Euler(0f, 30f * i, 0f), new Vector3(0.005f, 0.003f, 0.003f), F(Rice));
                return;
            }
            float amount = state == EatenState.Fresh ? 1f : 0.55f;
            // 白飯：半個橢圓體的山
            k.Ellipsoid(new Vector3(-0.034f, y0, 0.004f), new Vector3(0.052f, 0.034f, 0.074f) * Mathf.Lerp(0.75f, 1f, amount), Quaternion.Euler(0f, 8f, 0f),
                16, 6, 0f, Mathf.PI / 2f, F(Rice));
            // 咖哩：扁平的一灘（稍微高出盤面）
            k.Lathe(new Vector3(0.036f, y0, -0.004f), Quaternion.identity, new[]
            {
                new Vector2(0.068f * amount + 0.012f, 0f), new Vector2(0.062f * amount + 0.010f, 0.007f), new Vector2(0f, 0.009f),
            }, 18, F(CurryRoux), 0.85f, 1.15f);
            var rng = new System.Random(state == EatenState.Fresh ? 11 : 12);
            int chunks = state == EatenState.Fresh ? 7 : 3;
            int[] colors = { Carrot, Potato, Beef, Potato, Carrot, Beef, CurryDark };
            for (int i = 0; i < chunks; i++)
            {
                float a = i / (float)chunks * Mathf.PI * 2f + (float)rng.NextDouble() * 0.5f;
                float rr = 0.020f + 0.025f * (float)rng.NextDouble();
                var c = new Vector3(0.036f + Mathf.Cos(a) * rr * 0.85f * amount, y0 + 0.010f, -0.004f + Mathf.Sin(a) * rr * 1.15f * amount);
                float size = colors[i % colors.Length] == Beef ? 0.015f : 0.012f;
                k.Box(c, Quaternion.Euler((float)rng.NextDouble() * 30f, (float)rng.NextDouble() * 90f, 0f), new Vector3(size, size * 0.8f, size), F(colors[i % colors.Length]));
            }
            if (state == EatenState.Fresh)
                k.Ellipsoid(new Vector3(-0.030f, y0 + 0.002f, 0.078f), new Vector3(0.016f, 0.006f, 0.010f), Quaternion.identity, 8, 4, 0f, Mathf.PI / 2f, F(Pickles));
        }

        /// <summary>炸蝦：兩尾炸蝦（金黃的麵衣、紅色的尾巴）斜靠著一座高麗菜絲，旁邊一瓣檸檬和一球塔塔醬。吃一半剩一尾和另一尾的尾巴。</summary>
        static void EbiFry(RestaurantMeshKit k, float y0, EatenState state)
        {
            // 高麗菜絲（後面，扁扁的一座）
            if (state != EatenState.Done)
                k.Ellipsoid(new Vector3(-0.010f, y0, 0.055f), new Vector3(0.060f, 0.028f, 0.036f), Quaternion.Euler(0f, -6f, 0f), 14, 5, 0f, Mathf.PI / 2f, F(Cabbage));
            else
                k.Ellipsoid(new Vector3(-0.030f, y0, 0.060f), new Vector3(0.022f, 0.008f, 0.016f), Quaternion.identity, 8, 3, 0f, Mathf.PI / 2f, F(Cabbage));
            int whole = state == EatenState.Fresh ? 2 : state == EatenState.Half ? 1 : 0;
            for (int i = 0; i < 2; i++)
            {
                // 每一尾：從客人這邊往後斜放，尾巴翹在高麗菜上
                Quaternion yaw = Quaternion.Euler(0f, -28f + 18f * i, 0f);
                var body = new Vector3(-0.040f + 0.050f * i, y0 + 0.011f, -0.010f + 0.006f * i);
                Vector3 tail = body + yaw * new Vector3(0f, 0.010f, 0.060f);
                if (i < whole)
                {
                    k.Ellipsoid(body, new Vector3(0.016f, 0.013f, 0.056f), yaw * Quaternion.Euler(-8f, 0f, 0f), 10, 6, -Mathf.PI / 2f, Mathf.PI / 2f, F(i == 0 ? Batter : BatterDark));
                    k.Ellipsoid(body + yaw * new Vector3(0.002f, 0.008f, -0.010f), new Vector3(0.010f, 0.006f, 0.030f), yaw, 8, 4, 0f, Mathf.PI / 2f, F(Batter));
                }
                // 尾巴（吃完了也留在盤子上）
                Vector3 at = i < whole ? tail : new Vector3(0.040f + 0.020f * i, y0 + 0.004f, -0.030f + 0.012f * i);
                k.Ellipsoid(at, new Vector3(0.010f, 0.004f, 0.014f), yaw * Quaternion.Euler(i < whole ? -20f : 0f, 0f, 0f), 6, 3, -Mathf.PI / 2f, Mathf.PI / 2f, F(ShrimpTail));
            }
            if (state == EatenState.Done)
            {
                k.Lathe(new Vector3(0.050f, y0, -0.010f), Quaternion.identity, new[] { new Vector2(0.016f, 0f), new Vector2(0.014f, 0.0012f), new Vector2(0f, 0.0012f) }, 10, F(Tartar), 1.3f, 0.8f);
                return;
            }
            // 檸檬（一瓣：三角柱）、塔塔醬
            k.Prism(new Vector3(0.078f, y0, 0.030f), Quaternion.Euler(0f, 25f, 0f), new[] { new Vector2(-0.014f, -0.008f), new Vector2(0.014f, -0.008f), new Vector2(0f, 0.010f) }, 0.016f, F(Lemon));
            k.Ellipsoid(new Vector3(0.068f, y0, -0.032f), new Vector3(0.018f, 0.012f, 0.016f) * (state == EatenState.Fresh ? 1f : 0.7f), Quaternion.identity, 10, 5, 0f, Mathf.PI / 2f, F(Tartar));
        }

        /// <summary>
        /// 焗烤通心粉：橢圓的焗烤盤（兩端有耳朵）放在一個底盤上；上面是烤得金黃的起司、幾塊焦色和巴西里。
        /// 吃一半時一邊被挖開、露出白醬和通心粉；吃完只剩盤緣的焦色。回傳放湯匙的高度（底盤的盤面）。
        /// </summary>
        static float Gratin(TabletopPiece p, EatenState state)
        {
            float under = FlatPlate(p[Ceramic], T.GratinUnderplateRadius);
            float a = T.GratinLength / 2f - 0.016f, b = T.GratinWidth / 2f;
            float h = T.GratinHeight;
            // 焗烤盤（橫放：長邊是左右）
            p[Ceramic].Lathe(new Vector3(0f, under, 0f), Quaternion.identity, new[]
            {
                new Vector2(0f, 0f), new Vector2(0.80f, 0f), new Vector2(0.92f, 0.006f), new Vector2(1f, h), new Vector2(0.95f, h),
                new Vector2(0.88f, 0.008f), new Vector2(0f, 0.008f),
            }, 24, NoUv, a, b);
            // 兩端的耳朵
            foreach (float s in new[] { -1f, 1f })
                p[Ceramic].Box(new Vector3(s * (a + 0.010f), under + h - 0.006f, 0f), Quaternion.identity, new Vector3(0.022f, 0.008f, 0.040f), NoUv);
            float top = under + h - 0.004f;
            RestaurantMeshKit k = p[Food];
            if (state == EatenState.Done)
            {
                k.Lathe(new Vector3(0f, under + 0.0085f, 0f), Quaternion.identity, new[] { new Vector2(0.90f, 0f), new Vector2(0.80f, 0.002f), new Vector2(0f, 0.002f) },
                    20, F(WhiteSauce), a * 0.95f, b * 0.95f);
                for (int i = 0; i < 3; i++)
                    k.Box(new Vector3(-0.05f + 0.045f * i, under + 0.011f, (i % 2 == 0 ? 1f : -1f) * 0.035f), Quaternion.Euler(0f, 40f * i, 0f), new Vector3(0.012f, 0.002f, 0.008f), F(GratinBrown));
                return under + 0.008f;
            }
            float cover = state == EatenState.Fresh ? 1f : 0.55f;
            // 起司的表面（整片，或剩右邊一半）
            float cx = state == EatenState.Fresh ? 0f : a * 0.40f;
            k.Lathe(new Vector3(cx, top - 0.003f, 0f), Quaternion.identity, new[] { new Vector2(0.93f, 0f), new Vector2(0.85f, 0.003f), new Vector2(0f, 0.004f) },
                22, F(GratinCheese), a * cover, b * 0.95f);
            var rng = new System.Random(state == EatenState.Fresh ? 21 : 22);
            int spots = state == EatenState.Fresh ? 6 : 3;
            for (int i = 0; i < spots; i++)
            {
                float x = cx + ((float)rng.NextDouble() * 2f - 1f) * a * cover * 0.6f;
                float z = ((float)rng.NextDouble() * 2f - 1f) * b * 0.55f;
                k.Lathe(new Vector3(x, top + 0.0012f, z), Quaternion.identity, new[] { new Vector2(0.011f, 0f), new Vector2(0.008f, 0.0008f), new Vector2(0f, 0.001f) },
                    8, F(GratinBrown), 1.3f, 0.9f);
            }
            for (int i = 0; i < 4; i++)
                k.Box(new Vector3(cx - 0.02f + 0.014f * i, top + 0.0022f, -0.012f + 0.008f * (i % 2)), Quaternion.Euler(0f, 30f * i, 0f), new Vector3(0.004f, 0.0015f, 0.004f), F(Parsley));
            if (state == EatenState.Half)
            {
                // 挖開的那一半：白醬和幾段通心粉
                k.Lathe(new Vector3(-a * 0.45f, under + 0.0085f, 0f), Quaternion.identity, new[] { new Vector2(0.95f, 0f), new Vector2(0.80f, 0.012f), new Vector2(0f, 0.016f) },
                    16, F(WhiteSauce), a * 0.48f, b * 0.85f);
                for (int i = 0; i < 4; i++)
                {
                    var c = new Vector3(-a * 0.45f + (i - 1.5f) * 0.012f, under + 0.024f, (i % 2 == 0 ? 0.012f : -0.010f));
                    k.Cylinder(c, c + Quaternion.Euler(0f, 50f * i, 0f) * new Vector3(0.012f, 0f, 0f), 0.0045f, 6, F(GratinCheese));
                }
            }
            return under + 0.008f;
        }

        /// <summary>
        /// 盤子上用過的餐具。吃一半：靠在盤緣（叉子在左、刀子在右，柄朝客人、往外翹一點；湯匙斜靠在右邊）；
        /// 吃完：併在一起、斜放在盤子上（四點鐘方向，柄朝右下）。
        /// </summary>
        static void UtensilsOnPlate(RestaurantMeshKit k, RestaurantMeal meal, EatenState state, float well)
        {
            (bool fork, bool knife, bool spoon) = UtensilsFor(meal);
            // 咖哩盤、焗烤盤比較深：吃完也是靠在盤緣（平放會插進盤壁）
            bool done = state == EatenState.Done && meal != RestaurantMeal.Curry && meal != RestaurantMeal.Gratin;
            float r = PlateRadius(meal);
            float y = well + 0.002f;
            if (done)
            {
                // 吃完：柄朝右下（客人的右前方）、頭朝左上，併排
                Quaternion along = Quaternion.Euler(0f, -50f, 0f);
                float offset = 0f;
                if (fork) { UtensilFlat(k, new Vector3(0.008f, y, -0.004f) + along * new Vector3(offset, 0f, 0f), along, 0); offset += 0.022f; }
                if (knife) { UtensilFlat(k, new Vector3(0.008f, y + 0.0004f, -0.004f) + along * new Vector3(offset, 0f, 0f), along, 1); offset += 0.022f; }
                if (spoon) UtensilFlat(k, new Vector3(0.008f, y, -0.004f) + along * new Vector3(offset, 0f, 0f), along, 2);
                return;
            }
            // 吃一半：頭在盤子裡、柄架在盤緣上往客人那邊翹起來（俯仰角照盤子的深度：平盤 10 度、咖哩盤 18 度、焗烤盤 26 度）
            float pitch = meal == RestaurantMeal.Curry ? 18f : meal == RestaurantMeal.Gratin ? 26f : 10f;
            // 柄朝兩側（不是朝客人），才不會伸出桌緣
            if (fork) UtensilResting(k, new Vector3(-r * 0.30f, y, -r * 0.12f), Quaternion.Euler(pitch, 65f, 0f), 0);
            if (knife) UtensilResting(k, new Vector3(r * 0.30f, y, -r * 0.12f), Quaternion.Euler(pitch, -65f, 0f), 1);
            if (spoon) UtensilResting(k, new Vector3(r * 0.28f, y + 0.002f, -r * 0.06f), Quaternion.Euler(pitch, -70f, 0f), 2);
        }

        /// <summary>一支餐具（kind：0 叉子、1 刀子、2 湯匙），平放：頭朝 +Z、柄朝 −Z，原點在中間。</summary>
        static void UtensilFlat(RestaurantMeshKit k, Vector3 center, Quaternion rotation, int kind)
        {
            (float hw, float hl, float ew, float el, float et) = UtensilSize(kind);
            float total = hl + el;
            Vector3 handle = center + rotation * new Vector3(0f, 0.0015f, -total / 2f + hl / 2f);
            Vector3 head = center + rotation * new Vector3(0f, et / 2f, total / 2f - el / 2f);
            k.Box(handle, rotation, new Vector3(hw, 0.003f, hl), NoUv);
            k.Box(head, rotation, new Vector3(ew, et, el), NoUv);
        }

        /// <summary>靠在盤緣的餐具：頭在原點附近（盤子裡），柄往客人（−Z）那邊、往上翹（rotation 的俯仰）。</summary>
        static void UtensilResting(RestaurantMeshKit k, Vector3 head, Quaternion rotation, int kind)
        {
            (float hw, float hl, float ew, float el, float et) = UtensilSize(kind);
            Vector3 headCenter = head + rotation * new Vector3(0f, et / 2f, 0f);
            Vector3 handleCenter = head + rotation * new Vector3(0f, 0.0015f, -el / 2f - hl / 2f);
            k.Box(headCenter, rotation, new Vector3(ew, et, el), NoUv);
            k.Box(handleCenter, rotation, new Vector3(hw, 0.003f, hl), NoUv);
        }

        /// <summary>餐具的大小（同餐墊上本來的刀叉，見 RestaurantProps）：柄的寬和長、頭的寬、長、厚。</summary>
        static (float hw, float hl, float ew, float el, float et) UtensilSize(int kind)
        {
            switch (kind)
            {
                case 0: return (0.012f, 0.11f, 0.024f, 0.055f, 0.003f);
                case 1: return (0.014f, 0.09f, 0.017f, 0.10f, 0.003f);
                default: return (0.010f, 0.10f, 0.032f, 0.045f, 0.006f);
            }
        }

        /// <summary>
        /// 餐墊上本來的餐具（同 RestaurantProps 的擺法）：原點在餐墊中心的桌面上；叉子在左邊的餐巾上，刀子、湯匙在右邊。
        /// 沒有客人的座位三支都在（看起來和以前一模一樣）；吃飯時用過的那幾支移到盤子上，沒用到的留在這裡。
        /// </summary>
        /// <summary>
        /// 餐墊上本來的一支餐具（kind：0 叉子、1 刀子、2 湯匙）；napkin = true 時是摺好的餐巾和放在上面的叉子（佔地是兩個合起來的範圍）。
        /// 位置、大小照 RestaurantProps.NeatUtensils（零件的高度以餐墊的上面為 0）；餐巾的布紋照位置展開。
        /// </summary>
        static TabletopPiece BuildNeat(string name, bool napkin, int kind)
        {
            var p = new TabletopPiece(name, SlotCount);
            foreach (RestaurantProps.UtensilPlacement u in RestaurantProps.NeatUtensils)
            {
                if (u.Kind != kind) continue;
                // 叉子本來放在餐巾上（高 0.008）；餐巾拿走了就直接放在餐墊上
                Vector3 drop = (u.Kind == 0 && !napkin ? Vector3.down * RestaurantProps.NapkinThickness : Vector3.zero) + Vector3.down * RestaurantProps.MatSurface;
                foreach ((Vector3 center, Vector3 size) in u.Boxes()) p[Cutlery].Box(center + drop, Quaternion.identity, size, NoUv);
            }
            if (napkin)
            {
                Vector2 size = RestaurantProps.NapkinFootprint;
                p[Napkin].BoxPlanar(new Vector3(-RestaurantProps.NapkinSide, RestaurantProps.NapkinThickness / 2f, 0f), Quaternion.identity,
                    new Vector3(size.x, RestaurantProps.NapkinThickness, size.y));
            }
            return p.Finish(false);
        }

        // ================= 配菜 =================

        TabletopPiece BuildSide(RestaurantSide side, EatenState state)
        {
            string name = side == RestaurantSide.Soup ? "濃湯" : side == RestaurantSide.Salad ? "沙拉" : side == RestaurantSide.Rice ? "白飯" : "小餐包";
            var p = new TabletopPiece($"{name}（{StateName(state)}）", SlotCount);
            switch (side)
            {
                case RestaurantSide.Soup:
                    SoupCup(p, state);
                    return p.Finish(true, T.SoupSaucerRadius * 0.45f);
                case RestaurantSide.Salad:
                    SaladBowl(p, state);
                    return p.Finish(true, 0.030f);
                case RestaurantSide.Rice:
                {
                    float top = G.Plate(p[Ceramic], T.RicePlateRadius);
                    if (state == EatenState.Done)
                        for (int i = 0; i < 3; i++)
                            p[Food].Box(new Vector3(-0.02f + 0.015f * i, top + 0.0018f, 0.01f - 0.01f * i), Quaternion.Euler(0f, 40f * i, 0f), new Vector3(0.005f, 0.003f, 0.003f), F(Rice));
                    else
                        p[Food].Ellipsoid(new Vector3(0.004f, top, 0f), new Vector3(0.052f, 0.030f, 0.046f) * (state == EatenState.Fresh ? 1f : 0.70f), Quaternion.identity, 16, 5, 0f, Mathf.PI / 2f, F(Rice));
                    return p.Finish(true, T.RicePlateRadius * 0.45f);
                }
                default:
                {
                    float top = G.Plate(p[Ceramic], 0.078f);
                    int rolls = state == EatenState.Fresh ? 2 : state == EatenState.Half ? 1 : 0;
                    for (int i = 0; i < rolls; i++)
                        p[Food].Ellipsoid(new Vector3(-0.020f + 0.040f * i, top, 0.006f - 0.012f * i), new Vector3(0.028f, 0.022f, 0.022f), Quaternion.Euler(0f, 25f * i - 10f, 0f),
                            12, 6, -0.3f, Mathf.PI / 2f, F(BreadRoll));
                    if (state != EatenState.Done) p[Food].Box(new Vector3(0.030f, top + 0.004f, 0.034f), Quaternion.Euler(0f, 15f, 0f), new Vector3(0.016f, 0.008f, 0.012f), F(Butter));
                    else G.Crumbs(p[Food], new Vector3(0f, top, 0f), 0.07f, F(Crumbs));
                    return p.Finish(true, 0.035f);
                }
            }
        }

        /// <summary>濃湯：兩耳的湯杯放在杯碟上，杯碟上一根湯匙；玉米濃湯的液面、幾顆麵包丁和巴西里。</summary>
        static void SoupCup(TabletopPiece p, EatenState state)
        {
            G.Saucer(p[Ceramic], T.SoupSaucerRadius);
            float r = T.SoupCupRadius, h = T.SoupCupHeight;
            const float baseY = 0.007f, wall = 0.003f, bottom = 0.008f;
            p[Ceramic].Lathe(new Vector3(0f, baseY, 0f), Quaternion.identity, new[]
            {
                new Vector2(0f, 0f), new Vector2(0.030f, 0f), new Vector2(0.032f, 0.004f), new Vector2(r * 0.92f, h * 0.45f), new Vector2(r, h),
                new Vector2(r - wall, h - 0.0008f), new Vector2(r * 0.92f - wall, h * 0.45f), new Vector2(0.028f, bottom + 0.003f), new Vector2(0f, bottom),
            }, 18, NoUv);
            // 左右兩個小耳朵
            foreach (float s in new[] { -1f, 1f })
                p[Ceramic].Tube(new List<Vector3>
                {
                    new Vector3(s * (r - 0.002f), baseY + h * 0.80f, 0f), new Vector3(s * (r + 0.012f), baseY + h * 0.78f, 0f), new Vector3(s * (r + 0.010f), baseY + h * 0.50f, 0f),
                    new Vector3(s * (r * 0.94f), baseY + h * 0.45f, 0f),
                }, 0.0035f, 5, NoUv);
            float level = state == EatenState.Fresh ? 0.82f : state == EatenState.Half ? 0.45f : 0.14f;
            float y = baseY + Mathf.Lerp(bottom, h, level);
            float rr = Mathf.Lerp(0.028f, r - wall, Mathf.InverseLerp(bottom, h, y - baseY)) - 0.0005f;
            p[Food].FlatDisc(new Vector3(0f, y, 0f), rr, 16, F(Potage));
            if (state == EatenState.Fresh)
            {
                for (int i = 0; i < 4; i++)
                    p[Food].Box(new Vector3(-0.012f + 0.009f * i, y + 0.002f, 0.010f - 0.008f * (i % 3)), Quaternion.Euler(0f, 23f * i, 0f), Vector3.one * 0.006f, F(Croutons));
                p[Food].Box(new Vector3(0.006f, y + 0.0012f, -0.006f), Quaternion.Euler(0f, 30f, 0f), new Vector3(0.006f, 0.0012f, 0.005f), F(Parsley));
            }
            // 杯碟上的湯匙（在客人那一側，柄朝右）
            G.SpoonOnSaucer(p[Cutlery], T.SoupSaucerRadius, T.SaucerWell, NoUv, 1.1f);
        }

        /// <summary>沙拉：白瓷的小碗，生菜、一瓣番茄、兩片小黃瓜、淋一點沙拉醬。</summary>
        static void SaladBowl(TabletopPiece p, EatenState state)
        {
            float r = T.SaladBowlRadius, h = T.SaladBowlHeight;
            p[Ceramic].Lathe(Vector3.zero, Quaternion.identity, new[]
            {
                new Vector2(0f, 0f), new Vector2(0.026f, 0f), new Vector2(0.028f, 0.005f), new Vector2(r * 0.85f, h * 0.55f), new Vector2(r, h),
                new Vector2(r - 0.003f, h - 0.001f), new Vector2(r * 0.85f - 0.003f, h * 0.55f), new Vector2(0.024f, 0.009f), new Vector2(0f, 0.008f),
            }, 18, NoUv);
            if (state == EatenState.Done)
            {
                p[Food].Box(new Vector3(0.006f, 0.010f, 0.004f), Quaternion.Euler(-10f, 30f, 8f), new Vector3(0.024f, 0.003f, 0.016f), F(Lettuce));
                return;
            }
            float s = state == EatenState.Fresh ? 1f : 0.70f;
            p[Food].Ellipsoid(new Vector3(0f, h * 0.45f, 0f), new Vector3(0.048f, 0.030f, 0.048f) * s, Quaternion.identity, 12, 5, 0f, Mathf.PI / 2f, F(Lettuce));
            for (int i = 0; i < 5; i++)
            {
                float a = i * 72f;
                Quaternion leaf = Quaternion.Euler(-25f, a, 0f);
                p[Food].Box(new Vector3(0f, h * 0.70f * s, 0f) + Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0f, 0.022f * s), leaf, new Vector3(0.028f, 0.003f, 0.026f) * s, F(Lettuce));
            }
            if (state == EatenState.Fresh)
            {
                p[Food].Prism(new Vector3(0.012f, h * 0.78f, -0.006f), Quaternion.Euler(0f, 30f, 0f), new[] { new Vector2(-0.012f, -0.008f), new Vector2(0.012f, -0.008f), new Vector2(0f, 0.010f) }, 0.014f, F(Tomato));
                foreach (float x in new[] { -0.016f, -0.004f })
                    p[Food].Cylinder(new Vector3(x, h * 0.80f, 0.014f), new Vector3(x, h * 0.80f + 0.003f, 0.014f), 0.010f, 10, F(Cucumber));
            }
            p[Food].Ellipsoid(new Vector3(-0.004f, h * 0.45f + 0.028f * s, 0.002f), new Vector3(0.014f, 0.004f, 0.012f), Quaternion.identity, 8, 3, 0f, Mathf.PI / 2f, F(Dressing));
        }

        // ================= 飲料、甜點 =================

        /// <summary>飯後的咖啡、紅茶：杯子、杯碟、杯碟上的小湯匙。</summary>
        static TabletopPiece HotDrink(bool tea, DrinkLevel level)
        {
            var p = new TabletopPiece(tea ? "紅茶" : "咖啡", SlotCount);
            G.Saucer(p[Ceramic], T.SaucerRadius);
            if (tea) G.CupWithHandle(p, T.SaucerWell, T.TeaCupRimRadius, T.TeaCupHeight, 0.026f, 0.78f, level, F(Tea), F(CoffeeStain), wide: true);
            else G.CupWithHandle(p, T.SaucerWell, T.CupRimRadius, T.CupHeight, T.CupFootRadius, 0.80f, level, F(Coffee), F(CoffeeStain));
            G.SpoonOnSaucer(p[Cutlery], T.SaucerRadius, T.SaucerWell, NoUv);
            return p.Finish(true, T.SaucerRadius * 0.45f);
        }

        /// <summary>柳橙汁、冰紅茶：直筒的玻璃杯、裡面的飲料、一根吸管。</summary>
        static TabletopPiece ColdDrink(bool juice, DrinkLevel level)
        {
            var p = new TabletopPiece(juice ? "柳橙汁" : "冰紅茶", SlotCount);
            float r = T.JuiceGlassRadius, h = T.JuiceGlassHeight;
            const float bottom = 0.008f;
            p[Glass].Lathe(Vector3.zero, Quaternion.identity, new[]
            {
                new Vector2(0f, 0f), new Vector2(r - 0.003f, 0f), new Vector2(r, 0.004f), new Vector2(r, h), new Vector2(r - 0.0025f, h - 0.0005f),
                new Vector2(r - 0.0025f, bottom + 0.002f), new Vector2(r - 0.005f, bottom), new Vector2(0f, bottom),
            }, 16, NoUv);
            float level01 = G.LevelFraction(level);
            float top = level01 > 0f ? Mathf.Lerp(bottom + 0.010f, h * 0.84f, level01) : bottom + 0.004f;
            p[Food].Lathe(new Vector3(0f, bottom + 0.0005f, 0f), Quaternion.identity, new[]
            {
                new Vector2(r - 0.0035f, 0f), new Vector2(r - 0.0035f, top - bottom - 0.0005f), new Vector2(0f, top - bottom - 0.0005f),
            }, 14, F(level01 > 0f ? (juice ? Juice : IcedTea) : CoffeeStain));
            var a = new Vector3(0.008f, bottom + 0.003f, 0.004f);
            var b = new Vector3(0.026f, bottom + 0.003f + 0.17f, 0.010f);
            p[Food].Tube(new List<Vector3> { a, b }, T.StrawRadius, 6, F(Cream));
            return p.Finish(true, r);
        }

        TabletopPiece BuildDessert(RestaurantDessert dessert, EatenState state)
        {
            string name = dessert == RestaurantDessert.Pudding ? "布丁" : dessert == RestaurantDessert.IceCream ? "香草冰淇淋" : "草莓蛋糕";
            var p = new TabletopPiece($"{name}（{StateName(state)}）", SlotCount);
            switch (dessert)
            {
                case RestaurantDessert.Pudding:
                {
                    float top = G.Plate(p[Ceramic], T.SmallPlateRadius);
                    G.Pudding(p[Food], new Vector3(0f, top, 0f), state, F(Caramel), F(Custard), F(Cream), F(Cherry));
                    G.Utensil(p[Cutlery], new Vector3(T.SmallPlateRadius * 0.55f, top + 0.0012f, -0.006f), state == EatenState.Done ? -40f : 0f, true, 0.085f, NoUv);
                    return p.Finish(true, T.SmallPlateRadius * 0.45f);
                }
                case RestaurantDessert.IceCream:
                {
                    // 小杯碟上的玻璃冰淇淋杯（有腳的小碗）、一球香草冰淇淋、一片威化餅、長湯匙
                    G.Saucer(p[Ceramic], 0.065f);
                    const float baseY = 0.007f;
                    p[Glass].Lathe(new Vector3(0f, baseY, 0f), Quaternion.identity, new[]
                    {
                        new Vector2(0f, 0f), new Vector2(0.026f, 0f), new Vector2(0.026f, 0.004f), new Vector2(0.008f, 0.010f), new Vector2(0.008f, 0.024f),
                        new Vector2(0.030f, 0.034f), new Vector2(0.042f, 0.058f), new Vector2(0.039f, 0.058f), new Vector2(0.027f, 0.038f), new Vector2(0f, 0.034f),
                    }, 16, NoUv);
                    if (state != EatenState.Done)
                    {
                        float s = state == EatenState.Fresh ? 1f : 0.6f;
                        p[Food].Ellipsoid(new Vector3(0f, baseY + 0.050f, 0f), new Vector3(0.030f, 0.026f, 0.030f) * s, Quaternion.identity, 14, 7, -0.5f, Mathf.PI / 2f, F(Vanilla));
                        if (state == EatenState.Fresh)
                            p[Food].Box(new Vector3(0.016f, baseY + 0.074f, 0.004f), Quaternion.Euler(0f, 20f, -25f), new Vector3(0.006f, 0.040f, 0.026f), F(Wafer));
                    }
                    else p[Food].FlatDisc(new Vector3(0f, baseY + 0.0346f, 0f), 0.020f, 12, F(Vanilla));
                    G.Utensil(p[Cutlery], new Vector3(0.045f, 0.012f, -0.030f), -60f, true, 0.10f, NoUv);
                    return p.Finish(true, 0.03f);
                }
                default:
                {
                    // 草莓蛋糕：一片三角形的鮮奶油蛋糕（海綿、鮮奶油夾層、頂上一顆草莓），盤子上一支叉子
                    float top = G.Plate(p[Ceramic], T.CakePlateRadius);
                    if (state != EatenState.Done)
                    {
                        float len = state == EatenState.Fresh ? 0.075f : 0.042f;
                        const float half = 17f * Mathf.Deg2Rad;
                        float front = 0.075f - len;
                        var outline = new List<Vector2>();
                        if (front < 0.004f) outline.Add(Vector2.zero);
                        else
                        {
                            outline.Add(new Vector2(-Mathf.Sin(half) * front, Mathf.Cos(half) * front));
                            outline.Add(new Vector2(Mathf.Sin(half) * front, Mathf.Cos(half) * front));
                        }
                        for (int i = 0; i <= 3; i++)
                        {
                            float ang = Mathf.Lerp(half, -half, i / 3f);
                            outline.Add(new Vector2(Mathf.Sin(ang) * 0.075f, Mathf.Cos(ang) * 0.075f));
                        }
                        var o = new Vector3(-0.004f, top, -0.042f);
                        p[Food].Prism(o, Quaternion.identity, outline, 0.016f, F(Sponge));
                        p[Food].Prism(o + Vector3.up * 0.016f, Quaternion.identity, outline, 0.008f, F(Cream));
                        p[Food].Prism(o + Vector3.up * 0.024f, Quaternion.identity, outline, 0.016f, F(Sponge));
                        p[Food].Prism(o + Vector3.up * 0.040f, Quaternion.identity, outline, 0.006f, F(Cream));
                        p[Food].Ellipsoid(o + new Vector3(0f, 0.054f, 0.060f), new Vector3(0.010f, 0.012f, 0.010f), Quaternion.identity, 8, 5, -Mathf.PI / 2f, Mathf.PI / 2f, F(Strawberry));
                    }
                    else G.Crumbs(p[Food], new Vector3(0f, top, 0f), T.CakePlateRadius, F(Cream));
                    G.Utensil(p[Cutlery], new Vector3(state == EatenState.Done ? 0.010f : T.CakePlateRadius * 0.55f, top + 0.0012f, -0.006f),
                        state == EatenState.Done ? -40f : 0f, false, 0.10f, NoUv);
                    return p.Finish(true, T.CakePlateRadius * 0.45f);
                }
            }
        }
    }
}
