using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Barista
{
    /// <summary>
    /// 義式這一半精修外觀的材質（整個吧台共用一套，共 11 個）：髮絲紋不鏽鋼、鏡面鍍鉻、黑（烤漆、橡膠、塑膠都用它）、
    /// 螢幕玻璃（顯示器後面的深色面板）、木頭（握把）、白瓷（濃縮杯、壓力錶的錶面）、咖啡（粉、液面、水柱、豆子）、透明的豆倉（帶一點灰），
    /// 第二輪（照片）加的三個：Strada X 的霧面深灰（機身、側框、沖煮頭的蓋子、欄杆）、側框上淡藍灰的半透明玻璃、格柵和打孔板（一張貼圖集）。
    /// <list type="bullet">
    /// <item>參數照咖啡廳的材質（<see cref="CafeMaterials"/>：Stainless、Chrome、Black、Ceramic、HopperGlass），寫實程度一致。</item>
    /// <item>金屬和螢幕不畫燈光的亮點：近距離的點光源在金屬上會變成一大塊白（同咖啡廳的做法）；沒有自發光。</item>
    /// <item>貼圖（髮絲紋、木紋、格柵的貼圖集）用程式畫，灰階、沒有任何文字或標誌，登記給吧台（<see cref="BarStation.OwnAsset"/>）。</item>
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
        /// <summary>透明的豆倉（E80S；第二輪從煙燻色改成照片裡的透明、帶一點灰）。Leva X 拉霸機構的透明外殼和圓鼓的透明圓盤也用它。</summary>
        public Material Hopper;
        /// <summary>Strada X 的霧面深灰烤漆（機身、側框、沖煮頭的蓋子、溫杯區的欄杆）。</summary>
        public Material Grey;
        /// <summary>Strada X 側框上淡藍灰的半透明玻璃（後面是一片暗的底，不做內部零件）。</summary>
        public Material Glass;
        /// <summary>
        /// 格柵和打孔板：不鏽鋼上的深色孔，一張 256 × 256 的貼圖集分成四格（<see cref="SlotCell"/>、<see cref="ShortSlotCell"/>、
        /// <see cref="TriangleCell"/>、<see cref="RoundCell"/>），網格用 <see cref="RefinedEspressoMesh.Tiled"/> 一格一格鋪上去（孔不是挖出來的）。
        /// </summary>
        public Material Grate;

        /// <summary>貼圖集的四格（UV 的左下角、寬、高；往內縮 2 個像素，遠看的時候格子之間不會互相滲色）。</summary>
        public static readonly Vector4 SlotCell = Cell(0, 0);
        public static readonly Vector4 ShortSlotCell = Cell(1, 0);
        public static readonly Vector4 TriangleCell = Cell(0, 1);
        public static readonly Vector4 RoundCell = Cell(1, 1);

        const int AtlasSize = 256;

        static Vector4 Cell(int column, int row)
        {
            const float inset = 2f / AtlasSize;
            return new Vector4(column * 0.5f + inset, row * 0.5f + inset, 0.5f - 2f * inset, 0.5f - 2f * inset);
        }

        public IEnumerable<Material> All => new[] { Steel, Chrome, Black, Screen, Wood, Ceramic, Coffee, Hopper, Grey, Glass, Grate };

        public static RefinedEspressoMaterials Create(BarStation station)
        {
            var random = new System.Random(5150);
            Texture2D hairline = station.OwnAsset(Hairline(random));
            Texture2D grain = station.OwnAsset(WoodGrain(random));
            Texture2D grate = station.OwnAsset(GrateAtlas());
            return new RefinedEspressoMaterials
            {
                // UV 以公尺計：髮絲紋一張約 25 公分見方，木紋一張約 12 × 30 公分；格柵的 UV 是貼圖集的座標（不重複）
                Steel = NoHighlights(Lit(station, "EspressoSteel", new Color(0.72f, 0.72f, 0.73f), 0.58f, 1f, hairline, new Vector2(4f, 4f))),
                Chrome = NoHighlights(Lit(station, "EspressoChrome", new Color(0.83f, 0.83f, 0.84f), 0.84f, 1f)),
                Black = Lit(station, "EspressoBlack", new Color(0.05f, 0.05f, 0.055f), 0.38f, 0.1f),
                Screen = NoHighlights(Lit(station, "EspressoScreen", new Color(0.018f, 0.022f, 0.026f), 0.9f, 0f)),
                Wood = Lit(station, "EspressoWood", new Color(0.50f, 0.32f, 0.19f), 0.45f, 0f, grain, new Vector2(1f / 0.12f, 1f / 0.30f)),
                Ceramic = Lit(station, "EspressoCeramic", new Color(0.92f, 0.90f, 0.86f), 0.72f, 0f),
                Coffee = Lit(station, "EspressoCoffee", new Color(0.30f, 0.18f, 0.10f), 0.5f, 0f),
                Hopper = Translucent(Lit(station, "EspressoHopper", new Color(0.72f, 0.75f, 0.78f, 0.28f), 0.9f, 0f)),
                Grey = Lit(station, "EspressoGrey", new Color(0.30f, 0.30f, 0.29f), 0.42f, 0.08f),
                Glass = Translucent(NoHighlights(Lit(station, "EspressoGlass", new Color(0.60f, 0.71f, 0.81f, 0.68f), 0.85f, 0f))),
                Grate = NoHighlights(Lit(station, "EspressoGrate", new Color(0.90f, 0.90f, 0.91f), 0.62f, 1f, grate, Vector2.one)),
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

        /// <summary>一般的 alpha 混合（透明的豆倉）：不寫深度、排在透明的佇列。</summary>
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

        /// <summary>
        /// 格柵和打孔板的貼圖集（灰階，256 × 256、四格各 128 × 128）：亮的不鏽鋼上的深色孔，孔的邊緣有一圈稍亮的倒角。
        /// 左下：長條孔（Strada X 的溫杯區、滴水盤）；右下：短的長條孔（滴水盤上放杯子的小平台）；
        /// 左上：一正一倒交錯的三角形孔（Leva X 的滴水盤）；右上：交錯的圓孔（Leva X 的溫杯區）。
        /// </summary>
        static Texture2D GrateAtlas()
        {
            const int size = AtlasSize, cell = size / 2;
            Texture2D texture = NewTexture("EspressoGrateAtlas", size, size);
            texture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int column = x / cell, row = y / cell;
                    // 這一格裡的座標（0–1）
                    float u = (x % cell + 0.5f) / cell, v = (y % cell + 0.5f) / cell;
                    float hole; // 1 = 孔、0 = 板子；中間的值是邊緣
                    if (row == 0 && column == 0) hole = Slot(u, v, 8, 4, 0.55f, 0.84f);
                    else if (row == 0) hole = Slot(u, v, 4, 6, 0.36f, 0.62f);
                    else if (column == 0) hole = Triangles(u, v, 5);
                    else hole = Round(u, v, 6, 0.30f);
                    float value = Mathf.Lerp(0.90f, 0.10f, hole);
                    // 孔的邊緣亮一點點（倒角反光）
                    if (hole > 0.05f && hole < 0.6f) value = Mathf.Max(value, 0.96f);
                    byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(value * 255f), 0, 255);
                    pixels[y * size + x] = new Color32(g, g, g, 255);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        /// <summary>長條孔（膠囊形，沿 v）：每格 columns × rows 個，孔寬 width、長 length（佔一個間距的比例）。</summary>
        static float Slot(float u, float v, int columns, int rows, float width, float length)
        {
            // 換成「一整格貼圖」的單位算距離，孔才不會被拉長或壓扁
            float px = (Mathf.Repeat(u * columns, 1f) - 0.5f) / columns;
            float py = (Mathf.Repeat(v * rows, 1f) - 0.5f) / rows;
            float halfW = width * 0.5f / columns, halfL = length * 0.5f / rows;
            float dy = Mathf.Max(0f, Mathf.Abs(py) - Mathf.Max(0f, halfL - halfW));
            float d = Mathf.Sqrt(px * px + dy * dy);
            return Mathf.Clamp01((halfW - d) * (AtlasSize / 2f) + 0.5f);
        }

        /// <summary>一正一倒交錯的三角形孔（每格 count × count 個）。</summary>
        static float Triangles(float u, float v, int count)
        {
            float cu = Mathf.Repeat(u * count, 1f), cv = Mathf.Repeat(v * count, 1f);
            int iu = Mathf.FloorToInt(u * count), iv = Mathf.FloorToInt(v * count);
            bool down = ((iu + iv) & 1) == 1;
            float y = down ? 1f - cv : cv;
            // 三角形：底在 y = 0.18、頂點在 y = 0.82，寬隨高度變窄
            float half = 0.36f * (0.82f - y) / 0.64f;
            if (y < 0.18f || y > 0.82f) return 0f;
            float d = half - Mathf.Abs(cu - 0.5f);
            return Mathf.Clamp01(d * 40f + 0.5f);
        }

        /// <summary>交錯排列的圓孔（每格 count 列，奇數列錯開半格）。</summary>
        static float Round(float u, float v, int count, float radius)
        {
            int row = Mathf.FloorToInt(v * count);
            float shift = (row & 1) == 1 ? 0.5f : 0f;
            float cu = Mathf.Repeat(u * count + shift, 1f) - 0.5f, cv = Mathf.Repeat(v * count, 1f) - 0.5f;
            float d = Mathf.Sqrt(cu * cu + cv * cv);
            return Mathf.Clamp01((radius - d) * 40f + 0.5f);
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
