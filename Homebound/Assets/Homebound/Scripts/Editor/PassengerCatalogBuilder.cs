using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Homebound.Runtime.Content;
using Homebound.Runtime.Passengers;

namespace Homebound.Editor
{
    /// <summary>
    /// 建立（或更新）乘客母版的目錄 Assets/Homebound/Content/Passengers/PassengerCatalog.asset，並接到內容清單。
    /// 選單：Homebound → 重建乘客目錄。重建時沿用同一個資產檔（GUID 不變）。
    /// <list type="bullet">
    /// <item>名稱、年齡、造型取自 Codex 的來源紀錄（成品旁邊的 .provenance.json，2026-12-07 P0 版）；年齡段＝設定年齡 ± 5。</item>
    /// <item>材質組照 Codex 的材質命名（女款：外衣、翻領、縫線、滾邊、褲料；男款：HB_檔名_outer 等）。Codex 改了材質名稱時要跟著改。</item>
    /// <item>配色、髮色是先訂的預設值（docs/passenger-integration-plan.md §9），可以直接改這裡再重建，或在 Inspector 改資產。</item>
    /// <item>裙裝的 r16Verified 一律先是 false：Unity 的低角度檢查（含 VR 蹲低）通過之後，把代號和模型檔的 SHA-256 加進
    /// <see cref="R16VerifiedFiles"/> 再重建（打勾的是「那一個檔」，檔換了要重跑檢查）。</item>
    /// </list>
    /// </summary>
    public static class PassengerCatalogBuilder
    {
        const string FemaleSource = "基底：OLちゃん 2.00（burnett，VRoid Hub）。條款允許改造、再配布、性相關表現、商用，免署名。衣服由 Codex 製作；被衣服蓋住的身體已刪除。";
        const string MaleSource = "基底：officeMan（deth，VRoid Hub，版本 3621921732950747001）。條款允許改造、再配布、性相關表現、商用，免署名；禁止單獨販售模型。衣服由 Codex 製作。";

        public const string CatalogPath = "Assets/Homebound/Content/Passengers/PassengerCatalog.asset";

        /// <summary>
        /// 通過 R16 低角度檢查的裙裝：代號 → 通過檢查的那個模型檔的 SHA-256（完整格點的報告第二行會印出來）。
        /// 完整格點：unity command test run --mode playmode --include-explicit true --filter SkirtOutfits_FullGrid_WritesTheReport
        /// （測試 PassengerSkirtR16Tests；報告在 Logs/passenger-skirt-r16-代號.txt，結論要是「通過」）。
        /// <para>2026-12-07：f_sumi 的 v1.5（檔案 6ccc5d7a…）沒有通過——裙底從外面看不到（下襬有封底），
        /// 但坐著時內層最上面那一圈會在腰際露出一小條。</para>
        /// <para>2026-12-08：Codex 的 v1.6（檔案 ef9710d7…；內層上緣降低並收進裙腰）在主專案跑完整格點通過
        /// （21,000 個角度，裙底、腰際在桌面的高度和套用 VR 的保護之後都是 0；報告 E:/Dev/hb/passenger-hq-check/r16/full-grid-f_sumi-ef9710d7-main.txt）。</para>
        /// </summary>
        static readonly Dictionary<string, string> R16VerifiedFiles = new Dictionary<string, string>
        {
            { "f_sumi", "ef9710d71355f157dce80d79d45624fe86a16800abf6b0d51645d92b38fd272c" },
        };

        [MenuItem("Homebound/重建乘客目錄")]
        static void BuildFromMenu()
        {
            Debug.Log("[乘客] " + Build());
        }

        public static string Build()
        {
            const string dir = "Assets/Homebound/Content/Passengers";
            const string path = CatalogPath;
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/Homebound/Content", "Passengers");
            var catalog = AssetDatabase.LoadAssetAtPath<PassengerCatalog>(path);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<PassengerCatalog>();
                AssetDatabase.CreateAsset(catalog, path);
            }
            // 髮色：年齡段夠大的臉才會配灰髮、銀髮
            catalog.hairColors = new List<PassengerHairColor>
            {
                Hair("black", "黑", "#1c1b1f", 0),
                Hair("dark_brown", "深棕", "#3a2a22", 0),
                Hair("brown", "棕", "#5b3f2e", 0),
                Hair("gray", "灰", "#7d7f84", 45),
                Hair("silver", "銀", "#b4b7bc", 50),
            };
            catalog.maleShare = 0.55f;

        // 站姿：PassengerStandClipBuilder 做的片段（沒有的話先建）。第一個（放鬆）最常出現，也用來量身高
        PassengerStandClipBuilder.BuildAll();
        catalog.maleStandClips = new List<AnimationClip>();
        catalog.femaleStandClips = new List<AnimationClip>();
        foreach (PassengerStandClipBuilder.Variant variant in (PassengerStandClipBuilder.Variant[])System.Enum.GetValues(typeof(PassengerStandClipBuilder.Variant)))
        {
            catalog.maleStandClips.Add(AssetDatabase.LoadAssetAtPath<AnimationClip>(PassengerStandClipBuilder.ClipPath(true, variant)));
            catalog.femaleStandClips.Add(AssetDatabase.LoadAssetAtPath<AnimationClip>(PassengerStandClipBuilder.ClipPath(false, variant)));
        }

            // 女款的材質名稱（Codex 的命名）：外衣、翻領、縫線、滾邊、褲料、襯衣、金屬、暗部
            var blazer = new[] { Group("jacket", "外衣", "翻領", "縫線"), Group("bottom", "褲料", "滾邊") };
            var trenchF = new[] { Group("coat", "外衣", "翻領", "滾邊", "縫線"), Group("bottom", "褲料") };
            var knit = new[] { Group("top", "外衣", "滾邊", "翻領"), Group("skirt", "褲料") };
            // 男款：HB_<檔名>_outer／_sleeve／_facing／_thread 是外衣，_tie 是領帶，褲子是 VRoid 原本的 Bottoms
            var suit = new[] { Group("jacket", "_outer", "_sleeve", "_facing", "_thread"), Group("trousers", "Bottoms_01_CLOTH"), Group("tie", "_tie") };

            catalog.masters = new List<PassengerMasterEntry>
            {
                Entry("f_aoi", "葵・短西裝與杏色長褲", "HB_F_01_Aoi.vrm", PassengerSex.Female, 38, false, FemaleSource, "black", blazer,
                    new[]
                    {
                        Palette("original", "原本的顏色"),
                        Palette("charcoal", "炭灰外套、黑褲", ("jacket", "#3b3e44"), ("bottom", "#232427")),
                        Palette("burgundy", "酒紅外套、灰褲", ("jacket", "#5a1f2a"), ("bottom", "#6a6d72")),
                        Palette("beige", "米色外套、深藍褲", ("jacket", "#b9a585"), ("bottom", "#24304a")),
                        Palette("green", "墨綠外套（褲子原樣）", ("jacket", "#23402f")),
                        Palette("black_white", "黑外套、白褲", ("jacket", "#1e1f22"), ("bottom", "#d9d6cf")),
                    },
                    "double_breasted_blazer", "straight_trousers", "pumps", "bob_hair"),
                Entry("f_ritsu", "律・陶土色風衣", "HB_F_02_Ritsu.vrm", PassengerSex.Female, 45, false, FemaleSource, "brown", trenchF,
                    new[]
                    {
                        Palette("original", "原本的顏色"),
                        Palette("beige", "米色風衣", ("coat", "#c2ad88")),
                        Palette("navy", "深藍風衣", ("coat", "#222c44")),
                        Palette("olive", "橄欖綠風衣", ("coat", "#5e5c3c")),
                        Palette("black", "黑風衣、灰褲", ("coat", "#1d1e21"), ("bottom", "#5a5d63")),
                        Palette("gray", "灰風衣", ("coat", "#7a7d82")),
                    },
                    "trench_coat", "turtleneck", "cropped_trousers", "pumps", "low_bun"),
                // 褶裙的配色（R2）：裙子不用深藍、灰這兩種學生制服常見的裙色（2026-12-07 在車廂裡看過：米白針織配深藍褶裙太像制服，換掉）
                Entry("f_sumi", "澄・針織上衣與長褶裙", "HB_F_03_Sumi.vrm", PassengerSex.Female, 33, true, FemaleSource, "black", knit,
                    new[]
                    {
                        Palette("original", "原本的顏色"),
                        Palette("cream_olive", "米白針織、橄欖綠裙", ("top", "#d8d0c0"), ("skirt", "#5e5c3c")),
                        Palette("gray_black", "灰針織、黑裙", ("top", "#8a8d93"), ("skirt", "#232427")),
                        Palette("wine_brown", "酒紅針織、深棕裙", ("top", "#6a2530"), ("skirt", "#4a3a30")),
                        Palette("navy_beige", "深藍針織、米色裙", ("top", "#24304a"), ("skirt", "#b9a585")),
                    },
                    "knit_top", "long_pleated_skirt_solid", "opaque_tights", "pumps", "long_hair"),
                Entry("m_navy", "紺青西裝", "01-Navy-Tailoring.vrm", PassengerSex.Male, 37, false, MaleSource, "black", suit,
                    new[]
                    {
                        Palette("original", "原本的顏色"),
                        Palette("charcoal", "炭灰西裝、藍領帶", ("jacket", "#3b3e44"), ("trousers", "#34373c"), ("tie", "#2c4a7a")),
                        Palette("black", "黑西裝、灰領帶", ("jacket", "#1e1f22"), ("trousers", "#1c1d20"), ("tie", "#5a5d63")),
                        Palette("brown", "深棕西裝、綠領帶", ("jacket", "#4a3526"), ("trousers", "#3d2c20"), ("tie", "#1f3d2b")),
                        Palette("light_gray", "淺灰西裝、深藍領帶", ("jacket", "#8a8d93"), ("trousers", "#7c7f85"), ("tie", "#1f2a44")),
                        Palette("blue_gray", "藍灰西裝", ("jacket", "#2f3a4f"), ("trousers", "#2a3345")),
                    },
                    "business_suit", "necktie", "dress_shoes", "side_part_hair"),
                Entry("m_teal", "松綠工作夾克", "02-Teal-Field-Jacket.vrm", PassengerSex.Male, 32, false, MaleSource, "brown", suit,
                    new[]
                    {
                        Palette("original", "原本的顏色"),
                        Palette("navy_gray", "深藍夾克、灰褲", ("jacket", "#24304a"), ("trousers", "#5a5d63")),
                        Palette("black_indigo", "黑夾克、靛藍褲", ("jacket", "#202124"), ("trousers", "#2b3a55")),
                        Palette("brown_beige", "棕夾克、米色褲", ("jacket", "#5a4030"), ("trousers", "#b09a78")),
                        Palette("gray_black", "灰夾克、黑褲", ("jacket", "#6a6d72"), ("trousers", "#232427")),
                        Palette("khaki_dark", "卡其夾克、深色褲", ("jacket", "#8a7a55"), ("trousers", "#2a2b2e")),
                    },
                    "field_jacket", "trousers", "short_hair"),
                Entry("m_camel", "駝色長風衣", "03-Camel-Trench.vrm", PassengerSex.Male, 52, false, MaleSource, "silver", suit,
                    new[]
                    {
                        Palette("original", "原本的顏色"),
                        Palette("navy", "深藍風衣", ("jacket", "#222c44")),
                        Palette("black", "黑風衣", ("jacket", "#1d1e21")),
                        Palette("olive", "橄欖綠風衣", ("jacket", "#5a5a3a")),
                        Palette("gray", "灰風衣", ("jacket", "#6f7277")),
                        Palette("beige", "米色風衣", ("jacket", "#c2ad88")),
                    },
                    "trench_coat", "glasses", "silver_hair", "swept_back_hair"),
            };
            EditorUtility.SetDirty(catalog);

            var library = AssetDatabase.LoadAssetAtPath<ContentLibrary>("Assets/Homebound/Content/ContentLibrary.asset");
            if (library == null) return "找不到內容清單";
            library.passengerCatalog = catalog;
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();

            List<string> problems = catalog.Validate();
            return $"目錄 {path}：{catalog.masters.Count} 個母版；檢查{(problems.Count == 0 ? "通過" : "沒過：" + string.Join("；", problems))}；內容清單已接上";
        }

        static PassengerMasterEntry Entry(string id, string name, string file, PassengerSex sex, int age, bool skirt, string source,
            string naturalHair, PassengerMaterialGroup[] groups, PassengerOutfitPalette[] palettes, params string[] tags)
        {
            return new PassengerMasterEntry
            {
                id = id,
                displayName = name,
                vrmFile = file,
                sex = sex,
                minAge = age - 5,
                maxAge = age + 5,
                skirt = skirt,
                // 裙裝：R16 的 Unity 低角度檢查（含 VR 蹲低）通過之後才打勾，並記下通過的是哪一個檔
                r16Verified = skirt && R16VerifiedFiles.ContainsKey(id),
                r16VerifiedSha256 = skirt && R16VerifiedFiles.TryGetValue(id, out string sha) ? sha : "",
                enabled = true,
                tags = tags,
                source = source,
                naturalHairColor = naturalHair,
                groups = new List<PassengerMaterialGroup>(groups),
                palettes = new List<PassengerOutfitPalette>(palettes),
            };
        }

        static PassengerMaterialGroup Group(string id, params string[] suffixes)
        {
            return new PassengerMaterialGroup { id = id, materialSuffixes = suffixes };
        }

        static PassengerOutfitPalette Palette(string id, string name, params (string group, string hex)[] colors)
        {
            var palette = new PassengerOutfitPalette { id = id, displayName = name };
            foreach ((string group, string hex) in colors) palette.colors.Add(new PassengerGroupColor { group = group, color = Hex(hex) });
            return palette;
        }

        static PassengerHairColor Hair(string id, string name, string hex, int minAge)
        {
            return new PassengerHairColor { id = id, displayName = name, color = Hex(hex), minAge = minAge };
        }

        static Color Hex(string hex)
        {
            if (!ColorUtility.TryParseHtmlString(hex, out Color color)) throw new System.ArgumentException("顏色寫錯了：" + hex);
            return color;
        }
    }
}
