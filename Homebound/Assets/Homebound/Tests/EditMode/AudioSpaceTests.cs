using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Homebound.Editor.Audio;
using Homebound.Runtime.Audio;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Content;
using Homebound.Runtime.Locations;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 聲音第三輪（2026-12-10）的規則，不用進 Play Mode 就能檢查的部分：每個地點的殘響表、地點→地面、腳步的時間隨速度變、交談聲的大小隨人數變、距離的低通。
    /// </summary>
    public class AudioSpaceTests
    {
        static string[] LocationIds()
        {
            var library = AssetDatabase.LoadAssetAtPath<ContentLibrary>(SoundBuilder.LibraryPath);
            Assert.IsNotNull(library, "內容清單");
            return library.locations.Where(d => d != null).Select(d => d.id).ToArray();
        }

        [Test]
        public void RoomPresets_EveryLocationHasItsOwnSpace_WithTheRightCharacter()
        {
            string[] ids = LocationIds();
            Assert.GreaterOrEqual(ids.Length, 12, "地點都在內容清單裡");
            foreach (string id in ids)
            {
                RoomPreset p = RoomAcoustics.For(id);
                Assert.AreEqual(id, p.Id, $"{id}：有自己的殘響（不是預設的）");
                Assert.That(p.DecayTime, Is.InRange(0.2f, 4f), $"{id}：殘響時間");
                Assert.That(p.DecayHfRatio, Is.InRange(0.1f, 2f));
                Assert.That(p.Room, Is.InRange(-10000f, 0f));
                Assert.That(p.Reverb, Is.InRange(-10000f, 2000f));
                Assert.That(p.ReflectionsDelay, Is.InRange(0f, 0.3f));
                Assert.That(p.ReverbDelay, Is.InRange(0f, 0.1f));
                Assert.IsFalse(string.IsNullOrEmpty(p.Why), $"{id}：寫了理由");
            }
            // 性格：水族館最長、電影院很乾（很短）、電梯是很小的盒子（反射最早）、開放的地方（街道、公園）殘響最小
            RoomPreset aquarium = RoomAcoustics.For(AquariumSpec.LocationId), cinema = RoomAcoustics.For(CinemaSpec.LocationId),
                elevator = RoomAcoustics.For(CommuteLoop.ElevatorId), street = RoomAcoustics.For(CommuteLoop.StreetId), park = RoomAcoustics.For(ParkSpec.LocationId),
                car = RoomAcoustics.For(CommuteLoop.CarId), platform = RoomAcoustics.For(CommuteLoop.PlatformId), cafe = RoomAcoustics.For(CafeSpec.LocationId);
            foreach (string id in ids) Assert.GreaterOrEqual(aquarium.DecayTime, RoomAcoustics.For(id).DecayTime, $"水族館的殘響最長（{id}）");
            Assert.Less(cinema.DecayTime, cafe.DecayTime, "電影院比咖啡廳乾");
            Assert.LessOrEqual(cinema.DecayHfRatio, 0.5f, "電影院吸音：高頻散得快");
            foreach (string id in ids) Assert.LessOrEqual(elevator.ReflectionsDelay, RoomAcoustics.For(id).ReflectionsDelay, $"電梯的反射最早（{id}）");
            float Level(RoomPreset p) => p.Room + p.Reverb;
            foreach (RoomPreset indoor in new[] { car, cafe, cinema, elevator, aquarium })
            {
                Assert.Less(Level(street), Level(indoor), $"街道的殘響比 {indoor.Name} 小");
                Assert.Less(Level(park), Level(indoor), $"公園的殘響比 {indoor.Name} 小");
            }
            Assert.Greater(platform.DecayTime, car.DecayTime, "月台（半開放）的回聲拖得比車廂長");
            Assert.Less(Level(platform), Level(car), "但月台的殘響比車廂小（能量大部分跑掉）");
            Assert.Greater(car.DecayHfRatio, cafe.DecayHfRatio, "車廂比咖啡廳硬（金屬感），咖啡廳暖");
        }

        [Test]
        public void GroundSurfaces_EveryLocationWalksOnTheRightFloor()
        {
            Assert.AreEqual(GroundSurface.Hard, GroundSurfaces.ForLocation(CommuteLoop.PlatformId), "月台：磁磚、水泥");
            Assert.AreEqual(GroundSurface.TrainFloor, GroundSurfaces.ForLocation(CommuteLoop.CarId), "車廂：塑膠地墊");
            Assert.AreEqual(GroundSurface.TrainFloor, GroundSurfaces.ForLocation(GroundSurfaces.DepotCarId));
            Assert.AreEqual(GroundSurface.Wood, GroundSurfaces.ForLocation(CafeSpec.LocationId), "咖啡廳：木地板");
            Assert.AreEqual(GroundSurface.Wood, GroundSurfaces.ForLocation(RestaurantSpec.LocationId), "餐廳：木地板");
            Assert.AreEqual(GroundSurface.Carpet, GroundSurfaces.ForLocation(CinemaSpec.LocationId), "電影院：地毯");
            Assert.AreEqual(GroundSurface.Carpet, GroundSurfaces.ForLocation(AquariumSpec.LocationId), "水族館的展示廳：地毯");
            Assert.AreEqual(GroundSurface.Asphalt, GroundSurfaces.ForLocation(CommuteLoop.StreetId), "街道：柏油");
            Assert.AreEqual(GroundSurface.Gravel, GroundSurfaces.ForLocation(ParkSpec.LocationId), "公園：碎石步道");
            Assert.AreEqual(GroundSurface.Elevator, GroundSurfaces.ForLocation(CommuteLoop.ElevatorId), "電梯");
            Assert.AreEqual(GroundSurface.Elevator, GroundSurfaces.ForLocation(GroundSurfaces.ElevatorStuckId));
            Assert.AreEqual(GroundSurface.Wood, GroundSurfaces.ForLocation(CommuteLoop.RoomId), "他的住處：木質地板");
            Assert.AreEqual(GroundSurface.Hard, GroundSurfaces.At(CommuteLoop.RoomId, new Vector3(0f, 0f, HisRoomSpec.FlooringStartZ - 0.3f)), "他的住處的玄關：磁磚");
            Assert.AreEqual(GroundSurface.Wood, GroundSurfaces.At(CommuteLoop.RoomId, new Vector3(0f, 0f, HisRoomSpec.FlooringStartZ + 1f)));
            // 第八批的新去處（聲音第四輪重新訂：三種新地面）
            Vector3 onPromenade = new Vector3(0f, 0f, BeachSpec.PromenadeSeaZ / 2f);
            Vector3 onLookout = new Vector3((BeachSpec.LookoutXMin + BeachSpec.LookoutXMax) / 2f, 0f, BeachSpec.LookoutSeaZ - 0.5f);
            Vector3 onSand = new Vector3(BeachSpec.PromenadeWestX - 3f, 0f, 2f);
            Vector3 onEntry = BeachSpec.StartSpot;
            Assert.AreEqual(GroundSurface.Boardwalk, GroundSurfaces.At(BeachSpec.LocationId, onPromenade), "海邊的木棧道");
            Assert.AreEqual(GroundSurface.Boardwalk, GroundSurfaces.At(BeachSpec.LocationId, onLookout), "看夕陽的展望台也是木棧道");
            Assert.AreEqual(GroundSurface.Boardwalk, GroundSurfaces.At(BeachSpec.LocationId, onEntry), "從松林進來的小路也是木棧道（BeachSpec：入口的小路是木棧道）");
            Assert.AreEqual(GroundSurface.Sand, GroundSurfaces.At(BeachSpec.LocationId, onSand), "西端的沙地：沙");
            Assert.AreEqual(GroundSurface.Sand, GroundSurfaces.At(BeachSpec.LocationId, BeachSpec.ShellsPlayer), "撿貝殼的地方：沙");
            Assert.AreEqual(GroundSurface.Hard, GroundSurfaces.ForLocation(DepartmentStoreSpec.LocationId), "百貨：地磚、石材");
            Assert.AreEqual(GroundSurface.Hard, GroundSurfaces.At(DepartmentStoreSpec.LocationId, DepartmentStoreSpec.StartSpot), "百貨的主走道：石材");
            Vector3 books = new Vector3((DepartmentStoreSpec.MainAisleHalfWidth + DepartmentStoreSpec.HalfWidth) / 2f, 0f, (DepartmentStoreSpec.CrossAisleNorthZ + DepartmentStoreSpec.Depth) / 2f);
            Assert.AreEqual(GroundSurface.Wood, GroundSurfaces.At(DepartmentStoreSpec.LocationId, books), "百貨的書店角：橡木地板");
            Assert.AreEqual(GroundSurface.Asphalt, GroundSurfaces.ForLocation(GroundSurfaces.AmusementParkId), "遊樂園：連鎖磚的廣場（室外的硬地、有砂粒）");
            Assert.AreEqual(GroundSurface.TrainFloor, GroundSurfaces.At(AmusementParkSpec.LocationId, AmusementParkSpec.GondolaInsideSpot), "摩天輪的車廂：金屬地板上的橡膠墊");
            Assert.AreEqual(GroundSurface.Carpet, GroundSurfaces.ForLocation(GroundSurfaces.ArcadeId), "電玩場所：地毯");
            Assert.AreEqual(GroundSurface.Leaves, GroundSurfaces.ForLocation(GroundSurfaces.HillTrailId), "山上的步道：土和落葉");
            Assert.AreEqual(AmusementParkSpec.LocationId, GroundSurfaces.AmusementParkId, "遊樂園的 id 用它的 Spec");
            Assert.AreEqual(ArcadeSpec.LocationId, GroundSurfaces.ArcadeId, "電玩場所的 id 用它的 Spec");
            // 每一種地面都有自己的一組聲音
            Assert.AreEqual(Sounds.Steps.Length, System.Enum.GetValues(typeof(GroundSurface)).Length);
            Assert.AreEqual(Sounds.Steps.Length, Sounds.Steps.Distinct().Count());
            foreach (string id in LocationIds())
                Assert.IsNotNull(GroundSurfaces.StepSound(GroundSurfaces.ForLocation(id)), id);
        }

        [Test]
        public void FootstepTiming_StrideCadenceAndHeelToToe_FollowTheSpeed()
        {
            Assert.AreEqual(FootstepAudio.StepLength, FootstepAudio.StrideFor(FootstepAudio.WalkSpeed), 1e-4f, "走路的速度：一步 0.8 公尺");
            float slow = 1.0f, vr = 1.2f, desk = FootstepAudio.WalkSpeed, fast = 2.0f;
            // Grieve：步幅 ∝ 速度^0.42 → 快的時候步幅大、每秒的步數也多
            Assert.Less(FootstepAudio.StrideFor(slow), FootstepAudio.StrideFor(fast));
            Assert.Less(slow / FootstepAudio.StrideFor(slow), fast / FootstepAudio.StrideFor(fast), "快的時候每秒的步數多");
            float cadence = desk / FootstepAudio.StrideFor(desk);
            Assert.That(cadence, Is.InRange(1.8f, 2.2f), "1.6 m/s 每秒約 2 步（約每分鐘 120 步）");
            // 腳跟到前腳掌：慢的時候長、快的時候短，50–130 毫秒
            Assert.Greater(FootstepAudio.HeelToToe(vr), FootstepAudio.HeelToToe(desk));
            Assert.Greater(FootstepAudio.HeelToToe(desk), FootstepAudio.HeelToToe(fast));
            foreach (float v in new[] { 0.6f, slow, vr, desk, fast, 3f })
                Assert.That(FootstepAudio.HeelToToe(v), Is.InRange(0.05f, 0.13f), $"{v} m/s");
            Assert.AreEqual(0.08f, FootstepAudio.HeelToToe(desk), 0.012f, "1.6 m/s 約 80 毫秒");
            // 力度：快的時候重一點
            Assert.Less(FootstepAudio.WeightFor(slow), FootstepAudio.WeightFor(desk));
            Assert.AreEqual(1f, FootstepAudio.WeightFor(desk), 1e-4f);
        }

        [Test]
        public void ChatterLevels_NobodyIsSilent_MorePeopleIsLouderAndFuller()
        {
            const int capacity = 24;
            PlaceAmbience.ChatterLevels(0, capacity, out float n0, out float f0);
            Assert.AreEqual(0f, n0, "沒有人：沒有交談聲（只剩底噪）");
            Assert.AreEqual(0f, f0);
            float lastNear = 0f, lastFar = 0f, lastTotal = 0f;
            for (int people = 1; people <= capacity; people++)
            {
                PlaceAmbience.ChatterLevels(people, capacity, out float near, out float far);
                Assert.GreaterOrEqual(near, lastNear - 1e-5f, $"{people} 人：近的那層不會變小");
                Assert.GreaterOrEqual(far, lastFar - 1e-5f, $"{people} 人：遠的那層不會變小");
                float total = near * near + far * far;
                Assert.Greater(total, lastTotal - 1e-6f, $"{people} 人：整體越來越大");
                if (people <= 4) Assert.AreEqual(0f, far, $"{people} 人：只有近的兩桌");
                lastNear = near;
                lastFar = far;
                lastTotal = total;
            }
            PlaceAmbience.ChatterLevels(capacity, capacity, out float full, out float fullFar);
            Assert.AreEqual(1f, full, 1e-4f, "坐滿：近的那層全音量");
            Assert.AreEqual(1f, fullFar, 1e-4f, "坐滿：遠的那層全音量");
            // 人數加倍，整體大約大 3–6 dB（說話的人加倍＋一點 Lombard 效應）
            PlaceAmbience.ChatterLevels(6, capacity, out float n6, out float f6);
            PlaceAmbience.ChatterLevels(12, capacity, out float n12, out float f12);
            float db = 10f * Mathf.Log10((n12 * n12 + f12 * f12) / (n6 * n6 + f6 * f6));
            Assert.That(db, Is.InRange(2f, 9f), $"6 → 12 人大 {db:F1} dB");
        }

        [Test]
        public void DistanceLowPass_FarSoundsLoseTheirHighs()
        {
            Assert.AreEqual(22000f, AudioService.DistanceCutoff(1f));
            Assert.AreEqual(22000f, AudioService.DistanceCutoff(3f), "3 公尺以內不濾");
            float last = 22000f;
            foreach (float d in new[] { 5f, 10f, 20f, 40f, 60f })
            {
                float c = AudioService.DistanceCutoff(d);
                Assert.Less(c, last, $"{d} 公尺：越遠越悶");
                last = c;
            }
            Assert.That(AudioService.DistanceCutoff(60f), Is.InRange(2500f, 5000f), "60 公尺（遠處的列車）只剩 3–4 kHz 以下");
            // 純粹的空氣吸收（ISO 9613-1）比這個小：20 °C、50%、8 kHz 每公尺約 0.1 dB
            Assert.That(AudioAnalysis.AirAbsorptionDbPerMeter(8000.0), Is.InRange(0.05, 0.2));
            Assert.Less(AudioAnalysis.AirAbsorptionDbPerMeter(1000.0), 0.01);
        }
    }
}
