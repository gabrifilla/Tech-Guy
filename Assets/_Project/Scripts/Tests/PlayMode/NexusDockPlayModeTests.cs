using System;
using System.Collections;
using System.Collections.Generic;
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
    /// <summary>New Nexus, "praça com docas": the dock is closed until its last block lands, and never drops the player.</summary>
    public sealed class NexusDockPlayModeTests
    {
        private const string Plaza = "Assets/_Project/Scenes/Review/NexusPlaza.unity";
        private const float PlazaEdge = 12f, DockStart = 15f;

        private NavMeshAgent _player; private NexusDock _dock; private Keyboard _keyboard; private Mouse _mouse;
        private readonly List<string> _broken = new List<string>(); private string _case; private int _outside;
        private InputSettings.BackgroundBehavior _background; private InputSettings.EditorInputBehaviorInPlayMode _editorInput;

        [UnitySetUp]
        public IEnumerator OpenPlaza()
        {
            _background = InputSystem.settings.backgroundBehavior; _editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _keyboard = InputSystem.AddDevice<Keyboard>("Nexus dock virtual keyboard"); _keyboard.MakeCurrent();
            _mouse = InputSystem.AddDevice<Mouse>("Nexus dock virtual mouse"); _mouse.MakeCurrent(); _broken.Clear(); _outside = 0;
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(Plaza, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null; yield return null;
            _player = Object.FindAnyObjectByType<PlayerActor>().GetComponent<NavMeshAgent>(); _dock = Object.FindAnyObjectByType<NexusDock>();
        }

        [UnityTearDown]
        public IEnumerator ClosePlaza()
        {
            Time.timeScale = 1f;
            if (_keyboard != null) InputSystem.RemoveDevice(_keyboard);
            if (_mouse != null) InputSystem.RemoveDevice(_mouse);
            InputSystem.settings.backgroundBehavior = _background; InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
            var plaza = SceneManager.GetSceneByPath(Plaza);
            if (!plaza.isLoaded) yield break;
            SceneManager.SetActiveScene(SceneManager.CreateScene("After the dock test " + Time.frameCount));
            yield return SceneManager.UnloadSceneAsync(plaza);
        }

        [UnityTest]
        public IEnumerator AbsentAndSignalStopWalkingAndDashing()
        {
            Assert.AreEqual(NexusDockState.Absent, _dock.State); Assert.IsFalse(_dock.IsWalkable);
            yield return PushEastAndExpectTheEdge();
            _dock.SetState(NexusDockState.Signal, true);
            yield return PushEastAndExpectTheEdge();
            while (_dock.IsTransitioning) yield return null;
            yield return PushEastAndExpectTheEdge();
        }

        [UnityTest]
        public IEnumerator TestKeyMountsTheDockAndThePlayerCrosses()
        {
            yield return Tap(Key.T); Assert.AreEqual(NexusDockState.Signal, _dock.State);
            while (_dock.IsTransitioning) yield return null;
            yield return Tap(Key.T); Assert.AreEqual(NexusDockState.Mounted, _dock.State);
            float started = Time.time; Vector3 before = _player.transform.position;
            Hold(GameControl.MoveLeft);
            while (_dock.IsTransitioning) { Assert.IsFalse(_dock.IsWalkable, "Closed until the last block lands."); yield return null; }
            Hold();
            Assert.That(Time.time - started, Is.EqualTo(_dock.MountSeconds).Within(.15f));
            Assert.Greater(Vector3.Distance(before, _player.transform.position), 1f, "The player keeps control during the assembly.");
            Assert.IsTrue(_dock.IsWalkable);
            Assert.AreEqual(1, _dock.GetComponentsInChildren<UnknownFigure>().Length, "The resident is home.");

            Place(new Vector3(9.5f, .1f, 0)); yield return null; yield return null;
            Hold(GameControl.MoveRight);
            yield return Until(() => _player.transform.position.x > DockStart + 1f, 4f, "The player crosses the bridge.");
            Hold();
            Assert.Greater(_player.transform.position.y, -.2f);
        }

        [UnityTest]
        public IEnumerator DismountingUnderThePlayerBringsThemBack()
        {
            foreach (var spot in new[] { new Vector3(17f, .1f, -2.5f), new Vector3(13.5f, .1f, 0) })
            {
                _dock.SetState(NexusDockState.Mounted, false);
                yield return null; yield return null;
                Place(spot); yield return null;
                Assert.IsTrue(_dock.Contains(_player.transform.position));
                _dock.SetState(NexusDockState.Absent, true);
                Assert.Less(_player.transform.position.x, PlazaEdge, "Back in the plaza in the same frame.");
                Assert.IsFalse(_dock.IsWalkable);
                yield return null; yield return null;
                Assert.IsTrue(_player.isOnNavMesh);
                yield return PushEastAndExpectTheEdge();
                while (_dock.IsTransitioning) yield return null;
            }
        }

        [UnityTest]
        public IEnumerator PauseHoldsTheAssembly()
        {
            _dock.SetState(NexusDockState.Mounted, true);
            yield return new WaitForSeconds(1f);
            Time.timeScale = 0f; yield return null;
            var blocks = _dock.GetComponentsInChildren<MeshFilter>(); var held = Array.ConvertAll(blocks, b => b.transform.position);
            yield return new WaitForSecondsRealtime(2f);
            Assert.IsTrue(_dock.IsTransitioning); Assert.IsFalse(_dock.IsWalkable);
            for (int i = 0; i < blocks.Length; i++) Assert.AreEqual(held[i], blocks[i].transform.position);
            Time.timeScale = 1f;
            yield return Until(() => _dock.IsWalkable, 3f, "It finishes after the pause.");
        }

        // x = 0 is where the player is born; the NavMesh has a vertex at (0, 0) and a ray through it reports an edge.
        [UnityTest]
        public IEnumerator WalksFromTheArrivalToThePortalInOneGo([Values(0f, .3f)] float x)
        {
            _case = "walk"; Assert.Less(Vector3.Distance(Flat(_player.transform.position), new Vector3(0, 0, -5)), .6f, "Starts at the arrival.");
            if (x != 0f) { Place(new Vector3(x, .1f, -5)); yield return null; }
            yield return WalkUntil(GameControl.MoveUp, p => p.z >= 8.3f);
            Report();
        }

        [UnityTest]
        public IEnumerator WalksAcrossTheMiddleOfThePlaza()
        {
            _case = "across"; Place(new Vector3(-5f, .1f, 0)); yield return null;
            yield return WalkUntil(GameControl.MoveRight, p => p.x >= 5f);
            Report();
        }

        private IEnumerator WalkUntil(GameControl control, Func<Vector3, bool> arrived)
        {
            float end = Time.time + 12f, stuck = 0f; Vector3 last = _player.transform.position;
            while (!arrived(_player.transform.position))
            {
                Hold(control); yield return null; Watch();
                stuck = Vector3.Distance(last, _player.transform.position) < .001f ? stuck + Time.deltaTime : 0f; last = _player.transform.position;
                Assert.Less(stuck, 1.5f, "Stopped at " + last.ToString("F3")); Assert.Less(Time.time, end, "Too slow, at " + last);
            }
            Hold();
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator SkillsNeverCrossTheBarrierNorTheRails()
        {
            foreach (var state in new[] { NexusDockState.Absent, NexusDockState.Signal })
            {
                _dock.SetState(state, false); yield return null; yield return null;
                foreach (float z in new[] { 0f, 1.2f }) yield return CastAll(state + " barrier", new Vector3(9.5f, .1f, z), Vector3.right);
            }
            yield return CastAll("plaza south", new Vector3(0, .1f, -7.5f), Vector3.back);
            yield return CastAll("plaza west", new Vector3(-10.5f, .1f, 0), Vector3.left);
            yield return CastAll("plaza corner", new Vector3(10.8f, .1f, 5f), new Vector3(1, 0, .4f));
            yield return CastAll("crossing east", new Vector3(5.5f, .1f, 10.5f), Vector3.right);
            _dock.SetState(NexusDockState.Mounted, false); yield return null; yield return null;
            yield return CastAll("bridge north", new Vector3(13.5f, .1f, 0), Vector3.forward);
            yield return CastAll("bridge south", new Vector3(13.5f, .1f, 0), Vector3.back);
            yield return CastAll("dock south", new Vector3(19f, .1f, -3f), Vector3.back);
            yield return CastAll("dock east", new Vector3(23.6f, .1f, -1.2f), Vector3.right);
            yield return CastAll("dock west", new Vector3(16.2f, .1f, 2.6f), Vector3.left);
            Report();
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator PressingTheKeyRepeatedlyNeverDropsNorTrapsThePlayer()
        {
            // Mashing T while pushing into the opening.
            _case = "mash at the opening"; Place(new Vector3(10f, .1f, 0)); yield return null;
            for (int i = 0; i < 24; i++) { yield return Mash(i % 5 * 4 + 1, GameControl.MoveRight); }
            // Late in the assembly, and right as it lands.
            foreach (float at in new[] { .5f, 1.6f, 2.4f, 2.55f })
            {
                _case = "T after " + at + "s of assembly"; _dock.SetState(NexusDockState.Signal, false); Place(new Vector3(10f, .1f, 0)); yield return null;
                yield return Mash(1, GameControl.MoveRight); float end = Time.time + at;
                while (Time.time < end) { Watch(); yield return null; }
                yield return Mash(30, GameControl.MoveRight); yield return Mash(10, GameControl.MoveRight); yield return Mash(20, GameControl.MoveRight);
            }
            // On the bridge and on the dock: walking, dashing and advancing.
            var holder = _player.GetComponent<AbilityHolder>(); var controls = _player.GetComponent<CharControlScript>();
            foreach (var action in new[] { GameControl.MoveRight, GameControl.Dash, GameControl.Skill1 })
                foreach (float x in new[] { 11.45f, 12.5f, 14.5f, 18f })
                    foreach (int delay in new[] { 1, 6 })
                    {
                        _case = $"T {delay} frames after {action} at x={x}"; yield return Ready(holder);
                        _dock.SetState(NexusDockState.Mounted, false); yield return null; yield return null;
                        Place(new Vector3(x, .1f, 0)); yield return null; yield return null;
                        float limit = Time.time + 4f; bool started = action == GameControl.MoveRight;
                        while (!started && Time.time < limit)
                        {
                            Aim(Vector3.right); Hold(GameControl.MoveRight); yield return null; Place(new Vector3(x, .1f, 0));
                            Hold(GameControl.MoveRight, action); yield return null; yield return null; started = controls.isDashing || holder.IsCasting;
                        }
                        if (!started) _broken.Add(_case + ": action never started");
                        yield return Mash(delay, GameControl.MoveRight);
                        for (int i = 0; i < 40; i++) { Watch(); yield return null; }
                        yield return Mash(5, GameControl.MoveRight); yield return Mash(5, GameControl.MoveRight);
                    }
            Hold(); yield return Ready(holder);
            // Not trapped: walks back to the middle.
            _case = "walk back"; Hold(GameControl.MoveLeft);
            yield return Until(() => _player.transform.position.x < 5f, 5f, "Trapped at " + _player.transform.position); Hold();
            Report();
        }

        private IEnumerator Mash(int frames, GameControl held)
        {
            for (int i = 0; i < frames; i++) { Hold(held); yield return null; Watch(); }
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState((Key)Enum.Parse(typeof(Key), GamePreferences.Binding(held).ToString()), Key.T));
            var before = _dock.State; yield return null; Watch(); yield return null; Watch();
            if (_dock.State == before) _broken.Add(_case + ": T ignored");
            Hold(held); yield return null; Watch();
        }

        private IEnumerator CastAll(string where, Vector3 from, Vector3 direction)
        {
            var holder = _player.GetComponent<AbilityHolder>(); int used = 0; void Count(int _) => used++;
            holder.AbilityUsed += Count;
            foreach (var skill in new[] { GameControl.Skill1, GameControl.Skill2, GameControl.Skill3 })
            {
                _case = where + " " + GamePreferences.Binding(skill); yield return Ready(holder);
                Place(from); yield return null; yield return null;
                used = 0; float limit = Time.time + 3f, moved = 0f;
                while (used == 0 && Time.time < limit) { Aim(direction); Hold(); yield return null; Aim(direction); Hold(skill); yield return null; yield return null; }
                Hold();
                if (used == 0) { _broken.Add(_case + ": not cast"); continue; }
                do { Watch(); moved = Mathf.Max(moved, Vector3.Dot(_player.transform.position - from, direction.normalized)); yield return null; } while (holder.IsCasting && Time.time < limit + 3f);
                Watch(); Debug.Log($"NEXUS_QA {_case}: advanced {moved:F2}, ended {_player.transform.position}");
            }
            holder.AbilityUsed -= Count;
        }

        private IEnumerator Ready(AbilityHolder holder)
        {
            Hold(); float limit = Time.time + 4f; var controls = _player.GetComponent<CharControlScript>();
            while ((holder.IsCasting || controls.isDashing) && Time.time < limit) { Watch(); yield return null; }
            holder.ReduceCooldowns(60f); yield return null; yield return null;
        }

        private void Aim(Vector3 direction)
        {
            Vector2 point = Camera.main.WorldToScreenPoint(_player.transform.position + direction.normalized * 3f);
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = point });
        }

        /// <summary>The feet are over floor that exists right now, at floor height, and the agent still has a NavMesh.</summary>
        private void Watch()
        {
            Vector3 p = _player.transform.position; string why = null;
            bool plaza = Mathf.Abs(p.x) <= 12f && p.z >= -9f && p.z <= 9f || Mathf.Abs(p.x) <= 7f && p.z >= 7f && p.z <= 15f;
            bool dock = p.x >= 15f && p.x <= 25f && Mathf.Abs(p.z) <= 4.5f || p.x >= 12f && p.x <= 15f && Mathf.Abs(p.z) <= 1.5f;
            if (!plaza && !(dock && _dock.IsWalkable)) why = "over the void";
            else if (p.y < -.2f || p.y > .6f) why = "wrong height";
            _outside = _player.isOnNavMesh && NavMesh.SamplePosition(p, out _, .6f, NavMesh.AllAreas) ? 0 : _outside + 1;
            if (why == null && _outside > 3) why = "off the NavMesh";
            if (why != null && _broken.Count < 40) _broken.Add($"{_case}: {why} at {p:F2}, frame {Time.frameCount}, {_dock.State}");
        }

        private void Report() => Assert.IsEmpty(_broken, string.Join("\n", _broken));
        private static Vector3 Flat(Vector3 p) { p.y = 0; return p; }

        private IEnumerator PushEastAndExpectTheEdge()
        {
            Hold(); Place(new Vector3(9f, .1f, 0)); yield return null; yield return null;
            Assert.IsFalse(NavMesh.SamplePosition(new Vector3(18f, 0, 0), out _, 1f, NavMesh.AllAreas), "The dock is cut out of the NavMesh.");
            float walked = Time.time + 1.3f, limit = Time.time + 10f, farthest = 0f; // the dash may still be recharging from the previous push
            bool dashed = false; var controls = _player.GetComponent<CharControlScript>();
            for (int frame = 0; Time.time < walked || (!dashed || controls.isDashing) && Time.time < limit; frame++)
            {
                if (frame % 20 == 10) Hold(GameControl.MoveRight, GameControl.Dash); else Hold(GameControl.MoveRight);
                dashed |= controls.isDashing; farthest = Mathf.Max(farthest, _player.transform.position.x);
                Assert.Greater(_player.transform.position.y, -.2f, "Never falls.");
                yield return null;
            }
            Hold();
            Assert.IsTrue(dashed, "The dash was really used.");
            Assert.Greater(farthest, PlazaEdge - 1.5f, "The player reached the opening."); Assert.Less(farthest, PlazaEdge, "And did not go through.");
            while (controls.isDashing) yield return null;
        }

        private void Place(Vector3 point) => Assert.IsTrue(_player.Warp(point));

        private void Hold(params GameControl[] controls) =>
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Array.ConvertAll(controls, c => (Key)Enum.Parse(typeof(Key), GamePreferences.Binding(c).ToString()))));

        private IEnumerator Tap(Key key)
        { InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key)); yield return null; yield return null; InputSystem.QueueStateEvent(_keyboard, new KeyboardState()); yield return null; }

        private static IEnumerator Until(Func<bool> done, float seconds, string what)
        { float end = Time.time + seconds; while (!done()) { Assert.Less(Time.time, end, what); yield return null; } }
    }
}
