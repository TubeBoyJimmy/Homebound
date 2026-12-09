using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using S = Homebound.Runtime.Locations.AquariumSpec;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 水族館的燈光（永遠是晚上的夜間開館：暗的展示廳，被一大片發光的水包住）。第二版（2026-12-09）加了夢幻感的光：
    /// <list type="bullet">
    /// <item>水槽的藍光（<see cref="AquariumLocation.TankLightName"/>）：唯一會投影子的即時燈，放在壓克力後面的水裡往廳裡照。
    /// 它的 cookie 是一張會慢慢流動的水波光影（<see cref="AquariumLightMotion"/>），所以地板、長椅、牆、人身上都有水紋的光；
    /// 被長椅、人擋住的地方（影子裡）沒有光紋。</item>
    /// <item>臉上的燈（<see cref="AquariumLocation.FaceLightName"/>）：「水槽映過來的光」，從水槽那一側照約會長椅上兩個人的臉，不投影子、不會動。
    /// 顏色、亮度、位置都在這個類別最上面（<see cref="FaceLightColor"/> 等），交辦的人會在主專案用真的角色再調。</item>
    /// <item>水槽的散光、約會長凳的暖白補光（天花板的小投射燈）（都不投影子）。</item>
    /// <item>第三版（2026-12-10，四區）：入口通道天花板兩盞很暗的暖白崁燈、水母廳兩盞淡紫粉的燈（亮度慢慢起伏）、小魚缸的走廊兩盞崁燈。
    /// 不投影子的燈會穿過牆：每一盞的範圍都只到自己那一區的牆為止（崁燈往下照、範圍短），不會漏到隔壁。</item>
    /// <item>環境光是暗的藍（沒有烘焙的間接光，靠它讓牆、天花板、長凳的背面不是全黑）；空氣裡很淡的藍（線性的霧，<see cref="HazeColor"/>）：
    /// 遠的、暗的地方帶一點藍，不會黑成一片。</item>
    /// <item>後製是這個地點自己的：泛光比其他地點強一點（發光的東西有柔邊），其他和公寓一樣（不做色調映射、關掉動態模糊）。</item>
    /// <item>一個反射探針（建好之後拍一次，不是每幀更新），範圍是大水槽廳：亮面的地板映出水槽的藍。其他區的材質不反射環境。</item>
    /// </list>
    /// 加亮的面片（天花板、牆上的水波光、漂浮的光點、窗口落下的光柱）在 <see cref="AquariumDreamLights"/>。
    /// 不用光線追蹤：這一版 URP 的 Surface Cache GI、螢幕空間反射要改 Player 設定（Scripting Define Symbols）才編得進來，所以這裡全部是一般的即時燈和加亮的面片。
    /// 會投影子的即時燈只有一盞；即時燈一共 10 盞（AquariumPlayTests 的上限是 10；VR 的渲染設定每個物件最多吃 4 盞，大水槽廳剛好 4 盞）。
    /// </summary>
    public static class AquariumLighting
    {
        // ======== 臉上的燈（水槽的反光）：這一段的數字可以直接改（交辦的人會在主專案用真的角色再調） ========

        /// <summary>
        /// 臉上的燈的顏色（sRGB）：水槽映過來的淡青白光。比水槽的藍光白很多：膚色才不會藍到像生病
        /// （AquariumPlayTests 量測試球：亮部的 紅 ÷ 藍 ≥ 0.75）。要更暖就把藍降一點、紅加一點。
        /// </summary>
        public static readonly Color FaceLightColor = new Color(0.88f, 0.93f, 1.00f);
        /// <summary>
        /// 臉上的燈的強度（URP 的強度；燈到臉約 2 公尺）。量測試球（膚色 sRGB 224, 172, 150）亮部的平均亮度目標是 110–170（sRGB 0–255）。
        /// 真的角色（MToon）亮度和測試球（標準 Lit）不一樣，以主專案的截圖為準。
        /// </summary>
        public const float FaceLightIntensity = 5.8f;
        /// <summary>燈的位置：約會長椅正前方 2 公尺、靠水槽那一側、比坐著的臉高一點。看不到燈具（是「水槽映過來的光」）。</summary>
        public static readonly Vector3 FaceLightPosition = new Vector3(S.DateBench.CenterX, 1.50f, S.FrontRowZ + 2.00f);
        /// <summary>照向哪裡：兩個約會座位的中間、坐著的臉的高度（座面上方 0.68 公尺）。</summary>
        public static readonly Vector3 FaceLightTarget = new Vector3(S.DateBench.CenterX, S.SeatHeight + 0.68f, S.FrontRowZ);
        /// <summary>照多遠（公尺）：到臉約 2 公尺；這盞燈不投影子，照太遠會穿過長椅、在長椅後面的地上留一片光，所以 3.3 公尺就停。</summary>
        public const float FaceLightRange = 3.3f;
        /// <summary>光錐的角度（度；內圈是一半）：兩張臉都在內圈裡，地板在光錐外。</summary>
        public const float FaceLightAngle = 58f;

        // ======== 水槽的光的水波光影（cookie，見 AquariumLightMotion） ========

        /// <summary>cookie 的大小（像素）：太小的話光紋只剩雜點，投到長椅、人身上看不出水紋。</summary>
        public const int CausticCookieSize = 512;
        /// <summary>cookie 上水波光影重複幾次：水槽的光的光錐很寬（112°），3 次大約是長椅那裡一格 1 公尺、窗前一格 0.4 公尺。</summary>
        public const float CausticCookieTiles = 3f;
        /// <summary>
        /// cookie 在亮紋以外的亮度（0–1）：越低光紋越明顯，但整體越暗。水槽的光的強度（<see cref="AquariumSpec.TankLightIntensity"/>）
        /// 已經照這個數字補回來，平均亮度和沒有 cookie 時差不多，亮紋的地方比較亮。
        /// </summary>
        public const float CausticCookieFloor = 0.45f;
        /// <summary>cookie 的亮紋倍數（水波光影的圖樣本身大部分是暗的，乘一點才看得出光紋）。</summary>
        public const float CausticCookieGain = 1.6f;

        // ======== 環境光、背景、其他燈 ========

        /// <summary>
        /// 環境光（天花板方向、水平、地板方向）：暗的藍，比第一版亮（第一版從入口看進去有一大片純黑：長椅的背面、天花板、窗兩側的牆）。
        /// 地板方向（照天花板）也亮一點：被水槽的光照亮的地板會把藍光反射上去。
        /// </summary>
        public static readonly Color AmbientSky = new Color(0.15f, 0.20f, 0.27f);
        public static readonly Color AmbientEquator = new Color(0.13f, 0.175f, 0.235f);
        public static readonly Color AmbientGround = new Color(0.10f, 0.13f, 0.175f);
        /// <summary>鏡頭的背景色（整個廳是封閉的，幾乎看不到；反射探針也用它）。</summary>
        public static readonly Color Background = new Color(0.008f, 0.012f, 0.022f);
        /// <summary>
        /// 空氣裡很淡的藍（水槽的光在空氣裡散開）：線性的霧，從鏡頭開始、<see cref="HazeEnd"/> 公尺完全變成這個顏色。
        /// 遠的、暗的牆和天花板帶一點藍，不會黑成一片；近的人、長椅幾乎不受影響（2 公尺內不到一成）。
        /// 水槽裡（自己的著色器）不吃霧，所以水槽還是最亮、最清楚的。其他地點也都用線性的霧（同一種著色器變體）。
        /// </summary>
        public static readonly Color HazeColor = new Color(0.065f, 0.11f, 0.17f);
        /// <summary>第三版：廳變大（長凳離窗 6.5 m、廳深 14 m），霧的距離從 24 拉到 36 公尺：坐在長凳上看窗，空氣的藍不到兩成。</summary>
        public const float HazeEnd = 36f;

        /// <summary>
        /// 入口通道天花板的兩盞崁燈（很暗的暖白，往下照、不投影子）：一盞在 start 前面一點（走進來的地方不會黑成一片），一盞在通道中段。
        /// 範圍短（崁燈的光錐落到地上就停），不會穿牆照到水母廳、回到入口的走廊。
        /// </summary>
        public static readonly Color EntranceDownlightColor = new Color(1.00f, 0.86f, 0.68f);
        public const float EntranceDownlightIntensity = 6.0f;
        public static readonly Vector3 EntranceDownlightPosition = new Vector3(0f, 2.94f, 2.3f);
        public const float EntranceDownlightRange = 3.9f;
        public const float EntranceDownlightAngle = 110f;
        /// <summary>通道中段的崁燈（比入口那盞更暗：越往裡越暗，盡頭是水母廳透出來的紫光）。</summary>
        public static readonly Color CorridorLightColor = new Color(1.00f, 0.84f, 0.64f);
        public const float CorridorLightIntensity = 2.4f;
        public static readonly Vector3 CorridorLightPosition = new Vector3(0f, 2.94f, 7.0f);
        public const float CorridorLightRange = 3.5f;
        public const float CorridorLightAngle = 110f;
        /// <summary>
        /// 水母廳的兩盞燈：淡紫、偏粉的淡紫（點綴，照到站著看水母的人和附近的牆），亮度慢慢起伏。
        /// 一盞在大圓柱的東北邊（靠中圓柱），一盞在大圓柱和西牆的全景水槽之間；範圍 4.0 m，碰不到入口通道的地板和天花板。
        /// </summary>
        public static readonly Color JellyLightColor = new Color(0.80f, 0.60f, 1.00f);
        public static readonly Color JellyLightColor2 = new Color(0.95f, 0.62f, 0.95f);
        public const float JellyLightIntensity = 1.1f;
        public const float JellyLightRange = 4.0f;
        public static readonly Vector3[] JellyLightPositions = { new Vector3(-5.6f, 2.5f, 7.9f), new Vector3(-9.6f, 2.4f, 6.0f) };
        /// <summary>水母那一側的燈慢慢起伏：週期（秒）、幅度（± 倍數）。很慢、很小，不會像在閃。</summary>
        public const float JellyBreathPeriod = 13f;
        public const float JellyBreathAmplitude = 0.12f;
        /// <summary>
        /// 小魚缸的走廊的兩盞崁燈（偏冷的白、很暗，往下照）：往南那一段的中間、往西那一段的紀念品店門前。範圍到自己的牆為止。
        /// </summary>
        public static readonly Color FinaleLightColor = new Color(0.80f, 0.90f, 1.00f);
        public const float FinaleLightIntensity = 3.2f;
        public const float FinaleLightRange = 4.0f;
        public const float FinaleLightAngle = 140f;
        public static readonly Vector3[] FinaleLightPositions = { new Vector3(10.4f, 2.94f, 7.2f), new Vector3(3.0f, 2.94f, 1.8f) };

        /// <summary>真的有光源的崁燈的位置（AquariumHall 照這些位置放燈具和發光的圓片）。</summary>
        public static Vector3[] DownlightFixtures => new[] { EntranceDownlightPosition, CorridorLightPosition, FinaleLightPositions[0], FinaleLightPositions[1] };

        // ======== 後製（這個地點自己的 Volume；比其他地點的泛光強一點） ========

        /// <summary>泛光：其他地點是強度 0.35、門檻 1.0、擴散 0.6（ApartmentLighting.PostProcess）。這裡門檻低一點、強一點，發光的水和水母有柔邊。</summary>
        public const float BloomIntensity = 0.85f;
        public const float BloomThreshold = 0.85f;
        public const float BloomScatter = 0.72f;
        public const float VignetteIntensity = 0.20f;

        public static ReflectionProbe Build(Transform lighting, ApartmentOwnedAssets owned, AquariumMaterials m, out AquariumLightMotion motion)
        {
            Light tank = Spot(lighting, AquariumLocation.TankLightName, S.TankLightPosition, S.TankLightTarget, S.TankLightColor, S.TankLightIntensity,
                S.TankLightRange, S.TankLightAngle, LightShadows.Soft);
            ApartmentLighting.Point(lighting, AquariumLocation.TankFillName, S.TankFillPosition, S.TankFillColor, S.TankFillIntensity, S.TankFillRange, LightShadows.None);
            Spot(lighting, AquariumLocation.DateFillName, S.DateFillPosition, S.DateFillTarget, S.DateFillColor, S.DateFillIntensity,
                S.DateFillRange, S.DateFillAngle, LightShadows.None);
            Spot(lighting, AquariumLocation.FaceLightName, FaceLightPosition, FaceLightTarget, FaceLightColor, FaceLightIntensity,
                FaceLightRange, FaceLightAngle, LightShadows.None);
            Spot(lighting, AquariumLocation.EntranceDownlightName, EntranceDownlightPosition, EntranceDownlightPosition + new Vector3(0f, -1f, 0.02f), EntranceDownlightColor,
                EntranceDownlightIntensity, EntranceDownlightRange, EntranceDownlightAngle, LightShadows.None);
            Spot(lighting, AquariumLocation.CorridorLightName, CorridorLightPosition, CorridorLightPosition + new Vector3(0f, -1f, 0.02f), CorridorLightColor,
                CorridorLightIntensity, CorridorLightRange, CorridorLightAngle, LightShadows.None);
            foreach (Vector3 p in FinaleLightPositions)
                Spot(lighting, AquariumLocation.FinaleLightName, p, p + new Vector3(0f, -1f, 0.02f), FinaleLightColor, FinaleLightIntensity, FinaleLightRange, FinaleLightAngle, LightShadows.None);

            motion = lighting.gameObject.AddComponent<AquariumLightMotion>();
            float phase = 0f;
            for (int i = 0; i < JellyLightPositions.Length; i++)
            {
                Light jelly = ApartmentLighting.Point(lighting, AquariumLocation.JellyLightName, JellyLightPositions[i], i == 0 ? JellyLightColor : JellyLightColor2,
                    JellyLightIntensity, JellyLightRange, LightShadows.None);
                motion.AddBreathing(jelly, phase);
                phase += 2.4f;
            }

            // 水槽的光的 cookie：會動的水波光影
            var cookie = owned.Add(new RenderTexture(CausticCookieSize, CausticCookieSize, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            {
                name = "AquariumCausticCookie",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                useMipMap = false,
                autoGenerateMips = false,
            });
            cookie.Create();
            tank.cookie = cookie;
            motion.SetCookie(cookie, m.CausticCookie, owned.Add(FullScreenQuad()));

            ApartmentLighting.Ambient(AmbientSky, AmbientEquator, AmbientGround);
            ApartmentLighting.Fog(true, HazeColor, 0f, HazeEnd);
            Volume volume = ApartmentLighting.PostProcess(lighting, owned, "AquariumPost", BloomIntensity, VignetteIntensity);
            if (volume.sharedProfile.TryGet(out Bloom bloom))
            {
                bloom.threshold.Override(BloomThreshold);
                bloom.scatter.Override(BloomScatter);
            }
            // 反射探針：大水槽廳（盒狀投影就是這個廳的大小）
            Bounds hall = S.TankHall.Bounds;
            return ApartmentLighting.Probe(lighting, "AquariumProbe", hall.center, hall.size, Background);
        }

        /// <summary>畫 cookie 用的網格：一片蓋滿裁切空間的方塊（−1 到 1），uv 0–1。</summary>
        static Mesh FullScreenQuad()
        {
            var d = new AquariumMeshData();
            d.Add(new Vector3(-1f, -1f, 0f), Vector3.back, Color.white, new Vector2(0f, 0f));
            d.Add(new Vector3(1f, -1f, 0f), Vector3.back, Color.white, new Vector2(1f, 0f));
            d.Add(new Vector3(1f, 1f, 0f), Vector3.back, Color.white, new Vector2(1f, 1f));
            d.Add(new Vector3(-1f, 1f, 0f), Vector3.back, Color.white, new Vector2(0f, 1f));
            d.Triangle(0, 2, 1);
            d.Triangle(0, 3, 2);
            return d.Build("AquariumCookieQuad");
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
