using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Yarn;

namespace Homebound.Runtime.Dialogue
{
    /// <summary>
    /// 夾在 Yarn 的執行器和它的回應者（DialogueRunner）中間，只修一件事（2026-12-10）：
    /// 內建的 <c>visited_count("節點")</c>／<c>visited("節點")</c> 在這一版（Yarn Spinner 3.3.x 的 Unity 套件）是這樣查的：
    /// <c>parameters[0].ToString()</c> 當節點名稱。但參數是 Yarn 的 Value 物件，沒有帶格式的 <c>ToString()</c> 回傳的是除錯用的字串
    /// （<c>[Value: type=String, value=TrainChat_Start]</c>），拿去查當然查不到——所以 <c>visited_count</c> 永遠是 0。
    /// 對話裡靠它輪流的寫法（月台、加班、車上、道別的開場和收尾，共 88 處）在遊戲裡每天都落在第一種，
    /// 這是「每天都一樣」的一個來源（做日常的幫手實測發現，交辦的人查到原因）。
    /// 這裡用 <see cref="IConvertible.ToString(IFormatProvider)"/> 取出真正的名稱再查；其他的事原封不動交給原本的回應者。
    /// 守著它的測試：<c>FlowPlayTests.TrainChat_HerFirstLine_ChangesFromDayToDay</c>。
    /// </summary>
    public sealed class VisitCountResponder : IDialogueResponder
    {
        public const string VisitedCountName = "visited_count";
        public const string VisitedName = "visited";

        readonly IDialogueResponder _inner;
        readonly Func<Yarn.Dialogue> _dialogue;

        public VisitCountResponder(IDialogueResponder inner, Func<Yarn.Dialogue> dialogue)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            _dialogue = dialogue ?? throw new ArgumentNullException(nameof(dialogue));
        }

        public ValueTask HandleLine(Line line, CancellationToken token) => _inner.HandleLine(line, token);
        public ValueTask<int> HandleOptions(OptionSet options, CancellationToken token) => _inner.HandleOptions(options, token);
        public ValueTask HandleCommand(Command command, CancellationToken token) => _inner.HandleCommand(command, token);
        public ValueTask HandleNodeStart(string node, CancellationToken token) => _inner.HandleNodeStart(node, token);
        public ValueTask HandleNodeComplete(string node, CancellationToken token) => _inner.HandleNodeComplete(node, token);
        public ValueTask HandleDialogueComplete() => _inner.HandleDialogueComplete();
        public ValueTask PrepareForLines(List<string> lineIDs, CancellationToken token) => _inner.PrepareForLines(lineIDs, token);
        public bool CanCallFunction(string functionName) => _inner.CanCallFunction(functionName);

        public ValueTask<IConvertible> InvokeFunction(string functionName, IConvertible[] parameters, CancellationToken token)
        {
            if ((functionName == VisitedCountName || functionName == VisitedName) && parameters != null && parameters.Length > 0 && parameters[0] != null)
            {
                Yarn.Dialogue dialogue = _dialogue();
                string node = parameters[0].ToString(CultureInfo.InvariantCulture);
                float count = dialogue != null && !string.IsNullOrEmpty(node) ? (float)dialogue.GetNodeVisitCount(node) : 0f;
                IConvertible result = functionName == VisitedName ? (IConvertible)(count > 0f) : count;
                return new ValueTask<IConvertible>(result);
            }
            return _inner.InvokeFunction(functionName, parameters, token);
        }
    }
}
