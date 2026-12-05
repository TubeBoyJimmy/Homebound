using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Homebound.Runtime.Characters;

namespace Homebound.Editor
{
    /// <summary>
    /// 用 Quaternius 的動畫片段建立角色共用的 Animator（Character.controller）。
    /// 選單：Homebound → 重建角色 Animator。
    /// 重建時沿用同一個資產檔（GUID 不變），角色定義檔對它的引用不會斷。
    /// </summary>
    public static class CharacterAnimatorBuilder
    {
        public const string ControllerPath = "Assets/Homebound/Animation/Character.controller";
        public const string ClipSourcePath = "Assets/ThirdParty/Quaternius/UniversalAnimationLibrary/UAL1_Standard.fbx";

        /// <summary>每個狀態播哪一個片段。</summary>
        public static readonly (string State, string Clip)[] StateClips =
        {
            (CharacterAnimatorIds.StandIdle, "Idle_Loop"),
            (CharacterAnimatorIds.StandTalk, "Idle_Talking_Loop"),
            (CharacterAnimatorIds.SitEnter, "Sitting_Enter"),
            (CharacterAnimatorIds.SitIdle, "Sitting_Idle_Loop"),
            (CharacterAnimatorIds.SitTalk, "Sitting_Talking_Loop"),
            (CharacterAnimatorIds.SitExit, "Sitting_Exit"),
        };

        /// <summary>切換狀態時的混合時間（秒）。</summary>
        const float BlendSeconds = 0.25f;

        [MenuItem("Homebound/重建角色 Animator")]
        static void BuildFromMenu()
        {
            Selection.activeObject = Build();
        }

        public static AnimatorController Build()
        {
            Dictionary<string, AnimationClip> clips = LoadClips();

            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                EnsureFolder("Assets/Homebound", "Animation");
                controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            }
            Clear(controller);

            controller.AddParameter(CharacterAnimatorIds.SeatedParameter, AnimatorControllerParameterType.Bool);
            controller.AddParameter(CharacterAnimatorIds.TalkingParameter, AnimatorControllerParameterType.Bool);

            // 視線要在 OnAnimatorIK 裡轉頭，Base Layer 必須開 IK Pass
            AnimatorControllerLayer[] layers = controller.layers;
            layers[0].iKPass = true;
            controller.layers = layers;
            AnimatorStateMachine machine = controller.layers[0].stateMachine;

            var states = new Dictionary<string, AnimatorState>();
            for (int i = 0; i < StateClips.Length; i++)
            {
                (string stateName, string clipName) = StateClips[i];
                AnimatorState state = machine.AddState(stateName, new Vector3(300f + 260f * (i % 2), 80f * i));
                state.motion = clips[clipName];
                states[stateName] = state;
            }
            machine.defaultState = states[CharacterAnimatorIds.StandIdle];

            const string Talking = CharacterAnimatorIds.TalkingParameter;
            const string Seated = CharacterAnimatorIds.SeatedParameter;
            AddBool(states[CharacterAnimatorIds.StandIdle], states[CharacterAnimatorIds.StandTalk], Talking, true);
            AddBool(states[CharacterAnimatorIds.StandTalk], states[CharacterAnimatorIds.StandIdle], Talking, false);
            AddBool(states[CharacterAnimatorIds.StandIdle], states[CharacterAnimatorIds.SitEnter], Seated, true);
            AddBool(states[CharacterAnimatorIds.StandTalk], states[CharacterAnimatorIds.SitEnter], Seated, true);
            AddAfterClip(states[CharacterAnimatorIds.SitEnter], states[CharacterAnimatorIds.SitIdle]);
            AddBool(states[CharacterAnimatorIds.SitIdle], states[CharacterAnimatorIds.SitTalk], Talking, true);
            AddBool(states[CharacterAnimatorIds.SitTalk], states[CharacterAnimatorIds.SitIdle], Talking, false);
            AddBool(states[CharacterAnimatorIds.SitIdle], states[CharacterAnimatorIds.SitExit], Seated, false);
            AddBool(states[CharacterAnimatorIds.SitTalk], states[CharacterAnimatorIds.SitExit], Seated, false);
            AddAfterClip(states[CharacterAnimatorIds.SitExit], states[CharacterAnimatorIds.StandIdle]);

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        /// <summary>讀出 FBX 裡所有的動畫片段（名稱已由 QuaterniusImportSettings 去掉「Armature|」）。</summary>
        public static Dictionary<string, AnimationClip> LoadClips()
        {
            var clips = new Dictionary<string, AnimationClip>();
            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(ClipSourcePath))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__", StringComparison.Ordinal))
                    clips[clip.name] = clip;
            }
            if (clips.Count == 0)
                throw new InvalidOperationException($"讀不到動畫片段：{ClipSourcePath}。先把 Quaternius 的 FBX 放在這個路徑。");
            foreach ((string _, string clipName) in StateClips)
            {
                if (!clips.ContainsKey(clipName))
                    throw new InvalidOperationException($"{ClipSourcePath} 裡沒有片段 {clipName}");
            }
            return clips;
        }

        static void Clear(AnimatorController controller)
        {
            controller.parameters = Array.Empty<AnimatorControllerParameter>();
            while (controller.layers.Length > 1) controller.RemoveLayer(controller.layers.Length - 1);
            if (controller.layers.Length == 0) controller.AddLayer("Base Layer");

            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            foreach (ChildAnimatorState child in machine.states) machine.RemoveState(child.state);
            foreach (ChildAnimatorStateMachine child in machine.stateMachines) machine.RemoveStateMachine(child.stateMachine);
            foreach (AnimatorStateTransition t in machine.anyStateTransitions) machine.RemoveAnyStateTransition(t);
            foreach (AnimatorTransition t in machine.entryTransitions) machine.RemoveEntryTransition(t);
        }

        static void AddBool(AnimatorState from, AnimatorState to, string parameter, bool value)
        {
            AnimatorStateTransition t = from.AddTransition(to);
            t.hasExitTime = false;
            t.hasFixedDuration = true;
            t.duration = BlendSeconds;
            t.AddCondition(value ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, parameter);
        }

        /// <summary>片段播完（最後一段和下一個狀態混合）就自動進入下一個狀態。</summary>
        static void AddAfterClip(AnimatorState from, AnimatorState to)
        {
            AnimatorStateTransition t = from.AddTransition(to);
            float length = from.motion != null ? from.motion.averageDuration : 1f;
            t.hasExitTime = true;
            t.exitTime = Mathf.Clamp(1f - BlendSeconds / Mathf.Max(length, 0.01f), 0.5f, 0.98f);
            t.hasFixedDuration = true;
            t.duration = BlendSeconds;
        }

        static void EnsureFolder(string parent, string name)
        {
            string path = parent + "/" + name;
            if (!AssetDatabase.IsValidFolder(path)) AssetDatabase.CreateFolder(parent, name);
        }
    }
}
