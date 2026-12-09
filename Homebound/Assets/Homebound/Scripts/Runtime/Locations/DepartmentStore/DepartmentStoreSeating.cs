using UnityEngine;
using Homebound.Runtime.Interactables;
using G = Homebound.Runtime.Locations.DepartmentStoreGoods;
using S = Homebound.Runtime.Locations.DepartmentStoreSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 座位和地上的大東西：書店角的兩張單人扶手椅（book_seat_heroine、book_seat_player）、中間的小圓邊桌、落地燈、底下的地毯；
    /// 書店角的長凳（兩格，沒有靠背）、主走道旁的長椅（四格，有靠背）；四盆落地的大盆栽。
    /// 座位都是 <see cref="SeatSpot"/>（座墊方塊：縮放是 寬 × 厚 × 深，forward 是面向），座面 0.46、座墊深 0.44（LOCATION.md 的合約）；
    /// 椅腳、底座都比座墊前緣往後縮。碰撞體：椅背、扶手、長椅的靠背、邊桌、落地燈、盆栽（Solids）；座墊是 SeatSpot 自己的碰撞體。
    /// </summary>
    public static class DepartmentStoreSeating
    {
        public static void Build(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, Transform seats, Transform solids, System.Random random)
        {
            foreach (S.Seat seat in S.Seats)
            {
                if (seat.Name == S.HeroineBookSeatName || seat.Name == S.PlayerBookSeatName) Armchair(parts, m, seats, solids, seat);
            }
            ReadingBench(parts, m, seats, solids);
            AisleBench(parts, m, seats, solids);
            SideTableAndLamp(parts, lathe, m, solids, random);
            foreach (S.RoundFootprint p in S.Plants) Plant(parts, lathe, m, solids, random, p);
        }

        static GameObject Cushion(Transform seats, S.Seat seat, Material material)
        {
            GameObject cushion = ApartmentParts.Object3D(seats, seat.Name, CarMeshes.Cube, seat.CushionCenter,
                new Vector3(seat.Width, S.SeatCushionThickness, S.SeatDepth), Quaternion.LookRotation(seat.Facing, Vector3.up), material);
            cushion.AddComponent<BoxCollider>();
            cushion.AddComponent<SeatSpot>().Configure(seat.StandOffset, seat.HipsBackOffset, seat.StandSideOffset);
            return cushion;
        }

        // ---- 單人扶手椅 ----

        /// <summary>
        /// 單人扶手椅（面向西）：四支往內縮的細木腳、座墊下的底座（比座墊前緣退 3 公分）、兩側的扶手（高 0.60）、往後仰的椅背和靠墊（到 0.84）。
        /// 座墊是 SeatSpot（物件名稱 book_seat_*）。
        /// </summary>
        static void Armchair(ApartmentParts parts, DepartmentStoreMaterials m, Transform seats, Transform solids, S.Seat seat)
        {
            Vector3 f = seat.Facing, right = seat.Right;
            Quaternion rot = Quaternion.LookRotation(f, Vector3.up);
            float front = S.ArmchairFrontX, back = S.ArmchairBackX;
            float cz = seat.Center.z;
            float seatBottom = S.SeatHeight - S.SeatCushionThickness;
            // 座墊下的底座：從座墊前緣往後 3 公分開始，一直到椅背
            var baseCenter = new Vector3((front + 0.05f + back) / 2f, (0.20f + seatBottom) / 2f, cz);
            parts.Box(m.Upholstery, baseCenter, new Vector3(back - front - 0.05f, seatBottom - 0.20f, S.ArmchairWidth - 0.04f));
            // 四支腳（往內縮：前腳在座墊前緣後面 7 公分）
            foreach (float sx in new[] { front + 0.09f, back - 0.06f })
                foreach (float sz in new[] { -1f, 1f })
                    parts.Rod(m.DarkWood, new Vector3(sx, 0f, cz + sz * (S.ArmchairWidth / 2f - 0.06f)), new Vector3(sx, 0.20f, cz + sz * (S.ArmchairWidth / 2f - 0.06f)), 0.018f, 10);
            // 扶手（兩側，從座墊前緣往後 2 公分到椅背）
            float armWidth = (S.ArmchairWidth - S.ArmchairSeatWidth) / 2f;
            foreach (float s in new[] { -1f, 1f })
            {
                var armCenter = new Vector3((front + 0.04f + back) / 2f, (0.20f + S.ArmchairArmTop) / 2f, cz + s * (S.ArmchairSeatWidth / 2f + armWidth / 2f));
                var armSize = new Vector3(back - front - 0.04f, S.ArmchairArmTop - 0.20f, armWidth);
                parts.Box(m.Upholstery, armCenter, armSize);
                parts.Box(m.Upholstery, armCenter + Vector3.up * (armSize.y / 2f), new Vector3(armSize.x, 0.03f, armWidth + 0.01f));
                ApartmentParts.Solid(solids, "扶手椅的扶手", armCenter, armSize);
            }
            // 椅背（往後仰 8 度）和靠墊
            const float tilt = 8f;
            Quaternion lean = rot * Quaternion.Euler(-tilt, 0f, 0f);
            float backHeight = S.ArmchairBackTop - 0.20f;
            var backBase = new Vector3(back - 0.09f, 0.20f, cz);
            parts.Box(m.Upholstery, backBase + lean * new Vector3(0f, backHeight / 2f, 0f), new Vector3(S.ArmchairWidth, backHeight, 0.16f), lean);
            parts.Box(m.Upholstery, backBase + lean * new Vector3(0f, (S.ArmchairBackTop - seatBottom) / 2f + seatBottom - 0.20f + 0.03f, 0.11f),
                new Vector3(S.ArmchairSeatWidth - 0.02f, S.ArmchairBackTop - seatBottom - 0.12f, 0.08f), lean);
            ApartmentParts.Solid(solids, "扶手椅的椅背", new Vector3(back - 0.10f, (S.SeatHeight + S.ArmchairBackTop) / 2f, cz), new Vector3(0.20f, S.ArmchairBackTop - S.SeatHeight, S.ArmchairWidth));
            Cushion(seats, seat, m.Upholstery);
        }

        // ---- 長凳、長椅 ----

        /// <summary>書店角的長凳（沒有靠背，兩格，面向北）：黑色的鐵腳（往內縮）、木頭的框、兩塊坐墊。</summary>
        static void ReadingBench(ApartmentParts parts, DepartmentStoreMaterials m, Transform seats, Transform solids)
        {
            S.Footprint f = S.ReadingBench;
            float seatBottom = S.SeatHeight - S.SeatCushionThickness;
            parts.Box(m.DarkWood, new Vector3(f.CenterX, seatBottom - 0.03f, f.CenterZ - 0.015f), new Vector3(f.SizeX - 0.04f, 0.06f, f.SizeZ - 0.05f));
            foreach (float x in new[] { f.XMin + 0.10f, f.XMax - 0.10f })
            {
                parts.Box(m.Black, new Vector3(x, (seatBottom - 0.06f) / 2f, f.CenterZ - 0.03f), new Vector3(0.04f, seatBottom - 0.06f, f.SizeZ - 0.14f));
                parts.Box(m.Black, new Vector3(x, 0.01f, f.CenterZ - 0.03f), new Vector3(0.05f, 0.02f, f.SizeZ - 0.10f));
            }
            foreach (S.Seat seat in S.Seats)
                if (seat.Name == S.SeatObjectName && f.DistanceTo(seat.Center) < 1e-3f) Cushion(seats, seat, m.ReadingSeat);
        }

        /// <summary>主走道旁的長椅（四格、有靠背、面向主走道）：黑色的鐵框和腳（往內縮）、四塊坐墊、木條的靠背。</summary>
        static void AisleBench(ApartmentParts parts, DepartmentStoreMaterials m, Transform seats, Transform solids)
        {
            S.Footprint f = S.AisleBench;
            float seatBottom = S.SeatHeight - S.SeatCushionThickness;
            float backX0 = f.XMin + S.SeatDepth;
            parts.Box(m.Black, new Vector3((f.XMin + 0.05f + backX0) / 2f, seatBottom - 0.02f, f.CenterZ), new Vector3(backX0 - f.XMin - 0.05f, 0.04f, f.SizeZ - 0.02f));
            foreach (float z in new[] { f.ZMin + 0.08f, f.CenterZ, f.ZMax - 0.08f })
            {
                parts.Box(m.Black, new Vector3(f.XMin + 0.12f, (seatBottom - 0.04f) / 2f, z), new Vector3(0.04f, seatBottom - 0.04f, 0.04f));
                parts.Box(m.Black, new Vector3(f.XMax - 0.06f, f.Height / 2f, z), new Vector3(0.04f, f.Height, 0.04f));
            }
            // 靠背：兩條橫的木板（往後仰一點）
            foreach (float y in new[] { 0.60f, 0.74f })
                parts.Box(m.LightWood, new Vector3(f.XMax - 0.08f, y, f.CenterZ), new Vector3(0.025f, 0.10f, f.SizeZ - 0.04f), Quaternion.Euler(0f, 0f, 6f));
            ApartmentParts.Solid(solids, "長椅的靠背", new Vector3((backX0 + f.XMax) / 2f, (S.SeatHeight + f.Height) / 2f, f.CenterZ), new Vector3(f.XMax - backX0, f.Height - S.SeatHeight, f.SizeZ));
            foreach (S.Seat seat in S.Seats)
                if (seat.Name == S.SeatObjectName && f.DistanceTo(seat.Center) < 1e-3f) Cushion(seats, seat, m.BenchSeat);
        }

        // ---- 邊桌、落地燈、地毯 ----

        static void SideTableAndLamp(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, Transform solids, System.Random random)
        {
            // 地毯：兩張扶手椅和邊桌底下
            float cz = (S.PlayerArmchairZ + S.HeroineArmchairZ) / 2f;
            parts.Box(m.Rug, new Vector3(9.05f, 0.004f, cz), new Vector3(1.70f, 0.008f, 2.30f));
            // 邊桌（圓形，胡桃木）：桌面上一疊書和一盆小盆栽
            S.RoundFootprint t = S.SideTable;
            parts.Rod(m.DarkWood, t.Center, t.Center + Vector3.up * 0.02f, 0.16f, 20);
            parts.Rod(m.DarkWood, t.Center, t.Center + Vector3.up * (t.Height - 0.03f), 0.025f, 12);
            parts.Rod(m.DarkWood, t.Center + Vector3.up * (t.Height - 0.03f), t.Center + Vector3.up * t.Height, t.Radius, 28);
            G.BookFlat(parts, m, t.Center + new Vector3(-0.04f, t.Height, 0.03f), 75f, 0.128f, 0.188f, 0.022f, 3);
            G.BookFlat(parts, m, t.Center + new Vector3(-0.04f, t.Height + 0.022f, 0.03f), 82f, 0.105f, 0.148f, 0.014f, 9);
            G.SmallPlant(parts, lathe, m, t.Center + new Vector3(0.08f, t.Height, -0.07f), G.White, random);
            Round(solids, t);
            // 落地燈（黃銅的燈桿、亞麻的燈罩，燈罩裡發光；即時燈在 DepartmentStoreLighting）
            S.RoundFootprint l = S.FloorLamp;
            parts.Rod(m.Brass, l.Center, l.Center + Vector3.up * 0.025f, l.Radius, 20);
            parts.Rod(m.Brass, l.Center, l.Center + Vector3.up * 1.36f, 0.012f, 10);
            lathe.Add(m.LampShade, l.Center + Vector3.up * 1.30f, new[] { new Vector2(0.20f, 0f), new Vector2(0.17f, 0.18f), new Vector2(0.15f, 0.25f) }, 24, inside: true);
            Round(solids, l);
        }

        /// <summary>圓形東西的碰撞體：圓柱形（膠囊，高度至少是直徑）。</summary>
        static void Round(Transform solids, S.RoundFootprint r)
        {
            var go = new GameObject(r.Name);
            go.transform.SetParent(solids, false);
            float h = Mathf.Max(r.Height, 2f * r.Radius + 0.01f);
            go.transform.localPosition = r.Center + Vector3.up * (h / 2f);
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.radius = r.Radius;
            capsule.height = h;
        }

        // ---- 落地的大盆栽 ----

        /// <summary>
        /// 落地的大盆栽：白色的陶盆（上寬下窄）、土、一根褐色的主幹、大片的葉子往上長（像琴葉榕）。
        /// 葉子離盆子中心最多 盆的半徑 + 0.10 公尺：不會伸進可走範圍（盆栽周圍扣掉 半徑 + 0.15）。
        /// </summary>
        static void Plant(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, Transform solids, System.Random random, S.RoundFootprint p)
        {
            float r = p.Radius;
            float potHeight = 0.46f;
            Vector3 c = p.Center;
            lathe.Add(m.Pot, c, new[] { new Vector2(r * 0.74f, 0f), new Vector2(r * 0.97f, potHeight * 0.94f), new Vector2(r, potHeight) }, 24, inside: true, capBottom: true);
            parts.Disc(m.Soil, c + Vector3.up * (potHeight - 0.03f), Vector3.up, r * 0.94f, 0.01f, 18);
            Vector3 trunkTop = c + Vector3.up * (p.Height - 0.25f);
            parts.Rod(m.DarkWood, c + Vector3.up * (potHeight - 0.03f), trunkTop, 0.018f, 8);
            float reach = r + 0.10f;
            int leaves = 22;
            for (int i = 0; i < leaves; i++)
            {
                float t = (float)i / leaves;
                float y = Mathf.Lerp(potHeight + 0.15f, p.Height - 0.08f, t);
                float angle = i * 137.5f;
                // 葉子的根部離中心最多 reach − 0.20，葉子本身往外最多再 0.13、左右各 0.08：整片葉子在 半徑 + 0.11 以內
                float outward = Mathf.Min(reach - 0.20f, 0.06f + 0.16f * Mathf.Sin(t * Mathf.PI));
                Quaternion yaw = Quaternion.Euler(0f, angle, 0f);
                Vector3 at = new Vector3(c.x, y, c.z) + yaw * Vector3.forward * outward;
                Quaternion rot = yaw * Quaternion.Euler(25f + 15f * (float)random.NextDouble(), 0f, 0f);
                float size = 0.15f + 0.07f * (float)random.NextDouble();
                parts.Box(m.Leaf, at + rot * new Vector3(0f, size * 0.45f, 0f), new Vector3(size * 0.72f, size, 0.006f), rot);
                parts.Rod(m.DarkWood, new Vector3(c.x, y - 0.04f, c.z), at, 0.005f, 5);
            }
            Round(solids, new S.RoundFootprint(p.Name, c, r, 0.5f));
        }
    }
}
