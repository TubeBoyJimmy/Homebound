using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Homebound.Editor.Audio;
using Homebound.Runtime.Audio;
using Homebound.Runtime.Locations;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 聲音第四輪（2026-12-10）：五個新去處的聲音，不用進 Play Mode 就能檢查的部分——
    /// 海浪「不是白雜訊的起伏」（頻譜、照畫面 9 秒一道浪的起伏、和畫面對時間的常數）、場景裡的音樂照樂理、合成用的數字和地點的 Spec 一樣、
    /// 小區域（車廂、拍貼機、書店角、松林）、每個去處的音量規則（離海的距離、摩天輪的高度、觀景台）、新的空間感。
    /// 長的循環不進版本控制：這裡都在記憶體裡現場合成，不依賴檔案已經產生。
    /// </summary>
    public class AudioVenueTests
    {
        static readonly Dictionary<string, SynthClip> Cache = new Dictionary<string, SynthClip>();

        static SynthClip Render(string id)
        {
            if (!Cache.TryGetValue(id, out SynthClip clip))
            {
                clip = SoundRecipes.Find(id).Render(0);
                Cache[id] = clip;
            }
            return clip;
        }

        // ---- 海浪 ----

        [Test]
        public void Waves_AreBreakingSurf_NotWhiteNoise_BroadPeakNear1kHz_NineSecondSwell_LoudAtTheShore()
        {
            foreach ((string id, int waves) in new[] { (Sounds.AmbBeachWavesW, 9), (Sounds.AmbBeachWavesC, 10), (Sounds.AmbBeachWavesE, 7) })
            {
                SynthClip clip = Render(id);
                Assert.AreEqual(1, clip.Channels, $"{id}：單聲道（3D 的音源）");
                Assert.AreEqual(waves * SurfSynth.SwellPeriod, clip.Seconds, 1e-3, $"{id}：剛好 {waves} 道浪（長度是 9 秒的整數倍，才對得上畫面）");
                double[] x = clip.Samples;
                // 頻譜：小浪在 1 kHz 附近有一個寬的峰（Bolin & Åbom 2010）；不是平的白雜訊——63 Hz、8 kHz 都明顯比峰小
                double[] bands = AudioAnalysis.ThirdOctaveDb(x);
                double top = bands.Max();
                double peakHz = AudioAnalysis.ThirdOctaveCenters[Array.IndexOf(bands, top)];
                Assert.That(peakHz, Is.InRange(400.0, 2000.0), $"{id}：頻譜的峰在 {peakHz} Hz");
                double Band(double hz) => bands[Array.IndexOf(AudioAnalysis.ThirdOctaveCenters, hz)] - top;
                Assert.Less(Band(63.0), -8.0, $"{id}：低頻不是主角（聽得到的低頻很少）");
                Assert.Less(Band(8000.0), -6.0, $"{id}：8 kHz 比峰小（不是白雜訊）");
                Assert.Greater(Band(4000.0), -12.0, $"{id}：但沖上沙灘的「沙——」還在（4 kHz 不能悶掉）");
                // 照畫面 9 秒一道浪的起伏：把包絡折成 9 秒一個週期，最大和最小差很多（一道一道的浪，不是一直一樣大）
                double[] folded = Folded(x, SurfSynth.SwellPeriod, 0.25);
                double depth = 10.0 * Math.Log10(folded.Max() / Math.Max(1e-30, folded.Min()));
                Assert.Greater(depth, 6.0, $"{id}：9 秒的週期裡最大、最小的能量差 {depth:F1} dB");
                // 白浪到水邊（ArrivalInFile）前後 1 秒裡是大聲的時候（白浪在沙灘上塌下來、沖上去）
                int arrivalBin = (int)Math.Round(SurfSynth.ArrivalInFile % SurfSynth.SwellPeriod / 0.25);
                double atShore = Enumerable.Range(-4, 9).Select(k => folded[((arrivalBin + k) % folded.Length + folded.Length) % folded.Length]).Max();
                Assert.Greater(10.0 * Math.Log10(atShore / folded.Average()), 1.0, $"{id}：白浪到水邊的時候比平均大");
            }
            // 三個音源不是同一個聲音（雜訊、每一道浪的大小都不一樣）
            double c = AudioAnalysis.Correlation(Render(Sounds.AmbBeachWavesW).Samples.Take(Synth.Frames(60)).ToArray(),
                                                 Render(Sounds.AmbBeachWavesE).Samples.Take(Synth.Frames(60)).ToArray());
            Assert.Less(Math.Abs(c), 0.2, $"西、東的海浪不相關（{c:F2}）");
        }

        /// <summary>包絡（每 step 秒的能量）照 period 秒折起來的平均。</summary>
        static double[] Folded(double[] x, double period, double step)
        {
            int bins = (int)Math.Round(period / step);
            var sum = new double[bins];
            var count = new int[bins];
            int w = Synth.Frames(step);
            for (int i = 0; i + w <= x.Length; i += w)
            {
                double e = 0;
                for (int k = 0; k < w; k++) e += x[i + k] * x[i + k];
                int b = (int)Math.Round((double)i / Synth.SampleRate / step) % bins;
                sum[b] += e;
                count[b]++;
            }
            for (int b = 0; b < bins; b++) sum[b] /= Math.Max(1, count[b]);
            return sum;
        }

        [Test]
        public void SynthesisNumbers_MatchTheLocations()
        {
            // 純 C# 的合成程式碼不能直接讀地點的常數：抄了一份，這裡看住兩邊一樣（地點改了，聲音要跟著重新產生）
            Assert.AreEqual(BeachSpec.SwellPeriod, SurfSynth.SwellPeriod, 1e-6, "海浪的週期（海面的著色器用的）");
            Assert.AreEqual(BeachSpec.BreakDistance, SurfSynth.BreakDistance, 1e-6, "碎浪點離水邊多遠");
            Assert.AreEqual(BeachSpec.SwellWavelength, SurfSynth.SwellWavelength, 1e-6, "碎浪帶的波長");
            Assert.AreEqual(SurfSynth.ArrivalInFile, OutingAmbience.WaveArrivalInFile, 1e-6, "遊戲裡對時間用的和產生器的一樣");
            Assert.AreEqual(AmusementParkSpec.SwingTowerRevolutionSeconds, AmusementRecipes.SwingTowerRevolutionSeconds, 1e-6, "鞦韆塔一圈的秒數");
            Assert.AreEqual(AmusementParkSpec.RevolutionSeconds, AmusementRecipes.WheelRevolutionSeconds, 1e-6, "摩天輪一圈的秒數");
            Assert.AreEqual(AmusementParkSpec.GondolaCount, AmusementRecipes.WheelGondolas, "摩天輪的車廂數");
            Assert.AreEqual(DepartmentStoreSpec.EscalatorSpeed, StoreRecipes.EscalatorSpeed, 1e-6, "電扶梯的速度");
            Assert.AreEqual(DepartmentStoreSpec.EscalatorStepPitch, StoreRecipes.EscalatorStepPitch, 1e-6, "電扶梯踏板的節距");
            // 音樂盒的檔剛好是鞦韆塔轉兩圈（轉動的遠近起伏整數個週期：接縫連續）
            Assert.AreEqual(2 * AmusementRecipes.SwingTowerRevolutionSeconds, Render(Sounds.AmbAmuseMusicBox).Seconds, 1e-3);
            Assert.AreEqual(2 * AmusementRecipes.WheelJointSeconds, Render(Sounds.AmbAmuseWheel).Seconds, 1e-3, "驅動的檔：輪緣的接頭經過兩次");
        }

        [Test]
        public void VenueMusic_IsOriginalAndFollowsMusicTheory_LengthsFitTheLoops()
        {
            foreach (MusicPiece piece in VenueMusic.All)
            {
                MusicScore s = piece.Compose();
                TheoryReport report = MusicChecks.Check(s);
                Assert.IsEmpty(report.Problems, $"{piece.Id}：" + string.Join("\n", report.Problems.Take(20)));
                Assert.IsTrue(s.SeamlessLoop, $"{piece.Id}：無縫循環");
                Assert.GreaterOrEqual(s.Sections.Select(x => x.Label.TrimEnd('\'')).Distinct().Count(), 3, $"{piece.Id}：有幾種不同的段落");
            }
            Assert.AreEqual(80.0, VenueMusic.CarouselWaltz().Compose().Seconds, 1e-6, "華爾茲：64 小節 × 1.25 秒");
            Assert.AreEqual(3, VenueMusic.CarouselWaltz().Compose().BeatsPerBar, "華爾茲是 3/4");
            Assert.AreEqual(100.0, VenueMusic.StoreBgm().Compose().Seconds, 1e-6, "賣場的音樂：40 小節 × 2.5 秒");
        }

        [Test]
        public void VenueSounds_HaveTheirCharacter()
        {
            // 遊樂園的鐵板：滋滋聲是高頻（4 kHz 以上佔很多）
            Assert.Greater(AudioAnalysis.ShareAbove(Render(Sounds.AmbAmuseGriddle).Samples, 4000.0), 0.3, "鐵板的滋滋聲在高頻");
            // 電玩場所的音樂遊戲：大鼓和低音為主（400 Hz 以下佔大部分），但站在機台前和弦、踏鈸聽得清楚（1 kHz 以上不能太少：
            // 第一版 0.8%，聽起來只剩隔壁傳過來的「咚咚」；現在約 2.7%）。走遠了變悶交給遊戲的距離低通。
            foreach (string id in new[] { Sounds.AmbArcadeRhythmA, Sounds.AmbArcadeRhythmB })
            {
                double[] rhythm = Render(id).Samples;
                Assert.Greater(AudioAnalysis.ShareBelow(rhythm, 400.0), 0.7, $"{id}：大鼓和低音為主");
                Assert.Greater(AudioAnalysis.ShareAbove(rhythm, 1000.0), 0.018, $"{id}：站在機台前不悶");
            }
            // 遠處的音樂盒：很模糊（4 kHz 以上幾乎沒有）
            Assert.Less(AudioAnalysis.ShareAbove(Render(Sounds.AmbAmuseMusicBox).Samples, 4000.0), 0.01, "遠處的音樂盒：模糊");
            // 摩天輪的驅動：很低的低鳴
            Assert.Greater(AudioAnalysis.ShareBelow(Render(Sounds.AmbAmuseWheel).Samples, 300.0), 0.8, "驅動：低鳴");
            // 立體聲的底：有寬度、不是相位相反
            foreach (string id in new[] { Sounds.AmbBeachBed, Sounds.AmbAmuseCrowd, Sounds.AmbArcadeBed, Sounds.AmbDeptBed, Sounds.AmbDeptMusic, Sounds.AmbHillForest, Sounds.AmbHillLookout })
            {
                SynthClip clip = Render(id);
                Assert.AreEqual(2, clip.Channels, $"{id}：立體聲");
                double corr = AudioAnalysis.Correlation(AudioAnalysis.Channel(clip.Samples, 2, 0), AudioAnalysis.Channel(clip.Samples, 2, 1));
                Assert.That(corr, Is.InRange(-0.1, 0.9), $"{id}：左右相關 {corr:F2}");
            }
            // 遊樂園的人：像人說話（調變頻譜在 3–6 Hz 比 12–24 Hz 明顯），聽不出字（合成的音節）
            double[] crowd = AudioAnalysis.Mono(Render(Sounds.AmbAmuseCrowd).Samples, 2);
            var mod = AudioAnalysis.ModulationSpectrum(crowd);
            Assert.Greater(AudioAnalysis.ModulationMean(mod, 3.0, 6.0), AudioAnalysis.ModulationMean(mod, 12.0, 24.0) + 2.0, "遊樂園的人：說話的節奏");
        }

        // ---- 小區域、空間感 ----

        [Test]
        public void Zones_GondolaPhotoBoothBookCornerPines_AndTheirOwnSpace()
        {
            Assert.IsTrue(VenueZones.InGondola(AmusementParkSpec.GondolaInsideSpot), "gondola_inside 在車廂的佈景裡");
            Assert.IsFalse(VenueZones.InGondola(AmusementParkSpec.StartSpot), "廣場不是");
            Assert.IsTrue(VenueZones.InPhotoBooth(new Vector3(5.57f, 0f, 15.53f)), "拍貼機的活動點（玩家）在隔間裡");
            Assert.IsFalse(VenueZones.InPhotoBooth(ArcadeSpec.ActivityCrane.Front), "夾娃娃機前不是");
            Vector3 books = new Vector3(DepartmentStoreSpec.HeroineBooksSpot.x, 0f, DepartmentStoreSpec.HeroineBooksSpot.z);
            Assert.IsTrue(VenueZones.InBookCorner(books), "書店角");
            Assert.IsFalse(VenueZones.InBookCorner(DepartmentStoreSpec.StartSpot), "電扶梯口不是");
            Assert.Greater(VenueZones.PineDepth(BeachSpec.StartSpot), 7f, "start 在松林的小路裡約 8 公尺");
            Assert.AreEqual(0f, VenueZones.PineDepth(BeachSpec.SunsetPlayer), "看夕陽的展望台不在松林裡");

            RoomPreset gondola = RoomAcoustics.For(AmusementParkSpec.LocationId, VenueZones.Gondola), plaza = RoomAcoustics.For(AmusementParkSpec.LocationId);
            RoomPreset booth = RoomAcoustics.For(ArcadeSpec.LocationId, VenueZones.PhotoBooth), arcade = RoomAcoustics.For(ArcadeSpec.LocationId);
            Assert.AreNotEqual(plaza.Id, gondola.Id, "車廂有自己的空間感");
            Assert.AreNotEqual(arcade.Id, booth.Id, "拍貼機的隔間有自己的空間感");
            Assert.Less(gondola.ReflectionsDelay, plaza.ReflectionsDelay, "車廂：很小的盒子，反射很早");
            Assert.Greater(gondola.Room + gondola.Reverb, plaza.Room + plaza.Reverb, "車廂：盒子的聲音比開闊的廣場多");
            Assert.Greater(gondola.DecayHfRatio, 0.85f, "車廂：玻璃不吃高頻");
            Assert.Less(booth.DecayTime, arcade.DecayTime, "拍貼機的隔間：比店裡乾");
            Assert.Less(booth.DecayHfRatio, 0.6f, "拍貼機的隔間：布簾吃掉高頻");
            Assert.AreEqual(plaza.Id, RoomAcoustics.For(AmusementParkSpec.LocationId, VenueZones.BookCorner).Id, "這個地點沒有的區域：用地點的");
            foreach (RoomPreset p in RoomAcoustics.ZonePresets)
            {
                Assert.That(p.DecayTime, Is.InRange(0.1f, 4f), p.Id);
                Assert.IsFalse(string.IsNullOrEmpty(p.Why), $"{p.Id}：寫了理由");
                Assert.IsTrue(p.Id.Contains("#"), $"{p.Id}：地點 id#區域");
            }
            // 開闊的去處（海邊、遊樂園的廣場、山上）的殘響比室內的（百貨、電玩場所）小
            float Level(RoomPreset p) => p.Room + p.Reverb;
            foreach (string open in new[] { BeachSpec.LocationId, AmusementParkSpec.LocationId, GroundSurfaces.HillTrailId })
                foreach (string indoor in new[] { DepartmentStoreSpec.LocationId, ArcadeSpec.LocationId })
                    Assert.Less(Level(RoomAcoustics.For(open)), Level(RoomAcoustics.For(indoor)), $"{open} 比 {indoor} 開闊");
            Assert.Less(Level(RoomAcoustics.For(BeachSpec.LocationId)), Level(RoomAcoustics.For(ParkSpec.LocationId)), "海邊比公園還開闊（面前是海）");
        }

        // ---- 每個去處的音量規則 ----

        [Test]
        public void BeachLevels_NearTheScarpLouder_InThePinesFarAndMuffled()
        {
            Vector3 promenade = new Vector3(-5f, 0f, 1.8f), scarp = new Vector3(-31f, 0f, BeachSpec.PlateauWalkSeaZ), pines = BeachSpec.StartSpot;
            var p = OutingAmbience.BeachLevels(promenade);
            var s = OutingAmbience.BeachLevels(scarp);
            var f = OutingAmbience.BeachLevels(pines);
            Assert.AreEqual(1f, p.waves, 1e-4f, "步道上：海浪原本的大小（3D 的距離自己算）");
            Assert.AreEqual(0f, p.wavesCutoff, "步道上：沒有遮擋");
            Assert.Greater(s.bed, p.bed, "濱崖邊：海的底大一點（離水邊近）");
            Assert.Less(f.waves, 0.6f, "松林的小路：海浪小（樹幹、步道的邊擋住水邊）");
            Assert.That(f.wavesCutoff, Is.InRange(1500f, 3000f), "松林的小路：海浪悶");
            Assert.Less(f.bed, p.bed, "松林的小路：遠處的海也小一點");
            // 3D 的距離：濱崖邊離西邊的海浪音源比步道近
            Vector3 west = OutingAmbience.BeachWaveLocal(0);
            Assert.Less(Vector3.Distance(scarp, west), Vector3.Distance(new Vector3(west.x, 0f, 1.8f), west), "濱崖邊離海浪近");
            // 海浪的音源都在水邊往海那一側、海面上
            for (int k = 0; k < 3; k++)
            {
                Vector3 w = OutingAmbience.BeachWaveLocal(k);
                Assert.Greater(w.z, BeachSpec.WaterlineZ(w.x), $"第 {k + 1} 個海浪的音源在水邊外面");
                Assert.AreEqual(BeachSpec.SeaLevel + OutingAmbience.WaveSourceHeight, w.y, 1e-4f);
            }
            // 對時間：海面的時間 9n 秒（白浪的前緣到水邊）→ 檔案裡第 j 道浪到水邊的地方
            foreach (float len in new[] { 81f, 90f, 63f })
                for (int n = 0; n < 20; n++)
                {
                    float t = OutingAmbience.WaveFileTime(n * 9f, len);
                    float inWave = (t - OutingAmbience.WaveArrivalInFile) % 9f;
                    Assert.That(Mathf.Min(inWave, 9f - inWave), Is.LessThan(1e-3f), $"長度 {len}、第 {n} 道：檔案的 {t:F2} 秒是一道浪到水邊的時候");
                }
        }

        [Test]
        public void RideLevels_HigherIsQuieterAndDuller_InsideTheCabinItIsAlmostQuiet()
        {
            float top = OutingAmbience.WheelTopFloor;
            Assert.AreEqual(39f, top, 0.5f, "最高點的車廂地板約 39 公尺");
            var start = OutingAmbience.RideLevels(AmusementParkSpec.GondolaFloorAt(AmusementParkSpec.RideStartAngle).y);
            var high = OutingAmbience.RideLevels(top);
            Assert.Less(high.cutoff, start.cutoff, "越高越悶");
            Assert.Less(high.crowd, start.crowd, "越高廣場的人越遠");
            float crowdTopDb = 20f * Mathf.Log10(high.cabin * high.crowd);
            Assert.Less(crowdTopDb, -20f, $"最高點：廣場的人（隔著車廂、40 公尺下面）小 {crowdTopDb:F1} dB——幾乎安靜");
            Assert.Greater(high.inside, start.inside, "高一點風大一點");
            // 搬園區的算法和 AmusementParkRide 一樣：最高點時，廣場上的東西在車廂下面約 39 公尺
            Vector3 griddle = OutingAmbience.AmuseLocal(1) + OutingAmbience.RideOffset(0f);
            Assert.Less(griddle.y - AmusementParkSpec.GondolaSetOrigin.y, -35f, "最高點：可麗餅攤在下面 35 公尺以上");
        }

        /// <summary>
        /// 山上的步道（地點還在做）：照活動點 lookout、pavilion 的位置分出觀景台、涼亭——用一個【自動測試】的假地點（只有兩個活動點）。
        /// 地點進來之後，同樣的規則照它真的活動點的位置。
        /// </summary>
        [Test]
        public void HillTrail_ZonesFromTheActivitySpots_LookoutIsBoards_PavilionIsConcrete()
        {
            var def = ScriptableObject.CreateInstance<LocationDefinition>();
            var go = new GameObject("【自動測試】hill_trail");
            try
            {
                def.id = GroundSurfaces.HillTrailId;
                LocationRoot root = go.AddComponent<LocationRoot>();
                root.SetDefinition(def);
                go.transform.position = new Vector3(100f, 5f, -40f);
                Vector3 look = new Vector3(3f, 0f, 45f), pav = new Vector3(-2f, 0f, 22f);
                // 活動點還沒建好時查一次：找不到（不能因此永遠記成「沒有」）
                Assert.IsNull(VenueZones.ZoneAt(root, go.transform.TransformPoint(look + new Vector3(1f, 1.5f, 1f))), "活動點還沒建好");
                ActivitySpot.Create(go.transform, HillTrailAudio.LookoutActivityId, "【自動測試】觀景台", look, 0f, look + Vector3.right * 0.8f, 0f, look + Vector3.forward * 10f, look + Vector3.back * 2f);
                ActivitySpot.Create(go.transform, HillTrailAudio.PavilionActivityId, "【自動測試】涼亭", pav, 0f, pav + Vector3.right * 0.8f, 0f, pav + Vector3.forward, pav + Vector3.back * 2f);
                VenueZones.ForgetHillSpots(root); // 進到地點時 OutingAmbience 會做的事；沒有這一步也會在 1 秒內重新找
                Vector3 W(Vector3 local) => go.transform.TransformPoint(local);
                Assert.AreEqual(VenueZones.Lookout, VenueZones.ZoneAt(root, W(look + new Vector3(1f, 1.5f, 1f))), "觀景台上");
                Assert.AreEqual(VenueZones.Pavilion, VenueZones.ZoneAt(root, W(pav + new Vector3(0.5f, 1.5f, 0f))), "涼亭裡");
                Assert.IsNull(VenueZones.ZoneAt(root, W(new Vector3(0f, 1.5f, 5f))), "步道上");
                Assert.AreEqual(GroundSurface.Boardwalk, GroundSurfaces.At(root, W(look)), "觀景台：木造平台");
                Assert.AreEqual(GroundSurface.Hard, GroundSurfaces.At(root, W(pav)), "涼亭：水泥地");
                Assert.AreEqual(GroundSurface.Leaves, GroundSurfaces.At(root, W(new Vector3(0f, 0f, 5f))), "步道：土和落葉");
                Assert.AreEqual(GroundSurfaces.HillTrailId + "#" + VenueZones.Lookout, RoomAcoustics.For(GroundSurfaces.HillTrailId, VenueZones.Lookout).Id, "觀景台有自己的空間感");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
                UnityEngine.Object.DestroyImmediate(def);
            }
        }

        [Test]
        public void HillAndCrowdLevels_Monotonic()
        {
            float last = -1f;
            for (float d = 30f; d >= 0f; d -= 1f)
            {
                float b = OutingAmbience.HillLookoutBlend(d);
                Assert.GreaterOrEqual(b, last - 1e-5f, $"離觀景台 {d} 公尺：越近觀景台那一層越多");
                last = b;
            }
            Assert.AreEqual(0f, OutingAmbience.HillLookoutBlend(HillTrailAudio.LookoutBlendStart + 1f));
            Assert.AreEqual(1f, OutingAmbience.HillLookoutBlend(HillTrailAudio.LookoutRadius), 1e-4f);
            Assert.Greater(OutingAmbience.CrowdLevel(16, 30), OutingAmbience.CrowdLevel(4, 30), "人多比較大");
            Assert.Greater(OutingAmbience.CrowdLevel(0, 30), 0.2f, "背景人物都不在時，園裡還是有人的聲音（遠處）");
        }
    }
}
