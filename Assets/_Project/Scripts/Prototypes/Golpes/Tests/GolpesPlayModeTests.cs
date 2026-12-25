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
        private GolpesTest AddGolpes()
        {
            var test = _player.gameObject.AddComponent<GolpesTest>();
            test.Configure(Resources.Load<WeaponScript>(WeaponLoadout.ResourcePaths[0]), ScriptableObject.CreateInstance<GolpesTuning>());
            return test;
        }

        [UnityTest]
        public IEnumerator GolpesTurnedOffAreTodaysPunches()
        {
            BuildAuthoredBasicPlayer(); yield return null; _player.Stats.criticalChance = 0f;
            var victim = BasicVictim(Vector3.forward * 1.2f); victim.SetMaxHealth(100000); victim.RestoreHealthToMax(); Physics.SyncTransforms();
            var today = new List<float>(); yield return ThreePunches(victim, today);
            var asset = _player.CurrentWeapon; var golpes = AddGolpes(); yield return null;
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
            var golpes = AddGolpes(); yield return null;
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
            var golpes = AddGolpes(); yield return null; yield return null;
            int hits = 0, blasts = 0, chained = 0, ended = 0, born = 0;
            for (int i = 0; i < 20; i++)
                EclipseTarget(new Vector3((i % 4 - 1.5f) * .8f, 0f, 1.5f + i / 4 * .9f)).DamageReceived += (_, __) => hits++;
            golpes.Signals.FistBorn += _ => born++; golpes.Signals.FistEnded += _ => ended++;
            golpes.Signals.ChargeExploded += blast => { blasts++; if (blast.FromChain) chained++; };
            GolpeAttack.MostHits = 0; golpes.Set(true, true, true); yield return null;
            _eclipseCombat.AddAsuraEnergy(100); Assert.IsTrue(_eclipseHolder.TryUseAbility(3)); yield return ExpansionIdle();
            float end = Time.realtimeSinceStartup + 5f;
            while (golpes.Busy && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsFalse(golpes.Busy, "The chain ends by itself."); Assert.AreEqual(8, born); Assert.AreEqual(born, ended);
            Assert.Greater(blasts, 1); Assert.Greater(chained, 0);
            Assert.LessOrEqual(GolpeAttack.MostHits, 32); Assert.Greater(GolpeAttack.MostHits, 12);
            Assert.LessOrEqual(hits, 20 + 32, "One punch per enemy, plus the limit.");
            Assert.AreEqual(0, _eclipseCombat.Energy, "Nothing derived charges the Asura.");
            Assert.AreEqual(0, _eclipseCombat.EnergyPolicy.RetainedRootCount);
            golpes.Set(false, false, false);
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
