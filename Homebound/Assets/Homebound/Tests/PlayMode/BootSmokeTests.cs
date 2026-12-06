using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Runtime;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Characters;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 冒煙測試：Boot 場景能開機，組出車廂、玩家和角色（模型或佔位都可以）。
    /// 過程中只要出現 Debug.LogError，Test Framework 就會判定失敗。
    /// </summary>
    public class BootSmokeTests
    {
        const string BootScene = "Boot";

        /// <summary>等角色出現的上限（真實秒數）。VRM 模型載入可能要好幾秒，所以不用幀數計算。</summary>
        const float MaxSecondsToWait = 30f;

        [UnityTest]
        public IEnumerator Boot_BuildsTrainCarPlayerAndCharacter()
        {
            // 開機時用預設的乘客人數（確認有乘客時也能正常開機）
            PassengerCrowd.DensityOverride = null;
            yield return SceneManager.LoadSceneAsync(BootScene, LoadSceneMode.Single);

            CharacterPresence character = null;
            float deadline = Time.realtimeSinceStartup + MaxSecondsToWait;
            while (character == null && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                character = Object.FindAnyObjectByType<CharacterPresence>();
            }

            Assert.IsNotNull(Object.FindAnyObjectByType<GameRoot>(), "Boot 場景裡沒有 GameRoot");
            Assert.IsNotNull(GameObject.Find("TrainCar"), "沒有組出車廂");
            Assert.IsNotNull(GameObject.Find("Player"), "沒有組出玩家");
            Assert.IsNotNull(character, "沒有組出角色或佔位");
        }
    }
}
