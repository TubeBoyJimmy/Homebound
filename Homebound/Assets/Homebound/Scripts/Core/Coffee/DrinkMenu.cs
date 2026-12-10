using System;
using System.Collections.Generic;

// ============================================================================================
// 飲料的種類表（吧台第二輪 A 段；設計 tools-barplan/results/bar-round2-design.md §2.7）。
// 全專案的飲品名稱、杯子、圖示的代號、配方都只從這裡讀。這一段只新增檔案，所以新的飲品先用字串的 id；
// 下一段（B）把下面兩張表加進 DrinkResult.cs（只往後加，現有的數值不變）：
//
//   DrinkKind（現在是 Espresso = 0, PourOver = 1）往後加：
//     Americano = 2, Latte = 3, Cappuccino = 4, HotCocoa = 5, IcedLatte = 6, IcedAmericano = 7, Other = 8
//   （名稱要和下面每一列的 KindName 一字不差：DrinkMenu.IdForKind 用 DrinkKind.ToString() 找 id，加了就自動接上。）
//
//   DrinkNotes（現在用到 1 << 12 = Spilled；bar1 可能加了「沒擦粉碗」= 1 << 13）排在 bar1 的後面，照這個順序：
//     TooHot, NotHot, CoarseFoam, ThinFoam, ThickFoam, Lumpy, Watery, SilkyFoam   ← 設計 §2.3 列的八個
//     Separated, TooSweet                                                          ← 這一段新加的（見 merge.md）
//   MilkNotes 裡另外三個不用新的旗標：MilkSpilled、CupOverflow → 現有的 Spilled；CupShort → 現有的 TooLittle。
// ============================================================================================

namespace Homebound.Core
{
    /// <summary>杯子的種類。容量（公克＝裝滿的水量）：濃縮杯、馬克杯照現有的 <c>Cup</c>；新的三種在 <see cref="MilkSettings"/>。</summary>
    public enum CupKind
    {
        /// <summary>濃縮杯（現有，90 g，Strada 頂上的溫杯區）。</summary>
        EspressoCup = 0,
        /// <summary>馬克杯（現有，280 g）：手沖、美式、熱可可。</summary>
        Mug = 1,
        /// <summary>卡布奇諾杯＋杯碟（新，170 ml、鬱金香形）。</summary>
        CappuccinoCup = 2,
        /// <summary>拿鐵杯（新，280 ml、寬口的碗形杯）。</summary>
        LatteCup = 3,
        /// <summary>冰飲的玻璃杯（新，350 ml、直筒）。</summary>
        Glass = 4,
    }

    /// <summary>一杯的配方（公克）。數字都從設定來（<see cref="CoffeeSettings"/>、<see cref="MilkSettings"/>），這裡只是把它們排成一杯。</summary>
    public sealed class DrinkRecipe
    {
        /// <summary>濃縮（液重）。</summary>
        public float EspressoG;
        /// <summary>手沖注的水。</summary>
        public float PourOverWaterG;
        /// <summary>熱水（美式的水、熱可可攪糊的水）。</summary>
        public float HotWaterG;
        /// <summary>冷水（冰美式）。</summary>
        public float ColdWaterG;
        /// <summary>蒸牛奶：奶缸的刻線（倒進杯子的會少一點：倒到杯子滿就停）。</summary>
        public float SteamedMilkG;
        /// <summary>冷牛奶（冰拿鐵，從冰箱直接倒）。</summary>
        public float ColdMilkG;
        /// <summary>可可粉。</summary>
        public float CocoaG;
        /// <summary>冰塊。</summary>
        public float IceG;
        /// <summary>蒸牛奶的目標（發泡量、溫度）；沒有蒸牛奶是 null。</summary>
        public MilkTarget Milk;
    }

    /// <summary>飲料表的一列。</summary>
    public sealed class DrinkMenuEntry
    {
        /// <summary>台詞、點單用的字串（<c>&lt;&lt;order_next "latte"&gt;&gt;</c>）。</summary>
        public string Id { get; }
        /// <summary>之後加到 <see cref="DrinkKind"/> 的名稱（<c>drink_kind()</c> 回傳的就是這個）。</summary>
        public string KindName { get; }
        /// <summary>中文的名稱（設計 §2.7 那張表）。</summary>
        public string Name { get; }
        /// <summary>點單提示用的短名稱（「點單：西3桌・一杯手沖」）。</summary>
        public string ShortName { get; }
        public CupKind Cup { get; }
        /// <summary>圖示的代號（點單小卡、菜單板照這個畫；沒有字）。</summary>
        public string Icon { get; }
        /// <summary>指定的機器（<see cref="DrinkMenu.Strada"/>、<see cref="DrinkMenu.Leva"/>）；哪一台都可以是空字串。</summary>
        public string Machine { get; }
        /// <summary>端上來的是哪一種才算數：指定機器的濃縮是 <see cref="DrinkMenu.Espresso"/>，其他是自己。</summary>
        public string BaseId { get; }
        /// <summary>在哪一段做（給人看的：已有、第二段…）。</summary>
        public string Stage { get; }

        public DrinkMenuEntry(string id, string kindName, string name, string shortName, CupKind cup, string icon, string machine, string baseId, string stage)
        {
            Id = id;
            KindName = kindName;
            Name = name;
            ShortName = shortName;
            Cup = cup;
            Icon = icon;
            Machine = machine ?? string.Empty;
            BaseId = baseId ?? id;
            Stage = stage ?? string.Empty;
        }

        public override string ToString() => $"{Id}（{Name}，{KindName}，{Cup}）";
    }

    /// <summary>
    /// 飲料的種類表：全專案只從這裡讀名稱、杯子、圖示的代號、配方，和「端上來的是不是點的那一種」（<see cref="Matches(string, string, string)"/>）。
    /// 杯子裡是什麼由成分決定（<see cref="DrinkBuild"/>）。
    /// </summary>
    public static class DrinkMenu
    {
        public const string Espresso = "espresso";
        /// <summary>指定「有撥桿的那台」做的濃縮（E14 用；和 Runtime 的 <c>DrinkSources.Strada</c> 同一個字串）。</summary>
        public const string Strada = "strada";
        /// <summary>指定「有拉桿的拉霸機」做的濃縮（E14 用；和 <c>DrinkSources.Leva</c> 同一個字串）。</summary>
        public const string Leva = "leva";
        public const string PourOver = "pour_over";
        public const string Americano = "americano";
        public const string Latte = "latte";
        public const string Cappuccino = "cappuccino";
        public const string HotCocoa = "hot_cocoa";
        public const string IcedLatte = "iced_latte";
        public const string IcedAmericano = "iced_americano";
        /// <summary>不在表上的組合（只有牛奶、只有熱水…）。不能點，所以不在 <see cref="All"/> 裡。</summary>
        public const string Other = "other";
        /// <summary><see cref="Other"/> 的 KindName（之後的 <c>DrinkKind.Other</c>）和名稱。</summary>
        public const string OtherKindName = "Other";
        public const string OtherName = "其他的飲料";

        static readonly DrinkMenuEntry[] s_entries =
        {
            new DrinkMenuEntry(Espresso, "Espresso", "義式濃縮", "義式", CupKind.EspressoCup, "espresso_cup", "", Espresso, "已有"),
            new DrinkMenuEntry(Strada, "Espresso", "義式濃縮（撥桿的那台）", "義式", CupKind.EspressoCup, "espresso_cup", Strada, Espresso, "已有（E14）"),
            new DrinkMenuEntry(Leva, "Espresso", "義式濃縮（拉霸的那台）", "義式", CupKind.EspressoCup, "espresso_cup", Leva, Espresso, "已有（E14）"),
            new DrinkMenuEntry(PourOver, "PourOver", "手沖", "手沖", CupKind.Mug, "dripper", "", PourOver, "已有"),
            new DrinkMenuEntry(Americano, "Americano", "美式", "美式", CupKind.Mug, "mug_black", "", Americano, "第二段"),
            new DrinkMenuEntry(Latte, "Latte", "拿鐵", "拿鐵", CupKind.LatteCup, "latte_bowl", "", Latte, "第二段"),
            new DrinkMenuEntry(Cappuccino, "Cappuccino", "卡布奇諾", "卡布奇諾", CupKind.CappuccinoCup, "cappuccino_cup", "", Cappuccino, "第二段"),
            new DrinkMenuEntry(HotCocoa, "HotCocoa", "熱可可", "熱可可", CupKind.Mug, "mug_cocoa", "", HotCocoa, "第二段"),
            new DrinkMenuEntry(IcedLatte, "IcedLatte", "冰拿鐵", "冰拿鐵", CupKind.Glass, "glass_milk", "", IcedLatte, "第二段的後半"),
            new DrinkMenuEntry(IcedAmericano, "IcedAmericano", "冰美式", "冰美式", CupKind.Glass, "glass_black", "", IcedAmericano, "第二段的後半"),
        };

        /// <summary>表上全部的飲品（點得到的）。</summary>
        public static IReadOnlyList<DrinkMenuEntry> All => s_entries;

        /// <summary>這個 id 的那一列；不認得（包括 <see cref="Other"/>、空字串）是 null。</summary>
        public static DrinkMenuEntry Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (DrinkMenuEntry e in s_entries)
                if (e.Id == id) return e;
            return null;
        }

        public static bool Exists(string id) => Get(id) != null;

        /// <summary>中文的名稱；<see cref="Other"/> 是「其他的飲料」；不認得的 id 原樣回傳（打錯字看得出來）。</summary>
        public static string Name(string id)
        {
            if (id == Other) return OtherName;
            return Get(id)?.Name ?? (id ?? string.Empty);
        }

        /// <summary>點單提示用的短名稱；不認得的 id 照 <see cref="Name"/>。</summary>
        public static string ShortName(string id) => Get(id)?.ShortName ?? Name(id);

        /// <summary>圖示的代號；不認得的 id 是空字串（不畫）。</summary>
        public static string Icon(string id) => Get(id)?.Icon ?? string.Empty;

        /// <summary>這一種用什麼杯子；不認得的 id 給馬克杯。</summary>
        public static CupKind CupFor(string id) => Get(id)?.Cup ?? CupKind.Mug;

        /// <summary>之後的 <see cref="DrinkKind"/> 名稱；<see cref="Other"/> 和不認得的 id 是 "Other"。</summary>
        public static string KindNameOf(string id) => Get(id)?.KindName ?? OtherKindName;

        /// <summary>
        /// <see cref="DrinkKind"/> 的名稱 → id（指定機器的那兩列不算：Espresso → "espresso"）。"Other" → "other"；不認得是空字串。
        /// 下一段往 <see cref="DrinkKind"/> 加了 Latte 這些之後，不用改這裡就找得到。
        /// </summary>
        public static string IdForKindName(string kindName)
        {
            if (string.IsNullOrEmpty(kindName)) return string.Empty;
            foreach (DrinkMenuEntry e in s_entries)
                if (e.KindName == kindName && e.Machine.Length == 0) return e.Id;
            return kindName == OtherKindName ? Other : string.Empty;
        }

        public static string IdForKind(DrinkKind kind) => IdForKindName(kind.ToString());

        /// <summary>
        /// 端上來的（servedId，從 <see cref="DrinkBuild"/> 或 <see cref="IdForKind"/> 來；source 是濃縮在哪一台做的）是不是點的那一種（wanted）。
        /// <list type="bullet">
        /// <item>沒有東西（servedId 是空的）：不是。</item>
        /// <item>沒點、或點的 id 不認得：什麼都算（和現在的 <c>DrinkTasting.IsWhatSheWanted</c> 的 default 一樣）。</item>
        /// <item>點「義式」：哪一台做的濃縮都算；點 strada／leva：要那一台做的濃縮（點 strada 端 leva 的不算）。</item>
        /// <item>其他：要同一種（點拿鐵端卡布不算、點義式端美式不算）。<see cref="Other"/> 永遠不算。</item>
        /// </list>
        /// </summary>
        public static bool Matches(string servedId, string source, string wanted)
        {
            if (string.IsNullOrEmpty(servedId)) return false;
            DrinkMenuEntry want = Get(wanted);
            if (want == null) return true;
            DrinkMenuEntry served = Get(servedId);
            if (served == null) return false;
            if (served.BaseId != want.BaseId) return false;
            if (want.Machine.Length == 0) return true;
            string machine = served.Machine.Length > 0 ? served.Machine : source ?? string.Empty;
            return machine == want.Machine;
        }

        /// <summary>同上，端上來的是現有的 <see cref="DrinkResult"/>（沒有結果：不是）。行為和現在的 <c>DrinkTasting.IsWhatSheWanted</c> 一樣。</summary>
        public static bool Matches(DrinkResult result, string source, string wanted)
        {
            if (result == null) return false;
            return Matches(IdForKind(result.Kind), source, wanted);
        }

        /// <summary>同上，端上來的是 <see cref="DrinkBuild"/> 算出來的一杯。</summary>
        public static bool Matches(BuiltDrink drink, string wanted)
        {
            if (drink == null || drink.IsEmpty) return false;
            return Matches(drink.Id, drink.Source, wanted);
        }

        /// <summary>這一種的配方（數字從兩份設定來）；不認得的 id 是 null。</summary>
        public static DrinkRecipe Recipe(string id, MilkSettings milk, CoffeeSettings coffee)
        {
            if (milk == null) throw new ArgumentNullException(nameof(milk));
            if (coffee == null) throw new ArgumentNullException(nameof(coffee));
            DrinkMenuEntry e = Get(id);
            if (e == null) return null;
            var r = new DrinkRecipe();
            switch (e.BaseId)
            {
                case Espresso:
                    r.EspressoG = coffee.espressoYieldG;
                    break;
                case PourOver:
                    r.PourOverWaterG = coffee.pourWaterG;
                    break;
                case Americano:
                    r.EspressoG = coffee.espressoYieldG;
                    r.HotWaterG = milk.americanoWaterG;
                    break;
                case Latte:
                    r.EspressoG = coffee.espressoYieldG;
                    r.Milk = milk.latte;
                    r.SteamedMilkG = milk.latte.pitcherLineG;
                    break;
                case Cappuccino:
                    r.EspressoG = coffee.espressoYieldG;
                    r.Milk = milk.cappuccino;
                    r.SteamedMilkG = milk.cappuccino.pitcherLineG;
                    break;
                case HotCocoa:
                    r.CocoaG = milk.CocoaRecipeG;
                    r.HotWaterG = milk.cocoaPasteWaterG;
                    r.Milk = milk.hotCocoa;
                    r.SteamedMilkG = milk.hotCocoa.pitcherLineG;
                    break;
                case IcedLatte:
                    r.IceG = milk.icedIceScoops * milk.iceScoopG;
                    r.ColdMilkG = milk.icedLatteMilkG;
                    r.EspressoG = coffee.espressoYieldG;
                    break;
                case IcedAmericano:
                    r.IceG = milk.icedIceScoops * milk.iceScoopG;
                    r.ColdWaterG = milk.icedAmericanoWaterG;
                    r.EspressoG = coffee.espressoYieldG;
                    break;
            }
            return r;
        }

        /// <summary>這一種要不要打奶泡（拿鐵、卡布奇諾、熱可可）。</summary>
        public static bool UsesSteamedMilk(string id)
        {
            string b = Get(id)?.BaseId;
            return b == Latte || b == Cappuccino || b == HotCocoa;
        }

        /// <summary>這種杯子裝滿是幾公克：新的三種照 <see cref="MilkSettings"/>；濃縮杯、馬克杯是現有的數字（90、280）。這裡只是給測試和規則用的預設，實際以杯子物件的容量（<see cref="CupContents.CapacityG"/>）為準。</summary>
        public static float DefaultCapacityG(CupKind cup, MilkSettings milk)
        {
            if (milk == null) throw new ArgumentNullException(nameof(milk));
            switch (cup)
            {
                case CupKind.EspressoCup: return ExistingEspressoCupG;
                case CupKind.Mug: return ExistingMugG;
                case CupKind.CappuccinoCup: return milk.cappuccinoCupG;
                case CupKind.LatteCup: return milk.latteCupG;
                default: return milk.icedGlassG;
            }
        }

        /// <summary>現有的濃縮杯、馬克杯的容量（照 Runtime 的 <c>BaristaLayout.CupCapacityG</c>、<c>MugCapacityG</c> 現在的數字；那邊才是準的，下一段可以改成讀那兩個常數）。</summary>
        public const float ExistingEspressoCupG = 90f;
        public const float ExistingMugG = 280f;
    }
}
