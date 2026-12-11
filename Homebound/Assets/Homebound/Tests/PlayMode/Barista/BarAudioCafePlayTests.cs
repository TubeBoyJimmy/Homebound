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
using Homebound.Runtime.Barista;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Events;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Save;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 第八批 barsfx：咖啡廳真的吧台（Boot 場景、遊戲的聲音服務，測試裡靜音）——吧台掛著吧台的聲音；矮門關著（沒有人在用）時沒有循環；
    /// 一日店長、星期六打工開店（E14BarShift.OpenBar：兩個都走這一個）時整理吧台不出聲；收店、換地點時沒有殘留的循環。
    /// </summary>
    public class BarAudioCafePlayTests
    {
        const float Step = 1f / 30f;
        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();
        string _savePath;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savePath = Path.Combine(Application.temporaryCachePath, "【自動測試】barsfx_" + System.Guid.NewGuid().ToString("N") + ".json");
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
            if (File.Exists(_savePath)) File.Delete(_savePath);
            SaveSlot.PathOverride = null;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            LocationTestUtil.DestroyAllLocations();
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

        static IEnumerator Frames(float gameSeconds)
        {
            for (float t = 0f; t < gameSeconds; t += Step) yield return null;
        }

        List<LoopStatus> BarLoops()
        {
            var all = new List<LoopStatus>();
            Root.Audio.GetActiveLoops(all);
            return all.Where(l => !l.Stopping && l.Key.StartsWith("bar.", System.StringComparison.Ordinal)).ToList();
        }

        [UnityTest]
        public IEnumerator CafeBar_HasItsSound_ClosedIsQuiet_OpeningTheShiftIsQuiet_ClosingAndLeavingLeaveNoLoops()
        {
            yield return Enter(CafeSpec.LocationId);
            Time.captureDeltaTime = Step;
            CafeBar bar = CafeBar.Current;
            Assert.IsNotNull(bar, "咖啡廳的吧台");
            Assert.IsNotNull(bar.BarAudio, "吧台掛著吧台的聲音");
            Assert.AreSame(bar.Station, bar.BarAudio.Station);
            Assert.IsFalse(bar.IsOpen, "平常矮門關著");
            // 關著：器材動了也沒有循環（沒有人在用）
            bar.Station.Ek43.AddBeans(30f);
            bar.Station.Ek43.Toggle();
            yield return Frames(2.5f);
            Assert.AreEqual(0, BarLoops().Count, "吧台關著：沒有循環");
            // 開店（一日店長、星期六打工都走這一個）：門打開、器材歸位——整理吧台不出聲
            long from = Root.Audio.LastSequence;
            E14BarShift.OpenBar(Root);
            yield return null;
            Assert.IsTrue(bar.IsOpen, "開店了");
            var requests = new List<SoundRequest>();
            Root.Audio.GetRequestsSince(from, requests);
            string[] placing = { Sounds.BarCupCounter, Sounds.BarCupTray, Sounds.BarCupWarmer, Sounds.BarCappaSaucer, Sounds.BarPfLock, Sounds.BarPitcherTap, Sounds.BarReadyBell };
            Assert.AreEqual(0, requests.Count(r => placing.Contains(r.Id)), "開店整理吧台：沒有一大串杯子的聲音（" + string.Join("、", requests.Select(r => r.Id)) + "）");
            yield return Frames(0.5f);
            Assert.Greater(BarLoops().Count, 0, "開店了：還在磨的 EK43 聽得到");
            Assert.Greater(Root.Audio.RequestCount(BarAudioSpec.Ek43Grind), 0, "研磨的循環");
            // 收店：門關上，循環都停
            E14BarShift.CloseBar(Root);
            yield return null;
            yield return null;
            Assert.IsFalse(bar.IsOpen);
            Assert.AreEqual(0, BarLoops().Count, "收店：沒有殘留的循環");
            // 再開、磨豆，然後直接換地點
            E14BarShift.OpenBar(Root);
            bar.Station.Ek43.AddBeans(30f);
            if (!bar.Station.Ek43.On) bar.Station.Ek43.Toggle();
            yield return Frames(2.5f);
            Assert.Greater(BarLoops().Count, 0, "又在磨了");
            Time.captureDeltaTime = 0f;
            yield return Enter(ParkSpec.LocationId);
            yield return null;
            Assert.AreEqual(0, BarLoops().Count, "換地點：沒有殘留的循環");
        }
    }
}
