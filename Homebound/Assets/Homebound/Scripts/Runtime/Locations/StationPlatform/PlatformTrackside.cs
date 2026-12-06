using System.Collections.Generic;
using UnityEngine;
using S = Homebound.Runtime.Locations.StationPlatformSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 月台本體和軌道這一側：月台面（白線、警示磚、乘車位置標記）、邊緣下方的退避空間、封閉區段的圍欄、
    /// 兩條軌道（道碴、枕木、鋼軌）、電車線（門型架、吊架線、接觸線）、軌道外側的圍牆與廣告看板、出發號誌。
    /// 全部合併進 <see cref="PlatformBatch"/>；只有月台面和圍欄有碰撞體。
    /// </summary>
    public static class PlatformTrackside
    {
        static readonly int[] Sides = { -1, 1 };

        public static void Build(PlatformBatch batch, Transform root, PlatformMaterials m)
        {
            Transform solids = PlatformParts.Group(root, "Solids");
            BuildPlatform(batch, solids, m);
            BuildFences(batch, solids, m);
            BuildTracks(batch, m);
            BuildCatenary(batch, m);
            BuildBoundary(batch, m);
            BuildSignals(batch, m);
        }

        // ---- 月台面 ----

        static void BuildPlatform(PlatformBatch batch, Transform solids, PlatformMaterials m)
        {
            float half = S.PlatformHalfWidth;
            float length = S.BuiltHalfLength * 2f;
            float slab = S.EdgeSlabThickness;
            float bodyHalf = half - S.UnderEdgeRecess;

            // 月台面（水泥，一張貼圖 2 公尺）、邊緣的混凝土版、往內縮的月台本體（退避空間的後牆）
            batch.Get("Platform", m.Floor).AddBox(new Vector3(0f, -slab / 2f, 0f), new Vector3(S.PlatformWidth, slab, length), new Vector2(0.5f, 0.5f),
                PlatformMesh.Faces.Top | PlatformMesh.Faces.Front | PlatformMesh.Faces.Back);
            foreach (int s in Sides)
                batch.Get("Platform", m.EdgeFace).AddBox(new Vector3(s * (half - S.UnderEdgeRecess / 2f), -slab / 2f, 0f), new Vector3(S.UnderEdgeRecess, slab, length),
                    new Vector2(0.5f, 0.5f), PlatformMesh.Faces.All & ~PlatformMesh.Faces.Top);
            float bodyHeight = -slab - S.FormationY;
            batch.Get("Platform", m.UnderPlatform).AddBox(new Vector3(0f, S.FormationY + bodyHeight / 2f, 0f), new Vector3(bodyHalf * 2f, bodyHeight, length),
                new Vector2(0.5f, 0.5f), PlatformMesh.Faces.Right | PlatformMesh.Faces.Left | PlatformMesh.Faces.Front | PlatformMesh.Faces.Back);
            PlatformParts.Solid(solids, "PlatformFloor", new Vector3(0f, -slab / 2f, 0f), new Vector3(S.PlatformWidth, slab, length));

            foreach (int s in Sides)
            {
                // 邊緣的壓頂石、白線、黃色警示磚（含內方線，貼圖一塊 30 公分；-X 側左右翻過來，內方線一樣在月台內側）
                batch.Get("Platform", m.Coping).AddBox(new Vector3(s * (half - 0.15f), 0.0005f, 0f), new Vector3(0.30f, 0.001f, length), new Vector2(0.5f, 0.5f), PlatformMesh.Faces.Top);
                batch.Get("Platform", m.Paint).AddBox(new Vector3(s * (half - S.WhiteLineFromEdge - S.WhiteLineWidth / 2f), 0.0015f, 0f),
                    new Vector3(S.WhiteLineWidth, 0.001f, length), null, PlatformMesh.Faces.Top);
                float tactileX = s * (half - S.TactileFromEdge - S.TactileWidth / 2f);
                batch.Get("Platform", m.Tactile).AddBox(new Vector3(tactileX, -0.0025f, 0f), new Vector3(S.TactileWidth, 0.015f, length),
                    new Vector2(s / S.TactileWidth, 1f / S.TactileWidth), PlatformMesh.Faces.Top | PlatformMesh.Faces.Right | PlatformMesh.Faces.Left);
            }

            // 乘車位置：每道門前一塊標記牌和兩條排隊線（只在可走區段）
            float lineInner = S.TactileFromEdge + S.TactileWidth;
            foreach (float z in S.BoardingDoorZs())
            {
                foreach (int s in Sides)
                {
                    float markerX = s * (half - lineInner - 0.05f - 0.225f);
                    batch.Get("Platform", m.Marker).AddQuad(new Vector3(markerX, 0.003f, z), Vector3.up, new Vector3(s, 0f, 0f), new Vector2(0.45f, 0.45f), new Rect(0f, 0f, 1f, 1f));
                    foreach (int side in Sides)
                    {
                        float lineZ = z + side * S.QueueLineOffset;
                        float x0 = s * (half - lineInner - 0.05f);
                        float x1 = s * (half - lineInner - 0.05f - S.QueueLineLength);
                        batch.Get("Platform", m.Paint).AddBox(new Vector3((x0 + x1) / 2f, 0.0015f, lineZ), new Vector3(Mathf.Abs(x1 - x0), 0.001f, 0.05f), null, PlatformMesh.Faces.Top);
                        // 排隊線起點的小箭頭（往車門方向）
                        float tip = x0;
                        var shaft = new Vector3(tip - s * 0.18f, 0.0015f, lineZ);
                        batch.Get("Platform", m.Paint).AddBox(shaft + new Vector3(0f, 0f, 0.06f), new Vector3(0.18f, 0.001f, 0.035f), Quaternion.Euler(0f, s * 35f, 0f), null, PlatformMesh.Faces.Top);
                        batch.Get("Platform", m.Paint).AddBox(shaft - new Vector3(0f, 0f, 0.06f), new Vector3(0.18f, 0.001f, 0.035f), Quaternion.Euler(0f, -s * 35f, 0f), null, PlatformMesh.Faces.Top);
                    }
                }
            }
        }

        // ---- 圍欄：可走區段的盡頭（封閉區段）和月台的盡頭 ----

        static void BuildFences(PlatformBatch batch, Transform solids, PlatformMaterials m)
        {
            foreach (int e in Sides)
            {
                BuildFence(batch, solids, m, e * S.ClosedFenceZ, -e, "ClosedSectionFence");
                BuildFence(batch, solids, m, e * (S.BuiltHalfLength - 0.2f), -e, "PlatformEndFence");
            }
        }

        /// <summary>橫跨月台的鋼管圍欄（高 1.2 公尺）：五根柱、三條橫桿、細的直桿，中間一塊「禁止進入」的牌子面向 facing（±Z）。</summary>
        static void BuildFence(PlatformBatch batch, Transform solids, PlatformMaterials m, float z, int facing, string name)
        {
            const float height = 1.2f;
            float half = S.PlatformHalfWidth - 0.1f;
            PlatformMesh steel = batch.Get("Fences", m.Steel);
            for (int i = 0; i <= 4; i++)
            {
                float x = -half + i * half / 2f;
                steel.AddCylinder(new Vector3(x, 0f, z), new Vector3(x, height, z), 0.03f, 10);
            }
            foreach (float y in new[] { 0.15f, 0.65f, height - 0.05f })
                steel.AddBox(new Vector3(0f, y, z), new Vector3(half * 2f, 0.04f, 0.04f));
            for (float x = -half + 0.15f; x < half - 0.05f; x += 0.15f)
                steel.AddBox(new Vector3(x, 0.65f, z), new Vector3(0.016f, 1.0f, 0.016f));
            batch.Get("Fences", m.NoEntry).AddQuad(new Vector3(0f, 0.92f, z + facing * 0.03f), new Vector3(0f, 0f, facing), Vector3.up, new Vector2(0.4f, 0.4f), new Rect(0f, 0f, 1f, 1f));
            batch.Get("Fences", m.Steel).AddBox(new Vector3(0f, 0.92f, z + facing * 0.022f), new Vector3(0.44f, 0.44f, 0.012f));
            PlatformParts.Solid(solids, name, new Vector3(0f, height / 2f, z), new Vector3(half * 2f + 0.06f, height, 0.06f));
        }

        // ---- 軌道 ----

        static void BuildTracks(PlatformBatch batch, PlatformMaterials m)
        {
            float topY = S.SleeperTopY - 0.02f;
            float topHalf = S.SleeperLength / 2f + S.BallastShoulder;
            float baseHalf = topHalf + (topY - S.FormationY) * 1.5f;
            var section = new List<Vector2>
            {
                new Vector2(-baseHalf, S.FormationY), new Vector2(baseHalf, S.FormationY), new Vector2(topHalf, topY), new Vector2(-topHalf, topY),
            };

            // 軌道之間、軌道和圍牆之間的路盤（很暗）
            batch.Get("Track", m.TrackGround).AddBox(new Vector3(0f, S.FormationY - 0.05f, 0f), new Vector3(20.4f, 0.1f, S.TrackHalfLength * 2f), new Vector2(0.5f, 0.5f), PlatformMesh.Faces.Top);

            foreach (int s in Sides)
            {
                float cx = s * S.TrackCenterX;
                // 道碴：梯形斷面沿 Z 擠出；近的一段和遠的兩段分開（遠處的道碴面另外貼一層畫了枕木的貼圖）
                foreach ((float z0, float z1) in new[] { (-S.TrackHalfLength, -S.SleeperModelHalfLength), (-S.SleeperModelHalfLength, S.SleeperModelHalfLength), (S.SleeperModelHalfLength, S.TrackHalfLength) })
                {
                    batch.Get("Track", m.Ballast).AddPrism(new Vector3(cx, 0f, (z0 + z1) / 2f), Vector3.right, Vector3.up, section, z1 - z0, Vector2.one);
                    if (Mathf.Abs((z0 + z1) / 2f) > S.SleeperModelHalfLength)
                    {
                        float len = z1 - z0;
                        batch.Get("Track", m.FarTrackBed).AddQuad(new Vector3(cx, topY + 0.004f, (z0 + z1) / 2f), Vector3.up, Vector3.forward,
                            new Vector2(topHalf * 2f, len), new Rect(0f, 0f, 1f, len / S.SleeperSpacing));
                    }
                }

                // 枕木（±100 公尺內逐根）
                PlatformMesh sleepers = batch.Get("Track", m.Sleeper);
                int count = Mathf.FloorToInt(S.SleeperModelHalfLength / S.SleeperSpacing);
                for (int k = -count; k <= count; k++)
                {
                    sleepers.AddBox(new Vector3(cx, S.SleeperTopY - S.SleeperHeight / 2f, k * S.SleeperSpacing), new Vector3(S.SleeperLength, S.SleeperHeight, S.SleeperWidth),
                        new Vector2(0.5f, 0.5f), PlatformMesh.Faces.NoBottom);
                }

                // 鋼軌：軌頭、軌腹、軌底（生鏽的側面），軌頭頂面是磨亮的鋼
                PlatformMesh rails = batch.Get("Rails", m.RailSide);
                PlatformMesh railTops = batch.Get("Rails", m.RailTop);
                float length = S.TrackHalfLength * 2f;
                foreach (int r in Sides)
                {
                    float x = cx + r * S.RailCenterOffset;
                    const float headHeight = 0.045f;
                    const float baseHeight = 0.028f;
                    rails.AddBox(new Vector3(x, S.RailTopY - headHeight / 2f, 0f), new Vector3(S.RailHeadWidth, headHeight, length), new Vector2(1f, 1f),
                        PlatformMesh.Faces.Right | PlatformMesh.Faces.Left | PlatformMesh.Faces.Bottom);
                    float webTop = S.RailTopY - headHeight;
                    float webBottom = S.RailTopY - S.RailHeight + baseHeight;
                    rails.AddBox(new Vector3(x, (webTop + webBottom) / 2f, 0f), new Vector3(0.017f, webTop - webBottom, length), new Vector2(1f, 1f),
                        PlatformMesh.Faces.Right | PlatformMesh.Faces.Left);
                    rails.AddBox(new Vector3(x, S.RailTopY - S.RailHeight + baseHeight / 2f, 0f), new Vector3(S.RailBaseWidth, baseHeight, length), new Vector2(1f, 1f),
                        PlatformMesh.Faces.Right | PlatformMesh.Faces.Left | PlatformMesh.Faces.Top);
                    railTops.AddQuad(new Vector3(x, S.RailTopY, 0f), Vector3.up, Vector3.forward, new Vector2(S.RailHeadWidth, length), new Rect(0f, 0f, 1f, length));
                }

                // 軌道外側的電纜槽（水泥槽，沿著軌道）
                batch.Get("Track", m.Sleeper).AddBox(new Vector3(s * (S.TrackCenterX + baseHalf + 0.25f), S.FormationY + 0.1f, 0f), new Vector3(0.32f, 0.2f, length), new Vector2(0.5f, 0.5f),
                    PlatformMesh.Faces.NoBottom);
            }
        }

        // ---- 電車線 ----

        /// <summary>門型架的位置（z）：月台範圍 4 組（避開車站大廳），月台外每 45 公尺一組，一直到 ±600 公尺。</summary>
        public static List<float> PortalZs()
        {
            var zs = new List<float> { -50f, -24f, 28f, 54f };
            for (float z = -50f - 45f; z > -S.TrackHalfLength; z -= 45f) zs.Add(z);
            for (float z = 54f + 45f; z < S.TrackHalfLength; z += 45f) zs.Add(z);
            zs.Sort();
            return zs;
        }

        static void BuildCatenary(PlatformBatch batch, PlatformMaterials m)
        {
            List<float> portals = PortalZs();
            PlatformMesh steel = batch.Get("Catenary", m.Steel);
            PlatformMesh dark = batch.Get("Catenary", m.SteelDark);
            PlatformMesh insulators = batch.Get("Catenary", m.Insulator);
            PlatformMesh wires = batch.Get("Catenary", m.Wire);
            float mastX = S.TrackCenterX + S.MastOffsetFromTrack;
            float beamBottom = S.PortalBeamBottomY;
            float beamTop = beamBottom + S.PortalBeamDepth;

            for (int p = 0; p < portals.Count; p++)
            {
                float z = portals[p];
                // 兩根 H 型鋼柱
                foreach (int s in Sides)
                    steel.AddHBeam(new Vector3(s * mastX, S.FormationY, z), new Vector3(s * mastX, beamTop + 0.1f, z), 0.3f, 0.3f, 0.016f, 0.01f, Vector3.right);
                // 桁架橫樑：前後兩面，各有上下弦桿和之字形的斜材
                foreach (int f in Sides)
                {
                    float fz = z + f * 0.18f;
                    steel.AddBox(new Vector3(0f, beamTop - 0.03f, fz), new Vector3(mastX * 2f, 0.06f, 0.06f));
                    steel.AddBox(new Vector3(0f, beamBottom + 0.03f, fz), new Vector3(mastX * 2f, 0.06f, 0.06f));
                    const float bay = 0.55f;
                    int bays = Mathf.FloorToInt(mastX * 2f / bay);
                    for (int i = 0; i < bays; i++)
                    {
                        float x0 = -mastX + i * bay;
                        float yA = i % 2 == 0 ? beamBottom + 0.05f : beamTop - 0.05f;
                        float yB = i % 2 == 0 ? beamTop - 0.05f : beamBottom + 0.05f;
                        steel.AddBeam(new Vector3(x0, yA, fz), new Vector3(x0 + bay, yB, fz), 0.035f, 0.035f, Vector3.forward);
                    }
                }
                // 每條軌道上方：吊管、礙子、拉住接觸線的定位管
                foreach (int s in Sides)
                {
                    float cx = s * S.TrackCenterX;
                    float stagger = Stagger(p);
                    dark.AddCylinder(new Vector3(cx, beamBottom, z), new Vector3(cx, S.ContactWireY + 0.3f, z), 0.03f, 8);
                    insulators.AddCylinder(new Vector3(cx, S.MessengerWireY + 0.02f, z), new Vector3(cx, S.MessengerWireY + 0.3f, z), 0.06f, 10);
                    dark.AddBeam(new Vector3(cx, S.ContactWireY + 0.3f, z), new Vector3(cx + stagger, S.ContactWireY + 0.02f, z), 0.025f, 0.025f, Vector3.up);
                }
            }

            // 吊架線、接觸線（之字形的偏位）和吊線（每 5 公尺一根）
            foreach (int s in Sides)
            {
                float cx = s * S.TrackCenterX;
                var points = new List<float> { -S.TrackHalfLength };
                points.AddRange(portals);
                points.Add(S.TrackHalfLength);
                for (int i = 0; i < points.Count - 1; i++)
                {
                    float za = points[i];
                    float zb = points[i + 1];
                    float xa = cx + Stagger(Mathf.Max(0, i - 1));
                    float xb = cx + Stagger(Mathf.Min(portals.Count - 1, i));
                    wires.AddBeam(new Vector3(xa, S.MessengerWireY, za), new Vector3(xb, S.MessengerWireY, zb), 0.014f, 0.014f, Vector3.up);
                    wires.AddBeam(new Vector3(xa, S.ContactWireY, za), new Vector3(xb, S.ContactWireY, zb), 0.013f, 0.013f, Vector3.up);
                    for (float dz = 5f; dz < zb - za - 1f; dz += 5f)
                    {
                        float t = dz / (zb - za);
                        float x = Mathf.Lerp(xa, xb, t);
                        wires.AddBox(new Vector3(x, (S.MessengerWireY + S.ContactWireY) / 2f, za + dz), new Vector3(0.006f, S.MessengerWireY - S.ContactWireY, 0.006f));
                    }
                }
            }
        }

        /// <summary>接觸線在第 p 組支撐點的左右偏位（±0.2 公尺交替，讓集電弓均勻磨耗；推估）。</summary>
        static float Stagger(int p) => p % 2 == 0 ? 0.2f : -0.2f;

        // ---- 軌道外側：圍牆、廣告看板 ----

        static void BuildBoundary(PlatformBatch batch, PlatformMaterials m)
        {
            const float wallX = 10.0f;
            const float wallTop = 0.6f;
            float length = S.TrackHalfLength * 2f;
            List<float> portals = PortalZs();
            int adIndex = 0;
            foreach (int s in Sides)
            {
                batch.Get("Boundary", m.BoundaryWall).AddBox(new Vector3(s * wallX, (S.FormationY + wallTop) / 2f, 0f), new Vector3(0.2f, wallTop - S.FormationY, length),
                    new Vector2(1f / 1.2f, 1f / 1.2f), PlatformMesh.Faces.NoBottom);
                // 圍牆上的鐵絲網（高 1.2 公尺，兩面都看得到）和每 3 公尺一根的柱子（只做車站附近 ±150 公尺）
                const float fenceH = 1.2f;
                foreach (int face in Sides)
                    batch.Get("Boundary", m.ChainLink).AddQuad(new Vector3(s * wallX + face * 0.004f, wallTop + fenceH / 2f, 0f), new Vector3(face, 0f, 0f), Vector3.up,
                        new Vector2(length, fenceH), new Rect(0f, 0f, length / 0.3f, fenceH / 0.3f));
                for (float z = -150f; z <= 150f; z += 3f)
                    batch.Get("Boundary", m.SteelDark).AddBox(new Vector3(s * wallX, wallTop + fenceH / 2f, z), new Vector3(0.05f, fenceH, 0.05f));
                batch.Get("Boundary", m.SteelDark).AddBox(new Vector3(s * wallX, wallTop + fenceH, 0f), new Vector3(0.04f, 0.04f, length));

                // 面向月台的燈箱廣告：在可走區段那一段，每 9 公尺一面（避開電車線柱和大廳的柱子，柱子才不會擋在看板前面）
                for (float z = -36f; z <= 36.01f; z += 9f)
                {
                    bool blocked = false;
                    foreach (float pz in portals) if (Mathf.Abs(pz - z) < 3.5f) blocked = true;
                    foreach (float cz in S.ConcourseSupportZs) if (Mathf.Abs(cz - z) < 2.4f) blocked = true;
                    if (blocked) continue;
                    const float w = 3.6f;
                    const float h = 1.3f;
                    const float bottom = 0.25f;
                    float faceX = s * (wallX - 0.1f - 0.16f);
                    batch.Get("Boundary", m.SteelDark).AddBox(new Vector3(s * (wallX - 0.1f - 0.08f), bottom + h / 2f, z), new Vector3(0.15f, h + 0.12f, w + 0.12f));
                    foreach (int post in Sides)
                        batch.Get("Boundary", m.SteelDark).AddBox(new Vector3(s * (wallX - 0.1f - 0.05f), (S.FormationY + bottom) / 2f, z + post * (w / 2f - 0.3f)),
                            new Vector3(0.08f, bottom - S.FormationY, 0.08f));
                    int design = (adIndex * 5 + (s > 0 ? 3 : 0)) % (PlatformTextures.AdColumns * PlatformTextures.AdRows);
                    adIndex++;
                    int col = design % PlatformTextures.AdColumns;
                    int row = design / PlatformTextures.AdColumns;
                    var uv = new Rect((float)col / PlatformTextures.AdColumns, (float)row / PlatformTextures.AdRows, 1f / PlatformTextures.AdColumns, 1f / PlatformTextures.AdRows);
                    batch.Get("Boundary", m.Ad).AddQuad(new Vector3(faceX - s * 0.002f, bottom + h / 2f, z), new Vector3(-s, 0f, 0f), Vector3.up, new Vector2(w, h), uv);
                }
            }
        }

        // ---- 出發號誌 ----

        /// <summary>
        /// 每條軌道在出發那一端（日本靠左行駛：1 號線往 +Z、2 號線往 -Z）的月台外一架號誌，
        /// 號誌機在軌道的左側，亮紅燈（還沒有列車要出發）。
        /// </summary>
        static void BuildSignals(PlatformBatch batch, PlatformMaterials m)
        {
            foreach (int s in Sides)
            {
                int direction = s < 0 ? 1 : -1;
                float z = direction * (S.BuiltHalfLength + 8f);
                float x = s * (S.TrackCenterX + 1.9f);
                batch.Get("Signals", m.SteelDark).AddCylinder(new Vector3(x, S.FormationY, z), new Vector3(x, 3.6f, z), 0.07f, 10);
                var head = new Vector3(x, 3.0f, z);
                batch.Get("Signals", m.Dark).AddBox(head, new Vector3(0.36f, 1.05f, 0.24f));
                for (int i = 0; i < 3; i++)
                {
                    var lamp = new Vector3(x, 3.33f - i * 0.32f, z - direction * 0.13f);
                    batch.Get("Signals", i == 0 ? m.SignalRed : m.SteelDark).AddCylinder(lamp, lamp - new Vector3(0f, 0f, direction * 0.02f), 0.09f, 14);
                    batch.Get("Signals", m.Dark).AddBox(lamp + new Vector3(0f, 0.1f, -direction * 0.08f), new Vector3(0.24f, 0.02f, 0.16f));
                }
            }
        }
    }
}
