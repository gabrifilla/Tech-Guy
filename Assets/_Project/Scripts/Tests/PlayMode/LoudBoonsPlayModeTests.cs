using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace TechGuy.Tests
{
    /// <summary>Etapa 5a (14/11/2026): each loud boon changes something visible in the real Gauntlet executor.</summary>
    public sealed partial class BasicAttackR1PlayModeTests
    {
        private sealed class ProducerHits { public int Count; public float Damage; public bool EnergyEligible; }

        private IEnumerator LoudRig()
        {
            if (!_navMesh) Assert.IsTrue(TryBakeFullFloor()); BuildPlayer(Vector3.zero);
            _player.gameObject.AddComponent<AudioListener>();
            _eclipseHolder = _player.gameObject.AddComponent<AbilityHolder>();
            _player.EquipWeapon(Resources.Load<WeaponScript>(WeaponLoadout.ResourcePaths[0])); _eclipseHolder.RefreshLoadout();
            _eclipseRun = _player.gameObject.AddComponent<RunBoons>(); yield return null;
            _eclipseCombat = _player.GetComponent<BreakerGauntletCombat>();
            SetPrivate(_player, "baseMaxMana", 1000f); SetPrivate(_player, "_manaRegenerationPercentPerSecond", 0f);
            _player.RefreshResourceStats(true); _player.transform.rotation = Quaternion.identity;
        }

        private ProducerHits WatchProducer(Actor target, string producer)
        {
            var hits = new ProducerHits();
            target.DamageReceived += (_, amount) =>
            {
                var context = _player.CurrentGauntletImpactContext;
                if (context?.ProducerId != producer) return;
                hits.Count++; hits.Damage += amount; hits.EnergyEligible |= context.EnergyEligible;
            };
            return hits;
        }

        [UnityTest, Category("ETAPA5A")]
        public IEnumerator ETAPA5AChainAdvanceRecastsQTowardsTheNextEnemyWithoutCooldown()
        {
            yield return LoudRig(); AcquireGauntletExpansion(GauntletLoudBoons.ChainAdvanceId);
            // The native Q strikes at the end of its 2.8 m advance.
            EclipseTarget(Vector3.forward * 3.6f);
            var second = EclipseTarget(new Vector3(3f, 0f, 7.5f));
            float secondHealth = second.health;
            Assert.IsTrue(_eclipseHolder.TryUseAbility(0)); yield return ExpansionIdle();
            Assert.IsTrue(_eclipseCombat.CanChainAdvance, "A Q that hits opens the chain window.");
            Assert.AreEqual(GauntletLoudBoons.ChainRecasts, _eclipseCombat.ChainChargesLeft);
            Assert.IsTrue(_eclipseHolder.TryUseAbility(0), "Q inside the window re-advances despite the cooldown.");
            yield return ExpansionIdle();
            Assert.Less(second.health, secondHealth, "The chained advance reaches and hits the next enemy.");
            Vector3 gap = second.transform.position - _player.transform.position; gap.y = 0f;
            Assert.Less(gap.magnitude, 2.6f);
            Assert.AreEqual(GauntletLoudBoons.ChainRecasts - 1, _eclipseCombat.ChainChargesLeft);
        }

        [UnityTest, Category("ETAPA5A")]
        public IEnumerator ETAPA5AHurricaneHitsBehindThePlayer()
        {
            yield return LoudRig(); AcquireGauntletExpansion(GauntletLoudBoons.HurricaneId);
            var behind = EclipseTarget(Vector3.back * 1.6f);
            float health = behind.health;
            Assert.IsTrue(_eclipseHolder.TryUseAbility(1)); yield return ExpansionIdle();
            Assert.Less(behind.health, health, "The spin reaches enemies behind; the native Sequência only strikes forward.");
        }

        [UnityTest, Category("ETAPA5A")]
        public IEnumerator ETAPA5AMeteorLeapsToTheRequestedPointAndSlamsThere()
        {
            yield return LoudRig(); AcquireGauntletExpansion(GauntletLoudBoons.MeteorId);
            _eclipseCombat.LeapTargetOverride = new Vector3(0f, 0f, 5f);
            var landingTarget = EclipseTarget(new Vector3(0f, 0f, 6f));
            float health = landingTarget.health;
            try
            {
                Assert.IsTrue(_eclipseHolder.TryUseAbility(2)); yield return ExpansionIdle();
                Vector3 landing = _player.transform.position; landing.y = 0f;
                Assert.Less(Vector3.Distance(landing, new Vector3(0f, 0f, 5f)), .8f, "Lands at the requested point.");
                Assert.Less(landingTarget.health, health, "The wave hits around the landing.");
                float before = _player.health;
                _player.TakeDamage(1f);
                Assert.Less(_player.health, before, "Leap immunity ends with the leap.");
            }
            finally { _eclipseCombat.LeapTargetOverride = null; }
        }

        [UnityTest, Category("ETAPA5A")]
        public IEnumerator ETAPA5AMagnetShockPullsCommonsAndBarelyMovesElites()
        {
            yield return LoudRig(); AcquireGauntletExpansion(GauntletLoudBoons.MagnetShockId);
            var common = EclipseTarget(new Vector3(3.4f, 0f, 0f)); common.gameObject.AddComponent<SoftGroupingService>();
            var elite = EclipseTarget(new Vector3(-3.4f, 0f, 0f), rank: EnemyRank.Elite); elite.gameObject.AddComponent<SoftGroupingService>();
            Assert.IsTrue(_eclipseHolder.TryUseAbility(2)); yield return ExpansionIdle();
            float commonGap = Vector3.Distance(Flat(common.transform.position), Flat(_player.transform.position));
            float eliteGap = Vector3.Distance(Flat(elite.transform.position), Flat(_player.transform.position));
            Assert.Less(commonGap, 2.2f, "A common enemy is pulled close.");
            Assert.Greater(eliteGap, 2.6f, "An elite resists most of the pull.");
        }

        [UnityTest, Category("ETAPA5A")]
        public IEnumerator ETAPA5AAftershocksAddTwoGrowingRingsWithoutAsura()
        {
            yield return LoudRig(); AcquireGauntletExpansion(GauntletLoudBoons.AftershocksId);
            var outer = EclipseTarget(Vector3.back * 3f);
            var rings = WatchProducer(outer, GauntletLoudBoons.AftershocksId);
            Assert.IsTrue(_eclipseHolder.TryUseAbility(2)); yield return ExpansionIdle();
            Assert.AreEqual(2, rings.Count, "Both rings reach 3 m behind the player.");
            Assert.IsFalse(rings.EnergyEligible, "Derived rings never generate Asura.");
        }

        [UnityTest, Category("ETAPA5A")]
        public IEnumerator ETAPA5ALightningTrailHurtsWhoStandsOnTheAdvancePath()
        {
            yield return LoudRig(); AcquireGauntletExpansion(GauntletLoudBoons.LightningTrailId);
            var onPath = EclipseTarget(new Vector3(.6f, 0f, 1.4f)); // beside the path, behind the native strike
            var trail = WatchProducer(onPath, GauntletLoudBoons.LightningTrailId);
            Assert.IsTrue(_eclipseHolder.TryUseAbility(0)); yield return ExpansionIdle();
            Assert.GreaterOrEqual(trail.Count, 2, "The trail pulses on an enemy standing on the path.");
            Assert.IsFalse(trail.EnergyEligible);
        }

        [UnityTest, Category("ETAPA5A")]
        public IEnumerator ETAPA5AColossalFistLandsAheadAtTheEndOfAsura()
        {
            yield return LoudRig(); AcquireGauntletExpansion(GauntletLoudBoons.ColossalFistId);
            var ahead = EclipseTarget(Vector3.forward * 3f);
            var fist = WatchProducer(ahead, GauntletLoudBoons.ColossalFistId);
            _eclipseCombat.AddAsuraEnergy(100000);
            Assert.IsTrue(_eclipseCombat.IsReady);
            Assert.IsTrue(_eclipseHolder.TryUseAbility(3)); yield return ExpansionIdle();
            Assert.AreEqual(1, fist.Count, "One giant fist per Asura.");
            Assert.IsFalse(fist.EnergyEligible);
        }

        [UnityTest, Category("ETAPA5A")]
        public IEnumerator ETAPA5ADoubleDashAndFightRhythm()
        {
            yield return LoudRig();
            AcquireGauntletExpansion(GauntletLoudBoons.DoubleDashId); AcquireGauntletExpansion(GauntletLoudBoons.FightRhythmId);
            var camera = new GameObject("Loud dash camera").AddComponent<Camera>(); camera.tag = "MainCamera";
            _spawned.Add(camera.gameObject); camera.transform.position = new Vector3(0f, 10f, -6f); camera.transform.LookAt(Vector3.zero);
            var dash = ScriptableObject.CreateInstance<DashScript>(); dash.cooldownTime = 2f;
            var owner = _player.gameObject;
            try
            {
                Assert.AreEqual(2, dash.MaxCharges(owner)); Assert.AreEqual(2, dash.ReadyCharges(owner));
                dash.Activate(owner); yield return new WaitForSeconds(.35f);
                Assert.AreEqual(1, dash.ReadyCharges(owner)); Assert.AreEqual(0f, dash.GetRemainingCooldown(owner), "A second charge is ready.");
                dash.Activate(owner); yield return new WaitForSeconds(.35f);
                Assert.AreEqual(0, dash.ReadyCharges(owner)); Assert.Greater(dash.GetRemainingCooldown(owner), 1f);
                float before = dash.GetRemainingCooldown(owner);
                var context = _eclipseCombat.BeginBasicExecution();
                _eclipseCombat.OnBasicImpact(context, Vector3.zero, Vector3.forward, 2f, new Vector3(2f, 2f, 2f), 1, dash);
                _eclipseCombat.EnergyPolicy.Close(context);
                Assert.AreEqual(before - GauntletLoudBoons.RhythmCooldownCut, dash.GetRemainingCooldown(owner), .05f,
                    "A basic that hits shortens the pending recharge.");
            }
            finally { Object.Destroy(dash); }
        }

        [UnityTest, Category("ETAPA5A")]
        public IEnumerator ETAPA5ABlastDashAndPhantomStep()
        {
            yield return LoudRig();
            AcquireGauntletExpansion(GauntletLoudBoons.BlastDashId); AcquireGauntletExpansion(GauntletLoudBoons.PhantomStepId);
            var crossed = EclipseTarget(new Vector3(0f, 0f, 2f));
            var nearEnd = EclipseTarget(new Vector3(1.5f, 0f, 4.5f));
            var far = EclipseTarget(new Vector3(6f, 0f, 0f));
            var blast = WatchProducer(nearEnd, GauntletLoudBoons.BlastDashId);
            float farHealth = far.health;
            _eclipseCombat.OnDashFinished(Vector3.zero, new Vector3(0f, 0f, 4f));
            Assert.AreEqual(1, blast.Count, "The ring at the end of the dash hits.");
            Assert.AreEqual(farHealth, far.health, "Outside the 2.5 m ring nothing happens.");
            Assert.IsTrue(_eclipseCombat.IsPhantomMarked(crossed), "The dash crossed this enemy.");
            Assert.IsFalse(_eclipseCombat.IsPhantomMarked(far));
            var crit = WatchProducer(crossed, GauntletLoudBoons.PhantomStepId);
            var context = _eclipseCombat.BeginBasicExecution();
            _eclipseCombat.OnBasicImpact(context, new Vector3(0f, 0f, 1f), Vector3.forward, 2f, new Vector3(2f, 2f, 2f), 1, null);
            _eclipseCombat.EnergyPolicy.Close(context);
            yield return null;
            Assert.AreEqual(1, crit.Count, "The next basic on a marked enemy lands the crit.");
            Assert.IsFalse(_eclipseCombat.IsPhantomMarked(crossed), "The mark is spent.");
        }

        private static Vector3 Flat(Vector3 value) { value.y = 0f; return value; }
    }
}
