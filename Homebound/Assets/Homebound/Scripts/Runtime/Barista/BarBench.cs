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
    public static class BarBench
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
            return station;
        }

        // ---- Strada ----

        static void BuildStrada(BarStation station, IBarVisuals visuals, Material display, Transform root)
        {
            const float x0 = BaristaLayout.StradaFromX, w = BaristaLayout.StradaWidth, h = BaristaLayout.StradaHeight;
            float bodyDepth = BaristaLayout.StradaBackZ - BaristaLayout.BodyFrontZ;
            Transform machine = Child(root, "Strada");
            visuals.Strada(Visual(machine), station);
            Solid(machine, "機身", new Vector3(x0 + w / 2f, (h + BaristaLayout.TrayY) / 2f, BaristaLayout.BodyFrontZ + bodyDepth / 2f),
                new Vector3(w, h - BaristaLayout.TrayY, bodyDepth));
            Solid(machine, "滴水盤", new Vector3(x0 + w / 2f, BaristaLayout.TrayY / 2f, BaristaLayout.StradaBackZ / 2f + 0.01f),
                new Vector3(w, BaristaLayout.TrayY, BaristaLayout.StradaBackZ - 0.02f));
            BaristaFeel feel = station.Feel;
            for (int i = 0; i < BaristaLayout.StradaGroupX.Length; i++)
            {
                float gx = BaristaLayout.StradaGroupX[i];
                string name = $"Strada 沖煮頭 {i + 1}";
                Transform pivot = Child(machine, name + " 的撥桿", new Vector3(gx, BaristaLayout.PaddlePivotY, BaristaLayout.GroupZ));
                visuals.StradaPaddle(Visual(pivot), station);
                Grip(pivot, BaristaLayout.PaddleHandleAtZero, 0.042f);
                var hinge = pivot.gameObject.AddComponent<HingeControl>();
                hinge.Configure("撥桿", Vector3.up, BaristaLayout.PaddleHandleAtZero, 0f, feel.paddleMaxDegrees, HingeDrive.Swing,
                    new Vector2(-feel.paddlePointerGain, 0f), feel.mechanismReleaseDistance, "按住左鍵往左拖：加壓；往右拖：收");
                var paddle = pivot.gameObject.AddComponent<StradaPaddle>();
                paddle.Setup(station, hinge);
                BuildGroup(station, visuals, display, machine, name, gx, paddle, 1f, BaristaLayout.GroupDisplayY);
            }
        }

        // ---- Leva ----

        static void BuildLeva(BarStation station, IBarVisuals visuals, Material display, Transform root)
        {
            const float x0 = BaristaLayout.LevaFromX, w = BaristaLayout.LevaWidth;
            float bodyDepth = BaristaLayout.LevaBackZ - BaristaLayout.BodyFrontZ;
            Transform machine = Child(root, "Leva");
            visuals.Leva(Visual(machine), station);
            Solid(machine, "機身", new Vector3(x0 + w / 2f, (BaristaLayout.LevaBodyTopY + BaristaLayout.TrayY) / 2f, BaristaLayout.BodyFrontZ + bodyDepth / 2f),
                new Vector3(w, BaristaLayout.LevaBodyTopY - BaristaLayout.TrayY, bodyDepth));
            Solid(machine, "滴水盤", new Vector3(x0 + w / 2f, BaristaLayout.TrayY / 2f, BaristaLayout.LevaBackZ / 2f + 0.01f),
                new Vector3(w, BaristaLayout.TrayY, BaristaLayout.LevaBackZ - 0.02f));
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
                BuildGroup(station, visuals, display, machine, name, gx, lever, station.Coffee.leverFlowScale, BaristaLayout.LevaDisplayY);
            }
        }

        /// <summary>一個沖煮頭：把手的插槽、滴水盤上放杯子的位置、水柱、兩個顯示器。</summary>
        static void BuildGroup(BarStation station, IBarVisuals visuals, Material display, Transform machine, string name, float gx,
            IPressureSource source, float flowScale, float displayY)
        {
            ItemSocket seat = Socket(station, machine, name + "（裝把手）", new Vector3(gx, BaristaLayout.GroupSeatY, BaristaLayout.GroupZ),
                new Vector3(0.09f, 0.05f, 0.09f), new Vector3(0f, -0.02f, 0f), station.Feel.groupSeatRadius, ItemKind.Portafilter);
            ItemSocket tray = Socket(station, machine, name + " 的杯位", new Vector3(gx, BaristaLayout.TrayY, BaristaLayout.GroupZ),
                new Vector3(0.10f, 0.02f, 0.10f), new Vector3(0f, 0.01f, 0f), station.Feel.socketCaptureRadius, ItemKind.Cup);
            tray.Gate = item => item is Cup cup && cup.Height > BaristaLayout.GroupCupClearance ? "這個杯子太高，放不進沖煮頭下面" : null;

            Transform stream = Child(machine, name + " 的水柱", new Vector3(gx, BaristaLayout.SpoutY, BaristaLayout.GroupZ));
            visuals.GroupStream(Visual(stream), station);

            SegmentDisplay seconds = Display(display, machine, name + " 的秒數", new Vector3(gx - BaristaLayout.GroupDisplayOffsetX, displayY, BaristaLayout.BodyFrontZ - 0.003f), 0.022f, Quaternion.identity);
            SegmentDisplay grams = Display(display, machine, name + " 的克數", new Vector3(gx + BaristaLayout.GroupDisplayOffsetX, displayY, BaristaLayout.BodyFrontZ - 0.003f), 0.022f, Quaternion.identity);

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

            Transform box = Child(root, "敲渣桶");
            visuals.KnockBox(Visual(box), station);
            Vector3 k = BaristaLayout.KnockBox;
            Vector3 size = BaristaLayout.KnockBoxSize;
            var collider = box.gameObject.AddComponent<BoxCollider>();
            collider.center = new Vector3(k.x, size.y / 2f + 0.012f, k.z);
            collider.size = new Vector3(size.x, size.y + 0.024f, size.z);
            Transform bar = Child(box, "橫桿", BaristaLayout.KnockBar);
            var knock = box.gameObject.AddComponent<KnockBox>();
            knock.Setup(bar);
            station.KnockBox = knock;
        }

        // ---- 定量磨豆機（E80S GbW） ----

        static void BuildEspressoGrinder(BarStation station, IBarVisuals visuals, Material display, Transform root)
        {
            float cx = BaristaLayout.GrinderCenterX;
            Transform machine = Child(root, "E80S GbW");
            visuals.EspressoGrinder(Visual(machine), station);
            Solid(machine, "機身", new Vector3(cx, BaristaLayout.GrinderHeight / 2f, BaristaLayout.GrinderFrontZ + BaristaLayout.GrinderDepth / 2f),
                new Vector3(BaristaLayout.GrinderWidth, BaristaLayout.GrinderHeight, BaristaLayout.GrinderDepth));
            ItemSocket fork = Socket(station, machine, "磨豆機的把手架", BaristaLayout.GrinderFork, new Vector3(0.10f, 0.05f, 0.10f), new Vector3(0f, -0.02f, 0f),
                station.Feel.socketCaptureRadius, ItemKind.Portafilter);
            SegmentDisplay grams = Display(display, machine, "磨豆機的克數", BaristaLayout.GrinderDisplay, 0.026f, Quaternion.identity);
            var grinder = machine.gameObject.AddComponent<GrinderByWeight>();
            grinder.Setup(station, fork, grams);
            station.Grinder = grinder;
        }

        // ---- EK43 ----

        static void BuildEk43(BarStation station, IBarVisuals visuals, Material display, Transform root)
        {
            float cx = BaristaLayout.Ek43CenterX;
            float midZ = BaristaLayout.Ek43FrontZ + BaristaLayout.Ek43Depth / 2f;
            Transform machine = Child(root, "EK43");
            visuals.Ek43(Visual(machine), station);
            Solid(machine, "機身", new Vector3(cx, 0.30f, midZ), new Vector3(BaristaLayout.Ek43Width, 0.60f, BaristaLayout.Ek43Depth));

            // 豆倉：拿著豆杯對它按 E
            Vector3 mouth = BaristaLayout.Ek43HopperMouth;
            Transform hopperObject = Child(machine, "豆倉", new Vector3(mouth.x, (0.60f + mouth.y) / 2f, mouth.z));
            var hopperCollider = hopperObject.gameObject.AddComponent<BoxCollider>();
            hopperCollider.size = new Vector3(BaristaLayout.Ek43HopperRadius * 2f, mouth.y - 0.60f, BaristaLayout.Ek43HopperRadius * 2f);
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

            ItemSocket catchSpot = Socket(station, machine, "出粉口下面", BaristaLayout.CatchCupSpot, new Vector3(0.09f, 0.02f, 0.09f), new Vector3(0f, 0.01f, 0f),
                station.Feel.socketCaptureRadius, ItemKind.CatchCup);
            SegmentDisplay grindDisplay = Display(display, machine, "刻度", BaristaLayout.Ek43Display, 0.03f, Quaternion.identity);

            var grinder = machine.gameObject.AddComponent<Ek43Grinder>();
            grinder.Setup(station, dial, button, catchSpot, hopper, hopperMouth, grindDisplay);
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

            var pourOver = area.gameObject.AddComponent<PourOverStation>();
            pourOver.Setup(station, scaleSpot, dripper, dripperObject, bed, grams, time);
            station.PourOver = pourOver;
        }

        // ---- 出杯 ----

        static void BuildServing(BarStation station, IBarVisuals visuals, Transform root)
        {
            Transform area = Child(root, "出杯區");
            visuals.ServingMat(Visual(area), station);
            ItemSocket socket = Socket(station, area, "出杯的位置", BaristaLayout.ServingSpot + Vector3.up * 0.004f, new Vector3(0.12f, 0.02f, 0.12f),
                new Vector3(0f, 0.01f, 0f), station.Feel.socketCaptureRadius, ItemKind.Cup);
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
                Cup cup = BuildCup(station, tools, $"濃縮杯 {i + 1}", visuals.EspressoCup, BaristaLayout.CupRadius, BaristaLayout.CupHeight, BaristaLayout.CupCapacityG,
                    new Vector3(0f, -0.03f, 0.07f));
                Place(rest, cup);
                station.Cups.Add(cup);
            }

            // 馬克杯：手沖區旁邊
            for (int i = 0; i < BaristaLayout.MugCount; i++)
            {
                ItemSocket rest = Socket(station, tools, "馬克杯的位置", BaristaLayout.MugHome(i), new Vector3(0.10f, 0.02f, 0.10f), new Vector3(0f, 0.01f, 0f), capture, ItemKind.Cup);
                Cup mug = BuildCup(station, tools, $"馬克杯 {i + 1}", visuals.Mug, BaristaLayout.MugRadius, BaristaLayout.MugHeight, BaristaLayout.MugCapacityG,
                    new Vector3(0f, -0.04f, 0.075f));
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

        delegate Transform CupVisual(Transform visual, BarStation station);

        static Cup BuildCup(BarStation station, Transform parent, string name, CupVisual draw, float radius, float height, float capacityG, Vector3 grip)
        {
            Transform item = Child(parent, name);
            Transform liquid = draw(Visual(item), station);
            ItemCollider(item, new Vector3(0f, height / 2f, 0f), new Vector3(2f * radius + 0.01f, height, 2f * radius + 0.01f));
            var cup = item.gameObject.AddComponent<Cup>();
            cup.Setup(name, ItemKind.Cup, station.Feel.itemReturnSeconds);
            cup.SetGrip(grip, Quaternion.identity);
            cup.SetupCup(liquid, capacityG, height * 0.85f, height);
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
