using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 咖啡吧台義式這一半的精修外觀（DESIGN.md §5 M5 第五批）：La Marzocco Strada（2 沖煮頭、撥桿）、La Marzocco Leva X（拉霸，2 沖煮頭）、
    /// Mahlkönig E80S GbW，和沖煮把手、填壓器、濃縮杯、填壓墊、敲渣桶、出杯的杯墊、沖煮頭的水柱。用法：
    /// <c>BarBench.Build(..., new BarVisuals(new RefinedEspressoVisuals(), 手沖那一半))</c>。
    /// <list type="bullet">
    /// <item>全部用程式產生網格（<see cref="RefinedEspressoMesh"/>），每個方法只在拿到的「外觀」底下加 MeshFilter、MeshRenderer，沒有碰撞體、沒有腳本。</item>
    /// <item>每台機器不會動的部分，每種材質合併成一個 Renderer（半透明的玻璃、外殼另外一個，不投射影子）；會動的零件（撥桿、拉霸）和工具各自 2–3 個。</item>
    /// <item>材質整個吧台共用一套 11 個（<see cref="RefinedEspressoMaterials"/>），用 <see cref="BarStation.Own"/> 登記；網格、貼圖用 <see cref="BarStation.OwnAsset"/> 登記，吧台刪掉時一起釋放。</item>
    /// <item>重複出現的零件（兩支撥桿、兩支拉霸、兩支把手、四個杯子、四道水柱）共用同一份網格。</item>
    /// <item>沒有任何文字、商標、品牌的標誌：壓力錶只有刻度線和指針，顯示器的數字是功能零件畫的。</item>
    /// <item>外形照官方型錄、產品頁的照片（輪廓和特徵），尺寸、安裝點照 <see cref="BaristaLayout"/>。</item>
    /// </list>
    /// </summary>
    public sealed class RefinedEspressoVisuals : IEspressoVisuals, IMilkVisuals
    {
        /// <summary>握把（撥桿的圓握把、拉霸的橫握把）的 Renderer 物件名稱：測試用它找握把的外觀、和握點比位置。</summary>
        public const string GripName = "握把";
        /// <summary>沖煮把手裡「粉」的支點、濃縮杯裡「液面」的支點的物件名稱。</summary>
        public const string GroundsPivotName = "粉";
        public const string LiquidPivotName = "液面";

        BarStation _owner;
        RefinedEspressoMaterials _m;
        List<RefinedEspressoMesh.Part> _paddle, _lever, _portafilter, _grounds, _tamper, _cup, _liquid, _stream;
        List<RefinedEspressoMesh.Part> _cappa, _cappaLiquid, _latte, _latteLiquid;
        List<RefinedEspressoMesh.Part> _pitcherBody, _needle, _pitcherMilk, _puff, _milkStream, _waterStream, _plume, _bottle, _saucer;

        public RefinedEspressoVisuals()
        {
        }

        /// <summary>每個吧台建一次材質；換了吧台就連共用的網格一起重建（舊的跟著舊的吧台釋放）。</summary>
        void Ensure(BarStation station)
        {
            if (_owner == station && _m != null) return;
            _owner = station;
            _m = RefinedEspressoMaterials.Create(station);
            _paddle = _lever = _portafilter = _grounds = _tamper = _cup = _liquid = _stream = null;
            _cappa = _cappaLiquid = _latte = _latteLiquid = null;
            _pitcherBody = _needle = _pitcherMilk = _puff = _milkStream = _waterStream = _plume = _bottle = _saucer = null;
        }

        delegate void Draw(RefinedEspressoMesh builder, RefinedEspressoMaterials materials);

        /// <summary>畫一次就放上去（每台機器只有一個）。</summary>
        void Build(Transform visual, BarStation station, string prefix, Draw draw, Material noShadows = null)
        {
            Ensure(station);
            var builder = new RefinedEspressoMesh(station);
            if (noShadows != null) builder.NoShadows(noShadows);
            draw(builder, _m);
            RefinedEspressoMesh.Place(visual, builder.Bake(prefix));
        }

        /// <summary>共用的網格：第一次畫好存起來，之後每一份都放同一組網格。</summary>
        List<Renderer> Shared(Transform parent, BarStation station, ref List<RefinedEspressoMesh.Part> cache, string prefix, Draw draw)
        {
            Ensure(station);
            if (cache == null)
            {
                var builder = new RefinedEspressoMesh(station);
                draw(builder, _m);
                cache = builder.Bake(prefix);
            }
            return RefinedEspressoMesh.Place(parent, cache);
        }

        static Transform Pivot(Transform parent, string name, Vector3 localPosition)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            return go.transform;
        }

        // ---- 器材 ----

        public void Strada(Transform visual, BarStation station)
        {
            // 側框上的半透明玻璃不投射影子
            Ensure(station);
            Build(visual, station, "Strada", RefinedEspressoStrada.Body, _m.Glass);
        }

        public void Leva(Transform visual, BarStation station)
        {
            // 拉霸機構的透明外殼、圓鼓的透明圓盤不投射影子
            Ensure(station);
            // 第八批 bar1：Leva 溫杯格柵後排的擺設杯也併在這裡（同樣的材質，不多畫一次）
            Build(visual, station, "Leva", (b, m) =>
            {
                RefinedEspressoLeva.Body(b, m);
                RefinedEspressoCups.LevaWarmerExtras(b, m);
            }, _m.Hopper);
        }

        public void EspressoGrinder(Transform visual, BarStation station)
        {
            Ensure(station);
            Build(visual, station, "E80S", RefinedEspressoGrinder.Body, _m.Hopper);
        }

        public void TampStation(Transform visual, BarStation station)
        {
            Build(visual, station, "填壓區", RefinedEspressoStations.TampStation);
        }

        public void KnockBox(Transform visual, BarStation station)
        {
            // 第八批 bar1：擦粉碗的乾毛巾、奶缸和橡膠墊、擦蒸氣管的濕毛巾也併在這裡（同樣的材質，不多畫一次）
            Build(visual, station, "敲渣桶", (b, m) =>
            {
                RefinedEspressoStations.KnockBox(b, m);
                RefinedEspressoCups.CounterExtras(b, m);
            });
        }

        public void ServingMat(Transform visual, BarStation station)
        {
            // 吧台第二輪：出杯位置旁邊的一疊杯碟也併在這裡（杯碟不放在咖啡機上；白瓷，多一個 Renderer）
            Build(visual, station, "杯墊", (b, m) =>
            {
                RefinedEspressoStations.ServingMat(b, m);
                RefinedMilkParts.SaucerStack(b, m);
            });
        }

        // ---- 會動的零件 ----

        public void StradaPaddle(Transform visual, BarStation station)
        {
            Shared(visual, station, ref _paddle, "撥桿", RefinedEspressoStrada.Paddle);
        }

        public void LevaLever(Transform visual, BarStation station)
        {
            Shared(visual, station, ref _lever, "拉霸", RefinedEspressoLeva.Lever);
        }

        // ---- 工具 ----

        public Transform Portafilter(Transform visual, BarStation station, out Renderer groundsRenderer)
        {
            Shared(visual, station, ref _portafilter, "沖煮把手", RefinedEspressoTools.Portafilter);
            Transform pivot = Pivot(visual, GroundsPivotName, new Vector3(0f, -BaristaLayout.BasketDepth, 0f));
            groundsRenderer = Shared(pivot, station, ref _grounds, "粉", RefinedEspressoTools.Grounds)[0];
            return pivot;
        }

        public void Tamper(Transform visual, BarStation station)
        {
            Shared(visual, station, ref _tamper, "填壓器", RefinedEspressoTools.Tamper);
        }

        public Transform EspressoCup(Transform visual, BarStation station)
        {
            Shared(visual, station, ref _cup, "濃縮杯", RefinedEspressoTools.Cup);
            Transform pivot = Pivot(visual, LiquidPivotName, new Vector3(0f, RefinedEspressoTools.CupFloorY, 0f));
            Shared(pivot, station, ref _liquid, "液面", RefinedEspressoTools.Liquid);
            return pivot;
        }

        public void GroupStream(Transform visual, BarStation station)
        {
            Shared(visual, station, ref _stream, "水柱", RefinedEspressoTools.Stream);
        }

        // ---- 第八批 bar1 ----

        public Transform CappuccinoCup(Transform visual, BarStation station)
        {
            Shared(visual, station, ref _cappa, "卡布杯", RefinedEspressoCups.Cappuccino);
            Transform pivot = Pivot(visual, LiquidPivotName, new Vector3(0f, RefinedEspressoCups.CappuccinoFloorY, 0f));
            Shared(pivot, station, ref _cappaLiquid, "液面", RefinedEspressoCups.CappuccinoLiquid);
            return pivot;
        }

        public Transform LatteCup(Transform visual, BarStation station)
        {
            Shared(visual, station, ref _latte, "拿鐵杯", RefinedEspressoCups.Latte);
            Transform pivot = Pivot(visual, LiquidPivotName, new Vector3(0f, RefinedEspressoCups.LatteFloorY, 0f));
            Shared(pivot, station, ref _latteLiquid, "液面", RefinedEspressoCups.LatteLiquid);
            return pivot;
        }

        /// <summary>精修版的毛巾畫在敲渣桶的網格裡（<see cref="KnockBox"/>）。</summary>
        public void Towel(Transform visual, BarStation station)
        {
        }

        /// <summary>精修版的擺設畫在 Leva、敲渣桶的網格裡（<see cref="Leva"/>、<see cref="KnockBox"/>）。</summary>
        public void Extras(Transform visual, BarStation station)
        {
        }

        // ---- 吧台第二輪 B 段（IMilkVisuals） ----

        public void Pitcher(Transform visual, BarStation station, out Transform milk, out Transform needle, out Transform puff, out Transform stream)
        {
            Shared(visual, station, ref _pitcherBody, "奶缸", RefinedMilkParts.Pitcher);
            needle = Pivot(visual, "溫度計的指針", RefinedMilkParts.ThermometerCentre);
            Shared(needle, station, ref _needle, "指針", RefinedMilkParts.Needle);
            milk = Pivot(visual, "牛奶", new Vector3(0f, BaristaLayout.PitcherFloorY, 0f));
            Shared(milk, station, ref _pitcherMilk, "牛奶", RefinedMilkParts.PitcherMilk);
            puff = Pivot(visual, "冒熱氣", new Vector3(0f, BaristaLayout.PitcherHeight + 0.01f, 0f));
            foreach (Renderer r in Shared(puff, station, ref _puff, "熱氣", RefinedMilkParts.Puff)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            stream = Pivot(visual, "牛奶柱", Vector3.zero);
            Shared(stream, station, ref _milkStream, "牛奶柱", RefinedMilkParts.MilkStream);
        }

        public void StradaSteamWing(Transform visual, BarStation station, float side)
        {
            Build(visual, station, "蒸氣撥片", (b, m) => RefinedMilkParts.StradaWing(b, m, side));
        }

        public void LevaSteamLever(Transform visual, BarStation station, float side)
        {
            Build(visual, station, "蒸氣撥桿", (b, m) => RefinedMilkParts.LevaLever(b, m, side));
        }

        public void SteamPlume(Transform visual, BarStation station)
        {
            foreach (Renderer r in Shared(visual, station, ref _plume, "白煙", RefinedMilkParts.Plume)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public void HotWaterStream(Transform visual, BarStation station)
        {
            foreach (Renderer r in Shared(visual, station, ref _waterStream, "熱水", RefinedMilkParts.WaterStream)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public void FridgeDoor(Transform visual, BarStation station)
        {
            Build(visual, station, "冰箱的門", RefinedMilkParts.FridgeDoor);
        }

        /// <summary>精修版的冰箱裡面畫在後櫃的網格裡（手沖那一半的 <c>RefinedPourOverFilter.BackBar</c>）。</summary>
        public void FridgeInside(Transform visual, BarStation station)
        {
        }

        public Transform MilkBottle(Transform visual, BarStation station)
        {
            Shared(visual, station, ref _bottle, "牛奶", RefinedMilkParts.Bottle);
            Transform stream = Pivot(visual, "牛奶柱", Vector3.zero);
            Shared(stream, station, ref _milkStream, "牛奶柱", RefinedMilkParts.MilkStream);
            return stream;
        }

        public void SteamTowel(Transform visual, BarStation station)
        {
            Build(visual, station, "濕毛巾", RefinedMilkParts.Towel);
        }

        public Transform CocoaScoop(Transform visual, BarStation station)
        {
            Build(visual, station, "量匙", RefinedMilkParts.Scoop);
            Transform powder = Pivot(visual, "可可粉", Vector3.zero);
            Build(powder, station, "可可粉", RefinedMilkParts.ScoopPowder);
            return powder;
        }

        public void StirSpoon(Transform visual, BarStation station)
        {
            Build(visual, station, "攪拌匙", RefinedMilkParts.Spoon);
        }

        public void Saucer(Transform visual, BarStation station)
        {
            Shared(visual, station, ref _saucer, "杯碟", (b, m) => RefinedMilkParts.Saucer(b, m, Vector3.zero, 28));
        }

        /// <summary>精修版的一疊杯碟畫在出杯的杯墊的網格裡（<see cref="ServingMat"/>）。</summary>
        public void SaucerStack(Transform visual, BarStation station)
        {
        }
    }
}
