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
            Assert.AreEqual(S.StairWidth + 2f * (S.DividerWidth + S.EscalatorWidth), S.ShaftInnerHalfWidth * 2f, 1e-4f, "樓梯＋兩道隔牆＋兩台電扶梯 = 樓梯井內寬");
            Assert.AreEqual(0.16f, S.StairSurfaceY(S.StairFootZ + 0.01f), 1e-4f, "第一級");
            Assert.AreEqual(S.ConcourseFloorY, S.StairSurfaceY(S.StairFootZ + S.StairRun + 0.5f), 1e-4f, "樓梯頂端是大廳");
            for (float z = S.StairFootZ; z < S.StairFootZ + S.StairRun; z += 0.1f)
                Assert.GreaterOrEqual(S.SoffitY(z) - S.StairSurfaceY(z), 2.0f, $"樓梯 z = {z:F1} 的頭頂淨高");
            float escalatorStart = S.StairFootZ + S.EscalatorLowerFlat;
            float slope = Mathf.Tan(S.EscalatorAngle * Mathf.Deg2Rad);
            for (float z = escalatorStart; z < escalatorStart + S.EscalatorRun; z += 0.1f)
                Assert.GreaterOrEqual(S.SoffitY(z) - (z - escalatorStart) * slope, 2.0f, $"手扶梯 z = {z:F1} 的頭頂淨高");
        }

        // ---- 手扶梯（會動的部分；只測計算，建出來之後的檢查在 PlayMode） ----

        [Test]
        public void EscalatorPath_RunsFromThePlatformToTheConcourse_SmoothlyAt30Degrees()
        {
            EscalatorPath path = S.CreateEscalatorPath();
            Assert.AreEqual(S.EscalatorTreadLift, path.PositionAt(0f).y, 1e-5f, "下端的踏面比月台地面高一點點");
            Assert.AreEqual(S.ConcourseFloorY + S.EscalatorTreadLift, path.PositionAt(path.UpperFlatStart + 1f).y, 1e-4f, "上端的踏面在大廳地板的高度");
            Assert.Less(path.LowerArcStart, path.InclineStart);
            Assert.Less(path.InclineStart, path.UpperArcStart);
            Assert.Less(path.UpperArcStart, path.UpperFlatStart);

            float tan = Mathf.Tan(S.EscalatorAngle * Mathf.Deg2Rad);
            float lowerCorner = S.StairFootZ + S.EscalatorLowerFlat;
            for (float s = path.InclineStart; s <= path.UpperArcStart; s += 0.5f)
            {
                Vector3 p = path.PositionAt(s);
                Vector3 t = path.TangentAt(s);
                Assert.AreEqual(S.EscalatorAngle, Mathf.Atan2(t.y, t.z) * Mathf.Rad2Deg, 1e-3f, $"s = {s:F1} 的斜段是 30 度");
                Assert.AreEqual(S.EscalatorTreadLift + (p.z - lowerCorner) * tan, p.y, 1e-3f, $"s = {s:F1} 在原本手扶梯的斜線上");
            }

            // 每 1 公分取一點：連續、轉彎平順、一直往 +Z 走；DistanceAt 是 PositionAt 的反函數
            Vector3 previous = path.PositionAt(-0.5f);
            Vector3 previousTangent = path.TangentAt(-0.5f);
            for (int i = 1; i <= Mathf.CeilToInt((path.UpperFlatStart + 1.5f) * 100f); i++)
            {
                float s = -0.5f + i * 0.01f;
                Vector3 p = path.PositionAt(s);
                Vector3 t = path.TangentAt(s);
                Assert.AreEqual(0.01f, Vector3.Distance(previous, p), 2e-4f, $"s = {s:F2} 不連續");
                Assert.Less(Vector3.Angle(previousTangent, t), 1f, $"s = {s:F2} 轉得太急");
                Assert.AreEqual((p - previous).normalized.z, t.z, 0.01f, $"s = {s:F2} 的方向和路線對不上");
                Assert.Greater(p.z, previous.z);
                Assert.AreEqual(s, path.DistanceAt(p.z), 1e-3f, $"s = {s:F2} 的 DistanceAt 算錯");
                Assert.AreEqual(p.y, path.HeightAt(p.z), 1e-4f);
                previous = p;
                previousTangent = t;
            }
        }

        [Test]
        public void EscalatorSteps_FormAStaircaseOnTheSlope_AndTheLoopSeamIsHiddenUnderTheLandingPlates()
        {
            EscalatorPath path = S.CreateEscalatorPath();
            float sin = Mathf.Sin(S.EscalatorAngle * Mathf.Deg2Rad);
            float cos = Mathf.Cos(S.EscalatorAngle * Mathf.Deg2Rad);
            Assert.AreEqual(30f / 60f, S.EscalatorSpeed, 1e-6f, "每分鐘 30 公尺");
            Assert.AreEqual(S.EscalatorStepDepth, S.EscalatorStepPitch, 1e-6f, "水平段上一階接一階，沒有縫");
            Assert.GreaterOrEqual(S.EscalatorRiserHeight, S.EscalatorStepPitch * sin, "豎板蓋得住斜段上相鄰兩階的高低差");
            Assert.Less(S.EscalatorStepPitch * cos, S.EscalatorStepDepth, "斜段上踏面的後緣藏在上一階的豎板後面");
            Assert.LessOrEqual(S.EscalatorStepWidth + 0.2f, S.EscalatorWidth, "踏板加兩側的裙板放得進手扶梯的寬度");

            int count = S.EscalatorStepCount(path);
            float loop = count * S.EscalatorStepPitch;
            float hiddenFrom = S.EscalatorHiddenFrom(path);
            Assert.That(count, Is.InRange(35, 50), "6.4 公尺高的電扶梯，看得到的踏板約 40 階");
            Assert.GreaterOrEqual(loop, hiddenFrom, "繞一圈至少走到上端的梳齒板");
            Assert.Less(loop - hiddenFrom, S.EscalatorStepPitch, "藏起來的那一段不到一階");

            // 下端：s = 0 的那一階整個在乘降板底下（踏面後緣剛好到梳齒板的齒尖），乘降板從樓梯口開始
            Vector3 start = path.PositionAt(0f);
            Assert.AreEqual(S.EscalatorLowerCombZ, start.z + S.EscalatorStepDepth, 1e-4f);
            Assert.GreaterOrEqual(start.z, S.StairFootZ, "繞回來的那一階在樓梯井裡、乘降板底下");
            // 上端：前緣過了齒尖之後整階都在乘降板底下（乘降板一直鋪到後牆）
            Assert.GreaterOrEqual(S.ShaftEndZ - 0.15f - S.EscalatorUpperCombZ, S.EscalatorStepDepth, "上端的乘降板比一階深");
            Assert.Less(path.DistanceAt(S.EscalatorLowerCombZ), path.LowerArcStart, "下端的梳齒板在水平段上");
            Assert.Greater(hiddenFrom, path.UpperFlatStart, "上端的梳齒板在水平段上");

            // 扶手：兩端比梳齒板多伸出去，而且還在樓梯井裡；扶手頂端離斜的天花板夠遠
            Assert.Less(S.EscalatorLowerNewelZ - S.EscalatorNewelRadius, S.EscalatorLowerCombZ - 0.6f, "下端的扶手比梳齒板多伸出 0.6 公尺以上");
            Assert.GreaterOrEqual(S.EscalatorLowerNewelZ - S.EscalatorNewelRadius, S.StairFootZ, "下端的扶手不伸出樓梯口");
            Assert.LessOrEqual(S.EscalatorUpperNewelZ + S.EscalatorNewelRadius, S.ShaftEndZ - 0.15f, "上端的扶手不穿過後牆");
            for (float z = S.EscalatorLowerCombZ; z <= S.EscalatorUpperCombZ; z += 0.1f)
            {
                Assert.GreaterOrEqual(S.SoffitY(z) - path.HeightAt(z), 2.0f, $"z = {z:F1} 踏板上方的淨高");
                Assert.GreaterOrEqual(S.SoffitY(z) - (path.HeightAt(z) + S.EscalatorHandrailHeight), 1.0f, $"z = {z:F1} 扶手上方的淨高");
            }
        }

        [Test]
        public void Escalator_UpMovesTheStepsUpTheSlope_DownMovesThemDown_AndTheyWrapAround()
        {
            var go = new GameObject("【自動測試】Escalator");
            try
            {
                EscalatorPath path = S.CreateEscalatorPath();
                int count = S.EscalatorStepCount(path);
                var steps = new Transform[count];
                var renderers = new Renderer[count];
                for (int i = 0; i < count; i++)
                {
                    steps[i] = new GameObject("Step" + i).transform;
                    steps[i].SetParent(go.transform, false);
                    renderers[i] = steps[i].gameObject.AddComponent<MeshRenderer>();
                }
                var escalator = go.AddComponent<StationEscalator>();
                escalator.Configure(path, S.UpEscalatorCenterX, S.EscalatorStepPitch, S.EscalatorHiddenFrom(path), steps, renderers, null, S.EscalatorHandrailTextureLength);
                Assert.AreEqual(StationEscalator.Travel.Up, escalator.Direction, "預設是上行");
                Assert.AreEqual(S.EscalatorSpeed, escalator.Speed, 1e-6f);
                Assert.AreEqual(count * S.EscalatorStepPitch, escalator.LoopLength, 1e-4f);
                for (int i = 0; i < count; i++)
                {
                    Assert.AreEqual(S.UpEscalatorCenterX, steps[i].localPosition.x, 1e-5f);
                    Assert.AreEqual(escalator.IsStepShown(i), renderers[i].enabled, $"第 {i} 階的 renderer 要照看不看得到開關");
                }

                // 找一階在斜段中間的：上行 0.2 秒往上走 10 公分（沿 30 度斜面）
                int k = Enumerable.Range(0, count).First(i =>
                    escalator.StepDistance(i) > path.InclineStart + 1f && escalator.StepDistance(i) < path.UpperArcStart - 1f);
                Vector3 before = steps[k].localPosition;
                escalator.Advance(0.2f);
                Vector3 up = steps[k].localPosition;
                Assert.AreEqual(0.1f, Vector3.Distance(before, up), 1e-4f, "上行：沿路線走 速度 × 時間");
                Assert.Greater(up.y, before.y, "上行：往上");
                Assert.AreEqual(Mathf.Tan(S.EscalatorAngle * Mathf.Deg2Rad), (up.y - before.y) / (up.z - before.z), 1e-3f, "沿 30 度的斜面");
                Assert.AreEqual(0.1, escalator.Travelled, 1e-5);
                Assert.AreEqual(1f - 0.1f / S.EscalatorHandrailTextureLength, escalator.HandrailOffset, 1e-5f, "上行：扶手貼圖的位移減少（花紋往上走）");

                // 下行：同樣的時間走回原位，再走就往下
                escalator.Direction = StationEscalator.Travel.Down;
                escalator.Advance(0.2f);
                Assert.Less(Vector3.Distance(before, steps[k].localPosition), 1e-4f, "下行：走回原來的位置");
                Assert.AreEqual(0f, Mathf.Repeat(escalator.HandrailOffset + 0.5f, 1f) - 0.5f, 1e-5f, "扶手也回到原位");
                escalator.Advance(0.2f);
                Vector3 down = steps[k].localPosition;
                Assert.Less(down.y, before.y, "下行：往下");
                Assert.AreEqual(-(up - before).normalized.y, (down - before).normalized.y, 1e-4f, "上行和下行的方向剛好相反");
                Assert.AreEqual(-0.1, escalator.Travelled, 1e-5);
                Assert.AreEqual(0.1f / S.EscalatorHandrailTextureLength, escalator.HandrailOffset, 1e-5f, "下行：扶手貼圖的位移增加（花紋往下走）");

                // 每走一個節距，第 i 階就到了第 i+1 階原來的位置（最後一階繞回第 0 階的位置）；走一整圈全部回到原位
                Vector3[] snapshot = steps.Select(t => t.localPosition).ToArray();
                escalator.Direction = StationEscalator.Travel.Up;
                escalator.Advance(escalator.Pitch / escalator.Speed);
                for (int i = 0; i < count; i++)
                    Assert.Less(Vector3.Distance(snapshot[(i + 1) % count], steps[i].localPosition), 1e-3f, $"第 {i} 階走一個節距後的位置");
                escalator.Advance((escalator.LoopLength - escalator.Pitch) / escalator.Speed);
                for (int i = 0; i < count; i++)
                {
                    Assert.Less(Vector3.Distance(snapshot[i], steps[i].localPosition), 1e-3f, $"第 {i} 階走一整圈後回到原位");
                    Assert.AreEqual(escalator.IsStepShown(i), renderers[i].enabled);
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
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
            foreach (Vector3 c in S.ColumnPositions())
                rects.Add((S.XZRect(c.x - S.ColumnSize / 2f, c.x + S.ColumnSize / 2f, c.z - S.ColumnSize / 2f, c.z + S.ColumnSize / 2f), $"柱子 ({c.x}, {c.z})"));
            foreach (S.BenchLayout bench in S.Benches) rects.Add((bench.Footprint, $"長椅 z = {bench.CenterZ}"));
            foreach (S.FixtureLayout fixture in S.Fixtures()) rects.Add((fixture.Footprint, $"箱形家具 z = {fixture.CenterZ}"));

            for (int i = 0; i < rects.Count; i++)
                for (int j = i + 1; j < rects.Count; j++)
                    Assert.IsFalse(Shrink(rects[i].rect).Overlaps(Shrink(rects[j].rect)), $"{rects[i].what} 和 {rects[j].what} 重疊");

            float columnOuter = S.ColumnX + S.ColumnSize / 2f;
            Assert.GreaterOrEqual(S.PlatformHalfWidth - columnOuter, S.MinColumnToEdge, "柱子離月台邊緣 1 公尺以上（國交省解釋基準）");
            Assert.GreaterOrEqual(S.WalkableHalfWidth - (S.ShaftHalfWidth + S.WallMargin), 1.2f, "樓梯井旁邊的通道夠寬");
            foreach (S.BenchLayout bench in S.Benches)
                Assert.LessOrEqual(Mathf.Max(Mathf.Abs(bench.Footprint.xMin), Mathf.Abs(bench.Footprint.xMax)), S.ColumnX - S.ColumnBlockRadius, "長椅在兩排柱子之間的中央帶");
            foreach (S.FixtureLayout fixture in S.Fixtures())
                Assert.LessOrEqual(Mathf.Max(Mathf.Abs(fixture.Footprint.xMin), Mathf.Abs(fixture.Footprint.xMax)), S.ColumnX - S.ColumnBlockRadius, "家具在中央帶");
        }

        static Rect Shrink(Rect r) => Rect.MinMaxRect(r.xMin + 1e-3f, r.yMin + 1e-3f, r.xMax - 1e-3f, r.yMax - 1e-3f);

        // ---- 樓梯井：樓梯夾在兩台電扶梯中間（2026-12-06 加第二台、下行） ----

        /// <summary>通勤流程在樓梯口放的「出站」的寬度（CommuteLoop.OnEntered 的 AddExit，size.x）。</summary>
        const float StationExitWidth = 1.8f;

        [Test]
        public void Shaft_UpEscalatorStairAndDownEscalator_FillTheShaftExactly_AndDoNotOverlap()
        {
            // -X 外牆的內面 → 上行電扶梯 → 隔牆 → 樓梯 → 隔牆 → 下行電扶梯 → +X 外牆的內面：一段接一段，沒有縫、不重疊
            // （你 2026-12-06 決定照「靠左走」：下行在 +X、上行在 -X）
            var parts = new List<(float x0, float x1, string what)>
            {
                (S.UpEscalatorCenterX - S.EscalatorWidth / 2f, S.UpEscalatorCenterX + S.EscalatorWidth / 2f, "上行電扶梯"),
                (-S.DividerX - S.DividerWidth / 2f, -S.DividerX + S.DividerWidth / 2f, "-X 的隔牆"),
                (S.StairCenterX - S.StairWidth / 2f, S.StairCenterX + S.StairWidth / 2f, "樓梯"),
                (S.DividerX - S.DividerWidth / 2f, S.DividerX + S.DividerWidth / 2f, "+X 的隔牆"),
                (S.DownEscalatorCenterX - S.EscalatorWidth / 2f, S.DownEscalatorCenterX + S.EscalatorWidth / 2f, "下行電扶梯"),
            };
            Assert.AreEqual(-S.ShaftInnerHalfWidth, parts[0].x0, 1e-4f, "上行電扶梯貼著 -X 的外牆");
            for (int i = 1; i < parts.Count; i++)
                Assert.AreEqual(parts[i - 1].x1, parts[i].x0, 1e-4f, $"{parts[i - 1].what} 和 {parts[i].what} 之間沒有縫、也不重疊");
            Assert.AreEqual(S.ShaftInnerHalfWidth, parts[parts.Count - 1].x1, 1e-4f, "下行電扶梯貼著 +X 的外牆");
            Assert.AreEqual(S.ShaftInnerHalfWidth + S.ShaftWallThickness, S.ShaftHalfWidth, 1e-4f);

            // 兩台電扶梯：一台上行（-X）、一台下行（+X），中間隔著樓梯
            Assert.AreEqual(S.EscalatorCount, S.Escalators.Length);
            S.EscalatorLane up = S.Escalators.Single(l => l.Direction == StationEscalator.Travel.Up);
            S.EscalatorLane down = S.Escalators.Single(l => l.Direction == StationEscalator.Travel.Down);
            Assert.AreEqual(S.UpEscalatorCenterX, up.CenterX, 1e-4f);
            Assert.AreEqual(S.DownEscalatorCenterX, down.CenterX, 1e-4f);
            Assert.Less(up.CenterX, 0f, "上行在 -X 側（靠左走：從大廳下來的人走在他的左手邊 +X 側，所以下行在 +X）");
            Assert.Greater(down.CenterX, 0f, "下行在 +X 側");
            Assert.AreNotEqual(up.Name, down.Name);
            Assert.GreaterOrEqual(down.CenterX - up.CenterX - S.EscalatorWidth, S.StairWidth + 2f * S.DividerWidth - 1e-4f, "兩台電扶梯不重疊，中間是樓梯和兩道隔牆");
            foreach (S.EscalatorLane lane in S.Escalators)
            {
                float a = lane.WallFaceX(-1), b = lane.WallFaceX(1);
                Assert.AreEqual(S.EscalatorWidth, b - a, 1e-4f, $"{lane.Name}：兩側牆面之間就是電扶梯的寬度");
                Assert.AreEqual(lane.CenterX, (a + b) / 2f, 1e-4f, $"{lane.Name} 在兩道牆的正中間");
                Assert.AreEqual(lane.OuterSide * S.ShaftInnerHalfWidth, lane.WallFaceX(lane.OuterSide), 1e-4f, $"{lane.Name} 的外側是樓梯井的外牆");
                Assert.AreEqual(S.DividerX + S.DividerWidth / 2f, Mathf.Abs(lane.WallFaceX(-lane.OuterSide)), 1e-4f, $"{lane.Name} 的內側是隔牆");
                Assert.LessOrEqual(S.EscalatorStepWidth + 0.2f, b - a, $"{lane.Name}：踏板加兩側的裙板放得進去");
            }

            // 樓梯：國交省指引的有效寬度 120 cm 以上（標準），也放得下樓梯口的「出站」；start 在樓梯的中線上
            Assert.GreaterOrEqual(S.StairWidth, 1.2f, "樓梯寬 1.2 公尺以上（國交省的旅客設施指引：標準的做法）");
            Assert.GreaterOrEqual(S.StairWidth, StationExitWidth - 1e-4f, "「出站」（寬 1.8 公尺）放得進樓梯，不伸進電扶梯");
            Assert.AreEqual(S.StairCenterX, S.StartPosition.x, 1e-4f);
        }

        [Test]
        public void ShaftSidePassages_AreWiderThanTheLegalMinimum_AndNoColumnStandsInTheShaft()
        {
            // 通道：樓梯井外牆到月台邊緣（國交省解釋基準 1.5 公尺、遊戲 2.0 公尺），可以走的部分 1.2 公尺以上
            Assert.AreEqual(S.PlatformHalfWidth - S.ShaftHalfWidth, S.ShaftSidePassage, 1e-4f);
            Assert.GreaterOrEqual(S.ShaftSidePassage, S.MinShaftToEdge, "國交省解釋基準：月台上的こ線橋口等離月台邊緣 1.5 m 以上");
            Assert.GreaterOrEqual(S.ShaftSidePassage, S.DesignShaftToEdge, "遊戲自己訂的下限 2.0 公尺");
            Assert.GreaterOrEqual(S.ShaftSidePassage - (S.TactileFromEdge + S.TactileWidth), 0.9f, "牆和警示磚之間至少 0.9 公尺");
            Assert.GreaterOrEqual(S.WalkableHalfWidth - (S.ShaftHalfWidth + S.WallMargin), 1.2f, "可以走的部分至少 1.2 公尺");

            // 柱子：沒有一根在樓梯井裡；離月台邊緣 1.0 公尺以上；只有樓梯井旁邊那兩組框架沒有柱子
            Rect shaft = S.XZRect(-S.ShaftHalfWidth, S.ShaftHalfWidth, S.StairFootZ, S.ShaftEndZ);
            List<Vector3> columns = S.ColumnPositions();
            foreach (Vector3 c in columns)
            {
                Rect column = S.XZRect(c.x - S.ColumnSize / 2f, c.x + S.ColumnSize / 2f, c.z - S.ColumnSize / 2f, c.z + S.ColumnSize / 2f);
                Assert.IsFalse(Shrink(column).Overlaps(Shrink(shaft)), $"柱子 {c} 在樓梯井裡");
                Assert.GreaterOrEqual(S.PlatformHalfWidth - (Mathf.Abs(c.x) + S.ColumnSize / 2f), S.MinColumnToEdge, $"柱子 {c} 離月台邊緣 1 公尺以上");
            }
            int[] withoutColumns = Enumerable.Range(0, S.FrameCount).Where(i => !S.FrameHasColumns(i)).ToArray();
            CollectionAssert.AreEquivalent(new[] { -4f, 4f }, withoutColumns.Select(S.FrameZ).ToArray(), "只有樓梯井旁邊（z = -4、4）的框架沒有柱子");
            Assert.AreEqual((S.FrameCount - withoutColumns.Length) * 2, columns.Count, "其他框架兩側各一根");
            foreach (int i in withoutColumns) Assert.IsTrue(S.FrameInShaft(S.FrameZ(i)));
        }

        [Test]
        public void WalkableArea_ExcludesTheWholeShaft_ButKeepsBothSidePassagesOpen()
        {
            RectWalkableArea area = S.CreateWalkableArea();
            Rect block = S.ShaftBlock;
            Assert.AreEqual(-S.ShaftHalfWidth - S.WallMargin, block.xMin, 1e-4f);
            Assert.AreEqual(S.ShaftHalfWidth + S.WallMargin, block.xMax, 1e-4f);
            for (float z = S.StairFootZ - S.WallMargin + 0.02f; z < S.ShaftEndZ + S.WallMargin; z += 0.25f)
            {
                // 樓梯井（含牆外的距離）整個不能走：下行電扶梯、樓梯、上行電扶梯都一樣
                for (float x = block.xMin + 0.02f; x < block.xMax; x += 0.1f)
                    Assert.IsFalse(area.Contains(new Vector3(x, 0f, z)), $"樓梯井的 ({x:F2}, {z:F2}) 不能走");
                // 兩側的通道：從牆外的距離到月台邊緣的安全距離都可以走（樓梯井旁邊沒有柱子）
                foreach (int side in new[] { -1, 1 })
                    for (float x = block.xMax + 0.02f; x <= S.WalkableHalfWidth - 0.02f; x += 0.1f)
                        Assert.IsTrue(area.Contains(new Vector3(side * x, 0f, z)), $"樓梯井旁邊的通道 ({side * x:F2}, {z:F2}) 要能走");
            }
            Assert.IsTrue(area.Contains(new Vector3(S.DownEscalatorCenterX, 0f, S.StairFootZ - 0.6f)), "下行電扶梯出來的地方（樓梯口外）可以走");
            Assert.IsTrue(area.Contains(new Vector3(S.UpEscalatorCenterX, 0f, S.StairFootZ - 0.6f)), "上行電扶梯前面可以走");
        }

        [Test]
        public void QueueLines_BesideTheShaftOrInFrontOfIt_StopShortOfTheShaftLine()
        {
            float start = S.PlatformHalfWidth - S.QueueLineStartFromEdge;
            int clipped = 0;
            foreach (float door in S.BoardingDoorZs())
                foreach (int side in new[] { -1, 1 })
                {
                    float z = door + side * S.QueueLineOffset;
                    float inner = S.QueueLineInnerX(z);
                    // 樓梯井旁邊、樓梯口前 1 公尺以內的要變短；離得遠的不變（邊界附近 3 公分不判斷）
                    bool clearlyNear = z > S.StairFootZ - S.QueueClearInFrontOfShaft + 0.03f && z < S.ShaftEndZ - 0.03f;
                    bool clearlyFar = z < S.StairFootZ - S.QueueClearInFrontOfShaft - 0.03f || z > S.ShaftEndZ + 0.03f;
                    if (clearlyNear) Assert.IsTrue(S.QueueLineNearShaft(z), $"z = {z:F2} 在樓梯井旁邊或樓梯口前面");
                    if (clearlyFar) Assert.IsFalse(S.QueueLineNearShaft(z), $"z = {z:F2} 離樓梯井很遠");
                    if (S.QueueLineNearShaft(z))
                    {
                        clipped++;
                        Assert.GreaterOrEqual(inner, S.ShaftHalfWidth + 0.05f, $"z = {z:F2} 的排隊線不能畫進樓梯井的牆，也不能擋在電扶梯的出口前");
                        Assert.GreaterOrEqual(start - inner, 0.5f, $"z = {z:F2} 的排隊線還有 0.5 公尺以上");
                    }
                    else
                    {
                        Assert.AreEqual(S.QueueLineLength, start - inner, 1e-4f, $"z = {z:F2} 的排隊線長度不變");
                    }
                }
            Assert.Greater(clipped, 0, "樓梯井旁邊有門位（排隊線要變短）");
        }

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
            float nearestColumn = S.ColumnPositions().Min(c => Vector3.Distance(heroine, c));
            Assert.LessOrEqual(nearestColumn, 1.5f, "heroine_wait 靠著柱子");
            Vector3 heroineFacing = Quaternion.Euler(0f, S.HeroineWaitYaw, 0f) * Vector3.forward;
            Assert.Greater(heroineFacing.x * Mathf.Sign(heroine.x), 0.99f, "她面向軌道等車");
            // 2026-12-09：她等的是列車停靠的那一側（2 號線，和下車的 from_train 同一側），第 2 節車廂第 2 道門的排隊線
            Assert.AreEqual(Mathf.Sign(TrainExteriorSpec.TrackX), Mathf.Sign(heroine.x), "heroine_wait 在列車停靠的那一側（2 號線）");
            Assert.AreEqual(Mathf.Sign(fromTrain.x), Mathf.Sign(heroine.x), "和 from_train 同一側");
            Assert.AreEqual(S.QueueLineOffset, Mathf.Abs(heroine.z - S.DoorZ(1, 1)), 0.05f, "第 2 節車廂第 2 道門的排隊線");
            Assert.That(S.PlatformHalfWidth - Mathf.Abs(heroine.x), Is.InRange(S.QueueHeadFromEdge, S.QueueLineStartFromEdge + S.QueueLineLength),
                "站在排隊線上、排第一個的人後面（不在警示磚上）");
        }

        [Test]
        public void WalkableArea_ExcludesTheStairsColumnsAndFurniture_ButKeepsEverySeatStandPosition()
        {
            RectWalkableArea area = S.CreateWalkableArea();
            Assert.IsTrue(area.Contains(S.StartPosition), "start");
            Assert.IsTrue(area.Contains(S.FromTrainPosition), "from_train");
            Assert.IsTrue(area.Contains(S.HeroineWaitPosition), "heroine_wait 在月台上");
            Assert.IsFalse(area.Contains(new Vector3(S.StairCenterX, 0f, S.StairFootZ + 0.2f)), "第一級樓梯不能走");
            foreach (S.EscalatorLane lane in S.Escalators)
                Assert.IsFalse(area.Contains(new Vector3(lane.CenterX, 0f, S.StairFootZ + 0.5f)), $"{lane.Name} 的下端不能走");
            foreach (Vector3 column in S.ColumnPositions())
                Assert.IsFalse(area.Contains(column), $"柱子 {column}");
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

            // 有乘客排隊的門位避開她的門位和 from_train 的門位（同一側、同一道門）
            Vector3 her = S.HeroineWaitPosition, fromTrain = S.FromTrainPosition;
            foreach ((int side, int car, int door) in S.QueueDoors)
            {
                float z = S.DoorZ(car, door);
                Assert.IsFalse(side == (int)Mathf.Sign(her.x) && Mathf.Abs(Mathf.Abs(z - her.z) - S.QueueLineOffset) < 0.05f,
                    $"({side}, {car}, {door}) 是她等車的門位");
                Assert.IsFalse(side == (int)Mathf.Sign(fromTrain.x) && Mathf.Abs(z - fromTrain.z) < 0.05f, $"({side}, {car}, {door}) 是 from_train 的門位");
            }
        }
    }
}
