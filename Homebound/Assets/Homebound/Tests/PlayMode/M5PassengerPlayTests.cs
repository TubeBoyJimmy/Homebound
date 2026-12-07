using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.DebugTools;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Player;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// M5 背景乘客：人數設定、只在有乘客的公共地點（R18）、全部是成年人的身高（R1–R3）、不能互動但會擋住準心和走路（R12–R14）、
    /// 女主角周圍留空、坐在乘客旁邊是可以的，以及擁擠時玩家仍然走得到她、員工證掉落處和每道車門。
    /// 整組跑兩遍（2026-12-07）：乘客母版（這台電腦有模型檔時），以及強制用人偶（沒有模型檔的電腦就是這個樣子）。
    /// 沒有模型檔時兩遍都是人偶。
    /// </summary>
    [TestFixture(false)]
    [TestFixture(true)]
    public class M5PassengerPlayTests
    {
        readonly bool _mannequins;

        public M5PassengerPlayTests(bool mannequins)
        {
            _mannequins = mannequins;
        }

        GameRoot Root => Object.FindAnyObjectByType<GameRoot>();

        IEnumerator Boot(PassengerDensity? density)
        {
            PassengerCrowd.DensityOverride = density;
            PassengerModelBank.ForceFallback = _mannequins;
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            yield return null;
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            PassengerModelBank.ForceFallback = false;
        }

        [UnityTest]
        public IEnumerator Boot_DefaultDensity_HasSomeAdultPassengers_AndNoneNearHer()
        {
            yield return Boot(null);
            PassengerCrowd crowd = Root.Passengers;
            Assert.AreEqual(PassengerCrowd.DefaultDensity, crowd.Density);
            Assert.AreEqual(PassengerDensity.Some, crowd.Density, "開機預設「有空位」，不是尖峰滿員");
            Assert.Greater(crowd.Count, 10, "有空位時車上應該有十幾二十個人");
            Assert.IsTrue(crowd.HasModel, "內容清單要指定乘客模型");
            if (_mannequins) Assert.IsFalse(crowd.UsingMasters, "強制用人偶時不能出現母版");

            LocationSpawnPoint heroine = Root.Location.FindSpawn(TrainCarLocation.HeroineDefaultSpawnId);
            foreach (CharacterBody p in crowd.Passengers)
            {
                float height = PassengerCrowd.HeightOf(p);
                Assert.GreaterOrEqual(height, PassengerModelBank.MinHeight - 1e-3f, "乘客都是成年人的身高（R1–R3）");
                Assert.LessOrEqual(height, PassengerModelBank.MaxHeight + 1e-3f);
                // 人偶的身高＝人偶原本的身高 × 縮放（母版另外用網格量，見 M5PassengerMasterPlayTests）
                if (!crowd.UsingMasters) Assert.AreEqual(p.transform.lossyScale.y * PassengerLook.ModelHeight, height, 1e-3f);
                Vector3 where = p.IsSeated ? p.Seat.SitPosition : p.transform.position;
                Assert.GreaterOrEqual(Flat(where - heroine.Position).magnitude, PassengerCrowd.HeroineClearance - 1e-3f,
                    $"她周圍 {PassengerCrowd.HeroineClearance} 公尺內不放乘客：{where}");
            }
        }

        [UnityTest]
        public IEnumerator Passengers_AreNotInteractable_ButBlockTheCrosshair()
        {
            yield return Boot(PassengerDensity.Crowded);
            CharacterBody seated = Root.Passengers.Passengers.First(p => p.IsSeated);
            Assert.IsNull(seated.GetComponentInParent<IInteractable>(), "乘客不是可以互動的對象（R12–R14）");
            Assert.IsNull(seated.GetComponentInChildren<IInteractable>());

            // 站在座位前方的走道看座位：座位被坐著的乘客擋住，準心不會穿過乘客對到座位
            SeatSpot seat = seated.Seat;
            FirstPersonController player = Root.PlayerController;
            player.transform.position = LocationRoot.CurrentWalkable.Clamp(seat.StandPosition);
            player.FaceTowards(seat.SeatCenter + Vector3.up * 0.2f);
            Physics.SyncTransforms();
            Assert.AreNotSame(seat, DesktopAim.FindTarget(player.Camera), "準心不會穿過乘客對到他坐的座位");
            Assert.IsFalse(seat.CanSit(out string reason), "乘客坐的座位不能坐");
            StringAssert.Contains("有人", reason);
        }

        [UnityTest]
        public IEnumerator Player_CannotWalkThroughAStandingPassenger()
        {
            yield return Boot(PassengerDensity.Crowded);
            IWalkableArea walkable = LocationRoot.CurrentWalkable;
            CharacterBody standing = null;
            Vector3 from = Vector3.zero;
            // 找一個站著的乘客，以及他周圍 0.9–1.3 公尺內一個走得到、而且不在任何人範圍裡的起點
            foreach (CharacterBody candidate in Root.Passengers.Passengers.Where(p => !p.IsSeated))
            {
                for (int i = 0; i < 32 && standing == null; i++)
                {
                    float angle = i * Mathf.PI * 2f / 16f;
                    float radius = i < 16 ? 0.9f : 1.3f;
                    Vector3 spot = candidate.transform.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                    if (!walkable.Contains(spot) || !PlayerSpace.IsFree(spot)) continue;
                    standing = candidate;
                    from = spot;
                }
                if (standing != null) break;
            }
            Assert.IsNotNull(standing, "應該有一個站著的乘客，旁邊有空地可以走過去");
            Vector3 target = standing.transform.position;
            var zone = standing.GetComponent<PassengerPresence>();
            Vector3 p = from;
            float closest = float.MaxValue;
            for (int i = 0; i < 200; i++)
            {
                Vector3 step = target - p;
                step.y = 0f;
                if (step.sqrMagnitude < 1e-6f) break;
                p = FirstPersonController.ResolveMove(p, step.normalized * 0.02f);
                closest = Mathf.Min(closest, zone.HorizontalDistanceTo(p));
            }
            Assert.GreaterOrEqual(closest, zone.KeepOutRadius - 0.001f, "不能走進乘客的範圍");
        }

        [UnityTest]
        public IEnumerator Player_CanSitNextToASeatedPassenger()
        {
            yield return Boot(PassengerDensity.Some);
            var occupied = new HashSet<SeatSpot>(Root.Passengers.Passengers.Where(p => p.IsSeated).Select(p => p.Seat));
            SeatSpot free = Object.FindObjectsByType<SeatSpot>()
                .Where(s => !s.IsOccupied && s.CanSit(out _))
                .FirstOrDefault(s => occupied.Any(o => Vector3.Distance(o.SeatCenter, s.SeatCenter) < TrainCarSpec.SeatWidth + 0.01f));
            Assert.IsNotNull(free, "應該有一個空位旁邊坐著乘客、而且可以坐");
            Assert.IsTrue(free.CanSit(out string reason), reason);
        }

        /// <summary>
        /// 擁擠時（最壞的情況）玩家還是走得到她、員工證會掉的地方，以及每一道車門。
        /// 用 5 公分的格子從起點往外擴（只走可走範圍、不進任何人的走路範圍），看目標附近有沒有走得到的格子。
        /// </summary>
        [UnityTest]
        public IEnumerator Crowded_PlayerCanStillReachHer_TheBadgeSpot_AndEveryDoor()
        {
            yield return Boot(PassengerDensity.Crowded);
            Assert.Greater(Root.Passengers.Count, 60, "擁擠時應該有很多人");
            HashSet<Vector2Int> reachable = Flood(Vector3.zero, 0.05f);

            LocationSpawnPoint heroine = Root.Location.FindSpawn(TrainCarLocation.HeroineDefaultSpawnId);
            Assert.IsTrue(AnyReachableWithin(reachable, heroine.Position, 0.75f, 0.05f), "走得到她面前（她的範圍邊緣）");
            Vector3 badge = heroine.Position + heroine.Facing * Vector3.forward * 0.55f;
            Assert.IsTrue(AnyReachableWithin(reachable, badge, 0.6f, 0.05f), "走得到 E1 員工證會掉的地方附近");
            foreach (float door in TrainCarSpec.DoorCenters)
                foreach (int side in new[] { -1, 1 })
                    Assert.IsTrue(AnyReachableWithin(reachable, new Vector3(side * 1.1f, 0f, door), 0.15f, 0.05f),
                        $"走得到車門（{(side > 0 ? "右" : "左")}側 z={door:F2}）");
        }

        [UnityTest]
        public IEnumerator F7_CyclesDensity_AndTheSameDayGivesTheSameSeats()
        {
            yield return Boot(PassengerDensity.Empty);
            PassengerCrowd crowd = Root.Passengers;
            GameState state = Root.State;
            Assert.AreEqual(0, crowd.Count);
            int previous = 0;
            foreach (PassengerDensity expected in new[] { PassengerDensity.Few, PassengerDensity.Some, PassengerDensity.Crowded })
            {
                Assert.AreEqual(expected, DebugOverlay.CyclePassengerDensity(crowd, state));
                yield return null;
                Assert.Greater(crowd.Count, previous, $"{expected} 的人數要比上一種多");
                previous = crowd.Count;
            }
            Assert.AreEqual(PassengerDensity.Empty, DebugOverlay.CyclePassengerDensity(crowd, state));
            yield return null;
            Assert.AreEqual(0, crowd.Count);
            Assert.IsFalse(Object.FindObjectsByType<SeatSpot>().Any(s => s.IsOccupied), "清掉乘客後座位都空出來");

            crowd.Populate(Root.Location, PassengerDensity.Some, state.Seed, state.Clock.Day);
            var first = SeatSet();
            crowd.Populate(Root.Location, PassengerDensity.Some, state.Seed, state.Clock.Day);
            CollectionAssert.AreEquivalent(first, SeatSet(), "同一份存檔、同一天，乘客坐的位置一樣");
            crowd.Populate(Root.Location, PassengerDensity.Some, state.Seed, state.Clock.Day + 1);
            CollectionAssert.AreNotEquivalent(first, SeatSet(), "換一天，乘客坐的位置不一樣");
        }

        [UnityTest]
        public IEnumerator PrivateLocations_NeverGetPassengers_R18()
        {
            yield return Boot(PassengerDensity.Empty);
            PassengerCrowd crowd = Root.Passengers;
            Object.Destroy(Root.Location.gameObject);
            yield return null;

            var definition = ScriptableObject.CreateInstance<LocationDefinition>();
            definition.id = "test_private_room";
            definition.displayName = "【自動測試】Private 房間";
            definition.privacy = LocationPrivacy.Private;
            definition.hasPassengers = false;
            LocationRoot room = LocationTestUtil.BuildStandalone<LocationContractPlayTests.TestRoomLocation>(definition: definition);
            yield return null;
            crowd.Populate(room, PassengerDensity.Crowded, 1, 0);
            Assert.AreEqual(0, crowd.Count, "Private 地點沒有乘客");

            // 就算定義檔寫錯（Private 又掛乘客），也不會放乘客
            definition.hasPassengers = true;
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("R18"));
            crowd.Populate(room, PassengerDensity.Crowded, 1, 0);
            Assert.AreEqual(0, crowd.Count, "Private 地點一律沒有乘客（R18）");
            Object.Destroy(definition);
        }

        HashSet<SeatSpot> SeatSet()
        {
            return new HashSet<SeatSpot>(Root.Passengers.Passengers.Where(p => p.IsSeated).Select(p => p.Seat));
        }

        /// <summary>從起點往外擴：可走範圍內、而且不在任何人的走路範圍裡的格子。</summary>
        static HashSet<Vector2Int> Flood(Vector3 start, float cell)
        {
            IWalkableArea walkable = LocationRoot.CurrentWalkable;
            var seen = new HashSet<Vector2Int>();
            var queue = new Queue<Vector2Int>();
            var first = new Vector2Int(Mathf.RoundToInt(start.x / cell), Mathf.RoundToInt(start.z / cell));
            seen.Add(first);
            queue.Enqueue(first);
            var steps = new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
            while (queue.Count > 0)
            {
                Vector2Int c = queue.Dequeue();
                foreach (Vector2Int d in steps)
                {
                    Vector2Int n = c + d;
                    if (seen.Contains(n)) continue;
                    var p = new Vector3(n.x * cell, 0f, n.y * cell);
                    if (!walkable.Contains(p) || !PlayerSpace.IsFree(p)) continue;
                    seen.Add(n);
                    queue.Enqueue(n);
                }
            }
            return seen;
        }

        static bool AnyReachableWithin(HashSet<Vector2Int> reachable, Vector3 target, float radius, float cell)
        {
            foreach (Vector2Int c in reachable)
                if (Flat(new Vector3(c.x * cell, 0f, c.y * cell) - target).magnitude <= radius) return true;
            return false;
        }

        static Vector3 Flat(Vector3 v)
        {
            return new Vector3(v.x, 0f, v.z);
        }
    }
}
