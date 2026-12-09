using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 義式這一半精修外觀的材質（整個吧台共用一套，共 8 個）：髮絲紋不鏽鋼、鏡面鍍鉻、黑（烤漆、橡膠、塑膠都用它）、
    /// 螢幕玻璃（顯示器後面的深色面板）、木頭（握把）、白瓷（濃縮杯、壓力錶的錶面）、咖啡（粉、液面、水柱、豆子）、煙燻色的豆倉（半透明）。
    /// <list type="bullet">
    /// <item>參數照咖啡廳的材質（<see cref="CafeMaterials"/>：Stainless、Chrome、Black、Ceramic、HopperGlass），寫實程度一致。</item>
    /// <item>金屬和螢幕不畫燈光的亮點：近距離的點光源在金屬上會變成一大塊白（同咖啡廳的做法）；沒有自發光。</item>
    /// <item>兩張貼圖（髮絲紋、木紋）用程式畫，灰階、沒有任何文字或標誌，登記給吧台（<see cref="BarStation.OwnAsset"/>）。</item>
    /// </list>
    /// </summary>
    internal sealed class RefinedEspressoMaterials
    {
        public Material Steel;
        public Material Chrome;
        public Material Black;
        public Material Screen;
        public Material Wood;
        public Material Ceramic;
        public Material Coffee;
        public Material Smoke;

        public IEnumerable<Material> All => new[] { Steel, Chrome, Black, Screen, Wood, Ceramic, Coffee, Smoke };

        public static RefinedEspressoMaterials Create(BarStation station)
        {
            var random = new System.Random(5150);
            Texture2D hairline = station.OwnAsset(Hairline(random));
            Texture2D grain = station.OwnAsset(WoodGrain(random));
            return new RefinedEspressoMaterials
            {
                // UV 以公尺計：髮絲紋一張約 25 公分見方，木紋一張約 12 × 30 公分
                Steel = NoHighlights(Lit(station, "EspressoSteel", new Color(0.72f, 0.72f, 0.73f), 0.58f, 1f, hairline, new Vector2(4f, 4f))),
                Chrome = NoHighlights(Lit(station, "EspressoChrome", new Color(0.83f, 0.83f, 0.84f), 0.84f, 1f)),
                Black = Lit(station, "EspressoBlack", new Color(0.05f, 0.05f, 0.055f), 0.38f, 0.1f),
                Screen = NoHighlights(Lit(station, "EspressoScreen", new Color(0.018f, 0.022f, 0.026f), 0.9f, 0f)),
                Wood = Lit(station, "EspressoWood", new Color(0.50f, 0.32f, 0.19f), 0.45f, 0f, grain, new Vector2(1f / 0.12f, 1f / 0.30f)),
                Ceramic = Lit(station, "EspressoCeramic", new Color(0.92f, 0.90f, 0.86f), 0.72f, 0f),
                Coffee = Lit(station, "EspressoCoffee", new Color(0.30f, 0.18f, 0.10f), 0.5f, 0f),
                Smoke = Translucent(Lit(station, "EspressoSmoke", new Color(0.24f, 0.16f, 0.11f, 0.62f), 0.85f, 0f)),
            };
        }

        static Material Lit(BarStation station, string name, Color color, float smoothness, float metallic, Texture2D texture = null, Vector2? tiling = null)
        {
            var material = new Material(CarMeshes.DefaultMaterial) { name = name };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            if (texture != null)
            {
                material.SetTexture("_BaseMap", texture);
                material.SetTextureScale("_BaseMap", tiling ?? Vector2.one);
            }
            return station.Own(material);
        }

        /// <summary>不畫燈光的亮點，只保留環境的反射。</summary>
        static Material NoHighlights(Material material)
        {
            material.SetFloat("_SpecularHighlights", 0f);
            material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            return material;
        }

        /// <summary>一般的 alpha 混合（煙燻色的豆倉）：不寫深度、排在透明的佇列。</summary>
        static Material Translucent(Material material)
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            return material;
        }

        static Texture2D NewTexture(string name, int width, int height)
        {
            return new Texture2D(width, height, TextureFormat.RGBA32, true)
            {
                name = name,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4,
            };
        }

        /// <summary>不鏽鋼的髮絲紋（灰階）：每一橫列亮度不同（紋路沿著 u），加一點很淡的大塊明暗。左右、上下都可以無縫重複。</summary>
        static Texture2D Hairline(System.Random random)
        {
            const int size = 128;
            Texture2D texture = NewTexture("EspressoHairline", size, size);
            var rows = new float[size];
            for (int y = 0; y < size; y++) rows[y] = (float)random.NextDouble();
            // 相鄰的列稍微平均一下，紋路才不會太碎
            var smooth = new float[size];
            for (int y = 0; y < size; y++) smooth[y] = 0.5f * rows[y] + 0.25f * rows[(y + 1) % size] + 0.25f * rows[(y - 1 + size) % size];
            float phase = (float)random.NextDouble() * Mathf.PI * 2f;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float blotch = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * x / size + phase) * Mathf.Cos(2f * Mathf.PI * y / size);
                    float value = 0.84f + 0.12f * (smooth[y] - 0.5f) + 0.04f * (blotch - 0.5f);
                    byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(value * 255f), 0, 255);
                    pixels[y * size + x] = new Color32(g, g, g, 255);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        /// <summary>木紋（灰階）：細的直紋（沿著 v）、幾條深色的年輪線，被很慢的波紋扭一點。左右、上下都可以無縫重複。</summary>
        static Texture2D WoodGrain(System.Random random)
        {
            const int width = 64, height = 128;
            Texture2D texture = NewTexture("EspressoWoodGrain", width, height);
            var columns = new float[width];
            for (int x = 0; x < width; x++) columns[x] = (float)random.NextDouble();
            float phase = (float)random.NextDouble() * Mathf.PI * 2f;
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                float v = (float)y / height;
                for (int x = 0; x < width; x++)
                {
                    float u = (float)x / width;
                    float warp = 0.06f * Mathf.Sin(2f * Mathf.PI * v + phase) + 0.03f * Mathf.Sin(4f * Mathf.PI * v + 2f * phase);
                    float ring = Mathf.Repeat((u + warp) * 5f, 1f);
                    float line = ring < 0.12f ? 1f - ring / 0.12f : 0f;
                    float streak = columns[Mathf.FloorToInt(Mathf.Repeat(u + warp * 0.5f, 1f) * width) % width];
                    float value = 0.86f + 0.08f * (streak - 0.5f) - 0.16f * line;
                    byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(value * 255f), 0, 255);
                    pixels[y * width + x] = new Color32(g, g, g, 255);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }
    }
}
