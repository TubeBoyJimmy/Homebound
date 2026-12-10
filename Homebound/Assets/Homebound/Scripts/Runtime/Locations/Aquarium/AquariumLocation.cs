using UnityEngine;
using S = Homebound.Runtime.Locations.AquariumSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 水族館（地點 aquarium，Public，有背景人物）：夜間開館的中型水族館，永遠是晚上。尺寸與配置見 <see cref="AquariumSpec"/>。
    /// 第三版（2026-12-10）分成四區、一圈參觀路線：暗的入口通道（腳邊的導引燈、牆上淡淡的水波光）→ 水母廳（大中小三座圓柱水槽、兩座牆面水槽、偏紫粉）
    /// → 大水槽廳（從西南角的開口進去才看到整面 16 × 5 m 的大水槽；窗前一大片站著看的空地，中間三張分開擺的無背長凳，約會的兩人座在正中間）
    /// → 小魚缸的走廊（四個小魚缸、紀念品店關著的門）→ 回到入口。入口外面是暗暗的大廳（只看得到一點）。
    /// <para>
    /// 內容規則：沒有任何文字、標誌、品牌（紀念品店的門牌是空白的）；沒有兒童區（觸摸池、兒童遊戲區、吉祥物、海豚表演都沒有）；沒有酒；沒有人像、監視器、鏡子。
    /// </para>
    /// 座位都是一般高度的 SeatSpot：約會那兩個的物件名稱是 <see cref="AquariumSpec.HeroineDateSeatName"/>、<see cref="AquariumSpec.PlayerDateSeatName"/>。
    /// 裝飾零件依「區」和材質合併（<see cref="AquariumZoneParts"/>）；牆、地板、壓克力、長凳、水槽有不可見的碰撞體（都在 Solids 群組）。
    /// 會投影子的即時燈只有一盞（<see cref="TankLightName"/>）。
    /// <para>
    /// 自己的著色器（魚、水母、水下、水的光）：prefab 上這個元件引用四個範本材質（Content/Locations/Aquarium/*.mat），
    /// 定義檔 → prefab → 範本材質 → 著色器，建置出來的遊戲一定帶著它們。沒有範本時（測試直接建地點）用 Shader.Find（Editor 裡一定找得到）。
    /// </para>
    /// </summary>
    public sealed class AquariumLocation : LocationBuilder
    {
        public const string InteriorGroupName = "Interior";
        public const string SolidsGroupName = "Solids";
        public const string SeatsGroupName = "Seats";
        /// <summary>入口外面（看得到一點的大廳，不在可走範圍、沒有碰撞體）的群組。</summary>
        public const string OutsideGroupName = "Outside";
        public const string LightingGroupName = "Lighting";
        public const string TankLightName = "AquariumTankLight";
        public const string TankFillName = "AquariumTankFill";
        public const string DateFillName = "AquariumDateFill";
        /// <summary>臉上的燈（水槽映過來的光，照約會長凳上兩個人的臉；顏色、亮度在 <see cref="AquariumLighting.FaceLightColor"/> 那一段）。</summary>
        public const string FaceLightName = "AquariumFaceLight";
        /// <summary>入口通道中段的崁燈。</summary>
        public const string CorridorLightName = "AquariumCorridorLight";
        /// <summary>入口通道靠入口的崁燈（很暗的暖白，見 <see cref="AquariumLighting.EntranceDownlightColor"/>）。</summary>
        public const string EntranceDownlightName = "AquariumEntranceDownlight";
        public const string JellyLightName = "AquariumJellyLight";
        /// <summary>小魚缸的走廊的崁燈（兩盞）。</summary>
        public const string FinaleLightName = "AquariumFinaleLight";

        const int Seed = 20261210;

        [Tooltip("魚的著色器（Homebound/Aquarium Fish）的範本材質：prefab 引用它，建置出來的遊戲才一定帶著這個著色器")]
        [SerializeField] Material fishTemplate;
        [Tooltip("水母的著色器（Homebound/Aquarium Jelly）的範本材質")]
        [SerializeField] Material jellyTemplate;
        [Tooltip("水槽裡的沙地、岩石的著色器（Homebound/Aquarium Underwater）的範本材質")]
        [SerializeField] Material underwaterTemplate;
        [Tooltip("光束、水面、地上的水波光的著色器（Homebound/Aquarium Glow）的範本材質")]
        [SerializeField] Material glowTemplate;

        public Material FishTemplate => fishTemplate;
        public Material JellyTemplate => jellyTemplate;
        public Material UnderwaterTemplate => underwaterTemplate;
        public Material GlowTemplate => glowTemplate;

        /// <summary>設定四個範本材質（建 prefab 的 Editor 腳本用）。</summary>
        public void SetTemplates(Material fish, Material jelly, Material underwater, Material glow)
        {
            fishTemplate = fish;
            jellyTemplate = jelly;
            underwaterTemplate = underwater;
            glowTemplate = glow;
        }

        public override void Build(LocationRoot root)
        {
            var owned = new GameObject("OwnedAssets").AddComponent<ApartmentOwnedAssets>();
            owned.transform.SetParent(root.transform, false);
            var random = new System.Random(Seed);
            AquariumMaterials m = AquariumMaterials.Create(owned, random, new AquariumMaterials.Templates
            {
                Fish = fishTemplate, Jelly = jellyTemplate, Underwater = underwaterTemplate, Glow = glowTemplate,
            });

            Transform interior = ApartmentParts.Group(root.transform, InteriorGroupName);
            Transform solids = ApartmentParts.Group(interior, SolidsGroupName);
            Transform seats = ApartmentParts.Group(interior, SeatsGroupName);
            var parts = new AquariumZoneParts(owned);
            // 發光的、透明的東西不投影子
            foreach (Material noShadow in new[]
                     {
                         m.Acrylic, m.JellyGlass, m.FootLight, m.Downlight, m.SpotLens, m.InfoPanel, m.JellyWater, m.JellyTankSide, m.JellyTopLight,
                         m.JellyStar, m.ReefWater, m.ReefTopLight, m.ReefTankSide, m.CorridorGlow,
                     })
                parts.NoShadows(noShadow);
            AquariumHall.Build(parts, m, solids);
            AquariumBenches.Build(parts[AquariumZone.TankHall], m, seats, solids);
            AquariumJellyTanks.Build(parts, owned, m, interior, solids);
            AquariumReefTanks.Build(parts[AquariumZone.Finale], owned, m, interior, solids);
            parts.Flush(interior);

            // 入口外面（看得到一點，不在可走範圍、沒有碰撞體）
            Transform outside = ApartmentParts.Group(root.transform, OutsideGroupName);
            var outsideParts = new ApartmentParts(owned);
            foreach (Material noShadow in new[] { m.FootLight, m.Downlight, m.CorridorGlow }) outsideParts.NoShadows(noShadow);
            AquariumHall.BuildOutside(outsideParts, m);
            outsideParts.Flush(outside, "Merged");

            AquariumTank.Build(root.transform, interior, owned, m, random);
            AquariumSwimmer swimmer = AquariumFish.Build(root.transform, owned, m, random);
            // 夢幻感的光（天花板和牆上的水波光、漂浮的光點、窗口落下的光柱）：自己一個群組
            AquariumDreamLights.Build(root.transform, owned, m);

            Transform lighting = ApartmentParts.Group(root.transform, LightingGroupName);
            ReflectionProbe probe = AquariumLighting.Build(lighting, owned, m, out AquariumLightMotion motion);
            // 會動的光和魚用同一個時間（AquariumSwimmer.Advance 一起推進）
            swimmer.SetLights(motion);
            swimmer.Advance(swimmer.SwimTime);

            root.SetWalkable(S.CreateWalkable());
            root.CameraBackground = AquariumLighting.Background;
            root.AddSpawn(LocationRoot.DefaultSpawnId, S.StartSpot, S.StartYaw);
            root.AddSpawn(S.HeroineBenchSpawnId, S.HeroineBenchSpot, S.HeroineBenchYaw);
            foreach ((Vector3 position, float yaw) in S.StandingSpotPoses) root.AddPassengerSpot(PassengerPose.Stand, position, yaw);
            // 第八批第三波：約會的第二件事（去水母廳）的活動點
            AquariumActivitySpots.Build(root.transform);
            probe.RenderProbe();
        }
    }
}
