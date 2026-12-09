using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using S = Homebound.Runtime.Locations.StationPlatformSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 月台（地點 station_platform，Public、有乘客）：郊外車站的島式月台，晚上。全部在執行時用程式產生，尺寸見 <see cref="StationPlatformSpec"/>。
    /// <list type="bullet">
    /// <item>月台本體與軌道（<see cref="PlatformTrackside"/>）：白線、警示磚、乘車位置標記、兩條軌道、電車線、圍牆與廣告、號誌。</item>
    /// <item>雨棚（<see cref="PlatformCanopy"/>）：H 型鋼柱、燈具、圖示標誌、發車資訊板、時鐘、廣播喇叭。</item>
    /// <item>樓梯、上行和下行兩台電扶梯、車站大廳（<see cref="PlatformStairs"/>；電扶梯會動，見 <see cref="PlatformEscalator"/>、<see cref="StationEscalator"/>）；長椅、自動販賣機、垃圾桶（<see cref="PlatformFurniture"/>）。</item>
    /// <item>遠方的夜景（<see cref="PlatformCity"/>）；燈光、霧、後製（<see cref="PlatformLighting"/>）。</item>
    /// <item>2 號線的列車（<see cref="PlatformTrain"/>）：通勤流程裡進站、停靠、開關門、離站。</item>
    /// </list>
    /// 出生點：<c>start</c>（樓梯口，面向月台）、<c>from_train</c>（2 號線的門前，背對軌道）、<c>heroine_wait</c>（2 號線、列車停靠那一側的排隊線，靠柱子，面向軌道）。
    /// 乘客位置：6 個門位各兩人（排隊的第一個），加上樓梯井兩側牆邊各一人。
    /// </summary>
    public sealed class StationPlatformLocation : LocationBuilder
    {
        [SerializeField] int seed = 20261205;

        /// <summary>上一次 <see cref="Build"/> 花的時間（毫秒，效能量測用）。</summary>
        public double LastBuildMilliseconds { get; private set; }

        public void Configure(int platformSeed)
        {
            seed = platformSeed;
        }

        public override void Build(LocationRoot root)
        {
            Stopwatch watch = Stopwatch.StartNew();
            Transform t = root.transform;
            PlatformMaterials m = PlatformMaterials.Create(seed);
            var batch = new PlatformBatch();

            PlatformTrackside.Build(batch, t, m);
            PlatformCanopy.Build(batch, t, m);
            PlatformStairs.Build(batch, t, m);
            PlatformFurniture.Build(batch, t, m);
            PlatformCity.Build(batch, m, seed);
            var owned = new List<Object>();
            batch.Flush(PlatformParts.Group(t, "Geometry"), owned);
            owned.Add(PlatformLighting.Build(t));
            root.gameObject.AddComponent<PlatformOwnedAssets>().Add(owned);
            // 2 號線（+X 側）的列車：自己讀通勤流程的狀態進站、停靠、離站；沒有通勤流程時不出現（材質、網格自己管）
            PlatformTrain.Attach(t);

            root.CameraBackground = PlatformLighting.NightSky;
            root.SetWalkable(S.CreateWalkableArea());
            root.AddSpawn(LocationRoot.DefaultSpawnId, S.StartPosition, S.StartYaw);
            root.AddSpawn(S.FromTrainSpawnId, S.FromTrainPosition, S.FromTrainYaw);
            root.AddSpawn(S.HeroineWaitSpawnId, S.HeroineWaitPosition, S.HeroineWaitYaw);
            // heroine_wait 要排在前面：沒有指定位置時用第一個 heroine_* 出生點（等車）
            root.AddSpawn(S.HeroineAlightSpawnId, S.HeroineAlightPosition, S.HeroineAlightYaw);
            foreach ((Vector3 position, float yaw) in S.PassengerStandSpots())
                root.AddPassengerSpot(PassengerPose.Stand, position, yaw);
            LastBuildMilliseconds = watch.Elapsed.TotalMilliseconds;
        }
    }
}
