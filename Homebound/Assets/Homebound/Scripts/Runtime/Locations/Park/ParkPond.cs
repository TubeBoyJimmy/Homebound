using System.Collections.Generic;
using UnityEngine;
using S = Homebound.Runtime.Locations.ParkSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 水池（<see cref="ParkSpec.PondOutline"/>）：
    /// <list type="bullet">
    /// <item>水面：比園路低 25 公分，很暗、很光滑，有漣漪的法線（倒影是反射探針拍的夜景和燈的高光，沒有即時反射）。</item>
    /// <item>池緣石：花崗岩，沿著輪廓繞一圈（寬 0.4、頂端高 8 公分），內側一路到水面下就是池壁。</item>
    /// <item>池的四周：一圈草地（到兩側、對岸的園路和池邊園路的北緣），幾塊景石、低矮的灌木。</item>
    /// <item>護欄：池邊園路靠水池那一側，擬木柵（柱子和兩根橫木），高 <see cref="ParkSpec.RailingHeight"/>，有碰撞體。</item>
    /// </list>
    /// 水面沒有碰撞體；可走範圍本來就走不到池子（見 <see cref="ParkSpec.InPond"/> 的測試）。
    /// </summary>
    public static class ParkPond
    {
        public const string RailingName = "護欄";

        public static void Build(ParkContext c)
        {
            ParkMaterials m = c.M;
            Vector3[] outline = S.PondOutline;
            Vector3 center = S.PondCenter;
            Vector3 at = center;

            // 水面：從中心往輪廓的每一段拉一個三角形
            HomeStreetMeshBuilder water = c.Mesh(m.Water, at);
            var middle = new Vector3(center.x, S.WaterLevel, center.z);
            for (int i = 0; i < outline.Length; i++)
            {
                Vector3 a = outline[i], b = outline[(i + 1) % outline.Length];
                ParkParts.Triangle(water, middle, new Vector3(a.x, S.WaterLevel, a.z), new Vector3(b.x, S.WaterLevel, b.z), Vector3.up);
            }

            // 池緣石：頂面、內側（一路到池壁的底）、外側
            Vector3[] offsets = ParkParts.OutwardOffsets(outline, S.CopingWidth);
            var outer = new Vector3[outline.Length];
            for (int i = 0; i < outline.Length; i++) outer[i] = outline[i] + offsets[i];
            HomeStreetMeshBuilder stone = c.Mesh(m.Coping, at);
            for (int i = 0; i < outline.Length; i++)
            {
                int j = (i + 1) % outline.Length;
                Vector3 i0 = outline[i], i1 = outline[j], o0 = outer[i], o1 = outer[j];
                Vector3 inward = -(offsets[i] + offsets[j]).normalized;
                ParkParts.Quad(stone, Up(i0, S.CopingTop), Up(i1, S.CopingTop), Up(o1, S.CopingTop), Up(o0, S.CopingTop), Vector3.up);
                ParkParts.Quad(stone, Up(i0, S.CopingTop), Up(i1, S.CopingTop), Up(i1, S.PondWallBottom), Up(i0, S.PondWallBottom), inward);
                ParkParts.Quad(stone, Up(o0, S.CopingTop), Up(o1, S.CopingTop), Up(o1, -0.03f), Up(o0, -0.03f), -inward);
            }
            // 每隔幾段一條石塊的接縫（深色的細線，貼在頂面上）
            HomeStreetMeshBuilder joints = c.Mesh(m.Dark, at);
            for (int i = 0; i < outline.Length; i += 2)
            {
                Vector3 a = Up(outline[i], S.CopingTop + 0.002f), b = Up(outer[i], S.CopingTop + 0.002f);
                Vector3 along = (outline[(i + 1) % outline.Length] - outline[i]).normalized * 0.006f;
                ParkParts.Quad(joints, a - along, a + along, b + along, b - along, Vector3.up);
            }

            // 池的四周那一圈草地（池緣石的外緣到兩側、對岸的園路和池邊園路的北緣）
            ParkParts.RingToRect(c.Mesh(m.Lawn, at), outer, center, S.PondZone, S.LawnTop);

            var random = new System.Random(c.Seed + 41);
            BuildRocksAndShrubs(c, outline, offsets, random);
            BuildRailing(c);
        }

        static Vector3 Up(Vector3 p, float y) => new Vector3(p.x, y, p.z);

        /// <summary>
        /// 景石和灌木：東、西、北三面的池緣石外側（南邊是護欄和園路，不放東西擋住長椅看水池的視線）。
        /// 景石半埋在草地裡；灌木不高過 0.7 公尺，坐在長椅上看得到對岸的燈和長椅。
        /// </summary>
        static void BuildRocksAndShrubs(ParkContext c, Vector3[] outline, Vector3[] offsets, System.Random r)
        {
            ParkMaterials m = c.M;
            Vector3 center = S.PondCenter;
            for (int i = 0; i < outline.Length; i++)
            {
                Vector3 p = outline[i];
                if (p.z < center.z - S.PondHalfDepth + 1.2f) continue; // 南緣（護欄那一側）不放
                Vector3 outward = offsets[i].normalized;
                if (i % 3 == 0)
                {
                    // 景石：池緣石外側半埋著
                    float size = ParkParts.Range(r, 0.28f, 0.5f);
                    Vector3 rock = p + outward * (S.CopingWidth + size * 0.7f);
                    if (!InsidePondZone(rock, 0.75f)) continue;
                    c.Mesh(m.Rock, rock).AddBlob(new Vector3(rock.x, S.LawnTop + size * 0.15f, rock.z), new Vector3(size * 1.2f, size * 0.55f, size), 0.3f, r.Next(), 10, 6);
                }
                else if (i % 3 == 1)
                {
                    // 灌木：再往外一點
                    Vector3 shrub = p + outward * (S.CopingWidth + 0.9f + ParkParts.Range(r, 0f, 0.5f));
                    if (!InsidePondZone(shrub, 0.8f)) continue;
                    ParkParts.Shrub(c, shrub, ParkParts.Range(r, 0.35f, 0.5f), 0.7f, r);
                }
            }
        }

        /// <summary>點在池的那一圈草地裡（離外框至少 margin 公尺）。</summary>
        static bool InsidePondZone(Vector3 p, float margin)
        {
            Rect zone = S.PondZone;
            return p.x > zone.xMin + margin && p.x < zone.xMax - margin && p.z > zone.yMin + margin && p.z < zone.yMax - margin;
        }

        /// <summary>
        /// 擬木柵：每 1.5 公尺左右一支柱子（頂端是圓的切面），兩根橫木（上緣 <see cref="ParkSpec.RailingHeight"/>、中間 0.45 公尺）。
        /// 碰撞體是一整條（從地面到上緣）。
        /// </summary>
        static void BuildRailing(ParkContext c)
        {
            ParkMaterials m = c.M;
            float x0 = S.RailingFromX, x1 = S.RailingToX, z = S.RailingZ;
            var at = new Vector3(0f, 0f, z);
            HomeStreetMeshBuilder wood = c.Mesh(m.Railing, at);
            int spans = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / S.RailingSpacing));
            float postTop = S.RailingHeight;
            for (int i = 0; i <= spans; i++)
            {
                float x = Mathf.Lerp(x0, x1, (float)i / spans);
                wood.AddCylinder(new Vector3(x, -0.05f, z), new Vector3(x, postTop, z), S.RailingPostRadius, S.RailingPostRadius * 0.95f, 10);
            }
            foreach (float y in new[] { postTop - 0.06f, 0.45f })
                wood.AddCylinder(new Vector3(x0 - 0.04f, y, z), new Vector3(x1 + 0.04f, y, z), 0.042f, 0.042f, 8, true, true);
            c.Solid(RailingName, new Vector3((x0 + x1) / 2f, postTop / 2f, z), new Vector3(x1 - x0 + 2f * S.RailingPostRadius, postTop, 2f * S.RailingPostRadius));
        }

        /// <summary>護欄柱子的 x（測試用）。</summary>
        public static List<float> RailingPostXs()
        {
            var xs = new List<float>();
            int spans = Mathf.Max(1, Mathf.RoundToInt((S.RailingToX - S.RailingFromX) / S.RailingSpacing));
            for (int i = 0; i <= spans; i++) xs.Add(Mathf.Lerp(S.RailingFromX, S.RailingToX, (float)i / spans));
            return xs;
        }
    }
}
