using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 餐廳客人桌上的東西（<see cref="RestaurantTables"/>）用到的數字，集中在這裡。器皿的尺寸在 <see cref="TablewareSpec"/>。
    /// 「推估」是照「看起來像真的在營業」調的。座標：每位客人自己的座標是「x：他的右手邊；y：從他面前的桌緣往桌子中間」（公尺）。
    /// </summary>
    public static class RestaurantTablesSpec
    {
        /// <summary>東西離桌緣至少 1 公分、東西和東西之間至少留 5 公釐。</summary>
        public const float EdgeMargin = 0.010f;
        public const float Gap = 0.005f;
        /// <summary>每個候選位置的隨機偏移（公尺、度）：主菜擺在餐墊中間，只偏一點點。</summary>
        public const float Jitter = 0.010f;
        public const float YawJitter = 8f;

        /// <summary>
        /// 一桌（一起來的人）吃到哪裡（權重）：剛上菜、吃到一半、吃完了（盤子還沒收）、飯後（盤子收走了，在喝咖啡、吃甜點）。
        /// 同一桌的人進度差不多；偶爾有一個人快一點或慢一點（<see cref="OwnPaceChance"/>）。
        /// </summary>
        public static readonly float[] StageWeights = { 24f, 40f, 18f, 18f };
        public const float OwnPaceChance = 0.2f;
        /// <summary>主菜（權重，順序同 <see cref="RestaurantMeal"/>）：蛋包飯、漢堡排、咖哩是洋食屋的招牌。</summary>
        public static readonly float[] MealWeights = { 20f, 20f, 14f, 20f, 14f, 12f };
        /// <summary>配菜的機率：濃湯、沙拉；漢堡排和炸蝦配白飯，焗烤配小餐包。</summary>
        public const float SoupChance = 0.45f;
        public const float SaladChance = 0.40f;
        public const float RiceChance = 0.65f;
        public const float BreadChance = 0.45f;
        /// <summary>柳橙汁、冰紅茶（吃飯的時候）。</summary>
        public const float ColdDrinkChance = 0.22f;
        /// <summary>飯後：咖啡或紅茶、甜點的機率；紅茶佔多少。</summary>
        public const float AfterMealDrinkChance = 0.9f;
        public const float TeaShare = 0.3f;
        public const float DessertChance = 0.65f;
        /// <summary>甜點（權重，順序同 <see cref="RestaurantDessert"/>）。</summary>
        public static readonly float[] DessertWeights = { 45f, 30f, 25f };

        // ---- 候選的位置（x：客人的右手邊；y：往桌子中間；都相對於那個座位的餐墊中心，照順序試） ----

        /// <summary>
        /// 配菜（湯杯、沙拉碗、白飯、麵包）：主菜的左邊（吃飯時餐巾已經拿去用、叉子在盤子上，左邊空出來）、右邊；
        /// 對面沒人坐時也可以放到桌子的另一半（後面三個）。
        /// </summary>
        public static readonly Vector2[] SideSpots =
        {
            new Vector2(-0.215f, 0.030f), new Vector2(-0.222f, -0.040f), new Vector2(-0.205f, 0.100f), new Vector2(0.220f, 0.030f),
            new Vector2(-0.130f, 0.300f), new Vector2(0.130f, 0.310f), new Vector2(0.000f, 0.330f),
        };
        /// <summary>果汁、冰紅茶：水杯旁邊（右後方），放不下就左邊。</summary>
        public static readonly Vector2[] ColdSpots =
        {
            new Vector2(0.245f, 0.115f), new Vector2(0.250f, 0.050f), new Vector2(-0.250f, 0.110f), new Vector2(0.080f, 0.300f),
        };
        /// <summary>飯後的咖啡、紅茶：盤子收走了，放在右手邊。</summary>
        public static readonly Vector2[] HotSpots =
        {
            new Vector2(0.140f, -0.020f), new Vector2(0.160f, 0.040f), new Vector2(0.120f, 0.080f), new Vector2(-0.150f, -0.010f),
        };
        /// <summary>甜點：正前方偏左。</summary>
        public static readonly Vector2[] DessertSpots =
        {
            new Vector2(-0.050f, 0.000f), new Vector2(-0.020f, 0.040f), new Vector2(-0.120f, 0.020f), new Vector2(0.040f, 0.080f),
        };
    }
}
