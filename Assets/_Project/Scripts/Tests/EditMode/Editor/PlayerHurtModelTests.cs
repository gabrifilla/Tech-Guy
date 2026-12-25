using NUnit.Framework;

namespace TechGuy.Tests
{
    public sealed class PlayerHurtModelTests
    {
        [Test]
        public void BurningFloorDoesNotBlinkWithoutARest()
        {
            var model = new PlayerHurtModel(); int answers = 0;
            for (int tick = 0; tick < 20; tick++) if (model.TryAnswer(tick * .25f, .012f, out _)) answers++; // Five seconds.
            Assert.That(answers, Is.InRange(1, 5));
        }

        [Test]
        public void AStrongerHitShowsAtOnceAndAnEqualOneIsJoined()
        {
            var model = new PlayerHurtModel();
            Assert.IsTrue(model.TryAnswer(0f, .012f, out float weak));
            Assert.IsTrue(model.TryAnswer(.05f, .12f, out float strong));
            Assert.Greater(strong, weak);
            Assert.IsFalse(model.TryAnswer(.1f, .12f, out _));
            Assert.IsTrue(model.TryAnswer(.05f + PlayerHurtModel.Gap + .01f, .05f, out _), "A second real hit is answered after the short gap.");
        }

        [Test]
        public void EverythingEndsAtRest()
        {
            Assert.AreEqual(0f, PlayerHurtModel.Recovery(PlayerHurtModel.FlashSeconds), .0001f);
            Assert.AreEqual(0f, PlayerHurtModel.Pose(PlayerHurtModel.PoseSeconds), .0001f);
            Assert.AreEqual(0f, PlayerHurtModel.Edge(PlayerHurtModel.EdgeSeconds), .0001f);
            Assert.Greater(PlayerHurtModel.EdgeStrength(.5f, .1f), PlayerHurtModel.EdgeStrength(.5f, 1f));
        }
    }
}
