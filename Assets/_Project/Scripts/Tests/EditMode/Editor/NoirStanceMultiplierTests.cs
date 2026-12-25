using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace TechGuy.Tests
{
    /// <summary>Stance multipliers by source (light of the noir rooms) and the floor test used by its lamps.</summary>
    public sealed class NoirStanceMultiplierTests
    {
        private GameObject _enemy, _lamp, _other;
        private CombatReactionController _reaction;

        [SetUp]
        public void SetUp()
        {
            _enemy = new GameObject("Enemy"); _lamp = new GameObject("Lamp"); _other = new GameObject("Other");
            _reaction = _enemy.AddComponent<CombatReactionController>();
            _reaction.ConfigureStance(EnemyRank.Normal, 100f, 1f, 0f, 0f, 0f, 0f, 0f, 0f);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var item in new[] { _enemy, _lamp, _other }) if (item) Object.DestroyImmediate(item);
        }

        // Posture lost by a 20 point hit, far from breaking.
        private float Lost()
        {
            float before = _reaction.CurrentStance;
            _reaction.ApplyReaction(new HitReactionRequest(null, Vector3.zero, Vector3.forward,
                HitReactionType.None, HitStrength.Light, 20f, StanceBreakEffect.None));
            float lost = before - _reaction.CurrentStance;
            _reaction.ConfigureStance(EnemyRank.Normal, 100f, 1f, 0f, 0f, 0f, 0f, 0f, 0f);
            return lost;
        }

        [Test]
        public void SourcesMultiplyAndLeaveNoTrace()
        {
            Assert.AreEqual(20f, Lost());
            _reaction.SetStanceDamageTakenMultiplier(_lamp, 1.25f);
            Assert.AreEqual(25f, Lost(), 1e-3f);
            _reaction.SetStanceDamageTakenMultiplier(_lamp, 1.25f);
            Assert.AreEqual(25f, Lost(), 1e-3f, "The same source never stacks with itself.");
            _reaction.SetStanceDamageTakenMultiplier(_other, 2f);
            Assert.AreEqual(50f, Lost(), 1e-3f);
            _reaction.RemoveStanceDamageTakenMultiplier(_other);
            _reaction.RemoveStanceDamageTakenMultiplier(_lamp);
            Assert.AreEqual(20f, Lost());
        }

        [Test]
        public void InvalidValuesAreIgnored()
        {
            foreach (float value in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
                _reaction.SetStanceDamageTakenMultiplier(_lamp, value);
            _reaction.SetStanceDamageTakenMultiplier(null, 2f);
            Assert.AreEqual(20f, Lost());
        }

        [Test]
        public void DestroyedSourceAndPoolReturnClearIt()
        {
            _reaction.SetStanceDamageTakenMultiplier(_lamp, 1.25f);
            Object.DestroyImmediate(_lamp);
            Assert.AreEqual(20f, Lost());

            _reaction.SetStanceDamageTakenMultiplier(_other, 1.25f);
            // Edit Mode does not send OnDisable to this component.
            typeof(CombatReactionController).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_reaction, null);
            Assert.AreEqual(20f, Lost());
        }

        [Test]
        public void StrikeAreaContainsIgnoresHeightAndUsesPadding()
        {
            var box = GauntletStrikeArea.Box(Vector3.zero, Vector3.forward, 3f, 2f);
            Assert.IsTrue(box.Contains(new Vector3(.9f, 5f, 2.9f), 0f));
            Assert.IsFalse(box.Contains(new Vector3(1.2f, 0f, 1f), .1f));
            Assert.IsTrue(box.Contains(new Vector3(1.2f, 0f, 1f), .3f));
            Assert.IsFalse(box.Contains(new Vector3(0f, 0f, -.5f), .3f));
            var circle = GauntletStrikeArea.Circle(Vector3.zero, Vector3.forward, 2f, 1f);
            Assert.IsTrue(circle.Contains(new Vector3(0f, 3f, 2.9f), 0f));
            Assert.IsFalse(circle.Contains(new Vector3(0f, 0f, 3.2f), .1f));
            Assert.IsFalse(default(GauntletStrikeArea).Contains(Vector3.zero, 1f));
        }
    }
}
