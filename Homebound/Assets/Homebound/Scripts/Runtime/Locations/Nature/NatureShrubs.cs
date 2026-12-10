using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>灌木、樹籬、落葉的顏色和用圖集的哪一格。</summary>
    public struct ShrubLook
    {
        public Color[] Greens;
        public Color[] Autumn;
        /// <summary>轉色（紅葉、紅色的新芽）的比例。</summary>
        public float Turned;
        public int Cell;
        public int CellCount;
        public float CardSize;
        public float InnerShade;

        static Color C(float r, float g, float b) => new Color(r, g, b, 1f);

        /// <summary>杜鵑（ツツジ）：小的橢圓葉，秋天少數轉紅（推估）。</summary>
        public static ShrubLook Azalea => new ShrubLook
        {
            Greens = new[] { C(0.28f, 0.40f, 0.17f), C(0.24f, 0.36f, 0.15f), C(0.33f, 0.44f, 0.19f) },
            Autumn = new[] { C(0.58f, 0.22f, 0.13f), C(0.62f, 0.40f, 0.16f) },
            Turned = 0.14f, Cell = TreeTextures.ShrubCell, CellCount = 1, CardSize = 0.32f, InnerShade = 0.55f,
        };

        /// <summary>樹籬（カナメモチ、イヌツゲ之類的常綠）：深綠，少數紅色的新芽（推估）。</summary>
        public static ShrubLook Hedge => new ShrubLook
        {
            Greens = new[] { C(0.22f, 0.35f, 0.15f), C(0.27f, 0.40f, 0.18f), C(0.20f, 0.31f, 0.14f) },
            Autumn = new[] { C(0.55f, 0.20f, 0.13f), C(0.45f, 0.42f, 0.18f) },
            Turned = 0.07f, Cell = TreeTextures.HedgeCell, CellCount = 1, CardSize = 0.46f, InnerShade = 0.55f,
        };

        /// <summary>落葉：大部分是乾掉的咖啡色，混著剛掉的黃、橘、紅。</summary>
        public static ShrubLook Litter => new ShrubLook
        {
            Greens = new[] { C(0.48f, 0.36f, 0.22f), C(0.42f, 0.32f, 0.21f), C(0.55f, 0.44f, 0.28f) },
            Autumn = new[] { C(0.86f, 0.64f, 0.22f), C(0.80f, 0.42f, 0.16f), C(0.70f, 0.20f, 0.12f), C(0.92f, 0.78f, 0.25f) },
            Turned = 0.45f, Cell = TreeTextures.LitterCell, CellCount = TreeTextures.LitterCellCount, CardSize = 0.55f, InnerShade = 1f,
        };
    }

    /// <summary>
    /// 灌木、樹籬、落葉（共用；和樹同一組材質）：
    /// <list type="bullet">
    /// <item>灌木：一顆暗的、凹凸不平的芯（樹皮的材質用「密的葉子」的紋路；從縫隙看不到天空），外面一圈葉叢的卡片（輪廓碎碎的，不是一顆圓石頭）。</item>
    /// <item>樹籬：一個暗的方塊芯，看得到的面和頂上一片一片的葉叢（頂上的邊有一些往上翹，不是一條直線）。</item>
    /// <item>落葉：平貼在地上的小片（一片是一小把葉子，不是每一片葉子一個物件），合併在葉叢的網格裡。</item>
    /// </list>
    /// </summary>
    public static class NatureShrubs
    {
        static float Range(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

        static Color32 ToColor32(Color c, float a)
        {
            return new Color32((byte)Mathf.Clamp(Mathf.RoundToInt(c.r * 255f), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(c.g * 255f), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(c.b * 255f), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(a * 255f), 0, 255));
        }

        /// <summary>一張葉叢卡片（四個角、法線、顏色），回傳 true 表示放了。</summary>
        static bool Card(TreeMesh leaves, System.Random r, Vector3 basePoint, Vector3 up, Vector3 facing, float size, ShrubLook look,
            System.Func<Vector3, Vector3> normalAt, float exposure, float flutter, float sway, System.Func<Vector3, float> minHeight, float groundY)
        {
            Vector3 right = Vector3.Cross(facing, up);
            if (right.sqrMagnitude < 1e-5f) right = Vector3.Cross(up, Mathf.Abs(up.y) > 0.9f ? Vector3.right : Vector3.up);
            right.Normalize();
            Vector3 bl = basePoint - right * (size * 0.5f);
            Vector3 br = basePoint + right * (size * 0.5f);
            Vector3 tl = bl + up * size;
            Vector3 tr = br + up * size;
            float lowest = Mathf.Min(Mathf.Min(bl.y, br.y), Mathf.Min(tl.y, tr.y));
            if (lowest < groundY + 0.02f) return false;
            if (minHeight != null)
                foreach (Vector3 c in new[] { bl, br, tl, tr })
                    if (c.y < minHeight(c)) return false;
            Color green = Color.Lerp(look.Greens[r.Next(look.Greens.Length)], look.Greens[r.Next(look.Greens.Length)], Range(r, 0f, 1f)) * Range(r, 0.9f, 1.08f);
            Color turned = look.Autumn[r.Next(look.Autumn.Length)] * Range(r, 0.9f, 1.05f);
            float shade = Mathf.Lerp(look.InnerShade, 1f, exposure);
            Color32 color = ToColor32(TreeSpec.Linear(green) * shade, exposure);
            float packed = TreeMesh.PackColor(TreeSpec.Linear(turned) * shade);
            float mix = Mathf.Clamp01(look.Turned * (0.6f + 0.8f * exposure) + Range(r, -0.08f, 0.08f));
            Rect cell = TreeTextures.Cell(look.Cell + r.Next(Mathf.Max(1, look.CellCount)));
            bool flip = r.NextDouble() < 0.5;
            float u0 = flip ? cell.xMax : cell.xMin, u1 = flip ? cell.xMin : cell.xMax;
            float phase = Range(r, 0f, 6.283f);
            var windLow = new Vector4(phase, 0f, phase * 1.7f, sway * 0.4f);
            var windHigh = new Vector4(phase, 0f, phase * 1.7f, sway);
            int start = leaves.VertexCount;
            leaves.Vertex(bl, normalAt(bl), color, new Vector4(u0, cell.yMin, mix, 0f), windLow, new Vector4(phase, 0f, flutter * 0.3f, packed));
            leaves.Vertex(tl, normalAt(tl), color, new Vector4(u0, cell.yMax, mix, 0f), windHigh, new Vector4(phase, 0f, flutter, packed));
            leaves.Vertex(tr, normalAt(tr), color, new Vector4(u1, cell.yMax, mix, 0f), windHigh, new Vector4(phase, 0f, flutter, packed));
            leaves.Vertex(br, normalAt(br), color, new Vector4(u1, cell.yMin, mix, 0f), windLow, new Vector4(phase, 0f, flutter * 0.3f, packed));
            leaves.Triangle(start, start + 1, start + 2);
            leaves.Triangle(start, start + 2, start + 3);
            return true;
        }

        /// <summary>
        /// 一叢灌木：樹根在 at（地面），半徑 radius、高 height。芯：凹凸不平的橢圓球（暗綠、不透明）；外面：葉叢卡片（回傳卡片數）。
        /// </summary>
        public static int Shrub(TreeMesh core, TreeMesh leaves, Vector3 at, float radius, float height, int seed, ShrubLook look, System.Func<Vector3, float> minHeight = null)
        {
            var r = new System.Random(seed);
            var center = new Vector3(at.x, at.y + height * 0.46f, at.z);
            var radii = new Vector3(radius * 0.7f, height * 0.38f, radius * 0.7f);
            Color coreColor = TreeSpec.Linear(look.Greens[0]) * 0.55f;
            Blob(core, center, radii, 0.22f, r.Next(), ToColor32(coreColor, 1f), 8, 5);
            Vector3 Outward(Vector3 p)
            {
                var n = new Vector3((p.x - center.x) / (radii.x * radii.x), (p.y - center.y) / (radii.y * radii.y), (p.z - center.z) / (radii.z * radii.z));
                return n.sqrMagnitude < 1e-8f ? Vector3.up : n.normalized;
            }
            float area = 2f * Mathf.PI * radius * (radius + height) * 0.75f;
            // 卡片多一點、小一點：芯幾乎被蓋住，看起來是一叢葉子、不是一顆綠色的石頭
            int count = Mathf.Clamp(Mathf.RoundToInt(area / (look.CardSize * look.CardSize) * 2.4f), 12, 90);
            int placed = 0;
            for (int i = 0; i < count; i++)
            {
                Vector3 dir;
                do
                {
                    dir = new Vector3(Range(r, -1f, 1f), Range(r, -0.6f, 1f), Range(r, -1f, 1f));
                } while (dir.sqrMagnitude > 1f || dir.sqrMagnitude < 0.04f);
                dir.Normalize();
                Vector3 p = center + new Vector3(dir.x * radii.x, dir.y * radii.y, dir.z * radii.z) * Range(r, 0.8f, 1.0f);
                Vector3 n = Outward(p);
                Vector3 up = (n * 0.7f + Vector3.up * 0.5f + new Vector3(Range(r, -0.3f, 0.3f), 0f, Range(r, -0.3f, 0.3f))).normalized;
                Vector3 facing = (n + new Vector3(Range(r, -0.6f, 0.6f), Range(r, -0.3f, 0.6f), Range(r, -0.6f, 0.6f))).normalized;
                float size = look.CardSize * Range(r, 0.8f, 1.15f);
                float exposure = Mathf.Clamp01(0.55f + 0.45f * dir.y);
                if (Card(leaves, r, p - up * (size * 0.35f), up, facing, size, look, x => Vector3.Lerp(n, Outward(x), 0.7f).normalized, exposure, 0.5f, 0.15f, minHeight, at.y))
                    placed++;
            }
            return placed;
        }

        /// <summary>
        /// 一段樹籬：方塊 (x0..x1, 地面 y0..頂 y1, z0..z1)。芯是暗綠的方塊（往內縮一點），葉叢卡片蓋在要看得到的面（faces：+X、-X、+Z、-Z 四個位元）和頂上；
        /// spacing 是卡片的間隔（公尺）。回傳卡片數。
        /// </summary>
        public static int Hedge(TreeMesh core, TreeMesh leaves, float x0, float x1, float y0, float y1, float z0, float z1, int seed, ShrubLook look,
            int faces = 0xF, float spacing = 0.32f, System.Func<Vector3, float> minHeight = null)
        {
            var r = new System.Random(seed);
            const float inset = 0.07f;
            Color32 coreColor = ToColor32(TreeSpec.Linear(look.Greens[0]) * 0.6f, 1f);
            Box(core, new Vector3(x0 + inset, y0, z0 + inset), new Vector3(x1 - inset, y1 - inset, z1 - inset), coreColor);
            var center = new Vector3((x0 + x1) / 2f, (y0 + y1) / 2f, (z0 + z1) / 2f);
            int placed = 0;
            // 四個側面
            (Vector3 n, int bit)[] sides = { (Vector3.right, 1), (Vector3.left, 2), (Vector3.forward, 4), (Vector3.back, 8) };
            foreach ((Vector3 n, int bit) in sides)
            {
                if ((faces & bit) == 0) continue;
                bool alongX = Mathf.Abs(n.z) > 0.5f;
                float a0 = alongX ? x0 : z0, a1 = alongX ? x1 : z1;
                float plane = n.x > 0.5f ? x1 : n.x < -0.5f ? x0 : n.z > 0.5f ? z1 : z0;
                for (float a = a0 + spacing * 0.4f; a < a1 - spacing * 0.2f; a += spacing)
                {
                    for (float y = y0 + 0.24f; y < y1 - 0.05f; y += spacing * 0.85f)
                    {
                        float along = a + Range(r, -spacing * 0.35f, spacing * 0.35f);
                        float h = Mathf.Min(y + Range(r, -0.08f, 0.08f), y1 - 0.12f);
                        Vector3 p = alongX ? new Vector3(along, h, plane - n.z * 0.12f) : new Vector3(plane - n.x * 0.12f, h, along);
                        // 往外翹一點（樹籬看起來是毛毛的，不是平的牆），但不多：外面最多多 0.2 公尺左右，不伸進旁邊的園路
                        Vector3 up = (n * 0.25f + Vector3.up * 0.95f + new Vector3(Range(r, -0.3f, 0.3f), 0f, Range(r, -0.3f, 0.3f))).normalized;
                        // 卡片大致面向外（左右的方向沿著樹籬，不會整張往外伸出去）
                        Vector3 facing = (n + new Vector3(Range(r, -0.25f, 0.25f), Range(r, -0.1f, 0.3f), Range(r, -0.25f, 0.25f))).normalized;
                        float size = look.CardSize * Range(r, 0.85f, 1.15f);
                        float exposure = Mathf.Clamp01(0.55f + 0.4f * (h - y0) / Mathf.Max(0.3f, y1 - y0));
                        Vector3 rounded = (n + Vector3.up * 0.25f).normalized;
                        if (Card(leaves, r, p - up * (size * 0.3f), up, facing, size, look, x => rounded, exposure, 0.4f, 0.06f, minHeight, y0)) placed++;
                    }
                }
            }
            // 頂上：卡片往上翹，輪廓不是一條直線
            for (float x = x0 + spacing * 0.3f; x < x1; x += spacing)
            {
                for (float z = z0 + spacing * 0.3f; z < z1; z += spacing)
                {
                    var p = new Vector3(x + Range(r, -0.15f, 0.15f), y1 - Range(r, 0.04f, 0.1f), z + Range(r, -0.15f, 0.15f));
                    var side = new Vector3(p.x - center.x, 0f, p.z - center.z);
                    // 頂上的卡片斜躺著（修剪過的樹籬頂是平的，只有一點點翹起來）：起伏 10 公分左右，輪廓不是一條直線
                    float a = Range(r, 0f, 6.283f);
                    var lay = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 up = (lay + Vector3.up * Range(r, 0.1f, 0.3f)).normalized;
                    // 卡片的根部往卡片伸的反方向退，整張卡片在樹籬的頂上（邊上的往外最多多一點點）
                    float size0 = look.CardSize * 0.9f;
                    p -= lay * (size0 * 0.45f);
                    p.x = Mathf.Clamp(p.x, x0 + 0.05f - lay.x * size0 * 0.5f, x1 - 0.05f - lay.x * size0 * 0.5f);
                    p.z = Mathf.Clamp(p.z, z0 + 0.05f - lay.z * size0 * 0.5f, z1 - 0.05f - lay.z * size0 * 0.5f);
                    Vector3 facing = (Vector3.up * 0.9f + new Vector3(Range(r, -0.4f, 0.4f), 0f, Range(r, -0.4f, 0.4f))).normalized;
                    float size = look.CardSize * Range(r, 0.75f, 1.05f);
                    if (Card(leaves, r, p, up, facing, size, look, q => (Vector3.up + side.normalized * 0.2f).normalized, 1f, 0.6f, 0.08f, minHeight, y0)) placed++;
                }
            }
            return placed;
        }

        /// <summary>
        /// 落葉：圓心 center、半徑 radius 的範圍裡 count 片（一片是一小把葉子，平貼在地上）。groundY(位置) 是地面的高度（不同高度交界的地方不放）；
        /// allowed(位置) 是 false 的地方不放（水面、可走範圍以外的地方……）。回傳放了幾片。
        /// </summary>
        public static int Litter(TreeMesh leaves, Vector3 center, float radius, int count, int seed, ShrubLook look,
            System.Func<Vector3, float> groundY, System.Func<Vector3, bool> allowed)
        {
            var r = new System.Random(seed);
            int placed = 0;
            for (int i = 0; i < count; i++)
            {
                float a = Range(r, 0f, 6.283f);
                float d = radius * Mathf.Sqrt(Range(r, 0f, 1f));
                var p = new Vector3(center.x + Mathf.Cos(a) * d, 0f, center.z + Mathf.Sin(a) * d);
                float size = look.CardSize * Range(r, 0.8f, 1.25f);
                float rot = Range(r, 0f, 6.283f);
                var right = new Vector3(Mathf.Cos(rot), 0f, Mathf.Sin(rot));
                var fwd = new Vector3(-right.z, 0f, right.x);
                Vector3[] corners = { p - right * (size / 2f) - fwd * (size / 2f), p - right * (size / 2f) + fwd * (size / 2f), p + right * (size / 2f) + fwd * (size / 2f), p + right * (size / 2f) - fwd * (size / 2f) };
                float y = groundY(p);
                bool ok = allowed == null || allowed(p);
                foreach (Vector3 c in corners)
                {
                    if (!ok) break;
                    if (Mathf.Abs(groundY(c) - y) > 0.002f || (allowed != null && !allowed(c))) ok = false;
                }
                if (!ok) continue;
                // 疊在一起的片錯開一點點高度（不會閃）
                float lift = 0.006f + (i % 7) * 0.0015f;
                Color dry = Color.Lerp(look.Greens[r.Next(look.Greens.Length)], look.Greens[r.Next(look.Greens.Length)], Range(r, 0f, 1f)) * Range(r, 0.85f, 1.1f);
                Color fresh = look.Autumn[r.Next(look.Autumn.Length)] * Range(r, 0.9f, 1.05f);
                Color32 color = ToColor32(TreeSpec.Linear(dry), 0.3f);
                float packed = TreeMesh.PackColor(TreeSpec.Linear(fresh));
                float mix = Mathf.Clamp01(look.Turned + Range(r, -0.2f, 0.2f));
                Rect cell = TreeTextures.Cell(look.Cell + r.Next(Mathf.Max(1, look.CellCount)));
                int start = leaves.VertexCount;
                var uvs = new[] { new Vector2(cell.xMin, cell.yMin), new Vector2(cell.xMin, cell.yMax), new Vector2(cell.xMax, cell.yMax), new Vector2(cell.xMax, cell.yMin) };
                for (int k = 0; k < 4; k++)
                {
                    Vector3 c = corners[k];
                    c.y = y + lift;
                    leaves.Vertex(c, Vector3.up, color, new Vector4(uvs[k].x, uvs[k].y, mix, 1f), Vector4.zero, new Vector4(0f, 0f, 0f, packed));
                }
                leaves.Triangle(start, start + 1, start + 2);
                leaves.Triangle(start, start + 2, start + 3);
                placed++;
            }
            return placed;
        }

        /// <summary>凹凸不平的橢圓球（灌木的芯）：不透明、不動。</summary>
        static void Blob(TreeMesh mesh, Vector3 center, Vector3 radii, float bumpiness, int seed, Color32 color, int longitude, int latitude)
        {
            var random = new System.Random(seed);
            var k = new Vector3[3];
            var phases = new float[3];
            for (int i = 0; i < 3; i++)
            {
                k[i] = new Vector3(Range(random, -1f, 1f), Range(random, -1f, 1f), Range(random, -1f, 1f)).normalized * (3f + i * 2.4f);
                phases[i] = Range(random, 0f, 6.283f);
            }
            int start = mesh.VertexCount;
            for (int j = 0; j <= latitude; j++)
            {
                float phi = Mathf.PI * j / latitude;
                for (int i = 0; i <= longitude; i++)
                {
                    float theta = Mathf.PI * 2f * (i % longitude) / longitude;
                    var unit = new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(theta));
                    float n = 0f;
                    for (int o = 0; o < 3; o++) n += Mathf.Sin(Vector3.Dot(unit, k[o]) + phases[o]) / (o + 1);
                    float scale = 1f + bumpiness * n / 1.83f;
                    Vector3 offset = Vector3.Scale(unit, radii) * scale;
                    var normal = new Vector3(offset.x / (radii.x * radii.x), offset.y / (radii.y * radii.y), offset.z / (radii.z * radii.z)).normalized;
                    mesh.Vertex(center + offset, normal, color, new Vector4(theta * 0.5f, phi * 0.5f, 3f, 0f), Vector4.zero, Vector4.zero);
                }
            }
            int row = longitude + 1;
            for (int j = 0; j < latitude; j++)
            {
                for (int i = 0; i < longitude; i++)
                {
                    int a = start + j * row + i;
                    int b = a + row;
                    mesh.Triangle(a, a + 1, b);
                    mesh.Triangle(a + 1, b + 1, b);
                }
            }
        }

        /// <summary>方塊（樹籬的芯）：四個側面和頂（沒有底），紋路是「密的葉子」，uv 以公尺計。</summary>
        static void Box(TreeMesh mesh, Vector3 min, Vector3 max, Color32 color)
        {
            Vector3 size = max - min;
            Vector3 c = (min + max) / 2f;
            Vector3 h = size / 2f;
            (Vector3 n, Vector3 right, Vector3 up, float w, float hgt)[] faces =
            {
                (Vector3.forward, Vector3.left, Vector3.up, size.x, size.y),
                (Vector3.back, Vector3.right, Vector3.up, size.x, size.y),
                (Vector3.right, Vector3.forward, Vector3.up, size.z, size.y),
                (Vector3.left, Vector3.back, Vector3.up, size.z, size.y),
                (Vector3.up, Vector3.right, Vector3.forward, size.x, size.z),
            };
            foreach ((Vector3 n, Vector3 right, Vector3 up, float w, float hgt) in faces)
            {
                Vector3 fc = c + Vector3.Scale(n, h);
                Vector3 rr = right * (w / 2f), uu = up * (hgt / 2f);
                int s = mesh.VertexCount;
                const float tile = 0.6f;
                mesh.Vertex(fc - rr - uu, n, color, new Vector4(0f, 0f, 3f, 0f), Vector4.zero, Vector4.zero);
                mesh.Vertex(fc - rr + uu, n, color, new Vector4(0f, hgt / tile, 3f, 0f), Vector4.zero, Vector4.zero);
                mesh.Vertex(fc + rr + uu, n, color, new Vector4(w / tile, hgt / tile, 3f, 0f), Vector4.zero, Vector4.zero);
                mesh.Vertex(fc + rr - uu, n, color, new Vector4(w / tile, 0f, 3f, 0f), Vector4.zero, Vector4.zero);
                mesh.Triangle(s, s + 1, s + 2);
                mesh.Triangle(s, s + 2, s + 3);
            }
        }
    }
}
