using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Homebound.Runtime.Audio;
using Homebound.Runtime.Settings;

/// <summary>
/// VR 的測試組件（Homebound.Tests.VR）的全域設定：和桌面 PlayMode 組件的 GlobalTestSetup 做一樣的事
/// （遊戲設定的測試模式＋靜音）。假的 XR 只有這個組件引用得到，所以要有自己的一個。
/// <b>一個組件只能有一個全域的 SetUpFixture</b>（多的會被悄悄略過，見 GlobalTestSetup 的說明）：新的事加在這裡。
/// VR 場景開機時也會讀遊戲設定、建立聲音系統：沒有這個的話會讀真正的設定檔、改音量、從喇叭出聲。
/// </summary>
[SetUpFixture]
public sealed class GlobalTestSetupVr
{
    float _listenerVolume = 1f;

    [OneTimeSetUp]
    public void BeforeAllTests()
    {
        GameSettings.TestMode = true;
        _listenerVolume = AudioListener.volume;
        AudioService.SilentForTests = true;
        AudioListener.volume = 0f;
    }

    [OneTimeTearDown]
    public void AfterAllTests()
    {
        AudioListener.volume = _listenerVolume;
        GameSettings.PathOverride = null;
        GameSettings.TestMode = false;
    }
}

namespace Homebound.Tests.VR
{
    /// <summary>看住上面那件事：這個組件只有一個全域的 SetUpFixture，而且它真的執行了。</summary>
    public class GlobalTestSetupVrGuardTests
    {
        [Test]
        public void ThisAssembly_HasExactlyOneGlobalSetUpFixture_AndItRan()
        {
            string[] fixtures = typeof(GlobalTestSetupVr).Assembly.GetTypes()
                .Where(t => t.Namespace == null && t.GetCustomAttributes(typeof(SetUpFixtureAttribute), false).Length > 0)
                .Select(t => t.Name).OrderBy(n => n).ToArray();
            Assert.AreEqual(new[] { nameof(GlobalTestSetupVr) }, fixtures,
                "這個組件只能有一個全域的 SetUpFixture（多的會被悄悄略過）：要在跑測試前後做的事加進 GlobalTestSetupVr");
            Assert.IsTrue(GameSettings.TestMode, "遊戲設定在測試模式（不碰真正的設定檔、螢幕、音量）");
            Assert.IsTrue(AudioService.SilentForTests, "聲音在測試的靜音狀態");
            Assert.AreEqual(0f, AudioListener.volume, "保險：AudioListener 的音量是 0");
        }
    }
}
