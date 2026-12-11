using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime.Audio;
using Homebound.Runtime.Barista;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Player;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 順序指引（第八批 bar1，使用者第 1 點：「不熟咖啡的根本不知道要怎麼煮」）——桌面。
    /// <para>
    /// 驗收 1：測試裡的「玩家」完全不知道步驟，每一幀只看畫面：指引現在標出來的那一樣東西（小箭頭）、步驟卡上的那一句，
    /// 做最直覺的事（空手就拿起來；拿著東西就放上去或對它按 E；標的是機構就握住拖；標的是開關就按；要等的就等），
    /// 手沖、Strada、Leva 各做出一杯「不錯」以上。讀得到的數字（秤的克數、沖煮頭的克數、刻度）照畫面上的字讀。
    /// 每一步畫面上的字記成逐字稿（tools-bar1/results/readthrough.md）。
    /// </para>
    /// 時間用固定的步進（每一幀 1/30 秒）。同一組測試跑兩次：吧台不轉，和轉 270 度（咖啡廳裡的吧台）。
    /// </summary>
    [TestFixture(0f)]
    [TestFixture(270f)]
    public class BarGuidePlayTests
    {
        const HandSide Hand = HandSide.Right;
        const float Step = 1f / 30f;
        readonly float _yaw;

        GameObject _root;
        InteractionRouter _router;
        BarStation _station;
        CoffeeSettings _coffee;
        BaristaFeel _feel;
        readonly StringBuilder _transcript = new StringBuilder();

        public BarGuidePlayTests(float yaw)
        {
            _yaw = yaw;
        }

        BarGuide Guide => _station.Guide;

        [SetUp]
        public void SetUp()
        {
            Time.captureDeltaTime = Step;
            _root = new GameObject("【自動測試】順序指引的吧台");
            _router = new InteractionRouter();
            _coffee = new CoffeeSettings();
            _feel = new BaristaFeel();
            var cam = new GameObject("【自動測試】鏡頭");
            cam.transform.SetParent(_root.transform, false);
            Quaternion facing = Quaternion.Euler(0f, _yaw, 0f);
            cam.transform.localPosition = facing * new Vector3(1.4f, 0.6f, -0.5f);
            cam.transform.localRotation = facing;
            cam.AddComponent<PlayerHands>().Init(_router);
            _station = BarBench.Build(_root.transform, Vector3.zero, facing, _router, _coffee, _feel);
            _transcript.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            if (_root != null) UnityEngine.Object.Destroy(_root);
        }

        // ---- 「玩家」：只看指引 ----

        readonly System.Collections.Generic.List<string> _log = new System.Collections.Generic.List<string>();

        void Note(string what)
        {
            _log.Add(what);
            if (_log.Count > 12) _log.RemoveAt(0);
        }

        void Submit(Intent intent, string what)
        {
            IntentResult result = _router.Submit(intent);
            Note(what + (result.Accepted ? string.Empty : "（不行：" + result.Reason + "）"));
            Assert.IsTrue(result.Accepted, $"{what}：{result}");
        }

        IGrabbable Held => _router.HeldIn(Hand);

        static float ReadNumber(SegmentDisplay display)
        {
            if (display == null) return 0f;
            float.TryParse(display.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float value);
            return value;
        }

        /// <summary>步驟卡上那一句裡的第一個數字（「轉到 9」「注到 240 公克」「36 公克左右」）。</summary>
        static float FirstNumber(string text)
        {
            Match m = Regex.Match(text ?? string.Empty, @"\d+(\.\d+)?");
            return m.Success ? float.Parse(m.Value, CultureInfo.InvariantCulture) : 0f;
        }

        SegmentDisplay Display(Transform parent, string name)
        {
            Transform t = parent.Find(name);
            return t != null ? t.GetComponent<SegmentDisplay>() : null;
        }

        /// <summary>
        /// 照著指引做一杯：每一輪看一次現在這一步和小箭頭標的東西，做一個動作（可能跨好幾幀），直到這一杯做完。
        /// 回傳放到出杯位置的那一杯。
        /// </summary>
        IEnumerator FollowGuide(string recipeId, float maxGameSeconds, Action<Cup> served)
        {
            Cup servedCup = null;
            void OnServed(ServingSpot spot, Cup cup) => servedCup = cup;
            _station.Served += OnServed;
            Guide.Choose(recipeId);
            yield return null;
            if (Guide.Run.Complete) Guide.Restart(recipeId);
            yield return null;
            string lastStep = null;
            float start = Time.time;
            int actions = 0;
            while (!Guide.Run.Complete && Time.time - start < maxGameSeconds && actions < 4000)
            {
                BarStep step = Guide.CurrentStep;
                if (step == null) break;
                if (step.id != lastStep)
                {
                    // 新的一步：把畫面上的字記下來（逐字稿），桌面玩家讀的是「怎麼按」那一句
                    _transcript.AppendLine($"#### {Guide.Recipe.name}：第 {Guide.Run.Current + 1} 步（遊戲時間 {Time.time - start:F0} 秒）");
                    _transcript.AppendLine("```");
                    _transcript.Append(BarGuideView.Of(Guide, vr: false).ToText(false));
                    _transcript.AppendLine("```");
                    _transcript.AppendLine($"（小箭頭標在：{(Guide.CurrentTarget != null ? ((IInteractable)Guide.CurrentTarget.GetComponent(typeof(IInteractable)))?.InteractableName ?? Guide.CurrentTarget.name : "沒有")}）");
                    // 上一步的說明叫你「停幾秒」：照做
                    if (lastStep != null && Guide.Recipe.steps[Guide.Run.Current - 1 >= 0 ? Guide.Run.Current - 1 : 0].text.Contains("停幾秒"))
                        for (float t = 0f; t < 5f; t += Step) yield return null;
                    lastStep = step.id;
                }
                actions++;
                yield return Act(step, Guide.CurrentTarget);
            }
            _station.Served -= OnServed;
            if (!Guide.Run.Complete) SaveTranscript(recipeId + "-沒做完");
            Assert.IsTrue(Guide.Run.Complete, $"{recipeId}：照著指引做完了（停在第 {Guide.Run.Current + 1} 步「{Guide.CurrentStep?.text}」，阻擋：{Guide.CurrentBlocker}；" +
                $"箭頭：{Guide.CurrentTarget}；手上：{Held}；奶缸 {(_station.Pitcher != null ? _station.Pitcher.MilkG : 0f):0} 公克；這一杯：{Guide.Run.WorkingCup?.Built}；" +
                $"最後幾個動作：{string.Join(" → ", _log)}）");
            _transcript.AppendLine($"#### {Guide.Recipe.name}：做完了");
            _transcript.AppendLine("```");
            _transcript.Append(BarGuideView.Of(Guide, vr: false).ToText(false));
            _transcript.AppendLine("```");
            served(servedCup);
        }

        IEnumerator Act(BarStep step, Component target)
        {
            IGrabbable held = Held;

            // 吧台第二輪：牛奶、熱水、可可那幾步（讀卡上的進度，照做）
            if (HandlesMilk(step, target))
            {
                yield return Milk(step, target);
                yield break;
            }

            // 沒有標任何東西：要等的那一步。手上有東西（例如細口壺）就先放開（F），然後等
            if (target == null)
            {
                if (held != null) Submit(Intent.Release(Hand), "放開手上的東西");
                yield return null;
                yield break;
            }

            // 標的是機構（刻度盤、撥桿、拉霸）
            if (target is HingeControl hinge)
            {
                yield return Mechanism(step, hinge);
                yield break;
            }

            // 標的是按鈕（EK43 的開關）
            if (target is PressButton button)
            {
                if (held != null)
                {
                    Submit(Intent.Release(Hand), "先放開手上的東西");
                    yield return null;
                }
                Submit(Intent.Press(Hand, button), "按開關");
                for (int i = 0; i < 300 && Guide.CurrentStep == step; i++) yield return null;
                yield break;
            }

            // 標的就是手上拿的東西：步驟卡說按一下左鍵（折濾紙）
            if (held != null && ReferenceEquals(target, held as Component))
            {
                ((IHandDriven)held).DriveByPointer(new PointerDrive { Use = true, UseDown = true, DeltaTime = Step });
                yield return null;
                yield break;
            }

            // 拿著細口壺，標的是濾杯：注水
            if (held is Kettle kettle)
            {
                yield return Pour(step, kettle);
                yield break;
            }

            // 拿著填壓器，標的是沖煮把手，卡上說「按住左鍵」：按住左鍵壓（滑鼠不動）
            if (held is Tamper tamper && target is Portafilter toTamp && step.desktop.Contains("按住左鍵") && !toTamp.Tamped)
            {
                for (int i = 0; i < 120 && !toTamp.Tamped; i++)
                {
                    tamper.DriveByPointer(new PointerDrive { Use = true, UseDown = i == 0, Aimed = toTamp, DeltaTime = Step });
                    yield return null;
                }
                for (int i = 0; i < 45; i++)
                {
                    tamper.DriveByPointer(new PointerDrive { Use = true, Aimed = toTamp, DeltaTime = Step });
                    yield return null;
                }
                tamper.DriveByPointer(new PointerDrive { UseUp = true, Aimed = toTamp, DeltaTime = Step });
                yield return null;
                yield break;
            }

            // 拿著東西，標的是放置點：放上去
            if (held != null && target is ItemSocket socket)
            {
                if (socket.Occupant != null)
                {
                    yield return null;
                    yield break;
                }
                Submit(Intent.Offer(Hand, socket), "放到 " + socket.InteractableName);
                yield return null;
                yield break;
            }

            // 拿著東西，標的是可以「對它用」的東西（豆倉、敲渣桶、毛巾、馬克杯、濾杯裡的濾紙）：按 E
            if (held != null && target is IToolTarget tool && tool.CanUse(held, out _))
            {
                Submit(Intent.Use(Hand, tool), "對 " + tool.InteractableName + " 按 E");
                yield return null;
                yield break;
            }

            // 標的是一樣拿得起來的東西（還沒拿）：手上有別的就先放開，再拿起來
            if (target is CarryItem item && !item.IsHeld)
            {
                if (held != null)
                {
                    Submit(Intent.Release(Hand), "先放開手上的東西");
                    yield return null;
                    yield break;
                }
                // 步驟卡說「杯子到 36 公克左右時，把杯子拿走」：看沖煮頭的小螢幕，到了才拿
                if (step.done == "shot_done" && item is Cup && step.text.Contains("公克"))
                {
                    float want = FirstNumber(step.text) - 1f;
                    EspressoGroup group = item.Socket != null ? item.Socket.Owner as EspressoGroup : null;
                    SegmentDisplay grams = group != null ? Display(group.transform.parent, group.GroupName + " 的克數") : null;
                    for (int i = 0; i < 2400 && ReadNumber(grams) < want; i++) yield return null;
                }
                // 還在機器上忙的（例如還在磨）：等
                if (item is Portafilter onFork && _station.Grinder.Fork.Occupant == onFork && _station.Grinder.Grinding)
                {
                    yield return null;
                    yield break;
                }
                Submit(Intent.Grab(Hand, item), "拿起 " + item.InteractableName);
                yield return null;
                yield break;
            }

            // 空手、標的是放好東西的放置點（例如還在磨的把手架）：等
            Note("等（" + target + "）");
            yield return null;
        }

        IEnumerator Mechanism(BarStep step, HingeControl hinge)
        {
            if (Held != null && !ReferenceEquals(Held, hinge))
            {
                Submit(Intent.Release(Hand), "先放開手上的東西");
                yield return null;
            }
            if (!hinge.IsHeld) Submit(Intent.Grab(Hand, hinge), "握住 " + hinge.InteractableName);

            if (hinge == _station.Ek43.Dial)
            {
                // 「轉到 9」：看機身上的數字，往右拖變粗、往左拖變細
                float goal = FirstNumber(step.text);
                SegmentDisplay shown = Display(_station.Ek43.transform, "刻度");
                for (int i = 0; i < 600; i++)
                {
                    float now = ReadNumber(shown);
                    if (Mathf.Abs(now - goal) <= 0.15f) break;
                    hinge.DriveByPointer(new PointerDrive { Use = true, Delta = new Vector2(Mathf.Sign(goal - now) * Mathf.Clamp(Mathf.Abs(goal - now) * 3f, 0.2f, 4f), 0f), DeltaTime = Step });
                    yield return null;
                }
                Submit(Intent.Release(Hand), "放開刻度盤");
                yield return null;
                yield break;
            }

            if (hinge.GetComponent<StradaPaddle>() != null)
            {
                if (step.done == "shot_started")
                {
                    // 往左撥到底
                    hinge.DriveByPointer(new PointerDrive { Use = true, Delta = new Vector2(-200f, 0f), DeltaTime = Step });
                    for (int i = 0; i < 90 && Guide.CurrentStep == step; i++) yield return null;
                    yield break;
                }
                // 「到 36 公克左右時撥回來」：看沖煮頭左邊小螢幕上的克數
                float want = FirstNumber(step.text) - 0.5f;
                EspressoGroup group = BarGuideConditions.BrewingGroup(Guide.Run);
                SegmentDisplay grams = group != null ? Display(group.transform.parent, group.GroupName + " 的克數") : null;
                for (int i = 0; i < 2400 && ReadNumber(grams) < want; i++) yield return null;
                hinge.DriveByPointer(new PointerDrive { Use = true, Delta = new Vector2(200f, 0f), DeltaTime = Step });
                Submit(Intent.Release(Hand), "放開撥桿");
                for (int i = 0; i < 300 && Guide.CurrentStep == step; i++) yield return null;
                yield break;
            }

            if (hinge.GetComponent<LevaLever>() != null)
            {
                if (step.done == "lever_cocked")
                {
                    // 往下拖到底（停幾秒：下一步開始前等）
                    for (int i = 0; i < 30 && Guide.CurrentStep == step; i++)
                    {
                        hinge.DriveByPointer(new PointerDrive { Use = true, Delta = new Vector2(0f, -12f), DeltaTime = Step });
                        yield return null;
                    }
                    yield break;
                }
                // 放開左鍵＝放手
                Submit(Intent.Release(Hand), "放開拉霸");
                for (int i = 0; i < 60 && Guide.CurrentStep == step; i++) yield return null;
                yield break;
            }
            yield return null;
        }

        IEnumerator Pour(BarStep step, Kettle kettle)
        {
            PourOverStation pourOver = _station.PourOver;
            Vector3 centre = pourOver.DripperCentre + Vector3.up * (BaristaLayout.DripperRimY - BaristaLayout.DripperBedY);
            SegmentDisplay grams = Display(pourOver.transform, "秤的克數");
            bool bloom = step.text.Contains("悶蒸");
            float bloomStop = bloom ? 35f : float.MaxValue;
            float t = 0f;
            for (int i = 0; i < 9000 && Guide.CurrentStep == step; i++)
            {
                bool pouring = ReadNumber(grams) < bloomStop;
                float r = (0.5f + 0.42f * Mathf.Sin(t * 1.7f)) * BaristaLayout.DripperBedRadius;
                Vector3 aim = centre + _station.transform.rotation * new Vector3(Mathf.Cos(t * 3.1f), 0f, Mathf.Sin(t * 3.1f)) * r;
                kettle.DriveByPointer(new PointerDrive { Use = pouring, HasAimPoint = true, AimPoint = aim, Aimed = pourOver.Dripper, DeltaTime = Step });
                t += Step;
                yield return null;
            }
            kettle.DriveByPointer(new PointerDrive { UseUp = true, DeltaTime = Step });
        }

        // ---- 吧台第二輪 B 段：牛奶、熱水、可可的「玩家」 ----

        /// <summary>卡上「進度」那一行的兩個數字（「奶缸 120／200 公克」→ 120、200）。沒有就是 (-1, -1)。</summary>
        (float now, float goal) ProgressNumbers()
        {
            string text = BarGuideView.Of(Guide, vr: false).Progress;
            MatchCollection m = Regex.Matches(text ?? string.Empty, @"\d+(\.\d+)?");
            if (m.Count < 2) return (-1f, -1f);
            return (float.Parse(m[0].Value, CultureInfo.InvariantCulture), float.Parse(m[1].Value, CultureInfo.InvariantCulture));
        }

        bool HandlesMilk(BarStep step, Component target)
        {
            IGrabbable held = Held;
            switch (step.done)
            {
                case "fridge_open":
                case "fridge_closed":
                    return target is FridgeDoorPanel;
                case "pitcher_filled":
                    return held is MilkBottle && target is MilkPitcher;
                case "milk_stretched":
                case "milk_hot":
                    return held is MilkPitcher p && p.Docked != null;
                case "steam_closed":
                    return held is MilkPitcher;
                case "milk_swirled":
                    return held is MilkPitcher && ReferenceEquals(target, held as Component);
                case "milk_poured":
                    return held is MilkPitcher && target is Cup;
                case "hot_water_in_cup":
                case "wand_purged":
                    return target is HingeControl;
                case "cocoa_paste":
                    return held is StirSpoon && target is Cup;
                default:
                    return false;
            }
        }

        IEnumerator Milk(BarStep step, Component target)
        {
            IGrabbable held = Held;
            switch (step.done)
            {
                case "fridge_open":
                case "fridge_closed":
                {
                    // 拿著牛奶的話先放開（會自己飛回門架），再按 E 開、關冰箱
                    if (held != null)
                    {
                        Submit(Intent.Release(Hand), "先放開手上的東西");
                        for (int i = 0; i < 20; i++) yield return null;
                    }
                    Submit(Intent.Press(Hand, (IPressable)target), "按冰箱的門");
                    for (int i = 0; i < 60 && Guide.CurrentStep == step; i++) yield return null;
                    yield break;
                }
                case "pitcher_filled":
                {
                    // 對準奶缸按住左鍵倒，看卡上的克數，到了刻線就放開
                    var bottle = (MilkBottle)held;
                    var pitcher = (MilkPitcher)target;
                    for (int i = 0; i < 900 && Guide.CurrentStep == step; i++)
                    {
                        (float now, float goal) = ProgressNumbers();
                        if (goal > 0f && now >= goal) break;
                        bottle.DriveByPointer(new PointerDrive { Use = true, Aimed = pitcher, DeltaTime = Step });
                        yield return null;
                    }
                    bottle.DriveByPointer(new PointerDrive { Aimed = pitcher, DeltaTime = Step });
                    yield return null;
                    yield break;
                }
                case "milk_stretched":
                {
                    // 掛著：按住左鍵（嘶嘶），卡上打勾就是夠了
                    var pitcher = (MilkPitcher)held;
                    pitcher.DriveByPointer(new PointerDrive { Use = true, UseDown = true, DeltaTime = Step });
                    for (int i = 0; i < 600 && Guide.CurrentStep == step; i++)
                    {
                        yield return null;
                        pitcher.DriveByPointer(new PointerDrive { Use = true, DeltaTime = Step });
                    }
                    yield break;
                }
                case "milk_hot":
                {
                    // 滑鼠往上（奶缸往上、管口沉下去：轟），繼續按著，溫度到了卡上打勾
                    var pitcher = (MilkPitcher)held;
                    MilkSettings milk = _station.Milk;
                    if (pitcher.DepthMm < milk.stretchMaxMm + 2f)
                        pitcher.DriveByPointer(new PointerDrive { Use = true, Delta = new Vector2(0f, (18f - pitcher.DepthMm) / milk.desktopDepthMmPerDegree), DeltaTime = Step });
                    for (int i = 0; i < 3000 && Guide.CurrentStep == step; i++)
                    {
                        yield return null;
                        pitcher.DriveByPointer(new PointerDrive { Use = true, DeltaTime = Step });
                    }
                    yield break;
                }
                case "steam_closed":
                {
                    // 放開左鍵（關蒸氣），再按 E 把奶缸拿開
                    var pitcher = (MilkPitcher)held;
                    pitcher.DriveByPointer(new PointerDrive { UseUp = true, DeltaTime = Step });
                    yield return null;
                    if (pitcher.Docked != null) Submit(Intent.Use(Hand, pitcher.Docked), "把奶缸拿開");
                    for (int i = 0; i < 10 && Guide.CurrentStep == step; i++) yield return null;
                    yield break;
                }
                case "milk_swirled":
                {
                    // 沒對準杯子：點一下左鍵＝敲一下
                    var pitcher = (MilkPitcher)held;
                    pitcher.DriveByPointer(new PointerDrive { Use = true, UseDown = true, DeltaTime = Step });
                    yield return null;
                    pitcher.DriveByPointer(new PointerDrive { UseUp = true, DeltaTime = Step });
                    yield return null;
                    yield break;
                }
                case "milk_poured":
                {
                    // 對準杯子按住左鍵倒，看卡上「滿了幾成」：九分滿以上（卡布倒到滿）就放開
                    var pitcher = (MilkPitcher)held;
                    var cup = (Cup)target;
                    float stopAt = cup.CupType == CupKind.CappuccinoCup ? 97f : 93f;
                    for (int i = 0; i < 900 && pitcher.HasMilk; i++)
                    {
                        // 卡上打勾（換到下一步）就停；不然照「滿了幾成」
                        if (Guide.CurrentStep != step) break;
                        (float now, float _) = ProgressNumbers();
                        if (now >= stopAt) break;
                        pitcher.DriveByPointer(new PointerDrive { Use = true, Aimed = cup, DeltaTime = Step });
                        yield return null;
                    }
                    pitcher.DriveByPointer(new PointerDrive { Aimed = cup, DeltaTime = Step });
                    yield return null;
                    yield break;
                }
                case "hot_water_in_cup":
                {
                    // 按住旋鈕出熱水，看卡上的克數，到了就放開
                    if (held != null)
                    {
                        Submit(Intent.Release(Hand), "先放開手上的東西");
                        yield return null;
                    }
                    var knob = (HingeControl)target;
                    Submit(Intent.Grab(Hand, knob), "按住熱水的旋鈕");
                    for (int i = 0; i < 900; i++)
                    {
                        // 卡上打勾（換到下一步）就放開；不然照卡上的克數
                        if (Guide.CurrentStep != step) break;
                        (float now, float goal) = ProgressNumbers();
                        if (goal > 0f && now >= goal - 0.6f) break;
                        yield return null;
                    }
                    Submit(Intent.Release(Hand), "放開旋鈕");
                    for (int i = 0; i < 10 && Guide.CurrentStep == step; i++) yield return null;
                    yield break;
                }
                case "wand_purged":
                {
                    // 點一下蒸氣開關（放一下蒸氣）
                    if (held != null)
                    {
                        Submit(Intent.Release(Hand), "先放開手上的東西");
                        yield return null;
                    }
                    Submit(Intent.Grab(Hand, (HingeControl)target), "握住蒸氣開關");
                    yield return null;
                    Submit(Intent.Release(Hand), "放開（點一下）");
                    for (int i = 0; i < 30 && Guide.CurrentStep == step; i++) yield return null;
                    yield break;
                }
                case "cocoa_paste":
                {
                    // 對準杯子按住左鍵、移動滑鼠畫圈，攪到卡上打勾
                    var spoon = (StirSpoon)held;
                    var cup = (Cup)target;
                    for (int i = 0; i < 600 && Guide.CurrentStep == step; i++)
                    {
                        spoon.DriveByPointer(new PointerDrive { Use = true, Aimed = cup, Delta = new Vector2(Mathf.Cos(i * 0.4f), Mathf.Sin(i * 0.4f)) * 4f, DeltaTime = Step });
                        yield return null;
                    }
                    yield break;
                }
            }
            yield return null;
        }

        void SaveTranscript(string name)
        {
            try
            {
                // 吧台第二輪：逐字稿放在 barmilk 的資料夾（bar1 的那幾份在 tools-bar1，不再覆寫別人的資料夾）
                string dir = "E:/Dev/hb/tools-barmilk/results/readthrough-raw";
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, $"{name}-yaw{_yaw:0}.md"), _transcript.ToString(), new UTF8Encoding(false));
            }
            catch (Exception e)
            {
                Debug.Log("逐字稿沒有存到：" + e.Message);
            }
        }

        // ---- 驗收 1：照著指引就做得出來 ----

        [UnityTest]
        public IEnumerator Guide_PourOver_OnlyFollowingTheHighlightedStep_MakesAGoodCup()
        {
            yield return null;
            Cup served = null;
            yield return FollowGuide("pour_over", 900f, c => served = c);
            SaveTranscript("pour_over");
            Assert.IsNotNull(served, "放到出杯的位置了");
            Assert.IsNotNull(served.Result, "這一杯有結果");
            Assert.AreEqual(DrinkKind.PourOver, served.Result.Kind);
            Assert.That((int)served.Result.Grade, Is.GreaterThanOrEqualTo((int)DrinkGrade.Good), served.Result.ToString());
            Assert.IsTrue(_station.Filter.OnStack, "最後一步：濾紙丟掉了，那一疊上面是新的一張");
            Assert.IsFalse(_station.PourOver.HasUsedContents, "濾杯清空了");
            Debug.Log($"[指引・手沖・吧台 {_yaw:0} 度] {served.Result}");
        }

        [UnityTest]
        public IEnumerator Guide_Strada_TwoCupsInARow_TheSecondOneKnocksAndWipes_BothGood()
        {
            yield return null;
            Cup first = null, second = null;
            yield return FollowGuide("strada", 300f, c => first = c);
            Assert.IsNotNull(first?.Result, "第一杯有結果");
            Assert.That((int)first.Result.Grade, Is.GreaterThanOrEqualTo((int)DrinkGrade.Good), first.Result.ToString());
            Assert.AreEqual(DrinkSources.Strada, first.Source);
            // 客人把第一杯端走了（出杯的位置空出來）
            first.Empty();
            first.ReturnHomeNow();
            // 第二杯：把手裡是用過的粉餅 → 指引會帶你敲掉、用毛巾擦粉碗
            for (float t = 0f; t < _feel.guideRestartSeconds + 0.5f; t += Step) yield return null;
            int wipes = _station.Towel.Wipes;
            int knocks = _station.KnockBox.KnockCount;
            yield return FollowGuide("strada", 300f, c => second = c);
            SaveTranscript("strada");
            Assert.Greater(_station.KnockBox.KnockCount, knocks, "第二杯：敲掉了上一杯的粉餅");
            Assert.Greater(_station.Towel.Wipes, wipes, "第二杯：用毛巾擦了粉碗");
            Assert.IsNotNull(second?.Result);
            Assert.IsFalse(second.Result.Has(DrinkNotes.WetBasket), "照指引擦過了：沒有「沒擦粉碗」");
            Assert.That((int)second.Result.Grade, Is.GreaterThanOrEqualTo((int)DrinkGrade.Good), second.Result.ToString());
            Debug.Log($"[指引・Strada・吧台 {_yaw:0} 度] 第一杯 {first.Result}；第二杯 {second.Result}");
        }

        [UnityTest]
        public IEnumerator Guide_Leva_OnlyFollowingTheHighlightedStep_MakesAGoodCup()
        {
            yield return null;
            Cup served = null;
            yield return FollowGuide("leva", 300f, c => served = c);
            SaveTranscript("leva");
            Assert.IsNotNull(served?.Result, "放到出杯的位置了，而且有結果");
            Assert.AreEqual(DrinkSources.Leva, served.Source, "是拉霸那台做的");
            Assert.That((int)served.Result.Grade, Is.GreaterThanOrEqualTo((int)DrinkGrade.Good), served.Result.ToString());
            Debug.Log($"[指引・Leva・吧台 {_yaw:0} 度] {served.Result}");
        }

        // ---- 吧台第二輪 B 段，驗收 1：照著指引做得出拿鐵、卡布奇諾、熱可可、美式（「不錯」以上） ----

        IEnumerator FollowMilkRecipe(string recipeId, DrinkKind kind, Action<Cup> done)
        {
            yield return null;
            Cup served = null;
            yield return FollowGuide(recipeId, 600f, c => served = c);
            SaveTranscript(recipeId);
            Assert.IsNotNull(served, "放到出杯的位置了");
            Assert.IsNotNull(served.Result, "這一杯有結果：" + served.Built);
            Assert.AreEqual(kind, served.Result.Kind, served.Built?.ToString());
            Assert.That((int)served.Result.Grade, Is.GreaterThanOrEqualTo((int)DrinkGrade.Good), served.Built?.ToString());
            StringAssert.Contains("進度：", _transcript.ToString(), "要等的步驟卡上有進度");
            Debug.Log($"[指引・{recipeId}・吧台 {_yaw:0} 度] {served.Built}");
            done(served);
        }

        [UnityTest]
        public IEnumerator Guide_Latte_OnlyFollowingTheHighlightedStep_MakesAGoodLatte()
        {
            Cup cup = null;
            yield return FollowMilkRecipe("latte", DrinkKind.Latte, c => cup = c);
            Assert.AreEqual(CupKind.LatteCup, cup.CupType);
        }

        /// <summary>
        /// 第八批 barsfx：照著指引做一杯拿鐵，吧台的聲音照順序叫聲音服務播（測試裡靜音：看聲音服務的記帳），
        /// 這一杯從頭到尾播了什麼記成 tools-barsfx/results/latte-desktop-yaw*.tsv（給使用者看「做一杯會聽到什麼」）。
        /// </summary>
        [UnityTest]
        public IEnumerator Guide_Latte_TheBarSoundsArePlayedInOrder_AndLogged()
        {
            var bank = LocationTestUtil.LoadAsset<SoundBank>("Assets/Homebound/Content/Audio/SoundBank.asset");
            Assert.IsNotNull(bank, "專案的聲音表");
            var go = new GameObject("【自動測試】聲音服務");
            go.transform.SetParent(_root.transform, false);
            AudioService audio = go.AddComponent<AudioService>();
            audio.Init(bank, null);
            BarAudio bar = BarAudio.Attach(_station, audio);
            bar.Transcript = new List<string>();
            // 直接照指引做（不經過 FollowMilkRecipe：它會把逐字稿寫進 barmilk 的資料夾）
            yield return null;
            Cup cup = null;
            yield return FollowGuide("latte", 600f, c => cup = c);
            Assert.IsNotNull(cup?.Result, "放到出杯的位置了，而且有結果");
            Assert.AreEqual(DrinkKind.Latte, cup.Result.Kind, cup.Built?.ToString());
            Assert.That((int)cup.Result.Grade, Is.GreaterThanOrEqualTo((int)DrinkGrade.Good), cup.Built?.ToString());
            yield return null;
            string all = string.Join("\n", bar.Transcript);
            foreach ((string id, string what) in new[]
            {
                (BarAudioSpec.E80sStart, "E80S 磨豆"), (Sounds.BarPfLock, "把手鎖上"), (Sounds.BarTampPress, "填壓"), (Sounds.BarStradaValve, "Strada 的閥"),
                (BarAudioSpec.StradaPack ? Sounds.BarPackStradaFlow : Sounds.BarStradaPumpA, "Strada 出液"), (BarAudioSpec.StradaRelease, "撥回"),
                (Sounds.BarFridgeOpen, "冰箱的門"), (Sounds.BarMilkBottle, "牛奶倒進奶缸"), (BarAudioSpec.SteamStretch, "進氣"), (BarAudioSpec.SteamRoll, "捲入"),
                (BarAudioSpec.SteamOff, "關汽"), (Sounds.BarMilkPour, "牛奶倒進杯子"), (Sounds.BarReadyBell, "出杯的鈴"),
            })
                Assert.Greater(audio.RequestCount(id), 0, $"{what}：叫聲音服務播了 {id}（這一杯播的：{all}）");
            SaveSoundLog($"latte-desktop-yaw{_yaw:0}", bar.Transcript);
        }

        /// <summary>這一杯播了什麼（tab 分隔：遊戲時間、筆記本上的那一步、做什麼、id、音量、音高）存到 tools-barsfx/results（那個資料夾不在就只寫進 Console）。</summary>
        static void SaveSoundLog(string name, List<string> lines)
        {
            string text = "time\tstep\twhat\tid\tvolume\tpitch\n" + string.Join("\n", lines) + "\n";
            Debug.Log($"[吧台的聲音・{name}] {lines.Count} 筆");
            const string dir = "E:/Dev/hb/tools-barsfx/results";
            try
            {
                if (Directory.Exists(dir)) File.WriteAllText(Path.Combine(dir, name + ".tsv"), text, new UTF8Encoding(false));
            }
            catch (Exception e)
            {
                Debug.Log("聲音的紀錄沒有存到：" + e.Message);
            }
        }

        [UnityTest]
        public IEnumerator Guide_Cappuccino_OnlyFollowingTheHighlightedStep_MakesAGoodCappuccino()
        {
            Cup cup = null;
            yield return FollowMilkRecipe("cappuccino", DrinkKind.Cappuccino, c => cup = c);
            Assert.AreEqual(CupKind.CappuccinoCup, cup.CupType);
        }

        [UnityTest]
        public IEnumerator Guide_HotCocoa_OnlyFollowingTheHighlightedStep_MakesAGoodHotCocoa()
        {
            Cup cup = null;
            yield return FollowMilkRecipe("hot_cocoa", DrinkKind.HotCocoa, c => cup = c);
            Assert.IsFalse(cup.Result.Has(DrinkNotes.Lumpy), "照指引攪開了");
        }

        [UnityTest]
        public IEnumerator Guide_Americano_OnlyFollowingTheHighlightedStep_MakesAnAmericano()
        {
            Cup cup = null;
            yield return FollowMilkRecipe("americano", DrinkKind.Americano, c => cup = c);
            Assert.AreEqual(CupKind.Mug, cup.CupType);
        }

        // ---- 吧台第二輪：指引的五個小修 ----

        [UnityTest]
        public IEnumerator Guide_StepsThatWereAlreadyDone_AreMarked_AndTheTampIsTwoSteps()
        {
            yield return null;
            Guide.Choose("pour_over");
            yield return null;
            yield return null;
            BarRecipe pour = Guide.Recipe;
            // 第一次打開：還沒有一步是「已經好了」；做完前兩步（折、放濾紙）、倒豆子之後，接粉杯本來就夾著 → 標「（已經好了）」
            // （一個動作一幀，和真的玩家一樣：同一幀做好幾件事的話，分不出哪一步是「本來就好了」）
            Submit(Intent.Grab(Hand, _station.Filter), "拿一張濾紙");
            yield return null;
            _station.Filter.DriveByPointer(new PointerDrive { Use = true, UseDown = true, DeltaTime = Step });
            yield return null;
            Submit(Intent.Offer(Hand, _station.PourOver.FilterSpot), "放進濾杯");
            yield return null;
            Submit(Intent.Grab(Hand, _station.BeanCup), "拿豆杯");
            yield return null;
            Submit(Intent.Use(Hand, _station.Ek43.Hopper), "倒進豆倉");
            yield return null;
            Submit(Intent.Release(Hand), "放開");
            yield return null;
            yield return null;
            Assert.IsFalse(Guide.Run.Already[pour.IndexOf("fold_filter")], "濾紙是你折的");
            Assert.IsFalse(Guide.Run.Already[pour.IndexOf("place_filter")], "濾紙是你放的");
            int clamp = pour.IndexOf("clamp_catch_cup");
            Assert.IsTrue(Guide.Run.Done[clamp]);
            Assert.IsTrue(Guide.Run.Already[clamp], "接粉杯本來就夾著：一輪到它就好了");
            Assert.IsFalse(Guide.Run.Already[pour.IndexOf("load_beans")], "豆子是你倒的：不是「已經好了」");
            BarGuideView view = BarGuideView.Of(Guide, vr: false);
            StringAssert.Contains(BarGuideView.AlreadyMark, view.LabelOf(clamp), "卡上寫「（已經好了）」");
            StringAssert.Contains(BarGuideView.AlreadyMark, Guide.Stand.LeftText.Replace("\n", string.Empty), "VR 的筆記本也寫");
            // 填壓拆成兩步：放到填壓墊、壓
            BarRecipe strada = Guide.Data.Find("strada");
            Assert.AreEqual(strada.IndexOf("put_on_mat") + 1, strada.IndexOf("tamp"), "先放到填壓墊，下一步才壓");
            Assert.IsFalse(strada.steps[strada.IndexOf("tamp")].text.Contains("填壓墊上"), "「壓」那一步不再包含「放到填壓墊」");
        }

        [UnityTest]
        public IEnumerator Guide_WaitingSteps_ShowHowLongToGo()
        {
            yield return null;
            Guide.Choose("strada");
            yield return null;
            // 做到萃取中：卡上「杯子 x／36 公克・碼表 y 秒」
            EspressoGroup group = _station.Groups[0];
            Portafilter p = _station.Portafilters[0];
            Submit(Intent.Grab(Hand, p), "卸下把手");
            Submit(Intent.Offer(Hand, _station.Grinder.Fork), "放上磨豆機");
            yield return null;
            yield return null;
            StringAssert.Contains("磨豆機", BarGuideView.Of(Guide, false).Progress, "磨的時候：卡上看得到磨到幾公克");
            for (int i = 0; i < 300 && _station.Grinder.Grinding; i++) yield return null;
            Submit(Intent.Grab(Hand, p), "拿回來");
            Submit(Intent.Offer(Hand, _station.TampMat), "放到填壓墊");
            Submit(Intent.Grab(Hand, _station.Tamper), "拿填壓器");
            for (int i = 0; i < 45; i++)
            {
                _station.Tamper.DriveByPointer(new PointerDrive { Use = true, UseDown = i == 0, Aimed = p, DeltaTime = Step });
                yield return null;
            }
            _station.Tamper.DriveByPointer(new PointerDrive { UseUp = true, Aimed = p, DeltaTime = Step });
            Submit(Intent.Release(Hand), "放回填壓器");
            Submit(Intent.Grab(Hand, p), "拿把手");
            Submit(Intent.Offer(Hand, group.Seat), "裝回去");
            for (int i = 0; i < 20; i++) yield return null;
            Cup cup = _station.Cups[0];
            Submit(Intent.Grab(Hand, cup), "拿杯子");
            Submit(Intent.Offer(Hand, group.Tray), "放到沖煮頭下面");
            HingeControl paddle = group.transform.parent.Find(group.GroupName + " 的撥桿").GetComponent<HingeControl>();
            Submit(Intent.Grab(Hand, paddle), "握住撥桿");
            paddle.DriveByPointer(new PointerDrive { Use = true, Delta = new Vector2(-200f, 0f), DeltaTime = Step });
            for (int i = 0; i < 600 && cup.LiquidG < 10f; i++) yield return null;
            Assert.AreEqual("stop_shot", Guide.CurrentStep.id);
            BarGuideView view = BarGuideView.Of(Guide, false);
            StringAssert.Contains("／36 公克", view.Progress, "萃取中：卡上看得到幾公克");
            Assert.That(view.ProgressFraction, Is.InRange(0.2f, 0.9f));
            StringAssert.Contains("進度：", Guide.Stand.RightText.Replace("\n", string.Empty), "VR 的筆記本也有進度");
            paddle.DriveByPointer(new PointerDrive { Use = true, Delta = new Vector2(200f, 0f), DeltaTime = Step });
            Submit(Intent.Release(Hand), "放開撥桿");
        }

        [UnityTest]
        public IEnumerator Guide_ANewOrderInTheMiddleOfACup_DoesNotSwitchTheCardUntilItIsDone()
        {
            yield return null;
            string order = DrinkSources.Strada;
            Guide.OrderProvider = () => order;
            yield return null;
            Assert.AreEqual("strada", Guide.Recipe.id);
            // 開始做（磨了粉：這一杯做到一半）
            Portafilter p = _station.Portafilters[0];
            Submit(Intent.Grab(Hand, p), "卸下把手");
            Submit(Intent.Offer(Hand, _station.Grinder.Fork), "放上磨豆機");
            for (int i = 0; i < 300 && (_station.Grinder.Grinding || p.DoseG < 1f); i++) yield return null;
            Assert.IsTrue(BarGuideConditions.CupUnderway(Guide.Run), "磨了粉：做到一半");
            // 新的點單（手沖）來了：卡不換，寫下一張是什麼
            order = DrinkTasting.WantPourOver;
            yield return null;
            yield return null;
            Assert.AreEqual("strada", Guide.Recipe.id, "做到一半：先做完這一杯");
            StringAssert.Contains("先做完這一杯", Guide.Reason);
            StringAssert.Contains("手沖", Guide.Reason, "寫下一張點單是什麼");
            // 你自己換也可以
            Guide.Choose("pour_over");
            yield return null;
            Assert.AreEqual("pour_over", Guide.Recipe.id, "你自己選的：照你的");
            Assert.IsNotNull(Guide.RunOf("strada"), "做到一半的那一杯還記著");
        }

        // ---- 驗收 2：步驟是資料：對調兩步，畫面上的順序跟著變 ----

        [UnityTest]
        public IEnumerator Guide_SwapTwoStepsInTheData_TheCardShowsTheNewOrder()
        {
            yield return null;
            string json = Resources.Load<TextAsset>(BarGuideData.ResourcePath).text;
            string[] lines = json.Split('\n');
            int fold = Array.FindIndex(lines, l => l.Contains("\"id\": \"fold_filter\""));
            int place = Array.FindIndex(lines, l => l.Contains("\"id\": \"place_filter\""));
            (lines[fold], lines[place]) = (lines[place], lines[fold]);
            BarGuideData swapped = BarGuideData.Parse(string.Join("\n", lines), out string error);
            Assert.IsNotNull(swapped, error);
            Guide.UseData(swapped);
            Guide.Choose("pour_over");
            yield return null;
            BarGuideView view = BarGuideView.Of(Guide, vr: false);
            StringAssert.StartsWith("把折好的濾紙撐開", view.Steps[0].text, "畫面上的第一步換成了「放濾紙」");
            StringAssert.StartsWith("從那一疊濾紙拿一張", view.Steps[1].text);
            StringAssert.Contains("放進濾杯", view.CurrentText, "現在這一步跟著變");
            StringAssert.Contains("放進濾杯", _station.Guide.Stand.RightText, "VR 的筆記本也一樣");
        }

        // ---- 指引不擋人：不照順序做照樣做得到；真的做不到的說為什麼 ----

        [UnityTest]
        public IEnumerator Guide_IsNotALock_OutOfOrderWorks_AndItSaysWhyWhenSomethingCantBeDone()
        {
            yield return null;
            Guide.Choose("pour_over");
            yield return null;
            Assert.AreEqual("fold_filter", Guide.CurrentStep.id);
            // 先磨豆（指引還在「折濾紙」）：照樣磨得了
            Submit(Intent.Grab(Hand, _station.BeanCup), "拿豆杯");
            Submit(Intent.Use(Hand, _station.Ek43.Hopper), "倒進豆倉");
            Submit(Intent.Release(Hand), "放開");
            Submit(Intent.Press(Hand, _station.Ek43.Switch), "開磨豆機");
            for (int i = 0; i < 300 && _station.Ek43.On; i++) yield return null;
            Assert.IsTrue(_station.CatchCup.HasGrounds, "沒照順序也磨好了");
            // 沒放濾紙就倒粉：做不到，說原因（準心對著濾杯時的提示、指引卡上都看得到）
            Submit(Intent.Grab(Hand, _station.CatchCup), "拿接粉杯");
            string prompt = DesktopIntentMapper.PromptFor(_station.PourOver.FilterSpot, _router);
            StringAssert.Contains("還沒有濾紙", prompt, "準心對著空的濾杯：說為什麼不行");
            Assert.IsFalse(_router.Submit(Intent.Offer(Hand, _station.PourOver.FilterSpot)).Accepted);
            Submit(Intent.Release(Hand), "放開接粉杯");
            yield return null;
            // 指引：豆子已經磨好了，跳回「折濾紙」；放好濾紙之後，「倒豆子、夾接粉杯、磨」都算做過了，「轉刻度」沒做就過了
            Assert.AreEqual("fold_filter", Guide.CurrentStep.id);
            BarTestSteps.FoldAndPlaceFilter(_router, _station, Hand);
            yield return null;
            yield return null;
            Assert.AreEqual("dose_dripper", Guide.CurrentStep.id, "做過的都打勾了，停在「把粉倒進濾杯」");
            BarRecipe recipe = Guide.Recipe;
            Assert.IsTrue(Guide.Run.Done[recipe.IndexOf("load_beans")]);
            Assert.IsTrue(Guide.Run.Skipped[recipe.IndexOf("set_grind")], "刻度沒轉就磨了：這一步標「沒做」");
            Assert.AreEqual(BarStepState.Skipped, BarGuideView.Of(Guide, false).Steps[recipe.IndexOf("set_grind")].state, "卡上標「沒做」");
            // 濾紙沒折就放：說原因
            BarTestSteps.DiscardFilter(_router, _station, Hand);
            Submit(Intent.Grab(Hand, _station.Filter), "拿一張濾紙");
            IntentResult unfolded = _router.Submit(Intent.Offer(Hand, _station.PourOver.FilterSpot));
            Assert.IsFalse(unfolded.Accepted, "沒折的濾紙放不進去");
            StringAssert.Contains("折", unfolded.Reason);
        }

        // ---- 現在做哪一種：點單 > 手上的東西；你也可以直接選 ----

        [UnityTest]
        public IEnumerator Guide_PicksTheRecipe_FromTheOrder_FromWhatYouPickUp_OrYouChoose()
        {
            yield return null;
            Assert.AreEqual("pour_over", Guide.Recipe.id, "還沒開始：先顯示手沖");
            // 拿起 Leva 上的把手：照手上的東西 → Leva
            Submit(Intent.Grab(Hand, _station.Portafilters[1]), "拿 Leva 的把手");
            yield return null;
            Assert.AreEqual("leva", Guide.Recipe.id);
            StringAssert.Contains("手上", Guide.Reason);
            Submit(Intent.Offer(Hand, _station.Groups[2].Seat), "裝回去");
            // 有點單：照點單
            string order = DrinkTasting.WantPourOver;
            Guide.OrderProvider = () => order;
            yield return null;
            Assert.AreEqual("pour_over", Guide.Recipe.id);
            Assert.AreEqual("照點單", Guide.Reason);
            order = DrinkSources.Strada;
            yield return null;
            Assert.AreEqual("strada", Guide.Recipe.id, "指定 Strada 的點單");
            // 你自己選（Shift+N、戳筆記本的頁角）：比點單優先，直到下一張點單來
            Guide.CycleRecipe();
            yield return null;
            Assert.AreEqual("leva", Guide.Recipe.id);
            Assert.AreEqual("你選的", Guide.Reason);
            Guide.Stand.FlipButtons[0].OnPressed();
            yield return null;
            Assert.AreEqual("pour_over", Guide.Recipe.id, "戳頁角：換下一種");
            order = DrinkTasting.WantEspresso;
            yield return null;
            Assert.AreEqual("strada", Guide.Recipe.id, "新的點單來了：又照點單（一杯義式，哪一台都可以）");
            // 換來換去不會重來
            Guide.OrderProvider = null;
            Guide.Choose("pour_over");
            yield return null;
            Assert.IsNotNull(Guide.RunOf("leva"), "每一種各自記著");
        }

        // ---- 畫面：收起、打開；小箭頭 ----

        [UnityTest]
        public IEnumerator Guide_ToggleHidesTheArrowAndTheNotebookText_ArrowPointsAtTheTarget()
        {
            yield return null;
            Guide.Choose("pour_over");
            yield return null;
            yield return null;
            Assert.IsTrue(Guide.Marker.Showing, "小箭頭標著這一步的東西");
            Assert.AreSame(_station.Filter, Guide.Marker.Target, "第一步：那一疊濾紙");
            Vector3 top = BarGuideMarker.TopOf(_station.Filter);
            Assert.Greater(Guide.Marker.transform.position.y, top.y + 0.05f, "箭頭在它的上方");
            Assert.IsTrue(Guide.Stand.IsOpen);
            StringAssert.Contains("從那一疊濾紙拿一張", Guide.Stand.RightText.Replace("\n", string.Empty));
            Guide.Toggle();
            yield return null;
            Assert.IsFalse(Guide.Visible);
            Assert.IsFalse(Guide.Marker.Showing, "收起來：箭頭也不見");
            Assert.IsFalse(Guide.Stand.IsOpen, "筆記本上的字也收起來");
            Guide.Stand.CloseButtons[1].OnPressed();
            yield return null;
            Assert.IsTrue(Guide.Visible, "戳書背：打開");
            Assert.AreEqual("N", BarGuideCard.ToggleKeyName, "收起、打開的按鍵是 N");
        }
    }
}
