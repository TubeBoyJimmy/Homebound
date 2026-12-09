using UnityEngine;
using S = Homebound.Runtime.Locations.AquariumSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 水族館的燈光（永遠是晚上的夜間開館：廳裡很暗，主要的光是水槽）：
    /// <list type="bullet">
    /// <item>水槽的藍光（<see cref="AquariumLocation.TankLightName"/>）：唯一會投影子的即時燈。放在壓克力後面的水裡往廳裡照，
    /// 窗框的影子就是窗的形狀，長椅和人的影子往入口拉長。</item>
    /// <item>水槽的散光（不投影子）、約會長椅的暖白補光（不投影子、弱一點，臉才看得清楚）、走廊的一盞小燈、兩座圓柱水槽旁邊的淡藍光（照到站著看水母的人）。</item>
    /// <item>環境光是很暗的藍（沒有烘焙的間接光，靠它讓牆和天花板不是全黑）；不用霧（室內）；後製和其他地點一樣
    /// （<see cref="ApartmentLighting.PostProcess"/>：輕微的 Bloom、不做色調映射、關掉範本預設的暗角和動態模糊），水的感覺不靠後製。</item>
    /// <item>一個反射探針（建好之後拍一次，不是每幀更新）。</item>
    /// </list>
    /// 顏色、強度在 <see cref="AquariumSpec"/>（藍光和補光）和這裡（環境光）。
    /// </summary>
    public static class AquariumLighting
    {
        /// <summary>環境光（天花板方向、水平、地板方向）：很暗的藍。</summary>
        public static readonly Color AmbientSky = new Color(0.095f, 0.130f, 0.175f);
        public static readonly Color AmbientEquator = new Color(0.075f, 0.100f, 0.135f);
        public static readonly Color AmbientGround = new Color(0.036f, 0.043f, 0.055f);
        /// <summary>鏡頭的背景色（整個廳是封閉的，幾乎看不到；反射探針也用它）。</summary>
        public static readonly Color Background = new Color(0.008f, 0.012f, 0.022f);
        /// <summary>走廊的燈、圓柱水槽旁邊的燈。</summary>
        public static readonly Color CorridorLightColor = new Color(1.00f, 0.84f, 0.64f);
        public const float CorridorLightIntensity = 0.35f;
        public static readonly Color JellyLightColor = new Color(0.58f, 0.62f, 1.00f);
        public const float JellyLightIntensity = 0.8f;

        public static ReflectionProbe Build(Transform lighting, ApartmentOwnedAssets owned)
        {
            Spot(lighting, AquariumLocation.TankLightName, S.TankLightPosition, S.TankLightTarget, S.TankLightColor, S.TankLightIntensity,
                S.TankLightRange, S.TankLightAngle, LightShadows.Soft);
            ApartmentLighting.Point(lighting, AquariumLocation.TankFillName, S.TankFillPosition, S.TankFillColor, S.TankFillIntensity, S.TankFillRange, LightShadows.None);
            Spot(lighting, AquariumLocation.DateFillName, S.DateFillPosition, S.DateFillTarget, S.DateFillColor, S.DateFillIntensity,
                S.DateFillRange, S.DateFillAngle, LightShadows.None);
            ApartmentLighting.Point(lighting, AquariumLocation.CorridorLightName, AquariumHall.CorridorLightPosition, CorridorLightColor, CorridorLightIntensity, 4.5f, LightShadows.None);
            foreach (Vector3 c in S.JellyColumns)
            {
                var p = new Vector3(c.x - Mathf.Sign(c.x) * 0.75f, 1.7f, c.z);
                ApartmentLighting.Point(lighting, AquariumLocation.JellyLightName, p, JellyLightColor, JellyLightIntensity, 2.6f, LightShadows.None);
            }
            ApartmentLighting.Ambient(AmbientSky, AmbientEquator, AmbientGround);
            ApartmentLighting.Fog(false, Background, 30f, 200f);
            ApartmentLighting.PostProcess(lighting, owned, "AquariumPost", 0.35f, 0.18f);
            return ApartmentLighting.Probe(lighting, "AquariumProbe", new Vector3(0f, S.CeilingHeight / 2f, S.Depth / 2f),
                new Vector3(S.Width, S.CeilingHeight, S.Depth), Background);
        }

        /// <summary>聚光燈：從 position 照向 target，angle 是光錐的角度（度）。</summary>
        public static Light Spot(Transform parent, string name, Vector3 position, Vector3 target, Color color, float intensity, float range, float angle, LightShadows shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.LookRotation((target - position).normalized, Vector3.up);
            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.spotAngle = angle;
            light.innerSpotAngle = angle * 0.5f;
            light.shadows = shadows;
            light.shadowStrength = 0.8f;
            light.shadowNearPlane = 0.1f;
            return light;
        }
    }
}
