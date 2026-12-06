using System;
using UnityEngine;
using Homebound.Runtime.Locations;
using Object = UnityEngine.Object;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 地點測試的共用工具（M5）：不開 Boot 場景，直接在原點建出一個地點，用來跑 <see cref="LocationAudit"/>、量東西的位置。
    /// 用完記得 <c>Object.Destroy(root.gameObject)</c>（或在 TearDown 呼叫 <see cref="DestroyAllLocations"/>）。
    /// </summary>
    public static class LocationTestUtil
    {
        /// <summary>建一個地點：先掛建造器（可以先設定它），再掛 LocationRoot，啟用時就會建好。</summary>
        public static LocationRoot BuildStandalone<TBuilder>(Action<TBuilder> configure = null, LocationDefinition definition = null)
            where TBuilder : LocationBuilder
        {
            var go = new GameObject("【自動測試】Location: " + typeof(TBuilder).Name);
            go.SetActive(false);
            TBuilder builder = go.AddComponent<TBuilder>();
            configure?.Invoke(builder);
            LocationRoot root = go.AddComponent<LocationRoot>();
            if (definition != null) root.SetDefinition(definition);
            go.SetActive(true);
            return root;
        }

        /// <summary>從專案讀一個資產（例如地點定義檔）。只能在 Editor 裡用（PlayMode 測試都在 Editor 裡跑）。</summary>
        public static T LoadAsset<T>(string assetPath) where T : Object
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<T>(assetPath);
#else
            return null;
#endif
        }

        /// <summary>
        /// 清掉前一個測試留下的遊戲物件（Boot 場景的玩家、女主角、車廂……）。獨立建地點的測試要先清掉，
        /// 不然留下來的碰撞體會干擾檢查（例如女主角的膠囊被當成擋路的東西）。
        /// 只刪「掛著本專案元件」的根物件和光源、鏡頭：測試執行器自己的物件（在第一個測試之前就在場景裡）不能刪，
        /// 刪了整個測試會停在原地（2026-12-06 遇過）。
        /// </summary>
        public static void ClearScene()
        {
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
            {
                UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) continue;
                foreach (GameObject go in scene.GetRootGameObjects())
                    if (IsGameObjectFromTheGame(go)) Object.DestroyImmediate(go);
            }
        }

        static bool IsGameObjectFromTheGame(GameObject go)
        {
            foreach (Component c in go.GetComponentsInChildren<Component>(true))
            {
                if (c == null) continue;
                string assembly = c.GetType().Assembly.GetName().Name;
                if (assembly.Contains("TestRunner") || assembly.StartsWith("nunit")) return false; // 測試執行器
                if (assembly.StartsWith("Homebound")) return true;
            }
            // Boot 場景以外，前一個測試直接建的光源或鏡頭也清掉
            return go.GetComponentInChildren<Light>(true) != null || go.GetComponentInChildren<Camera>(true) != null
                || go.GetComponentInChildren<Collider>(true) != null;
        }

        public static void DestroyAllLocations()
        {
            foreach (LocationRoot root in Object.FindObjectsByType<LocationRoot>(FindObjectsInactive.Include))
                Object.DestroyImmediate(root.gameObject);
        }
    }
}
