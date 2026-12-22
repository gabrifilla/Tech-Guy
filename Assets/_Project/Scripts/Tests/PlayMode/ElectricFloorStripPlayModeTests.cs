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

        [UnityTest]
        public IEnumerator StripWarnsOneSecondThenHurtsPlayerAndEnemyOnce()
        {
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(Room, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var player = Object.FindFirstObjectByType<PlayerActor>();
            var strip = Object.FindFirstObjectByType<ElectricFloorStrip>();
            var encounter = Object.FindFirstObjectByType<ReferenceRoomEncounter>();
            var agent = player.GetComponent<UnityEngine.AI.NavMeshAgent>();

            // Crossing the bridge starts the first fight; keep one enemy, frozen on the strip beside the player.
            Assert.IsTrue(agent.Warp(new Vector3(0, 0, -7)));
            float end = Time.realtimeSinceStartup + 5f;
            while (encounter.Alive == 0) { Assert.Less(Time.realtimeSinceStartup, end, "The fight did not start."); yield return null; }
            yield return null;
            var enemies = Object.FindObjectsByType<EnemyAI>(FindObjectsSortMode.None);
            Actor enemy = enemies[0].GetComponent<Actor>();
            foreach (var other in enemies) { other.enabled = false; if (other.gameObject != enemy.gameObject) other.gameObject.SetActive(false); }
            while (strip.Current != ElectricFloorStrip.State.Idle) yield return null;
            Assert.IsTrue(agent.Warp(strip.transform.position + strip.transform.forward));
            Assert.IsTrue(enemy.GetComponent<UnityEngine.AI.NavMeshAgent>().Warp(strip.transform.position - strip.transform.forward));

            while (strip.Current == ElectricFloorStrip.State.Idle) yield return null;
            float warned = Time.time, playerHealth = player.health, enemyHealth = enemy.health;
            while (strip.Current == ElectricFloorStrip.State.Warning)
            {
                Assert.AreEqual(playerHealth, player.health, "No damage during the warning."); Assert.AreEqual(enemyHealth, enemy.health);
                yield return null;
            }
            Assert.That(Time.time - warned, Is.EqualTo(1f).Within(.12f), "The warning lasts one second.");
            while (strip.Current == ElectricFloorStrip.State.Discharge) yield return null;
            Assert.That(playerHealth - player.health, Is.InRange(1f, 31f), "The player is hit exactly once.");
            Assert.That(enemyHealth - enemy.health, Is.InRange(1f, 61f), "The enemy is hit exactly once.");
        }
    }
}
