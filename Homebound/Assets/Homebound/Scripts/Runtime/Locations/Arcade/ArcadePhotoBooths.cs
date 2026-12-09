using UnityEngine;
using S = Homebound.Runtime.Locations.ArcadeSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 兩台拍貼機（東北角，中間夾著一條小走道；尺寸 W1,800×D3,000×H2,300 [S1]）。每一台從南到北：
    /// <list type="number">
    /// <item>背景板：外面（朝店內）是花形和圓點的圖案、一個霓虹的圓環、上面的招牌；裡面是發光的柔光板（粉白，不是鏡子、沒有影像）。</item>
    /// <item>拍照的空間（深 1.56）：白色的牆和地板、天花板一整片燈；側面的入口布簾綁在兩邊、上面一小段垂簾。</item>
    /// <item>鏡頭和燈的那一面：中間的鏡頭（高 1.55）、下面的小螢幕（抽象的圖案，不做鏡像）、上面和左右的大片燈板、腰的高度一片反光板、放東西的小台子。</item>
    /// <item>後面的塗鴉區：布簾拉上（看不到裡面）。</item>
    /// </list>
    /// 外觀沒有人像（真的拍貼機外面是模特兒的大照片，這裡全部換成花紋和色塊）。
    /// 活動點那一台（東邊）的鏡頭位置、背景板、小螢幕是自己的物件（<see cref="ArcadeSpec.PhotoLensName"/> 等），其他依材質合併。
    /// 碰撞體（名字「拍貼機」）：背景板、兩側的牆（入口那一段除外）、鏡頭的機身和塗鴉區。
    /// </summary>
    public static class ArcadePhotoBooths
    {
        public const string BoothSolidName = "拍貼機";

        public static Transform Build(ArcadeParts parts, ArcadeMaterials m, Transform interior, Transform solids)
        {
            Transform activity = null;
            for (int i = 0; i < S.Booths.Length; i++)
            {
                S.BoothSlot b = S.Booths[i];
                Material panel = i == 0 ? m.BoothPanelA : m.BoothPanelB;
                Material curtain = i == 0 ? m.CurtainA : m.CurtainB;
                Transform root = b.IsActivity ? ArcadeParts.Pivot(interior, S.PhotoBoothName, b.Origin, Quaternion.identity) : null;
                BuildBooth(parts, m, solids, b, panel, curtain, i == 0 ? m.NeonPink : m.NeonCyan, i, root);
                if (b.IsActivity) activity = root;
            }
            BuildAlleySign(parts, m);
            return activity;
        }

        static void Box(ArcadeParts parts, Material material, S.BoothSlot b, float x0, float x1, float y0, float y1, float z0, float z1)
        {
            Vector3 o = b.Origin;
            parts.BoxMinMax(material, o.x + x0, o.x + x1, y0, y1, o.z + z0, o.z + z1);
        }

        static void Solid(Transform solids, S.BoothSlot b, float x0, float x1, float y0, float y1, float z0, float z1)
        {
            Vector3 o = b.Origin;
            ApartmentParts.Solid(solids, BoothSolidName, new Vector3(o.x + (x0 + x1) / 2f, (y0 + y1) / 2f, o.z + (z0 + z1) / 2f), new Vector3(x1 - x0, y1 - y0, z1 - z0));
        }

        static void BuildBooth(ArcadeParts parts, ArcadeMaterials m, Transform solids, S.BoothSlot b, Material panel, Material curtain, Material neon, int index, Transform activityRoot)
        {
            const float hw = S.PhotoBoothWidth / 2f, wall = S.PhotoSideWall, height = S.PhotoBoothHeight;
            float back = -S.PhotoBackdropThickness, shoot = S.PhotoShootDepth, camEnd = shoot + S.PhotoCameraUnitDepth, end = S.PhotoBoothDepth + back;
            Vector3 o = b.Origin;

            // 1. 背景板：外面有圖案、裡面是白框和發光的柔光板
            Box(parts, panel, b, -hw, hw, 0f, height, back, back + 0.04f);
            Box(parts, m.BoothInterior, b, -hw + wall, hw - wall, 0f, height - 0.04f, back + 0.04f, 0f);
            var backdropSize = new Vector2(S.PhotoBoothWidth - 2f * wall - 0.06f, 2.10f);
            Vector3 backdropCenter = new Vector3(0f, 1.10f, 0.002f);
            if (activityRoot != null)
                ArcadeParts.Single(parts.Owned, activityRoot, S.PhotoBackdropName, m.BoothBackdrop, backdropCenter, Quaternion.identity,
                    bb => bb.AddQuad(Vector3.zero, Vector3.forward, backdropSize, new Rect(0f, 0f, 1f, 1f)), castShadows: false);
            else
                parts.Quad(m.BoothBackdrop, o + backdropCenter, Vector3.forward, backdropSize, new Rect(0f, 0f, 1f, 1f));
            // 背景板外面：霓虹的圓環、上面的招牌
            parts.For(neon).AddTorus(o + new Vector3(0f, 1.30f, back - 0.012f), Vector3.back, 0.50f, 0.012f, 40, 6);
            Box(parts, panel, b, -hw + 0.05f, hw - 0.05f, height, height + 0.32f, back, back + 0.10f);
            parts.Quad(m.SignArt, o + new Vector3(0f, height + 0.16f, back - 0.001f), Vector3.back, new Vector2(S.PhotoBoothWidth - 0.16f, 0.26f), ArcadeMaterials.SignUv(index + 2));
            Solid(solids, b, -hw, hw, 0f, height, back, 0f);

            // 2. 拍照空間的兩側牆（入口那一側留出入口）、屋頂和天花板的燈、地板
            for (int side = -1; side <= 1; side += 2)
            {
                bool entrance = (side > 0) == b.EntranceOnRight;
                float xOut = side * hw, xMid = side * (hw - wall / 2f), xIn = side * (hw - wall);
                if (entrance)
                {
                    SideWall(parts, m, solids, b, panel, xOut, xMid, xIn, 0f, height, 0f, S.PhotoEntranceFrom);
                    SideWall(parts, m, solids, b, panel, xOut, xMid, xIn, 0f, height, S.PhotoEntranceTo, shoot);
                    SideWall(parts, m, solids, b, panel, xOut, xMid, xIn, S.PhotoEntranceHeight, height, S.PhotoEntranceFrom, S.PhotoEntranceTo);
                    BuildEntranceCurtain(parts, m, b, curtain, side);
                    if (activityRoot != null)
                    {
                        // 拉上的布簾：自己的物件、平常關掉（之後的流程拍照時打開）
                        float cx = side * (hw + 0.03f), top = S.PhotoEntranceHeight - 0.01f;
                        GameObject closed = ArcadeParts.Single(parts.Owned, activityRoot, S.PhotoCurtainClosedName, curtain,
                            new Vector3(cx, top, (S.PhotoEntranceFrom + S.PhotoEntranceTo) / 2f), Quaternion.identity,
                            bb => bb.AddPleatedSheet(Vector3.zero, Vector3.right * side, Vector3.forward, S.PhotoEntranceTo - S.PhotoEntranceFrom + 0.04f, top - 0.30f, 0.05f, 9f));
                        closed.SetActive(false);
                    }
                }
                else
                {
                    SideWall(parts, m, solids, b, panel, xOut, xMid, xIn, 0f, height, 0f, shoot);
                }
                // 鏡頭的機身和塗鴉區的外側（入口那一側的塗鴉區有布簾）
                if (entrance)
                {
                    Box(parts, panel, b, Mathf.Min(xOut, xMid), Mathf.Max(xOut, xMid), 0f, height, shoot, camEnd + 0.10f);
                    Box(parts, panel, b, Mathf.Min(xOut, xMid), Mathf.Max(xOut, xMid), 0f, height, end - 0.10f, end);
                    Box(parts, panel, b, Mathf.Min(xOut, xMid), Mathf.Max(xOut, xMid), 2.00f, height, camEnd + 0.10f, end - 0.10f);
                    // 塗鴉區的入口：裡面暗暗的，布簾拉上（下面露出一段）
                    Box(parts, m.ChuteDark, b, Mathf.Min(side * (hw - 0.10f), xIn), Mathf.Max(side * (hw - 0.10f), xIn), 0f, 2.00f, camEnd + 0.10f, end - 0.10f);
                    parts.Rod(m.MachineTrim, o + new Vector3(side * (hw + 0.025f), 1.99f, camEnd + 0.08f), o + new Vector3(side * (hw + 0.025f), 1.99f, end - 0.08f), 0.008f, 6);
                    parts.For(curtain).AddPleatedSheet(o + new Vector3(side * (hw + 0.025f), 1.99f, (camEnd + end) / 2f), Vector3.right * side, Vector3.forward,
                        end - camEnd - 0.20f, 1.99f - 0.42f, 0.05f, 9f);
                }
                else
                {
                    Box(parts, panel, b, Mathf.Min(xOut, xMid), Mathf.Max(xOut, xMid), 0f, height, shoot, end);
                }
            }
            Box(parts, panel, b, -hw, hw, height - 0.04f, height, back, end);
            Box(parts, panel, b, -hw, hw, 0f, height, end - 0.04f, end);
            Box(parts, m.BoothLightPanel, b, -0.70f, 0.70f, height - 0.055f, height - 0.04f, 0.30f, shoot - 0.10f);
            Box(parts, m.BoothFloor, b, -hw + wall, hw - wall, 0f, 0.004f, 0f, shoot);

            // 3. 鏡頭和燈的那一面（朝 −Z）
            Box(parts, m.BoothInterior, b, -hw + wall, hw - wall, 0f, height - 0.04f, shoot, camEnd);
            const float face = 0.004f;
            Box(parts, m.BoothLightPanel, b, -0.36f, 0.36f, 1.80f, 2.14f, shoot - face, shoot);
            Box(parts, m.BoothLightPanel, b, -0.76f, -0.42f, 0.95f, 2.14f, shoot - face, shoot);
            Box(parts, m.BoothLightPanel, b, 0.42f, 0.76f, 0.95f, 2.14f, shoot - face, shoot);
            Box(parts, m.BoothLightPanel, b, -0.50f, 0.50f, 0.50f, 0.84f, shoot - face, shoot);
            // 鏡頭：黑色的外殼、鏡片、銀色的圈
            float lensY = S.PhotoLensHeight;
            Box(parts, m.PanelBlack, b, -0.09f, 0.09f, lensY - 0.07f, lensY + 0.07f, shoot - 0.03f, shoot);
            parts.For(m.Lens).AddCylinder(o + new Vector3(0f, lensY, shoot - 0.03f), o + new Vector3(0f, lensY, shoot - 0.036f), 0.036f, 0.034f, 20, false, true);
            parts.For(m.MachineTrim).AddTorus(o + new Vector3(0f, lensY, shoot - 0.034f), Vector3.back, 0.040f, 0.004f, 20, 5);
            // 小螢幕（抽象的圖案）和它的框
            Box(parts, m.PanelBlack, b, -0.24f, 0.24f, 1.12f, 1.42f, shoot - 0.014f, shoot);
            var screenSize = new Vector2(0.42f, 0.26f);
            Vector3 screenCenter = new Vector3(0f, 1.27f, shoot - 0.015f);
            if (activityRoot != null)
            {
                ArcadeParts.Single(parts.Owned, activityRoot, S.PhotoScreenName, m.BoothScreen, screenCenter, Quaternion.identity,
                    bb => bb.AddQuad(Vector3.zero, Vector3.back, screenSize, new Rect(0f, 0f, 1f, 1f)), castShadows: false);
                ArcadeParts.Pivot(activityRoot, S.PhotoLensName, new Vector3(0f, lensY, shoot - 0.01f), Quaternion.LookRotation(Vector3.back, Vector3.up));
            }
            else
            {
                parts.Quad(m.BoothScreen, o + screenCenter, Vector3.back, screenSize, new Rect(0f, 0f, 1f, 1f));
            }
            // 放東西的小台子
            Box(parts, m.BoothInterior, b, -0.50f, 0.50f, 0.92f, 0.95f, shoot - 0.14f, shoot);
            // 鏡頭的機身＋塗鴉區：一整塊碰撞體
            Solid(solids, b, -hw, hw, 0f, height, shoot, end);
        }

        /// <summary>側牆的一段：外層有圖案、內層白色；同時加碰撞體。</summary>
        static void SideWall(ArcadeParts parts, ArcadeMaterials m, Transform solids, S.BoothSlot b, Material panel, float xOut, float xMid, float xIn,
            float y0, float y1, float z0, float z1)
        {
            if (z1 - z0 < 1e-3f || y1 - y0 < 1e-3f) return;
            Box(parts, panel, b, Mathf.Min(xOut, xMid), Mathf.Max(xOut, xMid), y0, y1, z0, z1);
            Box(parts, m.BoothInterior, b, Mathf.Min(xMid, xIn), Mathf.Max(xMid, xIn), y0, Mathf.Min(y1, S.PhotoBoothHeight - 0.04f), z0, z1);
            Solid(solids, b, Mathf.Min(xOut, xIn), Mathf.Max(xOut, xIn), y0, y1, z0, z1);
        }

        /// <summary>入口的布簾：綁在入口的兩邊（各一束，有束帶），上面一小段垂簾，掛在一根細的布簾桿上。</summary>
        static void BuildEntranceCurtain(ArcadeParts parts, ArcadeMaterials m, S.BoothSlot b, Material curtain, int side)
        {
            Vector3 o = b.Origin;
            float x = side * (S.PhotoBoothWidth / 2f + 0.03f);
            float top = S.PhotoEntranceHeight - 0.01f;
            parts.Rod(m.MachineTrim, o + new Vector3(x, top, S.PhotoEntranceFrom - 0.02f), o + new Vector3(x, top, S.PhotoEntranceTo + 0.02f), 0.008f, 6);
            // 垂簾（入口上面 0.14 公尺）
            parts.For(curtain).AddPleatedSheet(o + new Vector3(x, top, (S.PhotoEntranceFrom + S.PhotoEntranceTo) / 2f), Vector3.right * side, Vector3.forward,
                S.PhotoEntranceTo - S.PhotoEntranceFrom, 0.14f, 0.03f, 10f);
            // 綁起來的兩束（貼著入口的兩邊，寬 0.12）
            foreach (float z in new[] { S.PhotoEntranceFrom + 0.07f, S.PhotoEntranceTo - 0.07f })
            {
                parts.For(curtain).AddPleatedSheet(o + new Vector3(x, top, z), Vector3.right * side, Vector3.forward, 0.12f, top - 0.30f, 0.05f, 22f);
                parts.For(m.MachineTrim).AddTorus(o + new Vector3(x, 1.00f, z), Vector3.up, 0.065f, 0.008f, 14, 4);
            }
        }

        /// <summary>小走道入口上方的拱形招牌：兩台拍貼機的招牌之間一塊發光的圖案和粉紅色的框。</summary>
        static void BuildAlleySign(ArcadeParts parts, ArcadeMaterials m)
        {
            float x0 = S.AlleyXMin, x1 = S.AlleyXMax, z = S.PhotoBackdropOuterZ - 0.01f;
            float y0 = S.PhotoBoothHeight, y1 = S.PhotoBoothHeight + 0.32f;
            parts.BoxMinMax(m.Frame, x0, x1, y0, y1, z, z + 0.08f);
            parts.Quad(m.SignArt, new Vector3((x0 + x1) / 2f, (y0 + y1) / 2f, z - 0.001f), Vector3.back, new Vector2(x1 - x0 - 0.10f, y1 - y0 - 0.08f), ArcadeMaterials.SignUv(9));
            parts.BoxMinMax(m.NeonPink, x0, x1, y0 - 0.015f, y0, z - 0.01f, z);
            parts.BoxMinMax(m.NeonPink, x0, x1, y1, y1 + 0.015f, z - 0.01f, z);
        }
    }
}
