namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 桌上的器皿和食物的尺寸（公尺；咖啡廳、餐廳的客人桌上共用）。數字後面註明來源（2026-12-10 查的），「推估」是沒有查到可靠來源、照常見商品估的。
    /// 來源的網址和更多說明在 tools-tables/results/reference.md。
    /// [W1] 日本業務用的咖啡杯組 180 ml：杯口直徑 82 × 高 75 mm、杯碟直徑 150 × 高 22 mm（askul 的商品頁）
    /// [W2] 日本業務用的咖啡杯組 200 ml：杯口直徑 90 × 高 65 mm、杯碟直徑 150 × 高 23 mm（askul 的商品頁）
    /// [W3] 濃縮咖啡杯（demitasse）：杯子直徑 60 × 高 55 mm、杯碟直徑 117 mm、56 ml（macaro-ni 的介紹）；英文維基 Demitasse：60–90 ml
    /// [W4] 業務用的強化玻璃杯：直徑 58 × 高 150 mm、285 cc（遠藤商事的型錄）
    /// [W5] 蛋糕盤 16–17 cm（macaro-ni）；整個的圓蛋糕 5 號 = 直徑約 15 cm
    /// [W6] 盤子的大小：麵包盤 16–18 cm、主菜的大盤約 27 cm、義大利麵盤 22–27 cm、分食的小盤 15 cm（飲食店ドットコム的專欄、樂天市場的說明頁）
    /// [W7] 咖哩盤：圓形外徑 220 × 高 30 mm、陶器的杯口 21.5 cm、橢圓 24.4 × 15.9 cm（mynavi 的比較文章）
    /// [W8] 焗烤盤（附底盤）：兩端的耳朵之間 21 × 寬 12 × 高 3.5 cm、350 cc（Creema 的作品頁）
    /// [J1] 文庫本 A6 105 × 148 mm、筆記本 A5 148 × 210 mm（JIS P 0138／ISO 216 的紙張尺寸）
    /// </summary>
    public static class TablewareSpec
    {
        // ---- 咖啡杯（喫茶店的熱咖啡） ----

        /// <summary>咖啡杯：杯口半徑 0.041（杯口直徑 82–90 mm [W1][W2]）、高 0.068（65–75 mm [W1][W2]）、圈足半徑 0.025（推估）。</summary>
        public const float CupRimRadius = 0.041f;
        public const float CupHeight = 0.068f;
        public const float CupFootRadius = 0.025f;
        /// <summary>杯碟：半徑 0.075（直徑 150 mm [W1][W2]）、高 0.018（20–23 mm [W1][W2]，含邊緣的高度；中間放杯子的凹處約 0.007）。</summary>
        public const float SaucerRadius = 0.075f;
        public const float SaucerHeight = 0.018f;
        public const float SaucerWell = 0.007f;

        /// <summary>濃縮咖啡杯（demitasse）：杯口半徑 0.030、高 0.055（Φ60 × 55 mm [W3]）；杯碟半徑 0.0585（Φ117 [W3]）。</summary>
        public const float DemitasseRimRadius = 0.030f;
        public const float DemitasseHeight = 0.055f;
        public const float DemitasseSaucerRadius = 0.0585f;

        /// <summary>紅茶杯：比咖啡杯寬、矮（杯口半徑 0.047、高 0.055，推估）；杯碟同咖啡杯。</summary>
        public const float TeaCupRimRadius = 0.047f;
        public const float TeaCupHeight = 0.055f;

        /// <summary>馬克杯（拿鐵；吧台上做手沖的那個）：半徑 0.041、高 0.090（推估；吧台的馬克杯是 0.04 × 0.085，<c>BaristaLayout.MugRadius</c>）。</summary>
        public const float MugRadius = 0.041f;
        public const float MugHeight = 0.090f;

        // ---- 冰飲 ----

        /// <summary>冰飲的玻璃杯：杯口半徑 0.036、杯底半徑 0.030、高 0.13（約 330 ml；業務用的細長款 φ58 × 150 mm、285 cc [W4]，喫茶店的冰咖啡杯粗一點，推估）。</summary>
        public const float GlassTopRadius = 0.036f;
        public const float GlassBottomRadius = 0.030f;
        public const float GlassHeight = 0.13f;
        /// <summary>吸管：半徑 0.003、長 0.21（常見的標準吸管 21 cm，推估）。</summary>
        public const float StrawRadius = 0.003f;
        public const float StrawLength = 0.21f;
        /// <summary>紙杯墊：半徑 0.046、厚 0.002（推估）。</summary>
        public const float CoasterRadius = 0.046f;
        public const float CoasterThickness = 0.002f;

        // ---- 甜點、輕食的盤子和大小 ----

        /// <summary>蛋糕盤：半徑 0.080（16–17 cm [W5]）。</summary>
        public const float CakePlateRadius = 0.080f;
        /// <summary>布丁的小盤：半徑 0.070（推估）。</summary>
        public const float SmallPlateRadius = 0.070f;
        /// <summary>麵包盤（可頌、三明治）：半徑 0.090（パン皿 16–18 cm [W6]）。</summary>
        public const float BreadPlateRadius = 0.090f;
        /// <summary>起司蛋糕一片：5 號（直徑約 15 cm [W5]）切十等分的扇形，邊長 0.075、高 0.045（推估）。</summary>
        public const float CheesecakeLength = 0.075f;
        public const float CheesecakeHeight = 0.045f;
        /// <summary>磅蛋糕一片（橫放）：0.085 × 0.052、厚 0.018（推估）。</summary>
        public const float PoundCakeLength = 0.085f;
        public const float PoundCakeWidth = 0.052f;
        public const float PoundCakeThickness = 0.018f;
        /// <summary>布丁：底部半徑 0.034、頂部半徑 0.026、高 0.045（約 90 ml 的布丁杯倒扣，推估）。</summary>
        public const float PuddingBottomRadius = 0.034f;
        public const float PuddingTopRadius = 0.026f;
        public const float PuddingHeight = 0.045f;
        /// <summary>可頌：長約 0.12（推估）。</summary>
        public const float CroissantLength = 0.12f;
        /// <summary>三明治（吐司 10 × 10 cm 對切成三角形）：兩邊 0.095、厚 0.026（推估）。</summary>
        public const float SandwichLeg = 0.095f;
        public const float SandwichThickness = 0.026f;

        // ---- 隨身的東西 ----

        /// <summary>文庫本：0.105 × 0.148（A6 [J1]）、厚 0.015（推估）。</summary>
        public const float BookWidth = 0.105f;
        public const float BookLength = 0.148f;
        public const float BookThickness = 0.015f;
        /// <summary>手機：0.071 × 0.147 × 0.008（常見的 6.1 吋機型，推估）。</summary>
        public const float PhoneWidth = 0.071f;
        public const float PhoneLength = 0.147f;
        public const float PhoneThickness = 0.008f;
        /// <summary>筆記本：0.148 × 0.210（A5 [J1]）、厚 0.006（推估）。</summary>
        public const float NotebookWidth = 0.148f;
        public const float NotebookLength = 0.210f;
        public const float NotebookThickness = 0.006f;
        /// <summary>13 吋筆電：0.300 × 0.210 × 0.015，螢幕打開約 105 度（推估）。</summary>
        public const float LaptopWidth = 0.300f;
        public const float LaptopDepth = 0.210f;
        public const float LaptopThickness = 0.015f;
        public const float LaptopLidAngle = 105f;

        // ---- 餐廳 ----

        /// <summary>咖哩盤（有一點深度的圓盤）：半徑 0.120（外徑 22–24 cm [W7]）。</summary>
        public const float CurryPlateRadius = 0.120f;
        /// <summary>焗烤盤（橢圓、兩端有耳朵）：長 0.21、寬 0.12、高 0.035 [W8]；下面墊一個半徑 0.115 的盤子（推估）。</summary>
        public const float GratinLength = 0.21f;
        public const float GratinWidth = 0.12f;
        public const float GratinHeight = 0.035f;
        public const float GratinUnderplateRadius = 0.115f;
        /// <summary>湯杯（兩耳的濃湯杯）：杯口半徑 0.048、高 0.050，杯碟半徑 0.072（推估）。</summary>
        public const float SoupCupRadius = 0.048f;
        public const float SoupCupHeight = 0.050f;
        public const float SoupSaucerRadius = 0.072f;
        /// <summary>沙拉碗：半徑 0.060、高 0.045（推估）。</summary>
        public const float SaladBowlRadius = 0.060f;
        public const float SaladBowlHeight = 0.045f;
        /// <summary>白飯的平盤：半徑 0.090（6 寸、ライス皿 18 cm [W6]）。</summary>
        public const float RicePlateRadius = 0.090f;
        /// <summary>果汁、冰紅茶的玻璃杯（直筒）：半徑 0.034、高 0.12（推估；餐廳的水杯是 0.035 × 0.095）。</summary>
        public const float JuiceGlassRadius = 0.034f;
        public const float JuiceGlassHeight = 0.12f;
    }
}
