using NUnit.Framework;
using Homebound.Runtime.Audio;
using Homebound.Runtime.Settings;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 遊戲設定的第五條音量「音樂」（第 2 版的設定）：預設 60、範圍檢查、恢復預設值、舊的設定檔升級、存檔讀回來；
    /// 聲音系統的群組音量照設定（預設值時就是原本調好的混音，照比例放大縮小）。
    /// </summary>
    public class SettingsMusicTests
    {
        [Test]
        public void MusicVolume_DefaultsTo60_IsClamped_AndResetsWithTheAudioPage()
        {
            var s = new GameSettings();
            Assert.AreEqual(60, s.musicVolume);
            Assert.AreEqual(GameSettings.DefaultMusicVolume, GameSettings.DefaultVolume(AudioChannel.Music));
            Assert.AreEqual(0.6f, s.Volume01(AudioChannel.Music), 1e-6f);
            s.musicVolume = 140;
            Assert.IsTrue(s.Validate());
            Assert.AreEqual(100, s.musicVolume);
            s.musicVolume = -5;
            s.Validate();
            Assert.AreEqual(0, s.musicVolume);
            s.SetVolume(AudioChannel.Music, 35);
            Assert.AreEqual(35, s.VolumeOf(AudioChannel.Music));
            s.ResetCategory(SettingsCategory.Audio);
            Assert.AreEqual(60, s.musicVolume, "音效這一頁恢復預設值時，音樂也回到 60");
            s.muted = true;
            Assert.AreEqual(0f, s.Volume01(AudioChannel.Music), "靜音時音樂也是 0");
        }

        [Test]
        public void Version1File_WithoutMusicVolume_UpgradesToVersion2_WithTheDefault()
        {
            Assert.AreEqual(2, GameSettings.CurrentVersion);
            GameSettings old = GameSettings.FromJson("{\"version\":1,\"masterVolume\":70,\"ambienceVolume\":50}", out string problem);
            Assert.IsNull(problem);
            Assert.AreEqual(2, old.version, "升級成第 2 版");
            Assert.AreEqual(60, old.musicVolume, "第 1 版的檔沒有音樂的音量：用預設值");
            Assert.AreEqual(70, old.masterVolume, "其他欄位照用");
            Assert.AreEqual(50, old.ambienceVolume);
            GameSettings v0 = GameSettings.FromJson("{\"masterVolume\":30}", out _);
            Assert.AreEqual(2, v0.version, "第 0 版（沒有版本號）也一路升上來");
            Assert.AreEqual(60, v0.musicVolume);
            GameSettings kept = GameSettings.FromJson("{\"version\":2,\"musicVolume\":25}", out _);
            Assert.AreEqual(25, kept.musicVolume, "第 2 版的檔照用存的值");
            GameSettings roundTrip = GameSettings.FromJson(kept.ToJson(), out _);
            Assert.AreEqual(25, roundTrip.musicVolume, "存了再讀回來還在");
            GameSettings future = GameSettings.FromJson("{\"version\":9,\"masterVolume\":10}", out _);
            Assert.AreEqual(60, future.musicVolume, "比遊戲新、又沒有這個欄位的檔：用預設值");
        }

        [Test]
        public void AudioGroups_FollowTheSettings_DefaultsAreTheTunedMix_ScaledProportionally()
        {
            var s = new GameSettings();
            Assert.AreEqual(AudioService.DefaultAmbienceVolume, AudioService.GroupGainFromSettings(SoundGroup.Ambience, s), 1e-6f);
            Assert.AreEqual(AudioService.DefaultEffectsVolume, AudioService.GroupGainFromSettings(SoundGroup.Effects, s), 1e-6f);
            Assert.AreEqual(AudioService.DefaultInterfaceVolume, AudioService.GroupGainFromSettings(SoundGroup.Interface, s), 1e-6f);
            Assert.AreEqual(AudioService.DefaultMusicVolume, AudioService.GroupGainFromSettings(SoundGroup.Music, s), 1e-6f);
            s.musicVolume = 30;
            Assert.AreEqual(AudioService.DefaultMusicVolume * 0.5f, AudioService.GroupGainFromSettings(SoundGroup.Music, s), 1e-6f, "60 → 30：音樂的群組減半");
            s.ambienceVolume = 100;
            Assert.AreEqual(AudioService.DefaultAmbienceVolume * 1.25f, AudioService.GroupGainFromSettings(SoundGroup.Ambience, s), 1e-6f, "80 → 100：×1.25");
            s.muted = true;
            foreach (SoundGroup g in new[] { SoundGroup.Ambience, SoundGroup.Effects, SoundGroup.Interface, SoundGroup.Music })
                Assert.AreEqual(0f, AudioService.GroupGainFromSettings(g, s), $"靜音：{g} 是 0");
            Assert.LessOrEqual(AudioService.DefaultMusicVolume, AudioService.DefaultAmbienceVolume, "音樂是襯底：群組的預設不比環境聲大");
        }
    }
}
