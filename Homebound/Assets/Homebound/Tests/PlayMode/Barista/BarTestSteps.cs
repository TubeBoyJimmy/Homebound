using NUnit.Framework;
using UnityEngine;
using Homebound.Interaction;
using Homebound.Runtime.Barista;
using Homebound.Runtime.Interactables;

namespace Homebound.Tests.PlayMode
{
    /// <summary>
    /// 吧台測試共用的小幫手（第八批 bar1）：手沖開始前多了「拿一張濾紙、折、放進濾杯」兩步（使用者第 7 點），
    /// 現有的手沖測試用這個把它們做掉——走的是和玩家一樣的意圖（抓、左鍵折、遞給濾杯的放置點），不是後門。
    /// </summary>
    public static class BarTestSteps
    {
        /// <summary>桌面：從那一疊拿一張濾紙、按一下左鍵折、對準濾杯按 E 放進去。回來時手是空的。</summary>
        public static void FoldAndPlaceFilter(InteractionRouter router, BarStation station, HandSide hand = HandSide.Right)
        {
            FilterPaper paper = station.Filter;
            Assert.IsNotNull(paper, "吧台上有濾紙");
            Assert.IsFalse(station.PourOver.HasFilter, "濾杯裡還沒有濾紙");
            IntentResult grab = router.Submit(Intent.Grab(hand, paper));
            Assert.IsTrue(grab.Accepted, grab.ToString());
            paper.DriveByPointer(new PointerDrive { Use = true, UseDown = true, DeltaTime = 1f / 30f });
            Assert.IsTrue(paper.Folded, "按一下左鍵：折好了");
            IntentResult place = router.Submit(Intent.Offer(hand, station.PourOver.FilterSpot));
            Assert.IsTrue(place.Accepted, place.ToString());
            Assert.IsTrue(station.PourOver.HasFilter, "濾紙放進濾杯了");
        }

        /// <summary>桌面：空手拿起濾杯裡的濾紙（連粉），對準濾紙桶按 E 丟掉。回來時手是空的。</summary>
        public static void DiscardFilter(InteractionRouter router, BarStation station, HandSide hand = HandSide.Right)
        {
            FilterPaper paper = station.Filter;
            IntentResult grab = router.Submit(Intent.Grab(hand, paper));
            Assert.IsTrue(grab.Accepted, grab.ToString());
            IntentResult toss = router.Submit(Intent.Offer(hand, station.FilterBin.Socket));
            Assert.IsTrue(toss.Accepted, toss.ToString());
            Assert.IsTrue(paper.OnStack, "丟掉之後，那一疊上面換成新的一張");
        }
    }
}
