#if URP_SCREEN_SPACE_REFLECTION && SURFACE_CACHE
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Homebound.Runtime.Rendering;
using Homebound.Runtime.Rendering.Lab;
using Homebound.Runtime.Settings;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 【畫面實驗室（render-lab 分支專用）】反射、間接光的開關（RenderLabKeys）：預設全關、Feature 是關的；打開再全部還原後 Feature 回到關；
    /// VR 時開不了（寫原因）；間接光打開時只有「有 Meta pass、不透明」的 Renderer 參加，還原後 Rendering Layer 回到原本的值。
    /// 角色收間接光（第二輪）：設定選單有「角色收間接光（預覽）」、存得住；Shift+PageDown 依序切強度，狀態那一行看得到；只有間接光開著時才把強度交給著色器。
    /// </summary>
    public class RenderLabKeysTests
    {
        string _settingsPath;

        [SetUp]
        public void SetUp()
        {
            if (!UpscalingSettings.PcAssetIsCurrent)
                Assert.Ignore("目前的畫質不是桌面那一組（PC_RPAsset），這些測試只在桌面的設定下跑");
            RenderLabKeys.RestoreAll();
            RenderLabKeys.WantReflections = RenderLabKeys.WantIndirect = false;
            RenderLabKeys.CharacterGiStrength = RenderLabKeys.DefaultCharacterGiStrength;
        }

        [TearDown]
        public void TearDown()
        {
            RenderLabKeys.WantReflections = RenderLabKeys.WantIndirect = false;
            RenderLabKeys.VrActiveOverride = null;
            RenderLabKeys.CharacterGiStrength = RenderLabKeys.DefaultCharacterGiStrength;
            RenderLabKeys.RestoreAll();
            if (_settingsPath != null)
            {
                GameSettings.PathOverride = null;
                if (File.Exists(_settingsPath)) File.Delete(_settingsPath);
                _settingsPath = null;
            }
        }

        [Test]
        public void Default_EverythingIsOff_AndTheFeaturesOnPcRendererAreInactive()
        {
            Assert.IsFalse(RenderLabKeys.WantReflections);
            Assert.IsFalse(RenderLabKeys.WantIndirect);
            Assert.IsFalse(RenderLabKeys.ReflectionsOn);
            Assert.IsFalse(RenderLabKeys.IndirectOn);
            Assert.AreEqual(false, RenderLabKeys.FeatureActive(RenderLabKeys.ReflectionFeatureType), "PC_Renderer 上有反射的 Feature，預設關（m_Active: 0）");
            Assert.AreEqual(false, RenderLabKeys.FeatureActive(RenderLabKeys.IndirectFeatureType), "PC_Renderer 上有間接光的 Feature，預設關（m_Active: 0）");
        }

        [UnityTest]
        public IEnumerator TurningOn_SetsTheFeature_AndRestoreAll_PutsItBackOff()
        {
            RenderLabKeys.WantReflections = true;
            RenderLabKeys.Apply();
            Assert.IsTrue(RenderLabKeys.ReflectionsOn);
            Assert.AreEqual(true, RenderLabKeys.FeatureActive(RenderLabKeys.ReflectionFeatureType));
            StringAssert.Contains("反射：開", RenderLabKeys.StatusLine());
            yield return null;
            RenderLabKeys.WantIndirect = true;
            RenderLabKeys.Apply();
            Assert.IsTrue(RenderLabKeys.IndirectOn);
            Assert.AreEqual(true, RenderLabKeys.FeatureActive(RenderLabKeys.IndirectFeatureType));
            yield return null;
            RenderLabKeys.WantReflections = RenderLabKeys.WantIndirect = false;
            RenderLabKeys.Apply();
            Assert.AreEqual(false, RenderLabKeys.FeatureActive(RenderLabKeys.ReflectionFeatureType), "都關了：Feature 回到關（資產不會留在開著）");
            Assert.AreEqual(false, RenderLabKeys.FeatureActive(RenderLabKeys.IndirectFeatureType));
            Assert.IsFalse(RenderLabKeys.ReflectionsOn || RenderLabKeys.IndirectOn);
        }

        [Test]
        public void InVr_BothStayOff_AndSayWhy()
        {
            // 【自動測試】假裝 VR 頭盔在跑
            RenderLabKeys.VrActiveOverride = () => true;
            RenderLabKeys.WantReflections = RenderLabKeys.WantIndirect = true;
            RenderLabKeys.Apply();
            Assert.IsFalse(RenderLabKeys.ReflectionsOn);
            Assert.IsFalse(RenderLabKeys.IndirectOn);
            Assert.AreEqual(false, RenderLabKeys.FeatureActive(RenderLabKeys.ReflectionFeatureType));
            Assert.AreEqual(false, RenderLabKeys.FeatureActive(RenderLabKeys.IndirectFeatureType));
            StringAssert.Contains("開不了：VR 中", RenderLabKeys.StatusLine());
            Assert.AreEqual(0f, Shader.GetGlobalFloat(RenderLabKeys.CharacterGiStrengthProperty), "VR：角色收間接光的強度也不交給著色器（角色走原本的路）");
        }

        [UnityTest]
        public IEnumerator Indirect_OnlyOpaqueRenderersWithAMetaPassTakePart_AndTheLayersComeBack()
        {
            LocationTestUtil.ClearScene();
            var lit = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lit.name = "【自動測試】不透明的 Lit";
            var glass = GameObject.CreatePrimitive(PrimitiveType.Cube);
            glass.name = "【自動測試】透明的 Lit";
            var custom = GameObject.CreatePrimitive(PrimitiveType.Cube);
            custom.name = "【自動測試】沒有 Meta pass";
            try
            {
                var opaque = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                var transparent = new Material(Shader.Find("Universal Render Pipeline/Lit")) { renderQueue = 3000 };
                var noMeta = new Material(Shader.Find("Homebound/Aquarium Fish"));
                lit.GetComponent<Renderer>().sharedMaterial = opaque;
                glass.GetComponent<Renderer>().sharedMaterial = transparent;
                custom.GetComponent<Renderer>().sharedMaterial = noMeta;
                uint before = lit.GetComponent<Renderer>().renderingLayerMask;
                RenderLabKeys.WantIndirect = true;
                RenderLabKeys.Apply();
                yield return null;
                Assert.AreNotEqual(0u, lit.GetComponent<Renderer>().renderingLayerMask & LabLocationAdjust.IndirectLayerMask, "不透明、有 Meta pass 的參加間接光");
                Assert.AreEqual(before, lit.GetComponent<Renderer>().renderingLayerMask & ~LabLocationAdjust.IndirectLayerMask, "原本的那一層不拿掉（燈照得到）");
                Assert.AreEqual(0u, glass.GetComponent<Renderer>().renderingLayerMask & LabLocationAdjust.IndirectLayerMask, "透明的不參加");
                Assert.AreEqual(0u, custom.GetComponent<Renderer>().renderingLayerMask & LabLocationAdjust.IndirectLayerMask, "沒有 Meta pass 的不參加");
                RenderLabKeys.WantIndirect = false;
                RenderLabKeys.Apply();
                Assert.AreEqual(before, lit.GetComponent<Renderer>().renderingLayerMask, "關掉後 Rendering Layer 回到原本的值");
                Object.Destroy(opaque);
                Object.Destroy(transparent);
                Object.Destroy(noMeta);
            }
            finally
            {
                Object.Destroy(lit);
                Object.Destroy(glass);
                Object.Destroy(custom);
            }
        }

        [Test]
        public void CharacterGi_IsInTheSettingsMenu_DefaultOn_AndTheChoiceIsSaved()
        {
            // 重新算一次「開不了的原因」（前面的測試可能留下「VR 中」）
            RenderLabKeys.WantReflections = true;
            RenderLabKeys.Apply();
            RenderLabKeys.WantReflections = false;
            RenderLabKeys.Apply();
            ExperimentalFeatures.Feature feature = ExperimentalFeatures.All.FirstOrDefault(f => f.Id == RenderLabKeys.CharacterGiFeatureId);
            Assert.IsNotNull(feature, "設定選單的實驗功能裡有「角色收間接光（預覽）」（lab_character_gi）");
            Assert.IsTrue(feature.Get(), "預設開");
            Assert.Greater(RenderLabKeys.DefaultCharacterGiStrength, 0f);
            Assert.IsNull(feature.WhyUnavailable, "桌面、不在 VR：可以切");

            // 設定檔用暫存檔（測試模式不碰真正的設定檔）
            _settingsPath = Path.Combine(Application.temporaryCachePath, "【自動測試】lab_character_gi_settings.json");
            if (File.Exists(_settingsPath)) File.Delete(_settingsPath);
            GameSettings.PathOverride = _settingsPath;

            ExperimentalFeatures.Toggle(feature, false);
            Assert.AreEqual(0f, RenderLabKeys.CharacterGiStrength, "關掉 ＝ 強度 0（和原本一樣）");
            Assert.IsTrue(GameSettings.Save(), "存得了設定檔");
            GameSettings.Reload();
            Assert.AreEqual(false, GameSettings.Current.ExperimentalValue(RenderLabKeys.CharacterGiFeatureId), "重新讀設定檔：存的是「關」");
            RenderLabKeys.CharacterGiStrength = RenderLabKeys.DefaultCharacterGiStrength;
            ExperimentalFeatures.ApplySaved();
            Assert.AreEqual(0f, RenderLabKeys.CharacterGiStrength, "開機時照存的值：關");

            ExperimentalFeatures.Toggle(feature, true);
            Assert.AreEqual(RenderLabKeys.DefaultCharacterGiStrength, RenderLabKeys.CharacterGiStrength, "再打開：回到預設的強度");
            Assert.IsTrue(GameSettings.Save());
            GameSettings.Reload();
            Assert.AreEqual(true, GameSettings.Current.ExperimentalValue(RenderLabKeys.CharacterGiFeatureId), "重新讀設定檔：存的是「開」");
        }

        [Test]
        public void CharacterGi_ShiftPageDownCyclesTheStrength_AndOnlyIndirectHandsItToTheShader()
        {
            RenderLabKeys.CharacterGiStrength = 0f;
            float[] seen = Enumerable.Range(0, RenderLabKeys.CharacterGiLevels.Length).Select(_ => RenderLabKeys.CycleCharacterGi()).ToArray();
            CollectionAssert.AreEqual(new[] { 0.5f, 1f, 1.5f, 2f, 0f }, seen, "0 → 0.5 → 1 → 1.5 → 2 → 0");
            RenderLabKeys.CharacterGiStrength = 1.5f;
            StringAssert.Contains("角色：強度 1.5", RenderLabKeys.StatusLine());
            StringAssert.Contains("Shift+PageDown", RenderLabKeys.StatusLine());

            // 間接光關著：全域參數是 0（著色器的變體也不會用到）；打開：交給著色器；關掉：回到 0
            RenderLabKeys.WantReflections = true;
            RenderLabKeys.Apply();
            Assert.AreEqual(0f, Shader.GetGlobalFloat(RenderLabKeys.CharacterGiStrengthProperty), "只開反射：角色的強度不交出去");
            RenderLabKeys.WantIndirect = true;
            RenderLabKeys.Apply();
            Assert.AreEqual(1.5f, Shader.GetGlobalFloat(RenderLabKeys.CharacterGiStrengthProperty), 1e-5f, "間接光開著：強度交給著色器");
            Assert.AreEqual(RenderLabKeys.DefaultCharacterGiFloor, Shader.GetGlobalFloat(RenderLabKeys.CharacterGiFloorProperty), 1e-5f);
            RenderLabKeys.WantReflections = RenderLabKeys.WantIndirect = false;
            RenderLabKeys.Apply();
            Assert.AreEqual(0f, Shader.GetGlobalFloat(RenderLabKeys.CharacterGiStrengthProperty), "都關了：回到 0");
        }
    }
}
#endif
