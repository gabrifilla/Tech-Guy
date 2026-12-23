using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace TechGuy.Tests
{
    /// <summary>Etapa 5b (14/11/2026): each Manopla fusion changes something visible in the real Gauntlet executor.</summary>
    public sealed partial class BasicAttackR1PlayModeTests
    {
        private void AcquireFusion(string fusion, params string[] parts)
        {
            foreach (string part in parts) AcquireGauntletExpansion(part);
            AcquireGauntletExpansion(fusion);
        }

        private static IEnumerator Seconds(float seconds) { yield return new WaitForSeconds(seconds); }

        [UnityTest, Category("ETAPA5B")]
        public IEnumerator ETAPA5BMeteorRainLeavesBurningCratersAndCallsMeteorsOntoThem()
        {
            yield return LoudRig();
            AcquireFusion(GauntletFusions.MeteorRainId, GauntletLoudBoons.ChainAdvanceId, GauntletLoudBoons.MeteorId);
            var target = EclipseTarget(Vector3.forward * 3.6f);
            var fire = WatchProducer(target, GauntletFusions.MeteorRainId);
            Assert.IsTrue(_eclipseHolder.TryUseAbility(0)); yield return ExpansionIdle();
            Assert.AreEqual(1, _eclipseCombat.RainPointCount, "A Q that hits leaves a crater.");
            yield return Seconds(1.2f);
            int craterHits = fire.Count;
            Assert.GreaterOrEqual(craterHits, 1, "The crater burns whoever stands in it.");
            _eclipseCombat.LeapTargetOverride = _player.transform.position + new Vector3(-5f, 0f, 0f);
            try
            {
                Assert.IsTrue(_eclipseHolder.TryUseAbility(2)); yield return ExpansionIdle();
                yield return Seconds(.6f);
            }
            finally { _eclipseCombat.LeapTargetOverride = null; }
            Assert.AreEqual(0, _eclipseCombat.RainPointCount, "The Abalo Aéreo landing spends the craters.");
            Assert.Greater(fire.Count, craterHits, "A fire meteor falls onto the crater, far from the landing.");
            Assert.IsFalse(fire.EnergyEligible, "Fusion hits never generate Asura.");
        }

        [UnityTest, Category("ETAPA5B")]
        public IEnumerator ETAPA5BFireTornadoKeepsBurningWhereTheSpinEnded()
        {
            yield return LoudRig();
            AcquireFusion(GauntletFusions.FireTornadoId, GauntletLoudBoons.HurricaneId, GauntletLoudBoons.AftershocksId);
            var target = EclipseTarget(Vector3.back * 1.6f);
            var tornado = WatchProducer(target, GauntletFusions.FireTornadoId);
            Assert.IsTrue(_eclipseHolder.TryUseAbility(1)); yield return ExpansionIdle();
            yield return Seconds(1.5f);
            Assert.GreaterOrEqual(tornado.Count, 3, "The tornado pulses on an enemy standing in it.");
            Assert.IsFalse(tornado.EnergyEligible);
        }

        [UnityTest, Category("ETAPA5B")]
        public IEnumerator ETAPA5BCycloneEyePullsFreezesAndShatters()
        {
            yield return LoudRig();
            AcquireFusion(GauntletFusions.CycloneEyeId, GauntletLoudBoons.HurricaneId, GauntletLoudBoons.MagnetShockId);
            var common = EclipseTarget(new Vector3(3.6f, 0f, 0f)); common.gameObject.AddComponent<SoftGroupingService>();
            var shatter = WatchProducer(common, GauntletFusions.CycloneEyeId);
            float start = Vector3.Distance(Flat(common.transform.position), Flat(_player.transform.position));
            Assert.IsTrue(_eclipseHolder.TryUseAbility(1)); yield return ExpansionIdle();
            float end = Vector3.Distance(Flat(common.transform.position), Flat(_player.transform.position));
            Assert.Less(end, start - 1f, "The spin pulls a common enemy in.");
            Assert.IsTrue(ProtocolElementQuery.HasChill(common), "The spin freezes what it hits.");
            Assert.GreaterOrEqual(shatter.Count, 1, "The frozen enemy shatters at the end of the spin.");
        }

        [UnityTest, Category("ETAPA5B")]
        public IEnumerator ETAPA5BFrozenHuntFreezesMarkedEnemiesAndRefundsTheChain()
        {
            yield return LoudRig();
            AcquireFusion(GauntletFusions.FrozenHuntId, GauntletLoudBoons.PhantomStepId, GauntletLoudBoons.ChainAdvanceId);
            EclipseTarget(Vector3.forward * 3.6f);
            Assert.IsTrue(_eclipseHolder.TryUseAbility(0)); yield return ExpansionIdle();
            Assert.AreEqual(GauntletLoudBoons.ChainRecasts, _eclipseCombat.ChainChargesLeft);
            Vector3 here = _player.transform.position;
            var marked = EclipseTarget(here + new Vector3(-3f, 0f, 2.5f));
            EclipseTarget(here + new Vector3(2.4f, 0f, 1.2f)); // nearer, but not marked
            _eclipseCombat.OnDashFinished(here + new Vector3(-5f, 0f, 2.5f), here + new Vector3(-1f, 0f, 2.5f));
            Assert.IsTrue(_eclipseCombat.IsPhantomMarked(marked));
            Assert.IsTrue(ProtocolElementQuery.HasChill(marked), "The dash freezes the enemy it marks.");
            float health = marked.health;
            Assert.IsTrue(_eclipseHolder.TryUseAbility(0)); yield return ExpansionIdle();
            Assert.Less(marked.health, health, "The chain hunts the marked enemy first.");
            Assert.AreEqual(GauntletLoudBoons.ChainRecasts, _eclipseCombat.ChainChargesLeft, "A hop onto a marked enemy hands its charge back.");
        }

        [UnityTest, Category("ETAPA5B")]
        public IEnumerator ETAPA5BJudgementFistChainsLightningBetweenEnemies()
        {
            yield return LoudRig();
            AcquireFusion(GauntletFusions.JudgementFistId, GauntletLoudBoons.ColossalFistId, GauntletLoudBoons.AftershocksId);
            var first = EclipseTarget(Vector3.forward * 3f);
            var second = EclipseTarget(new Vector3(3.5f, 0f, 3f));
            var third = EclipseTarget(new Vector3(-3.5f, 0f, 3.5f));
            var a = WatchProducer(first, GauntletFusions.JudgementFistId);
            var b = WatchProducer(second, GauntletFusions.JudgementFistId);
            var c = WatchProducer(third, GauntletFusions.JudgementFistId);
            _eclipseCombat.AddAsuraEnergy(100000);
            Assert.IsTrue(_eclipseHolder.TryUseAbility(3)); yield return ExpansionIdle();
            yield return Seconds(.6f);
            Assert.AreEqual(3, a.Count + b.Count + c.Count, "The bolt jumps once onto each enemy in reach.");
            Assert.IsFalse(a.EnergyEligible || b.EnergyEligible || c.EnergyEligible);
        }

        [UnityTest, Category("ETAPA5B")]
        public IEnumerator ETAPA5BLiveFenceLinksTwoTrails()
        {
            yield return LoudRig();
            AcquireFusion(GauntletFusions.LiveFenceId, GauntletLoudBoons.LightningTrailId, GauntletLoudBoons.BlastDashId);
            var between = EclipseTarget(new Vector3(2f, 0f, 2f));
            var fence = WatchProducer(between, GauntletFusions.LiveFenceId);
            _eclipseCombat.OnDashFinished(Vector3.zero, new Vector3(4f, 0f, 0f));
            _eclipseCombat.OnDashFinished(new Vector3(0f, 0f, 4f), new Vector3(4f, 0f, 4f));
            yield return Seconds(1f);
            Assert.GreaterOrEqual(fence.Count, 2, "The fence between the two trails pulses on an enemy standing on it.");
        }

        [UnityTest, Category("ETAPA5B")]
        public IEnumerator ETAPA5BMouthguardBlocksOnlyTheFirstHitOfTheRoom()
        {
            yield return LoudRig();
            var guard = _player.gameObject.AddComponent<MouthguardHighGuard>();
            guard.Arm();
            float health = _player.health;
            _player.TakeDamage(10f);
            Assert.AreEqual(health, _player.health, "Guarda alta blocks the first hit.");
            Assert.AreEqual(1, guard.BlockedHits);
            _player.TakeDamage(10f);
            Assert.Less(_player.health, health, "Only the first hit of the room is blocked.");
            Object.Destroy(guard);
        }

        [UnityTest, Category("ETAPA5B")]
        public IEnumerator ETAPA5BTitanicStormGrantsConductorAndDetonation()
        {
            yield return LoudRig();
            AcquireGauntletExpansion(TitanicFistsDefinition.Id); AcquireGauntletExpansion(GauntletLoudBoons.HurricaneId);
            var apply = typeof(RunBoons).GetMethod("ApplyOffer", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(apply);
            var offer = new RunBoons.Offer(GauntletFusions.TitanicStormId, "Tempestade Titânica", "");
            Assert.IsTrue((bool)apply.Invoke(_eclipseRun, new object[] { offer, true }));
            Assert.IsTrue(_eclipseRun.WeaponModifiers.Expansion.Has(GauntletFusions.TitanicStormId));
            Assert.AreEqual(1, _eclipseRun.Protocols.Rank(ProtocolKind.Conductor));
            Assert.AreEqual(1, _eclipseRun.Protocols.Rank(ProtocolKind.Detonation));
        }
    }
}
