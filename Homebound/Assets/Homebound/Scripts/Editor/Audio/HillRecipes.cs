using System;
using System.Collections.Generic;

namespace Homebound.Editor.Audio
{
    /// <summary>
    /// 山上的步道（hill_trail）的聲音（聲音第四輪，2026-12-10）：秋天下午的郊山，接近山頂的稜線步道、涼亭、觀景台。地點還在做（沒進這一份副本）：
    /// 聲音先做好，位置相關的部分在遊戲裡照活動點（trail／lookout／pavilion）的位置接（OutingAmbience），地點進來之後要接的常數寫在 audio4.md。
    /// <list type="bullet">
    /// <item>2D：<c>amb_hill_forest</c> 樹林（乾的闊葉被風吹的沙沙、樹冠的呼——、很遠很少的鳥、很輕很稀的秋蟲）；
    /// <c>amb_hill_lookout</c> 觀景台（風大一點：寬頻的風、欄杆的風切；很遠很遠的城市的低鳴）。遊戲裡照離觀景台多遠交叉淡接。</item>
    /// <item>3D：<c>sfx_hill_bird</c>（8 個：鵯、山雀、遠處的烏鴉），從樹上來、很少（遊戲裡平均約 35 秒一聲）。</item>
    /// </list>
    /// </summary>
    public static class HillRecipes
    {
        static int Frames(double seconds) => Synth.Frames(seconds);

        public static IEnumerable<SoundRecipe> Recipes()
        {
            yield return new SoundRecipe
            {
                Id = "amb_hill_forest", Channels = 2, Loop = true, Untracked = true, Render = v => Forest(),
                Method = "樹林（64 秒無縫循環，2D）：秋天乾的闊葉被風吹的沙沙（葉子互相碰的細碎顆粒 1.5–8 kHz，陣風來時一片）＋樹冠的呼——（左右各自）、" +
                         "很遠的鳥（兩三聲、很悶）、很輕很稀的蟋蟀；陣風每 7–15 秒一陣",
            };
            yield return new SoundRecipe
            {
                Id = "amb_hill_lookout", Channels = 2, Loop = true, Untracked = true, Render = v => Lookout(),
                Method = "山頂的觀景台（64 秒無縫循環，2D）：開闊的地方風大一點（寬頻的呼——、陣風時往上）、欄杆的風切（很輕的口哨）、" +
                         "很遠很遠的城市（車流的低鳴 30–900 Hz、很慢的起伏）",
            };
            yield return new SoundRecipe
            {
                Id = "sfx_hill_bird", Variants = 8, Render = Bird,
                Method = "樹林的鳥（8 個，3D、很少響）：0–2 鵯那種響亮的「ピーヨ」（2.5–4 kHz 的口哨、很快的顫動）、3–5 山雀的「ツピー」兩三組、6–7 遠處的烏鴉（沙啞的「嘎」）；都是遠遠的",
            };
        }

        static SynthClip Forest()
        {
            const string id = "amb_hill_forest";
            const double seconds = 64.0;
            int length = Frames(seconds);
            var rng = SynthRandom.For(id, 0, "forest");
            double[] gust = AmbienceKit.Gusts(SynthRandom.For(id, 0, "gust"), length, 0.3, 7.0, 15.0, 2.0, 4.0, 4.0, 7.0, 0.5, 1.0);
            double[] leavesL = WindSynth.Leaves(SynthRandom.For(id, 0, "leaves_L"), gust, 0, 0.8);
            double[] leavesR = WindSynth.Leaves(SynthRandom.For(id, 0, "leaves_R"), gust, Frames(0.6), 0.8);
            double[] airL = WindSynth.Air(SynthRandom.For(id, 0, "air_L"), gust, 140.0, 1000.0, 0, 0.25);
            double[] airR = WindSynth.Air(SynthRandom.For(id, 0, "air_R"), gust, 140.0, 1000.0, Frames(0.4), 0.25);
            // 很遠的鳥：兩三聲（很悶、很小）
            var birds = new double[length];
            foreach ((double at, int kind) in new[] { (11.0, 0), (35.0, 1), (52.0, 0) })
            {
                var r = SynthRandom.For(id, kind, "far_bird_" + at);
                double[] call = kind == 0 ? CreatureSynth.Bulbul(r) : CreatureSynth.Tit(r);
                AmbienceKit.AddLoop(birds, FoleySynth.LowPass(call, 2500.0), Frames(at), 1.0);
            }
            // 很輕很稀的蟋蟀（草叢裡，左右各一隻）
            var crickL = new double[length];
            var crickR = new double[length];
            CreatureSynth.Cricket(crickL, SynthRandom.For(id, 0, "cricket_L"), 3.0, seconds - 4.0, 1.0);
            CreatureSynth.Cricket(crickR, SynthRandom.For(id, 0, "cricket_R"), 20.0, seconds - 22.0, 1.0);
            double sl = Synth.Rms(leavesL), sa = Synth.Rms(airL), sb = Math.Max(1e-12, Synth.Rms(birds)), sc = Math.Max(1e-12, Synth.Rms(crickL));
            var left = new double[length];
            var right = new double[length];
            for (int i = 0; i < length; i++)
            {
                left[i] = leavesL[i] / sl * 0.68 + airL[i] / sa * 0.55 + birds[i] / sb * 0.05 + crickL[i] / sc * 0.012;
                right[i] = leavesR[i] / sl * 0.68 + airR[i] / sa * 0.55 + birds[i] / sb * 0.035 + crickR[i] / sc * 0.012;
            }
            return AmbienceKit.FinishStereo(left, right, -26.0);
        }

        static SynthClip Lookout()
        {
            const string id = "amb_hill_lookout";
            const double seconds = 64.0;
            int length = Frames(seconds);
            double[] gust = AmbienceKit.Gusts(SynthRandom.For(id, 0, "gust"), length, 0.42, 6.0, 12.0, 1.5, 3.0, 3.0, 6.0, 0.6, 1.0);
            double[] airL = WindSynth.Air(SynthRandom.For(id, 0, "air_L"), gust, 60.0, 1800.0);
            double[] airR = WindSynth.Air(SynthRandom.For(id, 0, "air_R"), gust, 60.0, 1800.0, Frames(0.25));
            double[] whistle = WindSynth.Whistle(SynthRandom.For(id, 0, "whistle"), gust, 680.0);
            // 很遠的城市：車流的低鳴（很慢的起伏），左右不相關
            double[] City(string side)
            {
                var r = SynthRandom.For(id, 0, "city_" + side);
                var low = new AmbienceKit.Band(r, 30.0, 250.0, steep: true);
                var mid = new AmbienceKit.Band(r, 150.0, 900.0);
                var slow = new SmoothRandom(r, 0.06);
                return AmbienceKit.LoopSignal(length, Frames(2.0), Frames(0.5), i => (low.Next() + 0.35 * mid.Next()) * (1.0 + 0.2 * slow.Next()));
            }
            double[] cityL = City("L"), cityR = City("R");
            double sa = Synth.Rms(airL), sw = Math.Max(1e-12, Synth.Rms(whistle)), sc = Synth.Rms(cityL);
            var left = new double[length];
            var right = new double[length];
            for (int i = 0; i < length; i++)
            {
                left[i] = airL[i] / sa * 0.9 + whistle[i] / sw * 0.06 + cityL[i] / sc * 0.32;
                right[i] = airR[i] / sa * 0.9 + whistle[i] / sw * 0.04 + cityR[i] / sc * 0.32;
            }
            return AmbienceKit.FinishStereo(left, right, -25.0);
        }

        static SynthClip Bird(int variant)
        {
            var rng = SynthRandom.For("sfx_hill_bird", variant, "bird");
            double[] x = variant < 3 ? CreatureSynth.Bulbul(rng) : variant < 6 ? CreatureSynth.Tit(rng) : CreatureSynth.Crow(rng);
            return AmbienceKit.FinishOneShot(x, 0.15, -6.0);
        }
    }
}
