using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 海邊的貼圖用的雜訊（都可以無縫重複：x、y 各自有自己的週期）和建貼圖的小工具。全部是純計算、不碰 Unity 的物件，可以在背景執行緒同時算
    /// （大張的貼圖用 <see cref="System.Threading.Tasks.Parallel"/> 一排一排平行算，建地點才不會卡太久）。
    /// </summary>
    public static class BeachNoise
    {
        public static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        static int Mod(int a, int n)
        {
            int m = a % n;
            return m < 0 ? m + n : m;
        }

        /// <summary>可以無縫重複的值雜訊：x 每 periodX 格、y 每 periodY 格一個循環。</summary>
        public static float Value(float x, float y, int periodX, int periodY, int seed)
        {
            int x0 = (int)System.Math.Floor(x);
            int y0 = (int)System.Math.Floor(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int xa = Mod(x0, periodX), xb = Mod(x0 + 1, periodX);
            int ya = Mod(y0, periodY), yb = Mod(y0 + 1, periodY);
            float a = Hash(xa, ya, seed), b = Hash(xb, ya, seed);
            float c = Hash(xa, yb, seed), d = Hash(xb, yb, seed);
            float top = a + (b - a) * fx, bottom = c + (d - c) * fx;
            return top + (bottom - top) * fy;
        }

        /// <summary>多層的值雜訊（0–1）：u、v 是貼圖座標（0–1，整張一個循環），basePeriod 是最低頻那層的格數。</summary>
        public static float Fbm(float u, float v, int basePeriod, int octaves, int seed)
        {
            float sum = 0f, amplitude = 0.5f, total = 0f;
            int period = basePeriod;
            for (int o = 0; o < octaves; o++)
            {
                sum += Value(u * period, v * period, period, period, seed + o * 31) * amplitude;
                total += amplitude;
                amplitude *= 0.5f;
                period *= 2;
            }
            return sum / total;
        }

        /// <summary>
        /// 可以無縫重複的細胞雜訊（x 每 periodX 格、y 每 periodY 格一個循環）：回傳到最近的特徵點的距離和到細胞邊界的距離
        /// （最近和第二近的距離差的一半），id 是那個細胞的亂數（0–1）。沙粒、石砌的石頭、樹皮的龜甲紋用。
        /// </summary>
        public static float Cells(float x, float y, int periodX, int periodY, int seed, out float edge, out float id)
        {
            int cx = (int)System.Math.Floor(x), cy = (int)System.Math.Floor(y);
            float best = 9f, second = 9f;
            id = 0f;
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int gx = cx + dx, gy = cy + dy;
                    int hx = Mod(gx, periodX), hy = Mod(gy, periodY);
                    float px = gx + 0.15f + 0.7f * Hash(hx, hy, seed), py = gy + 0.15f + 0.7f * Hash(hx, hy, seed + 7);
                    float ddx = px - x, ddy = py - y;
                    float d = (float)System.Math.Sqrt(ddx * ddx + ddy * ddy);
                    if (d < best)
                    {
                        second = best;
                        best = d;
                        id = Hash(hx, hy, seed + 13);
                    }
                    else if (d < second) second = d;
                }
            }
            edge = (second - best) * 0.5f;
            return best;
        }

        public static float Smooth(float edge0, float edge1, float x)
        {
            float t = (x - edge0) / (edge1 - edge0);
            t = t < 0f ? 0f : t > 1f ? 1f : t;
            return t * t * (3f - 2f * t);
        }

        public static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

        /// <summary>顏色貼圖（sRGB；linear = true 時是線性，法線貼圖用）：有 mipmap、可以重複、三線性、各向異性 8。</summary>
        public static Texture2D NewTexture(string name, int width, int height, bool linear = false, bool clamp = false)
        {
            return new Texture2D(width, height, TextureFormat.RGBA32, true, linear)
            {
                name = name,
                wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
            };
        }

        public static Texture2D Finish(Texture2D tex, Color32[] pixels)
        {
            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            return tex;
        }

        public static Color32 Rgb(float r, float g, float b)
        {
            return new Color32(ToByte(r), ToByte(g), ToByte(b), 255);
        }

        public static byte ToByte(float v)
        {
            int i = (int)(v * 255f + 0.5f);
            return (byte)(i < 0 ? 0 : i > 255 ? 255 : i);
        }

        /// <summary>
        /// 從高度圖（可以無縫重複）算法線貼圖：RGB = 法線 × 0.5 + 0.5、A = 1，線性。strength 是「相鄰兩個像素高度差 1 時的斜率」。
        /// URP Lit 的 _BumpMap 讀得到這種格式（執行時建立的貼圖沒有壓縮，照 RGB 解）。
        /// </summary>
        public static Color32[] NormalsFromHeight(float[] height, int size, float strength)
        {
            var p = new Color32[size * size];
            System.Threading.Tasks.Parallel.For(0, size, y =>
            {
                int yu = (y + 1) % size, yd = (y + size - 1) % size;
                for (int x = 0; x < size; x++)
                {
                    int xr = (x + 1) % size, xl = (x + size - 1) % size;
                    float dx = (height[y * size + xr] - height[y * size + xl]) * strength;
                    float dy = (height[yu * size + x] - height[yd * size + x]) * strength;
                    float nx = -dx, ny = -dy, nz = 1f;
                    float len = (float)System.Math.Sqrt(nx * nx + ny * ny + nz * nz);
                    nx /= len;
                    ny /= len;
                    nz /= len;
                    p[y * size + x] = new Color32(ToByte(nx * 0.5f + 0.5f), ToByte(ny * 0.5f + 0.5f), ToByte(nz * 0.5f + 0.5f), 255);
                }
            });
            return p;
        }
    }
}
