using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using S = Homebound.Runtime.Locations.AquariumSpec;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 水族館第三版（2026-12-10）的參觀的人：走真的乘客流程（Boot 場景 → 換到水族館 → 乘客系統放人；這台電腦有乘客母版時是真的人物模型），
    /// 檢查放出來的人：站著的不穿牆、不穿缸、不站進長凳、彼此不重疊、面向站位的方向；坐著的坐在長凳上、身體不穿牆不穿缸；
    /// 「有空位」（水族館的人數）時站著的比坐著的多，約會的兩格空著。人數放到「擁擠」再檢查一次（所有的站位幾乎都用上）。
    /// </summary>
    public class AquariumVisitorPlayTests
    {
        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();

        IEnumerator BootIntoTheAquarium()
        {
            PassengerCrowd.DensityOverride = PassengerDensity.Some;
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            yield return null;
            yield return null;
            LocationDefinition definition = Root.Content.FindLocation(S.LocationId);
            Assert.IsNotNull(definition, "內容清單裡沒有水族館");
            Assert.IsTrue(Root.Locations.TryEnter(definition, LocationRoot.DefaultSpawnId, out string why), why);
            float deadline = Time.realtimeSinceStartup + 15f;
            yield return null;
            while (Root.Locations.IsTransitioning && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsFalse(Root.Locations.IsTransitioning, "換地點應該在幾秒內完成");
            Assert.AreEqual(S.LocationId, Root.Location.Id);
            yield return null;
            Physics.SyncTransforms();
        }

        [TearDown]
        public void TearDown()
        {
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
        }

        /// <summary>水族館自己的實心東西（牆、水槽、長凳、壓克力；不含地板、座墊）。</summary>
        static bool IsSolid(Collider c, LocationRoot location)
        {
            if (!c.transform.IsChildOf(location.transform)) return false;
            if (c.transform.parent == null || c.transform.parent.name != AquariumLocation.SolidsGroupName) return false;
            return c.name != AquariumHall.FloorName;
        }

        /// <summary>這個人的身體（膠囊，半徑 0.18 m、0.3–1.5 m 高；坐著的從座面以上算）碰到的實心東西（坐著的不算自己的長凳）。</summary>
        static List<string> Touching(CharacterBody body, LocationRoot location)
        {
            Vector3 p = body.transform.position;
            float bottom = body.IsSeated ? S.SeatHeight + 0.08f : 0.30f;
            float top = body.IsSeated ? 1.20f : 1.50f;
            Vector3 center = body.IsSeated ? new Vector3(body.Seat.HipsPoint.x, 0f, body.Seat.HipsPoint.z) : new Vector3(p.x, 0f, p.z);
            Collider[] hits = Physics.OverlapCapsule(center + Vector3.up * bottom, center + Vector3.up * top, 0.18f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            var names = new List<string>();
            foreach (Collider c in hits)
            {
                if (!IsSolid(c, location)) continue;
                if (body.IsSeated && S.Benches.Any(b => b.Name == c.name)) continue;
                names.Add(c.name);
            }
            return names;
        }

        IEnumerator CheckVisitors(PassengerDensity density, bool expectMoreStanding)
        {
            PassengerCrowd crowd = Root.Passengers;
            LocationRoot location = Root.Location;
            crowd.Populate(location, density, Root.State.Seed, Root.State.Clock.Day);
            yield return null;
            yield return null;
            Physics.SyncTransforms();
            if (!crowd.HasModel || crowd.Count == 0) Assert.Ignore("這台電腦沒有乘客的模型（人偶也沒有）：在有模型的地方跑");

            List<CharacterBody> standing = crowd.Passengers.Where(p => p != null && !p.IsSeated).ToList();
            List<CharacterBody> seated = crowd.Passengers.Where(p => p != null && p.IsSeated).ToList();
            Debug.Log($"水族館（{PassengerCrowd.DisplayName(density)}）：站著 {standing.Count} 人、坐著 {seated.Count} 人（母版：{crowd.UsingMasters}）");
            if (expectMoreStanding) Assert.Greater(standing.Count, seated.Count, "大部分站著看缸，少數坐著");

            var spots = location.PassengerSpots.ToList();
            foreach (CharacterBody body in standing)
            {
                Vector3 p = body.transform.position;
                PassengerSpot spot = spots.OrderBy(s => Vector3.Distance(s.Position, new Vector3(p.x, 0f, p.z))).First();
                Assert.Less(Vector3.Distance(spot.Position, new Vector3(p.x, 0f, p.z)), 0.05f, $"站著的人 {body.name} 站在站位上");
                Vector3 forward = Vector3.ProjectOnPlane(body.transform.forward, Vector3.up).normalized;
                Assert.Less(Vector3.Angle(forward, spot.Facing * Vector3.forward), 2f, $"{body.name} 面向站位的方向（看著水槽或大窗）");
                List<string> touching = Touching(body, location);
                Assert.IsEmpty(touching, $"站著的人 {body.name} {p:F2} 的身體碰到：{string.Join("、", touching)}");
            }
            for (int i = 0; i < standing.Count; i++)
                for (int j = i + 1; j < standing.Count; j++)
                {
                    float d = Vector3.Distance(standing[i].transform.position, standing[j].transform.position);
                    Assert.GreaterOrEqual(d, 0.9f, $"{standing[i].name} 和 {standing[j].name} 站得太近（{d:F2} m）");
                }
            foreach (CharacterBody body in seated)
            {
                Assert.IsNotNull(body.Seat);
                Assert.AreNotEqual(S.HeroineDateSeatName, body.Seat.name, "約會的座位空著");
                Assert.AreNotEqual(S.PlayerDateSeatName, body.Seat.name, "約會的座位空著");
                List<string> touching = Touching(body, location);
                Assert.IsEmpty(touching, $"坐著的人 {body.name} 的身體碰到：{string.Join("、", touching)}");
            }
            // 每一個人（含坐著的）都在可走範圍或長凳上，不在牆裡、水槽裡
            foreach (CharacterBody body in crowd.Passengers)
            {
                Vector3 p = body.transform.position;
                Assert.IsTrue(S.Rooms.Any(r => r.Contains(new Vector3(p.x, 0f, p.z), 0.2f)), $"{body.name} {p:F2} 在某個房間裡（離牆 0.2 m 以上）");
            }
        }

        [UnityTest]
        public IEnumerator AtTheAquariumsDensity_MostVisitorsStand_AndNobodyIsInsideAWallATankOrABench()
        {
            yield return BootIntoTheAquarium();
            Assert.AreEqual(PassengerDensity.Some, Root.Passengers.TargetDensity, "水族館：有空位");
            yield return CheckVisitors(PassengerDensity.Some, expectMoreStanding: true);
        }

        [UnityTest]
        public IEnumerator EvenWhenCrowded_NobodyIsInsideAWallATankOrABench_OrInsideSomeoneElse()
        {
            yield return BootIntoTheAquarium();
            yield return CheckVisitors(PassengerDensity.Crowded, expectMoreStanding: true);
        }
    }
}
