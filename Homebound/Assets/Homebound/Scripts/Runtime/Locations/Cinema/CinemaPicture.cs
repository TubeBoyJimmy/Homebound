using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 銀幕上的一格畫面：最多三層的背景漸層，加上最多 24 個柔邊的形狀（色塊、圓環、光帶、圓盤）。
    /// <see cref="CinemaScreen"/> 每一幀照片段的時間組出一格（<see cref="CinemaReel"/>），交給著色器畫（<see cref="Upload"/>，全域的著色器變數），
    /// 同時在這裡算整個銀幕的平均顏色（<see cref="Average"/>）：照到觀眾的燈跟著它變。
    /// <para>
    /// 同一套數學寫了兩次：著色器（CinemaScreen.shader 的 Picture）和這裡的 <see cref="Shade"/>。兩邊要一起改
    /// （CinemaPlayTests 會把著色器實際畫出來的平均顏色和這裡算的比對）。所有的形狀都是多項式的柔邊（沒有 exp、沒有亂數），便宜，邊緣也不會閃。
    /// </para>
    /// 座標（銀幕座標）：p = (u × 寬高比, v)，左下是 (0, 0)、右上是 (寬高比, 1)；長度的單位是銀幕的高。顏色是線性的（光的強度），
    /// 背景和形狀直接相加，最後每個顏色限制在 0–1。
    /// </summary>
    public sealed class CinemaPicture
    {
        public const int MaxShapes = 24;
        public const int MaxLayers = 3;

        /// <summary>形狀的種類（著色器裡是 ShapeB.w）。</summary>
        public enum ShapeKind
        {
            /// <summary>柔邊的色塊（可以是橢圓）：中心最亮，往外平滑地淡到 0。</summary>
            Blob = 0,
            /// <summary>圓環（可以壓扁成橢圓）。</summary>
            Ring = 1,
            /// <summary>光帶（長條，兩端也淡掉）。</summary>
            Bar = 2,
            /// <summary>圓盤（邊緣柔和的實心圓）。</summary>
            Disc = 3,
        }

        // 著色器的全域變數（CinemaScreen.shader 用同樣的名字）
        public static readonly int ShapeAId = Shader.PropertyToID("_HbCinemaShapeA");
        public static readonly int ShapeBId = Shader.PropertyToID("_HbCinemaShapeB");
        public static readonly int ShapeCId = Shader.PropertyToID("_HbCinemaShapeC");
        public static readonly int BackAId = Shader.PropertyToID("_HbCinemaBackA");
        public static readonly int BackBId = Shader.PropertyToID("_HbCinemaBackB");
        public static readonly int BackDirId = Shader.PropertyToID("_HbCinemaBackDir");
        public static readonly int ShapeCountId = Shader.PropertyToID("_HbCinemaShapeCount");
        public static readonly int LayerCountId = Shader.PropertyToID("_HbCinemaLayerCount");

        /// <summary>xy 中心、z 形狀參數（圓環：1 ÷ 環的相對寬；圓盤：邊緣的相對寬）、w 未用。</summary>
        public readonly Vector4[] ShapeA = new Vector4[MaxShapes];
        /// <summary>rgb 顏色（線性，已乘上這一層的權重）、w 種類。</summary>
        public readonly Vector4[] ShapeB = new Vector4[MaxShapes];
        /// <summary>xy 方向（cos、sin）、zw 1 ÷ 半徑（長軸、短軸）。</summary>
        public readonly Vector4[] ShapeC = new Vector4[MaxShapes];
        /// <summary>背景漸層起點、終點的顏色（已乘上權重；a 未用）。</summary>
        public readonly Vector4[] BackA = new Vector4[MaxLayers];
        public readonly Vector4[] BackB = new Vector4[MaxLayers];
        /// <summary>背景漸層：xy 中心（t = 0.5 的地方）、zw 方向 ÷ 漸層的長度。</summary>
        public readonly Vector4[] BackDir = new Vector4[MaxLayers];

        // 每個形狀在銀幕座標上的範圍（算平均時跳過碰不到的形狀）
        readonly Rect[] _bounds = new Rect[MaxShapes];

        public int ShapeCount { get; private set; }
        public int LayerCount { get; private set; }
        public float Aspect { get; }

        /// <summary>目前這一層的權重（加形狀、背景時顏色乘上它）。</summary>
        float _weight = 1f;

        public CinemaPicture(float aspect)
        {
            Aspect = aspect;
        }

        public void Clear()
        {
            ShapeCount = 0;
            LayerCount = 0;
            _weight = 1f;
        }

        /// <summary>開始一層（一個片段的畫面），之後加的背景和形狀的顏色都乘上 weight。層數滿了就回傳 false（這一層不畫）。</summary>
        public bool BeginLayer(float weight)
        {
            if (LayerCount >= MaxLayers) return false;
            _weight = Mathf.Max(0f, weight);
            return true;
        }

        /// <summary>
        /// 這一層的背景：從 from（顏色 a）到 to（顏色 b）的平滑漸層（兩點是銀幕座標；兩點外側維持 a、b）。
        /// </summary>
        public void Background(Color a, Color b, Vector2 from, Vector2 to)
        {
            if (LayerCount >= MaxLayers) return;
            Vector2 d = to - from;
            float length2 = Mathf.Max(d.sqrMagnitude, 1e-6f);
            Vector2 center = (from + to) / 2f;
            BackA[LayerCount] = new Vector4(a.r, a.g, a.b, 0f) * _weight;
            BackB[LayerCount] = new Vector4(b.r, b.g, b.b, 0f) * _weight;
            BackDir[LayerCount] = new Vector4(center.x, center.y, d.x / length2, d.y / length2);
            LayerCount++;
        }

        /// <summary>柔邊的色塊（橢圓）：中心、兩個半徑（沿 angle 方向、和它垂直的方向）、角度（弧度）、顏色。</summary>
        public void Blob(Vector2 center, float radiusX, float radiusY, float angle, Color color)
        {
            Add(ShapeKind.Blob, center, radiusX, radiusY, angle, 0f, color);
        }

        public void Blob(Vector2 center, float radius, Color color) => Blob(center, radius, radius, 0f, color);

        /// <summary>圓環：半徑（可以壓扁：radiusY ÷ radiusX）、環的寬（公尺單位是銀幕的高）。</summary>
        public void Ring(Vector2 center, float radiusX, float radiusY, float angle, float width, Color color)
        {
            float relative = Mathf.Max(width / Mathf.Max(radiusX, 1e-4f), 1e-3f);
            Add(ShapeKind.Ring, center, radiusX, radiusY, angle, 1f / relative, color);
        }

        /// <summary>光帶：中心、半長、半寬、角度（0 = 水平）。兩端的後半段慢慢淡掉。</summary>
        public void Bar(Vector2 center, float halfLength, float halfWidth, float angle, Color color)
        {
            Add(ShapeKind.Bar, center, halfLength, halfWidth, angle, 0f, color);
        }

        /// <summary>圓盤：半徑、邊緣的相對寬（0.1 = 半徑的 ±10% 之間淡掉）。</summary>
        public void Disc(Vector2 center, float radius, float edge, Color color)
        {
            Add(ShapeKind.Disc, center, radius, radius, 0f, Mathf.Clamp(edge, 0.01f, 0.95f), color);
        }

        void Add(ShapeKind kind, Vector2 center, float rx, float ry, float angle, float parameter, Color color)
        {
            if (ShapeCount >= MaxShapes || _weight <= 0f) return;
            rx = Mathf.Max(rx, 1e-3f);
            ry = Mathf.Max(ry, 1e-3f);
            int i = ShapeCount++;
            ShapeA[i] = new Vector4(center.x, center.y, parameter, 0f);
            ShapeB[i] = new Vector4(color.r * _weight, color.g * _weight, color.b * _weight, (float)kind);
            ShapeC[i] = new Vector4(Mathf.Cos(angle), Mathf.Sin(angle), 1f / rx, 1f / ry);
            // 範圍：旋轉後的外接長方形（圓環、圓盤多留邊緣的寬）
            float grow = kind == ShapeKind.Ring ? 1f + 1f / Mathf.Max(parameter, 1e-3f) : kind == ShapeKind.Disc ? 1f + parameter : 1f;
            float c = Mathf.Abs(Mathf.Cos(angle)), s = Mathf.Abs(Mathf.Sin(angle));
            float ex = (rx * c + ry * s) * grow, ey = (rx * s + ry * c) * grow;
            _bounds[i] = Rect.MinMaxRect(center.x - ex, center.y - ey, center.x + ex, center.y + ey);
        }

        // ---- 數學（和著色器的 Picture 一樣） ----

        /// <summary>柔邊：x = 0 時 1、x ≥ 1 時 0，中間是 (1 − x²)²。</summary>
        public static float Bump(float x)
        {
            float t = 1f - x * x;
            if (t <= 0f) return 0f;
            if (t > 1f) t = 1f;
            return t * t;
        }

        /// <summary>和著色器的 smoothstep 一樣（注意：不是 Mathf.SmoothStep）。</summary>
        public static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        /// <summary>銀幕座標 p 的顏色（線性，0–1）。</summary>
        public Color Shade(Vector2 p)
        {
            float r = 0f, g = 0f, b = 0f;
            for (int k = 0; k < LayerCount; k++)
            {
                Vector4 dir = BackDir[k];
                float t = Mathf.Clamp01((p.x - dir.x) * dir.z + (p.y - dir.y) * dir.w + 0.5f);
                t = t * t * (3f - 2f * t);
                Vector4 a = BackA[k], c = BackB[k];
                r += a.x + (c.x - a.x) * t;
                g += a.y + (c.y - a.y) * t;
                b += a.z + (c.z - a.z) * t;
            }
            for (int i = 0; i < ShapeCount; i++)
            {
                if (!_bounds[i].Contains(p)) continue;
                float v = ShapeValue(i, p);
                if (v <= 0f) continue;
                Vector4 col = ShapeB[i];
                r += col.x * v;
                g += col.y * v;
                b += col.z * v;
            }
            return new Color(Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b), 1f);
        }

        float ShapeValue(int i, Vector2 p)
        {
            Vector4 a = ShapeA[i], kind = ShapeB[i], c = ShapeC[i];
            float dx = p.x - a.x, dy = p.y - a.y;
            float qx = (dx * c.x + dy * c.y) * c.z;
            float qy = (-dx * c.y + dy * c.x) * c.w;
            float w = kind.w;
            if (w < 0.5f) return Bump(Mathf.Sqrt(qx * qx + qy * qy));
            if (w < 1.5f) return Bump(Mathf.Abs(Mathf.Sqrt(qx * qx + qy * qy) - 1f) * a.z);
            if (w < 2.5f) return Bump(Mathf.Abs(qy)) * Bump(Mathf.Max(Mathf.Abs(qx) - 0.5f, 0f) * 2f);
            return 1f - SmoothStep(1f - a.z, 1f + a.z, Mathf.Sqrt(qx * qx + qy * qy));
        }

        /// <summary>
        /// 整個銀幕的平均顏色（線性）：每隔一格取一點（columns × rows 個，取每一格的中心）。形狀都比兩格寬（<see cref="CinemaReel"/> 照這個畫），
        /// 所以形狀移動時平均值不會跟著格子跳。columns 沒給（0）時照寬高比算，格子是正方形（1.85:1 是 37 × 20）。
        /// </summary>
        public Color Average(int columns = 0, int rows = 20)
        {
            if (columns <= 0) columns = Mathf.Max(1, Mathf.RoundToInt(rows * Aspect));
            double r = 0.0, g = 0.0, b = 0.0;
            for (int y = 0; y < rows; y++)
            {
                float v = (y + 0.5f) / rows;
                for (int x = 0; x < columns; x++)
                {
                    Color c = Shade(new Vector2((x + 0.5f) / columns * Aspect, v));
                    r += c.r;
                    g += c.g;
                    b += c.b;
                }
            }
            double n = columns * rows;
            return new Color((float)(r / n), (float)(g / n), (float)(b / n), 1f);
        }

        /// <summary>線性顏色的亮度（Rec. 709 的權重，和 sRGB 一樣）。</summary>
        public static float Luminance(Color linear) => 0.2126f * linear.r + 0.7152f * linear.g + 0.0722f * linear.b;

        /// <summary>把這一格交給著色器（全域變數：同一時間只有一個電影院）。</summary>
        public void Upload()
        {
            Shader.SetGlobalVectorArray(ShapeAId, ShapeA);
            Shader.SetGlobalVectorArray(ShapeBId, ShapeB);
            Shader.SetGlobalVectorArray(ShapeCId, ShapeC);
            Shader.SetGlobalVectorArray(BackAId, BackA);
            Shader.SetGlobalVectorArray(BackBId, BackB);
            Shader.SetGlobalVectorArray(BackDirId, BackDir);
            Shader.SetGlobalFloat(ShapeCountId, ShapeCount);
            Shader.SetGlobalFloat(LayerCountId, LayerCount);
        }
    }
}
