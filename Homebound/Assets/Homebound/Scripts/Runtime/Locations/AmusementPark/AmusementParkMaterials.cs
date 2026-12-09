using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 遊樂園的材質，集中在這裡管理。每種材質整個地點共用一份；貼圖全部用程式產生（鋪面、水泥、土、草、樹葉、樹皮、長椅的木條、
    /// 攤位的木板、鐵捲門、招牌的圖案）。小東西的顏色用兩個調色盤（霧面、亮面：<see cref="AmusementPalette"/>），不同顏色的零件合併成同一個網格。
    /// <list type="bullet">
    /// <item>天空、燈點用這個資料夾自己的兩個著色器（<see cref="SkyShaderName"/>、<see cref="LightsShaderName"/>）：prefab 上的
    /// <see cref="AmusementParkLocation"/> 引用兩個範本材質（Content/Locations/AmusementPark/），建置出來的遊戲一定帶著它們；
    /// 沒有範本時（測試直接建地點）用 <c>Shader.Find</c>（同水族館的做法）。</item>
    /// <item>沒有任何文字、標誌、品牌：招牌是燈箱上的圖案（槍和靶、可麗餅、冒熱氣的杯子、禮物盒）。</item>
    /// </list>
    /// 建出來的貼圖、材質都加進 generated，地點刪掉時一起刪掉。
    /// 注意：和其他地點一樣，材質在執行時才建立，M7 打包前要改成材質資產或加上 shader variant collection（DESIGN.md §6 U14）。
    /// </summary>
    public sealed class AmusementParkMaterials
    {
        public const string SkyShaderName = "Homebound/Amusement Sky";
        public const string LightsShaderName = "Homebound/Amusement Lights";

        // 地面、植物
        public Material Paving, PathPaving, Curb, Soil, Grass, OuterGround, Asphalt;
        public Material FoliageYellow, FoliageOrange, FoliageRed, FoliageGreen, FoliageDark, Trunk;
        // 家具、燈柱
        public Material BenchSeat, BenchWood, MetalDark, MetalWhite, LampGlass;
        // 攤位
        public Material StallWood, CounterTop, StallPanel, Shutter, Felt, Glass, Stainless, Iron, SignFace, StallGlow;
        // 觀覽車、搭乘處
        public Material WheelPaint, WheelSteel, Deck, Canopy, GondolaWindowGlow, GondolaBandUpper, GondolaBandLower, GondolaGlassOutside;
        // 車廂裡面
        public Material GondolaInterior, GondolaInteriorLower, GondolaFloor, GondolaSeat, GondolaFrame, GondolaGlass, GondolaLamp;
        // 遠景、城市
        public Material FarBuilding, FarBuildingDark, CityGround, RideSteel, ParkWall;
        // 調色盤
        public AmusementPalette Matte, Glossy;
        // 自己的著色器
        public Material Sky, Lights;

        /// <summary>不投影的材質：發光的、貼在地上的、透明的、遠景（省下每盞投影燈重畫一次的三角形）。</summary>
        public readonly HashSet<Material> NoShadow = new HashSet<Material>();

        readonly List<Object> _generated;

        AmusementParkMaterials(List<Object> generated)
        {
            _generated = generated;
        }

        public bool CastsShadows(Material m) => m != null && !NoShadow.Contains(m);

        /// <summary>兩個自己的著色器的範本材質（prefab 上的引用；沒有時是 null）。</summary>
        public struct Templates
        {
            public Material Sky;
            public Material Lights;
        }

        public static AmusementParkMaterials Create(int seed, List<Object> generated, Templates templates)
        {
            var m = new AmusementParkMaterials(generated);
            Texture2D paving = m.Track(PavingTexture(seed));
            Texture2D concrete = m.Track(ConcreteTexture(seed + 1));
            Texture2D soil = m.Track(SoilTexture(seed + 2));
            Texture2D grass = m.Track(GrassTexture(seed + 3));
            Texture2D leaves = m.Track(LeafTexture(seed + 4));
            Texture2D bark = m.Track(BarkTexture(seed + 5));
            Texture2D slats = m.Track(SlatTexture(seed + 6));
            Texture2D planks = m.Track(PlankTexture(seed + 7));
            Texture2D shutter = m.Track(ShutterTexture());
            Texture2D signs = m.Track(SignAtlas());
            Texture2D fabric = m.Track(FabricTexture(seed + 8));

            // ---- 地面 ----
            // 廣場：暖色的インターロッキング（20 × 10 公分的磚，兩色混鋪；一張 = 2 公尺）
            m.Paving = m.Lit("AmusePaving", new Color(0.66f, 0.58f, 0.52f), 0.22f, 0f, paving, 2f);
            m.PathPaving = m.Lit("AmusePathPaving", new Color(0.56f, 0.53f, 0.50f), 0.20f, 0f, paving, 2f);
            m.Curb = m.Lit("AmuseCurb", new Color(0.62f, 0.61f, 0.58f), 0.25f, 0f, concrete, 2f);
            m.Soil = m.Lit("AmuseSoil", new Color(0.20f, 0.15f, 0.11f), 0.05f, 0f, soil, 1f);
            m.Grass = m.Lit("AmuseGrass", new Color(0.22f, 0.28f, 0.14f), 0.08f, 0f, grass, 2f);
            m.OuterGround = m.Lit("AmuseOuterGround", new Color(0.10f, 0.10f, 0.10f), 0.10f, 0f, concrete, 6f);
            m.Asphalt = m.Lit("AmuseAsphalt", new Color(0.16f, 0.16f, 0.17f), 0.25f, 0f, concrete, 4f);

            // ---- 植物（秋天：銀杏的黃、櫸木的橘褐、楓的紅，加上常綠的深綠） ----
            m.FoliageYellow = m.Lit("AmuseLeavesGinkgo", new Color(0.78f, 0.62f, 0.16f), 0.12f, 0f, leaves, 1.1f);
            m.FoliageOrange = m.Lit("AmuseLeavesZelkova", new Color(0.62f, 0.34f, 0.14f), 0.12f, 0f, leaves, 1.1f);
            m.FoliageRed = m.Lit("AmuseLeavesMaple", new Color(0.58f, 0.16f, 0.10f), 0.12f, 0f, leaves, 1.0f);
            m.FoliageGreen = m.Lit("AmuseLeavesEvergreen", new Color(0.16f, 0.24f, 0.13f), 0.12f, 0f, leaves, 1.0f);
            m.FoliageDark = m.Lit("AmuseLeavesDark", new Color(0.10f, 0.16f, 0.10f), 0.10f, 0f, leaves, 0.9f);
            m.Trunk = m.Lit("AmuseTrunk", new Color(0.24f, 0.19f, 0.15f), 0.10f, 0f, bark, 1f);

            // ---- 家具、燈柱 ----
            m.BenchSeat = m.Lit("AmuseBenchSeat", new Color(0.62f, 0.45f, 0.30f), 0.30f, 0f, slats, 1f);
            m.BenchWood = m.Lit("AmuseBenchWood", new Color(0.58f, 0.42f, 0.28f), 0.30f, 0f, planks, 1f);
            m.MetalDark = m.Lit("AmuseMetalDark", new Color(0.12f, 0.13f, 0.14f), 0.45f, 0.5f);
            m.MetalWhite = m.Lit("AmuseMetalWhite", new Color(0.80f, 0.79f, 0.75f), 0.45f, 0.2f);
            m.LampGlass = m.Emissive("AmuseLampGlass", new Color(1f, 0.82f, 0.60f), 5f);

            // ---- 攤位 ----
            m.StallWood = m.Lit("AmuseStallWood", new Color(0.55f, 0.40f, 0.27f), 0.25f, 0f, planks, 1.2f);
            m.CounterTop = m.Lit("AmuseCounterTop", new Color(0.42f, 0.28f, 0.17f), 0.45f, 0f, planks, 1.2f);
            m.StallPanel = m.Lit("AmuseStallPanel", new Color(0.86f, 0.83f, 0.76f), 0.30f, 0f, concrete, 2f);
            m.Shutter = m.Lit("AmuseShutter", new Color(0.62f, 0.63f, 0.64f), 0.45f, 0.5f, shutter, 0.5f);
            m.Felt = m.Lit("AmuseFelt", new Color(0.55f, 0.07f, 0.08f), 0.05f, 0f, fabric, 0.4f);
            m.Glass = NoHighlights(m.Transparent("AmuseGlass", new Color(0.70f, 0.78f, 0.80f, 0.10f), 0.95f));
            m.Stainless = m.Lit("AmuseStainless", new Color(0.72f, 0.73f, 0.74f), 0.70f, 0.9f);
            m.Iron = m.Lit("AmuseIron", new Color(0.09f, 0.09f, 0.10f), 0.65f, 0.6f);
            // 招牌：燈箱（圖案集，整張貼滿一格；見 SignAtlas）
            m.SignFace = m.EmissiveMap("AmuseSignFace", signs, signs, 1.6f, 0.3f);
            // 攤位裡、屋簷下亮著的燈管、燈箱的邊
            m.StallGlow = m.Emissive("AmuseStallGlow", new Color(1f, 0.86f, 0.66f), 3.0f);

            // ---- 觀覽車、搭乘處 ----
            m.WheelPaint = m.Lit("AmuseWheelPaint", new Color(0.92f, 0.92f, 0.90f), 0.40f, 0.1f);
            m.WheelSteel = m.Lit("AmuseWheelSteel", new Color(0.30f, 0.31f, 0.33f), 0.45f, 0.6f);
            m.Deck = m.Lit("AmuseDeck", new Color(0.46f, 0.45f, 0.43f), 0.25f, 0f, concrete, 2f);
            m.Canopy = m.Lit("AmuseCanopy", new Color(0.30f, 0.42f, 0.55f), 0.40f, 0.3f);
            // 車廂的窗（從外面看）：裡面亮著燈，淡淡的暖色
            m.GondolaWindowGlow = m.Emissive("AmuseGondolaWindowGlow", new Color(1f, 0.74f, 0.50f), 0.32f);
            // 車廂外面的那一圈窗：上段（被頂燈照亮的天花板）比較亮、下段（椅背、坐著的人）暗
            m.GondolaBandUpper = m.Emissive("AmuseGondolaBandUpper", new Color(1f, 0.76f, 0.52f), 0.24f);
            m.GondolaBandLower = m.Emissive("AmuseGondolaBandLower", new Color(0.85f, 0.58f, 0.40f), 0.07f);
            m.GondolaGlassOutside = m.Lit("AmuseGondolaGlassOutside", new Color(0.05f, 0.06f, 0.08f), 0.92f);

            // ---- 車廂裡面（不反射環境：佈景在所有反射探針的範圍外，不然會映出預設的環境反射） ----
            m.GondolaInterior = NoReflections(m.Lit("AmuseGondolaInterior", new Color(0.84f, 0.80f, 0.70f), 0.35f));
            m.GondolaInteriorLower = NoReflections(m.Lit("AmuseGondolaInteriorLower", new Color(0.50f, 0.44f, 0.36f), 0.30f, 0f, planks, 1.2f));
            m.GondolaFloor = NoReflections(m.Lit("AmuseGondolaFloor", new Color(0.22f, 0.22f, 0.23f), 0.25f, 0f, fabric, 0.3f));
            m.GondolaSeat = NoReflections(m.Lit("AmuseGondolaSeat", new Color(0.46f, 0.12f, 0.14f), 0.25f, 0f, fabric, 0.25f));
            m.GondolaFrame = NoReflections(m.Lit("AmuseGondolaFrame", new Color(0.70f, 0.69f, 0.66f), 0.55f, 0.6f));
            // 玻璃：很淡、不反射環境；車廂裡的燈在上面留一點點高光
            m.GondolaGlass = NoHighlights(NoReflections(m.Transparent("AmuseGondolaGlass", new Color(0.75f, 0.80f, 0.82f, 0.05f), 0.92f)));
            m.GondolaLamp = m.Emissive("AmuseGondolaLamp", new Color(1f, 0.84f, 0.64f), 2.2f);

            // ---- 遠景、城市：很暗的剪影（窗的燈是燈點） ----
            m.FarBuilding = m.Lit("AmuseFarBuilding", new Color(0.075f, 0.075f, 0.095f), 0.15f);
            m.FarBuildingDark = m.Lit("AmuseFarBuildingDark", new Color(0.045f, 0.045f, 0.06f), 0.15f);
            m.CityGround = m.Lit("AmuseCityGround", new Color(0.035f, 0.035f, 0.04f), 0.10f);
            m.RideSteel = m.Lit("AmuseRideSteel", new Color(0.40f, 0.12f, 0.12f), 0.45f, 0.4f);
            // 園區裡其他房子的牆：比攤位暗（天暗了，沒有燈照到的牆）
            m.ParkWall = m.Lit("AmuseParkWall", new Color(0.30f, 0.28f, 0.26f), 0.2f, 0f, concrete, 3f);

            m.Matte = m.Palette("AmuseMatte", AmusementPalette.MatteColors, 0.22f, 0f);
            m.Glossy = m.Palette("AmuseGlossy", AmusementPalette.GlossyColors, 0.62f, 0.1f);

            m.Sky = m.FromTemplate(templates.Sky, SkyShaderName, "AmuseSky");
            m.Lights = m.FromTemplate(templates.Lights, LightsShaderName, "AmuseLights");

            foreach (Material noShadow in new[]
                     {
                         m.Paving, m.PathPaving, m.Soil, m.Grass, m.OuterGround, m.Asphalt, m.LampGlass, m.SignFace, m.StallGlow, m.Glass,
                         m.GondolaWindowGlow, m.GondolaBandUpper, m.GondolaBandLower, m.GondolaGlass, m.GondolaLamp, m.FarBuilding, m.FarBuildingDark, m.CityGround, m.Sky, m.Lights, m.Deck,
                         m.ParkWall,
                     })
                m.NoShadow.Add(noShadow);
            return m;
        }

        /// <summary>不反射環境（反射探針、預設的環境反射）。</summary>
        public static Material NoReflections(Material m)
        {
            m.SetFloat("_EnvironmentReflections", 0f);
            m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            return m;
        }

        /// <summary>不畫燈的亮點（車廂的玻璃：車廂裡的燈在玻璃上會變成像月亮一樣的一大顆亮點）。</summary>
        public static Material NoHighlights(Material m)
        {
            m.SetFloat("_SpecularHighlights", 0f);
            m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            return m;
        }

        T Track<T>(T asset) where T : Object
        {
            _generated?.Add(asset);
            return asset;
        }

        /// <summary>URP Lit。texture 的一張代表 tileMeters 公尺（UV 以公尺計算時）。</summary>
        Material Lit(string name, Color color, float smoothness, float metallic = 0f, Texture2D texture = null, float tileMeters = 1f)
        {
            var m = new Material(CarMeshes.DefaultMaterial) { name = name };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            if (texture != null)
            {
                m.SetTexture("_BaseMap", texture);
                m.SetTextureScale("_BaseMap", Vector2.one / tileMeters);
            }
            return Track(m);
        }

        /// <summary>單色發光（燈具的發光面）：底色很暗，發光色 × 強度。</summary>
        Material Emissive(string name, Color color, float intensity)
        {
            Material m = Lit(name, color * 0.2f, 0.3f);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.SetColor("_EmissionColor", color * intensity);
            return m;
        }

        /// <summary>有發光貼圖的材質（招牌）。URP Lit 的發光貼圖和底色貼圖共用 tiling。</summary>
        Material EmissiveMap(string name, Texture2D albedo, Texture2D emission, float intensity, float smoothness)
        {
            Material m = Lit(name, Color.white, smoothness, 0f, albedo, 1f);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.SetTexture("_EmissionMap", emission);
            m.SetColor("_EmissionColor", Color.white * intensity);
            return m;
        }

        /// <summary>透明（玻璃）：底色依透明度淡掉，反射保留（同 HomeStreetMaterials 的做法）。</summary>
        Material Transparent(string name, Color color, float smoothness)
        {
            Material m = Lit(name, color, smoothness);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_BlendModePreserveSpecular", 1f);
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            return m;
        }

        AmusementPalette Palette(string name, Color[] colors, float smoothness, float metallic)
        {
            Texture2D texture = Track(HomeStreetPalette.CreateTexture(name, colors));
            return new AmusementPalette(Lit(name, Color.white, smoothness, metallic, texture, 1f));
        }

        /// <summary>範本複製一份（沒有範本時用 Shader.Find 找同一個著色器），登記釋放（範本是資產，不能刪）。</summary>
        Material FromTemplate(Material template, string shaderName, string name)
        {
            Material m;
            if (template != null) m = new Material(template);
            else
            {
                Shader shader = Shader.Find(shaderName);
                if (shader == null)
                {
                    Debug.LogError($"遊樂園：找不到著色器 {shaderName}，改用預設材質（天空、燈點會畫錯）");
                    m = new Material(CarMeshes.DefaultMaterial);
                }
                else m = new Material(shader);
            }
            m.name = name;
            m.enableInstancing = true;
            return Track(m);
        }

        // ---- 程式產生的貼圖（灰階的由材質顏色上色） ----

        static Color Gray(float v) => new Color(v, v, v, 1f);
        static float Hash(int x, int y, int seed) => HomeStreetMaterials.Hash01(x, y, seed);
        static float Fbm(float u, float v, int period, int octaves, int seed) => HomeStreetMaterials.Fbm(u, v, period, octaves, seed);
        static float Noise(float x, float y, int period, int seed) => HomeStreetMaterials.ValueNoise(x, y, period, seed);
        static Texture2D NewTexture(string name, int width, int height, bool clamp = false) => HomeStreetMaterials.NewTexture(name, width, height, clamp);
        static Texture2D Finish(Texture2D tex, Color[] pixels) => HomeStreetMaterials.Finish(tex, pixels);

        /// <summary>
        /// 廣場的インターロッキング（一張 = 2 公尺：一塊 20 × 10 公分，10 塊 × 20 排，每排錯開半塊）：兩色混鋪（每塊顏色略有不同，
        /// 少數是比較深的紅磚色），磚縫是暗的細線，表面有細顆粒。
        /// </summary>
        static Texture2D PavingTexture(int seed)
        {
            const int size = 512;
            const float blockW = size / 10f, blockH = size / 20f, joint = 2.0f;
            Texture2D tex = NewTexture("AmusePaving", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int row = (int)(y / blockH);
                float inRow = y - row * blockH;
                float offset = (row % 2) * blockW / 2f;
                for (int x = 0; x < size; x++)
                {
                    float bx = Mathf.Repeat(x + offset, size);
                    int col = (int)(bx / blockW);
                    float inCol = bx - col * blockW;
                    float grain = Hash(x, y, seed + 5);
                    Color c;
                    if (inRow < joint || inCol < joint) c = Gray(0.40f + (grain - 0.5f) * 0.05f);
                    else
                    {
                        float tone = Hash(col, row, seed);
                        float val = 0.86f + tone * 0.14f + (grain - 0.5f) * 0.09f + (Fbm(x / (float)size, y / (float)size, 8, 2, seed + 9) - 0.5f) * 0.07f;
                        if (grain > 0.985f) val *= 0.78f;
                        if (inRow < joint + 1.5f || inCol < joint + 1.5f) val *= 0.9f;
                        // 少數磚是紅磚色（兩色混鋪）
                        c = tone > 0.80f ? new Color(val * 1.08f, val * 0.78f, val * 0.68f, 1f) : Gray(val);
                    }
                    p[y * size + x] = c;
                }
            }
            return Finish(tex, p);
        }

        static Texture2D ConcreteTexture(int seed)
        {
            const int size = 256;
            Texture2D tex = NewTexture("AmuseConcrete", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float mottle = Fbm((float)x / size, (float)y / size, 4, 4, seed);
                    float grain = Hash(x, y, seed + 9);
                    float val = 0.82f + mottle * 0.22f + (grain - 0.5f) * 0.1f;
                    if (grain > 0.985f) val *= 0.6f;
                    p[y * size + x] = Gray(val);
                }
            return Finish(tex, p);
        }

        static Texture2D SoilTexture(int seed)
        {
            const int size = 128;
            Texture2D tex = NewTexture("AmuseSoil", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float clump = Fbm((float)x / size, (float)y / size, 8, 3, seed);
                    float grain = Hash(x, y, seed + 3);
                    p[y * size + x] = Gray(0.7f + clump * 0.4f + (grain - 0.5f) * 0.25f);
                }
            return Finish(tex, p);
        }

        static Texture2D GrassTexture(int seed)
        {
            const int size = 256;
            Texture2D tex = NewTexture("AmuseGrass", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float clump = Fbm(u, v, 6, 3, seed);
                    float blade = Noise(u * 96f, v * 48f, 48, seed + 3);
                    float dry = Fbm(u, v, 3, 2, seed + 11);
                    float g = Mathf.Clamp01(0.55f + clump * 0.35f + (blade - 0.5f) * 0.35f + (Hash(x, y, seed + 7) - 0.5f) * 0.15f);
                    // 秋天：一塊一塊枯黃的草
                    float warm = Mathf.Clamp01((dry - 0.45f) * 3f);
                    p[y * size + x] = new Color(g * (0.9f + 0.55f * warm), g, g * (0.78f - 0.25f * warm), 1f);
                }
            return Finish(tex, p);
        }

        static Texture2D LeafTexture(int seed)
        {
            const int size = 256;
            Texture2D tex = NewTexture("AmuseLeaves", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float clump = Fbm(u, v, 8, 3, seed);
                    float leaf = Noise(u * 64f, v * 64f, 64, seed + 7);
                    float g = Mathf.Clamp01(0.45f + clump * 0.55f + (leaf - 0.5f) * 0.6f);
                    p[y * size + x] = Gray(g);
                }
            return Finish(tex, p);
        }

        static Texture2D BarkTexture(int seed)
        {
            const int size = 128;
            Texture2D tex = NewTexture("AmuseBark", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float ridge = Noise(u * 24f, v * 4f, 4, seed);
                    float val = 0.62f + ridge * 0.5f + (Hash(x, y, seed + 2) - 0.5f) * 0.12f;
                    if (ridge < 0.25f) val *= 0.7f;
                    p[y * size + x] = Gray(val);
                }
            return Finish(tex, p);
        }

        /// <summary>座墊方塊的貼圖（整張貼滿一格座位的頂面）：4 條木條、中間暗的細線（同公園的長椅）。</summary>
        static Texture2D SlatTexture(int seed)
        {
            const int size = 128;
            const int slats = 4;
            Texture2D tex = NewTexture("AmuseBenchSlats", size, size);
            var p = new Color[size * size];
            float slat = size / (float)slats;
            for (int y = 0; y < size; y++)
            {
                int k = (int)(y / slat);
                float inSlat = y - k * slat;
                for (int x = 0; x < size; x++)
                {
                    float grain = 0.86f + 0.08f * Mathf.Sin(y * 1.7f + Noise(x / 16f, y / 2f, 8, seed + k) * 6f) + (Hash(x, y, seed) - 0.5f) * 0.06f;
                    float val = grain * (0.92f + Hash(k, 0, seed + 3) * 0.12f);
                    if (inSlat < 1.6f || inSlat > slat - 1.6f) val = 0.22f;
                    else if (inSlat < 3f || inSlat > slat - 3f) val *= 0.85f;
                    p[y * size + x] = Gray(val);
                }
            }
            return Finish(tex, p);
        }

        /// <summary>木板（一張 = 1.2 公尺：直的木板每片 12 公分，木紋、板和板之間暗的縫）。攤位的牆、櫃檯用。</summary>
        static Texture2D PlankTexture(int seed)
        {
            const int size = 256;
            const int boards = 10;
            Texture2D tex = NewTexture("AmusePlanks", size, size);
            var p = new Color[size * size];
            float board = size / (float)boards;
            for (int x = 0; x < size; x++)
            {
                int k = (int)(x / board);
                float inBoard = x - k * board;
                float tone = 0.86f + Hash(k, 1, seed) * 0.16f;
                for (int y = 0; y < size; y++)
                {
                    float wave = Noise(x / 6f, y / 40f, 6, seed + k) * 4f;
                    float val = tone * (0.9f + 0.08f * Mathf.Sin(x * 0.9f + wave)) + (Hash(x, y, seed + 7) - 0.5f) * 0.05f;
                    if (inBoard < 1.3f) val = 0.30f;
                    else if (inBoard < 2.5f) val *= 0.82f;
                    p[y * size + x] = Gray(val);
                }
            }
            return Finish(tex, p);
        }

        /// <summary>鐵捲門（一張 = 0.5 公尺：5 片 10 公分高的板條）。</summary>
        static Texture2D ShutterTexture()
        {
            const int size = 128;
            const int slat = size / 5;
            Texture2D tex = NewTexture("AmuseShutterSlats", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int inSlat = y % slat;
                float val = inSlat < 2 ? 0.45f : (inSlat < slat / 2 ? 0.95f : 0.8f);
                for (int x = 0; x < size; x++) p[y * size + x] = Gray(val + (Hash(x, y, 2) - 0.5f) * 0.03f);
            }
            return Finish(tex, p);
        }

        /// <summary>布（車廂的座墊、地墊、獎品台的絨布）：細的斜紋。</summary>
        static Texture2D FabricTexture(int seed)
        {
            const int size = 64;
            Texture2D tex = NewTexture("AmuseFabric", size, size);
            var p = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float twill = ((x + y) % 4) < 2 ? 1.0f : 0.9f;
                    p[y * size + x] = Gray(twill * (0.9f + (Hash(x, y, seed) - 0.5f) * 0.1f));
                }
            return Finish(tex, p);
        }

        /// <summary>招牌圖案集裡第 index 格（0 射擊、1 可麗餅、2 熱飲、3 紀念品）的貼圖範圍。</summary>
        public static Rect SignUv(int index) => new Rect(index * 0.25f, 0f, 0.25f, 1f);

        /// <summary>
        /// 招牌的圖案集（512 × 128，四格，每格是一個燈箱的面）：只有圖形，沒有任何文字。
        /// 射擊：深紅的底、白色的同心圓靶和一把軟木塞槍的剪影；可麗餅：粉紅的底、捲成錐狀的可麗餅（鮮奶油和草莓）；
        /// 熱飲：深綠的底、冒著熱氣的杯子；紀念品：深藍的底、綁著緞帶的禮物盒。
        /// </summary>
        static Texture2D SignAtlas()
        {
            const int w = 512, h = 128, cell = 128;
            Texture2D tex = NewTexture("AmuseSignAtlas", w, h, clamp: true);
            var p = new Color[w * h];
            var cream = new Color(0.98f, 0.94f, 0.86f);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int k = x / cell;
                    float u = (x % cell + 0.5f) / cell, v = (y + 0.5f) / h;
                    Color c;
                    float rx = u - 0.5f, ry = v - 0.5f;
                    switch (k)
                    {
                        case 0:
                        {
                            c = new Color(0.62f, 0.08f, 0.10f);
                            // 靶（右上）：白、紅、白的同心圓
                            float d = Mathf.Sqrt((u - 0.66f) * (u - 0.66f) + (v - 0.58f) * (v - 0.58f));
                            if (d < 0.26f) c = cream;
                            if (d < 0.19f) c = new Color(0.80f, 0.12f, 0.12f);
                            if (d < 0.12f) c = cream;
                            if (d < 0.05f) c = new Color(0.80f, 0.12f, 0.12f);
                            // 槍（左下，往右上指）：槍身、槍托
                            float along = (u - 0.16f) * 0.8f + (v - 0.24f) * 0.6f;
                            float across = -(u - 0.16f) * 0.6f + (v - 0.24f) * 0.8f;
                            if (along > 0f && along < 0.46f && Mathf.Abs(across) < 0.028f) c = cream;
                            if (along > -0.02f && along < 0.16f && across > -0.07f && across < 0.03f) c = cream;
                            break;
                        }
                        case 1:
                        {
                            c = new Color(0.92f, 0.55f, 0.62f);
                            // 錐狀的可麗餅：下面是包裝紙的三角形，上面一團鮮奶油和兩顆草莓
                            float cone = 0.30f * Mathf.Clamp01((v - 0.12f) / 0.48f);
                            if (v > 0.12f && v < 0.60f && Mathf.Abs(rx) < cone) c = new Color(0.96f, 0.86f, 0.62f);
                            if (v > 0.12f && v < 0.60f && Mathf.Abs(rx) < cone && Mathf.Repeat(v * 14f + rx * 6f, 1f) < 0.18f) c = new Color(0.90f, 0.74f, 0.50f);
                            float cream0 = (rx * rx) / 0.09f + ((v - 0.66f) * (v - 0.66f)) / 0.018f;
                            if (cream0 < 1f) c = cream;
                            foreach (float sx in new[] { -0.12f, 0.10f })
                            {
                                float sd = (rx - sx) * (rx - sx) / 0.004f + (v - 0.72f) * (v - 0.72f) / 0.006f;
                                if (sd < 1f) c = new Color(0.86f, 0.10f, 0.14f);
                            }
                            break;
                        }
                        case 2:
                        {
                            c = new Color(0.10f, 0.32f, 0.24f);
                            // 杯子（梯形）、把手、三道熱氣
                            float half = 0.17f + (v - 0.18f) * 0.12f;
                            if (v > 0.18f && v < 0.56f && Mathf.Abs(rx) < half) c = cream;
                            float hd = Mathf.Sqrt((u - 0.74f) * (u - 0.74f) + (v - 0.38f) * (v - 0.38f));
                            if (hd < 0.09f && hd > 0.05f && u > 0.70f) c = cream;
                            for (int s = -1; s <= 1; s++)
                            {
                                float sx = 0.5f + s * 0.1f + 0.03f * Mathf.Sin(v * 28f + s);
                                if (v > 0.62f && v < 0.88f && Mathf.Abs(u - sx) < 0.018f) c = new Color(0.82f, 0.90f, 0.86f);
                            }
                            break;
                        }
                        default:
                        {
                            c = new Color(0.12f, 0.18f, 0.42f);
                            // 禮物盒、十字的緞帶、上面的蝴蝶結
                            if (Mathf.Abs(rx) < 0.24f && v > 0.16f && v < 0.60f) c = new Color(0.94f, 0.80f, 0.36f);
                            if (Mathf.Abs(rx) < 0.035f && v > 0.16f && v < 0.60f) c = new Color(0.86f, 0.16f, 0.22f);
                            if (Mathf.Abs(v - 0.40f) < 0.03f && Mathf.Abs(rx) < 0.24f) c = new Color(0.86f, 0.16f, 0.22f);
                            foreach (float sx in new[] { -0.08f, 0.08f })
                            {
                                float bd = (rx - sx) * (rx - sx) / 0.006f + (v - 0.67f) * (v - 0.67f) / 0.004f;
                                if (bd < 1f) c = new Color(0.86f, 0.16f, 0.22f);
                            }
                            break;
                        }
                    }
                    // 燈箱的邊框
                    float fu = x % cell, fv = y;
                    if (fu < 4 || fu > cell - 5 || fv < 4 || fv > h - 5) c = new Color(0.95f, 0.92f, 0.84f);
                    c.a = 1f;
                    p[y * w + x] = c;
                }
            }
            return Finish(tex, p);
        }
    }

    /// <summary>調色盤材質（8 × 8 的小貼圖，每格一個顏色；見 <see cref="HomeStreetPalette"/>）。</summary>
    public sealed class AmusementPalette
    {
        public readonly Material Material;

        public AmusementPalette(Material material)
        {
            Material = material;
        }

        public static Vector2 Uv(int index) => HomeStreetPalette.Uv(index);
        public static Vector2 Uv(MatteColor c) => Uv((int)c);
        public static Vector2 Uv(GlossyColor c) => Uv((int)c);

        /// <summary>霧面的顏色（順序同 <see cref="MatteColor"/>）。</summary>
        public static readonly Color[] MatteColors =
        {
            new Color(0.70f, 0.10f, 0.11f), // 帆布：紅
            new Color(0.93f, 0.89f, 0.80f), // 帆布：奶油白
            new Color(0.16f, 0.46f, 0.48f), // 帆布：青綠
            new Color(0.90f, 0.58f, 0.64f), // 帆布：粉紅
            new Color(0.20f, 0.30f, 0.52f), // 帆布：藍
            new Color(0.95f, 0.78f, 0.30f), // 帆布：黃
            new Color(0.25f, 0.17f, 0.11f), // 深色木頭
            new Color(0.62f, 0.48f, 0.34f), // 紙箱
            new Color(0.86f, 0.84f, 0.80f), // 白色陶瓷、杯子
            new Color(0.55f, 0.27f, 0.17f), // 素燒花盆
            new Color(0.84f, 0.84f, 0.82f), // 白色花盆
            new Color(0.95f, 0.88f, 0.70f), // 可麗餅的麵皮
            new Color(0.97f, 0.96f, 0.92f), // 鮮奶油
            new Color(0.82f, 0.08f, 0.12f), // 草莓
            new Color(0.95f, 0.82f, 0.28f), // 香蕉
            new Color(0.36f, 0.58f, 0.16f), // 奇異果
            new Color(0.16f, 0.14f, 0.36f), // 藍莓
            new Color(0.30f, 0.16f, 0.09f), // 巧克力
            new Color(0.93f, 0.80f, 0.62f), // 包裝紙：淡橘
            new Color(0.80f, 0.86f, 0.92f), // 包裝紙：淡藍
            new Color(0.09f, 0.11f, 0.10f), // 黑板
            new Color(0.16f, 0.30f, 0.20f), // 垃圾桶：深綠
            new Color(0.48f, 0.12f, 0.32f), // 花：紫紅
            new Color(0.94f, 0.80f, 0.20f), // 花：黃
            new Color(0.93f, 0.92f, 0.88f), // 花：白
            new Color(0.86f, 0.50f, 0.66f), // 花：粉紅（大波斯菊）
            new Color(0.40f, 0.26f, 0.60f), // 花：紫（三色菫）
            new Color(0.92f, 0.46f, 0.16f), // 花：橘（萬壽菊）
            new Color(0.70f, 0.62f, 0.78f), // 葉牡丹：淡紫
            new Color(0.86f, 0.88f, 0.84f), // 葉牡丹：白
            new Color(0.10f, 0.12f, 0.22f), // 衣服：深藍
            new Color(0.62f, 0.55f, 0.44f), // 衣服：米色
            new Color(0.38f, 0.38f, 0.40f), // 衣服：灰
            new Color(0.08f, 0.08f, 0.09f), // 衣服：黑
            new Color(0.82f, 0.80f, 0.76f), // 衣服：白
            new Color(0.56f, 0.38f, 0.22f), // 衣服：駝色
            new Color(0.28f, 0.32f, 0.18f), // 衣服：橄欖綠
            new Color(0.38f, 0.10f, 0.12f), // 衣服：酒紅色
            new Color(0.86f, 0.68f, 0.56f), // 皮膚
            new Color(0.10f, 0.07f, 0.06f), // 頭髮：黑
            new Color(0.30f, 0.18f, 0.10f), // 頭髮：棕
            new Color(0.88f, 0.70f, 0.72f), // 抱枕：粉紅
            new Color(0.62f, 0.76f, 0.86f), // 抱枕：淡藍
            new Color(0.94f, 0.86f, 0.58f), // 抱枕：淡黃
            new Color(0.70f, 0.82f, 0.68f), // 抱枕：淡綠
            new Color(0.16f, 0.16f, 0.17f), // 橡膠、黑色的東西
            new Color(0.36f, 0.30f, 0.26f), // 樓梯的止滑條、深色的東西
            new Color(0.96f, 0.92f, 0.82f), // 燈箱的白
            new Color(0.80f, 0.20f, 0.16f), // 紅色的小東西
            new Color(0.18f, 0.24f, 0.36f), // 屋頂：深藍灰
            new Color(0.42f, 0.24f, 0.18f), // 屋頂：紅褐
            new Color(0.72f, 0.70f, 0.66f), // 遠處的建築：淺色（燈光照到的）
            new Color(0.30f, 0.18f, 0.12f), // 咖啡
            new Color(0.12f, 0.12f, 0.13f), // 燈柱的基座
        };

        /// <summary>亮面的顏色（順序同 <see cref="GlossyColor"/>）。</summary>
        public static readonly Color[] GlossyColors =
        {
            new Color(0.93f, 0.88f, 0.76f), // 車廂：奶油色
            new Color(0.62f, 0.82f, 0.74f), // 車廂：薄荷綠
            new Color(0.94f, 0.62f, 0.52f), // 車廂：鮭魚粉
            new Color(0.56f, 0.72f, 0.88f), // 車廂：天藍
            new Color(0.95f, 0.84f, 0.46f), // 車廂：奶油黃
            new Color(0.74f, 0.66f, 0.86f), // 車廂：淡紫
            new Color(0.88f, 0.87f, 0.83f), // 白色的烤漆
            new Color(0.14f, 0.15f, 0.16f), // 黑色的烤漆
            new Color(0.72f, 0.12f, 0.12f), // 紅色的烤漆
            new Color(0.15f, 0.30f, 0.56f), // 藍色的烤漆
            new Color(0.78f, 0.79f, 0.80f), // 鍍鉻
            new Color(0.32f, 0.20f, 0.12f), // 槍托的木頭（亮漆）
            new Color(0.10f, 0.10f, 0.11f), // 槍管（黑）
            new Color(0.86f, 0.70f, 0.40f), // 軟木塞
            new Color(0.95f, 0.40f, 0.36f), // 擺飾：珊瑚紅
            new Color(0.30f, 0.66f, 0.70f), // 擺飾：青
            new Color(0.96f, 0.80f, 0.30f), // 擺飾：金黃
            new Color(0.56f, 0.42f, 0.78f), // 擺飾：紫
            new Color(0.88f, 0.90f, 0.92f), // 擺飾：白（像玻璃）
            new Color(0.26f, 0.46f, 0.30f), // 擺飾：綠
            new Color(0.84f, 0.62f, 0.66f), // 馬克杯：粉
            new Color(0.38f, 0.52f, 0.70f), // 馬克杯：藍
            new Color(0.80f, 0.70f, 0.30f), // 黃銅
            new Color(0.94f, 0.94f, 0.92f), // 白色塑膠（盒子、容器）
            new Color(0.60f, 0.78f, 0.86f), // 透明容器裡的水
            new Color(0.06f, 0.06f, 0.07f), // 鐵板（黑）
            new Color(0.84f, 0.30f, 0.30f), // 紅色的塑膠
            new Color(0.32f, 0.62f, 0.36f), // 綠色的塑膠
        };
    }

    /// <summary>霧面調色盤的顏色（<see cref="AmusementPalette.MatteColors"/>）。</summary>
    public enum MatteColor
    {
        AwningRed, AwningCream, AwningTeal, AwningPink, AwningBlue, AwningYellow, WoodDark, Cardboard, Ceramic, Terracotta, PotWhite,
        CrepeBatter, WhippedCream, Strawberry, Banana, Kiwi, Blueberry, Chocolate, WrapOrange, WrapBlue, Chalkboard, BinGreen,
        FlowerMagenta, FlowerYellow, FlowerWhite, FlowerPink, FlowerViolet, FlowerOrange, KalePurple, KaleWhite,
        ClothNavy, ClothBeige, ClothGray, ClothBlack, ClothWhite, ClothCamel, ClothOlive, ClothWine, Skin, HairBlack, HairBrown,
        CushionPink, CushionBlue, CushionYellow, CushionGreen, Rubber, StairNosing, LightboxWhite, SmallRed, RoofBlueGray, RoofRedBrown,
        FacadeLit, Coffee, PoleBase,
    }

    /// <summary>亮面調色盤的顏色（<see cref="AmusementPalette.GlossyColors"/>）。</summary>
    public enum GlossyColor
    {
        GondolaCream, GondolaMint, GondolaSalmon, GondolaSky, GondolaButter, GondolaLavender, PaintWhite, PaintBlack, PaintRed, PaintBlue,
        Chrome, GunStock, GunBarrel, Cork, OrnamentCoral, OrnamentTeal, OrnamentGold, OrnamentViolet, OrnamentClear, OrnamentGreen,
        MugPink, MugBlue, Brass, PlasticWhite, Water, GriddleBlack, PlasticRed, PlasticGreen,
    }
}
