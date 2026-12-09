using System.Collections.Generic;
using UnityEngine;
using Homebound.Runtime.Interactables;
using S = Homebound.Runtime.Locations.CinemaSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 觀眾席：5 排 × 7 個劇場的固定椅（35 個 SeatSpot）。每個座位：布面的座墊（SeatSpot，自己的物件）、座墊底下的座盤、往後仰的布面椅背和後面的殼；
    /// 座位之間的扶手（木頭的上蓋、杯架；底下是支撐的立板）；每一排兩端是到扶手高的側板，側板朝走道的那一面有腳燈，地上有一圈光暈。
    /// 幾個杯架上放著素色的紙杯、紙桶（沒有圖案、沒有字）。
    /// <para>
    /// 外觀依材質合併（<see cref="ApartmentParts"/>）；只有座墊是分開的物件（SeatSpot 用自己的縮放算座面高度，也要有碰撞體讓準心對得到）。
    /// 碰撞體（都在 Solids 群組）：每一排一整條的椅背（<see cref="BackrestName"/>，斜的方塊，和外觀一樣仰角）、每一排兩端的側板（<see cref="EndPanelName"/>）。
    /// 座墊前緣的下面沒有比前緣更突出的東西：座盤、扶手、側板、立板都往後縮。
    /// </para>
    /// </summary>
    public static class CinemaSeating
    {
        public const string BackrestName = "椅背";
        public const string EndPanelName = "座椅的側板";
        /// <summary>扶手下面支撐的立板、側板往前到哪裡（離座位中心；比座墊前緣往後縮）。</summary>
        public const float StandardFront = S.CushionDepth / 2f - S.ArmrestSetback;
        /// <summary>側板往後到哪裡（離座位中心）：到椅背的下半。</summary>
        public static float EndPanelBack => -(S.CushionDepth / 2f + S.BackrestThickness + 0.02f);
        /// <summary>側板的厚度。</summary>
        public const float EndPanelThickness = 0.05f;
        /// <summary>座墊和座墊之間的縫（一邊）。</summary>
        const float PadThickness = 0.06f;

        /// <summary>放了紙杯（true）或紙桶（false）的杯架：（第幾排、扶手的位置 0–7）。約會的兩個座位旁邊不放（之後的事件可能會自己放東西）。</summary>
        static readonly (int row, int armrest, bool cup)[] Drinks =
        {
            (0, 2, true), (0, 5, false), (1, 1, true), (2, 4, true), (2, 6, false), (3, 3, true), (4, 1, false), (4, 3, true),
        };

        public static void Build(ApartmentParts parts, CinemaMaterials m, Transform seats, Transform solids)
        {
            for (int row = 0; row < S.RowCount; row++) BuildRow(parts, m, solids, row);
            foreach (S.Seat seat in S.Seats) BuildCushion(m, seats, seat);
            foreach ((int row, int armrest, bool cup) in Drinks) BuildDrink(parts, m, row, armrest, cup);
        }

        /// <summary>扶手（第 j 個，0 = 西端、SeatsPerRow = 東端）中心的 x。</summary>
        public static float ArmrestX(int j)
        {
            if (j == 0) return -S.BlockHalfWidth + S.ArmrestWidth / 2f;
            if (j == S.SeatsPerRow) return S.BlockHalfWidth - S.ArmrestWidth / 2f;
            return S.SeatX(0) - S.SeatSpacing / 2f + j * S.SeatSpacing;
        }

        static Quaternion BackTilt => Quaternion.Euler(-S.BackrestTiltDegrees, 0f, 0f);

        /// <summary>椅背的轉軸（座墊後緣、座墊底面的高度）：第 row 排、x。</summary>
        static Vector3 Pivot(int row, float x) => new Vector3(x, S.BackrestPivotY, S.RowZ(row) - S.CushionDepth / 2f);

        static void BuildRow(ApartmentParts parts, CinemaMaterials m, Transform solids, int row)
        {
            float z = S.RowZ(row);
            float length = S.BackrestLength;
            Quaternion tilt = BackTilt;
            for (int i = 0; i < S.SeatsPerRow; i++)
            {
                float x = S.SeatX(i);
                Vector3 pivot = Pivot(row, x);
                // 椅背：布面的墊子（前面）、殼（後面，寬一點、高一點）、頂端的一條殼
                parts.Box(m.SeatFabric, pivot + tilt * new Vector3(0f, length / 2f, -PadThickness / 2f), new Vector3(S.CushionWidth, length, PadThickness), tilt);
                float shell = S.BackrestThickness - PadThickness;
                parts.Box(m.SeatShell, pivot + tilt * new Vector3(0f, length / 2f + 0.005f, -PadThickness - shell / 2f),
                    new Vector3(S.SeatSpacing - 0.035f, length + 0.01f, shell), tilt);
                parts.Box(m.SeatShell, pivot + tilt * new Vector3(0f, length + 0.004f, -S.BackrestThickness / 2f),
                    new Vector3(S.SeatSpacing - 0.035f, 0.012f, S.BackrestThickness), tilt);
                // 椅背下面、座墊後面的下半片（從後面看是一整片殼）
                parts.Box(m.SeatShell, new Vector3(x, (0.16f + S.BackrestPivotY) / 2f, z - S.CushionDepth / 2f - 0.03f),
                    new Vector3(S.SeatSpacing - 0.035f, S.BackrestPivotY - 0.16f, 0.06f));
                // 座盤（座墊底下的殼，往後縮）、座盤下面的支架
                parts.Box(m.SeatShell, new Vector3(x, S.BackrestPivotY - 0.02f, z - 0.02f), new Vector3(S.CushionWidth - 0.02f, 0.04f, S.CushionDepth - 0.06f));
                parts.Box(m.Standard, new Vector3(x, 0.25f, z - 0.08f), new Vector3(0.26f, 0.12f, 0.18f));
            }

            // 扶手：上蓋（木頭）、底下的殼、前端的杯架；中間的扶手下面是立板，兩端是側板
            float back = z - S.CushionDepth / 2f - 0.03f;
            float front = z + StandardFront;
            for (int j = 0; j <= S.SeatsPerRow; j++)
            {
                float ax = ArmrestX(j);
                bool end = j == 0 || j == S.SeatsPerRow;
                parts.Box(m.ArmrestWood, new Vector3(ax, S.ArmrestTop - 0.015f, (back + front) / 2f), new Vector3(S.ArmrestWidth, 0.03f, front - back));
                if (!end)
                {
                    parts.Box(m.SeatShell, new Vector3(ax, (0.50f + S.ArmrestTop - 0.03f) / 2f, (back + front) / 2f - 0.01f),
                        new Vector3(S.ArmrestWidth - 0.014f, S.ArmrestTop - 0.03f - 0.50f, front - back - 0.05f));
                    parts.Box(m.Standard, new Vector3(ax, 0.25f, z - 0.10f), new Vector3(0.04f, 0.50f, 0.26f));
                }
                // 杯架：扶手前端的一個圓孔（深色）和金屬的圈
                Vector3 holder = new Vector3(ax, S.ArmrestTop, front - 0.055f);
                parts.Rod(m.HolderDark, holder + Vector3.down * 0.002f, holder + Vector3.up * 0.002f, 0.036f, 16);
                parts.Rod(m.Metal, holder + Vector3.up * 0.002f, holder + Vector3.up * 0.010f, 0.040f, 16, caps: false);
            }

            // 兩端的側板（到扶手底下），朝走道那一面的腳燈和地上的光暈
            foreach (float side in new[] { -1f, 1f })
            {
                float outer = side * S.BlockHalfWidth;
                float inner = outer - side * EndPanelThickness;
                float x0 = Mathf.Min(outer, inner), x1 = Mathf.Max(outer, inner);
                float zBack = z + EndPanelBack, zFront = z + StandardFront;
                float top = S.ArmrestTop - 0.03f;
                parts.Box(m.Standard, new Vector3((x0 + x1) / 2f, top / 2f, (zBack + zFront) / 2f), new Vector3(x1 - x0, top, zFront - zBack));
                ApartmentParts.Solid(solids, EndPanelName, new Vector3((x0 + x1) / 2f, top / 2f, (zBack + zFront) / 2f), new Vector3(x1 - x0, top, zFront - zBack));
                // 腳燈：側板外側、離地 0.15 m 的一小片暖光，旁邊的地上有一圈光暈
                var lamp = new Vector3(outer + side * 0.006f, 0.15f, z - 0.04f);
                parts.Box(m.HolderDark, new Vector3(outer + side * 0.004f, 0.15f, z - 0.04f), new Vector3(0.008f, 0.07f, 0.16f));
                parts.Box(m.FootLight, lamp, new Vector3(0.008f, 0.035f, 0.12f));
                parts.Quad(m.FloorGlow, new Vector3(outer + side * 0.42f, CinemaHall.GlowY, z - 0.04f), Vector3.up, new Vector2(0.95f, 0.95f), new Rect(0f, 0f, 1f, 1f), Vector3.forward);
            }

            // 一整排的椅背的碰撞體（斜的方塊，和外觀一樣的仰角）：站在後面時準心不會穿過椅背
            Vector3 rowPivot = Pivot(row, 0f);
            ApartmentParts.Solid(solids, BackrestName, rowPivot + tilt * new Vector3(0f, length / 2f, -S.BackrestThickness / 2f),
                new Vector3(2f * S.BlockHalfWidth, length, S.BackrestThickness), tilt);
        }

        /// <summary>一個座墊（SeatSpot）：物件的 forward 是面向的方向（銀幕），縮放是 寬 × 厚 × 深。站起來往前到排間通道的正中間。</summary>
        static void BuildCushion(CinemaMaterials m, Transform seats, S.Seat seat)
        {
            GameObject cushion = ApartmentParts.Object3D(seats, seat.Name, CarMeshes.Cube, seat.CushionCenter,
                new Vector3(S.CushionWidth, S.CushionThickness, S.CushionDepth), Quaternion.LookRotation(seat.Facing, Vector3.up), m.SeatFabric);
            cushion.AddComponent<BoxCollider>();
            cushion.AddComponent<SeatSpot>().Configure(S.StandForward, S.HipsBackOffset);
        }

        /// <summary>杯架上的紙杯（有蓋子）或紙桶（上面是爆米花），都是素色。</summary>
        static void BuildDrink(ApartmentParts parts, CinemaMaterials m, int row, int armrest, bool cup)
        {
            float z = S.RowZ(row) + StandardFront - 0.055f;
            var bottom = new Vector3(ArmrestX(armrest), S.ArmrestTop - 0.045f, z);
            if (cup)
            {
                parts.Rod(m.Paper, bottom, bottom + Vector3.up * 0.15f, 0.034f, 14);
                parts.Rod(m.Paper, bottom + Vector3.up * 0.15f, bottom + Vector3.up * 0.162f, 0.040f, 14);
                parts.Rod(m.HolderDark, bottom + Vector3.up * 0.162f, bottom + Vector3.up * 0.165f, 0.030f, 14);
            }
            else
            {
                parts.Rod(m.Paper, bottom, bottom + Vector3.up * 0.17f, 0.050f, 16);
                parts.Rod(m.Popcorn, bottom + Vector3.up * 0.17f, bottom + Vector3.up * 0.19f, 0.048f, 16);
                parts.Rod(m.Popcorn, bottom + Vector3.up * 0.19f, bottom + Vector3.up * 0.205f, 0.036f, 14);
                parts.Rod(m.Popcorn, bottom + Vector3.up * 0.205f, bottom + Vector3.up * 0.215f, 0.020f, 12);
            }
        }

        /// <summary>座位上方到坐著的人頭頂（1.25 m）的範圍（視線的檢查用）：座墊的佔地往上延伸。</summary>
        public static Bounds HeadVolume(S.Seat seat)
        {
            return new Bounds(new Vector3(seat.Center.x, (S.SeatHeight + S.SeatedHeadTop) / 2f, seat.Center.z),
                new Vector3(S.CushionWidth, S.SeatedHeadTop - S.SeatHeight, S.CushionDepth));
        }

        /// <summary>全部座位（給測試列出用）。</summary>
        public static IEnumerable<S.Seat> AllSeats => S.Seats;
    }
}
