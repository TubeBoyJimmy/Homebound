using UnityEngine;
using Homebound.Runtime.Interactables;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 公寓電梯（地點 apartment_elevator：一般搭乘，Public；apartment_elevator_stuck：受困，Private）。尺寸見 <see cref="ApartmentElevatorSpec"/>。
    /// 內容：塑膠地板和鋁製門檻、木紋貼皮的側壁和後壁（板與板之間有接縫）、不鏽鋼腳踢板、不鏽鋼髮絲紋的前牆和 2 片側開門（門邊有光電感應條）、
    /// 寬袖壁上的操作盤（1–8 樓、開、關、對講機，按鈕上的圖示是幾何圖案）、門上方的樓層顯示、左右側壁的扶手、
    /// 天花板的燈板和通風口、停電燈、側壁的公告欄（抽象的線條，沒有字）。
    /// 兩個變體的幾何完全相同，只差燈光和顯示：受困時主燈熄滅、停電燈（暖色、很暗）亮著、樓層顯示只剩一條橫槓。
    /// 沒有監視器（R18：兩個變體共用同一套幾何）；對講機按鈕只用來交代「維修人員約 40 分鐘後到」。
    /// 裝飾零件依材質合併成少數幾個網格（<see cref="ApartmentParts"/>）；牆、地板、按鈕、扶手有碰撞體。
    /// </summary>
    public sealed class ApartmentElevatorLocation : LocationBuilder
    {
        public const string HeroineRideSpawnId = "heroine_ride";
        public const string MainLightName = "MainLight";
        public const string EmergencyLightName = "EmergencyLight";

        const int Seed = 20261206;

        [Tooltip("受困的變體：主燈熄滅、停電燈亮、樓層顯示一條橫槓")]
        [SerializeField] bool stuck;

        public bool Stuck => stuck;

        public void Configure(bool isStuck)
        {
            stuck = isStuck;
        }

        // 常用的尺寸（簡寫）
        const float W = ApartmentElevatorSpec.HalfWidth;
        const float D = ApartmentElevatorSpec.HalfDepth;
        const float H = ApartmentElevatorSpec.CeilingHeight;
        const float T = ApartmentElevatorSpec.WallThickness;

        public override void Build(LocationRoot root)
        {
            var owned = new GameObject("OwnedAssets").AddComponent<ApartmentOwnedAssets>();
            owned.transform.SetParent(root.transform, false);
            Transform car = ApartmentParts.Group(root.transform, "ElevatorCar");
            Materials m = Materials.Create(owned, stuck);
            var parts = new ApartmentParts(owned);
            parts.NoShadows(m.Diffuser);
            parts.NoShadows(m.LampLens);
            parts.NoShadows(m.Glyphs);
            parts.NoShadows(m.IndicatorGlyphs);

            BuildFloor(parts, m, car);
            BuildWalls(parts, m, car);
            BuildFront(parts, m, car);
            BuildPanel(parts, m, car);
            BuildIndicator(parts, m);
            BuildHandrails(parts, m, car);
            BuildCeiling(parts, m);
            BuildNotice(parts, m);
            parts.Flush(car, "Merged");
            ReflectionProbe probe = BuildLighting(car, owned);

            root.SetWalkable(ApartmentElevatorSpec.CreateWalkable());
            root.CameraBackground = Color.black;
            root.AddSpawn(LocationRoot.DefaultSpawnId, ApartmentElevatorSpec.StartSpot, ApartmentElevatorSpec.StartYaw);
            root.AddSpawn(HeroineRideSpawnId, ApartmentElevatorSpec.HeroineRideSpot, ApartmentElevatorSpec.HeroineRideYaw);
            probe.RenderProbe();
        }

        // ---- 地板、牆 ----

        static void BuildFloor(ApartmentParts parts, Materials m, Transform car)
        {
            const float sill = ApartmentElevatorSpec.SillDepth;
            parts.Box(m.Floor, new Vector3(0f, -0.025f, 0f), new Vector3(2f * W, 0.05f, 2f * D));
            // 門檻（鋁）：門板下方的溝槽是一條深色的線
            float doorWidth = ApartmentElevatorSpec.DoorWidth;
            parts.Box(m.Sill, new Vector3(ApartmentElevatorSpec.DoorCenterX, -0.025f, -D - sill / 2f), new Vector3(doorWidth, 0.05f, sill));
            parts.Box(m.Dark, new Vector3(ApartmentElevatorSpec.DoorCenterX, 0.0005f, -D - 0.032f), new Vector3(doorWidth, 0.001f, 0.008f));
            parts.Box(m.Dark, new Vector3(ApartmentElevatorSpec.DoorCenterX, 0.0005f, -D - 0.058f), new Vector3(doorWidth, 0.001f, 0.006f));
            ApartmentParts.Solid(car, "地板", new Vector3(0f, -0.025f, -sill / 2f), new Vector3(2f * W, 0.05f, 2f * D + sill));
        }

        static void BuildWalls(ApartmentParts parts, Materials m, Transform car)
        {
            const float kick = ApartmentElevatorSpec.KickPlateHeight;
            foreach (int s in Sides)
            {
                // 側壁：木紋貼皮，三片板，板之間是深色的接縫
                parts.Box(m.Laminate, new Vector3(s * (W + T / 2f), H / 2f, 0f), new Vector3(T, H, 2f * D + 2f * T));
                for (int k = 1; k < 3; k++)
                {
                    float z = -D + k * (2f * D / 3f);
                    parts.Box(m.Seam, new Vector3(s * (W - 0.001f), (kick + H) / 2f, z), new Vector3(0.002f, H - kick, 0.004f));
                }
                parts.Box(m.Steel, new Vector3(s * (W - 0.002f), kick / 2f, 0f), new Vector3(0.004f, kick, 2f * D));
                ApartmentParts.Solid(car, "側壁", new Vector3(s * (W + T / 2f), H / 2f, 0f), new Vector3(T, H, 2f * D + 2f * T));
            }
            parts.Box(m.Laminate, new Vector3(0f, H / 2f, D + T / 2f), new Vector3(2f * W, H, T));
            for (int k = 1; k < 3; k++)
            {
                float x = -W + k * (2f * W / 3f);
                parts.Box(m.Seam, new Vector3(x, (kick + H) / 2f, D - 0.001f), new Vector3(0.004f, H - kick, 0.002f));
            }
            parts.Box(m.Steel, new Vector3(0f, kick / 2f, D - 0.002f), new Vector3(2f * W, kick, 0.004f));
            ApartmentParts.Solid(car, "後壁", new Vector3(0f, H / 2f, D + T / 2f), new Vector3(2f * W, H, T));
        }

        // ---- 前牆：袖壁、門楣、2 片側開門 ----

        static void BuildFront(ApartmentParts parts, Materials m, Transform car)
        {
            float doorLeft = ApartmentElevatorSpec.DoorLeftX;
            float doorRight = ApartmentElevatorSpec.DoorRightX;
            float doorTop = ApartmentElevatorSpec.DoorHeight;
            float z = -D - T / 2f;
            parts.Box(m.Steel, new Vector3((-W + doorLeft) / 2f, doorTop / 2f, z), new Vector3(doorLeft + W, doorTop, T));
            parts.Box(m.Steel, new Vector3((doorRight + W) / 2f, doorTop / 2f, z), new Vector3(W - doorRight, doorTop, T));
            parts.Box(m.Steel, new Vector3(0f, (doorTop + H) / 2f, z), new Vector3(2f * W, H - doorTop, T));
            // 袖壁和門楣的接縫（不鏽鋼板的折邊）
            parts.Box(m.Seam, new Vector3(0f, doorTop + 0.001f, -D - 0.0005f), new Vector3(2f * W, 0.002f, 0.001f));

            // 兩片門板一前一後：關門那一側（快門）在前，另一片（慢門）退後一點、多出來的部分藏在寬袖壁後面
            const float leaf = ApartmentElevatorSpec.DoorLeafThickness;
            float center = ApartmentElevatorSpec.DoorCenterX;
            float frontLeafZ = -D - 0.012f - leaf / 2f;
            float backLeafZ = -D - T - 0.002f - leaf / 2f;
            parts.Box(m.Steel, new Vector3((doorLeft + center + 0.01f) / 2f, doorTop / 2f, frontLeafZ), new Vector3(center + 0.01f - doorLeft, doorTop, leaf));
            parts.Box(m.Steel, new Vector3((center - 0.01f + doorRight + 0.03f) / 2f, doorTop / 2f, backLeafZ), new Vector3(doorRight + 0.03f - center + 0.01f, doorTop, leaf));
            // 快門的前緣（橡膠）和窄袖壁內側的光電感應條（黑色）
            parts.Box(m.Dark, new Vector3(doorLeft + 0.006f, doorTop / 2f, frontLeafZ), new Vector3(0.012f, doorTop - 0.01f, leaf + 0.002f));
            parts.Box(m.Dark, new Vector3(doorLeft - 0.002f, 0.97f, -D - 0.02f), new Vector3(0.004f, 1.84f, 0.024f));
            // 門後面（門縫看出去）是黑的
            parts.Box(m.Dark, new Vector3(center, doorTop / 2f, -D - T - 0.06f), new Vector3(ApartmentElevatorSpec.DoorWidth + 0.1f, doorTop + 0.1f, 0.01f));

            ApartmentParts.Solid(car, "前牆", new Vector3(0f, H / 2f, -D - T / 2f - 0.02f), new Vector3(2f * W + 2f * T, H, T + 0.04f));
        }

        // ---- 操作盤 ----

        void BuildPanel(ApartmentParts parts, Materials m, Transform car)
        {
            float x = ApartmentElevatorSpec.PanelCenterX;
            float bottom = ApartmentElevatorSpec.PanelBottom;
            float top = ApartmentElevatorSpec.PanelTop;
            const float plate = ApartmentElevatorSpec.PanelThickness;
            float face = -D + plate;
            parts.Box(m.PanelPlate, new Vector3(x, (bottom + top) / 2f, -D + plate / 2f), new Vector3(ApartmentElevatorSpec.PanelWidth, top - bottom, plate));

            // 操作盤上方的小樓層顯示
            float displayY = ApartmentElevatorSpec.PanelDisplayY;
            parts.Box(m.IndicatorWindow, new Vector3(x, displayY, face + 0.001f), new Vector3(0.075f, 0.046f, 0.002f));
            AddFloorGlyphs(parts, m, new Vector3(x, displayY, face + 0.0022f), 0.6f);

            Transform buttons = ApartmentParts.Group(car, "OperationPanel");
            for (int floor = 1; floor <= ApartmentElevatorSpec.FloorCount; floor++)
                Button(parts, m, buttons, $"{floor} 樓按鈕", ApartmentElevatorSpec.FloorButtonCenter(floor), m.ButtonCap, ApartmentMaterials.GlyphUv(floor), 0.023f);
            Button(parts, m, buttons, "開門鈕", ApartmentElevatorSpec.OpenButtonCenter, m.ButtonCap, ApartmentMaterials.GlyphUv(ApartmentMaterials.Glyph.DoorOpen), 0.028f);
            Button(parts, m, buttons, "關門鈕", ApartmentElevatorSpec.CloseButtonCenter, m.ButtonCap, ApartmentMaterials.GlyphUv(ApartmentMaterials.Glyph.DoorClose), 0.028f);
            Button(parts, m, buttons, "對講機", ApartmentElevatorSpec.IntercomButtonCenter, m.BellCap, ApartmentMaterials.GlyphUv(ApartmentMaterials.Glyph.Bell), 0.025f);

            // 對講機的喇叭孔（和對講機按鈕同一排的右欄）
            Vector3 speaker = ApartmentElevatorSpec.IntercomButtonCenter;
            speaker.x = x - ApartmentElevatorSpec.ButtonColumnOffset;
            speaker.z = face + 0.0006f;
            parts.Quad(m.Glyphs, speaker, Vector3.forward, new Vector2(0.042f, 0.042f), ApartmentMaterials.GlyphUv(ApartmentMaterials.Glyph.SpeakerHoles));

            // 管理用的鑰匙開關蓋板
            parts.Box(m.Steel, new Vector3(x, 0.935f, face + 0.0015f), new Vector3(0.09f, 0.045f, 0.003f));
            parts.Disc(m.Dark, new Vector3(x + 0.025f, 0.935f, face + 0.003f), Vector3.forward, 0.006f, 0.002f, 12);
        }

        /// <summary>一顆按鈕：自己的物件（圓柱、有碰撞體、PressButton 用它的 Renderer 閃色），外圈的不鏽鋼框和圖示合併。</summary>
        static void Button(ApartmentParts parts, Materials m, Transform parent, string name, Vector3 center, Material cap, Rect glyph, float glyphSize)
        {
            const float diameter = ApartmentElevatorSpec.ButtonDiameter;
            const float depth = ApartmentElevatorSpec.ButtonDepth;
            GameObject button = ApartmentParts.Object3D(parent, name, CarMeshes.Cylinder, center,
                new Vector3(diameter, depth / 2f, diameter), Quaternion.Euler(90f, 0f, 0f), cap);
            button.AddComponent<BoxCollider>();
            button.AddComponent<PressButton>().SetDisplayName(name);
            float plateFace = -D + ApartmentElevatorSpec.PanelThickness;
            parts.Disc(m.Steel, new Vector3(center.x, center.y, plateFace + 0.0015f), Vector3.forward, diameter / 2f + 0.0035f, 0.003f, 20);
            parts.Quad(m.Glyphs, new Vector3(center.x, center.y, center.z + depth / 2f + 0.0006f), Vector3.forward, new Vector2(glyphSize, glyphSize), glyph);
        }

        /// <summary>
        /// 樓層顯示的圖案：一般搭乘是「▲ 3」（往上，經過 3 樓）；受困時只有一條橫槓。scale = 1 是門上方那一個的大小。
        /// 從車廂裡面向門看時 +X 在左手邊，所以箭頭放在 +X 那一側（看起來在數字左邊）。
        /// </summary>
        void AddFloorGlyphs(ApartmentParts parts, Materials m, Vector3 center, float scale)
        {
            var digitSize = new Vector2(0.05f, 0.08f) * scale;
            if (stuck)
            {
                parts.Quad(m.IndicatorGlyphs, center, Vector3.forward, digitSize, ApartmentMaterials.GlyphUv(ApartmentMaterials.Glyph.Dash));
                return;
            }
            parts.Quad(m.IndicatorGlyphs, center + new Vector3(0.042f * scale, 0f, 0f), Vector3.forward, new Vector2(0.044f, 0.05f) * scale,
                ApartmentMaterials.GlyphUv(ApartmentMaterials.Glyph.ArrowUp));
            parts.Quad(m.IndicatorGlyphs, center + new Vector3(-0.022f * scale, 0f, 0f), Vector3.forward, digitSize,
                ApartmentMaterials.GlyphUv(ApartmentElevatorSpec.RidingFloor));
        }

        void BuildIndicator(ApartmentParts parts, Materials m)
        {
            float x = ApartmentElevatorSpec.DoorCenterX;
            float y = ApartmentElevatorSpec.IndicatorY;
            parts.Box(m.PanelPlate, new Vector3(x, y, -D + 0.002f), new Vector3(0.25f, 0.13f, 0.004f));
            parts.Box(m.IndicatorWindow, new Vector3(x, y, -D + 0.005f), new Vector3(0.21f, 0.10f, 0.002f));
            AddFloorGlyphs(parts, m, new Vector3(x, y, -D + 0.0063f), 1f);
        }

        // ---- 扶手（GrabHandle） ----

        static void BuildHandrails(ApartmentParts parts, Materials m, Transform car)
        {
            const float radius = ApartmentElevatorSpec.HandrailRadius;
            const float y = ApartmentElevatorSpec.HandrailHeight;
            const float from = ApartmentElevatorSpec.HandrailFromZ;
            const float to = ApartmentElevatorSpec.HandrailToZ;
            foreach (int s in Sides)
            {
                float x = s * (W - ApartmentElevatorSpec.HandrailOffset);
                float length = to - from;
                GameObject rail = ApartmentParts.Object3D(car, "扶手", CarMeshes.Cylinder, new Vector3(x, y, (from + to) / 2f),
                    new Vector3(2f * radius, length / 2f, 2f * radius), Quaternion.FromToRotation(Vector3.up, Vector3.forward), m.Steel);
                rail.AddComponent<CapsuleCollider>();
                rail.AddComponent<GrabHandle>();
                // 兩端彎回牆面（同樣粗的短管），牆上有圓形的底座
                foreach (float z in new[] { from, to })
                {
                    parts.Rod(m.Steel, new Vector3(s * W, y, z), new Vector3(x, y, z), radius, 16);
                    parts.Disc(m.Steel, new Vector3(s * (W - 0.003f), y, z), Vector3.right, 0.03f, 0.006f, 20);
                }
            }
        }

        // ---- 天花板：燈板、通風口、停電燈 ----

        static void BuildCeiling(ApartmentParts parts, Materials m)
        {
            parts.Box(m.Ceiling, new Vector3(0f, H + 0.015f, 0f), new Vector3(2f * W, 0.03f, 2f * D));
            const float pw = ApartmentElevatorSpec.LightPanelWidth;
            const float pd = ApartmentElevatorSpec.LightPanelDepth;
            parts.Box(m.Diffuser, new Vector3(0f, H - 0.006f, 0f), new Vector3(pw, 0.008f, pd));
            const float frame = 0.025f;
            parts.Box(m.Steel, new Vector3(0f, H - 0.007f, -(pd + frame) / 2f), new Vector3(pw + 2f * frame, 0.014f, frame));
            parts.Box(m.Steel, new Vector3(0f, H - 0.007f, (pd + frame) / 2f), new Vector3(pw + 2f * frame, 0.014f, frame));
            parts.Box(m.Steel, new Vector3(-(pw + frame) / 2f, H - 0.007f, 0f), new Vector3(frame, 0.014f, pd));
            parts.Box(m.Steel, new Vector3((pw + frame) / 2f, H - 0.007f, 0f), new Vector3(frame, 0.014f, pd));

            // 通風口：天花板左右兩側的一排細長孔
            foreach (int s in Sides)
            {
                float x = s * (W - 0.065f);
                parts.Box(m.Steel, new Vector3(x, H - 0.001f, 0.05f), new Vector3(0.05f, 0.002f, 0.86f));
                for (int i = 0; i < 9; i++)
                    parts.Box(m.Dark, new Vector3(x, H - 0.0025f, -0.33f + i * 0.095f), new Vector3(0.014f, 0.002f, 0.07f));
            }

            // 停電燈：門上方附近的小燈具（平常不亮；受困時亮暖色的光）
            Vector3 lamp = ApartmentElevatorSpec.EmergencyLightPosition;
            parts.Box(m.Ceiling, new Vector3(lamp.x, H - 0.012f, lamp.z), new Vector3(0.17f, 0.024f, 0.075f));
            parts.Box(m.LampLens, new Vector3(lamp.x, H - 0.028f, lamp.z), new Vector3(0.162f, 0.008f, 0.067f));
        }

        // ---- 公告欄（左側壁，抽象的線條） ----

        static void BuildNotice(ApartmentParts parts, Materials m)
        {
            const float y = 1.46f;
            const float z = 0.10f;
            parts.Box(m.NoticeFrame, new Vector3(-W + 0.006f, y, z), new Vector3(0.012f, 0.37f, 0.52f));
            parts.Quad(m.NoticePaper, new Vector3(-W + 0.0125f, y, z), Vector3.right, new Vector2(0.47f, 0.33f), new Rect(0f, 0f, 1f, 1f));
        }

        // ---- 燈光、環境 ----

        ReflectionProbe BuildLighting(Transform car, ApartmentOwnedAssets owned)
        {
            Transform group = ApartmentParts.Group(car, "Lighting");
            // 主燈：天花板燈板正下方（冷白光）。受困時熄滅
            Light main = ApartmentLighting.Point(group, MainLightName, new Vector3(0f, H - 0.12f, 0f), new Color(0.97f, 0.98f, 1f), 1.4f, 3.2f, LightShadows.Soft);
            main.enabled = !stuck;
            // 停電燈：暖色、很暗。只在受困時亮
            Vector3 lamp = ApartmentElevatorSpec.EmergencyLightPosition;
            // 光源離燈具 12 公分：太近的話燈具本身會出現陰影的假影（在陰影的近裁切面以內）
            Light emergency = ApartmentLighting.Point(group, EmergencyLightName, new Vector3(lamp.x, H - 0.12f, lamp.z), new Color(1f, 0.70f, 0.42f), 0.40f, 2.8f, LightShadows.Soft);
            emergency.enabled = stuck;

            if (stuck)
                ApartmentLighting.Ambient(new Color(0.050f, 0.040f, 0.032f), new Color(0.042f, 0.034f, 0.028f), new Color(0.026f, 0.021f, 0.017f));
            else
                ApartmentLighting.Ambient(new Color(0.50f, 0.50f, 0.51f), new Color(0.42f, 0.41f, 0.40f), new Color(0.29f, 0.28f, 0.27f));
            ApartmentLighting.Fog(false, Color.black, 0f, 1f);
            ApartmentLighting.PostProcess(group, owned, stuck ? "ElevatorStuckPost" : "ElevatorPost", stuck ? 0.5f : 0.3f, stuck ? 0.22f : 0f);
            // 反射探針的範圍往門那一側多包一點（門板在前牆面後面 1–6 公分）
            return ApartmentLighting.Probe(group, "ReflectionProbe", new Vector3(0f, H / 2f, -0.03f), new Vector3(2f * W, H, 2f * D + 0.06f), Color.black);
        }

        static readonly int[] Sides = { -1, 1 };

        // ---- 材質 ----

        sealed class Materials
        {
            public Material Floor;
            public Material Sill;
            public Material Laminate;
            public Material Seam;
            public Material Steel;
            public Material PanelPlate;
            public Material Dark;
            public Material Ceiling;
            public Material Diffuser;
            public Material LampLens;
            public Material ButtonCap;
            public Material BellCap;
            public Material Glyphs;
            public Material IndicatorGlyphs;
            public Material IndicatorWindow;
            public Material NoticeFrame;
            public Material NoticePaper;

            public static Materials Create(ApartmentOwnedAssets owned, bool stuck)
            {
                var random = new System.Random(Seed);
                Texture2D hairline = ApartmentMaterials.Hairline(owned, random);
                Texture2D wood = ApartmentMaterials.WoodGrain(owned, "ElevatorWood", random, 256, 512, 11, 0.26f, 0.008f);
                Texture2D speckle = ApartmentMaterials.Speckle(owned, random);
                Texture2D glyphs = ApartmentMaterials.GlyphAtlas(owned);
                Texture2D notice = ApartmentMaterials.NoticeSheets(owned, random);
                var hairlineTiling = new Vector2(1f / 0.3f, 1f / 0.3f);
                return new Materials
                {
                    // UV 以公尺計算：tiling = 每公尺幾張貼圖
                    Floor = ApartmentMaterials.Lit(owned, "Floor", new Color(0.46f, 0.43f, 0.40f), 0.38f, 0f, speckle, new Vector2(2f, 2f)),
                    Sill = ApartmentMaterials.Lit(owned, "Sill", new Color(0.66f, 0.66f, 0.64f), 0.45f, 0.8f),
                    Laminate = ApartmentMaterials.Lit(owned, "Laminate", new Color(0.86f, 0.71f, 0.54f), 0.32f, 0f, wood, new Vector2(1f / 0.4f, 1f / 0.8f)),
                    Seam = ApartmentMaterials.Lit(owned, "Seam", new Color(0.16f, 0.14f, 0.12f), 0.2f),
                    // 髮絲紋不鏽鋼：主燈離前牆只有 0.6 m，燈的亮點會在前牆和門上變成一大塊白，所以不畫亮點，只映出反射探針拍到的燈板
                    Steel = ApartmentMaterials.NoLightHighlights(ApartmentMaterials.Lit(owned, "Steel", new Color(0.80f, 0.81f, 0.82f), 0.6f, 1f, hairline, hairlineTiling)),
                    PanelPlate = ApartmentMaterials.NoLightHighlights(ApartmentMaterials.Lit(owned, "PanelPlate", new Color(0.62f, 0.63f, 0.64f), 0.55f, 1f, hairline, hairlineTiling)),
                    Dark = ApartmentMaterials.Lit(owned, "Dark", new Color(0.04f, 0.04f, 0.045f), 0.3f),
                    Ceiling = ApartmentMaterials.Lit(owned, "Ceiling", new Color(0.88f, 0.88f, 0.86f), 0.3f),
                    Diffuser = stuck
                        ? ApartmentMaterials.Lit(owned, "DiffuserOff", new Color(0.55f, 0.55f, 0.54f), 0.55f)
                        : ApartmentMaterials.Emissive(owned, "Diffuser", new Color(1f, 0.99f, 0.97f), 1.7f),
                    LampLens = stuck
                        ? ApartmentMaterials.Emissive(owned, "EmergencyLens", new Color(1f, 0.70f, 0.40f), 2.4f)
                        : ApartmentMaterials.Lit(owned, "EmergencyLensOff", new Color(0.82f, 0.82f, 0.80f), 0.6f),
                    ButtonCap = ApartmentMaterials.Lit(owned, "ButtonCap", new Color(0.13f, 0.13f, 0.14f), 0.7f),
                    BellCap = ApartmentMaterials.Lit(owned, "BellCap", new Color(0.95f, 0.76f, 0.10f), 0.6f),
                    Glyphs = ApartmentMaterials.Cutout(owned, "Glyphs", glyphs, new Color(0.96f, 0.96f, 0.96f)),
                    // 樓層顯示：琥珀色的七段顯示器；受困時只剩一條比較暗、偏紅的橫槓
                    IndicatorGlyphs = ApartmentMaterials.Cutout(owned, "IndicatorGlyphs", glyphs, Color.black,
                        stuck ? new Color(1f, 0.25f, 0.08f) * 1.1f : new Color(1f, 0.55f, 0.12f) * 2.4f),
                    IndicatorWindow = ApartmentMaterials.Lit(owned, "IndicatorWindow", new Color(0.02f, 0.02f, 0.025f), 0.85f),
                    NoticeFrame = ApartmentMaterials.Lit(owned, "NoticeFrame", new Color(0.72f, 0.72f, 0.71f), 0.4f, 0.7f),
                    NoticePaper = ApartmentMaterials.Lit(owned, "NoticePaper", Color.white, 0.12f, 0f, notice),
                };
            }
        }
    }
}
