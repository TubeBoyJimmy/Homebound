using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Audio;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Player;
using Homebound.Runtime.Save;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 聲音第三輪（2026-12-10）：地點的環境聲（咖啡廳、餐廳的交談聲跟著人數、電影院的配樂跟著銀幕的氣氛、從銀幕後面來）、
    /// 腳步（照地面選那一組、左右腳輪流、腳跟＋前腳掌、從腳的位置來、停下來收腳）、坐下站起、每個地點的殘響、3D 的聲音經過殘響和距離的低通。
    /// 真的 Boot 場景、全程靜音（看 AudioService 的記帳和狀態，不相信 isPlaying）。
    /// 地點的環境聲用測試自己做的【自動測試】聲音表（同樣的設定、每個檔都是很短的空檔）：不依賴不進版本控制的長循環已經產生。
    /// </summary>
    public class AudioPlacePlayTests
    {
        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        AudioService Audio => Root.Audio;
        string _savePath;
        readonly List<Object> _made = new List<Object>();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savePath = Path.Combine(Application.temporaryCachePath, "【自動測試】audio3_" + System.Guid.NewGuid().ToString("N") + ".json");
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
            Time.captureDeltaTime = 0f;
            Time.timeScale = 1f;
            if (File.Exists(_savePath)) File.Delete(_savePath);
            SaveSlot.PathOverride = null;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            LocationTestUtil.DestroyAllLocations();
            foreach (Object o in _made) if (o != null) Object.Destroy(o);
            _made.Clear();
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
            yield return null;
        }

        /// <summary>
        /// 測試用的聲音服務：同一份聲音表的設定（循環、3D、群組、屬不屬於地點），每個檔換成很短的空檔（【自動測試】），
        /// 加上地點的環境聲（PlaceAmbience）。和遊戲本身的聲音服務分開，不依賴長循環的檔已經產生。
        /// </summary>
        (AudioService audio, PlaceAmbience place) TestAudio()
        {
            var bank = ScriptableObject.CreateInstance<SoundBank>();
            _made.Add(bank);
            foreach (SoundEntry e in Audio.Bank.entries)
            {
                var copy = new SoundEntry
                {
                    id = e.id, order = e.order, volume = e.volume, pitchMin = e.pitchMin, pitchMax = e.pitchMax, loop = e.loop, spatial = e.spatial,
                    minDistance = e.minDistance, maxDistance = e.maxDistance, group = e.group, followsLocation = e.followsLocation, untracked = e.untracked,
                };
                for (int c = 0; c < Mathf.Max(1, e.clips.Count); c++)
                {
                    AudioClip clip = AudioClip.Create($"【自動測試】{e.id}_{c + 1}", 11025, 1, 11025, false);
                    _made.Add(clip);
                    copy.clips.Add(clip);
                }
                bank.entries.Add(copy);
            }
            bank.RebuildIndex();
            var go = new GameObject("【自動測試】地點的環境聲");
            _made.Add(go);
            AudioService audio = go.AddComponent<AudioService>();
            audio.Init(bank, Root.Locations);
            PlaceAmbience place = go.AddComponent<PlaceAmbience>();
            place.Init(Root, audio);
            return (audio, place);
        }

        // ---- 1. 咖啡廳、餐廳：底噪一直在、交談聲跟著人數；離開就停 ----

        [UnityTest]
        public IEnumerator CafeAndRestaurant_RoomToneAlways_ChatterFollowsThePeople_DucksForDialogue_StopsWhenLeaving()
        {
            (AudioService audio, PlaceAmbience place) = TestAudio();
            int people = 0;
            bool talking = false;
            place.PeopleOverride = () => people;
            place.DialogueActive = () => talking;

            yield return Enter(CafeSpec.LocationId);
            yield return Real(0.2f);
            Assert.AreEqual(Sounds.AmbCafeRoom, audio.LoopSoundId(PlaceAmbience.RoomKey), "咖啡廳：沒有人時也有底噪（空調、冰箱）");
            Assert.IsFalse(audio.IsLoopPlaying(PlaceAmbience.NearKey), "沒有人：沒有交談聲");
            Assert.IsFalse(audio.IsLoopPlaying(PlaceAmbience.FarKey));
            Assert.Greater(place.Capacity, 5, "數得到這個地點的座位");

            people = 3;
            yield return Real(0.2f);
            PlaceAmbience.ChatterLevels(3, place.Capacity, out float near3, out float far3);
            Assert.AreEqual(Sounds.AmbCafeChatter, audio.LoopSoundId(PlaceAmbience.NearKey), "三個人：近的兩桌的交談聲");
            Assert.AreEqual(near3, audio.LoopVolume(PlaceAmbience.NearKey), 1e-3f, "音量照人數");
            Assert.AreEqual(0f, far3);
            Assert.IsFalse(audio.IsLoopPlaying(PlaceAmbience.FarKey), "三個人：還沒有遠的那層");

            people = place.Capacity * 2 / 3;
            yield return Real(0.2f);
            PlaceAmbience.ChatterLevels(people, place.Capacity, out float nearMany, out float farMany);
            Assert.AreEqual(Sounds.AmbCafeCrowd, audio.LoopSoundId(PlaceAmbience.FarKey), "人多：遠的那層也有了");
            Assert.Greater(audio.LoopVolume(PlaceAmbience.NearKey), near3, "人越多越大聲");
            Assert.AreEqual(farMany, audio.LoopVolume(PlaceAmbience.FarKey), 1e-3f);

            // 對話：照背景音樂的規則壓低 5 dB
            talking = true;
            yield return Real(0.6f);
            Assert.AreEqual(MusicDirector.DialogueDuckDb, place.DuckDb, 0.2f, "對話進行中：壓低");
            Assert.AreEqual(nearMany * Mathf.Pow(10f, MusicDirector.DialogueDuckDb / 20f), audio.LoopVolume(PlaceAmbience.NearKey), 0.02f);
            talking = false;
            yield return Real(0.6f);
            Assert.AreEqual(0f, place.DuckDb, 0.2f, "對話結束：回來");

            // 人走光：交談聲淡出、底噪留著
            people = 0;
            yield return Real(0.2f);
            Assert.IsFalse(audio.IsLoopPlaying(PlaceAmbience.NearKey), "人走光：交談聲停了");
            Assert.IsTrue(audio.IsLoopPlaying(PlaceAmbience.RoomKey), "底噪還在");

            // 餐廳：另一組
            people = 6;
            yield return Enter(RestaurantSpec.LocationId);
            yield return Real(0.3f);
            Assert.AreEqual(Sounds.AmbRestaurantRoom, audio.LoopSoundId(PlaceAmbience.RoomKey), "餐廳的底噪（抽油煙機）");
            Assert.AreEqual(Sounds.AmbRestaurantChatter, audio.LoopSoundId(PlaceAmbience.NearKey), "餐廳的交談聲");
            Assert.AreEqual(1, audio.CountVoices(Sounds.AmbRestaurantRoom), "底噪不會疊兩層");

            // 水族館：水循環和氣泡的底（第一個「有餘力再做」的地點）
            yield return Enter(AquariumSpec.LocationId);
            yield return Real(0.3f);
            Assert.AreEqual(Sounds.AmbAquarium, audio.LoopSoundId(PlaceAmbience.RoomKey), "水族館：水循環的低鳴、隔著玻璃的氣泡");
            Assert.IsFalse(audio.IsLoopPlaying(PlaceAmbience.NearKey), "水族館沒有交談聲");

            // 離開：地點的循環都停了
            yield return Enter(CommuteLoop.StreetId);
            float deadline = Time.realtimeSinceStartup + 2f;
            while (audio.VoicesInUse > 0 && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(0, audio.ActiveLoopCount, "換到街道：咖啡廳、餐廳的循環都停了");
            Assert.AreEqual(0, audio.VoicesInUse, "音源都收回池裡了");
            Assert.AreEqual(0f, audio.MaxSourceVolume, "測試時實際的音量是 0");
        }

        // ---- 2. 電影院：銀幕後面左右兩個喇叭、跟著氣氛換 ----

        [UnityTest]
        public IEnumerator Cinema_ScoreFromBehindTheScreen_LeftAndRight_CrossfadesWhenTheMoodChanges()
        {
            (AudioService audio, PlaceAmbience place) = TestAudio();
            yield return Enter(CinemaSpec.LocationId);
            yield return Real(0.2f);
            CinemaScreen screen = LocationRoot.Current.GetComponentInChildren<CinemaScreen>(true);
            Assert.IsNotNull(screen, "電影院有銀幕");
            Transform frame = LocationRoot.Current.transform;
            Vector3 left = frame.InverseTransformPoint(place.LeftSpeaker.position), right = frame.InverseTransformPoint(place.RightSpeaker.position);
            Assert.AreEqual(-PlaceAmbience.SpeakerSpread * CinemaSpec.ScreenWidth, left.x, 0.01f, "左喇叭：銀幕的左邊");
            Assert.AreEqual(PlaceAmbience.SpeakerSpread * CinemaSpec.ScreenWidth, right.x, 0.01f, "右喇叭：銀幕的右邊");
            Assert.AreEqual(CinemaSpec.ScreenCenterY, left.y, 0.01f, "銀幕中心的高度");
            Assert.That(left.z, Is.InRange(CinemaSpec.ScreenZ, CinemaSpec.Depth), "在銀幕後面、前牆前面");

            (string l, string r) = PlaceAmbience.CinemaSounds(screen.Mood);
            Assert.AreEqual(l, audio.LoopSoundId(PlaceAmbience.CinemaKeys[0]), "左喇叭放這個氣氛的左聲道");
            Assert.AreEqual(r, audio.LoopSoundId(PlaceAmbience.CinemaKeys[1]), "右喇叭放右聲道");
            Assert.AreEqual(screen.Mood, place.CinemaMood);
            // 3D、從喇叭的位置、經過電影院的殘響
            AudioSource voice = audio.GetComponentsInChildren<AudioSource>().First(s => s.clip != null && s.clip.name.StartsWith("【自動測試】" + l));
            Assert.AreEqual(1f, voice.spatialBlend, "3D");
            Assert.IsFalse(voice.bypassListenerEffects, "經過地點的殘響");
            Assert.Less(Vector3.Distance(voice.transform.position, place.LeftSpeaker.position), 0.01f, "在左喇叭的位置");
            Assert.AreEqual(MusicPlaylist.None, Audio.GetComponent<MusicDirector>().CurrentPlaylist, "電影院照舊不放背景音樂");

            // 換到另一種氣氛的段落：配樂交叉淡接
            int other = System.Array.FindIndex(CinemaReel.Segments, seg => seg.Mood != screen.Mood);
            Assert.GreaterOrEqual(other, 0, "片子裡有別的氣氛");
            CinemaMood before = screen.Mood;
            screen.JumpTo(other);
            yield return null;
            yield return null;
            Assert.AreNotEqual(before, place.CinemaMood, "配樂跟著換了");
            (string l2, string r2) = PlaceAmbience.CinemaSounds(place.CinemaMood);
            Assert.AreEqual(l2, audio.LoopSoundId(PlaceAmbience.CinemaKeys[2]), "新的在另一個位置開始");
            Assert.AreEqual(r2, audio.LoopSoundId(PlaceAmbience.CinemaKeys[3]));
            Assert.IsTrue(audio.IsLoopPlaying(PlaceAmbience.CinemaKeys[0]), "舊的還在淡出（交叉淡接）");
            yield return Real(PlaceAmbience.CinemaCrossfadeSeconds * 0.5f);
            float mid = audio.LoopVolume(PlaceAmbience.CinemaKeys[2]);
            Assert.That(mid, Is.InRange(0.3f, 0.95f), $"一半的時候新的還在淡入（{mid:F2}）");
            yield return Real(PlaceAmbience.CinemaCrossfadeSeconds * 0.5f + 0.6f);
            Assert.IsFalse(audio.IsLoopPlaying(PlaceAmbience.CinemaKeys[0]), $"{PlaceAmbience.CinemaCrossfadeSeconds} 秒之後舊的停了");
            Assert.AreEqual(1f, audio.LoopVolume(PlaceAmbience.CinemaKeys[2]), 0.02f, "新的全音量");
        }

        // ---- 3. 腳步：地面、左右、腳跟＋前腳掌、腳的位置、停下來收腳 ----

        sealed class WalkForward : IPlayerMotionInput
        {
            public Vector2 Move { get; set; } = new Vector2(0f, 1f);
            public Vector2 Look => Vector2.zero;
        }

        [UnityTest]
        public IEnumerator Footsteps_PickTheFloor_AlternateFeet_HeelThenToe_FromTheFeet_AndSettleWhenStopping()
        {
            FootstepAudio steps = Audio.GetComponent<FootstepAudio>();
            FirstPersonController player = Root.PlayerController;
            Assert.IsNotNull(player);
            var walk = new WalkForward();

            foreach ((string location, GroundSurface floor) in new[] { (CafeSpec.LocationId, GroundSurface.Wood), (CinemaSpec.LocationId, GroundSurface.Carpet) })
            {
                yield return Enter(location);
                string id = GroundSurfaces.StepSound(floor);
                int requests = Audio.RequestCount(id), heels = steps.Steps, settles = steps.Settles;
                bool firstRight = steps.NextIsRight;
                player.SetMotionInput(walk);
                walk.Move = new Vector2(0f, 1f);
                var feet = new List<bool>();
                int lastSteps = steps.Steps;
                float until = Time.realtimeSinceStartup + 2.2f;
                while (Time.realtimeSinceStartup < until)
                {
                    yield return null;
                    if (steps.Steps != lastSteps)
                    {
                        lastSteps = steps.Steps;
                        feet.Add(!steps.NextIsRight); // 剛響的那一步是哪一隻腳
                        // 從腳的位置來：鏡頭（眼睛）的正下方、地板的高度，偏左或偏右
                        Vector3 cam = Root.Rig.Camera.transform.position;
                        Vector3 at = steps.LastStepPosition;
                        Assert.AreEqual(Root.Rig.Body.position.y, at.y, 0.01f, "腳步在地板的高度");
                        Assert.That(cam.y - at.y, Is.InRange(1.3f, 1.7f), "聽者下方約 1.5 公尺");
                        Assert.Less(new Vector2(cam.x - at.x, cam.z - at.z).magnitude, 0.4f, "在頭的正下方附近（偏一點點）");
                    }
                    if (Root.Locations.IsTransitioning) break;
                }
                int taken = steps.Steps - heels;
                Assert.GreaterOrEqual(taken, 2, $"{location}：走了幾步（{taken}）");
                Assert.AreEqual(floor, steps.LastSurface, $"{location}：{GroundSurfaces.Name(floor)}");
                Assert.AreEqual(requests + 2 * taken + (steps.Settles - settles), Audio.RequestCount(id), $"{location}：每一步是 {id} 的腳跟＋前腳掌");
                for (int i = 1; i < feet.Count; i++) Assert.AreNotEqual(feet[i - 1], feet[i], "左右腳輪流");
                Assert.AreEqual(FootstepAudio.HeelToToe(FootstepAudio.WalkSpeed), steps.LastHeelToToe, 0.01f, "前腳掌照速度排在腳跟之後");
                // 最近一步的音源：3D、經過殘響、有距離的低通
                AudioSource voice = Audio.GetComponentsInChildren<AudioSource>().FirstOrDefault(s => s.clip != null && s.clip.name.StartsWith(id + "_"));
                Assert.IsNotNull(voice, "腳步用的是池裡的音源");
                Assert.AreEqual(1f, voice.spatialBlend, "腳步是 3D 的");
                Assert.IsFalse(voice.bypassListenerEffects, "腳步經過地點的殘響");
                Assert.IsTrue(voice.GetComponent<AudioLowPassFilter>().enabled, "3D 的聲音有距離的低通");
                // 停下來：收一次腳，之後不響
                walk.Move = Vector2.zero;
                int settlesBefore = steps.Settles;
                yield return Real(0.6f);
                Assert.AreEqual(settlesBefore + 1, steps.Settles, $"{location}：停下來時另一隻腳跟上來收腳");
                int after = Audio.RequestCount(id);
                yield return Real(0.8f);
                Assert.AreEqual(after, Audio.RequestCount(id), "收完腳之後不響");
            }
            player.SetMotionInput(Root.Desktop);
        }

        // ---- 4. 坐下、站起來 ----

        [UnityTest]
        public IEnumerator SitAndStand_MakeAClothAndSeatSound_AtTheSeat()
        {
            yield return Enter(CafeSpec.LocationId);
            FootstepAudio steps = Audio.GetComponent<FootstepAudio>();
            Vector3 heroine = CharacterActor.FindIncludingInactive(CharacterIds.Heroine).transform.position;
            SeatSpot seat = LocationRoot.Current.GetComponentsInChildren<SeatSpot>()
                .Where(s => !s.IsOccupied && s.CanSit(out _) && Vector3.Distance(s.SitPosition, heroine) > 2f)
                .OrderBy(s => Vector3.Distance(s.SitPosition, Root.Rig.Body.position)).FirstOrDefault();
            Assert.IsNotNull(seat, "咖啡廳有空的座位");
            int sits = Audio.RequestCount(Sounds.SeatSit), stands = Audio.RequestCount(Sounds.SeatStand), sounds = steps.SeatSounds;
            Assert.IsTrue(Root.Router.Submit(Intent.Sit(seat)).Accepted, "坐下");
            yield return null;
            Assert.AreEqual(sits + 1, Audio.RequestCount(Sounds.SeatSit), "坐下：一聲衣服和椅子的輕響");
            Assert.IsTrue(Audio.TryGetLastRequest(Sounds.SeatSit, out SoundRequest sit));
            Assert.AreEqual(SoundRequestKind.PlayAt, sit.Kind, "在座位的位置（3D）");
            yield return Real(0.3f);
            Assert.IsTrue(Root.Router.Submit(Intent.Stand()).Accepted, "站起來");
            yield return null;
            Assert.AreEqual(stands + 1, Audio.RequestCount(Sounds.SeatStand), "站起來：一聲");
            Assert.AreEqual(sounds + 2, steps.SeatSounds);
            Assert.IsFalse(GroundSurfaces.SoftSeats(CafeSpec.LocationId), "咖啡廳是硬的椅子");
            Assert.IsTrue(GroundSurfaces.SoftSeats(CommuteLoop.CarId), "電車是軟的長椅");
        }

        // ---- 5. 每個地點的殘響 ----

        [UnityTest]
        public IEnumerator RoomReverb_OnTheListener_FollowsTheLocation_AndGlides()
        {
            RoomAcoustics room = Audio.GetComponent<RoomAcoustics>();
            Assert.IsNotNull(room, "聲音服務有地點的殘響");
            yield return Real(0.4f);
            AudioListener listener = Root.Rig.Camera.GetComponent<AudioListener>();
            Assert.IsNotNull(room.Filter, "殘響掛上去了");
            Assert.AreSame(listener.gameObject, room.Filter.gameObject, "掛在現在的聽者上");
            Assert.AreEqual(AudioReverbPreset.User, room.Filter.reverbPreset);
            Assert.AreEqual(LocationRoot.Current.Id, room.Target.Id, "目標是現在的地點（開機在車廂）");

            foreach (string id in new[] { CinemaSpec.LocationId, AquariumSpec.LocationId, CommuteLoop.StreetId, CommuteLoop.ElevatorId })
            {
                yield return Enter(id);
                RoomPreset want = RoomAcoustics.For(id);
                Assert.AreEqual(id, room.Target.Id, $"{id}：目標換了");
                float deadline = Time.realtimeSinceStartup + 3f;
                while ((Mathf.Abs(room.CurrentDecayTime - want.DecayTime) > 0.01f || Mathf.Abs(room.CurrentReverbLevel - want.Reverb) > 10f)
                       && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.AreEqual(want.DecayTime, room.CurrentDecayTime, 0.02f, $"{id}：殘響時間滑到 {want.DecayTime} 秒（{want.Name}）");
                yield return null;
                Assert.AreEqual(want.DecayTime, room.Filter.decayTime, 0.03f, $"{id}：聽者上的殘響真的設了");
                Assert.AreEqual(want.Reverb, room.Filter.reverbLevel, 30f, $"{id}：殘響的大小");
            }
            Assert.AreEqual(1, listener.GetComponents<AudioReverbFilter>().Length, "聽者上只有一個殘響");
        }

        [UnityTest]
        public IEnumerator Voices_3DThroughTheRoom_2DBypass_FarSoundsAreDarker_MusicBypasses()
        {
            yield return Enter(CommuteLoop.PlatformId);
            Vector3 cam = Root.Rig.Camera.transform.position;
            Assert.IsTrue(Audio.PlayAt(Sounds.DoorOpen, cam + Vector3.forward * 12f));
            Assert.IsTrue(Audio.Play(Sounds.UiChoice));
            yield return null;
            AudioSource[] voices = Audio.GetComponentsInChildren<AudioSource>();
            AudioSource door = voices.First(s => s.clip != null && s.clip.name == Sounds.DoorOpen);
            AudioSource ui = voices.First(s => s.clip != null && s.clip.name == Sounds.UiChoice);
            Assert.AreEqual(1f, door.spatialBlend);
            Assert.IsFalse(door.bypassListenerEffects, "門（3D）經過月台的殘響");
            AudioLowPassFilter lp = door.GetComponent<AudioLowPassFilter>();
            Assert.IsTrue(lp.enabled, "3D：有距離的低通");
            float at12 = lp.customCutoffCurve.Evaluate(12f / door.maxDistance) * 22000f;
            Assert.AreEqual(AudioService.DistanceCutoff(12f), at12, 300f, "12 公尺的截止頻率照 DistanceCutoff");
            Assert.Less(at12, 15000f, "12 公尺：高頻少了");
            Assert.AreEqual(0f, ui.spatialBlend);
            Assert.IsTrue(ui.bypassListenerEffects, "介面（2D）不經過殘響");
            Assert.IsFalse(ui.GetComponent<AudioLowPassFilter>().enabled, "2D：沒有距離的低通");
            AudioSource bed = voices.FirstOrDefault(s => s.clip != null && s.clip.name == Sounds.AmbPlatform);
            if (bed != null) Assert.IsTrue(bed.bypassListenerEffects, "月台的環境底（2D，自己帶著空間）不再經過一次殘響");
            Assert.AreEqual(0f, Audio.MaxSourceVolume, "測試時實際的音量是 0");
        }
    }
}
