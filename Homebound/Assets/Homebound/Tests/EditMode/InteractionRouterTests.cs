using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Homebound.Interaction;

namespace Homebound.Tests.EditMode
{
    /// <summary>意圖路由器（DESIGN.md §4.4、M1a）與 R13 的白名單。</summary>
    public class InteractionRouterTests
    {
        const HandSide Right = HandSide.Right;
        InteractionRouter _router;

        [SetUp]
        public void SetUp()
        {
            _router = new InteractionRouter();
        }

        [Test]
        public void Grab_ThenRelease_TracksTheHand()
        {
            var item = new FakeGrabbable();
            Assert.IsTrue(_router.Submit(Intent.Grab(Right, item)).Accepted);
            Assert.AreSame(item, _router.HeldIn(Right));
            Assert.AreEqual(1, item.Grabbed);

            Assert.IsTrue(_router.Submit(Intent.Release(Right)).Accepted);
            Assert.IsNull(_router.HeldIn(Right));
            Assert.AreEqual(1, item.Released);
        }

        [Test]
        public void Grab_WithFullHand_IsRejected()
        {
            _router.Submit(Intent.Grab(Right, new FakeGrabbable()));
            Assert.IsFalse(_router.Submit(Intent.Grab(Right, new FakeGrabbable())).Accepted);
        }

        [Test]
        public void Grab_SameThingWithOtherHand_IsRejected()
        {
            var item = new FakeGrabbable();
            _router.Submit(Intent.Grab(Right, item));
            Assert.IsFalse(_router.Submit(Intent.Grab(HandSide.Left, item)).Accepted);
        }

        [Test]
        public void Release_EmptyHand_IsRejected()
        {
            Assert.IsFalse(_router.Submit(Intent.Release(Right)).Accepted);
        }

        [Test]
        public void Grab_NonGrabbable_IsRejected()
        {
            Assert.IsFalse(_router.Submit(Intent.Grab(Right, new FakePressable())).Accepted);
        }

        [Test]
        public void Offer_MovesItemToRecipient()
        {
            var item = new FakeGrabbable();
            var recipient = new FakeRecipient();
            _router.Submit(Intent.Grab(Right, item));

            Assert.IsTrue(_router.Submit(Intent.Offer(Right, recipient)).Accepted);
            Assert.AreSame(item, recipient.Received);
            Assert.IsNull(_router.HeldIn(Right));
        }

        [Test]
        public void Offer_RefusedByRecipient_ItemStaysInHand()
        {
            var item = new FakeGrabbable();
            _router.Submit(Intent.Grab(Right, item));
            Assert.IsFalse(_router.Submit(Intent.Offer(Right, new FakeRecipient { Allow = false })).Accepted);
            Assert.AreSame(item, _router.HeldIn(Right));
        }

        [Test]
        public void Offer_EmptyHand_IsRejected()
        {
            Assert.IsFalse(_router.Submit(Intent.Offer(Right, new FakeRecipient())).Accepted);
        }

        [Test]
        public void Press_NotifiesTarget()
        {
            var button = new FakePressable();
            Assert.IsTrue(_router.Submit(Intent.Press(Right, button)).Accepted);
            Assert.AreEqual(1, button.Pressed);
        }

        [Test]
        public void Sit_ThenStand()
        {
            var seat = new FakeSeat();
            Assert.IsTrue(_router.Submit(Intent.Sit(seat)).Accepted);
            Assert.IsTrue(_router.IsSeated);
            Assert.IsTrue(_router.Submit(Intent.Stand()).Accepted);
            Assert.IsFalse(_router.IsSeated);
            Assert.AreEqual(1, seat.Seated);
            Assert.AreEqual(1, seat.Left);
        }

        [Test]
        public void Sit_RefusedBySeat_StaysStanding()
        {
            Assert.IsFalse(_router.Submit(Intent.Sit(new FakeSeat { AllowSit = false })).Accepted);
            Assert.IsFalse(_router.IsSeated);
        }

        [Test]
        public void Stand_RefusedBySeat_StaysSeated()
        {
            var seat = new FakeSeat { AllowLeave = false };
            _router.Submit(Intent.Sit(seat));
            Assert.IsFalse(_router.Submit(Intent.Stand()).Accepted);
            Assert.IsTrue(_router.IsSeated);
        }

        [Test]
        public void Sit_Twice_And_StandWhileStanding_AreRejected()
        {
            _router.Submit(Intent.Sit(new FakeSeat()));
            Assert.IsFalse(_router.Submit(Intent.Sit(new FakeSeat())).Accepted);
            _router.Submit(Intent.Stand());
            Assert.IsFalse(_router.Submit(Intent.Stand()).Accepted);
        }

        [Test]
        public void Gesture_WithoutTarget_IsAccepted_ButNeedsAGesture()
        {
            Assert.IsTrue(_router.Submit(Intent.Gesture(Right, GestureKind.Wave, null)).Accepted);
            Assert.IsFalse(_router.Submit(Intent.Gesture(Right, GestureKind.None, null)).Accepted);
        }

        [Test]
        public void Choose_OnNonChoiceTarget_IsRejected()
        {
            Assert.IsFalse(_router.Submit(Intent.Choose(new FakePressable(), 0)).Accepted);
            var choice = new FakeChoice();
            Assert.IsTrue(_router.Submit(Intent.Choose(choice, 2)).Accepted);
            Assert.AreEqual(2, choice.Chosen);
        }

        [Test]
        public void R13_CharacterAcceptsOnlyWhitelistedKinds_EvenIfItImplementsEverything()
        {
            foreach (IntentKind kind in Enum.GetValues(typeof(IntentKind)))
            {
                var router = new InteractionRouter();
                var character = new FakeCharacter();
                Intent intent;
                switch (kind)
                {
                    case IntentKind.Offer:
                        router.Submit(Intent.Grab(Right, new FakeGrabbable()));
                        intent = Intent.Offer(Right, character);
                        break;
                    case IntentKind.Gesture:
                        intent = Intent.Gesture(Right, GestureKind.Wave, character);
                        break;
                    case IntentKind.Choose:
                        intent = Intent.Choose(character, 0);
                        break;
                    default:
                        intent = Intent.Of(kind, Right, character);
                        break;
                }

                IntentResult result = router.Submit(intent);
                if (InteractionRouter.IsAllowedOnCharacter(kind))
                {
                    Assert.IsTrue(result.Accepted, $"{kind} 應該被接受：{result.Reason}");
                }
                else
                {
                    Assert.IsFalse(result.Accepted, $"{kind} 不應該被接受");
                    StringAssert.Contains("R13", result.Reason);
                }
                Assert.AreEqual(0, character.Grabbed + character.Released + character.Pressed + character.Seated + character.Left,
                    $"{kind}：角色不應該被抓、按或坐");
            }
        }

        [Test]
        public void R13_WhitelistIsExactlyOfferGestureChoose()
        {
            IntentKind[] allowed = Enum.GetValues(typeof(IntentKind)).Cast<IntentKind>()
                .Where(InteractionRouter.IsAllowedOnCharacter).ToArray();
            CollectionAssert.AreEquivalent(new[] { IntentKind.Offer, IntentKind.Gesture, IntentKind.Choose }, allowed);
        }

        [Test]
        public void IntentHandled_FiresForAcceptedAndRejected()
        {
            var seen = new List<bool>();
            _router.IntentHandled += r => seen.Add(r.Accepted);
            _router.Submit(Intent.Press(Right, new FakePressable()));
            _router.Submit(Intent.Release(Right));
            CollectionAssert.AreEqual(new[] { true, false }, seen);
            Assert.IsTrue(_router.LastResult.HasValue);
            Assert.IsFalse(_router.LastResult.Value.Accepted);
        }

        [Test]
        public void InteractionAssembly_ReferencesNoUnityAssemblies()
        {
            string[] references = typeof(InteractionRouter).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToArray();
            Assert.IsFalse(references.Any(n => n.StartsWith("Unity", StringComparison.Ordinal)),
                "意圖層不能引用 Unity、Input System 或 XRI：" + string.Join(", ", references));
        }
    }
}
