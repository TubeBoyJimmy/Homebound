using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Homebound.Editor;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Content;
using Homebound.Runtime.Passengers;

namespace Homebound.Tests.EditMode
{
    /// <summary>
    /// 乘客站著的姿勢（2026-12-07，PassengerStandClipBuilder）：目錄裡男女各有三個放鬆站姿的片段，是人形動畫、會循環、
    /// 和原本的待機動作一樣長；手指是放鬆的（不是握拳）、兩腿沒有張開、身體朝正前方。
    /// 角色共用的 Animator 沒有被改（Stand_Idle 還是原本的 Idle_Loop，女主角照舊）。
    /// </summary>
    public class PassengerStandClipTests
    {
        const string LibraryPath = "Assets/Homebound/Content/ContentLibrary.asset";

        static PassengerCatalog Catalog()
        {
            var library = AssetDatabase.LoadAssetAtPath<ContentLibrary>(LibraryPath);
            Assert.IsNotNull(library);
            Assert.IsNotNull(library.passengerCatalog, "內容清單要指定乘客目錄");
            return library.passengerCatalog;
        }

        static AnimationClip SourceIdle()
        {
            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(CharacterAnimatorBuilder.ClipSourcePath)
                .OfType<AnimationClip>().FirstOrDefault(c => c.name == CharacterAnimatorIds.StandIdleClip);
            Assert.IsNotNull(clip, "找不到原本的待機動作");
            return clip;
        }

        static float First(AnimationClip clip, string property)
        {
            AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve(string.Empty, typeof(Animator), property));
            Assert.IsNotNull(curve, $"{clip.name} 沒有曲線 {property}");
            return curve.Evaluate(0f);
        }

        [Test]
        public void Catalog_HasRelaxedStandClips_ForBothSexes()
        {
            PassengerCatalog catalog = Catalog();
            AnimationClip source = SourceIdle();
            foreach (PassengerSex sex in new[] { PassengerSex.Female, PassengerSex.Male })
            {
                List<AnimationClip> clips = catalog.StandClips(sex);
                Assert.AreEqual(3, clips.Count, $"{sex}：三種站姿（放鬆、重心偏左、重心偏右）");
                CollectionAssert.AllItemsAreNotNull(clips);
                CollectionAssert.AllItemsAreUnique(clips);
                foreach (AnimationClip clip in clips)
                {
                    Assert.IsTrue(clip.humanMotion, $"{clip.name} 要是人形動畫（每個母版都能用）");
                    Assert.IsTrue(clip.isLooping, $"{clip.name} 要循環");
                    Assert.AreEqual(source.length, clip.length, 0.01f, $"{clip.name} 和原本的待機動作一樣長");
                    // 放鬆：手指不是握拳（握拳是 −0.9，伸直是 0.67）、手臂垂下來（T 字是 0.4）、兩腿沒有張開（原本 0.21–0.24）
                    foreach (string hand in new[] { "LeftHand", "RightHand" })
                        Assert.Greater(First(clip, hand + ".Index.1 Stretched"), -0.2f, $"{clip.name}：手指要放鬆，不是握拳");
                    foreach (string side in new[] { "Left", "Right" })
                    {
                        Assert.Less(First(clip, side + " Arm Down-Up"), -0.5f, $"{clip.name}：手臂垂在身體兩側");
                        Assert.Less(Mathf.Abs(First(clip, side + " Upper Leg In-Out")), 0.1f, $"{clip.name}：兩腿沒有張開");
                        Assert.Greater(First(clip, side + " Lower Leg Stretch"), 0.8f, $"{clip.name}：膝蓋差不多是直的");
                    }
                    // 身體朝正前方（原本轉了 17 度：RootQ.y 0.146）
                    Assert.AreEqual(0f, First(clip, "RootQ.y"), 1e-4f, $"{clip.name}：身體朝正前方");
                    Assert.AreEqual(1f, First(clip, "RootQ.w"), 0.01f);
                    // 站直時身體中心比原本蹲著的待機高
                    Assert.Greater(First(clip, "RootT.y"), First(source, "RootT.y") + 0.02f, $"{clip.name}：站直");
                }
                // 第一個是兩腳平均站的（量身高用）；另外兩個重心偏一邊、互為左右相反
                Assert.AreEqual(0f, First(clips[0], "RootT.x"), 1e-4f);
                Assert.AreEqual(First(clips[1], "RootT.x"), -First(clips[2], "RootT.x"), 1e-4f, "重心偏左、偏右互為相反");
                Assert.AreNotEqual(0f, First(clips[1], "RootT.x"));
            }
        }

        [Test]
        public void StandClips_KeepTheBreathing_OfTheOriginalIdle()
        {
            AnimationClip source = SourceIdle();
            AnimationClip clip = Catalog().StandClips(PassengerSex.Male)[0];
            AnimationCurve chest = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve(string.Empty, typeof(Animator), "Chest Front-Back"));
            AnimationCurve original = AnimationUtility.GetEditorCurve(source, EditorCurveBinding.FloatCurve(string.Empty, typeof(Animator), "Chest Front-Back"));
            float range = chest.keys.Max(k => k.value) - chest.keys.Min(k => k.value);
            float originalRange = original.keys.Max(k => k.value) - original.keys.Min(k => k.value);
            Assert.Greater(range, originalRange * 0.5f, "胸口還是會起伏（呼吸）");
            Assert.AreEqual(chest.Evaluate(0f), chest.Evaluate(clip.length), 1e-4f, "循環時頭尾接得起來");
        }

        [Test]
        public void SharedCharacterController_IsUntouched()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(CharacterAnimatorBuilder.ControllerPath);
            Assert.IsNotNull(controller);
            AnimatorState stand = controller.layers[0].stateMachine.states.Select(s => s.state).First(s => s.name == CharacterAnimatorIds.StandIdle);
            Assert.AreEqual(CharacterAnimatorIds.StandIdleClip, stand.motion.name,
                "角色共用的 Animator 的 Stand_Idle 還是原本的待機動作（放鬆的站姿只給乘客，用 AnimatorOverrideController 換）");
        }
    }
}
