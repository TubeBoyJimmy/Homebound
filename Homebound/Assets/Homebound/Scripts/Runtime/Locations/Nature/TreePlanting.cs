using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 一個地點種樹的工具（共用）：樹、灌木、樹籬、落葉都加進同一組合併網格——葉叢一個材質、樹皮一個材質，照 <see cref="TreeSpec.ChunkSize"/>
    /// 的區塊分（同一個區塊、同一個材質一個網格，不是每棵樹一個 Draw Call）。最後 <see cref="Flush"/> 一次變成物件。
    /// <list type="bullet">
    /// <item>每棵樹的數字（碰撞體的位置和大小、三角形、卡片數）記在 <see cref="Trees"/>；碰撞體由地點自己放（照地點原本的做法，只有樹幹擋路）。</item>
    /// <item>minHeight(位置)：那個水平位置上枝葉最低的高度（可走範圍上方 2.5 公尺、水面上方……），見 <see cref="WalkableFloor"/>。</item>
    /// <item>產生的網格加進 generated（地點刪掉時一起刪）；地點掛一個 <see cref="TreeWindClock"/>（風的時間）。</item>
    /// </list>
    /// </summary>
    public sealed class TreePlanting
    {
        public const string LeavesPrefix = "TreeLeaves";
        public const string BarkPrefix = "TreeBark";

        public readonly TreeMaterials Materials;
        public readonly List<TreeResult> Trees = new List<TreeResult>();
        public System.Func<Vector3, float> MinHeight;
        public int ShrubCards;
        public int HedgeCards;
        public int LitterCards;

        readonly Dictionary<(bool leaves, int x, int z), TreeMesh> _chunks = new Dictionary<(bool, int, int), TreeMesh>();
        readonly List<(bool leaves, int x, int z)> _order = new List<(bool, int, int)>();
        readonly float _chunkSize;
        readonly Vector3 _chunkOffset;

        public TreePlanting(TreeMaterials materials, System.Func<Vector3, float> minHeight = null, float chunkSize = TreeSpec.ChunkSize, Vector3 chunkOffset = default)
        {
            Materials = materials;
            MinHeight = minHeight;
            _chunkSize = chunkSize;
            _chunkOffset = chunkOffset;
        }

        TreeMesh Chunk(bool leaves, Vector3 at)
        {
            Vector3 p = at + _chunkOffset;
            var key = (leaves, Mathf.FloorToInt(p.x / _chunkSize), Mathf.FloorToInt(p.z / _chunkSize));
            if (!_chunks.TryGetValue(key, out TreeMesh mesh))
            {
                mesh = new TreeMesh();
                _chunks.Add(key, mesh);
                _order.Add(key);
            }
            return mesh;
        }

        public TreeMesh LeavesAt(Vector3 at) => Chunk(true, at);
        public TreeMesh BarkAt(Vector3 at) => Chunk(false, at);

        /// <summary>種一棵樹（回傳它的數字）。</summary>
        public TreeResult Tree(TreeRequest request)
        {
            TreeResult result = TreeBuilder.Grow(request, BarkAt(request.Position), LeavesAt(request.Position), MinHeight);
            Trees.Add(result);
            return result;
        }

        /// <summary>
        /// 灌木、樹籬這種矮的東西的高度限制（null 時用 <see cref="MinHeight"/>）：通常只要「葉子不伸進可走範圍」就好（<see cref="WalkableIntrusion"/>），
        /// 不用像樹冠一樣抬到 2.5 公尺。
        /// </summary>
        public System.Func<Vector3, float> LowFloor;

        public void Shrub(Vector3 at, float radius, float height, int seed, ShrubLook? look = null)
        {
            ShrubCards += NatureShrubs.Shrub(BarkAt(at), LeavesAt(at), at, radius, height, seed, look ?? ShrubLook.Azalea, LowFloor ?? MinHeight);
        }

        public void Hedge(float x0, float x1, float y0, float y1, float z0, float z1, int seed, int faces = 0xF, float spacing = 0.32f, ShrubLook? look = null)
        {
            var at = new Vector3((x0 + x1) / 2f, y0, (z0 + z1) / 2f);
            HedgeCards += NatureShrubs.Hedge(BarkAt(at), LeavesAt(at), x0, x1, y0, y1, z0, z1, seed, look ?? ShrubLook.Hedge, faces, spacing, LowFloor ?? MinHeight);
        }

        public void Litter(Vector3 center, float radius, int count, int seed, System.Func<Vector3, float> groundY, System.Func<Vector3, bool> allowed, ShrubLook? look = null)
        {
            LitterCards += NatureShrubs.Litter(LeavesAt(center), center, radius, count, seed, look ?? ShrubLook.Litter, groundY, allowed);
        }

        /// <summary>全部的三角形（還沒 Flush 前）。</summary>
        public int TriangleCount
        {
            get
            {
                int sum = 0;
                foreach (TreeMesh mesh in _chunks.Values) sum += mesh.TriangleCount;
                return sum;
            }
        }

        /// <summary>
        /// 把合併網格變成物件（放在 parent 底下），網格加進 generated。會投影子；風在頂點著色器裡，每幀都要畫移動向量（物件本身不動也畫）。
        /// parent 的地點掛一個 <see cref="TreeWindClock"/>。回傳建出來的 Renderer。
        /// </summary>
        public List<MeshRenderer> Flush(Transform parent, List<Object> generated)
        {
            var renderers = new List<MeshRenderer>();
            foreach (var key in _order)
            {
                TreeMesh builder = _chunks[key];
                if (builder.VertexCount == 0) continue;
                string name = $"{(key.leaves ? LeavesPrefix : BarkPrefix)} ({key.x},{key.z})";
                Mesh mesh = builder.Build(name);
                generated?.Add(mesh);
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = key.leaves ? Materials.Leaves : Materials.Bark;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
                renderers.Add(renderer);
            }
            _chunks.Clear();
            _order.Clear();
            if (parent != null && parent.GetComponentInParent<TreeWindClock>() == null) parent.gameObject.AddComponent<TreeWindClock>();
            return renderers;
        }

        /// <summary>矮的植物（灌木、樹籬）的限制：伸進可走範圍（往外 2 公分）的葉子不放，其他地方不限制。</summary>
        public static System.Func<Vector3, float> WalkableIntrusion(IWalkableArea walkable)
        {
            System.Func<Vector3, bool> inside = WalkableLookup.For(walkable, 0.02f);
            return p => inside(p) ? float.PositiveInfinity : float.NegativeInfinity;
        }

        /// <summary>
        /// 可走範圍上方的高度限制：水平位置在可走範圍裡（往外 <see cref="TreeSpec.WalkableMargin"/>）時，枝葉要在
        /// <see cref="TreeSpec.HeadroomOverWalkable"/> 以上；其他地方交給 otherwise（null 時不限制）。
        /// </summary>
        public static System.Func<Vector3, float> WalkableFloor(IWalkableArea walkable, System.Func<Vector3, float> otherwise = null)
        {
            System.Func<Vector3, bool> inside = WalkableLookup.For(walkable, TreeSpec.WalkableMargin);
            return p =>
            {
                if (inside(p)) return TreeSpec.HeadroomOverWalkable;
                return otherwise != null ? otherwise(p) : float.NegativeInfinity;
            };
        }
    }
}
