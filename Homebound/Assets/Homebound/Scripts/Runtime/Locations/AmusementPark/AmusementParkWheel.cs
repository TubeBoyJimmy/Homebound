using System.Collections.Generic;
using UnityEngine;
using S = Homebound.Runtime.Locations.AmusementParkSpec;
using P = Homebound.Runtime.Locations.AmusementParkParts;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 觀覽車和搭乘處。
    /// <list type="bullet">
    /// <item>輪子（<see cref="Rotor"/>，會轉）：中間的軸筒、前後兩組桁架的環（外環的半徑 19.0、內環 17.6，中間鋸齒形的斜撐）、
    /// 軸筒到內環的拉桿（前後各 24 支）、每台車廂的吊臂。輪廓燈：前面的拉桿上每 0.5 公尺一顆暖白的燈、外環上一圈彩色的燈、
    /// 軸筒前面兩圈（燈點，跟著輪子轉；亮度沿著拉桿很慢地起伏，週期 24 秒）。</item>
    /// <item>車廂（<see cref="Gondolas"/>）：24 台，永遠是正的（吊在吊點下面），位置由 <see cref="AmusementParkRide"/> 每幀算。
    /// 六種顏色（奶油、薄荷綠、鮭魚粉、天藍、奶油黃、淡紫）輪流，同色的共用一個網格；窗裡亮著淡淡的暖光。</item>
    /// <item>支架：輪子後面 A 字形的兩支腳、往後撐的兩支斜腳、軸、軸承。</item>
    /// <item>搭乘處：月台（高 1.0）、6 階的樓梯和扶手、操作員的小亭子、排隊的欄杆；沒有屋頂（排隊時抬頭就是整個輪子），
    /// 月台正面的欄杆上一排燈泡；樓梯東邊的燈柱上往排隊處照的燈。</item>
    /// </list>
    /// 碰撞體：月台、樓梯、小亭子、排隊的欄杆（輪子、車廂、支架都在可走範圍外很遠的地方）。
    /// </summary>
    public sealed class AmusementParkWheel
    {
        public const string StationLightName = "搭乘處的燈";
        public const string QueueRailName = "排隊的欄杆";

        public Transform Wheel;
        public Transform Rotor;
        public Transform Gondolas;
        public readonly List<Transform> GondolaTransforms = new List<Transform>();
        public readonly List<MeshRenderer> GondolaRenderers = new List<MeshRenderer>();
        /// <summary>每種顏色的車廂網格（佈景裡的車廂外殼也用同一個網格的顏色）。</summary>
        public readonly List<(Mesh mesh, Material[] materials)> GondolaVariants = new List<(Mesh, Material[])>();

        static readonly Color WarmWhite = new Color(1f, 0.84f, 0.64f);

        static readonly GlossyColor[] GondolaColors =
        {
            GlossyColor.GondolaCream, GlossyColor.GondolaMint, GlossyColor.GondolaSalmon, GlossyColor.GondolaSky, GlossyColor.GondolaButter, GlossyColor.GondolaLavender,
        };

        public static AmusementParkWheel Build(AmusementParkContext c)
        {
            var w = new AmusementParkWheel();
            w.Wheel = AmusementParkContext.Group(c.World, AmusementParkContext.WheelGroupName);
            w.Rotor = AmusementParkContext.Group(w.Wheel, AmusementParkContext.RotorGroupName);
            w.Rotor.localPosition = S.WheelHub;
            w.Gondolas = AmusementParkContext.Group(w.Wheel, AmusementParkContext.GondolasGroupName);
            BuildRotor(c, w.Rotor);
            BuildGondolas(c, w);
            BuildSupport(c);
            BuildStation(c);
            return w;
        }

        // ---- 輪子 ----

        static void BuildRotor(AmusementParkContext c, Transform rotor)
        {
            AmusementParkMaterials m = c.M;
            HomeStreetMeshBuilder paint = c.Mesh(m.WheelPaint, rotor, Vector3.zero);
            HomeStreetMeshBuilder steel = c.Mesh(m.WheelSteel, rotor, Vector3.zero);
            float front = S.RimFrontZ - S.WheelHub.z, back = S.RimBackZ - S.WheelHub.z;
            const float outer = S.PivotRadius, inner = 17.6f;
            int n = S.GondolaCount;
            const int ringSegments = 96;
            // 四個環（方形斷面 0.22）
            foreach (float z in new[] { front, back })
            {
                Ring(paint, outer, z, 0.22f, ringSegments);
                Ring(paint, inner, z, 0.18f, ringSegments);
            }
            // 節點：每台車廂一個；外環和內環之間的斜撐（鋸齒形）、前後環之間的橫樑
            for (int k = 0; k < n; k++)
            {
                float a = Theta(k), a2 = Theta(k) + 360f / n / 2f, a3 = Theta(k + 1);
                foreach (float z in new[] { front, back })
                {
                    P.Beam(paint, Polar(outer, a, z), Polar(inner, a, z), 0.14f, 0.12f);
                    P.Beam(paint, Polar(inner, a, z), Polar(outer, a2, z), 0.10f, 0.10f);
                    P.Beam(paint, Polar(outer, a2, z), Polar(inner, a3, z), 0.10f, 0.10f);
                }
                P.Beam(paint, Polar(outer, a, front), Polar(outer, a, back), 0.16f, 0.16f);
                P.Beam(paint, Polar(inner, a, front), Polar(inner, a, back), 0.12f, 0.12f);
                // 拉桿：軸筒到內環（前後各一支）
                foreach (float z in new[] { front, back })
                    steel.AddCylinder(Polar(S.HubRadius * 0.9f, a, z * 1.6f), Polar(inner, a, z), 0.045f, 0.035f, 6, false, false);
                // 吊臂：外環的前面往南伸到吊點（車廂頂的正中央）、吊點的軸
                float pivotZ = S.GondolaCenterZ - S.WheelHub.z;
                P.Beam(paint, Polar(outer, a, front), Polar(outer, a, pivotZ - 0.08f), 0.14f, 0.12f);
                steel.AddCylinder(Polar(outer, a, pivotZ - 0.12f), Polar(outer, a, pivotZ + 0.12f), 0.06f, 0.06f, 8, true, true);
            }
            // 軸筒（前面一圈蓋子）
            paint.AddCylinder(new Vector3(0f, 0f, front * 2.0f), new Vector3(0f, 0f, back * 2.0f), S.HubRadius, S.HubRadius, 24, true, true);
            steel.AddCylinder(new Vector3(0f, 0f, front * 2.0f - 0.08f), new Vector3(0f, 0f, front * 2.0f), S.HubRadius * 0.85f, S.HubRadius * 0.9f, 24, true, false);

            // 輪廓燈
            AmusementParkLightPoints lights = c.LightPoints(rotor);
            var ringColors = new[]
            {
                new Color(1f, 0.55f, 0.45f), new Color(1f, 0.86f, 0.50f), new Color(0.62f, 0.92f, 0.70f), new Color(0.60f, 0.78f, 1f), new Color(0.96f, 0.66f, 0.92f),
            };
            for (int k = 0; k < n; k++)
            {
                float a = Theta(k);
                for (float r = 1.6f; r <= inner - 0.3f; r += 0.5f)
                    lights.Add(Polar(r, a, front * 1.6f - 0.12f + (r / inner) * (front - front * 1.6f)), new Color(1f, 0.80f, 0.56f), 0.055f, 9f, 0f, r / inner * 0.9f + k * 0.0f, 0.22f);
            }
            int ringLights = Mathf.RoundToInt(2f * Mathf.PI * outer / 0.42f);
            for (int i = 0; i < ringLights; i++)
            {
                float a = i * 360f / ringLights;
                lights.Add(Polar(outer + 0.02f, a, front - 0.13f), ringColors[i % ringColors.Length], 0.06f, 10f, 0f, i * 0.01f, 0.18f);
            }
            for (int i = 0; i < 24; i++)
            {
                float a = i * 15f;
                lights.Add(Polar(S.HubRadius * 0.8f, a, front * 2.0f - 0.1f), new Color(1f, 0.74f, 0.46f), 0.06f, 10f);
                lights.Add(Polar(S.HubRadius * 0.45f, a + 7.5f, front * 2.0f - 0.1f), new Color(1f, 0.92f, 0.80f), 0.05f, 9f);
            }
        }

        /// <summary>第 k 台車廂的節點角度（輪子沒轉時）：0 = 最高點，往東為正。</summary>
        static float Theta(int k) => k * 360f / S.GondolaCount;

        /// <summary>輪子的區域座標裡，半徑 r、角度 θ（0 = 上、往東為正）、前後 z 的點。</summary>
        static Vector3 Polar(float r, float thetaDegrees, float z)
        {
            float t = thetaDegrees * Mathf.Deg2Rad;
            return new Vector3(r * Mathf.Sin(t), r * Mathf.Cos(t), z);
        }

        /// <summary>一圈方形斷面的環（法線朝外、朝內、朝前、朝後四面）。</summary>
        static void Ring(HomeStreetMeshBuilder mesh, float radius, float z, float size, int segments)
        {
            float h = size / 2f;
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * 360f / segments, a1 = (i + 1) * 360f / segments;
                Vector3 o0 = Polar(radius + h, a0, 0f), o1 = Polar(radius + h, a1, 0f), i0 = Polar(radius - h, a0, 0f), i1 = Polar(radius - h, a1, 0f);
                Vector3 zf = new Vector3(0f, 0f, z - h), zb = new Vector3(0f, 0f, z + h);
                Vector3 outN = Polar(1f, (a0 + a1) / 2f, 0f);
                ParkParts.Quad(mesh, o0 + zf, o1 + zf, o1 + zb, o0 + zb, outN);
                ParkParts.Quad(mesh, i0 + zf, i1 + zf, i1 + zb, i0 + zb, -outN);
                ParkParts.Quad(mesh, o0 + zf, o1 + zf, i1 + zf, i0 + zf, Vector3.back);
                ParkParts.Quad(mesh, o0 + zb, o1 + zb, i1 + zb, i0 + zb, Vector3.forward);
            }
        }

        // ---- 車廂 ----

        static void BuildGondolas(AmusementParkContext c, AmusementParkWheel w)
        {
            for (int v = 0; v < GondolaColors.Length; v++)
            {
                Mesh mesh = GondolaMesh(c, "車廂" + (v + 1), GondolaColors[v], out Material[] materials);
                w.GondolaVariants.Add((mesh, materials));
            }
            for (int k = 0; k < S.GondolaCount; k++)
            {
                (Mesh mesh, Material[] materials) = w.GondolaVariants[k % w.GondolaVariants.Count];
                MeshRenderer renderer = c.MeshObject(w.Gondolas, "車廂 " + (k + 1), mesh, materials);
                renderer.transform.localPosition = S.PivotAt(S.GondolaAngle(k, 0f));
                w.GondolaTransforms.Add(renderer.transform);
                w.GondolaRenderers.Add(renderer);
            }
        }

        /// <summary>
        /// 一台車廂的外面（原點在吊點：車廂頂的正中央往上 0.25 公尺）：倒角的箱形車身（下半是顏色、窗的那一圈發著淡淡的暖光、窗框是深色）、
        /// 白色的屋頂和通風帽、吊桿、車底。尺寸見 <see cref="AmusementParkSpec.GondolaOuterHalfWidth"/> 等。
        /// </summary>
        public static Mesh GondolaMesh(AmusementParkContext c, string name, GlossyColor color, out Material[] materials)
        {
            AmusementParkMaterials m = c.M;
            var body = new HomeStreetMeshBuilder();
            var glow = new HomeStreetMeshBuilder();
            var glowLow = new HomeStreetMeshBuilder();
            float floor = -S.PivotToFloor, hw = S.GondolaOuterHalfWidth, hd = S.GondolaOuterHalfDepth, bevel = 0.16f;
            float bottom = floor - 0.10f, roof = floor + S.GondolaRoofTop;
            Vector2 paint = AmusementPalette.Uv(color), white = AmusementPalette.Uv(GlossyColor.PaintWhite), dark = AmusementPalette.Uv(GlossyColor.PaintBlack);
            // 車身：八角形的柱（四個角倒角），分三段：下段（顏色）、窗、上段（顏色）。
            // 窗分上下兩段：上段看得到被頂燈照亮的天花板和牆（比較亮）、下段是椅背和坐著的人（比較暗）；中間一道橫框。
            // （整圈一樣亮的話，從隔壁的車廂看過去像一塊發光的板子，不像窗。）
            float sill = floor + S.GondolaSideWindowSill, head = floor + S.GondolaWindowHead;
            float transom = floor + S.GondolaEndWindowSill + 0.30f;
            Prism(body, hw, hd, bevel, bottom, sill, paint, Vector3.zero);
            Prism(glowLow, hw - 0.005f, hd - 0.005f, bevel, sill, transom, Vector2.zero, Vector3.zero);
            Prism(glow, hw - 0.005f, hd - 0.005f, bevel, transom, head, Vector2.zero, Vector3.zero);
            Prism(body, hw + 0.010f, hd + 0.010f, bevel, transom - 0.018f, transom + 0.018f, dark, Vector3.zero);
            Prism(body, hw, hd, bevel, head, roof, paint, Vector3.zero);
            // 窗框：四個角的柱子、窗的上下緣（深色）
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                {
                    var corner = new Vector3(sx * (hw - bevel * 0.5f), (sill + head) / 2f, sz * (hd - bevel * 0.5f));
                    body.AddBoxUv(Matrix4x4.TRS(corner, Quaternion.Euler(0f, sx * sz * 45f, 0f), Vector3.one), Vector3.zero, new Vector3(0.09f, head - sill, 0.05f), dark);
                }
            foreach (float y in new[] { sill, head })
                Prism(body, hw + 0.012f, hd + 0.012f, bevel, y - 0.025f, y + 0.025f, dark, Vector3.zero);
            // 窗中間的直框（每一面一支，八公分寬：從隔壁的車廂看過來才分得出一格一格的窗）
            foreach (float sx in new[] { -1f, 1f })
            {
                body.AddBoxUv(Matrix4x4.identity, new Vector3(sx * (hw + 0.006f), (sill + head) / 2f, 0f), new Vector3(0.02f, head - sill, 0.08f), dark);
                body.AddBoxUv(Matrix4x4.identity, new Vector3(0f, (sill + head) / 2f, sx * (hd + 0.006f)), new Vector3(0.08f, head - sill, 0.02f), dark);
            }
            // 屋頂：往上縮的八角形、通風帽、吊桿
            Prism(body, hw - 0.06f, hd - 0.06f, bevel, roof, roof + 0.06f, white, Vector3.zero);
            Prism(body, hw - 0.30f, hd - 0.30f, bevel * 0.6f, roof + 0.06f, roof + 0.13f, white, Vector3.zero);
            P.Cylinder(body, new Vector3(0f, roof + 0.13f, 0f), new Vector3(0f, roof + 0.20f, 0f), 0.12f, 0.09f, 12, white, false, true);
            P.Cylinder(body, new Vector3(0f, roof + 0.18f, 0f), Vector3.zero, 0.04f, 0.04f, 8, dark, false, false);
            P.Cylinder(body, new Vector3(0f, 0f, -0.15f), new Vector3(0f, 0f, 0.15f), 0.07f, 0.07f, 10, dark, true, true);
            // 車底（深色的底板）
            Prism(body, hw - 0.05f, hd - 0.05f, bevel, bottom - 0.04f, bottom, dark, Vector3.zero);
            var parts = new List<(Material, HomeStreetMeshBuilder)> { (m.Glossy.Material, body), (m.GondolaBandUpper, glow), (m.GondolaBandLower, glowLow) };
            return c.Combine(name, parts, out materials);
        }

        /// <summary>倒角的八角柱（四個角切掉 bevel）：從 y0 到 y1，側面八片、上下兩面；uv 是所有頂點的貼圖座標（調色盤的一格）。</summary>
        public static void Prism(HomeStreetMeshBuilder mesh, float halfWidth, float halfDepth, float bevel, float y0, float y1, Vector2 uv, Vector3 offset)
        {
            int start = mesh.VertexCount;
            float hw = halfWidth, hd = halfDepth, b = bevel;
            // 從上面看逆時針（+X 往 +Z）
            var ring = new[]
            {
                new Vector3(hw, 0f, -hd + b), new Vector3(hw, 0f, hd - b), new Vector3(hw - b, 0f, hd), new Vector3(-hw + b, 0f, hd),
                new Vector3(-hw, 0f, hd - b), new Vector3(-hw, 0f, -hd + b), new Vector3(-hw + b, 0f, -hd), new Vector3(hw - b, 0f, -hd),
            };
            for (int i = 0; i < ring.Length; i++)
            {
                Vector3 a = ring[i] + offset, c = ring[(i + 1) % ring.Length] + offset;
                Vector3 outward = Vector3.Cross(c - a, Vector3.up);
                ParkParts.Quad(mesh, a + Vector3.up * y0, c + Vector3.up * y0, c + Vector3.up * y1, a + Vector3.up * y1, -outward);
            }
            var top = new Vector3[ring.Length];
            var bottom = new Vector3[ring.Length];
            for (int i = 0; i < ring.Length; i++)
            {
                top[ring.Length - 1 - i] = ring[i] + offset + Vector3.up * y1;
                bottom[i] = ring[i] + offset + Vector3.up * y0;
            }
            mesh.AddPolygon(top);
            mesh.AddPolygon(bottom);
            mesh.SetUvFrom(start, uv);
        }

        // ---- 支架 ----

        static void BuildSupport(AmusementParkContext c)
        {
            AmusementParkMaterials m = c.M;
            Vector3 hub = S.WheelHub;
            var bearing = new Vector3(hub.x, hub.y, S.BearingZ);
            HomeStreetMeshBuilder paint = c.Mesh(m.WheelPaint, bearing);
            HomeStreetMeshBuilder steel = c.Mesh(m.WheelSteel, bearing);
            // 軸、軸承
            steel.AddCylinder(new Vector3(hub.x, hub.y, S.RimBackZ + 0.3f), bearing + Vector3.forward * 0.4f, 0.35f, 0.35f, 16, false, true);
            paint.AddBox(bearing + Vector3.forward * 0.2f, new Vector3(1.4f, 1.6f, 1.0f));
            // A 字形的腳（輪子後面）：兩支，往外張；往後撐的兩支斜腳；中間兩道橫樑
            var feet = new[] { new Vector3(-10.5f, 0f, S.BearingZ + 0.6f), new Vector3(10.5f, 0f, S.BearingZ + 0.6f) };
            var rakes = new[] { new Vector3(-4.5f, 0f, 43.5f), new Vector3(4.5f, 0f, 43.5f) };
            foreach (Vector3 foot in feet)
            {
                P.Beam(paint, bearing + new Vector3(Mathf.Sign(foot.x) * 0.5f, -0.4f, 0.2f), foot + Vector3.up * 0.4f, 0.7f, 0.6f);
                c.Mesh(m.Curb, foot).AddBox(foot + Vector3.up * 0.2f, new Vector3(1.6f, 0.4f, 1.6f), bottom: false);
            }
            foreach (Vector3 foot in rakes)
            {
                P.Beam(paint, bearing + new Vector3(Mathf.Sign(foot.x) * 0.4f, -0.5f, 0.5f), foot + Vector3.up * 0.4f, 0.5f, 0.5f);
                c.Mesh(m.Curb, foot).AddBox(foot + Vector3.up * 0.2f, new Vector3(1.2f, 0.4f, 1.2f), bottom: false);
            }
            foreach (float t in new[] { 0.38f, 0.72f })
            {
                Vector3 l = Vector3.Lerp(bearing, feet[0], t), r = Vector3.Lerp(bearing, feet[1], t);
                P.Beam(paint, l, r, 0.35f, 0.35f);
                P.Beam(paint, l, Vector3.Lerp(bearing, rakes[0], t), 0.25f, 0.25f);
                P.Beam(paint, r, Vector3.Lerp(bearing, rakes[1], t), 0.25f, 0.25f);
            }
            // 支架腳邊的機械室（矮的房子，窗亮著）
            var machine = new Vector3(0f, 0f, 38.5f);
            c.Mesh(m.StallPanel, machine).AddBox(machine + Vector3.up * 1.6f, new Vector3(5.0f, 3.2f, 3.4f), bottom: false);
            c.Mesh(m.Canopy, machine).AddBox(machine + Vector3.up * 3.28f, new Vector3(5.4f, 0.16f, 3.8f));
            c.Mesh(m.GondolaWindowGlow, machine).AddBox(machine + new Vector3(-1.2f, 2.0f, -1.71f), new Vector3(1.2f, 0.6f, 0.02f));
        }

        // ---- 搭乘處 ----

        static void BuildStation(AmusementParkContext c)
        {
            AmusementParkMaterials m = c.M;
            float ph = S.PlatformHeight, hw = S.PlatformHalfWidth;
            var at = new Vector3(0f, 0f, 27f);
            HomeStreetMeshBuilder deck = c.Mesh(m.Deck, at);
            HomeStreetMeshBuilder panel = c.Mesh(m.StallPanel, at);
            HomeStreetMeshBuilder matte = c.Mesh(m.Matte.Material, at);
            HomeStreetMeshBuilder glossy = c.Mesh(m.Glossy.Material, at);
            // 月台（南、北）、車廂通過的槽的底
            deck.AddBoxMinMax(-hw, hw, ph - 0.05f, ph, S.StairsZMax, S.PlatformSouthZMax, bottom: false);
            panel.AddBoxMinMax(-hw, hw, 0f, ph - 0.05f, S.StairsZMax, S.PlatformSouthZMax, bottom: false);
            deck.AddBoxMinMax(-hw, hw, ph - 0.05f, ph, S.PlatformSlotZMax, S.PlatformNorthZMax, bottom: false);
            panel.AddBoxMinMax(-hw, hw, 0f, ph - 0.05f, S.PlatformSlotZMax, S.PlatformNorthZMax, bottom: false);
            deck.AddBoxMinMax(-hw, hw, 0f, 0.25f, S.PlatformSouthZMax, S.PlatformSlotZMax, bottom: false);
            // 月台正面（朝廣場）的裝飾：一條紅色的帶子
            P.Box(glossy, new Vector3(0f, ph - 0.12f, S.StairsZMax - 0.005f), new Vector3(hw * 2f, 0.08f, 0.012f), AmusementPalette.Uv(GlossyColor.PaintRed));
            c.Solid("搭乘處的月台", new Vector3(0f, ph / 2f, (S.StairsZMax + S.PlatformSouthZMax) / 2f), new Vector3(hw * 2f, ph, S.PlatformSouthZMax - S.StairsZMax));
            c.Solid("搭乘處的月台", new Vector3(0f, ph / 2f, (S.PlatformSlotZMax + S.PlatformNorthZMax) / 2f), new Vector3(hw * 2f, ph, S.PlatformNorthZMax - S.PlatformSlotZMax));
            // 樓梯：6 階（踏板的前緣一條深色的止滑條）
            float rise = ph / S.StairRisers, run = (S.StairsZMax - S.StairsZMin) / (S.StairRisers - 1);
            for (int k = 1; k < S.StairRisers; k++)
            {
                float z0 = S.StairsZMin + (k - 1) * run;
                deck.AddBoxMinMax(-S.StairsHalfWidth, S.StairsHalfWidth, 0f, k * rise, z0, S.StairsZMax, bottom: false);
                P.Box(matte, new Vector3(0f, k * rise + 0.002f, z0 + 0.03f), new Vector3(S.StairsHalfWidth * 2f, 0.006f, 0.05f), AmusementPalette.Uv(MatteColor.StairNosing));
            }
            c.Solid("搭乘處的樓梯", new Vector3(0f, ph / 2f, (S.StairsZMin + S.StairsZMax) / 2f), new Vector3(S.StairsHalfWidth * 2f, ph, S.StairsZMax - S.StairsZMin));
            // 樓梯兩側的扶手（斜的，柱子三支）
            HomeStreetMeshBuilder rail = c.Mesh(m.MetalWhite, at);
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (S.StairsHalfWidth - 0.05f);
                var a = new Vector3(x, 0.9f, S.StairsZMin + 0.1f);
                var b = new Vector3(x, ph + 0.9f, S.StairsZMax);
                rail.AddCylinder(a, b, 0.025f, 0.025f, 8, true, true);
                foreach (float t in new[] { 0f, 0.5f, 1f })
                {
                    Vector3 top = Vector3.Lerp(a, b, t);
                    rail.AddCylinder(new Vector3(x, Mathf.Lerp(0f, ph, t), top.z), top, 0.02f, 0.02f, 6, false, false);
                }
            }
            // 月台邊的欄杆（南側月台的西段、東段，靠車廂那一側留出上下車的開口）
            foreach (float side in new[] { -1f, 1f })
            {
                float x0 = side * S.StairsHalfWidth, x1 = side * (hw - 0.1f);
                RailLine(rail, new Vector3(x0, ph, S.StairsZMax + 0.05f), new Vector3(x1, ph, S.StairsZMax + 0.05f), 1.0f);
                RailLine(rail, new Vector3(side * (hw - 0.05f), ph, S.StairsZMax + 0.05f), new Vector3(side * (hw - 0.05f), ph, S.PlatformSouthZMax - 0.05f), 1.0f);
                RailLine(rail, new Vector3(side * 1.3f, ph, S.PlatformSouthZMax - 0.05f), new Vector3(side * (hw - 0.05f), ph, S.PlatformSouthZMax - 0.05f), 1.0f);
            }
            // 沒有屋頂（小的觀覽車很多都沒有）：排隊時抬頭就是整個輪子。月台正面的欄杆上一排燈泡、樓梯口兩側各一盞小燈
            AmusementParkLightPoints bulbs = c.StaticLights;
            for (float x = -hw + 0.1f; x <= hw - 0.1f + 1e-3f; x += 0.3f)
                if (Mathf.Abs(x) > S.StairsHalfWidth + 0.05f)
                    bulbs.Add(new Vector3(x, ph + 1.04f, S.StairsZMax + 0.05f), S.BulbColor, 0.028f, 8f, 0f, x * 0.05f, 0.05f);
            foreach (float side in new[] { -1f, 1f })
            {
                var post = new Vector3(side * (S.StairsHalfWidth + 0.12f), ph, S.StairsZMax + 0.1f);
                rail.AddCylinder(post, post + Vector3.up * 1.6f, 0.05f, 0.04f, 10, false, false);
                c.Mesh(m.LampGlass, at).AddSphere(post + Vector3.up * 1.72f, Vector3.one * 0.12f, 12, 8);
            }
            // 操作員的小亭子（窗亮著）
            Rect booth = S.BoothRect;
            HomeStreetMeshBuilder canopy = c.Mesh(m.Canopy, at);
            panel.AddBoxMinMax(booth.xMin, booth.xMax, ph, ph + 2.3f, booth.yMin, booth.yMax, bottom: false);
            c.Mesh(m.GondolaWindowGlow, at).AddBoxMinMax(booth.xMin - 0.01f, booth.xMax + 0.01f, ph + 1.0f, ph + 1.8f, booth.yMin + 0.15f, booth.yMax - 0.15f, bottom: false);
            canopy.AddBoxMinMax(booth.xMin - 0.1f, booth.xMax + 0.1f, ph + 2.3f, ph + 2.4f, booth.yMin - 0.1f, booth.yMax + 0.1f);
            c.Solid("操作員的亭子", new Vector3(booth.center.x, ph + 1.15f, booth.center.y), new Vector3(booth.width, 2.3f, booth.height));
            // 排隊的欄杆（地面上，從 21.9 到樓梯）
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * S.QueueRailX;
                RailLine(rail, new Vector3(x, 0f, S.QueueRailZMin), new Vector3(x, 0f, S.StairsZMin - 0.02f), S.QueueRailHeight);
                c.Solid(QueueRailName, new Vector3(x, S.QueueRailHeight / 2f, (S.QueueRailZMin + S.StairsZMin) / 2f),
                    new Vector3(2f * S.QueueRailRadius, S.QueueRailHeight, S.StairsZMin - S.QueueRailZMin));
            }
            // 樓梯東邊那根燈柱上往排隊處照的燈（排隊的兩個人臉上有光：從右前方的上面）
            Vector3 lamp = new Vector3(S.Poles[4].x - 0.15f, S.PoleHeight - 0.5f, S.Poles[4].z - 0.1f);
            Vector3 queue = (S.WheelQueuePlayer + S.WheelQueueHeroine) / 2f + Vector3.up * 1.3f;
            c.Spot(c.Lights, StationLightName, lamp, queue - lamp, 9f, 95f, 50f, 9f, WarmWhite, false);
        }

        /// <summary>一段欄杆：柱子（約每 0.9 公尺一支）、頂上的扶手、中間一條橫桿。from、to 在地面（或月台面）上。</summary>
        static void RailLine(HomeStreetMeshBuilder mesh, Vector3 from, Vector3 to, float height)
        {
            float length = Vector3.Distance(from, to);
            int posts = Mathf.Max(1, Mathf.RoundToInt(length / 0.9f));
            for (int i = 0; i <= posts; i++)
            {
                Vector3 p = Vector3.Lerp(from, to, (float)i / posts);
                mesh.AddCylinder(p, p + Vector3.up * height, 0.022f, 0.022f, 6, false, true);
            }
            mesh.AddCylinder(from + Vector3.up * height, to + Vector3.up * height, 0.025f, 0.025f, 8, true, true);
            mesh.AddCylinder(from + Vector3.up * (height * 0.5f), to + Vector3.up * (height * 0.5f), 0.015f, 0.015f, 6, true, true);
        }
    }
}
