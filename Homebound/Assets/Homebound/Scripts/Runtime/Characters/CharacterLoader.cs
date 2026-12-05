using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UniVRM10;

namespace Homebound.Runtime.Characters
{
    /// <summary>
    /// 從 StreamingAssets 載入 VRM 角色（UniVRM10 的 Vrm10.LoadPathAsync）。
    /// 找不到模型或載入失敗時改放膠囊佔位，讓場景不會空掉。
    /// 載入後（或佔位）都會加上 CharacterPresence：準心對得到、玩家走不進她的範圍。
    /// M2 會補上：載入快取、VRM 授權檢查、角色定義檔與年齡驗證（R1）、動畫與視線。
    /// </summary>
    public class CharacterLoader : MonoBehaviour
    {
        /// <summary>相對於 StreamingAssets 的模型路徑。把女主角模型放在這裡，就會取代佔位。</summary>
        public string fileName = "Characters/Heroine.vrm";
        public Vector3[] positions = new Vector3[0];
        public Transform parent;

        void Start()
        {
            _ = LoadAll();
        }

        async Task LoadAll()
        {
            string path = Path.Combine(Application.streamingAssetsPath, fileName);
            if (!File.Exists(path))
            {
                Debug.Log($"[Characters] 找不到模型檔 {path}，改用膠囊佔位。");
                SpawnPlaceholders(0);
                return;
            }

            for (int i = 0; i < positions.Length; i++)
            {
                try
                {
                    Vrm10Instance instance = await Vrm10.LoadPathAsync(path);
                    if (this == null) return; // 載入途中物件已被銷毀（例如離開 Play Mode）

                    GameObject go = instance.gameObject;
                    go.name = $"Character{i}";
                    go.transform.SetParent(parent, false);
                    go.transform.localPosition = positions[i];
                    // VRM 預設面向 +Z；轉 180 度，面向車廂中央的玩家起點
                    go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

                    var presence = go.AddComponent<CharacterPresence>();
                    presence.EnsureAimCollider();
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning($"[Characters] 第 {i} 個模型載入失敗：{e.Message}，剩下的改用膠囊佔位。");
                    SpawnPlaceholders(i);
                    return;
                }
            }
        }

        void SpawnPlaceholders(int startIndex)
        {
            for (int i = startIndex; i < positions.Length; i++)
            {
                var capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                capsule.name = $"CharacterPlaceholder{i}";
                capsule.transform.SetParent(parent, false);
                // 膠囊高 2 公尺、軸心在中間，往上抬 1 公尺才會站在地板上
                capsule.transform.localPosition = positions[i] + Vector3.up;
                capsule.AddComponent<CharacterPresence>();
            }
        }
    }
}
