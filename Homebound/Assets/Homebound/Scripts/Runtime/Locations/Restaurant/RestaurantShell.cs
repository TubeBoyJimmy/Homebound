using UnityEngine;
using S = Homebound.Runtime.Locations.RestaurantSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 餐廳的外殼：地板（客席是木地板、廚房是地磚）、天花板和木樑、四面外牆、客席和廚房之間的隔牆（出菜口、廚房的門）、
    /// 牆的下半的木板、店門、南牆的窗、西牆的三格窗。外觀合併進網格；牆、門、窗有不可見的碰撞體（名字「牆」「店門」「窗」）。
    /// 沿著牆排東西用 <see cref="CafeRun"/>（咖啡廳的座標工具）。
    /// </summary>
    public static class RestaurantShell
    {
        public const string WallName = "牆";
        public const string DoorName = "店門";
        public const string WindowName = "窗";
        public const string FloorName = "地板";
        public const string KitchenDoorName = "廚房的門";

        const float H = S.CeilingHeight;
        const float HW = S.HalfWidth;
        const float D = S.Depth;
        const float OT = S.OuterWallThickness;
        /// <summary>牆的下半是木板，到窗台的高度（整圈同一條線）。</summary>
        const float WainscotTop = S.WindowSill;

        // 牆的座標：along 沿著牆、outward 往室內
        public static readonly CafeRun South = new CafeRun(Vector3.zero, Vector3.right, Vector3.forward);
        public static readonly CafeRun North = new CafeRun(new Vector3(0f, 0f, D), Vector3.right, Vector3.back);
        public static readonly CafeRun West = new CafeRun(new Vector3(-HW, 0f, 0f), Vector3.forward, Vector3.right);
        public static readonly CafeRun East = new CafeRun(new Vector3(HW, 0f, 0f), Vector3.forward, Vector3.left);
        /// <summary>隔牆（客席那一面在 z = DiningDepth；往廚房那一邊有 PassWallThickness 厚）。</summary>
        public static readonly CafeRun Pass = new CafeRun(new Vector3(0f, 0f, S.DiningDepth), Vector3.right, Vector3.back);

        public static void Build(ApartmentParts parts, RestaurantMaterials m, Transform solids)
        {
            BuildFloorAndCeiling(parts, m, solids);
            BuildWalls(parts, m, solids);
            BuildWainscot(parts, m);
            BuildFrontDoor(parts, m, solids);
            BuildWindows(parts, m, solids);
            BuildStaffDoor(parts, m, solids);
        }

        // ---- 地板、天花板、木樑 ----

        static void BuildFloorAndCeiling(ApartmentParts parts, RestaurantMaterials m, Transform solids)
        {
            // 客席的木地板（到隔牆底下）、廚房的地磚
            float kitchenFrom = S.DiningDepth + S.PassWallThickness / 2f;
            parts.Box(m.Floor, new Vector3(0f, -0.05f, kitchenFrom / 2f), new Vector3(S.Width, 0.1f, kitchenFrom));
            parts.Box(m.KitchenFloor, new Vector3(0f, -0.05f, (kitchenFrom + D) / 2f), new Vector3(S.Width, 0.1f, D - kitchenFrom));
            ApartmentParts.Solid(solids, FloorName, new Vector3(0f, -0.05f, D / 2f), new Vector3(S.Width, 0.1f, D));
            parts.Box(m.Ceiling, new Vector3(0f, H + 0.05f, D / 2f), new Vector3(S.Width + 2f * OT, 0.1f, D + 2f * OT));

            // 天花板的木樑（橫跨客席，在桌子和桌子之間的上方）、天花板和牆交界的線板
            foreach (float z in S.BeamZ)
                parts.Box(m.Beam, new Vector3(0f, H - S.BeamDepth / 2f, z), new Vector3(S.Width, S.BeamDepth, S.BeamWidth));
            foreach (CafeRun run in new[] { South, West, East })
            {
                bool alongX = Mathf.Abs(run.Along.x) > 0.5f;
                run.Box(parts, m.Beam, alongX ? -HW : 0f, alongX ? HW : S.DiningDepth, 0f, 0.03f, H - 0.06f, H);
            }
            Pass.Box(parts, m.Beam, -HW, HW, 0f, 0.03f, H - 0.06f, H);
            // 入口的門口地墊
            parts.Box(m.DoorMat, new Vector3(S.DoorCenterX, 0.006f, 0.42f), new Vector3(0.86f, 0.012f, 0.50f));
        }

        // ---- 牆 ----

        static void BuildWalls(ApartmentParts parts, RestaurantMaterials m, Transform solids)
        {
            // 南牆（店面）：窗、店門
            Wall(parts, m.Plaster, solids, South, -HW - OT, HW + OT,
                (S.FrontWindowFromX, S.FrontWindowToX, S.WindowSill, S.WindowHead),
                (S.DoorLeftX, S.DoorRightX, 0f, S.DoorHeight));
            // 西牆（臨小巷）：客席三格窗，廚房那一段沒有窗
            var bays = new (float, float, float, float)[S.SideWindowBays.Length];
            for (int i = 0; i < bays.Length; i++) bays[i] = (S.SideWindowBays[i].from, S.SideWindowBays[i].to, S.WindowSill, S.WindowHead);
            Wall(parts, m.Plaster, solids, West, 0f, D, bays);
            Wall(parts, m.Plaster, solids, North, -HW - OT, HW + OT);
            Wall(parts, m.Plaster, solids, East, 0f, D);
            // 隔牆：出菜口（檯面以上）、廚房的門。出菜口檯面以下是出菜檯的腰牆（RestaurantKitchen 另外做外觀和碰撞體）
            WallPiece(parts, m.Plaster, solids, Pass, -HW, S.PassFromX, 0f, H, S.PassWallThickness);
            WallPiece(parts, m.Plaster, solids, Pass, S.PassFromX, S.PassToX, S.PassOpeningTop, H, S.PassWallThickness);
            WallPiece(parts, m.Plaster, solids, Pass, S.PassToX, S.StaffDoorFromX, 0f, H, S.PassWallThickness);
            WallPiece(parts, m.Plaster, solids, Pass, S.StaffDoorFromX, S.StaffDoorToX, S.StaffDoorHeight, H, S.PassWallThickness);
            WallPiece(parts, m.Plaster, solids, Pass, S.StaffDoorToX, HW, 0f, H, S.PassWallThickness);
        }

        /// <summary>
        /// 一面外牆：沿著 run 從 from 到 to、高到天花板、厚 <see cref="OT"/>（在室內面的外側）。
        /// openings 是（起點, 終點, 下緣, 上緣）：門的下緣是 0。每一段都同時加上外觀（合併）和碰撞體（名字「牆」）。
        /// </summary>
        static void Wall(ApartmentParts parts, Material material, Transform solids, CafeRun run, float from, float to,
            params (float a0, float a1, float bottom, float top)[] openings)
        {
            float cursor = from;
            foreach ((float a0, float a1, float bottom, float top) in openings)
            {
                WallPiece(parts, material, solids, run, cursor, a0, 0f, H, OT);
                WallPiece(parts, material, solids, run, a0, a1, 0f, bottom, OT);
                WallPiece(parts, material, solids, run, a0, a1, top, H, OT);
                cursor = a1;
            }
            WallPiece(parts, material, solids, run, cursor, to, 0f, H, OT);
        }

        static void WallPiece(ApartmentParts parts, Material material, Transform solids, CafeRun run, float a0, float a1, float y0, float y1, float thickness)
        {
            if (a1 - a0 < 1e-3f || y1 - y0 < 1e-3f) return;
            run.Box(parts, material, a0, a1, -thickness, 0f, y0, y1);
            run.Solid(solids, WallName, a0, a1, -thickness, 0f, y0, y1);
        }

        // ---- 牆的下半：木板 ----

        static void BuildWainscot(ApartmentParts parts, RestaurantMaterials m)
        {
            // 南牆：門的兩側（窗底下到窗台）
            Wainscot(parts, m, South, -HW, S.FrontWindowFromX, WainscotTop, cap: true);
            Wainscot(parts, m, South, S.FrontWindowFromX, S.FrontWindowToX, WainscotTop - 0.025f, cap: false);
            Wainscot(parts, m, South, S.FrontWindowToX, S.DoorLeftX, WainscotTop, cap: true);
            Wainscot(parts, m, South, S.DoorRightX, HW, WainscotTop, cap: true);
            // 西牆：客席那一段（窗底下到窗台，上面一整條窗台板；窗台板停在她那張長椅的靠背前面）
            Wainscot(parts, m, West, 0f, S.DiningDepth, WainscotTop - 0.025f, cap: false);
            West.Box(parts, m.Beam, 0f, S.DiningDepth - S.BenchBackThickness - 0.002f, -0.02f, 0.045f, WainscotTop - 0.025f, WainscotTop + 0.002f);
            // 東牆（客席那一段）
            Wainscot(parts, m, East, 0f, S.DiningDepth, WainscotTop, cap: true);
            // 隔牆（客席那一面）：出菜口和廚房的門以外
            Wainscot(parts, m, Pass, -HW, S.PassFromX, WainscotTop, cap: true);
            Wainscot(parts, m, Pass, S.PassToX, S.StaffDoorFromX, WainscotTop, cap: true);
            Wainscot(parts, m, Pass, S.StaffDoorToX, HW, WainscotTop, cap: true);
        }

        /// <summary>牆的下半的木板：深色的踢腳、木板（每 0.6 公尺一條壓條）、上緣的木條（cap）。</summary>
        static void Wainscot(ApartmentParts parts, RestaurantMaterials m, CafeRun run, float a0, float a1, float top, bool cap)
        {
            if (a1 - a0 < 0.02f) return;
            run.Box(parts, m.Baseboard, a0, a1, 0f, 0.016f, 0f, 0.08f);
            run.Box(parts, m.Wainscot, a0, a1, 0f, 0.012f, 0.08f, top);
            for (float a = a0 + 0.30f; a < a1 - 0.10f; a += 0.60f)
                run.Box(parts, m.Wainscot, a - 0.02f, a + 0.02f, 0.012f, 0.018f, 0.08f, top);
            if (cap) run.Box(parts, m.Beam, a0, a1, 0f, 0.03f, top, top + 0.03f);
        }

        // ---- 店門 ----

        /// <summary>店門（單開，關著）：木框，上半鑲玻璃、下半木板；室內側有黃銅的直條拉手，上面是門弓器。</summary>
        static void BuildFrontDoor(ApartmentParts parts, RestaurantMaterials m, Transform solids)
        {
            float l = S.DoorLeftX, r = S.DoorRightX, top = S.DoorHeight;
            const float jamb = 0.05f;
            South.Box(parts, m.DoorWood, l, l + jamb, -OT, 0.012f, 0f, top);
            South.Box(parts, m.DoorWood, r - jamb, r, -OT, 0.012f, 0f, top);
            South.Box(parts, m.DoorWood, l, r, -OT, 0.012f, top - jamb, top);
            float dl = l + jamb, dr = r - jamb, leafTop = top - jamb;
            float d0 = -OT / 2f - 0.022f, d1 = -OT / 2f + 0.022f;
            const float stile = 0.09f;
            South.Box(parts, m.DoorWood, dl, dl + stile, d0, d1, 0f, leafTop);
            South.Box(parts, m.DoorWood, dr - stile, dr, d0, d1, 0f, leafTop);
            South.Box(parts, m.DoorWood, dl + stile, dr - stile, d0, d1, 0f, 0.24f);
            South.Box(parts, m.DoorWood, dl + stile, dr - stile, d0, d1, 0.86f, 0.96f);
            South.Box(parts, m.DoorWood, dl + stile, dr - stile, d0, d1, leafTop - 0.11f, leafTop);
            // 下半的木板（兩塊凹板）、上半的玻璃（中間一支細的直框，像格子窗）
            South.Box(parts, m.DoorWood, dl + stile, dr - stile, -OT / 2f - 0.010f, -OT / 2f + 0.010f, 0.24f, 0.86f);
            South.Box(parts, m.Beam, dl + stile + 0.04f, dr - stile - 0.04f, -OT / 2f + 0.010f, -OT / 2f + 0.013f, 0.30f, 0.80f);
            South.Box(parts, m.Glass, dl + stile, dr - stile, -OT / 2f - 0.004f, -OT / 2f + 0.004f, 0.96f, leafTop - 0.11f);
            South.Box(parts, m.DoorWood, (dl + dr) / 2f - 0.015f, (dl + dr) / 2f + 0.015f, -OT / 2f - 0.012f, -OT / 2f + 0.012f, 0.96f, leafTop - 0.11f);
            South.Box(parts, m.DoorWood, dl + stile, dr - stile, -OT / 2f - 0.012f, -OT / 2f + 0.012f, 1.44f, 1.47f);
            // 拉手（門的西側，鉸鏈在東側）、門弓器
            float hx = dl + stile / 2f;
            parts.Rod(m.Brass, South.Point(hx, d1 + 0.05f, 0.86f), South.Point(hx, d1 + 0.05f, 1.26f), 0.011f, 10);
            foreach (float y in new[] { 0.92f, 1.20f })
                parts.Rod(m.Brass, South.Point(hx, d1, y), South.Point(hx, d1 + 0.05f, y), 0.007f, 8);
            South.Box(parts, m.Iron, dr - 0.34f, dr - 0.08f, d1, d1 + 0.045f, leafTop - 0.10f, leafTop - 0.05f);
            South.Solid(solids, DoorName, l, r, -OT, 0f, 0f, top);
        }

        // ---- 窗 ----

        static void BuildWindows(ApartmentParts parts, RestaurantMaterials m, Transform solids)
        {
            Window(parts, m, solids, South, S.FrontWindowFromX, S.FrontWindowToX, 0.82f, stool: true);
            foreach ((float from, float to) in S.SideWindowBays)
                Window(parts, m, solids, West, from, to, 0.95f, stool: false);

            // 店面的窗下半掛咖啡廳窗簾（黃銅桿、打褶的亞麻布）：外面看不到客人的桌面，上半還是看得到街景
            const float rodY = 1.32f, rodZ = 0.035f;
            float from0 = S.FrontWindowFromX, to0 = S.FrontWindowToX;
            parts.Rod(m.Brass, new Vector3(from0 - 0.02f, rodY, rodZ), new Vector3(to0 + 0.02f, rodY, rodZ), 0.008f, 8);
            foreach (float x in new[] { from0 + 0.01f, to0 - 0.01f })
                parts.Rod(m.Brass, new Vector3(x, rodY, 0f), new Vector3(x, rodY, rodZ), 0.006f, 6);
            parts.For(m.Curtain).AddPleatedSheet(new Vector3((from0 + to0) / 2f, rodY - 0.006f, rodZ), Vector3.forward, Vector3.right,
                to0 - from0 - 0.04f, rodY - S.WindowSill - 0.06f, 0.035f, 11f, 1f / 0.15f);
        }

        /// <summary>
        /// 牆上的一扇窗：深色的木框、每隔 paneWidth 左右一支直框、上面一條橫檔、一整片玻璃；stool = true 時室內側有木頭的窗台板。
        /// 碰撞體蓋住整個窗洞（準心、鏡頭都過不去）。
        /// </summary>
        static void Window(ApartmentParts parts, RestaurantMaterials m, Transform solids, CafeRun run, float a0, float a1, float paneWidth, bool stool)
        {
            const float frame = 0.05f;
            float sill = S.WindowSill, head = S.WindowHead;
            float d0 = -OT + 0.03f, d1 = -0.03f;
            run.Box(parts, m.Sash, a0, a0 + frame, d0, d1, sill, head);
            run.Box(parts, m.Sash, a1 - frame, a1, d0, d1, sill, head);
            run.Box(parts, m.Sash, a0, a1, d0, d1, head - frame, head);
            run.Box(parts, m.Sash, a0, a1, d0, d1, sill, sill + 0.04f);
            int panes = Mathf.Max(1, Mathf.RoundToInt((a1 - a0) / paneWidth));
            for (int k = 1; k < panes; k++)
            {
                float a = Mathf.Lerp(a0, a1, (float)k / panes);
                run.Box(parts, m.Sash, a - 0.022f, a + 0.022f, d0 + 0.02f, d1 - 0.02f, sill + 0.04f, head - frame);
            }
            // 上面的橫窗（欄間）
            run.Box(parts, m.Sash, a0 + frame, a1 - frame, d0 + 0.02f, d1 - 0.02f, head - 0.40f, head - 0.36f);
            run.Box(parts, m.Glass, a0 + frame, a1 - frame, -OT / 2f - 0.004f, -OT / 2f + 0.004f, sill + 0.04f, head - frame);
            if (stool) run.Box(parts, m.Beam, a0 - 0.03f, a1 + 0.03f, -0.02f, 0.045f, sill - 0.025f, sill + 0.002f);
            run.Solid(solids, WindowName, a0, a1, -OT, 0f, sill, head);
        }

        // ---- 廚房的門（隔牆上，關著）----

        /// <summary>通往廚房的門（關著，不能開）：木門、上面一扇小方窗（看得到廚房的燈）、黃銅的推板。碰撞體蓋住整個門洞。</summary>
        static void BuildStaffDoor(ApartmentParts parts, RestaurantMaterials m, Transform solids)
        {
            float a0 = S.StaffDoorFromX, a1 = S.StaffDoorToX, top = S.StaffDoorHeight;
            const float trim = 0.045f;
            float t = S.PassWallThickness;
            Pass.Box(parts, m.Beam, a0, a0 + trim, -t, 0.02f, 0f, top);
            Pass.Box(parts, m.Beam, a1 - trim, a1, -t, 0.02f, 0f, top);
            Pass.Box(parts, m.Beam, a0, a1, -t, 0.02f, top - trim, top);
            float c = (a0 + a1) / 2f;
            const float windowY = 1.50f, half = 0.12f;
            // 門板（小方窗那一段分成上下左右四塊，中間留窗的洞）
            float l = a0 + trim, r = a1 - trim;
            float leaf0 = -t / 2f - 0.02f, leaf1 = -t / 2f + 0.02f;
            Pass.Box(parts, m.DoorWood, l, r, leaf0, leaf1, 0f, windowY - half);
            Pass.Box(parts, m.DoorWood, l, r, leaf0, leaf1, windowY + half, top - trim);
            Pass.Box(parts, m.DoorWood, l, c - half, leaf0, leaf1, windowY - half, windowY + half);
            Pass.Box(parts, m.DoorWood, c + half, r, leaf0, leaf1, windowY - half, windowY + half);
            Pass.Box(parts, m.Glass, c - half, c + half, -t / 2f - 0.004f, -t / 2f + 0.004f, windowY - half, windowY + half);
            // 窗的黃銅框、門板下半的踢板、推板
            Pass.Box(parts, m.Brass, c - half - 0.015f, c + half + 0.015f, leaf1, leaf1 + 0.004f, windowY - half - 0.015f, windowY - half);
            Pass.Box(parts, m.Brass, c - half - 0.015f, c + half + 0.015f, leaf1, leaf1 + 0.004f, windowY + half, windowY + half + 0.015f);
            Pass.Box(parts, m.Brass, c - half - 0.015f, c - half, leaf1, leaf1 + 0.004f, windowY - half, windowY + half);
            Pass.Box(parts, m.Brass, c + half, c + half + 0.015f, leaf1, leaf1 + 0.004f, windowY - half, windowY + half);
            Pass.Box(parts, m.Stainless, l + 0.02f, r - 0.02f, leaf1, leaf1 + 0.003f, 0.03f, 0.25f);
            Pass.Box(parts, m.Brass, c - 0.08f, c + 0.08f, leaf1, leaf1 + 0.004f, 1.00f, 1.25f);
            Pass.Solid(solids, KitchenDoorName, a0, a1, -t, 0f, 0f, top);
        }
    }
}
