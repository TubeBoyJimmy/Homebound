using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using S = Homebound.Runtime.Locations.BeachSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 海邊的遠景（推估；都很簡單的網格，受霧影響，看起來在很遠的地方）：
    /// <list type="bullet">
    /// <item>天空的球（<see cref="BeachMaterials.Sky"/>，半徑 <see cref="BeachSpec.SkyRadius"/>）。</item>
    /// <item>東邊的漁港：伸進海裡的防波堤（外側是消波塊）、先端一座紅色的燈塔（進港時在右側 [L1]）、堤上兩個釣魚的人的剪影；
    /// 港邊低矮的房子和後面的山。</item>
    /// <item>西邊遠方的岬角（太陽的左邊，逆光的剪影），和陸地那一側遠的山。</item>
    /// <item>海平線上兩艘很遠的船的剪影（一艘在太陽的左邊、一艘在右邊）。</item>
    /// </list>
    /// 太陽沉下去的那一段海平線前面什麼都沒有（測試會檢查）。
    /// </summary>
    public static class BeachScenery
    {
        public const string SkyName = "天空";
        public const string LighthouseName = "燈塔";

        public static void Build(BeachContext c)
        {
            BuildSky(c);
            BuildHarbor(c);
            BuildHeadland(c);
            BuildFarHills(c);
            BuildShips(c);
        }

        // ---- 天空 ----

        static void BuildSky(BeachContext c)
        {
            const int longitude = 48, latitude = 24;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            float r = S.SkyRadius;
            for (int j = 0; j <= latitude; j++)
            {
                // 從天頂到地平線以下 20 度（再往下被海擋住）
                float phi = Mathf.Lerp(0f, 110f, j / (float)latitude) * Mathf.Deg2Rad;
                for (int i = 0; i <= longitude; i++)
                {
                    float theta = i / (float)longitude * Mathf.PI * 2f;
                    vertices.Add(new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(theta)) * r);
                }
            }
            int row = longitude + 1;
            for (int j = 0; j < latitude; j++)
            {
                for (int i = 0; i < longitude; i++)
                {
                    int a = j * row + i, b = a + row;
                    triangles.Add(a); triangles.Add(a + 1); triangles.Add(b);
                    triangles.Add(a + 1); triangles.Add(b + 1); triangles.Add(b);
                }
            }
            var mesh = new Mesh { name = SkyName };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            MeshRenderer renderer = c.AddRenderer(c.Root, SkyName, mesh, c.M.Sky, false);
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        // ---- 東邊的漁港 ----

        static void BuildHarbor(BeachContext c)
        {
            BeachMaterials m = c.M;
            Vector3 root = S.BreakwaterRoot, tip = S.BreakwaterTip;
            float topY = S.SeaLevel + 3.4f;
            Vector3 dir = (tip - root).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            float length = Vector3.Distance(root, tip);
            var frame = Matrix4x4.TRS(new Vector3(root.x, 0f, root.z), Quaternion.LookRotation(dir), Vector3.one);
            // 堤身（寬 6 公尺）和外側（海那一側）的胸牆
            HomeStreetMeshBuilder wall = c.Mesh(m.Breakwater, (root + tip) / 2f);
            wall.AddBox(frame, new Vector3(0f, (S.SeaLevel - 2f + topY) / 2f, length / 2f), new Vector3(6f, topY - S.SeaLevel + 2f, length));
            wall.AddBox(frame, new Vector3(-2.6f, topY + 0.6f, length / 2f), new Vector3(0.8f, 1.2f, length - 4f));
            // 外側的消波塊：一長條凹凸不平的堆
            HomeStreetMeshBuilder blocks = c.Mesh(m.Tetrapod, (root + tip) / 2f);
            var r = new System.Random(c.Seed + 77);
            for (float s = 6f; s < length; s += 7f)
            {
                Vector3 p = root + dir * s - side * 6.2f;
                blocks.AddBlob(new Vector3(p.x, S.SeaLevel + 0.6f, p.z), new Vector3(4.2f, 2.6f, 4.6f), 0.45f, r.Next(), 7, 4);
            }
            // 燈塔：紅色的圓筒（直徑 2.4、高 12）、白色的燈室和頂
            Vector3 lh = tip - dir * 3f;
            lh.y = topY;
            HomeStreetMeshBuilder red = c.Mesh(m.LighthouseRed, lh);
            red.AddCylinder(lh, lh + Vector3.up * S.LighthouseHeight * 0.78f, 1.3f, 1.05f, 14, false, true);
            HomeStreetMeshBuilder white = c.Mesh(m.LighthouseWhite, lh);
            float gallery = S.LighthouseHeight * 0.78f;
            white.AddCylinder(lh + Vector3.up * gallery, lh + Vector3.up * (gallery + 0.25f), 1.45f, 1.45f, 14, true, true);
            white.AddCylinder(lh + Vector3.up * (gallery + 0.25f), lh + Vector3.up * (S.LighthouseHeight - 0.6f), 0.75f, 0.75f, 12, false, false);
            red.AddCylinder(lh + Vector3.up * (S.LighthouseHeight - 0.6f), lh + Vector3.up * S.LighthouseHeight, 0.95f, 0.15f, 12, true, true);
            // 堤上釣魚的兩個人（剪影）：身體、頭、斜斜伸出去的竿子
            HomeStreetMeshBuilder people = c.Mesh(m.Silhouette, lh);
            foreach (float at in new[] { length - 22f, length - 36f })
            {
                Vector3 p = root + dir * at - side * 1.4f;
                p.y = topY;
                people.AddBox(new Vector3(p.x, p.y + 0.62f, p.z), new Vector3(0.45f, 1.25f, 0.35f));
                people.AddSphere(new Vector3(p.x, p.y + 1.45f, p.z), Vector3.one * 0.13f, 6, 4);
                Vector3 hand = new Vector3(p.x, p.y + 1.1f, p.z) - side * 0.2f;
                people.AddCylinder(hand, hand - side * 3.2f + Vector3.up * 2.4f + dir * 0.6f, 0.03f, 0.015f, 4, false, false);
            }
            // 港邊的房子（低矮的兩、三層樓），後面的山
            HomeStreetMeshBuilder walls = c.Mesh(m.TownWall, new Vector3(420f, 0f, -60f));
            HomeStreetMeshBuilder roofs = c.Mesh(m.TownRoof, new Vector3(420f, 0f, -60f));
            for (int i = 0; i < 22; i++)
            {
                float x = 300f + i * 11f + BeachShapes.Range(r, -3f, 3f);
                float z = BeachShapes.Range(r, -70f, 6f) - Mathf.Max(0f, x - 420f) * 0.4f;
                float w = BeachShapes.Range(r, 7f, 12f), d = BeachShapes.Range(r, 7f, 11f), h = BeachShapes.Range(r, 5.5f, 10f);
                float ground = 0.3f;
                walls.AddBox(new Vector3(x, ground + h / 2f, z), new Vector3(w, h, d), bottom: false);
                roofs.AddGable(Matrix4x4.TRS(new Vector3(x, ground + h, z), Quaternion.identity, Vector3.one), Vector3.zero, w + 0.6f, 2.2f, d + 0.6f);
            }
            Ridge(c, m.HillNear, new[] { new Vector3(330f, 0f, -170f), new Vector3(520f, 0f, -150f), new Vector3(760f, 0f, -60f), new Vector3(980f, 0f, 120f) },
                new[] { 26f, 40f, 46f, 34f }, 120f, 16);
        }

        // ---- 西邊的岬角、遠的山 ----

        /// <summary>
        /// 西邊遠方的岬角：從海岸往海伸出去的一道山稜（從方位 50 度到 78 度，距離 1000–1300 公尺，高 45–95 公尺），
        /// 在太陽的左邊（太陽在 12 度，岬角最靠太陽的一端在 50 度），逆光的藍紫色剪影。
        /// </summary>
        static void BuildHeadland(BeachContext c)
        {
            Ridge(c, c.M.Headland, new[]
                {
                    Polar(88f, 1330f), Polar(78f, 1290f), Polar(68f, 1240f), Polar(60f, 1200f), Polar(54f, 1180f), Polar(50f, 1170f),
                },
                new[] { 40f, 58f, 50f, 32f, 12f, -4f }, 140f, 16);
        }

        /// <summary>陸地那一側遠的山（步道往後看、往兩邊看的時候，樹林後面一條低低的山稜線）。</summary>
        static void BuildFarHills(BeachContext c)
        {
            Ridge(c, c.M.HillFar, new[] { new Vector3(-1150f, 0f, -620f), new Vector3(-650f, 0f, -980f), new Vector3(-100f, 0f, -1150f), new Vector3(450f, 0f, -1080f), new Vector3(950f, 0f, -780f) },
                new[] { 35f, 55f, 42f, 60f, 40f }, 180f, 20);
        }

        /// <summary>從原點看，方位 azimuth 度（從 +Z 往 −X 為正）、距離 distance 的點（地面）。</summary>
        static Vector3 Polar(float azimuth, float distance)
        {
            float a = azimuth * Mathf.Deg2Rad;
            return new Vector3(-Mathf.Sin(a) * distance, 0f, Mathf.Cos(a) * distance);
        }

        /// <summary>
        /// 一道山稜：沿著 spine 的幾個點（高度 heights），橫斷面是兩邊往下的拋物線（半寬 halfWidth，埋到海面下），sides 段。
        /// 稜線加一點起伏，看起來不是一條光滑的管子。
        /// </summary>
        static void Ridge(BeachContext c, Material material, Vector3[] spine, float[] heights, float halfWidth, int segmentsPerSpan)
        {
            HomeStreetMeshBuilder mesh = c.Mesh(material, spine[spine.Length / 2]);
            const int across = 8;
            var r = new System.Random(Mathf.RoundToInt(spine[0].x + spine[0].z));
            var rows = new List<Vector3[]>();
            for (int s = 0; s < spine.Length - 1; s++)
            {
                for (int k = 0; k < segmentsPerSpan; k++)
                {
                    float t = k / (float)segmentsPerSpan;
                    Vector3 p = Vector3.Lerp(spine[s], spine[s + 1], t);
                    float h = Mathf.Lerp(heights[s], heights[s + 1], Mathf.SmoothStep(0f, 1f, t)) * (1f + BeachShapes.Range(r, -0.08f, 0.08f));
                    Vector3 tangent = (spine[s + 1] - spine[s]).normalized;
                    Vector3 side = Vector3.Cross(Vector3.up, tangent);
                    var cross = new Vector3[across + 1];
                    for (int a = 0; a <= across; a++)
                    {
                        float u = a / (float)across * 2f - 1f;
                        float y = h * (1f - u * u) + S.SeaLevel - 6f * u * u;
                        cross[a] = p + side * (u * halfWidth) + Vector3.up * y;
                    }
                    rows.Add(cross);
                }
            }
            for (int i = 0; i < rows.Count - 1; i++)
                for (int a = 0; a < across; a++)
                    BeachShapes.Quad(mesh, rows[i][a], rows[i][a + 1], rows[i + 1][a + 1], rows[i + 1][a], Vector3.up);
        }

        // ---- 船 ----

        /// <summary>海平線上兩艘很遠的船（剪影；用比較小的船放在 1300 公尺，看起來像海平線上遠的貨船）。</summary>
        static void BuildShips(BeachContext c)
        {
            HomeStreetMeshBuilder hull = c.Mesh(c.M.Silhouette, Polar(22f, 1300f));
            foreach ((float azimuth, float length) in new[] { (24f, 14f), (-31f, 10f) })
            {
                Vector3 p = Polar(azimuth, 1300f);
                p.y = S.SeaLevel;
                var f = Matrix4x4.TRS(p, Quaternion.Euler(0f, 90f - azimuth * 0.3f, 0f), Vector3.one);
                hull.AddBox(f, new Vector3(0f, 0.9f, 0f), new Vector3(2.2f, 1.8f, length));
                hull.AddBox(f, new Vector3(0f, 2.6f, -length * 0.32f), new Vector3(1.8f, 1.8f, length * 0.2f));
                hull.AddBox(f, new Vector3(0f, 2.0f, length * 0.15f), new Vector3(1.6f, 0.6f, length * 0.35f));
            }
        }
    }
}
