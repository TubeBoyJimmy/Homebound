using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Homebound.Interaction;
using Homebound.VR;
using Homebound.VR.Editor;

namespace Homebound.Tests.VREditor
{
    /// <summary>
    /// 玩家的手的建立器（Homebound/VR/重建玩家的手）：來源的 VRM 找不到時清楚地報錯、不留下半套素材；
    /// 換成別的人形模型（專案裡的 Quaternius 人偶：CC0、Humanoid，骨頭名稱和女主角完全不同）也建得出來，
    /// 骨頭靠 HumanBodyBones 找、prefab 的骨頭名稱和來源無關。輸出到暫時的資料夾，測完刪掉，不動遊戲用的手。
    /// </summary>
    public class PlayerHandBuilderTests
    {
        const string TempFolder = "Assets/【自動測試】玩家的手";
        const string Quaternius = "Assets/ThirdParty/Quaternius/UniversalAnimationLibrary/UAL1_Standard.fbx";

        [TearDown]
        public void TearDown()
        {
            if (AssetDatabase.IsValidFolder(TempFolder)) AssetDatabase.DeleteAsset(TempFolder);
        }

        [Test]
        public void MissingSourceVrm_StopsWithAClearMessage_AndWritesNothing()
        {
            var settings = ScriptableObject.CreateInstance<PlayerHandBuildSettings>();
            try
            {
                settings.sourceVrm = "Characters/【自動測試】不存在的模型.vrm";
                var e = Assert.Throws<FileNotFoundException>(() => PlayerHandBuilder.Build(settings, TempFolder, "HB_TestHands", false));
                StringAssert.Contains("找不到來源的 VRM", e.Message);
                StringAssert.Contains("Heroine.vrm", e.Message, "要說明女主角的模型不進版本控制、要先複製過來");
                Assert.IsFalse(AssetDatabase.IsValidFolder(TempFolder), "報錯時不能留下半套素材");
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void AnyHumanoidModel_CanBeTheSource_BonesFoundByHumanBodyBones()
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Quaternius);
            Assert.IsNotNull(source, Quaternius);
            var settings = ScriptableObject.CreateInstance<PlayerHandBuildSettings>();
            try
            {
                settings.sourceModel = source;
                settings.skinMaterialKeywords = ""; // 人偶只有預設材質：全部的子網格，只靠骨頭權重分出手
                settings.proportions = HandProportions.Identity;
                settings.subdivide = false;
                string report = PlayerHandBuilder.Build(settings, TempFolder, "HB_TestHands", false);
                StringAssert.Contains("Unity 的人形模型", report);
                StringAssert.Contains("數字關卡 通過", report);
                var set = AssetDatabase.LoadAssetAtPath<VrHandAssets>(TempFolder + "/Resources/HB_TestHands.asset");
                Assert.IsNotNull(set, "VrHandAssets");
                Assert.IsTrue(set.HasAllPoses, "七個手勢");
                foreach (HandSide side in new[] { HandSide.Left, HandSide.Right })
                {
                    VrHandModel model = set.Prefab(side);
                    Assert.IsNotNull(model, side + " 的 prefab");
                    Assert.AreEqual(side, model.Side);
                    for (int i = 0; i < HandBones.Count; i++)
                        Assert.AreEqual(HandBones.Name(i, side), model.Bone(i).name, "prefab 的骨頭名稱和來源的名稱無關");
                    Assert.That(model.HandLength, Is.InRange(0.185f, 0.195f), "縮放到手長 19 公分");
                    Assert.IsEmpty(model.GetComponentsInChildren<Collider>(true), "手的外觀不能有碰撞體（R13）");
                    Assert.AreEqual(side == HandSide.Right, model.BackOfHand.x > 0f, "握把座標：右手的手背在 +X、左手的手心在 +X");
                }
                Assert.IsFalse(File.Exists(TempFolder + "/HB_PlayerHand.provenance.json"), "測試不寫來源紀錄");
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }
    }
}
