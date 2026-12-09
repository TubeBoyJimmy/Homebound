using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 咖啡廳桌上的東西（飲料、甜點、書、手機、筆電）和吧台上的點單用的調色盤：一張 8 × 8 格的小貼圖、一個材質，
    /// 每個零件整個用同一格的顏色（同 <see cref="RestaurantTextures.FoodColors"/> 的做法），所有東西合併成一個網格、一個 Draw Call。
    /// 沒有任何文字、標誌：書的封面、手機、筆電都是素色。
    /// </summary>
    public static class CafeTablePalette
    {
        public const int Cells = 8;

        // 飲料
        public const int Coffee = 0, Crema = 1, MilkFoam = 2, Tea = 3, IcedTea = 4, Juice = 5, Soda = 6, IceCream = 7, Cherry = 8, Straw = 9;
        // 甜點、輕食
        public const int CheeseBody = 10, CheeseTop = 11, Sponge = 12, Crust = 13, Custard = 14, Caramel = 15, Cream = 16, CroissantLight = 17,
            CroissantDark = 18, Bread = 19, Egg = 20, Ham = 21, Lettuce = 22, Tomato = 23, Crumbs = 24, Metal = 25;
        // 隨身的東西
        public const int CoverNavy = 26, CoverRed = 27, CoverGreen = 28, CoverMustard = 29, Pages = 30, PhoneGlass = 31, PhoneGray = 32, PhonePink = 33,
            LaptopSilver = 34, LaptopDark = 35, Keys = 36, Kraft = 37, NotePaper = 38, Pen = 39, Coaster = 40;
        // 吧台上的點單、累計的小黑板
        public const int Card = 41, Ink = 42, Red = 43, Gold = 44, Wood = 45, Slate = 46, Chalk = 47, PlanGray = 48, Highlight = 49, Clip = 50,
            CoffeeStain = 51, Bookmark = 52, MelonSoda = 53, Water = 54;

        /// <summary>調色盤的顏色（索引 = 在貼圖上的位置）。</summary>
        public static readonly Color[] Colors =
        {
            new Color(0.13f, 0.07f, 0.04f), // 0 咖啡
            new Color(0.58f, 0.38f, 0.21f), // 1 咖啡的油脂（crema）、拿鐵
            new Color(0.90f, 0.85f, 0.76f), // 2 奶泡
            new Color(0.52f, 0.22f, 0.06f), // 3 紅茶
            new Color(0.62f, 0.30f, 0.09f), // 4 冰紅茶
            new Color(0.96f, 0.56f, 0.10f), // 5 柳橙汁
            new Color(0.30f, 0.78f, 0.26f), // 6 哈密瓜汽水（綠）
            new Color(0.97f, 0.94f, 0.83f), // 7 香草冰淇淋
            new Color(0.78f, 0.06f, 0.10f), // 8 櫻桃
            new Color(0.95f, 0.95f, 0.93f), // 9 吸管（白）
            new Color(0.97f, 0.86f, 0.58f), // 10 起司蛋糕
            new Color(0.60f, 0.35f, 0.14f), // 11 起司蛋糕烤過的表面
            new Color(0.96f, 0.80f, 0.40f), // 12 磅蛋糕的蛋糕體
            new Color(0.52f, 0.30f, 0.12f), // 13 蛋糕、派皮的烤色
            new Color(0.98f, 0.84f, 0.44f), // 14 布丁
            new Color(0.40f, 0.15f, 0.04f), // 15 焦糖
            new Color(0.98f, 0.97f, 0.93f), // 16 鮮奶油
            new Color(0.86f, 0.56f, 0.22f), // 17 可頌（淺）
            new Color(0.62f, 0.34f, 0.12f), // 18 可頌（深）
            new Color(0.96f, 0.92f, 0.82f), // 19 吐司
            new Color(0.98f, 0.87f, 0.42f), // 20 蛋沙拉
            new Color(0.92f, 0.60f, 0.58f), // 21 火腿
            new Color(0.46f, 0.72f, 0.26f), // 22 生菜
            new Color(0.84f, 0.16f, 0.10f), // 23 番茄
            new Color(0.80f, 0.62f, 0.36f), // 24 碎屑
            new Color(0.80f, 0.81f, 0.83f), // 25 湯匙、叉子
            new Color(0.15f, 0.20f, 0.36f), // 26 書（藏青）
            new Color(0.55f, 0.15f, 0.15f), // 27 書（暗紅）
            new Color(0.22f, 0.40f, 0.31f), // 28 書（深綠）
            new Color(0.76f, 0.60f, 0.26f), // 29 書（芥末黃）
            new Color(0.93f, 0.90f, 0.80f), // 30 書頁
            new Color(0.04f, 0.04f, 0.05f), // 31 手機的螢幕（沒亮）
            new Color(0.36f, 0.37f, 0.41f), // 32 手機（灰）
            new Color(0.82f, 0.70f, 0.74f), // 33 手機（粉）
            new Color(0.72f, 0.73f, 0.75f), // 34 筆電（銀）
            new Color(0.17f, 0.18f, 0.20f), // 35 筆電（深灰）
            new Color(0.07f, 0.07f, 0.08f), // 36 鍵盤
            new Color(0.68f, 0.52f, 0.34f), // 37 牛皮紙的筆記本
            new Color(0.95f, 0.95f, 0.93f), // 38 筆記本的紙
            new Color(0.10f, 0.12f, 0.30f), // 39 筆
            new Color(0.90f, 0.87f, 0.80f), // 40 杯墊（紙）
            new Color(0.97f, 0.95f, 0.89f), // 41 點單的卡片
            new Color(0.13f, 0.12f, 0.14f), // 42 墨（點單上的線）
            new Color(0.80f, 0.10f, 0.10f), // 43 紅（很棒的記號）
            new Color(0.86f, 0.64f, 0.16f), // 44 金（很棒的累計）
            new Color(0.42f, 0.27f, 0.16f), // 45 木頭（單夾的底座）
            new Color(0.12f, 0.14f, 0.13f), // 46 小黑板
            new Color(0.92f, 0.92f, 0.88f), // 47 粉筆
            new Color(0.66f, 0.64f, 0.60f), // 48 點單上的平面圖（灰）
            new Color(0.95f, 0.42f, 0.08f), // 49 點單上點餐的那一桌（橘）
            new Color(0.70f, 0.71f, 0.73f), // 50 夾子（金屬）
            new Color(0.36f, 0.22f, 0.12f), // 51 杯底的咖啡漬
            new Color(0.68f, 0.10f, 0.14f), // 52 書籤的緞帶
            new Color(0.26f, 0.70f, 0.24f), // 53 汽水（喝到最後的顏色）
            new Color(0.80f, 0.86f, 0.88f), // 54 冰塊融化的水
        };

        /// <summary>第 index 格的 UV（格子正中間）。</summary>
        public static Vector2 Uv(int index)
        {
            int i = Mathf.Clamp(index, 0, Cells * Cells - 1);
            return new Vector2((i % Cells + 0.5f) / Cells, (i / Cells + 0.5f) / Cells);
        }

        public static Texture2D Texture(ApartmentOwnedAssets owned)
        {
            const int cell = 4;
            const int size = Cells * cell;
            var tex = owned.Add(new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "CafeTablePalette",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point,
            });
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int index = (y / cell) * Cells + x / cell;
                    pixels[y * size + x] = index < Colors.Length ? Colors[index] : Color.magenta;
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }
    }
}
