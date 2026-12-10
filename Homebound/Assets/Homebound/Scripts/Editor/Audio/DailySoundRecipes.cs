using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Homebound.Editor.Audio
{
    /// <summary>
    /// 日常的兩個聲音（第八批 W4-A daily）：雨聲（循環）、販賣機掉罐子的聲音。用和 <see cref="SoundRecipes"/> 一樣的合成做法
    /// （<see cref="Synth"/>、<see cref="FoleySynth"/>：固定種子，重跑逐位元組相同），不改現有聲音的配方。
    /// <para>
    /// 檔案放在 <see cref="Folder"/>（Resources 底下，Runtime 用 <c>Resources.Load</c> 讀：雨聲由 Commute/DailyRain 播、掉罐子由 CommuteLoop.Daily 播）。
    /// 這兩個聲音<b>還沒有接進聲音表</b>（Sounds.cs、SoundBank.asset 是這一批別人在改的「聲音的核心」）：音量照聲音服務的群組、換地點時淡出、測試時不出聲，
    /// 都由播放的那一邊照聲音服務的值算。合併之後要接進聲音表的話，把這兩個配方搬進 SoundRecipes、id 加進 Sounds 就好。
    /// </para>
    /// 選單：Homebound → 聲音 → 產生日常的聲音（雨、販賣機）；命令列：<c>-executeMethod Homebound.Editor.Audio.DailySoundRecipes.Build</c>。
    /// </summary>
    public static class DailySoundRecipes
    {
        public const string Folder = "Assets/Homebound/Audio/Daily/Resources/DailySounds";
        public const string RainFile = "rain_loop";
        public const string CanFile = "can_drop";
        /// <summary>雨聲的循環長度（秒）：雜訊的底加上一顆一顆的雨滴，8 秒聽不出重複。</summary>
        public const double RainSeconds = 8.0;
        const double CrossfadeSeconds = 0.6;

        [MenuItem("Homebound/聲音/產生日常的聲音（雨、販賣機）")]
        static void BuildFromMenu() => Debug.Log("[聲音] " + Build());

        /// <summary>算出兩個檔、寫進 <see cref="Folder"/>、設定匯入方式。回傳一段摘要。</summary>
        public static string Build()
        {
            EnsureFolder(Folder);
            string root = Path.GetDirectoryName(Application.dataPath);
            int written = 0;
            foreach ((string name, double[] samples) in new[] { (RainFile, RainLoop()), (CanFile, CanDrop()) })
            {
                byte[] bytes = WavFile.Encode(Synth.ToPcm16(samples), 1, Synth.SampleRate);
                string full = Path.Combine(root, Folder, name + ".wav");
                if (File.Exists(full) && File.ReadAllBytes(full).SequenceEqual(bytes)) continue;
                File.WriteAllBytes(full, bytes);
                written++;
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            SetImport(Folder + "/" + RainFile + ".wav", AudioClipLoadType.CompressedInMemory);
            SetImport(Folder + "/" + CanFile + ".wav", AudioClipLoadType.DecompressOnLoad);
            return $"日常的聲音：寫了 {written} 個檔（{Folder}）。";
        }

        /// <summary>
        /// 雨聲（單聲道、8 秒循環）：① 粉紅雜訊經過 400 Hz 高通、6 kHz 低通（整片的雨聲），慢慢起伏一點；② 一顆一顆的雨滴（PhISEM 的小顆粒，
        /// 每秒約 350 顆、2 毫秒，共振在 1.8、3.2、5 kHz：打在屋頂、柏油上的「噠噠」）。雜訊用 LoopLayer 無縫接起來。最大 −8 dBFS。
        /// </summary>
        public static double[] RainLoop()
        {
            int length = Synth.Frames(RainSeconds);
            int crossfade = Synth.Frames(CrossfadeSeconds);
            SynthRandom rng = SynthRandom.For("daily_rain", 0, "hiss");
            var pink = new PinkNoise(rng);
            Biquad hp = Biquad.HighPass(400.0, 0.707), lp = Biquad.LowPass(6000.0, 0.707);
            double slow = 0.0;
            double[] hiss = Synth.LoopLayer(length, crossfade, Synth.Frames(0.5), () =>
            {
                slow += (rng.Bipolar() * 0.02 - slow * 0.0005);
                return lp.Process(hp.Process(pink.Next())) * (0.85 + 0.15 * Math.Tanh(slow * 20.0));
            });

            SynthRandom dropsRng = SynthRandom.For("daily_rain", 0, "drops");
            double[] drops = FoleySynth.Grains(dropsRng, RainSeconds + CrossfadeSeconds, t => 350.0, t => 1.0, 0.002,
                new[] { (1800.0, 4.0, 0.9), (3200.0, 5.0, 0.7), (5000.0, 6.0, 0.4) }, 9000.0);
            // 雨滴也接成環：多出來的尾巴疊回開頭（等功率淡接）
            var loopDrops = new double[length];
            for (int i = 0; i < length; i++)
            {
                if (i < crossfade)
                {
                    double t = (i + 0.5) / crossfade;
                    loopDrops[i] = drops[i] * Math.Sin(0.5 * Math.PI * t) + drops[length + i] * Math.Cos(0.5 * Math.PI * t);
                }
                else loopDrops[i] = drops[i];
            }

            hiss = Synth.ScaleRms(hiss, 0.12);
            loopDrops = Synth.ScaleRms(loopDrops, 0.05);
            var mix = new double[length];
            for (int i = 0; i < length; i++) mix[i] = hiss[i] + loopDrops[i];
            Synth.RemoveMean(mix, 1);
            Synth.NormalizePeak(mix, -8.0);
            return mix;
        }

        /// <summary>
        /// 販賣機掉罐子（單聲道、0.7 秒）：罐子掉到取物口的鐵板上——「咚」一聲低的悶響（機器的箱體）、緊接著罐子的金屬聲（幾個不和諧的泛音、很快衰減），
        /// 再滾一下、輕輕撞一次。最大 −6 dBFS。
        /// </summary>
        public static double[] CanDrop()
        {
            const double seconds = 0.7;
            int n = Synth.Frames(seconds);
            var result = new double[n];
            SynthRandom rng = SynthRandom.For("daily_can_drop", 0, "hit");
            double[] thud = FoleySynth.Hit(rng, 0.35, 0.002, new[] { (95.0, 1.0, 0.09), (160.0, 0.6, 0.06), (240.0, 0.3, 0.04) }, 0.15);
            double[] clank = FoleySynth.Hit(rng, 0.45, 0.001, new[] { (1180.0, 0.7, 0.05), (2630.0, 0.5, 0.035), (4170.0, 0.35, 0.02), (5560.0, 0.2, 0.015) });
            double[] roll = FoleySynth.Burst(rng, 0.25, 0.01, 0.08, 1500.0, 6000.0);
            double[] tap = FoleySynth.Hit(rng, 0.25, 0.001, new[] { (1250.0, 0.5, 0.03), (2900.0, 0.3, 0.02) });
            Synth.Add(result, FoleySynth.Unit(thud), 0, 0.8);
            Synth.Add(result, FoleySynth.Unit(clank), Synth.Frames(0.004), 0.55);
            Synth.Add(result, FoleySynth.Unit(roll), Synth.Frames(0.09), 0.12);
            Synth.Add(result, FoleySynth.Unit(tap), Synth.Frames(0.31), 0.22);
            Synth.FadeOut(result, 1, Synth.Frames(0.05));
            Synth.NormalizePeak(result, -6.0);
            return result;
        }

        static void SetImport(string path, AudioClipLoadType loadType)
        {
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null) return;
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            if (settings.loadType == loadType && importer.forceToMono) return;
            settings.loadType = loadType;
            settings.compressionFormat = loadType == AudioClipLoadType.CompressedInMemory ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
            settings.quality = 0.8f;
            importer.defaultSampleSettings = settings;
            importer.forceToMono = true;
            importer.SaveAndReimport();
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
