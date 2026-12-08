using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Homebound.Editor;
using Homebound.Runtime.Characters;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 女主角站著的姿勢（2026-12-08，HeroineStandBuilder）：她有自己的一份「換片段」設定，底下還是角色共用的 Animator，
    /// 只換掉站著待機、站著說話兩個片段；兩個片段都是放鬆的站姿（兩腿不張開、朝正前方、身體不上下晃），
    /// 說話時腿完全不動（一開口腳不會跑）、手臂照說話的動作比劃、頭不會轉到旁邊。
    /// </summary>
    public class HeroineStandTests
    {
        static AnimationClip Load(string path)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            Assert.IsNotNull(clip, $"找不到 {path}（Homebound → 重建女主角的站姿）");
            return clip;
        }

        static AnimationClip Source(string name)
        {
            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(CharacterAnimatorBuilder.ClipSourcePath).OfType<AnimationClip>().FirstOrDefault(c => c.name == name);
            Assert.IsNotNull(clip, "找不到原本的片段 " + name);
            return clip;
        }

        static AnimationCurve Curve(AnimationClip clip, string property)
        {
            AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve(string.Empty, typeof(Animator), property));
            Assert.IsNotNull(curve, $"{clip.name} 沒有曲線 {property}");
            return curve;
        }

        static (float min, float max, float mean) Range(AnimationClip clip, string property)
        {
            AnimationCurve curve = Curve(clip, property);
            float min = float.MaxValue, max = float.MinValue, sum = 0f;
            const int samples = 60;
            for (int i = 0; i < samples; i++)
            {
                float v = curve.Evaluate(clip.length * i / samples);
                min = Mathf.Min(min, v);
                max = Mathf.Max(max, v);
                sum += v;
            }
            return (min, max, sum / samples);
        }

        static bool IsLeg(string muscle)
        {
            return muscle.Contains(" Upper Leg ") || muscle.Contains(" Lower Leg ") || muscle.Contains(" Foot ") || muscle.Contains(" Toes ");
        }

        [Test]
        public void Heroine_UsesHerOwnOverride_OnTopOfTheSharedAnimator()
        {
            var definition = AssetDatabase.LoadAssetAtPath<CharacterDefinition>(HeroineStandBuilder.DefinitionPath);
            Assert.IsNotNull(definition, "找不到女主角的定義檔");
            CollectionAssert.IsEmpty(definition.Validate(), "定義檔要通過檢查");
            var overrides = definition.animatorController as AnimatorOverrideController;
            Assert.IsNotNull(overrides, "女主角用她自己的換片段設定（AnimatorOverrideController）");
            Assert.AreEqual(HeroineStandBuilder.ControllerPath, AssetDatabase.GetAssetPath(overrides));
            var shared = AssetDatabase.LoadAssetAtPath<AnimatorController>(CharacterAnimatorBuilder.ControllerPath);
            Assert.AreSame(shared, overrides.runtimeAnimatorController, "底下還是角色共用的 Animator");

            AnimationClip idle = Load(HeroineStandBuilder.IdlePath), talk = Load(HeroineStandBuilder.TalkPath);
            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            overrides.GetOverrides(pairs);
            Assert.IsNotEmpty(pairs);
            foreach (KeyValuePair<AnimationClip, AnimationClip> pair in pairs)
            {
                if (pair.Key.name == HeroineStandBuilder.IdleSource) Assert.AreSame(idle, pair.Value, "站著待機換成放鬆的站姿");
                else if (pair.Key.name == HeroineStandBuilder.TalkSource) Assert.AreSame(talk, pair.Value, "站著說話換成放鬆站姿的版本");
                else Assert.IsNull(pair.Value, $"{pair.Key.name}：坐下、坐著、站起來照舊，不換");
            }
        }

        [Test]
        public void IdleClip_IsARelaxedLoop_FacingForward_WithoutBobbing()
        {
            AnimationClip clip = Load(HeroineStandBuilder.IdlePath), source = Source(HeroineStandBuilder.IdleSource);
            Assert.IsTrue(clip.humanMotion, "要是人形動畫");
            Assert.IsTrue(clip.isLooping, "要循環");
            Assert.AreEqual(source.length, clip.length, 0.05f, "和原本的待機動作一樣長");
            foreach (string side in new[] { "Left", "Right" })
            {
                (float min, float max, _) = Range(clip, side + " Upper Leg In-Out");
                Assert.Less(max, 0.1f, $"{side}：兩腿沒有張開（原本的待機是 0.22–0.29）");
                Assert.AreEqual(min, max, 1e-4f, $"{side}：腿是固定的");
                Assert.Greater(Range(clip, $"{side}Hand.Index.1 Stretched").min, 0f, $"{side}：手指是放鬆的，不是握拳（握拳是 −0.9）");
                Assert.Less(Range(clip, side + " Arm Down-Up").max, -0.5f, $"{side}：手臂垂在身體兩側");
            }
            Assert.AreEqual(0f, Range(clip, "RootQ.y").max, 1e-4f, "身體朝正前方（原本轉了 17 度）");
            (float low, float high, _) = Range(clip, "RootT.y");
            Assert.AreEqual(HeroineStandBuilder.BodyHeight, low, 1e-4f);
            Assert.AreEqual(low, high, 1e-4f, "身體不上下晃（腿是固定的，一晃腳就離地）");
            (float chestMin, float chestMax, _) = Range(clip, "Chest Front-Back");
            Assert.Greater(chestMax - chestMin, 0.01f, "還是會呼吸（胸口的起伏照原本的待機動作）");
        }

        [Test]
        public void TalkClip_KeepsTheLegsStill_MovesTheArms_AndFacesForward()
        {
            AnimationClip clip = Load(HeroineStandBuilder.TalkPath), idle = Load(HeroineStandBuilder.IdlePath), source = Source(HeroineStandBuilder.TalkSource);
            Assert.IsTrue(clip.humanMotion);
            Assert.IsTrue(clip.isLooping);
            Assert.AreEqual(source.length, clip.length, 0.05f, "和原本的說話動作一樣長");
            int legs = 0;
            foreach (string muscle in HumanTrait.MuscleName.Where(IsLeg))
            {
                (float min, float max, _) = Range(clip, muscle);
                Assert.AreEqual(min, max, 1e-4f, $"{muscle}：說話時腿不動");
                Assert.AreEqual(Range(idle, muscle).min, min, 1e-4f, $"{muscle}：和待機時同一個姿勢（一開口腳不會跑）");
                legs++;
            }
            Assert.Greater(legs, 10);
            Assert.AreEqual(0f, Range(clip, "RootQ.y").max, 1e-4f, "身體朝正前方");
            Assert.AreEqual(0f, Range(clip, "RootT.x").max, 1e-4f);
            (float turnMin, float turnMax, float turnMean) = Range(clip, "Head Turn Left-Right");
            Assert.Less(Mathf.Abs(turnMean), 0.03f, "頭朝正前方（原本的說話動作頭轉了 −0.28，是配身體轉 17 度用的）");
            Assert.Less(turnMax - turnMin, 0.1f);
            (float armMin, float armMax, _) = Range(clip, "Left Arm Down-Up");
            Assert.Greater(armMax - armMin, 0.1f, "手臂有在比劃");
            Assert.Less(Range(clip, "Left Forearm Stretch").max, 0.5f, "前臂是抬起來的（垂著是 0.84）");
            Assert.Greater(Range(clip, "LeftHand.Index.1 Stretched").min, 0f, "手是張開的");
        }
    }
}
