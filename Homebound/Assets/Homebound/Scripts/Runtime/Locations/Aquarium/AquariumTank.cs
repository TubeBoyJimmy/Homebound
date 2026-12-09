using UnityEngine;
using UnityEngine.Rendering;
using S = Homebound.Runtime.Locations.AquariumSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 大水槽的裡面（魚在 <see cref="AquariumFish"/>）：便宜的做法，沒有即時反射、即時折射、後製。
    /// <list type="bullet">
    /// <item>沙地（往後慢慢升高）、後壁和側壁（凹凸的岩壁）、岩石（變形的球）、幾片海扇：合成一個網格，用水下的著色器
    /// （<see cref="AquariumMaterials.UnderwaterShaderName"/>）：遠的東西混進水的顏色，看起來是有深度的藍色漸層；朝上的面有會動的水波光影。</item>
    /// <item>水面（從窗口往上看得到的底面，亮亮的波紋）、幾道從水面斜斜照下來的光束：加亮的半透明片（<see cref="AquariumMaterials.GlowShaderName"/>）。</item>
    /// <item>大水槽廳地上靠水槽那一半的水波光影：同一個著色器的另一種用法，放在展示廳的群組。</item>
    /// </list>
    /// 第三版：水槽從 10 × 7 m 變成 18 × 9 m、水深 5.7 m；岩石、海扇、光束跟著重新排（都避開大動物游的範圍，見 AquariumSpec.Animals）。
    /// 全部不投影子；網格、材質都登記到 OwnedAssets。
    /// </summary>
    public static class AquariumTank
    {
        public const string GroupName = "Tank";
        public const string InteriorRendererName = "水槽的岩石和沙地";
        public const string SurfaceRendererName = "水面";
        public const string ShaftsRendererName = "光束";
        public const string FloorRipplesName = "地上的水波光";

        /// <summary>地上的水波光影從哪裡開始（z，往水槽越來越亮）：約會長凳後面一點開始。</summary>
        public const float FloorRipplesFromZ = 16.5f;

        public static Transform Build(Transform root, Transform hall, ApartmentOwnedAssets owned, AquariumMaterials m, System.Random random)
        {
            Transform group = ApartmentParts.Group(root, GroupName);
            var d = new AquariumMeshData();
            Sand(d);
            Walls(d);
            foreach ((Vector3 c, Vector3 r, float seed) in Rocks) Rock(d, c, r, seed, SandHeight(c.x, c.z));
            foreach ((Vector3 c, float size, Color color) in Fans) FanFacing(d, c, size, color, Vector3.back);
            // 光束的下端會擺動：包圍盒左右、上下放大一點（前後不放大，不會伸到壓克力前面）
            Bounds water = S.TankWater;
            water.Expand(new Vector3(1.0f, 1.0f, 0f));
            Add(group, InteriorRendererName, owned.Add(d.Build("AquariumTankInterior")), m.Underwater);
            Add(group, SurfaceRendererName, owned.Add(Surface()), m.WaterSurface);
            Add(group, ShaftsRendererName, owned.Add(Shafts(random, water)), m.GodRays);
            Add(hall, FloorRipplesName, owned.Add(FloorRipples()), m.FloorCaustics);
            return group;
        }

        static void Add(Transform parent, string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        /// <summary>平滑的起伏（幾個正弦疊起來，大約 −1 到 1）：岩石的凹凸、沙地的波紋、顏色的變化。</summary>
        public static float Lumps(Vector3 p, float seed)
        {
            return 0.5f * Mathf.Sin(p.x * 3.1f + seed) * Mathf.Sin(p.z * 2.7f + 1.3f * seed)
                + 0.3f * Mathf.Sin(p.y * 4.3f + p.x * 1.7f + 2.1f * seed)
                + 0.2f * Mathf.Sin((p.x + p.z) * 7.9f + 0.7f * seed) * Mathf.Sin(p.y * 6.1f - seed);
        }

        static Color Lin(float r, float g, float b) => new Color(r, g, b).linear;

        /// <summary>加一個三角形，正面朝遠離 point 的那一側。</summary>
        public static void FacingAway(AquariumMeshData d, int a, int b, int c, Vector3 point)
        {
            Vector3 pa = d.Vertices[a], pb = d.Vertices[b], pc = d.Vertices[c];
            Vector3 n = Vector3.Cross(pb - pa, pc - pa);
            if (Vector3.Dot(n, (pa + pb + pc) / 3f - point) >= 0f) d.Triangle(a, b, c);
            else d.Triangle(a, c, b);
        }

        /// <summary>沙地在 (x, z) 的高度：前緣比窗的下緣低、往後慢慢升高、兩側靠牆的地方也高一點。</summary>
        public static float SandHeight(float x, float z)
        {
            float back01 = Mathf.Clamp01((z - S.WaterFrontZ) / S.TankLength);
            float side = Mathf.Max(0f, Mathf.Abs(x) - (S.HalfTankWidth - 1.6f));
            return S.TankFloorY + 0.03f * (Lumps(new Vector3(x, 0f, z) * 0.8f, 1.7f) + 1f) + 0.40f * back01 * back01 + 0.10f * side;
        }

        static void Sand(AquariumMeshData d)
        {
            const float step = 0.30f;
            int nx = Mathf.RoundToInt(S.TankWidth / step), nz = Mathf.RoundToInt(S.TankLength / step);
            int start = d.VertexCount;
            Color sandLight = Lin(0.58f, 0.55f, 0.45f), sandDark = Lin(0.42f, 0.40f, 0.35f);
            for (int j = 0; j <= nz; j++)
            {
                for (int i = 0; i <= nx; i++)
                {
                    float x = -S.HalfTankWidth + i * (S.TankWidth / nx), z = S.WaterFrontZ + j * (S.TankLength / nz);
                    float tone = 0.5f + 0.5f * Lumps(new Vector3(x * 0.6f, 0f, z * 0.6f), 4.2f);
                    d.Add(new Vector3(x, SandHeight(x, z), z), Vector3.up, Color.Lerp(sandDark, sandLight, tone), Vector2.zero);
                }
            }
            for (int j = 0; j < nz; j++)
            {
                for (int i = 0; i < nx; i++)
                {
                    int a = start + j * (nx + 1) + i, b = a + 1, c = a + nx + 2, e = a + nx + 1;
                    Vector3 below = (d.Vertices[a] + d.Vertices[c]) / 2f + Vector3.down;
                    FacingAway(d, a, b, c, below);
                    FacingAway(d, a, c, e, below);
                }
            }
            d.RecalculateNormals(start);
        }

        /// <summary>後壁、兩側的壁（往水裡凹凸的岩壁）和水面上方的蓋子：遠，所以幾乎都是水的顏色。</summary>
        static void Walls(AquariumMeshData d)
        {
            Color rockA = Lin(0.30f, 0.31f, 0.31f), rockB = Lin(0.40f, 0.37f, 0.33f);
            float y0 = 0.15f, y1 = S.WaterSurfaceY + 0.35f;
            // 後壁：往 −z 凹凸
            Grid(d, 60, 24, (u, v) =>
            {
                float x = Mathf.Lerp(-S.HalfTankWidth, S.HalfTankWidth, u), y = Mathf.Lerp(y0, y1, v);
                float bump = 0.22f * (Lumps(new Vector3(x, y, 0f) * 0.7f, 0.9f) + 1f);
                return new Vector3(x, y, S.TankBackZ - bump);
            }, new Vector3(0f, 0f, 1f), rockA, rockB);
            // 兩側的壁：往水槽中間凹凸
            foreach (float s in new[] { -1f, 1f })
            {
                float side = s;
                Grid(d, 30, 24, (u, v) =>
                {
                    float z = Mathf.Lerp(S.Depth + 0.05f, S.TankBackZ, u), y = Mathf.Lerp(y0, y1, v);
                    float bump = 0.20f * (Lumps(new Vector3(z, y, side) * 0.7f, 2.3f + side) + 1f);
                    return new Vector3(side * (S.HalfTankWidth - bump), y, z);
                }, new Vector3(side, 0f, 0f), rockA, rockB);
            }
            // 水面上方的蓋子（從窗口斜著往上看時，水面後面不是空的）
            Color lid = Lin(0.10f, 0.12f, 0.14f);
            int start = d.VertexCount;
            d.Add(new Vector3(-S.HalfTankWidth, y1, S.Depth + 0.05f), Vector3.down, lid, Vector2.zero);
            d.Add(new Vector3(S.HalfTankWidth, y1, S.Depth + 0.05f), Vector3.down, lid, Vector2.zero);
            d.Add(new Vector3(S.HalfTankWidth, y1, S.TankBackZ), Vector3.down, lid, Vector2.zero);
            d.Add(new Vector3(-S.HalfTankWidth, y1, S.TankBackZ), Vector3.down, lid, Vector2.zero);
            var above = new Vector3(0f, y1 + 1f, (S.WaterFrontZ + S.TankBackZ) / 2f);
            FacingAway(d, start, start + 1, start + 2, above);
            FacingAway(d, start, start + 2, start + 3, above);
        }

        /// <summary>一片格子曲面：position(u, v) 給位置，outside 是背面的方向（正面朝反方向，也就是朝水槽裡）。</summary>
        static void Grid(AquariumMeshData d, int nu, int nv, System.Func<float, float, Vector3> position, Vector3 outside, Color a, Color b)
        {
            int start = d.VertexCount;
            for (int j = 0; j <= nv; j++)
            {
                for (int i = 0; i <= nu; i++)
                {
                    Vector3 p = position((float)i / nu, (float)j / nv);
                    float tone = 0.5f + 0.5f * Lumps(p * 1.3f, 5.1f);
                    d.Add(p, -outside, Color.Lerp(a, b, tone), Vector2.zero);
                }
            }
            for (int j = 0; j < nv; j++)
            {
                for (int i = 0; i < nu; i++)
                {
                    int p0 = start + j * (nu + 1) + i, p1 = p0 + 1, p2 = p0 + nu + 2, p3 = p0 + nu + 1;
                    Vector3 behind = (d.Vertices[p0] + d.Vertices[p2]) / 2f + outside;
                    FacingAway(d, p0, p1, p2, behind);
                    FacingAway(d, p0, p2, p3, behind);
                }
            }
            d.RecalculateNormals(start);
        }

        /// <summary>
        /// 岩石（中心的 x、z，半徑 x、y、z，凹凸的種子）：後壁前的一排礁岩、兩側靠牆的岩石、窗前兩個角落的矮石頭。
        /// 都避開魚和大動物游的範圍（大動物的路線見 AquariumSpec.Animals：最大的圈 x ±7.0、z 27.7–34.1、最低的魟魚離沙地 0.25 m 以上）。
        /// 中心的 y 由沙地的高度決定（埋一半）。
        /// </summary>
        public static readonly (Vector3 Center, Vector3 Radius, float Seed)[] Rocks =
        {
            (new Vector3(-7.6f, 0f, 34.5f), new Vector3(1.3f, 2.4f, 0.8f), 0.3f),
            (new Vector3(-5.6f, 0f, 34.7f), new Vector3(1.0f, 1.5f, 0.6f), 1.1f),
            (new Vector3(-3.6f, 0f, 34.8f), new Vector3(0.8f, 0.9f, 0.5f), 2.0f),
            (new Vector3(-1.6f, 0f, 34.75f), new Vector3(1.0f, 1.2f, 0.55f), 2.7f),
            (new Vector3(0.6f, 0f, 34.8f), new Vector3(0.9f, 1.0f, 0.5f), 3.1f),
            (new Vector3(2.6f, 0f, 34.7f), new Vector3(1.1f, 1.7f, 0.6f), 3.5f),
            (new Vector3(4.8f, 0f, 34.6f), new Vector3(1.0f, 1.3f, 0.6f), 3.9f),
            (new Vector3(7.4f, 0f, 34.4f), new Vector3(1.4f, 2.6f, 0.9f), 4.2f),
            (new Vector3(-8.3f, 0f, 31.2f), new Vector3(0.6f, 1.4f, 0.9f), 5.0f),
            (new Vector3(8.3f, 0f, 29.8f), new Vector3(0.55f, 1.1f, 0.8f), 5.8f),
            (new Vector3(-7.4f, 0f, 27.4f), new Vector3(0.50f, 0.32f, 0.40f), 6.6f),
            (new Vector3(7.2f, 0f, 27.3f), new Vector3(0.45f, 0.28f, 0.35f), 7.3f),
            (new Vector3(-4.6f, 0f, 27.2f), new Vector3(0.28f, 0.12f, 0.22f), 8.1f),
            (new Vector3(3.8f, 0f, 27.3f), new Vector3(0.32f, 0.15f, 0.24f), 8.9f),
        };

        /// <summary>一塊岩石：中心的 (x, z)、三個方向的半徑、凹凸的種子；floor 是它底下的地面高度（埋一半）。</summary>
        public static void Rock(AquariumMeshData d, Vector3 c, Vector3 r, float seed, float floor)
        {
            const int around = 14, bands = 8;
            var center = new Vector3(c.x, floor + r.y * 0.30f, c.z);
            Color dark = Lin(0.26f, 0.25f, 0.24f), light = Lin(0.46f, 0.42f, 0.36f), moss = Lin(0.30f, 0.36f, 0.26f);
            int start = d.VertexCount;
            int top = -1, bottom = -1;
            var rings = new int[bands - 1][];
            for (int band = 0; band <= bands; band++)
            {
                float phi = band * Mathf.PI / bands;
                if (band == 0 || band == bands)
                {
                    var dir = band == 0 ? Vector3.up : Vector3.down;
                    Vector3 p = RockPoint(center, r, dir, seed, floor);
                    int idx = d.Add(p, dir, light, Vector2.zero);
                    if (band == 0) top = idx;
                    else bottom = idx;
                    continue;
                }
                rings[band - 1] = new int[around];
                for (int k = 0; k < around; k++)
                {
                    float theta = k * 2f * Mathf.PI / around;
                    var dir = new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(theta));
                    Vector3 p = RockPoint(center, r, dir, seed, floor);
                    float tone = 0.5f + 0.5f * Lumps(p * 2.2f, seed + 3f);
                    Color col = Color.Lerp(dark, light, tone);
                    if (dir.y > 0.55f) col = Color.Lerp(col, moss, 0.35f);
                    rings[band - 1][k] = d.Add(p, dir, col, Vector2.zero);
                }
            }
            for (int k = 0; k < around; k++)
            {
                int j = (k + 1) % around;
                FacingAway(d, top, rings[0][k], rings[0][j], center);
                for (int band = 0; band + 1 < rings.Length; band++)
                {
                    FacingAway(d, rings[band][k], rings[band][j], rings[band + 1][j], center);
                    FacingAway(d, rings[band][k], rings[band + 1][j], rings[band + 1][k], center);
                }
                FacingAway(d, bottom, rings[rings.Length - 1][k], rings[rings.Length - 1][j], center);
            }
            d.RecalculateNormals(start);
        }

        /// <summary>岩石表面的一點：橢球加上凹凸，埋進沙裡的部分壓平在沙面下一點。</summary>
        static Vector3 RockPoint(Vector3 center, Vector3 r, Vector3 dir, float seed, float floor)
        {
            float bump = 1f + 0.20f * Lumps(dir * 2.0f, seed) + 0.08f * Lumps(dir * 5.0f, seed * 1.7f);
            Vector3 p = center + Vector3.Scale(dir, r) * bump;
            p.y = Mathf.Max(p.y, floor - 0.05f);
            return p;
        }

        /// <summary>幾片海扇（後面的礁岩上；正面朝觀眾，兩面都做）：位置、大小、顏色。</summary>
        public static readonly (Vector3 Base, float Size, Color Color)[] Fans =
        {
            (new Vector3(-6.2f, 1.70f, 34.05f), 0.60f, new Color(0.62f, 0.38f, 0.42f)),
            (new Vector3(-2.8f, 0.95f, 34.35f), 0.40f, new Color(0.66f, 0.52f, 0.34f)),
            (new Vector3(0.2f, 1.25f, 34.25f), 0.48f, new Color(0.60f, 0.36f, 0.46f)),
            (new Vector3(3.2f, 1.75f, 34.05f), 0.55f, new Color(0.64f, 0.48f, 0.32f)),
            (new Vector3(6.6f, 2.20f, 33.85f), 0.58f, new Color(0.58f, 0.40f, 0.50f)),
        };

        /// <summary>一片扇形（海扇、珊瑚）：根部、大小、顏色、正面朝哪裡（水平方向）；兩面都做。</summary>
        public static void FanFacing(AquariumMeshData d, Vector3 basePoint, float size, Color color, Vector3 facing)
        {
            Color c = color.linear;
            const int segments = 10;
            Vector3 normal = new Vector3(facing.x, 0f, facing.z).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, normal).normalized;
            foreach (float face in new[] { -1f, 1f })
            {
                Vector3 n = normal * face;
                int center = d.Add(basePoint, n, c, Vector2.zero);
                int first = d.VertexCount;
                for (int k = 0; k <= segments; k++)
                {
                    float a = Mathf.PI * (0.1f + 0.8f * k / segments);
                    Vector3 p = basePoint + side * (Mathf.Cos(a) * size * 0.55f) + Vector3.up * (Mathf.Sin(a) * size) + normal * (0.02f * Mathf.Sin(k * 1.7f));
                    d.Add(p, n, c, Vector2.zero);
                }
                Vector3 behind = basePoint + Vector3.up * (size * 0.5f) - n;
                for (int k = 0; k < segments; k++) FacingAway(d, center, first + k, first + k + 1, behind);
            }
        }

        // ---- 水面、光束、地上的水波光 ----

        /// <summary>水面（從下面看的那一面）：整個水槽的頂。</summary>
        static Mesh Surface()
        {
            var d = new AquariumMeshData();
            float y = S.WaterSurfaceY;
            d.Add(new Vector3(-S.HalfTankWidth, y, S.WaterFrontZ), Vector3.down, Color.white, new Vector2(0f, 0f));
            d.Add(new Vector3(S.HalfTankWidth, y, S.WaterFrontZ), Vector3.down, Color.white, new Vector2(1f, 0f));
            d.Add(new Vector3(S.HalfTankWidth, y, S.TankBackZ), Vector3.down, Color.white, new Vector2(1f, 1f));
            d.Add(new Vector3(-S.HalfTankWidth, y, S.TankBackZ), Vector3.down, Color.white, new Vector2(0f, 1f));
            d.Triangle(0, 2, 1);
            d.Triangle(0, 3, 2);
            return d.Build("AquariumWaterSurface");
        }

        /// <summary>光束的寬度倍數（第二版加寬，從長凳看比較明顯）。</summary>
        public const float ShaftWidthScale = 1.3f;

        /// <summary>
        /// 十道光束：從水面斜斜往下（光從後上方來），上窄下寬；每一道自己的相位（uv1.x），合成一個網格一次畫完。
        /// uv：x 是橫的 0–1、y 從下（0）到上（1）。
        /// </summary>
        static Mesh Shafts(System.Random random, Bounds bounds)
        {
            var d = new AquariumMeshData();
            float[] xs = { -7.4f, -5.8f, -4.1f, -2.5f, -0.9f, 0.7f, 2.4f, 4.0f, 5.6f, 7.2f };
            foreach (float x in xs)
            {
                float z = S.WaterFrontZ + 2.4f + 5.6f * (float)random.NextDouble();
                float width = (0.8f + 0.6f * (float)random.NextDouble()) * ShaftWidthScale;
                float phase = (float)random.NextDouble() * 2f * Mathf.PI;
                var top = new Vector3(x, S.WaterSurfaceY, z);
                var bottom = new Vector3(x + 0.6f, 0.80f, z - 0.9f);
                var uv1 = new Vector4(phase, 0f, 0f, 0f);
                int a = d.Add(bottom + Vector3.left * width * 0.62f, Vector3.back, Color.white, new Vector2(0f, 0f), uv1);
                int b = d.Add(bottom + Vector3.right * width * 0.62f, Vector3.back, Color.white, new Vector2(1f, 0f), uv1);
                int c = d.Add(top + Vector3.right * width * 0.35f, Vector3.back, Color.white, new Vector2(1f, 1f), uv1);
                int e = d.Add(top + Vector3.left * width * 0.35f, Vector3.back, Color.white, new Vector2(0f, 1f), uv1);
                d.Triangle(a, e, c);
                d.Triangle(a, c, b);
            }
            return d.Build("AquariumLightShafts", bounds);
        }

        /// <summary>大水槽廳地上的水波光影：從約會長凳後面（uv.y = 0）到壓克力（uv.y = 1），越靠近水槽越亮。</summary>
        static Mesh FloorRipples()
        {
            var d = new AquariumMeshData();
            const float y = 0.004f;
            float x0 = -S.HalfWidth + 0.4f, x1 = S.HalfWidth - 0.4f;
            float z0 = FloorRipplesFromZ, z1 = S.Depth - 0.03f;
            d.Add(new Vector3(x0, y, z0), Vector3.up, Color.white, new Vector2(0f, 0f));
            d.Add(new Vector3(x1, y, z0), Vector3.up, Color.white, new Vector2(1f, 0f));
            d.Add(new Vector3(x1, y, z1), Vector3.up, Color.white, new Vector2(1f, 1f));
            d.Add(new Vector3(x0, y, z1), Vector3.up, Color.white, new Vector2(0f, 1f));
            d.Triangle(0, 3, 2);
            d.Triangle(0, 2, 1);
            return d.Build("AquariumFloorRipples");
        }
    }
}
