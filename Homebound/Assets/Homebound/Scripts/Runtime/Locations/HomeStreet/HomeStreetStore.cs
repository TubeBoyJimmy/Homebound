using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 便利商店（虛構，沒有店名；只做外觀，現在不能進去）：
    /// <list type="bullet">
    /// <item>正面整片玻璃（鋁框），看得到裡面：天花板的燈、靠窗的雜誌架、貨架（商品只有顏色）、後牆發光的冷藏櫃、收銀台。</item>
    /// <item>關著的雙扇自動門、門上的感應器、門前的腳踏墊。</item>
    /// <item>招牌帶：偏暖的白色燈箱，左端一個抽象圖示（房子和一扇亮著的窗），沒有文字；不用真實連鎖店的條紋或配色。</item>
    /// <item>停車場：4 格停車格（白線、車輪擋），停著一台輕自動車和一台小型車；店門口的資源回收箱、北側的自行車停放處、路邊的立式招牌、
    /// 北邊隔開岔路的樹籬花台。</item>
    /// </list>
    /// 燈光：店裡兩盞點光源（透過玻璃照到店前），招牌上方兩盞往停車場照的投光燈（投影）。
    /// </summary>
    public static class HomeStreetStore
    {
        public static void Build(HomeStreetContext c)
        {
            HomeStreetMaterials m = c.M;
            float fx = HomeStreetSpec.StoreFrontX, bx = HomeStreetSpec.StoreBackX;
            float z0 = HomeStreetSpec.StoreZMin, z1 = HomeStreetSpec.StoreZMax;
            var center = new Vector3((fx + bx) / 2f, 0f, (z0 + z1) / 2f);
            HomeStreetMeshBuilder M(Material material) => c.Mesh(material, center);

            // ---- 地面：停車場的柏油、店前的水泥地 ----
            float road = -HomeStreetSpec.RoadHalfWidth;
            M(m.LotAsphalt).AddBoxMinMax(fx, road, -0.1f, 0f, HomeStreetSpec.LotZMin, HomeStreetSpec.LotZMax, bottom: false);
            M(m.Concrete).AddBoxMinMax(fx, HomeStreetSpec.ApronOuterX, 0f, 0.012f, HomeStreetSpec.LotZMin, z1 + 0.5f, bottom: false);
            M(m.Concrete).AddBoxMinMax(HomeStreetSpec.ApronOuterX - 0.12f, HomeStreetSpec.ApronOuterX, 0f, 0.02f, HomeStreetSpec.LotZMin, z1 + 0.5f, bottom: false);

            // ---- 停車格：白線、車輪擋 ----
            float sx0 = HomeStreetSpec.StallInnerX, sx1 = HomeStreetSpec.StallOuterX;
            foreach (float z in HomeStreetSpec.StallEdgesZ)
                M(m.Paint).AddBoxMinMax(sx0, sx1, 0f, 0.003f, z - 0.075f, z + 0.075f, bottom: false);
            for (int i = 0; i < HomeStreetSpec.StallEdgesZ.Length - 1; i++)
            {
                float zc = (HomeStreetSpec.StallEdgesZ[i] + HomeStreetSpec.StallEdgesZ[i + 1]) / 2f;
                float stopX = sx0 + HomeStreetSpec.CarStopFromEnd;
                foreach (float side in new[] { -0.62f, 0.62f })
                    M(m.Concrete).AddBoxMinMax(stopX - 0.075f, stopX + 0.075f, 0f, 0.12f, zc + side - 0.3f, zc + side + 0.3f, bottom: false);
            }
            // 停著的車（車頭朝店）：第 3 格的輕自動車、第 4 格的小型車
            HomeStreetCarShape kei = HomeStreetCarShape.For(HomeStreetCarKind.KeiWagon);
            HomeStreetCars.Park(c, Matrix4x4.identity,
                new Vector3(HomeStreetSpec.ParkedCarFrontX + kei.Length / 2f, 0f, HomeStreetSpec.ParkedCarCenterZ), -90f,
                HomeStreetCarKind.KeiWagon, HomeStreetCarPaint.Mint, "Car_StoreLot");
            HomeStreetCarShape second = HomeStreetCarShape.For(HomeStreetSpec.SecondCarKind);
            HomeStreetCars.Park(c, Matrix4x4.identity,
                new Vector3(HomeStreetSpec.FrontXAtCarStop(HomeStreetSpec.SecondCarKind) + second.Length / 2f, 0f, HomeStreetSpec.SecondCarCenterZ), -90f,
                HomeStreetSpec.SecondCarKind, HomeStreetCarPaint.Silver, "Car_StoreLot2");

            BuildShell(c, center);
            BuildFront(c, center);
            BuildInterior(c, center);
            BuildLotProps(c, center);

            // ---- 燈光 ----
            // 店裡：照貨架的點光源，和一盞從天花板往外照、穿過玻璃落在店前地上的光（不投影，所以玻璃、牆擋不住）
            var white = new Color(0.95f, 0.98f, 1f);
            c.Point("StoreInterior A", new Vector3(-14.5f, 2.45f, 0.5f), 9f, 9f, white);
            c.Point("StoreInterior B", new Vector3(-15.5f, 2.45f, 7.0f), 9f, 8f, white);
            c.Spot("StoreSpill", new Vector3(fx - 1.2f, 2.6f, 3.0f), new Vector3(1f, -0.8f, 0f), 15f, 160f, 110f, 10f, white, false);
            // 招牌上方往停車場照的投光燈（會投影）
            c.Spot("StoreFlood A", new Vector3(fx + 0.6f, 4.65f, -1.0f), new Vector3(1f, -1.25f, -0.08f), 18f, 130f, 80f, 20f, white, true);
            c.Spot("StoreFlood B", new Vector3(fx + 0.6f, 4.65f, 8.5f), new Vector3(1f, -1.25f, 0.12f), 18f, 130f, 80f, 18f, white, true);
        }

        /// <summary>外殼：外牆（外層是店面的外牆板，內層是白色的室內牆）、屋頂、碰撞體。</summary>
        static void BuildShell(HomeStreetContext c, Vector3 center)
        {
            HomeStreetMaterials m = c.M;
            float fx = HomeStreetSpec.StoreFrontX, bx = HomeStreetSpec.StoreBackX;
            float z0 = HomeStreetSpec.StoreZMin, z1 = HomeStreetSpec.StoreZMax;
            float h = HomeStreetSpec.StoreHeight;
            float ceil = HomeStreetSpec.StoreCeiling;
            HomeStreetMeshBuilder outer = c.Mesh(m.StoreWall, center);
            HomeStreetMeshBuilder inner = c.Mesh(m.StoreInterior, center);
            // 後牆、兩側
            outer.AddBoxMinMax(bx, bx + 0.12f, 0f, h, z0, z1, bottom: false);
            outer.AddBoxMinMax(bx, fx, 0f, h, z0, z0 + 0.12f, bottom: false);
            outer.AddBoxMinMax(bx, fx, 0f, h, z1 - 0.12f, z1, bottom: false);
            inner.AddBoxMinMax(bx + 0.12f, bx + 0.17f, 0f, ceil, z0 + 0.12f, z1 - 0.12f, bottom: false);
            inner.AddBoxMinMax(bx + 0.12f, fx - 0.1f, 0f, ceil, z0 + 0.12f, z0 + 0.17f, bottom: false);
            inner.AddBoxMinMax(bx + 0.12f, fx - 0.1f, 0f, ceil, z1 - 0.17f, z1 - 0.12f, bottom: false);
            // 天花板、屋頂
            inner.AddBoxMinMax(bx, fx, ceil, ceil + 0.05f, z0, z1);
            c.Mesh(m.StoreTrim, center).AddBoxMinMax(bx - 0.05f, fx + 0.05f, h - 0.15f, h, z0 - 0.05f, z1 + 0.05f);
            // 地板
            c.Mesh(m.StoreFloor, center).AddBoxMinMax(bx + 0.12f, fx, 0f, 0.02f, z0 + 0.12f, z1 - 0.12f, bottom: false);
            c.BoxCollider("Store", new Vector3((fx + bx) / 2f, h / 2f, (z0 + z1) / 2f), new Vector3(fx - bx, h, z1 - z0));
        }

        /// <summary>正面：玻璃、鋁框、自動門、上方的橫楣和招牌帶、女兒牆。</summary>
        static void BuildFront(HomeStreetContext c, Vector3 center)
        {
            HomeStreetMaterials m = c.M;
            float fx = HomeStreetSpec.StoreFrontX;
            float z0 = HomeStreetSpec.StoreZMin, z1 = HomeStreetSpec.StoreZMax;
            float h = HomeStreetSpec.StoreHeight;
            float g0 = HomeStreetSpec.StoreGlassBottom, g1 = HomeStreetSpec.StoreGlassTop;
            float door0 = HomeStreetSpec.StoreDoorZ - HomeStreetSpec.StoreDoorWidth / 2f;
            float door1 = HomeStreetSpec.StoreDoorZ + HomeStreetSpec.StoreDoorWidth / 2f;
            float doorTop = HomeStreetSpec.StoreDoorHeight;
            HomeStreetMeshBuilder trim = c.Mesh(m.StoreTrim, center);
            HomeStreetMeshBuilder frame = c.Mesh(m.AluminumSilver, center);
            HomeStreetMeshBuilder glass = c.Mesh(m.StoreGlass, center);

            // 腳下的踢腳板、玻璃上方的橫楣（深灰）
            trim.AddBoxMinMax(fx - 0.1f, fx + 0.02f, 0f, g0, z0, door0, bottom: false);
            trim.AddBoxMinMax(fx - 0.1f, fx + 0.02f, 0f, g0, door1, z1, bottom: false);
            trim.AddBoxMinMax(fx - 0.1f, fx + 0.02f, g1, HomeStreetSpec.StoreSignBottom, z0, z1);
            trim.AddBoxMinMax(fx - 0.1f, fx + 0.02f, doorTop, g1, door0, door1);
            // 招牌帶（凸出 0.15 公尺的燈箱）和上下的框，女兒牆
            float s0 = HomeStreetSpec.StoreSignBottom, s1 = HomeStreetSpec.StoreSignTop;
            c.Mesh(m.SignBand, center).AddBoxMinMax(fx - 0.05f, fx + 0.15f, s0 + 0.04f, s1 - 0.04f, z0 + 0.05f, z1 - 0.05f);
            trim.AddBoxMinMax(fx - 0.05f, fx + 0.17f, s0, s0 + 0.04f, z0, z1);
            trim.AddBoxMinMax(fx - 0.05f, fx + 0.17f, s1 - 0.04f, s1, z0, z1);
            trim.AddBoxMinMax(fx - 0.1f, fx + 0.05f, s1, h, z0, z1);
            // 招牌左端（靠車站那一端）的抽象圖示，和北側的短招牌
            float iconSize = s1 - s0 - 0.14f;
            float iconZ = z0 + 0.35f + iconSize / 2f;
            c.Mesh(m.SignIcon, center).AddQuad(
                new Vector3(fx + 0.152f, s0 + 0.07f, iconZ - iconSize / 2f), new Vector3(fx + 0.152f, s1 - 0.07f, iconZ - iconSize / 2f),
                new Vector3(fx + 0.152f, s1 - 0.07f, iconZ + iconSize / 2f), new Vector3(fx + 0.152f, s0 + 0.07f, iconZ + iconSize / 2f),
                new Rect(0f, 0f, 1f, 1f));
            c.Mesh(m.SignBand, center).AddBoxMinMax(fx - 4.2f, fx - 0.05f, s0 + 0.04f, s1 - 0.04f, z1 - 0.05f, z1 + 0.12f);
            trim.AddBoxMinMax(fx - 4.2f, fx + 0.17f, s0, s0 + 0.04f, z1 - 0.05f, z1 + 0.14f);
            trim.AddBoxMinMax(fx - 4.2f, fx + 0.17f, s1 - 0.04f, s1, z1 - 0.05f, z1 + 0.14f);
            c.Mesh(m.SignIcon, center).AddQuad(
                new Vector3(fx - 0.35f, s0 + 0.07f, z1 + 0.122f), new Vector3(fx - 0.35f, s1 - 0.07f, z1 + 0.122f),
                new Vector3(fx - 0.35f - iconSize, s1 - 0.07f, z1 + 0.122f), new Vector3(fx - 0.35f - iconSize, s0 + 0.07f, z1 + 0.122f),
                new Rect(0f, 0f, 1f, 1f));

            // 玻璃（每 2 公尺一根直框）
            float[] mullions = { z0, door0, door1, 0.8f, 2.8f, 4.8f, 6.8f, 8.8f, z1 };
            for (int i = 0; i < mullions.Length - 1; i++)
            {
                float a = mullions[i], b = mullions[i + 1];
                if (Mathf.Approximately(a, door0)) continue; // 自動門另外做
                glass.AddBoxMinMax(fx - 0.03f, fx - 0.018f, g0, g1, a, b);
            }
            foreach (float z in mullions)
                frame.AddBoxMinMax(fx - 0.06f, fx + 0.02f, 0f, g1, z - 0.04f, z + 0.04f, bottom: false);
            frame.AddBoxMinMax(fx - 0.06f, fx + 0.02f, g1 - 0.05f, g1, z0, z1);
            frame.AddBoxMinMax(fx - 0.06f, fx + 0.02f, g0, g0 + 0.04f, z0, door0);
            frame.AddBoxMinMax(fx - 0.06f, fx + 0.02f, g0, g0 + 0.04f, door1, z1);

            // 自動門（關著）：兩扇玻璃門、門框、上方的感應器、門前的腳踏墊
            float mid = HomeStreetSpec.StoreDoorZ;
            foreach ((float a, float b) in new[] { (door0 + 0.04f, mid), (mid, door1 - 0.04f) })
            {
                glass.AddBoxMinMax(fx - 0.02f, fx - 0.008f, 0.03f, doorTop - 0.05f, a + 0.04f, b - 0.04f);
                frame.AddBoxMinMax(fx - 0.03f, fx + 0.005f, 0.0f, 0.08f, a, b, bottom: false);
                frame.AddBoxMinMax(fx - 0.03f, fx + 0.005f, doorTop - 0.07f, doorTop, a, b);
                frame.AddBoxMinMax(fx - 0.03f, fx + 0.005f, 0f, doorTop, a, a + 0.04f, bottom: false);
                frame.AddBoxMinMax(fx - 0.03f, fx + 0.005f, 0f, doorTop, b - 0.04f, b, bottom: false);
            }
            frame.AddBoxMinMax(fx - 0.06f, fx + 0.02f, doorTop, doorTop + 0.12f, door0, door1);
            trim.AddBoxMinMax(fx + 0.02f, fx + 0.1f, doorTop + 0.15f, doorTop + 0.27f, mid - 0.2f, mid + 0.2f);
            c.Mesh(m.Mat, center).AddBoxMinMax(fx + 0.02f, fx + 1.3f, 0.012f, 0.022f, door0 + 0.15f, door1 - 0.15f, bottom: false);
        }

        /// <summary>店裡：天花板的燈、靠窗的雜誌架、貨架、冷藏櫃、收銀台。</summary>
        static void BuildInterior(HomeStreetContext c, Vector3 center)
        {
            HomeStreetMaterials m = c.M;
            float fx = HomeStreetSpec.StoreFrontX, bx = HomeStreetSpec.StoreBackX;
            float z0 = HomeStreetSpec.StoreZMin, z1 = HomeStreetSpec.StoreZMax;
            float ceil = HomeStreetSpec.StoreCeiling;
            HomeStreetMeshBuilder shelf = c.Mesh(m.Shelf, center);
            HomeStreetMeshBuilder products = c.Mesh(m.Products, center);

            // 天花板的燈：平行於正面的長條燈，每 1.8 公尺一排
            for (float x = fx - 1.2f; x > bx + 1f; x -= 1.8f)
                for (float z = z0 + 1.2f; z < z1 - 1.5f; z += 3.6f)
                    c.Mesh(m.StoreCeilingLight, center).AddBoxMinMax(x - 0.1f, x + 0.1f, ceil - 0.03f, ceil, z, z + 3.0f, bottom: true);

            // 靠窗的雜誌架：雜誌朝店裡（客人面向窗戶站著看），從外面看到的是架子的背板和上面斜放的雜誌
            float mx0 = fx - 0.75f, mx1 = fx - 0.35f;
            shelf.AddBoxMinMax(mx0, mx1, 0.02f, 0.95f, 0.4f, z1 - 0.6f, bottom: false);
            products.AddBoxMinMax(mx0 - 0.005f, mx0, 0.15f, 0.92f, 0.5f, z1 - 0.7f);
            products.AddBoxMinMax(mx0 + 0.05f, mx1 - 0.05f, 0.95f, 0.98f, 0.5f, z1 - 0.7f);

            // 貨架（和正面垂直，兩面都有商品；靠窗的一端也有商品）
            float[] rows = { 0.9f, 3.3f, 5.7f, 8.1f };
            float gx0 = bx + 2.6f, gx1 = fx - 2.6f;
            foreach (float z in rows)
            {
                shelf.AddBoxMinMax(gx0, gx1, 0.02f, 1.45f, z - 0.45f, z + 0.45f, bottom: false);
                products.AddBoxMinMax(gx0 + 0.05f, gx1 - 0.05f, 0.12f, 1.4f, z + 0.45f, z + 0.47f);
                products.AddBoxMinMax(gx0 + 0.05f, gx1 - 0.05f, 0.12f, 1.4f, z - 0.47f, z - 0.45f);
                products.AddBoxMinMax(gx1, gx1 + 0.02f, 0.12f, 1.4f, z - 0.4f, z + 0.4f);
                shelf.AddBoxMinMax(gx1 - 0.02f, gx1 + 0.04f, 1.45f, 1.62f, z - 0.45f, z + 0.45f);
            }

            // 後牆的冷藏櫃（玻璃門後面亮著的飲料）
            float fz0 = z0 + 1.5f, fz1 = z1 - 0.6f;
            c.Mesh(m.FridgeGlow, center).AddBoxMinMax(bx + 0.17f, bx + 0.75f, 0.25f, 2.15f, fz0, fz1);
            for (float z = fz0; z <= fz1 + 0.01f; z += (fz1 - fz0) / 10f)
                c.Mesh(m.Stainless, center).AddBoxMinMax(bx + 0.75f, bx + 0.8f, 0.2f, 2.2f, z - 0.025f, z + 0.025f, bottom: false);
            c.Mesh(m.Stainless, center).AddBoxMinMax(bx + 0.17f, bx + 0.82f, 0f, 0.25f, fz0, fz1, bottom: false);
            c.Mesh(m.Stainless, center).AddBoxMinMax(bx + 0.17f, bx + 0.82f, 2.15f, 2.4f, fz0, fz1);

            // 收銀台（靠南側的牆）：檯子、收銀機、後面的商品架
            float cx0 = fx - 6.2f, cx1 = fx - 1.6f;
            c.Mesh(m.StoreInterior, center).AddBoxMinMax(cx0, cx1, 0.02f, 1.0f, z0 + 1.2f, z0 + 1.85f, bottom: false);
            c.Mesh(m.StoreTrim, center).AddBoxMinMax(cx0 - 0.02f, cx1 + 0.02f, 1.0f, 1.04f, z0 + 1.18f, z0 + 1.88f);
            c.Mesh(m.StoreTrim, center).AddBoxMinMax(cx1 - 1.1f, cx1 - 0.7f, 1.04f, 1.3f, z0 + 1.35f, z0 + 1.7f);
            c.Mesh(m.StoreTrim, center).AddBoxMinMax(cx0 + 0.5f, cx0 + 0.9f, 1.04f, 1.3f, z0 + 1.35f, z0 + 1.7f);
            products.AddBoxMinMax(cx0, cx1, 1.1f, 2.2f, z0 + 0.17f, z0 + 0.4f);
        }

        /// <summary>停車場上的東西：資源回收箱、自行車停放處、立式招牌、北邊的樹籬花台、通往後院的鐵網圍籬。</summary>
        static void BuildLotProps(HomeStreetContext c, Vector3 center)
        {
            HomeStreetMaterials m = c.M;
            float fx = HomeStreetSpec.StoreFrontX;

            // 資源回收箱：不鏽鋼的箱子，正面三個投入口（圓、圓、長方形），上緣有顏色的小圖示條（沒有文字）
            Rect t = HomeStreetSpec.TrashStation;
            const float trashHeight = 1.1f;
            c.Mesh(m.Stainless, center).AddBoxMinMax(t.xMin, t.xMax, 0f, trashHeight, t.yMin, t.yMax, bottom: false);
            float slot = (t.yMax - t.yMin) / 3f;
            for (int i = 0; i < 3; i++)
            {
                float zc = t.yMin + slot * (i + 0.5f);
                var face = new Vector3(t.xMax + 0.002f, 0.78f, zc);
                if (i < 2) c.Mesh(m.Dark, center).AddDisc(face, Vector3.right, 0.09f, 16);
                else c.Mesh(m.Dark, center).AddBoxMinMax(t.xMax, t.xMax + 0.004f, 0.74f, 0.82f, zc - 0.15f, zc + 0.15f);
                Material band = i == 0 ? m.BikeFrames[2] : (i == 1 ? m.VendingBodies[1] : m.Awning);
                c.Mesh(band, center).AddBoxMinMax(t.xMax, t.xMax + 0.005f, 0.95f, 1.02f, zc - 0.16f, zc + 0.16f);
            }
            c.BoxCollider("TrashStation", new Vector3(t.center.x, trashHeight / 2f, t.center.y), new Vector3(t.width, trashHeight, t.height));

            // 自行車停放處：低矮的車架和 5 台自行車（車頭朝北邊的樹籬）
            Rect bike = HomeStreetSpec.BicycleParking;
            float rackZ = bike.center.y + 0.5f;
            c.Mesh(m.SteelDark, center).AddBoxMinMax(bike.xMin + 0.1f, bike.xMax - 0.1f, 0.28f, 0.31f, rackZ - 0.015f, rackZ + 0.015f);
            for (float x = bike.xMin + 0.1f; x <= bike.xMax - 0.05f; x += (bike.width - 0.2f) / 4f)
                c.Mesh(m.SteelDark, center).AddBoxMinMax(x - 0.015f, x + 0.015f, 0f, 0.31f, rackZ - 0.015f, rackZ + 0.015f, bottom: false);
            for (int i = 0; i < 5; i++)
            {
                if (i == 3) continue; // 一格空著
                float x = bike.xMin + 0.45f + i * 0.78f;
                HomeStreetProps.Bicycle(c, new Vector3(x, 0f, bike.center.y - 0.05f), i % 2 == 0 ? 0f : 3f, m.BikeFrames[i % m.BikeFrames.Length]);
            }
            c.BoxCollider("BicycleParking", new Vector3(bike.center.x, 0.55f, bike.center.y), new Vector3(bike.width, 1.1f, bike.height));

            // 路邊的立式招牌：灰色柱子、上面的燈箱兩面都是抽象圖示（朝街道的兩個方向）
            Vector3 pole = HomeStreetSpec.PoleSign;
            float top = HomeStreetSpec.PoleSignHeight;
            const float box = 1.3f, boxBottom = 4.9f;
            c.Mesh(m.MetalDark, pole).AddCylinder(pole, pole + Vector3.up * boxBottom, HomeStreetSpec.PoleSignRadius, HomeStreetSpec.PoleSignRadius * 0.85f, 12);
            float bx0 = pole.x - box / 2f - 0.05f, bx1 = pole.x + box / 2f - 0.05f;
            c.Mesh(m.StoreTrim, pole).AddBoxMinMax(bx0, bx1, boxBottom, top, pole.z - 0.2f, pole.z + 0.2f);
            foreach (int s in new[] { -1, 1 })
            {
                float z = pole.z + s * 0.202f;
                Vector3 bl = new Vector3(s > 0 ? bx1 - 0.08f : bx0 + 0.08f, boxBottom + 0.08f, z);
                Vector3 br = new Vector3(s > 0 ? bx0 + 0.08f : bx1 - 0.08f, boxBottom + 0.08f, z);
                c.Mesh(m.SignIcon, pole).AddQuad(bl, bl + Vector3.up * (top - boxBottom - 0.16f), br + Vector3.up * (top - boxBottom - 0.16f), br, new Rect(0f, 0f, 1f, 1f));
            }
            c.PoleCollider("PoleSign", pole, boxBottom, HomeStreetSpec.PoleSignRadius);

            // 北邊的樹籬花台（隔開岔路）
            float p0 = HomeStreetSpec.LotZMax, p1 = HomeStreetSpec.LotZMax + HomeStreetSpec.PlanterDepth;
            float px0 = HomeStreetSpec.StoreBackX - 0.2f, px1 = -HomeStreetSpec.RoadHalfWidth - 0.2f;
            c.Mesh(m.BlockTan, center).AddBoxMinMax(px0, px1, 0f, 0.45f, p0, p1, bottom: false);
            c.Mesh(m.Hedge, center).AddBoxMinMax(px0 + 0.05f, px1 - 0.05f, 0.45f, 1.05f, p0 + 0.05f, p1 - 0.05f);
            c.BoxCollider("Planter_Store", new Vector3((px0 + px1) / 2f, 0.525f, (p0 + p1) / 2f), new Vector3(px1 - px0, 1.05f, p1 - p0));

            // 店的兩側通往後院的鐵網圍籬（南側 1 公尺寬的縫、北側自行車後面）
            Fence(c, center, fx - 0.15f, HomeStreetSpec.LotZMin, HomeStreetSpec.StoreZMin);
            Fence(c, center, fx - 0.15f, HomeStreetSpec.StoreZMax, HomeStreetSpec.LotZMax);
        }

        /// <summary>鐵網圍籬（沿著 Z，高 1.5 公尺）：柱子、上下的橫桿、直條。</summary>
        static void Fence(HomeStreetContext c, Vector3 center, float x, float zFrom, float zTo)
        {
            HomeStreetMaterials m = c.M;
            const float height = 1.5f;
            HomeStreetMeshBuilder steel = c.Mesh(m.SteelDark, center);
            steel.AddBoxMinMax(x - 0.03f, x + 0.03f, 0f, height, zFrom, zFrom + 0.06f, bottom: false);
            steel.AddBoxMinMax(x - 0.03f, x + 0.03f, 0f, height, zTo - 0.06f, zTo, bottom: false);
            steel.AddBoxMinMax(x - 0.015f, x + 0.015f, height - 0.04f, height, zFrom, zTo);
            steel.AddBoxMinMax(x - 0.015f, x + 0.015f, 0.08f, 0.12f, zFrom, zTo);
            for (float z = zFrom + 0.1f; z < zTo - 0.05f; z += 0.1f)
                steel.AddBoxMinMax(x - 0.006f, x + 0.006f, 0.12f, height - 0.04f, z - 0.006f, z + 0.006f, bottom: false);
            c.BoxCollider("Fence_Store", new Vector3(x, height / 2f, (zFrom + zTo) / 2f), new Vector3(0.06f, height, zTo - zFrom));
        }
    }
}
