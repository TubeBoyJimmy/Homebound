using System.Collections;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Homebound.Runtime.Commute;
using Homebound.Runtime.Dialogue;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 選單一次最多九格（桌面的數字鍵 1–9、VR 的面板九格）。選項比九個多的時候要分頁，不能把多出來的丟掉——
    /// 2026-12-10 實機試玩：百貨的禮品區有九樣東西，「不買了」被擠到第十格、看不見也選不到；
    /// 去處超過九個時，最後一個去處也會約不到。
    /// </summary>
    public class DialogueChoicePagingPlayTests
    {
        const string Tag = "【自動測試】";
        GameObject _host;
        DialogueView _view;

        [SetUp]
        public void SetUp()
        {
            _host = new GameObject(Tag + "選單");
            _view = _host.AddComponent<DialogueView>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_host != null) Object.DestroyImmediate(_host);
        }

        IEnumerator Pick(int index)
        {
            yield return null; // 選項出現的那一幀不能選
            Assert.IsTrue(_view.TryChoose(index, out string reason), reason);
            yield return null;
        }

        [UnityTest]
        public IEnumerator NineOptions_FitOnOnePage_WithoutAPagingRow()
        {
            var labels = Enumerable.Range(1, 9).Select(i => Tag + "選項 " + i).ToList();
            Task<int> task = _view.ChooseAsync(labels, CancellationToken.None, null);
            yield return null;
            Assert.IsTrue(_view.IsChoosing);
            CollectionAssert.AreEqual(labels, _view.Options.ToList(), "九個剛好一頁，不多出翻頁的那一格");
            yield return Pick(8);
            Assert.IsTrue(task.IsCompleted);
            Assert.AreEqual(8, task.Result);
            Assert.IsFalse(_view.IsChoosing);
        }

        [UnityTest]
        public IEnumerator TwelveOptions_ArePaged_EveryOptionCanBeReached_AndTheResultIsTheOriginalIndex()
        {
            var labels = Enumerable.Range(1, 12).Select(i => Tag + "選項 " + i).ToList();
            var enabled = Enumerable.Range(0, 12).Select(i => i != 9).ToList(); // 第十個不能選（例如買不起）
            Task<int> task = _view.ChooseAsync(labels, CancellationToken.None, enabled);
            yield return null;
            Assert.AreEqual(DialogueView.MaxOptions, _view.Options.Count, "第一頁九格");
            CollectionAssert.AreEqual(labels.Take(DialogueView.OptionsPerPage).ToList(), _view.Options.Take(DialogueView.OptionsPerPage).ToList());
            Assert.AreEqual(DialogueView.MorePageLabel(1, 2), _view.Options.Last(), "最後一格是翻頁");

            // 翻到第二頁：剩下的四個 + 翻頁
            yield return Pick(DialogueView.OptionsPerPage);
            Assert.IsFalse(task.IsCompleted, "翻頁不是選了東西");
            Assert.IsTrue(_view.IsChoosing);
            CollectionAssert.AreEqual(labels.Skip(DialogueView.OptionsPerPage).Concat(new[] { DialogueView.MorePageLabel(2, 2) }).ToList(), _view.Options.ToList());
            Assert.IsFalse(_view.IsOptionEnabled(1), "不能選的那一個（原本的第十個）到了第二頁還是不能選");
            Assert.IsTrue(_view.IsOptionEnabled(0));

            // 再翻一次回到第一頁，然後再翻回第二頁、選最後一個
            yield return Pick(4);
            Assert.AreEqual(DialogueView.MorePageLabel(1, 2), _view.Options.Last(), "最後一頁之後回到第一頁");
            yield return Pick(DialogueView.OptionsPerPage);
            yield return Pick(3);
            Assert.IsTrue(task.IsCompleted);
            Assert.AreEqual(11, task.Result, "回傳的是原本那一串裡的第幾個（第十二個）");
            Assert.IsFalse(_view.IsChoosing);
        }

        [UnityTest]
        public IEnumerator PagedMenu_Cancelled_ReturnsMinusOne()
        {
            var labels = Enumerable.Range(1, 15).Select(i => Tag + "選項 " + i).ToList();
            var source = new CancellationTokenSource();
            Task<int> task = _view.ChooseAsync(labels, source.Token, null);
            yield return null;
            yield return Pick(DialogueView.OptionsPerPage);
            source.Cancel();
            yield return null;
            yield return null;
            Assert.IsTrue(task.IsCompleted);
            Assert.Less(task.Result, 0, "取消的選單沒有選到任何東西");
        }

        [Test]
        public void CounterMenu_AlwaysHasRoomForNotBuying()
        {
            Assert.AreEqual(DialogueView.MaxOptions, ShopCounters.ItemsWithoutPaging + 1, "不分頁：東西 + 不買了 剛好一頁");
            Assert.AreEqual(DialogueView.MaxOptions, ShopCounters.ItemsPerPage + 2, "分頁：東西 + 看其他的東西 + 不買了 剛好一頁");
        }
    }
}
