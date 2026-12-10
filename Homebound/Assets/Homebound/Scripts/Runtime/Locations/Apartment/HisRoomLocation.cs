using UnityEngine;
using UnityEngine.Rendering;
using Homebound.Runtime.Interactables;
using S = Homebound.Runtime.Locations.HisRoomSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 他的住處（地點 his_room，Private）：日本常見的 1K 公寓，30 歲上班族一個人住，整齊、簡單。尺寸與配置見 <see cref="HisRoomSpec"/>。
    /// 內容：玄關（磁磚、鞋櫃、皮鞋、傘）、走廊兼廚房（水槽、2 口 IH、抽油煙機、吊櫃、小冰箱和上面的微波爐）、
    /// 關著的廁所門和浴室門、主房間（單人床、書桌和旋轉椅、兩人座沙發、矮桌、電視櫃和電視、書櫃、衣櫥、冷氣、
    /// 盆栽、通勤包、地毯、海報、時鐘）、落地窗和窗簾、陽台、窗外靜態的夜景（<see cref="ApartmentNightView"/>）。
    /// 座位：沙發兩個（面向電視）、書桌椅一個（轉向房間）；床上沒有座位。門邊的電燈開關可以開關主房間的燈（<see cref="RoomLightSwitch"/>）。
    /// 裝飾零件依材質合併（<see cref="ApartmentParts"/>）；牆、地板、家具本體有不可見的碰撞體，名字和 <see cref="HisRoomSpec.Footprint"/> 一致。
    /// 室內的東西放在 <see cref="InteriorGroupName"/> 群組，陽台和夜景放在 <see cref="ExteriorGroupName"/> 群組。
    /// </summary>
    public sealed class HisRoomLocation : LocationBuilder
    {
        public const string HeroineVisitSpawnId = "heroine_visit";
        public const string RoomLightName = "RoomLight";
        public const string CorridorLightName = "CorridorLight";
        public const string InteriorGroupName = "Interior";
        public const string ExteriorGroupName = "Exterior";

        const int Seed = 20261207;
        const float H = S.CeilingHeight;
        const float HW = S.HalfWidth;

        /// <summary>開燈時的環境光（室內沒有烘焙的間接光，靠它補白牆互相反射的光，偏暖）。</summary>
        internal static readonly RoomLightSwitch.AmbientColors AmbientOn = new RoomLightSwitch.AmbientColors(
            new Color(0.34f, 0.32f, 0.29f), new Color(0.29f, 0.27f, 0.24f), new Color(0.24f, 0.22f, 0.19f));
        /// <summary>關燈時：只剩走廊透過來的光和窗外的夜色（偏藍、很暗）。</summary>
        internal static readonly RoomLightSwitch.AmbientColors AmbientOff = new RoomLightSwitch.AmbientColors(
            new Color(0.075f, 0.08f, 0.10f), new Color(0.065f, 0.068f, 0.082f), new Color(0.04f, 0.04f, 0.045f));
        /// <summary>地平線附近的夜霧：城市的光害（比夜空亮一點、偏紫）。</summary>
        internal static readonly Color CityHaze = new Color(0.032f, 0.029f, 0.045f);
        /// <summary>夜霧的起點、終點（公尺）。</summary>
        internal const float NightFogStart = 80f;
        internal const float NightFogEnd = 1100f;

        public override void Build(LocationRoot root)
        {
            // 第八批 W4-F：現在是一天裡的哪一段（沒有時鐘時是晚上）；白天的樣子由 HisRoomDaylight 換，晚上照原本的做法建
            DayPhase phase = SceneTime.Current;
            bool night = HisRoomDaylight.LookFor(phase) == HisRoomDaylight.Look.Night;
            var owned = new GameObject("OwnedAssets").AddComponent<ApartmentOwnedAssets>();
            owned.transform.SetParent(root.transform, false);
            var random = new System.Random(Seed);
            Materials m = Materials.Create(owned, random);
            Transform interior = ApartmentParts.Group(root.transform, InteriorGroupName);
            Transform exterior = ApartmentParts.Group(root.transform, ExteriorGroupName);
            Transform solids = ApartmentParts.Group(interior, "Solids");
            var parts = new ApartmentParts(owned);
            parts.NoShadows(m.LampAlways);
            parts.NoShadows(m.UnderCabinet);
            parts.NoShadows(m.Glass);
            parts.NoShadows(m.Lace);

            BuildShell(parts, m, solids);
            BuildGenkan(parts, m, solids);
            BuildCorridorDoors(parts, m, solids);
            BuildKitchen(parts, m, solids);
            BuildRoomDoorway(parts, m);
            BuildCloset(parts, m, solids);
            BuildBookshelf(parts, m, solids, random);
            BuildSofa(parts, m, interior, solids);
            BuildLowTable(parts, m, solids);
            BuildTv(parts, m, solids);
            BuildBed(parts, m, solids);
            BuildDesk(parts, m, interior, solids);
            BuildDecor(parts, m, solids, random);
            BuildWindow(parts, m, solids);
            Renderer shade = BuildCeilingLights(parts, m, interior);
            RoomLightSwitch lightSwitch = BuildLightSwitch(parts, m, interior);
            parts.Flush(interior, "Merged");

            var outside = new ApartmentParts(owned);
            BuildBalcony(outside, m);
            outside.Flush(exterior, "Balcony");
            // 白天建的住處不建夜景（換回晚上時才建）；窗外白天的樣子在 HisRoomDaylight 建
            Transform nightView = night ? ApartmentNightView.Build(exterior, owned, Seed) : null;

            Transform lighting = ApartmentParts.Group(interior, "Lighting");
            // 主房間的吸頂燈（溫白色，約 3500 K）：只有這盞有陰影；走廊一盞補光
            Light roomLight = ApartmentLighting.Point(lighting, RoomLightName, S.RoomLightPosition - Vector3.up * 0.17f,
                new Color(1f, 0.93f, 0.84f), 1.7f, 6.5f, LightShadows.Soft);
            Light corridorLight = ApartmentLighting.Point(lighting, CorridorLightName, S.CorridorLightPosition, new Color(1f, 0.92f, 0.82f), 0.9f, 3.8f, LightShadows.None);
            ApartmentLighting.Ambient(AmbientOn.Sky, AmbientOn.Equator, AmbientOn.Ground);
            ApartmentLighting.Fog(true, CityHaze, NightFogStart, NightFogEnd);
            ApartmentLighting.PostProcess(lighting, owned, "HisRoomPost", 0.35f, 0f);
            float roomMidZ = (S.RoomNearZ + S.RoomFarZ) / 2f;
            ReflectionProbe roomProbe = ApartmentLighting.Probe(lighting, "RoomProbe", new Vector3(0f, H / 2f, roomMidZ),
                new Vector3(S.UnitWidth, H, S.RoomDepth), CarLighting.NightSky);
            ReflectionProbe corridorProbe = ApartmentLighting.Probe(lighting, "CorridorProbe",
                new Vector3((S.CorridorWallX + HW) / 2f, H / 2f, S.PartitionZ / 2f), new Vector3(HW - S.CorridorWallX, H, S.PartitionZ), CarLighting.NightSky);
            lightSwitch.Init(roomLight, shade, m.LampOn, m.LampOff, AmbientOn, AmbientOff, roomProbe);

            root.SetWalkable(S.CreateWalkable());
            root.CameraBackground = CarLighting.NightSky;
            root.AddSpawn(LocationRoot.DefaultSpawnId, S.StartSpot, S.StartYaw);
            root.AddSpawn(HeroineVisitSpawnId, S.HeroineVisitSpot, S.HeroineVisitYaw);
            // 第八批 W4-F：白天換成白天的樣子；之後時鐘變了（星期五睡覺後跳到星期六早上，住處不會重建）也在原地跟著換
            root.gameObject.AddComponent<HisRoomDaylight>().Init(root, owned, Seed, exterior, lighting, nightView, roomLight, corridorLight, lightSwitch,
                new[] { roomProbe, corridorProbe }, new[] { m.LampAlways, m.UnderCabinet }, phase);
            roomProbe.RenderProbe();
            corridorProbe.RenderProbe();
        }

        // ---- 外殼：地板、天花板、牆、踢腳板 ----

        static void BuildShell(ApartmentParts parts, Materials m, Transform solids)
        {
            float far = S.RoomFarZ;
            float corridorMidX = (S.CorridorWallX + HW) / 2f;
            float corridorWidth = HW - S.CorridorWallX;
            parts.Box(m.Tile, new Vector3(corridorMidX, -0.05f, S.GenkanDepth / 2f), new Vector3(corridorWidth, 0.1f, S.GenkanDepth));
            parts.Box(m.StepEdge, new Vector3(corridorMidX, -0.05f, S.GenkanDepth + S.StepEdgeDepth / 2f), new Vector3(corridorWidth, 0.1f, S.StepEdgeDepth));
            parts.Box(m.Flooring, new Vector3(corridorMidX, -0.05f, (S.FlooringStartZ + S.RoomNearZ) / 2f), new Vector3(corridorWidth, 0.1f, S.RoomNearZ - S.FlooringStartZ));
            parts.Box(m.Flooring, new Vector3(0f, -0.05f, (S.RoomNearZ + far) / 2f), new Vector3(S.UnitWidth, 0.1f, far - S.RoomNearZ));
            ApartmentParts.Solid(solids, "地板", new Vector3(0f, -0.05f, far / 2f), new Vector3(S.UnitWidth, 0.1f, far));
            parts.Box(m.Ceiling, new Vector3(0f, H + 0.05f, far / 2f), new Vector3(S.UnitWidth, 0.1f, far));

            const float ot = S.OuterWallThickness;
            const float it = S.InnerWallThickness;
            // 左右是戶與戶之間的牆（整面）；前面有玄關門、後面有落地窗；室內有走廊左側的牆和主房間前的隔間牆
            foreach (int s in Sides)
                WallAlongZ(parts, m.Wall, solids, s * (HW + ot / 2f), ot, -ot, far + ot, H);
            WallAlongX(parts, m.Wall, solids, -ot / 2f, ot, -HW, HW, H, (S.FrontDoorLeftX, S.FrontDoorRightX, S.DoorHeight));
            WallAlongZ(parts, m.Wall, solids, S.CorridorWallX - it / 2f, it, 0f, S.PartitionZ, H,
                (S.ToiletDoorFromZ, S.ToiletDoorToZ, S.DoorHeight), (S.BathDoorFromZ, S.BathDoorToZ, S.DoorHeight));
            WallAlongX(parts, m.Wall, solids, S.PartitionZ + it / 2f, it, -HW, HW, H, (S.RoomDoorLeftX, S.RoomDoorRightX, S.DoorHeight));
            WallAlongX(parts, m.Wall, solids, far + ot / 2f, ot, -HW, HW, H, (S.WindowLeftX, S.WindowRightX, S.WindowHeight));

            // 踢腳板（高 6 cm）：主房間四面、走廊左側
            const float bh = 0.06f;
            const float bt = 0.012f;
            BaseAlongZ(parts, m.Baseboard, -HW + bt / 2f, S.RoomNearZ, far, bh, bt);
            BaseAlongZ(parts, m.Baseboard, HW - bt / 2f, S.Closet.ZMax, far, bh, bt);
            BaseAlongX(parts, m.Baseboard, far - bt / 2f, -HW, S.WindowLeftX, bh, bt);
            BaseAlongX(parts, m.Baseboard, far - bt / 2f, S.WindowRightX, HW, bh, bt);
            BaseAlongX(parts, m.Baseboard, S.RoomNearZ + bt / 2f, -HW, S.RoomDoorLeftX, bh, bt);
            BaseAlongX(parts, m.Baseboard, S.RoomNearZ + bt / 2f, S.RoomDoorRightX, S.Closet.XMin, bh, bt);
            BaseAlongZ(parts, m.Baseboard, S.Closet.XMin - bt / 2f, S.RoomNearZ, S.Closet.ZMax, bh, bt);
            BaseAlongZ(parts, m.Baseboard, S.CorridorWallX + bt / 2f, S.FlooringStartZ, S.ToiletDoorFromZ, bh, bt);
            BaseAlongZ(parts, m.Baseboard, S.CorridorWallX + bt / 2f, S.ToiletDoorToZ, S.BathDoorFromZ, bh, bt);
            BaseAlongZ(parts, m.Baseboard, S.CorridorWallX + bt / 2f, S.BathDoorToZ, S.PartitionZ, bh, bt);
        }

        // ---- 玄關 ----

        static void BuildGenkan(ApartmentParts parts, Materials m, Transform solids)
        {
            // 玄關門（鋼製，往外開，關著）：門板、門框、把手、門鎖的旋鈕、門弓器
            float l = S.FrontDoorLeftX, r = S.FrontDoorRightX, top = S.DoorHeight;
            parts.Box(m.FrontDoor, new Vector3((l + r) / 2f, top / 2f, -0.04f), new Vector3(r - l, top, 0.04f));
            ApartmentParts.Solid(solids, "玄關門", new Vector3((l + r) / 2f, top / 2f, -0.04f), new Vector3(r - l, top, 0.04f));
            parts.Box(m.FrontDoorFrame, new Vector3(l - 0.02f, (top + 0.05f) / 2f, -0.007f), new Vector3(0.04f, top + 0.05f, 0.026f));
            parts.Box(m.FrontDoorFrame, new Vector3(r + 0.02f, (top + 0.05f) / 2f, -0.007f), new Vector3(0.04f, top + 0.05f, 0.026f));
            parts.Box(m.FrontDoorFrame, new Vector3((l + r) / 2f, top + 0.025f, -0.007f), new Vector3(r - l, 0.05f, 0.026f));
            float hx = r - 0.075f;
            parts.Box(m.Chrome, new Vector3(hx, 1.0f, -0.014f), new Vector3(0.045f, 0.20f, 0.012f));
            parts.Box(m.Chrome, new Vector3(hx, 1.0f, 0.002f), new Vector3(0.018f, 0.018f, 0.03f));
            parts.Box(m.Chrome, new Vector3(hx - 0.06f, 1.0f, 0.018f), new Vector3(0.13f, 0.018f, 0.018f));
            parts.Disc(m.Chrome, new Vector3(hx, 1.16f, -0.014f), Vector3.forward, 0.024f, 0.012f, 16);
            parts.Box(m.Chrome, new Vector3(hx, 1.16f, -0.002f), new Vector3(0.012f, 0.038f, 0.014f));
            parts.Box(m.Sash, new Vector3(l + 0.20f, top - 0.04f, -0.0f), new Vector3(0.26f, 0.05f, 0.05f));
            parts.Box(m.Sash, new Vector3(l + 0.36f, top + 0.012f, 0.012f), new Vector3(0.26f, 0.014f, 0.018f));

            // 鞋櫃：踢腳、櫃體、兩扇門（中間的縫、黑色把手）、木頭的檯面，上面放鑰匙盤和一小盆多肉植物
            HisRoomSpec.Footprint f = S.ShoeCabinet;
            parts.Box(m.Dark, new Vector3((f.XMin + 0.04f + f.XMax) / 2f, 0.03f, (f.ZMin + f.ZMax) / 2f), new Vector3(f.Width - 0.04f, 0.06f, f.Depth - 0.04f));
            parts.Box(m.Cabinet, new Vector3((f.XMin + f.XMax) / 2f, (0.06f + f.Height - 0.02f) / 2f, (f.ZMin + f.ZMax) / 2f), new Vector3(f.Width, f.Height - 0.08f, f.Depth));
            parts.Box(m.Walnut, new Vector3((f.XMin - 0.01f + f.XMax) / 2f, f.Height - 0.01f, (f.ZMin + f.ZMax) / 2f), new Vector3(f.Width + 0.01f, 0.02f, f.Depth + 0.02f));
            float mid = (f.ZMin + f.ZMax) / 2f;
            parts.Box(m.Dark, new Vector3(f.XMin - 0.001f, 0.5f, mid), new Vector3(0.002f, 0.86f, 0.003f));
            foreach (float z in new[] { mid - 0.035f, mid + 0.035f })
                parts.Box(m.MetalBlack, new Vector3(f.XMin - 0.008f, 0.78f, z), new Vector3(0.012f, 0.16f, 0.012f));
            ApartmentParts.Solid(solids, f.Name, f.Center, f.Size);
            parts.PaletteBox(m.Palette, new Vector3(1.36f, f.Height + 0.008f, 0.26f), new Vector3(0.14f, 0.016f, 0.10f), ApartmentMaterials.PaletteUv(5));
            parts.For(m.Ceramic).AddCylinder(new Vector3(1.38f, f.Height, 0.70f), new Vector3(1.38f, f.Height + 0.07f, 0.70f), 0.04f, 16);
            parts.For(m.Leaf).AddCylinder(new Vector3(1.38f, f.Height + 0.06f, 0.70f), new Vector3(1.38f, f.Height + 0.11f, 0.70f), 0.035f, 12);

            // 脫下來的皮鞋（鞋尖朝門）
            foreach (float x in new[] { 0.68f, 0.79f })
            {
                const float z = 0.22f;
                parts.PaletteBox(m.Palette, new Vector3(x, 0.01f, z), new Vector3(0.095f, 0.02f, 0.28f), ApartmentMaterials.PaletteUv(6));
                parts.PaletteBox(m.Palette, new Vector3(x, 0.042f, z - 0.085f), new Vector3(0.086f, 0.045f, 0.10f), ApartmentMaterials.PaletteUv(16));
                parts.PaletteBox(m.Palette, new Vector3(x, 0.057f, z + 0.045f), new Vector3(0.088f, 0.075f, 0.19f), ApartmentMaterials.PaletteUv(16));
                parts.PaletteBox(m.Palette, new Vector3(x, 0.0955f, z + 0.06f), new Vector3(0.062f, 0.002f, 0.11f), ApartmentMaterials.PaletteUv(6));
            }

            // 傘架和一把長傘（可走範圍扣掉一個圓，見 HisRoomSpec.UmbrellaStandCenter）
            Vector3 stand = S.UmbrellaStandCenter;
            parts.For(m.MetalBlack).AddCylinder(stand, stand + Vector3.up * 0.40f, 0.055f, 16);
            parts.For(m.Palette).AddCylinder(stand + Vector3.up * 0.05f, stand + Vector3.up * 0.22f, 0.012f, 8, true, 1f, ApartmentMaterials.PaletteUv(6));
            parts.For(m.Palette).AddCylinder(stand + Vector3.up * 0.22f, stand + Vector3.up * 0.78f, 0.03f, 10, true, 1f, ApartmentMaterials.PaletteUv(0));
            parts.For(m.Palette).AddCylinder(stand + Vector3.up * 0.78f, stand + Vector3.up * 0.90f, 0.008f, 8, true, 1f, ApartmentMaterials.PaletteUv(7));
            parts.PaletteBox(m.Palette, stand + new Vector3(0.025f, 0.91f, 0f), new Vector3(0.06f, 0.022f, 0.022f), ApartmentMaterials.PaletteUv(11));
            ApartmentParts.Solid(solids, "傘架", stand + Vector3.up * 0.46f, new Vector3(2f * S.UmbrellaStandRadius, 0.92f, 2f * S.UmbrellaStandRadius));

            // 分電盤（玄關門右上方的牆上）
            parts.Box(m.PlasticWhite, new Vector3(1.33f, 2.05f, 0.05f), new Vector3(0.32f, 0.28f, 0.10f));
            parts.Box(m.Dark, new Vector3(1.33f, 2.05f, 0.1005f), new Vector3(0.30f, 0.002f, 0.001f));
        }

        // ---- 走廊：廁所門、浴室門（關著） ----

        static void BuildCorridorDoors(ApartmentParts parts, Materials m, Transform solids)
        {
            InteriorDoor(parts, m, solids, "廁所門", S.ToiletDoorFromZ, S.ToiletDoorToZ, handleAtTo: true, glassSlit: false);
            InteriorDoor(parts, m, solids, "浴室門", S.BathDoorFromZ, S.BathDoorToZ, handleAtTo: false, glassSlit: true);
        }

        /// <summary>走廊左側牆上的一扇門（面向 +X）：門板退在牆面後 1.5 cm，四周有門框，把手在 handleAtTo 那一側。</summary>
        static void InteriorDoor(ApartmentParts parts, Materials m, Transform solids, string name, float from, float to, bool handleAtTo, bool glassSlit)
        {
            float wall = S.CorridorWallX;
            const float it = S.InnerWallThickness;
            float top = S.DoorHeight;
            float mid = (from + to) / 2f;
            float leafX = wall - 0.015f - 0.0175f;
            parts.Box(m.DoorWood, new Vector3(leafX, top / 2f, mid), new Vector3(0.035f, top - 0.01f, to - from - 0.01f));
            // 門洞的內襯、門框
            parts.Box(m.DoorWood, new Vector3(wall - it / 2f, top / 2f, from + 0.006f), new Vector3(it, top, 0.012f));
            parts.Box(m.DoorWood, new Vector3(wall - it / 2f, top / 2f, to - 0.006f), new Vector3(it, top, 0.012f));
            parts.Box(m.DoorWood, new Vector3(wall - it / 2f, top - 0.006f, mid), new Vector3(it, 0.012f, to - from));
            parts.Box(m.DoorWood, new Vector3(wall + 0.006f, (top + 0.045f) / 2f, from - 0.0225f), new Vector3(0.012f, top + 0.045f, 0.045f));
            parts.Box(m.DoorWood, new Vector3(wall + 0.006f, (top + 0.045f) / 2f, to + 0.0225f), new Vector3(0.012f, top + 0.045f, 0.045f));
            parts.Box(m.DoorWood, new Vector3(wall + 0.006f, top + 0.0225f, mid), new Vector3(0.012f, 0.045f, to - from + 0.09f));
            // 把手：圓座、短軸、往鉸鏈那一側伸出的握把
            float face = leafX + 0.0175f;
            float hz = handleAtTo ? to - 0.07f : from + 0.07f;
            float toward = handleAtTo ? -1f : 1f;
            parts.Disc(m.Chrome, new Vector3(face + 0.004f, 0.95f, hz), Vector3.right, 0.026f, 0.008f, 16);
            parts.Box(m.Chrome, new Vector3(face + 0.03f, 0.95f, hz), new Vector3(0.05f, 0.016f, 0.016f));
            parts.Box(m.Chrome, new Vector3(face + 0.055f, 0.95f, hz + toward * 0.05f), new Vector3(0.018f, 0.018f, 0.12f));
            if (glassSlit)
                parts.Box(m.FrostedGlass, new Vector3(face + 0.001f, 1.15f, mid), new Vector3(0.004f, 1.2f, 0.14f));
            else
                parts.Disc(m.LockIndicator, new Vector3(face + 0.004f, 1.04f, hz), Vector3.right, 0.012f, 0.006f, 12);
            ApartmentParts.Solid(solids, name, new Vector3(wall - it / 2f, top / 2f, mid), new Vector3(it, top, to - from));
        }

        // ---- 廚房 ----

        static void BuildKitchen(ApartmentParts parts, Materials m, Transform solids)
        {
            HisRoomSpec.Footprint f = S.KitchenCounter;
            float front = f.XMin;
            const float top = 0.85f;
            const float slab = 0.03f;
            float body = front + 0.02f;
            float z0 = f.ZMin, z1 = f.ZMax;
            float zMid = (z0 + z1) / 2f;
            parts.Box(m.Dark, new Vector3((body + 0.05f + HW) / 2f, 0.045f, zMid), new Vector3(HW - body - 0.05f, 0.09f, f.Depth));
            parts.Box(m.Cabinet, new Vector3((body + HW) / 2f, (0.09f + top - slab) / 2f, zMid), new Vector3(HW - body, top - slab - 0.09f, f.Depth));
            // 櫃門：縫和不鏽鋼把手（水槽下兩扇、中間抽屜、IH 下一扇）
            float[] seams = { 1.325f, 1.60f, 2.10f };
            foreach (float z in seams)
                parts.Box(m.Dark, new Vector3(body - 0.001f, (0.09f + top - slab) / 2f, z), new Vector3(0.002f, top - slab - 0.09f, 0.003f));
            parts.Box(m.Dark, new Vector3(body - 0.001f, 0.62f, 1.85f), new Vector3(0.002f, 0.003f, 0.50f));
            (float a, float b)[] doors = { (z0, 1.325f), (1.325f, 1.60f), (1.60f, 2.10f), (2.10f, z1) };
            foreach ((float a, float b) in doors)
                parts.Rod(m.Chrome, new Vector3(body - 0.012f, 0.765f, a + 0.05f), new Vector3(body - 0.012f, 0.765f, b - 0.05f), 0.006f, 8);

            // 不鏽鋼檯面（中間留水槽的開口）
            const float sx0 = 1.00f, sx1 = 1.42f, sz0 = 1.15f, sz1 = 1.70f;
            float ty = top - slab / 2f;
            parts.Box(m.Stainless, new Vector3((front + sx0) / 2f, ty, zMid), new Vector3(sx0 - front, slab, f.Depth));
            parts.Box(m.Stainless, new Vector3((sx1 + HW) / 2f, ty, zMid), new Vector3(HW - sx1, slab, f.Depth));
            parts.Box(m.Stainless, new Vector3((sx0 + sx1) / 2f, ty, (z0 + sz0) / 2f), new Vector3(sx1 - sx0, slab, sz0 - z0));
            parts.Box(m.Stainless, new Vector3((sx0 + sx1) / 2f, ty, (sz1 + z1) / 2f), new Vector3(sx1 - sx0, slab, z1 - sz1));
            parts.Box(m.Stainless, new Vector3(front - 0.005f, top - 0.02f, zMid), new Vector3(0.01f, 0.04f, f.Depth));
            // 水槽：底、四面、排水口
            const float bottom = 0.66f;
            parts.Box(m.SinkSteel, new Vector3((sx0 + sx1) / 2f, bottom - 0.005f, (sz0 + sz1) / 2f), new Vector3(sx1 - sx0, 0.01f, sz1 - sz0));
            float wallH = top - slab - bottom;
            parts.Box(m.SinkSteel, new Vector3(sx0 + 0.002f, bottom + wallH / 2f, (sz0 + sz1) / 2f), new Vector3(0.004f, wallH, sz1 - sz0));
            parts.Box(m.SinkSteel, new Vector3(sx1 - 0.002f, bottom + wallH / 2f, (sz0 + sz1) / 2f), new Vector3(0.004f, wallH, sz1 - sz0));
            parts.Box(m.SinkSteel, new Vector3((sx0 + sx1) / 2f, bottom + wallH / 2f, sz0 + 0.002f), new Vector3(sx1 - sx0, wallH, 0.004f));
            parts.Box(m.SinkSteel, new Vector3((sx0 + sx1) / 2f, bottom + wallH / 2f, sz1 - 0.002f), new Vector3(sx1 - sx0, wallH, 0.004f));
            var drain = new Vector3((sx0 + sx1) / 2f, bottom + 0.001f, (sz0 + sz1) / 2f);
            parts.Disc(m.Chrome, drain, Vector3.up, 0.05f, 0.003f, 20);
            parts.Disc(m.Dark, drain + Vector3.up * 0.002f, Vector3.up, 0.03f, 0.002f, 16);
            // 單把混合水龍頭
            var tap = new Vector3(1.47f, top, 1.43f);
            parts.Rod(m.Chrome, tap, tap + Vector3.up * 0.22f, 0.022f, 16);
            parts.Rod(m.Chrome, tap + new Vector3(0f, 0.20f, 0f), tap + new Vector3(-0.20f, 0.20f, 0f), 0.012f, 12);
            parts.Rod(m.Chrome, tap + new Vector3(-0.20f, 0.205f, 0f), tap + new Vector3(-0.20f, 0.165f, 0f), 0.011f, 12);
            parts.Box(m.Chrome, tap + new Vector3(-0.035f, 0.232f, 0f), new Vector3(0.09f, 0.014f, 0.022f), Quaternion.Euler(0f, 0f, -12f));
            // 洗碗精、海綿、靠在牆上的砧板
            parts.For(m.Palette).AddCylinder(new Vector3(1.48f, top, 1.78f), new Vector3(1.48f, top + 0.17f, 1.78f), 0.028f, 12, true, 1f, ApartmentMaterials.PaletteUv(18));
            parts.PaletteBox(m.Palette, new Vector3(1.46f, top + 0.016f, 1.10f), new Vector3(0.09f, 0.03f, 0.06f), ApartmentMaterials.PaletteUv(17));
            parts.Box(m.Oak, new Vector3(1.49f, top + 0.15f, 1.88f), new Vector3(0.014f, 0.30f, 0.22f), Quaternion.Euler(0f, 0f, -8f));

            // 2 口 IH 爐（黑色玻璃面，加熱圈的記號在貼圖上）和上面的水壺
            const float ihX0 = 0.96f, ihX1 = 1.49f, ihZ0 = 2.07f, ihZ1 = 2.62f;
            parts.Box(m.Black, new Vector3((ihX0 + ihX1) / 2f, top + 0.0005f, (ihZ0 + ihZ1) / 2f), new Vector3(ihX1 - ihX0, 0.001f, ihZ1 - ihZ0));
            parts.Quad(m.Induction, new Vector3((ihX0 + ihX1) / 2f, top + 0.0012f, (ihZ0 + ihZ1) / 2f), Vector3.up,
                new Vector2(ihX1 - ihX0, ihZ1 - ihZ0), new Rect(0f, 0f, 1f, 1f), Vector3.forward);
            var kettle = new Vector3((ihX0 + ihX1) / 2f, top + 0.002f, ihZ0 + 0.70f * (ihZ1 - ihZ0));
            parts.Rod(m.Stainless, kettle, kettle + Vector3.up * 0.15f, 0.075f, 20);
            parts.Disc(m.Black, kettle + Vector3.up * 0.155f, Vector3.up, 0.05f, 0.01f, 16);
            parts.Box(m.Black, kettle + new Vector3(0f, 0.215f, 0f), new Vector3(0.02f, 0.018f, 0.11f));
            parts.Box(m.Black, kettle + new Vector3(0f, 0.185f, -0.05f), new Vector3(0.016f, 0.05f, 0.016f));
            parts.Box(m.Black, kettle + new Vector3(0f, 0.185f, 0.05f), new Vector3(0.016f, 0.05f, 0.016f));
            parts.Rod(m.Stainless, kettle + new Vector3(-0.065f, 0.07f, 0f), kettle + new Vector3(-0.125f, 0.12f, 0f), 0.012f, 10);

            // 抽油煙機（白色，下面是深色濾網）、上面的排氣管罩
            parts.Box(m.Cabinet, new Vector3((1.025f + HW) / 2f, 1.925f, (ihZ0 + ihZ1) / 2f), new Vector3(HW - 1.025f, 0.25f, ihZ1 - ihZ0));
            parts.Box(m.Dark, new Vector3((1.06f + 1.50f) / 2f, 1.799f, (ihZ0 + ihZ1) / 2f), new Vector3(0.44f, 0.002f, ihZ1 - ihZ0 - 0.06f));
            parts.Box(m.Cabinet, new Vector3((1.25f + HW) / 2f, (2.05f + H) / 2f, 2.35f), new Vector3(HW - 1.25f, H - 2.05f, 0.34f));
            parts.Box(m.Dark, new Vector3(1.024f, 1.84f, 2.52f), new Vector3(0.002f, 0.03f, 0.12f));

            // 吊櫃（兩扇門）和下面的手元燈
            const float upperX = 1.175f, upperBottom = 1.55f;
            parts.Box(m.Cabinet, new Vector3((upperX + HW) / 2f, (upperBottom + H) / 2f, (z0 + 2.05f) / 2f), new Vector3(HW - upperX, H - upperBottom, 2.05f - z0));
            parts.Box(m.Dark, new Vector3(upperX - 0.001f, (upperBottom + H) / 2f, 1.55f), new Vector3(0.002f, H - upperBottom, 0.003f));
            parts.Rod(m.Chrome, new Vector3(upperX - 0.012f, upperBottom + 0.03f, 1.42f), new Vector3(upperX - 0.012f, upperBottom + 0.03f, 1.51f), 0.006f, 8);
            parts.Rod(m.Chrome, new Vector3(upperX - 0.012f, upperBottom + 0.03f, 1.59f), new Vector3(upperX - 0.012f, upperBottom + 0.03f, 1.68f), 0.006f, 8);
            parts.Box(m.UnderCabinet, new Vector3(upperX + 0.04f, upperBottom - 0.004f, (z0 + 2.05f) / 2f), new Vector3(0.05f, 0.006f, 0.90f));
            // 廚房壁板（亮面白）和插座
            parts.Box(m.KitchenPanel, new Vector3(HW - 0.005f, (top + 1.80f) / 2f, zMid), new Vector3(0.01f, 1.80f - top, f.Depth));
            Outlet(parts, m, new Vector3(HW - 0.012f, 1.10f, 1.97f), Vector3.left);
            ApartmentParts.Solid(solids, f.Name, f.Center, f.Size);

            // 冰箱（上冷凍、下冷藏，門往走廊開）和上面的微波爐
            HisRoomSpec.Footprint fr = S.Fridge;
            const float fridgeTop = 1.20f;
            float fz = (fr.ZMin + fr.ZMax) / 2f;
            parts.Box(m.FridgeWhite, new Vector3((fr.XMin + HW - 0.02f) / 2f, fridgeTop / 2f, fz), new Vector3(HW - 0.02f - fr.XMin, fridgeTop, fr.Depth));
            parts.Box(m.Dark, new Vector3(fr.XMin - 0.001f, 0.80f, fz), new Vector3(0.002f, 0.004f, fr.Depth));
            parts.Box(m.Dark, new Vector3(fr.XMin - 0.001f, 0.035f, fz), new Vector3(0.002f, 0.05f, fr.Depth - 0.04f));
            parts.Box(m.Appliance, new Vector3(fr.XMin - 0.004f, 0.52f, fr.ZMax - 0.025f), new Vector3(0.008f, 0.40f, 0.02f));
            parts.Box(m.Appliance, new Vector3(fr.XMin - 0.004f, 1.00f, fr.ZMax - 0.025f), new Vector3(0.008f, 0.26f, 0.02f));
            const float mx0 = 1.07f, mx1 = 1.43f, mz0 = 2.73f, mz1 = 3.19f, mTop = fridgeTop + 0.26f;
            parts.Box(m.Appliance, new Vector3((mx0 + mx1) / 2f, (fridgeTop + mTop) / 2f, (mz0 + mz1) / 2f), new Vector3(mx1 - mx0, mTop - fridgeTop, mz1 - mz0));
            parts.Box(m.ApplianceGlass, new Vector3(mx0 - 0.0015f, fridgeTop + 0.13f, 2.905f), new Vector3(0.003f, 0.19f, 0.29f));
            parts.Box(m.Black, new Vector3(mx0 - 0.0015f, fridgeTop + 0.13f, 3.12f), new Vector3(0.003f, 0.21f, 0.10f));
            parts.Disc(m.Chrome, new Vector3(mx0 - 0.004f, fridgeTop + 0.18f, 3.12f), Vector3.left, 0.018f, 0.006f, 16);
            ApartmentParts.Solid(solids, fr.Name, fr.Center, fr.Size);
        }

        // ---- 主房間的門洞：門框和開著的拉門 ----

        static void BuildRoomDoorway(ApartmentParts parts, Materials m)
        {
            float l = S.RoomDoorLeftX, r = S.RoomDoorRightX, top = S.DoorHeight;
            float z0 = S.PartitionZ, z1 = S.RoomNearZ;
            float zMid = (z0 + z1) / 2f;
            const float lining = 0.012f;
            parts.Box(m.DoorWood, new Vector3(l + lining / 2f, top / 2f, zMid), new Vector3(lining, top, z1 - z0));
            parts.Box(m.DoorWood, new Vector3(r - lining / 2f, top / 2f, zMid), new Vector3(lining, top, z1 - z0));
            parts.Box(m.DoorWood, new Vector3((l + r) / 2f, top - lining / 2f, zMid), new Vector3(r - l, lining, z1 - z0));
            // 門框（房間那一側三邊；走廊那一側只有右邊和上面，左邊就是走廊的牆）
            const float c = 0.045f;
            parts.Box(m.DoorWood, new Vector3(l - c / 2f, (top + c) / 2f, z1 + 0.006f), new Vector3(c, top + c, 0.012f));
            parts.Box(m.DoorWood, new Vector3(r + c / 2f, (top + c) / 2f, z1 + 0.006f), new Vector3(c, top + c, 0.012f));
            parts.Box(m.DoorWood, new Vector3((l + r) / 2f, top + c / 2f, z1 + 0.006f), new Vector3(r - l + 2f * c, c, 0.012f));
            parts.Box(m.DoorWood, new Vector3(r + c / 2f, (top + c) / 2f, z0 - 0.006f), new Vector3(c, top + c, 0.012f));
            parts.Box(m.DoorWood, new Vector3((l + r + c) / 2f, top + c / 2f, z0 - 0.006f), new Vector3(r - l + c, c, 0.012f));
            // 拉門：開著，收在門洞左邊的牆前（房間那一側），上面是吊軌
            const float leafWidth = 0.76f;
            float leafRight = l - 0.025f;
            parts.Box(m.DoorWood, new Vector3(leafRight - leafWidth / 2f, top / 2f, z1 + 0.033f), new Vector3(leafWidth, top - 0.015f, 0.035f));
            parts.Box(m.Dark, new Vector3(leafRight - 0.05f, 0.98f, z1 + 0.0508f), new Vector3(0.022f, 0.26f, 0.002f));
            parts.Box(m.Sash, new Vector3((leafRight - leafWidth - 0.04f + r + 0.05f) / 2f, top + 0.065f, z1 + 0.03f),
                new Vector3(r + 0.05f - (leafRight - leafWidth - 0.04f), 0.04f, 0.045f));
        }

        // ---- 衣櫥（嵌在牆裡，摺疊門） ----

        static void BuildCloset(ApartmentParts parts, Materials m, Transform solids)
        {
            HisRoomSpec.Footprint f = S.Closet;
            const float side = 0.04f;
            parts.Box(m.Wall, new Vector3(f.XMin + side / 2f, H / 2f, (f.ZMin + f.ZMax) / 2f), new Vector3(side, H, f.Depth));
            float doorX0 = f.XMin + side;
            parts.Box(m.Wall, new Vector3((doorX0 + HW) / 2f, (S.DoorHeight + H) / 2f, f.ZMax - 0.02f), new Vector3(HW - doorX0, H - S.DoorHeight, 0.04f));
            float panel = (HW - doorX0) / 4f;
            parts.Box(m.DoorWood, new Vector3((doorX0 + HW) / 2f, S.DoorHeight / 2f, f.ZMax - 0.02f), new Vector3(HW - doorX0, S.DoorHeight - 0.01f, 0.03f));
            for (int k = 1; k < 4; k++)
                parts.Box(m.Dark, new Vector3(doorX0 + k * panel, S.DoorHeight / 2f, f.ZMax - 0.004f), new Vector3(0.003f, S.DoorHeight - 0.02f, 0.002f));
            foreach (float x in new[] { doorX0 + panel * 1.75f, doorX0 + panel * 2.25f })
                parts.Disc(m.Chrome, new Vector3(x, 1.0f, f.ZMax + 0.006f), Vector3.forward, 0.012f, 0.014f, 12);
            ApartmentParts.Solid(solids, f.Name, f.Center, f.Size);
        }

        // ---- 書櫃和書 ----

        static void BuildBookshelf(ApartmentParts parts, Materials m, Transform solids, System.Random random)
        {
            HisRoomSpec.Footprint f = S.Bookshelf;
            const float b = 0.018f;
            float x0 = f.XMin, x1 = f.XMax;
            float xMid = (x0 + x1) / 2f;
            parts.Box(m.Walnut, new Vector3(xMid, f.Height / 2f, f.ZMin + b / 2f), new Vector3(f.Width, f.Height, b));
            parts.Box(m.Walnut, new Vector3(xMid, f.Height / 2f, f.ZMax - b / 2f), new Vector3(f.Width, f.Height, b));
            parts.Box(m.Walnut, new Vector3(xMid, f.Height - b / 2f, (f.ZMin + f.ZMax) / 2f), new Vector3(f.Width, b, f.Depth - 2f * b));
            parts.Box(m.Walnut, new Vector3(x0 + 0.005f, f.Height / 2f, (f.ZMin + f.ZMax) / 2f), new Vector3(0.01f, f.Height, f.Depth - 2f * b));
            parts.Box(m.Walnut, new Vector3(xMid, 0.03f, (f.ZMin + f.ZMax) / 2f), new Vector3(f.Width, 0.06f, f.Depth - 2f * b));
            float[] shelves = { 0.40f, 0.74f, 1.08f, 1.42f };
            foreach (float y in shelves)
                parts.Box(m.Walnut, new Vector3(xMid + 0.005f, y, (f.ZMin + f.ZMax) / 2f), new Vector3(f.Width - 0.01f, b, f.Depth - 2f * b));

            float zFrom = f.ZMin + b + 0.005f, zTo = f.ZMax - b - 0.005f;
            // 最下層：兩個收納盒
            parts.PaletteBox(m.Palette, new Vector3(x1 - 0.14f, 0.06f + 0.125f, zFrom + 0.16f), new Vector3(0.26f, 0.25f, 0.31f), ApartmentMaterials.PaletteUv(15));
            parts.PaletteBox(m.Palette, new Vector3(x1 - 0.14f, 0.06f + 0.125f, zTo - 0.16f), new Vector3(0.26f, 0.25f, 0.31f), ApartmentMaterials.PaletteUv(7));
            Books(parts, m, random, 0.40f + b / 2f, zFrom, zTo - 0.12f, x1, 0.30f);
            for (int i = 0; i < 3; i++)
                parts.PaletteBox(m.Palette, new Vector3(x1 - 0.12f, 0.40f + b / 2f + 0.012f + i * 0.024f, zTo - 0.07f), new Vector3(0.21f, 0.022f, 0.15f), ApartmentMaterials.PaletteUv(i == 1 ? 9 : 2));
            Books(parts, m, random, 0.74f + b / 2f, zFrom, zTo, x1, 0.30f);
            Books(parts, m, random, 1.08f + b / 2f, zFrom, zFrom + 0.36f, x1, 0.30f);
            parts.For(m.Ceramic).AddCylinder(new Vector3(x1 - 0.12f, 1.08f + b / 2f, zTo - 0.12f), new Vector3(x1 - 0.12f, 1.08f + b / 2f + 0.09f, zTo - 0.12f), 0.05f, 16);
            parts.For(m.Leaf).AddCylinder(new Vector3(x1 - 0.12f, 1.08f + b / 2f + 0.08f, zTo - 0.12f), new Vector3(x1 - 0.12f, 1.08f + b / 2f + 0.16f, zTo - 0.12f), 0.06f, 12);
            Books(parts, m, random, 1.42f + b / 2f, zFrom + 0.10f, zTo, x1, 0.32f);
            ApartmentParts.Solid(solids, f.Name, f.Center, f.Size);
        }

        static readonly int[] BookColors = { 0, 1, 2, 3, 4, 5, 9, 11, 12, 13, 14, 15, 18, 19, 2, 10 };

        /// <summary>一排立著的書（書背朝房間 +X），高度、厚度、深度、顏色隨機；最後一本斜靠。</summary>
        static void Books(ApartmentParts parts, Materials m, System.Random random, float shelfTop, float zFrom, float zTo, float front, float maxHeight)
        {
            float z = zFrom;
            while (true)
            {
                float t = 0.016f + (float)random.NextDouble() * 0.028f;
                float h = 0.17f + (float)random.NextDouble() * (maxHeight - 0.17f) * 0.85f;
                float d = 0.13f + (float)random.NextDouble() * 0.08f;
                if (z + t > zTo) break;
                int color = BookColors[random.Next(BookColors.Length)];
                parts.PaletteBox(m.Palette, new Vector3(front - 0.012f - d / 2f, shelfTop + h / 2f, z + t / 2f), new Vector3(d, h, t), ApartmentMaterials.PaletteUv(color));
                z += t + 0.0015f;
            }
        }

        // ---- 沙發（兩個座位，面向電視） ----

        static void BuildSofa(ApartmentParts parts, Materials m, Transform parent, Transform solids)
        {
            HisRoomSpec.Footprint f = S.Sofa;
            // 所有高度都從座面高度（S.SofaSeatHeight，和電車長椅一樣 0.46）往上、往下算：改座面高度時整張沙發跟著動
            const float baseTop = S.SofaSeatHeight - S.SofaSeatThickness;
            const float legH = S.SofaLegHeight;
            const float backTop = S.SofaBackFrameTop;
            float zMid = (f.ZMin + f.ZMax) / 2f;
            foreach (float x in new[] { f.XMin + 0.06f, f.XMax - 0.06f })
                foreach (float z in new[] { f.ZMin + 0.06f, f.ZMax - 0.06f })
                    parts.Rod(m.Walnut, new Vector3(x, 0f, z), new Vector3(x, legH, z), 0.02f, 10);
            parts.Box(m.SofaFabric, new Vector3((f.XMin + f.XMax) / 2f, (legH + baseTop) / 2f, zMid), new Vector3(f.Width, baseTop - legH, f.Depth));
            const float backFrame = 0.10f;
            parts.Box(m.SofaFabric, new Vector3(f.XMin + backFrame / 2f, (baseTop + backTop) / 2f, zMid), new Vector3(backFrame, backTop - baseTop, f.Depth));
            parts.Rod(m.SofaFabric, new Vector3(f.XMin + backFrame / 2f, backTop, f.ZMin), new Vector3(f.XMin + backFrame / 2f, backTop, f.ZMax), backFrame / 2f, 12);
            const float armTop = S.SofaArmTop;
            float armWidth = S.SofaArmWidth;
            foreach (float z in new[] { f.ZMin + armWidth / 2f, f.ZMax - armWidth / 2f })
            {
                parts.Box(m.SofaFabric, new Vector3((f.XMin + f.XMax) / 2f, (baseTop + armTop) / 2f, z), new Vector3(f.Width, armTop - baseTop, armWidth));
                parts.Rod(m.SofaFabric, new Vector3(f.XMin + 0.05f, armTop, z), new Vector3(f.XMax - armWidth / 2f, armTop, z), armWidth / 2f, 12);
                parts.Disc(m.SofaFabric, new Vector3(f.XMax - armWidth / 2f, armTop, z), Vector3.right, armWidth / 2f, 0.002f, 12);
            }
            // 背墊：稍微往後仰
            foreach (float z in S.SofaSeatZ)
                parts.Box(m.SofaFabric, new Vector3(f.XMin + backFrame + 0.07f, S.SofaSeatHeight + 0.185f, z), new Vector3(0.14f, 0.38f, S.SofaSeatWidth - 0.01f), Quaternion.Euler(0f, 0f, 9f));
            // 抱枕（芥末黃）
            parts.PaletteBox(m.Palette, new Vector3(-1.27f, S.SofaSeatHeight + 0.17f, f.ZMin + armWidth + 0.20f), new Vector3(0.12f, 0.36f, 0.36f),
                ApartmentMaterials.PaletteUv(4), Quaternion.Euler(0f, 12f, 14f));

            // 座墊（SeatSpot）：物件的 forward 是面向的方向（+X，電視），縮放的 y 是座墊厚度
            foreach (float z in S.SofaSeatZ)
            {
                GameObject cushion = ApartmentParts.Object3D(parent, "座位", CarMeshes.Cube,
                    new Vector3(S.SofaSeatCenterX, S.SofaSeatHeight - S.SofaSeatThickness / 2f, z),
                    new Vector3(S.SofaSeatWidth, S.SofaSeatThickness, S.SofaSeatDepth), Quaternion.LookRotation(Vector3.right), m.SofaFabric);
                cushion.AddComponent<BoxCollider>();
                cushion.AddComponent<SeatSpot>().Configure(S.SofaStandOffset, S.SofaHipsBackOffset);
            }
            // 碰撞體只包住底座、靠背、扶手，不包住座墊（不然準心對不到座位）
            ApartmentParts.Solid(solids, f.Name, new Vector3((f.XMin + f.XMax) / 2f, baseTop / 2f, zMid), new Vector3(f.Width, baseTop, f.Depth));
            ApartmentParts.Solid(solids, "沙發靠背", new Vector3(f.XMin + backFrame / 2f, (baseTop + f.Height) / 2f, zMid), new Vector3(backFrame, f.Height - baseTop, f.Depth));
            foreach (float z in new[] { f.ZMin + armWidth / 2f, f.ZMax - armWidth / 2f })
                ApartmentParts.Solid(solids, "沙發扶手", new Vector3((f.XMin + f.XMax) / 2f, (baseTop + armTop + 0.05f) / 2f, z), new Vector3(f.Width, armTop + 0.05f - baseTop, armWidth));
        }

        // ---- 矮桌 ----

        static void BuildLowTable(ApartmentParts parts, Materials m, Transform solids)
        {
            HisRoomSpec.Footprint f = S.LowTable;
            const float top = 0.025f;
            float xMid = (f.XMin + f.XMax) / 2f, zMid = (f.ZMin + f.ZMax) / 2f;
            parts.Box(m.Walnut, new Vector3(xMid, f.Height - top / 2f, zMid), new Vector3(f.Width, top, f.Depth));
            foreach (float x in new[] { f.XMin + 0.035f, f.XMax - 0.035f })
                foreach (float z in new[] { f.ZMin + 0.035f, f.ZMax - 0.035f })
                    parts.Box(m.Walnut, new Vector3(x, (f.Height - top) / 2f, z), new Vector3(0.035f, f.Height - top, 0.035f));
            parts.Box(m.Walnut, new Vector3(xMid, 0.09f, zMid), new Vector3(f.Width - 0.07f, 0.015f, f.Depth - 0.07f));
            // 馬克杯、遙控器、一本書；下層放雜誌
            var mug = new Vector3(0.10f, f.Height, 4.95f);
            parts.For(m.Ceramic).AddCylinder(mug, mug + Vector3.up * 0.095f, 0.041f, 16);
            parts.Box(m.Ceramic, mug + new Vector3(0.05f, 0.05f, 0f), new Vector3(0.018f, 0.05f, 0.012f));
            parts.Disc(m.Dark, mug + Vector3.up * 0.094f, Vector3.up, 0.036f, 0.002f, 16);
            parts.PaletteBox(m.Palette, new Vector3(-0.08f, f.Height + 0.01f, 5.25f), new Vector3(0.05f, 0.02f, 0.17f), ApartmentMaterials.PaletteUv(6), Quaternion.Euler(0f, 12f, 0f));
            parts.PaletteBox(m.Palette, new Vector3(0.07f, f.Height + 0.0125f, 5.34f), new Vector3(0.15f, 0.025f, 0.21f), ApartmentMaterials.PaletteUv(1), Quaternion.Euler(0f, -6f, 0f));
            parts.PaletteBox(m.Palette, new Vector3(xMid, 0.105f, 5.05f), new Vector3(0.21f, 0.012f, 0.28f), ApartmentMaterials.PaletteUv(9));
            parts.PaletteBox(m.Palette, new Vector3(xMid, 0.117f, 5.07f), new Vector3(0.21f, 0.012f, 0.28f), ApartmentMaterials.PaletteUv(2), Quaternion.Euler(0f, 7f, 0f));
            ApartmentParts.Solid(solids, f.Name, f.Center, f.Size);
        }

        // ---- 電視櫃和電視 ----

        static void BuildTv(ApartmentParts parts, Materials m, Transform solids)
        {
            HisRoomSpec.Footprint f = S.TvBoard;
            const float cabinetTop = 0.40f;
            const float leg = 0.06f;
            float zMid = (f.ZMin + f.ZMax) / 2f;
            foreach (float x in new[] { f.XMin + 0.04f, f.XMax - 0.04f })
                foreach (float z in new[] { f.ZMin + 0.05f, f.ZMax - 0.05f })
                    parts.Box(m.MetalBlack, new Vector3(x, leg / 2f, z), new Vector3(0.03f, leg, 0.03f));
            // 櫃體：左右兩個抽屜，中間是開放的格子（放一台播放機）
            const float niche0 = 4.95f, niche1 = 5.35f;
            float xMid = (f.XMin + f.XMax) / 2f;
            parts.Box(m.Walnut, new Vector3(xMid, (leg + cabinetTop) / 2f, (f.ZMin + niche0) / 2f), new Vector3(f.Width, cabinetTop - leg, niche0 - f.ZMin));
            parts.Box(m.Walnut, new Vector3(xMid, (leg + cabinetTop) / 2f, (niche1 + f.ZMax) / 2f), new Vector3(f.Width, cabinetTop - leg, f.ZMax - niche1));
            parts.Box(m.Walnut, new Vector3(xMid, leg + 0.015f, zMid), new Vector3(f.Width, 0.03f, niche1 - niche0));
            parts.Box(m.Walnut, new Vector3(xMid, cabinetTop - 0.015f, zMid), new Vector3(f.Width, 0.03f, niche1 - niche0));
            parts.Box(m.Dark, new Vector3(f.XMax - 0.01f, (leg + cabinetTop) / 2f, zMid), new Vector3(0.02f, cabinetTop - leg, niche1 - niche0));
            parts.Box(m.Black, new Vector3(xMid + 0.02f, leg + 0.03f + 0.03f, zMid), new Vector3(0.24f, 0.06f, 0.30f));
            foreach ((float a, float b) in new[] { (f.ZMin, niche0), (niche1, f.ZMax) })
                parts.Box(m.Dark, new Vector3(f.XMin - 0.001f, cabinetTop - 0.05f, (a + b) / 2f), new Vector3(0.002f, 0.012f, b - a - 0.12f));
            // 40 吋電視（畫面 0.885 × 0.50 m）：機身、黑色的畫面、底座
            const float tvBottom = 0.465f, tvHeight = 0.525f, tvWidth = 0.905f, tvDepth = 0.045f;
            float tvX = f.XMax - 0.17f;
            parts.Box(m.Black, new Vector3(tvX, tvBottom + tvHeight / 2f, zMid), new Vector3(tvDepth, tvHeight, tvWidth));
            parts.Quad(m.TvScreen, new Vector3(tvX - tvDepth / 2f - 0.0008f, tvBottom + tvHeight / 2f + 0.005f, zMid), Vector3.left,
                new Vector2(tvWidth - 0.02f, tvHeight - 0.03f), new Rect(0f, 0f, 1f, 1f));
            parts.Box(m.Black, new Vector3(tvX - 0.02f, cabinetTop + 0.0075f, zMid), new Vector3(0.18f, 0.015f, 0.26f));
            parts.Box(m.Black, new Vector3(tvX, (cabinetTop + tvBottom) / 2f, zMid), new Vector3(0.02f, tvBottom - cabinetTop, 0.06f));
            Outlet(parts, m, new Vector3(HW - 0.004f, 0.25f, 4.42f), Vector3.left);
            ApartmentParts.Solid(solids, f.Name, f.Center, f.Size);
        }

        // ---- 床（鋪好的單人床） ----

        static void BuildBed(ApartmentParts parts, Materials m, Transform solids)
        {
            HisRoomSpec.Footprint f = S.Bed;
            const float rail = 0.03f;
            const float legH = 0.12f;
            float xMid = (f.XMin + f.XMax) / 2f;
            foreach (float x in new[] { f.XMin + 0.025f, f.XMax - 0.025f })
                foreach (float z in new[] { f.ZMin + 0.025f, f.ZMax - 0.025f })
                    parts.Box(m.Walnut, new Vector3(x, legH / 2f, z), new Vector3(0.05f, legH, 0.05f));
            // 床架：兩側、床尾板、附置物架的床頭板
            const float headZ = 7.66f;
            parts.Box(m.Walnut, new Vector3(f.XMin + rail / 2f, 0.21f, (f.ZMin + headZ) / 2f), new Vector3(rail, 0.18f, headZ - f.ZMin));
            parts.Box(m.Walnut, new Vector3(f.XMax - rail / 2f, 0.21f, (f.ZMin + headZ) / 2f), new Vector3(rail, 0.18f, headZ - f.ZMin));
            parts.Box(m.Walnut, new Vector3(xMid, 0.24f, f.ZMin + 0.015f), new Vector3(f.Width, 0.24f, 0.03f));
            parts.Box(m.Walnut, new Vector3(xMid, (legH + f.Height) / 2f, f.ZMax - 0.02f), new Vector3(f.Width, f.Height - legH, 0.04f));
            parts.Box(m.Walnut, new Vector3(xMid, f.Height - 0.015f, (headZ + f.ZMax) / 2f), new Vector3(f.Width, 0.03f, f.ZMax - headZ));
            parts.Box(m.Walnut, new Vector3(xMid, (0.42f + f.Height) / 2f, headZ + 0.01f), new Vector3(f.Width, f.Height - 0.42f, 0.02f));
            parts.PaletteBox(m.Palette, new Vector3(f.XMax - 0.18f, f.Height + 0.03f, (headZ + f.ZMax) / 2f), new Vector3(0.10f, 0.06f, 0.05f), ApartmentMaterials.PaletteUv(5));

            // 床墊（白色床單）、被子（蓋到枕頭前，兩側和床尾垂下來）、反折的被頭、床尾的毯子、枕頭
            float mx0 = f.XMin + rail, mx1 = f.XMax - rail;
            parts.Box(m.Sheet, new Vector3(xMid, 0.33f, (f.ZMin + 0.03f + headZ) / 2f), new Vector3(mx1 - mx0, 0.22f, headZ - f.ZMin - 0.03f));
            const float duvetEnd = 7.10f;
            float dz0 = f.ZMin + 0.025f;
            parts.Box(m.Duvet, new Vector3(xMid, 0.475f, (dz0 + duvetEnd) / 2f), new Vector3(mx1 - mx0 + 0.02f, 0.07f, duvetEnd - dz0));
            foreach (float s in new[] { -1f, 1f })
                parts.Box(m.Duvet, new Vector3(xMid + s * ((mx1 - mx0) / 2f + 0.015f), 0.40f, (dz0 + duvetEnd) / 2f), new Vector3(0.012f, 0.22f, duvetEnd - dz0));
            parts.Box(m.Duvet, new Vector3(xMid, 0.44f, dz0 - 0.006f), new Vector3(mx1 - mx0 + 0.04f, 0.15f, 0.012f));
            parts.Box(m.DuvetInner, new Vector3(xMid, 0.522f, duvetEnd - 0.08f), new Vector3(mx1 - mx0 + 0.025f, 0.025f, 0.26f));
            parts.Box(m.Throw, new Vector3(xMid, 0.518f, 6.22f), new Vector3(mx1 - mx0 + 0.04f, 0.014f, 0.42f));
            foreach (float s in new[] { -1f, 1f })
                parts.Box(m.Throw, new Vector3(xMid + s * ((mx1 - mx0) / 2f + 0.025f), 0.42f, 6.22f), new Vector3(0.01f, 0.20f, 0.42f));
            parts.Box(m.Pillow, new Vector3(xMid, 0.50f, 7.43f), new Vector3(0.62f, 0.11f, 0.38f), Quaternion.Euler(7f, 0f, 0f));
            parts.Box(m.Pillow, new Vector3(xMid, 0.55f, 7.44f), new Vector3(0.54f, 0.03f, 0.30f), Quaternion.Euler(7f, 0f, 0f));
            ApartmentParts.Solid(solids, f.Name, f.Center, f.Size);
        }

        // ---- 書桌和旋轉椅 ----

        static void BuildDesk(ApartmentParts parts, Materials m, Transform parent, Transform solids)
        {
            HisRoomSpec.Footprint f = S.Desk;
            const float top = 0.025f;
            float xMid = (f.XMin + f.XMax) / 2f, zMid = (f.ZMin + f.ZMax) / 2f;
            parts.Box(m.Oak, new Vector3(xMid, f.Height - top / 2f, zMid), new Vector3(f.Width, top, f.Depth));
            foreach (float x in new[] { f.XMin + 0.03f, f.XMax - 0.03f })
                foreach (float z in new[] { f.ZMin + 0.03f, f.ZMax - 0.03f })
                    parts.Box(m.MetalBlack, new Vector3(x, (f.Height - top) / 2f, z), new Vector3(0.03f, f.Height - top, 0.03f));
            foreach (float z in new[] { f.ZMin + 0.03f, f.ZMax - 0.03f })
                parts.Box(m.MetalBlack, new Vector3(xMid, 0.10f, z), new Vector3(f.Width - 0.06f, 0.02f, 0.02f));
            parts.Box(m.MetalBlack, new Vector3(f.XMax - 0.03f, 0.55f, zMid), new Vector3(0.02f, 0.03f, f.Depth - 0.06f));

            // 打開的筆電（螢幕沒亮）
            var hinge = new Vector3(1.37f, f.Height + 0.015f, 7.02f);
            parts.Box(m.Laptop, new Vector3(1.26f, f.Height + 0.0075f, 7.02f), new Vector3(0.22f, 0.015f, 0.32f));
            parts.Box(m.Black, new Vector3(1.25f, f.Height + 0.0155f, 7.02f), new Vector3(0.12f, 0.001f, 0.27f));
            Quaternion lid = Quaternion.Euler(0f, 0f, -16f);
            parts.Box(m.Laptop, hinge + lid * new Vector3(0.004f, 0.105f, 0f), new Vector3(0.008f, 0.21f, 0.32f), lid);
            parts.Box(m.TvScreen, hinge + lid * new Vector3(-0.0005f, 0.108f, 0f), new Vector3(0.001f, 0.18f, 0.29f), lid);
            // 檯燈（黑色金屬）、筆筒、筆記本
            var lamp = new Vector3(1.42f, f.Height, 7.40f);
            parts.Disc(m.MetalBlack, lamp + Vector3.up * 0.008f, Vector3.up, 0.065f, 0.016f, 20);
            parts.Rod(m.MetalBlack, lamp + Vector3.up * 0.015f, lamp + new Vector3(-0.04f, 0.34f, -0.02f), 0.008f, 8);
            parts.Rod(m.MetalBlack, lamp + new Vector3(-0.04f, 0.34f, -0.02f), lamp + new Vector3(-0.20f, 0.40f, -0.08f), 0.008f, 8);
            parts.Rod(m.MetalBlack, lamp + new Vector3(-0.19f, 0.41f, -0.075f), lamp + new Vector3(-0.25f, 0.34f, -0.10f), 0.045f, 16);
            var cup = new Vector3(1.46f, f.Height, 6.68f);
            parts.For(m.Palette).AddCylinder(cup, cup + Vector3.up * 0.10f, 0.034f, 14, true, 1f, ApartmentMaterials.PaletteUv(5));
            int[] pens = { 6, 1, 0 };
            for (int i = 0; i < pens.Length; i++)
            {
                Vector3 p = cup + new Vector3(0.012f * (i - 1), 0.03f, 0.01f * (i % 2));
                parts.For(m.Palette).AddCylinder(p, p + new Vector3(0.01f * (i - 1), 0.13f, 0f), 0.004f, 6, true, 1f, ApartmentMaterials.PaletteUv(pens[i]));
            }
            parts.PaletteBox(m.Palette, new Vector3(1.32f, f.Height + 0.006f, 6.78f), new Vector3(0.21f, 0.012f, 0.15f), ApartmentMaterials.PaletteUv(0), Quaternion.Euler(0f, 5f, 0f));
            parts.PaletteBox(m.Palette, new Vector3(1.32f, f.Height + 0.018f, 6.78f), new Vector3(0.18f, 0.012f, 0.13f), ApartmentMaterials.PaletteUv(19), Quaternion.Euler(0f, -4f, 0f));
            Outlet(parts, m, new Vector3(HW - 0.004f, 0.25f, 6.45f), Vector3.left);
            ApartmentParts.Solid(solids, f.Name, f.Center, f.Size);
            // 書桌下的小垃圾桶（在書桌的範圍內，不在可走範圍裡；放窗邊會碰到窗簾）
            var bin = new Vector3(1.36f, 0f, 6.82f);
            parts.For(m.Palette).AddCylinder(bin, bin + Vector3.up * 0.30f, 0.11f, 18, true, 1f, ApartmentMaterials.PaletteUv(7));
            parts.For(m.Palette).AddCylinder(bin + Vector3.up * 0.29f, bin + Vector3.up * 0.305f, 0.115f, 18, true, 1f, ApartmentMaterials.PaletteUv(5));

            BuildChair(parts, m, parent);
        }

        /// <summary>旋轉辦公椅：五爪腳和輪子、氣壓桿、座墊（SeatSpot）、往後仰一點的網布椅背、扶手。從書桌拉出來、轉向房間。</summary>
        static void BuildChair(ApartmentParts parts, Materials m, Transform parent)
        {
            Vector3 c = S.ChairCenter;
            Quaternion yaw = Quaternion.Euler(0f, S.ChairYaw, 0f);
            Vector3 forward = yaw * Vector3.forward;
            Vector3 right = yaw * Vector3.right;
            for (int i = 0; i < 5; i++)
            {
                Quaternion arm = Quaternion.Euler(0f, S.ChairYaw + 18f + i * 72f, 0f);
                Vector3 dir = arm * Vector3.forward;
                parts.Box(m.MetalBlack, c + dir * 0.15f + Vector3.up * 0.075f, new Vector3(0.04f, 0.03f, 0.30f), arm);
                parts.Rod(m.Black, c + dir * 0.29f, c + dir * 0.29f + Vector3.up * 0.05f, 0.024f, 10);
            }
            parts.Rod(m.Chrome, c + Vector3.up * 0.07f, c + Vector3.up * 0.37f, 0.022f, 12);
            parts.Box(m.MetalBlack, c + Vector3.up * 0.385f, new Vector3(0.20f, 0.03f, 0.22f), yaw);
            // 椅背的支架和椅背（座位後方，往後仰 10 度）
            parts.Box(m.MetalBlack, c - forward * 0.21f + Vector3.up * 0.46f, new Vector3(0.05f, 0.16f, 0.02f), yaw * Quaternion.Euler(-12f, 0f, 0f));
            parts.Box(m.ChairFabric, c - forward * 0.25f + Vector3.up * 0.78f, new Vector3(0.44f, 0.48f, 0.035f), yaw * Quaternion.Euler(-10f, 0f, 0f));
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 side = c + right * (s * 0.245f);
                parts.Box(m.MetalBlack, side + Vector3.up * 0.52f - forward * 0.02f, new Vector3(0.02f, 0.18f, 0.02f), yaw);
                parts.Box(m.Black, side + Vector3.up * 0.62f, new Vector3(0.06f, 0.025f, 0.22f), yaw);
            }
            // 座墊（SeatSpot）：forward 朝房間（站起來往前走，不會撞到書桌）
            GameObject seat = ApartmentParts.Object3D(parent, "座位", CarMeshes.Cube,
                c + Vector3.up * (S.ChairSeatHeight - S.ChairSeatThickness / 2f),
                new Vector3(S.ChairSeatSize, S.ChairSeatThickness, S.ChairSeatSize), yaw, m.ChairFabric);
            seat.AddComponent<BoxCollider>();
            seat.AddComponent<SeatSpot>().Configure(S.ChairStandOffset, S.ChairHipsBackOffset);
        }

        // ---- 小東西：盆栽、通勤包、地毯、海報、時鐘、冷氣、偵煙器 ----

        static void BuildDecor(ApartmentParts parts, Materials m, Transform solids, System.Random random)
        {
            // 虎尾蘭（白色陶盆）
            Vector3 p = S.PlantCenter;
            parts.For(m.Ceramic).AddCylinder(p, p + Vector3.up * 0.28f, 0.13f, 20);
            parts.For(m.Ceramic).AddCylinder(p + Vector3.up * 0.27f, p + Vector3.up * 0.30f, 0.14f, 20);
            parts.Disc(m.Soil, p + Vector3.up * 0.285f, Vector3.up, 0.125f, 0.01f, 16);
            for (int i = 0; i < 9; i++)
            {
                float angle = i * 40f + (float)random.NextDouble() * 15f;
                float tilt = 4f + (float)random.NextDouble() * 12f;
                float height = 0.45f + (float)random.NextDouble() * 0.28f;
                Quaternion rot = Quaternion.Euler(0f, angle, 0f) * Quaternion.Euler(tilt, 0f, 0f);
                Vector3 baseAt = p + Vector3.up * 0.28f + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * 0.03f;
                // 葉子往上變窄：下面 60% 寬，上面 40% 窄一點
                parts.Box(m.Leaf, baseAt + rot * new Vector3(0f, height * 0.3f, 0f), new Vector3(0.055f, height * 0.6f, 0.012f), rot);
                parts.Box(m.Leaf, baseAt + rot * new Vector3(0f, height * 0.78f, 0f), new Vector3(0.034f, height * 0.36f, 0.01f), rot);
            }
            ApartmentParts.Solid(solids, "盆栽", p + Vector3.up * 0.15f, new Vector3(0.28f, 0.30f, 0.28f));

            // 通勤包（黑色公事包，立在書桌旁）
            var bag = new Vector3(1.26f, 0.155f, 6.44f);
            Quaternion lean = Quaternion.Euler(8f, 0f, 0f);
            parts.PaletteBox(m.Palette, bag, new Vector3(0.40f, 0.30f, 0.10f), ApartmentMaterials.PaletteUv(6), lean);
            parts.PaletteBox(m.Palette, bag + lean * new Vector3(0f, -0.02f, -0.055f), new Vector3(0.30f, 0.18f, 0.02f), ApartmentMaterials.PaletteUv(6), lean);
            parts.PaletteBox(m.Palette, bag + lean * new Vector3(0f, 0.151f, 0f), new Vector3(0.36f, 0.003f, 0.012f), ApartmentMaterials.PaletteUv(7), lean);
            foreach (float s in new[] { -1f, 1f })
                parts.PaletteBox(m.Palette, bag + lean * new Vector3(s * 0.06f, 0.175f, 0f), new Vector3(0.015f, 0.05f, 0.015f), ApartmentMaterials.PaletteUv(6), lean);
            parts.PaletteBox(m.Palette, bag + lean * new Vector3(0f, 0.20f, 0f), new Vector3(0.14f, 0.015f, 0.015f), ApartmentMaterials.PaletteUv(6), lean);

            // 地毯（矮桌下）
            const float rx0 = -0.70f, rx1 = 0.62f, rz0 = 4.55f, rz1 = 5.75f;
            parts.Box(m.Rug, new Vector3((rx0 + rx1) / 2f, 0.004f, (rz0 + rz1) / 2f), new Vector3(rx1 - rx0, 0.008f, rz1 - rz0));
            parts.Box(m.RugBorder, new Vector3((rx0 + rx1) / 2f, 0.0042f, rz0 + 0.03f), new Vector3(rx1 - rx0, 0.0084f, 0.06f));
            parts.Box(m.RugBorder, new Vector3((rx0 + rx1) / 2f, 0.0042f, rz1 - 0.03f), new Vector3(rx1 - rx0, 0.0084f, 0.06f));
            parts.Box(m.RugBorder, new Vector3(rx0 + 0.03f, 0.0042f, (rz0 + rz1) / 2f), new Vector3(0.06f, 0.0084f, rz1 - rz0 - 0.12f));
            parts.Box(m.RugBorder, new Vector3(rx1 - 0.03f, 0.0042f, (rz0 + rz1) / 2f), new Vector3(0.06f, 0.0084f, rz1 - rz0 - 0.12f));

            // 沙發上方的海報（抽象畫）
            float zPoster = (S.Sofa.ZMin + S.Sofa.ZMax) / 2f;
            parts.Box(m.Black, new Vector3(-HW + 0.01f, 1.46f, zPoster), new Vector3(0.02f, 0.72f, 0.52f));
            parts.Quad(m.Poster, new Vector3(-HW + 0.0205f, 1.46f, zPoster), Vector3.right, new Vector2(0.46f, 0.66f), new Rect(0f, 0f, 1f, 1f));

            // 電視上方的掛鐘（20:10）
            var clock = new Vector3(HW - 0.012f, 1.86f, (S.TvBoard.ZMin + S.TvBoard.ZMax) / 2f);
            parts.Disc(m.Black, clock, Vector3.left, 0.15f, 0.024f, 28);
            parts.Quad(m.ClockFace, clock + Vector3.left * 0.0125f, Vector3.left, new Vector2(0.28f, 0.28f), new Rect(0f, 0f, 1f, 1f));
            ClockHand(parts, m, clock + Vector3.left * 0.016f, 8f + 10f / 60f, 12f, 0.075f, 0.012f);
            ClockHand(parts, m, clock + Vector3.left * 0.019f, 10f, 60f, 0.11f, 0.008f);

            // 冷氣（書桌上方的牆上）和往陽台的配管罩
            const float acX = HW - 0.225f, acZ0 = 6.65f, acZ1 = 7.45f, acY0 = 2.03f, acY1 = 2.31f;
            parts.Box(m.PlasticWhite, new Vector3((acX + HW) / 2f, (acY0 + acY1) / 2f, (acZ0 + acZ1) / 2f), new Vector3(HW - acX, acY1 - acY0, acZ1 - acZ0));
            parts.Box(m.Dark, new Vector3(acX - 0.001f, 2.13f, (acZ0 + acZ1) / 2f), new Vector3(0.002f, 0.003f, acZ1 - acZ0 - 0.02f));
            parts.Box(m.Dark, new Vector3(acX + 0.035f, acY0 - 0.001f, (acZ0 + acZ1) / 2f), new Vector3(0.06f, 0.002f, acZ1 - acZ0 - 0.06f));
            parts.Box(m.PlasticWhite, new Vector3(HW - 0.03f, 2.20f, (acZ1 + S.RoomFarZ) / 2f), new Vector3(0.06f, 0.08f, S.RoomFarZ - acZ1));

            // 天花板的偵煙器（房間）、偵熱器（廚房前）
            parts.Disc(m.PlasticWhite, new Vector3(-0.60f, H - 0.015f, 6.40f), Vector3.down, 0.05f, 0.03f, 16);
            parts.Disc(m.PlasticWhite, new Vector3(0.55f, H - 0.015f, 1.85f), Vector3.down, 0.045f, 0.03f, 16);
            // 插座（窗戶右邊的牆上）
            Outlet(parts, m, new Vector3(S.WindowRightX + 0.20f, 0.25f, S.RoomFarZ - 0.004f), Vector3.back);
        }

        /// <summary>時鐘的指針：在牆面上（面向 −X），value / divisions 圈（從 12 點順時針）。從房間看時右手邊是 −Z。</summary>
        static void ClockHand(ApartmentParts parts, Materials m, Vector3 center, float value, float divisions, float length, float width)
        {
            float angle = value / divisions * Mathf.PI * 2f;
            Vector3 dir = Vector3.up * Mathf.Cos(angle) + Vector3.back * Mathf.Sin(angle);
            Quaternion rot = Quaternion.LookRotation(Vector3.left, dir);
            parts.Box(m.Black, center + dir * (length / 2f - 0.015f), new Vector3(width, length, 0.003f), rot);
        }

        /// <summary>牆上的插座（白色面板、兩個孔），normal 是牆面朝房間的方向。</summary>
        static void Outlet(ApartmentParts parts, Materials m, Vector3 center, Vector3 normal)
        {
            Quaternion rot = Quaternion.LookRotation(normal, Vector3.up);
            parts.Box(m.PlasticWhite, center, new Vector3(0.07f, 0.12f, 0.008f), rot);
            foreach (float y in new[] { -0.025f, 0.025f })
                parts.Box(m.Dark, center + rot * new Vector3(0f, y, 0.0045f), new Vector3(0.03f, 0.012f, 0.001f), rot);
        }

        // ---- 落地窗和窗簾 ----

        static void BuildWindow(ApartmentParts parts, Materials m, Transform solids)
        {
            float l = S.WindowLeftX, r = S.WindowRightX, top = S.WindowHeight;
            float zi = S.RoomFarZ, zo = S.RoomFarZ + S.OuterWallThickness;
            const float frame = 0.04f;
            float depth = zo - zi - 0.02f;
            float zc = (zi + zo) / 2f;
            parts.Box(m.Sash, new Vector3(l + frame / 2f, top / 2f, zc), new Vector3(frame, top, depth));
            parts.Box(m.Sash, new Vector3(r - frame / 2f, top / 2f, zc), new Vector3(frame, top, depth));
            parts.Box(m.Sash, new Vector3((l + r) / 2f, top - 0.0225f, zc), new Vector3(r - l, 0.045f, depth));
            parts.Box(m.Sash, new Vector3((l + r) / 2f, 0.0175f, zc), new Vector3(r - l, 0.035f, depth));
            // 兩片橫拉的窗：室內側那片在左、室外側那片在右，中間重疊 4 cm
            float mid = (l + r) / 2f;
            SlidingPanel(parts, m, l + frame, mid + 0.02f, zi + 0.045f, top);
            SlidingPanel(parts, m, mid - 0.02f, r - frame, zi + 0.085f, top);
            parts.Box(m.Chrome, new Vector3(mid + 0.005f, 0.95f, zi + 0.022f), new Vector3(0.03f, 0.06f, 0.018f));
            ApartmentParts.Solid(solids, "窗", new Vector3((l + r) / 2f, top / 2f, zc), new Vector3(r - l, top, zo - zi));

            // 窗簾軌道（白色）和兩邊收起來的窗簾（深藍灰的布＋白色蕾絲）
            const float railY = 2.07f;
            const float railZ = 0.085f;
            parts.Box(m.PlasticWhite, new Vector3((l - 0.12f + r + 0.14f) / 2f, railY, zi - railZ), new Vector3(r + 0.14f - (l - 0.12f), 0.025f, 0.03f));
            foreach (float x in new[] { l - 0.08f, (l + r) / 2f, r + 0.10f })
                parts.Box(m.PlasticWhite, new Vector3(x, railY + 0.005f, zi - railZ / 2f), new Vector3(0.02f, 0.02f, railZ));
            const float drapeHeight = railY - 0.03f;
            parts.For(m.Lace).AddPleatedSheet(new Vector3(l + 0.10f, railY - 0.015f, zi - 0.05f), Vector3.back, Vector3.right, 0.17f, drapeHeight - 0.01f, 0.05f, 12f);
            parts.For(m.Lace).AddPleatedSheet(new Vector3(r - 0.04f, railY - 0.015f, zi - 0.05f), Vector3.back, Vector3.right, 0.17f, drapeHeight - 0.01f, 0.05f, 12f);
            // 左邊那一疊不能碰到床頭（床頭板在 x ≤ −0.535）
            parts.For(m.Drape).AddPleatedSheet(new Vector3(l + 0.005f, railY - 0.015f, zi - railZ), Vector3.back, Vector3.right, 0.21f, drapeHeight, 0.10f, 9f, 1f / 0.15f);
            parts.For(m.Drape).AddPleatedSheet(new Vector3(r + 0.04f, railY - 0.015f, zi - railZ), Vector3.back, Vector3.right, 0.24f, drapeHeight, 0.10f, 9f, 1f / 0.15f);
        }

        /// <summary>一片鋁框的橫拉窗：x 從 x0 到 x1、在 z 的軌道上；框和玻璃。</summary>
        static void SlidingPanel(ApartmentParts parts, Materials m, float x0, float x1, float z, float height)
        {
            const float stile = 0.045f;
            const float thick = 0.03f;
            float y0 = 0.035f, y1 = height - 0.045f;
            parts.Box(m.Sash, new Vector3(x0 + stile / 2f, (y0 + y1) / 2f, z), new Vector3(stile, y1 - y0, thick));
            parts.Box(m.Sash, new Vector3(x1 - stile / 2f, (y0 + y1) / 2f, z), new Vector3(stile, y1 - y0, thick));
            parts.Box(m.Sash, new Vector3((x0 + x1) / 2f, y1 - 0.025f, z), new Vector3(x1 - x0, 0.05f, thick));
            parts.Box(m.Sash, new Vector3((x0 + x1) / 2f, y0 + 0.03f, z), new Vector3(x1 - x0, 0.06f, thick));
            parts.Box(m.Glass, new Vector3((x0 + x1) / 2f, (y0 + y1) / 2f + 0.0025f, z), new Vector3(x1 - x0 - 2f * stile, y1 - y0 - 0.105f, 0.006f));
        }

        // ---- 天花板的燈 ----

        /// <summary>主房間的吸頂燈（燈罩是自己的物件，電燈開關會換它的材質）和走廊的兩盞崁燈。回傳燈罩的 Renderer。</summary>
        static Renderer BuildCeilingLights(ApartmentParts parts, Materials m, Transform parent)
        {
            Vector3 p = S.RoomLightPosition;
            parts.Disc(m.PlasticWhite, p + Vector3.down * 0.03f, Vector3.up, 0.29f, 0.06f, 32);
            GameObject shade = ApartmentParts.Object3D(parent, "RoomLampShade", CarMeshes.Cylinder, p + Vector3.down * 0.075f,
                new Vector3(0.54f, 0.015f, 0.54f), Quaternion.identity, m.LampOn);
            var renderer = shade.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            foreach (Vector3 d in new[] { S.GenkanDownlight, S.CorridorDownlight })
            {
                parts.Disc(m.PlasticWhite, d + Vector3.down * 0.003f, Vector3.up, 0.07f, 0.006f, 20);
                parts.Disc(m.LampAlways, d + Vector3.down * 0.006f, Vector3.up, 0.055f, 0.006f, 20);
            }
            return renderer;
        }

        // ---- 電燈開關 ----

        static RoomLightSwitch BuildLightSwitch(ApartmentParts parts, Materials m, Transform parent)
        {
            Vector3 p = S.LightSwitchPosition;
            parts.Box(m.PlasticWhite, new Vector3(p.x, p.y, p.z + 0.004f), new Vector3(0.07f, 0.12f, 0.008f));
            GameObject rocker = ApartmentParts.Object3D(parent, "電燈開關", CarMeshes.Cube, new Vector3(p.x, p.y, p.z + 0.011f),
                new Vector3(0.045f, 0.07f, 0.008f), Quaternion.identity, m.Switch);
            rocker.AddComponent<BoxCollider>();
            rocker.AddComponent<PressButton>().SetDisplayName("電燈開關");
            return rocker.AddComponent<RoomLightSwitch>();
        }

        // ---- 陽台（窗外） ----

        static void BuildBalcony(ApartmentParts parts, Materials m)
        {
            const float hw = HW + 0.075f;
            float z0 = S.BalconyNearZ, z1 = S.BalconyNearZ + S.BalconyDepth;
            float y0 = S.BalconyFloorY;
            parts.Box(m.Concrete, new Vector3(0f, y0 - 0.075f, (z0 + z1) / 2f), new Vector3(2f * hw, 0.15f, z1 - z0));
            parts.Box(m.Concrete, new Vector3(0f, y0 + 0.075f, z1 - 0.075f), new Vector3(2f * hw, 0.15f, 0.15f));
            // 鋁製直格扶手（高 1.1 m，格子間距 11 cm）
            float railTop = y0 + S.RailingHeight;
            parts.Box(m.Railing, new Vector3(0f, railTop - 0.02f, z1 - 0.08f), new Vector3(2f * hw, 0.04f, 0.07f));
            parts.Box(m.Railing, new Vector3(0f, y0 + 0.17f, z1 - 0.08f), new Vector3(2f * hw, 0.03f, 0.04f));
            for (float x = -hw + 0.06f; x < hw - 0.03f; x += 0.11f)
                parts.Box(m.Railing, new Vector3(x, (y0 + 0.17f + railTop - 0.04f) / 2f, z1 - 0.08f), new Vector3(0.025f, railTop - 0.04f - y0 - 0.17f, 0.012f));
            // 左右的隔板（緊急時可以打破到隔壁避難）
            foreach (int s in Sides)
            {
                parts.Box(m.Partition, new Vector3(s * hw, y0 + 0.925f, (z0 + z1 - 0.15f) / 2f), new Vector3(0.02f, 1.85f, z1 - 0.15f - z0));
                parts.Box(m.Railing, new Vector3(s * hw, y0 + 1.86f, (z0 + z1 - 0.15f) / 2f), new Vector3(0.03f, 0.03f, z1 - 0.15f - z0));
            }
            // 上一層陽台的底面、樓板的邊
            parts.Box(m.ExteriorCeiling, new Vector3(0f, S.BalconyCeilingY + 0.1f, (z0 + z1) / 2f), new Vector3(2f * hw, 0.2f, z1 - z0));
            parts.Box(m.ExteriorWall, new Vector3(0f, S.BalconyCeilingY + 0.2f, z1 - 0.05f), new Vector3(2f * hw, 0.4f, 0.1f));
            // 冷氣室外機、晾衣竿
            parts.Box(m.OutdoorUnit, new Vector3(1.06f, y0 + 0.275f, z0 + 0.16f), new Vector3(0.72f, 0.55f, 0.28f));
            parts.Box(m.Dark, new Vector3(1.06f, y0 + 0.551f, z0 + 0.16f), new Vector3(0.6f, 0.002f, 0.2f));
            foreach (float x in new[] { -0.9f, 0.9f })
                parts.Rod(m.Railing, new Vector3(x, S.BalconyCeilingY, z0 + 0.55f), new Vector3(x, 2.15f, z0 + 0.55f), 0.01f, 8);
            parts.Rod(m.Railing, new Vector3(-1.3f, 2.15f, z0 + 0.55f), new Vector3(1.3f, 2.15f, z0 + 0.55f), 0.016f, 10);
        }

        // ---- 牆的小工具 ----

        static readonly int[] Sides = { -1, 1 };

        /// <summary>
        /// 沿 X 方向的牆（z 中心 zCenter、厚 thickness），x 從 from 到 to、高 height。openings 是 (左, 右, 上緣)：從地板開到上緣的洞。
        /// 每一段都同時加上外觀（合併）和碰撞體（名字「牆」）。
        /// </summary>
        static void WallAlongX(ApartmentParts parts, Material material, Transform solids, float zCenter, float thickness, float from, float to, float height,
            params (float a, float b, float top)[] openings)
        {
            float cursor = from;
            foreach ((float a, float b, float top) in openings)
            {
                if (a > cursor) WallPiece(parts, material, solids, new Vector3((cursor + a) / 2f, height / 2f, zCenter), new Vector3(a - cursor, height, thickness));
                WallPiece(parts, material, solids, new Vector3((a + b) / 2f, (top + height) / 2f, zCenter), new Vector3(b - a, height - top, thickness));
                cursor = b;
            }
            if (to > cursor) WallPiece(parts, material, solids, new Vector3((cursor + to) / 2f, height / 2f, zCenter), new Vector3(to - cursor, height, thickness));
        }

        /// <summary>沿 Z 方向的牆（x 中心 xCenter），規則同 <see cref="WallAlongX"/>。</summary>
        static void WallAlongZ(ApartmentParts parts, Material material, Transform solids, float xCenter, float thickness, float from, float to, float height,
            params (float a, float b, float top)[] openings)
        {
            float cursor = from;
            foreach ((float a, float b, float top) in openings)
            {
                if (a > cursor) WallPiece(parts, material, solids, new Vector3(xCenter, height / 2f, (cursor + a) / 2f), new Vector3(thickness, height, a - cursor));
                WallPiece(parts, material, solids, new Vector3(xCenter, (top + height) / 2f, (a + b) / 2f), new Vector3(thickness, height - top, b - a));
                cursor = b;
            }
            if (to > cursor) WallPiece(parts, material, solids, new Vector3(xCenter, height / 2f, (cursor + to) / 2f), new Vector3(thickness, height, to - cursor));
        }

        static void WallPiece(ApartmentParts parts, Material material, Transform solids, Vector3 center, Vector3 size)
        {
            if (size.x <= 1e-4f || size.y <= 1e-4f || size.z <= 1e-4f) return;
            parts.Box(material, center, size);
            ApartmentParts.Solid(solids, "牆", center, size);
        }

        static void BaseAlongX(ApartmentParts parts, Material material, float z, float from, float to, float height, float thickness)
        {
            if (to - from > 0.01f) parts.Box(material, new Vector3((from + to) / 2f, height / 2f, z), new Vector3(to - from, height, thickness));
        }

        static void BaseAlongZ(ApartmentParts parts, Material material, float x, float from, float to, float height, float thickness)
        {
            if (to - from > 0.01f) parts.Box(material, new Vector3(x, height / 2f, (from + to) / 2f), new Vector3(thickness, height, to - from));
        }

        // ---- 材質 ----

        sealed class Materials
        {
            public Material Flooring, Tile, StepEdge, Wall, Ceiling, Baseboard;
            public Material FrontDoor, FrontDoorFrame, DoorWood, FrostedGlass, LockIndicator;
            public Material Chrome, Stainless, SinkSteel, Cabinet, KitchenPanel, Induction, FridgeWhite, Appliance, ApplianceGlass;
            public Material Black, Dark, MetalBlack, Walnut, Oak, Ceramic, Soil, Leaf, Palette;
            public Material SofaFabric, ChairFabric, Sheet, Duvet, DuvetInner, Throw, Pillow, Rug, RugBorder, Drape, Lace;
            public Material TvScreen, Laptop, Poster, ClockFace, PlasticWhite, Switch;
            public Material LampOn, LampOff, LampAlways, UnderCabinet;
            public Material Glass, Sash;
            public Material Concrete, Railing, Partition, ExteriorCeiling, ExteriorWall, OutdoorUnit;

            public static Materials Create(ApartmentOwnedAssets owned, System.Random random)
            {
                Texture2D planks = ApartmentMaterials.FloorPlanks(owned, random);
                Texture2D wallpaper = ApartmentMaterials.Wallpaper(owned, random);
                Texture2D tiles = ApartmentMaterials.Tiles(owned, random);
                Texture2D walnut = ApartmentMaterials.WoodGrain(owned, "Walnut", random, 256, 256, 6, 0.65f);
                Texture2D doorWood = ApartmentMaterials.WoodGrain(owned, "DoorWood", random, 256, 512, 9, 0.45f);
                Texture2D fabric = ApartmentMaterials.Fabric(owned, random);
                Texture2D hairline = ApartmentMaterials.Hairline(owned, random);
                Texture2D palette = ApartmentMaterials.PaletteTexture(owned);
                // UV 以公尺計算：tiling = 每公尺幾張貼圖
                var walnutTiling = new Vector2(2f, 2f);
                var doorTiling = new Vector2(1f / 0.4f, 1f / 0.8f);
                var fabricTiling = new Vector2(1f / 0.15f, 1f / 0.15f);
                var hairlineTiling = new Vector2(1f / 0.3f, 1f / 0.3f);
                var m = new Materials
                {
                    Flooring = ApartmentMaterials.Lit(owned, "Flooring", new Color(0.70f, 0.53f, 0.37f), 0.42f, 0f, planks, new Vector2(1f / 0.6f, 1f / 1.8f)),
                    Tile = ApartmentMaterials.Lit(owned, "GenkanTile", new Color(0.46f, 0.45f, 0.44f), 0.35f, 0f, tiles, new Vector2(1f / 0.6f, 1f / 0.6f)),
                    StepEdge = ApartmentMaterials.Lit(owned, "StepEdge", new Color(0.36f, 0.25f, 0.17f), 0.5f, 0f, walnut, walnutTiling),
                    Wall = ApartmentMaterials.Lit(owned, "Wallpaper", new Color(0.94f, 0.93f, 0.90f), 0.12f, 0f, wallpaper, new Vector2(2f, 2f)),
                    Ceiling = ApartmentMaterials.Lit(owned, "Ceiling", new Color(0.95f, 0.95f, 0.93f), 0.08f, 0f, wallpaper, new Vector2(2f, 2f)),
                    Baseboard = ApartmentMaterials.Lit(owned, "Baseboard", new Color(0.62f, 0.48f, 0.35f), 0.4f),
                    FrontDoor = ApartmentMaterials.Lit(owned, "FrontDoor", new Color(0.30f, 0.27f, 0.25f), 0.45f, 0.3f),
                    FrontDoorFrame = ApartmentMaterials.Lit(owned, "FrontDoorFrame", new Color(0.36f, 0.34f, 0.32f), 0.4f, 0.4f),
                    DoorWood = ApartmentMaterials.Lit(owned, "DoorWood", new Color(0.86f, 0.74f, 0.58f), 0.35f, 0f, doorWood, doorTiling),
                    FrostedGlass = ApartmentMaterials.Lit(owned, "FrostedGlass", new Color(0.62f, 0.66f, 0.68f), 0.65f),
                    LockIndicator = ApartmentMaterials.Lit(owned, "LockIndicator", new Color(0.25f, 0.45f, 0.75f), 0.5f),
                    Chrome = ApartmentMaterials.Lit(owned, "Chrome", new Color(0.82f, 0.82f, 0.83f), 0.85f, 1f),
                    Stainless = ApartmentMaterials.Lit(owned, "Stainless", new Color(0.78f, 0.78f, 0.78f), 0.6f, 1f, hairline, hairlineTiling),
                    // 水槽裡面：比較暗、比較霧的不鏽鋼（太亮的話會映出米色的牆，看起來像塑膠）
                    SinkSteel = ApartmentMaterials.Lit(owned, "SinkSteel", new Color(0.58f, 0.58f, 0.59f), 0.42f, 1f, hairline, hairlineTiling),
                    Cabinet = ApartmentMaterials.Lit(owned, "Cabinet", new Color(0.92f, 0.91f, 0.88f), 0.5f),
                    KitchenPanel = ApartmentMaterials.Lit(owned, "KitchenPanel", new Color(0.95f, 0.95f, 0.94f), 0.8f),
                    Induction = ApartmentMaterials.Lit(owned, "Induction", Color.white, 0.9f, 0f, ApartmentMaterials.InductionTop(owned)),
                    FridgeWhite = ApartmentMaterials.Lit(owned, "FridgeWhite", new Color(0.90f, 0.90f, 0.89f), 0.65f),
                    Appliance = ApartmentMaterials.Lit(owned, "Appliance", new Color(0.20f, 0.20f, 0.21f), 0.5f),
                    ApplianceGlass = ApartmentMaterials.Lit(owned, "ApplianceGlass", new Color(0.03f, 0.03f, 0.035f), 0.9f),
                    Black = ApartmentMaterials.Lit(owned, "Black", new Color(0.05f, 0.05f, 0.055f), 0.5f),
                    Dark = ApartmentMaterials.Lit(owned, "Dark", new Color(0.06f, 0.055f, 0.05f), 0.25f),
                    MetalBlack = ApartmentMaterials.Lit(owned, "MetalBlack", new Color(0.08f, 0.08f, 0.09f), 0.45f, 0.6f),
                    Walnut = ApartmentMaterials.Lit(owned, "Walnut", new Color(0.50f, 0.35f, 0.24f), 0.42f, 0f, walnut, walnutTiling),
                    Oak = ApartmentMaterials.Lit(owned, "Oak", new Color(0.82f, 0.66f, 0.47f), 0.40f, 0f, walnut, walnutTiling),
                    Ceramic = ApartmentMaterials.Lit(owned, "Ceramic", new Color(0.90f, 0.89f, 0.86f), 0.65f),
                    Soil = ApartmentMaterials.Lit(owned, "Soil", new Color(0.12f, 0.09f, 0.07f), 0.1f),
                    Leaf = ApartmentMaterials.Lit(owned, "Leaf", new Color(0.16f, 0.30f, 0.15f), 0.45f),
                    Palette = ApartmentMaterials.Lit(owned, "Palette", Color.white, 0.3f, 0f, palette),
                    SofaFabric = ApartmentMaterials.Lit(owned, "SofaFabric", new Color(0.26f, 0.31f, 0.38f), 0.1f, 0f, fabric, fabricTiling),
                    ChairFabric = ApartmentMaterials.Lit(owned, "ChairFabric", new Color(0.12f, 0.12f, 0.13f), 0.15f, 0f, fabric, fabricTiling),
                    Sheet = ApartmentMaterials.Lit(owned, "Sheet", new Color(0.90f, 0.90f, 0.88f), 0.1f, 0f, fabric, fabricTiling),
                    Duvet = ApartmentMaterials.Lit(owned, "Duvet", new Color(0.70f, 0.71f, 0.70f), 0.1f, 0f, fabric, fabricTiling),
                    DuvetInner = ApartmentMaterials.Lit(owned, "DuvetInner", new Color(0.88f, 0.87f, 0.84f), 0.1f, 0f, fabric, fabricTiling),
                    Throw = ApartmentMaterials.Lit(owned, "Throw", new Color(0.20f, 0.23f, 0.30f), 0.1f, 0f, fabric, fabricTiling),
                    Pillow = ApartmentMaterials.Lit(owned, "Pillow", new Color(0.90f, 0.90f, 0.88f), 0.1f, 0f, fabric, fabricTiling),
                    Rug = ApartmentMaterials.Lit(owned, "Rug", new Color(0.66f, 0.62f, 0.56f), 0.05f, 0f, fabric, fabricTiling),
                    RugBorder = ApartmentMaterials.Lit(owned, "RugBorder", new Color(0.40f, 0.37f, 0.33f), 0.05f, 0f, fabric, fabricTiling),
                    Drape = ApartmentMaterials.DoubleSided(ApartmentMaterials.Lit(owned, "Drape", new Color(0.30f, 0.35f, 0.42f), 0.1f, 0f, fabric, fabricTiling)),
                    Lace = ApartmentMaterials.DoubleSided(ApartmentMaterials.Translucent(owned, "Lace", new Color(0.93f, 0.93f, 0.91f, 0.6f), 0.1f)),
                    TvScreen = ApartmentMaterials.Lit(owned, "TvScreen", new Color(0.012f, 0.012f, 0.015f), 0.92f),
                    Laptop = ApartmentMaterials.Lit(owned, "Laptop", new Color(0.55f, 0.56f, 0.58f), 0.55f, 0.8f),
                    Poster = ApartmentMaterials.Lit(owned, "Poster", Color.white, 0.15f, 0f, ApartmentMaterials.AbstractPoster(owned)),
                    ClockFace = ApartmentMaterials.Cutout(owned, "ClockFace", ApartmentMaterials.ClockFace(owned), Color.white),
                    PlasticWhite = ApartmentMaterials.Lit(owned, "PlasticWhite", new Color(0.93f, 0.93f, 0.91f), 0.45f),
                    Switch = ApartmentMaterials.Lit(owned, "Switch", new Color(0.95f, 0.95f, 0.93f), 0.5f),
                    LampOn = ApartmentMaterials.Emissive(owned, "LampOn", new Color(1f, 0.95f, 0.86f), 1.8f),
                    LampOff = ApartmentMaterials.Lit(owned, "LampOff", new Color(0.82f, 0.82f, 0.80f), 0.4f),
                    LampAlways = ApartmentMaterials.Emissive(owned, "Downlight", new Color(1f, 0.94f, 0.84f), 2.2f),
                    UnderCabinet = ApartmentMaterials.Emissive(owned, "UnderCabinetLight", new Color(1f, 0.96f, 0.90f), 1.6f),
                    // 窗玻璃不反射環境、也不反射燈的亮點：晚上天花板燈在玻璃上的亮點會變成一顆大光球，擋住夜景
                    Glass = ApartmentMaterials.Glass(owned, "WindowGlass", new Color(0.04f, 0.05f, 0.06f, 0.12f), 0.95f, reflectEnvironment: false, lightHighlights: false),
                    Sash = ApartmentMaterials.Lit(owned, "Sash", new Color(0.62f, 0.62f, 0.60f), 0.45f, 0.6f),
                    Concrete = ApartmentMaterials.Lit(owned, "Concrete", new Color(0.42f, 0.42f, 0.41f), 0.15f, 0f, tiles, new Vector2(0.5f, 0.5f)),
                    Railing = ApartmentMaterials.Lit(owned, "Railing", new Color(0.55f, 0.55f, 0.54f), 0.45f, 0.6f),
                    Partition = ApartmentMaterials.Lit(owned, "BalconyPartition", new Color(0.80f, 0.80f, 0.78f), 0.2f),
                    ExteriorCeiling = ApartmentMaterials.Lit(owned, "BalconyCeiling", new Color(0.70f, 0.70f, 0.68f), 0.1f),
                    ExteriorWall = ApartmentMaterials.Lit(owned, "ExteriorWall", new Color(0.62f, 0.58f, 0.52f), 0.15f),
                    OutdoorUnit = ApartmentMaterials.Lit(owned, "OutdoorUnit", new Color(0.82f, 0.81f, 0.78f), 0.35f),
                };
                return m;
            }
        }
    }
}
