using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace TechGuy.Tests
{
    /// <summary>
    /// Blackout rule of the noir: what each blow takes from a lamp, when it bursts and when the city lights up again.
    /// </summary>
    public sealed class NoirLightTests
    {
        private readonly List<GameObject> _made = new List<GameObject>();
        private NoirLamp[] _lamps;
        private NoirLight _light;
        private int _flashes;

        [SetUp]
        public void SetUp()
        {
            _flashes = 0; _lamps = new NoirLamp[3];
            for (int i = 0; i < 3; i++)
            {
                var made = new GameObject("Lamp " + i); _made.Add(made); made.transform.position = Vector3.right * (i * 10f);
                _lamps[i] = made.AddComponent<NoirLamp>(); _lamps[i].Configure(3.5f);
            }
            _light = new NoirLight(_lamps, 4f, .35f, .6f);
            _light.Flashed += flash => { _flashes++; Assert.AreEqual(4f, flash.Radius); };
        }

        [TearDown]
        public void TearDown() { foreach (var made in _made) Object.DestroyImmediate(made); _made.Clear(); }

        /// <summary>Dante stands at <paramref name="x"/> and hits a circle around himself.</summary>
        private void Hit(GauntletActionSlot slot, float x, float now, float radius = 1f)
            => _light.Strike(new GauntletSkillStrike(slot, slot == GauntletActionSlot.R,
                GauntletStrikeArea.Circle(Vector3.right * x, Vector3.forward, 0f, radius)), Vector3.right * x, now);

        private void Punch(float x, float radius = 1f)
            => _light.Punch(GauntletStrikeArea.Circle(Vector3.right * x, Vector3.forward, 0f, radius), Vector3.right * x);

        [Test]
        public void ASkillDamagesALampOnlyDuringTheBlackoutAndItBurstsOnlyOnce()
        {
            Hit(GauntletActionSlot.Q, 0f, 0f); Punch(0f);
            Assert.AreEqual(3, _lamps[0].HitsLeft, "The lamps of an ordinary room are scenery."); Assert.IsFalse(_light.CanBurst(_lamps[0]));
            _light.Begin();
            Hit(GauntletActionSlot.Q, 5f, 1f);
            Assert.AreEqual(3, _lamps[0].HitsLeft, "Out of reach."); Assert.IsTrue(_light.CanBurst(_lamps[0]));
            Assert.IsTrue(_light.IsLit(Vector3.right * 3f)); Assert.IsFalse(_light.IsLit(Vector3.right * 5f));
            Hit(GauntletActionSlot.Q, 0f, 5f);
            Assert.AreEqual(1, _lamps[0].HitsLeft); Assert.AreEqual(0, _flashes);
            Hit(GauntletActionSlot.Q, 0f, 10f); Hit(GauntletActionSlot.Q, 0f, 15f);
            Assert.AreEqual(1, _flashes); Assert.IsFalse(_light.CanBurst(_lamps[0])); Assert.AreEqual(NoirLampState.Burst, _lamps[0].State);
            Assert.IsFalse(_light.IsLit(Vector3.zero));
        }

        [Test]
        public void ThreePunchesBurstALampAndEachOneIsReportedBeforeItsState()
        {
            var log = new List<string>();
            _lamps[0].Damaged += (_, points) => log.Add("-" + points); _lamps[0].StateChanged += lamp => log.Add(lamp.State.ToString());
            _light.Begin();
            Punch(0f); Punch(0f); Assert.AreEqual(1, _lamps[0].HitsLeft); Assert.AreEqual(0, _flashes);
            Punch(0f); Punch(0f);
            Assert.AreEqual(1, _flashes);
            CollectionAssert.AreEqual(new[] { "-1", "-1", "-1", "Burst" }, log);
        }

        [Test]
        public void ASkillPlusAPunchOrTheAsuraAloneBurstsALamp()
        {
            _light.Begin();
            Hit(GauntletActionSlot.Q, 0f, 1f); Punch(0f); Assert.AreEqual(NoirLampState.Burst, _lamps[0].State);
            Hit(GauntletActionSlot.R, 10f, 2f); Assert.AreEqual(NoirLampState.Burst, _lamps[1].State);
            Assert.AreEqual(2, _flashes);
        }

        [Test]
        public void APunchHitsOnlyTheNearestLampAndDoesNotRenewTheSkillInProgress()
        {
            _light.Begin();
            Hit(GauntletActionSlot.W, 9f, 1f, 50f); Punch(1f, 50f); Hit(GauntletActionSlot.W, 9f, 1.3f, 50f);
            Assert.AreEqual(2, _lamps[0].HitsLeft); Assert.AreEqual(1, _lamps[1].HitsLeft); Assert.AreEqual(3, _lamps[2].HitsLeft);
        }

        [Test]
        public void ALampIsWholeAgainOnlyWhenItIsLitAgainOrTheFightRestarts()
        {
            _light.Begin(); Punch(0f); _light.Tick(100f); Assert.AreEqual(2, _lamps[0].HitsLeft);
            _light.Begin(); Assert.AreEqual(3, _lamps[0].HitsLeft);
            Hit(GauntletActionSlot.R, 0f, 1f); Assert.AreEqual(0, _lamps[0].HitsLeft);
            _light.Relight(); Assert.AreEqual(3, _lamps[0].HitsLeft); Assert.AreEqual(NoirLampState.Lit, _lamps[0].State);
        }

        [Test]
        public void OneUseOfASkillDamagesOnlyTheNearestLampHoweverManyImpactsItHas()
        {
            _light.Begin();
            for (int i = 0; i < 7; i++) Hit(GauntletActionSlot.W, 9f, 1f + i * .3f, 50f);
            Assert.AreEqual(1, _lamps[1].HitsLeft); Assert.AreEqual(3, _lamps[0].HitsLeft); Assert.AreEqual(3, _lamps[2].HitsLeft);
            Hit(GauntletActionSlot.E, 9f, 2.9f, 50f);
            Assert.AreEqual(1, _flashes, "Another skill is another use.");
        }

        [Test]
        public void TheLastLitLampTakesNoDamage()
        {
            _light.Begin();
            Hit(GauntletActionSlot.R, 0f, 1f, 50f); Hit(GauntletActionSlot.R, 0f, 10f, 50f); Hit(GauntletActionSlot.R, 20f, 20f, 50f); Punch(20f);
            Assert.AreEqual(3, _lamps[2].HitsLeft); Assert.IsFalse(_light.CanBurst(_lamps[2]));
            Assert.AreEqual(2, _flashes); Assert.AreEqual(1, _light.LitCount); Assert.IsTrue(_light.IsLit(_lamps[2].Position));
        }

        [Test]
        public void TheCityLightsUpWithTwoEnemiesLeft()
        {
            var changes = new List<bool>(); _light.RuleChanged += changes.Add;
            _light.Begin();
            _light.EnemiesLeft(3, 2); Assert.IsTrue(_light.RuleActive);
            _light.EnemiesLeft(2, 2); _light.EnemiesLeft(1, 2);
            Assert.IsFalse(_light.RuleActive); Assert.IsTrue(_light.IsLit(Vector3.forward * 100f));
            CollectionAssert.AreEqual(new[] { true, false }, changes);
            Hit(GauntletActionSlot.Q, 0f, 1f); Assert.AreEqual(0, _flashes);
        }

        [Test]
        public void WithTheBossEveryLampBurstsAndComesBackUntilHeDies()
        {
            var tuning = ScriptableObject.CreateInstance<NoirTuning>(); var hits = tuning.bossLampHits; Object.DestroyImmediate(tuning);
            _light = NoirLight.ForBoss(_lamps, 60f, .35f, .6f, 15f, hits);
            _light.Flashed += flash => { _flashes++; Assert.AreEqual(60f, flash.Radius); };
            _light.Begin(); _light.EnemiesLeft(1, 2);
            Assert.IsTrue(_light.RuleActive, "One enemy is the boss himself.");
            _lamps[0].SetDouseProgress(1f); Hit(GauntletActionSlot.R, 10f, 1f);
            Assert.AreEqual(0, _flashes, "Twice the hits of a blackout lamp."); Assert.AreEqual(3, _lamps[1].HitsLeft);
            Hit(GauntletActionSlot.R, 10f, 2f); Assert.IsTrue(_light.CanBurst(_lamps[2]));
            Hit(GauntletActionSlot.R, 20f, 5f); Hit(GauntletActionSlot.R, 20f, 6f);
            Assert.AreEqual(2, _flashes); Assert.AreEqual(0, _light.LitCount, "The last one bursts too.");
            _light.Tick(14.9f); Assert.AreEqual(0, _light.LitCount);
            _light.Tick(.2f); Assert.AreEqual(3, _light.LitCount, "Put out or burst, they all come back."); Assert.AreEqual(6, _lamps[1].HitsLeft);
            _light.EnemiesLeft(0, 2); Assert.IsFalse(_light.RuleActive);
        }

        [Test]
        public void ASkillBringsTheSignDownOnceAndTheBasicPunchNever()
        {
            var tuning = ScriptableObject.CreateInstance<NoirTuning>(); var made = new GameObject("Sign"); _made.Add(made);
            var sign = made.AddComponent<NoirSign>(); sign.Configure(tuning, Vector3.right * 4f);
            int falls = 0; sign.StateChanged += state => { if (state == NoirSignState.Falling) falls++; };
            GauntletSkillStrike Blow(GauntletActionSlot slot, float x) => new GauntletSkillStrike(slot, false, GauntletStrikeArea.Circle(Vector3.right * x, Vector3.forward, 0f, 1f));
            sign.Strike(Blow(GauntletActionSlot.Q, 0f)); Assert.AreEqual(NoirSignState.Standing, sign.State, "Outside the fight.");
            sign.SetPowered(true);
            sign.Strike(Blow(GauntletActionSlot.Basic, 0f)); sign.Strike(Blow(GauntletActionSlot.Q, 5f));
            Assert.AreEqual(NoirSignState.Standing, sign.State);
            sign.Strike(Blow(GauntletActionSlot.Q, 0f)); Assert.AreEqual(NoirSignState.Falling, sign.State);
            sign.Tick(tuning.sign.warning + .01f); Assert.AreEqual(NoirSignState.Down, sign.State);
            sign.Strike(Blow(GauntletActionSlot.E, 0f)); Assert.AreEqual(1, falls); Assert.AreEqual(NoirSignState.Down, sign.State);
            sign.SetPowered(true); Assert.AreEqual(NoirSignState.Standing, sign.State, "A new fight stands it up.");
            Object.DestroyImmediate(tuning);
        }
    }
}
