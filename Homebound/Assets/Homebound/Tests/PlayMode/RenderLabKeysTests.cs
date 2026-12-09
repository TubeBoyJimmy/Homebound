#if URP_SCREEN_SPACE_REFLECTION && SURFACE_CACHE
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Homebound.Runtime.Rendering;
using Homebound.Runtime.Rendering.Lab;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 【畫面實驗室（render-lab 分支專用）】反射、間接光的開關（RenderLabKeys）：預設全關、Feature 是關的；打開再全部還原後 Feature 回到關；
    /// VR 時開不了（寫原因）；間接光打開時只有「有 Meta pass、不透明」的 Renderer 參加，還原後 Rendering Layer 回到原本的值。
    /// </summary>
    public class RenderLabKeysTests
    {
        [SetUp]
        public void SetUp()
        {
            if (!UpscalingSettings.PcAssetIsCurrent)
                Assert.Ignore("目前的畫質不是桌面那一組（PC_RPAsset），這些測試只在桌面的設定下跑");
            RenderLabKeys.RestoreAll();
            RenderLabKeys.WantReflections = RenderLabKeys.WantIndirect = false;
        }

        [TearDown]
        public void TearDown()
        {
            RenderLabKeys.WantReflections = RenderLabKeys.WantIndirect = false;
            RenderLabKeys.VrActiveOverride = null;
            RenderLabKeys.RestoreAll();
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
    }
}
#endif
