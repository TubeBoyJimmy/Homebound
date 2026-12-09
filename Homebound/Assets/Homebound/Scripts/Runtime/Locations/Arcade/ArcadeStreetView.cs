using UnityEngine;
using S = Homebound.Runtime.Locations.ArcadeSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 店門和窗外的夜景（站前的街道，沒有碰撞體，不在可走範圍）：人行道、緣石、兩線道的馬路和中線、對面的人行道、
    /// 一排高高低低的大樓（窗戶的燈用 <see cref="ApartmentMaterials.Facade"/> 的立面貼圖）和一樓亮著的店面（只有色塊，沒有招牌、沒有文字）、兩根路燈。
    /// 遠處交給夜霧（<see cref="ArcadeLighting"/>）。
    /// </summary>
    public static class ArcadeStreetView
    {
        const float SidewalkEdge = -3.60f;
        const float RoadFar = -10.80f;
        const float FarSidewalkEdge = -13.40f;

        public static void Build(Transform exterior, ApartmentOwnedAssets owned, ArcadeMaterials m, System.Random random)
        {
            var parts = new ArcadeParts(owned);
            foreach (Material noShadow in new[] { m.StreetLamp, m.StoreGlow, m.Facade }) parts.NoShadows(noShadow);
            const float x0 = -40f, x1 = 40f;
            float wall = -S.OuterWallThickness;
            // 人行道（到店門口）、緣石、馬路、中線、對面的人行道
            parts.BoxMinMax(m.Sidewalk, x0, x1, -0.10f, 0.02f, SidewalkEdge, wall);
            parts.BoxMinMax(m.Curb, x0, x1, -0.10f, 0.06f, SidewalkEdge - 0.15f, SidewalkEdge);
            parts.BoxMinMax(m.Asphalt, x0, x1, -0.20f, -0.10f, RoadFar, SidewalkEdge - 0.15f);
            for (float dash = x0 + 1f; dash < x1; dash += 6f)
                parts.BoxMinMax(m.RoadLine, dash, dash + 3f, -0.10f, -0.095f, (SidewalkEdge + RoadFar) / 2f - 0.06f, (SidewalkEdge + RoadFar) / 2f + 0.06f);
            parts.BoxMinMax(m.Curb, x0, x1, -0.10f, 0.06f, RoadFar - 0.15f, RoadFar);
            parts.BoxMinMax(m.Sidewalk, x0, x1, -0.10f, 0.02f, FarSidewalkEdge, RoadFar - 0.15f);
            // 店的兩側：隔壁的店面（暗的鐵捲門，沒有字）
            parts.BoxMinMax(m.Pole, -S.HalfWidth - 12f, -S.HalfWidth - S.OuterWallThickness, 0f, 3.6f, wall - 0.05f, wall);
            parts.BoxMinMax(m.Pole, S.HalfWidth + S.OuterWallThickness, S.HalfWidth + 12f, 0f, 3.6f, wall - 0.05f, wall);
            parts.BoxMinMax(m.Wall, -S.HalfWidth - 12f, S.HalfWidth + 12f, 3.6f, 12f, wall - 0.05f, wall);

            // 對面一排大樓
            float x = x0;
            while (x < x1)
            {
                float width = 7f + (float)random.NextDouble() * 6f;
                float height = 9f + (float)random.NextDouble() * 12f;
                float front = FarSidewalkEdge - 0.2f - (float)random.NextDouble() * 0.8f;
                parts.BoxMinMax(m.Wall, x + 0.1f, x + width - 0.1f, 0f, height, front - 12f, front);
                float span = ArcadeMaterials.FacadeCells * ArcadeMaterials.FacadeCellSize;
                var uv = new Rect(Mathf.Repeat(x / span, 1f), 3.2f / span, (width - 0.2f) / span, (height - 3.2f) / span);
                parts.Quad(m.Facade, new Vector3(x + width / 2f, (height + 3.2f) / 2f, front + 0.01f), Vector3.forward, new Vector2(width - 0.2f, height - 3.2f), uv);
                // 一樓的店面：亮著的玻璃（暖色）和一條雨遮
                parts.Quad(m.StoreGlow, new Vector3(x + width / 2f, 1.45f, front + 0.02f), Vector3.forward, new Vector2(width - 1.4f, 2.3f), new Rect(0f, 0f, 1f, 1f));
                parts.BoxMinMax(m.Pole, x + 0.3f, x + width - 0.3f, 2.85f, 3.0f, front, front + 0.8f);
                x += width;
            }
            // 路燈（店門口的人行道上，兩根）
            foreach (float lx in new[] { -6.5f, 6.5f })
            {
                var b = new Vector3(lx, 0f, SidewalkEdge + 0.4f);
                parts.Rod(m.Pole, b, b + Vector3.up * 5.6f, 0.07f, 10);
                parts.Rod(m.Pole, b + Vector3.up * 5.6f, b + new Vector3(0f, 5.7f, -1.2f), 0.05f, 8);
                parts.BoxMinMax(m.StreetLamp, lx - 0.18f, lx + 0.18f, 5.55f, 5.62f, b.z - 1.45f, b.z - 1.05f);
            }
            parts.Flush(exterior, "Merged");
        }
    }
}
