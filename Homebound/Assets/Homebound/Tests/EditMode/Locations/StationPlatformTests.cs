using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Locations;
using S = Homebound.Runtime.Locations.StationPlatformSpec;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 月台（M5，地點 station_platform）：定義檔和 prefab 對、尺寸對得上來源和車廂、配置互不重疊、出生點和乘客位置照規格擺。
    /// 不用進 Play Mode；建出來之後的檢查在 PlayMode 的 StationPlatformPlayTests。
    /// </summary>
    public class StationPlatformTests
    {
        public const string DefinitionPath = "Assets/Homebound/Content/Locations/StationPlatform/StationPlatform.asset";

        static LocationDefinition LoadDefinition()
        {
            var definition = AssetDatabase.LoadAssetAtPath<LocationDefinition>(DefinitionPath);
            Assert.IsNotNull(definition, "找不到月台的定義檔 " + DefinitionPath);
            return definition;
        }

        // ---- 定義檔、prefab ----

        [Test]
        public void Definition_Validates()
        {
            CollectionAssert.IsEmpty(LoadDefinition().Validate());
        }

        [Test]
        public void Definition_IsAPublicPlatformWithPassengers()
        {
            LocationDefinition definition = LoadDefinition();
            Assert.AreEqual("station_platform", definition.id);
            Assert.AreEqual("月台", definition.displayName);
            Assert.AreEqual(LocationPrivacy.Public, definition.privacy, "月台是公共地點（R16）");
            Assert.IsTrue(definition.hasPassengers, "月台有乘客");
        }

        [Test]
        public void Prefab_RootHasLocationRootAndTheBuilder()
        {
            GameObject prefab = LoadDefinition().prefab;
            Assert.IsNotNull(prefab);
            Assert.IsNotNull(prefab.GetComponent<LocationRoot>(), "prefab 的根物件要有 LocationRoot");
            Assert.IsNotNull(prefab.GetComponent<StationPlatformLocation>(), "prefab 的根物件要有月台的建造器");
            Assert.AreEqual(0, prefab.transform.childCount, "prefab 只有根物件，內容在進入地點時才用程式建");
        }

        // ---- 尺寸 ----

        [Test]
        public void EdgeDistance_IsTheCarHalfWidthPlusASmallGap()
        {
            Assert.AreEqual(S.CarBodyWidth / 2f + S.PlatformGap, S.EdgeToTrackCenter, 1e-4f, "月台邊緣到軌道中心 = 車體半寬 + 間隙");
            Assert.That(S.PlatformGap, Is.InRange(0.05f, 0.10f), "間隙 5–10 公分");
            float carOuterHalf = TrainCarSpec.HalfWidth + TrainCarSpec.WallThickness;
            Assert.Greater(S.EdgeToTrackCenter, carOuterHalf, "遊戲裡的車廂外牆不能碰到月台");
            Assert.Less(S.EdgeToTrackCenter - carOuterHalf, 0.15f, "車廂和月台之間的縫不能太大");
            Assert.AreEqual(S.PlatformHalfWidth + S.EdgeToTrackCenter, S.TrackCenterX, 1e-4f);
            Assert.That(S.RailTopY, Is.InRange(-1.2f, -1.0f), "軌面大約在月台面下 1.1 公尺");
            Assert.AreEqual(S.TrackGauge / 2f + S.RailHeadWidth / 2f, S.RailCenterOffset, 1e-4f);
            Assert.Less(S.SleeperTopY, S.RailTopY - S.RailHeight, "枕木在鋼軌底下");
            Assert.Less(S.FormationY, S.SleeperTopY - S.SleeperHeight, "道碴底在枕木底下");
        }

        [Test]
        public void EdgeMarkings_AndTheWalkableMargin()
        {
            Assert.That(S.TactileFromEdge, Is.InRange(0.80f, 1.00f), "警示磚離月台邊緣 80–100 公分（國交省）");
            Assert.AreEqual(0.30f, S.TactileWidth, 1e-4f, "30 公分的點狀磚一列");
            Assert.Less(S.WhiteLineFromEdge + S.WhiteLineWidth, S.TactileFromEdge, "白線在警示磚外側");
            Assert.Less(S.InnerLineInset + S.InnerLineWidth, S.TactileWidth / 2f, "內方線在磚靠月台內側的那一半");
            Assert.GreaterOrEqual(S.EdgeMargin, 0.5f, "可走範圍離月台邊緣至少 0.5 公尺");
            Assert.AreEqual(S.PlatformHalfWidth - S.EdgeMargin, S.WalkableHalfWidth, 1e-4f);
            Assert.Greater(S.QueueHeadFromEdge, S.TactileFromEdge + S.TactileWidth, "排隊的人站在警示磚內側");
        }

        [Test]
        public void BoardingMarkers_AreAtEveryDoorOfTheTrain()
        {
            List<float> doors = S.BoardingDoorZs();
            Assert.AreEqual(S.OpenCarCount * TrainCarSpec.DoorsPerSide, doors.Count);
            for (int car = 0; car < S.OpenCarCount; car++)
                for (int d = 0; d < TrainCarSpec.DoorsPerSide; d++)
                {
                    float expected = S.CarCenterZ(car) + TrainCarSpec.DoorCenters[d];
                    Assert.IsTrue(doors.Any(z => Mathf.Abs(z - expected) < 1e-4f), $"第 {car} 節第 {d} 道門（z = {expected}）要有乘車位置");
                }
            for (int i = 1; i < doors.Count; i++)
                Assert.Greater(doors[i] - doors[i - 1], TrainCarSpec.DoorWidth, "相鄰的門位不重疊");
            Assert.AreEqual(S.OpenCarCount * S.CarPitch, S.OpenHalfLength * 2f, 1e-4f, "可走區段剛好停得下 4 節車廂");
            Assert.LessOrEqual(doors.Max() + TrainCarSpec.DoorWidth / 2f, S.OpenHalfLength);
            Assert.GreaterOrEqual(doors.Min() - TrainCarSpec.DoorWidth / 2f, -S.OpenHalfLength);
            Assert.Less(S.OpenHalfLength, S.ClosedFenceZ, "圍欄在可走區段外");
            Assert.Less(S.ClosedFenceZ, S.BuiltHalfLength, "圍欄外的月台還繼續延伸");
        }

        [Test]
        public void Stairs_AreConsistent_AndHaveHeadroom()
        {
            Assert.AreEqual(S.FlightCount * S.RisersPerFlight * S.StairRiser, S.ConcourseFloorY, 1e-4f, "級數 × 級高 = 大廳高度");
            Assert.That(2f * S.StairRiser + S.StairTread, Is.InRange(0.60f, 0.65f), "2 × 級高 + 級深在舒適範圍");
            Assert.LessOrEqual(S.StairRun, S.ShaftLength, "樓梯放得進樓梯井");
            Assert.LessOrEqual(S.EscalatorLowerFlat + S.EscalatorRun + S.EscalatorUpperFlat, S.ShaftLength, "手扶梯放得進樓梯井");
            Assert.AreEqual(S.StairWidth + S.DividerWidth + S.EscalatorWidth, S.ShaftInnerHalfWidth * 2f, 1e-4f);
            Assert.AreEqual(0.16f, S.StairSurfaceY(S.StairFootZ + 0.01f), 1e-4f, "第一級");
            Assert.AreEqual(S.ConcourseFloorY, S.StairSurfaceY(S.StairFootZ + S.StairRun + 0.5f), 1e-4f, "樓梯頂端是大廳");
            for (float z = S.StairFootZ; z < S.StairFootZ + S.StairRun; z += 0.1f)
                Assert.GreaterOrEqual(S.SoffitY(z) - S.StairSurfaceY(z), 2.0f, $"樓梯 z = {z:F1} 的頭頂淨高");
            float escalatorStart = S.StairFootZ + S.EscalatorLowerFlat;
            float slope = Mathf.Tan(S.EscalatorAngle * Mathf.Deg2Rad);
            for (float z = escalatorStart; z < escalatorStart + S.EscalatorRun; z += 0.1f)
                Assert.GreaterOrEqual(S.SoffitY(z) - (z - escalatorStart) * slope, 2.0f, $"手扶梯 z = {z:F1} 的頭頂淨高");
        }

        [Test]
        public void Concourse_AndCanopy_ClearTheTrain()
        {
            Assert.Greater(S.ConcourseBottomY - S.MessengerWireY, 0.5f, "大廳樓板在電車線上方");
            Assert.Greater(S.ConcourseBottomY - S.FasciaTopY, 1.0f, "大廳樓板在雨棚上方");
            Assert.Less(S.CanopyHalfWidth, S.TrackCenterX - S.CarBodyWidth / 2f, "雨棚不伸進列車的範圍");
            Assert.Greater(S.TrackCenterX - 0.2f - S.CanopyHalfWidth, 1.0f, "接觸線（含偏位）離雨棚邊緣 1 公尺以上");
            Assert.Greater(S.HangingBottomY, LocationAudit.EyeHeight + 0.5f, "吊掛物比玩家的頭高很多");
        }

        // ---- 配置 ----

        [Test]
        public void Layout_FurnitureColumnsAndStairs_DoNotOverlap()
        {
            var rects = new List<(Rect rect, string what)>
            {
                (S.XZRect(-S.ShaftHalfWidth, S.ShaftHalfWidth, S.StairFootZ, S.ShaftEndZ), "樓梯井"),
            };
            for (int i = 0; i < S.FrameCount; i++)
                foreach (int side in new[] { -1, 1 })
                {
                    float x = side * S.ColumnX;
                    float z = S.FrameZ(i);
                    rects.Add((S.XZRect(x - S.ColumnSize / 2f, x + S.ColumnSize / 2f, z - S.ColumnSize / 2f, z + S.ColumnSize / 2f), $"柱子 ({x}, {z})"));
                }
            foreach (S.BenchLayout bench in S.Benches) rects.Add((bench.Footprint, $"長椅 z = {bench.CenterZ}"));
            foreach (S.FixtureLayout fixture in S.Fixtures()) rects.Add((fixture.Footprint, $"箱形家具 z = {fixture.CenterZ}"));

            for (int i = 0; i < rects.Count; i++)
                for (int j = i + 1; j < rects.Count; j++)
                    Assert.IsFalse(Shrink(rects[i].rect).Overlaps(Shrink(rects[j].rect)), $"{rects[i].what} 和 {rects[j].what} 重疊");

            float columnOuter = S.ColumnX + S.ColumnSize / 2f;
            Assert.GreaterOrEqual(S.PlatformHalfWidth - columnOuter, 1.0f, "柱子離月台邊緣 1 公尺以上");
            Assert.GreaterOrEqual(S.WalkableHalfWidth - (S.ShaftHalfWidth + S.WallMargin), 1.2f, "樓梯井旁邊的通道夠寬");
            foreach (S.BenchLayout bench in S.Benches)
                Assert.LessOrEqual(Mathf.Max(Mathf.Abs(bench.Footprint.xMin), Mathf.Abs(bench.Footprint.xMax)), S.ColumnX - S.ColumnBlockRadius, "長椅在兩排柱子之間的中央帶");
            foreach (S.FixtureLayout fixture in S.Fixtures())
                Assert.LessOrEqual(Mathf.Max(Mathf.Abs(fixture.Footprint.xMin), Mathf.Abs(fixture.Footprint.xMax)), S.ColumnX - S.ColumnBlockRadius, "家具在中央帶");
        }

        static Rect Shrink(Rect r) => Rect.MinMaxRect(r.xMin + 1e-3f, r.yMin + 1e-3f, r.xMax - 1e-3f, r.yMax - 1e-3f);

        [Test]
        public void Spawns_AreWhereTheBriefSays()
        {
            Vector3 start = S.StartPosition;
            Vector3 fromTrain = S.FromTrainPosition;
            Vector3 heroine = S.HeroineWaitPosition;

            Assert.AreEqual(S.StairCenterX, start.x, 1e-4f, "start 在樓梯的中線上");
            Assert.That(S.StairFootZ - start.z, Is.InRange(0.3f, 1.0f), "start 在樓梯口前面");
            Vector3 startFacing = Quaternion.Euler(0f, S.StartYaw, 0f) * Vector3.forward;
            Assert.Less(startFacing.z, -0.99f, "start 面向月台（背對樓梯）");

            Assert.LessOrEqual(S.PlatformHalfWidth - Mathf.Abs(fromTrain.x), 1.5f, "from_train 離月台邊緣 1.5 公尺以內");
            Assert.IsTrue(S.BoardingDoorZs().Any(z => Mathf.Abs(z - fromTrain.z) < 0.3f), "from_train 在門位");
            Vector3 fromTrainFacing = Quaternion.Euler(0f, S.FromTrainYaw, 0f) * Vector3.forward;
            Assert.Less(fromTrainFacing.x * Mathf.Sign(fromTrain.x), -0.99f, "from_train 背對軌道");

            Assert.GreaterOrEqual(Vector3.Distance(heroine, start), 1.5f, "heroine_wait 離 start 至少 1.5 公尺");
            Assert.GreaterOrEqual(Vector3.Distance(heroine, fromTrain), 1.5f, "heroine_wait 離 from_train 至少 1.5 公尺");
            Assert.IsTrue(S.BoardingDoorZs().Any(z => Mathf.Abs(Mathf.Abs(z - heroine.z) - S.QueueLineOffset) < 0.05f), "heroine_wait 在某個門位的排隊線上");
            float nearestColumn = float.MaxValue;
            for (int i = 0; i < S.FrameCount; i++)
                foreach (int side in new[] { -1, 1 })
                    nearestColumn = Mathf.Min(nearestColumn, Vector3.Distance(heroine, new Vector3(side * S.ColumnX, 0f, S.FrameZ(i))));
            Assert.LessOrEqual(nearestColumn, 1.5f, "heroine_wait 靠著柱子");
            Vector3 heroineFacing = Quaternion.Euler(0f, S.HeroineWaitYaw, 0f) * Vector3.forward;
            Assert.Greater(heroineFacing.x * Mathf.Sign(heroine.x), 0.99f, "她面向軌道等車");
        }

        [Test]
        public void WalkableArea_ExcludesTheStairsColumnsAndFurniture_ButKeepsEverySeatStandPosition()
        {
            RectWalkableArea area = S.CreateWalkableArea();
            Assert.IsTrue(area.Contains(S.StartPosition), "start");
            Assert.IsTrue(area.Contains(S.FromTrainPosition), "from_train");
            Assert.IsTrue(area.Contains(S.HeroineWaitPosition), "heroine_wait 在月台上");
            Assert.IsFalse(area.Contains(new Vector3(S.StairCenterX, 0f, S.StairFootZ + 0.2f)), "第一級樓梯不能走");
            Assert.IsFalse(area.Contains(new Vector3(S.EscalatorCenterX, 0f, S.StairFootZ + 0.5f)), "手扶梯入口不能走");
            for (int i = 0; i < S.FrameCount; i++)
                foreach (int side in new[] { -1, 1 })
                    Assert.IsFalse(area.Contains(new Vector3(side * S.ColumnX, 0f, S.FrameZ(i))), "柱子");
            foreach (S.FixtureLayout fixture in S.Fixtures())
                Assert.IsFalse(area.Contains(fixture.Center(0f)), $"z = {fixture.CenterZ} 的家具");
            foreach (S.BenchLayout bench in S.Benches)
            {
                for (int i = 0; i < S.SeatsPerBench; i++)
                {
                    Vector3 seat = bench.SeatCenter(i);
                    Assert.IsFalse(area.Contains(new Vector3(seat.x, 0f, seat.z)), "座位上不能走");
                    Vector3 stand = new Vector3(seat.x, 0f, seat.z) + bench.FacingDirection * S.SeatStandOffset;
                    Assert.IsTrue(area.Contains(stand), $"從座位 {seat} 站起來的位置 {stand} 要能走");
                }
            }
        }

        [Test]
        public void PassengerSpots_StandOnThePlatform_ApartFromEachOtherAndFromTheSpawns()
        {
            List<(Vector3 position, float yaw)> spots = S.PassengerStandSpots();
            Assert.That(spots.Count, Is.InRange(10, 24));
            foreach ((Vector3 p, float yaw) in spots)
            {
                Assert.LessOrEqual(Mathf.Abs(p.x), S.WalkableHalfWidth, $"乘客 {p} 站在月台邊緣的安全距離內側");
                Assert.GreaterOrEqual(Vector3.Distance(p, S.StartPosition), 1.0f, $"乘客 {p} 不擋在樓梯口");
                Assert.GreaterOrEqual(Vector3.Distance(p, S.FromTrainPosition), 1.0f, $"乘客 {p} 不擋在下車的地方");
                Assert.GreaterOrEqual(Vector3.Distance(p, S.HeroineWaitPosition), 0.6f + 0.35f, $"乘客 {p} 不和她重疊");
                Vector3 facing = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                Assert.Greater(facing.x * Mathf.Sign(p.x), 0.99f, $"乘客 {p} 面向軌道");
            }
            for (int i = 0; i < spots.Count; i++)
                for (int j = i + 1; j < spots.Count; j++)
                    Assert.GreaterOrEqual(Vector3.Distance(spots[i].position, spots[j].position), 0.7f, "兩個乘客不重疊");
        }
    }
}
