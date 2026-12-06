using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>車漆（虛構的常見顏色，不對應任何車廠的色名）。前 7 種是素色，其餘是金屬漆。</summary>
    public enum HomeStreetCarPaint
    {
        PearlWhite,
        White,
        Black,
        Red,
        Mint,
        Cream,
        SkyBlue,
        Silver,
        Gunmetal,
        Champagne,
        DarkBlue,
        Wine,
        Bronze,
        /// <summary>亮黑（B 柱的飾板、部分車的後照鏡）。</summary>
        GlossBlack,
    }

    /// <summary>車燈的燈殼（都是熄著的：停著的車晚上沒開燈，只有反光）。</summary>
    public enum HomeStreetLens
    {
        /// <summary>頭燈的燈殼：深灰色的透明殼。</summary>
        HeadHousing,
        /// <summary>頭燈裡的反射鏡、投射鏡片。</summary>
        HeadChrome,
        TailRed,
        TailDark,
        Amber,
        /// <summary>倒車燈（白）。</summary>
        Reverse,
        /// <summary>輪圈、輪蓋的銀色（和車燈同一個材質：亮面、不投影）。</summary>
        Wheel,
    }

    /// <summary>街道小物的顏色（霧面）：車牌、錶、信箱、名牌、瓦斯桶、配管蓋、標誌、電線桿上的牌子……都沒有文字。</summary>
    public enum HomeStreetColor
    {
        PlateWhite,
        PlateWhiteAged,
        PlateYellow,
        PlateFrame,
        MeterGray,
        MeterWhite,
        MeterDark,
        PipeBeige,
        PipeIvory,
        PipeGray,
        PropaneGray,
        PropaneCap,
        MailboxSilver,
        MailboxBrown,
        MailboxBlack,
        NameStone,
        NameWood,
        NameSlate,
        SignYellow,
        SignBlack,
        SignWhite,
        SignBlue,
        AdCream,
        AdGreen,
        AdRed,
        AdNavy,
        AdOrange,
        GuardYellow,
        Terracotta,
        PotDark,
        PotWhite,
        HoseGreen,
        PlasticWhite,
        TricycleRed,
        WoodDark,
        Concrete,
    }

    /// <summary>
    /// 調色盤材質：一張 8 × 8 的小貼圖（每個像素一個顏色、不做 mipmap、點取樣），用這個材質的零件不管什麼顏色都合併成同一個網格，
    /// 每個零件的頂點用自己那一格的貼圖座標（見 <see cref="HomeStreetMeshBuilder.AddBoxUv"/>、<see cref="HomeStreetMeshBuilder.AddSurface"/>）。
    /// 光滑度、金屬度是整個材質一樣的，所以車漆分素色、金屬漆兩個調色盤。
    /// </summary>
    public sealed class HomeStreetPalette
    {
        public const int Size = 8;

        public readonly Material Material;
        public readonly Texture2D Texture;

        public HomeStreetPalette(Material material, Texture2D texture)
        {
            Material = material;
            Texture = texture;
        }

        /// <summary>第 index 格的中心（貼圖座標）。</summary>
        public static Vector2 Uv(int index) => new Vector2((index % Size + 0.5f) / Size, (index / Size + 0.5f) / Size);

        /// <summary>把顏色排進 8 × 8 的貼圖（第 i 個顏色在第 i 格），其餘的格子是灰色。</summary>
        public static Texture2D CreateTexture(string name, Color[] colors)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point,
            };
            var pixels = new Color[Size * Size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = i < colors.Length ? colors[i] : Color.gray;
            for (int i = 0; i < pixels.Length; i++) pixels[i].a = 1f;
            tex.SetPixels(pixels);
            tex.Apply(false, false);
            return tex;
        }

        // ---- 顏色 ----

        /// <summary>車漆的顏色（第 i 個對應 <see cref="HomeStreetCarPaint"/> 的第 i 種）。</summary>
        public static readonly Color[] CarPaintColors =
        {
            new Color(0.84f, 0.84f, 0.81f), // 珍珠白
            new Color(0.88f, 0.88f, 0.87f), // 白
            new Color(0.025f, 0.025f, 0.03f), // 黑
            new Color(0.48f, 0.05f, 0.06f), // 紅
            new Color(0.55f, 0.72f, 0.64f), // 薄荷綠（輕自動車常見的淡色）
            new Color(0.80f, 0.74f, 0.60f), // 奶油色
            new Color(0.56f, 0.68f, 0.78f), // 淡藍
            new Color(0.60f, 0.61f, 0.63f), // 銀
            new Color(0.22f, 0.23f, 0.25f), // 鐵灰
            new Color(0.60f, 0.54f, 0.43f), // 香檳金
            new Color(0.08f, 0.12f, 0.24f), // 深藍
            new Color(0.30f, 0.05f, 0.08f), // 酒紅
            new Color(0.33f, 0.25f, 0.19f), // 古銅
            new Color(0.02f, 0.02f, 0.022f), // 亮黑
        };

        /// <summary>這種車漆是不是金屬漆（用金屬漆的調色盤）。</summary>
        public static bool IsMetallic(HomeStreetCarPaint paint) =>
            paint >= HomeStreetCarPaint.Silver && paint <= HomeStreetCarPaint.Bronze;

        public static readonly Color[] LensColors =
        {
            new Color(0.30f, 0.32f, 0.34f), // 頭燈的燈殼（透明的殼，裡面是銀色的反射鏡）
            new Color(0.86f, 0.87f, 0.89f), // 反射鏡、投射鏡片
            new Color(0.40f, 0.02f, 0.03f), // 尾燈
            new Color(0.16f, 0.01f, 0.02f), // 尾燈（深色的部分）
            new Color(0.78f, 0.40f, 0.05f), // 方向燈（琥珀色）
            new Color(0.62f, 0.63f, 0.64f), // 倒車燈
            new Color(0.58f, 0.59f, 0.61f), // 輪圈
        };

        public static readonly Color[] PropColors =
        {
            new Color(0.86f, 0.86f, 0.83f), // 車牌：白
            new Color(0.78f, 0.77f, 0.71f), // 車牌：舊一點的白
            new Color(0.88f, 0.74f, 0.16f), // 車牌：黃（輕自動車）
            new Color(0.05f, 0.05f, 0.055f), // 車牌框
            new Color(0.66f, 0.67f, 0.67f), // 錶：灰
            new Color(0.84f, 0.85f, 0.84f), // 錶：白
            new Color(0.12f, 0.12f, 0.13f), // 錶：深色的窗
            new Color(0.74f, 0.68f, 0.56f), // 配管蓋：米色
            new Color(0.86f, 0.84f, 0.78f), // 配管蓋：象牙白
            new Color(0.58f, 0.58f, 0.57f), // 配管蓋：灰
            new Color(0.62f, 0.64f, 0.66f), // 桶裝瓦斯：灰
            new Color(0.30f, 0.32f, 0.34f), // 桶裝瓦斯的護蓋
            new Color(0.66f, 0.67f, 0.68f), // 信箱：銀
            new Color(0.30f, 0.21f, 0.15f), // 信箱：咖啡色
            new Color(0.08f, 0.08f, 0.085f), // 信箱：黑
            new Color(0.70f, 0.68f, 0.63f), // 名牌：石材
            new Color(0.45f, 0.32f, 0.20f), // 名牌：木頭
            new Color(0.20f, 0.21f, 0.22f), // 名牌：深灰石板
            new Color(0.92f, 0.74f, 0.08f), // 標誌：黃
            new Color(0.04f, 0.04f, 0.045f), // 標誌：黑
            new Color(0.90f, 0.90f, 0.88f), // 標誌：白
            new Color(0.08f, 0.24f, 0.58f), // 標誌：藍
            new Color(0.88f, 0.85f, 0.74f), // 廣告：米白底
            new Color(0.14f, 0.45f, 0.26f), // 廣告：綠
            new Color(0.62f, 0.10f, 0.10f), // 廣告：紅
            new Color(0.10f, 0.14f, 0.30f), // 廣告：深藍
            new Color(0.85f, 0.45f, 0.10f), // 廣告：橘
            new Color(0.92f, 0.78f, 0.06f), // 支線的黃色護套
            new Color(0.55f, 0.27f, 0.17f), // 素燒花盆
            new Color(0.16f, 0.16f, 0.17f), // 深色花盆
            new Color(0.84f, 0.84f, 0.82f), // 白色花盆
            new Color(0.12f, 0.40f, 0.18f), // 水管（綠）
            new Color(0.88f, 0.88f, 0.86f), // 白色塑膠
            new Color(0.62f, 0.08f, 0.08f), // 兒童三輪車（紅）
            new Color(0.24f, 0.17f, 0.11f), // 深色木頭
            new Color(0.52f, 0.52f, 0.50f), // 水泥
        };
    }
}
