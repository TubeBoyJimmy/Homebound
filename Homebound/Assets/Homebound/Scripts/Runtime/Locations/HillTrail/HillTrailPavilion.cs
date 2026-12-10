using System.Collections.Generic;
using UnityEngine;
using S = Homebound.Runtime.Locations.HillTrailSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 空地上的涼亭（あずまや）：水泥的地面（土間）、六根木柱（石的柱腳）、柱頂一圈樑、寄棟的屋頂（深褐色的金屬板，簷下看得到木頭的天花板和椽），
    /// 裡面兩張野外卓（東側是兩個人用的小桌：約會、吃便當的那一張；西側是四人桌）。
    /// <list type="bullet">
    /// <item>座位：每張長椅的座面就是座墊方塊（<see cref="SeatSpot"/>）；兩人桌的兩個是 pavilion_seat_heroine（東）、pavilion_seat_player（西），面對面。
    /// 桌子前的座位往旁邊（沿著長椅往端頭外面）站起來。桌腳在桌子的兩端，座位前面的地面空著；桌子底下沒有橫桿。</item>
    /// <item>桌上兩個放便當的位置（空的 Transform：bento_spot_heroine、bento_spot_player，forward 朝向吃的人）。</item>
    /// <item>兩個打開的便當盒（她的是曲げわっぱ（木頭的橢圓盒），玩家的是黑色的方盒；裡面是白飯和幾樣菜，蓋子放在旁邊）：
    /// 在一開始關著的群組 <see cref="HillTrailSpec.BentoGroupName"/> 裡，已經擺在兩個位置上，流程打開群組就出現
    /// （<see cref="HillTrailLocation.ShowBentos"/>）。</item>
    /// </list>
    /// 碰撞體：柱子、兩張桌子、四張長椅的身體（座墊方塊另外有自己的）。
    /// </summary>
    public static class HillTrailPavilion
    {
        public const string PostName = "涼亭的柱子";
        public const string TableColliderSuffix = "的桌子";
        public const string TableLegColliderSuffix = "的桌腳";
        public const string BenchColliderSuffix = "的長椅";

        public struct Result
        {
            public Transform BentoSpotHeroine;
            public Transform BentoSpotPlayer;
            public GameObject Bentos;
        }

        public static Result Build(HillTrailContext c)
        {
            HillTrailMaterials m = c.M;
            BuildFloor(c);
            BuildFrame(c);
            BuildRoof(c);
            foreach (S.Table table in S.Tables) BuildTable(c, table);
            foreach (S.Seat seat in S.Seats)
                if (seat.Kind == S.SeatKind.Table) HillTrailFurniture.AddSeat(c, seat, m.BenchSeat);

            var result = new Result
            {
                BentoSpotHeroine = Spot(c.Objects, S.BentoSpotHeroineName, S.BentoSpotHeroine, Vector3.left),
                BentoSpotPlayer = Spot(c.Objects, S.BentoSpotPlayerName, S.BentoSpotPlayer, Vector3.right),
            };
            result.Bentos = BuildBentos(c, result.BentoSpotHeroine, result.BentoSpotPlayer);
            return result;
        }

        static Transform Spot(Transform parent, string name, Vector3 position, Vector3 forward)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward, Vector3.up));
            return go.transform;
        }

        // ---- 地面、柱子、樑 ----

        /// <summary>水泥的地面（土間）：比柱子的中心線往外 0.3 公尺，頂面高 2 公分（地面 y = 0，可走範圍照樣是平的）；四周一圈花崗岩的邊。</summary>
        static void BuildFloor(HillTrailContext c)
        {
            HillTrailMaterials m = c.M;
            float x0 = S.PavilionXMin - 0.3f, x1 = S.PavilionXMax + 0.3f, z0 = S.PavilionZMin - 0.3f, z1 = S.PavilionZMax + 0.3f;
            Vector3 at = S.PavilionCenter;
            c.Mesh(m.Concrete, at).AddBoxMinMax(x0 + 0.1f, x1 - 0.1f, -0.1f, 0.02f, z0 + 0.1f, z1 - 0.1f, bottom: false);
            HomeStreetMeshBuilder edge = c.Mesh(m.Granite, at);
            edge.AddBoxMinMax(x0, x1, -0.12f, 0.025f, z0, z0 + 0.1f, bottom: false);
            edge.AddBoxMinMax(x0, x1, -0.12f, 0.025f, z1 - 0.1f, z1, bottom: false);
            edge.AddBoxMinMax(x0, x0 + 0.1f, -0.12f, 0.025f, z0 + 0.1f, z1 - 0.1f, bottom: false);
            edge.AddBoxMinMax(x1 - 0.1f, x1, -0.12f, 0.025f, z0 + 0.1f, z1 - 0.1f, bottom: false);
        }

        /// <summary>六根柱子（12 公分見方，石的柱腳）、柱頂一圈樑（12 × 18 公分）、東西兩端的小屋梁。柱子有碰撞體。</summary>
        static void BuildFrame(HillTrailContext c)
        {
            HillTrailMaterials m = c.M;
            float post = S.PavilionPostSize, top = S.PavilionEaveHeight;
            foreach (Vector3 p in S.PavilionPosts)
            {
                c.Mesh(m.Granite, p).AddBoxMinMax(p.x - 0.14f, p.x + 0.14f, 0f, 0.14f, p.z - 0.14f, p.z + 0.14f, bottom: false);
                c.Mesh(m.Timber, p).AddBoxMinMax(p.x - post / 2f, p.x + post / 2f, 0.14f, top, p.z - post / 2f, p.z + post / 2f, bottom: false);
                c.PoleSolid(PostName, p, top, post * 0.71f);
            }
            HomeStreetMeshBuilder beams = c.Mesh(m.Timber, S.PavilionCenter);
            float x0 = S.PavilionXMin - 0.1f, x1 = S.PavilionXMax + 0.1f, z0 = S.PavilionZMin, z1 = S.PavilionZMax;
            const float bw = 0.12f, bh = 0.18f;
            beams.AddBoxMinMax(x0, x1, top, top + bh, z0 - bw / 2f, z0 + bw / 2f);
            beams.AddBoxMinMax(x0, x1, top, top + bh, z1 - bw / 2f, z1 + bw / 2f);
            beams.AddBoxMinMax(S.PavilionXMin - bw / 2f, S.PavilionXMin + bw / 2f, top, top + bh, z0 - 0.1f, z1 + 0.1f);
            beams.AddBoxMinMax(S.PavilionXMax - bw / 2f, S.PavilionXMax + bw / 2f, top, top + bh, z0 - 0.1f, z1 + 0.1f);
            float midX = (S.PavilionXMin + S.PavilionXMax) / 2f;
            beams.AddBoxMinMax(midX - bw / 2f, midX + bw / 2f, top, top + bh, z0 - 0.1f, z1 + 0.1f);
            // 柱子和樑之間的斜撐（方杖），簷下的樣子比較像木造的あずまや
            foreach (Vector3 p in S.PavilionPosts)
            {
                float dz = p.z < S.PavilionCenter.z ? 1f : -1f;
                HillTrailFurniture.Beam(beams, Matrix4x4.identity, new Vector3(p.x, top - 0.5f, p.z), new Vector3(p.x, top + 0.02f, p.z + dz * 0.5f), 0.07f, 0.07f);
            }
        }

        /// <summary>
        /// 寄棟的屋頂：簷的外框是柱子的中心線往外 <see cref="HillTrailSpec.PavilionOverhang"/> 公尺，簷高 <see cref="HillTrailSpec.PavilionEaveHeight"/>、
        /// 4 寸勾配（<see cref="HillTrailSpec.PavilionRoofPitch"/>），四面一樣斜，屋脊沿著長邊（X）。
        /// 上面是金屬板（立平葺き的縫），下面是木頭的天花板（化粧野地），簷的邊有一圈鼻隱し的板，屋脊、四條隅棟有蓋板。
        /// </summary>
        static void BuildRoof(HillTrailContext c)
        {
            HillTrailMaterials m = c.M;
            float o = S.PavilionOverhang;
            float x0 = S.PavilionXMin - o, x1 = S.PavilionXMax + o, z0 = S.PavilionZMin - o, z1 = S.PavilionZMax + o;
            // 屋頂的下面剛好壓在柱頂的樑上（樑頂 2.58）：往外 0.6 公尺的簷口低 0.24（簷口的板的下緣約 2.26 公尺）
            float eave = S.PavilionEaveHeight + 0.18f - o * S.PavilionRoofPitch;
            float halfDepth = (z1 - z0) / 2f;
            float rise = halfDepth * S.PavilionRoofPitch;
            float ridgeY = eave + rise;
            float zMid = (z0 + z1) / 2f;
            // 屋脊的兩端（寄棟：從兩端往內縮半個深度）
            var ridgeA = new Vector3(x0 + halfDepth, ridgeY, zMid);
            var ridgeB = new Vector3(x1 - halfDepth, ridgeY, zMid);
            var e00 = new Vector3(x0, eave, z0);
            var e10 = new Vector3(x1, eave, z0);
            var e11 = new Vector3(x1, eave, z1);
            var e01 = new Vector3(x0, eave, z1);
            Vector3 at = S.PavilionCenter;
            const float thickness = 0.07f;
            var up = Vector3.up * thickness;
            HomeStreetMeshBuilder roof = c.Mesh(m.Roof, at);
            HomeStreetMeshBuilder ceiling = c.Mesh(m.TableWood, at);
            // 四面：南、北（梯形）、東、西（三角形）
            (Vector3[] face, Vector3 outward)[] faces =
            {
                (new[] { e01, e11, ridgeB, ridgeA }, new Vector3(0f, 1f, 1f)),
                (new[] { e10, e00, ridgeA, ridgeB }, new Vector3(0f, 1f, -1f)),
                (new[] { e00, e01, ridgeA }, new Vector3(-1f, 1f, 0f)),
                (new[] { e11, e10, ridgeB }, new Vector3(1f, 1f, 0f)),
            };
            foreach ((Vector3[] face, Vector3 outward) in faces)
            {
                var top = new Vector3[face.Length];
                for (int i = 0; i < face.Length; i++) top[i] = face[i] + up;
                if (face.Length == 4)
                {
                    ParkParts.Quad(roof, top[0], top[1], top[2], top[3], outward);
                    ParkParts.Quad(ceiling, face[0], face[1], face[2], face[3], -outward);
                }
                else
                {
                    ParkParts.Triangle(roof, top[0], top[1], top[2], outward);
                    ParkParts.Triangle(ceiling, face[0], face[1], face[2], -outward);
                }
            }
            // 簷的鼻隱し（一圈 15 公分高的板）
            HomeStreetMeshBuilder fascia = c.Mesh(m.Timber, at);
            Vector3[] ring = { e00, e10, e11, e01 };
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = ring[i], b = ring[(i + 1) % 4];
                Vector3 outward = Vector3.Cross(b - a, Vector3.up).normalized * -1f;
                ParkParts.Quad(fascia, a + Vector3.down * 0.08f, b + Vector3.down * 0.08f, b + up, a + up, outward);
                ParkParts.Quad(fascia, a + Vector3.down * 0.08f, b + Vector3.down * 0.08f, b, a, Vector3.down);
            }
            // 屋脊、隅棟的蓋板（細長的方塊）
            HomeStreetMeshBuilder caps = c.Mesh(m.Roof, at);
            HillTrailFurniture.Beam(caps, Matrix4x4.identity, ridgeA + up, ridgeB + up, 0.12f, 0.08f);
            foreach ((Vector3 eaveCorner, Vector3 ridgeEnd) in new[] { (e00, ridgeA), (e01, ridgeA), (e10, ridgeB), (e11, ridgeB) })
                HillTrailFurniture.Beam(caps, Matrix4x4.identity, eaveCorner + up, ridgeEnd + up, 0.1f, 0.07f);
            // 簷下看得到的椽（每 0.45 公尺一支，從樑往外伸到簷）：只在南北兩面的梯形裡（兩端的隅棟附近不放，不會穿出三角形的那兩面）
            HomeStreetMeshBuilder rafters = c.Mesh(m.Timber, at);
            for (float x = x0 + o + 0.05f; x <= x1 - o - 0.05f; x += 0.45f)
            {
                foreach (float side in new[] { -1f, 1f })
                {
                    float zEave = side < 0 ? z0 : z1;
                    float zIn = side < 0 ? S.PavilionZMin - 0.05f : S.PavilionZMax + 0.05f;
                    float yIn = eave + (Mathf.Abs(zIn - zEave)) * S.PavilionRoofPitch;
                    HillTrailFurniture.Beam(rafters, Matrix4x4.identity, new Vector3(x, eave - 0.05f, zEave + side * -0.02f), new Vector3(x, yIn - 0.05f, zIn), 0.045f, 0.06f);
                }
            }
        }

        // ---- 野外卓和長椅 ----

        /// <summary>
        /// 一張野外卓：桌板（厚 3.5 公分、高 0.70）、兩端門形的桌腳（兩支腳＋桌板下的橫木，只在桌子的兩端），兩側的長椅（座面是座墊方塊，
        /// 長椅的腳在兩端、比座墊前緣往後縮）。桌子、長椅都有碰撞體（長椅的碰撞體在座面下面，不蓋住座墊方塊）。
        /// </summary>
        static void BuildTable(HillTrailContext c, S.Table table)
        {
            HillTrailMaterials m = c.M;
            Vector3 at = table.Center;
            Rect top = table.TopRect;
            HomeStreetMeshBuilder wood = c.Mesh(m.TableWood, at);
            wood.AddBoxMinMax(top.xMin, top.xMax, S.TableUnderside, S.TableHeight, top.yMin, top.yMax);
            HomeStreetMeshBuilder legs = c.Mesh(m.Timber, at);
            foreach (Vector3 leg in table.LegCenters)
                legs.AddBoxMinMax(leg.x - S.TableLegSize / 2f, leg.x + S.TableLegSize / 2f, 0f, S.TableUnderside, leg.z - S.TableLegSize / 2f, leg.z + S.TableLegSize / 2f, bottom: false);
            float endZ = table.Length / 2f - S.TableLegInset - S.TableLegSize / 2f;
            foreach (float sz in new[] { -1f, 1f })
            {
                float z = table.Center.z + sz * endZ;
                legs.AddBoxMinMax(top.xMin + 0.06f, top.xMax - 0.06f, S.TableUnderside - 0.07f, S.TableUnderside, z - 0.035f, z + 0.035f);
            }
            // 碰撞體：桌板和四支桌腳（同餐廳）。桌下大腿、腳放的地方是空的（可走範圍本來就不含桌子和長椅佔的地）
            c.Solid(table.Name + TableColliderSuffix, new Vector3(at.x, (S.TableUnderside + S.TableHeight) / 2f, at.z), new Vector3(S.TableWidth, S.TableTopThickness, table.Length));
            foreach (Vector3 leg in table.LegCenters)
                c.Solid(table.Name + TableLegColliderSuffix, new Vector3(leg.x, S.TableUnderside / 2f, leg.z), new Vector3(S.TableLegSize, S.TableUnderside, S.TableLegSize));

            // 兩側的長椅：腳（兩端，各一片厚 5 公分的板）、座面下的橫木
            for (int side = -1; side <= 1; side += 2)
            {
                Rect bench = table.BenchRect(side);
                float seatBottom = S.SeatSurfaceHeight - S.SeatThickness;
                // 長椅的「前」是朝桌子：東側（side −1）往 +X、西側往 −X；腳的前緣比座墊前緣往後縮
                float frontX = side < 0 ? bench.xMax : bench.xMin;
                float backX = side < 0 ? bench.xMin : bench.xMax;
                float legFrontX = side < 0 ? frontX - S.FrontLegSetback : frontX + S.FrontLegSetback;
                float legBackX = side < 0 ? backX + 0.03f : backX - 0.03f;
                float lx0 = Mathf.Min(legFrontX, legBackX), lx1 = Mathf.Max(legFrontX, legBackX);
                foreach (float sz in new[] { -1f, 1f })
                {
                    float z = table.Center.z + sz * (table.Length / 2f - 0.14f);
                    legs.AddBoxMinMax(lx0, lx1, 0f, seatBottom, z - 0.025f, z + 0.025f, bottom: false);
                }
                legs.AddBoxMinMax(lx0 + 0.04f, lx1 - 0.04f, seatBottom - 0.06f, seatBottom, bench.yMin + 0.1f, bench.yMax - 0.1f);
                c.Solid(table.Name + BenchColliderSuffix, new Vector3((lx0 + lx1) / 2f, seatBottom / 2f, (bench.yMin + bench.yMax) / 2f),
                    new Vector3(lx1 - lx0, seatBottom, bench.height - 0.02f));
            }
        }

        // ---- 便當 ----

        /// <summary>
        /// 兩個打開的便當（調色盤材質，每個自己一個網格、自己一個物件）：她的是曲げわっぱ（木頭的橢圓盒，約 17 × 11 × 5.5 公分；推估），
        /// 玩家的是黑色的方盒（19 × 12.5 × 6 公分；推估），裡面一半是白飯（她的有梅干、玩家的撒黑芝麻），一半是菜（玉子燒、炸雞塊、花椰菜、小番茄、胡蘿蔔）。
        /// 蓋子放在盒子旁邊的桌上，筷子橫放在蓋子上。整組放在一開始關著的群組裡。
        /// </summary>
        static GameObject BuildBentos(HillTrailContext c, Transform heroineSpot, Transform playerSpot)
        {
            var group = new GameObject(S.BentoGroupName);
            group.transform.SetParent(c.Objects, false);
            Bento(c, group.transform, S.BentoBoxHeroineName, heroineSpot, oval: true);
            Bento(c, group.transform, S.BentoBoxPlayerName, playerSpot, oval: false);
            group.SetActive(false);
            return group;
        }

        static void Bento(HillTrailContext c, Transform parent, string name, Transform spot, bool oval)
        {
            var mesh = new HomeStreetMeshBuilder();
            // 便當自己的座標：原點在桌面上、+Z 朝向吃的人、+X 是吃的人的左手邊（從 spot 的方向看）
            float w = oval ? 0.17f : 0.19f, d = oval ? 0.11f : 0.125f, h = oval ? 0.055f : 0.06f;
            Vector2 outside = HillTrailMaterials.Uv(oval ? HillTrailColor.Magewappa : HillTrailColor.Lacquer);
            Vector2 inside = HillTrailMaterials.Uv(oval ? HillTrailColor.Magewappa : HillTrailColor.LacquerRed);
            const float wall = 0.006f;
            if (oval)
            {
                // 橢圓的盒子：側面一圈（12 段）、底、內側
                int start = mesh.VertexCount;
                const int segments = 16;
                for (int i = 0; i < segments; i++)
                {
                    float a0 = i * Mathf.PI * 2f / segments, a1 = (i + 1) * Mathf.PI * 2f / segments;
                    Vector3 P(float a, float scale, float y) => new Vector3(Mathf.Cos(a) * w / 2f * scale, y, Mathf.Sin(a) * d / 2f * scale);
                    ParkParts.Quad(mesh, P(a0, 1f, 0f), P(a1, 1f, 0f), P(a1, 1f, h), P(a0, 1f, h), new Vector3(Mathf.Cos((a0 + a1) / 2f), 0f, Mathf.Sin((a0 + a1) / 2f)));
                    float k = 1f - wall * 2f / d;
                    ParkParts.Quad(mesh, P(a0, k, 0.004f), P(a1, k, 0.004f), P(a1, k, h), P(a0, k, h), -new Vector3(Mathf.Cos((a0 + a1) / 2f), 0f, Mathf.Sin((a0 + a1) / 2f)));
                    ParkParts.Quad(mesh, P(a0, k, h), P(a1, k, h), P(a1, 1f, h), P(a0, 1f, h), Vector3.up);
                }
                mesh.SetUvFrom(start, outside);
            }
            else
            {
                int start = mesh.VertexCount;
                mesh.AddBox(Matrix4x4.identity, new Vector3(0f, h / 2f, d / 2f - wall / 2f), new Vector3(w, h, wall), bottom: false);
                mesh.AddBox(Matrix4x4.identity, new Vector3(0f, h / 2f, -d / 2f + wall / 2f), new Vector3(w, h, wall), bottom: false);
                mesh.AddBox(Matrix4x4.identity, new Vector3(w / 2f - wall / 2f, h / 2f, 0f), new Vector3(wall, h, d - 2f * wall), bottom: false);
                mesh.AddBox(Matrix4x4.identity, new Vector3(-w / 2f + wall / 2f, h / 2f, 0f), new Vector3(wall, h, d - 2f * wall), bottom: false);
                mesh.SetUvFrom(start, outside);
                int inner = mesh.VertexCount;
                mesh.AddBoxMinMax(-w / 2f + wall, w / 2f - wall, 0.003f, 0.006f, -d / 2f + wall, d / 2f - wall, bottom: false);
                mesh.SetUvFrom(inner, inside);
            }
            // 隔板、白飯（左半）、菜（右半）
            float fill = h - 0.008f;
            int part = mesh.VertexCount;
            mesh.AddBox(Matrix4x4.identity, new Vector3(0.005f, fill / 2f, 0f), new Vector3(0.004f, fill, d - 0.02f), bottom: false);
            mesh.SetUvFrom(part, inside);
            part = mesh.VertexCount;
            mesh.AddBox(Matrix4x4.identity, new Vector3(-w * 0.24f, fill * 0.5f, 0f), new Vector3(w * 0.42f, fill * 0.98f, d * (oval ? 0.72f : 0.82f)), bottom: false);
            mesh.SetUvFrom(part, HillTrailMaterials.Uv(HillTrailColor.Rice));
            part = mesh.VertexCount;
            if (oval) mesh.AddSphere(new Vector3(-w * 0.24f, fill, 0f), new Vector3(0.012f, 0.009f, 0.012f), 8, 5);
            else
                for (int i = 0; i < 14; i++)
                    mesh.AddBox(Matrix4x4.identity, new Vector3(-w * 0.24f + Mathf.Sin(i * 2.3f) * w * 0.15f, fill + 0.001f, Mathf.Cos(i * 1.7f) * d * 0.3f), new Vector3(0.004f, 0.002f, 0.0025f), bottom: false);
            mesh.SetUvFrom(part, HillTrailMaterials.Uv(oval ? HillTrailColor.Umeboshi : HillTrailColor.Black));
            // 菜：玉子燒（兩塊）、炸雞塊、花椰菜、小番茄、胡蘿蔔
            part = mesh.VertexCount;
            mesh.AddBox(Matrix4x4.identity, new Vector3(w * 0.12f, fill - 0.012f, -d * 0.2f), new Vector3(0.03f, 0.026f, 0.035f), bottom: false);
            mesh.AddBox(Matrix4x4.identity, new Vector3(w * 0.12f + 0.032f, fill - 0.012f, -d * 0.2f), new Vector3(0.03f, 0.026f, 0.035f), bottom: false);
            mesh.SetUvFrom(part, HillTrailMaterials.Uv(HillTrailColor.Tamagoyaki));
            part = mesh.VertexCount;
            mesh.AddBlob(new Vector3(w * 0.15f, fill - 0.008f, d * 0.17f), new Vector3(0.019f, 0.014f, 0.017f), 0.35f, 7, 8, 5);
            mesh.AddBlob(new Vector3(w * 0.29f, fill - 0.008f, d * 0.12f), new Vector3(0.017f, 0.013f, 0.016f), 0.35f, 9, 8, 5);
            mesh.SetUvFrom(part, HillTrailMaterials.Uv(HillTrailColor.Karaage));
            part = mesh.VertexCount;
            mesh.AddBlob(new Vector3(w * 0.36f, fill - 0.004f, -d * 0.22f), new Vector3(0.014f, 0.012f, 0.014f), 0.5f, 11, 8, 5);
            mesh.SetUvFrom(part, HillTrailMaterials.Uv(HillTrailColor.Broccoli));
            part = mesh.VertexCount;
            mesh.AddSphere(new Vector3(w * 0.38f, fill - 0.002f, d * 0.3f), Vector3.one * 0.012f, 10, 6);
            mesh.SetUvFrom(part, HillTrailMaterials.Uv(HillTrailColor.Umeboshi));
            part = mesh.VertexCount;
            mesh.AddCylinder(new Vector3(w * 0.05f, fill - 0.006f, d * 0.32f), new Vector3(w * 0.05f + 0.03f, fill - 0.006f, d * 0.28f), 0.006f, 0.006f, 6, true, true);
            mesh.SetUvFrom(part, HillTrailMaterials.Uv(HillTrailColor.Carrot));
            // 蓋子（放在盒子的左邊，往外 3 公分）、筷子（橫放在蓋子上）
            part = mesh.VertexCount;
            float lidX = -(w + 0.03f);
            if (oval) mesh.AddSphere(new Vector3(lidX, 0.006f, 0f), new Vector3(w / 2f, 0.007f, d / 2f), 16, 4);
            else mesh.AddBox(Matrix4x4.TRS(new Vector3(lidX, 0.007f, 0f), Quaternion.identity, Vector3.one), Vector3.zero, new Vector3(w * 0.98f, 0.012f, d * 0.98f), bottom: false);
            mesh.SetUvFrom(part, outside);
            part = mesh.VertexCount;
            foreach (float off in new[] { -0.006f, 0.006f })
                mesh.AddCylinder(new Vector3(lidX - 0.1f, 0.016f, off), new Vector3(lidX + 0.11f, 0.016f, off * 0.6f), 0.0035f, 0.002f, 5, true, true);
            mesh.SetUvFrom(part, HillTrailMaterials.Uv(HillTrailColor.Chopsticks));

            Mesh built = mesh.Build(name);
            c.Generated.Add(built);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(spot.position, spot.rotation);
            go.AddComponent<MeshFilter>().sharedMesh = built;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = c.M.Props.Material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }
    }
}
