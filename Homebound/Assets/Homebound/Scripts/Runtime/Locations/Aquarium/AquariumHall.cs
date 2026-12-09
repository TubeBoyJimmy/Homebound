using System.Collections.Generic;
using UnityEngine;
using S = Homebound.Runtime.Locations.AquariumSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 水族館的外殼（第三版：四區）：每個房間的地板、天花板、牆（開口照 <see cref="AquariumSpec.Walls"/>）、踢腳板；
    /// 大水槽的壓克力和窗框、出入口和各個開口的框、大水槽廳高天花板上的風管和梁、天花板的小光點、腳邊的導引燈、解說牌（背光的剪影，沒有文字）、
    /// 約會長凳的補光燈具、紀念品店關著的門和空白的門牌；入口外面看得到一點的大廳。
    /// 外觀依「區」和材質合併（<see cref="AquariumZoneParts"/>）；牆、地板、壓克力有不可見的碰撞體（Solids 群組，名字見常數）。
    /// </summary>
    public static class AquariumHall
    {
        public const string FloorName = "地板";
        public const string WallName = "牆";
        public const string AcrylicName = "大水槽的壓克力";
        public const string ShopDoorName = "紀念品店的門";

        /// <summary>大水槽的窗框：寬 0.20、凸出牆面 0.10 公尺（推估）。</summary>
        public const float WindowFrameWidth = 0.20f;
        public const float WindowFrameDepth = 0.10f;
        /// <summary>開口（走得過去的、出入口）的框：寬 0.08、凸出牆面 0.03 公尺。</summary>
        const float OpeningFrameWidth = 0.08f;
        const float OpeningFrameDepth = 0.03f;

        public static void Build(AquariumZoneParts parts, AquariumMaterials m, Transform solids)
        {
            foreach (S.Room room in S.Rooms) FloorAndCeiling(parts[room.Zone], m, solids, room);
            foreach (S.Wall wall in S.Walls) BuildWall(parts[wall.Zone], m, solids, wall);
            BuildWindow(parts[AquariumZone.TankHall], m, solids);
            BuildTankHallCeiling(parts[AquariumZone.TankHall], m);
            BuildCeilingDots(parts, m);
            BuildFootLights(parts.Glow, m);
            BuildInfoPanels(parts, m);
            BuildShopDoor(parts[AquariumZone.Finale], m);
            // 入口通道盡頭的牆上一片淡淡的藍光（左轉就是水母廳；沒有任何文字）
            S.Room c = S.Corridor;
            parts[AquariumZone.Corridor].Box(m.CorridorGlow, new Vector3(0f, 1.50f, c.ZMax - 0.006f), new Vector3(2.2f, 1.3f, 0.01f));
        }

        // ---- 地板、天花板 ----

        static Material FloorOf(AquariumMaterials m, AquariumZone zone)
        {
            switch (zone)
            {
                case AquariumZone.TankHall: return m.Floor;
                case AquariumZone.JellyHall: return m.JellyFloor;
                default: return m.PassageFloor;
            }
        }

        static Material WallOf(AquariumMaterials m, AquariumZone zone)
        {
            switch (zone)
            {
                case AquariumZone.TankHall: return m.Wall;
                case AquariumZone.JellyHall: return m.JellyWall;
                default: return m.PassageWall;
            }
        }

        /// <summary>地板（含四邊各半道牆的厚度：開口底下也有地板，見 <see cref="AquariumSpec.FloorRect"/>）、天花板。地板的碰撞體一個房間一個（名字「地板」）。</summary>
        static void FloorAndCeiling(ApartmentParts parts, AquariumMaterials m, Transform solids, S.Room r)
        {
            Rect f = S.FloorRect(r);
            var center = new Vector3(f.center.x, -0.05f, f.center.y);
            var size = new Vector3(f.width, 0.1f, f.height);
            parts.Box(FloorOf(m, r.Zone), center, size);
            ApartmentParts.Solid(solids, FloorName, center, size);
            Material ceiling = r.Zone == AquariumZone.Corridor || r.Zone == AquariumZone.Finale ? m.PassageCeiling : m.Ceiling;
            parts.Box(ceiling, new Vector3(center.x, r.Ceiling + 0.05f, center.z), new Vector3(f.width, 0.1f, f.height));
        }

        // ---- 牆 ----

        /// <summary>
        /// 一面牆：沿著牆從 From 到 To、高到這個房間的天花板、厚 Thickness（在室內面的後面）。開口照順序挖：
        /// 開口之間是整片牆，開口的下面、上面各一片。每一片都同時加上外觀（合併）和碰撞體（名字「牆」）。
        /// 嵌在牆裡的水槽（水母、小魚）：開口的碰撞體由水槽自己加（名字是水槽的名字＋「的玻璃」）；大水槽的窗由 <see cref="BuildWindow"/> 加。
        /// 踢腳板沿著牆走，走得過去的開口那一段不做。
        /// </summary>
        static void BuildWall(ApartmentParts parts, AquariumMaterials m, Transform solids, S.Wall w)
        {
            var run = new CafeRun(w.Origin, w.Along, w.Inward);
            Material material = w.Zone == AquariumZone.TankHall && w.Inward == Vector3.back ? m.TankWall : WallOf(m, w.Zone);
            var openings = new List<S.Opening>(w.Openings);
            openings.Sort((a, b) => a.From.CompareTo(b.From));
            float cursor = w.From;
            foreach (S.Opening o in openings)
            {
                Piece(parts, material, solids, run, cursor, o.From, 0f, w.Height, w.Thickness);
                Piece(parts, material, solids, run, o.From, o.To, 0f, o.Bottom, w.Thickness);
                Piece(parts, material, solids, run, o.From, o.To, o.Top, w.Height, w.Thickness);
                cursor = o.To;
                if (o.Kind == S.OpeningKind.Passage || o.Kind == S.OpeningKind.Entrance) OpeningFrame(parts, m, run, o);
            }
            Piece(parts, material, solids, run, cursor, w.To, 0f, w.Height, w.Thickness);

            // 踢腳板（走得過去的開口不做）
            float start = w.From;
            foreach (S.Opening o in openings)
            {
                if (o.Kind != S.OpeningKind.Passage && o.Kind != S.OpeningKind.Entrance) continue;
                if (o.From > start) run.Box(parts, m.Baseboard, start, o.From, 0f, 0.012f, 0f, 0.08f);
                start = o.To;
            }
            if (w.To > start) run.Box(parts, m.Baseboard, start, w.To, 0f, 0.012f, 0f, 0.08f);
        }

        static void Piece(ApartmentParts parts, Material material, Transform solids, CafeRun run, float a0, float a1, float y0, float y1, float thickness)
        {
            if (a1 - a0 < 1e-3f || y1 - y0 < 1e-3f) return;
            run.Box(parts, material, a0, a1, -thickness, 0f, y0, y1);
            run.Solid(solids, WallName, a0, a1, -thickness, 0f, y0, y1);
        }

        /// <summary>走得過去的開口、出入口的框（深色的金屬，凸出牆面 3 公分）：兩側和上緣。</summary>
        static void OpeningFrame(ApartmentParts parts, AquariumMaterials m, CafeRun run, S.Opening o)
        {
            const float fw = OpeningFrameWidth, fd = OpeningFrameDepth;
            run.Box(parts, m.Trim, o.From - fw, o.From, 0f, fd, 0f, o.Top + fw);
            run.Box(parts, m.Trim, o.To, o.To + fw, 0f, fd, 0f, o.Top + fw);
            run.Box(parts, m.Trim, o.From - fw, o.To + fw, 0f, fd, o.Top, o.Top + fw);
        }

        // ---- 大水槽的窗：壓克力、窗框 ----

        static readonly CafeRun North = new CafeRun(new Vector3(0f, 0f, S.Depth), Vector3.right, Vector3.back);

        static void BuildWindow(ApartmentParts parts, AquariumMaterials m, Transform solids)
        {
            float w = S.HalfWindowWidth, b = S.WindowBottom, t = S.WindowTop;
            // 壓克力：觀眾那一面（很淡的藍綠色、不反射）；碰撞體是整塊壓克力（準心、鏡頭都過不去）
            parts.Quad(m.Acrylic, new Vector3(0f, (b + t) / 2f, S.Depth - 0.001f), Vector3.back, new Vector2(S.WindowWidth, S.WindowHeight), new Rect(0f, 0f, 1f, 1f));
            ApartmentParts.Solid(solids, AcrylicName, new Vector3(0f, (b + t) / 2f, S.Depth + S.AcrylicThickness / 2f), new Vector3(S.WindowWidth, S.WindowHeight, S.AcrylicThickness));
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

        // ---- 大水槽廳的天花板：風管、梁、補光的燈具 ----

        /// <summary>大水槽廳天花板上的風管（沿著廳的深度方向）離中線多遠。</summary>
        public static readonly float[] DuctX = { -7.5f, -2.5f, 2.5f, 7.5f };

        static void BuildTankHallCeiling(ApartmentParts parts, AquariumMaterials m)
        {
            float h = S.CeilingHeight;
            S.Room r = S.TankHall;
            float zMid = (r.ZMin + r.ZMax) / 2f;
            foreach (float x in DuctX)
                parts.Box(m.Duct, new Vector3(x, h - 0.22f, zMid), new Vector3(0.55f, 0.36f, r.Length));
            // 橫的梁：窗的上方、廳的中間、靠後牆
            parts.Box(m.Duct, new Vector3(0f, h - 0.16f, S.Depth - 0.35f), new Vector3(S.Width, 0.32f, 0.70f));
            parts.Box(m.Duct, new Vector3(0f, h - 0.14f, zMid), new Vector3(S.Width, 0.28f, 0.40f));
            parts.Box(m.Duct, new Vector3(0f, h - 0.14f, r.ZMin + 2.6f), new Vector3(S.Width, 0.28f, 0.40f));
            // 約會長凳的補光：天花板上的小投射燈（燈具朝長凳；光源見 AquariumLighting）
            Vector3 at = S.DateFillPosition;
            Vector3 dir = (S.DateFillTarget - at).normalized;
            parts.Rod(m.Fixture, new Vector3(at.x, h, at.z), at, 0.012f, 8);
            parts.Rod(m.Fixture, at - dir * 0.06f, at + dir * 0.10f, 0.055f, 16);
            parts.Disc(m.SpotLens, at + dir * 0.102f, dir, 0.045f, 0.004f, 16);
        }

        // ---- 天花板的小光點（很暗，沒有光源）、真的有光源的崁燈的燈具 ----

        static void BuildCeilingDots(AquariumZoneParts parts, AquariumMaterials m)
        {
            foreach ((AquariumZone zone, float x, float z) in S.CeilingDots)
            {
                float h = CeilingOf(zone, x, z);
                Material lens = zone == AquariumZone.JellyHall ? m.JellyStar : m.Downlight;
                float radius = zone == AquariumZone.JellyHall ? 0.022f : 0.040f;
                parts[zone].Disc(m.Fixture, new Vector3(x, h - 0.004f, z), Vector3.up, radius + 0.025f, 0.008f, 14);
                parts.Glow.Disc(lens, new Vector3(x, h - 0.010f, z), Vector3.up, radius, 0.006f, 14);
            }
            // 真的有光源的崁燈（入口、通道、小魚缸的走廊）：燈具和發光的圓片
            foreach (Vector3 p in AquariumLighting.DownlightFixtures)
            {
                float h = CeilingOf(ZoneAt(p), p.x, p.z);
                parts[ZoneAt(p)].Disc(m.Fixture, new Vector3(p.x, h - 0.004f, p.z), Vector3.up, 0.075f, 0.008f, 18);
                parts.Glow.Disc(m.Downlight, new Vector3(p.x, h - 0.010f, p.z), Vector3.up, 0.050f, 0.006f, 18);
            }
        }

        /// <summary>(x, z) 在哪一區（不在任何房間裡時算大水槽廳）。</summary>
        public static AquariumZone ZoneAt(Vector3 p)
        {
            foreach (S.Room r in S.Rooms)
                if (p.x >= r.XMin - 1e-3f && p.x <= r.XMax + 1e-3f && p.z >= r.ZMin - 1e-3f && p.z <= r.ZMax + 1e-3f) return r.Zone;
            return AquariumZone.TankHall;
        }

        static float CeilingOf(AquariumZone zone, float x, float z)
        {
            foreach (S.Room r in S.Rooms)
                if (r.Zone == zone && x >= r.XMin - 1e-3f && x <= r.XMax + 1e-3f && z >= r.ZMin - 1e-3f && z <= r.ZMax + 1e-3f) return r.Ceiling;
            return S.CeilingHeight;
        }

        // ---- 腳邊的導引燈：每一面牆每 1.2 公尺一個，開口、水槽的地方不做 ----

        /// <summary>導引燈的間距（公尺）、離開口和水槽的距離。暗的展示室要有腳邊的導引燈從入口一路接到出口 [S1]。</summary>
        public const float FootLightSpacing = 1.2f;

        static void BuildFootLights(ApartmentParts glow, AquariumMaterials m)
        {
            foreach (S.Wall w in S.Walls)
            {
                var run = new CafeRun(w.Origin, w.Along, w.Inward);
                for (float a = w.From + 0.6f; a < w.To - 0.4f; a += FootLightSpacing)
                {
                    bool blocked = false;
                    foreach (S.Opening o in w.Openings)
                    {
                        // 走得過去的開口、出入口、窗下的矮牆（窗框凸出 10 公分）旁邊不放；水槽下面照樣放
                        float margin = o.Kind == S.OpeningKind.Tank ? -1f : 0.3f;
                        if (margin >= 0f && a > o.From - margin && a < o.To + margin) blocked = true;
                    }
                    if (blocked) continue;
                    run.Box(glow, m.FootLight, a - 0.10f, a + 0.10f, 0.012f, 0.020f, 0.20f, 0.245f);
                }
            }
        }

        // ---- 解說牌（背光的魚的剪影，沒有文字） ----

        static void BuildInfoPanels(AquariumZoneParts parts, AquariumMaterials m)
        {
            foreach ((AquariumZone zone, Vector3 p, Vector3 n, int cell) in S.InfoPanels)
            {
                bool onXWall = Mathf.Abs(n.x) > 0.5f;
                Vector3 frame = onXWall ? new Vector3(0.03f, S.InfoPanelHeight + 0.06f, S.InfoPanelWidth + 0.06f) : new Vector3(S.InfoPanelWidth + 0.06f, S.InfoPanelHeight + 0.06f, 0.03f);
                parts[zone].Box(m.Trim, p + n * 0.015f, frame);
                parts.Glow.Quad(m.InfoPanel, p + n * 0.0305f, n, new Vector2(S.InfoPanelWidth, S.InfoPanelHeight), AquariumMaterials.SilhouetteUv(cell));
            }
        }

        // ---- 紀念品店（關著的門、空白的門牌；店的內部不做） ----

        static void BuildShopDoor(ApartmentParts parts, AquariumMaterials m)
        {
            var run = new CafeRun(new Vector3(0f, 0f, S.FinaleReturn.ZMax), Vector3.right, Vector3.back);
            float c = S.ShopDoorCenter.x, hw = S.ShopDoorWidth / 2f, h = S.ShopDoorHeight;
            // 門框
            run.Box(parts, m.Trim, c - hw - 0.07f, c - hw, 0f, 0.05f, 0f, h + 0.07f);
            run.Box(parts, m.Trim, c + hw, c + hw + 0.07f, 0f, 0.05f, 0f, h + 0.07f);
            run.Box(parts, m.Trim, c - hw - 0.07f, c + hw + 0.07f, 0f, 0.05f, h, h + 0.07f);
            // 兩扇門（中間一條縫）、直的把手
            run.Box(parts, m.ShopDoor, c - hw, c - 0.004f, 0f, 0.035f, 0f, h);
            run.Box(parts, m.ShopDoor, c + 0.004f, c + hw, 0f, 0.035f, 0f, h);
            foreach (float s in new[] { -1f, 1f })
                run.Box(parts, m.Trim, c + s * 0.06f - 0.012f, c + s * 0.06f + 0.012f, 0.035f, 0.075f, 0.85f, 1.35f);
            // 空白的門牌（之後的任務放店名的圖形）
            Vector3 sign = S.ShopSignCenter;
            run.Box(parts, m.ShopSign, sign.x - S.ShopSignSize.x / 2f, sign.x + S.ShopSignSize.x / 2f, 0f, 0.03f, sign.y - S.ShopSignSize.y / 2f, sign.y + S.ShopSignSize.y / 2f);
        }

        // ---- 入口外面（暗暗的大廳，沒有碰撞體、不在可走範圍） ----

        /// <summary>入口外面看得到的那一段的內寬。</summary>
        public const float OutsideWidth = 3.0f;

        public static void BuildOutside(ApartmentParts parts, AquariumMaterials m)
        {
            float z1 = -S.HalfWall, z0 = z1 - S.OutsideLength;
            float hw = OutsideWidth / 2f, h = S.OutsideHeight;
            float zc = (z0 + z1) / 2f, len = z1 - z0;
            // 地板接到通道的地板（通道的地板蓋到出入口的牆厚那一段，這裡從牆的外面開始，兩片不重疊）
            parts.Box(m.CorridorFloor, new Vector3(0f, -0.05f, (z0 + z1) / 2f), new Vector3(OutsideWidth + 0.4f, 0.1f, len));
            parts.Box(m.Ceiling, new Vector3(0f, h + 0.05f, zc), new Vector3(OutsideWidth + 0.4f, 0.1f, len));
            parts.Box(m.CorridorWall, new Vector3(-hw - 0.1f, h / 2f, zc), new Vector3(0.2f, h, len));
            parts.Box(m.CorridorWall, new Vector3(hw + 0.1f, h / 2f, zc), new Vector3(0.2f, h, len));
            parts.Box(m.CorridorWall, new Vector3(0f, h / 2f, z0 - 0.1f), new Vector3(OutsideWidth + 0.4f, h, 0.2f));
            // 盡頭的牆上一片淡淡的藍光（沒有任何文字）
            parts.Box(m.CorridorGlow, new Vector3(0f, 1.55f, z0 + 0.005f), new Vector3(1.8f, 1.1f, 0.01f));
            foreach (float s in new[] { -1f, 1f })
            {
                parts.Box(m.Baseboard, new Vector3(s * (hw - 0.006f), 0.04f, zc), new Vector3(0.012f, 0.08f, len));
                for (float z = z0 + 0.6f; z < z1 - 0.3f; z += FootLightSpacing)
                    parts.Box(m.FootLight, new Vector3(s * (hw - 0.016f), 0.22f, z), new Vector3(0.008f, 0.045f, 0.20f));
            }
        }
    }
}
