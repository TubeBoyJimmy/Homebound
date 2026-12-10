using System.Collections.Generic;
using UnityEngine;
using S = Homebound.Runtime.Locations.HillTrailSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 山上的步道的地面：
    /// <list type="bullet">
    /// <item>地形（看得到的景）：步道、起點的平台、空地、觀景台後方是平的（y = 0），往外照 <see cref="HillTrailSpec.GroundHeight"/> 慢慢變低。
    /// 三層網格：步道附近每 0.5 公尺一點（<see cref="CoreRect"/>）、稜線兩側每 1.5 公尺（<see cref="MidRect"/>）、更遠的山坡每 12 公尺（<see cref="FarRect"/>）；
    /// 粗的網格把細的那一塊空出來，交界上細的網格的點照粗的網格內插，接得起來、沒有縫。</item>
    /// <item>步道的土和落葉的地面畫在同一個網格上（頂點上的「步道的比例」），樹冠底下的地面有光斑（頂點上的「頭上樹冠的濃淡」）；
    /// 空地是偏黃綠的草地。遠的山坡是樹冠的紋理（遠景模式）。</item>
    /// <item>步道的細節（URP Lit）：起點後面往下的圓木階梯和扶手的繩、步道邊的土留め（橫放的圓木）、橫過步道的樹根、路邊的石頭。
    /// 都低於 0.2 公尺或在可走範圍外，沒有碰撞體。</item>
    /// </list>
    /// </summary>
    public static class HillTrailTerrain
    {
        /// <summary>步道附近的細網格（x、y 是世界的 x、z）：每 <see cref="CoreStep"/> 公尺一點。</summary>
        public static readonly Rect CoreRect = Rect.MinMaxRect(-9f, -6f, 9f, 51f);
        public const float CoreStep = 0.5f;
        /// <summary>稜線兩側的網格：每 1.5 公尺一點（邊界剛好落在細網格的邊界上）。</summary>
        public static readonly Rect MidRect = Rect.MinMaxRect(-36f, -24f, 36f, 72f);
        public const float MidStep = 1.5f;
        /// <summary>更遠的山坡：每 12 公尺一點，一直到山腳的平地。</summary>
        public static readonly Rect FarRect = Rect.MinMaxRect(-336f, -312f, 336f, 360f);
        public const float FarStep = 12f;
        /// <summary>地形最低到這裡（城市的地面 <see cref="HillTrailSpec.PlainY"/> 再低一點：城市的地面蓋在上面，不會互相閃爍）。</summary>
        public const float TerrainFloor = S.PlainY - 0.4f;

        /// <summary>地形的高度（三層網格共用；比山腳的平地低的地方停在 <see cref="TerrainFloor"/>）。</summary>
        public static float Height(float x, float z) => Mathf.Max(S.GroundHeight(x, z), TerrainFloor);

        public static void Build(HillTrailContext c, IReadOnlyList<(Vector3 center, float radius)> crowns)
        {
            HillTrailMaterials m = c.M;
            // 細網格：步道的比例、空地的草、樹冠的光斑
            c.Nature(m.Ground, Vector3.zero).AddTerrain(CoreRect.xMin, CoreRect.xMax, CoreRect.yMin, CoreRect.yMax, CoreStep,
                (x, z) => EdgeHeight(x, z, CoreRect, MidStep), (x, z) => Paint(x, z, crowns));
            // 稜線兩側：落葉的地面（空出細網格那一塊）；交界照遠的網格內插
            foreach (Rect part in Split(MidRect, 4))
            {
                var center = new Vector3(part.center.x, 0f, part.center.y);
                c.Nature(m.Ground, center).AddTerrain(part.xMin, part.xMax, part.yMin, part.yMax, MidStep,
                    (x, z) => EdgeHeight(x, z, MidRect, FarStep), (x, z) => Paint(x, z, crowns), (x, z) => CoreRect.Contains(new Vector2(x, z)));
            }
            // 遠的山坡：樹冠的紋理（遠景模式），顏色一片一片不一樣
            c.Far(m.FarLand).AddTerrain(FarRect.xMin, FarRect.xMax, FarRect.yMin, FarRect.yMax, FarStep, Height,
                (x, z) => (FarColor(x, z), 0f, 0f), (x, z) => MidRect.Contains(new Vector2(x, z)));
            BuildStairs(c);
            BuildEdgeLogs(c);
            BuildRoots(c);
            BuildRocks(c);
        }

        /// <summary>把一塊長方形切成 n × n 塊（每一塊自己一個網格，視錐剔除得掉看不到的那幾塊）。</summary>
        static IEnumerable<Rect> Split(Rect r, int n)
        {
            float w = r.width / n, h = r.height / n;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                    yield return new Rect(r.xMin + i * w, r.yMin + j * h, w, h);
        }

        /// <summary>
        /// 細的網格在交界上的高度：照外面那一層（每 outerStep 公尺一點）的兩個點內插，兩層網格的邊完全一樣（沒有 T 形接縫的裂縫）；
        /// 交界以外照常。
        /// </summary>
        static float EdgeHeight(float x, float z, Rect rect, float outerStep)
        {
            const float eps = 1e-3f;
            bool onX = Mathf.Abs(x - rect.xMin) < eps || Mathf.Abs(x - rect.xMax) < eps;
            bool onZ = Mathf.Abs(z - rect.yMin) < eps || Mathf.Abs(z - rect.yMax) < eps;
            if (onX && !onZ)
            {
                float z0 = rect.yMin + Mathf.Floor((z - rect.yMin) / outerStep + eps) * outerStep;
                return Mathf.Lerp(Height(x, z0), Height(x, z0 + outerStep), (z - z0) / outerStep);
            }
            if (onZ && !onX)
            {
                float x0 = rect.xMin + Mathf.Floor((x - rect.xMin) / outerStep + eps) * outerStep;
                return Mathf.Lerp(Height(x0, z), Height(x0 + outerStep, z), (x - x0) / outerStep);
            }
            return Height(x, z);
        }

        /// <summary>地面的顏色、步道的比例、頭上樹冠的濃淡。</summary>
        static (Color color, float path, float canopy) Paint(float x, float z, IReadOnlyList<(Vector3 center, float radius)> crowns)
        {
            float path = PathWeight(x, z);
            var p = new Vector2(x, z);
            Color tint = Color.white;
            // 空地：草地（偏黃綠，秋天有點乾）；步道經過的地方是土
            if (S.Clearing.Contains(p))
            {
                float edge = Mathf.Min(Mathf.Min(x - S.Clearing.xMin, S.Clearing.xMax - x), Mathf.Min(z - S.Clearing.yMin, S.Clearing.yMax - z));
                float grass = Mathf.Clamp01(edge / 1.2f);
                float patch = HomeStreetMaterials.Fbm(x / 23f, z / 23f, 3, 2, 77);
                tint = Color.Lerp(Color.white, new Color(0.78f, 0.90f, 0.55f) * (0.92f + patch * 0.2f), grass);
            }
            // 斜坡上一點一點的苔蘚；離步道越遠的斜坡越暗（樹冠底下的林床，從上面看是樹冠之間的暗處）
            float mottle = HomeStreetMaterials.Fbm(x / 17f, z / 17f, 3, 2, 31);
            tint *= 0.92f + mottle * 0.16f;
            tint *= Mathf.Lerp(1f, 0.42f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5f, 22f, S.DistanceToFlat(x, z))));
            float canopy = crowns != null && Mathf.Abs(x) < 24f ? HillTrailPlanting.CanopyOver(crowns, x, z) : 0f;
            return (tint, path, canopy);
        }

        /// <summary>步道的比例（1 是步道的土、0 是落葉的地面）：步道的中心線兩側、起點的平台、往下的階梯、木椅的小凹處。</summary>
        public static float PathWeight(float x, float z)
        {
            var q = new Vector2(x, z);
            float best = float.PositiveInfinity;
            for (int i = 1; i < S.TrailLine.Length; i++)
            {
                var a = new Vector2(S.TrailLine[i - 1].x, S.TrailLine[i - 1].z);
                var b = new Vector2(S.TrailLine[i].x, S.TrailLine[i].z);
                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(q, a + ab * t));
            }
            // 邊緣不是一條直線：落葉一點一點蓋上來
            float ragged = (HomeStreetMaterials.Fbm(x / 3f, z / 3f, 4, 2, 13) - 0.5f) * 0.5f;
            float w = Mathf.InverseLerp(S.TrailHalfWidth + 0.3f + ragged, S.TrailHalfWidth - 0.25f + ragged, best);
            if (Inside(S.Landing, x, z, 0.15f)) w = Mathf.Max(w, 0.9f);
            if (Inside(S.RestNiche, x, z, 0.1f)) w = Mathf.Max(w, 0.65f);
            // 往下的階梯
            if (z < -0.2f && z > -6f && Mathf.Abs(x) < S.StairHalfWidth + 0.1f) w = Mathf.Max(w, 0.85f);
            return Mathf.Clamp01(w);
        }

        static bool Inside(Rect r, float x, float z, float margin) =>
            x > r.xMin + margin && x < r.xMax - margin && z > r.yMin + margin && z < r.yMax - margin;

        /// <summary>遠的山坡的顏色（乘上樹冠的紋理）：一大片一大片的森林，有的偏黃、有的偏紅褐、有的是杉的深綠。</summary>
        static Color FarColor(float x, float z)
        {
            float patch = HomeStreetMaterials.Fbm(x / 400f + 0.5f, z / 400f + 0.5f, 4, 3, 53);
            float cedar = HomeStreetMaterials.Fbm(x / 300f + 0.2f, z / 300f + 0.7f, 3, 2, 59);
            Color c = Color.Lerp(new Color(0.95f, 0.98f, 0.92f), new Color(1.08f, 0.92f, 0.78f), patch);
            if (cedar > 0.62f) c = Color.Lerp(c, new Color(0.62f, 0.78f, 0.66f), Mathf.Clamp01((cedar - 0.62f) * 6f));
            return c;
        }

        // ---- 往下的圓木階梯（爬上來的那條路） ----

        /// <summary>
        /// 起點的平台後面往下的階梯：每一階一根橫放的圓木（直徑 15 公分）、兩支木樁；右手邊一排矮柱子和繩子當扶手（推估）。
        /// 只是景（可走範圍從 z = 0.35 開始），走不到。
        /// </summary>
        static void BuildStairs(HillTrailContext c)
        {
            HillTrailMaterials m = c.M;
            for (int i = 0; i < S.StairSteps; i++)
            {
                float z = -0.3f - i * S.StairTread;
                float top = -i * S.StairRise;
                Vector3 at = new Vector3(0f, top, z);
                HomeStreetMeshBuilder bark = c.Mesh(m.LogBark, at);
                float wobble = Mathf.Sin(i * 1.7f) * 0.06f;
                bark.AddCylinder(new Vector3(-S.StairHalfWidth, top - 0.075f, z + wobble), new Vector3(S.StairHalfWidth, top - 0.075f, z - wobble), 0.075f, 0.07f, 10, true, true);
                foreach (float side in new[] { -1f, 1f })
                    c.Mesh(m.LogBark, at).AddCylinder(new Vector3(side * (S.StairHalfWidth - 0.12f), top - 0.3f, z + 0.1f), new Vector3(side * (S.StairHalfWidth - 0.12f), top + 0.02f, z + 0.1f), 0.03f, 0.03f, 6);
            }
            // 扶手：右手邊（+X）的矮柱子和兩條繩子
            float railX = S.StairHalfWidth + 0.25f;
            Vector3 previous = Vector3.zero;
            for (int i = 0; i <= 4; i++)
            {
                float z = -0.2f - i * 0.9f;
                float y = Height(railX, z);
                var bottom = new Vector3(railX, y - 0.2f, z);
                var head = new Vector3(railX, y + 0.85f, z);
                c.Mesh(m.Timber, head).AddBoxMinMax(railX - 0.045f, railX + 0.045f, bottom.y, head.y, z - 0.045f, z + 0.045f, bottom: false);
                if (i > 0)
                {
                    c.Mesh(m.Rope, head).AddWire(previous, head + Vector3.down * 0.05f, 0.08f, 0.012f, 6, 5);
                    c.Mesh(m.Rope, head).AddWire(previous + Vector3.down * 0.4f, head + Vector3.down * 0.45f, 0.06f, 0.012f, 6, 5);
                }
                previous = head + Vector3.down * 0.05f;
            }
        }

        // ---- 步道邊的土留め、樹根、石頭 ----

        /// <summary>步道邊的土留め（橫放的圓木，直徑 14 公分，一半埋在土裡）：起點的平台的兩側、步道的幾段邊。</summary>
        static void BuildEdgeLogs(HillTrailContext c)
        {
            HillTrailMaterials m = c.M;
            (Vector3 a, Vector3 b)[] logs =
            {
                (new Vector3(-1.45f, 0f, -0.2f), new Vector3(-1.45f, 0f, 3.0f)),
                (new Vector3(1.45f, 0f, -0.2f), new Vector3(1.45f, 0f, 1.9f)),
                (new Vector3(-1.05f, 0f, 3.4f), new Vector3(-1.02f, 0f, 9.6f)),
                (new Vector3(1.05f, 0f, 4.2f), new Vector3(1.04f, 0f, 8.2f)),
                (new Vector3(-1.05f, 0f, 12.9f), new Vector3(-1.0f, 0f, 14.6f)),
                (new Vector3(0.95f, 0f, 38.0f), new Vector3(0.95f, 0f, 42.6f)),
                (new Vector3(-0.95f, 0f, 38.4f), new Vector3(-0.95f, 0f, 42.8f)),
            };
            foreach ((Vector3 a, Vector3 b) in logs)
            {
                Vector3 mid = (a + b) / 2f;
                c.Mesh(m.LogBark, mid).AddCylinder(a + Vector3.up * 0.02f, b + Vector3.up * 0.02f, 0.07f, 0.065f, 9, true, true);
                // 端頭的木樁
                c.Mesh(m.LogBark, mid).AddCylinder(b + new Vector3(0.1f * Mathf.Sign(b.x), -0.2f, 0f), b + new Vector3(0.1f * Mathf.Sign(b.x), 0.16f, 0f), 0.035f, 0.035f, 6);
            }
        }

        /// <summary>橫過步道的樹根（從步道旁的樹伸出來，貼著地面、微微拱起，高不到 5 公分）：走在上面不會卡到（只是景）。</summary>
        static void BuildRoots(HillTrailContext c)
        {
            HillTrailMaterials m = c.M;
            (Vector3 a, Vector3 b)[] roots =
            {
                (new Vector3(2.3f, 0f, 9.3f), new Vector3(-0.6f, 0f, 8.4f)),
                (new Vector3(2.6f, 0f, 13.1f), new Vector3(0.2f, 0f, 12.6f)),
                (new Vector3(-2.8f, 0f, 9.0f), new Vector3(-0.3f, 0f, 9.9f)),
                (new Vector3(3.6f, 0f, 16.4f), new Vector3(0.9f, 0f, 16.9f)),
                (new Vector3(2.6f, 0f, 38.4f), new Vector3(0.1f, 0f, 39.2f)),
                (new Vector3(-2.3f, 0f, 40.0f), new Vector3(-0.2f, 0f, 40.7f)),
            };
            foreach ((Vector3 a, Vector3 b) in roots)
            {
                Vector3 mid = (a + b) / 2f + Vector3.up * 0.035f;
                HomeStreetMeshBuilder bark = c.Mesh(m.LogBark, mid);
                bark.AddCylinder(a + Vector3.down * 0.04f, mid, 0.045f, 0.032f, 6, false, false);
                bark.AddCylinder(mid, b + Vector3.down * 0.03f, 0.032f, 0.012f, 6, false, false);
            }
        }

        /// <summary>路邊的石頭（半埋在土裡，可走範圍外）。</summary>
        static void BuildRocks(HillTrailContext c)
        {
            HillTrailMaterials m = c.M;
            var random = new System.Random(c.Seed + 41);
            (float x, float z, float size)[] rocks =
            {
                (-1.3f, 4.6f, 0.32f), (1.35f, 7.1f, 0.26f), (-2.05f, 12.6f, 0.3f), (1.4f, 15.6f, 0.22f), (-1.4f, 17.2f, 0.36f),
                (2.6f, 19.6f, 0.28f), (-6.9f, 21.6f, 0.45f), (3.3f, 30.9f, 0.3f), (-1.25f, 36.2f, 0.4f), (1.3f, 41.2f, 0.25f),
                (-4.6f, 43.6f, 0.38f), (4.5f, 43.4f, 0.3f), (-1.6f, 1.0f, 0.2f), (2.2f, 25.6f, 0.24f),
            };
            foreach ((float x, float z, float size) in rocks)
            {
                var at = new Vector3(x, Height(x, z) - size * 0.35f, z);
                var radii = new Vector3(size * PlantingRange(random, 1.0f, 1.4f), size * PlantingRange(random, 0.55f, 0.75f), size * PlantingRange(random, 0.9f, 1.2f));
                c.Mesh(m.Stone, at).AddBlob(at, radii, 0.28f, random.Next(), 10, 6);
            }
        }

        static float PlantingRange(System.Random r, float min, float max) => min + (float)r.NextDouble() * (max - min);
    }
}
