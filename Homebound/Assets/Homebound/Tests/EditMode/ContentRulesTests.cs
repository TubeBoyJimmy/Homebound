using NUnit.Framework;
using Homebound.Core;

namespace Homebound.Tests.EditMode
{
    /// <summary>R1、R8、R17、R18：可以用資料檢查的內容規則（DESIGN.md §1）。</summary>
    public class ContentRulesTests
    {
        [Test]
        public void CharacterAge_Missing_IsRejected()
        {
            Assert.IsFalse(ContentRules.IsAllowedCharacterAge(0), "沒填年齡（0）必須被擋下");
        }

        [Test]
        public void CharacterAge_BelowMinimum_IsRejected()
        {
            Assert.IsFalse(ContentRules.IsAllowedCharacterAge(ContentRules.MinimumCharacterAge - 1));
        }

        [Test]
        public void CharacterAge_AtMinimum_IsAllowed()
        {
            Assert.IsTrue(ContentRules.IsAllowedCharacterAge(ContentRules.MinimumCharacterAge));
        }

        [Test]
        public void Leads_StatedAges_AreAllowed()
        {
            // DESIGN.md §2.2：女主角 24 歲、男主角 30 歲
            Assert.IsTrue(ContentRules.IsAllowedCharacterAge(24));
            Assert.IsTrue(ContentRules.IsAllowedCharacterAge(30));
        }

        [Test]
        public void ValidateCharacter_ReportsMissingAndLowAge()
        {
            Assert.IsNotEmpty(ContentRules.ValidateCharacter(new CharacterProfile { id = "x", age = 0 }));
            Assert.IsNotEmpty(ContentRules.ValidateCharacter(new CharacterProfile { id = "x", age = 19 }));
            Assert.IsEmpty(ContentRules.ValidateCharacter(new CharacterProfile { id = CharacterIds.Heroine, age = 24 }));
        }

        [Test]
        public void R8_AsleepClosesGate_AwakeDoesNot()
        {
            Assert.IsTrue(ContentRules.ClosesConsentGate(ParticipantCondition.Asleep));
            Assert.IsFalse(ContentRules.ClosesConsentGate(ParticipantCondition.Awake));
        }

        [Test]
        public void R18_PrivateLocationWithPassengers_IsRejected()
        {
            var depotCar = new LocationProfile { id = "depot_car", privacy = LocationPrivacy.Private, hasPassengers = true };
            Assert.IsNotEmpty(ContentRules.ValidateLocation(depotCar));
        }

        [Test]
        public void R17_LocationsThatFollowTheRules_Pass()
        {
            Assert.IsEmpty(ContentRules.ValidateLocation(new LocationProfile { id = "train_car", privacy = LocationPrivacy.Public, hasPassengers = true }));
            Assert.IsEmpty(ContentRules.ValidateLocation(new LocationProfile { id = "depot_car", privacy = LocationPrivacy.Private, hasPassengers = false }));
        }
    }
}
