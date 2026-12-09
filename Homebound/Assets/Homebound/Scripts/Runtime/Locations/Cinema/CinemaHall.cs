using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using S = Homebound.Runtime.Locations.CinemaSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 放映廳本身（座椅以外的東西）：
    /// <list type="bullet">
    /// <item>外殼：深色的地毯（走道是比較紅的一條）、黑的天花板和吸音板、四面牆。</item>
    /// <item>前面：矮舞台、銀幕（<see cref="CinemaScreen"/>）和四周黑色的遮幕、兩側深紅的布幔、上方的橫幕、舞台前緣的小腳燈。</item>
    /// <item>側牆：下半是木板，上面是深藍灰的吸音布板（兩種深淺交錯）、布板之間的木條，上緣是燈槽（間接照明）；三盞很暗的小壁燈、兩個喇叭。</item>
    /// <item>後牆：木條的擴散板、放映窗（後面的放映室看得到放映機的鏡頭）、牆腳的腳燈。</item>
    /// <item>出入口：東牆最後面的那一段（遮光的門簾拉在兩側、外面是一小段轉彎的前室），上方是出口的指示燈（只是一個發綠光的方塊，沒有字、沒有圖案）。</item>
    /// <item>放映的光束：從放映窗到銀幕的一個淡淡的加亮錐體（不是即時的體積光），亮度跟著銀幕慢慢變。</item>
    /// </list>
    /// 牆上的裝飾只有抽象的幾何（木條、布板的分格、燈槽），沒有海報、沒有人像、沒有任何文字。
    /// 裝飾零件依材質合併；牆、地板、舞台、銀幕有不可見的碰撞體（都在 Solids 群組），前室、放映室、天花板上的東西沒有碰撞體（走不到）。
    /// </summary>
    public static class CinemaHall
    {
        public const string FloorName = "地板";
        public const string WallName = "牆";
        public const string StageName = "舞台";
        public const string ScreenColliderName = "銀幕";
        public const string ScreenPictureName = "銀幕的畫面";
        public const string ExitSignName = "出口的指示燈";
        public const string BeamName = "放映的光束";

        /// <summary>地上的光暈離地多高：比走道的地毯（厚 4 公釐）高一點，才不會和地毯搶同一個深度而閃。</summary>
        public const float GlowY = 0.009f;

        const float H = S.CeilingHeight;
        const float HW = S.HalfWidth;
        const float D = S.Depth;
        const float WT = S.WallThickness;

        static void Box(ApartmentParts parts, Material material, float x0, float x1, float y0, float y1, float z0, float z1)
        {
            if (x1 - x0 < 1e-4f || y1 - y0 < 1e-4f || z1 - z0 < 1e-4f) return;
            parts.Box(material, new Vector3((x0 + x1) / 2f, (y0 + y1) / 2f, (z0 + z1) / 2f), new Vector3(x1 - x0, y1 - y0, z1 - z0));
        }

        static GameObject Solid(Transform solids, string name, float x0, float x1, float y0, float y1, float z0, float z1)
        {
            return ApartmentParts.Solid(solids, name, new Vector3((x0 + x1) / 2f, (y0 + y1) / 2f, (z0 + z1) / 2f), new Vector3(x1 - x0, y1 - y0, z1 - z0));
        }

        static void SolidBox(ApartmentParts parts, Material material, Transform solids, string name, float x0, float x1, float y0, float y1, float z0, float z1)
        {
            if (x1 - x0 < 1e-4f || y1 - y0 < 1e-4f || z1 - z0 < 1e-4f) return;
            Box(parts, material, x0, x1, y0, y1, z0, z1);
            Solid(solids, name, x0, x1, y0, y1, z0, z1);
        }

        public static void Build(ApartmentParts parts, CinemaMaterials m, Transform solids)
        {
            BuildShell(parts, m, solids);
            BuildSideWalls(parts, m);
            BuildRearWall(parts, m);
            BuildFront(parts, m, solids);
            BuildCeiling(parts, m);
        }

        // ---- 外殼：地板（地毯）、四面牆、天花板 ----

        static void BuildShell(ApartmentParts parts, CinemaMaterials m, Transform solids)
        {
            SolidBox(parts, m.Carpet, solids, FloorName, -HW, HW, -0.10f, 0f, 0f, D);
            // 走道是比較紅的一條地毯（後面的橫走道整條、兩側走道、最前排前面）：一塊塊不重疊，才不會在接縫閃
            float runner = S.SideWallInner - 0.10f;
            float rearEnd = S.RearAisleWidth - 0.12f;
            float frontStart = S.RowZ(S.FrontRow) + S.CushionDepth / 2f + 0.12f;
            Box(parts, m.CarpetAisle, -runner, runner, 0f, 0.004f, 0.10f, rearEnd);
            Box(parts, m.CarpetAisle, -runner, runner, 0f, 0.004f, frontStart, S.StageFrontZ - 0.08f);
            foreach (float side in new[] { -1f, 1f })
            {
                float a = side * (S.BlockHalfWidth + 0.12f), b = side * runner;
                Box(parts, m.CarpetAisle, Mathf.Min(a, b), Mathf.Max(a, b), 0f, 0.004f, rearEnd, frontStart);
            }

            // 後牆：放映窗的開口
            float portBottom = S.PortCenter.y - S.PortHeight / 2f, portTop = S.PortCenter.y + S.PortHeight / 2f;
            float portLeft = -S.PortWidth / 2f, portRight = S.PortWidth / 2f;
            SolidBox(parts, m.WallFabricDark, solids, WallName, -HW - WT, portLeft, 0f, H, -WT, 0f);
            SolidBox(parts, m.WallFabricDark, solids, WallName, portLeft, portRight, 0f, portBottom, -WT, 0f);
            SolidBox(parts, m.WallFabricDark, solids, WallName, portLeft, portRight, portTop, H, -WT, 0f);
            SolidBox(parts, m.WallFabricDark, solids, WallName, portRight, HW + WT, 0f, H, -WT, 0f);
            // 前牆（銀幕後面）：黑的
            SolidBox(parts, m.Masking, solids, WallName, -HW - WT, HW + WT, 0f, H, D, D + WT);
            // 西牆；東牆最後面那一段是出入口
            SolidBox(parts, m.WallFabricDark, solids, WallName, -HW - WT, -HW, 0f, H, 0f, D);
            SolidBox(parts, m.WallFabricDark, solids, WallName, HW, HW + WT, 0f, H, 0f, S.EntranceMinZ);
            SolidBox(parts, m.WallFabricDark, solids, WallName, HW, HW + WT, S.EntranceHeight, H, S.EntranceMinZ, S.EntranceMaxZ);
            SolidBox(parts, m.WallFabricDark, solids, WallName, HW, HW + WT, 0f, H, S.EntranceMaxZ, D);
            // 天花板
            Box(parts, m.Ceiling, -HW - WT, HW + WT, H, H + 0.10f, -WT, D + WT);
        }

        // ---- 側牆：木板、吸音布板、木條、燈槽、壁燈、喇叭 ----

        /// <summary>側牆上的小壁燈（放映中調得很暗）的 z。</summary>
        public static readonly float[] SconceZ = { 2.75f, 5.20f, 7.65f };
        /// <summary>側牆上的喇叭的 z。</summary>
        static readonly float[] SpeakerZ = { 3.95f, 6.45f };
        /// <summary>布板的寬（一格）和開始的地方。</summary>
        const float PanelPitch = 1.25f;
        const float PanelStartZ = 0.12f;

        /// <summary>出入口的木框（寬 0.08）外緣：東牆上這個範圍裡、這個高度以下不放木板和布板。</summary>
        const float DoorTrim = 0.08f;

        static void BuildSideWalls(ApartmentParts parts, CinemaMaterials m)
        {
            float panelBottom = S.WainscotTop + 0.035f, panelTop = S.CoveHeight - 0.02f;
            float gap0 = S.EntranceMinZ - DoorTrim - 0.01f, gap1 = S.EntranceMaxZ + DoorTrim + 0.01f, doorTop = S.EntranceHeight + DoorTrim + 0.01f;
            foreach (float side in new[] { -1f, 1f })
            {
                // 牆面上的一層：x 從牆面（side × HW）往裡面 depth。東牆讓出出入口（和它的木框）：開口的範圍只畫門上面那一段
                void Layer(Material material, float depth, float y0, float y1, float z0, float z1)
                {
                    float a = side * HW, b = side * (HW - depth);
                    float x0 = Mathf.Min(a, b), x1 = Mathf.Max(a, b);
                    if (side < 0f || y0 >= doorTop || z1 <= gap0 || z0 >= gap1)
                    {
                        Box(parts, material, x0, x1, y0, y1, z0, z1);
                        return;
                    }
                    Box(parts, material, x0, x1, y0, y1, z0, Mathf.Min(z1, gap0));
                    Box(parts, material, x0, x1, y0, y1, Mathf.Max(z0, gap1), z1);
                    if (y1 > doorTop) Box(parts, material, x0, x1, doorTop, y1, Mathf.Max(z0, gap0), Mathf.Min(z1, gap1));
                }

                Layer(m.HolderDark, 0.035f, 0f, 0.08f, 0f, D);
                Layer(m.Wainscot, 0.03f, 0.08f, S.WainscotTop, 0f, D);
                for (float z = 0.6f; z < D - 0.2f; z += 0.6f) Layer(m.Trim, 0.036f, 0.10f, S.WainscotTop - 0.02f, z - 0.01f, z + 0.01f);
                Layer(m.Trim, 0.045f, S.WainscotTop, panelBottom, 0f, D);

                // 吸音布板：一格一格（深淺交錯），格子之間露出後面的牆，交界處一條往外突的木條
                int index = 0;
                for (float z = PanelStartZ; z + 0.3f < D - 0.15f; z += PanelPitch, index++)
                {
                    float z1 = Mathf.Min(z + PanelPitch - 0.02f, D - 0.15f);
                    Layer(index % 2 == 0 ? m.WallFabric : m.WallFabricDark, S.SidePanelDepth, panelBottom, panelTop, z, z1);
                    Layer(m.Trim, 0.07f, panelBottom, panelTop, z1, z1 + 0.02f);
                }

                // 燈槽：布板上緣的木頭托板、擋住燈管的立邊、裡面的燈管；牆上緣和天花板邊被照亮（加亮的面片）
                Layer(m.Trim, 0.17f, S.CoveHeight - 0.02f, S.CoveHeight + 0.03f, 0.05f, D - 0.10f);
                Box(parts, m.Trim, side > 0 ? HW - 0.17f : -HW + 0.15f, side > 0 ? HW - 0.15f : -HW + 0.17f, S.CoveHeight + 0.03f, S.CoveHeight + 0.11f, 0.05f, D - 0.10f);
                Box(parts, m.CoveLight, side > 0 ? HW - 0.10f : -HW + 0.06f, side > 0 ? HW - 0.06f : -HW + 0.10f, S.CoveHeight + 0.03f, S.CoveHeight + 0.06f, 0.10f, D - 0.15f);
                float glowLength = D - 0.40f;
                parts.Quad(m.CoveGlow, new Vector3(side * (HW - 0.003f), (S.CoveHeight + 0.06f + H) / 2f, 0.20f + glowLength / 2f), new Vector3(-side, 0f, 0f),
                    new Vector2(glowLength, H - S.CoveHeight - 0.07f), new Rect(0f, 0f, 1f, 1f), Vector3.up);
                parts.Quad(m.CoveGlow, new Vector3(side * (HW - 0.35f), H - 0.003f, 0.20f + glowLength / 2f), Vector3.down,
                    new Vector2(glowLength, 0.70f), new Rect(0f, 0f, 1f, 1f), new Vector3(-side, 0f, 0f));

                // 小壁燈：細長的深色底板、短臂、一支直立的乳白玻璃燈管（上下有蓋）；燈管周圍的牆被照亮一圈
                foreach (float z in SconceZ)
                {
                    float face = side * (HW - S.SidePanelDepth);
                    Box(parts, m.HolderDark, Mathf.Min(face, face - side * 0.015f), Mathf.Max(face, face - side * 0.015f), 2.16f, 2.44f, z - 0.035f, z + 0.035f);
                    var lamp = new Vector3(face - side * 0.10f, 2.30f, z);
                    parts.Rod(m.Metal, new Vector3(face - side * 0.015f, 2.30f, z), new Vector3(face - side * 0.075f, 2.30f, z), 0.008f, 8);
                    parts.Rod(m.Sconce, lamp + Vector3.down * 0.055f, lamp + Vector3.up * 0.055f, 0.030f, 14);
                    parts.Rod(m.HolderDark, lamp + Vector3.up * 0.055f, lamp + Vector3.up * 0.072f, 0.036f, 14);
                    parts.Rod(m.HolderDark, lamp + Vector3.down * 0.072f, lamp + Vector3.down * 0.055f, 0.036f, 14);
                    parts.Quad(m.FloorGlow, new Vector3(face - side * 0.004f, 2.30f, z), new Vector3(-side, 0f, 0f), new Vector2(0.55f, 0.95f), new Rect(0f, 0f, 1f, 1f), Vector3.up);
                }

                // 喇叭（黑色的箱子，前面是布）：掛在布板上，比頭高很多
                foreach (float z in SpeakerZ)
                {
                    float face = side * (HW - S.SidePanelDepth);
                    float a = face, b = face - side * 0.22f;
                    Box(parts, m.Speaker, Mathf.Min(a, b), Mathf.Max(a, b), 2.85f, 3.30f, z - 0.16f, z + 0.16f);
                    Box(parts, m.HolderDark, Mathf.Min(a, b) - 0.005f, Mathf.Max(a, b) + 0.005f, 2.84f, 2.86f, z - 0.165f, z + 0.165f);
                }
            }
        }

        // ---- 後牆：木條、放映窗和放映室、腳燈（東牆的出入口、前室、出口的指示燈的外框也從這裡一起建） ----

        /// <summary>後牆牆腳的腳燈的 x（後面的橫走道）。</summary>
        public static readonly float[] RearStepLightX = { -3.10f, -1.85f, -0.60f, 0.65f, 1.90f, 3.15f };

        static void BuildRearWall(ApartmentParts parts, CinemaMaterials m)
        {
            float wainscotTop = S.WainscotTop;
            // 牆腳、木板
            Box(parts, m.HolderDark, -HW, HW, 0f, 0.08f, 0f, 0.035f);
            Box(parts, m.Wainscot, -HW, HW, 0.08f, wainscotTop, 0f, 0.03f);
            Box(parts, m.Trim, -HW, HW, wainscotTop, wainscotTop + 0.035f, 0f, 0.045f);

            // 木條的擴散板（兩片，避開放映窗下面）：垂直的木條，後面是深色的布
            foreach ((float x0, float x1) in new[] { (-3.55f, -0.45f), (0.45f, 3.55f) })
            {
                Box(parts, m.WallFabricDark, x0 - 0.04f, x1 + 0.04f, 1.12f, 2.98f, 0f, 0.012f);
                for (float x = x0; x <= x1 - 0.04f; x += 0.11f)
                    Box(parts, m.SlatWood, x, x + 0.045f, 1.15f, 2.95f, 0.012f, 0.052f);
                Box(parts, m.Trim, x0 - 0.04f, x1 + 0.04f, 2.95f, 2.98f, 0f, 0.06f);
                Box(parts, m.Trim, x0 - 0.04f, x1 + 0.04f, 1.12f, 1.15f, 0f, 0.06f);
            }

            // 後牆的喇叭
            foreach (float x in new[] { -2.20f, 2.20f })
            {
                Box(parts, m.Speaker, x - 0.16f, x + 0.16f, 3.15f, 3.60f, 0f, 0.22f);
                Box(parts, m.HolderDark, x - 0.165f, x + 0.165f, 3.14f, 3.16f, 0f, 0.225f);
            }

            // 牆腳的腳燈（後面的橫走道）和地上的光暈
            foreach (float x in RearStepLightX)
            {
                Box(parts, m.HolderDark, x - 0.08f, x + 0.08f, 0.19f, 0.27f, 0.03f, 0.038f);
                Box(parts, m.FootLight, x - 0.06f, x + 0.06f, 0.21f, 0.25f, 0.038f, 0.044f);
                parts.Quad(m.FloorGlow, new Vector3(x, GlowY, 0.42f), Vector3.up, new Vector2(1.0f, 0.80f), new Rect(0f, 0f, 1f, 1f), Vector3.forward);
            }

            BuildPort(parts, m);
            BuildEntrance(parts, m);
        }

        /// <summary>放映窗（玻璃、木框）和後面的放映室（暗的小房間、放映機、發光的鏡頭）。</summary>
        static void BuildPort(ApartmentParts parts, CinemaMaterials m)
        {
            float l = -S.PortWidth / 2f, r = S.PortWidth / 2f;
            float b = S.PortCenter.y - S.PortHeight / 2f, t = S.PortCenter.y + S.PortHeight / 2f;
            const float frame = 0.05f;
            Box(parts, m.Trim, l - frame, r + frame, b - frame, b, 0f, 0.04f);
            Box(parts, m.Trim, l - frame, r + frame, t, t + frame, 0f, 0.04f);
            Box(parts, m.Trim, l - frame, l, b, t, 0f, 0.04f);
            Box(parts, m.Trim, r, r + frame, b, t, 0f, 0.04f);
            Box(parts, m.PortGlass, l, r, b, t, -WT / 2f - 0.004f, -WT / 2f + 0.004f);

            // 放映室：窗後面的小房間（內面是暗的），放映機和鏡頭
            const float boothHalf = 1.0f, boothBottom = 2.90f, boothTop = 4.30f, boothDepth = 1.60f;
            float back = -WT - boothDepth;
            Box(parts, m.BoothDark, -boothHalf, boothHalf, boothBottom - 0.05f, boothBottom, back, -WT);
            Box(parts, m.BoothDark, -boothHalf, boothHalf, boothTop, boothTop + 0.05f, back, -WT);
            Box(parts, m.BoothDark, -boothHalf - 0.05f, -boothHalf, boothBottom, boothTop, back, -WT);
            Box(parts, m.BoothDark, boothHalf, boothHalf + 0.05f, boothBottom, boothTop, back, -WT);
            Box(parts, m.BoothDark, -boothHalf, boothHalf, boothBottom, boothTop, back - 0.05f, back);
            Vector3 lens = S.LensPoint;
            Box(parts, m.Projector, lens.x - 0.24f, lens.x + 0.24f, lens.y - 0.19f, lens.y + 0.15f, lens.z - 0.80f, lens.z - 0.06f);
            Box(parts, m.Projector, lens.x - 0.10f, lens.x + 0.10f, boothBottom, lens.y - 0.19f, lens.z - 0.55f, lens.z - 0.30f);
            parts.Rod(m.Projector, lens + Vector3.back * 0.08f, lens, 0.062f, 20);
            parts.Disc(m.Lens, lens + Vector3.forward * 0.002f, Vector3.forward, 0.048f, 0.004f, 20);
        }

        /// <summary>
        /// 出入口（東牆最後面的那一段）：木頭的框、拉在兩側的遮光門簾，外面是一小段往東、再往北轉的前室（從廳裡看不到外面）；
        /// 上方是出口的指示燈的外框。前室沒有碰撞體（走不到）。
        /// </summary>
        static void BuildEntrance(ApartmentParts parts, CinemaMaterials m)
        {
            float z0 = S.EntranceMinZ, z1 = S.EntranceMaxZ, top = S.EntranceHeight;
            // 牆面上的木框（往廳裡突出 3 公分）
            Box(parts, m.DoorTrim, HW - 0.03f, HW, 0f, top + DoorTrim, z0 - DoorTrim, z0);
            Box(parts, m.DoorTrim, HW - 0.03f, HW, 0f, top + DoorTrim, z1, z1 + DoorTrim);
            Box(parts, m.DoorTrim, HW - 0.03f, HW, top, top + DoorTrim, z0 - DoorTrim, z1 + DoorTrim);

            // 前室：地板、南北兩側的牆（北牆的盡頭開口往北轉）、盡頭的牆、天花板
            float x0 = HW + WT, x1 = x0 + S.VestibuleLength;
            float vh = S.VestibuleHeight;
            const float turn = 1.10f, passage = 2.0f;
            Box(parts, m.Carpet, x0, x1, -0.10f, 0f, z0, z1);
            Box(parts, m.Carpet, x1 - turn, x1, -0.10f, 0f, z1, z1 + passage);
            Box(parts, m.VestibuleWall, x0, x1 + 0.10f, 0f, vh, z0 - 0.10f, z0);
            Box(parts, m.VestibuleWall, x0, x1 - turn, 0f, vh, z1, z1 + 0.10f);
            Box(parts, m.VestibuleWall, x1 - turn - 0.10f, x1 - turn, 0f, vh, z1, z1 + passage);
            Box(parts, m.VestibuleWall, x1, x1 + 0.10f, 0f, vh, z0 - 0.10f, z1 + passage);
            Box(parts, m.BoothDark, x1 - turn, x1, 0f, vh, z1 + passage, z1 + passage + 0.10f);
            Box(parts, m.VestibuleWall, x0, x1 + 0.10f, vh, vh + 0.10f, z0 - 0.10f, z1 + passage);
            Box(parts, m.HolderDark, x1 - 0.03f, x1, 0f, 0.08f, z0, z1);
            // 前室天花板的小燈和地上的光暈
            var lamp = new Vector3(x1 - 0.70f, vh - 0.01f, (z0 + z1) / 2f);
            parts.Disc(m.VestibuleLamp, lamp, Vector3.up, 0.07f, 0.012f, 20);
            parts.Quad(m.VestibuleGlow, new Vector3(lamp.x, GlowY, lamp.z), Vector3.up, new Vector2(1.5f, 1.5f), new Rect(0f, 0f, 1f, 1f), Vector3.forward);

            // 遮光的門簾（深紅的絲絨）：拉到開口的兩側，收成很密的褶
            float rodY = top - 0.04f, rodX = x0 + 0.08f;
            parts.Rod(m.Metal, new Vector3(rodX, rodY, z0 + 0.02f), new Vector3(rodX, rodY, z1 - 0.02f), 0.012f, 10);
            foreach ((float a, float b) in new[] { (z0 + 0.02f, z0 + 0.30f), (z1 - 0.30f, z1 - 0.02f) })
            {
                parts.For(m.Curtain).AddPleatedSheet(new Vector3(rodX, rodY - 0.01f, (a + b) / 2f), Vector3.left, Vector3.forward,
                    b - a, rodY - 0.03f, 0.07f, 16f, 1f / 0.25f);
            }

            // 出口的指示燈的外框（指示燈本身是自己的物件，見 BuildExitSign）
            Vector3 sign = S.ExitSignCenter;
            Vector3 size = S.ExitSignSize;
            Box(parts, m.HolderDark, HW - 0.012f, HW, sign.y - size.y / 2f - 0.02f, sign.y + size.y / 2f + 0.02f, sign.z - size.z / 2f - 0.02f, sign.z + size.z / 2f + 0.02f);
        }

        /// <summary>出口的指示燈：一個發綠光的方塊（自己的物件，沒有任何子物件、沒有貼圖、沒有字、沒有人形的圖案）。</summary>
        public static GameObject BuildExitSign(Transform parent, CinemaMaterials m)
        {
            GameObject sign = ApartmentParts.Object3D(parent, ExitSignName, CarMeshes.Cube, S.ExitSignCenter, S.ExitSignSize, Quaternion.identity, m.ExitGreen);
            sign.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return sign;
        }

        // ---- 前面：舞台、銀幕的框和遮幕、布幔、橫幕 ----

        static void BuildFront(ApartmentParts parts, CinemaMaterials m, Transform solids)
        {
            // 舞台（黑色的布包起來）
            SolidBox(parts, m.StageFabric, solids, StageName, -HW, HW, 0f, S.StageHeight, S.StageFrontZ, D);
            Box(parts, m.HolderDark, -HW, HW, S.StageHeight - 0.03f, S.StageHeight, S.StageFrontZ - 0.012f, S.StageFrontZ);
            // 舞台前緣的小腳燈
            for (float x = -3.20f; x <= 3.21f; x += 0.80f)
            {
                Box(parts, m.FootLight, x - 0.05f, x + 0.05f, 0.05f, 0.08f, S.StageFrontZ - 0.006f, S.StageFrontZ);
                parts.Quad(m.FloorGlow, new Vector3(x, GlowY, S.StageFrontZ - 0.32f), Vector3.up, new Vector2(0.70f, 0.60f), new Rect(0f, 0f, 1f, 1f), Vector3.forward);
            }

            // 銀幕四周的黑色遮幕
            float sl = -S.ScreenWidth / 2f, sr = S.ScreenWidth / 2f, sb = S.ScreenBottom, st = S.ScreenTop;
            float mw = S.MaskingWidth;
            float z0 = S.ScreenZ - 0.012f, z1 = S.ScreenZ + 0.10f;
            Box(parts, m.Masking, sl - mw, sr + mw, st, st + mw, z0, z1);
            Box(parts, m.Masking, sl - mw, sr + mw, sb - mw, sb, z0, z1);
            Box(parts, m.Masking, sl - mw, sl, sb, st, z0, z1);
            Box(parts, m.Masking, sr, sr + mw, sb, st, z0, z1);
            // 銀幕後面的框（從舞台到橫幕，黑的）
            Box(parts, m.Masking, sl - mw - 0.2f, sr + mw + 0.2f, S.StageHeight, H, S.ScreenZ + 0.03f, S.ScreenZ + 0.12f);
            // 銀幕的碰撞體（視線的檢查打到的是它）
            Solid(solids, ScreenColliderName, sl, sr, sb, st, S.ScreenZ, S.ScreenZ + 0.03f);

            // 兩側的布幔：從天花板垂到舞台，銀幕的遮幕外緣到側牆
            float curtainZ = S.ScreenZ - 0.18f;
            float curtainTop = H - 0.02f, curtainHeight = curtainTop - S.StageHeight - 0.01f;
            foreach (float side in new[] { -1f, 1f })
            {
                float inner = side * S.CurtainInnerX, outer = side * S.SideWallInner;
                float width = Mathf.Abs(outer - inner);
                parts.For(m.Curtain).AddPleatedSheet(new Vector3((inner + outer) / 2f, curtainTop, curtainZ), Vector3.back, Vector3.right,
                    width, curtainHeight, 0.12f, 3.5f, 1f / 0.5f);
            }
            parts.Rod(m.Metal, new Vector3(-S.SideWallInner, curtainTop + 0.01f, curtainZ), new Vector3(S.SideWallInner, curtainTop + 0.01f, curtainZ), 0.015f, 10);
            // 上方的橫幕
            parts.For(m.Curtain).AddPleatedSheet(new Vector3(0f, H - 0.01f, S.ScreenZ - 0.32f), Vector3.back, Vector3.right,
                2f * S.SideWallInner, H - 0.01f - S.ValanceBottom, 0.06f, 4f, 1f / 0.5f);
        }

        /// <summary>銀幕的畫面：一片朝向觀眾的四邊形（uv 0–1：左下到右上），掛 <see cref="CinemaScreen"/>。沒有碰撞體（碰撞體是另外一個實心的「銀幕」）。</summary>
        public static CinemaScreen BuildScreen(Transform parent, ApartmentOwnedAssets owned, CinemaMaterials m)
        {
            var builder = new ApartmentMeshBuilder();
            builder.AddQuad(Vector3.zero, Vector3.back, new Vector2(S.ScreenWidth, S.ScreenHeight), new Rect(0f, 0f, 1f, 1f));
            Mesh mesh = owned.Add(builder.Build("CinemaScreenQuad"));
            var go = new GameObject(ScreenPictureName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, S.ScreenCenterY, S.ScreenZ);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = m.Screen;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var screen = go.AddComponent<CinemaScreen>();
            screen.Setup(S.ScreenAspect, CinemaLighting.ScreenGain);
            return screen;
        }

        // ---- 天花板：吸音的雲板、關著的崁燈、後面橫走道上方那盞崁燈的燈具 ----

        static void BuildCeiling(ApartmentParts parts, CinemaMaterials m)
        {
            foreach ((float z0, float z1) in new[] { (1.00f, 3.80f), (4.20f, 7.00f), (7.40f, 9.90f) })
            {
                Box(parts, m.CeilingPanel, -3.0f, 3.0f, H - 0.12f, H - 0.06f, z0, z1);
                Box(parts, m.Metal, -0.01f, 0.01f, H - 0.06f, H, (z0 + z1) / 2f - 0.01f, (z0 + z1) / 2f + 0.01f);
            }
            // 走道上方關著的崁燈（深色的框）
            foreach (float z in new[] { 3.0f, 5.5f, 8.0f })
                foreach (float x in new[] { -3.0f, 3.0f })
                    parts.Disc(m.HolderDark, new Vector3(x, H - 0.005f, z), Vector3.up, 0.07f, 0.01f, 16);
            // 後面橫走道上方那盞亮著的崁燈（很暗的暖白，真的光源是 CinemaLighting 的聚光燈）
            Vector3 lamp = CinemaLighting.RearDownlightPosition;
            parts.Disc(m.HolderDark, new Vector3(lamp.x, H - 0.006f, lamp.z), Vector3.up, 0.085f, 0.012f, 20);
            parts.Disc(m.VestibuleLamp, new Vector3(lamp.x, H - 0.013f, lamp.z), Vector3.up, 0.06f, 0.004f, 20);
        }

        // ---- 放映的光束 ----

        /// <summary>
        /// 放映的光束：從放映機的鏡頭穿過放映窗到銀幕四個角的錐體（剖面是長方形），從放映窗裡面一點開始、到銀幕前一點結束。
        /// 每一圈 4 × 6 個點、沿著光束 8 段；法線是從光束的中心線往外（照長方形的比例），著色器用它讓邊緣淡掉。uv.y：放映窗 0、銀幕 1。
        /// </summary>
        public static Mesh BeamMesh()
        {
            Vector3 apex = S.LensPoint;
            float startZ = -0.10f, endZ = S.ScreenZ - 0.03f;
            Vector3 screenCenter = new Vector3(0f, S.ScreenCenterY, S.ScreenZ);
            float hx = S.ScreenWidth / 2f, hy = S.ScreenHeight / 2f;
            const int perSide = 6, rings = 9;
            int around = perSide * 4;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            // 長方形的周長上的點（-1..1 的座標），從右下開始逆時針
            var outline = new List<Vector2>();
            for (int s = 0; s < 4; s++)
            {
                for (int k = 0; k < perSide; k++)
                {
                    float t = (float)k / perSide;
                    Vector2 p = s switch
                    {
                        0 => new Vector2(1f, -1f + 2f * t),
                        1 => new Vector2(1f - 2f * t, 1f),
                        2 => new Vector2(-1f, 1f - 2f * t),
                        _ => new Vector2(-1f + 2f * t, -1f),
                    };
                    outline.Add(p);
                }
            }
            for (int ring = 0; ring < rings; ring++)
            {
                float along = (float)ring / (rings - 1);
                float z = Mathf.Lerp(startZ, endZ, along);
                float scale = (z - apex.z) / (screenCenter.z - apex.z);
                Vector3 center = apex + (screenCenter - apex) * scale;
                for (int i = 0; i <= around; i++)
                {
                    Vector2 o = outline[i % around];
                    vertices.Add(center + new Vector3(o.x * hx * scale, o.y * hy * scale, 0f));
                    normals.Add(new Vector3(o.x / hx, o.y / hy, 0f).normalized);
                    uvs.Add(new Vector2((float)i / around, along));
                }
            }
            int stride = around + 1;
            for (int ring = 0; ring < rings - 1; ring++)
            {
                for (int i = 0; i < around; i++)
                {
                    int a = ring * stride + i, b = a + 1, c = a + stride, d = c + 1;
                    triangles.Add(a);
                    triangles.Add(c);
                    triangles.Add(d);
                    triangles.Add(a);
                    triangles.Add(d);
                    triangles.Add(b);
                }
            }
            var mesh = new Mesh { name = "CinemaProjectorBeam" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>放映的光束的物件（加亮的材質、不投影子、不收影子）。</summary>
        public static MeshRenderer BuildBeam(Transform parent, ApartmentOwnedAssets owned, CinemaMaterials m)
        {
            var go = new GameObject(BeamName);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = owned.Add(BeamMesh());
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = m.Beam;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }
    }
}
