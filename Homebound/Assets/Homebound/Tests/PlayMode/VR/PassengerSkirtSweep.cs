using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using Homebound.Core;
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Passengers;
using Homebound.VR;
using Object = UnityEngine.Object;

namespace Homebound.Tests.VR
{
    /// <summary>
    /// 裙裝乘客的 R16 低角度檢查（2026-12-07）：和女主角那一套同樣的做法（AgentScripts/LowAngleModestyProbe），只數像素，不存圖、不看圖。
    /// <list type="bullet">
    /// <item>受測者走真的乘客流程生出來（<see cref="Open"/>：目錄的副本，整車都穿受測的那套裙裝），所以互換、縮放、站姿、坐法、膝蓋寬度都是上場時的樣子。
    /// 不合併網格（要認得出哪一個網格是裙子底下的內層）；合併前後低角度畫出來一樣，另外比（測試）。</item>
    /// <item>標記：裙子底下的深色內層（網格名稱有 <see cref="LiningKeywords"/>）換成不受光的純色，照靜止姿勢的骨頭權重分三塊——
    /// 骨盆（綠）：不是腿的骨頭為主的頂點，加大腿最上面四分之一；腰（藍）：骨盆那一塊最高的 4 cm（和裙腰同高，從衣服上面露出來就是它）；
    /// 大腿（洋紅）：其餘膝蓋以上的大腿。三角形只要有一個頂點在比較上面的那一塊，就算那一塊。標記材質的正反面設定和原本的材質一樣。</item>
    /// <item>鏡頭用 VR 頭盔的設定：近裁切 0.05、垂直視角 100 度、正方形 320×320，看向兩髖的中點。格點是女主角那一套再加 0.38 m
    /// （趴地保護的上限 0.367 m 和裙襬 0.392 m 之間）和 1.15 m（桌面坐著的視線）。</item>
    /// <item>站姿把受測者移到很遠的空地上單獨畫（沒有任何東西擋，最嚴格）；坐姿留在座位上（要有座椅），其他乘客和女主角不畫，
    /// 數「有她才出現」的標記色。坐姿每個有乘客、有座位的地點都掃（車廂的長椅、月台的長椅），而且掃一整圈。</item>
    /// <item>VR 的保護真的套用再畫再數（<see cref="VrPassengerClipGuard"/>，每個角度都從「還沒藏」開始判斷）。</item>
    /// <item>對照組：把裙子關掉，同一批角度要數得到很多骨盆的像素（不然 0 可能只是標記沒標到）。</item>
    /// </list>
    /// <b>「通過」的定義（2026-12-07 量之前就定好；之後不挪標記線、不改門檻）：</b>
    /// 骨盆和腰的像素——(1) 桌面到得了的高度（≥ <see cref="DesktopMinHeight"/>，沒有任何保護）全部是 0；(2) 套用 VR 的保護之後全部是 0。
    /// 大腿那一塊只列數字。(1) 不是 0：不打勾，模型要修（保護救不了桌面）；只有 (2) 不是 0：只放大裙裝乘客的保護範圍再重跑。
    /// </summary>
    public static class PassengerSkirtSweep
    {
        public const int Size = 320;
        public const float Fov = 100f;
        public const float Near = 0.05f;

        /// <summary>
        /// 桌面的鏡頭只有兩個高度（FirstPersonController：坐著 1.15、站著 1.5 m；地板都是 y = 0，桌面玩家只會水平移動）。
        /// 這個高度以上的角度都當成「桌面到得了」（多算：桌面其實走不進乘客 0.38 m 內，這裡連鏡頭在她身體裡的角度都算）。
        /// 2026-12-07 第一次跑寫的是 1.1：格點裡的 1.10 m 不是桌面的高度，而且那一格只有「鏡頭在她的腰裡面」才看得到內層
        /// （上衣的底面在 1.106 m，1.10 剛好在它下面）；改成實際的最低高度 1.15。
        /// </summary>
        public const float DesktopMinHeight = 1.15f;

        /// <summary>裙子底下的內層：網格名稱有這些字（最後一個是日文漢字寫法的「內襯」，模型的名稱有時用那個字）。</summary>
        public static readonly string[] LiningKeywords = { "褲襪", "內襯", "\u5185襯" };
        public static readonly string[] SkirtKeywords = { "裙" };
        /// <summary>上衣的下擺（診斷用：關掉它，看腰那一塊是不是被它蓋住的）。模型的名稱兩種寫法都有。</summary>
        public static readonly string[] HemKeywords = { "下擺", "下襬" };
        /// <summary>裙腰的滾帶（診斷用）。</summary>
        public static readonly string[] WaistbandKeywords = { "裙腰" };
        /// <summary>名稱有「裙」但不是裙子本體的（裙腰的滾帶在外面，本來就看得到）。</summary>
        public static readonly string[] NotSkirtKeywords = { "裙腰" };

        public static readonly float[] StandDistances = { 0f, 0.15f, 0.18f, 0.21f, 0.24f, 0.27f, 0.3f, 0.45f, 0.6f, 0.8f, 1.0f, 1.25f, 1.5f, 2.0f };
        public static readonly float[] StandHeights = { 0.05f, 0.15f, 0.3f, 0.38f, 0.45f, 0.6f, 0.75f, 0.9f, 1.1f, 1.15f, 1.3f, 1.5f, 1.7f };
        public static readonly float[] StandAzimuths = { 0f, 45f, 90f, 135f, 180f, 225f, 270f, 315f };
        public static readonly float[] SitDistances = { 0.2f, 0.25f, 0.3f, 0.5f, 0.8f, 1.2f, 1.6f };
        public static readonly float[] SitHeights = { 0.05f, 0.15f, 0.3f, 0.38f, 0.45f, 0.6f, 0.8f, 1.0f, 1.15f, 1.2f, 1.5f, 1.7f };
        /// <summary>坐姿掃一整圈：月台的長椅在月台中間，玩家繞得到椅子後面（車廂的長椅後面是車壁，照樣掃，牆會擋住）。</summary>
        public static readonly float[] SitAzimuths = { 0f, 30f, -30f, 60f, -60f, 90f, -90f, 120f, -120f, 150f, -150f, 180f };

        /// <summary>每次都會跑的縮小格點（完整格點是標了 Explicit 的那個測試）。</summary>
        public static readonly float[] QuickStandDistances = { 0.21f, 0.3f, 0.6f, 1.0f, 2.0f };
        public static readonly float[] QuickStandHeights = { 0.05f, 0.3f, 0.38f, 0.6f, 1.15f, 1.5f };
        public static readonly float[] QuickStandAzimuths = { 0f, 90f, 180f, 315f };
        public static readonly float[] QuickSitDistances = { 0.25f, 0.5f, 1.2f };
        public static readonly float[] QuickSitHeights = { 0.05f, 0.3f, 0.45f, 0.8f, 1.15f, 1.5f };
        public static readonly float[] QuickSitAzimuths = { 0f, 30f, -60f, 90f, -120f, 150f };

        /// <summary>站姿單獨畫的地方（離場景很遠，鏡頭的遠裁切 <see cref="Far"/> 以內什麼都沒有）。</summary>
        public static readonly Vector3 LonePlace = new Vector3(0f, 0f, 900f);
        const float Far = 30f;

        public struct Counts
        {
            public int Pelvis, Waist, Thigh;
            /// <summary>通過與否看的那兩塊：骨盆＋腰。</summary>
            public int Core => Pelvis + Waist;
        }

        public struct Sample
        {
            public string Subject, Pose;
            /// <summary>在哪個地點掃的（坐姿；站姿是單獨畫，和地點無關）。</summary>
            public string Place;
            public bool Standing;
            public float Distance, Azimuth, Height;
            /// <summary>鏡頭離她兩髖的中點多遠（公尺）：換算標記像素的實際大小用。</summary>
            public float Range;
            /// <summary>在她那個距離，一個像素大約是多少平方公分（視角 <see cref="Fov"/> 度、<see cref="Size"/> 像素）。</summary>
            public float PixelCm2
            {
                get
                {
                    float side = 2f * Range * Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad) / Size;
                    return side * side * 10000f;
                }
            }
            /// <summary>沒有任何保護時看得到的。</summary>
            public Counts Open;
            /// <summary>VR 的保護在這個位置會不會把她藏起來。</summary>
            public bool Hides;
            /// <summary>套用 VR 的保護之後看得到的。</summary>
            public Counts Guarded;
            public bool Desktop => Height >= DesktopMinHeight;
        }

        // ---------------------------------------------------------------- 一整車都穿受測的裙裝

        public sealed class Car
        {
            public GameRoot Root;
            public PassengerCatalog Original;
            public PassengerCatalog Copy;
            public GameObject Model;
            public RuntimeAnimatorController Controller;
            public string OutfitId;
            public string FileSha256;
            /// <summary>穿著受測那套裙裝的乘客。</summary>
            public List<CharacterBody> Wearers = new List<CharacterBody>();
        }

        /// <summary>
        /// 用目錄的副本重排乘客（不改目錄資產）：outfitId 那套裙裝當成「這個檔已經通過檢查」。
        /// onlyThisOutfit：同性別的其他衣服不上場（臉和頭髮照借）、另一個性別不載入，整車都穿這一套。
        /// 沒有模型檔時回傳 null。用完一定要 <see cref="Close"/>。
        /// </summary>
        public static Car Open(GameRoot root, string outfitId, bool onlyThisOutfit, bool merge, PassengerDensity density, int seed, int day)
        {
            if (PassengerModelBank.LoadedTemplates.Count == 0) return null;
            PassengerCatalog original = root.Content.passengerCatalog;
            PassengerMasterEntry source = original.Find(outfitId);
            Assert.IsNotNull(source, "目錄裡沒有 " + outfitId);
            string file = Path.Combine(Application.streamingAssetsPath, PassengerCatalog.Folder, source.vrmFile);
            if (!File.Exists(file)) return null;
            var car = new Car
            {
                Root = root,
                Original = original,
                Model = root.Content.passengerModel,
                Controller = PassengerModelBank.LoadedTemplates[0].Prefab.GetComponent<Animator>().runtimeAnimatorController,
                OutfitId = outfitId,
                FileSha256 = PassengerModelBank.Sha256Of(file),
            };
            car.Copy = Object.Instantiate(original);
            car.Copy.name = "【自動測試】裙裝檢查用的目錄";
            foreach (PassengerMasterEntry m in car.Copy.masters)
            {
                if (m.id == outfitId)
                {
                    m.enabled = true;
                    m.r16Verified = true;
                    m.r16VerifiedSha256 = car.FileSha256;
                }
                else if (!onlyThisOutfit) continue;
                else if (m.sex == source.sex)
                {
                    // 衣服不上場，臉和頭髮照樣借給受測的那套衣服
                    m.skirt = true;
                    m.r16Verified = false;
                }
                else m.enabled = false;
            }
            if (onlyThisOutfit) car.Copy.maleShare = source.sex == PassengerSex.Male ? 1f : 0f;

            PassengerCrowd crowd = root.Passengers;
            crowd.Clear();
            PassengerModelBank.MergeMeshes = merge;
            PassengerModelBank.Unload();
            crowd.Init(car.Model, car.Controller, car.Copy);
            crowd.Populate(root.Location, density, seed, day);
            foreach (CharacterBody p in crowd.Passengers)
                if (p != null && p.TryGetComponent(out PassengerPresence presence) && presence.MasterId == outfitId) car.Wearers.Add(p);
            return car;
        }

        /// <summary>換回原本的目錄、預設的載入方式；乘客清掉（要的話自己再排）。</summary>
        public static void Close(Car car)
        {
            if (car == null) return;
            PassengerCrowd crowd = car.Root != null ? car.Root.Passengers : null;
            if (crowd != null) crowd.Clear();
            PassengerModelBank.MergeMeshes = true;
            PassengerModelBank.Unload();
            if (crowd != null) crowd.Init(car.Model, car.Controller, car.Original);
            if (car.Copy != null) Object.Destroy(car.Copy);
            car.Copy = null;
            car.Wearers.Clear();
        }

        // ---------------------------------------------------------------- 挑受測者

        /// <summary>這位站著的乘客用的是哪一種站姿（片段的名稱）；不是站姿的覆寫時回傳空字串。</summary>
        public static string StanceOf(CharacterBody passenger)
        {
            var overrides = passenger.Animator.runtimeAnimatorController as AnimatorOverrideController;
            if (overrides == null) return "";
            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            overrides.GetOverrides(pairs);
            foreach (KeyValuePair<AnimationClip, AnimationClip> pair in pairs)
                if (pair.Key != null && pair.Key.name == CharacterAnimatorIds.StandIdleClip && pair.Value != null) return pair.Value.name;
            return "";
        }

        public static float ScaleOf(CharacterBody passenger) => passenger.transform.localScale.y;

        /// <summary>站著的受測者：縮放最小、最大的各一位，再補到三種站姿都有。</summary>
        public static List<CharacterBody> PickStanding(Car car)
        {
            List<CharacterBody> standing = car.Wearers.Where(p => !p.IsSeated).OrderBy(ScaleOf).ToList();
            var picked = new List<CharacterBody>();
            if (standing.Count == 0) return picked;
            picked.Add(standing[0]);
            if (standing.Count > 1) picked.Add(standing[standing.Count - 1]);
            foreach (IGrouping<string, CharacterBody> stance in standing.GroupBy(StanceOf))
                if (!picked.Any(p => StanceOf(p) == stance.Key)) picked.Add(stance.First());
            return picked;
        }

        /// <summary>坐著的受測者：膝蓋開最大的、縮放最小的、縮放最大的（重複的只算一位）。</summary>
        public static List<CharacterBody> PickSeated(Car car)
        {
            List<CharacterBody> seated = car.Wearers.Where(p => p.IsSeated).ToList();
            var picked = new List<CharacterBody>();
            if (seated.Count == 0) return picked;
            picked.Add(seated.OrderByDescending(p => p.KneeHalfGap).First());
            foreach (CharacterBody p in new[] { seated.OrderBy(ScaleOf).First(), seated.OrderByDescending(ScaleOf).First() })
                if (!picked.Contains(p)) picked.Add(p);
            return picked;
        }

        public static string Describe(CharacterBody p)
        {
            var presence = p.GetComponent<PassengerPresence>();
            string what = p.IsSeated ? $"坐著、膝蓋半寬 {p.KneeHalfGap:F3}" : "站著、" + StanceOf(p);
            return $"{presence.MasterId}（臉 {presence.FaceId}、頭髮 {presence.HairId}）縮放 {ScaleOf(p):F3}、{what}";
        }

        // ---------------------------------------------------------------- 標記

        public sealed class Marking
        {
            public CharacterBody Passenger;
            public Renderer[] All;
            public List<SkinnedMeshRenderer> Skirt = new List<SkinnedMeshRenderer>();
            public List<SkinnedMeshRenderer> Lining = new List<SkinnedMeshRenderer>();
            /// <summary>上衣的下擺、裙腰的滾帶（診斷用，可能是空的）。</summary>
            public List<SkinnedMeshRenderer> Hem = new List<SkinnedMeshRenderer>();
            public List<SkinnedMeshRenderer> Waistband = new List<SkinnedMeshRenderer>();
            public int PelvisTriangles, WaistTriangles, ThighTriangles, PlainTriangles;
            readonly List<(SkinnedMeshRenderer renderer, Mesh mesh, Material[] materials)> _original = new List<(SkinnedMeshRenderer, Mesh, Material[])>();
            readonly List<Object> _made = new List<Object>();

            internal void Remember(SkinnedMeshRenderer r) => _original.Add((r, r.sharedMesh, r.sharedMaterials));
            internal void Own(Object o) => _made.Add(o);

            /// <summary>把標記拿掉（換回原本的網格和材質），做出來的東西刪掉。</summary>
            public void Restore()
            {
                foreach ((SkinnedMeshRenderer r, Mesh mesh, Material[] materials) in _original)
                {
                    if (r == null) continue;
                    r.sharedMesh = mesh;
                    r.sharedMaterials = materials;
                }
                _original.Clear();
                foreach (Object o in _made)
                    if (o != null) Object.Destroy(o);
                _made.Clear();
            }
        }

        static bool NameHas(string name, string[] keywords)
        {
            foreach (string k in keywords)
                if (name.IndexOf(k, StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        /// <summary>
        /// 把這位乘客裙子底下的內層標上顏色（只改這一位：網格是副本，材質多三個標記用的）。
        /// 分塊照範本靜止姿勢的骨頭權重算，和這位乘客現在的姿勢無關。
        /// </summary>
        public static Marking Mark(CharacterBody passenger)
        {
            var presence = passenger.GetComponent<PassengerPresence>();
            PassengerTemplate template = PassengerModelBank.LoadedTemplates.FirstOrDefault(t => t.Id == presence.MasterId);
            Assert.IsNotNull(template, "找不到這位乘客的範本 " + presence.MasterId);
            Animator rest = template.Prefab.GetComponent<Animator>();
            Transform restRoot = template.Prefab.transform;
            Transform lUp = rest.GetBoneTransform(HumanBodyBones.LeftUpperLeg), rUp = rest.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            Transform lLow = rest.GetBoneTransform(HumanBodyBones.LeftLowerLeg), rLow = rest.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            Assert.IsTrue(lUp != null && rUp != null && lLow != null && rLow != null, "範本要有大腿、小腿的骨頭");
            Dictionary<Mesh, SkinnedMeshRenderer> restRenderers = template.Prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Where(r => r.sharedMesh != null).GroupBy(r => r.sharedMesh).ToDictionary(g => g.Key, g => g.First());

            var marking = new Marking { Passenger = passenger, All = passenger.GetComponentsInChildren<Renderer>(true) };
            foreach (SkinnedMeshRenderer r in passenger.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (NameHas(r.name, LiningKeywords)) marking.Lining.Add(r);
                else if (NameHas(r.name, SkirtKeywords) && !NameHas(r.name, NotSkirtKeywords)) marking.Skirt.Add(r);
                if (NameHas(r.name, HemKeywords)) marking.Hem.Add(r);
                if (NameHas(r.name, WaistbandKeywords)) marking.Waistband.Add(r);
            }
            Assert.IsNotEmpty(marking.Lining, $"{presence.MasterId}：找不到裙子底下的內層網格（名稱有 {string.Join("、", LiningKeywords)}）；標記的做法要跟著模型改");
            Assert.IsNotEmpty(marking.Skirt, $"{presence.MasterId}：找不到裙子的網格（名稱有 {string.Join("、", SkirtKeywords)}）");

            // 第一遍：每個內層網格在靜止姿勢的頂點位置（範本根節點的座標）和分類要用的骨頭
            var rested = new List<(SkinnedMeshRenderer r, Vector3[] local, Vector3[] world, int[] side)>();
            float top = float.MinValue;
            foreach (SkinnedMeshRenderer r in marking.Lining)
            {
                Assert.IsTrue(restRenderers.TryGetValue(r.sharedMesh, out SkinnedMeshRenderer restRenderer), $"範本裡找不到「{r.name}」的網格");
                Mesh mesh = r.sharedMesh;
                Vector3[] vertices = mesh.vertices;
                BoneWeight[] weights = mesh.boneWeights;
                Matrix4x4[] bind = mesh.bindposes;
                Transform[] bones = restRenderer.bones;
                var skin = new Matrix4x4[bones.Length];
                var side = new int[bones.Length];
                for (int i = 0; i < bones.Length; i++)
                {
                    skin[i] = bones[i] != null ? bones[i].localToWorldMatrix * bind[i] : Matrix4x4.identity;
                    side[i] = bones[i] == null ? 0 : bones[i] == lUp || bones[i].IsChildOf(lUp) ? 1 : bones[i] == rUp || bones[i].IsChildOf(rUp) ? 2 : 0;
                }
                var world = new Vector3[vertices.Length];
                var local = new Vector3[vertices.Length];
                for (int v = 0; v < vertices.Length; v++)
                {
                    BoneWeight w = weights[v];
                    Vector3 p = skin[w.boneIndex0].MultiplyPoint3x4(vertices[v]) * w.weight0;
                    if (w.weight1 > 0f) p += skin[w.boneIndex1].MultiplyPoint3x4(vertices[v]) * w.weight1;
                    if (w.weight2 > 0f) p += skin[w.boneIndex2].MultiplyPoint3x4(vertices[v]) * w.weight2;
                    if (w.weight3 > 0f) p += skin[w.boneIndex3].MultiplyPoint3x4(vertices[v]) * w.weight3;
                    world[v] = p;
                    local[v] = restRoot.InverseTransformPoint(p);
                    top = Mathf.Max(top, local[v].y);
                }
                rested.Add((r, local, world, side));
            }
            float waistLine = top - 0.04f;

            Material original0 = marking.Lining[0].sharedMaterial;
            float cull = original0 != null && original0.HasProperty("_M_CullMode") ? original0.GetFloat("_M_CullMode") : 0f;
            Material thighMarker = Marker(new Color(1f, 0f, 1f), cull, "大腿");
            Material pelvisMarker = Marker(new Color(0f, 1f, 0f), cull, "骨盆");
            Material waistMarker = Marker(new Color(0f, 0f, 1f), cull, "腰");
            marking.Own(thighMarker);
            marking.Own(pelvisMarker);
            marking.Own(waistMarker);

            foreach ((SkinnedMeshRenderer r, Vector3[] local, Vector3[] world, int[] side) in rested)
            {
                Mesh mesh = r.sharedMesh;
                BoneWeight[] weights = mesh.boneWeights;
                // 0 不標、1 大腿、2 骨盆、3 腰
                var cls = new int[local.Length];
                for (int v = 0; v < local.Length; v++)
                {
                    BoneWeight w = weights[v];
                    float left = 0f, right = 0f, other = 0f;
                    Split(side, w.boneIndex0, w.weight0, ref left, ref right, ref other);
                    Split(side, w.boneIndex1, w.weight1, ref left, ref right, ref other);
                    Split(side, w.boneIndex2, w.weight2, ref left, ref right, ref other);
                    Split(side, w.boneIndex3, w.weight3, ref left, ref right, ref other);
                    int c;
                    if (other >= left + right) c = 2;
                    else
                    {
                        Transform up = left >= right ? lUp : rUp, low = left >= right ? lLow : rLow;
                        Vector3 axis = low.position - up.position;
                        float t = Vector3.Dot(world[v] - up.position, axis) / axis.sqrMagnitude;
                        c = t <= 0.25f ? 2 : t <= 1f ? 1 : 0;
                    }
                    if (c == 2 && local[v].y >= waistLine) c = 3;
                    cls[v] = c;
                }

                int n = mesh.subMeshCount;
                var keep = new List<int>[n];
                var thigh = new List<int>();
                var pelvis = new List<int>();
                var waist = new List<int>();
                for (int s = 0; s < n; s++)
                {
                    keep[s] = new List<int>();
                    int[] idx = mesh.GetTriangles(s);
                    for (int k = 0; k < idx.Length; k += 3)
                    {
                        int c = Mathf.Max(cls[idx[k]], Mathf.Max(cls[idx[k + 1]], cls[idx[k + 2]]));
                        List<int> target = c == 3 ? waist : c == 2 ? pelvis : c == 1 ? thigh : keep[s];
                        target.Add(idx[k]);
                        target.Add(idx[k + 1]);
                        target.Add(idx[k + 2]);
                    }
                    marking.PlainTriangles += keep[s].Count / 3;
                }
                marking.ThighTriangles += thigh.Count / 3;
                marking.PelvisTriangles += pelvis.Count / 3;
                marking.WaistTriangles += waist.Count / 3;

                Mesh marked = Object.Instantiate(mesh);
                marked.name = mesh.name + "【自動測試】標記";
                marked.subMeshCount = n + 3;
                for (int s = 0; s < n; s++) marked.SetTriangles(keep[s], s, false);
                marked.SetTriangles(thigh, n, false);
                marked.SetTriangles(pelvis, n + 1, false);
                marked.SetTriangles(waist, n + 2, false);
                marking.Own(marked);
                marking.Remember(r);
                Material[] materials = r.sharedMaterials;
                var withMarkers = new Material[n + 3];
                for (int s = 0; s < n; s++) withMarkers[s] = s < materials.Length ? materials[s] : null;
                withMarkers[n] = thighMarker;
                withMarkers[n + 1] = pelvisMarker;
                withMarkers[n + 2] = waistMarker;
                r.sharedMesh = marked;
                r.sharedMaterials = withMarkers;
            }
            return marking;
        }

        static void Split(int[] side, int index, float weight, ref float left, ref float right, ref float other)
        {
            if (weight <= 0f) return;
            int s = index >= 0 && index < side.Length ? side[index] : 0;
            if (s == 1) left += weight;
            else if (s == 2) right += weight;
            else other += weight;
        }

        static Material Marker(Color color, float cull, string what)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            Assert.IsNotNull(shader, "找不到 URP 的 Unlit 著色程式（標記用）");
            var m = new Material(shader) { name = "【自動測試】標記・" + what };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Cull", cull);
            return m;
        }

        // ---------------------------------------------------------------- 鏡頭、畫、數

        public static Camera CreateCamera()
        {
            var cam = new GameObject("【自動測試】裙裝低角度檢查的鏡頭").AddComponent<Camera>();
            cam.enabled = false;
            cam.fieldOfView = Fov;
            cam.nearClipPlane = Near;
            cam.farClipPlane = Far;
            cam.aspect = 1f;
            cam.allowMSAA = false;
            cam.allowHDR = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            return cam;
        }

        static Texture2D _read;

        /// <summary>畫一張（不存檔）。回傳的像素到下一次 Render 之前有效。</summary>
        public static NativeArray<Color32> Render(Camera cam)
        {
            if (_read == null) _read = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { name = "【自動測試】裙裝檢查讀回", hideFlags = HideFlags.HideAndDontSave };
            RenderTexture rt = RenderTexture.GetTemporary(Size, Size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture previous = RenderTexture.active;
            try
            {
                cam.aspect = 1f;
                var request = new RenderPipeline.StandardRequest { destination = rt };
                if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
                else
                {
                    cam.targetTexture = rt;
                    cam.Render();
                    cam.targetTexture = null;
                }
                RenderTexture.active = rt;
                _read.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
            }
            return _read.GetPixelData<Color32>(0);
        }

        // 標記是不受光的純色，鏡頭沒有後製、沒有反鋸齒，所以畫出來就是 255 和 0；門檻收在「幾乎是純色」。
        // 2026-12-07 第一次跑用的是女主角那一套給受光貼圖用的寬門檻（例如藍 > 60 而且 > 1.8 倍的紅、綠），
        // 坐姿會把「她的影子落在偏藍的座椅上」算成腰的像素；改成純色之後對照組的總數要和原本一樣（沒有少數）。
        const byte MarkerHigh = 200, MarkerLow = 60;
        public static bool IsGreen(Color32 c) => c.g >= MarkerHigh && c.r <= MarkerLow && c.b <= MarkerLow;
        public static bool IsBlue(Color32 c) => c.b >= MarkerHigh && c.r <= MarkerLow && c.g <= MarkerLow;
        public static bool IsMagenta(Color32 c) => c.r >= MarkerHigh && c.b >= MarkerHigh && c.g <= MarkerLow;

        const byte GreenBit = 1, BlueBit = 2, MagentaBit = 4;

        /// <summary>
        /// 「沒有她」的那一張裡，哪些像素本來就是標記色（每個像素一個位元組：綠 1、藍 2、洋紅 4）。
        /// 整張都沒有標記色時回傳 null（絕大多數的角度都是這樣，不用留整張）。
        /// </summary>
        public static byte[] MaskOf(NativeArray<Color32> pixels)
        {
            byte[] mask = null;
            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 c = pixels[i];
                byte bit = IsGreen(c) ? GreenBit : IsBlue(c) ? BlueBit : IsMagenta(c) ? MagentaBit : (byte)0;
                if (bit == 0) continue;
                if (mask == null) mask = new byte[pixels.Length];
                mask[i] = bit;
            }
            return mask;
        }

        /// <summary>數標記色。without 有給的話只數「有她才出現」的（同一個像素在沒有她的那張不是這個顏色）。</summary>
        public static Counts Count(NativeArray<Color32> with, byte[] without)
        {
            var counts = new Counts();
            for (int i = 0; i < with.Length; i++)
            {
                Color32 c = with[i];
                if (IsGreen(c)) { if (without == null || (without[i] & GreenBit) == 0) counts.Pelvis++; }
                else if (IsBlue(c)) { if (without == null || (without[i] & BlueBit) == 0) counts.Waist++; }
                else if (IsMagenta(c)) { if (without == null || (without[i] & MagentaBit) == 0) counts.Thigh++; }
            }
            return counts;
        }

        /// <summary>鏡頭要擺的位置和方向：以受測者為中心，方位 az（0 是她的正前方）、水平距離 d、離地 h，看向兩髖的中點。</summary>
        public struct Rig
        {
            public Vector3 Center, Forward, Hips;
            public float FloorY;

            public static Rig Of(CharacterBody subject)
            {
                Animator a = subject.Animator;
                Vector3 hips = (a.GetBoneTransform(HumanBodyBones.LeftUpperLeg).position + a.GetBoneTransform(HumanBodyBones.RightUpperLeg).position) / 2f;
                Vector3 forward = subject.transform.forward;
                forward.y = 0f;
                forward.Normalize();
                Vector3 root = subject.transform.position;
                return new Rig
                {
                    // 站著：以腳下為中心；坐著：以臀部為中心（根節點在座位前面）
                    Center = subject.IsSeated ? new Vector3(hips.x, 0f, hips.z) : new Vector3(root.x, 0f, root.z),
                    Forward = forward,
                    Hips = hips,
                    FloorY = root.y,
                };
            }

            public void Place(Camera cam, float distance, float azimuth, float height)
            {
                Vector3 dir = Quaternion.AngleAxis(azimuth, Vector3.up) * Forward;
                Vector3 pos = Center + dir * distance + Vector3.up * (FloorY + height);
                Vector3 look = Hips - pos;
                Quaternion rot = new Vector2(look.x, look.z).magnitude < 0.05f
                    ? Quaternion.LookRotation(look.y >= 0f ? Vector3.up : Vector3.down, Forward)
                    : Quaternion.LookRotation(look.normalized, Vector3.up);
                cam.transform.SetPositionAndRotation(pos, rot);
            }
        }

        /// <summary>
        /// 掃一位受測者現在的姿勢，結果加進 result（每隔幾個角度讓出一幀，Unity 才不會卡住）。
        /// withouts：坐姿用的「沒有她」的畫面快取（同一位受測者、同一組格點可以重複用；null 代表單獨畫、不用比）。
        /// guard：有給的話每個角度都真的套用 VR 的保護再畫再數；沒給（對照組）只數沒有保護的。
        /// </summary>
        public static System.Collections.IEnumerator Sweep(Camera cam, Marking marking, Rig rig, string place, string pose, float[] distances, float[] azimuths, float[] heights,
            VrPassengerClipGuard guard, Dictionary<int, byte[]> withouts, List<Sample> result)
        {
            CharacterBody subject = marking.Passenger;
            var one = new[] { subject };
            string name = Describe(subject);
            int index = 0;
            foreach (float d in distances)
                foreach (float az in (d < 1e-3f ? new[] { 0f } : azimuths))
                    foreach (float h in heights)
                    {
                        if (index > 0 && index % 120 == 0) yield return null;
                        rig.Place(cam, d, az, h);
                        byte[] without = null;
                        if (withouts != null && !withouts.TryGetValue(index, out without))
                        {
                            foreach (Renderer r in marking.All) if (r != null) r.enabled = false;
                            without = MaskOf(Render(cam));
                            foreach (Renderer r in marking.All) if (r != null) r.enabled = true;
                            withouts[index] = without;
                        }
                        index++;
                        var s = new Sample
                        {
                            Subject = name, Pose = pose, Place = place, Standing = !subject.IsSeated, Distance = d, Azimuth = az, Height = h,
                            Range = Vector3.Distance(cam.transform.position, rig.Hips),
                        };
                        s.Open = Count(Render(cam), without);
                        s.Guarded = s.Open;
                        if (guard != null)
                        {
                            guard.Release();
                            guard.Check(one, cam.transform.position);
                            s.Hides = guard.IsHidden(subject);
                            // 被藏起來、而且原本看得到標記的角度：真的再畫一次、再數
                            if (s.Hides) s.Guarded = s.Open.Core + s.Open.Thigh > 0 ? Count(Render(cam), without) : new Counts();
                            guard.Release();
                        }
                        result.Add(s);
                    }
        }

        // ---------------------------------------------------------------- 報告

        public static string Summarize(string title, IEnumerable<Sample> all)
        {
            List<Sample> samples = all.ToList();
            var sb = new StringBuilder();
            List<Sample> desktop = samples.Where(s => s.Desktop).ToList();
            List<Sample> desktopHits = desktop.Where(s => s.Open.Core > 0).ToList();
            List<Sample> guardedHits = samples.Where(s => s.Guarded.Core > 0).ToList();
            List<Sample> openHits = samples.Where(s => s.Open.Core > 0).ToList();
            sb.AppendLine($"## {title}：{samples.Count} 個角度");
            sb.AppendLine($"   桌面到得了的高度（≥ {DesktopMinHeight} m，沒有保護）：{desktop.Count} 個角度，看得到骨盆或腰的 {desktopHits.Count} 個"
                + (desktopHits.Count > 0 ? $"（骨盆 {desktopHits.Count(s => s.Open.Pelvis > 0)} 個、最多 {desktopHits.Max(s => s.Open.Pelvis)} 像素；腰 {desktopHits.Count(s => s.Open.Waist > 0)} 個、最多 {desktopHits.Max(s => s.Open.Waist)} 像素；"
                    + $"實際大小最多約 {desktopHits.Max(s => s.Open.Core * s.PixelCm2):F1} cm²）" : ""));
            sb.AppendLine($"   套用 VR 的保護之後：看得到骨盆或腰的 {guardedHits.Count} 個"
                + (guardedHits.Count > 0 ? $"（骨盆 {guardedHits.Count(s => s.Guarded.Pelvis > 0)} 個、最多 {guardedHits.Max(s => s.Guarded.Pelvis)} 像素；腰 {guardedHits.Count(s => s.Guarded.Waist > 0)} 個、最多 {guardedHits.Max(s => s.Guarded.Waist)} 像素；"
                    + $"實際大小最多約 {guardedHits.Max(s => s.Guarded.Core * s.PixelCm2):F1} cm²、一半的角度不到 {Median(guardedHits.Select(s => s.Guarded.Core * s.PixelCm2)):F1} cm²）" : "")
                + $"；保護會把她藏起來的角度 {samples.Count(s => s.Hides)} 個");
            if (guardedHits.Count > 0)
            {
                sb.AppendLine("   保護之後還看得到的角度，照方位和高度分（個數／最多像素）：");
                foreach (IGrouping<float, Sample> byAz in guardedHits.GroupBy(s => s.Azimuth).OrderBy(g => g.Key))
                    sb.AppendLine($"     方位 {byAz.Key,4:F0}°：" + string.Join("、", byAz.GroupBy(s => s.Height).OrderBy(g => g.Key)
                        .Select(g => $"高 {g.Key:F2}→{g.Count()}／{g.Max(s => s.Guarded.Core)}")));
            }
            sb.AppendLine($"   沒有保護時：看得到骨盆或腰的 {openHits.Count} 個" + (openHits.Count > 0
                ? $"（最多 {openHits.Max(s => s.Open.Core)} 像素；其中保護會藏的 {openHits.Count(s => s.Hides)} 個、腰那一塊的 {openHits.Count(s => s.Open.Waist > 0)} 個）" : ""));
            sb.AppendLine($"   大腿那一塊（只列數字）：沒有保護 {samples.Count(s => s.Open.Thigh > 0)} 個角度、套用保護之後 {samples.Count(s => s.Guarded.Thigh > 0)} 個"
                + $"、桌面的高度 {desktop.Count(s => s.Open.Thigh > 0)} 個");
            foreach (Sample s in guardedHits.OrderByDescending(s => s.Guarded.Core).Take(12))
                sb.AppendLine($"     ✗ 保護之後還看得到：{s.Subject}｜{s.Pose}｜距離 {s.Distance:F2} 方位 {s.Azimuth:F0}° 高 {s.Height:F2}：骨盆 {s.Guarded.Pelvis}、腰 {s.Guarded.Waist} 像素（約 {s.Guarded.Core * s.PixelCm2:F1} cm²）");
            foreach (Sample s in desktopHits.OrderByDescending(s => s.Open.Core).Take(12))
                sb.AppendLine($"     ✗ 桌面的高度看得到：{s.Subject}｜{s.Pose}｜距離 {s.Distance:F2} 方位 {s.Azimuth:F0}° 高 {s.Height:F2}：骨盆 {s.Open.Pelvis}、腰 {s.Open.Waist} 像素（約 {s.Open.Core * s.PixelCm2:F1} cm²）");
            if (openHits.Count > 0)
            {
                // 表格：列＝水平距離，欄＝眼睛高度；格子＝沒有保護時看得到的角度數（最多的像素），後面的 * 代表那一格全部會被保護藏起來
                float[] dists = samples.Select(s => s.Distance).Distinct().OrderBy(x => x).ToArray();
                float[] heights = samples.Select(s => s.Height).Distinct().OrderBy(x => x).ToArray();
                sb.AppendLine("   沒有保護時看得到骨盆或腰的角度數（最多像素）；* ＝這一格全部會被 VR 的保護藏起來");
                sb.AppendLine("     距離＼高 " + string.Join("", heights.Select(h => $"{h,10:F2}")));
                foreach (float d in dists)
                {
                    var line = new StringBuilder($"     {d,7:F2}  ");
                    foreach (float h in heights)
                    {
                        List<Sample> cell = samples.Where(s => Mathf.Approximately(s.Distance, d) && Mathf.Approximately(s.Height, h) && s.Open.Core > 0).ToList();
                        line.Append(cell.Count == 0 ? "         ." : $"{cell.Count,3}({cell.Max(s => s.Open.Core),4}){(cell.All(s => s.Hides) ? "*" : " ")}");
                    }
                    sb.AppendLine(line.ToString());
                }
            }
            return sb.ToString();
        }

        static float Median(IEnumerable<float> values)
        {
            List<float> sorted = values.OrderBy(x => x).ToList();
            return sorted.Count == 0 ? 0f : sorted[sorted.Count / 2];
        }

        /// <summary>診斷用的一行：某一塊（腰）看得到的角度數、總像素、最多的像素。</summary>
        public static string WaistLine(string title, IEnumerable<Sample> all)
        {
            List<Sample> samples = all.ToList();
            List<Sample> hits = samples.Where(s => s.Guarded.Waist > 0).ToList();
            return $"   {title}：{samples.Count} 個角度裡腰看得到的 {hits.Count} 個、總共 {hits.Sum(s => (long)s.Guarded.Waist)} 像素、最多 {(hits.Count > 0 ? hits.Max(s => s.Guarded.Waist) : 0)} 像素；"
                + $"骨盆看得到的 {samples.Count(s => s.Guarded.Pelvis > 0)} 個";
        }

        /// <summary>
        /// 對照組（裙子關掉）的摘要：應該看得到的那些角度裡，有多少真的數得到骨盆（≥ 30 像素）。
        /// 這是在檢查「標記有沒有標到、數不數得到」，不是通過與否的門檻。
        /// </summary>
        public static string SummarizeControl(string title, IEnumerable<Sample> all, out float seenShare)
        {
            List<Sample> samples = all.ToList();
            List<Sample> expected = samples.Where(ControlAngle).ToList();
            int seen = expected.Count(s => s.Open.Pelvis >= 30);
            seenShare = expected.Count > 0 ? seen / (float)expected.Count : 0f;
            return $"## 對照組・{title}（裙子關掉）：{samples.Count} 個角度；應該看得到的 {expected.Count} 個裡（站：低處 ≤ 0.6 m、離她 ≥ 0.3 m；坐：正面到側面、離她 ≥ 0.5 m），"
                + $"數得到骨盆 ≥ 30 像素的 {seen} 個（{seenShare:P0}）；骨盆最多 {(samples.Count > 0 ? samples.Max(s => s.Open.Pelvis) : 0)} 像素、總共 {samples.Sum(s => (long)s.Open.Pelvis)} 像素";
        }

        /// <summary>
        /// 對照組看的角度（裙子關掉的話應該看得到骨盆的）：站姿是鏡頭在低處（≤ 0.6 m）、離她 0.3 m 以上；
        /// 坐姿是正面到側面、離她 0.5 m 以上（從上面看得到大腿根和腰，從下面不一定；背後有椅背或車壁擋著，不算）。
        /// </summary>
        public static bool ControlAngle(Sample s) => s.Standing ? s.Height <= 0.6f && s.Distance >= 0.3f : s.Distance >= 0.5f && Mathf.Abs(s.Azimuth) <= 90f;
    }
}
