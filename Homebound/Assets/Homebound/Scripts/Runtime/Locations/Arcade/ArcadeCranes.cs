using System.Collections.Generic;
using UnityEngine;
using S = Homebound.Runtime.Locations.ArcadeSpec;
using Hue = Homebound.Runtime.Locations.ArcadeMaterials.Hue;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 十台夾娃娃機（兩排、面對中間的走道；尺寸見 <see cref="ArcadeSpec"/>）。每一台：粉彩色的機櫃、凸出的操作面板（搖桿和一顆按鈕、投幣口）、
    /// 左下的取出口、玻璃櫃（四根細柱、前面和兩側是玻璃、背板是發光的抽象圖案）、白色的獎品台和前左角的洞（透明擋板圍著）、
    /// 頂上的白色 LED 燈條和左右的軌道、三爪的爪子、最上面發光的招牌（抽象圖案）。獎品是抽象的幾何抱枕、圓球、方塊、膠囊、甜甜圈形的軟墊（沒有玩偶、沒有臉）。
    /// <para>
    /// 效能：九台的機身、玻璃、獎品、爪子都依材質合併進同一組網格（一種材質一個 renderer）；
    /// 只有活動點那一台（東排第 3 台）的爪子、軌道、獎品、搖桿、按鈕、取出口的蓋子是自己的物件（<see cref="ArcadeCraneMachine"/>）。
    /// 碰撞體：每一台一個機身（含玻璃櫃）和一個操作面板，都在 Solids 群組。
    /// </para>
    /// </summary>
    public static class ArcadeCranes
    {
        public const string CraneSolidName = "夾娃娃機";
        public const string PanelSolidName = "夾娃娃機的操作面板";

        /// <summary>每一台機櫃的顏色（照 <see cref="ArcadeSpec.Cranes"/> 的順序：西排 5 台、東排 5 台）。</summary>
        static readonly Hue[] BodyHues = { Hue.Pink, Hue.BabyBlue, Hue.Mint, Hue.Lavender, Hue.Butter, Hue.Peach, Hue.Cyan, Hue.Lilac, Hue.Coral, Hue.SoftGreen };

        enum Theme { BigCushions, Balls, Cubes, Capsules, FlatCushions, Rings }

        static readonly Theme[] Themes = { Theme.BigCushions, Theme.Balls, Theme.Cubes, Theme.Rings, Theme.Capsules, Theme.FlatCushions, Theme.Balls, Theme.Cubes, Theme.BigCushions, Theme.Rings };

        /// <summary>獎品的顏色組（每一台挑三種）。</summary>
        static readonly Hue[][] PrizeSets =
        {
            new[] { Hue.Pink, Hue.Cream, Hue.Lavender }, new[] { Hue.Butter, Hue.Mint, Hue.BabyBlue }, new[] { Hue.Coral, Hue.Peach, Hue.White },
            new[] { Hue.Lilac, Hue.Cyan, Hue.Cream }, new[] { Hue.SoftGreen, Hue.Butter, Hue.Pink }, new[] { Hue.BabyBlue, Hue.White, Hue.Lavender },
        };

        public static ArcadeCraneMachine Build(ArcadeParts parts, ArcadeMaterials m, Transform interior, Transform solids, System.Random random)
        {
            ArcadeCraneMachine activity = null;
            Material[] trims = { m.NeonPink, m.NeonCyan, m.NeonViolet };
            for (int i = 0; i < S.Cranes.Length; i++)
            {
                S.CraneSlot s = S.Cranes[i];
                Hue body = BodyHues[i % BodyHues.Length];
                BuildBody(parts, m, s, body, trims[i % trims.Length], i);
                if (s.IsActivity)
                {
                    activity = BuildActivityMachine(parts, m, interior, s);
                }
                else
                {
                    BuildStaticMechanism(parts, m, s, body);
                    BuildPrizes(parts, m, s, Themes[i % Themes.Length], PrizeSets[i % PrizeSets.Length], random);
                }
                Quaternion rot = s.Rotation;
                ApartmentParts.Solid(solids, CraneSolidName, s.ToWorld(new Vector3(0f, S.CraneHeight / 2f, S.CraneDepth / 2f)),
                    new Vector3(S.CraneWidth, S.CraneHeight, S.CraneDepth), rot);
                ApartmentParts.Solid(solids, PanelSolidName, s.ToWorld(new Vector3(S.CranePanelCenterX, (S.CranePanelTop + 0.74f) / 2f, -S.CranePanelProtrusion / 2f)),
                    new Vector3(S.CranePanelWidth, S.CranePanelTop - 0.74f, S.CranePanelProtrusion), rot);
            }
            // 兌幣機靠在兩排靠入口的那一端
            for (int row = 0; row < 2; row++) BuildExchanger(parts, m, solids, row);
            return activity;
        }

        // ---- 機台座標的小工具 ----

        static void Box(ArcadeParts parts, Material material, S.CraneSlot s, float x0, float x1, float y0, float y1, float z0, float z1, Vector2? uv = null)
        {
            var local = new Vector3((x0 + x1) / 2f, (y0 + y1) / 2f, (z0 + z1) / 2f);
            parts.For(material).AddBox(s.ToWorld(local), s.Rotation, new Vector3(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0), Mathf.Abs(z1 - z0)), 1f, uv);
        }

        static Vector3 W(S.CraneSlot s, float x, float y, float z) => s.ToWorld(new Vector3(x, y, z));

        // ---- 機身 ----

        static void BuildBody(ArcadeParts parts, ArcadeMaterials m, S.CraneSlot s, Hue hue, Material neon, int index)
        {
            Vector2 color = ArcadeMaterials.Uv(hue);
            const float hw = S.CraneWidth / 2f, d = S.CraneDepth;
            // 機櫃（洞的正下方挖空到 0.60：從洞看下去是暗的滑道）、踢腳、正面的一條燈
            Rect hole = S.CraneHole;
            Box(parts, m.MachineBody, s, -hw, hole.xMin, 0.08f, S.CraneBaseTop, 0f, d, color);
            Box(parts, m.MachineBody, s, hole.xMax, hw, 0.08f, S.CraneBaseTop, 0f, d, color);
            Box(parts, m.MachineBody, s, hole.xMin, hole.xMax, 0.08f, S.CraneBaseTop, 0f, hole.yMin, color);
            Box(parts, m.MachineBody, s, hole.xMin, hole.xMax, 0.08f, S.CraneBaseTop, hole.yMax, d, color);
            Box(parts, m.MachineBody, s, hole.xMin, hole.xMax, 0.08f, 0.60f, hole.yMin, hole.yMax, color);
            Box(parts, m.Baseboard, s, -hw + 0.02f, hw - 0.02f, 0f, 0.08f, 0.03f, d - 0.03f);
            Box(parts, neon, s, -hw + 0.02f, hw - 0.02f, 0.62f, 0.635f, -0.006f, 0f);

            // 取出口：深色的開口、金屬框；蓋子（透明）活動點那一台另外做
            float ex0 = S.CraneExitCenterX - S.CraneExitWidth / 2f, ex1 = S.CraneExitCenterX + S.CraneExitWidth / 2f;
            Box(parts, m.ChuteDark, s, ex0, ex1, S.CraneExitBottom, S.CraneExitTop, -0.004f, 0.02f);
            Box(parts, m.MachineTrim, s, ex0 - 0.02f, ex1 + 0.02f, S.CraneExitBottom - 0.02f, S.CraneExitBottom, -0.012f, 0f);
            Box(parts, m.MachineTrim, s, ex0 - 0.02f, ex1 + 0.02f, S.CraneExitTop, S.CraneExitTop + 0.02f, -0.012f, 0f);
            Box(parts, m.MachineTrim, s, ex0 - 0.02f, ex0, S.CraneExitBottom, S.CraneExitTop, -0.012f, 0f);
            Box(parts, m.MachineTrim, s, ex1, ex1 + 0.02f, S.CraneExitBottom, S.CraneExitTop, -0.012f, 0f);
            if (!s.IsActivity) Box(parts, m.Acrylic, s, ex0 + 0.01f, ex1 - 0.01f, S.CraneExitBottom + 0.01f, S.CraneExitTop - 0.01f, -0.010f, -0.006f);

            // 操作面板：凸出的台子、黑色的面板、投幣口
            float px0 = S.CranePanelCenterX - S.CranePanelWidth / 2f, px1 = S.CranePanelCenterX + S.CranePanelWidth / 2f;
            Box(parts, m.MachineBody, s, px0, px1, 0.74f, S.CranePanelTop - 0.005f, -S.CranePanelProtrusion, 0f, color);
            Box(parts, m.PanelBlack, s, px0 + 0.005f, px1 - 0.005f, S.CranePanelTop - 0.005f, S.CranePanelTop, -S.CranePanelProtrusion + 0.005f, 0f);
            Box(parts, m.MachineTrim, s, px1 - 0.12f, px1 - 0.04f, 0.77f, 0.89f, -S.CranePanelProtrusion - 0.005f, -S.CranePanelProtrusion);
            Box(parts, m.ChuteDark, s, px1 - 0.085f, px1 - 0.075f, 0.79f, 0.87f, -S.CranePanelProtrusion - 0.007f, -S.CranePanelProtrusion - 0.005f);
            // 搖桿的底座、按鈕的框（活動點那一台的搖桿和按鈕本身是自己的物件）
            Vector3 stick = S.CraneJoystickLocal, button = S.CraneButtonLocal;
            parts.For(m.PanelBlack).AddCylinder(W(s, stick.x, stick.y - 0.001f, stick.z), W(s, stick.x, stick.y + 0.006f, stick.z), 0.032f, 0.030f, 16, false, true);
            parts.For(m.MachineTrim).AddTorus(W(s, button.x, button.y + 0.004f, button.z), s.Rotation * Vector3.up, 0.030f, 0.006f, 16, 6);
            if (!s.IsActivity)
            {
                parts.Rod(m.MachineTrim, W(s, stick.x, stick.y, stick.z), W(s, stick.x, stick.y + 0.075f, stick.z), 0.006f, 8);
                parts.For(m.ButtonGlow).AddEllipsoid(W(s, stick.x, stick.y + 0.088f, stick.z), Quaternion.identity, Vector3.one * 0.019f, 12, 6, ArcadeMaterials.Uv(Hue.Red));
                parts.For(m.ButtonGlow).AddDome(W(s, button.x, button.y + 0.004f, button.z), s.Rotation * Vector3.up, 0.025f, 0.014f, 16, 3, ArcadeMaterials.Uv(Hue.Yellow));
            }

            // 玻璃櫃：四根柱子、上下的橫框、前面和兩側的玻璃、背板
            float top = S.CraneCaseTop, bottom = S.CraneBaseTop;
            foreach (float x in new[] { -hw + 0.015f, hw - 0.015f })
            {
                Box(parts, m.MachineTrim, s, x - 0.015f, x + 0.015f, bottom, top, 0f, 0.03f);
                Box(parts, m.MachineTrim, s, x - 0.015f, x + 0.015f, bottom, top, d - 0.06f, d - 0.03f);
            }
            Box(parts, m.MachineTrim, s, -hw, hw, bottom, bottom + 0.04f, 0f, 0.03f);
            Box(parts, m.MachineTrim, s, -hw, hw, top - 0.04f, top, 0f, 0.03f);
            Box(parts, m.CraneGlass, s, -hw + 0.03f, hw - 0.03f, bottom + 0.04f, top - 0.04f, 0.010f, 0.016f);
            foreach (float x in new[] { -hw + 0.006f, hw - 0.006f })
                Box(parts, m.CraneGlass, s, x - 0.003f, x + 0.003f, bottom + 0.04f, top - 0.04f, 0.03f, d - 0.06f);
            // 背板：外面是機身的顏色，裡面是發光的圖案
            Box(parts, m.MachineBody, s, -hw, hw, bottom, top, d - 0.03f, d, color);
            parts.Quad(m.CraneBackdrop, W(s, 0f, (bottom + 0.04f + top - 0.04f) / 2f, d - 0.031f), s.Rotation * Vector3.back,
                new Vector2(S.CraneWidth - 0.06f, top - bottom - 0.08f), ArcadeMaterials.BackdropUv(index), s.Rotation * Vector3.up);

            // 獎品台（中間挖掉洞）、洞的內壁和底、透明擋板
            Rect h = S.CraneHole;
            float bed0 = bottom, bed1 = S.CraneBedHeight;
            Box(parts, m.CraneBed, s, -hw + 0.03f, hw - 0.03f, bed0, bed1, h.yMax, d - 0.03f);
            Box(parts, m.CraneBed, s, h.xMax, hw - 0.03f, bed0, bed1, 0.016f, h.yMax);
            Box(parts, m.CraneBed, s, -hw + 0.03f, h.xMin, bed0, bed1, 0.016f, h.yMax);
            Box(parts, m.CraneBed, s, h.xMin, h.xMax, bed0, bed1, 0.016f, h.yMin);
            Box(parts, m.ChuteDark, s, h.xMin, h.xMax, 0.60f, 0.62f, h.yMin, h.yMax);
            Box(parts, m.ChuteDark, s, h.xMin, h.xMin + 0.01f, 0.62f, bed0, h.yMin, h.yMax);
            Box(parts, m.ChuteDark, s, h.xMax - 0.01f, h.xMax, 0.62f, bed0, h.yMin, h.yMax);
            Box(parts, m.ChuteDark, s, h.xMin, h.xMax, 0.62f, bed0, h.yMax - 0.01f, h.yMax);
            Box(parts, m.ChuteDark, s, h.xMin, h.xMax, 0.62f, bed0, h.yMin, h.yMin + 0.01f);
            Box(parts, m.Acrylic, s, h.xMax, h.xMax + 0.006f, bed1, bed1 + S.CraneHoleGuardHeight, h.yMin, h.yMax + 0.006f);
            Box(parts, m.Acrylic, s, h.xMin, h.xMax, bed1, bed1 + S.CraneHoleGuardHeight, h.yMax, h.yMax + 0.006f);

            // 頂上：白色的 LED 燈條（照亮獎品）、左右的軌道
            Box(parts, m.LedWhite, s, -hw + 0.04f, hw - 0.04f, top - 0.055f, top - 0.04f, 0.03f, 0.06f);
            Box(parts, m.LedWhite, s, -hw + 0.04f, hw - 0.04f, top - 0.055f, top - 0.04f, d - 0.10f, d - 0.07f);
            foreach (float x in new[] { -0.44f, 0.44f })
                Box(parts, m.MachineTrim, s, x - 0.012f, x + 0.012f, S.CraneGantryY, S.CraneGantryY + 0.02f, 0.05f, d - 0.07f);

            // 招牌：機身顏色的盒子、正面發光的圖案、下緣一條霓虹
            Box(parts, m.MachineBody, s, -hw - 0.02f, hw + 0.02f, top, S.CraneHeight, -0.04f, d, color);
            parts.Quad(m.SignArt, W(s, 0f, (top + S.CraneHeight) / 2f, -0.041f), s.Rotation * Vector3.back,
                new Vector2(S.CraneWidth, S.CraneHeight - top - 0.03f), ArcadeMaterials.SignUv(index), s.Rotation * Vector3.up);
            Box(parts, neon, s, -hw - 0.02f, hw + 0.02f, top - 0.012f, top, -0.044f, -0.03f);
            // 玻璃櫃正面兩側的直條燈
            foreach (float x in new[] { -hw - 0.004f, hw + 0.004f })
                Box(parts, neon, s, x - 0.006f, x + 0.006f, bottom + 0.04f, top - 0.04f, -0.008f, 0.004f);
        }

        // ---- 九台的爪子和軌道（合併） ----

        static void BuildStaticMechanism(ArcadeParts parts, ArcadeMaterials m, S.CraneSlot s, Hue hue)
        {
            Vector2 home = S.CraneClawHome;
            float gy = S.CraneGantryY;
            Box(parts, m.MachineTrim, s, -0.44f, 0.44f, gy - 0.025f, gy, home.y - 0.02f, home.y + 0.02f);
            Box(parts, m.PanelBlack, s, home.x - 0.04f, home.x + 0.04f, gy - 0.075f, gy - 0.025f, home.y - 0.035f, home.y + 0.035f);
            float hub = S.CraneClawRestY;
            parts.Rod(m.MachineTrim, W(s, home.x, gy - 0.075f, home.y), W(s, home.x, hub + 0.05f, home.y), 0.004f, 6);
            ArcadeMeshBuilder gold = parts.For(m.ClawGold);
            Quaternion rot = s.Rotation;
            ClawHub(gold, parts.For(m.PanelBlack), W(s, home.x, hub, home.y), rot);
            for (int k = 0; k < 3; k++)
            {
                float a = k * 120f + 90f;
                Quaternion armRot = rot * Quaternion.Euler(0f, a, 0f);
                Vector3 pivot = W(s, home.x, hub - 0.03f, home.y) + armRot * new Vector3(0f, 0f, 0.028f);
                ClawArm(gold, parts.For(m.PanelBlack), pivot, armRot * Quaternion.Euler(-S.CraneClawOpenDegrees * 0.3f, 0f, 0f));
            }
        }

        /// <summary>爪子的轉軸（金色的圓柱和上面黑色的馬達蓋）：center 是轉軸中心。</summary>
        static void ClawHub(ArcadeMeshBuilder gold, ArcadeMeshBuilder dark, Vector3 center, Quaternion rot)
        {
            Vector3 up = rot * Vector3.up;
            gold.AddCylinder(center - up * 0.035f, center + up * 0.025f, 0.034f, 0.036f, 16, true, true);
            dark.AddCylinder(center + up * 0.025f, center + up * 0.055f, 0.040f, 0.030f, 16, false, true);
            gold.AddTorus(center - up * 0.032f, up, 0.030f, 0.006f, 16, 5);
        }

        /// <summary>
        /// 一支爪：從轉軸（pivot）往下、往外到手肘，再往內彎到爪尖，爪尖有黑色的止滑墊。armRot 的 +Z 是往外、−Y 是往下。
        /// 用在合併的網格（pivot、armRot 是世界座標）和活動點那一台自己的物件（pivot = 原點）。
        /// </summary>
        static void ClawArm(ArcadeMeshBuilder gold, ArcadeMeshBuilder dark, Vector3 pivot, Quaternion armRot)
        {
            Vector3 elbow = pivot + armRot * new Vector3(0f, -0.10f, 0.045f);
            Vector3 tip = pivot + armRot * new Vector3(0f, -S.CraneClawArmLength, 0.012f);
            gold.AddCylinder(pivot, elbow, 0.0065f, 0.006f, 8, true, true);
            gold.AddCylinder(elbow, tip, 0.006f, 0.005f, 8, true, true);
            gold.AddEllipsoid(elbow, armRot, new Vector3(0.008f, 0.008f, 0.008f), 8, 4);
            dark.AddEllipsoid(tip, armRot, new Vector3(0.010f, 0.016f, 0.008f), 8, 4);
        }

        // ---- 九台的獎品（合併） ----

        static void BuildPrizes(ArcadeParts parts, ArcadeMaterials m, S.CraneSlot s, Theme theme, Hue[] hues, System.Random random)
        {
            ArcadeMeshBuilder b = parts.For(m.Prize);
            var placed = new List<(Vector2 p, float r)>();
            int count;
            switch (theme)
            {
                case Theme.BigCushions: count = 4; break;
                case Theme.Balls: count = 12; break;
                case Theme.Cubes: count = 9; break;
                case Theme.Capsules: count = 8; break;
                case Theme.FlatCushions: count = 6; break;
                default: count = 7; break;
            }
            for (int k = 0; k < count; k++)
            {
                Hue hue = hues[k % hues.Length];
                (Vector3 radii, float exponent, bool ring) = Shape(theme, k, random);
                float footprint = Mathf.Max(radii.x, radii.z) * (ring ? 1.4f : 1f);
                if (!TryPlace(placed, footprint, random, out Vector2 p)) continue;
                float yaw = (float)random.NextDouble() * 360f;
                float tilt = (float)(random.NextDouble() - 0.5) * 16f;
                Quaternion local = Quaternion.Euler(tilt, yaw, 0f);
                float lift = ring ? radii.y : radii.y;
                Vector3 center = W(s, p.x, S.CraneBedHeight + lift, p.y);
                Quaternion rot = s.Rotation * local;
                if (ring) b.AddTorus(center, rot * Vector3.up, radii.x, radii.y, 18, 8, ArcadeMaterials.Uv(hue));
                else b.AddRoundedBlob(center, rot, radii, exponent, 14, 8, ArcadeMaterials.Uv(hue));
            }
        }

        /// <summary>一種獎品的形狀：三軸半徑、超橢球的指數（2 = 圓、越大越方）、是不是甜甜圈形（radii.x 是環的半徑、radii.y 是管的半徑）。</summary>
        static (Vector3 radii, float exponent, bool ring) Shape(Theme theme, int k, System.Random random)
        {
            float jitter = 1f + (float)(random.NextDouble() - 0.5) * 0.15f;
            switch (theme)
            {
                case Theme.BigCushions:
                    return k < 2 ? (new Vector3(0.16f, 0.075f, 0.16f) * jitter, 3f, false) : (new Vector3(0.10f, 0.055f, 0.10f) * jitter, 3f, false);
                case Theme.Balls:
                    return (Vector3.one * (0.065f + 0.02f * (float)random.NextDouble()), 2f, false);
                case Theme.Cubes:
                    return (Vector3.one * 0.08f * jitter, 6f, false);
                case Theme.Capsules:
                    return (new Vector3(0.10f, 0.055f, 0.055f) * jitter, 2.2f, false);
                case Theme.FlatCushions:
                    return (new Vector3(0.13f, 0.045f, 0.13f) * jitter, 4f, false);
                default:
                    return (new Vector3(0.075f * jitter, 0.040f, 0f), 2f, true);
            }
        }

        /// <summary>在獎品台上找一個不和別的獎品、洞、擋板重疊的位置（試 40 次，找不到就不放）。p 是機台座標的 (x, z)。</summary>
        static bool TryPlace(List<(Vector2 p, float r)> placed, float radius, System.Random random, out Vector2 p)
        {
            const float hw = S.CraneWidth / 2f - 0.04f;
            for (int attempt = 0; attempt < 40; attempt++)
            {
                p = new Vector2(Mathf.Lerp(-hw + radius, hw - radius, (float)random.NextDouble()), Mathf.Lerp(0.05f + radius, S.CraneDepth - 0.08f - radius, (float)random.NextDouble()));
                if (!ClearOfHole(p, radius)) continue;
                bool free = true;
                foreach ((Vector2 q, float r) in placed)
                    if ((p - q).magnitude < (radius + r) * 0.92f) { free = false; break; }
                if (!free) continue;
                placed.Add((p, radius));
                return true;
            }
            p = Vector2.zero;
            return false;
        }

        /// <summary>這個位置的獎品不會壓到洞和擋板（離洞的範圍至少 radius + 3 公分）。</summary>
        public static bool ClearOfHole(Vector2 p, float radius)
        {
            Rect h = S.CraneHole;
            float dx = Mathf.Max(Mathf.Max(h.xMin - p.x, 0f), p.x - (h.xMax + 0.006f));
            float dz = Mathf.Max(Mathf.Max(h.yMin - p.y, 0f), p.y - (h.yMax + 0.006f));
            return Mathf.Sqrt(dx * dx + dz * dz) >= radius + 0.03f;
        }

        // ---- 活動點那一台：之後可以玩的結構 ----

        /// <summary>活動點那一台的七個獎品（機台座標的位置、形狀、顏色）：都在洞外面、彼此不重疊。</summary>
        public static readonly (string kind, Vector3 position, Vector3 radii, float exponent, float yaw, Hue hue)[] ActivityPrizes =
        {
            ("抱枕", new Vector3(0.22f, 0f, 0.80f), new Vector3(0.155f, 0.075f, 0.155f), 3f, 20f, Hue.Pink),
            ("抱枕", new Vector3(-0.22f, 0f, 0.79f), new Vector3(0.150f, 0.072f, 0.150f), 3f, -14f, Hue.Lavender),
            ("圓球", new Vector3(0.31f, 0f, 0.42f), new Vector3(0.075f, 0.075f, 0.075f), 2f, 0f, Hue.Butter),
            ("圓球", new Vector3(0.10f, 0f, 0.35f), new Vector3(0.070f, 0.070f, 0.070f), 2f, 0f, Hue.Mint),
            ("圓球", new Vector3(-0.02f, 0f, 0.56f), new Vector3(0.065f, 0.065f, 0.065f), 2f, 0f, Hue.BabyBlue),
            ("方塊", new Vector3(0.27f, 0f, 0.17f), new Vector3(0.075f, 0.075f, 0.075f), 6f, 25f, Hue.Cream),
            ("方塊", new Vector3(-0.30f, 0f, 0.52f), new Vector3(0.072f, 0.072f, 0.072f), 6f, -10f, Hue.Coral),
        };

        static ArcadeCraneMachine BuildActivityMachine(ArcadeParts parts, ArcadeMaterials m, Transform interior, S.CraneSlot s)
        {
            ApartmentOwnedAssets owned = parts.Owned;
            var root = new GameObject(S.CraneMachineName).transform;
            root.SetParent(interior, false);
            root.SetPositionAndRotation(s.Front, s.Rotation);
            var machine = root.gameObject.AddComponent<ArcadeCraneMachine>();

            Vector2 home = S.CraneClawHome;
            float gy = S.CraneGantryY;
            // 橫樑（沿著 Z 移動）→ 台車（沿著 X 移動）→ 吊線、爪子 → 三支爪
            Transform railZ = ArcadeParts.Single(owned, root, S.CraneRailZName, m.MachineTrim, new Vector3(0f, gy, home.y), Quaternion.identity,
                b => b.AddBox(new Vector3(0f, -0.0125f, 0f), Quaternion.identity, new Vector3(0.88f, 0.025f, 0.04f))).transform;
            Transform railX = ArcadeParts.Single(owned, railZ, S.CraneRailXName, m.PanelBlack, new Vector3(home.x, 0f, 0f), Quaternion.identity,
                b => b.AddBox(new Vector3(0f, -0.05f, 0f), Quaternion.identity, new Vector3(0.08f, 0.05f, 0.07f))).transform;
            float cableTop = 0.075f;
            float cableLength = gy - cableTop - (S.CraneClawRestY + 0.05f);
            Transform cable = ArcadeParts.Single(owned, railX, S.CraneCableName, m.MachineTrim, new Vector3(0f, -cableTop, 0f), Quaternion.identity,
                b => b.AddCylinder(Vector3.zero, Vector3.down, 0.004f, 0.004f, 6, false, false), castShadows: false).transform;
            cable.localScale = new Vector3(1f, cableLength, 1f);
            Transform claw = ArcadeParts.Single(owned, railX, S.CraneClawName, m.ClawGold, new Vector3(0f, S.CraneClawRestY - gy, 0f), Quaternion.identity,
                b => ClawHub(b, b, Vector3.zero, Quaternion.identity)).transform;
            var arms = new Transform[3];
            for (int k = 0; k < 3; k++)
            {
                float a = k * 120f + 90f;
                Quaternion armYaw = Quaternion.Euler(0f, a, 0f);
                Vector3 pivot = new Vector3(0f, -0.03f, 0f) + armYaw * new Vector3(0f, 0f, 0.028f);
                // 平常微微張開（之後的玩法繞自己的 X 軸轉：0 度收起、CraneClawOpenDegrees 全開）
                arms[k] = ArcadeParts.Single(owned, claw, S.CraneClawArmPrefix + k, m.ClawGold, pivot, armYaw * Quaternion.Euler(-S.CraneClawOpenDegrees * 0.3f, 0f, 0f),
                    b => ClawArm(b, b, Vector3.zero, Quaternion.identity)).transform;
            }

            // 獎品：每一個是自己的物件（之後可以各自加剛體）
            Transform prizes = ArcadeParts.Pivot(root, S.CranePrizesName, Vector3.zero, Quaternion.identity);
            for (int k = 0; k < ActivityPrizes.Length; k++)
            {
                (string _, Vector3 p, Vector3 radii, float exponent, float yaw, Hue hue) = ActivityPrizes[k];
                Vector2 uv = ArcadeMaterials.Uv(hue);
                ArcadeParts.Single(owned, prizes, S.CranePrizePrefix + k, m.Prize, new Vector3(p.x, S.CraneBedHeight + radii.y, p.z), Quaternion.Euler(0f, yaw, 0f),
                    b => b.AddRoundedBlob(Vector3.zero, Quaternion.identity, radii, exponent, 16, 10, uv));
            }

            // 搖桿（樞紐在底部）和按鈕
            Transform joystick = ArcadeParts.Single(owned, root, S.CraneJoystickName, m.MachineTrim, S.CraneJoystickLocal, Quaternion.identity,
                b => b.AddCylinder(Vector3.zero, new Vector3(0f, 0.075f, 0f), 0.006f, 0.006f, 8, true, true)).transform;
            ArcadeParts.Single(owned, joystick, "crane_joystick_ball", m.ButtonGlow, new Vector3(0f, 0.088f, 0f), Quaternion.identity,
                b => b.AddEllipsoid(Vector3.zero, Quaternion.identity, Vector3.one * 0.019f, 12, 6, ArcadeMaterials.Uv(Hue.Red)));
            Transform button = ArcadeParts.Single(owned, root, S.CraneButtonName, m.ButtonGlow, S.CraneButtonLocal + new Vector3(0f, 0.004f, 0f), Quaternion.identity,
                b => b.AddDome(Vector3.zero, Vector3.up, 0.025f, 0.014f, 16, 3, ArcadeMaterials.Uv(Hue.Yellow))).transform;

            // 洞、取出口（蓋子的樞紐在上緣）
            Rect h = S.CraneHole;
            Transform hole = ArcadeParts.Pivot(root, S.CraneHoleName, new Vector3(h.center.x, S.CraneBedHeight, h.center.y), Quaternion.identity);
            Transform exit = ArcadeParts.Pivot(root, S.CraneExitName, new Vector3(S.CraneExitCenterX, (S.CraneExitBottom + S.CraneExitTop) / 2f, -0.01f), Quaternion.identity);
            float flapHeight = S.CraneExitTop - S.CraneExitBottom - 0.02f;
            Transform flap = ArcadeParts.Single(owned, exit, S.CraneExitFlapName, m.Acrylic, new Vector3(0f, (S.CraneExitTop - S.CraneExitBottom) / 2f - 0.01f, 0f), Quaternion.identity,
                b => b.AddBox(new Vector3(0f, -flapHeight / 2f, 0f), Quaternion.identity, new Vector3(S.CraneExitWidth - 0.02f, flapHeight, 0.004f)), castShadows: false).transform;

            machine.Setup(railZ, railX, claw, cable, arms, prizes, joystick, button, hole, exit, flap);
            return machine;
        }

        // ---- 兌幣機 ----

        static void BuildExchanger(ArcadeParts parts, ArcadeMaterials m, Transform solids, int row)
        {
            S.Footprint f = S.Exchanger(row);
            float x0 = f.XMin, x1 = f.XMax, z0 = f.ZMin, z1 = f.ZMax;
            // 機身（金屬）、正面（朝入口，−Z）：發光的小螢幕、紙鈔口、出幣口
            parts.BoxMinMax(m.Exchanger, x0, x1, 0.05f, f.Height, z0, z1);
            parts.BoxMinMax(m.Baseboard, x0 + 0.02f, x1 - 0.02f, 0f, 0.05f, z0 + 0.02f, z1 - 0.02f);
            float cx = (x0 + x1) / 2f;
            parts.Quad(m.ExchangerScreen, new Vector3(cx, 1.16f, z0 - 0.002f), Vector3.back, new Vector2(0.20f, 0.10f), new Rect(0f, 0f, 1f, 1f));
            parts.BoxMinMax(m.PanelBlack, cx - 0.10f, cx + 0.10f, 0.96f, 1.02f, z0 - 0.01f, z0);
            parts.BoxMinMax(m.ChuteDark, cx - 0.07f, cx + 0.07f, 0.98f, 0.99f, z0 - 0.012f, z0 - 0.01f);
            parts.BoxMinMax(m.ChuteDark, cx - 0.09f, cx + 0.09f, 0.40f, 0.56f, z0 - 0.02f, z0);
            parts.BoxMinMax(m.MachineTrim, cx - 0.10f, cx + 0.10f, 0.38f, 0.40f, z0 - 0.05f, z0);
            // 頂上一條燈
            parts.BoxMinMax(m.NeonAmber, x0, x1, f.Height - 0.03f, f.Height, z0 - 0.005f, z0);
            ApartmentParts.Solid(solids, f.Name, f.Center, f.Size);
        }
    }
}
