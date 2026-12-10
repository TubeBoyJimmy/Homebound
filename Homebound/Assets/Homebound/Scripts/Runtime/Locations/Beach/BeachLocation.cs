using System.Collections.Generic;
using UnityEngine;
using S = Homebound.Runtime.Locations.BeachSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 海邊（地點 <c>beach</c>，Public，有背景人物）：秋天星期六的傍晚，海邊公園的木棧道。尺寸與配置見 <see cref="BeachSpec"/>，
    /// 時刻（太陽、天空、海、光）見 <see cref="BeachTimeOfDay"/>（現在是 <see cref="BeachTimeOfDay.Sunset"/>）。全部在執行時用程式產生：
    /// <list type="bullet">
    /// <item>步道（<see cref="BeachPromenade"/>）：木棧道、展望台、入口的小路、石砌的護岸、欄杆、三張長椅（6 個座位）、路燈。</item>
    /// <item>地面和海（<see cref="BeachShore"/>）：沙灘、西端的沙地和濱崖、林床、濕的沙、會動的海面（<c>Homebound/Beach Sea</c>）。</item>
    /// <item>植物（<see cref="BeachPlanting"/>）：防風林的黑松、芒草、低矮的草、防砂的竹籬。</item>
    /// <item>小東西（<see cref="BeachProps"/>）：九個貝殼（每個一個物件，群組 <see cref="BeachSpec.ShellsGroupName"/>）、流木、收起來的救生員高台。</item>
    /// <item>遠景（<see cref="BeachScenery"/>）：天空（<c>Homebound/Beach Sky</c>）、東邊的漁港和紅色的燈塔、西邊的岬角、遠的山、兩艘船。</item>
    /// <item>光（<see cref="BeachLighting"/>）：陽光（唯一會投影子的燈）、兩盞補光、有方向的環境光、霧、反射探針、後製。</item>
    /// </list>
    /// 活動點（<see cref="ActivitySpot"/>）：<c>boardwalk</c>（步道散步）、<c>sunset</c>（看夕陽）、<c>shells</c>（撿貝殼）。
    /// 出生點：<c>start</c>（入口的小路）、<c>heroine_start</c>（start 的右手邊 0.8 公尺）。
    /// 內容規則：沒有任何文字、標誌、品牌；沒有酒；沒有任何和兒童有關的東西；沒有泳裝、戲水、海灘傘（秋天）；沒有人像、監視器、鏡子。
    /// <para>
    /// 自己的著色器：prefab 上這個元件引用兩個範本材質（Content/Locations/Beach/*.mat），定義檔 → prefab → 範本材質 → 著色器，
    /// 建置出來的遊戲一定帶著它們。沒有範本時（測試直接建地點）用 Shader.Find（Editor 裡一定找得到）。
    /// </para>
    /// 建出來的貼圖、材質、網格在地點刪掉時一起刪掉，環境光、霧這些全域設定也還原成進來之前的樣子（<see cref="OnDestroy"/>）。
    /// </summary>
    public sealed class BeachLocation : LocationBuilder
    {
        public const string BeachGroupName = "Beach";

        [SerializeField] int seed = 20261210;
        [Tooltip("天空的著色器（Homebound/Beach Sky）的範本材質：prefab 引用它，建置出來的遊戲才一定帶著這個著色器")]
        [SerializeField] Material skyTemplate;
        [Tooltip("海的著色器（Homebound/Beach Sea）的範本材質")]
        [SerializeField] Material seaTemplate;

        readonly List<Object> _generated = new List<Object>();
        BeachLighting.Snapshot _before;

        public Material SkyTemplate => skyTemplate;
        public Material SeaTemplate => seaTemplate;
        /// <summary>這一次用的時刻（建之前可以用 <see cref="SetTimeOfDay"/> 換）。</summary>
        public BeachTimeOfDay TimeOfDay { get; private set; } = BeachTimeOfDay.Sunset;
        /// <summary>上次 <see cref="Build"/> 花的時間（毫秒）。</summary>
        public float LastBuildMilliseconds { get; private set; }
        /// <summary>這個地點建立的即時燈光。</summary>
        public IReadOnlyList<Light> RealtimeLights { get; private set; } = new Light[0];
        /// <summary>這個地點自己產生的材質、貼圖、網格（測試用：地點刪掉之後都要不在）。</summary>
        public IReadOnlyList<Object> GeneratedAssets => _generated;
        /// <summary>貝殼的群組（底下一個貝殼一個物件）。</summary>
        public Transform ShellsGroup { get; private set; }
        /// <summary>海浪的時間（測試、截圖用 Advance 指定）。</summary>
        public BeachWaves Waves { get; private set; }
        /// <summary>三個活動點（照建立的順序：boardwalk、sunset、shells）。</summary>
        public IReadOnlyList<ActivitySpot> Activities { get; private set; } = new ActivitySpot[0];

        /// <summary>設定兩個範本材質（建 prefab 的 Editor 腳本用）。</summary>
        public void SetTemplates(Material sky, Material sea)
        {
            skyTemplate = sky;
            seaTemplate = sea;
        }

        /// <summary>換一組時刻（要在建之前呼叫）。</summary>
        public void SetTimeOfDay(BeachTimeOfDay time)
        {
            if (time != null) TimeOfDay = time;
        }

        public override void Build(LocationRoot root)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            _before = BeachLighting.Snapshot.Capture();
            Transform beach = BeachContext.Group(root.transform, BeachGroupName);
            var c = new BeachContext(beach, BeachMaterials.Create(seed, _generated, skyTemplate, seaTemplate), TimeOfDay, seed, _generated);

            BeachPromenade.Build(c);
            BeachShore.Build(c);
            BeachPlanting.Build(c);
            ShellsGroup = BeachProps.Build(c);
            BeachScenery.Build(c);
            c.FlushMeshes();
            BeachLighting.Build(c);
            RealtimeLights = c.RealtimeLights;

            Waves = beach.gameObject.AddComponent<BeachWaves>();
            Waves.Advance(0f);

            root.SetWalkable(S.CreateWalkable());
            root.CameraBackground = TimeOfDay.Background;
            root.AddSpawn(LocationRoot.DefaultSpawnId, S.StartSpot, S.StartYaw);
            root.AddSpawn(S.HeroineStartSpawnId, S.HeroineStartSpot, S.HeroineStartYaw);
            foreach ((Vector3 position, float yaw, string _) in S.PassengerSpots)
                root.AddPassengerSpot(PassengerPose.Stand, position, yaw);
            // 坐在長椅上的人看海上的夕陽（不加的話他們是通勤的坐姿：低著頭）。太陽在很遠的地方，整條步道的人看的是同一個方向
            root.AddGazeTarget(S.SunsetLookTarget(TimeOfDay), 400f);
            Activities = BuildActivities(root.transform, TimeOfDay);

            // 反射探針最後才拍（要等所有東西都建好）
            BeachLighting.RenderProbe(c);
            LastBuildMilliseconds = (float)watch.Elapsed.TotalMilliseconds;
        }

        /// <summary>三個活動點（位置、看的東西、拍照的鏡頭都在 <see cref="BeachSpec"/>）。</summary>
        static ActivitySpot[] BuildActivities(Transform root, BeachTimeOfDay time)
        {
            var boardwalk = ActivitySpot.Create(root, S.BoardwalkActivityId, S.BoardwalkActivityName,
                S.BoardwalkPlayer, S.BoardwalkYaw, S.BoardwalkHeroine, S.BoardwalkYaw, S.BoardwalkLookTarget, S.BoardwalkPhoto);
            float sunYaw = -time.SunAzimuth;
            var sunset = ActivitySpot.Create(root, S.SunsetActivityId, S.SunsetActivityName,
                S.SunsetPlayer, sunYaw, S.SunsetHeroine, sunYaw, S.SunsetLookTarget(time), S.SunsetPhoto);
            Vector3 shellsLook = new Vector3(S.ShellsCenter.x, S.GroundHeight(S.ShellsCenter.x, S.ShellsCenter.z) + 0.02f, S.ShellsCenter.z);
            var shells = ActivitySpot.Create(root, S.ShellsActivityId, S.ShellsActivityName,
                S.ShellsPlayer, S.YawToward(S.ShellsPlayer, S.ShellsCenter), S.ShellsHeroine, S.YawToward(S.ShellsHeroine, S.ShellsCenter), shellsLook, S.ShellsPhoto);
            return new[] { boardwalk, sunset, shells };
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
            _before?.Restore();
            _before = null;
        }
    }
}
