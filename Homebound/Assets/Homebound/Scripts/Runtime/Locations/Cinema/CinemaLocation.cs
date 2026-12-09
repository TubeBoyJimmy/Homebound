using UnityEngine;
using S = Homebound.Runtime.Locations.CinemaSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 電影院（地點 cinema，Public，有背景觀眾）：住家站附近一間電影院的小廳（70 席），晚上的場次，永遠是放映中。尺寸與配置見 <see cref="CinemaSpec"/>。
    /// 內容：階梯式的觀眾席（5 排 × 14 席的劇場椅，中間和兩側有走道，<see cref="CinemaSeating"/>）、幾乎佔滿正面牆的 1.85:1 銀幕和布幔、
    /// 後牆的放映窗和一道很淡的放映光束、後牆正中間的出入口（遮光的門簾、轉彎的前室）和上方的出口指示燈（<see cref="CinemaHall"/>）；
    /// 銀幕放程式產生的抽象畫面（<see cref="CinemaScreen"/>），銀幕的光照到觀眾臉上（<see cref="CinemaScreenLight"/>、<see cref="CinemaLighting"/>）。
    /// 走到下面幾排時玩家的高度、坐在下面幾排的觀眾的腳，由 <see cref="CinemaTiers"/> 放到階梯上。
    /// <para>
    /// 內容規則：沒有任何文字、標誌、品牌（銀幕上也沒有）；沒有電影海報、沒有人像；沒有酒；沒有任何和兒童有關的東西；沒有監視器、鏡子；沒有 3D 眼鏡；
    /// 杯架上只有素色的紙杯、紙桶。沒有聲音（之後另外做）。
    /// </para>
    /// 座位都是一般高度的 SeatSpot：約會那兩個的物件名稱是 <see cref="CinemaSpec.HeroineDateSeatName"/>、<see cref="CinemaSpec.PlayerDateSeatName"/>，
    /// 她的出生點是 <see cref="CinemaSpec.HeroineRowSpawnId"/>（第一個）；第二個 <see cref="CinemaSpec.HeroineAisleSpawnId"/> 讓走道對面的兩個座位空著。
    /// 裝飾零件依材質合併（座墊也是：座位本身是看不見、只有碰撞體的 SeatSpot）；每一層地板、牆、舞台、銀幕、椅背、座椅的側板有不可見的碰撞體（都在 Solids 群組）。
    /// <para>
    /// 自己的著色器（銀幕、光束、光暈）：prefab 上這個元件引用一個範本材質（Content/Locations/Cinema/CinemaScreen.mat），
    /// 定義檔 → prefab → 範本材質 → 著色器，建置出來的遊戲一定帶著它。沒有範本時（測試直接建地點）用 Shader.Find（Editor 裡一定找得到）。
    /// </para>
    /// </summary>
    public sealed class CinemaLocation : LocationBuilder
    {
        public const string InteriorGroupName = "Interior";
        public const string SolidsGroupName = "Solids";
        public const string SeatsGroupName = "Seats";
        public const string LightingGroupName = "Lighting";
        public const string ScreenLightName = "CinemaScreenLight";
        public const string RearDownlightName = "CinemaRearDownlight";
        public const string ExitGlowName = "CinemaExitGlow";

        const int Seed = 20261211;

        [Tooltip("銀幕、光束、光暈的著色器（Homebound/Cinema Screen）的範本材質：prefab 引用它，建置出來的遊戲才一定帶著這個著色器")]
        [SerializeField] Material screenTemplate;

        public Material ScreenTemplate => screenTemplate;

        /// <summary>設定範本材質（建 prefab 的 Editor 腳本用）。</summary>
        public void SetTemplate(Material template)
        {
            screenTemplate = template;
        }

        /// <summary>銀幕（建好之後才有）。</summary>
        public CinemaScreen Screen { get; private set; }
        /// <summary>跟著銀幕變的燈（建好之後才有）。</summary>
        public CinemaScreenLight ScreenLight { get; private set; }
        /// <summary>把玩家、下面幾排的觀眾放到階梯上的元件（建好之後才有）。</summary>
        public CinemaTiers Tiers { get; private set; }

        public override void Build(LocationRoot root)
        {
            var owned = new GameObject("OwnedAssets").AddComponent<ApartmentOwnedAssets>();
            owned.transform.SetParent(root.transform, false);
            var random = new System.Random(Seed);
            CinemaMaterials m = CinemaMaterials.Create(owned, random, screenTemplate);

            Transform interior = ApartmentParts.Group(root.transform, InteriorGroupName);
            Transform solids = ApartmentParts.Group(interior, SolidsGroupName);
            Transform seats = ApartmentParts.Group(interior, SeatsGroupName);
            var parts = new ApartmentParts(owned);
            // 發光的、透明的、加亮的東西都不投影子（這個地點也沒有會投影子的燈）
            foreach (Material noShadow in new[] { m.FootLight, m.CoveLight, m.Sconce, m.Lens, m.VestibuleLamp, m.PortGlass, m.FloorGlow, m.CoveGlow, m.VestibuleGlow })
                parts.NoShadows(noShadow);
            CinemaHall.Build(parts, m, solids);
            CinemaSeating.Build(parts, m, seats, solids);
            parts.Flush(interior, "Merged");
            CinemaHall.BuildExitSign(interior, m);
            Screen = CinemaHall.BuildScreen(interior, owned, m);
            CinemaHall.BuildBeam(interior, owned, m);

            Transform lighting = ApartmentParts.Group(root.transform, LightingGroupName);
            ReflectionProbe probe = CinemaLighting.Build(lighting, owned, m, Screen, out CinemaScreenLight follower);
            ScreenLight = follower;

            root.SetWalkable(S.CreateWalkable());
            root.CameraBackground = CinemaLighting.Background;
            root.AddSpawn(LocationRoot.DefaultSpawnId, S.StartSpot, S.StartYaw);
            // heroine_row 一定要排在 heroine_aisle 前面：沒指定出生點時她用第一個（約會座位的正後方）
            root.AddSpawn(S.HeroineRowSpawnId, S.HeroineRowSpot, S.HeroineRowYaw);
            root.AddSpawn(S.HeroineAisleSpawnId, S.HeroineAisleSpot, S.HeroineAisleYaw);
            root.AddPassengerSpot(PassengerPose.Stand, S.StandingSpot, S.StandingYaw);
            // 坐著的觀眾看銀幕（不加的話他們是通勤的坐姿：整排低著頭，像在滑手機）
            root.AddGazeTarget(new Vector3(0f, S.ScreenCenterY, S.ScreenZ), S.Depth + 5f);
            Tiers = root.gameObject.AddComponent<CinemaTiers>();
            Tiers.Setup(root);
            probe.RenderProbe();
        }
    }
}
