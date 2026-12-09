using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using S = Homebound.Runtime.Locations.DepartmentStoreSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 南牆電扶梯口的電扶梯（上行，只做上來的那一段的外觀，不能搭）：S1000 形的寬度和 30 度的傾斜 [E1]，從下一層（y = −4.6）上來，
    /// 到這一層的乘降板（梳齒板在牆面往井裡 0.55 公尺）。踏板一階一階往上走（<see cref="StationEscalator"/>，每秒 0.5 公尺，和月台的電扶梯同一套），
    /// 扶手是黑色的、兩端繞成半圓，兩側是玻璃欄板；電扶梯旁邊是樓板的開口（井），井的盡頭是下一層的天花板和亮著的地板。
    /// 沒有碰撞體：整個井都不在可走範圍裡（start 在牆面往樓層 1.0 公尺，「離開」的按壓目標剛好在乘降板上）。
    /// 會動的只有踏板（每階是自己的物件，移動物件本身，有移動向量）；其他零件合併進網格。
    /// </summary>
    public static class DepartmentStoreEscalator
    {
        public const string GroupName = "Escalator";
        public const string StepsGroupName = "Steps";

        const float HalfShaft = S.EscalatorOpeningHalfWidth;
        /// <summary>玻璃欄板（和扶手）在 x = ±扶手中心間 / 2。</summary>
        const float GlassX = S.EscalatorHandrailSpan / 2f;
        const float SkirtX = S.EscalatorSkirtSpan / 2f;
        const float OuterX = S.EscalatorWidth / 2f;
        /// <summary>扶手兩端半圓的圓心比踏板前緣線高 0.56（半圓的頂端是扶手的高度、底端落在內側蓋板上，同月台）。</summary>
        const float NewelCenterHeight = S.EscalatorHandrailHeight - S.EscalatorNewelRadius;

        public static StationEscalator Build(Transform root, ApartmentParts parts, DepartmentStoreMaterials m, ApartmentOwnedAssets owned)
        {
            EscalatorPath path = S.CreateEscalatorPath();
            BuildShaft(parts, m, path);
            BuildLandings(parts, m, path);
            BuildBalustrades(parts, m, path);
            return BuildSteps(root, m, owned, path);
        }

        // ---- 井：兩側的牆、樓層高度的地板、井邊的玻璃欄杆、下一層的地板和天花板 ----

        static void BuildShaft(ApartmentParts parts, DepartmentStoreMaterials m, EscalatorPath path)
        {
            float end = S.EscalatorShaftEndZ;
            float low = -S.FloorToFloor;
            float wellEnd = S.EscalatorWellEndZ;
            // 兩側的牆：這一層的地板以上到井的盡頭為止；地板以下一直到下一層的盡頭
            foreach (float s in new[] { -1f, 1f })
            {
                parts.Box(m.ShaftWall, new Vector3(s * (HalfShaft + 0.05f), S.CeilingHeight / 2f, wellEnd / 2f), new Vector3(0.1f, S.CeilingHeight, -wellEnd));
                parts.Box(m.ShaftWall, new Vector3(s * (HalfShaft + 0.05f), low / 2f, end / 2f), new Vector3(0.1f, -low, -end));
            }
            // 井的上方：這一層的天花板延伸到井的盡頭；盡頭是一面牆（從樓板的下緣到天花板）
            parts.Box(m.Ceiling, new Vector3(0f, S.CeilingHeight + 0.05f, wellEnd / 2f), new Vector3(2f * HalfShaft, 0.1f, -wellEnd));
            parts.Box(m.ShaftWall, new Vector3(0f, (S.CeilingHeight - S.SlabDepth) / 2f, wellEnd - 0.05f), new Vector3(2f * HalfShaft + 0.2f, S.CeilingHeight + S.SlabDepth, 0.1f));
            // 這一層的地板（電扶梯兩側和乘降板周圍），到井邊為止
            parts.Box(m.AisleFloor, new Vector3(0f, -0.05f, S.EscalatorLandingEndZ / 2f), new Vector3(2f * HalfShaft, 0.1f, -S.EscalatorLandingEndZ));
            // 井邊（電扶梯兩側的空隙）的玻璃欄杆：高 1.1，不鏽鋼的扶手
            foreach (float s in new[] { -1f, 1f })
            {
                float x0 = s * OuterX, x1 = s * HalfShaft;
                float cx = (x0 + x1) / 2f, w = Mathf.Abs(x1 - x0);
                parts.Box(m.EscGlass, new Vector3(cx, 0.55f, S.EscalatorLandingEndZ), new Vector3(w, 1.0f, 0.012f));
                parts.Box(m.Stainless, new Vector3(cx, 1.08f, S.EscalatorLandingEndZ), new Vector3(w, 0.04f, 0.05f));
                parts.Box(m.Stainless, new Vector3(cx, 0.03f, S.EscalatorLandingEndZ), new Vector3(w, 0.06f, 0.05f));
            }
            // 井的盡頭再過去是下一層的天花板（樓板厚 0.6 加天花板裡的空間，下一層的天花板高 3.0），有發光的燈
            float lowerCeiling = low + 3.0f;
            parts.Box(m.Ceiling, new Vector3(0f, lowerCeiling + 0.05f, (end + wellEnd) / 2f), new Vector3(2f * HalfShaft, 0.1f, wellEnd - end));
            parts.Box(m.ShaftWall, new Vector3(0f, (lowerCeiling + -S.SlabDepth) / 2f, wellEnd - 0.05f), new Vector3(2f * HalfShaft, -S.SlabDepth - lowerCeiling, 0.1f));
            for (float z = end + 0.8f; z < wellEnd - 0.4f; z += 1.6f)
                parts.Box(m.LowerGlow, new Vector3(0f, lowerCeiling - 0.006f, z), new Vector3(1.2f, 0.01f, 0.3f));
            // 下一層：地板、盡頭的牆（亮亮的，看起來還有一層賣場）
            parts.Box(m.LowerFloor, new Vector3(0f, low - 0.05f, (end + S.EscalatorLandingEndZ) / 2f), new Vector3(2f * HalfShaft, 0.1f, S.EscalatorLandingEndZ - end));
            parts.Box(m.ShaftWall, new Vector3(0f, (low + lowerCeiling) / 2f, end - 0.05f), new Vector3(2f * HalfShaft, lowerCeiling - low, 0.1f));
            parts.Box(m.LowerGlow, new Vector3(0f, low + 1.6f, end + 0.002f), new Vector3(1.8f, 0.6f, 0.004f));
        }

        // ---- 乘降板、梳齒板、桁架的外蓋 ----

        static void BuildLandings(ApartmentParts parts, DepartmentStoreMaterials m, EscalatorPath path)
        {
            const float t = 0.012f;
            float w = S.EscalatorStepWidth;
            // 上端：梳齒板（黃色，斜下到踏面）、根部之後的乘降板（不鏽鋼，和樓層的地板齊平）
            float upperRoot = S.EscalatorUpperCombZ + 0.09f;
            parts.Box(m.EscPlate, new Vector3(0f, path.HighY + t / 2f - 0.004f, (upperRoot + 0f) / 2f), new Vector3(w + 0.02f, t, -upperRoot));
            Comb(parts, m, new Vector3(0f, path.HighY + t - 0.004f, upperRoot), new Vector3(0f, path.HighY + 0.003f, S.EscalatorUpperCombZ), w);
            // 下端
            float lowerRoot = S.EscalatorLowerCombZ - 0.09f;
            float lowerEnd = S.EscalatorShaftEndZ + 0.2f;
            parts.Box(m.EscPlate, new Vector3(0f, path.LowY + t / 2f - 0.004f, (lowerRoot + lowerEnd) / 2f), new Vector3(w + 0.02f, t, lowerRoot - lowerEnd));
            Comb(parts, m, new Vector3(0f, path.LowY + t - 0.004f, lowerRoot), new Vector3(0f, path.LowY + 0.003f, S.EscalatorLowerCombZ), w);

            // 兩側的裙板（踏板旁邊的牆，從踏板前緣線下 0.15 到上 0.12）、內側蓋板（斜的不鏽鋼）、桁架的外蓋（電扶梯外側的面板，下緣到前緣線下 0.9）
            List<float> zs = path.SampleZ(S.EscalatorLowerCombZ - 0.3f, S.EscalatorUpperCombZ + 0.3f, 3f);
            foreach (float s in new[] { -1f, 1f })
            {
                for (int i = 0; i + 1 < zs.Count; i++)
                {
                    float za = zs[i], zb = zs[i + 1];
                    float ya = path.HeightAt(za), yb = path.HeightAt(zb);
                    Band(parts, m.EscSkirt, s * (SkirtX + 0.01f), za, zb, ya - 0.15f, yb - 0.15f, ya + 0.12f, yb + 0.12f, 0.02f);
                    Band(parts, m.EscPlate, s * ((SkirtX + GlassX) / 2f + 0.01f), za, zb, ya + 0.12f, yb + 0.12f, ya + 0.135f, yb + 0.135f, GlassX - SkirtX);
                    Band(parts, m.EscPlate, s * OuterX, za, zb, ya - 0.9f, yb - 0.9f, ya + 0.10f, yb + 0.10f, 0.02f);
                    Band(parts, m.EscPlate, s * ((GlassX + OuterX) / 2f), za, zb, ya + 0.10f, yb + 0.10f, ya + 0.115f, yb + 0.115f, OuterX - GlassX);
                }
            }
        }

        /// <summary>梳齒板：從根部（和乘降板同高）斜下到齒尖（貼著踏面）。</summary>
        static void Comb(ApartmentParts parts, DepartmentStoreMaterials m, Vector3 root, Vector3 tip, float width)
        {
            Vector3 d = tip - root;
            Quaternion rot = Quaternion.LookRotation(d.normalized, Vector3.up);
            parts.Box(m.EscYellow, (root + tip) / 2f, new Vector3(width, 0.006f, d.magnitude), rot);
        }

        /// <summary>沿著路線的一條板子（在 x 的平面上，厚 thickness）：z 從 za 到 zb，下緣在 ya0／yb0、上緣在 ya1／yb1（四個角的平均做成一個斜的方塊）。</summary>
        static void Band(ApartmentParts parts, Material material, float x, float za, float zb, float ya0, float yb0, float ya1, float yb1, float thickness)
        {
            Vector3 bottomA = new Vector3(x, ya0, za), bottomB = new Vector3(x, yb0, zb);
            Vector3 along = bottomB - bottomA;
            float length = along.magnitude;
            if (length < 1e-4f) return;
            float height = ((ya1 - ya0) + (yb1 - yb0)) / 2f;
            Quaternion rot = Quaternion.LookRotation(along / length, Vector3.up);
            // 方塊的本地 y 不是垂直的（跟著斜面轉了）：用垂直方向的高度除以 cos 補回來
            float cos = Mathf.Max(0.3f, Vector3.Dot(rot * Vector3.up, Vector3.up));
            Vector3 center = (bottomA + bottomB) / 2f + Vector3.up * (height / 2f);
            parts.Box(material, center, new Vector3(thickness, height * cos, length), rot);
        }

        // ---- 玻璃欄板和扶手 ----

        static void BuildBalustrades(ApartmentParts parts, DepartmentStoreMaterials m, EscalatorPath path)
        {
            float lowZ = S.EscalatorLowerNewelZ, highZ = S.EscalatorUpperNewelZ;
            List<float> zs = path.SampleZ(lowZ, highZ, 3f);
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * GlassX;
                // 玻璃：內側蓋板上面到扶手下面
                for (int i = 0; i + 1 < zs.Count; i++)
                {
                    float za = zs[i], zb = zs[i + 1];
                    float ya = path.HeightAt(za), yb = path.HeightAt(zb);
                    Band(parts, m.EscGlass, x, za, zb, ya + 0.135f, yb + 0.135f, ya + S.EscalatorHandrailHeight - 0.05f, yb + S.EscalatorHandrailHeight - 0.05f, 0.012f);
                }
                // 兩端半圓底下的玻璃（簡化成一塊長方形）
                float hy = path.HighY;
                parts.Box(m.EscGlass, new Vector3(x, hy + 0.135f + (NewelCenterHeight - 0.135f) / 2f + 0.12f, highZ + S.EscalatorNewelRadius * 0.45f),
                    new Vector3(0.012f, NewelCenterHeight - 0.02f, S.EscalatorNewelRadius * 0.9f));
                float ly = path.LowY;
                parts.Box(m.EscGlass, new Vector3(x, ly + 0.135f + (NewelCenterHeight - 0.135f) / 2f + 0.12f, lowZ - S.EscalatorNewelRadius * 0.45f),
                    new Vector3(0.012f, NewelCenterHeight - 0.02f, S.EscalatorNewelRadius * 0.9f));

                // 扶手：下端半圓 → 沿著前緣線上方 0.98 → 上端半圓（黑色的橡膠，斷面當成直徑 7 公分的圓）
                var points = new List<Vector3>();
                const int arc = 14;
                float r = S.EscalatorNewelRadius;
                float lowC = path.HeightAt(lowZ) + NewelCenterHeight, highC = path.HeightAt(highZ) + NewelCenterHeight;
                for (int i = 0; i < arc; i++)
                {
                    float a = Mathf.PI * i / arc;
                    points.Add(new Vector3(x, lowC - r * Mathf.Cos(a), lowZ - r * Mathf.Sin(a)));
                }
                foreach (float z in zs) points.Add(new Vector3(x, path.HeightAt(z) + S.EscalatorHandrailHeight, z));
                for (int i = 1; i <= arc; i++)
                {
                    float a = Mathf.PI * i / arc;
                    points.Add(new Vector3(x, highC + r * Mathf.Cos(a), highZ + r * Mathf.Sin(a)));
                }
                for (int i = 0; i + 1 < points.Count; i++)
                    parts.Rod(m.EscHandrail, points[i], points[i + 1], 0.035f, 10, caps: false);
            }
        }

        // ---- 會動的踏板 ----

        static StationEscalator BuildSteps(Transform root, DepartmentStoreMaterials m, ApartmentOwnedAssets owned, EscalatorPath path)
        {
            var go = new GameObject(StepsGroupName);
            go.transform.SetParent(root, false);
            Mesh stepMesh = owned.Add(StepMesh());
            float hideFrom = path.DistanceAt(S.EscalatorUpperCombZ);
            int count = Mathf.CeilToInt(hideFrom / S.EscalatorStepPitch - 1e-4f);
            var steps = new Transform[count];
            var renderers = new Renderer[count];
            for (int i = 0; i < count; i++)
            {
                var step = new GameObject("EscalatorStep" + i.ToString("00"));
                step.transform.SetParent(go.transform, false);
                step.AddComponent<MeshFilter>().sharedMesh = stepMesh;
                MeshRenderer r = step.AddComponent<MeshRenderer>();
                r.sharedMaterials = new[] { m.EscStep, m.EscYellow };
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.lightProbeUsage = LightProbeUsage.Off;
                steps[i] = step.transform;
                renderers[i] = r;
            }
            var escalator = go.AddComponent<StationEscalator>();
            escalator.Direction = StationEscalator.Travel.Up;
            escalator.Speed = S.EscalatorSpeed;
            escalator.Configure(path, 0f, S.EscalatorStepPitch, hideFrom, steps, renderers, null, 1f);
            return escalator;
        }

        /// <summary>
        /// 一階踏板（本地座標：原點在前緣的中間，踏面往 +Z 深一個節距，豎板從前緣往下 <see cref="S.EscalatorRiserHeight"/>），同月台的做法：
        /// 只有踏面和豎板兩個面（兩側被裙板擋住）。踏面的貼圖是髮絲紋（看起來像一條一條的溝）。
        /// 第二個子網格是踏面兩側和後緣的黃色警示線（寬 3 公分，比踏面高 0.5 公釐）：從上面看得出一階一階。
        /// </summary>
        static Mesh StepMesh()
        {
            float w = S.EscalatorStepWidth / 2f - 0.002f;
            float d = S.EscalatorStepPitch;
            float h = S.EscalatorRiserHeight;
            const float line = 0.03f, lift = 0.0005f;
            var vertices = new List<Vector3>
            {
                new Vector3(-w, 0f, 0f), new Vector3(w, 0f, 0f), new Vector3(w, 0f, d), new Vector3(-w, 0f, d),
                new Vector3(-w, -h, 0f), new Vector3(w, -h, 0f), new Vector3(w, 0f, 0f), new Vector3(-w, 0f, 0f),
            };
            var normals = new List<Vector3>
            {
                Vector3.up, Vector3.up, Vector3.up, Vector3.up,
                Vector3.back, Vector3.back, Vector3.back, Vector3.back,
            };
            var uv = new List<Vector2>
            {
                new Vector2(-w, 0f), new Vector2(w, 0f), new Vector2(w, d), new Vector2(-w, d),
                new Vector2(-w, -h), new Vector2(w, -h), new Vector2(w, 0f), new Vector2(-w, 0f),
            };
            var yellow = new List<int>();
            // 黃色線：左、右（全長）、後緣（靠上一階的那一邊）
            foreach ((float x0, float x1, float z0, float z1) in new[] { (-w, -w + line, 0f, d), (w - line, w, 0f, d), (-w + line, w - line, d - line, d) })
            {
                int start = vertices.Count;
                vertices.Add(new Vector3(x0, lift, z0));
                vertices.Add(new Vector3(x1, lift, z0));
                vertices.Add(new Vector3(x1, lift, z1));
                vertices.Add(new Vector3(x0, lift, z1));
                for (int k = 0; k < 4; k++)
                {
                    normals.Add(Vector3.up);
                    uv.Add(Vector2.zero);
                }
                yellow.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
            }
            var mesh = new Mesh { name = "DeptEscalatorStep", subMeshCount = 2 };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(new List<int> { 0, 2, 1, 0, 3, 2, 4, 6, 5, 4, 7, 6 }, 0);
            mesh.SetTriangles(yellow, 1);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
