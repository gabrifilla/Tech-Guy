using NUnit.Framework;
using UnityEditor;

namespace TechGuy.Tests
{
    /// <summary>Asura Form prototype: pure rules and the corrected copy of the burst.</summary>
    public sealed class AsuraFormTests
    {
        [Test]
        public void FormExpiresOnceAfterItsDuration()
        {
            var form = new AsuraFormState(new AsuraFormSettings()); form.Begin();
            Assert.IsFalse(form.Tick(5.9f)); Assert.IsTrue(form.IsActive);
            Assert.IsTrue(form.Tick(.2f), "The expiry is reported on its own tick, apart from the burst.");
            Assert.IsFalse(form.IsActive); Assert.IsFalse(form.Tick(1f));
        }

        [Test]
        public void KillsExtendOncePerEnemyUpToTheLimit()
        {
            var form = new AsuraFormState(new AsuraFormSettings()); form.Begin();
            Assert.IsTrue(form.RegisterKill(1)); Assert.IsFalse(form.RegisterKill(1));
            Assert.AreEqual(6.5f, form.Remaining, .001f);
            for (ulong enemy = 2; enemy < 20; enemy++) form.RegisterKill(enemy);
            Assert.AreEqual(9f, form.Remaining, .001f);
            form.End(); Assert.IsFalse(form.RegisterKill(99)); Assert.AreEqual(0f, form.Remaining);
        }

        [Test]
        public void FinisherGrowsAtTheHitThresholds()
        {
            var settings = new AsuraFormSettings(); var form = new AsuraFormState(settings); form.Begin();
            form.RegisterHits(settings.mediumHits - 1); Assert.AreEqual(AsuraFinisherSize.Small, form.FinisherSize);
            form.RegisterHits(1); Assert.AreEqual(AsuraFinisherSize.Medium, form.FinisherSize);
            form.RegisterHits(settings.largeHits - settings.mediumHits); Assert.AreEqual(AsuraFinisherSize.Large, form.FinisherSize);
            form.Begin(); Assert.AreEqual(0, form.Hits);
        }

        [Test]
        public void CorrectedAsuraLandsItsFinisherAtOnePointEightSecondsWithHitStop()
        {
            var ability = AssetDatabase.LoadAssetAtPath<BreakerGauntletAbility>(AsuraFormTestBuilder.AbilityPath);
            Assert.IsNotNull(ability);
            var impacts = ability.CombatProfile.ImpactEvents;
            Assert.AreEqual(17, ability.HitSteps.Count); Assert.AreEqual(17, impacts.Count);
            for (int i = 0; i < impacts.Count; i++) Assert.AreEqual(i, impacts[i].AreaHitStepIndex);
            Assert.AreEqual(1.8f, impacts[16].At * ability.activeTime, .001f);
            Assert.AreEqual(.14f, ability.CombatProfile.HitStopProfiles[impacts[16].HitStopProfileIndex].ClampedDuration, .001f);
        }
    }
}
