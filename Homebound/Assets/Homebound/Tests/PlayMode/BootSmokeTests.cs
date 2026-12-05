using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Runtime;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 冒煙測試：Boot 場景能開機，組出車廂、玩家和角色（或佔位）。
    /// 過程中只要出現 Debug.LogError，Test Framework 就會判定失敗。
    /// </summary>
    public class BootSmokeTests
    {
        const string BootScene = "Boot";
        const int MaxFramesToWait = 300;

        [UnityTest]
        public IEnumerator Boot_BuildsTrainCarPlayerAndCharacter()
        {
            yield return SceneManager.LoadSceneAsync(BootScene, LoadSceneMode.Single);

            GameObject character = null;
            for (int frame = 0; frame < MaxFramesToWait && character == null; frame++)
            {
                yield return null;
                character = GameObject.Find("CharacterPlaceholder0");
                if (character == null) character = GameObject.Find("Character0");
            }

            Assert.IsNotNull(Object.FindAnyObjectByType<GameRoot>(), "Boot 場景裡沒有 GameRoot");
            Assert.IsNotNull(GameObject.Find("TrainCar"), "沒有組出車廂");
            Assert.IsNotNull(GameObject.Find("Player"), "沒有組出玩家");
            Assert.IsNotNull(character, "沒有組出角色或佔位");
        }
    }
}
