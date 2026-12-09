using UnityEngine;
using S = Homebound.Runtime.Locations.ArcadeSpec;
using Hue = Homebound.Runtime.Locations.ArcadeMaterials.Hue;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 三台雙人的音樂遊戲機台（背靠後場的隔牆、面向入口；尺寸見 <see cref="ArcadeSpec"/>，照太鼓的雙人機台 [T1]）：
    /// 下面是按鈕的面板（每個人一排 5 顆直徑 100 mm 的圓頂按鈕 [P1]、兩個圓形的喇叭），上面是往後仰 15 度的大螢幕（抽象的光條往下流，
    /// <see cref="ArcadeMotion"/> 慢慢移動貼圖）、螢幕前面一條不動的判定線、兩側的直條燈、最上面發光的招牌。
    /// 活動點那一台的 10 顆按鈕是自己的物件（兩組：<see cref="ArcadeSpec.RhythmPlayerButtonsName"/>、<see cref="ArcadeSpec.RhythmHeroineButtonsName"/>），
    /// 螢幕也是自己的物件（<see cref="ArcadeSpec.RhythmScreenName"/>）；其他依材質合併。旁邊是放包包的籃子。
    /// </summary>
    public static class ArcadeRhythm
    {
        public const string CabinetSolidName = "音樂遊戲的機台";

        /// <summary>每個人的 5 顆按鈕的顏色（由左到右）。</summary>
        public static readonly Hue[] ButtonHues = { Hue.Pink, Hue.Butter, Hue.Mint, Hue.BabyBlue, Hue.Lavender };

        public static Transform Build(ArcadeParts parts, ArcadeMaterials m, Transform interior, Transform solids)
        {
            Transform activity = null;
            for (int i = 0; i < S.RhythmCenterX.Length; i++)
            {
                bool isActivity = i == S.ActivityRhythmIndex;
                Transform machine = BuildCabinet(parts, m, interior, i, isActivity);
                if (isActivity) activity = machine;
                Vector3 f = S.RhythmFront(i);
                // 碰撞體：下面的面板、螢幕後面的機身、上面的招牌（螢幕和框往前斜，前面沒有碰撞體：視線看得到螢幕）
                ApartmentParts.Solid(solids, CabinetSolidName, new Vector3(f.x, S.RhythmConsoleTop / 2f, f.z + S.RhythmConsoleDepth / 2f),
                    new Vector3(S.RhythmWidth, S.RhythmConsoleTop, S.RhythmConsoleDepth));
                float backFrom = S.RhythmScreenFromFront + 0.04f;
                ApartmentParts.Solid(solids, CabinetSolidName, new Vector3(f.x, (S.RhythmConsoleTop + S.RhythmHeight) / 2f, f.z + (backFrom + S.RhythmDepth) / 2f),
                    new Vector3(S.RhythmWidth, S.RhythmHeight - S.RhythmConsoleTop, S.RhythmDepth - backFrom));
            }
            for (int i = 0; i < S.BasketStands.Length; i++) BuildBasketStand(parts, m, solids, i);
            return activity;
        }

        static Transform BuildCabinet(ArcadeParts parts, ArcadeMaterials m, Transform interior, int index, bool isActivity)
        {
            Vector3 f = S.RhythmFront(index);
            float x0 = f.x - S.RhythmWidth / 2f, x1 = f.x + S.RhythmWidth / 2f, z0 = f.z, z1 = f.z + S.RhythmDepth;
            float top = S.RhythmConsoleTop;
            Material neonA = index % 2 == 0 ? m.NeonCyan : m.NeonPink, neonB = index % 2 == 0 ? m.NeonPink : m.NeonViolet;

            // 面板（往內縮的踢腳）、面板上的黑色台面、前緣下的一條燈、兩個喇叭
            parts.BoxMinMax(m.RhythmBody, x0, x1, 0.10f, top - 0.01f, z0, z0 + S.RhythmConsoleDepth);
            parts.BoxMinMax(m.Baseboard, x0 + 0.03f, x1 - 0.03f, 0f, 0.10f, z0 + 0.06f, z1 - 0.02f);
            parts.BoxMinMax(m.PanelBlack, x0 + 0.01f, x1 - 0.01f, top - 0.01f, top, z0, z0 + S.RhythmConsoleDepth);
            parts.BoxMinMax(neonA, x0 + 0.02f, x1 - 0.02f, top - 0.04f, top - 0.025f, z0 - 0.004f, z0);
            // 面板正面下半一塊有背光的抽象圖案（真的機台這裡是彩色的裝飾面板）
            parts.Quad(m.SignArt, new Vector3(f.x, 0.25f, z0 - 0.003f), Vector3.back, new Vector2(S.RhythmWidth - 0.14f, 0.18f), ArcadeMaterials.SignUv(index + 6));
            foreach (float sx in new[] { -0.36f, 0.36f })
            {
                Vector3 c = new Vector3(f.x + sx, 0.50f, z0 - 0.002f);
                parts.For(m.SpeakerGrille).AddCylinder(c, c + Vector3.back * 0.006f, 0.085f, 0.085f, 24, false, true);
                parts.For(m.ButtonRim).AddTorus(c + Vector3.back * 0.004f, Vector3.back, 0.088f, 0.007f, 24, 6);
            }
            // 上半的機身：兩側板、螢幕後面的機身、螢幕下面的下巴、螢幕上面的眉（螢幕嵌在中間，前面是空的）
            float housingFront = z0 + 0.46f, upperTop = S.RhythmHeight - 0.16f;
            parts.BoxMinMax(m.RhythmBody, x0, x0 + 0.05f, top, upperTop, housingFront, z1);
            parts.BoxMinMax(m.RhythmBody, x1 - 0.05f, x1, top, upperTop, housingFront, z1);
            parts.BoxMinMax(m.RhythmBody, x0, x1, top, upperTop, z0 + 0.84f, z1);
            parts.BoxMinMax(m.RhythmBody, x0, x1, top, 0.99f, housingFront, z0 + 0.64f);
            parts.BoxMinMax(m.RhythmBody, x0, x1, 1.74f, upperTop, housingFront, z0 + 0.86f);
            // 兩側的直條燈
            foreach (float x in new[] { x0, x1 })
                parts.BoxMinMax(neonB, x - 0.008f, x + 0.008f, 0.12f, S.RhythmHeight - 0.02f, housingFront - 0.012f, housingFront + 0.004f);

            // 螢幕：往後仰 15 度，四周是黑色的框；判定線是螢幕前面一條不動的發光細條
            Quaternion tilt = Quaternion.Euler(S.RhythmScreenTilt, 0f, 0f);
            Vector3 screenCenter = new Vector3(f.x, S.RhythmScreenCenterY, z0 + S.RhythmScreenFromFront);
            Vector3 normal = tilt * Vector3.back, up = tilt * Vector3.up;
            parts.Box(m.PanelBlack, screenCenter - normal * 0.025f, new Vector3(S.RhythmWidth - 0.04f, S.RhythmScreenHeight + 0.14f, 0.05f), tilt);
            Rect screenUv = new Rect(0f, index * 0.31f, 1f, 0.5f);
            if (isActivity)
            {
                // 活動點那一台的螢幕是自己的物件（之後的流程可以換它的畫面）
                Transform machineRoot = ArcadeParts.Pivot(interior, S.RhythmMachineName, f, Quaternion.identity);
                ArcadeParts.Single(parts.Owned, machineRoot, S.RhythmScreenName, m.RhythmScreen, screenCenter - f + normal * 0.002f, Quaternion.identity,
                    b => b.AddQuad(Vector3.zero, normal, new Vector2(S.RhythmScreenWidth, S.RhythmScreenHeight), screenUv, up), castShadows: false);
                BuildButtons(parts, m, machineRoot, f, separate: true);
                FinishCabinet(parts, m, f, index, screenCenter, normal, up, neonA);
                return machineRoot;
            }
            parts.Quad(m.RhythmScreen, screenCenter + normal * 0.002f, normal, new Vector2(S.RhythmScreenWidth, S.RhythmScreenHeight), screenUv, up);
            BuildButtons(parts, m, null, f, separate: false);
            FinishCabinet(parts, m, f, index, screenCenter, normal, up, neonA);
            return null;
        }

        /// <summary>判定線、上面的招牌。</summary>
        static void FinishCabinet(ArcadeParts parts, ArcadeMaterials m, Vector3 f, int index, Vector3 screenCenter, Vector3 normal, Vector3 up, Material neon)
        {
            Quaternion tilt = Quaternion.LookRotation(-normal, up);
            parts.Box(m.LedWhite, screenCenter + normal * 0.006f - up * (S.RhythmScreenHeight * 0.32f), new Vector3(S.RhythmScreenWidth - 0.04f, 0.010f, 0.004f), tilt);
            float x0 = f.x - S.RhythmWidth / 2f, x1 = f.x + S.RhythmWidth / 2f;
            float signBottom = S.RhythmHeight - 0.16f;
            parts.BoxMinMax(m.RhythmBody, x0, x1, signBottom, S.RhythmHeight, f.z + 0.40f, f.z + S.RhythmDepth);
            parts.Quad(m.SignArt, new Vector3(f.x, (signBottom + S.RhythmHeight) / 2f, f.z + 0.40f - 0.002f), Vector3.back,
                new Vector2(S.RhythmWidth - 0.06f, 0.12f), ArcadeMaterials.SignUv(index + 5));
            parts.BoxMinMax(neon, x0, x1, signBottom - 0.012f, signBottom, f.z + 0.385f, f.z + 0.40f);
        }

        /// <summary>
        /// 兩組按鈕：每個人 5 顆，排成很淺的弧形（兩端的按鈕往前一點）。按鈕框是合併的；鈕面（發光的圓頂）在活動點那一台是自己的物件。
        /// </summary>
        static void BuildButtons(ArcadeParts parts, ArcadeMaterials m, Transform machineRoot, Vector3 f, bool separate)
        {
            for (int player = 0; player < 2; player++)
            {
                float side = player == 0 ? -1f : 1f;
                Transform group = null;
                if (separate)
                    group = ArcadeParts.Pivot(machineRoot, player == 0 ? S.RhythmPlayerButtonsName : S.RhythmHeroineButtonsName,
                        new Vector3(side * S.RhythmPlayerOffsetX, S.RhythmConsoleTop, S.RhythmButtonsFromFront), Quaternion.identity);
                for (int k = 0; k < S.RhythmButtonsPerPlayer; k++)
                {
                    Vector3 local = ButtonLocal(player, k);
                    Vector3 world = f + local;
                    parts.For(m.ButtonRim).AddCylinder(world + Vector3.down * 0.004f, world + Vector3.up * 0.010f, S.RhythmButtonDiameter / 2f + 0.010f, S.RhythmButtonDiameter / 2f + 0.008f, 24, false, true);
                    Vector2 uv = ArcadeMaterials.Uv(ButtonHues[k]);
                    if (separate)
                    {
                        string name = S.RhythmButtonPrefix + (player == 0 ? "player_" : "heroine_") + k;
                        ArcadeParts.Single(parts.Owned, group, name, m.ButtonGlow, local - group.localPosition + Vector3.up * 0.010f, Quaternion.identity,
                            b => b.AddDome(Vector3.zero, Vector3.up, S.RhythmButtonDiameter / 2f, 0.028f, 24, 4, uv));
                    }
                    else
                    {
                        parts.For(m.ButtonGlow).AddDome(world + Vector3.up * 0.010f, Vector3.up, S.RhythmButtonDiameter / 2f, 0.028f, 24, 4, uv);
                    }
                }
            }
        }

        /// <summary>第 player 組（0 = 玩家／左邊的 1P、1 = 她／右邊的 2P）第 k 顆按鈕的位置（機台座標：原點是面板前緣中心的地板）。</summary>
        public static Vector3 ButtonLocal(int player, int k)
        {
            float side = player == 0 ? -1f : 1f;
            float offset = k - (S.RhythmButtonsPerPlayer - 1) / 2f;
            return new Vector3(side * S.RhythmPlayerOffsetX + offset * S.RhythmButtonPitch, S.RhythmConsoleTop, S.RhythmButtonsFromFront - 0.012f * offset * offset);
        }

        // ---- 放包包的籃子 ----

        static void BuildBasketStand(ArcadeParts parts, ArcadeMaterials m, Transform solids, int index)
        {
            S.Footprint f = S.BasketStand(index);
            // 細的金屬架子（四根腳、兩層），每層一個塑膠籃
            foreach (float x in new[] { f.XMin + 0.015f, f.XMax - 0.015f })
                foreach (float z in new[] { f.ZMin + 0.015f, f.ZMax - 0.015f })
                    parts.Rod(m.MachineTrim, new Vector3(x, 0f, z), new Vector3(x, f.Height, z), 0.010f, 6);
            foreach (float y in new[] { 0.06f, 0.36f })
            {
                parts.BoxMinMax(m.MachineTrim, f.XMin, f.XMax, y - 0.012f, y, f.ZMin, f.ZMax);
                Basket(parts, m, new Vector3((f.XMin + f.XMax) / 2f, y, (f.ZMin + f.ZMax) / 2f), f.SizeX - 0.04f, f.SizeZ - 0.04f, 0.22f);
            }
            ApartmentParts.Solid(solids, f.Name, f.Center, f.Size);
        }

        /// <summary>一個塑膠籃（底、四面有長孔的側板）：底面中心、寬、深、高。</summary>
        static void Basket(ArcadeParts parts, ArcadeMaterials m, Vector3 bottom, float width, float depth, float height)
        {
            const float t = 0.008f;
            parts.Box(m.Basket, bottom + Vector3.up * (t / 2f), new Vector3(width, t, depth));
            float hx = width / 2f, hz = depth / 2f;
            // 側板：上下兩條實的、中間一排直條（看起來像有長孔）
            foreach ((Vector3 n, float along) in new[] { (Vector3.forward, width), (Vector3.back, width), (Vector3.right, depth), (Vector3.left, depth) })
            {
                Vector3 c = bottom + new Vector3(n.x * (hx - t / 2f), 0f, n.z * (hz - t / 2f));
                bool alongX = Mathf.Abs(n.z) > 0.5f;
                Vector3 bar = alongX ? new Vector3(along, 0.03f, t) : new Vector3(t, 0.03f, along);
                parts.Box(m.Basket, c + Vector3.up * 0.015f, bar);
                parts.Box(m.Basket, c + Vector3.up * (height - 0.015f), bar);
                int slats = Mathf.Max(3, Mathf.RoundToInt(along / 0.05f));
                for (int k = 0; k <= slats; k++)
                {
                    float a = -along / 2f + along * k / slats;
                    Vector3 p = c + (alongX ? new Vector3(a, 0f, 0f) : new Vector3(0f, 0f, a)) + Vector3.up * (height / 2f);
                    parts.Box(m.Basket, p, alongX ? new Vector3(0.012f, height, t) : new Vector3(t, height, 0.012f));
                }
            }
        }
    }
}
