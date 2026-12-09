using UnityEngine;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 咖啡吧台的方塊外觀（DESIGN.md §5 M5 第五批）：每台器材都是幾個方塊和圓柱，尺寸、位置照 <see cref="BaristaLayout"/>。
    /// 先求能操作、看得出哪個是哪個；精修的外觀是另一個 <see cref="IBarVisuals"/>。測試和沒有精修外觀的地方用這一套。
    /// </summary>
    public sealed class BoxBarVisuals : IBarVisuals
    {
        Material _steel, _dark, _mat, _ceramic, _coffee, _wood, _accent, _water, _bean, _display;
        BarStation _owner;

        void Ensure(BarStation station)
        {
            if (_owner == station && _steel != null) return;
            _owner = station;
            _steel = Lit(station, "BarSteel", new Color(0.72f, 0.73f, 0.75f), 0.75f, 0.9f);
            _dark = Lit(station, "BarDark", new Color(0.09f, 0.09f, 0.10f), 0.35f, 0.1f);
            _mat = Lit(station, "BarMat", new Color(0.13f, 0.13f, 0.14f), 0.2f, 0f);
            _ceramic = Lit(station, "BarCeramic", new Color(0.93f, 0.92f, 0.89f), 0.6f, 0f);
            _coffee = Lit(station, "BarCoffee", new Color(0.36f, 0.22f, 0.12f), 0.3f, 0f);
            _wood = Lit(station, "BarWood", new Color(0.42f, 0.27f, 0.16f), 0.35f, 0f);
            _accent = Lit(station, "BarAccent", new Color(0.72f, 0.16f, 0.12f), 0.5f, 0.2f);
            _water = Lit(station, "BarWater", new Color(0.62f, 0.78f, 0.9f), 0.9f, 0f);
            _bean = Lit(station, "BarBean", new Color(0.22f, 0.13f, 0.08f), 0.4f, 0f);
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            _display = station.Own(new Material(unlit != null ? unlit : CarMeshes.DefaultMaterial.shader) { name = "BarDisplay" });
            _display.SetColor("_BaseColor", new Color(0.55f, 1f, 0.75f));
        }

        public Material DisplayMaterial(BarStation station)
        {
            Ensure(station);
            return _display;
        }

        // ---- 器材 ----

        public void Strada(Transform v, BarStation station)
        {
            Ensure(station);
            const float x0 = BaristaLayout.StradaFromX, w = BaristaLayout.StradaWidth, h = BaristaLayout.StradaHeight;
            float bodyDepth = BaristaLayout.StradaBackZ - BaristaLayout.BodyFrontZ;
            Box(v, "機身", new Vector3(x0 + w / 2f, (h + BaristaLayout.TrayY) / 2f, BaristaLayout.BodyFrontZ + bodyDepth / 2f),
                new Vector3(w, h - BaristaLayout.TrayY, bodyDepth), _steel);
            Box(v, "滴水盤", new Vector3(x0 + w / 2f, BaristaLayout.TrayY / 2f, BaristaLayout.StradaBackZ / 2f + 0.01f),
                new Vector3(w, BaristaLayout.TrayY, BaristaLayout.StradaBackZ - 0.02f), _dark);
            foreach (float gx in BaristaLayout.StradaGroupX) GroupHead(v, gx, BaristaLayout.PaddlePivotY - 0.02f);
        }

        public void Leva(Transform v, BarStation station)
        {
            Ensure(station);
            const float x0 = BaristaLayout.LevaFromX, w = BaristaLayout.LevaWidth;
            float bodyDepth = BaristaLayout.LevaBackZ - BaristaLayout.BodyFrontZ;
            // 機身只到沖煮頭的高度；拉霸的機構是立在上面的兩根彈簧筒
            Box(v, "機身", new Vector3(x0 + w / 2f, (BaristaLayout.LevaBodyTopY + BaristaLayout.TrayY) / 2f, BaristaLayout.BodyFrontZ + bodyDepth / 2f),
                new Vector3(w, BaristaLayout.LevaBodyTopY - BaristaLayout.TrayY, bodyDepth), _steel);
            Box(v, "滴水盤", new Vector3(x0 + w / 2f, BaristaLayout.TrayY / 2f, BaristaLayout.LevaBackZ / 2f + 0.01f),
                new Vector3(w, BaristaLayout.TrayY, BaristaLayout.LevaBackZ - 0.02f), _dark);
            foreach (float gx in BaristaLayout.LevaGroupX)
            {
                GroupHead(v, gx, BaristaLayout.GroupSeatY + 0.10f);
                Cyl(v, "彈簧筒", new Vector3(gx, (BaristaLayout.GroupSeatY + 0.10f + BaristaLayout.LeverPivotY) / 2f, BaristaLayout.LeverPivotZ),
                    0.045f, BaristaLayout.LeverPivotY - BaristaLayout.GroupSeatY - 0.10f + 0.06f, _steel);
            }
        }

        void GroupHead(Transform v, float gx, float topY)
        {
            float height = topY - BaristaLayout.GroupSeatY;
            Cyl(v, "沖煮頭", new Vector3(gx, BaristaLayout.GroupSeatY + height / 2f, BaristaLayout.GroupZ), 0.045f, height, _steel);
            Box(v, "沖煮頭的頸", new Vector3(gx, BaristaLayout.GroupSeatY + height / 2f, (BaristaLayout.GroupZ + BaristaLayout.BodyFrontZ) / 2f),
                new Vector3(0.07f, height * 0.8f, BaristaLayout.BodyFrontZ - BaristaLayout.GroupZ), _steel);
        }

        public void EspressoGrinder(Transform v, BarStation station)
        {
            Ensure(station);
            float cx = BaristaLayout.GrinderCenterX;
            float midZ = BaristaLayout.GrinderFrontZ + BaristaLayout.GrinderDepth / 2f;
            Box(v, "機身", new Vector3(cx, BaristaLayout.GrinderHeight * 0.36f, midZ),
                new Vector3(BaristaLayout.GrinderWidth, BaristaLayout.GrinderHeight * 0.72f, BaristaLayout.GrinderDepth), _dark);
            Cyl(v, "豆倉", new Vector3(cx, BaristaLayout.GrinderHeight * 0.86f, midZ), 0.085f, BaristaLayout.GrinderHeight * 0.28f, _steel);
            Vector3 fork = BaristaLayout.GrinderFork;
            Box(v, "出粉口", new Vector3(cx, fork.y + 0.07f, (fork.z + BaristaLayout.GrinderFrontZ) / 2f + 0.02f),
                new Vector3(0.05f, 0.05f, BaristaLayout.GrinderFrontZ - fork.z + 0.04f), _dark);
            Box(v, "把手架", new Vector3(cx, fork.y - BaristaLayout.BasketDepth - 0.012f, (fork.z + BaristaLayout.GrinderFrontZ) / 2f),
                new Vector3(0.085f, 0.008f, BaristaLayout.GrinderFrontZ - fork.z + 0.06f), _steel);
        }

        public void Ek43(Transform v, BarStation station)
        {
            Ensure(station);
            float cx = BaristaLayout.Ek43CenterX;
            float midZ = BaristaLayout.Ek43FrontZ + BaristaLayout.Ek43Depth / 2f;
            Box(v, "底座", new Vector3(cx, 0.17f, midZ), new Vector3(BaristaLayout.Ek43Width, 0.34f, BaristaLayout.Ek43Depth), _dark);
            Box(v, "磨豆室", new Vector3(cx, 0.47f, midZ - 0.03f), new Vector3(BaristaLayout.Ek43Width * 0.9f, 0.26f, BaristaLayout.Ek43Depth - 0.06f), _dark);
            Vector3 mouth = BaristaLayout.Ek43HopperMouth;
            Cyl(v, "豆倉", new Vector3(mouth.x, (0.60f + mouth.y) / 2f, mouth.z), BaristaLayout.Ek43HopperRadius, mouth.y - 0.60f, _steel);
            Vector3 spout = BaristaLayout.Ek43Spout;
            Box(v, "出粉口", new Vector3(spout.x, spout.y + 0.04f, (spout.z + BaristaLayout.Ek43FrontZ) / 2f),
                new Vector3(0.06f, 0.09f, BaristaLayout.Ek43FrontZ - spout.z + 0.02f), _steel);
        }

        public void TampStation(Transform v, BarStation station)
        {
            Ensure(station);
            Vector3 mat = BaristaLayout.TampMat;
            Box(v, "填壓墊", new Vector3(mat.x, mat.y / 2f, mat.z), new Vector3(0.16f, mat.y, 0.20f), _mat);
            Vector3 rest = BaristaLayout.TamperHome;
            Cyl(v, "填壓器的墊子", new Vector3(rest.x, rest.y / 2f, rest.z), 0.04f, rest.y, _mat);
        }

        public void KnockBox(Transform v, BarStation station)
        {
            Ensure(station);
            Vector3 k = BaristaLayout.KnockBox;
            Vector3 size = BaristaLayout.KnockBoxSize;
            Box(v, "敲渣桶", new Vector3(k.x, size.y / 2f, k.z), size, _dark);
            Box(v, "橫桿", BaristaLayout.KnockBar, new Vector3(size.x + 0.01f, 0.024f, 0.028f), _accent);
        }

        public void PourOverStand(Transform v, BarStation station)
        {
            Ensure(station);
            Vector3 scale = BaristaLayout.ScaleTop;
            Vector3 size = BaristaLayout.ScaleSize;
            Box(v, "電子秤", new Vector3(scale.x, scale.y - size.y / 2f, scale.z), size, _dark);
            // 手沖架：兩根柱子＋一片板，板上放濾杯
            float armY = BaristaLayout.DripperBedY - 0.012f;
            foreach (float side in new[] { -1f, 1f })
                Box(v, "手沖架的柱子", new Vector3(scale.x + side * 0.105f, armY / 2f, scale.z + 0.075f), new Vector3(0.014f, armY, 0.014f), _wood);
            Box(v, "手沖架的板", new Vector3(scale.x, armY, scale.z + 0.04f), new Vector3(0.23f, 0.012f, 0.10f), _wood);
            Vector3 c = BaristaLayout.DripperCentre;
            float rimHeight = BaristaLayout.DripperRimY - BaristaLayout.DripperBedY;
            Cyl(v, "濾杯", new Vector3(c.x, c.y + rimHeight / 2f - 0.004f, c.z), BaristaLayout.DripperRimRadius, rimHeight + 0.008f, _ceramic);
            Vector3 kettle = BaristaLayout.KettleHome;
            Cyl(v, "壺座", new Vector3(kettle.x, 0.006f, kettle.z), 0.08f, 0.012f, _dark);
        }

        public void ServingMat(Transform v, BarStation station)
        {
            Ensure(station);
            Vector3 s = BaristaLayout.ServingSpot;
            Cyl(v, "杯墊", new Vector3(s.x, 0.002f, s.z), 0.055f, 0.004f, _wood);
        }

        // ---- 會動的零件 ----

        public void StradaPaddle(Transform v, BarStation station)
        {
            Ensure(station);
            Vector3 handle = BaristaLayout.PaddleHandleAtZero;
            Box(v, "撥桿", handle / 2f, new Vector3(handle.x, 0.012f, 0.022f), _dark);
            Cyl(v, "握把", handle, 0.016f, 0.03f, _wood);
        }

        public void LevaLever(Transform v, BarStation station)
        {
            Ensure(station);
            Vector3 handle = BaristaLayout.LeverHandleAtZero;
            Quaternion along = Quaternion.FromToRotation(Vector3.up, handle.normalized);
            Box(v, "拉霸", handle / 2f, new Vector3(0.018f, handle.magnitude, 0.018f), _steel).transform.localRotation = along;
            Cyl(v, "握把", handle, 0.02f, 0.09f, _wood).transform.localRotation = along;
        }

        public void Ek43Dial(Transform v, BarStation station)
        {
            Ensure(station);
            // 盤面朝 −Z：圓柱的軸轉到 Z
            Quaternion facing = Quaternion.Euler(90f, 0f, 0f);
            Cyl(v, "刻度盤", new Vector3(0f, 0f, 0.006f), BaristaLayout.Ek43DialRadius, 0.016f, _steel).transform.localRotation = facing;
            Box(v, "指標", new Vector3(0f, BaristaLayout.Ek43DialRadius * 0.6f, -0.004f), new Vector3(0.012f, BaristaLayout.Ek43DialRadius * 0.6f, 0.006f), _accent);
        }

        public void Ek43Switch(Transform v, BarStation station)
        {
            Ensure(station);
            Box(v, "開關", Vector3.zero, new Vector3(0.016f, 0.03f, 0.03f), _accent);
        }

        // ---- 工具 ----

        public Transform Portafilter(Transform v, BarStation station, out Renderer groundsRenderer)
        {
            Ensure(station);
            float r = BaristaLayout.BasketRadius, depth = BaristaLayout.BasketDepth;
            Cyl(v, "濾杯", new Vector3(0f, -depth / 2f - 0.002f, 0f), r + 0.006f, depth + 0.004f, _steel);
            Box(v, "出水口", new Vector3(0f, -depth - 0.016f, 0f), new Vector3(0.03f, 0.024f, 0.022f), _steel);
            Box(v, "握柄", new Vector3(0f, -depth / 2f, -(r + BaristaLayout.HandleLength / 2f)), new Vector3(0.028f, 0.026f, BaristaLayout.HandleLength), _dark);
            Transform pivot = Pivot(v, "粉", new Vector3(0f, -depth, 0f));
            groundsRenderer = Cyl(pivot, "粉的外觀", new Vector3(0f, 0.5f, 0f), r - 0.002f, 1f, _coffee).GetComponent<Renderer>();
            return pivot;
        }

        public void Tamper(Transform v, BarStation station)
        {
            Ensure(station);
            Cyl(v, "底座", new Vector3(0f, 0.008f, 0f), BaristaLayout.TamperRadius, 0.016f, _steel);
            Cyl(v, "握柄", new Vector3(0f, 0.055f, 0f), 0.017f, 0.08f, _wood);
        }

        public Transform EspressoCup(Transform v, BarStation station)
        {
            Ensure(station);
            return CupLike(v, BaristaLayout.CupRadius, BaristaLayout.CupHeight, _ceramic, _coffee);
        }

        public Transform Mug(Transform v, BarStation station)
        {
            Ensure(station);
            return CupLike(v, BaristaLayout.MugRadius, BaristaLayout.MugHeight, _ceramic, _coffee);
        }

        public Transform Server(Transform v, BarStation station)
        {
            Ensure(station);
            return CupLike(v, BaristaLayout.ServerRadius, BaristaLayout.ServerHeight, _water, _coffee);
        }

        public Transform BeanCup(Transform v, BarStation station)
        {
            Ensure(station);
            return CupLike(v, BaristaLayout.BeanCupRadius, BaristaLayout.BeanCupHeight, _steel, _bean);
        }

        public Transform CatchCup(Transform v, BarStation station)
        {
            Ensure(station);
            return CupLike(v, BaristaLayout.CatchCupRadius, BaristaLayout.CatchCupHeight, _steel, _coffee);
        }

        /// <summary>
        /// 方塊版的杯子不是空心的：杯身是下半截的實心圓柱，裡面的東西用比杯身寬一點點的圓柱表示，從杯身的頂端往上長。
        /// </summary>
        Transform CupLike(Transform v, float radius, float height, Material body, Material content)
        {
            float wall = height * 0.12f;
            Cyl(v, "杯身", new Vector3(0f, height / 2f, 0f), radius, height, body);
            Transform pivot = Pivot(v, "裡面的東西", new Vector3(0f, wall, 0f));
            Cyl(pivot, "外觀", new Vector3(0f, 0.5f, 0f), radius + 0.0015f, 1f, content);
            return pivot;
        }

        public Transform Kettle(Transform v, BarStation station)
        {
            Ensure(station);
            Cyl(v, "壺身", new Vector3(0f, 0.065f, 0f), 0.06f, 0.13f, _steel);
            Vector3 tip = BaristaLayout.KettleSpoutTip;
            Vector3 root = new Vector3(0f, 0.04f, 0.055f);
            GameObject spout = Box(v, "壺嘴", (root + tip) / 2f, new Vector3(0.012f, 0.012f, (tip - root).magnitude), _steel);
            spout.transform.localRotation = Quaternion.LookRotation((tip - root).normalized, Vector3.up);
            Box(v, "握把", new Vector3(0f, 0.075f, -0.085f), new Vector3(0.018f, 0.10f, 0.022f), _dark);
            Transform stream = Pivot(v, "水柱", tip);
            Cyl(stream, "外觀", new Vector3(0f, -0.5f, 0f), 0.003f, 1f, _water);
            return stream;
        }

        public Transform DripperBed(Transform v, BarStation station)
        {
            Ensure(station);
            Transform pivot = Pivot(v, "粉床", Vector3.zero);
            Cyl(pivot, "外觀", new Vector3(0f, 0.5f, 0f), BaristaLayout.DripperBedRadius, 1f, _coffee);
            return pivot;
        }

        public void GroupStream(Transform v, BarStation station)
        {
            Ensure(station);
            float length = BaristaLayout.SpoutY - BaristaLayout.TrayY;
            Cyl(v, "水柱", new Vector3(0f, -length / 2f, 0f), 0.0035f, length, _coffee);
        }

        // ---- 小零件 ----

        static Transform Pivot(Transform parent, string name, Vector3 position)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            return go.transform;
        }

        static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = CarMeshes.Cube;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        /// <summary>直立的圓柱（軸沿著 Y）。</summary>
        static GameObject Cyl(Transform parent, string name, Vector3 center, float radius, float height, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = new Vector3(radius * 2f, height / 2f, radius * 2f);
            go.AddComponent<MeshFilter>().sharedMesh = CarMeshes.Cylinder;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        static Material Lit(BarStation station, string name, Color color, float smoothness, float metallic)
        {
            var material = new Material(CarMeshes.DefaultMaterial) { name = name };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            return station.Own(material);
        }
    }
}
