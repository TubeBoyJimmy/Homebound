using System.Collections.Generic;
using UnityEngine;
using Homebound.Runtime.Interactables;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 住家附近的街道（地點 <c>home_street</c>，Public、有路人）：下了電車、從車站走回家的那段住宅區小路，晚上。
    /// 全部在執行時用程式產生，尺寸與配置見 <see cref="HomeStreetSpec"/>：
    /// <list type="bullet">
    /// <item>道路（<see cref="HomeStreetRoad"/>）：柏油、白色外側線、路側帶的綠色鋪面、側溝蓋與格柵、人孔蓋和方形的蓋子、補過的柏油；
    /// T 字路口的停止線和岔路的倒三角形（只有形狀）。</item>
    /// <item>住宅（<see cref="HomeStreetHouses"/>）：水泥磚牆、大谷石牆、樹籬、兩層樓的獨棟住宅（窗戶有的亮、有的暗）、關著的小店、
    /// 住處的公寓大樓（8 層、有電梯，路的盡頭右手邊的地標；1 樓玄關的自動門就是「回家」的出入口）、
    /// 月租停車場、遠景的中高層住宅；院子和外牆上的小物見 <see cref="HomeStreetYard"/>。</item>
    /// <item>車子（<see cref="HomeStreetCars"/>）：輕自動車、小型車、廂型車、轎車，停在各戶的車位、月租停車場、便利商店。</item>
    /// <item>便利商店（<see cref="HomeStreetStore"/>）：明亮的玻璃店面、關著的自動門、只有抽象圖示的招牌、停車場、資源回收箱、自行車。</item>
    /// <item>街道設施（<see cref="HomeStreetProps"/>）：電線桿與架空線、變壓器、電線桿上沒有字的牌子和支線、LED 防犯燈、反射鏡、
    /// T 字路口的警告標誌（只有圖形）、自動販賣機（其中一台有按鈕）。</item>
    /// <item>燈光（<see cref="HomeStreetLighting"/>）：路燈的光池、店面的光、自動販賣機的光，月光、夜霧、夜空。</item>
    /// </list>
    /// 出生點：<c>start</c>（車站那一端）、<c>store_front</c>（便利商店門口）、<c>apartment_entrance</c>（公寓大樓的自動門前）、
    /// <c>heroine_walk</c>（女主角，在自動販賣機旁邊）。路人的位置：自動販賣機前、店門口、自行車停放處。
    /// 建出來的貼圖、材質、網格在地點刪掉時一起刪掉（<see cref="OnDestroy"/>）。
    /// </summary>
    public sealed class HomeStreetLocation : LocationBuilder
    {
        [SerializeField] int seed = 20261206;

        readonly List<Object> _generated = new List<Object>();

        /// <summary>上次 <see cref="Build"/> 花的時間（毫秒）。</summary>
        public float LastBuildMilliseconds { get; private set; }
        /// <summary>自動販賣機的按鈕（PressButton「自動販賣機」）。</summary>
        public PressButton VendingButton { get; private set; }
        /// <summary>這個地點建立的即時燈光。</summary>
        public IReadOnlyList<Light> RealtimeLights { get; private set; }
        /// <summary>建造時記下的車子和街道小物（名稱、範圍、有沒有碰撞體），測試用。</summary>
        public IReadOnlyList<HomeStreetItem> Items { get; private set; } = new List<HomeStreetItem>();
        /// <summary>公寓大樓的每一扇窗（位置、方向、第幾層、亮不亮），測試用。</summary>
        public IReadOnlyList<HomeStreetWindow> ApartmentWindows { get; private set; } = new List<HomeStreetWindow>();

        public void Configure(int streetSeed)
        {
            seed = streetSeed;
        }

        public override void Build(LocationRoot root)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Transform street = HomeStreetContext.Group(root.transform, "HomeStreet");
            var c = new HomeStreetContext(street, HomeStreetMaterials.Create(seed, _generated), seed, _generated);

            HomeStreetRoad.Build(c);
            HomeStreetHouses.Build(c);
            HomeStreetStore.Build(c);
            VendingButton = HomeStreetProps.Build(c);
            c.FlushMeshes();
            HomeStreetLighting.Build(c);
            RealtimeLights = c.RealtimeLights;
            Items = c.Items;
            ApartmentWindows = c.ApartmentWindows;

            root.SetWalkable(HomeStreetSpec.CreateWalkable());
            root.CameraBackground = HomeStreetLighting.NightSky;
            root.AddSpawn(LocationRoot.DefaultSpawnId, HomeStreetSpec.StartSpot, HomeStreetSpec.StartYaw);
            root.AddSpawn(HomeStreetSpec.StoreFrontSpawnId, HomeStreetSpec.StoreFrontSpot, HomeStreetSpec.StoreFrontYaw);
            root.AddSpawn(HomeStreetSpec.ApartmentEntranceSpawnId, HomeStreetSpec.ApartmentEntranceSpot, HomeStreetSpec.ApartmentEntranceYaw);
            root.AddSpawn(HomeStreetSpec.HeroineWalkSpawnId, HomeStreetSpec.HeroineWalkSpot, HomeStreetSpec.HeroineWalkYaw);
            // heroine_walk 要排在她其他位置的前面：沒有指定位置時用第一個 heroine_* 出生點
            root.AddSpawn(HomeStreetSpec.JunctionSpawnId, HomeStreetSpec.JunctionSpot, HomeStreetSpec.JunctionYaw);
            root.AddSpawn(HomeStreetSpec.HeroineJunctionSpawnId, HomeStreetSpec.HeroineJunctionSpot, HomeStreetSpec.HeroineJunctionYaw);
            root.AddSpawn(HomeStreetSpec.HeroineEntranceSpawnId, HomeStreetSpec.HeroineEntranceSpot, HomeStreetSpec.HeroineEntranceYaw);
            foreach ((Vector3 position, float yaw, string _) in HomeStreetSpec.PassengerSpots)
                root.AddPassengerSpot(PassengerPose.Stand, position, yaw);

            // 反射探針最後才畫（要等所有東西都建好）
            HomeStreetLighting.RenderProbe(c);
            LastBuildMilliseconds = (float)watch.Elapsed.TotalMilliseconds;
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
        }
    }
}
