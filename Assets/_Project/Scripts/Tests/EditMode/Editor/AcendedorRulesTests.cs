using NUnit.Framework;
using UnityEngine;

namespace TechGuy.Tests
{
    /// <summary>O Acendedor, phase 1: what brings him down, combo variety and the exact areas of the pole.</summary>
    public sealed class AcendedorRulesTests
    {
        private readonly AcendedorTuning _tuning = new AcendedorTuning();

        [Test]
        public void AFlashOpensAWindowOnlyAfterTheLastOneAndNeverOverAnotherControl()
        {
            Assert.IsTrue(AcendedorRules.OpensWindow(20f, 15f, 0f, false, false, false));
            Assert.IsFalse(AcendedorRules.OpensWindow(14f, 15f, 0f, false, false, false));
            Assert.IsFalse(AcendedorRules.OpensWindow(20f, 15f, 0f, false, true, false));
            Assert.IsFalse(AcendedorRules.OpensWindow(20f, 15f, 0f, false, false, true));
        }

        [Test]
        public void TheLampHeIsPuttingOutSkipsTheCooldownButNotTheGuardNorAnotherControl()
        {
            Assert.IsTrue(AcendedorRules.OpensWindow(10f, 15f, 0f, true, false, false));
            Assert.IsFalse(AcendedorRules.OpensWindow(10f, 0f, 12f, true, false, false));
            Assert.IsFalse(AcendedorRules.OpensWindow(10f, 0f, 12f, false, false, false));
            Assert.IsFalse(AcendedorRules.OpensWindow(10f, 0f, 0f, true, true, false));
            Assert.IsFalse(AcendedorRules.OpensWindow(10f, 0f, 0f, true, false, true));
        }

        [Test]
        public void OnlyALampWhoseLightHeStandsInReachesHimWhateverTheHeight()
        {
            Assert.IsTrue(AcendedorRules.InsideLight(new Vector3(3.9f, 2f, 0f), Vector3.zero, 3.5f, .5f));
            Assert.IsFalse(AcendedorRules.InsideLight(new Vector3(4.1f, 0f, 0f), Vector3.zero, 3.5f, .5f));
            Assert.IsFalse(AcendedorRules.InsideLight(new Vector3(3f, 0f, 3f), Vector3.zero, 3.5f, .5f));
        }

        [Test]
        public void CombosNeverRepeatInARowAndStayInRange()
        {
            for (int last = -1; last < 3; last++)
                foreach (float roll in new[] { 0f, .34f, .67f, .999f, 1f })
                {
                    int next = AcendedorRules.NextCombo(last, 3, roll);
                    Assert.That(next, Is.InRange(0, 2));
                    Assert.AreNotEqual(last, next);
                }
            Assert.AreEqual(0, AcendedorRules.NextCombo(0, 1, .5f));
        }

        [Test]
        public void EveryComboHasThreeReadableBlowsWithAChangingRhythm()
        {
            Assert.GreaterOrEqual(_tuning.combos.Length, 3);
            foreach (var combo in _tuning.combos)
            {
                Assert.AreEqual(3, combo.strikes.Length, combo.name);
                Assert.AreNotEqual(combo.strikes[0].gapAfter, combo.strikes[1].gapAfter, combo.name);
                foreach (var strike in combo.strikes)
                {
                    Assert.GreaterOrEqual(strike.windup, AcendedorStrike.MinimumWindup, strike.name);
                    Assert.GreaterOrEqual(strike.gapAfter, AcendedorStrike.MinimumGap, strike.name);
                }
            }
            // Room to chase after the pause, before the idle limit forces the longest thrust.
            Assert.GreaterOrEqual(_tuning.maxIdleSeconds - _tuning.comboRecovery, .5f);
        }

        [Test]
        public void TheHookFallsOnDanteUpToItsReachAndTheSpinStaysOnTheBody()
        {
            var hook = new AcendedorStrike { shape = EnemyAttackShape.Circle, reach = 2f, castDistance = 4f };
            Assert.AreEqual(3f, AcendedorRules.Area(hook, Vector3.zero, Vector3.forward * 3f).Center.z, 1e-4f);
            Assert.AreEqual(4f, AcendedorRules.Area(hook, Vector3.zero, Vector3.forward * 9f).Center.z, 1e-4f);
            hook.castDistance = 0f;
            Assert.AreEqual(Vector3.zero, AcendedorRules.Area(hook, Vector3.zero, Vector3.forward * 9f).Center);
        }
    }
}
