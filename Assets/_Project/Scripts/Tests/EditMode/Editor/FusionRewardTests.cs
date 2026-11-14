using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace TechGuy.Tests.Fluidity.EditMode
{
    /// <summary>Etapa 5b: one meaningful reward per room, elements only inside fusions, fusions lead the draw.</summary>
    public sealed class FusionRewardTests
    {
        private static WeaponScript Gauntlet() => Resources.Load<WeaponScript>(WeaponLoadout.ResourcePaths[0]);

        [Test]
        public void EveryRoomGivesOneRewardAndNoLooseProtocol()
        {
            var definition = FluidityRouteTestFactory.Create();
            try
            {
                Assert.IsTrue(ManualRouteValidator.TrySnapshot(definition, Gauntlet(), out var source, out string error), error);
                for (ulong seed = 1; seed <= 20; seed++)
                {
                    var route = ManualRunRandomizer.Generate(source, seed, Array.Empty<GameObject>());
                    foreach (var node in route.Nodes.Where(n => n.IsEncounter && n.Kind != ManualNodeKind.Boss))
                    {
                        Assert.AreEqual(1, node.TotalAcquisitions, "Seed " + seed + ", node " + node.Label + ": one reward per room.");
                        Assert.AreNotEqual(RunRewardKind.Protocol, node.RewardAt(0), "Elements no longer drop as loose cards.");
                        if (node.Kind == ManualNodeKind.Elite) Assert.AreEqual(RunRewardKind.Mutation, node.RewardAt(0), "Elites give a transformation.");
                    }
                    Assert.GreaterOrEqual(route.Nodes.Count(n => n.IsEncounter && n.Kind == ManualNodeKind.Combat && n.TotalAcquisitions > 0 &&
                        n.RewardAt(0) == RunRewardKind.Mutation), 1, "The opening room gives a transformation.");
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(definition); }
        }

        [Test]
        public void AFusionNeedsBothPartsAndThenLeadsTheReward()
        {
            var weapon = Gauntlet();
            var modifiers = new WeaponRunModifiers(RunWeaponFamily.Gauntlet);
            Assert.IsTrue(BoonExpansionCatalog.TryAcquire(GauntletLoudBoons.ChainAdvanceId, modifiers, weapon, null, out string error), error);
            Assert.IsFalse(ManualRewardCatalog.Eligible(RunRewardKind.Technique, modifiers, weapon).Any(o => o.Id == GauntletFusions.MeteorRainId),
                "Half a fusion is not offered.");
            Assert.IsTrue(BoonExpansionCatalog.TryAcquire(GauntletLoudBoons.MeteorId, modifiers, weapon, null, out error), error);
            var eligible = ManualRewardCatalog.Eligible(RunRewardKind.Technique, modifiers, weapon);
            var rain = eligible.Single(o => o.Id == GauntletFusions.MeteorRainId);
            Assert.AreEqual(GauntletFusions.DrawWeight, rain.SelectionWeight);
            for (int seed = 0; seed < 25; seed++)
                CollectionAssert.Contains(BoonOfferDraw.Draw(eligible, new System.Random(seed)).Select(o => o.Id).ToList(), GauntletFusions.MeteorRainId,
                    "An eligible fusion is always among the cards (seed " + seed + ").");
        }

        [Test]
        public void TempestadeTitanicaNeedsAnotherTransformationAndAtMostTwoFusionsPerRun()
        {
            var weapon = Gauntlet();
            var modifiers = new WeaponRunModifiers(RunWeaponFamily.Gauntlet);
            Assert.IsTrue(BoonExpansionCatalog.TryAcquire(TitanicFistsDefinition.Id, modifiers, weapon, null, out string error), error);
            Assert.IsFalse(ManualRewardCatalog.Eligible(RunRewardKind.Technique, modifiers, weapon).Any(o => o.Id == GauntletFusions.TitanicStormId));
            Assert.IsFalse(BoonExpansionCatalog.TryAcquire(GauntletFusions.TitanicStormId, modifiers, weapon, null, out _));
            Assert.IsTrue(BoonExpansionCatalog.TryAcquire(GauntletLoudBoons.HurricaneId, modifiers, weapon, null, out error), error);
            Assert.IsTrue(ManualRewardCatalog.Eligible(RunRewardKind.Technique, modifiers, weapon).Any(o => o.Id == GauntletFusions.TitanicStormId));
            Assert.IsTrue(BoonExpansionCatalog.TryAcquire(GauntletFusions.TitanicStormId, modifiers, weapon, null, out error), error);
            Assert.IsTrue(BoonExpansionCatalog.TryAcquire(GauntletLoudBoons.MagnetShockId, modifiers, weapon, null, out error), error);
            Assert.IsTrue(BoonExpansionCatalog.TryAcquire(GauntletFusions.CycloneEyeId, modifiers, weapon, null, out error), error);
            Assert.IsTrue(BoonExpansionCatalog.TryAcquire(GauntletLoudBoons.AftershocksId, modifiers, weapon, null, out error), error);
            Assert.IsFalse(BoonExpansionCatalog.TryAcquire(GauntletFusions.FireTornadoId, modifiers, weapon, null, out _),
                "A third fusion exceeds the two-per-run limit.");
        }

        [Test]
        public void ExhaustedRewardsFallBackToAReforcoNotAProtocol()
        {
            var weapon = Gauntlet();
            var modifiers = new WeaponRunModifiers(RunWeaponFamily.Gauntlet);
            var alternatives = ManualRewardCatalog.Alternatives(RunRewardKind.Mutation, modifiers, weapon, null);
            Assert.IsNotEmpty(alternatives);
            Assert.IsFalse(alternatives.Any(o => ProtocolInventory.TryKind(o.Id, out _)), "No loose element as an alternative.");
        }
    }
}
