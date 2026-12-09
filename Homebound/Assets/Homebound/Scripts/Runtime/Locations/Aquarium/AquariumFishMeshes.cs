using System.Collections.Generic;
using UnityEngine;
using S = Homebound.Runtime.Locations.AquariumSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 水族館的魚和水母的網格：全部用程式產生、動漫風的簡化外形（看得出是哪一種就好）。
    /// <list type="bullet">
    /// <item>座標：每隻動物自己的座標，頭朝 +Z、背朝 +Y；顏色放在頂點色（背深、肚白的反蔭蔽色），換成線性色彩空間的值。</item>
    /// <item>uv0.x 是沿著身體的位置（0 尾巴、1 頭），著色器用它決定哪裡擺得比較多；鰭是單面的薄片（著色器不剔除背面）。</item>
    /// <item>沙丁魚群：一條魚的範本複製 <see cref="AquariumSpec.SardineCount"/> 份合成一個網格，每條魚的繞圈半徑、相位、高度、速度放在 uv1。</item>
    /// <item>海龜的四片鰭和頭：uv2 是部位和關節的位置，著色器繞著關節轉。</item>
    /// <item>水母：所有水母水槽裡的水母合成一個網格，每隻的中心和相位放在 uv1、整群上下漂的相位放在 uv2。</item>
    /// </list>
    /// 頂點在著色器裡會移動的網格，包圍盒直接設成整個游動的範圍（不然整群會被視錐剔除掉）。
    /// </summary>
    public static class AquariumFishMeshes
    {
        static Color Lin(float r, float g, float b, float a = 1f) => new Color(r, g, b, a).linear;

        static float Along(float z, float length) => Mathf.Clamp01(z / length + 0.5f);

        /// <summary>加一個三角形，讓法線朝外（離 inside 這個點遠的那一側）。</summary>
        static void Outward(AquariumMeshData d, int a, int b, int c, Vector3 inside)
        {
            Vector3 pa = d.Vertices[a], pb = d.Vertices[b], pc = d.Vertices[c];
            Vector3 n = Vector3.Cross(pb - pa, pc - pa);
            Vector3 centroid = (pa + pb + pc) / 3f;
            if (Vector3.Dot(n, centroid - inside) >= 0f) d.Triangle(a, b, c);
            else d.Triangle(a, c, b);
        }

        /// <summary>身體的一圈截面：z、半寬、半高、中心的 y。</summary>
        struct Station
        {
            public float Z, HalfWidth, HalfHeight, CenterY;

            public Station(float z, float halfWidth, float halfHeight, float centerY)
            {
                Z = z;
                HalfWidth = halfWidth;
                HalfHeight = halfHeight;
                CenterY = centerY;
            }
        }

        /// <summary>截面上角度 cosine（1 = 正上、−1 = 正下）的反蔭蔽色：上面 back、側面 side、下面 belly，line 是側面到肚子的分界。</summary>
        static Color Countershade(float up, Color back, Color side, Color belly, float line)
        {
            return up > line ? Color.Lerp(side, back, Mathf.InverseLerp(line, 1f, up)) : Color.Lerp(belly, side, Mathf.InverseLerp(-1f, line, up));
        }

        /// <summary>
        /// 一節一節的身體：鼻尖一點、幾圈橢圓的截面（每圈 segments 個點，從正上方開始）、最後一圈封起來（capEnd）。
        /// 法線之後用 <see cref="AquariumMeshData.RecalculateNormals"/> 算（平滑）。
        /// </summary>
        static void Body(AquariumMeshData d, Vector3 nose, Station[] stations, int segments, float length, Color back, Color side, Color belly,
            float line, bool capEnd, Vector4 uv2 = default)
        {
            int noseIndex = d.Add(nose, Vector3.forward, side, new Vector2(Along(nose.z, length), 0f), default, uv2);
            var rings = new int[stations.Length][];
            for (int s = 0; s < stations.Length; s++)
            {
                Station st = stations[s];
                rings[s] = new int[segments];
                for (int k = 0; k < segments; k++)
                {
                    float angle = k * 2f * Mathf.PI / segments;
                    float sx = Mathf.Sin(angle), cy = Mathf.Cos(angle);
                    var p = new Vector3(st.HalfWidth * sx, st.CenterY + st.HalfHeight * cy, st.Z);
                    rings[s][k] = d.Add(p, Vector3.up, Countershade(cy, back, side, belly, line), new Vector2(Along(st.Z, length), 0f), default, uv2);
                }
            }
            for (int k = 0; k < segments; k++)
                Outward(d, noseIndex, rings[0][k], rings[0][(k + 1) % segments], new Vector3(0f, stations[0].CenterY, (nose.z + stations[0].Z) / 2f));
            for (int s = 0; s + 1 < stations.Length; s++)
            {
                var inside = new Vector3(0f, (stations[s].CenterY + stations[s + 1].CenterY) / 2f, (stations[s].Z + stations[s + 1].Z) / 2f);
                for (int k = 0; k < segments; k++)
                {
                    int a = rings[s][k], b = rings[s][(k + 1) % segments], c = rings[s + 1][(k + 1) % segments], e = rings[s + 1][k];
                    Outward(d, a, b, c, inside);
                    Outward(d, a, c, e, inside);
                }
            }
            if (!capEnd) return;
            Station last = stations[stations.Length - 1];
            int center = d.Add(new Vector3(0f, last.CenterY, last.Z), Vector3.back, side, new Vector2(Along(last.Z, length), 0f), default, uv2);
            for (int k = 0; k < segments; k++)
                Outward(d, center, rings[rings.Length - 1][k], rings[rings.Length - 1][(k + 1) % segments], new Vector3(0f, last.CenterY, last.Z + 0.05f));
        }

        /// <summary>一片薄的鰭（三角形，法線朝 normal；著色器兩面都畫）。</summary>
        static void Fin(AquariumMeshData d, Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Color color, float length, Vector4 uv2 = default)
        {
            int ia = d.Add(a, normal, color, new Vector2(Along(a.z, length), 1f), default, uv2);
            int ib = d.Add(b, normal, color, new Vector2(Along(b.z, length), 1f), default, uv2);
            int ic = d.Add(c, normal, color, new Vector2(Along(c.z, length), 1f), default, uv2);
            d.Triangle(ia, ib, ic);
        }

        // ---- 沙丁魚 ----

        /// <summary>
        /// 一條沙丁魚（マイワシ）：側扁的紡錘形（菱形的截面、三圈）、叉形的尾鰭。背是深藍綠、側面銀色、肚子白。
        /// 18 個頂點、23 個三角形；900 條合起來約 2 萬個三角形、一個網格、一次繪製。
        /// </summary>
        public static AquariumMeshData Sardine(float length)
        {
            float L = length;
            var d = new AquariumMeshData();
            Color back = Lin(0.12f, 0.23f, 0.32f), side = Lin(0.60f, 0.68f, 0.74f), belly = Lin(0.88f, 0.91f, 0.94f);
            Station[] stations =
            {
                new Station(0.30f * L, 0.048f * L, 0.080f * L, 0f),
                new Station(-0.06f * L, 0.046f * L, 0.092f * L, 0f),
                new Station(-0.36f * L, 0.012f * L, 0.024f * L, 0f),
            };
            Body(d, new Vector3(0f, -0.01f * L, 0.50f * L), stations, 4, L, back, side, belly, -0.15f, capEnd: false);
            d.RecalculateNormals();
            // 叉形的尾鰭（垂直的薄片）
            Color fin = Lin(0.38f, 0.48f, 0.56f);
            float z0 = -0.36f * L;
            var top = new Vector3(0f, 0.022f * L, z0);
            var bottom = new Vector3(0f, -0.022f * L, z0);
            var notch = new Vector3(0f, 0f, -0.45f * L);
            Fin(d, top, new Vector3(0f, 0.13f * L, -0.53f * L), notch, Vector3.right, fin, L);
            Fin(d, top, notch, bottom, Vector3.right, fin, L);
            Fin(d, bottom, notch, new Vector3(0f, -0.13f * L, -0.53f * L), Vector3.right, fin, L);
            return d;
        }

        /// <summary>
        /// 整群沙丁魚合成一個網格：每條魚是範本的一份（大小有一點不同），uv1 = (繞圈的半徑, 起始角度, 上下的位置, 游速)。
        /// 半徑取平方根分布（外圈比較多魚，像一團球）；外圈的魚上下比較分散。
        /// </summary>
        public static Mesh School(ApartmentOwnedAssets owned, System.Random random, int count)
        {
            AquariumMeshData template = Sardine(S.SardineLength);
            var d = new AquariumMeshData();
            for (int i = 0; i < count; i++)
            {
                float radius = Mathf.Lerp(S.SchoolLaneMin, S.SchoolLaneMax, Mathf.Sqrt((float)random.NextDouble()));
                float angle = (float)random.NextDouble() * 2f * Mathf.PI;
                float spread = 0.55f + 0.45f * radius / S.SchoolLaneMax;
                float height = ((float)random.NextDouble() * 2f - 1f) * S.SchoolHalfHeight * spread;
                float speed = Mathf.Lerp(S.SchoolSwimSpeedMin, S.SchoolSwimSpeedMax, (float)random.NextDouble());
                float scale = 0.88f + 0.24f * (float)random.NextDouble();
                d.Append(template, Matrix4x4.Scale(Vector3.one * scale), Quaternion.identity, new Vector4(radius, angle, height, speed));
            }
            Bounds bounds = S.TankWater;
            bounds.Expand(0.5f);
            return owned.Add(d.Build("AquariumSardineSchool", bounds));
        }

        /// <summary>
        /// 小魚缸的小魚（收尾的走廊，四個魚缸合成一個網格、一個材質、一次繪製）：範本是縮小的沙丁魚，頂點色乘上每個魚缸自己的顏色。
        /// 著色器用魚群的算法（_Mode 1），每條魚的 uv2.xyz 是它那個魚缸的中心（材質的魚群中心是 0、形狀固定），所以每一群繞著自己的魚缸游。
        /// 半徑、上下的範圍都很小，整群留在 0.6 × 0.8 × 1.2 公尺的魚缸裡（AquariumSpecTests 檢查）。
        /// </summary>
        public static Mesh ReefSchools(ApartmentOwnedAssets owned, System.Random random)
        {
            AquariumMeshData template = Sardine(S.ReefFishLength);
            var d = new AquariumMeshData();
            Bounds all = default;
            for (int t = 0; t < S.ReefTanks.Length; t++)
            {
                S.ReefTank tank = S.ReefTanks[t];
                Bounds water = tank.Water;
                all = t == 0 ? water : Encapsulate(all, water);
                Vector4 center = new Vector4(water.center.x, ReefSchoolCenterY(tank), water.center.z, 0f);
                for (int i = 0; i < S.ReefFishPerTank; i++)
                {
                    float radius = Mathf.Lerp(ReefLaneMin, ReefLaneMax, Mathf.Sqrt((float)random.NextDouble()));
                    float angle = (float)random.NextDouble() * 2f * Mathf.PI;
                    float height = ((float)random.NextDouble() * 2f - 1f) * ReefHalfHeight;
                    float speed = Mathf.Lerp(0.10f, 0.20f, (float)random.NextDouble()) * (random.NextDouble() < 0.5 ? -1f : 1f);
                    float scale = 0.85f + 0.3f * (float)random.NextDouble();
                    d.Append(template, Matrix4x4.Scale(Vector3.one * scale), Quaternion.identity, new Vector4(radius, angle, height, speed), center, tank.Tint);
                }
            }
            all.Expand(0.3f);
            return owned.Add(d.Build("AquariumReefSchools", all));
        }

        /// <summary>小魚繞圈的半徑範圍、上下的範圍（公尺）；材質的魚群形狀固定是 (<see cref="ReefShapeX"/>, 1, 1, 0)：前後（往牆裡）的半徑縮小。</summary>
        public const float ReefLaneMin = 0.08f;
        public const float ReefLaneMax = 0.24f;
        public const float ReefHalfHeight = 0.10f;
        public const float ReefShapeX = 0.45f;

        /// <summary>每一群小魚的中心高度：魚缸的中間。</summary>
        public static float ReefSchoolCenterY(S.ReefTank tank) => tank.Water.center.y;

        /// <summary>一群小魚在任何時間的最外圍（保守的估計，給測試用）：中心 ± 半徑 × 呼吸 × 形狀、上下 ± (高度 + 波動)，再加半條魚。</summary>
        public static Bounds ReefSchoolExtent(S.ReefTank tank)
        {
            Bounds w = tank.Water;
            float half = S.ReefFishLength * 0.6f;
            float r = ReefLaneMax * 1.1f;
            var center = new Vector3(w.center.x, ReefSchoolCenterY(tank), w.center.z);
            return new Bounds(center, new Vector3(2f * (r * ReefShapeX + half), 2f * (ReefHalfHeight + 0.12f + half), 2f * (r + half)));
        }

        // ---- 鯊魚 ----

        /// <summary>
        /// 鯊魚（全長 <see cref="AquariumSpec.SharkLength"/>）：八角形截面的紡錘形身體、尖的吻、第一背鰭（大）、第二背鰭、
        /// 一對胸鰭、腹鰭、臀鰭、上葉比較長的尾鰭；背灰、肚白，眼睛是小小的深色片。
        /// </summary>
        public static Mesh Shark(ApartmentOwnedAssets owned, string name)
        {
            float L = S.SharkLength;
            var d = new AquariumMeshData();
            Color back = Lin(0.36f, 0.40f, 0.45f), side = Lin(0.50f, 0.54f, 0.58f), belly = Lin(0.90f, 0.90f, 0.88f);
            Station[] stations =
            {
                new Station(0.44f * L, 0.030f * L, 0.026f * L, -0.004f * L),
                new Station(0.34f * L, 0.058f * L, 0.055f * L, 0f),
                new Station(0.18f * L, 0.078f * L, 0.082f * L, 0.004f * L),
                new Station(0.02f * L, 0.080f * L, 0.086f * L, 0.008f * L),
                new Station(-0.15f * L, 0.062f * L, 0.066f * L, 0.010f * L),
                new Station(-0.30f * L, 0.036f * L, 0.040f * L, 0.012f * L),
                new Station(-0.40f * L, 0.016f * L, 0.022f * L, 0.014f * L),
            };
            Body(d, new Vector3(0f, -0.008f * L, 0.50f * L), stations, 8, L, back, side, belly, -0.25f, capEnd: true);
            d.RecalculateNormals();

            Color fin = Lin(0.40f, 0.44f, 0.49f), finUnder = Lin(0.70f, 0.71f, 0.70f);
            // 尾鰭（上葉長、下葉短）
            var pTop = new Vector3(0f, 0.034f * L, -0.40f * L);
            var pBottom = new Vector3(0f, -0.006f * L, -0.40f * L);
            var notch = new Vector3(0f, 0.014f * L, -0.47f * L);
            Fin(d, pTop, new Vector3(0f, 0.20f * L, -0.60f * L), notch, Vector3.right, fin, L);
            Fin(d, pTop, notch, pBottom, Vector3.right, fin, L);
            Fin(d, pBottom, notch, new Vector3(0f, -0.11f * L, -0.55f * L), Vector3.right, fin, L);
            // 第一背鰭、第二背鰭（往後掃）
            Fin(d, new Vector3(0f, 0.090f * L, 0.10f * L), new Vector3(0f, 0.250f * L, -0.06f * L), new Vector3(0f, 0.090f * L, -0.08f * L), Vector3.right, fin, L);
            Fin(d, new Vector3(0f, 0.045f * L, -0.25f * L), new Vector3(0f, 0.105f * L, -0.33f * L), new Vector3(0f, 0.045f * L, -0.32f * L), Vector3.right, fin, L);
            // 胸鰭（往外、往下、往後）
            foreach (float s in new[] { -1f, 1f })
            {
                var n = new Vector3(0.25f * s, -1f, 0f).normalized;
                Fin(d, new Vector3(0.060f * L * s, -0.050f * L, 0.22f * L), new Vector3(0.300f * L * s, -0.150f * L, 0.02f * L),
                    new Vector3(0.060f * L * s, -0.055f * L, 0.10f * L), n, finUnder, L);
                // 腹鰭
                Fin(d, new Vector3(0.030f * L * s, -0.055f * L, -0.14f * L), new Vector3(0.090f * L * s, -0.090f * L, -0.22f * L),
                    new Vector3(0.025f * L * s, -0.052f * L, -0.21f * L), n, finUnder, L);
            }
            // 臀鰭
            Fin(d, new Vector3(0f, -0.030f * L, -0.27f * L), new Vector3(0f, -0.070f * L, -0.33f * L), new Vector3(0f, -0.020f * L, -0.33f * L), Vector3.right, fin, L);
            // 眼睛（兩側一小片深色）
            Color eye = Lin(0.03f, 0.03f, 0.04f);
            foreach (float s in new[] { -1f, 1f })
            {
                var c = new Vector3(0.047f * L * s, 0.020f * L, 0.37f * L);
                var nrm = new Vector3(s, 0.3f, 0.2f).normalized;
                float e = 0.012f * L;
                int a = d.Add(c + new Vector3(0f, e, 0f), nrm, eye, new Vector2(Along(c.z, L), 0f));
                int b = d.Add(c + new Vector3(0f, 0f, e * 1.3f), nrm, eye, new Vector2(Along(c.z, L), 0f));
                int f = d.Add(c + new Vector3(0f, -e, 0f), nrm, eye, new Vector2(Along(c.z, L), 0f));
                int g = d.Add(c + new Vector3(0f, 0f, -e * 1.3f), nrm, eye, new Vector2(Along(c.z, L), 0f));
                d.Triangle(a, b, f);
                d.Triangle(a, f, g);
            }
            return owned.Add(d.Build(name));
        }

        // ---- 魟魚 ----

        /// <summary>
        /// 魟魚：菱形的體盤（寬 <see cref="AquariumSpec.RayDiscWidth"/>、長 <see cref="AquariumSpec.RayDiscLength"/>，胸鰭的尖端在兩側）、
        /// 上面隆起、下面平；細長的尾巴。背是深的橄欖褐色（中間比較淺），肚子白；兩個小小的眼睛。
        /// 胸鰭的波動在著色器裡算（離中線越遠動得越多）。
        /// </summary>
        public static Mesh Ray(ApartmentOwnedAssets owned, string name)
        {
            var d = new AquariumMeshData();
            float span = S.RayDiscWidth / 2f;
            float front = S.RayDiscLength * 0.52f, rear = S.RayDiscLength * 0.48f;
            // 右半邊的外形（從吻到尾巴的根，順時針），左半邊鏡射
            Vector2[] half =
            {
                new Vector2(0f, front), new Vector2(0.10f, front - 0.03f), new Vector2(0.22f, front * 0.70f), new Vector2(0.36f, front * 0.36f),
                new Vector2(span, 0.02f), new Vector2(span * 0.76f, -rear * 0.18f), new Vector2(span * 0.48f, -rear * 0.45f), new Vector2(span * 0.24f, -rear * 0.75f),
                new Vector2(0.05f, -rear * 0.92f), new Vector2(0f, -rear),
            };
            var outline = new List<Vector2>(half);
            for (int i = half.Length - 2; i >= 1; i--) outline.Add(new Vector2(-half[i].x, half[i].y));
            float[] rings = { 0.25f, 0.5f, 0.75f, 0.92f, 1f };
            const float thickness = 0.13f;
            Color darkTop = Lin(0.40f, 0.37f, 0.31f), midTop = Lin(0.54f, 0.49f, 0.40f), belly = Lin(0.95f, 0.95f, 0.92f);
            var center = new Vector3(0f, 0f, 0.02f);

            // 上面：中心一點、往外幾圈；外圈（ring = 1）和下面共用
            int topCenter = d.Add(center + Vector3.up * thickness * 0.55f, Vector3.up, midTop, new Vector2(0.5f, 0f));
            var topRing = new int[rings.Length][];
            var rim = new int[outline.Count];
            for (int r = 0; r < rings.Length; r++)
            {
                topRing[r] = new int[outline.Count];
                for (int i = 0; i < outline.Count; i++)
                {
                    float f = rings[r];
                    var flat = new Vector3(outline[i].x * f, 0f, Mathf.Lerp(center.z, outline[i].y, f));
                    float y = thickness * 0.55f * Mathf.Pow(Mathf.Max(0f, 1f - f * f), 0.8f);
                    Color c = Color.Lerp(midTop, darkTop, f);
                    topRing[r][i] = d.Add(flat + Vector3.up * y, Vector3.up, c, new Vector2(0.5f, 0f));
                }
            }
            rim = topRing[rings.Length - 1];
            for (int i = 0; i < outline.Count; i++)
            {
                int j = (i + 1) % outline.Count;
                Outward(d, topCenter, topRing[0][i], topRing[0][j], center + Vector3.down);
                for (int r = 0; r + 1 < rings.Length; r++)
                {
                    Outward(d, topRing[r][i], topRing[r][j], topRing[r + 1][j], center + Vector3.down);
                    Outward(d, topRing[r][i], topRing[r + 1][j], topRing[r + 1][i], center + Vector3.down);
                }
            }
            // 下面：比較平
            int bottomCenter = d.Add(center + Vector3.down * thickness * 0.30f, Vector3.down, belly, new Vector2(0.5f, 0f));
            var bottomRing = new int[rings.Length - 1][];
            for (int r = 0; r < rings.Length - 1; r++)
            {
                bottomRing[r] = new int[outline.Count];
                for (int i = 0; i < outline.Count; i++)
                {
                    float f = rings[r];
                    var flat = new Vector3(outline[i].x * f, 0f, Mathf.Lerp(center.z, outline[i].y, f));
                    float y = -thickness * 0.30f * (1f - f * f);
                    bottomRing[r][i] = d.Add(flat + Vector3.up * y, Vector3.down, belly, new Vector2(0.5f, 0f));
                }
            }
            for (int i = 0; i < outline.Count; i++)
            {
                int j = (i + 1) % outline.Count;
                Outward(d, bottomCenter, bottomRing[0][i], bottomRing[0][j], center + Vector3.up);
                for (int r = 0; r + 1 < rings.Length - 1; r++)
                {
                    Outward(d, bottomRing[r][i], bottomRing[r][j], bottomRing[r + 1][j], center + Vector3.up);
                    Outward(d, bottomRing[r][i], bottomRing[r + 1][j], bottomRing[r + 1][i], center + Vector3.up);
                }
                int last = rings.Length - 2;
                Outward(d, bottomRing[last][i], bottomRing[last][j], rim[j], center + Vector3.up);
                Outward(d, bottomRing[last][i], rim[j], rim[i], center + Vector3.up);
            }
            d.RecalculateNormals();

            // 尾巴：細長的圓錐（六角形截面）
            Color tail = Lin(0.18f, 0.17f, 0.15f);
            const int sides = 6;
            float tailStart = -rear + 0.03f;
            float[] tz = { tailStart, tailStart - S.RayTailLength * 0.35f, tailStart - S.RayTailLength * 0.70f, tailStart - S.RayTailLength };
            float[] tr = { 0.030f, 0.016f, 0.008f, 0.002f };
            int tailFrom = d.VertexCount;
            var tailRings = new int[tz.Length][];
            for (int s = 0; s < tz.Length; s++)
            {
                tailRings[s] = new int[sides];
                for (int k = 0; k < sides; k++)
                {
                    float a = k * 2f * Mathf.PI / sides;
                    tailRings[s][k] = d.Add(new Vector3(Mathf.Sin(a) * tr[s], Mathf.Cos(a) * tr[s], tz[s]), Vector3.up, tail, new Vector2(0f, 0f));
                }
            }
            for (int s = 0; s + 1 < tz.Length; s++)
            {
                var inside = new Vector3(0f, 0f, (tz[s] + tz[s + 1]) / 2f);
                for (int k = 0; k < sides; k++)
                {
                    int a = tailRings[s][k], b = tailRings[s][(k + 1) % sides], c = tailRings[s + 1][(k + 1) % sides], e = tailRings[s + 1][k];
                    Outward(d, a, b, c, inside);
                    Outward(d, a, c, e, inside);
                }
            }
            d.RecalculateNormals(tailFrom);
            // 眼睛（上面靠前的兩個小點）
            Color eye = Lin(0.05f, 0.05f, 0.05f);
            foreach (float s in new[] { -1f, 1f })
            {
                var c = new Vector3(0.055f * s, thickness * 0.48f, front * 0.45f);
                const float e = 0.014f;
                int a = d.Add(c + new Vector3(-e, 0.004f, 0f), Vector3.up, eye, new Vector2(0.5f, 0f));
                int b = d.Add(c + new Vector3(0f, 0.004f, e), Vector3.up, eye, new Vector2(0.5f, 0f));
                int f = d.Add(c + new Vector3(e, 0.004f, 0f), Vector3.up, eye, new Vector2(0.5f, 0f));
                int g = d.Add(c + new Vector3(0f, 0.004f, -e), Vector3.up, eye, new Vector2(0.5f, 0f));
                Outward(d, a, b, f, c + Vector3.down);
                Outward(d, a, f, g, c + Vector3.down);
            }
            return owned.Add(d.Build(name));
        }

        // ---- 海龜 ----

        /// <summary>
        /// 海龜（アカウミガメ的樣子，甲長 <see cref="AquariumSpec.TurtleShellLength"/>）：圓頂的背甲（褐色、有深色的甲片紋）、平的腹甲（淡黃）、
        /// 頭、一對長的前鰭、一對小的後鰭。前鰭、後鰭、頭的 uv2 是部位和關節的位置（著色器繞著關節轉，划水）。
        /// </summary>
        public static Mesh Turtle(ApartmentOwnedAssets owned, string name)
        {
            var d = new AquariumMeshData();
            float a = S.TurtleShellLength / 2f;
            const float b = 0.31f;
            var shellCenter = new Vector3(0f, 0.02f, -0.02f);
            Color shell = Lin(0.50f, 0.32f, 0.17f), scute = Lin(0.36f, 0.22f, 0.12f), rimColor = Lin(0.44f, 0.29f, 0.16f);
            Color plastron = Lin(0.84f, 0.75f, 0.52f);
            Color skin = Lin(0.50f, 0.37f, 0.24f), skinUnder = Lin(0.78f, 0.68f, 0.50f);

            // 背甲：橢圓的上半部（16 個方向 × 5 圈）
            const int around = 16;
            float[] lat = { 0.25f, 0.5f, 0.72f, 0.88f, 1f };
            int top = d.Add(shellCenter + Vector3.up * 0.14f, Vector3.up, shell, new Vector2(0.5f, 0f));
            var shellRings = new int[lat.Length][];
            for (int r = 0; r < lat.Length; r++)
            {
                shellRings[r] = new int[around];
                for (int k = 0; k < around; k++)
                {
                    float ang = k * 2f * Mathf.PI / around;
                    float f = lat[r];
                    float y = 0.14f * Mathf.Sqrt(Mathf.Max(0f, 1f - f * f));
                    var p = shellCenter + new Vector3(Mathf.Sin(ang) * b * f, y, Mathf.Cos(ang) * a * f * (Mathf.Cos(ang) > 0f ? 1f : 0.95f));
                    // 甲片紋：每隔一格、每隔一圈深一點
                    bool dark = ((k / 2) + r) % 2 == 0 && r < lat.Length - 1;
                    Color c = r == lat.Length - 1 ? rimColor : dark ? scute : shell;
                    shellRings[r][k] = d.Add(p, Vector3.up, c, new Vector2(0.5f, 0f));
                }
            }
            for (int k = 0; k < around; k++)
            {
                int j = (k + 1) % around;
                Outward(d, top, shellRings[0][k], shellRings[0][j], shellCenter);
                for (int r = 0; r + 1 < lat.Length; r++)
                {
                    Outward(d, shellRings[r][k], shellRings[r][j], shellRings[r + 1][j], shellCenter);
                    Outward(d, shellRings[r][k], shellRings[r + 1][j], shellRings[r + 1][k], shellCenter);
                }
            }
            // 腹甲：比較平的下半部，和背甲的邊共用
            int bottom = d.Add(shellCenter + Vector3.down * 0.06f, Vector3.down, plastron, new Vector2(0.5f, 0f));
            var under = new int[around];
            for (int k = 0; k < around; k++)
            {
                float ang = k * 2f * Mathf.PI / around;
                under[k] = d.Add(shellCenter + new Vector3(Mathf.Sin(ang) * b * 0.80f, -0.05f, Mathf.Cos(ang) * a * 0.80f), Vector3.down, plastron, new Vector2(0.5f, 0f));
            }
            int[] edge = shellRings[lat.Length - 1];
            for (int k = 0; k < around; k++)
            {
                int j = (k + 1) % around;
                Outward(d, bottom, under[k], under[j], shellCenter + Vector3.up * 0.05f);
                Outward(d, under[k], under[j], edge[j], shellCenter + Vector3.up * 0.05f);
                Outward(d, under[k], edge[j], edge[k], shellCenter + Vector3.up * 0.05f);
            }
            d.RecalculateNormals();

            // 頭（部位 5，繞頸部點頭）
            var headPivot = new Vector3(0f, 0.0f, a * 0.92f);
            Ellipsoid(d, new Vector3(0f, 0.005f, a + 0.07f), new Vector3(0.075f, 0.065f, 0.105f), 10, 5, skin, skinUnder, new Vector4(5f, headPivot.x, headPivot.y, headPivot.z));
            // 眼睛
            Color eye = Lin(0.04f, 0.04f, 0.04f);
            foreach (float s in new[] { -1f, 1f })
                Ellipsoid(d, new Vector3(0.062f * s, 0.030f, a + 0.11f), new Vector3(0.012f, 0.012f, 0.012f), 6, 3, eye, eye, new Vector4(5f, headPivot.x, headPivot.y, headPivot.z));

            // 前鰭（部位 1 左、2 右）：從肩膀往外、往後的長槳
            foreach (float s in new[] { -1f, 1f })
            {
                var shoulder = new Vector3(0.20f * s, -0.01f, 0.20f);
                var tip = new Vector3((S.TurtleSpan / 2f) * s, -0.05f, -0.02f);
                Paddle(d, shoulder, tip, 0.17f, 0.045f, 0.030f, skin, skinUnder, new Vector4(s < 0f ? 1f : 2f, shoulder.x, shoulder.y, shoulder.z));
                var hip = new Vector3(0.17f * s, -0.02f, -0.29f);
                var hipTip = new Vector3(0.31f * s, -0.035f, -0.45f);
                Paddle(d, hip, hipTip, 0.10f, 0.05f, 0.022f, skin, skinUnder, new Vector4(s < 0f ? 3f : 4f, hip.x, hip.y, hip.z));
            }
            return owned.Add(d.Build(name));
        }

        /// <summary>橢球（頭、眼睛）：中心、三個半徑；上半 top 色、下半 under 色。</summary>
        static void Ellipsoid(AquariumMeshData d, Vector3 c, Vector3 r, int around, int bands, Color top, Color under, Vector4 uv2)
        {
            int from = d.VertexCount;
            int north = d.Add(c + Vector3.up * r.y, Vector3.up, top, new Vector2(1f, 0f), default, uv2);
            var rings = new int[bands - 1][];
            for (int band = 1; band < bands; band++)
            {
                float phi = band * Mathf.PI / bands;
                rings[band - 1] = new int[around];
                for (int k = 0; k < around; k++)
                {
                    float theta = k * 2f * Mathf.PI / around;
                    var p = c + new Vector3(Mathf.Sin(phi) * Mathf.Sin(theta) * r.x, Mathf.Cos(phi) * r.y, Mathf.Sin(phi) * Mathf.Cos(theta) * r.z);
                    rings[band - 1][k] = d.Add(p, Vector3.up, Mathf.Cos(phi) > -0.2f ? top : under, new Vector2(1f, 0f), default, uv2);
                }
            }
            int south = d.Add(c + Vector3.down * r.y, Vector3.down, under, new Vector2(1f, 0f), default, uv2);
            for (int k = 0; k < around; k++)
            {
                int j = (k + 1) % around;
                Outward(d, north, rings[0][k], rings[0][j], c);
                for (int band = 0; band + 1 < rings.Length; band++)
                {
                    Outward(d, rings[band][k], rings[band][j], rings[band + 1][j], c);
                    Outward(d, rings[band][k], rings[band + 1][j], rings[band + 1][k], c);
                }
                Outward(d, south, rings[rings.Length - 1][k], rings[rings.Length - 1][j], c);
            }
            d.RecalculateNormals(from);
        }

        /// <summary>
        /// 一片槳形的鰭：從根（root）到尖（tip），根部的寬 rootChord、尖端的寬 tipChord、厚 thickness；上面 top 色、下面 under 色。
        /// 寬的方向是水平、和鰭的方向垂直。
        /// </summary>
        static void Paddle(AquariumMeshData d, Vector3 root, Vector3 tip, float rootChord, float tipChord, float thickness, Color top, Color under, Vector4 uv2)
        {
            int from = d.VertexCount;
            Vector3 axis = (tip - root).normalized;
            Vector3 chordDir = Vector3.Cross(Vector3.up, axis).normalized;
            if (chordDir.z < 0f) chordDir = -chordDir;
            const int steps = 4;
            var upper = new int[steps + 1][];
            var lower = new int[steps + 1][];
            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps;
                Vector3 c = Vector3.Lerp(root, tip, t);
                float chord = Mathf.Lerp(rootChord, tipChord, t * t);
                float th = Mathf.Lerp(thickness, thickness * 0.3f, t);
                upper[i] = new int[3];
                lower[i] = new int[3];
                for (int j = 0; j < 3; j++)
                {
                    float w = (j - 1) * 0.5f * chord;
                    float bulge = j == 1 ? 1f : 0.35f;
                    upper[i][j] = d.Add(c + chordDir * w + Vector3.up * th * 0.5f * bulge, Vector3.up, top, new Vector2(1f, 0f), default, uv2);
                    lower[i][j] = d.Add(c + chordDir * w - Vector3.up * th * 0.5f * bulge, Vector3.down, under, new Vector2(1f, 0f), default, uv2);
                }
            }
            for (int i = 0; i < steps; i++)
            {
                Vector3 mid = Vector3.Lerp(root, tip, (i + 0.5f) / steps);
                for (int j = 0; j < 2; j++)
                {
                    Outward(d, upper[i][j], upper[i][j + 1], upper[i + 1][j + 1], mid);
                    Outward(d, upper[i][j], upper[i + 1][j + 1], upper[i + 1][j], mid);
                    Outward(d, lower[i][j], lower[i][j + 1], lower[i + 1][j + 1], mid);
                    Outward(d, lower[i][j], lower[i + 1][j + 1], lower[i + 1][j], mid);
                }
                // 前後兩邊的側面
                foreach (int j in new[] { 0, 2 })
                {
                    Outward(d, upper[i][j], upper[i + 1][j], lower[i + 1][j], mid);
                    Outward(d, upper[i][j], lower[i + 1][j], lower[i][j], mid);
                }
            }
            // 尖端封起來
            Vector3 inner = Vector3.Lerp(root, tip, 0.9f);
            Outward(d, upper[steps][0], upper[steps][2], lower[steps][2], inner);
            Outward(d, upper[steps][0], lower[steps][2], lower[steps][0], inner);
            d.RecalculateNormals(from);
        }

        // ---- 水母 ----

        /// <summary>
        /// 所有水母水槽裡的水母（ミズクラゲ的樣子）合成一個網格：每一隻是傘（外、內兩層）、四個粉紅的生殖腺、一圈細觸手、四條口腕。
        /// 每一隻的位置在自己的水槽裡亂數放（彼此不重疊、加上開合和上下漂也不會碰到水槽的邊）。
        /// 回傳的 jellies 是每一隻的中心（測試用）。
        /// </summary>
        public static Mesh Jellyfish(ApartmentOwnedAssets owned, System.Random random, List<(Vector3 center, float radius, int tank)> jellies)
        {
            var d = new AquariumMeshData();
            Bounds all = default;
            for (int t = 0; t < S.JellyTanks.Length; t++)
            {
                S.JellyTank tank = S.JellyTanks[t];
                Bounds water = tank.Water;
                all = t == 0 ? water : Encapsulate(all, water);
                var placed = new List<(Vector3, float)>();
                for (int n = 0, guard = 0; n < tank.Count && guard < 4000; guard++)
                {
                    float radius = Mathf.Lerp(S.JellyBellMinDiameter, S.JellyBellMaxDiameter, (float)random.NextDouble()) / 2f;
                    Vector3 p = RandomJellyPosition(random, tank, radius);
                    bool clear = true;
                    foreach ((Vector3 q, float qr) in placed)
                        if ((p - q).magnitude < (radius + qr) * 1.25f + 0.04f) clear = false;
                    if (!clear) continue;
                    placed.Add((p, radius));
                    float phase = (float)random.NextDouble() * 2f * Mathf.PI;
                    float rate = 0.85f + 0.3f * (float)random.NextDouble();
                    AddJelly(d, p, radius, phase, tank.DriftPhase, rate);
                    jellies?.Add((p, radius, t));
                    n++;
                }
            }
            all.Expand(0.4f);
            return owned.Add(d.Build("AquariumJellyfish", all));
        }

        static Bounds Encapsulate(Bounds a, Bounds b)
        {
            a.Encapsulate(b);
            return a;
        }

        /// <summary>水母留在水裡的邊距：傘的半徑、開合和自己上下的幅度、整群上下漂的幅度、觸手（口腕往下 0.9 個傘半徑）。</summary>
        public static Vector3 RandomJellyPosition(System.Random random, S.JellyTank tank, float radius)
        {
            Bounds w = tank.Water;
            const float margin = 0.05f;
            float below = radius * 0.95f + S.JellyDriftAmplitude + 0.06f + margin;
            float above = radius * 0.62f + S.JellyDriftAmplitude + 0.06f + margin;
            float y = Mathf.Lerp(w.min.y + below, w.max.y - above, (float)random.NextDouble());
            if (tank.IsColumn)
            {
                float maxR = tank.Radius - radius - 0.04f - margin;
                float r = maxR * Mathf.Sqrt((float)random.NextDouble());
                float a = (float)random.NextDouble() * 2f * Mathf.PI;
                return new Vector3(w.center.x + Mathf.Cos(a) * r, y, w.center.z + Mathf.Sin(a) * r);
            }
            float hx = w.extents.x - radius - 0.04f - margin, hz = w.extents.z - radius - 0.04f - margin;
            return new Vector3(w.center.x + ((float)random.NextDouble() * 2f - 1f) * hx, y, w.center.z + ((float)random.NextDouble() * 2f - 1f) * hz);
        }

        static void AddJelly(AquariumMeshData d, Vector3 center, float R, float phase, float driftPhase, float rate)
        {
            var uv1 = new Vector4(center.x, center.y, center.z, phase);
            var uv2 = new Vector4(driftPhase, R, rate, 0f);
            Color bell = Lin(0.70f, 0.82f, 1.00f, 0.55f), inner = Lin(0.55f, 0.70f, 0.95f, 0.30f);
            Color gonad = Lin(0.95f, 0.62f, 0.85f, 0.85f), fringe = Lin(0.75f, 0.85f, 1.00f, 0.55f), arm = Lin(0.80f, 0.80f, 1.00f, 0.45f);
            const int around = 16;

            // 傘：外層（往外）、內層（往內，比較小、比較低）
            Vector2[] outer = { new Vector2(0f, 0.55f), new Vector2(0.38f, 0.50f), new Vector2(0.68f, 0.38f), new Vector2(0.90f, 0.20f), new Vector2(1.00f, 0.03f), new Vector2(0.97f, -0.02f) };
            Lathe(d, outer, R, around, bell, uv1, uv2, part: 0f, outward: true);
            Vector2[] subumbrella = { new Vector2(0f, 0.40f), new Vector2(0.40f, 0.35f), new Vector2(0.70f, 0.24f), new Vector2(0.90f, 0.06f) };
            Lathe(d, subumbrella, R, around, inner, uv1, uv2, part: 0f, outward: false);

            // 生殖腺：四個小圓（四葉草的形狀）
            for (int g = 0; g < 4; g++)
            {
                float ang = (g + 0.5f) * Mathf.PI / 2f;
                var c = new Vector3(Mathf.Cos(ang) * 0.20f * R, 0.40f * R, Mathf.Sin(ang) * 0.20f * R);
                int hub = d.Add(c, Vector3.up, gonad, new Vector2(0.2f, 2f), uv1, uv2);
                const int seg = 8;
                int first = d.VertexCount;
                for (int k = 0; k < seg; k++)
                {
                    float a = k * 2f * Mathf.PI / seg;
                    d.Add(c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.11f * R, Vector3.up, gonad, new Vector2(0.3f, 2f), uv1, uv2);
                }
                for (int k = 0; k < seg; k++) d.Triangle(hub, first + (k + 1) % seg, first + k);
            }

            // 傘緣的細觸手：一圈細長的薄片（從根到尖 along 0–1）
            const int strands = 24;
            for (int k = 0; k < strands; k++)
            {
                float a = k * 2f * Mathf.PI / strands;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var side = new Vector3(-dir.z, 0f, dir.x) * 0.006f;
                Vector3 rootPoint = dir * 0.98f * R + Vector3.down * 0.02f * R;
                float len = (0.35f + 0.15f * Mathf.Sin(a * 3f + phase)) * R;
                int i0 = d.Add(rootPoint - side, dir, fringe, new Vector2(0f, 1f), uv1, uv2);
                int i1 = d.Add(rootPoint + side, dir, fringe, new Vector2(0f, 1f), uv1, uv2);
                int i2 = d.Add(rootPoint + side * 0.3f + Vector3.down * len + dir * 0.02f * R, dir, fringe, new Vector2(1f, 1f), uv1, uv2);
                int i3 = d.Add(rootPoint - side * 0.3f + Vector3.down * len + dir * 0.02f * R, dir, fringe, new Vector2(1f, 1f), uv1, uv2);
                d.Triangle(i0, i1, i2);
                d.Triangle(i0, i2, i3);
            }

            // 口腕：中央往下四條、有一點捲的帶子
            for (int g = 0; g < 4; g++)
            {
                float ang = g * Mathf.PI / 2f + 0.3f;
                var dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                var side = new Vector3(-dir.z, 0f, dir.x);
                const int steps = 4;
                int prevA = -1, prevB = -1;
                for (int s = 0; s <= steps; s++)
                {
                    float t = (float)s / steps;
                    Vector3 c = dir * (0.08f + 0.10f * t) * R + Vector3.down * (0.05f + 0.85f * t) * R + side * Mathf.Sin(t * 3f + g) * 0.06f * R;
                    float w = Mathf.Lerp(0.09f, 0.03f, t) * R;
                    int ia = d.Add(c - side * w, dir, arm, new Vector2(t, 3f), uv1, uv2);
                    int ib = d.Add(c + side * w, dir, arm, new Vector2(t, 3f), uv1, uv2);
                    if (s > 0)
                    {
                        d.Triangle(prevA, prevB, ib);
                        d.Triangle(prevA, ib, ia);
                    }
                    prevA = ia;
                    prevB = ib;
                }
            }
        }

        /// <summary>旋轉體（傘）：profile 是（半徑比, 高度比），乘上 R；outward = false 時法線朝內。uv0 = (離中心多遠, 部位)。</summary>
        static void Lathe(AquariumMeshData d, Vector2[] profile, float R, int around, Color color, Vector4 uv1, Vector4 uv2, float part, bool outward)
        {
            int from = d.VertexCount;
            var rings = new int[profile.Length][];
            for (int r = 0; r < profile.Length; r++)
            {
                rings[r] = new int[around];
                for (int k = 0; k < around; k++)
                {
                    float a = k * 2f * Mathf.PI / around;
                    var p = new Vector3(Mathf.Cos(a) * profile[r].x * R, profile[r].y * R, Mathf.Sin(a) * profile[r].x * R);
                    rings[r][k] = d.Add(p, Vector3.up, color, new Vector2(profile[r].x, part), uv1, uv2);
                }
            }
            var inside = new Vector3(0f, -0.4f * R, 0f);
            for (int r = 0; r + 1 < profile.Length; r++)
            {
                for (int k = 0; k < around; k++)
                {
                    int j = (k + 1) % around;
                    if (outward)
                    {
                        Outward(d, rings[r][k], rings[r][j], rings[r + 1][j], inside);
                        Outward(d, rings[r][k], rings[r + 1][j], rings[r + 1][k], inside);
                    }
                    else
                    {
                        // 朝內：法線朝向傘裡面（離 inside 近的那一側）
                        Vector3 far = new Vector3(0f, 3f * R, 0f);
                        Outward(d, rings[r][k], rings[r][j], rings[r + 1][j], far);
                        Outward(d, rings[r][k], rings[r + 1][j], rings[r + 1][k], far);
                    }
                }
            }
            d.RecalculateNormals(from);
        }
    }
}
