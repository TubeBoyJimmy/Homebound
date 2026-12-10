using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Homebound.Core;
using Homebound.Runtime.Audio;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Settings;

/// <summary>
/// 這個測試組件（Homebound.Tests.PlayMode）的全域設定（沒有命名空間：整個組件的每一個測試都適用）。
/// <para>
/// <b>一個組件只能有一個這種全域的 SetUpFixture。</b>2026-12-09 合併時實測：同一層放兩個（聲音的、設定的各一個），
/// Unity 內附的 NUnit 只執行其中一個，另一個被悄悄略過——結果遊戲設定沒有進測試模式、把音量設回 1、還寫了真正的 settings.json。
/// 所以跑測試前後要做的事都集中在這裡；之後有新的也加在這裡，不要另外再建一個（下面的測試會擋）。
/// </para>
/// <list type="number">
/// <item>遊戲設定的測試模式（<see cref="GameSettings.TestMode"/>）：不讀寫真正的設定檔、不改螢幕解析度和視窗模式、不改音量、不改任何資產。</item>
/// <item>靜音：<see cref="AudioService.SilentForTests"/>（請求照樣記帳、音源照樣在播，實際音量是 0），另外把 AudioListener.volume 設成 0 當保險
/// （這台電腦接著喇叭；沒有視窗的 Unity 也會真的輸出聲音）。跑完 AudioListener.volume 還原；SilentForTests 留著是開的——
/// 最後一個測試的場景在離開 Play Mode 之前還會跑幾幀，這時還原就會出聲；下一次進 Play Mode 時 AudioService 自己會關掉它。</item>
/// <item>她的事（第八批）：開機一律用一套空的資料（<see cref="StoryContent.Override"/>）——現有的測試照第七批的規則跑，
/// 不會因為合併了真的內容（Content/Story）而改變結果；要測這一層的測試自己給假資料，跑完設回空的。</item>
/// </list>
/// VR 的測試組件有它自己的一個（VR/GlobalTestSetupVr.cs）。
/// </summary>
[SetUpFixture]
public sealed class GlobalTestSetup
{
    float _listenerVolume = 1f;

    [OneTimeSetUp]
    public void BeforeAllTests()
    {
        GameSettings.TestMode = true;
        _listenerVolume = AudioListener.volume;
        AudioService.SilentForTests = true;
        AudioListener.volume = 0f;
        StoryContent.Override = StoryCatalog.Empty;
    }

    [OneTimeTearDown]
    public void AfterAllTests()
    {
        // 測試模式關掉之後、離開 Play Mode 之前還有幾幀：約會如果還開著，男主角的身體不要在這時候才開始載（載到一半離開會報一串錯）
        Homebound.Runtime.Protagonist.ProtagonistBody.SuppressPreload = true;
        AudioListener.volume = _listenerVolume;
        GameSettings.PathOverride = null;
        GameSettings.TestMode = false;
        StoryContent.Override = null;
    }
}

namespace Homebound.Tests.PlayMode
{
    /// <summary>看住上面那件事：這個組件只有一個全域的 SetUpFixture，而且它真的執行了。</summary>
    public class GlobalTestSetupGuardTests
    {
        [Test]
        public void ThisAssembly_HasExactlyOneGlobalSetUpFixture_AndItRan()
        {
            string[] fixtures = typeof(GlobalTestSetup).Assembly.GetTypes()
                .Where(t => t.Namespace == null && t.GetCustomAttributes(typeof(SetUpFixtureAttribute), false).Length > 0)
                .Select(t => t.Name).OrderBy(n => n).ToArray();
            Assert.AreEqual(new[] { nameof(GlobalTestSetup) }, fixtures,
                "這個組件只能有一個全域的 SetUpFixture（多的會被悄悄略過）：要在跑測試前後做的事加進 GlobalTestSetup");
            Assert.IsTrue(GameSettings.TestMode, "遊戲設定在測試模式（不碰真正的設定檔、螢幕、音量）");
            Assert.IsTrue(AudioService.SilentForTests, "聲音在測試的靜音狀態");
            Assert.AreEqual(0f, AudioListener.volume, "保險：AudioListener 的音量是 0");
            Assert.AreSame(StoryCatalog.Empty, StoryContent.Override, "她的事：開機用一套空的資料（現有的測試照第七批的規則跑）");
        }
    }
}
