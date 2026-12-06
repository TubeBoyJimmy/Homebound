using System.Collections.Generic;
using UnityEngine;
using S = Homebound.Runtime.Locations.StationPlatformSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 樓梯井：月台中央往 +Z 爬升的樓梯（兩段、中間一個平台），兩側各一台電扶梯（-X 上行、+X 下行，照「靠左」；會動，見 <see cref="PlatformEscalator"/>），
    /// 樓梯和電扶梯之間是隔牆，四周有牆、斜的天花板（LED 燈條），穿過雨棚之後接到跨在軌道上方的車站大廳（一個有窗帶的箱子）。
    /// 從樓梯口往上看，盡頭是大廳明亮的室內。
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
            foreach (S.EscalatorLane lane in S.Escalators) PlatformEscalator.Build(batch, root, m, lane);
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

            // 斜的天花板（和樓梯平行，樓梯口淨高 2.5 公尺）和三條 LED 燈條（樓梯、兩台電扶梯的正上方）
            var a = new Vector3(0f, S.SoffitAtFoot + 0.03f, S.StairFootZ);
            var b = new Vector3(0f, S.SoffitY(S.ShaftEndZ) + 0.03f, S.ShaftEndZ);
            wall.AddBeam(a, b, S.ShaftInnerHalfWidth * 2f, 0.06f, Vector3.up, uv);
            foreach (float x in new[] { S.DownEscalatorCenterX, S.StairCenterX, S.UpEscalatorCenterX })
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

            // 樓梯兩側的隔牆（樓梯和兩台電扶梯之間；頂端比踏面高 1 公尺），每一道分成四段凸四邊形
            PlatformMesh divider = batch.Get("Stairs", m.ShaftWall);
            float flight2 = S.StairFootZ + S.FlightRun + S.LandingDepth;
            float topZ = S.StairFootZ + S.StairRun;
            float h = 1.0f;
            float level1 = S.RisersPerFlight * S.StairRiser;
            var dividerUv = new Vector2(1f / 1.2f, 1f / 1.2f);
            foreach (int s in Sides)
            {
                var dividerOrigin = new Vector3(S.StairCenterX + s * S.DividerX, 0f, 0f);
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
            }

            // 扶手：兩側（隔牆上）各兩條（0.85、0.65 公尺），沿著踏面的前緣線，上下兩端水平延伸
            PlatformMesh rails = batch.Get("Stairs", m.Stainless);
            foreach (int s in Sides)
            {
                float wallX = S.StairCenterX + s * S.StairWidth / 2f;
                float rx = wallX - s * 0.06f;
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
