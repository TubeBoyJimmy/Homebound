using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Homebound.Runtime.Locations;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// M2.5 車廂的尺寸與配置（DESIGN.md §5 M2.5）：配置互不重疊、數字對得上參考值、
    /// 玩家可以走的範圍（走道、門區）把座位和車門擋在外面。
    /// </summary>
    public class TrainCarSpecTests
    {
        [Test]
        public void FourDoorsPerSide_PlacedSymmetrically()
        {
            float[] doors = TrainCarSpec.DoorCenters;
            Assert.AreEqual(TrainCarSpec.DoorsPerSide, doors.Length);
            for (int i = 0; i < doors.Length; i++)
                Assert.AreEqual(-doors[i], doors[doors.Length - 1 - i], 1e-4f, "車門要對稱");
        }

        [Test]
        public void EachSide_HasThreeSevenSeatBenchesAndTwoThreeSeatPriorityBenches()
        {
            TrainCarSpec.BenchLayout[] benches = TrainCarSpec.Benches;
            Assert.AreEqual(3, benches.Count(b => b.Seats == 7 && !b.Priority));
            Assert.AreEqual(2, benches.Count(b => b.Seats == 3 && b.Priority));
            Assert.AreEqual(27, benches.Sum(b => b.Seats), "單側 27 個座位，整節 54 個");
        }

        [Test]
        public void BenchesPartitionsAndDoors_DoNotOverlap_AndFitInTheCar()
        {
            var spans = new List<(float a, float b, string what)>();
            foreach (TrainCarSpec.BenchLayout bench in TrainCarSpec.Benches)
            {
                spans.Add((bench.StartZ, bench.EndZ, "長椅"));
                foreach (float z in bench.PartitionZs())
                    spans.Add((z - TrainCarSpec.PartitionThickness / 2f, z + TrainCarSpec.PartitionThickness / 2f, "擋板"));
            }
            foreach (float d in TrainCarSpec.DoorCenters)
                spans.Add((d - TrainCarSpec.DoorWidth / 2f, d + TrainCarSpec.DoorWidth / 2f, "車門"));

            spans.Sort((x, y) => x.a.CompareTo(y.a));
            for (int i = 1; i < spans.Count; i++)
                Assert.LessOrEqual(spans[i - 1].b, spans[i].a + 1e-4f, $"{spans[i - 1].what} 和 {spans[i].what} 重疊");
            Assert.GreaterOrEqual(spans[0].a, -TrainCarSpec.HalfLength);
            Assert.LessOrEqual(spans[spans.Count - 1].b, TrainCarSpec.HalfLength);
        }

        [Test]
        public void EveryLongBench_HasAPartitionAtBothEnds_PriorityBenchesOnlyTowardTheDoor()
        {
            foreach (TrainCarSpec.BenchLayout bench in TrainCarSpec.Benches)
            {
                List<float> partitions = bench.PartitionZs().ToList();
                if (!bench.Priority)
                {
                    Assert.AreEqual(2, partitions.Count);
                    continue;
                }
                Assert.AreEqual(1, partitions.Count);
                float nearestDoor = TrainCarSpec.DoorCenters.OrderBy(d => Mathf.Abs(d - partitions[0])).First();
                Assert.Less(Mathf.Abs(nearestDoor - partitions[0]), TrainCarSpec.DoorWidth, "優先席的擋板在靠門那一端");
            }
        }

        [Test]
        public void Dimensions_MatchTheReferenceValues()
        {
            Assert.AreEqual(0.46f, TrainCarSpec.SeatWidth, 1e-4f, "每人座位寬 460 公釐（E235）");
            Assert.AreEqual(0.43f, TrainCarSpec.SeatDepth, 1e-4f, "座面深度 430 公釐（E233）");
            Assert.AreEqual(1.678f, TrainCarSpec.LuggageRackHeight, 1e-4f, "行李架 1678 公釐（E235）");
            Assert.AreEqual(1.628f, TrainCarSpec.PriorityRackHeight, 1e-4f, "優先席上方 1628 公釐（E235）");
            Assert.Less(TrainCarSpec.InteriorWidth, 2.95f, "車內寬要小於車體外寬 2.95 公尺");
            Assert.That(TrainCarSpec.SeatSurfaceHeight, Is.InRange(0.42f, 0.47f), "座面高度：參考 420 公釐，遊戲調高到 460");
            Assert.That(TrainCarSpec.StrapHandleBottom, Is.InRange(1.55f, 1.70f));
        }

        [Test]
        public void Walkable_AisleKeepsAMarginFromTheSeats_DoorZonesReachTheDoors()
        {
            float partitionFront = TrainCarSpec.HalfWidth - TrainCarSpec.PartitionDepth;
            Assert.AreEqual(TrainCarSpec.SeatEdgeMargin, partitionFront - TrainCarSpec.AisleHalfWidth, 1e-4f);
            Assert.Greater(TrainCarSpec.DoorZoneHalfWidth, TrainCarSpec.AisleHalfWidth);

            Vector3 inSeats = TrainCarSpec.ClampToWalkable(new Vector3(1.3f, 0f, 0f));
            Assert.AreEqual(TrainCarSpec.AisleHalfWidth, inSeats.x, 1e-4f, "不能走進座位");
            float door = TrainCarSpec.DoorCenters[2];
            Vector3 atDoor = TrainCarSpec.ClampToWalkable(new Vector3(1.39f, 0f, door));
            Assert.AreEqual(TrainCarSpec.DoorZoneHalfWidth, atDoor.x, 1e-4f, "門前可以走到門邊，但不能穿過車門");
            Vector3 pastEnd = TrainCarSpec.ClampToWalkable(new Vector3(0f, 0f, 50f));
            Assert.AreEqual(TrainCarSpec.HalfLength - TrainCarSpec.EndMargin, pastEnd.z, 1e-4f);
        }

        [Test]
        public void Walkable_WalkingFromTheDoorTowardTheSeats_StopsAtTheDoorZoneEdge()
        {
            float door = TrainCarSpec.DoorCenters[2];
            var from = new Vector3(1.1f, 0f, door);
            Vector3 to = TrainCarSpec.ClampToWalkable(from, new Vector3(1.1f, 0f, door + 1f));
            Assert.AreEqual(1.1f, to.x, 1e-4f, "沿著車門往座位那一側走時，不會被瞬間推回走道");
            Assert.AreEqual(door + TrainCarSpec.DoorWidth / 2f - TrainCarSpec.DoorZoneInset, to.z, 1e-4f, "停在門區的邊緣");
            Assert.IsTrue(TrainCarSpec.IsWalkable(to));
        }

        [Test]
        public void EverySeat_YouStandUpOnto_IsWalkable()
        {
            foreach (int side in new[] { -1, 1 })
            {
                float standX = side * (TrainCarSpec.SeatCushionCenterX - TrainCarSpec.SeatStandOffset);
                foreach (TrainCarSpec.BenchLayout bench in TrainCarSpec.Benches)
                {
                    for (int i = 0; i < bench.Seats; i++)
                    {
                        var stand = new Vector3(standX, 0f, bench.SeatZ(i));
                        Assert.IsTrue(TrainCarSpec.IsWalkable(stand), $"站起來的位置 {stand} 不在可以走的範圍內");
                    }
                }
            }
        }
    }
}
