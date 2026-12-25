using NUnit.Framework;
using UnityEngine;

namespace TechGuy.Tests
{
    /// <summary>Blackout rule of the noir enemies: who shows, who is seen, how long a lamp flash stuns.</summary>
    public sealed class NoirEnemyRulesTests
    {
        private readonly NoirEnemyTuning _tuning = new NoirEnemyTuning();

        [Test]
        public void OnlyEyesShowInTheDarkUntilLightDistanceOrCombatRevealsTheBody()
        {
            const float far = 8f, never = float.PositiveInfinity;
            Assert.IsFalse(NoirEnemyRules.IsRevealed(true, false, far, never, _tuning));
            Assert.IsTrue(NoirEnemyRules.IsRevealed(false, false, far, never, _tuning), "Rule off reveals everyone.");
            Assert.IsTrue(NoirEnemyRules.IsRevealed(true, true, far, never, _tuning));
            Assert.IsTrue(NoirEnemyRules.IsRevealed(true, false, 2.4f, never, _tuning));
            Assert.IsTrue(NoirEnemyRules.IsRevealed(true, false, far, 1.4f, _tuning));
            Assert.IsFalse(NoirEnemyRules.IsRevealed(true, false, far, 1.6f, _tuning));
        }

        [Test]
        public void ShootersLoseAnUnlitDanteUnlessHeIsClose()
        {
            Assert.IsFalse(NoirEnemyRules.SeesPlayer(true, false, 6f, _tuning));
            Assert.IsTrue(NoirEnemyRules.SeesPlayer(true, false, 2.4f, _tuning));
            Assert.IsTrue(NoirEnemyRules.SeesPlayer(true, true, 6f, _tuning));
            Assert.IsTrue(NoirEnemyRules.SeesPlayer(false, false, 6f, _tuning));
            Assert.IsTrue(NoirEnemyRules.NeedsSight(ArchetypeId.SpreadShooter));
            Assert.IsFalse(NoirEnemyRules.NeedsSight(ArchetypeId.Grunt));
            Assert.IsFalse(NoirEnemyRules.NeedsSight(null));
        }

        [Test]
        public void FlashStunsCommonsLongerThanElitesAndNeverTheBoss()
        {
            Assert.AreEqual(1f, NoirEnemyRules.FlashStunSeconds(EnemyRank.Normal, ReactionCategory.SmallMob, 0f, _tuning));
            Assert.AreEqual(1f, NoirEnemyRules.FlashStunSeconds(EnemyRank.Normal, ReactionCategory.MediumMob, 0f, _tuning));
            Assert.AreEqual(.4f, NoirEnemyRules.FlashStunSeconds(EnemyRank.Elite, ReactionCategory.SmallMob, .25f, _tuning));
            Assert.AreEqual(0f, NoirEnemyRules.FlashStunSeconds(EnemyRank.Boss, ReactionCategory.Boss, .7f, _tuning));
            Assert.AreEqual(0f, NoirEnemyRules.FlashStunSeconds(EnemyRank.Normal, ReactionCategory.SmallMob, 1f, _tuning));
        }

        [Test]
        public void FlankGoesToTheSideOfDanteNearestToTheEnemy()
        {
            Vector3 left = NoirEnemyRules.FlankOffset(Vector3.zero, Vector3.right, new Vector3(-1f, 0f, 8f), 3f);
            Vector3 right = NoirEnemyRules.FlankOffset(Vector3.zero, Vector3.right, new Vector3(1f, 0f, 8f), 3f);
            Assert.AreEqual(-3f, left.x, 1e-4f);
            Assert.AreEqual(3f, right.x, 1e-4f);
            Assert.AreEqual(Vector3.zero, NoirEnemyRules.FlankOffset(Vector3.zero, Vector3.up, Vector3.one, 3f));
        }
    }
}
