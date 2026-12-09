using UnityEngine;
using UnityEngine.Rendering;
using S = Homebound.Runtime.Locations.AquariumSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 收尾的小魚缸牆（小魚缸的走廊的東牆，四個嵌在牆裡的小魚缸；小魚本身在 <see cref="AquariumFish"/>）：
    /// <list type="bullet">
    /// <item>每個魚缸：發光的背板（上淺下深的青藍色）、深色的內襯、上緣一條燈、玻璃（和牆面切齊）、窗框（凸出 3 公分）。</item>
    /// <item>缸裡的沙地、幾塊小岩石和珊瑚（扇形）：四個魚缸合成一個網格，用水下的著色器（和大水槽同一種，所以看起來一樣是「水裡」）。</item>
    /// </list>
    /// 碰撞體蓋住每個魚缸的開口（名字是魚缸的名字＋「的玻璃」）。沒有文字。
    /// </summary>
    public static class AquariumReefTanks
    {
        public const string InteriorRendererName = "小魚缸裡的沙地和岩石";

        public static void Build(ApartmentParts parts, ApartmentOwnedAssets owned, AquariumMaterials m, Transform group, Transform solids)
        {
            var interior = new AquariumMeshData();
            var random = new System.Random(20261211);
            foreach (S.ReefTank tank in S.ReefTanks)
            {
                Shell(parts, m, solids, tank);
                Interior(interior, tank, random);
            }
            var go = new GameObject(InteriorRendererName);
            go.transform.SetParent(group, false);
            go.AddComponent<MeshFilter>().sharedMesh = owned.Add(interior.Build("AquariumReefInterior"));
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = m.ReefUnderwater;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        static void Shell(ApartmentParts parts, AquariumMaterials m, Transform solids, S.ReefTank tank)
        {
            Bounds w = tank.Water;
            Vector3 inward = Vector3.left;
            Vector3 along = Vector3.forward;
            Vector3 glass = tank.GlassCenter;
            Vector3 back = glass - inward * S.ReefTankDepth;
            float width = S.ReefTankWidth, height = w.size.y;
            Vector3 mid = (glass + back) / 2f;
            parts.Quad(m.ReefWater, back + inward * 0.001f, inward, new Vector2(width, height), new Rect(0f, 0f, 1f, 1f));
            parts.Box(m.ReefTankSide, new Vector3(mid.x, w.min.y - 0.01f, mid.z), new Vector3(S.ReefTankDepth, 0.02f, width));
            parts.Box(m.ReefTankSide, new Vector3(mid.x, w.max.y + 0.01f, mid.z), new Vector3(S.ReefTankDepth, 0.02f, width));
            foreach (float s in new[] { -1f, 1f })
                parts.Box(m.ReefTankSide, mid + along * s * (width / 2f + 0.01f), new Vector3(S.ReefTankDepth, height + 0.04f, 0.02f));
            parts.Box(m.ReefTopLight, new Vector3(back.x + inward.x * 0.12f, w.max.y - 0.006f, mid.z), new Vector3(0.05f, 0.008f, width - 0.15f));
            parts.Quad(m.JellyGlass, glass + inward * 0.001f, inward, new Vector2(width, height), new Rect(0f, 0f, 1f, 1f));
            AquariumJellyTanks.Frame(parts, m, glass, inward, along, width, height);
            ApartmentParts.Solid(solids, tank.Name + AquariumJellyTanks.GlassSuffix, glass - inward * (S.HalfWall / 2f), new Vector3(S.HalfWall, height, width));
        }

        static Color Lin(float r, float g, float b) => new Color(r, g, b).linear;

        /// <summary>缸底的沙（微微起伏）、兩三塊小岩石、兩片小珊瑚（扇形，正面朝觀眾）。</summary>
        static void Interior(AquariumMeshData d, S.ReefTank tank, System.Random random)
        {
            Bounds w = tank.Water;
            float x0 = w.min.x + 0.01f, x1 = w.max.x - 0.01f, z0 = w.min.z + 0.01f, z1 = w.max.z - 0.01f;
            float floor = w.min.y + 0.05f;
            // 沙：一片小格子（往裡面慢慢升高）
            const int nx = 6, nz = 10;
            int start = d.VertexCount;
            Color sandLight = Lin(0.80f, 0.76f, 0.62f), sandDark = Lin(0.62f, 0.58f, 0.48f);
            for (int j = 0; j <= nz; j++)
            {
                for (int i = 0; i <= nx; i++)
                {
                    float x = Mathf.Lerp(x0, x1, (float)i / nx), z = Mathf.Lerp(z0, z1, (float)j / nz);
                    float back01 = Mathf.InverseLerp(w.min.x, w.max.x, x);
                    float y = floor + 0.06f * back01 + 0.008f * Mathf.Sin(z * 17f + x * 9f);
                    d.Add(new Vector3(x, y, z), Vector3.up, Color.Lerp(sandDark, sandLight, 0.5f + 0.5f * Mathf.Sin(x * 23f + z * 11f)), Vector2.zero);
                }
            }
            for (int j = 0; j < nz; j++)
            {
                for (int i = 0; i < nx; i++)
                {
                    int a = start + j * (nx + 1) + i, b = a + 1, c = a + nx + 2, e = a + nx + 1;
                    Vector3 below = (d.Vertices[a] + d.Vertices[c]) / 2f + Vector3.down;
                    AquariumTank.FacingAway(d, a, b, c, below);
                    AquariumTank.FacingAway(d, a, c, e, below);
                }
            }
            d.RecalculateNormals(start);
            // 小岩石：靠後面（遠離玻璃）
            int rocks = 2 + random.Next(2);
            for (int k = 0; k < rocks; k++)
            {
                float z = Mathf.Lerp(z0 + 0.15f, z1 - 0.15f, (float)random.NextDouble());
                float x = Mathf.Lerp(w.center.x + 0.02f, x1 - 0.08f, (float)random.NextDouble());
                var r = new Vector3(0.08f + 0.06f * (float)random.NextDouble(), 0.08f + 0.10f * (float)random.NextDouble(), 0.08f + 0.05f * (float)random.NextDouble());
                AquariumTank.Rock(d, new Vector3(x, 0f, z), r, 3f * k + tank.CenterZ, floor + 0.03f);
            }
            // 珊瑚（扇形，正面朝 −X：朝觀眾）
            Color[] colors = { new Color(0.85f, 0.45f, 0.50f), new Color(0.95f, 0.70f, 0.40f), new Color(0.70f, 0.50f, 0.85f) };
            for (int k = 0; k < 2; k++)
            {
                float z = Mathf.Lerp(z0 + 0.2f, z1 - 0.2f, k == 0 ? 0.25f : 0.75f) + 0.05f * (float)random.NextDouble();
                var basePoint = new Vector3(x1 - 0.12f, floor + 0.05f, z);
                AquariumTank.FanFacing(d, basePoint, 0.16f + 0.06f * (float)random.NextDouble(), colors[random.Next(colors.Length)], Vector3.left);
            }
        }
    }
}
