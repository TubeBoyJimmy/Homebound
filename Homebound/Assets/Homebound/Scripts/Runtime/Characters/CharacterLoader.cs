using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using UnityEngine;
using Homebound.Core;
using UniVRM10;

namespace Homebound.Runtime.Characters
{
    /// <summary>
    /// 依角色定義檔生成角色：從 StreamingAssets 載入 VRM（UniVRM10 的 Vrm10.LoadPathAsync），
    /// 接上人形動畫、視線、眨眼、表情，並檢查授權。
    /// - 定義檔沒通過檢查（例如年齡沒填或小於 20，R1）：不生成，Console 會有錯誤。
    /// - 找不到模型或載入失敗：改放膠囊佔位，讓場景不會空掉。
    /// - 授權不允許性相關用途：照常生成，Console 和除錯面板會有警告。
    /// 同一個模型載入一次再複製（載入快取）延到 M5 有乘客時再做；現在只有一個角色。
    /// </summary>
    public class CharacterLoader : MonoBehaviour
    {
        /// <summary>看角色的人（玩家的攝影機），視線用。</summary>
        public Transform viewer;

        /// <summary>視線、眨眼的隨機種子（純外觀，不影響遊戲結果）。</summary>
        public int seed = 1;

        // ---- 開發者模式的「在遊戲裡試穿」（Scripts/Runtime/DevMode/HeroineTryOn）----

        /// <summary>角色 id → 暫時改用的模型檔（完整路徑）。只在記憶體裡：不存檔、不改定義檔。</summary>
        static readonly Dictionary<string, string> ModelOverrides = new Dictionary<string, string>();

        /// <summary>每次進 Play Mode 清掉（專案關掉了「進 Play Mode 時重新載入程式」，靜態欄位會留著）。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetModelOverrides()
        {
            ModelOverrides.Clear();
        }

        /// <summary>
        /// 開發者模式的試穿：這個角色暫時改用另一個模型檔（完整路徑，可以在 StreamingAssets 以外）。
        /// 之後生成這個角色時都走同一條載入的路（授權、虛化、裙襬封口、表情、眨眼、視線照樣掛上），
        /// 直到 <see cref="ClearModelOverride"/>（開發者模式在換場景、重開遊戲時也會清掉）。沒有設定時，載入的行為和原本一模一樣。
        /// </summary>
        public static void SetModelOverride(string characterId, string fullPath)
        {
            if (string.IsNullOrEmpty(characterId)) throw new ArgumentException("沒有角色 id", nameof(characterId));
            if (string.IsNullOrEmpty(fullPath)) throw new ArgumentException("沒有模型檔的路徑", nameof(fullPath));
            ModelOverrides[characterId] = Path.GetFullPath(fullPath);
        }

        /// <summary>取消試穿的覆寫，回到定義檔的模型。原本有覆寫時回傳 true。</summary>
        public static bool ClearModelOverride(string characterId)
        {
            return characterId != null && ModelOverrides.Remove(characterId);
        }

        /// <summary>這個角色現在的試穿覆寫（完整路徑）；沒有時是 null。</summary>
        public static string ModelOverrideFor(string characterId)
        {
            return characterId != null && ModelOverrides.TryGetValue(characterId, out string path) ? path : null;
        }

        /// <summary>
        /// 這個定義檔現在要載入的模型檔（完整路徑）：有試穿的覆寫時用覆寫；沒有時問 <see cref="ModelPathProvider"/>（衣櫃：今天穿的那一套）；
        /// 都沒有時是 StreamingAssets 底下的 vrmFile。
        /// </summary>
        public static string ModelPathFor(CharacterDefinition definition)
        {
            return ModelOverrideFor(definition.characterId) ?? ProvidedPathFor(definition) ?? Path.Combine(Application.streamingAssetsPath, definition.vrmFile);
        }

        /// <summary>
        /// 生成一個角色，位置和朝向以這個物件為基準。回傳 null 代表沒有生成（定義檔沒通過檢查）。
        /// </summary>
        public async Task<CharacterActor> SpawnAsync(CharacterDefinition definition, Vector3 localPosition, float yawDegrees)
        {
            if (definition == null)
            {
                Debug.LogError("[角色] 沒有角色定義檔，不生成角色");
                return null;
            }
            List<string> problems = definition.Validate();
            if (problems.Count > 0)
            {
                Debug.LogError($"[角色] 角色定義檔「{definition.name}」沒有通過檢查，不生成這個角色：{string.Join("；", problems)}");
                return null;
            }

            string path = ModelPathFor(definition);
            if (ModelOverrideFor(definition.characterId) != null)
                Debug.Log($"[角色] 開發者模式的試穿：{definition.name} 暫時改用 {Path.GetFileName(path)}（換回原本的、換場景或重開遊戲就回到定義檔的模型）");
            if (!File.Exists(path))
            {
                Debug.Log($"[角色] 找不到模型檔 {path}，改用膠囊佔位。");
                return RememberPath(SpawnPlaceholder(definition, localPosition, yawDegrees), path);
            }

            ModelLicense license = null;
            Vrm10Instance instance;
            try
            {
                instance = await Vrm10.LoadPathAsync(path,
                    vrmMetaInformationCallback: (thumbnail, vrm10Meta, vrm0Meta) => license = ModelLicenseReader.From(vrm10Meta, vrm0Meta));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[角色] 模型 {path} 載入失敗：{e.Message}，改用膠囊佔位。");
                return this == null ? null : RememberPath(SpawnPlaceholder(definition, localPosition, yawDegrees), path);
            }
            if (this == null)
            {
                // 載入途中這個物件已被銷毀（例如離開 Play Mode）
                if (instance != null) Destroy(instance.gameObject);
                return null;
            }
            try
            {
                return SetUp(instance, definition, license, path, localPosition, yawDegrees);
            }
            catch (Exception e)
            {
                // 呼叫端通常不會等這個工作完成，例外不在這裡記錄就會無聲消失
                Debug.LogException(e);
                Debug.LogWarning($"[角色] 模型 {path} 載入後設定失敗，改用膠囊佔位。");
                if (instance != null) Destroy(instance.gameObject);
                return RememberPath(SpawnPlaceholder(definition, localPosition, yawDegrees), path);
            }
        }

        CharacterActor SetUp(Vrm10Instance instance, CharacterDefinition definition, ModelLicense license, string modelPath, Vector3 localPosition, float yawDegrees)
        {
            string modelFileName = Path.GetFileName(modelPath);
            // 一定要在移動或旋轉之前建立 Runtime：UniVRM 的控制骨架會記下這時每根骨頭的世界旋轉。
            // 如果等 Vrm10Instance.Start() 才建立（那時已經轉了 180 度），所有動畫都會變成鏡像（2026-12-06 實測）。
            _ = instance.Runtime;

            GameObject go = instance.gameObject;
            go.name = definition.name;
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(0f, yawDegrees, 0f);

            Animator animator = go.GetComponent<Animator>();
            animator.runtimeAnimatorController = definition.animatorController;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // 臉、頭髮、身體每一幀都依「當下的姿勢」重算判斷可見範圍用的外框盒。
            // UniVRM 讀進來的外框盒固定在站姿的位置：她坐下後頭往下移了約 30 公分，盒子卻留在原處，
            // 近看往下看、盒子跑出畫面時，Unity 以為整張臉都在畫面外就不畫了（2026-12-06 你回報的「臉部穿模」）。
            foreach (SkinnedMeshRenderer skinned in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                skinned.updateWhenOffscreen = true;

            var presence = go.AddComponent<CharacterPresence>();
            presence.Configure(definition.characterId, definition.keepOutRadius);
            presence.SetDisplayName(definition.displayName);
            presence.EnsureAimCollider();

            var body = go.AddComponent<CharacterBody>();
            body.Init(animator);
            // 虛化（VR 的鏡頭靠近到她身體裡時她淡出，見 CharacterFade）：要在裙襬封口之前，這時底下的 Renderer 都算模型本身
            CharacterFade.Attach(go);
            // 裙襬封口（R16：VR 可以從低角度往上看；坐下、站起的途中也要遮住，見 SkirtHemCap）
            SkirtHemCap.TryAttach(go, body, animator);
            var face = go.AddComponent<CharacterFace>();
            face.Init(instance);
            var blink = go.AddComponent<CharacterBlink>();
            blink.Init(instance, seed);
            var gaze = go.AddComponent<CharacterGaze>();
            gaze.Init(animator, instance, viewer, seed + 1);

            // 檔名：沒有試穿的覆寫時就是定義檔的 vrmFile 的檔名（和原本一樣）
            List<string> warnings = ModelLicenseReader.Report(license, modelFileName);
            var actor = go.AddComponent<CharacterActor>();
            actor.InitModel(definition, instance, license, warnings, body, face, gaze, blink);
            return NotifyModelLoaded(RememberPath(actor, modelPath));
        }

        CharacterActor SpawnPlaceholder(CharacterDefinition definition, Vector3 localPosition, float yawDegrees)
        {
            // 根物件在腳底（和真的模型一樣），換地點時直接放到出生點就站在地板上；
            // 看得到的膠囊是子物件：寬 0.4、高 1.6 公尺，接近女主角的體型（Unity 預設的膠囊寬 1 公尺、高 2 公尺，在電梯裡會插進牆）
            var root = new GameObject(definition.name + "（佔位）");
            root.transform.SetParent(transform, false);
            root.transform.localPosition = localPosition;
            root.transform.localRotation = Quaternion.Euler(0f, yawDegrees, 0f);
            var capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            capsule.name = "Capsule";
            capsule.transform.SetParent(root.transform, false);
            capsule.transform.localPosition = new Vector3(0f, 0.8f, 0f);
            capsule.transform.localScale = new Vector3(0.4f, 0.8f, 0.4f);
            // 膠囊不是 MToon：虛化只有「完全看不到」（見 CharacterFade）
            CharacterFade.Attach(root);
            var presence = root.AddComponent<CharacterPresence>();
            presence.Configure(definition.characterId, definition.keepOutRadius);
            presence.SetDisplayName(definition.displayName);
            var actor = root.AddComponent<CharacterActor>();
            actor.InitPlaceholder(definition);
            return actor;
        }

        // ---- 第八批（她的造型 Scripts/Runtime/Look）：「模型載入完成」的掛勾。只加了這一段和 SetUp 最後的 NotifyModelLoaded ----

        /// <summary>
        /// 真的模型載入、全部掛好（虛化、裙襬封口、表情、眨眼、視線、CharacterActor）的那一刻通知一次，在她第一次被畫出來之前（膠囊佔位不通知）。
        /// 造型（LookService）用它把選好的顏色換上去。訂閱的程式丟例外時只記在 Console，不影響載入；沒有人訂閱時什麼都不做。
        /// </summary>
        public static event Action<CharacterActor> ModelLoaded;

        /// <summary>每次進 Play Mode 清掉訂閱（專案關掉了「進 Play Mode 時重新載入程式」，靜態的事件會留著上一次的訂閱）。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetModelLoaded()
        {
            ModelLoaded = null;
        }

        static CharacterActor NotifyModelLoaded(CharacterActor actor)
        {
            Action<CharacterActor> handlers = ModelLoaded;
            if (actor == null || handlers == null) return actor;
            foreach (Action<CharacterActor> handler in handlers.GetInvocationList())
            {
                try
                {
                    handler(actor);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            }
            return actor;
        }

        // ---- 第八批 W4-G（她的衣櫃 Scripts/Runtime/Look/LookWardrobe）：「生成之前問一下該用哪個檔」和「這個角色是從哪個檔生成的」。
        // 只加了這一段、ModelPathFor 裡的一個「?? ProvidedPathFor」、SpawnAsync 回傳膠囊的三處包上 RememberPath、SetUp 改收完整路徑並在通知之前 RememberPath ----

        /// <summary>
        /// 沒有試穿的覆寫時，生成之前問一下「這次該用哪個檔」（完整路徑；回傳 null 或空字串＝定義檔的 vrmFile）。
        /// 衣櫃用它讓她穿今天的那一套（開機、換場景、讀檔、開發者模式按「換回原本的」都走這裡）；開發者模式的試穿（<see cref="SetModelOverride"/>）優先。
        /// 丟例外時當作沒有（只記在 Console）。沒有設定時，載入的行為和原本一模一樣。每次進 Play Mode 清掉。
        /// </summary>
        public static Func<CharacterDefinition, string> ModelPathProvider { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetModelPathProvider()
        {
            ModelPathProvider = null;
        }

        static string ProvidedPathFor(CharacterDefinition definition)
        {
            Func<CharacterDefinition, string> provider = ModelPathProvider;
            if (provider == null || definition == null) return null;
            try
            {
                string path = provider(definition);
                return string.IsNullOrEmpty(path) ? null : Path.GetFullPath(path);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                return null;
            }
        }

        /// <summary>每個角色生成時用的模型檔（弱參照：角色刪掉就跟著不見）。</summary>
        static readonly ConditionalWeakTable<CharacterActor, string> SpawnedPaths = new ConditionalWeakTable<CharacterActor, string>();

        /// <summary>
        /// 這個角色生成時用的模型檔（完整路徑；膠囊佔位時是原本想載入的那個檔）。不是這裡生成的角色是 null。
        /// 衣櫃、造型用它認「她現在身上的是哪個檔」（<see cref="ModelPathFor"/> 是「下一次生成要用的檔」，換衣服之前兩個會不一樣）。
        /// </summary>
        public static string ModelPathOf(CharacterActor actor)
        {
            return actor != null && SpawnedPaths.TryGetValue(actor, out string path) ? path : null;
        }

        static CharacterActor RememberPath(CharacterActor actor, string path)
        {
            if (actor == null || string.IsNullOrEmpty(path)) return actor;
            SpawnedPaths.Remove(actor);
            SpawnedPaths.Add(actor, Path.GetFullPath(path));
            return actor;
        }
    }
}
