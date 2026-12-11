using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace Homebound.Runtime.Look
{
    /// <summary>一張貼圖（某個部位用到的那一塊）的顏色統計（OKLab）。</summary>
    public struct LookStats
    {
        public bool Valid;
        /// <summary>主要的顏色：明度是中位數，色度是明度在中間一半（25%–75%）的像素的中位數（不會被白色的滾邊、黑色的扣子拉走）。</summary>
        public Lab Dominant;
        public float L05, L25, L50, L75, L95, StdL;
        /// <summary>算了幾個像素、那個部位的網格蓋到貼圖的幾成。</summary>
        public int Samples;
        public float Coverage;
        /// <summary>平均的顏色（線性）。</summary>
        public Color MeanLinear;
        /// <summary>最亮的 0.5% 的「最大通道」（線性；看會不會亮到發光）。</summary>
        public float MaxChannelP995;

        public override string ToString() => Valid
            ? $"主要 {Dominant}；L 5% {L05:F3} 50% {L50:F3} 95% {L95:F3} σ {StdL:F3}；{Samples} 點、覆蓋 {Coverage:P0}；平均 {LookColor.Hex(MeanLinear)}"
            : "（沒有資料）";
    }

    /// <summary>
    /// 烘色和量顏色（GPU 上做；UniVRM 在 Play Mode 載入的貼圖不能從 CPU 讀，見 UniGLTF 的 ImportedTexturesAccessibility）。
    /// <list type="bullet">
    /// <item>量：貼圖縮到最長邊 <see cref="LookSpec.StatsMaxSize"/> 像素、讀回來；只算那個部位的網格的 UV 蓋到的像素（同一張貼圖別的部位的地方、沒用到的空白不算）。</item>
    /// <item>烘：整張貼圖每個像素照 <see cref="LookTransform"/> 換色（著色器 Resources/HbLook/LookBake），存成一張新的 Texture2D（只在顯示卡上，和原本一樣大、一樣有沒有 mipmap）。
    /// 整張都換（不是只換 UV 蓋到的地方）：UV 島周圍的留邊也換掉了，遠看（mipmap）不會滲出一圈舊的顏色。</item>
    /// </list>
    /// </summary>
    public static class LookBaker
    {
        static Material s_bake;
        static readonly int SrcFactorId = Shader.PropertyToID("_HbSrcFactor");
        static readonly int OutDivideId = Shader.PropertyToID("_HbOutDivide");

        /// <summary>這一個 Play 階段烘出來、還沒釋放的貼圖有幾張（測試看有沒有漏放）。</summary>
        public static int LiveTextures { get; private set; }
        public static long LiveBytes { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            LiveTextures = 0;
            LiveBytes = 0;
        }

        /// <summary>烘色用的材質（找不到著色器、或這台電腦不能用時是 null：那就不換色）。</summary>
        public static Material BakeMaterial
        {
            get
            {
                if (s_bake != null) return s_bake;
                Shader shader = Resources.Load<Shader>(LookSpec.BakeShaderResource);
                if (shader == null || !shader.isSupported)
                {
                    Debug.LogWarning("[造型] 找不到烘色的著色器（Resources/" + LookSpec.BakeShaderResource + "），不換色");
                    return null;
                }
                s_bake = new Material(shader) { name = "造型：烘色", hideFlags = HideFlags.HideAndDontSave };
                return s_bake;
            }
        }

        public const string BakedPrefix = "造型：";

        /// <summary>
        /// 烘一張：source 的每個像素先乘 srcFactor，照 transform 換色，再除以 outDivide（平常是白色＝不除），alpha 照舊。
        /// 回傳新的貼圖（名稱以「造型：」開頭）；不能烘時回傳 null。用完要 <see cref="Release"/>。
        /// </summary>
        public static Texture Bake(Texture source, LookTransform transform, Color srcFactor, Color outDivide, out long bytes)
        {
            bytes = 0;
            Material bake = BakeMaterial;
            if (source == null || bake == null) return null;
            int w = source.width, h = source.height;
            bool mips = source.mipmapCount > 1;
            int mipCount = mips ? 1 + Mathf.FloorToInt(Mathf.Log(Mathf.Max(w, h), 2f)) : 1;
            var desc = new RenderTextureDescriptor(w, h, GraphicsFormat.R8G8B8A8_SRGB, GraphicsFormat.None, mipCount)
            {
                useMipMap = mips,
                autoGenerateMips = false,
                msaaSamples = 1,
                sRGB = true,
            };
            var rt = new RenderTexture(desc) { name = BakedPrefix + "烘色中", filterMode = source.filterMode, wrapMode = source.wrapMode };
            rt.Create();
            transform.SetOn(bake);
            bake.SetVector(SrcFactorId, new Color(srcFactor.r, srcFactor.g, srcFactor.b, 1f));
            bake.SetVector(OutDivideId, new Color(outDivide.r, outDivide.g, outDivide.b, 1f));
            RenderTexture activeBefore = RenderTexture.active;
            Graphics.Blit(source, rt, bake, 0);
            // Blit 會把 rt 留成 active：換回原本的（等一下 rt 可能被釋放；第八批 collect3 補的）
            if (RenderTexture.active == rt) RenderTexture.active = activeBefore;
            if (mips) rt.GenerateMips();

            Texture result = rt;
            if ((SystemInfo.copyTextureSupport & CopyTextureSupport.RTToTexture) != 0)
            {
                // 存成 Texture2D（只在顯示卡上：先 Apply 並丟掉 CPU 的那一份，再從 RenderTexture 整張複製過去，含 mipmap）
                var tex = new Texture2D(w, h, GraphicsFormat.R8G8B8A8_SRGB, mipCount, mips ? TextureCreationFlags.MipChain : TextureCreationFlags.None)
                {
                    filterMode = source.filterMode,
                    wrapModeU = source.wrapModeU,
                    wrapModeV = source.wrapModeV,
                    anisoLevel = source.anisoLevel,
                };
                tex.Apply(false, true);
                Graphics.CopyTexture(rt, tex);
                rt.Release();
                UnityEngine.Object.Destroy(rt);
                result = tex;
            }
            result.name = BakedPrefix + source.name;
            bytes = (long)w * h * 4L * (mips ? 4L : 3L) / 3L;
            LiveTextures++;
            LiveBytes += bytes;
            return result;
        }

        /// <summary>釋放 <see cref="Bake"/> 做的貼圖。</summary>
        public static void Release(Texture texture, long bytes)
        {
            if (texture == null) return;
            if (texture is RenderTexture rt) rt.Release();
            if (Application.isPlaying) UnityEngine.Object.Destroy(texture);
            else UnityEngine.Object.DestroyImmediate(texture);
            LiveTextures--;
            LiveBytes -= bytes;
        }

        // ================================================================ 量顏色

        /// <summary>貼圖縮小、讀回來（sRGB 的 8 位元，第 0 列在下面，和 UV 的 v = 0 一樣）。讀不到時回傳 null。</summary>
        public static Color32[] ReadSmall(Texture source, out int width, out int height)
        {
            width = height = 0;
            if (source == null) return null;
            int w = source.width, h = source.height;
            float s = Mathf.Min(1f, LookSpec.StatsMaxSize / (float)Mathf.Max(w, h));
            width = Mathf.Max(1, Mathf.RoundToInt(w * s));
            height = Mathf.Max(1, Mathf.RoundToInt(h * s));
            var rt = new RenderTexture(new RenderTextureDescriptor(width, height, GraphicsFormat.R8G8B8A8_SRGB, GraphicsFormat.None, 1) { sRGB = true, msaaSamples = 1 })
            {
                name = BakedPrefix + "量顏色",
                filterMode = FilterMode.Bilinear,
            };
            rt.Create();
            // Graphics.Blit 會把 rt 留成 RenderTexture.active：釋放之前換回原本的（不然 Unity 會警告「釋放的是 active 的 RenderTexture」；第八批 collect3 補的）
            RenderTexture activeBefore = RenderTexture.active;
            try
            {
                Graphics.Blit(source, rt);
                AsyncGPUReadbackRequest request = AsyncGPUReadback.Request(rt, 0, TextureFormat.RGBA32);
                request.WaitForCompletion();
                if (!request.hasError)
                {
                    NativeArray<Color32> data = request.GetData<Color32>();
                    if (data.Length == width * height) return data.ToArray();
                }
                // 讀不到時改用 ReadPixels（慢一點，但每個部位只量一次）
                RenderTexture previous = RenderTexture.active;
                RenderTexture.active = rt;
                var tmp = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
                tmp.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                RenderTexture.active = previous;
                Color32[] pixels = tmp.GetPixels32();
                UnityEngine.Object.Destroy(tmp);
                return pixels;
            }
            finally
            {
                if (RenderTexture.active == rt) RenderTexture.active = activeBefore;
                rt.Release();
                UnityEngine.Object.Destroy(rt);
            }
        }

        /// <summary>網格的這幾個子網格的 UV 三角形蓋到哪些格子（width × height，第 0 列在下面）。UV 超出 0–1 時照三角形的重心平移回來（貼圖是重複的）。</summary>
        public static bool[] UvMask(IEnumerable<(Mesh mesh, int submesh)> uses, int width, int height)
        {
            if (width <= 0 || height <= 0) return new bool[0];
            var mask = new bool[width * height];
            var uv = new List<Vector2>();
            foreach ((Mesh mesh, int submesh) in uses)
            {
                if (mesh == null || !mesh.isReadable || submesh < 0 || submesh >= mesh.subMeshCount) continue;
                uv.Clear();
                mesh.GetUVs(0, uv);
                if (uv.Count == 0) continue;
                int[] tris = mesh.GetTriangles(submesh);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    Vector2 a = uv[tris[t]], b = uv[tris[t + 1]], c = uv[tris[t + 2]];
                    var shift = new Vector2(Mathf.Floor((a.x + b.x + c.x) / 3f), Mathf.Floor((a.y + b.y + c.y) / 3f));
                    Raster(mask, width, height, a - shift, b - shift, c - shift);
                }
            }
            return mask;
        }

        static void Raster(bool[] mask, int w, int h, Vector2 a, Vector2 b, Vector2 c)
        {
            Vector2 pa = new Vector2(a.x * w, a.y * h), pb = new Vector2(b.x * w, b.y * h), pc = new Vector2(c.x * w, c.y * h);
            int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(pa.x, Mathf.Min(pb.x, pc.x))));
            int maxX = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(pa.x, Mathf.Max(pb.x, pc.x))));
            int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(pa.y, Mathf.Min(pb.y, pc.y))));
            int maxY = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(pa.y, Mathf.Max(pb.y, pc.y))));
            float area = (pb.x - pa.x) * (pc.y - pa.y) - (pc.x - pa.x) * (pb.y - pa.y);
            if (Mathf.Abs(area) < 1e-7f)
            {
                // 很細的三角形：至少標出三個頂點的格子
                Mark(mask, w, h, pa);
                Mark(mask, w, h, pb);
                Mark(mask, w, h, pc);
                return;
            }
            for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float w0 = ((pb.x - px) * (pc.y - py) - (pc.x - px) * (pb.y - py)) / area;
                    float w1 = ((pc.x - px) * (pa.y - py) - (pa.x - px) * (pc.y - py)) / area;
                    float w2 = 1f - w0 - w1;
                    if (w0 >= -0.02f && w1 >= -0.02f && w2 >= -0.02f) mask[y * w + x] = true;
                }
        }

        static void Mark(bool[] mask, int w, int h, Vector2 p)
        {
            int x = Mathf.Clamp(Mathf.FloorToInt(p.x), 0, w - 1), y = Mathf.Clamp(Mathf.FloorToInt(p.y), 0, h - 1);
            mask[y * w + x] = true;
        }

        /// <summary>量一張貼圖（乘上 factor）在 UV 蓋到的地方的顏色統計。mask 是 null 時全部算。</summary>
        public static LookStats Measure(Color32[] pixels, bool[] mask, Color factor)
        {
            var stats = new LookStats();
            if (pixels == null || pixels.Length == 0) return stats;
            int covered = 0;
            if (mask != null)
                foreach (bool m in mask)
                    if (m) covered++;
            bool useMask = mask != null && covered >= 16;
            float[] lut = LookColor.Srgb8ToLinear;
            var ls = new List<float>(pixels.Length);
            var las = new List<Lab>(pixels.Length);
            double sr = 0, sg = 0, sb = 0;
            var maxCh = new List<float>(pixels.Length);
            for (int pass = 0; pass < 2 && las.Count == 0; pass++)
            {
                // 第一輪只算不透明的像素；全部都是透明的（例如眉毛的貼圖大多是透明的）就第二輪全部算
                for (int i = 0; i < pixels.Length; i++)
                {
                    if (useMask && !mask[i]) continue;
                    Color32 p = pixels[i];
                    if (pass == 0 && p.a < 128) continue;
                    var lin = new Color(lut[p.r] * factor.r, lut[p.g] * factor.g, lut[p.b] * factor.b, 1f);
                    Lab lab = LookColor.ToLab(lin);
                    las.Add(lab);
                    ls.Add(lab.L);
                    sr += lin.r;
                    sg += lin.g;
                    sb += lin.b;
                    maxCh.Add(Mathf.Max(lin.r, Mathf.Max(lin.g, lin.b)));
                }
            }
            int n = las.Count;
            if (n == 0) return stats;
            ls.Sort();
            maxCh.Sort();
            float P(List<float> list, float q) => list[Mathf.Clamp(Mathf.RoundToInt(q * (list.Count - 1)), 0, list.Count - 1)];
            stats.L05 = P(ls, 0.05f);
            stats.L25 = P(ls, 0.25f);
            stats.L50 = P(ls, 0.50f);
            stats.L75 = P(ls, 0.75f);
            stats.L95 = P(ls, 0.95f);
            stats.MaxChannelP995 = P(maxCh, 0.995f);
            double mean = 0, sq = 0;
            foreach (float l in ls) mean += l;
            mean /= n;
            foreach (float l in ls) sq += (l - mean) * (l - mean);
            stats.StdL = (float)Math.Sqrt(sq / n);
            var aa = new List<float>();
            var bb = new List<float>();
            foreach (Lab lab in las)
                if (lab.L >= stats.L25 - 1e-4f && lab.L <= stats.L75 + 1e-4f)
                {
                    aa.Add(lab.a);
                    bb.Add(lab.b);
                }
            if (aa.Count == 0)
                foreach (Lab lab in las)
                {
                    aa.Add(lab.a);
                    bb.Add(lab.b);
                }
            aa.Sort();
            bb.Sort();
            stats.Dominant = new Lab(stats.L50, P(aa, 0.5f), P(bb, 0.5f));
            stats.Samples = n;
            stats.Coverage = useMask ? covered / (float)mask.Length : 1f;
            stats.MeanLinear = new Color((float)(sr / n), (float)(sg / n), (float)(sb / n), 1f);
            stats.Valid = true;
            return stats;
        }
    }
}
