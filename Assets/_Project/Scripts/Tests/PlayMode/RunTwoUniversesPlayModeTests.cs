using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace TechGuy.Tests
{
    /// <summary>The published run crosses from the first boss into the drawn noir and only ends there. Damage comes from the script.</summary>
    public sealed class RunTwoUniversesPlayModeTests : RunSummaryIsolatedPlayModeFixture
    {
        private static readonly string[] Golpes = { GauntletGolpeCatalog.HeavyWeightId, GauntletGolpeCatalog.AirFistId, GauntletGolpeCatalog.PlantedChargeId };
        private static string Tick(string id) => "TechGuy.Playtest.GolpesRun." + id;
        private readonly Dictionary<string, bool> _ticks = new Dictionary<string, bool>();
        private bool _hadWeapon; private int _weapon;
        private ProgressionDirector _director; private PlayerActor _player; private RunBoons _run; private RunSessionState _session;
        private MetaProgressProfile _before;

        [SetUp] public void Prepare()
        {
            _hadWeapon = PlayerPrefs.HasKey(WeaponLoadout.PreferenceKey); _weapon = PlayerPrefs.GetInt(WeaponLoadout.PreferenceKey, 0); PlayerPrefs.SetInt(WeaponLoadout.PreferenceKey, 0);
            foreach (string id in Golpes) { _ticks[id] = SessionState.GetBool(Tick(id), false); SessionState.SetBool(Tick(id), true); }
            Directory.CreateDirectory("Temp/Salas/run");
        }

        [TearDown] public void Restore()
        {
            foreach (var pair in _ticks) SessionState.SetBool(Tick(pair.Key), pair.Value);
            if (_hadWeapon) PlayerPrefs.SetInt(WeaponLoadout.PreferenceKey, _weapon); else PlayerPrefs.DeleteKey(WeaponLoadout.PreferenceKey);
            PlayerPrefs.Save(); Time.timeScale = 1f;
        }

        [UnityTest, Timeout(280000)] public IEnumerator RunGoesFromTheFirstBossThroughTheNoirToTheNexus()
        {
            yield return ReachNoir();
            // First noir fight: nobody is healed at the door, the cards of the Golpes work, one card comes after it.
            var path = _session.Route.Paths[0]; float entering = _player.health; int cards = _run.Acquired.Count;
            var ui = Object.FindFirstObjectByType<ManualRunUI>(); var pause = Object.FindFirstObjectByType<PauseMenuUI>();
            Assert.IsTrue(ui.TryOpenMap()); yield return new WaitForSecondsRealtime(.6f); yield return Capture("4-mapa"); pause.Resume(); yield return null; yield return null;
            // The door opens by touching it, as in the first universe.
            yield return new WaitForSeconds(.4f); var gate = _director.ManualEnvironment.Connections.First(c => _session.Route.Connections.Any(e => e.Id == c.ConnectionId && e.To == path[1]));
            Vector3 door = gate.Barrier.transform.position, inward = gate.FromAnchor.position - door; door.y = inward.y = 0f; float wait = Time.realtimeSinceStartup + 5f;
            yield return Step(door + inward.normalized * 1f);
            while (_session.Phase == RunPhase.RouteChoice) { Assert.Less(Time.realtimeSinceStartup, wait, "The door did not answer the touch."); yield return null; }
            Assert.AreEqual(path[1], _session.PendingDestination); Assert.IsFalse(gate.Barrier.activeInHierarchy);
            yield return Enter(path[1]);
            Assert.AreEqual(entering, _player.health, .01f, "No full heal at the door of a noir room.");
            yield return new WaitForSeconds(.6f); yield return Capture("1-primeira-sala");
            yield return Fight("inimigo do noir", 5f);
            yield return Win(path[1], capture: "2-cartas");
            Assert.Greater(_run.Acquired.Count, cards, "The room gave a card.");
            foreach (int node in path.Skip(2).Take(path.Length - 3))
            {
                if (_session.Route.Node(node).Kind != ManualNodeKind.Repair) { yield return Enter(node); yield return Win(node); continue; }
                _player.TakeDamage(_player.maxHealth * .5f); while (_player.IsCombatHitStopped) yield return null;
                yield return Enter(node); float hurt = _player.health, share = _session.Route.Node(node).RepairFraction;
                Assert.IsTrue(_director.TryResolveRepair(_session.Id, node, true));
                Assert.AreEqual(Mathf.Min(_player.maxHealth, hurt + _player.maxHealth * share), _player.health, 1f); Debug.Log("RUN2: rest room healed " + share.ToString("P0"));
            }
            yield return Enter(_session.Route.BossNode); yield return new WaitForSeconds(1f);
            yield return Fight("Acendedor", 6f);
            yield return Kill();
            Assert.IsTrue(_director.ManualVictoryPresenting); Assert.AreEqual("UNIVERSO 2 CONCLUÍDO", _director.GetComponentInChildren<UniverseVictoryBanner>().Text);
            yield return new WaitForSecondsRealtime(.8f); yield return Capture("3-vitoria");
            yield return RunVictoryTestSupport.WaitForPortal(_director, 8f, true); Assert.IsFalse(_director.NextUniverseWaits);
            yield return Step(_director.ManualExtractionPortal.transform.position); Assert.IsTrue(_director.ManualExtractionPortal.TryEnter());
            yield return WaitForNexus(RunOutcome.Extracted);
            var after = MetaProgressStore.CreateDefault().Load();
            Assert.AreEqual(_before.runsStarted + 1, after.runsStarted); Assert.AreEqual(_before.runsFinished + 1, after.runsFinished); Assert.AreEqual(_before.victories + 1, after.victories, "One run, one victory."); Assert.AreEqual(_before.deaths, after.deaths);
            CollectionAssert.Contains(after.universesCleared, RoomFamilySet.Noir.UniverseId); Assert.AreEqual("Victory", after.FindRun(_session.Id.ToString()).outcome);
        }

        [UnityTest, Timeout(280000)] public IEnumerator DyingInTheNoirClosesTheRunAsADeath()
        {
            yield return ReachNoir();
            yield return Enter(_session.Route.Paths[0][1]); yield return new WaitForSeconds(.3f);
            _player.TakeDamage(1000000f);
            yield return WaitForNexus(RunOutcome.Dead);
            var after = MetaProgressStore.CreateDefault().Load();
            Assert.AreEqual(_before.deaths + 1, after.deaths); Assert.AreEqual(_before.runsFinished + 1, after.runsFinished); Assert.AreEqual(_before.victories + 1, after.victories, "The first boss still counts.");
            Assert.AreEqual("Death", after.FindRun(_session.Id.ToString()).outcome);
        }

        [UnityTest, Timeout(280000)] public IEnumerator BossShortcutAndAbandonWorkInTheNoir()
        {
            yield return ReachNoir(); yield return new WaitForSeconds(.3f);
            var shortcut = _director.GetComponent<DevBossShortcut>(); shortcut.StartCoroutine((IEnumerator)typeof(DevBossShortcut).GetMethod("RunToBoss", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(shortcut, new object[] { _session }));
            float end = Time.realtimeSinceStartup + 60f; while (_session.Phase != RunPhase.Encounter || _session.CurrentNode != _session.Route.BossNode) { Assert.Less(Time.realtimeSinceStartup, end); yield return null; }
            yield return new WaitForSeconds(.5f);
            while (!Object.FindFirstObjectByType<ManualRunUI>().TryAbortRun()) { Assert.Less(Time.realtimeSinceStartup, end); yield return null; }
            yield return WaitForNexus(RunOutcome.Aborted);
            var after = MetaProgressStore.CreateDefault().Load(); Assert.AreEqual(_before.abandons + 1, after.abandons); Assert.AreEqual(_before.runsFinished + 1, after.runsFinished); Assert.AreEqual("Aborted", after.FindRun(_session.Id.ToString()).outcome);
        }

        // ------------------------------------------------------------------ steps

        private IEnumerator ReachNoir()
        {
            _before = MetaProgressStore.CreateDefault().Load();
            yield return SceneManager.LoadSceneAsync("FirstSector"); for (int i = 0; i < 5; i++) yield return null;
            _director = Object.FindFirstObjectByType<ProgressionDirector>(); _player = Object.FindFirstObjectByType<PlayerActor>(); _run = _player.GetComponent<RunBoons>(); _session = _director.ManualSession;
            _player.AddDamageImmunity(_run);
            foreach (int node in _session.Route.Paths[0].Skip(1))
            {
                yield return Enter(node);
                if (_session.Phase == RunPhase.RepairPending) Assert.IsTrue(_director.TryResolveRepair(_session.Id, node, false));
                else if (_session.Phase == RunPhase.Encounter) { if (node == _session.Route.BossNode) yield return Kill(); else yield return Win(node); }
            }
            Assert.AreEqual("UNIVERSO 1 CONCLUÍDO", _director.GetComponentInChildren<UniverseVictoryBanner>().Text);
            _player.RemoveDamageImmunity(_run); _player.TakeDamage(_player.maxHealth * .25f); while (_player.IsCombatHitStopped) yield return null;
            yield return RunVictoryTestSupport.WaitForPortal(_director, 8f, true); Assert.IsTrue(_director.NextUniverseWaits);
            float health = _player.health; var cards = _run.Acquired.ToList(); int revision = _session.InventoryRevision, mutations = _session.MutationAcquisitions, firstNodes = _session.Route.BossNode; var id = _session.Id;
            yield return Step(_director.ManualExtractionPortal.transform.position);
            if (!_director.Curtain) Assert.IsTrue(_director.ManualExtractionPortal.TryEnter());
            var curtain = _director.Curtain; float dark = 0f, visible = 0f, end = Time.realtimeSinceStartup + 60f;
            while (curtain) { dark = curtain.LongestDarkFrame; visible = curtain.LongestVisibleFrame; Assert.Less(Time.realtimeSinceStartup, end); yield return null; }
            Debug.Log("RUN2: crossing, longest frame in the dark " + (dark * 1000f).ToString("0") + " ms, outside it " + (visible * 1000f).ToString("0") + " ms");
            Assert.IsNotNull(_director.Noir); Assert.AreEqual(id, _session.Id); Assert.AreEqual(RunPhase.RouteChoice, _session.Phase); Assert.AreEqual(1f, Time.timeScale); Assert.IsFalse(GameplayModal.IsOpen);
            Assert.AreEqual(health, _player.health, .01f, "Health continues."); CollectionAssert.AreEqual(cards, _run.Acquired.ToList(), "Cards continue."); Assert.AreEqual(revision, _session.InventoryRevision); Assert.AreEqual(mutations, _session.MutationAcquisitions);
            Assert.Greater(_session.Route.StartNode, firstNodes); Assert.IsTrue(_player.GetComponent<NavMeshAgent>().isOnNavMesh);
            Assert.AreEqual(1, Object.FindObjectsByType<Unity.AI.Navigation.NavMeshSurface>(FindObjectsSortMode.None).Count(s => s.isActiveAndEnabled)); Assert.AreEqual(1, Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Count(l => l.isActiveAndEnabled && l.type == LightType.Directional), "Only the moon.");
            var profile = MetaProgressStore.CreateDefault().Load(); Assert.IsTrue(_session.Route.PathCodes.All(code => profile.HasRoomSequence(RoomFamilySet.Noir.UniverseId, code)));
        }

        private IEnumerator Step(Vector3 to) { Assert.IsTrue(_player.GetComponent<NavMeshAgent>().Warp(to)); yield return null; }

        private IEnumerator Enter(int node)
        {
            float end = Time.realtimeSinceStartup + 5f;
            while (_session.PendingDestination != node && !_director.TryCommitDestination(_session.Id, node)) { Assert.Less(Time.realtimeSinceStartup, end, "Commit " + node + " in " + _session.Phase); yield return null; }
            yield return Step(_director.Noir ? _director.Noir.Stage.EntryPoint(node - NoirUniverse.FirstId) : _session.Route.Node(node).Center);
            while (_session.Phase == RunPhase.Traversal) { _director.TryEnterNode(_session.Id, node); Assert.Less(Time.realtimeSinceStartup, end, "Enter " + node); yield return null; }
        }

        private IEnumerator Kill()
        {
            float end = Time.realtimeSinceStartup + 10f;
            while (_session.Phase == RunPhase.Encounter || _session.Phase == RunPhase.FinalResolution) { EncounterTestKill.All(_director, _player); Assert.Less(Time.realtimeSinceStartup, end, "Fight of " + _session.CurrentNode + " does not end: " + _director.ManualLiveEnemyCount); yield return null; }
        }

        private IEnumerator Win(int node, string capture = null)
        {
            yield return Kill(); Assert.AreEqual(RunPhase.RewardPending, _session.Phase); Assert.IsTrue(_director.ManualEnvironment.Connections.All(c => c.Barrier.activeInHierarchy), "Doors wait for the card.");
            float end = Time.realtimeSinceStartup + 10f; bool taken = false;
            while (_session.Phase == RunPhase.RewardPending)
            {
                Assert.Less(Time.realtimeSinceStartup, end, "Reward of " + node); yield return null;
                if (!_run.IsChoosing) { _director.TryOpenManualReward(_session.Id, node, _session.RewardOrdinal); continue; }
                if (capture != null && !taken) { taken = true; yield return new WaitForSecondsRealtime(.8f); yield return Capture(capture); end += 5f; }
                Assert.Greater(_run.Choices.Count, 0); _run.Choose(0);
            }
            yield return null; if (_run.IsChoosing) _run.Choose(0); // bonus of the challenge room
            yield return null;
        }

        /// <summary>Real punches beside one enemy, with the three Golpes owned. The damage rows of the run tell who did it.</summary>
        private IEnumerator Fight(string label, float seconds)
        {
            _player.AddDamageImmunity(_run); var controls = _player.GetComponent<CharControlScript>(); float end = Time.time + seconds; var before = Rows();
            while (Time.time < end && _director.ManualLiveEnemyCount > 0)
            {
                var enemy = _director.Noir.GetComponentsInChildren<Actor>().Where(a => !a.IsDead).OrderBy(a => (a.transform.position - _player.transform.position).sqrMagnitude).First();
                Vector3 away = _player.transform.position - enemy.transform.position; away.y = 0f;
                if (away.magnitude > 1.7f && !_player.IsCombatHitStopped) _player.GetComponent<NavMeshAgent>().Warp(enemy.transform.position + (away.sqrMagnitude > .01f ? away.normalized : Vector3.back) * 1.3f);
                // A fist of air never hurts who took the punch: somebody has to be behind.
                Vector3 line = (enemy.transform.position - _player.transform.position).normalized; var behind = _director.Noir.GetComponentsInChildren<Actor>().FirstOrDefault(a => a != enemy && !a.IsDead && a.GetComponent<NavMeshAgent>());
                if (behind && (behind.transform.position - enemy.transform.position).magnitude > 4f) behind.GetComponent<NavMeshAgent>().Warp(enemy.transform.position + line * 2.8f);
                controls.TryDirectionalBasicAttack(enemy.transform.position); yield return null;
            }
            // The Editor window may be behind another one; the player's keyboard gate then stays shut.
            _player.SendMessage("OnApplicationFocus", true, SendMessageOptions.DontRequireReceiver); var holder = _player.GetComponent<AbilityHolder>(); bool asura = false; string why = ""; System.Action<int, AbilityUseFailure> note = (slot, reason) => why = slot + " " + reason; holder.AbilityRejected += note; _player.GetComponent<BreakerGauntletCombat>().AddAsuraEnergy(100); end = Time.time + 2f; while (!asura && Time.time < end && _director.ManualLiveEnemyCount > 0) { asura = holder.TryUseAbility(3); yield return null; }
            for (float until = Time.time + 3f; Time.time < until && _director.ManualLiveEnemyCount > 0;) yield return null;
            Debug.Log("RUN2: Asura against " + label + ": " + asura + " " + why + " energy " + _player.GetComponent<BreakerGauntletCombat>().Energy + " locked " + holder.IsSkillLocked(3)); holder.AbilityRejected -= note; if (_director.ManualLiveEnemyCount > 0 || asura) Assert.IsTrue(asura, "Asura: " + why);
            _player.RemoveDamageImmunity(_run);
            var rows = Rows(); string text = string.Join("; ", rows.Where(r => !before.TryGetValue(r.Key, out float was) || r.Value > was + .01f).Select(r => r.Key + "=" + (r.Value - (before.TryGetValue(r.Key, out float w) ? w : 0f)).ToString("0")));
            Debug.Log("RUN2: Golpes against " + label + ": " + text); Assert.IsNotEmpty(text, "Nothing hurt " + label);
        }

        private Dictionary<string, float> Rows()
        {
            var result = new Dictionary<string, float>();
            foreach (var row in _director.CurrentRunSummary.Damage) { string key = row.Ability + "/" + row.Producer + "/" + row.ProducerId; result[key] = (result.TryGetValue(key, out float sum) ? sum : 0f) + (float)row.Effective; }
            return result;
        }

        private static IEnumerator Capture(string name)
        {
            string file = Path.GetFullPath("Temp/Salas/run/" + name + ".png"); if (File.Exists(file)) File.Delete(file);
            ScreenCapture.CaptureScreenshot(file); float end = Time.realtimeSinceStartup + 4f;
            while (!File.Exists(file) && Time.realtimeSinceStartup < end) yield return null;
            yield return null;
        }

        private IEnumerator WaitForNexus(RunOutcome outcome)
        {
            float end = Time.realtimeSinceStartup + 25f; while (SceneManager.GetActiveScene().name != "Nexus") { Assert.Less(Time.realtimeSinceStartup, end); yield return null; }
            for (int i = 0; i < 4; i++) yield return null;
            Assert.AreEqual(outcome, _session.Outcome); Assert.AreEqual(RunPhase.Ended, _session.Phase);
        }
    }
}
