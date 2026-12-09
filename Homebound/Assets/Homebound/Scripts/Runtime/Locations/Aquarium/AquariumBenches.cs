using UnityEngine;
using Homebound.Runtime.Interactables;
using S = Homebound.Runtime.Locations.AquariumSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 大水槽廳的無背長凳（3 張、8 格，全部面向大水槽）：美術館、水族館常見的箱形長凳——木頭的箱形底座（前後都封到地板，
    /// 前後板比座墊的邊往內縮 1.2 公分、踢腳往內縮 3 公分）、兩端的木頭端板（和座面一樣高，沒有扶手）、布面的座墊（每一格是一個 SeatSpot）。
    /// 座面以上什麼都沒有（沒有靠背、沒有扶手）：從後面、側面看過去不會擋住大水槽。
    /// 外觀合併進網格（<see cref="ApartmentParts"/>）；每個座墊是自己的物件（SeatSpot 用自己的縮放算座面高度，也要有碰撞體讓準心對得到）。
    /// 長凳本體另外有不可見的碰撞體（底座：地板到座墊底下），名字是 <see cref="AquariumSpec.Bench.Name"/>；不包住座墊（不然準心對不到座位）。
    /// </summary>
    public static class AquariumBenches
    {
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

            // 底座：踢腳（前後都往內縮）、前後板（和座墊的邊切齊再往內 1.2 公分）一路封到座墊底下
            Box(parts, m.BenchToe, in0, in1, back + S.ToeKickRecess, front - S.ToeKickRecess, 0f, S.ToeKickHeight);
            Box(parts, m.BenchWood, in0, in1, back + S.FrontPanelSetback, front - S.FrontPanelSetback, S.ToeKickHeight, seatBottom);
            // 兩端的端板：前後和座墊的邊切齊，高到座面（比座墊低 5 公釐，看得出座墊是放在上面的）
            Box(parts, m.BenchWood, x0, in0, back, front, 0f, S.SeatHeight - 0.005f);
            Box(parts, m.BenchWood, in1, x1, back, front, 0f, S.SeatHeight - 0.005f);
            // 座墊底下的一圈木框（座墊放在它上面）
            Box(parts, m.BenchWood, in0, in1, back, back + 0.025f, seatBottom - 0.03f, seatBottom);
            Box(parts, m.BenchWood, in0, in1, front - 0.025f, front, seatBottom - 0.03f, seatBottom);

            // 碰撞體：底座（地板到座墊底下，整個佔地）
            var footprint = b.Footprint;
            ApartmentParts.Solid(solids, b.Name, new Vector3((x0 + x1) / 2f, seatBottom / 2f, (back + front) / 2f), new Vector3(footprint.SizeX, seatBottom, footprint.SizeZ));
        }

        /// <summary>
        /// 一格座墊（SeatSpot）：物件的 forward 是面向的方向（大水槽），縮放是 寬 × 厚 × 深。
        /// 臀部位置比座墊中心往後 <see cref="AquariumSpec.HipsBackOffset"/>（合約的式子）；站起來往前（往水槽）<see cref="AquariumSpec.StandForward"/>。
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
