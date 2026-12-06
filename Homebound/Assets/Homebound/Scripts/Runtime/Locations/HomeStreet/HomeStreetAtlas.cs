using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>住宅窗戶的樣子（窗戶貼圖集裡的一格）。</summary>
    public enum HomeStreetWindowLook
    {
        /// <summary>暖色的燈、拉上蕾絲窗簾。</summary>
        WarmCurtain,
        /// <summary>白色的燈（日本住宅常見的晝光色吸頂燈），窗簾拉開一邊。</summary>
        CoolOpen,
        /// <summary>暖色的燈、拉下百葉窗。</summary>
        WarmBlinds,
        /// <summary>毛玻璃（浴室、樓梯間），白色的燈。</summary>
        Frosted,
        /// <summary>沒開燈：暗的玻璃。</summary>
        Dark,
        /// <summary>沒開燈、拉上窗簾。</summary>
        DarkCurtain,
        /// <summary>關上的防雨板（雨戸），晚上很常見。</summary>
        StormShutter,
        /// <summary>只開著電視：偏藍、很暗。</summary>
        TvGlow,
    }

    /// <summary>
    /// 一張貼圖放很多格的「貼圖集」：住宅的窗戶（8 種樣子）、自動販賣機的樣品展示面板（2 種）、遠景大樓的外牆。
    /// 每種都有底色貼圖和發光貼圖；全部窗戶共用一個材質，可以合併成一個網格。
    /// </summary>
    public static class HomeStreetAtlas
    {
        const int Cell = 128;
        const int WindowColumns = 4;
        const int WindowRows = 2;

        /// <summary>這種窗戶在貼圖集裡的範圍（UV）。</summary>
        public static Rect WindowUv(HomeStreetWindowLook look)
        {
            int i = (int)look;
            int col = i % WindowColumns, row = i / WindowColumns;
            const float inset = 0.5f / (Cell * WindowColumns); // 避免取樣到隔壁那一格
            return Rect.MinMaxRect((float)col / WindowColumns + inset, (float)row / WindowRows + inset * 2f,
                (float)(col + 1) / WindowColumns - inset, (float)(row + 1) / WindowRows - inset * 2f);
        }

        /// <summary>亮著燈的窗戶樣子（晚上 7–8 點，住宅約一半的窗戶亮著）。</summary>
        public static bool IsLit(HomeStreetWindowLook look) =>
            look == HomeStreetWindowLook.WarmCurtain || look == HomeStreetWindowLook.CoolOpen || look == HomeStreetWindowLook.WarmBlinds
            || look == HomeStreetWindowLook.Frosted || look == HomeStreetWindowLook.TvGlow;

        /// <summary>隨機挑一種窗戶的樣子：約 45% 亮著燈，其餘是暗的、拉上窗簾或關上防雨板。</summary>
        public static HomeStreetWindowLook RandomLook(System.Random random, bool small)
        {
            double r = random.NextDouble();
            if (small) return r < 0.35 ? HomeStreetWindowLook.Frosted : (r < 0.8 ? HomeStreetWindowLook.Dark : HomeStreetWindowLook.DarkCurtain);
            if (r < 0.17) return HomeStreetWindowLook.WarmCurtain;
            if (r < 0.31) return HomeStreetWindowLook.CoolOpen;
            if (r < 0.40) return HomeStreetWindowLook.WarmBlinds;
            if (r < 0.45) return HomeStreetWindowLook.TvGlow;
            if (r < 0.66) return HomeStreetWindowLook.Dark;
            if (r < 0.80) return HomeStreetWindowLook.DarkCurtain;
            return HomeStreetWindowLook.StormShutter;
        }

        /// <summary>自動販賣機展示面板的第 variant 種（UV）。</summary>
        public static Rect VendingUv(int variant)
        {
            int v = variant % 2;
            return Rect.MinMaxRect(v * 0.5f + 0.002f, 0.002f, v * 0.5f + 0.498f, 0.998f);
        }

        // ---- 窗戶 ----

        /// <summary>窗戶貼圖集（512 × 256：4 × 2 格）。窗框是鋁門窗（引き違い窗：中間兩片窗扇重疊）。</summary>
        public static void CreateWindows(int seed, out Texture2D albedo, out Texture2D light)
        {
            int width = Cell * WindowColumns, height = Cell * WindowRows;
            albedo = HomeStreetMaterials.NewTexture("WindowAlbedo", width, height, clamp: true);
            light = HomeStreetMaterials.NewTexture("WindowLight", width, height, clamp: true);
            var a = new Color[width * height];
            var l = new Color[width * height];
            for (int look = 0; look < WindowColumns * WindowRows; look++)
            {
                int ox = (look % WindowColumns) * Cell, oy = (look / WindowColumns) * Cell;
                for (int y = 0; y < Cell; y++)
                {
                    for (int x = 0; x < Cell; x++)
                    {
                        WindowPixel((HomeStreetWindowLook)look, x, y, seed, out Color c, out Color e);
                        int i = (oy + y) * width + ox + x;
                        a[i] = c;
                        l[i] = e;
                    }
                }
            }
            HomeStreetMaterials.Finish(albedo, a);
            HomeStreetMaterials.Finish(light, l);
        }

        static void WindowPixel(HomeStreetWindowLook look, int x, int y, int seed, out Color albedo, out Color emission)
        {
            const int frame = 6;
            bool single = look == HomeStreetWindowLook.Frosted;
            bool outer = x < frame || x >= Cell - frame || y < frame || y >= Cell - frame;
            bool meeting = !single && x >= Cell / 2 - 3 && x < Cell / 2 + 3;
            var sash = new Color(0.55f, 0.53f, 0.50f, 1f);
            emission = Color.black;
            if (outer || meeting)
            {
                albedo = outer && (x < 2 || y < 2 || x >= Cell - 2 || y >= Cell - 2) ? sash * 0.6f : sash;
                albedo.a = 1f;
                return;
            }

            float u = (float)x / Cell, v = (float)y / Cell;
            float noise = HomeStreetMaterials.Fbm(u, v, 4, 2, seed + (int)look);
            float folds = 0.5f + 0.5f * Mathf.Sin(x * 0.42f);
            float centre = 1f - Mathf.Abs(u - 0.5f) * 0.6f;
            switch (look)
            {
                case HomeStreetWindowLook.WarmCurtain:
                    albedo = new Color(0.30f, 0.26f, 0.20f);
                    emission = new Color(1f, 0.74f, 0.46f) * ((0.62f + 0.3f * folds) * centre);
                    if (y > Cell - 14) emission *= 0.55f; // 窗簾盒
                    break;
                case HomeStreetWindowLook.CoolOpen:
                    if (u < 0.36f)
                    {
                        albedo = new Color(0.22f, 0.22f, 0.24f);
                        emission = new Color(0.72f, 0.76f, 0.82f) * (0.35f + 0.25f * folds);
                    }
                    else
                    {
                        albedo = new Color(0.25f, 0.27f, 0.30f);
                        float glow = 1f - Mathf.Clamp01(Vector2.Distance(new Vector2(u, v), new Vector2(0.68f, 1.05f)) * 1.1f);
                        emission = new Color(0.86f, 0.93f, 1f) * (0.42f + 0.55f * glow);
                        if (v < 0.3f) emission *= 0.75f; // 窗台附近的家具擋住一點
                    }
                    break;
                case HomeStreetWindowLook.WarmBlinds:
                    albedo = new Color(0.32f, 0.28f, 0.22f);
                    emission = new Color(1f, 0.70f, 0.42f) * ((y / 4) % 2 == 0 ? 0.62f : 0.36f) * centre;
                    break;
                case HomeStreetWindowLook.Frosted:
                    albedo = new Color(0.32f, 0.34f, 0.36f);
                    emission = new Color(0.86f, 0.92f, 1f) * (0.55f + 0.15f * noise);
                    break;
                case HomeStreetWindowLook.Dark:
                    albedo = new Color(0.035f, 0.04f, 0.048f) * (0.8f + 0.5f * v + 0.3f * noise);
                    break;
                case HomeStreetWindowLook.DarkCurtain:
                    albedo = new Color(0.13f, 0.12f, 0.11f) * (0.7f + 0.3f * folds);
                    break;
                case HomeStreetWindowLook.StormShutter:
                    albedo = new Color(0.50f, 0.49f, 0.46f) * ((y % 7) < 1 ? 0.55f : 1f);
                    break;
                default: // TvGlow
                    albedo = new Color(0.06f, 0.06f, 0.08f);
                    emission = new Color(0.30f, 0.40f, 0.85f) * (0.22f + 0.2f * noise) * centre;
                    if (u > 0.72f && v < 0.45f) emission += new Color(0.6f, 0.4f, 0.2f) * 0.25f; // 角落的小檯燈
                    break;
            }
            albedo.a = 1f;
            emission.a = 1f;
        }

        // ---- 自動販賣機的展示面板 ----

        /// <summary>
        /// 自動販賣機的樣品展示面板（512 × 256：兩種，各 256 × 256）：背光的白底、3 排各 8 個樣品（罐裝、寶特瓶），
        /// 每排下面一條選擇鈕和價格顯示。樣品只有顏色和形狀，沒有任何品牌、文字。
        /// </summary>
        public static void CreateVendingDisplay(int seed, out Texture2D albedo, out Texture2D light)
        {
            const int size = 256;
            albedo = HomeStreetMaterials.NewTexture("VendingAlbedo", size * 2, size, clamp: true);
            light = HomeStreetMaterials.NewTexture("VendingLight", size * 2, size, clamp: true);
            var a = new Color[size * 2 * size];
            var l = new Color[size * 2 * size];
            Color[] palette =
            {
                new Color(0.35f, 0.55f, 0.25f), new Color(0.45f, 0.28f, 0.16f), new Color(0.25f, 0.45f, 0.80f), new Color(0.95f, 0.62f, 0.15f),
                new Color(0.80f, 0.22f, 0.20f), new Color(0.92f, 0.92f, 0.90f), new Color(0.12f, 0.12f, 0.14f), new Color(0.80f, 0.68f, 0.30f),
                new Color(0.55f, 0.75f, 0.85f), new Color(0.70f, 0.45f, 0.60f),
            };
            for (int variant = 0; variant < 2; variant++)
            {
                var random = new System.Random(seed + variant * 17);
                int ox = variant * size;
                // 背光的白底
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float v = 0.93f + 0.07f * Mathf.Sin(y / (float)size * Mathf.PI);
                        Set(a, l, ox + x, y, size * 2, new Color(v, v, v * 1.02f));
                    }
                const int rows = 3;
                const int slots = 8;
                const int rowHeight = size / rows;
                const int margin = 10;
                int slotWidth = (size - margin * 2) / slots;
                for (int r = 0; r < rows; r++)
                {
                    int rowBottom = size - (r + 1) * rowHeight; // 從上面數第 r 排
                    // 選擇鈕和價格那一條（深色），在每排的最下面
                    for (int y = rowBottom + 2; y < rowBottom + 16; y++)
                        for (int x = margin - 4; x < size - margin + 4; x++)
                            Set(a, l, ox + x, y, size * 2, new Color(0.12f, 0.12f, 0.13f));
                    for (int s = 0; s < slots; s++)
                    {
                        int cx = margin + s * slotWidth + slotWidth / 2;
                        // 價格顯示（綠色的小燈）和按鈕（白色）
                        for (int y = rowBottom + 9; y < rowBottom + 13; y++)
                            for (int x = cx - 8; x < cx + 2; x++)
                                Set(a, l, ox + x, y, size * 2, new Color(0.35f, 0.95f, 0.45f));
                        for (int y = rowBottom + 4; y < rowBottom + 8; y++)
                            for (int x = cx - 5; x < cx + 5; x++)
                                Set(a, l, ox + x, y, size * 2, new Color(0.85f, 0.88f, 0.92f));
                        // 樣品：罐子或寶特瓶
                        Color body = palette[random.Next(palette.Length)];
                        Color band = Color.Lerp(body, Color.white, 0.55f);
                        bool bottle = random.NextDouble() < 0.5;
                        int baseY = rowBottom + 22;
                        int bodyHeight = bottle ? 36 : 30;
                        int halfWidth = bottle ? 9 : 8;
                        for (int y = baseY; y < baseY + bodyHeight; y++)
                            for (int x = cx - halfWidth; x < cx + halfWidth; x++)
                            {
                                bool label = y > baseY + bodyHeight / 3 && y < baseY + bodyHeight * 2 / 3;
                                float shade = 0.75f + 0.25f * Mathf.Cos((x - cx) / (float)halfWidth * 1.3f);
                                Set(a, l, ox + x, y, size * 2, (label ? band : body) * shade);
                            }
                        if (bottle)
                        {
                            for (int y = baseY + bodyHeight; y < baseY + bodyHeight + 10; y++)
                                for (int x = cx - 4; x < cx + 4; x++)
                                    Set(a, l, ox + x, y, size * 2, body * 0.9f);
                            for (int y = baseY + bodyHeight + 10; y < baseY + bodyHeight + 14; y++)
                                for (int x = cx - 3; x < cx + 3; x++)
                                    Set(a, l, ox + x, y, size * 2, new Color(0.9f, 0.9f, 0.9f));
                        }
                        else
                        {
                            for (int y = baseY + bodyHeight; y < baseY + bodyHeight + 3; y++)
                                for (int x = cx - 7; x < cx + 7; x++)
                                    Set(a, l, ox + x, y, size * 2, new Color(0.75f, 0.76f, 0.78f));
                        }
                    }
                }
            }
            HomeStreetMaterials.Finish(albedo, a);
            HomeStreetMaterials.Finish(light, l);
        }

        static void Set(Color[] albedo, Color[] light, int x, int y, int width, Color c)
        {
            if (x < 0 || x >= width || y < 0 || y >= albedo.Length / width) return;
            c.a = 1f;
            albedo[y * width + x] = c;
            light[y * width + x] = c;
        }

        // ---- 遠景的中高層住宅 ----

        /// <summary>
        /// 遠景的中高層住宅（マンション）外牆（512 × 512：8 × 8 格，一格 = 3 公尺寬、一層樓）：
        /// 樓板線、陽台的扶手、窗戶；約三成的窗戶亮著（多半是暖色）。
        /// </summary>
        public static void CreateFarFacade(int seed, out Texture2D albedo, out Texture2D light)
        {
            const int cell = 64;
            const int cells = 8;
            const int size = cell * cells;
            albedo = HomeStreetMaterials.NewTexture("FarFacadeAlbedo", size, size);
            light = HomeStreetMaterials.NewTexture("FarFacadeLight", size, size);
            var a = new Color[size * size];
            var l = new Color[size * size];
            var random = new System.Random(seed);
            for (int cy = 0; cy < cells; cy++)
            {
                for (int cx = 0; cx < cells; cx++)
                {
                    Color glow = Color.black;
                    double r = random.NextDouble();
                    if (r < 0.2) glow = new Color(1f, 0.76f, 0.48f);
                    else if (r < 0.3) glow = new Color(0.9f, 0.95f, 1f);
                    else if (r < 0.33) glow = new Color(0.5f, 0.6f, 1f);
                    glow *= 0.5f + (float)random.NextDouble() * 0.4f;
                    bool curtain = random.NextDouble() < 0.4;
                    for (int y = 0; y < cell; y++)
                    {
                        for (int x = 0; x < cell; x++)
                        {
                            int i = (cy * cell + y) * size + cx * cell + x;
                            bool slab = y < 5;
                            bool railing = y >= 5 && y < 20;
                            bool window = x >= 8 && x < 56 && y >= 12 && y < 52;
                            float val = slab ? 1.4f : (railing ? 1.15f : 0.8f);
                            Color e = Color.black;
                            if (window && !railing)
                            {
                                val = 0.3f;
                                e = glow * (curtain && (x / 3) % 2 == 0 ? 0.7f : 1f);
                            }
                            else if (window)
                            {
                                e = glow * 0.25f; // 扶手後面透出的光
                            }
                            a[i] = new Color(val, val, val, 1f);
                            e.a = 1f;
                            l[i] = e;
                        }
                    }
                }
            }
            HomeStreetMaterials.Finish(albedo, a);
            HomeStreetMaterials.Finish(light, l);
        }
    }
}
