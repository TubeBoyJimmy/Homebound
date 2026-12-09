using UnityEngine;
using G = Homebound.Runtime.Locations.DepartmentStoreGoods;
using S = Homebound.Runtime.Locations.DepartmentStoreSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 收銀、包裝的櫃檯（禮品區的西北角，靠主走道）：前面的櫃檯（東段收銀、西段包裝），兩端同高的側櫃，後面的店員走道和後櫃，
    /// 北牆上的包裝紙捲架（五卷：三種花樣、牛皮紙、白）和緞帶架（三排緞帶捲），後櫃上的紙袋和盒子。
    /// 收銀的檯面上有一台收銀機（深色、斜的面板，沒有畫面、沒有數字）、刷卡機、放商品的托盤，托盤上是空的 <see cref="S.CheckoutSpotName"/>。
    /// 包裝的檯面上有一個包到一半的盒子、攤開的包裝紙、剪刀、膠帶台。沒有店員的模型。碰撞體是每一段櫃檯的佔地。
    /// </summary>
    public static class DepartmentStoreService
    {
        public static Transform Build(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, Transform solids, Transform interior, System.Random random)
        {
            Counter(parts, m, solids, S.ServiceCounter, frontFacesSouth: true);
            Counter(parts, m, solids, S.ServiceSideWest, frontFacesSouth: false);
            Counter(parts, m, solids, S.ServiceSideEast, frontFacesSouth: false);
            BackCounter(parts, lathe, m, solids, random);
            WallRacks(parts, m);
            Register(parts, m);
            WrappingStation(parts, m);
            return CheckoutSpot(interior);
        }

        /// <summary>一段櫃檯：黑色的踢腳（退 4 公分）、木頭的正面（直的溝紋）、白色的檯面（往外多 2 公分）。</summary>
        static void Counter(ApartmentParts parts, DepartmentStoreMaterials m, Transform solids, S.Footprint f, bool frontFacesSouth)
        {
            float h = f.Height;
            parts.Box(m.Black, new Vector3(f.CenterX, 0.04f, f.CenterZ), new Vector3(f.SizeX - (frontFacesSouth ? 0f : 0.06f), 0.08f, f.SizeZ - (frontFacesSouth ? 0.08f : 0f)));
            parts.Box(m.CounterFront, new Vector3(f.CenterX, (0.08f + h - 0.03f) / 2f, f.CenterZ), new Vector3(f.SizeX - 0.01f, h - 0.11f, f.SizeZ - 0.01f));
            if (frontFacesSouth)
                for (float x = f.XMin + 0.15f; x < f.XMax - 0.1f; x += 0.15f)
                    parts.Box(m.DarkWood, new Vector3(x, (0.08f + h - 0.03f) / 2f, f.ZMin + 0.002f), new Vector3(0.012f, h - 0.15f, 0.006f));
            parts.Box(m.CounterTop, new Vector3(f.CenterX, h - 0.015f, f.CenterZ - (frontFacesSouth ? 0.01f : 0f)), new Vector3(f.SizeX + (frontFacesSouth ? 0f : 0.02f), 0.03f, f.SizeZ + (frontFacesSouth ? 0.02f : 0f)));
            ApartmentParts.Solid(solids, f.Name, f.Center, f.Size);
        }

        static void BackCounter(ApartmentParts parts, CafeLathe lathe, DepartmentStoreMaterials m, Transform solids, System.Random random)
        {
            S.Footprint f = S.ServiceBackCounter;
            float h = f.Height;
            parts.Box(m.LightWood, new Vector3(f.CenterX, h / 2f, f.CenterZ), new Vector3(f.SizeX, h - 0.03f, f.SizeZ - 0.02f));
            parts.Box(m.CounterTop, new Vector3(f.CenterX, h - 0.015f, f.CenterZ), new Vector3(f.SizeX, 0.03f, f.SizeZ));
            // 抽屜的縫和把手
            for (float x = f.XMin + 0.4f; x < f.XMax - 0.2f; x += 0.8f)
            {
                parts.Box(m.DarkWood, new Vector3(x, h - 0.20f, f.ZMin - 0.002f), new Vector3(0.70f, 0.006f, 0.006f));
                parts.Rod(m.Brass, new Vector3(x - 0.08f, h - 0.12f, f.ZMin - 0.02f), new Vector3(x + 0.08f, h - 0.12f, f.ZMin - 0.02f), 0.006f, 6);
            }
            ApartmentParts.Solid(solids, f.Name, f.Center, f.Size);
            // 後櫃上：摺好的紙袋（兩疊）、幾個扁的盒子、一盆小盆栽
            for (int i = 0; i < 2; i++)
                G.TowelStack(parts, m, new Vector3(-6.3f + i * 0.4f, h, f.CenterZ), 0f, 0.32f, 0.22f, 6, new[] { G.Kraft, G.White });
            for (int i = 0; i < 4; i++)
                G.Box(parts, m.Palette, new Vector3(-5.0f + i * 0.02f, h + 0.02f + i * 0.04f, f.CenterZ), new Vector3(0.30f, 0.04f, 0.24f), i % 2 == 0 ? G.White : G.Cream, Quaternion.Euler(0f, i * 3f, 0f));
            G.SmallPlant(parts, lathe, m, new Vector3(-2.5f, h, f.CenterZ), G.White, random);
        }

        /// <summary>北牆上的包裝紙捲架（五卷橫放的紙捲、底下一支裁紙的桿）和緞帶架（三排橫桿，每排七捲）。</summary>
        static void WallRacks(ApartmentParts parts, DepartmentStoreMaterials m)
        {
            float wallZ = S.Depth;
            // 包裝紙捲：支架（兩側的板）、五卷紙（花樣、牛皮紙、白），每卷直徑 7 公分、寬 0.9
            const float x0 = -6.55f, x1 = -5.45f;
            foreach (float x in new[] { x0, x1 })
                parts.Box(m.Stainless, new Vector3(x, 1.35f, wallZ - 0.12f), new Vector3(0.02f, 0.80f, 0.24f));
            Material[] papers = { m.WrapStripe, m.WrapDot, m.WrapCheck, null, null };
            int[] plain = { 0, 0, 0, G.Kraft, G.White };
            for (int i = 0; i < 5; i++)
            {
                float y = 1.02f + i * 0.15f;
                float z = wallZ - 0.10f - (i % 2) * 0.05f;
                var a = new Vector3(x0 + 0.02f, y, z);
                var b = new Vector3(x1 - 0.02f, y, z);
                if (papers[i] != null) parts.Rod(papers[i], a, b, 0.035f, 16);
                else G.Cylinder(parts, m.Palette, a, b, 0.035f, plain[i], 16);
                // 拉出來垂下的一小段紙
                Material sheet = papers[i];
                var sheetCenter = new Vector3((x0 + x1) / 2f, y - 0.06f, z - 0.034f);
                if (sheet != null) parts.Box(sheet, sheetCenter, new Vector3(x1 - x0 - 0.06f, 0.10f, 0.002f));
                else G.Box(parts, m.Palette, sheetCenter, new Vector3(x1 - x0 - 0.06f, 0.10f, 0.002f), plain[i], Quaternion.identity);
            }
            // 緞帶架：三支橫桿、每支七捲（寬 2.5 公分、直徑 9 公分）
            int[] ribbons = { G.Gold, G.Berry, G.Navy, G.White, G.DustyPink, G.Forest, G.Silver, G.Coral, G.Mustard, G.Lavender, G.Burgundy, G.Sky, G.Cream, G.Teal };
            int n = 0;
            for (int row = 0; row < 3; row++)
            {
                float y = 1.25f + row * 0.22f;
                float z = wallZ - 0.09f;
                parts.Rod(m.Stainless, new Vector3(-4.95f, y, z), new Vector3(-3.25f, y, z), 0.006f, 8);
                foreach (float x in new[] { -4.95f, -3.25f })
                    parts.Rod(m.Stainless, new Vector3(x, y, wallZ), new Vector3(x, y, z), 0.008f, 8);
                for (int i = 0; i < 7; i++)
                {
                    float x = -4.80f + i * 0.23f;
                    int color = ribbons[n++ % ribbons.Length];
                    G.Cylinder(parts, m.PaletteGloss, new Vector3(x - 0.0125f, y, z), new Vector3(x + 0.0125f, y, z), 0.045f, color, 16);
                    G.Box(parts, m.PaletteGloss, new Vector3(x, y - 0.09f, z + 0.045f), new Vector3(0.024f, 0.12f, 0.001f), color, Quaternion.identity);
                }
            }
        }

        /// <summary>收銀機（深色的盒子和斜的面板，沒有畫面）、刷卡機、找零的盤子、放商品的托盤。</summary>
        static void Register(ApartmentParts parts, DepartmentStoreMaterials m)
        {
            float h = S.CounterHeight;
            var reg = new Vector3(-2.40f, h, 13.82f);
            parts.Box(m.Black, reg + Vector3.up * 0.04f, new Vector3(0.36f, 0.08f, 0.30f));
            parts.Box(m.Black, reg + new Vector3(0f, 0.10f, 0.08f), new Vector3(0.05f, 0.08f, 0.05f));
            parts.Box(m.Black, reg + new Vector3(0f, 0.20f, 0.04f), new Vector3(0.30f, 0.20f, 0.02f), Quaternion.Euler(-20f, 0f, 0f));
            parts.Box(m.Stainless, reg + new Vector3(0f, 0.201f, 0.028f), new Vector3(0.27f, 0.17f, 0.004f), Quaternion.Euler(-20f, 0f, 0f));
            // 刷卡機（小的黑盒子，斜放在架子上）
            var card = new Vector3(-3.30f, h, 13.62f);
            parts.Box(m.Black, card + Vector3.up * 0.012f, new Vector3(0.12f, 0.024f, 0.14f));
            parts.Box(m.Black, card + new Vector3(0f, 0.05f, 0.01f), new Vector3(0.08f, 0.02f, 0.16f), Quaternion.Euler(-35f, 0f, 0f));
            // 找零的小盤子
            parts.Box(m.LightWood, new Vector3(-3.62f, h + 0.006f, 13.58f), new Vector3(0.16f, 0.012f, 0.12f));
            // 放商品的托盤（皮革面、木框），checkout_spot 在它的正中間
            Vector3 c = S.CheckoutTrayCenter;
            Vector2 size = S.CheckoutTraySize;
            float t = S.CheckoutTrayThickness;
            G.Box(parts, m.Palette, c + Vector3.up * (t / 2f), new Vector3(size.x, t, size.y), G.Leather, Quaternion.identity);
            foreach (float s in new[] { -1f, 1f })
            {
                parts.Box(m.DarkWood, c + new Vector3(s * (size.x / 2f - 0.006f), t, 0f), new Vector3(0.012f, 0.020f, size.y));
                parts.Box(m.DarkWood, c + new Vector3(0f, t, s * (size.y / 2f - 0.006f)), new Vector3(size.x, 0.020f, 0.012f));
            }
        }

        /// <summary>包裝的檯面：攤開的包裝紙和包到一半的盒子、剪刀、膠帶台、一捲緞帶。</summary>
        static void WrappingStation(ApartmentParts parts, DepartmentStoreMaterials m)
        {
            float h = S.CounterHeight;
            parts.Box(m.WrapDot, new Vector3(-5.40f, h + 0.001f, 13.75f), new Vector3(0.70f, 0.002f, 0.48f), Quaternion.Euler(0f, 8f, 0f));
            G.GiftBox(parts, m, new Vector3(-5.40f, h + 0.002f, 13.75f), 8f, new Vector3(0.22f, 0.08f, 0.16f), null, G.White, G.Berry);
            // 剪刀（兩片刀刃、兩個握環）
            var sc = new Vector3(-4.75f, h + 0.004f, 13.62f);
            parts.Box(m.Stainless, sc + new Vector3(0f, 0f, 0.05f), new Vector3(0.012f, 0.004f, 0.10f), Quaternion.Euler(0f, 6f, 0f));
            parts.Box(m.Stainless, sc + new Vector3(0.006f, 0.002f, 0.05f), new Vector3(0.012f, 0.004f, 0.10f), Quaternion.Euler(0f, -6f, 0f));
            G.Cylinder(parts, m.Palette, sc + new Vector3(-0.015f, 0f, -0.025f), sc + new Vector3(-0.015f, 0.006f, -0.025f), 0.016f, G.Charcoal, 10);
            G.Cylinder(parts, m.Palette, sc + new Vector3(0.018f, 0f, -0.025f), sc + new Vector3(0.018f, 0.006f, -0.025f), 0.016f, G.Charcoal, 10);
            // 膠帶台
            G.Box(parts, m.PaletteGloss, new Vector3(-4.45f, h + 0.03f, 13.86f), new Vector3(0.08f, 0.06f, 0.16f), G.Charcoal, Quaternion.identity);
            G.Cylinder(parts, m.Palette, new Vector3(-4.47f, h + 0.07f, 13.86f), new Vector3(-4.43f, h + 0.07f, 13.86f), 0.035f, G.Cream, 14);
            // 一捲緞帶
            G.Cylinder(parts, m.PaletteGloss, new Vector3(-6.10f, h, 13.80f), new Vector3(-6.10f, h + 0.025f, 13.80f), 0.05f, G.Gold, 16);
        }

        /// <summary>收銀檯面上的 checkout_spot：托盤上、正中間，forward 朝南（客人那一側）。</summary>
        static Transform CheckoutSpot(Transform interior)
        {
            var go = new GameObject(S.CheckoutSpotName);
            go.transform.SetParent(interior, false);
            go.transform.SetPositionAndRotation(S.CheckoutSpot, Quaternion.LookRotation(Vector3.back, Vector3.up));
            return go.transform;
        }
    }
}
