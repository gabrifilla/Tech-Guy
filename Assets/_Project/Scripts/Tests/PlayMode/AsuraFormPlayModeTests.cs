#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TechGuy.Tests
{
    /// <summary>Asura Form prototype in its own review scene, against one inert target.</summary>
    public sealed class AsuraFormPlayModeTests
    {
        private const string Arena = "Assets/_Project/Scenes/Review/AsuraFormTest.unity";
        private const int Shock = 2, Special = 3;
        private AsuraFormTest _test; private AbilityHolder _holder; private BreakerGauntletCombat _combat;
        private readonly List<float> _damage = new List<float>();

        [UnityTearDown]
        public IEnumerator CloseArena()
        {
            var arena = SceneManager.GetSceneByPath(Arena);
            if (!arena.isLoaded) yield break;
            SceneManager.SetActiveScene(SceneManager.CreateScene("After the Asura test " + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(arena);
        }

        [UnityTest]
        public IEnumerator RepeatsDealHalfDamageOnceWithoutEnergy()
        {
            yield return OpenInForm();
            Assert.IsTrue(_holder.TryUseAbility(Special)); Assert.IsTrue(_test.FormActive);
            Assert.IsFalse(_holder.IsCasting, "Activating never holds the player.");
            yield return EntranceOver();
            Assert.AreEqual(0, _test.Hits, "The wave of the entrance is not a hit."); Assert.IsEmpty(_damage);
            Assert.IsTrue(_holder.TryUseAbility(Shock));
            yield return new WaitForSeconds(1.6f);
            Assert.AreEqual(4, _damage.Count, "Two strikes and one repeat of each, never a repeat of a repeat.");
            Assert.AreEqual(_damage[0] * .5f, _damage[1], .05f); Assert.AreEqual(_damage[2] * .5f, _damage[3], .05f);
            Assert.AreEqual(2, _test.Hits, "Only native strikes count for the finisher.");
            Assert.AreEqual(Mathf.CeilToInt(_test.Remaining / _test.Settings.duration * 100f), _combat.Energy, 2f, "The meter shows only the time left.");
        }

        [UnityTest]
        public IEnumerator TimeoutNeverBurstsAndTheSpecialDoes()
        {
            yield return OpenInForm();
            _test.Settings.duration = .3f;
            Assert.IsTrue(_holder.TryUseAbility(Special));
            yield return EntranceOver();
            yield return new WaitForSeconds(.6f);
            Assert.IsFalse(_test.FormActive); Assert.IsFalse(_combat.IsAsuraActive);
            Assert.AreEqual(0, _combat.Energy); Assert.IsEmpty(_damage);

            _test.Settings.duration = 6f; _test.FillMeter();
            Assert.IsTrue(_holder.TryUseAbility(Special));
            yield return EntranceOver();
            Assert.IsTrue(_holder.TryUseAbility(Special));
            Assert.IsFalse(_test.FormActive); Assert.IsTrue(_combat.IsAsuraActive);
            yield return new WaitForSeconds(.6f);
            Assert.IsNotEmpty(_damage, "The burst really strikes."); Assert.AreEqual(0, _test.PendingRepeats, "The arms never repeat the burst.");
        }

        [UnityTest]
        public IEnumerator EveryWayOutGivesBackClockAndCamera()
        {
            yield return OpenInForm();
            _test.Settings.duration = 1f;
            float started = Time.realtimeSinceStartup;
            Assert.IsTrue(_holder.TryUseAbility(Special));
            yield return EntranceOver();
            Assert.Greater(Time.realtimeSinceStartup - started, .7f, "The entrance played.");
            Assert.AreEqual(1f, Time.timeScale); Assert.Greater(_test.Remaining, _test.Settings.duration - .25f, "The time of the form starts after the entrance.");
            yield return new WaitUntil(() => !_test.FormActive); // Out of time.
            yield return BackToNormal("timeout");

            _test.Settings.duration = 6f; _test.FillMeter();
            Assert.IsTrue(_holder.TryUseAbility(Special)); yield return EntranceOver();
            Assert.IsTrue(_holder.TryUseAbility(Special)); // The rain.
            yield return new WaitUntil(() => !_combat.IsExecuting);
            yield return BackToNormal("finisher");

            _test.FillMeter();
            Assert.IsTrue(_holder.TryUseAbility(Special));
            yield return new WaitForSecondsRealtime(.5f);
            Assert.Less(Time.timeScale, .5f, "In the middle of the entrance.");
            Assert.IsTrue(_test.SetMode(AsuraTestMode.Current));
            Assert.AreEqual(1f, Time.timeScale, "Same frame, not at the end of an effect.");
            yield return BackToNormal("mode switch");
        }

        private IEnumerator EntranceOver()
        {
            float limit = Time.realtimeSinceStartup + 4f;
            while (_test.Entering && Time.realtimeSinceStartup < limit) yield return null;
            Assert.IsFalse(_test.Entering, "The entrance never ended.");
        }

        private IEnumerator BackToNormal(string way)
        {
            var show = _test.Presentation; Assert.NotNull(show, "The shaders of the presentation are missing.");
            float limit = Time.realtimeSinceStartup + 14f; // The crater stays for some seconds.
            while (!show.IsIdle && Time.realtimeSinceStartup < limit) yield return null;
            Assert.IsTrue(show.IsIdle, way + " left something of the presentation behind."); Assert.AreEqual(1f, Time.timeScale, way);
        }

        private IEnumerator OpenInForm()
        {
            _damage.Clear();
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(Arena, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null; yield return null;
            Object.FindFirstObjectByType<AsuraFormArena>().Clear();
            _test = Object.FindFirstObjectByType<AsuraFormTest>();
            _holder = _test.GetComponent<AbilityHolder>(); _combat = _test.GetComponent<BreakerGauntletCombat>();
            var player = _test.GetComponent<PlayerActor>(); player.Stats.criticalChance = 0f;
            Assert.IsTrue(_test.SetMode(AsuraTestMode.Form));
            _test.GetComponent<CharControlScript>().SendMessage("OnApplicationFocus", true); // Virtual focus in a background Editor.
            // Surrounds the player, so the strike lands wherever the mouse happens to aim.
            var target = new GameObject("Alvo inerte"); target.SetActive(false); target.transform.position = player.transform.position;
            var body = target.AddComponent<SphereCollider>(); body.isTrigger = true; body.radius = 3f;
            var actor = target.AddComponent<Actor>(); actor.health = 10000f; actor.DamageReceived += (_, amount) => _damage.Add(amount);
            target.SetActive(true);
            yield return null; yield return null; yield return null;
            _test.FillMeter(); Assert.IsTrue(_combat.IsReady);
        }
    }
}
#endif
