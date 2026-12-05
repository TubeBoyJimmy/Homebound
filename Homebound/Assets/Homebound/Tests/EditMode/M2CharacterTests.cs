using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Editor;
using Homebound.Runtime.Characters;
using UniGLTF.Extensions.VRMC_vrm;
using UniVRM10.Migration;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// M2 驗收（DESIGN.md §5）中不需要執行遊戲的部分：
    /// 角色定義檔與年齡驗證（R1）、模型授權檢查、Quaternius 動畫的匯入結果、角色 Animator 的結構。
    /// </summary>
    public class M2CharacterTests
    {
        /// <summary>女主角定義檔；Boot 場景的 GameRoot 直接引用它。</summary>
        const string HeroineAssetPath = "Assets/Homebound/Characters/Heroine.asset";

        readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void DestroyCreated()
        {
            foreach (Object o in _created) Object.DestroyImmediate(o);
            _created.Clear();
        }

        CharacterDefinition MakeDefinition(int age)
        {
            var definition = ScriptableObject.CreateInstance<CharacterDefinition>();
            definition.name = "測試角色";
            definition.characterId = "test-character";
            definition.age = age;
            definition.animatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(CharacterAnimatorBuilder.ControllerPath);
            _created.Add(definition);
            return definition;
        }

        // ---- 角色定義檔（R1） ----

        [Test]
        public void R1_DefinitionWithoutAge_IsRejected()
        {
            List<string> problems = MakeDefinition(0).Validate();
            Assert.IsTrue(problems.Any(p => p.Contains("R1") && p.Contains("沒有填年齡")), string.Join("\n", problems));
        }

        [Test]
        public void R1_DefinitionUnder20_IsRejected()
        {
            List<string> problems = MakeDefinition(19).Validate();
            Assert.IsTrue(problems.Any(p => p.Contains("R1") && p.Contains("19")), string.Join("\n", problems));
        }

        [Test]
        public void R1_DefinitionAged20_Passes()
        {
            CollectionAssert.IsEmpty(MakeDefinition(20).Validate());
        }

        [Test]
        public void Definition_WithoutAnimator_IsRejected()
        {
            CharacterDefinition definition = MakeDefinition(24);
            definition.animatorController = null;
            Assert.IsTrue(definition.Validate().Any(p => p.Contains("Animator")));
        }

        [Test]
        public void HeroineDefinition_IsAdult_AndPassesValidation()
        {
            var heroine = AssetDatabase.LoadAssetAtPath<CharacterDefinition>(HeroineAssetPath);
            Assert.IsNotNull(heroine, "找不到女主角定義檔 " + HeroineAssetPath);
            Assert.AreEqual(CharacterIds.Heroine, heroine.characterId);
            Assert.AreEqual(24, heroine.age);
            CollectionAssert.IsEmpty(heroine.Validate());
        }

        [Test]
        public void Validator_NamesTheDefinitionThatFailed()
        {
            List<string> problems = CharacterDefinitionValidator.FindProblems(new[] { MakeDefinition(17) });
            Assert.AreEqual(1, problems.Count, string.Join("\n", problems));
            StringAssert.StartsWith("測試角色：", problems[0]);
            StringAssert.Contains("R1", problems[0]);
        }

        [Test]
        public void Validator_EveryDefinitionInTheProjectPasses()
        {
            // 有任何一個沒通過，進入 Play Mode 就會被擋下來
            List<CharacterDefinition> all = CharacterDefinitionValidator.LoadAll();
            Assert.IsTrue(all.Count >= 1, "專案裡應該至少有女主角的定義檔");
            CollectionAssert.IsEmpty(CharacterDefinitionValidator.FindProblems(all));
        }

        // ---- 模型授權 ----

        [Test]
        public void License_Vrm0_SexualUsageDisallowed_Warns()
        {
            ModelLicense license = ModelLicenseReader.From(null, new Vrm0Meta { title = "A", sexualUsage = false });
            Assert.AreEqual("VRM 0.x", license.format);
            Assert.AreEqual(LicensePermission.NotAllowed, license.sexualUsage);
            List<string> warnings = ModelLicenseRules.Warnings(license, "a.vrm");
            Assert.AreEqual(1, warnings.Count);
            StringAssert.Contains("不允許性相關用途", warnings[0]);
        }

        [Test]
        public void License_Vrm0_SexualUsageAllowed_NoWarning()
        {
            ModelLicense license = ModelLicenseReader.From(null,
                new Vrm0Meta { title = "A", sexualUsage = true, allowedUser = AllowedUser.Everyone });
            Assert.AreEqual(LicensePermission.Allowed, license.sexualUsage);
            Assert.AreEqual("所有人", license.allowedUsers);
            CollectionAssert.IsEmpty(ModelLicenseRules.Warnings(license, "a.vrm"));
        }

        [Test]
        public void License_Vrm1_SexualUsageMissingOrFalse_Warns()
        {
            foreach (bool? value in new bool?[] { null, false })
            {
                ModelLicense license = ModelLicenseReader.From(new Meta { Name = "B", AllowExcessivelySexualUsage = value }, null);
                Assert.AreEqual("VRM 1.0", license.format);
                Assert.AreEqual(LicensePermission.NotAllowed, license.sexualUsage, $"值是 {value}");
                Assert.AreEqual(1, ModelLicenseRules.Warnings(license, "b.vrm").Count);
            }
        }

        [Test]
        public void License_Vrm1_SexualUsageAllowed_NoWarning()
        {
            ModelLicense license = ModelLicenseReader.From(
                new Meta { Name = "B", AllowExcessivelySexualUsage = true, AvatarPermission = AvatarPermissionType.onlyAuthor }, null);
            Assert.AreEqual(LicensePermission.Allowed, license.sexualUsage);
            Assert.AreEqual("只有作者", license.allowedUsers);
            CollectionAssert.IsEmpty(ModelLicenseRules.Warnings(license, "b.vrm"));
        }

        [Test]
        public void License_NoMeta_WarnsThatItCannotBeRead()
        {
            Assert.IsNull(ModelLicenseReader.From(null, null));
            List<string> warnings = ModelLicenseRules.Warnings(null, "c.vrm");
            Assert.AreEqual(1, warnings.Count);
            StringAssert.Contains("讀不到授權資訊", warnings[0]);
        }

        [Test]
        public void License_Report_WritesTheWarningToTheConsole()
        {
            LogAssert.Expect(LogType.Warning, new Regex(@"\[授權\] d\.vrm：授權不允許性相關用途"));
            List<string> warnings = ModelLicenseReader.Report(new ModelLicense { sexualUsage = LicensePermission.NotAllowed }, "d.vrm");
            Assert.AreEqual(1, warnings.Count);
        }

        // ---- Quaternius 動畫素材 ----

        [Test]
        public void Quaternius_ImportSettings_OnlyApplyInsideItsFolder()
        {
            Assert.IsTrue(QuaterniusImportSettings.Applies(CharacterAnimatorBuilder.ClipSourcePath));
            Assert.IsFalse(QuaterniusImportSettings.Applies("Assets/Other/UAL1_Standard.fbx"));
            Assert.IsFalse(QuaterniusImportSettings.Applies("Assets/ThirdParty/Quaternius/UniversalAnimationLibrary/License.txt"));
            Assert.AreEqual("Idle_Loop", QuaterniusImportSettings.CleanClipName("Armature|Idle_Loop"));
            Assert.IsTrue(QuaterniusImportSettings.IsLoopClip("Sitting_Idle_Loop"));
            Assert.IsFalse(QuaterniusImportSettings.IsLoopClip("Sitting_Enter"));
        }

        [Test]
        public void Quaternius_LicenseFile_IsCC0()
        {
            var license = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/ThirdParty/Quaternius/UniversalAnimationLibrary/License.txt");
            Assert.IsNotNull(license, "授權檔要跟著素材");
            StringAssert.Contains("CC0 1.0 Universal", license.text);
        }

        [Test]
        public void Quaternius_Fbx_IsHumanoidWithAValidAvatar()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(CharacterAnimatorBuilder.ClipSourcePath);
            Assert.IsNotNull(importer, "找不到 " + CharacterAnimatorBuilder.ClipSourcePath);
            Assert.AreEqual(ModelImporterAnimationType.Human, importer.animationType);
            Assert.IsTrue(importer.bakeAxisConversion);
            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(CharacterAnimatorBuilder.ClipSourcePath).OfType<Avatar>().FirstOrDefault();
            Assert.IsNotNull(avatar);
            Assert.IsTrue(avatar.isValid && avatar.isHuman, "Avatar 應該是有效的人形");
        }

        [Test]
        public void Quaternius_Clips_AreHumanMotion_AndLoopExactlyWhenNamedLoop()
        {
            Dictionary<string, AnimationClip> clips = CharacterAnimatorBuilder.LoadClips();
            Assert.AreEqual(43, clips.Count, "UAL Standard 有 43 個片段");
            foreach (AnimationClip clip in clips.Values)
            {
                Assert.IsTrue(clip.isHumanMotion, clip.name + " 應該是人形動畫");
                Assert.AreEqual(clip.name.EndsWith("_Loop"), clip.isLooping, clip.name + " 的循環設定");
                Assert.IsFalse(clip.name.Contains("|"), clip.name + " 應該去掉 Armature| 前綴");
            }
        }

        // ---- 角色 Animator ----

        static AnimatorController LoadController()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(CharacterAnimatorBuilder.ControllerPath);
            Assert.IsNotNull(controller, "找不到 " + CharacterAnimatorBuilder.ControllerPath);
            return controller;
        }

        static AnimatorState FindState(AnimatorController controller, string name)
        {
            AnimatorState state = controller.layers[0].stateMachine.states.Select(s => s.state).FirstOrDefault(s => s.name == name);
            Assert.IsNotNull(state, "找不到狀態 " + name);
            return state;
        }

        [Test]
        public void Animator_HasEveryStateWithItsClip_TheParameters_AndIkPass()
        {
            AnimatorController controller = LoadController();
            Assert.IsTrue(controller.layers[0].iKPass, "視線和併腿要用 IK，Base Layer 要開 IK Pass");
            Assert.AreEqual(CharacterAnimatorIds.StandIdle, controller.layers[0].stateMachine.defaultState.name);
            foreach ((string state, string clip) in CharacterAnimatorBuilder.StateClips)
                Assert.AreEqual(clip, FindState(controller, state).motion.name, state);
            foreach (string parameter in new[] { CharacterAnimatorIds.SeatedParameter, CharacterAnimatorIds.TalkingParameter })
            {
                AnimatorControllerParameter p = controller.parameters.FirstOrDefault(x => x.name == parameter);
                Assert.IsNotNull(p, parameter);
                Assert.AreEqual(AnimatorControllerParameterType.Bool, p.type);
            }
        }

        [Test]
        public void Animator_SitsDownAndStandsUpThroughTheEnterAndExitClips()
        {
            AnimatorController controller = LoadController();
            AssertTransition(FindState(controller, CharacterAnimatorIds.StandIdle), CharacterAnimatorIds.SitEnter,
                CharacterAnimatorIds.SeatedParameter, AnimatorConditionMode.If);
            AssertAfterClip(FindState(controller, CharacterAnimatorIds.SitEnter), CharacterAnimatorIds.SitIdle);
            AssertTransition(FindState(controller, CharacterAnimatorIds.SitIdle), CharacterAnimatorIds.SitExit,
                CharacterAnimatorIds.SeatedParameter, AnimatorConditionMode.IfNot);
            AssertAfterClip(FindState(controller, CharacterAnimatorIds.SitExit), CharacterAnimatorIds.StandIdle);
            AssertTransition(FindState(controller, CharacterAnimatorIds.SitIdle), CharacterAnimatorIds.SitTalk,
                CharacterAnimatorIds.TalkingParameter, AnimatorConditionMode.If);
        }

        static void AssertTransition(AnimatorState from, string to, string parameter, AnimatorConditionMode mode)
        {
            AnimatorStateTransition t = from.transitions.FirstOrDefault(x => x.destinationState.name == to);
            Assert.IsNotNull(t, $"{from.name} → {to}");
            Assert.IsFalse(t.hasExitTime, $"{from.name} → {to} 應該立刻切換");
            Assert.IsTrue(t.conditions.Any(c => c.parameter == parameter && c.mode == mode), $"{from.name} → {to} 的條件");
        }

        static void AssertAfterClip(AnimatorState from, string to)
        {
            AnimatorStateTransition t = from.transitions.FirstOrDefault(x => x.destinationState.name == to);
            Assert.IsNotNull(t, $"{from.name} → {to}");
            Assert.IsTrue(t.hasExitTime, $"{from.name} 播完才進入 {to}");
        }

        // ---- 眨眼 ----

        [Test]
        public void Blink_Curve_ClosesHoldsThenOpens()
        {
            Assert.AreEqual(0f, CharacterBlink.Curve(0f), 1e-4f);
            Assert.AreEqual(1f, CharacterBlink.Curve(0.06f), 1e-4f);
            Assert.AreEqual(1f, CharacterBlink.Curve(0.09f), 1e-4f);
            Assert.AreEqual(0f, CharacterBlink.Curve(0.25f), 1e-4f);
        }
    }
}
