using System;
using System.Collections.Generic;
using System.IO;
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

            string path = Path.Combine(Application.streamingAssetsPath, definition.vrmFile);
            if (!File.Exists(path))
            {
                Debug.Log($"[角色] 找不到模型檔 {path}，改用膠囊佔位。");
                return SpawnPlaceholder(definition, localPosition, yawDegrees);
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
                return this == null ? null : SpawnPlaceholder(definition, localPosition, yawDegrees);
            }
            if (this == null)
            {
                // 載入途中這個物件已被銷毀（例如離開 Play Mode）
                if (instance != null) Destroy(instance.gameObject);
                return null;
            }
            try
            {
                return SetUp(instance, definition, license, localPosition, yawDegrees);
            }
            catch (Exception e)
            {
                // 呼叫端通常不會等這個工作完成，例外不在這裡記錄就會無聲消失
                Debug.LogException(e);
                Debug.LogWarning($"[角色] 模型 {path} 載入後設定失敗，改用膠囊佔位。");
                if (instance != null) Destroy(instance.gameObject);
                return SpawnPlaceholder(definition, localPosition, yawDegrees);
            }
        }

        CharacterActor SetUp(Vrm10Instance instance, CharacterDefinition definition, ModelLicense license, Vector3 localPosition, float yawDegrees)
        {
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

            List<string> warnings = ModelLicenseReader.Report(license, Path.GetFileName(definition.vrmFile));
            var actor = go.AddComponent<CharacterActor>();
            actor.InitModel(definition, instance, license, warnings, body, face, gaze, blink);
            return actor;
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
    }
}
