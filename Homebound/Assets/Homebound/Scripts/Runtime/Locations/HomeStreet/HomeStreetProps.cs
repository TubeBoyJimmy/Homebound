using System.Collections.Generic;
using UnityEngine;
using Homebound.Runtime.Interactables;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 街道設施：
    /// <list type="bullet">
    /// <item>電線桿（混凝土桿，往上變細）：橫擔與礙子、低壓線的橫擔、電信電纜的吊架、腳踏釘、部分有柱上變壓器；
    /// 架空線（高壓 3 條、低壓 2 條、電信 2 條，中間往下垂），以及拉到各戶屋簷下的引込線。</item>
    /// <item>LED 防犯燈：裝在電線桿上、伸向路中央，地上一圈光池（真的聚光燈，會投影）。</item>
    /// <item>T 字路口的反射鏡：橘色柱子、雙面圓鏡；路口前的黃色菱形警告標誌（只有圖形）。</item>
    /// <item>電線桿上沒有字的牌子：號碼牌、住址牌、纏繞的廣告（只有色塊）；轉角的兩根拉支線（下段套著黃色護套）。</item>
    /// <item>自動販賣機 3 台（白、銀、炭灰，沒有品牌）和空罐回收箱；第 1 台的選擇鈕是 <see cref="PressButton"/>「自動販賣機」。</item>
    /// <item>自行車（菜籃車）的形狀，給停車場、車棚、各戶的院子用（車子見 <see cref="HomeStreetCars"/>）。</item>
    /// </list>
    /// </summary>
    public static class HomeStreetProps
    {
        /// <summary>防犯燈的顏色（LED 晝白色，約 5000 K）。</summary>
        public static readonly Color LampColor = new Color(0.88f, 0.94f, 1f);

        const float HighVoltageY = 11.25f;
        const float LowVoltageY = 9.75f;
        const float TelecomY = 6.6f;

        public static PressButton Build(HomeStreetContext c)
        {
            BuildPolesAndWires(c);
            CurveMirror(c);
            GarbageStation(c);
            return VendingCorner(c);
        }

        /// <summary>
        /// 垃圾集中點（可以摺起來的綠色鐵網箱，放在岔路北側的牆邊；不在可以走的範圍裡）。
        /// </summary>
        static void GarbageStation(HomeStreetContext c)
        {
            HomeStreetMaterials m = c.M;
            const float x0 = -9.0f, x1 = -7.6f, z0 = 19.22f, z1 = 19.96f, top = 0.95f;
            var at = new Vector3((x0 + x1) / 2f, 0f, (z0 + z1) / 2f);
            HomeStreetMeshBuilder cage = c.Mesh(m.CageGreen, at);
            foreach (float x in new[] { x0, x1 - 0.04f })
                foreach (float z in new[] { z0, z1 - 0.04f })
                    cage.AddBoxMinMax(x, x + 0.04f, 0f, top, z, z + 0.04f, bottom: false);
            cage.AddBoxMinMax(x0, x1, top - 0.03f, top, z0, z1);
            cage.AddBoxMinMax(x0, x1, 0.05f, 0.08f, z0, z0 + 0.03f);
            for (float x = x0 + 0.08f; x < x1 - 0.04f; x += 0.08f)
                cage.AddBoxMinMax(x - 0.006f, x + 0.006f, 0.08f, top - 0.03f, z0, z0 + 0.012f, bottom: false);
            for (float z = z0 + 0.08f; z < z1 - 0.04f; z += 0.08f)
            {
                cage.AddBoxMinMax(x0, x0 + 0.012f, 0.08f, top - 0.03f, z - 0.006f, z + 0.006f, bottom: false);
                cage.AddBoxMinMax(x1 - 0.012f, x1, 0.08f, top - 0.03f, z - 0.006f, z + 0.006f, bottom: false);
            }
            c.BoxCollider("GarbageStation", at + Vector3.up * (top / 2f), new Vector3(x1 - x0, top, z1 - z0));
        }

        /// <summary>禁止停車的標誌：綁在 T 字路口那根電線桿上、朝車站方向（只有圖形）。</summary>
        static void NoParkingSign(HomeStreetContext c, Pole p)
        {
            HomeStreetMaterials m = c.M;
            Vector3 center = p.Base + new Vector3(-0.05f, 2.5f, -HomeStreetSpec.UtilityPoleBaseRadius - 0.05f);
            c.Mesh(m.NoParkingSign, center).AddDisc(center, Vector3.back, 0.3f, 24);
            c.Mesh(m.MetalDark, center).AddCylinder(center + Vector3.forward * 0.005f, center + Vector3.forward * 0.02f, 0.3f, 0.3f, 24, false, false);
            c.Mesh(m.MetalDark, center).AddBox(center + new Vector3(0f, 0f, 0.06f), new Vector3(0.06f, 0.18f, 0.1f));
        }

        // ---- 電線桿上的牌子、支線、警告標誌 ----

        static Vector2 Uv(HomeStreetColor color) => HomeStreetPalette.Uv((int)color);

        /// <summary>電線桿在高度 y 的半徑（往上變細）。</summary>
        static float PoleRadius(float y) =>
            Mathf.Lerp(HomeStreetSpec.UtilityPoleBaseRadius, HomeStreetSpec.UtilityPoleTopRadius, y / HomeStreetSpec.UtilityPoleHeight);

        /// <summary>貼在電線桿朝 toward 那一面的平板（中心高度 y、寬、高），調色盤的顏色。</summary>
        static void PolePlate(HomeStreetContext c, Pole p, Vector3 toward, float y, float width, float height, float outset, HomeStreetColor color)
        {
            Vector3 center = p.Base + Vector3.up * y + toward * (PoleRadius(y) + outset);
            Matrix4x4 f = Matrix4x4.TRS(center, Quaternion.LookRotation(toward, Vector3.up), Vector3.one);
            c.Mesh(c.M.Props.Material, center).AddBoxUv(f, Vector3.zero, new Vector3(width, height, 0.01f), Uv(color));
        }

        /// <summary>電線桿的號碼牌：白底、細黑框的小牌子（沒有字），高約 2.4 公尺，朝路。</summary>
        static void NumberPlate(HomeStreetContext c, Pole p, Vector3 toward, int index)
        {
            float y = 2.35f + (index % 2) * 0.1f;
            PolePlate(c, p, toward, y, 0.17f, 0.31f, 0.005f, HomeStreetColor.SignBlack);
            PolePlate(c, p, toward, y, 0.15f, 0.29f, 0.012f, HomeStreetColor.SignWhite);
            PolePlate(c, p, toward, y + 0.1f, 0.11f, 0.03f, 0.018f, HomeStreetColor.SignBlue);
            c.Record("PoleNumberPlate", new Bounds(p.Base + Vector3.up * y + toward * (PoleRadius(y) + 0.01f), new Vector3(0.2f, 0.32f, 0.2f)), solid: false);
        }

        /// <summary>住址牌：藍底、白框的橫長牌子（沒有字），高約 2.8 公尺。</summary>
        static void AddressPlate(HomeStreetContext c, Pole p, Vector3 toward)
        {
            PolePlate(c, p, toward, 2.85f, 0.33f, 0.13f, 0.005f, HomeStreetColor.SignWhite);
            PolePlate(c, p, toward, 2.85f, 0.31f, 0.11f, 0.012f, HomeStreetColor.SignBlue);
            c.Record("PoleAddressPlate", new Bounds(p.Base + Vector3.up * 2.85f + toward * (PoleRadius(2.85f) + 0.01f), new Vector3(0.34f, 0.14f, 0.34f)), solid: false);
        }

        /// <summary>
        /// 纏在電線桿上的廣告（巻付広告）：高 1.7–3.2 公尺，包住朝路的那半圈。上下兩條色帶、中間一塊色塊，沒有文字和圖案。
        /// </summary>
        static void WrapAd(HomeStreetContext c, Pole p, Vector3 toward, int index)
        {
            HomeStreetColor background = index % 2 == 0 ? HomeStreetColor.AdCream : HomeStreetColor.SignYellow;
            HomeStreetColor band = index % 2 == 0 ? HomeStreetColor.AdGreen : HomeStreetColor.AdNavy;
            HomeStreetColor block = index % 2 == 0 ? HomeStreetColor.AdOrange : HomeStreetColor.AdRed;
            const float y0 = 1.7f, y1 = 3.2f;
            WrapBand(c, p, toward, y0, y0 + 0.14f, 100f, 0.006f, band);
            WrapBand(c, p, toward, y0 + 0.14f, y1 - 0.34f, 100f, 0.006f, background);
            WrapBand(c, p, toward, y1 - 0.34f, y1, 100f, 0.006f, band);
            WrapBand(c, p, toward, y0 + 0.45f, y0 + 0.85f, 45f, 0.009f, block);
            float r = PoleRadius(y0) + 0.01f;
            c.Record("PoleWrapAd", new Bounds(p.Base + Vector3.up * (y0 + y1) / 2f, new Vector3(2f * r, y1 - y0, 2f * r)), solid: false);
        }

        /// <summary>包住電線桿的一圈（以 toward 為中心、左右各 halfAngle 度），從 y0 到 y1。</summary>
        static void WrapBand(HomeStreetContext c, Pole p, Vector3 toward, float y0, float y1, float halfAngle, float outset, HomeStreetColor color)
        {
            const int segments = 10;
            var surface = new HomeStreetSurface(segments + 1, 2, false, false);
            Vector3 side = Vector3.Cross(Vector3.up, toward);
            for (int i = 0; i <= segments; i++)
            {
                float a = Mathf.Lerp(-halfAngle, halfAngle, (float)i / segments) * Mathf.Deg2Rad;
                Vector3 dir = toward * Mathf.Cos(a) + side * Mathf.Sin(a);
                surface[i, 0] = p.Base + Vector3.up * y0 + dir * (PoleRadius(y0) + outset);
                surface[i, 1] = p.Base + Vector3.up * y1 + dir * (PoleRadius(y1) + outset);
            }
            surface.ComputeNormals(segments / 2, 0, toward);
            surface.EmitTo(c.Mesh(c.M.Props.Material, p.Base + Vector3.up * y0), Uv(color));
        }

        /// <summary>
        /// 支線：從電線桿 8.6 公尺高的地方斜拉到院子裡的地錨（地界後面），下段 1.8 公尺套著黃色的護套（支線ガード）。
        /// </summary>
        static void GuyWire(HomeStreetContext c, Pole p, Vector3 anchor)
        {
            Vector3 top = p.Base + Vector3.up * 8.6f;
            c.Mesh(c.M.Wire, top).AddCylinder(anchor, top, 0.009f, 0.009f, 5, false, false);
            float t = 1.8f / 8.6f;
            Vector3 guardTop = Vector3.Lerp(anchor, top, t);
            HomeStreetMeshBuilder mesh = c.Mesh(c.M.Props.Material, anchor);
            int start = mesh.VertexCount;
            mesh.AddCylinder(anchor + Vector3.up * 0.02f, guardTop, 0.035f, 0.035f, 10, true, true);
            mesh.SetUvFrom(start, Uv(HomeStreetColor.GuardYellow));
            // 兩圈黑色的反光條
            foreach (float k in new[] { 0.55f, 0.8f })
            {
                Vector3 a = Vector3.Lerp(anchor, guardTop, k), b = Vector3.Lerp(anchor, guardTop, k + 0.06f);
                start = mesh.VertexCount;
                mesh.AddCylinder(a, b, 0.037f, 0.037f, 10, false, false);
                mesh.SetUvFrom(start, Uv(HomeStreetColor.SignBlack));
            }
            start = mesh.VertexCount;
            mesh.AddCylinder(anchor + Vector3.down * 0.05f, anchor + Vector3.up * 0.04f, 0.07f, 0.07f, 10);
            mesh.SetUvFrom(start, Uv(HomeStreetColor.Concrete));
            var bounds = new Bounds(anchor, Vector3.zero);
            bounds.Encapsulate(guardTop + new Vector3(0.05f, 0f, 0.05f));
            bounds.Encapsulate(guardTop - new Vector3(0.05f, 0f, 0.05f));
            c.Record("GuyWireGuard", bounds, solid: false);
        }

        /// <summary>
        /// T 字路口的警告標誌（黃色菱形、黑框，裡面是「左邊有岔路」的符號：一條直線往左分出一條），綁在電線桿上、朝車站方向（只有圖形）。
        /// 下緣在 2.55 公尺，比人高。
        /// </summary>
        static void TJunctionSign(HomeStreetContext c, Pole p)
        {
            const float side = 0.6f;
            float half = side * 0.7071f;
            var center = new Vector3(p.Base.x - 0.1f, 2.55f + half, p.Base.z - HomeStreetSpec.UtilityPoleBaseRadius - 0.07f);
            // 從車站那一側（-Z）看過來：最前面是符號，然後是黃底、黑框、背面的灰色鐵板
            Matrix4x4 plate = Matrix4x4.TRS(center, Quaternion.Euler(0f, 0f, 45f), Vector3.one);
            HomeStreetMeshBuilder mesh = c.Mesh(c.M.Props.Material, center);
            mesh.AddBoxUv(plate, new Vector3(0f, 0f, -0.008f), new Vector3(side - 0.03f, side - 0.03f, 0.004f), Uv(HomeStreetColor.SignYellow));
            mesh.AddBoxUv(plate, new Vector3(0f, 0f, -0.004f), new Vector3(side + 0.03f, side + 0.03f, 0.006f), Uv(HomeStreetColor.SignBlack));
            mesh.AddBoxUv(plate, new Vector3(0f, 0f, 0.004f), new Vector3(side + 0.02f, side + 0.02f, 0.008f), Uv(HomeStreetColor.MeterGray));
            // 符號（不跟著菱形轉 45 度）：直線，左邊（-X，岔路那一側）分出一條
            Matrix4x4 face = Matrix4x4.Translate(center);
            mesh.AddBoxUv(face, new Vector3(0.02f, -0.01f, -0.012f), new Vector3(0.065f, 0.44f, 0.006f), Uv(HomeStreetColor.SignBlack));
            mesh.AddBoxUv(face, new Vector3(-0.09f, 0.03f, -0.012f), new Vector3(0.19f, 0.065f, 0.006f), Uv(HomeStreetColor.SignBlack));
            // 支架（兩道箍）
            foreach (float y in new[] { center.y - 0.2f, center.y + 0.2f })
                c.Mesh(c.M.MetalDark, center).AddBox(new Vector3(p.Base.x - 0.05f, y, p.Base.z - HomeStreetSpec.UtilityPoleBaseRadius * 0.5f - 0.03f),
                    new Vector3(0.05f, 0.04f, HomeStreetSpec.UtilityPoleBaseRadius + 0.08f));
            c.Record("TJunctionSign", new Bounds(center, new Vector3(2f * half + 0.05f, 2f * half + 0.05f, 0.2f)), solid: false);
        }

        // ---- 電線桿與架空線 ----

        sealed class Pole
        {
            public Vector3 Base;
            /// <summary>橫擔的方向（和電線大致垂直）。</summary>
            public Vector3 Arm;

            public Vector3 At(float y, float along) => Base + Vector3.up * y + Arm * along;
        }

        static void BuildPolesAndWires(HomeStreetContext c)
        {
            float px = HomeStreetSpec.UtilityPoleX;
            float[] mainZ = HomeStreetSpec.UtilityPoleZ;
            var main = new List<Pole>();
            foreach (float z in mainZ) main.Add(new Pole { Base = new Vector3(px, 0f, z), Arm = Vector3.right });
            float bendZ = HomeStreetSpec.BendOuterZ - HomeStreetSpec.UtilityPoleBaseRadius - 0.045f;
            float sideZ = HomeStreetSpec.SideStreetZMax - HomeStreetSpec.UtilityPoleBaseRadius - 0.045f;
            // 車站那一端轉角的第一根往東靠：斜跨轉角的那一段電線才會在路的上方，不會穿過 W0 那戶的屋簷
            var station = new List<Pole> { main[0], P(-7.5f, -bendZ, Vector3.forward), P(-36f, -bendZ, Vector3.forward) };
            var home = new List<Pole> { main[main.Count - 1], P(14f, bendZ, Vector3.forward), P(42f, bendZ, Vector3.forward) };
            var side = new List<Pole> { main[2], P(-16f, sideZ, Vector3.forward), P(-44f, sideZ, Vector3.forward) };

            // 桿子本體（第 2、3 根有柱上變壓器）
            for (int i = 0; i < main.Count; i++) PoleBody(c, main[i], transformer: i == 1 || i == 2);
            foreach (List<Pole> line in new[] { station, home, side })
                for (int i = 1; i < line.Count; i++) PoleBody(c, line[i], transformer: i == 1 && line == side);

            NoParkingSign(c, main[2]);
            TJunctionSign(c, main[1]);

            // 電線桿上的牌子（都沒有字）：每根都有號碼牌；兩根纏著廣告、兩根有住址牌；轉角的兩根拉支線
            for (int i = 0; i < main.Count; i++)
            {
                NumberPlate(c, main[i], Vector3.left, i);
                if (i == 1 || i == 2) WrapAd(c, main[i], Vector3.left, i);
                if (i == 0 || i == 3) AddressPlate(c, main[i], Vector3.left);
            }
            NumberPlate(c, side[1], Vector3.back, 7);
            NumberPlate(c, station[1], Vector3.forward, 8);
            NumberPlate(c, home[1], Vector3.back, 9);
            GuyWire(c, main[0], new Vector3(3.4f, 0f, -43.2f));
            GuyWire(c, main[3], new Vector3(3.5f, 0f, 40.2f));

            // 防犯燈：主要道路的 4 根、岔路的第一根（真的燈）；兩端轉彎後的第一根只有發光的燈罩
            for (int i = 0; i < main.Count; i++)
                StreetLamp(c, main[i], Vector3.left, light: true, shadows: true);
            StreetLamp(c, side[1], Vector3.back, light: true, shadows: false);
            StreetLamp(c, station[1], Vector3.forward, light: false, shadows: false);
            StreetLamp(c, home[1], Vector3.back, light: false, shadows: false);

            // 架空線
            foreach (List<Pole> line in new[] { main, station, home, side })
                for (int i = 0; i < line.Count - 1; i++) Span(c, line[i], line[i + 1]);

            // 引込線：從電線桿拉到附近各戶的屋簷下
            (int pole, string lot)[] drops =
            {
                (0, "E1b"), (0, "W0"), (0, "W2"), (1, "E3"), (1, "W3"), (1, "W4"), (1, "E4"),
                (2, "E5"), (2, "E6"), (2, "W5"), (3, "E7"), (3, "W6"), (3, "W7"),
            };
            foreach ((int pole, string lot) in drops)
            {
                if (!c.ServicePoints.TryGetValue(lot, out Vector3 target)) continue;
                Pole p = main[pole];
                Vector3 from = p.At(LowVoltageY - 0.35f, 0f);
                c.Mesh(c.M.Wire, from).AddWire(from, target, 0.3f, 0.011f, 8);
                // 電信的引込線（低一點、細一點）
                if (lot[0] == 'E' || lot == "W3")
                {
                    Vector3 telecom = p.At(TelecomY - 0.3f, 0f);
                    c.Mesh(c.M.Wire, telecom).AddWire(telecom, target + Vector3.down * 0.6f, 0.25f, 0.008f, 8);
                }
            }
        }

        static Pole P(float x, float z, Vector3 arm) => new Pole { Base = new Vector3(x, 0f, z), Arm = arm };

        /// <summary>
        /// 一根電線桿：混凝土桿（地面半徑 0.175、頂端 0.095 公尺）、頂端的高壓橫擔和 3 個礙子、低壓橫擔、電信電纜的吊架、
        /// 從 2.6 公尺往上交錯的腳踏釘；可能有柱上變壓器（灰色圓筒）。
        /// </summary>
        static void PoleBody(HomeStreetContext c, Pole p, bool transformer)
        {
            HomeStreetMaterials m = c.M;
            Vector3 b = p.Base;
            float height = HomeStreetSpec.UtilityPoleHeight;
            c.Mesh(m.PoleConcrete, b).AddCylinder(b, b + Vector3.up * height, HomeStreetSpec.UtilityPoleBaseRadius, HomeStreetSpec.UtilityPoleTopRadius, 14);
            c.PoleCollider("UtilityPole", b, height, HomeStreetSpec.UtilityPoleBaseRadius);
            Matrix4x4 arm = Matrix4x4.TRS(b, Quaternion.LookRotation(Vector3.Cross(p.Arm, Vector3.up), Vector3.up), Vector3.one);
            HomeStreetMeshBuilder metal = c.Mesh(m.MetalDark, b);
            HomeStreetMeshBuilder insulator = c.Mesh(m.Insulator, b);
            // 高壓：1.8 公尺的橫擔、3 個礙子
            metal.AddBox(arm, new Vector3(0f, HighVoltageY - 0.12f, 0f), new Vector3(1.8f, 0.08f, 0.09f));
            metal.AddBox(arm, new Vector3(0.45f, HighVoltageY - 0.35f, 0f), new Vector3(0.9f, 0.03f, 0.03f));
            foreach (float along in new[] { -0.7f, 0f, 0.7f })
            {
                Vector3 at = p.At(HighVoltageY - 0.08f, along);
                insulator.AddCylinder(at, at + Vector3.up * 0.14f, 0.05f, 0.035f, 8);
            }
            // 低壓：1.0 公尺的橫擔、2 個礙子
            metal.AddBox(arm, new Vector3(0f, LowVoltageY - 0.1f, 0f), new Vector3(1.0f, 0.07f, 0.08f));
            foreach (float along in new[] { -0.3f, 0.3f })
            {
                Vector3 at = p.At(LowVoltageY - 0.06f, along);
                insulator.AddCylinder(at, at + Vector3.up * 0.1f, 0.04f, 0.03f, 8);
            }
            // 電信電纜的吊架
            metal.AddBox(arm, new Vector3(0f, TelecomY, 0f), new Vector3(0.5f, 0.06f, 0.06f));
            // 腳踏釘（交錯）
            for (float y = 2.6f; y < height - 1.2f; y += 0.45f)
            {
                float side = Mathf.Repeat(y, 0.9f) < 0.45f ? 1f : -1f;
                Vector3 from = b + Vector3.up * y;
                Vector3 dir = Vector3.Cross(p.Arm, Vector3.up) * side;
                metal.AddCylinder(from + dir * 0.12f, from + dir * 0.3f, 0.011f, 0.011f, 4);
            }
            if (transformer)
            {
                // 柱上變壓器：直徑 0.5、高 0.9 公尺（推估），裝在路的反方向那一側
                Vector3 t = b + p.Arm * 0.42f + Vector3.up * 8.0f;
                c.Mesh(m.Transformer, t).AddCylinder(t, t + Vector3.up * 0.9f, 0.25f, 0.25f, 14);
                metal.AddBox(arm, new Vector3(0.2f, 8.25f, 0f), new Vector3(0.45f, 0.06f, 0.06f));
                metal.AddBox(arm, new Vector3(0.2f, 8.75f, 0f), new Vector3(0.45f, 0.06f, 0.06f));
                foreach (float off in new[] { -0.08f, 0.08f })
                {
                    Vector3 bushing = t + Vector3.up * 0.9f + Vector3.Cross(p.Arm, Vector3.up) * off;
                    insulator.AddCylinder(bushing, bushing + Vector3.up * 0.16f, 0.03f, 0.02f, 6);
                }
            }
        }

        /// <summary>兩根電線桿之間的架空線：高壓 3 條、低壓 2 條、電信 2 條（粗、垂得多一點）。</summary>
        static void Span(HomeStreetContext c, Pole a, Pole b)
        {
            HomeStreetMaterials m = c.M;
            float length = Vector3.Distance(a.Base, b.Base);
            float sag = length * 0.012f;
            Vector3 mid = (a.Base + b.Base) / 2f;
            HomeStreetMeshBuilder wire = c.Mesh(m.Wire, mid);
            // 兩根桿子的橫擔方向不同時（轉角），讓同一條線接到同一側
            float flip = Vector3.Dot(a.Arm, b.Arm) < -0.1f ? -1f : 1f;
            foreach (float along in new[] { -0.7f, 0f, 0.7f })
                wire.AddWire(a.At(HighVoltageY + 0.06f, along), b.At(HighVoltageY + 0.06f, along * flip), sag, 0.008f, 12);
            foreach (float along in new[] { -0.3f, 0.3f })
                wire.AddWire(a.At(LowVoltageY + 0.04f, along), b.At(LowVoltageY + 0.04f, along * flip), sag * 1.3f, 0.01f, 12);
            wire.AddWire(a.At(TelecomY - 0.05f, 0.18f), b.At(TelecomY - 0.05f, 0.18f * flip), sag * 1.6f, 0.022f, 12);
            wire.AddWire(a.At(TelecomY - 0.3f, 0.18f), b.At(TelecomY - 0.3f, 0.18f * flip), sag * 1.8f, 0.016f, 12);
        }

        /// <summary>
        /// LED 防犯燈：從電線桿伸向路中央（toward）的燈臂、扁平的燈具、下面發光的面板；light = true 時加一盞往下照的聚光燈（光池）。
        /// </summary>
        static void StreetLamp(HomeStreetContext c, Pole p, Vector3 toward, bool light, bool shadows)
        {
            HomeStreetMaterials m = c.M;
            float y = HomeStreetSpec.StreetLampHeight;
            float reach = HomeStreetSpec.StreetLampReach;
            Vector3 from = p.Base + Vector3.up * (y - 0.2f) + toward * HomeStreetSpec.UtilityPoleBaseRadius * 0.8f;
            Vector3 head = p.Base + Vector3.up * y + toward * reach;
            c.Mesh(m.LampHousing, head).AddCylinder(from, head - toward * 0.18f, 0.022f, 0.022f, 6, false, false);
            c.Mesh(m.LampHousing, head).AddBox(p.Base + Vector3.up * (y - 0.22f), new Vector3(0.32f, 0.12f, 0.32f));
            Matrix4x4 frame = Matrix4x4.TRS(head, Quaternion.LookRotation(toward, Vector3.up) * Quaternion.Euler(-8f, 0f, 0f), Vector3.one);
            c.Mesh(m.LampHousing, head).AddBox(frame, Vector3.zero, new Vector3(0.2f, 0.07f, 0.5f));
            c.Mesh(m.LampEmitter, head).AddBox(frame, new Vector3(0f, -0.038f, 0.02f), new Vector3(0.15f, 0.008f, 0.36f));
            if (!light) return;
            Vector3 down = (Vector3.down + toward * 0.3f).normalized;
            c.Spot("StreetLamp", head + Vector3.down * 0.06f, down, 18f, 150f, 100f, 36f, LampColor, shadows);
        }

        // ---- 反射鏡 ----

        /// <summary>T 字路口的反射鏡：橘色柱子、上面一根橫桿和兩面圓鏡（各自朝岔路出口斜 35 度，分別照出兩個方向的來車）。</summary>
        static void CurveMirror(HomeStreetContext c)
        {
            HomeStreetMaterials m = c.M;
            Vector3 b = HomeStreetSpec.CurveMirror;
            float r = HomeStreetSpec.CurveMirrorPoleRadius;
            float y = HomeStreetSpec.CurveMirrorCenterHeight;
            HomeStreetMeshBuilder orange = c.Mesh(m.MirrorOrange, b);
            orange.AddCylinder(b, b + Vector3.up * (y + 0.25f), r, r, 10);
            orange.AddCylinder(b + new Vector3(0f, y, -0.5f), b + new Vector3(0f, y, 0.5f), 0.025f, 0.025f, 8, true, true);
            c.PoleCollider("CurveMirror", b, y + 0.25f, r);
            float radius = HomeStreetSpec.CurveMirrorDiameter / 2f;
            foreach (int s in new[] { -1, 1 })
            {
                var normal = new Vector3(-Mathf.Cos(35f * Mathf.Deg2Rad), 0f, s * Mathf.Sin(35f * Mathf.Deg2Rad));
                Vector3 center = b + new Vector3(-0.1f, y, s * 0.48f);
                orange.AddCylinder(center - normal * 0.08f, center, radius + 0.03f, radius + 0.03f, 24);
                orange.AddCylinder(center - normal * 0.12f, center - normal * 0.08f, radius * 0.5f, radius + 0.03f, 16, false, false);
                c.Mesh(m.Mirror, center).AddDisc(center + normal * 0.004f, normal, radius, 28);
                // 鏡子上緣的遮簷
                orange.AddBox(Matrix4x4.TRS(center + Vector3.up * (radius + 0.03f) + normal * 0.06f, Quaternion.LookRotation(normal, Vector3.up), Vector3.one),
                    Vector3.zero, new Vector3(radius * 1.4f, 0.02f, 0.14f));
            }
        }

        // ---- 自動販賣機 ----

        /// <summary>
        /// 自動販賣機 3 台（正面朝道路）和空罐回收箱，加一盞照亮前面路面的點光源。回傳第 1 台的按鈕（選擇鈕那一排）。
        /// 每台：機身、上方發光的標示板（沒有字）、樣品展示窗（發光）、選擇鈕、投幣和紙鈔的面板、取物口。
        /// </summary>
        static PressButton VendingCorner(HomeStreetContext c)
        {
            HomeStreetMaterials m = c.M;
            PressButton button = null;
            float w = HomeStreetSpec.VendingWidth, depth = HomeStreetSpec.VendingDepth, height = HomeStreetSpec.VendingHeight;
            for (int i = 0; i < HomeStreetSpec.VendingCentersZ.Length; i++)
            {
                float z = HomeStreetSpec.VendingCentersZ[i];
                var center = new Vector3(HomeStreetSpec.VendingFrontX + depth / 2f, 0f, z);
                // 機器自己的座標：+Z 是正面（朝 -X 的道路），寬沿著 X
                Matrix4x4 f = Matrix4x4.TRS(center, Quaternion.Euler(0f, -90f, 0f), Vector3.one);
                Material body = m.VendingBodies[i % m.VendingBodies.Length];
                HomeStreetMeshBuilder bodyMesh = c.Mesh(body, center);
                float hz = depth / 2f;
                bodyMesh.AddBox(f, new Vector3(0f, (0.06f + height) / 2f, 0f), new Vector3(w, height - 0.06f, depth), bottom: false);
                c.Mesh(m.Dark, center).AddBox(f, new Vector3(0f, 0.03f, -0.02f), new Vector3(w - 0.04f, 0.06f, depth - 0.06f), bottom: false);
                // 正面：上方的標示板、展示窗、選擇鈕下面的面板、投幣面板、取物口
                Quad(c, f, m.VendingHeader, center, new Vector3(0f, 1.71f, hz), 0.88f, 0.15f, new Rect(0f, 0f, 1f, 1f));
                Quad(c, f, m.VendingDisplay, center, new Vector3(0f, 1.27f, hz), 0.88f, 0.66f, HomeStreetAtlas.VendingUv(i));
                c.Mesh(m.VendingPanel, center).AddBox(f, new Vector3(0f, 0.6f, hz + 0.005f), new Vector3(0.9f, 0.5f, 0.012f));
                // 機器座標的 -X 是從正面看的右手邊：投幣面板在右、取物口在左下
                c.Mesh(m.VendingPanel, center).AddBox(f, new Vector3(-0.3f, 0.66f, hz + 0.02f), new Vector3(0.22f, 0.34f, 0.03f));
                c.Mesh(m.Chrome, center).AddBox(f, new Vector3(-0.3f, 0.75f, hz + 0.037f), new Vector3(0.05f, 0.012f, 0.006f));
                c.Mesh(m.Chrome, center).AddBox(f, new Vector3(-0.3f, 0.66f, hz + 0.037f), new Vector3(0.14f, 0.01f, 0.006f));
                c.Mesh(m.VendingButtons, center).AddBox(f, new Vector3(-0.3f, 0.56f, hz + 0.037f), new Vector3(0.08f, 0.06f, 0.006f));
                c.Mesh(m.Dark, center).AddBox(f, new Vector3(0.12f, 0.27f, hz + 0.01f), new Vector3(0.6f, 0.2f, 0.02f));
                c.Mesh(m.VendingPanel, center).AddBox(f, new Vector3(0.12f, 0.33f, hz + 0.03f), new Vector3(0.58f, 0.07f, 0.02f));
                c.BoxCollider("VendingMachine", f, new Vector3(0f, height / 2f, 0f), new Vector3(w, height, depth));

                // 選擇鈕那一排：有自己的 renderer（按下時閃黃色）；碰撞體比外觀高一點，準心比較好對
                Vector3 buttonCenter = f.MultiplyPoint3x4(new Vector3(0f, HomeStreetSpec.VendingButtonHeight, hz + 0.01f));
                Material buttons = m.VendingButtons;
                if (i == HomeStreetSpec.VendingButtonMachine)
                {
                    GameObject go = c.SolidBox("自動販賣機", buttonCenter, new Vector3(0.84f, 0.06f, 0.025f), f.rotation, buttons, collider: true);
                    go.GetComponent<BoxCollider>().size = new Vector3(1f, 2.2f, 1.6f);
                    button = go.AddComponent<PressButton>();
                    button.SetDisplayName("自動販賣機");
                }
                else
                {
                    c.Mesh(buttons, center).AddBox(f, new Vector3(0f, HomeStreetSpec.VendingButtonHeight, hz + 0.01f), new Vector3(0.84f, 0.06f, 0.025f));
                }
            }

            // 空罐回收箱
            float bz = HomeStreetSpec.RecycleBinZ, bw = HomeStreetSpec.RecycleBinWidth;
            float bx0 = HomeStreetSpec.VendingFrontX;
            c.Mesh(m.AcUnit, new Vector3(bx0, 0f, bz)).AddBoxMinMax(bx0, bx0 + 0.5f, 0f, 0.9f, bz - bw / 2f, bz + bw / 2f, bottom: false);
            c.Mesh(m.Dark, new Vector3(bx0, 0f, bz)).AddDisc(new Vector3(bx0 - 0.002f, 0.72f, bz), Vector3.left, 0.075f, 16);
            c.Mesh(m.VendingBodies[2], new Vector3(bx0, 0f, bz)).AddBoxMinMax(bx0 - 0.004f, bx0, 0.55f, 0.6f, bz - bw / 2f + 0.03f, bz + bw / 2f - 0.03f);
            c.BoxCollider("RecycleBin", new Vector3(bx0 + 0.25f, 0.45f, bz), new Vector3(0.5f, 0.9f, bw));

            // 照亮前面路面的光（自動販賣機自己的燈）
            float mid = (HomeStreetSpec.VendingCentersZ[0] + HomeStreetSpec.VendingCentersZ[2]) / 2f;
            c.Point("VendingGlow", new Vector3(HomeStreetSpec.VendingFrontX - 0.45f, 1.25f, mid), 5.5f, 1.6f, new Color(0.9f, 0.95f, 1f));
            return button;
        }

        /// <summary>貼在 frame 的面上（朝 frame 的 +Z）的長方形，指定貼圖範圍。</summary>
        static void Quad(HomeStreetContext c, Matrix4x4 f, Material material, Vector3 at, Vector3 center, float width, float height, Rect uv)
        {
            c.Mesh(material, at).AddFacingQuad(f, center + Vector3.forward * 0.003f, width, height, uv);
        }

        // ---- 自行車 ----

        /// <summary>
        /// 一台菜籃車（ママチャリ）：輪子直徑約 66 公分（26 吋）、軸距 1.08 公尺（推估），低跨點車架、前籃、後架、鞍座。
        /// position 是兩輪中間的地面，yaw 是車頭的方向（0 = +Z）。
        /// </summary>
        public static void Bicycle(HomeStreetContext c, Vector3 position, float yaw, Material frameMaterial)
        {
            HomeStreetMaterials m = c.M;
            Matrix4x4 f = Matrix4x4.TRS(position, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
            Vector3 P(float x, float y, float z) => f.MultiplyPoint3x4(new Vector3(x, y, z));
            const float wheel = 0.33f;
            HomeStreetMeshBuilder rubber = c.Mesh(m.Rubber, position);
            HomeStreetMeshBuilder chrome = c.Mesh(m.Chrome, position);
            HomeStreetMeshBuilder frame = c.Mesh(frameMaterial, position);
            foreach (float z in new[] { -0.54f, 0.54f })
            {
                rubber.AddTorus(f, new Vector3(0f, wheel, z), wheel - 0.02f, 0.022f, 20, 5);
                chrome.AddTorus(f, new Vector3(0f, wheel, z), wheel - 0.05f, 0.008f, 20, 4);
                chrome.AddCylinder(P(-0.04f, wheel, z), P(0.04f, wheel, z), 0.025f, 0.025f, 6, true, true);
            }
            Vector3 bb = P(0f, 0.3f, -0.02f), head = P(0f, 0.78f, 0.4f), seat = P(0f, 0.82f, -0.22f);
            Vector3 rear = P(0f, wheel, -0.54f), front = P(0f, wheel, 0.54f);
            const float tube = 0.018f;
            frame.AddCylinder(head, bb, tube, tube, 6);
            frame.AddCylinder(bb, seat, tube, tube, 6);
            frame.AddCylinder(bb, rear, 0.012f, 0.012f, 5);
            frame.AddCylinder(seat, rear, 0.012f, 0.012f, 5);
            frame.AddCylinder(head, front, 0.014f, 0.014f, 5);
            frame.AddCylinder(head, P(0f, 0.68f, 0.43f), 0.022f, 0.022f, 6);
            // 鏈條蓋
            frame.AddBox(f, new Vector3(0.07f, 0.32f, -0.27f), new Vector3(0.015f, 0.13f, 0.5f));
            // 龍頭、把手
            Vector3 stem = P(0f, 1.0f, 0.36f);
            chrome.AddCylinder(head, stem, 0.012f, 0.012f, 5);
            chrome.AddCylinder(P(-0.27f, 1.0f, 0.28f), P(0.27f, 1.0f, 0.28f), 0.011f, 0.011f, 5, true, true);
            rubber.AddCylinder(P(-0.3f, 1.0f, 0.27f), P(-0.2f, 1.0f, 0.28f), 0.016f, 0.016f, 5, true, true);
            rubber.AddCylinder(P(0.2f, 1.0f, 0.28f), P(0.3f, 1.0f, 0.27f), 0.016f, 0.016f, 5, true, true);
            // 鞍座、後架、前籃
            rubber.AddBox(f, new Vector3(0f, 0.86f, -0.24f), new Vector3(0.15f, 0.06f, 0.26f));
            chrome.AddCylinder(seat, P(0f, 0.84f, -0.24f), 0.012f, 0.012f, 5);
            chrome.AddBox(f, new Vector3(0f, 0.76f, -0.5f), new Vector3(0.15f, 0.02f, 0.36f));
            chrome.AddCylinder(P(0.06f, 0.76f, -0.6f), rear, 0.007f, 0.007f, 4);
            chrome.AddCylinder(P(-0.06f, 0.76f, -0.6f), rear, 0.007f, 0.007f, 4);
            Matrix4x4 basket = f * Matrix4x4.Translate(new Vector3(0f, 0.86f, 0.62f));
            chrome.AddBox(basket, new Vector3(0f, -0.12f, 0f), new Vector3(0.36f, 0.01f, 0.26f));
            chrome.AddBox(basket, new Vector3(-0.175f, 0f, 0f), new Vector3(0.01f, 0.24f, 0.26f));
            chrome.AddBox(basket, new Vector3(0.175f, 0f, 0f), new Vector3(0.01f, 0.24f, 0.26f));
            chrome.AddBox(basket, new Vector3(0f, 0f, 0.125f), new Vector3(0.36f, 0.24f, 0.01f));
            chrome.AddBox(basket, new Vector3(0f, 0f, -0.125f), new Vector3(0.36f, 0.24f, 0.01f));
            // 側柱腳架
            chrome.AddCylinder(P(0.03f, 0.3f, -0.2f), P(0.16f, 0.0f, -0.3f), 0.008f, 0.008f, 4);
        }
    }
}
