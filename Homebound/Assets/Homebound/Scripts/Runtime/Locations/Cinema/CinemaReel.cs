using UnityEngine;

namespace Homebound.Runtime.Locations
{
    /// <summary>
    /// 銀幕上放的「片子」：8 段程式產生的抽象畫面，照順序循環（一輪 6 分 40 秒）。每一段有一個氣氛（<see cref="CinemaMood"/>）：
    /// 平靜（藍綠色、很慢）、明亮（暖色、活潑一點）、緊張（暗，偶爾有紅色或白色的光慢慢亮起來）。
    /// <para>
    /// 畫面只有慢慢流動的色塊、光斑、漸層和簡單的幾何形狀（圓、圓環、光帶）：不是任何現成的作品，沒有人或角色的形狀、文字、數字、商標。
    /// 每一段是時間的連續函數（同一個時間永遠是同一格畫面），所有的變化都很慢：位置的週期 15 秒以上、亮度的起落 6 秒以上，
    /// 從畫面外繞回來的東西繞回來的時候都在畫面外；整個銀幕的平均亮度一秒內的變化遠小於最大亮度的 25%（CinemaPlayTests 每 0.05 秒取樣整個循環檢查）。
    /// 換段用 <see cref="FadeSeconds"/> 秒的淡入淡出（在 <see cref="CinemaScreen"/> 裡做）。
    /// </para>
    /// 形狀的大小都比算平均顏色的格子（銀幕高的 1/20）寬兩格以上，平均顏色才不會跟著格子跳（見 <see cref="CinemaPicture.Average"/>）。
    /// 顏色是線性的（光的強度）。明亮的段落整個銀幕平均亮度約 0.25–0.3、平靜約 0.07–0.1、緊張約 0.02–0.06。
    /// </summary>
    public static class CinemaReel
    {
        /// <summary>一段：名字（只在程式裡）、氣氛、長度（秒）。</summary>
        public readonly struct Segment
        {
            public readonly string Name;
            public readonly CinemaMood Mood;
            public readonly float Duration;

            public Segment(string name, CinemaMood mood, float duration)
            {
                Name = name;
                Mood = mood;
                Duration = duration;
            }
        }

        /// <summary>
        /// 8 段（交辦：至少 6 段、一段 40–60 秒、三種氣氛都有）。「明亮」的前後一定是「平靜」（不會從最暗的「緊張」直接換到最亮的「明亮」），
        /// 換段時亮度的落差小一點：平靜、明亮、平靜、緊張、平靜、明亮、平靜、緊張，再回到第一段。
        /// </summary>
        public static readonly Segment[] Segments =
        {
            new Segment("潮", CinemaMood.Calm, 52f),
            new Segment("午後", CinemaMood.Bright, 44f),
            new Segment("湖", CinemaMood.Calm, 56f),
            new Segment("暴風雨前", CinemaMood.Tense, 48f),
            new Segment("森", CinemaMood.Calm, 50f),
            new Segment("花", CinemaMood.Bright, 46f),
            new Segment("雲", CinemaMood.Calm, 50f),
            new Segment("遠方的燈", CinemaMood.Tense, 54f),
        };

        /// <summary>換段的淡入淡出（秒；交辦：至少 1.5 秒）。最大的亮度落差（明亮 ↔ 平靜）在這麼長的時間裡，一秒內的變化約最大亮度的 13%。</summary>
        public const float FadeSeconds = 8f;

        /// <summary>一整輪的長度（秒）。</summary>
        public static float CycleSeconds
        {
            get
            {
                float sum = 0f;
                foreach (Segment s in Segments) sum += s.Duration;
                return sum;
            }
        }

        /// <summary>第 segment 段在它自己的第 time 秒的畫面，顏色乘上 weight，加到 picture 上（一段最多 1 層背景、8 個形狀）。</summary>
        public static void Compose(CinemaPicture picture, int segment, float time, float weight)
        {
            if (weight <= 0f || !picture.BeginLayer(weight)) return;
            switch (segment)
            {
                case 0: Tide(picture, time); break;
                case 1: Afternoon(picture, time); break;
                case 2: Lake(picture, time); break;
                case 3: BeforeTheStorm(picture, time); break;
                case 4: Forest(picture, time); break;
                case 5: Flowers(picture, time); break;
                case 6: Clouds(picture, time); break;
                default: DistantLight(picture, time); break;
            }
        }

        static Color C(float r, float g, float b) => new Color(r, g, b, 1f);

        static float Frac(float x) => x - Mathf.Floor(x);

        /// <summary>從 start 開始，rise 秒慢慢亮到 1，停 hold 秒，再 fall 秒慢慢暗回 0（每一段都是 smoothstep，沒有瞬間的跳動）。</summary>
        public static float Pulse(float t, float start, float rise, float hold, float fall)
        {
            if (t <= start) return 0f;
            if (t < start + rise) return CinemaPicture.SmoothStep(start, start + rise, t);
            if (t < start + rise + hold) return 1f;
            return 1f - CinemaPicture.SmoothStep(start + rise + hold, start + rise + hold + fall, t);
        }

        const float A = CinemaSpec.ScreenAspect;

        /// <summary>
        /// 橫向的位置用「銀幕寬的幾分之幾」寫（2026-12-10 銀幕從 2.39:1 改成 1.85:1：構圖照比例縮過來，形狀的大小用銀幕的高當單位、不變，所以圓還是圓、不會被拉扁）。
        /// </summary>
        static float X(float fraction) => fraction * A;

        // ---- 0 潮（平靜）：深藍綠的漸層，幾團藍綠色的光慢慢漂，水面一樣的圓環慢慢擴散 ----

        static void Tide(CinemaPicture p, float t)
        {
            p.Background(C(0.010f, 0.035f, 0.065f), C(0.020f, 0.085f, 0.110f), new Vector2(A / 2f, 0f), new Vector2(A / 2f, 1f));
            p.Blob(new Vector2(X(0.40f) + X(0.125f) * Mathf.Sin(0.11f * t), 0.55f + 0.10f * Mathf.Sin(0.07f * t + 1.0f)), 0.75f, 0.42f,
                0.25f * Mathf.Sin(0.05f * t), C(0.030f, 0.130f, 0.150f));
            p.Blob(new Vector2(X(0.68f) + X(0.117f) * Mathf.Sin(0.09f * t + 2.0f), 0.40f + 0.12f * Mathf.Sin(0.13f * t)), 0.42f, C(0.025f, 0.115f, 0.135f));
            p.Blob(new Vector2(X(0.19f) + X(0.075f) * Mathf.Sin(0.06f * t + 4.0f), 0.74f + 0.06f * Mathf.Sin(0.08f * t)), 0.55f, C(0.015f, 0.045f, 0.120f));
            p.Bar(new Vector2(X(0.50f) + X(0.084f) * Mathf.Sin(0.04f * t), 0.30f + 0.05f * Mathf.Sin(0.08f * t)), X(0.67f), 0.09f,
                0.03f * Mathf.Sin(0.05f * t), C(0.020f, 0.060f, 0.060f));
            for (int k = 0; k < 2; k++)
            {
                float phase = Frac((t + 7f * k) / 14f);
                float radius = 0.10f + 0.75f * phase;
                float envelope = Mathf.Sin(Mathf.PI * phase);
                Vector2 center = k == 0 ? new Vector2(X(0.54f), 0.46f) : new Vector2(X(0.31f), 0.62f);
                p.Ring(center, radius, radius * 0.55f, 0f, 0.10f, C(0.030f, 0.090f, 0.090f) * envelope);
            }
        }

        // ---- 1 午後（明亮）：暖色的斜向漸層，左上一團暖光慢慢呼吸，柔和的光斑往上飄，一道金色的光帶斜斜掃過 ----

        /// <summary>光斑的橫向位置（銀幕寬的幾分之幾）。</summary>
        static readonly float[] BokehX = { 0.146f, 0.356f, 0.565f, 0.753f, 0.900f };
        static readonly float[] BokehSpeed = { 0.030f, 0.022f, 0.026f, 0.020f, 0.028f };
        static readonly float[] BokehRadius = { 0.16f, 0.12f, 0.20f, 0.14f, 0.18f };
        static readonly Color[] BokehColor =
        {
            new Color(0.16f, 0.13f, 0.08f), new Color(0.18f, 0.11f, 0.06f), new Color(0.14f, 0.12f, 0.09f), new Color(0.17f, 0.10f, 0.07f),
            new Color(0.15f, 0.13f, 0.08f),
        };

        static void Afternoon(CinemaPicture p, float t)
        {
            p.Background(C(0.30f, 0.16f, 0.05f), C(0.42f, 0.24f, 0.11f), new Vector2(X(0.084f), 0f), new Vector2(X(0.92f), 1f));
            p.Blob(new Vector2(X(0.23f) + X(0.033f) * Mathf.Sin(0.05f * t), 0.80f), 1.00f, 0.75f, 0f, C(0.20f, 0.13f, 0.05f) * (0.9f + 0.1f * Mathf.Sin(0.35f * t)));
            // 光帶從畫面左邊外面掃到右邊外面（24 秒一次），繞回來的時候整條都在畫面外（光帶橫向最多伸出 0.8）
            float sweep = -0.95f + (A + 1.91f) * Frac(t / 24f);
            p.Bar(new Vector2(sweep, 0.5f), 1.20f, 0.28f, 1.10f, C(0.12f, 0.09f, 0.035f));
            // 光斑從下面外面飄到上面外面，繞回來的時候在畫面外
            for (int k = 0; k < BokehX.Length; k++)
            {
                float y = -0.35f + 1.70f * Frac(0.17f * k + BokehSpeed[k] * t / 1.70f);
                p.Disc(new Vector2(X(BokehX[k]) + X(0.025f) * Mathf.Sin(0.2f * t + k), y), BokehRadius[k], 0.35f, BokehColor[k]);
            }
        }

        // ---- 2 湖（平靜）：深藍的夜，一個淡淡發光的圓和它在水面的倒影，水平線，水面的波紋 ----

        static void Lake(CinemaPicture p, float t)
        {
            p.Background(C(0.012f, 0.045f, 0.075f), C(0.008f, 0.020f, 0.060f), new Vector2(A / 2f, 0f), new Vector2(A / 2f, 1f));
            var light = new Vector2(X(0.71f), 0.72f + 0.03f * Mathf.Sin(0.05f * t));
            p.Blob(light, 0.42f, C(0.050f, 0.070f, 0.110f));
            p.Disc(light, 0.13f, 0.25f, C(0.30f, 0.34f, 0.40f));
            p.Bar(new Vector2(X(0.71f), 0.24f), 0.24f, 0.07f, Mathf.PI / 2f, C(0.10f, 0.12f, 0.15f) * (0.85f + 0.15f * Mathf.Sin(0.42f * t)));
            p.Bar(new Vector2(X(0.50f), 0.44f), X(0.71f), 0.07f, 0f, C(0.020f, 0.040f, 0.055f));
            p.Blob(new Vector2(X(0.25f) + X(0.105f) * Mathf.Sin(0.05f * t), 0.18f), 0.60f, 0.15f, 0f, C(0.020f, 0.060f, 0.065f));
            for (int k = 0; k < 2; k++)
            {
                float phase = Frac((t + 9f * k) / 18f);
                float radius = 0.10f + 0.55f * phase;
                Vector2 center = k == 0 ? new Vector2(X(0.335f), 0.22f) : new Vector2(X(0.523f), 0.30f);
                p.Ring(center, radius, radius * 0.45f, 0f, 0.10f, C(0.040f, 0.080f, 0.090f) * Mathf.Sin(Mathf.PI * phase));
            }
        }

        // ---- 3 暴風雨前（緊張）：很暗的灰紫，暗紫色的雲慢慢翻動；中間一段紅光從下面慢慢亮起來又退下去，之後右上一團白光慢慢亮起來又暗掉 ----

        static void BeforeTheStorm(CinemaPicture p, float t)
        {
            p.Background(C(0.030f, 0.018f, 0.030f), C(0.016f, 0.012f, 0.026f), new Vector2(A / 2f, 0f), new Vector2(A / 2f, 1f));
            for (int k = 0; k < 3; k++)
            {
                p.Blob(new Vector2(X(0.209f + 0.293f * k) + X(0.105f) * Mathf.Sin(0.07f * t + 2.1f * k), 0.60f + 0.20f * Mathf.Sin(0.05f * t + k)), 0.55f, 0.40f,
                    0.30f * Mathf.Sin(0.04f * t + k), C(0.040f, 0.014f, 0.060f));
            }
            float red = Pulse(t, 8f, 9f, 6f, 11f);
            p.Blob(new Vector2(X(0.523f), -0.05f + 0.30f * red), 1.00f, 0.55f, 0f, C(0.32f, 0.020f, 0.018f) * red);
            float white = Pulse(t, 28f, 7f, 3f, 9f);
            p.Blob(new Vector2(X(0.774f), 0.78f), 0.30f, C(0.30f, 0.30f, 0.33f) * white);
            p.Disc(new Vector2(X(0.774f), 0.78f), 0.11f, 0.40f, C(0.35f, 0.35f, 0.38f) * white);
            p.Bar(new Vector2(X(0.418f) + X(0.126f) * Mathf.Sin(0.03f * t), 0.50f), 0.90f, 0.08f, 0.60f + 0.10f * Mathf.Sin(0.05f * t), C(0.040f, 0.022f, 0.020f));
        }

        // ---- 5 花（明亮）：暖粉到暖紫的斜向漸層，五個顏色不同的圓慢慢繞著中心轉，中間一個金色的圓環慢慢呼吸 ----

        static readonly float[] OrbitRadius = { 0.30f, 0.55f, 0.42f, 0.62f, 0.36f };
        static readonly float[] PetalRadius = { 0.20f, 0.16f, 0.24f, 0.14f, 0.18f };
        static readonly Color[] PetalColor =
        {
            new Color(0.22f, 0.10f, 0.06f), new Color(0.20f, 0.16f, 0.04f), new Color(0.18f, 0.08f, 0.12f), new Color(0.12f, 0.16f, 0.08f),
            new Color(0.20f, 0.12f, 0.10f),
        };

        static void Flowers(CinemaPicture p, float t)
        {
            p.Background(C(0.40f, 0.20f, 0.15f), C(0.30f, 0.19f, 0.24f), new Vector2(0f, 1f), new Vector2(A, 0f));
            var center = new Vector2(X(0.50f), 0.50f);
            for (int k = 0; k < OrbitRadius.Length; k++)
            {
                float angle = 2f * Mathf.PI * (k / (float)OrbitRadius.Length + t / 40f);
                var c = new Vector2(center.x + OrbitRadius[k] * Mathf.Cos(angle), center.y + 0.6f * OrbitRadius[k] * Mathf.Sin(angle));
                p.Disc(c, PetalRadius[k], 0.30f, PetalColor[k]);
            }
            float ring = 0.32f + 0.04f * Mathf.Sin(0.3f * t);
            p.Ring(center, ring, ring * 0.9f, 0f, 0.09f, C(0.14f, 0.11f, 0.03f));
            p.Blob(center, 0.35f, C(0.06f, 0.05f, 0.04f));
        }

        // ---- 4 森（平靜）：深綠的漸層，三層霧一樣的橫向光帶慢慢漂，兩道斜斜的光慢慢呼吸 ----

        static void Forest(CinemaPicture p, float t)
        {
            p.Background(C(0.015f, 0.045f, 0.035f), C(0.022f, 0.075f, 0.060f), new Vector2(A / 2f, 0f), new Vector2(A / 2f, 1f));
            for (int k = 0; k < 3; k++)
            {
                p.Bar(new Vector2(X(0.502f) + X(0.167f) * Mathf.Sin(0.03f * t + k), 0.22f + 0.25f * k + 0.04f * Mathf.Sin(0.06f * t + 2f * k)), X(0.795f), 0.10f,
                    0.02f * Mathf.Sin(0.05f * t + k), C(0.025f, 0.055f, 0.045f));
            }
            for (int k = 0; k < 2; k++)
            {
                float breath = 0.75f + 0.25f * Mathf.Sin(0.25f * t + 1.7f * k);
                p.Bar(new Vector2(X(0.293f + 0.377f * k) + X(0.042f) * Mathf.Sin(0.04f * t + k), 0.65f), 0.55f, 0.09f, -1.25f + 0.05f * Mathf.Sin(0.03f * t),
                    C(0.060f, 0.080f, 0.050f) * breath);
            }
            for (int k = 0; k < 2; k++)
                p.Blob(new Vector2(X(0.377f + 0.209f * k) + X(0.063f) * Mathf.Sin(0.05f * t + k), 0.55f + 0.10f * Mathf.Sin(0.07f * t + k)), 0.30f, C(0.030f, 0.070f, 0.045f));
        }

        // ---- 6 雲（平靜）：藍綠的夜空，四片拉長的雲慢慢飄，下面一道淡淡的光 ----

        static void Clouds(CinemaPicture p, float t)
        {
            p.Background(C(0.022f, 0.050f, 0.070f), C(0.010f, 0.022f, 0.050f), new Vector2(A / 2f, 0f), new Vector2(A / 2f, 1f));
            for (int k = 0; k < 4; k++)
            {
                p.Blob(new Vector2(X(0.167f + 0.209f * k) + X(0.063f) * Mathf.Sin(0.04f * t + k), 0.62f + 0.12f * Mathf.Sin(0.05f * t + 1.3f * k)), 0.55f, 0.16f,
                    0.05f * Mathf.Sin(0.03f * t + k), C(0.035f, 0.065f, 0.085f));
            }
            p.Blob(new Vector2(X(0.628f) + X(0.084f) * Mathf.Sin(0.03f * t), 0.15f), X(0.50f), 0.25f, 0f, C(0.030f, 0.070f, 0.070f));
            p.Bar(new Vector2(X(0.50f), 0.33f + 0.03f * Mathf.Sin(0.06f * t)), X(0.753f), 0.08f, 0f, C(0.020f, 0.045f, 0.050f));
        }

        // ---- 7 遠方的燈（緊張）：幾乎全黑；中間一個白光慢慢亮起來、停一下、再慢慢暗掉，兩側的暗紅慢慢一明一暗，一道淡淡的光慢慢轉 ----

        static void DistantLight(CinemaPicture p, float t)
        {
            p.Background(C(0.020f, 0.020f, 0.028f), C(0.010f, 0.012f, 0.020f), new Vector2(A / 2f, 0f), new Vector2(A / 2f, 1f));
            var center = new Vector2(A / 2f, 0.52f);
            float light = Pulse(t, 6f, 12f, 10f, 14f);
            p.Blob(center, 0.55f, C(0.070f, 0.070f, 0.080f) * light);
            p.Disc(center, 0.11f, 0.35f, C(0.40f, 0.40f, 0.42f) * light);
            for (int k = 0; k < 2; k++)
            {
                float glow = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * t / 16f + k * Mathf.PI);
                p.Blob(new Vector2(0.10f + (A - 0.20f) * k, 0.45f), 0.55f, 0.70f, 0f, C(0.16f, 0.010f, 0.010f) * glow);
            }
            p.Bar(center, 1.40f, 0.08f, 0.40f + 0.08f * t, C(0.035f, 0.035f, 0.045f) * (0.3f + 0.7f * light));
            p.Bar(new Vector2(X(0.50f), 0.12f), X(0.753f), 0.09f, 0f, C(0.020f, 0.018f, 0.025f));
        }
    }
}
