using System;
using System.Collections.Generic;

namespace Homebound.Editor.Audio
{
    /// <summary>
    /// 海邊（beach）的聲音（聲音第四輪，2026-12-10）：秋天傍晚的海、木棧道、背後的黑松林。
    /// <list type="bullet">
    /// <item>2D 的底 <c>amb_beach_bed</c>：遠處的海連成一片的低沉「轟——」＋耳邊一陣一陣的風（傍晚的海風不大）。</item>
    /// <item>3D 的海浪 <c>amb_beach_waves_w／c／e</c>：沿著水邊放三個音源（西、中、東），每一道浪「碎開 → 白浪推過來 → 沖上沙灘 → 退回去」（<see cref="SurfSynth"/>），
    /// 和畫面的浪對得上時間。三個檔長度不同（81／90／63 秒）。</item>
    /// <item>3D 的松林 <c>amb_beach_pines_w／e</c>：背後的黑松林被風吹的「松籟」，和底的風用同一條陣風（同樣 64 秒、同時開始），晚 1.3 秒（風從海上來：先吹到你、再吹到松林）。</item>
    /// <item>3D 的海鳥 <c>sfx_beach_gull</c>（8 個）：遠遠的、很少的一聲（遊戲裡平均約 45 秒一次）。</item>
    /// </list>
    /// </summary>
    public static class BeachRecipes
    {
        /// <summary>底和松林共用的長度（秒）：陣風對得上。</summary>
        public const double WindLoopSeconds = 64.0;
        /// <summary>陣風從耳邊到背後的松林晚多少秒（海風約 4 m/s、松林在 5–6 公尺後面）。</summary>
        public const double PineLagSeconds = 1.3;

        static int Frames(double seconds) => Synth.Frames(seconds);

        /// <summary>海邊的陣風（底和松林共用：同一個種子）。傍晚的海風：底 0.28、每 8–18 秒一陣、起來 1.5–3.5 秒、散 3–6 秒。</summary>
        public static double[] Gust()
        {
            var rng = SynthRandom.For("beach_wind", 0, "gust");
            return AmbienceKit.Gusts(rng, Frames(WindLoopSeconds), 0.28, 8.0, 18.0, 1.5, 3.5, 3.0, 6.0, 0.45, 0.9);
        }

        /// <summary>三個海浪的音源（西、中、東）：每一道浪的大小序列（一組大一點的浪夾在小的中間）、浪頭往東晚一點點。</summary>
        public static readonly SurfSynth.Shore[] Shores =
        {
            new SurfSynth.Shore { Id = "amb_beach_waves_w", Sizes = new[] { 0.70, 0.90, 1.10, 0.85, 0.60, 0.50, 0.65, 0.80, 0.60 }, Skew = -0.25, Wavelets = 1.7 },
            new SurfSynth.Shore { Id = "amb_beach_waves_c", Sizes = new[] { 0.55, 0.62, 0.80, 1.05, 1.20, 0.95, 0.70, 0.50, 0.58, 0.75 }, Skew = 0.0, Wavelets = 1.5 },
            new SurfSynth.Shore { Id = "amb_beach_waves_e", Sizes = new[] { 0.60, 0.85, 1.00, 0.75, 0.55, 0.70, 0.50 }, Skew = 0.3, Wavelets = 1.6 },
        };

        public static IEnumerable<SoundRecipe> Recipes()
        {
            yield return new SoundRecipe
            {
                Id = "amb_beach_bed", Channels = 2, Loop = true, Untracked = true, Render = v => Bed(),
                Method = "海邊的底（64 秒無縫循環，2D）：遠處整條海岸的浪疊在一起的低沉「轟——」（55 Hz–1.6 kHz，左右不相關，很慢的不規則起伏、偶爾一聲遠處的浪碎開）" +
                         "＋耳邊一陣一陣的風（傍晚的海風不大：每 8–18 秒一陣，風大時音色往上；和松林用同一條陣風）",
            };
            foreach (SurfSynth.Shore s in Shores)
            {
                SurfSynth.Shore shore = s;
                string where = shore.Id.EndsWith("_w") ? "西" : shore.Id.EndsWith("_c") ? "中" : "東";
                yield return new SoundRecipe
                {
                    Id = shore.Id, Loop = true, Untracked = true, Render = v => SurfSynth.Render(shore),
                    Method = $"海浪・{where}邊的音源（{shore.Sizes.Length * SurfSynth.SwellPeriod:F0} 秒無縫循環、{shore.Sizes.Length} 道浪，3D、沿著水邊）：" +
                             "每一道浪「碎開（寬頻的嘩＋氣泡）→ 白浪推過來 6 秒（翻滾的轟、1 kHz 附近寬的峰、亂流的起伏）→ 沖上沙灘的沙——（2–9 kHz）→ 退回去拖著沙和泡沫（細碎的顆粒、泡沫破掉）」，" +
                             "大小、碎開的位置、溯上和回流的長短每一道都不一樣，主浪之間有不規則的小碎波；浪的間隔照畫面 9 秒（遊戲裡對海面的時間）",
                };
            }
            foreach (string side in new[] { "w", "e" })
            {
                string id = "amb_beach_pines_" + side;
                yield return new SoundRecipe
                {
                    Id = id, Loop = true, Untracked = true, Render = v => Pines(id),
                    Method = "背後的黑松林（64 秒無縫循環，3D）：松針被風吹的「颯——」（松針粗約 1.5–2 毫米：0.2 × 風速 ÷ 粗細 ≈ 250–750 Hz 的一團，風大時往上滑）＋松針成束抖動的細碎起伏；" +
                             "和底的風同一條陣風、晚 1.3 秒（風從海上來，先吹到你再吹到松林）",
                };
            }
            yield return new SoundRecipe
            {
                Id = "sfx_beach_gull", Variants = 8, Render = Gull,
                Method = "遠處的海鳥（8 個，3D、很少響）：海貓那種帶鼻音、像貓的「咪—啊歐」一到三聲（音高先往上再往下掉，鋸齒波的聲源＋1.3、2.6、4.2 kHz 的共振、一點沙啞），遠：高頻收一點、一點點空間",
            };
        }

        static SynthClip Bed()
        {
            int length = Frames(WindLoopSeconds);
            var rng = SynthRandom.For("amb_beach_bed", 0, "bed");
            (double[] farL, double[] farR) = SurfSynth.FarSurf(rng, length);
            double[] gust = Gust();
            double[] windL = WindSynth.Air(SynthRandom.For("amb_beach_bed", 0, "wind_L"), gust, 90.0, 1300.0);
            double[] windR = WindSynth.Air(SynthRandom.For("amb_beach_bed", 0, "wind_R"), gust, 90.0, 1300.0);
            double sf = Synth.Rms(farL), sw = Synth.Rms(windL);
            var left = new double[length];
            var right = new double[length];
            for (int i = 0; i < length; i++)
            {
                left[i] = farL[i] / sf * 1.0 + windL[i] / sw * 0.55;
                right[i] = farR[i] / sf * 1.0 + windR[i] / sw * 0.55;
            }
            return AmbienceKit.FinishStereo(left, right, -24.0);
        }

        static SynthClip Pines(string id)
        {
            double[] gust = Gust();
            double[] x = WindSynth.Pines(SynthRandom.For(id, 0, "pines"), gust, Frames(PineLagSeconds));
            return AmbienceKit.FinishMono(x, -26.0);
        }

        static SynthClip Gull(int variant)
        {
            var rng = SynthRandom.For("sfx_beach_gull", variant, "gull");
            int calls = variant % 3 + 1;
            double f0 = 640.0 + 40.0 * (variant % 4) + rng.Range(-30.0, 30.0);
            double[] x = CreatureSynth.Gull(rng, calls, f0, rng.Range(0.3, 0.7));
            return AmbienceKit.FinishOneShot(x, 0.2, -6.0);
        }
    }
}
