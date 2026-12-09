using System.Collections.Generic;
using UnityEngine;
using Homebound.Runtime.Interactables;
using S = Homebound.Runtime.Locations.CafeSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 咖啡廳的桌椅：三段靠牆的長沙發（卡座）、8 張兩人桌、8 張木頭椅子，以及 16 個座位（SeatSpot）。
    /// 外觀合併進網格（<see cref="ApartmentParts"/>）；每個座墊是自己的物件（SeatSpot 用自己的縮放算座面高度，也要有碰撞體讓準心對得到）；
    /// 家具的本體另外有不可見的碰撞體，名字和 <see cref="CafeSpec.Footprint"/> 一致。
    /// 卡座的前面是封住的：底座從地板做到座墊底下（像電車長椅的前板），碰撞體也是實心的。
    /// </summary>
    public static class CafeFurniture
    {
        /// <summary>座墊之間的縫（看得出一格一格）。</summary>
        const float Seam = 0.008f;
        /// <summary>椅背往後仰的角度（度）。</summary>
        const float ChairBackTilt = 8f;

        public static void Build(ApartmentParts parts, CafeMaterials m, Transform seats, Transform solids)
        {
            // 卡座的座標：along 是沿著牆的方向、outward 是離牆多遠
            var west = new CafeRun(new Vector3(-S.HalfWidth, 0f, 0f), Vector3.forward, Vector3.right);
            var east = new CafeRun(new Vector3(S.HalfWidth, 0f, 0f), Vector3.forward, Vector3.left);
            var north = new CafeRun(new Vector3(0f, 0f, S.Depth), Vector3.right, Vector3.back);
            BuildBanquette(parts, m, seats, solids, west, S.WestBanquette, S.WestBanquette.ZMin, S.WestBanquette.ZMax, panelAtMin: false, panelAtMax: false);
            BuildBanquette(parts, m, seats, solids, east, S.EastBanquette, S.EastBanquette.ZMin, S.EastBanquette.ZMax, panelAtMin: false, panelAtMax: true);
            BuildBanquette(parts, m, seats, solids, north, S.DateBanquette, S.DateBanquette.XMin, S.DateBanquette.XMax, panelAtMin: false, panelAtMax: true);

            foreach (S.TableSet t in S.Tables) BuildTable(parts, m, solids, t);
            foreach (S.Seat seat in S.Seats)
                if (seat.Kind == S.SeatKind.Chair) BuildChair(parts, m, seats, solids, seat);
        }

        // ---- 卡座 ----

        /// <summary>
        /// 一段卡座：深色的踢腳、封到地板的木頭底座、皮面的座墊（有座位的那幾格是 SeatSpot，其餘是合併的外觀）、
        /// 一格一格的靠背墊、上緣的木條；開放的那一端有側板。
        /// </summary>
        static void BuildBanquette(ApartmentParts parts, CafeMaterials m, Transform seats, Transform solids, CafeRun run, S.Footprint f,
            float from, float to, bool panelAtMin, bool panelAtMax)
        {
            const float depth = S.BanquetteDepth;
            const float back = S.BanquetteBackThickness;
            const float seatTop = S.BanquetteSeatHeight;
            const float seatBottom = seatTop - S.BanquetteCushionThickness;
            const float top = S.BanquetteBackTop;
            float padFrom = panelAtMin ? from + S.BanquetteEndPanel : from;
            float padTo = panelAtMax ? to - S.BanquetteEndPanel : to;

            // 踢腳（退 3 公分）和封到地板的底座（前板）
            run.Box(parts, m.Dark, from, to, 0f, depth - 0.03f, 0f, 0.05f);
            run.Box(parts, m.BoothWood, from, to, 0f, depth - 0.012f, 0.05f, seatBottom);
            // 靠背：貼牆的木板、上緣的木條
            run.Box(parts, m.BoothWood, from, to, 0f, 0.03f, seatBottom, top - 0.02f);
            run.Box(parts, m.BoothWood, from, to, 0f, back + 0.012f, top - 0.02f, top);
            if (panelAtMin) run.Box(parts, m.BoothWood, from, from + S.BanquetteEndPanel, 0f, depth, 0f, 0.64f);
            if (panelAtMax) run.Box(parts, m.BoothWood, to - S.BanquetteEndPanel, to, 0f, depth, 0f, 0.64f);

            // 這一段卡座上的座位（沿著牆排序）
            var cells = new List<S.Seat>();
            foreach (S.Seat seat in S.Seats)
                if (seat.Kind == S.SeatKind.Banquette && f.Area.Contains(new Vector2(seat.Center.x, seat.Center.z))) cells.Add(seat);
            cells.Sort((a, b) => run.AlongOf(a.Center).CompareTo(run.AlongOf(b.Center)));

            // 座墊、靠背墊：依座位切成一格一格；座位之間的那幾段也是墊子，只是沒有 SeatSpot
            const float half = S.BanquetteCellWidth / 2f;
            float cursor = padFrom;
            foreach (S.Seat seat in cells)
            {
                float c = run.AlongOf(seat.Center);
                PlainStretch(parts, m, run, cursor, c - half, seatBottom, seatTop, top);
                BackPad(parts, m, run, c - half, c + half, seatTop, top);
                GameObject cushion = ApartmentParts.Object3D(seats, seat.Name, CarMeshes.Cube, seat.CushionCenter,
                    new Vector3(S.BanquetteCellWidth - Seam, S.BanquetteCushionThickness, S.BanquetteCushionDepth),
                    Quaternion.LookRotation(seat.Facing, Vector3.up), m.Leather);
                cushion.AddComponent<BoxCollider>();
                cushion.AddComponent<SeatSpot>().Configure(seat.StandOffset, seat.HipsBackOffset, seat.StandSideOffset);
                cursor = c + half;
            }
            PlainStretch(parts, m, run, cursor, padTo, seatBottom, seatTop, top);

            // 碰撞體：底座（封到地板）和靠背；不包住座墊（不然準心對不到座位）
            run.Solid(solids, f.Name, from, to, 0f, depth, 0f, seatBottom);
            run.Solid(solids, BanquetteBackName(f), from, to, 0f, back, seatBottom, top);
        }

        /// <summary>卡座靠背碰撞體的名字（測試用）。</summary>
        public static string BanquetteBackName(S.Footprint banquette) => banquette.Name + "的靠背";

        /// <summary>沒有座位的那一段：座墊和靠背墊（太長就切成幾格）。</summary>
        static void PlainStretch(ApartmentParts parts, CafeMaterials m, CafeRun run, float a0, float a1, float seatBottom, float seatTop, float top)
        {
            float length = a1 - a0;
            if (length < 0.02f) return;
            int pieces = Mathf.Max(1, Mathf.RoundToInt(length / S.BanquetteCellWidth));
            float step = length / pieces;
            for (int i = 0; i < pieces; i++)
            {
                float p0 = a0 + i * step, p1 = p0 + step;
                run.Box(parts, m.Leather, p0 + Seam / 2f, p1 - Seam / 2f, S.BanquetteBackThickness, S.BanquetteDepth, seatBottom, seatTop);
                BackPad(parts, m, run, p0, p1, seatTop, top);
            }
        }

        /// <summary>一格靠背墊（皮面，稍微往後仰）。</summary>
        static void BackPad(ApartmentParts parts, CafeMaterials m, CafeRun run, float a0, float a1, float seatTop, float top)
        {
            float y0 = seatTop + 0.02f, y1 = top - 0.03f;
            if (a1 - a0 < 0.03f) return;
            Vector3 center = run.Center(a0 + Seam / 2f, a1 - Seam / 2f, 0.03f, S.BanquetteBackThickness, y0, y1);
            var size = new Vector3(a1 - a0 - Seam, y1 - y0, S.BanquetteBackThickness - 0.03f);
            // 方塊的本地 z 是厚度（離牆的方向）、x 沿著牆；繞著沿牆的軸往後仰 5 度
            Quaternion facing = Quaternion.LookRotation(run.Outward, Vector3.up);
            parts.Box(m.Leather, center + run.Outward * 0.012f, size, facing * Quaternion.Euler(-5f, 0f, 0f));
        }

        // ---- 桌子 ----

        /// <summary>兩人桌：木頭桌面、黑色鑄鐵的單腳和圓盤底座。碰撞體是整張桌子的佔地。</summary>
        static void BuildTable(ApartmentParts parts, CafeMaterials m, Transform solids, S.TableSet t)
        {
            S.Footprint f = t.TableFootprint;
            Vector3 c = t.TableCenter;
            const float top = S.TableHeight;
            parts.Box(m.TableTop, new Vector3(c.x, top - S.TableTopThickness / 2f, c.z), new Vector3(f.SizeX, S.TableTopThickness, f.SizeZ));
            parts.Box(m.Iron, new Vector3(c.x, top - S.TableTopThickness - 0.006f, c.z), new Vector3(0.26f, 0.012f, 0.26f));
            parts.Rod(m.Iron, new Vector3(c.x, 0.02f, c.z), new Vector3(c.x, top - S.TableTopThickness - 0.012f, c.z), 0.035f, 14);
            parts.Disc(m.Iron, new Vector3(c.x, 0.012f, c.z), Vector3.up, 0.21f, 0.024f, 24);
            parts.Rod(m.Iron, new Vector3(c.x, 0.024f, c.z), new Vector3(c.x, 0.07f, c.z), 0.06f, 14);
            ApartmentParts.Solid(solids, f.Name, f.Center, f.Size);
        }

        // ---- 椅子 ----

        /// <summary>
        /// 木頭的咖啡廳椅：四支腳、座面下的橫木、往後仰的椅背（兩支後腳往上延伸，中間兩片橫板）。
        /// 座面是 SeatSpot（forward 朝桌子）；椅背有碰撞體，站在椅子後面時準心不會穿過椅背。
        /// </summary>
        static void BuildChair(ApartmentParts parts, CafeMaterials m, Transform seats, Transform solids, S.Seat seat)
        {
            Vector3 c = seat.Center;
            Vector3 forward = seat.Facing;
            Vector3 right = seat.Right;
            Quaternion facing = Quaternion.LookRotation(forward, Vector3.up);
            const float seatTop = S.ChairSeatHeight;
            const float seatBottom = seatTop - S.ChairSeatThickness;
            const float leg = 0.032f;
            const float halfW = S.ChairSeatWidth / 2f - leg / 2f - 0.01f;
            const float frontZ = S.ChairSeatDepth / 2f - leg / 2f - 0.015f;
            const float backZ = -S.ChairSeatDepth / 2f + leg / 2f;

            // 前腳、座面下的橫木
            foreach (float s in new[] { -1f, 1f })
                parts.Box(m.ChairWood, c + right * (s * halfW) + forward * frontZ + Vector3.up * (seatBottom / 2f), new Vector3(leg, seatBottom, leg), facing);
            parts.Box(m.ChairWood, c + forward * frontZ + Vector3.up * (seatBottom - 0.025f), new Vector3(2f * halfW, 0.04f, 0.02f), facing);
            parts.Box(m.ChairWood, c + forward * backZ + Vector3.up * (seatBottom - 0.025f), new Vector3(2f * halfW, 0.04f, 0.02f), facing);
            foreach (float s in new[] { -1f, 1f })
                parts.Box(m.ChairWood, c + right * (s * halfW) + forward * ((frontZ + backZ) / 2f) + Vector3.up * (seatBottom - 0.025f),
                    new Vector3(0.02f, 0.04f, frontZ - backZ), facing);
            // 腳之間的橫桿（離地 12 公分，H 形）：左右各一支前後向的，中間一支橫的
            foreach (float s in new[] { -1f, 1f })
                parts.Box(m.ChairWood, c + right * (s * halfW) + forward * ((frontZ + backZ) / 2f) + Vector3.up * 0.12f,
                    new Vector3(0.018f, 0.018f, frontZ - backZ), facing);
            parts.Box(m.ChairWood, c + forward * ((frontZ + backZ) / 2f) + Vector3.up * 0.12f, new Vector3(2f * halfW, 0.018f, 0.018f), facing);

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
            // 椅背的兩片橫板（上面那片比較寬）
            Vector3 backBase = c + forward * backZ + Vector3.up * seatBottom;
            parts.Box(m.ChairWood, backBase + lean * new Vector3(0f, postLength - 0.06f, 0.004f), new Vector3(2f * halfW - leg, 0.10f, 0.018f), lean);
            parts.Box(m.ChairWood, backBase + lean * new Vector3(0f, postLength - 0.22f, 0.004f), new Vector3(2f * halfW - leg, 0.05f, 0.016f), lean);

            // 座面（SeatSpot）：物件的 forward 是面向的方向，縮放的 y 是座面的厚度
            GameObject cushion = ApartmentParts.Object3D(seats, seat.Name, CarMeshes.Cube, seat.CushionCenter,
                new Vector3(S.ChairSeatWidth, S.ChairSeatThickness, S.ChairSeatDepth), facing, m.ChairSeat);
            cushion.AddComponent<BoxCollider>();
            cushion.AddComponent<SeatSpot>().Configure(seat.StandOffset, seat.HipsBackOffset, seat.StandSideOffset);

            // 碰撞體只有椅背（座面是 SeatSpot 自己的碰撞體；腳很細，不擋準心）
            float backCenter = backZ - (S.ChairBackTop - seatTop) * Mathf.Tan(ChairBackTilt * Mathf.Deg2Rad) / 2f - 0.01f;
            ApartmentParts.Solid(solids, ChairBackName(seat), c + forward * backCenter + Vector3.up * ((seatTop + S.ChairBackTop) / 2f),
                new Vector3(S.ChairWidth, S.ChairBackTop - seatTop, 0.07f), facing);
        }

        /// <summary>椅背碰撞體的名字（測試用）。</summary>
        public static string ChairBackName(S.Seat seat) => seat.IsDate ? "約會桌的椅背" : "椅背";
    }
}
