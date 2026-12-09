using System.Collections.Generic;
using UnityEngine;
using S = Homebound.Runtime.Locations.DepartmentStoreSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 百貨的禮品樓層的燈光：全遊戲最亮的室內（明亮、乾淨、暖白，但不慘白）。即時燈 12 盞，會投影子的只有 2 盞（禮品區中央、書店角中央）；
    /// 其他的光都是發光材質（崁燈、主走道的光帶、間接照明、陳列架的頂板、書架的燈條、展示櫃的燈條、吊燈、落地燈的燈罩）。
    /// 臉上的光：gift_corner 在主題展示桌的重點燈裡；book_corner 有一盞從書架往她臉上照的暖光（<see cref="BookFaceLightName"/>，這個去處最重要的畫面）；
    /// sweets_counter 有一盞從展示櫃上緣往客人臉上照的光（<see cref="ShowcaseFaceLightName"/>，代表櫃子裡的燈和白色的蛋糕反射出來的光），上面還有吊燈。
    /// 沒有會動、會閃的光。環境光比咖啡廳亮約 1.6 倍（推估，照截圖調；[L1] 量販店的書籍、文具 700 lx、婦人服 500 lx）。
    /// </summary>
    public static class DepartmentStoreLighting
    {
        public const string GiftMainLightName = "DeptGiftMainLight";
        public const string BookMainLightName = "DeptBookMainLight";
        public const string AisleLightName = "DeptAisleLight";
        public const string SweetsLightName = "DeptSweetsLight";
        public const string ShowcaseFaceLightName = "DeptShowcaseFaceLight";
        public const string BookFaceLightName = "DeptBookFaceLight";
        public const string ReadingLampLightName = "DeptReadingLampLight";
        public const string CheckoutLightName = "DeptCheckoutLight";
        public const string FeatureLightName = "DeptFeatureLight";
        public const string EscalatorLightName = "DeptEscalatorLight";
        public const string NextShopLightName = "DeptNextShopLight";

        /// <summary>
        /// 環境光（室內沒有烘焙的間接光，靠它補牆面、地板互相反射的光）：暖白，約是咖啡廳（0.375、0.312、0.250）的兩倍——
        /// 白色的天花板、米色的地磚、整面發光的陳列架在真實的賣場裡會把光反射得到處都是（第一版 0.60 截圖看起來灰灰暗暗的）。
        /// </summary>
        public static readonly Color AmbientSky = new Color(0.76f, 0.73f, 0.67f);
        public static readonly Color AmbientEquator = new Color(0.64f, 0.61f, 0.555f);
        public static readonly Color AmbientGround = new Color(0.44f, 0.41f, 0.37f);

        public const float GiftMainIntensity = 3.4f;
        public const float BookMainIntensity = 2.2f;
        public const float AisleIntensity = 2.4f;
        public const float SweetsIntensity = 2.2f;
        public const float ShowcaseFaceIntensity = 0.9f;
        public const float BookFaceIntensity = 1.5f;
        public const float ReadingLampIntensity = 1.1f;
        public const float CheckoutIntensity = 2.0f;
        public const float FeatureIntensity = 3.2f;
        public const float EscalatorIntensity = 1.6f;
        public const float NextShopIntensity = 0.45f;

        public static List<Light> Build(Transform parent, ApartmentOwnedAssets owned, out ReflectionProbe probe)
        {
            var lights = new List<Light>();
            Color warm = DepartmentStoreMaterials.WarmWhite, book = DepartmentStoreMaterials.WarmBook, showcase = DepartmentStoreMaterials.ShowcaseWhite;
            // 會投影子的兩盞：貼著天花板往下照的廣角聚光燈（禮品區中央、書店角中央）
            lights.Add(Spot(parent, GiftMainLightName, S.GiftMainLightPosition, Vector3.down, warm, GiftMainIntensity, 12f, 165f, 0.45f, LightShadows.Soft));
            lights.Add(Spot(parent, BookMainLightName, S.BookMainLightPosition, Vector3.down, new Color(1f, 0.86f, 0.68f), BookMainIntensity, 9f, 160f, 0.45f, LightShadows.Soft));
            // 主走道：兩盞往下照
            lights.Add(Spot(parent, AisleLightName, new Vector3(0f, S.CeilingHeight - 0.05f, 3.6f), Vector3.down, warm, AisleIntensity, 8f, 150f, 0.5f, LightShadows.None));
            lights.Add(Spot(parent, AisleLightName, new Vector3(0f, S.CeilingHeight - 0.05f, 11.6f), Vector3.down, warm, AisleIntensity, 8f, 150f, 0.5f, LightShadows.None));
            // 甜點櫃：吊燈那一帶往下照（蛋糕、排隊的客人），展示櫃上緣往客人的臉照
            lights.Add(Spot(parent, SweetsLightName, new Vector3(2.25f, S.SweetsBulkheadHeight - 0.05f, 3.40f), Vector3.down, showcase, SweetsIntensity, 5f, 140f, 0.5f, LightShadows.None));
            Vector3 sf = S.ShowcaseFaceLightPosition;
            lights.Add(Spot(parent, ShowcaseFaceLightName, sf, new Vector3(S.SweetsActivity.Heroine.x, 1.55f, sf.z) - sf, showcase, ShowcaseFaceIntensity, 2.4f, 120f, 0.4f, LightShadows.None));
            // 書店角：書架往她的臉照的暖光、落地燈
            Vector3 bf = S.BookFaceLightPosition;
            Vector3 face = new Vector3(S.BookActivity.Heroine.x, 1.50f, S.BookActivity.Heroine.z);
            lights.Add(Spot(parent, BookFaceLightName, bf, face - bf, book, BookFaceIntensity, 2.2f, 100f, 0.4f, LightShadows.None));
            lights.Add(Point(parent, ReadingLampLightName, S.FloorLamp.Center + Vector3.up * 1.40f, book, ReadingLampIntensity, 2.6f));
            // 收銀櫃檯、主題展示桌的重點燈、電扶梯口、隔壁店（打烊了，很暗）
            lights.Add(Spot(parent, CheckoutLightName, new Vector3(-4.40f, S.CeilingHeight - 0.05f, 13.60f), Vector3.down, warm, CheckoutIntensity, 5f, 130f, 0.5f, LightShadows.None));
            // 主題展示桌的重點燈：從桌子上方偏西往東斜下照，桌面的東半邊和站在桌前（gift_corner）的兩個人的臉都在光錐裡
            Vector3 featureFrom = S.FeatureTable.Center + new Vector3(-0.40f, S.GiftCofferHeight - 0.05f, 0f);
            Vector3 featureTo = new Vector3(S.GiftActivity.Heroine.x, 1.30f, (S.GiftActivity.Heroine.z + S.GiftActivity.Player.z) / 2f);
            lights.Add(Spot(parent, FeatureLightName, featureFrom, featureTo - featureFrom, warm, FeatureIntensity, 5f, 84f, 0.5f, LightShadows.None));
            lights.Add(Spot(parent, EscalatorLightName, new Vector3(0f, S.CeilingHeight - 0.1f, -1.2f), Vector3.down, warm, EscalatorIntensity, 7f, 120f, 0.5f, LightShadows.None));
            lights.Add(Point(parent, NextShopLightName, new Vector3(0f, 2.5f, S.Depth + S.NextShopRecess + 2.2f), new Color(1f, 0.88f, 0.74f), NextShopIntensity, 4f));

            ApartmentLighting.Ambient(AmbientSky, AmbientEquator, AmbientGround);
            RenderSettings.ambientIntensity = 1f;
            ApartmentLighting.Fog(false, Color.black, 30f, 220f);
            ApartmentLighting.PostProcess(parent, owned, "DeptPost", 0.22f, 0.10f);
            probe = ApartmentLighting.Probe(parent, "DeptProbe", new Vector3(0f, S.CeilingHeight / 2f, S.Depth / 2f), new Vector3(S.Width, S.CeilingHeight, S.Depth), new Color(0.45f, 0.43f, 0.40f));
            return lights;
        }

        static Light Spot(Transform parent, string name, Vector3 position, Vector3 direction, Color color, float intensity, float range, float angle, float inner, LightShadows shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            Vector3 up = Mathf.Abs(Vector3.Dot(direction.normalized, Vector3.up)) > 0.95f ? Vector3.forward : Vector3.up;
            go.transform.localRotation = Quaternion.LookRotation(direction.normalized, up);
            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.spotAngle = angle;
            light.innerSpotAngle = angle * inner;
            light.shadows = shadows;
            light.shadowStrength = 0.75f;
            light.shadowNearPlane = 0.1f;
            return light;
        }

        static Light Point(Transform parent, string name, Vector3 position, Color color, float intensity, float range)
        {
            Light light = ApartmentLighting.Point(parent, name, position, color, intensity, range, LightShadows.None);
            return light;
        }
    }
}
