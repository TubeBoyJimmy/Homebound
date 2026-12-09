using UnityEngine;
using UnityEngine.Rendering;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 水族館的材質，集中在這裡管理。
    /// <list type="bullet">
    /// <item>展示廳（牆、地板、長椅、玻璃、小燈）：用公寓地點的工具從 URP Lit 複製（<see cref="ApartmentMaterials"/>）。</item>
    /// <item>水槽裡的東西（魚、水母、沙地和岩石、光束、水面、地上的水波光影）：用這個資料夾自己的四個著色器
    /// （<see cref="FishShaderName"/> 等）。prefab 上的 <see cref="AquariumLocation"/> 引用四個範本材質（Content/Locations/Aquarium/ 底下），
    /// 建置出來的遊戲一定帶著這四個著色器；這裡用範本複製一份來改（只登記複本，範本是資產，不能刪）。
    /// 沒有範本時（測試直接建地點）用 <c>Shader.Find</c> 找同一個著色器。</item>
    /// <item>程式畫的貼圖：水波光影（Voronoi 的亮紋，可以無縫重複）、解說牌（魚的剪影，沒有任何文字）、水母水槽的背景（上淺下深的漸層）。</item>
    /// </list>
    /// 建出來的材質、貼圖都登記到 <see cref="ApartmentOwnedAssets"/>，地點刪掉時一起釋放。
    /// </summary>
    public sealed class AquariumMaterials
    {
        public const string FishShaderName = "Homebound/Aquarium Fish";
        public const string JellyShaderName = "Homebound/Aquarium Jelly";
        public const string UnderwaterShaderName = "Homebound/Aquarium Underwater";
        public const string GlowShaderName = "Homebound/Aquarium Glow";

        // ---- 水的樣子（水槽裡的著色器共用；顏色是畫面上看到的顏色，設定時 Unity 會換成線性） ----
        // 第二版（2026-12-09）：水槽是整個廳的主光源，水的顏色整體亮一截（坐在約會長椅往前看，畫面平均亮度從 37 提高到目標的 55–110），
        // 上下的漸層保留（深處還是暗藍、靠水面是明亮的青色），看起來有深度。

        /// <summary>水裡從水面照下來的光（偏青的白）。</summary>
        public static readonly Color WaterLight = new Color(0.82f, 0.95f, 1.00f);
        /// <summary>水裡的環境光（各方向散射來的藍綠色）。</summary>
        public static readonly Color WaterAmbient = new Color(0.13f, 0.25f, 0.32f);
        /// <summary>水槽深處（沙地附近）的水色，和靠近水面的水色：遠的東西會混進這兩個顏色之間的漸層。</summary>
        public static readonly Color WaterDeep = new Color(0.045f, 0.17f, 0.33f);
        public static readonly Color WaterShallow = new Color(0.22f, 0.64f, 0.78f);
        /// <summary>入口通道、小魚缸的走廊天花板的自發光（很淡的藍）。</summary>
        public static readonly Color PassageCeilingGlow = new Color(0.022f, 0.036f, 0.055f);
        /// <summary>水的濁度（每公尺）：在水裡看 7 公尺遠（後壁），1 − e^(−0.28 × 7) ≈ 86% 是水的顏色；3 公尺遠（大動物游的前半圈）約 57%。</summary>
        public const float WaterFogDensity = 0.28f;
        /// <summary>最深處的亮度（水面是 1）。第二版從 0.35 提高：沙地和岩石不會沉到黑。</summary>
        public const float WaterDeepLight = 0.6f;
        /// <summary>水裡的光從哪裡來（往光源的方向）：上方、稍微偏觀眾這一側。</summary>
        public static readonly Vector4 WaterLightDirection = new Vector4(0.15f, 1.0f, -0.30f, 0f);

        // 大水槽廳
        public Material Floor, Wall, TankWall, Ceiling, Trim, Baseboard, Duct;
        // 水母廳（比大水槽廳暗、帶一點紫）
        public Material JellyFloor, JellyWall, JellyStar;
        // 長凳
        public Material BenchWood, BenchFabric, BenchToe;
        // 水母的水槽、壓克力
        public Material ColumnBase, JellyGlass, Acrylic, JellyWater, JellyTankSide, JellyTopLight;
        // 小燈、解說牌、入口外面（很暗）
        public Material FootLight, Downlight, Fixture, SpotLens, InfoPanel, CorridorWall, CorridorFloor, CorridorGlow;
        // 入口通道、小魚缸的走廊（暗，但不是黑：深藍灰的牆、地磚、天花板，被崁燈、水波光照得出形狀）
        public Material PassageWall, PassageFloor, PassageCeiling, ReefTankSide;
        // 入口通道的水波光（比大水槽廳的亮：通道沒有大水槽的光，靠它和腳邊的導引燈把人帶進去）
        public Material CorridorCeilingCaustics, CorridorWallCaustics;
        // 紀念品店（關著的門、空白的門牌）
        public Material ShopDoor, ShopSign;
        // 小魚缸：發光的背板、上緣的燈、缸裡的沙地和岩石（水下的著色器）、小魚（魚的著色器）
        public Material ReefWater, ReefTopLight, ReefUnderwater, ReefFish;
        // 水槽裡（自己的著色器）
        public Material Underwater, School, Jelly, GodRays, FloorCaustics, WaterSurface;
        public Material[] Sharks, Rays, Turtles;
        // 夢幻感的光（水的光的著色器）：水槽的光的 cookie（畫到 RenderTexture）、天花板的水波光、漂浮的光點、窗口落下的光柱
        public Material CausticCookie, CeilingCaustics, WallCaustics, Motes, HallBeams;
        // 貼圖
        public Texture2D Caustics, Silhouettes, JellyBackdrop, ReefBackdrop;

        /// <summary>四個著色器的範本材質（prefab 上的引用；沒有時是 null）。</summary>
        public struct Templates
        {
            public Material Fish;
            public Material Jelly;
            public Material Underwater;
            public Material Glow;
        }

        public static AquariumMaterials Create(ApartmentOwnedAssets owned, System.Random random, Templates templates)
        {
            Texture2D tiles = ApartmentMaterials.Tiles(owned, random);
            Texture2D plaster = ApartmentMaterials.Wallpaper(owned, random);
            Texture2D fabric = ApartmentMaterials.Fabric(owned, random);
            Texture2D wood = ApartmentMaterials.WoodGrain(owned, "AquariumBenchGrain", random, 256, 256, 7, 0.55f);

            var m = new AquariumMaterials
            {
                Caustics = CausticTexture(owned, random),
                Silhouettes = SilhouetteTexture(owned),
                JellyBackdrop = BackdropGradient(owned),
                ReefBackdrop = ReefGradient(owned),
            };

            // 展示廳：暗色、低反光；地板是有一點光澤的深色地磚（映出水槽的藍光，反射探針只在建好時拍一次）。
            // 第二版：牆、天花板比第一版亮（還是深藍灰、很暗，反射率 2–4%）：第一版的反射率不到 1%，比黑漆還黑，從入口看進去有一大片純黑
            m.Floor = ApartmentMaterials.Lit(owned, "AquariumFloor", new Color(0.12f, 0.13f, 0.15f), 0.55f, 0f, tiles, new Vector2(1f / 0.6f, 1f / 0.6f));
            m.Wall = ApartmentMaterials.Lit(owned, "AquariumWall", new Color(0.17f, 0.20f, 0.25f), 0.10f, 0f, plaster, new Vector2(2f, 2f));
            m.TankWall = ApartmentMaterials.Lit(owned, "AquariumTankWall", new Color(0.15f, 0.17f, 0.21f), 0.20f, 0f, plaster, new Vector2(2f, 2f));
            m.Ceiling = NoReflections(ApartmentMaterials.Lit(owned, "AquariumCeiling", new Color(0.16f, 0.17f, 0.20f), 0.05f));
            // 窗框、門框、踢腳板到處都有（反射探針只蓋大水槽廳）：不反射環境，不然入口通道、水母廳裡的會映出一片灰白
            m.Trim = NoReflections(ApartmentMaterials.Lit(owned, "AquariumTrim", new Color(0.10f, 0.11f, 0.12f), 0.50f, 0.6f));
            m.Baseboard = NoReflections(ApartmentMaterials.Lit(owned, "AquariumBaseboard", new Color(0.04f, 0.045f, 0.05f), 0.30f));
            m.Duct = ApartmentMaterials.Lit(owned, "AquariumCeilingDuct", new Color(0.05f, 0.055f, 0.06f), 0.25f, 0.3f);
            // 水母廳：比大水槽廳暗一點、帶一點紫（反射探針的範圍外：不反射環境）
            m.JellyFloor = NoReflections(ApartmentMaterials.Lit(owned, "AquariumJellyHallFloor", new Color(0.13f, 0.12f, 0.16f), 0.35f, 0f, tiles, new Vector2(1f / 0.6f, 1f / 0.6f)));
            m.JellyWall = NoReflections(ApartmentMaterials.Lit(owned, "AquariumJellyHallWall", new Color(0.16f, 0.14f, 0.22f), 0.10f, 0f, plaster, new Vector2(2f, 2f)));
            // 入口通道、小魚缸的走廊：和大水槽廳的牆差不多深（反射率 2–4%），不是入口外面那種近黑色
            m.PassageWall = NoReflections(ApartmentMaterials.Lit(owned, "AquariumPassageWall", new Color(0.24f, 0.26f, 0.32f), 0.10f, 0f, plaster, new Vector2(2f, 2f)));
            m.PassageFloor = NoReflections(ApartmentMaterials.Lit(owned, "AquariumPassageFloor", new Color(0.19f, 0.19f, 0.21f), 0.30f, 0f, tiles, new Vector2(1f / 0.6f, 1f / 0.6f)));
            // 通道的天花板：很淡的藍色自發光（像在水面下；天花板朝下，只吃得到很弱的環境光，不發光的話水波光的亮紋之間是一片黑）
            m.PassageCeiling = NoReflections(ApartmentMaterials.Lit(owned, "AquariumPassageCeiling", new Color(0.22f, 0.24f, 0.29f), 0.05f));
            m.PassageCeiling.EnableKeyword("_EMISSION");
            m.PassageCeiling.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.PassageCeiling.SetColor("_EmissionColor", PassageCeilingGlow);
            m.JellyStar = ApartmentMaterials.Emissive(owned, "AquariumJellyHallStar", new Color(0.80f, 0.70f, 1.00f), 1.1f, baseColor: Color.black);

            m.BenchWood = ApartmentMaterials.Lit(owned, "AquariumBenchWood", new Color(0.32f, 0.23f, 0.16f), 0.40f, 0f, wood, new Vector2(2f, 2f));
            m.BenchFabric = ApartmentMaterials.Lit(owned, "AquariumBenchFabric", new Color(0.17f, 0.28f, 0.35f), 0.15f, 0f, fabric, new Vector2(10f, 10f));
            m.BenchToe = ApartmentMaterials.Lit(owned, "AquariumBenchToe", new Color(0.05f, 0.05f, 0.055f), 0.30f);

            m.ColumnBase = ApartmentMaterials.Lit(owned, "AquariumColumnBase", new Color(0.08f, 0.085f, 0.095f), 0.45f, 0.3f);
            // 玻璃、壓克力不反射環境、不畫燈的亮點（展示廳的燈在上面的亮點會擋住水槽裡面；同咖啡廳的窗）
            m.JellyGlass = ApartmentMaterials.Glass(owned, "AquariumJellyGlass", new Color(0.04f, 0.06f, 0.08f, 0.08f), 0.95f, reflectEnvironment: false, lightHighlights: false);
            m.Acrylic = ApartmentMaterials.Glass(owned, "AquariumAcrylic", new Color(0.03f, 0.07f, 0.08f, 0.06f), 0.96f, reflectEnvironment: false, lightHighlights: false);
            // 牆面水槽在反射探針的範圍外：水槽裡面的東西都不反射環境（不然會映出預設的環境反射，一片灰白）
            // 水母的水槽帶一點紫（點綴）：背板的漸層見 BackdropGradient
            m.JellyWater = NoReflections(ApartmentMaterials.Emissive(owned, "AquariumJellyWater", Color.white, 1.0f, m.JellyBackdrop, Vector2.one, Color.black));
            m.JellyTankSide = NoReflections(ApartmentMaterials.Emissive(owned, "AquariumJellyTankSide", new Color(0.09f, 0.07f, 0.22f), 0.6f, baseColor: Color.black));
            m.JellyTopLight = NoReflections(ApartmentMaterials.Emissive(owned, "AquariumJellyTopLight", new Color(0.84f, 0.78f, 1.0f), 0.95f, baseColor: Color.black));

            // 腳邊的導引燈（很淡的暖色，和水的藍對比）、天花板的小崁燈、補光燈的燈具
            m.FootLight = ApartmentMaterials.Emissive(owned, "AquariumFootLight", new Color(1.00f, 0.80f, 0.58f), 0.85f, baseColor: Color.black);
            m.Downlight = ApartmentMaterials.Emissive(owned, "AquariumDownlight", new Color(1.00f, 0.86f, 0.66f), 1.4f, baseColor: Color.black);
            m.Fixture = NoReflections(ApartmentMaterials.Lit(owned, "AquariumFixture", new Color(0.05f, 0.05f, 0.055f), 0.40f, 0.5f));
            m.SpotLens = ApartmentMaterials.Emissive(owned, "AquariumSpotLens", new Color(1.00f, 0.86f, 0.70f), 2.2f, baseColor: Color.black);
            // 解說牌：背光的魚的剪影（沒有文字），亮度不高
            m.InfoPanel = ApartmentMaterials.Emissive(owned, "AquariumInfoPanel", Color.white, 0.42f, m.Silhouettes, Vector2.one, new Color(0.15f, 0.15f, 0.15f));
            // 走廊在反射探針的範圍外：不反射環境（不然會映出預設的環境反射，從廳裡看出去是一片灰白）
            m.CorridorWall = NoReflections(ApartmentMaterials.Lit(owned, "AquariumCorridorWall", new Color(0.055f, 0.065f, 0.085f), 0.10f, 0f, plaster, new Vector2(2f, 2f)));
            m.CorridorFloor = NoReflections(ApartmentMaterials.Lit(owned, "AquariumCorridorFloor", new Color(0.09f, 0.095f, 0.11f), 0.20f, 0f, tiles, new Vector2(1f / 0.6f, 1f / 0.6f)));
            m.CorridorGlow = NoReflections(ApartmentMaterials.Emissive(owned, "AquariumCorridorGlow", new Color(0.10f, 0.20f, 0.40f), 0.22f, baseColor: Color.black));
            // 紀念品店：深色木頭的雙開門（關著）、空白的門牌（比牆淺一點的灰，沒有任何文字或圖形）
            m.ShopDoor = NoReflections(ApartmentMaterials.Lit(owned, "AquariumShopDoor", new Color(0.20f, 0.15f, 0.11f), 0.30f, 0f, wood, new Vector2(1f, 3f)));
            m.ShopSign = NoReflections(ApartmentMaterials.Lit(owned, "AquariumShopSignBlank", new Color(0.22f, 0.24f, 0.27f), 0.25f));
            // 小魚缸：發光的背板（上淺下深的青藍）、上緣一條燈
            m.ReefWater = NoReflections(ApartmentMaterials.Emissive(owned, "AquariumReefWater", Color.white, 1.0f, m.ReefBackdrop, Vector2.one, Color.black));
            m.ReefTopLight = NoReflections(ApartmentMaterials.Emissive(owned, "AquariumReefTopLight", new Color(0.85f, 0.95f, 1.0f), 1.1f, baseColor: Color.black));
            m.ReefTankSide = NoReflections(ApartmentMaterials.Emissive(owned, "AquariumReefTankSide", new Color(0.04f, 0.15f, 0.19f), 0.6f, baseColor: Color.black));

            // 水槽裡：自己的著色器
            m.Underwater = FromTemplate(owned, templates.Underwater, UnderwaterShaderName, "AquariumUnderwater");
            ApplyWater(m.Underwater, m.Caustics);
            m.Underwater.SetFloat("_CausticStrength", 1.5f);

            m.School = Fish(owned, templates.Fish, "AquariumSardines", m.Caustics, mode: 1, phase: 0f, frequency: 9f, amplitude: 0.016f, wave: 4.5f,
                specular: 0.9f, specularPower: 18f, caustic: 0.5f);
            m.Sharks = new Material[AquariumSpec.AnimalCount(AquariumSpec.SharkId)];
            for (int i = 0; i < m.Sharks.Length; i++)
                m.Sharks[i] = Fish(owned, templates.Fish, "AquariumShark" + (i + 1), m.Caustics, mode: 0, phase: 1.7f * i, frequency: 2.6f, amplitude: 0.09f,
                    wave: 3.6f, specular: 0.12f, specularPower: 20f, caustic: 0.7f);
            m.Rays = new Material[AquariumSpec.AnimalCount(AquariumSpec.RayId)];
            for (int i = 0; i < m.Rays.Length; i++)
            {
                m.Rays[i] = Fish(owned, templates.Fish, "AquariumRay" + (i + 1), m.Caustics, mode: 2, phase: 2.3f * i, frequency: 1.5f + 0.2f * i, amplitude: 0.17f,
                    wave: 3.0f, specular: 0.08f, specularPower: 16f, caustic: 0.9f);
                m.Rays[i].SetFloat("_HalfSpan", AquariumSpec.RayDiscWidth / 2f);
            }
            m.Turtles = new Material[AquariumSpec.AnimalCount(AquariumSpec.TurtleId)];
            for (int i = 0; i < m.Turtles.Length; i++)
            {
                m.Turtles[i] = Fish(owned, templates.Fish, "AquariumTurtle" + (i + 1), m.Caustics, mode: 3, phase: 0.4f + 1.9f * i, frequency: 1.25f - 0.1f * i, amplitude: 0f,
                    wave: 0f, specular: 0.25f, specularPower: 24f, caustic: 0.9f);
                m.Turtles[i].SetFloat("_FlipperStroke", 0.55f);
            }

            // 小魚缸的小魚：魚群的算法，材質的中心固定在 0（每一群的中心在網格的 uv2）、形狀固定（往牆裡的半徑縮小）。
            // 魚缸在東牆上（水往 +X），水的霧照「整段視線都在水裡」算（_WaterPlaneZ 設得很遠），濁度調低；上下的亮度照小魚缸的高度
            m.ReefFish = Fish(owned, templates.Fish, "AquariumReefFish", m.Caustics, mode: 1, phase: 0f, frequency: 13f, amplitude: 0.006f, wave: 5.0f,
                specular: 0.7f, specularPower: 18f, caustic: 0.35f);
            SetReefWater(m.ReefFish);
            m.ReefFish.SetVector("_SchoolCenter", Vector4.zero);
            m.ReefFish.SetVector("_SchoolCenterPrev", Vector4.zero);
            var reefShape = new Vector4(AquariumFishMeshes.ReefShapeX, 1f, 1f, 0f);
            m.ReefFish.SetVector("_SchoolShape", reefShape);
            m.ReefFish.SetVector("_SchoolShapePrev", reefShape);
            m.ReefUnderwater = FromTemplate(owned, templates.Underwater, UnderwaterShaderName, "AquariumReefUnderwater");
            ApplyWater(m.ReefUnderwater, m.Caustics);
            SetReefWater(m.ReefUnderwater);
            m.ReefUnderwater.SetFloat("_CausticStrength", 1.2f);
            m.ReefUnderwater.SetFloat("_CausticScale", 2.4f);

            m.Jelly = FromTemplate(owned, templates.Jelly, JellyShaderName, "AquariumJellyfish");
            // 淡淡的藕紫色（水母水槽是紫色的點綴）
            m.Jelly.SetColor("_BaseColor", new Color(0.86f, 0.80f, 1.00f));
            m.Jelly.SetFloat("_Brightness", 1.1f);
            m.Jelly.SetFloat("_PulseRate", 2.1f);
            m.Jelly.SetFloat("_PulseDepth", 0.15f);
            m.Jelly.SetFloat("_BobAmplitude", 0.03f);
            m.Jelly.SetFloat("_DriftAmplitude", AquariumSpec.JellyDriftAmplitude);
            m.Jelly.SetFloat("_DriftRate", 2f * Mathf.PI / AquariumSpec.JellyDriftPeriod);

            // 水槽裡的光束、水面：第二版亮一截（上方透下來的光）
            m.GodRays = Glow(owned, templates.Glow, "AquariumLightShafts", m.Caustics, 0, new Color(0.27f, 0.48f, 0.55f));
            m.WaterSurface = Glow(owned, templates.Glow, "AquariumWaterSurface", m.Caustics, 2, new Color(0.26f, 0.50f, 0.60f));
            m.WaterSurface.SetFloat("_CausticScale", 0.75f);
            m.FloorCaustics = Glow(owned, templates.Glow, "AquariumFloorRipples", m.Caustics, 1, new Color(0.16f, 0.32f, 0.42f));
            m.FloorCaustics.SetFloat("_CausticScale", 0.42f);
            // 地上的水波光在壓克力（3000）之後畫：它在展示廳這一側
            m.FloorCaustics.renderQueue = (int)RenderQueue.Transparent + 10;

            // 夢幻感的光（AquariumDreamLights、AquariumLightMotion）
            m.CausticCookie = Glow(owned, templates.Glow, "AquariumCausticCookieDraw", m.Caustics, 3, Color.white);
            m.CausticCookie.SetFloat("_CausticScale", AquariumLighting.CausticCookieTiles);
            m.CausticCookie.SetFloat("_CookieFloor", AquariumLighting.CausticCookieFloor);
            m.CausticCookie.SetFloat("_CookieGain", AquariumLighting.CausticCookieGain);
            m.CeilingCaustics = Glow(owned, templates.Glow, "AquariumCeilingRipples", m.Caustics, 1, new Color(0.07f, 0.15f, 0.20f));
            m.CeilingCaustics.SetFloat("_CausticScale", 0.38f);
            m.CeilingCaustics.renderQueue = (int)RenderQueue.Transparent + 10;
            m.WallCaustics = Glow(owned, templates.Glow, "AquariumWallRipples", m.Caustics, 1, new Color(0.06f, 0.13f, 0.17f));
            m.WallCaustics.SetFloat("_CausticScale", 0.42f);
            m.WallCaustics.renderQueue = (int)RenderQueue.Transparent + 10;
            m.CorridorCeilingCaustics = Glow(owned, templates.Glow, "AquariumCorridorCeilingRipples", m.Caustics, 1, new Color(0.15f, 0.30f, 0.40f));
            m.CorridorCeilingCaustics.SetFloat("_CausticScale", 0.55f);
            m.CorridorCeilingCaustics.renderQueue = (int)RenderQueue.Transparent + 10;
            m.CorridorWallCaustics = Glow(owned, templates.Glow, "AquariumCorridorWallRipples", m.Caustics, 1, new Color(0.11f, 0.23f, 0.31f));
            m.CorridorWallCaustics.SetFloat("_CausticScale", 0.55f);
            m.CorridorWallCaustics.renderQueue = (int)RenderQueue.Transparent + 10;
            m.Motes = Glow(owned, templates.Glow, "AquariumFloatingMotes", m.Caustics, 4, new Color(0.62f, 0.86f, 1.00f));
            m.Motes.SetFloat("_Sway", 0.30f);
            m.Motes.SetFloat("_Twinkle", 0.45f);
            m.Motes.renderQueue = (int)RenderQueue.Transparent + 12;
            m.HallBeams = Glow(owned, templates.Glow, "AquariumHallBeams", m.Caustics, 5, new Color(0.09f, 0.18f, 0.22f));
            m.HallBeams.SetFloat("_Twinkle", 0.25f);
            m.HallBeams.renderQueue = (int)RenderQueue.Transparent + 11;
            return m;
        }

        /// <summary>不反射環境（反射探針、預設的環境反射）：反射探針的範圍外的東西用（走廊、天花板）。</summary>
        public static Material NoReflections(Material m)
        {
            m.SetFloat("_EnvironmentReflections", 0f);
            m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            return m;
        }

        /// <summary>範本複製一份（沒有範本時用 Shader.Find 找同一個著色器），登記給 OwnedAssets。</summary>
        static Material FromTemplate(ApartmentOwnedAssets owned, Material template, string shaderName, string name)
        {
            Material m;
            if (template != null)
            {
                m = new Material(template);
            }
            else
            {
                Shader shader = Shader.Find(shaderName);
                if (shader == null)
                {
                    Debug.LogError($"水族館：找不到著色器 {shaderName}，改用預設材質（魚和水會畫錯）");
                    m = new Material(CarMeshes.DefaultMaterial);
                }
                else
                {
                    m = new Material(shader);
                }
            }
            m.name = name;
            m.enableInstancing = true;
            return owned.Add(m);
        }

        /// <summary>水槽裡的著色器共用的水的設定（水的顏色、霧、光、水波光影的貼圖、水從哪裡開始）。</summary>
        public static void ApplyWater(Material m, Texture2D caustics)
        {
            m.SetTexture("_CausticTex", caustics);
            m.SetVector("_LightDir", WaterLightDirection);
            m.SetColor("_LightColor", WaterLight);
            m.SetColor("_AmbientColor", WaterAmbient);
            m.SetColor("_DeepColor", WaterDeep);
            m.SetColor("_ShallowColor", WaterShallow);
            m.SetFloat("_WaterPlaneZ", AquariumSpec.WaterFrontZ);
            m.SetFloat("_WaterFloorY", AquariumSpec.TankFloorY);
            m.SetFloat("_WaterSurfaceY", AquariumSpec.WaterSurfaceY);
            m.SetFloat("_FogDensity", WaterFogDensity);
            m.SetFloat("_DeepLight", WaterDeepLight);
        }

        /// <summary>小魚缸的水：水從哪裡開始設得很遠（整段視線都算在水裡；魚缸在東牆上、不是 z 的平面）、濁度低、上下的亮度照魚缸的高度。</summary>
        static void SetReefWater(Material m)
        {
            m.SetFloat("_WaterPlaneZ", -1000f);
            m.SetFloat("_FogDensity", 0.10f);
            m.SetFloat("_WaterFloorY", AquariumSpec.ReefTankBottom);
            m.SetFloat("_WaterSurfaceY", AquariumSpec.ReefTankTop + 0.15f);
            m.SetFloat("_DeepLight", 0.80f);
            m.SetColor("_DeepColor", new Color(0.10f, 0.32f, 0.42f));
            m.SetColor("_ShallowColor", new Color(0.30f, 0.70f, 0.78f));
        }

        static Material Fish(ApartmentOwnedAssets owned, Material template, string name, Texture2D caustics, int mode, float phase, float frequency,
            float amplitude, float wave, float specular, float specularPower, float caustic)
        {
            Material m = FromTemplate(owned, template, FishShaderName, name);
            ApplyWater(m, caustics);
            m.SetFloat("_Mode", mode);
            m.SetFloat("_Phase", phase);
            m.SetFloat("_SwimFrequency", frequency);
            m.SetFloat("_SwimAmplitude", amplitude);
            m.SetFloat("_SwimWave", wave);
            m.SetFloat("_Specular", specular);
            m.SetFloat("_SpecularPower", specularPower);
            m.SetFloat("_CausticStrength", caustic);
            m.SetFloat("_Rim", 0.35f);
            return m;
        }

        static Material Glow(ApartmentOwnedAssets owned, Material template, string name, Texture2D caustics, int mode, Color color)
        {
            Material m = FromTemplate(owned, template, GlowShaderName, name);
            m.SetTexture("_CausticTex", caustics);
            m.SetFloat("_Mode", mode);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_WaterPlaneZ", AquariumSpec.WaterFrontZ);
            m.SetFloat("_FogDensity", WaterFogDensity);
            return m;
        }

        // ---- 程式畫的貼圖 ----

        static Texture2D NewTexture(ApartmentOwnedAssets owned, string name, int width, int height, bool linear, TextureWrapMode wrap)
        {
            return owned.Add(new Texture2D(width, height, TextureFormat.RGBA32, true, linear)
            {
                name = name,
                wrapMode = wrap,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4,
            });
        }

        static float Smooth(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// 水波光影（灰階、線性、可以無縫重複）：Voronoi（每格一個亂數點，格子會繞回來）的「第二近 − 最近」很小的地方是亮紋，
        /// 外面再一圈比較淡的光暈。取樣的位置先用整數頻率的正弦扭一下（還是可以無縫重複），亮紋才是彎的、不像龜裂的泥地；
        /// 亮紋的粗細也跟著位置變。著色器拿它兩種大小、往兩個方向移動，取比較暗的那一個，亮紋就會一直變形。
        /// </summary>
        public static Texture2D CausticTexture(ApartmentOwnedAssets owned, System.Random random)
        {
            const int size = 256;
            const int cells = 5;
            var points = new Vector2[cells * cells];
            for (int j = 0; j < cells; j++)
                for (int i = 0; i < cells; i++)
                    points[j * cells + i] = new Vector2((i + 0.1f + 0.8f * (float)random.NextDouble()) / cells, (j + 0.1f + 0.8f * (float)random.NextDouble()) / cells);
            float p1 = (float)random.NextDouble(), p2 = (float)random.NextDouble(), p3 = (float)random.NextDouble(), p4 = (float)random.NextDouble();
            const float tau = 2f * Mathf.PI;
            Texture2D tex = NewTexture(owned, "AquariumCaustics", size, size, linear: true, TextureWrapMode.Repeat);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);
                    // 扭曲（整數頻率，週期 1：還是可以無縫重複）
                    var warp = new Vector2(
                        0.040f * Mathf.Sin(tau * (2f * p.y + p1)) + 0.020f * Mathf.Sin(tau * (3f * p.x + 5f * p.y + p2)),
                        0.040f * Mathf.Sin(tau * (2f * p.x + p3)) + 0.020f * Mathf.Sin(tau * (4f * p.x - 3f * p.y + p4)));
                    Vector2 q0 = p + warp;
                    int ci = Mathf.FloorToInt(q0.x * cells), cj = Mathf.FloorToInt(q0.y * cells);
                    float f1 = 9f, f2 = 9f;
                    for (int dj = -1; dj <= 1; dj++)
                    {
                        for (int di = -1; di <= 1; di++)
                        {
                            int ii = ci + di, jj = cj + dj;
                            int wi = ((ii % cells) + cells) % cells, wj = ((jj % cells) + cells) % cells;
                            Vector2 q = points[wj * cells + wi] + new Vector2((ii - wi) / (float)cells, (jj - wj) / (float)cells);
                            float d = (q - q0).magnitude;
                            if (d < f1)
                            {
                                f2 = f1;
                                f1 = d;
                            }
                            else if (d < f2)
                            {
                                f2 = d;
                            }
                        }
                    }
                    float edge = (f2 - f1) * cells;
                    float width = 0.10f + 0.05f * Mathf.Sin(tau * (2f * p.x + p.y + p2));
                    float line = 1f - Smooth(0f, width, edge);
                    float glow = 1f - Smooth(0f, 0.50f, edge);
                    float v = Mathf.Clamp01(0.90f * Mathf.Pow(line, 1.5f) + 0.30f * glow);
                    byte g = (byte)Mathf.RoundToInt(v * 255f);
                    pixels[y * size + x] = new Color32(g, g, g, 255);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            return tex;
        }

        /// <summary>水母水槽的背景：下面深紫、中間藍紫、上面帶一點粉的淡紫（4 × 128，上下拉滿整個水槽）。水母那一側是紫色的點綴。</summary>
        public static Texture2D BackdropGradient(ApartmentOwnedAssets owned)
        {
            const int width = 4;
            const int height = 128;
            Texture2D tex = NewTexture(owned, "AquariumJellyBackdrop", width, height, linear: false, TextureWrapMode.Clamp);
            var pixels = new Color32[width * height];
            var bottom = new Color(0.05f, 0.03f, 0.13f);
            var middle = new Color(0.13f, 0.10f, 0.36f);
            var top = new Color(0.40f, 0.31f, 0.64f);
            for (int y = 0; y < height; y++)
            {
                float v = (y + 0.5f) / height;
                Color c = v < 0.55f ? Color.Lerp(bottom, middle, v / 0.55f) : Color.Lerp(middle, top, (v - 0.55f) / 0.45f);
                for (int x = 0; x < width; x++) pixels[y * width + x] = c;
            }
            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            return tex;
        }

        /// <summary>小魚缸的背板：下面深青、中間青藍、上面明亮的淺青（4 × 128）。像打了燈的熱帶小魚缸。</summary>
        public static Texture2D ReefGradient(ApartmentOwnedAssets owned)
        {
            const int width = 4;
            const int height = 128;
            Texture2D tex = NewTexture(owned, "AquariumReefBackdrop", width, height, linear: false, TextureWrapMode.Clamp);
            var pixels = new Color32[width * height];
            var bottom = new Color(0.03f, 0.13f, 0.18f);
            var middle = new Color(0.07f, 0.30f, 0.40f);
            var top = new Color(0.30f, 0.62f, 0.70f);
            for (int y = 0; y < height; y++)
            {
                float v = (y + 0.5f) / height;
                Color c = v < 0.5f ? Color.Lerp(bottom, middle, v / 0.5f) : Color.Lerp(middle, top, (v - 0.5f) / 0.5f);
                for (int x = 0; x < width; x++) pixels[y * width + x] = c;
            }
            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            return tex;
        }

        // ---- 解說牌的剪影（3 × 2 格，每格 4：3；沒有任何文字） ----

        public const int SilhouetteColumns = 3;
        public const int SilhouetteRows = 2;
        public const int SilhouetteSardines = 0, SilhouetteRay = 1, SilhouetteShark = 2, SilhouetteTurtle = 3, SilhouetteJellyfish = 4, SilhouetteWaves = 5;

        /// <summary>第 index 格在貼圖上的 UV 範圍（往內縮一個像素，避免取到隔壁格）。</summary>
        public static Rect SilhouetteUv(int index)
        {
            int col = index % SilhouetteColumns;
            int row = index / SilhouetteColumns;
            const float inset = 1.5f / 160f;
            return new Rect((col + inset) / SilhouetteColumns, (row + inset) / SilhouetteRows, (1f - 2f * inset) / SilhouetteColumns, (1f - 2f * inset) / SilhouetteRows);
        }

        delegate bool Shape(float x, float y);

        /// <summary>
        /// 解說牌的圖：淺藍的漸層底、深藍的剪影、細的外框。六格：沙丁魚群、魟魚、鯊魚、海龜、水母、波紋。
        /// 每個像素取 4 × 4 個樣本算覆蓋率（邊緣平滑）。座標 x 是 0–4/3、y 是 0–1（4：3 的格子）。
        /// </summary>
        public static Texture2D SilhouetteTexture(ApartmentOwnedAssets owned)
        {
            const int cellW = 160;
            const int cellH = 120;
            int width = cellW * SilhouetteColumns;
            int height = cellH * SilhouetteRows;
            Texture2D tex = NewTexture(owned, "AquariumInfoSilhouettes", width, height, linear: false, TextureWrapMode.Clamp);
            var pixels = new Color32[width * height];
            Shape[] shapes = { DrawSardines, DrawRay, DrawShark, DrawTurtle, DrawJellyfish, DrawWaves };
            var ink = new Color(0.09f, 0.18f, 0.30f);
            var frame = new Color(0.16f, 0.30f, 0.42f);
            for (int cell = 0; cell < shapes.Length; cell++)
            {
                int ox = (cell % SilhouetteColumns) * cellW;
                int oy = (cell / SilhouetteColumns) * cellH;
                for (int py = 0; py < cellH; py++)
                {
                    for (int px = 0; px < cellW; px++)
                    {
                        float v = (py + 0.5f) / cellH;
                        var background = Color.Lerp(new Color(0.50f, 0.70f, 0.82f), new Color(0.80f, 0.90f, 0.95f), v);
                        int hits = 0;
                        for (int sy = 0; sy < 4; sy++)
                            for (int sx = 0; sx < 4; sx++)
                                if (shapes[cell]((px + (sx + 0.5f) / 4f) / cellH, (py + (sy + 0.5f) / 4f) / cellH)) hits++;
                        Color c = Color.Lerp(background, ink, hits / 16f);
                        bool border = px < 3 || py < 3 || px >= cellW - 3 || py >= cellH - 3;
                        if (border) c = frame;
                        pixels[(oy + py) * width + ox + px] = c;
                    }
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            return tex;
        }

        static bool Ellipse(float x, float y, float cx, float cy, float rx, float ry)
        {
            float dx = (x - cx) / rx, dy = (y - cy) / ry;
            return dx * dx + dy * dy <= 1f;
        }

        static bool Triangle(float x, float y, float ax, float ay, float bx, float by, float cx, float cy)
        {
            float d1 = (x - bx) * (ay - by) - (ax - bx) * (y - by);
            float d2 = (x - cx) * (by - cy) - (bx - cx) * (y - cy);
            float d3 = (x - ax) * (cy - ay) - (cx - ax) * (y - ay);
            bool negative = d1 < 0f || d2 < 0f || d3 < 0f;
            bool positive = d1 > 0f || d2 > 0f || d3 > 0f;
            return !(negative && positive);
        }

        static bool SmallFish(float x, float y, float cx, float cy, float length, bool facingRight)
        {
            float s = facingRight ? 1f : -1f;
            if (Ellipse(x, y, cx, cy, length * 0.36f, length * 0.12f)) return true;
            float tx = cx - s * length * 0.34f;
            return Triangle(x, y, tx, cy, tx - s * length * 0.20f, cy + length * 0.13f, tx - s * length * 0.20f, cy - length * 0.13f);
        }

        static bool DrawSardines(float x, float y)
        {
            (float, float)[] fish = { (0.30f, 0.64f), (0.50f, 0.74f), (0.72f, 0.70f), (0.92f, 0.60f), (0.40f, 0.42f), (0.62f, 0.50f), (0.84f, 0.38f), (1.02f, 0.46f), (0.56f, 0.28f) };
            foreach ((float cx, float cy) in fish)
                if (SmallFish(x, y, cx, cy, 0.20f, true)) return true;
            return false;
        }

        static bool DrawRay(float x, float y)
        {
            const float cx = 0.60f, cy = 0.56f;
            float dx = Mathf.Abs(x - cx) / 0.34f, dy = Mathf.Abs(y - cy) / 0.22f;
            if (dx + dy * dy <= 1f && y > cy - 0.20f) return true;
            // 尾巴：往右下的細線
            float tx0 = cx + 0.02f, ty0 = cy - 0.16f;
            float t = Mathf.Clamp01(((x - tx0) * 0.55f + (y - ty0) * -0.30f) / (0.55f * 0.55f + 0.30f * 0.30f));
            float px = tx0 + 0.55f * t, py = ty0 - 0.30f * t;
            return t > 0f && t < 1f && Mathf.Abs(x - px) + Mathf.Abs(y - py) < 0.012f * (1.2f - t);
        }

        static bool DrawShark(float x, float y)
        {
            if (Ellipse(x, y, 0.62f, 0.50f, 0.40f, 0.10f)) return true;
            if (Triangle(x, y, 0.56f, 0.57f, 0.72f, 0.57f, 0.64f, 0.75f)) return true;          // 背鰭
            if (Triangle(x, y, 0.20f, 0.50f, 0.10f, 0.72f, 0.16f, 0.50f)) return true;          // 尾鰭上葉
            if (Triangle(x, y, 0.20f, 0.50f, 0.12f, 0.36f, 0.16f, 0.50f)) return true;          // 尾鰭下葉
            if (Triangle(x, y, 0.70f, 0.44f, 0.82f, 0.44f, 0.66f, 0.30f)) return true;          // 胸鰭
            return Ellipse(x, y, 0.22f, 0.50f, 0.06f, 0.035f);
        }

        static bool DrawTurtle(float x, float y)
        {
            if (Ellipse(x, y, 0.64f, 0.50f, 0.26f, 0.20f)) return true;                          // 甲殼
            if (Ellipse(x, y, 0.95f, 0.53f, 0.07f, 0.055f)) return true;                         // 頭
            if (Ellipse(x, y, 0.82f, 0.74f, 0.16f, 0.05f) && x > 0.70f) return true;             // 前鰭
            if (Ellipse(x, y, 0.82f, 0.26f, 0.16f, 0.05f) && x > 0.70f) return true;
            if (Ellipse(x, y, 0.42f, 0.66f, 0.07f, 0.04f)) return true;                          // 後鰭
            return Ellipse(x, y, 0.42f, 0.34f, 0.07f, 0.04f);
        }

        static bool DrawJellyfish(float x, float y)
        {
            const float cx = 0.67f, cy = 0.62f;
            if (Ellipse(x, y, cx, cy, 0.20f, 0.16f) && y >= cy - 0.02f) return true;
            for (int k = 0; k < 5; k++)
            {
                float bx = cx - 0.15f + 0.075f * k;
                if (y < cy && y > cy - 0.42f)
                {
                    float wave = 0.02f * Mathf.Sin((cy - y) * 30f + k);
                    if (Mathf.Abs(x - (bx + wave)) < 0.008f) return true;
                }
            }
            return false;
        }

        static bool DrawWaves(float x, float y)
        {
            for (int k = 0; k < 3; k++)
            {
                float yy = 0.30f + 0.20f * k + 0.04f * Mathf.Sin(x * 12f + k);
                if (Mathf.Abs(y - yy) < 0.012f && x > 0.15f && x < 1.18f) return true;
            }
            return false;
        }
    }
}
