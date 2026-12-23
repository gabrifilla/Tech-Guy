using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace TechGuy.Tests
{
    /// <summary>Scenery hazards in a published run: the capacitor, the power following the fight, and the INTOCADO challenge.</summary>
    public sealed class RoomHazardPlayModeTests : RunSummaryIsolatedPlayModeFixture
    {
        private int _oldWeapon; private bool _hadWeapon; private ProgressionDirector _director; private PlayerActor _player; private RunBoons _run;

        [SetUp] public void Setup() { _hadWeapon = PlayerPrefs.HasKey(WeaponLoadout.PreferenceKey); _oldWeapon = PlayerPrefs.GetInt(WeaponLoadout.PreferenceKey, 0); PlayerPrefs.SetInt(WeaponLoadout.PreferenceKey, 0); }
        [TearDown] public void Teardown()
        {
            if (_hadWeapon) PlayerPrefs.SetInt(WeaponLoadout.PreferenceKey, _oldWeapon); else PlayerPrefs.DeleteKey(WeaponLoadout.PreferenceKey);
            Time.timeScale = 1f; UnityEditor.SessionState.EraseString(RunSeedSource.NextEditorSeedKey);
        }

        private IEnumerator Load(Func<bool> wanted)
        {
            for (ulong seed = 101; seed < 141; seed++)
            {
                UnityEditor.SessionState.SetString(RunSeedSource.NextEditorSeedKey, seed.ToString());
                yield return SceneManager.LoadSceneAsync("FirstSector");
                for (int i = 0; i < 6; i++) yield return null;
                _director = Object.FindFirstObjectByType<ProgressionDirector>();
                if (wanted()) break;
            }
            Assert.IsTrue(wanted(), "One of the tried seeds has the wanted room.");
            _player = Object.FindFirstObjectByType<PlayerActor>(); _run = _player.GetComponent<RunBoons>(); _player.AddDamageImmunity(_director);
        }

        private T Hazard<T>(int node) where T : class => _director.RoomHazards(node)?.OfType<T>().FirstOrDefault();

        [UnityTest] public IEnumerator CapacitorWarnsShocksOnceSparesTheUntouchedChallengeAndCanWinTheRoom()
        {
            yield return Load(() => _director.ManualChallengeNode >= 0 && Hazard<FloorCapacitor>(_director.ManualChallengeNode) != null);
            int id = _director.ManualChallengeNode; var session = _director.ManualSession; var node = session.Route.Node(id);
            node.MarkChallenge(ChallengeRule.Untouched);
            Assert.IsTrue(AllOff(-1), "Everything is off before the first fight.");
            yield return WalkTo(id); yield return null;
            Assert.IsTrue(_director.RoomHazards(id).All(h => h.Powered)); Assert.IsTrue(AllOff(id), "Only the current room is on.");
            var hud = _director.GetComponentInChildren<ChallengeHud>(); Assert.IsNotNull(hud);
            var capacitor = Hazard<FloorCapacitor>(id); Assert.IsEmpty(capacitor.GetComponentsInChildren<Collider>(true));

            // One enemy left, standing still beside the player on the plate.
            var enemies = _director.GetComponentsInChildren<Actor>().Where(a => !(a is PlayerActor)).ToList();
            var enemy = enemies.First(a => !a.TryGetComponent<IIncomingDamageFilter>(out _) && !a.TryGetComponent<SpawnerBehavior>(out _));
            foreach (var other in enemies) { if (other.TryGetComponent<EnemyAI>(out var ai)) ai.enabled = false; if (other != enemy) Kill(other); }
            while (capacitor.Current != FloorCapacitor.State.Ready) yield return null;
            _player.RemoveDamageImmunity(_director);
            Vector3 centre = capacitor.transform.position;
            Assert.IsTrue(_player.GetComponent<NavMeshAgent>().Warp(centre + Vector3.right)); Assert.IsTrue(enemy.GetComponent<NavMeshAgent>().Warp(centre + Vector3.left));
            enemy.health = 100f; float playerHealth = _player.health; int hits = 0, enemyHits = 0;
            _player.DamageReceived += (_, __) => hits++; enemy.DamageReceived += (_, __) => enemyHits++;
            yield return Until(() => capacitor.Current == FloorCapacitor.State.Warning); float warned = Time.time;
            while (capacitor.Current == FloorCapacitor.State.Warning) { Assert.AreEqual(0, hits + enemyHits, "No damage during the warning."); yield return null; }
            Assert.That(Time.time - warned, Is.EqualTo(1f).Within(.12f));
            yield return Until(() => capacitor.Current == FloorCapacitor.State.Recharge);
            Assert.AreEqual(1, hits); Assert.AreEqual(1, enemyHits); Assert.Less(_player.health, playerHealth); Assert.AreEqual(40f, enemy.health, .01f);
            Assert.AreEqual(0, hud.HitsTaken, "The scenery does not spend a hit.");
            _player.TakeDamage(1f); Assert.AreEqual(1, hud.HitsTaken, "An ordinary hit still does.");

            // The next discharge kills the last enemy: the room ends as usual and the hazards go off.
            _player.AddDamageImmunity(_director);
            yield return Until(() => enemy == null || enemy.IsDead);
            yield return Until(() => session.Phase != RunPhase.Encounter);
            Assert.AreEqual(RunPhase.RewardPending, session.Phase); yield return null;
            Assert.IsTrue(AllOff(-1), "Off once the room is won.");
            yield return TakeRewards(id, true);
        }

        private bool AllOff(int except) => _director.ManualSession.Route.Nodes.Where(n => n.Id != except).All(n => _director.RoomHazards(n.Id)?.All(h => !h.Powered) ?? true);

        private static IEnumerator Until(Func<bool> done)
        { float end = Time.realtimeSinceStartup + 14f; while (!done()) { Assert.Less(Time.realtimeSinceStartup, end, "timed out"); yield return null; } }

        private void Kill(Actor enemy)
        { enemy.transform.rotation = Quaternion.LookRotation(enemy.transform.position - _player.transform.position + new Vector3(.01f, 0f, .01f)); enemy.TakeDamage(1000000f); }

        private IEnumerator WalkTo(int target)
        {
            var session = _director.ManualSession;
            foreach (int node in session.Route.Paths.First(p => p.Contains(target)).Skip(1))
            {
                Assert.IsTrue(_director.TryCommitDestination(session.Id, node), "commit " + node);
                Assert.IsTrue(_player.GetComponent<NavMeshAgent>().Warp(session.Route.Node(node).Center));
                Assert.IsTrue(_director.TryEnterNode(session.Id, node)); yield return null;
                if (node == target) yield break;
                if (session.Phase == RunPhase.RepairPending) { Assert.IsTrue(_director.TryResolveRepair(session.Id, node, false)); yield return null; continue; }
                yield return Until(() => { foreach (var enemy in _director.GetComponentsInChildren<Actor>()) Kill(enemy); return session.Phase != RunPhase.Encounter; });
                yield return TakeRewards(node, false);
            }
        }

        private IEnumerator TakeRewards(int node, bool bonusExpected)
        {
            var session = _director.ManualSession;
            while (session.Phase == RunPhase.RewardPending)
            {
                yield return null; yield return null;
                if (!_run.IsChoosing) Assert.IsTrue(_director.TryOpenManualReward(session.Id, node, session.RewardOrdinal));
                Assert.IsTrue(_run.Choose(0));
            }
            yield return null;
            if (bonusExpected) Assert.IsTrue(_run.IsChoosing && _run.IsBonusChoice, "The challenge was met.");
            while (_run.IsChoosing && _run.IsBonusChoice) { yield return null; Assert.IsTrue(_run.Choose(0)); yield return null; }
        }

        // ---------------------------------------------------------------- review captures (run by name)
        [Explicit("Capturas em Temp/Universo1/perigos; rodar pelo nome")]
        [UnityTest, Timeout(600000)] public IEnumerator CaptureHazards()
        {
            int Room<T>() where T : class => _director.ManualSession.Route.Nodes.Where(n => Hazard<T>(n.Id) != null).Select(n => n.Id).DefaultIfEmpty(-1).First();
            yield return Load(() => Room<FloorCapacitor>() >= 0);
            int id = Room<FloorCapacitor>(); yield return WalkTo(id); yield return null;
            var capacitor = Hazard<FloorCapacitor>(id); var enemies = Freeze();
            for (int i = 0; i < Mathf.Min(4, enemies.Count); i++) enemies[i].GetComponent<NavMeshAgent>().Warp(capacitor.transform.position + Quaternion.Euler(0, 40 + i * 90, 0) * Vector3.forward * 1.3f);
            _player.GetComponent<NavMeshAgent>().Warp(capacitor.transform.position + new Vector3(-3.6f, 0, -1.2f));
            yield return Until(() => capacitor.Current == FloorCapacitor.State.Recharge); // lets the camera settle
            yield return Until(() => capacitor.Current == FloorCapacitor.State.Warning && capacitor.Progress > .72f); Shot("capacitor-aviso");
            yield return Until(() => capacitor.Current == FloorCapacitor.State.Discharge && capacitor.Progress > .1f); Shot("capacitor-descarga");

            yield return Load(() => Room<ElectricFloorStrip>() >= 0);
            id = Room<ElectricFloorStrip>(); yield return WalkTo(id); yield return null;
            var strip = Hazard<ElectricFloorStrip>(id); enemies = Freeze();
            for (int i = 0; i < Mathf.Min(2, enemies.Count); i++) enemies[i].GetComponent<NavMeshAgent>().Warp(strip.transform.position + strip.transform.forward * (i * 2.4f - 1.2f));
            _player.GetComponent<NavMeshAgent>().Warp(strip.transform.position - strip.transform.right * 2.4f);
            yield return new WaitForSeconds(1.5f);
            yield return Until(() => strip.Current == ElectricFloorStrip.State.Discharge); yield return null; Shot("faixa-descarga");
        }

        private List<Actor> Freeze()
        {
            var enemies = _director.GetComponentsInChildren<Actor>().Where(a => !(a is PlayerActor) && a.GetComponent<NavMeshAgent>()).ToList();
            foreach (var enemy in enemies) { if (enemy.TryGetComponent<EnemyAI>(out var ai)) ai.enabled = false; enemy.health = 100000f; }
            return enemies;
        }

        private static void Shot(string name)
        {
            string folder = Path.GetFullPath("Temp/Universo1/perigos"); Directory.CreateDirectory(folder);
            var camera = Camera.main; var target = RenderTexture.GetTemporary(1920, 1080, 24, RenderTextureFormat.ARGB32); var old = camera.targetTexture;
            camera.targetTexture = target; camera.Render(); camera.targetTexture = old;
            var active = RenderTexture.active; RenderTexture.active = target;
            var image = new Texture2D(1920, 1080, TextureFormat.RGB24, false); image.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); image.Apply(); RenderTexture.active = active;
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG()); Object.Destroy(image); RenderTexture.ReleaseTemporary(target);
        }
    }
}
