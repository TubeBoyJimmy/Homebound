using UnityEngine;
using S = Homebound.Runtime.Locations.CafeSpec;
using P = Homebound.Runtime.Locations.CafeProps;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 咖啡廳（地點 cafe，Public，有背景客人）：住家站附近、街角的小咖啡廳（喫茶店），永遠是晚上。尺寸與配置見 <see cref="CafeSpec"/>。
    /// 內容：木地板、下半木板上半灰泥的牆、深色的木樑；南牆是店門和兩片櫥窗，西牆是面向另一條街的窗；
    /// 西牆、東牆下的卡座和兩人桌（<see cref="CafeFurniture"/>）、西北角靠窗的約會桌；東側 L 形的吧台、糕點櫃、後櫃（<see cref="CafeCounter"/>）；
    /// 每張桌子上方一盞吊燈、牆上的壁燈和抽象的掛畫、盆栽；窗外是夜晚的街道（<see cref="CafeStreetView"/>）。
    /// <para>
    /// 內容規則：沒有任何文字、標誌、品牌（菜單板、掛畫都是線條和色塊）；沒有酒類的東西；沒有人像、監視器、鏡子；沒有店員的模型。
    /// </para>
    /// 座位都是一般高度的 SeatSpot：約會那兩個的物件名稱是 <see cref="CafeSpec.HeroineDateSeatName"/>、<see cref="CafeSpec.PlayerDateSeatName"/>。
    /// 裝飾零件依材質合併；牆、地板、家具本體有不可見的碰撞體（都在 Solids 群組）。室內的東西放在 <see cref="InteriorGroupName"/> 群組，
    /// 窗外的街景放在 <see cref="ExteriorGroupName"/> 群組。會投影子的即時燈只有兩盞（<see cref="MainLightName"/>、<see cref="CounterLightName"/>）。
    /// </summary>
    public sealed class CafeLocation : LocationBuilder
    {
        public const string InteriorGroupName = "Interior";
        public const string ExteriorGroupName = "Exterior";
        public const string SolidsGroupName = "Solids";
        public const string MainLightName = "CafeMainLight";
        public const string CounterLightName = "CafeCounterLight";
        public const string PendantLightName = "CafePendantLight";
        public const string ShowcaseLightName = "CafeShowcaseLight";

        const int Seed = 20261209;
        const float H = S.CeilingHeight;
        const float HW = S.HalfWidth;
        const float D = S.Depth;
        const float OT = S.OuterWallThickness;
        /// <summary>牆的下半是木板，到這個高度（公尺）；上面是灰泥。</summary>
        const float WainscotTop = 0.90f;

        /// <summary>環境光（室內沒有烘焙的間接光，靠它補牆面互相反射的光）：暖色、比車廂暗。</summary>
        static readonly Color AmbientSky = new Color(0.375f, 0.312f, 0.250f);
        static readonly Color AmbientEquator = new Color(0.312f, 0.262f, 0.212f);
        static readonly Color AmbientGround = new Color(0.212f, 0.175f, 0.144f);
        /// <summary>窗外遠處的夜霧：城市的光害（比夜空亮一點、偏紫）。</summary>
        static readonly Color CityHaze = new Color(0.030f, 0.028f, 0.042f);
        /// <summary>主燈、吧台燈的顏色（比吊燈白一點的暖白）。</summary>
        static readonly Color WarmWhite = new Color(1f, 0.87f, 0.70f);
        /// <summary>燈的強度（對照截圖調的：比車廂暗、桌面是一圈一圈的暖光）。</summary>
        const float MainLightIntensity = 2.2f;
        const float CounterLightIntensity = 1.8f;
        const float PendantLightIntensity = 1.8f;

        // 四面牆的座標：along 沿著牆、outward 往室內
        static readonly CafeRun South = new CafeRun(Vector3.zero, Vector3.right, Vector3.forward);
        static readonly CafeRun North = new CafeRun(new Vector3(0f, 0f, D), Vector3.right, Vector3.back);
        static readonly CafeRun West = new CafeRun(new Vector3(-HW, 0f, 0f), Vector3.forward, Vector3.right);
        static readonly CafeRun East = new CafeRun(new Vector3(HW, 0f, 0f), Vector3.forward, Vector3.left);

        public override void Build(LocationRoot root)
        {
            // 第八批 W4-F：現在是一天裡的哪一段（沒有時鐘時是晚上）；白天的樣子由 CafeDaylight 換，晚上照原本的做法建
            DayPhase phase = SceneTime.Current;
            var owned = new GameObject("OwnedAssets").AddComponent<ApartmentOwnedAssets>();
            owned.transform.SetParent(root.transform, false);
            var random = new System.Random(Seed);
            CafeMaterials m = CafeMaterials.Create(owned, random);
            Transform interior = ApartmentParts.Group(root.transform, InteriorGroupName);
            Transform exterior = ApartmentParts.Group(root.transform, ExteriorGroupName);
            Transform solids = ApartmentParts.Group(interior, SolidsGroupName);
            Transform seats = ApartmentParts.Group(interior, "Seats");
            var parts = new ApartmentParts(owned);
            var lathe = new CafeLathe(owned);
            // 發光的、透明的、吊在半空的燈罩都不投影子（主燈在天花板附近，燈罩的影子會變成桌上的一大塊黑）
            foreach (Material noShadow in new[] { m.LampGlow, m.Downlight, m.CeilingLamp, m.Sconce, m.ShowcaseGlow, m.Glass, m.ShowcaseGlass, m.HopperGlass, m.LampShade })
            {
                parts.NoShadows(noShadow);
                lathe.NoShadows(noShadow);
            }

            BuildShell(parts, m, solids);
            BuildFrontWall(parts, m, solids);
            BuildSideWindows(parts, m, solids);
            BuildBackDoors(parts, m);
            CafeFurniture.Build(parts, m, seats, solids);
            CafeCounter.Build(parts, lathe, m, solids, seats, random);
            Transform gate = CafeCounter.BuildGate(interior, m, solids, out Collider gateSolid);
            BuildPlants(parts, lathe, m, solids, random);
            BuildDecor(parts, lathe, m);
            BuildLamps(parts, lathe, m);
            parts.Flush(interior, "Merged");
            lathe.Flush(interior, "Turned");

            CafeStreetView.Build(exterior, owned, m, random, daytime: CafeDaylight.LookFor(phase) == CafeDaylight.Look.Day);

            Transform lighting = ApartmentParts.Group(interior, "Lighting");
            // 會投影子的只有這兩盞：客席中央、吧台上方。都是貼著天花板往下照的廣角聚光燈
            // （點光源離天花板太近，天花板上會有一大塊過曝的亮斑；聚光燈也只要算一張陰影圖）
            Spot(lighting, MainLightName, S.MainLightPosition, WarmWhite, MainLightIntensity, 10f, 172f, LightShadows.Soft);
            Spot(lighting, CounterLightName, S.CounterLightPosition, WarmWhite, CounterLightIntensity, 7f, 160f, LightShadows.Soft);
            // 每張桌子上方的吊燈：往下照的聚光燈，不投影子
            foreach (S.TableSet t in S.Tables)
            {
                Vector3 c = t.TableCenter;
                Spot(lighting, PendantLightName, new Vector3(c.x, S.PendantBottom + 0.02f, c.z), CafeMaterials.WarmLight, PendantLightIntensity, 2.8f, 124f, LightShadows.None);
            }
            // 糕點櫃裡的燈（照亮糕點；範圍很小）
            S.Footprint showcase = S.Showcase;
            ApartmentLighting.Point(lighting, ShowcaseLightName, new Vector3(showcase.XMin + 0.16f, showcase.Height - 0.12f, (showcase.ZMin + showcase.ZMax) / 2f),
                new Color(1f, 0.93f, 0.80f), 0.55f, 1.2f, LightShadows.None);
            ApplyNightEnvironment();
            ApartmentLighting.PostProcess(lighting, owned, "CafePost", 0.40f, 0.16f);
            ReflectionProbe probe = ApartmentLighting.Probe(lighting, "CafeProbe", new Vector3(0f, H / 2f, D / 2f), new Vector3(S.Width, H, D), CarLighting.NightSky);

            root.SetWalkable(S.CreateWalkable());
            root.CameraBackground = CarLighting.NightSky;
            root.AddSpawn(LocationRoot.DefaultSpawnId, S.StartSpot, S.StartYaw);
            // heroine_table 一定要排在 heroine_counter（吧台椅那邊）前面：沒指定出生點時她用第一個（約會桌旁邊）
            root.AddSpawn(S.HeroineTableSpawnId, S.HeroineTableSpot, S.HeroineTableYaw);
            root.AddSpawn(S.HeroineBarSpawnId, S.HeroineBarSpot, S.HeroineBarYaw);
            // 咖啡吧台：器材和工具建在吧台西段的檯面上（要在反射探針算圖之前建好）
            var bar = root.gameObject.AddComponent<CafeBar>();
            bar.Setup(root, interior, gate, gateSolid);
            // 客人桌上的東西（跟著背景客人坐的位置擺）和吧台的點單循環（第八批）
            var tables = root.gameObject.AddComponent<CafeTables>();
            tables.Setup(root, interior, owned, m);
            root.gameObject.AddComponent<CafeOrders>().Setup(bar, tables, owned, m);
            foreach (Vector3 spot in S.WaitingSpots) root.AddPassengerSpot(PassengerPose.Stand, spot, S.WaitingYaw);
            // 第八批 W4-F：白天換成白天的樣子（窗外的街、太陽、窗光、店裡的燈暗一點）；之後時鐘變了也在原地跟著換
            root.gameObject.AddComponent<CafeDaylight>().Init(root, m, exterior, lighting, probe, phase);
            probe.RenderProbe();
        }

        /// <summary>晚上的環境光和夜霧（建地點時設定；白天的咖啡廳換回晚上時，<see cref="CafeDaylight"/> 也用這一份）。</summary>
        public static void ApplyNightEnvironment()
        {
            ApartmentLighting.Ambient(AmbientSky, AmbientEquator, AmbientGround);
            ApartmentLighting.Fog(true, CityHaze, 30f, 220f);
        }

        /// <summary>往下照的聚光燈（主燈、吧台燈、吊燈）。angle 是光錐的角度（度）。</summary>
        static Light Spot(Transform parent, string name, Vector3 position, Color color, float intensity, float range, float angle, LightShadows shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.spotAngle = angle;
            light.innerSpotAngle = angle * 0.45f;
            light.shadows = shadows;
            light.shadowStrength = 0.8f;
            light.shadowNearPlane = 0.1f;
            return light;
        }

        // ---- 外殼：地板、天花板、四面牆、牆板、木樑 ----

        static void BuildShell(ApartmentParts parts, CafeMaterials m, Transform solids)
        {
            parts.Box(m.Floor, new Vector3(0f, -0.05f, D / 2f), new Vector3(S.Width, 0.1f, D));
            ApartmentParts.Solid(solids, "地板", new Vector3(0f, -0.05f, D / 2f), new Vector3(S.Width, 0.1f, D));
            parts.Box(m.Ceiling, new Vector3(0f, H + 0.05f, D / 2f), new Vector3(S.Width + 2f * OT, 0.1f, D + 2f * OT));

            // 南牆（店面）：櫥窗、門、櫥窗
            Wall(parts, m.Plaster, solids, South, -HW - OT, HW + OT,
                (S.FrontWindowWestFromX, S.FrontWindowWestToX, S.FrontWindowSill, S.FrontWindowHead),
                (S.DoorLeftX, S.DoorRightX, 0f, S.DoorHeight),
                (S.FrontWindowEastFromX, S.FrontWindowEastToX, S.FrontWindowSill, S.FrontWindowHead));
            // 西牆：四格窗
            var bays = new (float, float, float, float)[S.SideWindowBays.Length];
            for (int i = 0; i < bays.Length; i++) bays[i] = (S.SideWindowBays[i].from, S.SideWindowBays[i].to, S.SideWindowSill, S.SideWindowHead);
            Wall(parts, m.Plaster, solids, West, 0f, D, bays);
            Wall(parts, m.Plaster, solids, North, -HW - OT, HW + OT);
            Wall(parts, m.Plaster, solids, East, 0f, D);

            // 牆的下半：木板（北牆避開兩扇門；南牆櫥窗底下只到窗台；西牆到窗台，上面一整條木頭的窗台板）
            Wainscot(parts, m, North, -HW, S.RestroomDoorFromX, WainscotTop, cap: true);
            Wainscot(parts, m, North, S.RestroomDoorToX, S.StaffDoorFromX, WainscotTop, cap: true);
            Wainscot(parts, m, North, S.StaffDoorToX, HW, WainscotTop, cap: true);
            Wainscot(parts, m, East, 0f, D, WainscotTop, cap: true);
            Wainscot(parts, m, West, 0f, D, S.SideWindowSill - 0.025f, cap: false);
            West.Box(parts, m.Beam, 0f, D, -0.035f, 0.045f, S.SideWindowSill - 0.025f, S.SideWindowSill + 0.002f);
            Wainscot(parts, m, South, -HW, S.FrontWindowWestFromX, WainscotTop, cap: true);
            Wainscot(parts, m, South, S.FrontWindowWestFromX, S.FrontWindowWestToX, S.FrontWindowSill - 0.025f, cap: false);
            Wainscot(parts, m, South, S.FrontWindowWestToX, S.DoorLeftX, WainscotTop, cap: true);
            Wainscot(parts, m, South, S.DoorRightX, S.FrontWindowEastFromX, WainscotTop, cap: true);
            Wainscot(parts, m, South, S.FrontWindowEastFromX, S.FrontWindowEastToX, S.FrontWindowSill - 0.025f, cap: false);
            Wainscot(parts, m, South, S.FrontWindowEastToX, HW, WainscotTop, cap: true);

            // 天花板的木樑（橫跨店寬，在桌子和桌子之間的上方）
            foreach (float z in BeamZ)
                parts.Box(m.Beam, new Vector3(0f, H - 0.08f, z), new Vector3(S.Width, 0.16f, 0.12f));
            // 天花板和牆交界的線板
            foreach (CafeRun run in new[] { North, East, West, South })
            {
                bool alongX = Mathf.Abs(run.Along.x) > 0.5f;
                run.Box(parts, m.Beam, alongX ? -HW : 0f, alongX ? HW : D, 0f, 0.03f, H - 0.06f, H);
            }
        }

        static readonly float[] BeamZ = { 1.40f, 2.60f, 3.80f, 5.00f, 6.20f };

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
                WallPiece(parts, material, solids, run, cursor, a0, 0f, H);
                WallPiece(parts, material, solids, run, a0, a1, 0f, bottom);
                WallPiece(parts, material, solids, run, a0, a1, top, H);
                cursor = a1;
            }
            WallPiece(parts, material, solids, run, cursor, to, 0f, H);
        }

        static void WallPiece(ApartmentParts parts, Material material, Transform solids, CafeRun run, float a0, float a1, float y0, float y1)
        {
            if (a1 - a0 < 1e-3f || y1 - y0 < 1e-3f) return;
            run.Box(parts, material, a0, a1, -OT, 0f, y0, y1);
            run.Solid(solids, "牆", a0, a1, -OT, 0f, y0, y1);
        }

        /// <summary>牆的下半的木板：深色的踢腳、木板（每 0.6 公尺一條壓條）、上緣的木條（cap）。</summary>
        static void Wainscot(ApartmentParts parts, CafeMaterials m, CafeRun run, float a0, float a1, float top, bool cap)
        {
            if (a1 - a0 < 0.02f) return;
            run.Box(parts, m.Baseboard, a0, a1, 0f, 0.016f, 0f, 0.08f);
            run.Box(parts, m.Wainscot, a0, a1, 0f, 0.012f, 0.08f, top);
            for (float a = a0 + 0.30f; a < a1 - 0.10f; a += 0.60f)
                run.Box(parts, m.Wainscot, a - 0.02f, a + 0.02f, 0.012f, 0.018f, 0.08f, top);
            if (cap) run.Box(parts, m.Beam, a0, a1, 0f, 0.03f, top, top + 0.03f);
        }

        // ---- 店面（南牆）：門和兩片櫥窗 ----

        static void BuildFrontWall(ApartmentParts parts, CafeMaterials m, Transform solids)
        {
            Window(parts, m, solids, South, "櫥窗", S.FrontWindowWestFromX, S.FrontWindowWestToX, S.FrontWindowSill, S.FrontWindowHead, 0.75f, stool: true);
            Window(parts, m, solids, South, "櫥窗", S.FrontWindowEastFromX, S.FrontWindowEastToX, S.FrontWindowSill, S.FrontWindowHead, 0.75f, stool: true);

            // 店門（單開，關著）：木框鑲玻璃，下面是木板；室內側有黃銅的直條拉手，上面是門弓器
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
            South.Box(parts, m.DoorWood, dl + stile, dr - stile, d0, d1, 0.92f, 1.02f);
            South.Box(parts, m.DoorWood, dl + stile, dr - stile, d0, d1, leafTop - 0.11f, leafTop);
            South.Box(parts, m.DoorWood, dl + stile, dr - stile, -OT / 2f - 0.010f, -OT / 2f + 0.010f, 0.24f, 0.92f);
            South.Box(parts, m.Glass, dl + stile, dr - stile, -OT / 2f - 0.004f, -OT / 2f + 0.004f, 1.02f, leafTop - 0.11f);
            float hx = dr - stile / 2f;
            parts.Rod(m.Brass, South.Point(hx, d1 + 0.05f, 0.86f), South.Point(hx, d1 + 0.05f, 1.26f), 0.011f, 10);
            foreach (float y in new[] { 0.92f, 1.20f })
                parts.Rod(m.Brass, South.Point(hx, d1, y), South.Point(hx, d1 + 0.05f, y), 0.007f, 8);
            South.Box(parts, m.Sash, dl + 0.06f, dl + 0.32f, d1, d1 + 0.045f, leafTop - 0.10f, leafTop - 0.05f);
            South.Solid(solids, "店門", l, r, -OT, 0f, 0f, top);

            // 門口的腳踏墊
            parts.Box(m.DoorMat, new Vector3(S.DoorCenterX, 0.006f, 0.44f), new Vector3(0.80f, 0.012f, 0.52f));
        }

        /// <summary>
        /// 牆上的一扇窗：深色的鋼框、每隔 paneWidth 左右一支直框、上面一條橫檔、一整片玻璃；stool = true 時室內側有木頭的窗台板。
        /// 碰撞體蓋住整個窗洞（準心、鏡頭都過不去）。
        /// </summary>
        static void Window(ApartmentParts parts, CafeMaterials m, Transform solids, CafeRun run, string name, float a0, float a1, float sill, float head,
            float paneWidth, bool stool)
        {
            const float frame = 0.05f;
            float d0 = -OT + 0.03f, d1 = -0.03f;
            run.Box(parts, m.Sash, a0, a0 + frame, d0, d1, sill, head);
            run.Box(parts, m.Sash, a1 - frame, a1, d0, d1, sill, head);
            run.Box(parts, m.Sash, a0, a1, d0, d1, head - frame, head);
            run.Box(parts, m.Sash, a0, a1, d0, d1, sill, sill + 0.04f);
            int panes = Mathf.Max(1, Mathf.RoundToInt((a1 - a0) / paneWidth));
            for (int k = 1; k < panes; k++)
            {
                float a = Mathf.Lerp(a0, a1, (float)k / panes);
                run.Box(parts, m.Sash, a - 0.02f, a + 0.02f, d0 + 0.02f, d1 - 0.02f, sill + 0.04f, head - frame);
            }
            if (head - sill > 1.25f)
                run.Box(parts, m.Sash, a0 + frame, a1 - frame, d0 + 0.02f, d1 - 0.02f, head - 0.42f, head - 0.38f);
            run.Box(parts, m.Glass, a0 + frame, a1 - frame, -OT / 2f - 0.004f, -OT / 2f + 0.004f, sill + 0.04f, head - frame);
            if (stool) run.Box(parts, m.Beam, a0 - 0.03f, a1 + 0.03f, -0.035f, 0.045f, sill - 0.025f, sill + 0.002f);
            run.Solid(solids, name, a0, a1, -OT, 0f, sill, head);
        }

        // ---- 西牆的窗 ----

        static void BuildSideWindows(ApartmentParts parts, CafeMaterials m, Transform solids)
        {
            foreach ((float from, float to) in S.SideWindowBays)
                Window(parts, m, solids, West, "窗", from, to, S.SideWindowSill, S.SideWindowHead, 1.0f, stool: false);
        }

        // ---- 北牆上兩扇關著的門（裝飾） ----

        static void BuildBackDoors(ApartmentParts parts, CafeMaterials m)
        {
            FlushDoor(parts, m, North, S.RestroomDoorFromX, S.RestroomDoorToX, handleAtEnd: true);
            FlushDoor(parts, m, North, S.StaffDoorFromX, S.StaffDoorToX, handleAtEnd: false);
        }

        /// <summary>貼在牆面上的一扇門（不能開，沒有自己的碰撞體，後面就是牆）：門板、門框、黃銅的把手。</summary>
        static void FlushDoor(ApartmentParts parts, CafeMaterials m, CafeRun run, float a0, float a1, bool handleAtEnd)
        {
            const float trim = 0.045f;
            float top = S.BackDoorHeight;
            run.Box(parts, m.DoorWood, a0 + trim, a1 - trim, 0f, 0.028f, 0.01f, top - trim);
            run.Box(parts, m.Beam, a0, a0 + trim, 0f, 0.04f, 0f, top);
            run.Box(parts, m.Beam, a1 - trim, a1, 0f, 0.04f, 0f, top);
            run.Box(parts, m.Beam, a0, a1, 0f, 0.04f, top - trim, top);
            // 門板上的兩塊凹板（線條）
            foreach ((float y0, float y1) in new[] { (0.16f, 0.88f), (1.04f, top - 0.20f) })
                run.Box(parts, m.Beam, a0 + trim + 0.10f, a1 - trim - 0.10f, 0.028f, 0.030f, y0, y1);
            float ha = handleAtEnd ? a1 - trim - 0.07f : a0 + trim + 0.07f;
            float toward = handleAtEnd ? -1f : 1f;
            parts.Disc(m.Brass, run.Point(ha, 0.034f, 0.98f), run.Outward, 0.026f, 0.008f, 16);
            parts.Rod(m.Brass, run.Point(ha, 0.034f, 0.98f), run.Point(ha, 0.075f, 0.98f), 0.008f, 8);
            parts.Rod(m.Brass, run.Point(ha, 0.075f, 0.98f), run.Point(ha + toward * 0.11f, 0.075f, 0.98f), 0.008f, 8);
        }

        // ---- 植物：花台、櫥窗前的盆栽 ----

        static void BuildPlants(ApartmentParts parts, CafeLathe lathe, CafeMaterials m, Transform solids, System.Random random)
        {
            // 西牆卡座北端的木頭花台：把一般座位和約會桌隔開
            S.Footprint f = S.Planter;
            float xMid = (f.XMin + f.XMax) / 2f, zMid = (f.ZMin + f.ZMax) / 2f;
            parts.Box(m.Dark, new Vector3(xMid, 0.025f, zMid), new Vector3(f.SizeX - 0.04f, 0.05f, f.SizeZ - 0.04f));
            parts.Box(m.BoothWood, new Vector3(xMid, (0.05f + f.Height - 0.03f) / 2f, zMid), new Vector3(f.SizeX, f.Height - 0.08f, f.SizeZ));
            parts.Box(m.Beam, new Vector3(xMid, f.Height - 0.015f, f.ZMin + 0.015f), new Vector3(f.SizeX, 0.03f, 0.03f));
            parts.Box(m.Beam, new Vector3(xMid, f.Height - 0.015f, f.ZMax - 0.015f), new Vector3(f.SizeX, 0.03f, 0.03f));
            parts.Box(m.Beam, new Vector3(f.XMax - 0.015f, f.Height - 0.015f, zMid), new Vector3(0.03f, 0.03f, f.SizeZ - 0.06f));
            parts.Box(m.Soil, new Vector3(xMid, f.Height - 0.035f, zMid), new Vector3(f.SizeX - 0.04f, 0.01f, f.SizeZ - 0.06f));
            for (int i = 0; i < 3; i++)
                P.Leaves(parts, m, random, new Vector3(f.XMin + 0.12f + i * 0.17f, f.Height - 0.04f, zMid), 7, 0.28f, 0.52f, 12f, 0.045f);
            ApartmentParts.Solid(solids, f.Name, f.Center, f.Size);

            // 店面櫥窗前的兩盆虎尾蘭（葉子直直往上，不會伸出窗外）
            foreach (Vector3 p in S.WindowPlants)
            {
                const float potHeight = 0.36f;
                P.Pot(parts, lathe, m, p, S.WindowPlantRadius, potHeight);
                P.Leaves(parts, m, random, p + Vector3.up * (potHeight - 0.03f), 12, 0.55f, 1.0f, 9f, 0.065f);
                // 花盆是圓的：碰撞體用圓柱形（膠囊），方塊的四個角會超出可走範圍扣掉的那個圓
                var pot = new GameObject("盆栽");
                pot.transform.SetParent(solids, false);
                pot.transform.localPosition = p + Vector3.up * 0.25f;
                var capsule = pot.AddComponent<CapsuleCollider>();
                capsule.radius = S.WindowPlantRadius;
                capsule.height = 0.5f;
            }
        }

        // ---- 小東西：掛畫、壁燈、桌上的糖罐和紙巾、天花板的崁燈和冷氣 ----

        static void BuildDecor(ApartmentParts parts, CafeLathe lathe, CafeMaterials m)
        {
            // 抽象的掛畫（沒有文字、沒有人物）：北牆（約會桌的卡座和化妝室的門之間）、東牆（卡座上方兩張）
            Picture(parts, m, new Vector3(-1.42f, 1.52f, D), Vector3.back, 0.40f, 0.60f, 0);
            Picture(parts, m, new Vector3(HW, 1.56f, 0.80f), Vector3.left, 0.40f, 0.60f, 1);
            Picture(parts, m, new Vector3(HW, 1.56f, 2.00f), Vector3.left, 0.40f, 0.60f, 0);
            Picture(parts, m, new Vector3(S.DateTableCenterX, 1.62f, D), Vector3.back, 0.34f, 0.51f, 1);

            // 壁燈：西牆窗和窗之間的柱子上、東牆、北牆
            (float from, float to)[] bays = S.SideWindowBays;
            for (int i = 0; i + 1 < bays.Length; i++)
                Sconce(parts, lathe, m, new Vector3(-HW, 1.74f, (bays[i].to + bays[i + 1].from) / 2f), Vector3.right);
            Sconce(parts, lathe, m, new Vector3(HW, 1.74f, 1.40f), Vector3.left);
            Sconce(parts, lathe, m, new Vector3(HW, 1.74f, S.CounterSouthZ - 0.28f), Vector3.left);
            Sconce(parts, lathe, m, new Vector3(-0.45f, 2.20f, D), Vector3.back);

            // 每張桌子靠邊放糖罐和紙巾架（放在離走道遠的那一側，桌子中間留空）
            foreach (S.TableSet t in S.Tables)
            {
                // 位置和客人桌上的東西（CafeTables）共用同一個計算，擺東西時才避得開
                S.Condiments(t, out Vector3 jar, out Vector3 napkin, out Vector3 along);
                parts.For(m.Ceramic).AddCylinder(jar, jar + Vector3.up * 0.065f, 0.030f, 14);
                parts.Disc(m.Chrome, jar + Vector3.up * 0.070f, Vector3.up, 0.031f, 0.010f, 14);
                Quaternion rot = Quaternion.LookRotation(along, Vector3.up);
                parts.Box(m.Iron, napkin + Vector3.up * 0.006f, new Vector3(0.05f, 0.012f, 0.11f), rot);
                foreach (float s in new[] { -1f, 1f })
                    parts.Box(m.Iron, napkin + Vector3.up * 0.045f + rot * new Vector3(s * 0.022f, 0f, 0f), new Vector3(0.004f, 0.07f, 0.10f), rot);
                parts.Box(m.Paper, napkin + Vector3.up * 0.048f, new Vector3(0.036f, 0.075f, 0.092f), rot);
            }

            // 天花板的崁燈（主走道上方、吧台上方）：白色的框和發光的燈面
            foreach (Vector3 d in Downlights)
            {
                parts.Disc(m.Ceiling, new Vector3(d.x, H - 0.003f, d.z), Vector3.up, 0.060f, 0.006f, 20);
                parts.Disc(m.Downlight, new Vector3(d.x, H - 0.007f, d.z), Vector3.up, 0.046f, 0.006f, 20);
            }
            // 兩盞主要的燈（會投影子的那兩盞）的燈具：貼在天花板上的圓形吸頂燈
            foreach (Vector3 lamp in new[] { S.MainLightPosition, S.CounterLightPosition })
            {
                parts.Disc(m.Iron, new Vector3(lamp.x, H - 0.012f, lamp.z), Vector3.up, 0.19f, 0.024f, 28);
                parts.Disc(m.CeilingLamp, new Vector3(lamp.x, H - 0.032f, lamp.z), Vector3.up, 0.165f, 0.018f, 28);
            }

            // 店面兩片櫥窗下半的咖啡廳窗簾（黃銅桿、打褶的亞麻布）：從外面看不到客人的桌面，上半還是看得到街景
            foreach ((float from, float to) in new[] { (S.FrontWindowWestFromX, S.FrontWindowWestToX), (S.FrontWindowEastFromX, S.FrontWindowEastToX) })
            {
                const float rodY = 1.22f, rodZ = 0.035f;
                parts.Rod(m.Brass, new Vector3(from - 0.02f, rodY, rodZ), new Vector3(to + 0.02f, rodY, rodZ), 0.008f, 8);
                foreach (float x in new[] { from + 0.01f, to - 0.01f })
                    parts.Rod(m.Brass, new Vector3(x, rodY, 0f), new Vector3(x, rodY, rodZ), 0.006f, 6);
                parts.For(m.Curtain).AddPleatedSheet(new Vector3((from + to) / 2f, rodY - 0.006f, rodZ), Vector3.forward, Vector3.right,
                    to - from - 0.04f, rodY - S.FrontWindowSill - 0.06f, 0.035f, 11f, 1f / 0.15f);
            }
            // 天花板的嵌入式冷氣（四方吹）：在主走道靠裡面那一段的上方
            var ac = new Vector3(-0.20f, H, 5.60f);
            parts.Box(m.Ceiling, ac + Vector3.down * 0.012f, new Vector3(0.66f, 0.024f, 0.66f));
            parts.Box(m.Dark, ac + Vector3.down * 0.025f, new Vector3(0.40f, 0.002f, 0.40f));
            foreach (float s in new[] { -1f, 1f })
            {
                parts.Box(m.Dark, ac + new Vector3(s * 0.27f, -0.025f, 0f), new Vector3(0.05f, 0.002f, 0.48f));
                parts.Box(m.Dark, ac + new Vector3(0f, -0.025f, s * 0.27f), new Vector3(0.48f, 0.002f, 0.05f));
            }
        }

        /// <summary>崁燈的位置（天花板上；避開木樑、冷氣和主燈）。</summary>
        static readonly Vector3[] Downlights =
        {
            new Vector3(-0.20f, 0f, 0.80f), new Vector3(-0.20f, 0f, 2.00f), new Vector3(-0.20f, 0f, 4.40f),
            new Vector3(-0.20f, 0f, 6.85f), new Vector3(-0.90f, 0f, 7.75f),
            new Vector3(1.66f, 0f, 3.26f), new Vector3(1.66f, 0f, 4.40f), new Vector3(1.66f, 0f, 6.80f), new Vector3(1.66f, 0f, 7.80f),
        };

        /// <summary>牆上的一張掛畫：深色的木框和畫（<see cref="CafeMaterials.PictureUv"/> 的第 index 張）。wallPoint 在牆面上，normal 朝室內。</summary>
        static void Picture(ApartmentParts parts, CafeMaterials m, Vector3 wallPoint, Vector3 normal, float width, float height, int index)
        {
            bool onXWall = Mathf.Abs(normal.x) > 0.5f;
            Vector3 size = onXWall ? new Vector3(0.03f, height + 0.06f, width + 0.06f) : new Vector3(width + 0.06f, height + 0.06f, 0.03f);
            parts.Box(m.PictureFrame, wallPoint + normal * 0.015f, size);
            parts.Quad(m.Picture, wallPoint + normal * 0.0305f, normal, new Vector2(width, height), CafeMaterials.PictureUv(index));
        }

        /// <summary>壁燈：黃銅的底座和短臂、往上開口的發光燈罩。wallPoint 在牆面上，normal 朝室內。</summary>
        static void Sconce(ApartmentParts parts, CafeLathe lathe, CafeMaterials m, Vector3 wallPoint, Vector3 normal)
        {
            parts.Disc(m.Brass, wallPoint + normal * 0.008f, normal, 0.05f, 0.016f, 16);
            Vector3 arm = wallPoint + normal * 0.10f;
            parts.Rod(m.Brass, wallPoint + normal * 0.016f, arm, 0.009f, 8);
            parts.Rod(m.Brass, arm + Vector3.down * 0.02f, arm + Vector3.up * 0.03f, 0.014f, 10);
            lathe.Add(m.Sconce, arm + Vector3.up * 0.03f, new[] { new Vector2(0.035f, 0f), new Vector2(0.060f, 0.10f), new Vector2(0.066f, 0.13f) }, 16, inside: true, capBottom: true);
        }

        // ---- 吊燈 ----

        /// <summary>
        /// 每張桌子上方一盞吊燈（深色的金屬燈罩、裡面發光），吧台西段上方三盞小的。光源另外是聚光燈（見 <see cref="Build"/>）。
        /// </summary>
        static void BuildLamps(ApartmentParts parts, CafeLathe lathe, CafeMaterials m)
        {
            foreach (S.TableSet t in S.Tables)
                Pendant(parts, lathe, m, new Vector3(t.TableCenter.x, S.PendantBottom, t.TableCenter.z), 1f);
            // 吧台上方的小吊燈（比站著的視線高，不擋住吧台裡外互看）
            float x = (S.CounterWest.XMin + S.CounterWest.XMax) / 2f;
            foreach (float z in new[] { 4.40f, 5.60f, 6.80f })
                Pendant(parts, lathe, m, new Vector3(x - 0.20f, 1.95f, z), 0.7f);
        }

        /// <summary>一盞吊燈：bottom 是燈罩下緣的中心；scale 是燈罩的大小（1 = 直徑 0.34 公尺）。</summary>
        static void Pendant(ApartmentParts parts, CafeLathe lathe, CafeMaterials m, Vector3 bottom, float scale)
        {
            float shadeHeight = 0.19f * scale;
            parts.Disc(m.Iron, new Vector3(bottom.x, H - 0.008f, bottom.z), Vector3.up, 0.05f, 0.016f, 16);
            parts.Rod(m.Dark, new Vector3(bottom.x, H, bottom.z), bottom + Vector3.up * (shadeHeight + 0.04f), 0.004f, 6);
            parts.Rod(m.Brass, bottom + Vector3.up * (shadeHeight - 0.03f), bottom + Vector3.up * (shadeHeight + 0.045f), 0.02f * Mathf.Max(scale, 0.8f), 10);
            lathe.Add(m.LampShade, bottom, new[]
            {
                new Vector2(0.170f, 0f) * scale, new Vector2(0.165f, 0.02f) * scale, new Vector2(0.100f, 0.11f) * scale,
                new Vector2(0.045f, 0.17f) * scale, new Vector2(0.030f, 0.19f) * scale,
            }, 24, inside: true);
            // 燈罩裡面：發光的燈面和燈泡
            parts.Disc(m.LampGlow, bottom + Vector3.up * (0.05f * scale), Vector3.up, 0.132f * scale, 0.006f, 20);
            parts.Rod(m.LampGlow, bottom + Vector3.up * (0.03f * scale), bottom + Vector3.up * (0.10f * scale), 0.028f * scale, 12);
        }
    }
}
