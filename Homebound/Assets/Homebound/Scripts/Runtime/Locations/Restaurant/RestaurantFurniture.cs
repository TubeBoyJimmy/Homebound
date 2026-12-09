using System.Collections.Generic;
using UnityEngine;
using Homebound.Runtime.Interactables;
using S = Homebound.Runtime.Locations.RestaurantSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 餐廳的桌椅：她那張靠隔牆的長椅、東牆的沙發座、7 張桌子、11 張木頭餐椅，以及 18 個座位（SeatSpot）。
    /// 外觀合併進網格（<see cref="ApartmentParts"/>）；每個座墊是自己的物件（SeatSpot 用自己的縮放算座面高度，也要有碰撞體讓準心對得到）。
    /// 碰撞體：長椅和沙發座的底座、靠背；桌子的桌板、桌腳、桌框（照實際的形狀：座位前方只有桌板，膝蓋上方是空的）；椅子的椅背。
    /// 長椅、沙發座的前面封到地板（前板比座墊前緣往後 1.2 公分）；椅子的前腳和橫桿比座面前緣往後縮——座墊前緣的下面沒有更突出的東西。
    /// </summary>
    public static class RestaurantFurniture
    {
        /// <summary>座墊之間的縫（看得出一格一格）。</summary>
        const float Seam = 0.008f;
        /// <summary>椅背往後仰的角度（度）。</summary>
        const float ChairBackTilt = 8f;
        /// <summary>長椅的背板、底座離牆多遠：在牆板（0.018）和牆板的上緣木條（0.03）前面，不會和牆的外觀重疊。</summary>
        const float BackBoardFromWall = 0.035f;
        const float BaseFromWall = 0.02f;

        public static string BenchBackName(S.Footprint bench) => bench.Name + "的靠背";

        public static void Build(ApartmentParts parts, RestaurantMaterials m, Transform seats, Transform solids)
        {
            // 她的長椅：沿著隔牆（客席那一面），從西牆往東；開放的那一端（走道）有側板
            Bench(parts, m, seats, solids, RestaurantShell.Pass, S.DateBench, S.DateBench.XMin, S.DateBench.XMax,
                S.DateBenchBackTop, panelAtFrom: false, panelAtTo: true);
            // 東牆的沙發座：兩端都有側板
            S.Footprint sofa = S.Sofa;
            Bench(parts, m, seats, solids, RestaurantShell.East, sofa, sofa.ZMin, sofa.ZMax, S.SofaBackTop, panelAtFrom: true, panelAtTo: true);

            foreach (S.Table t in S.Tables) BuildTable(parts, m, solids, t);
            foreach (S.Seat seat in S.Seats)
                if (seat.Kind == S.SeatKind.Chair) BuildChair(parts, m, seats, solids, seat);
        }

        // ---- 長椅、沙發座 ----

        /// <summary>
        /// 一段靠牆的長椅：深色的踢腳（往內縮）、封到地板的前板、皮面的座墊（有座位的那幾格是 SeatSpot，其餘是合併的外觀）、
        /// 一格一格的靠背墊、上緣的木條；開放的那一端有側板。run 是那面牆的座標（along 沿著牆、outward 往室內）。
        /// </summary>
        static void Bench(ApartmentParts parts, RestaurantMaterials m, Transform seats, Transform solids, CafeRun run, S.Footprint f,
            float from, float to, float top, bool panelAtFrom, bool panelAtTo)
        {
            const float depth = S.BenchDepth;
            const float back = S.BenchBackThickness;
            const float seatTop = S.SeatHeight;
            const float seatBottom = seatTop - S.BenchCushionThickness;
            const float front = depth - S.BenchFrontPanelSetback;
            float padFrom = panelAtFrom ? from + S.BenchEndPanel : from;
            float padTo = panelAtTo ? to - S.BenchEndPanel : to;

            // 踢腳（往內縮 3 公分、高 5 公分）和封到地板的前板
            run.Box(parts, m.Dark, from, to, BaseFromWall, front - S.BenchToeKickRecess, 0f, S.BenchToeKickHeight);
            run.Box(parts, m.BenchWood, from, to, BaseFromWall, front, S.BenchToeKickHeight, seatBottom);
            // 前板上的一條飾線
            run.Box(parts, m.Beam, padFrom, padTo, front, front + 0.004f, seatBottom - 0.06f, seatBottom - 0.045f);
            // 靠背：背板、上緣的木條
            run.Box(parts, m.BenchWood, from, to, BackBoardFromWall, 0.06f, seatBottom, top - 0.025f);
            run.Box(parts, m.BenchWood, from, to, BackBoardFromWall, back + 0.012f, top - 0.025f, top);
            if (panelAtFrom) run.Box(parts, m.BenchWood, from, from + S.BenchEndPanel, BaseFromWall, depth, 0f, 0.64f);
            if (panelAtTo) run.Box(parts, m.BenchWood, to - S.BenchEndPanel, to, BaseFromWall, depth, 0f, 0.64f);

            // 這一段上的座位（沿著牆排序）
            var cells = new List<S.Seat>();
            foreach (S.Seat seat in S.Seats)
                if (seat.Kind == S.SeatKind.Bench && f.Area.Contains(new Vector2(seat.Center.x, seat.Center.z))) cells.Add(seat);
            cells.Sort((a, b) => run.AlongOf(a.Center).CompareTo(run.AlongOf(b.Center)));

            const float half = S.BenchCellWidth / 2f;
            float cursor = padFrom;
            foreach (S.Seat seat in cells)
            {
                float c = run.AlongOf(seat.Center);
                PlainStretch(parts, m, run, cursor, c - half, seatBottom, seatTop, top);
                BackPad(parts, m, run, c - half, c + half, seatTop, top);
                GameObject cushion = ApartmentParts.Object3D(seats, seat.Name, CarMeshes.Cube, seat.CushionCenter,
                    new Vector3(S.BenchCellWidth - Seam, S.BenchCushionThickness, S.BenchCushionDepth),
                    Quaternion.LookRotation(seat.Facing, Vector3.up), m.Leather);
                cushion.AddComponent<BoxCollider>();
                cushion.AddComponent<SeatSpot>().Configure(seat.StandOffset, seat.HipsBackOffset, seat.StandSideOffset);
                cursor = c + half;
            }
            PlainStretch(parts, m, run, cursor, padTo, seatBottom, seatTop, top);

            // 碰撞體：底座（封到地板）和靠背；不包住座墊（不然準心對不到座位）
            run.Solid(solids, f.Name, from, to, 0f, depth, 0f, seatBottom);
            run.Solid(solids, BenchBackName(f), from, to, 0f, back, seatBottom, top);
        }

        /// <summary>沒有座位的那一段：座墊和靠背墊（太長就切成幾格；太短就是木頭的框）。</summary>
        static void PlainStretch(ApartmentParts parts, RestaurantMaterials m, CafeRun run, float a0, float a1, float seatBottom, float seatTop, float top)
        {
            float length = a1 - a0;
            if (length < 0.005f) return;
            if (length < 0.10f)
            {
                run.Box(parts, m.BenchWood, a0, a1, S.BenchBackThickness, S.BenchDepth, seatBottom, seatTop - 0.01f);
                run.Box(parts, m.BenchWood, a0, a1, 0.06f, S.BenchBackThickness, seatTop, top - 0.03f);
                return;
            }
            int pieces = Mathf.Max(1, Mathf.RoundToInt(length / S.BenchCellWidth));
            float step = length / pieces;
            for (int i = 0; i < pieces; i++)
            {
                float p0 = a0 + i * step, p1 = p0 + step;
                run.Box(parts, m.Leather, p0 + Seam / 2f, p1 - Seam / 2f, S.BenchBackThickness, S.BenchDepth, seatBottom, seatTop);
                BackPad(parts, m, run, p0, p1, seatTop, top);
            }
        }

        /// <summary>一格靠背墊（皮面，稍微往後仰；上下兩段，中間一條縫）。</summary>
        static void BackPad(ApartmentParts parts, RestaurantMaterials m, CafeRun run, float a0, float a1, float seatTop, float top)
        {
            if (a1 - a0 < 0.03f) return;
            Quaternion facing = Quaternion.LookRotation(run.Outward, Vector3.up) * Quaternion.Euler(-5f, 0f, 0f);
            float y0 = seatTop + 0.02f, y1 = top - 0.03f;
            float split = Mathf.Lerp(y0, y1, 0.52f);
            foreach ((float b0, float b1) in new[] { (y0, split - Seam / 2f), (split + Seam / 2f, y1) })
            {
                Vector3 center = run.Center(a0 + Seam / 2f, a1 - Seam / 2f, 0.06f, S.BenchBackThickness, b0, b1);
                var size = new Vector3(a1 - a0 - Seam, b1 - b0, S.BenchBackThickness - 0.06f);
                parts.Box(m.Leather, center + run.Outward * 0.006f, size, facing);
            }
        }

        // ---- 桌子 ----

        /// <summary>
        /// 一張桌子：木頭的桌板（厚 3.5 公分，下緣 0.685）、四支方腳；桌框只裝在沒有座位的兩側（座位前方只有桌板，大腿上方淨空 0.225）。
        /// 碰撞體照實際的形狀：桌板（名字就是桌子的名字）、桌腳、桌框。
        /// </summary>
        static void BuildTable(ApartmentParts parts, RestaurantMaterials m, Transform solids, S.Table t)
        {
            Vector3 c = t.Center;
            const float top = S.TableHeight;
            const float under = S.TableUnderside;
            var topCenter = new Vector3(c.x, top - S.TableTopThickness / 2f, c.z);
            var topSize = new Vector3(t.SizeX, S.TableTopThickness, t.SizeZ);
            parts.Box(m.TableTop, topCenter, topSize);
            // 桌板邊緣下方一圈稍微內縮的深色線（看起來比較厚實）
            parts.Box(m.TableWood, new Vector3(c.x, under + 0.004f, c.z), new Vector3(t.SizeX - 0.012f, 0.008f, t.SizeZ - 0.012f));
            ApartmentParts.Solid(solids, t.Name, topCenter, topSize);

            foreach (Vector3 leg in t.LegCenters)
            {
                var center = new Vector3(leg.x, under / 2f, leg.z);
                var size = new Vector3(S.TableLegSize, under, S.TableLegSize);
                parts.Box(m.TableWood, center, size);
                // 桌腳底下的腳套（深色）
                parts.Box(m.Dark, new Vector3(leg.x, 0.008f, leg.z), new Vector3(S.TableLegSize + 0.004f, 0.016f, S.TableLegSize + 0.004f));
                ApartmentParts.Solid(solids, t.LegName, center, size);
            }

            float dx = t.SizeX / 2f - S.TableLegInset - S.TableLegSize / 2f;
            float dz = t.SizeZ / 2f - S.TableLegInset - S.TableLegSize / 2f;
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 center;
                Vector3 size;
                if (t.SeatsAlongX)
                {
                    // 座位在東西兩側：桌框沿著 X、在南北兩端
                    center = new Vector3(c.x, under - S.TableApronHeight / 2f, c.z + s * dz);
                    size = new Vector3(2f * dx - S.TableLegSize, S.TableApronHeight, S.TableApronThickness);
                }
                else
                {
                    // 座位在南北兩側：桌框沿著 Z、在東西兩側
                    center = new Vector3(c.x + s * dx, under - S.TableApronHeight / 2f, c.z);
                    size = new Vector3(S.TableApronThickness, S.TableApronHeight, 2f * dz - S.TableLegSize);
                }
                parts.Box(m.TableWood, center, size);
                ApartmentParts.Solid(solids, t.ApronName, center, size);
            }
        }

        // ---- 椅子 ----

        /// <summary>
        /// 木頭的餐椅：四支腳（前腳比座面前緣往後縮 3 公分）、座面下的橫木、腳之間的 H 形橫桿、往後仰的椅背（兩支立柱、上緣的弧形橫木、兩片橫板），
        /// 座面是酒紅色的布面（SeatSpot，forward 朝桌子）。椅背有碰撞體，站在椅子後面時準心不會穿過椅背。
        /// </summary>
        static void BuildChair(ApartmentParts parts, RestaurantMaterials m, Transform seats, Transform solids, S.Seat seat)
        {
            Vector3 c = seat.Center;
            Vector3 forward = seat.Facing;
            Vector3 right = seat.Right;
            Quaternion facing = Quaternion.LookRotation(forward, Vector3.up);
            const float seatTop = S.SeatHeight;
            const float seatBottom = seatTop - S.ChairSeatThickness;
            const float leg = 0.034f;
            const float halfW = S.ChairSeatWidth / 2f - leg / 2f - 0.012f;
            const float frontZ = S.ChairSeatDepth / 2f - leg / 2f - S.ChairFrontLegSetback;
            const float backZ = -S.ChairSeatDepth / 2f + leg / 2f;

            // 前腳、座面下的橫木（前、後、左右）
            foreach (float s in new[] { -1f, 1f })
                parts.Box(m.ChairWood, c + right * (s * halfW) + forward * frontZ + Vector3.up * (seatBottom / 2f), new Vector3(leg, seatBottom, leg), facing);
            parts.Box(m.ChairWood, c + forward * frontZ + Vector3.up * (seatBottom - 0.03f), new Vector3(2f * halfW, 0.05f, 0.02f), facing);
            parts.Box(m.ChairWood, c + forward * backZ + Vector3.up * (seatBottom - 0.03f), new Vector3(2f * halfW, 0.05f, 0.02f), facing);
            foreach (float s in new[] { -1f, 1f })
                parts.Box(m.ChairWood, c + right * (s * halfW) + forward * ((frontZ + backZ) / 2f) + Vector3.up * (seatBottom - 0.03f),
                    new Vector3(0.02f, 0.05f, frontZ - backZ), facing);
            // 座面底下的木框（座墊四周露出一圈木頭）
            parts.Box(m.ChairWood, c + Vector3.up * (seatBottom - 0.004f), new Vector3(S.ChairSeatWidth - 0.006f, 0.008f, S.ChairSeatDepth - 0.006f), facing);
            // 腳之間的橫桿（離地 15 公分，H 形）
            foreach (float s in new[] { -1f, 1f })
                parts.Box(m.ChairWood, c + right * (s * halfW) + forward * ((frontZ + backZ) / 2f) + Vector3.up * 0.15f,
                    new Vector3(0.018f, 0.018f, frontZ - backZ), facing);
            parts.Box(m.ChairWood, c + forward * ((frontZ + backZ) / 2f) + Vector3.up * 0.15f, new Vector3(2f * halfW, 0.018f, 0.018f), facing);

            // 後腳往上延伸成椅背的立柱：座面以上往後仰
            Quaternion lean = facing * Quaternion.Euler(-ChairBackTilt, 0f, 0f);
            float postLength = (S.ChairBackTop - seatBottom) / Mathf.Cos(ChairBackTilt * Mathf.Deg2Rad);
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 foot = c + right * (s * halfW) + forward * backZ;
                parts.Box(m.ChairWood, foot + Vector3.up * (seatBottom / 2f), new Vector3(leg, seatBottom, leg), facing);
                Vector3 hinge = foot + Vector3.up * seatBottom;
                parts.Box(m.ChairWood, hinge + lean * new Vector3(0f, postLength / 2f, 0f), new Vector3(leg, postLength, leg * 0.8f), lean);
            }
            // 椅背：上緣的橫木（比較寬、稍微往後彎：用兩段）、中間兩片橫板
            Vector3 backBase = c + forward * backZ + Vector3.up * seatBottom;
            parts.Box(m.ChairWood, backBase + lean * new Vector3(0f, postLength - 0.05f, -0.004f), new Vector3(2f * halfW + leg, 0.09f, 0.022f), lean);
            parts.Box(m.ChairWood, backBase + lean * new Vector3(0f, postLength - 0.19f, 0f), new Vector3(2f * halfW - leg, 0.045f, 0.016f), lean);
            parts.Box(m.ChairWood, backBase + lean * new Vector3(0f, postLength - 0.29f, 0f), new Vector3(2f * halfW - leg, 0.045f, 0.016f), lean);

            // 座面（SeatSpot）：物件的 forward 是面向的方向，縮放的 y 是座面的厚度
            GameObject cushion = ApartmentParts.Object3D(seats, seat.Name, CarMeshes.Cube, seat.CushionCenter,
                new Vector3(S.ChairSeatWidth, S.ChairSeatThickness, S.ChairSeatDepth), facing, m.ChairSeat);
            cushion.AddComponent<BoxCollider>();
            cushion.AddComponent<SeatSpot>().Configure(seat.StandOffset, seat.HipsBackOffset, seat.StandSideOffset);

            // 碰撞體只有椅背（座面是 SeatSpot 自己的碰撞體；腳很細，不擋準心）
            float backCenter = backZ - (S.ChairBackTop - seatTop) * Mathf.Tan(ChairBackTilt * Mathf.Deg2Rad) / 2f - 0.01f;
            ApartmentParts.Solid(solids, S.ChairBackName, c + forward * backCenter + Vector3.up * ((seatTop + S.ChairBackTop) / 2f),
                new Vector3(S.ChairWidth, S.ChairBackTop - seatTop, 0.07f), facing);
        }
    }
}
