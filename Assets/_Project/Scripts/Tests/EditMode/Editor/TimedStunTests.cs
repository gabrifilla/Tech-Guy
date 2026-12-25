using NUnit.Framework;
using UnityEngine;

namespace TechGuy.Tests
{
    /// <summary>Stun for a set time, outside a posture break (burst lamps of the noir rooms).</summary>
    public sealed class TimedStunTests
    {
        private static PostureReactionState State(EnemyRank rank = EnemyRank.Normal)
            => new PostureReactionState(new ReactionConfiguration(rank), 100f, 1f, 0f, 0f);

        [Test]
        public void LastsItsTimeAndLeavesPostureAlone()
        {
            var state = State();
            Assert.IsTrue(state.StartTimedStun(1f));
            Assert.IsTrue(state.IsStunned); Assert.IsTrue(state.IsControlLocked);
            Assert.IsFalse(state.IsVulnerable); Assert.IsFalse(state.IsBreakImmune); Assert.AreEqual(100f, state.CurrentStance);
            state.Advance(.9f); Assert.IsTrue(state.IsStunned);
            state.Advance(.2f); Assert.IsFalse(state.IsStunned);
        }

        [Test]
        public void NeverShortensALongerControl()
        {
            var state = State();
            int token = state.StartEffect(StanceBreakEffect.Stun, 2f);
            Assert.IsFalse(state.StartTimedStun(1f));
            Assert.AreEqual(2f, state.Remaining(token), 1e-4f);
            foreach (float invalid in new[] { 0f, -1f, float.NaN }) Assert.IsFalse(State().StartTimedStun(invalid));
        }

        [Test]
        public void ABreakDuringItStillGetsItsOwnStun([Values(EnemyRank.Normal, EnemyRank.Elite)] EnemyRank rank)
        {
            var state = State(rank);
            Assert.IsTrue(state.StartTimedStun(.5f));
            Assert.AreNotEqual(0, state.StartEffect(StanceBreakEffect.Stun, 1f));
            state.Advance(.7f); Assert.IsTrue(state.IsStunned);
        }

        [Test]
        public void ControllerRefusesImmuneAndNeverAnnouncesABreak()
        {
            var enemy = new GameObject("Enemy");
            try
            {
                var reaction = enemy.AddComponent<CombatReactionController>();
                int breaks = 0; reaction.StanceBroken += _ => breaks++;
                reaction.ConfigureStance(EnemyRank.Normal, 100f, 1f, 0f, 0f, 0f, 1f, 0f, 0f);
                Assert.IsFalse(reaction.TryApplyStun(1f)); Assert.IsFalse(reaction.IsStunned);
                reaction.ConfigureStance(EnemyRank.Normal, 100f, 1f, 0f, 0f, 0f, 0f, 0f, 0f);
                Assert.IsTrue(reaction.TryApplyStun(1f)); Assert.IsTrue(reaction.IsStunned);
                Assert.AreEqual(100f, reaction.CurrentStance); Assert.IsFalse(reaction.IsVulnerable); Assert.AreEqual(0, breaks);
            }
            finally { Object.DestroyImmediate(enemy); }
        }
    }
}
