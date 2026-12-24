using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace TechGuy.Tests
{
    /// <summary>23/12/2026: the Sequência charges its last blow and the third basic punch hits around its fist.</summary>
    public sealed partial class BasicAttackR1PlayModeTests
    {
        [UnityTest]
        public IEnumerator ChargedSequenceStrikesOnTimeAndLosesItsFinisherToADash()
        {
            yield return LoudRig(); _player.Stats.criticalChance = 0f;
            var target = EclipseTarget(Vector3.forward * 1.5f);
            var ability = (BreakerGauntletAbility)_player.CurrentWeapon.abilities[1];
            var hits = new List<float>(); target.DamageReceived += (_, __) => hits.Add(_eclipseCombat.Elapsed);
            int started = 0, struck = 0, cancelled = 0; float before = 0f;
            _eclipseCombat.Finisher.ChargeStarted += _ => started++;
            _eclipseCombat.Finisher.Struck += hit => { struck++; Assert.IsTrue(hit.Hit); };
            _eclipseCombat.Finisher.ChargeEnded += cut => { if (cut) cancelled++; };

            _eclipseCombat.Use(ability); yield return WaitForCharge();
            Assert.IsTrue(_eclipseCombat.CanDodgeCancel, "The charge never holds the player.");
            while (_eclipseCombat.Finisher.Charging)
            { Assert.GreaterOrEqual(_eclipseCombat.Finisher.Charge, before); before = _eclipseCombat.Finisher.Charge; yield return null; }
            Assert.AreEqual(7, hits.Count); Assert.AreEqual(1.15f, hits[6], .06f); Assert.AreEqual(1, started); Assert.AreEqual(1, struck);
            yield return ExpansionIdle();

            hits.Clear(); _eclipseCombat.Use(ability); yield return WaitForCharge(); yield return Seconds(.1f);
            _eclipseCombat.FinishForDodge(); yield return Seconds(.6f);
            Assert.AreEqual(6, hits.Count, "The dash trades the last blow for the escape."); Assert.AreEqual(1, cancelled); Assert.AreEqual(1, struck);
        }

        private IEnumerator WaitForCharge()
        {
            float end = Time.realtimeSinceStartup + 4f;
            while (!_eclipseCombat.Finisher.Charging && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(_eclipseCombat.Finisher.Charging);
        }

        [UnityTest]
        public IEnumerator HurricaneKeepsItsRhythmAndTheChargeKeepsDamageAndArea()
        {
            yield return LoudRig();
            var ability = (BreakerGauntletAbility)_player.CurrentWeapon.abilities[1];
            Assert.IsTrue(GauntletExecutionSnapshot.TryBuild(ability, GauntletActionSlot.W, _eclipseRun.WeaponModifiers, out var charged));
            Assert.IsNotNull(charged.Finisher); Assert.AreEqual(1.55f, charged.ActiveTime, .001f);
            Assert.AreEqual(ability.HitSteps[6].boxSize, charged.CopySteps()[6].boxSize);
            AcquireGauntletExpansion(GauntletLoudBoons.HurricaneId);
            Assert.IsTrue(GauntletExecutionSnapshot.TryBuild(ability, GauntletActionSlot.W, _eclipseRun.WeaponModifiers, out var spin));
            Assert.IsNull(spin.Finisher); Assert.AreEqual(ability.activeTime, spin.ActiveTime);
            Assert.AreEqual(TotalDamage(spin), TotalDamage(charged), .001f);
        }

        private static float TotalDamage(GauntletExecutionSnapshot snapshot)
        { float sum = 0f; foreach (var step in snapshot.CopySteps()) sum += step.damageMultiplier; return sum; }

        [UnityTest]
        public IEnumerator ThirdBasicPunchHitsAroundItsFistButNotBehindAWall()
        {
            BuildAuthoredBasicPlayer(); yield return null; _player.Stats.criticalChance = 0f;
            var victims = new[] { BasicVictim(Vector3.forward * 1.2f), BasicVictim(new Vector3(1.7f, 0f, 1.2f)), BasicVictim(new Vector3(-1.9f, 0f, 1.2f)) };
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube); _spawned.Add(wall);
            wall.transform.position = new Vector3(-1.1f, 1f, 1.2f); wall.transform.localScale = new Vector3(.1f, 2f, 3f);
            var hits = new int[3]; int reported = 0;
            for (int i = 0; i < victims.Length; i++)
            { int who = i; victims[i].SetMaxHealth(1000); victims[i].RestoreHealthToMax(); victims[i].DamageReceived += (_, __) => hits[who]++; }
            _controls.BasicFists.Landed += hit => { if (hit.Final) reported = hit.EnemiesHit; };
            Physics.SyncTransforms(); var energy = new List<int>();
            for (int punch = 0; punch < 3; punch++)
            {
                while (!_controls.TryDirectionalBasicAttack(_player.transform.position + Vector3.forward * 4f)) yield return null;
                yield return WaitForBasicEnd();
                CollectionAssert.AreEqual(new[] { punch + 1, punch == 2 ? 1 : 0, 0 }, hits, "Front, beside the fist, behind the wall.");
                energy.Add(_player.GetComponent<BreakerGauntletCombat>().Energy);
            }
            Assert.AreEqual(2, reported);
            Assert.AreEqual(energy[1] - energy[0], energy[2] - energy[1], "More enemies in the last punch never pay more Asura.");
        }
    }
}
