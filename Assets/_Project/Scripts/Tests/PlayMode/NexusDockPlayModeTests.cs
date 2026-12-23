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
    /// <summary>New Nexus, "praça com docas": the path to the dock grows ahead of whoever walks it, only settled ground opens, and it never drops the player.</summary>
    public sealed class NexusDockPlayModeTests
    {
        private const string Plaza = "Assets/_Project/Scenes/Review/NexusPlaza.unity";
        private const float PlazaEdge = 12f, DockStart = 20f, ResidentReached = 22.6f;

        private NavMeshAgent _player; private NexusDock _dock; private Keyboard _keyboard; private Mouse _mouse;
        private readonly List<string> _broken = new List<string>(); private string _case; private int _outside; private readonly Dictionary<string, Transform> _blocks = new Dictionary<string, Transform>();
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
            _blocks.Clear(); foreach (Transform block in _dock.transform) if (block.name.StartsWith("Ponte ") || block.name.StartsWith("Piso ")) _blocks[block.name] = block;
            Assert.AreEqual(28, _blocks.Count, "8 planks and 20 floor blocks.");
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
        public IEnumerator AbsentStaysClosedHoweverCloseThePlayerComes()
        {
            Assert.AreEqual(NexusDockState.Absent, _dock.State);
            yield return PushEastAndExpectTheEdge();
            yield return new WaitForSeconds(.5f);
            Assert.AreEqual(NexusDockState.Absent, _dock.State); Assert.AreEqual(0f, _dock.OpenLength); Assert.AreEqual(0, _dock.LandedCount + _dock.InFlight);
        }

        [UnityTest]
        public IEnumerator ThePathFollowsThePlayerAndWaitsForThem()
        {
            _case = "approach"; yield return Rescue();
            yield return new WaitForSeconds(.6f);
            Assert.AreEqual(0, _dock.LandedCount + _dock.InFlight, "Rescued, but nobody came near.");
            float before = 0f; yield return WalkUntil(GameControl.MoveUp, p => p.z >= 0f); // round the bench
            foreach (float x in new[] { 8.5f, 11f, 14f })
            {
                yield return WalkUntil(GameControl.MoveRight, p => p.x >= x); yield return Settle();
                float open = _dock.OpenLength; int landed = _dock.LandedCount; Debug.Log($"NEXUS_PATH stopped at x={_player.transform.position.x:F2}: {open} m open, {landed} blocks");
                Assert.Greater(open, before, "It goes on when the player does."); Assert.Less(open, _dock.PathLength); Assert.AreEqual(NexusDockState.Signal, _dock.State); before = open;
                yield return new WaitForSeconds(.7f);
                Assert.AreEqual(landed, _dock.LandedCount + _dock.InFlight, "It waits for whoever stops.");
            }
            yield return WalkUntil(GameControl.MoveLeft, p => p.x <= 6f); yield return Settle();
            Assert.AreEqual(before, _dock.OpenLength, "What has settled stays.");
            yield return WalkUntil(GameControl.MoveRight, p => p.x >= ResidentReached); yield return Settle();
            Assert.AreEqual(NexusDockState.Mounted, _dock.State); Assert.AreEqual(_dock.PathLength, _dock.OpenLength);
            Assert.AreEqual(1, _dock.GetComponentsInChildren<UnknownFigure>().Length, "The resident is home.");
            Report();
        }

        /// <summary>From the arrival to the resident without letting go of the keys: the leading edge is never felt.</summary>
        [UnityTest]
        public IEnumerator WalksFromTheArrivalToTheResidentWithoutTouchingTheEdge([Values(0f, -.8f)] float lane)
        {
            _case = "walk to the resident"; float closest = 99f, slowest = 99f, mark = 0f; Vector3 from = default; int worst = 0; string where = "", slowAt = "";
            yield return Tap(Key.T);
            yield return WalkUntil(GameControl.MoveUp, p => p.z >= lane);
            yield return WalkUntil(GameControl.MoveRight, p =>
            {
                float room = PlazaEdge + _dock.OpenLength - p.x - _player.radius; if (room < closest) { closest = room; where = $"x={p.x:F1}"; } worst = Mathf.Max(worst, _dock.InFlight);
                if (mark == 0f) { mark = Time.time; from = p; }
                else if (Time.time - mark >= .15f) { float speed = (p.x - from.x) / (Time.time - mark); if (from.x > 1f && speed < slowest) { slowest = speed; slowAt = from.ToString("F3") + " -> " + p.ToString("F3"); } mark = Time.time; from = p; }
                return p.x >= ResidentReached;
            });
            Debug.Log($"NEXUS_PATH lane {lane}: closest to the edge {closest:F2} m at {where}, slowest {slowest:F2} m/s at {slowAt}, most blocks in the air {worst}");
            Assert.Greater(closest, .5f, "Room to spare before the edge."); Assert.Greater(slowest, _player.speed * .8f, "Never slowed down.");
            yield return Settle(); Assert.AreEqual(NexusDockState.Mounted, _dock.State);
            Report();
        }

        /// <summary>Faster than the path can grow: dash and the advancing skill, one after the other, all the way.</summary>
        [UnityTest]
        public IEnumerator DashAndSkillInSequenceStopAtTheEdgeAndArrive([Values(false, true)] bool skillFirst)
        {
            _case = "rush"; var holder = _player.GetComponent<AbilityHolder>(); var controls = _player.GetComponent<CharControlScript>(); int dashes = 0, casts = 0; void Count(int _) => casts++;
            yield return Rescue(); Place(new Vector3(6.5f, .1f, 0)); yield return null; holder.AbilityUsed += Count;
            float end = Time.time + 12f, closest = 99f; bool skill = skillFirst, wasDashing = false;
            for (int frame = 0; _player.transform.position.x < ResidentReached && Time.time < end; frame++)
            {
                yield return Focus(); Aim(Vector3.right); bool free = !controls.isDashing && !holder.IsCasting && frame % 4 == 0;
                if (free) { holder.ReduceCooldowns(60f); Hold(GameControl.MoveRight, skill ? GameControl.Skill1 : GameControl.Dash); skill = !skill; } else Hold(GameControl.MoveRight);
                yield return null; Watch(); if (controls.isDashing && !wasDashing) dashes++; wasDashing = controls.isDashing;
                if (_player.transform.position.x > PlazaEdge - 1f) closest = Mathf.Min(closest, PlazaEdge + _dock.OpenLength - _player.transform.position.x);
            }
            holder.AbilityUsed -= Count; Hold(); Debug.Log($"NEXUS_PATH rush: {dashes} dashes, {casts} casts, centre came within {closest:F2} m of the edge");
            Assert.Greater(dashes, 0); Assert.Greater(casts, 0); Assert.GreaterOrEqual(_player.transform.position.x, ResidentReached, "Arrives.");
            yield return Ready(holder); Report();
        }

        /// <summary>Carving rebuilds the NavMesh at every stretch; an interior vertex would stop the player in the middle of the floor.</summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator NoStretchLeavesAFalseEdge()
        {
            var sweep = Type.GetType("NexusPlazaBuilder, TechGuy.Editor", true).GetMethod("FindFalseEdges");
            yield return Rescue(); float last = -1f; int stages = 0, before = 0;
            for (float x = 7f; _dock.State != NexusDockState.Mounted || last < _dock.OpenLength; x += .25f)
            {
                Assert.Less(x, 24f); Place(new Vector3(x, .1f, 0)); yield return null; yield return Settle();
                if (_dock.OpenLength == last) continue;
                last = _dock.OpenLength; yield return null; yield return null; yield return null;
                var counted = new object[1]; var found = (List<string>)sweep.Invoke(null, counted); int rays = (int)counted[0]; stages++;
                Debug.Log($"NEXUS_PATH {last} m open: {found.Count} false edges in {rays} rays");
                Assert.IsEmpty(found, $"{last} m open: " + string.Join("; ", found)); Assert.Greater(rays, before, "The NavMesh grew with the path."); before = rays;
                Assert.IsFalse(NavMesh.SamplePosition(new Vector3(PlazaEdge + last + .2f, 0, 0), out _, .6f, NavMesh.AllAreas) && last < _dock.PathLength, "Nothing beyond the edge.");
            }
            Assert.GreaterOrEqual(stages, 10);
        }

        [UnityTest]
        public IEnumerator StartsMountedForLaterVisits()
        {
            _case = "later visit"; _dock.SetState(NexusDockState.Mounted, false); yield return null; yield return null;
            Assert.AreEqual(_dock.PathLength, _dock.OpenLength); Assert.AreEqual(1, _dock.GetComponentsInChildren<UnknownFigure>().Length);
            Place(new Vector3(9.5f, .1f, 0)); yield return null;
            yield return WalkUntil(GameControl.MoveRight, p => p.x > DockStart + 1f); Report();
        }

        [UnityTest]
        public IEnumerator PauseHoldsTheAssembly()
        {
            yield return Rescue(); Place(new Vector3(9.5f, .1f, 0));
            yield return Until(() => _dock.OpenLength > 0f && _dock.InFlight > 0, 3f, "Blocks in the air.");
            Time.timeScale = 0f; yield return null;
            float open = _dock.OpenLength; int flying = _dock.InFlight; var blocks = _dock.GetComponentsInChildren<MeshFilter>(); var held = Array.ConvertAll(blocks, b => b.transform.position);
            yield return new WaitForSecondsRealtime(1.2f);
            Assert.AreEqual(open, _dock.OpenLength); Assert.AreEqual(flying, _dock.InFlight);
            for (int i = 0; i < blocks.Length; i++) Assert.AreEqual(held[i], blocks[i].transform.position);
            Time.timeScale = 1f;
            yield return Until(() => _dock.InFlight == 0 && _dock.OpenLength > open, 3f, "It goes on after the pause.");
        }

        [UnityTest]
        public IEnumerator BackToAbsentOnThePathReturnsThePlayer()
        {
            // Live, with the path half built around the player; then T again rescues and it can be walked again.
            foreach (float x in new[] { 10f, 12.4f, 15.5f, 22f })
            {
                _case = "T at x=" + x; if (_dock.State == NexusDockState.Absent) yield return Rescue();
                Place(new Vector3(8f, .1f, 0)); yield return null;
                yield return WalkUntil(GameControl.MoveRight, p => p.x >= x);
                bool onPath = _dock.Contains(_player.transform.position); yield return Tap(Key.T);
                Assert.AreEqual(NexusDockState.Absent, _dock.State); Assert.AreEqual(0f, _dock.OpenLength); Assert.Less(_player.transform.position.x, PlazaEdge, "Back in the plaza.");
                if (onPath) Assert.Less(Vector3.Distance(Flat(_player.transform.position), Flat(_dock.ReturnPoint)), .5f);
                for (int i = 0; i < 6; i++) { yield return null; Watch(); }
                Assert.IsTrue(_player.isOnNavMesh);
            }
            yield return PushEastAndExpectTheEdge(); Report();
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

        /// <summary>T from Absent, and the blocks gathered.</summary>
        private IEnumerator Rescue()
        { yield return Tap(Key.T); Assert.AreEqual(NexusDockState.Signal, _dock.State); while (_dock.IsTransitioning) yield return null; }

        /// <summary>No block in the air nor about to be called.</summary>
        private IEnumerator Settle()
        { float quiet = 0f; while (quiet < .12f) { yield return null; Watch(); quiet = _dock.InFlight > 0 ? 0f : quiet + Time.deltaTime; } }

        /// <summary>
        /// Changing windows while the tests run sends the game a real focus loss, which drops every held key by design.
        /// Hands the focus back and lets go of the keys for a frame; says so in the log.
        /// </summary>
        private IEnumerator Focus()
        {
            var controls = _player.GetComponent<CharControlScript>(); if (controls.DirectInputHasFocus) yield break;
            Debug.Log($"NEXUS_FOCUS lost during {_case} at {_player.transform.position:F2}, given back"); controls.SendMessage("OnApplicationFocus", true);
            Hold(); yield return null; yield return null;
        }

        private string WhyStuck(Vector3 at)
        {
            string why = $"{_case}: stopped at {at:F4}, next {_player.nextPosition:F4}, speed {_player.speed}, {_dock.State} {_dock.OpenLength} m open, key held {_keyboard.dKey.isPressed}, current keyboard {Keyboard.current == _keyboard}, focus {_player.GetComponent<CharControlScript>().DirectInputHasFocus}, casting {_player.GetComponent<AbilityHolder>().IsCasting}";
            foreach (float length in new[] { .02f, .08f, 1f })
                if (_player.Raycast(_player.nextPosition + Vector3.right * length, out var hit)) why += $"; NavMesh ray {length} m stops at {hit.position:F4}, normal {hit.normal:F3}, distance {hit.distance:F4}";
            foreach (var hit in Physics.CapsuleCastAll(at + Vector3.up * .52f, at + Vector3.up * 1.5f, .5f, Vector3.right, .1f)) why += $"; {hit.collider.name} at {hit.distance:F3}";
            return why;
        }

        private IEnumerator WalkUntil(GameControl control, Func<Vector3, bool> arrived)
        {
            float end = Time.time + 12f, stuck = 0f; Vector3 last = _player.transform.position;
            while (!arrived(_player.transform.position))
            {
                yield return Focus(); Hold(control); yield return null; Watch();
                stuck = Vector3.Distance(last, _player.transform.position) < .001f ? stuck + Time.deltaTime : 0f; last = _player.transform.position;
                if (stuck >= 1.5f) Assert.Fail(WhyStuck(last)); Assert.Less(Time.time, end, "Too slow, at " + last);
            }
            Hold();
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator SkillsNeverCrossTheBarrierNorTheRails()
        {
            foreach (float z in new[] { 0f, 1.2f }) yield return CastAll("absent barrier", new Vector3(9.5f, .1f, z), Vector3.right, z > 0f);
            yield return CastAll("plaza south", new Vector3(0, .1f, -7.5f), Vector3.back);
            yield return CastAll("plaza west", new Vector3(-10.5f, .1f, 4f), Vector3.left, true);
            yield return CastAll("plaza corner", new Vector3(10.8f, .1f, 5f), new Vector3(1, 0, .4f), true);
            yield return CastAll("crossing east", new Vector3(5.5f, .1f, 10.5f), Vector3.right, true);
            _dock.SetState(NexusDockState.Mounted, false); yield return null; yield return null;
            yield return CastAll("bridge north", new Vector3(16f, .1f, 0), Vector3.forward);
            yield return CastAll("bridge south", new Vector3(16f, .1f, 0), Vector3.back, true);
            yield return CastAll("dock south", new Vector3(24f, .1f, -3f), Vector3.back, true);
            yield return CastAll("dock east", new Vector3(28.6f, .1f, -1.2f), Vector3.right);
            yield return CastAll("dock west", new Vector3(21.2f, .1f, 2.6f), Vector3.left, true);
            Report();
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator PressingTheKeyRepeatedlyNeverDropsNorTrapsThePlayer()
        {
            // Mashing T while pushing into the opening.
            _case = "mash at the opening"; Place(new Vector3(10f, .1f, 0)); yield return null;
            for (int i = 0; i < 12; i++) { yield return Mash(i % 5 * 4 + 1, GameControl.MoveRight); }
            // Blocks in the air, the first stretch just open, and further on.
            foreach (float at in new[] { .3f, .65f, 1.2f })
            {
                _case = "T after " + at + "s of assembly"; _dock.SetState(NexusDockState.Signal, false); Place(new Vector3(10f, .1f, 0)); yield return null;
                float end = Time.time + at; while (Time.time < end) { Hold(GameControl.MoveRight); yield return null; Watch(); }
                yield return Mash(1, GameControl.MoveRight); yield return Mash(10, GameControl.MoveRight); yield return Mash(20, GameControl.MoveRight);
            }
            // On the bridge and on the dock: walking, dashing and advancing.
            var holder = _player.GetComponent<AbilityHolder>(); var controls = _player.GetComponent<CharControlScript>();
            foreach (var action in new[] { GameControl.MoveRight, GameControl.Dash, GameControl.Skill1 })
                foreach (float x in new[] { 11.45f, 15.5f, 22f })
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

        private IEnumerator CastAll(string where, Vector3 from, Vector3 direction, bool onlyAdvance = false)
        {
            // Q is the one that travels; the other two are tried once per kind of border.
            var holder = _player.GetComponent<AbilityHolder>(); int used = 0; void Count(int _) => used++;
            holder.AbilityUsed += Count;
            foreach (var skill in new[] { GameControl.Skill1, GameControl.Skill2, GameControl.Skill3 })
            {
                if (onlyAdvance && skill != GameControl.Skill1) continue;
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
            yield return Focus(); Hold(); float limit = Time.time + 4f; var controls = _player.GetComponent<CharControlScript>();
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
            if (!plaza && !(_dock.Holds(p) && Settled(p))) why = $"over the void ({_dock.OpenLength} m open)";
            else if (p.y < -.2f || p.y > .6f) why = "wrong height";
            _outside = _player.isOnNavMesh && NavMesh.SamplePosition(p, out _, .6f, NavMesh.AllAreas) ? 0 : _outside + 1;
            if (why == null && _outside > 3) why = "off the NavMesh";
            if (why != null && _broken.Count < 40) _broken.Add($"{_case}: {why} at {p:F2}, frame {Time.frameCount}, {_dock.State}");
        }

        /// <summary>The very block under the feet is in its final place: does not trust the dock's own word.</summary>
        private bool Settled(Vector3 p)
        {
            string under = p.x < DockStart ? "Ponte " + Mathf.Clamp(Mathf.FloorToInt(p.x - PlazaEdge), 0, 7) : $"Piso {Mathf.Clamp(Mathf.FloorToInt((p.x - DockStart) / 2f), 0, 4)}-{Mathf.Clamp(Mathf.FloorToInt((p.z + 4.5f) / 2.25f), 0, 3)}";
            var block = _blocks[under]; return Mathf.Abs(block.localPosition.y) < .001f && block.localScale.x > .999f && Mathf.Abs(block.up.y) > .9999f;
        }

        private void Report() => Assert.IsEmpty(_broken, string.Join("\n", _broken));
        private static Vector3 Flat(Vector3 p) { p.y = 0; return p; }

        private IEnumerator PushEastAndExpectTheEdge()
        {
            Hold(); Place(new Vector3(9f, .1f, 0)); yield return null; yield return null;
            Assert.IsFalse(NavMesh.SamplePosition(new Vector3(23f, 0, 0), out _, 1f, NavMesh.AllAreas), "The dock is cut out of the NavMesh.");
            float walked = Time.time + 1.3f, limit = Time.time + 10f, farthest = 0f; // the dash may still be recharging from the previous push
            bool dashed = false; var controls = _player.GetComponent<CharControlScript>();
            for (int frame = 0; Time.time < walked || (!dashed || controls.isDashing) && Time.time < limit; frame++)
            {
                yield return Focus(); if (frame % 20 == 10) Hold(GameControl.MoveRight, GameControl.Dash); else Hold(GameControl.MoveRight);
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
