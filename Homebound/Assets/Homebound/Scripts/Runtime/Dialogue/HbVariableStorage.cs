using System;
using System.Collections.Generic;
using UnityEngine;
using Yarn.Unity;
using Homebound.Core;

namespace Homebound.Runtime.Dialogue
{
    /// <summary>
    /// Yarn 的變數儲存（放在記憶體裡），多做一件事（2026-12-10）：<b>「走過這個節點幾次」跟著存檔走</b>。
    /// 次數原本只在記憶體裡，重開遊戲就從頭算——對話裡照它輪流的開場（<c>visited_count</c>），每次開遊戲又是同一句。
    /// 現在每段對話結束時抄進 <see cref="GameState.DialogueCounters"/>（存檔會帶著），讀檔之後放回來。
    /// （<c>visited_count</c> 本身讀不到次數是另一個毛病，修在 <see cref="VisitCountResponder"/>。）
    /// </summary>
    public sealed class HbVariableStorage : InMemoryVariableStorage
    {
        /// <summary>Yarn 記「走過這個節點幾次」的變數名稱的開頭。</summary>
        public const string VisitPrefix = "$Yarn.Internal.Visiting.";

        /// <summary>把這份遊戲狀態記的次數放進來（先清掉原本記的次數；別的變數不動）。</summary>
        public void LoadCounters(GameState state)
        {
            (Dictionary<string, float> floats, _, _) = GetAllVariables();
            foreach (string name in new List<string>(floats.Keys))
                if (name.StartsWith(VisitPrefix, StringComparison.Ordinal)) SetValue(name, 0f);
            if (state == null) return;
            foreach (DialogueCounter counter in state.DialogueCounters)
                if (counter != null && !string.IsNullOrEmpty(counter.name) && counter.count > 0)
                    SetValue(VisitPrefix + counter.name, counter.count);
        }

        /// <summary>把現在記的次數抄進這份遊戲狀態（存檔時帶著）。次數是 0 的不抄。</summary>
        public void SaveCounters(GameState state)
        {
            if (state == null) return;
            (Dictionary<string, float> floats, _, _) = GetAllVariables();
            state.DialogueCounters.Clear();
            foreach (KeyValuePair<string, float> pair in floats)
            {
                if (!pair.Key.StartsWith(VisitPrefix, StringComparison.Ordinal)) continue;
                int count = Mathf.RoundToInt(pair.Value);
                if (count > 0) state.DialogueCounters.Add(new DialogueCounter { name = pair.Key.Substring(VisitPrefix.Length), count = count });
            }
            state.DialogueCounters.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        }
    }
}
