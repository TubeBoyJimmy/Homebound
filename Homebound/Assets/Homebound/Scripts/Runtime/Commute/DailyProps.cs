using System.Collections.Generic;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Locations;

namespace Homebound.Runtime.Commute
{
    /// <summary>
    /// 日常的小事用到的小道具（第八批 W4-A daily）：飲料罐、掛著小鯊魚的鑰匙、文庫本、月台的三張海報。
    /// 全部用程式蓋簡單的形狀：<b>沒有文字、商標、真實的圖案</b>（罐子只有顏色和一條淡色的帶子；海報是抽象的圖形）。
    /// 效能（之後要在 VR 頭盔裡跑）：網格用內建的方塊、圓柱（共用一份），材質照顏色快取、整個遊戲共用；沒有碰撞體（不擋準心、不影響走路）、不投影。
    /// 海報的貼圖一張 256 × 362（B 系列的比例），第一次用到時畫一次。
    /// </summary>
    public static class DailyProps
    {
        /// <summary>350 ml 的罐子：高 12.2 公分、直徑 6.6 公分（和公園的販賣機同一個尺寸）。</summary>
        public const float CanHeight = 0.122f;
        public const float CanDiameter = 0.066f;
        /// <summary>文庫本（A6）：10.5 × 14.8 公分，厚 1.4 公分（約 250 頁）。</summary>
        public static readonly Vector3 PaperbackSize = new Vector3(0.105f, 0.148f, 0.014f);
        /// <summary>海報：B0 直式（103 × 145.6 公分）。車站的展覽、電影海報常見 B0、B1；離她約五公尺，用大的。</summary>
        public static readonly Vector2 PosterSize = new Vector2(1.03f, 1.456f);
        public const int PosterTextureWidth = 256;
        public const int PosterTextureHeight = 362;

        static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();
        static readonly Dictionary<string, Texture2D> PosterTextures = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, Material> PosterMaterials = new Dictionary<string, Material>();
        static Mesh _sphere;

        /// <summary>這個物件是不是這裡共用的材質、貼圖（測試看效能用：每個顏色只有一份）。</summary>
        public static int SharedMaterialCount => Materials.Count + PosterMaterials.Count;

        // ---- 飲料罐 ----

        /// <summary>四種飲料的顏色（和販賣機按鈕旁邊的色塊一樣）：熱可可紅褐、甜的罐裝咖啡奶茶色、熱茶綠、水淡藍。</summary>
        public static Color DrinkColor(string drinkId)
        {
            switch (drinkId)
            {
                case DailyDrinks.Cocoa: return new Color(0.55f, 0.22f, 0.16f);
                case DailyDrinks.SweetCoffee: return new Color(0.76f, 0.60f, 0.42f);
                case DailyDrinks.Tea: return new Color(0.30f, 0.50f, 0.30f);
                default: return new Color(0.60f, 0.78f, 0.92f);
            }
        }

        /// <summary>一罐飲料（直立；原點在罐子中心）。中間一條淡色的帶子，沒有字。</summary>
        public static GameObject Can(Transform parent, string drinkId)
        {
            var root = new GameObject("日常・飲料罐（" + DailyTexts.DrinkName(drinkId) + "）");
            root.transform.SetParent(parent, false);
            Color c = DrinkColor(drinkId);
            Part(root.transform, "罐身", CarMeshes.Cylinder, Mat("can_" + drinkId, c, 0.6f, 0.35f), Vector3.zero,
                new Vector3(CanDiameter, CanHeight / 2f, CanDiameter), Quaternion.identity);
            Part(root.transform, "帶子", CarMeshes.Cylinder, Mat("can_band", new Color(0.92f, 0.88f, 0.80f), 0.5f, 0.2f), new Vector3(0f, 0.008f, 0f),
                new Vector3(CanDiameter + 0.002f, 0.018f, CanDiameter + 0.002f), Quaternion.identity);
            Part(root.transform, "蓋子", CarMeshes.Cylinder, Mat("can_lid", new Color(0.78f, 0.79f, 0.80f), 0.8f, 0.9f), new Vector3(0f, CanHeight / 2f, 0f),
                new Vector3(CanDiameter * 0.86f, 0.003f, CanDiameter * 0.86f), Quaternion.identity);
            return root;
        }

        // ---- 鑰匙和小鯊魚 ----

        /// <summary>一串鑰匙：金屬圈、兩把鑰匙、一隻褪了色的小鯊魚（灰藍、肚子淡）。原點在圈的中心。</summary>
        public static GameObject Keys(Transform parent)
        {
            var root = new GameObject("日常・鑰匙和小鯊魚");
            root.transform.SetParent(parent, false);
            Material metal = Mat("key_metal", new Color(0.80f, 0.78f, 0.70f), 0.75f, 0.9f);
            Part(root.transform, "圈", CarMeshes.StrapRing, metal, Vector3.zero, Vector3.one * (0.012f / TrainCarSpec.StrapRingRadius), Quaternion.identity);
            Part(root.transform, "鑰匙一", CarMeshes.Cube, metal, new Vector3(-0.008f, -0.035f, 0f), new Vector3(0.012f, 0.045f, 0.002f), Quaternion.Euler(0f, 0f, 8f));
            Part(root.transform, "鑰匙二", CarMeshes.Cube, Mat("key_brass", new Color(0.78f, 0.64f, 0.34f), 0.7f, 0.9f), new Vector3(0.006f, -0.034f, 0.002f),
                new Vector3(0.011f, 0.042f, 0.002f), Quaternion.Euler(0f, 0f, -10f));
            Material faded = Mat("shark_faded", new Color(0.55f, 0.62f, 0.68f), 0.25f, 0f);
            Transform shark = new GameObject("小鯊魚").transform;
            shark.SetParent(root.transform, false);
            shark.localPosition = new Vector3(0.018f, -0.05f, 0.004f);
            shark.localRotation = Quaternion.Euler(0f, 0f, -70f);
            Part(shark, "身體", Sphere, faded, Vector3.zero, new Vector3(0.016f, 0.05f, 0.016f), Quaternion.identity);
            Part(shark, "肚子", Sphere, Mat("shark_belly", new Color(0.86f, 0.86f, 0.82f), 0.25f, 0f), new Vector3(0f, -0.002f, 0.004f),
                new Vector3(0.011f, 0.036f, 0.01f), Quaternion.identity);
            Part(shark, "背鰭", CarMeshes.Cube, faded, new Vector3(-0.008f, 0.004f, 0f), new Vector3(0.012f, 0.012f, 0.003f), Quaternion.Euler(0f, 0f, 45f));
            Part(shark, "尾巴", CarMeshes.Cube, faded, new Vector3(0f, -0.027f, 0f), new Vector3(0.016f, 0.006f, 0.003f), Quaternion.Euler(0f, 0f, 30f));
            return root;
        }

        // ---- 文庫本 ----

        /// <summary>一本文庫本：封面是抽象的色塊（藍綠的底、一塊土黃）、下面一條米色的書腰。沒有字。原點在書的中心，封面朝 +Z。</summary>
        public static GameObject Paperback(Transform parent)
        {
            var root = new GameObject("日常・文庫本");
            root.transform.SetParent(parent, false);
            Vector3 s = PaperbackSize;
            Part(root.transform, "書頁", CarMeshes.Cube, Mat("book_pages", new Color(0.93f, 0.91f, 0.84f), 0.1f, 0f), Vector3.zero, s, Quaternion.identity);
            Part(root.transform, "封面", CarMeshes.Cube, Mat("book_cover", new Color(0.30f, 0.52f, 0.52f), 0.2f, 0f), new Vector3(0f, 0f, s.z / 2f),
                new Vector3(s.x + 0.002f, s.y + 0.002f, 0.0015f), Quaternion.identity);
            Part(root.transform, "色塊", CarMeshes.Cube, Mat("book_block", new Color(0.82f, 0.62f, 0.28f), 0.2f, 0f), new Vector3(0.018f, 0.025f, s.z / 2f + 0.001f),
                new Vector3(0.05f, 0.05f, 0.001f), Quaternion.identity);
            Part(root.transform, "書腰", CarMeshes.Cube, Mat("book_obi", new Color(0.95f, 0.92f, 0.82f), 0.25f, 0f), new Vector3(0f, -s.y * 0.34f, s.z / 2f + 0.0012f),
                new Vector3(s.x + 0.004f, s.y * 0.28f, 0.0012f), Quaternion.identity);
            Part(root.transform, "背", CarMeshes.Cube, Mat("book_cover", new Color(0.30f, 0.52f, 0.52f), 0.2f, 0f), new Vector3(-s.x / 2f, 0f, 0f),
                new Vector3(0.0015f, s.y + 0.002f, s.z + 0.002f), Quaternion.identity);
            return root;
        }

        // ---- 月台的海報 ----

        /// <summary>
        /// 一張海報（B0，直式）：深灰的細框、印好的面。center 是海報中心（世界座標），normal 是海報朝外的方向。
        /// 圖案：水母特展是深藍裡幾隻半透明的水母；那部電影是整片傍晚的顏色和一條地平線（沒有人物、沒有片名）；冬裝的廣告是一條芥末黃的圍巾和幾片落葉。
        /// </summary>
        public static GameObject Poster(Transform parent, string poster, Vector3 center, Vector3 normal)
        {
            var root = new GameObject("日常・海報（" + poster + "）");
            root.transform.SetParent(parent, true);
            root.transform.SetPositionAndRotation(center, Quaternion.LookRotation(-normal, Vector3.up));
            // 框：深灰、比海報大 3 公分、厚 1.5 公分（貼在牆上）
            Part(root.transform, "框", CarMeshes.Cube, Mat("poster_frame", new Color(0.18f, 0.18f, 0.19f), 0.4f, 0.6f), new Vector3(0f, 0f, 0.0075f),
                new Vector3(PosterSize.x + 0.03f, PosterSize.y + 0.03f, 0.015f), Quaternion.identity);
            var face = new GameObject("面");
            face.transform.SetParent(root.transform, false);
            face.transform.localPosition = new Vector3(0f, 0f, -0.002f);
            face.transform.localRotation = Quaternion.identity;
            face.transform.localScale = new Vector3(PosterSize.x, PosterSize.y, 1f);
            face.AddComponent<MeshFilter>().sharedMesh = Quad;
            var renderer = face.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = PosterMaterial(poster);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return root;
        }

        static Material PosterMaterial(string poster)
        {
            if (PosterMaterials.TryGetValue(poster, out Material m) && m != null) return m;
            m = new Material(CarMeshes.DefaultMaterial) { name = "日常・海報（" + poster + "）" };
            Texture2D tex = PosterTexture(poster);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.35f);
            // 燈箱一樣稍微亮一點（月台是晚上）：自發光用同一張貼圖、很淡
            if (m.HasProperty("_EmissionMap"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetTexture("_EmissionMap", tex);
                m.SetColor("_EmissionColor", new Color(0.35f, 0.35f, 0.35f));
            }
            PosterMaterials[poster] = m;
            return m;
        }

        /// <summary>海報的貼圖（程式畫的抽象圖形；同一張只畫一次）。</summary>
        public static Texture2D PosterTexture(string poster)
        {
            if (PosterTextures.TryGetValue(poster, out Texture2D t) && t != null) return t;
            int w = PosterTextureWidth, h = PosterTextureHeight;
            var pixels = new Color32[w * h];
            switch (poster)
            {
                case DailyLife.PosterJelly: DrawJelly(pixels, w, h); break;
                case DailyLife.PosterDuskFilm: DrawDusk(pixels, w, h); break;
                default: DrawScarf(pixels, w, h); break;
            }
            t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "日常・海報（" + poster + "）", wrapMode = TextureWrapMode.Clamp, anisoLevel = 2 };
            t.SetPixels32(pixels);
            t.Apply(true, true);
            PosterTextures[poster] = t;
            return t;
        }

        static void DrawJelly(Color32[] p, int w, int h)
        {
            // 深藍的漸層（上面亮一點），幾隻水母：半透明的傘、底下飄的觸手，旁邊幾顆小氣泡
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                Color c = Color.Lerp(new Color(0.02f, 0.05f, 0.14f), new Color(0.06f, 0.20f, 0.36f), v);
                for (int x = 0; x < w; x++) p[y * w + x] = c;
            }
            var jellies = new[] { (0.30f, 0.72f, 0.16f), (0.68f, 0.58f, 0.12f), (0.45f, 0.36f, 0.20f), (0.78f, 0.82f, 0.08f), (0.20f, 0.22f, 0.09f) };
            foreach ((float cx, float cy, float r) in jellies)
            {
                float px = cx * w, py = cy * h, pr = r * w;
                // 觸手：從傘的下緣往下飄的細線
                for (int k = -3; k <= 3; k++)
                    for (int s = 0; s < (int)(pr * 2.2f); s++)
                    {
                        float x = px + k * pr * 0.22f + Mathf.Sin(s * 0.12f + k) * pr * 0.12f;
                        float y = py - s;
                        Blend(p, w, h, (int)x, (int)y, new Color(0.75f, 0.85f, 1f, 0.35f * (1f - s / (pr * 2.2f))));
                    }
                // 傘：上半圓，邊緣亮、裡面淡
                for (int y = (int)py; y < py + pr; y++)
                    for (int x = (int)(px - pr); x < px + pr; x++)
                    {
                        float dx = (x - px) / pr, dy = (y - py) / pr;
                        float d = dx * dx + dy * dy;
                        if (d > 1f) continue;
                        float a = 0.25f + 0.45f * d;
                        Blend(p, w, h, x, y, new Color(0.80f, 0.90f, 1f, a));
                    }
            }
            for (int i = 0; i < 18; i++)
            {
                int bx = (int)(Hash(i, 1) * w), by = (int)(Hash(i, 2) * h);
                int br = 1 + (int)(Hash(i, 3) * 3f);
                for (int y = -br; y <= br; y++)
                    for (int x = -br; x <= br; x++)
                        if (x * x + y * y <= br * br) Blend(p, w, h, bx + x, by + y, new Color(0.8f, 0.95f, 1f, 0.35f));
            }
        }

        static void DrawDusk(Color32[] p, int w, int h)
        {
            // 傍晚的天空：上面紫、往下粉紅、橘、近地平線金黃；地平線在 38% 的高度，太陽沉了一半；下面是暗的水面、一道反光；遠處一列小小的電車剪影
            float horizon = 0.38f;
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)(h - 1);
                Color c;
                if (v >= horizon)
                {
                    float t = (v - horizon) / (1f - horizon);
                    c = t < 0.25f ? Color.Lerp(new Color(0.98f, 0.74f, 0.36f), new Color(0.96f, 0.52f, 0.36f), t / 0.25f)
                        : t < 0.6f ? Color.Lerp(new Color(0.96f, 0.52f, 0.36f), new Color(0.78f, 0.40f, 0.52f), (t - 0.25f) / 0.35f)
                        : Color.Lerp(new Color(0.78f, 0.40f, 0.52f), new Color(0.30f, 0.22f, 0.46f), (t - 0.6f) / 0.4f);
                }
                else
                {
                    float t = v / horizon;
                    c = Color.Lerp(new Color(0.10f, 0.08f, 0.16f), new Color(0.36f, 0.22f, 0.30f), t);
                }
                for (int x = 0; x < w; x++) p[y * w + x] = c;
            }
            float sunX = w * 0.5f, sunY = h * horizon, sunR = w * 0.14f;
            for (int y = (int)sunY; y < sunY + sunR; y++)
                for (int x = (int)(sunX - sunR); x < sunX + sunR; x++)
                {
                    float dx = x - sunX, dy = y - sunY;
                    if (dx * dx + dy * dy <= sunR * sunR) Blend(p, w, h, x, y, new Color(1f, 0.86f, 0.55f, 0.95f));
                }
            // 水面的反光：太陽底下一道斷斷續續的亮線
            for (int y = (int)(sunY - h * 0.2f); y < sunY - 2; y += 3)
            {
                float half = sunR * (0.25f + 0.6f * Hash(y, 7));
                for (int x = (int)(sunX - half); x < sunX + half; x++) Blend(p, w, h, x, y, new Color(1f, 0.82f, 0.5f, 0.55f));
            }
            // 地平線上的一列電車（剪影）
            int trainY = (int)(h * horizon) + 1;
            for (int car = 0; car < 4; car++)
            {
                int x0 = (int)(w * 0.08f) + car * 22;
                for (int y = trainY; y < trainY + 7; y++)
                    for (int x = x0; x < x0 + 20; x++) Blend(p, w, h, x, y, new Color(0.15f, 0.10f, 0.16f, 0.9f));
                for (int x = x0 + 3; x < x0 + 18; x += 4) Blend(p, w, h, x, trainY + 4, new Color(1f, 0.85f, 0.5f, 0.9f));
            }
        }

        static void DrawScarf(Color32[] p, int w, int h)
        {
            // 米白的底、一條很大的芥末黃圍巾（一條彎彎的寬帶、針織的紋路、兩端的流蘇），幾片落葉
            for (int i = 0; i < p.Length; i++) p[i] = new Color(0.93f, 0.91f, 0.86f);
            Color mustard = new Color(0.82f, 0.64f, 0.16f);
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)(w - 1);
                float mid = h * (0.52f + 0.12f * Mathf.Sin(u * Mathf.PI * 1.6f + 0.4f));
                float half = h * 0.07f;
                for (int y = (int)(mid - half); y < mid + half; y++)
                {
                    float knit = (x / 4 + y / 3) % 2 == 0 ? 0.93f : 1f;
                    Blend(p, w, h, x, y, new Color(mustard.r * knit, mustard.g * knit, mustard.b * knit, 1f));
                }
                if (x < 10 || x > w - 11)
                    for (int y = (int)(mid + half); y < mid + half + 14; y += 1)
                        if (x % 3 == 0) Blend(p, w, h, x, y, new Color(mustard.r * 0.9f, mustard.g * 0.9f, mustard.b * 0.9f, 1f));
            }
            for (int i = 0; i < 9; i++)
            {
                int lx = (int)(Hash(i, 11) * w), ly = (int)(h * (0.12f + 0.3f * Hash(i, 12)));
                Color leaf = Hash(i, 13) > 0.5f ? new Color(0.78f, 0.42f, 0.18f) : new Color(0.62f, 0.30f, 0.16f);
                for (int y = -5; y <= 5; y++)
                    for (int x = -3; x <= 3; x++)
                        if (x * x * 3 + y * y <= 25) Blend(p, w, h, lx + x + y / 3, ly + y, leaf);
            }
        }

        static void Blend(Color32[] p, int w, int h, int x, int y, Color c)
        {
            if (x < 0 || y < 0 || x >= w || y >= h) return;
            Color under = p[y * w + x];
            p[y * w + x] = Color.Lerp(under, new Color(c.r, c.g, c.b, 1f), c.a);
        }

        static float Hash(int i, int salt)
        {
            uint n = (uint)(i * 374761393 + salt * 668265263);
            n = (n ^ (n >> 13)) * 1274126177u;
            return (n ^ (n >> 16)) % 10000 / 10000f;
        }

        // ---- 共用的網格、材質 ----

        static Mesh _quad;

        /// <summary>1 × 1 公尺的面（朝 -Z：海報掛在牆上，面向外）。</summary>
        static Mesh Quad
        {
            get
            {
                if (_quad != null) return _quad;
                _quad = new Mesh { name = "日常・海報的面" };
                _quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) };
                _quad.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
                _quad.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
                _quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                _quad.RecalculateBounds();
                return _quad;
            }
        }

        static Mesh Sphere
        {
            get
            {
                if (_sphere != null) return _sphere;
                GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                _sphere = temp.GetComponent<MeshFilter>().sharedMesh;
                if (Application.isPlaying) Object.Destroy(temp);
                else Object.DestroyImmediate(temp);
                return _sphere;
            }
        }

        static Material Mat(string key, Color color, float smoothness, float metallic)
        {
            if (Materials.TryGetValue(key, out Material m) && m != null) return m;
            m = new Material(CarMeshes.DefaultMaterial) { name = "日常・" + key };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            Materials[key] = m;
            return m;
        }

        static void Part(Transform parent, string name, Mesh mesh, Material material, Vector3 position, Vector3 scale, Quaternion rotation)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
