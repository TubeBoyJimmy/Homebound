using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UniVRM10;

namespace ChikanTrain.Npc
{
    /// Phase 3：運行時載入 VRM 角色取代膠囊佔位（UniVRM10 Vrm10.LoadPathAsync，
    /// vrm.dev runtime-import 文件：回傳 Vrm10Instance，其本身即模型根節點；0.x 模型自動 migrate）。
    /// 載入失敗時退回膠囊佔位，避免場景空掉。
    public class VrmCharacterSpawner : MonoBehaviour
    {
        public string fileName = "Characters/AliciaSolid.vrm";
        public Vector3[] positions;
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
                Debug.Log($"[Vrm] 找不到模型檔：{path}，改用膠囊佔位。");
                SpawnFallback();
                return;
            }

            for (int i = 0; i < positions.Length; i++)
            {
                try
                {
                    Vrm10Instance instance = await Vrm10.LoadPathAsync(path);
                    GameObject go = instance.gameObject;
                    go.name = $"Npc{i}";
                    go.transform.SetParent(parent, true);
                    go.transform.localPosition = positions[i];
                    // VRM 預設面向 +Z（背對玩家）；轉 180 度面向玩家
                    go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                    go.AddComponent<NpcController>();
                    Debug.Log($"[Vrm] Npc{i} 已載入（{go.name}）。");
                }
                catch (System.Exception e)
                {
                    Debug.Log($"[Vrm] 第{i}個載入失敗：{e.Message}，改用膠囊佔位。");
                    SpawnFallback();
                    return;
                }
            }
        }

        void SpawnFallback()
        {
            for (int i = 0; i < positions.Length; i++)
            {
                var npc = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                npc.name = $"Npc{i}";
                npc.transform.SetParent(parent, false);
                npc.transform.localPosition = positions[i];
                npc.AddComponent<NpcController>();
            }
        }
    }
}