using UnityEngine;
using S = Homebound.Runtime.Locations.AquariumSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 水族館展示廳的外殼：深色的地磚、深藍灰的牆、黑色的天花板（兩條風管、幾盞很暗的小崁燈）；
    /// 北牆是大水槽（窗框凸出牆面 10 公分），南牆是沒有門的出入口（外面是暗暗的走廊），東西兩面牆各有一個嵌在牆裡的水母水槽（開口在這裡挖）；
    /// 腳邊一排導引燈、六塊解說牌（背光的魚的剪影，沒有任何文字）、約會長椅前上方的補光燈具。
    /// 外觀依材質合併（<see cref="ApartmentParts"/>）；牆、地板、壓克力有不可見的碰撞體（Solids 群組，名字見常數）。
    /// </summary>
    public static class AquariumHall
    {
        public const string FloorName = "地板";
        public const string WallName = "牆";
        public const string AcrylicName = "大水槽的壓克力";

        const float H = S.CeilingHeight;
        const float HW = S.HalfWidth;
        const float D = S.Depth;
        const float T = S.WallThickness;

        // 四面牆的座標：along 沿著牆、outward 往廳內
        public static readonly CafeRun South = new CafeRun(Vector3.zero, Vector3.right, Vector3.forward);
        public static readonly CafeRun North = new CafeRun(new Vector3(0f, 0f, D), Vector3.right, Vector3.back);
        public static readonly CafeRun West = new CafeRun(new Vector3(-HW, 0f, 0f), Vector3.forward, Vector3.right);
        public static readonly CafeRun East = new CafeRun(new Vector3(HW, 0f, 0f), Vector3.forward, Vector3.left);

        /// <summary>牆面水槽的開口沿著牆的範圍（z）。</summary>
        public const float WallTankFromZ = S.WallTankCenterZ - S.WallTankWidth / 2f;
        public const float WallTankToZ = S.WallTankCenterZ + S.WallTankWidth / 2f;

        /// <summary>大水槽的窗框：寬 0.16、凸出牆面 0.10 公尺（推估）。</summary>
        public const float WindowFrameWidth = 0.16f;
        public const float WindowFrameDepth = 0.10f;

        public static void Build(ApartmentParts parts, AquariumMaterials m, Transform solids)
        {
            // 地板、天花板
            parts.Box(m.Floor, new Vector3(0f, -0.05f, D / 2f), new Vector3(S.Width, 0.1f, D));
            ApartmentParts.Solid(solids, FloorName, new Vector3(0f, -0.05f, D / 2f), new Vector3(S.Width, 0.1f, D));
            parts.Box(m.Ceiling, new Vector3(0f, H + 0.05f, D / 2f), new Vector3(S.Width + 2f * T, 0.1f, D + 2f * T));

            // 四面牆：南牆的出入口、北牆的大窗、東西牆的水母水槽
            Wall(parts, m.Wall, solids, South, -HW - T, HW + T, T, (S.EntranceLeftX, S.EntranceRightX, 0f, S.EntranceHeight));
            Wall(parts, m.TankWall, solids, North, -HW - T, HW + T, S.AcrylicThickness, (-S.HalfWindowWidth, S.HalfWindowWidth, S.WindowBottom, S.WindowTop));
            Wall(parts, m.Wall, solids, West, 0f, D, T, (WallTankFromZ, WallTankToZ, S.WallTankBottom, S.WallTankTop));
            Wall(parts, m.Wall, solids, East, 0f, D, T, (WallTankFromZ, WallTankToZ, S.WallTankBottom, S.WallTankTop));

            // 踢腳板（出入口那一段不做）
            Baseboard(parts, m, South, -HW, S.EntranceLeftX);
            Baseboard(parts, m, South, S.EntranceRightX, HW);
            Baseboard(parts, m, North, -HW, HW);
            Baseboard(parts, m, West, 0f, D);
            Baseboard(parts, m, East, 0f, D);

            BuildWindow(parts, m, solids);
            BuildEntranceFrame(parts, m);
            BuildCeiling(parts, m);
            BuildFootLights(parts, m);
            BuildInfoPanels(parts, m);
        }

        /// <summary>
        /// 一面牆：沿著 run 從 from 到 to、高到天花板、厚 thickness（在室內面的外側）。opening 是（起點, 終點, 下緣, 上緣）。
        /// 每一段都同時加上外觀（合併）和碰撞體（名字「牆」）。
        /// </summary>
        static void Wall(ApartmentParts parts, Material material, Transform solids, CafeRun run, float from, float to, float thickness,
            (float a0, float a1, float bottom, float top) opening)
        {
            WallPiece(parts, material, solids, run, from, opening.a0, 0f, H, thickness);
            WallPiece(parts, material, solids, run, opening.a0, opening.a1, 0f, opening.bottom, thickness);
            WallPiece(parts, material, solids, run, opening.a0, opening.a1, opening.top, H, thickness);
            WallPiece(parts, material, solids, run, opening.a1, to, 0f, H, thickness);
        }

        static void WallPiece(ApartmentParts parts, Material material, Transform solids, CafeRun run, float a0, float a1, float y0, float y1, float thickness)
        {
            if (a1 - a0 < 1e-3f || y1 - y0 < 1e-3f) return;
            run.Box(parts, material, a0, a1, -thickness, 0f, y0, y1);
            run.Solid(solids, WallName, a0, a1, -thickness, 0f, y0, y1);
        }

        static void Baseboard(ApartmentParts parts, AquariumMaterials m, CafeRun run, float a0, float a1)
        {
            run.Box(parts, m.Baseboard, a0, a1, 0f, 0.012f, 0f, 0.08f);
        }

        // ---- 大水槽的窗：壓克力、窗框 ----

        static void BuildWindow(ApartmentParts parts, AquariumMaterials m, Transform solids)
        {
            float w = S.HalfWindowWidth, b = S.WindowBottom, t = S.WindowTop;
            // 壓克力：觀眾那一面（很淡的藍綠色、不反射）；碰撞體是整塊壓克力（準心、鏡頭都過不去）
            parts.Quad(m.Acrylic, new Vector3(0f, (b + t) / 2f, D - 0.001f), Vector3.back, new Vector2(S.WindowWidth, S.WindowHeight), new Rect(0f, 0f, 1f, 1f));
            ApartmentParts.Solid(solids, AcrylicName, new Vector3(0f, (b + t) / 2f, D + S.AcrylicThickness / 2f), new Vector3(S.WindowWidth, S.WindowHeight, S.AcrylicThickness));
            // 窗框（深色的金屬，凸出牆面）：蓋住壓克力的邊
            const float fw = WindowFrameWidth, fd = WindowFrameDepth;
            North.Box(parts, m.Trim, -w - fw, -w, 0f, fd, b - fw, t + fw);
            North.Box(parts, m.Trim, w, w + fw, 0f, fd, b - fw, t + fw);
            North.Box(parts, m.Trim, -w, w, 0f, fd, t, t + fw);
            North.Box(parts, m.Trim, -w, w, 0f, fd, b - fw, b);
            // 窗框內側的一圈細邊（壓克力的邊緣，深一點）
            North.Box(parts, m.Baseboard, -w, -w + 0.03f, -0.04f, 0f, b, t);
            North.Box(parts, m.Baseboard, w - 0.03f, w, -0.04f, 0f, b, t);
            North.Box(parts, m.Baseboard, -w, w, -0.04f, 0f, t - 0.03f, t);
            North.Box(parts, m.Baseboard, -w, w, -0.04f, 0f, b, b + 0.03f);
        }

        // ---- 出入口 ----

        static void BuildEntranceFrame(ApartmentParts parts, AquariumMaterials m)
        {
            float l = S.EntranceLeftX, r = S.EntranceRightX, top = S.EntranceHeight;
            const float fw = 0.08f, fd = 0.03f;
            South.Box(parts, m.Trim, l - fw, l, 0f, fd, 0f, top + fw);
            South.Box(parts, m.Trim, r, r + fw, 0f, fd, 0f, top + fw);
            South.Box(parts, m.Trim, l - fw, r + fw, 0f, fd, top, top + fw);
        }

        // ---- 天花板：風管、小崁燈、補光的燈具 ----

        /// <summary>天花板的小崁燈（很暗的暖色光點，沒有光源）：入口附近、兩側的走道上方。</summary>
        public static readonly Vector3[] Downlights =
        {
            new Vector3(-1.6f, 0f, 1.4f), new Vector3(1.6f, 0f, 1.4f),
            new Vector3(-4.7f, 0f, 1.6f), new Vector3(4.7f, 0f, 1.6f), new Vector3(-4.7f, 0f, 4.6f), new Vector3(4.7f, 0f, 4.6f),
            new Vector3(0f, 0f, 3.2f),
        };

        static void BuildCeiling(ApartmentParts parts, AquariumMaterials m)
        {
            // 兩條沿著廳的深度方向的風管（暗色）
            foreach (float x in new[] { -2.3f, 2.3f })
                parts.Box(m.Duct, new Vector3(x, H - 0.17f, D / 2f), new Vector3(0.50f, 0.30f, D));
            // 橫的梁（窗的上方、廳的中間）
            parts.Box(m.Duct, new Vector3(0f, H - 0.12f, D - 0.30f), new Vector3(S.Width, 0.24f, 0.60f));
            parts.Box(m.Duct, new Vector3(0f, H - 0.10f, D * 0.45f), new Vector3(S.Width, 0.20f, 0.35f));
            foreach (Vector3 d in Downlights)
            {
                parts.Disc(m.Fixture, new Vector3(d.x, H - 0.004f, d.z), Vector3.up, 0.065f, 0.008f, 18);
                parts.Disc(m.Downlight, new Vector3(d.x, H - 0.010f, d.z), Vector3.up, 0.040f, 0.006f, 18);
            }
            // 約會長椅的補光：天花板上的小投射燈（燈具朝長椅；光源見 AquariumLighting）
            Vector3 at = S.DateFillPosition;
            Vector3 dir = (S.DateFillTarget - at).normalized;
            parts.Rod(m.Fixture, new Vector3(at.x, H, at.z), at, 0.012f, 8);
            parts.Rod(m.Fixture, at - dir * 0.06f, at + dir * 0.10f, 0.055f, 16);
            parts.Disc(m.SpotLens, at + dir * 0.102f, dir, 0.045f, 0.004f, 16);
        }

        // ---- 腳邊的導引燈 ----

        static void BuildFootLights(ApartmentParts parts, AquariumMaterials m)
        {
            for (float z = 0.8f; z < D - 0.6f; z += 1.2f)
            {
                if (z > WallTankFromZ - 0.3f && z < WallTankToZ + 0.3f) continue;
                foreach (CafeRun run in new[] { West, East })
                    run.Box(parts, m.FootLight, z - 0.10f, z + 0.10f, 0.012f, 0.020f, 0.20f, 0.245f);
            }
            foreach (float x in new[] { -5.0f, -3.8f, -2.6f, 2.6f, 3.8f, 5.0f })
                South.Box(parts, m.FootLight, x - 0.10f, x + 0.10f, 0.012f, 0.020f, 0.20f, 0.245f);
        }

        // ---- 解說牌（背光的魚的剪影，沒有文字） ----

        /// <summary>六塊解說牌：牆面上的中心、朝廳內的方向、剪影的格子。</summary>
        public static readonly (Vector3 Point, Vector3 Normal, int Cell)[] InfoPanels =
        {
            (new Vector3(-5.05f, 1.45f, D), Vector3.back, AquariumMaterials.SilhouetteSardines),
            (new Vector3(5.05f, 1.45f, D), Vector3.back, AquariumMaterials.SilhouetteShark),
            (new Vector3(-HW, 1.45f, 8.75f), Vector3.right, AquariumMaterials.SilhouetteRay),
            (new Vector3(HW, 1.45f, 8.75f), Vector3.left, AquariumMaterials.SilhouetteTurtle),
            (new Vector3(-HW, 1.45f, WallTankToZ + 0.55f), Vector3.right, AquariumMaterials.SilhouetteJellyfish),
            (new Vector3(HW, 1.45f, WallTankToZ + 0.55f), Vector3.left, AquariumMaterials.SilhouetteJellyfish),
        };

        public const float InfoPanelWidth = 0.60f;
        public const float InfoPanelHeight = 0.45f;

        static void BuildInfoPanels(ApartmentParts parts, AquariumMaterials m)
        {
            foreach ((Vector3 p, Vector3 n, int cell) in InfoPanels)
            {
                bool onXWall = Mathf.Abs(n.x) > 0.5f;
                Vector3 frame = onXWall ? new Vector3(0.03f, InfoPanelHeight + 0.06f, InfoPanelWidth + 0.06f) : new Vector3(InfoPanelWidth + 0.06f, InfoPanelHeight + 0.06f, 0.03f);
                parts.Box(m.Trim, p + n * 0.015f, frame);
                parts.Quad(m.InfoPanel, p + n * 0.0305f, n, new Vector2(InfoPanelWidth, InfoPanelHeight), AquariumMaterials.SilhouetteUv(cell));
            }
        }

        // ---- 入口外的走廊（暗暗的，沒有碰撞體、不在可走範圍） ----

        /// <summary>走廊的內寬（推估）。</summary>
        public const float CorridorWidth = 3.0f;

        public static void BuildCorridor(ApartmentParts parts, AquariumMaterials m)
        {
            float z1 = -T, z0 = -T - S.CorridorLength;
            float hw = CorridorWidth / 2f, h = S.CorridorHeight;
            float zc = (z0 + z1) / 2f, len = z1 - z0;
            // 地板延伸到廳的地板（出入口的牆厚那一段也要有地板）
            parts.Box(m.CorridorFloor, new Vector3(0f, -0.05f, z0 / 2f), new Vector3(CorridorWidth + 0.4f, 0.1f, -z0));
            parts.Box(m.Ceiling, new Vector3(0f, h + 0.05f, zc), new Vector3(CorridorWidth + 0.4f, 0.1f, len));
            parts.Box(m.CorridorWall, new Vector3(-hw - 0.1f, h / 2f, zc), new Vector3(0.2f, h, len));
            parts.Box(m.CorridorWall, new Vector3(hw + 0.1f, h / 2f, zc), new Vector3(0.2f, h, len));
            parts.Box(m.CorridorWall, new Vector3(0f, h / 2f, z0 - 0.1f), new Vector3(CorridorWidth + 0.4f, h, 0.2f));
            // 走廊盡頭的牆上一片淡淡的藍光（下一個展示的光，沒有任何文字）
            parts.Box(m.CorridorGlow, new Vector3(0f, 1.55f, z0 + 0.005f), new Vector3(1.8f, 1.1f, 0.01f));
            // 走廊的踢腳和腳邊的導引燈
            foreach (float s in new[] { -1f, 1f })
            {
                parts.Box(m.Baseboard, new Vector3(s * (hw - 0.006f), 0.04f, zc), new Vector3(0.012f, 0.08f, len));
                for (float z = z0 + 0.6f; z < z1 - 0.3f; z += 1.2f)
                    parts.Box(m.FootLight, new Vector3(s * (hw - 0.016f), 0.22f, z), new Vector3(0.008f, 0.045f, 0.20f));
            }
            // 天花板的一盞小崁燈（光源見 AquariumLighting）
            parts.Disc(m.Fixture, new Vector3(0f, h - 0.004f, zc), Vector3.up, 0.07f, 0.008f, 18);
            parts.Disc(m.Downlight, new Vector3(0f, h - 0.010f, zc), Vector3.up, 0.045f, 0.006f, 18);
        }

        /// <summary>走廊天花板那盞燈的位置。</summary>
        public static Vector3 CorridorLightPosition => new Vector3(0f, S.CorridorHeight - 0.25f, -T - S.CorridorLength / 2f);
    }
}
