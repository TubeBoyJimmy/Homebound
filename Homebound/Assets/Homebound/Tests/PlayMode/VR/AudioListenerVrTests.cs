using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Runtime;
using Homebound.Runtime.Audio;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Passengers;
using Homebound.VR;

namespace Homebound.Tests.VR
{
    /// <summary>
    /// 只有一個在聽的 AudioListener（M5 第七批）：桌面 ⇄ VR 切換（F12）的前後、包括切換的那一幀，啟用中的 AudioListener 永遠剛好一個，
    /// 而且在現在的玩家的鏡頭上。現況（GameRoot、VrPlayerRig 各自在鏡頭上加一個，切換時刪掉舊的玩家）已經是對的：
    /// 舊的玩家 Destroy 之後，它的 AudioListener 在同一幀就是停用的（實測），所以沒有改 GameRoot、VrPlayerRig；這個測試看住它。
    /// 都用假的 XR（不會開 SteamVR）；測試期間是靜音的。
    /// </summary>
    public class AudioListenerVrTests
    {
        [TearDown]
        public void TearDown()
        {
            VrBootstrap.SessionOverride = null;
            PassengerCrowd.DensityOverride = null;
        }

        static AudioListener[] EnabledListeners()
        {
            return Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude).Where(l => l.enabled && l.isActiveAndEnabled).ToArray();
        }

        static void AssertOneListenerOn(GameRoot root, string when, AudioListener previous = null)
        {
            AudioListener[] enabled = EnabledListeners();
            Assert.AreEqual(1, enabled.Length, $"{when}：啟用中的 AudioListener 有 {enabled.Length} 個（{string.Join("、", enabled.Select(l => l.transform.root.name + "/" + l.name))}）");
            Assert.AreSame(root.Rig.Camera.gameObject, enabled[0].gameObject, $"{when}：在現在的玩家的鏡頭上");
            // 舊的玩家在這一幀結束才真的刪掉（Destroy 是延後的）：直接看它本身。2026-12-09 實測（Unity 6000.6）：
            // Destroy 之後它的 enabled 馬上變成 false（GameObject 還是 active），所以現在的程式不用另外停用它
            if (previous != null && previous != enabled[0])
                Assert.IsFalse(previous.enabled && previous.isActiveAndEnabled, $"{when}：舊的玩家的 AudioListener 已經停用（它要到這一幀結束才會刪掉）");
        }

        static AudioListener ListenerOf(GameRoot root) => root.Rig.Camera.GetComponent<AudioListener>();

        [UnityTest]
        public IEnumerator Boot_ToggleToVrAndBack_ExactlyOneListener_EvenOnTheFrameOfTheSwitch()
        {
            var session = new FakeXrSession();
            VrBootstrap.SessionOverride = () => session;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.FindIncludingInactive(CharacterIds.Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            GameRoot root = VrTestUtil.Root();
            Assert.IsTrue(AudioService.SilentForTests, "測試期間是靜音的");
            Assert.IsNotNull(root.Audio, "GameRoot 建好了聲音");
            Assert.IsFalse(root.IsVr);
            AssertOneListenerOn(root, "開機（桌面）");

            AudioListener desktop = ListenerOf(root);
            Assert.IsTrue(root.TryTogglePlayerMode(out string why), why);
            Assert.IsTrue(root.IsVr);
            AssertOneListenerOn(root, "切到 VR 的那一幀（桌面的玩家還沒真的刪掉）", desktop);
            yield return null;
            AssertOneListenerOn(root, "切到 VR 之後");

            AudioListener vr = ListenerOf(root);
            Assert.IsTrue(root.TryTogglePlayerMode(out why), why);
            Assert.IsFalse(root.IsVr);
            AssertOneListenerOn(root, "切回桌面的那一幀", vr);
            yield return null;
            AssertOneListenerOn(root, "切回桌面之後");
            Assert.AreEqual(1, session.StopCalls, "XR 關掉了");
            VrTestUtil.AssertXrNotStarted("切回桌面之後");
        }

        [UnityTest]
        public IEnumerator VrScene_StartsWithOneListener_AndKeepsOneAfterSwitchingToDesktop()
        {
            var session = new FakeXrSession();
            yield return VrTestUtil.LoadVrScene(session);
            GameRoot root = VrTestUtil.Root();
            Assert.IsTrue(root.IsVr);
            AssertOneListenerOn(root, "VR 場景開機");
            AudioListener vr = ListenerOf(root);
            Assert.IsTrue(root.TryTogglePlayerMode(out string why), why);
            AssertOneListenerOn(root, "切到桌面的那一幀", vr);
            yield return null;
            AssertOneListenerOn(root, "切到桌面之後");
            VrTestUtil.AssertXrNotStarted("切回桌面之後");
        }
    }
}
