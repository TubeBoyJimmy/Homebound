using System.Collections.Generic;
using UnityEngine;
using X = Homebound.Runtime.Locations.TrainExteriorSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 用程式做列車外觀的網格（尺寸見 <see cref="TrainExteriorSpec"/>，材質見 <see cref="TrainExteriorMaterials"/>）：
    /// 一節車一個網格（同一種樣子的車廂共用同一個網格），內容是
    /// 不鏽鋼的車體和一條色帶、每側 4 道雙開門和門間的大車窗（位置、大小和車內完全一樣）、從車窗和車門看得到的亮著的車內、
    /// 車頂（冷氣機、集電弓）、車底的設備箱、轉向架、車端的連結幌；先頭車另外有駕駛室的車頭（前窗、頭燈和尾燈、暗的行先顯示器、排障器）。
    /// 月台那一側會開的門板另外做成兩個網格（往 +Z 滑的一組、往 −Z 滑的一組，<see cref="BuildMovingLeaves"/>），開關門就是移動這兩個物件。
    /// 車廂座標：中心在原點、車內地板 y = 0、+Z 是前進方向、駕駛室在 +Z 端；沒有任何文字、數字或標誌。
    /// </summary>
    public static class TrainExteriorBuilder
    {
        /// <summary>一節車的樣子。</summary>
        public readonly struct CarStyle
        {
            /// <summary>有駕駛室（在 +Z 端）。</summary>
            public readonly bool Cab;
            /// <summary>駕駛室亮頭燈（車頭）；false 時亮尾燈（車尾）。</summary>
            public readonly bool HeadlightsOn;
            public readonly bool Pantograph;
            /// <summary>月台那一側的門板另外做成會動的網格：這個網格只留門洞（門開著時看得到車內）。</summary>
            public readonly bool PlatformDoorsMove;

            public CarStyle(bool cab, bool headlightsOn, bool pantograph, bool platformDoorsMove)
            {
                Cab = cab;
                HeadlightsOn = headlightsOn;
                Pantograph = pantograph;
                PlatformDoorsMove = platformDoorsMove;
            }

            /// <summary>網格的名字（同一種樣子共用一個網格）。</summary>
            public string Name => (Cab ? (HeadlightsOn ? "CabHead" : "CabTail") : "Middle") + (Pantograph ? "Pantograph" : "") + (PlatformDoorsMove ? "OpenDoors" : "");
        }

        /// <summary>外板（車體的外面）的 |x|。</summary>
        public const float Skin = X.BodyHalfWidth;
        /// <summary>車內的牆面（從門、窗看進去的車內從這裡開始）。</summary>
        public const float InnerWall = TrainCarSpec.HalfWidth;
        /// <summary>門板外面的 |x|：比外板凹 5 公釐。</summary>
        public const float LeafOuter = Skin - 0.005f;
        public const float LeafThickness = 0.03f;
        /// <summary>門板上的窗（和車內的門一樣）：高 0.95–1.75 公尺，外側的框 7 公分、中間那一側 5 公分。</summary>
        public const float LeafWindowBottom = 0.95f;
        public const float LeafWindowTop = 1.75f;
        const float LeafOuterStile = 0.07f;
        const float LeafInnerStile = 0.05f;
        /// <summary>兩片門板中間的縫的一半（關好時兩片相距 1 公分，和車內的門一樣）。</summary>
        public const float LeafGap = 0.005f;
        const float DoorTop = TrainCarSpec.DoorHeight;
        /// <summary>車內的長度（看得到的車內只做到車端牆的內側）。</summary>
        const float InteriorEnd = X.BodyHalfLength - 0.1f;
        /// <summary>集電弓的位置（推估：在一端的轉向架附近）。</summary>
        public const float PantographZ = 6.2f;

        static readonly int[] Sides = { -1, 1 };

        static Vector2 U(TrainSwatch swatch) => TrainExteriorMaterials.Uv(swatch);

        /// <summary>車體斷面的上半部（車頂）：從 +X 的側牆上緣經過車頂到 -X（推估：側面平、肩部圓、車頂幾乎平）。</summary>
        public static readonly Vector2[] RoofProfile = BuildRoofProfile();

        static Vector2[] BuildRoofProfile()
        {
            var right = new[]
            {
                new Vector2(Skin, X.EaveY),
                new Vector2(1.465f, 2.205f),
                new Vector2(1.44f, 2.26f),
                new Vector2(1.40f, 2.305f),
                new Vector2(1.33f, 2.35f),
                new Vector2(1.23f, 2.39f),
                new Vector2(1.05f, 2.43f),
                new Vector2(0.70f, 2.46f),
            };
            var points = new List<Vector2>(right);
            points.Add(new Vector2(0f, X.RoofTopY));
            for (int i = right.Length - 1; i >= 0; i--) points.Add(new Vector2(-right[i].x, right[i].y));
            return points.ToArray();
        }

        /// <summary>肩部（不鏽鋼）和車頂中間（灰色）的分界：斷面上第幾段開始是車頂。</summary>
        const int ShoulderSegments = 4;

        // ---- 一節車 ----

        /// <summary>建一節車的網格。</summary>
        public static Mesh BuildCar(CarStyle style, string name)
        {
            TrainMesh m = BuildCarGeometry(style);
            return m.ToMesh(name);
        }

        /// <summary>一節車的幾何（測試用：不建 Unity 的網格也數得到三角形）。</summary>
        public static TrainMesh BuildCarGeometry(CarStyle style)
        {
            var m = new TrainMesh();
            float zBack = -X.BodyHalfLength;
            float zFront = style.Cab ? X.CabFrontZ : X.BodyHalfLength;
            foreach (int s in Sides)
                AddSide(m, s, zBack, zFront, style, leavesInBody: !(style.PlatformDoorsMove && s == X.PlatformSide));
            AddInterior(m);
            AddRoof(m, zBack, zFront);
            AddEnd(m, zBack, -1);
            if (style.Cab) AddCab(m, style.HeadlightsOn);
            else AddEnd(m, zFront, 1);
            m.RectY(X.SillY, -Skin, Skin, zBack, zFront, -1, U(TrainSwatch.Underfloor));
            AddAirConditioner(m);
            if (style.Pantograph) AddPantograph(m, PantographZ);
            AddUnderfloor(m);
            foreach (int b in Sides) AddBogie(m, b * X.BogieHalfSpacing);
            return m;
        }

        /// <summary>
        /// 月台那一側會動的門板：half = -1 是每道門往 −Z 滑的那一片、+1 是往 +Z 滑的那一片（4 道門合併成一個網格）。
        /// 關著的位置和車體網格裡的門板一樣；開門時整個網格沿 z 移動 <see cref="TrainExteriorSpec.DoorDisplacement"/>，滑進外板後面的門袋。
        /// </summary>
        public static Mesh BuildMovingLeaves(int half, string name)
        {
            var m = new TrainMesh();
            foreach (float door in TrainCarSpec.DoorCenters) AddLeaf(m, X.PlatformSide, door, half, edges: true);
            return m.ToMesh(name);
        }

        // ---- 側面：外板、色帶、門洞和窗洞、門板 ----

        /// <summary>側面的開口：門（地板到門頂）和窗（窗下緣到窗上緣），依 z 排好。</summary>
        public readonly struct Opening
        {
            public readonly float Z0, Z1, Y0, Y1;
            public readonly bool Door;

            public Opening(float z0, float z1, float y0, float y1, bool door)
            {
                Z0 = z0;
                Z1 = z1;
                Y0 = y0;
                Y1 = y1;
                Door = door;
            }

            public float Center => (Z0 + Z1) / 2f;
        }

        /// <summary>一側的門洞和窗洞（車廂座標）。先頭車在駕駛室那一端的最後一扇窗換成乘務員室的門（沒有窗洞）。</summary>
        public static List<Opening> Openings(bool cab)
        {
            var list = new List<Opening>();
            float half = TrainCarSpec.DoorWidth / 2f;
            foreach (float d in TrainCarSpec.DoorCenters) list.Add(new Opening(d - half, d + half, 0f, DoorTop, true));
            float lastDoor = TrainCarSpec.DoorCenters[TrainCarSpec.DoorsPerSide - 1];
            foreach ((float a, float b) in X.WindowRanges())
            {
                if (cab && a > lastDoor) continue;
                list.Add(new Opening(a, b, TrainCarSpec.WindowBottom, TrainCarSpec.WindowTop, false));
            }
            list.Sort((p, q) => p.Z0.CompareTo(q.Z0));
            return list;
        }

        static void AddSide(TrainMesh m, int s, float zBack, float zFront, CarStyle style, bool leavesInBody)
        {
            float x = s * Skin;
            float xi = s * InnerWall;
            List<Opening> openings = Openings(style.Cab);

            // 外板：一條一條水平的帶子，遇到開口就斷開（色帶那一條是色帶的顏色）
            float[] ys = { X.SillY, 0f, X.BandBottom, X.BandTop, TrainCarSpec.WindowBottom, TrainCarSpec.WindowTop, DoorTop, X.EaveY };
            for (int k = 0; k < ys.Length - 1; k++)
            {
                float y0 = ys[k], y1 = ys[k + 1];
                Vector2 uv = U(Mathf.Approximately(y0, X.BandBottom) ? TrainSwatch.Band : TrainSwatch.Steel);
                float cursor = zBack;
                foreach (Opening o in openings)
                {
                    if (o.Y0 > y0 + 1e-4f || o.Y1 < y1 - 1e-4f) continue;
                    if (o.Z0 > cursor + 1e-4f) m.RectX(x, y0, y1, cursor, o.Z0, s, uv);
                    cursor = Mathf.Max(cursor, o.Z1);
                }
                if (cursor < zFront - 1e-4f) m.RectX(x, y0, y1, cursor, zFront, s, uv);
            }

            // 開口的四周：從外板到車內的牆（窗是黑色的窗框，門是門框和門檻）
            foreach (Opening o in openings)
            {
                Vector2 frame = U(o.Door ? TrainSwatch.DoorFrame : TrainSwatch.Rubber);
                m.Quad(new Vector3(x, o.Y1, o.Z0), new Vector3(xi, o.Y1, o.Z0), new Vector3(xi, o.Y1, o.Z1), new Vector3(x, o.Y1, o.Z1), Vector3.down, frame);
                m.Quad(new Vector3(x, o.Y0, o.Z0), new Vector3(xi, o.Y0, o.Z0), new Vector3(xi, o.Y1, o.Z0), new Vector3(x, o.Y1, o.Z0), Vector3.forward, frame);
                m.Quad(new Vector3(x, o.Y0, o.Z1), new Vector3(xi, o.Y0, o.Z1), new Vector3(xi, o.Y1, o.Z1), new Vector3(x, o.Y1, o.Z1), Vector3.back, frame);
                Vector2 bottom = o.Door ? U(TrainSwatch.Sill) : frame;
                m.Quad(new Vector3(x, o.Y0, o.Z0), new Vector3(xi, o.Y0, o.Z0), new Vector3(xi, o.Y0, o.Z1), new Vector3(x, o.Y0, o.Z1), Vector3.up, bottom);
                if (o.Door && leavesInBody)
                {
                    AddLeaf(m, s, o.Center, -1, edges: false);
                    AddLeaf(m, s, o.Center, 1, edges: false);
                }
            }

            // 窗上方的行先顯示器（暗的面板，沒有任何內容）
            m.RectX(s * (Skin + 0.002f), 1.88f, 2.06f, -5.27f, -4.37f, s, U(TrainSwatch.DestinationPanel));
            // 側牆上緣的雨水槽（一條細細的突出，車身的輪廓比較清楚）
            float gx0 = s > 0 ? Skin : -Skin - 0.015f;
            float gx1 = s > 0 ? Skin + 0.015f : -Skin;
            m.Box(new Vector3(gx0, X.EaveY - 0.03f, zBack), new Vector3(gx1, X.EaveY + 0.015f, zFront), U(TrainSwatch.Steel),
                (s > 0 ? TrainMesh.Faces.PosX : TrainMesh.Faces.NegX) | TrainMesh.Faces.PosY | TrainMesh.Faces.NegY);

            if (style.Cab) AddCrewDoor(m, s);
        }

        /// <summary>
        /// 一片門板（關著的位置）：half = -1 是往 −Z 滑的那一片、+1 是往 +Z 滑的那一片。正面在門窗的四周分成幾塊，門窗看得到亮著的門區；
        /// edges 時加上和另一片相接的那一邊（黑色的橡膠，門開一點點時看得到）。
        /// </summary>
        static void AddLeaf(TrainMesh m, int s, float door, int half, bool edges)
        {
            float zIn = door + half * LeafGap;
            float zOut = door + half * (X.DoorOpenDistance - LeafGap);
            float z0 = Mathf.Min(zIn, zOut), z1 = Mathf.Max(zIn, zOut);
            float wIn = zIn + half * LeafInnerStile;
            float wOut = zOut - half * LeafOuterStile;
            float w0 = Mathf.Min(wIn, wOut), w1 = Mathf.Max(wIn, wOut);
            float x = s * LeafOuter;
            Vector2 steel = U(TrainSwatch.DoorSteel);
            m.RectX(x, 0f, LeafWindowBottom, z0, z1, s, steel);
            m.RectX(x, LeafWindowTop, DoorTop, z0, z1, s, steel);
            m.RectX(x, LeafWindowBottom, LeafWindowTop, z0, w0, s, steel);
            m.RectX(x, LeafWindowBottom, LeafWindowTop, w1, z1, s, steel);
            m.RectX(x, LeafWindowBottom, LeafWindowTop, w0, w1, s, U(TrainSwatch.DoorWindow));
            if (!edges) return;
            float xi = s * (LeafOuter - LeafThickness);
            m.Quad(new Vector3(x, 0f, zIn), new Vector3(xi, 0f, zIn), new Vector3(xi, DoorTop, zIn), new Vector3(x, DoorTop, zIn), new Vector3(0f, 0f, -half), U(TrainSwatch.Rubber));
        }

        /// <summary>駕駛室側面的乘務員室門：只是外板上的接縫和一扇小窗（推估）。</summary>
        static void AddCrewDoor(TrainMesh m, int s)
        {
            float x = s * (Skin + 0.002f);
            Vector2 seam = U(TrainSwatch.Rubber);
            const float z0 = 9.0f, z1 = 9.62f, top = 1.80f;
            m.RectX(x, 0.02f, top, z0 - 0.006f, z0 + 0.006f, s, seam);
            m.RectX(x, 0.02f, top, z1 - 0.006f, z1 + 0.006f, s, seam);
            m.RectX(x, top - 0.012f, top, z0, z1, s, seam);
            m.RectX(x, 1.12f, 1.60f, 9.10f, 9.52f, s, U(TrainSwatch.GlossBlack));
            m.RectX(s * (Skin + 0.004f), 0.95f, 1.15f, 9.54f, 9.56f, s, seam);
        }

        // ---- 從車窗、車門看進去的車內（只靠發光） ----

        /// <summary>
        /// 車內：地板、天花板（兩條 LED 燈帶）、兩側的牆（座椅的顏色、對面暗的車窗、車門）、兩端的牆（貫通門）。
        /// 每一面只朝車內：從外面隔著車窗、車門往裡看，看到的是對面的牆、地板和天花板，近的這一面牆看不到（背面不畫）。
        /// </summary>
        static void AddInterior(TrainMesh m)
        {
            float w = InnerWall;
            float z0 = -InteriorEnd, z1 = InteriorEnd;
            float ceiling = TrainCarSpec.CeilingHeight;
            m.RectY(0f, -w, w, z0, z1, 1, U(TrainSwatch.InteriorFloor));
            m.RectY(ceiling, -w, w, z0, z1, -1, U(TrainSwatch.InteriorCeiling));
            foreach (float lx in new[] { -0.55f, 0.55f })
                m.RectY(ceiling - 0.006f, lx - 0.045f, lx + 0.045f, z0 + 0.6f, z1 - 0.6f, -1, U(TrainSwatch.InteriorLed));

            float half = TrainCarSpec.DoorWidth / 2f;
            foreach (int s in Sides)
            {
                float x = s * w;
                float cursor = z0;
                foreach (float d in TrainCarSpec.DoorCenters)
                {
                    InteriorSeatSection(m, x, -s, cursor, d - half);
                    InteriorDoorSection(m, x, -s, d - half, d + half);
                    cursor = d + half;
                }
                InteriorSeatSection(m, x, -s, cursor, z1);
            }

            foreach (int e in Sides)
            {
                float z = e * InteriorEnd;
                Vector2 wall = U(TrainSwatch.InteriorWall);
                m.RectZ(z, -w, -0.45f, 0f, ceiling, -e, wall);
                m.RectZ(z, 0.45f, w, 0f, ceiling, -e, wall);
                m.RectZ(z, -0.45f, 0.45f, 1.9f, ceiling, -e, wall);
                m.RectZ(z, -0.45f, 0.45f, 0f, 1.9f, -e, U(TrainSwatch.InteriorDoor));
            }
        }

        static void InteriorSeatSection(TrainMesh m, float x, int facing, float z0, float z1)
        {
            m.RectX(x, 0f, 0.36f, z0, z1, facing, U(TrainSwatch.InteriorSeatBase));
            m.RectX(x, 0.36f, 0.80f, z0, z1, facing, U(TrainSwatch.InteriorSeat));
            m.RectX(x, 0.80f, TrainCarSpec.WindowBottom, z0, z1, facing, U(TrainSwatch.InteriorWall));
            m.RectX(x, TrainCarSpec.WindowBottom, TrainCarSpec.WindowTop, z0, z1, facing, U(TrainSwatch.InteriorWindow));
            m.RectX(x, TrainCarSpec.WindowTop, TrainCarSpec.CeilingHeight, z0, z1, facing, U(TrainSwatch.InteriorWall));
        }

        static void InteriorDoorSection(TrainMesh m, float x, int facing, float z0, float z1)
        {
            m.RectX(x, 0f, LeafWindowBottom, z0, z1, facing, U(TrainSwatch.InteriorDoor));
            m.RectX(x, LeafWindowBottom, LeafWindowTop, z0, z1, facing, U(TrainSwatch.InteriorDoorWindow));
            m.RectX(x, LeafWindowTop, DoorTop, z0, z1, facing, U(TrainSwatch.InteriorDoor));
            m.RectX(x, DoorTop, TrainCarSpec.CeilingHeight, z0, z1, facing, U(TrainSwatch.InteriorWall));
        }

        // ---- 車頂、車端 ----

        static void AddRoof(TrainMesh m, float zBack, float zFront)
        {
            int last = RoofProfile.Length - 2;
            m.ExtrudeZ(RoofProfile, zBack, zFront, new Vector2(0f, 1f),
                i => U(i < ShoulderSegments || i > last - ShoulderSegments ? TrainSwatch.Steel : TrainSwatch.Roof), smooth: true);
        }

        /// <summary>車體的斷面（車端牆、車頭的前面）：側面從下緣到雨水槽，再沿著車頂繞過去。</summary>
        static List<Vector3> CrossSection(float z)
        {
            var points = new List<Vector3> { new Vector3(-Skin, X.SillY, z), new Vector3(Skin, X.SillY, z) };
            foreach (Vector2 p in RoofProfile) points.Add(new Vector3(p.x, p.y, z));
            return points;
        }

        /// <summary>車端（沒有駕駛室的那一端）：斷面的牆，加上半截連結幌（兩節之間的另一半是隔壁那一節的）。e = ±1。</summary>
        static void AddEnd(TrainMesh m, float zEnd, int e)
        {
            m.Polygon(CrossSection(zEnd), new Vector3(0f, 0f, e), U(TrainSwatch.Steel));
            // 連結幌：一寬一窄交錯的摺子，伸到兩節的正中間（車端再往外 0.2 公尺）
            const int folds = 5;
            float step = (StationPlatformSpec.CarPitch / 2f - X.BodyHalfLength) / folds;
            for (int i = 0; i < folds; i++)
            {
                float za = zEnd + e * step * i;
                float zb = za + e * step;
                bool wide = i % 2 == 0;
                float hw = wide ? 0.63f : 0.60f;
                float top = wide ? 2.12f : 2.08f;
                m.Box(new Vector3(-hw, 0.02f, Mathf.Min(za, zb)), new Vector3(hw, top, Mathf.Max(za, zb)), U(TrainSwatch.Gangway),
                    TrainMesh.Faces.PosX | TrainMesh.Faces.NegX | TrainMesh.Faces.PosY);
            }
        }

        /// <summary>
        /// 駕駛室的車頭（+Z 端）：平的前面，上半部是亮面的黑（前窗）、中間一根窗柱、最上面一塊暗的行先顯示器；
        /// 下半部有色帶、左右兩組燈（亮的是頭燈或尾燈）、底下的排障器和連結器。形狀刻意做得普通，不像任何一家的車型。
        /// </summary>
        static void AddCab(TrainMesh m, bool headlightsOn)
        {
            float z = X.CabFrontZ;
            m.Polygon(CrossSection(z), Vector3.forward, U(TrainSwatch.Steel));
            m.RectZ(z + 0.004f, -1.30f, 1.30f, 1.02f, 2.08f, 1, U(TrainSwatch.GlossBlack));
            m.RectZ(z + 0.008f, -0.05f, 0.05f, 1.06f, 1.82f, 1, U(TrainSwatch.SteelDark));
            m.RectZ(z + 0.008f, -0.45f, 0.45f, 1.86f, 2.03f, 1, U(TrainSwatch.DestinationPanel));
            m.RectZ(z + 0.004f, -0.90f, 0.90f, X.BandBottom, X.BandTop, 1, U(TrainSwatch.Band));
            foreach (int sx in Sides)
            {
                float x0 = sx > 0 ? 0.93f : -1.31f;
                float x1 = sx > 0 ? 1.31f : -0.93f;
                m.Box(new Vector3(x0, 0.56f, z), new Vector3(x1, 0.96f, z + 0.04f), U(TrainSwatch.GlossBlack), TrainMesh.Faces.All & ~TrainMesh.Faces.NegZ);
                float lx0 = sx > 0 ? 0.98f : -1.26f;
                float lx1 = sx > 0 ? 1.26f : -0.98f;
                m.RectZ(z + 0.042f, lx0, lx1, 0.80f, 0.91f, 1, U(headlightsOn ? TrainSwatch.HeadlightOn : TrainSwatch.LampOff));
                m.RectZ(z + 0.042f, lx0, lx1, 0.61f, 0.71f, 1, U(headlightsOn ? TrainSwatch.TaillightOff : TrainSwatch.TaillightOn));
            }
            // 排障器、連結器
            m.Box(new Vector3(-1.12f, -0.80f, z - 0.08f), new Vector3(1.12f, X.SillY + 0.02f, z + 0.10f), U(TrainSwatch.Skirt), TrainMesh.Faces.All & ~TrainMesh.Faces.PosY);
            m.Box(new Vector3(-0.12f, -0.44f, z + 0.10f), new Vector3(0.12f, -0.24f, z + 0.34f), U(TrainSwatch.Coupler), TrainMesh.Faces.All & ~TrainMesh.Faces.NegZ);
        }

        // ---- 車頂的設備 ----

        /// <summary>車頂中間的冷氣機（頂端在軌面上 4,016.5 mm），上面兩個風扇格柵，側面百葉。</summary>
        static void AddAirConditioner(TrainMesh m)
        {
            float top = X.AirConditionerTopY;
            m.Box(new Vector3(-1.0f, 2.42f, -1.8f), new Vector3(1.0f, top, 1.8f), U(TrainSwatch.RoofEquipment), TrainMesh.Faces.NoBottom);
            foreach (float z in new[] { -0.9f, 0.9f }) m.Disc(new Vector3(0f, top + 0.003f, z), Vector3.up, 0.34f, 12, U(TrainSwatch.FanGrille));
            foreach (int s in Sides) m.RectX(s * 1.002f, 2.50f, top - 0.06f, -1.55f, 1.55f, s, U(TrainSwatch.Louver));
        }

        /// <summary>單臂式集電弓（升起，集電板頂在接觸線的高度）：四個礙子上的底座、下臂、上臂、兩條集電板和兩端的羊角。</summary>
        static void AddPantograph(TrainMesh m, float zp)
        {
            Vector2 frame = U(TrainSwatch.PantographFrame);
            foreach (int sx in Sides)
                foreach (int sz in Sides)
                    m.Cylinder(new Vector3(sx * 0.42f, 2.44f, zp + sz * 0.55f), new Vector3(sx * 0.42f, 2.65f, zp + sz * 0.55f), 0.05f, 8, U(TrainSwatch.Insulator), capA: false, capB: true);
            m.Box(new Vector3(-0.55f, 2.65f, zp - 0.70f), new Vector3(0.55f, 2.70f, zp + 0.70f), frame);

            float top = X.ContactWireY;
            var hinge = new Vector3(0f, 2.75f, zp - 0.55f);
            var knee = new Vector3(0f, 3.30f, zp + 0.80f);
            var head = new Vector3(0f, top - 0.08f, zp - 0.10f);
            m.BoxCentered(hinge, new Vector3(0.24f, 0.10f, 0.18f), frame);
            m.Beam(hinge, knee, 0.08f, 0.08f, Vector3.right, frame);
            foreach (int sx in Sides) m.Beam(knee, head + new Vector3(sx * 0.20f, 0f, 0f), 0.045f, 0.045f, Vector3.right, frame);
            m.BoxCentered(new Vector3(0f, top - 0.08f, head.z), new Vector3(0.46f, 0.04f, 0.30f), frame);
            Vector2 pan = U(TrainSwatch.PanHead);
            foreach (float dz in new[] { -0.12f, 0.12f })
            {
                float z = head.z + dz;
                m.BoxCentered(new Vector3(0f, top - 0.025f, z), new Vector3(1.0f, 0.05f, 0.05f), pan);
                foreach (int sx in Sides)
                    m.Beam(new Vector3(sx * 0.50f, top - 0.03f, z), new Vector3(sx * 0.72f, top - 0.17f, z), 0.04f, 0.04f, Vector3.forward, pan);
            }
        }

        // ---- 車底 ----

        /// <summary>兩個轉向架之間的設備箱（大小不一，推估）。</summary>
        static void AddUnderfloor(TrainMesh m)
        {
            (float z0, float z1, float halfWidth, float height, TrainSwatch swatch)[] boxes =
            {
                (-5.4f, -3.2f, 1.05f, 0.55f, TrainSwatch.Underfloor),
                (-3.0f, -1.2f, 0.95f, 0.48f, TrainSwatch.UnderfloorLight),
                (-1.0f, 0.8f, 1.10f, 0.62f, TrainSwatch.Underfloor),
                (1.0f, 2.9f, 0.90f, 0.45f, TrainSwatch.Underfloor),
                (3.1f, 5.3f, 1.05f, 0.55f, TrainSwatch.UnderfloorLight),
            };
            foreach ((float z0, float z1, float hw, float h, TrainSwatch swatch) in boxes)
                m.Box(new Vector3(-hw, X.SillY - h, z0), new Vector3(hw, X.SillY, z1), U(swatch), TrainMesh.Faces.NoTop);
        }

        /// <summary>一個轉向架（簡單的形狀）：四個車輪、兩側的框架和軸箱、空氣彈簧、中間的橫樑。</summary>
        static void AddBogie(TrainMesh m, float zb)
        {
            float wheelY = X.RailY + X.WheelRadius;
            Vector2 frame = U(TrainSwatch.Bogie);
            foreach (int dz in Sides)
            {
                float z = zb + dz * X.WheelBase / 2f;
                foreach (int sx in Sides)
                {
                    // 車輪踩在鋼軌上（鋼軌中心 = 軌距的一半再加半個軌頭），外側蓋起來；分 16 段，最低的那一點剛好在軌面
                    float rail = StationPlatformSpec.RailCenterOffset;
                    m.Cylinder(new Vector3(sx * (rail - 0.065f), wheelY, z), new Vector3(sx * (rail + 0.065f), wheelY, z), X.WheelRadius, 16, U(TrainSwatch.Wheel), capA: false, capB: true);
                    m.BoxCentered(new Vector3(sx * 0.98f, wheelY, z), new Vector3(0.24f, 0.28f, 0.30f), frame, TrainMesh.Faces.NoTop);
                }
            }
            foreach (int sx in Sides)
            {
                float x0 = sx > 0 ? 0.90f : -1.06f;
                float x1 = sx > 0 ? 1.06f : -0.90f;
                m.Box(new Vector3(x0, -0.80f, zb - 1.32f), new Vector3(x1, -0.52f, zb + 1.32f), frame, TrainMesh.Faces.NoTop);
                m.Cylinder(new Vector3(sx * 0.98f, -0.52f, zb), new Vector3(sx * 0.98f, X.SillY - 0.02f, zb), 0.26f, 12, U(TrainSwatch.AirSpring), capA: false, capB: false);
            }
            m.Box(new Vector3(-0.90f, -0.74f, zb - 0.12f), new Vector3(0.90f, -0.60f, zb + 0.12f), frame, TrainMesh.Faces.NoTop);
        }
    }
}
