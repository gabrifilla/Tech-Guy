using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace TechGuy.Tests
{
    /// <summary>Etapa 5d (14/11/2026): the elite Maestro das Marionetes with the real elite and Grunt prefabs.</summary>
    public sealed partial class BasicAttackR1PlayModeTests
    {
        private MaestroOfPuppets _maestro;
        private Actor _maestroActor;
        private readonly List<Actor> _puppets = new List<Actor>();

        private IEnumerator MaestroRig()
        {
            yield return LoudRig();
            var elitePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/EnemyVariants/Magic_Haste.prefab");
            var gruntPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/EnemyArchetypes/Grunt.prefab");
            Assert.IsNotNull(elitePrefab); Assert.IsNotNull(gruntPrefab);
            var elite = Object.Instantiate(elitePrefab, new Vector3(0f, 0f, 7f), Quaternion.identity); _spawned.Add(elite);
            (elite.GetComponent<CombatReactionController>() ?? elite.AddComponent<CombatReactionController>()).ConfigureRank(EnemyRank.Elite);
            _maestroActor = elite.GetComponent<Actor>();
            _puppets.Clear();
            for (int i = 0; i < MaestroOfPuppets.PuppetCount; i++)
            {
                Vector3 at = Quaternion.Euler(0f, 72f * i, 0f) * Vector3.forward * 1.3f;
                var puppet = Object.Instantiate(gruntPrefab, at, Quaternion.identity); _spawned.Add(puppet);
                if (puppet.TryGetComponent(out EnemyAI ai)) ai.player = _player.transform;
                _puppets.Add(puppet.GetComponent<Actor>());
            }
            if (elite.TryGetComponent(out EnemyAI eliteAi)) eliteAi.player = _player.transform;
            yield return null;
            _maestro = MaestroOfPuppets.Attach(_maestroActor, _puppets, _player.transform, null, 1);
            yield return null; yield return null;
        }

        [UnityTest, Category("ETAPA5D")]
        public IEnumerator ETAPA5DPuppetsWaitForOrdersAndStrikeTogether()
        {
            yield return MaestroRig();
            Assert.AreEqual(MaestroOfPuppets.PuppetCount, _maestro.LivingPuppets);
            foreach (var puppet in _puppets) Assert.IsTrue(puppet.GetComponent<EnemyAI>().IsCommanded, "Puppets never attack on their own.");
            Assert.IsTrue(_maestroActor.GetComponent<EnemyAI>().IsCommanded, "The Maestro attacks only through its puppets.");
            yield return new WaitForSeconds(.5f);
            foreach (var puppet in _puppets)
            {
                var post = puppet.GetComponent<EnemyAI>().CommandedPost;
                Assert.IsTrue(post.HasValue, "Between orders every puppet holds a slot of the ring around the player.");
                Assert.AreEqual(MaestroOfPuppets.RingRadius, Vector3.Distance(Flat(post.Value), Flat(_player.transform.position)), .3f);
            }
            int ordered = _maestro.CoordinatedStrike(Time.time);
            Assert.AreEqual(MaestroOfPuppets.PuppetCount, ordered, "A coordinated order reaches every puppet.");
            Assert.IsTrue(_maestro.CoordinatedPending);
            Assert.AreEqual("Conduct", _maestro.CurrentState, "Conducting plants the Maestro's feet.");
            yield return new WaitForSeconds(MaestroOfPuppets.CoordinatedPrepare + .08f);
            int winding = 0;
            foreach (var puppet in _puppets) if (puppet.GetComponent<EnemyAI>().IsWindingUp) winding++;
            Assert.AreEqual(ordered, winding, "After the red threads they all wind up together.");
        }

        [UnityTest, Category("ETAPA5D")]
        public IEnumerator ETAPA5DMaestroKeepsItsDistanceButStopsRunningWhenCornered()
        {
            yield return MaestroRig();
            Vector3 far = _player.transform.position + new Vector3(0f, 0f, 6.5f);
            Vector3 hugging = _player.transform.position + new Vector3(0f, 0f, 1.5f);
            Assert.Greater(_maestro.Score(far), _maestro.Score(hugging), "It prefers its distance.");
            Assert.AreEqual(MaestroOfPuppets.MaestroSpeed, _maestroActor.GetComponent<UnityEngine.AI.NavMeshAgent>().speed, .01f,
                "Slower than the player, whatever the elite modifier says.");
            _maestroActor.GetComponent<UnityEngine.AI.NavMeshAgent>().Warp(_player.transform.position + Vector3.forward * 2f);
            yield return new WaitForSeconds(.2f);
            Assert.AreEqual("Cornered", _maestro.CurrentState);
            int guards = 0;
            foreach (var puppet in _puppets)
            {
                var post = puppet.GetComponent<EnemyAI>().CommandedPost;
                if (post.HasValue && Vector3.Distance(Flat(post.Value), Flat(_maestroActor.transform.position)) < 2f) guards++;
            }
            Assert.AreEqual(2, guards, "Cornered, it calls two puppets to its side.");
        }

        [UnityTest, Category("ETAPA5D")]
        public IEnumerator ETAPA5DDashOnTheBeatExposesTheMaestroAndItsFallCutsTheThreads()
        {
            yield return MaestroRig();
            yield return new WaitForSeconds(.5f);
            float now = Time.time;
            Assert.Greater(_maestro.CoordinatedStrike(now), 0);
            Assert.IsFalse(_maestro.OnPlayerDash(now), "Too early: no stumble.");
            Assert.IsTrue(_maestro.OnPlayerDash(now + MaestroOfPuppets.CoordinatedWindup - .2f), "A dash just before the strike lands.");
            Assert.IsTrue(_maestro.IsStumbling);
            float before = _maestroActor.health;
            _maestroActor.TakeDamage(10f);
            Assert.AreEqual(before - 10f * MaestroOfPuppets.StumbleMultiplier, _maestroActor.health, 2f, "Exposed: double damage.");
            _maestroActor.TakeDamage(_maestroActor.maxHealth * 100f);
            yield return null;
            foreach (var puppet in _puppets) Assert.IsTrue(puppet.IsDead, "Every puppet collapses with the Maestro.");
        }
    }
}
