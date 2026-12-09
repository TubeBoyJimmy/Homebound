using UnityEngine;
using Homebound.Runtime.Interactables;
using S = Homebound.Runtime.Locations.AmusementParkSpec;
using P = Homebound.Runtime.Locations.AmusementParkParts;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 觀覽車車廂的裡面（佈景，在 <see cref="AmusementParkSpec.GondolaSetOrigin"/>，地板 y = 0，不會動）。
    /// 外面的景是整個園區（<see cref="AmusementParkRide"/> 把 World 群組移到車廂外面對的位置，照觀覽車真的速度慢慢動）。
    /// <list type="bullet">
    /// <item>四面都是大窗：南北兩面（長椅的靠背上面）0.90–1.72 公尺、東面 0.62–1.72；西面是門（上半是窗）和兩側的小窗。玻璃很淡、不反射環境。</item>
    /// <item>兩張面對面的長椅（紅色的布座墊、靠墊），兩個人斜對角坐：玩家在北邊那張的東半，她在南邊那張的西半
    /// （玩家看她時，她背後是南窗外的夕陽、園區和城市）。</item>
    /// <item>天花板中央一盞圓形的燈（很柔的暖光，照兩個人的臉；即時燈不投影）、東窗下一支扶手、門內側的把手。</item>
    /// </list>
    /// 碰撞體：四面牆（含窗：玻璃也擋住準心和鏡頭）、長椅的座台、天花板（在 GondolaSet/Solids 底下）。
    /// </summary>
    public static class AmusementParkGondola
    {
        public const string LampName = "車廂裡的燈";
        public const string SolidsName = AmusementParkContext.SolidsGroupName;

        public struct Result
        {
            public Transform Set;
            public Transform PhotoCamera;
            public Light Lamp;
        }

        public static Result Build(AmusementParkContext c)
        {
            AmusementParkMaterials m = c.M;
            Transform set = AmusementParkContext.Group(c.Root, AmusementParkContext.GondolaSetGroupName);
            set.localPosition = S.GondolaSetOrigin;
            Transform solids = AmusementParkContext.Group(set, SolidsName);
            Transform seats = AmusementParkContext.Group(set, AmusementParkContext.SeatsGroupName);
            Vector3 o = S.GondolaSetOrigin;
            float hw = S.GondolaInnerHalfWidth, hd = S.GondolaInnerHalfDepth, ceil = S.GondolaCeiling;
            const float wall = 0.05f;

            HomeStreetMeshBuilder interior = c.Mesh(m.GondolaInterior, set, Vector3.zero);
            // 牆的下半（窗台以下）、長椅的座台：深一點的木紋板
            HomeStreetMeshBuilder lower = c.Mesh(m.GondolaInteriorLower, set, Vector3.zero);
            HomeStreetMeshBuilder frame = c.Mesh(m.GondolaFrame, set, Vector3.zero);
            HomeStreetMeshBuilder glass = c.Mesh(m.GondolaGlass, set, Vector3.zero);
            HomeStreetMeshBuilder seat = c.Mesh(m.GondolaSeat, set, Vector3.zero);
            HomeStreetMeshBuilder floor = c.Mesh(m.GondolaFloor, set, Vector3.zero);

            // 地板（橡膠的地墊）、天花板
            floor.AddBoxMinMax(-hw - wall, hw + wall, -0.08f, 0f, -hd - wall, hd + wall);
            interior.AddBoxMinMax(-hw - wall, hw + wall, ceil, ceil + 0.08f, -hd - wall, hd + wall);

            // 南、北兩面：靠背上面一整片窗
            float endSill = S.GondolaEndWindowSill, head = S.GondolaWindowHead, sideSill = S.GondolaSideWindowSill;
            const float endWindowHalf = 0.58f, sideWindowHalf = 0.62f;
            foreach (float sz in new[] { -1f, 1f })
            {
                float z0 = sz * hd, z1 = sz * (hd + wall);
                float zMin = Mathf.Min(z0, z1), zMax = Mathf.Max(z0, z1);
                lower.AddBoxMinMax(-hw - wall, hw + wall, 0f, endSill, zMin, zMax);
                interior.AddBoxMinMax(-hw - wall, hw + wall, head, ceil, zMin, zMax);
                interior.AddBoxMinMax(-hw - wall, -endWindowHalf, endSill, head, zMin, zMax);
                interior.AddBoxMinMax(endWindowHalf, hw + wall, endSill, head, zMin, zMax);
                Window(frame, glass, new Vector3(0f, (endSill + head) / 2f, sz * (hd + wall / 2f)), new Vector3(endWindowHalf * 2f, head - endSill, 0f), Vector3.forward * sz);
                AmusementParkContext.Solid(solids, "車廂的牆", o + new Vector3(0f, ceil / 2f, sz * (hd + wall / 2f)), new Vector3(hw * 2f + wall * 2f, ceil, wall));
            }
            // 東面：大窗、窗下一支扶手
            {
                float x0 = hw, x1 = hw + wall;
                lower.AddBoxMinMax(x0, x1, 0f, sideSill, -hd, hd);
                interior.AddBoxMinMax(x0, x1, head, ceil, -hd, hd);
                interior.AddBoxMinMax(x0, x1, sideSill, head, -hd, -sideWindowHalf);
                interior.AddBoxMinMax(x0, x1, sideSill, head, sideWindowHalf, hd);
                Window(frame, glass, new Vector3(hw + wall / 2f, (sideSill + head) / 2f, 0f), new Vector3(0f, head - sideSill, sideWindowHalf * 2f), Vector3.right);
                frame.AddCylinder(new Vector3(hw - 0.06f, sideSill + 0.12f, -0.30f), new Vector3(hw - 0.06f, sideSill + 0.12f, 0.30f), 0.016f, 0.016f, 10, true, true);
                foreach (float z in new[] { -0.30f, 0.30f })
                    frame.AddCylinder(new Vector3(hw - 0.06f, sideSill + 0.12f, z), new Vector3(hw, sideSill + 0.12f, z), 0.012f, 0.012f, 8, false, false);
                AmusementParkContext.Solid(solids, "車廂的牆", o + new Vector3(hw + wall / 2f, ceil / 2f, 0f), new Vector3(wall, ceil, hd * 2f));
            }
            // 西面：門（下半是板、上半是窗）、門兩側的小窗、門內側的把手
            {
                float x0 = -hw - wall, x1 = -hw;
                const float doorHalf = 0.38f, doorTop = 1.78f, doorWindowBottom = 0.95f, doorWindowTop = 1.62f;
                lower.AddBoxMinMax(x0, x1, 0f, sideSill, -hd, -doorHalf);
                lower.AddBoxMinMax(x0, x1, 0f, sideSill, doorHalf, hd);
                interior.AddBoxMinMax(x0, x1, head, ceil, -hd, -doorHalf);
                interior.AddBoxMinMax(x0, x1, head, ceil, doorHalf, hd);
                foreach (float sz in new[] { -1f, 1f })
                {
                    float a = sz * doorHalf, b = sz * (hd - 0.06f);
                    Window(frame, glass, new Vector3(-hw - wall / 2f, (sideSill + head) / 2f, (a + b) / 2f), new Vector3(0f, head - sideSill, Mathf.Abs(b - a) - 0.06f), Vector3.left);
                    interior.AddBoxMinMax(x0, x1, sideSill, head, Mathf.Min(sz * (hd - 0.06f), sz * hd), Mathf.Max(sz * (hd - 0.06f), sz * hd));
                }
                // 門：門框、下半的板、上半的窗、門上面的牆
                lower.AddBoxMinMax(x0 - 0.01f, x1 + 0.01f, 0f, doorWindowBottom, -doorHalf, doorHalf);
                interior.AddBoxMinMax(x0 - 0.01f, x1 + 0.01f, doorWindowTop, doorTop, -doorHalf, doorHalf);
                interior.AddBoxMinMax(x0, x1, doorTop, ceil, -doorHalf, doorHalf);
                Window(frame, glass, new Vector3(-hw - wall / 2f, (doorWindowBottom + doorWindowTop) / 2f, 0f), new Vector3(0f, doorWindowTop - doorWindowBottom, doorHalf * 2f - 0.10f), Vector3.left);
                frame.AddBoxMinMax(x1, x1 + 0.025f, 0f, doorTop, -doorHalf - 0.03f, -doorHalf);
                frame.AddBoxMinMax(x1, x1 + 0.025f, 0f, doorTop, doorHalf, doorHalf + 0.03f);
                frame.AddCylinder(new Vector3(x1 + 0.05f, 1.02f, doorHalf - 0.12f), new Vector3(x1 + 0.05f, 1.02f, doorHalf - 0.30f), 0.012f, 0.012f, 8, true, true);
                foreach (float z in new[] { doorHalf - 0.12f, doorHalf - 0.30f })
                    frame.AddCylinder(new Vector3(x1, 1.02f, z), new Vector3(x1 + 0.05f, 1.02f, z), 0.01f, 0.01f, 6, false, false);
                AmusementParkContext.Solid(solids, "車廂的門", o + new Vector3(-hw - wall / 2f, ceil / 2f, 0f), new Vector3(wall, ceil, hd * 2f));
            }
            // 四個角：斜的角板（和外面的倒角一樣）
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                {
                    var corner = new Vector3(sx * (hw - 0.05f), ceil / 2f, sz * (hd - 0.05f));
                    interior.AddBox(Matrix4x4.TRS(corner, Quaternion.Euler(0f, sx * sz * -45f, 0f), Vector3.one), Vector3.zero, new Vector3(0.16f, ceil, 0.03f));
                }
            AmusementParkContext.Solid(solids, "車廂的天花板", o + new Vector3(0f, ceil + 0.04f, 0f), new Vector3(hw * 2f + wall * 2f, 0.08f, hd * 2f + wall * 2f));

            // 長椅：座台（前面封住，比座墊前緣往後縮 6 公分）、兩個座墊（一個是 SeatSpot，另一個只是座墊）、靠墊
            BuildBench(c, set, solids, seats, lower, seat, S.GondolaSeatPlayerLocal, isPlayer: true);
            BuildBench(c, set, solids, seats, lower, seat, S.GondolaSeatHeroineLocal, isPlayer: false);

            // 天花板的燈：金屬的框、發光的圓燈
            frame.AddCylinder(new Vector3(0f, ceil, 0f), new Vector3(0f, ceil - 0.025f, 0f), 0.15f, 0.14f, 24, false, true);
            c.Mesh(m.GondolaLamp, set, Vector3.zero).AddCylinder(new Vector3(0f, ceil - 0.025f, 0f), new Vector3(0f, ceil - 0.045f, 0f), 0.12f, 0.10f, 24, false, true);
            Light lamp = c.Point(set, LampName, o + S.GondolaLampLocal, 2.6f, 0.9f, new Color(1f, 0.80f, 0.60f));

            // 拍照的建議鏡頭（玩家坐著的眼睛，看她的臉）
            var photo = new GameObject(S.GondolaPhotoCameraName).transform;
            photo.SetParent(set, false);
            photo.localPosition = S.GondolaPhotoCameraLocal;
            Vector3 herFace = S.GondolaSeatHeroineLocal.HipsPoint;
            herFace.y = 1.12f;
            photo.localRotation = Quaternion.LookRotation(herFace - S.GondolaPhotoCameraLocal, Vector3.up);
            return new Result { Set = set, PhotoCamera = photo, Lamp = lamp };
        }

        /// <summary>窗：四邊的金屬框（3 公分）、一片玻璃。center 在牆的中間，size 是窗洞（x、z 其中一個是 0：看牆的方向）。</summary>
        static void Window(HomeStreetMeshBuilder frame, HomeStreetMeshBuilder glass, Vector3 center, Vector3 size, Vector3 normal)
        {
            bool alongX = Mathf.Abs(normal.z) > 0.5f;
            float width = alongX ? size.x : size.z, height = size.y;
            const float f = 0.03f, depth = 0.06f;
            Vector3 along = alongX ? Vector3.right : Vector3.forward;
            Vector3 thick = alongX ? new Vector3(0f, 0f, depth) : new Vector3(depth, 0f, 0f);
            frame.AddBox(center + Vector3.up * (height / 2f - f / 2f), along * width + Vector3.up * f + thick);
            frame.AddBox(center + Vector3.down * (height / 2f - f / 2f), along * width + Vector3.up * (f + 0.01f) + thick + Vector3.Scale(normal, normal) * 0.02f);
            frame.AddBox(center + along * (width / 2f - f / 2f), along * f + Vector3.up * height + thick);
            frame.AddBox(center - along * (width / 2f - f / 2f), along * f + Vector3.up * height + thick);
            glass.AddBox(center, along * (width - 2f * f) + Vector3.up * (height - 2f * f) + (alongX ? new Vector3(0f, 0f, 0.008f) : new Vector3(0.008f, 0f, 0f)));
        }

        /// <summary>一張長椅（貼著南牆或北牆，整個車廂寬）：座台、兩個座墊（seatLocal 那一個是 SeatSpot）、靠墊。</summary>
        static void BuildBench(AmusementParkContext c, Transform set, Transform solids, Transform seats, HomeStreetMeshBuilder interior,
            HomeStreetMeshBuilder cushion, S.Seat seatLocal, bool isPlayer)
        {
            Vector3 o = S.GondolaSetOrigin;
            float hw = S.GondolaInnerHalfWidth, hd = S.GondolaInnerHalfDepth;
            Vector3 facing = seatLocal.Facing;
            float wallZ = -facing.z * hd;
            float frontZ = -facing.z * S.GondolaSeatFrontZ;
            float seatBottom = S.SeatSurfaceHeight - S.GondolaSeatThickness;
            // 座台：從牆到座墊前緣往後 6 公分
            float baseFront = frontZ - facing.z * 0.06f;
            interior.AddBoxMinMax(-hw, hw, 0f, seatBottom, Mathf.Min(wallZ, baseFront), Mathf.Max(wallZ, baseFront));
            AmusementParkContext.Solid(solids, "車廂的長椅", o + new Vector3(0f, seatBottom / 2f, (wallZ + baseFront) / 2f), new Vector3(hw * 2f, seatBottom, Mathf.Abs(wallZ - baseFront)));
            // 靠墊（貼著牆，靠背上緣 0.90）
            float backZ = wallZ + facing.z * S.GondolaBackCushion / 2f;
            cushion.AddBox(new Vector3(0f, (S.SeatSurfaceHeight + 0.02f + S.GondolaBackrestTop) / 2f, backZ), new Vector3(hw * 2f - 0.04f, S.GondolaBackrestTop - S.SeatSurfaceHeight - 0.02f, S.GondolaBackCushion));
            AmusementParkContext.Solid(solids, "車廂的靠墊", o + new Vector3(0f, (S.SeatSurfaceHeight + S.GondolaBackrestTop) / 2f, backZ),
                new Vector3(hw * 2f - 0.04f, S.GondolaBackrestTop - S.SeatSurfaceHeight, S.GondolaBackCushion));
            // 另一半的座墊（只是座墊）
            Vector3 other = new Vector3(-seatLocal.Center.x, S.SeatSurfaceHeight - S.GondolaSeatThickness / 2f, seatLocal.Center.z);
            cushion.AddBox(other, new Vector3(S.GondolaSeatWidth, S.GondolaSeatThickness, S.GondolaSeatDepth));
            // 座位（SeatSpot）
            S.Seat world = S.Offset(seatLocal, o);
            GameObject part = c.Part(seats, world.Name, world.CushionCenter, world.Size, world.Rotation, c.M.GondolaSeat, collider: true);
            part.AddComponent<SeatSpot>().Configure(world.StandOffset, world.HipsBackOffset, world.StandSideOffset);
        }
    }
}
