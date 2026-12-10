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
using Homebound.Runtime.Commute;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Player;
using Homebound.Runtime.Save;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 聲音第四輪（2026-12-10）：五個新去處的聲音——進去之後該有的循環在播、有位置的聲音在對的位置（用 Spec 的常數算）、
    /// 海浪和畫面的浪對時間（差太多會交叉淡接回來）、走進松林海遠而悶、搭上摩天輪外面的聲音隨著高度變小變悶、進拍貼機外面的聲音變小、
    /// 書店角比較安靜、偶爾響一下的聲音有響、離開就停、全程靜音；每個去處走一走時音源池最多用了幾個。
    /// 真的 Boot 場景；地點的環境聲用測試自己做的【自動測試】聲音表（同樣的設定、每個檔是很短的空檔：海浪的是 9 秒），不依賴長循環的檔已經產生。
    /// </summary>
    public class AudioVenuePlayTests
    {
        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        AudioService Audio => Root.Audio;
        string _savePath;
        readonly List<Object> _made = new List<Object>();

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savePath = Path.Combine(Application.temporaryCachePath, "【自動測試】audio4_" + System.Guid.NewGuid().ToString("N") + ".json");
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

        IEnumerator Enter(string locationId, string spawn = LocationRoot.DefaultSpawnId)
        {
            LocationDefinition d = Root.Content.FindLocation(locationId);
            Assert.IsNotNull(d, $"內容清單裡有 {locationId}");
            Assert.IsTrue(Root.Locations.TryEnter(d, spawn, out string why), why);
            float deadline = Time.realtimeSinceStartup + 10f;
            yield return null;
            while (Root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(locationId, LocationRoot.Current.Id);
            yield return null;
        }

        static Vector3 World(Vector3 local) => LocationRoot.Current.transform.TransformPoint(local);

        /// <summary>
        /// 測試用的聲音服務：同一份聲音表的設定，每個檔換成很短的空檔（【自動測試】；海浪的是 9 秒，對時間才量得出來），加上五個去處的聲音（OutingAmbience）。
        /// </summary>
        (AudioService audio, OutingAmbience outing) TestAudio()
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
                bool wave = OutingAmbience.WaveSounds.Contains(e.id);
                for (int c = 0; c < Mathf.Max(1, e.clips.Count); c++)
                {
                    AudioClip clip = AudioClip.Create($"【自動測試】{e.id}_{c + 1}", wave ? 9 * 11025 : 11025, 1, 11025, false);
                    _made.Add(clip);
                    copy.clips.Add(clip);
                }
                bank.entries.Add(copy);
            }
            bank.RebuildIndex();
            var go = new GameObject("【自動測試】去處的聲音");
            _made.Add(go);
            AudioService audio = go.AddComponent<AudioService>();
            audio.Init(bank, Root.Locations);
            OutingAmbience outing = go.AddComponent<OutingAmbience>();
            outing.Init(Root, audio);
            return (audio, outing);
        }

        static AudioSource VoiceOf(AudioService audio, string id) =>
            audio.GetComponentsInChildren<AudioSource>().FirstOrDefault(s => s.clip != null && s.clip.name.StartsWith("【自動測試】" + id + "_") && s.volume >= 0f && s.isPlaying);

        // ---- 1. 海邊 ----

        [UnityTest]
        public IEnumerator Beach_WavesFromTheShore_SyncedWithTheSea_FarAndMuffledInThePines_GullsRare_StopsWhenLeaving()
        {
            (AudioService audio, OutingAmbience outing) = TestAudio();
            Vector3 listener = Vector3.zero;
            outing.ListenerOverride = () => listener;
            yield return Enter(BeachSpec.LocationId);
            listener = World(new Vector3(-5f, 1.5f, 1.8f)); // 步道上
            yield return Real(0.3f);
            Assert.AreEqual(BeachSpec.LocationId, outing.Venue);
            Assert.AreEqual(Sounds.AmbBeachBed, audio.LoopSoundId(OutingAmbience.BedKey), "海邊的底：遠處的海＋風");
            Assert.AreEqual(Sounds.AmbBeachPinesW, audio.LoopSoundId(OutingAmbience.SourceKeys[0]), "背後的松林（西）");
            Assert.AreEqual(Sounds.AmbBeachPinesE, audio.LoopSoundId(OutingAmbience.SourceKeys[1]), "背後的松林（東）");
            for (int k = 0; k < 3; k++)
            {
                Assert.AreEqual(OutingAmbience.WaveSounds[k], audio.LoopSoundId(OutingAmbience.WaveKeysA[k]), $"第 {k + 1} 個海浪");
                Assert.Less(Vector3.Distance(outing.WaveAnchor(k).position, World(OutingAmbience.BeachWaveLocal(k))), 0.01f, $"第 {k + 1} 個海浪的音源在水邊（BeachSpec 算的）");
                AudioSource v = VoiceOf(audio, OutingAmbience.WaveSounds[k]);
                Assert.IsNotNull(v, "海浪用的是池裡的音源");
                Assert.AreEqual(1f, v.spatialBlend, "海浪是 3D 的");
                Assert.Less(Vector3.Distance(v.transform.position, outing.WaveAnchor(k).position), 0.01f, "音源在海浪的位置");
            }
            for (int k = 0; k < 2; k++)
                Assert.Less(Vector3.Distance(outing.Anchor(k).position, World(OutingAmbience.BeachPineLocal(k))), 0.01f, "松林的音源在步道後面的樹林裡");
            Assert.AreEqual(MusicPlaylist.None, Audio.GetComponent<MusicDirector>().CurrentPlaylist, "海邊不放背景音樂（海浪本身就是音樂）");

            // 和畫面的浪對時間：量得到差多少；海面的時間一下跳 3 秒（像暫停之後），聲音交叉淡接到另一組、重新對準
            BeachWaves waves = LocationRoot.Current.GetComponentInChildren<BeachWaves>(true);
            Assert.IsNotNull(waves, "海邊有海面的時間");
            yield return Real(1.3f);
            Assert.Less(outing.WaveSyncError, OutingAmbience.WaveResyncSeconds, $"聲音和畫面的浪差 {outing.WaveSyncError:F2} 秒");
            int resyncs = outing.WaveResyncs;
            waves.Advance(waves.WaveTime + 3f);
            yield return Real(2.5f);
            Assert.Greater(outing.WaveResyncs, resyncs, "差了 3 秒：重新對時間");
            string[] now = audio.IsLoopPlaying(OutingAmbience.WaveKeysB[0]) ? OutingAmbience.WaveKeysB : OutingAmbience.WaveKeysA;
            for (int k = 0; k < 3; k++) Assert.AreEqual(OutingAmbience.WaveSounds[k], audio.LoopSoundId(now[k]), "另一組 key 接著播");
            Assert.AreEqual(6, audio.ActiveLoopCount, "海浪沒有疊兩層（在播的：底、松林兩個、海浪三個；舊的那一組在淡出）");

            // 退到松林的小路：海浪小、悶；底小一點
            listener = World(BeachSpec.StartSpot + Vector3.up * 1.5f);
            yield return Real(0.5f);
            (float far, float cutoff, float bed) = OutingAmbience.BeachLevels(BeachSpec.StartSpot);
            Assert.AreEqual(far, audio.LoopVolume(now[1]), 0.02f, "松林裡：海浪小");
            Assert.AreEqual(AudioService.MuffleSteps[AudioService.MuffleStepFor(cutoff)], audio.LoopMuffle(now[1]), 1f, "松林裡：海浪悶");
            Assert.AreEqual(bed, audio.LoopVolume(OutingAmbience.BedKey), 0.02f);
            Assert.AreEqual(VenueZones.Pines, outing.Zone);
            // 走到西端沙地的濱崖邊：海近（底大、沒有遮擋）
            listener = World(new Vector3(-31f, 1.5f, BeachSpec.PlateauWalkSeaZ));
            yield return Real(0.4f);
            Assert.Greater(audio.LoopVolume(OutingAmbience.BedKey), bed, "濱崖邊：海近");
            Assert.AreEqual(0f, audio.LoopMuffle(now[1]), "濱崖邊：海浪沒有遮擋");

            // 遠處偶爾一聲海鳥：在海的上面、3D
            int gulls = audio.RequestCount(Sounds.SfxBeachGull);
            outing.ForceNextOneShot();
            yield return null;
            yield return null;
            Assert.AreEqual(gulls + 1, audio.RequestCount(Sounds.SfxBeachGull), "海鳥響了一次");
            Assert.IsTrue(audio.TryGetLastRequest(Sounds.SfxBeachGull, out SoundRequest gull));
            Assert.AreEqual(SoundRequestKind.PlayAt, gull.Kind, "從海的方向來（3D）");
            Assert.Greater(outing.NextOneShotAt - Time.unscaledTime, OutingAmbience.GullGapMin - 1f, "下一聲至少隔 25 秒（很少）");
            Assert.AreEqual(0f, audio.MaxSourceVolume, "測試時實際的音量是 0");

            // 離開：都停了
            yield return Enter(CommuteLoop.StreetId);
            float deadline = Time.realtimeSinceStartup + 3f;
            while (audio.VoicesInUse > 0 && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.AreEqual(0, audio.ActiveLoopCount, "換地點：海邊的循環都停了");
            Assert.AreEqual(0, audio.VoicesInUse, "音源都收回池裡了");
            Assert.IsNull(outing.Venue);
        }

        // ---- 2. 遊樂園：廣場、坐摩天輪 ----

        [UnityTest]
        public IEnumerator AmusementPark_PlazaSounds_RidingTheWheel_OutsideFadesAndMufflesWithHeight_CabinInside()
        {
            (AudioService audio, OutingAmbience outing) = TestAudio();
            yield return Enter(AmusementParkSpec.LocationId);
            yield return Real(0.3f);
            Assert.AreEqual(Sounds.AmbAmuseBed, audio.LoopSoundId(OutingAmbience.BedKey), "園區的底");
            Assert.AreEqual(Sounds.AmbAmuseCrowd, audio.LoopSoundId(OutingAmbience.Bed2Key), "廣場的人");
            string[] ids = { Sounds.AmbAmuseMusicBox, Sounds.AmbAmuseGriddle, Sounds.AmbAmuseWheel };
            for (int k = 0; k < 3; k++)
            {
                Assert.AreEqual(ids[k], audio.LoopSoundId(OutingAmbience.SourceKeys[k]), ids[k]);
                Assert.Less(Vector3.Distance(outing.Anchor(k).position, World(OutingAmbience.AmuseLocal(k))), 0.01f, $"{ids[k]}：在 AmusementParkSpec 算的位置");
            }
            Assert.Greater(Vector3.Distance(outing.Anchor(0).position, World(AmusementParkSpec.StartSpot)), 50f, "鞦韆塔的音樂從遠處來");
            Assert.IsFalse(outing.Riding);
            Assert.AreEqual(1f, outing.OutsideLevel);
            Assert.IsFalse(audio.IsLoopPlaying(OutingAmbience.InsideKey), "在廣場上沒有車廂裡的聲音");
            Assert.AreEqual(MusicPlaylist.None, Audio.GetComponent<MusicDirector>().CurrentPlaylist, "遊樂園：場景裡有音樂（音樂盒），不放遊戲的背景音樂");
            // 射擊攤偶爾「啵」
            int corks = audio.RequestCount(Sounds.SfxAmuseCork);
            outing.ForceNextOneShot();
            yield return null;
            yield return null;
            Assert.AreEqual(corks + 1, audio.RequestCount(Sounds.SfxAmuseCork), "軟木塞槍響了一下");

            // 坐摩天輪：流程用出生點 gondola_inside 把人帶進車廂
            yield return Enter(AmusementParkSpec.LocationId, AmusementParkSpec.GondolaInsideSpawnId);
            AmusementParkRide ride = LocationRoot.Current.GetComponentInChildren<AmusementParkRide>(true);
            Assert.IsNotNull(ride);
            ride.ManualTime = true;
            ride.ApplyView(true, force: true); // 沒有視窗的 Unity 不畫圖：直接切到車廂的畫面（從最高點前 60 度開始）
            yield return Real(0.4f);
            Assert.IsTrue(outing.Riding, "聽者在車廂裡");
            Assert.AreEqual(AmusementParkSpec.GondolaFloorAt(ride.RideAngle).y, outing.Height, 0.05f, "車廂的高度");
            Assert.AreEqual(OutingAmbience.CabinLevel, outing.OutsideLevel, 1e-3f, "外面的聲音隔著車廂");
            float muffleLow = audio.LoopMuffle(OutingAmbience.SourceKeys[1]);
            Assert.That(muffleLow, Is.InRange(1000f, 3300f), "外面的聲音變悶");
            Assert.AreEqual(Sounds.AmbAmuseGondola, audio.LoopSoundId(OutingAmbience.InsideKey), "車廂裡：很輕的機械聲和風");
            Assert.Less(Vector3.Distance(outing.Anchor(1).position, World(OutingAmbience.AmuseLocal(1) + OutingAmbience.RideOffset(ride.RideAngle))), 0.05f,
                "可麗餅攤的聲音跟著園區搬到車廂外面對的位置（在下面）");
            Assert.Less(outing.Anchor(1).position.y, Root.Rig.Camera.transform.position.y - 20f, "從車廂看，可麗餅攤在 20 公尺以上的下面");
            RoomAcoustics room = Audio.GetComponent<RoomAcoustics>();
            yield return Real(0.3f);
            Assert.AreEqual(VenueZones.Gondola, room.Zone, "殘響：車廂的小空間");
            Assert.AreEqual(AmusementParkSpec.LocationId + "#" + VenueZones.Gondola, room.Target.Id);
            float crowdStart = audio.LoopVolume(OutingAmbience.Bed2Key);
            float bedStart = audio.LoopVolume(OutingAmbience.BedKey);
            // 到最高點：更高、更遠、更悶；車廂裡的風大一點
            ride.Advance(AmusementParkSpec.RideSecondsToTop + 0.5f);
            yield return Real(0.4f);
            Assert.AreEqual(OutingAmbience.WheelTopFloor, outing.Height, 0.5f, "最高點");
            Assert.Less(audio.LoopVolume(OutingAmbience.Bed2Key), crowdStart, "越高廣場的人越小");
            Assert.LessOrEqual(audio.LoopVolume(OutingAmbience.BedKey), bedStart + 1e-4f);
            Assert.LessOrEqual(audio.LoopMuffle(OutingAmbience.SourceKeys[1]), muffleLow, "越高越悶");
            float crowdTopDb = 20f * Mathf.Log10(Mathf.Max(1e-6f, audio.LoopVolume(OutingAmbience.Bed2Key)));
            Assert.Less(crowdTopDb, -20f, $"最高點：廣場的人小 {crowdTopDb:F1} dB（幾乎安靜）");
            Assert.AreEqual(audio.LoopVolume(OutingAmbience.SourceKeys[1]) * OutingAmbience.RideDriveLevel, audio.LoopVolume(OutingAmbience.SourceKeys[2]), 0.02f,
                "車廂裡：輪子下面的驅動的嗡再小一半");
            Assert.AreEqual(0f, audio.MaxSourceVolume, "測試時實際的音量是 0");
            // 下車回到廣場：車廂裡的聲音停、外面的聲音回來
            yield return Enter(AmusementParkSpec.LocationId);
            yield return Real(0.6f);
            Assert.IsFalse(outing.Riding);
            Assert.IsFalse(audio.IsLoopPlaying(OutingAmbience.InsideKey), "下車：車廂裡的聲音停了");
            Assert.AreEqual(0f, audio.LoopMuffle(OutingAmbience.SourceKeys[1]), "在廣場上沒有遮擋");
        }

        // ---- 3. 電玩場所：三區、拍貼機的隔間 ----

        [UnityTest]
        public IEnumerator Arcade_ZonesFromTheirPlaces_PhotoBoothShutsTheOutsideOut_CoinsNowAndThen()
        {
            (AudioService audio, OutingAmbience outing) = TestAudio();
            Vector3 listener = Vector3.zero;
            outing.ListenerOverride = () => listener;
            yield return Enter(ArcadeSpec.LocationId);
            listener = World(ArcadeSpec.ActivityCrane.Front + new Vector3(-0.4f, 1.5f, 0f));
            yield return Real(0.3f);
            Assert.AreEqual(Sounds.AmbArcadeBed, audio.LoopSoundId(OutingAmbience.BedKey), "電玩場所的「牆」");
            string[] ids = { Sounds.AmbArcadeCranesW, Sounds.AmbArcadeCranesE, Sounds.AmbArcadeRhythmA, Sounds.AmbArcadeRhythmB, Sounds.AmbArcadePhoto };
            for (int k = 0; k < 5; k++)
            {
                Assert.AreEqual(ids[k], audio.LoopSoundId(OutingAmbience.SourceKeys[k]), ids[k]);
                Assert.Less(Vector3.Distance(outing.Anchor(k).position, World(OutingAmbience.ArcadeLocal(k))), 0.01f, $"{ids[k]}：在 ArcadeSpec 算的那一區");
            }
            // 每一區從那一區來：在夾娃娃機前，夾娃娃機比音樂遊戲、拍貼機近
            float dCrane = Vector3.Distance(listener, outing.Anchor(1).position), dRhythm = Vector3.Distance(listener, outing.Anchor(3).position);
            Assert.Less(dCrane, dRhythm, "夾娃娃機前：夾娃娃機的聲音比較近");
            Assert.AreEqual(1f, outing.OutsideLevel);
            // 進拍貼機的隔間：外面的聲音小下來、變悶，隔間裡的風扇和小喇叭出來
            listener = World(new Vector3(5.57f, 1.5f, 15.53f));
            yield return Real(0.7f);
            Assert.AreEqual(VenueZones.PhotoBooth, outing.Zone);
            Assert.AreEqual(OutingAmbience.BoothLevel, outing.OutsideLevel, 0.02f, "隔間裡：外面小 7.5 dB");
            Assert.AreEqual(OutingAmbience.BoothLevel, audio.LoopVolume(OutingAmbience.SourceKeys[0]), 0.03f);
            Assert.That(audio.LoopMuffle(OutingAmbience.BedKey), Is.InRange(1200f, 3300f), "隔間裡：外面變悶");
            Assert.AreEqual(Sounds.AmbArcadeBooth, audio.LoopSoundId(OutingAmbience.InsideKey), "隔間裡的聲音");
            // 出來：回到原本的樣子
            listener = World(new Vector3((ArcadeSpec.AlleyXMin + ArcadeSpec.AlleyXMax) / 2f, 1.5f, 13.0f));
            yield return Real(1.0f);
            Assert.AreEqual(1f, outing.OutsideLevel, 1e-3f);
            Assert.IsFalse(audio.IsLoopPlaying(OutingAmbience.InsideKey), "出來：隔間裡的聲音停了");
            Assert.AreEqual(0f, audio.LoopMuffle(OutingAmbience.BedKey));
            // 投幣、兌幣
            int coins = audio.RequestCount(Sounds.SfxArcadeCoin);
            outing.ForceNextOneShot();
            yield return null;
            yield return null;
            Assert.AreEqual(coins + 1, audio.RequestCount(Sounds.SfxArcadeCoin), "硬幣");
            Assert.AreEqual(MusicPlaylist.None, Audio.GetComponent<MusicDirector>().CurrentPlaylist, "電玩場所：不放遊戲的背景音樂");
            Assert.AreEqual(0f, audio.MaxSourceVolume, "測試時實際的音量是 0");
        }

        // ---- 4. 百貨：書店角、電扶梯、展示櫃 ----

        [UnityTest]
        public IEnumerator DepartmentStore_StoreMusicAndBed_EscalatorAndShowcaseInPlace_BookCornerIsQuieter()
        {
            (AudioService audio, OutingAmbience outing) = TestAudio();
            Vector3 listener = Vector3.zero;
            outing.ListenerOverride = () => listener;
            yield return Enter(DepartmentStoreSpec.LocationId);
            listener = World(DepartmentStoreSpec.StartSpot + Vector3.up * 1.5f);
            yield return Real(0.3f);
            Assert.AreEqual(Sounds.AmbDeptBed, audio.LoopSoundId(OutingAmbience.BedKey), "賣場的底");
            Assert.AreEqual(Sounds.AmbDeptMusic, audio.LoopSoundId(OutingAmbience.Bed2Key), "天花板的賣場音樂");
            Assert.AreEqual(Sounds.AmbDeptEscalator, audio.LoopSoundId(OutingAmbience.SourceKeys[0]), "電扶梯");
            Assert.AreEqual(Sounds.AmbDeptFridge, audio.LoopSoundId(OutingAmbience.SourceKeys[1]), "冷藏展示櫃");
            Assert.Less(Vector3.Distance(outing.Anchor(0).position, World(OutingAmbience.DeptLocal(0))), 0.01f, "電扶梯在電扶梯口（DepartmentStoreSpec）");
            Assert.Less(Vector3.Distance(outing.Anchor(1).position, World(OutingAmbience.DeptLocal(1))), 0.01f, "展示櫃");
            float bedOut = audio.LoopVolume(OutingAmbience.BedKey), musicOut = audio.LoopVolume(OutingAmbience.Bed2Key);
            listener = World(new Vector3(DepartmentStoreSpec.HeroineBooksSpot.x, 1.5f, DepartmentStoreSpec.HeroineBooksSpot.z));
            yield return Real(1.6f);
            Assert.AreEqual(VenueZones.BookCorner, outing.Zone);
            Assert.AreEqual(bedOut * OutingAmbience.BookBedLevel, audio.LoopVolume(OutingAmbience.BedKey), 0.02f, "書店角：賣場的聲音小一點");
            Assert.AreEqual(musicOut * OutingAmbience.BookMusicLevel, audio.LoopVolume(OutingAmbience.Bed2Key), 0.02f);
            Assert.AreEqual(MusicPlaylist.None, Audio.GetComponent<MusicDirector>().CurrentPlaylist, "百貨：賣場有自己的音樂，不放遊戲的背景音樂");
            Assert.AreEqual(0f, audio.MaxSourceVolume, "測試時實際的音量是 0");
        }

        // ---- 5. 腳步：新的地面；音源池最多用了幾個 ----

        sealed class WalkForward : IPlayerMotionInput
        {
            public Vector2 Move { get; set; } = new Vector2(0f, 1f);
            public Vector2 Look => Vector2.zero;
        }

        [UnityTest]
        public IEnumerator Walking_InEachVenue_RightFloor_AndThePoolIsNeverFull()
        {
            FootstepAudio steps = Audio.GetComponent<FootstepAudio>();
            FirstPersonController player = Root.PlayerController;
            var walk = new WalkForward();
            var floors = new (string id, GroundSurface floor)[]
            {
                (BeachSpec.LocationId, GroundSurface.Boardwalk), (DepartmentStoreSpec.LocationId, GroundSurface.Hard),
                (AmusementParkSpec.LocationId, GroundSurface.Asphalt), (ArcadeSpec.LocationId, GroundSurface.Carpet),
            };
            foreach ((string id, GroundSurface floor) in floors)
            {
                yield return Enter(id);
                Audio.ResetPeakVoices();
                int heels = steps.Steps;
                player.SetMotionInput(walk);
                walk.Move = new Vector2(0f, 1f);
                yield return Real(2.5f);
                walk.Move = Vector2.zero;
                yield return Real(0.6f);
                Assert.Greater(steps.Steps, heels, $"{id}：走了幾步");
                Assert.AreEqual(floor, steps.LastSurface, $"{id}：{GroundSurfaces.Name(floor)}");
                int peak = Audio.PeakVoicesInUse;
                Debug.Log($"[audio4] {id}：走路時音源池最多同時用了 {peak} 個（上限 {AudioService.MaxVoices}）");
                Assert.LessOrEqual(peak, AudioService.MaxVoices - 2, $"{id}：音源池還留著至少兩個（{peak}）");
            }
            player.SetMotionInput(Root.Desktop);
            Assert.AreEqual(0f, Audio.MaxSourceVolume, "測試時實際的音量是 0");
        }
    }
}
