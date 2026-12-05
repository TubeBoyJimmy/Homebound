using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Homebound.Runtime.Characters;

namespace Homebound.Editor
{
    /// <summary>
    /// 角色定義檔驗證器（R1）：進入 Play Mode 前檢查專案裡所有的角色定義檔，有問題就取消進入，
    /// 並在 Console 列出問題。打包前的檢查在 <see cref="CharacterDefinitionBuildCheck"/>。
    /// 執行時 CharacterLoader 生成角色前還會再檢查一次，所以這裡漏掉也不會讓角色出現。
    /// </summary>
    [InitializeOnLoad]
    public static class CharacterDefinitionValidator
    {
        static CharacterDefinitionValidator()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        static void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.ExitingEditMode) return;
            List<string> problems = FindProblems(LoadAll());
            if (problems.Count == 0) return;
            foreach (string p in problems) Debug.LogError("[角色定義檔] " + p);
            EditorApplication.isPlaying = false;
        }

        /// <summary>專案裡所有的角色定義檔。</summary>
        public static List<CharacterDefinition> LoadAll()
        {
            var result = new List<CharacterDefinition>();
            foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(CharacterDefinition)))
            {
                var definition = AssetDatabase.LoadAssetAtPath<CharacterDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (definition != null) result.Add(definition);
            }
            return result;
        }

        /// <summary>每一筆問題前面加上是哪個檔案；空清單代表全部通過。</summary>
        public static List<string> FindProblems(IEnumerable<CharacterDefinition> definitions)
        {
            var problems = new List<string>();
            foreach (CharacterDefinition definition in definitions)
            {
                string path = AssetDatabase.GetAssetPath(definition);
                string where = string.IsNullOrEmpty(path) ? definition.name : path;
                foreach (string p in definition.Validate()) problems.Add($"{where}：{p}");
            }
            return problems;
        }
    }

    /// <summary>打包前檢查角色定義檔；有問題就讓打包失敗（R1）。</summary>
    public sealed class CharacterDefinitionBuildCheck : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            List<string> problems = CharacterDefinitionValidator.FindProblems(CharacterDefinitionValidator.LoadAll());
            if (problems.Count > 0)
                throw new BuildFailedException("角色定義檔沒有通過檢查：\n" + string.Join("\n", problems));
        }
    }
}
