using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using S = Homebound.Runtime.Locations.StationPlatformSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 樓梯井裡的電扶梯（上行、下行各一台，見 <see cref="StationPlatformSpec.Escalators"/>；兩台用同一份程式，只有位置和方向不同），
    /// 做成日本車站常見的樣子（不寫字、沒有廠商或業者的標誌）：
    /// <list type="bullet">
    /// <item>會動的部分（<see cref="StationEscalator"/> 每幀移動）：一階一階的踏板（踏面有溝、前緣和兩側塗黃線，豎板有直溝），
    /// 黑色的扶手帶（C 形斷面、兩端繞成半圓，貼圖跟著踏板同速捲動）。</item>
    /// <item>不動的部分（合併進 "Stairs" 那一組）：上下兩端不鏽鋼的乘降板和黃色的梳齒板、兩側的裙板和防夾毛刷、
    /// 內側蓋板、玻璃欄板（兩端是半圓）、扶手帶的入口護蓋、下端靠樓梯那一側的紅色緊急停止按鈕，
    /// 以及樓梯口前地上的進入可否標示（上行：藍底白箭頭；下行：紅底白橫條。只有圖形）。</item>
    /// </list>
    /// 所有零件都沿同一條 <see cref="EscalatorPath"/>（踏板前緣走的路線）擺。沒有碰撞體：樓梯井整個不在可走範圍裡，玩家不搭。
    /// 這裡建的網格、扶手材質登記在電扶梯物件的 <see cref="PlatformOwnedAssets"/>，地點刪掉時一起釋放。
    /// </summary>
    public static class PlatformEscalator
    {
        static readonly int[] Sides = { -1, 1 };
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");

        /// <summary>進入可否標示：直徑 0.6 公尺，貼在樓梯口外 0.45 公尺的地上（推估；國交省的旅客設施指引要上行、下行專用的電扶梯在上下兩端標示能不能進入，見 <see cref="PlatformTextures.EscalatorEntryMarks"/>）。</summary>
        public const float EntryMarkSize = 0.6f;
        public const float EntryMarkFromFoot = 0.45f;

        // 欄板的斷面：相對踏板前緣線（路線）的高度
        const float SkirtBottom = -0.25f;
        const float SkirtTop = 0.12f;
        const float SkirtThickness = 0.05f;
        const float DeckHeight = 0.13f;
        const float DeckThickness = 0.03f;
        const float BrushHeight = 0.07f;
        const float GlassBottom = 0.15f;
        const float GlassTop = 0.95f;
        const float GlassThickness = 0.012f;
        /// <summary>玻璃（和扶手帶）的中心在踏板邊緣外 8 公分。</summary>
        const float GlassInset = 0.08f;
        /// <summary>扶手兩端半圓的圓心高度（前緣線上 0.56 公尺）：半圓頂端是扶手的高度，底端落在內側蓋板上。</summary>
        const float NewelCenterHeight = S.EscalatorHandrailHeight - S.EscalatorNewelRadius;
        const float GlassEndRadius = (GlassTop - GlassBottom) / 2f;

        /// <summary>扶手帶的斷面：寬 8 公分、高 3.8 公分的圓角長方形（superellipse），繞一圈 16 段。</summary>
        const float HandrailHalfWidth = 0.04f;
        const float HandrailHalfHeight = 0.019f;
        const int HandrailProfileSegments = 16;

        /// <summary>建一台電扶梯（lane：位置和方向）。回傳會動的那個元件。</summary>
        public static StationEscalator Build(PlatformBatch batch, Transform root, PlatformMaterials m, S.EscalatorLane lane)
        {
            EscalatorPath path = S.CreateEscalatorPath();
            BuildLandings(batch, m, path, lane);
            BuildBalustrades(batch, m, path, lane);
            return BuildMovingParts(root, m, path, lane);
        }

        // ---- 乘降板、梳齒板、進入可否標示 ----

        static void BuildLandings(PlatformBatch batch, PlatformMaterials m, EscalatorPath path, S.EscalatorLane lane)
        {
            float cx = lane.CenterX;
            float width = S.EscalatorStepWidth;
            float t = S.EscalatorPlateThickness;
            float comb = S.EscalatorCombLength;
            var plateUv = new Vector2(2f, 2f);
            PlatformMesh plate = batch.Get("Stairs", m.EscalatorFloorPlate);
            PlatformMesh combs = batch.Get("Stairs", m.EscalatorComb);

            // 下端：樓梯口到梳齒板的根部；梳齒板斜下到齒尖（踏板從這裡出來）
            float z0 = S.StairFootZ;
            float lowRoot = S.EscalatorLowerCombZ - comb;
            plate.AddBox(new Vector3(cx, path.LowY + t / 2f, (z0 + lowRoot) / 2f), new Vector3(width, t, lowRoot - z0), plateUv, PlatformMesh.Faces.NoBottom & ~PlatformMesh.Faces.Back);
            // 乘降板的前緣一直到地面（踏面比地面高一點，不封起來會從縫裡看到藏在底下的踏板）
            plate.AddBox(new Vector3(cx, (path.LowY + t) / 2f, z0 + 0.01f), new Vector3(width, path.LowY + t, 0.02f), plateUv,
                PlatformMesh.Faces.Back | PlatformMesh.Faces.Left | PlatformMesh.Faces.Right);
            AddComb(combs, new Vector3(cx, path.LowY + t, lowRoot), new Vector3(cx, path.LowY + 0.004f, S.EscalatorLowerCombZ), width);

            // 上端：梳齒板的齒尖朝下坡（踏板鑽進去），根部之後是乘降板，一直到後牆
            float zEnd = S.ShaftEndZ - 0.15f;
            float highRoot = S.EscalatorUpperCombZ + comb;
            plate.AddBox(new Vector3(cx, path.HighY + t / 2f, (highRoot + zEnd) / 2f), new Vector3(width, t, zEnd - highRoot), plateUv, PlatformMesh.Faces.NoBottom);
            AddComb(combs, new Vector3(cx, path.HighY + t, highRoot), new Vector3(cx, path.HighY + 0.004f, S.EscalatorUpperCombZ), width);

            // 樓梯口前地上的進入可否標示（貼圖的上方朝電扶梯）：上行的可以進入、下行的不能進入
            int cell = lane.Direction == StationEscalator.Travel.Up ? 0 : 1;
            batch.Get("Stairs", m.EscalatorEntry).AddQuad(new Vector3(cx, 0.003f, S.StairFootZ - EntryMarkFromFoot), Vector3.up, Vector3.forward,
                new Vector2(EntryMarkSize, EntryMarkSize), new Rect(cell * 0.5f, 0f, 0.5f, 1f));
        }

        /// <summary>梳齒板：從根部（和乘降板同高）斜下到齒尖（貼著踏面）；貼圖的 v 從根部 0 到齒尖 1。</summary>
        static void AddComb(PlatformMesh mesh, Vector3 root, Vector3 tip, float width)
        {
            Vector3 along = tip - root;
            Vector3 normal = Vector3.Cross(along, Vector3.right).normalized;
            if (normal.y < 0f) normal = -normal;
            mesh.AddQuad((root + tip) / 2f, normal, along, new Vector2(width, along.magnitude), new Rect(0f, 0f, 1f, 1f));
        }

        // ---- 欄板：裙板、毛刷、內側蓋板、玻璃、入口護蓋、緊急停止按鈕 ----

        static void BuildBalustrades(PlatformBatch batch, PlatformMaterials m, EscalatorPath path, S.EscalatorLane lane)
        {
            float cx = lane.CenterX;
            float half = S.EscalatorStepWidth / 2f;
            float z0 = S.StairFootZ + 0.01f;
            float zEnd = S.ShaftEndZ - 0.15f;
            List<float> whole = path.SampleZ(z0, zEnd);
            List<float> band = path.SampleZ(S.EscalatorLowerCombZ - 0.05f, S.EscalatorUpperCombZ + 0.05f);
            List<float> glassRun = path.SampleZ(S.EscalatorLowerNewelZ, S.EscalatorUpperNewelZ);
            PlatformMesh stainless = batch.Get("Stairs", m.Stainless);
            PlatformMesh glass = batch.Get("Stairs", m.Glass);
            PlatformMesh rubber = batch.Get("Stairs", m.Rubber);

            foreach (int s in Sides)
            {
                float skirtX = cx + s * (half + SkirtThickness / 2f);
                float glassX = cx + s * (half + GlassInset);
                float wallX = lane.WallFaceX(s);
                float deckWidth = Mathf.Abs(wallX - skirtX);
                float deckX = (wallX + skirtX) / 2f;

                // 裙板（貼著踏板兩側的不鏽鋼板）和上面的內側蓋板：從樓梯口到後牆
                for (int i = 0; i < whole.Count - 1; i++)
                {
                    float za = whole[i], zb = whole[i + 1];
                    float ya = path.HeightAt(za), yb = path.HeightAt(zb);
                    stainless.AddPrism(new Vector3(skirtX, 0f, 0f), Vector3.forward, Vector3.up, Band(za, ya, zb, yb, SkirtBottom, SkirtTop), SkirtThickness);
                    stainless.AddBeam(new Vector3(deckX, ya + DeckHeight, za), new Vector3(deckX, yb + DeckHeight, zb), deckWidth, DeckThickness, Vector3.up);
                }

                // 防夾毛刷（日本的電扶梯裙板上常見的黑色毛刷）：在前緣線上 7 公分，從裙板往踏板伸出 2 公分
                float brushX = cx + s * (half - 0.01f);
                for (int i = 0; i < band.Count - 1; i++)
                {
                    float za = band[i], zb = band[i + 1];
                    rubber.AddBeam(new Vector3(brushX, path.HeightAt(za) + BrushHeight, za), new Vector3(brushX, path.HeightAt(zb) + BrushHeight, zb), 0.02f, 0.016f, Vector3.up);
                }

                // 玻璃欄板：兩個扶手半圓的圓心之間是長條，兩端是半圓（和扶手一起繞過去）
                for (int i = 0; i < glassRun.Count - 1; i++)
                {
                    float za = glassRun[i], zb = glassRun[i + 1];
                    glass.AddPrism(new Vector3(glassX, 0f, 0f), Vector3.forward, Vector3.up,
                        Band(za, path.HeightAt(za), zb, path.HeightAt(zb), GlassBottom, GlassTop), GlassThickness);
                }
                float glassMiddle = (GlassBottom + GlassTop) / 2f;
                glass.AddPrism(new Vector3(glassX, 0f, 0f), Vector3.forward, Vector3.up,
                    HalfDisc(S.EscalatorLowerNewelZ, path.HeightAt(S.EscalatorLowerNewelZ) + glassMiddle, GlassEndRadius, -1), GlassThickness);
                glass.AddPrism(new Vector3(glassX, 0f, 0f), Vector3.forward, Vector3.up,
                    HalfDisc(S.EscalatorUpperNewelZ, path.HeightAt(S.EscalatorUpperNewelZ) + glassMiddle, GlassEndRadius, 1), GlassThickness);
                float lowC = path.HeightAt(S.EscalatorLowerNewelZ) + NewelCenterHeight;
                float highC = path.HeightAt(S.EscalatorUpperNewelZ) + NewelCenterHeight;

                // 扶手帶的入口護蓋：扶手繞到半圓底端之後鑽進這裡（下端往 +Z、上端往 -Z）
                float lowBottom = lowC - S.EscalatorNewelRadius;
                float highBottom = highC - S.EscalatorNewelRadius;
                rubber.AddBox(new Vector3(glassX, lowBottom + 0.03f, S.EscalatorLowerNewelZ + 0.05f), new Vector3(0.11f, 0.08f, 0.14f));
                rubber.AddBox(new Vector3(glassX, highBottom + 0.03f, S.EscalatorUpperNewelZ - 0.05f), new Vector3(0.11f, 0.08f, 0.14f));

                // 下端：內側蓋板底下的正面封板（不然看得到蓋板底下的空隙），靠樓梯那一側的封板上有紅色的緊急停止按鈕
                float coverTop = path.LowY + DeckHeight - DeckThickness / 2f;
                float skirtOuter = cx + s * (half + SkirtThickness);
                stainless.AddBox(new Vector3((wallX + skirtOuter) / 2f, coverTop / 2f, S.StairFootZ + 0.02f), new Vector3(Mathf.Abs(wallX - skirtOuter), coverTop, 0.02f));
                if (s == -lane.OuterSide)
                {
                    var button = new Vector3((wallX + skirtOuter) / 2f, coverTop * 0.55f, S.StairFootZ + 0.01f);
                    batch.Get("Stairs", m.SteelDark).AddBox(button + new Vector3(0f, 0f, -0.002f), new Vector3(0.07f, 0.06f, 0.006f));
                    batch.Get("Stairs", m.EscalatorStop).AddCylinder(button + new Vector3(0f, 0f, -0.004f), button + new Vector3(0f, 0f, -0.018f), 0.02f, 16);
                }
            }
        }

        /// <summary>沿路線的一條帶子（z 從 za 到 zb）：下緣在路線上 bottom、上緣在路線上 top（凸四邊形，給 AddPrism）。</summary>
        static List<Vector2> Band(float za, float ya, float zb, float yb, float bottom, float top)
        {
            return new List<Vector2> { new Vector2(za, ya + bottom), new Vector2(zb, yb + bottom), new Vector2(zb, yb + top), new Vector2(za, ya + top) };
        }

        /// <summary>(z, y) 平面上的半圓（凸多邊形）：圓心 (zc, yc)，outward = -1 時往 -Z 鼓出來，+1 時往 +Z。</summary>
        static List<Vector2> HalfDisc(float zc, float yc, float radius, int outward)
        {
            const int segments = 16;
            var points = new List<Vector2>();
            for (int i = 0; i <= segments; i++)
            {
                float a = Mathf.PI * i / segments; // 0 = 頂端、π/2 = 外側、π = 底端
                points.Add(new Vector2(zc + outward * radius * Mathf.Sin(a), yc + radius * Mathf.Cos(a)));
            }
            return points;
        }

        // ---- 會動的部分 ----

        static StationEscalator BuildMovingParts(Transform root, PlatformMaterials m, EscalatorPath path, S.EscalatorLane lane)
        {
            var go = new GameObject(lane.Name);
            go.transform.SetParent(root, false);
            var owned = new List<Object>();

            Mesh stepMesh = StepMesh();
            owned.Add(stepMesh);
            int count = S.EscalatorStepCount(path);
            var steps = new Transform[count];
            var renderers = new Renderer[count];
            Transform stepGroup = PlatformParts.Group(go.transform, "Steps");
            for (int i = 0; i < count; i++)
            {
                var step = new GameObject("Step" + i.ToString("00"));
                step.transform.SetParent(stepGroup, false);
                step.AddComponent<MeshFilter>().sharedMesh = stepMesh;
                MeshRenderer r = step.AddComponent<MeshRenderer>();
                r.sharedMaterial = m.EscalatorStep;
                SetUpRenderer(r);
                steps[i] = step.transform;
                renderers[i] = r;
            }

            // 扶手帶：這台電扶梯自己的材質（要捲動貼圖；快取裡的範本不動）
            var handrail = new Material(m.HandrailBelt) { name = "HandrailBelt (" + lane.Name + ")" };
            handrail.SetTextureScale(BaseMapId, new Vector2(1f / S.EscalatorHandrailTextureLength, 1f));
            owned.Add(handrail);
            foreach (int s in Sides)
            {
                float x = lane.CenterX + s * (S.EscalatorStepWidth / 2f + GlassInset);
                Mesh belt = HandrailMesh(path, x, s < 0 ? "HandrailBelt_L" : "HandrailBelt_R");
                owned.Add(belt);
                var beltGo = new GameObject(belt.name);
                beltGo.transform.SetParent(go.transform, false);
                beltGo.AddComponent<MeshFilter>().sharedMesh = belt;
                MeshRenderer r = beltGo.AddComponent<MeshRenderer>();
                r.sharedMaterial = handrail;
                SetUpRenderer(r);
            }

            go.AddComponent<PlatformOwnedAssets>().Add(owned);
            var escalator = go.AddComponent<StationEscalator>();
            escalator.Direction = lane.Direction;
            escalator.Configure(path, lane.CenterX, S.EscalatorStepPitch, S.EscalatorHiddenFrom(path), steps, renderers, handrail, S.EscalatorHandrailTextureLength);
            return escalator;
        }

        /// <summary>和合併網格一樣：不投影、不收影、不用光照探針（<see cref="PlatformBatch.Flush"/>）。</summary>
        static void SetUpRenderer(MeshRenderer r)
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
        }

        /// <summary>
        /// 一階踏板（本地座標：原點在前緣的中間，踏面往 +Z 深 <see cref="S.EscalatorStepDepth"/>，豎板從前緣往下 <see cref="S.EscalatorRiserHeight"/>）。
        /// 只有兩個面：踏面（朝上）和豎板（朝 -Z，也就是朝下坡）；兩側被裙板擋住、底下看不到，不畫。
        /// UV 用踏板貼圖的上下兩半（<see cref="PlatformTextures.EscalatorStep"/>）。
        /// </summary>
        static Mesh StepMesh()
        {
            float w = S.EscalatorStepWidth / 2f - S.EscalatorStepSideGap;
            float d = S.EscalatorStepDepth;
            float h = S.EscalatorRiserHeight;
            var mesh = new Mesh { name = "EscalatorStep" };
            mesh.SetVertices(new List<Vector3>
            {
                new Vector3(-w, 0f, 0f), new Vector3(w, 0f, 0f), new Vector3(w, 0f, d), new Vector3(-w, 0f, d),
                new Vector3(-w, -h, 0f), new Vector3(w, -h, 0f), new Vector3(w, 0f, 0f), new Vector3(-w, 0f, 0f),
            });
            mesh.SetNormals(new List<Vector3>
            {
                Vector3.up, Vector3.up, Vector3.up, Vector3.up,
                Vector3.back, Vector3.back, Vector3.back, Vector3.back,
            });
            mesh.SetUVs(0, new List<Vector2>
            {
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f),
            });
            // Unity 的正面：cross(b - a, c - a) 指向法線那一側
            mesh.SetTriangles(new List<int> { 0, 2, 1, 0, 3, 2, 4, 6, 5, 4, 7, 6 }, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// 一條扶手帶（在 x 那個平面上）：下端半圓（從入口繞過最前面到頂上）→ 沿踏板前緣線上方 → 上端半圓（繞回入口）。
        /// 斷面是圓角長方形；UV 的 u 是沿帶子的距離（公尺，從下端的入口往上端增加），v 繞斷面一圈（0.5 是頂面），
        /// 所以整條帶子（含兩端的半圓）用同一個貼圖位移就會以同樣的速度移動。
        /// </summary>
        static Mesh HandrailMesh(EscalatorPath path, float x, string name)
        {
            float r = S.EscalatorNewelRadius;
            float lowZ = S.EscalatorLowerNewelZ;
            float highZ = S.EscalatorUpperNewelZ;
            float lowC = path.HeightAt(lowZ) + NewelCenterHeight;
            float highC = path.HeightAt(highZ) + NewelCenterHeight;
            const int arcSegments = 24;

            var centers = new List<Vector3>();
            for (int i = 0; i < arcSegments; i++)
            {
                float a = Mathf.PI * i / arcSegments; // 0 = 底端（入口）、π/2 = 最前面（-Z）、π = 頂端
                centers.Add(new Vector3(x, lowC - r * Mathf.Cos(a), lowZ - r * Mathf.Sin(a)));
            }
            foreach (float z in path.SampleZ(lowZ, highZ, 3f))
                centers.Add(new Vector3(x, path.HeightAt(z) + S.EscalatorHandrailHeight, z));
            for (int i = 1; i <= arcSegments; i++)
            {
                float a = Mathf.PI * i / arcSegments; // 0 = 頂端、π/2 = 最後面（+Z）、π = 底端（入口）
                centers.Add(new Vector3(x, highC + r * Mathf.Cos(a), highZ + r * Mathf.Sin(a)));
            }

            // 斷面：superellipse |x/a|^3 + |n/b|^3 = 1，從底面中間開始繞（v = 0.5 在頂面中間）
            const int m = HandrailProfileSegments;
            const float exponent = 3f;
            var profile = new Vector2[m + 1];
            var profileNormal = new Vector2[m + 1];
            for (int j = 0; j <= m; j++)
            {
                float phi = -Mathf.PI / 2f + 2f * Mathf.PI * j / m;
                float c = Mathf.Cos(phi), s = Mathf.Sin(phi);
                float px = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 2f / exponent);
                float pn = Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 2f / exponent);
                profile[j] = new Vector2(px * HandrailHalfWidth, pn * HandrailHalfHeight);
                var g = new Vector2(Mathf.Sign(px) * Mathf.Pow(Mathf.Abs(px), exponent - 1f) / HandrailHalfWidth,
                    Mathf.Sign(pn) * Mathf.Pow(Mathf.Abs(pn), exponent - 1f) / HandrailHalfHeight);
                profileNormal[j] = g.sqrMagnitude > 1e-12f ? g.normalized : new Vector2(c, s);
            }

            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            float distance = 0f;
            for (int i = 0; i < centers.Count; i++)
            {
                if (i > 0) distance += Vector3.Distance(centers[i - 1], centers[i]);
                Vector3 tangent = (centers[Mathf.Min(i + 1, centers.Count - 1)] - centers[Mathf.Max(i - 1, 0)]).normalized;
                // 斷面的「上」：直線段朝上，兩端的半圓朝外（離開圓心）
                Vector3 up = Vector3.Cross(tangent, Vector3.right).normalized;
                for (int j = 0; j <= m; j++)
                {
                    vertices.Add(centers[i] + Vector3.right * profile[j].x + up * profile[j].y);
                    normals.Add((Vector3.right * profileNormal[j].x + up * profileNormal[j].y).normalized);
                    uvs.Add(new Vector2(distance, (float)j / m));
                }
            }

            var triangles = new List<int>();
            for (int i = 0; i < centers.Count - 1; i++)
            {
                for (int j = 0; j < m; j++)
                {
                    int a = i * (m + 1) + j;
                    int b = a + m + 1;
                    AddTriangleFacing(triangles, vertices, normals, a, b, a + 1);
                    AddTriangleFacing(triangles, vertices, normals, b, b + 1, a + 1);
                }
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>加一個三角形，順序調成從法線那一側看是正面（和 PlatformMesh 一樣的規則）。</summary>
        static void AddTriangleFacing(List<int> triangles, List<Vector3> vertices, List<Vector3> normals, int a, int b, int c)
        {
            Vector3 cross = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
            Vector3 normal = normals[a] + normals[b] + normals[c];
            triangles.Add(a);
            if (Vector3.Dot(cross, normal) >= 0f)
            {
                triangles.Add(b);
                triangles.Add(c);
            }
            else
            {
                triangles.Add(c);
                triangles.Add(b);
            }
        }
    }
}
