using System;
using System.Collections.Generic;
using UnityEngine;
using Homebound.Core;

namespace Homebound.Runtime.Look
{
    /// <summary>滑桿在畫面上分到哪一組（照滑桿清單的 id 分；清單多一條，畫面就多一條）。</summary>
    public enum PlayerShapeGroup
    {
        /// <summary>臉（HB_Face_…）。</summary>
        Face,
        /// <summary>頭和比例（頭的大小、腿長、脖子、肩寬）。</summary>
        Proportions,
        /// <summary>身形（胸、腹、腰、手臂、腿、肌肉、胖瘦，和其他不在上面兩組的）。</summary>
        Body,
    }

    /// <summary>
    /// 你的造型（男主角；第八批 collect3，2026-12-10）的數字，全部集中在這裡。<b>這些範圍都是畫面的刻度，不是內容規則</b>：
    /// 專案的內容規則和這裡有關的只有 R1（所有角色都是成年人，門檻 20 歲，<see cref="ProtagonistSaveData.MinimumAge"/>）。
    /// 年齡上限、身高的兩端、滑桿的級數都可以改（改這裡就好）；滑桿拉到底時看得到的穿模是技術上的極限，寫在回報裡，不在這裡擋。
    /// </summary>
    public static class PlayerLookSpec
    {
        // ---------------------------------------------------------------- 滑桿

        /// <summary>
        /// 每一邊幾級（−N…+N，一共 2N+1 級）。4：九級，每級 25%（形狀鍵 0、25、50、75、100）。
        /// 設計原本寫五級（每級 50%）；九級在畫面上看得出中間的差別，拉到底也只差一步。
        /// </summary>
        public const int StepsPerSide = 4;

        /// <summary>存檔裡滑桿的值是百分比（−100…+100，負的用 Minus 鍵、正的用 Plus 鍵）：改了 <see cref="StepsPerSide"/> 舊的值照樣讀得懂。</summary>
        public const int MaxShapeValue = 100;

        /// <summary>「頭和比例」那一組的滑桿 id（其他的：HB_Face_ 開頭的是「臉」，剩下的是「身形」）。</summary>
        public static readonly string[] ProportionIds = { "HB_Head_Size", "HB_Body_LegRatio", "HB_Body_NeckLength", "HB_Body_Shoulder" };

        public static PlayerShapeGroup GroupOf(string sliderId)
        {
            if (string.IsNullOrEmpty(sliderId)) return PlayerShapeGroup.Body;
            if (Array.IndexOf(ProportionIds, sliderId) >= 0) return PlayerShapeGroup.Proportions;
            return sliderId.StartsWith("HB_Face_", StringComparison.Ordinal) ? PlayerShapeGroup.Face : PlayerShapeGroup.Body;
        }

        /// <summary>滑桿的清單檔：和模型檔同一個資料夾、同一個名字，副檔名換成這個（HB_M_Protagonist_Base.vrm → HB_M_Protagonist_Base.blendshapes.json）。</summary>
        public const string ManifestSuffix = ".blendshapes.json";

        // ---------------------------------------------------------------- 身高

        /// <summary>身高的刻度（公分；站著、含鞋子和頭髮，<see cref="Protagonist.ProtagonistBody.MeasureStandingHeight"/> 量的那一種）。</summary>
        public const int MinHeightCm = 140;
        public const int MaxHeightCm = 210;
        public const int HeightStepCm = 1;

        /// <summary>存檔裡的身高讀進來時的合理範圍（壞掉的檔用；不是畫面的刻度）。超出就當作「模型原本的身高」。</summary>
        public const int SaneMinHeightCm = 50;
        public const int SaneMaxHeightCm = 300;

        /// <summary>她站著的身高（主專案量的，公分）：畫面上給你一個參考。</summary>
        public const int HerHeightCm = 154;

        /// <summary>你的身高沒有選（模型原本的身高）、也還沒量過時當作這個（公版站著約 176.5 公分）。</summary>
        public const int DefaultHeightCm = 177;

        /// <summary>
        /// 身高差（對話的 you_height_vs_her()，給之後的台詞用）：比她矮 <see cref="ShorterByCm"/> 公分以上 shorter；高不到 <see cref="TallerByCm"/> 公分 same；
        /// 高 <see cref="TallerByCm"/> 公分以上 taller。只是台詞的分段，不是規則。
        /// </summary>
        public const int ShorterByCm = 3;
        public const int TallerByCm = 8;

        public static string CompareHeight(int youCm, int herCm)
        {
            int gap = youCm - herCm;
            if (gap <= -ShorterByCm) return "shorter";
            return gap >= TallerByCm ? "taller" : "same";
        }

        // ---------------------------------------------------------------- 年齡

        /// <summary>年齡的下限：R1（所有角色都是成年人）。</summary>
        public static int MinAge => ProtagonistSaveData.MinimumAge;
        /// <summary>年齡的上限：只是畫面的刻度（不是規則；要再高改這裡）。</summary>
        public const int MaxAge = 80;

        /// <summary>
        /// 她知道你幾歲之後（旗標 <see cref="AgeToldFlag"/>）年齡還能不能改。設計寫「不能再改」；使用者還沒決定，<b>預設可以改</b>（false）。
        /// 改成 true：她問過你幾歲之後，畫面上的年齡變成只能看、旁邊寫「她已經知道你幾歲了」。
        /// </summary>
        public const bool LockAgeAfterSheKnows = false;

        /// <summary>她問過你幾歲（E8 交換聯絡方式的那一段設的旗標）。</summary>
        public const string AgeToldFlag = "you_age_told";

        /// <summary>她的年齡（她的小傳：24 歲）。遊戲裡照她的角色定義檔；讀不到時用這個。</summary>
        public const int HerDefaultAge = 24;

        /// <summary>R1：這個年齡能不能用（20 歲起）。上限不擋（上限只是畫面的刻度）。</summary>
        public static bool IsAllowedAge(int age) => age >= MinAge;

        /// <summary>
        /// 你和她的年紀（對話的 you_vs_her()）：比她小 2 歲以上 younger（她 24：22 以下）、差 1 歲以內 same（23–25）、大 2 歲以上 older（26 以上）。
        /// </summary>
        public static string Compare(int you, int her)
        {
            int gap = you - her;
            if (gap <= -2) return "younger";
            if (gap >= 2) return "older";
            return "same";
        }

        // ---------------------------------------------------------------- 膚色

        /// <summary>
        /// 膚色 8 種，從很淺到很深：Monk Skin Tone Scale（Ellis Monk 和 Google，2022；CC BY 4.0）十級裡的第 1、3、4、5、6、7、8、10 級
        /// （拿掉和旁邊很接近的第 2、9 級）。值是「皮膚主要的顏色在白光下的樣子」：換色時臉和身體的皮膚（手跟著身體）最多的那個顏色換成它，
        /// 臉頰、嘴唇的淡紅、陰影照原本的關係跟著移。出處和查到的數字寫在 tools-collect3/results/sources.md。
        /// </summary>
        public static readonly LookSwatch[] SkinTones =
        {
            new LookSwatch("mst01", "很淺", 0xF6, 0xED, 0xE4),
            new LookSwatch("mst03", "淺米色", 0xF7, 0xEA, 0xD0),
            new LookSwatch("mst04", "米色", 0xEA, 0xDA, 0xBA),
            new LookSwatch("mst05", "小麥色", 0xD7, 0xBD, 0x96),
            new LookSwatch("mst06", "蜂蜜色", 0xA0, 0x7E, 0x56),
            new LookSwatch("mst07", "棕色", 0x82, 0x5C, 0x43),
            new LookSwatch("mst08", "深棕色", 0x60, 0x41, 0x34),
            new LookSwatch("mst10", "很深", 0x29, 0x24, 0x20),
        };

        /// <summary>膚色的彩度上限（OKLab C）：真實的膚色最多約 0.07；微調「鮮豔一點」兩級之後也不超過這個。</summary>
        public const float MaxSkinChroma = 0.10f;

        // ---------------------------------------------------------------- 一鍵配色（男生的西裝：外套、襯衫、褲子、鞋子、領帶）

        public static readonly LookPreset[] Presets =
        {
            new LookPreset("navy_suit", "深藍西裝", "深藍的西裝配白襯衫、酒紅領帶", outer: "navy", tops: "white", bottoms: "navy", shoes: "black", accessory: "burgundy"),
            new LookPreset("charcoal_suit", "炭灰西裝", "炭灰配白襯衫、霧藍領帶", outer: "charcoal", tops: "white", bottoms: "charcoal", shoes: "black", accessory: "dusty_blue"),
            new LookPreset("black_suit", "黑色西裝", "黑色配白襯衫、炭灰領帶", outer: "black", tops: "white", bottoms: "black", shoes: "black", accessory: "charcoal"),
            new LookPreset("light_grey", "淺灰西裝", "淺灰配米白襯衫、海軍藍領帶", outer: "light_grey", tops: "ivory", bottoms: "light_grey", shoes: "caramel", accessory: "navy"),
            new LookPreset("earth", "大地色", "駝色的外套配米白和炭灰、橄欖綠領帶", outer: "camel", tops: "ivory", bottoms: "charcoal", shoes: "caramel", accessory: "olive"),
            new LookPreset("soft_blue", "霧藍", "霧藍的外套配白襯衫、海軍藍領帶", outer: "dusty_blue", tops: "white", bottoms: "navy", shoes: "black", accessory: "navy"),
        };

        // ---------------------------------------------------------------- 隨機一套

        /// <summary>隨機一套時，每一條滑桿有多少機會留在 0（其餘的照「中間多、兩端少」抽；兩端照樣抽得到）。</summary>
        public const float RandomKeepNeutral = 0.35f;
        /// <summary>隨機一套的身高：平均和散開的程度（公分；國健署的調查，台灣 18 歲男性平均約 172–173 公分），再收進 <see cref="MinHeightCm"/>–<see cref="MaxHeightCm"/>。</summary>
        public const float RandomHeightMeanCm = 173f;
        public const float RandomHeightSpreadCm = 7f;
        /// <summary>隨機一套時，各個顏色留著原本的機會。</summary>
        public const float RandomKeepOriginalColor = 0.4f;

        // ---------------------------------------------------------------- 畫面

        public const float LeftColumnWidth = 280f;
        public const float RightColumnWidth = 480f;
        /// <summary>滑桿上一級一個點：點的寬度（介面座標）。</summary>
        public const float DotWidth = 26f;

        // ---------------------------------------------------------------- 小工具

        /// <summary>滑桿的級數（−StepsPerSide…+StepsPerSide）換成存的百分比。</summary>
        public static int ValueOfStep(int step) => Mathf.Clamp(Mathf.RoundToInt(MaxShapeValue * (float)step / StepsPerSide), -MaxShapeValue, MaxShapeValue);

        /// <summary>存的百分比換成最接近的級數。</summary>
        public static int StepOfValue(int value) => Mathf.Clamp(Mathf.RoundToInt(value * (float)StepsPerSide / MaxShapeValue), -StepsPerSide, StepsPerSide);

        /// <summary>身高的刻度收進範圍、對齊每一級。</summary>
        public static int SnapHeight(int cm)
        {
            cm = Mathf.Clamp(cm, MinHeightCm, MaxHeightCm);
            int step = Mathf.Max(1, HeightStepCm);
            return MinHeightCm + Mathf.RoundToInt((cm - MinHeightCm) / (float)step) * step;
        }

        /// <summary>隨機一套的一條滑桿：照 <see cref="RandomKeepNeutral"/> 留在 0，否則兩個均勻分布相加（中間多、兩端少）取整數級。</summary>
        public static int RandomStep(System.Random random)
        {
            if (random.NextDouble() < RandomKeepNeutral) return 0;
            double t = (random.NextDouble() + random.NextDouble()) * 0.5; // 0..1，中間多
            int step = (int)Math.Round((t * 2.0 - 1.0) * StepsPerSide);
            if (step == 0) step = random.NextDouble() < 0.5 ? -1 : 1;
            return Mathf.Clamp(step, -StepsPerSide, StepsPerSide);
        }

        /// <summary>隨機一套的身高（公分）：三個均勻分布相加近似常態，收進刻度。</summary>
        public static int RandomHeight(System.Random random)
        {
            double z = (random.NextDouble() + random.NextDouble() + random.NextDouble() - 1.5) * 2.0; // 約 −3..3，標準差約 1
            return SnapHeight((int)Math.Round(RandomHeightMeanCm + z * RandomHeightSpreadCm));
        }

        /// <summary>
        /// 隨機一套（年齡照舊：年齡會改台詞，不是外觀）：每一條滑桿照 <see cref="RandomStep"/>、膚色／髮色／瞳色有 <see cref="RandomKeepOriginalColor"/> 的機會留著原本的、
        /// 否則從顏色表抽一個；衣服同樣的機會留著原本的、否則換一套一鍵配色；身高照 <see cref="RandomHeight"/>。全部都在畫面的刻度裡。
        /// </summary>
        public static PlayerLookDraft RandomDraft(System.Random random, PlayerShapeManifest manifest, int age)
        {
            var draft = new PlayerLookDraft { Age = age };
            if (manifest != null)
                foreach (PlayerShapeSlider s in manifest.Sliders)
                {
                    int step = RandomStep(random);
                    if (step != 0) draft.SetShape(s.id, ValueOfStep(step));
                }
            foreach (LookPart part in new[] { LookPart.Skin, LookPart.Hair, LookPart.Eyes })
            {
                if (random.NextDouble() < RandomKeepOriginalColor) continue;
                LookSwatch[] swatches = LookSpec.SwatchesFor(part);
                if (swatches.Length > 0) draft.Colors.Set(part, swatches[random.Next(swatches.Length)].Id);
            }
            if (random.NextDouble() >= RandomKeepOriginalColor) draft.Colors.ApplyPreset(Presets[random.Next(Presets.Length)]);
            draft.HeightCm = RandomHeight(random);
            return draft;
        }

        /// <summary>這個部位在你的造型畫面上的名字（衣服用西裝的叫法：上衣＝襯衫、下身＝褲子、配件＝領帶）。</summary>
        public static string PartName(LookPart part)
        {
            switch (part)
            {
                case LookPart.Skin: return "膚色";
                case LookPart.Hair: return "髮色";
                case LookPart.Eyes: return "瞳色";
                case LookPart.Outer: return "外套";
                case LookPart.Tops: return "襯衫";
                case LookPart.Bottoms: return "褲子";
                case LookPart.Shoes: return "鞋子";
                case LookPart.Accessory: return "領帶";
                default: return LookText.PartName(part);
            }
        }

        public static LookPreset FindPreset(string id)
        {
            foreach (LookPreset p in Presets)
                if (p.Id == id) return p;
            return null;
        }

        /// <summary>這個模型檔的滑桿清單檔的位置（見 <see cref="ManifestSuffix"/>）。</summary>
        public static string ManifestPathFor(string modelPath)
        {
            if (string.IsNullOrEmpty(modelPath)) return null;
            string folder = System.IO.Path.GetDirectoryName(modelPath) ?? string.Empty;
            return System.IO.Path.Combine(folder, System.IO.Path.GetFileNameWithoutExtension(modelPath) + ManifestSuffix);
        }

        /// <summary>這一組的滑桿 id（照清單的順序）。</summary>
        public static List<PlayerShapeSlider> SlidersIn(PlayerShapeManifest manifest, PlayerShapeGroup group)
        {
            var list = new List<PlayerShapeSlider>();
            if (manifest == null) return list;
            foreach (PlayerShapeSlider s in manifest.Sliders)
                if (GroupOf(s.id) == group) list.Add(s);
            return list;
        }
    }
}
