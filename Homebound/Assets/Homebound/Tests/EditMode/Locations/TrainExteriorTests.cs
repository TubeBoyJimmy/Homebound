using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Homebound.Runtime.Locations;
using S = Homebound.Runtime.Locations.StationPlatformSpec;
using X = Homebound.Runtime.Locations.TrainExteriorSpec;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 列車外觀（M5，月台上的電車）：尺寸對得上車內（門的中心、寬、高）和月台（乘車位置、月台邊緣的間隙）、列車比月台長、
    /// 進站的減速對、每節車的三角形在預算內。不用進 Play Mode；進站、開關門的檢查在 PlayMode 的 TrainOnPlatformPlayTests。
    /// </summary>
    public class TrainExteriorTests
    {
        const float Centimeter = 0.01f;

        /// <summary>網格裡 z 在 [z0, z1] 的頂點。</summary>
        static List<Vector3> VerticesBetween(Mesh mesh, float z0, float z1)
        {
            return mesh.vertices.Where(v => v.z >= z0 && v.z <= z1).ToList();
        }

        static IEnumerable<TrainExteriorBuilder.CarStyle> UsedStyles()
        {
            int last = X.CarCount - 1;
            var names = new HashSet<string>();
            for (int car = 0; car < X.CarCount; car++)
            {
                var style = new TrainExteriorBuilder.CarStyle(car == 0 || car == last, car == 0, X.CarHasPantograph(car), X.CarOpensDoors(car));
                if (names.Add(style.Name)) yield return style;
            }
        }

        // ---- 1. 尺寸對得上 ----

        [Test]
        public void ExteriorDoors_MatchTheCarInteriorDoors_WithinOneCentimeter()
        {
            Mesh minus = TrainExteriorBuilder.BuildMovingLeaves(-1, "【自動測試】DoorLeavesMinusZ");
            Mesh plus = TrainExteriorBuilder.BuildMovingLeaves(1, "【自動測試】DoorLeavesPlusZ");
            try
            {
                foreach (float door in TrainCarSpec.DoorCenters)
                {
                    List<Vector3> a = VerticesBetween(minus, door - 1f, door + 1f);
                    List<Vector3> b = VerticesBetween(plus, door - 1f, door + 1f);
                    Assert.IsNotEmpty(a, $"z = {door} 的門要有往 −Z 滑的門板");
                    Assert.IsNotEmpty(b, $"z = {door} 的門要有往 +Z 滑的門板");
                    float z0 = a.Min(v => v.z), z1 = b.Max(v => v.z);
                    Assert.AreEqual(door, (z0 + z1) / 2f, Centimeter, $"門 {door}：兩片門板合起來的中心對上車內的門");
                    Assert.AreEqual(TrainCarSpec.DoorWidth, z1 - z0, Centimeter, $"門 {door}：門寬對上車內（{TrainCarSpec.DoorWidth} 公尺）");
                    Assert.LessOrEqual(a.Max(v => v.z), door, "往 −Z 滑的那一片在門中心的 −Z 側");
                    Assert.GreaterOrEqual(b.Min(v => v.z), door, "往 +Z 滑的那一片在門中心的 +Z 側");
                    float bottom = a.Concat(b).Min(v => v.y), top = a.Concat(b).Max(v => v.y);
                    Assert.AreEqual(0f, bottom, Centimeter, $"門 {door}：門板從地板開始");
                    Assert.AreEqual(TrainCarSpec.DoorHeight, top, Centimeter, $"門 {door}：門高對上車內（{TrainCarSpec.DoorHeight} 公尺）");
                    Assert.IsTrue(a.Concat(b).All(v => Mathf.Sign(v.x) == X.PlatformSide), "會動的門板在月台那一側");
                }
            }
            finally
            {
                Object.DestroyImmediate(minus);
                Object.DestroyImmediate(plus);
            }

            // 車體上的門洞：位置、寬、高和車內一樣（每側 4 個）
            List<TrainExteriorBuilder.Opening> doors = TrainExteriorBuilder.Openings(false).Where(o => o.Door).ToList();
            Assert.AreEqual(TrainCarSpec.DoorsPerSide, doors.Count);
            for (int i = 0; i < doors.Count; i++)
            {
                Assert.AreEqual(TrainCarSpec.DoorCenters[i], doors[i].Center, Centimeter);
                Assert.AreEqual(TrainCarSpec.DoorWidth, doors[i].Z1 - doors[i].Z0, Centimeter);
                Assert.AreEqual(0f, doors[i].Y0, Centimeter);
                Assert.AreEqual(TrainCarSpec.DoorHeight, doors[i].Y1, Centimeter);
            }
        }

        [Test]
        public void ExteriorWindows_AreBetweenTheDoors_AtTheInteriorWindowHeight()
        {
            List<TrainExteriorBuilder.Opening> windows = TrainExteriorBuilder.Openings(false).Where(o => !o.Door).ToList();
            Assert.AreEqual(8, windows.Count, "每側 8 扇窗（三張長椅各兩扇、兩端的優先席各一扇）");
            foreach (TrainExteriorBuilder.Opening w in windows)
            {
                Assert.AreEqual(TrainCarSpec.WindowBottom, w.Y0, 1e-4f);
                Assert.AreEqual(TrainCarSpec.WindowTop, w.Y1, 1e-4f);
                foreach (float door in TrainCarSpec.DoorCenters)
                    Assert.IsTrue(w.Z1 <= door - TrainCarSpec.DoorWidth / 2f || w.Z0 >= door + TrainCarSpec.DoorWidth / 2f, $"窗 {w.Z0:F2}–{w.Z1:F2} 和門 {door} 重疊");
            }
            // 車頭那一節：駕駛室那一端的最後一扇窗換成乘務員室的門
            Assert.AreEqual(7, TrainExteriorBuilder.Openings(true).Count(o => !o.Door));
        }

        [Test]
        public void TrainDoors_StopExactlyAtTheBoardingPositionsOnThePlatform()
        {
            List<float> trainDoors = X.StopDoorZs();
            List<float> boarding = S.BoardingDoorZs();
            Assert.AreEqual(boarding.Count, trainDoors.Count, "開門的車廂的門數 = 地上的乘車位置數");
            for (int i = 0; i < boarding.Count; i++)
                Assert.AreEqual(boarding[i], trainDoors[i], Centimeter, $"第 {i} 個乘車位置（z = {boarding[i]:F2}）對上車門");
            for (int k = 0; k < S.OpenCarCount; k++)
                Assert.AreEqual(S.CarCenterZ(k), X.StopCarCenterZ(X.FirstOpenCar + k), 1e-4f, "停在可走區段的 4 節對上月台的車廂位置");
            Assert.AreEqual(S.OpenCarCount, Enumerable.Range(0, X.CarCount).Count(X.CarOpensDoors), "只有停在可走區段的 4 節開門");
        }

        [Test]
        public void BodySide_IsThePlatformGapAwayFromThePlatformEdge()
        {
            Assert.AreEqual(S.PlatformGap, X.TrackX - X.BodyHalfWidth - S.PlatformHalfWidth, 1e-4f, "車體外板到月台邊緣 = PlatformGap");
            Assert.AreEqual(S.CarBodyWidth / 2f, TrainExteriorBuilder.Skin, 1e-5f);
            foreach (TrainExteriorBuilder.CarStyle style in UsedStyles())
            {
                Mesh mesh = TrainExteriorBuilder.BuildCar(style, "【自動測試】" + style.Name);
                try
                {
                    Vector3[] vertices = mesh.vertices;
                    // 月台面在車內地板下 5 公分：比月台面低的部分（會在月台邊緣旁邊）一點都不能超出外板
                    float platformTop = -X.FloorYOnPlatform;
                    float lowWidest = vertices.Where(v => v.y < platformTop + 0.02f).Max(v => Mathf.Abs(v.x));
                    Assert.LessOrEqual(lowWidest, X.BodyHalfWidth + 1e-4f, $"{style.Name}：月台面高度附近最寬 {lowWidest:F4} 公尺，不能超出外板");
                    float widest = vertices.Max(v => Mathf.Abs(v.x));
                    Assert.LessOrEqual(widest, X.BodyHalfWidth + 0.02f, $"{style.Name}：最寬 {widest:F4} 公尺（雨水槽、貼在外板上的東西最多凸出 2 公分）");
                    Assert.IsTrue(vertices.Any(v => Mathf.Abs(Mathf.Abs(v.x) - X.BodyHalfWidth) < 1e-4f && v.y > 0.5f), $"{style.Name}：外板在 ±{X.BodyHalfWidth}");
                    float top = vertices.Max(v => v.y);
                    float rail = X.RailY;
                    if (!style.Pantograph)
                        Assert.AreEqual(X.AirConditionerTopY, top, 0.01f, $"{style.Name}：最高的是冷氣機（軌面上 {top - rail:F3} 公尺）");
                    else
                        Assert.AreEqual(X.ContactWireY, top, 0.01f, $"{style.Name}：集電弓頂在接觸線（軌面上 {top - rail:F3} 公尺）");
                    Assert.AreEqual(rail, vertices.Min(v => v.y), 0.01f, $"{style.Name}：車輪踩在軌面上");
                }
                finally
                {
                    Object.DestroyImmediate(mesh);
                }
            }
        }

        [Test]
        public void Train_IsLongerThanTheBuiltPlatform_AtBothEnds()
        {
            Assert.Less(X.StopHeadFrontZ, -S.BuiltHalfLength, $"車頭（z = {X.StopHeadFrontZ:F1}）在月台 -Z 端外面");
            Assert.Greater(X.StopTailEndZ, S.BuiltHalfLength, $"車尾（z = {X.StopTailEndZ:F1}）在月台 +Z 端外面");
            Assert.AreEqual(X.CarCount * S.CarPitch, X.StopTailEndZ - X.StopHeadFrontZ - 2f * (X.CabFrontZ - S.CarPitch / 2f), 1e-3f,
                "編成長度 = 節數 × 20 公尺（兩端的駕駛室各多一點）");
        }

        [Test]
        public void PlatformSide_IsTheSideFacingThePlatform()
        {
            // 列車在月台 +X 的軌道上、整列繞 Y 轉 180 度：車廂座標的 PlatformSide 那一側要朝向月台中心
            Vector3 facing = Quaternion.Euler(0f, 180f, 0f) * new Vector3(X.PlatformSide, 0f, 0f);
            Assert.Greater(X.TrackX, 0f, "列車停在月台的 +X 側（2 號線）");
            Assert.Less(facing.x, 0f, "車廂座標的 PlatformSide 那一側朝月台（-X）");
            Assert.Less(S.FromTrainPosition.x * Mathf.Sign(X.TrackX), S.PlatformHalfWidth, "下車後站的位置在列車那一側的月台上");
            Assert.Greater(S.FromTrainPosition.x * Mathf.Sign(X.TrackX), 0f);
            // 她等車的位置（heroine_wait）也在列車停靠的那一側、面向列車（2026-12-09 從 1 號線搬過來）
            Assert.Less(S.HeroineWaitPosition.x * Mathf.Sign(X.TrackX), S.PlatformHalfWidth, "她等車的位置在列車那一側的月台上");
            Assert.Greater(S.HeroineWaitPosition.x * Mathf.Sign(X.TrackX), 0f, "她等車的位置在列車停靠的那一側（2 號線）");
            Vector3 heroineFacing = Quaternion.Euler(0f, S.HeroineWaitYaw, 0f) * Vector3.forward;
            Assert.Greater(heroineFacing.x * Mathf.Sign(X.TrackX), 0.99f, "她面向列車停靠的軌道");
        }

        // ---- 2. 進站、離站的時間 ----

        /// <summary>進站的速度、減速度的上限（交辦的人 2026-12-09 定的：初速 14–17 m/s、減速度 ≤ 1.5 m/s²）。</summary>
        const float MinApproachSpeed = 14f;
        const float MaxApproachSpeed = 17f;
        const float MaxApproachDeceleration = 1.5f;

        [Test]
        public void Approach_IsAlreadyUnderWayWhenYouArrive_AtAGentleSpeed_SlowsDownEvenly_AndStopsExactlyOnTime()
        {
            float lead = Homebound.Runtime.Commute.CommuteLoop.PlatformLeadMinutes * Homebound.Runtime.Commute.CommuteLoop.RealSecondsPerGameMinute;
            Assert.AreEqual(lead, X.ApproachSeconds, 1e-4f, "你一到月台列車就在進站：整段進站 = 到月台時離到站的時間");
            Assert.AreEqual(X.ApproachDistance, X.ApproachRemaining(X.ApproachSeconds), 1e-3f);
            Assert.AreEqual(0f, X.ApproachRemaining(0f), 1e-6f, "到站那一刻剛好在停車位置");
            Assert.AreEqual(0f, X.ApproachSpeed(0f), 1e-6f, "到站那一刻停住");
            float arriving = X.ApproachSpeed(X.ApproachSeconds);
            Assert.That(arriving, Is.InRange(MinApproachSpeed, MaxApproachSpeed), $"你到月台時 {arriving:F2} m/s（14–17 m/s，約 50–60 km/h）");
            Assert.That(X.ApproachDistance, Is.InRange(90f, 100f), $"你到月台時車頭在停車位置前 {X.ApproachDistance:F1} 公尺");
            Assert.LessOrEqual(X.ApproachDeceleration, MaxApproachDeceleration, $"減速度 {X.ApproachDeceleration:F3} m/s²");
            // 換地點的畫面還沒淡入（剛出現、多算淡入的時間）的那一刻也不超過上限
            float first = X.ApproachSpeed(X.ApproachSeconds + X.TransitionLeadSeconds);
            Assert.LessOrEqual(first, MaxApproachSpeed, $"剛出現時 {first:F2} m/s");
            // 你到月台時列車已經在月台邊（車頭在月台建出來的範圍內），整列車沿著月台、不會有一節在你看得到的地方斷掉
            float head = X.StopHeadFrontZ + X.ApproachDistance;
            Assert.That(head, Is.InRange(-S.BuiltHalfLength, S.BuiltHalfLength), $"你到月台時車頭在 z = {head:F1}（月台邊）");
            Assert.Less(X.AppearFadeSeconds, 0.51f, "看得到它出現的那一刻：從全黑淡入最多 0.5 秒");

            const float step = 0.05f;
            float lastRemaining = float.MaxValue, lastSpeed = float.MaxValue;
            for (float t = X.ApproachSeconds + X.TransitionLeadSeconds; t >= 0f; t -= step)
            {
                float remaining = X.ApproachRemaining(t), speed = X.ApproachSpeed(t);
                Assert.LessOrEqual(remaining, lastRemaining, "一直往停車位置靠近");
                Assert.LessOrEqual(speed, lastSpeed + 1e-5f, "速度越來越慢");
                Assert.LessOrEqual(speed, MaxApproachSpeed, "不超過 17 m/s");
                if (lastSpeed < float.MaxValue)
                    Assert.LessOrEqual((lastSpeed - speed) / step, MaxApproachDeceleration + 1e-3f, $"到站前 {t:F2} 秒：減速度不超過 1.5 m/s²");
                Assert.AreEqual(speed * speed / (2f * X.ApproachDeceleration), remaining, 1e-2f, "等減速：v² = 2 × 減速度 × 距離");
                lastRemaining = remaining;
                lastSpeed = speed;
            }
            // 車頭經過樓梯口（你到月台的位置 start）、她等車的位置時的速度（給回報用）
            float atStart = Mathf.Sqrt(2f * X.ApproachDeceleration * (S.StartPosition.z - X.StopHeadFrontZ));
            float atHer = Mathf.Sqrt(2f * X.ApproachDeceleration * (S.HeroineWaitPosition.z - X.StopHeadFrontZ));
            Debug.Log($"進站：到月台時 {arriving:F2} m/s、車頭離停車位置 {X.ApproachDistance:F1} 公尺、減速度 {X.ApproachDeceleration:F3} m/s²；" +
                $"剛出現（換地點淡入前）{first:F2} m/s；車頭經過 start（z = {S.StartPosition.z:F1}）{atStart:F2} m/s、經過 heroine_wait（z = {S.HeroineWaitPosition.z:F2}）{atHer:F2} m/s");
            Assert.AreEqual(0f, X.DepartDistance(0f), 1e-6f);
            Assert.Greater(X.DepartDistance(20f), X.DepartDistance(10f));
            Assert.AreEqual(X.DepartMaxSpeed, X.DepartSpeed(60f), 1e-4f, "加速到最高速度之後等速");
            Assert.Less(X.DoorCloseLead, Homebound.Runtime.Commute.CommuteLoop.StationStopSeconds - X.SetPieceArriveSeconds - X.DoorOpenSeconds,
                "每一站停 6 秒：月台停好、開門之後，還有一段時間門是全開的");
        }

        // ---- 3. 數量 ----

        [Test]
        public void EveryCar_StaysWithinTheTriangleBudget_AndThePaletteHasRoom()
        {
            var report = new List<string>();
            foreach (TrainExteriorBuilder.CarStyle style in UsedStyles())
            {
                int triangles = TrainExteriorBuilder.BuildCarGeometry(style).TriangleCount;
                report.Add($"{style.Name} {triangles}");
                Assert.LessOrEqual(triangles, 6000, $"{style.Name}：每節車的外觀最多 6,000 個三角形（實際 {triangles}）");
            }
            Mesh minus = TrainExteriorBuilder.BuildMovingLeaves(-1, "【自動測試】leaves");
            int leafTriangles = minus.triangles.Length / 3;
            Object.DestroyImmediate(minus);
            report.Add($"會動的門板（一組） {leafTriangles}");
            Debug.Log("列車外觀的三角形：" + string.Join("、", report));
            Assert.LessOrEqual(System.Enum.GetValues(typeof(TrainSwatch)).Length, TrainExteriorMaterials.Cells * TrainExteriorMaterials.Cells, "調色盤放得下所有顏色");
        }
    }
}
