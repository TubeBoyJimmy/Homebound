using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Events;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Save;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 事件結束之後，她的表情回到平常（2026-12-10）：對話裡最後一個 &lt;&lt;face&gt;&gt; 不會一直留在臉上。
    /// 需要她的模型（膠囊沒有臉）：沒有模型時略過。
    /// </summary>
    public class FaceRestPlayTests
    {
        const string Heroine = CharacterIds.Heroine;
        string _savePath;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savePath = System.IO.Path.Combine(Application.temporaryCachePath, "【自動測試】face_rest_" + System.Guid.NewGuid().ToString("N") + ".json");
            SaveSlot.PathOverride = _savePath;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.FindIncludingInactive(Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            if (System.IO.File.Exists(_savePath)) System.IO.File.Delete(_savePath);
            SaveSlot.PathOverride = null;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
        }

        [UnityTest]
        public IEnumerator AfterAnEventEnds_HerFaceGoesBackToNeutral_ButNotWhileSheIsAsleep()
        {
            GameRoot root = Object.FindAnyObjectByType<GameRoot>();
            Assert.IsNotNull(root);
            CharacterActor her = CharacterActor.Find(Heroine);
            if (her == null || her.Face == null || !her.Face.Supports(FaceExpression.Happy)) Assert.Ignore("她沒有模型（膠囊沒有臉），這個測試要她的模型");

            // 一個馬上結束的事件（沒有節點、沒有話題、沒有禮物）：結束之前她在笑
            FlowActivityEvent.PendingNode = string.Empty;
            FlowActivityEvent.PendingActivity = string.Empty;
            FlowActivityEvent.SkipExtras = true;
            Assert.IsTrue(root.Events.TryStartScripted(FlowActivityEvent.Definition, typeof(FlowActivityEvent), DialogueEvent.HeroineMustBePresent, out string why), why);
            her.Face.SetExpression(FaceExpression.Happy);
            float deadline = Time.realtimeSinceStartup + 10f;
            while (root.State.ActiveEvent != null && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsNull(root.State.ActiveEvent, "事件結束了");
            Assert.AreEqual(FaceExpression.Happy, her.Face.Current, "剛結束的那一刻還是笑著的（不會突然變臉）");
            yield return new WaitForSeconds(EventRunner.RestFaceDelaySeconds + 0.5f);
            Assert.AreEqual(FaceExpression.Neutral, her.Face.Current, "過一下子，表情回到平常");

            // 她睡著（眼睛閉著）的時候不動她的表情
            FlowActivityEvent.SkipExtras = true;
            Assert.IsTrue(root.Events.TryStartScripted(FlowActivityEvent.Definition, typeof(FlowActivityEvent), DialogueEvent.HeroineMustBePresent, out why), why);
            her.Face.SetExpression(FaceExpression.Happy);
            if (her.Blink != null) her.Blink.HoldClosed = true;
            deadline = Time.realtimeSinceStartup + 10f;
            while (root.State.ActiveEvent != null && Time.realtimeSinceStartup < deadline) yield return null;
            yield return new WaitForSeconds(EventRunner.RestFaceDelaySeconds + 0.5f);
            if (her.Blink != null)
            {
                Assert.AreEqual(FaceExpression.Happy, her.Face.Current, "睡著的時候表情不動");
                her.Blink.HoldClosed = false;
            }
            her.Face.SetExpression(FaceExpression.Neutral);
        }

        [UnityTest]
        public IEnumerator DialogueSmile_LaughsWithEyesClosedFirst_ThenSmilesWithEyesOpen_UnlessHerFaceChangedMeanwhile()
        {
            CharacterActor her = CharacterActor.Find(Heroine);
            if (her == null || her.Face == null || !her.Face.Supports(FaceExpression.Happy) || !her.Face.Supports(FaceExpression.Relaxed))
                Assert.Ignore("她沒有模型（膠囊沒有臉），這個測試要她的模型");

            // 對話的 <<face Happy>>（DialogueBridge.Face 走的就是這個入口）：先是閉眼的笑
            her.Face.SetDialogueExpression(FaceExpression.Happy);
            Assert.AreEqual(FaceExpression.Happy, her.Face.Current, "先笑");
            Assert.IsTrue(her.Face.HasPendingChange, "排了等一下換成微笑");
            yield return new WaitForSeconds(CharacterFace.DialogueLaughSeconds + 0.4f);
            Assert.AreEqual(FaceExpression.Relaxed, her.Face.Current, "過一下子換成睜著眼的微笑");
            Assert.Greater(her.Face.WeightOf(FaceExpression.Relaxed), 0.9f, "微笑的表情真的送到模型上");
            Assert.Less(her.Face.WeightOf(FaceExpression.Happy), 0.1f, "閉眼的笑退掉了");

            // 笑到一半下一句換了表情：不會被之前排的那一次蓋回去
            her.Face.SetDialogueExpression(FaceExpression.Happy);
            yield return new WaitForSeconds(0.3f);
            her.Face.SetDialogueExpression(FaceExpression.Surprised);
            Assert.IsFalse(her.Face.HasPendingChange, "換了表情，之前排的就不算");
            yield return new WaitForSeconds(CharacterFace.DialogueLaughSeconds + 0.4f);
            Assert.AreEqual(FaceExpression.Surprised, her.Face.Current, "還是後來的那個表情");

            // 直接設表情（拍照的姿勢、除錯）不會自己變
            her.Face.SetExpression(FaceExpression.Happy);
            yield return new WaitForSeconds(CharacterFace.DialogueLaughSeconds + 0.4f);
            Assert.AreEqual(FaceExpression.Happy, her.Face.Current, "直接設的笑不會自己換掉");
            her.Face.SetExpression(FaceExpression.Neutral);
        }
    }
}
