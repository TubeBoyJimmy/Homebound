using System.Runtime.CompilerServices;
using UnityEngine;
using S = Homebound.Runtime.Locations.ParkSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 公園的植栽（2026-12-10 第八批 W5-B：換成共用的樹，<see cref="TreePlanting"/>、<see cref="TreeBuilder"/>；使用者看了白天的圖說「有點假」「不要蘑菇頭」）：
    /// <list type="bullet">
    /// <item>生垣：沿著地界繞一圈（入口斷開），高 <see cref="ParkSpec.HedgeHeight"/>；暗綠的芯外面蓋一片一片的葉叢，頂上的輪廓不是一條直線。有碰撞體（和以前一樣）。</item>
    /// <item>樹（位置和以前一樣，見 <see cref="Trees"/>）：日本的街區公園常見的組合——入口的櫸和樟、兩側的園路一排櫻、池邊和長椅附近的楓、
    /// 對岸三棵（楓、最高的櫸、銀杏），池的東岸一棵往水面斜的黑松。十一月中的樣子（<see cref="TreeSpec.AutumnProgress"/>）：櫻已經轉紅、變稀，
    /// 櫸一半轉黃轉褐，銀杏黃綠到黃，楓的外側開始紅，樟和松是綠的。樹幹有碰撞體，樹冠沒有。</item>
    /// <item>灌木（杜鵑）：池邊園路的南緣、廣場的東西兩側、池的四周（<see cref="ParkParts.Shrub"/>）。沒有碰撞體。</item>
    /// <item>落葉：落葉樹下的草地上（不在園路、水面上）。</item>
    /// </list>
    /// 枝葉的高度限制（<see cref="Floor"/>）：園路的上方 2.5 公尺以上（人行道的建築限界）、水面上方 1.9 公尺以上（從池邊看得到水面）、
    /// 公園燈的燈具旁邊不長（燈不會埋在葉子裡）。全部合併成「樹皮」「葉叢」兩種材質的幾個網格，放在 Park/Static 底下。
    /// 樹種、尺寸的來源見 <see cref="TreeSpecies"/> 和 reference.md；配置、哪裡種哪一種是推估。
    /// </summary>
    public static class ParkPlanting
    {
        public const string HedgeName = "生垣";
        public const string TrunkName = "樹幹";

        /// <summary>
        /// 樹：位置（和以前一樣）、高、樹冠半徑、樹種。
        /// 入口兩側：櫸（西）、樟（東，自動販賣機旁，冬天也綠）；兩側的園路：櫻一排（日本公園最常見的配置）、西北角一棵樟；
        /// 約會的長椅的西南（下午的樹蔭）和池邊長椅的東南：楓；對岸（坐在約會的長椅上正前方）：楓、櫸（公園最高的樹）、銀杏。
        /// </summary>
        public static readonly (Vector3 at, float height, float spread, TreeKind kind)[] Trees =
        {
            (new Vector3(-9.0f, 0f, 3.6f), 10.0f, 4.4f, TreeKind.Keyaki),
            (new Vector3(-14.8f, 0f, 9.0f), 7.6f, 4.5f, TreeKind.Sakura),
            (new Vector3(-8.2f, 0f, 12.4f), 6.2f, 3.4f, TreeKind.Momiji),
            (new Vector3(8.8f, 0f, 3.4f), 9.0f, 4.1f, TreeKind.Kusunoki),
            (new Vector3(14.6f, 0f, 9.5f), 8.0f, 4.7f, TreeKind.Sakura),
            (new Vector3(6.6f, 0f, 12.2f), 5.8f, 3.2f, TreeKind.Momiji),
            (new Vector3(-15.8f, 0f, 21.0f), 7.8f, 4.5f, TreeKind.Sakura),
            (new Vector3(-15.6f, 0f, 30.0f), 9.5f, 4.4f, TreeKind.Kusunoki),
            (new Vector3(15.6f, 0f, 22.5f), 7.8f, 4.5f, TreeKind.Sakura),
            (new Vector3(15.8f, 0f, 31.0f), 8.2f, 4.6f, TreeKind.Sakura),
            (new Vector3(-9.5f, 0f, 35.2f), 6.6f, 3.6f, TreeKind.Momiji),
            (new Vector3(-1.2f, 0f, 35.4f), 12.0f, 5.3f, TreeKind.Keyaki),
            (new Vector3(9.0f, 0f, 35.2f), 12.5f, 3.3f, TreeKind.Ichou),
        };

        /// <summary>池的東岸的黑松（日本公園的水邊常見）：樹幹往水面（西）斜。</summary>
        public static readonly Vector3 Pine = new Vector3(8.9f, 0f, 26.4f);
        public const float PineHeight = 5.6f;
        public const float PineSpread = 2.7f;
        public static readonly Vector3 PineLean = new Vector3(-1f, 0f, 0.15f);

        /// <summary>公園燈的燈具旁邊（水平這麼近）不長枝葉，除非在燈具的頂上這麼高以上。</summary>
        public const float LampClearance = 0.85f;
        public const float LampHeadTop = S.LampHeight + 0.7f;
        /// <summary>水面上方枝葉的最低高度（PlayTests：從 1.5 公尺往下看得到水面）。</summary>
        public const float AboveWater = 1.9f;

        /// <summary>這一次建公園用的種樹工具（池子的灌木比植栽先建：誰先要就先建，<see cref="Build"/> 最後一次變成網格）。</summary>
        static readonly ConditionalWeakTable<ParkContext, TreePlanting> s_nature = new ConditionalWeakTable<ParkContext, TreePlanting>();

        public static TreePlanting Nature(ParkContext c)
        {
            if (!s_nature.TryGetValue(c, out TreePlanting nature))
            {
                // 區塊和公園其他的合併網格一樣（64 公尺、往西南錯開）：整個公園的植物是「葉叢」「樹皮」各一個網格
                nature = new TreePlanting(TreeMaterials.Create(c.Generated), Floor, 64f, new Vector3(32f, 0f, 22f))
                {
                    // 生垣、灌木：葉子不伸進園路就好（園路旁的生垣、灌木本來就在可走範圍旁邊，不用抬到 2.5 公尺）
                    LowFloor = TreePlanting.WalkableIntrusion(S.CreateWalkable()),
                };
                s_nature.Add(c, nature);
            }
            return nature;
        }

        static WalkableLookup s_walkable;
        static Rect s_pondBox;

        /// <summary>水平位置 p 上方枝葉最低的高度（見類別的說明）。一個公園問幾萬次：可走範圍用快速版，水池先看外框。</summary>
        public static float Floor(Vector3 p)
        {
            if (s_walkable == null)
            {
                s_walkable = new WalkableLookup(S.CreateWalkable(), TreeSpec.WalkableMargin);
                float x0 = float.PositiveInfinity, x1 = float.NegativeInfinity, z0 = float.PositiveInfinity, z1 = float.NegativeInfinity;
                foreach (Vector3 v in S.PondOutline)
                {
                    x0 = Mathf.Min(x0, v.x);
                    x1 = Mathf.Max(x1, v.x);
                    z0 = Mathf.Min(z0, v.z);
                    z1 = Mathf.Max(z1, v.z);
                }
                s_pondBox = Rect.MinMaxRect(x0 - 0.35f, z0 - 0.35f, x1 + 0.35f, z1 + 0.35f);
            }
            if (s_walkable.Contains(p.x, p.z)) return TreeSpec.HeadroomOverWalkable;
            foreach (S.Lamp lamp in S.Lamps)
            {
                float dx = p.x - lamp.Position.x, dz = p.z - lamp.Position.z;
                if (dx * dx + dz * dz < LampClearance * LampClearance) return LampHeadTop;
            }
            if (s_pondBox.Contains(new Vector2(p.x, p.z)) && S.InPond(new Vector3(p.x, 0f, p.z), 0.3f)) return AboveWater;
            return float.NegativeInfinity;
        }

        public static void Build(ParkContext c)
        {
            var random = new System.Random(c.Seed + 7);
            TreePlanting nature = Nature(c);
            BuildHedges(c, nature, random);
            for (int i = 0; i < Trees.Length; i++)
            {
                (Vector3 at, float height, float spread, TreeKind kind) = Trees[i];
                TreeResult tree = nature.Tree(new TreeRequest(kind, at, c.Seed * 7 + 101 * (i + 1), height, spread));
                c.PoleSolid(TrunkName, at, tree.ColliderHeight, tree.TrunkRadius);
                SkipOldTree(random);
            }
            BuildPine(c, nature);
            for (int i = 0; i < 4; i++) random.Next(); // 以前的松的四團葉
            BuildShrubs(c, random);
            BuildLitter(nature, random);
            Transform statics = c.Root.Find(ParkContext.StaticGroupName);
            nature.Flush(statics != null ? statics : c.Root, c.Generated);
            s_nature.Remove(c);
        }

        /// <summary>
        /// 以前的闊葉樹（六到八團球）消耗的亂數：照樣消耗，後面的灌木的位置和大小和以前一樣（樹自己的種子另外給）。
        /// </summary>
        static void SkipOldTree(System.Random r)
        {
            int clumps = 6 + r.Next(3);
            for (int i = 0; i < clumps; i++)
            {
                r.NextDouble();
                if (i > 0)
                {
                    r.NextDouble();
                    r.NextDouble();
                    r.NextDouble();
                }
                r.Next();
            }
        }

        // ---- 生垣 ----

        static void BuildHedges(ParkContext c, TreePlanting nature, System.Random r)
        {
            float inset = 0.15f, depth = S.HedgeDepth;
            float pillarOuter = S.EntranceHalfWidth + S.PillarSize;
            // 葉叢只蓋看得到的面：入口兩側的兩段（園內、道路那一側、入口那一端），其他三邊只蓋園內那一面（外面是鄰居的地）
            Hedge(c, nature, r, S.ParkXMin, -pillarOuter, inset, inset + depth, 4 | 8 | 1);
            Hedge(c, nature, r, pillarOuter, S.ParkXMax, inset, inset + depth, 4 | 8 | 2);
            Hedge(c, nature, r, S.ParkXMin + inset, S.ParkXMin + inset + depth, inset + depth, S.ParkZMax - inset - depth, 1);
            Hedge(c, nature, r, S.ParkXMax - inset - depth, S.ParkXMax - inset, inset + depth, S.ParkZMax - inset - depth, 2);
            Hedge(c, nature, r, S.ParkXMin, S.ParkXMax, S.ParkZMax - inset - depth, S.ParkZMax - inset, 8);
        }

        /// <summary>一段生垣：暗綠的芯＋看得到的面上的葉叢（faces：+X、-X、+Z、-Z 四個位元）。碰撞體和以前一樣是整個方塊。</summary>
        static void Hedge(ParkContext c, TreePlanting nature, System.Random r, float x0, float x1, float z0, float z1, int faces)
        {
            var center = new Vector3((x0 + x1) / 2f, 0f, (z0 + z1) / 2f);
            // 以前頂上每 1.3 公尺一團起伏，每團消耗一個亂數：照樣消耗（後面的配置和以前一樣），樹籬自己的種子由位置決定
            bool alongX = x1 - x0 > z1 - z0;
            int bumps = Mathf.Max(1, Mathf.RoundToInt((alongX ? x1 - x0 : z1 - z0) / 1.3f));
            for (int i = 0; i < bumps; i++) r.Next();
            int seed = Mathf.RoundToInt(center.x * 100f) * 73856093 ^ Mathf.RoundToInt(center.z * 100f) * 19349663;
            nature.Hedge(x0, x1, S.LawnTop, S.HedgeHeight, z0, z1, seed, faces);
            c.Solid(HedgeName, new Vector3(center.x, S.HedgeHeight / 2f, center.z), new Vector3(x1 - x0, S.HedgeHeight, z1 - z0));
        }

        // ---- 松樹 ----

        /// <summary>黑松：往水面（西）斜的樹幹、橫著長的枝、一團一團的針葉。樹幹有碰撞體。</summary>
        static void BuildPine(ParkContext c, TreePlanting nature)
        {
            var request = new TreeRequest(TreeKind.Kuromatsu, Pine, c.Seed * 7 + 9001, PineHeight, PineSpread) { LeanToward = PineLean };
            TreeResult pine = nature.Tree(request);
            c.PoleSolid(TrunkName, Pine, 2.2f, pine.TrunkRadius);
        }

        // ---- 灌木 ----

        /// <summary>
        /// 灌木（0.5–0.75 公尺高）：池邊園路南緣的草地（長椅和主園路之外）、廣場東西兩側的草地。
        /// 都在園路外面 0.45 公尺以上，不伸進可走範圍；也不在「離開」和約會長椅之間的視線上（都很低）。
        /// </summary>
        static void BuildShrubs(ParkContext c, System.Random r)
        {
            float row = S.PromenadeSouthZ - S.CurbWidth - 0.7f;
            foreach ((float from, float to) in new[] { (-11.4f, -6.2f), (-2.15f, -2.15f), (2.0f, 3.8f), (8.0f, 11.4f) })
                for (float x = from; x <= to + 1e-3f; x += 1.1f)
                    ParkParts.Shrub(c, new Vector3(x, 0f, row + ParkParts.Range(r, -0.1f, 0.1f)), ParkParts.Range(r, 0.35f, 0.5f), 0.75f, r);
            float west = S.Plaza.xMin - S.CurbWidth - 0.7f, east = S.Plaza.xMax + S.CurbWidth + 0.7f;
            for (float z = 1.7f; z <= 6.0f; z += 1.1f)
            {
                ParkParts.Shrub(c, new Vector3(west, 0f, z), ParkParts.Range(r, 0.35f, 0.45f), 0.7f, r);
                ParkParts.Shrub(c, new Vector3(east, 0f, z), ParkParts.Range(r, 0.35f, 0.45f), 0.7f, r);
            }
        }

        // ---- 落葉 ----

        /// <summary>落葉樹（櫻、櫸、銀杏、楓）下的草地上：樹冠的範圍裡，離園路、緣石 0.25 公尺以上，不在水池、生垣裡。</summary>
        static void BuildLitter(TreePlanting nature, System.Random r)
        {
            for (int i = 0; i < Trees.Length; i++)
            {
                (Vector3 at, float _, float spread, TreeKind kind) = Trees[i];
                if (kind == TreeKind.Kusunoki) continue;
                int count = kind == TreeKind.Sakura ? 46 : 30;
                nature.Litter(at, spread * 1.05f, count, r.Next(), p => S.LawnTop, OnLawn);
            }
        }

        /// <summary>這一點在草地上（園路、廣場往外 0.25 公尺以外，水池往外 0.7 公尺以外，生垣以內）。</summary>
        static bool OnLawn(Vector3 p)
        {
            var q = new Vector2(p.x, p.z);
            foreach (Rect path in S.Paths)
                if (S.Grow(path, 0.25f).Contains(q)) return false;
            if (S.InPond(p, 0.7f)) return false;
            float hedge = 0.15f + S.HedgeDepth + 0.1f;
            return p.x > S.ParkXMin + hedge && p.x < S.ParkXMax - hedge && p.z > hedge && p.z < S.ParkZMax - hedge;
        }
    }
}
