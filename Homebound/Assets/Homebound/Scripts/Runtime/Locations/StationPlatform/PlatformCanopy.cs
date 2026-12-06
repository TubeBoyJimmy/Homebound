using UnityEngine;
using S = Homebound.Runtime.Locations.StationPlatformSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 雨棚：兩排 H 型鋼柱與門型橫樑（每 8 公尺一組；樓梯井旁邊的兩組沒有柱子，橫樑架在樓梯井的牆上）、桁條、浪板屋面、封簷板、三排 LED 燈具（發光材質），
    /// 以及吊在橫樑下的東西：圖示標誌（出口、樓梯、廁所、往月台兩側）、發車資訊板、時鐘、中性的站名牌、廣播喇叭，
    /// 還有貼在樓梯井外牆的路線圖。柱子有碰撞體（只放在 Solids，不擋準心以外的東西）。
    /// </summary>
    public static class PlatformCanopy
    {
        static readonly int[] Sides = { -1, 1 };

        public static void Build(PlatformBatch batch, Transform root, PlatformMaterials m)
        {
            Transform solids = root.Find("Solids");
            if (solids == null) solids = PlatformParts.Group(root, "Solids");
            BuildFrames(batch, solids, m);
            BuildRoof(batch, m);
            BuildFixtures(batch, m);
            BuildHanging(batch, root, m);
            BuildWallItems(batch, m);
        }

        /// <summary>這一組框架是不是在樓梯井的範圍裡（中間那段橫樑要斷開）。</summary>
        static bool InShaft(float z) => S.FrameInShaft(z);

        // ---- 柱、橫樑 ----

        static void BuildFrames(PlatformBatch batch, Transform solids, PlatformMaterials m)
        {
            PlatformMesh steel = batch.Get("Canopy", m.Steel);
            float beamY = S.BeamBottomY + S.BeamDepth / 2f;
            foreach (Vector3 column in S.ColumnPositions())
            {
                float x = column.x;
                float z = column.z;
                int s = x < 0f ? -1 : 1;
                steel.AddHBeam(new Vector3(x, 0f, z), new Vector3(x, S.BeamBottomY, z), S.ColumnSize, S.ColumnSize, S.ColumnFlangeThickness, S.ColumnWebThickness, Vector3.right);
                steel.AddBox(new Vector3(x, 0.012f, z), new Vector3(0.40f, 0.024f, 0.40f));
                PlatformParts.Solid(solids, "Column", new Vector3(x, S.BeamBottomY / 2f, z), new Vector3(S.ColumnSize, S.BeamBottomY, S.ColumnSize));
                // 斜撐：外側一定有；內側只有不在樓梯井旁邊的柱子才有
                steel.AddBeam(new Vector3(x + s * S.ColumnSize / 2f, 2.75f, z), new Vector3(x + s * 0.95f, S.BeamBottomY + 0.02f, z), 0.09f, 0.09f, Vector3.forward);
                if (!InShaft(z))
                    steel.AddBeam(new Vector3(x - s * S.ColumnSize / 2f, 2.75f, z), new Vector3(x - s * 0.95f, S.BeamBottomY + 0.02f, z), 0.09f, 0.09f, Vector3.forward);
            }
            for (int i = 0; i < S.FrameCount; i++)
            {
                float z = S.FrameZ(i);
                // 沒有柱子的框架（樓梯井旁邊）：橫樑架在樓梯井的牆上，下面一根斜撐撐到牆（和柱子外側的斜撐一樣）
                if (!S.FrameHasColumns(i))
                {
                    foreach (int s in Sides)
                    {
                        float wall = s * S.ShaftHalfWidth;
                        steel.AddBox(new Vector3(wall + s * 0.01f, 2.75f, z), new Vector3(0.02f, 0.24f, 0.18f));
                        steel.AddBeam(new Vector3(wall, 2.75f, z), new Vector3(wall + s * 0.825f, S.BeamBottomY + 0.02f, z), 0.09f, 0.09f, Vector3.forward);
                    }
                }
                // 橫樑（H 型鋼，腹板垂直）：樓梯井那兩組在樓梯井的兩側斷開
                if (InShaft(z))
                {
                    foreach (int s in Sides)
                    {
                        float inner = s * S.ShaftHalfWidth;
                        float outer = s * S.CanopyHalfWidth;
                        steel.AddHBeam(new Vector3(inner, beamY, z), new Vector3(outer, beamY, z), S.BeamDepth, 0.2f, 0.014f, 0.009f, Vector3.up);
                    }
                }
                else
                {
                    steel.AddHBeam(new Vector3(-S.CanopyHalfWidth, beamY, z), new Vector3(S.CanopyHalfWidth, beamY, z), S.BeamDepth, 0.2f, 0.014f, 0.009f, Vector3.up);
                }
            }
        }

        // ---- 桁條、屋面、封簷板 ----

        static readonly float[] PurlinXs = { 0f, -1.8f, 1.8f, -S.FixtureLineX, S.FixtureLineX, -4.85f, 4.85f };

        static void BuildRoof(PlatformBatch batch, PlatformMaterials m)
        {
            PlatformMesh steel = batch.Get("Canopy", m.Steel);
            float half = S.CanopyHalfLength;
            float purlinY = S.BeamBottomY + S.BeamDepth + S.PurlinDepth / 2f;
            foreach (float x in PurlinXs)
            {
                if (Mathf.Abs(x) < S.ShaftHalfWidth)
                {
                    steel.AddBox(new Vector3(x, purlinY, (-half + S.StairFootZ) / 2f), new Vector3(0.1f, S.PurlinDepth, S.StairFootZ + half));
                    steel.AddBox(new Vector3(x, purlinY, (S.ShaftEndZ + half) / 2f), new Vector3(0.1f, S.PurlinDepth, half - S.ShaftEndZ));
                }
                else
                {
                    steel.AddBox(new Vector3(x, purlinY, 0f), new Vector3(0.1f, S.PurlinDepth, half * 2f));
                }
            }

            // 浪板屋面（底面朝下看得到浪板的條紋，一個波 0.2 公尺）
            PlatformMesh deck = batch.Get("Canopy", m.Deck);
            float deckY = S.DeckUnderY + S.DeckThickness / 2f;
            var uv = new Vector2(5f, 5f);
            foreach (int s in Sides)
            {
                float x0 = s * S.ShaftHalfWidth;
                float x1 = s * S.CanopyHalfWidth;
                deck.AddBox(new Vector3((x0 + x1) / 2f, deckY, 0f), new Vector3(Mathf.Abs(x1 - x0), S.DeckThickness, half * 2f), uv);
            }
            // 樓梯井的斜屋頂高出雨棚之前，中間這一段還是雨棚的屋面
            float shaftRoofEmerges = S.ShaftRoofEmergesZ;
            deck.AddBox(new Vector3(0f, deckY, (-half + shaftRoofEmerges) / 2f), new Vector3(S.ShaftHalfWidth * 2f, S.DeckThickness, shaftRoofEmerges + half), uv);
            deck.AddBox(new Vector3(0f, deckY, (S.ShaftEndZ + half) / 2f), new Vector3(S.ShaftHalfWidth * 2f, S.DeckThickness, half - S.ShaftEndZ), uv);

            // 封簷板：兩側和兩端
            float fasciaY = (S.FasciaBottomY + S.FasciaTopY) / 2f;
            float fasciaH = S.FasciaTopY - S.FasciaBottomY;
            foreach (int s in Sides)
            {
                steel.AddBox(new Vector3(s * (S.CanopyHalfWidth - 0.015f), fasciaY, 0f), new Vector3(0.03f, fasciaH, half * 2f));
                steel.AddBox(new Vector3(0f, fasciaY, s * (half - 0.015f)), new Vector3(S.CanopyHalfWidth * 2f, fasciaH, 0.03f));
            }
        }

        // ---- 燈具 ----

        /// <summary>燈具排的 x：兩側在乘車區上方，中央一排。</summary>
        public static readonly float[] FixtureXs = { -S.FixtureLineX, 0f, S.FixtureLineX };

        static void BuildFixtures(PlatformBatch batch, PlatformMaterials m)
        {
            PlatformMesh housing = batch.Get("Canopy", m.Steel);
            PlatformMesh led = batch.Get("Canopy", m.Led);
            float top = S.BeamBottomY + S.BeamDepth;
            for (int i = 0; i < S.FrameCount - 1; i++)
            {
                float bayCenter = (S.FrameZ(i) + S.FrameZ(i + 1)) / 2f;
                for (int k = 0; k < 4; k++)
                {
                    float z = bayCenter + (k - 1.5f) * S.FixturePitch;
                    foreach (float x in FixtureXs)
                    {
                        bool overShaft = Mathf.Abs(x) < S.ShaftHalfWidth
                            && z + S.FixtureLength / 2f > S.StairFootZ - 0.1f && z - S.FixtureLength / 2f < S.ShaftEndZ + 0.1f;
                        if (overShaft) continue;
                        housing.AddBox(new Vector3(x, top - 0.035f, z), new Vector3(0.14f, 0.07f, S.FixtureLength));
                        led.AddBox(new Vector3(x, top - 0.077f, z), new Vector3(0.10f, 0.014f, S.FixtureLength - 0.05f));
                    }
                }
            }
        }

        // ---- 吊在橫樑下的東西 ----

        static void BuildHanging(PlatformBatch batch, Transform root, PlatformMaterials m)
        {
            float bottom = S.HangingBottomY;
            // 圖示標誌：面向 -Z 那一面給往樓梯走的人看（從 -Z 端走過來），背面給剛下樓梯的人看（往月台兩側）
            HangingSign(batch, m, new Vector3(0f, bottom, -20f), m.SignExitStairs, m.SignTrains);
            HangingSign(batch, m, new Vector3(0f, bottom, -28f), m.SignToilet, m.SignTrains);
            HangingSign(batch, m, new Vector3(0f, bottom, 20f), m.SignTrains, m.SignExitStairs);

            // 發車資訊板（每條軌道一面，在乘車區上方、樓梯口前面那組框架）和中間的時鐘
            float boardZ = S.FrameZ(3);
            foreach (int s in Sides) DepartureBoard(batch, m, new Vector3(s * 3.3f, bottom, boardZ));
            BuildClock(batch, root, m, new Vector3(0f, bottom + 0.31f, boardZ));

            // 中性的站名牌（不寫站名）：吊在乘車區外緣，面向軌道和月台兩面
            foreach (float z in new[] { S.FrameZ(2), S.FrameZ(7) })
                foreach (int s in Sides)
                    StationNameBoard(batch, m, new Vector3(s * 4.5f, bottom, z), s);

            // 廣播喇叭：隔一組框架一對，掛在橫樑下、朝外往下
            for (int i = 0; i < S.FrameCount; i += 2)
            {
                float z = S.FrameZ(i);
                if (InShaft(z)) continue;
                foreach (int s in Sides)
                {
                    var p = new Vector3(s * 1.1f, S.BeamBottomY - 0.2f, z + 0.15f);
                    batch.Get("Hanging", m.SteelDark).AddBox(p + new Vector3(0f, 0.12f, 0f), new Vector3(0.03f, 0.2f, 0.03f));
                    batch.Get("Hanging", m.Dark).AddBox(p, new Vector3(0.24f, 0.16f, 0.15f), Quaternion.LookRotation(new Vector3(s, -0.6f, 0f)));
                }
            }
        }

        /// <summary>雙面的吊掛標誌：燈箱外殼和兩面發光的圖示（一面 1.6 × 0.4 公尺）。</summary>
        static void HangingSign(PlatformBatch batch, PlatformMaterials m, Vector3 bottomCenter, Material faceMinusZ, Material facePlusZ)
        {
            const float w = 1.7f;
            const float h = 0.48f;
            const float d = 0.12f;
            Vector3 c = bottomCenter + new Vector3(0f, h / 2f, 0f);
            batch.Get("Hanging", m.SteelDark).AddBox(c, new Vector3(w, h, d));
            batch.Get("Hanging", faceMinusZ).AddQuad(c + new Vector3(0f, 0f, -d / 2f - 0.002f), Vector3.back, Vector3.up, new Vector2(1.6f, 0.4f), new Rect(0f, 0f, 1f, 1f));
            batch.Get("Hanging", facePlusZ).AddQuad(c + new Vector3(0f, 0f, d / 2f + 0.002f), Vector3.forward, Vector3.up, new Vector2(1.6f, 0.4f), new Rect(0f, 0f, 1f, 1f));
            Hangers(batch, m, c + new Vector3(0f, h / 2f, 0f), 0.6f);
        }

        static void DepartureBoard(PlatformBatch batch, PlatformMaterials m, Vector3 bottomCenter)
        {
            const float w = 1.9f;
            const float h = 0.55f;
            const float d = 0.14f;
            Vector3 c = bottomCenter + new Vector3(0f, h / 2f, 0f);
            batch.Get("Hanging", m.Dark).AddBox(c, new Vector3(w, h, d));
            foreach (int f in Sides)
                batch.Get("Hanging", m.Board).AddQuad(c + new Vector3(0f, 0f, f * (d / 2f + 0.002f)), new Vector3(0f, 0f, f), Vector3.up, new Vector2(1.8f, 0.45f), new Rect(0f, 0f, 1f, 1f));
            Hangers(batch, m, c + new Vector3(0f, h / 2f, 0f), 0.7f);
        }

        static void StationNameBoard(PlatformBatch batch, PlatformMaterials m, Vector3 bottomCenter, int side)
        {
            const float w = 1.7f;
            const float h = 0.5f;
            const float d = 0.1f;
            Vector3 c = bottomCenter + new Vector3(0f, h / 2f, 0f);
            batch.Get("Hanging", m.Steel).AddBox(c, new Vector3(d, h, w));
            foreach (int f in Sides)
                batch.Get("Hanging", m.StationName).AddQuad(c + new Vector3(f * (d / 2f + 0.002f), 0f, 0f), new Vector3(f, 0f, 0f), Vector3.up, new Vector2(1.6f, 0.42f), new Rect(0f, 0f, 1f, 1f));
            foreach (int f in Sides)
                batch.Get("Hanging", m.SteelDark).AddCylinder(c + new Vector3(0f, h / 2f, f * 0.6f), new Vector3(c.x, S.BeamBottomY, c.z + f * 0.6f), 0.012f, 6, caps: false);
        }

        /// <summary>從吊掛物的頂端到橫樑下緣的兩根吊桿。</summary>
        static void Hangers(PlatformBatch batch, PlatformMaterials m, Vector3 topCenter, float spread)
        {
            foreach (int f in Sides)
            {
                var a = topCenter + new Vector3(f * spread, 0f, 0f);
                batch.Get("Hanging", m.SteelDark).AddCylinder(a, new Vector3(a.x, S.BeamBottomY, a.z), 0.012f, 6, caps: false);
            }
        }

        /// <summary>雙面的時鐘：外殼、兩面鐘面（鏤空的圓），每面一組時針和分針（獨立物件，由 <see cref="StationClock"/> 轉動）。</summary>
        static void BuildClock(PlatformBatch batch, Transform root, PlatformMaterials m, Vector3 center)
        {
            const float radius = 0.31f;
            const float depth = 0.1f;
            batch.Get("Hanging", m.SteelDark).AddCylinder(center - new Vector3(0f, 0f, depth / 2f), center + new Vector3(0f, 0f, depth / 2f), radius, 32);
            var go = new GameObject("StationClock");
            go.transform.SetParent(root, false);
            go.transform.localPosition = center;
            var clock = go.AddComponent<StationClock>();
            foreach (int f in Sides)
            {
                batch.Get("Hanging", m.ClockFace).AddQuad(center + new Vector3(0f, 0f, f * (depth / 2f + 0.002f)), new Vector3(0f, 0f, f), Vector3.up,
                    new Vector2(radius * 2f - 0.02f, radius * 2f - 0.02f), new Rect(0f, 0f, 1f, 1f));
                Transform hour = Hand(go.transform, m, "HourHand", f, depth / 2f + 0.008f, 0.15f, 0.026f);
                Transform minute = Hand(go.transform, m, "MinuteHand", f, depth / 2f + 0.014f, 0.24f, 0.018f);
                clock.AddFace(hour, minute, f);
            }
            clock.Apply();
            Hangers(batch, m, center + new Vector3(0f, radius, 0f), 0.2f);
        }

        static Transform Hand(Transform clock, PlatformMaterials m, string name, int face, float offset, float length, float width)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(clock, false);
            pivot.localPosition = new Vector3(0f, 0f, face * offset);
            PlatformParts.Box(pivot, name + "Bar", new Vector3(0f, length / 2f - 0.03f, 0f), new Vector3(width, length, 0.004f), Quaternion.identity, m.Dark, collider: false);
            return pivot;
        }

        // ---- 樓梯井外牆上的路線圖 ----

        static void BuildWallItems(PlatformBatch batch, PlatformMaterials m)
        {
            // 樓梯井的後牆（面向 +Z 那一半的月台）：路線圖和一面燈箱廣告，不然是一整片空牆
            float backZ = S.ShaftEndZ + 0.025f;
            var map = new Vector3(-1.1f, 1.55f, backZ);
            batch.Get("Hanging", m.SteelDark).AddBox(map - new Vector3(0f, 0f, 0.01f), new Vector3(1.48f, 0.78f, 0.03f));
            batch.Get("Hanging", m.RouteMap).AddQuad(map + new Vector3(0f, 0f, 0.007f), Vector3.forward, Vector3.up, new Vector2(1.4f, 0.7f), new Rect(0f, 0f, 1f, 1f));
            var ad = new Vector3(1.15f, 1.55f, backZ);
            batch.Get("Hanging", m.SteelDark).AddBox(ad - new Vector3(0f, 0f, 0.01f), new Vector3(1.98f, 0.8f, 0.03f));
            var cell = new Rect(1f / PlatformTextures.AdColumns, 2f / PlatformTextures.AdRows, 1f / PlatformTextures.AdColumns, 1f / PlatformTextures.AdRows);
            batch.Get("Hanging", m.Ad).AddQuad(ad + new Vector3(0f, 0f, 0.007f), Vector3.forward, Vector3.up, new Vector2(1.9f, 0.72f), cell);

            foreach (int s in Sides)
            {
                var c = new Vector3(s * (S.ShaftHalfWidth + 0.025f), 1.55f, 0.5f);
                batch.Get("Hanging", m.SteelDark).AddBox(c - new Vector3(s * 0.01f, 0f, 0f), new Vector3(0.03f, 0.78f, 1.48f));
                batch.Get("Hanging", m.RouteMap).AddQuad(c + new Vector3(s * 0.007f, 0f, 0f), new Vector3(s, 0f, 0f), Vector3.up, new Vector2(1.4f, 0.7f), new Rect(0f, 0f, 1f, 1f));
            }
        }
    }
}
