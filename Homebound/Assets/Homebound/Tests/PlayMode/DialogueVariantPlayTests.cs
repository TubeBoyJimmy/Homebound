using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Homebound.Core;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Characters;
using Homebound.Runtime.Dialogue;
using Homebound.Runtime.Passengers;
using Homebound.Runtime.Save;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 對話裡「照走過幾次輪流」的每一種說法都要走得完（2026-12-10）。
    /// <para>
    /// 月台、加班、車上的開場和收尾各寫了兩三種，照 <c>visited_count("節點")</c> 輪流。但 Yarn Spinner 這一版的毛病讓它永遠回傳 0
    /// （修在 <see cref="VisitCountResponder"/>），所以第二、三種說法從來沒有被執行過——修好的那一刻它們才第一次上線。
    /// 這裡把每個節點在「走過 0、1、2 次」、各個階段和心情下各跑一次：每一次都要走得完（不卡住、沒有錯誤訊息），
    /// 而且走過的次數不同，說的話真的不一樣。
    /// </para>
    /// 直接跑節點（開一個測試用的事件），不經過通勤流程：要驗的是台詞和指令本身。存檔一律換到暫存的地方（【自動測試】）。
    /// </summary>
    public class DialogueVariantPlayTests
    {
        const string Heroine = CharacterIds.Heroine;
        const string Tag = "【自動測試】";

        /// <summary>用 visited_count 輪流的節點（.yarn 裡出現 visited_count("…") 的那幾個）。</summary>
        static readonly string[] Nodes = { "TrainChat_Start", "E10_Chat", "E10_Close", "E4_Chat", "E4_Close" };

        GameRoot _root;
        GameState State => _root.State;
        DialogueView View => _root.Dialogue.View;
        string _savePath;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _savePath = System.IO.Path.Combine(Application.temporaryCachePath, Tag + "variants_" + System.Guid.NewGuid().ToString("N") + ".json");
            SaveSlot.PathOverride = _savePath;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            yield return SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (CharacterActor.Find(Heroine) == null && Time.realtimeSinceStartup < deadline) yield return null;
            _root = Object.FindAnyObjectByType<GameRoot>();
            Assert.IsNotNull(_root, "Boot 場景裡沒有 GameRoot");
            yield return null;
        }

        [TearDown]
        public void TearDown()
        {
            SaveSlot.PathOverride = null;
            PassengerCrowd.DensityOverride = PassengerDensity.Empty;
            if (System.IO.File.Exists(_savePath)) System.IO.File.Delete(_savePath);
        }

        void SetHer(RelationshipStage stage, Mood mood)
        {
            List<RelationshipState> states = State.Relationships.Capture();
            RelationshipState her = states.FirstOrDefault(s => s.characterId == Heroine);
            if (her == null) states.Add(her = new RelationshipState { characterId = Heroine });
            her.stage = stage;
            her.familiarity = 40;
            her.affection = 40;
            her.trust = 15;
            her.wariness = 0;
            State.Relationships.Restore(states);
            State.Relationships.SetMood(Heroine, mood);
        }

        /// <summary>跑一個節點到結束：台詞一句一句按下去，選單選第一個可以選的。回傳看到的台詞和選的選項。</summary>
        IEnumerator Play(string node, List<string> seen)
        {
            Assert.IsNull(State.ActiveEvent, "上一段還沒結束");
            var definition = new EventDefinition { id = Tag + "variant", characterId = Heroine, requiresCharacterPresent = false };
            EventSession session = State.BeginEvent(definition, State.Clock.Day);
            Task run = _root.Dialogue.RunAsync(session, CharacterActor.Find(Heroine), node);
            float deadline = Time.realtimeSinceStartup + 20f;
            int choices = 0;
            while (!run.IsCompleted && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                if (View.IsChoosing)
                {
                    yield return null; // 選項出現的那一幀不能選
                    if (!View.IsChoosing) continue;
                    int index = -1;
                    for (int i = 0; i < View.Options.Count && index < 0; i++)
                        if (View.IsOptionEnabled(i)) index = i;
                    Assert.GreaterOrEqual(index, 0, $"{node}：選單裡沒有可以選的：{string.Join("／", View.Options)}");
                    seen.Add("【選】" + View.Options[index]);
                    Assert.IsTrue(_root.Router.Submit(Intent.Choose(View, index)).Accepted);
                    Assert.Less(++choices, 30, $"{node}：選了三十次還沒結束：{string.Join("／", seen)}");
                }
                else if (View.IsShowingLine)
                {
                    string line = View.Text;
                    if (View.Continue()) seen.Add(line);
                }
            }
            Assert.IsTrue(run.IsCompleted, $"{node}：二十秒內沒有走完（卡住了）。看到的：{string.Join("／", seen)}");
            Assert.IsFalse(run.IsFaulted, $"{node}：對話出錯：{(run.Exception != null ? run.Exception.GetBaseException().Message : "")}");
            session.End();
            yield return null;
        }

        [UnityTest]
        public IEnumerator EveryRotatedNode_PlaysThrough_AtEveryCount_AndTheLinesReallyChange()
        {
            var storage = _root.Dialogue.GetComponent<HbVariableStorage>();
            Assert.IsNotNull(storage, "對話系統用的是會跟著存檔走的變數儲存");
            // 先跑一段，讓對話系統把這份遊戲狀態的次數放進來（之後直接改儲存裡的次數才不會被蓋掉）
            SetHer(RelationshipStage.Friends, Mood.Neutral);
            yield return Play(Nodes[0], new List<string>());

            var report = new List<string>();
            foreach (string node in Nodes)
            {
                int different = 0, combos = 0;
                foreach (RelationshipStage stage in new[] { RelationshipStage.Chatting, RelationshipStage.Friends, RelationshipStage.Dating, RelationshipStage.Lovers })
                    foreach (Mood mood in new[] { Mood.Neutral, Mood.Tired })
                    {
                        var byCount = new List<string>();
                        for (int count = 0; count < 3; count++)
                        {
                            SetHer(stage, mood);
                            storage.SetValue(HbVariableStorage.VisitPrefix + node, count);
                            var seen = new List<string>();
                            yield return Play(node, seen);
                            Assert.IsNotEmpty(seen, $"{node}（{stage}、{mood}、走過 {count} 次）：一句話都沒有");
                            byCount.Add(string.Join("／", seen));
                        }
                        combos++;
                        if (byCount.Distinct().Count() > 1) different++;
                    }
                report.Add($"{node}：{combos} 種階段和心情裡，{different} 種在走過的次數不同時說的話不一樣");
                Assert.Greater(different, 0, $"{node}：走過 0、1、2 次說的話完全一樣——輪流沒有作用");
            }
            Debug.Log("[對話・輪流] " + string.Join("；", report));
        }
    }
}
