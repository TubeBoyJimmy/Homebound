using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using Homebound.Runtime.Rendering;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 超解析度的開關（UpscalingSettings）：預設是關；套用再還原之後 URP Asset 的相關欄位和原本一樣；
    /// 可用的方法裡沒有 DLSS 時退到下一個（用注入的假清單模擬）；VR 時不動作；Mobile 那一組不動。
    /// </summary>
    public class UpscalingSettingsTests
    {
        RenderPipelineAsset _asset;

        [SetUp]
        public void SetUp()
        {
            _asset = GraphicsSettings.currentRenderPipeline;
            if (!UpscalingSettings.PcAssetIsCurrent)
                Assert.Ignore("目前的畫質不是桌面那一組（PC_RPAsset），這些測試只在桌面的設定下跑");
        }

        [TearDown]
        public void TearDown()
        {
            UpscalingSettings.Restore();
            UpscalingSettings.AvailableOverride = null;
            UpscalingSettings.VrActiveOverride = null;
        }

        /// <summary>URP Asset 上和放大有關的欄位（比對用；測試的組件沒有引用 URP，由 UpscalingSettings 讀）。</summary>
        string Snapshot() => UpscalingSettings.Describe(_asset);

        [Test]
        public void Default_IsOff_AndTheAssetIsAtNativeResolutionWithMsaa()
        {
            Assert.AreEqual(UpscalingMode.Off, UpscalingSettings.Current, "沒有呼叫 Apply 的時候是關");
            Assert.AreEqual("", UpscalingSettings.ActiveMethod);
            StringAssert.Contains("renderScale=1.000", Snapshot(), "預設是原生解析度");
            StringAssert.Contains("msaa=4", Snapshot(), "預設是 MSAA 4×（現在的設定）");
        }

        [UnityTest]
        public IEnumerator ApplyEveryModeThenRestore_LeavesEveryRelatedFieldAsItWas()
        {
            string before = Snapshot();
            // 【自動測試】假的可用清單：只有 URP 本來就有的兩個（不靠 DLSS／FSR2 的模組）
            UpscalingSettings.AvailableOverride = () => new[] { UpscalingSettings.Stp, UpscalingSettings.Fsr1 };
            foreach (UpscalingMode mode in new[] { UpscalingMode.Quality, UpscalingMode.Balanced, UpscalingMode.Performance })
            {
                Assert.IsTrue(UpscalingSettings.Apply(mode), mode.ToString());
                Assert.AreEqual(mode, UpscalingSettings.Current);
                Assert.AreEqual(UpscalingSettings.Stp, UpscalingSettings.ActiveMethod);
                StringAssert.Contains($"renderScale={UpscalingSettings.RenderScaleFor(mode):F3}", Snapshot(), "算圖比例");
                StringAssert.Contains("msaa=1", Snapshot(), "時間累積的方法要關掉 MSAA");
                yield return null;
            }
            Assert.IsTrue(UpscalingSettings.Apply(UpscalingMode.Performance, UpscalingSettings.Fsr1), "指定 FSR 1.0");
            StringAssert.Contains("msaa=4", Snapshot(), "FSR 1.0（只在空間上放大）不用關 MSAA");
            UpscalingSettings.Restore();
            Assert.AreEqual(before, Snapshot(), "還原之後每個欄位都和原本一樣");
            Assert.AreEqual(UpscalingMode.Off, UpscalingSettings.Current);
            Assert.IsTrue(UpscalingSettings.Apply(UpscalingMode.Off), "Off 等於還原");
            Assert.AreEqual(before, Snapshot());
        }

        [Test]
        public void WithoutDlss_FallsBackInPriorityOrder()
        {
            // 【自動測試】假的可用清單：模擬不支援 DLSS 的顯示卡
            UpscalingSettings.AvailableOverride = () => new[] { UpscalingSettings.Fsr1, UpscalingSettings.Stp, UpscalingSettings.Fsr2 };
            Assert.AreEqual(UpscalingSettings.Fsr2, UpscalingSettings.ChooseMethod(UpscalingMode.Balanced), "沒有 DLSS 時用 FSR2");
            CollectionAssert.AreEqual(new[] { UpscalingSettings.Fsr2, UpscalingSettings.Stp, UpscalingSettings.Fsr1 }, UpscalingSettings.AvailableMethods(), "照優先順序排");

            UpscalingSettings.AvailableOverride = () => new[] { UpscalingSettings.Fsr1, UpscalingSettings.Stp };
            Assert.AreEqual(UpscalingSettings.Stp, UpscalingSettings.ChooseMethod(UpscalingMode.Quality), "也沒有 FSR2 時用 STP");

            UpscalingSettings.AvailableOverride = () => new[] { UpscalingSettings.Fsr1 };
            Assert.AreEqual(UpscalingSettings.Fsr1, UpscalingSettings.ChooseMethod(UpscalingMode.Quality), "只剩 FSR 1.0");

            string before = Snapshot();
            UpscalingSettings.AvailableOverride = () => new string[0];
            Assert.IsFalse(UpscalingSettings.Apply(UpscalingMode.Quality), "一個都沒有時不動作");
            Assert.AreEqual(before, Snapshot());
            Assert.AreEqual(UpscalingMode.Off, UpscalingSettings.Current);
        }

        [Test]
        public void InVr_DoesNothing()
        {
            string before = Snapshot();
            // 【自動測試】假裝 VR 頭盔在跑
            UpscalingSettings.VrActiveOverride = () => true;
            UpscalingSettings.AvailableOverride = () => new[] { UpscalingSettings.Stp };
            Assert.IsFalse(UpscalingSettings.Apply(UpscalingMode.Performance), "VR 時不動作");
            Assert.AreEqual(before, Snapshot(), "VR 時 URP Asset 不變");
            Assert.AreEqual(UpscalingMode.Off, UpscalingSettings.Current);
        }

        [Test]
        public void OnlyThePcAssetIsEverTouched()
        {
            var before = new Dictionary<RenderPipelineAsset, string>();
            var mobile = LocationTestUtil.LoadAsset<RenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
            Assert.IsNotNull(mobile, "找不到 Mobile_RPAsset（VR／低畫質用的那一組）");
            before[mobile] = UpscalingSettings.Describe(mobile);
            for (int level = 0; level < QualitySettings.count; level++)
            {
                RenderPipelineAsset a = QualitySettings.GetRenderPipelineAssetAt(level);
                if (a != null && a.name != UpscalingSettings.PcAssetName && UpscalingSettings.Describe(a) != "")
                    before[a] = UpscalingSettings.Describe(a);
            }
            UpscalingSettings.AvailableOverride = () => new[] { UpscalingSettings.Stp };
            Assert.IsTrue(UpscalingSettings.Apply(UpscalingMode.Balanced));
            foreach (var kv in before)
                Assert.AreEqual(kv.Value, UpscalingSettings.Describe(kv.Key), kv.Key.name + " 不能被改");
        }
    }
}
