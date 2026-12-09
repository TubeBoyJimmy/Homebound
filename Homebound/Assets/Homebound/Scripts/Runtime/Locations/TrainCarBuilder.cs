using System.Collections.Generic;
using UnityEngine;
using Homebound.Runtime.Interactables;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 通勤電車車廂（DESIGN.md §5 M2.5 車廂外觀 v1），全部在執行時用程式產生。尺寸與配置見 <see cref="TrainCarSpec"/>。
    /// 內容：長椅（座墊、背靠、底座）、座位端的擋板、扶桿、吊環與橫桿、行李架、側窗與窗外的 3D 夜景（<see cref="WindowScenery"/>）、
    /// 每側 4 道雙開門（門窗、門框、門上螢幕）、門邊的開關門鈕、地板（門區顏色與黃色警示帶）、
    /// 天花板（LED 燈帶、冷氣出風口）、車廂兩端的貫通門，以及燈光與後製（<see cref="CarLighting"/>）。
    /// 只有可以互動的東西（座墊、吊環、扶桿、按鈕、員工證）和地板、牆有碰撞體；裝飾品沒有，避免擋住準心。
    /// 月台那一側（<see cref="TrainExteriorSpec.PlatformSide"/>）的車門會開：門板合併成兩組會滑的網格（<see cref="CarDoorLeaves"/>），
    /// 由 <see cref="CarDoors"/> 照通勤流程開關，停站時門外有月台佈景（<see cref="StationSetPiece"/>）。機廠裡的車廂門一直關著。
    /// M5 會改成可以 additive 載入的「地點場景」，屆時可以烘焙光照。
    /// </summary>
    public static class TrainCarBuilder
    {
        const float WindowMargin = 0.12f;
        const float WindowMullion = 0.12f;
        const float DoorLeafThickness = 0.03f;
        const float RailHangerSpacing = 2.4f;

        /// <summary>
        /// 建出整節車廂。inDepot = true 時是停在機廠裡的同一節車廂（E5）：窗外換成不動的機廠夜景（<see cref="DepotScenery"/>），
        /// 車內只剩夜間待機的微弱照明，門上螢幕關掉。
        /// </summary>
        public static GameObject Build(Vector3 origin, int seed = 20261205, bool inDepot = false)
        {
            var root = new GameObject("TrainCar");
            root.transform.position = origin;
            Transform t = root.transform;
            CarMaterials m = CarMaterials.Create(seed);
            if (inDepot)
            {
                m.Led.SetColor("_EmissionColor", m.Led.GetColor("_EmissionColor") * 0.12f);
                m.Screen.SetColor("_EmissionColor", Color.black);
            }

            // 月台那一側（TrainExteriorSpec.PlatformSide）的門會開：門板做成兩組會滑的網格、牆在門的地方留開口。
            // 機廠裡的車廂門一直關著，兩側都照原本的樣子建。
            int openSide = inDepot ? 0 : TrainExteriorSpec.PlatformSide;
            BuildFloor(Group(t, "Floor"), m);
            (Transform minus, Transform plus) leaves = BuildSide(Group(t, "SideLeft"), m, -1, openSide == -1);
            (Transform minus, Transform plus) right = BuildSide(Group(t, "SideRight"), m, 1, openSide == 1);
            if (openSide == 1) leaves = right;
            BuildEnd(Group(t, "EndBack"), m, -1);
            BuildEnd(Group(t, "EndFront"), m, 1);
            BuildSeating(Group(t, "Seating"), m);
            BuildHandholds(Group(t, "Handholds"), m);
            BuildCeiling(Group(t, "Ceiling"), m);
            WindowScenery scenery = null;
            if (inDepot) DepotScenery.Build(t, seed);
            else scenery = WindowScenery.Build(t, seed);
            BuildProps(Group(t, "Props"), m);
            CarLighting.Build(t, inDepot);
            if (!inDepot)
            {
                // 開關門（讀通勤流程的狀態；沒有通勤流程時門一直關著）和停站時門外的月台佈景
                StationSetPiece platform = StationSetPiece.Build(t, openSide);
                root.AddComponent<CarDoors>().Configure(leaves.minus, leaves.plus, platform, scenery);
            }
            return root;
        }

        // ---- 地板 ----

        static void BuildFloor(Transform g, CarMaterials m)
        {
            Box(g, "Floor", new Vector3(0f, -0.05f, 0f), new Vector3(TrainCarSpec.InteriorWidth, 0.1f, TrainCarSpec.InteriorLength), m.Floor, collider: true);
            foreach (int s in Sides)
            {
                foreach (float door in TrainCarSpec.DoorCenters)
                {
                    Box(g, "DoorFloor", new Vector3(s * (TrainCarSpec.HalfWidth - 0.45f), 0.002f, door),
                        new Vector3(0.9f, 0.004f, TrainCarSpec.DoorWidth + 0.2f), m.FloorDoor);
                    Box(g, "DoorEdgeLine", new Vector3(s * (TrainCarSpec.HalfWidth - 0.07f), 0.005f, door),
                        new Vector3(0.06f, 0.004f, TrainCarSpec.DoorWidth), m.Yellow);
                }
            }
        }

        // ---- 側面：牆、窗、車門 ----

        /// <summary>
        /// 一側的牆、窗、車門。doorsOpen：這一側的門會開（月台那一側）——牆在門的地方留開口，門板放進兩組會滑的網格（<see cref="CarDoorLeaves"/>），
        /// 回傳（往 −Z 滑的、往 +Z 滑的）；不會開的那一側照原本的樣子建，回傳兩個 null。
        /// </summary>
        static (Transform minus, Transform plus) BuildSide(Transform g, CarMaterials m, int s, bool doorsOpen)
        {
            float wallX = s * (TrainCarSpec.HalfWidth + TrainCarSpec.WallThickness / 2f);
            float length = TrainCarSpec.InteriorLength;
            float bandHeight = TrainCarSpec.WindowTop - TrainCarSpec.WindowBottom;
            float bandY = (TrainCarSpec.WindowBottom + TrainCarSpec.WindowTop) / 2f;

            if (!doorsOpen)
            {
                Box(g, "WallLower", new Vector3(wallX, TrainCarSpec.WindowBottom / 2f, 0f),
                    new Vector3(TrainCarSpec.WallThickness, TrainCarSpec.WindowBottom, length), m.WallLower, collider: true);
                float upperHeight = TrainCarSpec.CeilingHeight - TrainCarSpec.WindowTop;
                Box(g, "WallUpper", new Vector3(wallX, TrainCarSpec.WindowTop + upperHeight / 2f, 0f),
                    new Vector3(TrainCarSpec.WallThickness, upperHeight, length), m.Wall, collider: true);
            }
            else
            {
                // 會開的門：牆在門的地方留開口（門板滑進牆的厚度裡，像門袋）。窗下的牆、窗上到門頂的牆在門和門之間；門頂以上整段
                float doorHalf = TrainCarSpec.DoorWidth / 2f;
                float cursor0 = -length / 2f;
                var between = new List<(float a, float b)>();
                foreach (float door in TrainCarSpec.DoorCenters)
                {
                    between.Add((cursor0, door - doorHalf));
                    cursor0 = door + doorHalf;
                }
                between.Add((cursor0, length / 2f));
                float overDoor = TrainCarSpec.DoorHeight - TrainCarSpec.WindowTop;
                foreach ((float a, float b) in between)
                {
                    Box(g, "WallLower", new Vector3(wallX, TrainCarSpec.WindowBottom / 2f, (a + b) / 2f),
                        new Vector3(TrainCarSpec.WallThickness, TrainCarSpec.WindowBottom, b - a), m.WallLower, collider: true);
                    Box(g, "WallUpper", new Vector3(wallX, TrainCarSpec.WindowTop + overDoor / 2f, (a + b) / 2f),
                        new Vector3(TrainCarSpec.WallThickness, overDoor, b - a), m.Wall, collider: true);
                }
                float aboveDoors = TrainCarSpec.CeilingHeight - TrainCarSpec.DoorHeight;
                Box(g, "WallUpper", new Vector3(wallX, TrainCarSpec.DoorHeight + aboveDoors / 2f, 0f),
                    new Vector3(TrainCarSpec.WallThickness, aboveDoors, length), m.Wall, collider: true);
            }

            // 窗戶那一段：開口（窗戶和車門）之間補上牆柱
            var windows = new List<(float a, float b)>();
            foreach (TrainCarSpec.BenchLayout bench in TrainCarSpec.Benches) windows.AddRange(WindowRanges(bench));
            var openings = new List<(float a, float b)>(windows);
            foreach (float door in TrainCarSpec.DoorCenters)
                openings.Add((door - TrainCarSpec.DoorWidth / 2f, door + TrainCarSpec.DoorWidth / 2f));
            openings.Sort((x, y) => x.a.CompareTo(y.a));
            float cursor = -length / 2f;
            foreach ((float a, float b) in openings)
            {
                if (a > cursor + 0.001f)
                    Box(g, "Pier", new Vector3(wallX, bandY, (cursor + a) / 2f), new Vector3(TrainCarSpec.WallThickness, bandHeight, a - cursor), m.Wall, collider: true);
                cursor = Mathf.Max(cursor, b);
            }
            if (cursor < length / 2f - 0.001f)
                Box(g, "Pier", new Vector3(wallX, bandY, (cursor + length / 2f) / 2f), new Vector3(TrainCarSpec.WallThickness, bandHeight, length / 2f - cursor), m.Wall, collider: true);

            foreach ((float a, float b) in windows) BuildWindow(g, m, s, a, b);
            foreach (float door in TrainCarSpec.DoorCenters) BuildDoor(g, m, s, door, doorsOpen);
            return doorsOpen ? CarDoorLeaves.Build(g, s, m.DoorSteel, m.Rubber, m.Glass) : (null, null);
        }

        static IEnumerable<(float a, float b)> WindowRanges(TrainCarSpec.BenchLayout bench)
        {
            if (bench.Seats >= TrainCarSpec.LongSeatCount)
            {
                yield return (bench.StartZ + WindowMargin, bench.CenterZ - WindowMullion / 2f);
                yield return (bench.CenterZ + WindowMullion / 2f, bench.EndZ - WindowMargin);
            }
            else
            {
                yield return (bench.StartZ + WindowMargin, bench.EndZ - WindowMargin);
            }
        }

        static void BuildWindow(Transform g, CarMaterials m, int s, float a, float b)
        {
            float bottom = TrainCarSpec.WindowBottom;
            float top = TrainCarSpec.WindowTop;
            float z = (a + b) / 2f;
            float width = b - a;
            float x = s * (TrainCarSpec.HalfWidth + TrainCarSpec.WallThickness / 2f);
            Box(g, "WindowGlass", new Vector3(x, (bottom + top) / 2f, z), new Vector3(0.01f, top - bottom, width), m.Glass);
            float frameX = s * (TrainCarSpec.HalfWidth + 0.005f);
            const float f = 0.025f;
            Box(g, "WindowFrame", new Vector3(frameX, bottom + f / 2f, z), new Vector3(0.02f, f, width), m.Rubber);
            Box(g, "WindowFrame", new Vector3(frameX, top - f / 2f, z), new Vector3(0.02f, f, width), m.Rubber);
            Box(g, "WindowFrame", new Vector3(frameX, (bottom + top) / 2f, a + f / 2f), new Vector3(0.02f, top - bottom, f), m.Rubber);
            Box(g, "WindowFrame", new Vector3(frameX, (bottom + top) / 2f, b - f / 2f), new Vector3(0.02f, top - bottom, f), m.Rubber);
        }

        /// <summary>
        /// 一道車門。doorsOpen：這一側的門會開——門板在兩組會滑的網格裡（<see cref="CarDoorLeaves"/>），這裡只放門檻；
        /// 不會開的那一側照原本的樣子放兩片關著的門板。門框、門上的螢幕兩種都一樣。
        /// </summary>
        static void BuildDoor(Transform g, CarMaterials m, int s, float door, bool doorsOpen)
        {
            Transform d = Group(g, "Door");
            float halfWidth = TrainCarSpec.DoorWidth / 2f;
            float height = TrainCarSpec.DoorHeight;
            float leafX = s * (TrainCarSpec.HalfWidth - DoorLeafThickness / 2f);
            const float windowBottom = 0.95f;
            const float windowTop = 1.75f;

            if (doorsOpen)
            {
                // 門檻：牆的開口底下（車內地板到車體外面），門打開時踩的地方
                float sillDepth = TrainExteriorSpec.BodyHalfWidth - TrainCarSpec.HalfWidth;
                Box(d, "DoorSill", new Vector3(s * (TrainCarSpec.HalfWidth + sillDepth / 2f), -0.005f, door), new Vector3(sillDepth, 0.01f, TrainCarSpec.DoorWidth), m.Stainless);
            }
            else
            {
                // 兩片門扇（關著）：下板、上板、兩側框、門窗
                foreach (int side in new[] { -1, 1 })
                {
                    float leafCenter = door + side * halfWidth / 2f;
                    float leafWidth = halfWidth - 0.01f;
                    Box(d, "DoorLeaf", new Vector3(leafX, windowBottom / 2f, leafCenter), new Vector3(DoorLeafThickness, windowBottom, leafWidth), m.DoorSteel);
                    Box(d, "DoorLeaf", new Vector3(leafX, (windowTop + height) / 2f, leafCenter), new Vector3(DoorLeafThickness, height - windowTop, leafWidth), m.DoorSteel);
                    const float outer = 0.07f;
                    const float inner = 0.05f;
                    float outerZ = leafCenter + side * (leafWidth / 2f - outer / 2f);
                    float innerZ = leafCenter - side * (leafWidth / 2f - inner / 2f);
                    Box(d, "DoorLeaf", new Vector3(leafX, (windowBottom + windowTop) / 2f, outerZ), new Vector3(DoorLeafThickness, windowTop - windowBottom, outer), m.DoorSteel);
                    Box(d, "DoorLeaf", new Vector3(leafX, (windowBottom + windowTop) / 2f, innerZ), new Vector3(DoorLeafThickness, windowTop - windowBottom, inner), m.DoorSteel);
                    float glassWidth = leafWidth - outer - inner;
                    float glassZ = leafCenter + side * ((inner - outer) / 2f);
                    Box(d, "DoorGlass", new Vector3(leafX, (windowBottom + windowTop) / 2f, glassZ), new Vector3(0.01f, windowTop - windowBottom, glassWidth), m.Glass);
                }
                // 兩片門中間的橡膠條
                Box(d, "DoorGasket", new Vector3(leafX - s * 0.005f, height / 2f, door), new Vector3(DoorLeafThickness, height, 0.02f), m.Rubber);
            }

            // 門框（不鏽鋼，凸出車壁一點）
            float frameX = s * (TrainCarSpec.HalfWidth - 0.02f);
            foreach (int side in new[] { -1, 1 })
                Box(d, "DoorFrame", new Vector3(frameX, (height + 0.04f) / 2f, door + side * (halfWidth + 0.02f)), new Vector3(0.04f, height + 0.04f, 0.04f), m.Stainless);
            Box(d, "DoorFrame", new Vector3(frameX, height + 0.02f, door), new Vector3(0.04f, 0.04f, TrainCarSpec.DoorWidth + 0.08f), m.Stainless);

            // 門上方的車內螢幕（兩面）
            const float screenY = 2.0f; // 下緣 1.89，剛好在門框上緣上方
            Box(d, "ScreenHousing", new Vector3(s * (TrainCarSpec.HalfWidth - 0.02f), screenY, door), new Vector3(0.04f, 0.22f, 0.84f), m.ScreenHousing);
            foreach (int side in new[] { -1, 1 })
                Box(d, "Screen", new Vector3(s * (TrainCarSpec.HalfWidth - 0.042f), screenY, door + side * 0.2f), new Vector3(0.005f, 0.18f, 0.34f), m.Screen);
        }

        // ---- 車廂兩端：牆與貫通門 ----

        static void BuildEnd(Transform g, CarMaterials m, int e)
        {
            float h = TrainCarSpec.CeilingHeight;
            float w = TrainCarSpec.HalfWidth;
            float wallZ = e * (TrainCarSpec.HalfLength + 0.03f);
            const float doorHalf = 0.45f;
            const float doorTop = 1.90f;
            float sideWidth = w - doorHalf;
            Box(g, "EndWall", new Vector3(-(w + doorHalf) / 2f, h / 2f, wallZ), new Vector3(sideWidth, h, 0.06f), m.Wall, collider: true);
            Box(g, "EndWall", new Vector3((w + doorHalf) / 2f, h / 2f, wallZ), new Vector3(sideWidth, h, 0.06f), m.Wall, collider: true);
            Box(g, "EndWall", new Vector3(0f, (doorTop + h) / 2f, wallZ), new Vector3(doorHalf * 2f, h - doorTop, 0.06f), m.Wall, collider: true);

            float leafZ = e * (TrainCarSpec.HalfLength - 0.015f);
            const float glassBottom = 1.0f;
            const float glassTop = 1.8f;
            const float stile = 0.12f;
            float leafWidth = doorHalf * 2f - 0.04f;
            Box(g, "GangwayDoor", new Vector3(0f, glassBottom / 2f, leafZ), new Vector3(leafWidth, glassBottom, 0.03f), m.DoorSteel, collider: true);
            Box(g, "GangwayDoor", new Vector3(0f, (glassTop + doorTop) / 2f, leafZ), new Vector3(leafWidth, doorTop - glassTop, 0.03f), m.DoorSteel);
            foreach (int side in new[] { -1, 1 })
                Box(g, "GangwayDoor", new Vector3(side * (leafWidth / 2f - stile / 2f), (glassBottom + glassTop) / 2f, leafZ), new Vector3(stile, glassTop - glassBottom, 0.03f), m.DoorSteel);
            Box(g, "GangwayGlass", new Vector3(0f, (glassBottom + glassTop) / 2f, leafZ), new Vector3(leafWidth - 2f * stile, glassTop - glassBottom, 0.01f), m.Glass);
            Box(g, "GangwayBeyond", new Vector3(0f, 1.2f, e * (TrainCarSpec.HalfLength + 0.6f)), new Vector3(1.4f, 2.4f, 0.02f), m.Dark);
        }

        // ---- 座位、擋板、扶桿 ----

        static void BuildSeating(Transform g, CarMaterials m)
        {
            float cushionX = TrainCarSpec.SeatCushionCenterX;
            float cushionY = TrainCarSpec.SeatSurfaceHeight - TrainCarSpec.SeatCushionThickness / 2f;
            const float rollRadius = 0.05f;

            foreach (int s in Sides)
            {
                foreach (TrainCarSpec.BenchLayout bench in TrainCarSpec.Benches)
                {
                    Transform b = Group(g, bench.Priority ? "PriorityBench" : "Bench");
                    Material cloth = bench.Priority ? m.PrioritySeat : m.Seat;

                    // 背靠（含上緣的圓弧）
                    float backBottom = TrainCarSpec.SeatSurfaceHeight - 0.02f;
                    float backHeight = TrainCarSpec.BackrestTop - backBottom;
                    Box(b, "Backrest", new Vector3(s * (TrainCarSpec.HalfWidth - TrainCarSpec.BackrestThickness / 2f), backBottom + backHeight / 2f, bench.CenterZ),
                        new Vector3(TrainCarSpec.BackrestThickness, backHeight, bench.Length), cloth);
                    Rod(b, "BackrestTop", new Vector3(s * (TrainCarSpec.HalfWidth - TrainCarSpec.BackrestThickness / 2f), TrainCarSpec.BackrestTop, bench.StartZ),
                        new Vector3(s * (TrainCarSpec.HalfWidth - TrainCarSpec.BackrestThickness / 2f), TrainCarSpec.BackrestTop, bench.EndZ), TrainCarSpec.BackrestThickness / 2f, cloth);

                    // 座墊下方的底座（暖氣罩），往內縮一點
                    float baseHeight = TrainCarSpec.SeatSurfaceHeight - TrainCarSpec.SeatCushionThickness;
                    Box(b, "SeatBase", new Vector3(s * (TrainCarSpec.HalfWidth - (TrainCarSpec.SeatFrontFromWall - 0.06f) / 2f), baseHeight / 2f, bench.CenterZ),
                        new Vector3(TrainCarSpec.SeatFrontFromWall - 0.06f, baseHeight, bench.Length), m.SeatBase);

                    // 每人一塊座墊（有碰撞體，掛 SeatSpot），前緣是圓弧
                    for (int i = 0; i < bench.Seats; i++)
                    {
                        float z = bench.SeatZ(i);
                        GameObject cushion = Box(b, "座位", new Vector3(s * cushionX, cushionY, z),
                            new Vector3(TrainCarSpec.SeatWidth - 0.012f, TrainCarSpec.SeatCushionThickness, TrainCarSpec.SeatDepth), cloth, collider: true);
                        cushion.transform.localRotation = Quaternion.LookRotation(new Vector3(-s, 0f, 0f), Vector3.up);
                        cushion.AddComponent<SeatSpot>().Configure(TrainCarSpec.SeatStandOffset, TrainCarSpec.SeatHipsBackOffset);
                        float rollX = s * (TrainCarSpec.SeatFrontX + rollRadius);
                        float halfSeat = (TrainCarSpec.SeatWidth - 0.012f) / 2f;
                        Rod(b, "SeatFront", new Vector3(rollX, TrainCarSpec.SeatSurfaceHeight - rollRadius, z - halfSeat),
                            new Vector3(rollX, TrainCarSpec.SeatSurfaceHeight - rollRadius, z + halfSeat), rollRadius, cloth);
                    }

                    // 7 人長椅：2-3-2 的位置各一根扶桿
                    if (bench.Seats >= TrainCarSpec.LongSeatCount)
                    {
                        foreach (int split in new[] { 2, 5 })
                        {
                            float z = bench.StartZ + split * TrainCarSpec.SeatWidth;
                            Rod(b, "扶桿", new Vector3(s * TrainCarSpec.PoleX, 0.02f, z), new Vector3(s * TrainCarSpec.PoleX, TrainCarSpec.PoleTop, z), 0.017f, m.Stainless, collider: true)
                                .AddComponent<GrabHandle>();
                        }
                    }

                    foreach (float pz in bench.PartitionZs()) BuildPartition(b, m, s, pz);
                }
            }
        }

        /// <summary>座位端的擋板：下半部實心、上半部半透明，前緣是一根可以抓的扶桿。</summary>
        static void BuildPartition(Transform g, CarMaterials m, int s, float z)
        {
            float depth = TrainCarSpec.PartitionDepth;
            float centerX = s * (TrainCarSpec.HalfWidth - depth / 2f);
            float frontX = s * (TrainCarSpec.HalfWidth - depth);
            float glassFrom = TrainCarSpec.PartitionGlassFrom;
            float top = TrainCarSpec.PartitionHeight;
            Box(g, "Partition", new Vector3(centerX, glassFrom / 2f + 0.01f, z), new Vector3(depth, glassFrom - 0.02f, TrainCarSpec.PartitionThickness), m.Partition);
            Box(g, "PartitionGlass", new Vector3(centerX - s * 0.01f, (glassFrom + top) / 2f, z), new Vector3(depth - 0.04f, top - glassFrom, 0.02f), m.PartitionGlass);
            Rod(g, "PartitionTop", new Vector3(s * TrainCarSpec.HalfWidth, top, z), new Vector3(frontX, top, z), 0.015f, m.Stainless);
            Rod(g, "扶桿", new Vector3(frontX, 0.02f, z), new Vector3(frontX, top, z), 0.017f, m.Stainless, collider: true)
                .AddComponent<GrabHandle>();
        }

        // ---- 吊環、橫桿、行李架 ----

        static void BuildHandholds(Transform g, CarMaterials m)
        {
            float railHalf = TrainCarSpec.HalfLength - 0.6f;
            float ringRadius = TrainCarSpec.StrapRingRadius;
            float ringCenterY = TrainCarSpec.StrapHandleBottom + ringRadius;
            float ringTop = TrainCarSpec.StrapHandleBottom + 2f * ringRadius;
            float priorityFrom = Mathf.Abs(TrainCarSpec.Benches[0].EndZ) - 0.1f;

            foreach (int s in Sides)
            {
                Transform side = Group(g, s < 0 ? "Left" : "Right");
                float x = s * TrainCarSpec.StrapRailX;
                Rod(side, "StrapRail", new Vector3(x, TrainCarSpec.StrapRailHeight, -railHalf), new Vector3(x, TrainCarSpec.StrapRailHeight, railHalf), 0.015f, m.Stainless);
                for (float z = -railHalf; z <= railHalf + 0.01f; z += RailHangerSpacing)
                    Rod(side, "RailHanger", new Vector3(x, TrainCarSpec.StrapRailHeight, z), new Vector3(x, TrainCarSpec.CeilingHeight, z), 0.01f, m.Stainless);

                for (float z = -railHalf + 0.15f; z <= railHalf - 0.15f + 0.001f; z += TrainCarSpec.StrapSpacing)
                {
                    bool priority = Mathf.Abs(z) >= priorityFrom;
                    Box(side, "StrapBand", new Vector3(x, (TrainCarSpec.StrapRailHeight + ringTop) / 2f, z),
                        new Vector3(0.006f, TrainCarSpec.StrapRailHeight - ringTop, 0.024f), m.StrapBand);
                    var ring = new GameObject("吊環");
                    ring.transform.SetParent(side, false);
                    ring.transform.localPosition = new Vector3(x, ringCenterY, z);
                    ring.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); // 圓環面朝向車寬方向：面對座位時看得到整個圓
                    ring.AddComponent<MeshFilter>().sharedMesh = CarMeshes.StrapRing;
                    ring.AddComponent<MeshRenderer>().sharedMaterial = priority ? m.PriorityStrapRing : m.StrapRing;
                    var collider = ring.AddComponent<BoxCollider>();
                    collider.size = new Vector3(2f * ringRadius + 0.02f, 2f * ringRadius + 0.02f, 0.03f);
                    ring.AddComponent<GrabHandle>();
                }

                foreach (TrainCarSpec.BenchLayout bench in TrainCarSpec.Benches)
                {
                    float y = bench.Priority ? TrainCarSpec.PriorityRackHeight : TrainCarSpec.LuggageRackHeight;
                    float depth = TrainCarSpec.LuggageRackDepth;
                    float length = bench.Length - 0.1f;
                    Box(side, "LuggageRack", new Vector3(s * (TrainCarSpec.HalfWidth - depth / 2f), y, bench.CenterZ), new Vector3(depth, 0.015f, length), m.Rack);
                    Rod(side, "LuggageRackEdge", new Vector3(s * (TrainCarSpec.HalfWidth - depth), y + 0.01f, bench.CenterZ - length / 2f),
                        new Vector3(s * (TrainCarSpec.HalfWidth - depth), y + 0.01f, bench.CenterZ + length / 2f), 0.012f, m.Stainless);
                    foreach (float bz in new[] { bench.CenterZ - length / 2f + 0.05f, bench.CenterZ, bench.CenterZ + length / 2f - 0.05f })
                        Box(side, "LuggageRackBracket", new Vector3(s * (TrainCarSpec.HalfWidth - depth / 2f), y - 0.04f, bz), new Vector3(depth, 0.08f, 0.02f), m.Rack);
                }
            }
        }

        // ---- 天花板 ----

        static void BuildCeiling(Transform g, CarMaterials m)
        {
            float h = TrainCarSpec.CeilingHeight;
            float length = TrainCarSpec.InteriorLength;
            Box(g, "Ceiling", new Vector3(0f, h + 0.03f, 0f), new Vector3(TrainCarSpec.InteriorWidth, 0.06f, length), m.Ceiling);
            const float chamfer = 0.16f;
            foreach (int s in Sides)
            {
                GameObject corner = Box(g, "CeilingCorner", new Vector3(s * (TrainCarSpec.HalfWidth - chamfer / 2f), h - chamfer / 2f, 0f),
                    new Vector3(chamfer * 1.5f, 0.03f, length), m.Ceiling);
                corner.transform.localRotation = Quaternion.Euler(0f, 0f, -45f * s);
                Box(g, "LedStrip", new Vector3(s * 0.55f, h - 0.012f, 0f), new Vector3(0.09f, 0.024f, length - 1.2f), m.Led);
            }
            Box(g, "AirDuct", new Vector3(0f, h - 0.02f, 0f), new Vector3(0.5f, 0.04f, length - 1.0f), m.Wall);
            for (float z = -length / 2f + 1.3f; z <= length / 2f - 1.3f; z += 1.6f)
                Box(g, "AirVent", new Vector3(0f, h - 0.041f, z), new Vector3(0.42f, 0.004f, 0.5f), m.Vent);
        }

        // ---- 道具：開關門鈕、員工證 ----

        static void BuildProps(Transform g, CarMaterials m)
        {
            // 門邊的「開」「關」按鈕（只是道具，沒有作用）：會開門的那一側（TrainExteriorSpec.PlatformSide，車廂的 +X）第 2 道門
            // 靠車廂中央那一邊的門柱上。貼在車內的牆面（|x| ≤ 1.40），碰不到滑進牆的厚度裡的門板（1.415–1.445）
            int s = TrainExteriorSpec.PlatformSide;
            float door = TrainCarSpec.DoorCenters[1];
            float z = door + TrainCarSpec.DoorWidth / 2f + 0.07f;
            float x = s * (TrainCarSpec.HalfWidth - 0.012f);
            Box(g, "ButtonPanel", new Vector3(s * (TrainCarSpec.HalfWidth - 0.004f), 1.14f, z), new Vector3(0.008f, 0.2f, 0.07f), m.ScreenHousing);
            GameObject open = Box(g, "開門鈕", new Vector3(x, 1.2f, z), new Vector3(0.02f, 0.05f, 0.05f), m.ButtonOpen, collider: true);
            open.AddComponent<PressButton>().SetDisplayName("開門鈕");
            GameObject close = Box(g, "關門鈕", new Vector3(x, 1.08f, z), new Vector3(0.02f, 0.05f, 0.05f), m.ButtonClose, collider: true);
            close.AddComponent<PressButton>().SetDisplayName("關門鈕");

            // 地上的員工證（E1 事件的道具原型）
            var cardMaterial = new Material(CarMeshes.DefaultMaterial);
            cardMaterial.SetColor("_BaseColor", new Color(0.95f, 0.95f, 0.9f));
            GameObject card = Box(g, "員工證", new Vector3(-0.35f, 0.01f, 1.2f), new Vector3(0.12f, 0.01f, 0.08f), cardMaterial, collider: true);
            card.AddComponent<PickupItem>().SetDisplayName("員工證");
        }

        // ---- 小工具 ----

        static readonly int[] Sides = { -1, 1 };

        static Transform Group(Transform parent, string name)
        {
            Transform group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Material material, bool collider = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = CarMeshes.Cube;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            if (collider) go.AddComponent<BoxCollider>();
            return go;
        }

        /// <summary>從 a 到 b 的圓柱（扶桿、橫桿、圓弧邊）。</summary>
        static GameObject Rod(Transform parent, string name, Vector3 a, Vector3 b, float radius, Material material, bool collider = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Vector3 along = b - a;
            float length = along.magnitude;
            go.transform.localPosition = (a + b) / 2f;
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, along / length);
            go.transform.localScale = new Vector3(radius * 2f, length / 2f, radius * 2f);
            go.AddComponent<MeshFilter>().sharedMesh = CarMeshes.Cylinder;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            if (collider) go.AddComponent<CapsuleCollider>();
            return go;
        }
    }
}
