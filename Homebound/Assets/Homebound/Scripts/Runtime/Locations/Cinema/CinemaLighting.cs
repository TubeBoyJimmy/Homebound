using UnityEngine;
using S = Homebound.Runtime.Locations.CinemaSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 電影院的燈光（放映中：很暗，但看得到人的臉）。
    /// <list type="bullet">
    /// <item>銀幕的光（<see cref="CinemaLocation.ScreenLightName"/>）：銀幕前、朝向觀眾席的聚光燈，不投影子；顏色和亮度跟著銀幕的平均顏色慢慢變
    /// （<see cref="CinemaScreenLight"/>）。燈上有一張不會變的 cookie（<see cref="ScreenLightCookie"/>）：照在坐著的臉的高度上，離燈越近的地方越暗
    /// （補回距離平方的衰減），所以前排和最後一排的臉一樣亮（前排不會過曝）；兩側的牆暗一點。
    /// 這一段最上面的數字可以直接改（交辦的人會在主專案用真的角色再調）。</item>
    /// <item>後面橫走道上方的一盞很暗的暖色崁燈（進門的地方、她站的地方看得清楚），出口指示燈旁邊一盞小小的綠光（照亮指示燈周圍的牆）。都不投影子。</item>
    /// <item>其他都是發光材質：走道邊和後牆的腳燈、側牆上緣的燈槽、牆上的小壁燈、出口的指示燈、放映窗裡的鏡頭；腳燈和燈槽另外有加亮的光暈面片。</item>
    /// <item>環境光是暗的中性灰（沒有烘焙的間接光，靠它讓椅背後面、牆不是全黑），一個反射探針（建好時拍一次），後製和其他地點一樣（不做色調映射）。</item>
    /// </list>
    /// 即時燈一共 3 盞（交辦：≤ 6），會投影子的 0 盞（交辦：≤ 1）。所有會動的光都很慢（之後要在 VR 頭盔裡看）。
    /// </summary>
    public static class CinemaLighting
    {
        // ======== 銀幕的光：這一段的數字可以直接改（交辦的人會在主專案用真的角色再調） ========

        /// <summary>銀幕畫面的亮度倍數（著色器的 _Gain）。畫面本身最亮約 0.8（線性），乘上去之後還是不到 1，不會過曝、不會觸發泛光。</summary>
        public const float ScreenGain = 1.0f;
        /// <summary>
        /// 銀幕的光發出來的亮度（強度 × 顏色的亮度）= <see cref="ScreenLightFloor"/> + <see cref="ScreenLightGain"/> × 平滑過的銀幕平均亮度（線性）。
        /// 對照膚色的測試球調的（CinemaPlayTests：明亮 90–160、平靜 70–130、緊張 45–110，任何時候 ≥ 40）。
        /// 2026-12-10 銀幕變大：面積從 12.2 m² 變成 51.7 m²、約會的座位離它從約 8.5 m 變成 13.1 m，照在約會座位上的光照度約是以前的 1.8 倍
        /// （面積 ÷ 距離²）；燈從銀幕前照過去，到約會座位的距離也變遠，所以燈本身加倍（3 → 6、330 → 660），臉比以前亮一點、還在測試的範圍裡。
        /// 真的角色（MToon）亮度和測試球（標準 Lit）不一樣，以主專案的截圖為準。
        /// </summary>
        public const float ScreenLightFloor = 6.0f;
        public const float ScreenLightGain = 660f;
        /// <summary>銀幕的光的顏色往這個暖白偏多少（0–1）：臉不會隨著畫面藍成一片或紅成一片。</summary>
        public const float ScreenLightWhiteMix = 0.5f;
        public static readonly Color ScreenLightWhite = new Color(1.00f, 0.93f, 0.85f);
        /// <summary>照多遠（公尺）：到最後一排約 13 公尺；再遠一點，最後一排還在範圍的平緩區（URP 的距離衰減在範圍的邊緣會變陡）。</summary>
        public const float ScreenLightRange = 24f;
        /// <summary>光錐的外圈、內圈（度）：整個觀眾席都在內圈裡（角度上幾乎不衰減），亮度的分布由 cookie 決定。</summary>
        public const float ScreenLightAngle = 80f;
        public const float ScreenLightInnerAngle = 74f;
        /// <summary>cookie 的大小（像素）和它在牆、天花板方向（照不到臉的高度的方向）的亮度。</summary>
        public const int ScreenCookieSize = 64;
        public const float ScreenCookieWall = 0.22f;
        /// <summary>坐著的臉離那一排的地板多高（cookie 照這個高度補距離的衰減）。</summary>
        public const float FaceAboveFloor = S.SeatHeight + 0.70f;
        /// <summary>z 這個位置坐著的臉的高度（y）：跟著階梯一層一層。</summary>
        public static float FaceHeightAt(float z) => S.FloorAt(z) + FaceAboveFloor;
        /// <summary>「明亮」的段落整個銀幕的平均亮度大約多少（光束、鏡頭的亮度用它當 1）。</summary>
        public const float ScreenReferenceLuminance = 0.30f;

        // ======== 放映的光束、鏡頭 ========

        /// <summary>
        /// 光束的顏色（線性的加亮量；很淡）。亮度 = 這個顏色 ×（<see cref="BeamFloor"/> + 其餘 × 銀幕的亮度 ÷ <see cref="ScreenReferenceLuminance"/>）。
        /// 光束的正面和背面都畫（兩層相加）：從側面看，靠放映窗那一段約加 0.1、靠銀幕那一段約加 0.03（暗的背景上看得出一道淡淡的光，像空氣裡的灰塵）。
        /// </summary>
        public static readonly Color BeamColor = new Color(0.10f, 0.11f, 0.13f);
        public const float BeamFloor = 0.35f;
        /// <summary>放映窗裡的鏡頭（發光）：比光束亮很多，看得到一個小小的亮點。</summary>
        public static readonly Color LensColor = new Color(1.00f, 0.97f, 0.92f) * 1.6f;
        public const float LensFloor = 0.45f;
        public static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        // ======== 其他的光 ========

        /// <summary>腳燈照在地上的光暈（線性的加亮量，中心的值）。</summary>
        public static readonly Color FootGlowColor = new Color(0.022f, 0.015f, 0.009f);
        /// <summary>燈槽照在牆上緣、天花板邊的光（線性的加亮量，最亮那一邊的值）。</summary>
        public static readonly Color CoveGlowColor = new Color(0.014f, 0.010f, 0.0065f);
        /// <summary>前室天花板的小燈照在地上的光暈（線性的加亮量，中心的值）。</summary>
        public static readonly Color VestibuleGlowColor = new Color(0.024f, 0.019f, 0.013f);

        /// <summary>
        /// 後面橫走道上方的崁燈（很暗的暖白）：進門的地方、heroine_row 看得清楚。天花板 7.0 m 高（以前 4.6 m），
        /// 照到地上、臉上的亮度要和以前差不多：強度約 × (5.5 ÷ 3.1)²、光錐收窄一點（只照橫走道這一帶）。
        /// </summary>
        public static readonly Color RearDownlightColor = new Color(1.00f, 0.84f, 0.66f);
        public const float RearDownlightIntensity = 7.5f;
        public static readonly Vector3 RearDownlightPosition = new Vector3(0.70f, S.CeilingHeight - 0.10f, 1.05f);
        public const float RearDownlightRange = 10.0f;
        public const float RearDownlightAngle = 70f;

        /// <summary>出口的指示燈旁邊的綠光（照亮指示燈周圍的牆，範圍很小）。</summary>
        public static readonly Color ExitGlowColor = new Color(0.25f, 1.00f, 0.50f);
        public const float ExitGlowIntensity = 0.45f;
        public const float ExitGlowRange = 2.2f;

        /// <summary>環境光（天花板方向、水平、地板方向）：暗的中性灰，椅背後面、牆不是全黑。也是臉在畫面最暗的時候的底。</summary>
        public static readonly Color AmbientSky = new Color(0.17f, 0.17f, 0.19f);
        public static readonly Color AmbientEquator = new Color(0.18f, 0.17f, 0.18f);
        public static readonly Color AmbientGround = new Color(0.095f, 0.085f, 0.085f);
        /// <summary>鏡頭的背景色、反射探針的背景（整個廳是封閉的，幾乎看不到）。</summary>
        public static readonly Color Background = new Color(0.004f, 0.004f, 0.006f);
        /// <summary>很淡的霧（遠的牆暗一點；其他地點也都用線性的霧，同一種著色器變體）。</summary>
        public static readonly Color HazeColor = new Color(0.006f, 0.006f, 0.008f);
        public const float HazeStart = 6f;
        public const float HazeEnd = 60f;
        public const float BloomIntensity = 0.30f;
        public const float VignetteIntensity = 0.15f;

        /// <summary>建燈、環境、後製、反射探針；把跟著銀幕的燈接到銀幕上。回傳反射探針（整個地點建好之後再拍）。</summary>
        public static ReflectionProbe Build(Transform lighting, ApartmentOwnedAssets owned, CinemaMaterials m, CinemaScreen screen, out CinemaScreenLight follower)
        {
            Light screenLight = Spot(lighting, CinemaLocation.ScreenLightName, S.ScreenLightPosition, S.ScreenLightTarget, ScreenLightWhite, 1f,
                ScreenLightRange, ScreenLightAngle, ScreenLightInnerAngle);
            screenLight.cookie = ScreenLightCookie(owned, screenLight.transform.position, screenLight.transform.rotation, ScreenLightAngle);
            follower = lighting.gameObject.AddComponent<CinemaScreenLight>();
            follower.Setup(screen, screenLight, m.Beam, m.Lens);

            Spot(lighting, CinemaLocation.RearDownlightName, RearDownlightPosition, RearDownlightPosition + new Vector3(0f, -1f, 0.05f), RearDownlightColor,
                RearDownlightIntensity, RearDownlightRange, RearDownlightAngle, RearDownlightAngle * 0.45f);
            ApartmentLighting.Point(lighting, CinemaLocation.ExitGlowName, S.ExitSignCenter + new Vector3(-0.30f, -0.10f, 0f), ExitGlowColor, ExitGlowIntensity,
                ExitGlowRange, LightShadows.None);

            ApartmentLighting.Ambient(AmbientSky, AmbientEquator, AmbientGround);
            ApartmentLighting.Fog(true, HazeColor, HazeStart, HazeEnd);
            ApartmentLighting.PostProcess(lighting, owned, "CinemaPost", BloomIntensity, VignetteIntensity);
            Bounds room = S.InteriorBounds;
            return ApartmentLighting.Probe(lighting, "CinemaProbe", room.center, room.size, Background);
        }

        /// <summary>
        /// 光從 position 往 dir 走，第一次碰到坐著的臉的高度（跟著階梯一層一層，<see cref="FaceHeightAt"/>）的地方；碰不到（往上、往後牆、超出廳）回傳 false。
        /// 每 8 公分走一步（cookie 只有 64 × 64，夠用）。
        /// </summary>
        public static bool HitFaceHeight(Vector3 position, Vector3 dir, out Vector3 hit, out float distance)
        {
            hit = position;
            distance = 0f;
            if (dir.y > -0.02f) return false;
            for (float t = 0.08f; t < 30f; t += 0.08f)
            {
                Vector3 p = position + dir * t;
                if (p.z < 0f || p.z > S.Depth || Mathf.Abs(p.x) > S.HalfWidth) return false;
                if (p.y <= FaceHeightAt(p.z))
                {
                    hit = p;
                    distance = t;
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 銀幕的光的 cookie（不會變）：每一個像素是光錐裡的一個方向（聚光燈的 cookie 的對應：u 是燈的右邊、v 是燈的上面，整張是整個外圈的角度）。
        /// 往下照到坐著的臉的高度（跟著階梯，<see cref="FaceHeightAt"/>）的方向：值 = (到那裡的距離 ÷ 到最後一排的距離)²，補回距離平方的衰減（最多 1），
        /// 再往兩側（走道、牆）慢慢降到一半；照不到那個高度的方向（往上、往後牆）是 <see cref="ScreenCookieWall"/>。
        /// </summary>
        public static Texture2D ScreenLightCookie(ApartmentOwnedAssets owned, Vector3 position, Quaternion rotation, float spotAngle)
        {
            int n = ScreenCookieSize;
            var texture = owned.Add(new Texture2D(n, n, TextureFormat.RGBA32, false, true)
            {
                name = "CinemaScreenLightCookie",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            });
            float tan = Mathf.Tan(spotAngle * 0.5f * Mathf.Deg2Rad);
            var backRow = new Vector3(0f, FaceHeightAt(S.BackRowZ), S.BackRowZ);
            float reference = Vector3.Distance(position, backRow);
            var pixels = new Color32[n * n];
            for (int j = 0; j < n; j++)
            {
                for (int i = 0; i < n; i++)
                {
                    var local = new Vector3((2f * (i + 0.5f) / n - 1f) * tan, (2f * (j + 0.5f) / n - 1f) * tan, 1f);
                    Vector3 dir = rotation * local.normalized;
                    float value = ScreenCookieWall;
                    if (HitFaceHeight(position, dir, out Vector3 hit, out float distance))
                    {
                        float compensation = Mathf.Min(1f, distance * distance / (reference * reference));
                        float side = Mathf.Lerp(1f, 0.5f, CinemaPicture.SmoothStep(S.BlockOuterX + 0.2f, S.HalfWidth, Mathf.Abs(hit.x)));
                        value = Mathf.Max(compensation * side, 0.08f);
                    }
                    else if (dir.y < -0.02f)
                    {
                        value = 0.08f;
                    }
                    byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(value * 255f), 0, 255);
                    pixels[j * n + i] = new Color32(b, b, b, b);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        /// <summary>不投影子的聚光燈：從 position 照向 target；angle、innerAngle 是光錐的外圈、內圈（度）。</summary>
        static Light Spot(Transform parent, string name, Vector3 position, Vector3 target, Color color, float intensity, float range, float angle, float innerAngle)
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
            light.innerSpotAngle = innerAngle;
            light.shadows = LightShadows.None;
            return light;
        }
    }
}
