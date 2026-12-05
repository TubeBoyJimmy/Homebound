using NUnit.Framework;
using Homebound.Core;

namespace Homebound.Tests.EditMode
{
    /// <summary>R1：角色年齡規則（DESIGN.md §1.1）。</summary>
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
    }
}
