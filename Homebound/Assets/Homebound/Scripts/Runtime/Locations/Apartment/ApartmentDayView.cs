using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 他的住處窗外的白天（第八批 W4-F daytime）：和夜景（<see cref="ApartmentNightView"/>）同一片住宅區、同一個亂數種子、同樣的配置工具，
    /// 建築一棟都沒有搬（玩家認得出是同一扇窗）。不一樣的只有樣子：
    /// <list type="bullet">
    /// <item>外牆有顏色了：磁磚的米色、淺灰、茶色三組（照每棟樓的位置固定分組，晚上和白天都不用多抽亂數）；窗戶是映著天空的玻璃，三成多拉著窗簾（和晚上拉著窗簾的是同一批窗）。</item>
    /// <item>燈都關了：對面公寓的走廊燈只剩燈具（併進水泥的網格）；遠處的路燈、高架道路的燈、航空障礙燈白天不亮、小到看不見，不建。</item>
    /// <item>天空（<see cref="ApartmentDaySky"/>）：五樓看出去的早晨，有雲；遠處的高樓融進地平線的霾（霧由 <see cref="HisRoomDaylight"/> 設定）。</item>
    /// </list>
    /// 網格數和夜景一樣（地面、三組外牆、屋頂、水泥和燈具，加上天空 = 7 個），三角形比夜景少；沒有碰撞體、不投射陰影。
    /// 全部放在戶外的光照層（<see cref="HisRoomDaylight.ExteriorLayers"/>）：只有戶外的太陽照得到，屋裡的窗光（有窗形的貼圖）照不到。
    /// </summary>
    public static class ApartmentDayView
    {
        public const string GroupName = "DayView";
        /// <summary>天空圓頂的半徑（公尺）：遠方那一排建築最遠到 1,050 公尺左右，鏡頭的遠裁切面是 1,500。</summary>
        public const float SkyRadius = 1250f;

        /// <summary>三組外牆的顏色（畫面上的 sRGB；乘上立面貼圖的深淺）：米色磁磚、淺灰、茶色磁磚。</summary>
        public static readonly Color[] FacadeColors =
        {
            new Color(0.86f, 0.80f, 0.70f),
            new Color(0.80f, 0.80f, 0.79f),
            new Color(0.70f, 0.58f, 0.47f),
        };

        public static Transform Build(Transform parent, ApartmentOwnedAssets owned, int seed, out MeshRenderer sky)
        {
            var random = new System.Random(seed);
            Transform group = ApartmentParts.Group(parent, GroupName);
            // 和夜景同樣的順序、同樣次數地用亂數（立面貼圖每一格抽 4 次）：後面的三排建築才會排得一模一樣
            Texture2D albedo = DayFacade(owned, random, ApartmentNightView.CellsPerSide);
            var facades = new Material[FacadeColors.Length];
            for (int i = 0; i < facades.Length; i++)
            {
                facades[i] = ApartmentMaterials.Lit(owned, "CityFacadeDay" + i, FacadeColors[i], 0.22f, 0f, albedo, Vector2.one);
                SkyLight(facades[i], FacadeColors[i], FacadeSkyLight, albedo);
            }
            Material roof = SkyLight(ApartmentMaterials.Lit(owned, "CityRoofDay", RoofColor, 0.12f), RoofColor, 0.15f);
            Material ground = ApartmentMaterials.Lit(owned, "CityGroundDay", new Color(0.36f, 0.37f, 0.33f), 0.05f);
            Material concrete = SkyLight(ApartmentMaterials.Lit(owned, "CityConcreteDay", ConcreteColor, 0.15f), ConcreteColor, 0.2f);

            var buildings = new[] { new ApartmentMeshBuilder(), new ApartmentMeshBuilder(), new ApartmentMeshBuilder() };
            var roofs = new ApartmentMeshBuilder();
            var slabs = new ApartmentMeshBuilder();

            // 遠處的路燈的燈頭、高架道路的燈、航空障礙燈：白天不亮，在 50 公尺外只有一個像素不到，白天不建（三角形比晚上少）
            var unlit = new ApartmentMeshBuilder();
            // 對面的公寓（米色磁磚）：走廊的燈具、扶手牆都是水泥色（30 公尺外看得到燈具，留著）
            ApartmentNightView.AddFacingApartment(buildings[0], roofs, slabs, slabs, ApartmentNightView.FacingApartmentFromX,
                ApartmentNightView.FacingApartmentToX, ApartmentNightView.FacingApartmentFront, ApartmentNightView.FacingApartmentFloors);
            // 三排建築：照位置分成三組顏色
            ApartmentNightView.AddRows(random, center => buildings[ColorGroup(center)], roofs, unlit);
            ApartmentNightView.AddStreetLamps(unlit);
            ApartmentNightView.AddHighway(slabs, unlit);
            unlit.Clear();

            float g = ApartmentNightView.GroundY;
            Layer(ApartmentNightView.AddMesh(group, owned, "Ground", ApartmentNightView.Box(new Vector3(0f, g - 0.05f, 600f), new Vector3(2400f, 0.1f, 1200f)), ground));
            for (int i = 0; i < buildings.Length; i++)
                Layer(ApartmentNightView.AddMesh(group, owned, "Buildings" + i, buildings[i].Build("CityBuildingsDay" + i), facades[i]));
            Layer(ApartmentNightView.AddMesh(group, owned, "Roofs", roofs.Build("CityRoofsDay"), roof));
            Layer(ApartmentNightView.AddMesh(group, owned, "Slabs", slabs.Build("CitySlabsDay"), concrete));
            // 天空只從朝南（+Z）的落地窗、陽台看得到：圓頂只做前方左右各 105 度
            sky = ApartmentDaySky.Build(group, SkyRadius, seed + 11, o => owned.Add(o), halfSpan: 105f);
            return group;
        }

        static void Layer(MeshRenderer renderer)
        {
            renderer.renderingLayerMask = HisRoomDaylight.ExteriorLayers;
        }

        public static readonly Color RoofColor = new Color(0.66f, 0.66f, 0.64f);
        public static readonly Color ConcreteColor = new Color(0.84f, 0.83f, 0.80f);
        /// <summary>
        /// 外牆背光那一面（看出去是南方，看到的多半是北面）只有天光：加一點自己的亮度（底色 × 這個比例），
        /// 不然從屋裡看出去，窗外比白牆還暗，不像早上（屋裡的環境光是全域的，不能只調窗外）。
        /// </summary>
        public const float FacadeSkyLight = 0.32f;

        static Material SkyLight(Material m, Color color, float amount, Texture2D map = null)
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            if (map != null) m.SetTexture("_EmissionMap", map);
            m.SetColor("_EmissionColor", color * amount);
            return m;
        }

        /// <summary>這棟樓的顏色組（照中心的位置算，固定、不用亂數）。</summary>
        public static int ColorGroup(Vector3 center)
        {
            int h = Mathf.FloorToInt(center.x * 0.37f) * 73856093 ^ Mathf.FloorToInt(center.z * 0.53f) * 19349663;
            h ^= h >> 13;
            int g = ((h % 7) + 7) % 7;
            // 米色多一點、茶色少一點（住宅區的マンション多半是米色、淺色的磁磚）
            return g < 3 ? 0 : g < 6 ? 1 : 2;
        }

        /// <summary>
        /// 白天的立面（一格 = 3 公尺寬、一層樓高）：灰階的深淺乘上外牆的顏色。牆面有一點每格不同的深淺；樓板線比較亮；
        /// 窗戶是映著天空的玻璃（上面亮、下面暗），拉著窗簾的窗是淺米色。
        /// 亂數的用法和 <see cref="ApartmentMaterials.Facade"/> 一模一樣（每一格依序抽：燈的種類、燈的亮度、窗簾、牆的深淺）：
        /// 晚上拉著窗簾的窗，白天也拉著；後面排建築用到的亂數也一樣。
        /// </summary>
        static Texture2D DayFacade(ApartmentOwnedAssets owned, System.Random random, int cellsPerSide)
        {
            const int cell = 32;
            int size = cell * cellsPerSide;
            var texture = owned.Add(new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "FacadeDay",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
            });
            var pixels = new Color32[size * size];
            for (int cy = 0; cy < cellsPerSide; cy++)
            {
                for (int cx = 0; cx < cellsPerSide; cx++)
                {
                    double kind = random.NextDouble();               // 晚上：亮著的燈是哪一種
                    float reflect = (float)random.NextDouble();      // 晚上：燈的亮度（白天：玻璃映著天空的亮度）
                    bool curtain = random.NextDouble() < 0.35;       // 拉著窗簾
                    float wall = 0.75f + (float)random.NextDouble() * 0.25f;
                    // 晚上亮著暖色燈的窗，白天多半拉開了蕾絲窗簾（淺一點的玻璃）
                    bool lace = !curtain && kind < 0.22;
                    for (int y = 0; y < cell; y++)
                    {
                        for (int x = 0; x < cell; x++)
                        {
                            int i = (cy * cell + y) * size + cx * cell + x;
                            bool slab = y < 2;
                            bool window = x >= 7 && x < 25 && y >= 9 && y < 23;
                            bool frame = window && (x == 7 || x == 24 || y == 9 || y == 22 || x == 15 || x == 16);
                            Color c;
                            if (slab) c = Gray(1.0f);
                            else if (frame) c = new Color(0.80f, 0.81f, 0.82f);
                            else if (window)
                            {
                                float t = (y - 9) / 13f;
                                if (curtain) c = new Color(0.93f, 0.90f, 0.82f) * (0.88f + 0.08f * t);
                                else if (lace) c = Color.Lerp(new Color(0.55f, 0.58f, 0.62f), new Color(0.76f, 0.79f, 0.83f), t);
                                else c = Color.Lerp(new Color(0.20f, 0.25f, 0.33f), new Color(0.46f + 0.18f * reflect, 0.54f + 0.16f * reflect, 0.66f + 0.12f * reflect), t * t);
                            }
                            else c = Gray(wall * 0.92f + (x % 8 == 0 ? -0.04f : 0f));
                            pixels[i] = c;
                        }
                    }
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        static Color Gray(float v) => new Color(v, v, v, 1f);
    }
}
