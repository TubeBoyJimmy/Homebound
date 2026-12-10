using System;
using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 手沖這一半的精修外觀（DESIGN.md §5 M5 第五批）：EK43、手沖架和電子秤、壺座，和手沖用的工具。
    /// 用法：<c>BarBench.Build(..., new BarVisuals(義式那一半, new RefinedPourOverVisuals()))</c>。
    /// <para>
    /// 規則照 <see cref="IBarVisuals"/>：每個方法只在拿到的「外觀」底下加網格（MeshFilter＋MeshRenderer），沒有碰撞體、沒有腳本、
    /// 沒有文字和商標；外形不超出 <see cref="BaristaLayout"/> 的外框、不擋住放置點和握點。
    /// 材質整個吧台共用 10 個（<see cref="RefinedPourOverMaterials"/>）；同一種材質合併成一個 renderer；網格和貼圖都登記給吧台，吧台刪掉時一起釋放。
    /// 兩個馬克杯共用同一份網格。外形的細節見 <see cref="RefinedPourOverEk43"/>、<see cref="RefinedPourOverStand"/>、<see cref="RefinedPourOverTools"/>。
    /// </para>
    /// </summary>
    public sealed class RefinedPourOverVisuals : IPourOverVisuals
    {
        /// <summary>支點的名稱（直接掛在工具的「外觀」底下；測試用名字找它們）。</summary>
        public const string LiquidPivotName = "液面";
        public const string BeansPivotName = "豆子";
        public const string GroundsPivotName = "粉";
        public const string BedPivotName = "粉床";
        public const string StreamPivotName = "水柱";

        BarStation _owner;
        RefinedPourOverMaterials _materials;
        List<RefinedPourOverMesh.Part> _mug;
        List<RefinedPourOverMesh.Part> _mugLiquid;

        public RefinedPourOverVisuals()
        {
        }

        /// <summary>這個吧台的材質（第一次用到時建立；換了吧台就重新建立，舊的跟著舊的吧台釋放）。</summary>
        RefinedPourOverMaterials Ensure(BarStation station)
        {
            if (station == null) throw new ArgumentNullException(nameof(station));
            if (_owner != station || _materials == null || _materials.Black == null)
            {
                _owner = station;
                _materials = RefinedPourOverMaterials.Create(station);
                _mug = null;
                _mugLiquid = null;
            }
            return _materials;
        }

        // ---- 器材 ----

        public void Ek43(Transform visual, BarStation station)
        {
            RefinedPourOverMaterials m = Ensure(station);
            var mesh = new RefinedPourOverMesh();
            RefinedPourOverEk43.Body(mesh, m);
            mesh.Flush(visual, station, "EK43");
        }

        public void PourOverStand(Transform visual, BarStation station)
        {
            RefinedPourOverMaterials m = Ensure(station);
            var mesh = new RefinedPourOverMesh();
            RefinedPourOverStand.Build(mesh, m);
            mesh.Flush(visual, station, "手沖區");
        }

        public void Ek43Dial(Transform visual, BarStation station)
        {
            RefinedPourOverMaterials m = Ensure(station);
            var mesh = new RefinedPourOverMesh();
            RefinedPourOverEk43.Dial(mesh, m);
            mesh.Flush(visual, station, "EK43 的刻度盤");
        }

        public void Ek43Switch(Transform visual, BarStation station)
        {
            RefinedPourOverMaterials m = Ensure(station);
            var mesh = new RefinedPourOverMesh();
            RefinedPourOverEk43.Switch(mesh, m);
            mesh.Flush(visual, station, "EK43 的開關");
        }

        // ---- 工具 ----

        public Transform Mug(Transform visual, BarStation station)
        {
            RefinedPourOverMaterials m = Ensure(station);
            if (_mug == null)
            {
                var mesh = new RefinedPourOverMesh();
                RefinedPourOverTools.Mug(mesh, m);
                _mug = mesh.Build(station, "馬克杯");
                RefinedPourOverTools.MugLiquid(mesh, m);
                _mugLiquid = mesh.Build(station, "馬克杯的咖啡");
            }
            RefinedPourOverMesh.Attach(visual, _mug, "馬克杯");
            Transform liquid = Pivot(visual, LiquidPivotName, new Vector3(0f, RefinedPourOverTools.MugInnerBottom, 0f));
            RefinedPourOverMesh.Attach(liquid, _mugLiquid, "咖啡");
            return liquid;
        }

        public Transform Server(Transform visual, BarStation station)
        {
            RefinedPourOverMaterials m = Ensure(station);
            var mesh = new RefinedPourOverMesh();
            RefinedPourOverTools.Server(mesh, m);
            mesh.Flush(visual, station, "下壺");
            Transform liquid = Pivot(visual, LiquidPivotName, new Vector3(0f, RefinedPourOverTools.ServerInnerBottom, 0f));
            RefinedPourOverTools.ServerLiquid(mesh, m);
            mesh.Flush(liquid, station, "咖啡");
            return liquid;
        }

        public Transform BeanCup(Transform visual, BarStation station)
        {
            RefinedPourOverMaterials m = Ensure(station);
            var mesh = new RefinedPourOverMesh();
            RefinedPourOverTools.BeanCup(mesh, m);
            mesh.Flush(visual, station, "豆杯");
            Transform beans = Pivot(visual, BeansPivotName, new Vector3(0f, RefinedPourOverTools.BeanCupInnerBottom, 0f));
            RefinedPourOverTools.Beans(mesh, m);
            mesh.Flush(beans, station, "豆子");
            return beans;
        }

        public Transform CatchCup(Transform visual, BarStation station)
        {
            RefinedPourOverMaterials m = Ensure(station);
            var mesh = new RefinedPourOverMesh();
            RefinedPourOverTools.CatchCup(mesh, m);
            mesh.Flush(visual, station, "接粉杯");
            Transform grounds = Pivot(visual, GroundsPivotName, new Vector3(0f, RefinedPourOverTools.CatchCupInnerBottom, 0f));
            RefinedPourOverTools.Grounds(mesh, m);
            mesh.Flush(grounds, station, "粉");
            return grounds;
        }

        public Transform Kettle(Transform visual, BarStation station)
        {
            RefinedPourOverMaterials m = Ensure(station);
            var mesh = new RefinedPourOverMesh();
            RefinedPourOverTools.Kettle(mesh, m);
            mesh.Flush(visual, station, "細口壺");
            Transform stream = Pivot(visual, StreamPivotName, BaristaLayout.KettleSpoutTip);
            RefinedPourOverTools.KettleStream(mesh, m);
            mesh.Flush(stream, station, "水柱");
            return stream;
        }

        // ---- 第八批 bar1 ----

        public void FilterPaper(Transform visual, BarStation station, out Transform flat, out Transform folded, out Transform cone, out Transform used)
        {
            RefinedPourOverMaterials m = Ensure(station);
            flat = Pivot(visual, "攤平", Vector3.zero);
            var mesh = new RefinedPourOverMesh();
            RefinedPourOverFilter.Flat(mesh, m);
            mesh.Flush(flat, station, "濾紙");
            folded = Pivot(visual, "折好的", Vector3.zero);
            RefinedPourOverFilter.Flat(mesh, m);
            RefinedPourOverFilter.Crease(mesh, m);
            mesh.Flush(folded, station, "折好的濾紙");
            cone = Pivot(visual, "錐形", Vector3.zero);
            RefinedPourOverFilter.Cone(mesh, m);
            mesh.Flush(cone, station, "濾紙");
            used = Pivot(visual, "濕粉", Vector3.zero);
            RefinedPourOverFilter.UsedGrounds(mesh, m);
            mesh.Flush(used, station, "粉");
        }

        /// <summary>
        /// 一疊濾紙、濾紙桶、兩本店長的筆記本：全部用拼貼貼圖（一個材質、一個 renderer；咖啡廳的繪製數量有上限）。吧台座標。
        /// </summary>
        public void FilterStand(Transform visual, BarStation station)
        {
            RefinedPourOverMaterials m = Ensure(station);
            var mesh = new RefinedPourOverMesh();
            RefinedPourOverFilter.Stand(mesh, m);
            mesh.Flush(visual, station, "濾紙架、濾紙桶、筆記本");
        }

        public void Ek43Clamp(Transform visual, BarStation station)
        {
            RefinedPourOverMaterials m = Ensure(station);
            var mesh = new RefinedPourOverMesh();
            RefinedPourOverEk43.Clamp(mesh, m);
            mesh.Flush(visual, station, "EK43 的夾片");
        }

        public Transform DripperBed(Transform visual, BarStation station)
        {
            RefinedPourOverMaterials m = Ensure(station);
            Transform bed = Pivot(visual, BedPivotName, Vector3.zero);
            var mesh = new RefinedPourOverMesh();
            RefinedPourOverTools.Bed(mesh, m);
            mesh.Flush(bed, station, "粉床");
            return bed;
        }

        static Transform Pivot(Transform parent, string name, Vector3 position)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            return go.transform;
        }
    }
}
