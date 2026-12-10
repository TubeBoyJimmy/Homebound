using System;
using System.Collections.Generic;
using UnityEngine;
using Homebound.Core;
using Homebound.Interaction;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 順序指引的條件和目標（第八批 bar1）：資料檔（<see cref="BarGuideData"/>）裡的「怎樣算做完」「要對哪一樣東西動手」照名稱對到這裡。
    /// <list type="bullet">
    /// <item>條件看的是吧台現在的樣子（濾杯裡有沒有濾紙、把手裡的粉夠不夠……），有幾個看的是這一杯開始之後發生過的事（出杯了、濾紙丟了、新的一杯做好了）。</item>
    /// <item>一步做完就記住（打勾），之後狀態變了也不會取消；所以條件只要在「輪到它的那一刻」或之後成立過一次就好。
    /// 為了讓「先做了後面的事」也走得下去，有些條件把「後面的事已經發生了」也算進去（例如粉已經在濾杯裡了，「豆子倒進豆倉」就算做過了）。</item>
    /// <item>新的段落要加條件：在 <see cref="Conditions"/> 加一行（名稱 → 判斷），再寫進 tools-bar1/results/guide-format.md。</item>
    /// </list>
    /// </summary>
    public static class BarGuideConditions
    {
        /// <summary>條件：名稱 → 判斷。</summary>
        public static readonly IReadOnlyDictionary<string, Func<BarGuideRun, bool>> Conditions = new Dictionary<string, Func<BarGuideRun, bool>>
        {
            // ---- 手沖 ----
            ["filter_folded"] = r => (r.Station.Filter != null && r.Station.Filter.Folded && !r.Station.Filter.Used) || FilterInDripper(r),
            ["filter_in_dripper"] = FilterInDripper,
            ["hopper_has_beans"] = r => (r.Station.Ek43 != null && r.Station.Ek43.HopperBeansG > 0.1f) || GrindingDone(r),
            ["catch_cup_clamped"] = r => (r.Station.Ek43 != null && r.Station.Ek43.CupClamped) || GrindingDone(r),
            ["grind_set"] = r => r.Station.Ek43 != null && Mathf.Abs(r.Station.Ek43.Grind - r.Station.Coffee.grindTarget) <= r.Station.Coffee.grindGreat,
            ["grinding_done"] = GrindingDone,
            ["grounds_in_dripper"] = GroundsInDripper,
            ["server_on_scale"] = r => r.Station.PourOver != null && r.Station.PourOver.ServerOnScale != null,
            ["bloomed"] = r => r.Station.PourOver?.Brew != null && r.Station.PourOver.Brew.Bloomed,
            ["water_at_target"] = WaterAtTarget,
            ["drained"] = r =>
            {
                PourOverStation p = r.Station.PourOver;
                if (p == null) return false;
                return p.Spent || (p.Brew != null && p.Brew.Drained && p.Brew.PouredG >= r.Station.Coffee.pourWaterG * 0.6f);
            },
            ["cup_filled"] = r => AnyNewResult(r, DrinkKind.PourOver, null),
            ["served"] = r => r.ServedFlag,
            ["filter_discarded"] = r => r.DiscardedFlag,

            // ---- 義式（Strada、Leva） ----
            // 拿在手上；或這一杯的把手已經不在沖煮頭上了（拿下來、放到磨豆機或填壓墊上：卸下來這一步做過了）
            ["portafilter_in_hand"] = r => HeldPortafilter(r) != null || (r.Working != null && r.Working.SeatedIn == null),
            ["basket_empty"] = r => r.Working != null && (!r.Working.HasGrounds || !r.Working.Spent),
            ["basket_wiped"] = r =>
            {
                Portafilter w = r.Working;
                if (w == null) return false;
                return (!w.HasGrounds && !w.BasketDirty) || (w.HasGrounds && !w.Spent && !w.GroundsOnDirtyBasket);
            },
            ["dosed"] = Dosed,
            // 吧台第二輪：「填壓」拆成兩步——把手放到填壓墊上（或已經壓過、已經裝回去）
            ["portafilter_on_mat"] = r => r.Working != null && (r.Working.Socket == r.Station.TampMat || r.Working.Tamped),
            ["tamped"] = r => r.Working != null && r.Working.Tamped,
            // 裝上沖煮頭了（放上去之後會自己轉到鎖緊，0.3 秒；VR 放開握把也一樣）
            ["portafilter_locked"] = r =>
            {
                EspressoGroup g = BrewingGroup(r);
                return g != null && g.Loaded != null && g.Loaded.Tamped;
            },
            // 吧台第二輪：拿鐵、卡布先放杯子（這一杯的杯子放在這一台的沖煮頭下面就算）
            ["cup_on_tray"] = r => CupGroup(r) != null || BrewingGroup(r)?.CupOnTray != null,
            ["shot_started"] = ShotStarted,
            ["lever_cocked"] = r =>
            {
                EspressoGroup g = BrewingGroup(r);
                return (g != null && g.Source is LevaLever lever && lever.HeldDown) || ShotStarted(r);
            },
            ["lever_released"] = r =>
            {
                EspressoGroup g = BrewingGroup(r);
                return (g != null && g.Source is LevaLever lever && lever.Returning) || AnyNewResult(r, DrinkKind.Espresso, r.Recipe.machine);
            },
            ["shot_done"] = r => AnyNewResult(r, DrinkKind.Espresso, r.Recipe.machine),
            ["portafilter_home"] = r =>
            {
                Portafilter w = r.Working;
                return w != null && w.SeatedIn != null && w.SeatedIn.SourceName == r.Recipe.machine && !w.HasGrounds && !w.BasketDirty;
            },

            // ---- 吧台第二輪 B 段：牛奶、熱水、可可（設計 §3.4 的名稱） ----
            ["fridge_open"] = r => (r.Station.Fridge != null && r.Station.Fridge.IsOpen) || PitcherFilled(r) || MilkPoured(r),
            ["pitcher_filled"] = r => PitcherFilled(r) || MilkPoured(r),
            ["fridge_closed"] = r => r.Station.Fridge != null && !r.Station.Fridge.IsOpen && (PitcherFilled(r) || MilkPoured(r)),
            ["wand_purged"] = r => AnyWandPurged(r) || MilkStretched(r),
            ["milk_stretched"] = MilkStretched,
            ["milk_hot"] = MilkHot,
            ["steam_closed"] = SteamClosed,
            ["wand_wiped"] = r => r.MilkWand != null && !r.MilkWand.Dirty,
            ["milk_swirled"] = r => r.Swirled || MilkPoured(r),
            ["milk_poured"] = MilkPoured,
            ["cup_at_hot_water"] = r => CupAtHotWater(r) != null || HotWaterInCup(r),
            ["hot_water_in_cup"] = HotWaterInCup,
            ["espresso_in_cup"] = r => r.WorkingCup != null && r.WorkingCup.Ingredients.EspressoG >= r.Station.Milk.traceG && r.WorkingCup.Ingredients.Espresso != null,
            ["cocoa_in_cup"] = CocoaInCup,
            ["cocoa_paste"] = CocoaPaste,
        };

        /// <summary>目標：名稱 → 場景裡的那一樣東西（標小箭頭的地方）。找不到時回傳 null（例如那一樣東西拿在手上）。</summary>
        public static readonly IReadOnlyDictionary<string, Func<BarGuideRun, Component>> Targets = new Dictionary<string, Func<BarGuideRun, Component>>
        {
            ["none"] = r => null,
            ["filter_paper"] = r => r.Station.Filter,
            ["dripper"] = r => DripperTarget(r),
            ["bean_cup"] = r => r.Station.BeanCup,
            ["hopper"] = r => r.Station.Ek43?.Hopper,
            ["catch_cup"] = r => r.Station.CatchCup,
            ["ek43_spout"] = r => r.Station.Ek43 == null ? null : r.Station.Ek43.CupClamped ? (Component)r.Station.CatchCup : r.Station.Ek43.CatchSpot,
            ["ek43_dial"] = r => r.Station.Ek43?.Dial,
            ["ek43_switch"] = r => r.Station.Ek43?.Switch,
            ["scale"] = r => r.Station.PourOver?.ServerOnScale != null ? (Component)r.Station.PourOver.ServerOnScale : r.Station.PourOver?.ScaleSpot,
            ["kettle"] = r => r.Station.Kettle,
            ["server"] = r => r.Station.Server,
            ["mug"] = r => FreeCup(r, BaristaLayout.CupCount, BaristaLayout.MugCount),
            ["serving_spot"] = r => r.Station.ServingSpots.Count > 0 ? r.Station.ServingSpots[0].Socket : null,
            ["filter_bin"] = r => r.Station.FilterBin != null ? r.Station.FilterBin.Socket : null,
            ["portafilter"] = r => WorkingOrHome(r),
            ["knock_box"] = r => r.Station.KnockBox,
            ["towel"] = r => r.Station.Towel,
            ["grinder_fork"] = r => r.Station.Grinder?.Fork,
            ["tamper"] = r => r.Station.Tamper,
            ["tamp_mat"] = r => r.Station.TampMat,
            // 填壓：把手還在磨豆機上 → 把手（拿起來）；拿在手上 → 填壓墊；放在填壓墊上 → 填壓器；拿著填壓器 → 把手（對準它壓）
            ["tamp"] = r =>
            {
                Portafilter w = r.Working;
                if (w == null) return r.Station.Tamper;
                if (w.IsHeld) return r.Station.TampMat;
                if (r.Station.Tamper != null && r.Station.Tamper.IsHeld) return w;
                if (w.Socket != null && w.Socket != r.Station.TampMat) return w;
                return r.Station.Tamper;
            },
            ["group"] = r => GroupFor(r)?.Seat,
            ["group_tray"] = r => GroupFor(r)?.Tray,
            ["warmer_cup"] = r => r.Recipe.machine == DrinkSources.Leva
                ? FreeCup(r, BaristaLayout.CupCount + BaristaLayout.MugCount, BaristaLayout.LevaCupCount)
                : FreeCup(r, 0, BaristaLayout.CupCount),
            ["brewed_cup"] = r => BrewedCup(r),
            ["paddle"] = r => MechanismOf(GroupFor(r), " 的撥桿"),
            ["lever"] = r => MechanismOf(GroupFor(r), " 的拉霸"),

            // ---- 吧台第二輪 B 段 ----
            ["latte_cup"] = r => FreeCupOfKind(r, CupKind.LatteCup),
            ["cappuccino_cup"] = r => FreeCupOfKind(r, CupKind.CappuccinoCup),
            ["working_cup"] = r => r.WorkingCup,
            ["espresso_cup"] = r => EspressoCupForTransfer(r),
            ["pitcher"] = r => r.Station.Pitcher,
            ["fridge"] = r => r.Station.Fridge != null ? (Component)r.Station.Fridge.Panel : null,
            ["milk"] = r => MilkBottleFor(r),
            ["steam_wand"] = r => WandFor(r),
            ["steam_valve"] = r => WandFor(r)?.Valve,
            ["steam_towel"] = r => r.Station.SteamTowel,
            ["hot_water_spot"] = r => TapFor(r)?.Spot,
            ["hot_water_knob"] = r => TapFor(r)?.Knob,
            ["cocoa"] = r => r.Station.Cocoa,
            ["stir_spoon"] = r => r.Station.StirSpoon,
        };

        /// <summary>機器的名稱：strada、leva，或空字串（手沖）。</summary>
        public static bool IsKnownMachine(string machine) => string.IsNullOrEmpty(machine) || machine == DrinkSources.Strada || machine == DrinkSources.Leva;

        /// <summary>做出來的飲料（點單的字串）：飲料表（<see cref="DrinkMenu"/>）上的任何一種（吧台第二輪：拿鐵、卡布奇諾、美式、熱可可…）。</summary>
        public static bool IsKnownDrink(string drink) => DrinkMenu.Exists(drink);

        public static bool IsKnown(string condition) => !string.IsNullOrEmpty(condition) && Conditions.ContainsKey(condition);

        /// <summary>
        /// 目標的名稱：一個名稱，或「a&gt;b」（先拿起 a，拿在手上之後換成 b：例如「bean_cup&gt;hopper」＝先標豆杯，拿起來之後標豆倉）。
        /// </summary>
        public static bool IsKnownTarget(string target)
        {
            if (string.IsNullOrEmpty(target)) return false;
            foreach (string part in target.Split('>'))
                if (!Targets.ContainsKey(part.Trim())) return false;
            return true;
        }

        public static bool Evaluate(string condition, BarGuideRun run)
        {
            if (run == null || !Conditions.TryGetValue(condition ?? string.Empty, out Func<BarGuideRun, bool> test)) return false;
            try
            {
                return test(run);
            }
            catch (NullReferenceException)
            {
                return false;
            }
        }

        public static Component Target(string target, BarGuideRun run)
        {
            if (run == null || string.IsNullOrEmpty(target)) return null;
            if (target.IndexOf('>') >= 0)
            {
                // 「a>b」：a 拿在手上了就標 b
                string[] parts = target.Split('>');
                Component current = null;
                for (int i = 0; i < parts.Length; i++)
                {
                    current = Target(parts[i].Trim(), run);
                    bool held = current is CarryItem item && item.IsHeld;
                    if (!held) return current;
                }
                return current;
            }
            if (!Targets.TryGetValue(target, out Func<BarGuideRun, Component> find)) return null;
            try
            {
                return find(run);
            }
            catch (NullReferenceException)
            {
                return null;
            }
        }

        /// <summary>
        /// 這一步現在做不到的原因（真的做不到的才說；只是還沒做不算）。沒有就是 null。
        /// </summary>
        public static string Blocker(BarStep step, BarGuideRun run)
        {
            if (step == null || run == null) return null;
            BarStation s = run.Station;
            switch (step.done)
            {
                case "filter_folded":
                case "filter_in_dripper":
                    if (s.PourOver != null && s.PourOver.Filter != null && s.PourOver.Filter.Used) return "濾杯裡還有上一杯的濾紙：先把它拿起來，丟進濾紙桶";
                    if (s.Filter != null && s.Filter.Used && s.Filter.IsHeld) return "手上這張是用過的：先丟進濾紙桶";
                    return null;
                case "grounds_in_dripper":
                    if (s.PourOver != null && !s.PourOver.CanTakeGrounds(out string why)) return why;
                    return null;
                case "grinding_done":
                    if (s.Ek43 != null && !s.Ek43.CupClamped && s.Ek43.On) return "出粉口沒有夾接粉杯：粉會灑掉";
                    return null;
                case "dosed":
                case "basket_empty":
                    if (run.Working != null && run.Working.Spent) return step.done == "dosed" ? "把手裡還有用過的粉餅：先在敲渣桶上敲掉" : null;
                    return null;
                case "portafilter_locked":
                    if (run.Working != null && !run.Working.Tamped && run.Working.HasGrounds) return "粉還沒壓：先填壓";
                    return null;
                case "cup_on_tray":
                {
                    Cup held = HeldCup(run);
                    if (held != null && held.Height > BaristaLayout.GroupCupClearance) return "這個杯子太高，放不進沖煮頭下面：換一個矮的";
                    return null;
                }
                case "pitcher_filled":
                    if (s.Fridge != null && !s.Fridge.HasMilk) return "冰箱裡的牛奶用完了";
                    return null;
                case "milk_stretched":
                case "milk_hot":
                    if (s.Pitcher != null && !s.Pitcher.HasMilk) return "奶缸裡還沒有牛奶：先從冰箱拿牛奶倒進去";
                    return null;
                case "hot_water_in_cup":
                    if (CupAtHotWater(run) == null && (run.WorkingCup == null || run.WorkingCup.Ingredients.HotWaterG < 0.5f)) return "熱水出水管下面還沒有杯子";
                    return null;
                default:
                    return null;
            }
        }

        // ---- 共用的判斷 ----

        static bool FilterInDripper(BarGuideRun r) => (r.Station.PourOver != null && r.Station.PourOver.HasFilter) || GroundsInDripper(r);

        static bool GroundsInDripper(BarGuideRun r)
        {
            PourOverStation p = r.Station.PourOver;
            if (p == null) return false;
            return p.GroundsG >= r.Station.Coffee.pourDoseG * 0.8f || (p.Brew != null && p.Brew.Started);
        }

        static bool GrindingDone(BarGuideRun r)
        {
            CatchCup cup = r.Station.CatchCup;
            Ek43Grinder ek43 = r.Station.Ek43;
            bool caught = cup != null && cup.GroundsG >= r.Station.Coffee.pourDoseG * 0.8f && (ek43 == null || !ek43.Grinding);
            return caught || GroundsInDripper(r);
        }

        static bool WaterAtTarget(BarGuideRun r)
        {
            PourOverStation p = r.Station.PourOver;
            // 注到目標再少一點點就算（和「很棒」的容許差取小的：畫面寫 240，就不要在 228 就打勾）
            return p?.Brew != null && p.Brew.PouredG >= r.Station.Coffee.pourWaterG - Mathf.Min(4f, r.Station.Coffee.pourWaterGreatG);
        }

        static bool Dosed(BarGuideRun r)
        {
            Portafilter w = r.Working;
            if (w == null || !w.HasGrounds || w.Spent) return w != null && w.Spent && w.Tamped;
            if (w.Tamped) return true;
            bool grinding = r.Station.Grinder != null && r.Station.Grinder.Grinding && r.Station.Grinder.Fork.Occupant == w;
            return !grinding && w.DoseG >= r.Station.Coffee.espressoDoseG - r.Station.Coffee.espressoDoseToleranceG;
        }

        static bool ShotStarted(BarGuideRun r)
        {
            EspressoGroup g = BrewingGroup(r);
            if (g != null && ((g.Shot != null && g.Shot.Started) || (g.Loaded != null && g.Loaded.Spent))) return true;
            return AnyNewResult(r, DrinkKind.Espresso, r.Recipe.machine);
        }

        /// <summary>這一杯開始之後，有沒有一個杯子做好了這一種飲料（source 不是 null 時，要是那一台做的）。</summary>
        static bool AnyNewResult(BarGuideRun r, DrinkKind kind, string source)
        {
            foreach (Cup cup in r.Station.Cups)
            {
                if (cup == null || !r.IsNewResult(cup)) continue;
                if (cup.Result.Kind != kind) continue;
                if (!string.IsNullOrEmpty(source) && cup.Source != source) continue;
                return true;
            }
            return false;
        }

        /// <summary>手上拿著的沖煮把手（哪一隻手都可以）。</summary>
        public static Portafilter HeldPortafilter(BarGuideRun r)
        {
            InteractionRouter router = r.Station.Router;
            return router.HeldIn(HandSide.Right) as Portafilter ?? router.HeldIn(HandSide.Left) as Portafilter;
        }

        static Cup HeldCup(BarGuideRun r)
        {
            InteractionRouter router = r.Station.Router;
            return router.HeldIn(HandSide.Right) as Cup ?? router.HeldIn(HandSide.Left) as Cup;
        }

        /// <summary>這一杯正在用的沖煮頭：那一台機器上，裝著這一杯的把手（或裝著壓好的粉）的那一個。</summary>
        public static EspressoGroup BrewingGroup(BarGuideRun r)
        {
            // 吧台第二輪：拿鐵、卡布先把杯子放到沖煮頭下面——之後就用那一個沖煮頭（空著、裝著這一杯的把手、或裝著壓好的粉的時候）
            EspressoGroup cupGroup = CupGroup(r);
            if (cupGroup != null && (cupGroup.Loaded == null || cupGroup.Loaded == r.Working || cupGroup.Loaded.Tamped)) return cupGroup;
            EspressoGroup fallback = null;
            foreach (EspressoGroup g in r.Station.Groups)
            {
                if (g == null || g.SourceName != r.Recipe.machine || g.Loaded == null) continue;
                if (r.Working != null && g.Loaded == r.Working) return g;
                if (fallback == null && g.Loaded.HasGrounds && g.Loaded.Tamped) fallback = g;
            }
            return fallback;
        }

        /// <summary>標箭頭用的沖煮頭：正在用的那一個；還沒有的話，這一台的第一個空著的、或裝著把手的那一個。</summary>
        static EspressoGroup GroupFor(BarGuideRun r)
        {
            EspressoGroup brewing = BrewingGroup(r);
            if (brewing != null) return brewing;
            EspressoGroup first = null;
            foreach (EspressoGroup g in r.Station.Groups)
            {
                if (g == null || g.SourceName != r.Recipe.machine) continue;
                if (first == null) first = g;
                if (r.Working != null && r.Working.IsHeld && g.Loaded == null) return g;
            }
            return first;
        }

        /// <summary>這一杯的杯子（拿鐵杯、卡布杯）放在這一台的哪一個沖煮頭下面（沒有是 null）。</summary>
        static EspressoGroup CupGroup(BarGuideRun r)
        {
            Cup c = r.WorkingCup;
            if (c == null || c.IsHeld || c.Socket == null) return null;
            return c.Socket.Owner is EspressoGroup g && g.SourceName == r.Recipe.machine ? g : null;
        }

        static Component WorkingOrHome(BarGuideRun r)
        {
            if (r.Working != null) return r.Working;
            // 杯子已經放在某一個沖煮頭下面：卸下那一個沖煮頭上的把手
            EspressoGroup cupGroup = CupGroup(r);
            if (cupGroup != null && cupGroup.Loaded != null) return cupGroup.Loaded;
            foreach (Portafilter p in r.Station.Portafilters)
                if (p != null && p.SeatedIn != null && p.SeatedIn.SourceName == r.Recipe.machine) return p;
            return r.Station.Portafilters.Count > 0 ? r.Station.Portafilters[0] : null;
        }

        /// <summary>從 station.Cups[from] 開始的 count 個杯子裡：已經拿在手上的那一個；沒有的話，第一個空的、沒拿在手上的。</summary>
        static Component FreeCup(BarGuideRun r, int from, int count)
        {
            for (int i = from; i < from + count && i < r.Station.Cups.Count; i++)
            {
                Cup c = r.Station.Cups[i];
                if (c != null && c.IsHeld && !c.HasDrink) return c;
            }
            for (int i = from; i < from + count && i < r.Station.Cups.Count; i++)
            {
                Cup c = r.Station.Cups[i];
                if (c != null && !c.HasDrink && !c.IsHeld) return c;
            }
            return null;
        }

        /// <summary>這一杯做好的杯子（還在吧台上、不在手上的）。</summary>
        static Component BrewedCup(BarGuideRun r)
        {
            // 吧台第二輪：牛奶、熱水、可可的做法——這一杯的杯子
            if (r.WorkingCup != null && r.Recipe.drink != DrinkTasting.WantPourOver && r.Recipe.drink != DrinkTasting.WantEspresso) return r.WorkingCup;
            DrinkKind kind = r.Recipe.drink == DrinkTasting.WantPourOver ? DrinkKind.PourOver : DrinkKind.Espresso;
            foreach (Cup cup in r.Station.Cups)
                if (cup != null && cup.HasDrink && cup.Result != null && cup.Result.Kind == kind && r.IsNewResult(cup)) return cup;
            foreach (Cup cup in r.Station.Cups)
                if (cup != null && cup.HasDrink && cup.Contents == kind && !cup.IsHeld) return cup;
            return null;
        }

        static Component DripperTarget(BarGuideRun r)
        {
            PourOverStation p = r.Station.PourOver;
            if (p == null) return null;
            if (p.Filter != null) return p.Filter;
            if (p.FilterSpot != null) return p.FilterSpot;
            return p.Dripper;
        }

        // ---- 吧台第二輪 B 段：共用的判斷 ----

        /// <summary>這一杯要打的牛奶的目標（拿鐵、卡布、熱可可；其他做法照拿鐵）。</summary>
        public static MilkTarget TargetFor(BarGuideRun r) => r.Station.Milk.TargetFor(DrinkMenu.Get(r.Recipe.drink)?.BaseId ?? r.Recipe.drink) ?? r.Station.Milk.latte;

        static bool PitcherFilled(BarGuideRun r)
        {
            MilkPitcher p = r.Station.Pitcher;
            if (p == null) return false;
            // 到刻線才打勾（差 4 公克以內）：太早打勾的話，照著卡做的人倒到九成就停，拿鐵會倒不到九分滿
            return p.MilkG >= TargetFor(r).pitcherLineG - 4f || p.WasSteamed;
        }

        /// <summary>
        /// 進氣夠了：發泡量到「很棒」範圍的前四分之一（拿鐵 18.75 %、卡布 40 %、熱可可 13.75 %；照設定裡的範圍算，不另外定數字）。
        /// merge.md 建議的是「很棒下限的 60 %」：照卡上的勾就往下一步的人會停在泡太少（拿鐵 9 %），所以改成這樣。
        /// </summary>
        static bool MilkStretched(BarGuideRun r)
        {
            MilkPitcher p = r.Station.Pitcher;
            MilkTarget t = TargetFor(r);
            bool now = p != null && p.Steam != null && p.Steam.StretchSeconds > 0f && p.Steam.AirRatio >= t.foamGreatMin + 0.25f * (t.foamGreatMax - t.foamGreatMin);
            return now || MilkHot(r);
        }

        /// <summary>
        /// 夠熱了：溫度到「很棒」範圍的中間（預設 60 °C）。merge.md 建議的是「很棒的下限」：剛好到 55 °C 就停的話，放一下就涼到 55 以下（不夠熱），所以改成中間。
        /// </summary>
        static bool MilkHot(BarGuideRun r)
        {
            MilkPitcher p = r.Station.Pitcher;
            MilkTarget t = TargetFor(r);
            bool now = p != null && p.Steam != null && p.Steam.TempC >= (t.tempGreatMinC + t.tempGreatMaxC) / 2f;
            return now || MilkPoured(r);
        }

        static bool SteamClosed(BarGuideRun r)
        {
            MilkPitcher p = r.Station.Pitcher;
            if (MilkPoured(r)) return true;
            if (p == null || !p.WasSteamed || p.Steaming || p.Docked != null) return false;
            return p.LastWand == null || !p.LastWand.IsOn || p.Under == null;
        }

        static bool MilkPoured(BarGuideRun r)
        {
            Cup c = r.WorkingCup;
            if (c == null) return false;
            if (c.Ingredients.MilkG < r.Station.Milk.traceG) return false;
            // 卡上寫「倒到九分滿」：到了才打勾（不然卡一換到下一步，倒的人就看不到滿了幾成）；只倒到七成也可以，拿起杯子、端出去就算
            return c.FillRatio >= r.Station.Milk.fillGreatMin || (c.FillRatio >= r.Station.Milk.fillOkMin && (c.IsHeld || r.ServedFlag));
        }

        static bool AnyWandPurged(BarGuideRun r)
        {
            foreach (SteamWand w in r.Station.SteamWands)
                if (w != null && w.Purged) return true;
            return false;
        }

        /// <summary>這一杯要用的熱水量（美式的水、熱可可攪糊的水）。</summary>
        static float HotWaterTarget(BarGuideRun r)
        {
            string id = DrinkMenu.Get(r.Recipe.drink)?.BaseId ?? r.Recipe.drink;
            return id == DrinkMenu.HotCocoa ? r.Station.Milk.cocoaPasteWaterG : r.Station.Milk.americanoWaterG;
        }

        static bool HotWaterInCup(BarGuideRun r)
        {
            Cup c = r.WorkingCup;
            float target = HotWaterTarget(r);
            // 到了卡上的克數才打勾（差一點點也算：差 2 公克或 5 %）；太早打勾的話，照著卡做的人會停在八成
            return c != null && c.Ingredients.HotWaterG >= target - Mathf.Max(2f, target * 0.05f);
        }

        static bool CocoaInCup(BarGuideRun r)
        {
            Cup c = r.WorkingCup;
            return c != null && c.Ingredients.CocoaG >= r.Station.Milk.CocoaRecipeG - 1f;
        }

        static bool CocoaPaste(BarGuideRun r)
        {
            Cup c = r.WorkingCup;
            if (c == null) return false;
            CupContents i = c.Ingredients;
            bool paste = i.StirTurns >= r.Station.Milk.cocoaStirTurns && i.HotWaterG >= r.Station.Milk.traceG && i.CocoaG >= r.Station.Milk.traceG;
            return paste || MilkPoured(r);
        }

        /// <summary>這一杯放在熱水出水管下面的杯子（沒有就是 null）。</summary>
        static Cup CupAtHotWater(BarGuideRun r)
        {
            foreach (HotWaterTap tap in r.Station.HotWaterTaps)
                if (tap != null && tap.CupUnder != null && (r.WorkingCup == null || tap.CupUnder == r.WorkingCup)) return tap.CupUnder;
            return null;
        }

        /// <summary>這一杯用哪一支蒸氣管：打過這一杯的那一支；還沒打的話，照做法（拿鐵、卡布：Strada 右邊；熱可可：Leva 左邊）。</summary>
        public static SteamWand WandFor(BarGuideRun r)
        {
            if (r.MilkWand != null) return r.MilkWand;
            MilkPitcher p = r.Station.Pitcher;
            if (p != null && p.Docked != null) return p.Docked;
            int index = r.Recipe.machine == DrinkSources.Leva ? 2 : 1;
            return index < r.Station.SteamWands.Count ? r.Station.SteamWands[index] : null;
        }

        /// <summary>這一杯用哪一支熱水出水管：這一杯的杯子已經在下面的那一支；不然照做法的機器。</summary>
        public static HotWaterTap TapFor(BarGuideRun r)
        {
            foreach (HotWaterTap tap in r.Station.HotWaterTaps)
                if (tap != null && r.WorkingCup != null && tap.CupUnder == r.WorkingCup) return tap;
            foreach (HotWaterTap tap in r.Station.HotWaterTaps)
                if (tap != null && tap.Machine == r.Recipe.machine) return tap;
            return r.Station.HotWaterTaps.Count > 0 ? r.Station.HotWaterTaps[0] : null;
        }

        static Component MilkBottleFor(BarGuideRun r)
        {
            MilkFridge f = r.Station.Fridge;
            if (f == null) return null;
            foreach (MilkBottle b in f.Bottles)
                if (b != null && b.IsHeld) return b;
            foreach (MilkBottle b in f.Bottles)
                if (b != null && b.HasMilk) return b;
            return null;
        }

        /// <summary>這一種杯子裡：已經拿在手上的那一個；沒有的話，第一個空的、沒拿在手上的。</summary>
        static Component FreeCupOfKind(BarGuideRun r, CupKind kind)
        {
            if (r.WorkingCup != null && r.WorkingCup.CupType == kind) return r.WorkingCup;
            foreach (Cup c in r.Station.Cups)
                if (c != null && c.CupType == kind && c.IsHeld && !c.HasDrink) return c;
            foreach (Cup c in r.Station.Cups)
                if (c != null && c.CupType == kind && !c.HasDrink && !c.IsHeld) return c;
            return null;
        }

        /// <summary>美式：剛做好的那一杯濃縮（在濃縮杯裡，要倒進馬克杯）。</summary>
        static Component EspressoCupForTransfer(BarGuideRun r)
        {
            foreach (Cup cup in r.Station.Cups)
                if (cup != null && cup != r.WorkingCup && cup.CupType == CupKind.EspressoCup && cup.HasDrink && cup.Result != null && r.IsNewResult(cup)) return cup;
            return null;
        }

        /// <summary>
        /// 這一杯是不是「做到一半」（吧台第二輪：做到一半來了新的點單，卡不會換掉）：已經開始動手做了東西——磨了粉、放了濾紙或豆子、
        /// 奶缸裡倒了牛奶、杯子裡放了東西——而且還沒做完。只是拿起來看看、放回去不算。
        /// </summary>
        public static bool CupUnderway(BarGuideRun r)
        {
            if (r == null || r.Complete) return false;
            BarStation s = r.Station;
            if (r.WorkingCup != null && r.WorkingCup.HasDrink) return true;
            if (string.IsNullOrEmpty(r.Recipe.machine) && r.Recipe.drink == DrinkMenu.PourOver)
            {
                PourOverStation p = s.PourOver;
                return (p != null && (p.GroundsG > 0.05f || p.Brew != null)) || (s.CatchCup != null && s.CatchCup.HasGrounds)
                    || (s.Ek43 != null && s.Ek43.HopperBeansG > 0.1f) || (s.Server != null && s.Server.HasDrink);
            }
            Portafilter w = r.Working;
            if (w != null && w.HasGrounds && !w.Spent) return true;
            EspressoGroup g = BrewingGroup(r);
            if (g != null && g.Shot != null) return true;
            if (AnyNewResult(r, DrinkKind.Espresso, r.Recipe.machine) && !r.ServedFlag) return true;
            if (DrinkMenu.UsesSteamedMilk(r.Recipe.drink) && s.Pitcher != null && s.Pitcher.HasMilk) return true;
            return false;
        }

        // ---- 吧台第二輪：要等的步驟的進度（卡上、筆記本上多一行，看得出還要等多久／到了沒） ----

        /// <summary>
        /// 這一步現在的進度：一句話（「碼表停了 9／15 秒」「杯子 24.3／36 公克」）和 0–1 的比例（沒有比例是 -1）。
        /// 不是要等、或還沒開始的步驟回傳 false。
        /// </summary>
        public static bool Progress(BarStep step, BarGuideRun run, out string text, out float fraction)
        {
            text = null;
            fraction = -1f;
            if (step == null || run == null) return false;
            BarStation s = run.Station;
            CoffeeSettings coffee = s.Coffee;
            MilkSettings milk = s.Milk;
            switch (step.done)
            {
                case "bloomed":
                {
                    PourOverBrew brew = s.PourOver?.Brew;
                    if (brew == null || brew.Bloomed) return false;
                    if (brew.BloomPauseAtG >= 0f)
                    {
                        text = $"悶蒸：停了 {brew.BloomPauseSeconds:0}／{coffee.bloomSeconds:0} 秒（秤上的碼表）";
                        fraction = Mathf.Clamp01(brew.BloomPauseSeconds / coffee.bloomSeconds);
                    }
                    else
                    {
                        text = $"秤上 {brew.PouredG:0} 公克（悶蒸注 {coffee.bloomWaterMinG:0}–{coffee.bloomWaterMaxG:0} 公克就停）";
                        fraction = Mathf.Clamp01(brew.PouredG / Mathf.Max(1f, coffee.bloomWaterMinG + 15f));
                    }
                    return true;
                }
                case "water_at_target":
                {
                    PourOverBrew brew = s.PourOver?.Brew;
                    if (brew == null) return false;
                    text = $"秤上 {brew.PouredG:0}／{coffee.pourWaterG:0} 公克";
                    fraction = Mathf.Clamp01(brew.PouredG / coffee.pourWaterG);
                    return true;
                }
                case "drained":
                {
                    PourOverBrew brew = s.PourOver?.Brew;
                    if (brew == null || !brew.Started) return false;
                    text = brew.Drained ? "滴完了" : $"還在滴：碼表 {brew.Seconds:0} 秒（大約 {coffee.PourSecondsTarget:0} 秒滴完）";
                    fraction = brew.Drained ? 1f : Mathf.Clamp01(brew.Seconds / coffee.PourSecondsTarget);
                    return true;
                }
                case "dosed":
                {
                    Portafilter w = run.Working;
                    if (s.Grinder == null || w == null || s.Grinder.Fork.Occupant != w) return false;
                    text = $"磨豆機 {w.DoseG:0.0}／{coffee.espressoDoseG:0.0} 公克";
                    fraction = Mathf.Clamp01(w.DoseG / coffee.espressoDoseG);
                    return true;
                }
                case "lever_released":
                {
                    EspressoGroup g = BrewingGroup(run);
                    if (g == null || !(g.Source is LevaLever lever) || !lever.HeldDown || g.Shot == null) return false;
                    text = $"預浸 {g.Shot.Seconds:0} 秒（停 {coffee.preinfusionSecondsMin:0}–{coffee.preinfusionSecondsMax:0} 秒再放手）";
                    fraction = Mathf.Clamp01(g.Shot.Seconds / coffee.preinfusionSecondsMin);
                    return true;
                }
                case "shot_done":
                {
                    EspressoGroup g = BrewingGroup(run);
                    Cup cup = g != null ? g.CupOnTray : null;
                    if (g == null || g.Shot == null || cup == null) return false;
                    text = $"杯子 {cup.Ingredients.EspressoG:0.0}／{coffee.espressoYieldG:0} 公克・碼表 {g.Shot.Seconds:0} 秒";
                    fraction = Mathf.Clamp01(cup.Ingredients.EspressoG / coffee.espressoYieldG);
                    return true;
                }
                case "pitcher_filled":
                {
                    MilkPitcher p = s.Pitcher;
                    if (p == null) return false;
                    float line = TargetFor(run).pitcherLineG;
                    text = $"奶缸 {p.MilkG:0}／{line:0} 公克（內側的刻線）";
                    fraction = Mathf.Clamp01(p.MilkG / line);
                    return true;
                }
                case "milk_stretched":
                {
                    MilkPitcher p = s.Pitcher;
                    if (p == null || p.Steam == null) return false;
                    MilkTarget t = TargetFor(run);
                    text = $"發泡 {p.Steam.AirRatio * 100f:0}%（目標 {t.foamGreatMin * 100f:0}–{t.foamGreatMax * 100f:0}%）・溫度 {p.TempC:0} °C";
                    fraction = Mathf.Clamp01(p.Steam.AirRatio / Mathf.Max(0.01f, t.foamGreatMin));
                    return true;
                }
                case "milk_hot":
                {
                    MilkPitcher p = s.Pitcher;
                    if (p == null || p.Steam == null) return false;
                    MilkTarget t = TargetFor(run);
                    text = $"溫度 {p.TempC:0} °C（目標 {t.tempGreatMinC:0}–{t.tempGreatMaxC:0} °C）・發泡 {p.Steam.AirRatio * 100f:0}%";
                    fraction = Mathf.Clamp01((p.TempC - milk.fridgeTempC) / Mathf.Max(1f, t.tempGreatMinC - milk.fridgeTempC));
                    return true;
                }
                case "hot_water_in_cup":
                {
                    Cup c = run.WorkingCup ?? CupAtHotWater(run);
                    if (c == null) return false;
                    float target = HotWaterTarget(run);
                    text = $"熱水 {c.Ingredients.HotWaterG:0}／{target:0} 公克（沖煮頭旁的小螢幕）";
                    fraction = Mathf.Clamp01(c.Ingredients.HotWaterG / target);
                    return true;
                }
                case "cocoa_in_cup":
                {
                    Cup c = run.WorkingCup;
                    if (c == null) return false;
                    int now = Mathf.RoundToInt(c.Ingredients.CocoaG / milk.cocoaScoopG);
                    text = $"可可粉 {now}／{milk.cocoaScoops} 匙";
                    fraction = Mathf.Clamp01(c.Ingredients.CocoaG / milk.CocoaRecipeG);
                    return true;
                }
                case "cocoa_paste":
                {
                    Cup c = run.WorkingCup;
                    if (c == null) return false;
                    text = $"攪了 {c.Ingredients.StirTurns:0}／{milk.cocoaStirTurns:0} 圈";
                    fraction = Mathf.Clamp01(c.Ingredients.StirTurns / Mathf.Max(1f, milk.cocoaStirTurns));
                    return true;
                }
                case "milk_poured":
                {
                    Cup c = run.WorkingCup;
                    if (c == null) return false;
                    text = $"杯子 {Mathf.Min(c.FillRatio, 1.2f) * 100f:0}% 滿（九分滿到滿；滿出來就灑了）";
                    fraction = Mathf.Clamp01(c.FillRatio / milk.fillGreatMin);
                    return true;
                }
                default:
                    return false;
            }
        }

        static Component MechanismOf(EspressoGroup group, string suffix)
        {
            if (group == null) return null;
            Transform t = group.transform.parent != null ? group.transform.parent.Find(group.GroupName + suffix) : null;
            return t != null ? t.GetComponent<HingeControl>() : null;
        }
    }
}
