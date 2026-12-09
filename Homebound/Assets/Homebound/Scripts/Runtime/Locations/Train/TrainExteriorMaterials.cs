using System.Collections.Generic;
using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 列車外觀（和車內停站時門外的月台佈景）用的材質：<b>一個</b> URP Lit 材質，配三張 32 × 32 的調色盤小貼圖——
    /// 底色（sRGB）、金屬感和光滑度（R = 金屬感、A = 光滑度）、發光（sRGB）。每一格 4 × 4 個像素，網格的面只取格子正中間（<see cref="Uv"/>），
    /// 點取樣、沒有 mipmap，所以每一格都是純色；一整列車（8 節）只有這一個材質。
    /// 配色是一般的不鏽鋼通勤電車：銀色車體、一條單色的色帶（取車內座椅布的顏色），不模仿任何業者或車型；沒有任何文字。
    /// 車窗、車門看進去的車內只靠發光（不受月台的燈影響），看得出裡面是亮的；頭燈、尾燈也是發光，不是即時燈。
    /// 每次建立都是新的一份：用它的地點刪掉時要一起刪（<see cref="Assets"/>）。
    /// 注意：材質在執行時才建立，打包時金屬貼圖和發光的 shader 變體可能被剔除（DESIGN.md §6 U14，和車廂、月台相同）。
    /// </summary>
    public sealed class TrainExteriorMaterials
    {
        /// <summary>調色盤一邊幾格、每格幾個像素。</summary>
        public const int Cells = 8;
        public const int CellTexels = 4;
        public const int TextureSize = Cells * CellTexels;

        /// <summary>發光的總強度（線性值）：調色盤上的發光顏色（0–1）乘上這個值。最亮的頭燈是 1。</summary>
        public const float EmissionScale = 8f;

        public Material Material { get; private set; }
        public Texture2D Albedo { get; private set; }
        public Texture2D MetalGloss { get; private set; }
        public Texture2D Emission { get; private set; }

        float _brightness = 1f;

        /// <summary>這一份產生的材質和貼圖（刪掉地點時一起刪）。</summary>
        public IEnumerable<Object> Assets
        {
            get
            {
                yield return Material;
                yield return Albedo;
                yield return MetalGloss;
                yield return Emission;
            }
        }

        /// <summary>調色盤上這一格正中間的 UV。</summary>
        public static Vector2 Uv(TrainSwatch swatch)
        {
            int i = (int)swatch;
            return new Vector2((i % Cells + 0.5f) / Cells, (i / Cells + 0.5f) / Cells);
        }

        /// <summary>
        /// 一格的設定：底色（sRGB）、金屬感、光滑度、發光（線性值，最亮 = 1，會乘上 <see cref="EmissionScale"/>）。
        /// 發光的東西底色用黑色，顏色全部來自發光。
        /// </summary>
        readonly struct Look
        {
            public readonly Color Albedo;
            public readonly float Metallic;
            public readonly float Smoothness;
            public readonly Color Glow;

            public Look(Color albedo, float metallic, float smoothness, Color glow = default)
            {
                Albedo = albedo;
                Metallic = metallic;
                Smoothness = smoothness;
                Glow = glow;
            }
        }

        static Color Gray(float v) => new Color(v, v, v, 1f);

        /// <summary>發光的顏色：給的是線性值（例如 0.6 是滿亮的白牆），這裡換成「最亮 = 1」的比例。</summary>
        static Color Lin(float r, float g, float b) => new Color(r / EmissionScale, g / EmissionScale, b / EmissionScale, 1f);

        static Look LookOf(TrainSwatch swatch)
        {
            Color seat = CarMaterials.SeatColor;
            Color seatLinear = seat.linear;
            switch (swatch)
            {
                // 車體：不鏽鋼是淺灰、半金屬、不太亮（髮絲紋的鋼板，晚上在月台燈下是銀灰色）
                case TrainSwatch.Steel: return new Look(new Color(0.74f, 0.75f, 0.77f), 0.55f, 0.48f);
                case TrainSwatch.SteelDark: return new Look(new Color(0.55f, 0.56f, 0.58f), 0.5f, 0.4f);
                case TrainSwatch.Band: return new Look(TrainExteriorSpec.BandColor, 0f, 0.55f);
                case TrainSwatch.DoorSteel: return new Look(new Color(0.78f, 0.79f, 0.81f), 0.6f, 0.52f);
                case TrainSwatch.DoorFrame: return new Look(new Color(0.42f, 0.43f, 0.45f), 0.5f, 0.4f);
                case TrainSwatch.Sill: return new Look(new Color(0.62f, 0.63f, 0.64f), 0.7f, 0.35f);
                case TrainSwatch.Rubber: return new Look(Gray(0.05f), 0f, 0.35f);
                case TrainSwatch.GlossBlack: return new Look(new Color(0.02f, 0.022f, 0.026f), 0f, 0.9f);
                case TrainSwatch.Roof: return new Look(new Color(0.46f, 0.47f, 0.48f), 0.15f, 0.25f);
                case TrainSwatch.RoofEquipment: return new Look(new Color(0.62f, 0.63f, 0.64f), 0.35f, 0.35f);
                case TrainSwatch.FanGrille: return new Look(Gray(0.08f), 0.3f, 0.3f);
                case TrainSwatch.Louver: return new Look(Gray(0.22f), 0.3f, 0.3f);
                case TrainSwatch.Underfloor: return new Look(new Color(0.15f, 0.15f, 0.16f), 0.2f, 0.3f);
                case TrainSwatch.UnderfloorLight: return new Look(new Color(0.32f, 0.33f, 0.34f), 0.3f, 0.3f);
                case TrainSwatch.Bogie: return new Look(Gray(0.09f), 0.3f, 0.3f);
                case TrainSwatch.Wheel: return new Look(new Color(0.36f, 0.34f, 0.31f), 0.8f, 0.5f);
                case TrainSwatch.AirSpring: return new Look(Gray(0.04f), 0f, 0.25f);
                case TrainSwatch.Skirt: return new Look(new Color(0.22f, 0.23f, 0.24f), 0.3f, 0.35f);
                case TrainSwatch.Coupler: return new Look(Gray(0.18f), 0.4f, 0.35f);
                case TrainSwatch.PantographFrame: return new Look(Gray(0.14f), 0.4f, 0.4f);
                case TrainSwatch.Insulator: return new Look(new Color(0.62f, 0.60f, 0.56f), 0f, 0.6f);
                case TrainSwatch.PanHead: return new Look(new Color(0.20f, 0.18f, 0.16f), 0.6f, 0.4f);
                case TrainSwatch.Gangway: return new Look(Gray(0.06f), 0f, 0.2f);
                // 行先顯示器：暗的面板（沒有任何內容，也不發光）
                case TrainSwatch.DestinationPanel: return new Look(new Color(0.015f, 0.017f, 0.02f), 0f, 0.8f);
                case TrainSwatch.LampOff: return new Look(Gray(0.28f), 0f, 0.85f);
                case TrainSwatch.HeadlightOn: return new Look(Color.black, 0f, 0.85f, Lin(8f, 7.6f, 6.6f));
                case TrainSwatch.TaillightOn: return new Look(Color.black, 0f, 0.85f, Lin(5f, 0.06f, 0.03f));
                case TrainSwatch.TaillightOff: return new Look(new Color(0.22f, 0.03f, 0.03f), 0f, 0.85f);
                // 門板上的窗：看得到亮著的門區（透過有顏色的玻璃，比車窗看進去暗一點）
                case TrainSwatch.DoorWindow: return new Look(new Color(0.02f, 0.02f, 0.025f), 0f, 0.9f, Lin(0.30f, 0.33f, 0.33f));

                // 車內（只靠發光）：白牆約 0.55、天花板 0.75、LED 燈帶 3（會泛光）
                case TrainSwatch.InteriorFloor: return new Look(Color.black, 0f, 0.3f, Lin(0.20f, 0.19f, 0.17f));
                case TrainSwatch.InteriorWall: return new Look(Color.black, 0f, 0.3f, Lin(0.55f, 0.56f, 0.54f));
                case TrainSwatch.InteriorCeiling: return new Look(Color.black, 0f, 0.3f, Lin(0.75f, 0.76f, 0.74f));
                case TrainSwatch.InteriorLed: return new Look(Color.black, 0f, 0.3f, Lin(3f, 2.95f, 2.8f));
                case TrainSwatch.InteriorSeat: return new Look(Color.black, 0f, 0.3f, Lin(seatLinear.r * 1.3f, seatLinear.g * 1.3f, seatLinear.b * 1.3f));
                case TrainSwatch.InteriorSeatBase: return new Look(Color.black, 0f, 0.3f, Lin(0.05f, 0.05f, 0.055f));
                case TrainSwatch.InteriorWindow: return new Look(Color.black, 0f, 0.3f, Lin(0.012f, 0.016f, 0.026f));
                case TrainSwatch.InteriorDoor: return new Look(Color.black, 0f, 0.3f, Lin(0.40f, 0.41f, 0.43f));
                case TrainSwatch.InteriorDoorWindow: return new Look(Color.black, 0f, 0.3f, Lin(0.015f, 0.019f, 0.03f));

                // 車內停站時門外的月台：底色照月台的材質（PlatformMaterials），再加一點發光當雨棚燈照下來的光
                case TrainSwatch.PlatformFloor: return new Look(new Color(0.62f, 0.62f, 0.60f), 0f, 0.32f, Lin(0.06f, 0.06f, 0.058f));
                case TrainSwatch.PlatformCoping: return new Look(new Color(0.66f, 0.66f, 0.64f), 0f, 0.3f, Lin(0.07f, 0.07f, 0.068f));
                case TrainSwatch.PlatformWhiteLine: return new Look(new Color(0.90f, 0.90f, 0.88f), 0f, 0.35f, Lin(0.14f, 0.14f, 0.135f));
                case TrainSwatch.PlatformTactile: return new Look(new Color(0.96f, 0.74f, 0.08f), 0f, 0.38f, Lin(0.14f, 0.09f, 0.005f));
                case TrainSwatch.PlatformEdgeFace: return new Look(new Color(0.40f, 0.40f, 0.39f), 0f, 0.2f);
                case TrainSwatch.PlatformUnder: return new Look(Gray(0.08f), 0f, 0.1f);
                case TrainSwatch.CanopySteel: return new Look(PlatformMaterials.SteelColor, 0.25f, 0.45f, Lin(0.02f, 0.02f, 0.02f));
                case TrainSwatch.CanopyUnderside: return new Look(new Color(0.80f, 0.81f, 0.81f), 0.1f, 0.3f, Lin(0.09f, 0.09f, 0.09f));
                case TrainSwatch.CanopyLight: return new Look(Color.black, 0f, 0.2f, Lin(3.2f, 3.1f, 2.95f));
                case TrainSwatch.BenchSeat: return new Look(PlatformMaterials.SeatColor, 0f, 0.55f, Lin(0.02f, 0.025f, 0.03f));
                case TrainSwatch.BenchFrame: return new Look(Gray(0.27f), 0.3f, 0.4f);
                case TrainSwatch.RailTop: return new Look(new Color(0.78f, 0.78f, 0.80f), 1f, 0.85f);
                case TrainSwatch.BoundaryWall: return new Look(Gray(0.20f), 0f, 0.15f);
                // 燈箱廣告：只有柔和的顏色，沒有任何文字或圖案
                case TrainSwatch.AdBlue: return new Look(Color.black, 0f, 0.2f, Lin(0.35f, 0.55f, 0.85f));
                case TrainSwatch.AdWarm: return new Look(Color.black, 0f, 0.2f, Lin(0.95f, 0.62f, 0.38f));
                case TrainSwatch.AdGreen: return new Look(Color.black, 0f, 0.2f, Lin(0.45f, 0.80f, 0.55f));
                case TrainSwatch.AdFrame: return new Look(Gray(0.27f), 0.3f, 0.4f);
            }
            return new Look(Color.magenta, 0f, 0.5f);
        }

        /// <summary>建一份新的材質和三張調色盤貼圖。name 會加在材質、貼圖的名字前面（方便在記憶體裡認出來）。</summary>
        public static TrainExteriorMaterials Create(string name)
        {
            var albedo = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false, false) { name = name + "Albedo" };
            var metal = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false, true) { name = name + "MetalGloss" };
            var glow = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false, false) { name = name + "Emission" };
            foreach (Texture2D t in new[] { albedo, metal, glow })
            {
                t.filterMode = FilterMode.Point;
                t.wrapMode = TextureWrapMode.Clamp;
            }
            var a = new Color[TextureSize * TextureSize];
            var m = new Color[a.Length];
            var e = new Color[a.Length];
            int swatches = System.Enum.GetValues(typeof(TrainSwatch)).Length;
            for (int y = 0; y < TextureSize; y++)
            {
                for (int x = 0; x < TextureSize; x++)
                {
                    int index = (y / CellTexels) * Cells + x / CellTexels;
                    Look look = index < swatches ? LookOf((TrainSwatch)index) : new Look(Color.magenta, 0f, 0.5f);
                    int i = y * TextureSize + x;
                    a[i] = look.Albedo;
                    m[i] = new Color(look.Metallic, 0f, 0f, look.Smoothness);
                    // 發光貼圖是 sRGB：線性的比例先換成 sRGB 再存，取樣時會換回線性
                    e[i] = new Color(Mathf.LinearToGammaSpace(look.Glow.r), Mathf.LinearToGammaSpace(look.Glow.g), Mathf.LinearToGammaSpace(look.Glow.b), 1f);
                }
            }
            albedo.SetPixels(a);
            albedo.Apply(false, false);
            metal.SetPixels(m);
            metal.Apply(false, false);
            glow.SetPixels(e);
            glow.Apply(false, false);

            var material = new Material(CarMeshes.DefaultMaterial) { name = name + "Material" };
            material.SetTexture("_BaseMap", albedo);
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_MetallicGlossMap", metal);
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.SetFloat("_Metallic", 1f);
            material.SetFloat("_Smoothness", 1f); // 光滑度 = 貼圖的 A × 這個值
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            material.SetTexture("_EmissionMap", glow);

            var result = new TrainExteriorMaterials { Material = material, Albedo = albedo, MetalGloss = metal, Emission = glow };
            result.ApplyBrightness();
            return result;
        }

        /// <summary>整個材質的亮度（0 = 全黑、1 = 原本的樣子）：列車剛出現、開進霧裡時淡入淡出用。</summary>
        public float Brightness
        {
            get => _brightness;
            set
            {
                float v = Mathf.Clamp01(value);
                if (Mathf.Approximately(v, _brightness)) return;
                _brightness = v;
                ApplyBrightness();
            }
        }

        void ApplyBrightness()
        {
            if (Material == null) return;
            // 底色乘上亮度。發光的顏色 shader 直接當線性值用（2026-12-09 實測：URP Lit 的 _EmissionColor 給 0.5，畫出來就是 0.5，
            // 不會像底色那樣從 sRGB 換算），所以直接給線性的強度
            Material.SetColor("_BaseColor", new Color(_brightness, _brightness, _brightness, 1f));
            float glow = EmissionScale * _brightness;
            Material.SetVector("_EmissionColor", new Vector4(glow, glow, glow, 1f));
        }
    }
}
