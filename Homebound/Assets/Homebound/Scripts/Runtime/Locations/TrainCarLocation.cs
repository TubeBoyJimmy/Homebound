using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Homebound.Runtime.Locations
{
    /// <summary>車廂的可走範圍：沿用 <see cref="TrainCarSpec"/> 原本的規則（走道加門區，車廂中心在原點）。</summary>
    public sealed class TrainCarWalkableArea : IWalkableArea
    {
        public static readonly TrainCarWalkableArea Instance = new TrainCarWalkableArea();

        public Vector3 Clamp(Vector3 position) => TrainCarSpec.ClampToWalkable(position);

        public Vector3 Clamp(Vector3 from, Vector3 to) => TrainCarSpec.ClampToWalkable(from, to);

        public bool Contains(Vector3 position, float tolerance = 1e-4f) => TrainCarSpec.IsWalkable(position, tolerance);
    }

    /// <summary>
    /// 營運中的車廂當成一個地點：用 <see cref="TrainCarBuilder"/> 建出車廂，設定可走範圍和出生點。
    /// 出生點：<c>start</c> 在車廂中央、面向 +Z；<c>heroine_default</c> 是女主角的暫定位置（前方 2 公尺、走道偏右）。
    /// 乘客站的位置（<see cref="PassengerSpot"/>）：每張長椅前面一排（扶吊環、面向座位），每道門兩側的角落（靠著擋板）。
    /// 坐的乘客直接用座位。
    /// </summary>
    public sealed class TrainCarLocation : LocationBuilder
    {
        public const string HeroineDefaultSpawnId = "heroine_default";

        /// <summary>站在長椅前（扶吊環）的乘客離車廂中線的距離：座位前緣（0.87 m）往走道約 0.35 m，留給坐著的人放腳。</summary>
        public const float StandRowX = 0.52f;
        /// <summary>站在長椅前的乘客之間的間距（公尺，肩寬約 0.45 m 再留一點）。</summary>
        public const float StandSpacing = 0.63f;
        /// <summary>門邊角落的乘客：離車廂中線的距離（門區可以走到 1.15 m），以及離門中心的距離（門區是門中心 ±0.6 m）。</summary>
        public const float DoorCornerX = 1.0f;
        public const float DoorCornerZ = 0.5f;

        /// <summary>女主角的暫定位置：玩家起點前方 2 公尺、走道偏右（再往右會踩進長椅）。</summary>
        public static readonly Vector3 HeroineDefaultSpot = new Vector3(0.35f, 0f, 2f);

        [SerializeField] int seed = 20261205;

        [Tooltip("停在機廠裡的同一節車廂（E5「末班車睡過頭」，Private、沒有乘客）")]
        [SerializeField] bool inDepot;

        public GameObject Car { get; private set; }
        public bool InDepot => inDepot;

        // 這節車廂執行時才產生的材質、貼圖、網格：地點刪掉時一起刪掉。
        // 不刪的話，每次換地點又回到車廂（F8、之後每天的通勤）都會多一份，記憶體一直漲。
        readonly List<Object> _runtimeAssets = new List<Object>();

        public void Configure(int carSeed, bool depot = false)
        {
            seed = carSeed;
            inDepot = depot;
        }

        public override void Build(LocationRoot root)
        {
            HashSet<Object> existing = LoadedAssets();
            Car = TrainCarBuilder.Build(Vector3.zero, seed, inDepot);
            Car.transform.SetParent(root.transform, true);
            CollectRuntimeAssets(Car, existing);
            // 機廠裡的光來自窗外的照明塔（CarLighting），不用營運中那盞補光
            if (!inDepot) CreateFillLight(root.transform);
            root.SetWalkable(TrainCarWalkableArea.Instance);
            root.CameraBackground = inDepot ? CarLighting.DepotSky : CarLighting.NightSky;
            root.AddSpawn(LocationRoot.DefaultSpawnId, Vector3.zero, 0f);
            // 面向車廂中央的玩家起點（VRM 預設面向 +Z）
            root.AddSpawn(HeroineDefaultSpawnId, HeroineDefaultSpot, 180f);
            // 機廠車廂是 Private：只有兩人，沒有乘客的位置（R18）
            if (!inDepot) AddPassengerSpots(root);
        }

        /// <summary>目前已經載入的材質、貼圖、網格（建車廂之前記一次，建完之後多出來的就是這節車廂自己產生的）。</summary>
        static HashSet<Object> LoadedAssets()
        {
            var set = new HashSet<Object>();
            foreach (Material m in Resources.FindObjectsOfTypeAll<Material>()) set.Add(m);
            foreach (Texture t in Resources.FindObjectsOfTypeAll<Texture>()) set.Add(t);
            foreach (Mesh m in Resources.FindObjectsOfTypeAll<Mesh>()) set.Add(m);
            foreach (VolumeProfile p in Resources.FindObjectsOfTypeAll<VolumeProfile>()) set.Add(p);
            return set;
        }

        /// <summary>
        /// 記下車廂底下、建車廂時才產生的材質、貼圖、網格（建之前不存在的）。
        /// 所有車廂共用的網格和材質（<see cref="CarMeshes"/>，第一次建車廂時產生）不算。
        /// （Unity 6000.6 不能再用 GetInstanceID 的正負號判斷是不是執行時產生的，所以改用「建之前有沒有」。）
        /// </summary>
        void CollectRuntimeAssets(GameObject car, HashSet<Object> existing)
        {
            var seen = new HashSet<Object>();
            void Add(Object o)
            {
                if (o == null || existing.Contains(o) || CarMeshes.IsShared(o) || !seen.Add(o)) return;
                _runtimeAssets.Add(o);
            }
            foreach (MeshFilter filter in car.GetComponentsInChildren<MeshFilter>(true)) Add(filter.sharedMesh);
            foreach (Renderer renderer in car.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material material in renderer.sharedMaterials)
                {
                    if (material == null) continue;
                    Add(material);
                    foreach (int id in material.GetTexturePropertyNameIDs()) Add(material.GetTexture(id));
                }
            }
            foreach (Volume volume in car.GetComponentsInChildren<Volume>(true)) Add(volume.sharedProfile);
        }

        void OnDestroy()
        {
            foreach (Object o in _runtimeAssets)
                if (o != null) Destroy(o);
            _runtimeAssets.Clear();
        }

        static void AddPassengerSpots(LocationRoot root)
        {
            foreach (int side in new[] { -1, 1 })
            {
                // 面向座位（右側的座位在 +X，所以面向 +X）
                float facingSeats = side > 0 ? 90f : 270f;
                foreach (TrainCarSpec.BenchLayout bench in TrainCarSpec.Benches)
                {
                    float usable = bench.Length - 0.7f;
                    int count = Mathf.Max(1, Mathf.FloorToInt(usable / StandSpacing) + 1);
                    float first = bench.CenterZ - (count - 1) * StandSpacing / 2f;
                    for (int i = 0; i < count; i++)
                        root.AddPassengerSpot(PassengerPose.Stand, new Vector3(side * StandRowX, 0f, first + i * StandSpacing), facingSeats);
                }
                // 門邊的角落：背靠擋板，面向車廂中央
                float facingAisle = side > 0 ? 270f : 90f;
                foreach (float door in TrainCarSpec.DoorCenters)
                {
                    root.AddPassengerSpot(PassengerPose.Stand, new Vector3(side * DoorCornerX, 0f, door - DoorCornerZ), facingAisle);
                    root.AddPassengerSpot(PassengerPose.Stand, new Vector3(side * DoorCornerX, 0f, door + DoorCornerZ), facingAisle);
                }
            }
        }

        /// <summary>低強度的方向光補光（M4 以前由 GameRoot 建）；車廂的主要照明是 TrainCarBuilder 的天花板燈。</summary>
        static void CreateFillLight(Transform parent)
        {
            var go = new GameObject("Fill Light");
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 0.3f;
        }
    }
}
