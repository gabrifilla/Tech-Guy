#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace TechGuy.Tests
{
    public sealed partial class BasicAttackR1PlayModeTests
    {
        private GolpesTest _golpes;
        private IEnumerator AddGolpes()
        {
            _golpes = _player.gameObject.AddComponent<GolpesTest>();
            _golpes.Configure(Resources.Load<WeaponScript>(WeaponLoadout.ResourcePaths[0])); _golpes.Set(false, false, false);
            float end = Time.realtimeSinceStartup + 3f;
            while (!_golpes.Ready) { Assert.Less(Time.realtimeSinceStartup, end); yield return null; }
        }

        private void OwnGolpe(string id)
            => Assert.IsTrue(BoonExpansionCatalog.TryAcquire(id, _titanRun.WeaponModifiers, _titanRun.RunWeapon, _titanRun.Protocols, out string error), error);

        [UnityTest]
        public IEnumerator GolpesTurnedOffAreTodaysPunches()
        {
            BuildAuthoredBasicPlayer(); yield return null; _player.Stats.criticalChance = 0f;
            var victim = BasicVictim(Vector3.forward * 1.2f); victim.SetMaxHealth(100000); victim.RestoreHealthToMax(); Physics.SyncTransforms();
            var today = new List<float>(); yield return ThreePunches(victim, today);
            var asset = _player.CurrentWeapon; yield return AddGolpes(); var golpes = _golpes;
            golpes.Set(true, true, true); golpes.Set(false, false, false); yield return null;
            Assert.AreNotSame(asset, _player.CurrentWeapon);
            var off = new List<float>(); yield return ThreePunches(victim, off);
            Assert.AreEqual(3, today.Count); Assert.AreEqual(3, off.Count);
            for (int i = 0; i < 3; i++) Assert.AreEqual(today[i], off[i], .001f, "Punch " + i);
            Assert.AreEqual(asset.attackSpeed, _player.GetAttackInterval(_player.CurrentWeapon.attackSpeed), .0001f);
            for (int slot = 0; slot < 4; slot++)
                Assert.AreEqual(JsonUtility.ToJson(asset.abilities[slot]), JsonUtility.ToJson(_player.CurrentWeapon.abilities[slot]), "Skill " + slot);
            Assert.IsFalse(golpes.Busy);
            golpes.Set(true, false, false); yield return null;
            var heavy = new List<float>(); yield return ThreePunches(victim, heavy);
            for (int i = 0; i < 3; i++) Assert.AreEqual(today[i] * 1.5f, heavy[i], .001f, "Heavy punch " + i);
            Assert.AreEqual(.28f, _player.GetAttackInterval(_player.CurrentWeapon.attackSpeed), .0001f);
            golpes.Set(false, false, false);
        }

        private IEnumerator ThreePunches(Actor victim, List<float> damage)
        {
            System.Action<Actor, float> note = (_, amount) => damage.Add(amount); victim.DamageReceived += note;
            for (int punch = 0; punch < 3; punch++)
            {
                float end = Time.realtimeSinceStartup + 3f;
                while (!_controls.TryDirectionalBasicAttack(_player.transform.position + Vector3.forward * 4f))
                { Assert.Less(Time.realtimeSinceStartup, end); yield return null; }
                yield return WaitForBasicEnd();
            }
            victim.DamageReceived -= note;
        }

        [UnityTest]
        public IEnumerator GolpesAirFistLeavesOnlyTheThirdPunchUnlessReinforced()
        {
            BuildAuthoredBasicPlayer(); yield return null; _player.Stats.criticalChance = 0f;
            var victim = BasicVictim(Vector3.forward * 1.2f); victim.SetMaxHealth(100000); victim.RestoreHealthToMax(); Physics.SyncTransforms();
            yield return AddGolpes(); var golpes = _golpes;
            // The damage of a punch is noted before its fist leaves, so the count is the number of the punch.
            var punches = new List<float>(); var throwers = new List<int>(); int charges = 0;
            golpes.Signals.FistBorn += _ => throwers.Add(punches.Count); golpes.Signals.ChargeChanged += _ => charges++;
            golpes.Set(false, true, false); yield return null; yield return ThreePunches(victim, punches);
            CollectionAssert.AreEqual(new[] { 3 }, throwers, "Normal");
            punches.Clear(); throwers.Clear(); golpes.Set(false, true, false, true); yield return null; yield return ThreePunches(victim, punches);
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, throwers, "Reinforced");
            throwers.Clear(); golpes.Set(false, true, true); yield return null;
            Assert.IsTrue(_controls.TryDirectionalBasicAttack(_player.transform.position + Vector3.forward * 4f)); yield return WaitForBasicEnd();
            Assert.AreEqual(0, throwers.Count); Assert.AreEqual(1, charges, "Punch 1 still plants.");
            golpes.Set(false, false, false);
        }

        [UnityTest]
        public IEnumerator GolpesDominoKeepsItsLimitAndEnds()
        {
            yield return LoudRig(); _player.Stats.criticalChance = 0f;
            yield return AddGolpes(); var golpes = _golpes;
            int hits = 0, blasts = 0, chained = 0, ended = 0, born = 0;
            for (int i = 0; i < 20; i++)
                EclipseTarget(new Vector3((i % 4 - 1.5f) * .8f, 0f, 1.5f + i / 4 * .9f)).DamageReceived += (_, __) => hits++;
            golpes.Signals.FistBorn += _ => born++; golpes.Signals.FistEnded += _ => ended++;
            golpes.Signals.ChargeExploded += blast => { blasts++; if (blast.FromChain) chained++; };
            golpes.Set(true, true, true); yield return null;
            _eclipseCombat.AddAsuraEnergy(100); Assert.IsTrue(_eclipseHolder.TryUseAbility(3)); yield return ExpansionIdle();
            float end = Time.realtimeSinceStartup + 5f;
            while (golpes.Busy && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsFalse(golpes.Busy, "The chain ends by itself."); Assert.AreEqual(8, born); Assert.AreEqual(born, ended);
            Assert.Greater(blasts, 1); Assert.Greater(chained, 0);
            int derived = _eclipseCombat.BlowHook.LastAttack.Hits; Assert.LessOrEqual(derived, 32); Assert.Greater(derived, 12);
            Assert.LessOrEqual(hits, 20 + 32, "One punch per enemy, plus the limit.");
            Assert.AreEqual(0, _eclipseCombat.Energy, "Nothing derived charges the Asura.");
            Assert.AreEqual(0, _eclipseCombat.EnergyPolicy.RetainedRootCount);
            golpes.Set(false, false, false);
        }

        [UnityTest]
        public IEnumerator GolpesLeaveTheTornadoItsRays()
        {
            yield return PrepareTitanic(); GrantTitanicProtocol(ProtocolKind.Conductor); GrantTitanicProtocol(ProtocolKind.Detonation);
            _player.Stats.criticalChance = 0f;
            var runtime = _player.GetComponent<ProtocolRuntime>(); var combat = _player.GetComponent<BreakerGauntletCombat>();
            // One in the fist, one that only the fist of air and the tornado reach, and one that only a ray reaches.
            var near = BasicVictim(Vector3.forward * 1.2f); var far = BasicVictim(Vector3.forward * 5.4f); var beside = BasicVictim(new Vector3(2f, 0f, 5.4f));
            var victims = new[] { near, far, beside }; var places = System.Array.ConvertAll(victims, v => v.transform.position);
            foreach (var victim in victims) victim.SetMaxHealth(100000);
            var rays = new List<string>[2]; bool thrown = false;
            for (int round = 0; round < 2; round++)
            {
                if (round == 1)
                {
                    OwnGolpe(GauntletGolpeCatalog.AirFistId); OwnGolpe(GauntletGolpeCatalog.PlantedChargeId);
                    _player.GetComponent<AbilityHolder>().RefreshLoadout(); combat.BlowHook.Signals.FistHit += hit => thrown |= hit.Target == far;
                }
                for (int i = 0; i < victims.Length; i++) { victims[i].RestoreHealthToMax(); victims[i].transform.position = places[i]; }
                Physics.SyncTransforms(); yield return null;
                using (var stats = new RunStatistics(_player, runtime.Inventory.SessionId, 1, Time.realtimeSinceStartupAsDouble, Time.timeAsDouble))
                {
                    foreach (var victim in victims) stats.Watch(victim);
                    yield return TornadoCombo(); yield return TornadoEnd(runtime);
                    float end = Time.realtimeSinceStartup + 4f;
                    while (combat.BlowHook && combat.BlowHook.Busy) { Assert.Less(Time.realtimeSinceStartup, end); yield return null; }
                    rays[round] = new List<string>();
                    foreach (var sample in stats.Snapshot().RecentDamage)
                        if (sample.ProducerId == TitanicFistsDefinition.Id && sample.Producer == nameof(ProtocolProducer.Conductor)) rays[round].Add(sample.TargetId);
                }
            }
            Assert.IsTrue(thrown, "The fist of the third punch got there before the tornado.");
            Assert.IsNotEmpty(rays[0]); CollectionAssert.AreEquivalent(rays[0], rays[1]);
            Assert.AreEqual(0, runtime.Budget.LiveRoots);
        }

        [UnityTest]
        public IEnumerator GolpesSpendAtMostTwelveHitsOnTheTitanicThirdPunch()
        {
            yield return PrepareTitanic(); _player.Stats.criticalChance = 0f;
            for (int i = 0; i < 20; i++) BasicVictim(new Vector3((i % 4 - 1.5f) * .6f, 0f, 1.1f + i / 4 * .8f)).SetMaxHealth(100000);
            Physics.SyncTransforms(); yield return null; yield return TornadoCombo(2);
            foreach (string id in new[] { GauntletGolpeCatalog.HeavyWeightId, GauntletGolpeCatalog.AirFistId, GauntletGolpeCatalog.PlantedChargeId }) OwnGolpe(id);
            _player.GetComponent<AbilityHolder>().RefreshLoadout(); yield return TornadoCombo(1);
            var runtime = _player.GetComponent<ProtocolRuntime>(); var golpes = _player.GetComponent<GolpesCombat>(); var attack = golpes.LastAttack;
            Assert.AreEqual(1, runtime.TitanicWavesResolved); Assert.IsNotNull(attack);
            float end = Time.realtimeSinceStartup + 5f;
            while (golpes.Busy && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsFalse(golpes.Busy); Assert.LessOrEqual(attack.Hits, 12); Assert.Greater(attack.Hits, 6);
        }

        [Test]
        public void GolpesNeverTouchTheRealSave()
        {
            string file = Path.Combine(Application.persistentDataPath, MetaProgressStore.FileName), before = MetaProgressStore.DirectoryOverride;
            byte[] real = File.Exists(file) ? File.ReadAllBytes(file) : null;
            const string extra = "TechGuy.GolpesTest.Extra";
            using (new RunSummaryPreferenceScope()) // Safety net for the real result if this test fails.
            {
                bool had = PlayerPrefs.HasKey(RunSummaryStore.PreferenceKey); string result = PlayerPrefs.GetString(RunSummaryStore.PreferenceKey);
                GolpesSave.Begin();
                try
                {
                    Assert.AreNotEqual(before, MetaProgressStore.DirectoryOverride);
                    MetaProgressStore.CreateDefault().RecordRunFinished(RunOutcome.Dead, MetaProgressStore.Universe1);
                    PlayerPrefs.SetString(RunSummaryStore.PreferenceKey, "changed by the test"); PlayerPrefs.SetInt(extra, 1);
                }
                finally { GolpesSave.End(); }
                Assert.AreEqual(before, MetaProgressStore.DirectoryOverride); Assert.IsFalse(GolpesSave.Pending);
                Assert.AreEqual(had, PlayerPrefs.HasKey(RunSummaryStore.PreferenceKey)); Assert.AreEqual(result, PlayerPrefs.GetString(RunSummaryStore.PreferenceKey));
                Assert.IsFalse(PlayerPrefs.HasKey(extra));
            }
            Assert.AreEqual(real, File.Exists(file) ? File.ReadAllBytes(file) : null);
        }
    }
}
#endif
