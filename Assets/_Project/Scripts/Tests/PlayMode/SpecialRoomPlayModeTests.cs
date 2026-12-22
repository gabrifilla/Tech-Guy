using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TechGuy.Tests
{
    /// <summary>Etapa 5e: the shop and the challenge room in a real published run.</summary>
    public sealed class SpecialRoomPlayModeTests : RunSummaryIsolatedPlayModeFixture
    {
        private int _oldWeapon; private bool _hadWeapon;
        [SetUp] public void Setup() { _hadWeapon = PlayerPrefs.HasKey(WeaponLoadout.PreferenceKey); _oldWeapon = PlayerPrefs.GetInt(WeaponLoadout.PreferenceKey, 0); PlayerPrefs.SetInt(WeaponLoadout.PreferenceKey, 0); }
        [TearDown] public void Teardown() { if (_hadWeapon) PlayerPrefs.SetInt(WeaponLoadout.PreferenceKey, _oldWeapon); else PlayerPrefs.DeleteKey(WeaponLoadout.PreferenceKey); Time.timeScale = 1f; }

        private ProgressionDirector _director; private PlayerActor _player; private RunBoons _run;

        // Tries fixed seeds (one-shot Editor override) until the run has both a shop and a challenge room.
        private IEnumerator Load()
        {
            for (ulong seed = 101; seed < 121; seed++)
            {
                UnityEditor.SessionState.SetString(RunSeedSource.NextEditorSeedKey, seed.ToString());
                yield return SceneManager.LoadSceneAsync("FirstSector");
                for (int i = 0; i < 6; i++) yield return null;
                _director = Object.FindFirstObjectByType<ProgressionDirector>();
                if (_director.ManualShopNode >= 0 && _director.ManualChallengeNode >= 0) break;
            }
            UnityEditor.SessionState.EraseString(RunSeedSource.NextEditorSeedKey);
            _player = Object.FindFirstObjectByType<PlayerActor>();
            _run = _player.GetComponent<RunBoons>();
            _player.AddDamageImmunity(_director);
        }

        // Walks the published route to <paramref name="target"/>, clearing rooms and taking the first card of each reward.
        private IEnumerator WalkTo(int target)
        {
            var session = _director.ManualSession;
            var path = session.Route.Paths.First(p => p.Contains(target));
            foreach (int node in path.Skip(1))
            {
                Assert.IsTrue(_director.TryCommitDestination(session.Id, node), "commit " + node);
                Assert.IsTrue(_player.GetComponent<NavMeshAgent>().Warp(session.Route.Node(node).Center));
                Assert.IsTrue(_director.TryEnterNode(session.Id, node)); yield return null;
                if (node == target) yield break;
                if (session.Phase == RunPhase.RepairPending) { Assert.IsTrue(_director.TryResolveRepair(session.Id, node, false)); yield return null; continue; }
                yield return ClearAndTakeRewards(node);
            }
        }

        private IEnumerator ClearAndTakeRewards(int node, bool allowBonus = true)
        {
            var session = _director.ManualSession;
            foreach (var enemy in _director.GetComponentsInChildren<Actor>())
            { enemy.transform.rotation = Quaternion.LookRotation(enemy.transform.position - _player.transform.position + new Vector3(.01f, 0f, .01f)); enemy.TakeDamage(1000000f); }
            float deadline = Time.realtimeSinceStartup + 4f;
            while (session.Phase == RunPhase.Encounter) { Assert.Less(Time.realtimeSinceStartup, deadline, "room " + node); yield return null; }
            while (session.Phase == RunPhase.RewardPending)
            {
                yield return null; yield return null;
                if (!_run.IsChoosing) Assert.IsTrue(_director.TryOpenManualReward(session.Id, node, session.RewardOrdinal));
                Assert.IsTrue(_run.Choose(0));
            }
            yield return null;
            if (!allowBonus) Assert.IsFalse(_run.IsChoosing && _run.IsBonusChoice, "A lost challenge gives no extra transformation.");
            while (_run.IsChoosing && _run.IsBonusChoice) { yield return null; Assert.IsTrue(_run.Choose(0)); yield return null; }
        }

        [UnityTest, Category("ETAPA5E")]
        public IEnumerator ETAPA5EShopSellsHealRerollAndARareEasterEggForThisRunsFragments()
        {
            yield return Load();
            Assert.GreaterOrEqual(_director.ManualShopNode, 0, "Every run has a shop.");
            yield return WalkTo(_director.ManualShopNode);
            Assert.AreEqual(RunPhase.RouteChoice, _director.ManualSession.Phase, "The shop room resolves on entry.");
            var stand = _director.ManualShopStand;
            Assert.IsNotNull(stand);
            typeof(ProgressionDirector).GetMethod("AddRunFragments", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_director, new object[] { 100 });
            int balance = _director.ShopBalance;
            _player.PayHealth(_player.maxHealth * .5f);
            float health = _player.health;
            stand.Buy(ShopStand.Item.Heal);
            Assert.Greater(_player.health, health); Assert.AreEqual(balance - SpecialRoomPlan.ShopHealCost, _director.ShopBalance);
            int rerolls = _run.ManualRerollsRemaining;
            stand.Buy(ShopStand.Item.Reroll);
            Assert.AreEqual(rerolls + 1, _run.ManualRerollsRemaining);
            int spent = SpecialRoomPlan.ShopHealCost + SpecialRoomPlan.ShopRerollCost;
            if (stand.GiftInStock)
            {
                Assert.That(stand.Buy(ShopStand.Item.Gift), Does.Contain(Rapport.GiftName));
                Assert.IsFalse(stand.GiftInStock, "One Easter Egg per shop.");
                spent += SpecialRoomPlan.ShopGiftCost;
            }
            else Assert.That(stand.Buy(ShopStand.Item.Gift), Does.Contain("Hoje não tem"));
            Assert.AreEqual(balance - spent, _director.ShopBalance);
            for (int i = 0; i < 50 && _director.ShopBalance >= SpecialRoomPlan.ShopRerollCost; i++) stand.Buy(ShopStand.Item.Reroll);
            Assert.That(stand.Buy(ShopStand.Item.Reroll), Does.Contain("insuficientes"), "Spent fragments are gone.");
        }

        [UnityTest, Category("ETAPA5E")]
        public IEnumerator ETAPA5EMeetingTheChallengeGrantsAnExtraTransformation()
        {
            yield return Load();
            Assert.GreaterOrEqual(_director.ManualChallengeNode, 0, "One of the tried seeds has a challenge room.");
            int node = _director.ManualChallengeNode;
            yield return WalkTo(node);
            var hud = _director.GetComponentInChildren<ChallengeHud>();
            Assert.IsNotNull(hud, "The rule is on screen during the fight.");
            int owned = _run.Acquired.Count;
            var session = _director.ManualSession;
            foreach (var enemy in _director.GetComponentsInChildren<Actor>())
            { enemy.transform.rotation = Quaternion.LookRotation(enemy.transform.position - _player.transform.position + new Vector3(.01f, 0f, .01f)); enemy.TakeDamage(1000000f); }
            float deadline = Time.realtimeSinceStartup + 4f;
            while (session.Phase == RunPhase.Encounter) { Assert.Less(Time.realtimeSinceStartup, deadline); yield return null; }
            while (session.Phase == RunPhase.RewardPending)
            {
                yield return null; yield return null;
                if (!_run.IsChoosing) Assert.IsTrue(_director.TryOpenManualReward(session.Id, node, session.RewardOrdinal));
                Assert.IsTrue(_run.Choose(0));
            }
            yield return null;
            Assert.IsTrue(_run.IsChoosing && _run.IsBonusChoice, "Challenge met: an extra transformation follows the room's reward.");
            Assert.IsTrue(_run.Choose(0));
            Assert.AreEqual(owned + 2, _run.Acquired.Count);
        }

        // The published challenge room, made INTOCADO with 11 enemies; they are switched off so only the test hits the player.
        [UnityTest, Category("ETAPA5E")]
        public IEnumerator ETAPA5EUntouchedCountsABurstOnceAndIsLostPastTheRoomLimit()
        {
            yield return Load();
            int id = _director.ManualChallengeNode;
            Assert.GreaterOrEqual(id, 0, "One of the tried seeds has a challenge room.");
            var node = _director.ManualSession.Route.Node(id);
            var spawns = node.Spawns;
            node.ConfigurePrototypeSpawns(Enumerable.Range(0, 11).Select(i => spawns[i % spawns.Count]));
            node.MarkChallenge(ChallengeRule.Untouched);
            yield return WalkTo(id);
            var hud = _director.GetComponentInChildren<ChallengeHud>();
            Assert.IsNotNull(hud);
            Assert.AreEqual(6, hud.MaxHits);
            Assert.AreEqual("Tome no máximo 6 golpes", hud.RuleText);
            Assert.AreEqual(0, hud.HitsTaken);
            var enemies = _director.GetComponentsInChildren<Actor>().Where(actor => !(actor is PlayerActor)).ToList();
            foreach (var enemy in enemies) enemy.gameObject.SetActive(false);
            _player.RemoveDamageImmunity(_director);
            Assert.IsFalse(_player.IsDamageImmune);

            float counted = Time.time;
            Hit(); Hit(); Hit();
            Assert.AreEqual(1, hud.HitsTaken, "Three hits at once spend one.");
            Assert.IsTrue(hud.InHitBurst);
            yield return Until(counted + .6f);
            Hit();
            Assert.AreEqual(1, hud.HitsTaken, "Still the same burst.");
            yield return Until(counted + 1.05f);
            Assert.IsFalse(hud.InHitBurst, "The ignored hit did not renew the window.");
            Hit();
            Assert.AreEqual(2, hud.HitsTaken);

            // A pause holds the window.
            Time.timeScale = 0f;
            yield return new WaitForSecondsRealtime(1.2f);
            Assert.IsTrue(hud.InHitBurst, "Paused time does not end the window.");
            Time.timeScale = 1f;

            for (int hits = 3; hits <= 6; hits++)
            {
                yield return Until(Time.time + 1.05f);
                Hit();
                Assert.AreEqual(hits, hud.HitsTaken);
                Assert.IsFalse(hud.Failed, "Hit " + hits + " is within the limit.");
            }
            yield return Until(Time.time + 1.05f);
            Hit();
            Assert.IsTrue(hud.Failed, "The seventh counted hit loses the challenge.");

            _player.AddDamageImmunity(_director);
            foreach (var enemy in enemies) enemy.gameObject.SetActive(true);
            yield return ClearAndTakeRewards(id, false);
        }

        private void Hit()
        {
            float before = _player.health;
            _player.TakeDamage(1f);
            Assert.Less(_player.health, before, "The hit reached the player's health.");
        }

        private static IEnumerator Until(float time)
        {
            float deadline = Time.realtimeSinceStartup + 6f;
            while (Time.time < time) { Assert.Less(Time.realtimeSinceStartup, deadline, "scaled time stopped"); yield return null; }
        }
    }
}
