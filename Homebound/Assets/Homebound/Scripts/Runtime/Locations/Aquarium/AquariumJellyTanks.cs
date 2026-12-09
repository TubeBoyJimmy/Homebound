using UnityEngine;
using S = Homebound.Runtime.Locations.AquariumSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 水母的水槽（水母本身在 <see cref="AquariumFish"/>）：
    /// <list type="bullet">
    /// <item>圓柱水槽（水母廳的大、中、小三座）：深色的底座、透明的圓柱、上面的頂蓋和往下照的燈圈；
    /// 水是一圈朝內的發光圓柱（上淺下深的藍紫色漸層），從外面只看得到後半圈，水母畫在它前面。碰撞體是膠囊（圓的，不會有方塊的角）。</item>
    /// <item>牆面水槽（大水槽廳北牆的兩座、水母廳西牆的全景水槽、南牆的一座）：嵌在牆裡，玻璃和牆面切齊（不凸出）；裡面是發光的背板和深藍紫的內襯。</item>
    /// </list>
    /// 零件併進各自那一區的網格；發光的水、背板、燈圈都不投影子。沒有文字、沒有任何兒童取向的設計（這是成年人晚上約會的地方）。
    /// </summary>
    public static class AquariumJellyTanks
    {
        public const string ColumnWaterName = "水母圓柱水槽的水";
        public const string GlassSuffix = "的玻璃";

        public static void Build(AquariumZoneParts parts, ApartmentOwnedAssets owned, AquariumMaterials m, Transform group, Transform solids)
        {
            var water = new AquariumMeshData();
            foreach (S.JellyTank tank in S.JellyTanks)
            {
                if (tank.IsColumn) Column(parts[tank.Zone], m, solids, tank, water);
                else WallTank(parts[tank.Zone], m, solids, tank);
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
            int segments = tank.Radius > 0.7f ? 48 : 36;
            // 底座、底座上緣一圈細的金屬邊（只有邊；底座的頂面是水槽的底，用深色不反光的材質，從玻璃看進去不會有一片放射狀的反光）
            parts.Rod(m.ColumnBase, c, c + Vector3.up * tank.BaseTop, tank.BaseRadius, segments);
            parts.Rod(m.Trim, c + Vector3.up * (tank.BaseTop - 0.024f), c + Vector3.up * tank.BaseTop, tank.BaseRadius + 0.008f, segments, caps: false);
            parts.Disc(m.JellyTankSide, c + Vector3.up * (tank.BaseTop + 0.003f), Vector3.up, tank.Radius - 0.01f, 0.006f, segments);
            // 透明的圓柱（只有側面）
            parts.Rod(m.JellyGlass, c + Vector3.up * tank.BaseTop, c + Vector3.up * tank.WaterTop, tank.Radius, segments + 4, caps: false);
            // 頂蓋、頂蓋底下往下照的燈圈（從水裡看得到）
            parts.Rod(m.ColumnBase, c + Vector3.up * tank.WaterTop, c + Vector3.up * tank.CapTop, tank.Radius + 0.06f, segments);
            parts.Disc(m.JellyTopLight, c + Vector3.up * (tank.WaterTop - 0.006f), Vector3.up, tank.Radius - 0.08f, 0.008f, 24);
            // 水：朝內的發光圓柱（後半圈在水母後面）
            InwardCylinder(water, c, tank.Radius - 0.012f, tank.BaseTop, tank.WaterTop, segments);
            // 碰撞體：膠囊（和底座一樣粗，從地板到頂蓋）
            var go = new GameObject(tank.Name);
            go.transform.SetParent(solids, false);
            go.transform.localPosition = c + Vector3.up * (tank.CapTop / 2f);
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.radius = tank.BaseRadius;
            capsule.height = Mathf.Max(tank.CapTop, 2f * tank.BaseRadius + 0.01f);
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

        /// <summary>
        /// 嵌在牆裡的水槽（任何一面牆）：發光的背板（上淺下深）、深色的內襯（上下、兩端）、上緣一條燈；玻璃和牆面切齊、窗框凸出牆面 3 公分。
        /// 碰撞體蓋住整個開口（牆的厚度那一段），名字是水槽的名字＋「的玻璃」。
        /// </summary>
        public static void WallTank(ApartmentParts parts, AquariumMaterials m, Transform solids, S.JellyTank tank)
        {
            Bounds w = tank.Water;
            Vector3 inward = tank.Inward;
            float depth = S.WallTankDepth;
            Vector3 glass = tank.GlassCenter;
            Vector3 back = glass - inward * depth;
            // 沿著牆的方向（水平）和寬、高
            Vector3 along = Mathf.Abs(inward.x) > 0.5f ? Vector3.forward : Vector3.right;
            float width = Mathf.Abs(Vector3.Dot(w.size, along));
            float height = w.size.y;
            float y0 = w.min.y, y1 = w.max.y;
            Vector3 mid = (glass + back) / 2f;
            // 發光的背板、內襯（上下、兩端）、上緣一條燈
            parts.Quad(m.JellyWater, back + inward * 0.001f, inward, new Vector2(width, height), new Rect(0f, 0f, 1f, 1f));
            parts.Box(m.JellyTankSide, new Vector3(mid.x, y0 - 0.01f, mid.z), Abs(along * width + inward * depth) + Vector3.up * 0.02f);
            parts.Box(m.JellyTankSide, new Vector3(mid.x, y1 + 0.01f, mid.z), Abs(along * width + inward * depth) + Vector3.up * 0.02f);
            foreach (float s in new[] { -1f, 1f })
                parts.Box(m.JellyTankSide, mid + along * s * (width / 2f + 0.01f), Abs(along * 0.02f + inward * depth) + Vector3.up * (height + 0.04f));
            Vector3 strip = back + inward * 0.10f + Vector3.up * (y1 - 0.006f - glass.y);
            parts.Box(m.JellyTopLight, new Vector3(strip.x, y1 - 0.006f, strip.z), Abs(along * (width - 0.2f) + inward * 0.06f) + Vector3.up * 0.008f);
            // 玻璃（和牆面切齊）、窗框（凸出牆面 3 公分）
            parts.Quad(m.JellyGlass, glass + inward * 0.001f, inward, new Vector2(width, height), new Rect(0f, 0f, 1f, 1f));
            Frame(parts, m, glass, inward, along, width, height);
            // 碰撞體：蓋住整個開口（牆的厚度那一段）
            float wallThickness = tank.Zone == AquariumZone.TankHall ? S.AcrylicThickness : S.HalfWall;
            ApartmentParts.Solid(solids, tank.Name + GlassSuffix, glass - inward * (wallThickness / 2f), Abs(along * width + inward * wallThickness) + Vector3.up * height);
        }

        /// <summary>嵌在牆裡的窗的框：四邊、凸出牆面 3 公分、寬 6 公分。glass 是玻璃的中心、inward 往房間裡、along 沿著牆。</summary>
        public static void Frame(ApartmentParts parts, AquariumMaterials m, Vector3 glass, Vector3 inward, Vector3 along, float width, float height)
        {
            const float fw = 0.06f, fd = 0.03f;
            Vector3 face = glass + inward * (fd / 2f);
            foreach (float s in new[] { -1f, 1f })
            {
                parts.Box(m.Trim, face + along * s * (width / 2f + fw / 2f), Abs(along * fw + inward * fd) + Vector3.up * (height + 2f * fw));
                parts.Box(m.Trim, face + Vector3.up * s * (height / 2f + fw / 2f), Abs(along * width + inward * fd) + Vector3.up * fw);
            }
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
    }
}
