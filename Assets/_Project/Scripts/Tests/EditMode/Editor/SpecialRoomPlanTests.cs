using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace TechGuy.Tests.Fluidity.EditMode
{
    /// <summary>Etapa 5e: the shop and the challenge room are seeded, never touch Mutation rooms and never share a fork.</summary>
    public sealed class SpecialRoomPlanTests
    {
        [TestCase(0, 3, 35)]
        [TestCase(1, 3, 35)]
        [TestCase(4, 3, 35)]
        [TestCase(5, 4, 38)]
        [TestCase(6, 4, 41)]
        [TestCase(7, 5, 44)]
        [TestCase(8, 5, 47)]
        [TestCase(11, 6, 56)]
        [TestCase(30, 6, 113)]
        public void ChallengeLimitsFollowTheSizeOfTheFight(int enemies, int hits, int seconds)
        {
            Assert.AreEqual(hits, SpecialRoomPlan.UntouchedMaxHits(enemies));
            Assert.AreEqual(seconds, SpecialRoomPlan.TimedSeconds(enemies), .001f);
            Assert.AreEqual("Tome no máximo " + hits + " golpes", SpecialRoomPlan.RuleText(ChallengeRule.Untouched, enemies));
            Assert.AreEqual("Vença em " + seconds + " s", SpecialRoomPlan.RuleText(ChallengeRule.Timed, enemies));
        }

        [Test]
        public void HitBurstLastsOneSecondFromTheCountedHit()
        {
            Assert.IsFalse(SpecialRoomPlan.InHitBurst(float.NegativeInfinity, 0f), "The first hit always counts.");
            Assert.IsTrue(SpecialRoomPlan.InHitBurst(10f, 10f));
            Assert.IsTrue(SpecialRoomPlan.InHitBurst(10f, 10.9f));
            Assert.IsFalse(SpecialRoomPlan.InHitBurst(10f, 11f));
        }

        [Test]
        public void ShopEveryRunChallengeInMostAndNeverOnTheSameFork()
        {
            var definition = FluidityRouteTestFactory.Create();
            try
            {
                Assert.IsTrue(ManualRouteValidator.TrySnapshot(definition, Resources.Load<WeaponScript>(WeaponLoadout.ResourcePaths[0]),
                    out var source, out string error), error);
                int runs = 0, shops = 0, challenges = 0, gifts = 0;
                var rules = new System.Collections.Generic.HashSet<ChallengeRule>();
                for (ulong seed = 1; seed <= 80; seed++)
                {
                    var route = ManualRunRandomizer.Generate(source, seed, Array.Empty<GameObject>());
                    var candidates = SereneRoomPlan.Candidates(route);
                    var plan = SpecialRoomPlan.Plan(route, null);
                    Assert.AreEqual(plan, SpecialRoomPlan.Plan(route, null), "Seeded.");
                    runs++;
                    var late = candidates.Where(id => SpecialRoomPlan.EncountersBefore(route, id) >= SpecialRoomPlan.MinEncountersBeforeShop).ToList();
                    if (late.Count > 0) CollectionAssert.Contains(late, plan.ShopNode, "A free late branch room is preferred for the shop.");
                    if (plan.ShopNode >= 0)
                    {
                        shops++;
                        Assert.GreaterOrEqual(SpecialRoomPlan.EncountersBefore(route, plan.ShopNode), SpecialRoomPlan.MinEncountersBeforeShop,
                            "The shop never comes before the player had fights to earn Fragmentos.");
                        if (plan.ShopHasGift) gifts++;
                    }
                    if (plan.ChallengeNode >= 0)
                    {
                        challenges++; rules.Add(plan.Rule);
                        Assert.AreNotEqual(plan.ShopNode, plan.ChallengeNode);
                        Assert.AreEqual(ManualNodeKind.Combat, route.Node(plan.ChallengeNode).Kind);
                        Assert.AreEqual(RunRewardKind.Technique, route.Node(plan.ChallengeNode).RewardAt(0), "Only reforço fights become challenges.");
                        Assert.IsFalse(route.Groups.Any(g => (g.FirstBranch.Contains(plan.ShopNode) || g.SecondBranch.Contains(plan.ShopNode)) &&
                            (g.FirstBranch.Contains(plan.ChallengeNode) || g.SecondBranch.Contains(plan.ChallengeNode))), "Never opposite the shop.");
                    }
                    if (plan.ShopNode >= 0)
                        Assert.AreNotEqual(plan.ShopNode, SpecialRoomPlan.Plan(route, new[] { plan.ShopNode }).ShopNode, "A room already taken (the serene room) is skipped.");
                }
                Assert.Greater(shops, runs * .9f);
                Assert.That(gifts / (float)shops, Is.InRange(.2f, .6f), "Sometimes the shop has an Easter Egg.");
                Assert.That(challenges / (float)runs, Is.InRange(.3f, .75f), "Challenge in most runs, not all.");
                Assert.AreEqual(3, rules.Count, "The three rules show up.");
            }
            finally { UnityEngine.Object.DestroyImmediate(definition); }
        }
    }
}
