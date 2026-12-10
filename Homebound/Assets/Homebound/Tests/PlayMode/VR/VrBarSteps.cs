using System.Collections;
using NUnit.Framework;
using UnityEngine;
using Homebound.Interaction;
using Homebound.Runtime;
using Homebound.Runtime.Barista;
using Homebound.VR;

namespace Homebound.Tests.VR
{
    /// <summary>
    /// VR 吧台測試共用的小幫手（第八批 bar1）：手沖開始前多了「拿一張濾紙、折、放進濾杯」兩步（使用者第 7 點），
    /// 用 VR 的手做掉——左手抓起那一疊上面的濾紙、右手伸到接縫扣扳機（捏一下）、左手把濾紙移到濾杯上方放開握把。
    /// 走的是和玩家一樣的輸入（握把、扳機、放開），不是後門。
    /// </summary>
    public static class VrBarSteps
    {
        static IEnumerator MoveTo(VrHand hand, Vector3 position, Quaternion rotation, int frames)
        {
            Vector3 from = hand.transform.position;
            Quaternion fromRotation = hand.transform.rotation;
            for (int i = 1; i <= frames; i++)
            {
                float t = i / (float)frames;
                hand.transform.SetPositionAndRotation(Vector3.Lerp(from, position, t), Quaternion.Slerp(fromRotation, rotation, t));
                yield return null;
            }
        }

        /// <summary>手拿著東西，讓東西的原點走到 target（手的旋轉轉到 rotation）。</summary>
        public static IEnumerator CarryTo(VrHand hand, Transform item, Vector3 target, Quaternion rotation, int frames)
        {
            Vector3 local = Quaternion.Inverse(hand.transform.rotation) * (item.position - hand.transform.position);
            Quaternion fromRotation = hand.transform.rotation;
            Vector3 from = item.position;
            for (int i = 1; i <= frames; i++)
            {
                float t = i / (float)frames;
                Quaternion r = Quaternion.Slerp(fromRotation, rotation, t);
                hand.transform.SetPositionAndRotation(Vector3.Lerp(from, target, t) - r * local, r);
                yield return null;
            }
        }

        /// <summary>
        /// 左手抓起濾紙、右手捏一下接縫（折）、左手把濾紙放進濾杯（放開握把）。facing 是吧台的朝向（站在吧台裡、面向吧台）。
        /// 回來時兩隻手都是空的。
        /// </summary>
        public static IEnumerator FoldAndPlaceFilter(VrPlayerRig rig, InteractionRouter router, BarStation station, Quaternion facing)
        {
            VrHand left = rig.LeftHand, right = rig.RightHand;
            FilterPaper paper = station.Filter;
            Assert.IsTrue(paper.OnStack, "濾紙在那一疊上面");
            // 1. 左手伸到濾紙上面、按下握把
            yield return MoveTo(left, paper.transform.position + facing * new Vector3(0f, 0.03f, -0.05f), facing, 10);
            IntentResult? grab = left.GripDown();
            Assert.IsTrue(grab.HasValue && grab.Value.Accepted, $"左手抓起濾紙：{grab}（手邊是 {left.NearGrabbable?.InteractableName ?? "空的"}）");
            Assert.AreSame(paper, router.HeldIn(HandSide.Left));
            // 2. 拿到面前，下一幀接縫打開（只有拿在 VR 的手上才讓另一隻手捏得到）
            yield return CarryTo(left, paper.transform, station.transform.TransformPoint(new Vector3(BaristaLayout.PourOverCenterX - 0.25f, 0.30f, -0.10f)), facing, 10);
            yield return null;
            Assert.IsTrue(paper.Seam.IsActive, "拿在 VR 的手上：接縫捏得到");
            // 3. 右手伸到接縫、手指指著它，扣扳機
            Vector3 seam = paper.Seam.transform.position;
            Quaternion pointing = Quaternion.LookRotation((seam - (seam + facing * new Vector3(0.10f, 0.05f, -0.08f))).normalized, Vector3.up);
            yield return MoveTo(right, seam + facing * new Vector3(0.10f, 0.05f, -0.08f), pointing, 8);
            yield return MoveTo(right, seam + (right.transform.position - seam).normalized * 0.02f, pointing, 4);
            IntentResult? pinch = right.TriggerDown();
            Assert.IsTrue(pinch.HasValue && pinch.Value.Accepted, $"右手扣扳機捏接縫：{pinch}");
            Assert.IsTrue(paper.Folded, "折好了");
            yield return MoveTo(right, right.transform.position + facing * new Vector3(0.15f, 0.05f, -0.15f), facing, 6);
            // 4. 左手把濾紙移到濾杯上方，放開握把
            Vector3 rim = station.PourOver.FilterSpot.transform.position;
            yield return CarryTo(left, paper.transform, rim + Vector3.up * 0.08f, facing, 12);
            yield return CarryTo(left, paper.transform, rim + Vector3.up * 0.02f, facing, 4);
            IntentResult? place = left.GripUp();
            Assert.IsTrue(place.HasValue && place.Value.Accepted, $"在濾杯上方放開握把：{place}");
            Assert.AreEqual(IntentKind.Offer, place.Value.Intent.Kind, "旁邊有濾杯的放置點：放開握把就是放進去");
            Assert.IsTrue(station.PourOver.HasFilter, "濾紙放進濾杯了");
            yield return MoveTo(left, left.transform.position + facing * new Vector3(-0.1f, 0.05f, -0.2f), facing, 6);
        }

        /// <summary>右手抓起濾杯裡的濾紙（連粉），移到濾紙桶上方放開握把。回來時右手是空的。</summary>
        public static IEnumerator DiscardFilter(VrPlayerRig rig, InteractionRouter router, BarStation station, Quaternion facing)
        {
            VrHand right = rig.RightHand;
            FilterPaper paper = station.Filter;
            yield return MoveTo(right, paper.transform.position + facing * new Vector3(0f, 0.04f, -0.06f), facing, 10);
            IntentResult? grab = right.GripDown();
            Assert.IsTrue(grab.HasValue && grab.Value.Accepted, $"右手抓起濾杯裡的濾紙：{grab}（手邊是 {right.NearGrabbable?.InteractableName ?? "空的"}）");
            Assert.AreSame(paper, router.HeldIn(HandSide.Right));
            Vector3 bin = station.FilterBin.Socket.transform.position;
            yield return CarryTo(right, paper.transform, bin + Vector3.up * 0.10f, facing, 14);
            yield return CarryTo(right, paper.transform, bin + Vector3.up * 0.03f, facing, 4);
            IntentResult? toss = right.GripUp();
            Assert.IsTrue(toss.HasValue && toss.Value.Accepted, $"在濾紙桶上方放開握把：{toss}");
            Assert.AreEqual(IntentKind.Offer, toss.Value.Intent.Kind, "旁邊有濾紙桶：放開握把就是丟進去");
            Assert.IsTrue(paper.OnStack, "丟掉之後，那一疊上面換成新的一張");
        }
    }
}
