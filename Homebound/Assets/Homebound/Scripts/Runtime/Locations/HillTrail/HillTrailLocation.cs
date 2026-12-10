using System.Collections.Generic;
using UnityEngine;
using S = Homebound.Runtime.Locations.HillTrailSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 山上的步道（地點 hill_trail，Public，有背景人物）：城市邊緣的郊山、接近山頂的那一段。秋天、星期六下午三點多、晴天。
    /// 全部在執行時用程式產生，尺寸與配置見 <see cref="HillTrailSpec"/>：
    /// <list type="bullet">
    /// <item>植物（<see cref="HillTrailPlanting"/>）：秋天的雜木林、灌木、笹、芒草（樹冠和草會被風慢慢吹動）。</item>
    /// <item>地面（<see cref="HillTrailTerrain"/>）：稜線上的步道（踏實的土）、兩側往下的斜坡（落葉）、起點後面往下的圓木階梯；樹蔭裡的光斑。</item>
    /// <item>小家具（<see cref="HillTrailFurniture"/>）：讓她喘口氣的圓木長椅 trail_rest_seat、兩支只有圖案的路標、觀景台的長椅。</item>
    /// <item>涼亭（<see cref="HillTrailPavilion"/>）：兩張野外卓、吃便當的兩個座位、兩個放便當的位置、兩個打開的便當（一開始關著的群組）。</item>
    /// <item>觀景台（<see cref="HillTrailLookout"/>）：木造的平台、1.1 公尺的欄杆、沒有字的方位盤。</item>
    /// <item>遠景（<see cref="HillTrailPanorama"/>）：城市、高架的電車線和車站、慢慢開過去的電車、丘陵、一層一層的山、天空。</item>
    /// <item>光（<see cref="HillTrailLighting"/>）：太陽（唯一會投影子的燈）、環境光、霧、反射探針、後製、兩盞補光。</item>
    /// </list>
    /// 活動點（<see cref="ActivitySpot"/>，id 照 STORY-DATA 第 9 節）：trail（爬步道）、lookout（觀景台）、pavilion（涼亭吃便當）。
    /// 出生點：start、heroine_start（並肩）、heroine_trail、heroine_pavilion、heroine_lookout（活動點上她站的位置）。
    /// 內容規則：沒有任何文字、數字、標誌、品牌；沒有酒；沒有任何和兒童有關的東西；沒有人像、監視器、鏡子。
    /// <para>
    /// 自己的著色器（Homebound/Hill Nature、Homebound/Hill Sky）：prefab 上這個元件引用兩個範本材質（Content/Locations/HillTrail/*.mat），
    /// 定義檔 → prefab → 範本材質 → 著色器，建置出來的遊戲一定帶著它們。沒有範本時（測試直接建地點）用 Shader.Find（Editor 裡一定找得到）。
    /// </para>
    /// 建出來的貼圖、材質、網格在地點刪掉時一起刪掉；全域的設定（霧、環境光、太陽）還原成進來之前的樣子（<see cref="OnDestroy"/>）。
    /// </summary>
    public sealed class HillTrailLocation : LocationBuilder
    {
        public const string HillGroupName = "HillTrail";

        [SerializeField] int seed = 20261210;
        [Tooltip("自然物的著色器（Homebound/Hill Nature）的範本材質：prefab 引用它，建置出來的遊戲才一定帶著這個著色器")]
        [SerializeField] Material natureTemplate;
        [Tooltip("天空的著色器（Homebound/Hill Sky）的範本材質")]
        [SerializeField] Material skyTemplate;

        readonly List<Object> _generated = new List<Object>();
        HillTrailLighting.Snapshot _previous;

        public Material NatureTemplate => natureTemplate;
        public Material SkyTemplate => skyTemplate;
        /// <summary>上次 <see cref="Build"/> 花的時間（毫秒）。</summary>
        public float LastBuildMilliseconds { get; private set; }
        /// <summary>這個地點建立的即時燈光。</summary>
        public IReadOnlyList<Light> RealtimeLights { get; private set; } = new Light[0];
        /// <summary>這個地點自己產生的材質、貼圖、網格（測試用：地點刪掉之後都要不在）。</summary>
        public IReadOnlyList<Object> GeneratedAssets => _generated;
        /// <summary>風、光斑、遠景的電車的時間（測試、截圖用 <see cref="HillTrailWind.Advance"/> 指定時間）。</summary>
        public HillTrailWind Wind { get; private set; }
        /// <summary>兩個打開的便當（一開始關著的群組；<see cref="ShowBentos"/>）。</summary>
        public GameObject Bentos { get; private set; }
        public Transform BentoSpotHeroine { get; private set; }
        public Transform BentoSpotPlayer { get; private set; }

        /// <summary>設定兩個範本材質（建 prefab 的 Editor 腳本用）。</summary>
        public void SetTemplates(Material nature, Material sky)
        {
            natureTemplate = nature;
            skyTemplate = sky;
        }

        /// <summary>讓兩個打開的便當出現在桌上（或收起來）：流程在「涼亭吃便當」開始時打開。</summary>
        public void ShowBentos(bool show)
        {
            if (Bentos != null) Bentos.SetActive(show);
        }

        public override void Build(LocationRoot root)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            _previous = HillTrailLighting.Snapshot.Take();
            Transform hill = HillTrailContext.Group(root.transform, HillGroupName);
            HillTrailMaterials materials = HillTrailMaterials.Create(seed, _generated, new HillTrailMaterials.Templates { Nature = natureTemplate, Sky = skyTemplate });
            var c = new HillTrailContext(hill, materials, seed, _generated);
            RectWalkableArea walkable = S.CreateWalkable();

            List<(Vector3 center, float radius)> crowns = HillTrailPlanting.Build(c, walkable);
            HillTrailTerrain.Build(c, crowns);
            HillTrailFurniture.Build(c);
            HillTrailPavilion.Result pavilion = HillTrailPavilion.Build(c);
            HillTrailLookout.Build(c);
            List<Transform> trains = HillTrailPanorama.Build(c);
            c.FlushMeshes();
            HillTrailLighting.Build(c);
            RealtimeLights = c.RealtimeLights;
            Bentos = pavilion.Bentos;
            BentoSpotHeroine = pavilion.BentoSpotHeroine;
            BentoSpotPlayer = pavilion.BentoSpotPlayer;

            var train = hill.gameObject.AddComponent<HillTrailTrain>();
            train.SetTrains(trains);
            Wind = hill.gameObject.AddComponent<HillTrailWind>();
            Wind.SetTrain(train);
            Wind.Advance(HillTrailTrain.FirstStopTime);

            root.SetWalkable(walkable);
            root.CameraBackground = HillTrailLighting.HorizonHaze;
            root.AddSpawn(LocationRoot.DefaultSpawnId, S.StartSpot, S.StartYaw);
            root.AddSpawn(S.HeroineStartSpawnId, S.HeroineStartSpot, S.HeroineStartYaw);
            root.AddSpawn(S.HeroineTrailSpawnId, S.TrailHeroineStand, S.TrailYaw);
            root.AddSpawn(S.HeroinePavilionSpawnId, S.PavilionHeroineStand, S.PavilionHeroineStandYaw);
            root.AddSpawn(S.HeroineLookoutSpawnId, S.LookoutHeroineStand, S.LookoutYaw);
            foreach ((Vector3 position, float yaw, string _) in S.PassengerSpots)
                root.AddPassengerSpot(PassengerPose.Stand, position, yaw);
            BuildActivities(root.transform);

            // 反射探針最後才拍（要等所有東西都建好）
            HillTrailLighting.RenderProbe(c);
            LastBuildMilliseconds = (float)watch.Elapsed.TotalMilliseconds;

            _pavilionHeroineSeat = null;
            foreach (Homebound.Runtime.Interactables.SeatSpot seat in hill.GetComponentsInChildren<Homebound.Runtime.Interactables.SeatSpot>(true))
                if (seat.name == S.PavilionHeroineSeatName) _pavilionHeroineSeat = seat;
            _bentosFollowSeat = false;
        }

        Homebound.Runtime.Interactables.SeatSpot _pavilionHeroineSeat;
        bool _bentosFollowSeat;

        /// <summary>
        /// 她坐在涼亭的兩人桌時（就是「在涼亭吃便當」那件事：背景人物不會坐這個座位），兩個便當出現在桌上；她站起來就收掉。
        /// 流程不用知道便當的事。只在她坐下、站起來的那一刻動一次，所以別人直接呼叫 <see cref="ShowBentos"/> 不會被蓋掉。
        /// （2026-12-10 實機試玩：對話說「你打開帶來的便當」，桌上卻是空的。）
        /// </summary>
        void Update()
        {
            if (Bentos == null || _pavilionHeroineSeat == null) return;
            bool seated = _pavilionHeroineSeat.IsOccupied;
            if (seated == _bentosFollowSeat) return;
            _bentosFollowSeat = seated;
            ShowBentos(seated);
        }

        /// <summary>三個活動點（id、名稱照 STORY-DATA 第 9 節）。</summary>
        static void BuildActivities(Transform root)
        {
            ActivitySpot.Create(root, S.TrailActivityId, S.TrailActivityName, S.TrailPlayerStand, S.TrailYaw, S.TrailHeroineStand, S.TrailYaw,
                S.TrailLookTarget, S.TrailPhotoCamera);
            Vector3 lookoutTarget = S.RailwayPoint(S.StationAlong) + Vector3.up * 1f;
            ActivitySpot.Create(root, S.LookoutActivityId, S.LookoutActivityName, S.LookoutPlayerStand, S.LookoutYaw, S.LookoutHeroineStand, S.LookoutYaw,
                lookoutTarget, S.LookoutPhotoCamera);
            ActivitySpot pavilion = ActivitySpot.Create(root, S.PavilionActivityId, S.PavilionActivityName, S.PavilionPlayerStand, S.PavilionPlayerStandYaw,
                S.PavilionHeroineStand, S.PavilionHeroineStandYaw, S.PavilionLookTarget, S.PavilionPhotoCamera, S.PavilionPlayerSeatName, S.PavilionHeroineSeatName);
            // 涼亭是坐著的活動：拍照的鏡頭對著坐著的她的胸口（座位上方約 0.5 公尺），不是她站的位置
            Vector3 seatedChest = S.PavilionHeroineSeatCenter + Vector3.up * (S.SeatSurfaceHeight + 0.45f) - Vector3.right * 0.05f;
            Transform photo = pavilion.PhotoCamera;
            photo.rotation = Quaternion.LookRotation(seatedChest - photo.position, Vector3.up);
        }

        void OnDestroy()
        {
            foreach (Object o in _generated)
            {
                if (o == null) continue;
                if (Application.isPlaying) Destroy(o);
                else DestroyImmediate(o);
            }
            _generated.Clear();
            _previous.Restore();
        }
    }
}
