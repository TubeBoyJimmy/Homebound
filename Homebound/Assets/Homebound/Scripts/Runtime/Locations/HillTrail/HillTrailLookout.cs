using UnityEngine;
using S = Homebound.Runtime.Locations.HillTrailSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 盡頭的觀景台：從稜線的盡頭往斜坡外伸出去的木造平台（[E2] 的「水平構造型」）。
    /// <list type="bullet">
    /// <item>地板：風化的杉木板（一片 12 公分，沿 X 鋪），頂面高 2 公分；下面是龍骨（沿 Z，每 0.6 公尺一支）、三根橫樑，
    /// 前面伸出斜坡的那一段由柱子撐到地面（從旁邊看得到）。</item>
    /// <item>欄杆（前面和兩側）：高 1.1 公尺（轉落防止柵的標準 [E3]），12 公分見方的柱子、寬一點的笠木、中間和下面的橫桿、
    /// 直的格柵（4 公分、縫 8 公分）。站著的眼睛越過欄杆看山下；欄杆一側一個碰撞體。</item>
    /// <item>方位盤：花崗岩的八角柱台座、青銅的圓盤（只有刻線、星形、山和電車線的記號，沒有任何字）。有碰撞體。</item>
    /// </list>
    /// </summary>
    public static class HillTrailLookout
    {
        public const string RailingName = "欄杆";
        public const string DiscName = "方位盤";
        /// <summary>地板的頂面（比步道高 2 公分）。</summary>
        public const float DeckTop = 0.02f;

        public static void Build(HillTrailContext c)
        {
            BuildDeck(c);
            BuildRailing(c);
            BuildDisc(c);
        }

        static void BuildDeck(HillTrailContext c)
        {
            HillTrailMaterials m = c.M;
            float x0 = -S.DeckHalfWidth, x1 = S.DeckHalfWidth, z0 = S.DeckZMin, z1 = S.DeckZMax + 0.08f;
            Vector3 at = new Vector3(0f, 0f, (z0 + z1) / 2f);
            c.Mesh(m.DeckBoards, at).AddBoxMinMax(x0, x1, DeckTop - 0.04f, DeckTop, z0, z1);
            HomeStreetMeshBuilder frame = c.Mesh(m.Timber, at);
            // 龍骨（沿 Z）、橫樑（沿 X）、前面的柱子
            for (float x = x0 + 0.05f; x <= x1 - 0.04f; x += 0.6f)
                frame.AddBoxMinMax(x - 0.04f, x + 0.04f, DeckTop - 0.2f, DeckTop - 0.04f, z0 + 0.05f, z1 - 0.02f);
            foreach (float z in new[] { z0 + 0.3f, (z0 + z1) / 2f, z1 - 0.12f })
                frame.AddBoxMinMax(x0, x1, DeckTop - 0.38f, DeckTop - 0.2f, z - 0.06f, z + 0.06f);
            // 地板的邊（鼻隱し）
            frame.AddBoxMinMax(x0 - 0.03f, x1 + 0.03f, DeckTop - 0.22f, DeckTop + 0.005f, z1 - 0.03f, z1 + 0.02f);
            frame.AddBoxMinMax(x0 - 0.03f, x0, DeckTop - 0.22f, DeckTop + 0.005f, z0, z1);
            frame.AddBoxMinMax(x1, x1 + 0.03f, DeckTop - 0.22f, DeckTop + 0.005f, z0, z1);
            foreach (float x in new[] { x0 + 0.2f, -1.3f, 1.3f, x1 - 0.2f })
            {
                foreach (float z in new[] { (z0 + z1) / 2f, z1 - 0.12f })
                {
                    float ground = HillTrailTerrain.Height(x, z);
                    if (ground > DeckTop - 0.45f) continue;
                    frame.AddBoxMinMax(x - 0.06f, x + 0.06f, ground - 0.3f, DeckTop - 0.38f, z - 0.06f, z + 0.06f, bottom: false);
                }
            }
        }

        /// <summary>前面（z = DeckZMax）和兩側（x = ±DeckHalfWidth）的欄杆；後面接步道，沒有欄杆。</summary>
        static void BuildRailing(HillTrailContext c)
        {
            float z1 = S.DeckZMax, x0 = -S.DeckHalfWidth, x1 = S.DeckHalfWidth;
            Rail(c, new Vector3(x0, 0f, z1), new Vector3(x1, 0f, z1));
            Rail(c, new Vector3(x0, 0f, S.DeckZMin + 0.35f), new Vector3(x0, 0f, z1));
            Rail(c, new Vector3(x1, 0f, S.DeckZMin + 0.35f), new Vector3(x1, 0f, z1));
        }

        /// <summary>一段欄杆：從 a 到 b（地面），柱子等間隔、間隔不超過 <see cref="HillTrailSpec.RailingMaxSpan"/>。</summary>
        static void Rail(HillTrailContext c, Vector3 a, Vector3 b)
        {
            HillTrailMaterials m = c.M;
            Vector3 dir = (b - a).normalized;
            float length = Vector3.Distance(a, b);
            var side = new Vector3(dir.z, 0f, -dir.x);
            Quaternion rotation = Quaternion.LookRotation(dir, Vector3.up);
            Vector3 mid = (a + b) / 2f;
            HomeStreetMeshBuilder wood = c.Mesh(m.Timber, mid);
            HomeStreetMeshBuilder cap = c.Mesh(m.TableWood, mid);
            float bottom = DeckTop;
            float h = S.RailingHeight;
            int spans = Mathf.CeilToInt(length / S.RailingMaxSpan);
            for (int i = 0; i <= spans; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, (float)i / spans);
                wood.AddBox(Matrix4x4.TRS(p, rotation, Vector3.one), new Vector3(0f, (bottom - 0.2f + h - 0.045f) / 2f, 0f),
                    new Vector3(S.RailingPostSize, h - 0.045f - bottom + 0.2f, S.RailingPostSize));
            }
            Matrix4x4 f = Matrix4x4.TRS(mid, rotation, Vector3.one);
            // 笠木（寬 14 公分）、中間和下面的橫桿
            cap.AddBox(f, new Vector3(0f, h - 0.0225f, 0f), new Vector3(0.14f, 0.045f, length + 0.14f));
            wood.AddBox(f, new Vector3(0f, 0.56f, 0f), new Vector3(0.06f, 0.08f, length));
            wood.AddBox(f, new Vector3(0f, bottom + 0.1f, 0f), new Vector3(0.06f, 0.08f, length));
            // 直的格柵
            int count = Mathf.FloorToInt(length / S.BalusterSpacing);
            for (int i = 1; i < count; i++)
            {
                float t = (float)i / count;
                Vector3 p = Vector3.Lerp(a, b, t);
                if (i % Mathf.Max(1, Mathf.RoundToInt(S.RailingMaxSpan / S.BalusterSpacing)) == 0) continue;
                wood.AddBox(Matrix4x4.TRS(p, rotation, Vector3.one), new Vector3(0f, (bottom + 0.14f + h - 0.045f) / 2f, 0f),
                    new Vector3(S.BalusterSize, h - 0.045f - bottom - 0.14f, S.BalusterSize));
            }
            c.Solid(RailingName, f, new Vector3(0f, h / 2f, 0f), new Vector3(0.14f, h, length + 0.12f));
        }

        /// <summary>方位盤：花崗岩的八角柱（半徑 0.22、高 0.88）、青銅的圓盤（半徑 0.3、厚 5 公分，盤面朝上微微往後傾 8 度）。</summary>
        static void BuildDisc(HillTrailContext c)
        {
            HillTrailMaterials m = c.M;
            Vector3 at = S.DirectionDiscCenter;
            c.Mesh(m.Granite, at).AddCylinder(at + Vector3.down * 0.1f, at + Vector3.up * 0.88f, 0.24f, 0.2f, 8, false, true);
            c.Mesh(m.Granite, at).AddCylinder(at, at + Vector3.up * 0.12f, 0.32f, 0.3f, 8, false, true);
            Quaternion tilt = Quaternion.Euler(-8f, 0f, 0f);
            Vector3 normal = tilt * Vector3.up;
            Vector3 center = at + Vector3.up * S.DirectionDiscHeight;
            HomeStreetMeshBuilder rim = c.Mesh(m.Timber, at);
            rim.AddCylinder(center - normal * 0.05f, center - normal * 0.003f, S.DirectionDiscRadius + 0.012f, S.DirectionDiscRadius + 0.012f, 24, true, false);
            HomeStreetMeshBuilder face = c.Mesh(m.DiscFace, at);
            face.AddDisc(center, normal, S.DirectionDiscRadius, 32);
            c.PoleSolid(DiscName, at, S.DirectionDiscHeight + 0.02f, S.DirectionDiscRadius);
        }
    }
}
