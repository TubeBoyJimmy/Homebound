using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Homebound.Runtime.Photo;

namespace Homebound.Tests.EditMode.Photo
{
    /// <summary>
    /// 拍照的軌道鏡頭（第八批 W3-C）：R16、R13 的三條限制在任何輸入下都守得住——鏡頭離地 1.2–2.2 公尺、往上仰不超過 10 度、
    /// 到她中軸的水平距離不小於 0.9 公尺。用很多組隨機輸入打（很大的值、同時好幾種、連續很多幀），房間有牆、柱子、旁邊有人。
    /// 世界是假的（<see cref="FakeSpace"/>，【自動測試】），所以只測限制的數學；PlayMode 另外在真的公園裡打一次。
    /// </summary>
    public class PhotoCameraRigTests
    {
        /// <summary>【自動測試】的假世界：她站在 axis，四面牆是一個房間，加一根柱子、一個旁邊的人；她的身體當成半徑 bodyRadius 的直立圓柱。</summary>
        sealed class FakeSpace : IPhotoSpace
        {
            public Vector3 AxisPoint;
            public Rect Room = Rect.MinMaxRect(-3f, -1.6f, 3.5f, 5f);
            public readonly List<(Vector2 center, float radius)> Pillars = new List<(Vector2, float)>();
            public readonly List<(Vector2 center, float radius)> People = new List<(Vector2, float)>();
            public float BodyRadius = 0.3f;

            public Vector3 Axis => new Vector3(AxisPoint.x, 0f, AxisPoint.z);
            public float FloorY => 0f;
            public Vector3 Pivot => Axis + Vector3.up * 1.25f;

            /// <summary>鏡頭的球（半徑 CameraRadius）碰到牆或柱子。</summary>
            public bool Solid(Vector3 p)
            {
                float r = PhotoSpec.CameraRadius;
                if (p.x - r < Room.xMin || p.x + r > Room.xMax || p.z - r < Room.yMin || p.z + r > Room.yMax) return true;
                var q = new Vector2(p.x, p.z);
                foreach ((Vector2 c, float radius) in Pillars)
                    if ((q - c).magnitude < radius + r) return true;
                return false;
            }

            public bool Blocked(Vector3 from, Vector3 to, out float fraction)
            {
                fraction = 1f;
                int steps = Mathf.Max(2, Mathf.CeilToInt((to - from).magnitude / 0.01f));
                for (int i = 1; i <= steps; i++)
                {
                    float t = (float)i / steps;
                    if (!Solid(Vector3.Lerp(from, to, t))) continue;
                    fraction = (float)(i - 1) / steps;
                    return true;
                }
                return false;
            }

            public bool InsideOthers(Vector3 position)
            {
                var q = new Vector2(position.x, position.z);
                foreach ((Vector2 c, float radius) in People)
                    if ((q - c).magnitude < radius + PhotoSpec.OthersClearance) return true;
                return false;
            }

            public float BodySurfaceDistance(Vector3 position)
            {
                var q = new Vector2(position.x - AxisPoint.x, position.z - AxisPoint.z);
                return q.magnitude - BodyRadius;
            }
        }

        static void AssertRules(PhotoCameraRig rig, FakeSpace space, string where)
        {
            Vector3 p = rig.Position;
            float height = rig.HeightOf(p);
            float pitch = PhotoCameraRig.PitchUpDegrees(rig.Rotation);
            float distance = rig.HorizontalDistance(p);
            Assert.GreaterOrEqual(height, PhotoSpec.MinCameraHeight - 1e-3f, $"{where}：鏡頭離地 {height:F3} 公尺（R16：至少 1.2）");
            Assert.LessOrEqual(height, PhotoSpec.MaxCameraHeight + 1e-3f, $"{where}：鏡頭離地 {height:F3} 公尺（最多 2.2）");
            Assert.LessOrEqual(pitch, PhotoSpec.MaxPitchUpDegrees + 0.05f, $"{where}：鏡頭往上仰 {pitch:F2} 度（R16：最多 10）");
            Assert.GreaterOrEqual(distance, PhotoSpec.MinDistance - 1e-3f, $"{where}：鏡頭到她的中軸 {distance:F3} 公尺（R13：至少 0.9）");
            Assert.GreaterOrEqual(rig.Fov, PhotoSpec.MinFov - 1e-3f);
            Assert.LessOrEqual(rig.Fov, PhotoSpec.MaxFov + 1e-3f);
            Assert.IsFalse(float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z), where + "：位置是 NaN");
        }

        static PhotoCommand RandomCommand(System.Random r)
        {
            float Big(float scale) => (float)(r.NextDouble() * 2.0 - 1.0) * scale * (r.NextDouble() < 0.15 ? 12f : 1f);
            var c = PhotoCommand.None;
            if (r.NextDouble() < 0.7) c.Orbit = Big(40f);
            if (r.NextDouble() < 0.7) c.Rise = Big(0.6f);
            if (r.NextDouble() < 0.6) c.Dolly = Big(0.8f);
            if (r.NextDouble() < 0.5) c.Zoom = Big(15f);
            if (r.NextDouble() < 0.5) c.Pan = new Vector2(Big(0.4f), Big(0.5f));
            c.ResetFraming = r.NextDouble() < 0.02;
            return c;
        }

        [Test]
        public void AnyInput_KeepsHeightPitchAndDistance_InAnEmptyRoom()
        {
            var space = new FakeSpace { AxisPoint = new Vector3(0.2f, 0f, 1.1f), Room = Rect.MinMaxRect(-20f, -20f, 20f, 20f) };
            for (int seed = 1; seed <= 6; seed++)
            {
                var rig = new PhotoCameraRig(space);
                rig.Begin(new Vector3(0f, 1.5f, 3f), 1.3f, PhotoSpec.DefaultFov);
                AssertRules(rig, space, $"開始（種子 {seed}）");
                var r = new System.Random(seed);
                for (int step = 0; step < 2500; step++)
                {
                    rig.Apply(RandomCommand(r));
                    AssertRules(rig, space, $"種子 {seed} 第 {step} 步");
                }
            }
        }

        [Test]
        public void AnyInput_KeepsTheRules_AndNeverEntersWallsPillarsOrPeople()
        {
            var space = new FakeSpace { AxisPoint = new Vector3(0f, 0f, -0.6f) }; // 她靠近房間的一面牆
            space.Pillars.Add((new Vector2(1.4f, 0.6f), 0.25f));
            space.People.Add((new Vector2(-1.3f, 1.2f), 0.35f));
            for (int seed = 11; seed <= 16; seed++)
            {
                var rig = new PhotoCameraRig(space);
                rig.Begin(new Vector3(0f, 1.5f, 2.2f), 1.3f, PhotoSpec.DefaultFov);
                var r = new System.Random(seed);
                for (int step = 0; step < 2500; step++)
                {
                    rig.Apply(RandomCommand(r));
                    string where = $"種子 {seed} 第 {step} 步";
                    AssertRules(rig, space, where);
                    Assert.IsFalse(space.Solid(rig.Position), $"{where}：鏡頭在牆或柱子裡 {rig.Position}");
                    Assert.IsFalse(space.InsideOthers(rig.Position), $"{where}：鏡頭在別人的身體裡 {rig.Position}");
                    Assert.GreaterOrEqual(space.BodySurfaceDistance(rig.Position), PhotoSpec.BodyClearance - 1e-3f, where + "：離她的身體太近");
                }
            }
        }

        [Test]
        public void Begin_FromAnyStartingPoint_StillKeepsTheThreeRules()
        {
            var space = new FakeSpace { AxisPoint = new Vector3(0.5f, 0f, 0.4f) };
            space.Pillars.Add((new Vector2(-0.8f, 1.6f), 0.3f));
            var r = new System.Random(7);
            for (int i = 0; i < 600; i++)
            {
                // 地板下、她身體裡、牆外、很高、很近…都可能
                var start = new Vector3((float)(r.NextDouble() * 12 - 6), (float)(r.NextDouble() * 5 - 1.5), (float)(r.NextDouble() * 12 - 6));
                var rig = new PhotoCameraRig(space);
                rig.Begin(start, (float)(r.NextDouble() * 3 - 0.5), (float)(r.NextDouble() * 120));
                AssertRules(rig, space, $"從 {start} 開始");
            }
        }

        [Test]
        public void LookingUpIsCapped_EvenWhenAimingAtHerFaceFromTheLowestHeight()
        {
            var space = new FakeSpace { AxisPoint = Vector3.zero, Room = Rect.MinMaxRect(-20f, -20f, 20f, 20f) };
            var rig = new PhotoCameraRig(space);
            // 鏡頭在最低的 1.2 公尺、最近的 0.9 公尺，瞄準 2 公尺高的地方：一定被夾到往上仰 10 度以內
            rig.Begin(new Vector3(0f, 1.2f, PhotoSpec.MinDistance), 2.0f, 40f);
            AssertRules(rig, space, "最低、最近、瞄得很高");
            Assert.AreEqual(PhotoSpec.MinCameraHeight, rig.HeightOf(rig.Position), 1e-3f);
            Assert.LessOrEqual(PhotoCameraRig.PitchUpDegrees(rig.Rotation), 10.05f);
            // 一直往下、往前、往上瞄
            for (int i = 0; i < 200; i++)
            {
                rig.Apply(new PhotoCommand { Pose = -1, Rise = -1f, Dolly = -1f, Pan = new Vector2(0f, 1f) });
                AssertRules(rig, space, $"一直壓低、靠近、往上瞄（第 {i} 幀）");
            }
            var low = new PhotoFraming { Height = 0.5f, Distance = 2f, AimHeight = 1f, Fov = 40f };
            Assert.AreEqual(PhotoLimit.TooLow, rig.Clamp(ref low), "太低：說得出是哪一條限制");
            Assert.AreEqual(PhotoSpec.MinCameraHeight, low.Height, 1e-4f);
        }

        [Test]
        public void HittingAWall_PushesTheCameraForward_OrStops_ButNeverCloserThanTheLimit()
        {
            var space = new FakeSpace { AxisPoint = Vector3.zero, Room = Rect.MinMaxRect(-4f, -4f, 4f, 1.6f) }; // 她面前 1.6 公尺就是牆
            var rig = new PhotoCameraRig(space);
            rig.Begin(new Vector3(0f, 1.5f, 3f), 1.3f, 40f); // 想從牆外開始
            AssertRules(rig, space, "從牆外開始");
            Assert.IsFalse(space.Solid(rig.Position), "鏡頭被推回牆的這一邊");
            float before = rig.HorizontalDistance(rig.Position);
            rig.Apply(new PhotoCommand { Pose = -1, Dolly = 3f }); // 往後退：撞牆
            Assert.IsFalse(space.Solid(rig.Position), "往後退撞到牆：停在牆前");
            Assert.LessOrEqual(rig.HorizontalDistance(rig.Position), 1.6f - PhotoSpec.CameraRadius + 1e-3f);
            Assert.GreaterOrEqual(rig.HorizontalDistance(rig.Position), before - 1e-3f, "不會因為撞牆反而更靠近她");

            // 她貼著牆站（牆在她背後 0.5 公尺）：鏡頭繞到她背後會被擋住，停在原地，規則照樣守住
            var tight = new FakeSpace { AxisPoint = Vector3.zero, Room = Rect.MinMaxRect(-4f, -0.5f, 4f, 4f) };
            var rig2 = new PhotoCameraRig(tight);
            rig2.Begin(new Vector3(0f, 1.5f, 2f), 1.3f, 40f);
            for (int i = 0; i < 90; i++)
            {
                rig2.Apply(new PhotoCommand { Pose = -1, Orbit = 4f });
                AssertRules(rig2, tight, $"往她背後繞（第 {i} 幀）");
                Assert.IsFalse(tight.Solid(rig2.Position));
            }
        }

        [Test]
        public void Reset_GoesBackToTheFirstFraming()
        {
            var space = new FakeSpace { AxisPoint = Vector3.zero, Room = Rect.MinMaxRect(-20f, -20f, 20f, 20f) };
            var rig = new PhotoCameraRig(space);
            rig.Begin(new Vector3(0f, 1.5f, 2f), 1.3f, 40f);
            Vector3 first = rig.Position;
            rig.Apply(new PhotoCommand { Pose = -1, Orbit = 70f, Rise = 0.4f, Dolly = 1f, Zoom = -10f });
            Assert.Greater((rig.Position - first).magnitude, 0.5f);
            rig.Apply(new PhotoCommand { Pose = -1, ResetFraming = true });
            Assert.Less((rig.Position - first).magnitude, 1e-3f);
        }
    }
}
