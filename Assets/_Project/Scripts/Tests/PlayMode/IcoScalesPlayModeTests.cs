using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace TechGuy.Tests
{
    /// <summary>23/12/2026: the Avanço, the Sequência and the Abalo drawn with Ico's scales. Presentation must never touch the damage.</summary>
    public sealed partial class BasicAttackR1PlayModeTests
    {
        private static readonly string[] ScaleCases =
        {
            "0", "1", "2", "1:" + GauntletLoudBoons.HurricaneId, "0:" + GauntletLoudBoons.ChainAdvanceId, "0:" + GauntletLoudBoons.LightningTrailId,
            "2:" + GauntletLoudBoons.AftershocksId, "2:" + GauntletLoudBoons.MagnetShockId, "2:" + GauntletLoudBoons.MeteorId
        };

        [UnityTest, Category("ICOSCALES")]
        public IEnumerator IcoScalesKeepTheSameDamageAndLeaveNothingBehind([ValueSource(nameof(ScaleCases))] string scaleCase)
        {
            yield return LoudRig();
            string[] parts = scaleCase.Split(':');
            if (parts.Length > 1) AcquireGauntletExpansion(parts[1]);
            var ability = (BreakerGauntletAbility)_player.CurrentWeapon.abilities[int.Parse(parts[0])];
            Vector3[] places = { new Vector3(0f, 0f, 3.6f), new Vector3(.6f, 0f, 1.4f) };
            var targets = new[] { EclipseTarget(places[0]), EclipseTarget(places[1]) };
            float damage = 0f;
            foreach (var target in targets) target.DamageReceived += (_, amount) => damage += amount;
            var field = IcoScaleField.Ensure(_player.gameObject, _player.HandTransform);
            Assert.IsTrue(field, "The look asset must load from Resources.");
            _eclipseCombat.LeapTargetOverride = new Vector3(0f, 0f, 2f);
            var totals = new float[2];
            try
            {
                for (int pass = 0; pass < 2; pass++)
                {
                    // A disabled field falls back to the previous effect: that run is the reference.
                    field.enabled = pass == 1; damage = 0f; bool drawn = false;
                    _agent.Warp(Vector3.zero); _player.transform.rotation = Quaternion.identity;
                    for (int i = 0; i < targets.Length; i++) targets[i].transform.position = places[i];
                    Physics.SyncTransforms(); yield return null;
                    _eclipseCombat.Use(ability);
                    Assert.IsTrue(_eclipseCombat.IsExecuting);
                    float end = Time.realtimeSinceStartup + 6f;
                    while ((_eclipseCombat.IsExecuting || _eclipseCombat.PendingChildCount > 0) && Time.realtimeSinceStartup < end)
                    {
                        drawn |= _eclipseCombat.LiveScaleCount > 0;
                        if (pass == 1) Assert.IsFalse(Object.FindAnyObjectByType<AttackAreaSwoosh>(), "The new drawing replaces the old one.");
                        yield return null;
                    }
                    Assert.AreEqual(pass == 1, drawn);
                    totals[pass] = damage;
                    if (pass == 0) yield return Seconds(.6f); // The previous effect fades out.
                }
                Assert.Greater(totals[0], 0f);
                Assert.AreEqual(totals[0], totals[1], .001f, "Same damage with either drawing.");
                yield return Seconds(2.2f); // The longest one is an open chain window.
                Assert.AreEqual(0, _eclipseCombat.LiveScaleCount);
            }
            finally { _eclipseCombat.LeapTargetOverride = null; }
        }

        [UnityTest, Category("ICOSCALES")]
        public IEnumerator AsuraScalesDrawTheLocksAndLeaveNothingWhetherItEndsOrIsCut([Values(false, true)] bool cut)
        {
            yield return LoudRig(); AcquireGauntletExpansion(GauntletLoudBoons.ColossalFistId);
            EclipseTarget(Vector3.forward * 3f); EclipseTarget(Vector3.right * 3f); Physics.SyncTransforms();
            int punches = 0;
            _eclipseCombat.AsuraSignals.Punched += _ => punches++;
            _eclipseCombat.AddAsuraEnergy(100); Assert.IsTrue(_eclipseHolder.TryUseAbility(3));
            float end = Time.realtimeSinceStartup + 4f;
            while (_eclipseCombat.AsuraElapsed < .5f && _eclipseCombat.IsExecuting && Time.realtimeSinceStartup < end) yield return null;
            Assert.Greater(_eclipseCombat.LiveScaleCount, 0, "The Ico is open and the threads are out.");
            if (cut) Assert.IsTrue(_eclipseCombat.TryStopEncounterOffense()); else yield return ExpansionIdle();
            yield return Seconds(1.2f);
            Assert.AreEqual(cut ? 0 : 1, punches);
            Assert.AreEqual(0, _eclipseCombat.LiveScaleCount);
        }

        [UnityTest, Category("ICOSCALES")]
        public IEnumerator IcoScalesAreCleanedByACancelAndByDisabling()
        {
            yield return LoudRig();
            AcquireGauntletExpansion(GauntletLoudBoons.AftershocksId);
            var abilities = _player.CurrentWeapon.abilities;
            _eclipseCombat.Use((BreakerGauntletAbility)abilities[0]);
            yield return Seconds(.1f);
            Assert.Greater(_eclipseCombat.LiveScaleCount, 0);
            _eclipseCombat.FinishForDodge();
            yield return Seconds(.7f);
            Assert.AreEqual(0, _eclipseCombat.LiveScaleCount, "A cancelled Avanço folds back into the arm.");

            _eclipseCombat.Use((BreakerGauntletAbility)abilities[2]);
            float end = Time.realtimeSinceStartup + 3f;
            while (_eclipseCombat.PendingChildCount == 0 && Time.realtimeSinceStartup < end) yield return null;
            Assert.Greater(_eclipseCombat.PendingChildCount, 0);
            Assert.Greater(_eclipseCombat.LiveScaleCount, 0);
            _eclipseCombat.enabled = false;
            Assert.AreEqual(0, _eclipseCombat.LiveScaleCount, "Nothing stays on screen, not even the rings still to come.");
        }
    }
}
