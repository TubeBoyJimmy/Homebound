using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Yarn.Unity;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Audio;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Player;
using Homebound.Runtime.Save;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 聲音（M5 第七批）：真的 Boot 場景、真的通勤流程，時間用固定步進（Time.captureDeltaTime）推；全程靜音（AudioTestSilence），
    /// 「有沒有在播」一律看 AudioService 自己的記帳（請求的序號、循環的狀態），不相信 AudioSource.isPlaying（沒有視窗的 Unity 不一定會跑聲音）。
    /// 通勤走一遍：該響的照順序響過、不該響的沒響、循環沒有疊好幾層；換地點時上一個地點的循環停掉；來回進出 AudioSource、AudioClip 不會變多；
    /// 介面（對話前進、選項、手機）和腳步有對應的請求。
    /// </summary>
    public class AudioCommutePlayTests
    {
        const float Step = 1f / 30f;

        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        CommuteLoop Loop => Root.Commute;
        AudioService Audio => Root.Audio;
        string _savePath;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savePath = Path.Combine(Application.temporaryCachePath, "【自動測試】audio_" + System.Guid.NewGuid().ToString("N") + ".json");
            SaveSlot.PathOverride = _savePath;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.FindIncludingInactive(CharacterIds.Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            Time.timeScale = 1f;
            if (File.Exists(_savePath)) File.Delete(_savePath);
            SaveSlot.PathOverride = null;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            LocationTestUtil.DestroyAllLocations();
        }

        // ---- 共用的步驟（照 TrainOnPlatformPlayTests、M5CommuteLoopPlayTests 的走法）----

        IEnumerator WaitForSwitch()
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            yield return null;
            while (Root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(Root.Locations.IsTransitioning, "換地點應該在幾秒內完成");
        }

        IEnumerator Press(string label)
        {
            LocationExit exit = Loop.Exits.FirstOrDefault(e => e != null && e.InteractableName == label);
            Assert.IsNotNull(exit, $"找不到出入口「{label}」（{Loop.Phase}）");
            Assert.IsTrue(Root.Router.Submit(Intent.Press(HandSide.Right, exit)).Accepted);
            yield return WaitForSwitch();
        }

        /// <summary>開始通勤：選一班她沒搭的準時班次（她不在、事件不會自動發生），換到出發的月台。</summary>
        IEnumerator StartDay()
        {
            Loop.Begin();
            Loop.AutoEventsEnabled = false;
            DepartureData hers = Loop.HeroineSchedule.DepartureOn(Root.State.Seed, Root.State.Clock.Day);
            string pick = Loop.Timetable.Departures.First(d => hers == null || d.id != hers.id && d.period == DeparturePeriod.OnTime).id;
            Loop.StartDay(pick);
            Root.Passengers.SetTargetDensity(PassengerDensity.Empty);
            yield return WaitForSwitch();
            Root.Passengers.Clear();
            Assert.AreEqual(CommutePhase.OriginPlatform, Loop.Phase);
        }

        PlatformTrain Train()
        {
            PlatformTrain train = Root.Location.GetComponentInChildren<PlatformTrain>(true);
            Assert.IsNotNull(train, "月台上要掛著 PlatformTrain");
            return train;
        }

        /// <summary>固定步進往前走，直到 until 成立或過了 seconds 秒（遊戲時間）。每一幀檢查循環沒有疊起來。</summary>
        IEnumerator Advance(float seconds, System.Func<bool> until = null)
        {
            float start = Time.time;
            while (Time.time - start < seconds && (until == null || !until()))
            {
                yield return null;
                AssertLoopsDoNotStack();
            }
        }

        /// <summary>等到 condition 成立（最多 seconds 秒現實時間）：淡入淡出用的是不受 timeScale 影響的時間，不用幀數算。</summary>
        static IEnumerator WaitUntil(System.Func<bool> condition, float seconds = 3f)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
        }

        /// <summary>同一個循環的聲音，同時最多一個音源（換地點時舊的在淡出、新的是別的 id，不算疊）。</summary>
        void AssertLoopsDoNotStack()
        {
            foreach (string id in new[] { Sounds.AmbPlatform, Sounds.TrainRoll, Sounds.AmbTrainRun, Sounds.AmbTrainIdle })
                Assert.LessOrEqual(Audio.CountVoices(id), 1, $"{id} 疊了好幾層");
        }

        List<SoundRequest> Since(long sequence)
        {
            var list = new List<SoundRequest>();
            Audio.GetRequestsSince(sequence, list);
            return list;
        }

        /// <summary>這段期間要求過幾次（同一幀的算一次：門的聲音一次在最近的兩道門各播一次）。</summary>
        int Events(long since, string id, SoundRequestKind? kind = null)
        {
            return Since(since).Where(r => r.Id == id && (kind == null || r.Kind == kind)).Select(r => r.Frame).Distinct().Count();
        }

        SoundRequest First(long since, string id)
        {
            List<SoundRequest> list = Since(since).Where(r => r.Id == id && r.Kind != SoundRequestKind.StopLoop).ToList();
            Assert.IsNotEmpty(list, $"沒有要求過 {id}；這段期間的請求：{Describe(since)}");
            return list[0];
        }

        string Describe(long since) => string.Join("、", Since(since).Select(r => $"{r.Kind} {r.Id}@{r.GameTime:F2}"));

        /// <summary>expected 照順序出現在請求裡（中間可以夾別的）。</summary>
        void AssertInOrder(long since, params string[] expected)
        {
            List<SoundRequest> list = Since(since).Where(r => r.Kind != SoundRequestKind.StopLoop).ToList();
            int at = 0;
            foreach (string id in expected)
            {
                int found = list.FindIndex(at, r => r.Id == id);
                Assert.GreaterOrEqual(found, 0, $"順序不對：找不到第 {System.Array.IndexOf(expected, id) + 1} 個「{id}」（在 #{(at < list.Count ? list[at].Sequence : -1)} 之後）。全部：{Describe(since)}");
                at = found + 1;
            }
        }

        // ---- 1. 通勤走一遍 ----

        [UnityTest]
        public IEnumerator CommuteWalk_TheRightSoundsInTheRightOrder_AndLoopsNeverStack()
        {
            Assert.IsTrue(AudioService.SilentForTests, "測試期間是靜音的");
            Assert.AreEqual(0f, AudioListener.volume, "保險：AudioListener 的音量也是 0");
            long start = Audio.LastSequence;

            // 出發的月台：月台的環境聲；列車正在進站，「列車滾過」跟著它
            yield return StartDay();
            Assert.AreEqual(Sounds.AmbPlatform, Audio.LoopSoundId(CommuteAudio.PlatformLoop), "月台的環境聲");
            PlatformTrain train = Train();
            Assert.AreEqual(PlatformTrain.TrainState.Approaching, train.State);
            Assert.AreEqual(Sounds.TrainRoll, Audio.LoopSoundId(CommuteAudio.RollLoop), "列車在動：滾動聲");
            CommuteAudio commute = Audio.GetComponent<CommuteAudio>();
            Assert.Less(Vector3.Distance(commute.TrainAnchor.position, Root.Rig.Camera.transform.position), 80f, "滾動聲跟著離你最近的那一節");

            // 進站：音量跟著速度、越來越小；停下來是 0；煞車只響一次
            Time.captureDeltaTime = Step;
            float lastVolume = float.MaxValue;
            int frames = 0;
            while (!Loop.TrainArrived && frames++ < 30 * 30)
            {
                yield return null;
                AssertLoopsDoNotStack();
                if (Loop.TrainArrived) break;
                if (train.State != PlatformTrain.TrainState.Approaching) continue;
                float expected = CommuteAudio.RollVolume(train.Speed) * train.Materials.Brightness;
                float volume = Audio.LoopVolume(CommuteAudio.RollLoop);
                Assert.AreEqual(expected, volume, 1e-3f, $"滾動聲的音量跟著速度（{train.Speed:F2} m/s）");
                Assert.LessOrEqual(volume, lastVolume + 1e-3f, "減速：越來越小聲");
                Assert.AreEqual(CommuteAudio.RollPitch(train.Speed), Audio.LoopPitch(CommuteAudio.RollLoop), 1e-3f, "音高也跟著速度");
                lastVolume = volume;
            }
            Assert.IsTrue(Loop.TrainArrived);
            yield return Advance(1.5f);
            Assert.AreEqual(PlatformTrain.TrainState.Stopped, train.State);
            Assert.AreEqual(0f, Audio.LoopVolume(CommuteAudio.RollLoop), 1e-4f, "停下來是 0");
            Assert.AreEqual(1, Events(start, Sounds.TrainBrake), "煞車響過一次：" + Describe(start));
            SoundRequest brake = First(start, Sounds.TrainBrake);
            SoundRequest platformChime = First(start, Sounds.DoorChime);
            SoundRequest platformOpen = First(start, Sounds.DoorOpen);
            Assert.Less(brake.Sequence, platformChime.Sequence, "先煞車，停好才有開門的提示音");
            Assert.Less(platformChime.Sequence, platformOpen.Sequence, "提示音在開門聲之前");
            Assert.AreEqual(0, Events(start, Sounds.TrainDepart), "出發的月台不會有發車聲");

            // 上車：停站的低鳴（門已經開著，不響開門聲）；月台的循環都停了
            long boarded = Audio.LastSequence;
            yield return Press("上車");
            Assert.AreEqual(CommutePhase.Riding, Loop.Phase);
            Assert.IsTrue(Loop.AtStation);
            yield return Advance(0.5f);
            Assert.AreEqual(Sounds.AmbTrainIdle, Audio.LoopSoundId(CommuteAudio.IdleLoop), "停站的低鳴");
            Assert.AreEqual(1f, Audio.LoopVolume(CommuteAudio.IdleLoop), 0.05f, "停著：低鳴是全音量");
            Assert.AreEqual(0f, Audio.LoopVolume(CommuteAudio.RunLoop), 0.05f, "停著：行駛聲是 0");
            Assert.IsFalse(Audio.IsLoopPlaying(CommuteAudio.PlatformLoop), "換到車廂：月台的環境聲停了");
            Assert.IsFalse(Audio.IsLoopPlaying(CommuteAudio.RollLoop), "換到車廂：月台上列車的滾動聲停了");
            yield return WaitUntil(() => Audio.CountVoices(Sounds.AmbPlatform) == 0 && Audio.CountVoices(Sounds.TrainRoll) == 0);
            Assert.AreEqual(0, Audio.CountVoices(Sounds.AmbPlatform), "月台的環境聲淡完、收回池裡了");
            Assert.AreEqual(0, Audio.CountVoices(Sounds.TrainRoll), "滾動聲淡完、收回池裡了");
            Assert.AreEqual(0, Events(boarded, Sounds.DoorOpen), "剛上車門已經開著：不響開門聲");

            // 關門：提示音約 1 秒之後門開始關
            yield return Advance(15f, () => !Loop.AtStation);
            Assert.IsFalse(Loop.AtStation, "開車了");
            SoundRequest closeChime = First(boarded, Sounds.DoorChime);
            SoundRequest close = First(boarded, Sounds.DoorClose);
            Assert.Less(closeChime.Sequence, close.Sequence, "提示音在關門聲之前");
            Assert.That(close.GameTime - closeChime.GameTime, Is.InRange(0.7f, 1.3f), "提示音比關門早約 1 秒");

            // 行駛：行駛聲大、低鳴小
            long departed = Audio.LastSequence;
            yield return Advance(3f);
            float run = Audio.LoopVolume(CommuteAudio.RunLoop), idle = Audio.LoopVolume(CommuteAudio.IdleLoop);
            Assert.AreEqual(Sounds.AmbTrainRun, Audio.LoopSoundId(CommuteAudio.RunLoop));
            Assert.Greater(run, 0.8f, "行駛中：行駛聲");
            Assert.Greater(run, idle, "行駛中：行駛聲比低鳴大");

            // 到站前：快到站的提示音（約 4.5 秒前）；最後 3.5 秒行駛聲慢慢變小、變低
            float arrivalChimeLeft = -1f;
            float dipStartVolume = -1f, dipStartPitch = -1f, dipEndVolume = -1f, dipEndPitch = -1f;
            Assert.AreEqual(0, Events(departed, Sounds.CarArrival), "還沒到快到站的時候");
            while (!Loop.AtStation && frames++ < 30 * 60 * 3)
            {
                float left = Loop.SecondsUntilNextStation;
                yield return null;
                AssertLoopsDoNotStack();
                if (arrivalChimeLeft < 0f && Events(departed, Sounds.CarArrival) > 0) arrivalChimeLeft = left;
                if (Loop.AtStation) break;
                float now = Loop.SecondsUntilNextStation;
                if (dipStartVolume < 0f && now <= CommuteAudio.ArrivalDipSeconds)
                {
                    dipStartVolume = Audio.LoopVolume(CommuteAudio.RunLoop);
                    dipStartPitch = Audio.LoopPitch(CommuteAudio.RunLoop);
                }
                if (now <= 0.6f && dipEndVolume < 0f)
                {
                    dipEndVolume = Audio.LoopVolume(CommuteAudio.RunLoop);
                    dipEndPitch = Audio.LoopPitch(CommuteAudio.RunLoop);
                }
            }
            Assert.IsTrue(Loop.AtStation, "到了下一站");
            Assert.AreNotEqual(Loop.Plan.HomeStation, Loop.Station, "這一段看中間的站");
            Assert.AreEqual(1, Events(departed, Sounds.CarArrival), "快到站的提示音響一次");
            Assert.That(arrivalChimeLeft, Is.InRange(CommuteAudio.ArrivalChimeLeadSeconds - 0.2f, CommuteAudio.ArrivalChimeLeadSeconds + 0.2f), "到站前約 4.5 秒");
            Assert.Greater(dipStartVolume, 0f, "量到了到站前的行駛聲");
            Assert.Less(dipEndVolume, dipStartVolume - 0.1f, $"到站前行駛聲變小（{dipStartVolume:F2} → {dipEndVolume:F2}）");
            Assert.Less(dipEndPitch, dipStartPitch - 0.02f, $"到站前行駛聲變低（{dipStartPitch:F3} → {dipEndPitch:F3}）");

            // 停站：街景慢下來 → 交叉淡到低鳴；門要開之前提示音、開門；門要關之前提示音、關門
            long arrived = Audio.LastSequence;
            yield return Advance(15f, () => !Loop.AtStation);
            Assert.IsFalse(Loop.AtStation, "這一站停完開走了");
            AssertInOrder(arrived, Sounds.DoorChime, Sounds.DoorOpen, Sounds.DoorChime, Sounds.DoorClose);
            Assert.AreEqual(0, Events(arrived, Sounds.CarArrival), "停站時不會響快到站的提示音");

            // 一下跳到住家站：跳過的站不補響（不會連響好幾次）
            long jumped = Audio.LastSequence;
            Time.captureDeltaTime = 0f;
            Loop.AdvanceMinutes(240);
            Assert.AreEqual(Loop.Plan.HomeStation, Loop.Station);
            yield return null;
            yield return null;
            Assert.AreEqual(0, Events(jumped, Sounds.CarArrival), "時間跳過去：不補響快到站");
            Assert.LessOrEqual(Events(jumped, Sounds.DoorChime), 1, "時間跳過去：不會連響好幾次");

            // 下車：月台的環境聲回來、車廂的循環停了；列車開著門停在背後 → 提示音、關門、發車
            long alighted = Audio.LastSequence;
            yield return Press("下車");
            Assert.AreEqual(CommutePhase.HomePlatform, Loop.Phase);
            Time.captureDeltaTime = Step;
            yield return Advance(0.5f);
            Assert.AreEqual(Sounds.AmbPlatform, Audio.LoopSoundId(CommuteAudio.PlatformLoop), "住家站的月台：環境聲");
            Assert.IsFalse(Audio.IsLoopPlaying(CommuteAudio.RunLoop), "下車：行駛聲停了");
            Assert.IsFalse(Audio.IsLoopPlaying(CommuteAudio.IdleLoop), "下車：低鳴停了");
            yield return WaitUntil(() => Audio.CountVoices(Sounds.AmbTrainIdle) == 0 && Audio.CountVoices(Sounds.AmbTrainRun) == 0);
            Assert.AreEqual(0, Audio.CountVoices(Sounds.AmbTrainIdle) + Audio.CountVoices(Sounds.AmbTrainRun), "車廂的循環淡完、收回池裡了");
            Assert.AreEqual(0, Events(alighted, Sounds.DoorOpen), "門本來就開著：不響開門聲");
            train = Train();
            yield return Advance(20f, () => train.State == PlatformTrain.TrainState.Departing);
            Assert.AreEqual(PlatformTrain.TrainState.Departing, train.State, "列車開走");
            yield return Advance(3f);
            Assert.Greater(Audio.LoopVolume(CommuteAudio.RollLoop), 0.1f, "開走時滾動聲跟著速度變大");
            AssertInOrder(alighted, Sounds.AmbPlatform, Sounds.DoorChime, Sounds.DoorClose, Sounds.TrainDepart);
            Assert.AreEqual(1, Events(start, Sounds.TrainDepart), "發車聲只在住家站響一次");
            Assert.AreEqual(1, Events(start, Sounds.TrainBrake), "煞車只在出發的月台響過一次");

            // 整趟的順序
            AssertInOrder(start, Sounds.AmbPlatform, Sounds.TrainRoll, Sounds.TrainBrake, Sounds.DoorChime, Sounds.DoorOpen,
                Sounds.AmbTrainIdle, Sounds.DoorChime, Sounds.DoorClose, Sounds.CarArrival, Sounds.DoorChime, Sounds.DoorOpen,
                Sounds.DoorChime, Sounds.DoorClose, Sounds.AmbPlatform, Sounds.DoorChime, Sounds.DoorClose, Sounds.TrainDepart);
            Debug.Log("通勤一趟的聲音請求：" + Describe(start));
        }

        // ---- 2. 換地點 ----

        [UnityTest]
        public IEnumerator ChangingLocation_StopsEveryLoopOfThePreviousLocation()
        {
            yield return StartDay();
            Loop.AdvanceMinutes(CommuteLoop.PlatformLeadMinutes + 1);
            yield return Press("上車");
            yield return null;
            Assert.IsTrue(Audio.IsLoopPlaying(CommuteAudio.IdleLoop));
            Assert.IsTrue(Audio.IsLoopPlaying(CommuteAudio.RunLoop));

            // 換到沒有聲音的地點（除錯的換地點）：車廂的循環都停了、收回池裡
            Assert.IsTrue(Root.Locations.TryEnter(Root.Content.FindLocation(CommuteLoop.StreetId), LocationRoot.DefaultSpawnId, out string why), why);
            // 畫面淡出時，屬於地點的聲音跟著淡出（淡出淡入用的是不受 timeScale 影響的時間：照現實時間等，不數幀）
            float lowest = 1f;
            float deadline = Time.realtimeSinceStartup + 5f;
            while (Root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline)
            {
                lowest = Mathf.Min(lowest, Audio.SceneFade);
                yield return null;
            }
            Assert.Less(lowest, 0.2f, "畫面淡出時，地點的聲音跟著淡出");
            yield return WaitForSwitch();
            float until = Time.realtimeSinceStartup + 2f;
            while (Audio.VoicesInUse > 0 && Time.realtimeSinceStartup < until) yield return null;
            Assert.AreEqual(0, Audio.ActiveLoopCount, "換到街道：上一個地點的循環都停了");
            Assert.AreEqual(0, Audio.VoicesInUse, "音源都收回池裡了");
            Assert.AreEqual(1f, Audio.SceneFade, 1e-3f, "淡入之後回到 1");
        }

        // ---- 3. 來回進出不留東西 ----

        static int AudioSources() => Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include).Length;
        static int AudioClips() => Resources.FindObjectsOfTypeAll<AudioClip>().Length;

        /// <summary>再過一天：到月台、列車進站（滾動聲、開門）、上車（低鳴、關門）。</summary>
        IEnumerator GoAnotherDay()
        {
            yield return StartDay();
            Time.captureDeltaTime = Step;
            yield return Advance(20f, () => Loop.TrainArrived);
            yield return Advance(1.2f);
            Time.captureDeltaTime = 0f;
            yield return Press("上車");
            Time.captureDeltaTime = Step;
            yield return Advance(15f, () => !Loop.AtStation);
            Time.captureDeltaTime = 0f;
        }

        [UnityTest]
        public IEnumerator InAndOutOfThePlatformAndTheCar_TwiceMore_AddsNoAudioSourcesOrClips()
        {
            yield return GoAnotherDay(); // 暖身一輪
            int sources = AudioSources(), clips = AudioClips();
            Assert.AreEqual(AudioService.MaxVoices, sources, "音源都是池裡的（開機時一次建好）");
            long before = Audio.LastSequence;
            for (int round = 0; round < 2; round++) yield return GoAnotherDay();
            yield return null;
            Assert.Greater(Audio.LastSequence, before + 10, "這兩輪真的有響（月台、列車、門、車廂）");
            Assert.AreEqual(sources, AudioSources(), "來回進出月台、車廂兩次：AudioSource 沒有增加");
            Assert.LessOrEqual(AudioClips(), clips, "來回進出月台、車廂兩次：AudioClip 沒有增加（WAV 是專案的資產，不是執行時建立的）");
        }

        // ---- 4. 測試時靜音；這個 Unity 會不會真的跑聲音 ----

        [UnityTest]
        public IEnumerator Tests_AreSilent_RequestsAreCounted_ButTheActualVolumeIsZero()
        {
            Assert.IsTrue(AudioService.SilentForTests);
            Assert.AreEqual(0f, AudioListener.volume);
            // Boot 是沙盒：開在營運中的車廂、窗外在動 → 行駛聲在「播」
            Time.captureDeltaTime = Step;
            yield return Advance(1f);
            Assert.IsTrue(Audio.IsLoopPlaying(CommuteAudio.RunLoop), "沙盒的車廂：行駛聲在播（記帳）");
            Assert.Greater(Audio.MaxIntendedVolume, 0.05f, "沒有靜音的話會有音量");
            Assert.AreEqual(0f, Audio.MaxSourceVolume, "實際的音量是 0");
            foreach (AudioSource source in Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include))
                Assert.AreEqual(0f, source.volume, $"{source.name}：實際的音量是 0");
            int before = Audio.RequestCount(Sounds.DoorChime);
            Assert.IsTrue(Audio.Play(Sounds.DoorChime));
            Assert.AreEqual(before + 1, Audio.RequestCount(Sounds.DoorChime), "靜音時請求照樣記帳");
            yield return null;
            Assert.AreEqual(0f, Audio.MaxSourceVolume);

            // 這個 Unity（沒有視窗、-batchmode）會不會真的跑聲音：只記下來，不當成通過與否的條件（「有沒有在播」一律看記帳）
            AudioConfiguration config = AudioSettings.GetConfiguration();
            var probe = new GameObject("【自動測試】聲音引擎探測").AddComponent<AudioSource>();
            probe.clip = Audio.Bank.Find(Sounds.AmbTrainIdle).clips[0];
            probe.loop = true;
            probe.volume = 0f; // 靜音：只看時間有沒有在走
            double dsp0 = AudioSettings.dspTime;
            probe.Play();
            Time.captureDeltaTime = 0f;
            float realStart = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - realStart < 0.6f) yield return null;
            double dsp1 = AudioSettings.dspTime;
            Debug.Log($"【聲音引擎】batchmode {Application.isBatchMode}、取樣率 {AudioSettings.outputSampleRate}、" +
                      $"喇叭設定 {config.speakerMode}／驅動 {AudioSettings.driverCapabilities}、DSP 緩衝 {config.dspBufferSize}、" +
                      $"dspTime {dsp0:F3} → {dsp1:F3}（過了 {dsp1 - dsp0:F3} 秒，現實 0.6 秒）、播放 0.6 秒之後 isPlaying {probe.isPlaying}、time {probe.time:F3}");
            Object.Destroy(probe.gameObject);
        }

        // ---- 5. 介面和腳步 ----

        sealed class WalkForward : IPlayerMotionInput
        {
            public Vector2 Move { get; set; } = new Vector2(0f, 1f);
            public Vector2 Look => Vector2.zero;
        }

        [UnityTest]
        public IEnumerator Ui_Choice_PhoneMessage_DialogueAdvance_AndFootsteps_MakeTheirRequests()
        {
            // 手機收到她的訊息：響一次；你自己的不響
            int phone = Audio.RequestCount(Sounds.PhoneMessage);
            Root.State.Phone.AddMessage(Root.State.Clock.Day, CharacterIds.Heroine, "【自動測試】今天搭 18:55 那班");
            yield return null;
            Assert.AreEqual(phone + 1, Audio.RequestCount(Sounds.PhoneMessage), "手機收到訊息");
            Root.State.Phone.AddMessage(Root.State.Clock.Day, CharacterIds.Player, "【自動測試】好");
            yield return null;
            Assert.AreEqual(phone + 1, Audio.RequestCount(Sounds.PhoneMessage), "自己傳的不響");

            // 選項確認：選班次的選單（經過意圖路由器）。事件不自動發生（不然她的台詞也會讓對話前進響）
            int choice = Audio.RequestCount(Sounds.UiChoice);
            Loop.AutoEventsEnabled = false;
            Loop.Begin();
            DialogueView view = Root.Dialogue.View;
            float deadline = Time.realtimeSinceStartup + 5f;
            while (!view.IsChoosing && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(view.IsChoosing, "選班次的選單");
            yield return null; // 選項出現的那一幀不能選
            Assert.IsFalse(Root.Router.Submit(Intent.Choose(view, 99)).Accepted, "沒有這個選項：被拒絕");
            Assert.AreEqual(choice, Audio.RequestCount(Sounds.UiChoice), "被拒絕的選擇不響");
            // 選一班她沒搭的（她不在月台上，等一下走路不會被她擋住）；沒有存檔，選項就是班表的順序
            DepartureData hers = Loop.HeroineSchedule.DepartureOn(Root.State.Seed, Root.State.Clock.Day);
            int pick = Loop.Timetable.Departures.ToList().FindIndex(d => hers == null || d.id != hers.id && d.period == DeparturePeriod.OnTime);
            Assert.AreEqual(Loop.Timetable.Departures.Count, view.Options.Count, "沒有「繼續上次的進度」：選項就是班表");
            Assert.IsTrue(Root.Router.Submit(Intent.Choose(view, pick)).Accepted);
            Assert.AreEqual(choice + 1, Audio.RequestCount(Sounds.UiChoice), "選了一個選項");
            yield return WaitUntil(() => Loop.Phase == CommutePhase.OriginPlatform, 5f);
            yield return WaitForSwitch();
            Root.Passengers.Clear();

            // 對話前進：用測試專用的對話專案跑一句台詞，按繼續
            var project = Resources.Load<YarnProject>("M4OfferTest/M4OfferTest");
            Assert.IsNotNull(project);
            var state = new GameState(5, new[] { new EventDefinition { id = "【自動測試】對話" } });
            EventSession session = state.BeginEvent(state.Events.Events[0]);
            var host = new GameObject("【自動測試】對話").AddComponent<DialogueHost>();
            host.Init(project);
            UiAudio ui = host.gameObject.AddComponent<UiAudio>();
            ui.Init(null, Audio);
            ui.Watch(host.View, null, null);
            int advance = Audio.RequestCount(Sounds.UiAdvance);
            Task run = host.RunAsync(session, null, "Test_NoSelectableOptions");
            deadline = Time.realtimeSinceStartup + 5f;
            while (!run.IsCompleted && !host.View.IsShowingLine && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(host.View.IsShowingLine, "出現一句台詞");
            yield return null;
            Assert.AreEqual(advance, Audio.RequestCount(Sounds.UiAdvance), "台詞出現時不響");
            Assert.IsTrue(host.View.Continue());
            while (!run.IsCompleted && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            Assert.AreEqual(advance + 1, Audio.RequestCount(Sounds.UiAdvance), "按了繼續：對話前進的聲音");
            session.End();
            Object.Destroy(host.gameObject);

            // 腳步：桌面的玩家往前走（真的走路的程式），每 0.8 公尺一步（1.6 m/s）；每一步是腳跟＋前腳掌兩個請求；停下來收一次腳，之後不響
            FirstPersonController player = Root.PlayerController;
            Assert.IsNotNull(player);
            FootstepAudio steps = Audio.GetComponent<FootstepAudio>();
            Transform body = Root.Rig.Body;
            // 從樓梯口（月台的出生點，面向月台）往前走
            var walk = new WalkForward();
            player.SetMotionInput(walk);
            Time.captureDeltaTime = Step;
            yield return Advance(0.3f);
            int stepRequests = Audio.RequestCount(Sounds.StepHard);
            int stepCount = steps.Steps;
            int settleCount = steps.Settles;
            Vector3 from = body.position;
            float walked = 0f;
            Vector3 last = from;
            for (int i = 0; i < 90; i++)
            {
                yield return null;
                Vector3 p = body.position;
                walked += new Vector2(p.x - last.x, p.z - last.z).magnitude;
                last = p;
            }
            int taken = steps.Steps - stepCount;
            Assert.Greater(walked, 2.5f, $"走了 {walked:F2} 公尺（3 秒 × 1.6 m/s，可能被牆擋住一點）");
            int expectedSteps = Mathf.FloorToInt((walked + FootstepAudio.StepLength * 0.5f) / FootstepAudio.StepLength);
            Assert.That(taken, Is.InRange(expectedSteps - 1, expectedSteps + 1), $"走了 {walked:F2} 公尺響了 {taken} 步（約每 {FootstepAudio.StepLength} 公尺一步）");
            // 走路中被擋住停下來的話也會收腳（steps.Settles）：一起算
            Assert.AreEqual(stepRequests + 2 * taken + (steps.Settles - settleCount), Audio.RequestCount(Sounds.StepHard),
                "每一步都是 step_hard 的兩個請求（腳跟、前腳掌；月台是硬地板）");
            Assert.AreEqual(GroundSurface.Hard, steps.LastSurface, "月台：磁磚、水泥");
            walk.Move = Vector2.zero;
            // 這一幀的 Update 已經走了最後一小段（腳步在 LateUpdate 才算）：等一幀再開始數
            yield return null;
            int settlesBeforeStop = steps.Settles;
            yield return Advance(0.6f);
            Assert.AreEqual(settlesBeforeStop + 1, steps.Settles, "停下來：另一隻腳跟上來收腳（一次）");
            int stopped = Audio.RequestCount(Sounds.StepHard);
            yield return Advance(1.5f);
            Assert.AreEqual(stopped, Audio.RequestCount(Sounds.StepHard), "收完腳之後不響");
            player.SetMotionInput(Root.Desktop);
        }

        // ---- 6. 服務本身：池的上限、循環不疊、淡入淡出、播放不配置記憶體 ----

        [UnityTest]
        public IEnumerator Service_PoolIsCapped_LoopsDontStack_FadesInAndOut_AndPlayingDoesNotAllocate()
        {
            // 單獨的服務（沒有遊戲）：只有這個測試的聲音
            LocationTestUtil.ClearScene();
            var bank = UnityEditorLoad<SoundBank>("Assets/Homebound/Content/Audio/SoundBank.asset");
            var audio = new GameObject("【自動測試】聲音").AddComponent<AudioService>();
            audio.Init(bank, null);
            Time.captureDeltaTime = 0.01f;

            // 開始播：至少 20 毫秒的淡入（播放的那一刻是 0）
            Assert.IsTrue(audio.Play(Sounds.UiAdvance));
            Assert.AreEqual(0f, audio.MaxIntendedVolume, 1e-6f, "開始播的那一刻音量是 0（淡入）");
            float played = Time.unscaledTime;
            while (Time.unscaledTime - played < 0.03f) yield return null;
            yield return null;
            float full = audio.MasterVolume * audio.GroupVolume(SoundGroup.Interface) * bank.Find(Sounds.UiAdvance).volume;
            Assert.AreEqual(full, audio.MaxIntendedVolume, full * 0.02f, "20 毫秒之後是原本的音量");
            Assert.AreEqual(0f, audio.MaxSourceVolume, "測試時實際音量是 0");

            // 循環：同一個 key 開兩次不會疊；淡入至少 0.3 秒；停止時淡出至少 0.3 秒
            yield return new WaitForSecondsRealtime(0.01f);
            Assert.IsTrue(audio.StartLoop("【自動測試】loop", Sounds.AmbTrainIdle));
            Assert.IsTrue(audio.StartLoop("【自動測試】loop", Sounds.AmbTrainIdle));
            Assert.AreEqual(1, audio.CountVoices(Sounds.AmbTrainIdle), "同一個 key 開兩次只有一層");
            var loops = new List<LoopStatus>();
            float t0 = Time.unscaledTime;
            while (Time.unscaledTime - t0 < 0.15f) yield return null;
            audio.GetActiveLoops(loops);
            float loopFull = audio.MasterVolume * audio.GroupVolume(SoundGroup.Ambience) * bank.Find(Sounds.AmbTrainIdle).volume;
            Assert.That(loops.Single().IntendedVolume, Is.InRange(loopFull * 0.2f, loopFull * 0.8f), "0.15 秒時還在淡入");
            while (Time.unscaledTime - t0 < 0.45f) yield return null;
            audio.GetActiveLoops(loops);
            Assert.AreEqual(loopFull, loops.Single().IntendedVolume, loopFull * 0.05f, "0.3 秒之後淡入完");
            audio.StopLoop("【自動測試】loop", 0f);
            Assert.IsFalse(audio.IsLoopPlaying("【自動測試】loop"), "停了（開始淡出）");
            float stopAt = Time.unscaledTime;
            while (Time.unscaledTime - stopAt < 0.15f) yield return null;
            Assert.AreEqual(1, audio.CountVoices(Sounds.AmbTrainIdle), "淡出至少 0.3 秒：0.15 秒時還在");
            while (Time.unscaledTime - stopAt < 0.4f) yield return null;
            Assert.AreEqual(0, audio.CountVoices(Sounds.AmbTrainIdle), "淡完收回池裡");

            // 池的上限：兩個循環＋20 個單次的，最多 16 個音源；循環不會被搶
            audio.StartLoop("【自動測試】a", Sounds.AmbTrainRun);
            audio.StartLoop("【自動測試】b", Sounds.AmbPlatform);
            for (int i = 0; i < 20; i++) audio.Play(i % 2 == 0 ? Sounds.DoorChime : Sounds.TrainDepart);
            Assert.AreEqual(AudioService.MaxVoices, audio.VoicesInUse, "最多 16 個音源");
            Assert.IsTrue(audio.IsLoopPlaying("【自動測試】a") && audio.IsLoopPlaying("【自動測試】b"), "循環沒有被搶走");
            Assert.AreEqual(AudioService.MaxVoices, Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include).Length, "音源的數量沒有變");

            // 播放不配置記憶體：用分析器的 GC.Alloc 記錄器數「一幀裡配置了幾次」（這個 Unity 的 Mono 不支援
            // GC.GetAllocatedBytesForCurrentThread，實測永遠是 0）。測試框架本身每一幀也會配置十幾次、而且每一幀不一樣，
            // 所以比「什麼都不做的三幀裡最多的」和「每一幀播 200 次＋SetLoop 200 次的三幀裡最多的」：播放如果每次都配置，會多出 200 以上。
            // 記錄器量不到東西時（先故意配置 100 次確認），記下來、不判定。
            for (int i = 0; i < 10; i++) audio.Play(Sounds.StepHard); // 先暖身
            UnityEngine.Profiling.Recorder recorder = UnityEngine.Profiling.Recorder.Get("GC.Alloc");
            recorder.FilterToCurrentThread();
            recorder.enabled = true;
            yield return null;
            yield return null;
            var junk = new List<object>();
            for (int i = 0; i < 100; i++) junk.Add(new object());
            yield return null;
            int sanity = recorder.sampleBlockCount;      // 故意配置 100 次的那一幀
            int idleMax = 0, playMax = 0;
            for (int frame = 0; frame < 3; frame++)
            {
                yield return null;
                idleMax = Mathf.Max(idleMax, recorder.sampleBlockCount); // 什麼都不做的一幀
            }
            for (int frame = 0; frame < 3; frame++)
            {
                for (int i = 0; i < 200; i++)
                {
                    audio.Play(Sounds.StepHard);
                    audio.SetLoop("【自動測試】a", 0.5f, 1.1f);
                }
                yield return null;
                playMax = Mathf.Max(playMax, recorder.sampleBlockCount); // 播 200 次的一幀
            }
            recorder.enabled = false;
            Debug.Log($"【自動測試】GC.Alloc 的次數：故意配置 100 次的一幀 {sanity}、什麼都不做的三幀最多 {idleMax}、每幀播 200 次＋SetLoop 200 次的三幀最多 {playMax}（{junk.Count}）");
            if (sanity < idleMax + 60) Debug.Log("【自動測試】這個環境的記錄器量不到配置，略過「播放不配置記憶體」的判定");
            else Assert.LessOrEqual(playMax, idleMax + 20, "播放不配置記憶體（每幀播 200 次，和什麼都不做的幀差不多；每次都配置的話會多 200 以上）");
            audio.StopAll();
            Object.Destroy(audio.gameObject);
        }

        static T UnityEditorLoad<T>(string path) where T : Object
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<T>(path);
#else
            return null;
#endif
        }
    }
}
