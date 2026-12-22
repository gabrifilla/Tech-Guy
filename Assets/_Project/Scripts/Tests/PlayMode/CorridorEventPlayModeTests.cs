using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TechGuy.Tests
{
    /// <summary>Etapa 5c: corridor events in a real published run, and the bargain's health cost.</summary>
    public sealed class CorridorEventPlayModeTests : RunSummaryIsolatedPlayModeFixture
    {
        private int _oldWeapon; private bool _hadWeapon;
        [SetUp] public void Setup() { _hadWeapon = PlayerPrefs.HasKey(WeaponLoadout.PreferenceKey); _oldWeapon = PlayerPrefs.GetInt(WeaponLoadout.PreferenceKey, 0); PlayerPrefs.SetInt(WeaponLoadout.PreferenceKey, 0); }
        [TearDown] public void Teardown() { if (_hadWeapon) PlayerPrefs.SetInt(WeaponLoadout.PreferenceKey, _oldWeapon); else PlayerPrefs.DeleteKey(WeaponLoadout.PreferenceKey); Time.timeScale = 1f; }

        [UnityTest, Category("ETAPA5C")]
        public IEnumerator ETAPA5CPublishedRunPutsEventsInCorridorsAndEachOneResolves()
        {
            yield return SceneManager.LoadSceneAsync("FirstSector");
            for (int i = 0; i < 6; i++) yield return null;
            var director = Object.FindFirstObjectByType<ProgressionDirector>();
            Assert.IsNotNull(director.ManualSession);
            Assert.IsTrue(director.ManualEnvironment.HasGeneratedLayout);
            Assert.Greater(director.CorridorEventCount, 0, "The run places events in its corridors.");
            var player = Object.FindFirstObjectByType<PlayerActor>();
            foreach (var corridor in Object.FindObjectsByType<CorridorEvent>(FindObjectsSortMode.None))
            {
                int fragments = director.RunFragments; float health = player.health;
                if (corridor.Kind == CorridorEventKind.RepairPoint) player.PayHealth(player.maxHealth * .3f);
                health = player.health;
                Assert.IsTrue(corridor.Trigger(), corridor.Kind.ToString());
                switch (corridor.Kind)
                {
                    case CorridorEventKind.DataCache:
                        Assert.That(director.RunFragments - fragments, Is.InRange(CorridorEventPlan.CacheFragmentsMin, CorridorEventPlan.CacheFragmentsMax)); break;
                    case CorridorEventKind.CorruptBargain:
                        Assert.That(director.RunFragments - fragments, Is.InRange(CorridorEventPlan.BargainFragmentsMin, CorridorEventPlan.BargainFragmentsMax));
                        Assert.AreEqual(health - player.maxHealth * CorridorEventPlan.BargainHealthCost, player.health, .01f); break;
                    case CorridorEventKind.RepairPoint:
                        Assert.Greater(player.health, health); break;
                }
                Assert.IsFalse(corridor.Trigger(), "An event resolves once.");
            }
            player.AddDamageImmunity(director);
            player.PayHealth(player.maxHealth * 10f);
            Assert.AreEqual(1f, player.health, .001f, "Paying health stops at 1 HP and ignores immunity.");
            Assert.IsFalse(player.IsDead);
            player.RemoveDamageImmunity(director);
        }
    }
}
