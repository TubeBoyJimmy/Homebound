using UnityEngine;
using S = Homebound.Runtime.Locations.ArcadeSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 電玩場所的外殼：深色地毯、深色的牆、塗黑的天花板（露出風管）、南面的自動門和兩片玻璃窗（下半貼霧面膜）、
    /// 後場的隔牆和兩扇關著的門、兩根結構柱、牆上和柱子上的霓虹燈條、天花板的白色燈條和崁燈、抽象的海報。
    /// 牆、地板、門窗、柱子有不可見的碰撞體（名字「牆」「地板」「窗」「店門」「柱子」…），裝飾零件依材質合併。
    /// </summary>
    public static class ArcadeShell
    {
        const float H = S.CeilingHeight;
        const float HW = S.HalfWidth;
        const float D = S.Depth;
        const float T = S.OuterWallThickness;
        /// <summary>牆上霓虹燈條的高度。</summary>
        public const float NeonY = 2.52f;

        public static void Build(ArcadeParts parts, ArcadeMaterials m, Transform solids)
        {
            // 地板、天花板
            parts.BoxMinMax(m.Carpet, -HW - T, HW + T, -0.10f, 0f, -T, D + T);
            ApartmentParts.Solid(solids, "地板", new Vector3(0f, -0.05f, D / 2f), new Vector3(S.Width, 0.1f, D));
            parts.BoxMinMax(m.Ceiling, -HW - T, HW + T, H, H + 0.10f, -T, D + T);

            BuildFrontWall(parts, m, solids);
            // 北、西、東三面實牆
            Wall(parts, m, solids, -HW - T, HW + T, D, D + T);
            Wall(parts, m, solids, -HW - T, -HW, 0f, D);
            Wall(parts, m, solids, HW, HW + T, 0f, D);
            BuildBackWall(parts, m, solids);
            BuildColumns(parts, m, solids);
            BuildCeiling(parts, m);
            BuildNeon(parts, m);
            BuildPosters(parts, m);
            // 踢腳板（西、東、北牆和後場隔牆）
            parts.BoxMinMax(m.Baseboard, -HW, -HW + 0.015f, 0f, 0.08f, 0f, D);
            parts.BoxMinMax(m.Baseboard, HW - 0.015f, HW, 0f, 0.08f, 0f, D);
            parts.BoxMinMax(m.Baseboard, -HW, S.BackWallEastX, 0f, 0.08f, S.BackWallZ - 0.015f, S.BackWallZ);
        }

        /// <summary>一段實牆（外觀＋碰撞體「牆」）：x、z 的範圍，高到天花板。</summary>
        static void Wall(ArcadeParts parts, ArcadeMaterials m, Transform solids, float x0, float x1, float z0, float z1, float y0 = 0f, float y1 = H)
        {
            if (x1 - x0 < 1e-3f || z1 - z0 < 1e-3f || y1 - y0 < 1e-3f) return;
            parts.BoxMinMax(m.Wall, x0, x1, y0, y1, z0, z1);
            ApartmentParts.Solid(solids, "牆", new Vector3((x0 + x1) / 2f, (y0 + y1) / 2f, (z0 + z1) / 2f), new Vector3(x1 - x0, y1 - y0, z1 - z0));
        }

        // ---- 南面：自動門和兩片玻璃窗 ----

        static void BuildFrontWall(ArcadeParts parts, ArcadeMaterials m, Transform solids)
        {
            float cursor = -HW - T;
            foreach ((float from, float to) in S.FrontWindows)
            {
                if (from > S.DoorLeftX && cursor < S.DoorRightX)
                {
                    // 門在這扇窗的左邊：先蓋門左邊的牆、門上的牆，再從門的右邊繼續
                    Wall(parts, m, solids, cursor, S.DoorLeftX, -T, 0f);
                    Wall(parts, m, solids, S.DoorLeftX, S.DoorRightX, -T, 0f, S.DoorHeight, H);
                    cursor = S.DoorRightX;
                }
                Wall(parts, m, solids, cursor, from, -T, 0f);
                Wall(parts, m, solids, from, to, -T, 0f, 0f, S.WindowSill);
                Wall(parts, m, solids, from, to, -T, 0f, S.WindowHead, H);
                Window(parts, m, solids, from, to);
                cursor = to;
            }
            Wall(parts, m, solids, cursor, HW + T, -T, 0f);
            BuildDoor(parts, m, solids);
        }

        /// <summary>玻璃窗：深色的鋁框、每 1.25 公尺左右一支直框、一整片玻璃；下半（窗台到 1.10）貼霧面的裝飾膜。碰撞體蓋住整個窗洞（名字「窗」）。</summary>
        static void Window(ArcadeParts parts, ArcadeMaterials m, Transform solids, float x0, float x1)
        {
            const float frame = 0.05f;
            float sill = S.WindowSill, head = S.WindowHead;
            float d0 = -T + 0.06f, d1 = -0.06f;
            parts.BoxMinMax(m.Frame, x0, x0 + frame, sill, head, d0, d1);
            parts.BoxMinMax(m.Frame, x1 - frame, x1, sill, head, d0, d1);
            parts.BoxMinMax(m.Frame, x0, x1, head - frame, head, d0, d1);
            parts.BoxMinMax(m.Frame, x0, x1, sill, sill + 0.05f, d0, d1);
            int panes = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / 1.25f));
            for (int k = 1; k < panes; k++)
            {
                float x = Mathf.Lerp(x0, x1, (float)k / panes);
                parts.BoxMinMax(m.Frame, x - 0.025f, x + 0.025f, sill, head, d0, d1);
            }
            parts.BoxMinMax(m.Glass, x0 + frame, x1 - frame, sill + 0.05f, head - frame, -T / 2f - 0.004f, -T / 2f + 0.004f);
            // 霧面的裝飾膜（室內側，貼在玻璃上）
            parts.BoxMinMax(m.WindowFilm, x0 + frame, x1 - frame, sill + 0.05f, S.WindowFilmTop, -T / 2f + 0.005f, -T / 2f + 0.008f);
            // 室內側的窗台板
            parts.BoxMinMax(m.Baseboard, x0 - 0.02f, x1 + 0.02f, sill - 0.02f, sill, -0.02f, 0.06f);
            ApartmentParts.Solid(solids, "窗", new Vector3((x0 + x1) / 2f, (sill + head) / 2f, -T / 2f), new Vector3(x1 - x0, head - sill, T));
        }

        /// <summary>雙開的自動門（關著）：鋁框的兩片玻璃門、上面的門機盒、室內側的腳踏墊。碰撞體（名字「店門」）蓋住門洞。</summary>
        static void BuildDoor(ArcadeParts parts, ArcadeMaterials m, Transform solids)
        {
            float l = S.DoorLeftX, r = S.DoorRightX, top = S.DoorHeight;
            const float jamb = 0.06f;
            parts.BoxMinMax(m.Frame, l, l + jamb, 0f, top, -T, 0.01f);
            parts.BoxMinMax(m.Frame, r - jamb, r, 0f, top, -T, 0.01f);
            parts.BoxMinMax(m.Frame, l, r, top - jamb, top, -T, 0.01f);
            float mid = (l + r) / 2f;
            const float stile = 0.045f;
            foreach ((float a, float b) in new[] { (l + jamb, mid), (mid, r - jamb) })
            {
                float d0 = -T / 2f - 0.02f, d1 = -T / 2f + 0.02f;
                parts.BoxMinMax(m.Frame, a, a + stile, 0f, top - jamb, d0, d1);
                parts.BoxMinMax(m.Frame, b - stile, b, 0f, top - jamb, d0, d1);
                parts.BoxMinMax(m.Frame, a, b, 0f, 0.10f, d0, d1);
                parts.BoxMinMax(m.Frame, a, b, top - jamb - 0.06f, top - jamb, d0, d1);
                parts.BoxMinMax(m.Glass, a + stile, b - stile, 0.10f, top - jamb - 0.06f, -T / 2f - 0.004f, -T / 2f + 0.004f);
            }
            // 門機的盒子（室內側、門的上方）和感應器
            parts.BoxMinMax(m.Frame, l - 0.10f, r + 0.10f, top, top + 0.18f, 0f, 0.14f);
            parts.BoxMinMax(m.Baseboard, mid - 0.06f, mid + 0.06f, top - 0.02f, top, 0.06f, 0.12f);
            ApartmentParts.Solid(solids, "店門", new Vector3(mid, top / 2f, -T / 2f), new Vector3(r - l, top, T));
            // 腳踏墊
            parts.BoxMinMax(m.Baseboard, l + 0.05f, r - 0.05f, 0f, 0.008f, 0.06f, 0.86f);
        }

        // ---- 後場的隔牆、兩扇門 ----

        static void BuildBackWall(ArcadeParts parts, ArcadeMaterials m, Transform solids)
        {
            float z0 = S.BackWallZ, z1 = S.BackWallZ + S.BackWallThickness;
            Wall(parts, m, solids, -HW, S.BackWallEastX, z0, z1);
            // 牆後面（後場）看不到，不做內容；兩扇關著的門（員工、廁所）貼在牆面上，沒有自己的碰撞體
            foreach ((float a0, float a1) in S.BackDoors)
            {
                const float trim = 0.045f;
                float top = S.BackDoorHeight;
                parts.BoxMinMax(m.BackDoor, a0 + trim, a1 - trim, 0.01f, top - trim, z0 - 0.03f, z0);
                parts.BoxMinMax(m.Frame, a0, a0 + trim, 0f, top, z0 - 0.04f, z0);
                parts.BoxMinMax(m.Frame, a1 - trim, a1, 0f, top, z0 - 0.04f, z0);
                parts.BoxMinMax(m.Frame, a0, a1, top - trim, top, z0 - 0.04f, z0);
                // 推板和把手
                float hx = a1 - trim - 0.10f;
                parts.BoxMinMax(m.MachineTrim, hx - 0.05f, hx + 0.05f, 0.95f, 1.25f, z0 - 0.036f, z0 - 0.03f);
                parts.Rod(m.MachineTrim, new Vector3(hx, 0.92f, z0 - 0.10f), new Vector3(hx, 1.10f, z0 - 0.10f), 0.012f, 8);
                parts.Rod(m.MachineTrim, new Vector3(hx, 0.95f, z0 - 0.03f), new Vector3(hx, 0.95f, z0 - 0.10f), 0.008f, 6);
                parts.Rod(m.MachineTrim, new Vector3(hx, 1.07f, z0 - 0.03f), new Vector3(hx, 1.07f, z0 - 0.10f), 0.008f, 6);
            }
        }

        // ---- 柱子 ----

        static void BuildColumns(ArcadeParts parts, ArcadeMaterials m, Transform solids)
        {
            for (int i = 0; i < S.Columns.Length; i++)
            {
                S.Footprint f = S.Column(i);
                parts.BoxMinMax(m.ColumnPanel, f.XMin, f.XMax, 0f, H, f.ZMin, f.ZMax);
                parts.BoxMinMax(m.Baseboard, f.XMin - 0.01f, f.XMax + 0.01f, 0f, 0.10f, f.ZMin - 0.01f, f.ZMax + 0.01f);
                // 四個角的直條霓虹（下面 0.30 到上面 2.90）
                Material neon = i == 0 ? m.NeonPink : m.NeonCyan;
                foreach (float x in new[] { f.XMin, f.XMax })
                    foreach (float z in new[] { f.ZMin, f.ZMax })
                        parts.Box(neon, new Vector3(x, 1.60f, z), new Vector3(0.035f, 2.60f, 0.035f));
                ApartmentParts.Solid(solids, f.Name, f.Center, f.Size);
            }
        }

        // ---- 天花板：風管、燈條、崁燈 ----

        static void BuildCeiling(ArcadeParts parts, ArcadeMaterials m)
        {
            // 兩條圓形的風管（沿著 z），每 2.4 公尺一組吊桿
            foreach (float x in new[] { -3.60f, 3.60f })
            {
                parts.For(m.Duct).AddCylinder(new Vector3(x, 2.78f, 0.30f), new Vector3(x, 2.78f, S.BackWallZ - 0.10f), 0.20f, 0.20f, 16, true, true);
                for (float z = 1.2f; z < S.BackWallZ - 0.3f; z += 2.4f)
                    parts.Rod(m.Duct, new Vector3(x, 2.98f, z), new Vector3(x, H, z), 0.012f, 6);
                // 出風口（往下的方形口）
                for (float z = 2.6f; z < S.BackWallZ - 0.6f; z += 4.0f)
                    parts.BoxMinMax(m.Baseboard, x - 0.12f, x + 0.12f, 2.55f, 2.60f, z - 0.12f, z + 0.12f);
            }
            // 電線架（中間走道上方，沿著 z）
            parts.BoxMinMax(m.Duct, -0.10f, 0.10f, 3.02f, 3.06f, 0.5f, S.BackWallZ - 0.2f);
            // 白色的燈條：夾娃娃機的走道上方兩條、後面兩條
            foreach (float x in new[] { -0.60f, 0.60f })
            {
                parts.BoxMinMax(m.LedWhite, x - 0.03f, x + 0.03f, H - 0.03f, H, S.CraneRowZMin - 0.2f, S.CraneRowZMax + 0.2f);
                parts.BoxMinMax(m.LedWhite, x - 0.03f, x + 0.03f, H - 0.03f, H, 10.4f, 13.0f);
            }
            // 崁燈：入口、櫃檯前、兩個休息的角落、拍貼機前
            foreach (Vector3 d in Downlights)
            {
                parts.For(m.Baseboard).AddCylinder(new Vector3(d.x, H - 0.006f, d.z), new Vector3(d.x, H, d.z), 0.075f, 0.075f, 20, true, true);
                parts.For(m.Downlight).AddCylinder(new Vector3(d.x, H - 0.010f, d.z), new Vector3(d.x, H - 0.004f, d.z), 0.058f, 0.058f, 20, true, true);
            }
            // 兩盞會投影子的燈的燈具（軌道上的投射燈）
            foreach (Vector3 p in new[] { ArcadeLighting.AisleKeyPosition, ArcadeLighting.BackKeyPosition })
            {
                parts.BoxMinMax(m.Baseboard, p.x - 0.6f, p.x + 0.6f, H - 0.04f, H, p.z - 0.02f, p.z + 0.02f);
                parts.For(m.Baseboard).AddCylinder(new Vector3(p.x, H - 0.04f, p.z), new Vector3(p.x, p.y + 0.02f, p.z), 0.055f, 0.06f, 14, true, true);
                parts.For(m.Downlight).AddCylinder(new Vector3(p.x, p.y + 0.02f, p.z), new Vector3(p.x, p.y + 0.012f, p.z), 0.045f, 0.045f, 14, true, true);
            }
        }

        /// <summary>崁燈的位置（天花板上）。</summary>
        public static readonly Vector3[] Downlights =
        {
            new Vector3(-1.2f, 0f, 1.6f), new Vector3(1.2f, 0f, 1.6f), new Vector3(-5.6f, 0f, 1.8f), new Vector3(5.9f, 0f, 1.8f),
            new Vector3(-4.4f, 0f, 5.9f), new Vector3(-5.6f, 0f, 12.2f), new Vector3(5.8f, 0f, 11.9f), new Vector3(4.35f, 0f, 13.5f),
        };

        // ---- 霓虹燈條 ----

        static void BuildNeon(ArcadeParts parts, ArcadeMaterials m)
        {
            const float t = 0.03f;
            // 西牆（粉紅）、東牆（青）：一條水平的燈條；後場的隔牆（紫）、北牆在拍貼機區的那一段（粉紅）
            parts.BoxMinMax(m.NeonPink, -HW, -HW + t, NeonY, NeonY + t, 0.3f, S.BackWallZ - 0.1f);
            parts.BoxMinMax(m.NeonCyan, HW - t, HW, NeonY, NeonY + t, 0.3f, D - 0.3f);
            parts.BoxMinMax(m.NeonViolet, -HW + 0.1f, S.BackWallEastX - 0.1f, NeonY, NeonY + t, S.BackWallZ - t, S.BackWallZ);
            parts.BoxMinMax(m.NeonPink, S.BackWallEastX + 0.1f, HW - 0.1f, NeonY + 0.15f, NeonY + 0.15f + t, D - t, D);
            // 南牆（店面）的上緣：琥珀色
            parts.BoxMinMax(m.NeonAmber, -HW + 0.2f, HW - 0.2f, 2.80f, 2.80f + t, 0f, t);
            // 牆腳的一條很暗的燈條（看得出地板和牆的交界）
            parts.BoxMinMax(m.NeonViolet, -HW, -HW + 0.02f, 0.10f, 0.12f, 0.3f, S.BackWallZ - 0.1f);
            parts.BoxMinMax(m.NeonViolet, HW - 0.02f, HW, 0.10f, 0.12f, 0.3f, D - 0.3f);
        }

        // ---- 海報（抽象的圖案，裱在有背光的框裡） ----

        static void BuildPosters(ArcadeParts parts, ArcadeMaterials m)
        {
            Poster(parts, m, new Vector3(-HW, 1.55f, 2.30f), Vector3.right, 0);
            Poster(parts, m, new Vector3(-HW, 1.55f, 9.30f), Vector3.right, 1);
            Poster(parts, m, new Vector3(HW, 1.55f, 4.10f), Vector3.left, 1);
            Poster(parts, m, new Vector3(HW, 1.55f, 8.60f), Vector3.left, 0);
            Poster(parts, m, new Vector3(-4.00f, 1.60f, S.BackWallZ), Vector3.back, 0);
        }

        /// <summary>一張海報：深色的框（0.66 × 1.26）和畫面（0.60 × 1.20）。wallPoint 在牆面上，normal 朝室內。</summary>
        static void Poster(ArcadeParts parts, ArcadeMaterials m, Vector3 wallPoint, Vector3 normal, int index)
        {
            bool onXWall = Mathf.Abs(normal.x) > 0.5f;
            Vector3 frame = onXWall ? new Vector3(0.03f, 1.26f, 0.66f) : new Vector3(0.66f, 1.26f, 0.03f);
            parts.Box(m.Frame, wallPoint + normal * 0.015f, frame);
            parts.Quad(m.Poster, wallPoint + normal * 0.031f, normal, new Vector2(0.60f, 1.20f), ArcadeMaterials.PosterUv(index));
        }
    }
}
