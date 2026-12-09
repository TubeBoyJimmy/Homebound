using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Runtime;
using Homebound.Runtime.Audio;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Menu;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Save;
using Homebound.Runtime.Settings;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 背景音樂和聲音系統的新規則（真的 Boot 場景，全程靜音：看 MusicDirector、AudioService 的記帳，不相信 isPlaying）。
    /// 曲目表用測試自己做的【自動測試】短檔（不依賴產生的 WAV 存在）。
    /// <list type="bullet">
    /// <item>地點 → 播放清單、2 秒交叉淡接、清單一樣不重頭播、電影院不放。</item>
    /// <item>一首播完隔 4–10 秒、下一首不重複；沒有檔的曲子跳過、不報錯。</item>
    /// <item>對話壓低 5 dB（0.4 秒）、暫停時音樂照樣播、淡接用不受時間縮放影響的時間。</item>
    /// <item>設定的音樂音量、靜音；聲音系統不動 AudioListener.volume。</item>
    /// <item>暫停：循環壓低、新的音效不播、介面照樣。標題畫面有音樂和選單的聲音。腳步左右腳輪流、不連續重複。</item>
    /// </list>
    /// </summary>
    public class MusicPlayTests
    {
        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        AudioService Audio => Root.Audio;
        MusicDirector Director => Root.Audio.GetComponent<MusicDirector>();
        string _savePath;
        readonly List<Object> _made = new List<Object>();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savePath = Path.Combine(Application.temporaryCachePath, "【自動測試】music_" + System.Guid.NewGuid().ToString("N") + ".json");
            SaveSlot.PathOverride = _savePath;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while ((Root == null || Root.Audio == null || CharacterActor.FindIncludingInactive(CharacterIds.Heroine) == null) && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            GamePause.ResetForSceneChange();
            Time.timeScale = 1f;
            Time.captureDeltaTime = 0f;
            if (File.Exists(_savePath)) File.Delete(_savePath);
            SaveSlot.PathOverride = null;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            GameSettings.Edit(SettingsCategory.Audio, s => s.ResetCategory(SettingsCategory.Audio));
            LocationTestUtil.DestroyAllLocations();
            foreach (Object o in _made) if (o != null) Object.Destroy(o);
            _made.Clear();
        }

        // ---- 測試用的曲目表：每個清單一兩首短檔（全是 0 的取樣；測試全程靜音，只看記帳）----

        AudioClip Clip(string name, float seconds)
        {
            AudioClip clip = AudioClip.Create("【自動測試】" + name, Mathf.RoundToInt(seconds * 11025), 1, 11025, false);
            _made.Add(clip);
            return clip;
        }

        MusicLibrary Library(float strollSeconds = 20f, bool withClips = true)
        {
            var lib = ScriptableObject.CreateInstance<MusicLibrary>();
            _made.Add(lib);
            void Add(string id, MusicPlaylist list, float seconds, bool loop = false) =>
                lib.tracks.Add(new MusicTrack { id = id, clip = withClips ? Clip(id, seconds) : null, playlist = list, seamlessLoop = loop, volume = 0.5f });
            Add("stroll_a", MusicPlaylist.Stroll, strollSeconds);
            Add("stroll_b", MusicPlaylist.Stroll, strollSeconds);
            Add("cafe_a", MusicPlaylist.Cafe, 20f);
            Add("cafe_b", MusicPlaylist.Cafe, 20f);
            Add("restaurant_a", MusicPlaylist.Restaurant, 20f);
            Add("aquarium_a", MusicPlaylist.Aquarium, 12f, true);
            return lib;
        }

        static IEnumerator Real(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        IEnumerator Enter(string locationId)
        {
            LocationDefinition d = Root.Content.FindLocation(locationId);
            Assert.IsNotNull(d, $"內容清單裡有 {locationId}");
            Assert.IsTrue(Root.Locations.TryEnter(d, LocationRoot.DefaultSpawnId, out string why), why);
            float deadline = Time.realtimeSinceStartup + 10f;
            yield return null;
            while (Root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(locationId, LocationRoot.Current.Id);
        }

        IEnumerator UseTestLibrary(MusicLibrary lib)
        {
            Director.UseLibrary(lib);
            yield return Real(2.4f); // 原本的曲子淡出、測試的開始
        }

        // ---- 1. 地點 → 清單、交叉淡接 ----

        [UnityTest]
        public IEnumerator Locations_PickThePlaylist_CrossfadeInTwoSeconds_SamePlaylistKeepsTheTrack_CinemaIsSilent()
        {
            yield return UseTestLibrary(Library());
            Assert.AreEqual(MusicPlaylist.Stroll, Director.CurrentPlaylist, "Boot 開在車廂：散步");
            string first = Director.CurrentTrackId;
            StringAssert.StartsWith("stroll_", first);
            int starts = Director.StartCount;

            yield return Enter("home_street");
            yield return Real(0.5f);
            Assert.AreEqual(first, Director.CurrentTrackId, "街道也是散步：同一首繼續，不重頭播");
            Assert.AreEqual(starts, Director.StartCount);

            yield return Enter("cafe");
            Assert.AreEqual(MusicPlaylist.Cafe, Director.CurrentPlaylist);
            StringAssert.StartsWith("cafe_", Director.CurrentTrackId, "換到咖啡廳的曲子");
            Assert.AreEqual(first, Director.FadingTrackId, "上一首在淡出（交叉淡接）");
            Assert.AreEqual(2, Audio.MusicVoicesInUse, "淡接的時候兩首一起");
            yield return Real(2.3f);
            Assert.IsNull(Director.FadingTrackId, "2 秒之後淡完");
            Assert.AreEqual(1, Audio.MusicVoicesInUse);

            yield return Enter("cinema");
            Assert.AreEqual(MusicPlaylist.None, Director.CurrentPlaylist, "電影院不放音樂");
            yield return Real(2.3f);
            Assert.IsNull(Director.CurrentTrackId);
            Assert.AreEqual(0, Audio.MusicVoicesInUse, "淡完、音源還回去");

            yield return Enter("aquarium");
            Assert.AreEqual("aquarium_a", Director.CurrentTrackId, "水族館");
            Assert.AreEqual(0f, Director.CurrentSourceVolume, "測試時實際的音量是 0");
        }

        // ---- 2. 播完、空白、不重複；沒有檔的跳過 ----

        [UnityTest]
        public IEnumerator TrackEnds_ThenAGapOf4To10Seconds_ThenADifferentTrack()
        {
            Director.UseLibrary(Library(strollSeconds: 1.0f));
            float deadline = Time.realtimeSinceStartup + 6f;
            while (Director.CurrentTrackId == null && Time.realtimeSinceStartup < deadline) yield return null;
            string first = Director.CurrentTrackId;
            Assert.IsNotNull(first, "開始播第一首");
            deadline = Time.realtimeSinceStartup + 4f;
            while (Director.CurrentTrackId != null && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNull(Director.CurrentTrackId, "1 秒的曲子播完了");
            float ended = Time.unscaledTime;
            float wait = Director.NextStartAt - ended;
            Assert.That(wait, Is.InRange(MusicDirector.GapMin - 0.1f, MusicDirector.GapMax), "隔 4–10 秒");
            deadline = Time.realtimeSinceStartup + 12f;
            while (Director.CurrentTrackId == null && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNotNull(Director.CurrentTrackId, "下一首開始了");
            Assert.AreNotEqual(first, Director.CurrentTrackId, "同一個清單不連續重複");
            Assert.That(Time.unscaledTime - ended, Is.InRange(MusicDirector.GapMin - 0.1f, MusicDirector.GapMax + 0.5f));
        }

        [UnityTest]
        public IEnumerator MissingClips_AreSkipped_Silently()
        {
            yield return UseTestLibrary(Library(withClips: false));
            Assert.IsNull(Director.CurrentTrackId, "一首都沒有檔：安靜");
            Assert.AreEqual(0, Audio.MusicVoicesInUse);
            yield return Enter("cafe");
            yield return Real(0.5f);
            Assert.IsNull(Director.CurrentTrackId);
            StringAssert.Contains("還沒產生", Director.Describe(), "除錯面板看得到");
            LogAssert.NoUnexpectedReceived();
        }

        // ---- 3. 壓低、暫停 ----

        [UnityTest]
        public IEnumerator Dialogue_DucksFiveDb_InFourTenthsOfASecond_AndComesBack()
        {
            yield return Enter("home_street"); // 不在行駛的車廂裡（那裡音樂本來就再低 3 dB）
            yield return UseTestLibrary(Library());
            bool talking = false;
            Director.DialogueActive = () => talking;
            yield return Real(0.2f);
            float before = Director.CurrentVolume;
            Assert.Greater(before, 0.01f, "有在播（靜音前的音量）");
            talking = true;
            yield return Real(0.5f);
            Assert.AreEqual(MusicDirector.DialogueDuckDb, Director.DuckDb, 0.2f, "對話：壓低 5 dB");
            Assert.AreEqual(before * Mathf.Pow(10f, -5f / 20f), Director.CurrentVolume, before * 0.05f);
            talking = false;
            yield return Real(0.5f);
            Assert.AreEqual(0f, Director.DuckDb, 0.2f, "對話結束：回來");
            Assert.AreEqual(before, Director.CurrentVolume, before * 0.05f);
        }

        [UnityTest]
        public IEnumerator Paused_MusicKeepsPlaying_AndCrossfadesWithTimeScaleZero()
        {
            yield return Enter("home_street");
            yield return UseTestLibrary(Library());
            string strolling = Director.CurrentTrackId;
            GamePause.Pause();
            Assert.AreEqual(0f, Time.timeScale);
            yield return Real(0.5f);
            Assert.AreEqual(strolling, Director.CurrentTrackId, "暫停選單開著：音樂照樣播");
            Assert.AreEqual(MusicDirector.PausedDuckDb, Director.DuckDb, 0.3f, "低一點");
            Director.ForcedPlaylist = MusicPlaylist.Cafe;
            yield return Real(2.4f);
            Assert.AreEqual(MusicPlaylist.Cafe, Director.CurrentPlaylist);
            StringAssert.StartsWith("cafe_", Director.CurrentTrackId);
            Assert.IsNull(Director.FadingTrackId, "時間停住（timeScale 0）時淡接照樣走完");
            GamePause.Resume();
        }

        [UnityTest]
        public IEnumerator Pause_DucksLoops_BlocksNewEffects_InterfaceStillPlays()
        {
            yield return Real(1.0f);
            Assert.Greater(Audio.ActiveLoopCount, 0, "沙盒的車廂：行駛聲在播");
            GamePause.Pause();
            yield return Real(0.45f);
            Assert.AreEqual(AudioService.PausedLoopLevel, Audio.PauseLevel, 0.02f, "循環壓低");
            int chime = Audio.RequestCount(Sounds.DoorChime);
            Assert.IsFalse(Audio.Play(Sounds.DoorChime), "暫停時新的音效不播");
            Assert.AreEqual(chime + 1, Audio.RequestCount(Sounds.DoorChime), "照樣記帳");
            Assert.IsTrue(Audio.Play(Sounds.UiChoice), "介面的聲音照樣");
            GamePause.Resume();
            yield return Real(0.65f);
            Assert.AreEqual(1f, Audio.PauseLevel, 0.01f, "關上之後恢復");
            Assert.IsTrue(Audio.Play(Sounds.DoorChime));
        }

        // ---- 4. 設定 ----

        [UnityTest]
        public IEnumerator Settings_MusicVolumeAndMute_ScaleTheMusic_AudioListenerIsNotTouched()
        {
            yield return Enter("home_street");
            yield return UseTestLibrary(Library());
            float listener = AudioListener.volume;
            float full = Director.CurrentVolume;
            Assert.Greater(full, 0f);
            Assert.AreEqual(AudioService.DefaultMasterVolume * AudioService.DefaultMusicVolume * 0.5f, full, full * 0.03f,
                "預設：總音量 × 音樂的群組 × 曲子的音量（保守）");
            GameSettings.Edit(SettingsCategory.Audio, s => s.musicVolume = 30);
            yield return null;
            yield return null;
            Assert.AreEqual(full * 0.5f, Director.CurrentVolume, full * 0.03f, "音樂 60 → 30：小一半");
            GameSettings.Edit(SettingsCategory.Audio, s => s.ambienceVolume = 40);
            Assert.AreEqual(AudioService.DefaultAmbienceVolume * 0.5f, Audio.GroupVolume(SoundGroup.Ambience), 1e-4f, "環境聲 80 → 40");
            GameSettings.Edit(SettingsCategory.Audio, s => s.muted = true);
            yield return null;
            yield return null;
            Assert.AreEqual(0f, Director.CurrentVolume, "靜音");
            Assert.AreEqual(0f, Audio.GroupVolume(SoundGroup.Effects));
            Assert.AreEqual(listener, AudioListener.volume, "聲音系統不動 AudioListener.volume（總音量和靜音由設定放在那裡）");
            Assert.AreEqual(0f, Director.CurrentSourceVolume, "測試時實際的音量是 0");
        }

        // ---- 5. 音源池、腳步 ----

        [UnityTest]
        public IEnumerator MusicVoices_AreNeverStolen_AndDoNotCountAsEffects()
        {
            yield return UseTestLibrary(Library());
            Assert.AreEqual(1, Audio.MusicVoicesInUse);
            for (int i = 0; i < 24; i++) Audio.Play(i % 2 == 0 ? Sounds.DoorChime : Sounds.TrainDepart);
            yield return null;
            Assert.AreEqual(1, Audio.MusicVoicesInUse, "效果音很多的時候音樂不會被搶走");
            Assert.LessOrEqual(Audio.VoicesInUse, AudioService.MaxVoices - 1, "音樂借走的那一個不算在效果音裡");
            Assert.IsNotNull(Director.CurrentTrackId);
            Assert.AreEqual(AudioService.MaxVoices, Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include).Length, "音源的總數照樣是池的大小");
        }

        [UnityTest]
        public IEnumerator Footsteps_AlternateFeet_AndNeverRepeatTheSameVariant()
        {
            yield return null;
            // 2026-12-10 聲音第三輪：每一種地面 16 個檔，變化編號 % 4：0 左腳跟（檔名 1、5、9、13）、1 右腳跟（2、6、10、14）、2 前腳掌、3 收腳
            var left = new HashSet<string> { "step_hard_1", "step_hard_5", "step_hard_9", "step_hard_13" };
            var right = new HashSet<string> { "step_hard_2", "step_hard_6", "step_hard_10", "step_hard_14" };
            string last = null;
            for (int i = 0; i < 20; i++)
            {
                Assert.IsTrue(Audio.PlayVariant(Sounds.StepHard, 0, 4, 0.9f, 1.02f));
                string name = Audio.LastClip(Sounds.StepHard).name;
                Assert.IsTrue(left.Contains(name), $"左腳跟只用 1、5、9、13（{name}）");
                Assert.AreNotEqual(last, name, "同一隻腳不連續兩次同一個");
                last = name;
            }
            for (int i = 0; i < 10; i++)
            {
                Audio.PlayVariant(Sounds.StepHard, 1, 4);
                Assert.IsTrue(right.Contains(Audio.LastClip(Sounds.StepHard).name), "右腳跟只用 2、6、10、14");
            }
            Assert.AreEqual(FootstepAudio.StepLength, FootstepAudio.StrideFor(FootstepAudio.WalkSpeed), 1e-4f, "走路的速度：一步 0.8 公尺");
            Assert.Less(FootstepAudio.StrideFor(1.0f), FootstepAudio.StepLength, "走得慢：步伐小（間隔長）");
            Assert.Greater(FootstepAudio.StrideFor(3.0f), FootstepAudio.StepLength, "走得快：步伐大");
            Assert.Less(3.0f / FootstepAudio.StrideFor(3.0f), 1.0f / FootstepAudio.StrideFor(1.0f) * 3.5f);
            Assert.Greater(3.0f / FootstepAudio.StrideFor(3.0f), 1.0f / FootstepAudio.StrideFor(1.0f), "快的時候每秒的步數多（間隔短）");
        }

        // ---- 6. 標題畫面 ----

        [UnityTest]
        public IEnumerator Title_PlaysTheStrollPlaylist_AndTheMenuMakesInterfaceSounds()
        {
            MenuTestUtil.UseTempFiles(withSave: false);
            try
            {
                yield return MenuTestUtil.LoadTitle();
                AudioService audio = AudioService.Current;
                Assert.IsNotNull(audio, "標題畫面也有聲音服務");
                Assert.AreEqual(SceneManager.GetActiveScene(), audio.gameObject.scene, "在標題場景裡（換場景時一起刪掉）");
                MusicDirector music = audio.GetComponent<MusicDirector>();
                Assert.AreEqual(MusicPlaylist.Stroll, music.ForcedPlaylist, "標題畫面放散步");
                yield return null;
                Assert.AreEqual(MusicPlaylist.Stroll, music.CurrentPlaylist);
                int advance = audio.RequestCount(Sounds.UiAdvance), choice = audio.RequestCount(Sounds.UiChoice);
                Assert.AreEqual("start", TitleRoot.Current.Controller.Current.FocusedItem.Id);
                yield return MenuTestUtil.Press(MenuCommand.Down);
                Assert.AreEqual(advance + 1, audio.RequestCount(Sounds.UiAdvance), "移動：一下短音");
                yield return MenuTestUtil.Frames(4); // 移動的短音最多每 45 毫秒一下
                yield return MenuTestUtil.Press(MenuCommand.Down);
                Assert.AreEqual("settings", TitleRoot.Current.Controller.Current.FocusedItem.Id);
                yield return MenuTestUtil.Press(MenuCommand.Confirm);
                Assert.AreEqual(choice + 1, audio.RequestCount(Sounds.UiChoice), "確認：選項的短音");
                int beforeBack = audio.RequestCount(Sounds.UiAdvance);
                yield return MenuTestUtil.Press(MenuCommand.Back);
                Assert.AreEqual(beforeBack + 1, audio.RequestCount(Sounds.UiAdvance), "返回：低一點的同一個短音");
                Assert.AreEqual(0f, audio.MaxSourceVolume, "測試時實際的音量是 0");
            }
            finally
            {
                MenuTestUtil.Cleanup();
            }
        }
    }
}
