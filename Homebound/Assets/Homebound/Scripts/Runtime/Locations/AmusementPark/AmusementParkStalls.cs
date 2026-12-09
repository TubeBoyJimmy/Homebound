using System.Collections.Generic;
using UnityEngine;
using S = Homebound.Runtime.Locations.AmusementParkSpec;
using P = Homebound.Runtime.Locations.AmusementParkParts;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 廣場兩側的攤位：射擊攤、可麗餅攤（兩個活動點）、熱飲攤、紀念品攤（只有外觀）、兩間關著的攤位。
    /// <para>
    /// 每間攤位：木板的牆和屋頂、條紋的帆布遮雨棚（前緣一排燈泡）、屋頂上一個燈箱招牌（只有圖案）、櫃檯。
    /// 攤位自己的座標（<see cref="Frame"/>）：原點在櫃檯前緣的正中間（地面），+Z 朝廣場，+X 是面向廣場時的右手邊，攤位裡面是 −Z。
    /// </para>
    /// <list type="bullet">
    /// <item>射擊攤：槍台上兩把軟木塞槍（獨立的物件 <c>cork_gun_1</c>、<c>cork_gun_2</c>，各有一個槍口的子物件）、旁邊的軟木塞盤；
    /// 後面三層鋪紅絨布的獎品台，上面三排共 18 個獎品（群組 <c>shooting_prizes</c> 底下的獨立物件 <c>prize_層_第幾個</c>，原點在底部中央）。</item>
    /// <item>可麗餅攤：櫃檯上一排六個做好的樣品；櫃檯後面的工作台上兩面圓形的鐵板（一面正在煎一張麵皮）、麵糊、鮮奶油、四種水果、巧克力醬；
    /// 兩個拿在手上的可麗餅（<c>crepe_hand_1</c>、<c>crepe_hand_2</c>，獨立的物件，建好時關著）。</item>
    /// </list>
    /// 碰撞體：櫃檯、牆、獎品台、工作台（實心的東西）；槍、獎品、可麗餅沒有（之後接玩法的任務再加）。
    /// </summary>
    public static class AmusementParkStalls
    {
        public const string ShootingFaceLightName = "射擊攤的燈";
        public const string ShootingPrizeLightName = "射擊攤的獎品燈";
        public const string CrepeLightName = "可麗餅攤的燈";
        public const string CrepeFillLightName = "可麗餅攤裡面的燈";
        public const string DrinkLightName = "熱飲攤的燈";
        public const string GoodsLightName = "紀念品攤的燈";

        static readonly Color WarmWhite = new Color(1f, 0.84f, 0.64f);

        public struct Result
        {
            public Transform[] CorkGuns;
            public Transform Prizes;
            public Transform[] HandCrepes;
        }

        public static Result Build(AmusementParkContext c)
        {
            var result = new Result();
            Shell(c, S.ShootingStall, MatteColor.AwningRed, MatteColor.AwningCream, 0, open: true);
            ShootingInterior(c, ref result);
            Shell(c, S.CrepeStand, MatteColor.AwningPink, MatteColor.AwningCream, 1, open: true);
            CrepeInterior(c, ref result);
            Shell(c, S.DrinkKiosk, MatteColor.AwningTeal, MatteColor.AwningCream, 2, open: true);
            DrinkInterior(c);
            Shell(c, S.GoodsKiosk, MatteColor.AwningBlue, MatteColor.AwningCream, 3, open: true);
            GoodsInterior(c);
            Shell(c, S.ClosedStallWest, MatteColor.AwningYellow, MatteColor.AwningCream, -1, open: false);
            Shell(c, S.ClosedStallEast, MatteColor.AwningTeal, MatteColor.AwningCream, -1, open: false);
            return result;
        }

        /// <summary>攤位自己的座標：原點在櫃檯前緣的正中間（地面），+Z 朝廣場。</summary>
        public static Matrix4x4 Frame(S.Stall s) => Matrix4x4.TRS(new Vector3(s.FrontX, 0f, s.CenterZ), Quaternion.LookRotation(s.Facing, Vector3.up), Vector3.one);

        static Vector3 At(S.Stall s) => new Vector3(s.FrontX, 0f, s.CenterZ);

        // ---- 外殼：牆、屋頂、遮雨棚、招牌、櫃檯 ----

        static void Shell(AmusementParkContext c, S.Stall s, MatteColor stripeA, MatteColor stripeB, int sign, bool open)
        {
            AmusementParkMaterials m = c.M;
            Matrix4x4 f = Frame(s);
            Vector3 at = At(s);
            float w = s.Width, d = s.Depth, h = S.StallRoofHeight;
            HomeStreetMeshBuilder wood = c.Mesh(m.StallWood, at);
            HomeStreetMeshBuilder panel = c.Mesh(m.StallPanel, at);
            // 後牆、兩側的牆（木板）、屋頂（奶油色的板子，四邊伸出 10 公分）
            wood.AddBox(f, new Vector3(0f, h / 2f, -d + 0.04f), new Vector3(w, h, 0.08f), bottom: false);
            foreach (float side in new[] { -1f, 1f })
                wood.AddBox(f, new Vector3(side * (w / 2f - 0.04f), h / 2f, -d / 2f), new Vector3(0.08f, h, d), bottom: false);
            panel.AddBox(f, new Vector3(0f, h + 0.05f, -d / 2f + 0.05f), new Vector3(w + 0.2f, 0.1f, d + 0.3f));
            // 正面上方的橫樑（開口的上緣 2.25）
            panel.AddBox(f, new Vector3(0f, (2.25f + h) / 2f, -0.06f), new Vector3(w - 0.16f, h - 2.25f, 0.12f));
            c.Solid(s.Name + "的後牆", f, new Vector3(0f, h / 2f, -d + 0.04f), new Vector3(w, h, 0.08f));
            foreach (float side in new[] { -1f, 1f })
                c.Solid(s.Name + "的牆", f, new Vector3(side * (w / 2f - 0.04f), h / 2f, -d / 2f), new Vector3(0.08f, h, d));

            // 櫃檯：前面是封住的板子（到地面），上面一片厚的木頭檯面（往前伸出 2 公分）
            float ch = s.CounterHeight, cd = s.CounterDepth, inner = w - 0.16f;
            panel.AddBox(f, new Vector3(0f, (ch - 0.04f) / 2f, -cd / 2f), new Vector3(inner, ch - 0.04f, cd - 0.04f), bottom: false);
            c.Mesh(m.CounterTop, at).AddBox(f, new Vector3(0f, ch - 0.02f, -cd / 2f + 0.01f), new Vector3(inner, 0.04f, cd + 0.02f));
            // 櫃檯正面下緣的踢腳、上緣一條深色的木頭
            HomeStreetMeshBuilder matte = c.Mesh(m.Matte.Material, at);
            P.Box(matte, f, new Vector3(0f, 0.05f, 0.002f), new Vector3(inner, 0.1f, 0.02f), AmusementPalette.Uv(MatteColor.WoodDark));
            P.Box(matte, f, new Vector3(0f, ch - 0.07f, 0.004f), new Vector3(inner, 0.05f, 0.02f), AmusementPalette.Uv(stripeA));
            c.Solid(s.Name + "的櫃檯", f, new Vector3(0f, ch / 2f, -cd / 2f), new Vector3(inner, ch, cd));

            if (open)
            {
                // 櫃檯前緣一排小燈泡（攤位的燈是從裡面往外照的，櫃檯的正面照不到：沒有這排燈，正面是一大片黑）、地上一圈攤位的光
                AmusementParkLightPoints lights = c.StaticLights;
                int bulbs = Mathf.RoundToInt(inner / 0.25f);
                for (int i = 0; i <= bulbs; i++)
                    lights.Add(f.MultiplyPoint3x4(new Vector3(Mathf.Lerp(-inner / 2f + 0.06f, inner / 2f - 0.06f, (float)i / bulbs), ch - 0.07f, 0.03f)),
                        S.BulbColor, 0.02f, 5f, 0f, i * 0.07f, 0.05f);
                lights.AddPool(f.MultiplyPoint3x4(new Vector3(0f, 0f, 0.9f)), new Color(1f, 0.80f, 0.56f), Mathf.Max(1.8f, w * 0.45f), 0.05f);
            }
            if (!open)
            {
                // 關著：櫃檯上面拉下鐵捲門（上面一個捲門的箱子）
                c.Mesh(m.Shutter, at).AddBox(f, new Vector3(0f, (ch + 2.25f) / 2f, -0.04f), new Vector3(inner, 2.25f - ch, 0.04f));
                panel.AddBox(f, new Vector3(0f, 2.18f, 0.0f), new Vector3(inner, 0.16f, 0.16f));
                c.Solid(s.Name + "的鐵捲門", f, new Vector3(0f, (ch + 2.25f) / 2f, -0.04f), new Vector3(inner, 2.25f - ch, 0.08f));
            }

            Awning(c, s, f, stripeA, stripeB, lit: open);
            if (sign >= 0) Sign(c, s, f, sign);
        }

        /// <summary>
        /// 遮雨棚：從牆的上緣（2.75）往前斜到 2.35、伸出 0.9 公尺，左右寬多 20 公分；兩色的直條紋（每條 0.3 公尺），前緣一圈垂下來的波浪布邊。
        /// 前緣下面一排燈泡（每 0.3 公尺一顆）。
        /// </summary>
        static void Awning(AmusementParkContext c, S.Stall s, Matrix4x4 f, MatteColor a, MatteColor b, bool lit)
        {
            HomeStreetMeshBuilder mesh = c.Mesh(c.M.Matte.Material, At(s));
            float half = s.Width / 2f + 0.1f, reach = S.AwningReach;
            float top = 2.75f, bottom = S.AwningBottom;
            int stripes = Mathf.Max(4, Mathf.RoundToInt(half * 2f / 0.3f));
            float stripe = half * 2f / stripes;
            for (int i = 0; i < stripes; i++)
            {
                float x0 = -half + i * stripe, x1 = x0 + stripe;
                Vector2 uv = AmusementPalette.Uv(i % 2 == 0 ? a : b);
                Vector3 p00 = f.MultiplyPoint3x4(new Vector3(x0, top, 0f)), p10 = f.MultiplyPoint3x4(new Vector3(x1, top, 0f));
                Vector3 p01 = f.MultiplyPoint3x4(new Vector3(x0, bottom, reach)), p11 = f.MultiplyPoint3x4(new Vector3(x1, bottom, reach));
                int start = mesh.VertexCount;
                ParkParts.Quad(mesh, p00, p10, p11, p01, f.MultiplyVector(new Vector3(0f, 1f, 0.4f)));
                ParkParts.Quad(mesh, p00, p01, p11, p10, f.MultiplyVector(new Vector3(0f, -1f, -0.4f)));
                // 前緣垂下來的布邊（同色，下緣是半圓的波浪：用三角形近似）
                Vector3 v0 = f.MultiplyPoint3x4(new Vector3(x0, bottom, reach)), v1 = f.MultiplyPoint3x4(new Vector3(x1, bottom, reach));
                Vector3 drop = Vector3.down * 0.14f;
                Vector3 tip = (v0 + v1) / 2f + Vector3.down * 0.22f;
                Vector3 outN = f.MultiplyVector(Vector3.forward);
                ParkParts.Quad(mesh, v0, v1, v1 + drop, v0 + drop, outN);
                ParkParts.Quad(mesh, v0 + drop, v1 + drop, v1, v0, -outN);
                ParkParts.Triangle(mesh, v0 + drop, v1 + drop, tip, outN);
                ParkParts.Triangle(mesh, v1 + drop, v0 + drop, tip, -outN);
                mesh.SetUvFrom(start, uv);
            }
            // 兩側的三角形側片
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 p0 = f.MultiplyPoint3x4(new Vector3(side * half, top, 0f)), p1 = f.MultiplyPoint3x4(new Vector3(side * half, bottom, reach));
                Vector3 p2 = f.MultiplyPoint3x4(new Vector3(side * half, bottom, 0f));
                int start = mesh.VertexCount;
                ParkParts.Triangle(mesh, p0, p1, p2, f.MultiplyVector(Vector3.right * side));
                ParkParts.Triangle(mesh, p0, p2, p1, f.MultiplyVector(Vector3.left * side));
                mesh.SetUvFrom(start, AmusementPalette.Uv(a));
            }
            if (!lit) return;
            AmusementParkLightPoints bulbs = c.StaticLights;
            int count = Mathf.RoundToInt(half * 2f / 0.3f);
            for (int i = 0; i <= count; i++)
            {
                float x = Mathf.Lerp(-half + 0.05f, half - 0.05f, (float)i / count);
                bulbs.Add(f.MultiplyPoint3x4(new Vector3(x, bottom - 0.04f, reach - 0.06f)), S.BulbColor, 0.026f, 7f, 0f, i * 0.09f, 0.05f);
            }
        }

        /// <summary>屋頂前緣上的燈箱招牌（只有圖案：<see cref="AmusementParkMaterials.SignUv"/>），兩面都有。</summary>
        static void Sign(AmusementParkContext c, S.Stall s, Matrix4x4 f, int index)
        {
            Vector3 at = At(s);
            float width = Mathf.Min(s.Width - 0.5f, 1.5f), height = 0.56f, y = S.StallRoofHeight + 0.12f + height / 2f;
            HomeStreetMeshBuilder frame = c.Mesh(c.M.Matte.Material, at);
            P.Box(frame, f, new Vector3(0f, y, 0.02f), new Vector3(width + 0.08f, height + 0.08f, 0.14f), AmusementPalette.Uv(MatteColor.PoleBase));
            P.Box(frame, f, new Vector3(0f, S.StallRoofHeight + 0.06f, 0.02f), new Vector3(0.08f, 0.12f, 0.08f), AmusementPalette.Uv(MatteColor.PoleBase));
            HomeStreetMeshBuilder face = c.Mesh(c.M.SignFace, at);
            Rect uv = AmusementParkMaterials.SignUv(index);
            face.AddFacingQuad(f, new Vector3(0f, y, 0.092f), width, height, uv);
            face.AddFacingQuad(f * Matrix4x4.Rotate(Quaternion.Euler(0f, 180f, 0f)), new Vector3(0f, y, 0.052f), width, height, uv);
        }

        // ---- 射擊攤 ----

        static void ShootingInterior(AmusementParkContext c, ref Result result)
        {
            AmusementParkMaterials m = c.M;
            S.Stall s = S.ShootingStall;
            Matrix4x4 f = Frame(s);
            Vector3 at = At(s);
            float w = s.Width, d = s.Depth;
            float front = S.PrizeShelfFrontX - s.FrontX;
            // 地板（深色的木頭）
            c.Mesh(m.CounterTop, at).AddBox(f, new Vector3(0f, 0.01f, -(s.CounterDepth + d) / 2f), new Vector3(w - 0.16f, 0.02f, d - s.CounterDepth), bottom: false);
            // 獎品台：三層的ひな壇（紅絨布），前緣有一條黃銅色的邊
            HomeStreetMeshBuilder felt = c.Mesh(m.Felt, at);
            HomeStreetMeshBuilder glossy = c.Mesh(m.Glossy.Material, at);
            float shelfHalf = (S.PrizeRowZMax - S.PrizeRowZMin) / 2f + 0.35f;
            for (int k = 0; k < S.PrizeStepTops.Length; k++)
            {
                float z0 = -(front + S.PrizeStepDepth * (k + 1)), z1 = -(front + S.PrizeStepDepth * k);
                float top = S.PrizeStepTops[k];
                felt.AddBox(f, new Vector3(0f, top / 2f, (z0 + z1) / 2f), new Vector3(shelfHalf * 2f, top, z1 - z0), bottom: false);
                P.Box(glossy, f, new Vector3(0f, top - 0.012f, z1 + 0.008f), new Vector3(shelfHalf * 2f, 0.024f, 0.02f), AmusementPalette.Uv(GlossyColor.Brass));
            }
            float shelfBack = -(front + S.PrizeStepDepth * S.PrizeStepTops.Length);
            c.Solid("獎品台", f, new Vector3(0f, S.PrizeStepTops[2] / 2f, (shelfBack - front) / 2f), new Vector3(shelfHalf * 2f, S.PrizeStepTops[2], -front - shelfBack));
            // 最下層的正面：垂下來的布（直的褶子），下緣一條金色的穗
            Pleats(c.Mesh(m.Felt, at), f, -front + 0.03f, 0f, shelfHalf, 0.02f, S.PrizeStepTops[0] - 0.05f);
            P.Box(glossy, f, new Vector3(0f, 0.05f, -front + 0.07f), new Vector3(shelfHalf * 2f, 0.04f, 0.015f), AmusementPalette.Uv(GlossyColor.Brass));
            // 天花板的燈管（攤位裡面亮一點，獎品和牆看得清楚）
            c.Mesh(m.StallGlow, at).AddBox(f, new Vector3(0f, 2.62f, -0.5f), new Vector3(w - 0.6f, 0.03f, 0.05f));
            c.Mesh(m.StallGlow, at).AddBox(f, new Vector3(0f, 2.70f, shelfBack + 0.2f), new Vector3(w - 0.6f, 0.03f, 0.05f));
            // 獎品台後面的布幕（深紅，摺成直的褶子）
            Pleats(c.Mesh(m.Felt, at), f, -d + 0.12f, -0.12f, w / 2f - 0.12f, S.PrizeStepTops[2] - 0.05f, 2.4f);
            // 攤位裡面的燈泡（前後兩串，往下垂一點）
            AmusementParkLightPoints bulbs = c.StaticLights;
            bulbs.AddString(f.MultiplyPoint3x4(new Vector3(-w / 2f + 0.1f, 2.42f, -0.35f)), f.MultiplyPoint3x4(new Vector3(w / 2f - 0.1f, 2.42f, -0.35f)), 0.12f, 0.36f,
                S.BulbColor, 0.03f, 8f, 0.05f, 0.3f);
            bulbs.AddString(f.MultiplyPoint3x4(new Vector3(-w / 2f + 0.1f, 2.55f, shelfBack - 0.05f)), f.MultiplyPoint3x4(new Vector3(w / 2f - 0.1f, 2.55f, shelfBack - 0.05f)), 0.15f, 0.36f,
                S.BulbColor, 0.03f, 8f, 0.05f, 0.7f);
            // 槍台上的軟木塞盤（兩個，各在槍的旁邊）
            HomeStreetMeshBuilder matte = c.Mesh(m.Matte.Material, at);
            Vector3[] stands = { S.ShootingPlayer, S.ShootingHeroine };
            for (int i = 0; i < 2; i++)
            {
                float lx = f.inverse.MultiplyPoint3x4(stands[i]).x;
                Vector3 tray = new Vector3(lx + 0.24f, s.CounterHeight + 0.012f, -0.20f);
                P.Box(matte, f, tray, new Vector3(0.16f, 0.024f, 0.11f), AmusementPalette.Uv(MatteColor.WoodDark));
                System.Random r = c.Random;
                for (int k = 0; k < 9; k++)
                {
                    Vector3 cork = tray + new Vector3(AmusementParkContext.Range(r, -0.06f, 0.06f), 0.022f, AmusementParkContext.Range(r, -0.035f, 0.035f));
                    Vector3 axis = f.MultiplyVector(Quaternion.Euler(0f, AmusementParkContext.Range(r, 0f, 180f), 0f) * Vector3.right);
                    Vector3 wc = f.MultiplyPoint3x4(cork);
                    P.Cylinder(c.Mesh(m.Glossy.Material, at), wc - axis * 0.008f, wc + axis * 0.008f, 0.0085f, 0.0075f, 8, AmusementPalette.Uv(GlossyColor.Cork), true, true);
                }
                // 槍：獨立的物件（之後的任務會讓玩家拿起來）
                Vector3 gunLocal = new Vector3(lx, s.CounterHeight, -0.16f);
                result.CorkGuns = result.CorkGuns ?? new Transform[2];
                result.CorkGuns[i] = CorkGun(c, S.CorkGunNames[i], f.MultiplyPoint3x4(gunLocal), f.rotation * Quaternion.LookRotation(Vector3.back, Vector3.up));
            }
            // 獎品
            result.Prizes = Prizes(c, s, f, front);
            // 燈：攤位裡面的天花板往外照櫃檯和客人的臉（投影子），另一盞照獎品（不投影）
            c.Spot(c.Lights, ShootingFaceLightName, f.MultiplyPoint3x4(new Vector3(0f, 2.45f, -1.25f)), f.MultiplyVector(new Vector3(0f, -0.55f, 1f)),
                6.5f, 125f, 70f, 9f, WarmWhite, shadows: true);
            c.Spot(c.Lights, ShootingPrizeLightName, f.MultiplyPoint3x4(new Vector3(0f, 2.5f, -0.6f)), f.MultiplyVector(new Vector3(0f, -0.55f, -1f)),
                5f, 110f, 60f, 7f, WarmWhite, shadows: false);
        }

        /// <summary>
        /// 一把軟木塞槍（長 <see cref="AmusementParkSpec.CorkGunLength"/>）：原點在握把（槍托和機匣的交界），+Z 是槍管的方向、+Y 是上方。
        /// 平放在檯面上（側躺）。槍口有一個子物件（名稱加 <see cref="AmusementParkSpec.MuzzleSuffix"/>，forward 是射出去的方向），前端塞著一顆軟木塞。
        /// </summary>
        static Transform CorkGun(AmusementParkContext c, string name, Vector3 restOn, Quaternion facing)
        {
            AmusementParkMaterials m = c.M;
            var glossy = new HomeStreetMeshBuilder();
            Vector2 stock = AmusementPalette.Uv(GlossyColor.GunStock), metal = AmusementPalette.Uv(GlossyColor.GunBarrel), cork = AmusementPalette.Uv(GlossyColor.Cork);
            // 槍托（往後變高的木頭）、握把、機匣、槍管、槍管下的木頭護木、扳機護環
            glossy.AddHexahedron(new[]
            {
                new Vector3(-0.016f, -0.035f, -0.30f), new Vector3(0.016f, -0.035f, -0.30f), new Vector3(0.016f, -0.02f, 0f), new Vector3(-0.016f, -0.02f, 0f),
                new Vector3(-0.016f, 0.075f, -0.30f), new Vector3(0.016f, 0.075f, -0.30f), new Vector3(0.016f, 0.02f, 0f), new Vector3(-0.016f, 0.02f, 0f),
            });
            glossy.SetUvFrom(0, stock);
            int s1 = glossy.VertexCount;
            glossy.AddBox(new Vector3(0f, 0.005f, 0.05f), new Vector3(0.03f, 0.045f, 0.10f));
            glossy.SetUvFrom(s1, metal);
            int s2 = glossy.VertexCount;
            glossy.AddCylinder(new Vector3(0f, 0.012f, 0.10f), new Vector3(0f, 0.012f, S.CorkGunLength - 0.30f), 0.011f, 0.010f, 10, true, true);
            glossy.SetUvFrom(s2, metal);
            int s3 = glossy.VertexCount;
            glossy.AddBox(new Vector3(0f, -0.006f, 0.21f), new Vector3(0.026f, 0.022f, 0.18f));
            glossy.SetUvFrom(s3, stock);
            int s4 = glossy.VertexCount;
            glossy.AddTorus(Matrix4x4.TRS(new Vector3(0f, -0.03f, 0.03f), Quaternion.identity, Vector3.one), Vector3.zero, 0.018f, 0.003f, 12, 4);
            glossy.SetUvFrom(s4, metal);
            int s5 = glossy.VertexCount;
            float tip = S.CorkGunLength - 0.30f;
            glossy.AddCylinder(new Vector3(0f, 0.012f, tip), new Vector3(0f, 0.012f, tip + 0.016f), 0.0095f, 0.0085f, 10, false, true);
            glossy.SetUvFrom(s5, cork);
            Mesh mesh = c.Combine(name, new List<(Material, HomeStreetMeshBuilder)> { (m.Glossy.Material, glossy) }, out Material[] materials);

            var go = new GameObject(name);
            go.transform.SetParent(c.Props, false);
            // 側躺（往右轉 90 度），槍托那一側朝客人；原點是握把，放在檯面上（側躺時半寬 0.016 加一點）
            Quaternion lying = facing * Quaternion.Euler(0f, 0f, 90f);
            go.transform.SetPositionAndRotation(restOn + Vector3.up * 0.018f, lying);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            var muzzle = new GameObject(name + S.MuzzleSuffix).transform;
            muzzle.SetParent(go.transform, false);
            muzzle.localPosition = new Vector3(0f, 0.012f, tip + 0.016f);
            muzzle.localRotation = Quaternion.identity;
            return go.transform;
        }

        /// <summary>
        /// 獎品：三層、每層 6 個（群組 <see cref="AmusementParkSpec.PrizeGroupName"/>）。下層是小盆栽、蠟燭、小禮物盒、馬克杯；
        /// 中層是幾何形狀的擺飾（多面體、球、方塊的塔）和小抱枕；上層是抱枕、大禮物盒、盆栽。沒有玩偶、沒有字。
        /// </summary>
        static Transform Prizes(AmusementParkContext c, S.Stall s, Matrix4x4 f, float front)
        {
            var group = new GameObject(S.PrizeGroupName).transform;
            group.SetParent(c.Props, false);
            System.Random r = new System.Random(7031);
            for (int row = 0; row < S.PrizeStepTops.Length; row++)
            {
                float z = -(front + S.PrizeStepDepth * (row + 0.5f));
                for (int i = 0; i < S.PrizesPerRow; i++)
                {
                    float worldZ = Mathf.Lerp(S.PrizeRowZMin, S.PrizeRowZMax, (i + 0.5f) / S.PrizesPerRow);
                    float lx = f.inverse.MultiplyPoint3x4(new Vector3(s.FrontX, 0f, worldZ)).x;
                    Vector3 basePoint = f.MultiplyPoint3x4(new Vector3(lx, S.PrizeStepTops[row], z));
                    Prize(c, group, S.PrizeName(row + 1, i + 1), basePoint, f.rotation * Quaternion.Euler(0f, AmusementParkContext.Range(r, -12f, 12f), 0f), row, i, r);
                }
            }
            return group;
        }

        static void Prize(AmusementParkContext c, Transform group, string name, Vector3 basePoint, Quaternion rotation, int row, int index, System.Random r)
        {
            AmusementParkMaterials m = c.M;
            var glossy = new HomeStreetMeshBuilder();
            var matte = new HomeStreetMeshBuilder();
            int kind = (row * 3 + index) % 6;
            Vector2 G(GlossyColor g) => AmusementPalette.Uv(g);
            Vector2 M(MatteColor g) => AmusementPalette.Uv(g);
            GlossyColor[] ornaments = { GlossyColor.OrnamentCoral, GlossyColor.OrnamentTeal, GlossyColor.OrnamentGold, GlossyColor.OrnamentViolet, GlossyColor.OrnamentClear, GlossyColor.OrnamentGreen };
            MatteColor[] cushions = { MatteColor.CushionPink, MatteColor.CushionBlue, MatteColor.CushionYellow, MatteColor.CushionGreen };
            switch (row)
            {
                case 0:
                    switch (kind % 4)
                    {
                        case 0: // 小盆栽（多肉）
                            P.Cylinder(matte, Vector3.zero, Vector3.up * 0.08f, 0.045f, 0.055f, 12, M(MatteColor.Terracotta), true, true);
                            P.Blob(matte, Vector3.up * 0.10f, new Vector3(0.05f, 0.04f, 0.05f), 0.4f, r.Next(), M(MatteColor.Kiwi), 8, 5);
                            break;
                        case 1: // 蠟燭（奶油色，玻璃杯裝）
                            P.Cylinder(glossy, Vector3.zero, Vector3.up * 0.10f, 0.04f, 0.04f, 14, G(GlossyColor.OrnamentClear), true, true);
                            P.Cylinder(matte, Vector3.up * 0.005f, Vector3.up * 0.085f, 0.034f, 0.034f, 14, M(MatteColor.CrepeBatter), false, true);
                            break;
                        case 2: // 小禮物盒（緞帶）
                            P.Box(matte, Vector3.up * 0.05f, new Vector3(0.10f, 0.10f, 0.10f), M(r.Next(2) == 0 ? MatteColor.WrapBlue : MatteColor.WrapOrange), false);
                            P.Box(glossy, Vector3.up * 0.05f, new Vector3(0.104f, 0.104f, 0.02f), G(GlossyColor.PlasticRed), false);
                            P.Box(glossy, Vector3.up * 0.05f, new Vector3(0.02f, 0.104f, 0.104f), G(GlossyColor.PlasticRed), false);
                            P.Sphere(glossy, Vector3.up * 0.108f, new Vector3(0.03f, 0.014f, 0.02f), G(GlossyColor.PlasticRed), 8, 4);
                            break;
                        default: // 馬克杯
                            P.Cylinder(glossy, Vector3.zero, Vector3.up * 0.095f, 0.042f, 0.042f, 14, G(index % 2 == 0 ? GlossyColor.MugPink : GlossyColor.MugBlue), true, false);
                            glossy.AddTorus(Matrix4x4.TRS(new Vector3(0.05f, 0.05f, 0f), Quaternion.identity, Vector3.one), Vector3.zero, 0.022f, 0.006f, 10, 4);
                            glossy.SetUvFrom(glossy.VertexCount - 11 * 5, G(index % 2 == 0 ? GlossyColor.MugPink : GlossyColor.MugBlue));
                            P.Cylinder(matte, Vector3.up * 0.075f, Vector3.up * 0.09f, 0.036f, 0.036f, 14, M(MatteColor.Coffee), false, true);
                            break;
                    }
                    break;
                case 1:
                    switch (kind % 4)
                    {
                        case 0: // 多面體（立在小台座上）
                            P.Cylinder(glossy, Vector3.zero, Vector3.up * 0.03f, 0.035f, 0.035f, 12, G(GlossyColor.PaintBlack), true, true);
                            Octahedron(glossy, Vector3.up * 0.10f, 0.065f, G(ornaments[index % ornaments.Length]));
                            break;
                        case 1: // 球（立在小台座上）
                            P.Cylinder(glossy, Vector3.zero, Vector3.up * 0.025f, 0.03f, 0.03f, 12, G(GlossyColor.Brass), true, true);
                            P.Sphere(glossy, Vector3.up * 0.085f, Vector3.one * 0.06f, G(ornaments[(index + 2) % ornaments.Length]), 14, 8);
                            break;
                        case 2: // 方塊的塔（三塊疊起來，一塊一塊轉一點）
                            for (int k = 0; k < 3; k++)
                            {
                                float size = 0.075f - k * 0.015f;
                                glossy.AddBoxUv(Matrix4x4.TRS(Vector3.up * (0.0375f + k * 0.065f), Quaternion.Euler(0f, k * 25f, 0f), Vector3.one), Vector3.zero,
                                    Vector3.one * size, G(ornaments[(index + k) % ornaments.Length]));
                            }
                            break;
                        default: // 小抱枕
                            Pillow(matte, Vector3.up * 0.07f, new Vector3(0.10f, 0.07f, 0.035f), M(cushions[index % cushions.Length]));
                            break;
                    }
                    break;
                default:
                    switch (kind % 3)
                    {
                        case 0: // 抱枕
                            Pillow(matte, Vector3.up * 0.12f, new Vector3(0.16f, 0.12f, 0.055f), M(cushions[index % cushions.Length]));
                            break;
                        case 1: // 大禮物盒
                            P.Box(matte, Vector3.up * 0.09f, new Vector3(0.18f, 0.18f, 0.14f), M(index % 2 == 0 ? MatteColor.WrapOrange : MatteColor.WrapBlue), false);
                            P.Box(glossy, Vector3.up * 0.09f, new Vector3(0.184f, 0.184f, 0.03f), G(GlossyColor.OrnamentGold), false);
                            P.Box(glossy, Vector3.up * 0.09f, new Vector3(0.03f, 0.184f, 0.144f), G(GlossyColor.OrnamentGold), false);
                            P.Sphere(glossy, Vector3.up * 0.19f, new Vector3(0.05f, 0.02f, 0.03f), G(GlossyColor.OrnamentGold), 8, 4);
                            break;
                        default: // 盆栽（觀葉植物）
                            P.Cylinder(matte, Vector3.zero, Vector3.up * 0.12f, 0.06f, 0.075f, 14, M(MatteColor.PotWhite), true, true);
                            for (int k = 0; k < 4; k++)
                                P.Blob(matte, new Vector3(Mathf.Cos(k * 1.7f) * 0.04f, 0.17f + k * 0.025f, Mathf.Sin(k * 1.7f) * 0.04f), new Vector3(0.06f, 0.045f, 0.06f), 0.35f, r.Next(),
                                    M(MatteColor.ClothOlive), 8, 5);
                            break;
                    }
                    break;
            }
            var parts = new List<(Material, HomeStreetMeshBuilder)> { (m.Glossy.Material, glossy), (m.Matte.Material, matte) };
            Mesh mesh = c.Combine(name, parts, out Material[] materials);
            var go = new GameObject(name);
            go.transform.SetParent(group, false);
            go.transform.SetPositionAndRotation(basePoint, rotation);
            go.transform.localScale = Vector3.one * S.PrizeScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = materials;
        }

        /// <summary>
        /// 抱枕：中間鼓起來、四個角尖尖的（像真的抱枕那樣塞滿棉花）。half 是半寬、半高、中間的半厚；立著放（+Z 朝客人）。
        /// </summary>
        static void Pillow(HomeStreetMeshBuilder mesh, Vector3 center, Vector3 half, Vector2 uv)
        {
            const int n = 8;
            var surface = new Vector3[n + 1, n + 1, 2];
            for (int i = 0; i <= n; i++)
                for (int j = 0; j <= n; j++)
                {
                    float u = (float)i / n * 2f - 1f, v = (float)j / n * 2f - 1f;
                    // 邊緣往裡縮一點（抱枕的邊是弧形的），中間最厚
                    float bulge = (1f - u * u) * (1f - v * v);
                    float x = u * half.x * (1f - 0.08f * (1f - v * v)), y = v * half.y * (1f - 0.08f * (1f - u * u));
                    float z = half.z * Mathf.Sqrt(Mathf.Max(bulge, 0f)) + 0.004f;
                    surface[i, j, 0] = center + new Vector3(x, y, z);
                    surface[i, j, 1] = center + new Vector3(x, y, -z);
                }
            int start = mesh.VertexCount;
            for (int s = 0; s < 2; s++)
            {
                Vector3 facing = s == 0 ? Vector3.forward : Vector3.back;
                for (int i = 0; i < n; i++)
                    for (int j = 0; j < n; j++)
                        ParkParts.Quad(mesh, surface[i, j, s], surface[i + 1, j, s], surface[i + 1, j + 1, s], surface[i, j + 1, s],
                            facing + (surface[i, j, s] + surface[i + 1, j + 1, s]) / 2f - center);
            }
            mesh.SetUvFrom(start, uv);
        }

        static void Octahedron(HomeStreetMeshBuilder mesh, Vector3 center, float radius, Vector2 uv)
        {
            int start = mesh.VertexCount;
            Vector3 top = center + Vector3.up * radius * 1.3f, bottom = center + Vector3.down * radius * 1.3f;
            var ring = new Vector3[4];
            for (int k = 0; k < 4; k++) ring[k] = center + new Vector3(Mathf.Cos(k * Mathf.PI / 2f + 0.4f), 0f, Mathf.Sin(k * Mathf.PI / 2f + 0.4f)) * radius;
            for (int k = 0; k < 4; k++)
            {
                Vector3 a = ring[k], b = ring[(k + 1) % 4];
                ParkParts.Triangle(mesh, a, b, top, (a + b) / 2f - center + Vector3.up * 0.3f);
                ParkParts.Triangle(mesh, b, a, bottom, (a + b) / 2f - center + Vector3.down * 0.3f);
            }
            mesh.SetUvFrom(start, uv);
        }

        /// <summary>直褶的布幕：x 從 −halfWidth 到 halfWidth、在 z 前後 ±0.04 鋸齒，高從 y0 到 y1（攤位座標）。</summary>
        static void Pleats(HomeStreetMeshBuilder mesh, Matrix4x4 f, float z, float zFace, float halfWidth, float y0, float y1)
        {
            int folds = Mathf.RoundToInt(halfWidth * 2f / 0.12f);
            for (int i = 0; i < folds; i++)
            {
                float x0 = -halfWidth + i * halfWidth * 2f / folds, x1 = x0 + halfWidth * 2f / folds;
                float zA = z + (i % 2 == 0 ? 0.04f : -0.04f), zB = z + (i % 2 == 0 ? -0.04f : 0.04f);
                Vector3 a = f.MultiplyPoint3x4(new Vector3(x0, y0, zA)), b = f.MultiplyPoint3x4(new Vector3(x1, y0, zB));
                Vector3 cTop = f.MultiplyPoint3x4(new Vector3(x1, y1, zB)), d = f.MultiplyPoint3x4(new Vector3(x0, y1, zA));
                ParkParts.Quad(mesh, a, b, cTop, d, f.MultiplyVector(Vector3.forward));
            }
        }

        // ---- 可麗餅攤 ----

        static void CrepeInterior(AmusementParkContext c, ref Result result)
        {
            AmusementParkMaterials m = c.M;
            S.Stall s = S.CrepeStand;
            Matrix4x4 f = Frame(s);
            Vector3 at = At(s);
            float w = s.Width, d = s.Depth;
            c.Mesh(m.CounterTop, at).AddBox(f, new Vector3(0f, 0.01f, -(s.CounterDepth + d) / 2f), new Vector3(w - 0.16f, 0.02f, d - s.CounterDepth), bottom: false);
            HomeStreetMeshBuilder steel = c.Mesh(m.Stainless, at);
            HomeStreetMeshBuilder matte = c.Mesh(m.Matte.Material, at);
            HomeStreetMeshBuilder glossy = c.Mesh(m.Glossy.Material, at);
            // 工作台（不鏽鋼，高 0.85）：櫃檯後面 0.2 公尺
            float wz0 = -1.35f, wz1 = -0.75f, wh = S.WorkCounterHeight;
            steel.AddBox(f, new Vector3(0f, wh / 2f, (wz0 + wz1) / 2f), new Vector3(w - 0.24f, wh, wz1 - wz0), bottom: false);
            c.Solid("可麗餅攤的工作台", f, new Vector3(0f, wh / 2f, (wz0 + wz1) / 2f), new Vector3(w - 0.24f, wh, wz1 - wz0));
            // 兩面鐵板：不鏽鋼的底座、黑色的圓形鐵板（φ0.40）；第一面正在煎一張麵皮
            for (int i = 0; i < S.Griddles.Length; i++)
            {
                Vector3 g = f.inverse.MultiplyPoint3x4(S.Griddles[i]);
                steel.AddBox(f, new Vector3(g.x, wh + 0.04f, g.z), new Vector3(0.46f, 0.08f, 0.46f));
                Vector3 center = f.MultiplyPoint3x4(new Vector3(g.x, wh + 0.08f, g.z));
                P.Cylinder(glossy, center, center + Vector3.up * 0.02f, S.GriddleDiameter / 2f, S.GriddleDiameter / 2f, 32, AmusementPalette.Uv(GlossyColor.GriddleBlack), false, true);
                if (i == 0)
                    P.Cylinder(matte, center + Vector3.up * 0.02f, center + Vector3.up * 0.023f, 0.175f, 0.175f, 32, AmusementPalette.Uv(MatteColor.CrepeBatter), false, true);
                // 旋鈕
                P.Cylinder(glossy, f.MultiplyPoint3x4(new Vector3(g.x, wh + 0.04f, g.z + 0.235f)), f.MultiplyPoint3x4(new Vector3(g.x, wh + 0.04f, g.z + 0.255f)), 0.015f, 0.015f, 10,
                    AmusementPalette.Uv(GlossyColor.PaintBlack), false, true);
            }
            // 麵糊的桶（附湯杓）、鮮奶油的大碗、四盤水果、巧克力醬的擠壓罐、T 字形的推麵棒
            Vector3 L(float x, float y, float z) => f.MultiplyPoint3x4(new Vector3(x, y, z));
            P.Cylinder(steel, L(1.05f, wh, -1.05f), L(1.05f, wh + 0.18f, -1.05f), 0.10f, 0.11f, 20, AmusementPalette.Uv(0), false, false);
            P.Cylinder(matte, L(1.05f, wh + 0.13f, -1.05f), L(1.05f, wh + 0.135f, -1.05f), 0.10f, 0.10f, 20, AmusementPalette.Uv(MatteColor.CrepeBatter), false, true);
            P.Cylinder(steel, L(1.05f, wh + 0.12f, -1.05f), L(1.12f, wh + 0.30f, -1.02f), 0.008f, 0.008f, 6, AmusementPalette.Uv(0), true, true);
            P.Cylinder(glossy, L(-1.05f, wh, -0.9f), L(-1.05f, wh + 0.09f, -0.9f), 0.07f, 0.13f, 20, AmusementPalette.Uv(GlossyColor.PlasticWhite), true, false);
            P.Blob(matte, L(-1.05f, wh + 0.10f, -0.9f), new Vector3(0.10f, 0.05f, 0.10f), 0.25f, 11, AmusementPalette.Uv(MatteColor.WhippedCream), 12, 6);
            MatteColor[] fruits = { MatteColor.Strawberry, MatteColor.Banana, MatteColor.Kiwi, MatteColor.Blueberry };
            for (int i = 0; i < fruits.Length; i++)
            {
                Vector3 tray = new Vector3(-0.92f + i * 0.19f + 0.55f, wh + 0.02f, -0.86f);
                P.Box(glossy, f, tray, new Vector3(0.17f, 0.04f, 0.11f), AmusementPalette.Uv(GlossyColor.PlasticWhite), false);
                System.Random r = c.Random;
                for (int k = 0; k < 7; k++)
                {
                    Vector3 p = tray + new Vector3(AmusementParkContext.Range(r, -0.06f, 0.06f), 0.03f, AmusementParkContext.Range(r, -0.035f, 0.035f));
                    float size = fruits[i] == MatteColor.Blueberry ? 0.013f : 0.022f;
                    P.Sphere(matte, f.MultiplyPoint3x4(p), new Vector3(size, size * 0.7f, size), AmusementPalette.Uv(fruits[i]), 6, 3);
                }
            }
            P.Cylinder(glossy, L(0.88f, wh, -0.82f), L(0.88f, wh + 0.17f, -0.82f), 0.03f, 0.03f, 12, AmusementPalette.Uv(GlossyColor.PaintBlack), false, true);
            P.Cylinder(glossy, L(0.88f, wh + 0.17f, -0.82f), L(0.88f, wh + 0.21f, -0.82f), 0.012f, 0.004f, 8, AmusementPalette.Uv(GlossyColor.PlasticRed), false, true);
            P.Box(matte, f, new Vector3(0.10f, wh + 0.01f, -1.22f), new Vector3(0.22f, 0.012f, 0.03f), AmusementPalette.Uv(MatteColor.WoodDark));
            P.Box(matte, f, new Vector3(0.10f, wh + 0.01f, -1.12f), new Vector3(0.02f, 0.012f, 0.18f), AmusementPalette.Uv(MatteColor.WoodDark));
            // 後面的架子：小冰箱、一疊包裝紙、紙箱
            HomeStreetMeshBuilder panel = c.Mesh(m.StallPanel, at);
            panel.AddBox(f, new Vector3(-1.0f, 0.45f, -d + 0.35f), new Vector3(0.7f, 0.9f, 0.55f), bottom: false);
            P.Box(glossy, f, new Vector3(-1.0f, 0.62f, -d + 0.63f), new Vector3(0.02f, 0.2f, 0.02f), AmusementPalette.Uv(GlossyColor.Chrome));
            P.Box(matte, f, new Vector3(0.45f, 0.9f, -d + 0.30f), new Vector3(1.4f, 0.03f, 0.40f), AmusementPalette.Uv(MatteColor.WoodDark));
            P.Box(matte, f, new Vector3(0.45f, 1.5f, -d + 0.22f), new Vector3(1.4f, 0.03f, 0.26f), AmusementPalette.Uv(MatteColor.WoodDark));
            for (int k = 0; k < 4; k++)
                P.Box(matte, f, new Vector3(0.05f + k * 0.3f, 1.08f, -d + 0.30f), new Vector3(0.26f, 0.34f, 0.32f), AmusementPalette.Uv(MatteColor.Cardboard));
            for (int k = 0; k < 3; k++)
                P.Cylinder(matte, L(0.2f + k * 0.35f, 1.515f, -d + 0.22f), L(0.2f + k * 0.35f, 1.70f, -d + 0.22f), 0.07f, 0.08f, 14,
                    AmusementPalette.Uv(k == 1 ? MatteColor.WrapBlue : MatteColor.WrapOrange), false, true);
            c.Solid("可麗餅攤的架子", f, new Vector3(-1.0f, 0.45f, -d + 0.35f), new Vector3(0.7f, 0.9f, 0.55f));
            // 側牆上的價目板：只有圖案（六個可麗餅的小圖、旁邊幾個色點），沒有字
            MenuBoard(c, f, s, new Vector3(-w / 2f + 0.09f, 1.65f, -0.62f), Vector3.right);

            // 櫃檯上一排做好的樣品（6 個，立在鐵絲的架子上），透明的蓋子
            float ch = s.CounterHeight;
            for (int i = 0; i < S.CrepeSampleCount; i++)
            {
                float x = -1.45f + i * 0.17f;
                Vector3 holder = new Vector3(x, ch, -0.27f);
                P.Cylinder(c.Mesh(m.Stainless, at), f.MultiplyPoint3x4(holder), f.MultiplyPoint3x4(holder + Vector3.up * 0.10f), 0.006f, 0.006f, 5, AmusementPalette.Uv(0), false, false);
                glossy.AddTorus(Matrix4x4.TRS(f.MultiplyPoint3x4(holder + Vector3.up * 0.10f), f.rotation * Quaternion.Euler(0f, 0f, 90f), Vector3.one), Vector3.zero, 0.032f, 0.004f, 12, 4);
                glossy.SetUvFrom(glossy.VertexCount - 13 * 5, AmusementPalette.Uv(GlossyColor.Chrome));
                CrepeCone(matte, f.MultiplyPoint3x4(holder + Vector3.up * 0.06f), f.rotation, i, c.Random);
            }
            c.Mesh(m.Glass, at).AddBox(f, new Vector3(-1.02f, ch + 0.16f, -0.27f), new Vector3(1.04f, 0.32f, 0.34f));
            P.Box(glossy, f, new Vector3(-1.02f, ch + 0.005f, -0.27f), new Vector3(1.06f, 0.01f, 0.36f), AmusementPalette.Uv(GlossyColor.Chrome));
            // 拿在手上的兩個可麗餅（獨立的物件，建好時關著；放在櫃檯右邊的出餐處）
            result.HandCrepes = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                var builder = new HomeStreetMeshBuilder();
                CrepeCone(builder, Vector3.zero, Quaternion.identity, i * 3 + 1, new System.Random(400 + i), grip: true);
                Mesh mesh = c.Combine(S.HandCrepeNames[i], new List<(Material, HomeStreetMeshBuilder)> { (m.Matte.Material, builder) }, out Material[] materials);
                var go = new GameObject(S.HandCrepeNames[i]);
                go.transform.SetParent(c.Props, false);
                go.transform.SetPositionAndRotation(f.MultiplyPoint3x4(new Vector3(0.75f + i * 0.2f, ch + 0.12f, -0.22f)), f.rotation);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = materials;
                go.SetActive(false);
                result.HandCrepes[i] = go.transform;
            }
            // 天花板的燈管（攤位裡面亮一點：工作台、後面的架子看得清楚）
            c.Mesh(m.StallGlow, at).AddBox(f, new Vector3(0f, 2.62f, -0.55f), new Vector3(w - 0.6f, 0.03f, 0.05f));
            c.Mesh(m.StallGlow, at).AddBox(f, new Vector3(0f, 2.62f, -1.9f), new Vector3(w - 0.6f, 0.03f, 0.05f));
            c.Spot(c.Lights, CrepeLightName, f.MultiplyPoint3x4(new Vector3(0f, 2.45f, -1.15f)), f.MultiplyVector(new Vector3(0f, -0.6f, 1f)), 7f, 140f, 80f, 11f, WarmWhite, shadows: true);
            // 攤位裡面的燈（工作台、後面的架子；也從前面照到客人的臉）
            c.Point(c.Lights, CrepeFillLightName, f.MultiplyPoint3x4(new Vector3(0f, 2.3f, -1.6f)), 3.6f, 1.8f, WarmWhite);
        }

        /// <summary>
        /// 一個捲成錐狀的可麗餅：包裝紙的錐（下面尖）、露出來的麵皮的邊、上面一團鮮奶油和水果、淋一點巧克力。
        /// at 是錐的中段（立在架子上）；grip = true 時原點在手握的地方（錐的下段），+Y 往上。
        /// </summary>
        public static void CrepeCone(HomeStreetMeshBuilder mesh, Vector3 at, Quaternion rotation, int variant, System.Random r, bool grip = false)
        {
            Vector3 o = grip ? at + rotation * Vector3.down * 0.02f : at;
            Vector3 up = rotation * Vector3.up;
            Vector3 Q(float x, float y, float z) => o + rotation * new Vector3(x, y, z);
            MatteColor wrap = variant % 2 == 0 ? MatteColor.WrapOrange : MatteColor.WrapBlue;
            // 包裝紙：從尖端（下）到開口（上，半徑 0.045）
            P.Cylinder(mesh, Q(0f, -0.07f, 0f), Q(0f, 0.07f, 0f), 0.004f, 0.045f, 14, AmusementPalette.Uv(wrap), false, false);
            // 麵皮的邊（比包裝紙高一點，微微外翻）
            P.Cylinder(mesh, Q(0f, 0.06f, 0f), Q(0f, 0.095f, 0f), 0.044f, 0.05f, 14, AmusementPalette.Uv(MatteColor.CrepeBatter), false, false);
            // 鮮奶油
            P.Blob(mesh, Q(0f, 0.105f, 0f), new Vector3(0.042f, 0.03f, 0.042f), 0.3f, r.Next(), AmusementPalette.Uv(MatteColor.WhippedCream), 9, 5);
            // 水果（照口味：草莓、香蕉、奇異果、藍莓）
            MatteColor[][] flavors =
            {
                new[] { MatteColor.Strawberry, MatteColor.Strawberry, MatteColor.Strawberry },
                new[] { MatteColor.Banana, MatteColor.Banana, MatteColor.Chocolate },
                new[] { MatteColor.Kiwi, MatteColor.Strawberry, MatteColor.Banana },
                new[] { MatteColor.Blueberry, MatteColor.Blueberry, MatteColor.Strawberry },
            };
            MatteColor[] flavor = flavors[variant % flavors.Length];
            for (int k = 0; k < flavor.Length; k++)
            {
                float a = k * 2.1f + variant;
                Vector3 p = Q(Mathf.Cos(a) * 0.022f, 0.125f + (k % 2) * 0.008f, Mathf.Sin(a) * 0.022f);
                float size = flavor[k] == MatteColor.Blueberry ? 0.009f : 0.015f;
                P.Sphere(mesh, p, new Vector3(size, size * 0.8f, size), AmusementPalette.Uv(flavor[k]), 6, 3);
            }
            if (flavor[2] == MatteColor.Chocolate || variant % 3 == 0)
                P.Blob(mesh, Q(0f, 0.128f, 0f), new Vector3(0.03f, 0.006f, 0.03f), 0.5f, r.Next(), AmusementPalette.Uv(MatteColor.Chocolate), 7, 3);
        }

        /// <summary>價目板（沒有字）：黑板的底、木框，六個可麗餅的小圖（三角形的錐和上面的圓），旁邊一排色點代表價錢的高低。</summary>
        static void MenuBoard(AmusementParkContext c, Matrix4x4 f, S.Stall s, Vector3 local, Vector3 normalLocal)
        {
            HomeStreetMeshBuilder mesh = c.Mesh(c.M.Matte.Material, At(s));
            Quaternion q = Quaternion.LookRotation(normalLocal, Vector3.up);
            Matrix4x4 b = f * Matrix4x4.TRS(local, q, Vector3.one);
            P.Box(mesh, b, Vector3.zero, new Vector3(0.62f, 0.50f, 0.03f), AmusementPalette.Uv(MatteColor.WoodDark));
            P.Box(mesh, b, new Vector3(0f, 0f, 0.016f), new Vector3(0.56f, 0.44f, 0.004f), AmusementPalette.Uv(MatteColor.Chalkboard));
            MatteColor[] tops = { MatteColor.Strawberry, MatteColor.Banana, MatteColor.Kiwi, MatteColor.Blueberry, MatteColor.Chocolate, MatteColor.WhippedCream };
            for (int i = 0; i < 6; i++)
            {
                float x = -0.19f + (i % 3) * 0.13f, y = 0.09f - (i / 3) * 0.19f;
                int start = mesh.VertexCount;
                Vector3 tip = b.MultiplyPoint3x4(new Vector3(x, y - 0.06f, 0.02f));
                Vector3 l = b.MultiplyPoint3x4(new Vector3(x - 0.035f, y + 0.02f, 0.02f)), rr = b.MultiplyPoint3x4(new Vector3(x + 0.035f, y + 0.02f, 0.02f));
                ParkParts.Triangle(mesh, l, rr, tip, b.MultiplyVector(Vector3.forward));
                mesh.SetUvFrom(start, AmusementPalette.Uv(MatteColor.CrepeBatter));
                P.Sphere(mesh, b.MultiplyPoint3x4(new Vector3(x, y + 0.035f, 0.02f)), new Vector3(0.03f, 0.022f, 0.004f), AmusementPalette.Uv(tops[i]), 8, 4);
                for (int k = 0; k <= i % 3; k++)
                    P.Sphere(mesh, b.MultiplyPoint3x4(new Vector3(x + 0.045f, y - 0.03f + k * 0.022f, 0.02f)), new Vector3(0.007f, 0.007f, 0.003f),
                        AmusementPalette.Uv(MatteColor.LightboxWhite), 5, 3);
            }
        }

        // ---- 熱飲攤 ----

        static void DrinkInterior(AmusementParkContext c)
        {
            AmusementParkMaterials m = c.M;
            S.Stall s = S.DrinkKiosk;
            Matrix4x4 f = Frame(s);
            Vector3 at = At(s);
            float d = s.Depth, ch = s.CounterHeight;
            HomeStreetMeshBuilder steel = c.Mesh(m.Stainless, at);
            HomeStreetMeshBuilder glossy = c.Mesh(m.Glossy.Material, at);
            HomeStreetMeshBuilder matte = c.Mesh(m.Matte.Material, at);
            // 後面的台子：兩個保溫桶、一台咖啡機、一疊紙杯
            c.Mesh(m.StallPanel, at).AddBox(f, new Vector3(0f, 0.45f, -d + 0.35f), new Vector3(s.Width - 0.24f, 0.9f, 0.55f), bottom: false);
            for (int i = 0; i < 2; i++)
            {
                Vector3 b = f.MultiplyPoint3x4(new Vector3(-0.7f + i * 0.45f, 0.9f, -d + 0.35f));
                P.Cylinder(steel, b, b + Vector3.up * 0.42f, 0.14f, 0.14f, 20, AmusementPalette.Uv(0), false, true);
                P.Cylinder(glossy, b + Vector3.up * 0.06f, b + Vector3.up * 0.06f + f.MultiplyVector(Vector3.forward) * 0.18f, 0.012f, 0.012f, 8, AmusementPalette.Uv(GlossyColor.PaintBlack), false, true);
            }
            P.Box(glossy, f, new Vector3(0.55f, 1.15f, -d + 0.38f), new Vector3(0.45f, 0.5f, 0.42f), AmusementPalette.Uv(GlossyColor.PaintRed));
            P.Box(glossy, f, new Vector3(0.55f, 1.12f, -d + 0.60f), new Vector3(0.30f, 0.14f, 0.02f), AmusementPalette.Uv(GlossyColor.PaintBlack));
            for (int k = 0; k < 3; k++)
            {
                Vector3 b = f.MultiplyPoint3x4(new Vector3(-0.95f + k * 0.12f, ch, -0.25f));
                P.Cylinder(matte, b, b + Vector3.up * (0.16f + k * 0.04f), 0.035f, 0.042f, 12, AmusementPalette.Uv(MatteColor.Ceramic), false, true);
            }
            c.Solid("熱飲攤的台子", f, new Vector3(0f, 0.45f, -d + 0.35f), new Vector3(s.Width - 0.24f, 0.9f, 0.55f));
            c.Mesh(m.StallGlow, at).AddBox(f, new Vector3(0f, 2.22f, -0.3f), new Vector3(s.Width - 0.5f, 0.03f, 0.05f));
            c.Point(c.Lights, DrinkLightName, f.MultiplyPoint3x4(new Vector3(0f, 2.1f, -0.6f)), 4.5f, 2.2f, WarmWhite);
        }

        // ---- 紀念品攤 ----

        static void GoodsInterior(AmusementParkContext c)
        {
            AmusementParkMaterials m = c.M;
            S.Stall s = S.GoodsKiosk;
            Matrix4x4 f = Frame(s);
            Vector3 at = At(s);
            float d = s.Depth, w = s.Width;
            HomeStreetMeshBuilder glossy = c.Mesh(m.Glossy.Material, at);
            HomeStreetMeshBuilder matte = c.Mesh(m.Matte.Material, at);
            System.Random r = c.Random;
            // 後牆的三層架子
            for (int k = 0; k < 3; k++)
            {
                float y = 1.0f + k * 0.42f;
                P.Box(matte, f, new Vector3(0f, y, -d + 0.25f), new Vector3(w - 0.3f, 0.03f, 0.32f), AmusementPalette.Uv(MatteColor.WoodDark));
                for (int i = 0; i < 6; i++)
                {
                    Vector3 p = new Vector3(-0.95f + i * 0.38f, y + 0.015f, -d + 0.25f);
                    switch ((i + k) % 4)
                    {
                        case 0:
                            P.Cylinder(glossy, f.MultiplyPoint3x4(p), f.MultiplyPoint3x4(p + Vector3.up * 0.10f), 0.045f, 0.045f, 12,
                                AmusementPalette.Uv(i % 2 == 0 ? GlossyColor.MugPink : GlossyColor.MugBlue), false, true);
                            break;
                        case 1:
                            P.Blob(matte, f.MultiplyPoint3x4(p + Vector3.up * 0.10f), new Vector3(0.13f, 0.10f, 0.05f), 0.12f, r.Next(),
                                AmusementPalette.Uv(i % 2 == 0 ? MatteColor.CushionBlue : MatteColor.CushionYellow), 10, 6);
                            break;
                        case 2:
                            P.Cylinder(matte, f.MultiplyPoint3x4(p), f.MultiplyPoint3x4(p + Vector3.up * 0.09f), 0.045f, 0.055f, 12, AmusementPalette.Uv(MatteColor.Terracotta), false, true);
                            P.Blob(matte, f.MultiplyPoint3x4(p + Vector3.up * 0.13f), new Vector3(0.06f, 0.05f, 0.06f), 0.35f, r.Next(), AmusementPalette.Uv(MatteColor.ClothOlive), 8, 5);
                            break;
                        default:
                            P.Box(matte, f, p + Vector3.up * 0.06f, new Vector3(0.14f, 0.12f, 0.10f), AmusementPalette.Uv(MatteColor.WrapBlue), false);
                            break;
                    }
                }
            }
            // 櫃檯上：一個放小東西的木盤（幾顆彩色的玻璃珠擺飾）
            P.Box(matte, f, new Vector3(0.35f, s.CounterHeight + 0.01f, -0.22f), new Vector3(0.5f, 0.02f, 0.26f), AmusementPalette.Uv(MatteColor.WoodDark));
            GlossyColor[] beads = { GlossyColor.OrnamentCoral, GlossyColor.OrnamentTeal, GlossyColor.OrnamentGold, GlossyColor.OrnamentViolet };
            for (int k = 0; k < 8; k++)
                P.Sphere(glossy, f.MultiplyPoint3x4(new Vector3(0.15f + (k % 4) * 0.13f, s.CounterHeight + 0.045f, -0.28f + (k / 4) * 0.12f)), Vector3.one * 0.025f,
                    AmusementPalette.Uv(beads[k % beads.Length]), 10, 6);
            c.Mesh(m.StallGlow, at).AddBox(f, new Vector3(0f, 2.22f, -0.3f), new Vector3(w - 0.5f, 0.03f, 0.05f));
            c.Point(c.Lights, GoodsLightName, f.MultiplyPoint3x4(new Vector3(0f, 2.1f, -0.7f)), 4.5f, 2.2f, WarmWhite);
        }
    }
}
