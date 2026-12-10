using UnityEngine;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime.Interactables;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 搭出一個咖啡吧台（DESIGN.md §5 M5 第五批）：照 <see cref="BaristaLayout"/> 的安裝點建好所有功能零件
    /// （放置點、撥桿、拉霸、刻度盤、顯示器、碰撞體、工具），外觀交給 <see cref="IBarVisuals"/> 畫（沒給就用方塊版）。
    /// 回傳的 <see cref="BarStation"/> 掛在根物件上；根物件的原點、方向就是「吧台座標」（見 BaristaLayout）。
    /// <para>
    /// 每台器材、每個零件、每個工具底下都有一個叫「外觀」的空物件，外觀只畫在那裡面；
    /// 碰撞體都在功能這一邊，所以換外觀不會改變準心對得到什麼、手抓得到什麼。
    /// </para>
    /// </summary>
    public static partial class BarBench
    {
        public const string VisualName = "外觀";

        public static BarStation Build(Transform parent, Vector3 localPosition, Quaternion localRotation,
            InteractionRouter router, CoffeeSettings coffee, BaristaFeel feel, IBarVisuals visuals = null)
        {
            visuals ??= new BoxBarVisuals();
            var root = new GameObject("咖啡吧台");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPosition;
            root.transform.localRotation = localRotation;
            var station = root.AddComponent<BarStation>();
            station.Init(router, coffee, feel);
            Material display = visuals.DisplayMaterial(station);

            BuildStrada(station, visuals, display, root.transform);
            BuildLeva(station, visuals, display, root.transform);
            BuildTampAndKnock(station, visuals, root.transform);
            BuildEspressoGrinder(station, visuals, display, root.transform);
            BuildEk43(station, visuals, display, root.transform);
            BuildPourOver(station, visuals, display, root.transform);
            BuildServing(station, visuals, root.transform);
            BuildTools(station, visuals, root.transform);
            BuildRound2(station, visuals, root.transform);
            BuildMilk(station, visuals, root.transform);
            station.Guide = BarGuide.Create(station, root.transform);
            return station;
        }

        // ---- Strada ----

        static void BuildStrada(BarStation station, IBarVisuals visuals, Material display, Transform root)
        {
            const float cx = BaristaLayout.StradaCenterX, frame = BaristaLayout.StradaFrameWidth;
            const float front = BaristaLayout.StradaBodyFrontZ, back = BaristaLayout.StradaBackZ - 0.008f, trayFront = BaristaLayout.StradaTrayFrontZ;
            const float bottom = BaristaLayout.StradaBodyBottomY, top = BaristaLayout.StradaCupWarmerY;
            Transform machine = Child(root, "Strada");
            visuals.Strada(Visual(machine), station);
            // 實心的部分照真實的輪廓：被側框架高的機身（頂面是溫杯區）、懸空的滴水盤、側框的四隻腳；
            // 機身底下（腳和腳之間）、滴水盤底下、沖煮頭底下放杯子的地方都是空的
            Solid(machine, "機身", new Vector3(cx, (bottom + top) / 2f, (front + back) / 2f), new Vector3(frame, top - bottom, back - front));
            Solid(machine, "滴水盤", new Vector3(cx, (0.12f + BaristaLayout.TrayY) / 2f, (trayFront + front) / 2f), new Vector3(0.752f, BaristaLayout.TrayY - 0.12f, front - trayFront));
            foreach (float side in new[] { -1f, 1f })
            {
                float x = cx + side * (frame / 2f - 0.015f);
                Solid(machine, "前腳", new Vector3(x, bottom / 2f, trayFront + 0.235f), new Vector3(0.03f, bottom, 0.11f));
                Solid(machine, "後腳", new Vector3(x, bottom / 2f, trayFront + 0.640f), new Vector3(0.03f, bottom, 0.08f));
            }
            BaristaFeel feel = station.Feel;
            for (int i = 0; i < BaristaLayout.StradaGroupX.Length; i++)
            {
                float gx = BaristaLayout.StradaGroupX[i];
                string name = $"Strada 沖煮頭 {i + 1}";
                Transform pivot = Child(machine, name + " 的撥桿", new Vector3(gx, BaristaLayout.PaddlePivotY, BaristaLayout.StradaGroupZ));
                visuals.StradaPaddle(Visual(pivot), station);
                Grip(pivot, BaristaLayout.PaddleHandleAtZero, 0.042f);
                var hinge = pivot.gameObject.AddComponent<HingeControl>();
                hinge.Configure("撥桿", Vector3.up, BaristaLayout.PaddleHandleAtZero, 0f, feel.paddleMaxDegrees, HingeDrive.Swing,
                    new Vector2(-feel.paddlePointerGain, 0f), feel.mechanismReleaseDistance, "按住左鍵往左拖：加壓；往右拖：收");
                var paddle = pivot.gameObject.AddComponent<StradaPaddle>();
                paddle.Setup(station, hinge);
                // 秒數、克數：沖煮頭左邊的小螢幕上
                BuildGroup(station, visuals, display, machine, name, gx, BaristaLayout.StradaGroupZ, paddle, 1f,
                    new Vector3(gx - BaristaLayout.GroupDisplayOffsetX, BaristaLayout.GroupDisplayY, BaristaLayout.StradaBodyFrontZ - 0.003f));
            }
        }

        // ---- Leva ----

        static void BuildLeva(BarStation station, IBarVisuals visuals, Material display, Transform root)
        {
            const float cx = BaristaLayout.LevaCenterX, w = BaristaLayout.LevaWidth;
            const float front = BaristaLayout.LevaBodyFrontZ, back = BaristaLayout.LevaBackZ - 0.05f, trayFront = BaristaLayout.LevaTrayFrontZ;
            const float bottom = 0.085f, top = BaristaLayout.LevaBodyTopY;
            Transform machine = Child(root, "Leva");
            visuals.Leva(Visual(machine), station);
            // 實心的部分照真實的輪廓：被兩側的黑框架高的機身（頂面是溫杯區）、懸空的滴水盤、兩側的框（圓環、腳）；
            // 機身底下、沖煮頭底下放杯子的地方是空的
            Solid(machine, "機身", new Vector3(cx, (bottom + top) / 2f, (front + back) / 2f), new Vector3(w - 0.072f, top - bottom, back - front));
            Solid(machine, "滴水盤", new Vector3(cx, (0.125f + BaristaLayout.TrayY) / 2f, (trayFront + front) / 2f), new Vector3(0.784f, BaristaLayout.TrayY - 0.125f, front - trayFront));
            foreach (float side in new[] { -1f, 1f })
                Solid(machine, "側框", new Vector3(cx + side * (w / 2f - 0.018f), 0.215f, trayFront + 0.3725f), new Vector3(0.036f, 0.43f, 0.545f));
            BaristaFeel feel = station.Feel;
            for (int i = 0; i < BaristaLayout.LevaGroupX.Length; i++)
            {
                float gx = BaristaLayout.LevaGroupX[i];
                string name = $"Leva 沖煮頭 {i + 1}";
                Transform pivot = Child(machine, name + " 的拉霸", new Vector3(gx, BaristaLayout.LeverPivotY, BaristaLayout.LeverPivotZ));
                visuals.LevaLever(Visual(pivot), station);
                Grip(pivot, BaristaLayout.LeverHandleAtZero, 0.06f);
                var hinge = pivot.gameObject.AddComponent<HingeControl>();
                hinge.Configure("拉霸", Vector3.left, BaristaLayout.LeverHandleAtZero, 0f, feel.leverDownDegrees, HingeDrive.Swing,
                    new Vector2(0f, -feel.leverPointerGain), feel.mechanismReleaseDistance * 1.3f, "按住左鍵往下拖到底、停一下，放開左鍵就是放手");
                var lever = pivot.gameObject.AddComponent<LevaLever>();
                lever.Setup(station, hinge);
                // 秒數、克數：沖煮頭左邊那塊方形的小螢幕上（實機的螢幕就在那裡）
                BuildGroup(station, visuals, display, machine, name, gx, BaristaLayout.LevaGroupZ, lever, station.Coffee.leverFlowScale,
                    new Vector3(gx - BaristaLayout.LevaDisplayOffsetX, BaristaLayout.LevaDisplayY, BaristaLayout.LevaBodyFrontZ - 0.003f));
            }
        }

        /// <summary>
        /// 一個沖煮頭：把手的插槽、滴水盤上放杯子的位置、水柱、兩個顯示器（上下兩行：克數那一行的底在 displayAt，秒數在它上面一行）。
        /// 沖煮頭的中心在 (gx, ·, groupZ)。
        /// </summary>
        static void BuildGroup(BarStation station, IBarVisuals visuals, Material display, Transform machine, string name, float gx, float groupZ,
            IPressureSource source, float flowScale, Vector3 displayAt)
        {
            ItemSocket seat = Socket(station, machine, name + "（裝把手）", new Vector3(gx, BaristaLayout.GroupSeatY, groupZ),
                new Vector3(0.09f, 0.05f, 0.09f), new Vector3(0f, -0.02f, 0f), station.Feel.groupSeatRadius, ItemKind.Portafilter);
            seat.Surface = BarSurface.GroupHead;
            ItemSocket tray = Socket(station, machine, name + " 的杯位", new Vector3(gx, BaristaLayout.TrayY, groupZ),
                new Vector3(0.10f, 0.02f, 0.10f), new Vector3(0f, 0.01f, 0f), station.Feel.socketCaptureRadius, ItemKind.Cup);
            tray.Surface = BarSurface.DripTray;
            tray.Gate = item => item is Cup cup && cup.Height > BaristaLayout.GroupCupClearance ? "這個杯子太高，放不進沖煮頭下面" : null;

            Transform stream = Child(machine, name + " 的水柱", new Vector3(gx, BaristaLayout.SpoutY, groupZ));
            visuals.GroupStream(Visual(stream), station);

            const float digit = 0.018f;
            SegmentDisplay seconds = Display(display, machine, name + " 的秒數", displayAt + new Vector3(0f, digit + BaristaLayout.GroupDisplayLineGap, 0f), digit, Quaternion.identity);
            SegmentDisplay grams = Display(display, machine, name + " 的克數", displayAt, digit, Quaternion.identity);

            var group = seat.gameObject.AddComponent<EspressoGroup>();
            group.Setup(station, name, seat, tray, source, flowScale, stream, seconds, grams);
            station.Groups.Add(group);
        }

        // ---- 填壓墊、敲渣桶 ----

        static void BuildTampAndKnock(BarStation station, IBarVisuals visuals, Transform root)
        {
            Transform tamp = Child(root, "填壓區");
            visuals.TampStation(Visual(tamp), station);
            Vector3 mat = BaristaLayout.TampMat;
            station.TampMat = Socket(station, tamp, "填壓墊", new Vector3(mat.x, mat.y + BaristaLayout.PortafilterRestHeight, mat.z),
                new Vector3(0.12f, 0.03f, 0.12f), new Vector3(0f, -BaristaLayout.PortafilterRestHeight + 0.015f, 0f), station.Feel.socketCaptureRadius, ItemKind.Portafilter);
            station.TampMat.Surface = BarSurface.TampMat;

            Transform box = Child(root, "敲渣桶");
            visuals.KnockBox(Visual(box), station);
            Vector3 k = BaristaLayout.KnockBox;
            Vector3 size = BaristaLayout.KnockBoxSize;
            var collider = box.gameObject.AddComponent<BoxCollider>();
            collider.center = new Vector3(k.x, size.y / 2f + 0.012f, k.z);
            collider.size = new Vector3(size.x, size.y + 0.024f, size.z);
            Transform bar = Child(box, "橫桿", BaristaLayout.KnockBar);
            var knock = box.gameObject.AddComponent<KnockBox>();
            knock.Setup(bar, station);
            station.KnockBox = knock;
        }

        // ---- 定量磨豆機（E80S GbW） ----

        static void BuildEspressoGrinder(BarStation station, IBarVisuals visuals, Material display, Transform root)
        {
            float cx = BaristaLayout.GrinderCenterX;
            Transform machine = Child(root, "E80S GbW");
            visuals.EspressoGrinder(Visual(machine), station);
            // 實心的部分：機身（正面切平的圓筒）連同上面的豆倉；前面的把手架、托盤是空的（把手要放得進去）
            float bodyDepth = BaristaLayout.GrinderBackZ - BaristaLayout.GrinderFrontZ;
            Solid(machine, "機身", new Vector3(cx, BaristaLayout.GrinderHeight / 2f, BaristaLayout.GrinderFrontZ + bodyDepth / 2f),
                new Vector3(BaristaLayout.GrinderWidth - 0.01f, BaristaLayout.GrinderHeight, bodyDepth));
            ItemSocket fork = Socket(station, machine, "磨豆機的把手架", BaristaLayout.GrinderFork, new Vector3(0.10f, 0.05f, 0.10f), new Vector3(0f, -0.02f, 0f),
                station.Feel.socketCaptureRadius, ItemKind.Portafilter);
            fork.Surface = BarSurface.GrinderFork;
            SegmentDisplay grams = Display(display, machine, "磨豆機的克數", BaristaLayout.GrinderDisplay, 0.026f, Quaternion.identity);
            var grinder = machine.gameObject.AddComponent<GrinderByWeight>();
            grinder.Setup(station, fork, grams);
            station.Grinder = grinder;
        }

        // ---- EK43 ----

        static void BuildEk43(BarStation station, IBarVisuals visuals, Material display, Transform root)
        {
            float cx = BaristaLayout.Ek43CenterX;
            Transform machine = Child(root, "EK43");
            visuals.Ek43(Visual(machine), station);
            // 實心的部分照真實的輪廓分成幾塊：立柱＋上面的馬達、磨豆室（刻度盤的盤面以後）、底座的兩支臂；
            // 底座前方的圓形凹槽（放接粉杯）和出粉口下面是空的
            float back = BaristaLayout.Ek43FrontZ + BaristaLayout.Ek43Depth;
            float columnFront = BaristaLayout.Ek43ColumnFrontZ;
            float motorTop = BaristaLayout.Ek43Dial.y + BaristaLayout.Ek43MotorRadius;
            float chamberBottom = BaristaLayout.Ek43Dial.y - BaristaLayout.Ek43MotorRadius;
            Solid(machine, "機身", new Vector3(cx, motorTop / 2f, (columnFront + back) / 2f), new Vector3(0.12f, motorTop, back - columnFront));
            Solid(machine, "磨豆室", new Vector3(cx, (chamberBottom + motorTop) / 2f, (BaristaLayout.Ek43Dial.z + columnFront) / 2f),
                new Vector3(0.16f, motorTop - chamberBottom, columnFront - BaristaLayout.Ek43Dial.z));
            float armFront = BaristaLayout.Ek43FrontZ + 0.06f;
            foreach (float side in new[] { -1f, 1f })
                Solid(machine, "底座", new Vector3(cx + side * 0.0845f, 0.017f, (armFront + columnFront) / 2f), new Vector3(0.061f, 0.034f, columnFront - armFront));

            // 豆倉：拿著豆杯對它按 E
            Vector3 mouth = BaristaLayout.Ek43HopperMouth;
            float hopperBottom = BaristaLayout.Ek43HopperBottomY;
            Transform hopperObject = Child(machine, "豆倉", new Vector3(mouth.x, (hopperBottom + mouth.y) / 2f, mouth.z));
            var hopperCollider = hopperObject.gameObject.AddComponent<BoxCollider>();
            hopperCollider.size = new Vector3(BaristaLayout.Ek43HopperRadius * 2f, mouth.y - hopperBottom, BaristaLayout.Ek43HopperRadius * 2f);
            var hopper = hopperObject.gameObject.AddComponent<Ek43Hopper>();
            Transform hopperMouth = Child(machine, "豆倉的開口", mouth);

            // 刻度盤：盤面朝操作的人；順時鐘（從操作的人看）是變粗
            Transform dialPivot = Child(machine, "刻度盤", BaristaLayout.Ek43Dial);
            visuals.Ek43Dial(Visual(dialPivot), station);
            var dialCollider = dialPivot.gameObject.AddComponent<BoxCollider>();
            dialCollider.size = new Vector3(BaristaLayout.Ek43DialRadius * 2f, BaristaLayout.Ek43DialRadius * 2f, 0.03f);
            var dial = dialPivot.gameObject.AddComponent<HingeControl>();
            BaristaFeel feel = station.Feel;
            dial.Configure("刻度盤", Vector3.back, new Vector3(0f, BaristaLayout.Ek43DialRadius, 0f), 0f, BaristaLayout.Ek43DialDegrees, HingeDrive.Twist,
                new Vector2(feel.dialPointerGain, 0f), feel.mechanismReleaseDistance, "按住左鍵往右拖：變粗；往左拖：變細");

            // 開關：一個按鈕（VR 可以用手指戳）
            Transform switchObject = Child(machine, "EK43 的開關", BaristaLayout.Ek43Switch);
            visuals.Ek43Switch(Visual(switchObject), station);
            switchObject.gameObject.AddComponent<BoxCollider>().size = new Vector3(0.03f, 0.045f, 0.045f);
            var button = switchObject.gameObject.AddComponent<PressButton>();
            button.SetDisplayName("EK43 的開關");

            // 接粉杯夾在出粉口（第八批 bar1）：空著的時候，準心對著出粉口下面那一段（杯子會掛的地方）就是這個放置點
            ItemSocket catchSpot = Socket(station, machine, "出粉口（夾上接粉杯）", BaristaLayout.CatchCupSpot,
                new Vector3(0.09f, BaristaLayout.CatchCupHeight, 0.09f), new Vector3(0f, BaristaLayout.CatchCupHeight / 2f, 0f),
                station.Feel.socketCaptureRadius, ItemKind.CatchCup);
            catchSpot.Surface = BarSurface.Ek43Clamp;
            // 夾片：會動的零件（夾上、拿下時動一下）
            Transform clamp = Child(machine, "夾片", BaristaLayout.Ek43ClampPivot);
            visuals.Ek43Clamp(Visual(clamp), station);
            // 刻度的數字（實機沒有這個顯示）：在立柱正面的中段，字高 2.2 公分（立柱正面約 6 公分寬，「16.0」放得下）
            SegmentDisplay grindDisplay = Display(display, machine, "刻度", BaristaLayout.Ek43Display, 0.022f, Quaternion.identity);

            var grinder = machine.gameObject.AddComponent<Ek43Grinder>();
            grinder.Setup(station, dial, button, catchSpot, hopper, hopperMouth, grindDisplay, clamp);
            // 一開始的刻度偏細：要自己轉到想要的粗細
            grinder.SetGrind(station.Feel.ek43StartGrind);
            station.Ek43 = grinder;
        }

        // ---- 手沖區 ----

        static void BuildPourOver(BarStation station, IBarVisuals visuals, Material display, Transform root)
        {
            Transform area = Child(root, "手沖區");
            visuals.PourOverStand(Visual(area), station);
            Vector3 scale = BaristaLayout.ScaleTop;
            Vector3 size = BaristaLayout.ScaleSize;
            Solid(area, "電子秤", new Vector3(scale.x, scale.y - size.y / 2f, scale.z), size);
            ItemSocket scaleSpot = Socket(station, area, "電子秤", scale, new Vector3(0.11f, 0.02f, 0.11f), new Vector3(0f, 0.01f, 0f),
                station.Feel.socketCaptureRadius, ItemKind.Server);
            scaleSpot.Surface = BarSurface.Scale;

            // 濾杯：拿著接粉杯對它按 E（倒粉）、空手按 E（換濾紙）；桌面注水時準心對到的就是它的頂面
            Vector3 centre = BaristaLayout.DripperCentre;
            float rim = BaristaLayout.DripperRimY - BaristaLayout.DripperBedY;
            Transform dripperObject = Child(area, "濾杯", centre);
            var dripperCollider = dripperObject.gameObject.AddComponent<BoxCollider>();
            dripperCollider.center = new Vector3(0f, rim / 2f - 0.01f, 0f);
            dripperCollider.size = new Vector3(BaristaLayout.DripperRimRadius * 2f, rim + 0.02f, BaristaLayout.DripperRimRadius * 2f);
            var dripper = dripperObject.gameObject.AddComponent<Dripper>();
            Transform bedHolder = Child(dripperObject, "粉床");
            Transform bed = visuals.DripperBed(Visual(bedHolder), station);

            // 秤的顯示：在秤靠操作者那一側，往上、往操作者斜
            Quaternion tilted = Quaternion.Euler(60f, 0f, 0f);
            SegmentDisplay grams = Display(display, area, "秤的克數", BaristaLayout.ScaleGramsDisplay, 0.016f, tilted);
            SegmentDisplay time = Display(display, area, "秤的碼表", BaristaLayout.ScaleTimeDisplay, 0.016f, tilted);

            // 濾杯上收濾紙的放置點（第八批 bar1）：沒放濾紙時準心對著濾杯的上面就是它；拿著接粉杯對它時說「還沒有濾紙」
            ItemSocket filterSpot = Socket(station, area, "濾杯（放濾紙）", BaristaLayout.DripperFilterSpot,
                new Vector3(2f * BaristaLayout.DripperRimRadius, 0.02f, 2f * BaristaLayout.DripperRimRadius), new Vector3(0f, 0f, 0f),
                station.Feel.socketCaptureRadius, ItemKind.Filter);
            filterSpot.Surface = BarSurface.Dripper;

            var pourOver = area.gameObject.AddComponent<PourOverStation>();
            pourOver.Setup(station, scaleSpot, dripper, dripperObject, bed, grams, time, filterSpot);
            station.PourOver = pourOver;
            filterSpot.OtherItemReason = item =>
            {
                if (item is CatchCup && !pourOver.CanTakeGrounds(out string why)) return why;
                return item is CatchCup ? null : "濾杯上只放得下濾紙";
            };
        }

        // ---- 出杯 ----

        static void BuildServing(BarStation station, IBarVisuals visuals, Transform root)
        {
            Transform area = Child(root, "出杯區");
            visuals.ServingMat(Visual(area), station);
            ItemSocket socket = Socket(station, area, "出杯的位置", BaristaLayout.ServingSpot + Vector3.up * 0.004f, new Vector3(0.12f, 0.02f, 0.12f),
                new Vector3(0f, 0.01f, 0f), station.Feel.socketCaptureRadius, ItemKind.Cup);
            socket.Surface = BarSurface.Serving;
            // 吧台第二輪：卡布杯放到出杯的位置時墊一個杯碟（杯碟不放在咖啡機上；使用者 2026-12-10 18:55）
            socket.Lift = item => item is Cup c && c.CupType == CupKind.CappuccinoCup ? BaristaLayout.CappuccinoSaucerHeight : 0f;
            visuals.SaucerStack(Visual(area), station);
            var spot = socket.gameObject.AddComponent<ServingSpot>();
            spot.Setup(station);
            station.ServingSpots.Add(spot);
        }

        // ---- 工具 ----

        static void BuildTools(BarStation station, IBarVisuals visuals, Transform root)
        {
            float back = station.Feel.itemReturnSeconds;
            float capture = station.Feel.socketCaptureRadius;
            Transform tools = Child(root, "工具");

            // 沖煮把手：平常插在沖煮頭上（每台咖啡機的第一個沖煮頭各一支）
            int[] homes = { 0, BaristaLayout.StradaGroupX.Length };
            for (int i = 0; i < homes.Length && homes[i] < station.Groups.Count; i++)
            {
                string name = $"沖煮把手 {i + 1}";
                Transform item = Child(tools, name);
                float r = BaristaLayout.BasketRadius, depth = BaristaLayout.BasketDepth;
                Transform grounds = visuals.Portafilter(Visual(item), station, out Renderer groundsRenderer);
                ItemCollider(item, new Vector3(0f, -depth / 2f, -BaristaLayout.HandleLength / 2f),
                    new Vector3(2f * r + 0.02f, depth + 0.03f, 2f * r + BaristaLayout.HandleLength + 0.02f));
                var portafilter = item.gameObject.AddComponent<Portafilter>();
                portafilter.Setup(name, ItemKind.Portafilter, back);
                // 拿在手上：手握在握柄中段，濾杯在手的前面
                portafilter.SetGrip(new Vector3(0f, 0.01f, r + BaristaLayout.HandleLength * 0.55f), Quaternion.identity);
                portafilter.SetupPortafilter(station, grounds, groundsRenderer, depth);
                Place(station.Groups[homes[i]].Seat, portafilter);
                station.Portafilters.Add(portafilter);
            }

            // 填壓器
            {
                ItemSocket rest = Socket(station, tools, "填壓器的位置", BaristaLayout.TamperHome, new Vector3(0.08f, 0.02f, 0.08f), new Vector3(0f, 0.01f, 0f), capture, ItemKind.Tamper);
                Transform item = Child(tools, "填壓器");
                visuals.Tamper(Visual(item), station);
                float r = BaristaLayout.TamperRadius;
                ItemCollider(item, new Vector3(0f, 0.05f, 0f), new Vector3(2f * r + 0.01f, 0.10f, 2f * r + 0.01f));
                var tamper = item.gameObject.AddComponent<Tamper>();
                tamper.Setup("填壓器", ItemKind.Tamper, back);
                // 拿在手上：手握住握柄，壓粉的那一面在手的下方
                tamper.SetGrip(new Vector3(0f, -0.075f, 0.04f), Quaternion.identity);
                tamper.SetupTamper(station);
                Place(rest, tamper);
                station.Tamper = tamper;
            }

            // 濃縮杯：咖啡機頂上的溫杯區
            for (int i = 0; i < BaristaLayout.CupCount; i++)
            {
                ItemSocket rest = Socket(station, tools, "溫杯區", BaristaLayout.CupHome(i), new Vector3(0.09f, 0.02f, 0.09f), new Vector3(0f, 0.01f, 0f), capture, ItemKind.Cup);
                rest.Surface = BarSurface.CupWarmer;
                rest.InvertsEmpty = true;
                Cup cup = BuildCup(station, tools, $"濃縮杯 {i + 1}", visuals.EspressoCup, BaristaLayout.CupRadius, BaristaLayout.CupHeight, BaristaLayout.CupCapacityG,
                    new Vector3(0f, -0.03f, 0.07f), CupKind.EspressoCup);
                Place(rest, cup);
                station.Cups.Add(cup);
            }

            // 馬克杯：手沖區旁邊
            for (int i = 0; i < BaristaLayout.MugCount; i++)
            {
                ItemSocket rest = Socket(station, tools, "馬克杯的位置", BaristaLayout.MugHome(i), new Vector3(0.10f, 0.02f, 0.10f), new Vector3(0f, 0.01f, 0f), capture, ItemKind.Cup);
                Cup mug = BuildCup(station, tools, $"馬克杯 {i + 1}", visuals.Mug, BaristaLayout.MugRadius, BaristaLayout.MugHeight, BaristaLayout.MugCapacityG,
                    new Vector3(0f, -0.04f, 0.075f), CupKind.Mug);
                Place(rest, mug);
                station.Cups.Add(mug);
            }

            // 下壺：在電子秤上
            {
                Transform item = Child(tools, "下壺");
                Transform liquid = visuals.Server(Visual(item), station);
                float r = BaristaLayout.ServerRadius, h = BaristaLayout.ServerHeight;
                ItemCollider(item, new Vector3(0f, h / 2f, 0f), new Vector3(2f * r + 0.01f, h, 2f * r + 0.01f));
                var server = item.gameObject.AddComponent<Server>();
                server.Setup("下壺", ItemKind.Server, back);
                server.SetGrip(new Vector3(0f, -0.05f, 0.08f), Quaternion.identity);
                server.SetupServer(station, liquid, BaristaLayout.ServerCapacityG, h * 0.85f);
                Place(station.PourOver.ScaleSpot, server);
                station.Server = server;
            }

            // 接粉杯：在 EK43 的出粉口下面
            {
                Transform item = Child(tools, "接粉杯");
                Transform grounds = visuals.CatchCup(Visual(item), station);
                float r = BaristaLayout.CatchCupRadius, h = BaristaLayout.CatchCupHeight;
                ItemCollider(item, new Vector3(0f, h / 2f, 0f), new Vector3(2f * r + 0.01f, h, 2f * r + 0.01f));
                var cup = item.gameObject.AddComponent<CatchCup>();
                cup.Setup("接粉杯", ItemKind.CatchCup, back);
                cup.SetGrip(new Vector3(0f, -0.03f, 0.07f), Quaternion.identity);
                cup.SetupCatchCup(station, grounds, 25f, h * 0.8f);
                Place(station.Ek43.CatchSpot, cup);
                station.CatchCup = cup;
            }

            // 豆杯
            {
                ItemSocket rest = Socket(station, tools, "豆杯的位置", BaristaLayout.BeanCupHome, new Vector3(0.09f, 0.02f, 0.09f), new Vector3(0f, 0.01f, 0f), capture, ItemKind.BeanCup);
                Transform item = Child(tools, "豆杯");
                Transform beans = visuals.BeanCup(Visual(item), station);
                float r = BaristaLayout.BeanCupRadius, h = BaristaLayout.BeanCupHeight;
                ItemCollider(item, new Vector3(0f, h / 2f, 0f), new Vector3(2f * r + 0.01f, h, 2f * r + 0.01f));
                var cup = item.gameObject.AddComponent<BeanCup>();
                cup.Setup("豆杯", ItemKind.BeanCup, back);
                cup.SetGrip(new Vector3(0f, -0.03f, 0.07f), Quaternion.identity);
                cup.SetupBeanCup(station, beans, station.Coffee.pourDoseG, h * 0.7f);
                Place(rest, cup);
                station.BeanCup = cup;
            }

            // 細口壺
            {
                Vector3 home = BaristaLayout.KettleHome;
                ItemSocket rest = Socket(station, tools, "壺座", new Vector3(home.x, 0.012f, home.z), new Vector3(0.12f, 0.02f, 0.12f), new Vector3(0f, 0.01f, 0f), capture, ItemKind.Kettle);
                Transform item = Child(tools, "細口壺");
                Transform stream = visuals.Kettle(Visual(item), station);
                ItemCollider(item, new Vector3(0f, 0.07f, -0.02f), new Vector3(0.13f, 0.14f, 0.20f));
                Transform spout = Child(item, "出水口", BaristaLayout.KettleSpoutTip);
                var kettle = item.gameObject.AddComponent<Kettle>();
                kettle.Setup("細口壺", ItemKind.Kettle, back);
                // 拿在手上：手握住後面的握把，壺嘴朝前
                kettle.SetGrip(new Vector3(0f, -0.075f, 0.085f), Quaternion.identity);
                kettle.SetupKettle(station, spout, stream);
                Place(rest, kettle);
                station.Kettle = kettle;
            }
        }

        // ---- 第八批 bar1：Leva 溫杯格柵上的杯子、濾紙、濾紙桶、毛巾、擺設 ----

        static void BuildRound2(BarStation station, IBarVisuals visuals, Transform root)
        {
            float back = station.Feel.itemReturnSeconds;
            float capture = station.Feel.socketCaptureRadius;
            Transform tools = root.Find("工具");

            // Leva 頂上的溫杯格柵：Leva 用的濃縮杯、卡布奇諾杯（連杯碟）、拿鐵杯——都是真的拿得起來、放得進沖煮頭下面的杯子。
            // 加在 station.Cups 的最後面（前面的索引照舊：濃縮杯 0–3、馬克杯 4–5）。
            for (int i = 0; i < BaristaLayout.LevaCupCount; i++)
            {
                ItemSocket rest = Socket(station, tools, "Leva 的溫杯格柵", BaristaLayout.LevaCupHome(i), new Vector3(0.09f, 0.02f, 0.09f), new Vector3(0f, 0.01f, 0f), capture, ItemKind.Cup);
                rest.Surface = BarSurface.CupWarmer;
                rest.InvertsEmpty = true;
                Cup cup = BuildCup(station, tools, $"濃縮杯 {BaristaLayout.CupCount + i + 1}", visuals.EspressoCup, BaristaLayout.CupRadius, BaristaLayout.CupHeight,
                    BaristaLayout.CupCapacityG, new Vector3(0f, -0.03f, 0.07f), CupKind.EspressoCup);
                Place(rest, cup);
                station.Cups.Add(cup);
            }
            for (int i = 0; i < BaristaLayout.CappuccinoCupCount; i++)
            {
                ItemSocket rest = Socket(station, tools, "Leva 的溫杯格柵", BaristaLayout.CappuccinoCupHome(i), new Vector3(0.10f, 0.02f, 0.10f), new Vector3(0f, 0.01f, 0f), capture, ItemKind.Cup);
                rest.Surface = BarSurface.CupWarmer;
                rest.InvertsEmpty = true;
                // 吧台第二輪：卡布杯不連杯碟（杯碟不放在咖啡機上，放到出杯的位置時才墊）
                Cup cup = BuildCup(station, tools, $"卡布奇諾杯 {i + 1}", visuals.CappuccinoCup, BaristaLayout.CappuccinoCupRadius, BaristaLayout.CappuccinoCupOnlyHeight,
                    BaristaLayout.CappuccinoCupCapacityG, new Vector3(0f, -0.035f, 0.085f), CupKind.CappuccinoCup, visuals);
                Place(rest, cup);
                station.Cups.Add(cup);
            }
            for (int i = 0; i < BaristaLayout.LatteCupCount; i++)
            {
                ItemSocket rest = Socket(station, tools, "Leva 的溫杯格柵", BaristaLayout.LatteCupHome(i), new Vector3(0.11f, 0.02f, 0.11f), new Vector3(0f, 0.01f, 0f), capture, ItemKind.Cup);
                rest.Surface = BarSurface.CupWarmer;
                rest.InvertsEmpty = true;
                Cup cup = BuildCup(station, tools, $"拿鐵杯 {i + 1}", visuals.LatteCup, BaristaLayout.LatteCupRadius, BaristaLayout.LatteCupHeight,
                    BaristaLayout.LatteCupCapacityG, new Vector3(0f, -0.035f, 0.08f), CupKind.LatteCup);
                Place(rest, cup);
                station.Cups.Add(cup);
            }

            // 一疊濾紙、濾紙桶（外觀）
            Transform stand = Child(root, "濾紙架");
            visuals.FilterStand(Visual(stand), station);
            Vector3 b = BaristaLayout.FilterBin;
            Solid(stand, "濾紙桶", new Vector3(b.x, (BaristaLayout.FilterBinHeight - 0.02f) / 2f, b.z),
                new Vector3(2f * BaristaLayout.FilterBinRadius, BaristaLayout.FilterBinHeight - 0.02f, 2f * BaristaLayout.FilterBinRadius));
            ItemSocket binMouth = Socket(station, stand, "濾紙桶", new Vector3(b.x, BaristaLayout.FilterBinHeight, b.z),
                new Vector3(2f * BaristaLayout.FilterBinRadius, 0.02f, 2f * BaristaLayout.FilterBinRadius), new Vector3(0f, -0.01f, 0f), capture, ItemKind.Filter);
            binMouth.Surface = BarSurface.Bin;
            var bin = binMouth.gameObject.AddComponent<FilterBin>();
            bin.Setup(station);
            station.FilterBin = bin;

            // 濾紙：平常在那一疊的最上面
            {
                ItemSocket stack = Socket(station, stand, "一疊濾紙", BaristaLayout.FilterStackTop,
                    new Vector3(BaristaLayout.FilterFlatWidth, 0.012f, BaristaLayout.FilterFlatDepth), new Vector3(0f, 0.002f, 0f), capture, ItemKind.Filter);
                Transform item = Child(tools, "濾紙");
                visuals.FilterPaper(Visual(item), station, out Transform flat, out Transform folded, out Transform cone, out Transform used);
                ItemCollider(item, new Vector3(0f, 0.004f, 0f), new Vector3(BaristaLayout.FilterFlatWidth, 0.012f, BaristaLayout.FilterFlatDepth));
                var paper = item.gameObject.AddComponent<FilterPaper>();
                paper.Setup("濾紙", ItemKind.Filter, back);
                paper.SetGrip(new Vector3(0f, -0.02f, 0.07f), Quaternion.identity);
                stack.Placed += placed => (placed as FilterPaper)?.OnBackOnStack();
                Place(stack, paper);
                // VR：另一隻手捏的接縫（扇形左邊的直邊中間）。放在 Place 之後：不算在濾紙自己的碰撞體裡，只有拿在 VR 的手上時才打開
                Transform seamObject = Child(item, "接縫", new Vector3(-0.029f, 0.004f, -0.0105f));
                seamObject.gameObject.AddComponent<SphereCollider>().radius = 0.03f;
                var seam = seamObject.gameObject.AddComponent<FilterSeam>();
                paper.SetupFilter(station, stack, flat, folded, cone, used, seam);
                station.Filter = paper;
            }

            // 擦粉碗的乾毛巾：填壓墊和敲渣桶之間（固定在檯面上；拿著把手對它按 E，VR 把濾杯在上面抹一下）
            {
                Vector3 home = BaristaLayout.TowelHome;
                Vector3 size = BaristaLayout.TowelSize;
                Transform item = Child(tools, "吧台毛巾（乾）", home);
                visuals.Towel(Visual(item), station);
                ItemCollider(item, new Vector3(0f, size.y / 2f + 0.002f, 0f), new Vector3(size.x, size.y + 0.004f, size.z));
                var towel = item.gameObject.AddComponent<BarTowel>();
                towel.SetupTowel(station);
                station.Towel = towel;
            }

            // 擺設：溫杯區的擺設杯、奶缸和橡膠墊、擦蒸氣管的濕毛巾（第二段才會用）
            Transform extras = Child(root, "擺設");
            visuals.Extras(Visual(extras), station);
        }

        delegate Transform CupVisual(Transform visual, BarStation station);

        static Cup BuildCup(BarStation station, Transform parent, string name, CupVisual draw, float radius, float height, float capacityG, Vector3 grip,
            CupKind kind, IBarVisuals saucerVisuals = null)
        {
            Transform item = Child(parent, name);
            Transform visual = Visual(item);
            Transform liquid = draw(visual, station);
            ItemCollider(item, new Vector3(0f, height / 2f, 0f), new Vector3(2f * radius + 0.01f, height, 2f * radius + 0.01f));
            var cup = item.gameObject.AddComponent<Cup>();
            cup.Setup(name, ItemKind.Cup, station.Feel.itemReturnSeconds);
            cup.SetGrip(grip, Quaternion.identity);
            cup.SetupCup(liquid, capacityG, height * 0.85f, height);
            // 吧台第二輪：杯型、杯口；精修版的拿鐵杯、卡布杯液面只畫頂面，越滿越寬（方塊版的液面從杯身的頂端往上長，不放大）
            bool widen = liquid != null && liquid.name == RefinedEspressoVisuals.LiquidPivotName;
            float mouth, baseRadius = 0f, bottom = 0f, top = 0f;
            switch (kind)
            {
                case CupKind.LatteCup:
                    mouth = BaristaLayout.LatteCupRadius - 0.0044f;
                    if (widen) (baseRadius, bottom, top) = (RefinedEspressoCups.LatteLiquidRadius, BaristaLayout.LatteSurfaceBottomRadius, BaristaLayout.LatteSurfaceTopRadius);
                    break;
                case CupKind.CappuccinoCup:
                    mouth = BaristaLayout.CappuccinoCupRadius - 0.0042f;
                    if (widen) (baseRadius, bottom, top) = (RefinedEspressoCups.CappuccinoLiquidRadius, BaristaLayout.CappuccinoSurfaceBottomRadius, BaristaLayout.CappuccinoSurfaceTopRadius);
                    break;
                case CupKind.Mug:
                    mouth = BaristaLayout.MugRadius - 0.004f;
                    break;
                default:
                    mouth = BaristaLayout.CupRadius - 0.0062f;
                    break;
            }
            Transform saucer = null;
            if (saucerVisuals != null)
            {
                // 杯碟掛在杯子底下（放到出杯的位置時才打開，杯子往上墊一個杯碟的高度）
                saucer = Child(visual, "杯碟", new Vector3(0f, -BaristaLayout.CappuccinoSaucerHeight, 0f));
                saucerVisuals.Saucer(saucer, station);
            }
            cup.SetupKind(station, kind, mouth, baseRadius, bottom, top, saucer);
            return cup;
        }

        static void Place(ItemSocket home, CarryItem item)
        {
            item.RefreshColliders();
            home.Place(item);
            item.SetHomeHere();
        }

        // ---- 小零件 ----

        static Transform Child(Transform parent, string name, Vector3 localPosition = default)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            return go.transform;
        }

        /// <summary>給外觀用的空物件（在 parent 底下、位置和方向都和 parent 一樣）。</summary>
        static Transform Visual(Transform parent)
        {
            return Child(parent, VisualName);
        }

        /// <summary>實心的部分（擋住準心、不能互動）。</summary>
        static void Solid(Transform parent, string name, Vector3 center, Vector3 size)
        {
            Transform t = Child(parent, name + "（實心）", center);
            t.gameObject.AddComponent<BoxCollider>().size = size;
        }

        /// <summary>握把的碰撞體（準心對得到、手抓得到；跟著零件轉）。</summary>
        static void Grip(Transform pivot, Vector3 handle, float radius)
        {
            Transform t = Child(pivot, "握點", handle);
            t.gameObject.AddComponent<SphereCollider>().radius = radius;
        }

        static void ItemCollider(Transform item, Vector3 center, Vector3 size)
        {
            var box = item.gameObject.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
        }

        /// <summary>放置點：一個空物件＋小碰撞體（空著時準心對得到）。</summary>
        static ItemSocket Socket(BarStation station, Transform parent, string name, Vector3 position, Vector3 colliderSize, Vector3 colliderCenter,
            float captureRadius, params ItemKind[] accepts)
        {
            Transform t = Child(parent, name, position);
            var box = t.gameObject.AddComponent<BoxCollider>();
            box.size = colliderSize;
            box.center = colliderCenter;
            var socket = t.gameObject.AddComponent<ItemSocket>();
            socket.Setup(name, captureRadius, accepts);
            station.Sockets.Add(socket);
            // 聲音的時刻（第八批 bar1）：東西放到這裡（Key 是東西的種類、Value 是哪一種地方）
            socket.Placed += item => station.Sound.Raise(BarCue.ItemPlaced, socket.transform.position, item.Kind.ToString(), (float)socket.Surface);
            return socket;
        }

        /// <summary>七段顯示器：預設面向操作的人（−Z）。</summary>
        static SegmentDisplay Display(Material material, Transform parent, string name, Vector3 position, float digitHeight, Quaternion rotation)
        {
            Transform t = Child(parent, name, position);
            t.localRotation = rotation;
            var display = t.gameObject.AddComponent<SegmentDisplay>();
            display.Setup(digitHeight, Color.white, material);
            return display;
        }
    }
}
