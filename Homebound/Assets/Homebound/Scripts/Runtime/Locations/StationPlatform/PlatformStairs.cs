using System.Collections.Generic;
using UnityEngine;
using S = Homebound.Runtime.Locations.StationPlatformSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 樓梯井：月台中央往 +Z 爬升的樓梯（兩段、中間一個平台）和往上的手扶梯，四周有牆、斜的天花板（LED 燈條），
    /// 穿過雨棚之後接到跨在軌道上方的車站大廳（一個有窗帶的箱子）。從樓梯口往上看，盡頭是大廳明亮的室內。
    /// 玩家只能走到樓梯口（樓梯井整個從可走範圍扣掉，見 <see cref="StationPlatformSpec.ShaftBlock"/>）。
    /// </summary>
    public static class PlatformStairs
    {
        static readonly int[] Sides = { -1, 1 };

        public static void Build(PlatformBatch batch, Transform root, PlatformMaterials m)
        {
            Transform solids = root.Find("Solids");
            if (solids == null) solids = PlatformParts.Group(root, "Solids");
            BuildShaft(batch, solids, m);
            BuildStairs(batch, m);
            BuildEscalator(batch, m);
            BuildConcourse(batch, m);
        }


        // ---- 樓梯井的牆、天花板、屋頂 ----

        static void BuildShaft(PlatformBatch batch, Transform solids, PlatformMaterials m)
        {
            PlatformMesh wall = batch.Get("Stairs", m.ShaftWall);
            var uv = new Vector2(1f / 1.2f, 1f / 1.2f);
            float zc = S.ShaftRoofEmergesZ;
            float topEnd = S.SoffitY(S.ShaftEndZ) + 0.3f;
            foreach (int s in Sides)
            {
                float x = s * (S.ShaftInnerHalfWidth + S.ShaftWallThickness / 2f);
                var outline = new List<Vector2>
                {
                    new Vector2(S.StairFootZ, 0f), new Vector2(S.ShaftEndZ, 0f), new Vector2(S.ShaftEndZ, topEnd),
                    new Vector2(zc, S.DeckTopY), new Vector2(S.StairFootZ, S.DeckTopY),
                };
                wall.AddPrism(new Vector3(x, 0f, 0f), Vector3.forward, Vector3.up, outline, S.ShaftWallThickness, uv);
                PlatformParts.Solid(solids, "ShaftWall", new Vector3(x, 1.5f, (S.StairFootZ + S.ShaftEndZ) / 2f), new Vector3(S.ShaftWallThickness, 3f, S.ShaftLength));
            }
            // 樓梯口上方的牆（淨高 2.5 公尺以上到雨棚）、後牆（到大廳樓板）
            float headerH = S.DeckTopY - S.SoffitAtFoot;
            wall.AddBox(new Vector3(0f, S.SoffitAtFoot + headerH / 2f, S.StairFootZ + 0.075f), new Vector3(S.ShaftHalfWidth * 2f, headerH, 0.15f), uv);
            wall.AddBox(new Vector3(0f, S.ConcourseBottomY / 2f, S.ShaftEndZ - 0.075f), new Vector3(S.ShaftHalfWidth * 2f, S.ConcourseBottomY, 0.15f), uv);
            PlatformParts.Solid(solids, "ShaftBackWall", new Vector3(0f, 1.5f, S.ShaftEndZ - 0.075f), new Vector3(S.ShaftHalfWidth * 2f, 3f, 0.15f));

            // 斜的天花板（和樓梯平行，樓梯口淨高 2.5 公尺）和兩條 LED 燈條
            var a = new Vector3(0f, S.SoffitAtFoot + 0.03f, S.StairFootZ);
            var b = new Vector3(0f, S.SoffitY(S.ShaftEndZ) + 0.03f, S.ShaftEndZ);
            wall.AddBeam(a, b, S.ShaftInnerHalfWidth * 2f, 0.06f, Vector3.up, uv);
            foreach (float x in new[] { S.StairCenterX, S.EscalatorCenterX })
            {
                var la = new Vector3(x, S.SoffitY(S.StairFootZ + 0.6f) - 0.012f, S.StairFootZ + 0.6f);
                var lb = new Vector3(x, S.SoffitY(S.ShaftEndZ - 0.6f) - 0.012f, S.ShaftEndZ - 0.6f);
                batch.Get("Stairs", m.Led).AddBeam(la, lb, 0.12f, 0.02f, Vector3.up);
            }

            // 雨棚上方的樓梯井屋頂（斜的，接到車站大廳）
            var ra = new Vector3(0f, S.SoffitY(zc) + 0.18f, zc);
            var rb = new Vector3(0f, S.SoffitY(S.ConcourseFrontZ + 0.5f) + 0.18f, S.ConcourseFrontZ + 0.5f);
            batch.Get("Stairs", m.ConcourseWall).AddBeam(ra, rb, S.ShaftHalfWidth * 2f + 0.1f, 0.24f, Vector3.up, uv);

            // 樓梯頂端：大廳明亮的室內（發光的牆面）
            float lightTop = S.SoffitY(S.ShaftEndZ) + 0.1f;
            batch.Get("Stairs", m.ConcourseLight).AddQuad(new Vector3(0f, (S.ConcourseFloorY + lightTop) / 2f, S.ShaftEndZ - 0.16f), Vector3.back, Vector3.up,
                new Vector2(S.ShaftInnerHalfWidth * 2f, lightTop - S.ConcourseFloorY), new Rect(0f, 0f, 1f, 1f));
        }

        // ---- 樓梯 ----

        static void BuildStairs(PlatformBatch batch, PlatformMaterials m)
        {
            PlatformMesh tread = batch.Get("Stairs", m.StairTread);
            PlatformMesh nosing = batch.Get("Stairs", m.StairNosing);
            var uv = new Vector2(0.5f, 0.5f);
            float x = S.StairCenterX;
            float w = S.StairWidth;
            for (int f = 0; f < S.FlightCount; f++)
            {
                float z0 = S.StairFootZ + f * (S.FlightRun + S.LandingDepth);
                float y0 = f * S.RisersPerFlight * S.StairRiser;
                for (int i = 0; i < S.RisersPerFlight - 1; i++)
                {
                    float top = y0 + (i + 1) * S.StairRiser;
                    float z = z0 + (i + 0.5f) * S.StairTread;
                    tread.AddBox(new Vector3(x, top - S.StairRiser / 2f, z), new Vector3(w, S.StairRiser, S.StairTread), uv, PlatformMesh.Faces.NoBottom);
                    nosing.AddBox(new Vector3(x, top + 0.002f, z0 + i * S.StairTread + 0.025f), new Vector3(w, 0.004f, 0.05f), null, PlatformMesh.Faces.Top | PlatformMesh.Faces.Back);
                }
                // 這一段的最後一級踏上平台（或大廳）
                float landingTop = y0 + S.RisersPerFlight * S.StairRiser;
                float landingZ0 = z0 + S.FlightRun;
                float landingZ1 = f == S.FlightCount - 1 ? S.ShaftEndZ - 0.15f : landingZ0 + S.LandingDepth;
                tread.AddBox(new Vector3(x, landingTop - 0.1f, (landingZ0 + landingZ1) / 2f), new Vector3(w, 0.2f, landingZ1 - landingZ0), uv, PlatformMesh.Faces.NoBottom);
                nosing.AddBox(new Vector3(x, landingTop + 0.002f, landingZ0 + 0.025f), new Vector3(w, 0.004f, 0.05f), null, PlatformMesh.Faces.Top | PlatformMesh.Faces.Back);
            }

            // 中間的隔牆（樓梯和手扶梯之間；頂端比踏面高 1 公尺），分成四段凸四邊形
            PlatformMesh divider = batch.Get("Stairs", m.ShaftWall);
            float flight2 = S.StairFootZ + S.FlightRun + S.LandingDepth;
            float topZ = S.StairFootZ + S.StairRun;
            float h = 1.0f;
            float level1 = S.RisersPerFlight * S.StairRiser;
            var dividerOrigin = new Vector3(S.DividerCenterX, 0f, 0f);
            var dividerUv = new Vector2(1f / 1.2f, 1f / 1.2f);
            foreach (List<Vector2> part in new[]
            {
                Quad(S.StairFootZ, S.StairFootZ + S.FlightRun, S.StairRiser + h, level1 + h),
                Quad(S.StairFootZ + S.FlightRun, flight2, level1 + h, level1 + h),
                Quad(flight2, topZ, level1 + S.StairRiser + h, S.ConcourseFloorY + h),
                Quad(topZ, S.ShaftEndZ - 0.15f, S.ConcourseFloorY + h, S.ConcourseFloorY + h),
            })
            {
                divider.AddPrism(dividerOrigin, Vector3.forward, Vector3.up, part, S.DividerWidth, dividerUv);
            }

            // 扶手：兩側各兩條（0.85、0.65 公尺），沿著踏面的前緣線，上下兩端水平延伸
            PlatformMesh rails = batch.Get("Stairs", m.Stainless);
            foreach (float rx in new[] { -S.ShaftInnerHalfWidth + 0.06f, S.DividerCenterX - S.DividerWidth / 2f - 0.06f })
            {
                float wallX = rx < S.StairCenterX ? -S.ShaftInnerHalfWidth : S.DividerCenterX - S.DividerWidth / 2f;
                foreach (float height in new[] { 0.85f, 0.65f })
                {
                    List<Vector3> path = HandrailPath(rx, height);
                    for (int i = 0; i < path.Count - 1; i++)
                    {
                        rails.AddCylinder(path[i], path[i + 1], 0.02f, 8, caps: i == 0 || i == path.Count - 2);
                        // 每段中間一個托架（扶手到牆）
                        Vector3 mid = (path[i] + path[i + 1]) / 2f;
                        rails.AddBox(new Vector3((rx + wallX) / 2f, mid.y - 0.03f, mid.z), new Vector3(Mathf.Abs(wallX - rx), 0.015f, 0.03f));
                    }
                }
            }
        }

        /// <summary>樓梯扶手的折線：踏面前緣線再高 height；下端往樓梯口外延伸 0.3 公尺，上端往大廳延伸 0.3 公尺。</summary>
        static List<Vector3> HandrailPath(float x, float height)
        {
            float slope = S.StairRiser / S.StairTread;
            float z0 = S.StairFootZ;
            float level1 = S.RisersPerFlight * S.StairRiser;
            float flight2 = z0 + S.FlightRun + S.LandingDepth;
            return new List<Vector3>
            {
                new Vector3(x, S.StairRiser + height, z0 - 0.0f),
                new Vector3(x, S.StairRiser + height + S.FlightRun * slope, z0 + S.FlightRun),
                new Vector3(x, level1 + height, flight2),
                new Vector3(x, level1 + S.StairRiser + height + S.FlightRun * slope, flight2 + S.FlightRun),
                new Vector3(x, S.ConcourseFloorY + height, flight2 + S.FlightRun + 0.3f),
            };
        }

        static List<Vector2> Quad(float z0, float z1, float top0, float top1)
        {
            return new List<Vector2> { new Vector2(z0, 0f), new Vector2(z1, 0f), new Vector2(z1, top1), new Vector2(z0, top0) };
        }

        // ---- 手扶梯（往上） ----

        static void BuildEscalator(PlatformBatch batch, PlatformMaterials m)
        {
            float cx = S.EscalatorCenterX;
            const float stepWidth = 1.0f;
            float run = S.EscalatorRun;
            float z0 = S.StairFootZ;
            float inclineStart = z0 + S.EscalatorLowerFlat;
            float inclineEnd = inclineStart + run;
            float end = S.ShaftEndZ - 0.15f;
            PlatformMesh steps = batch.Get("Stairs", m.EscalatorStep);
            PlatformMesh stainless = batch.Get("Stairs", m.Stainless);

            // 上下兩端的梳齒板（不鏽鋼）
            stainless.AddBox(new Vector3(cx, 0.008f, z0 + 0.45f), new Vector3(stepWidth + 0.1f, 0.016f, 0.9f), new Vector2(2f, 2f), PlatformMesh.Faces.NoBottom);
            stainless.AddBox(new Vector3(cx, S.ConcourseFloorY + 0.008f, end - 0.2f), new Vector3(stepWidth + 0.1f, 0.016f, 0.4f), new Vector2(2f, 2f), PlatformMesh.Faces.NoBottom);

            // 水平段的踏板、傾斜段的階梯、上端的水平段
            const float flatStep = 0.4f;
            for (float z = z0 + 0.9f; z < inclineStart - 0.01f; z += flatStep)
                steps.AddBox(new Vector3(cx, 0.0f, Mathf.Min(z + flatStep / 2f, inclineStart - flatStep / 2f)), new Vector3(stepWidth, 0.02f, flatStep), null, PlatformMesh.Faces.Top);
            int count = Mathf.CeilToInt(run / 0.4f);
            float tread = run / count;
            float rise = S.ConcourseFloorY / count;
            for (int i = 0; i < count; i++)
            {
                float top = (i + 1) * rise;
                steps.AddBox(new Vector3(cx, top - rise / 2f, inclineStart + (i + 0.5f) * tread), new Vector3(stepWidth, rise, tread), null, PlatformMesh.Faces.Top | PlatformMesh.Faces.Back);
            }
            for (float z = inclineEnd; z < end - 0.4f - 0.01f; z += flatStep)
                steps.AddBox(new Vector3(cx, S.ConcourseFloorY + 0.01f, z + flatStep / 2f), new Vector3(stepWidth, 0.02f, flatStep), null, PlatformMesh.Faces.Top);

            // 兩側：裙板、扶手下方的不鏽鋼蓋板、玻璃欄板、黑色扶手帶（兩端繞成半圓）
            var path = new List<Vector2>
            {
                new Vector2(z0 + 0.45f, 0f), new Vector2(inclineStart, 0f), new Vector2(inclineEnd, S.ConcourseFloorY), new Vector2(end - 0.45f, S.ConcourseFloorY),
            };
            PlatformMesh glass = batch.Get("Stairs", m.Glass);
            PlatformMesh rubber = batch.Get("Stairs", m.Rubber);
            foreach (int s in Sides)
            {
                float skirtX = cx + s * (stepWidth / 2f + 0.025f);
                float glassX = cx + s * (stepWidth / 2f + 0.08f);
                float deckFrom = s < 0 ? S.DividerCenterX + S.DividerWidth / 2f : S.ShaftInnerHalfWidth;
                for (int i = 0; i < path.Count - 1; i++)
                {
                    Vector2 a = path[i];
                    Vector2 b = path[i + 1];
                    stainless.AddPrism(new Vector3(skirtX, 0f, 0f), Vector3.forward, Vector3.up,
                        new List<Vector2> { new Vector2(a.x, a.y - 0.25f), new Vector2(b.x, b.y - 0.25f), new Vector2(b.x, b.y + 0.12f), new Vector2(a.x, a.y + 0.12f) }, 0.05f);
                    float deckW = Mathf.Abs(deckFrom - skirtX);
                    stainless.AddBeam(new Vector3((deckFrom + skirtX) / 2f, a.y + 0.13f, a.x), new Vector3((deckFrom + skirtX) / 2f, b.y + 0.13f, b.x), deckW, 0.03f, Vector3.up);
                    glass.AddPrism(new Vector3(glassX, 0f, 0f), Vector3.forward, Vector3.up,
                        new List<Vector2> { new Vector2(a.x, a.y + 0.14f), new Vector2(b.x, b.y + 0.14f), new Vector2(b.x, b.y + 0.94f), new Vector2(a.x, a.y + 0.94f) }, 0.012f);
                    rubber.AddBeam(new Vector3(glassX, a.y + 0.98f, a.x), new Vector3(glassX, b.y + 0.98f, b.x), 0.08f, 0.05f, Vector3.up);
                }
                // 兩端的扶手帶繞成半圓（下端往 -Z、上端往 +Z）
                Vector2 first = path[0];
                Vector2 last = path[path.Count - 1];
                rubber.AddArcTube(new Vector3(glassX, first.y + 0.56f, first.x), Vector3.right, Vector3.up, 0.42f, 0.03f, -180f, 16, 8);
                rubber.AddArcTube(new Vector3(glassX, last.y + 0.56f, last.x), Vector3.right, Vector3.up, 0.42f, 0.03f, 180f, 16, 8);
            }
        }

        // ---- 車站大廳（跨在兩條軌道上方） ----

        static void BuildConcourse(PlatformBatch batch, PlatformMaterials m)
        {
            float z0 = S.ConcourseFrontZ;
            float z1 = z0 + S.ConcourseDepth;
            float zc = (z0 + z1) / 2f;
            float bottom = S.ConcourseBottomY;
            float top = S.ConcourseFloorY + S.ConcourseHeight;
            float half = S.ConcourseHalfWidth;
            batch.Get("Concourse", m.ConcourseWall).AddBox(new Vector3(0f, (bottom + top) / 2f, zc), new Vector3(half * 2f, top - bottom, S.ConcourseDepth), new Vector2(1f / 1.2f, 1f / 1.2f));

            // 四面的窗帶（明亮的室內），一格 3 公尺
            PlatformMesh windows = batch.Get("Concourse", m.ConcourseWindow);
            float wy = S.ConcourseFloorY + 1.7f;
            const float wh = 2.4f;
            foreach (int f in Sides)
            {
                windows.AddQuad(new Vector3(0f, wy, f < 0 ? z0 - 0.01f : z1 + 0.01f), new Vector3(0f, 0f, f), Vector3.up, new Vector2(half * 2f, wh), new Rect(0f, 0f, half * 2f / 3f, 1f));
                windows.AddQuad(new Vector3(f * (half + 0.01f), wy, zc), new Vector3(f, 0f, 0f), Vector3.up, new Vector2(S.ConcourseDepth, wh), new Rect(0f, 0f, S.ConcourseDepth / 3f, 1f));
            }

            // 樓板底下的燈（照在軌道上），大廳的柱子（站在圍牆外）
            PlatformMesh lights = batch.Get("Concourse", m.ConcourseLight);
            foreach (int s in Sides)
            {
                for (float z = z0 + 2f; z < z1 - 1f; z += 4f)
                    lights.AddBox(new Vector3(s * S.TrackCenterX, bottom - 0.03f, z), new Vector3(0.5f, 0.05f, 0.5f), null, PlatformMesh.Faces.Bottom);
                foreach (float z in S.ConcourseSupportZs)
                {
                    float h = bottom - S.FormationY;
                    batch.Get("Concourse", m.SteelDark).AddBox(new Vector3(s * S.ConcourseSupportX, S.FormationY + h / 2f, z), new Vector3(0.6f, h, 0.6f), new Vector2(1f, 1f), PlatformMesh.Faces.NoBottom);
                }
            }
        }
    }
}
