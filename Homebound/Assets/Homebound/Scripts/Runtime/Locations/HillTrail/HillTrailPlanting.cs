using System.Collections.Generic;
using UnityEngine;
using S = Homebound.Runtime.Locations.HillTrailSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 山上的步道的植物：秋天的郊山的雜木林（推估：關東近郊的低山常見的組成）。
    /// <list type="bullet">
    /// <item>樹（低面數、全部合併成「樹葉」一個材質）：コナラ（黃、黃綠、橘褐混在一起，是主要的樹）、イロハモミジ（紅、橘紅，只在幾個地方點綴）、
    /// ヤマザクラ（橘、紅褐）、常綠的シイ・カシ（深綠、圓的樹冠，擋住低角度的陽光，步道的樹蔭）、スギ（深綠的圓錐，斜坡上成片）。
    /// 樹冠是幾團凹凸不平的球，每一團的顏色略有不同（「綠、黃、橘、紅混在一起，不要整片大紅」）。</item>
    /// <item>灌木（アオキ之類的常綠低木）、林床的笹、路邊的雜草、空地上的矮草、芒草（穗在逆光下發亮）。</item>
    /// <item>步道旁、空地旁、觀景台旁的樹是一棵一棵手放的（<see cref="NearTrees"/>，細一點）；斜坡上的樹照亂數撒（簡單一點），
    /// 避開步道、看景的視線（<see cref="Allowed"/>）。</item>
    /// </list>
    /// 會被風吹的部分：樹冠（越外面、越上面動得越多）、草的葉和穗。步道旁的樹幹有碰撞體。
    /// 可走範圍裡只有很矮的草（低於 0.2 公尺：空地的草地）；其他的草、灌木都離可走範圍 0.3 公尺以上。
    /// </summary>
    public static class HillTrailPlanting
    {
        public const string TrunkName = "樹幹";

        public enum Kind
        {
            Konara,
            Maple,
            Cherry,
            Evergreen,
            Cedar,
        }

        /// <summary>一棵樹：位置（地面的 x、z）、種類、高、樹冠的半徑、樹冠下緣的高度（都從樹根量）。</summary>
        public readonly struct Tree
        {
            public readonly Vector3 At;
            public readonly Kind Kind;
            public readonly float Height;
            public readonly float Spread;
            public readonly float CrownBottom;

            public Tree(float x, float z, Kind kind, float height, float spread, float crownBottom)
            {
                At = new Vector3(x, 0f, z);
                Kind = kind;
                Height = height;
                Spread = spread;
                CrownBottom = crownBottom;
            }

            public float BaseY => S.GroundHeight(At.x, At.z);
        }

        /// <summary>
        /// 步道、空地、觀景台旁的樹（手放；高度從樹根算，樹根在地形上）。
        /// 爬步道的活動點（z = 11）右前方是兩棵常綠樹和一棵コナラ：低角度的陽光被擋住，兩個人的臉在穩定的樹蔭裡。
        /// 空地的東側（看得到山下的那一邊）只放兩棵紅葉的イロハモミジ當框，中間留給景；觀景台前方不放樹（視線越過欄杆看城市）。
        /// </summary>
        public static readonly Tree[] NearTrees =
        {
            // 起點的平台旁
            new Tree(-3.3f, 1.6f, Kind.Konara, 11.5f, 3.6f, 3.2f),
            new Tree(3.4f, 0.4f, Kind.Evergreen, 10.0f, 3.2f, 2.8f),
            new Tree(2.9f, 5.4f, Kind.Konara, 12.0f, 3.4f, 3.4f),
            new Tree(-2.7f, 6.4f, Kind.Cherry, 9.5f, 3.2f, 3.0f),
            new Tree(-6.0f, -2.5f, Kind.Cedar, 17f, 2.6f, 3.0f),
            new Tree(6.2f, -1.5f, Kind.Cedar, 18f, 2.7f, 3.0f),
            // 爬步道的活動點（z = 11）：右前方的常綠樹（樹蔭）、左後方木椅上面的コナラ
            new Tree(2.45f, 9.6f, Kind.Evergreen, 11.0f, 3.4f, 2.4f),
            new Tree(3.0f, 13.4f, Kind.Evergreen, 12.0f, 3.6f, 2.4f),
            new Tree(5.3f, 11.3f, Kind.Konara, 13.0f, 3.8f, 3.6f),
            new Tree(-3.1f, 9.2f, Kind.Konara, 12.5f, 3.8f, 3.4f),
            new Tree(-2.9f, 14.0f, Kind.Maple, 6.5f, 2.8f, 2.4f),
            // 往右彎
            new Tree(3.9f, 16.6f, Kind.Cherry, 10.5f, 3.5f, 3.0f),
            new Tree(-2.3f, 18.6f, Kind.Konara, 11.5f, 3.4f, 3.2f),
            new Tree(4.6f, 20.4f, Kind.Evergreen, 11.0f, 3.2f, 2.8f),
            // 空地：西側（步道那一側）兩棵コナラ、東側兩棵イロハモミジ（紅葉的框）、南端一棵ヤマザクラ
            new Tree(5.0f, 23.6f, Kind.Konara, 13.0f, 4.0f, 3.6f),
            new Tree(5.2f, 28.8f, Kind.Konara, 12.0f, 3.6f, 3.4f),
            new Tree(-7.9f, 21.6f, Kind.Maple, 7.0f, 3.0f, 2.4f),
            new Tree(-8.1f, 29.6f, Kind.Maple, 7.5f, 3.2f, 2.4f),
            new Tree(-1.6f, 32.0f, Kind.Cherry, 10.0f, 3.4f, 3.0f),
            new Tree(-4.6f, 19.2f, Kind.Konara, 11.0f, 3.2f, 3.0f),
            // 往觀景台：左側（z 33–38）只有低的灌木和芒草（從樹間看得到山下）；右側常綠樹、コナラ
            new Tree(3.4f, 33.6f, Kind.Evergreen, 11.5f, 3.4f, 2.8f),
            new Tree(2.9f, 38.6f, Kind.Konara, 11.0f, 3.2f, 3.0f),
            new Tree(-2.6f, 40.2f, Kind.Konara, 10.5f, 3.0f, 3.0f),
            // 觀景台的兩側（框住景，不擋正前方）：右邊（太陽那一側）一棵逆光的イロハモミジ
            new Tree(-5.9f, 45.6f, Kind.Konara, 10.0f, 3.2f, 3.2f),
            new Tree(5.6f, 44.2f, Kind.Maple, 7.0f, 3.0f, 2.4f),
        };

        /// <summary>每棵樹的樹冠中心（地面的高度另外算）和半徑：地上的光斑用。</summary>
        public static (Vector3 center, float radius) Crown(Tree t)
        {
            float mid = t.BaseY + (t.CrownBottom + t.Height) / 2f;
            return (new Vector3(t.At.x, mid, t.At.z), t.Spread);
        }

        /// <summary>
        /// 地面上 (x, z) 頭上的樹冠有多濃（0–1）：從這一點往太陽的方向看過去，在樹冠的高度穿過幾棵樹的樹冠
        /// （下午的太陽很低，樹影落在樹的反方向、離樹很遠的地方）。只用來決定「這裡的光斑是不是樹葉間透下來的」。
        /// </summary>
        public static float CanopyOver(IReadOnlyList<(Vector3 center, float radius)> crowns, float x, float z)
        {
            Vector3 sun = S.SunDirection;
            var flat = new Vector2(sun.x, sun.z);
            float sum = 0f;
            foreach ((Vector3 center, float radius) in crowns)
            {
                float rise = Mathf.Max(0f, center.y);
                Vector2 p = new Vector2(x, z) + flat * (rise / Mathf.Max(sun.y, 0.2f));
                float d = Vector2.Distance(p, new Vector2(center.x, center.z));
                sum += Mathf.Clamp01((radius * 1.1f - d) / (radius * 0.6f));
            }
            return Mathf.Clamp01(sum);
        }

        /// <summary>建出所有的植物；回傳步道附近的樹冠（地面的光斑用）。</summary>
        public static List<(Vector3 center, float radius)> Build(HillTrailContext c, IWalkableArea walkable)
        {
            var random = new System.Random(c.Seed + 101);
            var crowns = new List<(Vector3 center, float radius)>();
            foreach (Tree t in NearTrees)
            {
                BuildTree(c, t, random, detailed: true, walkable);
                crowns.Add(Crown(t));
            }
            foreach (Tree t in SlopeTrees(c.Seed + 7, walkable))
            {
                BuildTree(c, t, random, detailed: false, walkable);
                if (Mathf.Abs(t.At.x) < 22f && t.At.z > -12f && t.At.z < 58f) crowns.Add(Crown(t));
            }
            BuildSlopeCanopy(c, random);
            BuildShrubs(c, random, walkable);
            BuildGrass(c, random, walkable);
            BuildSusuki(c, random, walkable);
            return crowns;
        }

        // ---- 樹 ----

        /// <summary>樹冠一團的顏色（秋天）：照種類抽，每一團略有不同。</summary>
        static Color CrownColor(Kind kind, System.Random r)
        {
            float v = Range(r, 0.88f, 1.08f);
            double pick = r.NextDouble();
            switch (kind)
            {
                case Kind.Maple:
                    if (pick < 0.45) return new Color(0.70f, 0.13f, 0.07f) * v;
                    if (pick < 0.75) return new Color(0.80f, 0.30f, 0.09f) * v;
                    if (pick < 0.9) return new Color(0.84f, 0.52f, 0.14f) * v;
                    return new Color(0.42f, 0.48f, 0.18f) * v;
                case Kind.Cherry:
                    if (pick < 0.35) return new Color(0.74f, 0.36f, 0.12f) * v;
                    if (pick < 0.6) return new Color(0.58f, 0.22f, 0.10f) * v;
                    if (pick < 0.85) return new Color(0.70f, 0.55f, 0.20f) * v;
                    return new Color(0.40f, 0.44f, 0.18f) * v;
                case Kind.Evergreen:
                    return (pick < 0.7 ? new Color(0.13f, 0.24f, 0.12f) : new Color(0.17f, 0.28f, 0.13f)) * v;
                case Kind.Cedar:
                    return new Color(0.12f, 0.20f, 0.11f) * v;
                default:
                    // コナラ：黃綠、黃、橘褐、還沒變的綠混在一起
                    if (pick < 0.28) return new Color(0.48f, 0.52f, 0.20f) * v;
                    if (pick < 0.55) return new Color(0.74f, 0.62f, 0.22f) * v;
                    if (pick < 0.75) return new Color(0.66f, 0.42f, 0.16f) * v;
                    return new Color(0.30f, 0.40f, 0.15f) * v;
            }
        }

        static readonly Color Bark = new Color(0.36f, 0.31f, 0.26f);

        /// <summary>
        /// 一棵樹：樹幹（往上變細，根元稍微張開；URP Lit 的樹皮）、往上分出的幾根枝、幾團樹冠（杉是一層一層的圓錐）。
        /// 樹冠的每一團 = 裡面一顆凹凸不平的球（撐住形狀、不透光）＋外圍一片一片的葉叢（<see cref="HillTrailNatureMesh.AddLeafCards"/>：輪廓碎碎的）。
        /// 樹冠下緣至少 <see cref="Tree.CrownBottom"/> 公尺。detailed：步道旁的樹（團比較多、葉叢比較多、樹幹有碰撞體）。
        /// </summary>
        static void BuildTree(HillTrailContext c, Tree t, System.Random r, bool detailed, IWalkableArea walkable)
        {
            HillTrailMaterials m = c.M;
            float baseY = t.BaseY;
            var root = new Vector3(t.At.x, baseY, t.At.z);
            float phase = Range(r, 0f, 6.28f);
            HillTrailNatureMesh mesh = c.Nature(m.Foliage, t.At);
            HillTrailNatureMesh cards = c.Nature(m.FoliageCards, t.At);
            HomeStreetMeshBuilder bark = c.Mesh(m.LogBark, t.At);
            float trunkRadius = 0.10f + t.Height * 0.013f;
            if (t.Kind == Kind.Cedar)
            {
                bark.AddCylinder(root + Vector3.down * 0.1f, root + Vector3.up * t.Height * 0.92f, trunkRadius, trunkRadius * 0.25f, detailed ? 7 : 5, false, false);
                int layers = detailed ? 5 : 4;
                for (int i = 0; i < layers; i++)
                {
                    float f = (float)i / layers;
                    float y = Mathf.Lerp(t.CrownBottom, t.Height * 0.86f, f);
                    float radius = Mathf.Lerp(t.Spread, t.Spread * 0.28f, f);
                    float height = (t.Height - t.CrownBottom) * 0.42f;
                    Color color = CrownColor(t.Kind, r);
                    mesh.AddCone(root + Vector3.up * y, radius * 0.85f, height, detailed ? 9 : 7, color * 0.7f, phase, 0.4f,
                        Mathf.Lerp(0.15f, 0.5f, f), Mathf.Lerp(0.4f, 0.9f, f), r.Next());
                    // 一層一層往下垂的枝葉：圓錐的表面上一圈葉叢（輪廓不是平滑的圓錐）
                    Vector3 mid = root + Vector3.up * (y + height * 0.38f);
                    var radii = new Vector3(radius * 0.85f, height * 0.42f, radius * 0.85f);
                    float wBase = Mathf.Lerp(0.15f, 0.5f, f);
                    cards.AddLeafCards(mid, radii, detailed ? 22 : 10, Mathf.Clamp(radius * 0.55f, 0.8f, 1.3f), color, phase, 0.4f, local => wBase + 0.2f * Mathf.Clamp01(local.y + 0.5f), r.Next(),
                        OverhangsWalkable(t, walkable) ? 2.05f : float.NegativeInfinity);
                }
                if (detailed) c.PoleSolid(TrunkName, root, t.CrownBottom, trunkRadius);
                return;
            }

            // 樹冠伸到可走範圍上方的樹：葉叢最低到 2.05 公尺（頭的高度以上；可走範圍的地面是 y = 0）
            float minCardY = OverhangsWalkable(t, walkable) ? 2.05f : float.NegativeInfinity;
            float trunkTop = Mathf.Max(t.CrownBottom + 0.6f, t.Height * (t.Kind == Kind.Maple ? 0.34f : 0.45f));
            var lean = new Vector3(Range(r, -0.25f, 0.25f), 0f, Range(r, -0.25f, 0.25f));
            Vector3 top = root + Vector3.up * trunkTop + lean;
            bark.AddCylinder(root + Vector3.down * 0.15f, top, trunkRadius, trunkRadius * 0.72f, detailed ? 8 : 6, false, false);
            if (detailed) bark.AddCylinder(root + Vector3.down * 0.15f, root + Vector3.up * 0.5f, trunkRadius * 1.45f, trunkRadius, 8, false, false);

            int clumps = detailed ? (t.Kind == Kind.Maple ? 9 : t.Kind == Kind.Evergreen ? 8 : 10) : 4;
            float crownBase = baseY + t.CrownBottom;
            float crownSpan = Mathf.Max(t.Height - t.CrownBottom, 1f);
            // イロハモミジは平たい樹冠（層になる）、常綠樹は丸く密
            float flatten = t.Kind == Kind.Maple ? 0.5f : t.Kind == Kind.Evergreen ? 0.85f : 0.7f;
            float cardSize = detailed ? Mathf.Clamp(t.Spread * 0.4f, 1.0f, 1.6f) : Mathf.Clamp(t.Spread * 0.45f, 1.3f, 1.8f);
            for (int i = 0; i < clumps; i++)
            {
                float f = (float)i / clumps;
                float angle = f * Mathf.PI * 2f * 1.618f + Range(r, -0.4f, 0.4f);
                bool center = i == 0;
                float reach = center ? 0f : t.Spread * Range(r, 0.25f, 0.55f);
                float radius = t.Spread * (center ? 0.62f : detailed ? Range(r, 0.38f, 0.52f) : Range(r, 0.48f, 0.6f));
                float yHalf = radius * flatten;
                float y = center ? t.Height - yHalf : Mathf.Lerp(t.CrownBottom + yHalf, t.Height - yHalf * 1.1f, Range(r, 0.1f, 0.8f));
                y = Mathf.Max(y, t.CrownBottom + yHalf);
                var clump = new Vector3(t.At.x + Mathf.Cos(angle) * reach, baseY + y, t.At.z + Mathf.Sin(angle) * reach) + lean;
                // 每一團都有一根枝接到樹幹（2026-12-10 trees：以前斜坡上的樹只有一半的團有枝、中間那團沒有，看起來像浮在空中）
                bark.AddCylinder(top, Vector3.Lerp(top, clump, center ? 0.6f : 0.75f), trunkRadius * (center ? 0.55f : 0.42f), trunkRadius * 0.16f, detailed ? 5 : 4, false, false);
                Color color = CrownColor(t.Kind, r);
                Vector3 clumpCenter = clump;
                float half = yHalf;
                System.Func<Vector3, float> wind = local =>
                {
                    float worldY = clumpCenter.y + local.y * half;
                    float outer = new Vector2(local.x, local.z).magnitude;
                    return 0.15f + 0.55f * Mathf.Clamp01((worldY - crownBase) / crownSpan) + 0.3f * Mathf.Clamp01(outer);
                };
                var radii = new Vector3(radius * 1.08f, yHalf, radius);
                // 樹冠的一團 = 一大叢一片一片的葉叢（輪廓碎碎的、看得到一片片的葉子）＋裡面一顆小而暗的球（樹冠裡面的陰影，從縫隙看不到天空）
                // （芯比 0.58 再小一點：從樹下往上看，芯的底面像吊著的一顆深色的球：2026-12-10 截圖）
                // 芯往上移、再小一點、不那麼暗（2026-12-10 trees：從樹下往上看，芯的底面像吊著的一顆深色的球）：
                // 樹冠下緣是一片片的葉叢，芯只在上半部擋住天空
                mesh.AddBlob(clump + Vector3.up * (yHalf * 0.35f), radii * 0.4f, 0.3f, r.Next(), color * 0.72f, phase + f * 0.6f, 1f, wind, 7, 5);
                float area = 4f * Mathf.PI * Mathf.Pow(radii.x * radii.y * radii.z, 2f / 3f);
                int count = Mathf.Clamp(Mathf.RoundToInt(area / (cardSize * cardSize) * (detailed ? 2.6f : 1.5f)), detailed ? 18 : 10, detailed ? 70 : 30);
                cards.AddLeafCards(clump, radii, count, cardSize, color, phase + f * 0.6f, 1f, wind, r.Next(), minCardY);
            }
            if (detailed) c.PoleSolid(TrunkName, root, trunkTop - 0.2f, trunkRadius);
        }

        /// <summary>
        /// 稜線兩側斜坡上的樹（照亂數撒）：離步道、空地、觀景台的平地 2.5–34 公尺，種類照比例抽。
        /// 避開：可走範圍附近、觀景台往前看城市的視線、步道左側的兩個看得到山下的缺口、涼亭往東看的景（<see cref="Allowed"/>）。
        /// </summary>
        public static List<Tree> SlopeTrees(int seed, IWalkableArea walkable)
        {
            var r = new System.Random(seed);
            var list = new List<Tree>();
            var taken = new List<Vector3>();
            foreach (Tree t in NearTrees) taken.Add(t.At);
            int attempts = 0;
            while (list.Count < 95 && attempts < 4000)
            {
                attempts++;
                float x = Range(r, -34f, 34f), z = Range(r, -22f, 70f);
                float d = S.DistanceToFlat(x, z);
                if (d < 2.5f || d > 34f) continue;
                var at = new Vector3(x, 0f, z);
                bool near = false;
                foreach (Vector3 other in taken)
                    if ((other - at).sqrMagnitude < 3.8f * 3.8f) { near = true; break; }
                if (near) continue;
                double pick = r.NextDouble();
                Kind kind = pick < 0.40 ? Kind.Konara : pick < 0.62 ? Kind.Evergreen : pick < 0.80 ? Kind.Cedar : pick < 0.91 ? Kind.Cherry : Kind.Maple;
                float height = kind == Kind.Cedar ? Range(r, 15f, 20f) : kind == Kind.Maple ? Range(r, 6f, 8f) : Range(r, 9f, 14f);
                float spread = kind == Kind.Cedar ? Range(r, 2.2f, 2.8f) : Range(r, 2.8f, 4.0f);
                var tree = new Tree(x, z, kind, height, spread, kind == Kind.Cedar ? 3f : Range(r, 2.6f, 3.6f));
                if (!Allowed(tree, walkable)) continue;
                if (kind == Kind.Cedar && NearLookoutView(tree.At)) continue;
                list.Add(tree);
                taken.Add(at);
            }
            return list;
        }

        /// <summary>這棵樹能不能種在這裡：不伸到可走範圍上方太低的地方、不擋觀景台的景、不擋步道左側的缺口、不擋涼亭往東看的景。</summary>
        public static bool Allowed(Tree t, IWalkableArea walkable)
        {
            float baseY = t.BaseY;
            if (walkable.Contains(t.At, 1.2f)) return false;
            // 樹冠的範圍裡如果有可走的地方，樹冠下緣（離可走的地面）至少 2.4 公尺
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f;
                var p = new Vector3(t.At.x + Mathf.Cos(a) * t.Spread * 1.3f, 0f, t.At.z + Mathf.Sin(a) * t.Spread * 1.3f);
                if (walkable.Contains(p) && baseY + t.CrownBottom < 2.4f) return false;
            }
            // 觀景台往前看：樹頂不能擋到城市
            if (BlocksLookoutView(t.At.x, t.At.z, baseY + t.Height + t.Spread * 0.3f)) return false;
            // 步道左側的缺口（從樹間看得到山下的城市）
            if (t.At.x < -1f && t.At.x > -26f && ((t.At.z > 2.5f && t.At.z < 8.5f) || (t.At.z > 31.5f && t.At.z < 39.5f)) && baseY + t.Height > -2f) return false;
            // 空地的東側（涼亭往外看的景）
            if (t.At.x < -9f && t.At.z > 21.5f && t.At.z < 29.5f && baseY + t.Height > -1f) return false;
            return true;
        }

        /// <summary>
        /// 觀景台往前看的斜坡：一片樹海。
        /// <list type="bullet">
        /// <item>正前方左右 70 度、離眼睛 24–140 公尺：密密的樹（約 4 公尺一棵），樹頂幾乎貼著「看城市最近那一邊的視線」（再低 0.8 公尺）——
        /// 從觀景台往下看是連成一片的秋天的樹冠（看不到地面），一直接到山腳的城市；陡的斜坡上的樹比較高（最高 18 公尺）。
        /// 70 公尺內的樹冠有葉叢（輪廓碎碎的）。</item>
        /// <item>其他方向、更遠的斜坡（到 230 公尺）：疏一點、小一點的樹冠（遠的森林另外靠地形的紋理）。</item>
        /// </list>
        /// 樹冠都很大、很低（看不到樹幹）。越遠越小（山腳的城市是縮小的模型）。
        /// </summary>
        static void BuildSlopeCanopy(HillTrailContext c, System.Random r)
        {
            HillTrailMaterials m = c.M;
            Vector3 eye = S.PanoramaEye;
            float slope = (eye.y - S.PlainY) / S.CityNear;
            var taken = new List<Vector2>();
            int placed = 0;
            for (int attempt = 0; attempt < 20000 && placed < 520; attempt++)
            {
                bool front = placed < 400;
                float angle = (front ? Range(r, -70f, 70f) : Range(r, -130f, 100f)) * Mathf.Deg2Rad;
                float distance = front ? Mathf.Lerp(24f, 140f, Mathf.Pow((float)r.NextDouble(), 0.85f)) : Range(r, 60f, 230f);
                float x = eye.x + Mathf.Sin(angle) * distance, z = eye.z + Mathf.Cos(angle) * distance;
                if (S.DistanceToFlat(x, z) < 18f) continue;
                if (HillTrailTerrain.CoreRect.Contains(new Vector2(x, z))) continue;
                float baseY = S.GroundHeight(x, z);
                if (baseY < S.PlainY + 0.5f) continue;
                float scale = Mathf.Lerp(1f, front ? 0.7f : 0.45f, Mathf.InverseLerp(30f, front ? 140f : 230f, distance));
                float spread = Range(r, 3.0f, 4.0f) * scale;
                float minGap = spread * 1.35f;
                var at2 = new Vector2(x, z);
                bool crowded = false;
                foreach (Vector2 other in taken)
                    if ((other - at2).sqrMagnitude < minGap * minGap) { crowded = true; break; }
                if (crowded) continue;
                float height;
                if (front)
                {
                    float sightTop = eye.y - distance * slope - 0.8f;
                    height = Mathf.Clamp(sightTop - baseY - spread * 0.35f, 7f, 18f);
                }
                else height = Range(r, 8f, 13f) * scale;
                if (BlocksLookoutView(x, z, baseY + height + spread * 0.35f)) continue;
                var at = new Vector3(x, baseY, z);
                double pick = r.NextDouble();
                Kind look = pick < 0.08 ? Kind.Maple : pick < 0.2 ? Kind.Cherry : pick < 0.42 ? Kind.Evergreen : Kind.Konara;
                Color color = CrownColor(look, r);
                float phase = Range(r, 0f, 6.28f);
                var radii = new Vector3(spread * 1.1f, spread * 0.68f, spread);
                Vector3 crown = at + Vector3.up * (height - radii.y * 0.9f);
                System.Func<Vector3, float> wind = local => 0.2f + 0.4f * Mathf.Clamp01(local.y * 0.5f + 0.5f);
                bool near = distance < 75f;
                // 近的：一大叢葉叢＋裡面暗的小球（從上面看是一片一片的葉子）；遠的：一顆凹凸不平的球
                // 遠的：顏色往灰綠、暗一點（空氣透視；2026-12-10 trees：遠處的樹冠像一顆顆彩色的球），起伏大一點
                Color far = Color.Lerp(color, new Color(0.30f, 0.33f, 0.26f), 0.35f) * 0.82f;
                c.Nature(m.Foliage, at).AddBlob(crown, near ? radii * 0.62f : radii, near ? 0.34f : 0.46f, r.Next(), near ? color * 0.58f : far, phase, 0.4f, wind, 7, 5);
                if (near) c.Nature(m.FoliageCards, at).AddLeafCards(crown, radii, distance < 45f ? 40 : 28, Mathf.Clamp(spread * 0.42f, 1.2f, 1.6f), color, phase, 0.4f, wind, r.Next());
                taken.Add(at2);
                placed++;
            }
        }

        // ---- 灌木、草、芒草 ----

        /// <summary>
        /// 灌木（アオキ之類的常綠低木，0.8–2.2 公尺）：步道兩側（離可走範圍 0.3 公尺以上）、樹下。
        /// 爬步道的活動點右側（太陽那一側）一排比較高、比較密，擋住從樹幹之間斜射進來的低角度陽光（臉在樹蔭裡）。沒有碰撞體。
        /// </summary>
        static void BuildShrubs(HillTrailContext c, System.Random r, IWalkableArea walkable)
        {
            for (float z = 8.6f; z <= 14.6f; z += 0.85f)
            {
                var p = new Vector3(Range(r, 1.75f, 2.05f), 0f, z);
                if (!TooCloseToWalkable(walkable, p, 0.92f)) Shrub(c, r, p, Range(r, 0.55f, 0.66f), Range(r, 1.8f, 2.3f));
            }
            int placed = 0;
            for (int attempt = 0; attempt < 2000 && placed < 50; attempt++)
            {
                float x = Range(r, -12f, 12f), z = Range(r, -6f, 50f);
                float d = S.DistanceToFlat(x, z);
                if (d > 8f) continue;
                var p = new Vector3(x, 0f, z);
                float radius = Range(r, 0.4f, 0.75f);
                if (TooCloseToWalkable(walkable, p, radius * 1.3f + 0.3f)) continue;
                if (InViewGap(p) || NearPavilionView(p)) continue;
                float shrubHeight = Range(r, 0.8f, 1.6f);
                if (InFrontOfDeck(p) && BlocksLookoutView(p.x, p.z, S.GroundHeight(p.x, p.z) + shrubHeight)) continue;
                Shrub(c, r, p, radius, shrubHeight);
                placed++;
            }
        }

        static void Shrub(HillTrailContext c, System.Random r, Vector3 p, float radius, float height)
        {
            float baseY = S.GroundHeight(p.x, p.z);
            HillTrailNatureMesh mesh = c.Nature(c.M.Foliage, p);
            HillTrailNatureMesh cards = c.Nature(c.M.FoliageCards, p);
            int clumps = 3 + r.Next(2);
            float phase = Range(r, 0f, 6.28f);
            for (int i = 0; i < clumps; i++)
            {
                float rr = radius * Range(r, 0.5f, 0.7f);
                float yHalf = Mathf.Min(rr * 1.1f, height / 2f) * Range(r, 0.8f, 1f);
                float angle = (float)i / clumps * Mathf.PI * 2f + Range(r, -0.4f, 0.4f);
                float reach = i == 0 ? 0f : (radius - rr) * Range(r, 0.6f, 1f);
                var center = new Vector3(p.x + Mathf.Cos(angle) * reach, baseY + Mathf.Max(yHalf, height - yHalf - (i == 0 ? 0f : Range(r, 0.1f, 0.5f))), p.z + Mathf.Sin(angle) * reach);
                Color color = r.NextDouble() < 0.75 ? new Color(0.16f, 0.27f, 0.12f) * Range(r, 0.9f, 1.1f) : new Color(0.42f, 0.46f, 0.18f);
                float bottom = baseY;
                float half = yHalf;
                Vector3 clumpCenter = center;
                System.Func<Vector3, float> wind = local => Mathf.Clamp01((clumpCenter.y + local.y * half - bottom) / Mathf.Max(height, 0.5f)) * 0.5f;
                var radii = new Vector3(rr * 1.05f, yHalf, rr);
                // 裡面的球小一點、暗一點，外形交給一片片的葉叢（球太大太亮時，路邊的灌木看起來像修剪過的圓球：2026-12-10 截圖）
                mesh.AddBlob(center, radii * 0.6f, 0.3f, r.Next(), color * 0.7f, phase, 1f, wind, 7, 5);
                cards.AddLeafCards(center, radii, Mathf.Clamp(Mathf.RoundToInt(rr * rr * 80f), 10, 28), Mathf.Clamp(rr * 0.7f, 0.3f, 0.5f), color, phase, 1f, wind, r.Next());
            }
        }

        /// <summary>
        /// 草：可走範圍外是路邊、林床的雜草和笹（一叢 6–7 片細長的葉，高 0.25–0.55 公尺；離可走範圍 0.45 公尺以上）；
        /// 空地的草地上（可走範圍裡）只有很矮的草（0.08–0.16 公尺，不擋腳），步道的中心線旁和涼亭裡沒有。
        /// </summary>
        static void BuildGrass(HillTrailContext c, System.Random r, IWalkableArea walkable)
        {
            int placed = 0;
            for (int attempt = 0; attempt < 7000 && placed < 560; attempt++)
            {
                float x = Range(r, -11f, 11f), z = Range(r, -4f, 50f);
                var p = new Vector3(x, 0f, z);
                float d = S.DistanceToFlat(x, z);
                bool clearing = S.Clearing.Contains(new Vector2(x, z));
                if (d > 6f && !clearing) continue;
                if (InsidePavilion(p)) continue;
                bool lawn = false;
                if (walkable.Contains(p, 0.3f))
                {
                    // 可走範圍裡：只有空地的草地上長矮草
                    if (!clearing || OnTrail(p, 0.35f) || S.Grow(S.DateTable.SetRect, 0.5f).Contains(new Vector2(x, z))) continue;
                    lawn = true;
                }
                else if (TooCloseToWalkable(walkable, p, 0.45f)) continue;
                float baseY = S.GroundHeight(x, z);
                HillTrailNatureMesh mesh = c.Nature(c.M.Grass, p);
                bool sasa = !clearing && !lawn && r.NextDouble() < 0.4;
                int blades = sasa ? 6 : lawn ? 5 : 7;
                float height = lawn ? Range(r, 0.08f, 0.16f) : sasa ? Range(r, 0.3f, 0.55f) : Range(r, 0.25f, 0.5f);
                Color rootColor = sasa ? new Color(0.20f, 0.30f, 0.12f) : new Color(0.36f, 0.38f, 0.18f);
                Color tipColor = sasa ? new Color(0.30f, 0.40f, 0.16f) : clearing ? new Color(0.70f, 0.62f, 0.38f) : new Color(0.56f, 0.52f, 0.28f);
                float phase = Range(r, 0f, 6.28f);
                for (int b = 0; b < blades; b++)
                {
                    float a = Range(r, 0f, Mathf.PI * 2f);
                    var dir = new Vector3(Mathf.Cos(a) * (lawn ? 0.25f : 0.35f), 1f, Mathf.Sin(a) * (lawn ? 0.25f : 0.35f));
                    var root = new Vector3(x + Mathf.Cos(a) * 0.05f, baseY - 0.02f, z + Mathf.Sin(a) * 0.05f);
                    float length = height * Range(r, 0.7f, 1.05f);
                    mesh.AddBlade(root, dir, length, sasa ? 0.045f : 0.018f, lawn ? length * 0.15f : height * 0.3f, rootColor, tipColor, phase, sasa || lawn ? 2 : 3);
                }
                placed++;
            }
        }

        /// <summary>
        /// 芒草（ススキ：一叢 1.0–1.6 公尺，細長的葉從根部散開、幾根莖頂著往一邊垂的銀白色的穗；推估）：
        /// 步道旁有陽光的地方、空地的邊、步道左側的缺口，最多的是觀景台欄杆外的斜坡（風吹過時一起慢慢擺，逆光時穗會發亮）。
        /// 離可走範圍 0.8 公尺以上（葉子往外彎，不伸進走路的地方）。
        /// </summary>
        static void BuildSusuki(HillTrailContext c, System.Random r, IWalkableArea walkable)
        {
            // 一叢一叢的（真的ススキ是一大叢、很多穗；一株一株散開來，從觀景台看像一條一條白色的刮痕：2026-12-10 截圖）
            var spots = new List<Vector3>();
            // 觀景台的欄杆外（前面和兩側的斜坡上）
            for (int i = 0; i < 13; i++)
            {
                float x = Range(r, -7.5f, 7.5f), z = Range(r, S.DeckZMax + 0.8f, S.DeckZMax + 6.0f);
                spots.Add(new Vector3(x, 0f, z));
            }
            for (int i = 0; i < 6; i++)
            {
                float side = r.NextDouble() < 0.5 ? -1f : 1f;
                spots.Add(new Vector3(side * Range(r, S.DeckHalfWidth + 0.8f, S.DeckHalfWidth + 3f), 0f, Range(r, S.DeckZMin + 0.5f, S.DeckZMax + 1f)));
            }
            // 步道左側的缺口、空地的邊、步道旁有陽光的地方
            for (int i = 0; i < 30; i++)
            {
                double pick = r.NextDouble();
                Vector3 p;
                if (pick < 0.3) p = new Vector3(Range(r, -5.5f, -1.4f), 0f, Range(r, 33f, 38.5f));
                else if (pick < 0.45) p = new Vector3(Range(r, -4.5f, -1.4f), 0f, Range(r, 3.6f, 7.4f));
                else if (pick < 0.75) p = new Vector3(Range(r, -7.2f, 3.9f), 0f, Range(r, 20.4f, 31.2f));
                else p = new Vector3(Range(r, -3.5f, 4f), 0f, Range(r, 15f, 43f));
                spots.Add(p);
            }
            foreach (Vector3 p in spots)
            {
                // 一叢的根元散開 0.2、葉和穗再往外伸 0.8 左右：離可走範圍 1.15 公尺以上
                if (TooCloseToWalkable(walkable, p, 1.15f)) continue;
                if (InsidePavilion(p)) continue;
                Susuki(c, r, p);
            }
        }

        static void Susuki(HillTrailContext c, System.Random r, Vector3 p)
        {
            float baseY = S.GroundHeight(p.x, p.z);
            var root = new Vector3(p.x, baseY - 0.03f, p.z);
            HillTrailNatureMesh mesh = c.Nature(c.M.Grass, p);
            float height = Range(r, 1.0f, 1.6f);
            float phase = Range(r, 0f, 6.28f);
            var leafRoot = new Color(0.34f, 0.36f, 0.18f);
            var leafTip = new Color(0.66f, 0.58f, 0.34f);
            // 一叢：根元散在直徑 0.5 公尺左右的範圍，葉子 14–17 片、穗 7–10 支
            int leaves = 14 + r.Next(4);
            for (int i = 0; i < leaves; i++)
            {
                float a = Range(r, 0f, Mathf.PI * 2f);
                var dir = new Vector3(Mathf.Cos(a) * 0.45f, 1f, Mathf.Sin(a) * 0.45f);
                Vector3 at = root + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Range(r, 0f, 0.22f);
                mesh.AddBlade(at, dir, height * Range(r, 0.55f, 0.85f), 0.03f, height * 0.35f, leafRoot, leafTip, phase, 4);
            }
            int stems = 7 + r.Next(4);
            var wind = new Vector3(HillTrailMaterials.WindDirection.x, 0f, HillTrailMaterials.WindDirection.z);
            for (int i = 0; i < stems; i++)
            {
                float a = Range(r, 0f, Mathf.PI * 2f);
                Vector3 at = root + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Range(r, 0f, 0.2f);
                Vector3 lean = new Vector3(Mathf.Cos(a) * 0.16f, 1f, Mathf.Sin(a) * 0.16f) + wind * 0.15f;
                float stemHeight = height * Range(r, 0.9f, 1.15f);
                Vector3 top = at + lean.normalized * stemHeight;
                // 莖（很細，跟著擺；每一支的相位略有不同）
                float stemPhase = phase + Range(r, -0.4f, 0.4f);
                mesh.AddBlade(at, lean, stemHeight, 0.012f, 0.05f, leafRoot, new Color(0.62f, 0.55f, 0.38f), stemPhase, 3);
                // 穗：帶一點暖色的銀褐（下午的陽光；太白會像刮痕）
                mesh.AddPlume(top, wind + Vector3.down * 0.6f + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.3f, Range(r, 0.24f, 0.34f), 0.05f,
                    new Color(0.74f, 0.66f, 0.53f) * Range(r, 0.9f, 1.04f), stemPhase, 6, r.Next());
            }
        }

        // ---- 小工具 ----

        static bool TooCloseToWalkable(IWalkableArea walkable, Vector3 p, float margin)
        {
            if (walkable.Contains(p)) return true;
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f;
                if (walkable.Contains(p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * margin)) return true;
            }
            return false;
        }

        /// <summary>樹冠（半徑的 1.5 倍內）伸到可走範圍的上方嗎。</summary>
        static bool OverhangsWalkable(Tree t, IWalkableArea walkable)
        {
            if (walkable == null) return true;
            for (int ring = 0; ring <= 3; ring++)
                for (int i = 0; i < 16; i++)
                {
                    float a = i * Mathf.PI / 8f, d = t.Spread * 1.5f * ring / 3f;
                    if (walkable.Contains(t.At + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d), 0.3f)) return true;
                }
            return false;
        }

        /// <summary>觀景台的眼睛左右 80 度內、25 公尺內（高的杉會擋住太陽那一側的景）。</summary>
        static bool NearLookoutView(Vector3 at)
        {
            Vector3 eye = S.PanoramaEye;
            var flat = new Vector3(at.x - eye.x, 0f, at.z - eye.z);
            return flat.magnitude < 25f && Vector3.Angle(Vector3.forward, flat) < 80f;
        }

        /// <summary>步道左側的兩個缺口（從樹間看得到山下的城市）：灌木也不放。</summary>
        static bool InViewGap(Vector3 p) => p.x < -1.3f && ((p.z > 3.8f && p.z < 7.2f) || (p.z > 32.8f && p.z < 38.2f));

        static bool NearPavilionView(Vector3 p) => p.x < S.PavilionXMin - 0.3f && p.z > 22.5f && p.z < 28.5f;

        static bool InFrontOfDeck(Vector3 p) => p.z > S.DeckZMax - 1f && Mathf.Abs(p.x) < S.DeckHalfWidth + 3f;

        static bool InsidePavilion(Vector3 p) => p.x > S.PavilionXMin - 0.5f && p.x < S.PavilionXMax + 0.5f && p.z > S.PavilionZMin - 0.5f && p.z < S.PavilionZMax + 0.5f;

        /// <summary>這一點是不是在步道的中心線旁（被踩的路上不長草）。</summary>
        public static bool OnTrail(Vector3 p, float margin)
        {
            var q = new Vector2(p.x, p.z);
            for (int i = 1; i < S.TrailLine.Length; i++)
            {
                var a = new Vector2(S.TrailLine[i - 1].x, S.TrailLine[i - 1].z);
                var b = new Vector2(S.TrailLine[i].x, S.TrailLine[i].z);
                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude);
                if (Vector2.Distance(q, a + ab * t) < S.TrailHalfWidth + margin) return true;
            }
            return false;
        }

        public static float Range(System.Random r, float min, float max) => min + (float)r.NextDouble() * (max - min);

        /// <summary>
        /// 觀景台往前看（正前方左右 62 度內）：樹頂（topY）會不會擋到城市——從眼睛到城市最近的那一邊（240 公尺外、往下約 11 度）的視線下面
        /// 再留 0.5 公尺。平台前面 20 公尺內的斜坡上因此只有芒草和灌木，景是開的。
        /// </summary>
        public static bool BlocksLookoutView(float x, float z, float topY)
        {
            Vector3 eye = S.PanoramaEye;
            var flat = new Vector3(x - eye.x, 0f, z - eye.z);
            float distance = flat.magnitude;
            if (z < S.DeckZMin - 2f || distance < 1f || Vector3.Angle(Vector3.forward, flat) >= 62f) return false;
            float slope = (eye.y - S.PlainY) / S.CityNear;
            return topY > eye.y - distance * slope - 0.5f;
        }
    }
}
