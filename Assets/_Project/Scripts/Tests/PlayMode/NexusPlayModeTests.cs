using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace TechGuy.Tests
{
    /// <summary>The functions of the Nexus on its real scene. Each test owns a fresh temporary profile and gives the loadout preferences back.</summary>
    public sealed class NexusPlayModeTests : RunSummaryIsolatedPlayModeFixture
    {
        private const float PlazaEdge = 12f, ResidentReached = 22.6f;
        private static readonly string[] LoadoutKeys = { WeaponLoadout.PreferenceKey, "TechGuy.Loadout.Unlocked.1", "TechGuy.Loadout.Unlocked.2" };
        private readonly int?[] _loadout = new int?[LoadoutKeys.Length];
        private string _profileDirectory;
        private Keyboard _keyboard, _oldKeyboard; private Mouse _mouse, _oldMouse; private bool _keyboardEnabled, _mouseEnabled;
        private InputSettings.BackgroundBehavior _background; private InputSettings.EditorInputBehaviorInPlayMode _editorInput;
        private PlayerActor _player; private RunResultsPresenter _results; private NexusDock _dock;

        [SetUp]
        public void Isolate()
        {
            _profileDirectory = Path.Combine(Path.GetTempPath(), "TechGuyTests", "Nexus-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_profileDirectory);
            MetaProgressStore.DirectoryOverride = _profileDirectory;
            for (int i = 0; i < LoadoutKeys.Length; i++) { _loadout[i] = PlayerPrefs.HasKey(LoadoutKeys[i]) ? PlayerPrefs.GetInt(LoadoutKeys[i]) : (int?)null; PlayerPrefs.SetInt(LoadoutKeys[i], i == 0 ? 0 : 1); }
            _background = InputSystem.settings.backgroundBehavior; _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _oldKeyboard = Keyboard.current; _oldMouse = Mouse.current;
            _keyboardEnabled = _oldKeyboard != null && _oldKeyboard.enabled; _mouseEnabled = _oldMouse != null && _oldMouse.enabled;
            if (_keyboardEnabled) InputSystem.DisableDevice(_oldKeyboard); if (_mouseEnabled) InputSystem.DisableDevice(_oldMouse);
            _keyboard = InputSystem.AddDevice<Keyboard>("Nexus virtual keyboard"); _keyboard.MakeCurrent(); _mouse = InputSystem.AddDevice<Mouse>("Nexus virtual mouse"); _mouse.MakeCurrent();
            Time.timeScale = 1f;
        }

        [TearDown]
        public void Restore()
        {
            if (DialoguePanel.Current) DialoguePanel.Current.Close();
            Time.timeScale = 1f; PrologueHandoff.ConsumeNexusArrival();
            InputSystem.RemoveDevice(_keyboard); InputSystem.RemoveDevice(_mouse);
            if (_keyboardEnabled) InputSystem.EnableDevice(_oldKeyboard); if (_mouseEnabled) InputSystem.EnableDevice(_oldMouse);
            _oldKeyboard?.MakeCurrent(); _oldMouse?.MakeCurrent();
            InputSystem.settings.backgroundBehavior = _background; InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
            for (int i = 0; i < LoadoutKeys.Length; i++) { if (_loadout[i].HasValue) PlayerPrefs.SetInt(LoadoutKeys[i], _loadout[i].Value); else PlayerPrefs.DeleteKey(LoadoutKeys[i]); }
            PlayerPrefs.Save();
            MetaProgressStore.DirectoryOverride = MetaProgressTestIsolation.Directory;
            try { Directory.Delete(_profileDirectory, true); } catch (IOException) { }
        }

        [UnityTest]
        public IEnumerator PedestalEquipsWithoutASkillAndWaitsForResultsAndPause()
        {
            yield return Enter(); int casts = 0; var holder = _player.GetComponent<AbilityHolder>(); holder.AbilityUsed += _ => casts++;
            Assert.AreEqual("Gauntlet", _player.CurrentWeapon.name); yield return StandAt("Pedestal Arco");

            _results.OpenManual(); yield return null; yield return Tap(GamePreferences.InteractionAction);
            Assert.AreEqual("Gauntlet", _player.CurrentWeapon.name, "The results are in front of the pedestal.");
            _results.Close(); yield return null; yield return null; yield return null;

            var pause = _player.GetComponent<PauseMenuUI>();
            yield return Tap(Key.Escape); Assert.IsTrue(pause.IsPaused);
            yield return Tap(GamePreferences.InteractionAction); Assert.AreEqual("Gauntlet", _player.CurrentWeapon.name, "Paused.");
            if (pause.IsPaused) yield return Tap(Key.Escape);
            Assert.IsFalse(pause.IsPaused); yield return null; yield return null; yield return null;

            yield return Tap(GamePreferences.InteractionAction);
            Assert.AreNotEqual("Gauntlet", _player.CurrentWeapon.name, "The bow was equipped."); Assert.AreEqual(1, PlayerPrefs.GetInt(WeaponLoadout.PreferenceKey));
            Assert.AreEqual(0, casts, "The key only equips.");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator PortalStartsTheRunAndGivingUpComesBackWithItsResult()
        {
            yield return Enter(); yield return StandAt("Portal"); yield return Tap(GamePreferences.InteractionAction);
            yield return Arrive("FirstSector");
            var director = Object.FindFirstObjectByType<ProgressionDirector>(); var session = director.ManualSession;
            Assert.IsTrue(director.TryAbortManualRun(session.Id));
            yield return Arrive("Nexus"); Find();
            Assert.IsTrue(_results.IsOpen); Assert.AreEqual(session.Id.ToString(), _results.Model.SessionId); Assert.AreEqual("Aborted", _results.Model.Outcome);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator RescuedDockWaitsForTheConversationBuildsOnceAndIsBornMounted()
        {
            yield return Enter(); yield return new WaitForSeconds(2.2f);
            Assert.AreEqual(NexusDockState.Absent, _dock.State, "Nobody was rescued.");

            var store = MetaProgressStore.CreateDefault(); var profile = store.Load(); profile.rescuedAllies.Add(MetaAllies.Unknown); store.Save(profile);
            PrologueHandoff.ExpectNexusArrival(); yield return Enter();
            var terminal = Object.FindFirstObjectByType<NexusUpgradeTerminal>(); Assert.IsFalse(terminal.IsAvailable, "There is no ground under it yet.");
            for (int line = 0; line < PrologueScript.NexusArrival.Length; line++)
            {
                yield return Until(() => DialoguePanel.IsOpen, 4f, "line " + line + " of the arrival"); yield return new WaitForSecondsRealtime(line == 0 ? 2f : .1f);
                Assert.AreEqual(NexusDockState.Absent, _dock.State, "It waits for the conversation."); DialoguePanel.Current.Close(); yield return null;
            }
            yield return Until(() => _dock.State == NexusDockState.Signal, 5f, "the signal"); Assert.IsFalse(Seen());

            var agent = _player.GetComponent<NavMeshAgent>(); float end = Time.realtimeSinceStartup + 25f;
            while (_dock.State != NexusDockState.Mounted)
            {
                Assert.Less(Time.realtimeSinceStartup, end, "The dock was never finished.");
                agent.Warp(new Vector3(Mathf.Min(PlazaEdge - 1f + _dock.OpenLength, ResidentReached), .1f, 0)); yield return null;
            }
            Assert.IsTrue(Seen(), "Written the moment it is whole."); Assert.IsTrue(terminal.IsAvailable);

            yield return Enter(); Assert.AreEqual(NexusDockState.Mounted, _dock.State, "From now on it is born mounted.");
        }

        [UnityTest]
        public IEnumerator TrainingButtonTurnsTheStripOnAndOffWithoutASkill()
        {
            yield return Enter(); int casts = 0; _player.GetComponent<AbilityHolder>().AbilityUsed += _ => casts++;
            var button = Object.FindFirstObjectByType<NexusTrainingSwitch>(); var strip = button.GetComponentInChildren<ElectricFloorStrip>();
            GameObject on = button.transform.Find("Botão ligado").gameObject, off = button.transform.Find("Botão desligado").gameObject;
            Assert.IsFalse(strip.Powered); Assert.IsFalse(strip.HurtsPlayer); Assert.IsTrue(off.activeSelf && !on.activeSelf);
            yield return StandAt("Treino");
            yield return Tap(GamePreferences.InteractionAction); Assert.IsTrue(strip.Powered); Assert.IsTrue(on.activeSelf && !off.activeSelf);
            yield return Tap(GamePreferences.InteractionAction); Assert.IsFalse(strip.Powered); Assert.IsTrue(off.activeSelf && !on.activeSelf);
            Assert.AreEqual(0, casts);
        }

        // ---------------------------------------------------------------- helpers
        private static bool Seen() => MetaProgressStore.CreateDefault().Load().HasSeenDialogue(MetaAllies.UnknownDockKey);

        private IEnumerator Enter() { yield return SceneManager.LoadSceneAsync("Nexus"); yield return null; yield return null; Find(); yield return Focus(); }

        private void Find()
        { _player = Object.FindFirstObjectByType<PlayerActor>(); _results = Object.FindFirstObjectByType<RunResultsPresenter>(); _dock = Object.FindFirstObjectByType<NexusDock>(); }

        private IEnumerator Focus()
        { _player.GetComponent<CharControlScript>().SendMessage("OnApplicationFocus", true); InputSystem.QueueStateEvent(_keyboard, new KeyboardState()); yield return null; yield return null; yield return null; }

        private IEnumerator StandAt(string station)
        {
            var point = GameObject.Find("Estações/" + station + "/Interaction point"); Assert.IsNotNull(point, station);
            Assert.IsTrue(_player.GetComponent<NavMeshAgent>().Warp(point.transform.position), station); yield return Focus();
        }

        private IEnumerator Tap(GameControl control) => Tap((Key)Enum.Parse(typeof(Key), GamePreferences.Binding(control).ToString()));
        private IEnumerator Tap(Key key)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key)); yield return null; yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState()); yield return null; yield return null; yield return null;
        }

        /// <summary>Waits for the scene and for the black to clear. The longest frame of the way must have been spent in the dark.</summary>
        private static IEnumerator Arrive(string scene)
        {
            float last = Time.realtimeSinceStartup, shown = SceneTransition.Darkness, longest = 0f, during = 0f, end = last + 20f;
            bool arrived = false;
            while (!arrived || SceneTransition.IsActive)
            {
                yield return null;
                float now = Time.realtimeSinceStartup; Assert.Less(now, end, "Never reached " + scene + " or never cleared.");
                if (now - last > longest) { longest = now - last; during = shown; }
                if (!arrived && SceneManager.GetActiveScene().name == scene)
                { arrived = true; Assert.AreEqual(1f, shown, "The scene changes behind black."); Assert.IsTrue(GameplayModal.IsOpen, "Nothing starts in the dark."); }
                last = now; shown = SceneTransition.Darkness;
            }
            Debug.Log("Transition to " + scene + ": longest frame " + (longest * 1000f).ToString("0") + " ms with darkness " + during.ToString("0.00") + ".");
            Assert.AreEqual(1f, during, "The longest frame is hidden.");
            Assert.IsFalse(GameplayModal.IsOpen); Assert.AreEqual(1f, Time.timeScale);
        }

        private static IEnumerator Until(Func<bool> done, float seconds, string what)
        { float end = Time.realtimeSinceStartup + seconds; while (!done()) { Assert.Less(Time.realtimeSinceStartup, end, what); yield return null; } }
    }
}
