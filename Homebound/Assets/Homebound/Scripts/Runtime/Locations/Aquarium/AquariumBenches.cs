using UnityEngine;
using Homebound.Runtime.Interactables;
using S = Homebound.Runtime.Locations.AquariumSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 觀覽長椅（5 張、12 格，全部面向大水槽）：木頭的箱形底座（前面封到地板，前板比座墊前緣往後縮 1.2 公分、踢腳往後縮 3 公分）、
    /// 兩端的木頭側板（兼扶手）、布面的座墊（每一格是一個 SeatSpot）、往後仰一點的布面靠背、靠背後面的木板。
    /// 外觀合併進網格（<see cref="ApartmentParts"/>）；每個座墊是自己的物件（SeatSpot 用自己的縮放算座面高度，也要有碰撞體讓準心對得到）。
    /// 長椅本體另外有不可見的碰撞體：底座（地板到座墊底下）的名字是 <see cref="AquariumSpec.Bench.Name"/>，
    /// 靠背的是 <see cref="AquariumSpec.Bench.BackName"/>；不包住座墊（不然準心對不到座位）。
    /// </summary>
    public static class AquariumBenches
    {
        /// <summary>靠背往後仰的角度（度）。</summary>
        const float BackTilt = 6f;

        public static void Build(ApartmentParts parts, AquariumMaterials m, Transform seats, Transform solids)
        {
            foreach (S.Bench bench in S.Benches) BuildBench(parts, m, solids, bench);
            foreach (S.Seat seat in S.Seats) BuildSeat(m, seats, seat);
        }

        static void Box(ApartmentParts parts, Material material, float x0, float x1, float z0, float z1, float y0, float y1)
        {
            if (x1 - x0 < 1e-4f || y1 - y0 < 1e-4f || z1 - z0 < 1e-4f) return;
            parts.Box(material, new Vector3((x0 + x1) / 2f, (y0 + y1) / 2f, (z0 + z1) / 2f), new Vector3(x1 - x0, y1 - y0, z1 - z0));
        }

        static void BuildBench(ApartmentParts parts, AquariumMaterials m, Transform solids, S.Bench b)
        {
            float x0 = b.XMin, x1 = b.XMax;
            float in0 = x0 + S.EndPanel, in1 = x1 - S.EndPanel;
            float front = b.FrontZ, back = b.BackZ;
            const float seatBottom = S.SeatHeight - S.CushionThickness;
            float backFace = back + S.BackrestThickness;

            // 底座：踢腳（往後縮）、前板（和座墊前緣切齊再往後 1.2 公分）一路封到座墊底下
            Box(parts, m.BenchToe, in0, in1, back + 0.02f, front - S.ToeKickRecess, 0f, S.ToeKickHeight);
            Box(parts, m.BenchWood, in0, in1, back, front - S.FrontPanelSetback, S.ToeKickHeight, seatBottom);
            // 兩端的側板（兼扶手）：前緣和座墊前緣切齊，上面一條木頭的扶手
            Box(parts, m.BenchWood, x0, in0, back, front, 0f, S.EndPanelTop);
            Box(parts, m.BenchWood, in1, x1, back, front, 0f, S.EndPanelTop);
            Box(parts, m.BenchWood, x0, in0 + 0.01f, back, front, S.EndPanelTop, S.EndPanelTop + 0.025f);
            Box(parts, m.BenchWood, in1 - 0.01f, x1, back, front, S.EndPanelTop, S.EndPanelTop + 0.025f);
            // 靠背：後面的木板、上緣的木條、一格一格的布面靠墊（往後仰）
            Box(parts, m.BenchWood, in0, in1, back, back + 0.03f, S.ToeKickHeight, S.BackrestTop - 0.02f);
            Box(parts, m.BenchWood, x0, x1, back, backFace, S.BackrestTop - 0.025f, S.BackrestTop);
            float padBottom = S.SeatHeight + 0.02f, padTop = S.BackrestTop - 0.035f;
            for (int i = 0; i < b.Cells; i++)
            {
                float cx = b.CellX(i);
                var center = new Vector3(cx, (padBottom + padTop) / 2f, back + 0.03f + (S.BackrestThickness - 0.03f) / 2f);
                var size = new Vector3(S.CellWidth - S.CellSeam, padTop - padBottom, S.BackrestThickness - 0.035f);
                parts.Box(m.BenchFabric, center, size, Quaternion.Euler(-BackTilt, 0f, 0f));
            }

            // 碰撞體：底座（地板到座墊底下，整個佔地）和靠背
            var footprint = b.Footprint;
            ApartmentParts.Solid(solids, b.Name, new Vector3((x0 + x1) / 2f, seatBottom / 2f, (back + front) / 2f), new Vector3(footprint.SizeX, seatBottom, footprint.SizeZ));
            ApartmentParts.Solid(solids, b.BackName, new Vector3((x0 + x1) / 2f, (seatBottom + S.BackrestTop) / 2f, back + S.BackrestThickness / 2f),
                new Vector3(footprint.SizeX, S.BackrestTop - seatBottom, S.BackrestThickness));
        }

        /// <summary>
        /// 一格座墊（SeatSpot）：物件的 forward 是面向的方向（大水槽），縮放是 寬 × 厚 × 深。
        /// 有靠背：臀部位置比座墊中心往後 <see cref="AquariumSpec.HipsBackOffset"/>；站起來往前（往水槽）<see cref="AquariumSpec.StandForward"/>。
        /// </summary>
        static void BuildSeat(AquariumMaterials m, Transform seats, S.Seat seat)
        {
            GameObject cushion = ApartmentParts.Object3D(seats, seat.Name, CarMeshes.Cube, seat.CushionCenter,
                new Vector3(S.CellWidth - S.CellSeam, S.CushionThickness, S.CushionDepth), Quaternion.LookRotation(seat.Facing, Vector3.up), m.BenchFabric);
            cushion.AddComponent<BoxCollider>();
            cushion.AddComponent<SeatSpot>().Configure(seat.StandOffset, S.HipsBackOffset, seat.StandSideOffset);
        }
    }
}
