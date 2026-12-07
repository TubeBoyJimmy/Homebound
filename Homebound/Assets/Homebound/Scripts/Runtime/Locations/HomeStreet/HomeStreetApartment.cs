using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 住處的公寓大樓（E7 那塊地，尺寸見 <see cref="HomeStreetSpec"/> 的 Apartment 開頭的常數）：鋼筋混凝土、8 層、有電梯的中高層公寓
    /// （日本的「マンション」）。虛構的建築：沒有館名、沒有文字、沒有任何品牌或標誌。
    /// <list type="bullet">
    /// <item>外觀：磁磚外牆、1 樓是深色石材；臨路的西邊那一跨是樓梯和電梯（樓梯間的窗每層都亮著燈，
    /// 從車站那一端看過來是一條直的亮光），東邊兩跨是住戶：南面每層兩個陽台（鋁製直格扶手、隔板、冷氣室外機），
    /// 北面是共用走廊（扶手牆、每戶門口上方的燈）；屋頂有女兒牆和塔屋。陽台的做法和他家從屋裡看到的一樣（直格扶手、隔板）。</item>
    /// <item>1 樓玄關（朝路）：遮雨棚（下面有燈）、玻璃自動門和兩側的固定玻璃、亮著燈的門廳（看得到電梯門和集合信箱）、
    /// 對講機面板（沒有文字）；門前的步道兩側是植栽和腳邊的小燈。</item>
    /// <item>住戶的窗約一半亮著（晚上 8 點前後）；樓梯間、電梯廳、走廊的燈一直亮著。窗戶都是發光材質，不是燈；
    /// 玄關前的暖色點光源沿用原本公寓入口那一盞（<see cref="HomeStreetLighting"/>），即時燈的數量不變。</item>
    /// <item>北邊的空地是自行車停放處（有屋頂）。</item>
    /// </list>
    /// 大樓的面都和世界座標的軸對齊，所以直接用世界座標畫（<see cref="HomeStreetHouses.LotDraw"/> 的框架是單位矩陣）。
    /// 每一扇窗都記在 <see cref="HomeStreetContext.ApartmentWindows"/>，測試用來確認從 start 看得到亮著的窗。
    /// </summary>
    public static class HomeStreetApartment
    {
        /// <summary>陽台、走廊、屋頂樓板的厚度（推估）。</summary>
        const float Slab = 0.2f;
        /// <summary>東端的袖壁（陽台、走廊兩側的牆）厚度。</summary>
        const float Fin = 0.2f;

        // 世界座標的範圍（見 HomeStreetSpec）
        const float Fx = HomeStreetSpec.ApartmentFrontX;
        const float Bx = HomeStreetSpec.ApartmentBackX;
        const float Cx = HomeStreetSpec.ApartmentCoreBackX;
        const float Z0 = HomeStreetSpec.ApartmentZMin;
        const float Z1 = HomeStreetSpec.ApartmentZMax;
        const float Uz0 = HomeStreetSpec.ApartmentUnitsZMin;
        const float Uz1 = HomeStreetSpec.ApartmentUnitsZMax;
        /// <summary>陽台、走廊東端（袖壁的內側）。</summary>
        const float Ex = Bx - Fin;
        /// <summary>塔屋（屋頂上的樓梯間、電梯機房）的南牆。</summary>
        const float PenthouseZ = 30.4f;
        /// <summary>南面樓梯間的窗的中心 x（靠路那一側：從 start 看過去，這一段最不會被路邊的屋頂擋住）。</summary>
        const float StairWindowX = 6.4f;

        static float FloorY(int floor) => HomeStreetSpec.ApartmentFloorY(floor);

        public static void Build(HomeStreetContext c, HomeStreetSpec.Lot lot, System.Random r)
        {
            var w = new HomeStreetHouses.LotDraw(c, Matrix4x4.identity);
            Body(c, w);
            SouthFace(c, w, r);
            WestFace(c, w);
            NorthFace(c, w, r);
            EastFace(c, w, r);
            Entrance(c, w);
            Lobby(c, w);
            Grounds(c, w, lot);
            // 引込線接在西面北端、2 樓樓板的高度
            c.ServicePoints[lot.Name] = new Vector3(Fx - 0.02f, 4.3f, 34.9f);
        }

        // ---- 本體、屋頂 ----

        static void Body(HomeStreetContext c, HomeStreetHouses.LotDraw w)
        {
            HomeStreetMaterials m = c.M;
            float second = FloorY(2);
            float roof = HomeStreetSpec.ApartmentRoofY;
            float roofBottom = roof - Slab;

            // 西邊那一跨：1 樓（門廳的南北兩側；門廳本身見 Lobby）是深色石材，2 樓以上是磁磚
            w.Box(m.ApartmentBase, Fx, Cx, 0f, second, Z0, HomeStreetSpec.ApartmentLobbyZMin, bottom: false);
            w.Box(m.ApartmentBase, Fx, Cx, 0f, second, HomeStreetSpec.ApartmentLobbyZMax, Z1, bottom: false);
            w.Box(m.ApartmentTile, Fx, Cx, second, roofBottom, Z0, Z1, bottom: false);
            // 住戶那兩跨（不含陽台、走廊）
            w.Box(m.ApartmentBase, Cx, Bx, 0f, second, Uz0, Uz1, bottom: false);
            w.Box(m.ApartmentTile, Cx, Bx, second, roofBottom, Uz0, Uz1, bottom: false);
            // 東端的袖壁（陽台、走廊兩側），1 樓也是石材
            foreach ((float a, float b) in new[] { (Z0, Uz0), (Uz1, Z1) })
            {
                w.Box(m.ApartmentBase, Ex, Bx, 0f, second, a, b, bottom: false);
                w.Box(m.ApartmentTile, Ex, Bx, second, roofBottom, a, b, bottom: false);
            }

            // 屋頂樓板（蓋住最上層的陽台、走廊）、女兒牆（塔屋那一段不做）
            w.Box(m.ApartmentPaint, Fx, Bx, roofBottom, roof, Z0, Z1);
            float top = roof + HomeStreetSpec.ApartmentParapetHeight;
            const float t = 0.15f;
            w.Box(m.ApartmentPaint, Fx, Bx, roof, top, Z0, Z0 + t, bottom: false);
            w.Box(m.ApartmentPaint, Cx, Bx, roof, top, Z1 - t, Z1, bottom: false);
            w.Box(m.ApartmentPaint, Fx, Fx + t, roof, top, Z0 + t, PenthouseZ, bottom: false);
            w.Box(m.ApartmentPaint, Bx - t, Bx, roof, top, Z0 + t, Z1 - t, bottom: false);
            // 塔屋：樓梯間和電梯機房，在西邊那一跨的北半邊
            float penthouseTop = roof + HomeStreetSpec.ApartmentPenthouseHeight;
            w.Box(m.ApartmentTile, Fx, Cx, roof, penthouseTop, PenthouseZ, Z1, bottom: false);
            w.Box(m.ApartmentPaint, Fx - 0.05f, Cx + 0.05f, penthouseTop, penthouseTop + 0.18f, PenthouseZ - 0.05f, Z1 + 0.05f);

            // 西邊那一跨的南面、西面：每層樓板的位置一條淺色的帶子（看得出 8 層）
            for (int n = 2; n <= HomeStreetSpec.ApartmentFloors; n++)
            {
                float y = FloorY(n);
                w.Box(m.ApartmentPaint, Fx - 0.04f, Cx, y - 0.12f, y + 0.12f, Z0 - 0.04f, Z0);
                w.Box(m.ApartmentPaint, Fx - 0.04f, Fx, y - 0.12f, y + 0.12f, Z0, Z1);
            }

            w.Collider("Apartment", Fx, Cx, 0f, top, Z0, Z1);
            w.Collider("Apartment", Cx, Bx, 0f, top, Z0, Z1);
            w.Collider("ApartmentPenthouse", Fx, Cx, roof, penthouseTop + 0.18f, PenthouseZ, Z1);
        }

        // ---- 南面（朝車站：樓梯間的窗、住戶的陽台） ----

        static void SouthFace(HomeStreetContext c, HomeStreetHouses.LotDraw w, System.Random r)
        {
            HomeStreetMaterials m = c.M;
            // 樓梯間：每層一扇亮著的直長窗（靠路的那一側，從 start 看得到）
            for (int n = 1; n <= HomeStreetSpec.ApartmentFloors; n++)
                Window(c, w, n, new Vector3(StairWindowX, FloorY(n) + 1.6f, Z0), Vector3.back, 1.3f, 1.7f, HomeStreetWindowLook.Frosted);

            // 1 樓的住戶：落地窗、前面一排矮樹籬
            for (int u = 0; u < 2; u++)
                Window(c, w, 1, new Vector3(UnitCenter(u) - 0.4f, FloorY(1) + 1.0f, Uz0), Vector3.back, 1.65f, 2.0f, UnitLook(r));
            w.Box(m.Hedge, Cx + 0.05f, Ex - 0.05f, 0f, 0.9f, Z0 + 0.05f, Z0 + 0.5f, bottom: false);

            // 2 樓以上：陽台。做法和他家（5 樓）從屋裡看到的陽台一樣（HisRoomLocation.BuildBalcony）：
            // 樓板邊緣一道 15 公分的立起，上面是高 1.1 公尺的鋁製直格扶手（格子間距 11 公分），兩戶之間是隔板，
            // 冷氣室外機在落地窗的右手邊（從屋裡往外看），落地窗往右偏 0.4 公尺。
            HomeStreetMeshBuilder bars = c.Mesh(m.AluminumSilver, new Vector3(Cx, 10f, Z0));
            float railZ = Z0 + 0.08f;
            for (int n = 2; n <= HomeStreetSpec.ApartmentFloors; n++)
            {
                float y = FloorY(n);
                float railTop = y + HisRoomSpec.RailingHeight;
                w.Box(m.ApartmentPaint, Cx, Ex, y - Slab, y, Z0, Uz0);
                w.Box(m.ApartmentPaint, Cx, Ex, y, y + 0.15f, Z0, Z0 + 0.15f, bottom: false);
                w.Box(m.AluminumSilver, Cx, Ex, railTop - 0.04f, railTop, railZ - 0.035f, railZ + 0.035f);
                w.Box(m.AluminumSilver, Cx, Ex, y + 0.15f, y + 0.18f, railZ - 0.02f, railZ + 0.02f);
                // 直格（只有朝外的一面：從路上看得到，三角形少）
                for (float x = Cx + 0.06f; x < Ex - 0.03f; x += 0.11f)
                    bars.AddPolygon(new Vector3(x - 0.0125f, y + 0.18f, railZ), new Vector3(x - 0.0125f, railTop - 0.04f, railZ),
                        new Vector3(x + 0.0125f, railTop - 0.04f, railZ), new Vector3(x + 0.0125f, y + 0.18f, railZ));
                // 兩戶之間的隔板
                float split = Cx + HomeStreetSpec.ApartmentUnitWidth;
                w.Box(m.TrimLight, split - 0.01f, split + 0.01f, y, y + 1.85f, Z0 + 0.15f, Uz0);
                for (int u = 0; u < 2; u++)
                {
                    float ux = UnitCenter(u);
                    Window(c, w, n, new Vector3(ux - 0.4f, y + 1.0f, Uz0), Vector3.back, 1.65f, 2.0f, UnitLook(r));
                    // 冷氣室外機（靠牆）
                    float ax = ux - 1.06f;
                    w.Box(m.AcUnit, ax - 0.36f, ax + 0.36f, y, y + 0.55f, Uz0 - 0.3f, Uz0 - 0.02f);
                    c.Mesh(m.Dark, new Vector3(ax, y, Uz0)).AddDisc(new Vector3(ax + 0.08f, y + 0.28f, Uz0 - 0.305f), Vector3.back, 0.18f, 12);
                }
            }
        }

        /// <summary>第 u 戶（0 = 靠路那一戶）的中心 x。</summary>
        static float UnitCenter(int u) => Cx + (u + 0.5f) * HomeStreetSpec.ApartmentUnitWidth;

        // ---- 西面（臨路：樓梯間、電梯廳的窗；1 樓的玄關見 Entrance） ----

        static void WestFace(HomeStreetContext c, HomeStreetHouses.LotDraw w)
        {
            for (int n = 1; n <= HomeStreetSpec.ApartmentFloors; n++)
            {
                float y = FloorY(n);
                if (n < 2) continue; // 1 樓是玄關、門廳，窗戶見 Entrance
                // 樓梯間（南端，和南面的窗在同一個角落）、電梯廳（北端）
                Window(c, w, n, new Vector3(Fx, y + 1.6f, 25.5f), Vector3.left, 1.0f, 1.7f, HomeStreetWindowLook.Frosted);
                Window(c, w, n, new Vector3(Fx, y + 1.6f, 33.3f), Vector3.left, 1.6f, 1.3f, HomeStreetWindowLook.Frosted);
            }
        }

        // ---- 北面（共用走廊：扶手牆、住戶的門、走廊的燈） ----

        static void NorthFace(HomeStreetContext c, HomeStreetHouses.LotDraw w, System.Random r)
        {
            HomeStreetMaterials m = c.M;
            for (int n = 1; n <= HomeStreetSpec.ApartmentFloors; n++)
            {
                float y = FloorY(n);
                float ceiling = FloorY(n + 1) - Slab; // 上一層樓板（或屋頂樓板）的底面
                // 走廊的天花板被燈照亮的那一片（發光材質，從北邊看是一層一層亮著的走廊）
                c.Mesh(m.LobbyWall, new Vector3(Cx, ceiling, Uz1)).AddPolygon(new Vector3(Cx, ceiling - 0.005f, Uz1), new Vector3(Ex, ceiling - 0.005f, Uz1),
                    new Vector3(Ex, ceiling - 0.005f, Z1 - 0.15f), new Vector3(Cx, ceiling - 0.005f, Z1 - 0.15f));
                if (n >= 2)
                {
                    w.Box(m.ApartmentPaint, Cx, Ex, y - Slab, y, Uz1, Z1);
                    w.Box(m.ApartmentPaint, Cx, Ex, y, y + 1.15f, Z1 - 0.15f, Z1, bottom: false);
                    // 西邊那一跨（電梯廳）朝北的窗
                    Window(c, w, n, new Vector3(7.2f, y + 1.6f, Z1), Vector3.forward, 1.6f, 1.2f, HomeStreetWindowLook.Frosted);
                }
                for (int u = 0; u < 2; u++)
                {
                    float ux0 = Cx + u * HomeStreetSpec.ApartmentUnitWidth;
                    float doorX = ux0 + 0.75f;
                    w.Box(m.ApartmentDoor, doorX - 0.42f, doorX + 0.42f, y, y + 2.0f, Uz1 - 0.02f, Uz1 + 0.03f);
                    w.Box(m.CorridorLight, doorX - 0.13f, doorX + 0.13f, ceiling - 0.05f, ceiling, Uz1 + 0.45f, Uz1 + 0.75f);
                    // 廚房的小窗（毛玻璃，亮或暗）和電錶箱
                    HomeStreetWindowLook kitchen = r.NextDouble() < 0.5 ? HomeStreetWindowLook.Frosted : HomeStreetWindowLook.Dark;
                    Window(c, w, n, new Vector3(ux0 + 2.1f, y + 1.6f, Uz1), Vector3.forward, 0.9f, 0.8f, kitchen);
                    w.Box(m.TrimLight, ux0 + 2.75f, ux0 + 3.0f, y + 1.25f, y + 1.8f, Uz1, Uz1 + 0.1f);
                }
            }
            // 1 樓的後門（往北邊的自行車停放處）和門上的燈
            w.Box(m.ApartmentDoor, 6.0f, 6.9f, 0f, 2.05f, Z1 - 0.02f, Z1 + 0.03f);
            w.Box(m.CorridorLight, 6.3f, 6.6f, 2.3f, 2.4f, Z1, Z1 + 0.1f);
        }

        // ---- 東面（住戶的側窗） ----

        static void EastFace(HomeStreetContext c, HomeStreetHouses.LotDraw w, System.Random r)
        {
            float z = (Uz0 + Uz1) / 2f;
            for (int n = 1; n <= HomeStreetSpec.ApartmentFloors; n++)
                Window(c, w, n, new Vector3(Bx, FloorY(n) + 1.45f, z), Vector3.right, 1.2f, 1.1f, UnitLook(r));
        }

        // ---- 玄關（西面 1 樓） ----

        static void Entrance(HomeStreetContext c, HomeStreetHouses.LotDraw w)
        {
            HomeStreetMaterials m = c.M;
            const float g0 = HomeStreetSpec.ApartmentEntranceZMin, g1 = HomeStreetSpec.ApartmentEntranceZMax;
            const float doorZ = HomeStreetSpec.ApartmentDoorCenterZ;
            const float half = HomeStreetSpec.ApartmentDoorWidth / 2f;
            const float doorTop = HomeStreetSpec.ApartmentDoorHeight;
            const float glassTop = HomeStreetSpec.ApartmentGlassTop;
            float second = FloorY(2);
            const float wall = 0.25f;

            // 玻璃面兩側的牆和上面的牆（石材）
            w.Box(m.ApartmentBase, Fx, Fx + wall, 0f, second, HomeStreetSpec.ApartmentLobbyZMin, g0, bottom: false);
            w.Box(m.ApartmentBase, Fx, Fx + wall, 0f, second, g1, HomeStreetSpec.ApartmentLobbyZMax, bottom: false);
            w.Box(m.ApartmentBase, Fx, Fx + wall, glassTop, second, g0, g1);

            // 玻璃（只有朝外的一面）：自動門、兩側的固定玻璃、門上的欄間
            float gx = Fx + 0.1f;
            c.Mesh(m.StoreGlass, new Vector3(gx, 1f, doorZ)).AddPolygon(new Vector3(gx, 0.06f, g1), new Vector3(gx, glassTop, g1),
                new Vector3(gx, glassTop, g0), new Vector3(gx, 0.06f, g0));
            // 鋁框：上框、門的上框、兩側、門和固定玻璃之間的直框、兩扇門中間的門框、門的下框
            float f0 = Fx + 0.06f, f1 = Fx + 0.14f;
            w.Box(m.AluminumDark, f0, f1, glassTop - 0.05f, glassTop, g0, g1);
            w.Box(m.AluminumDark, f0, f1, doorTop, doorTop + 0.06f, g0, g1);
            foreach (float z in new[] { g0 + 0.03f, doorZ - half, doorZ, doorZ + half, g1 - 0.03f })
                w.Box(m.AluminumDark, f0, f1, 0.06f, glassTop, z - 0.03f, z + 0.03f, bottom: false);
            w.Box(m.AluminumDark, f0, f1, 0.06f, 0.14f, doorZ - half, doorZ + half);
            // 門檻（不鏽鋼）、門上的感應器
            w.Box(m.AluminumSilver, Fx - 0.06f, Fx + 0.26f, 0f, 0.065f, g0, g1, bottom: false);
            w.Box(m.TrimDark, Fx - 0.07f, Fx, glassTop + 0.03f, glassTop + 0.11f, doorZ - 0.15f, doorZ + 0.15f);

            // 遮雨棚（下面三盞嵌燈）
            float bottom = HomeStreetSpec.ApartmentCanopyBottom;
            float out0 = Fx - HomeStreetSpec.ApartmentCanopyDepth;
            w.Box(m.ApartmentPaint, out0, Fx, bottom, bottom + 0.25f, g0 - 0.6f, g1 + 0.6f);
            foreach (float z in new[] { doorZ - 1.2f, doorZ, doorZ + 1.2f })
                w.Box(m.CorridorLight, out0 + 0.9f, out0 + 1.15f, bottom - 0.02f, bottom, z - 0.12f, z + 0.12f);

            // 對講機面板（玻璃面北邊的牆上，沒有文字）：深色的面板、亮著的小螢幕、按鍵
            const float pz = 31.75f;
            w.Box(m.TrimDark, Fx - 0.04f, Fx, 1.05f, 1.6f, pz - 0.15f, pz + 0.15f);
            w.Box(m.GardenLight, Fx - 0.046f, Fx - 0.04f, 1.38f, 1.5f, pz - 0.08f, pz + 0.08f);
            w.Box(m.Chrome, Fx - 0.046f, Fx - 0.04f, 1.12f, 1.32f, pz - 0.07f, pz + 0.07f);

            // 門前的步道（磁磚）
            w.Box(m.Concrete, HomeStreetSpec.RoadHalfWidth, Fx, 0f, 0.03f, g0, g1, bottom: false);
        }

        // ---- 1 樓門廳（玻璃後面，亮著燈） ----

        static void Lobby(HomeStreetContext c, HomeStreetHouses.LotDraw w)
        {
            HomeStreetMaterials m = c.M;
            const float l0 = HomeStreetSpec.ApartmentLobbyZMin, l1 = HomeStreetSpec.ApartmentLobbyZMax;
            const float ceiling = HomeStreetSpec.ApartmentLobbyCeiling;
            float second = FloorY(2);
            const float inner = Fx + 0.25f;

            // 地板（石材）、牆和天花板（亮著燈的室內：發光材質）
            w.Box(m.ApartmentBase, Fx + 0.12f, Cx - 0.1f, 0f, 0.06f, l0 + 0.1f, l1 - 0.1f, bottom: false);
            w.Box(m.LobbyWall, inner, Cx, 0.06f, ceiling, l0, l0 + 0.1f);
            w.Box(m.LobbyWall, inner, Cx, 0.06f, ceiling, l1 - 0.1f, l1);
            w.Box(m.LobbyWall, Cx - 0.1f, Cx, 0.06f, ceiling, l0 + 0.1f, l1 - 0.1f);
            w.Box(m.LobbyWall, inner, Cx, ceiling, second, l0, l1);
            foreach (float x in new[] { 6.4f, 8.2f })
                foreach (float z in new[] { 28.4f, 31.2f })
                    w.Box(m.CorridorLight, x - 0.09f, x + 0.09f, ceiling - 0.02f, ceiling, z - 0.09f, z + 0.09f);

            // 電梯（北牆）：門框、門、門上的燈、叫車按鈕
            const float ez = l1 - 0.1f;
            w.Box(m.AluminumDark, 7.35f, 8.45f, 0.06f, 2.2f, ez - 0.03f, ez);
            w.Box(m.AluminumSilver, 7.5f, 8.3f, 0.06f, 2.06f, ez - 0.05f, ez - 0.03f);
            w.Box(m.TrimDark, 7.895f, 7.905f, 0.06f, 2.06f, ez - 0.055f, ez - 0.05f);
            w.Box(m.CorridorLight, 7.75f, 8.05f, 2.28f, 2.34f, ez - 0.03f, ez);
            w.Box(m.AluminumSilver, 8.6f, 8.7f, 1.0f, 1.25f, ez - 0.03f, ez);
            w.Box(m.PorchLight, 8.63f, 8.67f, 1.1f, 1.15f, ez - 0.035f, ez - 0.03f);

            // 集合信箱（裡面的牆，從自動門看得到）：一整片，門縫畫成深色的線（4 × 4 戶）
            const float mx = Cx - 0.1f;
            const float mz0 = 30.3f, mz1 = 31.9f, my0 = 0.55f, my1 = 1.75f;
            w.Box(m.AluminumSilver, mx - 0.35f, mx, my0, my1, mz0, mz1);
            for (int i = 1; i < 4; i++)
            {
                float z = mz0 + (mz1 - mz0) * i / 4f;
                float y = my0 + (my1 - my0) * i / 4f;
                w.Box(m.TrimDark, mx - 0.36f, mx - 0.35f, my0, my1, z - 0.006f, z + 0.006f);
                w.Box(m.TrimDark, mx - 0.36f, mx - 0.35f, y - 0.006f, y + 0.006f, mz0, mz1);
            }

            // 角落的盆栽
            var pot = new Vector3(8.85f, 0.06f, 27.95f);
            c.Mesh(m.TrimDark, pot).AddCylinder(pot, pot + Vector3.up * 0.45f, 0.16f, 0.2f, 10);
            c.Mesh(m.Foliage, pot).AddBlob(pot + Vector3.up * 0.95f, new Vector3(0.36f, 0.55f, 0.36f), 0.3f, 7, 10, 6);
        }

        // ---- 地塊：臨路的矮牆和樹籬、步道兩側的植栽和腳邊的燈、北邊的自行車停放處、界牆 ----

        static void Grounds(HomeStreetContext c, HomeStreetHouses.LotDraw w, HomeStreetSpec.Lot lot)
        {
            HomeStreetMaterials m = c.M;
            const float g0 = HomeStreetSpec.ApartmentEntranceZMin, g1 = HomeStreetSpec.ApartmentEntranceZMax;
            const float road = HomeStreetSpec.RoadHalfWidth;
            Rect footprint = lot.Footprint;

            // 臨路：石材的矮牆＋後面的樹籬（步道的地方斷開）
            foreach ((float a, float b) in new[] { (footprint.yMin + 0.06f, g0), (g1, footprint.yMax - 0.13f) })
            {
                w.Box(m.ApartmentBase, road, road + 0.22f, 0f, 0.45f, a, b, bottom: false);
                w.Box(m.WallCap, road - 0.01f, road + 0.23f, 0.45f, 0.5f, a, b);
                w.Box(m.Hedge, road + 0.24f, road + 0.7f, 0f, 0.95f, a + 0.05f, b - 0.05f, bottom: false);
                w.Collider("Hedge_" + lot.Name, road, road + 0.7f, 0f, 0.95f, a, b);
            }

            // 步道兩側的植栽（矮牆、樹籬），朝步道的那一面有腳邊的小燈
            foreach ((float a, float b, float face) in new[] { (27.4f, 28.0f, 28.0f), (31.6f, 32.2f, 31.6f) })
            {
                w.Box(m.ApartmentBase, road + 0.7f, Fx - 0.2f, 0f, 0.4f, a, b, bottom: false);
                w.Box(m.Hedge, road + 0.75f, Fx - 0.25f, 0.4f, 0.75f, a + 0.05f, b - 0.05f, bottom: false);
                w.Collider("Planter_" + lot.Name, road + 0.7f, Fx - 0.2f, 0f, 0.75f, a, b);
                float dz = face > (g0 + g1) / 2f ? -0.006f : 0.006f;
                foreach (float x in new[] { 3.7f, 4.4f })
                    w.Box(m.GardenLight, x - 0.06f, x + 0.06f, 0.16f, 0.24f, Mathf.Min(face, face + dz), Mathf.Max(face, face + dz));
            }

            // 前院的灌木（步道的南北兩側，離步道和路都有一段距離）
            var random = new System.Random(c.Seed * 13 + 7);
            foreach (Vector3 at in new[] { new Vector3(3.9f, 0f, 23.6f), new Vector3(4.1f, 0f, 25.9f), new Vector3(3.9f, 0f, 33.6f), new Vector3(4.0f, 0f, 36.4f) })
                HomeStreetHouses.Shrub(w, at, 0.5f, random);

            // 北邊：自行車停放處（水泥地、鋼骨的柱子、半透明的屋頂）
            const float s0 = 9.0f, s1 = 13.2f, sz0 = 39.4f, sz1 = 42.2f, height = 2.1f;
            w.Box(m.Concrete, 8.6f, 13.6f, 0f, 0.012f, sz0 - 0.4f, sz1 + 0.3f, bottom: false);
            foreach (float x in new[] { s0 + 0.05f, s1 - 0.05f })
                foreach (float z in new[] { sz0 + 0.05f, sz1 - 0.05f })
                    w.Box(m.SteelDark, x - 0.04f, x + 0.04f, 0f, height, z - 0.04f, z + 0.04f, bottom: false);
            w.Box(m.SteelDark, s0, s1, height - 0.08f, height, sz0, sz0 + 0.1f);
            w.Box(m.SteelDark, s0, s1, height - 0.08f, height, sz1 - 0.1f, sz1);
            w.Box(m.ShelterRoof, s0 - 0.1f, s1 + 0.1f, height, height + 0.02f, sz0 - 0.1f, sz1 + 0.1f);
            for (int i = 0; i < 4; i++)
            {
                var at = new Vector3(s0 + 0.55f + i * 0.72f, 0f, (sz0 + sz1) / 2f);
                HomeStreetProps.Bicycle(c, at, i % 2 == 0 ? 0f : 4f, m.BikeFrames[(i + 2) % m.BikeFrames.Length]);
            }
            w.Collider("BicycleShelter", s0, s1, 0f, height, sz0, sz1);

            // 北邊（轉彎後那條路）的界牆
            HomeStreetHouses.SideWalls(new HomeStreetHouses.LotDraw(c, lot.Frame), lot, 0);
        }

        // ---- 窗 ----

        /// <summary>畫一扇窗（貼在牆面上，沒有窗台），並記下來。</summary>
        static void Window(HomeStreetContext c, HomeStreetHouses.LotDraw w, int floor, Vector3 center, Vector3 outward, float width, float height,
            HomeStreetWindowLook look)
        {
            w.Window(center, outward, width, height, look, null);
            c.ApartmentWindows.Add(new HomeStreetWindow(center + outward * 0.012f, outward, width, height, floor, HomeStreetAtlas.IsLit(look)));
        }

        /// <summary>住戶的窗（晚上 8 點前後）：約 55% 亮著燈；公寓的落地窗不裝防雨板。</summary>
        static HomeStreetWindowLook UnitLook(System.Random r)
        {
            double x = r.NextDouble();
            if (x < 0.22) return HomeStreetWindowLook.WarmCurtain;
            if (x < 0.38) return HomeStreetWindowLook.CoolOpen;
            if (x < 0.48) return HomeStreetWindowLook.WarmBlinds;
            if (x < 0.55) return HomeStreetWindowLook.TvGlow;
            if (x < 0.78) return HomeStreetWindowLook.Dark;
            return HomeStreetWindowLook.DarkCurtain;
        }
    }
}
