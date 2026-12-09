using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Homebound.Runtime.Content;
using TitleRoot = Homebound.Runtime.Menu.TitleRoot;

namespace Homebound.Editor.Menu
{
    /// <summary>
    /// 產生標題場景 <c>Assets/Homebound/Scenes/Title.unity</c>（玩家的入口），加到 Build Settings 的第一個。
    /// 場景照 Boot 的燈光設定（複製一份 Boot，把 GameRoot 換成 TitleRoot）；Boot、Commute、VR 三個場景不動。
    /// 選單：Homebound → 建立標題場景。再跑一次會重建（TitleRoot 的設定回到預設）。
    /// </summary>
    public static class TitleSceneBuilder
    {
        public const string ScenePath = "Assets/Homebound/Scenes/Title.unity";
        public const string BootPath = "Assets/Homebound/Scenes/Boot.unity";
        public const string ContentPath = "Assets/Homebound/Content/ContentLibrary.asset";
        public const string BackgroundLocation = "station_platform";

        [MenuItem("Homebound/建立標題場景（Title.unity）")]
        static void BuildFromMenu()
        {
            Debug.Log(Build());
        }

        /// <summary>建立（或重建）標題場景，回傳做了什麼。Play Mode 中不做。</summary>
        public static string Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "Play Mode 中不能建立場景";
            string previous = EditorSceneManager.GetActiveScene().path;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null && !AssetDatabase.CopyAsset(BootPath, ScenePath))
                return "複製 Boot 場景失敗";

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            foreach (GameObject go in scene.GetRootGameObjects()) Object.DestroyImmediate(go);
            var root = new GameObject("TitleRoot");
            TitleRoot title = root.AddComponent<TitleRoot>();
            var content = AssetDatabase.LoadAssetAtPath<ContentLibrary>(ContentPath);
            title.Configure(content, BackgroundLocation);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AddToBuildSettingsFirst();

            // 回到原本開著的場景（通常是 Boot：PlayMode 測試、手動 Play 都從它開始）
            if (!string.IsNullOrEmpty(previous) && previous != ScenePath) EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
            return $"標題場景：{ScenePath}（內容清單 {(content != null ? "有" : "沒有")}，背景 {BackgroundLocation}）；Build Settings：{string.Join("、", ScenePaths())}";
        }

        /// <summary>把標題場景放到 Build Settings 的第一個（其他場景的順序不變）。</summary>
        public static void AddToBuildSettingsFirst()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == ScenePath);
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        static IEnumerable<string> ScenePaths()
        {
            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes) yield return s.path;
        }
    }
}
