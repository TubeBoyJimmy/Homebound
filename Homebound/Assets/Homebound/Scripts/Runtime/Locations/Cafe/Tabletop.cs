using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 桌上一件東西在桌面上佔的形狀（從上面看）：圓（杯子、盤子、玻璃杯）、長方形（書、手機、筆電）、
    /// 或膠囊形（兩端半圓、沿著零件的 x 軸；橢圓盤用它近似：整個包住橢圓，角落又不像長方形多出那麼多）。
    /// 長方形用零件自己的座標（<see cref="Center"/> 是相對於零件原點的偏移），擺上桌時跟著零件一起轉。
    /// </summary>
    public readonly struct TabletopShape
    {
        public readonly bool IsCircle;
        public readonly bool IsCapsule;
        /// <summary>圓的半徑；膠囊形兩端半圓的半徑。</summary>
        public readonly float Radius;
        /// <summary>膠囊形中間那一段的一半長（沿著 x）。</summary>
        public readonly float HalfLength;
        /// <summary>形狀的中心相對於零件原點的偏移（x, z）。</summary>
        public readonly Vector2 Center;
        /// <summary>長方形的半寬（x）、半深（z）。</summary>
        public readonly Vector2 Half;

        TabletopShape(bool circle, bool capsule, float radius, float halfLength, Vector2 center, Vector2 half)
        {
            IsCircle = circle;
            IsCapsule = capsule;
            Radius = radius;
            HalfLength = halfLength;
            Center = center;
            Half = half;
        }

        public static TabletopShape Circle(float radius) => new TabletopShape(true, false, radius, 0f, Vector2.zero, Vector2.zero);
        public static TabletopShape Rect(Vector2 center, Vector2 half) => new TabletopShape(false, false, 0f, 0f, center, half);
        public static TabletopShape Capsule(Vector2 center, float halfLength, float radius) => new TabletopShape(false, true, radius, halfLength, center, Vector2.zero);

        /// <summary>外接圓的半徑（粗略的距離檢查用）。</summary>
        public float Reach => IsCircle ? Radius : IsCapsule ? Center.magnitude + HalfLength + Radius : Center.magnitude + Half.magnitude;

        /// <summary>膠囊形拆成幾個圓（重疊的檢查用；間距很小，圓和圓之間的邊緣只少不到 1 公釐）。</summary>
        public const int CapsuleSamples = 5;
    }

    /// <summary>
    /// 一件桌上的東西的「零件」：照材質分槽的網格（例如杯子在白瓷那一槽、咖啡的液面在調色盤那一槽），原點在底部中心（放在桌面上的那一點）。
    /// 座標：+Z 是離開用的人的方向（往桌子中間），+X 是用的人的右手邊，y = 0 是放它的那個平面。
    /// 地點建好時做一次；擺的時候只是照位置、朝向複製進合併的網格（<see cref="TabletopLayer.Add"/>），不會多出網格。
    /// </summary>
    public sealed class TabletopPiece
    {
        readonly RestaurantMeshKit[] _slots;

        public string Name { get; }
        public TabletopShape Shape { get; private set; }
        /// <summary>零件自己的範圍（原點在底部中心）。</summary>
        public Bounds Bounds { get; private set; }
        /// <summary>底部真的貼著平面的那一圈的半徑（盤子是圈足；放在餐墊上時看這一圈在不在餐墊裡）。</summary>
        public float FootRadius { get; private set; }
        public int SlotCount => _slots.Length;

        public TabletopPiece(string name, int slotCount)
        {
            Name = name;
            _slots = new RestaurantMeshKit[slotCount];
        }

        /// <summary>這一槽的網格（第一次用時建立）。</summary>
        public RestaurantMeshKit this[int slot] => _slots[slot] ?? (_slots[slot] = new RestaurantMeshKit());

        /// <summary>這一槽的網格；沒有用到這一槽時是 null。</summary>
        public RestaurantMeshKit Slot(int slot) => _slots[slot];

        public int TriangleCount
        {
            get
            {
                int count = 0;
                foreach (RestaurantMeshKit k in _slots)
                    if (k != null) count += k.TriangleCount;
                return count;
            }
        }

        /// <summary>
        /// 做完之後呼叫：算範圍和佔地。round = true 時佔地是圓（半徑 = 離原點最遠的頂點）；否則是範圍的長方形。
        /// footRadius 是底部貼地的那一圈（沒給就用佔地的大小）。shapeSlot ≥ 0 時佔地只看那一槽（主菜只看盤子：
        /// 靠在盤緣、翹在半空的刀叉柄不算佔地）；範圍（高度）照樣看全部。
        /// </summary>
        public TabletopPiece Finish(bool round, float footRadius = -1f, int shapeSlot = -1, bool capsule = false)
        {
            Bounds b = default, shapeBounds = default;
            bool any = false, anyShape = false;
            float radius = 0f;
            for (int s = 0; s < _slots.Length; s++)
            {
                RestaurantMeshKit k = _slots[s];
                if (k == null || k.VertexCount == 0) continue;
                Bounds kb = k.ComputeBounds();
                if (any) b.Encapsulate(kb);
                else b = kb;
                any = true;
                if (shapeSlot >= 0 && s != shapeSlot) continue;
                if (anyShape) shapeBounds.Encapsulate(kb);
                else shapeBounds = kb;
                anyShape = true;
                radius = Mathf.Max(radius, k.HorizontalRadius());
            }
            Bounds = b;
            var center = new Vector2(shapeBounds.center.x, shapeBounds.center.z);
            if (capsule)
            {
                // 長的那一邊必須是 x（橢圓盤、焗烤盤都是橫放）
                float r = Mathf.Min(shapeBounds.extents.x, shapeBounds.extents.z);
                Shape = TabletopShape.Capsule(center, Mathf.Max(0f, shapeBounds.extents.x - r), r);
            }
            else Shape = round ? TabletopShape.Circle(radius) : TabletopShape.Rect(center, new Vector2(shapeBounds.extents.x, shapeBounds.extents.z));
            FootRadius = footRadius > 0f ? footRadius : (round ? radius : Mathf.Min(shapeBounds.extents.x, shapeBounds.extents.z));
            return this;
        }
    }

    /// <summary>擺在桌上的一件東西（給測試、除錯看的紀錄）。</summary>
    public readonly struct TabletopItem
    {
        /// <summary>零件的名字（例如「熱咖啡（半杯）」）。</summary>
        public readonly string Kind;
        /// <summary>哪一張桌子、哪一個座位（地點的 Spec 裡的索引；不屬於任何座位是 −1）。</summary>
        public readonly int Table;
        public readonly int Seat;
        /// <summary>底部中心（世界座標）。</summary>
        public readonly Vector3 Position;
        public readonly Quaternion Rotation;
        public readonly TabletopShape Shape;
        /// <summary>它放在哪個高度的平面上（桌面，或餐墊的上面）。</summary>
        public readonly float SupportY;
        /// <summary>它最低的地方（世界座標的 y）。</summary>
        public readonly float BottomY;
        /// <summary>它最高的地方。</summary>
        public readonly float TopY;

        public TabletopItem(string kind, int table, int seat, Vector3 position, Quaternion rotation, TabletopShape shape, float supportY, float bottomY, float topY)
        {
            Kind = kind;
            Table = table;
            Seat = seat;
            Position = position;
            Rotation = rotation;
            Shape = shape;
            SupportY = supportY;
            BottomY = bottomY;
            TopY = topY;
        }

        /// <summary>佔地的中心（世界座標的 x, z）。</summary>
        public Vector2 FlatCenter
        {
            get
            {
                Vector3 c = Position + Rotation * new Vector3(Shape.Center.x, 0f, Shape.Center.y);
                return new Vector2(c.x, c.z);
            }
        }

        /// <summary>長方形佔地的兩個軸（世界座標的 x, z）。</summary>
        public Vector2 AxisX => Flat(Rotation * Vector3.right);
        public Vector2 AxisZ => Flat(Rotation * Vector3.forward);

        static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z).normalized;

        /// <summary>兩件東西的佔地有沒有重疊（gap：要留的空隙）。</summary>
        public bool Overlaps(TabletopItem other, float gap = 0f)
        {
            return TabletopSpace.Overlap(FlatCenter, Shape, AxisX, AxisZ, other.FlatCenter, other.Shape, other.AxisX, other.AxisZ, gap);
        }

        /// <summary>佔地整個在這個長方形（世界座標的 x, z 範圍）裡面。</summary>
        public bool Inside(Rect area)
        {
            return TabletopSpace.InsideRect(FlatCenter, Shape, AxisX, AxisZ, area);
        }

        public override string ToString() => $"{Kind} 桌{Table} 座{Seat} {Position:F3}";
    }

    /// <summary>
    /// 一張桌子的桌面上「還有哪裡空著」：桌面的範圍、桌上本來就有的東西（糖罐、水杯、花瓶）和已經擺好的東西。
    /// 擺一件東西之前先問 <see cref="Fits"/>：不能超出桌緣、不能和別的東西重疊。
    /// </summary>
    public sealed class TabletopSpace
    {
        struct Occupant
        {
            public Vector2 Center;
            public TabletopShape Shape;
            public Vector2 AxisX;
            public Vector2 AxisZ;
        }

        readonly List<Occupant> _occupants = new List<Occupant>();

        /// <summary>桌面（世界座標的 x, z 範圍）。</summary>
        public Rect Top { get; }
        /// <summary>東西離桌緣至少多遠。</summary>
        public float EdgeMargin { get; }

        public TabletopSpace(Rect top, float edgeMargin)
        {
            Top = top;
            EdgeMargin = edgeMargin;
        }

        /// <summary>桌上本來就有的東西（不是這裡擺的）：圓。</summary>
        public void AddObstacle(Vector3 center, float radius)
        {
            _occupants.Add(new Occupant { Center = new Vector2(center.x, center.z), Shape = TabletopShape.Circle(radius), AxisX = Vector2.right, AxisZ = Vector2.up });
        }

        /// <summary>桌上本來就有的東西：長方形（axisX 是它的寬那一邊的方向）。</summary>
        public void AddObstacle(Vector3 center, Vector2 half, Vector3 axisX)
        {
            var ax = new Vector2(axisX.x, axisX.z).normalized;
            _occupants.Add(new Occupant { Center = new Vector2(center.x, center.z), Shape = TabletopShape.Rect(Vector2.zero, half), AxisX = ax, AxisZ = new Vector2(-ax.y, ax.x) });
        }

        /// <summary>這件東西（零件原點在 position、朝向 rotation）放得下嗎：在桌面裡、和誰都不重疊（至少留 gap）。</summary>
        public bool Fits(Vector3 position, Quaternion rotation, TabletopShape shape, float gap)
        {
            Occupant o = Make(position, rotation, shape);
            Rect inner = Rect.MinMaxRect(Top.xMin + EdgeMargin, Top.yMin + EdgeMargin, Top.xMax - EdgeMargin, Top.yMax - EdgeMargin);
            if (!InsideRect(o.Center, shape, o.AxisX, o.AxisZ, inner)) return false;
            foreach (Occupant other in _occupants)
                if (Overlap(o.Center, o.Shape, o.AxisX, o.AxisZ, other.Center, other.Shape, other.AxisX, other.AxisZ, gap)) return false;
            return true;
        }

        public void Occupy(Vector3 position, Quaternion rotation, TabletopShape shape)
        {
            _occupants.Add(Make(position, rotation, shape));
        }

        static Occupant Make(Vector3 position, Quaternion rotation, TabletopShape shape)
        {
            Vector3 c = position + rotation * new Vector3(shape.Center.x, 0f, shape.Center.y);
            Vector3 ax = rotation * Vector3.right;
            Vector3 az = rotation * Vector3.forward;
            return new Occupant
            {
                Center = new Vector2(c.x, c.z),
                Shape = shape,
                AxisX = new Vector2(ax.x, ax.z).normalized,
                AxisZ = new Vector2(az.x, az.z).normalized,
            };
        }

        // ---- 平面上的形狀檢查（圓、旋轉過的長方形） ----

        public static bool InsideRect(Vector2 center, TabletopShape shape, Vector2 axisX, Vector2 axisZ, Rect area)
        {
            if (shape.IsCapsule)
            {
                TabletopShape end = TabletopShape.Circle(shape.Radius);
                return InsideRect(center - axisX * shape.HalfLength, end, axisX, axisZ, area) && InsideRect(center + axisX * shape.HalfLength, end, axisX, axisZ, area);
            }
            if (shape.IsCircle)
                return center.x - shape.Radius >= area.xMin && center.x + shape.Radius <= area.xMax &&
                       center.y - shape.Radius >= area.yMin && center.y + shape.Radius <= area.yMax;
            foreach (float sx in new[] { -1f, 1f })
            {
                foreach (float sz in new[] { -1f, 1f })
                {
                    Vector2 corner = center + axisX * (sx * shape.Half.x) + axisZ * (sz * shape.Half.y);
                    if (!area.Contains(corner)) return false;
                }
            }
            return true;
        }

        public static bool Overlap(Vector2 ca, TabletopShape a, Vector2 axA, Vector2 azA, Vector2 cb, TabletopShape b, Vector2 axB, Vector2 azB, float gap)
        {
            // 膠囊形：拆成沿著軸的幾個圓
            if (a.IsCapsule || b.IsCapsule)
            {
                bool swap = !a.IsCapsule;
                Vector2 c1 = swap ? cb : ca, ax1 = swap ? axB : axA;
                TabletopShape s1 = swap ? b : a;
                TabletopShape end = TabletopShape.Circle(s1.Radius);
                for (int i = 0; i < TabletopShape.CapsuleSamples; i++)
                {
                    float t = TabletopShape.CapsuleSamples == 1 ? 0f : -1f + 2f * i / (TabletopShape.CapsuleSamples - 1);
                    Vector2 c = c1 + ax1 * (t * s1.HalfLength);
                    bool hit = swap ? Overlap(ca, a, axA, azA, c, end, axB, azB, gap) : Overlap(c, end, axA, azA, cb, b, axB, azB, gap);
                    if (hit) return true;
                }
                return false;
            }
            if (a.IsCircle && b.IsCircle) return (ca - cb).magnitude < a.Radius + b.Radius + gap;
            if (a.IsCircle) return CircleRect(ca, a.Radius + gap, cb, b.Half, axB, azB);
            if (b.IsCircle) return CircleRect(cb, b.Radius + gap, ca, a.Half, axA, azA);
            // 兩個長方形：分離軸（四個軸上的投影都要重疊才算重疊）
            foreach (Vector2 axis in new[] { axA, azA, axB, azB })
            {
                float pa = Project(a.Half, axA, azA, axis);
                float pb = Project(b.Half, axB, azB, axis);
                float distance = Mathf.Abs(Vector2.Dot(cb - ca, axis));
                if (distance >= pa + pb + gap) return false;
            }
            return true;
        }

        static float Project(Vector2 half, Vector2 ax, Vector2 az, Vector2 axis)
        {
            return half.x * Mathf.Abs(Vector2.Dot(ax, axis)) + half.y * Mathf.Abs(Vector2.Dot(az, axis));
        }

        static bool CircleRect(Vector2 circle, float radius, Vector2 center, Vector2 half, Vector2 ax, Vector2 az)
        {
            Vector2 d = circle - center;
            float lx = Mathf.Clamp(Vector2.Dot(d, ax), -half.x, half.x);
            float lz = Mathf.Clamp(Vector2.Dot(d, az), -half.y, half.y);
            Vector2 closest = center + ax * lx + az * lz;
            return (circle - closest).magnitude < radius;
        }
    }

    /// <summary>
    /// 一個地點的桌上的東西：照材質分槽，每一槽一個網格、一個 Renderer（Draw Call 就是槽的數量）。
    /// 重排時把各槽清空、重新填，寫回同一個 Mesh：網格、材質、Renderer 的數量一直不變。
    /// 沒有碰撞體（不擋準心）、不投影子（小東西的影子幾乎看不到，省下影子貼圖的 Draw Call；畫面上靠 SSAO 貼地）。
    /// 網格登記給地點的 <see cref="ApartmentOwnedAssets"/>，地點刪掉時一起釋放。
    /// </summary>
    public sealed class TabletopLayer
    {
        readonly RestaurantMeshKit[] _buffers;
        readonly Mesh[] _meshes;
        readonly MeshRenderer[] _renderers;

        public Transform Root { get; }
        public IReadOnlyList<MeshRenderer> Renderers => _renderers;
        public IReadOnlyList<Mesh> Meshes => _meshes;
        public int SlotCount => _buffers.Length;

        public TabletopLayer(Transform parent, string name, IReadOnlyList<Material> materials, ApartmentOwnedAssets owned)
        {
            Root = ApartmentParts.Group(parent, name);
            int n = materials.Count;
            _buffers = new RestaurantMeshKit[n];
            _meshes = new Mesh[n];
            _renderers = new MeshRenderer[n];
            for (int i = 0; i < n; i++)
            {
                _buffers[i] = new RestaurantMeshKit();
                var mesh = new Mesh { name = name + "_" + materials[i].name };
                mesh.MarkDynamic();
                _meshes[i] = owned != null ? owned.Add(mesh) : mesh;
                var go = new GameObject(materials[i].name);
                go.transform.SetParent(Root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = materials[i];
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.enabled = false;
                _renderers[i] = renderer;
            }
        }

        public void Clear()
        {
            foreach (RestaurantMeshKit b in _buffers) b.Clear();
        }

        /// <summary>把零件照位置、朝向加進來（還沒寫進網格，最後呼叫 <see cref="Apply"/>）。</summary>
        public void Add(TabletopPiece piece, Vector3 position, Quaternion rotation)
        {
            if (piece == null) return;
            int n = Mathf.Min(piece.SlotCount, _buffers.Length);
            for (int s = 0; s < n; s++)
            {
                RestaurantMeshKit k = piece.Slot(s);
                if (k != null && k.VertexCount > 0) _buffers[s].Append(k, position, rotation);
            }
        }

        /// <summary>寫進網格；沒有東西的那一槽把 Renderer 關掉（不畫）。</summary>
        public void Apply()
        {
            for (int s = 0; s < _buffers.Length; s++)
            {
                _buffers[s].WriteTo(_meshes[s]);
                _renderers[s].enabled = _buffers[s].VertexCount > 0;
            }
        }

        /// <summary>現在畫出來的三角形數。</summary>
        public int TriangleCount
        {
            get
            {
                int count = 0;
                foreach (RestaurantMeshKit b in _buffers) count += b.TriangleCount;
                return count;
            }
        }
    }
}
