using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Homebound.Runtime.Locations;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 共用的樹（Locations/Nature/，第八批 W5-B）：不用建地點，直接長樹、看網格的數字。
    /// <list type="bullet">
    /// <item>同一個種子長出同一棵（網格的雜湊一樣）；不同的種子不一樣。</item>
    /// <item>不是蘑菇（<see cref="TreeMetrics"/>）：樹冠的輪廓細的地方凹凸不平、樹冠裡面是空的、分岔以上看得到夠多的枝。門檻見 <see cref="TreeSpec"/>：
    /// 2026-12-10 量了舊的「樹幹＋幾顆大球」的公園樹（開工前的算法重算）和新的樹之後定的。</item>
    /// <item>每棵樹的三角形在上限內；可走範圍上方 2.5 公尺以下沒有枝葉；風：分岔以下不動、每一個分枝的接點兩邊動得一樣（不會斷開）。</item>
    /// <item>葉叢的圖集：每一格有葉子、四周是透明的、遠的 mipmap 的覆蓋率和近的差不多（遠處的樹冠不會變透明）。</item>
    /// <item>公園的樹的位置和開工前一樣（交辦：位置照現在的）。</item>
    /// </list>
    /// </summary>
    public class TreeSpecTests
    {
        static TreeResult Grow(TreeKind kind, int seed, out TreeMesh bark, out TreeMesh leaves, TreeDetail detail = TreeDetail.Near, System.Func<Vector3, float> floor = null)
        {
            bark = new TreeMesh();
            leaves = new TreeMesh();
            return TreeBuilder.Grow(new TreeRequest(kind, Vector3.zero, seed, 0f, 0f, detail), bark, leaves, floor);
        }

        // ---- 種子 ----

        [Test]
        public void SameSeed_GrowsTheSameTree_AndDifferentSeedsGrowDifferentTrees([ValueSource(typeof(TreeSpecies), nameof(TreeSpecies.All))] TreeKind kind)
        {
            Grow(kind, 1234, out TreeMesh barkA, out TreeMesh leavesA);
            Grow(kind, 1234, out TreeMesh barkB, out TreeMesh leavesB);
            Grow(kind, 98765, out TreeMesh barkC, out TreeMesh leavesC);
            Assert.Greater(leavesA.VertexCount, 100, $"{kind}：有葉叢");
            Assert.Greater(barkA.VertexCount, 100, $"{kind}：有樹皮");
            Assert.AreEqual(barkA.Hash(), barkB.Hash(), $"{kind}：同一個種子，樹皮的網格一樣");
            Assert.AreEqual(leavesA.Hash(), leavesB.Hash(), $"{kind}：同一個種子，葉叢的網格一樣");
            Assert.AreNotEqual(barkA.Hash(), barkC.Hash(), $"{kind}：不同的種子，樹皮的網格不一樣");
            Assert.AreNotEqual(leavesA.Hash(), leavesC.Hash(), $"{kind}：不同的種子，葉叢的網格不一樣");
        }

        // ---- 不是蘑菇 ----

        /// <summary>
        /// 每個樹種、三個種子：
        /// 輪廓的凹凸 ≥ <see cref="TreeSpec.MinSilhouetteIrregularity"/>（四個方向看，40 個高度的左右寬度、40 個水平位置的頂的高度，相鄰三格的二階差分的中位數 ÷ 樹冠的大小；
        /// 幾顆大球拼起來的蘑菇頭是一段一段平滑的弧線，量起來很小：舊的公園樹 0.0061–0.0115，見 <see cref="TreeSpec.MinSilhouetteIrregularity"/>）；
        /// 樹冠中心（正規化半徑 0.45 內）的葉叢密度 ≤ 外層（0.7–1.15）的 <see cref="TreeSpec.MaxInnerToOuterDensity"/> 倍（裡面是空的，看得到枝和天空）；
        /// 分岔以上，根部半徑 2 公分以上、長 0.6 公尺以上的枝 ≥ <see cref="TreeSpec.MinVisibleBranches"/> 根（站在樹下看得到真的枝條）。
        /// </summary>
        [Test]
        public void EveryTree_IsNotAMushroom([ValueSource(typeof(TreeSpecies), nameof(TreeSpecies.All))] TreeKind kind)
        {
            var report = new List<string>();
            foreach (int seed in new[] { 11, 2027, 90001 })
            {
                TreeResult tree = Grow(kind, seed, out _, out _);
                float rough = TreeMetrics.OutlineRoughness(TreeMetrics.CardOutlinePoints(tree), tree.Position, out string detail);
                float density = TreeMetrics.InnerToOuterDensity(tree.CardCenters, tree.CrownCenter, tree.CrownRadii);
                report.Add($"{kind} 種子 {seed}：凹凸 {rough:F3}（{detail}）、中心÷外層 {density:F2}、看得到的枝 {tree.VisibleBranches}、卡片 {tree.Cards}、三角形 {tree.Triangles}");
                Assert.GreaterOrEqual(rough, TreeSpec.MinSilhouetteIrregularity, $"{kind} 種子 {seed}：樹冠的輪廓太平滑（像一顆球）：{rough:F3}（{detail}）");
                Assert.LessOrEqual(density, TreeSpec.MaxInnerToOuterDensity, $"{kind} 種子 {seed}：樹冠裡面塞滿了葉子（中心÷外層 {density:F2}）");
                Assert.GreaterOrEqual(tree.VisibleBranches, TreeSpec.MinVisibleBranches, $"{kind} 種子 {seed}：看得到的枝只有 {tree.VisibleBranches} 根");
            }
            Debug.Log(string.Join("\n", report));
        }

        // ---- 預算 ----

        [Test]
        public void EveryTree_StaysWithinItsTriangleBudget_AtEveryDetail([ValueSource(typeof(TreeSpecies), nameof(TreeSpecies.All))] TreeKind kind)
        {
            var report = new List<string>();
            foreach ((TreeDetail detail, int max) in new[] { (TreeDetail.Near, TreeSpec.MaxTrianglesNear), (TreeDetail.Mid, TreeSpec.MaxTrianglesMid), (TreeDetail.Far, TreeSpec.MaxTrianglesFar) })
            {
                foreach (int seed in new[] { 5, 77 })
                {
                    TreeResult tree = Grow(kind, seed, out TreeMesh bark, out TreeMesh leaves, detail);
                    Assert.AreEqual(tree.Triangles, bark.TriangleCount + leaves.TriangleCount);
                    report.Add($"{kind} {detail} 種子 {seed}：樹皮 {tree.BarkTriangles}、葉叢 {tree.LeafTriangles}（卡片 {tree.Cards}、{tree.Clumps} 簇）、枝 {tree.Branches}");
                    Assert.LessOrEqual(tree.Triangles, max, $"{kind} {detail}：一棵樹 {tree.Triangles} 個三角形，上限 {max}");
                }
            }
            Debug.Log(string.Join("\n", report));
        }

        // ---- 高度的限制 ----

        /// <summary>
        /// 假的可走範圍（樹的東邊 1.5 公尺以外，像一條園路）：那上面的枝、葉都在 2.5 公尺以上（往外 0.35 公尺的邊緣也算），
        /// 用 <see cref="TreePlanting.WalkableFloor"/> 給的限制長樹，再一個三角形一個三角形地檢查（頂點、邊的中點、重心）。
        /// </summary>
        [Test]
        public void BranchesAndLeaves_StayAboveTheHeadroom_OverTheWalkableArea([ValueSource(typeof(TreeSpecies), nameof(TreeSpecies.All))] TreeKind kind)
        {
            var path = new RectWalkableArea().AddArea(1.5f, 12f, -12f, 12f);
            System.Func<Vector3, float> floor = TreePlanting.WalkableFloor(path);
            TreeResult tree = Grow(kind, 4242, out TreeMesh bark, out TreeMesh leaves, TreeDetail.Near, floor);
            int checkedPoints = 0;
            foreach (TreeMesh mesh in new[] { bark, leaves })
            {
                IReadOnlyList<Vector3> v = mesh.Positions;
                IReadOnlyList<int> t = mesh.Triangles;
                for (int i = 0; i < t.Count; i += 3)
                {
                    Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                    foreach (Vector3 p in new[] { a, b, c, (a + b) / 2f, (b + c) / 2f, (c + a) / 2f, (a + b + c) / 3f })
                    {
                        if (!path.Contains(new Vector3(p.x, 0f, p.z))) continue;
                        checkedPoints++;
                        Assert.GreaterOrEqual(p.y, TreeSpec.HeadroomOverWalkable - 0.02f, $"{kind}：可走範圍上方 {p:F2} 有枝葉（{(mesh == bark ? "樹皮" : "葉叢")}）");
                    }
                }
            }
            Debug.Log($"{kind}：可走範圍上方檢查了 {checkedPoints} 個點；拿掉的卡片 {tree.CardsSkipped}");
            Assert.Greater(checkedPoints, 0, $"{kind}：樹冠有伸到假的園路上方（這個測試才有意義）");
        }

        // ---- 風 ----

        /// <summary>
        /// 風：分岔（或第一根側枝）往下 1.1 公尺以下的樹幹不動（大枝的根部最多在分岔下面 1 公尺）；每一個分枝的接點，母枝和子枝根部算出來的位移一樣（風吹的時候枝不會斷開）；
        /// 任何頂點、任何時間的位移都不超過 <see cref="TreeWind.MaxOffset"/>（網格的邊界夠大，不會被提早剔除）。
        /// </summary>
        [Test]
        public void Wind_LeavesTheTrunkStill_KeepsEveryJunctionTogether_AndStaysSmall([ValueSource(typeof(TreeSpecies), nameof(TreeSpecies.All))] TreeKind kind)
        {
            TreeResult tree = Grow(kind, 31337, out TreeMesh bark, out TreeMesh leaves);
            Vector2 dir = TreeMaterials.DefaultWindDirection;
            float[] times = { 0f, 3.7f, 12.25f, 61.9f };
            // 分岔以下的樹幹
            int still = 0;
            for (int i = 0; i < bark.VertexCount; i++)
            {
                Vector3 p = bark.Positions[i];
                // 大枝的根部最多在分岔下面 1 公尺（錯開長出來）：再往下的只有樹幹
                if (p.y > tree.ForkY - 1.1f || new Vector2(p.x, p.z).magnitude > 1.2f) continue;
                foreach (float t in times)
                    Assert.Less(TreeWind.Offset(p, bark.Wind[i], bark.TreeWindData[i], t, 1f, dir).magnitude, 1e-4f, $"{kind}：分岔以下的樹幹 {p:F2} 在動");
                still++;
            }
            Assert.Greater(still, 10, $"{kind}：檢查了分岔以下的樹幹");
            // 接點
            Assert.Greater(tree.Junctions.Count, 10, $"{kind}：有分枝");
            foreach ((Vector3 at, Vector4 parent, Vector4 child, float sway) in tree.Junctions)
            {
                var treeData = new Vector4(tree.TreePhase, sway, 0f, 0f);
                foreach (float t in times)
                {
                    Vector3 a = TreeWind.Offset(at, parent, treeData, t, 1f, dir);
                    Vector3 b = TreeWind.Offset(at, child, treeData, t, 1f, dir);
                    Assert.Less((a - b).magnitude, 1e-4f, $"{kind}：接點 {at:F2} 在 t = {t} 斷開了（母枝 {parent}、子枝 {child}）");
                }
            }
            // 上限
            float max = 0f;
            foreach (TreeMesh mesh in new[] { bark, leaves })
                for (int i = 0; i < mesh.VertexCount; i += 7)
                    foreach (float t in times)
                        max = Mathf.Max(max, TreeWind.Offset(mesh.Positions[i], mesh.Wind[i], mesh.TreeWindData[i], t, 1f, dir).magnitude);
            Debug.Log($"{kind}：風吹的位移最大 {max:F3} 公尺");
            Assert.LessOrEqual(max, TreeWind.MaxOffset(1f), $"{kind}：位移 {max:F3} 超過上限");
            Assert.Greater(max, 0.02f, $"{kind}：樹冠有在動");
        }

        // ---- 季節 ----

        [Test]
        public void Autumn_SakuraTurnsFirst_GinkgoAndMapleLater_EvergreensStayGreen()
        {
            float a = TreeSpec.AutumnProgress;
            float sakura = TreeSpecies.Sakura.TurnedFraction(a), keyaki = TreeSpecies.Keyaki.TurnedFraction(a);
            float ichou = TreeSpecies.Ichou.TurnedFraction(a), momiji = TreeSpecies.Momiji.TurnedFraction(a);
            Debug.Log($"秋天 {a}：櫻 {sakura:F2}、櫸 {keyaki:F2}、銀杏 {ichou:F2}、楓 {momiji:F2}、樟 {TreeSpecies.Kusunoki.TurnedFraction(a):F2}、松 {TreeSpecies.Kuromatsu.TurnedFraction(a):F2}；" +
                      $"葉子剩下：櫻 {TreeSpecies.Sakura.FoliageLeft(a):F2}、櫸 {TreeSpecies.Keyaki.FoliageLeft(a):F2}");
            Assert.Greater(sakura, keyaki, "櫻比櫸早轉色");
            Assert.Greater(keyaki, momiji, "楓比櫸晚（東京的紅葉日平年約 11 月 28 日）");
            Assert.Greater(ichou, 0.2f, "十一月中的銀杏已經開始黃");
            Assert.Less(TreeSpecies.Kusunoki.TurnedFraction(a), 0.1f, "樟常綠");
            Assert.Less(TreeSpecies.Kuromatsu.TurnedFraction(a), 0.1f, "松常綠");
            Assert.Less(TreeSpecies.Sakura.FoliageLeft(a), 1f, "櫻已經開始掉葉");
            Assert.AreEqual(1f, TreeSpecies.Kusunoki.FoliageLeft(a), 1e-4f, "樟不掉葉");
            foreach (TreeKind kind in TreeSpecies.All)
            {
                TreeSpecies s = TreeSpecies.For(kind);
                Assert.AreEqual(kind, s.Kind);
                Assert.IsNotEmpty(s.Greens, kind + " 的綠");
                Assert.IsNotEmpty(s.Autumn, kind + " 的秋天的顏色");
                Assert.That(s.Fork, Is.InRange(0.1f, 0.45f), kind + " 的分岔高度");
                Assert.That(s.CrownBase, Is.InRange(0.15f, 0.45f), kind + " 的樹冠下緣");
            }
        }

        // ---- 圖集 ----

        /// <summary>
        /// 葉叢的圖集：每一格有葉子（不透明的比例 15–85%）、四周的透明邊沒有東西（遠的 mipmap 不會混到隔壁格）、
        /// 第 3 層 mipmap（八分之一大）的覆蓋率和第 0 層差不到 25%（遠處的樹冠不會變透明）。
        /// </summary>
        [Test]
        public void LeafAtlas_EveryCellHasLeaves_TransparentBorders_AndCoverageHoldsAtDistance()
        {
            Texture2D atlas = TreeTextures.CreateLeafAtlas(7);
            try
            {
                Color[] level0 = atlas.GetPixels(0);
                Color[] level3 = atlas.GetPixels(3);
                int size3 = TreeTextures.AtlasSize >> 3;
                var report = new List<string>();
                for (int cell = 0; cell < TreeTextures.CellsPerSide * TreeTextures.CellsPerSide; cell++)
                {
                    float c0 = Coverage(level0, TreeTextures.AtlasSize, cell, 0.45f);
                    float c3 = Coverage(level3, size3, cell, 0.45f);
                    report.Add($"格 {cell}：{c0:P0} → 第 3 層 {c3:P0}");
                    Assert.That(c0, Is.InRange(0.15f, 0.85f), $"格 {cell} 的葉子太少或太多：{c0:P0}");
                    Assert.Less(Mathf.Abs(c3 - c0), 0.25f * Mathf.Max(c0, 0.1f) + 0.04f, $"格 {cell}：遠的時候的覆蓋率 {c3:P0}，近的 {c0:P0}");
                    // 四周的透明邊
                    int cx = (cell % TreeTextures.CellsPerSide) * TreeTextures.CellSize, cy = (cell / TreeTextures.CellsPerSide) * TreeTextures.CellSize;
                    for (int k = 0; k < TreeTextures.CellSize; k++)
                    {
                        foreach ((int x, int y) in new[] { (cx + k, cy), (cx + k, cy + TreeTextures.CellSize - 1), (cx, cy + k), (cx + TreeTextures.CellSize - 1, cy + k) })
                            Assert.AreEqual(0f, level0[y * TreeTextures.AtlasSize + x].a, 1e-3f, $"格 {cell} 的邊 ({x},{y}) 不透明");
                    }
                }
                Debug.Log(string.Join("\n", report));
            }
            finally
            {
                Object.DestroyImmediate(atlas);
            }
        }

        static float Coverage(Color[] pixels, int size, int cell, float cutoff)
        {
            int cellSize = size / TreeTextures.CellsPerSide;
            int x0 = (cell % TreeTextures.CellsPerSide) * cellSize, y0 = (cell / TreeTextures.CellsPerSide) * cellSize;
            int count = 0;
            for (int y = 0; y < cellSize; y++)
                for (int x = 0; x < cellSize; x++)
                    if (pixels[(y0 + y) * size + x0 + x].a >= cutoff) count++;
            return (float)count / (cellSize * cellSize);
        }

        // ---- 灌木、樹籬、落葉 ----

        /// <summary>
        /// 樹籬：葉叢的卡片蓋在方塊的外面（往外最多 0.35 公尺、比頂高最多 0.25 公尺），芯是不透明的方塊；
        /// 灌木：卡片在地面以上、在半徑的 1.6 倍以內；落葉：平貼在地上（高 2 公分以內）、不放在 allowed 是 false 的地方。
        /// </summary>
        [Test]
        public void HedgesShrubsAndLitter_StayInTheirPlace()
        {
            var core = new TreeMesh();
            var leaves = new TreeMesh();
            int cards = NatureShrubs.Hedge(core, leaves, -5f, 5f, 0f, 1f, 0f, 0.7f, 3, ShrubLook.Hedge, 0xF);
            Assert.Greater(cards, 60, "樹籬有葉叢");
            Assert.Greater(core.TriangleCount, 0, "樹籬有芯");
            foreach (Vector3 p in leaves.Positions)
            {
                // 兩端、轉角的卡片會包過去一點（往外 0.35 公尺以內）；頂上的卡片斜躺著，比頂高 0.25 公尺以內
                Assert.That(p.x, Is.InRange(-5.35f, 5.35f), $"樹籬的葉叢 {p:F2} 伸出去太多");
                Assert.That(p.z, Is.InRange(-0.35f, 1.05f), $"樹籬的葉叢 {p:F2} 伸出去太多");
                Assert.That(p.y, Is.InRange(0f, 1.25f), $"樹籬的葉叢 {p:F2} 太高或在地下");
            }
            var shrubCore = new TreeMesh();
            var shrubLeaves = new TreeMesh();
            int shrubCards = NatureShrubs.Shrub(shrubCore, shrubLeaves, new Vector3(2f, 0.04f, 3f), 0.45f, 0.7f, 9, ShrubLook.Azalea);
            Assert.Greater(shrubCards, 8, "灌木有葉叢");
            foreach (Vector3 p in shrubLeaves.Positions)
            {
                Assert.GreaterOrEqual(p.y, 0.04f, "灌木的葉叢在地面以上");
                Assert.Less(new Vector2(p.x - 2f, p.z - 3f).magnitude, 0.45f * 1.6f + 0.4f, $"灌木的葉叢 {p:F2} 離開灌木太遠");
            }
            var litter = new TreeMesh();
            int placed = NatureShrubs.Litter(litter, new Vector3(0f, 0f, 10f), 3f, 40, 5, ShrubLook.Litter, p => 0.04f, p => p.x < 1.5f);
            Assert.Greater(placed, 10, "落葉放得下");
            foreach (Vector3 p in litter.Positions)
            {
                Assert.That(p.y, Is.InRange(0.04f, 0.06f), "落葉貼在地上");
                Assert.Less(p.x, 1.5f + 0.01f, "落葉不放在 allowed 是 false 的地方");
            }
        }

        // ---- 高度限制用的可走範圍（快速版） ----

        /// <summary>
        /// 種樹時問「這裡是不是可走範圍（往外加邊距）」用的快速版 <see cref="WalkableLookup"/>，和 <see cref="RectWalkableArea.Contains"/> 的答案逐點相同
        /// （公園、住家的街道、遊樂園的可走範圍；樹冠用的 0.35 公尺、灌木用的 0.02 公尺兩種邊距；每種五萬個點，一半在可走長方形的邊附近，也有範圍外面的）。
        /// </summary>
        [Test]
        public void WalkableLookup_AnswersExactlyLikeTheWalkableArea([Values("park", "home_street", "amusement_park")] string where, [Values(0.35f, 0.02f)] float tolerance)
        {
            RectWalkableArea area = where == "park" ? ParkSpec.CreateWalkable() : where == "home_street" ? HomeStreetSpec.CreateWalkable() : AmusementParkSpec.CreateWalkable();
            var lookup = new WalkableLookup(area, tolerance);
            float x0 = area.Areas.Min(a => a.xMin) - 3f, x1 = area.Areas.Max(a => a.xMax) + 3f;
            float z0 = area.Areas.Min(a => a.yMin) - 3f, z1 = area.Areas.Max(a => a.yMax) + 3f;
            var random = new System.Random(5);
            int inside = 0;
            for (int i = 0; i < 50000; i++)
            {
                float x = Mathf.Lerp(x0, x1, (float)random.NextDouble()), z = Mathf.Lerp(z0, z1, (float)random.NextDouble());
                if (i % 2 == 1)
                {
                    // 一半的點取在某一塊可走長方形的邊附近（±0.6 公尺）：邊界最容易出錯
                    Rect a = area.Areas[random.Next(area.Areas.Count)];
                    float u = (float)random.NextDouble(), off = ((float)random.NextDouble() * 2f - 1f) * 0.6f;
                    switch (random.Next(4))
                    {
                        case 0: x = a.xMin + off; z = Mathf.Lerp(a.yMin, a.yMax, u); break;
                        case 1: x = a.xMax + off; z = Mathf.Lerp(a.yMin, a.yMax, u); break;
                        case 2: z = a.yMin + off; x = Mathf.Lerp(a.xMin, a.xMax, u); break;
                        default: z = a.yMax + off; x = Mathf.Lerp(a.xMin, a.xMax, u); break;
                    }
                }
                bool expected = area.Contains(new Vector3(x, 0f, z), tolerance);
                Assert.AreEqual(expected, lookup.Contains(x, z), $"{where}（邊距 {tolerance}）的 ({x:F3}, {z:F3})");
                if (expected) inside++;
            }
            Assert.Greater(inside, 5000, "取的點有足夠多在可走範圍裡");
        }

        // ---- 公園的樹的位置 ----

        /// <summary>交辦：樹的位置照現在的（開工前的 ParkPlanting.Trees 和池邊的松）。樹種、高度、樹冠可以換。</summary>
        [Test]
        public void ParkTrees_KeepTheirPositions()
        {
            Vector3[] before =
            {
                new Vector3(-9.0f, 0f, 3.6f), new Vector3(-14.8f, 0f, 9.0f), new Vector3(-8.2f, 0f, 12.4f), new Vector3(8.8f, 0f, 3.4f),
                new Vector3(14.6f, 0f, 9.5f), new Vector3(6.6f, 0f, 12.2f), new Vector3(-15.8f, 0f, 21.0f), new Vector3(-15.6f, 0f, 30.0f),
                new Vector3(15.6f, 0f, 22.5f), new Vector3(15.8f, 0f, 31.0f), new Vector3(-9.5f, 0f, 35.2f), new Vector3(-1.2f, 0f, 35.4f),
                new Vector3(9.0f, 0f, 35.2f),
            };
            CollectionAssert.AreEqual(before, ParkPlanting.Trees.Select(t => t.at).ToArray(), "公園的樹的位置和開工前一樣");
            Assert.AreEqual(new Vector3(8.9f, 0f, 26.4f), ParkPlanting.Pine, "池邊的松的位置和開工前一樣");
            var kinds = ParkPlanting.Trees.Select(t => t.kind).Distinct().ToList();
            Assert.GreaterOrEqual(kinds.Count, 4, "公園裡至少四種樹（不是每一棵都一樣）");
        }
    }
}
