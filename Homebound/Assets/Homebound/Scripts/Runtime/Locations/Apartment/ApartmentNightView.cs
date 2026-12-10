using UnityEngine;
using UnityEngine.Rendering;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 他的住處窗外的夜景（靜態，不會動）：從 5 樓的陽台看出去的住宅區，全部在 +Z 方向（窗戶面向 +Z）。
    /// 由近到遠：對面的公寓（一層一層的共用走廊亮著燈，日本公寓夜景的特徵）、附近的住宅和小大樓、
    /// 中距離的大樓、遠方的高樓（樓頂紅色航空障礙燈）、路燈、遠處高架道路的一排燈。遠處漸漸融進夜霧（城市的光害）。
    /// 建築的窗戶用「一格 3 公尺」的立面貼圖（UV 用世界座標，所以每棟樓的亮燈位置都不同，樓層也都對齊地面）。
    /// 全部合併成少數幾個網格；沒有碰撞體、不投射陰影。外牆的底色很暗：室內的環境光是全域的，也會照到這裡。
    /// 白天的版本（<see cref="ApartmentDayView"/>）用同一組配置的工具（<see cref="AddFacingApartment"/>、<see cref="AddRows"/>、
    /// <see cref="AddStreetLamps"/>、<see cref="AddHighway"/>）和同一個亂數種子：同樣的建築、同樣的位置，玩家認得出是同一扇窗。
    /// </summary>
    public static class ApartmentNightView
    {
        /// <summary>地面比他家地板低多少：5 樓（1 樓地板高出地面約 0.3 m，樓高約 2.9 m，推估）。</summary>
        public const float GroundY = -12f;
        /// <summary>一格窗（一層樓）的大小（公尺）和立面貼圖一邊有幾格。</summary>
        internal const float CellSize = 3f;
        internal const int CellsPerSide = 8;

        public static Transform Build(Transform parent, ApartmentOwnedAssets owned, int seed)
        {
            var random = new System.Random(seed);
            Transform group = ApartmentParts.Group(parent, "NightView");
            (Texture2D albedo, Texture2D lights) = ApartmentMaterials.Facade(owned, random, CellsPerSide);
            var tiling = Vector2.one;
            Material facade = ApartmentMaterials.Lit(owned, "CityFacade", new Color(0.05f, 0.05f, 0.056f), 0.25f, 0f, albedo, tiling);
            facade.EnableKeyword("_EMISSION");
            facade.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            facade.SetTexture("_EmissionMap", lights);
            facade.SetColor("_EmissionColor", Color.white * 1.15f);
            Material roof = ApartmentMaterials.Lit(owned, "CityRoof", new Color(0.022f, 0.022f, 0.025f), 0.1f);
            Material ground = ApartmentMaterials.Lit(owned, "CityGround", new Color(0.012f, 0.013f, 0.015f), 0.05f);
            Material concrete = ApartmentMaterials.Lit(owned, "CityConcrete", new Color(0.05f, 0.05f, 0.052f), 0.15f);
            Material warmLamp = ApartmentMaterials.Emissive(owned, "CityWarmLamp", new Color(1f, 0.70f, 0.40f), 3.2f, baseColor: Color.black);
            Material whiteLamp = ApartmentMaterials.Emissive(owned, "CityWhiteLamp", new Color(0.92f, 0.96f, 1f), 2.0f, baseColor: Color.black);
            Material aviation = ApartmentMaterials.Emissive(owned, "CityAviation", new Color(1f, 0.12f, 0.06f), 4f, baseColor: Color.black);

            var buildings = new ApartmentMeshBuilder();
            var roofs = new ApartmentMeshBuilder();
            var slabs = new ApartmentMeshBuilder();
            var warm = new ApartmentMeshBuilder();
            var white = new ApartmentMeshBuilder();
            var red = new ApartmentMeshBuilder();

            // 對面的公寓：窗戶左前方，4 層樓（屋頂大約和他家的地板一樣高），面向這邊的是共用走廊
            // （每層一排白色的走廊燈和水泥扶手牆）。他住 5 樓，附近的建築大多比他矮，看得到遠方的街景和夜空
            AddFacingApartment(buildings, roofs, slabs, white, FacingApartmentFromX, FacingApartmentToX, FacingApartmentFront, FacingApartmentFloors);

            // 附近、中距離、遠方三排建築（左右越遠越寬，填滿從窗戶看得到的扇形範圍）
            AddRows(random, _ => buildings, roofs, red);

            // 路燈：和窗戶平行的路（z 固定）、垂直的路（x 固定）
            AddStreetLamps(warm);

            // 遠處的高架道路：一排橘色的燈和暗色的橋面
            AddHighway(slabs, warm);

            AddMesh(group, owned, "Ground", Box(new Vector3(0f, GroundY - 0.05f, 760f), new Vector3(3000f, 0.1f, 1500f)), ground);
            AddMesh(group, owned, "Buildings", buildings.Build("CityBuildings"), facade);
            AddMesh(group, owned, "Roofs", roofs.Build("CityRoofs"), roof);
            AddMesh(group, owned, "Slabs", slabs.Build("CitySlabs"), concrete);
            AddMesh(group, owned, "StreetLamps", warm.Build("CityWarmLamps"), warmLamp);
            AddMesh(group, owned, "CorridorLights", white.Build("CityWhiteLamps"), whiteLamp);
            AddMesh(group, owned, "AviationLights", red.Build("CityAviation"), aviation);
            return group;
        }

        /// <summary>對面的公寓：x 範圍、正面（共用走廊那一面）離窗戶多遠、幾層樓。</summary>
        internal const float FacingApartmentFromX = -24f;
        internal const float FacingApartmentToX = 3f;
        internal const float FacingApartmentFront = 30f;
        internal const int FacingApartmentFloors = 4;

        /// <summary>
        /// 附近、中距離、遠方三排建築（順序和亂數的用法不能改：白天的版本照同一個種子排出同樣的建築）。
        /// buildingsAt：這棟樓（中心）的外牆要加進哪一個網格（晚上全部是同一個；白天照顏色分組）。
        /// </summary>
        internal static void AddRows(System.Random random, System.Func<Vector3, ApartmentMeshBuilder> buildingsAt, ApartmentMeshBuilder roofs, ApartmentMeshBuilder red)
        {
            AddRow(random, buildingsAt, roofs, red, 26f, 48f, 110f, 10f, 22f, 6f, 13f, skipFrom: -26f, skipTo: 5f);
            AddRow(random, buildingsAt, roofs, red, 70f, 180f, 260f, 12f, 34f, 9f, 27f);
            AddRow(random, buildingsAt, roofs, red, 200f, 650f, 800f, 20f, 50f, 24f, 132f);
        }

        /// <summary>路燈的燈頭：和窗戶平行的路（z 固定）、垂直的路（x 固定）。</summary>
        internal static void AddStreetLamps(ApartmentMeshBuilder lamps)
        {
            foreach (float z in new[] { 52f, 182f, 430f })
                for (float x = -320f; x <= 320f; x += 22f)
                    lamps.AddBox(new Vector3(x, GroundY + 6.5f, z), Quaternion.identity, new Vector3(0.6f, 0.16f, 0.3f));
            foreach (float x in new[] { -48f, 58f })
                for (float z = 52f; z <= 420f; z += 22f)
                    lamps.AddBox(new Vector3(x, GroundY + 6.5f, z), Quaternion.identity, new Vector3(0.3f, 0.16f, 0.6f));
        }

        /// <summary>遠處的高架道路：橋面（slabs）和一排燈（lamps）。</summary>
        internal static void AddHighway(ApartmentMeshBuilder slabs, ApartmentMeshBuilder lamps)
        {
            const float highwayZ = 520f;
            const float highwayY = GroundY + 14f;
            slabs.AddBox(new Vector3(0f, highwayY - 1.2f, highwayZ), Quaternion.identity, new Vector3(1800f, 1.6f, 14f));
            for (float x = -900f; x <= 900f; x += 30f)
                lamps.AddBox(new Vector3(x, highwayY + 1.5f, highwayZ - 6f), Quaternion.identity, new Vector3(1.2f, 0.4f, 0.6f));
        }

        /// <summary>
        /// 一排建築：正面離窗戶 near–far 公尺、左右延伸到 ±halfSpan、寬 minW–maxW、高 minH–maxH（取 3 公尺的整數倍）。
        /// skipFrom–skipTo 的範圍留給對面的公寓。60 公尺以上的高樓，樓頂兩角各有一個航空障礙燈。
        /// </summary>
        static void AddRow(System.Random random, System.Func<Vector3, ApartmentMeshBuilder> buildingsAt, ApartmentMeshBuilder roofs, ApartmentMeshBuilder red,
            float near, float far, float halfSpan, float minW, float maxW, float minH, float maxH, float skipFrom = 0f, float skipTo = 0f)
        {
            float x = -halfSpan + (float)random.NextDouble() * 8f;
            while (x < halfSpan)
            {
                float width = Range(random, minW, maxW);
                float depth = Range(random, 10f, 22f);
                if (skipTo > skipFrom && x + width > skipFrom && x < skipTo)
                {
                    x = skipTo + 3f;
                    continue;
                }
                float height = Mathf.Max(CellSize, Mathf.Round(Range(random, minH, maxH) / CellSize) * CellSize);
                float front = Range(random, near, far);
                var center = new Vector3(x + width / 2f, GroundY + height / 2f, front + depth / 2f);
                // UV 每 CellSize × CellsPerSide 公尺一張貼圖：一格窗剛好 3 公尺
                buildingsAt(center).AddBox(center, Quaternion.identity, new Vector3(width, height, depth), 1f / (CellSize * CellsPerSide));
                roofs.AddBox(center + Vector3.up * (height / 2f + 0.15f), Quaternion.identity, new Vector3(width + 0.4f, 0.3f, depth + 0.4f));
                if (height >= 60f)
                {
                    float top = GroundY + height + 0.9f;
                    red.AddBox(new Vector3(center.x - width * 0.4f, top, center.z - depth * 0.4f), Quaternion.identity, Vector3.one * 0.9f);
                    red.AddBox(new Vector3(center.x + width * 0.4f, top, center.z + depth * 0.4f), Quaternion.identity, Vector3.one * 0.9f);
                }
                x += width + Range(random, 2f, 10f);
            }
        }

        /// <summary>
        /// 對面的公寓（x 從 xFrom 到 xTo，正面在 z = front）：每一層的共用走廊在正面，
        /// 有一道水泥扶手牆（比較暗）和一排白色的走廊燈（天花板上，每 3.2 公尺一盞）。
        /// </summary>
        internal static void AddFacingApartment(ApartmentMeshBuilder buildings, ApartmentMeshBuilder roofs, ApartmentMeshBuilder slabs,
            ApartmentMeshBuilder lights, float xFrom, float xTo, float front, int floors)
        {
            float width = xTo - xFrom;
            float height = floors * CellSize;
            const float depth = 12f;
            const float corridor = 1.4f;
            var center = new Vector3((xFrom + xTo) / 2f, GroundY + height / 2f, front + corridor + depth / 2f);
            buildings.AddBox(center, Quaternion.identity, new Vector3(width, height, depth), 1f / (CellSize * CellsPerSide));
            roofs.AddBox(center + Vector3.up * (height / 2f + 0.15f), Quaternion.identity, new Vector3(width + 0.4f, 0.3f, depth + corridor + 0.4f));
            for (int f = 1; f <= floors; f++)
            {
                float floorY = GroundY + f * CellSize - CellSize;
                if (f > 1)
                {
                    // 走廊的扶手牆（腰高）和樓板
                    slabs.AddBox(new Vector3(center.x, floorY + 0.55f, front + 0.1f), Quaternion.identity, new Vector3(width, 1.1f, 0.2f));
                    slabs.AddBox(new Vector3(center.x, floorY - 0.1f, front + corridor / 2f), Quaternion.identity, new Vector3(width, 0.2f, corridor));
                }
                for (float x = xFrom + 1.6f; x < xTo - 1f; x += 3.2f)
                    lights.AddBox(new Vector3(x, floorY + CellSize - 0.35f, front + corridor * 0.6f), Quaternion.identity, new Vector3(0.45f, 0.08f, 0.2f));
            }
            // 屋頂的扶手牆
            slabs.AddBox(new Vector3(center.x, GroundY + height + 0.6f, front + 0.1f), Quaternion.identity, new Vector3(width, 1.2f, 0.2f));
        }

        static float Range(System.Random random, float min, float max)
        {
            return min + (float)random.NextDouble() * (max - min);
        }

        internal static Mesh Box(Vector3 center, Vector3 size)
        {
            var b = new ApartmentMeshBuilder();
            b.AddBox(center, Quaternion.identity, size, 0.25f);
            return b.Build("CityGround");
        }

        internal static MeshRenderer AddMesh(Transform parent, ApartmentOwnedAssets owned, string name, Mesh mesh, Material material)
        {
            owned.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }
    }
}
