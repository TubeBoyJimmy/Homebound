using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 海邊的「時刻」：太陽的方向和顏色、天空、雲、海的顏色、環境光、霧、補光、路燈開不開，全部集中在這裡。
    /// 現在只有一組（<see cref="Sunset"/>：太陽在海平面上方 3.5 度的傍晚）；之後要做「日落之後」只要另外寫一組，交給 <see cref="BeachLocation"/>。
    /// <para>
    /// 顏色都用 sRGB 寫（和調色盤上看到的一樣），交給著色器之前才換成線性（<see cref="Linear"/>）；強度另外乘。
    /// 方位：<see cref="SunAzimuth"/> 從正對海（+Z）往左（−X）轉為正。
    /// </para>
    /// </summary>
    public sealed class BeachTimeOfDay
    {
        public string Name;

        // ---- 太陽 ----

        /// <summary>太陽的方位（度）：0 = 正對海，正的往左（西）。</summary>
        public float SunAzimuth;
        /// <summary>太陽圓盤中心的仰角（度）。</summary>
        public float SunElevation;
        /// <summary>
        /// 方向光（陽光）的仰角（度）：比圓盤高一點，水平的地面（木棧道、沙）才照得到一點暖的直射光、影子不會長到幾十公尺
        /// （推估的取捨；影子的方向和太陽一樣）。
        /// </summary>
        public float LightElevation;
        /// <summary>太陽圓盤的顏色和亮度（HDR）。</summary>
        public Color SunDiscColor;
        public float SunDiscIntensity;
        /// <summary>陽光（方向光）的顏色和強度。</summary>
        public Color SunLightColor;
        public float SunLightIntensity;

        // ---- 天空 ----

        public Color Zenith;
        /// <summary>仰角 20–30 度一帶的天空。</summary>
        public Color UpperSky;
        /// <summary>和太陽反方向的地平線（淡淡的粉紫）。</summary>
        public Color HorizonAway;
        /// <summary>太陽那一側的地平線（金橘）。</summary>
        public Color HorizonSun;
        /// <summary>太陽周圍的光暈。</summary>
        public Color SunGlow;
        public float SunGlowIntensity;
        /// <summary>雲被太陽照到的一面、背光（厚）的一面。</summary>
        public Color CloudLit;
        public Color CloudShade;
        /// <summary>雲量（0–1）。</summary>
        public float CloudCover;

        // ---- 海 ----

        /// <summary>深的海水本身的顏色（不含反射）。</summary>
        public Color SeaDeep;
        /// <summary>淺的地方、浪頭被太陽透過去的顏色。</summary>
        public Color SeaShallow;
        public Color Foam;
        /// <summary>海面上陽光反光帶的強度。</summary>
        public float GlitterIntensity;

        // ---- 環境光、霧、補光 ----

        /// <summary>環境光（三色）：朝上的面、水平的面、朝下的面。</summary>
        public Color AmbientSky;
        public Color AmbientEquator;
        public Color AmbientGround;
        public float AmbientIntensity;
        public Color FogColor;
        public float FogStart;
        public float FogEnd;
        /// <summary>補光（陸地那一側的天空和沙灘反射上來的光，不投影子）：照逆光的臉。</summary>
        public Color FillColor;
        public float FillIntensity;
        /// <summary>路燈亮不亮（傍晚太陽還沒下山：不亮）。</summary>
        public bool LampsOn;
        /// <summary>鏡頭的背景色（天空的球外面；平常看不到）。</summary>
        public Color Background;

        /// <summary>
        /// 傍晚：太陽在海平面上方 3.5 度（大約日落前 20 分鐘），天空從頭頂的藍過渡到地平線的金橘，反方向的地平線帶一點粉紫；
        /// 幾條薄雲被照成橘粉色。整個場景是暖的逆光。
        /// </summary>
        public static BeachTimeOfDay Sunset => new BeachTimeOfDay
        {
            Name = "傍晚",
            SunAzimuth = 12f,
            SunElevation = 3.5f,
            LightElevation = 6.5f,
            SunDiscColor = new Color32(255, 226, 170, 255),
            SunDiscIntensity = 9f,
            SunLightColor = new Color32(255, 186, 128, 255),
            SunLightIntensity = 1.35f,

            Zenith = new Color32(52, 84, 148, 255),
            UpperSky = new Color32(132, 146, 196, 255),
            HorizonAway = new Color32(228, 168, 164, 255),
            HorizonSun = new Color32(255, 170, 92, 255),
            SunGlow = new Color32(255, 206, 140, 255),
            SunGlowIntensity = 1f,
            CloudLit = new Color32(255, 150, 122, 255),
            CloudShade = new Color32(104, 84, 114, 255),
            CloudCover = 0.46f,

            SeaDeep = new Color32(18, 42, 60, 255),
            SeaShallow = new Color32(70, 120, 112, 255),
            Foam = new Color32(242, 238, 230, 255),
            GlitterIntensity = 1f,

            AmbientSky = new Color32(150, 146, 168, 255),
            AmbientEquator = new Color32(196, 160, 140, 255),
            AmbientGround = new Color32(126, 104, 84, 255),
            AmbientIntensity = 0.62f,
            FogColor = new Color32(206, 166, 152, 255),
            FogStart = 120f,
            FogEnd = 1900f,
            FillColor = new Color32(255, 222, 196, 255),
            FillIntensity = 0.9f,
            LampsOn = false,
            Background = new Color32(64, 98, 158, 255),
        };

        /// <summary>往太陽圓盤中心的方向（單位向量）。</summary>
        public Vector3 SunDirection => Direction(SunAzimuth, SunElevation);

        /// <summary>陽光照過來的方向的反方向（從地面往光源；方向光的 forward 是它的反向）。</summary>
        public Vector3 LightDirection => Direction(SunAzimuth, LightElevation);

        /// <summary>方位（從 +Z 往 −X 為正）和仰角換成單位向量。</summary>
        public static Vector3 Direction(float azimuth, float elevation)
        {
            float a = azimuth * Mathf.Deg2Rad, e = elevation * Mathf.Deg2Rad;
            return new Vector3(-Mathf.Sin(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Cos(a) * Mathf.Cos(e));
        }

        /// <summary>sRGB 的顏色 × 強度，換成線性的值（交給著色器的向量）。</summary>
        public static Vector4 Linear(Color c, float intensity = 1f)
        {
            Color l = c.linear;
            return new Vector4(l.r * intensity, l.g * intensity, l.b * intensity, c.a);
        }
    }
}
