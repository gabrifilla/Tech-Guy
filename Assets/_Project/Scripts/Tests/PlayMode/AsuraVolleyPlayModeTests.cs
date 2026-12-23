using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace TechGuy.Tests
{
    /// <summary>The Asura of one punch, through the real holder, executor and shipped asset.</summary>
    public sealed partial class BasicAttackR1PlayModeTests
    {
        /// <summary>The Asura refuses to start with nobody in reach; older tests only need somebody there.</summary>
        private Actor AsuraTargetNear()
        {
            var actor = BuildEnemy(Vector3.forward * 1.5f, 1000000f).actor;
            Physics.SyncTransforms(); return actor;
        }

        private List<float> WatchAsuraHits(Actor target)
        {
            var hits = new List<float>();
            target.DamageReceived += (_, amount) => hits.Add(amount);
            return hits;
        }

        [UnityTest]
        public IEnumerator AsuraVolleyHitsEachVisibleTargetOnceAndNobodyBehindTheWall()
        {
            yield return LoudRig(); _player.Stats.criticalChance = 0f;
            var near = EclipseTarget(Vector3.forward * 2f); var behindIt = EclipseTarget(Vector3.forward * 4f);
            var walled = EclipseTarget(Vector3.right * 4f);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube); _spawned.Add(wall);
            wall.transform.position = new Vector3(2f, 1f, 0f); wall.transform.localScale = new Vector3(.3f, 4f, 3f);
            Physics.SyncTransforms();
            var a = WatchAsuraHits(near); var b = WatchAsuraHits(behindIt); var c = WatchAsuraHits(walled);
            _eclipseCombat.AsuraPointerOverride = near.transform.position; _eclipseCombat.AddAsuraEnergy(100);
            Assert.IsTrue(_eclipseHolder.TryUseAbility(3)); yield return ExpansionIdle();
            Assert.AreEqual(1, a.Count); Assert.AreEqual(1, b.Count, "A body in front does not block the scale.");
            Assert.AreEqual(0, c.Count, "A wall between the two chests does.");
            // 8 fists for 2 enemies: 7 on the principal (6.2 + 6 x 0.6), 1 on the other (6.2).
            Assert.AreEqual(9.8f / 6.2f, a[0] / b[0], .01f);
        }

        [UnityTest]
        public IEnumerator AsuraVolleyGivesEveryFistToALoneTargetInOneHit()
        {
            yield return LoudRig(); _player.Stats.criticalChance = 0f;
            var alone = EclipseTarget(Vector3.forward * 3f); var hits = WatchAsuraHits(alone);
            var reaction = alone.GetComponent<CombatReactionController>(); float posture = reaction.CurrentStance;
            int fists = 0; _eclipseCombat.AsuraSignals.Punched += punch => { foreach (var share in punch.Fists) fists += share.Fists; };
            _eclipseCombat.AddAsuraEnergy(100);
            Assert.IsTrue(_eclipseHolder.TryUseAbility(3)); yield return ExpansionIdle();
            Assert.AreEqual(8, fists); Assert.AreEqual(1, hits.Count);
            Assert.AreEqual(_player.RollAttackDamage(_player.CurrentWeapon.attackDamage, 6.2f + 7 * .6f).Amount, hits[0], .5f);
            Assert.AreEqual(110f + 7 * 13f, posture - reaction.CurrentStance, .5f);
        }

        [UnityTest]
        public IEnumerator AsuraVolleyCancelledHalfwayFreesTheHeldAndDealsNoDamage()
        {
            yield return LoudRig();
            var left = EclipseTarget(new Vector3(-2f, 0f, 2f)); var right = EclipseTarget(new Vector3(2f, 0f, 2f));
            var agents = new[] { left.gameObject.AddComponent<NavMeshAgent>(), right.gameObject.AddComponent<NavMeshAgent>() };
            yield return null;
            foreach (var agent in agents) Assert.IsTrue(agent.isOnNavMesh && !agent.isStopped);
            var a = WatchAsuraHits(left); var b = WatchAsuraHits(right);
            _eclipseCombat.AddAsuraEnergy(100); Assert.IsTrue(_eclipseHolder.TryUseAbility(3));
            float deadline = Time.realtimeSinceStartup + 3f;
            while (!(agents[0].isStopped && agents[1].isStopped) && _eclipseCombat.IsExecuting && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(agents[0].isStopped && agents[1].isStopped, "Both common enemies are held before the punch.");
            Assert.IsTrue(_eclipseCombat.TryStopEncounterOffense());
            Assert.IsFalse(agents[0].isStopped || agents[1].isStopped, "Cancelling frees them at once.");
            yield return new WaitForSeconds(.8f);
            Assert.AreEqual(0, a.Count + b.Count); Assert.IsFalse(_eclipseCombat.IsExecuting);
            Assert.AreEqual(0, _eclipseCombat.EnergyPolicy.RetainedRootCount);
        }
    }
}
