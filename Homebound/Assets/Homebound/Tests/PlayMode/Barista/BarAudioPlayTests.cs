using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
    /// 第八批 barsfx：吧台的聲音接進遊戲（桌面，單獨搭的吧台＋測試自己的聲音服務、用專案真的聲音表）。
    /// 聲音在測試裡是靜音的：測的是「有沒有叫聲音服務播、循環的音量和音高的數字對不對」（照 AudioCommutePlayTests 的做法）。
    /// 每一個動作都走和玩家一樣的路（意圖、握著的東西收到滑鼠的狀態）；合成的（a）和音效包（m）兩個版本都測。時間用固定的步進（每一幀 1/30 秒）。
    /// </summary>
    public class BarAudioPlayTests
    {
        const HandSide Hand = HandSide.Right;
        const float Step = 1f / 30f;
        const string BankPath = "Assets/Homebound/Content/Audio/SoundBank.asset";

        GameObject _root;
        InteractionRouter _router;
        BarStation _station;
        CoffeeSettings _coffee;
        BaristaFeel _feel;
        AudioService _audio;
        BarAudio _bar;
        bool _talking;
        long _mark;
        bool _savedPack;
        string _savedEk43, _savedE80, _savedStrada, _savedLeva, _savedSteam, _savedPour, _savedRoll;

        [SetUp]
        public void SetUp()
        {
            _savedPack = BarAudioSpec.UseGeneratedPack;
            _savedEk43 = BarAudioSpec.Ek43Take;
            _savedE80 = BarAudioSpec.E80sTake;
            _savedStrada = BarAudioSpec.StradaTake;
            _savedLeva = BarAudioSpec.LevaTake;
            _savedSteam = BarAudioSpec.SteamTake;
            _savedPour = BarAudioSpec.PourTake;
            _savedRoll = BarAudioSpec.RollPitchTake;
            Time.captureDeltaTime = Step;
            _root = new GameObject("【自動測試】吧台的聲音");
            _router = new InteractionRouter();
            _coffee = new CoffeeSettings();
            _feel = new BaristaFeel();
            var cam = new GameObject("【自動測試】鏡頭");
            cam.transform.SetParent(_root.transform, false);
            cam.transform.localPosition = new Vector3(1.2f, 0.6f, -0.5f);
            cam.AddComponent<PlayerHands>().Init(_router);
            _station = BarBench.Build(_root.transform, Vector3.zero, Quaternion.identity, _router, _coffee, _feel);
            var bank = LocationTestUtil.LoadAsset<SoundBank>(BankPath);
            Assert.IsNotNull(bank, "專案的聲音表");
            var go = new GameObject("【自動測試】聲音服務");
            go.transform.SetParent(_root.transform, false);
            _audio = go.AddComponent<AudioService>();
            _audio.Init(bank, null);
            _bar = BarAudio.Attach(_station, _audio);
            _talking = false;
            _bar.DialogueActive = () => _talking;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            BarAudioSpec.UseGeneratedPack = _savedPack;
            BarAudioSpec.Ek43Take = _savedEk43;
            BarAudioSpec.E80sTake = _savedE80;
            BarAudioSpec.StradaTake = _savedStrada;
            BarAudioSpec.LevaTake = _savedLeva;
            BarAudioSpec.SteamTake = _savedSteam;
            BarAudioSpec.PourTake = _savedPour;
            BarAudioSpec.RollPitchTake = _savedRoll;
            if (_root != null) UnityEngine.Object.Destroy(_root);
        }

        // ---- 小幫手 ----

        void Submit(Intent intent, string what)
        {
            IntentResult result = _router.Submit(intent);
            Assert.IsTrue(result.Accepted, $"{what}：{result}");
        }

        static IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Step) yield return null;
        }

        static IEnumerator WaitUntil(Func<bool> condition, float seconds, string what)
        {
            for (float t = 0f; t < seconds && !condition(); t += Step) yield return null;
            Assert.IsTrue(condition(), what);
        }

        /// <summary>等到條件成立，最多等真的時間 seconds 秒（聲音服務的單次、淡出、說話時的壓低用真的時間；遊戲時間在測試裡一幀 1/30 秒，走得比真的時間快）。</summary>
        static IEnumerator RealtimeUntil(Func<bool> condition, float seconds, string what)
        {
            float limit = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < limit) yield return null;
            Assert.IsTrue(condition(), what);
        }

        void Mark() => _mark = _audio.LastSequence;

        List<SoundRequest> Since()
        {
            var list = new List<SoundRequest>();
            _audio.GetRequestsSince(_mark, list);
            return list;
        }

        int Count(string id) => Since().Count(r => r.Id == id && r.Kind != SoundRequestKind.StopLoop);

        static string K(string layer, string instance) => BarAudio.Key(layer, instance);

        void AssertLoop(string key, string id, float volume, float pitch, string what, float tolerance = 0.02f)
        {
            Assert.IsTrue(_audio.IsLoopPlaying(key), $"{what}：{key} 在響");
            Assert.AreEqual(id, _audio.LoopSoundId(key), $"{what}：用的是 {id}");
            Assert.AreEqual(volume, _audio.LoopVolume(key), tolerance, $"{what}：音量");
            Assert.AreEqual(pitch, _audio.LoopPitch(key), tolerance, $"{what}：音高");
        }

        HingeControl Paddle(EspressoGroup group) => group.transform.parent.Find(group.GroupName + " 的撥桿").GetComponent<HingeControl>();

        LevaLever Lever(EspressoGroup group) => group.transform.parent.Find(group.GroupName + " 的拉霸").GetComponent<LevaLever>();

        /// <summary>現在所有吧台的循環（key 是 bar. 開頭的）裡在響的。</summary>
        List<LoopStatus> BarLoops()
        {
            var all = new List<LoopStatus>();
            _audio.GetActiveLoops(all);
            return all.Where(l => !l.Stopping && l.Key.StartsWith("bar.", StringComparison.Ordinal)).ToList();
        }

        // ---- EK43 ----

        IEnumerator Ek43Cycle(bool pack)
        {
            BarAudioSpec.Ek43Take = pack ? "m" : "a";
            // 遊戲裡豆倉空的時候空轉 0.6 秒就自己關：這個測試要先聽空轉，空轉的秒數調長（手感的數字，不是後門）
            _feel.ek43IdleOffSeconds = 4f;
            yield return null;
            Ek43Grinder ek = _station.Ek43;
            string idle = K(BarAudio.Ek43IdleLayer, BarAudio.Ek43Key), grind = K(BarAudio.Ek43GrindLayer, BarAudio.Ek43Key);
            string idleId = pack ? Sounds.BarPackEk43Idle : Sounds.BarEk43IdleA, grindId = pack ? Sounds.BarPackEk43Grind : Sounds.BarEk43GrindA;
            Mark();
            ek.Toggle();
            yield return null;
            Assert.AreEqual(1, Count(Sounds.BarEk43Switch), "開關的「喀」");
            Assert.AreEqual(1, Count(Sounds.BarEk43StartA), "開機（合成的：音效包沒有開機的聲音）");
            yield return Wait(1f);
            Assert.IsFalse(_audio.IsLoopPlaying(idle), "開機的檔（1.8 秒）還在放：空轉的循環還沒接上");
            yield return Wait(1f);
            AssertLoop(idle, idleId, 1f, 1f, "開了：空轉");
            Assert.IsFalse(_audio.IsLoopPlaying(grind), "還沒有豆子：沒有研磨");
            // 豆子倒進去：研磨進來
            ek.AddBeans(15f);
            yield return Wait(0.5f);
            AssertLoop(grind, grindId, 1f, 1f, "磨豆");
            if (pack)
            {
                // 音效包：研磨疊在空轉上面（兩條分軌原增益相加），空轉的嗡不跟著負載變音高
                AssertLoop(idle, idleId, 1f, 1f, "磨豆時空轉照樣在（音效包）");
            }
            else
            {
                Assert.IsTrue(_audio.IsLoopPlaying(idle), "空轉的循環還在（音量 0）");
                Assert.AreEqual(0.95f, _audio.LoopPitch(idle), 0.005f, "空轉的音高掉到 0.95（被豆子拖慢）");
                Assert.AreEqual(0f, _audio.LoopVolume(idle), 0.02f, "空轉交叉淡出");
            }
            Mark();
            yield return WaitUntil(() => !ek.Grinding, 6f, "磨完");
            yield return Wait(0.45f);
            Assert.AreEqual(1, Count(Sounds.BarEk43LastA), "最後幾顆");
            Assert.IsFalse(_audio.IsLoopPlaying(grind), "磨完：研磨的循環停了");
            AssertLoop(idle, idleId, 1f, 1f, "磨完：回到空轉");
            yield return WaitUntil(() => !ek.On, 6f, "空轉一下自己關");
            yield return null;
            Assert.IsFalse(_audio.IsLoopPlaying(idle), "關了：空轉停了");
            Assert.IsFalse(_audio.IsLoopPlaying(grind));
            Assert.AreEqual(1, Count(Sounds.BarEk43StopA), "關機（刀盤慢慢停的那一段）");
            Assert.AreEqual(0, BarLoops().Count, "沒有殘留的循環");
        }

        [UnityTest]
        public IEnumerator Ek43_Synthesized_IdleThenBeansSlowTheMotorTo095_BackToIdle_OffStopsEverything()
        {
            yield return Ek43Cycle(false);
        }

        [UnityTest]
        public IEnumerator Ek43_BeansFirstThenSwitchOn_GrindsRightAwayOverTheSpinUp_IdlesBriefly_Stops_AndAnEarlyOffCutsTheSpinUp()
        {
            BarAudioSpec.Ek43Take = "m";
            yield return null;
            Ek43Grinder ek = _station.Ek43;
            string idle = K(BarAudio.Ek43IdleLayer, BarAudio.Ek43Key), grind = K(BarAudio.Ek43GrindLayer, BarAudio.Ek43Key);
            // 照指引：先倒豆子、再按開關——開機的那一段和研磨一起（豆子一開始就在磨）
            ek.AddBeans(12f);
            Mark();
            ek.Toggle();
            yield return Wait(0.4f);
            Assert.AreEqual(1, Count(Sounds.BarEk43StartA), "開機");
            AssertLoop(grind, Sounds.BarPackEk43Grind, 1f, 1f, "一開始就在磨");
            yield return WaitUntil(() => !ek.Grinding, 4f, "磨完");
            yield return Wait(0.3f);
            Assert.IsTrue(_audio.IsLoopPlaying(idle), "磨完：空轉（開機的檔已經放完）");
            Assert.IsFalse(_audio.IsLoopPlaying(grind), "研磨停了");
            yield return WaitUntil(() => !ek.On, 2f, "空轉 0.6 秒自己關");
            yield return null;
            Assert.AreEqual(0, BarLoops().Count, "關了：沒有殘留的循環");
            Assert.AreEqual(1, Count(Sounds.BarEk43StopA), "關機");
            // 豆倉空的時候按開關：0.6 秒自己關——開機的檔（1.8 秒）切掉，不和停下來的那一段疊在一起。
            // 聲音服務的單次、淡出用真的時間（測試的遊戲時間一幀 1/30 秒，比真的時間快很多）：先等第一次開機的檔真的放完
            yield return RealtimeUntil(() => _audio.CountVoices(Sounds.BarEk43StartA) == 0, 3f, "第一次開機的檔放完了");
            Mark();
            ek.Toggle();
            yield return WaitUntil(() => !ek.On, 2f, "空轉 0.6 秒自己關");
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.AreEqual(1, Count(Sounds.BarEk43StartA), "開機");
            Assert.AreEqual(0, _audio.CountVoices(Sounds.BarEk43StartA), "還沒轉到全速就關了：開機的檔被切掉");
            Assert.AreEqual(1, Count(Sounds.BarEk43StopA), "關機");
            Assert.IsFalse(_audio.IsLoopPlaying(idle), "空轉的循環沒有開始");
        }

        [UnityTest]
        public IEnumerator Ek43_Pack_IdleStaysUnderTheGrind_BackToIdle_OffStopsEverything()
        {
            yield return Ek43Cycle(true);
            Assert.Less(BarAudioSpec.Ek43SynthTrim, 0.5f, "合成的開機、關機對到音效包的空轉（小約 11 dB）");
        }

        // ---- 手沖：注水 ----

        [UnityTest]
        public IEnumerator PourOver_ThreeFlowLoopsCrossfadeAt2_5_9_StopsWithTheWater()
        {
            yield return null;
            Kettle kettle = _station.Kettle;
            Submit(Intent.Grab(Hand, kettle), "拿細口壺");
            Vector3 dripper = _station.PourOver.DripperCentre;
            string low = K(BarAudio.PourLowLayer, BarAudio.KettleKey), mid = K(BarAudio.PourMidLayer, BarAudio.KettleKey), high = K(BarAudio.PourHighLayer, BarAudio.KettleKey);
            IEnumerator Pour(float scroll, float seconds)
            {
                kettle.DriveByPointer(new PointerDrive { Use = true, Scroll = scroll, HasAimPoint = true, AimPoint = dripper, DeltaTime = Step });
                for (float t = 0f; t < seconds; t += Step)
                {
                    kettle.DriveByPointer(new PointerDrive { Use = true, HasAimPoint = true, AimPoint = dripper, DeltaTime = Step });
                    yield return null;
                }
            }
            Mark();
            yield return Pour(0f, 0.5f);
            Assert.AreEqual(5f, kettle.FlowGPerSecond, 1e-3f, "桌面一開始 5 g/s");
            Assert.AreEqual(1, Count(Sounds.BarPourStart), "水柱落下的那一下");
            AssertLoop(mid, BarAudioSpec.PourMid, 1f, 1f, "5 g/s：中的那一個");
            Assert.AreEqual(0f, _audio.LoopVolume(low), 0.01f, "5 g/s：小的沒有");
            Assert.AreEqual(0f, _audio.LoopVolume(high), 0.01f, "5 g/s：大的沒有");
            yield return Pour(-3f, 0.5f);
            Assert.AreEqual(2f, kettle.FlowGPerSecond, 1e-3f);
            AssertLoop(low, BarAudioSpec.PourLow, 1f, 1f, "2 g/s：小的那一個");
            Assert.AreEqual(0f, _audio.LoopVolume(mid), 0.01f, "2 g/s：中的淡掉");
            yield return Pour(1.5f, 0.3f);
            Assert.AreEqual(3.5f, kettle.FlowGPerSecond, 1e-3f);
            Assert.AreEqual(Mathf.Cos(Mathf.PI / 4f), _audio.LoopVolume(low), 0.02f, "3.5 g/s：小、中等功率各一半");
            Assert.AreEqual(Mathf.Sin(Mathf.PI / 4f), _audio.LoopVolume(mid), 0.02f);
            yield return Pour(5.5f, 0.5f);
            Assert.AreEqual(9f, kettle.FlowGPerSecond, 1e-3f);
            AssertLoop(high, BarAudioSpec.PourHigh, 1f, 1f, "9 g/s：大的那一個");
            Assert.AreEqual(0f, _audio.LoopVolume(mid), 0.01f, "9 g/s：中的淡掉");
            Assert.Greater(_audio.LoopMuffle(high), 8000f, "桌面的落差 14 公分：亮");
            // 停水
            kettle.DriveByPointer(new PointerDrive { HasAimPoint = true, AimPoint = dripper, DeltaTime = Step });
            yield return null;
            yield return null;
            Assert.AreEqual(1, Count(Sounds.BarPourStop), "收水");
            Assert.IsFalse(_audio.IsLoopPlaying(low) || _audio.IsLoopPlaying(mid) || _audio.IsLoopPlaying(high), "停水：三個都停");
        }

        // ---- Strada ----

        [UnityTest]
        public IEnumerator Strada_Synthesized_PumpPitchAndVolumeFollowThePressure_3Vs9Bar_StopsWhenThePaddleReturns()
        {
            BarAudioSpec.StradaTake = "a";
            yield return null;
            EspressoGroup group = _station.Groups[1];
            Assert.IsNull(group.Loaded, "Strada 的第二個沖煮頭平常是空的：撥了只是出水");
            HingeControl paddle = Paddle(group);
            string pump = K(BarAudio.PumpLayer, group.GroupName);
            Mark();
            Submit(Intent.Grab(Hand, paddle), "握住撥桿");
            paddle.DriveByPointer(new PointerDrive { Use = true, Delta = new Vector2(-8f, 0f), DeltaTime = Step });
            yield return Wait(0.5f);
            Assert.AreEqual(_feel.paddlePreinfusionBar, group.PressureBar, 0.01f, "撥到預浸：3 bar");
            Assert.AreEqual(1, Count(Sounds.BarStradaValve), "閥");
            float p3 = BarAudioSpec.PumpPitch(3f);
            AssertLoop(pump, Sounds.BarStradaPumpA, Mathf.Pow(p3, 1.5f), p3, "3 bar：低、小");
            paddle.DriveByPointer(new PointerDrive { Use = true, Delta = new Vector2(-40f, 0f), DeltaTime = Step });
            yield return Wait(0.3f);
            Assert.AreEqual(_coffee.fullPressureBar, group.PressureBar, 0.01f, "撥到底：9 bar");
            AssertLoop(pump, Sounds.BarStradaPumpA, 1f, 1f, "9 bar：全速");
            paddle.DriveByPointer(new PointerDrive { Use = true, Delta = new Vector2(100f, 0f), DeltaTime = Step });
            Submit(Intent.Release(Hand), "放開撥桿");
            yield return null;
            yield return null;
            Assert.AreEqual(1, Count(Sounds.BarStradaRelease), "撥回：洩壓");
            Assert.IsFalse(_audio.IsLoopPlaying(pump), "撥回：幫浦停了");
        }

        [UnityTest]
        public IEnumerator Strada_SynthesizedB_VanePump_PreinfusionIsWaterOnly_Above4BarItStarts_ReturnStopsIt()
        {
            BarAudioSpec.StradaTake = "b";
            yield return null;
            EspressoGroup group = _station.Groups[1];
            HingeControl paddle = Paddle(group);
            string pump = K(BarAudio.PumpLayer, group.GroupName), line = K(BarAudio.PumpLineLayer, group.GroupName);
            Mark();
            paddle.SetAngle(20f);
            yield return Wait(0.5f);
            Assert.AreEqual(3f, group.PressureBar, 0.01f, "預浸 3 bar");
            AssertLoop(line, Sounds.BarStradaLine, 1f, 1f, "預浸：只有水流過的聲音");
            Assert.IsFalse(_audio.IsLoopPlaying(pump), "4 bar 以下：葉片泵還沒起動");
            Assert.AreEqual(0, Count(Sounds.BarStradaPumpStartB));
            paddle.SetAngle(_feel.paddleMaxDegrees);
            yield return Wait(1f);
            Assert.AreEqual(9f, group.PressureBar, 0.01f);
            Assert.AreEqual(1, Count(Sounds.BarStradaPumpStartB), "4 bar 以上：起動的那一聲");
            AssertLoop(pump, Sounds.BarStradaPumpB, 1f, 1f, "接上幫浦的循環");
            Assert.IsFalse(_audio.IsLoopPlaying(line), "幫浦在跑：水聲的循環停了");
            paddle.SetAngle(0f);
            yield return null;
            yield return null;
            Assert.AreEqual(1, Count(Sounds.BarStradaPumpStopB), "撥回：幫浦停下來的那一聲");
            Assert.AreEqual(1, Count(Sounds.BarStradaRelease), "撥回：洩壓");
            Assert.AreEqual(0, BarLoops().Count, "沒有殘留的循環");
        }

        [UnityTest]
        public IEnumerator Strada_Pack_TwoGroupsAtOnce_EachItsOwnFlowLoop_NoSynthPumpOrCupStream_ReleaseFromManual()
        {
            BarAudioSpec.StradaTake = "m";
            yield return null;
            EspressoGroup g1 = _station.Groups[0], g2 = _station.Groups[1];
            HingeControl p1 = Paddle(g1), p2 = Paddle(g2);
            string f1 = K(BarAudio.FlowLayer, g1.GroupName), f2 = K(BarAudio.FlowLayer, g2.GroupName);
            Mark();
            p1.SetAngle(_feel.paddleMaxDegrees);
            p2.SetAngle(20f);
            yield return Wait(0.5f);
            Assert.AreEqual(9f, g1.PressureBar, 0.01f);
            Assert.AreEqual(3f, g2.PressureBar, 0.01f);
            AssertLoop(f1, Sounds.BarPackStradaFlow, 1f, 1f, "沖煮頭 1：全壓");
            AssertLoop(f2, Sounds.BarPackStradaFlow, BarAudioSpec.PackFlowVolume(3f), BarAudioSpec.PackFlowPitch(3f), "沖煮頭 2：預浸（小一點、低一點）");
            Assert.AreEqual(2, Count(Sounds.BarStradaValve), "兩個閥");
            Assert.AreEqual(0, Count(Sounds.BarStradaPumpA) + Count(Sounds.BarStradaPumpB) + Count(Sounds.BarEspressoStream), "音效包已經有幫浦和細流：不疊合成的");
            // 中途撥回其中一個：只有它停，另一個照樣
            p2.SetAngle(0f);
            yield return null;
            yield return null;
            Assert.AreEqual(1, Count(Sounds.BarPackStradaRelease), "撥回：Manual 的收尾");
            Assert.AreEqual(0, Count(Sounds.BarStradaRelease), "不疊合成的洩壓");
            Assert.IsFalse(_audio.IsLoopPlaying(f2), "撥回的那一個停了");
            Assert.IsTrue(_audio.IsLoopPlaying(f1), "另一個照樣在出液");
            p1.SetAngle(0f);
            yield return null;
            yield return null;
            Assert.AreEqual(2, Count(Sounds.BarPackStradaRelease));
            Assert.AreEqual(0, BarLoops().Count, "兩個都撥回：沒有殘留的循環");
        }

        // ---- E80S ----

        [UnityTest]
        public IEnumerator E80s_Pack_StartThenLoopFollowsGrinding_StopAtTheDose_AndWhenThePortafilterIsTakenEarly()
        {
            BarAudioSpec.E80sTake = "m";
            yield return null;
            string loop = K(BarAudio.E80sGrindLayer, BarAudio.E80sKey);
            Portafilter p = _station.Portafilters[0];
            Mark();
            Submit(Intent.Grab(Hand, p), "卸下把手");
            Submit(Intent.Offer(Hand, _station.Grinder.Fork), "放上磨豆機");
            yield return null;
            Assert.AreEqual(1, Count(Sounds.BarPackE80sStart), "起聲（定量檔的開頭）");
            yield return Wait(0.7f);
            AssertLoop(loop, Sounds.BarPackE80sGrind, 1f, 1f, "研磨的循環");
            yield return WaitUntil(() => !_station.Grinder.Grinding, 6f, "磨到設定的克數");
            yield return null;
            Assert.AreEqual(1, Count(Sounds.BarPackE80sStop), "停（定量檔的結尾）");
            Assert.IsFalse(_audio.IsLoopPlaying(loop), "停了：循環停");
            // 磨好的把手拿走（放開：回到原位），把手架空出來
            Submit(Intent.Grab(Hand, p), "拿走磨好的把手");
            Submit(Intent.Release(Hand), "放開");
            yield return Wait(0.5f);
            // 第二支把手：磨一秒就拿走（份量不夠）
            Portafilter q = _station.Portafilters[1];
            Submit(Intent.Grab(Hand, q), "拿第二支把手");
            Submit(Intent.Offer(Hand, _station.Grinder.Fork), "放上磨豆機");
            yield return Wait(1f);
            Assert.IsTrue(_audio.IsLoopPlaying(loop), "磨的時候循環在");
            Mark();
            Submit(Intent.Grab(Hand, q), "提早拿走");
            yield return null;
            yield return null;
            Assert.AreEqual(1, Count(Sounds.BarPackE80sStop), "提早停：停的那一段");
            Assert.IsFalse(_audio.IsLoopPlaying(loop), "提早停：循環停");
        }

        [UnityTest]
        public IEnumerator E80s_Synthesized_AFullDoseIsOneTake_TakenEarlyIsCutAndStops()
        {
            BarAudioSpec.E80sTake = "a";
            yield return null;
            Portafilter p = _station.Portafilters[0];
            Mark();
            Submit(Intent.Grab(Hand, p), "卸下把手");
            Submit(Intent.Offer(Hand, _station.Grinder.Fork), "放上磨豆機");
            yield return null;
            Assert.AreEqual(1, Count(Sounds.BarE80sDoseA), "一份 18 g（4 秒）：整段的「磨一份」");
            yield return Wait(1f);
            Mark();
            Submit(Intent.Grab(Hand, p), "提早拿走");
            yield return null;
            Assert.AreEqual(1, Count(Sounds.BarE80sStopA), "提早停：切掉、換成停的那一段");
            // 切掉的淡出 0.08 秒（真的時間）；「磨一份」本來要放 4 秒
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.AreEqual(0, _audio.CountVoices(Sounds.BarE80sDoseA), "「磨一份」的檔被切掉了");
        }

        // ---- Leva ----

        [UnityTest]
        public IEnumerator Leva_Pack_PressBodyWhileHeldAndReturning_ReturnContact_TapAtTheTop()
        {
            BarAudioSpec.LevaTake = "m";
            yield return null;
            EspressoGroup group = _station.Groups[3];
            Assert.IsNull(group.Loaded, "Leva 的第二個沖煮頭平常是空的");
            LevaLever lever = Lever(group);
            string body = K(BarAudio.LevaBodyLayer, lever.name);
            Mark();
            Submit(Intent.Grab(Hand, lever.Hinge), "握住拉霸");
            // 分兩步拉下來（像手一樣：先離開頂端，再拉到底）
            lever.Hinge.DriveByPointer(new PointerDrive { Use = true, Delta = new Vector2(0f, -10f), DeltaTime = Step });
            yield return null;
            lever.Hinge.DriveByPointer(new PointerDrive { Use = true, Delta = new Vector2(0f, -100f), DeltaTime = Step });
            yield return null;
            yield return null;
            Assert.IsTrue(lever.HeldDown, "拉到底");
            Assert.AreEqual(1, Count(Sounds.BarPackLevaPress), "下壓的接觸聲");
            yield return Wait(0.5f);
            AssertLoop(body, Sounds.BarPackLevaBody, 1f, 1f, "保持：機身低鳴");
            Submit(Intent.Release(Hand), "放手");
            yield return null;
            yield return null;
            Assert.IsTrue(lever.Returning, "彈簧帶回去");
            Assert.AreEqual(1, Count(Sounds.BarPackLevaReturn), "手帶回位的接觸聲");
            Assert.IsTrue(_audio.IsLoopPlaying(body), "帶回去的時候低鳴還在");
            yield return WaitUntil(() => !lever.Returning && !lever.Hinge.Locked, 20f, "回到頂");
            yield return null;
            Assert.AreEqual(1, Count(Sounds.BarPackLevaTap), "回到頂的輕點");
            Assert.IsFalse(_audio.IsLoopPlaying(body), "回到頂：低鳴停了");
            Assert.AreEqual(0, Count(Sounds.BarLevaPullA) + Count(Sounds.BarLevaRise) + Count(Sounds.BarLevaTop), "不疊合成的");
        }

        // ---- 打奶泡 ----

        IEnumerator SteamCycle(string take)
        {
            BarAudioSpec.SteamTake = take;
            yield return null;
            MilkPitcher pitcher = _station.Pitcher;
            SteamWand wand = _station.SteamWands[1];
            pitcher.AddMilk(200f, _station.Milk.fridgeTempC);
            Submit(Intent.Grab(Hand, pitcher), "拿起奶缸");
            Submit(Intent.Use(Hand, wand), "掛到蒸氣管下");
            string key = pitcher.InteractableName;
            string stretch = K(BarAudio.StretchLayer, key), roll = K(BarAudio.RollLayer, key), spit = K(BarAudio.SpitLayer, key), deep = K(BarAudio.DeepLayer, key);
            Mark();
            pitcher.DriveByPointer(new PointerDrive { Use = true, UseDown = true, DeltaTime = Step });
            for (float t = 0f; t < 0.6f; t += Step)
            {
                pitcher.DriveByPointer(new PointerDrive { Use = true, DeltaTime = Step });
                yield return null;
            }
            Assert.AreEqual(SteamZone.Stretch, pitcher.Steam.Zone, "管口在液面下 3 公釐：進氣");
            Assert.IsTrue(_audio.IsLoopPlaying(stretch), "進氣的循環");
            Assert.AreEqual(BarAudioSpec.SteamStretch, _audio.LoopSoundId(stretch));
            Assert.Greater(_audio.LoopVolume(stretch), 0.25f, "進氣：照打進去的空氣");
            Assert.IsFalse(_audio.IsLoopPlaying(roll) && _audio.LoopVolume(roll) > 0.01f, "還沒捲入");
            // 管口往下：捲入
            float up = (18f - _station.Milk.dockStartDepthMm) / _station.Milk.desktopDepthMmPerDegree;
            pitcher.DriveByPointer(new PointerDrive { Use = true, Delta = new Vector2(0f, up), DeltaTime = Step });
            for (float t = 0f; t < 0.6f; t += Step)
            {
                pitcher.DriveByPointer(new PointerDrive { Use = true, DeltaTime = Step });
                yield return null;
            }
            Assert.AreEqual(SteamZone.Roll, pitcher.Steam.Zone, "管口 18 公釐：捲入");
            Assert.IsTrue(_audio.IsLoopPlaying(roll), "捲入的循環（和進氣是不同的循環）");
            Assert.AreEqual(BarAudioSpec.SteamRoll, _audio.LoopSoundId(roll));
            Assert.AreNotEqual(_audio.LoopSoundId(stretch) ?? string.Empty, _audio.LoopSoundId(roll));
            Assert.Greater(_audio.LoopVolume(roll), 0.3f, "捲入：照蒸氣和旋轉");
            Assert.AreEqual(0f, _audio.LoopVolume(stretch), 0.01f, "進氣淡出了");
            float pitch1 = _audio.LoopPitch(roll), temp1 = pitcher.TempC;
            for (float t = 0f; t < 4f; t += Step)
            {
                pitcher.DriveByPointer(new PointerDrive { Use = true, DeltaTime = Step });
                yield return null;
            }
            float pitch2 = _audio.LoopPitch(roll);
            Assert.Greater(pitcher.TempC, temp1 + 5f, "熱了");
            Assert.Greater(pitch2, pitch1 + 0.01f, $"越熱越高（{temp1:0} °C 時 {pitch1:F3}、{pitcher.TempC:0} °C 時 {pitch2:F3}）");
            Assert.AreEqual(BarAudioSpec.RollPitch(pitcher.Steam.HeatPitch01), pitch2, 0.01f, "音高 = 2^(4/12 × 溫度的比例)");
            // 關蒸氣
            Mark();
            pitcher.DriveByPointer(new PointerDrive { UseUp = true, DeltaTime = Step });
            yield return null;
            yield return null;
            yield return null;
            Assert.IsFalse(wand.IsOn, "放開左鍵：蒸氣關了");
            Assert.AreEqual(1, Count(BarAudioSpec.SteamOff), "關汽的尾聲只響一次");
            foreach (string k in new[] { stretch, roll, spit, deep }) Assert.IsFalse(_audio.IsLoopPlaying(k), $"關蒸氣：{k} 停了");
            Submit(Intent.Use(Hand, wand), "把奶缸拿開");
            yield return Wait(0.5f);
            Assert.AreEqual(1, Count(BarAudioSpec.SteamOff), "拿開不會再響一次");
        }

        [UnityTest]
        public IEnumerator Steam_Synthesized_StretchAndRollAreDifferentLoops_RollRisesWithTheMilk_OffOnce()
        {
            yield return SteamCycle("a");
        }

        [UnityTest]
        public IEnumerator Steam_PackCloseUp_StretchAndRollAreTheSameVersionsLoops_RollRisesWithTheMilk_OffOnce()
        {
            yield return SteamCycle("m");
            Assert.AreEqual(Sounds.BarPackSteamRoll, BarAudioSpec.SteamRoll);
        }

        [UnityTest]
        public IEnumerator Steam_PackMicra_UsesItsOwnLoops()
        {
            yield return SteamCycle("m2");
            Assert.AreEqual(Sounds.BarPackSteam2Roll, BarAudioSpec.SteamRoll);
        }

        [UnityTest]
        public IEnumerator SteamPurge_OneFrameIsSilent_AHeldPurgeIsHeardOnce()
        {
            yield return null;
            const string wand = "【自動測試】蒸氣管";
            Vector3 at = _station.transform.position;
            Mark();
            // VR 奶缸掛著、撥開蒸氣的那一幀：蒸氣管還沒算到管口在牛奶裡（一幀的「放蒸氣」）
            _station.Sound.Level(BarLoop.SteamPurge, wand, at, true, 1f);
            yield return null;
            _station.Sound.Level(BarLoop.SteamPurge, wand, at, false);
            yield return Wait(0.3f);
            Assert.AreEqual(0, Count(Sounds.BarSteamPurge), "一幀的「放蒸氣」不出聲");
            // 真的對著滴水盤放蒸氣
            for (float t = 0f; t < 0.4f; t += Step)
            {
                _station.Sound.Level(BarLoop.SteamPurge, wand, at, true, 1f);
                yield return null;
            }
            _station.Sound.Level(BarLoop.SteamPurge, wand, at, false);
            yield return null;
            Assert.AreEqual(1, Count(Sounds.BarSteamPurge), "放蒸氣：響一次");
        }

        // ---- 總開關、說話、吧台關著、整理吧台 ----

        [UnityTest]
        public IEnumerator MasterSwitchOff_NothingPlayedComesFromThePack()
        {
            BarAudioSpec.UseGeneratedPack = false;
            yield return null;
            Mark();
            // EK43：開、倒豆子
            _feel.ek43IdleOffSeconds = 30f;
            _station.Ek43.Toggle();
            yield return Wait(2f);
            _station.Ek43.AddBeans(60f);
            yield return Wait(1f);
            // Strada：撥（只是出水）、撥回
            HingeControl paddle = Paddle(_station.Groups[1]);
            paddle.SetAngle(_feel.paddleMaxDegrees);
            yield return Wait(0.5f);
            paddle.SetAngle(0f);
            // E80S：磨一下拿走
            Portafilter p = _station.Portafilters[0];
            Submit(Intent.Grab(Hand, p), "卸下把手");
            Submit(Intent.Offer(Hand, _station.Grinder.Fork), "放上磨豆機");
            yield return Wait(1f);
            Submit(Intent.Grab(Hand, p), "拿走");
            Submit(Intent.Release(Hand), "放開");
            // Leva：拉到底、放手
            LevaLever lever = Lever(_station.Groups[3]);
            Submit(Intent.Grab(Hand, lever.Hinge), "握住拉霸");
            lever.Hinge.DriveByPointer(new PointerDrive { Use = true, Delta = new Vector2(0f, -100f), DeltaTime = Step });
            yield return Wait(0.5f);
            Submit(Intent.Release(Hand), "放手");
            yield return Wait(1f);
            List<SoundRequest> played = Since();
            Assert.Greater(played.Count, 8, "有播東西");
            foreach (SoundRequest r in played) Assert.IsFalse(Sounds.IsBarPack(r.Id), $"總開關關掉：{r.Id} 不能是音效包的");
            Assert.Greater(played.Count(r => r.Id == Sounds.BarEk43IdleA), 0, "換成合成的 a");
            Assert.Greater(played.Count(r => r.Id == Sounds.BarStradaPumpA), 0, "Strada：合成的幫浦");
            // 打開：同樣的動作用音效包
            BarAudioSpec.UseGeneratedPack = true;
            yield return Wait(0.5f);
            Assert.AreEqual(Sounds.BarPackEk43Idle, _audio.LoopSoundId(K(BarAudio.Ek43IdleLayer, BarAudio.Ek43Key)), "總開關打開：空轉換成音效包的");
        }

        [UnityTest]
        public IEnumerator Dialogue_DucksTheBarLoops4dB_AndComesBack()
        {
            BarAudioSpec.Ek43Take = "m";
            // 壓低用真的時間滑（0.4 秒），那段時間裡測試的遊戲時間會走很多：空轉自己關的秒數調到很長
            _feel.ek43IdleOffSeconds = 100000f;
            yield return null;
            _station.Ek43.Toggle();
            yield return Wait(2.2f);
            string idle = K(BarAudio.Ek43IdleLayer, BarAudio.Ek43Key);
            Assert.AreEqual(1f, _audio.LoopVolume(idle), 0.01f);
            _talking = true;
            yield return RealtimeUntil(() => _bar.DuckDb <= BarAudioSpec.DialogueDuckDb + 0.001f, 3f, "說話時壓低 4 dB");
            yield return null;
            Assert.AreEqual(-4f, _bar.DuckDb, 0.01f, "說話時壓低 4 dB");
            Assert.IsTrue(_station.Ek43.On, "EK43 還開著");
            Assert.AreEqual(Mathf.Pow(10f, -4f / 20f), _audio.LoopVolume(idle), 0.01f, "空轉的循環 × 0.63");
            _talking = false;
            yield return RealtimeUntil(() => _bar.DuckDb >= -0.001f, 3f, "說完回來");
            yield return null;
            Assert.AreEqual(1f, _audio.LoopVolume(idle), 0.01f, "說完回來");
            _station.Ek43.Toggle();
        }

        [UnityTest]
        public IEnumerator ClosedBar_NoLoops_TidyUpIsSilent_YourOwnCupIsHeard()
        {
            bool open = false;
            _bar.InUse = () => open;
            yield return null;
            _station.Ek43.AddBeans(60f);
            _station.Ek43.Toggle();
            yield return Wait(2.2f);
            Assert.AreEqual(0, BarLoops().Count, "吧台關著（沒有人在用）：沒有循環");
            open = true;
            yield return Wait(0.5f);
            Assert.Greater(BarLoops().Count, 0, "開了：EK43 的空轉");
            open = false;
            yield return null;
            yield return null;
            Assert.AreEqual(0, BarLoops().Count, "關起來：循環都停");
            open = true;
            _station.Ek43.Toggle();
            yield return Wait(0.5f);
            // 整理吧台：一次把東西放回原位，不會叮叮噹噹
            Mark();
            _station.TidyUp();
            _station.Reopen();
            yield return null;
            string[] placed = { Sounds.BarCupCounter, Sounds.BarCupTray, Sounds.BarCupWarmer, Sounds.BarPfLock, Sounds.BarPitcherTap, Sounds.BarSteamLever, Sounds.BarReadyBell };
            Assert.AreEqual(0, Since().Count(r => placed.Contains(r.Id)), "整理吧台不出聲：" + string.Join("、", Since().Select(r => r.Id)));
            // 你自己拿起杯子放到滴水盤：響
            Cup cup = _station.Cups[0];
            Submit(Intent.Grab(Hand, cup), "拿杯子");
            yield return null;
            Mark();
            Submit(Intent.Offer(Hand, _station.Groups[0].Tray), "放到滴水盤");
            yield return null;
            Assert.AreEqual(1, Count(Sounds.BarCupTray), "你放的杯子：瓷杯碰滴水盤");
            // 放回溫杯區
            Submit(Intent.Grab(Hand, cup), "再拿起來");
            yield return null;
            Mark();
            Submit(Intent.Release(Hand), "放開（飛回溫杯區）");
            yield return Wait(0.5f);
            Assert.AreEqual(1, Count(Sounds.BarCupWarmer), "飛回溫杯區：碰溫杯區");
        }

        [UnityTest]
        public IEnumerator DestroyingTheBar_StopsItsLoops()
        {
            _station.Ek43.AddBeans(60f);
            _station.Ek43.Toggle();
            yield return Wait(2.2f);
            Assert.Greater(BarLoops().Count, 0);
            UnityEngine.Object.Destroy(_station.gameObject);
            yield return null;
            yield return null;
            Assert.AreEqual(0, BarLoops().Count, "吧台不見了（換地點）：沒有殘留的循環");
        }
    }
}
