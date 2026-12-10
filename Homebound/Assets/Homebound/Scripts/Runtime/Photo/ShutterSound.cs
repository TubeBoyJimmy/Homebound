using UnityEngine;
using Homebound.Runtime.Audio;

namespace Homebound.Runtime.Photo
{
    /// <summary>
    /// 手機的快門聲（程式合成，不用另外的聲音檔；第八批 W3-C）：兩下短的「喀、嚓」——快門打開的細碎聲、0.07 秒後關上時比較厚的一聲，
    /// 共約 0.2 秒。音量照遊戲設定的「音效」那一組（<see cref="AudioService.GroupVolume"/>），總音量照 AudioListener；
    /// 自動測試靜音時不出聲（<see cref="AudioService.Muted"/>）。聲音表（SoundBank）是共用的檔案，這裡不加進去。
    /// </summary>
    public static class ShutterSound
    {
        public const int SampleRate = 44100;
        public const float LengthSeconds = 0.22f;
        static AudioClip s_clip;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_clip = null;
        }

        public static AudioClip Clip => s_clip != null ? s_clip : s_clip = Build();

        /// <summary>合成快門聲（固定的亂數種子，每次都一樣）。</summary>
        public static float[] Synthesize()
        {
            int count = Mathf.CeilToInt(LengthSeconds * SampleRate);
            var samples = new float[count];
            var random = new System.Random(20261210);
            float previousNoise = 0f;
            float peak = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                // 白噪音的差分：高頻多一點，聽起來比較「細」
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                float crisp = noise - previousNoise * 0.85f;
                previousNoise = noise;
                float v = 0f;
                // 第一下：快門打開（細碎、很短）
                v += crisp * 0.55f * Mathf.Exp(-t / 0.0035f);
                v += Mathf.Sin(2f * Mathf.PI * 2600f * t) * 0.25f * Mathf.Exp(-t / 0.006f);
                // 第二下：關上（比較厚、帶一點低頻）
                float t2 = t - 0.072f;
                if (t2 >= 0f)
                {
                    v += crisp * 0.6f * Mathf.Exp(-t2 / 0.006f);
                    v += Mathf.Sin(2f * Mathf.PI * 170f * t2) * 0.45f * Mathf.Exp(-t2 / 0.022f);
                    v += Mathf.Sin(2f * Mathf.PI * 1750f * t2) * 0.2f * Mathf.Exp(-t2 / 0.009f);
                }
                // 頭尾淡入淡出，不會有爆音
                float fade = Mathf.Clamp01(i / 22f) * Mathf.Clamp01((count - 1 - i) / 220f);
                samples[i] = v * fade;
                peak = Mathf.Max(peak, Mathf.Abs(samples[i]));
            }
            if (peak > 1e-4f)
                for (int i = 0; i < count; i++) samples[i] *= 0.8f / peak;
            return samples;
        }

        static AudioClip Build()
        {
            float[] samples = Synthesize();
            AudioClip clip = AudioClip.Create("拍照：快門", samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            clip.hideFlags = HideFlags.DontSave;
            return clip;
        }

        /// <summary>
        /// 播一次（2D）。遊戲的音源都在聲音服務的池裡（開機時一次建好，測試會數）：拍照模式不常駐自己的 AudioSource，
        /// 真的要出聲時才建一個暫時的、播完就刪；靜音（自動測試）時什麼都不建，聲音也不合成。
        /// </summary>
        public static void Play()
        {
            AudioService audio = AudioService.Current;
            if (audio != null && audio.Muted) return;
            float volume = audio != null ? audio.GroupVolume(SoundGroup.Effects) : AudioService.DefaultEffectsVolume;
            var go = new GameObject("拍照：快門聲（播完就刪）") { hideFlags = HideFlags.DontSave };
            AudioSource source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.PlayOneShot(Clip, Mathf.Clamp01(volume * 0.9f));
            Object.Destroy(go, LengthSeconds + 0.3f);
        }
    }
}
