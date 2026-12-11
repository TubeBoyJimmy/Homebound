using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Look
{
    /// <summary>一個可以選的顏色：代號（存檔用，不能改）、名稱（畫面上看的）、sRGB。</summary>
    public sealed class LookSwatch
    {
        public readonly string Id;
        public readonly string Name;
        public readonly Color32 Srgb;

        public LookSwatch(string id, string name, byte r, byte g, byte b)
        {
            Id = id;
            Name = name;
            Srgb = new Color32(r, g, b, 255);
        }

        public Color Linear => LookColor.FromSrgb255(Srgb.r, Srgb.g, Srgb.b);
        public Lab Lab => LookColor.ToLab(Linear);
    }

    /// <summary>一鍵換一套配色：髮色不動，每件衣服一個顏色。</summary>
    public sealed class LookPreset
    {
        public readonly string Id;
        public readonly string Name;
        public readonly string Note;
        public readonly Dictionary<LookPart, string> Colors;

        public LookPreset(string id, string name, string note, string outer, string tops, string bottoms, string shoes, string accessory)
        {
            Id = id;
            Name = name;
            Note = note;
            Colors = new Dictionary<LookPart, string>
            {
                [LookPart.Outer] = outer,
                [LookPart.Tops] = tops,
                [LookPart.Bottoms] = bottoms,
                [LookPart.Shoes] = shoes,
                [LookPart.Accessory] = accessory,
            };
        }
    }

    /// <summary>
    /// 她的造型（第八批 W4-C，2026-12-10）的數字，全部集中在這裡：顏色表、預設組合、微調的幅度、換色的限制、按鍵、檔名。
    /// 顏色的值是「那個部位主要的布料（或頭髮、虹膜）在白光下的顏色」：烘色時把那個部位最多的顏色換成它，其餘的明暗照比例跟著走。
    /// </summary>
    public static class LookSpec
    {
        // ---------------------------------------------------------------- 入口、檔案

        /// <summary>打開造型畫面的按鍵（L＝Look）。之後交辦的人會接到開新遊戲的流程和手機。</summary>
        public const string HotkeyText = "Ctrl+Shift+L";

        /// <summary>造型的小檔：放在存檔旁邊，檔名是存檔的檔名（不含副檔名）加上這個。save_slot1.json → save_slot1.look.json。</summary>
        public const string FileSuffix = ".look.json";

        /// <summary>分部位的覆寫設定（Resources 裡的 TextAsset，路徑不含副檔名）。</summary>
        public const string PartOverridesResource = "HbLook/LookPartOverrides";

        /// <summary>烘色的著色器（Resources 裡）。</summary>
        public const string BakeShaderResource = "HbLook/LookBake";

        // ---------------------------------------------------------------- 換色的做法（見 LookTransform）

        /// <summary>算統計時把貼圖縮到最長邊這麼大（像素）再讀回來。</summary>
        public const int StatsMaxSize = 256;

        /// <summary>
        /// 換色後最亮的顏色（線性，最大的那個通道）：遊戲的後製沒有色調映射、泛光從 1.0 開始（水族館 0.85），
        /// 乘客模型最白的襯衫、最亮的皮膚是 0.86–0.87，在每個地點都不會發光：換色後不超過它們。
        /// </summary>
        public const float MaxAlbedoLinear = 0.87f;

        /// <summary>明度的下限（OKLab L）：黑色也留一點層次，不要整片死黑。</summary>
        public const float MinLightness = 0.035f;

        /// <summary>明度往上、往下偏的部分，在剩下的空間的這個比例以內照原樣，超過才慢慢收（不會一刀切成一片白、一片黑）。</summary>
        public const float KneeFraction = 0.55f;

        /// <summary>
        /// 明暗的倍率：(目標的明度 ÷ 原本的明度) 的這個次方。1 是完全照乘法（像燈光：白布上的皺褶比黑布上的明顯），
        /// 0 是完全照加法。0.75：深色的衣服換成白色時皺褶看得出來（不會變成一片灰泥），淺色換成深色時也不會糊掉。
        /// </summary>
        public const float LightnessGamma = 0.75f;
        public const float LightnessScaleMin = 0.35f;
        public const float LightnessScaleMax = 3.2f;

        /// <summary>
        /// 明暗的倍率只用在「和那個材質主要顏色差這麼多以內」的部分（OKLab L）：皺褶、髮絲這種陰影的筆觸；
        /// 差更多的（白色的領子、黑色的滾邊這種本來就是另一個顏色的設計）超過的部分照原樣加上去，不放大也不壓扁。
        /// 同一件衣服的不同材質（外衣和翻領）之間的差別也是照原樣（翻領原本比外衣淺一點，換色後還是淺一點）。
        /// </summary>
        public const float ShadingRange = 0.10f;

        /// <summary>
        /// 描邊：明度、彩度都在這以下的算「一般的深色線」（OKLab），換色時不動（乘客模型的衣服和皮膚用同一個深紫灰的描邊 L 0.35、C 0.03）。
        /// 有顏色的描邊（照布的顏色調的）才跟著換。
        /// </summary>
        public const float PlainOutlineMaxL = 0.40f;
        public const float PlainOutlineMaxC = 0.04f;

        /// <summary>
        /// 原本的主要顏色彩度（OKLab C）在這兩個之間，從「照原樣加上色偏」平滑地換成「轉色相」：只有明顯有顏色的（磚紅、駝色）才轉色相。
        /// 帶一點點藍的黑髮（C 0.02）、海軍藍（C 0.037）這種幾乎沒有顏色的，色相沒有意義，轉了反而會把眉毛這類別的材質轉成相反的顏色（2026-12-10 實測：栗色的頭髮配了綠色的眉毛）。
        /// </summary>
        public const float SourceChromaMin = 0.035f;
        public const float SourceChromaMax = 0.07f;
        /// <summary>
        /// 原本的主要顏色彩度在這兩個之間開始「保護沒有顏色的細節」：海軍藍外套上白色的滾邊、黑色的扣子換色後還是白的、黑的
        /// （比這個顏色在同樣明度下應該有的彩度少很多的像素，少給目標的顏色）。黑髮、灰布不保護（不然髮絲會一塊有顏色一塊沒有）。
        /// </summary>
        public const float ProtectChromaMin = 0.02f;
        public const float ProtectChromaMax = 0.04f;
        /// <summary>色偏（不沿著主要顏色的那一份）最多放大幾倍：太大會把原本看不出來的雜色放大。</summary>
        public const float ChromaScaleMax = 2.0f;

        /// <summary>眉毛跟著髮色換的程度（0–1），和眉毛最亮可以到哪裡（比頭髮暗這麼多）。</summary>
        public const float BrowStrength = 0.7f;
        public const float BrowDarkerThanHair = 0.10f;
        /// <summary>睫毛、眼線跟著髮色換的程度：比眉毛少（睫毛太淺眼睛會沒有精神）。</summary>
        public const float LashStrength = 0.4f;
        public const float LashDarkerThanHair = 0.22f;

        // ---------------------------------------------------------------- 微調（深一點／淺一點、鮮豔一點／柔和一點）

        /// <summary>微調的級數：-2..+2。</summary>
        public const int FineSteps = 2;
        /// <summary>每一級明度差多少（OKLab L）。</summary>
        public const float ToneStep = 0.045f;
        /// <summary>每一級彩度乘多少（+1 級是 ×1.18，-1 級是 ×0.82）。</summary>
        public const float VividStep = 0.18f;

        /// <summary>彩度的上限（OKLab C）：不要螢光色。</summary>
        public const float MaxHairChroma = 0.13f;
        public const float MaxEyeChroma = 0.16f;
        public const float MaxClothChroma = 0.15f;

        // ---------------------------------------------------------------- 和皮膚的對比

        /// <summary>頭髮和皮膚在 OKLab 至少差這麼多（頭髮才不會和臉糊在一起）。</summary>
        public const float HairSkinMinDistance = 0.12f;
        /// <summary>頭髮至少比皮膚暗這麼多（OKLab L）。淺色頭髮微調得太淺時，烘色會自動壓回這裡。</summary>
        public const float HairBelowSkinLightness = 0.10f;
        /// <summary>量不到皮膚時當作這個膚色（動畫常見的淺膚色）。</summary>
        public static readonly Color32 DefaultSkinSrgb = new Color32(247, 222, 206, 255);

        /// <summary>測試用的幾種膚色（淺到小麥色）：每個髮色都要和它們有足夠的對比。</summary>
        public static readonly Color32[] TestSkinsSrgb =
        {
            new Color32(252, 234, 224, 255),
            new Color32(247, 222, 206, 255),
            new Color32(240, 205, 180, 255),
            new Color32(222, 184, 152, 255),
        };

        // ---------------------------------------------------------------- 顏色表

        /// <summary>髮色 12 種：自然的 8 種，加 4 種動畫裡常見但不螢光的。</summary>
        public static readonly LookSwatch[] HairColors =
        {
            new LookSwatch("black", "黑色", 34, 32, 38),
            new LookSwatch("dark_brown", "深棕色", 62, 44, 36),
            new LookSwatch("chestnut", "栗色", 104, 60, 42),
            new LookSwatch("ash_brown", "灰棕色", 108, 96, 88),
            new LookSwatch("milk_tea", "奶茶色", 160, 128, 104),
            new LookSwatch("flax", "亞麻色", 176, 158, 126),
            new LookSwatch("honey", "蜂蜜金", 194, 148, 82),
            new LookSwatch("silver_ash", "銀灰色", 164, 164, 170),
            new LookSwatch("blue_black", "深藍黑", 30, 36, 60),
            new LookSwatch("wine", "酒紅色", 92, 40, 50),
            new LookSwatch("lavender_ash", "灰紫色", 118, 104, 134),
            new LookSwatch("mint_ash", "薄荷灰", 118, 148, 138),
        };

        /// <summary>瞳色 10 種（兩眼一樣）。</summary>
        public static readonly LookSwatch[] EyeColors =
        {
            new LookSwatch("dark_brown", "深棕色", 74, 46, 34),
            new LookSwatch("brown", "棕色", 120, 76, 46),
            new LookSwatch("amber", "琥珀色", 178, 114, 40),
            new LookSwatch("hazel", "榛果色", 128, 110, 58),
            new LookSwatch("green", "綠色", 58, 118, 84),
            new LookSwatch("grey", "灰色", 118, 122, 128),
            new LookSwatch("blue_grey", "灰藍色", 90, 116, 142),
            new LookSwatch("blue", "藍色", 48, 96, 168),
            new LookSwatch("purple_grey", "紫灰色", 112, 92, 134),
            new LookSwatch("wine", "酒紅色", 126, 42, 58),
        };

        /// <summary>衣服 12 種（每一件都一樣的一排）：上班族和便服會有的顏色；白和黑做得出來。</summary>
        public static readonly LookSwatch[] ClothColors =
        {
            new LookSwatch("white", "白色", 238, 236, 232),
            new LookSwatch("ivory", "米白色", 232, 222, 200),
            new LookSwatch("light_grey", "淺灰色", 184, 184, 184),
            new LookSwatch("charcoal", "炭灰色", 72, 74, 78),
            new LookSwatch("black", "黑色", 30, 30, 33),
            new LookSwatch("navy", "海軍藍", 34, 43, 68),
            new LookSwatch("dusty_blue", "霧藍色", 122, 142, 168),
            new LookSwatch("camel", "駝色", 184, 146, 104),
            new LookSwatch("caramel", "焦糖色", 146, 96, 60),
            new LookSwatch("olive", "橄欖綠", 102, 104, 60),
            new LookSwatch("burgundy", "酒紅色", 100, 36, 48),
            new LookSwatch("dusty_pink", "霧粉色", 210, 160, 160),
        };

        /// <summary>六組一鍵配色（髮色、瞳色不動）。</summary>
        public static readonly LookPreset[] Presets =
        {
            new LookPreset("autumn_commute", "秋天的通勤", "駝色的外套配米白和炭灰", outer: "camel", tops: "ivory", bottoms: "charcoal", shoes: "caramel", accessory: "burgundy"),
            new LookPreset("office", "上班的套裝", "海軍藍的套裝配白色的上衣", outer: "navy", tops: "white", bottoms: "navy", shoes: "black", accessory: "charcoal"),
            new LookPreset("weekend", "假日", "霧藍和白色，輕鬆一點", outer: "dusty_blue", tops: "white", bottoms: "ivory", shoes: "white", accessory: "dusty_pink"),
            new LookPreset("dark", "深色系", "黑和炭灰", outer: "black", tops: "charcoal", bottoms: "black", shoes: "black", accessory: "charcoal"),
            new LookPreset("earth", "大地色", "橄欖綠配焦糖色", outer: "olive", tops: "ivory", bottoms: "caramel", shoes: "caramel", accessory: "camel"),
            new LookPreset("winter_date", "冬天的約會", "酒紅的外套配米白和黑", outer: "burgundy", tops: "ivory", bottoms: "black", shoes: "black", accessory: "ivory"),
        };

        /// <summary>這個部位的顏色表（不能選的部位回傳空的）。</summary>
        public static LookSwatch[] SwatchesFor(LookPart part)
        {
            switch (part)
            {
                case LookPart.Hair: return HairColors;
                case LookPart.Eyes: return EyeColors;
                case LookPart.Tops:
                case LookPart.Bottoms:
                case LookPart.Outer:
                case LookPart.Shoes:
                case LookPart.Accessory:
                    return ClothColors;
                // 膚色只有男主角（你的造型）用：她的造型不會問這個部位
                case LookPart.Skin: return PlayerLookSpec.SkinTones;
                default: return new LookSwatch[0];
            }
        }

        public static LookSwatch FindSwatch(LookPart part, string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (LookSwatch s in SwatchesFor(part))
                if (s.Id == id) return s;
            return null;
        }

        public static LookPreset FindPreset(string id)
        {
            foreach (LookPreset p in Presets)
                if (p.Id == id) return p;
            return null;
        }

        public static float MaxChromaFor(LookPart part)
        {
            switch (part)
            {
                case LookPart.Hair: return MaxHairChroma;
                case LookPart.Eyes: return MaxEyeChroma;
                case LookPart.Skin: return PlayerLookSpec.MaxSkinChroma;
                default: return MaxClothChroma;
            }
        }

        // ---------------------------------------------------------------- 畫面

        /// <summary>造型畫面的左欄（部位）、右欄（顏色）的寬度（介面座標）。</summary>
        public const float LeftColumnWidth = 300f;
        public const float RightColumnWidth = 420f;
        /// <summary>服裝頁（衣櫃）的左欄寬一點：每一套有兩個勾選框和「今天改穿這一套」。</summary>
        public const float OutfitColumnWidth = 410f;

        // ---------------------------------------------------------------- 她的衣櫃（第八批 W4-G）

        /// <summary>每隔幾秒看一次採用清單（approved.json）有沒有改過（只看檔案的修改時間）。</summary>
        public const float CatalogCheckSeconds = 2f;

        /// <summary>背景生成她意外沒有成功（不是讀壞）時，過幾秒再試。</summary>
        public const float RetrySeconds = 5f;
        /// <summary>顏色方塊的大小。</summary>
        public const float SwatchSize = 58f;
        /// <summary>造型畫面的字級。</summary>
        public const int FontSize = 15;
    }
}
