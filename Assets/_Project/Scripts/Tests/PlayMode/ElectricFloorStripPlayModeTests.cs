using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TechGuy.Tests
{
    /// <summary>Reference room "Núcleo do Servidor": the strip warns for one second, then hurts player and enemies once.</summary>
    public sealed class ElectricFloorStripPlayModeTests
    {
        private const string Room = "Assets/_Project/Scenes/Review/ServerCoreRoom.unity";

        private PlayerActor _player; private Actor _enemy; private ElectricFloorStrip _strip;

        // Leaves no room camera behind for the fixtures that run next.
        [UnityTearDown]
        public IEnumerator CloseRoom()
        {
            var room = SceneManager.GetSceneByPath(Room);
            if (!room.isLoaded) yield break;
            SceneManager.SetActiveScene(SceneManager.CreateScene("After the strip test " + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(room);
        }

        [UnityTest]
        public IEnumerator StripWarnsOneSecondThenHurtsPlayerAndEnemyOnce()
        {
            yield return PlaceBothOnTheStrip();
            Assert.IsTrue(_strip.Powered); Assert.IsTrue(_strip.HurtsPlayer);
            float playerHealth = _player.health, enemyHealth = _enemy.health;
            yield return AssertFullWarningThenDischarge();
            Assert.That(playerHealth - _player.health, Is.InRange(1f, 31f), "The player is hit exactly once.");
            Assert.That(enemyHealth - _enemy.health, Is.InRange(1f, 61f), "The enemy is hit exactly once.");
        }

        [UnityTest]
        public IEnumerator PoweredOffStripIsDarkAndHarmlessAndRestartsWithTheFullWarning()
        {
            yield return PlaceBothOnTheStrip();
            // Cut the power in the middle of the warning.
            while (_strip.Current != ElectricFloorStrip.State.Warning) yield return null;
            yield return new WaitForSeconds(.5f);
            Assert.AreEqual(ElectricFloorStrip.State.Warning, _strip.Current);
            float playerHealth = _player.health, enemyHealth = _enemy.health;
            _strip.SetPowered(false);
            float cycle = Time.time + 6f; // longer than idle + warning + discharge
            while (Time.time < cycle)
            {
                Assert.IsFalse(_strip.Powered);
                Assert.AreEqual(ElectricFloorStrip.State.Idle, _strip.Current);
                foreach (var arc in _strip.GetComponentsInChildren<LineRenderer>(true)) Assert.IsFalse(arc.enabled, "No arcs while off.");
                yield return null;
            }
            Assert.AreEqual(playerHealth, _player.health); Assert.AreEqual(enemyHealth, _enemy.health);

            _strip.SetPowered(true);
            Assert.AreEqual(ElectricFloorStrip.State.Idle, _strip.Current);
            float on = Time.time;
            while (_strip.Current == ElectricFloorStrip.State.Idle) yield return null;
            Assert.Greater(Time.time - on, 3f, "It restarts from a full idle, not from where it stopped.");
            yield return AssertFullWarningThenDischarge();
            Assert.Less(_player.health, playerHealth); Assert.Less(_enemy.health, enemyHealth);

            // Cutting it during the discharge hides the arcs at once.
            while (_strip.Current != ElectricFloorStrip.State.Discharge) yield return null;
            _strip.SetPowered(false);
            Assert.AreEqual(ElectricFloorStrip.State.Idle, _strip.Current);
            foreach (var arc in _strip.GetComponentsInChildren<LineRenderer>(true)) Assert.IsFalse(arc.enabled);
        }

        [UnityTest]
        public IEnumerator StripThatSparesThePlayerStillHurtsEnemies()
        {
            yield return PlaceBothOnTheStrip();
            _strip.HurtsPlayer = false;
            float playerHealth = _player.health, enemyHealth = _enemy.health;
            yield return AssertFullWarningThenDischarge();
            Assert.AreEqual(playerHealth, _player.health, "The player is spared.");
            Assert.That(enemyHealth - _enemy.health, Is.InRange(1f, 61f), "The enemy is hit exactly once.");
        }

        private IEnumerator PlaceBothOnTheStrip()
        {
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(Room, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            _player = Object.FindFirstObjectByType<PlayerActor>();
            _strip = Object.FindFirstObjectByType<ElectricFloorStrip>();
            var encounter = Object.FindFirstObjectByType<ReferenceRoomEncounter>();
            var agent = _player.GetComponent<UnityEngine.AI.NavMeshAgent>();

            // Crossing the bridge starts the first fight; keep one enemy, frozen on the strip beside the player.
            Assert.IsTrue(agent.Warp(new Vector3(0, 0, -7)));
            float end = Time.realtimeSinceStartup + 5f;
            while (encounter.Alive == 0) { Assert.Less(Time.realtimeSinceStartup, end, "The fight did not start."); yield return null; }
            yield return null;
            var enemies = Object.FindObjectsByType<EnemyAI>(FindObjectsSortMode.None);
            _enemy = enemies[0].GetComponent<Actor>();
            foreach (var other in enemies) { other.enabled = false; if (other.gameObject != _enemy.gameObject) other.gameObject.SetActive(false); }
            while (_strip.Current != ElectricFloorStrip.State.Idle) yield return null;
            Assert.IsTrue(agent.Warp(_strip.transform.position + _strip.transform.forward));
            Assert.IsTrue(_enemy.GetComponent<UnityEngine.AI.NavMeshAgent>().Warp(_strip.transform.position - _strip.transform.forward));
        }

        private IEnumerator AssertFullWarningThenDischarge()
        {
            while (_strip.Current == ElectricFloorStrip.State.Idle) yield return null;
            float warned = Time.time, playerHealth = _player.health, enemyHealth = _enemy.health;
            while (_strip.Current == ElectricFloorStrip.State.Warning)
            {
                Assert.AreEqual(playerHealth, _player.health, "No damage during the warning."); Assert.AreEqual(enemyHealth, _enemy.health);
                yield return null;
            }
            Assert.That(Time.time - warned, Is.EqualTo(1f).Within(.12f), "The warning lasts one second.");
            while (_strip.Current == ElectricFloorStrip.State.Discharge) yield return null;
        }
    }
}
