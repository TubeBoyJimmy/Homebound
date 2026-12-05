using System.Collections.Generic;
using NUnit.Framework;
using Homebound.Interaction;
using Homebound.Runtime.Player;

namespace Homebound.Tests.EditMode
{
    /// <summary>桌面按鍵 → 意圖（DESIGN.md §2.9）。</summary>
    public class DesktopIntentMapperTests
    {
        static readonly DesktopKeys E = new DesktopKeys { Primary = true };
        static readonly DesktopKeys F = new DesktopKeys { Release = true };
        static readonly DesktopKeys Q = new DesktopKeys { Wave = true };

        InteractionRouter _state;

        [SetUp]
        public void SetUp()
        {
            _state = new InteractionRouter();
        }

        List<Intent> Map(DesktopKeys keys, IInteractable aimed)
        {
            var output = new List<Intent>();
            DesktopIntentMapper.Map(keys, aimed, _state, output);
            return output;
        }

        void HoldSomething()
        {
            Assert.IsTrue(_state.Submit(Intent.Grab(DesktopIntentMapper.Hand, new FakeGrabbable())).Accepted);
        }

        [Test]
        public void E_OnGrabbable_Grabs()
        {
            List<Intent> r = Map(E, new FakeGrabbable());
            Assert.AreEqual(1, r.Count);
            Assert.AreEqual(IntentKind.Grab, r[0].Kind);
        }

        [Test]
        public void E_OnPressable_Presses()
        {
            Assert.AreEqual(IntentKind.Press, Map(E, new FakePressable())[0].Kind);
        }

        [Test]
        public void E_OnSeat_Sits()
        {
            Assert.AreEqual(IntentKind.Sit, Map(E, new FakeSeat())[0].Kind);
        }

        [Test]
        public void E_OnCharacter_WithEmptyHand_DoesNothing()
        {
            // R13：就算角色實作了可抓、可按、可坐，也不會變成抓、按或坐
            Assert.AreEqual(0, Map(E, new FakeCharacter()).Count);
        }

        [Test]
        public void E_OnCharacter_HoldingItem_Offers()
        {
            HoldSomething();
            List<Intent> r = Map(E, new FakeCharacter());
            Assert.AreEqual(1, r.Count);
            Assert.AreEqual(IntentKind.Offer, r[0].Kind);
        }

        [Test]
        public void E_HoldingItem_OnRecipient_Offers_ButNotOnAnotherGrabbable()
        {
            HoldSomething();
            Assert.AreEqual(IntentKind.Offer, Map(E, new FakeRecipient())[0].Kind);
            Assert.AreEqual(0, Map(E, new FakeGrabbable()).Count);
        }

        [Test]
        public void E_Seated_AimingAtNothing_Stands()
        {
            _state.Submit(Intent.Sit(new FakeSeat()));
            Assert.AreEqual(IntentKind.Stand, Map(E, null)[0].Kind);
        }

        [Test]
        public void E_AimingAtNothing_WhileStanding_DoesNothing()
        {
            Assert.AreEqual(0, Map(E, null).Count);
        }

        [Test]
        public void F_Holding_Releases_AndEmptyHandDoesNothing()
        {
            Assert.AreEqual(0, Map(F, null).Count);
            HoldSomething();
            Assert.AreEqual(IntentKind.Release, Map(F, null)[0].Kind);
        }

        [Test]
        public void Q_Waves_AtWhatIsAimed()
        {
            var character = new FakeCharacter();
            List<Intent> r = Map(Q, character);
            Assert.AreEqual(IntentKind.Gesture, r[0].Kind);
            Assert.AreEqual(GestureKind.Wave, r[0].GestureType);
            Assert.AreSame(character, r[0].Target);
        }

        [Test]
        public void Prompt_DescribesTheAction()
        {
            StringAssert.Contains("[E] 抓住 吊環", DesktopIntentMapper.PromptFor(new FakeGrabbable { InteractableName = "吊環" }, _state));
            HoldSomething();
            StringAssert.Contains("[F] 放開", DesktopIntentMapper.PromptFor(null, _state));
        }
    }
}
