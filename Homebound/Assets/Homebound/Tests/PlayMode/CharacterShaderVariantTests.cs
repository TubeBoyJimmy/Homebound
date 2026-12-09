using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 不靠畫面的檢查：專案的角色著色器（Homebound/MToon10 Fade）的一般上色 pass 有 <c>_SCREEN_SPACE_IRRADIANCE</c> 這個變體
    /// （角色收光線追蹤的間接光，2026-12-10，見 Shaders/MToon10Fade/hb_character_gi.hlsl）。之後有人改著色器把它弄掉，這裡會抓到。
    /// 沒有實驗室的符號也跑（關鍵字是著色器自己的；主線沒有開間接光時這個變體用不到，建置時 URP 也會把它剝掉）。
    /// </summary>
    public class CharacterShaderVariantTests
    {
        const string ShaderName = "Homebound/MToon10 Fade";
        const string Keyword = "_SCREEN_SPACE_IRRADIANCE";

        [Test]
        public void ForwardPass_HasTheScreenSpaceIrradianceVariant()
        {
#if UNITY_EDITOR
            Shader shader = Shader.Find(ShaderName);
            Assert.IsNotNull(shader, "找不到 " + ShaderName);
            LocalKeyword keyword = shader.keywordSpace.FindKeyword(Keyword);
            Assert.IsTrue(keyword.isValid, $"{ShaderName} 裡有 {Keyword} 這個關鍵字");
            var lightMode = new ShaderTagId("LightMode");
            int forward = 0;
            for (int pass = 0; pass < shader.passCount; pass++)
            {
                if (shader.FindPassTagValue(pass, lightMode).name != "UniversalForward") continue;
                forward++;
                var id = new PassIdentifier(0, (uint)pass);
                Assert.IsTrue(UnityEditor.ShaderUtil.PassHasKeyword(shader, id, keyword, UnityEditor.Rendering.ShaderType.Fragment),
                    $"一般上色的 pass（UniversalForward）的片段程式有 {Keyword} 的變體：間接光打開時角色才收得到");
            }
            Assert.AreEqual(1, forward, "找得到一般上色的 pass（UniversalForward）");
#else
            Assert.Ignore("要在 Editor 裡跑（查 pass 的關鍵字要用 UnityEditor.ShaderUtil）");
#endif
        }
    }
}
