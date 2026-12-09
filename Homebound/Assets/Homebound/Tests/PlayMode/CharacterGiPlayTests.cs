#if URP_SCREEN_SPACE_REFLECTION && SURFACE_CACHE
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Content;
using Homebound.Runtime.Locations;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Rendering;
using Homebound.Runtime.Rendering.Lab;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 【畫面實驗室（render-lab 分支專用）】角色收間接光（第二輪）：用真的乘客（MToon10 Fade）在水族館驗。
    /// <list type="bullet">
    /// <item>強度 0：間接光打開了，乘客身上的每個像素和間接光關著時一樣（容許 1/255）；預設的強度：看得出不一樣；關掉之後整個畫面回到原樣。</item>
    /// <item>間接光開著時 <see cref="CharacterFade"/> 照樣可以虛化到一半（0.3、0.6）：角色沒有換著色器，仍然支援部分淡出，畫出來的像素照網點的比例（用剛複製出來的乘客母版，和女主角一樣載入後馬上掛）。</item>
    /// </list>
    /// 量的時候時間停住（魚、乘客的呼吸都不動，前後兩張才比得了）；量的鏡頭不開後製（泛光會把牆的變化帶到角色身上），比的是著色器算出來的顏色。
    /// 這台電腦沒有乘客模型（StreamingAssets/Characters/Passengers/*.vrm 不進版本控制）時標成未執行。
    /// </summary>
    public class CharacterGiPlayTests
    {
        const string ContentPath = "Assets/Homebound/Content/ContentLibrary.asset";
        const string HeroinePath = "Assets/Homebound/Characters/Heroine.asset";
        const string AquariumPath = "Assets/Homebound/Content/Locations/Aquarium/Aquarium.asset";
        const int W = 640, H = 360;
        /// <summary>螢幕空間的間接光收斂要等的幀數（水族館量到第 30 幀起乘客的顏色就不再變，見 tools-render-lab/results-gi/character-gi.md）。</summary>
        const int Converge = 60;

        PassengerCrowd _crowd;
        Camera _camera;
        RenderTexture _target;
        Texture2D _read;
        CharacterBody _passenger;
        float _timeScale = 1f;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            if (!UpscalingSettings.PcAssetIsCurrent)
                Assert.Ignore("目前的畫質不是桌面那一組（PC_RPAsset），這些測試只在桌面的設定下跑");
            RenderLabKeys.RestoreAll();
            RenderLabKeys.WantReflections = RenderLabKeys.WantIndirect = false;
            RenderLabKeys.CharacterGiStrength = RenderLabKeys.DefaultCharacterGiStrength;
            LocationTestUtil.ClearScene();
            var content = LocationTestUtil.LoadAsset<ContentLibrary>(ContentPath);
            var heroine = LocationTestUtil.LoadAsset<CharacterDefinition>(HeroinePath);
            var aquarium = LocationTestUtil.LoadAsset<LocationDefinition>(AquariumPath);
            Assert.IsNotNull(content, "找不到內容清單");
            Assert.IsNotNull(heroine, "找不到女主角的定義檔（乘客共用她的 Animator）");
            Assert.IsNotNull(aquarium, "找不到水族館的定義檔");
            LocationRoot root = GameRoot.CreateLocation(aquarium);
            _crowd = new GameObject("【自動測試】乘客").AddComponent<PassengerCrowd>();
            _crowd.Init(content.passengerModel, heroine.animatorController, content.passengerCatalog);
            _crowd.Populate(root, PassengerDensity.Some, 20261205, 0);
            if (!_crowd.UsingMasters || _crowd.Count == 0)
                Assert.Inconclusive("這台電腦沒有乘客母版的模型檔（StreamingAssets/Characters/Passengers），這個測試沒有執行");
            // 時間停住：乘客停在一開始的姿勢、魚不游（前後兩張才比得了）
            _timeScale = Time.timeScale;
            Time.timeScale = 0f;

            _target = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "【自動測試】角色收間接光" };
            _target.Create();
            _read = new Texture2D(W, H, TextureFormat.RGBA32, false);
            _camera = new GameObject("【自動測試】鏡頭").AddComponent<Camera>();
            _camera.targetTexture = _target;
            _camera.fieldOfView = 40f;
            _camera.nearClipPlane = 0.05f;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = root.CameraBackground;
            // 後製：用程式新建的鏡頭預設不開（URP 的 renderPostProcessing 預設 false；這個測試組件沒有參考 URP，不另外設）
            // 正對一位坐著的乘客（面向水槽）：鏡頭在她前面 1.6 公尺、高 1.4 公尺（平視，不從下往上）
            _passenger = _crowd.Passengers.FirstOrDefault(p => p != null && p.IsSeated) ?? _crowd.Passengers[0];
            yield return null;
            Transform chest = _passenger.Animator.GetBoneTransform(HumanBodyBones.Chest);
            Vector3 look = chest != null ? chest.position : _passenger.transform.position + Vector3.up * 1.0f;
            Vector3 front = _passenger.transform.forward;
            front.y = 0f;
            Vector3 eye = look + front.normalized * 1.6f;
            eye.y = 1.4f;
            _camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye, Vector3.up));
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = _timeScale;
            foreach (CharacterFade fade in Object.FindObjectsByType<CharacterFade>()) fade.SetFade(0f);
            RenderLabKeys.WantReflections = RenderLabKeys.WantIndirect = false;
            RenderLabKeys.CharacterGiStrength = RenderLabKeys.DefaultCharacterGiStrength;
            RenderLabKeys.RestoreAll();
            if (_camera != null) Object.Destroy(_camera.gameObject);
            if (_target != null)
            {
                _target.Release();
                Object.Destroy(_target);
            }
            if (_read != null) Object.Destroy(_read);
            if (_crowd != null) Object.Destroy(_crowd.gameObject);
            LocationTestUtil.DestroyAllLocations();
        }

        [UnityTest]
        public IEnumerator Strength0_LooksExactlyLikeIndirectOff_TheDefaultDoesNot_AndOffComesBack()
        {
            List<int> mask = null;
            yield return Mask(m => mask = m);
            Assert.Greater(mask.Count, 2000, "畫面上要看得到這位乘客（遮罩的像素太少，鏡頭沒對到人？）");

            yield return Frames(4);
            Color32[] off = Grab();

            RenderLabKeys.WantIndirect = true;
            RenderLabKeys.CharacterGiStrength = 0f;
            RenderLabKeys.Apply();
            Assert.IsTrue(RenderLabKeys.IndirectOn, "間接光要打得開（" + RenderLabKeys.IndirectBlocked + "）");
            yield return Frames(Converge);
            Color32[] zero = Grab();
            Assert.LessOrEqual(MaxDiff(off, zero, mask), 1, "強度 0：乘客身上每個像素和間接光關著時一樣（容許 1/255）");
            Assert.Greater(MeanDiff(off, zero, null), 0.05f, "對照：間接光是開著的（牆、地板、長椅是 URP Lit，有變）");

            RenderLabKeys.CharacterGiStrength = RenderLabKeys.DefaultCharacterGiStrength;
            yield return Frames(Converge);
            Color32[] on = Grab();
            float changed = MeanDiff(off, on, mask);
            Assert.Greater(changed, 2f, $"預設的強度 {RenderLabKeys.DefaultCharacterGiStrength}：乘客身上看得出間接光（平均差 {changed:F2}／255）");

            RenderLabKeys.WantIndirect = false;
            RenderLabKeys.Apply();
            yield return Frames(4);
            Color32[] back = Grab();
            Assert.LessOrEqual(MaxDiff(off, back, null), 1, "關掉之後整個畫面回到原樣");
            Assert.AreEqual(0f, Shader.GetGlobalFloat(RenderLabKeys.CharacterGiStrengthProperty), "關掉之後全域的強度回到 0");
        }

        [UnityTest]
        public IEnumerator PartialFade_StillWorks_WithIndirectOn()
        {
            // 和女主角一樣：模型剛載入好（身上只有 MToon 的材質）就掛 CharacterFade。
            // 排好的乘客身上另外掛著不啟用的通勤包、深色布料（URP Lit），CharacterFade 本來就只讓她們 0 或 1（和間接光無關），所以複製一份乘客母版來驗。
            PassengerTemplate template = PassengerModelBank.LoadedTemplates.FirstOrDefault(t => t.OutfitUsable);
            Assert.IsNotNull(template, "要有一個可以上場的乘客母版");
            GameObject model = Object.Instantiate(template.Prefab);
            model.name = "【自動測試】剛載入的模型";
            try
            {
                // 站在水族館長椅前面、面向水槽；鏡頭在她前面 1.7 公尺、高 1.45 公尺
                model.transform.SetPositionAndRotation(new Vector3(1.2f, 0f, 7.0f), Quaternion.identity);
                _camera.transform.SetPositionAndRotation(new Vector3(1.2f, 1.45f, 8.7f), Quaternion.LookRotation(new Vector3(0f, -0.4f, -1.7f), Vector3.up));
                CharacterFade fade = CharacterFade.Attach(model);
                Assert.IsTrue(fade.SupportsPartialFade, "剛載入的模型（只有 MToon10 Fade 的材質）可以虛化到一半");

                RenderLabKeys.WantIndirect = true;
                RenderLabKeys.Apply();
                Assert.IsTrue(RenderLabKeys.IndirectOn, "間接光要打得開（" + RenderLabKeys.IndirectBlocked + "）");
                yield return Frames(Converge);
                List<int> full = null;
                yield return Mask(model, m => full = m);
                Assert.Greater(full.Count, 2000, "畫面上要看得到她");
                yield return Frames(4); // 遮罩算完換回原本的材質，再等幾幀（畫面上還是洋紅色的那一張）
                Color32[] before = Grab();

                foreach (float f in new[] { 0.3f, 0.6f })
                {
                    fade.SetFade(f);
                    Assert.IsTrue(fade.SupportsPartialFade, "間接光開著時材質還是 MToon10 Fade（沒有換著色器），可以虛化到一半");
                    Assert.AreEqual(f, fade.Fade, 1e-4f);
                    // 畫出來的像素（遮罩的副本帶著同樣的淡出值）：4×4 網點，0.3 → 不畫 5/16、0.6 → 不畫 10/16
                    List<int> drawn = null;
                    yield return Mask(model, m => drawn = m);
                    float hidden = 1f - drawn.Count / (float)full.Count;
                    float expected = Mathf.Ceil(f * 16f - 0.5f) / 16f;
                    Assert.That(hidden, Is.InRange(expected - 0.08f, expected + 0.08f), $"虛化 {f}：不畫的像素大約 {expected:P0}（量到 {hidden:P0}）");
                }
                fade.SetFade(0f);
                yield return Frames(Converge / 2);
                Assert.LessOrEqual(MeanDiff(before, Grab(), full), 1f, "虛化回到 0：和原本一樣");
            }
            finally
            {
                Object.Destroy(model);
            }
        }

        // ---- 工具 ----

        static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        Color32[] Grab()
        {
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = _target;
            _read.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            _read.Apply();
            RenderTexture.active = prev;
            return _read.GetPixels32();
        }

        /// <summary>
        /// 這個角色在畫面上的像素（邊緣混到背景的不算）：她的材質換成只發洋紅色光的副本算一張
        /// （同一個著色器：剪下、雙面、虛化的網點照舊；亮部、暗部、邊光是黑的，描邊關掉），算完換回原本的材質。
        /// </summary>
        IEnumerator Mask(System.Action<List<int>> done) => Mask(_passenger.gameObject, done);

        IEnumerator Mask(GameObject who, System.Action<List<int>> done)
        {
            SkinnedMeshRenderer[] renderers = who.GetComponentsInChildren<SkinnedMeshRenderer>();
            Material[][] originals = renderers.Select(r => r.sharedMaterials).ToArray();
            var copies = new List<Material>();
            try
            {
                for (int i = 0; i < renderers.Length; i++)
                    renderers[i].sharedMaterials = originals[i].Select(m => m == null ? null : MaskCopy(m, copies)).ToArray();
                yield return Frames(3);
                Color32[] px = Grab();
                var mask = new List<int>();
                for (int i = 0; i < px.Length; i++)
                    if (px[i].r >= 200 && px[i].g <= 60 && px[i].b >= 200) mask.Add(i);
                done(mask);
            }
            finally
            {
                for (int i = 0; i < renderers.Length; i++) renderers[i].sharedMaterials = originals[i];
                foreach (Material m in copies) Object.Destroy(m);
            }
        }

        static Material MaskCopy(Material source, List<Material> copies)
        {
            var copy = new Material(source) { name = "【自動測試】遮罩" };
            Color c = copy.GetColor("_Color");
            copy.SetColor("_Color", new Color(0f, 0f, 0f, c.a));
            copy.SetColor("_ShadeColor", Color.black);
            copy.SetColor("_MatcapColor", Color.black);
            copy.SetColor("_RimColor", Color.black);
            copy.SetColor("_EmissionColor", new Color(4f, 0f, 4f, 1f));
            copy.DisableKeyword("_MTOON_EMISSIVEMAP");
            copy.DisableKeyword("_MTOON_OUTLINE_WORLD");
            copy.DisableKeyword("_MTOON_OUTLINE_SCREEN");
            copies.Add(copy);
            return copy;
        }

        static int Diff(Color32 a, Color32 b) => Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Max(Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b)));

        static int MaxDiff(Color32[] a, Color32[] b, List<int> mask)
        {
            int max = 0;
            if (mask == null)
                for (int i = 0; i < a.Length; i++) max = Mathf.Max(max, Diff(a[i], b[i]));
            else
                foreach (int i in mask) max = Mathf.Max(max, Diff(a[i], b[i]));
            return max;
        }

        static float MeanDiff(Color32[] a, Color32[] b, List<int> mask)
        {
            double sum = 0;
            int n = 0;
            IEnumerable<int> pixels = mask ?? Enumerable.Range(0, a.Length);
            foreach (int i in pixels)
            {
                sum += (Mathf.Abs(a[i].r - b[i].r) + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b)) / 3.0;
                n++;
            }
            return n > 0 ? (float)(sum / n) : 0f;
        }
    }
}
#endif
