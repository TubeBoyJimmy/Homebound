using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using Homebound.Runtime.Rendering;
using Homebound.Runtime.Settings;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 超解析度的開關（UpscalingSettings）：預設是關；套用再還原之後 URP Asset 的相關欄位和原本一樣；
    /// 可用的方法裡沒有 DLSS 時退到下一個（用注入的假清單模擬）；VR 時不動作；Mobile 那一組不動。
    /// 原生解析度的抗鋸齒（NativeAA，2026-12-09）：比例 1.0、MSAA 關、方法對；只有 FSR 1.0 時套不上去；URP 的 TAA 改鏡頭、還原後資產和鏡頭每個欄位都一樣；VR 不動作。
    /// 照設定套用（ApplySaved，設定選單和開機走的路）：選回「自動」真的會換、這一檔不能用的方法改用自動、進 VR 時把桌面套用過的還原、離開 VR 補回來。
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
            Assert.AreEqual(UpscalingSettings.Stp, UpscalingSettings.ChooseMethod(UpscalingMode.Balanced), "沒有 DLSS 時用 STP（2026-12-09 起排在 FSR2 前面）");
            CollectionAssert.AreEqual(new[] { UpscalingSettings.Stp, UpscalingSettings.Fsr2, UpscalingSettings.Fsr1 }, UpscalingSettings.AvailableMethods(), "照優先順序排");

            UpscalingSettings.AvailableOverride = () => new[] { UpscalingSettings.Fsr1, UpscalingSettings.Fsr2 };
            Assert.AreEqual(UpscalingSettings.Fsr2, UpscalingSettings.ChooseMethod(UpscalingMode.Quality), "也沒有 STP 時用 FSR2");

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

        // ---------------- 原生解析度的抗鋸齒（NativeAA，render-lab 2026-12-09） ----------------

        [Test]
        public void NativeAA_KeepsScaleOne_TurnsMsaaOff_AndUsesTheTemporalMethod()
        {
            Assert.AreEqual(4, (int)UpscalingMode.NativeAA, "新的檔位是 4（原本的數值不改）");
            // 【自動測試】假的可用清單：URP 本來就有的 STP、FSR 1.0、TAA
            UpscalingSettings.AvailableOverride = () => new[] { UpscalingSettings.Stp, UpscalingSettings.Fsr1, UpscalingSettings.Taa };
            Assert.IsTrue(UpscalingSettings.Apply(UpscalingMode.NativeAA));
            Assert.AreEqual(UpscalingMode.NativeAA, UpscalingSettings.Current);
            Assert.AreEqual(UpscalingSettings.Stp, UpscalingSettings.ActiveMethod, "原生抗鋸齒自動選的是 STP（TAA 只有指定才用）");
            StringAssert.Contains("renderScale=1.000", Snapshot(), "原生抗鋸齒：算圖比例維持 1.0");
            StringAssert.Contains("msaa=1", Snapshot(), "時間累積的方法要關掉 MSAA");
            Assert.IsTrue(UpscalingSettings.TemporalActive);
            Assert.AreEqual(1f, UpscalingSettings.RenderScaleFor(UpscalingMode.NativeAA));
        }

        [Test]
        public void NativeAA_PriorityIsDlssStpFsr2_TaaOnlyWhenAskedFor_NeverFsr1()
        {
            UpscalingSettings.AvailableOverride = () => new[] { UpscalingSettings.Fsr1, UpscalingSettings.Taa, UpscalingSettings.Stp, UpscalingSettings.Fsr2, UpscalingSettings.Dlss };
            Assert.AreEqual(UpscalingSettings.Dlss, UpscalingSettings.ChooseMethod(UpscalingMode.NativeAA), "有 DLSS 時用它（DLAA）");
            CollectionAssert.AreEqual(new[] { UpscalingSettings.Dlss, UpscalingSettings.Stp, UpscalingSettings.Fsr2, UpscalingSettings.Taa },
                UpscalingSettings.MethodsFor(UpscalingMode.NativeAA), "原生抗鋸齒可以選的：DLSS → STP → FSR2，TAA 排最後，沒有 FSR 1.0");
            CollectionAssert.AreEqual(new[] { UpscalingSettings.Dlss, UpscalingSettings.Stp, UpscalingSettings.Fsr2, UpscalingSettings.Fsr1 },
                UpscalingSettings.MethodsFor(UpscalingMode.Quality), "放大的檔位：DLSS → STP → FSR2 → FSR 1.0，沒有 TAA（它不能放大）");
            UpscalingSettings.AvailableOverride = () => new[] { UpscalingSettings.Fsr1, UpscalingSettings.Stp, UpscalingSettings.Fsr2 };
            Assert.AreEqual(UpscalingSettings.Stp, UpscalingSettings.ChooseMethod(UpscalingMode.NativeAA), "沒有 DLSS 時用 STP");
            UpscalingSettings.AvailableOverride = () => new[] { UpscalingSettings.Fsr1, UpscalingSettings.Taa };
            Assert.AreEqual("", UpscalingSettings.ChooseMethod(UpscalingMode.NativeAA), "只有 FSR 1.0、TAA 時不會自動選到 TAA");

            string before = Snapshot();
            Assert.IsFalse(UpscalingSettings.Apply(UpscalingMode.NativeAA, UpscalingSettings.Fsr1), "FSR 1.0 在 100% 只有銳化，原生抗鋸齒不能選它");
            Assert.IsFalse(UpscalingSettings.Apply(UpscalingMode.Quality, UpscalingSettings.Taa), "TAA 不能放大，放大的檔位不能選它");
            Assert.AreEqual(before, Snapshot());
        }

        [Test]
        public void NativeAA_OnlyFsr1Available_DoesNotApply()
        {
            string before = Snapshot();
            // 【自動測試】假的可用清單：只有 FSR 1.0
            UpscalingSettings.AvailableOverride = () => new[] { UpscalingSettings.Fsr1 };
            Assert.IsFalse(UpscalingSettings.Apply(UpscalingMode.NativeAA), "只有 FSR 1.0 時原生抗鋸齒套不上去");
            Assert.AreEqual(before, Snapshot(), "套不上去時 URP Asset 不變");
            Assert.AreEqual(UpscalingMode.Off, UpscalingSettings.Current);
            Assert.IsFalse(UpscalingSettings.TemporalActive);
        }

        [UnityTest]
        public IEnumerator NativeAA_WithUrpTaa_SetsTheCamera_AndRestoreLeavesEveryFieldOfAssetAndCameraAsItWas()
        {
            var go = new GameObject("【自動測試】鏡頭");
            try
            {
                Camera camera = go.AddComponent<Camera>();
                UpscalingSettings.PrepareCamera(camera);
                var target = new RenderTexture(64, 64, 24) { name = "【自動測試】" };
                camera.targetTexture = target;
                yield return null;
                string assetBefore = JsonUtility.ToJson(_asset);
                Component cameraData = camera.GetComponent("UniversalAdditionalCameraData");
                Assert.IsNotNull(cameraData);
                string cameraBefore = JsonUtility.ToJson(cameraData) + UpscalingSettings.DescribeCamera(camera);
                StringAssert.Contains("antialiasing=None", UpscalingSettings.DescribeCamera(camera), "遊戲的鏡頭預設沒有後製的抗鋸齒（用 MSAA）");

                // 【自動測試】假的可用清單：STP、TAA
                UpscalingSettings.AvailableOverride = () => new[] { UpscalingSettings.Stp, UpscalingSettings.Taa };
                Assert.IsTrue(UpscalingSettings.Apply(UpscalingMode.NativeAA, UpscalingSettings.Taa), "指定 URP 的 TAA");
                Assert.AreEqual(UpscalingSettings.Taa, UpscalingSettings.ActiveMethod);
                StringAssert.Contains("antialiasing=TemporalAntiAliasing", UpscalingSettings.DescribeCamera(camera), "TAA 是鏡頭上的設定");
                StringAssert.Contains("renderScale=1.000", Snapshot());
                StringAssert.Contains("msaa=1", Snapshot(), "TAA 要關 MSAA");
                yield return null;

                // 換成 STP：鏡頭的 TAA 先還原（STP 由 URP 自己把抗鋸齒換成 TAA，不改鏡頭的設定）
                Assert.IsTrue(UpscalingSettings.Apply(UpscalingMode.NativeAA, UpscalingSettings.Stp));
                StringAssert.Contains("antialiasing=None", UpscalingSettings.DescribeCamera(camera), "換成 STP 時鏡頭還原");
                Assert.IsTrue(UpscalingSettings.Apply(UpscalingMode.NativeAA, UpscalingSettings.Taa));
                yield return null;

                UpscalingSettings.Restore();
                Assert.AreEqual(assetBefore, JsonUtility.ToJson(_asset), "還原之後 URP Asset 的每個欄位都和原本一樣");
                Assert.AreEqual(cameraBefore, JsonUtility.ToJson(cameraData) + UpscalingSettings.DescribeCamera(camera), "還原之後鏡頭的每個欄位都和原本一樣");
                camera.targetTexture = null;
                target.Release();
                Object.Destroy(target);
            }
            finally
            {
                Object.Destroy(go);
            }
        }

        [UnityTest]
        public IEnumerator NativeAA_WithUrpTaa_AlsoCoversACameraThatStartsRenderingLater()
        {
            UpscalingSettings.AvailableOverride = () => new[] { UpscalingSettings.Taa };
            Assert.IsTrue(UpscalingSettings.Apply(UpscalingMode.NativeAA, UpscalingSettings.Taa));
            // 打開 TAA 之後才出現的鏡頭（例如換地點、從 VR 切回來）：開始算圖時補上
            var go = new GameObject("【自動測試】後來的鏡頭");
            var target = new RenderTexture(64, 64, 24) { name = "【自動測試】" };
            try
            {
                Camera camera = go.AddComponent<Camera>();
                UpscalingSettings.PrepareCamera(camera);
                camera.targetTexture = target;
                yield return null;
                yield return null;
                StringAssert.Contains("antialiasing=TemporalAntiAliasing", UpscalingSettings.DescribeCamera(camera));
                UpscalingSettings.Restore();
                StringAssert.Contains("antialiasing=None", UpscalingSettings.DescribeCamera(camera), "還原時後來的鏡頭也還原");
                camera.targetTexture = null;
            }
            finally
            {
                Object.Destroy(go);
                target.Release();
                Object.Destroy(target);
            }
        }

        [Test]
        public void NativeAA_InVr_DoesNothing()
        {
            string before = Snapshot();
            // 【自動測試】假裝 VR 頭盔在跑
            UpscalingSettings.VrActiveOverride = () => true;
            UpscalingSettings.AvailableOverride = () => new[] { UpscalingSettings.Stp, UpscalingSettings.Taa };
            Assert.IsFalse(UpscalingSettings.Apply(UpscalingMode.NativeAA), "VR 時不動作");
            Assert.IsFalse(UpscalingSettings.Apply(UpscalingMode.NativeAA, UpscalingSettings.Taa), "VR 時 TAA 也不動作");
            Assert.AreEqual(before, Snapshot(), "VR 時 URP Asset 不變");
            Assert.AreEqual(UpscalingMode.Off, UpscalingSettings.Current);
        }

        [Test]
        public void AppliedOnDesktop_ThenVrStarts_ApplyingAgainRestoresTheAsset()
        {
            string before = Snapshot();
            UpscalingSettings.AvailableOverride = () => new[] { UpscalingSettings.Stp };
            Assert.IsTrue(UpscalingSettings.Apply(UpscalingMode.NativeAA), "桌面：套上原生抗鋸齒");
            Assert.AreNotEqual(before, Snapshot());
            // 【自動測試】假裝切到 VR：設定在換了鏡頭時會再套用一次，這時要把桌面的改動還原（VR 維持 MSAA）
            UpscalingSettings.VrActiveOverride = () => true;
            Assert.IsFalse(UpscalingSettings.Apply(UpscalingMode.NativeAA), "VR 時套不上去");
            Assert.AreEqual(before, Snapshot(), "而且把桌面時改的還原了");
            Assert.AreEqual(UpscalingMode.Off, UpscalingSettings.Current);
        }

        // ---------------- 照設定套用（設定選單、開機、進出 VR 走的路：ApplySaved，2026-12-09） ----------------

        [Test]
        public void ApplySaved_AutoReallySwitchesBack_AndMethodsThisTierCannotUseFallBackToAuto()
        {
            string before = Snapshot();
            // 【自動測試】假的可用清單：URP 本來就有的 STP、FSR 1.0、TAA
            UpscalingSettings.AvailableOverride = () => new[] { UpscalingSettings.Stp, UpscalingSettings.Fsr1, UpscalingSettings.Taa };

            Assert.IsTrue(UpscalingSettings.ApplySaved(UpscalingMode.Quality, UpscalingSettings.Fsr1), "指定 FSR 1.0");
            Assert.AreEqual(UpscalingSettings.Fsr1, UpscalingSettings.ActiveMethod);
            Assert.IsTrue(UpscalingSettings.ApplySaved(UpscalingMode.Quality, ""), "選回「自動」");
            Assert.AreEqual(UpscalingSettings.Stp, UpscalingSettings.ActiveMethod, "選回「自動」要真的換成自動選的那一個（原本會停在 FSR 1.0）");

            Assert.IsTrue(UpscalingSettings.ApplySaved(UpscalingMode.NativeAA, UpscalingSettings.Fsr1), "原生抗鋸齒不能用 FSR 1.0：改用自動，不是套不上去");
            Assert.AreEqual(UpscalingMode.NativeAA, UpscalingSettings.Current);
            Assert.AreEqual(UpscalingSettings.Stp, UpscalingSettings.ActiveMethod);
            Assert.IsTrue(UpscalingSettings.ApplySaved(UpscalingMode.NativeAA, UpscalingSettings.Taa), "原生抗鋸齒可以指定 TAA");
            Assert.AreEqual(UpscalingSettings.Taa, UpscalingSettings.ActiveMethod);
            Assert.IsTrue(UpscalingSettings.ApplySaved(UpscalingMode.Balanced, UpscalingSettings.Taa), "放大的檔位不能用 TAA：改用自動");
            Assert.AreEqual(UpscalingSettings.Stp, UpscalingSettings.ActiveMethod);
            Assert.IsTrue(UpscalingSettings.ApplySaved(UpscalingMode.Balanced, UpscalingSettings.Dlss), "這台機器沒有的方法：改用自動");
            Assert.AreEqual(UpscalingSettings.Stp, UpscalingSettings.ActiveMethod);

            Assert.AreEqual(UpscalingSettings.Fsr1, UpscalingSettings.ResolveMethod(UpscalingMode.Performance, UpscalingSettings.Fsr1));
            Assert.AreEqual(UpscalingSettings.Stp, UpscalingSettings.ResolveMethod(UpscalingMode.NativeAA, UpscalingSettings.Fsr1));
            Assert.AreEqual("", UpscalingSettings.ResolveMethod(UpscalingMode.Off, UpscalingSettings.Stp), "關的時候沒有方法");

            Assert.IsTrue(UpscalingSettings.ApplySaved(UpscalingMode.Off, UpscalingSettings.Stp), "關：還原");
            Assert.AreEqual(before, Snapshot());
            Assert.AreEqual(UpscalingMode.Off, UpscalingSettings.Current);

            // 開機的頭幾幀：可用的方法還沒列出來
            UpscalingSettings.AvailableOverride = () => new string[0];
            Assert.IsFalse(UpscalingSettings.ApplySaved(UpscalingMode.NativeAA, ""), "還沒有可用的方法：回傳 false，呼叫的人過一會兒再試");
            Assert.AreEqual(before, Snapshot());
        }

        [Test]
        public void ApplySaved_InVr_RestoresWhatTheDesktopApplied_AndComesBackAfterVr()
        {
            string before = Snapshot();
            UpscalingSettings.AvailableOverride = () => new[] { UpscalingSettings.Stp };
            Assert.IsTrue(UpscalingSettings.ApplySaved(UpscalingMode.NativeAA, ""), "桌面：套上原生抗鋸齒");
            Assert.AreNotEqual(before, Snapshot());
            // 【自動測試】假裝切到 VR：同一個檔位、同一個方法再套用一次（原本這裡會當成「已經套好了」而沒有還原）
            UpscalingSettings.VrActiveOverride = () => true;
            Assert.IsFalse(UpscalingSettings.ApplySaved(UpscalingMode.NativeAA, ""), "VR 時不作用");
            Assert.AreEqual(before, Snapshot(), "而且把桌面時改的還原了（VR 維持 MSAA 4×）");
            Assert.AreEqual(UpscalingMode.Off, UpscalingSettings.Current);
            UpscalingSettings.VrActiveOverride = () => false;
            Assert.IsTrue(UpscalingSettings.ApplySaved(UpscalingMode.NativeAA, ""), "回到桌面：補回來");
            Assert.AreEqual(UpscalingMode.NativeAA, UpscalingSettings.Current);
        }

        [Test]
        public void Auto_IsQualityWithDlssWhereDlssExists_AndNativeAAElsewhere()
        {
            string before = Snapshot();
            // 【自動測試】假的可用清單
            UpscalingSettings.AvailableOverride = () => new[] { UpscalingSettings.Fsr1, UpscalingSettings.Stp, UpscalingSettings.Dlss, UpscalingSettings.Taa };
            Assert.IsTrue(UpscalingSettings.TryResolveAuto(out UpscalingMode withDlss));
            Assert.AreEqual(UpscalingMode.Quality, withDlss, "支援 DLSS 的電腦：自動＝品質（2026-12-10 使用者的決定）");
            Assert.AreEqual(UpscalingSettings.Dlss, UpscalingSettings.ChooseMethod(withDlss), "方法照優先順序就是 DLSS");
            CollectionAssert.IsEmpty(UpscalingSettings.MethodsFor(UpscalingMode.Auto), "自動這一檔不能另外指定方法");

            UpscalingSettings.AvailableOverride = () => new[] { UpscalingSettings.Fsr1, UpscalingSettings.Stp, UpscalingSettings.Taa };
            Assert.IsTrue(UpscalingSettings.TryResolveAuto(out UpscalingMode withoutDlss));
            Assert.AreEqual(UpscalingMode.NativeAA, withoutDlss, "不支援 DLSS 的電腦：自動＝原生抗鋸齒");
            Assert.IsTrue(UpscalingSettings.ApplySaved(UpscalingMode.Auto, UpscalingSettings.Fsr1), "自動：存著的方法不管，照優先順序");
            Assert.AreEqual(UpscalingMode.NativeAA, UpscalingSettings.Current, "Current 是實際套用的那一檔，不會是 Auto");
            Assert.AreEqual(UpscalingSettings.Stp, UpscalingSettings.ActiveMethod);
            Assert.IsTrue(UpscalingSettings.ApplySaved(UpscalingMode.Auto, ""), "已經是那一檔、那個方法：不重做");

            // 【自動測試】假裝進 VR：還原、套不上去
            UpscalingSettings.VrActiveOverride = () => true;
            Assert.IsFalse(UpscalingSettings.ApplySaved(UpscalingMode.Auto, ""));
            Assert.AreEqual(before, Snapshot(), "VR：回到 MSAA 4×");
            UpscalingSettings.VrActiveOverride = null;

            // 開機的頭幾幀：清單還是空的
            UpscalingSettings.AvailableOverride = () => new string[0];
            Assert.IsFalse(UpscalingSettings.TryResolveAuto(out _));
            Assert.IsFalse(UpscalingSettings.ApplySaved(UpscalingMode.Auto, ""), "還不知道這台電腦有什麼：回傳 false，過一會兒再試");
            Assert.IsFalse(UpscalingSettings.Apply(UpscalingMode.Auto));
            Assert.AreEqual(before, Snapshot());
        }

        /// <summary>【自動測試】設定的目標：抗鋸齒交給 ApplySaved（和真的引擎目標同一條路），其他的都不動。</summary>
        sealed class UpscalingOnlyTarget : ISettingsTarget
        {
            public void SetMasterVolume(float volume01) { }
            public void SetWindowMode(FullScreenMode mode) { }
            public void SetResolution(int width, int height, FullScreenMode mode, RefreshRate refresh) { }
            public void SetVSync(bool on) { }
            public void SetTargetFrameRate(int framesPerSecond) { }
            public void SetShadowDistance(float meters) { }
            public bool SetUpscaling(UpscalingMode mode, string method) => UpscalingSettings.ApplySaved(mode, method);
            public void SetPostProcessing(Camera camera, bool on) { }
        }

        [UnityTest]
        public IEnumerator SettingsRuntime_WhenVrStartsOrStops_AppliesTheEffectsAgain()
        {
            string before = Snapshot();
            UpscalingSettings.AvailableOverride = () => new[] { UpscalingSettings.Stp };
            SettingsRuntime.TargetOverride = new UpscalingOnlyTarget();
            GameSettings.Reload();
            var host = new GameObject("【自動測試】設定");
            var cameraObject = new GameObject("【自動測試】鏡頭") { tag = "MainCamera" };
            cameraObject.AddComponent<Camera>();
            try
            {
                SettingsRuntime.EnsureOn(host);
                GameSettings.Edit(SettingsCategory.Effects, s =>
                {
                    s.upscalingMode = nameof(UpscalingMode.NativeAA);
                    s.upscalingMethod = "";
                });
                yield return null;
                yield return null;
                Assert.AreEqual(UpscalingMode.NativeAA, UpscalingSettings.Current, "桌面：原生抗鋸齒套上了");
                Assert.AreEqual(nameof(UpscalingMode.Auto), new GameSettings().upscalingMode, "新的設定預設是「自動」");
                Assert.AreNotEqual(before, Snapshot());

                // 【自動測試】假裝頭盔啟動了（鏡頭沒換）：SettingsRuntime 自己要發現、重新套用一次
                UpscalingSettings.VrActiveOverride = () => true;
                yield return null;
                yield return null;
                Assert.AreEqual(UpscalingMode.Off, UpscalingSettings.Current, "進 VR：桌面的抗鋸齒還原");
                Assert.AreEqual(before, Snapshot(), "VR 用的是原本的 MSAA 4×");

                UpscalingSettings.VrActiveOverride = () => false;
                yield return null;
                yield return null;
                Assert.AreEqual(UpscalingMode.NativeAA, UpscalingSettings.Current, "離開 VR：補回來");
            }
            finally
            {
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(cameraObject);
                SettingsRuntime.TargetOverride = null;
                GameSettings.Reload();
            }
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

    /// <summary>
    /// 除錯面板的抗鋸齒／超解析度按鍵（DebugOverlay 的靜態函式，不用開 Boot）：Shift+F7 的順序是 關 → 原生抗鋸齒 → 品質 → 平衡 → 效能 → 關，
    /// 套不上去的檔位跳過；Ctrl+F7 在這一檔可以用的方法裡輪流（原生抗鋸齒不會輪到 FSR 1.0、多一個 TAA；放大的檔位不會輪到 TAA）；面板上顯示檔位和方法。
    /// </summary>
    public class UpscalingDebugKeysTests
    {
        [SetUp]
        public void SetUp()
        {
            if (!UpscalingSettings.PcAssetIsCurrent)
                Assert.Ignore("目前的畫質不是桌面那一組（PC_RPAsset），這些測試只在桌面的設定下跑");
            UpscalingSettings.Restore();
            Homebound.Runtime.DebugTools.DebugOverlay.ForgetUpscalingMethod();
        }

        [TearDown]
        public void TearDown()
        {
            UpscalingSettings.Restore();
            UpscalingSettings.AvailableOverride = null;
            UpscalingSettings.VrActiveOverride = null;
            Homebound.Runtime.DebugTools.DebugOverlay.ForgetUpscalingMethod();
        }

        static UpscalingMode ShiftF7() => Homebound.Runtime.DebugTools.DebugOverlay.CycleUpscaling();
        static string CtrlF7() => Homebound.Runtime.DebugTools.DebugOverlay.CycleUpscalingMethod();

        [Test]
        public void ShiftF7_Order_Off_NativeAA_Quality_Balanced_Performance_Off()
        {
            // 【自動測試】假的可用清單：URP 本來就有的 STP、FSR 1.0、TAA
            UpscalingSettings.AvailableOverride = () => new[] { UpscalingSettings.Stp, UpscalingSettings.Fsr1, UpscalingSettings.Taa };
            var seen = new List<UpscalingMode>();
            for (int i = 0; i < 5; i++) seen.Add(ShiftF7());
            CollectionAssert.AreEqual(new[] { UpscalingMode.NativeAA, UpscalingMode.Quality, UpscalingMode.Balanced, UpscalingMode.Performance, UpscalingMode.Off }, seen);
            Assert.AreEqual("", UpscalingSettings.ActiveMethod);
        }

        [Test]
        public void ShiftF7_SkipsAModeThatCannotApply_AndStaysOffInVr()
        {
            // 【自動測試】只有 FSR 1.0：沒有原生抗鋸齒，直接到品質
            UpscalingSettings.AvailableOverride = () => new[] { UpscalingSettings.Fsr1 };
            Assert.AreEqual(UpscalingMode.Quality, ShiftF7(), "套不上去的原生抗鋸齒跳過");
            Assert.AreEqual(UpscalingSettings.Fsr1, UpscalingSettings.ActiveMethod);
            UpscalingSettings.Restore();
            // 【自動測試】假裝 VR 頭盔在跑：每一檔都套不上去，停在關
            UpscalingSettings.VrActiveOverride = () => true;
            UpscalingSettings.AvailableOverride = () => new[] { UpscalingSettings.Stp };
            Assert.AreEqual(UpscalingMode.Off, ShiftF7(), "VR 時停在關");
        }

        [Test]
        public void CtrlF7_InNativeAA_CyclesTheTemporalMethodsAndTaa_NeverFsr1()
        {
            UpscalingSettings.AvailableOverride = () => new[] { UpscalingSettings.Stp, UpscalingSettings.Fsr1, UpscalingSettings.Taa };
            Assert.AreEqual(UpscalingMode.NativeAA, ShiftF7());
            Assert.AreEqual(UpscalingSettings.Stp, UpscalingSettings.ActiveMethod);
            var seen = new List<string>();
            for (int i = 0; i < 4; i++)
            {
                seen.Add(CtrlF7());
                Assert.AreEqual(seen[seen.Count - 1], UpscalingSettings.ActiveMethod, "開著時馬上換");
            }
            CollectionAssert.AreEqual(new[] { UpscalingSettings.Taa, UpscalingSettings.Stp, UpscalingSettings.Taa, UpscalingSettings.Stp }, seen);
            CollectionAssert.DoesNotContain(seen, UpscalingSettings.Fsr1, "原生抗鋸齒不會輪到 FSR 1.0");
        }

        [Test]
        public void CtrlF7_InQuality_CyclesTheUpscalers_NeverTaa_AndTheChoiceCarriesOver()
        {
            UpscalingSettings.AvailableOverride = () => new[] { UpscalingSettings.Stp, UpscalingSettings.Fsr1, UpscalingSettings.Taa };
            ShiftF7(); // 原生抗鋸齒
            ShiftF7(); // 品質
            Assert.AreEqual(UpscalingMode.Quality, UpscalingSettings.Current);
            Assert.AreEqual(UpscalingSettings.Stp, UpscalingSettings.ActiveMethod);
            Assert.AreEqual(UpscalingSettings.Fsr1, CtrlF7());
            Assert.AreEqual(UpscalingSettings.Stp, CtrlF7());
            Assert.AreEqual(UpscalingSettings.Fsr1, CtrlF7(), "放大的檔位不會輪到 TAA");
            Assert.AreEqual(UpscalingMode.Balanced, ShiftF7());
            Assert.AreEqual(UpscalingSettings.Fsr1, UpscalingSettings.ActiveMethod, "選過的方法下一檔照樣用");
            ShiftF7(); // 效能
            ShiftF7(); // 關
            Assert.AreEqual(UpscalingMode.NativeAA, ShiftF7());
            Assert.AreEqual(UpscalingSettings.Stp, UpscalingSettings.ActiveMethod, "選了 FSR 1.0 之後，原生抗鋸齒照樣用 STP");
        }

        [Test]
        public void Panel_ShowsTheModeAndTheMethod()
        {
            Assert.AreEqual("", Homebound.Runtime.DebugTools.DebugOverlay.UpscalingStatusLine(), "關著、也沒有選過方法時不顯示");
            UpscalingSettings.AvailableOverride = () => new[] { UpscalingSettings.Stp, UpscalingSettings.Taa };
            ShiftF7();
            CtrlF7(); // 換成 TAA
            string line = Homebound.Runtime.DebugTools.DebugOverlay.UpscalingStatusLine();
            StringAssert.Contains("原生抗鋸齒", line);
            StringAssert.Contains("URP 的 TAA", line);
            StringAssert.Contains("算圖比例 1.00", line);
            UpscalingSettings.Restore();
            StringAssert.Contains("關（MSAA 4×；按 Shift+F7 打開時用 URP 的 TAA）", Homebound.Runtime.DebugTools.DebugOverlay.UpscalingStatusLine(), "關著時提示選好的方法");
        }
    }
}
