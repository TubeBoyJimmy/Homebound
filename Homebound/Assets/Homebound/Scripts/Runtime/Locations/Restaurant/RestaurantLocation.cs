using System.Collections.Generic;
using UnityEngine;
using S = Homebound.Runtime.Locations.RestaurantSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 餐廳（地點 restaurant，Public，有背景客人）：住家站附近、街角的一家小洋食屋，永遠是晚上（晚餐時段）。尺寸與配置見 <see cref="RestaurantSpec"/>。
    /// <list type="bullet">
    /// <item>外殼（<see cref="RestaurantShell"/>）：木地板、下半木板上半灰泥的牆、深色的木樑；南牆是店門和店面的窗（下半掛咖啡廳窗簾），西牆是臨小巷的三格窗；
    /// 北邊是客席和廚房之間的隔牆（出菜口、廚房的門）。</item>
    /// <item>桌椅（<see cref="RestaurantFurniture"/>）：約會桌（西北角的窗邊：她坐靠隔牆的長椅、你坐走道側的椅子）、西窗的兩人桌、中間的兩張四人桌、
    /// 東牆的沙發座和三張兩人桌，一共 18 席。</item>
    /// <item>開放式廚房（<see cref="RestaurantKitchen"/>）：出菜檯、保溫燈，後面的爐台、抽油煙機、鍋子、層架、冰箱（看得到、走不進去）。</item>
    /// <item>小東西（<see cref="RestaurantProps"/>）：紅白格子的餐墊、刀叉、水杯、小花瓶；門口的櫃檯、餐具櫃、傘架、盆栽。</item>
    /// <item>牆上和天花板（<see cref="RestaurantDecor"/>）：掛畫、裝飾盤、壁燈、每張桌子上方的吊燈、吸頂燈、崁燈、菜單板、招牌。</item>
    /// <item>窗外（<see cref="RestaurantStreetView"/>）：夜晚的街道和小巷。</item>
    /// <item>給流程用的東西：約會桌上的 <see cref="RestaurantSpec.HeroineDishSpotName"/>、<see cref="RestaurantSpec.PlayerDishSpotName"/>，
    /// 和根物件上的 <see cref="RestaurantService"/>（上菜、收走）。</item>
    /// </list>
    /// 內容規則：不賣酒（沒有酒瓶、酒杯、啤酒機、酒櫃，飲料只有水和茶）；沒有任何文字、標誌、品牌（菜單板、招牌只有色塊和圖形）；
    /// 沒有兒童座椅、兒童餐具、電視；沒有人像、監視器、鏡子；沒有店員的模型。
    /// 裝飾零件依材質合併；牆、地板、家具本體有不可見的碰撞體（都在 Solids 群組）。室內的東西放在 <see cref="InteriorGroupName"/> 群組，
    /// 窗外的街景放在 <see cref="ExteriorGroupName"/> 群組。會投影子的即時燈只有兩盞（<see cref="MainLightName"/>、<see cref="WestLightName"/>）。
    /// 建出來的材質、貼圖、網格都登記在 OwnedAssets（<see cref="ApartmentOwnedAssets"/>），地點刪掉時一起釋放。
    /// </summary>
    public sealed class RestaurantLocation : LocationBuilder
    {
        public const string InteriorGroupName = "Interior";
        public const string ExteriorGroupName = "Exterior";
        public const string SolidsGroupName = "Solids";
        public const string SeatsGroupName = "Seats";
        public const string DateTableGroupName = "DateTable";
        public const string MainLightName = "RestaurantMainLight";
        public const string WestLightName = "RestaurantWestLight";
        public const string PendantLightName = "RestaurantPendantLight";
        /// <summary>約會桌上方那一盞吊燈的光（暖色，照得到兩個人的臉）。</summary>
        public const string DateTableLightName = "RestaurantDateTableLight";
        public const string KitchenLightName = "RestaurantKitchenLight";

        const int Seed = 20261210;

        /// <summary>環境光（室內沒有烘焙的間接光，靠它補牆面互相反射的光）：暖色，比咖啡廳亮一點（看得清楚人的臉）。</summary>
        static readonly Color AmbientSky = new Color(0.39f, 0.32f, 0.255f);
        static readonly Color AmbientEquator = new Color(0.33f, 0.275f, 0.22f);
        static readonly Color AmbientGround = new Color(0.22f, 0.18f, 0.145f);
        /// <summary>窗外遠處的夜霧：城市的光害（比夜空亮一點、偏紫）。</summary>
        static readonly Color CityHaze = new Color(0.030f, 0.028f, 0.042f);
        /// <summary>燈的強度（對照截圖調的）。</summary>
        public const float MainLightIntensity = 2.1f;
        public const float PendantLightIntensity = 1.3f;
        public const float DateTableLightIntensity = 1.6f;
        public const float KitchenLightIntensity = 2.6f;

        /// <summary>約會桌上放餐點的兩個位置（Build 之後才有）。</summary>
        public Transform HeroineDishSpot { get; private set; }
        public Transform PlayerDishSpot { get; private set; }
        /// <summary>這個地點建立的即時燈光。</summary>
        public IReadOnlyList<Light> RealtimeLights => _lights;

        readonly List<Light> _lights = new List<Light>();

        public override void Build(LocationRoot root)
        {
            var owned = new GameObject("OwnedAssets").AddComponent<ApartmentOwnedAssets>();
            owned.transform.SetParent(root.transform, false);
            var random = new System.Random(Seed);
            RestaurantMaterials m = RestaurantMaterials.Create(owned, random);
            Transform interior = ApartmentParts.Group(root.transform, InteriorGroupName);
            Transform exterior = ApartmentParts.Group(root.transform, ExteriorGroupName);
            Transform solids = ApartmentParts.Group(interior, SolidsGroupName);
            Transform seats = ApartmentParts.Group(interior, SeatsGroupName);
            var parts = new ApartmentParts(owned);
            var lathe = new CafeLathe(owned);
            foreach (Material noShadow in m.NoShadowMaterials)
            {
                parts.NoShadows(noShadow);
                lathe.NoShadows(noShadow);
            }

            RestaurantShell.Build(parts, m, solids);
            RestaurantFurniture.Build(parts, m, seats, solids);
            RestaurantKitchen.Build(parts, lathe, m, solids);
            RestaurantProps.Build(parts, lathe, m, solids, random);
            RestaurantDecor.Build(parts, lathe, m, interior, owned);
            parts.Flush(interior, "Merged");
            lathe.Flush(interior, "Turned");
            RestaurantStreetView.Build(exterior, owned, m, random);

            // 給流程用的東西：約會桌上放餐點的兩個位置（空的 Transform，forward 朝向坐在那裡的人）和上菜的服務
            Transform dateTable = ApartmentParts.Group(interior, DateTableGroupName);
            HeroineDishSpot = DishSpot(dateTable, S.HeroineDishSpotName, S.HeroineDishSpot);
            PlayerDishSpot = DishSpot(dateTable, S.PlayerDishSpotName, S.PlayerDishSpot);
            Transform served = ApartmentParts.Group(interior, RestaurantService.ServedGroupName);
            root.gameObject.AddComponent<RestaurantService>().Setup(new[] { HeroineDishSpot, PlayerDishSpot }, served, owned, m.Ceramic, m.Food);
            // 客人桌上的東西（第八批）：跟著背景客人坐的位置擺；沒人坐的位置是本來的餐巾和刀叉（約會桌的在 RestaurantProps 裡，固定不動）
            root.gameObject.AddComponent<RestaurantTables>().Setup(root, interior, owned, m);

            ReflectionProbe probe = BuildLighting(interior, owned);
            foreach (Light light in exterior.GetComponentsInChildren<Light>()) _lights.Add(light);

            root.SetWalkable(S.CreateWalkable());
            root.CameraBackground = CarLighting.NightSky;
            root.AddSpawn(LocationRoot.DefaultSpawnId, S.StartSpot, S.StartYaw);
            root.AddSpawn(S.HeroineTableSpawnId, S.HeroineTableSpot, S.HeroineTableYaw);
            foreach ((Vector3 position, float yaw) in S.WaitingSpots) root.AddPassengerSpot(PassengerPose.Stand, position, yaw);
            // 反射探針最後才拍（要等所有東西都建好）
            probe.RenderProbe();
        }

        static Transform DishSpot(Transform parent, string name, (Vector3 position, Vector3 forward) spot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(spot.position, Quaternion.LookRotation(spot.forward, Vector3.up));
            return go.transform;
        }

        // ---- 燈光 ----

        /// <summary>
        /// 即時燈（一共 12 盞，投影子的 2 盞）：天花板的兩盞吸頂燈（投影子）、每張桌子上方一盞吊燈（7 盞，約會桌那一盞叫 <see cref="DateTableLightName"/>）、
        /// 廚房一盞、窗外兩盞路燈（在 <see cref="RestaurantStreetView"/>）。其他的光都是發光材質（壁燈、崁燈、保溫燈、抽油煙機的燈）。
        /// 沒有會動、會閃的光。環境光、夜霧、後製、反射探針（建好之後拍一次）。
        /// </summary>
        ReflectionProbe BuildLighting(Transform interior, ApartmentOwnedAssets owned)
        {
            Transform lighting = ApartmentParts.Group(interior, "Lighting");
            // 會投影子的只有這兩盞：貼著天花板往下照的廣角聚光燈（點光源離天花板太近，天花板上會有一大塊過曝的亮斑）
            _lights.Add(Spot(lighting, MainLightName, S.MainLightPosition, RestaurantMaterials.WarmWhite, MainLightIntensity, 10f, 172f, 0.45f, LightShadows.Soft));
            _lights.Add(Spot(lighting, WestLightName, S.WestLightPosition, RestaurantMaterials.WarmWhite, MainLightIntensity, 10f, 172f, 0.45f, LightShadows.Soft));
            // 每張桌子上方的吊燈：往下照、角度很寬（坐著的人的臉在光錐裡），不投影子
            foreach (S.Table t in S.Tables)
            {
                string name = t.IsDate ? DateTableLightName : PendantLightName;
                float intensity = t.IsDate ? DateTableLightIntensity : PendantLightIntensity;
                _lights.Add(Spot(lighting, name, new Vector3(t.Center.x, S.PendantBottom + 0.03f, t.Center.z), RestaurantMaterials.WarmLight, intensity, 3.0f,
                    S.PendantSpotAngle, S.PendantInnerAngle / S.PendantSpotAngle, LightShadows.None));
            }
            // 廚房：往下照的聚光燈，範圍只到出菜口附近（不會穿過隔牆照到客席）
            _lights.Add(Spot(lighting, KitchenLightName, S.KitchenLightPosition, RestaurantMaterials.KitchenWhite, KitchenLightIntensity, S.KitchenLightRange,
                150f, 0.6f, LightShadows.None));

            ApartmentLighting.Ambient(AmbientSky, AmbientEquator, AmbientGround);
            ApartmentLighting.Fog(true, CityHaze, 30f, 220f);
            ApartmentLighting.PostProcess(lighting, owned, "RestaurantPost", 0.40f, 0.14f);
            return ApartmentLighting.Probe(lighting, "RestaurantProbe", new Vector3(0f, S.CeilingHeight / 2f, S.Depth / 2f),
                new Vector3(S.Width, S.CeilingHeight, S.Depth), CarLighting.NightSky);
        }

        /// <summary>往下照的聚光燈。angle 是光錐的角度（度），inner 是內圈角度的比例。</summary>
        static Light Spot(Transform parent, string name, Vector3 position, Color color, float intensity, float range, float angle, float inner, LightShadows shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.spotAngle = angle;
            light.innerSpotAngle = angle * inner;
            light.shadows = shadows;
            light.shadowStrength = 0.8f;
            light.shadowNearPlane = 0.1f;
            return light;
        }
    }
}
