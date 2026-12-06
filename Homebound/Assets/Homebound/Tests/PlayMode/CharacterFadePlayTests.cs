using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Interactables;
using Homebound.Runtime.Passengers;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 角色「虛化」（CharacterFade，2026-12-06）：在 Boot 場景對真的女主角測。
    /// 淡出 0 時畫出來和原本的 MToon10 一個像素都不差（含描邊）；淡出一半大約畫一半；淡出 1 一個像素都沒有；
    /// 裙襬封口、坐著時的通勤包和深色布料跟著淡出、回到 0 時換回原本的材質、共用的材質沒有被改。
    /// 畫圖只給程式數像素，不存檔、不顯示。需要 StreamingAssets/Characters/Heroine.vrm。
    /// </summary>
    public class CharacterFadePlayTests
    {
        GameRoot _root;
        CharacterActor _heroine;
        CharacterFade _fade;
        Camera _camera;

        [UnitySetUp]
        public IEnumerator LoadBoot()
        {
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.Find(CharacterIds.Heroine) == null && Time.realtimeSinceStartup < deadline)
                yield return null;
            _root = Object.FindAnyObjectByType<GameRoot>();
            _heroine = CharacterActor.Find(CharacterIds.Heroine);
            Assert.IsNotNull(_heroine, "女主角沒有出現（模型或佔位都沒有）");
            Assume.That(!_heroine.IsPlaceholder, "需要 StreamingAssets/Characters/Heroine.vrm（模型檔不進版本控制）");
            if (_heroine.Body.IsSeated) _heroine.Body.StandUp(animate: false);
            _fade = _heroine.GetComponent<CharacterFade>();
            Assert.IsNotNull(_fade, "她載入時就掛了虛化");
            yield return null;
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            if (_fade != null) _fade.SetFade(0f);
            if (_camera != null) Object.Destroy(_camera.gameObject);
            PassengerCrowd.DensityOverride = null;
        }

        /// <summary>她的材質全部換成會淡出的版本；關鍵字和繪製順序和原本的 MToon10 相同。</summary>
        [UnityTest]
        public IEnumerator HerMaterials_AllUseTheFadeShader()
        {
            Assert.IsNotNull(CharacterFade.FadeShader, "Resources 裡的範本材質帶著淡出版的 shader");
            Assert.IsTrue(_fade.SupportsPartialFade, "全部換成淡出版，可以部分淡出");
            Assert.Greater(_fade.ModelMaterials.Count, 5);
            foreach (Material m in _fade.ModelMaterials)
            {
                Assert.AreEqual(CharacterFade.FadeShaderName, m.shader.name, m.name);
                Assert.AreEqual(0f, m.GetFloat(CharacterFade.FadeId), m.name + "：平常不淡");
            }
            yield return null;
        }

        /// <summary>
        /// 同一幀裡畫好幾張：原本的 MToon10、淡出版（0）、淡出 0.25、0.5、1、她不在。
        /// 淡出 0 和原本一個像素都不差；淡出 f 時她的像素大約剩 1 − f；淡出 1 和她不在一模一樣。
        /// </summary>
        [UnityTest]
        public IEnumerator Fade_ZeroIsUnchanged_HalfDrawsAboutHalf_OneDrawsNothing()
        {
            Shader stock = Shader.Find(CharacterFade.StockShaderName);
            Assume.That(stock != null, "找不到原本的 MToon10");
            SetUpCamera();
            const int size = 256;
            // 先各畫幾次，等 Editor 把兩種 shader 都編好（還沒編好時會用青色的替代品）
            for (int i = 0; i < 60; i++)
            {
                UseShader(stock);
                Render(size);
                UseShader(CharacterFade.FadeShader);
                Render(size);
                _fade.SetFade(0.5f);
                Render(size);
                _fade.SetFade(0f);
                yield return null;
                if (i >= 3 && !ShadersCompiling()) break;
            }

            Assume.That(!ShadersCompiling(), "shader 還在編譯（Library 是新的），這次不比");

            // 以下都在同一幀（姿勢一樣）。
            // 1) 影子照常：原本的 MToon10 和淡出 0 比（含描邊、陰影步驟）；淡出 1 和「她不在」比——
            //    「她不在」用另一種方法拿掉（enabled = false，和低角度檢查一樣），不是用淡出自己的方法
            UseShader(stock);
            Color32[] original = Render(size);
            UseShader(CharacterFade.FadeShader);
            Color32[] zero = Render(size);
            _fade.SetFade(1f);
            Color32[] hidden = Render(size);
            _fade.SetFade(0f);
            Renderer[] all = _heroine.GetComponentsInChildren<Renderer>(true);
            bool[] enabled = all.Select(r => r.enabled).ToArray();
            foreach (Renderer r in all) r.enabled = false;
            Color32[] empty = Render(size);
            for (int i = 0; i < all.Length; i++) all[i].enabled = enabled[i];

            // 2) 比例：她的影子關掉（影子在淡出時是一片淡淡的灰，幾乎每個像素都和「她不在」不一樣，
            //    會把「她還剩多少像素」算多；2026-12-06 第一次跑：淡出 0.5 算出 68%）
            var shadows = all.Select(r => r.shadowCastingMode).ToArray();
            foreach (Renderer r in all) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Color32[] zeroNoShadow = Render(size);
            _fade.SetFade(0.25f);
            Color32[] quarter = Render(size);
            _fade.SetFade(0.5f);
            Color32[] half = Render(size);
            _fade.SetFade(0f);
            for (int i = 0; i < all.Length; i++) all[i].shadowCastingMode = shadows[i];

            int herPixels = Differ(original, empty);
            Assert.Greater(herPixels, size * size / 20, "畫面裡看得到她");
            Assert.AreEqual(0, Differ(original, zero), "淡出 0：和原本的 MToon10 一個像素都不差（含描邊、影子）");
            Assert.AreEqual(0, Differ(hidden, empty), "淡出 1：和她不在（另一種方法拿掉）一模一樣，含影子");
            // 環境光遮蔽會讓她旁邊的背景差一點點，用容許值數「明顯不一樣」的像素
            float quarterRatio = Differ(quarter, empty, 16) / (float)Differ(zeroNoShadow, empty, 16);
            float halfRatio = Differ(half, empty, 16) / (float)Differ(zeroNoShadow, empty, 16);
            Assert.That(quarterRatio, Is.InRange(0.6f, 0.9f), $"淡出 0.25：她的像素剩 {quarterRatio:P0}");
            Assert.That(halfRatio, Is.InRange(0.35f, 0.65f), $"淡出 0.5：她的像素剩 {halfRatio:P0}");
        }

        /// <summary>
        /// 裙襬封口、坐著時的通勤包和深色布料：淡出中換成同樣會淡出的材質（每個角色一份）；回到 0 換回原本的；
        /// 共用的原本材質沒被改；淡出 1 時全部不畫，回到 0 全部照常畫。
        /// </summary>
        [UnityTest]
        public IEnumerator Extras_FadeWithHer_AndGoBack()
        {
            SeatSpot seat = Object.FindObjectsByType<SeatSpot>().Where(s => !s.IsOccupied)
                .OrderBy(s => Vector3.Distance(s.SeatCenter, _heroine.transform.position)).FirstOrDefault();
            Assume.That(seat != null, "找不到空的座位");
            _heroine.Body.SitOn(seat, animate: false);
            for (int i = 0; i < 5; i++) yield return null;
            Assume.That(_heroine.Body.LapBag != null && _heroine.Body.SkirtShade != null, "坐下後有通勤包和深色布料");

            var extras = new List<Renderer>();
            extras.AddRange(_heroine.Body.LapBag.GetComponentsInChildren<Renderer>(true));
            extras.AddRange(_heroine.Body.SkirtShade.GetComponentsInChildren<Renderer>(true));
            SkirtHemCap cap = _heroine.GetComponent<SkirtHemCap>();
            if (cap != null)
                extras.AddRange(_heroine.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh == cap.CapMesh).Select(f => f.GetComponent<Renderer>()));
            Assert.Greater(extras.Count, 2);
            Dictionary<Renderer, Material[]> before = extras.ToDictionary(r => r, r => r.sharedMaterials);
            var colors = new Dictionary<Material, Color>();
            foreach (Material m in before.Values.SelectMany(a => a))
                if (m.HasProperty("_BaseColor")) colors[m] = m.GetColor("_BaseColor");

            _fade.SetFade(0.5f);
            foreach (Renderer r in extras)
            {
                foreach (Material m in r.sharedMaterials)
                {
                    Assert.AreEqual(CharacterFade.FadeShaderName, m.shader.name, r.name + "：淡出中用會淡出的材質");
                    Assert.AreEqual(0.5f, m.GetFloat(CharacterFade.FadeId), 1e-4f, r.name);
                }
            }
            _fade.SetFade(1f);
            Assert.IsTrue(_heroine.GetComponentsInChildren<Renderer>(true).All(r => r.forceRenderingOff), "淡出 1：每一個東西都不畫");
            _fade.SetFade(0f);
            Assert.IsTrue(_heroine.GetComponentsInChildren<Renderer>(true).All(r => !r.forceRenderingOff), "回到 0：每一個東西都照常畫");
            foreach (Renderer r in extras)
                CollectionAssert.AreEqual(before[r], r.sharedMaterials, r.name + "：換回原本的材質");
            foreach (KeyValuePair<Material, Color> pair in colors)
            {
                Assert.AreNotEqual(CharacterFade.FadeShaderName, pair.Key.shader.name, pair.Key.name + "：共用的材質沒被換 shader");
                Assert.AreEqual(pair.Value, pair.Key.GetColor("_BaseColor"), pair.Key.name + "：共用的材質顏色沒變");
            }
        }

        void SetUpCamera()
        {
            var go = new GameObject("【自動測試】虛化的鏡頭");
            _camera = go.AddComponent<Camera>();
            _camera.enabled = false;
            _camera.allowMSAA = false;
            _camera.allowHDR = false;
            _camera.fieldOfView = 50f;
            Animator a = _heroine.Body.Animator;
            Vector3 chest = (a.GetBoneTransform(HumanBodyBones.Hips).position + a.GetBoneTransform(HumanBodyBones.Head).position) / 2f;
            Vector3 forward = _heroine.transform.forward;
            forward.y = 0f;
            go.transform.position = _heroine.transform.position + forward.normalized * 1.6f + Vector3.up * 1.5f;
            go.transform.LookAt(chest);
        }

        /// <summary>她的模型材質全部換成某一個 shader（關鍵字、繪製順序照舊）。</summary>
        void UseShader(Shader shader)
        {
            foreach (Material m in _fade.ModelMaterials)
            {
                if (m.shader == shader) continue;
                int queue = m.renderQueue;
                string[] keywords = m.shaderKeywords;
                m.shader = shader;
                m.renderQueue = queue;
                m.shaderKeywords = keywords;
            }
        }

        static bool ShadersCompiling()
        {
#if UNITY_EDITOR
            return UnityEditor.ShaderUtil.anythingCompiling;
#else
            return false;
#endif
        }

        Color32[] Render(int size)
        {
            var rt = RenderTexture.GetTemporary(size, size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture previous = RenderTexture.active;
            try
            {
                _camera.aspect = 1f;
                var request = new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = rt };
                if (UnityEngine.Rendering.RenderPipeline.SupportsRenderRequest(_camera, request))
                    UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(_camera, request);
                else
                {
                    _camera.targetTexture = rt;
                    _camera.Render();
                    _camera.targetTexture = null;
                }
                RenderTexture.active = rt;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                texture.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                texture.Apply();
                Color32[] pixels = texture.GetPixels32();
                Object.DestroyImmediate(texture);
                return pixels;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        /// <summary>兩張圖有幾個像素不一樣（任何一個顏色差超過 tolerance）。</summary>
        static int Differ(Color32[] a, Color32[] b, int tolerance = 0)
        {
            int n = 0;
            for (int i = 0; i < a.Length; i++)
                if (Mathf.Abs(a[i].r - b[i].r) > tolerance || Mathf.Abs(a[i].g - b[i].g) > tolerance || Mathf.Abs(a[i].b - b[i].b) > tolerance) n++;
            return n;
        }
    }

    /// <summary>虛化的材質轉換（不需要場景）。</summary>
    public class CharacterFadeConversionTests
    {
        /// <summary>MToon10 換成淡出版：只換 shader，繪製順序、關鍵字、標籤照舊。</summary>
        [Test]
        public void TryConvert_KeepsQueueKeywordsAndTags()
        {
            Shader stock = Shader.Find(CharacterFade.StockShaderName);
            Shader fadeShader = CharacterFade.FadeShader;
            Assume.That(stock != null && fadeShader != null, "兩種 shader 都要在");
            var m = new Material(stock) { name = "【自動測試】MToon10" };
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.EnableKeyword("_ALPHATEST_ON");
            m.EnableKeyword("_NORMALMAP");
            m.renderQueue = 2450;
            try
            {
                Assert.IsTrue(CharacterFade.TryConvert(m, fadeShader));
                Assert.AreSame(fadeShader, m.shader);
                Assert.AreEqual(2450, m.renderQueue);
                Assert.IsTrue(m.IsKeywordEnabled("_ALPHATEST_ON"));
                Assert.IsTrue(m.IsKeywordEnabled("_NORMALMAP"));
                Assert.AreEqual("TransparentCutout", m.GetTag("RenderType", false));
                Assert.AreEqual(0f, m.GetFloat(CharacterFade.FadeId));
                Assert.IsTrue(CharacterFade.TryConvert(m, fadeShader), "已經是淡出版：算成功");
            }
            finally
            {
                Object.Destroy(m);
            }
        }

        /// <summary>【自動測試】的方塊（不是 MToon）：不能部分淡出，小於 1 一律照常畫，1 才完全看不到。</summary>
        [Test]
        public void NotMToon_OnlyHidesCompletely()
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "【自動測試】不是 MToon 的方塊";
            try
            {
                CharacterFade fade = CharacterFade.Attach(cube);
                Renderer r = cube.GetComponent<Renderer>();
                Assert.IsFalse(fade.SupportsPartialFade);
                fade.SetFade(0.5f);
                Assert.AreEqual(0f, fade.Fade, "不能部分淡出：照常畫");
                Assert.IsFalse(r.forceRenderingOff);
                fade.SetFade(1f);
                Assert.IsTrue(r.forceRenderingOff, "1：完全看不到");
                fade.SetFade(0f);
                Assert.IsFalse(r.forceRenderingOff, "回到 0：照常畫");
            }
            finally
            {
                Object.Destroy(cube);
            }
        }
    }
}
