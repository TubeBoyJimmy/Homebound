using UnityEngine;
using S = Homebound.Runtime.Locations.ParkSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 公園的植栽：
    /// <list type="bullet">
    /// <item>生垣：沿著地界繞一圈（入口斷開），高 <see cref="ParkSpec.HedgeHeight"/>，頂上一團一團的起伏；有碰撞體。</item>
    /// <item>樹：草地上的闊葉樹 13 棵（高 6–9 公尺，葉叢下緣 2.8 公尺以上），池的東岸一棵松樹。位置避開園路、
    /// 「從入口看約會的長椅」和「從約會的長椅看入口」的視線（見 <see cref="Trees"/>）。樹幹有碰撞體。</item>
    /// <item>灌木：池邊園路的南緣（長椅之間）、廣場的東西兩側（低矮，不擋視線）。沒有碰撞體。</item>
    /// </list>
    /// 樹的種類、高度、間隔是推估。
    /// </summary>
    public static class ParkPlanting
    {
        public const string HedgeName = "生垣";

        /// <summary>闊葉樹：位置、高、樹冠半徑。</summary>
        public static readonly (Vector3 at, float height, float spread)[] Trees =
        {
            (new Vector3(-9.0f, 0f, 3.6f), 8.0f, 3.0f),
            (new Vector3(-14.8f, 0f, 9.0f), 8.5f, 3.2f),
            (new Vector3(-8.2f, 0f, 12.4f), 7.0f, 2.6f),
            (new Vector3(8.8f, 0f, 3.4f), 7.5f, 2.8f),
            (new Vector3(14.6f, 0f, 9.5f), 8.8f, 3.2f),
            (new Vector3(6.6f, 0f, 12.2f), 6.5f, 2.4f),
            (new Vector3(-15.8f, 0f, 21.0f), 8.0f, 3.0f),
            (new Vector3(-15.6f, 0f, 30.0f), 9.0f, 3.2f),
            (new Vector3(15.6f, 0f, 22.5f), 8.2f, 3.0f),
            (new Vector3(15.8f, 0f, 31.0f), 8.5f, 3.0f),
            (new Vector3(-9.5f, 0f, 35.2f), 8.0f, 2.8f),
            (new Vector3(-1.2f, 0f, 35.4f), 7.0f, 2.6f),
            (new Vector3(9.0f, 0f, 35.2f), 8.5f, 3.0f),
        };

        /// <summary>池的東岸的松樹（日本公園的水邊常見，樹幹往水面斜）。</summary>
        public static readonly Vector3 Pine = new Vector3(8.9f, 0f, 26.4f);

        /// <summary>樹冠下緣的最低高度（園路的上方至少留 2.2 公尺；推估）。</summary>
        public const float CrownBottom = 2.8f;

        public static void Build(ParkContext c)
        {
            var random = new System.Random(c.Seed + 7);
            BuildHedges(c, random);
            foreach ((Vector3 at, float height, float spread) in Trees)
                ParkParts.Tree(c, at, height, spread, CrownBottom, random);
            BuildPine(c, random);
            BuildShrubs(c, random);
        }

        // ---- 生垣 ----

        static void BuildHedges(ParkContext c, System.Random r)
        {
            float inset = 0.15f, depth = S.HedgeDepth;
            float pillarOuter = S.EntranceHalfWidth + S.PillarSize;
            Hedge(c, r, S.ParkXMin, -pillarOuter, inset, inset + depth);
            Hedge(c, r, pillarOuter, S.ParkXMax, inset, inset + depth);
            Hedge(c, r, S.ParkXMin + inset, S.ParkXMin + inset + depth, inset + depth, S.ParkZMax - inset - depth);
            Hedge(c, r, S.ParkXMax - inset - depth, S.ParkXMax - inset, inset + depth, S.ParkZMax - inset - depth);
            Hedge(c, r, S.ParkXMin, S.ParkXMax, S.ParkZMax - inset - depth, S.ParkZMax - inset);
        }

        /// <summary>一段生垣：葉子的方塊，頂上每隔 1.3 公尺左右一團起伏（讓輪廓不是一條直線）。有碰撞體。</summary>
        static void Hedge(ParkContext c, System.Random r, float x0, float x1, float z0, float z1)
        {
            ParkMaterials m = c.M;
            var center = new Vector3((x0 + x1) / 2f, 0f, (z0 + z1) / 2f);
            float top = S.HedgeHeight - 0.12f;
            c.Mesh(m.Hedge, center).AddBoxMinMax(x0, x1, 0f, top, z0, z1, bottom: false);
            bool alongX = x1 - x0 > z1 - z0;
            float length = alongX ? x1 - x0 : z1 - z0;
            int bumps = Mathf.Max(1, Mathf.RoundToInt(length / 1.3f));
            for (int i = 0; i < bumps; i++)
            {
                float t = (i + 0.5f) / bumps;
                var p = alongX ? new Vector3(Mathf.Lerp(x0, x1, t), top, center.z) : new Vector3(center.x, top, Mathf.Lerp(z0, z1, t));
                float along = length / bumps * 0.62f, across = (alongX ? z1 - z0 : x1 - x0) * 0.55f;
                var radii = alongX ? new Vector3(along, 0.16f, across) : new Vector3(across, 0.16f, along);
                c.Mesh(m.Hedge, p).AddBlob(p, radii, 0.25f, r.Next(), 8, 5);
            }
            c.Solid(HedgeName, new Vector3(center.x, S.HedgeHeight / 2f, center.z), new Vector3(x1 - x0, S.HedgeHeight, z1 - z0));
        }

        // ---- 松樹 ----

        /// <summary>松樹：往水面（西）斜的樹幹、三四層扁平的葉團（深綠）。樹幹有碰撞體。</summary>
        static void BuildPine(ParkContext c, System.Random r)
        {
            ParkMaterials m = c.M;
            Vector3 b = Pine;
            Vector3 mid = b + new Vector3(-0.5f, 2.2f, 0.15f);
            Vector3 top = b + new Vector3(-1.1f, 4.4f, 0.3f);
            HomeStreetMeshBuilder bark = c.Mesh(m.Trunk, b);
            bark.AddCylinder(b + Vector3.down * 0.05f, mid, 0.17f, 0.13f, 8, false, false);
            bark.AddCylinder(mid, top, 0.13f, 0.07f, 7, false, true);
            (Vector3 offset, float radius)[] pads =
            {
                (new Vector3(-0.2f, 2.6f, 0.6f), 1.0f), (new Vector3(-1.4f, 3.2f, -0.3f), 1.2f), (new Vector3(-0.6f, 3.9f, 0.5f), 0.9f),
                (new Vector3(-1.2f, 4.6f, 0.2f), 0.8f),
            };
            foreach ((Vector3 offset, float radius) in pads)
            {
                Vector3 p = b + offset;
                bark.AddCylinder(Vector3.Lerp(mid, top, 0.5f), p, 0.05f, 0.025f, 5, false, false);
                c.Mesh(m.FoliageDark, p).AddBlob(p, new Vector3(radius * 1.15f, radius * 0.38f, radius), 0.3f, r.Next(), 12, 6);
            }
            c.PoleSolid("樹幹", b, 2.2f, 0.17f);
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
    }
}
