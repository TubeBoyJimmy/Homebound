using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Interactables;

namespace Homebound.Runtime.Barista
{
    public static partial class BarBench
    {
        // ---- 吧台第二輪 B 段：蒸氣管、熱水出水管、奶缸、濕毛巾、牛奶冰箱、可可粉 ----

        /// <summary>
        /// 打奶泡、熱水、熱可可用的東西（設計 §2.2、§2.9）。位置照 <see cref="BaristaLayout"/>（兩台機器的蒸氣管、熱水出水管和精修外觀同一組數字；
        /// 後櫃的冰箱、可可粉罐從咖啡廳的座標換算過來）。每一樣都有「外觀」的空物件，外觀交給 <see cref="IMilkVisuals"/>。
        /// </summary>
        static void BuildMilk(BarStation station, IBarVisuals visuals, Transform root)
        {
            float back = station.Feel.itemReturnSeconds;
            float capture = station.Feel.socketCaptureRadius;
            MilkSettings milk = station.Milk;
            Transform tools = root.Find("工具");
            Transform strada = root.Find("Strada"), leva = root.Find("Leva");

            // 四支蒸氣管：Strada 的翼形撥片（在頂面上水平地轉）、Leva 的撥桿（往操作的人那邊扳）
            for (int i = 0; i < BaristaLayout.SteamWandCount; i++)
            {
                bool isStrada = i < 2;
                float side = i % 2 == 0 ? -1f : 1f;
                Transform machine = isStrada ? strada : leva;
                string machineName = isStrada ? "Strada" : "Leva";
                string wandName = $"{machineName} {(side < 0f ? "左" : "右")}邊的蒸氣管";
                Vector3 tipAt = BaristaLayout.SteamTip(i);

                // 蒸氣閥
                Vector3 pivotAt = isStrada ? BaristaLayout.StradaSteamWingPivot(side) : BaristaLayout.LevaSteamLeverPivot(side);
                Vector3 handle = isStrada ? BaristaLayout.StradaSteamWingHandle(side) : BaristaLayout.LevaSteamLeverHandle(side);
                Transform pivot = Child(machine, wandName + "的開關", pivotAt);
                if (isStrada) visuals.StradaSteamWing(Visual(pivot), station, side);
                else visuals.LevaSteamLever(Visual(pivot), station, side);
                Grip(pivot, handle, isStrada ? 0.035f : 0.04f);
                var valve = pivot.gameObject.AddComponent<HingeControl>();
                // Strada：繞垂直的軸，撥片的尖端往操作的人那邊轉；Leva：繞橫的軸，握把往操作的人那邊扳。桌面都是按住左鍵往下拖（拉向自己）
                Vector3 axis = isStrada ? (side > 0f ? Vector3.up : Vector3.down) : Vector3.left;
                valve.Configure(isStrada ? "蒸氣撥片" : "蒸氣撥桿", axis, handle, 0f, milk.steamValveMaxDegrees, HingeDrive.Swing,
                    new Vector2(0f, -milk.steamValvePointerGain), station.Feel.mechanismReleaseDistance,
                    "按住左鍵往下拖：開蒸氣（拖越多越大）；往上推回去：關　點一下：放一下蒸氣");

                // 管口（功能零件：一個小碰撞體罩著管子下面那一段，準心對得到；拿著奶缸、濕毛巾對它按 E）
                Transform wandObject = Child(machine, wandName, tipAt);
                var box = wandObject.gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 0.035f, 0f);
                box.size = new Vector3(0.03f, 0.08f, 0.03f);
                Transform tip = Child(wandObject, "管口");
                Transform plume = Child(wandObject, "白煙");
                visuals.SteamPlume(Visual(plume), station);
                var wand = wandObject.gameObject.AddComponent<SteamWand>();
                wand.Setup(station, wandName, isStrada ? DrinkSources.Strada : DrinkSources.Leva, tip, valve, plume);
                station.SteamWands.Add(wand);
            }

            // 兩支熱水出水管：出水口、下面放杯子的位置、旋鈕、水柱；出水量顯示在右邊那個沖煮頭的克數螢幕上
            for (int i = 0; i < 2; i++)
            {
                bool isStrada = i == 0;
                Transform machine = isStrada ? strada : leva;
                string tapName = isStrada ? "Strada 的熱水出水管" : "Leva 的熱水出水管";
                Vector3 outletAt = isStrada ? BaristaLayout.StradaHotWaterOutlet : BaristaLayout.LevaHotWaterOutlet;
                Transform outlet = Child(machine, tapName, outletAt);
                Transform stream = Child(outlet, "水柱");
                visuals.HotWaterStream(Visual(stream), station);
                ItemSocket spot = Socket(station, machine, tapName + "下面", new Vector3(outletAt.x, BaristaLayout.TrayY, outletAt.z),
                    new Vector3(0.09f, 0.02f, 0.09f), new Vector3(0f, 0.01f, 0f), capture, ItemKind.Cup);
                spot.Surface = BarSurface.HotWaterTray;
                spot.Gate = item => item is Cup cup && BaristaLayout.TrayY + cup.Height > outletAt.y + 0.002f ? "這個杯子太高，放不進熱水出水管下面" : null;
                Vector3 knobAt = isStrada ? BaristaLayout.StradaHotWaterKnob : BaristaLayout.LevaHotWaterKnob;
                Transform knobPivot = Child(machine, tapName + "的旋鈕", knobAt);
                var knobCollider = knobPivot.gameObject.AddComponent<BoxCollider>();
                knobCollider.size = new Vector3(0.04f, 0.05f, 0.03f);
                var knob = knobPivot.gameObject.AddComponent<HingeControl>();
                knob.Configure("熱水的旋鈕", Vector3.back, new Vector3(0f, 0.02f, 0f), 0f, milk.hotWaterKnobDegrees, HingeDrive.Twist,
                    Vector2.zero, station.Feel.mechanismReleaseDistance, "按住左鍵：出熱水（放開就停）");
                EspressoGroup display = station.Groups.Count > 0 ? station.Groups[isStrada ? 1 : Mathf.Min(3, station.Groups.Count - 1)] : null;
                var tap = outlet.gameObject.AddComponent<HotWaterTap>();
                tap.Setup(station, tapName, isStrada ? DrinkSources.Strada : DrinkSources.Leva, knob, spot, outlet, stream, display);
                station.HotWaterTaps.Add(tap);
            }

            // 奶缸：平常倒扣在 Strada 右邊的小橡膠墊上（空的倒扣、裝著牛奶的正放）
            {
                ItemSocket mat = Socket(station, tools, "奶缸的橡膠墊", BaristaLayout.PitcherHome, new Vector3(0.10f, 0.02f, 0.10f), new Vector3(0f, 0.01f, 0f), capture, ItemKind.Pitcher);
                mat.Surface = BarSurface.RubberMat;
                mat.InvertsEmpty = true;
                Transform item = Child(tools, "奶缸");
                visuals.Pitcher(Visual(item), station, out Transform milkPivot, out Transform needle, out Transform puff, out Transform stream);
                float h = BaristaLayout.PitcherHeight, r = BaristaLayout.PitcherRadius;
                ItemCollider(item, new Vector3(0f, h / 2f, 0f), new Vector3(2f * r + 0.012f, h, 2f * r + 0.012f));
                var pitcher = item.gameObject.AddComponent<MilkPitcher>();
                pitcher.Setup("奶缸", ItemKind.Pitcher, back);
                pitcher.SetGrip(new Vector3(0f, -0.05f, 0.08f), Quaternion.identity);
                pitcher.SetupPitcher(station, milkPivot, needle, puff, stream);
                Place(mat, pitcher);
                station.Pitcher = pitcher;
            }

            // 擦蒸氣管的濕毛巾：Strada 右邊的蒸氣管旁（以前是擺設）
            {
                ItemSocket rest = Socket(station, tools, "濕毛巾的位置", BaristaLayout.SteamTowelHome, new Vector3(0.08f, 0.02f, 0.11f), new Vector3(0f, 0.01f, 0f), capture, ItemKind.Towel);
                Transform item = Child(tools, "濕毛巾");
                visuals.SteamTowel(Visual(item), station);
                Vector3 size = BaristaLayout.SteamTowelSize;
                ItemCollider(item, new Vector3(0f, size.y / 2f + 0.002f, 0f), new Vector3(size.x, size.y + 0.004f, size.z));
                var towel = item.gameObject.AddComponent<SteamTowel>();
                towel.Setup("濕毛巾（擦蒸氣管）", ItemKind.Towel, back);
                towel.SetGrip(new Vector3(0f, -0.03f, 0.07f), Quaternion.identity);
                towel.SetupTowel(station);
                Place(rest, towel);
                station.SteamTowel = towel;
            }

            BuildFridge(station, visuals, root, back, capture);
            BuildCocoa(station, visuals, root, back, capture);
        }

        /// <summary>後櫃的牛奶冰箱：門（鉸鏈在右邊、往工作走道開）、門板（桌面按 E）、把手（VR 握住拉）、門架上的兩瓶牛奶。</summary>
        static void BuildFridge(BarStation station, IBarVisuals visuals, Transform root, float back, float capture)
        {
            Transform area = Child(root, "牛奶冰箱");
            visuals.FridgeInside(Visual(area), station);
            float w = BaristaLayout.FridgeDoorWidth, h = BaristaLayout.FridgeDoorHeight, t = BaristaLayout.FridgeDoorThickness;
            Transform hinge = Child(area, "牛奶冰箱的門", BaristaLayout.FridgeHinge);
            visuals.FridgeDoor(Visual(hinge), station);
            // 把手（VR 握這裡）：門的正面、上緣下面一點，靠門的外側（離鉸鏈遠的那一端）
            Vector3 handle = new Vector3(-w + 0.10f, h / 2f - 0.07f, t / 2f + 0.034f);
            Grip(hinge, handle, 0.045f);
            var door = hinge.gameObject.AddComponent<HingeControl>();
            door.Configure("牛奶冰箱的把手", Vector3.up, handle, 0f, station.Milk.fridgeDoorMaxDegrees, HingeDrive.Swing,
                new Vector2(-2.5f, 0f), station.Feel.mechanismReleaseDistance * 1.5f, "按住左鍵往左拖：開門；往右拖：關門");
            // 門板（桌面按 E 開關）：門的正面一整片（把手那一塊另外是握點）
            Transform panelObject = Child(hinge, "牛奶冰箱的門板", new Vector3(-w / 2f, -0.04f, 0f));
            panelObject.gameObject.AddComponent<BoxCollider>().size = new Vector3(w - 0.02f, h - 0.10f, t);
            var panel = panelObject.gameObject.AddComponent<FridgeDoorPanel>();
            var fridge = area.gameObject.AddComponent<MilkFridge>();
            fridge.Setup(station, door, panel);
            station.Fridge = fridge;

            for (int i = 0; i < BaristaLayout.MilkBottleCount; i++)
            {
                ItemSocket shelf = Socket(station, hinge, "冰箱的門架", BaristaLayout.FridgeBottleSpot(i), new Vector3(0.08f, 0.02f, 0.08f), new Vector3(0f, 0.01f, 0f), capture, ItemKind.MilkBottle);
                shelf.Surface = BarSurface.FridgeShelf;
                shelf.Owner = fridge;
                // 地點的共通檢查：門關著的時候門架在門後面，準心要對的是冰箱的門
                shelf.AuditAimOverride = () => fridge.IsOpen ? null : fridge.Panel;
                fridge.Shelves.Add(shelf);
                Transform item = Child(root.Find("工具"), $"牛奶 {i + 1}");
                Transform stream = visuals.MilkBottle(Visual(item), station);
                float r = BaristaLayout.MilkBottleRadius, bh = BaristaLayout.MilkBottleHeight;
                ItemCollider(item, new Vector3(0f, bh / 2f, 0f), new Vector3(2f * r + 0.01f, bh, 2f * r + 0.01f));
                var bottle = item.gameObject.AddComponent<MilkBottle>();
                bottle.Setup($"牛奶 {i + 1}", ItemKind.MilkBottle, back);
                bottle.SetGrip(new Vector3(0f, -0.08f, 0.07f), Quaternion.identity);
                bottle.SetupBottle(station, fridge, stream);
                Place(shelf, bottle);
                fridge.Bottles.Add(bottle);
            }
        }

        /// <summary>後櫃的可可粉罐（外觀在後櫃的網格裡，這裡只有碰撞體）、量匙、攪拌匙（放在旁邊的小盤上）。</summary>
        static void BuildCocoa(BarStation station, IBarVisuals visuals, Transform root, float back, float capture)
        {
            Transform area = Child(root, "可可粉");
            Transform canisterObject = Child(area, "可可粉罐", BaristaLayout.CocoaCanister);
            var box = canisterObject.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, BaristaLayout.CocoaCanisterHeight / 2f, 0f);
            box.size = new Vector3(2f * BaristaLayout.CocoaCanisterRadius + 0.01f, BaristaLayout.CocoaCanisterHeight + 0.01f, 2f * BaristaLayout.CocoaCanisterRadius + 0.01f);
            var canister = canisterObject.gameObject.AddComponent<CocoaCanister>();
            canister.Setup(station);
            station.Cocoa = canister;
            Transform tools = root.Find("工具");

            {
                ItemSocket rest = Socket(station, area, "量匙的位置", BaristaLayout.CocoaScoopHome, new Vector3(0.05f, 0.02f, 0.10f), new Vector3(0f, 0f, -0.03f), capture, ItemKind.Scoop);
                // 握柄往吧台的 −X（沿著小盤的長邊），不和攪拌匙重疊
                rest.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                rest.Surface = BarSurface.BackCounter;
                Transform item = Child(tools, "量匙");
                Transform powder = visuals.CocoaScoop(Visual(item), station);
                ItemCollider(item, new Vector3(0f, 0.002f, -0.04f), new Vector3(0.04f, 0.02f, 0.13f));
                var scoop = item.gameObject.AddComponent<CocoaScoop>();
                scoop.Setup("量匙", ItemKind.Scoop, back);
                scoop.SetGrip(new Vector3(0f, -0.01f, 0.12f), Quaternion.identity);
                scoop.SetupScoop(station, powder);
                Place(rest, scoop);
                station.CocoaScoop = scoop;
            }
            {
                // 攪拌匙平放在小盤上：匙尖朝 −X、握柄朝 +X
                ItemSocket rest = Socket(station, area, "攪拌匙的位置", BaristaLayout.StirSpoonHome, new Vector3(0.03f, 0.02f, 0.14f), new Vector3(0f, 0.065f, 0f), capture, ItemKind.Spoon);
                rest.transform.localRotation = Quaternion.Euler(0f, 0f, -90f);
                rest.Surface = BarSurface.BackCounter;
                Transform item = Child(tools, "攪拌匙");
                visuals.StirSpoon(Visual(item), station);
                ItemCollider(item, new Vector3(0f, 0.07f, 0f), new Vector3(0.025f, 0.14f, 0.02f));
                var spoon = item.gameObject.AddComponent<StirSpoon>();
                spoon.Setup("攪拌匙", ItemKind.Spoon, back);
                spoon.SetGrip(new Vector3(0f, -0.09f, 0.05f), Quaternion.identity);
                spoon.SetupSpoon(station);
                Place(rest, spoon);
                station.StirSpoon = spoon;
            }
        }
    }
}
