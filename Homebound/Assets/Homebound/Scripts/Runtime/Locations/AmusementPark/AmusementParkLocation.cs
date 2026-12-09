using System.Collections.Generic;
using UnityEngine;
using S = Homebound.Runtime.Locations.AmusementParkSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 遊樂園（地點 amusement_park，Public，有背景人物）：一座不大、有點年代的遊樂園，星期六的黃昏到剛入夜。尺寸與配置見 <see cref="AmusementParkSpec"/>。
    /// <list type="bullet">
    /// <item>廣場（<see cref="AmusementParkPlaza"/>）：鋪面、花圃、中間的燈串主柱和四周的燈柱、長椅、入口的拱門。</item>
    /// <item>攤位（<see cref="AmusementParkStalls"/>）：射擊攤、可麗餅攤、熱飲攤、紀念品攤、兩間關著的。</item>
    /// <item>觀覽車和搭乘處（<see cref="AmusementParkWheel"/>）；車廂裡面的佈景（<see cref="AmusementParkGondola"/>）。</item>
    /// <item>遠景（<see cref="AmusementParkSurroundings"/>）：園區的其他地方、雲霄飛車、鞦韆塔、城市、天空。</item>
    /// <item>燈光和環境（<see cref="AmusementParkLighting"/>）；會動的東西和坐觀覽車（<see cref="AmusementParkRide"/>）。</item>
    /// </list>
    /// 三個活動點（<see cref="ActivitySpot"/>）：摩天輪（排隊處並肩站著；座位是車廂裡的兩個）、射擊攤位、可麗餅攤（座位是旁邊長椅的兩個）。
    /// 出生點：start、heroine_start（她的預設位置）、gondola_inside、heroine_gondola、heroine_crepe。
    /// <para>
    /// 內容規則：沒有任何文字、數字、標誌、品牌（招牌只有圖案）；沒有酒；沒有任何和兒童有關的東西（沒有旋轉木馬、玩偶、氣球）；沒有人像、監視器、鏡子。
    /// </para>
    /// <para>
    /// 自己的著色器（天空、燈點）：prefab 上這個元件引用兩個範本材質（Content/Locations/AmusementPark/*.mat），建置出來的遊戲一定帶著它們；
    /// 沒有範本時（測試直接建地點）用 Shader.Find。建出來的材質、貼圖、網格在地點刪掉時一起刪掉；改過的全域設定（天空、霧、環境光）也還原。
    /// </para>
    /// </summary>
    public sealed class AmusementParkLocation : LocationBuilder
    {
        const int Seed = 20261210;

        [Tooltip("天空的著色器（Homebound/Amusement Sky）的範本材質：prefab 引用它，建置出來的遊戲才一定帶著這個著色器")]
        [SerializeField] Material skyTemplate;
        [Tooltip("燈點的著色器（Homebound/Amusement Lights）的範本材質")]
        [SerializeField] Material lightsTemplate;

        readonly List<Object> _generated = new List<Object>();
        AmusementParkLighting.Snapshot _environment;

        public Material SkyTemplate => skyTemplate;
        public Material LightsTemplate => lightsTemplate;
        /// <summary>上次 <see cref="Build"/> 花的時間（毫秒）。</summary>
        public float LastBuildMilliseconds { get; private set; }
        public IReadOnlyList<Light> RealtimeLights { get; private set; } = new Light[0];
        /// <summary>這個地點自己產生的材質、貼圖、網格（測試用：地點刪掉之後都要不在）。</summary>
        public IReadOnlyList<Object> GeneratedAssets => _generated;
        public IReadOnlyList<Transform> CorkGuns { get; private set; } = new Transform[0];
        public Transform Prizes { get; private set; }
        public IReadOnlyList<Transform> HandCrepes { get; private set; } = new Transform[0];
        public AmusementParkRide Ride { get; private set; }
        public AmusementParkWheel Wheel { get; private set; }
        public Transform World { get; private set; }
        public Transform GondolaSet { get; private set; }
        public Transform GondolaPhotoCamera { get; private set; }
        public Light GondolaLamp { get; private set; }
        public AmusementParkMaterials Materials { get; private set; }

        /// <summary>設定兩個範本材質（建 prefab 的 Editor 腳本用）。</summary>
        public void SetTemplates(Material sky, Material lights)
        {
            skyTemplate = sky;
            lightsTemplate = lights;
        }

        public override void Build(LocationRoot root)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            _environment = AmusementParkLighting.Snapshot.Capture();
            AmusementParkMaterials m = AmusementParkMaterials.Create(Seed, _generated,
                new AmusementParkMaterials.Templates { Sky = skyTemplate, Lights = lightsTemplate });
            Materials = m;
            var c = new AmusementParkContext(root.transform, m, _generated, Seed);
            World = c.World;

            AmusementParkPlaza.Build(c);
            AmusementParkStalls.Result stalls = AmusementParkStalls.Build(c);
            AmusementParkWheel wheel = AmusementParkWheel.Build(c);
            AmusementParkGondola.Result gondola = AmusementParkGondola.Build(c);
            AmusementParkSurroundings.Result surroundings = AmusementParkSurroundings.Build(c);
            AmusementParkLighting.Build(c);
            c.FlushMeshes();
            c.FlushLightPoints();
            Wheel = wheel;
            CorkGuns = stalls.CorkGuns;
            Prizes = stalls.Prizes;
            HandCrepes = stalls.HandCrepes;
            GondolaSet = gondola.Set;
            GondolaPhotoCamera = gondola.PhotoCamera;
            GondolaLamp = gondola.Lamp;
            RealtimeLights = c.RealtimeLights;

            root.SetWalkable(S.CreateWalkable());
            root.CameraBackground = AmusementParkLighting.CameraBackground;
            root.AddSpawn(LocationRoot.DefaultSpawnId, S.StartSpot, S.StartYaw);
            // heroine_start 一定要排在其他 heroine_* 前面：沒指定出生點時她用第一個（和你一起到）
            root.AddSpawn(S.HeroineStartSpawnId, S.HeroineStartSpot, S.HeroineStartYaw);
            root.AddSpawn(S.HeroineCrepeSpawnId, S.HeroineCrepeSpot, S.HeroineCrepeYaw);
            root.AddSpawn(S.HeroineGondolaSpawnId, S.HeroineGondolaSpot, S.HeroineGondolaYaw);
            root.AddSpawn(S.GondolaInsideSpawnId, S.GondolaInsideSpot, S.GondolaInsideYaw);
            foreach ((Vector3 position, float yaw, string _) in S.PassengerSpots) root.AddPassengerSpot(PassengerPose.Stand, position, yaw);

            // 活動點（放在根物件底下，不跟著 World 移動）
            ActivitySpot.Create(root.transform, S.FerrisWheelActivityId, S.FerrisWheelActivityName, S.WheelQueuePlayer, S.WheelQueueYaw,
                S.WheelQueueHeroine, S.WheelQueueYaw, S.WheelLookTarget, S.WheelPhotoCamera, S.GondolaSeatPlayerName, S.GondolaSeatHeroineName);
            ActivitySpot.Create(root.transform, S.ShootingActivityId, S.ShootingActivityName, S.ShootingPlayer, S.ShootingYaw,
                S.ShootingHeroine, S.ShootingYaw, S.ShootingLookTarget, S.ShootingPhotoCamera);
            ActivitySpot.Create(root.transform, S.CrepeActivityId, S.CrepeActivityName, S.CrepePlayer, S.CrepeYaw,
                S.CrepeHeroine, S.CrepeYaw, S.CrepeLookTarget, S.CrepePhotoCamera, S.CrepeSeatPlayerName, S.CrepeSeatHeroineName);

            Ride = root.gameObject.AddComponent<AmusementParkRide>();
            Ride.Setup(c.World, wheel, surroundings.SwingRotor, surroundings.Crowd, m.Lights);
            // 反射探針最後才拍（要等所有東西都建好，而且是廣場的樣子）
            AmusementParkLighting.RenderProbe(c);
            LastBuildMilliseconds = (float)watch.Elapsed.TotalMilliseconds;
        }

        void OnDestroy()
        {
            _environment?.Restore();
            _environment = null;
            foreach (Object o in _generated)
            {
                if (o == null) continue;
                if (Application.isPlaying) Destroy(o);
                else DestroyImmediate(o);
            }
            _generated.Clear();
        }
    }
}
