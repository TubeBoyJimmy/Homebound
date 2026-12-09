using System.Collections.Generic;
using UnityEngine;
using S = Homebound.Runtime.Locations.DepartmentStoreSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 百貨的禮品樓層（地點 department_store，Public，有背景人物）：車站共構的百貨公司裡賣禮品、雜貨、書和甜點的一層，室內、晚上（下班後）或星期六。
    /// 尺寸與配置見 <see cref="DepartmentStoreSpec"/>。
    /// <list type="bullet">
    /// <item>外殼（<see cref="DepartmentStoreShell"/>）：三個區和走道的地板、牆、三種天花板（禮品區挑高的方格、書店角的木格柵、甜點櫃降下來的天花板）、隔壁店的入口。</item>
    /// <item>電扶梯（<see cref="DepartmentStoreEscalator"/>）：南牆的電扶梯口，踏板慢慢往上走（不能搭）。</item>
    /// <item>禮品區（<see cref="DepartmentStoreGift"/>）和收銀、包裝櫃檯（<see cref="DepartmentStoreService"/>）；甜點櫃（<see cref="DepartmentStoreSweets"/>）；
    /// 書店角（<see cref="DepartmentStoreBooks"/>）；座位、邊桌、落地燈、盆栽（<see cref="DepartmentStoreSeating"/>）。</item>
    /// <item>給流程用的東西：三個活動點（<see cref="ActivitySpot"/>：gift_corner、book_corner、sweets_counter）、24 個商品位置（<see cref="S.ItemSlotsGroupName"/> 底下的 item_slot_01–24）、
    /// 收銀檯面上的 <see cref="S.CheckoutSpotName"/>、藏起來的通用商品模型（<see cref="DepartmentStoreItemModels"/>）。</item>
    /// <item>燈光（<see cref="DepartmentStoreLighting"/>）：即時燈 12 盞、投影子 2 盞；離開時還原全域的環境光（<see cref="DepartmentStoreEnvironment"/>）。</item>
    /// </list>
    /// 內容規則：沒有任何文字、數字、標誌、品牌（價格牌是空白的小卡、招牌的位置是空白的燈箱）；沒有酒（禮盒裡也沒有）、香菸、藥品、化妝品的人像廣告；
    /// 沒有鏡子（沒有鏡柱）、模特兒人台、監視器、人像；沒有任何和兒童有關的東西；沒有店員的模型。
    /// 裝飾零件依材質合併；牆、地板、家具本體有不可見的碰撞體（Solids 群組）。建出來的材質、貼圖、網格都登記在 OwnedAssets，地點刪掉時一起釋放。
    /// </summary>
    public sealed class DepartmentStoreLocation : LocationBuilder
    {
        public const string InteriorGroupName = "Interior";
        public const string SolidsGroupName = "Solids";
        public const string SeatsGroupName = "Seats";
        public const string LightingGroupName = "Lighting";

        const int Seed = 20261210;

        /// <summary>這個地點建立的即時燈光。</summary>
        public IReadOnlyList<Light> RealtimeLights => _lights;
        /// <summary>收銀檯面上放商品的位置（Build 之後才有）。</summary>
        public Transform CheckoutSpot { get; private set; }
        /// <summary>電扶梯（踏板會動）。</summary>
        public StationEscalator Escalator { get; private set; }

        List<Light> _lights = new List<Light>();

        public override void Build(LocationRoot root)
        {
            var environment = root.gameObject.AddComponent<DepartmentStoreEnvironment>();
            environment.Capture();
            var owned = new GameObject("OwnedAssets").AddComponent<ApartmentOwnedAssets>();
            owned.transform.SetParent(root.transform, false);
            var random = new System.Random(Seed);
            DepartmentStoreMaterials m = DepartmentStoreMaterials.Create(owned, random);
            Transform interior = ApartmentParts.Group(root.transform, InteriorGroupName);
            Transform solids = ApartmentParts.Group(interior, SolidsGroupName);
            Transform seats = ApartmentParts.Group(interior, SeatsGroupName);
            var parts = new ApartmentParts(owned);
            var lathe = new CafeLathe(owned);
            foreach (Material noShadow in m.NoShadowMaterials)
            {
                parts.NoShadows(noShadow);
                lathe.NoShadows(noShadow);
            }

            DepartmentStoreShell.Build(parts, lathe, m, solids, random);
            DepartmentStoreGift.Build(parts, lathe, m, solids, random, owned);
            CheckoutSpot = DepartmentStoreService.Build(parts, lathe, m, solids, interior, random);
            DepartmentStoreSweets.Build(parts, lathe, m, solids, random);
            DepartmentStoreBooks.Build(parts, m, solids, random);
            DepartmentStoreSeating.Build(parts, lathe, m, seats, solids, random);
            parts.Flush(interior, "Merged");
            lathe.Flush(interior, "Turned");

            // 電扶梯和它的井在室內的範圍外（南牆外）：自己一組
            Transform escalatorGroup = ApartmentParts.Group(root.transform, DepartmentStoreEscalator.GroupName);
            var escalatorParts = new ApartmentParts(owned);
            foreach (Material noShadow in m.NoShadowMaterials) escalatorParts.NoShadows(noShadow);
            Escalator = DepartmentStoreEscalator.Build(escalatorGroup, escalatorParts, m, owned);
            escalatorParts.Flush(escalatorGroup, "Merged");

            // 給流程用的東西：活動點、商品位置、商品模型
            foreach (S.Activity a in S.Activities)
                ActivitySpot.Create(root.transform, a.Id, a.Name, a.Player, a.PlayerYaw, a.Heroine, a.HeroineYaw, a.LookTarget, a.PhotoCamera);
            Transform slots = ApartmentParts.Group(root.transform, S.ItemSlotsGroupName);
            foreach (S.ItemSlot slot in S.ItemSlots)
            {
                var go = new GameObject(slot.Name);
                go.transform.SetParent(slots, false);
                go.transform.SetPositionAndRotation(slot.Position, Quaternion.LookRotation(slot.Forward, Vector3.up));
            }
            DepartmentStoreItemModels.Build(root.transform, m, owned, random);

            Transform lighting = ApartmentParts.Group(interior, LightingGroupName);
            _lights = DepartmentStoreLighting.Build(lighting, owned, out ReflectionProbe probe);
            environment.MarkApplied();

            root.SetWalkable(S.CreateWalkable());
            root.CameraBackground = CarLighting.NightSky;
            root.AddSpawn(LocationRoot.DefaultSpawnId, S.StartSpot, S.StartYaw);
            // heroine_start 一定要排在 heroine_books 前面：沒指定出生點時她用第一個（start 旁邊，兩個人一起上來的）
            root.AddSpawn(S.HeroineStartSpawnId, S.HeroineStartSpot, S.HeroineStartYaw);
            root.AddSpawn(S.HeroineBooksSpawnId, S.HeroineBooksSpot, S.HeroineBooksYaw);
            foreach ((Vector3 position, float yaw, string _) in S.PassengerSpots) root.AddPassengerSpot(PassengerPose.Stand, position, yaw);
            // 反射探針最後才拍（要等所有東西都建好）
            probe.RenderProbe();
        }
    }
}
