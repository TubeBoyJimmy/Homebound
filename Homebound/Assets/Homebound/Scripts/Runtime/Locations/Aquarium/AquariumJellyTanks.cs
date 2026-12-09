using UnityEngine;
using S = Homebound.Runtime.Locations.AquariumSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 水母的小水槽（水母本身在 <see cref="AquariumFish"/>）：
    /// <list type="bullet">
    /// <item>兩座圓柱水槽（展示廳前面的兩個角落）：深色的底座、透明的圓柱、上面的頂蓋和往下照的燈圈；
    /// 水是一圈朝內的發光圓柱（上淺下深的藍紫色漸層），從外面只看得到後半圈，水母畫在它前面。碰撞體是膠囊（圓的，不會有方塊的角）。</item>
    /// <item>兩座牆面水槽（東西兩面牆、靠入口那一段）：嵌在牆裡，玻璃和牆面切齊（不凸出）；裡面是發光的背板和深藍的內襯。</item>
    /// </list>
    /// 沒有文字、沒有任何兒童取向的設計（這是成年人晚上約會的地方）。
    /// </summary>
    public static class AquariumJellyTanks
    {
        public const string ColumnWaterName = "水母圓柱水槽的水";
        public const string GlassSuffix = "的玻璃";

        public static void Build(ApartmentParts parts, ApartmentOwnedAssets owned, AquariumMaterials m, Transform group, Transform solids)
        {
            var water = new AquariumMeshData();
            foreach (S.JellyTank tank in S.JellyTanks)
            {
                if (tank.IsColumn) Column(parts, m, solids, tank, water);
                else WallTank(parts, m, solids, tank);
            }
            Mesh mesh = owned.Add(water.Build("AquariumJellyColumnWater"));
            var go = new GameObject(ColumnWaterName);
            go.transform.SetParent(group, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = m.JellyWater;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static void Column(ApartmentParts parts, AquariumMaterials m, Transform solids, S.JellyTank tank, AquariumMeshData water)
        {
            var c = new Vector3(tank.Center.x, 0f, tank.Center.z);
            // 底座、底座上緣的一圈金屬
            parts.Rod(m.ColumnBase, c, c + Vector3.up * S.JellyColumnBaseTop, S.JellyColumnBaseRadius, 32);
            parts.Disc(m.Trim, c + Vector3.up * (S.JellyColumnBaseTop - 0.012f), Vector3.up, S.JellyColumnBaseRadius + 0.008f, 0.024f, 32);
            // 透明的圓柱（只有側面）
            parts.Rod(m.JellyGlass, c + Vector3.up * S.JellyColumnBaseTop, c + Vector3.up * S.JellyColumnWaterTop, S.JellyColumnRadius, 40, caps: false);
            // 頂蓋、頂蓋底下往下照的燈圈（從水裡看得到）
            parts.Rod(m.ColumnBase, c + Vector3.up * S.JellyColumnWaterTop, c + Vector3.up * S.JellyColumnCapTop, S.JellyColumnRadius + 0.06f, 32);
            parts.Disc(m.JellyTopLight, c + Vector3.up * (S.JellyColumnWaterTop - 0.006f), Vector3.up, S.JellyColumnRadius - 0.08f, 0.008f, 24);
            // 水：朝內的發光圓柱（後半圈在水母後面）
            InwardCylinder(water, c, S.JellyColumnRadius - 0.012f, S.JellyColumnBaseTop, S.JellyColumnWaterTop, 32);
            // 碰撞體：膠囊（和底座一樣粗，從地板到頂蓋）
            var go = new GameObject(tank.Name);
            go.transform.SetParent(solids, false);
            go.transform.localPosition = c + Vector3.up * (S.JellyColumnCapTop / 2f);
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.radius = S.JellyColumnBaseRadius;
            capsule.height = S.JellyColumnCapTop;
            capsule.direction = 1;
        }

        /// <summary>朝內的圓柱（法線朝軸心、正面朝裡）：UV 的 v 從下（0）到上（1），貼上下深上淺的漸層。</summary>
        static void InwardCylinder(AquariumMeshData d, Vector3 c, float radius, float y0, float y1, int segments)
        {
            int start = d.VertexCount;
            for (int k = 0; k <= segments; k++)
            {
                float a = k * 2f * Mathf.PI / segments;
                var radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float u = (float)k / segments;
                d.Add(c + radial * radius + Vector3.up * y0, -radial, Color.white, new Vector2(u, 0f));
                d.Add(c + radial * radius + Vector3.up * y1, -radial, Color.white, new Vector2(u, 1f));
            }
            for (int k = 0; k < segments; k++)
            {
                int b0 = start + k * 2, t0 = b0 + 1, b1 = b0 + 2, t1 = b0 + 3;
                Vector3 mid = (d.Vertices[b0] + d.Vertices[t1]) / 2f;
                Vector3 outside = mid + (new Vector3(mid.x - c.x, 0f, mid.z - c.z)).normalized;
                AddFacingAway(d, b0, t0, t1, outside);
                AddFacingAway(d, b0, t1, b1, outside);
            }
        }

        /// <summary>加一個三角形，正面朝遠離 point 的那一側。</summary>
        static void AddFacingAway(AquariumMeshData d, int a, int b, int c, Vector3 point)
        {
            Vector3 pa = d.Vertices[a], pb = d.Vertices[b], pc = d.Vertices[c];
            Vector3 n = Vector3.Cross(pb - pa, pc - pa);
            if (Vector3.Dot(n, (pa + pb + pc) / 3f - point) >= 0f) d.Triangle(a, b, c);
            else d.Triangle(a, c, b);
        }

        static void WallTank(ApartmentParts parts, AquariumMaterials m, Transform solids, S.JellyTank tank)
        {
            float s = Mathf.Sign(tank.Center.x);
            float wall = s * S.HalfWidth;
            float back = s * (S.HalfWidth + S.WallTankDepth);
            float z0 = AquariumHall.WallTankFromZ, z1 = AquariumHall.WallTankToZ, y0 = S.WallTankBottom, y1 = S.WallTankTop;
            float xm = (wall + back) / 2f, zm = (z0 + z1) / 2f, ym = (y0 + y1) / 2f;
            float depth = S.WallTankDepth;
            var inward = new Vector3(-s, 0f, 0f);
            // 發光的背板（上淺下深）、深藍的內襯（上下、兩端）、上緣一條燈
            parts.Quad(m.JellyWater, new Vector3(back - s * 0.001f, ym, zm), inward, new Vector2(z1 - z0, y1 - y0), new Rect(0f, 0f, 1f, 1f));
            parts.Box(m.JellyTankSide, new Vector3(xm, y0 - 0.01f, zm), new Vector3(depth, 0.02f, z1 - z0));
            parts.Box(m.JellyTankSide, new Vector3(xm, y1 + 0.01f, zm), new Vector3(depth, 0.02f, z1 - z0));
            parts.Box(m.JellyTankSide, new Vector3(xm, ym, z0 - 0.01f), new Vector3(depth, y1 - y0 + 0.04f, 0.02f));
            parts.Box(m.JellyTankSide, new Vector3(xm, ym, z1 + 0.01f), new Vector3(depth, y1 - y0 + 0.04f, 0.02f));
            parts.Box(m.JellyTopLight, new Vector3(back - s * 0.10f, y1 - 0.006f, zm), new Vector3(0.06f, 0.008f, z1 - z0 - 0.2f));
            // 玻璃（和牆面切齊）、窗框（凸出牆面 3 公分）
            parts.Quad(m.JellyGlass, new Vector3(wall - s * 0.001f, ym, zm), inward, new Vector2(z1 - z0, y1 - y0), new Rect(0f, 0f, 1f, 1f));
            const float fw = 0.06f, fd = 0.03f;
            float fx = wall - s * fd / 2f;
            parts.Box(m.Trim, new Vector3(fx, ym, z0 - fw / 2f), new Vector3(fd, y1 - y0 + 2f * fw, fw));
            parts.Box(m.Trim, new Vector3(fx, ym, z1 + fw / 2f), new Vector3(fd, y1 - y0 + 2f * fw, fw));
            parts.Box(m.Trim, new Vector3(fx, y1 + fw / 2f, zm), new Vector3(fd, fw, z1 - z0));
            parts.Box(m.Trim, new Vector3(fx, y0 - fw / 2f, zm), new Vector3(fd, fw, z1 - z0));
            // 碰撞體：蓋住整個開口（牆的厚度那一段）
            ApartmentParts.Solid(solids, tank.Name + GlassSuffix, new Vector3(wall + s * S.WallThickness / 2f, ym, zm), new Vector3(S.WallThickness, y1 - y0, z1 - z0));
        }
    }
}
