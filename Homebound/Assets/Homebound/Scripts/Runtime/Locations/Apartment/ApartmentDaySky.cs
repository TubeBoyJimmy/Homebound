using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 白天的天空和太陽（第八批 W4-F daytime；他的住處、公園、咖啡廳的白天版本共用，和公寓的材質工具放在一起）。
    /// <list type="bullet">
    /// <item>天空：以地點原點為中心的大圓頂（<see cref="Build"/>），自己的著色器 <see cref="ShaderName"/>：漸層、太陽、平面投影的雲；不吃霧，
    /// 霧的顏色用 <see cref="Palette.Horizon"/>，遠的建築融進地平線。不寫深度、在不透明物體之後畫：只填看得到天空的地方。</item>
    /// <item>太陽的位置（<see cref="SunAt"/>）：東京（北緯 35.68 度、東經 139.69 度）、11 月中旬（故事是初秋到年底，取中間）的近似算式
    /// （赤緯 −18.5 度、均時差 +15 分；NOAA 試算表的同一套近似，推估，沒有對照原文）。例如 10:00 高度 32 度、方位 156 度（南南東），
    /// 14:00 高度 25 度、方位 220 度（南西），15:00 高度 16 度、方位 232 度。</item>
    /// </list>
    /// 著色器用 Shader.Find 找（Editor 裡一定找得到）；之後打包時要跟其他執行時建的材質一樣處理（DESIGN.md §6 U14：改成材質資產或加進 shader variant collection）。
    /// 找不到著色器時不建天空，鏡頭的背景色（地平線的顏色）照樣看得到。
    /// </summary>
    public static class ApartmentDaySky
    {
        public const string ShaderName = "Homebound/Day Sky";
        public const string DomeName = "DaySky";

        /// <summary>一組天空的顏色（顏色都是畫面上看到的 sRGB 值）。</summary>
        public readonly struct Palette
        {
            public readonly Color Zenith;
            public readonly Color Horizon;
            public readonly Color SunHorizon;
            public readonly Color Ground;
            public readonly Color Sun;
            public readonly Color CloudLit;
            public readonly Color CloudShade;
            public readonly float Coverage;

            public Palette(Color zenith, Color horizon, Color sunHorizon, Color ground, Color sun, Color cloudLit, Color cloudShade, float coverage)
            {
                Zenith = zenith;
                Horizon = horizon;
                SunHorizon = sunHorizon;
                Ground = ground;
                Sun = sun;
                CloudLit = cloudLit;
                CloudShade = cloudShade;
                Coverage = coverage;
            }
        }

        /// <summary>早上：晴、地平線一層淡淡的霾，太陽那一側偏暖；積雲不多。</summary>
        public static readonly Palette Morning = new Palette(
            new Color(0.33f, 0.53f, 0.83f), new Color(0.79f, 0.83f, 0.87f), new Color(1.00f, 0.90f, 0.76f), new Color(0.66f, 0.68f, 0.70f),
            new Color(1.00f, 0.93f, 0.80f), new Color(1.00f, 0.98f, 0.95f), new Color(0.71f, 0.75f, 0.83f), 0.42f);
        /// <summary>下午：天頂藍一點、雲多一點。</summary>
        public static readonly Palette Afternoon = new Palette(
            new Color(0.29f, 0.49f, 0.81f), new Color(0.76f, 0.81f, 0.87f), new Color(1.00f, 0.90f, 0.77f), new Color(0.64f, 0.67f, 0.70f),
            new Color(1.00f, 0.94f, 0.84f), new Color(1.00f, 0.98f, 0.95f), new Color(0.68f, 0.73f, 0.82f), 0.48f);
        /// <summary>傍晚：地平線橘、天頂變淡的紫藍，雲的亮面是橘色。</summary>
        public static readonly Palette Dusk = new Palette(
            new Color(0.30f, 0.38f, 0.62f), new Color(0.93f, 0.72f, 0.55f), new Color(1.00f, 0.60f, 0.34f), new Color(0.48f, 0.42f, 0.42f),
            new Color(1.00f, 0.68f, 0.42f), new Color(1.00f, 0.78f, 0.60f), new Color(0.52f, 0.48f, 0.60f), 0.46f);

        public static Palette For(DayPhase phase)
        {
            switch (phase)
            {
                case DayPhase.Afternoon: return Afternoon;
                case DayPhase.Dusk: return Dusk;
                default: return Morning;
            }
        }

        // ---- 太陽 ----

        const float Latitude = 35.68f;
        const float Longitude = 139.69f;
        const float Declination = -18.5f;
        const float EquationOfTimeMinutes = 15f;

        /// <summary>
        /// 太陽的方位（度，北 = 0、東 = 90）和高度（度）：東京、11 月中旬、當天第 minuteOfDay 分鐘（日本標準時）。
        /// 地平線以下時回傳負的高度（由呼叫的地方決定要不要墊高）。
        /// </summary>
        public static (float azimuth, float elevation) SunAt(int minuteOfDay)
        {
            float solarMinutes = minuteOfDay + 4f * (Longitude - 135f) + EquationOfTimeMinutes;
            float hourAngle = (solarMinutes / 60f - 12f) * 15f * Mathf.Deg2Rad;
            float lat = Latitude * Mathf.Deg2Rad;
            float dec = Declination * Mathf.Deg2Rad;
            float sinAlt = Mathf.Sin(lat) * Mathf.Sin(dec) + Mathf.Cos(lat) * Mathf.Cos(dec) * Mathf.Cos(hourAngle);
            float alt = Mathf.Asin(Mathf.Clamp(sinAlt, -1f, 1f));
            float cosAz = (Mathf.Sin(dec) - Mathf.Sin(alt) * Mathf.Sin(lat)) / Mathf.Max(1e-4f, Mathf.Cos(alt) * Mathf.Cos(lat));
            float az = Mathf.Acos(Mathf.Clamp(cosAz, -1f, 1f)) * Mathf.Rad2Deg;
            if (hourAngle > 0f) az = 360f - az;
            return (az, alt * Mathf.Rad2Deg);
        }

        /// <summary>
        /// 這一段時間的太陽（方位、高度）：早上、下午照時刻算（太陽太低時墊到 <see cref="MinDayElevation"/>）；
        /// 傍晚是太陽快下山的樣子（11 月 16:30 以後太陽已經在地平線上下，偏橘的版本取「剛要下山」的高度 <see cref="DuskElevation"/>）。
        /// </summary>
        public static (float azimuth, float elevation) SunFor(DayPhase phase, int minuteOfDay)
        {
            (float az, float el) = SunAt(minuteOfDay);
            if (phase == DayPhase.Dusk) return (Mathf.Clamp(az, 236f, 248f), DuskElevation);
            return (az, Mathf.Max(el, MinDayElevation));
        }

        public const float MinDayElevation = 8f;
        public const float DuskElevation = 4f;

        /// <summary>從地點看太陽的方向（世界座標，單位向量）。north 是這個地點的北方（水平的單位向量）。</summary>
        public static Vector3 Direction(float azimuth, float elevation, Vector3 north)
        {
            Vector3 east = Vector3.Cross(Vector3.up, north);
            float az = azimuth * Mathf.Deg2Rad, el = elevation * Mathf.Deg2Rad;
            Vector3 horizontal = north * Mathf.Cos(az) + east * Mathf.Sin(az);
            return (horizontal * Mathf.Cos(el) + Vector3.up * Mathf.Sin(el)).normalized;
        }

        /// <summary>陽光的顏色：越低越暖（高度 30 度以上是暖白，10 度以下開始偏橘）。</summary>
        public static Color SunColor(float elevation)
        {
            float t = Mathf.InverseLerp(4f, 30f, elevation);
            return Color.Lerp(new Color(1.00f, 0.70f, 0.45f), new Color(1.00f, 0.93f, 0.81f), t);
        }

        // ---- 圓頂 ----

        /// <summary>
        /// 建天空的圓頂（半徑 radius 公尺，從地平線下 12 度到天頂），放在 parent 底下、中心在地點的原點；
        /// 網格、材質、雲的貼圖都交給 own 登記（地點刪掉時一起釋放）。找不到著色器時回傳 null。
        /// halfSpan：只需要看得到的方向時（例如只從一扇朝 +Z 的窗看出去），圓頂只做 +Z 左右各 halfSpan 度（180 = 整圈）。
        /// 著色器用每個像素自己的方向算顏色，網格粗一點也不會走樣（只是比圓球近一點，不寫深度，沒有差別）。
        /// </summary>
        public static MeshRenderer Build(Transform parent, float radius, int seed, Action<Object> own, float halfSpan = 180f)
        {
            Shader shader = Shader.Find(ShaderName);
            if (shader == null)
            {
                Debug.LogWarning($"找不到天空的著色器 {ShaderName}：白天的天空只剩鏡頭的背景色");
                return null;
            }
            var material = new Material(shader) { name = "DaySky" };
            own(material);
            Texture2D clouds = CloudTexture(seed);
            own(clouds);
            material.SetTexture("_CloudTex", clouds);
            Mesh mesh = Dome(radius, halfSpan);
            own(mesh);

            var go = new GameObject(DomeName);
            go.transform.SetParent(parent, false);
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.identity;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return renderer;
        }

        /// <summary>套用天空的顏色和太陽的方向（世界座標；圓頂沒有旋轉，物件空間就是世界空間）。</summary>
        public static void Apply(Renderer dome, Palette palette, Vector3 sunDirection, float exposure = 1f)
        {
            if (dome == null) return;
            Material m = dome.sharedMaterial;
            if (m == null) return;
            m.SetColor("_ZenithColor", palette.Zenith);
            m.SetColor("_HorizonColor", palette.Horizon);
            m.SetColor("_SunHorizonColor", palette.SunHorizon);
            m.SetColor("_GroundColor", palette.Ground);
            m.SetColor("_SunColor", palette.Sun);
            m.SetColor("_CloudLitColor", palette.CloudLit);
            m.SetColor("_CloudShadeColor", palette.CloudShade);
            m.SetFloat("_CloudCoverage", palette.Coverage);
            m.SetVector("_SunDirection", sunDirection);
            m.SetFloat("_Exposure", exposure);
        }

        /// <summary>
        /// 圓頂的網格：每 30 度一段經度（整圈 12 段）、緯度從地平線下 12 度到天頂 4 段（整圈 96 個三角形）。
        /// 每個像素用自己的方向算顏色（物件空間的位置就是方向），面再粗也不會走樣。
        /// </summary>
        static Mesh Dome(float radius, float halfSpan)
        {
            halfSpan = Mathf.Clamp(halfSpan, 30f, 180f);
            int segments = Mathf.Max(2, Mathf.CeilToInt(2f * halfSpan / 30f));
            const int rings = 4;
            const float bottom = -12f;
            var vertices = new Vector3[(segments + 1) * (rings + 1)];
            for (int r = 0; r <= rings; r++)
            {
                float el = Mathf.Lerp(bottom, 90f, (float)r / rings) * Mathf.Deg2Rad;
                for (int s = 0; s <= segments; s++)
                {
                    float az = Mathf.Lerp(-halfSpan, halfSpan, (float)s / segments) * Mathf.Deg2Rad;
                    vertices[r * (segments + 1) + s] = new Vector3(Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(az) * Mathf.Cos(el)) * radius;
                }
            }
            var triangles = new int[segments * rings * 6];
            int t = 0;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int a = r * (segments + 1) + s, b = a + 1, c = a + segments + 1, d = c + 1;
                    triangles[t++] = a; triangles[t++] = c; triangles[t++] = b;
                    triangles[t++] = b; triangles[t++] = c; triangles[t++] = d;
                }
            }
            var mesh = new Mesh { name = "DaySkyDome" };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>雲的密度（可以無縫重複）：幾層週期雜訊疊起來（積雲、高積雲的粗細），R8、線性、256 × 256。</summary>
        static Texture2D CloudTexture(int seed)
        {
            const int size = 256;
            var random = new System.Random(seed);
            var layers = new[]
            {
                (new ApartmentMaterials.TileNoise(4, 4, random), 0.50f),
                (new ApartmentMaterials.TileNoise(8, 8, random), 0.25f),
                (new ApartmentMaterials.TileNoise(16, 16, random), 0.14f),
                (new ApartmentMaterials.TileNoise(32, 32, random), 0.07f),
                (new ApartmentMaterials.TileNoise(64, 64, random), 0.04f),
            };
            var texture = new Texture2D(size, size, TextureFormat.R8, false, true)
            {
                name = "DaySkyClouds",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
            };
            var pixels = new byte[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                    float n = 0f;
                    foreach ((ApartmentMaterials.TileNoise noise, float weight) in layers) n += noise.Sample(u, v) * weight;
                    pixels[y * size + x] = (byte)Mathf.Clamp(Mathf.RoundToInt(n * 255f), 0, 255);
                }
            }
            texture.SetPixelData(pixels, 0);
            texture.Apply(false, true);
            return texture;
        }
    }
}
