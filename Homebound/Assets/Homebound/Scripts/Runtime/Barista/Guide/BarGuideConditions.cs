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
            ["tamped"] = r => r.Working != null && r.Working.Tamped,
            // 裝上沖煮頭了（放上去之後會自己轉到鎖緊，0.3 秒；VR 放開握把也一樣）
            ["portafilter_locked"] = r =>
            {
                EspressoGroup g = BrewingGroup(r);
                return g != null && g.Loaded != null && g.Loaded.Tamped;
            },
            ["cup_on_tray"] = r => BrewingGroup(r)?.CupOnTray != null,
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
        };

        /// <summary>機器的名稱：strada、leva，或空字串（手沖）。</summary>
        public static bool IsKnownMachine(string machine) => string.IsNullOrEmpty(machine) || machine == DrinkSources.Strada || machine == DrinkSources.Leva;

        /// <summary>做出來的飲料（點單的字串）。之後的段落加 latte、cappuccino… 時在這裡加。</summary>
        public static bool IsKnownDrink(string drink) => drink == DrinkTasting.WantEspresso || drink == DrinkTasting.WantPourOver;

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

        static Component WorkingOrHome(BarGuideRun r)
        {
            if (r.Working != null) return r.Working;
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

        static Component MechanismOf(EspressoGroup group, string suffix)
        {
            if (group == null) return null;
            Transform t = group.transform.parent != null ? group.transform.parent.Find(group.GroupName + suffix) : null;
            return t != null ? t.GetComponent<HingeControl>() : null;
        }
    }
}
