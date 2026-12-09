using UnityEngine;
using S = Homebound.Runtime.Locations.ParkSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 公園的地面：園路和廣場的鋪面（園路灰米色、廣場和入口暖一點的磚色）、草地（比園路高 <see cref="ParkSpec.LawnTop"/>）、
    /// 園路和草地交界的緣石；公園外面看不到的地方鋪一大片深色的地面（住宅之間的縫看出去不是天空）。
    /// 池的四周那一圈草地和池緣石在 <see cref="ParkPond"/>。地面都沒有碰撞體（可走範圍本身就是平的）。
    /// </summary>
    public static class ParkGround
    {
        const float SlabBottom = -0.12f;

        public static void Build(ParkContext c)
        {
            ParkMaterials m = c.M;
            Slab(c, m.PlazaPaving, S.EntranceApron, 0f);
            Slab(c, m.PlazaPaving, S.Plaza, 0f);
            foreach (Rect r in new[] { S.MainPath, S.Promenade, S.WestPath, S.EastPath, S.NorthPath })
                Slab(c, m.Paving, r, 0f);
            foreach (Rect r in S.Lawns)
                Slab(c, m.Lawn, r, S.LawnTop);
            Curbs(c);

            // 公園外面的地面（住宅的院子、空地；只看得到一點點，深色）：公園四周四塊，不鋪到公園底下（水面比它低）
            foreach (Rect r in new[]
                     {
                         Rect.MinMaxRect(-130f, -70f, 130f, 0f), Rect.MinMaxRect(-130f, S.ParkZMax, 130f, 170f),
                         Rect.MinMaxRect(-130f, 0f, S.ParkXMin, S.ParkZMax), Rect.MinMaxRect(S.ParkXMax, 0f, 130f, S.ParkZMax),
                     })
                c.Mesh(m.Ground, new Vector3(r.center.x, 0f, r.center.y)).AddBoxMinMax(r.xMin, r.xMax, -0.16f, -0.06f, r.yMin, r.yMax, bottom: false);
        }

        /// <summary>一塊平的地面（頂端 top，往下到 <see cref="SlabBottom"/>，省略底面）。側面就是和旁邊地面的高低差。</summary>
        static void Slab(ParkContext c, Material material, Rect r, float top)
        {
            c.Mesh(material, new Vector3(r.center.x, 0f, r.center.y)).AddBoxMinMax(r.xMin, r.xMax, SlabBottom, top, r.yMin, r.yMax, bottom: false);
        }

        /// <summary>
        /// 緣石：園路和草地交界的地方，草地那一側一條寬 <see cref="ParkSpec.CurbWidth"/>、頂端高 <see cref="ParkSpec.CurbTop"/> 的水泥條（推估）。
        /// 都在園路的外面（可走範圍離園路的邊緣還有 <see cref="ParkSpec.PathEdgeMargin"/>）。
        /// </summary>
        static void Curbs(ParkContext c)
        {
            const float w = S.CurbWidth;
            float main = S.MainPathHalfWidth;
            Rect plaza = S.Plaza;
            // 主園路的兩側
            Curb(c, -main - w, -main, plaza.yMax, S.PromenadeSouthZ);
            Curb(c, main, main + w, plaza.yMax, S.PromenadeSouthZ);
            // 廣場的北緣（主園路接出去的地方斷開）、東西兩側、南緣（植栽帶那一側，入口斷開）
            Curb(c, plaza.xMin - w, -main, plaza.yMax, plaza.yMax + w);
            Curb(c, main, plaza.xMax + w, plaza.yMax, plaza.yMax + w);
            Curb(c, plaza.xMin - w, plaza.xMin, plaza.yMin - w, plaza.yMax + w);
            Curb(c, plaza.xMax, plaza.xMax + w, plaza.yMin - w, plaza.yMax + w);
            Curb(c, plaza.xMin - w, -S.EntranceHalfWidth, plaza.yMin - w, plaza.yMin);
            Curb(c, S.EntranceHalfWidth, plaza.xMax + w, plaza.yMin - w, plaza.yMin);
            // 入口開口的兩側（門柱後面到廣場）
            Curb(c, -S.EntranceHalfWidth - w, -S.EntranceHalfWidth, S.PillarSize, plaza.yMin);
            Curb(c, S.EntranceHalfWidth, S.EntranceHalfWidth + w, S.PillarSize, plaza.yMin);
            // 池邊園路的南緣（主園路接進來的地方斷開）
            Curb(c, -S.SidePathOuterX - w, -main, S.PromenadeSouthZ - w, S.PromenadeSouthZ);
            Curb(c, main, S.SidePathOuterX + w, S.PromenadeSouthZ - w, S.PromenadeSouthZ);
            // 外圈（池邊、兩側、對岸的園路的外緣）
            Curb(c, -S.SidePathOuterX - w, -S.SidePathOuterX, S.PromenadeSouthZ - w, S.NorthPathNorthZ + w);
            Curb(c, S.SidePathOuterX, S.SidePathOuterX + w, S.PromenadeSouthZ - w, S.NorthPathNorthZ + w);
            Curb(c, -S.SidePathOuterX - w, S.SidePathOuterX + w, S.NorthPathNorthZ, S.NorthPathNorthZ + w);
            // 內圈（池的那一圈草地）：池邊園路的北緣、兩側園路的內緣、對岸園路的南緣
            Curb(c, -S.SidePathInnerX, S.SidePathInnerX, S.CopingSouthZ, S.CopingSouthZ + w);
            Curb(c, -S.SidePathInnerX, -S.SidePathInnerX + w, S.CopingSouthZ, S.NorthPathSouthZ);
            Curb(c, S.SidePathInnerX - w, S.SidePathInnerX, S.CopingSouthZ, S.NorthPathSouthZ);
            Curb(c, -S.SidePathInnerX, S.SidePathInnerX, S.NorthPathSouthZ - w, S.NorthPathSouthZ);
        }

        static void Curb(ParkContext c, float x0, float x1, float z0, float z1)
        {
            c.Mesh(c.M.Curb, new Vector3((x0 + x1) / 2f, 0f, (z0 + z1) / 2f)).AddBoxMinMax(x0, x1, -0.05f, S.CurbTop, z0, z1, bottom: false);
        }
    }
}
