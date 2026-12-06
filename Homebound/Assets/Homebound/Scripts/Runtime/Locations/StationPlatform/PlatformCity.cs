using UnityEngine;
using S = Homebound.Runtime.Locations.StationPlatformSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 軌道兩側圍牆外的夜景（靜止，不像車窗外的 WindowScenery 會動）：
    /// 圍牆外的道路和路燈、近處低樓層的店面（抽象的彩色招牌，沒有字）、中距離的公寓、遠方的高樓（樓頂有紅色航空障礙燈）。
    /// 遠處融進夜霧（見 PlatformLighting）。每一類合併成一個網格；沒有碰撞體。
    /// </summary>
    public static class PlatformCity
    {

        /// <summary>街道的地面比月台低 1.4 公尺（推估：大致和軌道同高）。</summary>
        public const float GroundY = -1.4f;
        const float CellSize = 3f;
        const float ZRange = 700f;

        static readonly int[] Sides = { -1, 1 };

        public static void Build(PlatformBatch batch, PlatformMaterials m, int seed)
        {
            var random = new System.Random(seed * 13 + 5);
            PlatformMesh storefronts = batch.Get("City", m.ConcourseWindow);
            PlatformMesh facades = batch.Get("City", m.Facade);
            PlatformMesh aviation = batch.Get("City", m.Aviation);
            PlatformMesh signs = batch.Get("City", m.ShopSign);
            PlatformMesh signBacks = batch.Get("City", m.Dark);

            foreach (int s in Sides)
            {
                // 近：圍牆外道路對面的店面和住宅（2–4 層），一樓亮著的店面，一部分掛著發光的招牌
                AddRow(facades, aviation, signs, signBacks, random, s, 22f, 36f, 8f, 18f, 6f, 12f, 0.5f, storefronts);
                // 中：公寓（5–16 層）
                AddRow(facades, aviation, null, null, random, s, 45f, 130f, 15f, 35f, 15f, 48f, 0f, null);
                // 遠：高樓
                AddRow(facades, aviation, null, null, random, s, 160f, 460f, 20f, 50f, 35f, 120f, 0f, null);

                // 圍牆外的道路和路燈（燈頭是發光材質，不是即時燈）
                batch.Get("City", m.Road).AddBox(new Vector3(s * 13.3f, GroundY - 0.05f, 0f), new Vector3(6.4f, 0.1f, ZRange * 2f), new Vector2(0.25f, 0.25f), PlatformMesh.Faces.Top);
                batch.Get("City", m.CityGround).AddBox(new Vector3(s * (16.5f + 600f), GroundY - 0.07f, 0f), new Vector3(1200f, 0.1f, ZRange * 2f), new Vector2(0.25f, 0.25f), PlatformMesh.Faces.Top);
                PlatformMesh poles = batch.Get("City", m.SteelDark);
                PlatformMesh lamps = batch.Get("City", m.StreetLamp);
                for (float z = -300f; z <= 300f; z += 24f)
                {
                    float x = s * 11.0f;
                    poles.AddCylinder(new Vector3(x, GroundY, z), new Vector3(x, GroundY + 5.0f, z), 0.07f, 8);
                    poles.AddBox(new Vector3(x + s * 0.6f, GroundY + 5.0f, z), new Vector3(1.2f, 0.06f, 0.06f));
                    lamps.AddBox(new Vector3(x + s * 1.15f, GroundY + 4.95f, z), new Vector3(0.5f, 0.08f, 0.22f), null, PlatformMesh.Faces.Bottom | PlatformMesh.Faces.Right | PlatformMesh.Faces.Left);
                }
            }
        }

        /// <summary>
        /// 一排建築：正面離中心線 near–far 公尺、寬 minW–maxW、高 minH–maxH（取整到樓層），沿著 z 排滿。
        /// 立面的 UV 以「格」為單位（一格 3 公尺），每棟從貼圖的不同格子開始，窗戶亮燈的位置才不會重複；樓板線對齊地面。
        /// </summary>
        static void AddRow(PlatformMesh facades, PlatformMesh aviation, PlatformMesh signs, PlatformMesh signBacks, System.Random random, int s,
            float near, float far, float minW, float maxW, float minH, float maxH, float signChance, PlatformMesh storefronts)
        {
            float z = -ZRange + (float)random.NextDouble() * 10f;
            while (z < ZRange)
            {
                float width = Range(random, minW, maxW);
                if (z + width > ZRange) break;
                float depth = Range(random, 8f, 20f);
                float height = Mathf.Max(CellSize, Mathf.Round(Range(random, minH, maxH) / CellSize) * CellSize);
                float front = Range(random, near, far);
                var center = new Vector3(s * (front + depth / 2f), GroundY + height / 2f, z + width / 2f);
                var uvOffset = new Vector2(random.Next(0, PlatformTextures.FacadeCells), random.Next(0, PlatformTextures.FacadeCells) - GroundY / CellSize);
                facades.AddBox(center, new Vector3(depth, height, width), Quaternion.identity, new Vector2(1f / CellSize, 1f / CellSize),
                    PlatformMesh.Faces.Right | PlatformMesh.Faces.Left | PlatformMesh.Faces.Front | PlatformMesh.Faces.Back, uvOffset);
                if (height >= 60f)
                {
                    float top = GroundY + height + 0.4f;
                    aviation.AddBox(new Vector3(center.x - depth / 2f * 0.8f, top, center.z - width / 2f * 0.8f), Vector3.one * 0.8f);
                    aviation.AddBox(new Vector3(center.x + depth / 2f * 0.8f, top, center.z + width / 2f * 0.8f), Vector3.one * 0.8f);
                }
                if (signs != null && random.NextDouble() < signChance)
                {
                    // 一樓的店面：亮著的玻璃（暖白），上方一塊橫向招牌（抽象的色塊，沒有字）
                    float faceX = s * front;
                    float shopW = width * Range(random, 0.5f, 0.85f);
                    storefronts.AddQuad(new Vector3(faceX - s * 0.01f, GroundY + 1.35f, center.z), new Vector3(-s, 0f, 0f), Vector3.up, new Vector2(shopW, 2.3f),
                        new Rect(0f, 0f, shopW / 3f, 1f));
                    int color = 1 + random.Next(0, PlatformTextures.ShopSignColorCount - 1);
                    float signW = shopW * Range(random, 0.5f, 0.9f);
                    signBacks.AddBox(new Vector3(faceX - s * 0.06f, GroundY + 3.0f, center.z), new Vector3(0.12f, 0.6f, signW + 0.08f));
                    float u0 = (float)color / PlatformTextures.ShopSignColorCount;
                    signs.AddQuad(new Vector3(faceX - s * 0.125f, GroundY + 3.0f, center.z), new Vector3(-s, 0f, 0f), Vector3.up, new Vector2(signW, 0.5f),
                        new Rect(u0 + 0.02f, 0.3f, 1f / PlatformTextures.ShopSignColorCount - 0.04f, 0.4f));
                }
                z += width + Range(random, 2f, 12f);
            }
        }

        static float Range(System.Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);
    }
}
