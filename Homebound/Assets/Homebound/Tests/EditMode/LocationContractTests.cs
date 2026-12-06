using NUnit.Framework;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Locations;

namespace Homebound.Tests.EditMode
{
    /// <summary>地點的共用規格（M5）：可走範圍的形狀與移動、定義檔的檢查、車廂沿用原本的範圍。</summary>
    public class LocationContractTests
    {
        /// <summary>L 形走道：x 0–4、z 0–1 的橫條，加上 x 3–4、z 0–5 的直條；中間有一根柱子和一張長椅。</summary>
        static RectWalkableArea LShape()
        {
            return new RectWalkableArea()
                .AddArea(0f, 4f, 0f, 1f)
                .AddArea(3f, 4f, 0f, 5f)
                .BlockCircle(new Vector3(1.5f, 0f, 0.5f), 0.2f)
                .Block(3.4f, 4f, 2.5f, 3.5f);
        }

        [Test]
        public void Rect_Contains_IsTheUnionMinusObstacles()
        {
            RectWalkableArea a = LShape();
            Assert.IsTrue(a.Contains(new Vector3(0.5f, 0f, 0.5f)), "橫條裡");
            Assert.IsTrue(a.Contains(new Vector3(3.5f, 0f, 4.5f)), "直條裡");
            Assert.IsFalse(a.Contains(new Vector3(1f, 0f, 3f)), "L 形的缺角不能走");
            Assert.IsFalse(a.Contains(new Vector3(1.5f, 0f, 0.5f)), "柱子裡");
            Assert.IsFalse(a.Contains(new Vector3(3.7f, 0f, 3f)), "長椅上");
            Assert.IsTrue(a.Contains(new Vector3(3.2f, 0f, 3f)), "長椅旁邊的走道");
            Assert.IsTrue(a.Contains(new Vector3(4f, 0f, 0f)), "邊界上算在範圍內");
        }

        [Test]
        public void Rect_ClampPoint_MovesToTheNearestWalkableSpot()
        {
            RectWalkableArea a = LShape();
            Vector3 outside = a.Clamp(new Vector3(-1f, 0f, 0.5f));
            Assert.AreEqual(0f, outside.x, 1e-4f);
            Assert.AreEqual(0.5f, outside.z, 1e-4f);

            Vector3 inPillar = a.Clamp(new Vector3(1.5f, 0f, 0.45f));
            Assert.IsTrue(a.Contains(inPillar), $"推出柱子後要在範圍內：{inPillar}");
            Assert.Less(Vector3.Distance(inPillar, new Vector3(1.5f, 0f, 0.45f)), 0.25f, "推到最近的地方");

            Vector3 onBench = a.Clamp(new Vector3(3.6f, 0f, 3f));
            Assert.IsTrue(a.Contains(onBench), $"推出長椅後要在範圍內：{onBench}");
            Assert.AreEqual(3.4f, onBench.x, 0.01f, "往最近的邊（走道那一側）推");

            Vector3 inCorner = a.Clamp(new Vector3(1f, 0f, 3f));
            Assert.IsTrue(a.Contains(inCorner), $"缺角的點要夾回範圍內：{inCorner}");
        }

        [Test]
        public void Rect_Move_SlidesAlongWalls_AndNeverLeaves()
        {
            RectWalkableArea a = LShape();
            // 斜著往牆走：z 被牆擋住，x 照樣前進
            Vector3 from = new Vector3(0.5f, 0f, 0.95f);
            Vector3 to = a.Clamp(from, from + new Vector3(0.3f, 0f, 0.3f));
            Assert.IsTrue(a.Contains(to), $"不能走出範圍：{to}");
            Assert.AreEqual(0.8f, to.x, 1e-3f, "沿著牆滑過去，x 照樣前進");
            Assert.AreEqual(1f, to.z, 1e-3f, "z 停在牆邊");

            // 隨機亂走 2000 步，每一步都要留在範圍內
            var rng = new System.Random(5);
            Vector3 p = new Vector3(0.3f, 0f, 0.3f);
            for (int i = 0; i < 2000; i++)
            {
                var step = new Vector3((float)(rng.NextDouble() - 0.5) * 0.2f, 0f, (float)(rng.NextDouble() - 0.5) * 0.2f);
                p = a.Clamp(p, p + step);
                Assert.IsTrue(a.Contains(p, 1e-3f), $"第 {i} 步走出範圍：{p}");
            }
        }

        [Test]
        public void Rect_Move_CannotTunnelThroughAThinObstacle()
        {
            var a = new RectWalkableArea().AddArea(0f, 4f, 0f, 1f).Block(2f, 2.05f, 0f, 1f);
            Vector3 to = a.Clamp(new Vector3(1f, 0f, 0.5f), new Vector3(3f, 0f, 0.5f));
            Assert.LessOrEqual(to.x, 2.0001f, $"一大步也不能穿過 5 公分的牆：{to}");
        }

        [Test]
        public void Rect_Move_HeadOnIntoAPillar_Stops_OffCenter_SlidesAround()
        {
            RectWalkableArea a = LShape();
            Vector3 p = new Vector3(0.5f, 0f, 0.5f);
            for (int i = 0; i < 100; i++) p = a.Clamp(p, p + new Vector3(0.03f, 0f, 0f));
            Assert.AreEqual(1.3f, p.x, 2e-3f, "正對柱子中心走過去：停在柱子前面，不會穿過去");

            p = new Vector3(0.5f, 0f, 0.62f);
            for (int i = 0; i < 200; i++) p = a.Clamp(p, p + new Vector3(0.03f, 0f, 0f));
            Assert.AreEqual(4f, p.x, 1e-3f, "偏一點撞上柱子：沿著柱子滑過去，繼續走到底");
        }

        [Test]
        public void Rect_Move_CanTurnTheCornerOfAnLShape()
        {
            RectWalkableArea a = LShape();
            Vector3 p = new Vector3(0.5f, 0f, 0.85f);
            for (int i = 0; i < 200; i++) p = a.Clamp(p, p + new Vector3(0.03f, 0f, 0f));
            Assert.AreEqual(4f, p.x, 1e-3f, "沿著橫條走到底（從柱子旁邊經過）");
            for (int i = 0; i < 200; i++) p = a.Clamp(p, p + new Vector3(-0.005f, 0f, 0.03f));
            Assert.Greater(p.z, 4.5f, $"轉進直條往上走到底（繞過長椅）：{p}");
        }

        [Test]
        public void TrainCarArea_IsTheSameAsTheCarSpec()
        {
            var car = TrainCarWalkableArea.Instance;
            Vector3[] samples = { new Vector3(0f, 0f, 0f), new Vector3(1.3f, 0f, 0f), new Vector3(1.39f, 0f, TrainCarSpec.DoorCenters[0]), new Vector3(0f, 0f, 50f) };
            foreach (Vector3 s in samples)
            {
                Assert.AreEqual(TrainCarSpec.ClampToWalkable(s), car.Clamp(s));
                Assert.AreEqual(TrainCarSpec.IsWalkable(s), car.Contains(s));
            }
        }

        [Test]
        public void Definition_Validate_FollowsR18_AndNeedsAPrefabWithLocationRoot()
        {
            var def = ScriptableObject.CreateInstance<LocationDefinition>();
            try
            {
                def.id = "test_room";
                def.displayName = "【自動測試】房間";
                def.privacy = LocationPrivacy.Private;
                def.hasPassengers = true;
                Assert.IsTrue(def.Validate().Exists(p => p.Contains("R18")), "Private 地點掛乘客系統要擋下");
                Assert.IsTrue(def.Validate().Exists(p => p.Contains("prefab")), "沒有 prefab 要擋下");

                def.hasPassengers = false;
                var prefab = new GameObject("【自動測試】沒有 LocationRoot");
                try
                {
                    def.prefab = prefab;
                    Assert.IsTrue(def.Validate().Exists(p => p.Contains("LocationRoot")), "prefab 沒有 LocationRoot 要擋下");
                    prefab.AddComponent<LocationRoot>();
                    CollectionAssert.IsEmpty(def.Validate());
                }
                finally
                {
                    Object.DestroyImmediate(prefab);
                }
            }
            finally
            {
                Object.DestroyImmediate(def);
            }
        }
    }
}
