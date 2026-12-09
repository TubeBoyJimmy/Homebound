using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using S = Homebound.Runtime.Locations.BeachSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 海邊的小東西：撿貝殼的貝殼（每個一個物件，<see cref="BeachSpec.ShellsGroupName"/> 群組底下）、西端沙地上的流木、
    /// 護岸前沙灘上收起來的救生員高台（夏天用的：椅子空著、梯子用鏈子拴著）。
    /// </summary>
    public static class BeachProps
    {
        public const string DriftwoodName = "流木";
        public const string LifeguardName = "救生員高台";

        public static Transform Build(BeachContext c)
        {
            Transform shells = BuildShells(c);
            BuildDriftwood(c);
            BuildLifeguardStand(c);
            return shells;
        }

        // ---- 貝殼 ----

        /// <summary>
        /// 九個貝殼（<see cref="BeachSpec.Shells"/>）：每個是自己的物件（名稱照規格、有 <see cref="BeachShell"/>），共用一個材質（貼圖集）；
        /// 同一種的形狀共用一個網格（殼長 1 公尺的形狀，用物件的縮放變成實際的大小）。沒有碰撞體（還不能撿）。殼頂朝上、照著沙的斜度擺。
        /// </summary>
        static Transform BuildShells(BeachContext c)
        {
            Transform group = BeachContext.Group(c.Objects, S.ShellsGroupName);
            var meshes = new Dictionary<S.ShellKind, Mesh>();
            foreach (S.Shell spec in S.Shells)
            {
                if (!meshes.TryGetValue(spec.Kind, out Mesh mesh))
                {
                    mesh = ShellMesh(spec.Kind);
                    c.Generated.Add(mesh);
                    meshes.Add(spec.Kind, mesh);
                }
                var go = new GameObject(spec.Name);
                go.transform.SetParent(group, false);
                float ground = S.GroundHeight(spec.Position.x, spec.Position.z);
                Vector3 normal = GroundNormal(spec.Position.x, spec.Position.z);
                Quaternion tilt = Quaternion.FromToRotation(Vector3.up, normal);
                go.transform.SetPositionAndRotation(new Vector3(spec.Position.x, ground + 0.001f, spec.Position.z), tilt * Quaternion.Euler(0f, spec.Yaw, 0f));
                go.transform.localScale = Vector3.one * spec.Size;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = c.M.Shells;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                go.AddComponent<BeachShell>().Configure(spec.Kind, spec.DisplayName, spec.Size);
            }
            BuildFragments(c);
            return group;
        }

        /// <summary>
        /// 貝殼的碎片（1–1.5 公分的白、粉、米色的小片，合併網格，撿不起來）：撿貝殼的那一塊沙上多一點、整片沙地零星幾片。
        /// 站著往下看的時候，那一塊沙看得出「這裡有貝殼」。避開兩個人站的位置。
        /// </summary>
        static void BuildFragments(BeachContext c)
        {
            HomeStreetMeshBuilder mesh = c.Mesh(c.M.Shells, S.ShellsCenter);
            var r = new System.Random(c.Seed + 91);
            for (int i = 0; i < 70; i++)
            {
                Vector3 p;
                if (i < 30)
                {
                    float a = (float)r.NextDouble() * Mathf.PI * 2f, d = Mathf.Sqrt((float)r.NextDouble()) * 1.1f;
                    p = S.ShellsCenter + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d * 0.7f);
                }
                else
                {
                    p = new Vector3(BeachShapes.Range(r, S.PlateauWestX + 0.5f, S.PromenadeWestX - 0.8f), 0f, BeachShapes.Range(r, 3.5f, S.ScarpZ - 0.1f));
                }
                if (Vector3.Distance(p, S.ShellsPlayer) < 0.3f || Vector3.Distance(p, S.ShellsHeroine) < 0.3f) continue;
                p.y = S.GroundHeight(p.x, p.z) + 0.002f;
                float size = BeachShapes.Range(r, 0.008f, 0.016f);
                float yaw = (float)r.NextDouble() * Mathf.PI;
                var u = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw)) * size;
                var v = new Vector3(-u.z, 0f, u.x) * BeachShapes.Range(r, 0.5f, 0.9f);
                BeachShapes.Quad(mesh, p - u - v, p + u * 0.6f - v, p + u + v * 0.7f, p - u * 0.4f + v, Vector3.up);
            }
        }

        static Vector3 GroundNormal(float x, float z)
        {
            const float e = 0.05f;
            float dx = (S.GroundHeight(x + e, z) - S.GroundHeight(x - e, z)) / (2f * e);
            float dz = (S.GroundHeight(x, z + e) - S.GroundHeight(x, z - e)) / (2f * e);
            return new Vector3(-dx, 1f, -dz).normalized;
        }

        /// <summary>
        /// 一種貝殼的形狀（殼長 1，原點在沙面上，+Z 是殼長的方向）：
        /// 櫻花貝、文蛤是凸的半片（橢圓、殼頂在一端），扇貝是有放射肋的扇形，玉螺是扁圓的螺，錐螺是細長的螺（側躺）。
        /// UV 對到貼圖集裡那一種的格子（u 從殼頂往邊緣、v 繞一圈）。
        /// </summary>
        public static Mesh ShellMesh(S.ShellKind kind)
        {
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            Rect cell = BeachTextures.ShellCell((int)kind);
            Vector2 Uv(float u, float v) => new Vector2(cell.xMin + u * cell.width, cell.yMin + v * cell.height);
            const int rings = 6, around = 16;
            switch (kind)
            {
                case S.ShellKind.Sakura:
                case S.ShellKind.Clam:
                case S.ShellKind.Scallop:
                {
                    bool scallop = kind == S.ShellKind.Scallop;
                    float width = kind == S.ShellKind.Sakura ? 0.62f : scallop ? 0.95f : 0.80f;
                    float dome = kind == S.ShellKind.Sakura ? 0.10f : scallop ? 0.12f : 0.22f;
                    // 殼頂在 z = +0.45（一端），邊緣是橢圓（扇貝是扇形）
                    var umbo = new Vector3(0f, dome, 0.42f);
                    vertices.Add(umbo);
                    uvs.Add(Uv(0f, 0.5f));
                    for (int ring = 1; ring <= rings; ring++)
                    {
                        float u = ring / (float)rings;
                        for (int k = 0; k <= around; k++)
                        {
                            float v = k / (float)around;
                            float angle = v * Mathf.PI * 2f;
                            // 邊緣是橢圓；扇貝靠殼頂的那一段收成直的（殼頂兩邊的「耳」），整體圓圓的
                            var rim = new Vector3(Mathf.Sin(angle) * width * 0.5f, 0f, -Mathf.Cos(angle) * 0.5f - 0.02f);
                            if (scallop && rim.z > 0.30f) rim = new Vector3(rim.x * 1.15f, 0f, 0.36f);
                            Vector3 p = Vector3.Lerp(new Vector3(umbo.x, 0f, umbo.z), rim, u);
                            float h = dome * (1f - u * u);
                            if (scallop) h += 0.012f * u * Mathf.Cos(v * Mathf.PI * 2f * 18f);
                            p.y = h;
                            vertices.Add(p);
                            uvs.Add(Uv(u, v));
                        }
                    }
                    for (int k = 0; k < around; k++)
                    {
                        triangles.Add(0); triangles.Add(1 + k); triangles.Add(1 + k + 1);
                    }
                    for (int ring = 1; ring < rings; ring++)
                    {
                        int a0 = 1 + (ring - 1) * (around + 1), b0 = 1 + ring * (around + 1);
                        for (int k = 0; k < around; k++)
                        {
                            triangles.Add(a0 + k); triangles.Add(b0 + k); triangles.Add(b0 + k + 1);
                            triangles.Add(a0 + k); triangles.Add(b0 + k + 1); triangles.Add(a0 + k + 1);
                        }
                    }
                    // 邊緣往下一點（殼有厚度，不是一張紙）
                    int last = 1 + (rings - 1) * (around + 1);
                    int skirt = vertices.Count;
                    for (int k = 0; k <= around; k++)
                    {
                        Vector3 p = vertices[last + k];
                        vertices.Add(new Vector3(p.x, -0.02f, p.z));
                        uvs.Add(Uv(1f, k / (float)around));
                    }
                    for (int k = 0; k < around; k++)
                    {
                        triangles.Add(last + k); triangles.Add(skirt + k); triangles.Add(skirt + k + 1);
                        triangles.Add(last + k); triangles.Add(skirt + k + 1); triangles.Add(last + k + 1);
                    }
                    break;
                }
                case S.ShellKind.MoonSnail:
                {
                    // 扁圓的螺：半徑 0.5、高 0.42，頂上偏一邊的小螺塔
                    for (int ring = 0; ring <= rings + 2; ring++)
                    {
                        float t = ring / (float)(rings + 2);
                        float phi = t * Mathf.PI * 0.55f;
                        for (int k = 0; k <= around; k++)
                        {
                            float v = k / (float)around;
                            float a = v * Mathf.PI * 2f;
                            float spiral = 1f + 0.06f * Mathf.Sin(a + t * 9f);
                            float r = Mathf.Sin(phi + 0.0001f) * 0.5f * spiral;
                            var p = new Vector3(Mathf.Cos(a) * r, Mathf.Cos(phi) * 0.42f - 0.02f, Mathf.Sin(a) * r);
                            p.x += (1f - t) * 0.06f;
                            vertices.Add(p);
                            uvs.Add(Uv(t, v));
                        }
                    }
                    for (int ring = 0; ring < rings + 2; ring++)
                    {
                        int a0 = ring * (around + 1), b0 = (ring + 1) * (around + 1);
                        for (int k = 0; k < around; k++)
                        {
                            triangles.Add(a0 + k); triangles.Add(a0 + k + 1); triangles.Add(b0 + k + 1);
                            triangles.Add(a0 + k); triangles.Add(b0 + k + 1); triangles.Add(b0 + k);
                        }
                    }
                    break;
                }
                default: // 錐螺：細長的錐（長 1、底的半徑 0.16），側躺在沙上
                {
                    const int steps = 12;
                    for (int i = 0; i <= steps; i++)
                    {
                        float t = i / (float)steps;
                        float r = 0.16f * (1f - t) + 0.005f;
                        for (int k = 0; k <= around; k++)
                        {
                            float v = k / (float)around;
                            float a = v * Mathf.PI * 2f;
                            float ridge = 1f + 0.10f * Mathf.Sin(a + t * 9f * Mathf.PI * 2f / 2f) * Mathf.Sin(t * 9f * Mathf.PI);
                            var p = new Vector3(Mathf.Cos(a) * r * ridge, r + Mathf.Sin(a) * r * ridge, -0.5f + t);
                            vertices.Add(p);
                            uvs.Add(Uv(t, v));
                        }
                    }
                    for (int i = 0; i < steps; i++)
                    {
                        int a0 = i * (around + 1), b0 = (i + 1) * (around + 1);
                        for (int k = 0; k < around; k++)
                        {
                            triangles.Add(a0 + k); triangles.Add(b0 + k); triangles.Add(b0 + k + 1);
                            triangles.Add(a0 + k); triangles.Add(b0 + k + 1); triangles.Add(a0 + k + 1);
                        }
                    }
                    break;
                }
            }
            var mesh = new Mesh { name = "BeachShell_" + kind };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            FixOutward(mesh);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>三角形的方向不管原本怎麼排，都翻成從外面（離形狀中心遠的那一側、或上面）看是正面。</summary>
        static void FixOutward(Mesh mesh)
        {
            Vector3[] v = mesh.vertices;
            int[] t = mesh.triangles;
            Vector3 center = mesh.bounds.center;
            center.y = Mathf.Min(center.y, 0f);
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a);
                Vector3 outward = (a + b + c) / 3f - center;
                if (Vector3.Dot(n, outward) < 0f)
                {
                    int tmp = t[i + 1];
                    t[i + 1] = t[i + 2];
                    t[i + 2] = tmp;
                }
            }
            mesh.triangles = t;
            mesh.RecalculateNormals();
        }

        // ---- 流木 ----

        /// <summary>西端沙地上的一根流木（長 1.7 公尺、直徑 22 公分，被曬成灰白，一端有斷掉的枝）。佔地見 <see cref="BeachSpec.DriftwoodCenter"/>。</summary>
        static void BuildDriftwood(BeachContext c)
        {
            Vector3 center = S.DriftwoodCenter;
            float yaw = 28f * Mathf.Deg2Rad;
            var dir = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
            Vector3 a = center - dir * 0.85f, b = center + dir * 0.85f;
            a.y = S.GroundHeight(a.x, a.z) + 0.08f;
            b.y = S.GroundHeight(b.x, b.z) + 0.10f;
            HomeStreetMeshBuilder wood = c.Mesh(c.M.Driftwood, center);
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            // 彎彎的、粗細不一的一根（四段），根那一端粗、有兩條斷掉的根；另一端有一根斷掉的枝
            var points = new[] { a, Vector3.Lerp(a, b, 0.3f) + side * 0.05f + Vector3.up * 0.01f, Vector3.Lerp(a, b, 0.62f) - side * 0.03f + Vector3.up * 0.015f, b };
            float[] radii = { 0.13f, 0.11f, 0.10f, 0.075f };
            for (int i = 0; i < points.Length - 1; i++)
            {
                Vector3 axis = (points[i + 1] - points[i]).normalized;
                wood.AddCylinder(points[i] - axis * 0.02f, points[i + 1] + axis * 0.02f, radii[i], radii[i + 1], 9, i == 0, i == points.Length - 2);
            }
            foreach (float s in new[] { -1f, 1f })
                wood.AddCylinder(a + side * s * 0.05f, a - dir * 0.22f + side * s * 0.18f + Vector3.down * 0.02f, 0.045f, 0.015f, 5, false, true);
            Vector3 stub = Vector3.Lerp(a, b, 0.78f);
            wood.AddCylinder(stub, stub + (Vector3.up * 0.6f + side * 0.8f).normalized * 0.35f, 0.04f, 0.018f, 6, false, true);
            c.Solid(DriftwoodName, new Vector3(center.x, S.GroundHeight(center.x, center.z) + 0.16f, center.z), new Vector3(0.3f, 0.32f, 1.75f),
                Quaternion.Euler(0f, 28f, 0f));
        }

        // ---- 救生員高台 ----

        /// <summary>
        /// 收起來的救生員高台（推估：木造、平台高 <see cref="BeachSpec.LifeguardPlatformHeight"/>，四支往外張開的腳、斜撐、靠陸地那一側的梯子）：
        /// 平台上的椅子空著（夏天的遮陽、旗子都收走了），梯子用一條鏈子拴著。在護岸前的沙灘上（走不到，從步道看得到）。
        /// </summary>
        static void BuildLifeguardStand(BeachContext c)
        {
            Vector3 at = S.LifeguardStand;
            at.y = S.GroundHeight(at.x, at.z);
            float top = at.y + S.LifeguardPlatformHeight;
            HomeStreetMeshBuilder wood = c.Mesh(c.M.PaintedWood, at);
            var feet = new[] { new Vector3(-0.62f, 0f, -0.62f), new Vector3(0.62f, 0f, -0.62f), new Vector3(0.62f, 0f, 0.62f), new Vector3(-0.62f, 0f, 0.62f) };
            var heads = new Vector3[4];
            for (int i = 0; i < 4; i++)
            {
                heads[i] = new Vector3(feet[i].x * 0.62f, 0f, feet[i].z * 0.62f) + at + Vector3.up * (S.LifeguardPlatformHeight - 0.05f);
                Vector3 foot = at + feet[i] + Vector3.down * 0.2f;
                wood.AddCylinder(foot, heads[i], 0.055f, 0.05f, 6, false, true);
            }
            // 斜撐、平台
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = Vector3.Lerp(at + feet[i], heads[i], 0.35f), b = Vector3.Lerp(at + feet[(i + 1) % 4], heads[(i + 1) % 4], 0.35f);
                wood.AddCylinder(a, b, 0.03f, 0.03f, 5, false, false);
            }
            wood.AddBoxMinMax(at.x - 0.5f, at.x + 0.5f, top - 0.06f, top, at.z - 0.5f, at.z + 0.5f);
            // 梯子（靠陸地那一側）
            Vector3 ladderFoot = at + new Vector3(0f, 0f, -1.25f);
            foreach (float side in new[] { -0.2f, 0.2f })
                wood.AddCylinder(ladderFoot + new Vector3(side, -0.1f, 0f), at + new Vector3(side, S.LifeguardPlatformHeight - 0.05f, -0.48f), 0.03f, 0.03f, 5, false, true);
            for (int k = 1; k <= 5; k++)
            {
                float t = k / 6f;
                Vector3 p = Vector3.Lerp(ladderFoot + Vector3.down * 0.1f, at + new Vector3(0f, S.LifeguardPlatformHeight - 0.05f, -0.48f), t);
                wood.AddCylinder(p + Vector3.left * 0.2f, p + Vector3.right * 0.2f, 0.018f, 0.018f, 5, false, false);
            }
            // 平台上空著的木頭椅子（面向海）：座板、往後斜的靠背（三片木條）、兩邊的扶手。夏天用的遮陽、旗子都收走了。
            float seatY = top + 0.42f;
            wood.AddBoxMinMax(at.x - 0.28f, at.x + 0.28f, seatY - 0.04f, seatY, at.z - 0.18f, at.z + 0.22f);
            foreach (float side in new[] { -0.27f, 0.27f })
            {
                wood.AddCylinder(new Vector3(at.x + side, top, at.z + 0.18f), new Vector3(at.x + side, seatY + 0.22f, at.z + 0.18f), 0.022f, 0.022f, 5, false, true);
                wood.AddCylinder(new Vector3(at.x + side, top, at.z - 0.16f), new Vector3(at.x + side, seatY + 0.55f, at.z - 0.28f), 0.022f, 0.022f, 5, false, true);
                wood.AddBoxMinMax(at.x + side - 0.03f, at.x + side + 0.03f, seatY + 0.20f, seatY + 0.24f, at.z - 0.22f, at.z + 0.24f);
            }
            for (int k = 0; k < 3; k++)
            {
                float y = seatY + 0.16f + k * 0.13f;
                float z = at.z - 0.19f - (y - seatY) * 0.2f;
                wood.AddBoxMinMax(at.x - 0.29f, at.x + 0.29f, y, y + 0.08f, z - 0.015f, z + 0.015f);
            }
            // 鏈子：梯子的兩支腳之間垂下來
            HomeStreetMeshBuilder chain = c.Mesh(c.M.Chain, at);
            chain.AddWire(ladderFoot + new Vector3(-0.2f, 0.7f, 0.05f), ladderFoot + new Vector3(0.2f, 0.75f, 0.05f), 0.12f, 0.008f, 8, 4);
        }
    }
}
