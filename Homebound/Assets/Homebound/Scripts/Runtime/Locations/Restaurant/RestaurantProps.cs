using System.Collections.Generic;
using UnityEngine;
using S = Homebound.Runtime.Locations.RestaurantSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 餐廳的小東西：每個座位前面的餐墊（紅白格子）、餐巾、刀叉湯匙、水杯；每張桌子的小花瓶和鹽、胡椒罐；
    /// 門口的櫃檯（帶位、結帳）、靠東牆的餐具櫃（水壺、茶壺、倒扣的水杯）、門邊的傘架、兩盆落地盆栽。
    /// 外觀全部合併進網格；櫃檯、餐具櫃、傘架、盆栽有不可見的碰撞體（Solids 群組）。
    /// 約會桌上放餐點的地方（以 dish_spot_* 為中心、半徑 <see cref="RestaurantSpec.DishClearRadius"/>）不放任何東西：
    /// 刀叉在兩側 0.18 公尺外、水杯在斜前方 0.21 公尺（杯緣 0.17）、花瓶和鹽罐在靠窗那一端。
    /// 飲料只有水（直筒的玻璃水杯、玻璃水壺）和茶（茶壺）：沒有任何酒瓶、酒杯。
    /// </summary>
    public static class RestaurantProps
    {
        public const string UmbrellaStandName = "傘架";
        public const string PlantName = "盆栽";

        /// <summary>餐墊的厚度和上面那一層東西的高度。</summary>
        const float MatThickness = 0.0025f;
        const float MatTop = S.TableHeight + MatThickness;

        public static void Build(ApartmentParts parts, CafeLathe lathe, RestaurantMaterials m, Transform solids, System.Random random)
        {
            foreach (S.Seat seat in S.Seats) PlaceSetting(parts, lathe, m, seat);
            foreach (S.Table t in S.Tables) Centerpiece(parts, lathe, m, t);
            ReceptionCounter(parts, lathe, m, solids);
            Sideboard(parts, lathe, m, solids);
            UmbrellaStand(parts, lathe, m, solids);
            foreach (Vector3 p in S.FloorPlants) FloorPlant(parts, lathe, m, solids, random, p);
        }

        // ---- 每個座位前面的餐具 ----

        /// <summary>
        /// 一個座位前面的那一套（餐墊、餐巾、水杯、餐具）擺在哪裡：餐墊的中心（桌面上、y = 0）、朝向客人的方向、客人的右手邊、
        /// 餐墊中心離桌緣多遠、餐墊的深度。位置以「放餐點的位置」為中心（約會桌就是 dish_spot_*）；桌子比較淺（沙發座前的 0.60）時整套往桌緣靠。
        /// 客人桌上的東西（<see cref="RestaurantTables"/>）照同一份資料擺，才不會壓到餐巾、水杯。
        /// </summary>
        public readonly struct Setting
        {
            public readonly Vector3 Center;
            public readonly Vector3 ToDiner;
            public readonly Vector3 Right;
            public readonly float FromEdge;
            public readonly float MatDepth;

            public Setting(S.Seat seat)
            {
                S.Table table = S.FindTable(seat.TableName);
                (Vector3 dish, Vector3 toDiner) = S.DishSpot(seat);
                float tableDepth = Mathf.Abs(Vector3.Dot(new Vector3(table.SizeX, 0f, table.SizeZ), new Vector3(Mathf.Abs(toDiner.x), 0f, Mathf.Abs(toDiner.z))));
                FromEdge = Mathf.Min(S.DishFromEdge, tableDepth / 2f - 0.17f);
                Vector3 edge = dish + toDiner * S.DishFromEdge;
                Vector3 center = edge - toDiner * FromEdge;
                center.y = 0f;
                Center = center;
                ToDiner = toDiner;
                Right = seat.Right;
                MatDepth = Mathf.Min(0.30f, 2f * FromEdge - 0.02f);
            }

            public Quaternion Rotation => Quaternion.LookRotation(ToDiner, Vector3.up);
            /// <summary>餐巾（左手邊）的中心（桌面上）和大小（寬、深）。</summary>
            public Vector3 NapkinCenter => Center - Right * NapkinSide;
            public Vector2 NapkinSize => new Vector2(NapkinFootprint.x, Mathf.Min(NapkinFootprint.y, MatDepth - 0.04f));
            /// <summary>水杯（右前方）的位置（桌面上）。</summary>
            public Vector3 GlassPosition => Center + Right * 0.16f - ToDiner * 0.13f;
        }

        /// <summary>餐巾在餐墊中心左邊多遠、摺好的厚度、大小（寬、深）。</summary>
        public const float NapkinSide = 0.215f;
        public const float NapkinThickness = 0.008f;
        public static readonly Vector2 NapkinFootprint = new Vector2(0.07f, 0.15f);
        /// <summary>餐墊的寬（左右）。</summary>
        public const float PlacematWidth = 0.40f;
        /// <summary>水杯的半徑（佔地）。</summary>
        public const float TumblerRadius = 0.035f;
        /// <summary>餐墊的上面（桌面高 + 餐墊的厚度）：放在餐墊上的東西的高度。</summary>
        public const float MatSurface = MatTop;

        /// <summary>
        /// 餐墊上的一支餐具（叉子在左邊的餐巾上、刀子和湯匙在右邊），用客人自己的座標：x 是右手邊、z 是離開客人的方向、y 從桌面算起；
        /// 柄在靠近人的那一端（−z），頭在遠的那一端（叉子的頭、刀刃、湯匙的匙面）。
        /// </summary>
        public readonly struct UtensilPlacement
        {
            /// <summary>0 叉子、1 刀子、2 湯匙。</summary>
            public readonly int Kind;
            public readonly Vector3 Anchor;
            public readonly float HandleWidth, HandleLength, HeadWidth, HeadLength, HeadThickness;

            public UtensilPlacement(int kind, Vector3 anchor, float handleWidth, float handleLength, float headWidth, float headLength, float headThickness)
            {
                Kind = kind;
                Anchor = anchor;
                HandleWidth = handleWidth;
                HandleLength = handleLength;
                HeadWidth = headWidth;
                HeadLength = headLength;
                HeadThickness = headThickness;
            }

            /// <summary>柄、頭兩個方塊（中心、大小），客人自己的座標。</summary>
            public IEnumerable<(Vector3 center, Vector3 size)> Boxes()
            {
                float total = HandleLength + HeadLength;
                Vector3 start = Anchor - Vector3.forward * (total / 2f);
                yield return (start + Vector3.forward * (HandleLength / 2f), new Vector3(HandleWidth, 0.003f, HandleLength));
                yield return (start + Vector3.forward * (HandleLength + HeadLength / 2f), new Vector3(HeadWidth, HeadThickness, HeadLength));
            }
        }

        /// <summary>餐墊上的三支餐具（以餐墊中心為原點）：叉子（左邊的餐巾上）、刀子（刀刃朝盤子）、湯匙。</summary>
        public static readonly UtensilPlacement[] NeatUtensils =
        {
            new UtensilPlacement(0, new Vector3(-NapkinSide, S.TableHeight + MatThickness + 0.0095f, 0f), 0.012f, 0.11f, 0.024f, 0.055f, 0.003f),
            new UtensilPlacement(1, new Vector3(0.19f, S.TableHeight + MatThickness + 0.0015f, 0f), 0.014f, 0.09f, 0.017f, 0.10f, 0.003f),
            new UtensilPlacement(2, new Vector3(0.225f, S.TableHeight + MatThickness + 0.0015f, 0f), 0.010f, 0.10f, 0.032f, 0.045f, 0.006f),
        };

        /// <summary>
        /// 一個座位前面的一套餐具：餐墊、左手邊的餐巾和叉子、右手邊的刀子和湯匙、右前方的水杯。
        /// 約會桌的刀叉固定在這裡（E17 上菜的時候照舊）；其他座位的刀叉由 <see cref="RestaurantTables"/> 擺（沒人坐時擺法一模一樣，
        /// 有客人在吃的時候，用過的那幾支移到盤子上）。
        /// </summary>
        static void PlaceSetting(ApartmentParts parts, CafeLathe lathe, RestaurantMaterials m, S.Seat seat)
        {
            var s = new Setting(seat);
            Quaternion rot = s.Rotation;
            // 餐墊（紅白格子布）
            parts.Box(m.Placemat, s.Center + Vector3.up * (S.TableHeight + MatThickness / 2f), new Vector3(PlacematWidth, MatThickness, s.MatDepth), rot);
            if (seat.IsDate)
            {
                // 約會桌：左手邊摺好的餐巾和上面的叉子、右手邊的刀子和湯匙，固定在這裡（其他座位的由 RestaurantTables 擺）
                Vector2 napkin = s.NapkinSize;
                parts.Box(m.Napkin, s.NapkinCenter + Vector3.up * (MatTop + NapkinThickness / 2f), new Vector3(napkin.x, NapkinThickness, napkin.y), rot);
                // 約會桌：餐具固定在餐墊上（客人自己的座標：x 右手邊、z 離開客人）
                Quaternion diner = Quaternion.LookRotation(-s.ToDiner, Vector3.up);
                foreach (UtensilPlacement u in NeatUtensils)
                    foreach ((Vector3 center, Vector3 size) in u.Boxes())
                        parts.Box(m.Cutlery, s.Center + diner * center, size, diner);
            }
            // 右前方：裝了水的玻璃杯（直筒的水杯，不是高腳杯）；在刀子的前端再過去一點，離放餐點的位置 0.17 公尺以上
            Tumbler(parts, lathe, m, s.GlassPosition + Vector3.up * S.TableHeight, filled: true);
        }

        /// <summary>直筒的玻璃水杯（半徑 3.5 公分、高 9.5 公分），filled 時裡面有水。</summary>
        static void Tumbler(ApartmentParts parts, CafeLathe lathe, RestaurantMaterials m, Vector3 p, bool filled)
        {
            lathe.Add(m.GlassWare, p, new[] { new Vector2(0.030f, 0f), new Vector2(0.035f, 0.095f) }, 16, inside: true, capBottom: true);
            if (filled) parts.Rod(m.Water, p + Vector3.up * 0.004f, p + Vector3.up * 0.068f, 0.029f, 16);
        }

        // ---- 桌子中間的小東西 ----

        /// <summary>
        /// 每張桌子的小花瓶、鹽和胡椒罐（放在小木盤上）：窗邊的兩人桌放在靠窗那一端，其他桌子放在正中間（兩邊的餐墊中間）。
        /// </summary>
        static void Centerpiece(ApartmentParts parts, CafeLathe lathe, RestaurantMaterials m, S.Table t)
        {
            CenterpieceArea(t, out Vector3 c, out Vector2 _);
            Vector3 along = Vector3.forward;
            bool small = t.SizeX < 0.65f && t.SeatsAlongX;
            if (!small)
            {
                parts.Box(m.TableWood, c + Vector3.up * 0.006f, new Vector3(0.055f, 0.012f, 0.14f), Quaternion.LookRotation(along));
                Shaker(parts, lathe, m, c + Vector3.up * 0.012f - along * 0.042f);
                Shaker(parts, lathe, m, c + Vector3.up * 0.012f + along * 0.042f);
                BudVase(parts, lathe, m, c + Vector3.up * 0.012f);
            }
            else
            {
                // 沙發座前的小桌子：只放一個小花瓶，在桌子的北端（兩個人的盤子之間放不下：0.60 的桌子、兩個 26.8 公分的盤子）
                BudVase(parts, lathe, m, c);
            }
        }

        /// <summary>
        /// 桌子中間的小花瓶、鹽和胡椒罐佔的地方（桌面上的長方形，邊和世界的 x、z 軸平行）：客人桌上的東西要避開它（<see cref="RestaurantTables"/>）。
        /// 位置和 <see cref="Centerpiece"/> 同一個算法。
        /// </summary>
        public static void CenterpieceArea(S.Table t, out Vector3 center, out Vector2 half)
        {
            bool small = t.SizeX < 0.65f && t.SeatsAlongX;
            if (!t.SeatsAlongX)
            {
                // 窗邊的兩人桌：靠窗（西）那一端的中間，沿著 z 排
                center = new Vector3(t.Center.x - t.SizeX / 2f + 0.055f, S.TableHeight, t.Center.z);
            }
            else if (small)
            {
                // 沙發座前的小桌子（0.60 見方）：兩個人的盤子之間放不下花瓶（第八批客人桌上有餐點之後），放在北端、兩邊的刀叉之間
                center = new Vector3(t.Center.x, S.TableHeight, t.Center.z + t.SizeZ / 2f - SmallVaseFromEdge);
            }
            else center = new Vector3(t.Center.x, S.TableHeight, t.Center.z);
            half = small ? new Vector2(0.026f, 0.026f) : new Vector2(0.030f, 0.072f);
        }

        /// <summary>沙發座前的小桌子：小花瓶離北邊的桌緣多遠。</summary>
        public const float SmallVaseFromEdge = 0.065f;

        /// <summary>鹽或胡椒罐（白瓷的小圓罐、金屬的蓋子；沒有字）。</summary>
        static void Shaker(ApartmentParts parts, CafeLathe lathe, RestaurantMaterials m, Vector3 p)
        {
            lathe.Add(m.Ceramic, p, new[] { new Vector2(0f, 0f), new Vector2(0.014f, 0f), new Vector2(0.015f, 0.045f), new Vector2(0.012f, 0.052f) }, 12, capTop: true);
            parts.Disc(m.Cutlery, p + Vector3.up * 0.056f, Vector3.up, 0.011f, 0.008f, 12);
        }

        /// <summary>插一朵花的小花瓶（白瓷）：花莖、一片葉子、幾片花瓣。</summary>
        static void BudVase(ApartmentParts parts, CafeLathe lathe, RestaurantMaterials m, Vector3 p)
        {
            lathe.Add(m.Ceramic, p, new[]
            {
                new Vector2(0f, 0f), new Vector2(0.020f, 0f), new Vector2(0.024f, 0.035f), new Vector2(0.011f, 0.085f), new Vector2(0.013f, 0.10f),
            }, 14, inside: false, capTop: true);
            Vector3 top = p + Vector3.up * 0.10f;
            Vector3 head = top + new Vector3(0.008f, 0.085f, 0.004f);
            parts.Rod(m.Leaf, top - Vector3.up * 0.02f, head, 0.0025f, 5);
            parts.Box(m.Leaf, top + new Vector3(0.012f, 0.03f, 0f), new Vector3(0.026f, 0.004f, 0.012f), Quaternion.Euler(0f, 30f, 35f));
            for (int i = 0; i < 5; i++)
            {
                Quaternion petal = Quaternion.Euler(0f, i * 72f, 0f) * Quaternion.Euler(-35f, 0f, 0f);
                parts.Box(m.Flower, head + petal * new Vector3(0f, 0.004f, 0.010f), new Vector3(0.012f, 0.003f, 0.018f), petal);
            }
            // 花心（食物調色盤上的黃色：整片用同一個 UV）
            parts.For(m.Food).AddCylinder(head + Vector3.up * 0.004f, head + Vector3.up * 0.008f, 0.004f, 6, true, 1f, RestaurantTextures.FoodUv(10));
        }

        // ---- 門口的櫃檯 ----

        /// <summary>
        /// 門口的小櫃檯（帶位、結帳；客人站在北邊）：木頭的櫃身和壓條、深色的檯面、檯面上一個深色的收銀盒（沒有螢幕、沒有數字）和找零的小盤子、
        /// 一盞小桌燈（發光）、一個插花的小花瓶、一個叫人的小鈴。碰撞體是整個櫃檯的佔地。
        /// </summary>
        static void ReceptionCounter(ApartmentParts parts, CafeLathe lathe, RestaurantMaterials m, Transform solids)
        {
            S.Footprint f = S.ReceptionCounter;
            float cx = (f.XMin + f.XMax) / 2f;
            float top = f.Height;
            parts.Box(m.Dark, new Vector3(cx, 0.03f, f.ZMax - 0.045f), new Vector3(f.SizeX - 0.04f, 0.06f, 0.02f));
            parts.Box(m.BenchWood, new Vector3(cx, (0.06f + top - 0.04f) / 2f, (f.ZMin + f.ZMax - 0.02f) / 2f), new Vector3(f.SizeX - 0.02f, top - 0.10f, f.SizeZ - 0.04f));
            for (float x = f.XMin + 0.17f; x < f.XMax - 0.1f; x += 0.33f)
                parts.Box(m.Beam, new Vector3(x, (0.06f + top - 0.04f) / 2f, f.ZMax - 0.018f), new Vector3(0.03f, top - 0.12f, 0.012f));
            parts.Box(m.TableTop, new Vector3(cx, top - 0.02f, (f.ZMin + f.ZMax + 0.02f) / 2f), new Vector3(f.SizeX + 0.04f, 0.04f, f.SizeZ + 0.02f));
            ApartmentParts.Solid(solids, f.Name, f.Center, f.Size);

            // 收銀盒（深色的木盒，斜的面板沒有任何字）、找零的小盤子
            var box = new Vector3(f.XMax - 0.22f, top, 0.18f);
            parts.Box(m.Dark, box + Vector3.up * 0.05f, new Vector3(0.28f, 0.10f, 0.22f));
            parts.Box(m.Dark, box + new Vector3(0f, 0.115f, -0.02f), new Vector3(0.26f, 0.04f, 0.14f), Quaternion.Euler(-18f, 0f, 0f));
            parts.Box(m.Cutlery, box + new Vector3(0f, 0.004f, 0.19f), new Vector3(0.16f, 0.008f, 0.10f));
            // 小桌燈：黃銅的燈座、乳白的燈罩（發光，沒有即時光源）
            var lamp = new Vector3(f.XMin + 0.16f, top, 0.16f);
            lathe.Add(m.Brass, lamp, new[] { new Vector2(0f, 0f), new Vector2(0.06f, 0f), new Vector2(0.05f, 0.02f), new Vector2(0.012f, 0.03f) }, 16, capTop: true);
            parts.Rod(m.Brass, lamp + Vector3.up * 0.03f, lamp + Vector3.up * 0.27f, 0.008f, 8);
            lathe.Add(m.TableLamp, lamp + Vector3.up * 0.22f, new[] { new Vector2(0.10f, 0f), new Vector2(0.075f, 0.10f), new Vector2(0.06f, 0.13f) }, 18, inside: true);
            BudVase(parts, lathe, m, new Vector3(cx - 0.05f, top, 0.30f));
            // 叫人的小鈴（黃銅）
            var bell = new Vector3(cx + 0.12f, top, 0.36f);
            parts.Disc(m.Dark, bell + Vector3.up * 0.004f, Vector3.up, 0.036f, 0.008f, 14);
            lathe.Add(m.Brass, bell + Vector3.up * 0.008f, new[]
            {
                new Vector2(0.030f, 0f), new Vector2(0.028f, 0.014f), new Vector2(0.016f, 0.030f), new Vector2(0.004f, 0.035f), new Vector2(0.003f, 0.042f),
            }, 16, capBottom: true, capTop: true);
        }

        // ---- 餐具櫃 ----

        /// <summary>
        /// 靠東牆的餐具櫃（店員倒水、泡茶的地方）：木頭的櫃身（兩扇門）、檯面；上面兩個玻璃水壺（裝著水）、一個白瓷茶壺、
        /// 托盤上倒扣的六個水杯、一個放餐具的木盒。碰撞體是整個櫃子的佔地。
        /// </summary>
        static void Sideboard(ApartmentParts parts, CafeLathe lathe, RestaurantMaterials m, Transform solids)
        {
            S.Footprint f = S.Sideboard;
            float cz = (f.ZMin + f.ZMax) / 2f;
            float top = f.Height;
            float front = f.XMin;
            parts.Box(m.Dark, new Vector3(front + 0.045f, 0.03f, cz), new Vector3(0.02f, 0.06f, f.SizeZ - 0.04f));
            parts.Box(m.BenchWood, new Vector3((front + 0.02f + f.XMax) / 2f, (0.06f + top - 0.04f) / 2f, cz), new Vector3(f.XMax - front - 0.02f, top - 0.10f, f.SizeZ - 0.02f));
            // 兩扇門的凹板和把手
            foreach (float s in new[] { -1f, 1f })
            {
                float dz = cz + s * f.SizeZ / 4f;
                parts.Box(m.Beam, new Vector3(front + 0.016f, 0.47f, dz), new Vector3(0.008f, 0.62f, f.SizeZ / 2f - 0.10f));
                parts.Rod(m.Brass, new Vector3(front + 0.01f, 0.66f, cz + s * 0.06f), new Vector3(front - 0.01f, 0.66f, cz + s * 0.06f), 0.008f, 8);
            }
            parts.Box(m.TableTop, new Vector3((front + f.XMax) / 2f - 0.01f, top - 0.02f, cz), new Vector3(f.SizeX + 0.02f, 0.04f, f.SizeZ + 0.02f));
            ApartmentParts.Solid(solids, f.Name, f.Center, f.Size);

            float x = front + 0.20f;
            // 兩個玻璃水壺（裝著水、有把手）
            foreach (float z in new[] { f.ZMin + 0.14f, f.ZMin + 0.32f })
            {
                var p = new Vector3(x, top, z);
                lathe.Add(m.GlassWare, p, new[]
                {
                    new Vector2(0.050f, 0f), new Vector2(0.062f, 0.06f), new Vector2(0.058f, 0.16f), new Vector2(0.044f, 0.21f), new Vector2(0.048f, 0.23f),
                }, 18, inside: true, capBottom: true);
                parts.Rod(m.Water, p + Vector3.up * 0.006f, p + Vector3.up * 0.15f, 0.052f, 16);
                parts.Rod(m.GlassWare, p + new Vector3(0f, 0.20f, 0.044f), p + new Vector3(0f, 0.20f, 0.085f), 0.007f, 6);
                parts.Rod(m.GlassWare, p + new Vector3(0f, 0.20f, 0.085f), p + new Vector3(0f, 0.07f, 0.075f), 0.007f, 6);
                parts.Rod(m.GlassWare, p + new Vector3(0f, 0.07f, 0.075f), p + new Vector3(0f, 0.06f, 0.058f), 0.007f, 6);
            }
            // 白瓷茶壺：壺身、蓋子的鈕、壺嘴、把手
            var pot = new Vector3(x, top, f.ZMin + 0.52f);
            lathe.Add(m.Ceramic, pot, new[]
            {
                new Vector2(0f, 0f), new Vector2(0.050f, 0f), new Vector2(0.074f, 0.04f), new Vector2(0.070f, 0.09f), new Vector2(0.045f, 0.12f), new Vector2(0.036f, 0.13f), new Vector2(0f, 0.13f),
            }, 18);
            parts.Disc(m.Ceramic, pot + Vector3.up * 0.142f, Vector3.up, 0.012f, 0.022f, 10);
            parts.Rod(m.Ceramic, pot + new Vector3(-0.060f, 0.05f, 0f), pot + new Vector3(-0.115f, 0.115f, 0f), 0.010f, 8);
            parts.Rod(m.Ceramic, pot + new Vector3(0.068f, 0.10f, 0f), pot + new Vector3(0.105f, 0.085f, 0f), 0.008f, 6);
            parts.Rod(m.Ceramic, pot + new Vector3(0.105f, 0.085f, 0f), pot + new Vector3(0.090f, 0.035f, 0f), 0.008f, 6);
            parts.Rod(m.Ceramic, pot + new Vector3(0.090f, 0.035f, 0f), pot + new Vector3(0.066f, 0.030f, 0f), 0.008f, 6);
            // 托盤上倒扣的六個水杯
            var tray = new Vector3(x - 0.02f, top, f.ZMax - 0.17f);
            parts.Box(m.TableWood, tray + Vector3.up * 0.006f, new Vector3(0.22f, 0.012f, 0.26f));
            for (int i = 0; i < 6; i++)
            {
                var p = tray + new Vector3(-0.06f + 0.12f * (i % 2), 0.012f, -0.08f + 0.08f * (i / 2));
                lathe.Add(m.GlassWare, p, new[] { new Vector2(0.035f, 0f), new Vector2(0.030f, 0.095f) }, 14, inside: true, capTop: true);
            }
            // 放餐具的木盒（露出刀叉的柄）
            var caddy = new Vector3(front + 0.06f, top, f.ZMax - 0.36f);
            parts.Box(m.TableWood, caddy + Vector3.up * 0.04f, new Vector3(0.09f, 0.08f, 0.14f));
            for (int i = 0; i < 6; i++)
                parts.Box(m.Cutlery, caddy + new Vector3(-0.025f + 0.025f * (i % 3), 0.10f, -0.04f + 0.08f * (i / 3)), new Vector3(0.010f, 0.06f, 0.004f),
                    Quaternion.Euler(8f * (i % 2 == 0 ? 1f : -1f), 0f, 0f));
        }

        // ---- 傘架、盆栽 ----

        /// <summary>門邊的傘架（黃銅的圓筒）和兩支收起來的傘。碰撞體是圓柱形（膠囊）。</summary>
        static void UmbrellaStand(ApartmentParts parts, CafeLathe lathe, RestaurantMaterials m, Transform solids)
        {
            Vector3 p = S.UmbrellaStand;
            const float r = S.UmbrellaStandRadius, h = S.UmbrellaStandHeight;
            lathe.Add(m.Brass, p, new[] { new Vector2(r * 0.92f, 0f), new Vector2(r, h * 0.1f), new Vector2(r, h) }, 20, inside: true, capBottom: true);
            int[] colors = { 0, 1 };
            for (int i = 0; i < colors.Length; i++)
            {
                Vector3 foot = p + new Vector3(-0.03f + 0.06f * i, 0.02f, 0.01f * i);
                Vector3 tip = foot + new Vector3(0.10f * (i == 0 ? -1f : 1f), 0.80f, 0.04f);
                Vector3 axis = (tip - foot).normalized;
                parts.For(m.Palette).AddCylinder(foot, foot + axis * 0.62f, 0.03f, 10, true, 1f, ApartmentMaterials.PaletteUv(colors[i]));
                parts.Rod(m.Dark, foot + axis * 0.62f, tip, 0.006f, 6);
                parts.Rod(m.ChairWood, tip, tip + new Vector3(0.05f * (i == 0 ? -1f : 1f), -0.02f, 0f), 0.009f, 6);
            }
            var go = new GameObject(UmbrellaStandName);
            go.transform.SetParent(solids, false);
            go.transform.localPosition = p + Vector3.up * (h / 2f);
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.radius = r;
            capsule.height = h;
        }

        /// <summary>落地盆栽（陶盆和往上長的大葉子）。碰撞體是圓柱形（膠囊）。</summary>
        static void FloorPlant(ApartmentParts parts, CafeLathe lathe, RestaurantMaterials m, Transform solids, System.Random random, Vector3 p)
        {
            const float r = S.FloorPlantRadius, potHeight = 0.38f;
            lathe.Add(m.Pot, p, new[]
            {
                new Vector2(r * 0.72f, 0f), new Vector2(r * 0.98f, potHeight * 0.92f), new Vector2(r * 1.06f, potHeight * 0.93f), new Vector2(r * 1.06f, potHeight),
            }, 20, inside: true, capBottom: true);
            parts.Disc(m.Soil, p + Vector3.up * (potHeight - 0.025f), Vector3.up, r * 0.95f, 0.01f, 16);
            const int count = 11;
            for (int i = 0; i < count; i++)
            {
                float angle = i * 360f / count + (float)random.NextDouble() * 25f;
                // 葉子往外張開最多 14 度：葉尖離盆子中心 0.24 公尺以內，不會伸進可走範圍（盆栽周圍扣掉 0.35 公尺）
                float tilt = 4f + (float)random.NextDouble() * 10f;
                float height = Mathf.Lerp(0.45f, 0.85f, (float)random.NextDouble());
                Quaternion rot = Quaternion.Euler(0f, angle, 0f) * Quaternion.Euler(tilt, 0f, 0f);
                Vector3 at = p + Vector3.up * (potHeight - 0.03f) + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * 0.03f;
                parts.Box(m.Leaf, at + rot * new Vector3(0f, height * 0.3f, 0f), new Vector3(0.07f, height * 0.6f, 0.008f), rot);
                parts.Box(m.Leaf, at + rot * new Vector3(0f, height * 0.78f, 0f), new Vector3(0.045f, height * 0.36f, 0.007f), rot);
            }
            var go = new GameObject(PlantName);
            go.transform.SetParent(solids, false);
            go.transform.localPosition = p + Vector3.up * 0.25f;
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.radius = r;
            capsule.height = 0.5f;
        }
    }
}
